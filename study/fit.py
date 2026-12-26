from pathlib import Path
import os,sys
os.environ['OPENBLAS_NUM_THREADS']='2'
import numpy as np
here=Path(__file__).resolve().parent
model=here.parent/'model.tsv'
hero=np.zeros((512,3),np.float32)
duo=np.zeros((512,512),np.float32)
for line in model.read_text().splitlines():
 t=line.split()
 if t[0]=='H':hero[int(t[1])]=t[3:6]
 if t[0]=='P':duo[int(t[1]),int(t[2])]=duo[int(t[2]),int(t[1])]=float(t[3])
names='history gap mate wins kills deaths dmg taken creeps denies ek ed hit miss souls avg_souls avg_dmg avg_creeps avg_denies hero partner versus duration abs_gap abs_mate'.split()
names+=['specific_'+n for n in names]+['played','familiar','log_n','log_m','hero_prior','pair_prior','yellow','blue','green','together','repeats']
def load(day):
 xx=[];yy=[];vv=[]
 for f in sorted(here.glob(str(day)+'-*.bin')):
  g=np.memmap(f,'<u4','r').reshape(-1,195)
  p=g[:,3:].reshape(-1,2,3,2,16)
  h=p[...,1]
  s=p[...,7].sum(axis=3,dtype=np.float32)
  y=s-s[:,::-1]
  hp=hero[h,np.arange(3)[:,None]].sum(axis=3)
  pairs=duo[h[...,0],h[...,1]]
  d=np.memmap(str(f)+'.stats','<f4','r').reshape(len(g),2,3,2,56)
  x=np.empty((*s.shape,len(names)),np.float32)
  np.add(d[...,0,:54],d[...,1,:54],out=x[...,:54])
  x[...,54]=hp
  x[...,55]=pairs
  x[...,56:59]=np.array([1,-1])[:,None,None]*np.eye(3)
  x[...,59]=d[...,0,55]>0
  x[...,60]=np.log1p(d[...,0,55])
  old=hp+pairs+d[...,0,54]+d[...,1,54]
  xx.append(x.reshape(-1,3,len(names))); yy.append(y.reshape(-1,3)); vv.append(old.reshape(-1,3))
 return tuple(np.concatenate(a) for a in (xx,yy,vv))
def center(x):return x-x.mean(axis=1,keepdims=True)
def fit(x,y,weight=500):
 # Within-team contrasts. Penalize standardized coefficients, excluding empty features.
 y=center(np.clip(y,-4500,4500))
 gram=np.zeros((x.shape[2],x.shape[2]))
 rhs=np.zeros(x.shape[2])
 for i in range(0,len(x),15000):
  a=center(x[i:i+15000]).reshape(-1,x.shape[2]).astype(np.float64)
  gram+=a.T@a
  rhs+=a.T@y[i:i+15000].reshape(-1)
 def solve(idx):
  w=np.zeros(x.shape[2])
  m=gram[np.ix_(idx,idx)]
  w[idx]=np.linalg.solve(m+np.diag(np.maximum(1,m.diagonal())*weight/len(x)),rhs[idx])
  return w
 return solve
def metrics(p,y):
 pick=p.argmin(axis=1)
 chosen=y[np.arange(len(y)),pick]
 best=y.min(axis=1); worst=y.max(axis=1)
 right=(chosen==best)/(y==best[:,None]).sum(axis=1)
 wrong=(chosen==worst)/(y==worst[:,None]).sum(axis=1)
 gap=np.sort(p,axis=1)
 return right,wrong,chosen,gap[:,1]-gap[:,0]
def out(title,p,y,selection=None):
 right,wrong,chosen,gap=metrics(p,y)
 ok=(gap>=25) if selection is None else selection
 print('%-17s %8d  best %6.3f  worst %6.3f  avg %7.2f   forced %6.3f  r %.5f'%(title,ok.sum(),right[ok].mean()*100,wrong[ok].mean()*100,chosen[ok].mean(),right.mean()*100,np.corrcoef(center(p).ravel(),center(y).ravel())[0,1]))
