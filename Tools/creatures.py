# uv run --with numpy python creatures.py <assets folder>    Voices for the galaxy dragon, and warnings for cat and fox.
import sys,os,wave,numpy as np
R=32000; TAU=2*np.pi; rng=np.random.default_rng(21); t=lambda s: np.arange(int(R*s))/R
def band(x,lo,hi): f=np.fft.rfftfreq(len(x),1/R); return np.fft.irfft(np.fft.rfft(x)/(1+(lo/np.maximum(f,1e-3))**4)/(1+(f/hi)**6),len(x))
def room(x,wet=.30,size=.9): n=int(R*size); ir=rng.standard_normal(n)*np.exp(-np.arange(n)/R*6.5); ir=band(ir,250,6000); ir/=np.sqrt((ir**2).sum()); m=len(x)+n; y=np.fft.irfft(np.fft.rfft(x,m)*np.fft.rfft(ir,m),m); return np.concatenate([x,np.zeros(n)])+wet*y[:m]
def save(name,x,peak=.8):
    x=x-x.mean(); live=np.flatnonzero(np.abs(x)>np.abs(x).max()*.006); x=x[:live[-1]+400]; n=len(x); x=x*np.minimum(1,np.arange(n)/160)*np.minimum(1,np.arange(n)[::-1]/1400); x=x/np.abs(x).max()*peak
    with wave.open(os.path.join(sys.argv[1],name+'.wav'),'wb') as w: w.setparams((1,2,R,0,'NONE','')); w.writeframes((x*32767).round().astype('<i2').tobytes())
    print(name,round(n/R,2),end=' | ')
def call(d,f,rough=0,breath=.12,form=((700,1),(1900,.55),(3600,.25)),a=.05): # a throat with resonances, so it sounds alive
    s=t(d); wob=band(rng.standard_normal(len(s)),1,30); p=f(s/d)*(1+.010*np.sin(TAU*6.3*s)+.012*wob/max(1e-9,wob.std())); ph=TAU*np.cumsum(p)/R; x=np.zeros(len(s))
    for k in range(1,22): fk=k*p; g=sum(q*np.exp(-((fk-c)/(.26*c+120))**2) for c,q in form)+.03; x+=g*np.sin(ph*k+k*k)/k**.35
    x*=1+rough*np.sin(TAU*(38*s+1.5*np.sin(TAU*2.1*s))); return (x+breath*band(rng.standard_normal(len(s)),500,7000)*3)*np.minimum(1,s/a)*np.minimum(1,(d-s)/(.38*d))**1.2
def chime(fs,gap=.07,d=1.1):
    o=np.zeros(int(R*(gap*len(fs)+d))+8)
    for i,f in enumerate(fs): s=t(d); y=(np.sin(TAU*f*s)+.4*np.sin(TAU*f*2.756*s)*np.exp(-s*6)+.2*np.sin(TAU*f*5.4*s)*np.exp(-s*12))*np.exp(-s*5); j=int(i*gap*R); o[j:j+len(y)]+=y
    return o
def j(*p):
    n=max(int(at*R)+len(x) for at,x,g in p); o=np.zeros(n)
    for at,x,g in p: i=int(at*R); o[i:i+len(x)]+=x/np.abs(x).max()*g
    return o
