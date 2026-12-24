"""The new bird as it stands in the art, beside the present one in the same stance, in one plain bright studio."""
import sys, time; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151']
import numpy as np, quick as K, tone as TN
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd
FONT='/tmp/fonts/bhs.ttf'; lin,srgb=TN.lin,TN.srgb
PX=1.645/676                                    # metres a pixel of the bird's page
def page_to_bird(q):
    """The wing's (spread) page -> metres on the standing bird: x its left, y back, z up from the ground."""
    k,th,tx,ty=np.load('/tmp/w3/reg.npy'); c,s=np.cos(th)*k,np.sin(th)*k; X,Y=c*q[:,0]-s*q[:,1]+tx,s*q[:,0]+c*q[:,1]+ty
    k2,t2,ux,uy=np.load('/tmp/w3/reg2.npy'); c,s=np.cos(t2)/k2,np.sin(t2)/k2; dx,dy=X-ux,Y-uy; bx,by=c*dx+s*dy,-s*dx+c*dy
    return np.stack([(bx-1023.5)*PX,-q[:,2]*PX*k/k2,(1361-by)*PX],1)
def corners(v,f,u,n,tex): return v[f].reshape(-1,3),u.reshape(-1,2),n.reshape(-1,3),tex
def new_bird(depth=-.16,body=True,wings=True):
    out=[]
    if body:
        z=np.load('/tmp/new/body_v.npz'); g=1.645/.98120; v=z['v']*g; v[:,2]-=v[:,2].min(); f=z['f']; t=Image.open('/tmp/new/body/tex0.jpg').convert('RGB'); T=np.asarray(t).astype(np.float32); T=np.concatenate([TN.body(T[i:i+512]).astype(np.float32) for i in range(0,T.shape[0],512)])
        out.append((v,f,z['uv'][f],z['n'][f],T))
    if wings:
        w=np.load('/tmp/new/wing_made.npz'); p=page_to_bird(w['v']); p[:,1]+=depth; f=w['f']; n=np.stack([w['nn'][...,0],-w['nn'][...,2],-w['nn'][...,1]],-1); C=w['C'].astype(np.float32); out.append((p,f[:,::-1],w['uv'][:,::-1],n[:,::-1],C)); m=np.array([-1.,1,1]); out.append((p*m,f,w['uv'],n*m,C))
    return out
def old_bird(twist=52,nose=-34,raise_=0,sweep=0,neck=30):
    import bpy_free as PC
    return PC.stand(twist,nose,raise_,sweep,neck)
