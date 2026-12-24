"""The body's pieces in the game's rest: the head as it was, the torso turned level under it, the legs straight down, the tail behind.
In: /tmp/b/set.npz (bodyset.py). Out: /tmp/b/high.npz, fine meshes (points, triangles, a colour place at every corner):
 torso (with the legs and the tail, its neck cut along the collar's line and closed inward), head (its skirt closed inward),
 and the simple ones made here: ball, collar, medal. The game's model: x left, y back, z up, the origin the body's middle."""
import sys, time; sys.path[:0]=['/tmp/w3']
import numpy as np, unbend as U, bodyset as BS
from bodyset import st, azim, cz
from scipy.sparse import coo_matrix, diags, identity
from scipy.sparse.linalg import splu
BALL=.415; TUBE=.0255
T0=time.time()
def say(*a): print(round(time.time()-T0,1),*a,flush=True)
def adj(F,n):
    E=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); E=np.unique(np.sort(E,1),axis=0); return coo_matrix((np.ones(2*len(E)),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(n,n)).tocsr()
def thin(P,A,free):
    """The free points as a sheet with the least bending, held by the others."""
    n=len(P); d=np.asarray(A.sum(1)).ravel(); L=identity(n,format='csr')-diags(1/np.maximum(d,1))@A; B=(L.T@L).tocsr(); i=np.nonzero(free)[0]; o=np.nonzero(~free)[0]; Bi=B[i]; Q=P.copy(); Q[i]=splu(Bi[:,i].tocsc()).solve(-(Bi[:,o]@P[o])); return Q
def loops(F):
    """The open edges of a mesh as closed strings of points, each in the direction its triangles go."""
    e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); k=e[:,0].astype(np.int64)*(1<<32)+e[:,1]; r=e[:,1].astype(np.int64)*(1<<32)+e[:,0]; b=e[~np.isin(k,r)]; nx={}
    for a,c in b: nx.setdefault(a,[]).append(c)
    out=[]
    while nx:
        a=next(iter(nx)); s=[a]
        while True:
            c=nx[s[-1]].pop()
            if not nx[s[-1]]: del nx[s[-1]]
            if c==a or c not in nx: break
            s.append(c)
        out.append(np.array(s))
    return sorted(out,key=len,reverse=True)
def slice_(P,F,C,phi,extra=()):
    """The triangles where phi <= 0, those on the line cut along it. C: (m,3,k) at the corners. extra: arrays at the points, carried along."""
    s=phi>0; c=s[F].sum(1); keep=c==0; cut=(c>0)&(c<3); fc,cc=F[cut],C[cut]; k=np.where(s[fc].sum(1)==1,s[fc].argmax(1),(~s[fc]).argmax(1)); r=np.arange(len(fc))[:,None]; q=(k[:,None]+np.arange(3))%3; fc,cc=fc[r,q],cc[r,q]; one=s[fc[:,0]]      # one: the lone corner goes, else it stays
    a,b,d=fc.T; E=np.concatenate([np.stack([a,b],1),np.stack([a,d],1)]); K=np.sort(E,1); key=K[:,0].astype(np.int64)*(1<<32)+K[:,1]; u,i,inv=np.unique(key,return_index=True,return_inverse=True); x,y=K[i].T; t=phi[x]/(phi[x]-phi[y]); New=P[x]+(P[y]-P[x])*t[:,None]; ex=[np.concatenate([e,e[x]+(e[y]-e[x])*(t if e.ndim==1 else t[:,None])]) for e in extra]; n=len(P); m=len(fc); ab,ad=n+inv[:m],n+inv[m:]
    ta=(phi[a]/(phi[a]-phi[b]))[:,None]; td=(phi[a]/(phi[a]-phi[d]))[:,None]; cab,cad=cc[:,0]+(cc[:,1]-cc[:,0])*ta,cc[:,0]+(cc[:,2]-cc[:,0])*td
    o,l=one,~one; Fn=[F[keep],np.stack([a,ab,ad],1)[l],np.stack([ab,b,d],1)[o],np.stack([ab,d,ad],1)[o]]; Cn=[C[keep],np.stack([cc[:,0],cab,cad],1)[l],np.stack([cab,cc[:,1],cc[:,2]],1)[o],np.stack([cab,cc[:,2],cad],1)[o]]
    return np.concatenate([P,New]),np.concatenate(Fn),np.concatenate(Cn),ex
def tidy(P,F,ex=()):
    u,inv=np.unique(F.ravel(),return_inverse=True); return P[u],inv.reshape(-1,3),[e[u] for e in ex],u
def rows(P,first,rings):
    """New rows of points behind an open edge: rings: arrays like P[first]. Returns points and triangles (the edge's own points first)."""
    n=len(first); base=len(P); Q=[P]; ids=[first]
    for k,r in enumerate(rings): Q.append(r); ids.append(base+k*n+np.arange(n))
    T=[]
    for a,b in zip(ids[:-1],ids[1:]): j=np.roll(np.arange(n),-1); T+=[np.stack([a[j],a,b],1),np.stack([a[j],b,b[j]],1)]
    return np.concatenate(Q),np.concatenate(T)
def smooth_loop(p,times):
    for _ in range(times): p=p*.5+(np.roll(p,1,0)+np.roll(p,-1,0))*.25
    return p
def build():
    d=np.load('/tmp/b/set.npz'); P,F,lab=d['P0'],d['F'],d['lab']; uv=d['uv'][d['f']]; n=len(P); A=adj(F,n); collar=lab==2
    # the skin under the collar and the medal, a little wider than they were
    g=collar.astype(np.float32); free=collar.copy()
    for k in range(9): free|=(A@free.astype(np.float32)>0)&((lab==0)|collar)
    x,y,z=P.T; free&=~((lab==0)&(z>cz(azim(P))+.05)&(np.linalg.norm(P-U.PIVOT,axis=1)<.55)&(A@(lab==1).astype(np.float32)>0)); P=thin(P,A,free); say('skin under the collar',free.sum())
    # an over-colour where the gold was: the brown a hand's breadth lower
    from scipy.spatial import cKDTree
    gold=collar.copy()
    for k in range(4): gold|=A@gold.astype(np.float32)>0
    gold&=lab!=1
    # head and torso
    H=(lab==1)[F].sum(1)>=2; out={}
    Ph,Fh,(gh,),uh=tidy(P,F[H],(gold.astype(np.float32),)); Ch=uv[H]; Pt,Ft,(gt,),ut=tidy(P,F[~H],(gold.astype(np.float32),)); Ct=uv[~H]
    say('head',len(Fh),'torso',len(Ft),'edges',[len(l) for l in loops(Fh)][:5],[len(l) for l in loops(Ft)][:5])
    return dict(Ph=Ph,Fh=Fh,Ch=Ch,Pt=Pt,Ft=Ft,Ct=Ct,gt=gt,labt=lab[ut],labh=lab[uh])
if __name__=='__main__':
    o=build(); np.savez('/tmp/b/apart.npz',**o); say('done')
