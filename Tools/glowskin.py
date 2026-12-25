# blender -b --python glowskin.py -- <assets folder> <pet...>   A galaxy skin for pets fused with the dragon. Faces stay clear.
import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np, petexport as px
from sculpt import step
A,*pets=sys.argv[sys.argv.index('--')+1:]
for k in pets:
    B,m=px.load(f'{A}/{k}.pet'); names=[b[0] for b in B]; V=np.array(m['v']); N=np.array(m['n']); own=np.array([max(w,key=lambda a:a[1])[0] for w in m['w']]); O=np.array([np.linalg.inv(np.array(x))[:3,3] for x in m['bind']]); L,R,H=O[names.index('eye.L')],O[names.index('eye.R')],O[names.index('head')]; gap=np.linalg.norm(R-L); s=1/ (2.5 if k=='kitsune' else 1)
    eye=np.isin(own,(names.index('eye.L'),names.index('eye.R'))); near=np.minimum(np.linalg.norm((V-L)/[1,1.2,1.6],axis=1),np.linalg.norm((V-R)/[1,1.2,1.6],axis=1))/gap; mid=(L+R)/2+np.array([0,-.55*gap,.25*gap]); mouth=np.linalg.norm((V-mid)/[1.25,.95,1.2],axis=1)/gap; onhead=own==names.index('head')
    p=np.where(onhead,step(.42,.80,near)*step(.55,1.05,mouth),1.)*.92; p[eye]=0; T=np.array(m['t']).reshape(-1,3); T=T[(p[T]>.02).any(1)]; used=np.unique(T); r={o:i for i,o in enumerate(used)}; q=V*s; uv=np.stack([q[:,2]*2.1+q[:,0]*1.5,q[:,1]*2.1-np.abs(q[:,0])*.9],1)
    px.write(f'{A}/{k}-glow.pet',B,[],dict(v=(V+N*.0018/s)[used].tolist(),n=[(float(p[i]),0.,0.) for i in used],uv=uv[used].tolist(),w=[m['w'][i] for i in used],t=[r[i] for i in T.ravel()],bind=m['bind']))
