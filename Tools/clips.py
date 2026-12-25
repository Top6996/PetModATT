# uv run --with numpy python clips.py <wh_words.json> <assets folder>
# Cuts whole phrases out of official White House videos (public domain, archive.org item the-white-house_202107).
import sys,os,json,re,wave,numpy as np
R=32000; W=json.load(open(sys.argv[1])); norm=lambda s: re.sub(r"[^a-z0-9' ]","",s.lower()).split()
LINES={ # name: (part of the video title, exact phrase, which occurrence)
 'hello1':('We Need the Wall',"we have to build a wall it will get built"),'hello2':('Address to the Nation',"my fellow americans"),'hello3':('We Need the Wall',"i've already started building the wall"),
 'happy1':('on the Border Wall',"you're doing a fantastic job thank you very much"),'happy2':('Border Security',"we've done a really fantastic job"),'happy3':('Tremendous',"a lot of good things can happen"),
 'chat1':('We Need the Wall',"a lot of progress has been made watch what happens"),'chat2':('on the Border Wall',"the wall is going up it's going up fast"),'chat3':('Winning Again',"america is winning again like never before"),'chat4':('We Need the Wall',"the fact is we need the wall"),'chat5':('on the Border Wall',"it's having a tremendous impact"),'chat6':('We Need the Wall',"everybody knows it"),
 'bump1':('We Need the Wall',"well they're not telling the truth"),'bump2':('on the Border Wall',"we don't want them in our country") ,'climb1':('on the Border Wall',"they're fighting us at every step"),'climb2':('on the Border Wall',"it's going up fast"),
 'wait1':('We Need the Wall',"i'm fighting very hard"),'wait2':('Tremendous',"it doesn't seem to get there"),'fetch1':('Border Security',"i will do it"),'fetch2':('We Need the Wall',"we're going to complete it"),'fetch3':('We Need the Wall',"so important"),
 'give1':('on the Border Wall',"thank you very much"),'give2':('Border Security',"and that's what we're going to do for the american people"),'meet1':('We Need the Wall',"you can look at their eyes"),'meet2':('Tremendous',"we're going to have many meetings"),'ask1':('Border Security',"whatever it takes"),'sleep1':('Tremendous',"i think it will"),'danger1':('Prototypes',"it's a dangerous job"),'guard1':('Prototypes',"we must enforce our laws and protect our people"),'guard2':('Prototypes',"the border wall is truly our first line of defense"),'night1':('Address to the Nation',"thank you and good night"),'work1':('Prototypes',"who are doing an amazing job"),'friend1':('Prototypes',"i know so many of you"),'level1':('Prototypes',"we're looking at it very very strong"),'back1':('Prototypes',"thank you everybody"),'happy4':('Prototypes',"thank you very much everybody"),'show1':('We Need the Wall',"we have to build a wall") }
del LINES['bump2']
for key,(title,phrase) in LINES.items():
    n=next((k for k in W if title.lower() in k.lower()),None); q=norm(phrase)
    if not n: print('NO VIDEO',key); continue
    ws=[(a,b,x) for a,b,t in W[n]['words'] for x in (norm(t) or [''])]; ws=[w for w in ws if w[2]]
    at=next((i for i in range(len(ws)-len(q)+1) if [w[2] for w in ws[i:i+len(q)]]==q),None)
    if at is None: print('NOT FOUND',key,phrase); continue
    x=np.load(W[n]['file']).astype(float)/32768; t0,t1=ws[at][0],ws[at+len(q)-1][1]; before=ws[at-1][1] if at else 0; after=ws[at+len(q)][0] if at+len(q)<len(ws) else len(x)/R
    e=np.sqrt(np.convolve(x**2,np.ones(640)/640,'same')) # cut in the quietest moment between words
    def quiet(a,b): a,b=int(max(0,a)*R),int(min(len(x)/R,b)*R); return a+int(np.argmin(e[a:b])) if b>a+32 else a
    i=quiet(max(before-.06,t0-.22),t0+.05); j=quiet(t1-.04,min(after+.06,t1+.30)); y=x[i:j]-x[i:j].mean(); f=np.fft.rfftfreq(len(y),1/R); y=np.fft.irfft(np.fft.rfft(y)/(1+(90/np.maximum(f,1e-3))**4),len(y)); m=len(y); y*=np.minimum(1,np.arange(m)/200)*np.minimum(1,np.arange(m)[::-1]/900); y=np.tanh(y/np.percentile(np.abs(y),99.3)*.9); y=y/np.abs(y).max()*.8
    with wave.open(os.path.join(sys.argv[2],f'trump-{key}.wav'),'wb') as w: w.setparams((1,2,R,0,'NONE','')); w.writeframes((np.pad(y,(0,300))*32767).round().astype('<i2').tobytes())
    print(f'{key:8s} {m/R:.2f}s  start noise {e[i]/e[i:j].max():.2f} end {e[min(j,len(e)-1)]/e[i:j].max():.2f}  {phrase}')
