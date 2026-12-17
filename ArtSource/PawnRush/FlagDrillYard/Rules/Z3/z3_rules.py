"""Flag Drill Yard zone 3 - the rules: dimensions, placing and repeating only, from z3_layout.py (the C#'s numbers).

Builds in Blender the east band gallery, the reviewing stand with its sabre arches, the terrace, the king's flagpole and
the exit: the rule-made parts (walls, flagstones, the balustrade runs, the seats, the sabres, the pole's shaft) and every
AI-3D asset on its real place - the chosen model from ../../Models/Z3/<asset>/ where it exists, otherwise a violet
stand-in box. What each part is and why: Docs/PawnRush/ConceptArt/FlagDrillYardAssets/Z3_band_stand_terrace/NOTES.md.

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python z3_rules.py --
        [--out <dir>] [--res 1280x720] [--samples 16] [--views gallery,arches,stand,terrace,ramp,top,finial] [--save 1] [--no-render 1]

CPU only (Cycles on the CPU; no GPU is asked for - the 3D queue owns it). No flag cloth movement, no sabre motion:
those are Unity code (U1, U2); the sabres are drawn in their built pose (front pair raised 80 degrees, back pair
crossed). Rules never move the way: art keeps behind a judgment face (2 cm proud at most).
The game's frame (x east, y up, z north) becomes Blender's (x, z, y). Writes <out>/z3_placements.json.

Model fix values (Models/Z3/<asset>/<asset>.json, all optional; the FBX itself is untouched):
  turn         degrees about up, so the model's front looks at Blender -Y (the kit's front) before fitting
  fit          "height" (default: uniform, to the place box's height), "axes" (each axis to the place box) or "none"
               (as built: the Blender-made assets are made at their real size on the judgment)
  made         "blender" (the asset's own <asset>_make.py) or "trellis" (the local 3D kit) - a note only
  cut_below / cut_above   model-local heights (metres, as the FBX comes in) below / above which the mesh is cut away
  scale_xy     narrow (or widen) across, height kept
"""
import os
import sys
import json
import math
import bpy
import bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import z3_layout as L   # noqa: E402

PICTURES = 'Docs/PawnRush/ConceptArt/FlagDrillYardAssets/Z3_band_stand_terrace/'
MODELS = os.path.normpath(os.path.join(HERE, '..', '..', 'Models', 'Z3'))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))

MATS = {   # base colour, roughness (the FD style sheet: cream stone, honey timber, navy and red coats, gold;
           # flag / joint sampled from FDX_Z3_2's floor, mean (240, 208, 185))
    'wall': ('#dccfb6', 0.85), 'wall2': ('#cbbda2', 0.85), 'flag': ('#eed0b8', 0.8), 'joint': ('#c8ab94', 0.9),
    'stone': ('#e3d6bf', 0.8), 'wood': ('#c9965a', 0.7), 'pole': ('#d8883a', 0.6), 'wood2': ('#a8743f', 0.7), 'iron': ('#3f4248', 0.45),
    'cloth': ('#2f4f9a', 0.75), 'gold': ('#d6a53a', 0.35), 'steel': ('#c9cdd3', 0.25), 'standard': ('#b8262b', 0.8),
    'placeholder': ('#c25cf0', 0.5), 'ground': ('#9fae7c', 0.95), 'skin_wall': ('#e6c9b0', 0.7), 'skin_base': ('#e6c9b0', 0.7),
}

# R01 skin: the stone walls wear the wall cut from the concept sheet (user 12-12 "벽은 시트처럼"), the one set the three
# zones share (NOTES section 3: "돌벽 R01 텍스처는 세 구역이 한 벌"). Zone 1 makes it (Models/Z1/_build/wall_from_sheet.py,
# read only here): a tile of small marbled ashlar courses and a plinth tile; wall_tiles.json gives the metres one tile
# covers. Without those files the walls fall back to the flat colour. Zone 3's sheet (FDX_Z3_2 / 3) shows the same pink-cream
# ashlar in bigger blocks and a little brighter: sampled wall means (216, 179, 156) against the tile's (195, 159, 140) ->
# SKIN_VALUE 1.12, and the tile laid SKIN_SCALE 1.6 times larger (courses 0.5 -> 0.8 m). Same picture, no new file.
SKIN_SCALE, SKIN_VALUE, SKIN_SAT = 1.6, 1.12, 0.85      # (and a little less saturated: the sheet's walls read paler)
SKIN_DIR = os.path.normpath(os.path.join(HERE, '..', '..', 'Models', 'Z1', '_build'))
SKIN_FILES = {'skin_wall': 'fdy_z1_wall', 'skin_base': 'fdy_z1_wallbase'}
try:
    with open(os.path.join(SKIN_DIR, 'wall_tiles.json'), encoding='utf-8') as _f:
        _t = json.load(_f)
    SKIN_TILES = {'skin_wall': tuple(v * SKIN_SCALE for v in _t['wall']), 'skin_base': tuple(v * SKIN_SCALE for v in _t['wallbase'])}
    SKIN = all(os.path.isfile(os.path.join(SKIN_DIR, 'textures', f + '.png')) for f in SKIN_FILES.values())
