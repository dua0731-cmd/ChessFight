"""the clips' own file with the new skin in the old one's place (the takes untouched) -> work/clips_new.blend, Tiger_anim.fbx, Tiger_rig.fbx in OUT"""
import bpy,sys,os; a=sys.argv[sys.argv.index('--')+1:]; S,D,OUT=a[:3]; sys.path.insert(0,D); sys.dont_write_bytecode=True
import rm_clip_lib as C
src=D+'/rm_bake_tiger_clips_before_1226.blend'; src=src if os.path.exists(src) else D+'/rm_bake_tiger_clips.blend'
bpy.ops.wm.open_mainfile(filepath=src); rig=bpy.data.objects['Tiger rig']; old=bpy.data.objects['Tiger']; mat=old.data.materials[0]; col=old.users_collection[0]
old.name='Tiger old'; om=old.data; om.name='Tiger old'
with bpy.data.libraries.load(S+'/work/tiger_uv.blend') as (f,t): t.objects=['Tiger']
new=t.objects[0]; r2=new.parent; col.objects.link(new); new.parent=rig; new.matrix_parent_inverse=old.matrix_parent_inverse.copy()
for m in new.modifiers:
    if m.type=='ARMATURE': m.object=rig
new.data.materials.clear(); new.data.materials.append(mat); new.name='Tiger'; new.data.name='Tiger'
if r2 and r2!=rig: 
    d=r2.data; bpy.data.objects.remove(r2); bpy.data.armatures.remove(d)
bpy.data.orphans_purge(do_recursive=True) if False else None
bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=S+'/work/clips_both.blend')
bpy.data.objects.remove(old); bpy.data.meshes.remove(om)
for m in list(bpy.data.materials):
    if m!=mat and not m.users: bpy.data.materials.remove(m)
print('objects',[(o.name,o.type) for o in bpy.data.objects],[m.name for m in bpy.data.materials],[m.name for m in bpy.data.meshes])
os.makedirs(OUT,exist_ok=True); C.export_like_rig(rig,new,OUT+'/Tiger_anim.fbx'); bpy.ops.wm.save_as_mainfile(filepath=S+'/work/clips_new.blend')
