# uv run --with numpy --with pillow python glows22.py <assets folder>    Pictures for 2.2: slash, crack, burst, drop, beam, egg shell, and the floating words.
import sys,os,gzip,struct,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
out=sys.argv[1]; n=128; y,x=np.mgrid[0:n,0:n]; x=(x+.5)/n*2-1; y=(y+.5)/n*2-1; r=np.hypot(x,y); a=np.arctan2(y,x); rng=np.random.default_rng(5)
st=lambda p,q,v:(lambda t:t*t*(3-2*t))(np.clip((v-p)/(q-p),0,1)); edge=st(1,.92,r)
def pack(name,im): im=np.asarray(im,'u1'); open(os.path.join(out,name+'.tex'),'wb').write(gzip.compress(struct.pack('<i',-im.shape[0] if im.shape[2]==4 else im.shape[0])+im.tobytes(),9,mtime=0)); print(name,im.shape)
def save(name,al,rgb=None):
    im=np.ones((n,n,4)); im[...,3]=np.clip(al,0,1); im[0]=im[-1]=im[:,0]=im[:,-1]=(1,1,1,0)
    if rgb is not None: im[...,:3]=rgb
    pack(name+'-glow',(im*255).round())
# a claw swipe: three thin crescents
def crescent(o,w): d=np.hypot(x+.55+o*.10,y)-(.95+o*.16); return np.exp(-(d/(w*st(1,.15,np.abs(y))+.004))**2)*st(.95,.55,np.abs(y))
save('slash',(crescent(0,.05)+.85*crescent(1,.04)+.7*crescent(-1,.035)+.25*np.exp(-((np.hypot(x+.55,y)-.98)/.16)**2)*st(.95,.4,np.abs(y)))*edge)
# cracks in the ground
im=Image.new('L',(n*4,n*4)); d=ImageDraw.Draw(im)
def crackline(d,p,ang,step,width,depth,s,rng,gone=0):
    while width>1 and gone<s*.46:
        q=(p[0]+step*np.cos(ang),p[1]+step*np.sin(ang)); d.line([p,q],fill=255,width=int(width)); p=q; gone+=step; width*=.86; ang+=rng.normal(0,.34)
        if depth and rng.random()<.42: crackline(d,p,ang+rng.choice([-1,1])*rng.uniform(.5,1.1),step*.8,width*.75,depth-1,s,rng,gone)
for i in range(9): crackline(d,(n*2,n*2),i*2*np.pi/9+rng.normal(0,.16),24,17,2,n*4,rng)
cr=np.asarray(im.resize((n,n),Image.LANCZOS))/255.; save('crack',np.maximum(cr,.34*np.exp(-(r/.42)**2))*edge)
rays=np.maximum(0,np.cos(a*9+.6*np.sin(a*4)))**5; save('burst',(rays*st(.98,.12,r)*.95+np.exp(-(r/.26)**2)*1.2)*edge)
save('drop',np.clip(1.15*st(.46,.40,np.hypot(x/.62,np.where(y<.05,y,y*.62-.0)))-.35*st(.30,.05,np.hypot(x-.06,y-.02)),0,1)*edge)
save('beam',(np.exp(-(y/.17)**2)+.45*np.exp(-(y/.36)**2))*st(.95,.45,np.abs(y))*st(1.0,.80,np.abs(x)))
save('halo',(st(1,.0,r)**2.2)*.9*edge)
# egg shell: cream with soft spots that glow, square of 256
m=256; Y,X=np.mgrid[0:m,0:m]; U=X/m; V=Y/m; c=np.ones((m,m,3))*np.array((.97,.93,.86)); c=c*(1-.10*(1-V)[...,None])
cols=[(1,.62,.25),(.45,.55,1),(1,.45,.68),(.42,.86,.68),(.74,.48,1)]
for i in range(46):
    u,v,q=rng.random(),rng.uniform(.10,.90),rng.uniform(.018,.055); du=np.abs(U-u); du=np.minimum(du,1-du)*2.2*np.sin(np.pi*np.clip(V,.08,.92)); dd=np.hypot(du,(V-v)*1.35); k=st(q,q*.72,dd)[...,None]; c=c*(1-k)+np.array(cols[i%5])*k
c=np.clip(c+rng.normal(0,.008,c.shape),0,1); pack('egg-kit',(c*255).round())
im=Image.new('L',(m*3,m*3)); d=ImageDraw.Draw(im); im2=[]
for stage in range(3):
    for i in range(3+stage*2):
        p=(rng.uniform(.05,.95)*m*3,rng.uniform(.42,.66)*m*3); [crackline(d,p,g,20,9,1,m*2,rng) for g in (rng.uniform(0,6.28),rng.uniform(0,6.28),rng.uniform(0,6.28))]
    al=np.asarray(im.resize((m,m),Image.LANCZOS))/255.; e=np.ones((m,m,4)); e[...,3]=np.clip(al*1.3,0,1); pack(f'shell{stage}-glow',(e*255).round())
# words
words=["Waiting for an answer...","They said no","They need this mod (2.2)","Their pet is not out","Nobody is close enough","Point at a player","Point at the finish line","3","2","1","GO!","YOU WIN!","SO CLOSE!","LEVEL UP!","K.O.!","GIANT BOSS!","BOSS DEFEATED!","THE BOSS WON","NEW EGG!","IT HATCHED!","GOLD","SHADOW","CRYSTAL","SUNSET","NEW COLOR!","Too far away","Fight the giant boss?","Pet battle?","Pet race?","MAX LEVEL!","It is busy","Not enough room here"]
W,H=512,64; atlas=Image.new('RGBA',(1024,1024),(20,16,34,0)); k=3
font=next(f for f in ("C:/Windows/Fonts/ARLRDBD.TTF","C:/Windows/Fonts/seguibl.ttf","C:/Windows/Fonts/arialbd.ttf") if os.path.exists(f)); print(font)
for i,w in enumerate(words):
    t=Image.new('RGBA',(W*k,H*k),(20,16,34,0)); d=ImageDraw.Draw(t); size=48*k
    while True:
        f=ImageFont.truetype(font,size); b=d.textbbox((0,0),w,font=f,stroke_width=5*k)
        if b[2]-b[0]<(W-14)*k and b[3]-b[1]<(H-4)*k: break
        size-=2
    d.text(((W*k-b[2]-b[0])/2,(H*k-b[3]-b[1])/2),w,font=f,fill=(255,255,255,255),stroke_width=5*k,stroke_fill=(20,16,34,255)); atlas.paste(t.resize((W,H),Image.LANCZOS),((i%2)*W,(i//2)*H))
atlas.save(os.path.join(sys.argv[2],'words.png')) if len(sys.argv)>2 else None
pack('words-glow',np.asarray(atlas.transpose(Image.FLIP_TOP_BOTTOM)))
