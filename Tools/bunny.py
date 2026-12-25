# blender -b --python bunny.py -- <output.pet> <preview dir or ->     Chibi bunny boy in a big hoodie. An original design.
import sys, os, math
import numpy as np
from mathutils import Matrix, Quaternion, Vector
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import petexport as px, sculpt as sc
from sculpt import Ball,Limb,Part,Shape,lock,noise,strands,shade,step,mix,hexc,unit
out,prev=sys.argv[sys.argv.index('--')+1:][:2]
TAU=2*math.pi; sin,cos=math.sin,math.cos; folder=os.path.dirname(out)
# Joints: name, parent, offset. Unity space, 0.74 m tall with ears. L is the -X side.
J=[('root',-1,(0,0,0)),('hips',0,(0,.2,0)),('chest',1,(0,.1,0)),('head',2,(0,.12,.005))]
def joint(n,p,o): J.append((n,[j[0] for j in J].index(p),o))
for s,x in(('L',-1),('R',1)):
    joint('eye.'+s,'head',(.058*x,.082,.112)); joint('ear.'+s,'head',(.052*x,.235,-.01)); joint('tip.'+s,'ear.'+s,(.012*x,.085,0))
for s,x in(('L',-1),('R',1)):
    joint('arm.'+s,'chest',(.066*x,.068,0)); joint('fore.'+s,'arm.'+s,(.064*x,-.044,.008)); joint('hand.'+s,'fore.'+s,(.054*x,-.040,.010))
    joint('leg.'+s,'hips',(.046*x,-.012,0)); joint('shin.'+s,'leg.'+s,(.003*x,-.085,.004)); joint('foot.'+s,'shin.'+s,(0,-.072,-.006))
joint('tail','hips',(0,.02,-.098))
name=[j[0] for j in J]; X=name.index; rest=[]
for _,p,o in J: rest.append(tuple(a+b for a,b in zip(o,rest[p] if p>=0 else (0,0,0))))
at=lambda b,x=0,y=0,z=0: tuple(a+c for a,c in zip(rest[X(b)],(x,y,z)))
HD,CH,HP=X('head'),X('chest'),X('hips'); C=np.array(at('head',0,.105,0))
SKIN,BLUSH=hexc('ffe3d3'),hexc('f59a98')
HAIR0,HAIR1,HAIR2=hexc('1d1830'),hexc('473a6b'),hexc('9a80dc')
CREAM,SHADOW,LILAC=hexc('fbf3ea'),hexc('d9c3cf'),hexc('b9a0e6'); BLACK=hexc('2a2833')

# ---- head and face
face=[Ball(HD,C,(.128,.124,.12),k=.02),Ball(HD,C+(0,-.055,.035),(.082,.062,.076),k=.05),Ball(HD,C+(0,-.034,.117),(.007,.006,.007),k=.012),
      Limb({HD:.5,CH:.5},at('head',0,.03,-.005),at('head',0,-.05,-.01),.036,.036,k=.02)]
