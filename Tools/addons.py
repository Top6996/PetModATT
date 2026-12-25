# blender -b --python addons.py -- <output folder>/x.pet <preview dir or ->     Parts for fused pets, and the pet house.
# blender -b --python outfits.py -- <output folder>/x.pet <preview dir or ->     Things pets can wear. Each is one small model.
# Hats sit on y=0 with a head opening of radius 1. Glasses are 1 wide per eye spacing. Neck pieces wrap a neck of radius 1.
import sys,os,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from mathutils import Matrix
import petexport as px, sculpt as sc
from sculpt import Ball,Limb,Part,Shape,lock,noise,strands,shade,step,mix,hexc,unit
out,prev=sys.argv[sys.argv.index('--')+1:][:2]; folder=os.path.dirname(out); sin,cos,TAU=math.sin,math.cos,2*math.pi; only=os.environ.get('ONLY','').split(',') if os.environ.get('ONLY') else None
class Tube(Shape):
    """A tapered upright drum: radius r0 at y0 to r1 at y1, optionally hollow, squeezed by z."""
    def __init__(s,y0,y1,r0,r1,wall=None,at=(0,0),sz=1,rnd=.02,**k):
        super().__init__(0,**k); s.y0,s.y1,s.r0,s.r1,s.w,s.at,s.sz,s.rnd=y0,y1,r0,r1,wall,at,sz,rnd; m=max(r0,r1)+.05; s.lo=np.array((at[0]-m,y0-.05,at[1]-m)); s.hi=np.array((at[0]+m,y1+.05,at[1]+m))
    def along(s,p): return np.clip((p[...,1]-s.y0)/(s.y1-s.y0),0,1)
    def d(s,p):
        r=np.hypot(p[...,0]-s.at[0],(p[...,2]-s.at[1])/s.sz); q=r-(s.r0+(s.r1-s.r0)*s.along(p)); q=np.abs(q)-s.w if s.w else q; h=np.maximum(s.y0-p[...,1],p[...,1]-s.y1); a,b=q+s.rnd,h+s.rnd; return np.minimum(np.maximum(a,b),0)+np.hypot(np.maximum(a,0),np.maximum(b,0))-s.rnd
def ring(R,r,y=0,tilt=0,n=22,z=1,k=.03,wob=0):
    f=lambda a:(R*sin(a),y+tilt*cos(a)+wob*sin(5*a),R*z*cos(a)); return [Limb(0,f(TAU*i/n),f(TAU*(i+1)/n),r*(1+.0),r,k=k,t=(i/n,(i+1)/n)) for i in range(n)]
plain=lambda lo,hi,tint=(.45,.4,.55),amt=1: lambda P,N,c,d,ao,t: shade(mix(hexc(lo),hexc(hi),np.clip(.35+.5*(noise(P*9)-.5)*amt+.3*noise(P*34)*amt+.12*N[:,1],0,1)),ao,tint,.62)
fluff=lambda P,N,c,d,ao,t: shade(mix(hexc('d5d9ea'),np.ones(3),np.clip(.2+strands(P,unit(N+.4),26,3)*1.1,0,1)),ao,(.62,.62,.8),.6)
def knit(lo,hi,stripe=None):
    def f(P,N,c,d,ao,t):
        a=np.arctan2(P[:,0],P[:,2]); k=.5+.5*np.sin(a*46+3*np.sin(P[:,1]*60)); r=mix(hexc(lo),hexc(hi),np.clip(.2+.65*k+.2*noise(P*20),0,1))
        if stripe: r=mix(r,hexc(stripe)*(.85+.15*k)[:,None],step(.1,.25,np.sin(t*TAU*5.5)))
        return shade(r,ao,(.45,.4,.55),.62)
    return f
