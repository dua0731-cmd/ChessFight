"""Knight stables, zone 1: the rules (R01 - R12 of Docs/PawnRush/ConceptArt/KnightStablesAssets/Z1_gate_stalls_loft/NOTES.md).

Run (Blender 5.2, in the background, the CPU only - never the graphics card):
  blender -b --factory-startup --python z1_rules.py -- [--out <dir>] [--render 1] [--res 1280x720] [--samples 24]
                                                        [--views overview,gate,aisle,barn,stair,loft,court,pit,court_w,court_e] [--save 1] [--models 1]
  --models 0 keeps every placeholder a box even where a chosen 3D model is in Models/Z1.

What it does: reads the numbers from the grey box's C# (z1_dims.py), then
- the rules build what is only measure, placing and repeating: wall bodies, floors, roofs, the timber frame's beams and
  posts, partitions, the ramp, hatch lids, rails, brooms (R01, R03 - R05, R07, R09, R10, R12);
- every place an AI asset goes gets a placeholder box named for the asset (Z1_A01_hay_bale, ...), all the boxes of one
  asset sharing one mesh, so the 3D model is swapped in once per asset (R02, R06, R08, R11 and the single assets);
- the flat surfaces get UVs in metres on their own plane, so one tiling texture runs on across pieces (the seams are in
  the structure, not in the texture); the preview materials draw those textures with simple brick patterns.
Out: <out>/z1_rules.blend, <out>/z1_placeholders.json (every placeholder: asset, position, turn, scale in C# metres),
<out>/preview_<view>.png (Cycles on the CPU).

Placeholders: the origin is the bottom centre, local X the width, local Y the depth (the front looks toward -Y), Z up.
`face` in the manifest is the direction the front looks, in the C# frame (x, z).
"""
import bpy
import bmesh
import json
import math
import os
import random
import sys
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import z1_dims as D  # noqa: E402

C, T = D.C, D.T

# ---------------------------------------------------------------- arguments


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'out': os.path.join(HERE, 'preview'), 'render': '1', 'res': '1280x720', 'samples': '24',
         'views': 'overview,gate,aisle,barn,stair,loft,court,pit,court_w,court_e', 'save': '1'}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


# ---------------------------------------------------------------- materials (preview only: the real ones come later)

def hexc(h, a=1.0):
    h = h.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return [((x + .055) / 1.055) ** 2.4 if x > .04045 else x / 12.92 for x in c] + [a]


MATS = {}


def mat_flat(key, colour, rough=.8, metal=0.0):
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    p = m.node_tree.nodes['Principled BSDF']
    p.inputs['Base Color'].default_value = hexc(colour)
    p.inputs['Roughness'].default_value = rough
    p.inputs['Metallic'].default_value = metal
    m.diffuse_color = hexc(colour)
    MATS[key] = m
    return m


def mat_brick(key, c1, c2, mortar, width, row, mortar_size=.02, rough=.85):
    """A tiling surface drawn on the faces' metre UVs: `width` along U (horizontal), `row` along V."""
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nt = m.node_tree
    p = nt.nodes['Principled BSDF']
    p.inputs['Roughness'].default_value = rough
    uv = nt.nodes.new('ShaderNodeTexCoord')
    b = nt.nodes.new('ShaderNodeTexBrick')
    b.inputs['Scale'].default_value = 1.0
    b.inputs['Brick Width'].default_value = width
    b.inputs['Row Height'].default_value = row
    b.inputs['Mortar Size'].default_value = mortar_size
    b.inputs['Color1'].default_value = hexc(c1)
    b.inputs['Color2'].default_value = hexc(c2)
    b.inputs['Mortar'].default_value = hexc(mortar)
    nt.links.new(uv.outputs['UV'], b.inputs['Vector'])
    nt.links.new(b.outputs['Color'], p.inputs['Base Color'])
    m.diffuse_color = hexc(c1)
    MATS[key] = m
    return m


def materials():
    mat_brick('S_ashlar', '#EDE3CE', '#DDD0B6', '#C8B99C', 1.2, .6)          # R01: cream stone, a step of brightness
    mat_brick('S_slate', '#56627F', '#47516B', '#2E3447', .55, .32, .03)     # R04: slate rows
    mat_brick('S_planks', '#C99A62', '#B98A55', '#7A5432', 2.4, .24, .015)   # R03 / R09 / R10: boards
    mat_brick('S_planks_v', '#B98552', '#A8784A', '#6E4B2C', .24, 2.7, .015)  # R07: upright boards
    mat_brick('S_flag', '#D9D0BF', '#CBC1AE', '#A99D86', .9, .9, .03)        # R03: the forecourt's flagstones
    mat_brick('S_sand', '#DCC79C', '#D3BD90', '#D3BD90', .5, .5, 0.0, .95)   # R03: the aisle's sand
    mat_brick('S_hay', '#E3BB52', '#D7AE45', '#B38A30', 1.5, .55, .02, .95)  # R08: hay stack faces
    mat_flat('S_wood', '#B27C46')                                             # R05: honey timber
    mat_flat('S_iron', '#3A3A40', .5, .6)
    mat_flat('S_straw', '#E2B84E', .95)
    mat_flat('S_ground', '#9FA889', .95)


# ---------------------------------------------------------------- collections and meshes

COLLS = {}


def coll(name):
    if name not in COLLS:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
        COLLS[name] = c
    return COLLS[name]


def v(x, y, z):
    """C# section point -> Blender vector."""
    return Vector(D.bl(x, y, z))