for x in(-1,1): face.append(Ball(HD,C+(.124*x,-.028,-.004),(.014,.03,.022),(0,-20*x,0),k=.01))
def facepaint(P,N,c,d,ao,t):
    h=P-C; x,y,z=h.T; ax=np.abs(x); f=z>.03; r=np.ones((len(P),3))*SKIN
    r=mix(r,BLUSH,.55*np.exp(-((ax-.074)/.024)**2-((y+.052)/.014)**2)*f); r=mix(r,BLUSH,.25*np.exp(-(x/.012)**2-((y+.034)/.01)**2)*f)
    for k in(-1,0,1): r=mix(r,hexc('d9686c'),.5*step(.0016,.0007,np.abs((ax-.074-k*.009)-(y+.052)*.45))*step(.0075,.006,np.abs(y+.052))*f)
    mouth=np.abs(y+.071-.0055*(ax/.017)**2-.003*x/.017); r=mix(r,hexc('8e3f4d'),step(.0026,.0012,mouth)*step(.018,.015,ax)*f)   # small smile
    lip=step(.004,.001,np.abs(y+.0665-.0055*(ax/.017)**2-.003*x/.017-.0052))*0; r=mix(r,BLUSH,lip)
    for s in(-1,1): # lashes, crease and brows
        u=(x*s-.058)/.034; lid=y+.022-(.034-.017*u*u); r=mix(r,hexc('2b1e36'),step(.0062,.0036,np.abs(lid))*step(1.14,1.02,np.abs(u))*f)
        r=mix(r,hexc('2b1e36'),step(.004,.002,np.abs(y-.001-(u-1)*.02))*step(.0,.05,u-.93)*step(1.4,1.25,u)*f)
        r=mix(r,hexc('c98b8a'),.7*step(.0022,.001,np.abs(lid-.011))*step(.9,.75,np.abs(u))*f)
        r=mix(r,hexc('3a2f56'),step(.0034,.002,np.abs(y-.036+.010*u*u+.0095*u))*step(.72,.6,np.abs(u))*f)
        r=mix(r,hexc('8a5560'),.5*step(.0022,.001,np.abs(y+.022+(.029-.012*u*u)))*step(.7,.5,np.abs(u))*f)
    near=np.zeros(len(P))
    for s in(-1,1):
        u=(x*s-.058)/.027; near=np.maximum(near,step(.05,.038,np.hypot(x*s-.058,y+.022))*f); r=mix(r,hexc('2b1e36'),step(.0032,.0018,np.abs(y+.030-.010*(1-u*u)))*step(1.08,.95,np.abs(u))*f)
    ao=np.maximum(ao,near); r=mix(r,SKIN*.86,step(-.085,-.12,y)*.6); return shade(r,ao,(.93,.6,.58),.7)
def eyepaint(s):
    c=np.array(at('eye.'+('R' if s>0 else 'L')))
    def f(P,N,col,d,ao,t):
        x,y=P[:,0]-c[0],P[:,1]-c[1]; ex,ey=x+.002*s,y+.001; r=np.hypot(ex/.0195,ey/.027); k=np.ones((len(P),3))*hexc('fffafa')
        k=mix(k,hexc('c9b8dc'),step(.008,.026,y))   # lid shadow
        iris=mix(hexc('c79bff'),hexc('3a1f86'),np.clip(.42+ey/.045,0,1)); iris=mix(iris,hexc('f0c8ff'),.6*np.exp(-((ey+.016)/.008)**2-(ex/.011)**2))
        iris=mix(iris,hexc('20124e'),step(.8,.97,r)); iris=mix(iris,hexc('1a0f3a'),step(.46,.36,np.hypot(ex/.0195,(ey-.001)/.024))); k=mix(k,iris,step(1.03,.97,r))
        k=mix(k,np.ones(3),step(1.1,.9,np.hypot((x+.0075)/.0062,(y-.011)/.0078))); k=mix(k,np.ones(3),.9*step(1.15,.85,np.hypot((x-.0075)/.0034,(y+.0125)/.004)))
        return k
    return f
# ---- hair: a cap plus curved locks
hair=[Ball(HD,C+(0,.014,-.018),(.133,.127,.125),k=.008,axis=(0,-1,-.4),t=(.0,.0))]
def L(pts,w,flat=None,k=.0045): hair.extend(lock(HD,[C+np.array(p) for p in pts],[w*.9,w*1.12,w*.72,.0015],k=k,flat=flat,by=1.7))
hair.append(Ball(HD,C+(0,-.05,.11),(.106,.094,.085),k=.01,sub=True))   # opening for the face
Z=lambda x:.139*math.sqrt(max(.05,1-(x/.15)**2))
for x0,x1,y1,w in((-.092,-.112,-.036,.021),(-.070,-.093,.010,.021),(-.044,-.066,.026,.020),(-.022,-.040,.002,.020),(-.004,-.014,-.022,.017),(.014,.022,-.008,.018),(.036,.050,.022,.020),(.060,.080,.006,.021),(.086,.110,-.026,.021)):
    c=-1 if x1>0 else 1; L([(x0*.35,.128,.045),(x0*.95,.094,Z(x0)*.88),((x0+x1)/2,(y1+.092)/2,Z(x1)+.006),(x1+.012*c,y1,Z(x1)+.004)],w,(0,.2,1))
