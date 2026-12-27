# What a pixel is too coarse for. Two things are taken out of the triangles and given to the shaders as numbers:
#   floors(...)  the joints between polished slabs: each slab's flat top is drawn on to the middle of the joint, its rounded rim and
#                sides go, and every corner knows how far it is from the joint on each of its four sides
#   thin(...)    long gilt and iron strips: how thick they are and which way they may be fattened
import numpy as np, time
def cross(P): n=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); a=np.linalg.norm(n,axis=1); return n/(a[:,None]+1e-20),a/2
def rows(a): return np.unique(a,axis=0,return_inverse=True)[1].ravel()
class Near:                                                                   # points in cells, looked up by place
    def __init__(s,X,cell): s.X,s.c=X,np.asarray(cell,'f8'); s.lo=X.min(0)-4*s.c; s.k=s.key(np.floor((X-s.lo)/s.c).astype(np.int64)); s.o=np.argsort(s.k,kind='stable'); s.s=s.k[s.o]
    def key(s,q): return (q[:,0]*2000003+q[:,1])*1000003+q[:,2]
    def pairs(s,Q,most=12):                                                   # (query, point) for all points in the cells round each query
        q=np.floor((Q-s.lo)/s.c).astype(np.int64); A,B=[],[]
        for dx in(-1,0,1):
            for dy in(-1,0,1):
                for dz in(-1,0,1):
                    k=s.key(q+np.array([dx,dy,dz])); i=np.searchsorted(s.s,k)
                    for m in range(most):
                        j=np.minimum(i+m,len(s.s)-1); ok=(i+m<len(s.s))&(s.s[j]==k)
                        if not ok.any(): break
                        A.append(np.nonzero(ok)[0]); B.append(s.o[j[ok]])
        return np.concatenate(A),np.concatenate(B)
