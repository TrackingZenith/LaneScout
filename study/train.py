"""Fit on December 20, validate on 21, then refit on both before opening day 22."""
from fit import *
import datetime as dt
import lightgbm as lgb

def training(days):
    # Drop games finishing after the training deadline. Prior-history sweeps are
    # separate and already check each target timestamp and match ID.
    cutoff=int(dt.datetime(2026,12,max(days)+1,tzinfo=dt.timezone.utc).timestamp())
    parts=[];masks=[]
    for day in days:
        x,y,_=load(day)
        for f in sorted(here.glob(str(day)+'-*.bin')):
            g=np.memmap(f,'<u4','r').reshape(-1,195)
            masks.append(g[:,1]+g[:,2]<cutoff)
        parts.append((x,y))
    keep=np.repeat(np.concatenate(masks),2)
    return tuple(np.concatenate(a)[keep] for a in zip(*parts))

def player_matrix(days,training=True):
    result=[]
    if training:cutoff=int(dt.datetime(2026,12,max(days)+1,tzinfo=dt.timezone.utc).timestamp())
    for day in days:
        for f in sorted(here.glob(str(day)+'-*.bin')):
            g=np.memmap(f,'<u4','r').reshape(-1,195)
            d=np.memmap(str(f)+'.stats','<f4','r').reshape(len(g),12,56)
            if training:d=d[g[:,1]+g[:,2]<cutoff]
            result.append(d[:,:,:54].reshape(-1,54))
    return np.concatenate(result)

def train(days):
    x,y=training(days)
    print('Training games',len(x)//2,flush=True)
    w=fit(x,y)(list(range(59)))[:59]
    errors=center(np.clip(y,-4500,4500)-x[:,:,:59]@w)
    del x,y
    # Give each player their pair's centered residual. Centering shrinks an
    # individual effect by 2/3. Validate the 1.5 multiplier on the next day.
    dataset=lgb.Dataset(player_matrix(days),label=np.repeat(errors.ravel(),2),free_raw_data=True)
    model=lgb.train(dict(learning_rate=.095,num_leaves=14,max_depth=5,min_data_in_leaf=2500,
        feature_fraction=.85,num_threads=5,verbosity=-1,objective='regression',seed=17,force_col_wise=True),
        dataset,num_boost_round=140)
    return w,model

def export(w,model):
    # Preorder binary trees. Each node holds feature, threshold and right index.
    # A leaf uses -1 and stores its scaled value in the threshold column.
    lines=['# Lane Scout 5. Coefficients and aggregate decision trees only.',
           'B\t'+'\t'.join(map(str,w))]
    for tree in model.dump_model()['tree_info']:
        nodes=[]
        def walk(node):
            if 'leaf_value' in node:
                nodes.append((-1,1.5*node['leaf_value'],0))
                return
            assert node['decision_type']=='<='
            j=len(nodes)
            nodes.append(None)
            walk(node['left_child'])
            nodes[j]=(node['split_feature'],node['threshold'],len(nodes))
            walk(node['right_child'])
        walk(tree['tree_structure'])
        lines.append('T\t'+'\t'.join(str(t) for n in nodes for t in n))
    (here/'form.tsv').write_text('\n'.join(lines)+'\n')
    model.save_model(str(here/'reference.txt'))
    np.save(here/'weights.npy',w)

if __name__=='__main__':
    if '--refit' in sys.argv:
        export(*train([20,21]))
    else:
        w,model=train([20])
        x,y,v=load(21)
        out('v4',v,y)
        p=x[:,:,:59]@w
        out('linear',p,y)
        z=model.predict(player_matrix([21],False),num_threads=4).reshape(-1,3,2).sum(axis=2)
        for scale in (1,1.5,1.75):out('nonlinear '+str(scale),p+scale*z,y)
        out('no side',p+1.5*z-x[:,:,56:59]@w[56:59],y)
