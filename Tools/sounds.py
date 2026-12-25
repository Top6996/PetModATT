# uv run --with numpy python sounds.py <meow.wav> <assets dir>   Mono 32 kHz PCM16 effects. All but the meow are synthesised.
import sys, os, wave, numpy as np
R=32000; rng=np.random.default_rng(7); TAU=2*np.pi
def t(s): return np.arange(int(R*s))/R
def band(x,lo,hi):
    f=np.fft.rfftfreq(len(x),1/R); X=np.fft.rfft(x)
    return np.fft.irfft(X/(1+(lo/np.maximum(f,1e-3))**4)/(1+(f/hi)**4),len(x))
def fade(x,a=.004,b=.03):
    n=len(x); e=np.minimum(1,np.arange(n)/(a*R))*np.minimum(1,np.arange(n)[::-1]/(b*R)); return x*e
def save(name,x,peak=.8):
    x=fade(x-x.mean()); x=x/np.abs(x).max()*peak
    with wave.open(os.path.join(sys.argv[2],name+'.wav'),'wb') as w:
        w.setparams((1,2,R,0,'NONE','')); w.writeframes((x*32767).round().astype('<i2').tobytes())
    f=np.fft.rfftfreq(len(x),1/R); P=np.abs(np.fft.rfft(x))**2
    print(f'{name:14s} {len(x)/R:.2f}s peak {np.abs(x).max():.2f} rms {np.sqrt((x**2).mean()):.3f} centre {(f*P).sum()/P.sum():.0f} Hz')
w=wave.open(sys.argv[1]); m=np.frombuffer(w.readframes(w.getnframes()),'<i2').reshape(-1,w.getnchannels()).mean(1)/32768
sr=w.getframerate(); m=band(np.interp(np.arange(int(len(m)*R/sr))*sr/R,np.arange(len(m)),m),60,14000); save('cat-meow',m)
def purr():
    s=t(2.6); out=np.zeros(len(s)); p=0.
    noise=band(rng.standard_normal(len(s)),90,900)
    while p<2.5:
        cyc=(p%1.3)/1.3; inhale=cyc<.45; rate=27 if inhale else 23.5; i=int(p*R); n=min(int(.036*R),len(s)-i); k=np.arange(n)/R
        amp=(.65 if inhale else 1)*np.sin(np.pi*min(1,(cyc/.45 if inhale else (cyc-.45)/.55)))**.5
        out[i:i+n]+=amp*np.exp(-k*95)*(np.sin(TAU*(150 if inhale else 118)*k)+.5*np.sin(TAU*290*k)+1.3*noise[i:i+n]/noise.std()*.5)
        p+=1/rate*(1+.03*rng.standard_normal())
    return band(out,70,1600)
save('cat-purr',purr(),.75)
def voice(d,f,harm,breath):
    s=t(d); ph=TAU*np.cumsum(f(s/d))/R; x=sum(a*np.sin(k*ph) for k,a in harm.items())
    return (x+breath*band(rng.standard_normal(len(s)),900,6000))*np.sin(np.pi*np.minimum(1,s/d))**.6*np.exp(-1.3*s/d)
def mix(d,*parts):
    o=np.zeros(int(R*d))
    for at,x,g in parts: i=int(at*R); n=min(len(x),len(o)-i); o[i:i+n]+=x[:n]*g
    return o
yip=lambda d,b: voice(d,lambda u:b*(1+.75*np.sin(np.pi*u**.6)),{1:1,2:.55,3:.3,4:.14},.35)
def bell(f,d=.9):
    s=t(d); return sum(a*np.sin(TAU*f*k*s+k)*np.exp(-s*q) for k,a,q in((1,1,5),(2.41,.6,8),(3.9,.4,13),(5.3,.25,20)))
save('kitsune-yip',mix(1.15,(0,yip(.17,640),1),(.23,yip(.24,720),1),(.02,bell(2350),.16),(.27,bell(2620),.16)))
coo=voice(.62,lambda u:(520+190*np.sin(np.pi*u))*(1+.045*np.sin(TAU*17*u)),{1:1,2:.35,3:.12},.12)
save('kitsune-happy',mix(1.5,(0,coo,1),(.55,yip(.13,800),.55),(.05,bell(2350),.22),(.3,bell(2790),.2),(.62,bell(3130),.18)),.7)
s=t(3.4); n=rng.standard_normal(len(s)); g=lambda c,w:np.exp(-((s-c)/w)**2)
save('pet-sleep',band(n,250,1500)*g(.75,.42)*.7+band(n,150,900)*g(2.1,.6)+.15*np.sin(TAU*95*s)*g(2.1,.5)*(1+np.sin(TAU*21*s)),.5)
# Bunny boy: a soft two-note hum and a small giggle with light chimes. Sung vowel formants keep it voice-like.
def hum(d,f,vib=5.5,formants=((620,1),(1250,.5),(2900,.16)),breath=.05):
    s=t(d); pitch=f(s/d)*(1+.012*np.sin(TAU*vib*s)*np.minimum(1,s/.15)); ph=TAU*np.cumsum(pitch)/R; x=np.zeros(len(s))
    for k in range(1,16):
        fk=k*pitch.mean(); g=sum(a*np.exp(-((fk-c)/(.22*c+90))**2) for c,a in formants)+.05/k; x+=g*np.sin(k*ph+k*k*.7)
    e=np.minimum(1,s/.03)*np.minimum(1,(d-s)/(.4*d)); return (x+breath*band(rng.standard_normal(len(s)),1500,7000))*e
save('bunny-hello',mix(1.1,(0,hum(.24,lambda u:392+30*u),1),(.22,hum(.55,lambda u:523+22*np.sin(np.pi*u)),1),(.24,bell(2093,.7),.12)),.75)
ha=lambda b: hum(.12,lambda u:b*(1.08-.16*u),formants=((780,1),(1350,.6),(3000,.2)),breath=.3)
save('bunny-happy',mix(1.6,(0,ha(560),.9),(.15,ha(600),1),(.30,ha(580),.85),(.47,hum(.7,lambda u:494+40*np.sin(np.pi*u)),.8),(.1,bell(2637,.8),.10),(.5,bell(3136,.8),.09)),.7)
