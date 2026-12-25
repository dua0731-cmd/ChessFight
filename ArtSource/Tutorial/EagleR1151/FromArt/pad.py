"""The ridge over the eye swollen into a thick pad that presses on the eye (the displeased face, dy 12-24: "두툼한 눈썹뼈"): two shapes the game blends in, Pad_L and Pad_R.
The bones cannot do this: they shift the skin but leave its normals, so a ridge pushed out would still be lit as if it lay flat. shapes(v, f, tag, nn) -> {'L': (shift, turn), 'R': ...}, a point's shift and its
normal's change, both at rest. Over the edge a band of the skin goes out, most in its middle, its lower half also down over the eye and its upper half up, so that it ends in a groove against the forehead."""
import sys; import where
import numpy as np, ridge
from scipy.interpolate import PchipInterpolator as Curve
from scipy.sparse import coo_matrix
ALONG=np.array([.055,.085,.12,.16,.20,.26,.33,.40,.45,.49])                 # places along the ridge's edge, from the beak outwards (m)
HIGH=np.array([.030,.046,.062,.080,.094,.104,.106,.098,.080,.060])          # how far over the edge the pad reaches there
FULL=np.array([0.,.45,.80,.95,1.,1.,1.,1.,.85,0.])                          # how much of its thickness it has there
FOOT,THICK,SPREAD,STEEP,EVEN=.026,.080,.80,.55,2                            # how far under the edge it starts; its thickness; how far its halves go apart; how steep it rises; rounds of evening out
SKIN=('Head','RingL','RingR')                                               # the parts it moves
def normals(v,f):
    """Every point's normal, each triangle counted by its angle there."""
    g=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); g/=np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-14); N=np.zeros_like(v)
    for i in range(3):
        a,b=v[f[:,(i+1)%3]]-v[f[:,i]],v[f[:,(i+2)%3]]-v[f[:,i]]; w=np.arccos(np.clip((a*b).sum(1)/np.maximum(np.linalg.norm(a,axis=1)*np.linalg.norm(b,axis=1),1e-14),-1,1)); np.add.at(N,f[:,i],g*w[:,None])
    return N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-12)
def turned(a,b,n):
    """n turned the way a turns to b (rows of unit length)."""
    c=np.cross(a,b); d=(a*b).sum(-1,keepdims=True); return n*d+np.cross(c,n)+c*(c*n).sum(-1,keepdims=True)/np.maximum(1+d,1e-6)
def side(p,n,skin):
    """Where each point lies by the left ridge: along its edge, over (+) or under it, and the skin's own directions there (out of it, up over it), evened out along the edge."""
    s,r,q=ridge.on_lip(p); near=skin&(p[:,0]>.02)&(p[:,1]<-.42)&(r<.16); over=np.where(p[:,2]>=q[:,2],1.,-1.); g=np.linspace(0,ridge.ALONG[-1],40)
    top=near&(over>0)&(r>.015)&(r<.10); k=np.exp(-((g[:,None]-s[top][None])/.035)**2); out=k@n[top]/k.sum(1,keepdims=True); out/=np.linalg.norm(out,axis=1,keepdims=True)
    edge=np.stack([np.interp(g,ridge.ALONG,ridge.LIP[:,c]) for c in range(3)],1); d=np.exp(-((g[:,None]-g[None])/.05)**2)@np.gradient(edge,axis=0); up=np.cross(out,d); up/=np.linalg.norm(up,axis=1,keepdims=True); up*=np.sign(up[:,2:])
    at=lambda a: np.stack([np.interp(s,g,a[:,c]) for c in range(3)],1); return s,r*over,near,at(out),at(up)
def shapes(v,f,tag,tags,nn):
    _,one,back=np.unique(np.round(v/1e-5).astype(np.int64),axis=0,return_index=True,return_inverse=True); back=back.ravel(); w,g=v[one],back[f]          # (points at one place, along the sheet's seams, move as one)
    mine=np.isin(tag,[list(tags).index(n) for n in SKIN]); skin=np.zeros(len(w),bool); skin[g[mine].ravel()]=True; n=normals(w,g[mine]); before=normals(w,g); res={}
    e=np.concatenate([g[:,[0,1]],g[:,[1,2]],g[:,[2,0]]]); e=np.unique(np.sort(e,1),axis=0); e=e[skin[e].all(1)]; A=coo_matrix((np.ones(2*len(e)),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(len(w),)*2).tocsr(); many=np.maximum(np.asarray(A.sum(1)),1)
    for name,sg in (('L',1),('R',-1)):
        s,u,near,out,up=side(w*[sg,1,1],n*[sg,1,1],skin); at=np.clip(s,ALONG[0],ALONG[-1]); high=Curve(ALONG,HIGH)(at); full=np.where(at==s,np.clip(Curve(ALONG,FULL)(at),0,1),0)*near; half=(high+FOOT)/2; t=np.clip((u-(high-FOOT)/2)/half,-1,1); b=1-t*t
        D=(out*(THICK*b**STEEP)[:,None]+up*(SPREAD*half*t*b)[:,None])*full[:,None]*[sg,1,1]; free=(np.linalg.norm(D,axis=1)>1e-6)|(near&(u>.02)&(s>.05)&(s<.5))
        for _ in range(EVEN): D=np.where(free[:,None],(D+A@D/many)/2,D)
        after=normals(w+D,g); hit=(np.linalg.norm(after-before,axis=1)>1e-4)[g]; k=turned(before[g][hit],after[g][hit],nn[hit])-nn[hit]; T=np.zeros_like(v); c=np.zeros(len(v)); np.add.at(T,f[hit],k); np.add.at(c,f[hit],1); T/=np.maximum(c,1)[:,None]
        res[name]=(D[back],T); print(f'pad {name}: {(np.linalg.norm(D,axis=1)>1e-5).sum()} places, at most {np.linalg.norm(D,axis=1).max()*1000:.0f} mm, a corner off its own turn by at most {np.degrees(np.linalg.norm(T[f[hit]]-k,axis=1).max()):.1f} degrees')
    return res