def floors(P,name,LM,RIM,I,say=print):
    T=len(P); P=P.copy(); D=np.ones((T,3,4),'f4'); fl=np.isin(name,['M3_Floor','M3_Way']); n,a=cross(P); drop=fl&(n[:,1]<-.5); t=np.nonzero(fl&LM&~RIM&(n[:,1]>.985))[0]; pid=np.unique(I[t],return_inverse=True)[1].ravel()
    V=P[t].reshape(-1,3); W=rows(np.concatenate([np.repeat(pid,3)[:,None],np.round(V*4096).astype(np.int64)],1)).reshape(-1,3); nv=W.max()+1; X=np.zeros((nv,3)); X[W.ravel()]=V; vp=np.zeros(nv,int); vp[W.ravel()]=np.repeat(pid,3)
    e=np.concatenate([W[:,[0,1]],W[:,[1,2]],W[:,[2,0]]]); third=np.concatenate([W[:,2],W[:,0],W[:,1]]); k=e[:,0].astype(np.int64)*nv+e[:,1]; back=e[:,1].astype(np.int64)*nv+e[:,0]; b=~np.isin(k,back); e,third=e[b],third[b]
    d=X[e[:,1]]-X[e[:,0]]; ln=np.hypot(d[:,0],d[:,2]); ok0=ln>1e-5; e,third,d,ln=e[ok0],third[ok0],d[ok0],ln[ok0]; o=np.stack([d[:,2],-d[:,0]],1)/ln[:,None]; f=((X[third]-X[e[:,0]])[:,[0,2]]*o).sum(1)>0; o[f]*=-1; ep=vp[e[:,0]]; E=len(e)
    # which rim faces another slab's rim across a joint, and how wide the joint is
    m=np.maximum(np.ceil(ln/.025).astype(int),1)+1; s=np.repeat(np.arange(E),m); q=(np.arange(m.sum())-np.repeat(np.cumsum(m)-m,m))/np.repeat(m-1,m); S=X[e[s,0]]+d[s]*q[:,None]; near=Near(S,(.03,.03,.03)); gap=np.full((E,3),np.nan)
    for j,u in enumerate((.12,.5,.88)):
        Q=X[e[:,0]]+d*u+np.stack([o[:,0],np.zeros(E),o[:,1]],1)*.008; A,B=near.pairs(Q); f=s[B]; g=((S[B]-Q[A])[:,[0,2]]*o[A]).sum(1)+.008; side=np.abs((S[B]-Q[A])[:,0]*o[A,1]-(S[B]-Q[A])[:,2]*o[A,0]); ok=(ep[f]!=ep[A])&((o[f]*o[A]).sum(1)<-.9)&(g>.001)&(g<.03)&(side<.02)&(np.abs(S[B][:,1]-Q[A][:,1])<.012); A,g=A[ok],g[ok]; best=np.full(E,np.inf); np.minimum.at(best,A,g); gap[:,j]=np.where(np.isfinite(best),best,np.nan)
    joint=np.isfinite(gap).sum(1)>=2; wide=np.zeros(E); wide[joint]=np.nanmedian(gap[joint],axis=1)
    short=(ln<.05)&~joint                                                      # a short bit of rim does as its neighbours do
    for _ in range(3):
        vj=np.zeros(nv); vw=np.zeros(nv); np.add.at(vj,e[joint].ravel(),1); np.add.at(vw,e[joint].ravel(),np.repeat(wide[joint],2)); g=short&~joint&((vj[e[:,0]]>0)&(vj[e[:,1]]>0)); wide[g]=((vw[e[:,0]]/np.maximum(vj[e[:,0]],1)+vw[e[:,1]]/np.maximum(vj[e[:,1]],1))/2)[g]; joint=joint|g
    say('slabs',pid.max()+1,'rims',E,'of them joints',int(joint.sum()),'length',round(ln[joint].sum()),'of',round(ln.sum()),'m, wide',np.percentile(wide[joint]*1000,[5,50,95]).round(1),'mm')
    # each rim moves out by half the joint: a corner to where its two moved rims meet
    M=np.zeros((nv,2,2)); R=np.zeros((nv,2)); w=np.maximum(ln,.002)
    for c in(0,1): np.add.at(M,e[:,c],o[:,:,None]*o[:,None,:]*w[:,None,None]); np.add.at(R,e[:,c],o*(wide/2*w)[:,None])
    u,l=np.linalg.eigh(M)[::-1]; r=(u*R[:,:,None]).sum(1); inv=np.where(l>.02*l[:,1:]+1e-9,1/np.maximum(l,1e-12),0); mv=(u*(r*inv)[:,None,:]).sum(2); far=np.linalg.norm(mv,axis=1); mv*=np.minimum(1,.02/np.maximum(far,1e-9))[:,None]
    X2=X.copy(); X2[:,0]+=mv[:,0]; X2[:,2]+=mv[:,1]; P[t]=X2[W]
    # the slabs lay up to a millimetre higher or lower than each other: looking along the floor one saw under the higher one, a dark dash across the whole
    # row whenever a joint fell on the middle of a line of pixels. All of a floor lies level now (their lean is in the shader's normal).
    for t_ in(np.nonzero(name=='M3_Floor')[0],): y=P[t_,:,1]; r0=np.round(y); P[t_,:,1]=np.where(np.abs(y-r0)<.0026,r0-.0006,y)
    # the rounded rims beside a joint go
    ri=np.nonzero(fl&(RIM|(LM&(np.abs(n[:,1])<=.985)))&~drop)[0]; c=P[ri].mean(1); rp=np.searchsorted(np.unique(I[t]),I[ri]); up=np.unique(I[t]); same=(rp<len(up))&(up[np.minimum(rp,len(up)-1)]==I[ri]); near=Near(S*np.array([1,.2,1]),(.04,.04,.04)); A,B=near.pairs(c*np.array([1,.2,1]),40); f=s[B]; ok=same[A]&(ep[f]==rp[A]); A,B,f=A[ok],B[ok],f[ok]; di=np.hypot(S[B][:,0]-c[A][:,0],S[B][:,2]-c[A][:,2]); od=np.argsort(di,kind='stable')[::-1]; who=np.full(len(ri),-1); who[A[od]]=f[od]; gone=(who>=0)&joint[np.maximum(who,0)]; drop[ri[gone]]=True
    say('rounded rims',len(ri),'gone',int(gone.sum()),'undersides',int((fl&(n[:,1]<-.5)).sum()))
    # how far each corner is from the joints at its own triangle's edges (one number an edge)
    src=np.nonzero(b)[0][ok0]; tri,which=src%len(t),src//len(t); Q=P[t]; two=np.linalg.norm(np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]),axis=1); q=np.nonzero(joint)[0]; T_,w_=tri[q],which[q]; le=np.linalg.norm(Q[T_,(w_+1)%3]-Q[T_,w_],axis=1); D[t[T_],w_,w_]=0; D[t[T_],(w_+1)%3,w_]=0; D[t[T_],(w_+2)%3,w_]=np.minimum(two[T_]/np.maximum(le,1e-9),60)
    return P,D,drop
