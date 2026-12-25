# Sculpts smooth bodies from soft blended shapes, paints a texture for them and adds small solid fur tufts.
# Everything here is in Unity space: X right, Y up, Z forward.
import bpy, math, gzip, struct, os
import numpy as np, openvdb
from mathutils import Vector
from mathutils.bvhtree import BVHTree
MARGIN=1.5
TAU=2*math.pi
A=lambda *v: np.array(v,float)
def unit(v): return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-9)
def hexc(h): return np.array([int(h[i:i+2],16)/255 for i in(0,2,4)])
def mix(a,b,t): t=np.asarray(t)[...,None]; return a*(1-t)+b*t
def step(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)

# ---- noise
def _hash(i):
    i=i.astype(np.int64); h=(i[...,0]*374761393+i[...,1]*668265263+i[...,2]*2147483647)&0xffffffff
    h=((h^(h>>13))*1274126177)&0xffffffff; return ((h^(h>>16))&0xffff)/65535
def noise(p):
    i=np.floor(p); f=p-i; f=f*f*(3-2*f); r=0
    for c in range(8):
        o=np.array([c&1,c>>1&1,c>>2&1]); r=r+_hash(i+o)*np.prod(np.where(o,f,1-f),-1)
    return r
def strands(p,d,freq,stretch=9):
    along=(p*d).sum(-1,keepdims=True); q=(p-d*along*(1-1/stretch))*freq
    return .6*noise(q+7)+.4*noise(q*2.1+31)

# ---- shapes
def euler(x=0,y=0,z=0):
    x,y,z=(math.radians(a) for a in(x,y,z)); c,s=math.cos,math.sin
    X=A([1,0,0],[0,c(x),-s(x)],[0,s(x),c(x)]); Y=A([c(y),0,s(y)],[0,1,0],[-s(y),0,c(y)]); Z=A([c(z),-s(z),0],[s(z),c(z),0],[0,0,1])
    return Y@X@Z
class Shape:
    def __init__(s,bone,k=.02,color=(1,1,1),axis=(0,-.4,-1),sub=False,t=(0,0)):
        s.bone,s.k,s.color,s.axis,s.sub,s.t=bone,k,np.array(color,float),unit(np.array(axis,float)),sub,t
class Ball(Shape):
    def __init__(s,bone,at,r,turn=(0,0,0),**k):
        super().__init__(bone,**k); s.c=np.array(at,float); s.r=np.array(r if hasattr(r,'__len__') else (r,)*3,float); s.R=euler(*turn)
        s.lo,s.hi=s.c-s.r.max(),s.c+s.r.max()
    def d(s,p):
        q=(p-s.c)@s.R; a=np.linalg.norm(q/s.r,axis=-1); b=np.linalg.norm(q/s.r**2,axis=-1); return np.where(b>1e-9,a*(a-1)/np.maximum(b,1e-9),-s.r.min())
    def along(s,p): return np.zeros(p.shape[:-1])
class Limb(Shape):
    """Tapered tube. flat squeezes it along the given direction."""
    def __init__(s,bone,a,b,ra,rb,flat=None,by=1,**k):
        k.setdefault('axis',np.array(b,float)-np.array(a,float)); super().__init__(bone,**k)
        s.a,s.b,s.ra,s.rb=np.array(a,float),np.array(b,float),ra,rb; s.flat=None if flat is None else unit(np.array(flat,float)); s.by=by
        m=max(ra,rb); s.lo,s.hi=np.minimum(s.a,s.b)-m,np.maximum(s.a,s.b)+m
    def along(s,p): u=s.b-s.a; return np.clip(((p-s.a)@u)/(u@u),0,1)
    def d(s,p):
        h=s.along(p)[...,None]; v=p-s.a-(s.b-s.a)*h
        if s.flat is not None: v=v+s.flat*((v@s.flat)[...,None]*(s.by-1))
        return (np.linalg.norm(v,axis=-1)-(s.ra+(s.rb-s.ra)*h[...,0]))*(1 if s.flat is None else .8)
