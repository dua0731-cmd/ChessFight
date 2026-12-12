"""Z3_A07 straw pile, made by hand in Blender (no AI 3D; peer request 12-11, user "1 2 진행해").

A low mound with clumps of straw on it, like the picture Z3_A07_straw_pile.png: each clump is a fan of tapered, drooping
blades. Size 1.2 (x) x 0.4 (up) x 1.0 (depth), origin at the base centre. The colours come from the picture; the texture
is a strip atlas of straw streaks that run along each blade.

Run (CPU only, no GPU):
  blender -b --factory-startup --python z3_straw_pile.py -- [--out <dir>] [--seed 7] [--render 1]
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
NAME = 'Z3_A07_straw_pile'
PICTURE = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Z3_tack_bridge_gate', NAME + '.png')
SIZE_X, SIZE_H, SIZE_Y = 1.2, 0.4, 1.0
STRIPS = 8            # texture atlas: 8 vertical strips, each blade uses one


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opt = {}
    for i in range(0, len(a) - 1, 2):
        opt[a[i].lstrip('-')] = a[i + 1]
    return opt


def picture_colours():
    """Dark, mid and light straw from the picture's non-white pixels (luminance bands)."""
    img = bpy.data.images.load(PICTURE)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)[:, :3]
    bpy.data.images.remove(img)
    keep = px[(px.min(axis=1) < 0.85)]                       # not the white background
    lum = keep @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    order = np.argsort(lum)
    band = lambda a, b: keep[order[int(a * len(order)):int(b * len(order))]].mean(axis=0)
    return band(0.05, 0.25), band(0.40, 0.60), band(0.85, 0.98)


def straw_texture(path, dark, mid, light, res=256, seed=7):
    """Streaks along V (the blade's length), one strip per U eighth; a lighter middle rib per strip, darker edges."""
    rnd = np.random.default_rng(seed)
    u = (np.arange(res) + 0.5) / res
    streak = np.zeros(res, dtype=np.float32)
    for f, amp in ((6, 0.35), (13, 0.25), (29, 0.2), (57, 0.15)):            # thin fibres across U
        streak += amp * np.sin(2 * math.pi * (f * u + rnd.random()))
    local = (u * STRIPS) % 1.0                                                # 0..1 across one strip
    rib = 1.0 - np.abs(local - 0.5) * 2.0                                    # 1 in the middle, 0 at the edges
    t = np.clip(0.45 + 0.35 * rib + 0.18 * streak, 0.0, 1.0)[:, None]        # 0 dark .. 1 light
    base = np.where(t < 0.5, dark + (mid - dark) * (t / 0.5), mid + (light - mid) * ((t - 0.5) / 0.5))
    v = (np.arange(res) + 0.5) / res
    shade = 0.82 + 0.18 * np.minimum(1.0, v * 2.0)                           # a little darker toward the blade root (v 0)
    col = shade[:, None, None] * base[None, :, :]                            # rows = v, columns = u
    col = col + rnd.normal(0, 0.012, col.shape).astype(np.float32)
    rgba = np.concatenate([np.clip(col, 0, 1), np.ones((res, res, 1), np.float32)], axis=2)
    img = bpy.data.images.new(NAME + '_BaseColor', res, res, alpha=False)
    img.pixels[:] = rgba.reshape(-1)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return img


def mound_height(x, y):
    """The low dome under the clumps: 0 at the ellipse edge, 0.22 in the middle."""
    r = (x / (SIZE_X * 0.46)) ** 2 + (y / (SIZE_Y * 0.46)) ** 2
    return 0.22 * max(0.0, 1.0 - r) ** 0.7


def add_mound(bm, uv):
    rings, segs = 4, 14
    centre = bm.verts.new((0.0, 0.0, mound_height(0, 0)))
    ring_verts = []
    for i in range(1, rings + 1):
        f = i / rings
        ring = []
        for s in range(segs):
            a = 2 * math.pi * s / segs
            x, y = math.cos(a) * SIZE_X * 0.46 * f, math.sin(a) * SIZE_Y * 0.46 * f
            ring.append(bm.verts.new((x, y, mound_height(x, y) if i < rings else 0.0)))
        ring_verts.append(ring)
    faces = [bm.faces.new((centre, ring_verts[0][s], ring_verts[0][(s + 1) % segs])) for s in range(segs)]
    for i in range(rings - 1):
        a, b = ring_verts[i], ring_verts[i + 1]
        for s in range(segs):
            faces.append(bm.faces.new((a[s], b[s], b[(s + 1) % segs], a[(s + 1) % segs])))
    for f in faces:                                   # small planar UV near the strips' dark roots (reads as shade)
        for loop in f.loops:
            loop[uv].uv = (0.5 / STRIPS + loop.vert.co.x * 0.05, 0.05 + loop.vert.co.y * 0.05)


