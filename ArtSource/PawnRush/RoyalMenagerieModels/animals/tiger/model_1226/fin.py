"""tiger_uv.blend -> OUT/rm_anim_tiger.blend + Tiger_rig.fbx (stage_export's settings) -> OUT/RM_A_Tiger_LOD1.fbx (rm_animal_lod.half's own way)"""
import bpy,sys,os,inspect; a=sys.argv[sys.argv.index('--')+1:]; S,D,OUT=a[:3]; sys.dont_write_bytecode=True; sys.path.insert(0,D)
import rm_anim_lib as L
src=D+'/rm_anim_tiger_before_1226.blend'; src=src if os.path.exists(src) else D+'/rm_anim_tiger.blend'
bpy.ops.wm.open_mainfile(filepath=src); print('was',[(o.name,o.type) for o in bpy.data.objects],[(m.name,[(n.type,n.image.filepath if n.type=='TEX_IMAGE' and n.image else '') for n in m.node_tree.nodes] if m.use_nodes else '') for m in bpy.data.materials],[t.name for t in bpy.data.texts])
rig,old=bpy.data.objects['Tiger rig'],bpy.data.objects['Tiger']; mat=old.data.materials[0]; col=old.users_collection[0]; pinv=old.matrix_parent_inverse.copy(); om=old.data
with bpy.data.libraries.load(S+'/work/tiger_uv.blend') as (f,t): t.objects=['Tiger']
new=t.objects[0]; r2=new.parent; props={k:om.get(k) for k in om.keys()}; bpy.data.objects.remove(old); bpy.data.meshes.remove(om); col.objects.link(new); new.parent=rig; new.matrix_parent_inverse=pinv
for m in new.modifiers:
    if m.type=='ARMATURE': m.object=rig
new.data.materials.clear(); new.data.materials.append(mat); new.name='Tiger'; new.data.name='Tiger'
if r2 and r2!=rig: d=r2.data; bpy.data.objects.remove(r2); bpy.data.armatures.remove(d)
for m in list(bpy.data.materials):
    if not m.users: bpy.data.materials.remove(m)
src_=inspect.getsource(__import__('rm_anim_tiger').stage_export); print(bpy.data.objects.keys(),new.data.attributes.keys())
tm=new.modifiers.new('triangulate','TRIANGULATE'); tm.quad_method=tm.ngon_method='BEAUTY'; tm.keep_custom_normals=True; L.activate(new); bpy.ops.object.modifier_move_to_index(modifier='triangulate',index=0); L.activate(rig,new)
bpy.ops.export_scene.fbx(filepath=OUT+'/Tiger_rig.fbx',use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,use_armature_deform_only=True,bake_anim=False,path_mode='STRIP',mesh_smooth_type='FACE',use_mesh_modifiers=True)
new.modifiers.remove(tm); bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=OUT+'/rm_anim_tiger.blend'); print('saved',L.tris(new.data))
# ---- the far half
T=D+'/../../'; sys.path.insert(0,T); sys.argv=['x']; s=open(T+'rm_animal_lod.py').read(); i=s.index('def half'); j=s.index('\n\n\n',i); g=dict(__file__=T+'rm_animal_lod.py',__name__='lod'); exec(compile(s.split('\nif __name__')[0] if '\nif __name__' in s else s[:j],'lod','exec'),g)
class U: ROOT=OUT; RES_REL='lod'
g['um']=U; g['OUT_REL']='lod'; g['ANIMALS']=OUT+'/an'; os.makedirs(OUT+'/an/tiger',exist_ok=True); import shutil; shutil.copy(OUT+'/Tiger_rig.fbx',OUT+'/an/tiger/Tiger_rig.fbx'); print('LOD',g['half']('tiger'))
