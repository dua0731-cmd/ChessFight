"""The wing's half of the sheet: its normals out of the fine heights. -> /tmp/b/sheet/wing.npz (colour as made, normal in the light mesh's tangent frame)"""
import sys,time; sys.path[:0]=['/tmp/w3','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import numpy as np, made as MD, real as R
from bake import texels, tangents, unit
from scipy import ndimage as nd
t0=time.time(); size=2048; M=R.Maps(); P=MD.parts(M); d=MD.pack(P,size); w=np.load('/tmp/new/wing_made.npz'); v,f,uv,nn,part=w['v'],w['f'],w['uv'].copy(),w['nn'],w['part']; print('parts',len(P),'scale',round(d,3),round(time.time()-t0,1))
hi=np.zeros((size,size,3),np.float32); has=np.zeros((size,size),bool)
for p in P:
    for s in (0,1):
        yy,xx,a,b=MD.spots(p,s,d,size); z=MD.look(p,s,a,b,M,d)[1]; z=nd.gaussian_filter(z,1.1); q=p.way(np.stack([a,b,z if s==0 else -z],-1)); gx=np.gradient(q,axis=1); gy=np.gradient(q,axis=0); n=np.cross(gx,gy); n=unit(n); up=n[...,2]*(1 if s==0 else -1); n*=np.where(np.median(up)<0,-1,1); hi[yy,xx]=n; has[yy,xx]=True
print('heights',round(time.time()-t0,1))
T,B,D=texels(uv*size,size,size); y,x=np.nonzero(T>=0); t=T[y,x]; b=np.clip(B[y,x].astype(float),-.6,1.6); b/=b.sum(1,keepdims=True); uvu=np.stack([uv[...,0],1-uv[...,1]],-1); tg,sg=tangents(v,f,uvu,nn); Nr=(nn[t]*b[...,None]).sum(1); Tr=(tg[t]*b[...,None]).sum(1); Br=np.cross(Nr,Tr)*sg[t,0][:,None]; h=hi[y,x].astype(float)
# (at the very rim the height picture ends: there the light mesh's own rounding counts)
flat=(h*unit(Nr)).sum(1); steep=np.abs(unit(Nr)[:,2]); k=(np.clip((flat-.70)/.22,0,1)*np.clip((steep-.62)/.25,0,1))[:,None]; h=unit(h*k+unit(Nr)*(1-k)); n=unit(np.stack([(h*Tr).sum(1),(h*Br).sum(1),(h*Nr).sum(1)],1)); N=np.zeros((size,size,3),np.float32)+[0,0,1.]; N[y,x]=n; print('texels',len(t),'turned from the light mesh, degrees',np.percentile(np.degrees(np.arccos(np.clip(n[:,2],-1,1))),[50,90,99]).round(1),'bitangent sign',np.unique(sg,return_counts=True)); np.savez('/tmp/b/sheet/wing.npz',N=N.astype(np.float16),C=w['C'],on=T>=0,D=D.astype(np.float16)); print('done',round(time.time()-t0,1))
