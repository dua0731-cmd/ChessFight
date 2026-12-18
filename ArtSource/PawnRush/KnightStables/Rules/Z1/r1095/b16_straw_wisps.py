"""R1072 B16 (12-16, the user in Unity, the hay stair's thrown bales: "건초가 생성 되고 떨어지는 효과가 지금 실사가 아니야
그 얇고 건초실을 미리 블렌더로 만들어서 떨어질 때 건초 부스러기 같은 느낌을 들게 해 ... 건초랑 미리 블렌더로 만든 건초실 효과를
실제 건초 색으로 해"): the loose straws the thrown bales shed and throw up as they land, made here, not drawn as flat
particles in Unity.

Z1_B16_straw_wisps, four small meshes in one FBX (Unity's particle system draws them as mesh particles, up to four
shapes; KnightStablesDressing.Hay.cs, Wisps):
  wisp_single  one stalk, 22 cm, bent at a node
  wisp_pair    two stalks crossing, 16 - 19 cm
  wisp_tuft    a little tuft: seven stalks splayed from a knot, 12 - 24 cm
  wisp_bits    four short broken bits, 4 - 8 cm, close together
Each stalk is a thin ribbon (1 cm wide, narrowing to its tip), two or three quads, its UVs across one of the eight bands
of z1_r1095_wisp.png: real dry hay - pale gold to straw, a few greener and a few browner stalks, each lighter to its tip
and with a darker node. Both faces built (a lit ribbon drawn from behind is dark). Pivot at the middle; metres.

    blender -b --factory-startup --python b16_straw_wisps.py
"""
import math
import os
import random

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..', '..'))
ASSET = 'Z1_B16_straw_wisps'
OUT = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z1', ASSET)
TEX = 'z1_r1095_wisp'
BANDS = 8
# Each vertex's sideways lean (made in step with bm.verts.new): a ribbon's normals bent out across it like a round stalk's, so
# a straw seen on its edge or tumbling is lit, not black (12-16 2nd: flat ribbons on edge drew dark in Unity).
LEAN = []


def hexc(h):
    h = h.lstrip('#')
    return [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]


def make_texture():
    """Eight bands across U, one stalk each; V runs root (0) to tip (1)."""
    import numpy as np
    n = 256
    pal = ['#D9B867', '#E4C77A', '#CFAA58', '#E9D08C', '#C9A24E', '#BFA25A', '#D6B66E', '#B8914A']   # a green-gold and a brown among them
    img = np.zeros((n, n, 3), np.float32)
    bw = n // BANDS
    v = np.linspace(0, 1, n)[:, None]
    rng = np.random.RandomState(1216)
    for b, c in enumerate(pal):
        u = (np.arange(bw) + .5) / bw
        across = (.78 + .22 * np.sin(u * np.pi))[None, :]                 # rounder in the middle of the stalk
        along = .9 + .16 * v                                              # lighter to the tip
        node = 1 - .28 * np.exp(-((v - rng.uniform(.3, .6)) / .012) ** 2)  # a darker node
        streak = 1 + .05 * np.sin(u[None, :] * 9 + b)                     # fine lengthwise streaks
        img[:, b * bw:(b + 1) * bw] = np.array(hexc(c), np.float32) * (across * along * node * streak)[..., None]
    h, w, _ = img.shape
    im = bpy.data.images.new(TEX, w, h, alpha=False)
    px = np.ones((h, w, 4), np.float32)
    px[:, :, :3] = np.clip(img, 0, 1)
    im.pixels.foreach_set(px.ravel())
    os.makedirs(OUT, exist_ok=True)
    im.filepath_raw = os.path.join(OUT, TEX + '.png')
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def stalk(bm, uvl, rng, root, direction, length, width, bend):
    """A ribbon from `root` along `direction`, `length` long, `width` wide at the root and a third of it at the tip, bent
    by `bend` radians at each of its two joints (about a random axis across it)."""
    d = Vector(direction).normalized()
    side = d.cross(Vector((0, 0, 1)))
    if side.length < .1:
        side = d.cross(Vector((1, 0, 0)))
    side.normalize()
    twist = rng.uniform(-.45, .45)                         # lying mostly flat
    side = side * math.cos(twist) + d.cross(side) * math.sin(twist)
    band = rng.randrange(BANDS)
    u0, u1 = band / BANDS + .01, (band + 1) / BANDS - .01
    v0 = rng.uniform(0, .3)
    segs = 3
    pts, dirs = [Vector(root)], d.copy()
    for s in range(segs):
        axis = side.cross(dirs).normalized() if s else side
        dirs = (dirs + axis * math.tan(bend * rng.uniform(-1, 1)) * .5 + side * rng.uniform(-.15, .15) * bend).normalized()
        pts.append(pts[-1] + dirs * (length / segs))
    ring = []
    for i, p in enumerate(pts):
        t = i / segs
        w = width * (1 - .66 * t) * .5
        ring.append((bm.verts.new(p - side * w), bm.verts.new(p + side * w), v0 + t * (1 - v0)))
        LEAN.extend((-side, side))
    for i in range(segs):
        a0, a1, va = ring[i]
        b0, b1, vb = ring[i + 1]
        f = bm.faces.new((a0, a1, b1, b0))
        for lp, uv in zip(f.loops, ((u0, va), (u1, va), (u1, vb), (u0, vb))):
            lp[uvl].uv = uv
    # its back: its own corners, a hair behind (a lit ribbon is dark from behind if it is one sided)
    back = []
    for a, b_, v in ring:
        back.append((bm.verts.new(a.co), bm.verts.new(b_.co), v))
        LEAN.extend((-side, side))
    for i in range(segs):
        a0, a1, va = back[i]
        b0, b1, vb = back[i + 1]
        f = bm.faces.new((b0, b1, a1, a0))
        for lp, uv in zip(f.loops, ((u0, vb), (u1, vb), (u1, va), (u0, va))):
            lp[uvl].uv = uv


