# blender -b --python cat.py -- <output.pet> <preview dir or ->     Tuxedo cat, bone icon and cat icon.
import sys, os, math
from mathutils import Matrix, Quaternion, Vector
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import petexport as px
out,prev=sys.argv[sys.argv.index('--')+1:][:2]
TAU=2*math.pi; sin,cos=math.sin,math.cos; folder=os.path.dirname(out)

# Joints: name, parent, local rest position in Unity space (X right, Y up, Z forward)
J=[('root',-1,(0,0,0)),('body',0,(0,.194,0)),('head',1,(0,.108,.175)),('eye.L',2,(-.056,.008,.106)),('eye.R',2,(.056,.008,.106)),
   ('tail0',1,(0,.025,-.165)),('tail1',5,(0,.105,0)),('tail2',6,(0,.1,0))]
for i in range(4):
    J+= [(f'leg{i}',1,(-.066 if i%2==0 else .066,-.044,.118 if i<2 else -.118)),(f'shin{i}',8+2*i,(0,-.058,0))]
name=[j[0] for j in J]; rest=[]
for _,p,o in J: rest.append(tuple(a+b for a,b in zip(o,rest[p] if p>=0 else (0,0,0))))
at=lambda b,*o: tuple(a+c for a,c in zip(rest[name.index(b)],o))
# ---- sculpted body
import numpy as np
import sculpt as sc
from sculpt import Ball,Limb,Part,lock,noise,strands,shade,step,mix,hexc
X=name.index; O=lambda b,*o: at(b,*o)
INK,INK2,WHITE,WARM,PINK=hexc('24222b'),hexc('4a4656'),hexc('fbf6f0'),hexc('e6d6cc'),hexc('e79a98')
hd=X('head'); bd=X('body'); H=O('head',0,0,0)
S=[Ball(bd,O('body',0,.012,.085),(.098,.098,.115),k=.05,axis=(0,-.6,-1)),Ball(bd,O('body',0,.004,-.085),(.108,.108,.118),k=.06,axis=(0,-.5,-1)),
   Limb({bd:.5,hd:.5},O('body',0,.05,.12),O('head',0,-.035,-.01),.078,.082,k=.05,axis=(0,-1,-.3)),
   Ball(hd,O('head',0,.008,-.012),(.137,.118,.118),k=.03,axis=(0,.25,-1)),
   Ball(hd,O('head',0,-.045,.075),(.062,.042,.052),k=.035,axis=(0,-.2,-1))]
for i in(-1,1):
    S+=[Ball(hd,O('head',.026*i,-.044,.104),(.03,.026,.024),k=.014,axis=(i,-.2,-.6)),Ball(hd,O('head',.078*i,-.04,.045),(.054,.05,.05),k=.03,axis=(i,-.35,-.5))]
    for a,l,r in((-.02,.045,.024),(-.052,.05,.024),(-.08,.036,.02)): S.append(Limb(hd,O('head',.1*i,a,.026),O('head',(.118+l*.8)*i,a-.026,.006),r,.003,k=.016))
S.append(Ball(hd,O('head',0,-.079,.085),(.03,.017,.026),k=.014))
for z,y,l in((.118,-.02,.07),(.135,.012,.06),(.1,-.05,.055)): # chest ruff
    for i in(-1,0,1): S.append(Limb(bd,O('body',.034*i,y+.02,z+.05),O('body',.05*i,y-l*.75,z+.07),.034,.004,k=.018))
for i in range(4):
    x=-1 if i%2==0 else 1; f=i<2; lg,sh=X(f'leg{i}'),X(f'shin{i}')
    S+=[Limb(lg,O(f'leg{i}',-.008*x,.03,0),O(f'shin{i}',0,0,0),.056 if f else .068,.036,k=.03,axis=(0,-1,-.15)),
        Limb(sh,O(f'shin{i}',0,0,0),O(f'shin{i}',0,-.055,.004),.036,.034,k=.014,axis=(0,-1,-.1)),
        Ball(sh,O(f'shin{i}',0,-.064,.018),(.044,.03,.05),k=.016,axis=(0,-.3,1))]
    for t in(-1,0,1): S.append(Ball(sh,O(f'shin{i}',.025*t,-.07,.055-.005*abs(t)),(.016,.021,.022),k=.006,axis=(0,-.3,1)))
