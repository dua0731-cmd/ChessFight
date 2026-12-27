# What stands in the hall, as half metre cubes of the light that leaves it: the floor's mirror looks here for what the frame does not
# show. python field.py -> out/Hall3_Field.cffield  (header: 3 x int size, 3 x float low corner, float cell; then RGBA8, x fastest;
# rgb = sqrt(light / 4), a = how much of the cube is covered)
import numpy as np, json, struct, time, sys
from PIL import Image
H=__import__('os').environ['LOOK3_WORK']; t0=time.time(); say=lambda *x: print('%5.1f'%(time.time()-t0),*x,flush=True)
z=np.load(H+'hall_mesh.npz'); J=json.load(open(H+'hall_mesh.json')); mats=J['mats']; P=z['P'].astype('f4'); M=z['M'].astype(int); LM=z['LM']; RIM=z['RIM']; LUV=z['LUV']; T=len(P); name=np.array(mats)[M]; SUN=10.5/np.pi*np.array([1,.93,.84],'f4')
vx=np.load(H+'vx_index.npy'); g=lambda k: np.load(H+'vx_%s.npy'%k).astype('f4'); C=np.zeros((T,3,3),'f4'); C[vx]=np.maximum(g('bounce')+g('first'),0)+np.clip(g('sun')[...,:1]/(10.5/np.pi),0,1)*SUN
A=J['atlas']; pic=np.load(H+'lm_bounce.npy').astype('f4')+np.load(H+'lm_first.npy').astype('f4')+np.clip(np.load(H+'lm_sun.npy').astype('f4')[...,:1]/(10.5/np.pi),0,1)*SUN
ALB={'M3_Floor':(.31,.293,.278),'M3_Under':(.42,.40,.40),'M3_Stone':(.66,.62,.55),'M3_Gold':(.95,.665,.285),'M3_Velvet':(.33,.012,.027),'M3_Polished':(.70,.68,.67),'M3_Ebony':(.035,.03,.032),'M3_Walnut':(.21,.085,.04),'M3_Banner':(.45,.05,.06),'M3_Mullion':(.72,.71,.70),'M3_Wall':(.63,.565,.47),'M3_Rib':(.78,.735,.66),'M3_Bronze':(.42,.24,.11),'M3_Statue':(.75,.73,.71),'M3_GlassStone':(.4,.5,.6),'M3_Tracery':(.70,.68,.66),'M3_Carpet':(.36,.012,.028),'M3_Iron':(.10,.10,.115),'M3_StepMarble':(.53,.505,.475),'M3_Way':(.33,.315,.295)}
alb=np.array([ALB.get(m,(.5,.5,.5)) for m in mats],'f4')[M]
alb[(name=='M3_Carpet')&(P[...,1].max(1)<-3.5)]=(.34,.25,.235)
fn=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); ar=np.linalg.norm(fn,axis=1)/2; fn/=2*ar[:,None]+1e-20
skip=np.isin(name,['M3_Pane','M3_PaneDome','M3_Outside'])|(np.isin(name,['M3_Floor','M3_Way'])&(fn[:,1]<-.5))
low=np.array([-37,-5,-15.],'f4'); cell=.5; n=np.array([148,100,352]); V=np.prod(n); k=np.nonzero(~skip&(ar>1e-8))[0]; cnt=np.clip(np.ceil(ar[k]/.012),1,4000).astype(int); r=np.random.default_rng(4)
acc=np.zeros((V,3),'f8'); w=np.zeros(V,'f8'); done=0
for part in np.array_split(np.arange(len(k)),24):
    t=np.repeat(k[part],cnt[part]); a=np.repeat(ar[k[part]]/cnt[part],cnt[part]); u=r.random((len(t),2),dtype='f4'); f=u.sum(1)>1; u[f]=1-u[f]; b=np.stack([1-u.sum(1),u[:,0],u[:,1]],1); p=(P[t]*b[...,None]).sum(1)+fn[t]*np.where(fn[t][:,1:2]>.9,-.06,.04)
    c=(C[t]*b[...,None]).sum(1); l=LM[t]; uv=(LUV[t[l]]*b[l][...,None]).sum(1); x=np.clip((uv*A).astype(int),0,A-1); c[l]=pic[x[:,1],x[:,0]]; c=c*alb[t]; em=name[t]; c=np.where((em=='M3_Lamp')[:,None],np.array([1.3,1.1,.85],'f4'),np.where((em=='M3_Flame')[:,None],np.array([1.6,1.2,.8],'f4'),c)); metal=np.isin(em,['M3_Gold','M3_Bronze']); c[metal]=np.maximum(c[metal],alb[t][metal]*.55)
    q=np.floor((p-low)/cell).astype(int); ok=((q>=0)&(q<n)).all(1); i=q[ok,0]+n[0]*(q[ok,1]+n[1]*q[ok,2]); np.add.at(w,i,a[ok]); 
    for j in range(3): acc[:,j]+=np.bincount(i,c[ok,j]*a[ok],V)
    done+=len(t)
al=np.clip(w/(cell*cell*.8),0,1); col=acc/np.maximum(w,1e-12)[:,None]; say('samples',done,'cubes with something',int((al>.02).sum()),'of',V,'mean light',col[al>.1].mean(0).round(3))
# empty cubes take their neighbours' colour, so that a cube half full does not darken when it is blended with an empty one
C3=col.reshape(n[2],n[1],n[0],3).astype('f4'); W3=al.reshape(n[2],n[1],n[0]).astype('f4'); f=np.where(W3[...,None]>.004,C3,0); m=(W3>.004).astype('f4')
for _ in range(3):
    s=np.zeros_like(f); c_=np.zeros_like(m)
    for ax in range(3):
        for d in(-1,1): s+=np.roll(f*m[...,None],d,ax); c_+=np.roll(m,d,ax)
    e=(m==0)&(c_>0); f[e]=s[e]/c_[e][:,None]; m[e]=1
out=np.concatenate([np.round(np.sqrt(np.clip(f/4,0,1))*255),np.round(W3[...,None]*255)],-1).astype('u1'); open(H+'out/Hall3_Field.cffield','wb').write(struct.pack('<3i4f',*n,*low,cell)+out.tobytes()); say('written',out.shape,'%.1f MB'%(out.nbytes/1e6))
# a look at it: a cut along the hall and one across it
v=out[...,:3].astype('f4')*(out[...,3:]/255.); side=v[:,:,60:88].max(2).transpose(1,0,2)[::-1]; Image.fromarray(np.clip(side,0,255).astype('u1')).resize((1400,392)).save(H+'field_side.png'); top=v[:,8:30].max(1)[::-1]; Image.fromarray(np.clip(top,0,255).astype('u1')).resize((592,1400)).save(H+'field_top.png')
