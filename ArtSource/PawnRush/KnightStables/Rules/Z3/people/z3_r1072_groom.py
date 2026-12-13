"""Knight stables zone 3, R1072 (12-13): the groom ("KS groom", KnightStablesBuilder.Devices.Tack) built in Blender from the
Codex people sheet (Docs/.../Z3_tack_bridge_gate/r1095_sheets/Z3_R1095_sheet_people.png, the left figure), to be rigged
by the flag yard's rig (z3_r1072_rig.py -> ArtSource/PawnRush/FlagDrillYard/Rig/fdy_rig.py).

The orchestrator, for the user ("나머지 작업도 모델링 시작해"): the people straight in Blender, not waiting for Tripo - a
simple toy figure (round body, big head, mitten hands). The horse masters are not here: the user makes them in Tripo
("말 주인은 트리포로 해서 줄게", pictures in r1072_masters/).

A one-piece toy figure 1.3 m tall (the C#'s grey person: a 0.9 m body and a 0.38 m head, top 1.27), feet at z 0, front at
Blender -Y, up +Z, the figure's left at +X - fdy_rig's frame. Arms a little away from the body and the legs a little apart
(a gap under each arm and between the knees), so the rig's capsules give each part one bone. Flat cap, curly brown hair,
painted dot eyes and pink cheeks, a cream shirt with the sleeves rolled to the elbow, a long brown leather apron with two
pockets and a bib on straps, olive trousers, brown boots. One mesh, one material, one palette picture
(Z3_A20_groom_BaseColor.png, 4 x 4 colour cells). Writes people/Z3_A20_groom/Z3_A20_groom.fbx and .json (the rig's
joints as fractions of the height, as fdy_rig reads them).

  blender -b --factory-startup --python z3_r1072_groom.py
"""
import json
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
NAME = 'Z3_A20_groom'
OUT = os.path.join(HERE, NAME)

# palette cells (sRGB), measured off the sheet's left figure by eye
CELLS = {
    'skin': (0.98, 0.80, 0.66), 'cheek': (0.96, 0.62, 0.58), 'eye': (0.24, 0.13, 0.08), 'hair': (0.47, 0.27, 0.15),
    'cap': (0.56, 0.34, 0.20), 'cap_dark': (0.45, 0.26, 0.15), 'shirt': (0.96, 0.89, 0.74), 'shirt_dark': (0.88, 0.79, 0.62),
    'apron': (0.50, 0.27, 0.15), 'apron_dark': (0.40, 0.21, 0.11), 'trousers': (0.42, 0.42, 0.24), 'boot': (0.47, 0.27, 0.15),
    'sole': (0.30, 0.17, 0.09), 'strap': (0.43, 0.23, 0.12),
}
ORDER = list(CELLS)
GRID = 4