def felt(lo,hi,band,by=(.02,.22),buckle=None):
    def f(P,N,c,d,ao,t):
        r=mix(hexc(lo),hexc(hi),np.clip(.25+.6*noise(P*30)+.12*N[:,1],0,1)); R=np.hypot(P[:,0],P[:,2]); m=step(by[0]-.015,by[0]+.015,P[:,1])*step(by[1]+.015,by[1]-.015,P[:,1])*(R<1.16); r=mix(r,hexc(band)*(.85+.25*noise(P*50))[:,None],m)
        if buckle: q=np.maximum(np.abs(P[:,0])/.17,np.abs(P[:,1]-(by[0]+by[1])/2)/.13); r=mix(r,hexc(buckle),step(.07,.03,np.abs(q-.9))*(P[:,2]>0))
        return shade(r,ao,(.4,.35,.5),.62)
    return f
gold=lambda P,N,c,d,ao,t: shade(mix(hexc('b8740f'),hexc('ffe98a'),np.clip(N[:,1]*.3+N[:,2]*.18+.45+.3*(noise(P*12)-.5),0,1)),ao,(.6,.38,.2),.5)
gem=lambda lo,hi: lambda P,N,c,d,ao,t: mix(hexc(lo),hexc(hi),np.clip(N[:,1]*.5+.5+.3*(noise(P*26)-.5),0,1))
def star(P,cells,pos,size): # painted five-point stars
    m=np.zeros(len(P))
    for (a0,y0) in pos: a=np.arctan2(P[:,0],P[:,2]); u=((a-a0+math.pi)%TAU-math.pi)*np.hypot(P[:,0],P[:,2]); v=P[:,1]-y0; th=np.arctan2(u,v); rr=np.hypot(u,v); m=np.maximum(m,step(1.12,.94,rr/(size*(.62+.38*np.cos(5*th)))))
    return m
def sphere(at,r,**k): return Ball(0,at,r,**k)
G={}
furp=lambda lo,hi,tip=None,frm=.6: lambda P,N,c,d,ao,t:(lambda r: shade(mix(r,hexc(tip),step(frm,frm+.2,t)) if tip else r,ao,(.55,.42,.5),.6))(mix(hexc(lo),hexc(hi),np.clip(.15+strands(P,d,16,7)*1.1,0,1)))
def earpair(w,h,out,lo,hi,tip,inside,frm=.6,round_=False):
    S=[];I=[]
    for x in(-1,1): S+=[Limb(0,(x*.56,-.10,0),(x*(.56+out),h*.55,-.06),w,w*(.85 if round_ else .55),flat=(0,.1,1),by=2.4,k=.05,t=(0,.55)),Limb(0,(x*(.56+out),h*.55,-.06),(x*(.60+out*1.4),h,-.10),w*(.85 if round_ else .55),.03 if not round_ else w*.4,flat=(0,.1,1),by=2.4,k=.05,t=(.55,1))]
    P=lambda P,N,c,d,ao,t: mix(furp(lo,hi,tip,frm)(P,N,c,d,ao,t),shade(mix(hexc(inside)*.8,hexc(inside),strands(P,d,18,6)),ao,(.6,.4,.45)),.95*step(.62,.45,np.abs(np.abs(P[:,0])-(.56+out*np.clip(P[:,1]/h/.55,0,1.4)))/(w*(1.05-.75*np.clip(P[:,1]/h,0,1))))*(N[:,2]>.25)*(P[:,1]<h*.86)*(P[:,1]>-.02)); return S,P