def lock(bone,pts,radii,t0=0,**k):
    """A curved strand: smooth path through the points, given as a chain of tubes."""
    pts=[np.array(p,float) for p in pts]; n=len(pts); out=[]; steps=3*(n-1); path=[]; rad=[]
    for i in range(steps+1):
        u=i/3; j=min(int(u),n-2); f=u-j; p0,p1,p2,p3=pts[max(j-1,0)],pts[j],pts[j+1],pts[min(j+2,n-1)]
        path.append(.5*(2*p1+(p2-p0)*f+(2*p0-5*p1+4*p2-p3)*f*f+(3*p1-p0-3*p2+p3)*f**3)); rad.append(radii[j]*(1-f)+radii[j+1]*f)
    for i in range(steps): out.append(Limb(bone,path[i],path[i+1],rad[i],rad[i+1],t=(t0+(1-t0)*i/steps,t0+(1-t0)*(i+1)/steps),**k))
    return out

class Part:
    def __init__(s,name,shapes,voxel,tris,paint,blend=.02,fur=None,uvscale=1,smooth=2):
        s.name,s.shapes,s.voxel,s.tris,s.paint,s.blend,s.fur,s.uvscale,s.smooth=name,shapes,voxel,tris,paint,blend,fur,uvscale,smooth
    def field(s,p):
        r=None
        for q in s.shapes:
            d=q.d(p)
            if r is None: r=d; continue
            if q.sub: h=np.clip(.5-.5*(r+d)/q.k,0,1); r=r*(1-h)-d*h+q.k*h*(1-h)
            else: h=np.clip(.5+.5*(d-r)/q.k,0,1); r=d*(1-h)+r*h-q.k*h*(1-h)
        return r
    def sculpt(s):
        solid=[q for q in s.shapes if not q.sub]
        lo=np.min([q.lo for q in solid],0)-.02-3*s.voxel; hi=np.max([q.hi for q in solid],0)+.02+3*s.voxel
        n=np.ceil((hi-lo)/s.voxel).astype(int)+1
        g=np.stack(np.meshgrid(*[lo[i]+np.arange(n[i])*s.voxel for i in range(3)],indexing='ij'),-1)
        f=np.concatenate([s.field(c) for c in np.array_split(g,max(1,n[0]//12))]).astype('f4')
        grid=openvdb.FloatGrid(1.); grid.copyFromArray(np.minimum(f,1)); pts,tri,quad=grid.convertToPolygons(0)
        pts=pts*s.voxel+lo
        me=bpy.data.meshes.new(s.name); me.from_pydata(pts.tolist(),[],[list(map(int,q)) for q in quad]+[list(map(int,q)) for q in tri])
        o=bpy.data.objects.new(s.name,me); bpy.context.collection.objects.link(o)
        if s.smooth: m=o.modifiers.new('s','SMOOTH'); m.factor=.5; m.iterations=s.smooth
        count=sum(len(p.vertices)-2 for p in me.polygons)
        m=o.modifiers.new('d','DECIMATE'); m.ratio=min(1,s.tris/count); m.use_collapse_triangulate=True
        e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); em=e.to_mesh(); em.calc_loop_triangles()
        V=np.array([v.co for v in em.vertices]); T=np.array([t.vertices for t in em.loop_triangles]); e.to_mesh_clear(); bpy.data.objects.remove(o)
        h=s.voxel; G=np.stack([s.field(V+np.eye(3)[i]*h)-s.field(V-np.eye(3)[i]*h) for i in range(3)],-1); s.N=unit(G)
        c=np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]]); flip=(c*s.N[T].sum(1)).sum(-1)<0; T[flip]=T[flip][:,::-1]
        s.V,s.T=V,T
        D=np.stack([q.d(V) for q in solid],-1); w=np.exp(-np.maximum(D-D.min(-1,keepdims=True),0)/(s.blend*.35)); w/=w.sum(-1,keepdims=True)
        s.color=w@np.array([q.color for q in solid]); s.dir=unit(w@np.array([q.axis for q in solid]))
        s.t=sum(w[:,i]*(q.t[0]+(q.t[1]-q.t[0])*q.along(V)) for i,q in enumerate(solid))
        s.W=[]
        for row in w:
            b={}
            for x,q in zip(row,solid):
                for bone,share in (q.bone.items() if isinstance(q.bone,dict) else ((q.bone,1),)): b[bone]=b.get(bone,0)+x*share
            b=sorted(b.items(),key=lambda a:-a[1])[:4]; tot=sum(a[1] for a in b); s.W.append([(i,x/tot) for i,x in b if x/tot>.004])
            z=sum(a[1] for a in s.W[-1]); s.W[-1]=[(i,x/z) for i,x in s.W[-1]]
        return s
