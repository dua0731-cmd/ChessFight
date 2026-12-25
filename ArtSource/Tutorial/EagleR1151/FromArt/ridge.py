"""The ridge over the eye: how much each point of the head's skin goes with its three bones (inner, middle, outer), left side; ridge(v, f, sg) -> three columns.
On the ridge itself the shares are given by how far along the ridge a point lies; from there they fade over the skin round it as heat would (so the forehead bulges instead of tearing), down to nothing at the beak, the cheek, the side and the crown."""
import sys; import where
import numpy as np, body1
from bodyset import st
from face_lines import eye, OPEN
from scipy.sparse import coo_matrix, diags
from scipy.sparse.linalg import splu
LIP=np.array([(.040,-.893,.672),(.070,-.889,.664),(.104,-.888,.666),(.142,-.874,.683),(.200,-.829,.716),(.250,-.783,.750),(.279,-.731,.759),(.310,-.653,.766),(.322,-.580,.757),(.332,-.500,.760)])      # the ridge's edge
ALONG=np.r_[0,np.cumsum(np.linalg.norm(np.diff(LIP,axis=0),axis=1))]
CREASE=np.array([(.050,.655),(.086,.655),(.104,.640),(.118,.655),(.143,.676),(.179,.697),(.207,.711),(.240,.712),(.264,.714),(.297,.722),(.322,.722),(.345,.730)])         # its foot, seen from ahead
def on_lip(p):
    """How far along the edge the nearest place of it lies, and how far away that is."""
    a,b=LIP[:-1],LIP[1:]; d=b-a; t=np.clip(((p[:,None]-a)*d).sum(2)/(d*d).sum(1),0,1); q=a+d*t[...,None]; r=np.linalg.norm(p[:,None]-q,axis=2); i=r.argmin(1); k=np.arange(len(p)); return ALONG[i]+t[k,i]*(ALONG[i+1]-ALONG[i]),r[k,i],q[k,i]
def laplace(v,f):
    I,J,W=[],[],[]
    for i in range(3):
        a,b,c=f[:,i],f[:,(i+1)%3],f[:,(i+2)%3]; x,y=v[a]-v[c],v[b]-v[c]; w=(x*y).sum(1)/np.maximum(np.linalg.norm(np.cross(x,y),axis=1),1e-9)/2; w=np.clip(w,.02,20.); I+=[a,b]; J+=[b,a]; W+=[w,w]
    A=coo_matrix((np.concatenate(W),(np.concatenate(I),np.concatenate(J))),(len(v),len(v))).tocsr(); return diags(np.asarray(A.sum(1)).ravel())-A
MARK=(.075,.215,.345)                   # along the edge: the inner bone, the middle, the outer
def split(s):
    a,b,c=MARK; i=1-st(a,b,s); o=st(b,c,s); return np.stack([i,1-i-o,o],1)
def shares(v,f,gold,UPTO=.17,SOFT=1.):
    """gold: which points belong to the beak. Returns (n, 6): inner, middle, outer of the left side, then of the right."""
    n=len(v); L=laplace(v,f); known=np.zeros(n,bool); val=np.zeros((n,6)); own=np.zeros(n)
    for c,sg in ((0,1),(3,-1)):
        p=v*[sg,1,1]; s,r,q=on_lip(p); x,z=p[:,0],p[:,2]; foot=np.interp(x,*CREASE.T); up=z-foot
        # the ridge itself: from its foot over the edge to a little up its front
        front=(p[:,1]<-.555)&(x>.095)&(x<.345); ridge=front&(up>-.004)&((r<.055)|((z<q[:,2]+.030)&(r<.09))); known|=ridge; val[ridge,c:c+3]=split(s[ridge]); own[ridge]=1
        print('ridge points',sg,ridge.sum())
        # still: under the eye and beside it, and far over the ridge
        still=((x>.0)&(up<-.012)&(z<q[:,2]))|((x>0)&(r>UPTO)&(z>.60)); still&=~ridge; known|=still&(x>0)
    known|=gold; val[gold]=0; back=v[:,1]>-.42; known|=back; val[back]=0
    for l in body1.loops(f):
        if len(l)>40: continue
        sg=np.sign(v[l].mean(0)[0]); c=0 if sg>0 else 3; p=v[l]*[sg,1,1]; s,r,q=on_lip(p); e,nn,_=eye(1); h=p-e; circle=np.abs(np.linalg.norm(h-(h@nn)[:,None]*nn,axis=1)-OPEN)<2e-3; k=np.where(circle,np.where(p[:,0]>.18,st(.655,.712,p[:,2]),st(.622,.660,p[:,2])),1.); val[l]=0; val[l,c:c+3]=split(s)*k[:,None]; known[l]=True
    return spread(L,known,val),known
