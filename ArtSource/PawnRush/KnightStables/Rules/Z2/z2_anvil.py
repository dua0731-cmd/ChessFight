"""Z2_A03 anvil on a stump, made by hand in Blender (no AI 3D; taken out of the GPU queue 12-12, user "응 그렇게 해").

Like the picture Z2_A03_anvil_on_stump.png: a dark iron anvil (horn, flat face, waist, wide feet) on a wooden stump of
upright staves held by two iron bands with rivets. Size 1.1 (x, along the horn) x 0.9 (up) x 0.6 (y, depth), origin at
the base centre, front looking at -y - the stand-in box of z2_numbers.ANVIL as placed (KSB "KS forge anvil"). The stump
is a little oval (0.9 x 0.6) so the anvil's 1.1 m length sits over it inside the collider. Colours come from the
picture; one 256 px atlas: iron on the left half, staves on the right half.

Run (CPU only, no GPU):
  blender -b --factory-startup --python z2_anvil.py -- [--out <dir>] [--render 1]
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
NAME = 'Z2_A03_anvil_on_stump'
PICTURE = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Z2_ring_forge', NAME + '.png')
SIZE_X, SIZE_H, SIZE_Y = 1.1, 0.9, 0.6
STUMP_H, STUMP_RX, STUMP_RY = 0.5, 0.45, 0.30
STAVES = 16
SEG = 48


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
    keep = px[px.min(axis=1) < 0.85]                           # not the white background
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
    """Left half: iron, a soft mottle. Right half: STAVES stripes across u (each its own shade, dark seams), grain along v."""
    rnd = np.random.default_rng(3)
    c = (np.arange(res) + 0.5) / res
    U, V = np.meshgrid(c, c)                                   # rows = v
    ir = ramp(0.55 + 0.12 * np.sin(9 * U + 4 * V) + 0.08 * np.sin(23 * V + 2) + rnd.normal(0, 0.03, U.shape), *iron)
    w = np.clip((U - 0.5) * 2.0, 0, 0.9999)
    stave = np.floor(w * STAVES)
    local = (w * STAVES) % 1.0
    shade = 0.5 + 0.18 * np.sin(stave * 2.7) + 0.06 * np.sin(stave * 7.1)
    grain = 0.07 * np.sin(2 * math.pi * (local * 5 + 0.6 * np.sin(V * 9 + stave))) + rnd.normal(0, 0.02, U.shape)
    seam = np.clip(1.0 - np.minimum(local, 1 - local) / 0.06, 0, 1) * 0.45
    wd = ramp(shade + grain - seam, *wood)
    out = np.where((U < 0.5)[..., None], ir, wd)
    rgba = np.concatenate([np.clip(out, 0, 1), np.ones((res, res, 1), np.float32)], axis=2)
    img = bpy.data.images.new(NAME + '_BaseColor', res, res, alpha=False)
    img.pixels[:] = rgba.reshape(-1)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return img


def iron_uv(co, i, j):
    return (0.03 + 0.44 * ((co.x + co.y * 0.7 + 0.8) % 1.0), 0.03 + 0.94 * ((co.z + co.y * 0.3) % 1.0))


def loft(bm, uv, rings, uvf, cap0=True, cap1=True):
    """Join closed rings (same vertex count) into a tube, ngon caps; uvf(co, ring, column) -> uv (column -1 on caps,
    column n on the seam's far side)."""
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(rings[0])
    for i in range(len(vs) - 1):
        for j in range(n):
            j1 = (j + 1) % n
            quad = ((i, j, j), (i, j1, j + 1), (i + 1, j1, j + 1), (i + 1, j, j))
            f = bm.faces.new([vs[r][k] for r, k, _ in quad])
            for loop, (r, k, col) in zip(f.loops, quad):
                loop[uv].uv = uvf(loop.vert.co, r, col)
    for cap, ring in ((cap0, vs[0]), (cap1, vs[-1])):
        if cap:
            f = bm.faces.new(ring)
            for loop in f.loops:
                loop[uv].uv = uvf(loop.vert.co, -1, -1)


def oval(rx, ry, z, n=SEG):
    return [Vector((rx * math.cos(2 * math.pi * j / n), ry * math.sin(2 * math.pi * j / n), z)) for j in range(n)]


def squircle(cx, hx, hy, z, n=24, p=6.0):
    """A rounded rectangle (superellipse) ring centred on (cx, 0), half sizes hx, hy."""
    out = []
    for j in range(n):
        a = 2 * math.pi * (j + 0.5) / n
        c, s = math.cos(a), math.sin(a)
        out.append(Vector((cx + hx * math.copysign(abs(c) ** (2 / p), c), hy * math.copysign(abs(s) ** (2 / p), s), z)))
    return out


def wood_uv(co, i, j):
    if j < 0:                                                   # the top: end grain, planar in the wood half
        return (0.5 + 0.48 * (0.5 + co.x / (2 * STUMP_RX)), 0.5 + 0.48 * co.y / (2 * STUMP_RY))
    return (0.5 + 0.5 * j / SEG, co.z / STUMP_H)


def build():
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')

    # the stump: upright staves, slightly rounded top and bottom edges
    loft(bm, uv, [oval(STUMP_RX * 0.97, STUMP_RY * 0.97, 0.0), oval(STUMP_RX, STUMP_RY, 0.03),
                  oval(STUMP_RX, STUMP_RY, STUMP_H - 0.03), oval(STUMP_RX * 0.96, STUMP_RY * 0.95, STUMP_H)],
         wood_uv, cap0=False)

    # two iron bands, rivets on their outer face
    k = 1.04
    for z0, z1 in ((0.10, 0.17), (0.32, 0.39)):
        loft(bm, uv, [oval(STUMP_RX * 0.995, STUMP_RY * 0.995, z0), oval(STUMP_RX * k, STUMP_RY * k, z0 + 0.008),
                      oval(STUMP_RX * k, STUMP_RY * k, z1 - 0.008), oval(STUMP_RX * 0.995, STUMP_RY * 0.995, z1)],
             iron_uv, cap0=False, cap1=False)
        for r in range(10):
            a = 2 * math.pi * (r + 0.5) / 10
            nrm = Vector((math.cos(a) / STUMP_RX, math.sin(a) / STUMP_RY, 0)).normalized()
            c = Vector((STUMP_RX * k * math.cos(a), STUMP_RY * k * math.sin(a), (z0 + z1) / 2)) + nrm * 0.002
            res = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=0.018)
            for vtx in res['verts']:
                vtx.co = c + vtx.co
            for f in {f for vtx in res['verts'] for f in vtx.link_faces}:
                for loop in f.loops:
                    loop[uv].uv = (0.45, 0.6)                    # a light iron spot

    # the anvil: wide feet, narrow waist, flaring to the face block; heel toward +x, the horn toward -x
    cx = 0.12
    h0 = STUMP_H
    loft(bm, uv, [squircle(cx, 0.27, 0.16, h0), squircle(cx, 0.27, 0.16, h0 + 0.05),
                  squircle(cx, 0.20, 0.11, h0 + 0.09), squircle(cx, 0.15, 0.085, h0 + 0.14),
                  squircle(cx, 0.17, 0.09, h0 + 0.18), squircle(cx, 0.26, 0.115, h0 + 0.215),
                  squircle(cx + 0.03, 0.40, 0.13, h0 + 0.235), squircle(cx + 0.03, 0.40, 0.13, SIZE_H - 0.012),
                  squircle(cx + 0.03, 0.39, 0.122, SIZE_H)], iron_uv, cap0=False)

    # the horn: a thick beak along -x, underside curving up, a blunt round tip (the picture's), root sunk in the face block
    x0, x1, steps, tip = -0.18, -SIZE_X / 2, 10, 0.06
    horn = []
    for s in range(steps + 1):
        t = 1.0 - (1.0 - s / steps) ** 1.8          # rings closer together toward the tip
        x = x0 + (x1 - x0) * t
        r = 1.0 if x > x1 + tip else math.sqrt(max(0.0, 1.0 - ((x1 + tip - x) / tip) ** 2))   # round the last 6 cm
        top = SIZE_H - 0.005 - 0.025 * t * t
        bot = h0 + 0.235 + 0.075 * t ** 1.3
        hy = (0.12 * (1 - 0.4 * t ** 1.4)) * max(r, 0.08)
        zc = (top + bot) / 2
        hz = max(0.01, (top - bot) / 2 * max(r, 0.08))
        horn.append([Vector((x, hy * math.cos(2 * math.pi * j / 16), zc + hz * math.sin(2 * math.pi * j / 16)))
                     for j in range(16)])
    loft(bm, uv, horn, iron_uv, cap0=False)

    bm.normal_update()
    me = bpy.data.meshes.new(NAME)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(NAME, me)
    bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = True
    # fit the stand-in exactly: 1.1 x 0.6 footprint, 0.9 high, origin at the base centre
    lo = Vector([min(v.co[i] for v in me.vertices) for i in range(3)])
    hi = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
    sx, sy, sz = SIZE_X / (hi.x - lo.x), SIZE_Y / (hi.y - lo.y), SIZE_H / (hi.z - lo.z)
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
    bsdf.inputs['Roughness'].default_value = 0.55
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
    bpy.ops.mesh.primitive_plane_add(size=6)
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(40), 0.0, math.radians(30))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens = 50
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = (1.3, -2.6, 1.5)
    cam.rotation_euler = (Vector((0.0, 0.0, 0.42)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    opt = args()
    out = os.path.abspath(opt.get('out', os.path.join(REPO, 'ArtSource', 'PawnRush', 'KnightStables', 'Models', 'Z2', NAME)))
    os.makedirs(os.path.join(out, 'textures'), exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    iron, wood = picture_colours()
    print('Z2 anvil colours (linear, mid) iron %s wood %s' % (np.round(iron[1], 3).tolist(), np.round(wood[1], 3).tolist()))
    img = atlas(os.path.join(out, 'textures', NAME + '_BaseColor.png'), iron, wood)
    ob = build()
    ob.data.materials.append(material(img))
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('Z2 anvil: %d triangles, size %s' % (tris, [round(v, 3) for v in ob.dimensions]))
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, NAME + '.fbx'), use_selection=True, path_mode='RELATIVE',
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE')
    if opt.get('render', '1') == '1':
        render_preview(os.path.join(out, NAME + '_preview.jpg'))


main()
