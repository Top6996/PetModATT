# blender -b --python hero.py -- <output.pet> <preview dir or ->     Grumpy masked hero with curls and a headset.
import sys, os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from chibi import *
SKIN='ffd9c6'; GREEN,DARK=hexc('4fd13c'),hexc('1f8a26')
def mouth(r,x,y,f):
    u=np.clip(x/.019,-2,2); m=np.abs(y+.0735+.0032*u*u-.0042*u); r=mix(r,hexc('8e3f4d'),step(.0028,.0013,m)*step(1.05,.92,np.abs(u))*f); return mix(r,hexc('c98078'),.6*step(.0022,.001,np.hypot(x-.0225,y+.0715)-.0022)*f)
def mask(r,h,f):
    x,y,z=h.T; ax=np.abs(x); top=.026-.030*(ax-.055)**2/.0036*.30-.012*step(.02,.0,ax); low=-.056+.030*step(.040,.006,ax)+.018*step(.09,.125,ax); d=np.minimum(top-y,y-low); side=z>-.012
    g=mix(DARK,GREEN,np.clip(.35+noise(h*70)*.5+(y+.04)*6,0,1)); r=mix(r,g,step(-.0012,.0012,d)*side); r=mix(r,hexc('125a1b'),step(.0030,.0014,np.abs(d))*side)
    return mix(r,hexc('d8ffb0'),.7*step(.0016,.0006,np.abs(d-.0055))*side*(y>-.02))
paint=face(SKIN,'f0938a','3a2114',(.017,.012,-.002,.0060),mouth,line='15401a',extra=mask,lash=.35,blushes=.35)
face_=b.face
rng=np.random.default_rng(11); hair=[Ball(HD,C+(0,.018,-.022),(.130,.122,.120),k=.008,axis=(0,-1,-.2)),Ball(HD,C+(0,-.052,.115),(.112,.094,.095),k=.012,sub=True)]
def curl(p,out,r,w,turns=1.1,phase=0): # a round loose curl standing off the head
    p,out=np.array(p,float),unit(np.array(out,float)); a=unit(np.cross(out,(0,1,.2))); c=np.cross(a,out); pts=[p+out*(.004+.020*i/6)+(a*cos(phase+TAU*turns*i/6)+c*sin(phase+TAU*turns*i/6)-a*cos(phase)-c*sin(phase))*r*(1-.05*i) for i in range(7)]
    q=[]; [q.append(C+x) for x in pts]; hair.extend(lock(HD,q,[w,w*1.1,w*1.1,w,w*.9,w*.7,.003],k=.004))
n=74
for i in range(n): # even cover of the scalp
    y=1-1.25*(i+.5)/n; a=i*2.39996; q=math.sqrt(max(0,1-y*y)); v=np.array([q*cos(a),y,q*sin(a)])
    if v[2]>.45 and v[1]<.50: continue
    if v[1]<-.02 and v[2]>.05: continue
    curl(v*np.array([.128,.122,.122])+(0,.020,-.020),v+(0,.15,0),.017+.006*rng.random(),.0125,phase=rng.random()*TAU,turns=1.0+.3*rng.random())
for x,y,z,s in((-.070,.070,.108,1),(-.040,.066,.124,-1),(-.010,.072,.130,1),(.022,.066,.128,1),(.052,.070,.118,-1),(.082,.060,.096,1),(-.020,.050,.132,1),(.036,.046,.130,-1),(-.092,.050,.088,-1)): curl((x,y,z),(.25*s,-.35,1),.017,.0122,phase=rng.random()*TAU,turns=1.15)
def hairpaint(P,N,c,d,ao,t):
    s=.5*strands(P,d,300,16)+.5*strands(P,d,620,10); r=mix(hexc('2c160c'),hexc('8f5936'),np.clip(.18+(s-.28)*1.15,0,1)); return shade(mix(r,hexc('d39a62'),.55*np.clip(s-.42,0,1)*2*step(.03,.13,P[:,1]-C[1])),ao,(.5,.32,.3),.66)
q=lambda a: C+np.array([.172*sin(a),-.004+.176*cos(a),-.012]); band=[Limb(HD,q(-1.55+3.1*i/14),q(-1.55+3.1*(i+1)/14),.0125,.0125,flat=(0,0,1),by=.62,k=.006) for i in range(14)]
for s in(-1,1): band+=[Ball(HD,C+(.163*s,-.022,-.008),(.022,.050,.048),k=.006),Ball(HD,C+(.146*s,-.022,-.006),(.022,.054,.052),k=.004)]
def bandpaint(P,N,c,d,ao,t):
    h=P-C; r=mix(hexc('17161d'),hexc('4a4854'),np.clip(N[:,1]*.4+.35,0,1)); k=np.hypot(h[:,1]+.022,h[:,2]+.008); r=mix(r,hexc('7dff5a'),step(.0035,.0015,np.abs(k-.027))*(np.abs(h[:,0])>.17)); return shade(r,ao,(.4,.35,.5),.5)