except (OSError, KeyError, ValueError):
    SKIN_TILES, SKIN = {'skin_wall': (8.0, 2.0), 'skin_base': (8.0, 0.85)}, False


# ---------------------------------------------------------------- small helpers (game frame)

def G(x, y, z):
    return Vector((x, y, z))


def to_blender(p):
    return Vector((p.x, p.z, p.y))


def material(key):
    name = 'Z3_' + key
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    h, rough = MATS[key]
    rgb = [int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (*lin, 1.0)
    bsdf.inputs['Roughness'].default_value = rough
    if key in ('gold', 'steel', 'iron'):
        bsdf.inputs['Metallic'].default_value = 0.8
    if key in SKIN_FILES and SKIN:
        nt = m.node_tree
        tex = nt.nodes.new('ShaderNodeTexImage')
        tex.image = bpy.data.images.load(os.path.join(SKIN_DIR, 'textures', SKIN_FILES[key] + '.png'), check_existing=True)
        hsv = nt.nodes.new('ShaderNodeHueSaturation')
        hsv.inputs['Value'].default_value = SKIN_VALUE
        hsv.inputs['Saturation'].default_value = SKIN_SAT
        nt.links.new(tex.outputs['Color'], hsv.inputs['Color'])
        nt.links.new(hsv.outputs['Color'], bsdf.inputs['Base Color'])
        nrm = nt.nodes.new('ShaderNodeTexImage')
        nrm.image = bpy.data.images.load(os.path.join(SKIN_DIR, 'textures', SKIN_FILES[key] + '_n.png'), check_existing=True)
        nrm.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(nrm.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    m.diffuse_color = (*lin, 1.0)
    return m


def skin_box(bm_by_key, key, x0, x1, y0, y1, z0, z1, v0):
    """A box (game frame, min/max) into the bmesh of key with metre UVs over one skin tile: u runs along each side,
    v up from v0 (so the courses count from the wall's foot)."""
    tw, th = SKIN_TILES[key]
    bm = bm_by_key.setdefault(key, bmesh.new())
    uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new('UVMap')
    vs = [bm.verts.new(to_blender(G(x, y, z))) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
    for f in [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]:
        face = bm.faces.new([vs[i] for i in f])
        face.normal_update()
        n = face.normal
        if n.dot(face.calc_center_median() - to_blender(G((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))) < 0:
            face.normal_flip()
            n = face.normal
        for lp in face.loops:
            c = lp.vert.co              # Blender frame: x, y (= game z), z (= game y)
            if abs(n.z) > .5:
                lp[uv].uv = (c.x / tw, c.y / tw)
            elif abs(n.x) > .5:
                lp[uv].uv = (c.y * (1 if n.x > 0 else -1) / tw, (c.z - v0) / th)
            else:
                lp[uv].uv = (c.x * (-1 if n.y > 0 else 1) / tw, (c.z - v0) / th)


def write_skins(bm_by_key, name, col):
    for key, bm in bm_by_key.items():
        me = bpy.data.meshes.new(name + '_' + key)
        bm.to_mesh(me)
        bm.free()
        me.materials.append(material(key))
        ob = bpy.data.objects.new(name + '_' + key, me)
        col.objects.link(ob)


class Mesh:
    """Boxes and prisms gathered per material, written as one object per (rule, material)."""

    def __init__(self):
        self.parts = {}

    def _add(self, mat, verts, faces):
        vs, fs = self.parts.setdefault(mat, ([], []))
        base = len(vs)
        vs.extend(verts)
        fs.extend([tuple(base + i for i in f) for f in faces])

    def box(self, mat, c, ax, ay, az):
        """A box at centre c with half-extent vectors ax, ay, az."""
        v = [c + sx * ax + sy * ay + sz * az for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
        self._add(mat, v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])

    def aabb(self, mat, x0, x1, y0, y1, z0, z1):
        self.box(mat, G((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), G((x1 - x0) / 2, 0, 0), G(0, (y1 - y0) / 2, 0), G(0, 0, (z1 - z0) / 2))

    def quad_slab(self, mat, corners, t):
        """A slab under four top corners [(x, y, z)] (counter-clockwise from above), t thick."""
        top = [G(*c) for c in corners]
        bot = [p - G(0, t, 0) for p in top]
        self._add(mat, top + bot, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)])

    def cylinder(self, mat, foot, d, height, seg=24):
        r = d / 2
        ring = [(foot.x + r * math.cos(2 * math.pi * k / seg), foot.z + r * math.sin(2 * math.pi * k / seg)) for k in range(seg)]
        v = [G(x, foot.y, z) for x, z in ring] + [G(x, foot.y + height, z) for x, z in ring]
        n = seg
        self._add(mat, v, [tuple(range(n))[::-1], tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)])

    def ball(self, mat, c, d, seg=10):
        r = d / 2
        v, f = [], []
        rings = seg // 2
        for i in range(rings + 1):
            a = math.pi * i / rings
            for k in range(seg):
                b = 2 * math.pi * k / seg
                v.append(c + G(r * math.sin(a) * math.cos(b), r * math.cos(a), r * math.sin(a) * math.sin(b)))
        for i in range(rings):
            for k in range(seg):
                f.append((i * seg + k, i * seg + (k + 1) % seg, (i + 1) * seg + (k + 1) % seg, (i + 1) * seg + k))
        self._add(mat, v, f)

    def write(self, name, col, bevel=0.015):
        made = []
        for mat, (vs, fs) in self.parts.items():
            me = bpy.data.meshes.new(name + '_' + mat)
            bm = bmesh.new()
            bv = [bm.verts.new(to_blender(p)) for p in vs]
            for f in fs:
                try:
                    bm.faces.new([bv[i] for i in f])
                except ValueError:
                    pass
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(me)
            bm.free()
            me.materials.append(material(mat))
            ob = bpy.data.objects.new(name + '_' + mat, me)
            col.objects.link(ob)
            if bevel:
                m = ob.modifiers.new('bevel', 'BEVEL')
                m.width, m.segments, m.limit_method = bevel, 1, 'ANGLE'
            made.append(ob)
        self.parts = {}
        return made


def collection(name, parent=None):
    c = bpy.data.collections.new(name)
    (parent or bpy.context.scene.collection).children.link(c)
    return c


# ---------------------------------------------------------------- the models

_models = {}
ALT = []      # --alt <dir>[,<dir>]: model folders looked in before Models/Z3 (to compare a candidate without swapping it in)


def reskin(ob, key):
    """Throw away a model's own material and dress it in the sheet stone (key of SKIN_FILES), box-projected from the
    mesh's own coordinates at the wall's tile size, so a 3D model can keep its shape but wear the zone's stone."""
    name = 'Z3_reskin_' + key
    m = bpy.data.materials.get(name)
    if m is None:
        m = material(key).copy()
        m.name = name
        nt = m.node_tree
        tw, th = SKIN_TILES[key]
        coord = nt.nodes.new('ShaderNodeTexCoord')
        mp = nt.nodes.new('ShaderNodeMapping')
        mp.inputs['Scale'].default_value = (1.0 / tw, 1.0 / tw, 1.0 / th)
        nt.links.new(coord.outputs['Object'], mp.inputs['Vector'])
        for n in nt.nodes:
            if n.type == 'TEX_IMAGE':
                n.projection = 'BOX'
                n.projection_blend = 0.3
                nt.links.new(mp.outputs['Vector'], n.inputs['Vector'])
    ob.data.materials.clear()
    ob.data.materials.append(m)


def load_model(name):
    """The chosen 3D model of an asset (Models/Z3/<asset>/<asset>.fbx), imported once, fixed by <asset>.json and kept
    out of the scene (placed as linked copies), or None if there is none yet. The kit's FBX comes in at real size, its
    origin at the base and its front looking at Blender -Y."""
    if name in _models:
        return _models[name]
    path = next((p for p in [os.path.join(d, name, name + '.fbx') for d in ALT + [MODELS]] if os.path.isfile(p)),
                os.path.join(MODELS, name, name + '.fbx'))
    if not os.path.isfile(path):
        _models[name] = None
        return None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    parts = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    for o in list(bpy.data.objects):
        if o not in before and o.type != 'MESH':
            bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = parts[0]
    for o in parts:
        o.select_set(True)
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = parts[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    fix = {}
    tweak = os.path.join(os.path.dirname(path), name + '.json')
    if os.path.isfile(tweak):
        with open(tweak, encoding='utf-8') as f:
            fix = json.load(f)
    me = ob.data
    if fix.get('turn'):
        me.transform(Matrix.Rotation(math.radians(fix['turn']), 4, 'Z'))
    if 'cut_below' in fix or 'cut_above' in fix:
        bm = bmesh.new()
        bm.from_mesh(me)
        if 'cut_below' in fix:
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, fix['cut_below']),
                                   plane_no=(0, 0, 1), clear_inner=True)
        if 'cut_above' in fix:
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, fix['cut_above']),
                                   plane_no=(0, 0, 1), clear_outer=True)
        bm.to_mesh(me)
        bm.free()
    if 'scale_xy' in fix:
        me.transform(Matrix.Diagonal((fix['scale_xy'], fix['scale_xy'], 1.0, 1.0)))
    # the foot to z 0 and the middle over the origin (the kit's origin is at the base; cuts move it)
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    me.transform(Matrix.Translation((-(min(xs) + max(xs)) / 2, -(min(ys) + max(ys)) / 2, -min(zs))))
    size = Vector((max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)))
    if fix.get('reskin'):
        reskin(ob, fix['reskin'])
    for c in ob.users_collection:
        c.objects.unlink(ob)
    _models[name] = (ob, size, fix)
    return _models[name]


