"""Z3_A04 tack rack beam, made by hand in Blender (no AI 3D; out of the GPU queue 12-12, user "응 그렇게 해").

Like the picture Z3_A04_tack_rack_beam.png: a squared beam on two posts, a brace under each end, iron bands at the ends and
the middle, iron shoes on the post feet, iron pegs sticking out of the front. The numbers are the C#'s
(KnightStablesBuilder.Sheet.cs, the harness rack): posts 0.18 square at TackX0 - 0.25 and TackX1 + 0.25 (x -2.25 / +2.25 from
the centre), the beam 4.8 long with its middle 0.9 over the parapet top, pegs every 1 m from TackX0 + 0.5 (x -1.5 .. 1.5).
Size 4.8 (x) x 1.01 (up) x about 0.4 with the pegs (y), origin at the base centre, the pegs on -y (the stand-in's -z, the yard).
Two materials: wood (a grain texture from the picture's colours, the grain along each piece) and iron (flat).

Run (CPU only, no GPU):
  blender -b --factory-startup --python z3_rack_beam.py -- [--out <dir>] [--render 1]
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
NAME = 'Z3_A04_tack_rack_beam'
PICTURE = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Z3_tack_bridge_gate', NAME + '.png')

WIDTH, TOP = 4.8, 1.01                 # the stand-in: 4.8 wide, from the parapet top (0) to the beam's top
BEAM_H, BEAM_D = 0.24, 0.24            # the C#'s beam is 0.22 square, centred 0.9 up: a touch fatter, same top
POST_X, POST_W = 2.25, 0.20
PEGS_X = (-1.5, -0.5, 0.5, 1.5)
BANDS_X = (-1.95, 0.0, 1.95)
BEVEL = 0.025


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    return {a[i].lstrip('-'): a[i + 1] for i in range(0, len(a) - 1, 2)}


def picture_colours():
    """Wood (dark grain, mid, light) and iron from the picture: saturated orange pixels vs grey ones, white left out."""
    img = bpy.data.images.load(PICTURE)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)[:, :3]
    bpy.data.images.remove(img)
    px = px[px.min(axis=1) < 0.85]
    sat = px.max(axis=1) - px.min(axis=1)
    wood, iron = px[(sat > 0.25) & (px[:, 0] > px[:, 2])], px[sat < 0.08]
    lum = wood @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    order = np.argsort(lum)
    band = lambda a, b: wood[order[int(a * len(order)):int(b * len(order))]].mean(axis=0)
    ilum = iron @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    iron_mid = iron[(ilum > np.percentile(ilum, 15)) & (ilum < np.percentile(ilum, 45))].mean(axis=0)
    iron_mid = iron_mid.mean() + (iron_mid - iron_mid.mean()) * 0.5      # the edge pixels carry the wood's orange: half the tint
    return (band(0.05, 0.2), band(0.4, 0.6), band(0.85, 0.97)), iron_mid


def grain_texture(path, dark, mid, light, res=512, seed=4):
    """Grain lines along U (the piece's length): wavy streaks across V, a few darker lines, soft noise."""
    rnd = np.random.default_rng(seed)
    u = (np.arange(res) + 0.5) / res
    v = (np.arange(res) + 0.5) / res
    U, V = np.meshgrid(u, v)                                         # rows = v
    wave = 0.004 * np.sin(2 * math.pi * (2 * U + rnd.random())) + 0.002 * np.sin(2 * math.pi * (7 * U + rnd.random()))
    w = V + wave
    t = np.zeros_like(U)
    for f, amp in ((7, 0.07), (17, 0.06), (37, 0.05), (83, 0.04)):
        t += amp * np.sin(2 * math.pi * (f * w + rnd.random()))
    lines = np.clip((np.abs(np.sin(2 * math.pi * 9 * w + 1.3)) - 0.93) * 10.0, 0, 1)   # thin dark grain lines
    t = np.clip(0.55 + t - 0.22 * lines, 0, 1)[..., None]
    col = np.where(t < 0.5, dark + (mid - dark) * (t / 0.5), mid + (light - mid) * ((t - 0.5) / 0.5))
    col = col + rnd.normal(0, 0.01, col.shape).astype(np.float32)
    rgba = np.concatenate([np.clip(col, 0, 1), np.ones((res, res, 1), np.float32)], axis=2)
    img = bpy.data.images.new(NAME + '_BaseColor', res, res, alpha=False)
    img.pixels[:] = rgba.reshape(-1).astype(np.float32)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return img


class Parts:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')
        self.n = 0

    def box(self, mat, lo, hi, along='x', bevel=BEVEL, rot=None, pivot=None):
        """A bevelled box lo..hi; `along` = the grain's axis. Optionally turned by `rot` about `pivot`."""
        bm = bmesh.new()
        size = Vector(hi) - Vector(lo)
        bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((Vector(lo) + Vector(hi)) / 2) @ Matrix.Diagonal(size.to_4d()))
        if bevel:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(size) * 0.3), segments=2, affect='EDGES', profile=0.5)
        if rot is not None:
            bmesh.ops.rotate(bm, verts=list(bm.verts), cent=pivot, matrix=rot)
        self.add(bm, mat, along, rot)

    def add(self, bm, mat, along='x', rot=None):
        """Merge a piece in, its UVs projected from each face's normal (grain along `along`, in the piece's own frame)."""
        inv = rot.inverted() if rot is not None else Matrix.Identity(3)
        k = {'x': 0, 'y': 1, 'z': 2}[along]
        bm.normal_update()
        me = bpy.data.meshes.new('tmp')
        bm.to_mesh(me)
        bm.free()
        start = len(self.bm.faces)
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        self.bm.faces.ensure_lookup_table()
        for f in self.bm.faces[start:]:
            f.material_index = mat
            nrm = inv @ f.normal
            ax = max(range(3), key=lambda i: abs(nrm[i]))
            others = [i for i in range(3) if i != ax]
            uax = k if k in others else others[0]
            vax = [i for i in others if i != uax][0]
            for loop in f.loops:
                p = inv @ loop.vert.co
                loop[self.uv].uv = (p[uax] * 0.35 + 0.13 * self.n, p[vax] * 0.7 + 0.31 * self.n)
        self.n += 1