tl=[O('tail0',0,-.03,.03),O('tail0',0,.02,-.004),O('tail1',0,0,0),O('tail2',0,0,0),O('tail2',0,.09,.004),O('tail2',0,.15,.016)]; tr=[.034,.036,.04,.045,.04,.006]
for k,(p,q) in enumerate(zip(tl,tl[1:])): S.append(Limb(X(('tail0','tail0','tail1','tail2','tail2')[k]),p,q,tr[k],tr[k+1],k=.02,t=(k/5,(k+1)/5)))
def coat(P,N,c,d,ao,t):
    h=P-H; s=strands(P,d,520); big=noise(P*26)
    edge=(noise(P*60)-.5)*.022+(s-.5)*.02
    face=(h[:,2]>-.2)&(P[:,1]>.2)&(P[:,2]>.03)
    # White blaze: narrow between the eyes, wide over the muzzle and cheeks.
    blaze=.016+.085*step(.035,-.055,h[:,1])+.05*step(-.02,-.09,h[:,1])
    w=step(.012,-.012,np.abs(h[:,0])-blaze+edge)*step(.0,.05,h[:,2])*face
    body=~face
    chest=step(.0,.03,P[:,2]-.10+edge)*step(.115,.085,np.abs(P[:,0])+edge)*step(.275,.235,P[:,1]+edge)*(P[:,2]<.33)
    under=step(.1,.075,P[:,1]+edge)*step(.05,.03,np.abs(P[:,0]))
    sock=step(.072,.056,P[:,1]+edge)
    tip=step(.86,.93,t+edge)*(P[:,2]<-.1)*(P[:,1]>.35)
    chin=step(-.04,-.075,h[:,1]+edge)*step(-.02,.03,h[:,2])
    w=np.clip(np.maximum.reduce([w,chest*(h[:,1]<-.05),under,sock,tip,chin]),0,1)
    dark=mix(INK,INK2,np.clip((s-.35)*1.1+(big-.5)*.5,0,1)); light=mix(WARM,WHITE,np.clip(.45+(s-.3)*1.3,0,1))
    r=mix(dark,light,w); r=mix(r,PINK,.35*step(.03,.0,np.linalg.norm(h-np.array([0,-.052,.13]),axis=1))*w)
    # Mouth line and whisker dots
    mx=np.abs(h[:,0]); line=np.abs(h[:,1]+.062-.012*np.clip(mx/.02,0,1)**2+.004*0); m=step(.0035,.0015,line)*(mx<.028)*(h[:,2]>.08)
    m=np.maximum(m,step(.003,.0012,mx)*(h[:,1]<-.04)*(h[:,1]>-.064)*(h[:,2]>.1)); r=mix(r,hexc('5a3a3e'),m*.85)
    for y,z in((-.038,.0),(-.047,.007),(-.053,-.003)): r=mix(r,hexc('8d7672'),.6*step(.0035,.002,np.hypot(mx-.034-z,h[:,1]-y))*(h[:,2]>.09))
    for x in(-1,1): # soft dark rim around each eye
        e=np.linalg.norm((h-np.array([.056*x,.008,.1]))/np.array([1.05,1,1.6]),axis=1); r=mix(r,INK*.6,.9*step(.041,.034,e))
        u=(h[:,0]*x-.056)/.027; r=mix(r,hexc('b9b2c4'),.9*step(.0034,.0018,np.abs(h[:,1]+.004+.011*(1-u*u)-.008))*step(1.05,.9,np.abs(u))*(h[:,2]>.05))
    for x in(-1,1): ao=np.maximum(ao,step(.05,.036,np.linalg.norm((h-np.array([.056*x,.008,.1]))/np.array([1,1,2]),axis=1)))
    return shade(r,ao,(.55,.42,.5))
