# The gathered triangles -> the game's mesh: what is never seen goes, flat faces get a place in one light picture, the rest
# keeps its light at its corners (long edges are cut so that it can). out: hall_mesh.npz (T triangles with everything per corner)
import numpy as np, json, time, sys
t0=time.time(); H=__import__('os').environ['LOOK3_WORK']; z=np.load(H+'hall_raw_sided.npz'); J=json.load(open(H+'hall_raw.json')); mats=J['mats']; objs=np.array(J['objs'])
P,N,UV,M,S,I,G=(z[k] for k in('P','N','UV','M','S','I','G')); seen=np.fromfile(H+'seen.bin',dtype=np.uint8)
say=lambda *a: print('%5.1f'%(time.time()-t0),*a,flush=True)
ATLAS=int(sys.argv[1]) if len(sys.argv)>1 else 4096
fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); area=np.linalg.norm(fn,axis=1)/2; ghost=np.array([m.startswith('GHOST') for m in mats])[M]
def weld(X,q):
    k=np.round(X*q).astype(np.int64); k-=k.min(0); s=k.max(0)+1; key=(k[:,0]*s[1]+k[:,1])*s[2]+k[:,2]; _,first,inv=np.unique(key,return_index=True,return_inverse=True); return first,inv.ravel()
# ---- what is seen, and the small pieces that touch it
_,W=weld(P.reshape(-1,3),4096); W=W.reshape(-1,3); vis=(seen&1>0)&~ghost; vv=np.zeros(W.max()+1,bool); vv[W[vis].ravel()]=True; near=vv[W].sum(1)>=2; keep=(vis|(near&(area<.02)&~ghost))&(area>1e-9)
flip=np.zeros(len(P),bool); two=(seen==3)&keep&np.isin(M,[mats.index(m) for m in('M3_Banner','M3_Velvet') if m in mats])
say('triangles',len(P),'seen',int(vis.sum()),'kept',int(keep.sum()),'turned',int(flip.sum()),'two sided',int(two.sum()),'of both-seen',int((seen==3).sum()))
P=P.copy();N=N.copy();UV=UV.copy();G=G.copy()
P[flip]=P[flip][:,::-1]; N[flip]=-N[flip][:,::-1]; UV[flip]=UV[flip][:,::-1]; G[flip]=G[flip][:,::-1]
ix=np.nonzero(keep)[0]; A={k:v[ix] for k,v in dict(P=P,N=N,UV=UV,M=M,S=S,I=I,G=G).items()}
if two.any():
    d=np.nonzero(two)[0]; A={k:np.concatenate([A[k],(v[d][:,::-1]*(-1 if k=='N' else 1)) if v.ndim>1 else v[d]]) for k,v in dict(P=P,N=N,UV=UV,M=M,S=S,I=I,G=G).items()}
# ---- flat regions: neighbours over an edge that lie in one plane
def plane(P): n=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); a=np.linalg.norm(n,axis=1); return n/(a[:,None]+1e-20),a/2
def edges(W):
    E=np.concatenate([W[:,[0,1]],W[:,[1,2]],W[:,[2,0]]]); t=np.tile(np.arange(len(W)),3); E=np.sort(E,1); k=E[:,0].astype(np.int64)*(W.max()+1)+E[:,1]; o=np.argsort(k,kind='stable'); return k[o],t[o]
def regions(P,M,W,cosine=.99985,far=.004):
    n,a=plane(P); k,t=edges(W); same=np.nonzero(k[1:]==k[:-1])[0]; x,y=t[same],t[same+1]; c=P.mean(1); ok=(M[x]==M[y])&((n[x]*n[y]).sum(1)>cosine)&(np.abs(((c[x]-c[y])*n[x]).sum(1))<far); x,y=x[ok],y[ok]; L=np.arange(len(P))
    while True:
        m=np.minimum(L[x],L[y]); old=L.copy(); np.minimum.at(L,L[x],m); np.minimum.at(L,L[y],m); np.minimum.at(L,x,m); np.minimum.at(L,y,m)
        while True:
            q=L[L]
            if (q==L).all(): break
            L=q
        if (L==old).all(): break
    return np.unique(L,return_inverse=True)[1].ravel(),n,a