def cell_uv(name):
    i = ORDER.index(name)
    return ((i % GRID) + 0.5) / GRID, ((i // GRID) + 0.5) / GRID


def palette_png(path, res=256):
    img = np.ones((res, res, 4), np.float32)
    c = res // GRID
    for i, name in enumerate(ORDER):
        x, y = i % GRID, i // GRID
        img[y * c:(y + 1) * c, x * c:(x + 1) * c, :3] = CELLS[name]
    im = bpy.data.images.new(NAME + '_BaseColor', res, res, alpha=False)
    im.pixels[:] = img.reshape(-1)
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    return im


class Fig:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')

    def put(self, tmp, cell):
        """Copy a temporary bmesh in, every loop on its colour cell."""
        uv = cell_uv(cell)
        vmap = {v: self.bm.verts.new(v.co) for v in tmp.verts}
        for f in tmp.faces:
            nf = self.bm.faces.new([vmap[v] for v in f.verts])
            nf.smooth = True
            for lp in nf.loops:
                lp[self.uv].uv = uv
        tmp.free()

    def blob(self, centre, radii, cell, segs=16, rings=10, rot=None):
        """An ellipsoid: semi-axes `radii` along x, y, z (turned by `rot`, a 3x3)."""
        tmp = bmesh.new()
        bmesh.ops.create_uvsphere(tmp, u_segments=segs, v_segments=rings, radius=1.0)
        m = Matrix.Diagonal(Vector(radii))
        if rot is not None:
            m = rot @ m
        for v in tmp.verts:
            v.co = m @ v.co + Vector(centre)
        self.put(tmp, cell)

    def limb(self, a, b, r0, r1, cell, segs=12, rings=8, over=0.35):
        """A tapered capsule-like ellipsoid from a to b (radius r0 at a, r1 at b), running `over` radii past each end."""
        a, b = Vector(a), Vector(b)
        d = b - a
        L = d.length
        z = d.normalized()
        x = z.orthogonal().normalized()
        y = z.cross(x)
        rot = Matrix((x, y, z)).transposed()
        tmp = bmesh.new()
        bmesh.ops.create_uvsphere(tmp, u_segments=segs, v_segments=rings, radius=1.0)
        half = L / 2 + over * (r0 + r1) / 2
        for v in tmp.verts:
            t = (v.co.z + 1) / 2                          # 0 at a, 1 at b
            r = r0 + (r1 - r0) * t
            v.co = rot @ Vector((v.co.x * r, v.co.y * r, v.co.z * half)) + (a + b) / 2
        self.put(tmp, cell)

    def ring(self, centre, axis, r_major, r_minor, cell, segs=14, sides=6):
        """A torus round `axis` (a rolled cuff)."""
        z = Vector(axis).normalized()
        x = z.orthogonal().normalized()
        y = z.cross(x)
        tmp = bmesh.new()
        grid = []
        for i in range(segs):
            u = 2 * math.pi * i / segs
            row = []
            for j in range(sides):
                w = 2 * math.pi * j / sides
                p = (x * math.cos(u) + y * math.sin(u)) * (r_major + r_minor * math.cos(w)) + z * (r_minor * math.sin(w))
                row.append(tmp.verts.new(p + Vector(centre)))
            grid.append(row)
        for i in range(segs):
            for j in range(sides):
                tmp.faces.new((grid[i][j], grid[(i + 1) % segs][j], grid[(i + 1) % segs][(j + 1) % sides], grid[i][(j + 1) % sides]))
        self.put(tmp, cell)

    def box(self, lo, hi, cell, bevel=0.01, segs=2, curve=0.0, flare=0.0):
        """A bevelled box; `curve` bends its x round the body (its front pushed back at the sides by curve * x^2),
        `flare` widens it toward the bottom (that much wider at the bottom than at the top)."""
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0)
        lo, hi = Vector(lo), Vector(hi)
        lo, hi = Vector(map(min, lo, hi)), Vector(map(max, lo, hi))
        for v in tmp.verts:
            v.co = Vector((lo.x + (v.co.x + 0.5) * (hi.x - lo.x), lo.y + (v.co.y + 0.5) * (hi.y - lo.y),
                           lo.z + (v.co.z + 0.5) * (hi.z - lo.z)))
        if bevel > 0:
            bmesh.ops.bevel(tmp, geom=list(tmp.edges), offset=bevel, segments=segs, affect='EDGES', profile=0.5)
        if curve:
            bmesh.ops.subdivide_edges(tmp, edges=[e for e in tmp.edges if abs(e.verts[0].co.x - e.verts[1].co.x) > 0.05],
                                      cuts=4, use_grid_fill=True)
            cx = (lo.x + hi.x) / 2
            for v in tmp.verts:
                v.co.x = cx + (v.co.x - cx) * (1.0 + flare * (hi.z - v.co.z) / (hi.z - lo.z))
                v.co.y += curve * (v.co.x - cx) ** 2
        self.put(tmp, cell)


# ---------------------------------------------------------------- the figure (metres; x its left, -y its front, z up)

J = {
    'root': (0, 0, 0), 'root_tip': (0, 0.13, 0),
    'pelvis': (0, 0, 0.42), 'waist': (0, 0, 0.52), 'chest': (0, 0, 0.64), 'neck': (0, 0, 0.79), 'head': (0, 0, 0.85),
    'head_top': (0, 0, 1.30),
    'clavicle.L': (0.05, 0, 0.75), 'shoulder.L': (0.175, 0, 0.745), 'elbow.L': (0.235, 0, 0.575),
    'wrist.L': (0.28, -0.01, 0.425), 'hand_tip.L': (0.30, -0.02, 0.335),
    'hip.L': (0.08, 0, 0.40), 'knee.L': (0.085, 0, 0.225), 'ankle.L': (0.085, 0, 0.075), 'toe.L': (0.085, -0.135, 0.025),
}


def build():
    F = Fig()
    jl = {k: Vector(v) for k, v in J.items()}
    mirror = lambda v: Vector((-v.x, v.y, v.z))
    # head
    F.blob((0, -0.005, 1.02), (0.205, 0.19, 0.195), 'skin', 20, 12)
    for s in (1, -1):
        F.blob((s * 0.2, 0.01, 1.01), (0.035, 0.03, 0.05), 'skin', 8, 6)                       # ears
        F.blob((s * 0.072, -0.18, 1.035), (0.022, 0.012, 0.03), 'eye', 8, 6)                   # painted dot eyes
        F.blob((s * 0.118, -0.155, 0.975), (0.035, 0.012, 0.022), 'cheek', 8, 6)               # cheeks
    # curly hair round the back and sides under the cap
    for k in range(7):
        a = math.radians(-70 + 140 * k / 8) + math.pi / 2
        F.blob((0.19 * math.cos(a), 0.17 * math.sin(a) * 0.9 + 0.03, 1.05 + 0.03 * math.sin(3 * k)), (0.066, 0.062, 0.06),
               'hair', 8, 6)
    for s in (1, -1):
        F.blob((s * 0.17, -0.07, 1.10), (0.05, 0.05, 0.045), 'hair', 8, 6)
    # flat cap: crown, band and brim
    F.blob((0, 0.01, 1.165), (0.225, 0.215, 0.105), 'cap', 20, 8)
    F.blob((0, 0.0, 1.13), (0.215, 0.205, 0.045), 'cap_dark', 20, 5)
    F.blob((0, -0.15, 1.135), (0.17, 0.11, 0.025), 'cap_dark', 16, 6)
    F.blob((0, 0.0, 1.245), (0.03, 0.03, 0.02), 'cap_dark', 8, 5)                              # the button on top
    # neck and collar
    F.limb((0, 0, 0.77), (0, 0, 0.86), 0.06, 0.06, 'skin', 10, 6)
    for s in (1, -1):
        F.blob((s * 0.055, -0.07, 0.79), (0.06, 0.035, 0.03), 'shirt', 10, 6,
               Matrix.Rotation(math.radians(-25 * s), 3, 'Y'))
    # body: shirt (chest) and trousers (hips)
    F.blob((0, 0, 0.635), (0.19, 0.14, 0.18), 'shirt', 16, 10)
    F.blob((0, 0, 0.465), (0.175, 0.13, 0.11), 'trousers', 16, 8)
    # apron: bib, skirt to the knees, pockets, straps over the shoulders, waist tie
    F.box((-0.115, -0.163, 0.50), (0.115, -0.13, 0.735), 'apron', 0.014, 2, curve=0.8, flare=0.25)
    F.box((-0.17, -0.168, 0.205), (0.17, -0.128, 0.525), 'apron', 0.018, 2, curve=1.1, flare=0.3)
    for s in (1, -1):
        F.box((s * 0.035, -0.19, 0.28), (s * 0.165, -0.165, 0.40), 'apron_dark', 0.014, 2, curve=0.6)
        F.limb((s * 0.115, -0.15, 0.74), (s * 0.13, 0.11, 0.70), 0.022, 0.022, 'strap', 8, 6, over=0.6)
    F.limb((-0.18, 0.0, 0.53), (0.18, 0.0, 0.53), 0.03, 0.03, 'strap', 10, 6, over=0.2)           # waist tie round
    # arms: sleeve to the elbow, a rolled cuff, bare forearm, mitten hand with a thumb
    for s, mir in ((1, lambda v: v), (-1, mirror)):
        sh, el, wr, tip = (mir(jl[k]) for k in ('shoulder.L', 'elbow.L', 'wrist.L', 'hand_tip.L'))
        F.blob(sh + Vector((-s * 0.02, 0, -0.005)), (0.062, 0.066, 0.06), 'shirt', 10, 6)            # the shoulder's round
        F.limb(sh, el, 0.066, 0.06, 'shirt', 10, 6)
        F.ring(el + (wr - el) * 0.08, wr - el, 0.06, 0.028, 'shirt_dark', 12, 5)
        F.limb(el + (wr - el) * 0.12, wr, 0.05, 0.043, 'skin', 10, 6)
        d = (tip - wr).normalized()
        F.limb(wr + d * 0.01, tip, 0.05, 0.045, 'skin', 12, 8, over=0.5)
        F.blob(wr + d * 0.045 + Vector((0, -0.045, 0)), (0.022, 0.03, 0.022), 'skin', 8, 6)        # the thumb, to the front
    # legs: baggy olive trousers to the boot tops, boots with a toe and a sole
    for s, mir in ((1, lambda v: v), (-1, mirror)):
        hp, kn, an, toe = (mir(jl[k]) for k in ('hip.L', 'knee.L', 'ankle.L', 'toe.L'))
        F.limb(hp + Vector((0, 0, 0.03)), kn, 0.082, 0.072, 'trousers', 10, 6)
        F.limb(kn, an + Vector((0, 0, 0.06)), 0.072, 0.066, 'trousers', 10, 6)
        F.limb(an + Vector((0, 0, 0.0)), an + Vector((0, 0, 0.11)), 0.072, 0.072, 'boot', 12, 6, over=0.2)
        F.blob(an + Vector((0, -0.045, -0.02)), (0.074, 0.115, 0.058), 'boot', 12, 7)
        F.blob(an + Vector((0, -0.045, -0.062)), (0.07, 0.112, 0.014), 'sole', 12, 4)
    bm = F.bm
    zmin = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z -= zmin
    me = bpy.data.meshes.new(NAME)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    return bpy.data.objects.new(NAME, me), zmin


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    png = os.path.join(OUT, NAME + '_BaseColor.png')
    im = palette_png(png)
    ob, zmin = build()
    m = bpy.data.materials.new('MAT_' + NAME)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.6
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = im
    tex.interpolation = 'Closest'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    ob.data.materials.append(m)
    bpy.context.scene.collection.objects.link(ob)
    zs = [v.co.z for v in ob.data.vertices]
    H = max(zs) - min(zs)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    joints = {k: [round(c / H, 4) for c in (v[0], v[1], v[2] - zmin)] for k, v in J.items()}
    cfg = {'rig': {'clips': 'groom', 'joints': joints,
                   'radius': {'upper_arm': 0.052, 'forearm': 0.04, 'hand': 0.042, 'thigh': 0.064, 'shin': 0.056,
                              'foot': 0.06, 'chest': 0.15, 'spine': 0.14, 'hips': 0.135, 'head': 0.17, 'neck': 0.05},
                   'regions': [{'box': [-0.2, 0.2, -0.2, 0.2, 0.62, 1.02], 'bone': 'head'}]}}
    with open(os.path.join(OUT, NAME + '.json'), 'w', encoding='utf-8') as f:
        json.dump(cfg, f, indent=1)
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('z3_r1072_groom: H %.3f m, %d triangles, %d vertices, size %s' % (H, tris, len(ob.data.vertices),
                                                                        [round(v, 3) for v in ob.dimensions]))


main()
