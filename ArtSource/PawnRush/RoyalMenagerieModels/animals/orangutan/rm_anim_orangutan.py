"""rm_anim_orangutan.py - the royal menagerie's orangutans (R1121, 1-7 왕실 동물원, beat ⑥), lightened and rigged.

The user (12-21): "애니메이션은 리깅 이런 부분 실사에 가깝게 자연스럽게 구현 할거고 애니메이션은 믹사모에서 실사에 가까운 애니메이션
다운 받아서 쓸거야" - so this one gets a person's skeleton that Unity's Humanoid avatar takes (its required bones, a
chest, a neck, shoulders, toes, three joints a finger), for Mixamo clips through Humanoid retargeting. This step stops
at the bend-test pictures: no clips, nothing in Unity yet.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_orangutan.py
        -- [grid [hands]] [prep] [compare] [rig] [wpics] [poses] [export] [all]

Source: ../../tripo/orangutan/*.fbx (the user's Tripo model, read only): one shell, 99,858 triangles, 1 m across the
hands (A pose), 0.717 m tall, facing -Y, its 4096 maps (base colour, normal, roughness, metallic).

Stages (each reads the last one's .blend in WORK, %TEMP%/ChessFight_RM_anim, so only the results land here):
  grid    side / front / top pictures on a 0.25 m grid (stills/grid_*.png); with "hands" after the hands are enlarged
          (grid_hands_*) and the left hand close up on a 0.1 m grid (grid_hand_*): where J was read from.
  prep    scale x7.4 (standing 5.31 m, crotch 1.50 m: sitting about 4.0 m - "앉은 오랑우탄 약 4 m", the design's beat
          ⑥), the origin on the ground between the feet, facing -Y; both hands enlarged x HAND about the wrist (the
          grey box's palm is a 1.6 m square with 0.9 m fingers round it, RoyalMenagerieBuilder.Devices.cs; the model's
          hand is 0.75 m wide at x7.4), the face and the fur left as they are; decimated to about TRIS on fresh UVs with
          the joints kept denser, every map baked from the original: base colour and normal 2048, roughness 1024, no
          metallic; in three ray passes (BAKE_RAYS), each longer one filling only the texels the ones before missed.
  compare before / after the lightening (stills/lighten_*.png).
  rig     the Humanoid skeleton on the joints measured off this mesh (J below; the right hand's own, J_R), bone heat
          weights, cleaned (no bone reaches across the body, each finger's bones only on that finger; skin out of
          every reach moves as its nearest skin), the head's skin the head's alone above the chin with a band under
          it shared with the neck, the fingers' skin by its place along each finger, blended in space over the fur
          tufts so they bend with the skin under them, smoothed, at most four bones a vertex; every bone must weigh
          over 0.05 somewhere (PITFALLS 153). wpics: stills/weights.png, stills/bones.png.
  poses   bend tests, the rest pose beside each (stills/bend_*_{far,near}.png, numbers bend_numbers.json): sat on
          the floor with the legs folded (as the grey box sits it), both hands held out palms up, the palms cupped,
          the arms over the head, the head turned.
  export  Orangutan_rig.fbx: the mesh and the bones, scale 1, no animation (not into Assets/ yet).

The orangutan's frame: +x its left (it faces -Y), +y back, z up, metres, origin on the ground between its feet.
"""
import bpy
import bmesh
import glob
import json
import math
import os
import sys
import tempfile

import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, *[".."] * 5))
SRC = os.path.join(ROOT, "ArtSource", "PawnRush", "RoyalMenagerieModels", "tripo", "orangutan")
STILLS = os.path.join(HERE, "stills")
TEXTURES = os.path.join(HERE, "textures")
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_anim")
BLEND = os.path.join(HERE, "rm_anim_orangutan.blend")
FBX = os.path.join(HERE, "Orangutan_rig.fbx")
NAME = "Orangutan"
for d in (STILLS, TEXTURES, WORK):
    os.makedirs(d, exist_ok=True)

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SCALE = 7.4        # Tripo's 0.717 m tall -> 5.31 m standing, crotch 1.50: sitting about 4.0 m
HAND = 2.1         # the hands about the wrists: 0.75 m wide -> 1.58 (the grey box's palm 1.6)
TRIS = 32000
TEX = 2048         # base colour, normal
TEX_R = 1024       # roughness
BAKE_SAMPLES = 4

# the hands are enlarged about the wrist (where the bare hand starts under the fur cuff), along the forearm's line
WRIST = (2.95, -.10, 1.85)
ELBOW = (2.05, .20, 2.85)    # the enlargement's forearm direction (the elbow joint itself is J's, a little further back)
ARM_X = 2.0                  # |x| past which only the arm is

# ------------------------------------------------------------------ the joints (metres, the orangutan's frame), read
# off stills/grid_*.png (0.25 m lines) after the hands are enlarged. Left side only (+x); the right is the mirror.
J = {
    "root": ((0, 0, 0), (0, 0, .6)),
    # the trunk: hips at the hip joints' height, the spine 60 % of the way back through the belly's depth, a short neck
    # (the chin sits on the chest at 3.95), the head to the crown
    "hips": ((0, .40, 1.72), (0, .42, 2.25)),
    "spine_01": ((0, .42, 2.25), (0, .46, 2.85)),
    "spine_02": ((0, .46, 2.85), (0, .48, 3.40)),
    "spine_03": ((0, .48, 3.40), (0, .44, 3.88)),
    "neck_01": ((0, .44, 3.88), (0, .30, 4.22)),
    "head": ((0, .30, 4.22), (0, .15, 5.25)),
    # the arm: the middle line of cuts every 0.2 m along x (x 1.4: y .47 z 3.61 ... x 2.2: y .27 z 2.72), the wrist
    # where the bare hand starts under the fur cuff
    "clavicle_l": ((.20, .36, 3.82), (1.15, .50, 3.90)),
    "upperarm_l": ((1.15, .50, 3.90), (2.05, .33, 2.85)),
    "lowerarm_l": ((2.05, .33, 2.85), WRIST),
    "hand_l": (WRIST, (3.78, -.62, .75)),
    # the fingers (the enlarged hand): each traced from its tip by slices of dense surface samples - ring (the back
    # one) tip z -0.2, middle -0.5, index (the front one) -0.1; the thumb sticks out forward at z 1.0-1.6
    "thumb_01_l": ((3.22, -.48, 1.72), (3.62, -1.02, 1.58)),
    "thumb_02_l": ((3.62, -1.02, 1.58), (3.92, -1.33, 1.37)),
    "thumb_03_l": ((3.92, -1.33, 1.37), (4.12, -1.53, 1.20)),
    "index_01_l": ((4.12, -1.00, .88), (4.26, -1.16, .42)),
    "index_02_l": ((4.26, -1.16, .42), (4.29, -1.21, .13)),
    "index_03_l": ((4.29, -1.21, .13), (4.30, -1.24, -.05)),
    "middle_01_l": ((3.80, -.62, .72), (3.75, -.72, .17)),
    "middle_02_l": ((3.75, -.72, .17), (3.68, -.80, -.17)),
    "middle_03_l": ((3.68, -.80, -.17), (3.62, -.84, -.42)),
    "ring_01_l": ((3.40, -.32, .68), (3.22, -.38, .24)),
    "ring_02_l": ((3.22, -.38, .24), (3.14, -.40, -.01)),
    "ring_03_l": ((3.14, -.40, -.01), (3.10, -.41, -.17)),
    # the leg: a column x 0.42-1.28 from the crotch (1.50) down; the foot 1.4 m deep, heel y 0.72 to toes -0.64
    "thigh_l": ((.65, .25, 1.72), (.85, .20, .95)),
    "calf_l": ((.85, .20, .95), (.90, .30, .33)),
    "foot_l": ((.90, .30, .33), (.97, -.30, .12)),
    "ball_l": ((.97, -.30, .12), (1.00, -.60, .10)),
}
PARENT = {"hips": "root", "spine_01": "hips", "spine_02": "spine_01", "spine_03": "spine_02", "neck_01": "spine_03",
          "head": "neck_01", "clavicle_l": "spine_03", "upperarm_l": "clavicle_l", "lowerarm_l": "upperarm_l",
          "hand_l": "lowerarm_l", "thigh_l": "hips", "calf_l": "thigh_l", "foot_l": "calf_l", "ball_l": "foot_l"}
for _f in ("thumb", "index", "middle", "ring"):
    PARENT[_f + "_01_l"] = "hand_l"
    PARENT[_f + "_02_l"] = _f + "_01_l"
    PARENT[_f + "_03_l"] = _f + "_02_l"
# the right hand is not the left's mirror: Tripo turned it, its fingers up to 0.33 m further back (the index) and a
# little higher. Traced the same way; written here mirrored to +x, like J (x is flipped when the skeleton is built)
J_R = {
    "hand": (WRIST, (3.72, -.42, .75)),
    "thumb_01": ((3.20, -.40, 1.72), (3.55, -.90, 1.60)),
    "thumb_02": ((3.55, -.90, 1.60), (3.85, -1.17, 1.40)),
    "thumb_03": ((3.85, -1.17, 1.40), (4.08, -1.37, 1.20)),
    "index_01": ((4.08, -.78, .90), (4.24, -.84, .42)),
    "index_02": ((4.24, -.84, .42), (4.27, -.90, .13)),
    "index_03": ((4.27, -.90, .13), (4.27, -.92, -.05)),
    "middle_01": ((3.72, -.42, .75), (3.69, -.50, .20)),
    "middle_02": ((3.69, -.50, .20), (3.62, -.59, -.12)),
    "middle_03": ((3.62, -.59, -.12), (3.55, -.66, -.38)),
    "ring_01": ((3.35, -.22, .70), (3.12, -.28, .28)),
    "ring_02": ((3.12, -.28, .28), (3.05, -.31, .02)),
    "ring_03": ((3.05, -.31, .02), (3.02, -.32, -.10)),
}
# the decimation keeps these denser (fixed points, so moving a joint later does not change the mesh)
KEEP = {"shoulder_l": (1.15, .50, 3.90), "elbow_l": (2.05, .30, 2.85), "hip_l": (.65, .25, 1.75),
        "knee_l": (.85, .20, .95), "ankle_l": (.90, .30, .35), "neck": (0, .30, 4.05), "waist": (0, .40, 2.60)}


def log(*a):
    print("[orangutan]", *a, flush=True)


