"""every texel's place on the sculpt, the way it faces, how shut in it is, the old colours' slow drift there"""
import sys,time,numpy as np; S=sys.argv[sys.argv.index('--')+1]; sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'model_1226'); sys.dont_write_bytecode=True
import bpy; from mathutils import Vector; from mathutils.bvhtree import BVHTree
import sculpt as K, rm_paint_lib as Q; from sdf import *
N=int(sys.argv[sys.argv.index('--')+2]) if len(sys.argv)>sys.argv.index('--')+2 else 2048
t0=time.time(); log=lambda *a:print('%.0fs'%(time.time()-t0),*a,flush=True)
bpy.ops.wm.open_mainfile(filepath=S+'/work/tiger_uv.blend'); ob=bpy.data.objects['Tiger']; me=ob.data; me.calc_loop_triangles(); me.calc_tangents(uvmap='UVMap')
P=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',P); P=P.reshape(-1,3); part=np.zeros(len(me.polygons),int); me.attributes['part'].data.foreach_get('value',part)
lt=[t for t in me.loop_triangles if part[t.polygon_index]==0]; tv=np.array([t.vertices[:] for t in lt]); tl=np.array([t.loops[:] for t in lt])
def L(n,k,a): x=np.empty(len(me.loops)*k); a.foreach_get(n,x); return x.reshape(-1,k)
uv=L('uv',2,me.uv_layers['UVMap'].data)[tl]; ln=L('normal',3,me.loops)[tl]; lt_=L('tangent',3,me.loops)[tl]; sg=L('bitangent_sign',1,me.loops)[tl][:,0,0]
row,col,tri,w=Q.raster(uv,N); log('texels',len(row),'%.1f%%'%(100*len(row)/N/N))
mix=lambda a:(a[tri]*w[...,None]).sum(1)
p=mix(P[tv]); n0=mix(ln); t0_=mix(lt_)
G=K.load()
def phi(x):
    r=np.empty(len(x),np.float32)
    for i in range(0,len(x),200000): r[i:i+200000]=K.phi(G,x[i:i+200000].astype(np.float32))
    return r
def grad(x,e): g=np.stack([phi(x+e*v)-phi(x-e*v) for v in np.eye(3)],1); return g/np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-9)
n=grad(p,.004); q=p-np.clip(phi(p),-.02,.02)[:,None]*n; n=grad(q,.0035); log('on the sculpt, moved at most %.4f'%np.linalg.norm(q-p,axis=1).max())
ao=np.ones(len(q),np.float32)
for d,k in ((.010,.45),(.022,.35),(.038,.3)): ao-=1.08*k*np.clip((1-phi(q+n*d)/d-.24)/.76,0,1)     # (the field falls up to .23 short off open skin)
log('shut in',np.round(np.quantile(ao,[0,.01,.05,.5]),3))
d=np.load(S+'/work/dense.npz'); tree=BVHTree.FromPolygons(d['v'].tolist(),d['t'].tolist()); f=np.load(S+'/work/fields.npz')
at=np.empty(len(q),np.int32); fn=tree.find_nearest
for i,x in enumerate(q.tolist()): at[i]=fn(x)[2]
T=d['t'][at]; V=d['v'].astype(float); a,b,c=V[T[:,0]],V[T[:,1]],V[T[:,2]]; v0,v1,v2=b-a,c-a,q-a; s=lambda x,y:(x*y).sum(1); d00,d01,d11,d20,d21=s(v0,v0),s(v0,v1),s(v1,v1),s(v2,v0),s(v2,v1); den=np.maximum(d00*d11-d01*d01,1e-18)
y=np.clip((d11*d20-d01*d21)/den,0,1); z=np.clip((d00*d21-d01*d20)/den,0,1); x=1-y-z; log('fields')
out={k:(f[k][T[:,0]]*(x if f[k].ndim==1 else x[:,None])+f[k][T[:,1]]*(y if f[k].ndim==1 else y[:,None])+f[k][T[:,2]]*(z if f[k].ndim==1 else z[:,None])).astype(np.float32) for k in f.files}
# the texel's own size on the skin
e=np.sqrt(np.abs(np.cross(P[tv[:,1]]-P[tv[:,0]],P[tv[:,2]]-P[tv[:,0]])).__pow__(2).sum(1)); u=np.abs((uv[:,1,0]-uv[:,0,0])*(uv[:,2,1]-uv[:,0,1])-(uv[:,2,0]-uv[:,0,0])*(uv[:,1,1]-uv[:,0,1])); size=np.sqrt(e/np.maximum(u,1e-12))/N
np.savez(S+f'/work/texels_{N}.npz',row=row.astype(np.int16),col=col.astype(np.int16),q=q.astype(np.float32),n=n.astype(np.float32),n0=n0.astype(np.float32),t0=t0_.astype(np.float32),sg=sg[tri].astype(np.float32),ao=ao,size=size[tri].astype(np.float32),**out); log('saved')
