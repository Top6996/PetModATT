# blender -b --python dragon.py -- <output.pet> <preview dir or ->     Nova, a baby galaxy dragon that flies.
import sys, os, math
import numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from mathutils import Matrix, Quaternion, Vector
import petexport as px, sculpt as sc
from sculpt import Ball,Limb,Part,Shape,lock,noise,strands,shade,step,mix,hexc,unit
out,prev=sys.argv[sys.argv.index('--')+1:][:2]; TAU=2*math.pi; sin,cos=math.sin,math.cos; folder=os.path.dirname(out)
# Joints: name, parent, offset. Unity space, 0.42 m tall, faces +Z.
J=[('root',-1,(0,0,0)),('body',0,(0,.185,0)),('neck',1,(0,.055,.10)),('head',2,(0,.085,.05))]
def joint(n,p,o): J.append((n,[j[0] for j in J].index(p),o))
for s,x in(('L',-1),('R',1)):
    joint('eye.'+s,'head',(.058*x,.026,.062)); joint('wing.'+s,'body',(.05*x,.075,.005)); joint('wrist.'+s,'wing.'+s,(.13*x,.075,-.03)); joint('fan.'+s,'wrist.'+s,(.13*x,-.015,-.045))
for i in range(4): f=i<2; x=-1 if i%2==0 else 1; joint(f'leg{i}','body',(.062*x,-.045,.085 if f else -.085)); joint(f'shin{i}',f'leg{i}',(.004*x,-.062,.0))
for i in range(4): joint(f'tail{i}','body' if i==0 else f'tail{i-1}',(0,-.005,-.125) if i==0 else (0,.012,-.085))
name=[j[0] for j in J]; X=name.index; rest=[]
for _,p,o in J: rest.append(tuple(a+b for a,b in zip(o,rest[p] if p>=0 else (0,0,0))))
at=lambda b,x=0,y=0,z=0: tuple(a+c for a,c in zip(rest[X(b)],(x,y,z))); BD,NK,HD=X('body'),X('neck'),X('head'); H=np.array(at('head'))
S=[Ball(BD,at('body',0,.0,.045),(.088,.088,.10),k=.05,axis=(0,-.3,-1)),Ball(BD,at('body',0,-.012,-.06),(.096,.092,.10),k=.05,axis=(0,-.3,-1)),Limb({BD:.4,NK:.6},at('body',0,.045,.075),at('neck',0,.02,.01),.066,.056,k=.04),Limb({NK:.5,HD:.5},at('neck',0,.01,.005),at('head',0,-.02,-.01),.054,.055,k=.03),
   Ball(HD,at('head',0,.022,.0),(.098,.086,.088),k=.03,axis=(0,.2,-1)),Ball(HD,at('head',0,-.016,.078),(.052,.036,.056),k=.035,axis=(0,0,-1)),Ball(HD,at('head',0,-.036,.055),(.044,.022,.052),k=.02)]
for x in(-1,1):
    S+=[Ball(HD,at('head',.066*x,-.012,.035),(.036,.034,.036),k=.025),Ball(HD,at('head',.018*x,.004,.124),(.011,.009,.010),k=.01),Limb(HD,at('head',.074*x,.020,-.02),at('head',.150*x,.052,-.062),.026,.004,flat=(0,.5,1),by=2,k=.014)]
    s='L' if x<0 else 'R'
for i in range(4):
    x=-1 if i%2==0 else 1; f=i<2; a,b=X(f'leg{i}'),X(f'shin{i}'); S+=[Ball(a,at(f'leg{i}',.002*x,.0,0),(.040,.052,.046) if f else (.048,.058,.058),k=.03),Limb(a,at(f'leg{i}'),at(f'shin{i}'),.034,.028,k=.02),Limb(b,at(f'shin{i}'),at(f'shin{i}',0,-.055,.004),.028,.026,k=.012),Ball(b,at(f'shin{i}',0,-.062,.016),(.034,.018,.040),k=.012)]
    for t in(-1,0,1): S.append(Ball(b,at(f'shin{i}',.019*t,-.066,.046-.004*abs(t)),(.0125,.0125,.017),k=.006))