def metre_uvs(bm, along=None):
    """UVs in metres on each face's own plane: U horizontal (or along `along` on flat faces), V up the face."""
    uv = bm.loops.layers.uv.verify()
    up = Vector((0, 0, 1))
    for f in bm.faces:
        n = f.normal
        if abs(n.z) > .98:
            u = Vector(along) if along else Vector((1, 0, 0))
            w = n.cross(u)
        else:
            u = up.cross(n).normalized()
            w = n.cross(u).normalized()
        for lp in f.loops:
            p = lp.vert.co
            lp[uv].uv = (p.dot(u), p.dot(w))


def solid(name, pts, mat, cname, along=None, bevel=0.0):
    """A closed solid from 8 Blender corners, corner i = bx + 2 by + 4 bz (degenerate corners are merged)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in pts]
    for f in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
        try:
            bm.faces.new([vs[i] for i in f])
        except ValueError:
            pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    for f in list(bm.faces):
        if f.calc_area() < 1e-8:
            bm.faces.remove(f)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    metre_uvs(bm, along)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(MATS[mat])
    ob = bpy.data.objects.new(name, me)
    coll(cname).objects.link(ob)
    if bevel > 0:
        md = ob.modifiers.new('bevel', 'BEVEL')
        md.width = bevel
        md.segments = 2
        md.harden_normals = True
    return ob


def box(name, x0, x1, y0, y1, z0, z1, mat, cname, along=None, bevel=0.0):
    """An axis box in C# coordinates."""
    pts = [v(x1 if i & 1 else x0, y1 if i & 4 else y0, z1 if i & 2 else z0) for i in range(8)]
    return solid(name, pts, mat, cname, along, bevel)


def slab(name, a, b, w, h, mat, cname, bevel=0.0):
    """A long piece from C# point a to b, `w` wide (level, across) and `h` high (square to it)."""
    A, B = v(*a), v(*b)
    d = (B - A).normalized()
    up = Vector((0, 0, 1))
    side = up.cross(d)
    side = side.normalized() if side.length > 1e-6 else Vector((1, 0, 0))
    upv = d.cross(side).normalized()
    pts = []
    for i in range(8):
        base = B if i & 1 else A
        pts.append(base + side * (w * (.5 if i & 2 else -.5)) + upv * (h * (.5 if i & 4 else -.5)))
    return solid(name, pts, mat, cname, bevel=bevel)


def quad_slab(name, top4, t, mat, cname):
    """A slab under the C# quad top4 (corners in order x0z0, x1z0, x0z1, x1z1), `t` thick straight down."""
    tops = [v(*p) for p in top4]
    pts = [tops[i & 3] - Vector((0, 0, 0 if i & 4 else t)) for i in range(8)]
    return solid(name, pts, mat, cname)


# ---------------------------------------------------------------- placeholders (the AI assets' places)

ASSETS = {
    # key: (name, width, height, depth, colour)
    'A01': ('Z1_A01_hay_bale', D.BALE_L, T.BaleH, T.BaleD, '#E3BB52'),
    'A02': ('Z1_A02_hay_rack', 1.4, 1.0, .35, '#C58E52'),
    'A03': ('Z1_A03_stall_half_door', D.PANEL_W, C.HalfDoor, .2, '#B8392E'),
    'A04': ('Z1_A04_calm_horse', 1.0, 2.6, 2.6, '#9A5A30'),
    'A05': ('Z1_A05_stretching_neck', T.NeckWide, 1.75, T.NeckReach, '#9A5A30'),
    'A06': ('Z1_A06_water_trough', 3.0, .9, 1.0, '#B27C46'),
    'A07': ('Z1_A07_mounting_block', 1.2, .8, 1.2, '#E2D8C2'),
    'A08': ('Z1_A08_barrel', .8, 1.0, .8, '#B27C46'),
    'A09': ('Z1_A09_crate', .9, .9, .9, '#B27C46'),
    'A10': ('Z1_A10_hay_heap', C.PitX1 - C.PitX0, C.StallHay, 2 * C.PitHalf, '#E3BB52'),
    'A11': ('Z1_A11_stall_ladder', C.LadderHole, C.LoftY - C.StallHay, .25, '#C58E52'),
    'A12': ('Z1_A12_loft_hay_door', 6.4, 4.0, .6, '#B8392E'),
    'A13': ('Z1_A13_knee_brace', 1.6, 1.2, .3, '#B27C46'),
    'A14': ('Z1_A14_merlon', 1.0, .7, C.Wall, '#E2D8C2'),
    'A15': ('Z1_A15_aisle_gateway', D.GATE_W, D.GATE_H, D.GATE_D, '#D9CDB4'),
}
MESHES = {}
PLACED = []
RNG = random.Random(11)

# The chosen 3D models (ArtSource/PawnRush/KnightStables/Models/Z1/<name>/<name>.glb, else .fbx). When one is there it
# takes the place of its placeholder box: turned by TURN (degrees about up, so its front looks toward -Y), then fitted to the
# placeholder - 'box' scales each axis to width x height x depth (pieces that must meet the judgment or tile: bales,
# panels, merlons), 'height' scales evenly to the height (things whose proportions matter: horses, props).
MODELS = os.path.normpath(os.path.join(HERE, '..', '..', 'Models', 'Z1'))
FIT = {'A01': 'box', 'A05': 'box', 'A03': 'box', 'A10': 'box', 'A15': 'box', 'A11': 'box', 'A13': 'box', 'A14': 'box'}
TURN = {'A05': 90.0}
USE_MODELS = True
MODEL_LOG = {}


def model_file(name):
    for ext in ('.glb', '.fbx'):
        p = os.path.join(MODELS, name, name + ext)
        if os.path.isfile(p):
            return p
    return None