S,P=earpair(.34,.95,.16,'24222b','4a4656',None,'e79a98'); G['cat-head']=[('b',S,900,P,(260,.13,.022,.4))]
S,P=earpair(.32,1.35,.10,'e9dcd6','ffffff','c22a26','f3a09a',.66); G['kitsune-head']=[('b',S,900,P,(260,.13,.022,.4))]
S,P=earpair(.26,1.9,.05,'e9dbe2','ffffff',None,'ff9db4',round_=True); G['bunny-head']=[('b',S,900,P,(420,.12,.02,.5))]
G['cat-tail']=[('b',lock(0,[(0,-.05,.05),(0,.10,-.42),(0,.55,-.72),(0,1.05,-.62),(0,1.38,-.80)],[.13,.15,.16,.15,.02],k=.05),900,furp('24222b','4a4656','fbf6f0',.80),(520,.13,.02,.5))]
T=[]
for i in range(9): a=(i-4)/4; q=lambda r,l:(1.0*r*sin(a*1.35),r*.95*cos(a*1.35)+.05,-.20-.42*r+l); T+=lock(0,[(0,0,.05),q(.45,0),q(.95,-.05),q(1.42,.05),q(1.72,.12)],[.07,.15,.21,.17,.015],k=.02)
G['kitsune-tail']=[('b',T,3400,furp('e9dcd6','ffffff','c22a26',.66),(1300,.15,.022,.5))]
G['bunny-tail']=[('b',[sphere((0,.05,-.12),(.30,.30,.28))],300,fluff,(420,.15,.022,.8))]
hr=[sphere((0,-.10,-.10),(1.06,.62,1.06),k=.08)]
for i in range(7): z=.92-.30*i; hr+=lock(0,[(-.98,.10,z*.7),(-.55,.55,z+.10),(.22,.72,z+.08),(1.12,.32,z*.75)],[.17,.24,.22,.02],k=.04,flat=(0,1,.3),by=1.4)
hr+=lock(0,[(-.85,.28,.55),(-.3,.55,1.12),(.45,.52,1.15),(1.08,.18,.72)],[.17,.23,.20,.02],k=.04,flat=(0,.7,1),by=1.4)+[Tube(-1.6,-.26,1.6,1.6,k=.02,sub=True)]
G['trump-head']=[('b',hr,2600,lambda P,N,c,d,ao,t: shade(mix(hexc('d79a3f'),hexc('ffe08a'),np.clip(.5+.9*(strands(P,d,30,18)-.5)+.3*(noise(P*np.array([2,8,8]))-.5),0,1)),ao,(.78,.48,.28),.6))]
G['trump-front']=[('b',[sphere((0,.0,1.10),(.16,.13,.11),k=.04),Limb(0,(0,-.08,1.12),(0,-1.0,1.24),.12,.22,flat=(0,0,1),by=2.3,k=.04),Limb(0,(0,-1.0,1.24),(0,-1.75,1.22),.22,.27,flat=(0,0,1),by=2.3,k=.04),Limb(0,(0,-1.75,1.22),(0,-2.02,1.21),.25,.03,flat=(0,0,1),by=2.3,k=.04)],700,lambda P,N,c,d,ao,t: shade(mix(hexc('b00d1c'),hexc('f0384a'),np.clip(.4+.35*np.sin((P[:,1]+P[:,0])*34)+.3*(noise(P*7)-.5),0,1)),ao,(.6,.3,.4),.5)),('w',ring(1.03,.12,0,n=20),500,plain('dfe3f0','ffffff',amt=.3))]
band=[Limb(0,(1.16*sin(-1.5+3*i/14),1.16*cos(-1.5+3*i/14)-.18,0),(1.16*sin(-1.5+3*(i+1)/14),1.16*cos(-1.5+3*(i+1)/14)-.18,0),.085,.085,flat=(0,0,1),by=.6,k=.04) for i in range(14)]
for x in(-1,1): band+=[sphere((x*1.14,-.30,0),(.15,.34,.33),k=.04),sphere((x*1.02,-.30,0),(.15,.37,.35),k=.03)]
G['hero-head']=[('b',band,1300,lambda P,N,c,d,ao,t: mix(plain('17161d','4a4854',amt=.4)(P,N,c,d,ao,t),hexc('7dff5a'),step(.03,.012,np.abs(np.hypot(P[:,1]+.30,P[:,2])-.19))*(np.abs(P[:,0])>1.2))),('m',[Limb(0,(-1.14,-.45,.06),(-1.0,-.68,.55),.03,.03,k=.02),Limb(0,(-1.0,-.68,.55),(-.55,-.74,.98),.03,.03,k=.02),sphere((-.48,-.74,1.0),.10,k=.01)],260,plain('131217','3b3942'))]
class Mask(Shape): # a domino mask in glasses units, wrapped around the face, with holes for the eyes
    def __init__(s): super().__init__(0,k=.001); s.lo=np.array((-1.35,-.55,-1.0)); s.hi=np.array((1.35,.55,.25))
    def along(s,p): return np.zeros(p.shape[:-1])
    def d(s,p):
        x,y=np.abs(p[...,0]),p[...,1]; top=.40-.12*np.abs(x-.5)-.10*(x<.12)*(1-x/.12); low=-.42+.24*np.clip(1-x/.42,0,1)+.18*np.clip((x-.85)/.4,0,1); z=.10-.50*x*x; sheet=np.abs(p[...,2]-z)*.62-.045; hole=.30-np.hypot((x-.5)/1.02,(y-.0)/.98); return np.maximum(np.maximum(sheet,np.maximum(y-top,low-y)),np.maximum(hole,x-1.22))