R=(.068,.050,.036,.024,.010)
for i in range(4): S.append(Limb(X(f'tail{i}'),at(f'tail{i}',0,0,.02 if i==0 else 0),at(f'tail{i+1}') if i<3 else at('tail3',0,.016,-.09),R[i],R[i+1],k=.02,t=(i/4,(i+1)/4)))
def galaxy(P,seed=0,freq=1):
    """Nebula colours with stars. Bright on purpose, it also lights itself."""
    q=P*np.array([7,9,6])*freq+seed; w=noise(q*1.3+5)[:,None]*1.6; n1=.6*noise(q+w)+.3*noise(q*2.3+w)+.1*noise(q*5); n2=.6*noise(q*1.2+31+w)+.4*noise(q*2.9+17); n3=noise(q*1.7+71)*.7+.3*noise(q*4.4+3)
    r=mix(hexc('120a34'),hexc('3a1a86'),step(.25,.62,n1)); r=mix(r,hexc('d02fb4'),step(.55,.86,n2)*.85); r=mix(r,hexc('1fa8ff'),step(.56,.84,n3)*.8); r=mix(r,hexc('ffd1f4'),step(.80,.97,n2)*.55)
    for f,big,br in((150,.955,1.),(85,.972,1.)): # stars: a few cells glow
        c=np.floor(P*f)+seed; h=sc._hash(c.astype(int)); d=np.linalg.norm(P*f-np.floor(P*f)-.5,axis=1); r=mix(r,np.ones(3),np.clip((h>big)*step(.42,.10,d)*br,0,1))
    return r
def scales(r,P,N):
    """Small overlapping scales: a dark rim and a lit upper edge on each."""
    a=np.arctan2(P[:,0],P[:,1]-.17)*11; b=(P[:,2]+.35*P[:,1])*92; row=np.floor(b); u=(a+.5*(row%2))%1-.5; v=b-row; e=np.sqrt((u*1.7)**2+(v-1)**2); rim=step(.80,.98,e); lit=step(.62,.80,e)*(1-rim); k=np.clip(1.25-np.abs(N[:,2])*1.1,0,1)
    r=mix(r,r*.52,rim*.75*k); return mix(r,np.minimum(r*1.5+.05,1),lit*.45*k)
def skin(P,N,c,d,ao,t):
    r=galaxy(P); h=P-H; r=scales(r,P,N); belly=step(.03,-.03,P[:,1]-(.165+.0*P[:,2])+(noise(P*40)-.5)*.02)*step(.5,-.1,N[:,1])*step(.075,.04,np.abs(P[:,0]))*(P[:,2]>-.17); throat=step(.045,.02,np.abs(P[:,0]))*(N[:,2]>.35)*(P[:,1]<H[1]-.02)*(P[:,2]<H[2]+.03)
    b=np.maximum(belly,throat); band=.5+.5*np.sin(P[:,1]*330+P[:,2]*260); r=mix(r,mix(hexc('5fd4ff'),hexc('e6c8ff'),np.clip(.3+.7*band,0,1)),b*.8)
    for x in(-1,1): # cheeks, closed-eye line
        r=mix(r,hexc('ff7ad9'),.6*np.exp(-((h[:,0]*x-.066)/.017)**2-((h[:,1]+.006)/.011)**2)*(h[:,2]>.02)); u=(h[:,0]*x-.058)/.027; near=np.hypot((h[:,0]*x-.058)/.036,(h[:,1]-.030)/.042); r=mix(r,hexc('35197c'),.85*step(1.02,.86,near)*(h[:,2]>.0)); r=mix(r,hexc('bfa4ff'),step(.0032,.0016,np.abs(h[:,1]-.022-.010*u*u))*step(1.02,.88,np.abs(u))*(h[:,2]>.03))
    m=np.abs(h[:,1]+.030-.010*np.clip(np.abs(h[:,0])/.034,0,1.2)**2); r=mix(r,hexc('0b0626'),step(.0030,.0015,m)*step(.037,.030,np.abs(h[:,0]))*(h[:,2]>.06)); return shade(r,ao,(.35,.22,.62),.55)