def load_model(key):
    """Import the chosen model of `key` as one mesh, its base centre at the origin, fitted to the placeholder."""
    name, w, h, d, colour = ASSETS[key]
    path = model_file(name)
    if not path:
        return None
    before = set(bpy.data.objects)
    if path.endswith('.glb'):
        bpy.ops.import_scene.gltf(filepath=path)
    else:
        bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    bm, mats = bmesh.new(), []
    for o in new:
        if o.type != 'MESH':
            continue
        me = o.data.copy()
        me.transform(o.matrix_world)
        off = len(mats)
        mats += list(me.materials)
        for p in me.polygons:
            p.material_index += off
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    if not bm.verts:
        bm.free()
        return None
    turn = math.radians(TURN.get(key, 0.0))
    if turn:
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(turn, 3, 'Z'))
    lo = Vector((min(v_.co.x for v_ in bm.verts), min(v_.co.y for v_ in bm.verts), min(v_.co.z for v_ in bm.verts)))
    hi = Vector((max(v_.co.x for v_ in bm.verts), max(v_.co.y for v_ in bm.verts), max(v_.co.z for v_ in bm.verts)))
    size = hi - lo
    mid = Vector(((lo.x + hi.x) * .5, (lo.y + hi.y) * .5, lo.z))
    if FIT.get(key, 'height') == 'box':
        s = Vector((w / size.x, d / size.y, h / size.z))
    else:
        k = h / size.z
        s = Vector((k, k, k))
    for vt in bm.verts:
        p = vt.co - mid
        vt.co = Vector((p.x * s.x, p.y * s.y, p.z * s.z))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    MODEL_LOG[name] = {'file': os.path.relpath(path, HERE), 'model_size': [round(t, 3) for t in size],
                       'fit': FIT.get(key, 'height'), 'scale': [round(t, 3) for t in s],
                       'fitted_size': [round(size.x * s.x, 3), round(size.z * s.z, 3), round(size.y * s.y, 3)]}
    return me


def asset_mesh(key):
    if key in MESHES:
        return MESHES[key]
    if USE_MODELS:
        me = load_model(key)
        if me is not None:
            MESHES[key] = me
            return me
    name, w, h, d, colour = ASSETS[key]
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for vt in bm.verts:
        vt.co = Vector((vt.co.x * w, vt.co.y * d, (vt.co.z + .5) * h))
    bm.to_mesh(me)
    bm.free()
    m = bpy.data.materials.get('P_' + key) or mat_flat('P_' + key, colour, .9)
    me.materials.append(m)
    MESHES[key] = me
    return me


def place(key, x, y, z, face=(0.0, -1.0), scale=(1.0, 1.0, 1.0), cname='PH_placeholders', note=''):
    """Put asset `key`'s placeholder with its bottom centre at C# (x, y, z), its front looking `face` (C# x, z)."""
    me = asset_mesh(key)
    ob = bpy.data.objects.new(ASSETS[key][0], me)
    ob.location = v(x, y, z)
    turn = math.atan2(face[0], -face[1])
    ob.rotation_euler = (0.0, 0.0, turn)
    ob.scale = scale
    ob['asset'] = 'Z1_' + key
    if note:
        ob['note'] = note
    coll(cname).objects.link(ob)
    PLACED.append({'asset': ASSETS[key][0], 'pos': [round(x, 3), round(y, 3), round(z, 3)],
                   'face': [round(face[0], 3), round(face[1], 3)], 'turn_deg': round(math.degrees(turn), 2),
                   'scale': [round(s, 4) for s in scale], 'rule': cname, 'note': note})
    return ob


# ---------------------------------------------------------------- R01 the stone walls (bodies by rule, cream ashlar UVs)

def r01_walls():
    c, W = 'R01_walls', C.Wall
    e = C.BarEave
    # The forecourt.
    box('wall forecourt W', -C.CourtX - W, -C.CourtX, 0, 4, C.CourtZ0, C.BarZ0, 'S_ashlar', c)
    box('wall forecourt E', C.CourtX, C.CourtX + W, 0, 4, C.CourtZ0, C.BarZ0, 'S_ashlar', c)
    # The south bar.
    box('wall bar S W', C.BarX0, -C.DoorX, 0, e, C.BarZ0, C.BarZ0 + W, 'S_ashlar', c)
    box('wall bar S E', C.DoorX, C.BarX1, 0, e, C.BarZ0, C.BarZ0 + W, 'S_ashlar', c)
    box('wall bar door lintel', -C.DoorX, C.DoorX, 4.5, e, C.BarZ0, C.BarZ0 + W, 'S_ashlar', c)
    box('wall bar W', C.BarX0, C.BarX0 + W, 0, e, C.BarZ0, C.BarZ1, 'S_ashlar', c)
    box('wall bar E', C.BarX1 - W, C.BarX1, 0, e, C.BarZ0, C.BarZ1, 'S_ashlar', c)
    box('wall bar N', C.WestX1, C.BarX1, 0, e, C.BarZ1 - W, C.BarZ1, 'S_ashlar', c)
    box('wall feed room', C.AisleEndX, C.BarX1 - W, 0, e, C.BarZ0 + W, C.BarZ1 - W, 'S_ashlar', c)
    box('wall door passage W', -C.DoorX - .2, -C.DoorX, 0, 3, C.BarZ0 + W, C.AisleZ0, 'S_ashlar', c)
    box('wall door passage E', C.DoorX, C.DoorX + .2, 0, 3, C.BarZ0 + W, C.AisleZ0, 'S_ashlar', c)
    box('wall hay stair E', C.InX1, C.WestX1, 0, C.WingTop, C.AisleZ1, C.WingZ0, 'S_ashlar', c)
    # The west wing (the hay door's hole in its east wall).
    box('wall wing W', C.WestX0, C.WestX0 + W, 0, C.WingTop, C.WingZ0, C.WingZ1, 'S_ashlar', c)
    box('wall wing E S', C.InX1, C.WestX1, 0, C.WingTop, C.WingZ0, C.DoorZ0, 'S_ashlar', c)
    box('wall wing E N', C.InX1, C.WestX1, 0, C.WingTop, C.DoorZ1, C.WingZ1, 'S_ashlar', c)
    box('wall wing E under the hay door', C.InX1, C.WestX1, 0, C.LoftY - C.LoftFloor, C.DoorZ0, C.DoorZ1, 'S_ashlar', c)
    box('wall wing E over the hay door', C.InX1, C.WestX1, C.LoftY + 3.2, C.WingTop, C.DoorZ0, C.DoorZ1, 'S_ashlar', c)
    box('wall wing N', C.WestX0, C.WestX1, 0, C.WingTop, C.WingZ1 - W, C.WingZ1, 'S_ashlar', c)
    box('wall wing W (the stair)', C.WestX0, C.WestX0 + W, e, C.WingTop, C.AisleZ1, C.WingZ0, 'S_ashlar', c)


