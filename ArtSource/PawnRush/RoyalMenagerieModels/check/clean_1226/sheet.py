# one sheet of a mesh.  -- src(.fbx | .blend:Object) tex|clay texprefix|- out W:name:yaw:pit:x:y:z:dist,...   (world metres; dist = metres; animal faces -y)
import bpy,sys,math,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; src,kind,TD,out,vs=a[:5]; cols=int(a[5]) if len(a)>5 else 4
if src.endswith('.fbx'): bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src,use_anim=False); ms=[o for o in bpy.context.scene.objects if o.type=='MESH']
else: f,n=src.rsplit(':',1); bpy.ops.wm.open_mainfile(filepath=f); ms=[bpy.data.objects[n]]
for o in bpy.data.objects:
    if o.type=='ARMATURE': o.data.pose_position='REST'
    o.hide_render=o not in ms
for o in ms: o.hide_set(False)
S=bpy.context.scene; bpy.context.view_layer.update(); P=np.concatenate([np.array([(o.matrix_world@v.co)[:] for v in o.data.vertices]) for o in ms]); print('BOX',P.min(0).round(2),P.max(0).round(2),sum(len(p.vertices)-2 for o in ms for p in o.data.polygons),[(o.name,[m.name for m in o.data.materials]) for o in ms])
if kind=='clay':
    S.render.engine='BLENDER_WORKBENCH'; sh=S.display.shading; sh.light='STUDIO'; sh.color_type='SINGLE'; sh.single_color=(.7,.7,.7); sh.show_cavity=True; sh.cavity_type='WORLD'; S.display.render_aa='8'
else:
    for e in ('BLENDER_EEVEE','BLENDER_EEVEE_NEXT'):
        try: S.render.engine=e; break
        except TypeError: pass
    if TD!='-':
        m=bpy.data.materials.new('m'); m.use_nodes=True; nt=m.node_tree; b=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'); q=nt.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(TD+'_Albedo.png'); q.image.alpha_mode='CHANNEL_PACKED'; nt.links.new(q.outputs[0],b.inputs['Base Color'])
        q=nt.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(TD+'_Normal.png'); q.image.colorspace_settings.name='Non-Color'; k=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(q.outputs[0],k.inputs['Color']); nt.links.new(k.outputs[0],b.inputs['Normal']); b.inputs['Roughness'].default_value=.88
        for o in ms:
            o.data.materials.clear(); o.data.materials.append(m)
    w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; next(n for n in w.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.42,.46,.52,1)
    for rx,rz,e in ((50,35,2.6),(65,-140,.8)):
        d=bpy.data.lights.new('s','SUN'); d.energy=e; d.use_shadow=False; o=bpy.data.objects.new('s',d); o.rotation_euler=(math.radians(rx),0,math.radians(rz)); S.collection.objects.link(o)
S.view_settings.view_transform='Standard'; W,H=560,400; S.render.resolution_x,S.render.resolution_y=W,H; S.render.resolution_percentage=100
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); S.collection.objects.link(cam); S.camera=cam; cam.data.lens=60; cam.data.clip_start=.01; cam.data.clip_end=200
V=[v.split(':') for v in vs.split(',')]; rows=-(-len(V)//cols); sh=np.ones((rows*H,cols*W,4),np.float32)
for k,v in enumerate(V):
    yaw,pit,x,y,z,d=map(float,v[1:7]); y_,p=math.radians(yaw),math.radians(pit); dr=Vector((math.sin(y_)*math.cos(p),-math.cos(y_)*math.cos(p),math.sin(p))); cam.location=Vector((x,y,z))+dr*d; cam.rotation_euler=(-dr).to_track_quat('-Z','Y').to_euler()
    S.render.filepath=out+'_t.png'; S.render.image_settings.file_format='PNG'; bpy.ops.render.render(write_still=True); im=bpy.data.images.load(out+'_t.png',check_existing=False); A=np.empty(W*H*4,np.float32); im.pixels.foreach_get(A); bpy.data.images.remove(im); r=rows-1-k//cols; sh[r*H:(r+1)*H,(k%cols)*W:(k%cols+1)*W]=A.reshape(H,W,4)
im=bpy.data.images.new('s',cols*W,rows*H); im.pixels.foreach_set(sh.ravel()); im.filepath_raw=out+'.png'; im.file_format='PNG'; im.save(); print('ORDER',[v[0] for v in V])