# horns, back spikes and tail star
horn=[]
for x in(-1,1): horn+=lock(HD,[at('head',.042*x,.082,-.012),at('head',.058*x,.128,-.034),at('head',.062*x,.160,-.070),at('head',.048*x,.176,-.100)],[.017,.014,.009,.002],k=.004)
for i,(y,z,r) in enumerate(((.104,.030,.013),(.108,-.010,.012))): horn.append(Limb(HD,at('head',0,y-.03,z),at('head',0,y+.018,z-.028),r,.001,k=.003,t=(0,1)))
for b,y,z,l in(('neck',.045,-.045,.032),('body',.088,.045,.036),('body',.086,-.005,.040),('body',.082,-.060,.036),('tail0',.058,-.03,.030),('tail1',.042,-.03,.025),('tail2',.030,-.03,.020)): horn.append(Limb(X(b),at(b,0,y-.02,z),at(b,0,y+l,z-.030),.015,.001,flat=(1,0,0),by=1.7,k=.002,t=(0,1)))
star=[Ball(X('tail3'),at('tail3',0,.018,-.105),(.014,.022,.022),k=.012)]+[Limb(X('tail3'),at('tail3',0,.018,-.105),at('tail3',0,.018+.052*cos(TAU*i/5),-.105-.052*sin(TAU*i/5)),.020,.002,flat=(1,0,0),by=1.6,k=.012) for i in range(5)]
def crystal(P,N,c,d,ao,t): return mix(mix(hexc('38c8ff'),hexc('ffffff'),np.clip(N[:,1]*.4+.35+.3*noise(P*70),0,1)),hexc('ff8df0'),.75*step(.35,1,t))
# wings: finger bones with a thin star-filled membrane
wing=[]; web=[]
class Sheet(Shape):
    def __init__(s,bone,pts,thick=.0045,**k):
        super().__init__(bone,**k); s.p=[np.array(p,float) for p in pts]; s.th=thick; s.lo=np.min(s.p,0)-.01; s.hi=np.max(s.p,0)+.01
    def along(s,p): return np.zeros(p.shape[:-1])
    def d(s,p):
        a,b,c=s.p; ab,ac=b-a,c-a; n=np.cross(ab,ac); n/=np.linalg.norm(n); q=p-a; h=q@n; q=q-h[...,None]*n; d00,d01,d11=ab@ab,ab@ac,ac@ac; d20,d21=q@ab,q@ac; den=d00*d11-d01*d01; v=np.clip((d11*d20-d01*d21)/den,0,1); w=np.clip((d00*d21-d01*d20)/den,0,1); s_=v+w; f=np.maximum(s_,1); v,w=v/f,w/f
        near=v[...,None]*ab+w[...,None]*ac; return np.sqrt(((q-near)**2).sum(-1)+h*h)-s.th
for s,x in(('L',-1),('R',1)):
    a,b,c=X('wing.'+s),X('wrist.'+s),X('fan.'+s); W0,W1,W2=np.array(at('wing.'+s)),np.array(at('wrist.'+s)),np.array(at('fan.'+s)); tip=W2+np.array((.105*x,-.055,-.055)); f1=W1+np.array((.15*x,-.105,-.115)); f2=W1+np.array((.055*x,-.150,-.120)); f3=W0+np.array((.045*x,-.055,-.125))
    wing+=[Limb(a,W0,W1,.0155,.012,k=.006),Limb(b,W1,W2,.0115,.008,k=.006),Limb(c,W2,tip,.008,.002,k=.004),Limb({b:.6,c:.4},W1,f1,.0075,.002,k=.004),Limb(b,W1,f2,.0075,.002,k=.004),Limb(b,W1,W1+np.array((-.004*x,.034,.012)),.008,.001,k=.004)]
    web+=[Sheet(c,(W2,tip,f1),k=.004),Sheet({b:.5,c:.5},(W1,W2,f1),k=.004),Sheet(b,(W1,f1,f2),k=.004),Sheet({a:.5,b:.5},(W1,f2,f3),k=.004),Sheet(a,(W0,W1,f3),k=.004)]
def membrane(P,N,c,d,ao,t):
    r=galaxy(P*1.35,seed=9,freq=1.15); edge=step(.14,.32,np.abs(P[:,0]))*.45; r=mix(r,hexc('37c6ff'),edge*noise(P*18)); return np.clip(r*1.22+.03,0,1)
