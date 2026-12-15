# Films the opening logo into Assets/StreamingAssets/LogoIntro.mp4: the frames logo.html?capture=1
# saved (f0001.png ...) over the jingle with the blade's takes laid in, H.264 + AAC, 1920 x 1080, 60 fps.
#   blender -b --factory-startup --python encode.py -- <frames dir> <out.mp4>
# The mixed sound is also left beside the mp4 as <out>.wav.
import bpy, aud, os, sys, wave
import numpy as np

frames_dir, out = sys.argv[sys.argv.index("--") + 1:][:2]
here = os.path.dirname(os.path.abspath(__file__))
sfx = os.path.join(here, "..", "..", "..", "Assets", "Resources", "SwordFightSkillSfx")
RATE = 48000

# ---- sound: the jingle (the old LogoIntro.mp4's own track, 2026-12-15) and the blade --------------
# (take, start in seconds, gain): each take's loudest point lands on its frame
TAKES = [
    ("SwingQueen.mp3", 3.395, .23),       # peak 0.072 s in: frame 209, the blade crossing the logo
    ("KingStab.mp3", 3.679, .36),         # peak 0.021 s in: frame 223, the cut, with the jingle's ding
    ("QueenCut.mp3", 3.68, .22),          # the cut's weight under the stab
    ("QueenHitSparks.mp3", 3.70, .35),    # swells to 0.17 s in: frame 233, the line fans out of both ends dying
]


def load(path):
    x = aud.Sound(path).resample(RATE, True).data()
    return np.repeat(x, 2, 1) if x.shape[1] == 1 else x


mix = load(os.path.join(here, "jingle.wav")).copy()
for name, at, gain in TAKES:
    take = load(os.path.join(sfx, name))
    i = int(round(at * RATE))
    j = min(len(mix), i + len(take))
    mix[i:j] += take[:j - i] * gain
# round off anything over -1 dBFS towards -0.5 dBFS, which leaves room for AAC's own overshoot
limit, top = 10 ** (-1 / 20), 10 ** (-.5 / 20)
mag = np.abs(mix)
mix = np.where(mag > limit, np.sign(mix) * (limit + (top - limit) * np.tanh((mag - limit) / (top - limit))), mix)
sound = os.path.splitext(out)[0] + ".wav"
w = wave.open(sound, "wb")
w.setnchannels(2)
w.setsampwidth(2)
w.setframerate(RATE)
w.writeframes((np.clip(mix, -1, 1) * 32767).astype(np.int16).tobytes())
w.close()

# ---- picture --------------------------------------------------------------------------------------------
names = sorted(n for n in os.listdir(frames_dir) if n.startswith("f") and n.endswith(".png"))
sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 1920, 1080, 100
sc.render.fps, sc.render.fps_base = 60, 1
sc.frame_start, sc.frame_end = 1, len(names)
# the frames are finished sRGB pictures: no view transform on the way out
sc.view_settings.view_transform = "Standard"
sc.view_settings.look = "None"
sc.sequencer_colorspace_settings.name = "sRGB"

ed = sc.sequence_editor_create()
img = ed.strips.new_image("frames", os.path.join(frames_dir, names[0]), 1, 1)
for n in names[1:]:
    img.elements.append(n)
img.colorspace_settings.name = "sRGB"
ed.strips.new_sound("sound", sound, 2, 1)

st = sc.render.image_settings
if hasattr(st, "media_type"):
    st.media_type = "VIDEO"
st.file_format = "FFMPEG"
ff = sc.render.ffmpeg
ff.format = "MPEG4"
ff.codec = "H264"
ff.constant_rate_factor = "HIGH"
ff.ffmpeg_preset = "BEST"
ff.gopsize = 60
ff.audio_codec = "AAC"
ff.audio_bitrate = 192
ff.audio_channels = "STEREO"
ff.audio_mixrate = RATE
sc.render.filepath = out
bpy.ops.render.render(animation=True)
print("encoded %d frames to %s (sound peak before rounding off %.3f)" % (len(names), out, mag.max()))
