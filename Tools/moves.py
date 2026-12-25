# blender -b --python moves.py -- <assets folder> <preview folder or -> <bunny|trump|hero>     Own animations for each small person.
import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
D,prev,who=sys.argv[sys.argv.index('--')+1:][:3]; sys.argv=sys.argv[:sys.argv.index('--')+1]+[os.path.join(D,'x.pet'),'-']
import bunny as b, petexport as px
from bunny import rot,world,bump,ears_,gait,baked,seated,SHUT,BACK,TAU,sin,cos
import math
LR=(('L',1),('R',-1)); tri=lambda p:abs((p%1)*2-1)*2-1
def arms(a,x,y=7,ex=-14,ez=0,only=None):
    """x swings back (+) or forward (-), y lowers (+) or raises sideways (-), ex bends the elbow, ez turns the hand inwards (-)."""
    for s,k in LR:
        if only in(None,s): a['arm.'+s]=rot(x,y*k); a['fore.'+s]=rot(ex,0,ez*k)
def eyes(open_): return {'eye.L':(1,1,open_),'eye.R':(1,1,open_)}
def blink(p,*at): return max(.07,1-.93*max(bump(p,c,.03) for c in at))
def shut(m={},s={}): return dict(m,**{'eye.L':BACK,'eye.R':BACK}),dict(s,**{'eye.L':SHUT,'eye.R':SHUT})
def knees(a,d): # bend both legs, feet flat
    for s,k in LR: a['leg.'+s]=rot(-d,2*k); a['shin.'+s]=rot(2*d); a['foot.'+s]=rot(-d)
drop=lambda d: -.157*(1-math.cos(math.radians(d)))

# ---- shared by all three, with a personal touch from `mood`: -1 grumpy, 0 proud, 1 sweet
mood=dict(bunny=1,trump=0,hero=-1)[who]
def bumped(p):
    a={}; hit=bump(p,.12,.14); wob=max(0,1-p)*sin(TAU*3.2*p); ears_(a,p,12,-20*hit,3); a['hips']=rot(-16*hit,5*wob); a['chest']=rot(-10*hit,4*wob); a['head']=rot(-20*hit+4*wob,9*wob,8*wob)
    arms(a,-58*hit-8,-34*hit+4,-40*hit-12,-10); a['leg.R']=rot(26*hit); a['shin.R']=rot(12*hit); return world(a,{'hips':(0,.03*hit,0)},eyes(.35+.65*(p>.35)))
def grab(p):
    a={}; down=bump(p,.45,.45); d=48*down; knees(a,d); ears_(a,p,4,10*down); a['hips']=rot(24*down); a['chest']=rot(16*down); a['head']=rot(-20*down); arms(a,-18-34*down,4,-14-20*down*(1-down),-14); a['leg.L']=rot(-d-24*down,2); a['leg.R']=rot(-d-24*down,-2); return world(a,{'hips':(0,.02*down,drop(d))},eyes(blink(p,.9)))
def offer(p):
    a={}; n=sin(TAU*2*p); ears_(a,p,6,2,2); a['chest']=rot(-4); a['head']=rot(-9+2*n,8*sin(TAU*p) if mood>0 else 0,0); arms(a,-52+3*n,3,-46+4*n,-16,'R'); arms(a,-8,9,-20,-6,'L') if mood>=0 else [a.__setitem__('arm.L',rot(2,20)),a.__setitem__('fore.L',rot(-50,0,-96))]; return world(a,{},eyes(blink(p,.4)))
def jump(p):
    a={}; up=sin(math.pi*p); ears_(a,p,3,26*(1-2*p)); a['hips']=rot(8*(1-2*p)); a['head']=rot(-8); arms(a,-30*up,-46*up,-24,-4); a['leg.L']=rot(-58*up,2); a['shin.L']=rot(54*up); a['leg.R']=rot(-14*up+22*p*up,-2); a['shin.R']=rot(38*up); return world(a)

