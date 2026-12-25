# blender -b --python trump.py -- <output.pet> <preview dir or ->     Cute cartoon Donald Trump.
import sys, os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from chibi import *
SKIN,SHADE='f7bd8f','e2996a'
def mouth(r,x,y,f):
    u=np.clip(np.abs(x)/.016,0,2); u=u*.8; m=np.abs(y+.0725-.003*u*u); r=mix(r,hexc('a5524a'),step(.0026,.0012,m)*step(1.02,.9,u)*f); r=mix(r,hexc('e58d7c'),.8*step(1.1,.8,np.hypot(x/.0125,(y+.0775)/.0042))*f); return mix(r,hexc('e58d7c'),.6*step(1.1,.8,np.hypot(x/.011,(y+.0685)/.003))*f)
def tan(r,h,f):
    for s in(-1,1): r=mix(r,hexc('ffdcc0'),.65*np.exp(-((h[:,0]*s-.058)/.034)**2-((h[:,1]+.028)/.024)**2)*f)
    return r
paint=face(SKIN,'ee8468','d9a23c',(.022,-.004,-.006,.0052),mouth,line='6b4030',extra=tan,lash=.2,blushes=.5)
face_=b.face+[Ball(HD,C+(0,-.092,.052),(.062,.034,.054),k=.03),Ball(HD,C+(0,-.036,.118),(.010,.008,.009),k=.01)]
hair=[Ball(HD,C+(0,.022,-.024),(.134,.119,.120),k=.01,axis=(0,-.3,-1)),Ball(HD,C+(0,-.045,.12),(.125,.115,.105),k=.012,sub=True)]
def L(p,w,flat=(0,1,.3),k=.006,t0=0): hair.extend(lock(HD,[C+np.array(q) for q in p],[w*.8,w*1.15,w,.003],k=k,flat=flat,by=1.4,t0=t0))
for i in range(7): # the famous swoop: rises on one side, sweeps across and curls out
    z=.112-.030*i; h=.012*sin(i*1.3); L([(-.118+.004*i,.060,z*.62+.010),(-.070,.138+h,z+.020),(.030,.158+h-.004*i,z+.018),(.138,.100+h,z*.72+.004)],.029)
L([(-.105,.075,.062),(-.045,.118,.128),(.045,.118,.134),(.128,.070,.082)],.027,(0,.6,1)); L([(-.085,.095,.075),(-.02,.142,.128),(.06,.138,.122),(.150,.112,.050)],.022,(0,.8,.7))
for s in(-1,1):
    for y in(.045,.008,-.028): L([(.108*s,y+.012,.040),(.134*s,y,-.002),(.128*s,y-.008,-.055),(.085*s,y-.022,-.118)],.021,(1,0,0))
for y in(.05,.0,-.045): L([(-.09,y,-.09),(-.03,y-.01,-.136),(.03,y-.01,-.136),(.09,y-.016,-.09)],.026,(0,0,1))
def hairpaint(P,N,c,d,ao,t):
    h=P-C; g=np.sin(((h[:,2]+.35*h[:,1])*260+3*noise(P*28))) if len(P) else h[:,0]; s=.5+.17*g+.55*(strands(P,d,260,22)-.5)+.25*(noise(P*np.array([14,60,60]))-.5); r=mix(hexc('d79a3f'),hexc('ffe08a'),np.clip(s,0,1)); return shade(mix(r,hexc('fff3bd'),.55*np.clip(s-.5,0,1)*step(.05,.13,P[:,1]-C[1])),ao,(.78,.48,.28),.62)
suit=[Ball(HP,at('hips',0,.03,0),(.100,.085,.084),k=.04,axis=(0,-1,0)),Ball(CH,at('chest',0,.012,0),(.090,.098,.074),k=.05,axis=(0,-1,0)),Limb(HP,at('hips'),at('hips',0,-.055,0),.098,.106,flat=(0,0,1),by=1.17,k=.03,axis=(0,-1,0))]
for s,x in(('L',-1),('R',1)):
    a,f,h=X('arm.'+s),X('fore.'+s),X('hand.'+s); suit+=[Limb({CH:.5,a:.5},at('chest',.03*x,.064,0),at('arm.'+s,.008*x,0,0),.046,.043,k=.026),Limb(a,at('arm.'+s),at('fore.'+s),.041,.038,k=.018),Limb({f:.75,h:.25},at('fore.'+s),at('hand.'+s,-.004*x,.002,0),.038,.037,k=.014)]
    suit.append(Limb({CH:.8,HD:.2},at('chest',.012*x,.108,-.044),at('chest',.052*x,.072,.052),.016,.019,k=.012))