def add_blade(bm, uv, root, direction, length, width, lift, droop, strip):
    """A tapered blade from `root` along `direction` (unit, horizontal), rising `lift` then drooping `droop` at the tip."""
    side = Vector((-direction.y, direction.x, 0.0))
    segs = 5
    rows = []
    for i in range(segs + 1):
        t = i / segs
        h = lift * math.sin(t * math.pi * 0.55) - droop * t * t
        c = root + direction * (length * t) + Vector((0.0, 0.0, h))
        w = width * (0.35 + 0.65 * math.sin(math.pi * min(t, 0.999) ** 0.85) ** 0.6)     # a fat petal with a round tip
        rows.append((bm.verts.new(c),) if i == segs else (bm.verts.new(c - side * w / 2), bm.verts.new(c + side * w / 2)))
    u0, u1 = strip / STRIPS + 0.1 / STRIPS, (strip + 1) / STRIPS - 0.1 / STRIPS
    for i in range(segs):
        a, b = rows[i], rows[i + 1]
        v0, v1 = i / segs, (i + 1) / segs
        if len(b) == 2:
            f = bm.faces.new((a[0], a[1], b[1], b[0]))
            uvs = ((u0, v0), (u1, v0), (u1, v1), (u0, v1))
        else:
            f = bm.faces.new((a[0], a[1], b[0]))
            uvs = ((u0, v0), (u1, v0), ((u0 + u1) / 2, v1))
        for loop, t in zip(f.loops, uvs):
            loop[uv].uv = t


def build(seed):
    rnd = random.Random(seed)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    add_mound(bm, uv)
    # clumps: one big in the middle-back, a ring of mid ones, small ones at the rim (like the picture)
    clumps = [(0.05, 0.12, 1.0)]
    for k in range(6):
        a = k * 2 * math.pi / 6 + rnd.uniform(-0.3, 0.3)
        clumps.append((math.cos(a) * 0.26, math.sin(a) * 0.22, rnd.uniform(0.7, 0.85)))
    for k in range(11):
        a = k * 2 * math.pi / 11 + rnd.uniform(-0.2, 0.2)
        clumps.append((math.cos(a) * 0.42, math.sin(a) * 0.35, rnd.uniform(0.5, 0.65)))
    for cx, cy, s in clumps:
        base = mound_height(cx, cy)
        peak = min(SIZE_H - 0.02, base + 0.10 * s + 0.04)
        n = rnd.randint(6, 7)
        a0 = rnd.uniform(0, 2 * math.pi)
        for b in range(n):                            # the fan: drooping outward
            a = a0 + b * 2 * math.pi / n + rnd.uniform(-0.15, 0.15)
            d = Vector((math.cos(a), math.sin(a), 0.0))
            add_blade(bm, uv, Vector((cx, cy, peak)), d, length=rnd.uniform(0.15, 0.2) * s + 0.06, width=rnd.uniform(0.12, 0.15) * s + 0.03,
                      lift=0.02 * s, droop=max(0.02, peak - base * 0.6) * rnd.uniform(0.75, 0.95), strip=rnd.randrange(STRIPS))
        for b in range(3):                            # a few on top, shorter, to close the crown
            a = a0 + b * 2 * math.pi / 3 + 0.5
            d = Vector((math.cos(a), math.sin(a), 0.0))
            add_blade(bm, uv, Vector((cx, cy, peak + 0.005)), d, length=0.09 * s + 0.04, width=0.11 * s + 0.03,
                      lift=0.015 * s, droop=0.03 * s, strip=rnd.randrange(STRIPS))
    bm.normal_update()
    for f in bm.faces:                                # all faces up (the blades are one-sided; seen from above)
        if f.normal.z < 0:
            f.normal_flip()
    me = bpy.data.meshes.new(NAME)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(NAME, me)
    bpy.context.scene.collection.objects.link(ob)
    # fit to the stand-in exactly: 1.2 x 1.0 footprint, 0.4 high, origin at the base centre
    lo = Vector([min(v.co[i] for v in me.vertices) for i in range(3)])
    hi = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
    sx, sy, sz = SIZE_X / (hi.x - lo.x), SIZE_Y / (hi.y - lo.y), SIZE_H / (hi.z - lo.z)
    cx, cy = (hi.x + lo.x) / 2, (hi.y + lo.y) / 2
    for v in me.vertices:
        v.co = Vector(((v.co.x - cx) * sx, (v.co.y - cy) * sy, (v.co.z - lo.z) * sz))
    return ob


def material(img):
    m = bpy.data.materials.new('MAT_' + NAME)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes['Principled BSDF']
    bsdf.inputs['Roughness'].default_value = 0.8
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    return m


def render_preview(path):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 32
    sc.view_settings.view_transform = 'Standard'       # the picture's colours as they are
    sc.render.resolution_x, sc.render.resolution_y = 900, 600
    sc.render.image_settings.file_format = 'JPEG'
    world = bpy.data.worlds.new('W')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.85, 0.87, 0.9, 1)
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.8
    sc.world = world
    bpy.ops.mesh.primitive_plane_add(size=6)
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(40), 0.0, math.radians(30))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens = 50
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = (1.6, -2.0, 1.25)
    cam.rotation_euler = (Vector((0.0, 0.0, 0.15)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    opt = args()
    out = os.path.abspath(opt.get('out', os.path.join(REPO, 'ArtSource', 'PawnRush', 'KnightStables', 'Models', 'Z3', NAME)))
    os.makedirs(os.path.join(out, 'textures'), exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    seed = int(opt.get('seed', '7'))
    dark, mid, light = picture_colours()
    print('Z3 straw colours (sRGB) dark %s mid %s light %s' % tuple(str(np.round(c, 3).tolist()) for c in (dark, mid, light)))
    img = straw_texture(os.path.join(out, 'textures', NAME + '_BaseColor.png'), dark, mid, light, seed=seed)
    ob = build(seed)
    ob.data.materials.append(material(img))
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('Z3 straw pile: %d triangles, size %s' % (tris, [round(v, 3) for v in ob.dimensions]))
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, NAME + '.fbx'), use_selection=True, path_mode='RELATIVE',
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE')
    if opt.get('render', '1') == '1':
        render_preview(os.path.join(out, NAME + '_preview.jpg'))


main()