def work(stage):
    return os.path.join(WORK, "orangutan_%s.blend" % stage)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.render.fps = 30
    return sc


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def activate(ob, *others):
    bpy.ops.object.select_all(action="DESELECT")
    for o in others:
        o.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def smooth01(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


# ------------------------------------------------------------------ prep: place

def load_source(hands=True):
    """The Tripo original, scaled, its feet's middle on the origin, both hands enlarged about the wrists: the bake's
    source ("hi")."""
    fbx = glob.glob(os.path.join(SRC, "*.fbx"))[0]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == "MESH")
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o)
    ob.parent = None
    ob.data.transform(Matrix.Scale(SCALE, 4) @ ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    me = ob.data
    v = np.array([tuple(p.co) for p in me.vertices])
    feet = v[:, 2] < .3
    fx = (v[feet, 0].min() + v[feet, 0].max()) / 2
    fy = (v[feet, 1].min() + v[feet, 1].max()) / 2
    v[:, 0] -= fx
    v[:, 1] -= fy
    log("feet middle (%.3f, %.3f) -> origin" % (fx, fy))
    if hands:
        v = enlarge_hands(v)
    for i, p in enumerate(me.vertices):
        p.co = v[i]
    me.update()
    ob.name = me.name = NAME + " hi"
    for p in me.polygons:
        p.use_smooth = True
    return ob, fbx


def enlarge_hands(v, blend=.4):
    """Each hand x HAND about its wrist (past the wrist: every way; over the last `blend` of the forearm: only across
    the arm, from 1 up to HAND, so the forearm keeps its length and thickens into the bigger wrist)."""
    v = v.copy()
    for sx in (1, -1):
        w = np.array((WRIST[0] * sx, WRIST[1], WRIST[2]))
        e = np.array((ELBOW[0] * sx, ELBOW[1], ELBOW[2]))
        d = (w - e) / np.linalg.norm(w - e)
        side = v[:, 0] * sx > ARM_X
        r = v - w
        t = r @ d
        k = 1 + (HAND - 1) * smooth01((t + blend) / blend)
        hand = side & (t >= 0)
        fore = side & (t < 0) & (t > -blend)
        v[hand] = w + r[hand] * HAND
        along = t[fore, None] * d
        v[fore] = w + along + (r[fore] - along) * k[fore, None]
        log("hand %s: %d vertices x%.2f, %d of the forearm thickened" % ("l" if sx > 0 else "r", hand.sum(), HAND,
                                                                       fore.sum()))
    return v


def maps(fbx):
    fbm = os.path.splitext(fbx)[0] + ".fbm"
    out = {}
    for key in ("basecolor", "normal", "roughness"):
        f = glob.glob(os.path.join(fbm, "*_%s.jpg" % key))[0]
        img = bpy.data.images.load(f)
        img.colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
        out[key] = img
    return out


def wire(ob, name, imgs):
    """A Principled material on `ob` from images {basecolor, roughness, normal}; metallic 0."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    bsdf.inputs["Metallic"].default_value = 0.0
    tex = {}
    for key, socket in (("basecolor", "Base Color"), ("roughness", "Roughness")):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = imgs[key]
        nt.links.new(t.outputs[0], bsdf.inputs[socket])
        tex[key] = t
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = imgs["normal"]
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    tex["normal"] = tn
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    return mat, dict(bsdf=bsdf, out=out, tex=tex)


# ------------------------------------------------------------------ grid pictures (where J was read)

def white_world(sc, engine="BLENDER_WORKBENCH"):
    sc.render.engine = engine
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("white")
    w.color = (1, 1, 1)
    sc.world = w
    if engine == "BLENDER_WORKBENCH":
        sh = sc.display.shading
        sh.light = "STUDIO"
        sh.color_type = "TEXTURE"
        sh.show_cavity = False


def ortho_cam(sc, size):
    cd = bpy.data.cameras.new("cam")
    cd.type = "ORTHO"
    cd.ortho_scale = size
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


def grid_pictures(ob, extra=None, tag="grid", step=.25, res=1600):
    """Side (nose left), front and top pictures with metre lines (bold every metre, red at 0)."""
    sc = bpy.context.scene
    white_world(sc)
    sc.render.resolution_x = sc.render.resolution_y = res
    v = np.array([tuple(ob.matrix_world @ p.co) for p in ob.data.vertices])
    lo, hi = v.min(0), v.max(0)
    c = (lo + hi) / 2
    size = float((hi - lo).max()) * 1.08
    cam = ortho_cam(sc, size)
    views = {"side": ((1, 0, 0), (1, 2, 1)), "front": ((0, -1, 0), (0, 2, 1)), "top": ((0, 0, 1), (0, 1, 1))}
    for name, (d, ax) in views.items():
        d = Vector(d)
        cam.location = Vector(c) + d * size * 3
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler() if abs(d.z) < .9 else (0, 0, 0)
        f = os.path.join(STILLS, "%s_%s.png" % (tag, name))
        sc.render.filepath = f
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(f)
        W, H = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(H, W, 4)
        for k, dim in ((0, ax[0]), (1, ax[1])):
            lo_c = c[dim] - size / 2
            for g in np.arange(math.floor(lo_c / step) * step, lo_c + size + step, step):
                px = int(round((g - lo_c) / size * (W if k == 0 else H)))
                major = abs(g - round(g)) < 1e-6
                col = np.array((.9, .1, .1, 1) if abs(g) < 1e-6 else ((.1, .3, .9, 1) if major else (.55, .7, 1, 1)))
                if k == 0 and 0 <= px < W:
                    a[:, px:px + 1] = a[:, px:px + 1] * .45 + col * .55
                if k == 1 and 0 <= px < H:
                    a[px:px + 1, :] = a[px:px + 1, :] * .45 + col * .55
        if extra:
            extra(a, name, c, size, W, H)
        im.pixels.foreach_set(a.ravel())
        im.save()
        bpy.data.images.remove(im)
    bpy.data.objects.remove(cam)


def close_grid(ob, name, centre, direction, size, step=.1, res=1200):
    """An orthographic close-up with metre lines every `step` (bold every 0.5 m), its centre and size given."""
    sc = bpy.context.scene
    white_world(sc)
    sc.render.resolution_x = sc.render.resolution_y = res
    cam = ortho_cam(sc, size)
    d = Vector(direction)
    cam.location = Vector(centre) + d * 30
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler() if abs(d.z) < .9 else \
        ((0, 0, 0) if d.z > 0 else (math.pi, 0, 0))
    f = os.path.join(STILLS, name + ".png")
    sc.render.filepath = f
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(f)
    W, H = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(H, W, 4)
    right = cam.matrix_world.to_3x3() @ Vector((1, 0, 0))
    up = cam.matrix_world.to_3x3() @ Vector((0, 1, 0))
    for axis, k in ((right, 0), (up, 1)):
        dim = max(range(3), key=lambda i: abs(axis[i]))
        sign = 1 if axis[dim] > 0 else -1
        lo_c = centre[dim] - size / 2 if sign > 0 else centre[dim] + size / 2
        for g in np.arange(math.floor((centre[dim] - size / 2) / step) * step, centre[dim] + size / 2 + step, step):
            t = (g - lo_c) / size * sign
            px = int(round(t * (W if k == 0 else H)))
            major = abs(g * 2 - round(g * 2)) < 1e-6
            col = np.array((.1, .3, .9, 1) if major else (.6, .75, 1, 1))
            if k == 0 and 0 <= px < W:
                a[:, px:px + 1] = a[:, px:px + 1] * .45 + col * .55
            if k == 1 and 0 <= px < H:
                a[px:px + 1, :] = a[px:px + 1, :] * .45 + col * .55
    im.pixels.foreach_set(a.ravel())
    im.save()
    bpy.data.images.remove(im)
    bpy.data.objects.remove(cam)


def stage_grid():
    fresh()
    hands = "hands" in ARGS
    ob, fbx = load_source(hands=hands)
    wire(ob, "hi", maps(fbx))
    grid_pictures(ob, tag="grid_hands" if hands else "grid")
    if hands:
        v = np.array([tuple(p.co) for p in ob.data.vertices])
        m = (v[:, 0] > ARM_X + .6) & (v[:, 2] < 2.4)
        c = (v[m].min(0) + v[m].max(0)) / 2
        size = float((v[m].max(0) - v[m].min(0)).max()) * 1.1
        log("left hand box %s .. %s" % (np.round(v[m].min(0), 2), np.round(v[m].max(0), 2)))
        for name, d in (("front", (0, -1, 0)), ("out", (1, 0, 0)), ("below", (0, 0, -1)), ("palm", (-.3, -.6, -1))):
            close_grid(ob, "grid_hand_" + name, c, d, size)
    log("grid pictures written")


# ------------------------------------------------------------------ prep: lighten, fresh UVs, bake

def mirrored():
    """J with the right side added (x mirrored, _l -> _r), the right hand from J_R."""
    out = {}
    for k, (a, b) in J.items():
        out[k] = (Vector(a), Vector(b))
        if k.endswith("_l"):
            out[k[:-2] + "_r"] = (Vector((-a[0], a[1], a[2])), Vector((-b[0], b[1], b[2])))
    for k, (a, b) in J_R.items():
        out[k + "_r"] = (Vector((-a[0], a[1], a[2])), Vector((-b[0], b[1], b[2])))
    return out


def keep_group(ob, radius=.45, low=.3):
    """Vertex weights for the decimation: 1 where it may thin out freely, down to `low` round the folding joints, over
    the hands (each finger folds at three joints) and the face: Blender's collapse keeps the low-weight vertices
    longer."""
    v = np.array([tuple(p.co) for p in ob.data.vertices])
    w = np.ones(len(v))
    centres = []
    for k, c in KEEP.items():
        centres.append(np.array(c, dtype=float))
        if k.endswith("_l"):
            centres.append(np.array((-c[0], c[1], c[2]), dtype=float))
    for c in centres:
        d = np.linalg.norm(v - c, axis=1)
        w = np.minimum(w, low + (1 - low) * smooth01((d - radius * .5) / (radius * .5)))
    for sx in (1, -1):
        wr = np.array((WRIST[0] * sx, WRIST[1], WRIST[2]))
        e = np.array((ELBOW[0] * sx, ELBOW[1], ELBOW[2]))
        t = (v - wr) @ ((wr - e) / np.linalg.norm(wr - e))
        hand = (v[:, 0] * sx > ARM_X) & (t > -.1)
        w[hand] = np.minimum(w[hand], low + .05)
    face = (v[:, 1] < -.45) & (v[:, 2] > 3.85) & (np.abs(v[:, 0]) < .95)
    w[face] = np.minimum(w[face], low - .1)     # 12-21: at low + 0.1 a nostril lost its rim (a dark notch in the bake)
    g = ob.vertex_groups.new(name="keep")
    for i, x in enumerate(w):
        g.add([i], float(x), "REPLACE")
    return g


def unfold(low, hi, limit=35.0, crease=40.0, rounds=6):
    """12-21: the collapse folded a long thin triangle along the inside of a shin - a dark crease the normal bake then
    drew in (kangaroo, stills/lighten_*). A low face is folded when its normal turns more than `limit` degrees from the original
    surface under its corners - only where that surface is smooth (its normals at the three corners within `crease`
    of each other): in the original's own creases (the arm on the chest, a fur tuft over the skin) the nearest
    surface jumps between the two sides and is no guide. A folded face is first mended by turning one of its edges (no
    vertex moves); what is left has its corners relaxed toward their neighbours and put back on the original surface,
    a round kept only if it leaves fewer folded faces."""
    hbm = bmesh.new()
    hbm.from_mesh(hi.data)
    hbm.normal_update()
    tree = BVHTree.FromBMesh(hbm)
    bm = bmesh.new()
    bm.from_mesh(low.data)
    cl, cc = math.cos(math.radians(limit)), math.cos(math.radians(crease))
    under = {}

    def hn(v):
        k = v.index
        if k not in under or under[k][0] != v.co.to_tuple():
            _, n, _, _ = tree.find_nearest(v.co)
            under[k] = (v.co.to_tuple(), n)
        return under[k][1]

    def folded(f):
        ns = [hn(v) for v in f.verts]
        if min(ns[0].dot(ns[1]), ns[1].dot(ns[2]), ns[0].dot(ns[2])) < cc:
            return False
        f.normal_update()
        return f.normal.dot((ns[0] + ns[1] + ns[2]).normalized()) < cl

    def all_folded():
        bm.verts.index_update()
        return [f for f in bm.faces if folded(f)]

    bad = all_folded()
    first = len(bad)
    turned = 0
    for f in bad:
        if not f.is_valid or not folded(f):
            continue
        for e in sorted(f.edges, key=lambda e: -e.calc_length()):
            if len(e.link_faces) != 2:
                continue
            ne = bmesh.utils.edge_rotate(e, True)
            if ne is None:
                continue
            if any(folded(g) for g in ne.link_faces):
                bmesh.utils.edge_rotate(ne, False)
                continue
            turned += 1
            break
    bm.verts.index_update()
    under.clear()
    bad = all_folded()
    for r in range(rounds):
        if not bad:
            break
        keep = {v: v.co.copy() for f in bad for v in f.verts}
        for v in keep:
            nb = [e.other_vert(v).co for e in v.link_edges]
            q, _, _, _ = tree.find_nearest(v.co * .4 + sum(nb, Vector()) / len(nb) * .6)
            if q is not None:
                v.co = q
        now = all_folded()
        if len(now) >= len(bad):
            for v, c in keep.items():
                v.co = c
            break
        bad = now
    log("unfold: %d folded faces after the collapse, %d edges turned, %d left %s"
        % (first, turned, len(bad), [tuple(round(c, 2) for c in f.calc_center_median()) for f in bad[:8]]))
    bm.to_mesh(low.data)
    bm.free()
    hbm.free()
    return len(bad)


def part_uv_overlaps(low):
    """A projected piece that lies over itself bakes one spot's colour onto another (12-26: a brown patch on the left
    cuff's tuft). The faces that do are projected again by themselves, flatter, and all the pieces packed, until none does."""
    sys.path.append(os.path.normpath(os.path.join(HERE, "..", "elephant")))
    from rm_anim_elephant import uv_overlaps
    me = low.data

    def pick(which):
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_mode(type="FACE")
        bm = bmesh.from_edit_mesh(me)
        for f in bm.faces:
            f.select_set(bool(which[f.index]))
        bmesh.update_edit_mesh(me)

    for turn in range(6):
        bad = uv_overlaps(me)
        log("uv: %d faces lying over another" % int(bad.sum()))
        if not bad.any():
            return
        pick(bad)
        bpy.ops.uv.smart_project(angle_limit=math.radians(25), island_margin=.003, area_weight=0.0, correct_aspect=True,
                                 scale_to_bounds=False)
        pick(np.ones(len(bad), bool))
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.average_islands_scale()
        bpy.ops.uv.pack_islands(margin=.002, margin_method="FRACTION", rotate=True, shape_method="CONCAVE")
        bpy.ops.object.mode_set(mode="OBJECT")


def make_low(hi):
    """The mesh the game draws: the original decimated to about TRIS (joints, hands and face kept denser), smooth,
    fresh UVs."""
    me = hi.data.copy()
    low = bpy.data.objects.new(NAME, me)
    me.name = NAME
    bpy.context.scene.collection.objects.link(low)
    activate(low)
    before = tris(me)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=.0005)
    bpy.ops.object.mode_set(mode="OBJECT")
    for g in list(low.vertex_groups):
        low.vertex_groups.remove(g)
    keep_group(low)
    # the collapse with a vertex group stops short of its ratio: aim it until it lands within 3 %
    ratio = TRIS / before
    for _ in range(8):
        d = low.modifiers.new("lighten", "DECIMATE")
        d.ratio = ratio
        d.use_collapse_triangulate = True
        d.vertex_group = "keep"
        d.vertex_group_factor = .4
        d.use_symmetry = True
        d.symmetry_axis = "X"
        dg = bpy.context.evaluated_depsgraph_get()
        e = low.evaluated_get(dg).to_mesh()
        got = tris(e)
        low.evaluated_get(dg).to_mesh_clear()
        if abs(got - TRIS) <= .03 * TRIS:
            break
        low.modifiers.remove(d)
        ratio *= TRIS / got
    bpy.ops.object.modifier_apply(modifier=d.name)
    for g in list(low.vertex_groups):
        low.vertex_groups.remove(g)
    unfold(low, hi)
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.003, area_weight=0.0, correct_aspect=True,
                             scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    part_uv_overlaps(low)
    for p in me.polygons:
        p.use_smooth = True
    low.data.materials.clear()
    log("decimated %d -> %d triangles (ratio %.4f), fresh UVs" % (before, tris(me), ratio))
    return low, before