def cylinder(r, h, segs=12):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=h)
    return bm


def build():
    P = Parts()
    WOOD, IRON = 0, 1
    y0, y1 = -BEAM_D / 2, BEAM_D / 2
    bz0 = TOP - BEAM_H
    P.box(WOOD, (-WIDTH / 2, y0, bz0), (WIDTH / 2, y1, TOP), 'x', bevel=0.035)                     # the beam
    for s in (-1, 1):
        x = s * POST_X
        P.box(WOOD, (x - POST_W / 2, -POST_W / 2, 0.0), (x + POST_W / 2, POST_W / 2, bz0 + 0.01), 'z')   # the post
        P.box(IRON, (x - POST_W / 2 - 0.03, -POST_W / 2 - 0.03, 0.0), (x + POST_W / 2 + 0.03, POST_W / 2 + 0.03, 0.13), bevel=0.015)  # its shoe
        # the brace: from the post's inner face 0.4 up to the beam's underside, leaning in
        a = Vector((x - s * POST_W / 2, 0.0, 0.40))
        b = Vector((x - s * (POST_W / 2 + 0.42), 0.0, bz0))
        mid, d = (a + b) / 2, b - a
        ang = math.atan2(d.z, d.x)
        L = d.length + 0.06
        P.box(WOOD, (mid.x - L / 2, -0.06, mid.z - 0.05), (mid.x + L / 2, 0.06, mid.z + 0.05), 'x', bevel=0.015,
              rot=Matrix.Rotation(-ang, 3, 'Y'), pivot=mid)
        for p in (a + d * 0.18, a + d * 0.82):                                                   # its bolt heads, front
            bm = cylinder(0.022, 0.02, 10)
            bmesh.ops.transform(bm, verts=list(bm.verts), matrix=Matrix.Translation((p.x, -0.065, p.z)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
            P.add(bm, IRON)
    for x in BANDS_X:                                                                            # iron bands round the beam
        w = 0.11
        P.box(IRON, (x - w / 2, y0 - 0.015, bz0 - 0.015), (x + w / 2, y1 + 0.015, TOP + 0.015), bevel=0.01)
        for z in (bz0 + 0.06, TOP - 0.06):                                                       # two rivets on its face
            bm = bmesh.new()
            bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=4, radius=0.018)
            bmesh.ops.transform(bm, verts=list(bm.verts), matrix=Matrix.Translation((x, y0 - 0.017, z)) @ Matrix.Diagonal((1, 0.5, 1, 1)))
            P.add(bm, IRON)
    zc = bz0 + BEAM_H / 2
    for x in PEGS_X:                                                                             # the pegs: washer, rod, knob
        for r, h, yc in ((0.055, 0.025, y0 - 0.0125), (0.03, 0.13, y0 - 0.025 - 0.065), (0.042, 0.04, y0 - 0.155 - 0.02)):
            bm = cylinder(r, h, 14)
            bmesh.ops.transform(bm, verts=list(bm.verts), matrix=Matrix.Translation((x, yc, zc)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
            P.add(bm, IRON)
    me = bpy.data.meshes.new(NAME)
    P.bm.to_mesh(me)
    P.bm.free()
    for p in me.polygons:
        p.use_smooth = False
    ob = bpy.data.objects.new(NAME, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def materials(img, iron):
    wood = bpy.data.materials.new('MAT_' + NAME + '_wood')
    wood.use_nodes = True
    nt = wood.node_tree
    bsdf = nt.nodes['Principled BSDF']
    bsdf.inputs['Roughness'].default_value = 0.7
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    m_iron = bpy.data.materials.new('MAT_' + NAME + '_iron')
    m_iron.use_nodes = True
    b = m_iron.node_tree.nodes['Principled BSDF']
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in iron]
    b.inputs['Base Color'].default_value = (*lin, 1.0)
    b.inputs['Metallic'].default_value = 0.6
    b.inputs['Roughness'].default_value = 0.45
    m_iron.diffuse_color = (*lin, 1.0)
    return wood, m_iron


def render_preview(path):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 32
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = 1200, 600
    sc.render.image_settings.file_format = 'JPEG'
    world = bpy.data.worlds.new('W')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.85, 0.87, 0.9, 1)
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.9
    sc.world = world
    bpy.ops.mesh.primitive_plane_add(size=12)
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(45), 0.0, math.radians(-30))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens = 50
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = (-3.4, -8.6, 2.3)                     # front left, a little above, like the picture
    cam.rotation_euler = (Vector((0.0, 0.0, 0.5)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    opt = args()
    out = os.path.abspath(opt.get('out', os.path.join(REPO, 'ArtSource', 'PawnRush', 'KnightStables', 'Models', 'Z3', NAME)))
    os.makedirs(os.path.join(out, 'textures'), exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    (dark, mid, light), iron = picture_colours()
    print('Z3 rack colours (sRGB) wood %s / %s / %s, iron %s' % tuple(str(np.round(c, 3).tolist()) for c in (dark, mid, light, iron)))
    img = grain_texture(os.path.join(out, 'textures', NAME + '_BaseColor.png'), dark, mid, light)
    ob = build()
    for m in materials(img, iron):
        ob.data.materials.append(m)
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('Z3 rack beam: %d triangles, size %s' % (tris, [round(v, 3) for v in ob.dimensions]))
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, NAME + '.fbx'), use_selection=True, path_mode='RELATIVE',
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE')
    if opt.get('render', '1') == '1':
        render_preview(os.path.join(out, NAME + '_preview.jpg'))


main()
