# two FBX: same bones, rest, takes; every bone's place in every take; deformed skin sizes.  -- old new
import bpy,sys,numpy as np
a=sys.argv[sys.argv.index('--')+1:]
def read(f):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); S=bpy.context.scene
    arm=next(o for o in S.objects if o.type=='ARMATURE'); ms=[o for o in S.objects if o.type=='MESH']
    out={'bones':[(b.name,b.parent.name if b.parent else None) for b in arm.data.bones],'rest':np.array([np.array(b.matrix_local) for b in arm.data.bones]),'arm':(arm.name,np.array(arm.matrix_world)),'mesh':[(o.name,[m.name for m in o.data.materials],[round(x,3) for x in o.dimensions],sum(len(p.vertices)-2 for p in o.data.polygons),max(len(v.groups) for v in o.data.vertices)) for o in ms],'t':{}}
    ad=arm.animation_data or arm.animation_data_create()
    for act in bpy.data.actions:
        ad.action=act
        if act.slots: ad.action_slot=act.slots[0]
        r=act.frame_range; P=[]
        for f_ in np.linspace(r[0],r[1],25):
            S.frame_set(int(f_),subframe=float(f_)%1); P.append([np.array(p.matrix) for p in arm.pose.bones])
        out['t'][act.name.split('|')[-1]]=(tuple(r),np.array(P))
    return out
o,n=read(a[0]),read(a[1])
print('CMP bones same',o['bones']==n['bones'],'rest diff %.6f'%np.abs(o['rest']-n['rest']).max(),'arm',o['arm'][0],n['arm'][0],'%.6f'%np.abs(o['arm'][1]-n['arm'][1]).max())
print('CMP mesh',o['mesh'],'->',n['mesh']); print('CMP takes',sorted(o['t'])==sorted(n['t']),len(n['t']))
for k in o['t']:
    if k in n['t']: print('CMP',k,o['t'][k][0],n['t'][k][0],'bone matrix diff max %.5f'%np.abs(o['t'][k][1]-n['t'][k][1]).max())