suit+=[Ball(HP,at('hips',0,-.268,0),(.3,.2,.3),k=.012,sub=True),Ball(HP,at('hips',0,-.075,0),(.087,.04,.076),k=.012,sub=True)]
navy=cloth('141c3a','2c3b6e',.7); cy=at('chest')[1]
def suitpaint(P,N,c,d,ao,t):
    x,y,z=P.T; r=navy(P); ax=np.abs(x); front=z>.035; v=.050*np.clip((y-(cy-.025))/.115,0,1.25)
    shirt=step(.0015,-.0015,ax-v)*(y>cy-.025)*front; r=mix(r,hexc('fdfcff')*(1-.05*np.sin(x*900))[:,None],shirt)
    lap=np.abs(ax-v-.0235*step(-.03,.03,y-cy)); r=mix(r,hexc('0a0f24'),.8*step(.0022,.001,lap)*(y>cy-.02)*front); r=mix(r,hexc('0a0f24'),.8*step(.002,.0008,ax)*(y<cy-.02)*front)
    for by in(cy-.045,cy-.078): r=mix(r,hexc('c9a24a'),step(.0062,.0048,np.hypot(x-.012,y-by))*front)
    r=mix(r,np.ones(3),step(.0015,.0,np.maximum(np.abs(x-.052)-.011,np.abs(y-cy-.030+.25*(x-.052))-.0045))*front)
    fx,fy=x+.050,y-cy-.040; flag=(np.abs(fx)<.0085)&(np.abs(fy)<.0055)&front; stripe=np.where((fy*900%2)<1,1,0); r=np.where(flag[:,None],mix(np.ones(3)*np.ones((len(P),3)),hexc('d22f3c'),stripe),r); r=np.where((flag&(fx<-.001)&(fy>0))[:,None],hexc('2b4db0'),r)
    return shade(r,ao,(.42,.36,.55),.65)
cuffs=[Limb({X('fore.'+s):.5,X('hand.'+s):.5},at('hand.'+s,-.006*x,.003,-.001),at('hand.'+s,.010*x,-.008,.002),.033,.033,k=.004) for s,x in(('L',-1),('R',1))]
tie=[Ball(CH,at('chest',0,.074,.080),(.0135,.012,.010),k=.004)]+[Limb({CH:.7,HP:.3} if k else CH,p,q,ra,rb,flat=(0,0,1),by=2.3,k=.004) for k,(p,q,ra,rb) in enumerate(((at('chest',0,.066,.083),at('chest',0,.0,.098),.010,.017),(at('chest',0,.0,.098),at('hips',0,.005,.102),.017,.021),(at('hips',0,.005,.102),at('hips',0,-.066,.105),.021,.023),(at('hips',0,-.066,.105),at('hips',0,-.088,.106),.020,.003)))]
def tiepaint(P,N,c,d,ao,t): return shade(mix(hexc('b00d1c'),hexc('f0384a'),np.clip(.35+.5*noise(P*60)+.25*np.sin((P[:,1]+P[:,0])*700),0,1)),ao,(.6,.3,.4),.5)
white=lambda P,N,c,d,ao,t: shade(np.ones((len(P),3))*hexc('fbfaff'),ao,(.7,.65,.8),.6)
def pants(P,N,c,d,ao,t): return shade(mix(navy(P),hexc('0a0f24'),.5*step(.002,.0008,np.abs(np.abs(P[:,0])-.05))*(P[:,2]>.02)),ao,(.42,.36,.55),.65)
def shoes(P,N,c,d,ao,t): return shade(mix(mix(hexc('16131a'),hexc('5d5666'),step(.45,1.,N[:,1])*step(.02,.05,P[:,2])),hexc('0a090c'),step(.0165,.0145,P[:,1])),ao,(.4,.35,.5),.5)
finish('trump',[Part('face',face_,.0036,2300,paint,uvscale=1.7),Part('hair',hair,.0034,4600,hairpaint,blend=.008,smooth=1),Part('suit',suit,.0038,3400,suitpaint,blend=.03,uvscale=1.2),Part('cuffs',cuffs,.003,260,white),hands(SKIN),Part('tie',tie,.0022,700,tiepaint,blend=.02,uvscale=1.3),Part('pants',b.pants,.0042,1100,pants,blend=.025),Part('shoes',b.shoes,.003,1100,shoes,blend=.01,smooth=1)]+eyes('9fd4f2','2b67a8',(.0125,-.002),SHADE))