def thin(P,name,mats=('M3_Gold','M3_Bronze','M3_Iron'),most=.045,say=print):
    T=len(P); is_=np.zeros(T,bool); half=np.zeros((T,3),'f4'); push=np.zeros((T,3,3),'f4'); t=np.nonzero(np.isin(name,mats))[0]; Q=P[t]; n,a=cross(Q); W=rows(np.round(Q.reshape(-1,3)*4000).astype(np.int64)).reshape(-1,3); nv=W.max()+1; X=np.zeros((nv,3)); X[W.ravel()]=Q.reshape(-1,3); L=np.arange(nv)
    while True:
        old=L.copy(); m=np.minimum(np.minimum(L[W[:,0]],L[W[:,1]]),L[W[:,2]])
        for i in range(3): np.minimum.at(L,W[:,i],m)
        L=L[L]
        if (L==old).all(): break
    comp=np.unique(L,return_inverse=True)[1].ravel(); K=comp.max()+1; tc=comp[W[:,0]]; el=np.stack([np.linalg.norm(Q[:,i]-Q[:,(i+1)%3],axis=1) for i in range(3)],1); lon=el.max(1); alt=2*a/np.maximum(lon,1e-9); slim=(alt<.09)&(lon>alt*3.5); share=np.bincount(tc,a*slim,K)/np.maximum(np.bincount(tc,a,K),1e-12)
    # the strip's own way at each corner: the longest edge that meets there
    way=np.zeros((nv,3)); best=np.zeros(nv); i=lon.argsort(); lj=el.argmax(1); dv=Q[np.arange(len(Q)),(lj+1)%3]-Q[np.arange(len(Q)),lj]; dv/=np.linalg.norm(dv,axis=1,keepdims=True)+1e-12
    for j in range(3): way[W[i,j]]=dv[i]
    # how thick it is there: the farthest corner of the same strip straight across
    size=np.zeros(nv); vo=np.argsort(comp,kind='stable'); vs=np.searchsorted(comp[vo],np.arange(K+1)); good=np.zeros(K,bool)
    for c in np.nonzero(share>.55)[0]:
        v=vo[vs[c]:vs[c+1]]
        if len(v)>6000 or np.ptp(X[v],axis=0).max()<.12: continue
        for part in np.array_split(v,max(1,len(v)//800)):
            r=X[v][None]-X[part][:,None]; al=np.abs((r*way[part][:,None]).sum(2)); ac=np.sqrt(np.maximum((r**2).sum(2)-al**2,0)); size[part]=np.where((al<.02)&(ac<.16),ac,0).max(1)
        good[c]=np.median(size[v])<2*most
    k=good[tc]; r=np.clip(size*.5*.8,.001,None)
    # the way it may be fattened: along the sum of the faces that meet at the corner, each way of facing once
    vid=W[k]; fn=n[k]; key=np.round(fn*3).astype(np.int64); q=np.stack([np.repeat(np.arange(len(vid)),3),vid.ravel()],1); kk=np.concatenate([vid.reshape(-1,1),key[q[:,0]]],1); _,first=np.unique(kk,axis=0,return_index=True); sm=np.zeros((nv,3)); np.add.at(sm,q[first,1],fn[q[first,0]]); sm/=np.linalg.norm(sm,axis=1,keepdims=True)+1e-9
    is_[t[k]]=True; half[t[k]]=r[vid]; push[t[k]]=sm[vid]; say('thin strips',int(good.sum()),'triangles',int(k.sum()),'half as thick as',np.percentile(r[vid.ravel()]*1000,[5,50,95]).round(1),'mm'); return is_,half,push
if __name__=='__main__':
    import json
    H=__import__('os').environ['LOOK3_WORK']; z=np.load(H+'hall_mesh.npz'); J=json.load(open(H+'hall_mesh.json')); P=z['P'].astype('f8'); name=np.array(J['mats'])[z['M'].astype(int)]; t0=time.time(); say=lambda *x: print('%5.1f'%(time.time()-t0),*x,flush=True)
    P2,D,drop=floors(P,name,z['LM'],z['RIM'],z['I'],say); say('dropped',int(drop.sum()))
    q=np.nonzero((name=='M3_Floor')&~drop&z['LM']&(P2[:,:,2].min(1)<6.31)&(P2[:,:,2].max(1)>6.29)&(P2[:,:,0].min(1)<8.4)&(P2[:,:,0].max(1)>6.6))[0]
    for i in q[:14]: print(P2[i].round(4).tolist(),D[i].round(3).tolist())
    is_,h,push=thin(P,name,say=say); objs=np.array(J['objs'])[z['S'].astype(int)]; u,c=np.unique(objs[is_],return_counts=True); print(sorted(zip(c.tolist(),u.tolist()))[::-1][:30])
