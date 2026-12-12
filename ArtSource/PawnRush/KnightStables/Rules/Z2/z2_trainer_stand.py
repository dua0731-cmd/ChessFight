"""Z2_A04 trainer's stand, made by hand in Blender (no AI 3D; the GPU kit stalled on this plain box, 12-11 and 12-12).

Like the picture Z2_A04_trainer_stand.png: a square crate of horizontal planks between four corner posts, a plank top
with a rounded rim that overhangs a little, dark iron corner brackets with rivets at the posts' tops and feet. The stand
is a held block in the game (KSB "KS trainer's stand", 1.6 x 1.6 x 1.2), so the art is fitted to that box exactly: the
top's rim is the 1.6 square, its top face flat at 1.2 (NOTES 3: the top must be flat). Origin at the base centre, front
looking at -y. One 256 px atlas: iron on the left half, planks (eight shades in bands of v) on the right half.

Run (CPU only, no GPU):
  blender -b --factory-startup --python z2_trainer_stand.py -- [--out <dir>] [--render 1]
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
NAME = 'Z2_A04_trainer_stand'
PICTURE = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Z2_ring_forge', NAME + '.png')
SIZE, SIZE_H = 1.6, 1.2
BANDS = 8


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opt = {}
    for i in range(0, len(a) - 1, 2):
        opt[a[i].lstrip('-')] = a[i + 1]
    return opt


def picture_colours():
    """Iron (grey: low saturation) and wood (orange: high saturation), dark / mid / light, from the picture."""
    img = bpy.data.images.load(PICTURE)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)[:, :3]
    bpy.data.images.remove(img)
    keep = px[px.min(axis=1) < 0.85]
    sat = keep.max(axis=1) - keep.min(axis=1)

    def bands(p):
        o = np.argsort(p @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32))
        b = lambda a, c: p[o[int(a * len(o)):int(c * len(o))]].mean(axis=0)
        return b(0.05, 0.3), b(0.35, 0.65), b(0.75, 0.95)
    return bands(keep[sat < 0.08]), bands(keep[sat > 0.3])


def ramp(t, dark, mid, light):
    t = np.clip(t, 0, 1)[..., None]
    return np.where(t < 0.5, dark + (mid - dark) * (t / 0.5), mid + (light - mid) * ((t - 0.5) / 0.5))


def atlas(path, iron, wood, res=256):
    """Left half: iron mottle. Right half: BANDS horizontal plank bands, each its own shade, grain along u."""
    rnd = np.random.default_rng(5)
    c = (np.arange(res) + 0.5) / res
    U, V = np.meshgrid(c, c)                                   # rows = v
    ir = ramp(0.5 + 0.1 * np.sin(11 * U + 5 * V) + 0.07 * np.sin(29 * V + 1) + rnd.normal(0, 0.03, U.shape), *iron)
    band = np.floor(V * BANDS)
    local = (V * BANDS) % 1.0
    shade = 0.55 + 0.14 * np.sin(band * 2.3) + 0.05 * np.sin(band * 5.9)
    grain = 0.08 * np.sin(2 * math.pi * (local * 4 + 0.5 * np.sin(U * 7 + band))) + rnd.normal(0, 0.02, U.shape)
    wd = ramp(shade + grain, *wood)
    out = np.where((U < 0.5)[..., None], ir, wd)
    rgba = np.concatenate([np.clip(out, 0, 1), np.ones((res, res, 1), np.float32)], axis=2)
    img = bpy.data.images.new(NAME + '_BaseColor', res, res, alpha=False)
    img.pixels[:] = rgba.reshape(-1)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return img


def box(bm, uv, lo, hi, kind, band=0, bevel=0.015):
    """An axis box from lo to hi, its edges bevelled; UVs projected per face: wood grain runs along the box's longest
    axis inside band `band` of the wood half, iron anywhere in the iron half."""
    lo, hi = Vector(lo), Vector(hi)
    size, mid = hi - lo, (hi + lo) / 2
    before = set(bm.faces)
    res = bmesh.ops.create_cube(bm, size=1.0)
    for v in res['verts']:
        v.co = Vector((mid.x + v.co.x * size.x, mid.y + v.co.y * size.y, mid.z + v.co.z * size.z))
    if bevel > 0:
        edges = list({e for v in res['verts'] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges + list(res['verts']), offset=min(bevel, min(size) * 0.45), segments=2,
                        affect='EDGES', profile=0.5)
    faces = [f for f in bm.faces if f not in before]
    bm.normal_update()
    long = max(range(3), key=lambda i: size[i])
    others = [i for i in range(3) if i != long]
    for f in faces:
        n = f.normal
        across = max(others, key=lambda i: 1.0 - abs(n[i]))
        for loop in f.loops:
            co = loop.vert.co
            if kind == 'iron':
                loop[uv].uv = (0.03 + 0.44 * ((co.x + co.y + 0.9) % 1.0), 0.03 + 0.94 * ((co.z + 0.5 * co.y) % 1.0))
            else:
                a = (co[long] - lo[long]) / max(size[long], 1e-6)
                b = (co[across] - lo[across]) / max(size[across], 1e-6)
                loop[uv].uv = (0.52 + 0.46 * a, (band + 0.1 + 0.8 * b) / BANDS)


def rivet(bm, uv, c, normal):
    res = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=0.022)
    for v in res['verts']:
        v.co = Vector(c) + v.co + Vector(normal) * 0.004
    for f in {f for v in res['verts'] for f in v.link_faces}:
        for loop in f.loops:
            loop[uv].uv = (0.45, 0.7)


def build():
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    P, POST, PL, TOP0 = 0.67, 0.08, 0.05, 1.08          # post centre, post half width, plank thickness, top's underside
    box(bm, uv, (-P, -P, 0.02), (P, P, TOP0), 'wood', band=7, bevel=0)      # a core so no gap shows through
    for sx in (-1, 1):                                   # four corner posts
        for sy in (-1, 1):
            box(bm, uv, (sx * P - POST, sy * P - POST, 0.0), (sx * P + POST, sy * P + POST, TOP0), 'wood', band=1)
    rows = [(0.0, 0.1), (0.12, 0.43), (0.45, 0.76), (0.78, TOP0 - 0.01)]   # a foot rail and three boards a side
    face = P + POST - PL / 2 - 0.01
    b = 2
    for side in range(4):
        for z0, z1 in rows:
            b = (b + 3) % (BANDS - 1)
            s = -1 if side % 2 == 0 else 1
            if side < 2:     # the -y / +y faces
                box(bm, uv, (-P + POST, s * face - PL / 2, z0), (P - POST, s * face + PL / 2, z1), 'wood', band=b, bevel=0.012)
            else:            # the -x / +x faces
                box(bm, uv, (s * face - PL / 2, -P + POST, z0), (s * face + PL / 2, P - POST, z1), 'wood', band=b, bevel=0.012)
    half, n = SIZE / 2, 4                                # the top: four planks along x, flat, overhanging the posts
    w = 2 * half / n
    for i in range(n):
        y0 = -half + i * w
        box(bm, uv, (-half, y0 + 0.004, TOP0), (half, y0 + w - 0.004, SIZE_H), 'wood', band=(i * 2 + 1) % BANDS,
            bevel=0.03 if i in (0, n - 1) else 0.012)
    T, H, L = 0.014, 0.17, 0.2                           # iron brackets: two plates round each post, top and foot
    for sx in (-1, 1):
        for sy in (-1, 1):
            ox, oy = sx * (P + POST), sy * (P + POST)
            for z0 in (0.0, TOP0 - H - 0.03):
                z1 = z0 + H
                box(bm, uv, (min(ox, ox + sx * T), min(oy, oy - sy * L), z0), (max(ox, ox + sx * T), max(oy, oy - sy * L), z1),
                    'iron', bevel=0.004)
                box(bm, uv, (min(ox, ox - sx * L), min(oy, oy + sy * T), z0), (max(ox, ox - sx * L), max(oy, oy + sy * T), z1),
                    'iron', bevel=0.004)
                zc = (z0 + z1) / 2
                for k in (0.05, 0.14):
                    rivet(bm, uv, (ox + sx * T, oy - sy * k, zc), (sx, 0, 0))
                    rivet(bm, uv, (ox - sx * k, oy + sy * T, zc), (0, sy, 0))
    bm.normal_update()
    me = bpy.data.meshes.new(NAME)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(NAME, me)
    bpy.context.scene.collection.objects.link(ob)
    # fit the held block exactly: 1.6 x 1.6 footprint, 1.2 high, origin at the base centre
    lo = Vector([min(v.co[i] for v in me.vertices) for i in range(3)])
    hi = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
    sx, sy, sz = SIZE / (hi.x - lo.x), SIZE / (hi.y - lo.y), SIZE_H / (hi.z - lo.z)
    mx, my = (hi.x + lo.x) / 2, (hi.y + lo.y) / 2
    for v in me.vertices:
        v.co = Vector(((v.co.x - mx) * sx, (v.co.y - my) * sy, (v.co.z - lo.z) * sz))
    me.update()
    return ob


def material(img):
    m = bpy.data.materials.new('MAT_' + NAME)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes['Principled BSDF']
    bsdf.inputs['Roughness'].default_value = 0.6
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    return m


def render_preview(path):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 32
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = 900, 600
    sc.render.image_settings.file_format = 'JPEG'
    world = bpy.data.worlds.new('W')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.85, 0.87, 0.9, 1)
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.8
    sc.world = world
    bpy.ops.mesh.primitive_plane_add(size=8)
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(40), 0.0, math.radians(30))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens = 50
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = (2.6, -4.0, 2.7)
    cam.rotation_euler = (Vector((0.0, 0.0, 0.55)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    opt = args()
    out = os.path.abspath(opt.get('out', os.path.join(REPO, 'ArtSource', 'PawnRush', 'KnightStables', 'Models', 'Z2', NAME)))
    os.makedirs(os.path.join(out, 'textures'), exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    iron, wood = picture_colours()
    img = atlas(os.path.join(out, 'textures', NAME + '_BaseColor.png'), iron, wood)
    ob = build()
    ob.data.materials.append(material(img))
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    top = [v for v in ob.data.vertices if v.co.z > SIZE_H - 0.002]
    print('Z2 trainer stand: %d triangles, size %s, vertices on the flat top: %d' % (tris, [round(v, 3) for v in ob.dimensions], len(top)))
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, NAME + '.fbx'), use_selection=True, path_mode='RELATIVE',
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE')
    if opt.get('render', '1') == '1':
        render_preview(os.path.join(out, NAME + '_preview.jpg'))


main()