for s in(-1,1):
    L([(.10*s,.07,.058),(.130*s,.02,.066),(.132*s,-.045,.064),(.112*s,-.106,.078)],.019,(1,0,.3)); L([(.11*s,.07,.03),(.140*s,.015,.030),(.143*s,-.06,.026),(.126*s,-.128,.034)],.020,(1,0,0))
    L([(.11*s,.06,-.01),(.143*s,.0,-.012),(.147*s,-.055,-.02),(.176*s,-.096,-.012)],.023,(1,0,0)); L([(.10*s,.05,-.05),(.135*s,.0,-.055),(.134*s,-.07,-.06),(.150*s,-.128,-.066)],.024,(1,0,-.5))
    L([(.07*s,.04,-.09),(.108*s,-.01,-.10),(.106*s,-.075,-.10),(.136*s,-.120,-.122)],.025,(.6,0,-1)); L([(.03*s,.04,-.11),(.058*s,-.02,-.130),(.050*s,-.09,-.122),(.066*s,-.146,-.138)],.026,(.3,0,-1))
    L([(.04*s,.115,.0),(.10*s,.115,.0),(.143*s,.08,.0),(.182*s,.078,.012)],.018); L([(.04*s,.11,-.05),(.10*s,.09,-.065),(.143*s,.045,-.07),(.180*s,.034,-.082)],.021); L([(.02*s,.10,-.085),(.065*s,.075,-.120),(.095*s,.02,-.142),(.122*s,-.006,-.166)],.022)
L([(0,.06,-.115),(.0,-.0,-.140),(.006,-.075,-.130),(-.010,-.142,-.148)],.026,(0,0,1)); L([(0,.11,-.07),(-.01,.075,-.128),(-.012,.03,-.150),(.012,.004,-.172)],.022)
L([(.0,.12,-.02),(.012,.158,-.01),(.040,.180,.006),(.076,.170,.026)],.012); L([(-.006,.12,-.02),(-.016,.156,-.016),(-.046,.172,-.012),(-.074,.156,-.02)],.011); L([(.004,.12,-.03),(.004,.150,-.045),(.010,.166,-.075),(.022,.156,-.105)],.012)
def hairpaint(P,N,c,d,ao,t):
    h=P-C; s=strands(P,d,420,16); r=mix(HAIR0,HAIR1,np.clip((s-.28)*1.7,0,1)); r=mix(r,HAIR2,.55*step(.55,1,t)*(.5+s*.6))
    ring=np.exp(-((h[:,1]-.072-.012*(s-.5)*4)/.0105)**2)*step(.02,.05,np.hypot(h[:,0],h[:,2]))*(.35+s*.9); r=mix(r,hexc('b9a8ec'),np.clip(ring,0,1)*.5) # anime shine
    return shade(r,ao,(.42,.3,.62),.7)
# ---- hoodie
hood=[Ball(HP,at('hips',0,.03,0),(.103,.085,.088),k=.04,axis=(0,-1,0)),Ball(CH,at('chest',0,.01,0),(.09,.10,.077),k=.05,axis=(0,-1,0)),Limb(HP,at('hips',0,.0,0),at('hips',0,-.052,0),.1,.108,flat=(0,0,1),by=1.17,k=.03,axis=(0,-1,0))]
for a in range(12): # thick folded collar
    q,w=TAU*a/12,TAU*(a+1)/12; f=lambda q:np.array(at('chest',.074*sin(q),.086+.012*-cos(q),.004+.064*cos(q))); hood.append(Limb({CH:.75,HD:.25},f(q),f(w),.031+.004*sin(3*q),.031+.004*sin(3*w),k=.018))
hood+=[Ball(CH,at('chest',0,.055,-.082),(.07,.062,.036),(18,0,0),k=.028,axis=(0,-1,0))]
for s,x in(('L',-1),('R',1)):
    a,f,h=X('arm.'+s),X('fore.'+s),X('hand.'+s); hood+=[Limb({CH:.5,a:.5},at('chest',.03*x,.062,0),at('arm.'+s,.006*x,-.004,0),.05,.046,k=.03),Limb(a,at('arm.'+s),at('fore.'+s),.044,.043,k=.02),
        Limb(f,at('fore.'+s),at('hand.'+s),.043,.05,k=.018),Limb({f:.4,h:.6},at('hand.'+s),at('hand.'+s,.024*x,-.020,.006),.05,.044,k=.012)]
