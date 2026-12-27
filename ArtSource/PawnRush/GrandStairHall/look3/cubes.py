# Round pictures of the approved hall from the middle of each room, for reflections. blender -b --python cubes.py -- outdir [w spp]
import bpy, sys, json, math, os, numpy as np, time
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; out=a[0]; w,spp=(int(x) for x in (a[1:3] or (2048,96))); H=__import__('os').environ['LOOK3_WORK']; t=time.time(); os.makedirs(out,exist_ok=True)
MINE=(out,w,spp); argv=sys.argv; sys.argv=['x','--','none.png','0,3,0,0,3,9,60','16','16','1']; src=open(H+'view.py',encoding='utf8').read().split("c=bpy.data.cameras.new('v')")[0]; exec(compile(src,'view','exec')); sys.argv=argv; out,w,spp=MINE
nt=sc.world.node_tree
for n in nt.nodes:
    if n.type=='HUE_SAT': n.inputs['Saturation'].default_value=.22                       # what a polished floor saw in the picture
for o in list(bpy.data.objects):
    if o.name.startswith('Haze') or o.name.startswith('cfill'): bpy.data.objects.remove(o)
c=bpy.data.cameras.new('p'); c.type='PANO'; c.panorama_type='EQUIRECTANGULAR'; c.clip_end=2000; co=bpy.data.objects.new('p',c); sc.collection.objects.link(co); sc.camera=co; co.rotation_euler=(math.pi/2,0,0)
sc.view_settings.view_transform='Raw'; sc.view_settings.exposure=0; sc.render.use_stamp_filename=False; sc.render.resolution_x=w; sc.render.resolution_y=w//2; sc.cycles.samples=spp; r=sc.render.image_settings; r.file_format='OPEN_EXR'; r.color_mode='RGB'; r.color_depth='16'; r.exr_codec='DWAA'; r.quality=90
for i,q in enumerate(json.load(open(H+'rooms.json'))['rooms']):
    x,y,z_=q['at']; co.location=(x,z_,y); sc.render.filepath=out+'/Hall3_Room%d.exr'%i; bpy.ops.render.render(write_still=True); print('@@ room',i,'%.1f s'%(time.time()-t),flush=True)
