import numpy as np, openvdb as vdb
def level(v,t,lo,dims,h,band):
    """signed distance (m, clipped to +-band) of a closed mesh on a dense grid: node (i,j,k) at lo+(i,j,k)*h ; lo a multiple of h"""
    i0=np.round(np.asarray(lo)/h).astype(int); bw=band/h
    g=vdb.FloatGrid.createLevelSetFromPolygons(np.ascontiguousarray(v,dtype=np.float32),triangles=np.ascontiguousarray(t,dtype=np.uint32),transform=vdb.createLinearTransform(voxelSize=h),exBandWidth=bw,inBandWidth=bw)
    a=np.empty(dims,np.float32); g.copyToArray(a,ijk=tuple(int(x) for x in i0)); return a
def mesh(a,lo,h,iso=0.0,band=None):
    i0=np.round(np.asarray(lo)/h).astype(int); b=float(band if band is not None else np.abs(a).max())
    g=vdb.FloatGrid(b); g.transform=vdb.createLinearTransform(voxelSize=h); g.gridClass=vdb.GridClass.LEVEL_SET
    g.copyFromArray(a,ijk=tuple(int(x) for x in i0),tolerance=1e-7)
    p,t,q=g.convertToPolygons(isovalue=iso,adaptivity=0.0)
    p=np.array(p,dtype=np.float32); q=np.array(q,dtype=np.int64).reshape(-1,4); t=np.array(t,dtype=np.int64).reshape(-1,3)
    T=np.concatenate([t,q[:,[0,1,2]],q[:,[0,2,3]]]); T=T[:,::-1]       # outward for negative inside
    return p,T
def gauss(a,s,axis):
    r=int(np.ceil(3*s)); k=np.exp(-.5*(np.arange(-r,r+1)/s)**2); k/=k.sum(); k=k.astype(np.float32)
    n=a.shape[axis]; m=np.moveaxis(a,axis,0); out=np.zeros_like(m)
    for i,w in enumerate(k):
        o=i-r; lo=np.clip(np.arange(n)+o,0,n-1); out+=w*m[lo]
    return np.moveaxis(out,0,axis)
def blur(a,s):
    if s<=0: return a
    for ax in range(3): a=gauss(a,s,ax)
    return a
def grid(lo,dims,h): return [np.float32(lo[i]+h*np.arange(dims[i])).reshape([-1 if j==i else 1 for j in range(3)]) for i in range(3)]
def redist(a,lo,h,band,iso=0.0):
    p,t=mesh(a,lo,h,iso); return level(p,t,lo,a.shape,h,band)
def smin(a,b,k):
    """smooth union (polynomial, blends over k)"""
    e=np.maximum(k-np.abs(a-b),0)/k; return np.minimum(a,b)-e*e*k*.25
def smax(a,b,k): return -smin(-a,-b,k)
ease=lambda x:np.clip(x,0,1)**2*(3-2*np.clip(x,0,1))
gate=lambda x,a,b:ease((x-a)/(b-a))
def sample(a,lo,h,p):
    q=(p-np.asarray(lo))/h; i=np.floor(q).astype(int); i=np.clip(i,0,np.array(a.shape)-2); f=np.clip(q-i,0,1).astype(np.float32); out=0
    for dx in (0,1):
        for dy in (0,1):
            for dz in (0,1):
                w=(f[:,0] if dx else 1-f[:,0])*(f[:,1] if dy else 1-f[:,1])*(f[:,2] if dz else 1-f[:,2]); out=out+w*a[i[:,0]+dx,i[:,1]+dy,i[:,2]+dz]
    return out
def to_blend(items,path):
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name,p,t in items:
        me=bpy.data.meshes.new(name); me.from_pydata(p.tolist() if len(p)<1000 else p,[],t); o=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(o); me.polygons.foreach_set('use_smooth',np.ones(len(me.polygons),bool))
    bpy.ops.wm.save_as_mainfile(filepath=path)