hood+=[Ball(HP,at('hips',0,-.268,0),(.3,.2,.3),k=.012,sub=True),Ball(HP,at('hips',0,-.075,0),(.088,.04,.078),k=.012,sub=True)]
def cloth(P,N,c,d,ao,t):
    x,y,z=P.T; n=noise(P*np.array([22,13,22])); knit=.5+.5*np.sin(y*1500)*np.sin(np.arctan2(x,z)*170); r=mix(SHADOW,CREAM,np.clip(.55+n*.45+knit*.09,0,1))
    hem=step(.0035,.0018,np.abs(y-(at('hips')[1]-.043)))*(np.abs(x)<.125); r=mix(r,LILAC*.8,hem*.7)
    band=step(.003,.0,np.abs(y-(at('hips')[1]-.054))-.0065)*(np.abs(x)<.125); r=mix(r,LILAC,band*.75)
    for s in('L','R'):
        w=np.array(at('hand.'+s)); q=np.array(at('fore.'+s)); u=unit(w-q); k=(P-w)@u; near=np.linalg.norm(P-w,axis=1)<.075; r=mix(r,LILAC,.75*near*step(.004,.0,np.abs(k-.012)-.008))
    pk=step(.0028,.0014,np.abs(np.maximum(np.abs(x)/1.15+np.maximum(y-.225,0)*.55,np.abs(y-.215)*1.55)-.05))*(z>.03); r=mix(r,SHADOW*.8,.75*pk)   # pocket seam
    b=step(1.12,.95,np.hypot(x-.038,(y-.297)*1.0)/.0105)*(z>.04); ear=np.maximum(step(1.15,.9,np.hypot((x-.0335)/.0034,(y-.313)/.0085)),step(1.15,.9,np.hypot((x-.0425)/.0034,(y-.313)/.0085)))*(z>.04); r=mix(r,LILAC*.85,np.maximum(b,ear))  # bunny patch
    return shade(r,ao,(.72,.52,.68),.72)
# ---- long joggers, sneakers
pants=[Ball(HP,at('hips',0,-.036,0),(.088,.046,.078),k=.02,axis=(0,-1,0))]; shoes=[]
for s,x in(('L',-1),('R',1)):
    a,b,c=X('leg.'+s),X('shin.'+s),X('foot.'+s); pants+=[Limb(a,at('leg.'+s),at('shin.'+s),.052,.047,k=.02),Limb(b,at('shin.'+s),at('foot.'+s,0,.026,0),.048,.046,k=.02),Limb({b:.7,c:.3},at('foot.'+s,0,.024,0),at('foot.'+s,0,.012,0),.036,.034,k=.008)]
    shoes+=[Ball(c,at('foot.'+s,.002*x,-.006,.022),(.036,.028,.054),k=.01,axis=(0,0,1)),Ball(c,at('foot.'+s,.002*x,-.012,.05),(.037,.022,.032),k=.012,axis=(0,0,1)),Limb(c,at('foot.'+s,.002*x,-.022,-.012),at('foot.'+s,.002*x,-.022,.05),.036,.038,flat=(0,1,0),by=3.4,k=.003),Limb(c,at('foot.'+s,0,.0,-.006),at('foot.'+s,0,.022,-.008),.03,.032,k=.01)]
def pantpaint(P,N,c,d,ao,t):
    r=mix(BLACK,hexc('454253'),np.clip(.1+noise(P*np.array([30,16,30]))*.8+.15*np.sin(P[:,1]*1300),0,1)); stripe=step(.0055,.004,np.abs(P[:,2]-.002))*(np.abs(P[:,0])>.07); return shade(mix(r,LILAC,stripe*.9),ao,(.4,.35,.55),.7)
def shoepaint(P,N,c,d,ao,t):
    y=P[:,1]; r=np.ones((len(P),3))*hexc('fdf8fb'); r=mix(r,LILAC,step(.0,.03,-P[:,2]+.012)*(y>.016)); sole=step(.0165,.0145,y); r=mix(r,hexc('8d79c9'),sole)
    ax=np.abs(np.abs(P[:,0])-.051); r=mix(r,hexc('8d79c9'),(ax<.017)*(P[:,2]>.018)*(P[:,2]<.052)*step(.0022,.001,np.abs((P[:,2]*1000%11)/1000-.0055))*(y>.03)); return shade(r,ao,(.6,.5,.7),.7)