if who=='bunny':
    def idle(p): # soft sway, hands together
        a={}; q=sin(TAU*p); n=sin(TAU*2*p); ears_(a,p,6,2,2); a['hips']=rot(0,2.2*q); a['chest']=rot(1.5*n,-3*q,4*q); a['head']=rot(1.5*n,7*q,9*sin(TAU*p+.6)); arms(a,-34+2*n,6,-58,-44); e=blink(p,.2,.24,.7); return world(a,{'chest':(0,0,.002*n)},eyes(e))
    def walk(p): # light skip with arms out
        a={}; gait(a,p,31,54,18,16,20); ears_(a,p,13,8,2); h=abs(sin(TAU*p)); a['hips']=rot(2,4*sin(TAU*p),6*cos(TAU*p)); a['chest']=rot(-2,-5*sin(TAU*p),-8*cos(TAU*p)); a['head']=rot(-4,6*sin(TAU*p),3*cos(TAU*p)); arms(a,8*cos(TAU*p),-22+8*h,-10,6); return world(a)
    def run(p): # arms trail behind
        a={}; gait(a,p,54,90,26,0,0); ears_(a,p,8,46,2); a['hips']=rot(19,0,6*cos(TAU*p)); a['chest']=rot(9,0,-8*cos(TAU*p)); a['head']=rot(-26+2*cos(TAU*2*p)); arms(a,74+5*sin(TAU*2*p),2,-4,0); return world(a,{'hips':(0,0,.02*cos(TAU*2*(p-.38)))})
    def dance(p): # paws up like ears, hop side to side
        a={}; q=sin(TAU*p); n=sin(TAU*2*p); hop=abs(q); ears_(a,p,22,4,2); knees(a,15*(1-hop)); a['hips']=rot(0,11*q); a['chest']=rot(0,-6*q); a['head']=rot(0,-12*q,6*q); arms(a,-150,-12,-52+18*n,-18); m,s=shut({'hips':(.028*q,0,.03*hop+drop(15*(1-hop)))}); return world(a,m,s)
    def emote1(p): # big happy wave
        a={}; n=sin(TAU*4*p); on=min(1,6*p,6*(1-p)); ears_(a,p,10,0,3); a['hips']=rot(0,3*sin(TAU*2*p)); a['head']=rot(-4,11*sin(TAU*2*p)*on); arms(a,-10,8,-18); arms(a,-24*on,(-88+16*n)*on+7,-20-14*n*on,0,'R'); return world(a,{},eyes(blink(p,.5)))
    def emote2(p): # shy: paws on cheeks, twisting on one foot
        a={}; q=sin(TAU*2*p); on=min(1,5*p,5*(1-p)); ears_(a,p,5,26*on,2); a['hips']=rot(0,0,13*q*on); a['chest']=rot(4*on,0,6*q*on); a['head']=rot(13*on,10*q*on,-10*q*on); arms(a,-56*on,6,-16-92*on,-34*on); a['leg.R']=rot(8*on,3); a['foot.R']=rot(34*on,0,18*q*on); m,s=shut(); return world(a,m if on>.6 else {},s if on>.6 else {})
elif who=='trump':
    def idle(p): # chin up, fingertips together, slow proud look around
        a={}; q=sin(TAU*p); n=sin(TAU*2*p); a['hips']=rot(-3); a['chest']=rot(-3+n,0,3*q); a['head']=rot(-6+1.5*n,3*q,15*sin(TAU*p+.4)); arms(a,-24+1.5*n,8,-66,-46); [a.__setitem__('leg.'+s,rot(0,-6*k)) or a.__setitem__('foot.'+s,rot(0,6*k)) for s,k in LR]; return world(a,{'chest':(0,0,.002*n)},eyes(blink(p,.3,.8)))
    def walk(p): # wide steps, swinging arms, leaning forward
        a={}; gait(a,p,25,34,15,34,10); a['hips']=rot(9,4.5*sin(TAU*p),8*cos(TAU*p)); a['chest']=rot(2,-3*sin(TAU*p),-13*cos(TAU*p)); a['head']=rot(-12,0,5*cos(TAU*p)); return world(a)
    def run(p): # chest out, fists pumping
        a={}; gait(a,p,46,78,24,40,84); a['hips']=rot(4,5*sin(TAU*p),8*cos(TAU*p)); a['chest']=rot(-7,-4*sin(TAU*p),-15*cos(TAU*p)); a['head']=rot(-2+3*cos(TAU*2*p),0,6*cos(TAU*p)); return world(a,{'hips':(0,0,.013*cos(TAU*2*(p-.38)))})
    def dance(p): # the famous fist pump: arms push forward in turn, knees and hips keep time
        a={}; q=sin(TAU*p); n=abs(q); knees(a,13*n); a['hips']=rot(3,6*q,7*q); a['chest']=rot(2,-3*q,-9*q); a['head']=rot(-7+4*n,4*q)
        for s,k in LR: push=.5+.5*q*k; a['arm.'+s]=rot(-14-34*push,9*k); a['fore.'+s]=rot(-98+44*push,0,-10*k)
        return world(a,{'hips':(.012*q,0,drop(13*n))},eyes(.6))
    def emote1(p): # speech hands: in and out, then a finger up
        a={}; w=.5+.5*sin(TAU*3*p); on=min(1,6*p,6*(1-p)); up=bump(p,.72,.16); a['chest']=rot(-3,0,6*sin(TAU*p)); a['head']=rot(-8+4*sin(TAU*3*p)*on,4*sin(TAU*2*p),10*sin(TAU*p)); arms(a,(-34)*on-4,7-30*w*on,-16-46*on,(-34+52*w)*on); a['arm.R']=rot((-34-52*up)*on-4,-(7-30*w*on*(1-up))); a['fore.R']=rot(-16-46*on-34*up*on,0,-(-34+52*w)*on*(1-up)); return world(a,{},eyes(blink(p,.4)*.85))
    def emote2(p): # two thumbs up and a nod
        a={}; on=min(1,6*p,6*(1-p)); n=sin(TAU*2.0*p); a['hips']=rot(-4*on); a['chest']=rot(-5*on); a['head']=rot((-4+9*n)*on); arms(a,(-50+4*n)*on-4,2,-14-60*on,6*on); return world(a,{},eyes(.55))
