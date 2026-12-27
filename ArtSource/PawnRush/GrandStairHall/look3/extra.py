# What the picture's hall still lacked in the game, and numbers for what a pixel is too coarse for:
#   hatches(...)  the four holes the rolling carpets come out of: a gilt frame and an iron grating like the drain's at the foot of the stair
#   small(...)    narrow slabs between the big ones get their light from the big neighbour's picture, so that their joints can be reckoned too
#   nosing(...)   the rounded edge of each step: how far below the step's top, and where the riser's light is, for the shader to mix by eye
import numpy as np
from fine import Near
LANES=(-6.,-2.,2.,6.)
def quad(a,b,c,d,n): q=np.array([[a,b,c],[a,c,d]],'f8'); m=np.cross(q[0][1]-q[0][0],q[0][2]-q[0][0]); return q if m@np.array(n,'f8')>0 else q[:,::-1]
def box(lo,hi,bev,faces='xXyzZ'):                                          # a bar with a chamfered top; faces: which sides (small: the low one)
    (x0,y0,z0),(x1,y1,z1)=lo,hi; b=bev; T=[]; add=lambda q,n: T.append((q,np.array(n,'f8')/np.linalg.norm(n)))
    t=y1-b; add(quad((x0+b,y1,z0+b),(x1-b,y1,z0+b),(x1-b,y1,z1-b),(x0+b,y1,z1-b),(0,1,0)),(0,1,0))
    add(quad((x0,t,z0),(x0,t,z1),(x0+b,y1,z1-b),(x0+b,y1,z0+b),(-1,1,0)),(-1,1,0)); add(quad((x1,t,z0),(x1,t,z1),(x1-b,y1,z1-b),(x1-b,y1,z0+b),(1,1,0)),(1,1,0))
    add(quad((x0,t,z0),(x1,t,z0),(x1-b,y1,z0+b),(x0+b,y1,z0+b),(0,1,-1)),(0,1,-1)); add(quad((x0,t,z1),(x1,t,z1),(x1-b,y1,z1-b),(x0+b,y1,z1-b),(0,1,1)),(0,1,1))
    add(quad((x0,y0,z0),(x0,y0,z1),(x0,t,z1),(x0,t,z0),(-1,0,0)),(-1,0,0)); add(quad((x1,y0,z0),(x1,y0,z1),(x1,t,z1),(x1,t,z0),(1,0,0)),(1,0,0)); add(quad((x0,y0,z0),(x1,y0,z0),(x1,t,z0),(x0,t,z0),(0,0,-1)),(0,0,-1)); add(quad((x0,y0,z1),(x1,y0,z1),(x1,t,z1),(x0,t,z1),(0,0,1)),(0,0,1)); return T
def hatches(z0=51.,z1=52.,wide=3.6,top=8.0):
    out=[]                                                                  # (triangles, normal, material, piece)
    for k,x in enumerate(LANES):
        a,b=x-wide/2,x+wide/2; f=.075; put=lambda T,m,i: out.extend((q,n,m,i) for q,n in T)
        for i,(lo,hi) in enumerate((((a,top-.03,z0),(b,top+.021,z0+f)),((a,top-.03,z1-f),(b,top+.021,z1)),((a,top-.03,z0+f),(a+f,top+.021,z1-f)),((b-f,top-.03,z0+f),(b,top+.021,z1-f)))): put(box(lo,hi,.008),'M3_Gold',900+k*20+i)
        put([(quad((a+f,top+.001,z0+f),(b-f,top+.001,z0+f),(b-f,top+.001,z1-f),(a+f,top+.001,z1-f),(0,1,0)),np.array([0,1.,0]))],'M3_Iron',904+k*20)
        m=round((wide-2*f)/.2475); w=(wide-2*f)/m
        for i in range(1,m): put(box((a+f+i*w-.0125,top-.01,z0+f),(a+f+i*w+.0125,top+.016,z1-f),.006),'M3_Iron',905+k*20)
        put(box((a+f,top-.01,(z0+z1)/2-.016),(b-f,top+.013,(z0+z1)/2+.016),.006),'M3_Iron',906+k*20)
    P=np.concatenate([q for q,_,_,_ in out]); N=np.concatenate([np.broadcast_to(n,(len(q),3,3)) for q,n,_,_ in out]); M=np.concatenate([[m]*len(q) for q,_,m,_ in out]); I=np.concatenate([[i]*len(q) for q,_,_,i in out]); return P,N.copy(),M,I.astype('f4')
