# uv run --with numpy python voices.py <raw folder> <assets folder>    Cartoon voices and effect sounds, mono 32 kHz PCM16.
import sys,os,wave,glob,numpy as np
R=32000; TAU=2*np.pi; rng=np.random.default_rng(5)
def band(x,lo,hi):
    f=np.fft.rfftfreq(len(x),1/R); return np.fft.irfft(np.fft.rfft(x)/(1+(lo/np.maximum(f,1e-3))**4)/(1+(f/hi)**6),len(x))
def save(name,x,peak=.8):
    x=x-x.mean(); n=len(x); x*=np.minimum(1,np.arange(n)/160)*np.minimum(1,np.arange(n)[::-1]/900); x=x/np.abs(x).max()*peak
    with wave.open(os.path.join(sys.argv[2],name+'.wav'),'wb') as w: w.setparams((1,2,R,0,'NONE','')); w.writeframes((x*32767).round().astype('<i2').tobytes())
    print(f'{name:14s} {n/R:.2f}s rms {np.sqrt((x**2).mean()):.3f}')
def stretch(x,k,N=1280): # change length, keep pitch
    H=N//4; w=np.hanning(N); n=int((len(x)-N)/(H/k)); out=np.zeros(n*H+N); norm=out.copy(); prev=None
    for i in range(n):
        c=int(i*H/k); best=c
        if prev is not None: # line the wave up with what came before
            lo=max(0,c-200); seg=x[lo:c+200+H]; q=np.correlate(seg,prev[:H],'valid') if len(seg)>H else [0]; best=min(lo+int(np.argmax(q)),len(x)-N-H-1)
        best=max(0,best); out[i*H:i*H+N]+=x[best:best+N]*w; norm[i*H:i*H+N]+=w; prev=x[best+H:best+H+H]
    return out/np.maximum(norm,.1)
def pitch(x,p): y=stretch(x,p); return np.interp(np.arange(0,len(y)-1,p),np.arange(len(y)),y)
for f in sorted(glob.glob(os.path.join(sys.argv[1],'*.wav'))):
    w=wave.open(f); x=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768; sr=w.getframerate(); x=np.interp(np.arange(int(len(x)*R/sr))*sr/R,np.arange(len(x)),x)
    loud=np.flatnonzero(np.abs(x)>.012); x=np.pad(x[max(0,loud[0]-300):loud[-1]+1500],(0,1600)); name=os.path.basename(f)[:-4]
    if name.startswith('hero'): # low, slow, rough
        x=pitch(x,.87); t=np.arange(len(x))/R; env=np.sqrt(np.maximum(band(x*x,0.1,18),0)); rough=1+.20*np.sin(TAU*(47+4*np.sin(TAU*1.7*t))*t); growl=band(rng.standard_normal(len(x)),180,1500)*env; x=np.tanh((x*rough+.07*growl)*2.2); x=band(x,85,6500)
    else: x=np.tanh(pitch(x,1.30)*1.9); x=band(x,170,11000)
    save(name,x)
