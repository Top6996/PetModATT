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
# ---- hats
G['santa']=[('b',[Tube(.02,.55,1.02,.86,k=.1),sphere((0,.52,0),(.86,.42,.86),k=.15),Limb(0,(.05,.70,-.05),(.42,1.12,-.22),.60,.34,k=.18),Limb(0,(.42,1.12,-.22),(.92,1.05,-.34),.34,.18,k=.12),Limb(0,(.92,1.05,-.34),(1.22,.62,-.36),.18,.12,k=.08)],1500,plain('a80f1c','ee2f38')),('f',ring(1.03,.17,.05),900,fluff,(420,.09,.022,.6)),('p',[sphere((1.26,.50,-.36),.21)],300,fluff,(260,.10,.024,.8))]
G['crown']=[('b',[Tube(-.05,.30,1.0,1.04,wall=.045,k=.02)]+[Limb(0,(1.02*sin(TAU*i/8),.22,1.02*cos(TAU*i/8)),(1.10*sin(TAU*i/8),.70 if i%2==0 else .52,1.10*cos(TAU*i/8)),.20,.02,flat=(sin(TAU*i/8),0,cos(TAU*i/8)),by=4.2,k=.03) for i in range(8)]+[sphere((1.11*sin(TAU*i/8),.74 if i%2==0 else .56,1.11*cos(TAU*i/8)),.062,k=.02) for i in range(8)]+ring(1.045,.045,-.03)+ring(1.075,.036,.29),2300,gold),('g',[sphere((1.07*sin(TAU*i/8),.13,1.07*cos(TAU*i/8)),(.095,.11,.095),k=.001) for i in range(8)],620,gem('c00a3a','ff8fae'))]
G['wizard']=[('b',[Tube(-.03,.03,1.62,1.62,k=.02),Tube(.0,.5,1.0,.80,k=.05),Limb(0,(0,.42,0),(.06,1.10,-.10),.78,.42,k=.12),Limb(0,(.06,1.10,-.10),(-.10,1.60,-.34),.42,.20,k=.10),Limb(0,(-.10,1.60,-.34),(-.42,1.78,-.60),.20,.03,k=.06)],1900,lambda P,N,c,d,ao,t: shade(mix(mix(hexc('1c1c66'),hexc('4a3fc0'),np.clip(.3+.6*noise(P*8),0,1)),hexc('ffe27a'),np.maximum(star(P,0,[(.0,.62),(1.5,.45),(-1.4,.75),(2.7,.62),(.75,1.0),(-2.3,.42),(-.6,1.05)],.17),step(.05,.02,np.abs(P[:,1]-.10)-.055)*(np.hypot(P[:,0],P[:,2])<1.14))),ao,(.35,.3,.6),.6))]
G['tophat']=[('b',[Tube(-.035,.035,1.55,1.55,k=.02),Tube(.0,1.22,1.0,1.08,k=.05)],1100,felt('15141c','3b3a4c','b3172f',(.05,.30)))]
G['cowboy']=[('b',[Tube(-.02,.03,1.0,1.0,k=.04)]+[Limb(0,(x*.75,0,-.35),(x*1.72,.40,0),.52,.18,flat=(-.5*x,1,0),by=6,k=.12) for x in(-1,1)]+[Limb(0,(x*.75,0,.35),(x*1.72,.40,0),.52,.18,flat=(-.5*x,1,0),by=6,k=.12) for x in(-1,1)]+[Limb(0,(0,.0,.6),(0,-.04,1.55),.80,.35,flat=(0,1,0),by=9,k=.12),Limb(0,(0,.0,-.6),(0,-.04,-1.55),.80,.35,flat=(0,1,0),by=9,k=.12),Tube(.0,.55,1.0,.86,sz=1.05,k=.1),sphere((.34,.62,-.05),(.42,.34,.78),k=.12),sphere((-.34,.62,-.05),(.42,.34,.78),k=.12)],2300,felt('6d3f1c','b67a42','2f1a0c',(.05,.22),'f0c860'))]
G['party']=[('b',[Limb(0,(0,.05,0),(0,1.55,0),.80,.05,k=.02)],700,lambda P,N,c,d,ao,t: shade(mix(mix(hexc('ff4fa0'),hexc('ffd84a'),step(-.1,.1,np.sin(P[:,1]*11+2*np.arctan2(P[:,0],P[:,2])))),hexc('3fc8ff'),step(.55,.75,np.sin(P[:,1]*11+2*np.arctan2(P[:,0],P[:,2])+2.2))),ao,(.5,.4,.6),.5)),('p',[sphere((0,1.62,0),.19)],260,fluff,(240,.13,.026,.9))]
G['flowers']=[('v',ring(1.02,.055,.03,wob=.03),500,plain('2c6b2a','6cc24a')),('f',[sphere((1.05*sin(a)+.10*sin(q)*cos(a),.07+.10*cos(q),1.05*cos(a)-.10*sin(q)*sin(a)),.085,k=.02,color=col) for a,col in zip([TAU*i/11 for i in range(11)],[(1,.55,.75),(1,.95,.98),(.72,.6,1),(1,.85,.4)]*3) for q in [TAU*j/5 for j in range(5)]],2300,lambda P,N,c,d,ao,t: shade(np.clip(c*(.82+.3*noise(P*30))[:,None],0,1),ao,(.6,.4,.5),.6)),('c',[sphere((1.12*sin(TAU*i/11),.075,1.12*cos(TAU*i/11)),.055,k=.001) for i in range(11)],420,plain('e8a010','ffe36a'))]
G['beanie']=[('b',[sphere((0,.12,0),(1.05,.92,1.05)),Tube(-.10,.26,1.09,1.07,wall=.09,k=.03),Tube(-1.4,-.10,1.4,1.4,k=.01,sub=True)],1300,knit('8c9099','ffffff')),('p',[sphere((0,1.12,0),.24)],280,fluff,(260,.12,.026,.8))]
G['pirate']=[('b',[sphere((0,.18,0),(.98,.62,.98)),Limb(0,(-1.45,.18,.35),(0,.55,.78),.36,.55,flat=(.15,.25,1),by=5,k=.10),Limb(0,(1.45,.18,.35),(0,.55,.78),.36,.55,flat=(-.15,.25,1),by=5,k=.10),Limb(0,(-1.45,.18,.35),(0,.42,-.95),.34,.42,flat=(.7,.2,-.6),by=5,k=.10),Limb(0,(1.45,.18,.35),(0,.42,-.95),.34,.42,flat=(-.7,.2,-.6),by=5,k=.10),Tube(-1.4,-.02,2.4,2.4,k=.01,sub=True)],2000,lambda P,N,c,d,ao,t:(lambda x,y,f: shade(mix(mix(hexc('121016'),hexc('34303c'),np.clip(.3+.5*noise(P*24),0,1)),np.ones(3)*.96,f*np.clip(np.maximum(step(1.08,.95,np.hypot(x/.17,(y-.62)/.16))*(1-step(1.1,.9,np.hypot((np.abs(x)-.068)/.048,(y-.62)/.052))),np.maximum(step(.10,.08,np.abs(x))*step(.055,.04,np.abs(y-.44)),step(.034,.022,np.abs(np.abs(x)*.75-np.abs(y-.44)))*step(.30,.27,np.abs(x))*(y<.50))),0,1)),ao,(.4,.35,.5),.6))(P[:,0],P[:,1],(P[:,2]>.6)*1.)),('t',[Limb(0,(-1.62,.34,.36),(-.02,1.06,.80),.034,.034,k=.03),Limb(0,(1.62,.34,.36),(.02,1.06,.80),.034,.034,k=.03)],320,gold)]
G['halo']=[('b',ring(.80,.075,.78),700,lambda P,N,c,d,ao,t: mix(hexc('ffd84a'),hexc('fffbe0'),np.clip(N[:,1]*.5+.6,0,1)))]
# ---- glasses: lens centres at x = -.5 and .5, front at z = 0, arms run back to z = -1.5
def frame(shape,r,**k):
    S=[]
    for x in(-.5,.5):
        q=[(x+shape(a)[0]*.40,shape(a)[1]*.40,-.10*abs(x+shape(a)[0]*.4)) for a in [TAU*i/18 for i in range(18)]]; S+=[Limb(0,q[i],q[(i+1)%18],r,r,k=.01) for i in range(18)]
    S+=[Limb(0,(-.13,.06,.02),(.13,.06,.02),r,r,k=.01)]+[Limb(0,(x*.90,.10,-.10),(x*1.02,.12,-1.5),r,r*.8,k=.01) for x in(-1,1)]; return S
