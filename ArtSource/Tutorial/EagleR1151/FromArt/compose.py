"""The three pictures of the sheet: BaseColor, Normal, MetalSmooth (metal in red, how much of the sky's light gets there in green, smoothness in alpha). -> /tmp/b/sheet/TU_EagleCarved_*.png"""
import sys,time; sys.path[:0]=['/tmp/w6','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import numpy as np, sheet2 as S, tone as TN
from PIL import Image
from scipy import ndimage as nd
from bodyset import st
lin,srgb=TN.lin,TN.srgb
DULL=.72                     # how much of the shine is taken from the wood that looks down or lies between the legs: the sky's glint there read as a grey stain
FEATHER,GOLD=.376,.60        # smoothness
METAL,RING=.45,.48           # how much of a metal the beak and the claws are, and the collar with its medal: whole metal has no colour but what it mirrors, and in the yard that is dark green hills
DEEP,FOLD,ROOT=2.2,.52,.55  # how strongly the head's crevices keep the sky's light out (a power of shade.py's); how much gets to the fold drawn out by a raised ridge, and at least to the crevice over the beak
def mix(a,b,t): return np.asarray(a,float)*(1-t[...,None])+np.asarray(b,float)*t[...,None]
def halve(a,m):
    """Halves of the size, only the texels that count."""
    h,w=m.shape; q=lambda x:x.reshape(h//2,2,w//2,2,*x.shape[2:]); k=q(m.astype(np.float32)); s=k.sum((1,3)); s1=np.maximum(s,1e-6); 
    if a.ndim==3: return (q(a)*k[...,None]).sum((1,3))/s1[...,None],s>0
    return (q(a)*k).sum((1,3))/s1,s>0
def on_sheet(name,w,n):
    """Numbers at a part's points (points x columns), drawn on the body's sheet (n x n) wherever a triangle's first is not nothing."""
    import bake as K; p=next(q for q in np.load('/tmp/b/low3.npy',allow_pickle=True) if q['name']==name); f=p['f']; on=(w[f][...,0]>0).any(1); f,uv=f[on],p['uv'][on]; T,B,D=K.texels((uv*[S.W,-S.H]+[0,S.H])*(n/S.BODY),n,n); m=(T>=0)&(D>-1.5); q=np.clip(B[m],0,1); q/=np.maximum(q.sum(1,keepdims=True),1e-6); out=np.zeros((n,n,w.shape[1]),np.float32); out[m]=(w[f[T[m]]]*q[...,None]).sum(1); return out
def beak_root(n):
    """The crevice between the beak's root and the forehead: how much a texel lies in it (0..1), and how far it goes with the ridges (0: the beak, which never moves). The generator left a ragged brown stain there,
    which the raised ridges draw out to a finger's breadth and more; so the gold ends along the edge of what does not move."""
    p=next(q for q in np.load('/tmp/b/low3.npy',allow_pickle=True) if q['name']=='Head'); v=p['v']; x,y,z=np.abs(v[:,0]),v[:,1],v[:,2]; near=(1-st(.085,.112,x))*(1-st(-.83,-.80,y))*st(-.985,-.95,y)*st(.625,.645,z)*(1-st(.735,.76,z)); a=on_sheet('Head',np.stack([near,np.load('/tmp/b/drawn.npz')['share']],1),n); return a[...,0],a[...,1]
def hems(n):
    """Where the feathers' hem over the legs and the legs' tops lie on the body's sheet: the light mesh parts them along its own edges, not along the colours."""
    import bake as K; p=next(q for q in np.load('/tmp/b/low3.npy',allow_pickle=True) if q['name']=='Torso'); f=p['f']; a=p['v'][f].mean(1); gold=(np.load('/tmp/b/high2.npz')['labt'][p['old']]==3)[f].sum(1)>=2; out=[]
    for on in ((~gold)&(a[:,2]<-.50)&(np.abs(a[:,0])>.10)&(np.abs(a[:,1])<.25),gold&(a[:,2]>-.68)): T,_,D=K.texels((p['uv'][on]*[S.W,-S.H]+[0,S.H])*(n/S.BODY),n,n); out.append((D>-1.)&(T>=0))
    return out
def crotch(n):
    """How much a texel lies in the fold between the belly and the legs (0..1): the generator saw nothing there and left dents and stains."""
    import bake as K; p=next(q for q in np.load('/tmp/b/low3.npy',allow_pickle=True) if q['name']=='Torso'); f,v=p['f'],p['v']; x,y,z=np.abs(v[:,0]),v[:,1],v[:,2]; w=st(-.31,-.25,y+.10*st(.05,.13,x))*(1-st(.32,.42,y))*(1-st(.33,.39,x))*(1-st(-.40,-.35,z))*(1-st(-.56,-.60,z)*st(.17,.20,x)); w=np.where((np.load('/tmp/b/high2.npz')['labt'][p['old']]==3),0,w)
    T,B,D=K.texels((p['uv']*[S.W,-S.H]+[0,S.H])*(n/S.BODY),n,n); on=(T>=0)&(D>-1.5); out=np.zeros((n,n),np.float32); q=np.clip(B[on],0,1); out[on]=(w[f[T[on]]]*q).sum(1)/np.maximum(q.sum(1),1e-6); return out
def below(n):
    """How much a texel of the body's skin looks down (0..1), on the light mesh; softened."""
    import bake as K; out=np.zeros((n,n),np.float32); on=np.zeros((n,n),np.float32)
    for p in np.load('/tmp/b/low3.npy',allow_pickle=True):
        if p['name']!='Torso': continue
        T,B,D=K.texels((p['uv']*[S.W,-S.H]+[0,S.H])*(n/S.BODY),n,n); m=(T>=0)&(D>-1.5); q=np.clip(B[m],0,1); w=st(.05,.75,-p['nn'][...,2]); out[m]=(w[T[m]]*q).sum(1)/np.maximum(q.sum(1),1e-6); on[m]=1
    a=nd.gaussian_filter(on,3.); return np.clip(np.where(on>0,np.maximum(nd.gaussian_filter(out*on,3.)/np.maximum(a,1e-3),.9*crotch(n)),0),0,1)
def fold(n):
    """How much a texel belongs to the skin that a raised ridge draws out between its inner end and the beak (0..1): plain there, or a dark streaky patch would show."""
    return on_sheet('Head',np.load('/tmp/b/drawn.npz')['fold'][:,None],n)[...,0]
def opened(n):
    """How much of the sky's light gets to each texel of the body's sheet: the head's by shade.py, the rest all of it (its own crevices are in the colours)."""
    d=np.load('/tmp/b/sheet/shade.npz'); a=np.asarray(Image.fromarray(d['shade']).resize((n,n),Image.BILINEAR)); on=np.asarray(Image.fromarray(d['on'].astype(np.uint8)*255).resize((n,n),Image.BILINEAR))>100; w=fold(n); a=np.where(on,np.clip(a,0,1)**DEEP,1.); a=a*(1-w)+FOLD*w; w,far=beak_root(n); w=w*st(.0,.03,far); return a*(1-w)+np.maximum(a,ROOT)*w
def quiet(N,m):
    """The small bumps the generator leaves on smooth wood taken out, the feathers' edges kept: what is finer than a dozen texels counts only where it is strong."""
    w=m.astype(np.float32); g=lambda a,s: nd.gaussian_filter(a*w,s)/np.maximum(nd.gaussian_filter(w,s),1e-4); out=N.copy(); low=[g(N[...,i],7.) for i in (0,1)]; hi=[N[...,i]-low[i] for i in (0,1)]; a=np.sqrt(g(hi[0]**2+hi[1]**2,3.)); k=st(.07,.20,a)
    for i in (0,1): out[...,i]=low[i]+hi[i]*k
    return np.where(m[...,None],out,N)
def body():
    d=np.load('/tmp/b/sheet/raw.npz'); C,N,sky,got,kind=(d[k].astype(np.float32) if k!='kind' else d[k] for k in ('C','N','sky','got','kind')); m=got>-1.5
    c=TN.body(C); t=np.clip((c[...,2]/np.maximum(c[...,1],1)-.82)/.08,0,1)[...,None]*(C[...,:1]>120); c=c*(1-t)+np.minimum(TN.gain(C,TN.CREAM_NOW,TN.CREAM),[255,200,158])*t; cream=TN.kinds(C)[2]; gold=TN.kinds(C)[1]; ring=kind>=4; gold=np.where(ring,1.,np.where(kind==3,0.,gold)); occ=np.clip(1-sky,0,1); mo=np.load('/tmp/b/sheet/more.npz')['more']; mo=np.asarray(Image.fromarray(mo).resize((len(m),len(m)),Image.BILINEAR)); occ=np.clip(occ-1.15*mo,0,1); N=quiet(N,m)
    # the crevice between the beak's root and the forehead: gold up to one even line, feathers from there
    q,far=beak_root(len(m)); br=np.clip(TN.kinds(C)[0]*1.6,0,1)*q*(1-st(.01,.03,far)); up=q*st(.012,.05,far)*(1-st(.20,.34,far)); c=c*(1-br[...,None])+np.array(TN.GOLD)*[.93,.90,.8]*br[...,None]; c=c*(1-up[...,None])+np.array(TN.CREAM)*up[...,None]; gold=np.maximum(gold,br)*(1-up); occ=occ*(1-.75*q); N=N*(1-up[...,None])+np.array([0,0,1.])*up[...,None]
    hem,shaft=hems(len(m)); w=(np.clip(gold*4,0,1)*(hem&~shaft))[...,None]; c=c*(1-w)+np.array(TN.WOOD)*[.44,.40,.40]*w; gold=gold*(1-w[...,0]); w=(np.clip((1-gold)*4,0,1)*shaft)[...,None]; c=c*(1-w)+np.array(TN.GOLD)*[.80,.72,.6]*w; gold=np.maximum(gold,w[...,0])
    w=crotch(len(m)); near=(w>.01)&m; a=nd.gaussian_filter(near.astype(np.float32),14.); g=lambda x: nd.gaussian_filter(x*near,14.)/np.maximum(a,1e-3); w=np.where(near,w,0)*.93
    for A in (c,N): A[...]=np.stack([A[...,i]*(1-w)+g(A[...,i])*w for i in range(3)],-1)
    occ=occ*(1-w)+g(occ)*w*.8
    w=fold(len(m)); c=c*(1-w[...,None])+np.array(TN.CREAM)*[.93,.90,.86]*w[...,None]; N=N*(1-w[...,None])+np.array([0,0,1.])*w[...,None]; gold=gold*(1-w); occ=occ*(1-w)
    # what lies in the crevices darker and warmer, never grey
    k=np.clip(occ*1.55-.10,0,1)[...,None]; L=lin(c/255); L=np.maximum(L,1e-5)**(1+.55*k)*(1-.32*k); c=srgb(np.clip(L,0,1))*255
    if len(m)>S.BODY: (c,_),(N,_),(ring,_),(gold,m2)=halve(c,m),halve(N,m),halve(ring.astype(np.float32),m),halve(gold,m); m=m2
    n=N/np.maximum(np.linalg.norm(N,axis=2,keepdims=True),1e-6); i=nd.distance_transform_edt(~m,return_distances=False,return_indices=True); c,n,gold,ring=c[i[0],i[1]],n[i[0],i[1]],gold[i[0],i[1]],ring[i[0],i[1]]; far=nd.distance_transform_edt(~m)>12; n[far]=(0,0,1); return c,n,np.clip(gold,0,1),np.clip(ring,0,1)
def put(C,N,M,name,col,metal,smooth,open_=1.):
    """open_: how much of the sky's light gets there, a number or a function of the place as the colour is."""
    x0,y0,x1,y1=S.PLACES[name]; h,w=y1-y0,x1-x0; t=np.linspace(0,1,h)[:,None]*np.ones(w); s=np.linspace(0,1,w)[None]*np.ones((h,1)); C[y0:y1,x0:x1]=np.clip(np.broadcast_to(col(t,s),(h,w,3)),0,1)*255; N[y0-1:y1+2,x0-2:x1+2]=(0,0,1); M[y0:y1,x0:x1]=np.stack(np.broadcast_arrays(metal,smooth(t,s) if callable(smooth) else smooth*np.ones((h,w)),open_(t,s) if callable(open_) else open_),-1)
    for A in (C,M): A[y0-1:y0,x0:x1]=A[y0,x0:x1]; A[y1:min(y1+3,2048),x0:x1]=A[y1-1,x0:x1]; A[y0-1:y1+3,x0-3:x0]=A[y0-1:y1+3,x0:x0+1]; A[y0-1:y1+3,x1:x1+3]=A[y0-1:y1+3,x1-1:x1]        # (not further up: the lowest charts of the skin end just above the band)
def eye(t,s):
    """As the art has it: a black pupil in a dark brown disc, amber round it, a dark line at its edge, one small white light over the pupil."""
    x0,y0,x1,y1=S.PLACES['eye']; w,h=x1-x0,y1-y0; x=(s*(w-1)-2)/(w-5)*2-1; y=1-(t*(h-1)-2)/(h-5)*2; r=np.hypot(x,y); W=np.array(S.WIDE); a=np.interp(r,W[:,1],W[:,0]); up=y/np.maximum(r,1e-6)
    amber=mix((.955,.60,.085),(.80,.40,.035),st(-.1,1.,up)*st(20,34,a)); amber=mix(amber,(1.,.72,.20),st(20.5,23,a)*(1-st(23,31,a))*st(.2,-.9,-up*-1)*.75) if False else amber; glow=np.clip(-up,0,1)*st(21,24,a)*(1-st(26,36,a)); amber=mix(amber,(1.,.74,.22),glow*.8); amber=mix(amber,(.50,.21,.03),st(31,43,a)*.85); amber=mix(amber,(.30,.12,.02),st(43,56,a)); disc=mix((.215,.085,.03),(.115,.045,.018),st(.6,-.8,up)*.0+st(-.2,1.,up)); c=mix(disc,amber,st(19.9,21.1,a)); c=mix((.030,.016,.012),c,st(10.3,11.9,a)); gx,gy=-x*0+x,y; g=np.hypot(x-LIGHT[0],y-LIGHT[1]); return mix(c,(1.,1.,1.),1-st(LIGHT[2]-.012,LIGHT[2]+.012,g))
LIGHT=(.060,.140,.082)        # the light's place on the eye's picture (the left eye: + is to the bird's left) and its size
def main():
    C=np.zeros((S.H,S.W,3),np.float32); N=np.zeros((S.H,S.W,3),np.float32)+[0,0,1.]; M=np.zeros((S.H,S.W,3),np.float32); M[...,2]=1; c,n,g,ring=body(); C[:,:S.BODY],N[:,:S.BODY]=c,n; M[:,:S.BODY,0]=g*(METAL*(1-ring)+RING*ring); M[:,:S.BODY,2]=opened(S.BODY); M[:,:S.BODY,1]=FEATHER*(1-DULL*below(S.BODY)*(1-g))+(GOLD-FEATHER)*g
    C[S.BAND+3:,:S.BODY]=TN.CREAM; N[S.BAND+3:,:S.BODY]=(0,0,1); M[S.BAND+3:,:S.BODY]=(0,FEATHER,1); b,nn,m=C[:,:S.BODY],N[:,:S.BODY],M[:,:S.BODY]; cream=np.array(TN.CREAM)/255
    put(b,nn,m,'eye',eye,0.,.80)
    put(b,nn,m,'lid',lambda t,s: mix((.20,.095,.035),mix(cream*[.86,.80,.72],cream*[1.,.985,.96],st(.10,.55,t)),st(.045,.085,t)),0.,.40,lambda t,s: 1-.62*st(.0,.62,t))      # (darker the nearer to the ridge it comes from under)
    put(b,nn,m,'ring',lambda t,s: mix((.19,.085,.03),(.05,.022,.010),st(.3,.9,t)),0.,.35)
    put(b,nn,m,'mouth',lambda t,s: mix((.60,.135,.085),(.13,.018,.014),st(.02,.85,t)),0.,.45)
    put(b,nn,m,'tongue',lambda t,s: mix((.88,.36,.28),(.55,.12,.09),st(.35,1.,t))*(1-.16*np.exp(-((s-1.)/.05)**2))[...,None],0.,.55)
    put(b,nn,m,'lip',lambda t,s: mix(np.array(TN.GOLD)/255,np.array(TN.GOLD)/255*[.72,.62,.5],t),METAL,GOLD)
    put(b,nn,m,'ball',lambda t,s: np.broadcast_to(np.array(TN.WOOD)/255,(*t.shape,3)),0.,FEATHER); put(b,nn,m,'hidden',lambda t,s: np.broadcast_to(np.array(TN.WOOD)/255*.5,(*t.shape,3)),0.,.3)
    w=np.load('/tmp/b/sheet/wing.npz'); wc,wn,on=w['C'].astype(np.float32),w['N'].astype(np.float32),w['on']; i=nd.distance_transform_edt(~on,return_distances=False,return_indices=True); far=nd.distance_transform_edt(~on)>10; wn=wn[i[0],i[1]]; wn[far]=(0,0,1); C[:,S.BODY:],N[:,S.BODY:]=wc,wn; M[:,S.BODY:]=(0,FEATHER,1)
    n8=np.clip((N/np.maximum(np.linalg.norm(N,axis=2,keepdims=True),1e-6)*.5+.5)*255+.5,0,255).astype(np.uint8); c8=np.clip(C+.5,0,255).astype(np.uint8); m8=np.zeros((S.H,S.W,4),np.uint8); m8[...,0]=np.clip(M[...,0]*255+.5,0,255); m8[...,1]=np.clip(M[...,2]*255+.5,0,255); m8[...,3]=np.clip(M[...,1]*255+.5,0,255)
    for name,a in (('BaseColor',c8),('Normal',n8),('MetalSmooth',m8)): Image.fromarray(a).save(f'/tmp/b/sheet/TU_EagleCarved_{name}.png',compress_level=3)
if __name__=='__main__': t=time.time(); main(); print('sheet',round(time.time()-t,1))
