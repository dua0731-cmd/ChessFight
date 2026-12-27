"""old | new in the same pose, the same light: bend poses of rm_anim_tiger.py and frames of the clips -> OUT/<pose>_<cam>_<old|new>.png"""
import warnings; warnings.filterwarnings('ignore')
import bpy,sys,os,math; from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; S,D,OUT,NEWT,KIND=a[:5]; want=a[5].split(',') if len(a)>5 else None
sys.dont_write_bytecode=True; sys.path.insert(0,D); import rm_anim_tiger as T
bpy.ops.wm.open_mainfile(filepath=S+'/work/clips_both.blend'); rig=bpy.data.objects['Tiger rig']; O,N=bpy.data.objects['Tiger old'],bpy.data.objects['Tiger']; SC=bpy.context.scene
OLD=__import__('os').path.abspath(__file__).replace(chr(92),'/').rsplit('/',2)[0]+'/'+'textures/before_1226_'
bs=lambda m: next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
def mat(n,d):
    m=bpy.data.materials.new(n); m.use_nodes=True; nt=m.node_tree; b=bs(m); b.inputs['Roughness'].default_value=.88
    if KIND=='clay': b.inputs['Base Color'].default_value=(.55,.55,.55,1); return m
    t=nt.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(d+'RM_A_Tiger_Albedo.png',check_existing=False); t.image.alpha_mode='CHANNEL_PACKED'; nt.links.new(t.outputs[0],b.inputs['Base Color'])
    q=nt.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(d+'RM_A_Tiger_Normal.png',check_existing=False); q.image.colorspace_settings.name='Non-Color'; k=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(q.outputs[0],k.inputs['Color']); nt.links.new(k.outputs[0],b.inputs['Normal']); return m
for o,d in((O,OLD),(N,NEWT)): o.data.materials.clear(); o.data.materials.append(mat(o.name+KIND,d))
for e in ('BLENDER_EEVEE','BLENDER_EEVEE_NEXT'):
    try: SC.render.engine=e; break
    except TypeError: pass
SC.eevee.taa_render_samples=12; SC.render.resolution_x,SC.render.resolution_y=900,640; SC.render.resolution_percentage=100; SC.view_settings.view_transform='Standard'; SC.render.image_settings.file_format='PNG'
wd=bpy.data.worlds.new('w'); SC.world=wd; wd.use_nodes=True; next(n for n in wd.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.42,.46,.52,1)
for rx,rz,e in((50,35,2.6),(65,-140,.8)): l=bpy.data.lights.new('s','SUN'); l.energy=e; o=bpy.data.objects.new('s',l); o.rotation_euler=(math.radians(rx),0,math.radians(rz)); SC.collection.objects.link(o)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); SC.collection.objects.link(cam); SC.camera=cam; cam.data.lens=60; cam.data.clip_start=.02
def aim(bone,off,yaw,pit,d):
    t=(rig.matrix_world@rig.pose.bones[bone].head)+Vector(off) if bone else Vector(off); y,p=math.radians(yaw),math.radians(pit); dr=Vector((math.sin(y)*math.cos(p),-math.cos(y)*math.cos(p),math.sin(p))); cam.location=t+dr*d; cam.rotation_euler=(-dr).to_track_quat('-Z','Y').to_euler()
print('bones',[b.name for b in rig.data.bones if b.use_deform]); print('poses',[p[0] for p in T.POSES])
CAM={'far':((0,-.1,.95),60,8,5.6),'farr':((0,-.1,.95),-60,8,5.6),'back':((0,.4,.95),145,18,5.0),'front':((0,-.9,.95),20,4,3.0),'head':((0,-1.45,1.2),70,0,1.7),'headf':((0,-1.5,1.2),18,-6,1.6)}
SHOTS=[('run_reach','far,back'),('run_gather','far,farr'),('meat','head,headf,front'),('crouch','far,front'),('sit','far,back'),('tail','back')]
tr=rig.animation_data.nla_tracks
for t in tr: t.mute=True
os.makedirs(OUT,exist_ok=True)
fn={p[0]:p[1] for p in T.POSES}
CL=[('AN_Tiger_Run',4,'far'),('AN_Tiger_RunUp_M',14,'farr'),('AN_Tiger_Spring',12,'far'),('AN_Tiger_Rail_M',24,'far,back'),('AN_Tiger_Rail',30,'farr,back'),('AN_Tiger_Top',42,'far,farr')]
def shoot(name,cams):
    c0=rig.pose.bones['Pelvis'].head.copy() if 'Pelvis' in rig.pose.bones else None
    for c in cams.split(','):
        off,y,p,d=CAM[c]; off=Vector(off)
        if name.startswith('AN_'): b=next(b for b in rig.pose.bones if b.name.lower() in('spine_02',)); off=Vector((b.head.x,b.head.y+.3,b.head.z-.25))
        aim(None,off,y,p,d)
        for o,k in((O,'old'),(N,'new')): O.hide_render=o!=O; N.hide_render=o!=N; SC.render.filepath='%s/%s_%s_%s.png'%(OUT,name,c,k); bpy.ops.render.render(write_still=True)
for n,c in SHOTS:
    if want and n not in want: continue
    T.reset_pose(rig); fn[n](rig); bpy.context.view_layer.update(); shoot(n,c)
T.reset_pose(rig)
for n,f,c in CL:
    if want and n not in want: continue
    tr[n].mute=False; SC.frame_set(f); shoot(n,c); tr[n].mute=True
print('POSED')
