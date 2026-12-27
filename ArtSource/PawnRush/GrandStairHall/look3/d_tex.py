# Seamless textures from the approved recipes (mats.py). python d_tex.py
# Every noise here wraps round a tile; its spread is matched to Blender's 3D noise so the recipes' numbers keep their meaning.
import numpy as np, time
from PIL import Image
OUT=(__import__('os').environ['LOOK3_WORK']+'tex/'); t0=time.time()
def spread3():                                                   # mean square of Blender's Perlin noise (improved gradients, .982)
    g=np.linspace(0,1,24,endpoint=False)+1/48; x=np.stack(np.meshgrid(g,g,g,indexing='ij'),-1); f=x*x*x*(x*(x*6-15)+10); v=0
    for i in range(8):
        c=np.array([i&1,i>>1&1,i>>2&1]); w=np.prod(np.where(c==1,f,1-f),-1); v=v+w*w*(2/3)*((x-c)**2).sum(-1)
    return .982*np.sqrt(v.mean())
def spread2():
    g=np.linspace(0,1,64,endpoint=False)+1/128; x=np.stack(np.meshgrid(g,g,indexing='ij'),-1); f=x*x*x*(x*(x*6-15)+10); v=0
    for i in range(4):
        c=np.array([i&1,i>>1&1]); w=np.prod(np.where(c==1,f,1-f),-1); v=v+w*w*.5*((x-c)**2).sum(-1)
    return np.sqrt(v.mean())
K=spread3()/spread2()
def perlin(u,v,nx,ny,seed):
    r=np.random.default_rng(seed); a=r.random((ny,nx))*2*np.pi; gx,gy=np.cos(a).astype('f4'),np.sin(a).astype('f4'); x,y=u*nx,v*ny; ix,iy=np.floor(x).astype('i4'),np.floor(y).astype('i4'); fx,fy=(x-ix).astype('f4'),(y-iy).astype('f4'); sx,sy=[t*t*t*(t*(t*6-15)+10) for t in(fx,fy)]
    def c(dx,dy): jx,jy=(ix+dx)%nx,(iy+dy)%ny; return gx[jy,jx]*(fx-dx)+gy[jy,jx]*(fy-dy)
    a0=c(0,0); b0=a0+(c(1,0)-a0)*sx; a1=c(0,1); b1=a1+(c(1,1)-a1)*sx; return (b0+(b1-b0)*sy)*K
def noise(u,v,nx,ny,det=4,rough=.5,dist=0.,seed=0):
    """Blender's normalised fBm, 0..1 around .5; nx, ny = features along the tile (whole numbers)"""
    if dist: du,dv=perlin(u,v,nx,ny,seed+901)*dist/nx,perlin(u,v,nx,ny,seed+902)*dist/ny; u,v=u+du,v+dv
    s=0; a=1.; m=0; f=1
    for o in range(int(det)+1): s=s+a*perlin(u,v,nx*f,ny*f,seed*37+o); m+=a; a*=rough; f*=2
    return .5+.5*s/m
def mr(x,a,b,c=0.,d=1.): t=np.clip((x-a)/(b-a),0,1); t=t*t*(3-2*t); return c+(d-c)*t
def grid(w,h): return np.meshgrid((np.arange(w)+.5)/w,(np.arange(h)+.5)/h)
def cells(u,v,nx,ny,seed):                                        # distance to the nearest point, in cells
    r=np.random.default_rng(seed); px,py=r.random((ny,nx)),r.random((ny,nx)); x,y=u*nx,v*ny; ix,iy=np.floor(x).astype(int),np.floor(y).astype(int); d=np.full(u.shape,9.,'f4')
    for a in(-1,0,1):
        for b in(-1,0,1): jx,jy=ix+a,iy+b; d=np.minimum(d,np.hypot(jx+px[jy%ny,jx%nx]-x,jy+py[jy%ny,jx%nx]-y))
    return d
def save(n,a): Image.fromarray(np.round(np.clip(a,0,1)*255).astype(np.uint8)).save(OUT+n)
srgb=lambda c: np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,1e-9)**(1/2.4)-.055)

# ---- marble: R cool cloud, G veins, B warm tint, A roughness blot. One tile = 6 m where the recipe's scale is 1
L=6.; n=2048; u,v=grid(n,n)
def bands(ax,ay,spacing,width,gate,wob,seed):
    q=lambda f: max(1,round(f/spacing*L)); w=(noise(u,v,q(.5),q(.5),2,.5,seed=seed)-.5)*1.25*spacing*wob+(noise(u,v,q(1.9),q(1.9),2,.5,seed=seed+1)-.5)*.26*spacing*wob+(noise(u,v,q(7),q(7),2,.5,seed=seed+2)-.5)*.03*spacing*wob
    ph=ax*u+ay*v+w/spacing; d=np.abs(ph-np.floor(ph)-.5)*spacing; g=mr(noise(u,v,q(.42),q(.42),2,.45,seed=seed+3)+(noise(u,v,2,2,1,.5,seed=seed+4)-.5)*.5,*gate)
    wd=.0012+g*(.35+noise(u,v,q(1.6),q(1.6),2,.5,seed=seed+5))*width; core=mr(d,0,wd,1,0); soft=mr(d,0,wd*5,1,0); return (core*.62+soft*.38)*np.minimum(g*2,1),mr(d,0,.22*spacing,1,0)*g
