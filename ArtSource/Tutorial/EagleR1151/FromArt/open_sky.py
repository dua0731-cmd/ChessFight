"""Where the skin lies open in the poses it is seen in (standing, flying) though it is shut in a fold at rest: how much more sky it sees there. For the
light torso's points, drawn onto the sheet. bird2.npz -> sheet/more.npz"""
import sys,time; sys.path[:0]=['/tmp/w3']
import numpy as np, pose2 as P, scene2 as SC, bake as K, sheet2 as S, pose as Q
from multiprocessing import Pool
def skin(b,body,at): return P.skin(P.solve(b,body,at))
def points(o,sel,names,far=.30,rays=96):
    v,f,_,n=o; B=P.bird(); t=B['tag']; tags=list(B['tags']); use=np.isin(t,[i for i,x in enumerate(tags) if x in names]); nn=np.zeros_like(v); np.add.at(nn,f[sel].ravel(),n[sel].reshape(-1,3)); nn=K.unit(nn); ids=np.unique(f[sel]); s=K.scene(v,f[use]); rng=np.random.default_rng(3); p,m=v[ids],nn[ids]; a=np.cross(m,np.where(np.abs(m[:,2:])<.9,[[0,0,1.]],[[1.,0,0]])); a=K.unit(a); b=np.cross(m,a); acc=np.zeros(len(p))
    for r in range(rays):
        u,w=(r+rng.random(len(p)))/rays,rng.random(len(p))*2*np.pi; z=np.sqrt(1-u*.97); q=np.sqrt(1-z*z); d=a*(q*np.cos(w))[:,None]+b*(q*np.sin(w))[:,None]+m*z[:,None]; h=K.cast(s,p+m*.006,d,far); acc+=np.where(h['primID']>=0,np.clip(1-h['tfar']/far,0,1)**.7,0)
    out=np.zeros(len(v)); out[ids]=1-acc/rays; return out
def main():
    B=P.bird(); tags=list(B['tags']); sel=np.isin(B['tag'],[tags.index(x) for x in ('Torso','LegL','LegR')]); names=['Torso','LegL','LegR','Collar','Medal']; b0=Q.Bird(); b0['tailSpread']=30/7.; rest=points(skin(b0,None,None),sel,names); st=points(skin(*SC.stand()),sel,names); fl=points(skin(*SC.fly()),sel,names)
    more=np.clip(np.maximum(st,(st+fl)/2)-rest,0,1); f=B['f'][sel]; print('points that lie open',(more>.08).sum(),'most',more.max().round(2))
    # evened out along the skin
    E=np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); n=len(more); d=np.maximum(np.bincount(E.ravel(),minlength=n),1)
    for _ in range(2): more=(more+(np.bincount(E[:,0],more[E[:,1]],n)+np.bincount(E[:,1],more[E[:,0]],n))/d)/2
    q=B['uv'][sel]*[S.W,-S.H]+[0,S.H]; q=q/2; T,W,D=K.texels(q,S.BODY//2,S.H//2); on=T>=0; m=np.zeros(T.shape,np.float32); w=np.clip(W[on],0,1); m[on]=(more[f[T[on]]]*w).sum(1)/np.maximum(w.sum(1),1e-6); np.savez('/tmp/b/sheet/more.npz',more=m,on=on)
if __name__=='__main__': main()
