"""Repairs on the generated skin, in the rest frame (x the bird's left, y back, z up): a feather laid over the parting at the back of the head in every
other row, and rows of feathers on the plain upper back. Both only move the points that are there."""
import numpy as np
from scipy.sparse import coo_matrix
st=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def around(F,n):
    E=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); E=np.concatenate([E,E[:,::-1]]); A=coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),(n,n)).tocsr(); A.data[:]=1; return A,np.maximum(np.asarray(A.sum(1)).ravel(),1)
AX=(0.,-.34)
# (height of the feather's middle over the head's axis at each height; half its width in degrees; the rim's lowest point, how high its round end reaches, thickness of the rounded edge)
NAPE=dict(
 upper=dict(z=(.44,.46,.50,.54,.58,.62,.66,.70,.74,.78,.82),r=(.412,.413,.412,.408,.396,.376,.347,.307,.258,.200,.140),half=21.,low=.437,end=.15,edge=.020,top=(.72,.82)),
 lower=dict(z=(.11,.14,.18,.22,.26,.30,.34,.38,.42),r=(.386,.390,.392,.389,.381,.370,.356,.338,.330),half=20.,low=.118,end=.13,edge=.018,top=(.34,.42)))
def curve(x,X,Y):
    from scipy.interpolate import CubicSpline
    return CubicSpline(X,Y,bc_type='natural')(np.clip(x,X[0],X[-1]))
def tongue(a,z,o):
    """(radius of the feather there or -9, how deep inside its outline in metres)"""
    up=np.clip((z-o['low'])/o['end'],0,1); half=o['half']*np.sqrt(np.clip(1-(1-up)**2,0,1)); half=half*(1-.45*st(o['top'][0],o['top'][1],z)); r=curve(z,o['z'],o['r']); wide=np.radians(np.maximum(half,1e-3))*r; u=np.radians(np.abs(a))*r; k=np.clip(u/wide,0,1.2)
    # how far to the outline: across, and down to the rim
    slope=o['end']*0+1.; across=wide-u; down=z-(o['low']+o['end']*(1-np.sqrt(np.clip(1-(np.abs(a)/o['half'])**2,0,1)))); down=np.where(np.abs(a)<o['half'],down,-1); d=np.minimum(across,down); e=o['edge']; rim=np.sqrt(np.clip(1-(1-np.clip(d/e,0,1))**2,0,1)); f=r-.013*k**2-e*1.15*(1-rim); return np.where((d>=0)&(z<o['top'][1]),f,-9.),d
def nape(P,F):
    """P with the two feathers laid on; where they lie (0..1), and the heights there for the colour."""
    P=P.copy(); a=np.degrees(np.arctan2(P[:,0]-AX[0],P[:,1]-AX[1])); z=P[:,2].copy(); r=np.hypot(P[:,0]-AX[0],P[:,1]-AX[1])
    # the lowest row ends in a notch in the middle: the skirt is drawn down there to the feather's rim
    o=NAPE['lower']; b=np.arange(-24,25,1.); edge=np.array([z[(np.abs(a-q)<.8)&(r>.25)].min() for q in b]); edge=np.convolve(np.r_[edge[:2],edge,edge[-2:]],[.1,.2,.4,.2,.1],'valid'); want=o['low']+o['end']*(1-np.sqrt(np.clip(1-(b/o['half'])**2,0,1))); drop=np.interp(a,b,np.maximum(edge-want,0)*(np.abs(b)<o['half']),0,0); e=np.interp(a,b,edge); z2=z-drop*(1-st(0,1,(z-e)/np.maximum(.40-e,1e-3)))*(np.abs(a)<24)*(r>.2)
    z=z2; A,deg=around(F,len(P)); on=np.zeros(len(P))
    for o in (NAPE['lower'],NAPE['upper']):
        f,d=tongue(a,z,o); go=(f>r+.0004)&(np.abs(a)<40)&(r>.12); inner=go&(d>.004)&(np.asarray(A@(~go).astype(float)).ravel()==0)
        for _ in range(25):       # the walls of the notch had many points one over the other: evened out
            a2,z3=(A@a)/deg,(A@z)/deg; a=np.where(inner,.5*a+.5*a2,a); z=np.where(inner,.5*z+.5*z3,z)
        f,d=tongue(a,z,o); r=np.where(go,np.maximum(f,r*(~inner)),r); on=np.maximum(on,go.astype(float)*st(0,.02,np.maximum(d,0)+.006))
    q=np.radians(a); P2=np.stack([AX[0]+r*np.sin(q),AX[1]+r*np.cos(q),z],1); m=(np.abs(P2-P).max(1)>1e-9)&(np.abs(a)<60); P[m]=P2[m]; return P,on