# (cage extrusion, max ray distance) of each bake pass: the first as the kangaroo's, close; each later one starts further
# out and fills only the texels the ones before it missed (12-21: the enlarged fur cuffs' tufts lie up to 0.15 m outside
# the low mesh: a close pass missed them, black; a deeper one from close in hit the arm's skin under them, brown). Which
# texels a pass hit is baked apart, the original glowing white (a miss bakes black)
BAKE_RAYS = ((.03, .12), (.15, .35), (.3, .7))
MARGIN = 16


def dilate(a, have, passes):
    """Unbaked texels filled from their baked neighbours, ring by ring (the bake's EXTEND margin, done by hand)."""
    a, have = a.copy(), have.copy()
    for _ in range(passes):
        acc = np.zeros_like(a)
        n = np.zeros(have.shape)
        for ax, sh in ((0, 1), (0, -1), (1, 1), (1, -1)):
            h = np.roll(have, sh, ax)
            acc += np.roll(a, sh, ax) * h[..., None]
            n += h
        grow = ~have & (n > 0)
        a[grow] = acc[grow] / n[grow][:, None]
        have |= grow
    return a


def bake_maps(hi, low, m):
    """The original's maps onto the low mesh's fresh UVs (Cycles, selected to active): base colour and roughness through
    an emission shader, the normal in tangent space with the original's normal map in it. Writes textures/
    RM_Orangutan_{Albedo,Normal,Roughness}.png and wires the low mesh with them."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = BAKE_SAMPLES
    bk = sc.render.bake
    bk.use_selected_to_active = True
    bk.margin = 0
    bk.use_clear = True
    _, hn = wire(hi, "hi", m)
    hnt = hi.data.materials[0].node_tree
    emit = hnt.nodes.new("ShaderNodeEmission")
    lmat = bpy.data.materials.new("bake target")
    lmat.use_nodes = True
    target = lmat.node_tree.nodes.new("ShaderNodeTexImage")
    lmat.node_tree.nodes.active = target
    low.data.materials.clear()
    low.data.materials.append(lmat)
    baked = {}
    activate(low, hi)

    def bake_once(size, cs, kind, ext, dist):
        tmp = bpy.data.images.new("bake pass", size, size, alpha=False)
        tmp.colorspace_settings.name = cs
        target.image = tmp
        bk.cage_extrusion, bk.max_ray_distance = ext, dist
        bpy.ops.object.bake(type=kind, normal_space="TANGENT")
        a = np.empty(size * size * 4, np.float32)
        tmp.pixels.foreach_get(a)
        bpy.data.images.remove(tmp)
        return a.reshape(size, size, 4)

    def surface(node_out=None):
        for l in list(hnt.links):
            if l.to_node == hn["out"] or l.to_node == emit:
                hnt.links.remove(l)
        if node_out is None:
            hnt.links.new(hn["bsdf"].outputs[0], hn["out"].inputs["Surface"])
            return
        if node_out != "white":
            hnt.links.new(node_out, emit.inputs["Color"])
        hnt.links.new(emit.outputs[0], hn["out"].inputs["Surface"])

    hits = {}

    def hit_masks(size):
        if size not in hits:
            surface("white")
            emit.inputs["Color"].default_value = (1, 1, 1, 1)
            hits[size] = [bake_once(size, "Non-Color", "EMIT", e, d)[..., 0] > .5 for e, d in BAKE_RAYS]
        return hits[size]

    for key, size, cs, kind in (("basecolor", TEX, "sRGB", "Albedo"), ("roughness", TEX_R, "Non-Color", "Roughness"),
                                ("normal", TEX, "Non-Color", "Normal")):
        masks_ = hit_masks(size)
        surface(None if key == "normal" else hn["tex"][key].outputs[0])
        out, have, got = None, None, []
        for (ext, dist), hit in zip(BAKE_RAYS, masks_):
            a = bake_once(size, cs, "NORMAL" if key == "normal" else "EMIT", ext, dist)
            if out is None:
                out, have = a.copy(), hit.copy()
            else:
                add = hit & ~have
                out[add] = a[add]
                have |= add
            got.append(round(float(have.mean()), 4))
        out = dilate(out, have, MARGIN)
        out[..., 3] = 1
        img = bpy.data.images.new("RM_%s_%s" % (NAME, kind), size, size, alpha=False)
        img.colorspace_settings.name = cs
        img.pixels.foreach_set(out.ravel())
        log("  %s: texels baked after each pass %s" % (kind, got))
        img.filepath_raw = os.path.join(TEXTURES, "RM_%s_%s.png" % (NAME, kind))
        img.file_format = "PNG"
        img.save()
        baked[key] = img
        log("baked %s %d" % (kind, size))
    for l in list(hnt.links):
        if l.to_node == hn["out"]:
            hnt.links.remove(l)
    hnt.links.new(hn["bsdf"].outputs[0], hn["out"].inputs["Surface"])
    wire(low, "RM_" + NAME, baked)
    bpy.data.materials.remove(lmat)
    for img in baked.values():
        img.filepath = img.filepath_raw   # the blend points at textures/ (not packed)


def stage_prep():
    fresh()
    hi, fbx = load_source()
    m = maps(fbx)
    low, before = make_low(hi)
    bake_maps(hi, low, m)
    hi.hide_render = True
    hi.hide_set(True)
    info = {"source_tris": before, "low_tris": tris(low.data), "scale": SCALE}
    json.dump(info, open(os.path.join(WORK, "orangutan_prep.json"), "w"))
    bpy.ops.wm.save_as_mainfile(filepath=work("prep"))
    log("prep saved", work("prep"))


# ------------------------------------------------------------------ pictures

def eevee(sc):
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = eng
            return eng
        except TypeError:
            continue
    sc.render.engine = "BLENDER_WORKBENCH"
    return "BLENDER_WORKBENCH"


def light_rig(sc):
    """A plain studio: white ground colour, a key sun and a soft fill (for every picture of this script)."""
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("studio")
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (1, 1, 1, 1)
    bg.inputs["Strength"].default_value = .55
    sc.world = w
    for name, rot, e in (("key", (math.radians(50), 0, math.radians(-35)), 3.2),
                         ("fill", (math.radians(65), 0, math.radians(140)), 1.0)):
        ld = bpy.data.lights.new(name, "SUN")
        ld.energy = e
        ld.angle = math.radians(8)
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = rot
        sc.collection.objects.link(lo)


def persp_cam(sc, name, target, direction, dist, lens=50):
    cd = bpy.data.cameras.new(name)
    cd.lens = lens
    cd.clip_end = 500
    cam = bpy.data.objects.new(name, cd)
    sc.collection.objects.link(cam)
    d = Vector(direction).normalized()
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    return cam


def shoot(sc, cam, path, res=(900, 900)):
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.film_transparent = False
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(path)
    W, H = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(H, W, 4)
    bpy.data.images.remove(im)
    return a


def save_rgba(a, path):
    H, W = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), W, H, alpha=True)
    im.pixels.foreach_set(a.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def side_by_side(panels, path, gap=8):
    H = max(p.shape[0] for p in panels)
    W = sum(p.shape[1] for p in panels) + gap * (len(panels) - 1)
    out = np.ones((H, W, 4), dtype=np.float32)
    x = 0
    for p in panels:
        out[H - p.shape[0]:, x:x + p.shape[1]] = p
        x += p.shape[1] + gap
    save_rgba(out, path)


def stage_compare():
    """Before / after the lightening at the same spots - the face, a hand, a foot, the fur on a shoulder, the whole."""
    bpy.ops.wm.open_mainfile(filepath=work("prep"))
    sc = bpy.context.scene
    hi = bpy.data.objects[NAME + " hi"]
    low = bpy.data.objects[NAME]
    eng = eevee(sc)
    light_rig(sc)
    spots = {"face": ((0, -.75, 4.5), (-.4, -1, .15), 2.6), "hand": ((3.7, -.6, .7), (.35, -1, .2), 4.2),
             "cuff": ((3.3, -.5, 2.1), (.5, -1, .3), 3.2),
             "foot": ((.95, 0, .2), (.5, -1, .5), 2.4), "fur": ((1.5, .2, 3.4), (.7, -1, .45), 3.0),
             "whole": ((0, 0, 2.5), (-.6, -1, .25), 15.0)}
    for k, (t, d, dist) in spots.items():
        cam = persp_cam(sc, "c_" + k, t, d, dist)
        panels = []
        for show in (hi, low):
            for o in (hi, low):
                o.hide_render = o is not show
            panels.append(shoot(sc, cam, os.path.join(WORK, "cmp_%s.png" % k)))
        side_by_side(panels, os.path.join(STILLS, "lighten_%s.png" % k))
    hi.hide_render = True
    log("compare pictures (%s): stills/lighten_*.png (left original %d tris | right %d tris)"
        % (eng, tris(hi.data), tris(low.data)))


# ------------------------------------------------------------------ rig

# how far from its own line a bone may reach over the skin (m): the heat's weights are kept only inside these (the
# forearm and the hand far: the fur cuff at the wrist grew with the hand, a collar up to 1.1 m off the hand's line)
REACH = {"root": 0, "hips": 1.7, "spine_01": 1.8, "spine_02": 1.8, "spine_03": 1.7, "neck_01": 1.2, "head": 1.15,
         "clavicle": .9, "upperarm": .78, "lowerarm": 1.05, "hand": 1.25, "thumb": .42, "index": .42, "middle": .42,
         "ring": .42, "thigh": .8, "calf": .62, "foot": .55, "ball": .45}
FINGERS = ("thumb", "index", "middle", "ring")
FUR = .14          # the fur's spatial blend radius (m): a tuft takes the weights of the skin it lies on
FWD = Vector((0, -1, 0))
UP = Vector((0, 0, 1))
# Unity's HumanBodyBones for each bone (the avatar maps these by name; little fingers are left empty - three fingers)
HUMANOID = {"hips": "Hips", "spine_01": "Spine", "spine_02": "Chest", "spine_03": "UpperChest", "neck_01": "Neck",
            "head": "Head", "clavicle": "Shoulder", "upperarm": "UpperArm", "lowerarm": "LowerArm", "hand": "Hand",
            "thigh": "UpperLeg", "calf": "LowerLeg", "foot": "Foot", "ball": "Toes",
            "thumb_01": "ThumbProximal", "thumb_02": "ThumbIntermediate", "thumb_03": "ThumbDistal",
            "index_01": "IndexProximal", "index_02": "IndexIntermediate", "index_03": "IndexDistal",
            "middle_01": "MiddleProximal", "middle_02": "MiddleIntermediate", "middle_03": "MiddleDistal",
            "ring_01": "RingProximal", "ring_02": "RingIntermediate", "ring_03": "RingDistal"}


def order():
    """J's names (with the right side), parents before children."""
    names = list(mirrored())
    par = parents()
    done, out = set(), []
    while len(out) < len(names):
        for n in names:
            if n not in done and (n not in par or par[n] in done):
                out.append(n)
                done.add(n)
    return out


def parents():
    out = {}
    for k, p in PARENT.items():
        out[k] = p
        if k.endswith("_l"):
            out[k[:-2] + "_r"] = p[:-2] + "_r" if p.endswith("_l") else p
    return out