ears=[]
for i in(-1,1):
    b=O('head',.078*i,.075,-.012); q=O('head',.112*i,.178,-.02)
    ears+=[Limb(hd,b,q,.056,.006,flat=(0,.12,1),by=2.6,k=.01,t=(0,1)),Limb(hd,O('head',.08*i,.075,.018),O('head',.108*i,.157,.004),.04,.003,flat=(0,.12,1),by=2.2,k=.012,sub=True)]
def earpaint(P,N,c,d,ao,t):
    s=strands(P,d,520); h=P-H; inner=step(.006,-.002,sc.unit(N)[:,2]*-1+.35)*step(1.,.8,t); r=mix(INK,INK2,np.clip((s-.35)*1.1,0,1))
    return shade(mix(r,mix(PINK*.8,hexc('ffd3cc'),s),inner*.95),ao,(.6,.4,.45))
def eyepaint(sign):
    c=O('eye.R' if sign>0 else 'eye.L',0,0,0)
    def f(P,N,col,d,ao,t):
        q=P-c; x,y=q[:,0]-.002*sign*-1,q[:,1]; r=np.hypot(x,y*.93)/.030
        iris=mix(hexc('b9f58a'),hexc('1f8f6b'),np.clip(.5+y/.05,0,1)); iris=iris*(.86+.28*noise(np.stack([np.arctan2(y,x)*9,r*2,0*r],-1)))[:,None]
        k=mix(iris,hexc('0b2f2a'),step(.72,.98,r)); k=mix(k,hexc('0a0a10'),step(.0105,.0085,np.abs(x)/np.sqrt(np.clip(1-(y/.0255)**2,.02,1))))
        k=mix(k,np.ones(3),step(.0095,.0075,np.hypot(x+.0085,y-.011))); k=mix(k,np.ones(3),.85*step(.005,.0035,np.hypot(x-.009,y+.011)))
        return mix(k,hexc('0a0a10'),step(.004,-.002,q[:,2]))
    return f
fuzz=lambda c,n:((np.linalg.norm(c-(H+np.array([0,-.01,.12])),axis=1)>.078)&(c[:,1]>.045)).astype(float)
parts=[Part('coat',S,.0042,6200,coat,blend=.03,fur=(3300,.023,.0032,.55,fuzz)),
       Part('ears',ears,.003,800,earpaint,blend=.01,fur=(170,.02,.003,.4))]
for sg,e in((-1,'eye.L'),(1,'eye.R')): parts.append(Part(e,[Ball(X(e),O(e,-.003*sg,0,-.0175),(.0315,.0335,.0285),(0,16*sg,0),k=.001)],.0026,420,eyepaint(sg),uvscale=2.2))
parts.append(Part('nose',[Ball(hd,O('head',0,-.03,.127),(.0135,.0085,.009),k=.004),Ball(hd,O('head',0,-.037,.126),(.006,.006,.007),k=.006)],.0016,180,lambda P,N,c,d,ao,t: mix(hexc('c9686c'),hexc('f6a9a5'),np.clip(N[:,1]*.5+.5,0,1)),uvscale=1.5))

# ---- poses in Blender axes, like the kitsune
def rot(x=0,y=0,z=0):
    r=math.radians; return Quaternion((0,0,1),r(z))@Quaternion((0,1,0),r(y))@Quaternion((1,0,0),r(x))
bl=lambda p: Vector((-p[0],-p[2],p[1]))
def world(a,m={},s={}):
    W=[]
    for n,p,o in J:
        k=Matrix.LocRotScale(bl(o)+Vector(m.get(n,(0,0,0))),a.get(n,Quaternion()),Vector(s.get(n,(1,1,1))))
        W.append(W[p]@k if p>=0 else k)
    return W
def tail(a,p,wag,base=-26,mid=8,tip=10,speed=1):
    a['tail0']=rot(base,wag*sin(TAU*p*speed)); a['tail1']=rot(mid,wag*.8*sin(TAU*p*speed-.8)); a['tail2']=rot(tip,wag*sin(TAU*p*speed-1.6))
def bump(p,c,w):
    d=abs((p-c+.5)%1-.5)/w; return .5+.5*cos(math.pi*d) if d<1 else 0
