# uv run --with numpy python sounds22.py <assets folder>    Sounds for 2.2: punches, claws, blasts, eggs, water, races. All synthesised here.
import sys,os,wave,numpy as np
R=32000; TAU=2*np.pi; rng=np.random.default_rng(22); t=lambda s: np.arange(int(R*s))/R; N=lambda s: rng.standard_normal(len(s))
def band(x,lo,hi): f=np.fft.rfftfreq(len(x),1/R); return np.fft.irfft(np.fft.rfft(x)/(1+(lo/np.maximum(f,1e-3))**4)/(1+(f/hi)**6),len(x))
def sweep(s,f): return np.sin(TAU*np.cumsum(f)/R)
def room(x,wet=.16,size=.5): n=int(R*size); ir=band(rng.standard_normal(n)*np.exp(-np.arange(n)/R*9),250,6000); ir/=np.sqrt((ir**2).sum()); m=len(x)+n; y=np.fft.irfft(np.fft.rfft(x,m)*np.fft.rfft(ir,m),m); return np.concatenate([x,np.zeros(n)])+wet*y[:m]
def save(name,x,peak=.8,wet=.14,size=.45):
    x=room(np.tanh(1.6*x/np.abs(x).max()),wet,size); x=x-x.mean(); live=np.flatnonzero(np.abs(x)>np.abs(x).max()*.008); x=x[:max(live[-1]+400,7000)]; n=len(x); x=x*np.minimum(1,np.arange(n)/60)*np.minimum(1,np.arange(n)[::-1]/900); x=x/np.abs(x).max()*peak
    with wave.open(os.path.join(sys.argv[1],'fx-'+name+'.wav'),'wb') as w: w.setparams((1,2,R,0,'NONE','')); w.writeframes((x*32767).round().astype('<i2').tobytes())
    print(name,round(n/R,2),end=' | ')
def j(*p):
    n=max(int(at*R)+len(x) for at,x,g in p); o=np.zeros(n)
    for at,x,g in p: i=int(at*R); o[i:i+len(x)]+=x/np.abs(x).max()*g
    return o
def punch(f,d=.24,click=1): s=t(d); return sweep(s,f*(1+2.2*np.exp(-s*38)))*np.exp(-s*17)+click*.8*band(N(s),700,5200)*np.exp(-s*75)
def bell(f,d=.9,q=5): s=t(d); return (np.sin(TAU*f*s)+.4*np.sin(TAU*f*2.756*s)*np.exp(-s*6)+.2*np.sin(TAU*f*5.4*s)*np.exp(-s*12))*np.exp(-s*q)
def whoosh(d,lo,hi,c=.5): s=t(d); u=s/d; g=np.exp(-((u-c)/.22)**2); a,b=band(N(s),lo,lo*3),band(N(s),hi*.5,hi); return (a/a.std()*(1-g*.5)+b/b.std()*g)*g
for i,f in enumerate((88,112,140)): save(f'hit{i+1}',punch(f,click=.7+.3*i))
for i in range(2): s=t(.26); save(f'slash{i+1}',whoosh(.26,1500,9500,.35)+.35*np.sin(TAU*(3100+700*i)*s)*np.exp(-s*24)*rng.uniform(.8,1),.7,.10)
for i in range(2): save(f'whoosh{i+1}',whoosh(.42+.1*i,350,3600-700*i),.6,.08)
s=t(1.3); save('boom',j((0,sweep(s,34+70*np.exp(-s*9))*np.exp(-s*3.4),1),(0,band(N(s),60,900)*np.exp(-s*5),.8),(0,band(N(s),900,6000)*np.exp(-s*16),.5)),.82,.3,.9)
s=t(.75); save('fire',band(N(s),180,2600)*np.minimum(1,s/.05)*np.exp(-s*3.6)*(1+.5*np.sin(TAU*23*s)),.65)
s=t(.2); save('clap',j(*[(.007*i,band(N(s),900,5200)*np.exp(-s*(150-28*i)),1) for i in range(4)],(.0,punch(190,.2,.3),.5)),.8,.22,.4)
save('crack',j(*[(q,band(N(t(.05)),1500,8500)*np.exp(-t(.05)*120),g) for q,g in((0,1),(.03,.6),(.09,.9),(.12,.5),(.2,.7))]),.7,.1)
save('hatch',j((0,band(N(t(.12)),1200,8000)*np.exp(-t(.12)*50),.8),*[(.12+.075*i,bell(f,1.2,4),.7) for i,f in enumerate((784,988,1175,1568,1976,2349,3136))]),.75,.35,1.1)
s=t(.6); drops=j(*[(.12+.05*i+rng.uniform(0,.03),sweep(t(.09),rng.uniform(700,1700)*(1+3*t(.09)))*np.exp(-t(.09)*38),rng.uniform(.2,.5)) for i in range(8)]); save('splash',j((0,band(N(s),350,4200)*np.minimum(1,s/.012)*np.exp(-s*8),1),(0,drops,.5)),.65,.12)
save('beep',bell(880,.35,11),.6); save('go',j((0,bell(1319,.7,5),1),(0,bell(1760,.7,5),.7)),.7)
save('win',j(*[(q,bell(f,.9,4),1) for q,f in((0,784),(.12,988),(.24,1175),(.40,1568),(.40,1976),(.40,1175))]),.75,.3,.9)
s=t(1.35); save('charge',sweep(s,120*2**(s*2.1))*(.3+s)*.6+.5*sweep(s,241*2**(s*2.1))*(.2+s)+.3*band(N(s),800,5000)*s,.6,.15)
save('bounce',sweep(t(.26),190+260*np.sin(np.pi*np.minimum(1,t(.26)/.2)))*np.exp(-t(.26)*11),.65,.08)
s=t(1.4); save('stomp',j((0,sweep(s,28+46*np.exp(-s*12))*np.exp(-s*4.2),1),(.02,band(N(s),50,420)*np.exp(-s*4),.9)),.82,.25,.8)
s=t(1.0); save('hum',np.sin(TAU*s*(180+25*np.sin(TAU*7*s)))*np.sin(np.pi*s)**.5*.7+band(N(s),90,420)*np.sin(np.pi*s),.6,.3,.9)