# ---------------------------------------------------------------- R02 the merlons (A14 every 2 m on the south bar's walls)

def r02_merlons():
    c, W, top, step = 'R02_merlons', C.Wall, C.BarEave, D.MERLON_STEP
    x = C.BarX0 + .5
    while x <= C.BarX1 - .5 + .01:
        place('A14', x, top, C.BarZ0 + W * .5, (0, -1), cname=c)
        x += step
    z = C.BarZ0 + .5
    while z <= C.AisleZ1 - .5 + .01:
        place('A14', C.BarX0 + W * .5, top, z, (-1, 0), cname=c)
        z += step
    z = C.BarZ0 + .5
    while z <= C.BarZ1 - .5 + .01:
        place('A14', C.BarX1 - W * .5, top, z, (1, 0), cname=c)
        z += step


# ---------------------------------------------------------------- R03 the floors (the walked surfaces, tiling UVs)

def loft_walkway_pieces():
    """The loft's floor pieces as KnightStablesBuilder.WestWing lays them: (x0, x1, z0, z1)."""
    out = [(C.InX0, C.InX1, C.LoftZ0, C.StackZ0)]
    z = C.StackZ0
    for h in T.HatchZ:
        h0, h1 = h - T.HatchL * .5, h + T.HatchL * .5
        hole1 = h1 + C.LadderHole
        out.append((C.WalkX0, C.WalkX1, z, h0))
        out.append((C.LadderX, C.WalkX1, h1, hole1))
        z = hole1
    out.append((C.WalkX0, C.WalkX1, z, C.DoorZ1))
    out.append((C.WalkX1, C.InX1, C.DoorZ0, C.DoorZ1))
    return out


def r03_floors():
    c, W = 'R03_floors', C.Wall
    box('floor forecourt', -C.CourtX, C.CourtX, -1, 0, C.CourtZ0, C.BarZ0 + W, 'S_flag', c)
    box('floor stall aisle', C.BarX0 + W, C.BarX1 - W, -1, 0, C.BarZ0 + W, C.BarZ1 - W, 'S_sand', c)
    for i, (x0, x1, z0, z1) in enumerate(loft_walkway_pieces()):
        box('floor loft %02d' % i, x0, x1, C.LoftY - C.LoftFloor, C.LoftY, z0, z1, 'S_planks', c, along=(0, 1, 0))


# ---------------------------------------------------------------- R04 the roofs (slate)

def stall_roof_numbers(side):
    back = C.BarZ0 + C.Wall if side < 0 else C.BarZ1 - C.Wall
    door = C.AisleZ0 if side < 0 else C.AisleZ1
    eave = door - side * C.StallRoofOver
    rise = (C.StallRoofBack - C.StallRoofEave) / abs(eave - back)
    return back, door, eave, (lambda z: C.StallRoofEave + rise * abs(eave - z))


def wing_numbers():
    mid, half = (C.WestX0 + C.WestX1) * .5, (C.WestX1 - C.WestX0) * .5
    k = (C.WingRidge - C.WingEave) / half
    return mid, half, (lambda x: C.WingRidge - k * abs(x - mid))


def r04_roofs():
    c = 'R04_roofs'
    for side, x0 in ((-1, C.InX0), (1, C.InX1)):
        back, door, eave, at = stall_roof_numbers(side)
        x1 = C.AisleEndX
        quad_slab('roof stall ' + ('S' if side < 0 else 'N'),
                  [(x0, C.StallRoofBack, back), (x1, C.StallRoofBack, back), (x0, C.StallRoofEave, eave), (x1, C.StallRoofEave, eave)],
                  C.StallRoofT, 'S_slate', c)
    mid, half, at = wing_numbers()
    z0, z1 = C.WingZ0 - C.WingOver, C.WingZ1 + C.WingOver
    for s in (-1, 1):
        edge = mid + s * (half + C.WingOver)
        quad_slab('roof wing ' + ('W' if s < 0 else 'E'),
                  [(edge, at(edge), z0), (mid, C.WingRidge, z0), (edge, at(edge), z1), (mid, C.WingRidge, z1)],
                  C.WingRoofT, 'S_slate', c)


# ---------------------------------------------------------------- R05 the timber frame (beams by rule, A13 at the joints)