_,W=weld(A['P'].reshape(-1,3),4096); W=W.reshape(-1,3); L,n,a=regions(A['P'],A['M'],W); R=L.max()+1
ra=np.bincount(L,a,R); rn=np.bincount(L,minlength=R); c=A['P'].mean(1); name=np.array(mats)[A['M']]
NOMAP=np.isin(name,['M3_Pane','M3_PaneDome','M3_Lamp','M3_Flame','M3_Gold','M3_InlayBrass','M3_Bronze','M3_Mullion','M3_Tracery'])
smooth=np.abs((A['N']*n[:,None]).sum(2)).min(1)<.90                     # a face that is rounded off by its normals stays with its corners
bad=np.bincount(L,(NOMAP|smooth).astype('f8'),R)>0
big=(ra>.10)&~bad&(ra/np.maximum(rn,1)>.0015); lm=big[L]; say('flat regions',R,'with a place in the light picture',int(big.sum()),'their area',round(ra[big].sum()),'triangles',int(lm.sum()),'of',len(L))
# a statue is all in the picture, in patches that face one way: half of its faces lit at the corners, half in the picture, looked patched
st=np.nonzero(name=='M3_Statue')[0]
if len(st):
    d26=np.array([(x,y,q) for x in(-1,0,1) for y in(-1,0,1) for q in(-1,0,1) if x or y or q],'f8'); d26/=np.linalg.norm(d26,axis=1,keepdims=True); k,t0_=edges(W[st]); sm=np.nonzero(k[1:]==k[:-1])[0]; ea,eb=t0_[sm],t0_[sm+1]; ns=n[st]; as_=a[st]; lab=(ns@d26.T).argmax(1)
    def parts(lab):
        ok=lab[ea]==lab[eb]; x,y=ea[ok],eb[ok]; q=np.arange(len(st))
        while True:
            old=q.copy(); m=np.minimum(q[x],q[y]); np.minimum.at(q,q[x],m); np.minimum.at(q,q[y],m)
            while not (q[q]==q).all(): q=q[q]
            if (q==old).all(): return np.unique(q,return_inverse=True)[1].ravel()
    q=parts(lab)
    for it in range(12):                                                    # a small patch joins the neighbour that faces most like it
        K_=q.max()+1; pa=np.bincount(q,as_,K_); pn_=np.stack([np.bincount(q,ns[:,i]*as_,K_) for i in range(3)],1); pn_/=np.linalg.norm(pn_,axis=1,keepdims=True)+1e-20; x=np.concatenate([ea,eb]); y=np.concatenate([eb,ea]); ok=(q[x]!=q[y])&(pa[q[x]]<.35)&(pa[q[y]]>=pa[q[x]]); x,y=x[ok],y[ok]
        if not len(x): break
        w_=(pn_[q[x]]*pn_[q[y]]).sum(1); lowest=np.full(K_,1.); np.minimum.at(lowest,q[x],(ns[x]*pn_[q[y]]).sum(1)); good=w_>.45; o=np.argsort(w_[good],kind='stable'); to=np.arange(K_); to[q[x][good][o]]=q[y][good][o]; to=np.where(to[to]==np.arange(K_),np.minimum(to,np.arange(K_)),to)
        while not (to[to]==to).all(): to=to[to]
        new=to[q]; 
        if (new==q).all(): break
        q=np.unique(new,return_inverse=True)[1].ravel()
    pn_=np.stack([np.bincount(q,ns[:,i]*as_) for i in range(3)],1); pn_/=np.linalg.norm(pn_,axis=1,keepdims=True)+1e-20; away=(ns*pn_[q]).sum(1)<.22; q[away]=q.max()+1+np.arange(int(away.sum())); L=L.copy(); L[st]=R+np.unique(q,return_inverse=True)[1].ravel(); lm[st]=True; L=np.unique(L,return_inverse=True)[1].ravel(); R=L.max()+1; say('statues',len(st),'triangles',round(float(as_.sum())),'m2 in',int(q.max()+1),'patches, turned away',int(away.sum()))