def lens(shape,col,hi): return ('l',[Shape_(shape,x) for x in(-.5,.5)],420,lambda P,N,c,d,ao,t: mix(mix(hexc(col),hexc(hi),step(-.35,.4,P[:,1])),np.ones(3),.75*step(.05,.02,np.abs((np.abs(P[:,0])-.5)*.8-P[:,1]*.6+.05)-.035)*step(.36,.26,np.hypot(np.abs(P[:,0])-.5,P[:,1]))))
class Shape_(Shape):
    def __init__(s,f,x): super().__init__(0,k=.001); s.f,s.x=f,x; s.lo=np.array((x-.5,-.5,-.2)); s.hi=np.array((x+.5,.5,.1))
    def along(s,p): return np.zeros(p.shape[:-1])
    def d(s,p):
        u,v=p[...,0]-s.x,p[...,1]; a=np.arctan2(v,u); g=np.array([s.f(q) for q in np.linspace(-math.pi,math.pi,73)]); R=np.interp(a,np.linspace(-math.pi,math.pi,73),np.hypot(g[:,0],g[:,1]))*.40; return np.maximum(np.hypot(u,v)-R,np.abs(p[...,2]+.10*np.abs(p[...,0]))-.022)*.8
rnd=lambda a:(cos(a),sin(a))
def boxy(a): c,s=cos(a),sin(a); k=(abs(c/1.12)**4+abs(s/.86)**4)**-.25; return c*k,s*k
def hrt(a): b=a-math.pi/2; r=1.08*(.78-.30*sin(b+math.pi/2)*-1*0+.22*abs(cos(a))**.6+.20*(sin(a)<0)*abs(sin(a))**6-.26*(sin(a)>0)*abs(sin(a))**14); return r*cos(a),r*sin(a)
def st5(a): r=1.12*(.72+.34*max(0,cos(5*(a-math.pi/2)))**1.5); return r*cos(a),r*sin(a)
black=plain('0c0b10','34323e',amt=.4)
G['shades']=[('b',frame(boxy,.055),900,black),lens(boxy,'0a0a12','3a3f5c')]
G['round']=[('b',frame(rnd,.036),900,gold),lens(rnd,'b9d8ea','eaf7ff')]
G['hearts']=[('b',frame(hrt,.050),900,plain('d8246a','ff7fb0',amt=.4)),lens(hrt,'c2185b','ff8fc0')]
G['starry']=[('b',frame(st5,.046),1000,gold),lens(st5,'3a1f9c','ff66d8')]
G['patch']=[('b',[sphere((.5,0,.0),(.40,.36,.075)),Limb(0,(.15,.16,.0),(-1.0,.62,-.75),.045,.045,k=.03),Limb(0,(.86,.10,-.05),(1.15,.32,-1.2),.045,.045,k=.03)],600,black)]
# ---- neck: a neck of radius 1 along y, front is +z
G['scarf']=[('b',ring(1.08,.27,0,tilt=-.10,k=.10)+[Limb(0,(.35,-.12,1.12),(.55,-1.25,1.34),.27,.30,flat=(0,.1,1),by=2.4,k=.10),sphere((.36,-.06,1.18),(.30,.26,.20),k=.08)],1700,knit('7d828c','ffffff','4a4e58')),('e',[Limb(0,(.55+.52*u,-1.42,1.36),(.55+.55*u,-1.72,1.38),.050,.035,k=.01) for u in(-.42,-.21,0,.21,.42)],260,plain('7d828c','ffffff'))]
G['bowtie']=[('b',[Limb(0,(x*.08,0,1.12),(x*.62,.02,1.10),.12,.34,flat=(0,0,1),by=2.2,k=.05) for x in(-1,1)]+[sphere((0,0,1.17),(.15,.17,.13),k=.03)],700,lambda P,N,c,d,ao,t: shade(mix(mix(hexc('8b8f9a'),np.ones(3),np.clip(.35+.5*noise(P*14),0,1)),np.ones(3)*.35,.55*step(1.1,.85,np.hypot((P[:,0]*5%1)-.5,(P[:,1]*5%1)-.5)/.24)*(np.abs(P[:,0])>.17)),ao,(.45,.4,.55),.6)),('r',ring(1.03,.055,0),420,plain('8b8f9a','ffffff'))]
G['bandana']=[('b',ring(1.05,.13,.02,tilt=-.06,k=.06)+[Limb(0,(0,-.05,1.02),(0,-1.05,1.22),.80,.06,flat=(0,.15,1),by=8,k=.10)],1100,lambda P,N,c,d,ao,t: shade(mix(mix(hexc('8b8f9a'),np.ones(3),np.clip(.4+.4*noise(P*12),0,1)),np.ones(3)*.28,.7*np.maximum(step(1.1,.85,np.hypot((P[:,0]*3.4%1)-.5,(P[:,1]*3.4%1)-.5)/.17),step(.05,.03,np.abs(np.hypot((P[:,0]*1.7%1)-.5,(P[:,1]*1.7%1)-.5)-.33)))),ao,(.45,.4,.55),.6))]
G['chain']=[('b',ring(1.16,.085,-.22,tilt=-.34,n=30,k=.004),1100,gold),('s',[sphere((0,-.86,1.24),(.05,.05,.05))]+[Limb(0,(0,-.92,1.24),(.30*sin(TAU*i/5),-.92+.30*cos(TAU*i/5),1.24),.12,.02,flat=(0,0,1),by=1.8,k=.04) for i in range(5)],420,gold)]
G['bell']=[('r',ring(1.06,.13,0,k=.03),600,plain('a5121f','ec3a44')),('b',[sphere((0,-.24,1.22),.25),sphere((0,-.02,1.18),(.09,.08,.09),k=.05)],420,lambda P,N,c,d,ao,t: mix(gold(P,N,c,d,ao,t),hexc('2a1a08'),np.maximum(step(.030,.018,np.abs(P[:,1]+.30))*(P[:,2]>1.3),step(1.1,.9,np.hypot(P[:,0]/.05,(P[:,1]+.36)/.05))*(P[:,2]>1.3))))]
# ---- back: 1 unit is the body length, hangs from the shoulders at the origin, runs towards -y and -z
class Cloth(Shape):
    def __init__(s): super().__init__(0,k=.02,t=(0,1)); s.lo=np.array((-.75,-1.25,-.75)); s.hi=np.array((.75,.12,.25))
    def along(s,p): return np.clip(-p[...,1]/1.12,0,1)
    def d(s,p): y=s.along(p); w=.30+.34*y**.8; fold=.050*np.sin(p[...,0]*15)*y+.03*np.sin(p[...,0]*27+1)*y*y; z=-.10-.46*y**1.25-.18*(p[...,0]/.6)**2*-1*(1-y*.4)+fold; return np.maximum(np.maximum(np.abs(p[...,2]-z)*.72-.016,np.abs(p[...,0])-w),np.maximum(p[...,1]-.02,-1.12+.05*np.cos(p[...,0]*14)-p[...,1]))
