# blender -b --python icons.py -- <any .pet path in the output folder> <preview dir or ->    Wheel icons for tricks and sending.
import sys, os, math
import numpy as np
from mathutils import Matrix
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import petexport as px, sculpt as sc
from sculpt import Ball,Limb,Part,mix,shade,step,hexc
out,prev=sys.argv[sys.argv.index('--')+1:][:2]; folder=os.path.dirname(out); sin,cos,TAU=math.sin,math.cos,2*math.pi
def paintof(lo,hi,rim='ffffff'):
    return lambda P,N,c,d,ao,t: shade(mix(mix(hexc(lo),hexc(hi),np.clip(.5+P[:,1]*.9+.15*N[:,1],0,1)),hexc(rim),.35*step(.55,.95,N[:,1]*.7+N[:,2]*.5)),ao,(.5,.4,.6),.5)
def arc(a,b,r,w,n=14):
    q=[a+(b-a)*i/n for i in range(n+1)]; P=[(r*cos(x),r*sin(x),0) for x in q]; S=[Limb(0,p,k,w,w,k=.02) for p,k in zip(P,P[1:])]
    e=q[-1]; s=1 if b>a else -1; tip=np.array([r*cos(e)-s*sin(e)*.30,r*sin(e)+s*cos(e)*.30,0]); base=np.array(P[-1]); S.append(Limb(0,base-(tip-base)*.05,tip,.20,.015,flat=(0,0,1),by=1.7,k=.02)); return S
