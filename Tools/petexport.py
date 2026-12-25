# Shared exporter: converts Blender matrices to Unity space and writes the compact .pet format read by PetData.cs.
import struct, gzip, io, os
import numpy as np
from mathutils import Matrix

# Blender: Z up, faces -Y, right handed. Unity: Y up, faces +Z, left handed.
C = Matrix(((-1,0,0,0),(0,0,1,0),(0,-1,0,0),(0,0,0,1)))
CI = C.inverted()
def unity(m): return C @ m @ CI

RAMP = 32  # texture columns. Row 0: cream -> white -> red fur ramp. Row 1: solid swatches.
WHITE_AT = .3
CREAM, WHITE, RED = (1,.9,.74), (1,.95,.93), (.78,.17,.15)
SOLIDS = {'pink':(.92,.5,.5),'gold':(1,.74,.2),'black':(.06,.045,.05),'mark':(.78,.16,.15),
          'eye':(1,.72,.1),'fire':(.45,.93,1),'ink':(.055,.055,.075),'white':(1,1,1),
          'cateye':(.47,.94,.56)}

def lerp(a,b,t): return tuple(x+(y-x)*t for x,y in zip(a,b))
def ramp_color(u): return lerp(CREAM,WHITE,u/WHITE_AT) if u<WHITE_AT else lerp(WHITE,RED,(u-WHITE_AT)/(1-WHITE_AT))
def ramp_uv(u): return ((.5+u*(RAMP-1))/RAMP, .25)
def solid_uv(name):
    i=list(SOLIDS).index(name); return ((i*3+1.5)/RAMP, .75)
def fur_uv(c):
    best=min((sum((a-b)**2 for a,b in zip(ramp_color(i/100),c)),i/100) for i in range(101))
    return ramp_uv(best[1])
def palette():
    px=np.zeros((8,RAMP,3))
    for x in range(RAMP): px[:4,x]=ramp_color(x/(RAMP-1))
    for i,c in enumerate(SOLIDS.values()): px[4:,i*3:i*3+3]=c
    return px

def clip(name, seconds, stride, frames): return dict(name=name,seconds=seconds,stride=stride,frames=frames)

def write(path, bones, clips, mesh=None):
    """bones: [(name,parent)], frames: list of per-bone world Blender matrices. Mesh arrays are Unity space."""
    b=io.BytesIO(); w=lambda f,*a:b.write(struct.pack('<'+f,*a))
    def s(t): t=t.encode(); w('B',len(t)); b.write(t)
    w('i',0x31544550); w('i',len(bones))
    for n,p in bones: s(n); w('h',p)
    w('i',len(clips))
    for c in clips:
        s(c['name']); w('iff',len(c['frames']),c['seconds'],c['stride'])
        for world in c['frames']:
            u=[unity(m) for m in world]
            for i,(n,p) in enumerate(bones):
                loc=(u[p].inverted()@u[i]) if p>=0 else u[i]
                t,q,sc=loc.decompose(); q.normalize()
                for v in (q.x,q.y,q.z,q.w): w('h',round(max(-1,min(1,v))*32767))
                for v in t: w('h',round(max(-7.9,min(7.9,v))*4096))
                for v in sc: w('h',round(max(-7.9,min(7.9,v))*4096))
    if mesh is None: w('i',0)
    else:
        w('i',len(mesh['v'])); w('i',len(mesh['t']))
        for i in range(len(mesh['v'])):
            w('3f',*mesh['v'][i]); w('3f',*mesh['n'][i]); w('2f',*mesh['uv'][i])
            bw=mesh['w'][i]
            for k in range(4): w('Bf',*(bw[k] if k<len(bw) else (0,0.)))
        w(f"{len(mesh['t'])}H",*mesh['t'])
        for m in mesh['bind']:
            for r in range(4): w('4f',*m[r])
    raw=b.getvalue()
    with open(path,'wb') as f: f.write(gzip.compress(raw,9,mtime=0))
    print('WROTE',os.path.basename(path),len(raw),os.path.getsize(path),'bones',len(bones),{c['name']:len(c['frames']) for c in clips})

