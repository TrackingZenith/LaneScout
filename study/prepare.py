import gzip,json,io
from pathlib import Path
import numpy as np
import pandas as pd
def convert(f):
 o=f.with_suffix('').with_suffix('.bin')
 if o.exists():return
 with gzip.open(f) as data: rows=json.load(data)
 head=np.array([[r["m"],r["t"],r["d"]] for r in rows],dtype=np.int64)
 raw='\n'.join(r["p"].replace(';',',') for r in rows)
 del rows
 x=pd.read_csv(io.StringIO(raw),header=None,dtype=np.int64).to_numpy().reshape(len(head),12,16)
 del raw
 ix=x[:,:,2]*10+x[:,:,3]
 keep=(np.sort(ix,axis=1)==[1,1,4,4,6,6,11,11,14,14,16,16]).all(axis=1)
 for c in [0,1]:
  keep &= (x[:,:,c]>0).all(axis=1)&(np.diff(np.sort(x[:,:,c],axis=1),axis=1)>0).all(axis=1)
 keep&=(x[:,:,7]>0).all(axis=1)&(x[:,:,7]<30000).all(axis=1)
 x=np.take_along_axis(x,np.argsort(ix,axis=1)[:,:,None],axis=1)
 a=np.concatenate([head,x.reshape(len(head),-1)],axis=1)[keep]
 print(o.name,len(head),len(a),np.round(np.mean(x,axis=(0,1))[7:],1),flush=True)
 assert a.min()>=0 and a.max()<=4294967295
 a[np.argsort(a[:,1],kind='stable')].astype('<u4').tofile(o)
if __name__=='__main__':
 for f in sorted(Path(__file__).parent.glob('*.json.gz')):convert(f)