def spread(L,known,val):
    """What is known at some points spread over the rest as heat would."""
    free=~known; val=val.copy(); val[free]=splu(L[free][:,free].tocsc()).solve(-L[free][:,known]@val[known]); return np.clip(val,0,1)
def corners(p,LONG=.13,WIDE=.10):
    """How much each point goes with the mouth's two corners (left, right): the mouth's line bends down or up over its rear half, the beak and the cheek round it with it."""
    v,f=p['v'],p['f']; n=len(v); val=np.zeros((n,2)); known=np.zeros(n,bool); up,lo=v[p['upper']],p['lower']; m=len(up); near=np.full((n,2),9.)
    for c,way in ((0,np.arange(m)),(1,np.arange(m)[::-1])):
        if (up[way[0],0]>0)!=(c==0): way=way[::-1]
        d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(up[way],axis=0),axis=1))]; k=1-st(.0,LONG,d)
        for ids in (p['upper'][way],lo[way]): val[ids,c]=k; known[ids]=True
        q=up[way][d<LONG]; near[:,c]=np.linalg.norm(v[:,None]-q[None],axis=2).min(1)
    known|=near.min(1)>WIDE; return spread(laplace(v,f),known,val)
def raised(v,f,nn,share,joints,brow=24.,lift=-.010,most=.8):
    """The fold between the ridge's inner end and the beak, which is drawn out flat as that end goes up. Bones turn normals only as they turn themselves, so the skin would show as a dark streaky patch:
    its corners' normals are set for the raised ridge (at rest the fold is too narrow for that to show). Returns them, and how far each point belongs to what is drawn out (0..1: compose.py paints it plain)."""
    a=np.radians(brow); nn=nn.copy(); drawn=np.zeros(len(v)); side=lambda p: np.stack([np.linalg.norm(p[f[:,i]]-p[f[:,(i+1)%3]],axis=1) for i in range(3)],1)
    for c,sg in ((0,1),(3,-1)):
        A=np.array([[np.cos(a),0,sg*np.sin(a)],[0,1,0],[-sg*np.sin(a),0,np.cos(a)]]); J=np.asarray(joints)*[sg,1,1]; w=share[:,c:c+3].sum(1); q=v+w[:,None]*((v-J)@A.T+J+[0,0,lift]-v); M=np.eye(3)[None]*(1-w)[:,None,None]+A[None]*w[:,None,None]
        g=np.cross(q[f[:,1]]-q[f[:,0]],q[f[:,2]]-q[f[:,0]]); N=np.zeros_like(v); [np.add.at(N,f[:,i],g) for i in range(3)]; N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-12); want=np.einsum('pji,pj->pi',M,N); want/=np.linalg.norm(want,axis=1,keepdims=True)
        x=v[:,0]*sg; at=(1-st(.125,.165,x))*st(.04,.06,x)*(v[:,1]<-.76)*(1-st(.685,.71,v[:,2]))*st(.612,.632,v[:,2])*(w>.02); t=want[f]; off=1-(t*nn).sum(2); k=most*at[f]*st(.02,.25,off); nn+=(t-nn)*k[...,None]; nn/=np.linalg.norm(nn,axis=2,keepdims=True)
        # how much longer the skin gets round each point, most of its triangles' sides
        long=np.zeros(len(v)); r=(side(q)/side(v)).max(1); [np.maximum.at(long,f[:,i],r) for i in range(3)]; drawn=np.maximum(drawn,st(1.25,1.9,long)*(1-st(.118,.145,x))*st(.055,.070,x)*(v[:,1]<-.76)*(1-st(.655,.672,v[:,2])))
        print('fold by the beak',sg,'normals set in',(k>.05).any(1).sum(),'triangles, drawn out',(drawn*(x>0)>.5).sum(),'points')
    return nn,drawn