# --- the back ---
ZC=-.08
EDGE=((-.35,-.07,.23,.43,.61,.70,.75),(68.,67.,60.,48.5,30.,10.,5.))      # where the plain patch ends, degrees from the ridge
ROWS=((-.24,.02,5),(-.09,.02,6),(.06,.02,5),(.215,.015,4),(.37,.06,3),(.52,.05,2),(.90,0,1))   # each row's line of notches: at the ridge, more at the sides, feathers in it
DEEP,THICK,ROUND=.085,.030,.022
def rim(k,s):
    y,m,n=ROWS[k]; u=(s*n/2+n/2)%1.0*2-1; return y+m*s*s+DEEP*np.sqrt(np.clip(1-u*u*.985,0,1))*1.0,u
def relief(s,y):
    """How far the feathers stand out there."""
    R=[rim(k,s) for k in range(len(ROWS))]; Y=np.stack([r for r,_ in R]); k=np.argmax(y[None]<Y,0); j=np.arange(len(s)); own=Y[k,j]; before=np.where(k>0,Y[np.maximum(k-1,0),j],own-.16); u=np.stack([q for _,q in R])[k,j]; t=np.clip((y-before)/np.maximum(own-before,1e-3),0,1)
    h=1e-3; k2=k; Yp=np.stack([rim(i,s+h)[0] for i in range(len(ROWS))])[k2,j]; slope=(Yp-own)/h/.50; d=(own-y)/np.sqrt(1+np.clip(slope,-6,6)**2); r=np.sqrt(np.clip(1-(1-np.clip(d/ROUND,0,1))**2,0,1)); last=k==len(ROWS)-1; r=np.where(last,1,r); lift=.10+.90*t**.8; lift=np.where(last,.10+.6*np.clip((y-before)/.12,0,1),lift); crease=.28*st(.80,1.,np.abs(u))*np.where(last,0,1)
    return THICK*(lift*r-crease*r*t**.5)
def back(P,F,skip=None):
    P=P.copy(); a=np.degrees(np.arctan2(P[:,0],P[:,2]-ZC)); y=P[:,1]; e=np.interp(y,*EDGE); s=a/e; near=(P[:,2]>.12)&(np.abs(a)<80)&(y>-.40)&(y<.74); fade=st(1.0,.86,np.abs(s)) if False else 1-st(.86,1.0,np.abs(s)); low=1-st(.655,.70,y+.03*np.abs(a)/30); up=st(-.34,-.24,y); w=near*fade*low*up
    if skip is not None: w=w*(~skip)
    n=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); N=np.stack([np.bincount(F.ravel(),np.repeat(n[:,i],3),len(P)) for i in range(3)],1); A,deg=around(F,len(P)); N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-12)
    for _ in range(12): N=(N+(A@N)/deg[:,None])/2
    N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-12); m=w>0; h=np.zeros(len(P)); h[m]=relief(np.clip(s[m],-1,1),y[m]); P[m]+=N[m]*((h[m]-.010)*w[m])[:,None]; return P,w,h
def finer(P,F,C,want,ex=()):
    """Every edge with both ends wanted cut in half (whole triangles into four; their neighbours to match). C: a value at every corner; ex: arrays at the points."""
    E=np.stack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]],1); K=np.sort(E,2); key=K[...,0].astype(np.int64)*(1<<32)+K[...,1]; go=want[E[...,0]]&want[E[...,1]]; u,inv=np.unique(key[go],return_inverse=True); n=len(P); mid=np.full(key.shape,-1,np.int64); mid[go]=n+inv; x,y=(u>>32),(u&0xffffffff); P2=np.concatenate([P,(P[x]+P[y])/2]); ex2=[np.concatenate([e,(e[x]+e[y])/2]) for e in ex]; k=go.sum(1); Fn,Cn=[F[k==0]],[C[k==0]]; cm=(C+np.roll(C,-1,1))/2      # cm[:,i]: the middle of edge i (corner i to i+1)
    s=k==3; a,b,c=F[s].T; p,q,r=mid[s].T; A,B_,D=C[s,0],C[s,1],C[s,2]; p_,q_,r_=cm[s,0],cm[s,1],cm[s,2]
    for t,w in (((a,p,r),(A,p_,r_)),((p,b,q),(p_,B_,q_)),((r,q,c),(r_,q_,D)),((p,q,r),(p_,q_,r_))): Fn.append(np.stack(t,1)); Cn.append(np.stack(w,1))
    for i in range(3):
        s=(k==1)&go[:,i]; a,b,c=F[s][:,[i,(i+1)%3,(i+2)%3]].T; m=mid[s,i]; A,B_,D,M=C[s,i],C[s,(i+1)%3],C[s,(i+2)%3],cm[s,i]; Fn+=[np.stack([a,m,c],1),np.stack([m,b,c],1)]; Cn+=[np.stack([A,M,D],1),np.stack([M,B_,D],1)]
        s=(k==2)&~go[:,i]; a,b,c=F[s][:,[i,(i+1)%3,(i+2)%3]].T; q,r=mid[s,(i+1)%3],mid[s,(i+2)%3]; A,B_,D,Q,R=C[s,i],C[s,(i+1)%3],C[s,(i+2)%3],cm[s,(i+1)%3],cm[s,(i+2)%3]; Fn+=[np.stack([a,b,q],1),np.stack([a,q,r],1),np.stack([q,c,r],1)]; Cn+=[np.stack([A,B_,Q],1),np.stack([A,Q,R],1),np.stack([Q,D,R],1)]
    return P2,np.concatenate(Fn),np.concatenate(Cn),ex2