# long arcs and walls full of holes lie badly in a rectangle: they are halved, and halved again, until they fill theirs; what is
# only two or three texels wide keeps its light at the corners like the round things do
FLAT=['M3_Floor','M3_StepMarble','M3_Carpet','M3_Way','M3_InlayNavy','M3_InlayViolet','M3_Polished','M3_Statue','M3_Iron']
def rects(t,r,K,Pt,nt,at):
    m=np.zeros((K,3)); np.add.at(m,r,nt*at[:,None]); m/=np.linalg.norm(m,axis=1,keepdims=True)+1e-20; up=np.where(np.abs(m[:,1:2])>.7,[[0,0,1.]],[[0,1.,0]]); tu=np.cross(up,m); tu/=np.linalg.norm(tu,axis=1,keepdims=True)+1e-20; tv=np.cross(m,tu); X=(Pt*tu[r][:,None]).sum(2); Y=(Pt*tv[r][:,None]).sum(2); rr=np.repeat(r,3)
    best=np.full(K,1e30); W_=np.zeros(K); H_=np.zeros(K); side=np.zeros(len(t))
    for q in np.linspace(0,np.pi/2,18,endpoint=False):
        x=X*np.cos(q)+Y*np.sin(q); y=-X*np.sin(q)+Y*np.cos(q); b=[np.full(K,1e9),np.full(K,-1e9),np.full(K,1e9),np.full(K,-1e9)]; np.minimum.at(b[0],rr,x.ravel()); np.maximum.at(b[1],rr,x.ravel()); np.minimum.at(b[2],rr,y.ravel()); np.maximum.at(b[3],rr,y.ravel()); w,h=b[1]-b[0],b[3]-b[2]; ok=w*h<best*.995; best=np.where(ok,w*h,best); W_=np.where(ok,w,W_); H_=np.where(ok,h,H_); g=ok[r]; along=np.where((w>=h)[r],x.mean(1)-((b[0]+b[1])/2)[r],y.mean(1)-((b[2]+b[3])/2)[r]); side=np.where(g,along,side)
    return W_,H_,side
t=np.nonzero(lm)[0]; fr=np.unique(L[t],return_inverse=True)[1].ravel(); K=fr.max()+1; stuck=np.zeros(K,bool)
for it in range(7):
    w,h,side=rects(t,fr,K,A['P'][t],n[t],a[t]); ar_=np.bincount(fr,a[t],K); fill=ar_/np.maximum(w*h,1e-9); lon=np.maximum(w,h); go=(fill<.6)&(lon>2.2)&(np.bincount(fr,minlength=K)>1)&~stuck
    if not go.any(): break
    up_=go[fr]&(side>0); cnt=np.bincount(fr[up_],minlength=K); stuck|=go&((cnt==0)|(cnt==np.bincount(fr,minlength=K))); go&=~stuck; new=np.full(K,-1); new[go]=K+np.arange(int(go.sum())); q=up_&go[fr]; fr[q]=new[fr[q]]; K+=int(go.sum()); stuck=np.concatenate([stuck,np.zeros(int(go.sum()),bool)])
