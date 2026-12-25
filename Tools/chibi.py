# Shared pieces for the small people pets. They use the bunny boy's joints and animations.
import sys, os, math
import numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import petexport as px, sculpt as sc, bunny as b
from mathutils import Matrix
from sculpt import Ball,Limb,Part,lock,noise,strands,shade,step,mix,hexc,unit
X,at,C,HD,CH,HP=b.X,b.at,b.C,b.HD,b.CH,b.HP; sin,cos,TAU=math.sin,math.cos,2*math.pi

def face(skin,blush,brow,brows,mouth,line='2b1e36',extra=None,lash=.55,blushes=.45):
    """brows(u) gives eyebrow height across the eye, u from -1 (nose side) to 1. mouth(P,h) paints the mouth."""
    skin,blush=hexc(skin),hexc(blush)
    def f(P,N,c,d,ao,t):
        h=P-C; x,y,z=h.T; ax=np.abs(x); f=z>.03; r=np.ones((len(P),3))*skin
        r=mix(r,blush,blushes*np.exp(-((ax-.074)/.024)**2-((y+.052)/.014)**2)*f); r=mix(r,blush,.3*np.exp(-(x/.012)**2-((y+.034)/.01)**2)*f)
        near=np.zeros(len(P))
        if extra: r=extra(r,h,f)
        for s in(-1,1):
            u=(x*s-.058)/.034; lid=y+.022-(.034-.017*u*u); r=mix(r,hexc(line),step(.0055,.0032,np.abs(lid))*step(1.1,1.,np.abs(u))*f*(.45+lash))
            w=brows[0]+brows[1]*u+brows[2]*u*u; r=mix(r,hexc(brow),step(brows[3],brows[3]*.6,np.abs(y-w))*step(.95,.8,np.abs(u))*f)
            r=mix(r,skin*.7,.5*step(.0022,.001,np.abs(y+.022+(.029-.012*u*u)))*step(.7,.5,np.abs(u))*f)
            v=(x*s-.058)/.027; near=np.maximum(near,step(.05,.038,np.hypot(x*s-.058,y+.022))*f); r=mix(r,hexc(line),step(.0032,.0018,np.abs(y+.030-.010*(1-v*v)))*step(1.08,.95,np.abs(v))*f)
        r=mouth(r,x,y,f); return shade(r,np.maximum(ao,near),(.93,.6,.55),.7)
    return f
def eye(s,light,dark,lid,lidskin):
    """lid is the height where the eyelid starts; lower looks sleepier or grumpier."""
    c=np.array(at('eye.'+('R' if s>0 else 'L')))
    def f(P,N,col,d,ao,t):
        x,y=P[:,0]-c[0],P[:,1]-c[1]; ex,ey=x+.002*s,y+.001; r=np.hypot(ex/.0175,ey/.0235); k=np.ones((len(P),3))*hexc('fffcfa'); k=mix(k,hexc('c9c2d0'),step(.006,.024,y))
        i=mix(hexc(light),hexc(dark),np.clip(.42+ey/.04,0,1)); i=mix(i,hexc(dark)*.45,step(.8,.97,r)); i=mix(i,hexc('15121f'),step(.46,.36,np.hypot(ex/.0175,ey/.021))); k=mix(k,i,step(1.03,.97,r))
        k=mix(k,np.ones(3),step(1.1,.9,np.hypot((x+.0065)/.0054,(y-.007)/.0062))); k=mix(k,np.ones(3),.85*step(1.15,.85,np.hypot((x-.0065)/.003,(y+.011)/.0035)))
        edge=y-(lid[0]+lid[1]*x*s/.03); k=mix(k,hexc(lidskin),step(-.001,.001,edge)); return mix(k,hexc('2b1e26'),step(.0028,.0014,np.abs(edge)))
    return f
def eyes(light,dark,lid,lidskin): return [Part('eye'+e,[Ball(X('eye.'+e),at('eye.'+e,0,0,-.013),(.031,.031,.0165),(0,24*x,0),k=.001)],.0022,420,eye(x,light,dark,lid,lidskin),uvscale=2.4) for e,x in(('L',-1),('R',1))]
def hands(skin,grow=1,out=0):
    S=[]
    def at(n,x=0,y=0,z=0): return b.at(n,x+(out if n[-1]=='R' else -out),y-.55*out,z)
    for s,x in(('L',-1),('R',1)):
        h=X('hand.'+s); S+=[Limb(h,at('hand.'+s,.008*x,-.006,.002),at('hand.'+s,.042*x,-.032,.008),.026*grow,.030*grow,flat=(.3*x,.6,.3),by=1.25,k=.01),Limb(h,at('hand.'+s,.026*x,-.012,.018),at('hand.'+s,.040*x,-.012,.046),.0125*grow,.011*grow,k=.008)]
        for k in range(3): S.append(Limb(h,at('hand.'+s,.048*x,-.036,-.012+.016*k),at('hand.'+s,.066*x,-.050,-.012+.017*k),.0125*grow,.0105*grow,k=.004))
    return Part('hands',S,.0026,900,lambda P,N,c,d,ao,t: shade(np.ones((len(P),3))*hexc(skin),ao,(.9,.58,.5),.65),blend=.02)
def cloth(lo,hi,weave=1): 
    def f(P): return mix(hexc(lo),hexc(hi),np.clip(.3+noise(P*np.array([26,15,26]))*.6+.10*weave*np.sin(P[:,1]*1300)*np.sin(np.arctan2(P[:,0],P[:,2])*150),0,1))
    return f
def finish(key,parts,yaw=None):
    out,prev=b.out,b.prev; mesh,img=sc.build(parts,1024); mesh['bind']=[px.unity(Matrix.Translation(b.bl(r))).inverted() for r in b.rest]
    px.write(out,b.table,b.clips,mesh); sc.write_texture(out.replace('.pet','.tex'),img); T=mesh['t']; hb={X(n) for n in('head','eye.L','eye.R')}; names=[p.name for p in parts]
    ok=[names[mesh['part'][i]] in('face','hair','eyeL','eyeR','headset','mic') and max(w,key=lambda a:a[1])[0] in hb and mesh['v'][i][1]>C[1]-(.119 if names[mesh['part'][i]]=='face' else 9) for i,w in enumerate(mesh['w'])]
    px.icon(os.path.join(b.folder,key+'-icon.pet'),mesh['v'],mesh['n'],mesh['uv'],[i for k in range(0,len(T),3) if all(ok[j] for j in T[k:k+3]) for i in T[k:k+3]])
    if prev!='-':
        get=lambda n,i: next(c for c in b.clips if c['name']==n)['frames'][i]
        sc.picture(os.path.join(prev,key+'.png'),mesh,img,[(get('idle',0),-30,6),(get('idle',0),0,3),(get('idle',0),-90,4),(get('idle',0),160,8),(get('walk',2),-60,5),(get('pet',5),-20,6),(get('sleep',5),-40,12),(get('sit',3),-30,10)],px.unity,span=.76,look=.33)
