# blender -b --factory-startup --python near.py -- <fbx> <outdir> <texdir/ with RM_A_Tiger_*.png> <views|all> <kinds: tex,clay,wire,flat> [w h]
import warnings; warnings.filterwarnings('ignore')
import bpy, sys, os, math, numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; fbx,out,T,views,kinds=a[:5]; w,h=(int(a[5]),int(a[6])) if len(a)>6 else (1200,840)
bpy.ops.wm.read_factory_settings(use_empty=True)
if '.blend:' in fbx:
    f,n=fbx.rsplit(':',1); bpy.ops.wm.open_mainfile(filepath=f)
    for o in list(bpy.data.objects):
        if o.name!=n: bpy.data.objects.remove(o)
    bpy.data.objects[n].hide_render=False; bpy.data.objects[n].hide_set(False)
    for p in bpy.data.objects[n].data.polygons: p.use_smooth=True
else: bpy.ops.import_scene.fbx(filepath=fbx,use_anim=False)
ms=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in bpy.context.scene.objects:
    if o.type=='ARMATURE': o.data.pose_position='REST'
bpy.context.view_layer.update()
print('TRIS',sum(len(p.vertices)-2 for o in ms for p in o.data.polygons),'V',sum(len(o.data.vertices) for o in ms))
bs=lambda m: next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
def mat(name,tex=True,normal=True,flat=False,colour=(.55,.55,.55,1)):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; b=bs(m); b.inputs['Roughness'].default_value=.88 if tex else .6
    if tex:
        t=nt.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(T+'RM_A_Tiger_Albedo.png',check_existing=True); t.image.alpha_mode='CHANNEL_PACKED'
        if flat:
            e=nt.nodes.new('ShaderNodeEmission'); nt.links.new(t.outputs[0],e.inputs[0]); o=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL'); nt.links.new(e.outputs[0],o.inputs[0]); return m
        nt.links.new(t.outputs[0],b.inputs['Base Color'])
    else: b.inputs['Base Color'].default_value=colour
    if normal:
        q=nt.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(T+'RM_A_Tiger_Normal.png',check_existing=True); q.image.colorspace_settings.name='Non-Color'
        nm=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(q.outputs[0],nm.inputs['Color']); nt.links.new(nm.outputs[0],b.inputs['Normal'])
    return m
MK={'tex':lambda:mat('tex'),'clay':lambda:mat('clay',False,False),'claynm':lambda:mat('claynm',False,True),'flat':lambda:mat('flat',flat=True),'wire':lambda:mat('wirebase',False,False,colour=(.75,.75,.75,1))}; M={k:MK[k]() for k in kinds.split(',')}
SC=bpy.context.scene
for e in ('BLENDER_EEVEE','BLENDER_EEVEE_NEXT'):
    try: SC.render.engine=e; break
    except TypeError: pass
SC.eevee.taa_render_samples=12
SC.render.resolution_x,SC.render.resolution_y=w,h; SC.view_settings.view_transform='Standard'
wd=bpy.data.worlds.new('w'); SC.world=wd; wd.use_nodes=True; next(n for n in wd.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.42,.46,.52,1)
def sun(rx,rz,e):
    d=bpy.data.lights.new('s','SUN'); d.energy=e; o=bpy.data.objects.new('s',d); o.rotation_euler=(math.radians(rx),0,math.radians(rz)); SC.collection.objects.link(o)