G['hero-eyes']=[('b',[Mask()],1800,lambda P,N,c,d,ao,t: shade(mix(hexc('1f8a26'),hexc('56dd42'),np.clip(.45+.4*noise(P*7)+.4*P[:,1],0,1)),ao,(.3,.5,.35),.5))]
H=[]
for x in(-1,1): H+=lock(0,[(x*.52,-.05,.0),(x*.72,.55,-.22),(x*.78,1.0,-.66),(x*.60,1.22,-1.05)],[.22,.18,.12,.02],k=.03)
G['dragon-head']=[('b',H,900,lambda P,N,c,d,ao,t: mix(mix(hexc('38c8ff'),hexc('ffffff'),np.clip(N[:,1]*.4+.35+.3*noise(P*9),0,1)),hexc('ff8df0'),.75*step(.35,1,t)))]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'dragon.py'),encoding='utf-8').read().split("def galaxy(P,seed")[1].join(["def galaxy(P,seed",""]).split("def scales(")[0])
exec("class Sheet"+open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'dragon.py'),encoding='utf-8').read().split("class Sheet")[1].split("for s,x in(('L',-1)")[0])
for s,x in(('left',-1),('right',1)): # one wing, shoulder at the origin, one unit is the wing's length
    V=lambda *p: np.array(p,float)*np.array((x,1,1)); W0,W1,W2,tip=V(0,0,0),V(.36,.22,-.08),V(.74,.17,-.20),V(1.04,.0,-.36); f1,f2,f3=V(.80,-.10,-.42),V(.52,-.24,-.44),V(.14,-.17,-.38)
    G['dragon-wing-'+s]=[('w',[Sheet(0,q,.013,k=.01) for q in((W2,tip,f1),(W1,W2,f1),(W1,f1,f2),(W1,f2,f3),(W0,W1,f3))],1100,lambda P,N,c,d,ao,t: np.clip(galaxy(P*.34,seed=9,freq=1.15)*1.22+.03,0,1)),('b',[Limb(0,W0,W1,.044,.034,k=.016),Limb(0,W1,W2,.032,.024,k=.016),Limb(0,W2,tip,.024,.006,k=.012),Limb(0,W1,f1,.021,.006,k=.012),Limb(0,W1,f2,.021,.006,k=.012),Limb(0,W1,W1+V(-.01,.10,.03),.022,.003,k=.01)],700,lambda P,N,c,d,ao,t: shade(mix(hexc('5a2fd0'),hexc('a4e4ff'),np.clip(N[:,1]*.4+.35+.3*noise(P*18),0,1)),ao,(.4,.3,.7),.4))]