t=lambda s: np.arange(int(R*s))/R
def pop(at,f,d,n): s=t(d); i=int(at*R); o=np.zeros(n); y=np.sin(TAU*f*s*(1+.5*s))*np.exp(-s*9)+.3*np.sin(TAU*f*2.01*s)*np.exp(-s*14); m=min(len(y),n-i); o[i:i+m]=y[:m]; return o
n=int(1.5*R); s=t(1.5); save('magic',sum(pop(.07*i,880*2**(k/12),.9,n)*(.9**i) for i,k in enumerate((0,4,7,12,16,19,24)))+.10*band(rng.standard_normal(n),5000,13000)*np.exp(-s*3),.6)
s=t(1.6); bricks=np.zeros(len(s))
for i in range(9): j=int((.05+.14*i)*R); k=t(.12); y=(np.sin(TAU*(150+12*i)*k)*np.exp(-k*45)+.6*band(rng.standard_normal(len(k)),500,4200)*np.exp(-k*70)); bricks[j:j+len(k)]+=y[:len(bricks)-j]
save('bricks',bricks,.65); s=t(1.1); f=band(rng.standard_normal(len(s)),250,3200); save('zap',(f*np.exp(-s*4)*(rng.random(len(s)//400+1).repeat(400)[:len(s)]>.35)+.35*np.sign(np.sin(TAU*(95+40*np.sin(TAU*31*s))*s))*np.exp(-s*5)),.55)
# ---- more cat and fox voices. The cat ones are reshaped from the original recording.
m=wave.open(os.path.join(sys.argv[2],'cat-meow.wav') if os.path.exists(os.path.join(sys.argv[2],'cat-meow.wav')) else sys.argv[3]); m=np.frombuffer(m.readframes(m.getnframes()),'<i2').astype(float)/32768
loud=np.flatnonzero(np.abs(m)>.03); m=np.pad(m[loud[0]:loud[-1]],(0,2000)); L=len(m)/R
def bend(x,f): u=np.cumsum(f(np.arange(len(x))/len(x))); u=u[u<len(x)-2]; return np.interp(u,np.arange(len(x)),x)
def room(x,n): return np.pad(x,(0,max(0,n)))
cat=dict(hello2=bend(m,lambda u:1.22-.12*u),hello3=np.concatenate([bend(m[:int(len(m)*.42)],lambda u:1.42+.15*u),np.zeros(1800),bend(m,lambda u:1.12+0*u)]),chat1=bend(m,lambda u:.92+.28*np.sin(np.pi*u)),chat2=bend(m[:int(len(m)*.5)],lambda u:1.55-.2*u),chat3=np.concatenate([bend(m[:int(len(m)*.35)],lambda u:1.7+0*u)]*2),
 bump=np.tanh(3.2*bend(m[:int(len(m)*.45)],lambda u:1.75-.55*u)),wait=bend(m,lambda u:.80+.10*np.sin(6.28*3*u)),give=bend(m[:int(len(m)*.6)],lambda u:1.3+.45*u),meet=bend(m[:int(len(m)*.5)],lambda u:1.1+.7*u),ask=np.concatenate([bend(m[:int(len(m)*.5)],lambda u:1.35+.4*u),np.zeros(5000),bend(m[:int(len(m)*.55)],lambda u:1.3+.6*u)]))
for k,x in cat.items(): save('cat-'+k,room(x,0),.8 if k!='bump' else .6)
def fox(d,f,harm=((1,1),(2,.6),(3,.34),(4,.18),(5,.08)),breath=.25,growl=0,env=None):
    s=t(d); p=f(s/d); ph=TAU*np.cumsum(p)/R; x=sum(a*np.sin(k*ph+k) for k,a in harm)*(1+growl*np.sin(TAU*61*s)); e=env(s/d) if env else np.sin(np.pi*np.minimum(1,s/d))**.5*np.exp(-1.1*s/d); return (x+breath*band(rng.standard_normal(len(s)),700,6500))*e
def join(*p): return np.concatenate([np.pad(x,(0,int(g*R))) for x,g in p])
yap=lambda b,d=.13: fox(d,lambda u:b*(1+.6*np.sin(np.pi*u**.55)))
chirp=lambda b: fox(.09,lambda u:b*(1+.5*u),breath=.1)
kit=dict(hello2=join((yap(700),.07),(yap(760),.07),(yap(880,.2),.05)),hello3=join((fox(.42,lambda u:560+420*np.sin(np.pi*u)),.05),(yap(820),.05)),chat1=join(*[(chirp(900+60*(i%3)),.05) for i in range(6)]),chat2=fox(.75,lambda u:620+120*np.sin(TAU*2.5*u)+150*u,breath=.1),chat3=join((yap(610,.16),.12),(yap(640,.16),.1)),
 howl=fox(2.6,lambda u:(430+260*np.minimum(1,u*3.2)-90*np.maximum(0,u-.7)/.3)*(1+.012*np.sin(TAU*14*u)),harm=((1,1),(2,.34),(3,.14)),breath=.06,env=lambda u:np.minimum(1,u*7)*np.minimum(1,(1-u)*3.2)),
 bump=fox(.3,lambda u:1150-520*u,growl=.3,breath=.5),climb=join((chirp(760),.09),(chirp(860),.09),(chirp(980),.05)),wait=fox(.95,lambda u:980-260*u+70*np.sin(TAU*5*u),breath=.12),fetch=join((yap(790,.11),.05),(yap(900,.11),.05)),give=join((fox(.3,lambda u:640+380*u,breath=.12),.04),(chirp(1080),.05)),meet=fox(.5,lambda u:520+520*u**2,breath=.15),ask=join((fox(.36,lambda u:700+300*u,breath=.1),.16),(fox(.42,lambda u:740+420*u,breath=.1),.05)))
for k,x in kit.items(): save('kitsune-'+k,x,.75)