# ---- fluffy ears and tail, cords, pin
ears=[]
for s,x in(('L',-1),('R',1)):
    a,b=X('ear.'+s),X('tip.'+s); f=(0,0,1); ears+=[Limb(a,at('ear.'+s,0,-.03,0),at('ear.'+s,.004*x,.03,0),.02,.032,flat=f,by=1.7,k=.02,t=(0,.4)),Limb(a,at('ear.'+s,.004*x,.03,0),at('tip.'+s),.032,.034,flat=f,by=1.7,k=.02,t=(.4,.7)),Limb(b,at('tip.'+s),at('tip.'+s,.006*x,.062,.004),.034,.012,flat=f,by=1.7,k=.02,t=(.7,1))]
def earpaint(P,N,c,d,ao,t):
    s=strands(P,d,420); r=mix(hexc('e9dbe2'),np.ones(3),np.clip(.35+s*.9,0,1))
    for e,x in(('L',-1),('R',1)):
        a=np.array(at('ear.'+e)); y=P[:,1]-a[1]; dx=np.abs(P[:,0]-a[0]-.014*x*np.clip(y/.1,0,1.3)); r=mix(r,mix(hexc('f08fa8'),hexc('ffc4cf'),s),.95*step(.021,.013,dx+np.maximum(y-.085,0)*.35)*step(.0,.02,y)*(N[:,2]>.25))
    return shade(r,ao,(.8,.55,.66))
tail=[Ball(X('tail'),at('tail',0,0,-.012),(.04,.04,.038),k=.01,axis=(0,-.6,-.8))]
fluff=lambda P,N,c,d,ao,t: shade(mix(hexc('e6d8e2'),np.ones(3),np.clip(.3+strands(P,d,300)*1.1,0,1)),ao,(.7,.55,.68))
trim=[]
for x in(-1,1): trim+=lock(CH,[at('chest',.024*x,.066,.090),at('chest',.027*x,.036,.103),at('chest',.025*x,.008,.099)],[.0042,.0042,.0042],k=.002); trim+=[Ball(CH,at('chest',.025*x,.0,.098),(.0075,.0095,.0075),k=.003)]
for a,b in(((.07,.082,.126),(.10,.056,.112)),((.075,.05,.133),(.096,.086,.108))): trim.append(Limb(HD,C+a,C+b,.0035,.0035,k=.001,t=(1,1)))
trimpaint=lambda P,N,c,d,ao,t: shade(mix(LILAC*.9,hexc('fff0b8'),step(.4,.6,t)*(P[:,1]>C[1])),ao,(.6,.5,.7),.5)
parts=[Part('face',face,.0036,2300,facepaint,uvscale=1.7),Part('hair',hair,.0034,6400,hairpaint,blend=.008,smooth=1),Part('hood',hood,.004,3600,cloth,blend=.03),Part('pants',pants,.0042,1100,pantpaint,blend=.025),
       Part('shoes',shoes,.003,1100,shoepaint,blend=.01,smooth=1),Part('ears',ears,.003,900,earpaint,blend=.03,fur=(700,.013,.0022,.5)),Part('tail',tail,.004,240,fluff,fur=(420,.022,.003,.8)),Part('trim',trim,.0018,900,trimpaint,smooth=1)]
for e,x in(('L',-1),('R',1)): parts.append(Part('eye'+e,[Ball(X('eye.'+e),at('eye.'+e,0,0,-.013),(.031,.031,.0165),(0,24*x,0),k=.001)],.0022,420,eyepaint(x),uvscale=2.4))

# ---- poses in Blender axes: +X tips the top forward and swings hanging limbs back
def rot(x=0,y=0,z=0):
    r=math.radians; return Quaternion((0,0,1),r(z))@Quaternion((0,1,0),r(y))@Quaternion((1,0,0),r(x))
bl=lambda p: Vector((-p[0],-p[2],p[1]))
def world(a,m={},s={}):
    W=[]
    for n,p,o in J:
        q=a.get(n,Quaternion())
        if n[:4]=='arm.': q=q@rot(0,27 if n[-1]=='L' else -27)
        k=Matrix.LocRotScale(bl(o)+Vector(m.get(n,(0,0,0))),q,Vector(s.get(n,(1,1,1)))); W.append(W[p]@k if p>=0 else k)
    return W