def build_armature():
    JJ = mirrored()
    par = parents()
    ad = bpy.data.armatures.new(NAME + "_rig")
    arm = bpy.data.objects.new(NAME + "_rig", ad)
    bpy.context.scene.collection.objects.link(arm)
    ad.display_type = "STICK"
    activate(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = ad.edit_bones
    for n in order():
        h, t = JJ[n]
        b = eb.new(n)
        b.head, b.tail = h, t
        d = (t - h).normalized()
        b.align_roll(FWD if abs(d.z) > .7 else UP)
        if n in par:
            b.parent = eb[par[n]]
            b.use_connect = (eb[par[n]].tail - h).length < 1e-4
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def seg_dist(P, a, b):
    """Distance from points P to segment a-b, and the share along it."""
    a, b = np.array(a[:]), np.array(b[:])
    ab = b - a
    u = np.clip(((P - a) @ ab) / max(ab @ ab, 1e-9), 0, 1)
    return np.linalg.norm(P - (a + u[:, None] * ab), axis=1), u


def base_of(n):
    return n[:-2] if n.endswith(("_l", "_r")) else n


def reach_of(n):
    base = base_of(n)
    if base in REACH:
        return REACH[base]
    return REACH[base.rsplit("_", 1)[0]] if base.rsplit("_", 1)[0] in REACH else .5


def finger_of(n):
    b = base_of(n)
    return b.split("_")[0] if b.split("_")[0] in FINGERS else None


def weights_matrix(ob):
    names = [g.name for g in ob.vertex_groups]
    nv = len(ob.data.vertices)
    W = np.zeros((nv, len(names)))
    for v in ob.data.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    return names, W


def write_weights(ob, names, W):
    for j, n in enumerate(names):
        g = ob.vertex_groups[n]
        g.remove(list(range(len(W))))
        for i in np.nonzero(W[:, j])[0]:
            g.add([int(i)], float(W[i, j]), "REPLACE")


def edges_of(me):
    return np.array([tuple(e.vertices) for e in me.edges])


def smooth_masked(W, E, A, passes, k=.5):
    deg = np.bincount(E.ravel(), minlength=len(W)).astype(float)
    for _ in range(passes):
        S = np.zeros_like(W)
        np.add.at(S, E[:, 0], W[E[:, 1]])
        np.add.at(S, E[:, 1], W[E[:, 0]])
        W = W + k * (S / np.maximum(deg, 1)[:, None] - W)
        W *= A
        W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    return W


def spatial_smooth(P, W, A, still, radius=FUR, passes=3):
    """Each vertex's weights blended with every vertex within `radius` in space, not only along the surface: a fur
    tuft lying over the skin (joined to it only at its root) takes the skin's weights under it, so the two bend
    together instead of the skin poking through. `still` vertices (the fingers, which touch each other) are left."""
    from mathutils.kdtree import KDTree
    kd = KDTree(len(P))
    for i, p in enumerate(P):
        kd.insert(p, i)
    kd.balance()
    rows, cols, ws = [], [], []
    for i, p in enumerate(P):
        if still[i]:
            continue
        for _, j, d in kd.find_range(p, radius):
            rows.append(i)
            cols.append(j)
            ws.append(math.exp(-(d / (radius * .5)) ** 2))
    rows, cols, ws = np.array(rows), np.array(cols), np.array(ws)
    move = ~still
    for _ in range(passes):
        N = np.zeros_like(W)
        tot = np.bincount(rows, weights=ws, minlength=len(P))
        for j in range(W.shape[1]):
            N[:, j] = np.bincount(rows, weights=ws * W[cols, j], minlength=len(P))
        N /= np.maximum(tot, 1e-9)[:, None]
        N *= A
        N /= np.maximum(N.sum(1, keepdims=True), 1e-9)
        W[move] = N[move]
    return W


def masks(P, names, JJ):
    """Which bone may move which skin (0..1): within its reach of its own line, on its own side; the trunk's bones off
    the arms and the legs, the arm's bones off the trunk, the head off the chest, the thighs off the belly; every
    finger's bones only on the skin nearest that finger (the fat fingers touch: the heat lets them share)."""
    S = smooth01
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    ax = np.abs(x)
    A = np.zeros((len(P), len(names)))
    nearest = {}
    for s, sx in (("l", 1), ("r", -1)):
        D = []
        for f in FINGERS:
            d = np.full(len(P), np.inf)
            for k in ("_01_", "_02_", "_03_"):
                h, t = JJ[f + k + s]
                d = np.minimum(d, seg_dist(P, h, t)[0])
            D.append(d)
        nearest[s] = np.argmin(np.array(D), axis=0)
    for j, n in enumerate(names):
        h, t = JJ[n]
        d, u = seg_dist(P, h, t)
        r = reach_of(n)
        if r <= 0:
            continue
        m = S((r - d) / (.35 * r))
        if n.endswith("_l"):
            m *= S((x + .02) / .1)
        if n.endswith("_r"):
            m *= S((-x + .02) / .1)
        base = base_of(n)
        if base in ("hips", "spine_01", "spine_02", "spine_03", "neck_01", "head"):
            m *= S((1.75 - ax) / .3)                         # not out along the arms
        if base == "hips":
            m *= S((z - 1.05) / .25)                         # not down the legs
        if base in ("spine_01", "spine_02", "spine_03"):
            m *= S((z - 1.75) / .25)
        if base == "head":
            m *= S((z - 3.7) / .2)                           # not the chest under the chin
        if base == "clavicle":
            m *= S((z - 3.0) / .3)
        if base == "upperarm":
            m *= S((ax - .95) / .2)
        if base == "lowerarm":
            m *= S((ax - 1.6) / .2)
        if base == "thigh":
            m *= S((2.35 - z) / .25) * (1 - S((z - 1.9) / .2) * S((-.15 - y) / .2))   # not the belly
        if base in ("calf", "foot", "ball"):
            m *= S((1.35 - z) / .2)
        f = finger_of(n)
        if f:
            s = n[-1]
            m *= (nearest[s] == FINGERS.index(f))
            m *= S((ax - 2.7) / .15)
        A[:, j] = m
    return A


def finger_skin(P, names, col, JJ, W, A):
    """The fat fingers' skin by its place along each finger (12-21: the heat left the backs of the fingers, which lie
    a third of a metre behind the bones, on the hand; a curled finger tore its own back off): past its knuckle a
    finger's skin (nearest that finger, within its reach) is its bones' alone, shared out by the nearest bone."""
    for s, sx in (("l", 1), ("r", -1)):
        side = P[:, 0] * sx > 2.7
        chains = []
        for f in FINGERS:
            bones = ["%s_0%d_%s" % (f, k, s) for k in (1, 2, 3)]
            ds = np.array([seg_dist(P, *JJ[b])[0] for b in bones])
            chains.append((bones, ds))
        D = np.array([ds.min(0) for _, ds in chains])
        nearest = np.argmin(D, 0)
        for fi, (bones, ds) in enumerate(chains):
            r = reach_of(bones[0])
            h1, t1 = (np.array(v[:]) for v in JJ[bones[0]])
            along = (P - h1) @ ((t1 - h1) / np.linalg.norm(t1 - h1))
            g = smooth01((along + .05) / .25) * smooth01((r - D[fi]) / .1)
            g[~(side & (nearest == fi))] = 0
            sel = g > 0
            if not sel.any():
                continue
            cur = W[sel][:, [col[b] for b in bones]].sum(1)
            T = np.maximum(cur, g[sel])
            inv = 1 / np.maximum(ds[:, sel], 1e-3) ** 4
            share = (inv / inv.sum(0)).T
            rest = np.maximum(1 - cur, 1e-9)
            Ws = W[sel]
            Ws *= ((1 - T) / rest)[:, None]
            Ws[:, [col[b] for b in bones]] = T[:, None] * share
            W[sel] = Ws
            for b in bones:
                A[sel, col[b]] = np.maximum(A[sel, col[b]], g[sel])


def stage_rig():
    bpy.ops.wm.open_mainfile(filepath=work("prep"))
    low = bpy.data.objects[NAME]
    arm = build_armature()
    activate(arm, low)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    JJ = mirrored()
    names, W = weights_matrix(low)
    for b in arm.data.bones:
        if b.name not in names:
            low.vertex_groups.new(name=b.name)
    names, W = weights_matrix(low)
    P = np.array([tuple(v.co) for v in low.data.vertices])
    E = edges_of(low.data)
    empty0 = int((W.sum(1) < 1e-6).sum())
    A = masks(P, names, JJ)
    col = {n: i for i, n in enumerate(names)}
    A[:, col["root"]] = 0
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    # skin no bone may move (out of every reach: the outer toes, a fold by the elbow) moves as the nearest skin that
    # one does (12-21: given to its nearest bone alone, a lone vertex by the elbow tore out of the trunk's fur)
    lone = A.max(1) < .05
    li = np.nonzero(lone)[0]
    if len(li):
        ok = np.nonzero(~lone)[0]
        nn = ok[np.argmin(((P[li, None, :] - P[None, ok, :]) ** 2).sum(-1), 1)]
        A[li] = A[nn]
    W *= A
    empty = W.sum(1) < 1e-6
    W[empty] = A[empty]
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    if len(li):
        W[li] = W[nn]
    # the head: above the chin's line (at the back, down to the nape) it is the head's alone. The heat and the fur blend
    # gave the cheek pads and the hair over the ears to the shoulders: a turned head tore them off (12-21)
    # Under it a band the neck shares (the beard under the chin, the hair over the nape), so a turned head twists it
    # instead of tearing at one line. Below the ears the head is only its middle: the shoulders' fur rises to z 4.3
    # beside it (12-21: given to the head, it was dragged off the shoulders)
    x, y, z = P.T
    z0 = 3.8 + .6 * smooth01((y + .2) / .9)
    lat = np.maximum(smooth01((1.0 - np.abs(x)) / .25), smooth01((z - 4.45) / .15))
    h = smooth01((z - z0) / .3) * lat
    nk_mask = smooth01((z - z0 + .55) / .45) * smooth01((1.25 - np.abs(x)) / .3)
    nk = .7 * nk_mask * (1 - h)
    others = np.ones(len(names))
    others[[col["head"], col["neck_01"]]] = 0
    A = A * (1 - h[:, None] * others[None, :])
    A[:, col["head"]] = np.maximum(A[:, col["head"]], h)
    A[:, col["neck_01"]] = np.maximum(A[:, col["neck_01"]], nk_mask)
    W = W * (1 - h - nk)[:, None]
    W[:, col["head"]] += h
    W[:, col["neck_01"]] += nk
    finger_skin(P, names, col, JJ, W, A)
    fingers = np.zeros(len(P), bool)
    for n in names:
        if finger_of(n):
            fingers |= A[:, col[n]] > 0
    W = spatial_smooth(P, W, A, fingers)
    W = smooth_masked(W, E, A, 6)
    np.put_along_axis(W, np.argsort(-W, axis=1)[:, 4:], 0.0, axis=1)
    W[W < .01] = 0
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    write_weights(low, names, W)
    low.data.update()
    # PITFALLS 153: every deform bone must weigh over 0.05 somewhere, or Unity drops it
    peak = {n: float(W[:, col[n]].max()) for n in names}
    weak = [n for n in names if n != "root" and peak[n] <= .05]
    if lone.any():
        log("out of every reach: %s" % [(tuple(round(float(c), 2) for c in P[i]), names[int(np.argmax(W[i]))])
                                        for i in np.nonzero(lone)[0][:12]])
    log("weights: %d bones, %d vertices (%d the heat left empty, %d out of every reach); weakest %s"
        % (len(names), len(P), empty0, int(lone.sum()),
           sorted(((round(v, 2), k) for k, v in peak.items() if k != "root"))[:6]))
    if weak:
        raise SystemExit("bones without weight: %s" % weak)
    json.dump({"peak": peak}, open(os.path.join(WORK, "orangutan_rig.json"), "w"), indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=work("rig"))
    log("rig saved", work("rig"))


# ------------------------------------------------------------------ pictures of the rig: weights, bones

PALETTE = {"root": (.5, .5, .5), "hips": (.85, .2, .2), "spine_01": (.95, .55, .1), "spine_02": (.95, .85, .1),
           "spine_03": (.6, .9, .2), "neck_01": (.1, .7, .7), "head": (.2, .4, .95), "clavicle": (.6, .3, .95),
           "upperarm": (.1, .9, .9), "lowerarm": (.9, .1, .5), "hand": (.35, .35, .35), "thumb": (1, .5, 0),
           "index": (.2, .8, .3), "middle": (.95, .95, .2), "ring": (.3, .3, 1), "thigh": (.2, .6, .2),
           "calf": (.95, .95, .3), "foot": (.4, .2, .7), "ball": (.9, .6, .6)}


def bone_colour(n):
    base = base_of(n)
    f = finger_of(n)
    if f:
        k = int(base[-1])
        c = tuple(v * (1.15 - .2 * k) for v in PALETTE[f])
    else:
        c = PALETTE.get(base, (.5, .5, .5))
    if n.endswith("_r"):
        c = tuple(.6 * v for v in c)
    return tuple(min(1, v) for v in c)


def paint_weights(ob):
    names, W = weights_matrix(ob)
    C = np.array([bone_colour(n) for n in names])
    rgb = W @ C
    me = ob.data
    attr = me.color_attributes.get("weights") or me.color_attributes.new("weights", "FLOAT_COLOR", "POINT")
    data = np.ones((len(rgb), 4), dtype=np.float32)
    data[:, :3] = rgb
    attr.data.foreach_set("color", data.ravel())
    me.color_attributes.active_color = attr
    return attr


def stage_weight_pictures():
    bpy.ops.wm.open_mainfile(filepath=work("rig"))
    sc = bpy.context.scene
    low = bpy.data.objects[NAME]
    paint_weights(low)
    white_world(sc)
    sh = sc.display.shading
    sh.color_type = "VERTEX"
    sh.light = "FLAT"
    views = {"front": ((0, -1, .15), 15), "side": ((1, 0, .1), 15), "back": ((-.5, 1, .4), 15),
             "hand": ((.3, -1, -.2), 5.5)}
    panels = []
    for k, (d, dist) in views.items():
        t = (3.6, -.6, .8) if k == "hand" else (0, .1, 2.4)
        cam = persp_cam(sc, "w_" + k, t, d, dist)
        panels.append(shoot(sc, cam, os.path.join(WORK, "w_%s.png" % k), (800, 800)))
    side_by_side(panels, os.path.join(STILLS, "weights.png"))
    mat = bpy.data.materials.new("stick")
    mat.diffuse_color = (.9, .05, .05, 1)
    arm = bpy.data.objects[NAME + "_rig"]
    for b in arm.data.bones:
        h, t = b.head_local, b.tail_local
        L = (t - h).length
        bpy.ops.mesh.primitive_cylinder_add(radius=.03, depth=L, location=(h + t) / 2)
        c = bpy.context.active_object
        c.rotation_euler = (t - h).to_track_quat("Z", "Y").to_euler()
        c.data.materials.append(mat)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=.055, location=h)
        bpy.context.active_object.data.materials.append(mat)
    sh.color_type = "MATERIAL"
    sh.light = "STUDIO"
    sh.show_xray = True
    sh.xray_alpha = .3
    skin = bpy.data.materials.new("skin")
    skin.diffuse_color = (.75, .55, .4, 1)
    low.data.materials.append(skin)
    for p in low.data.polygons:
        p.material_index = len(low.data.materials) - 1
    panels = []
    for k, d, c, size in (("front", (0, -1, 0), (0, 0, 2.6), 9.6), ("side", (1, 0, 0), (0, 0, 2.6), 9.6),
                          ("hand_front", (0, -1, 0), (3.6, -.6, .8), 3.4), ("hand_out", (1, 0, 0), (3.6, -.6, .8), 3.4),
                          ("hand_r_front", (0, -1, 0), (-3.6, -.5, .8), 3.4), ("hand_r_out", (-1, 0, 0), (-3.6, -.5, .8), 3.4)):
        cd = bpy.data.cameras.new("o")
        cd.type = "ORTHO"
        cd.ortho_scale = size
        cam = bpy.data.objects.new("o_" + k, cd)
        sc.collection.objects.link(cam)
        dd = Vector(d).normalized()
        cam.location = Vector(c) + dd * 20
        cam.rotation_euler = (-dd).to_track_quat("-Z", "Y").to_euler()
        panels.append(shoot(sc, cam, os.path.join(WORK, "b_%s.png" % k), (900, 900)))
    side_by_side(panels, os.path.join(STILLS, "bones.png"))
    log("weights and bones pictures: stills/weights.png, stills/bones.png")