def place_model(col, model, tag, foot, front, box, axes=None):
    """A linked copy of a model at foot (game frame), its front (-Y) turned to front (dx, dz), fitted to box (w, h, d):
    uniform by height, or each axis when the fix (or the caller) says so."""
    ob_src, size, fix = model
    ob = bpy.data.objects.new(tag, ob_src.data)
    col.objects.link(ob)
    # 'lift' (m, from the fix) raises the foot, e.g. when a cut took away the part that sat below the C# foot
    ob.location = to_blender(foot + G(0, fix.get('lift', 0.0), 0))
    ob.rotation_euler = (0.0, 0.0, math.atan2(front[0], -front[1]))
    w, h, d = box
    if fix.get('fit') == 'none' and not axes:
        ob.scale = (1.0, 1.0, 1.0)
    elif (axes or fix.get('fit') == 'axes'):
        ob.scale = (w / max(size.x, 1e-6), d / max(size.y, 1e-6), h / max(size.z, 1e-6))
    else:
        s = h / max(size.z, 1e-6)
        ob.scale = (s, s, s)
    return ob


def stand_in(col, tag, foot, front, box):
    f = G(front[0], 0, front[1]).normalized()
    side = G(-f.z, 0, f.x)
    w, h, d = box
    m = Mesh()
    m.box('placeholder', foot + G(0, h / 2, 0), side * w / 2, G(0, h / 2, 0), f * d / 2)
    m.box('iron', foot + G(0, h + 0.05, 0) + f * d * 0.4, side * 0.08, G(0, 0.05, 0), f * 0.25)
    return m.write(tag, col, bevel=0)