def idle(p):
    a={}; b=sin(TAU*2*p); tail(a,p,13,speed=2); a['head']=rot(2*b,3*sin(TAU*p),9*sin(TAU*p+.6)*bump(p,.5,.5))
    blink=max(bump(p,.2,.035),bump(p,.72,.035)); e=(1,1,1-.9*blink)
    return world(a,{'body':(0,0,.0025*b)},{'eye.L':e,'eye.R':e})
def gait(a,p,offs,A,K,bias=0):
    for i,o in enumerate(offs):
        q=p-o; f=bump(q,.75,.3); a[f'leg{i}']=rot(bias-A*cos(TAU*q)-K*.25*f); a[f'shin{i}']=rot(K*f)
def walk(p):
    a={}; gait(a,p,(0,.5,.5,0),25,42); tail(a,p,9,base=-34); b=cos(TAU*2*p)
    a['body']=rot(0,1.5*sin(TAU*p)); a['head']=rot(2*b)
    return world(a,{'body':(0,0,-.012+.006*b)})
def run(p):
    a={}; gait(a,p,(0,.08,.5,.58),52,75); arch=cos(TAU*(p-.27))
    tail(a,p,6,base=-68,mid=8,tip=12); a['body']=rot(6*arch); a['head']=rot(-4-5*arch)
    return world(a,{'body':(0,0,.022*cos(TAU*(p-.77)))})
def pet(p):
    a={}; l=sin(TAU*p); n=sin(TAU*2*p); tail(a,p,17,base=-10,mid=4,tip=14,speed=2)
    a['body']=rot(-3,3*l); a['head']=rot(-17+4*n,17*l,9*l)
    for i in range(4): a[f'leg{i}']=rot(3,-3*l)
    e=(.6,.05,.05); back=(0,.045,0); return world(a,{'body':(0,0,.002*n),'eye.L':back,'eye.R':back},{'eye.L':e,'eye.R':e})
def sleep(p):
    a={}; b=sin(TAU*p)
    a['body']=rot(0,0,6); a['head']=rot(13+1.5*b,12,14)
    for i in range(4): a[f'leg{i}']=rot(-78 if i<2 else -84,0,(8 if i%2 else -8)); a[f'shin{i}']=rot(-6)
    a['tail0']=rot(-94,0,30); a['tail1']=rot(0,42); a['tail2']=rot(0,48)
    e=(.6,.05,.05); back=(0,.045,0); k=1+.018*b
    return world(a,{'body':(0,0,-.057),'head':(0,-.035,-.052),'eye.L':back,'eye.R':back},{'eye.L':e,'eye.R':e,'body':(k,1,k)})
def sit(p):
    a={}; b=sin(TAU*p); a['body']=rot(-25); a['head']=rot(20+2*b,0,10*sin(TAU*p+.7)); tail(a,p,16,base=-52,mid=16,tip=14)
    for i in range(4): a[f'leg{i}']=rot(25 if i<2 else -52,0,0 if i<2 else (9 if i%2 else -9)); a[f'shin{i}']=rot(0 if i<2 else -6)
    return world(a,{'body':(0,.02,-.05)})
def spin(p):
    a={}; gait(a,p,(0,.25,.5,.75),30,50); a['body']=rot(0,8); a['head']=rot(-4,10,30); a['tail0']=rot(-60,0,30); a['tail1']=rot(8,24); a['tail2']=rot(8,24); return world(a)
def flip(p):
    a={}; crouch=bump(p,.1,.16)+bump(p,.93,.14); tuck=bump(p,.5,.42); reach=bump(p,.24,.14)
    for i in range(4): a[f'leg{i}']=rot((-26 if i<2 else 22)*crouch+(-62 if i<2 else -58)*tuck+(-30 if i<2 else 40)*reach); a[f'shin{i}']=rot((40 if i<2 else -36)*crouch+(78 if i<2 else 40)*tuck)
    a['head']=rot(24*tuck-14*reach); tail(a,p,3,base=-30-30*tuck); return world(a,{'body':(0,0,-.035*min(1,crouch))})