# ------------------------------------------------------------------ bend tests

X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
# the grey box (RoyalMenagerieBuilder.Devices.cs Orangutans): the palm a 1.6 m square 5.1 m / 11.1 m ahead of the
# device's root, its shoulders 3.6 m up
GOAL = {"palm": 1.6, "sit_height": 4.0}


def pose_reset(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
        pb.scale = Vector((1, 1, 1))
    bpy.context.view_layer.update()


def frame(pb):
    """The world rotation a bone's own (basis) turns and shifts are taken in, as its parents stand now."""
    if pb.parent:
        rest = pb.parent.bone.matrix_local.to_3x3().inverted() @ pb.bone.matrix_local.to_3x3()
        return pb.parent.matrix.to_3x3() @ rest
    return pb.bone.matrix_local.to_3x3()


def turn(arm, name, axis, deg):
    """Turn a bone about a world axis, about its own head, on top of what it and its parents have."""
    bpy.context.view_layer.update()
    pb = arm.pose.bones[name]
    ax = (frame(pb).inverted() @ Vector(axis)).normalized()
    pb.rotation_quaternion = Quaternion(ax, math.radians(deg)) @ pb.rotation_quaternion
    bpy.context.view_layer.update()


def move_world(arm, name, delta):
    bpy.context.view_layer.update()
    pb = arm.pose.bones[name]
    pb.location = pb.location + frame(pb).inverted() @ Vector(delta)
    bpy.context.view_layer.update()


def fit_angle(arm, name, axis, f, lo=-70, hi=70):
    """The turn about a world axis that brings f() nearest 0 (2 degree steps, then 0.1)."""
    pb = arm.pose.bones[name]
    q0 = pb.rotation_quaternion.copy()

    def at(deg):
        pb.rotation_quaternion = q0
        turn(arm, name, axis, deg)
        return abs(f())
    best = min((at(d), d) for d in range(lo, hi + 1, 2))
    c = best[1]
    best = min([best] + [(at(d / 10), d / 10) for d in range((c - 2) * 10, (c + 2) * 10 + 1)])
    at(best[1])
    return best[1]


def bone_dir(arm, name):
    pb = arm.pose.bones[name]
    return (pb.tail - pb.head).normalized()


def aim(arm, name, direction):
    """Turn a bone (the least turn) so it points along a world direction."""
    cur = bone_dir(arm, name)
    q = cur.rotation_difference(Vector(direction).normalized())
    ax, ang = q.to_axis_angle()
    if ang > 1e-6:
        turn(arm, name, ax, math.degrees(ang))


def palm_normal(arm, s):
    """The palm's outward normal, as the hand stands now: at rest across the knuckle row and down the fingers, on
    the side the fingers curl to (front and in, measured off the mesh)."""
    pb = arm.pose.bones["hand_" + s]
    JJ = mirrored()
    row = JJ["index_01_" + s][0] - JJ["ring_01_" + s][0]
    down = (JJ["middle_03_" + s][1] - JJ["middle_01_" + s][0]).normalized()
    n0 = down.cross(row).normalized() if s == "l" else row.cross(down).normalized()
    local = pb.bone.matrix_local.to_3x3().inverted() @ n0
    return (pb.matrix.to_3x3() @ local).normalized()


def curl(arm, s, deg, thumb):
    """Every finger joint folded toward the palm by `deg`; the thumb (which stands out in front of the palm) folded
    by `thumb` across it, toward the middle finger's second joint."""
    for f in FINGERS[1:]:
        for k in ("01", "02", "03"):
            n = "%s_%s_%s" % (f, k, s)
            ax = bone_dir(arm, n).cross(palm_normal(arm, s)).normalized()
            turn(arm, n, ax, deg * (.8 if k == "01" else 1.0))
    if not thumb:
        return
    target = arm.pose.bones["middle_02_" + s].head.copy()
    for k in ("01", "02", "03"):
        n = "thumb_%s_%s" % (k, s)
        pb = arm.pose.bones[n]
        ax = bone_dir(arm, n).cross((target - pb.head).normalized())
        if ax.length > 1e-4:
            turn(arm, n, ax.normalized(), thumb * (.5 if k == "01" else 1.0))


def palm_to(arm, s, want):
    """Twist the forearm and the hand (half each) about the forearm so the palm faces `want`."""
    w = Vector(want).normalized()
    axis = bone_dir(arm, "lowerarm_" + s)
    a = fit_angle(arm, "lowerarm_" + s, axis, lambda: 1 - palm_normal(arm, s).dot(w), -180, 180)
    pb = arm.pose.bones["lowerarm_" + s]
    turn(arm, pb.name, axis, -a / 2)
    fit_angle(arm, "hand_" + s, bone_dir(arm, "hand_" + s), lambda: 1 - palm_normal(arm, s).dot(w), -120, 120)


# the grey box sits each orangutan on its step's floor with its legs folded in front (RoyalMenagerieBuilder.Devices.cs
# Orangutans: legs 0.7 m high lying forward, the body 3.6 m, the shoulders 3.55 m up): the hips come down until the
# seat and the folded legs rest on the floor (found once, stage_poses)
SIT = {"drop": 1.25}


def knee_hinge(arm, s):
    """The knee's hinge in the world, as the thigh stands now (at rest world X: the knee bends the shin back)."""
    pb = arm.pose.bones["thigh_" + s]
    R = pb.matrix.to_3x3() @ pb.bone.matrix_local.to_3x3().inverted()
    return (R @ Vector(X)).normalized()


def fold_leg(arm, s, thigh_dir, shin_dir, foot_dir):
    """A leg folded on the floor, cross-legged: the thigh out along thigh_dir, twisted about its own line until the
    knee's hinge lets the shin fold onto shin_dir, the knee bent until it does, the foot laid along foot_dir."""
    aim(arm, "thigh_" + s, thigh_dir)
    t = bone_dir(arm, "thigh_" + s)
    want = t.cross(Vector(shin_dir).normalized()).normalized()
    fit_angle(arm, "thigh_" + s, t, lambda: 1 - knee_hinge(arm, s).dot(want), -180, 180)
    sd = Vector(shin_dir).normalized()
    fit_angle(arm, "calf_" + s, knee_hinge(arm, s), lambda: 1 - bone_dir(arm, "calf_" + s).dot(sd), -10, 170)
    aim(arm, "foot_" + s, foot_dir)


def reach(arm, s, wrist, pole):
    """The arm's two bones turned so the wrist comes to a world point, the elbow out toward `pole` (two-bone IK)."""
    up, lo = arm.pose.bones["upperarm_" + s], arm.pose.bones["lowerarm_" + s]
    a, b = up.length, lo.length
    S = up.head.copy()
    T = Vector(wrist)
    d = max(min((T - S).length, (a + b) * .999), abs(a - b) + 1e-3)
    u = (T - S).normalized()
    along = (a * a - b * b + d * d) / (2 * d)
    p = Vector(pole) - u * Vector(pole).dot(u)
    E = S + u * along + p.normalized() * math.sqrt(max(a * a - along * along, 0.0))
    aim(arm, up.name, E - S)
    aim(arm, lo.name, T - E)


def pose_sit(arm, body=None, arms=True):
    """Sat on the floor at its step's end: the legs folded in front (cross-legged), the trunk leaning back a little
    (the belly out), the face level, the hands laid palm down on the floor in front of the knees (raised until no
    finger goes through the floor)."""
    pose_reset(arm)
    move_world(arm, "hips", (0, 0, -SIT["drop"]))
    turn(arm, "spine_01", X, -6)
    turn(arm, "spine_02", X, -4)
    turn(arm, "neck_01", X, 5)
    turn(arm, "head", X, 5)
    for s, sx in (("l", 1), ("r", -1)):
        fold_leg(arm, s, (.62 * sx, -.76, -.1), (-.86 * sx, .3, -.02), (-.35 * sx, -.9, -.05))
        if body is not None:
            # rolled about its own line until it lies on its outer edge, sole in (no toe through the floor)
            fit_angle(arm, "foot_" + s, bone_dir(arm, "foot_" + s),
                      lambda: 5.0 - float(posed_verts(body.low)[body.part["foot_" + s], 2].min()), -90, 90)
    if not arms:
        return
    for s, sx in (("l", 1), ("r", -1)):
        knee = arm.pose.bones["calf_" + s].head.copy()
        lift = 0.0
        for _ in range(3):
            pb = arm.pose.bones
            for n in ("upperarm_", "lowerarm_", "hand_") + tuple(f + "_0%d_" % k for f in FINGERS for k in (1, 2, 3)):
                pb[n + s].rotation_quaternion = Quaternion()
            bpy.context.view_layer.update()
            reach(arm, s, knee + Vector((.25 * sx, -.55, .55 + lift)), (sx, .6, 0))
            aim(arm, "hand_" + s, (.12 * sx, -.88, -.45))
            palm_to(arm, s, (0, 0, -1))
            curl(arm, s, 12, 0)
            if body is None:
                break
            low = float(posed_verts(body.low)[body.part["hand_" + s], 2].min())
            if low > .0:
                break
            lift += .03 - low


def seat_on_floor(arm, body):
    """SIT's drop: the hips lowered until the seat's and the legs' lowest skin is just on the floor."""
    pose_sit(arm, body, arms=False)
    P = posed_verts(body.low)
    SIT["drop"] += float(P[body.seat | body.legs, 2].min()) - .02
    pose_sit(arm, body, arms=False)
    return round(SIT["drop"], 3)


def pose_offer(arm, body=None, cup=0.0):
    """Sat, both hands held out in front at chest height, palms up (cup > 0: the fingers folded into a bowl)."""
    pose_sit(arm, body, arms=False)
    for s, sx in (("l", 1), ("r", -1)):
        aim(arm, "clavicle_" + s, (.94 * sx, -.34, .05))
        aim(arm, "upperarm_" + s, (.28 * sx, -.86, -.42))
        aim(arm, "lowerarm_" + s, (.06 * sx, -.97, -.2))
        aim(arm, "hand_" + s, (0, -.96, -.28))
        palm_to(arm, s, (0, 0, 1))
        if cup:
            curl(arm, s, cup, cup * .6)


def pose_overhead(arm, body=None):
    """Sat, both arms raised straight over the head (the shoulders' and the armpits' worst stretch)."""
    pose_sit(arm, body, arms=False)
    for s, sx in (("l", 1), ("r", -1)):
        aim(arm, "clavicle_" + s, (.85 * sx, .05, .52))
        aim(arm, "upperarm_" + s, (.28 * sx, .05, .96))
        aim(arm, "lowerarm_" + s, (.1 * sx, -.12, .99))
        aim(arm, "hand_" + s, (.05 * sx, -.25, .97))


def pose_look(arm, body=None):
    """Sat, the head turned to its left and down a little (toward a board beside it)."""
    pose_sit(arm, body)
    turn(arm, "neck_01", Z, 18)
    turn(arm, "head", Z, 28)
    turn(arm, "head", X, 8)


def posed_verts(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    e = ob.evaluated_get(dg)
    me = e.to_mesh()
    a = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", a)
    e.to_mesh_clear()
    return a.reshape(-1, 3)


class Body:
    """The rest mesh and its weights, to measure a pose by: edge stretch, the seat, the palms."""

    def __init__(self, low):
        self.low = low
        names, W = weights_matrix(low)
        self.names, self.W = names, W
        self.col = {n: i for i, n in enumerate(names)}
        self.P0 = np.array([tuple(v.co) for v in low.data.vertices])
        self.E = edges_of(low.data)
        self.palm = {s: W[:, self.col["hand_" + s]] > .5 for s in "lr"}
        legs = ["hips"] + ["%s_%s" % (b, s) for b in ("thigh", "calf", "foot", "ball") for s in "lr"]
        self.legs = W[:, [self.col[n] for n in legs]].sum(1) > .5
        self.seat = (W[:, self.col["hips"]] + W[:, self.col["thigh_l"]] + W[:, self.col["thigh_r"]]) > .5
        self.part = {}
        for key, bones in (("thigh", ["thigh_l"]), ("shoulder", ["upperarm_l", "clavicle_l"]), ("head", ["head"]),
                           ("foot_l", ["foot_l", "ball_l"]), ("foot_r", ["foot_r", "ball_r"])):
            self.part[key] = W[:, [self.col[n] for n in bones]].sum(1) > .5
        for side in "lr":
            bones = ["hand_" + side] + [n for n in names if n.endswith("_" + side) and finger_of(n)]
            self.part["hand_" + side] = W[:, [self.col[n] for n in bones]].sum(1) > .3
        self.part["hand"] = self.part["hand_l"]
        self.part["legs"] = self.legs

    def centre(self, key=None):
        P = posed_verts(self.low)
        return Vector(P[self.part[key]].mean(0) if key else (P.min(0) + P.max(0)) / 2)

    def stretch(self):
        """Edge length posed / rest: the worst stretch and squash, where (rest point) and whose bone."""
        P = posed_verts(self.low)
        E = self.E
        L0 = np.linalg.norm(self.P0[E[:, 0]] - self.P0[E[:, 1]], axis=1)
        L1 = np.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1)
        r = L1 / np.maximum(L0, 1e-6)

        def where(i):
            v = E[i, 0]
            return [round(float(c), 2) for c in self.P0[v]], self.names[int(np.argmax(self.W[v]))]
        hi, lo = int(np.argmax(r)), int(np.argmin(r))
        return {"p99": round(float(np.percentile(r, 99)), 2), "max": round(float(r[hi]), 2), "max_at": where(hi),
                "p1": round(float(np.percentile(r, 1)), 2), "min": round(float(r[lo]), 2), "min_at": where(lo)}

    def sit(self):
        """The seat's height (the lowest skin of the hips and thighs), the head's top over it, the front, the lowest
        skin of all (under 0: through the floor)."""
        P = posed_verts(self.low)
        seat = float(P[self.seat, 2].min())
        return {"seat": round(seat, 3), "head_top": round(float(P[:, 2].max()), 3),
                "sitting_height": round(float(P[:, 2].max()) - seat, 3), "front": round(float(P[:, 1].min()), 3),
                "lowest": round(float(P[:, 2].min()), 3)}

    def palms(self):
        P = posed_verts(self.low)
        out = {}
        for s in "lr":
            q = P[self.palm[s]]
            c = q.mean(0)
            out[s] = {"centre": [round(float(v), 2) for v in c], "span_x": round(float(np.ptp(q[:, 0])), 2),
                      "span_y": round(float(np.ptp(q[:, 1])), 2)}
        return out


def ground(sc):
    bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, 0))
    g = bpy.context.active_object
    m = bpy.data.materials.new("ground")
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (.92, .92, .92, 1)
    bsdf.inputs["Roughness"].default_value = .9
    g.data.materials.append(m)
    return g