else:
    def folded(a,x=0): # arms crossed on the chest
        a['arm.L']=rot(2+x,20); a['fore.L']=rot(-50,0,-96); a['arm.R']=rot(-12+x,-18); a['fore.R']=rot(-42,0,96)
    def idle(p): # arms crossed, tapping a foot, slow disapproving head shake
        a={}; n=sin(TAU*2*p); tap=max(0,sin(TAU*9*p))*(1 if .1<p<.62 else 0); folded(a,1.5*n); a['hips']=rot(-2,3); a['chest']=rot(3+1.2*n); a['head']=rot(6,-3,14*sin(TAU*3*p)*bump(p,.82,.16)); a['foot.R']=rot(-20*tap); a['leg.L']=rot(0,-4); return world(a,{'chest':(0,0,.002*n)},eyes(blink(p,.25,.7)*.8))
    def walk(p): # slouched stomp, hands down
        a={}; gait(a,p,24,42,8,9,34); h=cos(TAU*2*p); a['hips']=rot(7,5*sin(TAU*p),3*cos(TAU*p)); a['chest']=rot(12+2*h,-2*sin(TAU*p)); a['head']=rot(4+3*h,-3*sin(TAU*p)); [a.__setitem__('arm.'+s,rot(-4+7*cos(TAU*(p-(0 if s=="L" else .5))),13*k)) or a.__setitem__('fore.'+s,rot(-30,0,-20*k)) for s,k in LR]; return world(a)
    def run(p): # angry charge
        a={}; gait(a,p,50,86,24,52,86); a['hips']=rot(21,0,8*cos(TAU*p)); a['chest']=rot(11,0,-14*cos(TAU*p)); a['head']=rot(-24+3*cos(TAU*2*p),0,6*cos(TAU*p)); return world(a,{'hips':(0,0,.014*cos(TAU*2*(p-.38)))},eyes(.6))
    def dance(p): # refuses to enjoy it, but the head bobs
        a={}; q=sin(TAU*p); n=abs(q); folded(a); knees(a,8*n); a['hips']=rot(0,3.5*q); a['chest']=rot(2,-2*q); a['head']=rot(4+13*n,5*q); return world(a,{'hips':(0,0,drop(8*n))},eyes(.45))
    def emote1(p): # facepalm and a long sigh
        a={}; on=min(1,4*p,4*(1-p)); sh=sin(TAU*3*p); a['chest']=rot(12*on); a['head']=rot(20*on,0,9*sh*on); arms(a,-4,9,-16); a['arm.R']=rot(-66*on,-4); a['fore.R']=rot(-14-100*on,0,46*on); m,s=shut(); return world(a,m if on>.6 else {},s if on>.6 else {})
    def emote2(p): # villain laugh, shoulders shaking
        a={}; on=min(1,6*p,6*(1-p)); sh=sin(TAU*9*p); a['hips']=rot(-6*on); a['chest']=rot((-10+4*sh)*on); a['head']=rot((-20+5*sh)*on); arms(a,-46*on,5-20*on,-14-74*on,(-20+4*sh)*on); return world(a,{'chest':(0,0,.006*sh*on)},eyes(.4))
c=lambda n,s,st,f,k,pl=False: px.clip(n,s,st,baked(f,k,pl)); old={x['name']:x for x in b.clips}; sp=dict(bunny=(.74,.35,.5,1.0),trump=(.92,.33,.56,.95),hero=(.86,.31,.5,1.05))[who]
clips=[c('idle',6,0,idle,72),c('walk',sp[0],sp[1],walk,24,'each'),c('run',sp[2],sp[3],run,24,'min'),old['pet'],old['sleep'],old['sit'],old['spin'],old['flip'],c('dance',dict(bunny=.9,trump=1.0,hero=1.1)[who],0,dance,24),c('emote1',3,0,emote1,54),c('emote2',3,0,emote2,54),c('bump',.9,0,bumped,24),c('grab',.8,0,grab,22),c('offer',2,0,offer,24),c('jump',.5,0,jump,14)]
px.reclip(os.path.join(D,who+'.pet'),b.table,clips,'-' if prev=='-' else os.path.join(prev,who+'-moves.png'),[('idle',.1,-25,6),('walk',.12,-55,5),('run',.12,-75,4),('dance',.25,-10,5),('dance',.75,-10,5),('emote1',.45,-20,6),('emote1',.72,-20,6),('emote2',.45,-20,6),('bump',.13,-75,5),('grab',.45,-70,6),('offer',.3,-35,6),('jump',.5,-70,5)],span=.8,look=.34)