# ---- the pet house: metres, door towards +z
class Slab(Shape):
    def __init__(s,at,half,rot=(0,0,0),r=.02,**k): super().__init__(0,**k); s.c=np.array(at,float); s.h=np.array(half,float); s.R=sc.euler(*rot); s.r=r; m=np.linalg.norm(s.h)+.02; s.lo,s.hi=s.c-m,s.c+m
    def along(s,p): return np.zeros(p.shape[:-1])
    def d(s,p): q=np.abs((p-s.c)@s.R)-s.h+s.r; return np.linalg.norm(np.maximum(q,0),axis=-1)+np.minimum(q.max(-1),0)-s.r
def planks(lo,hi,ax=1,w=.145,grain=(3,40,3)):
    def f(P,N,c,d,ao,t):
        i=np.floor(P[:,ax]/w); e=np.abs(P[:,ax]/w-i-.5); g=noise(P*np.array(grain)+i[:,None]*7.3); r=mix(hexc(lo),hexc(hi),np.clip(.15+.75*g+.22*(sc._hash(np.stack([i,i*0,i*0],1))-.5),0,1)); return shade(mix(r,hexc(lo)*.45,step(.44,.49,e)),ao,(.45,.32,.28),.65)
    return f
walls=[Slab((0,.52,0),(.78,.52,.66),r=.03,k=.01),Slab((0,.56,.04),(.70,.60,.58),r=.03,k=.01,sub=True),Limb(0,(0,.30,.3),(0,.62,1.0),.36,.36,k=.01,sub=True),Slab((0,.22,.66),(.36,.34,.3),r=.02,k=.01,sub=True)]
gable=[Limb(0,(0,.98,z),(0,1.42,z),.72,.04,flat=(0,0,1),by=9,k=.02) for z in(-.60,.60)]+[Slab((0,.17,0),(1.3,.80,1.3),r=.01,k=.01,sub=True)]
roof=[Slab((x*.46,1.18,0),(.60,.055,.86),(0,0,-x*41),r=.03,k=.02) for x in(-1,1)]+[Limb(0,(0,1.57,-.88),(0,1.57,.88),.075,.075,k=.03)]
def tiles(P,N,c,d,ao,t):
    s=np.abs(P[:,0])*1.33; row=np.floor(s/.13); u=(P[:,2]/.16+.5*(row%2)); v=s/.13-row; e=np.hypot((u%1-.5)*1.15,(v-.15)*.9); r=mix(hexc('a8323a'),hexc('ef6a5c'),np.clip(.25+.6*sc._hash(np.stack([row,np.floor(u),row*0],1))+.25*(noise(P*14)-.5),0,1)); return shade(mix(r,hexc('5c1420'),.8*step(.50,.62,e)*(N[:,1]>.2)),ao,(.45,.28,.35),.6)
floor=[Slab((0,.035,.12),(.92,.035,.98),r=.015),Slab((0,.02,1.18),(.40,.02,.14),r=.012)]
trim=[Slab((x*.42,.40,.70),(.045,.40,.035),r=.012) for x in(-1,1)]+[Limb(0,(.42*sin(-1.57+3.14*i/12),.78+.20*cos(-1.57+3.14*i/12),.70),(.42*sin(-1.57+3.14*(i+1)/12),.78+.20*cos(-1.57+3.14*(i+1)/12),.70),.045,.045,k=.01) for i in range(12)]+[Slab((x*.80,.52,z),(.045,.54,.045),r=.012) for x in(-1,1) for z in(-.68,.68)]+[Slab((-.50,1.52,-.35),(.11,.26,.11),r=.02),Slab((-.50,1.79,-.35),(.14,.035,.14),r=.02)]
sign=[Slab((0,1.24,.74),(.26,.115,.028),r=.02)]
def signp(P,N,c,d,ao,t):
    r=planks('8a5a2c','c99256',1,.12)(P,N,c,d,ao,t); x,y=P[:,0],P[:,1]-1.235; paw=np.maximum.reduce([step(1.1,.9,np.hypot(x/.052,(y+.020)/.042))]+[step(1.1,.9,np.hypot((x-a)/.018,(y-b)/.025)) for a,b in((-.062,.018),(-.022,.048),(.022,.048),(.062,.018))]); return mix(r,hexc('fff3d8'),paw*(P[:,2]>.75))