def bonepaint(P,N,c,d,ao,t): return shade(mix(hexc('5a2fd0'),hexc('a4e4ff'),np.clip(N[:,1]*.4+.35+.3*noise(P*60),0,1)),ao,(.4,.3,.7),.4)
def eye(sg):
    c=np.array(at('eye.R' if sg>0 else 'eye.L'))
    def f(P,N,col,d,ao,t):
        x,y=P[:,0]-c[0]-.003*sg,P[:,1]-c[1]; y=y-.004; r=np.hypot(x/.0285,y/.0335); a=np.arctan2(y,x); k=mix(hexc('ffe27a'),hexc('ff5fd0'),np.clip(.5-y/.04,0,1)); k=mix(k,hexc('8a3bff'),step(.62,.95,r)); k=k*(.9+.2*noise(np.stack([a*7,r*3,0*r],-1)))[:,None]; k=mix(k,hexc('160a3c'),step(.95,1.08,r)); s=np.abs(x)/np.maximum(.0055+.0050*np.cos(np.clip(y/.027,-1.5,1.5)),1e-4); k=mix(k,hexc('120628'),step(1.25,.95,s)*step(.030,.025,np.abs(y)))
        k=mix(k,np.ones(3),step(1.1,.85,np.hypot((x+.0095)/.0085,(y-.012)/.0098))); return mix(k,np.ones(3),.9*step(1.15,.8,np.hypot((x-.0095)/.0044,(y+.012)/.005)))
    return f
parts=[Part('skin',S,.0040,6200,skin,blend=.03),Part('horn',horn,.0022,1500,crystal,blend=.01,smooth=1),Part('star',star,.0024,420,crystal,blend=.01,smooth=1),Part('wingbone',wing,.0028,1500,bonepaint,blend=.02),Part('web',web,.0036,2600,membrane,blend=.02,uvscale=1.3)]
for sg,e in((-1,'eye.L'),(1,'eye.R')): parts.append(Part(e,[Ball(X(e),at(e,-.004*sg,.004,-.012),(.034,.039,.027),(0,30*sg,0),k=.001)],.0024,420,eye(sg),uvscale=2.4))

def rot(x=0,y=0,z=0): r=math.radians; return Quaternion((0,0,1),r(z))@Quaternion((0,1,0),r(y))@Quaternion((1,0,0),r(x))
bl=lambda p: Vector((-p[0],-p[2],p[1]))
def world(a,m={},s={}):
    W=[]
    for n,p,o in J: k=Matrix.LocRotScale(bl(o)+Vector(m.get(n,(0,0,0))),a.get(n,Quaternion()),Vector(s.get(n,(1,1,1)))); W.append(W[p]@k if p>=0 else k)
    return W
def bump(p,c,w): d=abs((p-c+.5)%1-.5)/w; return .5+.5*cos(math.pi*d) if d<1 else 0
SHUT=(.6,.05,.05); BACK=(0,.04,0)
def eyes(k): return {'eye.L':(1,1,k),'eye.R':(1,1,k)}
def tail(a,p,wag=12,lift=0,speed=1):
    for i in range(4): a[f'tail{i}']=rot(lift+3*sin(TAU*p*speed-.7*i),0,wag*sin(TAU*p*speed-.9*i))
def wings(a,up,fold=0,sweep=0,late=0): # up in degrees, fold 0 open .. 1 closed
    for s,k in(('L',1),('R',-1)): a['wing.'+s]=rot(0,-up*k-30*fold*k,(58*fold+sweep)*k); a['wrist.'+s]=rot(0,(-late*.6+38*fold)*k,(62*fold)*k); a['fan.'+s]=rot(0,-late*k,(46*fold)*k)
def flap(a,p,size=1,base=8): wings(a,base+38*size*sin(TAU*p),0,0,30*size*sin(TAU*p-1.1))
def legs(a,fn):
    for i in range(4): u,l=fn(i); a[f'leg{i}']=rot(u); a[f'shin{i}']=rot(l)
