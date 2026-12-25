"""How much of the sky's light the face keeps, for the sheet's occlusion (the green of MetalSmooth): under the ridges, round the eyes and the beak, between the feathers of the head. In the yard the
bird stands with its back to the sun and its face has no other light than the sky's, the same from everywhere: without this the ridges, which make its face, could not be seen there. -> /tmp/b/sheet/shade.npz"""
import sys,time; sys.path[:0]=['/tmp/w6','/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved']
import numpy as np, bake as K, sheet2 as S
from scipy import ndimage as nd
from multiprocessing import Pool
FAR,RAYS=.20,160
def meshes(names):
    V,F,k=[],[],0
    for q in np.load('/tmp/b/low3.npy',allow_pickle=True):
        if q['name'] in names: V.append(q['v']); F.append(q['f']+k); k+=len(q['v'])
    return np.concatenate(V),np.concatenate(F)
def open_(a):
    p,n,seed=a; s=K.scene(*meshes(('Head','Eye','Ring','Lidup','Lidlo','Floor','Roof','Socket'))); rng=np.random.default_rng(seed); t=np.cross(n,np.where(np.abs(n[:,2:])<.9,[[0,0,1.]],[[1.,0,0]])); t=K.unit(t); b=np.cross(n,t); acc=np.zeros(len(p))
    for r in range(RAYS):
        u,w=(r+rng.random(len(p)))/RAYS,rng.random(len(p))*2*np.pi; z=np.sqrt(1-u*.97); q=np.sqrt(1-z*z); d=t*(q*np.cos(w))[:,None]+b*(q*np.sin(w))[:,None]+n*z[:,None]; h=K.cast(s,p+n*.005,d,FAR); acc+=np.where(h['primID']>=0,np.clip(1-h['tfar']/FAR,0,1)**.6,0)
    return 1-acc/RAYS
def main(n=1024):
    p=next(q for q in np.load('/tmp/b/low3.npy',allow_pickle=True) if q['name']=='Head'); f,v,nn=p['f'],p['v'],p['nn']; T,B,D=K.texels((p['uv']*[S.W,-S.H]+[0,S.H])*(n/S.BODY),n,n); on=(T>=0)&(D>-1.5); t=T[on]; b=np.clip(B[on].astype(float),0,1); b/=b.sum(1,keepdims=True); P=(v[f[t]]*b[...,None]).sum(1); N=K.unit((nn[t]*b[...,None]).sum(1)); i=np.array_split(np.arange(len(P)),16)
    with Pool(4) as pool: a=np.concatenate(pool.map(open_,[(P[c],N[c],k) for k,c in enumerate(i)],1))
    out=np.ones((n,n),np.float32); out[on]=a; w=on.astype(np.float32); out=np.where(on,nd.gaussian_filter(out*w,1.)/np.maximum(nd.gaussian_filter(w,1.),1e-4),1); j=nd.distance_transform_edt(~on,return_distances=False,return_indices=True); out=out[j[0],j[1]]; np.savez('/tmp/b/sheet/shade.npz',shade=out.astype(np.float32),on=on); return out,on
if __name__=='__main__': t=time.time(); o,on=main(); print('shade',round(time.time()-t,1),'s',np.percentile(o[on],[1,5,25,50,75]).round(2))