w,h,_=rects(t,fr,K,A['P'][t],n[t],a[t]); ar_=np.bincount(fr,a[t],K); mr=np.zeros(K,int); mr[fr]=A['M'][t]; sh=np.minimum(w,h); drop=((sh<.22)|((ar_/np.maximum(w*h,1e-9)<.2)&(sh<.6)))&~np.isin(np.array(mats)[mr],FLAT)&((np.maximum(w,h)<1.1)|(np.bincount(fr,A['P'][t].mean(1)[:,1]*a[t],K)/np.maximum(ar_,1e-9)>26)); L=L.copy(); L[~lm]+=K; L[t]=fr; lm[t[drop[fr]]]=False; L=np.unique(L,return_inverse=True)[1].ravel(); R=L.max()+1
say('halved into',K,'regions, filled',round(float(ar_[~drop].sum()/(w*h)[~drop].sum()),3),'left to their corners',int(drop.sum()),'regions of',round(float(ar_[drop].sum())),'m2')
# a bevel or a small step beside a flat face takes its light from that face's picture: it is laid out with it, seen from its front
nn0=np.zeros((R,3)); np.add.at(nn0,L[lm],n[lm]*a[lm][:,None]); nn0/=np.linalg.norm(nn0,axis=1,keepdims=True)+1e-20; dd=np.zeros(R); np.add.at(dd,L[lm],(A['P'].mean(1)[lm]*nn0[L[lm]]).sum(1)*a[lm]); dd/=np.maximum(np.bincount(L[lm],a[lm],R),1e-20)
k_,t_=edges(W); sm=np.nonzero(k_[1:]==k_[:-1])[0]; ex_=np.concatenate([t_[sm],t_[sm+1]]); ey_=np.concatenate([t_[sm+1],t_[sm]]); wide=np.max([np.linalg.norm(A['P'][:,i]-A['P'][:,(i+1)%3],axis=1) for i in range(3)],0)
for it in range(8):
    q=lm[ex_]&~lm[ey_]&~NOMAP[ey_]&(A['M'][ex_]==A['M'][ey_]); x,y=ex_[q],ey_[q]
    if len(x)==0: break
    reg=L[x]; far=np.abs((A['P'][y]*nn0[reg][:,None]).sum(2)-dd[reg][:,None]).max(1); face=(n[y]*nn0[reg]).sum(1); ok=(far<.085)&((face>.18)|((face>-.25)&(a[y]<.06)))&(a[y]<.35); x,y,reg,face=x[ok],y[ok],reg[ok],face[ok]
    if len(y)==0: break
    o=np.argsort(-face,kind='stable'); y,reg=y[o],reg[o]; u_,f_=np.unique(y,return_index=True); L[u_]=reg[f_]; lm[u_]=True
say('with the bevels beside them',int(lm.sum()))
# ---- cut long edges of what keeps its light at the corners
def cut(A,lm,L,maxlen):
    for it in range(8):
        P=A['P']; _,W=weld(P.reshape(-1,3),4096); W=W.reshape(-1,3); e=np.stack([np.linalg.norm(P[:,1]-P[:,0],axis=1),np.linalg.norm(P[:,2]-P[:,1],axis=1),np.linalg.norm(P[:,0]-P[:,2],axis=1)],1); base=int(W.max())+1
        ek=np.stack([np.minimum(W[:,i],W[:,j]).astype(np.int64)*base+np.maximum(W[:,i],W[:,j]) for i,j in((0,1),(1,2),(2,0))],1); want=(e>maxlen[:,None])&~lm[:,None]
        if not want.any(): break
        marked=np.unique(ek[want]); m=np.isin(ek,marked); cnt=m.sum(1); out={k:[] for k in A}; oL=[];oM=[];ol=[]
        def corner(k,t,w):                                                            # w: (T,3) weights of the corners
            v=A[k][t]; r=(v*w[:,:,None]).sum(1)
            if k=='N': r/=np.linalg.norm(r,axis=1,keepdims=True)+1e-20
            return r
        def emit(t,tri):
            for k in A: out[k].append(np.stack([corner(k,t,w) for w in tri],1) if A[k].ndim==3 else A[k][t])
            oL.append(L[t]); ol.append(lm[t]); oM.append(maxlen[t])
        t=np.nonzero(cnt==0)[0]
        for k in A: out[k].append(A[k][t])
        oL.append(L[t]); ol.append(lm[t]); oM.append(maxlen[t]); E=np.eye(3)
        for cse in range(1,8):
            b=[cse&1,cse>>1&1,cse>>2&1]; t=np.nonzero((m[:,0]==b[0])&(m[:,1]==b[1])&(m[:,2]==b[2]))[0]
            if len(t)==0: continue
            on=np.ones((len(t),1)); v=[on*E[i] for i in range(3)]; mid=[(v[i]+v[(i+1)%3])/2 for i in range(3)]
            if sum(b)==3: T=[(v[0],mid[0],mid[2]),(mid[0],v[1],mid[1]),(mid[2],mid[1],v[2]),(mid[0],mid[1],mid[2])]
            elif sum(b)==1: i=b.index(1); T=[(v[i],mid[i],v[(i+2)%3]),(mid[i],v[(i+1)%3],v[(i+2)%3])]
            else: i=b.index(0); p,q,r=v[i],v[(i+1)%3],v[(i+2)%3]; mq,mr=mid[(i+1)%3],mid[(i+2)%3]; T=[(mr,mq,r),(p,q,mq),(p,mq,mr)]
            for tri in T: emit(t,tri)
        A={k:np.concatenate(v) for k,v in out.items()}; L=np.concatenate(oL); lm=np.concatenate(ol); maxlen=np.concatenate(oM)
    return A,lm,L