v1,h1=bands(3,4,1.02,.021,(.34,.60),1.,11); v2,h2=bands(8,2,.714,.0070,(.48,.66),.8,23)
s_,t_=u+v,v-u                                                     # clouds are drawn out along one diagonal; whole-number shear keeps the tile
cloud=mr(noise(s_,t_,1,5,4,.55,.6,seed=31),.36,.70); warm=mr(noise(s_,t_,2,5,3,.5,seed=37),.60,.76); blot=mr(noise(u,v,3,3,4,.6,seed=41),.34,.68)
R=np.clip(.46*cloud+.42*h1*(1-.46*cloud),0,1); G=np.clip(v1*.66+v2*.40,0,1); A=np.clip(.62*blot+.38*np.clip((noise(u,v,8,8,5,.6,seed=43)-.5)*1.6+.5,0,1),0,1)
save('Hall3_Marble.png',np.stack([R/.70,G,warm,A],-1)); print('%5.1f marble cloud %.3f vein %.3f warm %.3f blot %.3f'%(time.time()-t0,R.mean(),G.mean(),warm.mean(),A.mean()))
# ---- the floor's gentle waves: slopes of the recipe's height, 40 times as strong, one tile = 5 m
m=512; a,b=grid(m,m); h=(noise(a,b,4,4,2,.5,seed=51)+.16*noise(a,b,16,16,2,.5,seed=52))*.055*.10; dx=(np.roll(h,-1,1)-np.roll(h,1,1))/(2*5./m); dy=(np.roll(h,-1,0)-np.roll(h,1,0))/(2*5./m); print('waves: slope rms %.5f max %.5f'%(np.hypot(dx,dy).std(),np.hypot(dx,dy).max()))
save('Hall3_Waves.png',np.stack([dx*40+.5,dy*40+.5,np.full_like(dx,1.)],-1))
# ---- walnut: along the grain 3.64 m (u), across .727 m (v); A = roughness
W,H=2048,1024; u,v=grid(W,H); wx=(noise(u,v,3,2,3,.5,seed=61)-.5)*.16; v=v+wx/.727
g=noise(u,v,2,8,6,.58,.35,seed=62); f=noise(u,v,8,51,4,.6,seed=63); x=g*.82+f*.18
st=np.array([.30,.46,.60,.76]); co=np.array([(.085,.030,.0115),(.185,.066,.0245),(.285,.110,.042),(.390,.168,.070)]); c=np.stack([np.interp(x,st,co[:,k]) for k in range(3)],-1)
po=mr(noise(u,v,33,109,2,.5,seed=64),.61,.72); c=c+(np.array([.025,.010,.005])-c)*(po*.55)[...,None]; r=.40+.36*(noise(u,v,10,2,5,.6,seed=65)-.45)+.15*po
save('Hall3_Walnut.png',np.concatenate([srgb(c),r[...,None]],-1)); print('%5.1f walnut mean'%(time.time()-t0),c.mean((0,1)).round(3),'rough %.2f'%r.mean())
# ---- carpet pile: 1 m; A = height of the pile
n=1024; u,v=grid(n,n); lay=mr(noise(u,v,2,2,4,.6,.9,seed=71),.36,.64); step=mr(noise(u,v,3,3,3,.5,seed=72),.44,.60); lean=lay*.6+step*.4; clump=cells(u,v,38,38,73); tuft=cells(u,v,88,88,74); fib=noise(u,v,190,190,1,.7,seed=75)
col,hi,lo=[np.array(k) for k in((.56,.017,.040),(.86,.085,.110),(.27,.007,.018))]; mix=lambda c,to,k: c+(to-c)*k[...,None]
c=mix(np.broadcast_to(col,(n,n,3)),hi,lean*.42); c=mix(c,lo,(1-lean)*.35); c=mix(c,lo,mr(tuft,.10,.62)*.62); c=mix(c,hi,mr(fib,.52,.80)*.30); h=np.clip(1-(tuft*.62+clump*.38)+(fib-.5)*.5,0,1)
save('Hall3_Carpet.png',np.concatenate([srgb(c),h[...,None]],-1)); print('%5.1f carpet mean'%(time.time()-t0),c.mean((0,1)).round(3),'lean %.2f'%lean.mean())