def tuck(a,p,k=1): legs(a,lambda i:((-34 if i<2 else 40)*k+4*sin(TAU*p+i),(48 if i<2 else 22)*k))
def idle(p): # hovers softly
    a={}; flap(a,3*p*2,.75); tuck(a,p,.75); tail(a,p,14,-4); a['body']=rot(-8+2*sin(TAU*2*p)); a['neck']=rot(4); a['head']=rot(5+2*sin(TAU*2*p),5*sin(TAU*p),14*sin(TAU*p+.4)*bump(p,.5,.5)); return world(a,{'body':(0,0,.012*sin(TAU*6*p-1.2))},eyes(1-.93*max(bump(p,.25,.03),bump(p,.7,.03))))
def fly(p,lean,size,speed):
    a={}; flap(a,p,size,6); tuck(a,p,1.15); tail(a,p,7,3); a['body']=rot(lean); a['neck']=rot(-lean*.45); a['head']=rot(-lean*.45+2*sin(TAU*p)); return world(a,{'body':(0,0,.02*size*sin(TAU*p-1.2))})
walk=lambda p: fly(p,10,.95,1); run=lambda p: fly(p,30,1.15,1)
def pet(p):
    a={}; l=sin(TAU*p); n=sin(TAU*2*p); flap(a,2*p,.5,2); tuck(a,p,.6); tail(a,p,26,-8,2); a['body']=rot(-10,5*l); a['neck']=rot(-4+3*n,8*l); a['head']=rot(-8+5*n,16*l,8*l); return world(a,{'body':(0,0,.008*n),'eye.L':BACK,'eye.R':BACK},{'eye.L':SHUT,'eye.R':SHUT})
def ground(a): wings(a,8,1); legs(a,lambda i:(0,0))
def sleep(p):
    a={}; b=sin(TAU*p); wings(a,4+2*b,1); legs(a,lambda i:(-76 if i<2 else -80,-8)); [a.__setitem__(f'tail{i}',rot(-4 if i else -10,0,40)) for i in range(4)]; a['body']=rot(0,0,5); a['neck']=rot(38+1.5*b,0,22); a['head']=rot(4,8,18); k=1+.02*b; return world(a,{'body':(0,0,-.094),'eye.L':BACK,'eye.R':BACK},{'eye.L':SHUT,'eye.R':SHUT,'body':(k,1,k)})
def sit(p):
    a={}; b=sin(TAU*p); wings(a,10+4*b,.85); a['body']=rot(-27); a['neck']=rot(12); a['head']=rot(12+2*b,0,11*sin(TAU*p+.7)); tail(a,p,20,14); legs(a,lambda i:(27,0) if i<2 else (-52,-8)); return world(a,{'body':(0,.02,-.045)})
def spin(p): a={}; wings(a,14+6*sin(TAU*p),.05,0,12); tuck(a,p); tail(a,p,6,4); [a.__setitem__(f'tail{i}',rot(2,0,22)) for i in range(4)]; a['body']=rot(6,18); a['head']=rot(-6,0,16); return world(a)
def flip(p): a={}; t=bump(p,.5,.42); wings(a,30-50*bump(p,.2,.15),.75*t,0,20); tuck(a,p,.6+t); tail(a,p,3,-26*t); a['neck']=rot(26*t); a['head']=rot(22*t); return world(a,{'body':(0,0,-.03*bump(p,.1,.14))})
def dance(p): # loops of wings and hips
    a={}; q=sin(TAU*p); n=abs(q); flap(a,2*p,.9,10); tuck(a,p,.5); tail(a,p,34,-6); a['body']=rot(-16+8*n,20*q,12*q); a['neck']=rot(0,-12*q); a['head']=rot(8*n,-16*q,-8*q); return world(a,{'body':(.03*q,0,.03*n)},eyes(.75))
def emote1(p): # opens the wings wide and roars at the stars
    a={}; on=min(1,5*p,5*(1-p)); r=sin(TAU*13*p)*(.3<p<.8); wings(a,12+34*on,.15*(1-on),0,-14*on); tuck(a,p,.7); tail(a,p,10,-10*on); a['body']=rot(-22*on); a['neck']=rot((-14+r)*on); a['head']=rot((-26+3*r)*on); return world(a,{'body':(0,0,.05*on)},eyes(1-.7*on))