hy=c[:,1]; ml=np.where(hy>27,1.6,np.where(np.isin(name,['M3_Pane','M3_PaneDome']),50.,.55)); ml=np.where(NOMAP,np.maximum(ml,np.where(np.isin(name,['M3_Gold','M3_InlayBrass','M3_Bronze']),6.,5.)),ml); n0=len(L); A,lm,L=cut(A,lm,L,ml.astype('f4')); say('after cutting long edges',n0,'->',len(L))
# ---- the light picture: each region laid flat in its own best turn, and packed on shelves
P=A['P']; name=np.array(mats)[A['M']]; n,a=plane(P); u=np.unique(L[lm]); rid=np.full(R,-1); rid[u]=np.arange(len(u)); K=len(u); r=rid[L[lm]]; Q=P[lm]; w=a[lm]; nn=nn0[u]; up=np.where(np.abs(nn[:,1:2])>.7,[[0,0,1.]],[[0,1.,0]]); tu=np.cross(up,nn); tu/=np.linalg.norm(tu,axis=1,keepdims=True); tv=np.cross(nn,tu); X=(Q*tu[r][:,None]).sum(2); Y=(Q*tv[r][:,None]).sum(2)
best=np.full(K,1e30); ang=np.zeros(K)
def ext(X,Y,r):
    x0=np.full(K,1e9);x1=-x0.copy();y0=x0.copy();y1=x1.copy(); rr=np.repeat(r,3); np.minimum.at(x0,rr,X.ravel());np.maximum.at(x1,rr,X.ravel());np.minimum.at(y0,rr,Y.ravel());np.maximum.at(y1,rr,Y.ravel()); return x0,x1,y0,y1
for q in np.linspace(0,np.pi/2,18,endpoint=False):
    ca,sa=np.cos(q),np.sin(q); x0,x1,y0,y1=ext(X*ca+Y*sa,-X*sa+Y*ca,r); s=(x1-x0+.05)*(y1-y0+.05); b=s<best*.995; best=np.where(b,s,best); ang=np.where(b,q,ang)