def wisp(name, build, seed):
    rng = random.Random(seed)
    LEAN.clear()
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.verify()
    build(bm, uvl, rng)
    # pivot at the middle of its box
    lo = Vector((min(v.co.x for v in bm.verts), min(v.co.y for v in bm.verts), min(v.co.z for v in bm.verts)))
    hi = Vector((max(v.co.x for v in bm.verts), max(v.co.y for v in bm.verts), max(v.co.z for v in bm.verts)))
    mid = (lo + hi) * .5
    for v in bm.verts:
        v.co -= mid
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    normals = []
    for poly in me.polygons:
        for li in poly.loop_indices:
            lean = LEAN[me.loops[li].vertex_index]
            normals.append(tuple((poly.normal + lean * .3).normalized()))
    me.normals_split_custom_set(normals)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def rand_dir(rng, up=.35):
    a = rng.uniform(0, 2 * math.pi)
    z = rng.uniform(-up, up)
    r = math.sqrt(1 - z * z)
    return (math.cos(a) * r, math.sin(a) * r, z)


def single(bm, uvl, rng):
    stalk(bm, uvl, rng, (0, 0, 0), (1, 0, .05), .22, .011, .35)


def pair(bm, uvl, rng):
    stalk(bm, uvl, rng, (-.08, -.02, 0), (1, .25, .02), .19, .010, .3)
    stalk(bm, uvl, rng, (-.06, .05, .004), (1, -.35, -.02), .16, .009, .35)


def tuft(bm, uvl, rng):
    for i in range(7):
        a = i / 7 * 2 * math.pi + rng.uniform(-.3, .3)
        d = (math.cos(a) * .35 + 1, math.sin(a) * .5, rng.uniform(-.1, .1))
        stalk(bm, uvl, rng, (rng.uniform(-.01, .01), rng.uniform(-.01, .01), rng.uniform(-.01, .01)), d,
              rng.uniform(.12, .24), rng.uniform(.008, .011), .4)


def bits(bm, uvl, rng):
    for i in range(4):
        stalk(bm, uvl, rng, (rng.uniform(-.04, .04), rng.uniform(-.04, .04), rng.uniform(-.01, .01)), rand_dir(rng),
              rng.uniform(.04, .08), rng.uniform(.008, .012), .2)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    make_texture()
    mat = bpy.data.materials.new(TEX)
    obs = [wisp('wisp_single', single, 1), wisp('wisp_pair', pair, 2), wisp('wisp_tuft', tuft, 3), wisp('wisp_bits', bits, 4)]
    for i, ob in enumerate(obs):
        ob.data.materials.append(mat)
        ob.location = (i * .5, 0, 0)          # apart in the file; Unity uses each mesh alone
    bpy.ops.object.select_all(action='DESELECT')
    for ob in obs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, ASSET + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=False,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    tris = sum(sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in obs)
    print('b16 export: Z1/%s  %d triangles in %d meshes' % (ASSET, tris, len(obs)))


build()