mic=[Limb(HD,C+p,C+r_,.0042,.0042,k=.003) for p,r_ in zip([(-.165,-.045,.010),(-.152,-.075,.060),(-.118,-.090,.098)],[(-.152,-.075,.060),(-.118,-.090,.098),(-.070,-.092,.122)])]+[Ball(HD,C+(-.060,-.091,.126),(.0145,.012,.012),k=.002)]
micpaint=lambda P,N,c,d,ao,t: shade(mix(hexc('131217'),hexc('3b3942'),noise(P*420)),ao,(.4,.35,.5),.4)
blue=cloth('131a2e','2b3856'); hipy,cy=at('hips')[1],at('chest')[1]
def hoodpaint(P,N,c,d,ao,t):
    x,y,z=P.T; r=blue(P); r=mix(r,hexc('0b1020'),.75*step(.0028,.0014,np.abs(np.maximum(np.abs(x)/1.15+np.maximum(y-.225,0)*.55,np.abs(y-.215)*1.55)-.05))*(z>.03)); r=mix(r,hexc('0b1020'),.7*step(.0035,.0018,np.abs(y-(hipy-.043)))*(np.abs(x)<.125))
    bx,by=x-.040,y-(cy+.004); bolt=np.maximum(step(.0052,.0036,np.abs(bx-by*.38-.0035)-.0*bx)*(by>-.002)*(by<.017),step(.0052,.0036,np.abs(bx-by*.38+.0035))*(by<.002)*(by>-.017)); return shade(mix(r,GREEN,bolt*(z>.04)),ao,(.42,.38,.55),.68)
cords=[t for t in b.trim if t.bone==CH]; white=lambda P,N,c,d,ao,t: shade(np.ones((len(P),3))*hexc('eef2ff'),ao,(.6,.6,.75),.5)
def jeans(P,N,c,d,ao,t): return shade(mix(hexc('27375e'),hexc('6480b8'),np.clip(noise(P*np.array([40,22,40]))*.6+.25*strands(P,np.tile([0,1.,0],(len(P),1)),900,5)+.25*np.exp(-((np.abs(P[:,0])-.05)/.018)**2)*(P[:,2]>.02),0,1)),ao,(.45,.4,.6),.65)
def shoes(P,N,c,d,ao,t):
    r=mix(np.ones((len(P),3))*hexc('24232c'),GREEN,step(.0,.03,-P[:,2]+.012)*(P[:,1]>.016)); return shade(mix(r,hexc('f4f5fa'),step(.0165,.0145,P[:,1])),ao,(.45,.4,.55),.6)
o=np.array(at('hand.R',.0545,-.0241,.030)); ring=[]; u,v=np.array([.0,1,.0]),np.array([1.,0,0])
for i in range(10): ring.append(Limb(X('hand.R'),o+(u*cos(TAU*i/10)+v*sin(TAU*i/10))*.0135,o+(u*cos(TAU*(i+1)/10)+v*sin(TAU*(i+1)/10))*.0135,.0036,.0036,k=.001))
ring.append(Ball(X('hand.R'),o+(.004,.0155,.004),(.0085,.0055,.0075),k=.002,t=(1,1)))
ringpaint=lambda P,N,c,d,ao,t: mix(hexc('e8bd4a'),hexc('46ff63'),step(.3,.6,t))
finish('hero',[Part('face',face_,.0036,2300,paint,uvscale=1.8),Part('hair',hair,.0036,7000,hairpaint,blend=.007,smooth=1),Part('headset',band,.003,1100,bandpaint,blend=.01),Part('mic',mic,.002,320,micpaint,blend=.01),Part('hood',b.hood,.004,3600,hoodpaint,blend=.03,uvscale=1.1),hands(SKIN,out=.022),Part('ring',ring,.0011,360,ringpaint,blend=.003,uvscale=1.5),Part('trim',cords,.0018,500,white,smooth=1),Part('pants',b.pants,.0042,1100,jeans,blend=.025),Part('shoes',b.shoes,.003,1100,shoes,blend=.01,smooth=1)]+eyes('9adf7a','2f6b2f',(.0135,.005),'3fae33'))
