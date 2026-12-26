"""old and new FBX: the same bones, the same takes, frame by frame"""
import bpy,sys,numpy as np; S,A,B=sys.argv[sys.argv.index('--')+1:][:3]
def read(p):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p,anim_offset=0.0); sc=bpy.context.scene; rig=next(o for o in bpy.data.objects if o.type=='ARMATURE'); me=[o for o in bpy.data.objects if o.type=='MESH']; r={'rest':{b.name:np.array(rig.matrix_world@b.matrix_local) for b in rig.data.bones}}
    print(p.split('/')[-1],rig.name,[round(x,4) for x in rig.scale],sc.render.fps,[(o.name,[m.name for m in o.data.materials],len(o.data.vertices),sum(len(q.vertices)-2 for q in o.data.polygons),[u.name for u in o.data.uv_layers]) for o in me],len(rig.data.bones),'parents',hash(tuple((b.name,b.parent.name if b.parent else '') for b in rig.data.bones)))
    for ac in bpy.data.actions:
        rig.animation_data_create(); rig.animation_data.action=ac
        if hasattr(rig.animation_data,'action_slot') and ac.slots: rig.animation_data.action_slot=ac.slots[0]
        f0,f1=ac.frame_range; q=[]
        for f in range(int(f0),int(f1)+1): sc.frame_set(f); q.append([np.array(rig.matrix_world@b.matrix) for b in sorted(rig.pose.bones,key=lambda b:b.name)])
        r[ac.name]=np.array(q)
    return r
a,b=read(A),read(B); print('takes the same names',sorted(a)==sorted(b),len(a)-1)
print('rest pose apart most',max(np.abs(a['rest'][k]-b['rest'][k]).max() for k in a['rest'])); 
for k in sorted(a):
    if k!='rest': print(k,a[k].shape,b[k].shape,'%.2e'%np.abs(a[k]-b[k]).max())