ca,sa=np.cos(ang)[r][:,None],np.sin(ang)[r][:,None]; X,Y=X*ca+Y*sa,-X*sa+Y*ca; x0,x1,y0,y1=ext(X,Y,r); wd,ht=x1-x0,y1-y0; turn=ht>wd
cy=np.bincount(r,Q.mean(1)[:,1]*w,K)/np.bincount(r,w,K); cz=np.bincount(r,Q.mean(1)[:,2]*w,K)/np.bincount(r,w,K); mm=np.zeros(K,int); mm[r]=A['M'][lm]; mn=np.array(mats)[mm]; flat=nn[:,1]>.9
want=np.where(np.isin(mn,['M3_Floor','M3_StepMarble','M3_Carpet','M3_Way'])|(mn=='M3_InlayNavy')|(mn=='M3_InlayViolet'),30.,np.where(cy<12,17.,np.where(cy<26,12.,6.))); want=np.where(cy<-3.5,np.where(mn=='M3_Carpet',7.,9.),want); want=np.where((mn=='M3_Under')|(mn=='M3_GlassStone'),6.,want); want=np.where(flat&(cy<18)&(want<20)&(cy>-3),20.,want)
walk=np.isin(name,['M3_Floor','M3_StepMarble','M3_Carpet','M3_Way'])&(n[:,1]>.8)&(P.mean(1)[:,1]>-3); g_=np.unique(np.round(P.mean(1)[walk]),axis=0).astype('f4'); vq=np.round(Q.mean(1)).astype('f4'); vu,vi=np.unique(vq,axis=0,return_inverse=True); vi=vi.ravel(); vd=np.empty(len(vu))
for part in np.array_split(np.arange(len(vu)),max(1,len(vu)//500)): vd[part]=np.sqrt(((vu[part][:,None]-g_[None])**2).sum(2).min(1))
off=np.bincount(r,vd[vi]*w,K)/np.bincount(r,w,K); off=off+np.where(flat&(cy>9)&~np.isin(mn,['M3_Floor','M3_Way','M3_Carpet','M3_StepMarble']),6,0)
near_=~np.isin(mn,['M3_Floor','M3_StepMarble','M3_Carpet','M3_Way','M3_InlayNavy','M3_InlayViolet','M3_Under','M3_GlassStone']); want=np.where(near_&(cy>-3),np.clip(36-off*2.8,want*.9,36),want); want=np.where(mn=='M3_Under',3.,want); say('places on the way',len(g_),'regions within 3 m of it',int((off<3).sum()),'their share',round(float((wd*ht*want**2)[(off<3)&near_].sum()/(wd*ht*want**2).sum()),3))
def pack(k,size,pad=2):
    ww=np.maximum(np.ceil(np.where(turn,ht,wd)*want*k)+1,2).astype(int); hh=np.maximum(np.ceil(np.where(turn,wd,ht)*want*k)+1,2).astype(int)
    if (ww+2*pad>size).any(): return None
    o=np.lexsort((-ww,-hh)); px=np.zeros(K,int);py=np.zeros(K,int); x=0;y=0;sh=0
    for i in o:
        if x+ww[i]+pad>size: y+=sh; x=0; sh=0
        if sh==0: sh=hh[i]+pad
        if y+sh>size: return None
        px[i]=x;py[i]=y; x+=ww[i]+pad
    return px,py,ww,hh,y+sh
lo,hi=.05,4.0; bestp=None
for _ in range(16):
    k=(lo+hi)/2; q=pack(k,ATLAS)
    if q is None: hi=k
    else: lo=k; bestp=(k,q)
k,(px,py,ww,hh,used)=bestp; say('light picture',ATLAS,'regions',K,'texels a metre on floors',round(30*k,1),'walls',round(17*k,1),'high',round(12*k,1),'filled',round(float((ww*hh).sum())/ATLAS**2,3))
ex,ey=X-x0[r][:,None],Y-y0[r][:,None]; tr=turn[r][:,None]; U=np.where(tr,ey,ex); V=np.where(tr,wd[r][:,None]-ex,ey); sc=(want*k)[r][:,None]
LUV=np.zeros((len(L),3,2),'f4'); LUV[lm,:,0]=((px[r][:,None]+.5+U*sc)/ATLAS); LUV[lm,:,1]=((py[r][:,None]+.5+V*sc)/ATLAS)
# a polished slab's rounded edge: its light is the flat top's, but it is not laid in the picture (it would darken the slab's rim)
nr=np.zeros((len(L),3)); nr[lm]=nn0[L[lm]]; rim=lm&np.isin(name,['M3_Floor','M3_Way','M3_InlayNavy','M3_InlayViolet'])&((n*nr).sum(1)<.985); say('rims of slabs',int(rim.sum()),'triangle share of the picture',round(float((w*want[r]**2).sum()*k*k)/ATLAS**2,3))
np.savez(H+'hall_mesh.npz',LM=lm,RIM=rim,LUV=LUV,**A); json.dump(dict(mats=mats,objs=J['objs'],atlas=ATLAS),open(H+'hall_mesh.json','w'))
say('written',len(L),'triangles; by material:'); 
for i,m in enumerate(mats):
    q=A['M']==i
    if q.any(): print('      %-22s %8d  flat %8d'%(m,q.sum(),(q&lm).sum()))