def over_the_passage(z=-12.5,top=10.4):                                   # a flat stone field; its foot lies in the thickness of the passage's last beam (CR03_CeilingBeam)
    x=np.array([0,1,1.5,2.5,3,4,5,5.5,6.6]); y=np.array([7.57,7.55,7.49,7.40,7.27,7.10,6.89,6.65,6.37]); x,y=np.concatenate([-x[:0:-1],x]),np.concatenate([y[:0:-1],y]); P=np.concatenate([quad((a,p,z),(b,q,z),(b,top,z),(a,top,z),(0,0,1)) for a,b,p,q in zip(x[:-1],x[1:],y[:-1],y[1:])]); N=np.zeros((len(P),3,3)); N[...,2]=1; return P,N
def floor_light(P,N,tops,FP,FUV,pic,sun,way=(.441,.792,.421)):             # light at corners that stand on a floor, from the floor's own picture
    A=pic.shape[0]; X=P.reshape(-1,3); a,b,c=FP[tops][:,0],FP[tops][:,1],FP[tops][:,2]; d=(b[:,2]-c[:,2])*(a[:,0]-c[:,0])+(c[:,0]-b[:,0])*(a[:,2]-c[:,2]); out=np.zeros((len(X),4),'f4')
    for part in np.array_split(np.arange(len(X)),max(1,len(X)//400)):
        x,z=X[part][:,0][:,None],X[part][:,2][:,None]; u=((b[:,2]-c[:,2])*(x-c[:,0])+(c[:,0]-b[:,0])*(z-c[:,2]))/d; v=((c[:,2]-a[:,2])*(x-c[:,0])+(a[:,0]-c[:,0])*(z-c[:,2]))/d; w=1-u-v; i=np.minimum(np.minimum(u,v),w).argmax(1); r=np.arange(len(part)); q=np.clip(np.stack([u[r,i],v[r,i],w[r,i]],1),0,1); q/=q.sum(1,keepdims=True); uv=(q[:,:,None]*FUV[tops][i]).sum(1); t=np.clip((uv*A).astype(int),0,A-1); out[part,:3]=pic[t[:,1],t[:,0]]; out[part,3]=sun[t[:,1],t[:,0]]
    n=N.reshape(-1,3); up=np.clip(n[:,1],0,1); out[:,:3]*=(.55+.45*up)[:,None]; out[:,3]*=np.clip(n@np.array(way),0,1)/way[1]; ao=.55+.45*up; return out.reshape(P.shape[0],3,4),ao.reshape(-1,3).astype('f4')
def under(P,name,LM,LUV,L,AO,n,good,say=print):
    # the plate under the slabs is black in the picture, and a pinhole where four round corners meet showed it: it is lit like the bottom of a joint
    q=np.nonzero(np.isin(name,['M3_Floor','M3_Way'])&LM&(n[:,1]>.985))[0]; w=np.random.default_rng(1).dirichlet((1,1,1),24); hit=np.zeros(len(q)); A=good.shape[0]
    for k in w: t=np.clip((np.einsum('j,tjx->tx',k,LUV[q])*A).astype(int),0,A-1); hit+=good[t[:,1],t[:,0]]/len(w)
    d=q[hit<.12]
    # only what really has a floor over it: the strips between the gratings have no light in the picture either, and are seen
    up=np.nonzero(np.isin(name,['M3_Floor','M3_Way','M3_InlayNavy','M3_InlayViolet','M3_InlayBrass'])&(n[:,1]>.9))[0]; up=np.setdiff1d(up,d); U=P[up]; lo,hi=U.min(1),U.max(1); over=np.zeros(len(d)); b=np.random.default_rng(2).dirichlet((1,1,1),40)
    for i,t in enumerate(d):
        a0,a1=P[t].min(0),P[t].max(0); s=np.nonzero((lo[:,0]<a1[0])&(hi[:,0]>a0[0])&(lo[:,2]<a1[2])&(hi[:,2]>a0[2])&(hi[:,1]>a0[1]+.001)&(lo[:,1]<a1[1]+.08))[0]
        if not len(s): continue
        X=b@P[t]; A,B,C=(U[s][:,k][:,[0,2]] for k in range(3)); e0,e1=B-A,C-A; D=e0[:,0]*e1[:,1]-e0[:,1]*e1[:,0]; r=X[:,None,[0,2]]-A[None]; u=(r[...,0]*e1[:,1]-r[...,1]*e1[:,0])/np.where(np.abs(D)<1e-12,1,D); v=(e0[:,0]*r[...,1]-e0[:,1]*r[...,0])/np.where(np.abs(D)<1e-12,1,D); over[i]=((u>=0)&(v>=0)&(u+v<=1)&(np.abs(D)>1e-12)).any(1).mean()
    say('floor without light',len(d),'of it seen',int((over<.34).sum())); d=d[over>=.34]; area=np.linalg.norm(np.cross(P[d][:,1]-P[d][:,0],P[d][:,2]-P[d][:,0]),axis=1)/2; LM=LM.copy(); LM[d]=False; L[d]=0; L[d,:,:3]=(.26,.24,.225); AO[d]=.55; say('floor that lies under other floor',len(d),'area %.0f'%area.sum()); return LM,L,AO,d
def small(P,name,LM,RIM,LUV,I,n,good,say=print):                              # good: texels that are lit and not covered
    fl=np.isin(name,['M3_Floor','M3_Way']); have=np.nonzero(fl&LM&~RIM&(n[:,1]>.985))[0]; want=np.nonzero(fl&~LM&(n[:,1]>-.5))[0]
    # points along and across every slab that has its light in the picture
    r=np.random.default_rng(3); el=np.linalg.norm(np.cross(P[have][:,1]-P[have][:,0],P[have][:,2]-P[have][:,0]),axis=1)/2; m=np.clip(np.ceil(np.concatenate([[np.linalg.norm(P[have][:,i]-P[have][:,(i+1)%3],axis=1)] for i in range(3)])/.03).astype(int),2,400); S,U,Q=[],[],[]; sid=np.unique(np.stack([I[have],np.round(LUV[have].mean(1)[:,0]*0)],1),axis=0,return_inverse=True)[1].ravel()
    for i in range(3):
        c=m[i]; s=np.repeat(np.arange(len(have)),c); t=((np.arange(c.sum())-np.repeat(np.cumsum(c)-c,c))/np.repeat(c-1,c))[:,None]; cen=P[have][s].mean(1); a,b=P[have][s,i],P[have][s,(i+1)%3]; x=a+(b-a)*t; k=.012/np.maximum(np.linalg.norm(cen-x,axis=1,keepdims=True),.013); S.append(x+(cen-x)*k); ua,ub,uc=LUV[have][s,i],LUV[have][s,(i+1)%3],LUV[have][s].mean(1); y=ua+(ub-ua)*t; U.append(y+(uc-y)*k); Q.append(s)
    S,U,Q=np.concatenate(S),np.concatenate(U),np.concatenate(Q); t=np.clip((U*good.shape[0]).astype(int),0,good.shape[0]-1); k=good[t[:,1],t[:,0]]; S,U,Q=S[k],U[k],Q[k]; c=P[want].mean(1); best=np.full(len(want),-1)
    for reach,most in((.16,60),(.45,400)):
        left=np.nonzero(best<0)[0]
        if not len(left): break
        A,B=Near(S,(reach,.05,reach)).pairs(c[left],most); d=((S[B]-c[left][A])**2).sum(1)+4*(np.abs(S[B][:,1]-c[left][A][:,1])>.03); o=np.lexsort((d,A)); A,B=A[o],B[o]; first=np.unique(A,return_index=True); best[left[first[0]]]=B[first[1]]
    ok=best>=0
    # every corner of a piece takes the nearest point of that one triangle, so that nothing runs across the picture from one slab's place to another's
    w=want[ok]; t=Q[best[ok]]; T_=P[have][t]; L_=LUV[have][t]; g=T_.mean(1,keepdims=True); T_=g+(T_-g)*.985; out=np.empty((len(w),3,2),'f4')
    for j in range(3):
        p=P[w][:,j][:,[0,2]]; bestd=np.full(len(w),1e9); uv=np.zeros((len(w),2)); a,b,cc=T_[:,0][:,[0,2]],T_[:,1][:,[0,2]],T_[:,2][:,[0,2]]
        for (x,y,k1,k2) in((a,b,0,1),(b,cc,1,2),(cc,a,2,0)):
            e=y-x; s=np.clip(((p-x)*e).sum(1)/np.maximum((e**2).sum(1),1e-12),0,1); q=x+e*s[:,None]; dd=((q-p)**2).sum(1); f=dd<bestd; bestd=np.where(f,dd,bestd); uv=np.where(f[:,None],L_[:,k1]+(L_[:,k2]-L_[:,k1])*s[:,None],uv)
        out[:,j]=uv
    LM=LM.copy(); RIM=RIM.copy(); LUV=LUV.copy(); LM[w]=True; LUV[w]=out; RIM[w]=n[w][:,1]<=.985; say('small slabs with a neighbour\'s light',len(w),'of',len(want)); return LM,RIM,LUV
def nosing(P,name,steps,LM,LUV,n,say=print):
    T=len(P); q=steps&LM&(name=='M3_StepMarble'); top=q&(n[:,1]>.985); front=q&(n[:,2]<-.985); nose=np.nonzero(q&~top&~front&(np.abs(n[:,0])<.5))[0]; c=P.mean(1); D=np.zeros((T,3),'f4'); R=np.zeros((T,3,2),'f4'); LUV=LUV.copy(); done=0
    def place(i,j,k,U,V):                                                  # where the points (U,V) of the plane j,k lie in the light picture, for whole triangles at once: U,V (t,3)
        B=np.concatenate([P[i].reshape(-1,3)[:,[j,k]],np.ones((len(i)*3,1))],1); A_,*_=np.linalg.lstsq(B,LUV0[i].reshape(-1,2),rcond=None); Q=np.stack([U,V,np.ones_like(U)],2)
        if np.abs(B@A_-LUV0[i].reshape(-1,2)).max()*4096<1.5: return Q@A_    # the step lies in one piece
        best=np.full(len(U),1e9); out=np.zeros(U.shape+(2,))                 # in several: a triangle of the edge keeps to one of them
        for e in i:
            m=np.concatenate([P[e][:,[j,k]],np.ones((3,1))],1)
            if abs(np.linalg.det(m))<1e-9: continue
            w=Q@np.linalg.inv(m); c_=np.clip(w,0,None); c_/=c_.sum(2,keepdims=True); d=np.linalg.norm((c_-w)@m[:,:2],axis=2).max(1); f=d<best; best[f]=d[f]; out[f]=(c_@LUV0[e])[f]
        return out
    LUV0=LUV.copy()
    for z0,y in [(14+k,.25*(k+1)) for k in range(16)]+[(36+k,4+.25*(k+1)) for k in range(16)]:
        t=nose[(np.abs(c[nose][:,2]-z0)<.06)&(c[nose][:,1]>y-.10)&(c[nose][:,1]<y+.01)]; a=np.nonzero(top&(np.abs(c[:,1]-y)<.004)&(c[:,2]>z0-.1)&(c[:,2]<z0+1.1))[0]; b=np.nonzero(front&(np.abs(P[...,2].max(1)-z0)<.01)&(c[:,1]>y-.25)&(c[:,1]<y))[0]
        if not len(t) or not len(a) or not len(b): say('step at',z0,'has no',len(t),len(a),len(b)); continue
        yb=y
        B_=np.concatenate([P[b].reshape(-1,3)[:,[0,1]],np.ones((len(b)*3,1))],1); fit,*_=np.linalg.lstsq(B_,LUV0[b].reshape(-1,2),rcond=None)
        if np.abs(B_@fit-LUV0[b].reshape(-1,2)).max()*4096>1.5:             # this riser lies in two places of the picture: the next one up is lit much the same
            b2=np.nonzero(front&(np.abs(P[...,2].max(1)-z0-1)<.01)&(c[:,1]>y)&(c[:,1]<y+.25))[0]
            if len(b2): b=b2; yb=y+.25
        X=P[t]; D[t]=np.clip(y-X[...,1],0,.08); LUV[t]=place(a,0,2,X[...,0],np.full(X.shape[:2],z0+.05)); R[t]=place(b,0,1,X[...,0],np.full(X.shape[:2],yb-.085)); done+=len(t)
    say('rounded edges of steps',done,'triangles of',len(nose)); return LUV,D,R,nose

def coplanar(P,n,area,who,seen,skip,say=print):
    """Faces that lie in one plane, look the same way and cover each other: a still picture does not mind, a depth buffer flickers.
    The less seen one goes 3 mm under. who: the object of each triangle, seen: how open it is (0..1), skip: not to be touched."""
    use=np.nonzero(~skip&(area>2e-4))[0]; N_=n[use]; ax=np.abs(N_).argmax(1); d=(N_*P[use].mean(1)).sum(1); P=P.copy(); low=np.zeros(len(P),bool); lo,hi=P[use].min(1),P[use].max(1)
    # by facing and plane; both halves of each step, so that neighbours over a border meet
    pairs=[]; key0=np.round(N_*40).astype(np.int64)
    for off in(0,.5):
        k=np.concatenate([key0,np.floor(d/.002+off).astype(np.int64)[:,None]],1); _,g=np.unique(k,axis=0,return_inverse=True); g=g.ravel(); o=np.argsort(g,kind='stable'); cut=np.nonzero(np.diff(g[o]))[0]+1
        for part in np.split(o,cut):
            if len(part)<2 or len(np.unique(who[use[part]]))<2: continue
            part=part[np.argsort(lo[part][:,2])]; m=len(part)
            for s in range(0,m,1500):
                a=part[s:s+1500]; b=part; h=(lo[a][:,None]<hi[b][None]-.004)&(hi[a][:,None]>lo[b][None]+.004); u,v=(ax[a[0]]+1)%3,(ax[a[0]]+2)%3; h=h[...,u]&h[...,v]&(who[use[a]][:,None]!=who[use[b]][None]); i,j=np.nonzero(h); pairs.append(np.stack([a[i],b[j]],1))
    if not pairs: return P,low
    q=np.unique(np.concatenate(pairs),axis=0); A,B=use[q[:,0]],use[q[:,1]]; keep=np.zeros(len(q),bool); share=np.zeros(len(q))
    for s in range(0,len(q),200000):
        a,b=A[s:s+200000],B[s:s+200000]; Ta,Tb=P[a],P[b]; w=np.array([[1/3,1/3,1/3],[.6,.2,.2],[.2,.6,.2],[.2,.2,.6],[.8,.1,.1],[.1,.8,.1],[.1,.1,.8]]); S=np.einsum('kj,tjx->tkx',w,Ta); nb=n[b]; ins=np.ones(S.shape[:2],bool)
        for e in range(3): x,y=Tb[:,e],Tb[:,(e+1)%3]; ins&=(np.cross((y-x)[:,None],S-x[:,None])*nb[:,None]).sum(2)>=-1e-7
        gap=np.abs(((S-Tb[:,:1])*nb[:,None]).sum(2)).max(1); share[s:s+200000]=ins.mean(1); keep[s:s+200000]=ins.any(1)&(gap<.0012)
    A,B,share=A[keep],B[keep],share[keep]
    # one object goes under another as a whole, by which of the two is the more open where they meet
    W=np.stack([np.minimum(who[A],who[B]),np.maximum(who[A],who[B])],1); u,g=np.unique(W,axis=0,return_inverse=True); g=g.ravel(); s0=np.bincount(g,np.where(who[A]==W[:,0],seen[A]*area[A],0),len(u))/np.maximum(np.bincount(g,np.where(who[A]==W[:,0],area[A],0),len(u)),1e-9); s1=np.bincount(g,np.where(who[A]==W[:,1],seen[A]*area[A],0),len(u))/np.maximum(np.bincount(g,np.where(who[A]==W[:,1],area[A],0),len(u)),1e-9); loser=np.where(s0<s1,u[:,0],u[:,1]); down=A[who[A]==loser[g]]; low[down]=True; P[low]-=n[low][:,None]*.003
    say('faces on each other',len(np.unique(np.concatenate([A,B]))),'between',len(u),'pairs of pieces; put 3 mm under',int(low.sum()),'area %.0f m2'%area[low].sum()); return P,low
