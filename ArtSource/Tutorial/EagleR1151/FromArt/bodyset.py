"""The generated body's pieces told apart, its collar and medal taken off and the skin under them made good.
Frame A (unbend.py): 1.36 times the art, x the bird's left, y back, z up. Writes /tmp/b/set.npz."""
import sys, time; sys.path[:0]=['/tmp/w3']
import numpy as np, unbend as U
from scipy.sparse import coo_matrix, diags, identity
from scipy.sparse.linalg import splu
from scipy.sparse.csgraph import connected_components as CC
from scipy.spatial import cKDTree
def st(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
# the new collar's middle line: height over the azimuth about the neck's ball (0 the breast, 180 the nape)
CZ=np.array([(0,.172),(20,.196),(40,.232),(60,.274),(80,.312),(100,.324),(120,.306),(140,.268),(160,.244),(180,.236)])
def azim(p): return np.degrees(np.arctan2(p[...,0],-(p[...,1]-U.PIVOT[1])))
def cz(az): return np.interp(np.abs(az),CZ[:,0],CZ[:,1])
T0=time.time()
if __name__=='__main__':
    k=np.load('/tmp/new/body_k.npz'); z=np.load('/tmp/new/body_v.npz'); w=np.load('/tmp/new/weld.npz'); P,F,K,wi=w['P'].copy(),w['F'],w['K'],w['w']; n=len(P)
    E=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); E=np.unique(np.sort(E,1),axis=0); A=coo_matrix((np.ones(2*len(E)),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(n,n)).tocsr(); deg=np.asarray(A.sum(1)).ravel()
    # kinds without speckles: each point takes what most of its neighbourhood is
    S=np.stack([(K==i).astype(np.float32) for i in range(4)],1); S[:,3]*=.5
    for _ in range(6): S=(S+(A@S)/deg[:,None]*2)/3
    G=S.argmax(1)
    def piece(m,pick):
        e=E[m[E].all(1)]; _,l=CC(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(n,n)),False); b=np.bincount(l[m],minlength=l.max()+1); o=np.zeros(n,bool)
        for i in pick(b): o|=(l==i)&m
        return o
    x,y,zz=P.T
    gold=G==1; collar=piece(gold&(y>-.80)&(zz>-.2)&(zz<.42)&~((y<-.60)&(zz>.44)),lambda b:[i for i in np.argsort(-b)[:12] if b[i]>40])
    legs=gold&(zz<-.45)
    tail=piece((G==2)&(zz<.12)&(y>.2),lambda b:np.argsort(-b)[:1])
    head=((G==2)&~tail&(zz>-.1))|(zz>.44)|((y<-.60)&(zz>.30)&(G!=0))
    head=piece(head,lambda b:np.argsort(-b)[:1])
    lab=np.where(head,1,np.where(collar,2,np.where(legs,3,np.where(tail,4,0)))); print('points: torso head collar legs tail',np.bincount(lab),round(time.time()-T0,1))
    # the skin where the collar and the medal were: a smooth sheet over the gap (least bending), held by the brown round it
    grow=collar.copy()
    for _ in range(3): grow|=(A@grow.astype(np.float32)>0)
    grow&=(lab==0)|collar; L=identity(n,format='csr')-diags(1/deg)@A; B=(L.T@L).tocsr(); i=np.nonzero(grow)[0]; o=np.nonzero(~grow)[0]; near=o[np.asarray(B[i][:,o].sum(0)).ravel()!=0] if False else o
    BI=B[i]; lu=splu(BI[:,i].tocsc()); Q=P.copy(); Q[i]=lu.solve(-(BI[:,o]@P[o])); print('smoothed',len(i),'moved mm',np.percentile(np.linalg.norm(Q-P,axis=1)[i],(50,90,99,100)).round(3)*1000,round(time.time()-T0,1))
    np.savez('/tmp/b/set.npz',P=Q,P0=P,F=F,lab=lab,grow=grow,w=wi,uv=z['uv'],f=z['f'])
    for nm,m in (('collar',collar),('head',head),('legs',legs),('tail',tail)): print(nm,P[m].min(0).round(2),P[m].max(0).round(2))