def dance(p): # paws tap left and right, tail keeps time
    a={}; q=sin(TAU*p); n=abs(q); tail(a,p,34,base=-6,mid=6,tip=20); a['body']=rot(-7+3*n,9*q,6*q); a['head']=rot(-6+7*n,-15*q,5*q)
    for i in range(4): k=1 if i%2 else -1; up=max(0,q*k)*(1 if i<2 else .5); a[f'leg{i}']=rot(7-3*n-46*up,-9*q); a[f'shin{i}']=rot(58*up)
    return world(a,{'body':(.012*q,0,.012*n)})
def emote1(p): # sits and washes a paw
    a={}; on=min(1,5*p,5*(1-p)); lick=sin(TAU*5*p); a['body']=rot(-25*on); a['head']=rot((26+9*lick)*on,10*on,-12*on); tail(a,p,10,base=-26-26*on,mid=16,tip=20)
    for i in range(4): a[f'leg{i}']=rot((25 if i<2 else -52)*on,0,0 if i<2 else (9 if i%2 else -9)*on); a[f'shin{i}']=rot(0 if i<2 else -6*on)
    a['leg0']=rot(-62*on,0,-16*on); a['shin0']=rot((-34+8*lick)*on); e=(1,1,1-.75*on); return world(a,{'body':(0,.02*on,-.05*on)},{'eye.L':e,'eye.R':e})
def emote2(p): # long front-down stretch, then a shiver
    a={}; on=min(1,3.2*p,4*(1-p)); sh=1.5*sin(TAU*16*p)*(p>.55)*on; a['body']=rot(22*on+sh); a['head']=rot(-38*on); tail(a,p,8+6*on,base=-26+34*on,mid=10,tip=16)
    for i in range(4): a[f'leg{i}']=rot((-74 if i<2 else -16)*on); a[f'shin{i}']=rot(0)
    e=(1,1,1-.8*on); return world(a,{'body':(0,.03*on,-.036*on)},{'eye.L':e,'eye.R':e})
def bumped(p):
    a={}; hit=bump(p,.12,.14); w=max(0,1-p)*sin(TAU*3.4*p); tail(a,p,24*max(0,1-p),base=-26+50*hit,speed=3); a['body']=rot(-10*hit,5*w); a['head']=rot(-24*hit,12*w,12*w)
    for i in range(4): a[f'leg{i}']=rot((-30 if i<2 else 14)*hit); a[f'shin{i}']=rot(18*hit)
    e=(1,1,.3+.7*(p>.35)); return world(a,{'body':(0,.035*hit,-.01*hit)},{'eye.L':e,'eye.R':e})
def grab(p):
    a={}; d=bump(p,.45,.45); tail(a,p,8,base=-26+10*d); a['body']=rot(15*d); a['head']=rot(24*d-10*bump(p,.8,.2)); 
    for i in range(4): a[f'leg{i}']=rot((-46 if i<2 else -15)*d); a[f'shin{i}']=rot((44 if i<2 else 0)*d)
    return world(a,{'body':(0,-.012*d,-.030*d)})
def offer(p): # sits up and paws at you
    a=dict(); w=sin(TAU*2*p); a['body']=rot(-25); a['head']=rot(12+4*w,0,0); tail(a,p,16,base=-52,mid=16,tip=14)
    for i in range(4): a[f'leg{i}']=rot(25 if i<2 else -52,0,0 if i<2 else (9 if i%2 else -9)); a[f'shin{i}']=rot(0 if i<2 else -6)
    a['leg1']=rot(-48+17*w); a['shin1']=rot(-12+14*w); return world(a,{'body':(0,.02,-.05)})
def jump(p):
    a={}; u=sin(math.pi*p); t=1-2*p; tail(a,p,3,base=-60,mid=6,tip=10); a['body']=rot(-20*t*u); a['head']=rot(10*t*u)
    for i in range(4): a[f'leg{i}']=rot((-66 if i<2 else 58)*u); a[f'shin{i}']=rot((26 if i<2 else -8)*u)
    return world(a)
def baked(fn,n,floor=None):
    fr=[fn(i/n) for i in range(n)]
    if floor is not None: # planted gait: the lowest paw point sits on the rest height
        low=min((m@Vector((0,-.012,-.092))).z for w in fr for m,k in zip(w,name) if k.startswith('shin'))
        d=Matrix.Translation((0,0,floor-low)); fr=[[w[0]]+[d@m for m in w[1:]] for w in fr]
    return fr