def flat_uv(C): return C.min((1,2))<0
def finer2(P,F,C,want,ex=(),times=2):
    """finer() a few times; want(P): which points. (Corners without a colour place keep -1.)"""
    for _ in range(times):
        none=C[...,0].min(1)<0; tag=np.concatenate([C,np.repeat(none[:,None,None],3,1)],2); P,F,tag,ex=finer(P,F,tag,want(P),ex); C=tag[...,:2].copy(); C[tag[...,2].max(1)>.5]=-1
    return P,F,C,ex
def by_rims(P):
    """Points near one of the back's rims."""
    a=np.degrees(np.arctan2(P[:,0],P[:,2]-ZC)); y=P[:,1]; s=a/np.interp(y,*EDGE); m=(P[:,2]>.12)&(np.abs(s)<1.02)&(y>-.36)&(y<.74); o=np.zeros(len(P),bool); q=np.nonzero(m)[0]; d=np.min([np.abs(rim(k,np.clip(s[q],-1,1))[0]-y[q]) for k in range(len(ROWS)-1)],0); o[q]=d<.045; return o
def by_nape(P):
    a=np.degrees(np.arctan2(P[:,0]-AX[0],P[:,1]-AX[1])); z=P[:,2]; return (np.abs(a)<27)&(z>.08)&(z<.84)&(P[:,1]>-.2)
def split(P,F,C,go,T,ex=()):
    """Edges cut at given places: go (m,3): edge i (corner i to i+1) is cut, T (m,3): where, 0..1 from corner i. Both triangles of an edge must say so."""
    E=np.stack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]],1); K=np.sort(E,2); key=K[...,0].astype(np.int64)*(1<<32)+K[...,1]; low=np.where(E[...,0]<E[...,1],T,1-T); u,first,inv=np.unique(key[go],return_index=True,return_inverse=True); n=len(P); mid=np.full(key.shape,-1,np.int64); mid[go]=n+inv; x,y=(u>>32),(u&0xffffffff); t=low[go][first]; tt=np.zeros(key.shape); tt[go]=t[inv]; s=np.where(E[...,0]<E[...,1],tt,1-tt)[...,None]; P2=np.concatenate([P,P[x]+(P[y]-P[x])*t[:,None]]); ex2=[np.concatenate([e,e[x]+(e[y]-e[x])*(t if e.ndim==1 else t[:,None])]) for e in ex]; k=go.sum(1); Fn,Cn=[F[k==0]],[C[k==0]]; cm=C+(np.roll(C,-1,1)-C)*s
    q=k==3; a,b,c=F[q].T; p,r,w=mid[q].T; A,B_,D=C[q,0],C[q,1],C[q,2]; p_,r_,w_=cm[q,0],cm[q,1],cm[q,2]
    for tr,cc in (((a,p,w),(A,p_,w_)),((p,b,r),(p_,B_,r_)),((w,r,c),(w_,r_,D)),((p,r,w),(p_,r_,w_))): Fn.append(np.stack(tr,1)); Cn.append(np.stack(cc,1))
    for i in range(3):
        q=(k==1)&go[:,i]; a,b,c=F[q][:,[i,(i+1)%3,(i+2)%3]].T; m=mid[q,i]; A,B_,D,M=C[q,i],C[q,(i+1)%3],C[q,(i+2)%3],cm[q,i]; Fn+=[np.stack([a,m,c],1),np.stack([m,b,c],1)]; Cn+=[np.stack([A,M,D],1),np.stack([M,B_,D],1)]
        q=(k==2)&~go[:,i]; a,b,c=F[q][:,[i,(i+1)%3,(i+2)%3]].T; r,w=mid[q,(i+1)%3],mid[q,(i+2)%3]; A,B_,D,R,W=C[q,i],C[q,(i+1)%3],C[q,(i+2)%3],cm[q,(i+1)%3],cm[q,(i+2)%3]; Fn+=[np.stack([a,b,r],1),np.stack([a,r,w],1),np.stack([r,c,w],1)]; Cn+=[np.stack([A,B_,R],1),np.stack([A,R,W],1),np.stack([R,D,W],1)]
    return P2,np.concatenate(Fn),np.concatenate(Cn),ex2,n
def along(P,F,C,phi,mask,ex=()):
    """The mesh with points put where phi is 0 on the edges whose ends are both in mask. Returns also phi with exact zeros there."""
    phi=np.where(np.abs(phi)<1e-6,1e-6,phi); a,b=F,np.roll(F,-1,1); go=(phi[a]>0)!=(phi[b]>0); go&=mask[a]&mask[b]; T=np.where(go,phi[a]/np.where(go,phi[a]-phi[b],1),0); P2,F2,C2,e2,n=split(P,F,C,go,T,[phi,*ex]); p=e2[0]; p[n:]=0; return P2,F2,C2,p,e2[1:]