HEADLIGHT=os.environ.get('HEADLIGHT')
if not HEADLIGHT: sun(50,35,2.6); sun(65,-140,.8)
else: hl=bpy.data.objects.new('hl',bpy.data.lights.new('hl','SUN')); hl.data.energy=2.8; hl.data.use_shadow=HEADLIGHT=='2'; SC.collection.objects.link(hl)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); SC.collection.objects.link(cam); SC.camera=cam; cam.data.lens=60; cam.data.clip_end=200; cam.data.clip_start=.02
# name: target, yaw (0 front, + its left/+x), pitch, dist (60 mm lens: frame width ~0.6*dist)
V={'cht':((.05,-1.25,1.0),5,-8,.9),'chtl':((.05,-1.25,1.0),50,-5,.9),'chtr':((.0,-1.25,1.0),-45,-5,.9),'nkl':((.33,-1.15,1.15),50,5,.9),'lockr':((-.33,-1.25,1.5),-60,20,.8),'lockl':((.33,-1.25,1.5),60,20,.8),'browr':((-.13,-1.55,1.5),-55,10,.6),'hockb':((-.3,.95,.55),170,5,.9),'hockl':((.3,.95,.55),190,5,.9),'pawhr2':((-.3,.75,.12),-15,45,.7),'pawhl2':((.3,.75,.12),15,45,.7),'face':((0,-1.55,1.35),12,6,2.0),'face_r':((0,-1.55,1.35),-35,6,2.0),'face_l':((0,-1.5,1.35),45,6,2.0),'headside_l':((0,-1.4,1.35),90,3,2.1),'headside_r':((0,-1.4,1.35),-90,3,2.1),
 'eyes':((0,-1.6,1.48),10,8,1.0),'nose':((0,-1.75,1.28),14,4,.75),'nose_r':((0,-1.75,1.28),-30,4,.75),'mouth_l':((.1,-1.6,1.2),65,0,.8),'mouth_r':((-.1,-1.6,1.2),-65,0,.8),'ruff_l':((.2,-1.3,1.3),60,5,1.2),'ruff_r':((-.2,-1.3,1.3),-60,5,1.2),
 'ear':((0,-1.25,1.68),20,15,1.4),'earback':((0,-1.2,1.65),160,25,1.5),'chin':((0,-1.4,1.1),0,-30,1.7),'chest':((0,-1.0,.95),0,-5,2.6),'chest_r':((-.2,-.95,1.05),-70,0,2.4),'chest_l':((.2,-.95,1.05),70,0,2.4),
 'flank_l':((0,0,1.1),90,5,3.6),'flank_r':((0,0,1.1),-90,5,3.6),'back':((0,.2,1.4),90,80,4.2),'rump':((0,1.1,1.1),165,20,2.8),'tail':((0,1.9,1.15),120,25,2.6),'tailend':((0,2.25,1.15),140,20,1.2),
 'legf_l':((.3,-.75,.5),70,5,1.9),'legf_r':((-.3,-.75,.5),-70,5,1.9),'legfin':((0,-.75,.45),0,3,2.2),'legh_l':((.3,.85,.6),80,5,2.2),'legh_r':((-.3,.85,.6),-80,5,2.2),'legh_back':((0,1.1,.5),175,5,2.6),'belly':((0,.1,.75),60,-35,3.0),
 'paw_fl':((.3,-.95,.12),25,25,.95),'paw_fr':((-.3,-.7,.12),-25,25,.95),'paw_hl':((.3,.8,.12),25,25,.95),'paw_hr':((-.3,.8,.12),-25,25,.95),'paw_hrb':((-.3,1.0,.12),-150,20,1.0),'paw_hlb':((.3,1.0,.12),150,20,1.0)}
os.makedirs(out,exist_ok=True)
want=list(V) if views=='all' else views.split(',')
me0=[(o,[s.material for s in o.material_slots]) for o in ms]
for kind in kinds.split(','):
    for o in ms:
        if not o.data.materials: o.data.materials.append(M[kind])
        for s in o.material_slots: s.material=M[kind]
    extra=[]
    if kind=='wire':
        blk=bpy.data.materials.new('k'); blk.use_nodes=True; bs(blk).inputs['Base Color'].default_value=(.02,.02,.02,1)
        for o in ms:
            c=o.copy(); c.data=o.data.copy(); SC.collection.objects.link(c); c.modifiers.clear(); c.data.materials.clear(); c.data.materials.append(blk); wm=c.modifiers.new('w','WIREFRAME'); wm.thickness=.0016; extra.append(c)
    for n in want:
        t,yaw,pit,d=V[n]; T3=Vector(t); y,p=math.radians(yaw),math.radians(pit); dr=Vector((math.sin(y)*math.cos(p),-math.cos(y)*math.cos(p),math.sin(p)))
        cam.location=T3+dr*d; cam.rotation_euler=(-dr).to_track_quat('-Z','Y').to_euler(); 
        if HEADLIGHT:
            from mathutils import Matrix
            hl.rotation_euler=(cam.rotation_euler.to_matrix()@Matrix.Rotation(math.radians(-38),3,'X')@Matrix.Rotation(math.radians(-32),3,'Y')).to_euler()
        SC.render.filepath=f'{out}/{n}_{kind}.png'; bpy.ops.render.render(write_still=True)
    for c in extra: bpy.data.objects.remove(c)
print('DONE')
