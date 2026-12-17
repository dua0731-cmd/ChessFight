"""Shared helpers for zone 2's hand-made (Blender) assets of the flag drill yard (peer request 12-12, user "간단한 건 블렌더
복잡한건 3d로"): bevelled boxes, cylinders and rivets, the picture's colours, small painted textures, planar UVs, the FBX
export and a 3/4 check render.

Each asset's own script (<asset>/make_<asset>.py) builds the model at its real size in metres with the origin where the
rules script expects it (z2_rules.py: bottom centre unless the asset's json says "fit": "none"), its front toward
Blender -y (the game's -z), then calls finish(). CPU only: no GPU is asked for.

Blender frame here: x = the game's x (east), y = the game's z (north), z = up.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', '..'))
PICTURES = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'FlagDrillYardAssets', 'Z2_tower_gallery_bridge')


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opt = {'render': '1'}
    for i in range(0, len(a) - 1, 2):
        opt[a[i].lstrip('-')] = a[i + 1]
    return opt


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'


# ---------------------------------------------------------------- colours and textures

def picture_colour(name, test, quantile=0.5, fallback=(0.5, 0.5, 0.5)):
    """The mean colour (linear) of the picture's pixels that pass test(r, g, b) (sRGB 0..1 arrays) near a luminance
    quantile: a way to read 'the wood', 'the stone', 'the iron' off the picture."""
    img = bpy.data.images.load(os.path.join(PICTURES, name + '.png'))
    px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)[:, :3]
    bpy.data.images.remove(img)
    # PNGs load as sRGB bytes into floats 0..1 (not linearised); keep sRGB for the test, linearise the result
    keep = px[test(px[:, 0], px[:, 1], px[:, 2])]
    if len(keep) < 50:
        return fallback
    lum = keep @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    order = np.argsort(lum)
    lo, hi = max(0.0, quantile - 0.15), min(1.0, quantile + 0.15)
    a, b = int(lo * len(order)), max(int(lo * len(order)) + 1, int(hi * len(order)))
    s = keep[order[a:b]].mean(axis=0)
    return tuple(float(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in s)


def _save(path, rgb):
    res = rgb.shape[0]
    img = bpy.data.images.new(os.path.splitext(os.path.basename(path))[0], res, res, alpha=False)
    img.colorspace_settings.name = 'sRGB'
    srgb = np.where(rgb <= 0.0031308, rgb * 12.92, 1.055 * np.power(np.clip(rgb, 0, 1), 1 / 2.4) - 0.055)
    img.pixels[:] = np.concatenate([srgb, np.ones(rgb.shape[:2] + (1,), dtype=np.float32)], axis=2).reshape(-1)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return img


def wood_texture(path, colour, res=256, seed=3):
    """Grain streaks along U (a plank's length) in the picture's honey wood: lighter and darker lines, gently wavy."""
    rnd = np.random.default_rng(seed)
    v = (np.arange(res) + 0.5) / res
    u = (np.arange(res) + 0.5) / res
    grain = np.zeros((res, res), dtype=np.float32)
    for f, amp in ((5, 0.30), (13, 0.24), (31, 0.16), (67, 0.10)):
        wob = 0.03 * np.sin(2 * math.pi * (1.5 * u[None, :] + rnd.random()))
        grain += amp * np.sin(2 * math.pi * (f * (v[:, None] + wob) + rnd.random()))
    t = np.clip(0.5 + 0.6 * grain, 0, 1)[..., None]
    rgb = np.array(colour, dtype=np.float32) * (0.75 + 0.45 * t)
    return _save(path, np.clip(rgb, 0, 1).astype(np.float32))


def stone_texture(path, colour, res=256, seed=5):
    """A mottled cream stone: soft blotches, a little pinker in places, as the picture."""
    rnd = np.random.default_rng(seed)
    x = (np.arange(res) + 0.5) / res
    n = np.zeros((res, res), dtype=np.float32)
    for f, amp in ((2, 0.4), (5, 0.3), (11, 0.2), (23, 0.1)):
        n += amp * np.sin(2 * math.pi * (f * x[None, :] + rnd.random())) * np.sin(2 * math.pi * (f * x[:, None] + rnd.random()))
    t = (0.5 + 0.5 * n)[..., None]
    c = np.array(colour, dtype=np.float32)
    rgb = c * (0.88 + 0.22 * t) * np.array([1.0, 0.97 + 0.03 * 0, 0.96], dtype=np.float32) ** t
    return _save(path, np.clip(rgb, 0, 1).astype(np.float32))


def material(name, colour, rough=0.7, metal=0.0, image=None):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = tuple(colour) + (1.0,)
    bsdf.inputs['Roughness'].default_value = rough
    bsdf.inputs['Metallic'].default_value = metal
    if image is not None:
        tex = nt.nodes.new('ShaderNodeTexImage')
        tex.image = image
        nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    m.diffuse_color = tuple(colour) + (1.0,)
    return m


def is_wood(r, g, b):
    return (r > 0.45) & (r - b > 0.3) & (g > 0.25) & (g < r - 0.1) & (b < 0.45)


def is_iron(r, g, b):
    mx = np.maximum(np.maximum(r, g), b)
    return (mx < 0.6) & (mx > 0.15) & (mx - np.minimum(np.minimum(r, g), b) < 0.12)


def is_stone(r, g, b):
    return (r > 0.78) & (np.minimum(np.minimum(r, g), b) < 0.9) & (r - b > 0.08) & (r - b < 0.3)


def is_gold(r, g, b):
    return (r > 0.8) & (g > 0.5) & (g < 0.85) & (b < 0.35)


def kit(folder, picture, dark_wood=False):
    """The materials one asset needs, their colours read off its picture: wood (painted grain texture), iron, gold,
    three stone shades (mottled texture), shadow."""
    tex = os.path.join(folder, 'textures')
    wood = picture_colour(picture, is_wood, 0.5, (0.55, 0.25, 0.07))
    if dark_wood:   # a door's darker wood: the darker third of the wood pixels
        wood = picture_colour(picture, lambda r, g, b: (r > 0.25) & (r - b > 0.15) & (r < 0.6) & (g < r - 0.08), 0.5, (0.25, 0.09, 0.04))
    iron = picture_colour(picture, is_iron, 0.5, (0.12, 0.1, 0.09))
    gold = picture_colour(picture, is_gold, 0.5, (0.75, 0.45, 0.05))
    stone = picture_colour(picture, is_stone, 0.5, (0.78, 0.62, 0.48))
    name = os.path.basename(folder)
    wimg = wood_texture(os.path.join(tex, name + '_wood.png'), wood)
    shades = [tuple(min(1.0, c * k) for c in stone) for k in (1.0, 0.92, 1.06)]
    simgs = [stone_texture(os.path.join(tex, name + '_stone%d.png' % i), s, seed=5 + i) for i, s in enumerate(shades)]
    return {
        'wood': material(name + '_wood', wood, 0.7, image=wimg),
        'iron': material(name + '_iron', iron, 0.45, 0.6),
        'gold': material(name + '_gold', gold, 0.35, 0.8),
        'stone': [material(name + '_stone%d' % i, s, 0.85, image=img) for i, (s, img) in enumerate(zip(shades, simgs))],
        'shadow': material(name + '_shadow', (0.03, 0.025, 0.02), 0.95),
        'colours': {'wood': wood, 'iron': iron, 'gold': gold, 'stone': stone},
    }


Z1_BUILD = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Z1', '_build')
SHEET_TILE = {}     # material name -> (tile width, tile height) in metres, for the sheet-wall materials


def sheet_kit(folder):
    """Zone 1's sheet wall (user 12-12: the stone assets wear the concept sheet's wall, like zone 1): 'wall' (ashlar
    courses) and 'wallbase' (the big plinth blocks), copied with their normal maps into <folder>/textures so the FBX
    finds them beside it. Faces in these materials get metre UVs (Parts._sheet_uv)."""
    import json
    import shutil
    with open(os.path.join(Z1_BUILD, 'wall_tiles.json'), encoding='utf-8') as f:
        tiles = json.load(f)
    tex = os.path.join(folder, 'textures')
    os.makedirs(tex, exist_ok=True)
    out = {}
    for kind in ('wall', 'wallbase'):
        for suffix in ('', '_n'):
            shutil.copyfile(os.path.join(Z1_BUILD, 'textures', 'fdy_z1_%s%s.png' % (kind, suffix)),
                            os.path.join(tex, 'fdy_z1_%s%s.png' % (kind, suffix)))
        name = 'fdy_sheet_' + kind
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        bsdf = nt.nodes.get('Principled BSDF')
        bsdf.inputs['Roughness'].default_value = 0.7
        img = bpy.data.images.load(os.path.join(tex, 'fdy_z1_%s.png' % kind))
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = img
        nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
        nimg = bpy.data.images.load(os.path.join(tex, 'fdy_z1_%s_n.png' % kind))
        nimg.colorspace_settings.name = 'Non-Color'
        nt_ = nt.nodes.new('ShaderNodeTexImage')
        nt_.image = nimg
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(nt_.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
        m.diffuse_color = (0.85, 0.72, 0.62, 1.0)
        SHEET_TILE[name] = tuple(tiles[kind])
        out[kind] = m
    out['tiles'] = {k: tuple(tiles[k]) for k in ('wall', 'wallbase')}
    return out


# ---------------------------------------------------------------- geometry: one bmesh, one slot per material

class Parts:
    """Gathers boxes, cylinders and rings per material; build() makes one object with one slot per material."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []
        self.uv = self.bm.loops.layers.uv.new('UVMap')

    def _slot(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def _finish_new(self, before, mat, uv_scale, along=None):
        new = [f for f in self.bm.faces if f not in before]
        slot = self._slot(mat)
        tile = SHEET_TILE.get(mat.name)
        for f in new:
            f.material_index = slot
            if tile:
                self._sheet_uv(f, tile)
            else:
                self._planar_uv(f, uv_scale, along)
        return new

    def _sheet_uv(self, f, tile):
        """Zone 1's sheet wall: metre UVs over one tile, U along the face, V up (courses level), as build_z1.sheet_uv."""
        tw, th = tile
        n = f.normal
        for lp in f.loops:
            c = lp.vert.co
            if abs(n.z) >= max(abs(n.x), abs(n.y)):   # tops: the tile's own height along y (R1080 12-13: was / tw,
                lp[self.uv].uv = (c.x / tw, c.y / th)   # stretching the stone 4x on the A06 roof - HANDOFF §3)
            elif abs(n.x) > abs(n.y):
                lp[self.uv].uv = ((c.y if n.x > 0 else -c.y) / tw, c.z / th)
            else:
                lp[self.uv].uv = ((-c.x if n.y > 0 else c.x) / tw, c.z / th)

    def _planar_uv(self, f, scale, along):
        n = f.normal if f.normal.length > 0 else Vector((0, 0, 1))
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [(1, 2), (0, 2), (0, 1)][ax]
        if along is not None and along == b:     # the grain (U) along the part's long axis
            a, b = b, a
        for loop in f.loops:
            co = loop.vert.co
            loop[self.uv].uv = (co[a] * scale, co[b] * scale)

    def box(self, mat, centre, size, bevel=0.0, rot=None, uv_scale=0.5):
        """A box: centre and size (x, y, z) in metres, optionally turned (Matrix about its centre), edges bevelled."""
        before = set(self.bm.faces)
        m = Matrix.Translation(Vector(centre))
        if rot is not None:
            m = m @ rot.to_4x4()
        m = m @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        geom = bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)
        if bevel > 0:
            edges = list({e for v in geom['verts'] for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=min(bevel, 0.45 * min(size)), segments=2, profile=0.5, affect='EDGES')
        along = max(range(3), key=lambda i: size[i]) if rot is None else None
        return self._finish_new(before, mat, uv_scale, along)

    def cyl(self, mat, centre, r, depth, axis='z', seg=24, r2=None, uv_scale=0.5):
        before = set(self.bm.faces)
        rot = {'z': Matrix(), 'x': Matrix.Rotation(math.pi / 2, 4, 'Y'), 'y': Matrix.Rotation(math.pi / 2, 4, 'X')}[axis]
        m = Matrix.Translation(Vector(centre)) @ rot
        bmesh.ops.create_cone(self.bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=depth, matrix=m)
        return self._finish_new(before, mat, uv_scale, {'x': 0, 'y': 1, 'z': 2}[axis])

    def ring(self, mat, centre, r_in, r_out, z0, z1, seg=40):
        """A thick ring (an iron band round a hole) from z0 to z1 at centre (x, y)."""
        before = set(self.bm.faces)
        cx, cy = centre
        rows = []
        for r, z in ((r_out, z0), (r_out, z1), (r_in, z1), (r_in, z0)):
            rows.append([self.bm.verts.new((cx + r * math.cos(2 * math.pi * i / seg), cy + r * math.sin(2 * math.pi * i / seg), z))
                         for i in range(seg)])
        for k in range(4):
            a, b = rows[k], rows[(k + 1) % 4]
            for i in range(seg):
                j = (i + 1) % seg
                self.bm.faces.new((a[i], a[j], b[j], b[i]))
        new = [f for f in self.bm.faces if f not in before]
        bmesh.ops.recalc_face_normals(self.bm, faces=new)
        return self._finish_new(before, mat, 1.0)

    def rivet(self, mat, at, normal, r=0.025):
        """A domed rivet head on a face: at (x, y, z) on the face, normal one of +-x, +-y, +-z (a tuple)."""
        axis = 'x' if normal[0] else ('y' if normal[1] else 'z')
        sgn = sum(normal)
        before = set(self.bm.faces)
        rot = {'z': Matrix(), 'x': Matrix.Rotation(math.pi / 2, 4, 'Y'), 'y': Matrix.Rotation(-math.pi / 2, 4, 'X')}[axis]
        if sgn < 0:
            rot = rot @ Matrix.Rotation(math.pi, 4, 'X')
        m = Matrix.Translation(Vector(at) + Vector(normal) * (r * 0.35)) @ rot
        bmesh.ops.create_cone(self.bm, cap_ends=True, segments=8, radius1=r, radius2=r * 0.45, depth=r * 0.7, matrix=m)
        self._finish_new(before, mat, 1.0)

    def plate(self, mat, rivet_mat, centre, size, normal, rivets=2, r=0.022, bevel=0.01):
        """An iron strap plate on a face with a grid of rivets (rivets x rivets) on its outer side."""
        self.box(mat, centre, size, bevel=bevel)
        ax = 0 if normal[0] else (1 if normal[1] else 2)
        others = [i for i in range(3) if i != ax]
        for i in range(rivets):
            for j in range(rivets):
                p = list(centre)
                p[ax] += normal[ax] * size[ax] / 2
                for k, idx in zip((i, j), others):
                    span = size[idx] * 0.55
                    p[idx] += (k / (rivets - 1) - 0.5) * span if rivets > 1 else 0.0
                self.rivet(rivet_mat, p, normal, r)

    def arch_voussoirs(self, mat, cx, y, spring, radius, width, depth, n=7, bevel=0.02):
        """Wedge blocks round a semicircular arch in the x-z plane centred at y (depth along y), from the springing line."""
        for i in range(n):
            a0, a1 = math.pi * i / n, math.pi * (i + 1) / n
            am = (a0 + a1) / 2
            rc = radius + width / 2
            centre = (cx + rc * math.cos(am), y, spring + rc * math.sin(am))
            chord = 2 * radius * math.sin((a1 - a0) / 2) * (rc / radius) - 0.02
            rot = Matrix.Rotation(-(am - math.pi / 2), 3, 'Y')
            self.box(mat, centre, (chord, depth, width), bevel=bevel, rot=rot)

    def build(self, name):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def ashlar(parts, mats, x0, x1, z0, z1, y, normal_y, course=0.5, mean=0.75, depth=0.08, gap=0.02, seed=1, skip=None, bevel=0.03,
           along='x'):
    """Stone blocks laid in courses over a wall face in the x-z plane at y (blocks stand proud toward normal_y), each
    course's joints offset; `mats` cycles a few stone shades. skip(xa, xb, za, zb) -> True leaves a block out, (c0, c1) cuts that x range out of it (a door).
    along='y': the same on a wall running along y (x0, x1 are then y limits, y the wall's x, normal_y its normal along x)."""
    import random
    rnd = random.Random(seed)
    z = z0
    row = 0
    while z < z1 - 1e-6:
        h = min(course, z1 - z)
        x = x0
        first = True
        while x < x1 - 1e-6:
            w = mean * (rnd.uniform(0.7, 1.3) if not first else (0.5 if row % 2 else 1.0))
            first = False
            if x1 - x - w < 0.3 * mean:
                w = x1 - x
            xa, xb = x, min(x1, x + w)
            cut = skip(xa, xb, z, z + h) if skip else None
            pieces = [(xa, xb)]
            if cut is True:
                pieces = []
            elif cut:                      # (c0, c1): clip the block round an opening, keep what is outside
                pieces = [(a, b) for a, b in ((xa, min(xb, cut[0])), (max(xa, cut[1]), xb)) if b - a > 0.06]
            mat = mats[rnd.randrange(len(mats))]
            for pa, pb in pieces:
                c, sz = ((pa + pb) / 2, y + normal_y * depth / 2, z + h / 2), (pb - pa - gap, depth, h - gap)
                if along == 'y':
                    c, sz = (c[1], c[0], c[2]), (sz[1], sz[0], sz[2])
                parts.box(mat, c, sz, bevel=bevel)
            x = xb
        z += h
        row += 1


# ---------------------------------------------------------------- export and check render

def finish(ob, folder, name, opt, view=(0.8, -1.0, 0.55), note=''):
    """Write <folder>/<name>.fbx (textures beside it in textures/), print its size, render a 3/4 check."""
    lo = Vector([min((ob.matrix_world @ Vector(c))[i] for c in ob.bound_box) for i in range(3)])
    hi = Vector([max((ob.matrix_world @ Vector(c))[i] for c in ob.bound_box) for i in range(3)])
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('MADE %s: size %.3f x %.3f x %.3f (x, depth, up), z %.3f..%.3f, %d tris %s' % (name, *(hi - lo), lo.z, hi.z, tris, note))
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, path_mode='RELATIVE',
                             apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE')
    if opt.get('render', '1') == '1':
        check_render(os.path.join(folder, name + '_preview.png'), lo, hi, view)
    return lo, hi, tris


def check_render(path, lo, hi, view):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 24
    sc.cycles.use_denoising = True
    sc.render.resolution_x = sc.render.resolution_y = 640
    sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new('W')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (1, 1, 1, 1)
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.9
    sc.world = world
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 2.6
    sun.rotation_euler = (math.radians(35), math.radians(10), math.radians(25))
    sc.collection.objects.link(sun)
    centre = (lo + hi) / 2
    radius = (hi - lo).length / 2
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens = 50
    cam.location = centre + Vector(view).normalized() * radius * 3.4
    cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