G['cape']=[('b',[Cloth()]+[Limb(0,(-.30,.02,-.05),(.30,.02,-.05),.050,.050,k=.04)],3000,lambda P,N,c,d,ao,t: shade(mix(mix(hexc('7d828c'),np.ones(3),np.clip(.35+.35*np.sin(P[:,0]*15)+.3*noise(P*9),0,1)),hexc('ffdf80'),step(.93,.97,t)),ao,(.45,.4,.55),.6))]
G['pack']=[('b',[sphere((0,-.24,-.26),(.27,.31,.17)),sphere((0,-.36,-.42),(.19,.15,.08),k=.03),Limb(0,(-.13,.04,-.22),(.13,.04,-.22),.045,.045,k=.03)],1200,lambda P,N,c,d,ao,t: shade(mix(mix(hexc('7d828c'),np.ones(3),np.clip(.35+.5*noise(P*16),0,1)),np.ones(3)*.25,.8*np.maximum(step(.014,.007,np.abs(P[:,1]+.25))*(P[:,2]<-.36),step(.016,.008,np.abs(P[:,1]+.10+.5*P[:,0]**2)))),ao,(.45,.4,.55),.6)),('s',[Limb(0,(x*.17,-.02,-.16),(x*.20,.05,.02),.028,.028,k=.02) for x in(-1,1)]+[Limb(0,(x*.20,.05,.02),(x*.20,-.38,.02),.028,.028,k=.02) for x in(-1,1)],420,plain('3a3d46','6d717c'))]
shots=[]
for name,parts in G.items():
    if only and name not in only: continue
    big=max(np.max(q.hi) for p in parts for q in p[1])-min(np.min(q.lo) for p in parts for q in p[1]); P=[Part(p[0],p[1],big/(84 if len(p)<5 else 70),p[2],p[3],blend=.05,fur=p[4] if len(p)>4 else None,smooth=1) for p in parts]
    m,i=sc.build(P,256,reach=.4); m['bind']=[Matrix()]; px.write(os.path.join(folder,name+'-wear.pet'),[('wear',-1)],[],m); sc.write_texture(os.path.join(folder,name+'-wear.tex'),i)
    if prev!='-': sc.picture(os.path.join(prev,'wear-'+name+'.png'),m,i,[([Matrix()],-28,12)],px.unity,span=4.6 if name in('santa','crown','wizard','tophat','cowboy','party','flowers','beanie','pirate','halo','scarf','bowtie','bandana','chain','bell') else 2.4,look=0 if name in('shades','round','hearts','starry','patch') else -.5 if name in('cape','pack') else .3,cols=1,cell=230)
