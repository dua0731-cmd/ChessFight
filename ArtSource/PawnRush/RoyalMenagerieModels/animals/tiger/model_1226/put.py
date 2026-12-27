"""the packed game albedo back into the source folder's three pictures; the two .blend files' picture paths"""
import bpy,sys,numpy as np; D,A=sys.argv[sys.argv.index('--')+1:][:2]
def rd(p,data):
    im=bpy.data.images.load(p); im.alpha_mode='CHANNEL_PACKED'; im.colorspace_settings.name='Non-Color' if data else 'sRGB'; a=np.empty(len(im.pixels),np.float32); im.pixels.foreach_get(a); return a.reshape(im.size[1],im.size[0],im.channels)
a=rd(A+'/tex/RM_A_Tiger_Albedo.png',False); N=a.shape[0]
def wr(x,p,data):
    im=bpy.data.images.new('o',N,N,alpha=False); im.colorspace_settings.name='Non-Color' if data else 'sRGB'; im.pixels.foreach_set(np.concatenate([x,np.ones((N,N,1),np.float32)],2).astype(np.float32).ravel()); im.filepath_raw=p; im.file_format='PNG'; im.save()
wr(a[...,:3],D+'/textures/Tiger_Albedo.png',False); wr(np.repeat(1-a[...,3:4],3,2),D+'/textures/Tiger_Roughness.png',True)
import shutil; shutil.copyfile(A+'/tex/RM_A_Tiger_Normal.png',D+'/textures/Tiger_Normal.png')
b=rd(D+'/textures/Tiger_Albedo.png',False); r=rd(D+'/textures/Tiger_Roughness.png',True); print('packed again would differ by',np.abs(b[...,:3]-a[...,:3]).max()*255,np.abs(1-r[...,0]-a[...,3]).max()*255)
for f in('rm_anim_tiger.blend','rm_bake_tiger_clips.blend'):
    bpy.ops.wm.open_mainfile(filepath=D+'/'+f)
    for im in bpy.data.images:
        n=im.filepath.replace('\\','/').split('/')[-1]
        if n.startswith('Tiger_'): im.filepath='//textures/'+n; im.reload()
    print(f,[(o.name,o.type) for o in bpy.data.objects],[(i.name,i.filepath,i.size[:]) for i in bpy.data.images],len(bpy.data.actions),[k for k in bpy.context.scene.keys()][:6]); bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=D+'/'+f,relative_remap=False)