base=min((m@Vector((0,-.012,-.092))).z for m,k in zip(world({}),name) if k.startswith('shin'))
clips=[px.clip('idle',6,0,baked(idle,60)),px.clip('walk',.8,.30,baked(walk,24,base)),px.clip('run',.45,.95,baked(run,24,base)),
       px.clip('pet',1.5,0,baked(pet,30)),px.clip('sleep',4,0,baked(sleep,24)),px.clip('sit',3,0,baked(sit,30)),px.clip('spin',.5,0,baked(spin,16)),px.clip('flip',1.15,0,baked(flip,36)),px.clip('dance',.9,0,baked(dance,24)),px.clip('emote1',3.6,0,baked(emote1,64)),px.clip('emote2',3,0,baked(emote2,54)),px.clip('bump',.9,0,baked(bumped,24)),px.clip('grab',.8,0,baked(grab,22)),px.clip('offer',1.6,0,baked(offer,24)),px.clip('jump',.45,0,baked(jump,14))]
table=[(n,p) for n,p,_ in J]
MOVES=[('dance',.25,-20,8),('dance',.75,-20,8),('emote1',.45,-30,8),('emote2',.45,-80,6),('bump',.13,-80,6),('grab',.45,-70,8),('offer',.12,-30,8),('jump',.5,-80,6)]
if os.environ.get('CLIPS'): px.reclip(out,table,clips,'-' if prev=='-' else os.path.join(prev,'cat-moves.png'),MOVES,span=.72,look=.27); sys.stdout.flush(); os._exit(0)
mesh,img=sc.build(parts,1024)
mesh['bind']=[px.unity(Matrix.Translation(bl(r))).inverted() for r in rest]
px.write(out,table,clips,mesh); sc.write_texture(out.replace('.pet','.tex'),img)
T=mesh['t']; far=lambda i: mesh['part'][i]==0 and mesh['v'][i][2]<.03 or mesh['v'][i][1]<.215
px.icon(os.path.join(folder,'cat-icon.pet'),mesh['v'],mesh['n'],mesh['uv'],[i for k in range(0,len(T),3) if not any(far(j) for j in T[k:k+3]) and max(mesh['w'][T[k]],key=lambda a:a[1])[0] in(X('head'),X('eye.L'),X('eye.R')) for i in T[k:k+3]])
if prev!='-':
    get=lambda n,i: next(c for c in clips if c['name']==n)['frames'][i]
    sc.picture(os.path.join(prev,'cat.png'),mesh,img,[(get('idle',0),-35,12),(get('idle',0),0,5),(get('idle',0),-90,5),(get('idle',0),150,15),(get('walk',5),-60,8),(get('run',6),-90,5),(get('pet',5),-30,10),(get('sleep',5),-40,22),(get('sit',3),-90,5),(get('sit',3),-30,10),(get('spin',3),-50,10),(get('flip',18),-90,5)],px.unity,span=.72,look=.27)
B=lambda at_,r:Ball(0,at_,r,k=.12,axis=(1,0,0))
bp=[Limb(0,(-.5,0,0),(.5,0,0),.125,.125,k=.1)]+[B((x*.53,y*.125,0),(.17,.155,.145)) for x in(-1,1) for y in(-1,1)]
def ivory(P,N,c_,d,ao,t):
    n=noise(P*np.array([5,16,16]))*.7+.3*noise(P*40); r=mix(hexc('d8b98c'),hexc('fff6e2'),np.clip(n*1.5-.05,0,1)); pits=step(.80,.88,noise(P*26+9))*step(.35,.5,np.abs(P[:,0])); return shade(mix(r,hexc('a98558'),pits*.6),ao,(.6,.42,.3),.6)
bm,bi=sc.build([Part('bone',bp,.018,2200,ivory)],256,reach=.35)
px.icon(os.path.join(folder,'bone-icon.pet'),bm['v'],bm['n'],bm['uv'],bm['t']); sc.write_texture(os.path.join(folder,'bone-icon.tex'),bi)
