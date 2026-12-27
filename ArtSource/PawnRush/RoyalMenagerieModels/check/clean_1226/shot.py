# blender -b --factory-startup --python shot.py -- <animal> <fbx> <outdir> [tag]
import bpy, sys, os, math
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; animal,fbx,out=a[:3]; tag=a[3] if len(a)>3 else 'now'
A=a[4] if len(a)>4 else 'C:/Users/Makebot2/Documents/GitHub/ChessFight_seoungtest/Assets/Art/RoyalMenagerie/Animals/'   # texture folder
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx,use_anim=False)
ms=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in bpy.context.scene.objects:
    if o.type=='ARMATURE': o.data.pose_position='REST'
bpy.context.view_layer.update()
pts=[o.matrix_world@v.co for o in ms for v in o.data.vertices]
lo=Vector([min(p[i] for p in pts) for i in range(3)]); hi=Vector([max(p[i] for p in pts) for i in range(3)])
print('BOX',animal,[round(x,2) for x in lo],[round(x,2) for x in hi],'tris',sum(len(p.vertices)-2 for o in ms for p in o.data.polygons),[ (o.name,[m.name for m in o.data.materials if m]) for o in ms])
def bs(m): return next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
COL=dict(cream=(.9569,.7647,.502,.4),pupil=(.1176,.0588,.0392,.85),eye=(.9843,.9529,.8941,.75),mouth=(.2275,.0784,.0627,.3),shell=(.8471,.3255,.1804,.5))
lin=lambda c:c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
for m in {m for o in ms for m in o.data.materials if m}:
    m.use_nodes=True; nt=m.node_tree; b=bs(m)
    for l in list(nt.links):
        if l.to_node==b: nt.links.remove(l)
    b.inputs['Metallic'].default_value=0; b.inputs['Alpha'].default_value=1
    if animal=='crab':
        k=next((k for k in ('cream','pupil','eye','mouth') if k in m.name.lower()),'shell'); r,g,bb,s=COL[k]
        b.inputs['Base Color'].default_value=(lin(r),lin(g),lin(bb),1); b.inputs['Roughness'].default_value=1-s
    else:
        n='RM_A_'+animal.capitalize()
        t=nt.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(A+n+'_Albedo.png'); t.image.alpha_mode='CHANNEL_PACKED'; nt.links.new(t.outputs[0],b.inputs['Base Color'])
        q=nt.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(A+n+'_Normal.png'); q.image.colorspace_settings.name='Non-Color'
        nm=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(q.outputs[0],nm.inputs['Color']); nt.links.new(nm.outputs[0],b.inputs['Normal']); b.inputs['Roughness'].default_value=.88
clay=bpy.data.materials.new('clay'); clay.use_nodes=True; bs(clay).inputs['Base Color'].default_value=(.55,.55,.55,1); bs(clay).inputs['Roughness'].default_value=.6
S=bpy.context.scene
for e in ('BLENDER_EEVEE','BLENDER_EEVEE_NEXT'):
    try: S.render.engine=e; break
    except TypeError: pass
S.render.resolution_x,S.render.resolution_y=1000,700; S.view_settings.view_transform='Standard'
w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; next(n for n in w.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.42,.46,.52,1)
def sun(rx,rz,e):
    d=bpy.data.lights.new('s','SUN'); d.energy=e; o=bpy.data.objects.new('s',d); o.rotation_euler=(math.radians(rx),0,math.radians(rz)); S.collection.objects.link(o)
sun(50,35,2.6); sun(65,-140,.8)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); S.collection.objects.link(cam); S.camera=cam; cam.data.lens=60; cam.data.clip_end=200
# yaw 0 = looking at the animal's front (it faces -y), + = round to its left; target as fractions of the box; dist as a fraction of its diagonal
D=(hi-lo).length; F=lambda x,y,z:Vector((lo.x+(hi.x-lo.x)*x,lo.y+(hi.y-lo.y)*y,lo.z+(hi.z-lo.z)*z))
V={'tiger':[('face',15,8,(.5,.08,.72),.42),('face_side',85,5,(.5,.13,.7),.42),('q34',40,14,(.5,.45,.5),1.25),('side_l',90,6,(.5,.5,.5),1.35),('side_r',-90,6,(.5,.5,.5),1.35),('back',150,22,(.5,.6,.55),1.2),('top',89,75,(.5,.5,.6),1.35),('paws',30,2,(.5,.2,.15),.5),('hind',120,6,(.5,.62,.35),.6)],
 'crab':[('face',0,8,(.5,.3,.55),.55),('q34',40,22,(.5,.5,.45),1.2),('front',0,12,(.5,.5,.45),1.25),('back',180,25,(.5,.5,.45),1.25),('top',0,80,(.5,.5,.5),1.35),('claw_l',35,12,(.78,.12,.45),.5),('claw_r',-35,12,(.22,.12,.45),.5),('legs',100,8,(.85,.6,.3),.6),('eyes',15,15,(.5,.35,.85),.35)],
 'giraffe':[('head_front',10,4,(.5,.1,.88),.3),('head_side',85,2,(.5,.12,.88),.3),('neck',70,6,(.5,.28,.72),.5),('q34',40,8,(.5,.5,.5),1.25),('side_l',90,4,(.5,.5,.5),1.3),('side_r',-90,4,(.5,.5,.5),1.3),('back',155,14,(.5,.6,.45),1.1),('withers',120,35,(.5,.45,.62),.5),('legs',45,3,(.5,.4,.14),.5)]}[animal]
os.makedirs(out,exist_ok=True)
for kind in ('tex','clay'):
    if kind=='clay':
        for o in ms:
            for s in o.material_slots: s.material=clay
    for n,yaw,pit,t,d in V:
        T=F(*t); y,p=math.radians(yaw),math.radians(pit); dr=Vector((math.sin(y)*math.cos(p),-math.cos(y)*math.cos(p),math.sin(p)))
        cam.location=T+dr*D*d; cam.rotation_euler=(-dr).to_track_quat('-Z','Y').to_euler()
        S.render.filepath=f'{out}/{animal}_{tag}_{kind}_{n}.png'; bpy.ops.render.render(write_still=True)
print('DONE',animal)