class Raw(Part):
    """An existing mesh, coloured per vertex."""
    def __init__(s,name,V,N,T,W,color,dir,t,paint,fur=None,uvscale=1):
        s.name,s.V,s.N,s.T,s.W,s.color,s.dir,s.t,s.paint,s.fur,s.uvscale=name,np.array(V,float),np.array(N,float),np.array(T),W,np.array(color,float),unit(np.array(dir,float)),np.array(t,float),paint,fur,uvscale
    def sculpt(s): return s

def unwrap(parts,size):
    V=[];T=[]
    for p in parts: T.append(p.T+sum(map(len,V))); V.append(p.V*p.uvscale*60) # Blender ignores tiny faces
    V=np.concatenate(V); T=np.concatenate(T)
    me=bpy.data.meshes.new('uv'); me.from_pydata(V.tolist(),[],T.tolist()); o=bpy.data.objects.new('uv',me); bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active=o; o.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=0,area_weight=.2,correct_aspect=False,scale_to_bounds=False)
    bpy.ops.uv.pack_islands(margin_method='FRACTION',margin=MARGIN/size,rotate=True)
    bpy.ops.object.mode_set(mode='OBJECT'); uv=np.empty(len(T)*6); me.uv_layers.active.data.foreach_get('uv',uv); uv=uv.reshape(-1,3,2)
    loops=np.empty(len(T)*3,int); me.loops.foreach_get('vertex_index',loops); loops=loops.reshape(-1,3); bpy.data.objects.remove(o)
    assert (loops==T).all(); return uv

def occlusion(parts,rays=40,reach=.13):
    V=[];T=[]
    for p in parts: T.append(p.T+sum(map(len,V))); V.append(p.V)
    tree=BVHTree.FromPolygons(np.concatenate(V).tolist(),np.concatenate(T).tolist()); rng=np.random.default_rng(1)
    r=unit(rng.normal(size=(rays,3)))
    for p in parts:
        p.ao=np.empty(len(p.V))
        for i,(v,n) in enumerate(zip(p.V,p.N)):
            o=Vector(v+n*reach*.023); s=0
            for q in unit(n*1.02+r):
                h=tree.ray_cast(o,Vector(q),reach)[3]; s+=1 if h is None else (h/reach)**.7
            p.ao[i]=s/rays