def rel(path):
    return os.path.relpath(path, REPO).replace('\\', '/')


# ---------------------------------------------------------------- R01 walls, R02 floors

def rule_walls(col):
    """R01 The solid stone masses from the ground (not held): the east gallery, the bridge landing, the stand, the
    terrace, the platform beside the stand. A darker plinth course at the foot. Their surface is one tiling texture."""
    m = Mesh()
    masses = [(L.EAST_X0, L.EAST_X1, L.EAST_Y, L.EAST_Z0, L.EAST_RAMP_Z0),
              (L.EAST_X0, L.EAST_X1, L.EAST_Y, L.EAST_RAMP_Z0, L.EAST_RAMP_Z1),
              (L.EAST_X0, L.EAST_X1, L.STAND_Y, L.EAST_RAMP_Z1, L.EAST_LAND_Z1),
              (-L.STAND_X, L.STAND_X, L.STAND_Y, L.STAND_Z0, L.STAND_Z1),
              (-L.TERRACE_X, L.TERRACE_X, L.STAND_Y, L.STAND_Z1, L.EXIT_Z)]
    skins = {}
    base_h = SKIN_TILES['skin_base'][1]
    for x0, x1, top, z0, z1 in masses:
        if SKIN:      # the sheet's plinth course at the foot, its ashlar above, a plain cornice band under the floor
            skin_box(skins, 'skin_base', x0 - 0.03, x1 + 0.03, 0.0, base_h, z0 - 0.03, z1 + 0.03, 0.0)
            skin_box(skins, 'skin_wall', x0, x1, base_h, top - 0.06, z0, z1, base_h)
        else:
            m.aabb('wall', x0, x1, 0.0, top - 0.06, z0, z1)
            m.aabb('wall2', x0 - 0.08, x1 + 0.08, 0.0, 0.8, z0 - 0.08, z1 + 0.08)
        m.aabb('wall2', x0 - 0.05, x1 + 0.05, top - 0.5, top - 0.06, z0 - 0.05, z1 + 0.05)      # the cornice course
    m.write('Z3_R01_stone_masses', col, bevel=0)
    write_skins(skins, 'Z3_R01_stone_masses', col)
    gm = Mesh()
    gm.aabb('ground', -40.0, 40.0, -0.05, 0.0, 40.0, 150.0)
    gm.write('Z3_context_ground', col, bevel=0)


