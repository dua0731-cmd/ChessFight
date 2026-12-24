# The frames of band.py -> game/ModeSword.mp4 (StreamingAssets/ModeSwordFights.mp4), 60 a second (see fight.py), the four films one after the other.
import bpy,glob,os
S=os.environ['SWORDFILM_OUT'].rstrip('/\\'); fs=sorted(os.path.basename(f) for f in glob.glob(S+'/game/f/*.png'))
sc=bpy.context.scene; se=sc.sequence_editor_create()
coll=se.strips
st=coll.new_image(name='f',filepath=S+'/game/f/'+fs[0],channel=1,frame_start=1)
for f in fs[1:]: st.elements.append(f)
st.frame_final_duration=len(fs)
r=sc.render; r.resolution_x,r.resolution_y,r.resolution_percentage,r.fps=1280,368,100,60
sc.frame_start,sc.frame_end=1,len(fs); sc.view_settings.view_transform='Standard'
if hasattr(r.image_settings,'media_type'): r.image_settings.media_type='VIDEO'
r.image_settings.file_format='FFMPEG'; r.ffmpeg.format='MPEG4'; r.ffmpeg.codec='H264'; r.ffmpeg.constant_rate_factor='HIGH'; r.ffmpeg.gopsize=25   # a whole picture often: the game begins with any of the four
r.filepath=S+'/game/ModeSword.mp4'; bpy.ops.render.render(animation=True)