def emote2(p): # chases its own tail star in the air
    a={}; on=min(1,5*p,5*(1-p)); flap(a,6*p,.8); tuck(a,p); a['neck']=rot(10*on,0,34*on); a['head']=rot(0,10*on,38*on); a['body']=rot(0,20*on*sin(TAU*2*p),0); [a.__setitem__(f'tail{i}',rot(6*on,0,(30+6*sin(TAU*3*p))*on)) for i in range(4)]; return world(a)
def bumped(p):
    a={}; h=bump(p,.12,.14); w=max(0,1-p)*sin(TAU*3.2*p); flap(a,4*p,1.1*max(.4,1-p)); tuck(a,p,.6); tail(a,p,30*max(0,1-p),0,3); a['body']=rot(-26*h,9*w); a['neck']=rot(-14*h); a['head']=rot(-18*h,14*w,14*w); return world(a,{'body':(0,.05*h,0)},eyes(.3+.7*(p>.35)))
def grab(p): a={}; d=bump(p,.45,.45); flap(a,3*p,.9,14*d); a['body']=rot(34*d); a['neck']=rot(26*d); a['head']=rot(8*d-14*bump(p,.82,.18)); tail(a,p,6,-24*d); legs(a,lambda i:((-34-26*d) if i<2 else 40,20)); return world(a,{'body':(0,0,-.05*d)})
def offer(p): a={}; n=sin(TAU*2*p); flap(a,3*p,.7); tuck(a,p,.6); tail(a,p,16,-6); a['body']=rot(-24); a['leg1']=rot(-58+12*n); a['shin1']=rot(10); a['head']=rot(10+3*n,9*sin(TAU*p)); return world(a)
def jump(p): a={}; u=sin(math.pi*p); wings(a,30-60*p,0,0,24*(1-2*p)); tuck(a,p); tail(a,p,4,8); a['body']=rot(-16*(1-2*p)); return world(a)
bk=lambda f,n:[f(i/n) for i in range(n)]
clips=[px.clip('idle',4,0,bk(idle,96)),px.clip('walk',.42,.55,bk(walk,16)),px.clip('run',.34,1.5,bk(run,14)),px.clip('pet',1.5,0,bk(pet,36)),px.clip('sleep',4,0,bk(sleep,24)),px.clip('sit',3,0,bk(sit,30)),px.clip('spin',.5,0,bk(spin,12)),px.clip('flip',1.15,0,bk(flip,36)),px.clip('dance',.95,0,bk(dance,28)),px.clip('emote1',3,0,bk(emote1,60)),px.clip('emote2',3,0,bk(emote2,72)),px.clip('bump',.9,0,bk(bumped,30)),px.clip('grab',.8,0,bk(grab,24)),px.clip('offer',1.6,0,bk(offer,40)),px.clip('jump',.45,0,bk(jump,12))]
table=[(n,p) for n,p,_ in J]
SHOTS=[('idle',.04,-35,8),('idle',.13,0,4),('idle',.04,-90,5),('idle',.1,155,14),('run',.25,-65,5),('walk',.75,-50,5),('sleep',.2,-40,25),('sit',.1,-35,8),('emote1',.5,-25,4),('emote2',.5,-40,12),('grab',.45,-75,5),('dance',.25,-10,6)]
if os.environ.get('CLIPS'): px.reclip(out,table,clips,'-' if prev=='-' else os.path.join(prev,'dragon-moves.png'),SHOTS,span=.8,look=.22); sys.stdout.flush(); os._exit(0)
mesh,img=sc.build(parts,1024); mesh['bind']=[px.unity(Matrix.Translation(bl(r))).inverted() for r in rest]; px.write(out,table,clips,mesh); sc.write_texture(out.replace('.pet','.tex'),img)
# The galaxy inside: a second skin a hair above the first, with its own drifting pictures. Its strength is kept in the normals.
V=np.array(mesh['v']); Nn=np.array(mesh['n']); part=np.array(mesh['part']); tri=np.array(mesh['t']).reshape(-1,3); keep=np.isin(part[tri[:,0]],(0,4)); tri=tri[keep]
h=V-H; face=np.hypot((np.abs(h[:,0])-.058)/.050,(h[:,1]-.028)/.056)*np.where(h[:,2]>.0,1,9); belly=np.maximum(step(.060,.105,np.abs(V[:,0])),step(.0,.45,Nn[:,1])); mouth=np.maximum(step(.05,.085,np.linalg.norm(h-np.array([0,-.025,.11]),axis=1)),0)
power=np.where(part==4,.95,step(1.0,1.5,face)*np.clip(belly+.05,0,1)*mouth); used=np.unique(tri); m={o:i for i,o in enumerate(used)}; uv=np.stack([V[:,2]*2.1+V[:,0]*1.5,V[:,1]*2.1-np.abs(V[:,0])*.9],1)
px.write(out.replace('.pet','-glow.pet'),table,[],dict(v=(V+Nn*np.where(part==4,.0012,.0016)[:,None])[used].tolist(),n=[(float(power[i]),0.,0.) for i in used],uv=uv[used].tolist(),w=[mesh['w'][i] for i in used],t=[m[i] for i in tri.ravel()],bind=mesh['bind']))
def loop(n,f,seed): # noise that repeats at the picture's edge
    y,x=np.mgrid[0:n,0:n]/n; rg=np.random.default_rng(seed); g=rg.random((f,f)); X_,Y_=x*f,y*f; i,j=np.floor(X_).astype(int),np.floor(Y_).astype(int); u,v=X_-i,Y_-j; u=u*u*(3-2*u); v=v*v*(3-2*v); q=lambda a,b_: g[b_%f,a%f]; return (q(i,j)*(1-u)+q(i+1,j)*u)*(1-v)+(q(i,j+1)*(1-u)+q(i+1,j+1)*u)*v