def r05_timber():
    c, bv = 'R05_timber', .03
    # The stall rows' lean-to frames (KnightStablesBuilder.StallRoof).
    rows = ((-1, C.InX0, [-C.DoorX, C.DoorX, -8.5, -13.5, -18.5, -23.5, -28.5, -33.5]),
            (1, C.InX1, [-3.5, -8.5, -13.5, -18.5, -23.5, -28.5]))
    for side, x0, inner in rows:
        back, door, eave, at = stall_roof_numbers(side)
        x1, row = C.AisleEndX, 'S' if side < 0 else 'N'
        beam_z = door + side * .05
        beam_top = at(beam_z) - C.StallRoofT * 1.15
        box('stall eave beam ' + row, x0, x1, beam_top - .3, beam_top, beam_z - .15, beam_z + .15, 'S_wood', c, bevel=bv)
        for x in inner + [x0 + .15, x1 - .15]:
            box('stall post ' + row, x - .125, x + .125, 0, beam_top - .3, beam_z - .125, beam_z + .125, 'S_wood', c, bevel=bv)
            hi = (x, C.StallRoofBack - C.StallRoofT * 1.15 - .1, back)
            lo = (x, at(eave) - C.StallRoofT * 1.15 - .1, eave)
            slab('stall rafter ' + row, hi, lo, .18, .2, 'S_wood', c, bevel=.02)
        for x in inner:   # the braced joints (not at the row's ends: the braces would stick out)
            place('A13', x, beam_top - 1.2, beam_z, (0, -side), cname=c)
    # The west wing's barn frame (KnightStablesBuilder.WingBarn).
    mid, half, at = wing_numbers()
    rt = C.WingRoofT * 1.1
    plate = at(C.WestX0 + C.Wall * .5) - C.WingRoofT * 1.15 - .15
    box('wing ridge beam', mid - .15, mid + .15, C.WingRidge - rt - .33, C.WingRidge - rt - .03, C.WingZ0, C.WingZ1, 'S_wood', c, bevel=bv)
    for s in (-1, 1):
        wx = mid + s * (half - C.Wall * .5)
        box('wing wall plate', wx - .16, wx + .16, plate - .15, plate + .15, C.WingZ0, C.WingZ1, 'S_wood', c, bevel=bv)
        for z in C.WingTrussZ:
            box('wing wall post', wx - .15, wx + .15, C.WingTop, plate - .15, z - .15, z + .15, 'S_wood', c, bevel=bv)
            slab('wing rafter', (wx, plate + .15, z), (mid, C.WingRidge - rt - .3, z), .2, .22, 'S_wood', c, bevel=.02)
            slab('wing strut', (mid + s * .12, plate + .2, z), (mid + s * 2.4, at(mid + s * 2.4) - rt - .25, z), .16, .16, 'S_wood', c, bevel=.02)
    for z in C.WingTrussZ:
        box('wing tie beam', C.WestX0, C.WestX1, plate - .15, plate + .15, z - .13, z + .13, 'S_wood', c, bevel=bv)
        box('wing king post', mid - .13, mid + .13, plate, C.WingRidge - rt - .3, z - .13, z + .13, 'S_wood', c, bevel=bv)
        inside = C.StackZ0 < z < C.WingZ1 - C.Wall
        if inside:
            box('loft post W', C.WalkX0 - .19, C.WalkX0 + .09, C.LoftY, plate, z - .14, z + .14, 'S_wood', c, bevel=bv)
        if inside and (z < C.DoorZ0 or z > C.DoorZ1):
            box('loft post E', C.WalkX1 - .09, C.WalkX1 + .19, C.LoftY, plate, z - .14, z + .14, 'S_wood', c, bevel=bv)
        if z < C.DoorZ0 or z > C.DoorZ1:
            fx = C.WestX1 + .12
            box('wing front post', fx - .16, fx + .16, 0, C.WingTop, z - .16, z + .16, 'S_wood', c, bevel=bv)
            if C.WingZ0 < z - .9 and z + .9 < C.WingZ1:
                place('A13', fx, C.LoftY - 1.2, z, (1, 0), cname=c, note='the gallery beam joint')
    fx = C.WestX1 + .14
    for z0, z1 in ((C.WingZ0, C.DoorZ0), (C.DoorZ1, C.WingZ1)):
        box('wing gallery beam', fx - .18, fx + .18, C.LoftY - .4, C.LoftY, z0, z1, 'S_wood', c, bevel=bv)


# ---------------------------------------------------------------- R06 the half-door rows (A03 panels, the neck notches left open)

def r06_half_doors():
    c = 'R06_half_doors'
    half = T.NeckWide * .5 + .15
    for side, x0, x1, zf in ((-1, C.InX0, -C.DoorX - .2, C.AisleZ0 - .1), (1, C.InX1, C.AisleEndX, C.AisleZ1 + .1)):
        cuts = sorted(x for x, s in zip(T.NeckX, T.NeckSide) if s == side)
        runs, start = [], x0
        for x in cuts:
            if x - half > start:
                runs.append((start, x - half))
            start = x + half
        if x1 > start:
            runs.append((start, x1))
        for a, b in runs:
            n = max(1, round((b - a) / D.PANEL_W))
            w = (b - a) / n
            for k in range(n):
                place('A03', a + (k + .5) * w, 0, zf, (0, -side), scale=(w / D.PANEL_W, 1, 1), cname=c)


# ---------------------------------------------------------------- R07 the partitions and the stall pits' walls (upright boards)

def r07_partitions():
    c, W = 'R07_partitions', C.Wall
    for x in D.PARTITION_S:
        box('partition S', x - .1, x + .1, 0, 2.6, C.BarZ0 + W, C.AisleZ0 - .2, 'S_planks_v', c)
    for x in D.PARTITION_N:
        box('partition N', x - .1, x + .1, 0, 2.6, C.AisleZ1 + .2, C.BarZ1 - W, 'S_planks_v', c)
    roof = C.LoftY - C.LoftFloor
    for h in T.HatchZ:
        z0, z1 = h - C.PitHalf, h + C.PitHalf
        box('pit wall W', C.PitX0 - .2, C.PitX0, 0, roof, z0 - .2, z1 + .2, 'S_planks_v', c)
        box('pit wall E', C.PitX1, C.PitX1 + .2, 0, roof, z0 - .2, z1 + .2, 'S_planks_v', c)
        box('pit wall S', C.PitX0, C.PitX1, 0, roof, z0 - .2, z0, 'S_planks_v', c)
        box('pit wall N', C.PitX0, C.PitX1, 0, roof, z1, z1 + .2, 'S_planks_v', c)