def paint(parts,uv,size):
    img=np.zeros((size,size,3)); done=np.zeros((size,size),bool); k=0
    for p in parts:
        attr=np.concatenate([p.V,p.N,p.color,p.dir,p.ao[:,None],p.t[:,None]],1); xs,ys,vals=[],[],[]
        for t in p.T:
            c=uv[k]*size-.5; k+=1; lo=np.floor(c.min(0)-1).astype(int); hi=np.ceil(c.max(0)+1).astype(int); lo=np.maximum(lo,0); hi=np.minimum(hi,size-1)
            X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1)); a,b,d=c
            det=(b[0]-a[0])*(d[1]-a[1])-(d[0]-a[0])*(b[1]-a[1])
            if abs(det)<1e-9: continue
            u=((X-a[0])*(d[1]-a[1])-(d[0]-a[0])*(Y-a[1]))/det; v=((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/det
            e=.6*max(np.ptp(c[:,0]),np.ptp(c[:,1]))/abs(det); m=(u>=-e)&(v>=-e)&(u+v<=1+e); m&=~done[Y,X]|((u>=0)&(v>=0)&(u+v<=1)) if m.any() else m
            if not m.any(): continue
            u=u[m];v=v[m]; xs.append(X[m]);ys.append(Y[m]);vals.append(np.outer(1-u-v,attr[t[0]])+np.outer(u,attr[t[1]])+np.outer(v,attr[t[2]])); done[ys[-1],xs[-1]]=True
        if not xs: continue
        x,y,a=np.concatenate(xs),np.concatenate(ys),np.concatenate(vals)
        col=p.paint(a[:,:3],unit(a[:,3:6]),a[:,6:9],unit(a[:,9:12]),np.clip(a[:,12],0,1),a[:,13]); img[y,x]=np.clip(finish(np.clip(col,0,1),a[:,:3],unit(a[:,3:6]),np.clip(a[:,12],0,1),getattr(p,'light',1)),0,1)
    print('TEXTURE used %.0f%%'%(done.mean()*100))
    for _ in range(12): # bleed past the seams so distant versions stay clean
        if done.all(): break
        acc=np.zeros_like(img); n=np.zeros((size,size))
        for dy,dx in((0,1),(0,-1),(1,0),(-1,0)):
            q=np.roll(done,(dy,dx),(0,1)); acc+=np.roll(img,(dy,dx),(0,1))*q[...,None]; n+=q
        new=~done&(n>0); img[new]=acc[new]/n[new][:,None]; done|=new
    img[~done]=img[done].mean(0); return img

def finish(rgb,P,N,ao,k=1):
    """Soft light in the paint: warm from above, cool bounce below, a lit edge where the shape curves out, a little more colour."""
    up=N[:,1]*.5+.5; warm=np.array([1.07,1.02,.96]); cool=np.array([.86,.89,1.0]); t=(cool*(1-up[:,None])+warm*up[:,None]); r=rgb*(1+(t-1)*k)
    edge=np.clip((ao-.80)*4,0,1)*np.clip(N[:,1]*.6+.5,0,1); r=r+(1-r)*(.10*k*edge)[:,None]*np.clip(rgb*1.6,.15,1)
    grey=r.mean(-1,keepdims=True); return grey+(r-grey)*(1+.13*k)

def shade(rgb,ao,tint,depth=.62):
    """Creases darken towards a warm tint, not grey."""
    k=np.clip(ao*1.12,0,1)**1.3; return rgb*mix(np.array(tint,float)*(1-depth)+0*rgb,np.ones(3)+0*rgb,k)

def build(parts,size=1024,seed=2,reach=.13):
    for p in parts: p.sculpt()
    occlusion(parts,reach=reach); uv=unwrap(parts,size); img=paint(parts,uv,size)
    V,N,UV,W,T,PART=[],[],[],[],[],[]; k=0; rng=np.random.default_rng(seed)
    for pi,p in enumerate(parts):
        seen={}
        for t in p.T:
            for c in range(3):
                key=(t[c],*np.round(uv[k][c],5))
                if key not in seen: seen[key]=len(V); V.append(p.V[t[c]]); N.append(p.N[t[c]]); UV.append(uv[k][c]); W.append(p.W[t[c]]); PART.append(pi)
                T.append(seen[key])
            k+=1
        if p.fur:
            count,length,width,lift=p.fur[:4]; mask=p.fur[4] if len(p.fur)>4 else None; q=p.V[p.T]; area=np.linalg.norm(np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]),axis=1)
            if mask is not None: area=area*mask(q.mean(1),p.N[p.T].mean(1))
            for f in rng.choice(len(p.T),count,p=area/area.sum()):
                b=rng.dirichlet((1,1,1)); i=p.T[f]; at=b@p.V[i]; n=unit(b@p.N[i]); d=b@p.dir[i]+rng.normal(size=3)*.22; d=unit(d-n*(d@n)); s=np.cross(n,d); L=length*rng.uniform(.6,1.25); w=width*rng.uniform(.7,1.2)
                u=b@uv[k-len(p.T)+f]; base=len(V); near=p.W[i[b.argmax()]]
                for pt,nn in((at-s*w-n*.002,n),(at+s*w-n*.002,n),(at+unit(d+n*lift)*L,unit(n+d*.35))): V.append(pt);N.append(nn);UV.append(u);W.append(near);PART.append(pi)
                T+= [base,base+1,base+2,base,base+2,base+1]
    print('BUILT verts',len(V),'tris',len(T)//3); assert len(V)<65000
    return dict(v=[tuple(x) for x in V],n=[tuple(x) for x in N],uv=[tuple(x) for x in UV],w=W,t=[int(i) for i in T],part=PART),img

def write_layer(path,rgba):
    """A repeating picture with see-through parts."""
    with open(path,'wb') as f: f.write(gzip.compress(struct.pack('<i',-len(rgba))+(np.clip(rgba,0,1)*255).round().astype('u1').tobytes(),9,mtime=0))
    print('WROTE',os.path.basename(path),os.path.getsize(path))

def write_texture(path,img):
    with open(path,'wb') as f: f.write(gzip.compress(struct.pack('<i',len(img))+(img*255).round().astype('u1').tobytes(),9,mtime=0))
    print('WROTE',os.path.basename(path),os.path.getsize(path))

def picture(path,mesh,img,shots,unity,cell=400,cols=4,span=.8,look=.3):
    s=bpy.context.scene
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    n=len(img); im=bpy.data.images.new('t',n,n); im.pixels.foreach_set(np.concatenate([img,np.ones((n,n,1))],-1).astype('f4').ravel()); im.pack()
    m=bpy.data.materials.new('m'); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Roughness'].default_value=.8; x=m.node_tree.nodes.new('ShaderNodeTexImage'); x.image=im; m.node_tree.links.new(x.outputs[0],b.inputs[0])
    V=np.c_[np.array(mesh['v']),np.ones(len(mesh['v']))]; bi=np.zeros((len(V),4),int); bw=np.zeros((len(V),4))
    for i,w in enumerate(mesh['w']):
        for k,(j,q) in enumerate(w): bi[i,k]=j;bw[i,k]=q
    rows=math.ceil(len(shots)/cols); T=np.array(mesh['t']).reshape(-1,3)[:,::-1]; UV=np.array(mesh['uv'])
    for i,(world,yaw,pitch) in enumerate(shots):
        M=np.array([np.array(unity(a)@c) for a,c in zip(world,mesh['bind'])]); P=sum(np.einsum('nij,nj->ni',M[bi[:,k]],V)[:,:3]*bw[:,k:k+1] for k in range(4))
        P=P-A(0,look,0); P=P@euler(0,yaw,0).T@euler(pitch,0,0).T; P=np.stack([-P[:,0]+(i%cols-(cols-1)/2)*span*-1,-P[:,2],P[:,1]-(i//cols-(rows-1)/2)*span],-1)
        me=bpy.data.meshes.new('p'); me.from_pydata(P.tolist(),[],T.tolist()); l=me.uv_layers.new(); l.data.foreach_set('uv',UV[T].ravel()); me.polygons.foreach_set('use_smooth',[True]*len(T)); me.materials.append(m)
        o=bpy.data.objects.new('p',me); s.collection.objects.link(o)
    cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); s.collection.objects.link(cam); cam.location=(0,-8,0); cam.rotation_euler=(math.pi/2,0,0); cam.data.type='ORTHO'; cam.data.ortho_scale=span*max(cols,rows*1.0); s.camera=cam
    for at,e in(((-3,-5,5),420),((5,-4,1),110)):
        L=bpy.data.objects.new('l',bpy.data.lights.new('l','AREA')); L.data.energy=e; L.data.size=2; L.location=at; L.rotation_euler=(-Vector(at)).to_track_quat('-Z','Y').to_euler(); s.collection.objects.link(L)
    w=s.world or bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.32,.42,.52,1); w.node_tree.nodes['Background'].inputs[1].default_value=.75
    s.view_settings.view_transform='Standard'; s.render.engine='BLENDER_EEVEE'; s.render.resolution_x=cell*cols; s.render.resolution_y=cell*rows; s.render.filepath=path; bpy.ops.render.render(write_still=True)
