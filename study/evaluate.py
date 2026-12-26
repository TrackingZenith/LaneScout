from fit import *

def compare(title,v,p,y,mask=None):
    a,b,c,g=metrics(v,y);u,z,s,h=metrics(p,y)
    if mask is None:mask=(g>=25)&(h>=25)
    print(title,mask.sum(),round(100*mask.mean(),4),'%')
    for alg,hit,wrong,gold in [('v4',a,b,c),('v5',u,z,s)]:
        print('%s: %.4f %% correct  %.4f %% worst   %.2f souls   %.4f %% ahead'%(alg,hit[mask].mean()*100,wrong[mask].mean()*100,gold[mask].mean(),100*(gold[mask]>0).mean()))
    diff=(u-a)*mask
    delta=diff.sum()/mask.sum()
    cluster=(diff-delta*mask).reshape(-1,2).sum(axis=1)
    e=np.linalg.norm(cluster)*1.96/mask.sum()
    print('delta, clustered CI',np.round(100*np.array([delta,delta-e,delta+e]),4))
def report():
    from train import player_matrix,lgb
    w=np.load(here/'weights.npy')
    m=lgb.Booster(model_file=str(here/'reference.txt'))
    x,y,v=load(22)
    data=player_matrix([22],False)
    raw=m.predict(data,num_threads=4)
    form=(data@w[:54]+1.5*raw-200).reshape(-1,3,2)
    prior=x[:,:,54:59]@w[54:59]
    side=x[:,:,56:59]@w[56:59]
    p=prior+form.sum(axis=2)
    print('holdout',len(y)//2,'mean form',form.mean(),'history coverage',(data[:,0]>0).mean())
    print('recent game count',np.round(np.percentile(np.expm1(data[:,52]),[10,25,50,75,90,99])))
    print('recent games > 500 per 6 (upper bound)',(np.expm1(data[:,52]).reshape(-1,6).sum(axis=1)>500).sum())
    out('v4 all calls',v,y)
    out('v5 all calls',p,y)
    compare('Both call',v,p,y)
    compare('Forced',v,p,y,np.ones(len(p),bool))
    compare('Side unknown',v,p-side,y)
    compare('Hero only',x[:,:,54]+x[:,:,55],prior,y)
    compare('Some missing',v,p,y,(metrics(v,y)[3]>=25)&(metrics(p,y)[3]>=25)&(data[:,0].reshape(-1,6)==0).any(axis=1))
    for gap in [100,250,500]:
        out('v5 gap >= '+str(gap),p,y,metrics(p,y)[3]>=gap)
    a=metrics(v,y); b=metrics(p,y)
    compare('On changed calls',v,p,y,(v.argmin(axis=1)!=p.argmin(axis=1))&(a[3]>=25)&(b[3]>=25))
    if (here/'audit.bin').exists():
        result=np.fromfile(here/'audit.bin','<f8').reshape(len(y),3,2)
        for i,target in enumerate([v,p]):
            diff=np.abs(result[:,:,i]-target)
            print('Max deviation in souls',diff.max(),'pick changes',np.sum(result[:,:,i].argmin(axis=1)!=target.argmin(axis=1)))
            assert diff.max()<.01
        compare('Compiled pickers',result[:,:,0],result[:,:,1],y)
def audit():
    y=[]
    for f in sorted(here.glob("22-*.bin")):
        d=np.memmap(f,"<u4","r").reshape(-1,195)[:,3:].reshape(-1,2,3,2,16)
        s=d[...,7].sum(axis=3,dtype=np.float32)
        y.append((s-s[:,::-1]).reshape(-1,3))
    y=np.concatenate(y)
    v,p=np.fromfile(here/'audit.bin','<f8').reshape(len(y),3,2).transpose(2,0,1)
    out('v4 all calls',v,y)
    out('v5 all calls',p,y)
    compare('Both call',v,p,y)
    compare('Forced',v,p,y,np.ones(len(y),bool))
    for gap in [100,250,500]:
        out('v5 gap >= '+str(gap),p,y,metrics(p,y)[3]>=gap)
if __name__=='__main__':
    if '--audit-only' in sys.argv:audit()
    else:report()