def bump(p,c,w):
    d=abs((p-c+.5)%1-.5)/w; return .5+.5*cos(math.pi*d) if d<1 else 0
SHUT=(.6,.05,.05); BACK=(0,.045,0)
def ears_(a,p,sway=5,back=0,speed=1):
    for s,k in(('L',1),('R',-1)): a['ear.'+s]=rot(back+sway*sin(TAU*p*speed+k*.4),4*k); a['tip.'+s]=rot(back*.6+sway*1.3*sin(TAU*p*speed-.9+k*.4))
def idle(p):
    a={}; b=sin(TAU*2*p); ears_(a,p,4,2,2); a['head']=rot(1.5*b,4*sin(TAU*p),12*sin(TAU*p+.5)*bump(p,.5,.5)); a['chest']=rot(1*b,0,2*sin(TAU*p))
    for s,k in(('L',1),('R',-1)): a['arm.'+s]=rot(3*b,7*k+1.5*b*k); a['fore.'+s]=rot(-14)
    e=(1,1,1-.93*max(bump(p,.22,.03),bump(p,.68,.03))); return world(a,{'chest':(0,0,.002*b)},{'eye.L':e,'eye.R':e})
def gait(a,p,A,K,F,arm,elbow):
    for s,o,k in(('L',0,1),('R',.5,-1)):
        q=p-o; f=bump(q,.74,.3); a['leg.'+s]=rot(-A*cos(TAU*q)-.35*K*f); a['shin.'+s]=rot(K*f+4); a['foot.'+s]=rot(-F*bump(q,.0,.2)+F*1.3*bump(q,.55,.18)-4)
        a['arm.'+s]=rot(arm*cos(TAU*q),9*k); a['fore.'+s]=rot(-elbow-8*cos(TAU*q))
def walk(p):
    a={}; gait(a,p,29,46,18,27,22); ears_(a,p,7,6,2); b=cos(TAU*2*p); a['hips']=rot(3,2*sin(TAU*p),5*cos(TAU*p)); a['chest']=rot(0,-2*sin(TAU*p),-9*cos(TAU*p)); a['head']=rot(-3+1.5*b,0,4*cos(TAU*p)); return world(a)
def run(p):
    a={}; gait(a,p,52,88,26,48,72); ears_(a,p,9,34,2); b=cos(TAU*2*p); a['hips']=rot(13,0,7*cos(TAU*p)); a['chest']=rot(5,0,-13*cos(TAU*p)); a['head']=rot(-15+2*b,0,6*cos(TAU*p)); return world(a,{'hips':(0,0,.018*cos(TAU*2*(p-.38)))})
def pet(p):
    a={}; l=sin(TAU*p); n=sin(TAU*2*p); ears_(a,p,9,16,2); a['head']=rot(9+3*n,9*l,5*l); a['chest']=rot(2,3*l); a['hips']=rot(0,2*l)
    for s,k in(('L',1),('R',-1)): a['arm.'+s]=rot(-42+3*n,-10*k); a['fore.'+s]=rot(-92,0,-30*k)
    return world(a,{'hips':(0,0,-.002+.002*n),'eye.L':BACK,'eye.R':BACK},{'eye.L':SHUT,'eye.R':SHUT})
def seated(a,p,breath,nod):
    """Sitting with knees up, feet on the floor."""
    for s,k in(('L',1),('R',-1)): a['leg.'+s]=rot(-118,6*k); a['shin.'+s]=rot(106); a['foot.'+s]=rot(4)
def sleep(p):
    a={}; b=sin(TAU*p); seated(a,p,b,0); a['hips']=rot(4); a['chest']=rot(16+1.2*b); a['head']=rot(17+1.5*b,9,8); ears_(a,p,1.5,20)
    for s,k in(('L',1),('R',-1)): a['arm.'+s]=rot(-70,4*k); a['fore.'+s]=rot(-28,0,-42*k)
    kx=1+.015*b; return world(a,{'hips':(0,0,-.118),'eye.L':BACK,'eye.R':BACK},{'eye.L':SHUT,'eye.R':SHUT,'chest':(kx,kx,1)})