def flags(m, x0, x1, z0, z1, y):
    """Flagstones of about FLAG m with 2 cm joints over a joint-coloured bed (flat areas)."""
    m.aabb('joint', x0, x1, y - 0.06, y - 0.005, z0, z1)
    nx, nz = max(1, round((x1 - x0) / L.FLAG)), max(1, round((z1 - z0) / L.FLAG))
    sx, sz = (x1 - x0) / nx, (z1 - z0) / nz
    for i in range(nx):
        for j in range(nz):
            off = 0.5 * sz if i % 2 else 0.0          # every other column offset half a stone
            za, zb = z0 + j * sz + off, z0 + (j + 1) * sz + off
            if zb > z1 + 1e-6:
                za, zb = z0 + j * sz + off - nz * sz, z0 + (j + 1) * sz + off - nz * sz
                if zb <= z0:
                    continue
            za, zb = max(za, z0), min(zb, z1)
            m.aabb('flag', x0 + i * sx + 0.01, x0 + (i + 1) * sx - 0.01, y - 0.05, y, za + 0.01, zb - 0.01)
            if off and j == 0:   # the half stone at the start of an offset column
                m.aabb('flag', x0 + i * sx + 0.01, x0 + (i + 1) * sx - 0.01, y - 0.05, y, z0 + 0.01, z0 + off - 0.01)
    return nx * nz


def rule_floors(col):
    """R02 Cream flagstones: the gallery walk, the bridge landing, the stand's forecourt and aisle, the terrace; the two
    ramps as plain sloped slabs. No marks, arrows or lines."""
    m = Mesh()
    n = flags(m, L.EAST_X0, L.EAST_X1, L.EAST_WALK_Z0, L.EAST_RAMP_Z0, L.EAST_Y)
    n += flags(m, L.EAST_RAMP_X, L.EAST_X1, L.EAST_Z0, L.EAST_WALK_Z0, L.EAST_Y)
    n += flags(m, L.EAST_X0, L.EAST_X1, L.EAST_RAMP_Z1, L.EAST_LAND_Z1, L.STAND_Y)
    n += flags(m, -L.STAND_X, L.STAND_X, L.STAND_Z0, L.FORE_Z1, L.STAND_Y)
    n += flags(m, -L.AISLE_X, L.AISLE_X, L.FORE_Z1, L.STAND_Z1, L.STAND_Y)
    n += flags(m, -L.TERRACE_X, L.TERRACE_X, L.STAND_Z1, L.EXIT_Z, L.STAND_Y)
    # the bridge ramp E (x 18 -> 22, 10.5 -> 11) and the ramp up to the stand (z 100 -> 106.5, 11 -> 12)
    m.quad_slab('flag', [(L.EAST_X0, L.BRIDGE_Y, L.EAST_Z0), (L.EAST_RAMP_X, L.EAST_Y, L.EAST_Z0),
                         (L.EAST_RAMP_X, L.EAST_Y, L.EAST_WALK_Z0), (L.EAST_X0, L.BRIDGE_Y, L.EAST_WALK_Z0)], 0.3)
    m.quad_slab('flag', [(L.EAST_X0, L.EAST_Y, L.EAST_RAMP_Z0), (L.EAST_X1, L.EAST_Y, L.EAST_RAMP_Z0),
                         (L.EAST_X1, L.STAND_Y, L.EAST_RAMP_Z1), (L.EAST_X0, L.STAND_Y, L.EAST_RAMP_Z1)], 0.3)
    m.write('Z3_R02_flagstones', col, bevel=0)
    return n


# ---------------------------------------------------------------- R03 the balustrade runs, R04 / R05 the seats

def bay_stand_in(m, c, u, wn, length, height, depth):
    """A rule-made bay where A06 has no model yet: plinth, cap and turned balusters (boxes)."""
    up = G(0, 1, 0)
    m.box('stone', c + up * 0.08, u * length / 2, up * 0.08, wn * depth / 2)
    m.box('stone', c + up * (height - 0.07), u * (length / 2 + 0.02), up * 0.07, wn * (depth / 2 + 0.02))
    nb = max(2, int(length / 0.28))
    for k in range(nb):
        p = c + u * (-length / 2 + (k + 0.5) * length / nb)
        m.box('stone', p + up * height / 2, u * 0.06, up * (height / 2 - 0.15), wn * 0.06)


def post_stand_in(m, foot, height):
    up = G(0, 1, 0)
    m.box('stone', foot + up * (height - 0.35) / 2, G(0.2, 0, 0), up * (height - 0.35) / 2, G(0, 0, 0.2))
    m.ball('stone', foot + up * (height - 0.17), 0.34)


