# quick looks at the gathered hall: blender -b --python view.py -- out.png "x,y,z,tx,ty,tz,fov;..." [w h spp] (Unity axes)
import bpy, sys, json, math, numpy as np, time
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; out=a[0]; cams=[[float(v) for v in c.split(',')] for c in a[1].split(';')]; w,h,spp=(int(x) for x in (a[2:5] or (640,360,24))); npz=a[5] if len(a)>5 else (__import__('os').environ['LOOK3_WORK']+'hall_raw.npz')
bpy.ops.wm.open_mainfile(filepath=__import__('os').environ['LOOK3_SCENE']); sc=bpy.context.scene
for o in list(bpy.data.objects):
    if o.type=='MESH': bpy.data.objects.remove(o)
z=np.load(npz); j=json.load(open(npz.replace('.npz','.json'))); P=z['P']; T=len(P); s=[0,2,1]; V=P[:,s][...,s].reshape(-1,3); N=z['N'][:,s][...,s].reshape(-1,3)
me=bpy.data.meshes.new('hall'); me.vertices.add(T*3); me.vertices.foreach_set('co',V.ravel()); me.loops.add(T*3); me.loops.foreach_set('vertex_index',np.arange(T*3,dtype='i4')); me.polygons.add(T); me.polygons.foreach_set('loop_start',np.arange(0,T*3,3,dtype='i4')); me.polygons.foreach_set('loop_total',np.full(T,3,'i4'))
g=bpy.data.materials.new('ghost'); g.use_nodes=True; g.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.33,.315,.295,1)
for n in j['mats']: me.materials.append(bpy.data.materials.get({'M3_PaneDome':'M3_Pane'}.get(n,n)) or g)
low=bpy.data.materials.new('low carpet'); low.use_nodes=True; low.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.34,.25,.235,1); me.materials.append(low); MI=z['M'].astype('i4').copy(); MI[(MI==j['mats'].index('M3_Carpet'))&(P[...,1].max(1)<-3.5)]=len(j['mats']); me.polygons.foreach_set('material_index',MI); u=me.uv_layers.new(name='UVMap'); u.data.foreach_set('uv',z['UV'][:,s].astype('f4').ravel()); me.update(calc_edges=True); me.polygons.foreach_set('use_smooth',np.ones(T,'?')); me.normals_split_custom_set(N.astype('f4')); o=bpy.data.objects.new('hall',me); sc.collection.objects.link(o)

p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices()
for d in p.devices: d.use=d.type=='OPTIX'
sc.cycles.device='GPU'; sc.cycles.samples=spp; sc.cycles.use_denoising=True; sc.cycles.denoiser='OPTIX'; sc.render.use_persistent_data=True; sc.render.resolution_x=w; sc.render.resolution_y=h; sc.render.resolution_percentage=100
c=bpy.data.cameras.new('v'); co=bpy.data.objects.new('v',c); sc.collection.objects.link(co); sc.camera=co; c.sensor_fit='VERTICAL'; c.clip_end=2000
for i,q in enumerate(cams):
    co.location=(q[0],q[2],q[1]); co.rotation_euler=(Vector((q[3],q[5],q[4]))-co.location).to_track_quat('-Z','Y').to_euler(); c.angle=math.radians(q[6]); sc.render.filepath=out.replace('.png','_%d.png'%i); bpy.ops.render.render(write_still=True)
print('@@ ok',T)