def stage_poses():
    bpy.ops.wm.open_mainfile(filepath=work("rig"))
    sc = bpy.context.scene
    arm = bpy.data.objects[NAME + "_rig"]
    low = bpy.data.objects[NAME]
    hi = bpy.data.objects.get(NAME + " hi")
    if hi:
        hi.hide_render = True
    eevee(sc)
    light_rig(sc)
    ground(sc)
    body = Body(low)
    pose_reset(arm)
    report = {"rest": {"sit": body.sit(), "palms": body.palms()}}
    report["sit_drop"] = seat_on_floor(arm, body)
    log("sitting: hips down %.2f m" % report["sit_drop"])
    poses = {
        "sit_folded": lambda: pose_sit(arm, body),
        "offer_palms": lambda: pose_offer(arm, body),
        "cup_grip": lambda: pose_offer(arm, body, 55),
        "arms_up": lambda: pose_overhead(arm, body),
        "head_turn": lambda: pose_look(arm, body),
    }
    # (focus, direction, distance, lens): far = game distance on the whole body, near = the bend up close
    cams = {
        "sit_folded": ((None, (-.7, -1, .3), 17, 35), ("legs", (.3, -1, .12), 8.0, 40)),
        "offer_palms": ((None, (-.7, -1, .45), 18, 35), ("hand", (.8, -.5, .9), 6.5, 50)),
        "cup_grip": ((None, (-.7, -1, .45), 18, 35), ("hand", (1, -.35, .3), 6.0, 50)),
        "arms_up": ((None, (-.7, -1, .2), 19, 35), ("shoulder", (1, -.7, .1), 6.5, 50)),
        "head_turn": ((None, (-.5, -1, .25), 15, 35), ("head", (-.35, -1, .2), 5.0, 50)),
    }
    for name, setp in poses.items():
        setp()
        targets = [body.centre(focus) for focus, _, _, _ in cams[name]]
        for k, (focus, d, dist, lens), t in zip(("far", "near"), cams[name], targets):
            cam = persp_cam(sc, "%s_%s" % (name, k), t, d, dist, lens)
            pose_reset(arm)
            panels = [shoot(sc, cam, os.path.join(WORK, "p_%s_%s_0.png" % (name, k)))]
            setp()
            panels.append(shoot(sc, cam, os.path.join(WORK, "p_%s_%s_1.png" % (name, k))))
            side_by_side(panels, os.path.join(STILLS, "bend_%s_%s.png" % (name, k)))
        report[name] = {"stretch": body.stretch(), "sit": body.sit()}
        if name in ("offer_palms", "cup_grip"):
            report[name]["palms"] = body.palms()
        log("%s: %s" % (name, json.dumps(report[name])))
    report["goal"] = GOAL
    json.dump(report, open(os.path.join(HERE, "stills", "bend_numbers.json"), "w"), indent=1)
    pose_reset(arm)
    log("bend pictures: stills/bend_*_{far,near}.png (left: rest), numbers stills/bend_numbers.json")


# ------------------------------------------------------------------ export

def stage_export():
    bpy.ops.wm.open_mainfile(filepath=work("rig"))
    arm = bpy.data.objects[NAME + "_rig"]
    low = bpy.data.objects[NAME]
    for o in list(bpy.data.objects):
        if o not in (arm, low):
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    pose_reset(arm)
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=False, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    fresh()
    bpy.ops.import_scene.fbx(filepath=FBX)
    a = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    m = next(o for o in bpy.data.objects if o.type == "MESH")
    bones = [b.name for b in a.data.bones]
    groups = {g.name for g in m.vertex_groups}
    hum = {}
    for b in bones:
        base = base_of(b)
        if base in HUMANOID:
            side = {"_l": "Left", "_r": "Right"}.get(b[-2:], "")
            hum[b] = side + HUMANOID[base]
    out = {"bones": len(bones), "tris": tris(m.data), "groups_missing": [b for b in bones if b not in groups and b != "root"],
           "size": [round(v, 2) for v in m.dimensions], "anims": len(bpy.data.actions), "humanoid": hum,
           "unmapped": [b for b in bones if b not in hum]}
    json.dump(out, open(os.path.join(HERE, "stills", "fbx_check.json"), "w"), indent=1)
    log("export: %s  bones %d, tris %d, missing %s, size %s, anims %d, unmapped %s"
        % (FBX, out["bones"], out["tris"], out["groups_missing"], out["size"], out["anims"], out["unmapped"]))


# ------------------------------------------------------------------ trip: beat ⑥'s hand trip as one clip (12-21)
#
# Phase 2 (the user, by the production session: "이 맵은 애니메이션이 생명이다 사실적인 움직임과 애니메이션 그에따른 웃긴장면
# ... 공부한 후 어떻게 움직일 지 연구 후 애니메이션을 넣는다"): one trip of a hand on the device's own times, the motion
# worked out from the anatomy (NOTES.md 2단계). A trip starts when someone gets in a palm (OrangutanHand.startedAt),
# so the clip is HandTrip long and is to be SAMPLED at (now - startedAt). The palm follows HandPath's shape exactly;
# the body leans and turns only as far as the arms need to reach it. The test's palms are placed where this model's
# arms reach (the grey box's are 5.1 / 11.1 m out, out of any orangutan's reach: NOTES.md 2단계).

ANIM = os.path.join(HERE, "anim_test")
TRIP_FBX = os.path.join(ANIM, "Orangutan_trip.fbx")
FPS = 30
# RoyalMenagerieTimes (read 12-21): the palm shuts HandJoin after someone gets in, carries them over HandPass, opens
# HandReopen, comes back HandBack; HandLeg rises straight up to HandOver over the higher end, across, straight down.
HAND_JOIN, HAND_PASS, HAND_REOPEN, HAND_BACK, HAND_OVER = .5, 3.6, .4, 1.2, 2.0
TRIP = HAND_JOIN + HAND_PASS + HAND_REOPEN + HAND_BACK    # 5.7 s
TRIP_FRAMES = int(round(TRIP * FPS))                      # 171
STEP_UP = 1.1                                             # StepY: the next step up
STEP_X = (-2.5, 2.7)          # the test's steps: the one up on its right (x under -2.5), the one down on its left
PALM_X, HOME_Y = 1.45, -2.5   # the test's palms: on its own step, 2.5 m ahead, 1.45 m to each side


def t_ease(k):
    k = min(max(k, 0.0), 1.0)
    return k * k * (3 - 2 * k)


def hand_leg(k, a, b):
    """RoyalMenagerieTimes.HandLeg (z up here)."""
    high = max(a.z, b.z) + HAND_OVER
    s = t_ease(k)
    q = 1 - s
    p1, p2 = Vector((a.x, a.y, high)), Vector((b.x, b.y, high))
    return q ** 3 * a + 3 * q * q * s * p1 + 3 * q * s * s * p2 + s ** 3 * b


def hand_path(u, home, drop):
    """RoyalMenagerieTimes.HandPath."""
    if u < HAND_JOIN:
        return home.copy()
    u -= HAND_JOIN
    if u < HAND_PASS:
        return hand_leg(u / HAND_PASS, home, drop)
    u -= HAND_PASS
    if u < HAND_REOPEN:
        return drop.copy()
    u -= HAND_REOPEN
    return hand_leg(u / HAND_BACK, drop, home)


def trip_curve(keys, u):
    """Value at u of (time, value) keys, smoothstep between them (holds are flat)."""
    if u <= keys[0][0]:
        return keys[0][1]
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if u <= t1:
            return v0 + (v1 - v0) * t_ease((u - t0) / (t1 - t0))
    return keys[-1][1]


# the fingers (deg, every joint; thumb apart): the open offering cup, the HOOK grip in HandJoin (NOTES 2단계: long
# fingers, a short weak thumb - the fingers close round the rider, the thumb hardly does), held, opened flat to let
# them off, cupped again on the way home. 38 a joint (about 110 in all) stands the fingers up round the rider like
# the grey box's finger rim; 62 (the first try) shut a fist the rider stood on top of
CURL = ((0, 12), (.12, 14), (.5, 38), (4.1, 38), (4.5, 4), (5.0, 4), (5.7, 12))
THUMB = ((0, 4), (.5, 10), (4.1, 10), (4.5, 0), (5.7, 4))
# the palm tipped toward the drop's far side as it opens (deg), the head's curious tilt watching them go
POUR = ((0, 0), (4.1, 0), (4.35, 12), (4.6, 0))
TILT = ((0, 0), (4.3, 0), (4.6, 12), (5.2, 12), (5.6, 0))


def trip_ground(P):
    P = np.atleast_2d(P)
    return np.where(P[:, 0] < STEP_X[0], STEP_UP, np.where(P[:, 0] > STEP_X[1], -STEP_UP, 0.0))