bed=[Limb(0,(.36*sin(TAU*i/16),.13,-.18+.32*cos(TAU*i/16)),(.36*sin(TAU*(i+1)/16),.13,-.18+.32*cos(TAU*(i+1)/16)),.095,.095,k=.04) for i in range(16)]; cushion=[sphere((0,.10,-.18),(.34,.07,.30))]
bowl=[Tube(.07,.15,.13,.10,at=(.62,.86),k=.01),sphere((.62,.17,.86),(.10,.07,.10),k=.01,sub=True)]; food=[sphere((.62+.05*sin(i*2.4)*(i%3)/2,.125+.008*(i%2),.86+.05*cos(i*2.4)*(i%3)/2),.026,k=.004) for i in range(9)]
ball=[sphere((-.62,.15,.92),.085)]; lamp=[Limb(0,(.98,.0,.98),(.98,.98,.98),.035,.028,k=.01),Limb(0,(.98,.98,.98),(.80,1.04,.98),.024,.020,k=.01),Slab((.80,.99,.98),(.075,.012,.075),r=.01),Slab((.80,.80,.98),(.070,.012,.070),r=.01)]; glass=[Slab((.80,.895,.98),(.056,.085,.056),r=.02)]
G['house']=[('w',walls,2600,planks('b98a5a','f0cfa0')),('g',gable,500,planks('d9b27e','fff0cf')),('r',roof,2200,tiles),('f',floor,500,planks('6f4a2a','a97744',2,.17,(30,3,3))),('t',trim,1700,plain('fff2da','ffffff',(.5,.42,.4),.5)),('s',sign,300,signp),('b',bed,700,knit('6a4fc0','a98cf0')),('c',cushion,260,fluff),('o',bowl,420,plain('2f7fd0','8fd0ff',amt=.4)),('d',food,420,plain('8a5228','c98548')),('y',ball,260,lambda P,N,c,d,ao,t: mix(hexc('f03a4a'),np.ones(3),step(-.1,.1,np.sin(np.arctan2(P[:,0]+.62,P[:,2]-.92)*3)))),('l',lamp,500,plain('23222b','5a5866')),('q',glass,160,lambda P,N,c,d,ao,t: mix(hexc('ffc94a'),hexc('fff7c8'),np.clip(.5+N[:,1]*.5+.3*N[:,2],0,1)))]
for name,parts in G.items():
    if only and name not in only: continue
    big=max(np.max(q.hi-q.lo) for p in parts for q in p[1] if not q.sub); lo=np.min([np.min([q.lo for q in p[1] if not q.sub],0) for p in parts],0); hi=np.max([np.max([q.hi for q in p[1] if not q.sub],0) for p in parts],0); full=np.max(hi-lo); P=[]
    for p in parts: size=np.max(np.max([q.hi for q in p[1] if not q.sub],0)-np.min([q.lo for q in p[1] if not q.sub],0)); P.append(Part(p[0],p[1],size/(120 if name=='house' and size>.8 else 76),p[2],p[3],blend=.05 if name!='house' else .01,fur=p[4] if len(p)>4 else None,smooth=0 if name=='house' else 1,uvscale=1 if name!='house' else 1))
    m,i=sc.build(P,1024 if name=='house' else 256,reach=.35); m['bind']=[Matrix()]; px.write(os.path.join(folder,name+'-kit.pet'),[('wear',-1)],[],m); sc.write_texture(os.path.join(folder,name+'-kit.tex'),i)
    if prev!='-': sc.picture(os.path.join(prev,'kit-'+name+'.png'),m,i,[([Matrix()],-28 if 'tail' not in name else 150,12)],px.unity,span=full*1.35,look=float((lo[1]+hi[1])/2),cols=1,cell=320)