def sit(p):
    a={}; b=sin(TAU*p); a['hips']=rot(-4); a['chest']=rot(3+b); a['head']=rot(1+1.5*b,7*sin(TAU*p),6*sin(TAU*p+.8)); ears_(a,p,8,0)
    for s,k in(('L',1),('R',-1)): a['leg.'+s]=rot(-84,9*k,0); a['shin.'+s]=rot(4+6*sin(TAU*2*p+k)); a['foot.'+s]=rot(10*sin(TAU*2*p+k)); a['arm.'+s]=rot(-26,4*k); a['fore.'+s]=rot(-20,0,-16*k)
    return world(a,{'hips':(0,0,-.142)})
def spin(p):
    a={}; b=sin(TAU*p); ears_(a,p,4,24); a['hips']=rot(0,0,6*b); a['head']=rot(-7,8*b)
    for s,k in(('L',1),('R',-1)): a['arm.'+s]=rot(0,-(58+5*b*k)*k); a['fore.'+s]=rot(0,-14*k)
    a['leg.R']=rot(-42+5*b); a['shin.R']=rot(84); a['foot.R']=rot(22); return world(a)
def flip(p):
    a={}; crouch=min(1,bump(p,.1,.16)+bump(p,.93,.14)); tuck=bump(p,.5,.42); reach=bump(p,.24,.14); ears_(a,p,3,30*tuck); a['hips']=rot(18*crouch+14*tuck); a['chest']=rot(18*tuck); a['head']=rot(16*tuck-14*reach-10*crouch)
    for s,k in(('L',1),('R',-1)): a['leg.'+s]=rot(-62*crouch-104*tuck); a['shin.'+s]=rot(88*crouch+112*tuck); a['foot.'+s]=rot(-34*crouch+18*tuck); a['arm.'+s]=rot(44*crouch-74*tuck-150*reach,8*k); a['fore.'+s]=rot(-16-60*tuck)
    return world(a,{'hips':(0,0,-.045*crouch)})
sole=lambda w: min((w[X('foot.'+s)]@Vector((0,y,-.0335))).z for s in 'LR' for y in(-.075,.035))
base=sole(world({}))
def baked(fn,n,planted=False):
    fr=[fn(i/n) for i in range(n)]
    if planted:
        each=planted=='each'; low=[sole(w) for w in fr]; fr=[[w[0]]+[Matrix.Translation((0,0,base-(l if each else min(low))))@m for m in w[1:]] for w,l in zip(fr,low)]
    return fr
clips=[px.clip('idle',6,0,baked(idle,60)),px.clip('walk',.8,.34,baked(walk,24,'each')),px.clip('run',.5,1.0,baked(run,24,'min')),px.clip('pet',1.6,0,baked(pet,32)),px.clip('sleep',4,0,baked(sleep,24)),px.clip('sit',3,0,baked(sit,30)),px.clip('spin',.8,0,baked(spin,16)),px.clip('flip',1.15,0,baked(flip,36))]
table=[(n,p) for n,p,_ in J]
if __name__=='__main__':
    mesh,img=sc.build(parts,1024); mesh['bind']=[px.unity(Matrix.Translation(bl(r))).inverted() for r in rest]
    px.write(out,table,clips,mesh); sc.write_texture(out.replace('.pet','.tex'),img)
    T=mesh['t']; hb={X(n) for n in('head','eye.L','eye.R','ear.L','ear.R','tip.L','tip.R')}; ok=[mesh['part'][i] in(0,1,5,8,9) and mesh['v'][i][1]>C[1]-(.119 if mesh['part'][i]==0 else 9) and max(w,key=lambda a:a[1])[0] in hb for i,w in enumerate(mesh['w'])]
    px.icon(os.path.join(folder,'bunny-icon.pet'),mesh['v'],mesh['n'],mesh['uv'],[i for k in range(0,len(T),3) if all(ok[j] for j in T[k:k+3]) for i in T[k:k+3]])
    if prev!='-':
        get=lambda n,i: next(c for c in clips if c['name']==n)['frames'][i]
        sc.picture(os.path.join(prev,'bunny.png'),mesh,img,[(get('idle',0),-30,6),(get('idle',0),0,3),(get('idle',0),-90,4),(get('idle',0),160,8),(get('walk',2),-60,5),(get('run',2),-80,4),(get('pet',5),-20,6),(get('sleep',5),-40,12),(get('sit',3),-90,5),(get('sit',3),-30,10),(get('spin',3),-20,6),(get('flip',18),-90,5)],px.unity,span=.84,look=.36)