def twist_palm(arm, s, want):
    """The forearm and then the hand twisted about their own lines so the palm faces `want` (half on the forearm,
    the rest on the hand) - the same as palm_to, worked out instead of searched."""
    w = Vector(want).normalized()
    for n, k in (("lowerarm_" + s, .5), ("hand_" + s, 1.0)):
        axis = bone_dir(arm, n)
        nrm = palm_normal(arm, s)
        a, b = nrm - axis * nrm.dot(axis), w - axis * w.dot(axis)
        if a.length < 1e-4 or b.length < 1e-4:
            continue
        turn(arm, n, axis, math.degrees(math.atan2(axis.dot(a.cross(b)), a.dot(b))) * k)


def face(arm):
    """The face's forward line and a point between the eyes, as the head stands now."""
    pb = arm.pose.bones["head"]
    R = pb.matrix.to_3x3() @ pb.bone.matrix_local.to_3x3().inverted()
    return (R @ Vector((0, -1, 0))).normalized(), pb.head + R @ Vector((0, -.45, .35))


def look_at(arm, target, most=55.0):
    """The neck and then the head turned toward a point (the neck 40 %, the head most of the rest: the eyes do the
    last of it)."""
    for n, k in (("neck_01", .4), ("head", .65)):
        f, eye = face(arm)
        q = f.rotation_difference((Vector(target) - eye).normalized())
        ax, ang = q.to_axis_angle()
        ang = min(math.degrees(ang), most)
        if ang > .05:
            turn(arm, n, ax, ang * k)


def stage_trip():
    """The clip: a right-hand trip posed frame by frame (the palm on HandPath's shape, the left palm kept still on
    its home, the trunk bent and turned only as far as the arms need), baked to keys on the deform bones, checked
    (the palm on the path, nothing under the floor, stretch), exported."""
    os.makedirs(ANIM, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=work("rig"))
    sc = bpy.context.scene
    sc.render.fps = FPS
    arm = bpy.data.objects[NAME + "_rig"]
    low = bpy.data.objects[NAME]
    hi = bpy.data.objects.get(NAME + " hi")
    if hi:
        bpy.data.objects.remove(hi, do_unlink=True)
    mods = [m for m in low.modifiers if m.type == "ARMATURE"]

    def mesh(on):
        for m in mods:
            m.show_viewport = on
    body = Body(low)
    pose_reset(arm)
    drop_sit = seat_on_floor(arm, body)
    pose_sit(arm, body, arms=False)
    sit_q = {pb.name: pb.rotation_quaternion.copy() for pb in arm.pose.bones}
    sit_l = {pb.name: pb.location.copy() for pb in arm.pose.bones}
    # the palm's middle (in the hand bone's frame), how far its back (`half`: the palm lies face up, its back on the
    # floor) and its face (`face_d`: where a rider stands) are from it, off the rest mesh
    P0, centre, half, face_d = body.P0, {}, {}, {}
    pose_reset(arm)
    for s in "lr":
        q = P0[body.palm[s]]
        c = Vector(q.mean(0))
        hb = arm.data.bones["hand_" + s]
        centre[s] = hb.matrix_local.inverted() @ c
        d = (q - np.array(c)) @ np.array(palm_normal(arm, s))
        half[s], face_d[s] = float(-d.min()), float(d.max())
    reach_len = {s: arm.pose.bones["upperarm_" + s].length + arm.pose.bones["lowerarm_" + s].length for s in "lr"}
    to_wrist = {s: (Vector(arm.data.bones["hand_" + s].head_local) - arm.data.bones["hand_" + s].matrix_local
                    @ centre[s]).length for s in "lr"}
    home = {"r": Vector((-PALM_X, HOME_Y, 0.0)), "l": Vector((PALM_X, HOME_Y, 0.0))}
    drop = Vector((-3.4, HOME_Y + 1.1, STEP_UP))
    log("sitting drop %.2f, palm half-thickness %s, arm %s, wrist to palm middle %s"
        % (drop_sit, {k: round(v, 2) for k, v in half.items()}, {k: round(v, 2) for k, v in reach_len.items()},
           {k: round(v, 2) for k, v in to_wrist.items()}))

    def palm_mid(s):
        return arm.pose.bones["hand_" + s].matrix @ centre[s]

    def floor_point(s, u):
        """Where the palm's back should be: on HandPath (right) or still at home (left)."""
        return hand_path(u, home["r"], drop) if s == "r" else home["l"].copy()

    def target(s, u):
        return floor_point(s, u) + Vector((0, 0, half[s]))   # the palm's middle: its back on the floor

    def base(flex, twist):
        for pb in arm.pose.bones:
            pb.rotation_quaternion = sit_q[pb.name]
            pb.location = sit_l[pb.name]
        bpy.context.view_layer.update()
        for n, k in (("spine_01", .3), ("spine_02", .35), ("spine_03", .35)):
            turn(arm, n, X, flex * k)
            turn(arm, n, Z, twist * k)

    def clavicles(u):
        """The collar bones turned a little (12 %) from where they rest toward their hand: the shoulder follows the
        reach. More opened the skin between the right collar bone and the neck (two points 1 cm apart weighted 0.63
        clavicle / 0.67 neck: 14-21 times, a 37 cm tear, when it started from the offering pose's 27 deg forward)."""
        for s in "lr":
            pb = arm.pose.bones["clavicle_" + s]
            d = (target(s, u) - pb.head).normalized()
            aim(arm, pb.name, bone_dir(arm, pb.name).lerp(d, .12))

    def hand_line(s, t):
        """The hand's line as the pose lays it: out from the shoulder, a little down."""
        h = t - arm.pose.bones["upperarm_" + s].head
        return Vector((h.x, h.y, -.15 * h.length)).normalized()

    def first_wrist(s, t):
        return t - hand_line(s, t) * to_wrist[s]

    def shortfall(u, flex, twist):
        base(flex, twist)
        clavicles(u)
        out = -9.0
        for s in "lr":
            S = arm.pose.bones["upperarm_" + s].head
            out = max(out, (first_wrist(s, target(s, u)) - S).length - .97 * reach_len[s])
        return out

    # pass 1: how far the trunk bends (and turns toward the carried hand) each frame, the least that lets both arms
    # reach; then smoothed in time
    mesh(False)
    flex_f, twist_f, short = [], [], []
    hips0 = arm.pose.bones["hips"].head.copy()
    for f in range(TRIP_FRAMES):
        u = f / FPS
        t = target("r", u) - hips0
        twist = max(-35.0, min(35.0, .3 * math.degrees(math.atan2(t.x, -t.y))))
        lo, hi_ = 0.0, 45.0
        if shortfall(u, lo, twist) > 0:
            if shortfall(u, hi_, twist) > 0:
                lo = hi_
            else:
                for _ in range(8):
                    m = (lo + hi_) / 2
                    if shortfall(u, m, twist) > 0:
                        lo = m
                    else:
                        hi_ = m
                lo = hi_
        flex_f.append(lo)
        twist_f.append(twist)
        short.append(max(0.0, shortfall(u, lo, twist)))
    k = 7
    pad = lambda a: [a[0]] * k + a + [a[-1]] * k
    flex_s = [max(sum(pad(flex_f)[i:i + 2 * k + 1]) / (2 * k + 1), flex_f[i] * .85) for i in range(TRIP_FRAMES)]
    twist_s = [sum(pad(twist_f)[i:i + 2 * k + 1]) / (2 * k + 1) for i in range(TRIP_FRAMES)]
    log("trunk bend %.1f..%.1f deg, turn %.1f..%.1f, arms short of the palm by up to %.2f m"
        % (min(flex_s), max(flex_s), min(twist_s), max(twist_s), max(short)))

    deform = [b.name for b in arm.data.bones if b.use_deform]
    baked, rows, pawn, probe = [], [], [], {}
    check = ("hand_r", "middle_03_r", "hand_l", "head")
    for f in range(TRIP_FRAMES):
        u = f / FPS
        mesh(False)
        base(flex_s[f], twist_s[f])
        clavicles(u)
        lifted = {}
        for s, sx in (("l", 1), ("r", -1)):
            chain = ["upperarm_" + s, "lowerarm_" + s, "hand_" + s] + \
                    ["%s_%s_%s" % (g, k, s) for g in FINGERS for k in ("01", "02", "03")]
            lift = 0.0
            for _ in range(4):
                for n in chain:
                    arm.pose.bones[n].rotation_quaternion = sit_q[n]
                bpy.context.view_layer.update()
                t = target(s, u) + Vector((0, 0, lift))
                wrist = first_wrist(s, t)
                for _ in range(3):
                    reach(arm, s, wrist, (sx * 1.0, .5, -.2))
                    aim(arm, "hand_" + s, hand_line(s, t))
                    twist_palm(arm, s, (0, 0, 1))
                    if s == "r" and trip_curve(POUR, u):
                        turn(arm, "hand_" + s, bone_dir(arm, "hand_" + s), -trip_curve(POUR, u))
                    wrist = wrist + (t - palm_mid(s))
                curl(arm, s, trip_curve(CURL, u) if s == "r" else 12.0, trip_curve(THUMB, u) if s == "r" else 4.0)
                # no finger through the floor: the whole hand raised until its lowest skin is just on it
                mesh(True)
                H = posed_verts(low)[body.part["hand_" + s]]
                mesh(False)
                gap = float((H[:, 2] - trip_ground(H[:, :2])).min())
                if gap >= .005:
                    break
                lift += .02 - gap
            lifted[s] = lift
        # the gaze leads the hand by 0.3 s; after the drop it watches the rider step off, head tilted, then home
        if u < 4.4:
            look = palm_mid("r") if u < .1 else target("r", u + .3)
        elif u < 5.3:
            look = drop + Vector((0, 0, .8))
        else:
            look = target("r", u + .3)
        look_at(arm, look)
        tilt = trip_curve(TILT, u)
        if tilt:
            turn(arm, "head", face(arm)[0], -tilt)
        bpy.context.view_layer.update()
        baked.append({n: arm.convert_space(pose_bone=arm.pose.bones[n], matrix=arm.pose.bones[n].matrix,
                                           from_space="POSE", to_space="LOCAL").copy() for n in deform})
        # the rider (the film's stand-in pawn): on the right palm, then stepped down onto the step as it opens
        top = palm_mid("r") + palm_normal(arm, "r") * face_d["r"]
        on_step = drop + Vector((-1.2, 0, 0))   # stepped off the palm, away from the ape
        if u < 4.1:
            pawn.append(([round(c, 4) for c in top], [round(c, 4) for c in palm_normal(arm, "r")]))
        elif u < 4.5:
            k2 = t_ease((u - 4.1) / .4)
            p = top.lerp(on_step, k2) + Vector((0, 0, .35 * math.sin(math.pi * k2)))
            pawn.append(([round(c, 4) for c in p], [0, 0, 1]))
        else:
            pawn.append(([round(c, 4) for c in on_step], [0, 0, 1]))
        if f % 15 == 0:
            probe[f] = {n: [round(c, 4) for c in arm.pose.bones[n].tail] for n in check}
        mesh(True)
        P = posed_verts(low)
        under = P[:, 2] - trip_ground(P[:, :2])
        row = {"f": f, "u": round(u, 3), "flex": round(flex_s[f], 1), "twist": round(twist_s[f], 1),
               "palm_off_path_m": round((palm_mid("r") - target("r", u) - Vector((0, 0, lifted["r"]))).length, 3),
               "left_palm_drift_m": round((palm_mid("l") - target("l", u) - Vector((0, 0, lifted["l"]))).length, 3),
               "lift_r": round(lifted["r"], 3), "lift_l": round(lifted["l"], 3),
               "lowest": round(float(under.min()), 3),
               "lowest_bone": body.names[int(np.argmax(body.W[int(np.argmin(under))]))]}
        if f % 2 == 0:
            st = body.stretch()
            row["p99"], row["max"], row["max_at"] = st["p99"], st["max"], st["max_at"]
        rows.append(row)
    # how far this model reaches at all: the palm's middle from the trunk's middle, sat, bent 45 deg forward, on the floor
    base(45.0, 0.0)
    S = arm.pose.bones["upperarm_r"].head
    flat = math.sqrt(max((reach_len["r"] + to_wrist["r"]) ** 2 - (S.z - half["r"]) ** 2, 0.0))
    mesh(True)
    pose_reset(arm)
    arm.animation_data_create()
    arm.animation_data.action = bpy.data.actions.new("RM_Orangutan_Trip")
    last = {}
    for f in list(range(TRIP_FRAMES)) + [TRIP_FRAMES]:
        mats = baked[min(f, TRIP_FRAMES - 1)] if f < TRIP_FRAMES else baked[0]
        for n in deform:
            pb = arm.pose.bones[n]
            loc, q, scl = mats[n].decompose()
            if n in last and last[n].dot(q) < 0:
                q = -q
            last[n] = q
            pb.location, pb.rotation_quaternion, pb.scale = loc, q, scl
            for path in ("location", "rotation_quaternion", "scale"):
                pb.keyframe_insert(path, frame=f, group=n)
    sc.frame_start, sc.frame_end = 0, TRIP_FRAMES
    sc.frame_set(0)
    st_rows = [r for r in rows if "p99" in r]
    out = {"fps": FPS, "frames": TRIP_FRAMES, "seconds": TRIP, "sit_drop_m": drop_sit,
           "palm_home_r": list(home["r"]), "palm_home_l": list(home["l"]), "drop": list(drop),
           "trunk_bend_deg": [round(min(flex_s), 1), round(max(flex_s), 1)],
           "trunk_turn_deg": [round(min(twist_s), 1), round(max(twist_s), 1)],
           "arms_short_m": round(max(short), 3),
           "palm_off_path_max_m": max(r["palm_off_path_m"] for r in rows),
           "left_palm_drift_max_m": max(r["left_palm_drift_m"] for r in rows),
           "palm_lift_max_m": {"r": max(r["lift_r"] for r in rows), "l": max(r["lift_l"] for r in rows)},
           "lowest_under_floor_m": min(r["lowest"] for r in rows),
           "lowest_at": min(rows, key=lambda r: r["lowest"]),
           "stretch_p99_max": max(r["p99"] for r in st_rows), "stretch_worst": max(st_rows, key=lambda r: r["max"]),
           "reach_floor_from_middle_bent45_m": round(-S.y + flat, 2),
           "grey_palms_from_middle_m": [5.1, 11.1], "probe": probe}
    json.dump(out, open(os.path.join(ANIM, "orangutan_trip_numbers.json"), "w"), indent=1)
    json.dump({"pawn": pawn, "path": [list(target("r", f / FPS)) for f in range(TRIP_FRAMES)], "rows": rows},
              open(os.path.join(ANIM, "orangutan_trip_track.json"), "w"))
    log("trip: %s" % json.dumps({k: v for k, v in out.items() if k != "probe"}))
    bpy.ops.wm.save_as_mainfile(filepath=work("trip"))
    for o in list(bpy.data.objects):
        if o not in (arm, low):
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=TRIP_FBX, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                             bake_anim_simplify_factor=0.0, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    log("clip exported: %s" % TRIP_FBX)