pi=np.pi; S=lambda u: np.sin(pi*u)
D=dict(hello1=j((0,call(.34,lambda u:430+330*S(u**.7)),1),(.36,call(.42,lambda u:520+420*u),.9),(.1,chime((1568,2093,2637)),.22)),hello2=j((0,call(.55,lambda u:380+420*S(u)),1),(.15,chime((2093,1760)),.2)),
 happy1=j((0,call(1.5,lambda u:150+25*np.sin(TAU*2*u),rough=.75,breath=.2,form=((420,1),(900,.5))),1),(.2,chime((1319,1568,2093,2637),.16),.18)),happy2=j((0,call(.2,lambda u:620+300*u),1),(.24,call(.2,lambda u:700+320*u),1),(.48,call(.34,lambda u:760+380*S(u)),1)),
 chat1=j((0,call(.26,lambda u:470+160*u),1),(.32,call(.18,lambda u:560-120*u),.8),(.56,call(.4,lambda u:430+260*S(u)),.9)),chat2=j((0,call(.7,lambda u:340+210*u**2),1),(.3,chime((2637,2349)),.16)),chat3=j(*[(.13*i,call(.11,lambda u,i=i:640+70*i+160*u),.9) for i in range(5)]),
 roar=j((0,call(1.7,lambda u:260+150*S(np.minimum(1,u*1.4))-60*u,rough=.55,breath=.5,form=((560,1),(1250,.8),(2700,.5)),a=.12),1),(.25,chime((784,1047,1319,1568,2093),.10,1.4),.22)),
 bump1=call(.3,lambda u:760-330*u,rough=.35,breath=.4),climb1=call(.3,lambda u:420+480*u),wait1=call(1.0,lambda u:640-230*u+50*np.sin(TAU*4*u)),fetch1=j((0,call(.16,lambda u:600+320*u),1),(.2,call(.2,lambda u:680+360*u),1)),give1=j((0,call(.4,lambda u:440+460*u),1),(.2,chime((1568,2093,2637)),.24)),meet1=call(.6,lambda u:390+430*u**2),ask1=j((0,call(.38,lambda u:500+260*u),1),(.55,call(.46,lambda u:540+400*u),1)),sleep1=call(1.7,lambda u:240-70*u,breath=.9,form=((420,1),(1000,.3)),a=.4),
 danger1=call(1.2,lambda u:165+20*np.sin(TAU*3*u),rough=.95,breath=.5,form=((380,1),(950,.7),(2100,.35)),a=.1),alarm1=j((0,call(.4,lambda u:480+360*S(u),rough=.3),1),(.5,call(.4,lambda u:520+400*S(u),rough=.3),1)),level1=j((0,chime((1047,1319,1568,2093,2637,3136),.09,1.5),.8),(.35,call(.8,lambda u:460+420*S(u)),.7)),night1=j((0,chime((2093,1760,1568,1319),.2,1.6),.7),(.3,call(.9,lambda u:360-60*u,breath=.3),.5)))
for k,x in D.items(): save('dragon-'+k,room(x,.26,.8))
s=t(1.1); hiss=band(rng.standard_normal(len(s)),2200,9500)*np.minimum(1,s/.05)*np.exp(-s*1.7)*(1+.25*np.sin(TAU*27*s)); save('cat-danger1',hiss,.6); h=int(.45*R); growl=call(.7,lambda u:330+260*S(u),rough=.7,breath=.4); save('cat-alarm1',np.concatenate([hiss[:h]/np.abs(hiss).max()*np.linspace(1,0,h)*.6,np.zeros(2500),growl/np.abs(growl).max()]),.75)
save('kitsune-danger1',call(1.3,lambda u:140+16*np.sin(TAU*3*u),rough=1,breath=.6,form=((420,1),(1100,.6),(2500,.3)),a=.12),.75); save('kitsune-alarm1',np.concatenate([np.concatenate([call(.17,lambda u:880-300*u,rough=.4,breath=.5),np.zeros(3800)]) for _ in range(3)]),.8)
s=t(2.2); n=len(s); c=chime((1047,1568,2093,3136,2637),.18,1.2); q=int(.2*R); pad=np.zeros(n); pad[q:min(n,q+len(c))]=c[:n-q]; save('cosmos',room(sum(np.sin(TAU*f*s*(1+.002*np.sin(TAU*.6*s+i))+i)*S(s/2.2)**1.5/(i+1.5) for i,f in enumerate((131,196,262,392,523,784)))+.3*pad,.5,1.2),.6)