# ---------------------------------------------------------------- R08 the hay (A01 bales on the stair and the stacks' faces)

def bale_face(x, into, z0, z1, y0, y1, c):
    """Courses of bales on a hay face at x (the stack on the `into` side), as KnightStablesBuilder.BaleCourses: every other
    course standing a little further out and starting half a bale on."""
    n = max(1, round((z1 - z0) / D.BALE_L))
    L = (z1 - z0) / n
    k, y = 0, y0
    while y + T.BaleH <= y1 + .01:
        out = .04 if k % 2 == 0 else .1
        cx = x - into * out + into * T.BaleD * .5
        pieces = [(z0 + (i + .5) * L, 1.0) for i in range(n)] if k % 2 == 0 else \
            [(z0 + L * .25, .5)] + [(z0 + L * (i + 1), 1.0) for i in range(n - 1)] + [(z1 - L * .25, .5)]
        for zc, part in pieces:
            flip = -1 if RNG.random() < .5 else 1
            place('A01', cx, y, zc, (-into, 0), scale=(L / D.BALE_L * part * flip, 1, 1), cname=c)
        k, y = k + 1, y + T.BaleH


def r08_hay():
    c = 'R08_hay'
    across = round((C.InX1 - C.InX0) / D.BALE_L)
    L = (C.InX1 - C.InX0) / across
    loose_n = getattr(T, 'HayLoose', 0)
    # The stair: every column (fixed or loose) bale by bale, six across the wing.
    for z0, base, n in ((C.Pile1Z, 0.0, C.Pile1N), (C.Pile2Z, C.LandingY, C.Pile2N)):
        for col in range(n):
            zc = z0 + col * T.BaleD + T.BaleD * .5
            for k in range(col + 1):
                for j in range(across):
                    flip = -1 if RNG.random() < .5 else 1
                    place('A01', C.InX0 + (j + .5) * L, base + k * T.BaleH, zc, (0, -1),
                          scale=(L / D.BALE_L * flip, 1, 1), cname=c,
                          note='loose column (moved by HayPiles)' if col < loose_n else '')
    # The landing's top, where it shows (from the lower pile to the upper one).
    rows = int((C.Pile2Z - C.LandingZ0) / T.BaleD + .5)
    d = (C.Pile2Z - C.LandingZ0) / rows
    for r in range(rows):
        for j in range(across):
            place('A01', C.InX0 + (j + .5) * L, C.LandingY - T.BaleH, C.LandingZ0 + (r + .5) * d, (0, -1),
                  scale=(L / D.BALE_L, d / T.BaleD, 1), cname=c, note='the landing top')
    # The stacks' bodies (rule: hay surface) and their faces (bales).
    box('hay landing body', C.InX0, C.InX1, 0, C.LandingY - T.BaleH, C.LandingZ0, C.LoftZ0, 'S_hay', c)
    f = C.LoftY - C.LoftFloor
    box('hay stack W', C.InX0, C.WalkX0, f, C.StackCutY, C.StackZ0, C.WingZ1 - C.Wall, 'S_hay', c)
    box('hay stack W top', C.InX0, C.StackCutX, C.StackCutY, C.WingTop, C.StackZ0, C.WingZ1 - C.Wall, 'S_hay', c)
    z0, z1 = C.StackZ0, C.WingZ1 - C.Wall
    solid('hay stack W cut', [v(C.WalkX0, C.StackCutY, z0), v(C.StackCutX, C.StackCutY, z0),
                              v(C.WalkX0, C.StackCutY, z1), v(C.StackCutX, C.StackCutY, z1),
                              v(C.StackCutX, C.WingTop, z0), v(C.StackCutX, C.WingTop, z0),
                              v(C.StackCutX, C.WingTop, z1), v(C.StackCutX, C.WingTop, z1)], 'S_hay', c)
    box('hay stack E', C.WalkX1, C.InX1, f, C.WingTop, C.StackZ0, C.DoorZ0, 'S_hay', c)
    box('hay stack E', C.WalkX1, C.InX1, f, C.WingTop, C.DoorZ1, C.WingZ1 - C.Wall, 'S_hay', c)
    box('hay stack N', C.WalkX0, C.WalkX1, f, C.WingTop, C.DoorZ1, C.WingZ1 - C.Wall, 'S_hay', c)
    bale_face(C.WalkX0, -1, C.StackZ0, C.WingZ1 - C.Wall, C.LoftY, C.StackCutY, c)
    bale_face(C.WalkX1, 1, C.StackZ0, C.DoorZ0, C.LoftY, C.WingTop, c)
    bale_face(C.WalkX1, 1, C.DoorZ1, C.WingZ1 - C.Wall, C.LoftY, C.WingTop, c)
    bale_face(C.WestX1, -1, C.WingZ0, C.DoorZ0, C.LoftY, C.WingTop, c)
    bale_face(C.WestX1, -1, C.DoorZ1, C.WingZ1, C.LoftY, C.WingTop, c)
    # The north stack's face across the walkway's end.
    n = max(1, round((C.WalkX1 - C.WalkX0) / D.BALE_L))
    Lx = (C.WalkX1 - C.WalkX0) / n
    y, k = C.LoftY, 0
    while y + T.BaleH <= C.WingTop + .01:
        out = .04 if k % 2 == 0 else .1
        for i in range(n):
            place('A01', C.WalkX0 + (i + .5) * Lx, y, C.DoorZ1 - out + T.BaleD * .5, (0, -1), scale=(Lx / D.BALE_L, 1, 1), cname=c)
        y, k = y + T.BaleH, k + 1
    # The heaps under the hatches (A10, the landing judgment 6 x 2.4 x 3.2).
    for h in T.HatchZ:
        place('A10', (C.PitX0 + C.PitX1) * .5, 0, h, (0, -1), cname=c)