def icon(path, v, n, uv, tri):
    """Static wheel icon, centred with its largest side equal to one."""
    used=sorted(set(tri)); m={o:i for i,o in enumerate(used)}
    p=np.array([v[i] for i in used]); p-=(p.max(0)+p.min(0))/2; p/=(p.max(0)-p.min(0)).max()
    write(path,[('icon',-1)],[],dict(v=p.tolist(),n=[n[i] for i in used],uv=[uv[i] for i in used],
        w=[[(0,1.)] for _ in used],t=[m[i] for i in tri],bind=[Matrix()]))

def preview(path, bones, clips, mesh, count=6):
    """Skin the exported mesh with the exported matrices for an independent render and floor check."""
    import json
    V=np.array(mesh['v']); vb=np.c_[V,np.ones(len(V))]
    bi=np.array([[w[k][0] if k<len(w) else 0 for k in range(4)] for w in mesh['w']])
    bw=np.array([[w[k][1] if k<len(w) else 0 for k in range(4)] for w in mesh['w']])
    P=dict(tri=mesh['t'],uv=mesh['uv'],pal=palette().tolist(),clips={})
    for c in clips:
        idx=np.linspace(0,len(c['frames']),count+1)[:count].astype(int); P['clips'][c['name']]=[]; low=[]
        for i in range(len(c['frames'])):
            mats=np.array([np.array(unity(m)@b) for m,b in zip(c['frames'][i],mesh['bind'])]); sk=0
            for k in range(4): sk=sk+(np.einsum('nij,nj->ni',mats[bi[:,k]],vb)*bw[:,k:k+1])[:,:3]
            low.append(sk[:,1].min())
            if i in idx: P['clips'][c['name']].append(np.round(sk,4).tolist())
        print('FLOOR',c['name'],'lowest %.3f, highest low point %.3f'%(min(low),max(low)))
    json.dump(P,open(path,'w'))

def write_palette(path):
    with open(path,'wb') as f: f.write((palette()*255).round().astype('uint8').tobytes())

def load(path):
    """Read a finished .pet back: bones and mesh. Used to replace animations without sculpting again."""
    raw=gzip.open(path,'rb').read(); o=0
    def r(f):
        nonlocal o; v=struct.unpack_from('<'+f,raw,o); o+=struct.calcsize('<'+f); return v
    def s(): n=r('B')[0]; return r(f'{n}s')[0].decode()
    assert r('i')[0]==0x31544550; bones=[(s(),r('h')[0]) for _ in range(r('i')[0])]
    for _ in range(r('i')[0]): s(); f=r('iff')[0]; o+=f*len(bones)*20
    n,t=r('ii'); m=dict(v=[],n=[],uv=[],w=[])
    for _ in range(n): m['v'].append(r('3f')); m['n'].append(r('3f')); m['uv'].append(r('2f')); m['w'].append([(b,x) for b,x in(r('Bf') for _ in range(4)) if x>0])
    m['t']=list(r(f'{t}H')); m['bind']=[Matrix([r('4f') for _ in range(4)]) for _ in bones]; return bones,m
def picture_of(path):
    raw=gzip.open(path,'rb').read(); n=struct.unpack_from('<i',raw)[0]; return np.frombuffer(raw,'u1',offset=4).reshape(n,n,3)/255
def reclip(path,table,clips,prev,shots,**k):
    bones,mesh=load(path); assert bones==[tuple(b) for b in table]; write(path,bones,clips,mesh)
    if prev and prev!='-':
        import sculpt as sc
        get=lambda n,f: (lambda c:c['frames'][int(f*len(c['frames']))%len(c['frames'])])(next(c for c in clips if c['name']==n)); sc.picture(prev,mesh,picture_of(path.replace('.pet','.tex')),[(get(n,f),y,p) for n,f,y,p in shots],unity,**k)
