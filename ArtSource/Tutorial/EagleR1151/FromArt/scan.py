import sys; sys.path[:0]=['/tmp/w3']
import numpy as np, kin as KN, check2 as CH, itertools, time
from multiprocessing import Pool
W=KN.load(); NM=['glide']+[f'beat{x:.3f}' for x in np.arange(0,1,.125)]+['fold0.3','fold0.6','fold1']
def cross(name,N):
    """How much neighbouring feathers cut through each other: over each pair's common area seen from above, the share where the outer one is on top (cm2)."""
    v,f,u,n,part,page,tex=W; fr=KN.frames(KN.named(name),N=N); o=KN.bend(None,fr,v,n,f,part,page)[0]; pf=part[f[:,0]]; c=o[part==9].mean(0); a=np.linalg.svd(o[part==9]-c,full_matrices=False)[2]; z=a[2]
    if z[2]<0 or (abs(z[2])<.3 and z[0]<0): z=-z
    r=CH.view(o,f,z,a[0],c); Z=[r(f[pf==i])[1] for i in range(9)]; s=0
    for i in range(8): m=(Z[i]>0)&(Z[i+1]>0); s+=(m&(Z[i]>Z[i+1])).sum()
    return s*CH.RES**2*1e4
def go(kw):
    N=dict(KN.NUM); N.update(kw); p=np.array([CH.one(q,W,N) for q in NM],float); x=[cross(q,N) for q in NM[:9]]; return kw,p[:9,0].sum()+p[:9,3].sum(),p[:,[0,3]].max(0),p[9:,0].sum(),sum(x),max(x)
if __name__=='__main__':
    CH.one('rest',W); K=[dict(shingle=a,even=b) for a in (0.,.35,.6,.8,1.) for b in (.25,.33)]+[dict(shingle=.6,late=0.),dict(shingle=.6,late=.3)]
    with Pool(4) as p:
        for r in p.imap(go,K): print(r[0],'beat pokes %.0f'%r[1],'worst',r[2],'fold top %.0f'%r[3],'| crossing beat %.0f worst %.0f'%r[4:])
