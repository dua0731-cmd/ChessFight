"""the old paint read onto the dense skin and evened along it: where cream meets orange, the slow drift of each colour"""
import sys,time,os,numpy as np; S=sys.argv[sys.argv.index('--')+1]; sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226'); sys.dont_write_bytecode=True
import bpy; from mathutils import Vector; from mathutils.bvhtree import BVHTree
t0=time.time(); log=lambda *a:print('%.0fs'%(time.time()-t0),*a,flush=True)
D=__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'; OLDTEX=__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'textures/before_1226_'
def load(path):
    im=bpy.data.images.load(path); im.alpha_mode='CHANNEL_PACKED'; a=np.empty(len(im.pixels),np.float32); im.pixels.foreach_get(a); return a.reshape(im.size[1],im.size[0],im.channels)
def bil(px,uv):
    h,w=px.shape[:2]; x,y=uv[:,0]*w-.5,uv[:,1]*h-.5; i,j=np.floor(x).astype(int),np.floor(y).astype(int); fx,fy=(x-i)[:,None],(y-j)[:,None]; at=lambda a,b:px[np.clip(b,0,h-1),np.clip(a,0,w-1)]
    return (at(i,j)*(1-fx)+at(i+1,j)*fx)*(1-fy)+(at(i,j+1)*(1-fx)+at(i+1,j+1)*fx)*fy
z=np.load(S+'/low.npz',allow_pickle=True); d=np.load(S+'/work/dense.npz'); V=d['v'].astype(float); T=d['t']
P=z['v']; t=z['t']; UV=z['uv']; tp=z['tp']; log(P.shape,t.shape,UV.shape,tp.shape)
k=z['part'][tp]==0; t=t[k]; UV=UV[k]
tree=BVHTree.FromPolygons([tuple(x) for x in P],[tuple(int(i) for i in x) for x in t])
fn=np.cross(P[t[:,1]]-P[t[:,0]],P[t[:,2]]-P[t[:,0]]); fn/=np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-12)
vn=np.zeros_like(V); n=np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]])
for c in range(3): vn+=np.stack([np.bincount(T[:,c],n[:,i],len(V)) for i in range(3)],1)
vn/=np.maximum(np.linalg.norm(vn,axis=1,keepdims=True),1e-12)
face=np.zeros(len(V),int); far=np.zeros(len(V)); near=np.zeros_like(V)
for i in range(len(V)):
    c,_,f,q=tree.find_nearest(Vector(V[i]))
    if fn[f]@vn[i]<.1:
        b=[x for x in tree.find_nearest_range(Vector(V[i]),q+.04) if fn[x[2]]@vn[i]>.3]
        if b: c,_,f,q=min(b,key=lambda x:x[3])
    face[i]=f; far[i]=q; near[i]=c
a,b,c=P[t[face,0]],P[t[face,1]],P[t[face,2]]; v0,v1,v2=b-a,c-a,near-a; s=lambda x,y:(x*y).sum(1); d00,d01,d11,d20,d21=s(v0,v0),s(v0,v1),s(v1,v1),s(v2,v0),s(v2,v1); den=np.maximum(d00*d11-d01*d01,1e-18)
y=(d11*d20-d01*d21)/den; w=(d00*d21-d01*d20)/den; uv=UV[face,0]*(1-y-w)[:,None]+UV[face,1]*y[:,None]+UV[face,2]*w[:,None]
A=load(OLDTEX+'RM_A_Tiger_Albedo.png'); C=bil(A,uv); rough=1-C[:,3]; C=C[:,:3]; log('old paint read; nearest median %.4f'%np.median(far))
np.savez(S+'/work/fields0.npz',C=C,rough=rough,far=far,vn=vn)
