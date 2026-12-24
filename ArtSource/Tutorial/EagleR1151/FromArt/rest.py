"""The pieces put into the rest pose and closed; the ball of the neck, the collar and the medal made. /tmp/b/apart.npz -> /tmp/b/high.npz"""
import sys, time; sys.path[:0]=['/tmp/w3']
import numpy as np, body1 as B, unbend as U
from body1 import BALL, TUBE, slice_, tidy, loops, rows, smooth_loop, adj, say
from bodyset import st, azim, cz
unit=lambda x:x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),1e-12)
def one_piece(P,F,C,ex):
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components as CC
    n=len(P); E=np.concatenate([F[:,[0,1]],F[:,[1,2]]]); _,l=CC(coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),(n,n)),False); k=np.bincount(l).argmax(); m=l[F[:,0]]==k; P2,F2,ex2,u=tidy(P,F[m],ex); return P2,F2,C[m],ex2
def shut_small(P,F,C,most=200):
    """Small holes closed with a fan."""
    for l in loops(F):
        if len(l)>most: continue
        c=len(P); P=np.concatenate([P,P[l].mean(0,keepdims=True)]); j=np.roll(l,-1); T=np.stack([j,l,np.full(len(l),c)],1); near=C[0]*0+np.nan; k={a:C[t,i] for t,i,a in []}; F=np.concatenate([F,T]); C=np.concatenate([C,np.full((len(T),3,2),-1.)])
    return P,F,C
def torso(o):
    P,F,C,gt,lab=o['Pt'],o['Ft'],o['Ct'],o['gt'],o['labt'].astype(np.int64); n=len(P)
    P,F,C,(gt,lab)=one_piece(P,F,C,(gt,lab.astype(float)))
    neck=(P[:,2]>.0)&(np.linalg.norm(P-U.PIVOT,axis=1)<.75); phi=np.where(neck,P[:,2]-cz(azim(P)),-1.); P,F,C,(gt,lab)=slice_(P,F,C,phi,(gt,lab)); P,F,(gt,lab),_=tidy(P,F,(gt,lab)); lab=np.round(lab).astype(int)
    P,F,C=shut_small(P,F,C); gt=np.r_[gt,np.zeros(len(P)-len(gt))]; lab=np.r_[lab,np.zeros(len(P)-len(lab),int)]
    L=loops(F); say('torso: open edges',[len(l) for l in L][:4]); r=L[0]; p=smooth_loop(P[r],12); P=P.copy(); P[r]=p
    # inward, under the collar and on into the ball
    d=unit(U.PIVOT-p); R=np.linalg.norm(U.PIVOT-p,axis=1,keepdims=True); rings=[p+d*.012+[0,0,.006],p+d*.035+[0,0,.008],U.PIVOT-d*np.minimum(.36,R-.05)]; m=len(P); P,T=rows(P,r,rings); F=np.concatenate([F,T]); C=np.concatenate([C,np.full((len(T),3,2),-1.)]); add=len(P)-m; gt=np.r_[gt,np.ones(add)]; lab=np.r_[lab,np.full(add,5)]
    return P,F,C,gt,lab,p
def head(o):
    P,F,C=o['Ph'],o['Fh'],o['Ch']; P,F,C,_=one_piece(P,F,C,()); P,F,C=shut_small(P,F,C); L=loops(F); say('head: open edges',[len(l) for l in L][:4]); r=L[0]; p=smooth_loop(P[r],10); P=P.copy(); P[r]=p
    # the skirt's underside: a rounded lip, then in to the ball
    d=unit((U.PIVOT-p)*[1,1,0]); R=np.linalg.norm(U.PIVOT-p,axis=1,keepdims=True); up=np.array([0,0,1.]); q=smooth_loop(p,60); rings=[p+d*.008-up*.003,p*.6+q*.4+d*.024+up*.004,q+d*.05+up*.030]; e=q+d*.05+up*.05; rings.append(U.PIVOT+unit(e-U.PIVOT)*.36); m=len(P); P,T=rows(P,r,rings); F=np.concatenate([F,T]); C=np.concatenate([C,np.full((len(T),3,2),-1.)]); return P,F,C,m
def weights(P,F,lab):
    """How far each point of the torso goes with the legs and with the tail (they stay behind as the body is turned)."""
    a=np.abs(P[:,0]); g=st(-.26,-.60,P[:,2])*st(.05,.20,a)*(1-st(.26,.46,P[:,1])); g=np.where(lab==3,1.,g); t=np.where(lab==4,st(.36,.52,P[:,1]*.72-P[:,2]*.69-.02),U.tail(P)*(1-g)); A=adj(F,len(P)); d=np.maximum(np.asarray(A.sum(1)).ravel(),1); fix=lab==3
    for _ in range(40): g=np.where(fix,1.,(g+(A@g)/d)/2); t=(t+(A@t)/d)/2
    return g,t
def turn(P,g,t,theta=U.THETA):
    w=g[:,None]; q=U.rot(P,U.HIP,-theta*g); q=np.where(t[:,None]>0,U.rot(q,U.TAIL,U.TAIL_UP*t),q); return U.rot(q,U.PIVOT,np.full(len(P),theta))+U.MOVE
