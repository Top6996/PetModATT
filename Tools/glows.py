# uv run --with numpy python glows.py <assets folder>    Soft pictures for effects: glow, spark, ring, magic circles, smoke, streak.
import sys,os,gzip,struct,numpy as np
n=128; y,x=np.mgrid[0:n,0:n]; x=(x+.5)/n*2-1; y=(y+.5)/n*2-1; r=np.hypot(x,y); a=np.arctan2(y,x); rng=np.random.default_rng(3); st=lambda p,q,v: (lambda t:t*t*(3-2*t))(np.clip((v-p)/(q-p),0,1))
line=lambda d,w: np.exp(-(d/w)**2); edge=st(1,.92,r)
def save(name,al):
    im=np.ones((n,n,4)); im[...,3]=np.clip(al,0,1); im[0]=im[-1]=im[:,0]=im[:,-1]=(1,1,1,0)
    open(os.path.join(sys.argv[1],name+'-glow.tex'),'wb').write(gzip.compress(struct.pack('<i',-n)+(im*255).round().astype('u1').tobytes(),9,mtime=0)); print(name,round(al.mean(),3))
save('soft',np.exp(-(r/.38)**2)*edge); save('spark',(np.exp(-(r/.13)**2)+.9*np.exp(-np.abs(x)/.34-np.abs(y)/.035)+.9*np.exp(-np.abs(y)/.34-np.abs(x)/.035)+.25*np.exp(-(r/.3)**2))*edge); save('ring',(line(r-.8,.045)+.35*line(r-.8,.13))*st(1,.95,r)); save('streak',np.exp(-(y/.10)**2)*st(-1,.75,x)*st(1,.86,x))
s=sum(np.exp(-(((x-cx)**2+(y-cy)**2)/w**2)) for cx,cy,w in zip(rng.uniform(-.42,.42,14),rng.uniform(-.42,.42,14),rng.uniform(.18,.34,14))); save('smoke',np.clip(s/s.max()*1.2,0,1)*st(1,.55,r)*.8)
def poly(k,R,rot=0,skip=1): # straight lines between points on a circle
    d=np.full((n,n),9.); q=[(R*np.cos(rot+2*np.pi*i/k),R*np.sin(rot+2*np.pi*i/k)) for i in range(k)]
    for i in range(k):
        (x0,y0),(x1,y1)=q[i],q[(i+skip)%k]; t=np.clip(((x-x0)*(x1-x0)+(y-y0)*(y1-y0))/((x1-x0)**2+(y1-y0)**2),0,1); d=np.minimum(d,np.hypot(x-x0-t*(x1-x0),y-y0-t*(y1-y0)))
    return d
def circle(core,ticks): return (line(r-.93,.014)+line(r-.80,.012)+line(r-.865,.022)*(np.cos(a*ticks)>.35)*.9+core)*st(1,.985,r)+.10*st(.95,.5,r)
paw=lambda cx,cy,s: np.maximum.reduce([st(1.08,.92,np.hypot((x-cx)/(.36*s),(y-cy+.14*s)/(.29*s)))]+[st(1.1,.9,np.hypot((x-cx-px*s)/(.12*s),(y-cy-py*s)/(.17*s))) for px,py in((-.42,.14),(-.16,.36),(.16,.36),(.42,.14))])
heart=lambda s: st(.03,-.03,((x/s)**2+(y/s-.1)**2-.42)**3-(x/s)**2*(y/s-.1)**3*1.3)
save('circle0',circle(paw(0,-.02,1.05)*.75,24)); save('circle1',circle(line(poly(9,.72,np.pi/2,4),.013)+line(r-.27,.013)+np.exp(-(r/.16)**2),36)); save('circle2',circle(heart(.82)*.7+line(np.abs(np.abs(np.sin(a*4))*.16+.56-r),.014),32)); save('circle3',circle(sum(st(.03,-.02,np.abs(y-c)-.075)*(np.abs(x)<.60)*(np.hypot(x,y)<.72) for c in(-.36,-.12,.12,.36))*.5+line(poly(5,.74,np.pi/2,2),.012)*.8,50)); save('circle4',circle(line(poly(3,.74,np.pi/2),.016)+line(poly(3,.74,-np.pi/2),.016)+st(.045,.02,np.minimum(np.abs(x-.32*y-.06)+9*(y<-.02)+9*(y>.36),np.abs(x-.32*y+.06)+9*(y>.02)+9*(y<-.36))),20))
arm=np.maximum(0,np.cos(2*a-9*r**.7))**5*np.exp(-r*1.5)*1.5; save('circle5',circle(arm+np.exp(-(r/.13)**2),48)); save('swirl',np.clip(np.maximum(0,np.cos(2*a-8.5*r**.65))**3*np.exp(-(r/.62)**2)*1.25+np.exp(-(r/.15)**2)+.25*np.exp(-(r/.4)**2),0,1)*edge)
