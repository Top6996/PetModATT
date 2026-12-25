# uv run --with numpy python voicesamples.py <candidates> <out>   Short montages of the bunny voices to choose from by ear.
import sys,wave,os,numpy as np
I,O=sys.argv[1:3]; os.makedirs(O,exist_ok=True)
def rd(n):
    with wave.open(f'{I}/bunny-{n}.wav') as w: assert w.getframerate()==32000; return np.frombuffer(w.readframes(w.getnframes()),'<i2')/32768
def pitch(x,p): return np.interp(np.arange(0,len(x)-1,p),np.arange(len(x)),x)
talk=['hello1','chat1','happy4','give1','danger1','happy1','back2','bye1']
S={'1 Bright voice - as recorded':(talk,1),'2 Bright voice - a bit lower, more boyish':(talk,.90),'3 Bright voice - a bit higher, more anime':(talk,1.09),
 '4 Catgirl - excited, meows and cheers':(['fight1','climb1','level1','fight4','attack1','attack2','win1','lose1'],1),
 '5 Catgirl - a bit lower, more boyish':(['fight1','climb1','level1','fight4','attack1','attack2','win1','lose1'],.90),
 '6 Mostly sounds, hardly any words':(['danger1','happy1','climb2','bump3','happy2','attack8','happy3','climb3'],1)}
for n,(L,p) in S.items():
    x=np.concatenate([np.concatenate([pitch(rd(l),p),np.zeros(14000)]) for l in L])
    with wave.open(f'{O}/{n}.wav','wb') as w: w.setparams((1,2,32000,0,'NONE','')); w.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes())
    print(n,round(len(x)/32000,1),'s')
