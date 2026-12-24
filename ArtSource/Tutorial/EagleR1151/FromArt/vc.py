"""A quick studio for meshes with a colour at every point: back sides show in blue, so that holes and inside-out pieces cannot hide."""
import sys; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import numpy as np, quick as K, tone as TN
from PIL import Image
from scipy import ndimage as nd
lin,srgb=TN.lin,TN.srgb
def vn(v,f):
    a=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); n=np.stack([np.bincount(f.ravel(),np.repeat(a[:,i],3),len(v)) for i in range(3)],1); return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
def shot(objs,eye,at,lens,size,finer=2,bg=1.0,expo=1.15,back=(40,70,220)):
    """objs: [(v,f,c 0..255,n or None)]"""
    V,F,C,N=[],[],[],[]; c0=0
    for o in objs:
        v,f,c=o[:3]; n=o[3] if len(o)>3 and o[3] is not None else vn(v,f); V.append(v); F.append(f+c0); C.append(np.broadcast_to(np.asarray(c,np.float32),(len(v),3))); N.append(n); c0+=len(v)
    V,F,C,N=np.concatenate(V),np.concatenate(F),np.concatenate(C),np.concatenate(N); eye,at=np.array(eye,float),np.array(at,float); w,h=size[0]*finer,size[1]*finer; fw=at-eye; fw/=np.linalg.norm(fw); rt=np.cross(fw,[0,0,1.]); rt/=np.linalg.norm(rt); up=np.cross(rt,fw); k=lens/36*w
    q=V-eye; z=q@fw; P=np.stack([w/2+k*(q@rt)/z,h/2-k*(q@up)/z,1/z],1); Z,T,B=np.zeros((h,w)),np.full((h,w),-1,np.int32),np.zeros((h,w,2),np.float32); K.raster(P,F,w,h,Z,T,B,True)
    s=T>=0; t=T[s]; b=B[s]; W=np.stack([b[:,0],b[:,1],1-b[:,0]-b[:,1]],1); n=(N[F[t]]*W[...,None]).sum(1); n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9); p=(V[F[t]]*W[...,None]).sum(1); col=(C[F[t]]*W[...,None]).sum(1)
    g=np.cross(V[F[t,1]]-V[F[t,0]],V[F[t,2]]-V[F[t,0]]); inside=(g*(eye-p)).sum(1)<0; col[inside]=back; n[inside]*=-1
    mx,mn=col.max(1),col.min(1); hue=(col[:,1]-col[:,2])/np.maximum(mx-mn,1); sat=(mx-mn)/np.maximum(mx,1); gold=np.clip((sat-.55)/.15,0,1)*np.clip((hue-.5)/.08,0,1)*np.clip((mx-120)/60,0,1); dark=np.clip((70-mx)/30,0,1); c=lin(col/255)
    D=np.where(s,1/np.maximum(Z,1e-9),np.nan); far=np.nanmax(D); D=np.where(s,D,far); ao=np.zeros_like(D)
    for r,a in ((3,.35),(9,.45),(26,.5)): ao+=a*np.clip((D-nd.gaussian_filter(D,r*finer/2))/.055,0,1)
    ao=np.clip(1-.5*ao,.35,1)[s]
    key=-.42*rt+.72*up-.78*fw; key/=np.linalg.norm(key); view=eye-p; view/=np.linalg.norm(view,axis=1,keepdims=True); d=np.clip(n@key*.85+.15,0,1); fill=.5+.5*(n@up); hv=key+view; hv/=np.linalg.norm(hv,axis=1,keepdims=True); sp=np.clip((n*hv).sum(1),0,1)
    out=c*((.44+.34*fill)*ao+.95*d*(.45+.55*ao))[:,None]*expo; out=out+(.035*sp**24*ao)[:,None]*(1-gold[:,None])*(1-dark[:,None])
    r=2*(n*view).sum(1,keepdims=True)*n-view; env=.25+.75*np.clip(r@up*.5+.5,0,1)**2; out=out*(1-.45*gold[:,None])+gold[:,None]*c*(.75*env*ao+1.6*sp**18*ao)[:,None]; out=out+(dark*(.9*sp**90))[:,None]
    img=np.full((h,w,3),bg); img[s]=srgb(out/(1+.18*np.maximum(out-.55,0))); img=img.reshape(size[1],finer,size[0],finer,3).mean((1,3)); return (np.clip(img,0,1)*255+.5).astype(np.uint8)
def board(objs,views,size,cols,out,**k):
    from multiprocessing import Pool
    global _o,_k; _o,_k=objs,k
    with Pool(min(4,len(views))) as p: ims=p.starmap(_one,[(v,size) for v in views])
    r=(len(ims)+cols-1)//cols; I=np.full((r*size[1],cols*size[0],3),255,np.uint8)
    for i,m in enumerate(ims): a,b=i//cols*size[1],i%cols*size[0]; I[a:a+size[1],b:b+size[0]]=m
    Image.fromarray(I).save(out,quality=88)
def _one(v,size): return shot(_o,*v,size,**_k)
