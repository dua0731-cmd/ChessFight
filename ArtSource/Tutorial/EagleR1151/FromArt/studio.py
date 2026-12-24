"""A plain bright studio for the raw models: neutral light, soft shade from the depth picture, white behind."""
import sys; sys.path.insert(0,'/tmp/w3')
import look as LK, numpy as np, quick as K
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd
FONT='/tmp/fonts/bhs.ttf'
def lin(c): return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def srgb(c): c=np.clip(c,0,1); return np.where(c<=.0031308,c*12.92,1.055*c**(1/2.4)-.055)
def shot(v,f,uv,n,tex,eye,at,lens,size,finer=2,key=(-.45,-.75,.62),gold=True,bg=1.0):
    eye,at=np.array(eye,float),np.array(at,float); w,h=size[0]*finer,size[1]*finer; fw=(at-eye)/np.linalg.norm(at-eye); rt=np.cross(fw,[0,0,1.]); rt/=np.linalg.norm(rt); up=np.cross(rt,fw); k=lens/36*w
    q=v-eye; z=q@fw; P=np.stack([w/2+k*(q@rt)/z,h/2-k*(q@up)/z,1/z],1); Z,T,B=np.zeros((h,w)),np.full((h,w),-1,np.int32),np.zeros((h,w,2),np.float32); K.raster(P,f,w,h,Z,T,B,False)
    s=T>=0; t=T[s]; b=B[s]; W_=np.stack([b[:,0],b[:,1],1-b[:,0]-b[:,1]],1)
    fu=f[t]; tu=(uv[fu]*W_[...,None]).sum(1); N=(n[fu]*W_[...,None]).sum(1); N/=np.linalg.norm(N,axis=1,keepdims=True); p=(v[fu]*W_[...,None]).sum(1)
    H=tex.shape[0]; x,y=np.clip(tu[:,0]*H-.5,0,H-1.001),np.clip(tu[:,1]*H-.5,0,H-1.001); x0,y0=x.astype(int),y.astype(int); ax,ay=(x-x0)[:,None],(y-y0)[:,None]
    c=((tex[y0,x0]*(1-ax)+tex[y0,x0+1]*ax)*(1-ay)+(tex[y0+1,x0]*(1-ax)+tex[y0+1,x0+1]*ax)*ay)/255.; c=lin(c)
    # shade: points that lie behind their neighbourhood get less light
    D=np.where(s,1/np.maximum(Z,1e-9),np.nan); far=np.nanmax(D); D=np.where(s,D,far); size_=np.ptp(v,axis=0).max(); ao=np.zeros_like(D)
    for r,a in ((4,.5),(10,.6),(26,.7)): g=nd.gaussian_filter(D,r*finer/2); ao+=a*np.clip((D-g)/(size_*.02),0,1)
    ao=np.clip(1-.55*ao,.25,1)[s]
    L=np.array(key,float); L=L[0]*rt-L[1]*(-fw)*-1*0+L[2]*up+(-fw)*.75; L/=np.linalg.norm(L); view=(eye-p); view/=np.linalg.norm(view,axis=1,keepdims=True)
    d=np.clip(N@L,0,1); fill=.5+.5*(N@up); hv=L+view; hv/=np.linalg.norm(hv,axis=1,keepdims=True); sp=np.clip((N*hv).sum(1),0,1)
    met=np.zeros(len(c))
    if gold: hsv_y=(c[:,0]>.35)&(c[:,1]>.16)&(c[:,2]<.35*c[:,1]); met=nd.zoom(np.zeros(1),1)[0]*0+hsv_y*.0
    col=c*((.42+.30*fill)*ao+.80*d*(.4+.6*ao))[:,None]+.05*(sp**28)[:,None]*ao[:,None]
    img=np.full((h,w,3),bg); img[s]=srgb(col); img=img.reshape(size[1],finer,size[0],finer,3).mean((1,3)); return (np.clip(img,0,1)*255+.5).astype(np.uint8)
def captioned(pics,texts,cols,out,pad=16,size=34):
    w,h=pics[0].size; F=ImageFont.truetype(FONT,size); rows=(len(pics)+cols-1)//cols; I=Image.new('RGB',(cols*w,rows*(h+size+pad*2)),'white'); d=ImageDraw.Draw(I)
    for i,(p,t) in enumerate(zip(pics,texts)): x,y=(i%cols)*w,i//cols*(h+size+pad*2); I.paste(p,(x,y)); d.text((x+w/2-d.textlength(t,font=F)/2,y+h+pad//2),t,font=F,fill=(60,35,25))
    I.save(out,quality=90)
if __name__=='__main__':
    d='/tmp/new/wing'; v,f,uv,n=LK.load(d); T=np.array([[0,0,-1.],[-1,0,0],[0,1,0]]); v=v@T.T; n=n@T.T; v-=(v.max(0)+v.min(0))/2; tex=np.asarray(Image.open(d+'/tex0.jpg').convert('RGB')).astype(np.float32)
    V=[((0,-2.9,.0),(0,0,.0),88),((0,2.9,0),(0,0,0),88),((1.25,-2.3,-.55),(.0,0,.0),86),((-.62,-1.05,-.35),(-.14,0,-.05),86)]
    ims=[Image.fromarray(shot(v,f,uv,n,tex,*q,(1100,620))) for q in V]
    captioned(ims,['앞면','뒷면','비스듬히','가까이서'],2,'/tmp/new/wing_board.jpg')