# ---------------------------------------------------------------- R09 the ramp down from the hay door

def r09_ramp():
    c = 'R09_ramp'
    top, foot = (C.RampTopX, C.LoftY), (C.RampFootX, 0.0)
    pts = []
    for i in range(8):
        x, y = (foot if i & 1 else top)
        z = C.DoorZ1 if i & 2 else C.DoorZ0
        pts.append(v(x, y - (0 if i & 4 else 1.0), z))
    solid('ramp deck', pts, 'S_planks', c)

    def at(x):
        return C.LoftY * (x - C.RampFootX) / (C.RampTopX - C.RampFootX)

    for z in (C.DoorZ0 - .1, C.DoorZ1 + .1):   # the rails' 0.2 m strip (the judgment), as a timber railing
        n = int(abs(C.RampTopX - C.RampFootX) / 2.0)
        for i in range(n + 1):
            x = C.RampTopX + (C.RampFootX - C.RampTopX) * i / n
            box('ramp rail post', x - .07, x + .07, at(x), at(x) + 1.0, z - .07, z + .07, 'S_wood', c, bevel=.02)
        for hgt in (.95, .5):
            slab('ramp rail', (C.RampTopX, C.LoftY + hgt, z), (C.RampFootX, hgt, z), .14, .1, 'S_wood', c, bevel=.02)
    for x in D.RAMP_POSTS:
        under = at(x) - 1.0
        if under <= .2:
            continue
        for z in (C.DoorZ0 + .3, C.DoorZ1 - .3):
            box('ramp post', x - .15, x + .15, 0, under, z - .15, z + .15, 'S_wood', c, bevel=.03)
        box('ramp cross beam', x - .15, x + .15, under - .3, under, C.DoorZ0, C.DoorZ1, 'S_wood', c, bevel=.03)


# ---------------------------------------------------------------- R10 the hatch lids and the ladder holes' rails; A11 ladders

def r10_hatches():
    c = 'R10_hatches'
    mid = (C.WalkX0 + C.WalkX1) * .5
    for i, h in enumerate(T.HatchZ):
        h0, h1 = h - T.HatchL * .5, h + T.HatchL * .5
        box('hatch lid %d' % (i + 1), C.WalkX0 + .03, C.WalkX1 - .03, C.LoftY - .05, C.LoftY, h0 + .03, h1 - .03, 'S_planks', c, along=(1, 0, 0))
        for s in (-1, 1):
            box('hatch hinge', mid + s * 1.2 - .05, mid + s * 1.2 + .05, C.LoftY, C.LoftY + .02, h0 + .03, h0 + .55, 'S_iron', c)
        hole1 = h1 + C.LadderHole
        for x in (C.WalkX0 + .05, C.LadderX - .05):
            box('ladder hole rail post', x - .05, x + .05, C.LoftY, C.LoftY + 1.0, hole1, hole1 + .1, 'S_wood', c)
        for hgt in (.95, .5):
            box('ladder hole rail', C.WalkX0, C.LadderX, C.LoftY + hgt - .05, C.LoftY + hgt + .05, hole1, hole1 + .1, 'S_wood', c)
        place('A11', C.LadderX + .075, C.StallHay, h1 + C.LadderHole * .5, (-1, 0), cname=c)


# ---------------------------------------------------------------- R11 the props and the single assets (places from the C#)

def r11_props():
    c = 'R11_props'
    for x in D.RACK_S:
        place('A02', x, 1.35, C.BarZ0 + C.Wall + .2, (0, 1), cname=c)
    for x in D.RACK_N:
        place('A02', x, 1.35, C.BarZ1 - C.Wall - .2, (0, -1), cname=c)
    for x, side in zip(T.NeckX, T.NeckSide):   # the racks the stretching knights reach for, on the aisle's far side
        far = C.AisleZ0 - .1 if side > 0 else C.AisleZ1 + .1
        place('A02', x, 1.0, far, (0, side), scale=(1 / 1.4, 1, .5), cname=c, note='the neck rack, 1 x 0.5')
    place('A06', D.TROUGH[0], 0, D.TROUGH[1], (1, 0), cname=c)
    place('A07', D.MOUNTING_BLOCK[0], 0, D.MOUNTING_BLOCK[1], (-1, 0), cname=c)
    place('A08', D.BARREL[0], 0, D.BARREL[1], (0, -1), cname=c)
    place('A09', D.CRATE[0], 0, D.CRATE[1], (0, -1), cname=c)
    # The horses: calm ones head out over their doors, the stretching knights' bodies (their heads hidden) and necks.
    for x in D.CALM_S:
        place('A04', x, 0, 6.9, (0, 1), cname=c)
    for x in D.CALM_N:
        place('A04', x, 0, 15.1, (0, -1), cname=c)
    for x, side in zip(T.NeckX, T.NeckSide):
        door = C.AisleZ1 if side > 0 else C.AisleZ0
        place('A04', x, 0, door + side * 2.6, (0, -side), cname=c, note='stretching knight body: hide its head and neck')
        place('A05', x, T.NeckLow, door + side * T.NeckReach * .5, (0, -side), cname=c,
              note='pulled in (StallNeck slides it out up to 2.8 m); judgment 1.2 x 1.0 x 2.8')
    # The hay door on the wing's yard face, and the aisle's gateway on the south wall's outer face.
    place('A12', C.WestX1 + .3, C.LoftY - C.LoftFloor, (C.DoorZ0 + C.DoorZ1) * .5, (1, 0), cname=c)
    place('A15', 0, 0, C.BarZ0 + C.Wall - D.GATE_D * .5, (0, -1), cname=c,
          note='as drawn 6.2 high under a 7 m wall: cut to the frame, keep the wall and merlons of R01 / R02')