# ------------------------------------------------------------------ film: the exported clip on its steps

def block(name, x0, x1, y0, y1, z0, z1, colour):
    bpy.ops.mesh.primitive_cube_add(size=1, location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    ob = bpy.context.active_object
    ob.name = name
    ob.scale = (x1 - x0, y1 - y0, z1 - z0)
    m = bpy.data.materials.new(name)
    bsdf = next(x for x in m.node_tree.nodes if x.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = colour
    bsdf.inputs["Roughness"].default_value = .9
    ob.data.materials.append(m)
    return ob


def plain(name, colour, emit=False):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    if emit:
        for x in list(nt.nodes):
            if x.type != "OUTPUT_MATERIAL":
                nt.nodes.remove(x)
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs["Color"].default_value = colour
        nt.links.new(em.outputs[0], next(x for x in nt.nodes if x.type == "OUTPUT_MATERIAL").inputs[0])
    else:
        bsdf = next(x for x in nt.nodes if x.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Base Color"].default_value = colour
        bsdf.inputs["Roughness"].default_value = .6
    return m


def stand_in_pawn():
    """A plain white chess pawn, 1.3 m, its origin at its base's middle (the film's rider - not a model)."""
    root = bpy.data.objects.new("pawn", None)
    bpy.context.scene.collection.objects.link(root)
    m = plain("pawn", (.92, .9, .86, 1))
    parts = []
    bpy.ops.mesh.primitive_cylinder_add(radius=.42, depth=.16, location=(0, 0, .08))
    parts.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_cone_add(radius1=.32, radius2=.14, depth=.78, location=(0, 0, .55))
    parts.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_cylinder_add(radius=.24, depth=.06, location=(0, 0, .95))
    parts.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.24, location=(0, 0, 1.12))
    parts.append(bpy.context.active_object)
    for p in parts:
        p.data.materials.append(m)
        p.parent = root
        bpy.ops.object.shade_smooth()
    return root


def caption(cam):
    fc = bpy.data.curves.new("caption", "FONT")
    fc.font = bpy.data.fonts.load("C:/Windows/Fonts/malgun.ttf")
    fc.size = .045
    fc.body = " "
    ob = bpy.data.objects.new("caption", fc)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = cam
    hw = 18.0 / cam.data.lens                 # the frame's half width 1 m ahead (36 mm sensor, 16:9)
    ob.location = (-.95 * hw, -.88 * hw * 9 / 16, -1.0)   # the bottom left corner, off the animal
    fc.materials.append(plain("caption", (.05, .05, .05, 1), emit=True))
    return ob


def encode(frames_dir, n, path, res):
    """The PNG frames into an H.264 MP4 at FPS through the sequencer; returns the video's length read back (s)."""
    vs = bpy.data.scenes.new("encode")
    vs.render.fps = FPS
    vs.render.resolution_x, vs.render.resolution_y = res
    vs.render.resolution_percentage = 100
    se = vs.sequence_editor_create()
    strips = se.strips if hasattr(se, "strips") else se.sequences
    files = ["f_%04d.png" % f for f in range(n)]
    st = strips.new_image("frames", os.path.join(frames_dir, files[0]), 1, 1)
    for fn in files[1:]:
        st.elements.append(fn)
    vs.frame_start, vs.frame_end = 1, n
    ims = vs.render.image_settings
    if "media_type" in ims.bl_rna.properties:
        ims.media_type = "VIDEO"
    ims.file_format = "FFMPEG"
    vs.render.ffmpeg.format = "MPEG4"
    vs.render.ffmpeg.codec = "H264"
    vs.render.ffmpeg.constant_rate_factor = "HIGH"
    vs.render.use_file_extension = False
    vs.render.filepath = path
    bpy.ops.render.render(animation=True, scene=vs.name)
    clip = bpy.data.movieclips.load(path)
    secs = clip.frame_duration / clip.fps if clip.fps else None
    bpy.data.movieclips.remove(clip)
    bpy.data.scenes.remove(vs)
    return secs


def trip_phase(u):
    for t, n in ((HAND_JOIN, "쥐기 — 네 손가락 갈고리 쥐기"), (HAND_JOIN + HAND_PASS, "들어 옮겨 한 단 위에 내려놓기"),
                 (HAND_JOIN + HAND_PASS + HAND_REOPEN, "펴기 — 내려 줌"), (TRIP, "돌아오기")):
        if u < t:
            return n
    return "돌아오기"


def stage_trip_film():
    """The exported clip read back as Unity would get it (fps set again after the import), on its steps with a
    stand-in pawn riding the palm and the device's palm path drawn thin; two films (wide, close) and a contact sheet."""
    sc = fresh()
    bpy.ops.import_scene.fbx(filepath=TRIP_FBX, anim_offset=0.0)   # (its default 1 starts the clip on frame 1)
    sc.render.fps = FPS                    # the FBX import resets it
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    low = next(o for o in bpy.data.objects if o.type == "MESH")
    act = arm.animation_data.action if arm.animation_data else None
    num = json.load(open(os.path.join(ANIM, "orangutan_trip_numbers.json")))
    track = json.load(open(os.path.join(ANIM, "orangutan_trip_track.json")))
    imgs = {}
    for key, fn in (("basecolor", "Albedo"), ("normal", "Normal"), ("roughness", "Roughness")):
        imgs[key] = bpy.data.images.load(os.path.join(TEXTURES, "RM_%s_%s.png" % (NAME, fn)))
        imgs[key].colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
    wire(low, "RM_" + NAME, imgs)
    M = arm.matrix_world.copy()
    JJ0 = mirrored()
    JL = {n: (Vector(JJ0[n][1]) - Vector(JJ0[n][0])).length for n in JJ0}
    err = 0.0
    for fs, bones in num["probe"].items():
        sc.frame_set(int(fs))
        for n, want in bones.items():
            # FBX keeps no bone tails (the import guesses them): the point at the rig's own length along the bone
            got = M @ (arm.pose.bones[n].matrix @ Vector((0, JL[n], 0)))
            err = max(err, (got - Vector(want)).length)
    block("own step", -2.5, 2.7, -7, 3, -.6, 0.0, (.80, .77, .70, 1))
    block("step up", -9, -2.5, -7, 3, -.6, STEP_UP, (.74, .71, .64, 1))
    block("step down", 2.7, 9, -7, 3, -.6 - STEP_UP, -STEP_UP, (.84, .81, .74, 1))
    pts = [Vector(p) for p in track["path"]]
    cu = bpy.data.curves.new("palm path", "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth = .025
    sp = cu.splines.new("POLY")
    sp.points.add(len(pts) - 1)
    for p, q in zip(sp.points, pts):
        p.co = (q.x, q.y, q.z, 1)
    po = bpy.data.objects.new("palm path", cu)
    sc.collection.objects.link(po)
    cu.materials.append(plain("palm path", (.25, .25, .25, 1)))
    pawn = stand_in_pawn()
    eevee(sc)
    light_rig(sc)
    if hasattr(sc, "eevee"):
        sc.eevee.taa_render_samples = 16
    res = (960, 540)
    films = {}
    for name, lens in (("wide", 32), ("near", 40)):
        cd = bpy.data.cameras.new(name)
        cd.lens = lens
        cd.clip_end = 300
        cam = bpy.data.objects.new(name, cd)
        sc.collection.objects.link(cam)
        cap = caption(cam)
        sc.camera = cam
        sc.render.resolution_x, sc.render.resolution_y = res
        sc.render.image_settings.file_format = "PNG"
        out_dir = os.path.join(WORK, "trip_film_" + name)
        os.makedirs(out_dir, exist_ok=True)
        for f in range(TRIP_FRAMES):
            sc.frame_set(f)
            (px, py, pz), nrm = track["pawn"][f]
            pawn.location = (px, py, pz)
            pawn.rotation_euler = Vector((0, 0, 1)).rotation_difference(Vector(nrm)).to_euler()
            if name == "wide":
                tgt = Vector((-.9, -1.3, 2.3))
                cam.location = tgt + Vector((-.55, -1, .32)).normalized() * 16
            else:   # from its front left: the carrying hand moves away to the right, never across the face
                tgt = Vector((-1.4, -1.6, 2.1)).lerp(Vector(track["path"][f]), .3)
                cam.location = tgt + Vector((.35, -1, .32)).normalized() * 11
            cam.rotation_euler = (tgt - cam.location).to_track_quat("-Z", "Y").to_euler()
            u = f / FPS
            cap.data.body = "%.2f s / %.1f   %s" % (u, TRIP, trip_phase(u))
            sc.render.filepath = os.path.join(out_dir, "f_%04d.png" % f)
            bpy.ops.render.render(write_still=True)
        path = os.path.join(ANIM, "orangutan_trip_%s.mp4" % name)
        films[name] = round(encode(out_dir, TRIP_FRAMES, path, res), 3)
        bpy.data.objects.remove(cap, do_unlink=True)
        log("film %s: %s (%.3f s)" % (name, path, films[name]))
    picks = (0.0, .25, .5, 1.0, 1.6, 2.2, 2.8, 3.4, 3.9, 4.1, 4.3, 4.5, 4.8, 5.1, 5.4, 5.65)
    tiles = []
    for u in picks:
        im = bpy.data.images.load(os.path.join(WORK, "trip_film_near", "f_%04d.png" % min(int(round(u * FPS)), TRIP_FRAMES - 1)))
        W, Hh = im.size
        tiles.append(np.array(im.pixels[:], dtype=np.float32).reshape(Hh, W, 4)[::2, ::2])
        bpy.data.images.remove(im)

    def row_of(panels, gap=6):
        H = max(p.shape[0] for p in panels)
        out = np.ones((H, sum(p.shape[1] for p in panels) + gap * (len(panels) - 1), 4), dtype=np.float32)
        x = 0
        for p in panels:
            out[H - p.shape[0]:, x:x + p.shape[1]] = p
            x += p.shape[1] + gap
        return out
    rows = [row_of(tiles[r * 4:(r + 1) * 4]) for r in range(4)]
    gap = np.ones((6, rows[0].shape[1], 4), dtype=np.float32)
    save_rgba(np.concatenate([x for r in reversed(rows) for x in (r, gap)][:-1], axis=0),
              os.path.join(ANIM, "orangutan_trip_sheet.png"))
    out = {"fbx_frames": list(act.frame_range) if act else None, "fps_after_import": sc.render.fps,
           "clip_readback_error_m": round(err, 4), "films_s": films, "sheet_times_s": list(picks)}
    json.dump(out, open(os.path.join(ANIM, "orangutan_film_check.json"), "w"), indent=1)
    log("film: %s" % out)


if __name__ == "__main__":
    want = set(ARGS) or {"all"}
    if "grid" in want:
        stage_grid()
    if want & {"prep", "all"}:
        stage_prep()
    if want & {"compare", "prep", "all"}:
        stage_compare()
    if want & {"rig", "all"}:
        stage_rig()
    if want & {"rig", "all", "wpics"}:
        stage_weight_pictures()
    if want & {"poses", "all"}:
        stage_poses()
    if want & {"export", "all"}:
        stage_export()
    if "trip" in want:
        stage_trip()
    if "film" in want:
        stage_trip_film()