def rule_balustrades(col, report):
    """R03 Every rail run of the C# (z3_layout.rail_runs): A06 bays at about 2 m, an A07 post at each joint, corner and
    end (a corner's two posts become one). Bays are fitted to their length, the rail's 1.2 m and 0.24 m deep, kept
    behind the walk face; on the ramps they tilt with the slope, the posts stay upright. R04: the officers' seats get
    the same bays on the block's upper 1.2 m (inside its faces) over a plain stone face."""
    bay = load_model('Z3_A06_balustrade_bay')
    post = load_model('Z3_A07_balustrade_post')
    depth, post_w, post_h = 0.24, 0.45, 1.55
    stand_ins = Mesh()
    posts, n_bays = [], 0
    for name, a, b, walk in L.rail_runs():
        pa, pb = G(*a), G(*b)
        w = G(walk[0], 0, walk[1])
        flat = G(pb.x - pa.x, 0, pb.z - pa.z)
        run = flat.length
        u = flat.normalized()
        n = max(1, round(run / L.BAY_PITCH))
        slope = math.atan2(pb.y - pa.y, run)
        for k in range(n + 1):
            p = pa + (pb - pa) * (k / n) - w * (post_w / 2 - 0.02)
            if all((p - q).length > 0.4 for q in posts):
                posts.append(p)
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n
            c = pa + (pb - pa) * ((t0 + t1) / 2) - w * (depth / 2 - 0.02)
            length = run / n - post_w + 0.04
            tag = 'Z3_R03_bay.%03d' % (n_bays + 1)
            if bay is not None:
                ob = place_model(col, bay, tag, c, (w.x, w.z), (length / math.cos(slope), L.PARAPET, depth), axes=True)
                # the bay's own x runs along u: tilt it about the walk axis by the slope (the ramps)
                if abs(slope) > 1e-4:
                    yaw = math.atan2(w.x, -w.z)
                    along = Vector((math.cos(yaw), math.sin(yaw), 0.0))      # the model's +x in Blender after the yaw
                    sign = 1.0 if along.dot(to_blender(u)) > 0 else -1.0
                    ob.rotation_mode = 'XYZ'
                    ob.rotation_euler = (Matrix.Rotation(yaw, 4, 'Z') @ Matrix.Rotation(sign * slope, 4, 'Y').inverted()).to_euler()
                ob['rule'], ob['run'] = 'R03', name
            else:
                upn = G(0, 1, 0)
                along = (pb - pa).normalized()
                bay_stand_in(stand_ins, c, along if abs(slope) > 1e-4 else u, w, length, L.PARAPET, depth)
            n_bays += 1
    stand_ins.write('Z3_R03_bays_rule_made', col, bevel=0)
    pm = Mesh()
    for i, p in enumerate(posts):
        if post is not None:
            ob = place_model(col, post, 'Z3_R03_post.%03d' % (i + 1), p, (0.0, -1.0), (post_w, post_h, post_w), axes=True)
            ob['rule'] = 'R03'
        else:
            post_stand_in(pm, p, post_h)
    pm.write('Z3_R03_posts_rule_made', col, bevel=0)
    report['R03 balustrade bays'] = n_bays
    report['R03 balustrade posts'] = len(posts)
    report['R03 bay model'] = rel(os.path.join(MODELS, 'Z3_A06_balustrade_bay', 'Z3_A06_balustrade_bay.fbx')) if bay else None
    report['R03 post model'] = rel(os.path.join(MODELS, 'Z3_A07_balustrade_post', 'Z3_A07_balustrade_post.fbx')) if post else None


def rule_seats(col):
    """R04 / R05 The officers' seats: the 2.4 m judgment block (x 7..18 either side, z 109..128) - a plain stone face
    for its lower 1.2 m, a recessed core behind the bays above, a timber deck on top with the blue cloth (the builder's
    'seats cloth' picture) under the officers' row."""
    m = Mesh()
    top = L.STAND_Y + L.BALUSTRADE
    for s in (-1.0, 1.0):
        x0, x1 = (-L.STAND_X, -L.AISLE_X) if s < 0 else (L.AISLE_X, L.STAND_X)
        if SKIN:      # the seats' lower 1.2 m face in the same ashlar as the walls
            sk = {}
            skin_box(sk, 'skin_wall', x0, x1, L.STAND_Y, L.STAND_Y + L.PARAPET, L.FORE_Z1, L.STAND_Z1, L.STAND_Y)
            write_skins(sk, 'Z3_R04_seats_face_%s' % ('W' if s < 0 else 'E'), col)
        else:
            m.aabb('stone', x0, x1, L.STAND_Y, L.STAND_Y + L.PARAPET, L.FORE_Z1, L.STAND_Z1)
        m.aabb('wall2', x0 + 0.3, x1 - 0.3, L.STAND_Y + L.PARAPET, top - 0.06, L.FORE_Z1 + 0.3, L.STAND_Z1 - 0.3)
        m.aabb('wood2', x0 + 0.02, x1 - 0.02, top - 0.06, top, L.FORE_Z1 + 0.02, L.STAND_Z1 - 0.02)
        boards = int((L.STAND_Z1 - L.FORE_Z1) / 0.25)
        for k in range(boards):
            z = L.FORE_Z1 + (k + 0.5) * (L.STAND_Z1 - L.FORE_Z1) / boards
            m.aabb('wood', x0 + 0.05, x1 - 0.05, top - 0.01, top + 0.005, z - 0.11, z + 0.11)
        xc = s * (L.AISLE_X + L.SEATED_DX)
        m.aabb('cloth', xc - 1.0, xc + 1.0, top + 0.005, top + 0.02, L.FORE_Z1 + 0.6, L.STAND_Z1 - 0.6)
    m.write('Z3_R04_officers_seats', col, bevel=0.01)