def fbm(n,f,seed): return sum(loop(n,f*2**k,seed+k)*.5**(k+1) for k in range(5))/.97
n=256; a1,a2,a3=fbm(n,3,1),fbm(n,3,20),fbm(n,4,40); a1=(a1-a1.min())/np.ptp(a1); a2=(a2-a2.min())/np.ptp(a2); a3=(a3-a3.min())/np.ptp(a3); wisps=1-np.abs(a3*2-1)
c=mix(mix(hexc('2a4bff'),hexc('ff3fc6'),step(.35,.65,a2)),hexc('62f0ff'),step(.55,.85,a1)*.7); c=mix(c,np.ones(3),step(.88,1,wisps)*step(.5,.8,a1)*.7); cloud=np.concatenate([c,(step(.42,.86,a1)*.62*(.45+.55*wisps))[...,None]],-1)
rg=np.random.default_rng(5); stars=np.zeros((n,n,4)); stars[...,:3]=1; y,x=np.mgrid[0:n,0:n]
for k in range(120): cx,cy=rg.random(2)*n; r_=rg.choice((.8,1.1,1.5,2.4),p=(.45,.3,.18,.07)); dx=(x-cx+n/2)%n-n/2; dy=(y-cy+n/2)%n-n/2; g=np.exp(-(dx**2+dy**2)/(2*r_**2)); g=np.maximum(g,(np.exp(-np.abs(dx)/(r_*2.6)-np.abs(dy)*2.2)+np.exp(-np.abs(dy)/(r_*2.6)-np.abs(dx)*2.2))*.8*(r_>1.4)); stars[...,3]=np.maximum(stars[...,3],g); tint=np.array(((1,1,1),(.75,.9,1),(1,.82,.97))[k%3]); stars[...,:3]=np.where((g>.05)[...,None],tint,stars[...,:3])
sc.write_layer(os.path.join(folder,'galaxy-clouds.tex'),cloud); sc.write_layer(os.path.join(folder,'galaxy-stars.tex'),stars)
T=mesh['t']; hb={HD,X('eye.L'),X('eye.R')}; ok=[max(w,key=lambda a:a[1])[0] in hb and mesh['v'][i][1]>H[1]-.075 for i,w in enumerate(mesh['w'])]
px.icon(os.path.join(folder,'dragon-icon.pet'),mesh['v'],mesh['n'],mesh['uv'],[i for k in range(0,len(T),3) if all(ok[j] for j in T[k:k+3]) for i in T[k:k+3]])
if prev!='-':
    get=lambda n,f:(lambda c:c['frames'][int(f*len(c['frames']))])(next(c for c in clips if c['name']==n)); sc.picture(os.path.join(prev,'dragon.png'),mesh,img,[(get(n,f),y,p) for n,f,y,p in SHOTS],px.unity,span=.8,look=.22)
