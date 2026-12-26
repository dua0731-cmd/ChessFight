# old and new in the same poses: how far their skins lie apart; pictures old above new.  -- old.fbx new.fbx old_tex_prefix new_tex_prefix(_Albedo.png,_Normal.png) out frames_per_take take:frame:yaw:pit:zoom[:tx:ty:tz],...
import bpy,sys,os,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; per=int(a[5]); shots=[s.split(':') for s in a[6].split(',')] if len(a)>6 and a[6]!='-' else []
bpy.ops.wm.read_factory_settings(use_empty=True); S=bpy.context.scene; R=[]
for f,t in ((a[0],a[2]),(a[1],a[3])):
    o0=set(bpy.data.objects); a0=set(bpy.data.actions); bpy.ops.import_scene.fbx(filepath=f); new=set(bpy.data.objects)-o0
    arm=next(o for o in new if o.type=='ARMATURE'); ms=[o for o in new if o.type=='MESH']; acts={x.name.split('|')[-1].split('.')[0]:x for x in set(bpy.data.actions)-a0}
    m=bpy.data.materials.new('m'); m.use_nodes=True; nt=m.node_tree; b=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'); q=nt.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(t+'_Albedo.png'); q.image.alpha_mode='CHANNEL_PACKED'; nt.links.new(q.outputs[0],b.inputs['Base Color'])
    q=nt.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load(t+'_Normal.png'); q.image.colorspace_settings.name='Non-Color'; k=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(q.outputs[0],k.inputs['Color']); nt.links.new(k.outputs[0],b.inputs['Normal']); b.inputs['Roughness'].default_value=.88
    for o in ms:
        for s in o.material_slots: s.material=m
    R.append((arm,ms,acts))
def pose(r,t,f):
    arm,ms,acts=r; ad=arm.animation_data or arm.animation_data_create(); ac=acts[t]; ad.action=ac
    if ac.slots: ad.action_slot=ac.slots[0]
    S.frame_set(int(f))
def skin(r):
    dg=bpy.context.evaluated_depsgraph_get(); V=[];F=[]; n=0
    for o in r[1]:
        e=o.evaluated_get(dg); me=e.to_mesh(); M=np.array(o.matrix_world); v=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',v); v=v.reshape(-1,3)@M[:3,:3].T+M[:3,3]; V.append(v); F+=[tuple(i+n for i in p.vertices) for p in me.polygons]; n+=len(v); e.to_mesh_clear()
    return np.concatenate(V),F
part,parts=map(int,os.environ.get("RM_PART","0/1").split("/"))
for t in sorted(R[0][2])[part::parts]:
    if t not in R[1][2]: print('POSE missing',t); continue
    f0,f1=R[0][2][t].frame_range; out=[]
    for f in (f0+(f1-f0)*(np.arange(per)+.5)/per) if per else []:
        for r in R: pose(r,t,f)
        (A,FA),(B,FB)=skin(R[0]),skin(R[1]); ta,tb=BVHTree.FromPolygons(A.tolist(),FA),BVHTree.FromPolygons(B.tolist(),FB)
        d1=np.array([tb.find_nearest(p)[3] for p in A[::2]]); d2=np.array([ta.find_nearest(p)[3] for p in B[::3]]); w=A[::2][d1.argmax()]
        out.append((round(float(d1.max()),3),round(float(np.percentile(d1,99)),3),round(float(d2.max()),3),round(float(np.percentile(d2,99)),3),int(f),[round(float(x),2) for x in w]))
    if out: print('POSE',t,'old->new worst',max(out),'| new->old worst %.3f 99%% %.3f'%(max(o[2] for o in out),max(o[3] for o in out)))
if shots:
    for e in ('BLENDER_EEVEE','BLENDER_EEVEE_NEXT'):
        try: S.render.engine=e; break
        except TypeError: pass
    w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; next(n for n in w.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.42,.46,.52,1)
    for rx,rz,e in ((50,35,2.6),(65,-140,.8)):
        d=bpy.data.lights.new('s','SUN'); d.energy=e; d.use_shadow=False; o=bpy.data.objects.new('s',d); o.rotation_euler=(math.radians(rx),0,math.radians(rz)); S.collection.objects.link(o)
    S.view_settings.view_transform='Standard'; W,H=520,420; S.render.resolution_x,S.render.resolution_y=W,H; cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); S.collection.objects.link(cam); S.camera=cam; cam.data.lens=55; cam.data.clip_end=300; cam.data.clip_start=.01
    cols=min(4,len(shots)); rows=-(-len(shots)//cols); sh=np.ones((rows*2*H,cols*W,4),np.float32)
    for k,s in enumerate(shots):
        t,f=s[0],float(s[1]); yaw,pit,zoom=map(float,s[2:5])
        for r in R: pose(r,t,f)
        P,_=skin(R[0]); lo,hi=P.min(0),P.max(0); T=Vector((lo+hi)/2) if len(s)<8 else Vector([lo[i]+(hi[i]-lo[i])*float(s[5+i]) for i in range(3)]); y,p=math.radians(yaw),math.radians(pit); dr=Vector((math.sin(y)*math.cos(p),-math.cos(y)*math.cos(p),math.sin(p))); cam.location=T+dr*float(np.linalg.norm(hi-lo))*zoom; cam.rotation_euler=(-dr).to_track_quat('-Z','Y').to_euler()
        for j,r in enumerate(R):
            for q,rr in enumerate(R):
                for o in rr[1]: o.hide_render=q!=j
            S.render.filepath=a[4]+'_t.png'; S.render.image_settings.file_format='PNG'; bpy.ops.render.render(write_still=True); im=bpy.data.images.load(a[4]+'_t.png',check_existing=False); A=np.empty(W*H*4,np.float32); im.pixels.foreach_get(A); bpy.data.images.remove(im)
            row=rows*2-1-(k//cols*2+j); sh[row*H:(row+1)*H,k%cols*W:(k%cols+1)*W]=A.reshape(H,W,4)
    im=bpy.data.images.new('s',cols*W,rows*2*H); im.pixels.foreach_set(sh.ravel()); im.filepath_raw=a[4]+'.png'; im.file_format='PNG'; im.save()
