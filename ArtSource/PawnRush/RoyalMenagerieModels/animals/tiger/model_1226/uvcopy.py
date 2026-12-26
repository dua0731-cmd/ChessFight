"""the layout made by uv.py laid on tiger_mesh.blend again (same skin, only the mouth's faces cut to triangles)"""
import bpy,sys,os,numpy as np; S=sys.argv[sys.argv.index('--')+1]; sys.path.insert(0,__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'); sys.dont_write_bytecode=True
import rm_anim_lib as L
W=S+'/work/'
if not os.path.exists(W+'uvmap.npz'):
    bpy.ops.wm.open_mainfile(filepath=W+'tiger_uv.blend'); me=bpy.data.objects['Tiger'].data; part=np.zeros(len(me.polygons),int); me.attributes['part'].data.foreach_get('value',part); u=me.uv_layers['UVMap'].data
    fs=[p for p in me.polygons if part[p.index]==0]; np.savez(W+'uvmap.npz',v=np.array([p.vertices[:] for p in fs]),uv=np.array([[u[l].uv[:] for l in p.loop_indices] for p in fs]))
z=np.load(W+'uvmap.npz'); OP=np.load(W+'uvmap_pos.npy'); from mathutils.kdtree import KDTree; OT=OP[z['v']]; Oc=OT.mean(1); kd=KDTree(len(Oc)); [kd.insert(c,i) for i,c in enumerate(Oc)]; kd.balance()
bpy.ops.wm.open_mainfile(filepath=W+'tiger_mesh.blend'); ob=bpy.data.objects['Tiger']; me=ob.data; part=np.zeros(len(me.polygons),int); me.attributes['part'].data.foreach_get('value',part)
cn=[np.array(x.vector) for x in me.corner_normals]
u=(me.uv_layers.get('UVMap') or me.uv_layers.new(name='UVMap')).data; miss=0
for p in me.polygons:
    if part[p.index]==0:
        c=np.array([me.vertices[v].co[:] for v in p.vertices]); best=None
        for _,i,r in kd.find_n(c.mean(0),6):
            k=[np.linalg.norm(OT[i]-x,axis=1) for x in c]; e=max(min(x) for x in k)
            if best is None or e<best[0]: best=(e,i,[int(np.argmin(x)) for x in k])
        if best[0]>.0045 or len(set(best[2]))<3: miss+=1
        for l,q in zip(p.loop_indices,best[2]): u[l].uv=z['uv'][best[1]][q]
L.palette_uvs(me,part,half_width=.35); print('skin faces without a layout',miss,'sizes',np.unique([len(p.vertices) for p in me.polygons],return_counts=True),'tris',len(me.polygons),[a.name for a in me.attributes if a.name[0]!='.'],'normals moved',max(np.abs(np.array(x.vector)-y).max() for x,y in zip(me.corner_normals,cn)))
bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=W+'tiger_uv.blend')