def shot(objs,eye,at,lens,size,finer=2,bg=1.0,floor=True,expo=1.18):
    V=np.concatenate([o[0] for o in objs]); F=[]; U=np.concatenate([o[2] for o in objs]); N=np.concatenate([o[3] for o in objs]); ob=np.concatenate([np.full(len(o[1]),i) for i,o in enumerate(objs)]); c=0
    for o in objs: F.append(o[1]+c); c+=len(o[0])
    F=np.concatenate(F); eye,at=np.array(eye,float),np.array(at,float); w,h=size[0]*finer,size[1]*finer; fw=at-eye; fw/=np.linalg.norm(fw); rt=np.cross(fw,[0,0,1.]); rt/=np.linalg.norm(rt); up=np.cross(rt,fw); k=lens/36*w
    q=V-eye; z=q@fw; P=np.stack([w/2+k*(q@rt)/z,h/2-k*(q@up)/z,1/z],1); Z,T,B=np.zeros((h,w)),np.full((h,w),-1,np.int32),np.zeros((h,w,2),np.float32); K.raster(P,F,w,h,Z,T,B,False)
    s=T>=0; t=T[s]; b=B[s]; W=np.stack([b[:,0],b[:,1],1-b[:,0]-b[:,1]],1); tu=(U[t]*W[...,None]).sum(1); n=(N[t]*W[...,None]).sum(1); n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9); p=(V[F[t]]*W[...,None]).sum(1); col=np.zeros((len(t),3))
    for i,o in enumerate(objs):
        m=ob[t]==i; X=o[4]; H=X.shape[0]; x,y=np.clip(tu[m,0]*H-.5,0,H-1.001),np.clip(tu[m,1]*H-.5,0,H-1.001); x0,y0=x.astype(int),y.astype(int); ax,ay=(x-x0)[:,None],(y-y0)[:,None]; col[m]=(X[y0,x0]*(1-ax)+X[y0,x0+1]*ax)*(1-ay)+(X[y0+1,x0]*(1-ax)+X[y0+1,x0+1]*ax)*ay
    mx,mn=col.max(1),col.min(1); hue=(col[:,1]-col[:,2])/np.maximum(mx-mn,1); sat=(mx-mn)/np.maximum(mx,1); gold=np.clip((sat-.55)/.15,0,1)*np.clip((hue-.5)/.08,0,1)*np.clip((mx-120)/60,0,1); dark=np.clip((70-mx)/30,0,1); c=lin(col/255)
    D=np.where(s,1/np.maximum(Z,1e-9),np.nan); far=np.nanmax(D); D=np.where(s,D,far); ao=np.zeros_like(D)
    for r,a in ((3,.35),(9,.45),(26,.5)): ao+=a*np.clip((D-nd.gaussian_filter(D,r*finer/2))/.045,0,1)
    ao=np.clip(1-.5*ao,.35,1)[s]
    key=-.42*rt+.72*up-.78*fw; key/=np.linalg.norm(key); view=eye-p; view/=np.linalg.norm(view,axis=1,keepdims=True); d=np.clip(n@key*.85+.15,0,1); fill=.5+.5*(n@up); hv=key+view; hv/=np.linalg.norm(hv,axis=1,keepdims=True); sp=np.clip((n*hv).sum(1),0,1)
    out=c*((.44+.34*fill)*ao+.95*d*(.45+.55*ao))[:,None]*expo; out=out+(.035*sp**24*ao)[:,None]*(1-gold[:,None])*(1-dark[:,None])
    r=2*(n*view).sum(1,keepdims=True)*n-view; env=.25+.75*np.clip(r@up*.5+.5,0,1)**2; out=out*(1-.45*gold[:,None])+gold[:,None]*c*(.75*env*ao+1.6*sp**18*ao)[:,None]; out=out+(dark*(.9*sp**90))[:,None]
    img=np.full((h,w,3),bg); 
    if floor:
        # a soft shadow on the ground
        yy,xx=np.mgrid[0:h:4,0:w:4]; ray=fw+((xx-w/2)/k)[...,None]*rt-((yy-h/2)/k)[...,None]*up; tz=-eye[2]/np.minimum(ray[...,2],-1e-6); g=eye+ray*tz[...,None]; H,xe,ye=np.histogram2d(V[:,0],V[:,1],bins=120,range=[[-2.4,2.4],[-2.4,2.4]]); A=nd.gaussian_filter((H>0).astype(float),5)*.30; gx,gy=(g[...,0]+2.4)/4.8*120,(g[...,1]+2.4)/4.8*120; sh=nd.map_coordinates(A,[gx,gy],order=1,mode='constant')*(ray[...,2]<0)*(tz<40); feet=V[V[:,2]<.05]
        H,_,_=np.histogram2d(feet[:,0],feet[:,1],bins=240,range=[[-2.4,2.4],[-2.4,2.4]]); A=nd.gaussian_filter((H>0).astype(float),3)*.5; sh=sh+nd.map_coordinates(A,[gx*2,gy*2],order=1,mode='constant')*(ray[...,2]<0)*(tz<40); sh=np.kron(sh,np.ones((4,4)))[:h,:w]; img*=(1-np.clip(sh,0,.55))[...,None]
    img[s]=srgb(out/(1+.18*np.maximum(out-.55,0))); img=img.reshape(size[1],finer,size[0],finer,3).mean((1,3)); return (np.clip(img,0,1)*255+.5).astype(np.uint8)
VIEW=dict(front=((0,-9.2,1.05),(0,0,.83),86),q=((3.9,-7.6,1.9),(.02,0,.80),80),back=((-3.3,7.6,2.6),(0,0,.82),80),side=((9,-.2,1.2),(0,0,.82),88),face=((.9,-3.6,1.55),(0,-.2,1.25),92),shoulder=((1.9,-3.2,2.1),(.35,0,1.05),88),shoulderb=((1.7,3.2,2.0),(.35,0,1.0),88))
if __name__=='__main__':
    t=time.time(); o=new_bird(depth=float(sys.argv[1]) if len(sys.argv)>1 else -.16); print(round(time.time()-t,1)); ims=[Image.fromarray(shot(o,*VIEW[k],(1000,620))) for k in ('front','q','back','shoulder','shoulderb','side')]
    I=Image.new('RGB',(2000,1860)); [I.paste(m,((i%2)*1000,i//2*620)) for i,m in enumerate(ims)]; I.save('/tmp/new/together.jpg',quality=88); print(round(time.time()-t,1))