# ---------------------------------------------------------------- R07 the sabres, R08 the king's pole

def rule_sabres(col):
    """R07 The 48 sabres as the builder draws them (SabreRows): a 0.95 x 0.05 x 0.05 blade from a pivot at hand height
    (1.3) at each arch corner, the front pair raised 80 degrees, the back pair crossed level; a gold guard and grip at
    the pivot. The motion and the gold of the arch of honour are Unity code (U2). The inspection cords are off."""
    m = Mesh()
    n = 0
    for z in L.ARCH_ROWS_Z:
        z0, z1 = z - L.ROW_D / 2, z + L.ROW_D / 2
        for ax in L.ARCH_X:
            x0, x1 = ax - L.ARCH_W / 2, ax + L.ARCH_W / 2
            for s in range(4):
                west = s % 2 == 0
                px, pz = (x0 + 0.05, z0) if s < 2 and west else (x1 - 0.05, z0) if s < 2 else (x0 + 0.05, z1) if west else (x1 - 0.05, z1)
                a = math.radians(L.RAISED_DEG if s < 2 else 0.0)
                sx = 1.0 if west else -1.0
                d = G(sx * math.cos(a), math.sin(a), 0.0)
                pivot = G(px, L.STAND_Y + L.HAND_Y, pz)
                side = G(0, 0, 1)
                upn = d.cross(side).normalized()
                c = pivot + d * (0.48)
                m.box('steel', c, d * L.BLADE_L / 2, upn * L.BLADE_T / 2, side * L.BLADE_T / 2)
                m.box('gold', pivot + d * 0.02, d * 0.02, upn * 0.07, side * 0.07)
                m.box('gold', pivot - d * 0.07, d * 0.07, upn * 0.02, side * 0.02)
                n += 1
    m.write('Z3_R07_sabres', col, bevel=0)
    return n


def rule_kings_pole(col):
    """R08 The king's flagpole shaft: a 1.2 m timber cylinder from the deck to 36 m (not held) with three iron bands; A09
    sits round its foot, A10 on its top. The standard (6 x 3.6, its crest) is Unity cloth (U1) - drawn flat here."""
    m = Mesh()
    px, pz = L.KINGS_POLE
    foot = G(px, L.STAND_Y, pz)
    a09 = load_model('Z3_A09_kings_pole_foot')
    stub = a09[1].z - 0.02 if a09 else 0.0          # A09 carries the pole's stub: the shaft goes on from its top
    m.cylinder('pole', foot + G(0, stub, 0), L.KINGS_POLE_D, L.KINGS_POLE_H - stub)
    for y in (8.0, 14.0, 20.0):
        m.cylinder('iron', foot + G(0, y, 0), L.KINGS_POLE_D + 0.06, 0.18)
    m.write('Z3_R08_kings_pole_shaft', col, bevel=0)
    u = Mesh()
    yc = L.STAND_Y + L.KINGS_POLE_H - 2.4
    u.aabb('standard', px + 0.2, px + 6.2, yc - 1.8, yc + 1.8, pz - 0.03, pz + 0.03)
    u.aabb('gold', px + 2.4, px + 4.0, yc - 0.8, yc + 0.8, pz - 0.07, pz - 0.03)
    u.write('Z3_U1_kings_standard_flat', col, bevel=0)


# ---------------------------------------------------------------- the assets

def assets(col):
    """Per asset place (z3_layout.asset_places): the chosen model where it exists, fitted and turned to the place's
    front; otherwise a violet box as big as the fit box with a dark nose on its front. Named by the asset's number
    (Z3_A01_royal_guard.01, ...), with custom properties: asset, picture, foot, front, fit box."""
    out = []
    for name, places in L.asset_places().items():
        model = load_model(name)
        for i, (x, y, z, front, box) in enumerate(places):
            tag = '%s.%02d' % (name, i + 1)
            foot = G(x, y, z)
            made = [place_model(col, model, tag, foot, front, box)] if model else stand_in(col, tag, foot, front, box)
            for ob in made:
                ob['asset'] = name
                ob['picture'] = PICTURES + name + '.png'
                ob['foot_game_xyz'] = [x, y, z]
                ob['front_game_xz'] = list(front)
                ob['fit_box_w_h_d'] = list(box)
            out.append({'name': tag, 'asset': name, 'foot': [x, y, z], 'front': list(front), 'fit_box_w_h_d': list(box),
                        'model': rel(os.path.join(MODELS, name, name + '.fbx')) if model else None})
    return out