star=[Ball(0,(0,0,0),(.2,.2,.13),k=.06)]+[Limb(0,(0,0,0),(.5*sin(TAU*i/5),.5*cos(TAU*i/5),0),.17,.045,flat=(0,0,1),by=1.5,k=.05) for i in range(5)]
paw=[Ball(0,(0,-.14,0),(.25,.2,.13),k=.05),Ball(0,(-.13,-.2,0),(.13,.12,.11),k=.06),Ball(0,(.13,-.2,0),(.13,.12,.11),k=.06)]+[Ball(0,(x,y,0),(.088,.115,.09),(0,0,-x*50),k=.004) for x,y in((-.31,.08),(-.115,.25),(.115,.25),(.31,.08))]
spin=arc(.35,.35+TAU*.42,.36,.075)+arc(.35+math.pi,.35+math.pi+TAU*.42,.36,.075)
flip=arc(-.3,math.pi*1.12,.36,.08)+[Ball(0,(0,-.02,0),(.13,.13,.12),k=.01)]
send=[Ball(0,(.24,.24,0),(.21,.21,.21),k=.01)]+[Ball(0,(.24-.2*i-.12,.24-.2*i-.12,0),r,k=.004) for i,r in enumerate((.1,.075,.052))]
star4=[Ball(0,(0,0,0),(.11,.11,.09),k=.05)]+[Limb(0,(0,0,0),p,.10,.008,k=.05) for p in((0,.5,0),(0,-.5,0),(.36,0,0),(-.36,0,0))]
heart=[Ball(0,(-.18,.14,0),(.235,.235,.16),k=.05),Ball(0,(.18,.14,0),(.235,.235,.16),k=.05)]+[Limb(0,(x,.06,0),(0,-.42,0),.19,.03,flat=(0,0,1),by=1.35,k=.06) for x in(-.2,0,.2)]
note=[Ball(0,(-.22,-.32,0),(.17,.125,.11),(0,0,18),k=.02),Ball(0,(.24,-.24,0),(.17,.125,.11),(0,0,18),k=.02),Limb(0,(-.075,-.30,0),(-.075,.34,0),.04,.04,k=.02),Limb(0,(.385,-.22,0),(.385,.42,0),.04,.04,k=.02),Limb(0,(-.075,.34,0),(.385,.42,0),.075,.075,k=.02)]
ride=[Limb(0,(-.40,-.30,0),(.40,-.30,0),.13,.13,k=.05),Ball(0,(.0,-.12,0),(.15,.12,.12),k=.02),Limb(0,(0,.0,0),(0,.22,0),.065,.065,k=.02),Limb(0,(0,.18,0),(0,.48,0),.21,.012,flat=(0,0,1),by=1.7,k=.02)]
size=[Ball(0,(-.38,-.27,0),.10,k=.002),Ball(0,(-.10,-.19,0),.175,k=.002),Ball(0,(.29,-.02,0),.30,k=.002)]
flame=[Ball(0,(0,-.22,0),(.24,.25,.22),k=.08),Limb(0,(0,-.12,0),(.05,.18,0),.20,.10,k=.08),Limb(0,(.05,.18,0),(-.04,.48,0),.10,.008,k=.05)]
bolt=[Limb(0,(.14,.5,0),(-.10,.03,0),.07,.085,flat=(0,0,1),by=1.6,k=.01),Limb(0,(-.10,.05,0),(.12,.05,0),.075,.075,flat=(0,0,1),by=1.6,k=.01),Limb(0,(.12,.06,0),(-.12,-.5,0),.085,.008,flat=(0,0,1),by=1.6,k=.01)]
hand=[Ball(0,(0,-.10,0),(.21,.22,.10),k=.05)]+[Limb(0,(x*.8,.02,0),(x,y,0),.066,.058,k=.02) for x,y in((-.19,.33),(-.065,.42),(.065,.41),(.19,.30))]+[Limb(0,(-.12,-.14,0),(-.38,.06,0),.075,.06,k=.03)]
tick=[Limb(0,(-.36,-.02,0),(-.10,-.30,0),.10,.10,k=.01),Limb(0,(-.10,-.30,0),(.40,.34,0),.10,.10,k=.01)]
cross=[Limb(0,(-.33,-.33,0),(.33,.33,0),.11,.11,k=.02),Limb(0,(-.33,.33,0),(.33,-.33,0),.11,.11,k=.02)]
shield=[Limb(0,(0,.20,0),(0,-.12,0),.40,.34,flat=(0,0,1),by=3.2,k=.05),Limb(0,(0,-.10,0),(0,-.50,0),.34,.03,flat=(0,0,1),by=3.0,k=.08),Ball(0,(0,.02,.10),(.13,.13,.08),k=.03)]
fuse=arc(2.6,.5,.34,.075)+arc(5.75,3.65,.34,.075)+[Ball(0,(-.10,0,0),(.15,.15,.13),k=.05),Ball(0,(.10,0,0),(.15,.15,.13),k=.05)]
play=[Limb(0,(-.24,.38,0),(-.24,-.38,0),.10,.10,k=.05),Limb(0,(-.24,.36,0),(.38,0,0),.10,.10,k=.05),Limb(0,(-.24,-.36,0),(.38,0,0),.10,.10,k=.05),Limb(0,(-.20,0,0),(.22,0,0),.24,.10,flat=(0,0,1),by=1.6,k=.06)]
fly=[Limb(0,(x*.05,-.12,0),(x*.30,.30,0),.10,.075,k=.04) for x in(-1,1)]+[Limb(0,(x*.30,.30,0),(x*.50,.06,0),.075,.02,k=.04) for x in(-1,1)]+[Limb(0,(x*.14,.05,0),(x*.34,-.06,0),.13,.03,flat=(0,0,1),by=1.8,k=.05) for x in(-1,1)]+[Limb(0,(0,-.02,0),(0,-.46,0),.10,.015,k=.05),Ball(0,(0,.02,0),(.11,.13,.11),k=.05)]
battle=[z for x in(-1,1) for z in(Limb(0,(-x*.40,-.42,x*.05),(x*.34,.38,x*.05),.045,.075,flat=(0,0,1),by=2.2,k=.02),Limb(0,(x*.34,.38,x*.05),(x*.44,.50,x*.05),.075,.008,flat=(0,0,1),by=2.2,k=.02),Limb(0,(-x*.36,-.14,x*.05),(-x*.12,-.38,x*.05),.045,.045,k=.02),Ball(0,(-x*.43,-.46,x*.05),.065,k=.02))]
home=[Limb(0,(0,.10,0),(0,-.38,0),.36,.36,flat=(0,0,1),by=2.6,k=.01),Limb(0,(-.46,.02,0),(0,.44,0),.085,.085,k=.03),Limb(0,(.46,.02,0),(0,.44,0),.085,.085,k=.03),Ball(0,(0,-.62,0),(.6,.24,.4),k=.01,sub=True),Limb(0,(0,-.12,.2),(0,-.45,.2),.12,.12,k=.01,sub=True)]
voice=[Ball(0,(-.30,0,0),(.13,.20,.13),k=.04),Limb(0,(-.24,0,0),(.0,0,0),.12,.32,flat=(0,0,1),by=1.6,k=.04)]+[Limb(0,(.05+R*cos(-.75+1.5*i/6),R*sin(-.75+1.5*i/6),0),(.05+R*cos(-.75+1.5*(i+1)/6),R*sin(-.75+1.5*(i+1)/6),0),.042,.042,k=.02) for R in(.22,.40) for i in range(6)]
split=[Limb(0,(0,.10,0),(x*.34,.10,0),.07,.07,k=.02) for x in(-1,1)]+[Limb(0,(x*.30,.10,0),(x*.50,.10,0),.17,.01,flat=(0,0,1),by=1.7,k=.02) for x in(-1,1)]+[Ball(0,(x*.24,-.24,0),(.15,.15,.13),k=.01) for x in(-1,1)]
jobs=dict(fuse=(fuse,'8a3be0','ff9cf0'),play=(play,'1fa35a','a6ffc4'),fly=(fly,'5a34d8','b7e4ff'),battle=(battle,'c4372c','ffd7a0'),home=(home,'c97a2a','ffe2b0'),voice=(voice,'d64a92','ffc4e4'),split=(split,'2f7fd0','bfe6ff'),guard=(shield,'2a62c9','a8d4ff'),special=(hand,'e58f2a','ffe0a8'),yes=(tick,'14a34a','8dffb0'),no=(cross,'c81e2c','ff9a9a'),pets=(heart,'d8264f','ff9db4'),dance=(note,'b03cc9','ffb0f4'),show=(star4,'e0a91c','fff4b0'),ride=(ride,'2b8f4e','b0f5bf'),size=(size,'d9622b','ffcf9e'),tricks=(star,'e08a12','ffe36b'),sit=(paw,'d8607f','ffc2d0'),spin=(spin,'2f9c7a','9ff2c4'),flip=(flip,'7a4fd0','d2b6ff'),send=(send,'1277e6','8fe4ff'))
shapes=dict(heart=heart,star=star,flame=flame,bolt=bolt)
for name,shape in shapes.items(): # small plain shapes for visual effects
    p=Part(name,shape,.03,220,None,smooth=1).sculpt(); px.icon(os.path.join(folder,name+'-fx.pet'),p.V.tolist(),p.N.tolist(),[(0,0)]*len(p.V),[int(i) for i in p.T.ravel()])
for name,(shape,lo,hi) in jobs.items():
    m,i=sc.build([Part(name,shape,.02,1700,paintof(lo,hi))],128,reach=.3)
    px.icon(os.path.join(folder,name+'-icon.pet'),m['v'],m['n'],m['uv'],m['t']); sc.write_texture(os.path.join(folder,name+'-icon.tex'),i); m['bind']=[Matrix()]
    if prev!='-': sc.picture(os.path.join(prev,name+'-icon.png'),m,i,[([Matrix()],-20,10)],px.unity,span=1.2,look=0,cols=1,cell=260)
