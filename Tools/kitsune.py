# blender -b kitsune.blend --python kitsune.py -- <output.pet> <preview dir or ->
import bpy, sys, os, math
import numpy as np
from mathutils import Matrix, Quaternion, Vector
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import petexport as px
out,prev=sys.argv[sys.argv.index('--')+1:][:2]
scene=bpy.context.scene; rig=bpy.data.objects['KitsuneRig']
assert rig.matrix_world==Matrix()
for t in rig.animation_data.nla_tracks: t.mute=True
rest={b.name:b.matrix_local.copy() for b in rig.data.bones}
TAU=2*math.pi; sin,cos=math.sin,math.cos

# ---- one light mesh with a palette texture, four weights and three joints per tail
def merged(n):
    if n.startswith('tail'): a,b=n.split('_'); return a+'_'+str(int(b)//2*2)
    return n
bones=[b.name for b in rig.data.bones if merged(b.name)==b.name]
def parent(n):
    p=rig.data.bones[n].parent
    return bones.index(merged(p.name)) if p else -1
table=[(n,parent(n)) for n in bones]
assert all(p<i for i,(n,p) in enumerate(table))
import sculpt as sc
from sculpt import Raw,noise,strands,shade,step,mix,hexc
rig.data.pose_position='REST'; bpy.context.view_layer.update(); C3=np.array(px.C.to_3x3()); parts=[]
FLOW={n:C3@np.array(rig.data.bones[n].tail_local-rig.data.bones[n].head_local) for n in rest}
def furry(freq,dark):
    def f(P,N,c,d,ao,t):
        s=strands(P,d,freq); big=noise(P*7); red=np.clip((c[:,0]-c[:,1]-.12)*2.2,0,1); r=np.clip(c,0,1)
        r=mix(r*np.array(dark),np.minimum(r*1.12+.02,1),np.clip((s-.27)*1.7,0,1)); r=r*(.95+.1*big)[:,None]; r=mix(r,hexc('ff6a4a'),red*np.clip(s-.55,0,1)*.9)
        return shade(r,ao,(.74,.50,.52),.62)
    return f
def eyes(P,N,c,d,ao,t):
    lo,hi=P[:,1].min(),P[:,1].max(); y=(P[:,1]-lo)/(hi-lo); return mix(hexc('fff2a0'),hexc('e0560e'),np.clip(y*1.2-.1,0,1))
def fire(P,N,c,d,ao,t):
    y=np.clip(t,0,1); return mix(mix(hexc('f2ffff'),hexc('58dcff'),step(.0,.45,y)),hexc('2f6dff'),step(.5,1,y))
def metal(P,N,c,d,ao,t): return shade(mix(hexc('b87314'),hexc('ffe58a'),np.clip(N[:,1]*.45+.5+.15*N[:,2],0,1)),ao,(.6,.35,.2))
def flat(col,hi):
    return lambda P,N,c,d,ao,t: shade(mix(hexc(col),hexc(hi),np.clip(noise(P*60)*.5+N[:,1]*.25,0,1)),ao,(.5,.3,.4),.5)
def inner(P,N,c,d,ao,t): return shade(mix(hexc('b9505c'),hexc('ffc0b8'),np.clip(strands(P,d,150)*1.2-.1,0,1)),ao,(.6,.35,.4))
for o in [o for o in bpy.data.objects if o.type=='MESH' and o.name!='Ground']:
    count=len(o.data.polygons); target=.26 if o.name=='Body' else .24 if o.name.startswith('Tail') else .4 if count>300 else .7
    m=o.modifiers.new('dec','DECIMATE'); m.ratio=target; o.modifiers.move(len(o.modifiers)-1,0)
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me=e.to_mesh(); me.calc_loop_triangles(); mat=o.data.materials[0].name; col=me.color_attributes.get('Col'); names={g.index:g.name for g in o.vertex_groups}
    V=[C3@np.array(o.matrix_world@v.co) for v in me.vertices]; N=[C3@np.array(v.normal) for v in me.vertices]; W,D=[],[]
    for v in me.vertices:
        ws={}; d=np.zeros(3)
        for g in v.groups:
            n=names[g.group]
            if n in rest and g.weight>.001:
                i=bones.index(merged(n)); ws[i]=ws.get(i,0)+g.weight; f=FLOW[n]; d+=g.weight*(f if n[:4]=='tail' or n[1:2]=='_' or n[:3]=='ear' else np.array([0,-.3,-1.])*np.linalg.norm(f))
        ws=sorted(ws.items(),key=lambda a:-a[1])[:4]; tot=sum(a[1] for a in ws); assert tot>0,(o.name,v.index); W.append([(i,a/tot) for i,a in ws]); D.append(d)
    T=[(a,c_,b) for a,b,c_ in(tuple(t.vertices) for t in me.loop_triangles)]; fur=None; scale=1; y=np.array(V)[:,1]
    colors=[col.data[i].color_srgb[:3] for i in range(len(V))] if col and mat=='Fur' else [(1,1,1)]*len(V)
    if o.name.startswith('EarInner'): fn=inner
    elif mat=='Fur':
        fn=furry(170,(.90,.79,.78)); tail_=o.name.startswith('Tail')
        if o.name=='Body': fur=(2300,.062,.0075,.42,lambda c,n:((c[:,1]>.16)&~((c[:,1]>1.18)&(c[:,2]>.60))).astype(float))
        elif tail_: fur=(330,.10,.011,.5)
    else: fn,scale={'Gold':(metal,1.3),'Marking':(flat('a01424','f0483c'),1.2),'Eye':(eyes,2),'Foxfire':(fire,.8),'Black':(flat('0c0a10','2b2632'),1)}[mat]
    parts.append(Raw(o.name,V,N,T,W,colors,D,(y-y.min())/max(1e-6,np.ptp(y)),fn,fur,scale)); e.to_mesh_clear()
CLIPS=os.environ.get('CLIPS')
if CLIPS: mesh=px.load(out)[1]; img=None
else: mesh,img=sc.build(parts,1024,reach=.32)
rig.data.pose_position='POSE'; mesh['bind']=[px.unity(rest[n]).inverted() for n in bones]; W=mesh['w']; TRI=mesh['t']

# ---- poses. Angles are degrees about Blender axes: +X swings a leg back and tips the head down.
def rot(x=0,y=0,z=0):
    r=math.radians
    return Quaternion((0,0,1),r(z))@Quaternion((0,1,0),r(y))@Quaternion((1,0,0),r(x))
def pose(angles,moves={},scales={}):
    for b in rig.pose.bones:
        q=rest[b.name].to_quaternion()
        b.rotation_quaternion=q.inverted()@angles.get(b.name,Quaternion())@q
        b.location=q.inverted()@Vector(moves.get(b.name,(0,0,0)))
        s=scales.get(b.name,1); b.scale=s if hasattr(s,'__len__') else (s,s,s)
    bpy.context.view_layer.update()
def grab(): return [rig.pose.bones[n].matrix.copy() for n in bones]
def paws(): return min((rig.pose.bones[k+s].tail.z for k in('f_paw','h_paw') for s in('.L','.R')))

def tails(a,lift,gather,wave,p,seg=0,curl=0,twist=0):
    for i in range(9):
        side=(i-4)/4
        for j in range(6):
            ph=p*TAU-j*.55-i*.35
            z=(gather*side if j==0 else curl)+wave*sin(ph)*(.4+.12*j)
            x=(lift if j==0 else seg)+wave*.5*cos(ph)*(.4+.1*j)
            a[f'tail{i}_{j}']=rot(x,0,z)
def fires(m,s,p,off=(0,0,0),size=1,bob=.08):
    for i in range(3):
        h=p*TAU+i*2.1
        m[f'orb{i}']=(off[0]+.05*cos(h),off[1]+.05*sin(h),off[2]+bob*sin(h)); s[f'orb{i}']=size*(1+.12*sin(h+1))
def bump(p,c,w): # smooth pulse around phase c
    d=abs((p-c+.5)%1-.5)/w
    return .5+.5*cos(math.pi*d) if d<1 else 0

def run(p):
    a,m,s={},{},{}
    for side,lag in(('.L',0),('.R',.09)):
        f=p-lag; h=p-lag*.8-.52
        # Reach forward at phase 0, push back at .5, fold while the leg returns.
        for q,up,low,paw,A,bias,K in((f,'f_up','f_low','f_paw',43,-2,78),(h,'h_up','h_low','h_paw',40,0,42)):
            fold=bump(q,.77,.30)
            a[up+side]=rot(bias-A*cos(TAU*q)-(12*fold if up=='h_up' else 0))
            a[low+side]=rot(K*fold+(6*sin(TAU*q)))
            a[paw+side]=rot(34*bump(q,.55,.2)+(-20*fold if up=='h_up' else 30*fold))
    arch=cos(TAU*(p-.27))
    a['hips']=rot(7*arch); a['spine']=rot(-7*arch); a['chest']=rot(-9*arch)
    a['neck']=rot(20+5*arch); a['head']=rot(-14+4*arch)
    for e in('.L','.R'): a['ear'+e]=rot(-28+4*sin(TAU*p))
    tails(a,-17,-9,5,p,seg=-3)
    m['hips']=(0,0,.05*cos(TAU*(p-.77))-.05)
    fires(m,s,p,(0,.35,0),.9)
    pose(a,m,s)

def pet(p):
    a,m,s={},{},{}
    lean=sin(TAU*p); nod=sin(TAU*2*p)
    a['chest']=rot(-3,0,2*lean); a['spine']=rot(0,0,2*lean)
    a['neck']=rot(-7+3*nod,5*lean,9*lean); a['head']=rot(-9+4*nod,15*lean,7*lean)
    for e,k in(('.L',1),('.R',-1)): a['ear'+e]=rot(-24+6*sin(TAU*2*p+k),k*14,0)
    # Tails lift and wag fast. Happy, nearly closed eyes.
    tails(a,3+3*nod,0,9,2*p,curl=0)
    s['eye.L']=s['eye.R']=(1,1,.1)
    fires(m,s,p,(0,0,.08),1.15,.12)
    pose(a,m,s)

def sleep(p):
    a,m,s={},{},{}
    breath=sin(TAU*p)
    drop=-.475+.010*breath
    m['hips']=(0,0,drop)
    a['hips']=rot(2); a['spine']=rot(3-1.2*breath,0,-7); a['chest']=rot(7+1.2*breath,0,-9)
    a['neck']=rot(66,0,-18); a['head']=rot(-66+1.5*breath,10,-22)
    for side,k in(('.L',1),('.R',-1)):
        a['f_up'+side]=rot(48,0,0); a['f_low'+side]=rot(-137,0,0); a['f_paw'+side]=rot(63)
        a['h_up'+side]=rot(-62,-10*k,0); a['h_low'+side]=rot(76); a['h_paw'+side]=rot(-52)
        a['ear'+side]=rot(-24,k*12,0)
    tails(a,-15,-2,1.2,p,seg=-6.5,curl=-7)
    s['eye.L']=s['eye.R']=(1,1,.06)
    fires(m,s,p,(0,.25,-.75),.55,.04)
    pose(a,m,s)

def sit(p):
    a,m,s={},{},{}; b=sin(TAU*p); m['hips']=(0,.10,-.375); a['hips']=rot(-34); a['spine']=rot(-4); a['chest']=rot(-4+b); a['neck']=rot(16); a['head']=rot(18+2*b,0,9*sin(TAU*p+.7))
    for side,k in(('.L',1),('.R',-1)): a['f_up'+side]=rot(40); a['f_low'+side]=rot(2); a['h_up'+side]=rot(-46,-9*k); a['h_low'+side]=rot(84); a['h_paw'+side]=rot(-6); a['ear'+side]=rot(4*sin(TAU*p+k))
    tails(a,16,2,5,p,seg=1); fires(m,s,p); pose(a,m,s)
def spin(p):
    a,m,s={},{},{}
    for q,u,l,side in((p,'f_up','f_low','.L'),(p+.5,'f_up','f_low','.R'),(p+.25,'h_up','h_low','.L'),(p+.75,'h_up','h_low','.R')): f=bump(q,.75,.3); a[u+side]=rot(-22*cos(TAU*q)-(12*f if u=='h_up' else 0)); a[l+side]=rot(48*f)
    a['spine']=rot(0,0,14); a['chest']=rot(0,0,14); a['neck']=rot(0,0,16); a['head']=rot(0,10,14); tails(a,-4,5,5,p,curl=7); fires(m,s,p,(0,0,.05),1.3,.12); pose(a,m,s)
def flip(p):
    a,m,s={},{},{}; crouch=min(1,bump(p,.1,.16)+bump(p,.93,.14)); tuck=bump(p,.5,.42); reach=bump(p,.24,.14)
    for side in('.L','.R'): a['f_up'+side]=rot(-22*crouch-58*tuck-26*reach); a['f_low'+side]=rot(42*crouch+92*tuck); a['f_paw'+side]=rot(-18*crouch+20*tuck); a['h_up'+side]=rot(-26*crouch-50*tuck+30*reach); a['h_low'+side]=rot(44*crouch+62*tuck-10*reach); a['h_paw'+side]=rot(-18*crouch); a['ear'+side]=rot(-22*tuck)
    a['spine']=rot(12*tuck); a['chest']=rot(12*tuck); a['neck']=rot(16*tuck-10*reach); a['head']=rot(12*tuck); m['hips']=(0,0,-.13*crouch); tails(a,-12*tuck,-3,4,p,seg=-4*tuck); fires(m,s,p,(0,0,0),1+.5*tuck); pose(a,m,s)
def dance(p): # prancing steps, tails open and close like a fan
    a,m,s={},{},{}; q=sin(TAU*p); n=abs(q); a['spine']=rot(0,0,7*q); a['chest']=rot(-4,3*q,8*q); a['neck']=rot(-4+5*n,0,-8*q); a['head']=rot(5*n,12*q,-7*q)
    for side,k in(('.L',1),('.R',-1)): up=max(0,q*k); hu=max(0,-q*k); a['f_up'+side]=rot(-52*up); a['f_low'+side]=rot(76*up); a['f_paw'+side]=rot(24*up); a['h_up'+side]=rot(-20*hu); a['h_low'+side]=rot(34*hu); a['h_paw'+side]=rot(-14*hu); a['ear'+side]=rot(6*q*k)
    tails(a,8*n,16*q*0+9*(n-.5),10,2*p); m['hips']=(0,0,.05*n-.02); fires(m,s,2*p,(0,0,.1),1.2,.14); pose(a,m,s)
def emote1(p): # sits and howls
    a,m,s={},{},{}; on=min(1,4*p,4*(1-p)); w=sin(TAU*7*p)*(.3<p<.8); m['hips']=(0,.10*on,-.375*on); a['hips']=rot(-34*on); a['spine']=rot(-4*on); a['chest']=rot(-6*on); a['neck']=rot((-14+1.5*w)*on); a['head']=rot((-42+3*w)*on)
    for side,k in(('.L',1),('.R',-1)): a['f_up'+side]=rot(40*on); a['f_low'+side]=rot(2*on); a['h_up'+side]=rot(-46*on,-9*k*on); a['h_low'+side]=rot(84*on); a['h_paw'+side]=rot(-6*on); a['ear'+side]=rot(-30*on)
    tails(a,16*on,2,4,p,seg=on); s['eye.L']=s['eye.R']=(1,1,1-.85*on); fires(m,s,p,(0,0,.25*on),1+.5*on); pose(a,m,s)
def emote2(p): # play bow with wagging tails, then a little pounce
    a,m,s={},{},{}; bow=min(1,6*p,max(0,(.72-p)*8)); up=bump(p,.84,.13); wag=sin(TAU*6*p)*bow; a['hips']=rot(20*bow,0,5*wag); a['spine']=rot(4*bow); a['neck']=rot(-26*bow); a['head']=rot(-14*bow,12*wag); m['hips']=(0,-.12*up,-.06*bow+.24*up)
    for side in('.L','.R'): a['f_up'+side]=rot(-64*bow-50*up); a['f_low'+side]=rot(6*bow+30*up); a['h_up'+side]=rot(-20*bow+34*up); a['h_low'+side]=rot(4*bow); a['h_paw'+side]=rot(-6*bow)
    tails(a,14*bow,3,5+13*bow,3*p); fires(m,s,p,(0,0,0),1+.4*up); pose(a,m,s)
def bumped(p):
    a,m,s={},{},{}; hit=bump(p,.12,.14); w=max(0,1-p)*sin(TAU*3.4*p); m['hips']=(0,.12*hit,-.04*hit); a['chest']=rot(-8*hit,4*w); a['neck']=rot(-16*hit,0,8*w); a['head']=rot(-18*hit,13*w,9*w)
    for side in('.L','.R'): a['f_up'+side]=rot(-26*hit); a['f_low'+side]=rot(16*hit); a['h_up'+side]=rot(-14*hit); a['h_low'+side]=rot(20*hit); a['ear'+side]=rot(-26*max(0,1-1.6*p))
    tails(a,12*hit,14*hit,9*max(0,1-p),3*p); s['eye.L']=s['eye.R']=(1,1,.3+.7*(p>.35)); fires(m,s,p,(0,.2*hit,.1*hit)); pose(a,m,s)
def snatch(p):
    a,m,s={},{},{}; d=bump(p,.45,.45); a['hips']=rot(15*d); a['chest']=rot(6*d); a['neck']=rot(38*d); a['head']=rot(-14*d-14*bump(p,.82,.18)); m['hips']=(0,0,-.10*d)
    for side in('.L','.R'): a['f_up'+side]=rot(-56*d); a['f_low'+side]=rot(66*d); a['f_paw'+side]=rot(-24*d); a['h_up'+side]=rot(-22*d); a['h_low'+side]=rot(14*d); a['h_paw'+side]=rot(-8*d)
    tails(a,6*d,0,5,p); fires(m,s,p); pose(a,m,s)
def offer(p): # sits and lifts a paw
    a,m,s={},{},{}; w=sin(TAU*2*p); m['hips']=(0,.10,-.375); a['hips']=rot(-34); a['chest']=rot(-4); a['neck']=rot(16); a['head']=rot(14+3*w,7*sin(TAU*p))
    for side,k in(('.L',1),('.R',-1)): a['f_up'+side]=rot(40); a['f_low'+side]=rot(2); a['h_up'+side]=rot(-46,-9*k); a['h_low'+side]=rot(84); a['h_paw'+side]=rot(-6)
    a['f_up.R']=rot(-22+12*w); a['f_low.R']=rot(22-8*w); a['f_paw.R']=rot(18); tails(a,16,2,5,p,seg=1); fires(m,s,p); pose(a,m,s)
def jump(p):
    a,m,s={},{},{}; u=math.sin(math.pi*p); t=1-2*p; a['hips']=rot(-15*t*u); a['neck']=rot(8*t*u)
    for side in('.L','.R'): a['f_up'+side]=rot(-52*u); a['f_low'+side]=rot(16*u); a['h_up'+side]=rot(46*u); a['h_low'+side]=rot(-6*u); a['ear'+side]=rot(-22*u)
    tails(a,-14*u,-6*u,3,p); fires(m,s,p,(0,.25*u,0)); pose(a,m,s)
def ground(fn,phases,rest_paw):
    """Shift a gallop so its lowest paw just touches the floor."""
    low=[]
    for p in phases: fn(p); low.append(paws())
    return rest_paw-min(low)
pose({}); rest_paw=paws()
def baked(fn,n,lift=0):
    fr=[]
    for i in range(n): fn(i/n); fr.append([Matrix.Translation((0,0,lift if k!='root' else 0))@m for k,m in zip(bones,grab())])
    return fr
def action(name,start,length,n):
    act=bpy.data.actions[name]; rig.animation_data.action=act; rig.animation_data.action_slot=act.slots[0]; fr=[]
    for i in range(n):
        t=start+length*i/n; scene.frame_set(int(t),subframe=t%1); fr.append(grab())
    rig.animation_data.action=None; return fr
idle=action('Idle',1,180,60); walk=action('Walk',1,36,24)
walk=[[m if n=='root' else Matrix.Translation((0,0,.06))@m for n,m in zip(bones,f)] for f in walk]
lift=ground(run,[i/24 for i in range(24)],rest_paw)
clips=[px.clip('idle',6,0,idle),px.clip('walk',1.2,1.19,walk),px.clip('run',.55,2.5,baked(run,24,lift)),
       px.clip('pet',1.7,0,baked(pet,34)),px.clip('sleep',4,0,baked(sleep,24)),px.clip('sit',3,0,baked(sit,30)),px.clip('spin',.55,0,baked(spin,16)),px.clip('flip',1.15,0,baked(flip,36)),px.clip('dance',1,0,baked(dance,24)),px.clip('emote1',3.6,0,baked(emote1,60)),px.clip('emote2',2.6,0,baked(emote2,52)),px.clip('bump',.9,0,baked(bumped,24)),px.clip('grab',.8,0,baked(snatch,22)),px.clip('offer',2,0,baked(offer,24)),px.clip('jump',.5,0,baked(jump,14))]
MOVES=[('dance',.25,-25,8),('dance',.75,-25,8),('emote1',.5,-60,6),('emote2',.4,-80,6),('emote2',.84,-80,6),('bump',.13,-80,6),('grab',.45,-70,6),('offer',.12,-30,8)]
if CLIPS: px.reclip(out,table,clips,'-' if prev=='-' else os.path.join(prev,'kitsune-moves.png'),MOVES,span=2.7,look=1.0); sys.stdout.flush(); os._exit(0)
px.write(out,table,clips,mesh); sc.write_texture(out.replace('.pet','.tex'),img)
print('RUN lift',round(lift,3),'rest paw',round(rest_paw,3))

# ---- wheel icon: head, ears and face marks
face={bones.index(n) for n in bones if n in('head','ear.L','ear.R','eye.L','eye.R')}
keep=[max(w,key=lambda a:a[1])[0] in face for w in W]
px.icon(os.path.join(os.path.dirname(out),'kitsune-icon.pet'),mesh['v'],mesh['n'],mesh['uv'],[i for t in range(0,len(TRI),3) if all(keep[j] for j in TRI[t:t+3]) for i in TRI[t:t+3]])
if prev!='-':
    get=lambda n,i: next(c for c in clips if c['name']==n)['frames'][i]
    px.preview(os.path.join(prev,'kitsune.json'),table,clips,mesh)
    sc.picture(os.path.join(prev,'kitsune.png'),mesh,img,[(get('idle',0),-35,8),(get('idle',0),0,3),(get('idle',0),-90,4),(get('idle',0),150,12),(get('walk',5),-60,5),(get('run',6),-90,4),(get('pet',5),-30,8),(get('sleep',5),-40,20),(get('sit',3),-90,4),(get('sit',3),-30,8),(get('spin',3),-50,10),(get('flip',18),-90,5)],px.unity,span=2.7,look=1.05)
