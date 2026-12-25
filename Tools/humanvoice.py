# uv run --with numpy --with soundfile python humanvoice.py <packs folder> <out> [pitch]   With a pitch: only the bright voice, as in the mod (0.90).   Bunny Boy's voice: real recordings by Cici Fyre (CC0, no AI).
import sys,os,glob,wave,re,numpy as np, soundfile as sf
P,O=sys.argv[1:3]; PITCH=float(sys.argv[3]) if len(sys.argv)>3 else 1; R=32000; B=P+'/bright/Free Voice Clips Pack - Bright Female__'; C=P+'/catgirl/'; T=P+'/rpg/Type 1__'
b=lambda n,*t: [f'{B}0{i}-{n}.wav' for i in(t or (1,2,3))]; c=lambda d,f,*t: [f'{C}{d}__00{i}_{f}.wav' for i in t]
M=dict(hello=b('hello')+b('hey',1,2),happy=b('laughter')+b('thank you',1,2),chat=b('how are you',1,2)+b('actually',1)+b('laughter',2)+b('okay',2),bump=b('anime gasp',1,2)+[T+'damaged1.wav',T+'damaged2.wav'],climb=c('jump','jump',1,3,5),wait=b('hey',3)+b('what',1),fetch=b('okay')+c("i_ll do my best",'ill-do-my-best',1),
 give=b('thank you',3)+b('hey',2),meet=b('hello',2,3)+b('good afternoon',1),ask=b('hey',1)+b('how',1),sleep=b('i_m a little under the weather today',1),danger=b('anime gasp'),hurt=b('what',2,3),night=b('good evening'),morning=b('good morning'),work=c("i_ll do my best",'ill-do-my-best',2,3),gaze=b('what',1,3)+b('why',1),friend=b('hey',2)+b('how are you',3),back=b('hello',1,3),home=b('laughter',3),
 guard=b('okay',1,3),alarm=b('anime gasp',3)+b('hey',3),level=c('congratulations','congratulations',1,2),outfit=b('laughter',1,2),more=b('okay',2),lonely=b('why',2)+b('how',2),bye=b('bye')+b('see ya later')+b('goodbye',1),fight=c("i_ll do my best",'ill-do-my-best',1,2,3)+c('power meter full','power-meter-full',1),attack=c('swing','swing',1,2,3,4,5,6,7)+[T+f'attack{i}.wav' for i in(1,2,3)],hit=[T+f'damaged{i}.wav' for i in(1,2,3)],win=c('congratulations','congratulations',3)+b('laughter',1,3),lose=c('we lost','we-lost',1,2,3),fly=b('laughter',2)+b('anime gasp',2),fuse=c('power meter full','power-meter-full',2,3))
if PITCH!=1: # the chosen voice: Bright Female only, so the bunny never changes character
    M=dict(hello=b('hello')+b('hey',1,2),happy=b('laughter')+b('thank you',1,2),chat=b('how are you',1,2)+b('actually',1,2)+b('laughter',2)+b('okay',2),bump=b('anime gasp',1,2)+b('what',2),wait=b('hey',3)+b('what',1),fetch=b('okay'),give=b('thank you',3)+b('hey',2),meet=b('hello',2,3)+b('good afternoon',1),ask=b('hey',1)+b('how',1),sleep=b('see ya later',1,2),
     danger=b('anime gasp'),hurt=b('what',2,3),night=b('good evening'),morning=b('good morning'),gaze=b('what',1,3)+b('why',1),friend=b('hey',2)+b('how are you',3),back=b('hello',1,3),home=b('laughter',3),guard=b('okay',1,3),alarm=b('anime gasp',3)+b('hey',3),outfit=b('laughter',1,2),more=b('okay',2),lonely=b('why',2)+b('how',2),
     fight=b('hey',1,3)+b('actually',2),attack=b('hey'),hit=b('anime gasp',2,3)+b('what',2),win=b('laughter')+b('thank you',1),lose=b('why')+b('what',3),fly=b('laughter',2)+b('anime gasp',2),fuse=b('anime gasp',1)+b('what',1))
n=0
for k,F in M.items():
    for i,f in enumerate(F,1):
        if not os.path.exists(f): print('MISSING',f); continue
        x,sr=sf.read(f); x=x.mean(1) if x.ndim>1 else x; x=np.interp(np.arange(int(len(x)*R/sr/PITCH))*sr*PITCH/R,np.arange(len(x)),x); e=np.sqrt(np.convolve(x*x,np.ones(480)/480,'same')); l=np.flatnonzero(e>e.max()*.03); x=x[max(0,l[0]-500):l[-1]+1800]; x-=x.mean(); p=np.percentile(np.abs(x),99.5); x=np.tanh(x/p*.95); x=x/np.abs(x).max()*.8; m=len(x); x*=np.minimum(1,np.arange(m)/120)*np.minimum(1,np.arange(m)[::-1]/900); x=np.pad(x,(0,max(0,7000-m)))
        with wave.open(f'{O}/bunny-{k}{i}.wav','wb') as w: w.setparams((1,2,R,0,'NONE','')); w.writeframes((x*32767).round().astype('<i2').tobytes())
        n+=1
print(n,'human recordings')