# ---------------------------------------------------------------- previews (CPU)

VIEWS = {   # camera (game frame), target, lens (16:9; the grey box shots fdy_11 / fdy_12 at their Unity fov)
    'gallery': ((21.0, 13.2, 49.0), (23.5, 11.6, 80.0), 24.0),
    'arches': ((0.0, 15.6, 104.5), (0.0, 12.6, 117.0), 17.5),          # = fdy_11 (fov 60)
    'stand': ((16.0, 27.0, 100.0), (0.0, 12.0, 122.0), 19.4),          # = fdy_12 (fov 55)
    'terrace': ((4.0, 15.0, 128.8), (-3.0, 16.0, 136.0), 20.0),
    'ramp': ((14.0, 15.5, 95.0), (22.0, 11.8, 105.0), 26.0),     # the sloped rails up to the stand
    'top': ((4.0, 150.0, 91.0), (4.0, 0.0, 91.01), 30.0),
    'finial': ((-6.0, 37.2, 125.5), (-10.0, 36.4, 132.0), 45.0),   # the pole top: R08 shaft, A10, the standard
    'polefoot': ((-5.0, 15.2, 125.0), (-10.0, 13.3, 132.0), 32.0),   # the king's pole foot (A09) on the terrace
    'rail': ((23.2, 12.6, 61.0), (25.7, 11.7, 66.5), 30.0),       # a close look at the gallery's east balustrade
}


def setup_render(res, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new('Z3_sky')
    world.use_nodes = True
    bg = world.node_tree.nodes.get('Background')
    bg.inputs['Color'].default_value = (0.55, 0.72, 0.95, 1.0)
    bg.inputs['Strength'].default_value = 0.9
    sc.world = world
    sun = bpy.data.lights.new('Z3_sun', 'SUN')
    sun.energy, sun.angle = 3.2, math.radians(3.0)
    ob = bpy.data.objects.new('Z3_sun', sun)
    sc.collection.objects.link(ob)
    ob.rotation_euler = (math.radians(50.0), 0.0, math.radians(-30.0))


def render_view(key, path):
    (cx, cy, cz), (tx, ty, tz), lens = VIEWS[key]
    cam = bpy.data.cameras.new('Z3_cam_' + key)
    cam.lens = lens
    cam.clip_end = 600.0
    ob = bpy.data.objects.new('Z3_cam_' + key, cam)
    bpy.context.scene.collection.objects.link(ob)
    loc, tgt = to_blender(G(cx, cy, cz)), to_blender(G(tx, ty, tz))
    ob.location = loc
    ob.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = ob
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------- main

def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'out': os.path.join(HERE, 'preview'), 'res': '1280x720', 'samples': '16', 'views': 'gallery,arches,stand,terrace,ramp,top,finial',
         'save': '0', 'no-render': '0'}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def main():
    o = args()
    ALT[:] = [os.path.abspath(d) for d in o.get('alt', '').split(',') if d]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    root = collection('Z3_band_stand_terrace')
    rules = collection('Z3_rules', root)
    placed = collection('Z3_assets', root)
    counts = {}
    rule_walls(rules)
    counts['R02 flagstones'] = rule_floors(rules)
    rule_balustrades(placed, counts)
    rule_seats(rules)
    counts['R07 sabres'] = rule_sabres(rules)
    rule_kings_pole(rules)
    places = assets(placed)
    os.makedirs(o['out'], exist_ok=True)
    report = {'counts': counts, 'models': {k: (v is not None) for k, v in _models.items()}, 'assets': places}
    with open(os.path.join(o['out'], 'z3_placements.json'), 'w', encoding='utf-8') as f:
        json.dump(report, f, indent=1)
    counts['R01 skin'] = ('sheet wall from ' + rel(SKIN_DIR)) if SKIN else 'flat colour (no zone 1 wall texture found)'
    print('Z3 rules:', json.dumps(counts), 'models', json.dumps(report['models']), 'asset places', len(places))
    if o['save'] == '1':
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(o['out'], 'z3_rules.blend'))
    if o['no-render'] != '1':
        w, h = (int(v) for v in o['res'].split('x'))
        setup_render((w, h), int(o['samples']))
        for key in o['views'].split(','):
            render_view(key, os.path.join(o['out'], 'z3_%s.png' % key))
            print('rendered', key)


if __name__ == '__main__':
    main()