# ---------------------------------------------------------------- R12 the hands' brooms (a head and a handle)

def r12_brooms():
    c = 'R12_brooms'
    w, mid = C.WalkX1 - C.WalkX0, (C.WalkX0 + C.WalkX1) * .5
    for i, h in enumerate(T.HatchZ):
        h0 = h - T.HatchL * .5
        px, py, pz = mid, C.LoftY + .12, h0 - T.SweepL - .3
        box('broom head %d' % (i + 1), px - (w - .4) * .5, px + (w - .4) * .5, py - .1, py + .1, pz - .125, pz + .125, 'S_straw', c)
        box('broom back %d' % (i + 1), px - (w - .4) * .5, px + (w - .4) * .5, py + .1, py + .16, pz - .1, pz + .1, 'S_wood', c)
        slab('broom handle %d' % (i + 1), (px, py + .12, pz), (px - w * .5 - 1.65, py + C.WingTop - C.LoftY + .9, pz - .9), .08, .08, 'S_wood', c)


# ---------------------------------------------------------------- preview scene (CPU only)

VIEWS = {
    # name: (camera C# position, C# target, lens mm)
    'overview': ((32.0, 48.0, -34.0), (-17.0, 2.0, 36.0), 30),
    'gate': ((0.0, 1.9, -11.0), (0.0, 3.2, 6.0), 26),
    'aisle': ((2.7, 2.3, 11.0), (-30.0, 1.0, 11.0), 22),
    'barn': ((-6.0, 9.0, 40.0), (-31.0, 6.5, 63.0), 24),
    'stair': ((-35.0, 1.7, 12.4), (-35.0, 5.2, 30.0), 22),
    'loft': ((-35.0, 8.3, 31.4), (-35.0, 7.2, 60.0), 22),
    'court': ((0.0, 4.2, -9.5), (0.0, .4, 2.0), 18),           # the forecourt's trough, mounting block and barrel
    'pit': ((-32.5, 5.6, 34.6), (-35.6, .6, 36.4), 14),        # inside the first hatch's pit: the A10 heap
    'court_w': ((-6.0, 2.0, -2.5), (-10.2, .5, 2.2), 24),      # close: the trough and the barrel
    'court_e': ((5.6, 1.7, -1.2), (9.0, .4, 2.0), 24),         # close: the mounting block (its low step faces west)
}


def scene_setup(res, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    try:
        sc.cycles.denoiser = 'OPENIMAGEDENOISE'
        sc.cycles.denoising_use_gpu = False
    except Exception:
        pass
    sc.cycles.max_bounces = 6
    w, h = (int(t) for t in res.split('x'))
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
    world = bpy.data.worlds.new('preview sky')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = (.55, .72, 1.0, 1)
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = .9
    sc.world = world
    sun = bpy.data.lights.new('preview sun', 'SUN')
    sun.energy = 3.5
    sun.angle = math.radians(3)
    so = bpy.data.objects.new('preview sun', sun)
    so.rotation_euler = (math.radians(42), 0, math.radians(35))
    coll('preview').objects.link(so)
    # Fill lights inside the closed wing (preview only: the real light is the game's).
    for name, (x, y, z), power in (('fill stair', (-35, 5.5, 22), 2500), ('fill loft', (-35, 9.4, 45), 3500), ('fill loft N', (-35, 9.4, 62), 3500),
                                   ('fill pit', (-34, 5.8, 36), 900)):
        L = bpy.data.lights.new(name, 'AREA')
        L.energy, L.size = power, 6
        lo = bpy.data.objects.new(name, L)
        lo.location = v(x, y, z)
        coll('preview').objects.link(lo)
    box('preview ground', -80, 80, -.05, -.01, -40, 130, 'S_ground', 'preview')


def camera(name, pos, target, lens):
    cam = bpy.data.cameras.new(name)
    cam.lens = lens
    cam.clip_start = .05
    ob = bpy.data.objects.new('cam ' + name, cam)
    ob.location = v(*pos)
    d = v(*target) - ob.location
    ob.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    coll('preview').objects.link(ob)
    return ob


def main():
    global USE_MODELS
    o = args()
    USE_MODELS = o.get('models', '1') == '1'
    out = os.path.abspath(o['out'])
    os.makedirs(out, exist_ok=True)
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    materials()
    r01_walls()
    r02_merlons()
    r03_floors()
    r04_roofs()
    r05_timber()
    r06_half_doors()
    r07_partitions()
    r08_hay()
    r09_ramp()
    r10_hatches()
    r11_props()
    r12_brooms()

    counts = {}
    for p in PLACED:
        counts[p['asset']] = counts.get(p['asset'], 0) + 1
    with open(os.path.join(out, 'z1_placeholders.json'), 'w', encoding='utf-8') as f:
        json.dump({'frame': 'C# section frame: x east, y up, z north, metres; pos = bottom centre; face = (x, z) the front looks',
                   'counts': counts, 'models': MODEL_LOG, 'placeholders': PLACED}, f, indent=1)
    for k, m in MODEL_LOG.items():
        print('  model %-26s %s' % (k, m))
    print('Z1 rules: %d rule objects, %d placeholders' % (
        sum(1 for ob in bpy.data.objects if 'asset' not in ob), len(PLACED)))
    for k in sorted(counts):
        print('  %-28s %d' % (k, counts[k]))

    scene_setup(o['res'], int(o['samples']))
    cams = {name: camera(name, *VIEWS[name]) for name in VIEWS}
    if o['save'] == '1':
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'z1_rules.blend'))
    if o['render'] == '1':
        sc = bpy.context.scene
        for name in o['views'].split(','):
            sc.camera = cams[name]
            sc.render.filepath = os.path.join(out, 'preview_%s.png' % name)
            bpy.ops.render.render(write_still=True)
            print('rendered', sc.render.filepath)


main()