def tube(path,r,sides,squash=1.0):
    """A closed ring of round section along a closed string of points."""
    n=len(path); T=unit(np.roll(path,-1,0)-np.roll(path,1,0)); out=unit(path-U.PIVOT); out=unit(out-T*(out*T).sum(1,keepdims=True)); side=np.cross(T,out); a=np.arange(sides)/sides*2*np.pi; P=path[:,None]+r*(np.cos(a)[None,:,None]*out[:,None]+np.sin(a)[None,:,None]*side[:,None]*squash); i=np.arange(n)[:,None]; j=np.arange(sides)[None]; q=lambda x,y:((x%n)*sides+y%sides).ravel(); x,y=np.broadcast_arrays(i,j); F=np.concatenate([np.stack([q(x,y),q(x+1,y),q(x+1,y+1)],1),np.stack([q(x,y),q(x+1,y+1),q(x,y+1)],1)]); v=P.reshape(-1,3)
    vol=(v[F[:,0]]*np.cross(v[F[:,1]],v[F[:,2]])).sum(); return v,(F if vol>0 else F[:,::-1])
def ball(r=BALL,n=28,m=16):
    a=np.linspace(0,np.pi,m+1); b=np.arange(n)/n*2*np.pi; P=np.array([[np.sin(x)*np.cos(y),np.cos(x),np.sin(x)*np.sin(y)] for x in a for y in b])*r; q=lambda i,j:i*n+j%n; F=[]
    for i in range(m):
        for j in range(n): F+=[(q(i,j),q(i,j+1),q(i+1,j+1)),(q(i,j),q(i+1,j+1),q(i+1,j))]
    F=np.array(F); k=np.linalg.norm(np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]),axis=1)>1e-9; F=F[k]; vol=(P[F[:,0]]*np.cross(P[F[:,1]],P[F[:,2]])).sum(); return P,(F if vol>0 else F[:,::-1])
def medal(front):
    """A round smooth disc on a small loop, hanging from the collar's front: at rest in frame A, its face to the front."""
    R,H=.112,.016; prof=[(0,H),(R*.80,H),(R*.93,H*.86),(R*.985,H*.45),(R,0),(R*.985,-H*.45),(R*.93,-H*.86),(R*.80,-H),(0,-H)]; n=36; a=np.arange(n)/n*2*np.pi; c=front+np.array([0,-.030,-.155]); P=[]; 
    for r,h in prof: P+= [c+np.array([r*np.cos(t),-h,r*np.sin(t)]) for t in a]
    P=np.array(P); F=[]
    for i in range(len(prof)-1):
        for j in range(n): k=(j+1)%n; F+=[(i*n+j,i*n+k,(i+1)*n+k),(i*n+j,(i+1)*n+k,(i+1)*n+j)]
    F=np.array(F); k=np.linalg.norm(np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]),axis=1)>1e-12; F=F[k]; vol=((P-c)[F[:,0]]*np.cross((P-c)[F[:,1]],(P-c)[F[:,2]])).sum(); F=F if vol>0 else F[:,::-1]
    # the loop: a ring standing across the collar, through which it runs
    s=np.arange(20)/20*2*np.pi; lc=front+np.array([0,-.004,-.022]); path=lc+np.stack([0*s,.036*np.cos(s),.046*np.sin(s)],1); T=unit(np.roll(path,-1,0)-np.roll(path,1,0)); out=unit(path-lc); side=np.cross(T,out); b=np.arange(8)/8*2*np.pi; Q=(path[:,None]+np.cos(b)[None,:,None]*out[:,None]*.0105+np.sin(b)[None,:,None]*side[:,None]*.020).reshape(-1,3); q=lambda x,y:(x%20)*8+y%8; G=np.array([t for x in range(20) for y in range(8) for t in ((q(x,y),q(x+1,y),q(x+1,y+1)),(q(x,y),q(x+1,y+1),q(x,y+1)))]); vol=((Q-lc)[G[:,0]]*np.cross((Q-lc)[G[:,1]],(Q-lc)[G[:,2]])).sum(); G=G if vol>0 else G[:,::-1]
    return np.concatenate([P,Q]),np.concatenate([F,G+len(P)])
def main():
    o=np.load('/tmp/b/apart.npz'); P,F,C,gt,lab,rim=torso(o); g,t=weights(P,F,lab); Pr=turn(P,g,t); out=dict(Pt=Pr,Ft=F,Ct=C,gt=gt,labt=lab,gw=g,tw=t,Pt0=P)
    Ph,Fh,Ch,own=head(o); out.update(Ph=Ph+U.MOVE,Fh=Fh,Ch=Ch,ownh=own)
    # the collar lies on the rim: evenly spaced points of it, a little outward
    c=smooth_loop(rim,200); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(np.concatenate([c,c[:1]]),axis=0),axis=1))]; u=np.linspace(0,s[-1],73)[:-1]; k=np.concatenate([c,c[:1]]); path=np.stack([np.interp(u,s,k[:,i]) for i in range(3)],1); path=smooth_loop(path,3); path+=unit(path-U.PIVOT)*TUBE*.45
    v,f=tube(path,TUBE,12); z=np.zeros(len(v)); out.update(Pc=turn(v,z,z),Fc=f); i=np.argmin(np.where(path[:,1]<U.PIVOT[1],np.abs(path[:,0]),9)); front=path[i]*[0,1,1]+[0,0,0]; print('collar in front',front.round(3)); v,f=medal(front); z=np.zeros(len(v)); out.update(Pm=turn(v,z,z),Fm=f,front=turn(front[None],np.zeros(1),np.zeros(1)))
    v,f=ball(); out.update(Pb=v+U.PIVOT+U.MOVE,Fb=f); np.savez('/tmp/b/high.npz',**out); say('done',{k:len(out[k]) for k in ('Ft','Fh','Fc','Fm','Fb')})
if __name__=='__main__': main()
