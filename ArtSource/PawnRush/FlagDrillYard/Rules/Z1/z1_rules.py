"""Flag drill yard, zone 1 rules: the barracks gate, the parade ground with its drill blocks, the fillers and the mast forest's
floor, built from z1_layout.py (the builder C#'s numbers).

Rules only measure, place and repeat. Every sculpted thing is an asset (Docs/PawnRush/ConceptArt/FlagDrillYardAssets/
Z1_parade_forest/NOTES.md, DECISIONS.md): its place gets a pink stand-in box named after the asset (Z1_A08_mast_foot.r1x-12,
...), the size the asset must have, swapped for the 3D model when one is chosen. Things the game judges keep the C#'s
collider sizes (wire boxes in COL_Z1_judgment, not rendered). Cloth, ropes and motion are Unity code: only marked (empties in
COL_Z1_unity; the halyards are drawn as thin rods so the preview reads).

  blender -b --factory-startup --python z1_rules.py -- [--out <dir>] [--views overview,gate,parade,...] [--res 960x540]
                                                       [--samples 24] [--render 1] [--save 0] [--models 1]

--models 1 (default): a stand-in whose asset has a chosen model (ArtSource/PawnRush/FlagDrillYard/Models/<zone>/<asset>/, or
the knight stables' merlon) is hidden and the model is instanced there (COL_Z1_models). How a model is fitted is in its
<asset>.json beside the FBX: "turn" (degrees about up, as Unity), "fit" ("height": uniform to the stand-in's height, "box":
each axis to the stand-in's size), "cut_above" (metres of the model's own height: everything above is cut away, A04 keeps only
its brackets). The FBX itself is never changed.

No GPU: renders with Cycles on the CPU (the local 3D kit owns the graphics card). Writes z1_points.json (every stand-in: asset,
name, game-frame position, yaw, size) beside this file - the point list Unity can read to place the prefabs.
The game's frame (x east, y up, z north) becomes Blender's (x, z, y).
"""
import json
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import z1_layout as L  # noqa: E402
BUILD_DIR = os.path.normpath(os.path.join(HERE, '..', '..', 'Models', 'Z1', '_build'))
sys.path.insert(0, BUILD_DIR)

# The rule-built stone walls are flat boxes in the sheet's own wall (user 12-12: "벽은 시트처럼 할 수 있는 분위기로"):
# wall_from_sheet.py cuts the ashlar courses and the plinth out of ref2 and makes them tile; one tile covers the metres in
# wall_tiles.json. Cheap in the game too (a box and a texture). --skin 0: plain flat colour.
SKIN = True
with open(os.path.join(BUILD_DIR, 'wall_tiles.json'), encoding='utf-8') as _f:
    WALL_TILES = json.load(_f)
PLINTH = WALL_TILES['wallbase'][1]          # a wall standing on the ground gets the plinth course this high
TEXTURED = {'wall': 'fdy_z1_wall', 'wallbase': 'fdy_z1_wallbase'}

SEED = 1301          # the recruits' small turns: the same numbers give the same blocks

MATS = {
    'stone': ('#dccfb9', 0.8), 'flags': ('#cbbda3', 0.85), 'sand': ('#e2cf9f', 0.95), 'gravel': ('#b9ad98', 0.95),
    'wood': ('#9b6b3e', 0.75), 'iron': ('#4b4e55', 0.5), 'mast': ('#7a4428', 0.55), 'gold': ('#d6a93a', 0.35),
    'shadow': ('#3a332d', 0.9), 'rope': ('#c9b48a', 0.9), 'ground': ('#9fbf7a', 0.95), 'standin': ('#e05aa8', 0.6),
    'wall': ('#e6c9b0', 0.7), 'wallbase': ('#e6c9b0', 0.7),
}

# the assets this zone places: key -> (zone folder, asset name). Z1 makes its own; the rail and the band's drummer are zone 3's
# (DECISIONS.md); the merlon is Z1's own sheet block (Models/Z1/Z1_merlon_sheet, 12-12; was the knight stables' Z1_A14_merlon).
ASSETS = {
    'A01': ('Z1', 'Z1_A01_barracks_gate'), 'A02': ('Z1', 'Z1_A02_arcade_pillar'), 'A03': ('Z1', 'Z1_A03_arcade_doorway'),
    'A04': ('Z1', 'Z1_A04_instructor_balcony'), 'A05': ('Z1', 'Z1_A05_archery_butt'), 'A06': ('Z1', 'Z1_A06_weapon_rack'),
    'A07': ('Z1', 'Z1_A07_drum'), 'A08': ('Z1', 'Z1_A08_mast_foot'), 'A09': ('Z1', 'Z1_A09_mast_finial'),
    'A10': ('Z1', 'Z1_A10_halyard_block'), 'A11': ('Z1', 'Z1_A11_flag_chest'), 'A12': ('Z1', 'Z1_A12_locker_fence_bay'),
    'A13': ('Z1', 'Z1_A13_recruit'), 'A14': ('Z1', 'Z1_A14_hoister'), 'A15': ('Z1', 'Z1_A15_drill_instructor'),
    'Z3A04': ('Z3', 'Z3_A04_band_drummer'), 'Z3A06': ('Z3', 'Z3_A06_balustrade_bay'), 'Z3A07': ('Z3', 'Z3_A07_balustrade_post'),
    'MERLON': ('Z1', 'Z1_merlon_sheet'),      # 12-12: the sheet's plinth block (build_z1.py), was the knight stables' merlon
    'SHF': ('Z1', 'Z1_mast_shaft'),           # R1080 12-13: the mast's shaft between A08 and A09 (build_z1.py)
}
FDY_MODELS = os.path.normpath(os.path.join(HERE, '..', '..', 'Models'))
# fit overrides for other zones' models placed here: the balcony rail spans the C#'s 2.6 m edge, zone 3's bay is 2.0 m
FIT_OVERRIDE = {'Z3A06': 'box'}
KS_MODELS = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'KnightStables', 'Models', 'Z1'))


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opt = {'out': os.path.join(HERE, 'preview'), 'views': ','.join(VIEWS), 'res': '960x540', 'samples': '24', 'render': '1',
           'save': '0', 'models': '1', 'skin': '1'}
    for i in range(0, len(a) - 1, 2):
        opt[a[i].lstrip('-')] = a[i + 1]
    return opt


def B(x, y, z):
    """A point of the game's frame in Blender's."""
    return Vector((x, z, y))


def face(dx, dz):
    """The yaw (degrees, as Unity) that turns a stand-in's front (its own -z) toward (dx, dz)."""
    return round(math.degrees(math.atan2(-dx, -dz)), 4)


def srgb(hexcol):
    h = hexcol.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c) + (1.0,)


def material(key):
    name = 'MAT_Z1_' + key
    m = bpy.data.materials.get(name)
    if m:
        return m
    colour, rough = MATS[key]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = srgb(colour)
    bsdf.inputs['Roughness'].default_value = rough
    if key in ('iron', 'gold'):
        bsdf.inputs['Metallic'].default_value = 0.6
    if key in TEXTURED:
        nt = m.node_tree
        node = nt.nodes.new('ShaderNodeTexImage')
        node.image = bpy.data.images.load(os.path.join(BUILD_DIR, 'textures', TEXTURED[key] + '.png'), check_existing=True)
        nt.links.new(node.outputs['Color'], bsdf.inputs['Base Color'])
        nrm = nt.nodes.new('ShaderNodeTexImage')
        nrm.image = bpy.data.images.load(os.path.join(BUILD_DIR, 'textures', TEXTURED[key] + '_n.png'), check_existing=True)
        nrm.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(nrm.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    m.diffuse_color = srgb(colour)
    return m


def collection(name):
    col = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    return col


def cube(bm, centre, size, rot=None):
    """A box into bm: centre and size in the game frame (w along x, h along y, d along z), optionally turned."""
    m = Matrix.Translation(centre)
    if rot is not None:
        m = m @ rot
    m = m @ Matrix.Diagonal((size[0], size[2], size[1], 1.0))
    bmesh.ops.create_cube(bm, size=1.0, matrix=m)


# ---------------------------------------------------------------- one mesh per material for the rule-built structure

class Structure:
    def __init__(self):
        self.bm = {}
        self.count = {}

    def of(self, key):
        if key not in self.bm:
            self.bm[key] = bmesh.new()
        return self.bm[key]

    def tally(self, rule):
        if rule:
            self.count[rule] = self.count.get(rule, 0) + 1

    def box(self, key, x0, x1, y0, y1, z0, z1, rule=None):
        """An axis-aligned box in the game frame (min/max per axis). A stone box is drawn in the sheet's wall texture
        (metre UVs, courses counted from the ground) and, standing on the ground, a plinth course at its foot."""
        x0, x1, y0, y1, z0, z1 = min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1)
        if key != 'stone' or not SKIN:
            cube(self.of(key), B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0))
        elif y0 < .05 and y1 - y0 > PLINTH + .3:
            self.tiled('wallbase', x0, x1, y0, y0 + PLINTH, z0, z1, y0)
            self.tiled('wall', x0, x1, y0 + PLINTH, y1, z0, z1, y0 + PLINTH)
        else:
            self.tiled('wall', x0, x1, y0, y1, z0, z1, y0)
        self.tally(rule)

    def tiled(self, key, x0, x1, y0, y1, z0, z1, v0):
        """A box with metre UVs over one wall tile (WALL_TILES): u runs along each side, v up from v0."""
        tw, th = WALL_TILES[key]
        bm = bmesh.new()
        cube(bm, B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0))
        uv = bm.loops.layers.uv.new('UVMap')
        bm.normal_update()
        for f in bm.faces:
            n = f.normal
            for lp in f.loops:
                c = lp.vert.co          # Blender frame: x, y (= game z), z (= game y)
                if abs(n.z) > .5:        # top and bottom
                    lp[uv].uv = (c.x / tw, c.y / tw)
                elif abs(n.x) > .5:      # sides facing x: along game z
                    lp[uv].uv = (c.y * (1 if n.x > 0 else -1) / tw, (c.z - v0) / th)
                else:                    # sides facing z: along game x
                    lp[uv].uv = (c.x * (-1 if n.y > 0 else 1) / tw, (c.z - v0) / th)
        me = bpy.data.meshes.new('tmp_tiled')
        bm.to_mesh(me)
        bm.free()
        self.of(key).from_mesh(me)
        bpy.data.meshes.remove(me)

    def cyl(self, key, cx, cz, r, y0, y1, seg=24, rule=None):
        m = Matrix.Translation(B(cx, (y0 + y1) / 2, cz))
        bmesh.ops.create_cone(self.of(key), cap_ends=True, segments=seg, radius1=r, radius2=r, depth=y1 - y0, matrix=m)
        self.tally(rule)

    def rod(self, key, p, q, thick, rule=None):
        """A square rod from p to q (game frame)."""
        a, b = B(*p), B(*q)
        d = b - a
        rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        m = Matrix.Translation((a + b) / 2) @ rot @ Matrix.Diagonal((thick, thick, d.length, 1.0))
        bmesh.ops.create_cube(self.of(key), size=1.0, matrix=m)
        self.tally(rule)

    def finish(self, col):
        for key, bm in self.bm.items():
            me = bpy.data.meshes.new('SM_Z1_rules_' + key)
            bm.to_mesh(me)
            bm.free()
            me.materials.append(material(key))
            col.objects.link(bpy.data.objects.new('SM_Z1_rules_' + key, me))


S = Structure()
POINTS = []          # the stand-ins, for z1_points.json
INDEX = {}
UNITY = []


def standin(asset, anchor, size, yaw=0.0, centre=(0.0, None, 0.0), tag=None, judged=False, note=None):
    """The place of one asset: a pink box `size` (w along its own x, h, d along its own z) standing on `anchor` (game frame),
    turned `yaw` degrees about up as Unity turns it (+x toward -z); its front is its own -z side. `centre` shifts the box in
    its own frame (y None = on the anchor)."""
    INDEX[asset] = INDEX.get(asset, 0) + 1
    zone, full = ASSETS[asset]
    full = 'KS_' + full if zone == 'KS' else full      # the knight stables' merlon: not this zone's A14
    name = '%s.%s' % (full, tag or '%03d' % INDEX[asset])
    w, h, d = size
    cy = h / 2 if centre[1] is None else centre[1]
    bm = bmesh.new()
    cube(bm, B(centre[0], cy, centre[2]), size)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material('standin'))
    ob = bpy.data.objects.new(name, me)
    ob.location = B(*anchor)
    ob.rotation_euler = (0.0, 0.0, -math.radians(yaw))
    collection('COL_Z1_standins').objects.link(ob)
    ob['asset'] = asset
    ob['size_m'] = list(size)
    ob['centre'] = [centre[0], cy - h / 2, centre[2]]      # the box's bottom-centre offset in its own frame
    POINTS.append({'asset': full, 'name': name, 'pos': [round(v, 4) for v in anchor], 'yaw': yaw,
                   'size': [round(v, 4) for v in size], 'judged': judged, **({'note': note} if note else {})})
    return ob


def judgment(name, x0, x1, y0, y1, z0, z1):
    """A collider the C# builds, as it is: a wire box, not rendered."""
    bm = bmesh.new()
    cube(bm, B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0))
    me = bpy.data.meshes.new('JUDGE_' + name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('JUDGE_' + name, me)
    ob.display_type = 'WIRE'
    ob.hide_render = True
    collection('COL_Z1_judgment').objects.link(ob)


def unity_mark(kind, at, size, facing):
    """Cloth, rope or motion the Unity code makes: an empty that says what and how big."""
    ob = bpy.data.objects.new('UNITY_%s.%03d' % (kind, len(UNITY) + 1), None)
    ob.empty_display_type = 'SINGLE_ARROW'
    ob.empty_display_size = max(size)
    ob.location = B(*at)
    ob['what'] = kind
    ob['size_m'] = list(size)
    ob['facing'] = list(facing)
    collection('COL_Z1_unity').objects.link(ob)
    UNITY.append(kind)


def merlons(a, b, across, top, along_x, front):
    """R02: one merlon (Z1_merlon_sheet, the sheet's plinth block, 1.0 x 0.7 x 0.5) every MERLON_PITCH from a to b on a wall's top."""
    t = a
    while t <= b + 0.01:
        pos = (t, top, across) if along_x else (across, top, t)
        standin('MERLON', pos, (1.0, 0.7, 0.5), front)
        S.tally('R02 merlons')
        t += L.MERLON_PITCH


# ---------------------------------------------------------------- the barracks, the gate, the wings and the arcade

def barracks():
    r1 = 'R01 stone walls'
    H = L.BARRACKS_H
    # the south range either side of the gate passage (the C#'s blocks)
    S.box('stone', -L.ROOM_X, -L.GATE_HALF, 0.0, H, 0.0, L.GATE_Z1, rule=r1)
    S.box('stone', L.GATE_HALF, L.ROOM_X, 0.0, H, 0.0, L.GATE_Z1, rule=r1)
    for s in (-1.0, 1.0):
        fc, back, far = s * L.ARCADE_X, s * L.ROOM_X, s * L.WING_X
        S.box('stone', min(back, far), max(back, far), 0.0, H, L.PARADE_Z0, L.PARADE_Z1, rule=r1)                 # the wing
        S.box('stone', min(fc, back), max(fc, back), L.ARCADE_ROOF, H, L.PARADE_Z0, L.PARADE_Z1, rule=r1)         # upper storey
        for z0, z1 in ((L.PARADE_Z0, L.PARADE_Z0 + L.WALL), (L.PARADE_Z1 - L.WALL, L.PARADE_Z1)):                # the arcade's ends
            S.box('stone', min(fc, back), max(fc, back), 0.0, L.ARCADE_ROOF, z0, z1, rule=r1)
        S.box('flags', min(fc, back), max(fc, back), -0.05, 0.0, L.PARADE_Z0, L.PARADE_Z1, rule='R03 floors')
        # R05: the pillars on the face (front toward the parade), the doorways on the back wall (one per lane)
        for z in L.PILLARS_Z:
            standin('A02', (fc, 0.0, z), (0.6, L.ARCADE_ROOF, 0.6), face(-s, 0), tag='%s%g' % ('WE'[s > 0], z), judged=True)
            judgment('pillar_%s%g' % ('WE'[s > 0], z), fc - 0.3, fc + 0.3, 0.0, L.ARCADE_ROOF, z - 0.3, z + 0.3)
            S.tally('R05 arcade')
        for z in L.LANES_Z:
            # 0.2 m proud of the back wall, the rest in it; the C#'s dark 4.4 x 2.8 picture is the opening
            standin('A03', (back + s * 0.1, 0.0, z), (6.0, 4.0, 0.6), face(-s, 0), tag='%s%g' % ('WE'[s > 0], z),
                    note='opening 4.4 x 2.8 (the C# picture)')
            S.box('shadow', back - s * 0.03, back - s * 0.01, 0.0, 2.8, z - 2.2, z + 2.2, rule='R05 arcade')
        # R02 on the upper storey's parade edge
        merlons(L.PARADE_Z0 + 1.0, L.PARADE_Z1 - 1.0, fc + s * 0.25, H, False, face(-s, 0))
    # R02 on the south range: both edges, the gate's own battlement between
    for z, front in ((0.25, 0.0), (L.GATE_Z1 - 0.25, 180.0)):
        merlons(-L.ROOM_X + 0.5, -L.GATE_HALF - 1.6, z, H, True, front)
        merlons(L.GATE_HALF + 1.6, L.ROOM_X - 0.5, z, H, True, front)
    # the gate (A01): 14.2 x 8 x 1.2, its opening 12 x 6 on the passage; the C#'s lintel and posts are where it stands
    S.box('flags', -L.GATE_HALF, L.GATE_HALF, -0.05, 0.0, -2.0, L.GATE_Z1, rule='R03 floors')
    standin('A01', (0.0, 0.0, L.GATE_Z1 - L.GATE_ARCH_D / 2), (2 * L.GATE_HALF + 2.2, L.BARRACKS_H, L.GATE_ARCH_D), 0.0, tag='gate',
            note='opening 12 x 6 (the C# lintel 6.0 .. 7.2, posts x +-6.3)')
    for x in (-3.6, 3.6):
        unity_mark('gate_banner', (x, 4.0, L.GATE_Z1 + 0.03), (1.4, 3.0), (0, 0, 1))
    # the instructor's balcony (A04 brackets + zone 3's rail, DECISIONS.md): the C#'s plate 1.8 x 0.3 x 2.6 at (-35.6, 4.35, 18)
    ix, iz = L.INSTRUCTOR
    standin('A04', (ix - 0.4, L.BALCONY_Y - 1.2, iz), (2.6, 1.2, 1.8), face(1, 0), tag='brackets',
            note='slab top at BalconyY 4.5; only the slab and its brackets (cut_above), the rail is Z3_A06')
    standin('Z3A06', (ix + 0.45, L.BALCONY_Y, iz), (2.2, 1.0, 0.2), face(1, 0), tag='balcony',
            note='the C# rail: 0.1 x 1.0 x 2.6 at x -34.75; posts at its ends')
    for dz in (-1.2, 1.2):
        standin('Z3A07', (ix + 0.45, L.BALCONY_Y, iz + dz), (0.2, 1.15, 0.2), face(1, 0), tag='balcony%+g' % dz)
    standin('A15', (ix, L.BALCONY_Y, iz), (1.2, 2.4, 0.6), face(1, 0), tag='balcony', note='flags are Unity code (DrillInstructor)')
    for dz in (-0.45, 0.45):
        unity_mark('instructor_flag', (ix + 0.3, L.BALCONY_Y + 0.6, iz + dz), (0.7, 0.5), (1, 0, 0))


# ---------------------------------------------------------------- the parade ground and its drill blocks

def parade():
    S.box('sand', -L.ARCADE_X, L.ARCADE_X, -0.05, 0.0, L.GATE_Z1, L.FOREST_Z0, rule='R03 floors')
    for z in L.LANES_Z:     # the C#'s lane lines (the columns' tracks)
        for s in (-1.0, 1.0):
            zc = z + s * (L.BLOCK / 2 + 0.15)
            S.box('flags', -L.ARCADE_X, L.ARCADE_X, 0.0, 0.01, zc - 0.04, zc + 0.04, rule='R03 lane lines')
    rnd = random.Random(SEED)
    for lane, k, x, z, d in L.drill_blocks():
        tag = 'l%dk%+d' % (lane + 1, k)
        judgment('drill_block_' + tag, x - L.BLOCK / 2, x + L.BLOCK / 2, 0.0, 1.8, z - L.BLOCK / 2, z + L.BLOCK / 2)
        yaw = face(d, 0)
        for i in (-1, 0, 1):
            for j in (-1, 0, 1):
                # the block's local +z is its heading; its 3 x 3 grid is the same either way
                standin('A13', (x + i * 1.2, 0.0, z + j * 1.2), (0.6, 1.7, 0.45), round(yaw + rnd.uniform(-4.0, 4.0), 1),
                        tag='%s.%d%d' % (tag, i + 1, j + 1), note='block body 3.6 x 1.8 x 3.6 is the judgment')
        S.tally('R09 drill blocks')
        # the right-hand man's pennant pole (local (1.45, 1.2): right of the heading, at the front); the cloth is Unity code
        px, pz = x + d * 1.2, z - d * 1.45
        S.cyl('wood', px, pz, 0.025, 0.4, 2.6, seg=8, rule='R09 pennant poles')
        unity_mark('pennant', (px, 2.4, pz), (0.6, 0.35), (d, 0, 0))


# ---------------------------------------------------------------- the fillers (butts and rack west, band east)

def fillers():
    r1, top = 'R01 stone walls', L.FILL_TOP
    S.box('stone', -L.ROOM_X, L.TARGETS_X1, 0.0, top, L.FILL_Z0, L.TARGETS_Z1, rule=r1)
    S.box('stone', L.BAND_X0, L.ROOM_X, 0.0, top, L.FILL_Z0, L.BAND_Z1, rule=r1)
    S.box('flags', -L.ROOM_X, L.TARGETS_X1, top, top + 0.02, L.FILL_Z0, L.TARGETS_Z1, rule='R03 floors')
    S.box('flags', L.BAND_X0, L.ROOM_X, top, top + 0.02, L.FILL_Z0, L.BAND_Z1, rule='R03 floors')
    for x in L.BUTTS_X:      # the C#'s face: 1.8 across, centre FillTop + 1.0, z 42.5, looking south
        standin('A05', (x, top, L.BUTT_Z), (1.8, 2.2, 1.0), 0.0, tag='x%g' % x, note='face centre 1.0 over the platform')
        S.tally('R08 fillers')
    standin('A06', (L.RACK[0], top, L.RACK[1]), (5.0, 1.6, 0.6), 0.0, tag='rack')
    for x in L.DRUMS_X:
        standin('A07', (x, top, L.DRUM_Z), (1.1, 1.2, 1.1), 0.0, tag='x%g' % x, note='the C# drum: upright 1.1 x 0.8')
        standin('Z3A04', (x, top, L.DRUMMER_Z), (0.7, 1.9, 0.6), 0.0, tag='x%g' % x, note='zone 3 band drummer (DECISIONS.md)')
        S.tally('R08 fillers')


# ---------------------------------------------------------------- the mast forest's floor

def forest():
    S.box('gravel', -L.LOCKER_X, L.LOCKER_X, -0.05, 0.0, L.FOREST_Z0, L.FOREST_Z1, rule='R03 floors')
    for s in (-1.0, 1.0):
        S.box('flags', min(s * L.LOCKER_X, s * L.FOREST_X), max(s * L.LOCKER_X, s * L.FOREST_X), -0.05, 0.0, L.FOREST_Z0, L.FOREST_Z1,
              rule='R03 floors')
    # R04 the masts: the collider-sized pole (16 m, 0.7) as the rule, A08 at its foot, A09 on its top
    for z in L.MAST_Z:
        for x in L.MAST_X:
            tag = 'x%gz%g' % (x, z)
            S.cyl('mast', x, z, L.MAST_R, 0.0, L.MAST_H, rule='R04 masts')
            judgment('mast_' + tag, x - L.MAST_R, x + L.MAST_R, 0.0, L.MAST_H, z - L.MAST_R, z + L.MAST_R)
            standin('A08', (x, 0.0, z), (1.4, 2.1, 1.4), 0.0, tag=tag)
            standin('A09', (x, L.MAST_H + 0.5 - 1.4, z), (0.8, 1.4, 0.8), 0.0, tag=tag, note='ball top at 16.5 (C# finial 16.25, d 0.5)')
            # R1080 12-13: the shaft between them (A08's stub top 2.1 .. A09's foot 15.1), so the C# cylinder can go
            standin('SHF', (x, 2.1, z), (0.77, L.MAST_H + 0.5 - 1.4 - 2.1, 0.77), 0.0, tag=tag, note='0.7 across like the collider')
    # R07 the flag lockers' rail: A12 bays over the 2.2 m collider, an end post, the crew lanes' end walls; A11 lockers
    for s in (-1.0, 1.0):
        x = s * L.LOCKER_X
        side = 'WE'[s > 0]
        judgment('locker_rail_' + side, x - 0.15, x + 0.15, 0.0, L.LOCKER_H, L.FOREST_Z0, L.FOREST_Z1)
        n = round((L.FOREST_Z1 - L.FOREST_Z0) / 5.0)
        for k in range(n):
            standin('A12', (x, 0.0, L.FOREST_Z0 + 2.5 + 5.0 * k), (5.0, L.LOCKER_H, 0.6), face(-s, 0), tag='%s%02d' % (side, k + 1),
                    judged=True, note='the 0.3 m rail collider stays; the bay is its look')
        # the bay's post is at its own -x end: south end on the west side, north end on the east; one more post closes the row
        zp = L.FOREST_Z1 if s < 0 else L.FOREST_Z0
        S.box('stone', x - 0.3, x + 0.3, 0.0, L.LOCKER_H + 0.1, zp - 0.3, zp + 0.3, rule='R07 locker rail')
        for z0, z1 in ((L.FOREST_Z0, L.FOREST_Z0 + 0.3), (L.FOREST_Z1 - 0.3, L.FOREST_Z1)):
            S.box('stone', min(x, s * L.FOREST_X), max(x, s * L.FOREST_X), 0.0, L.LOCKER_H, z0, z1, rule='R07 locker rail')
    for s, x, z in L.lockers():
        standin('A11', (x, 0.0, z), (2.2, 1.2, 1.4), face(-s, 0), tag='%s%g' % ('WE'[s > 0], z), note='front toward the rail')
    # R06 the halyards: A10 at the block end, two A14 at the hands' end; the rope itself is Unity code (drawn thin to read)
    for r, a, z, x0, x1, d in L.halyards():
        tag = 'r%da%d' % (r + 1, a + 1)
        standin('A10', (x0 + d * 0.15, L.ROPE_LOW - 0.175, z), (0.3, 0.35, 0.3), face(d, 0), tag=tag, note='plate against the mast')
        for k, back in enumerate((0.8, 1.6)):
            standin('A14', (x1 - d * back, 0.0, z - 0.45), (0.7, 2.3, 0.5), face(-d, 0), tag='%s.%d' % (tag, k + 1),
                    note='hauling toward the block; the haul is Unity code')
        S.rod('rope', (x0, L.ROPE_LOW + 0.03, z), (x1, L.ROPE_HIGH + 0.03, z), 0.06, rule='R06 halyard (Unity code, drawn)')
        judgment('halyard_fence_' + tag, min(x0, x1), max(x0, x1), 0.0, L.ROPE_HIGH, z - 0.04, z + 0.04)
        unity_mark('halyard', ((x0 + x1) / 2, 0.7, z), (abs(x1 - x0), 0.06), (d, 0, 0))
        for mx, into in ((x0 - d * L.MAST_R, d), (x1 + d * L.MAST_R, -d)):
            unity_mark('flag_%s' % ('colours' if a == 1 else 'side'), (mx + into * L.MAST_R, 1.6, z), (2.4, 1.6) if a == 1 else (1.6, 1.0),
                       (into, 0, 0))


# ---------------------------------------------------------------- the 3D models in place of the stand-ins

def model_folder(key):
    zone, name = ASSETS[key]
    return os.path.join(KS_MODELS, name) if zone == 'KS' else os.path.join(FDY_MODELS, zone, name)


def model_file(key):
    folder = model_folder(key)
    if not os.path.isdir(folder):
        return None, {}
    fbx = sorted(f for f in os.listdir(folder) if f.lower().endswith('.fbx') and not f.endswith('_rigged.fbx'))   # the still model
    if not fbx:
        return None, {}
    fix = {}
    js = os.path.join(folder, ASSETS[key][1] + '.json')
    if os.path.isfile(js):
        with open(js, encoding='utf-8') as f:
            fix = json.load(f)
    return os.path.join(folder, fbx[0]), fix


def load_model(key, path, fix):
    """Import an FBX into a collection kept out of the scene (instanced at every place); cut it if asked; its bounds."""
    lib = bpy.data.collections.new('LIB_Z1_' + key)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        lib.objects.link(o)
    bpy.context.view_layer.update()

    def bounds():
        pts = [o.matrix_world @ Vector(c) for o in new if o.type == 'MESH' for c in o.bound_box]
        return (Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))),
                Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))))
    lo, hi = bounds()
    if 'cut_above' in fix:        # keep only what is below lo.z + cut_above (world z of the import)
        cut = lo.z + float(fix['cut_above'])
        for o in new:
            if o.type != 'MESH':
                continue
            inv = o.matrix_world.inverted()
            bm = bmesh.new()
            bm.from_mesh(o.data)
            co = inv @ Vector((0.0, 0.0, cut))
            no = (inv.to_3x3().transposed().inverted() @ Vector((0.0, 0.0, 1.0))).normalized()
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True)
            bm.to_mesh(o.data)
            bm.free()
        bpy.context.view_layer.update()
        lo, hi = bounds()
    return lib, lo, hi


DRESS = []      # every placed model, for Unity (z1_unity_dressing.json -> make_z1_dressing.py)


def place_models():
    """Every stand-in whose asset has a chosen model gets that model (an instance), fitted as its json says."""
    report = {}
    standins = list(collection('COL_Z1_standins').objects)
    for key in ASSETS:
        path, fix = model_file(key)
        if not path:
            continue
        lib, lo, hi = load_model(key, path, fix)
        size = hi - lo
        mid = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))      # the model's bottom centre
        n = 0
        for ob in standins:
            if ob.get('asset') != key:
                continue
            w, h, d = ob['size_m']
            k = h / size.z
            fit = FIT_OVERRIDE.get(key, fix.get('fit'))
            scale = Vector((w / size.x, d / size.y, k)) if fit == 'box' else Vector((k, k, k))
            yaw = ob.rotation_euler.z - math.radians(fix.get('turn', 0.0))
            # the stand-in box's bottom centre in Blender, then the model's own bottom centre put there
            cx, by, cz = ob['centre']
            spot = ob.location + Matrix.Rotation(ob.rotation_euler.z, 3, 'Z') @ Vector((cx, cz, by))
            rot = Matrix.Rotation(yaw, 3, 'Z')
            inst = bpy.data.objects.new('MDL_' + ob.name, None)
            inst.instance_type = 'COLLECTION'
            inst.instance_collection = lib
            inst.rotation_euler = (0.0, 0.0, yaw)
            inst.scale = scale
            inst.location = spot - rot @ Vector((mid.x * scale.x, mid.y * scale.y, mid.z * scale.z))
            collection('COL_Z1_models').objects.link(inst)
            # Unity (FlagDrillYardDressing.Z1.cs): the model's own origin in the game frame; Place turns it 180 + yaw
            # (front on +z), scale per axis as Unity's (x across, y up, z along)
            at = inst.location
            DRESS.append({'key': key, 'zone': ASSETS[key][0], 'model': ASSETS[key][1], 'place': ob.name,
                          'pos': [round(at.x, 4), round(at.z, 4), round(at.y, 4)],
                          'yaw': round((-math.degrees(yaw) + 180.0) % 360.0, 3),
                          'scale': [round(scale.x, 4), round(scale.z, 4), round(scale.y, 4)],
                          'mid': [round(mid.x, 3), round(mid.y, 3), round(mid.z, 3)]})
            ob.hide_render = True
            ob.hide_viewport = True
            n += 1
        report[key] = (os.path.basename(path), n, [round(v, 2) for v in size])
    with open(os.path.join(HERE, 'z1_unity_dressing.json'), 'w', encoding='utf-8') as f:
        json.dump({'frame': 'game (Unity Content): x east, y up, z north; yaw for FlagDrillYardDressing.Place',
                   'models': DRESS}, f, indent=1)
    for key, (path, n, size) in report.items():
        print('Z1 model %s: %s at %d places, model size %s (Blender x, y, z)' % (key, path, n, size))
    return report


# ---------------------------------------------------------------- previews (CPU only)

VIEWS = {   # game frame: eye, target, lens
    'overview': ((46.0, 52.0, -38.0), (0.0, 2.0, 46.0), 26),
    'gate': ((0.0, 1.7, -16.0), (0.0, 4.5, 8.0), 28),
    'parade': ((10.0, 4.0, 7.0), (-24.0, 2.5, 22.0), 22),
    'balcony': ((-27.0, 6.5, 11.0), (-35.6, 4.6, 18.0), 32),
    'fillers': ((0.0, 13.0, 14.0), (0.0, 2.5, 38.0), 16),
    'forest': ((0.0, 1.7, 31.0), (0.0, 4.5, 70.0), 22),
    'halyards': ((3.0, 3.2, 55.5), (-6.0, 0.8, 61.0), 22),
    'drums': ((30.0, 6.0, 31.0), (30.0, 2.8, 39.0), 26),         # the drum stand: four big drums, zone 3's drummers behind
}


def scene_setup(res, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    w, h = (int(v) for v in res.split('x'))
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new('WORLD_Z1')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = srgb('#bcd6f0')
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.8
    sc.world = world
    sun = bpy.data.lights.new('LGT_Z1_sun', 'SUN')
    sun.energy = 3.2
    sun.color = (1.0, .93, .84)        # a warm sun: the sheet's peach stone, not khaki
    sun.angle = math.radians(8)
    ob = bpy.data.objects.new('LGT_Z1_sun', sun)
    ob.rotation_euler = (math.radians(50), math.radians(10), math.radians(140))
    sc.collection.objects.link(ob)
    ground = bpy.data.meshes.new('SM_Z1_ground')
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=110.0, matrix=Matrix.Translation(B(0.0, -0.1, 45.0)))
    bm.to_mesh(ground)
    bm.free()
    ground.materials.append(material('ground'))
    sc.collection.objects.link(bpy.data.objects.new('SM_Z1_ground', ground))


def render(out, views):
    sc = bpy.context.scene
    os.makedirs(out, exist_ok=True)
    for v in views:
        eye, target, lens = VIEWS[v]
        cam = bpy.data.cameras.new('CAM_Z1_' + v)
        cam.lens = lens
        cam.clip_end = 500.0
        ob = bpy.data.objects.new('CAM_Z1_' + v, cam)
        sc.collection.objects.link(ob)
        ob.location = B(*eye)
        ob.rotation_euler = (B(*target) - B(*eye)).to_track_quat('-Z', 'Y').to_euler()
        sc.camera = ob
        sc.render.filepath = os.path.join(out, 'z1_%s.png' % v)
        bpy.ops.render.render(write_still=True)
        print('Z1 rendered', sc.render.filepath)


def main():
    opt = args()
    global SKIN
    SKIN = opt['skin'] == '1'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    barracks()
    parade()
    fillers()
    forest()
    S.finish(collection('COL_Z1_rules'))
    unity = [{'what': o['what'], 'name': o.name, 'pos': [round(o.location.x, 4), round(o.location.z, 4), round(o.location.y, 4)],
              'size': list(o['size_m']), 'facing': list(o['facing'])} for o in collection('COL_Z1_unity').objects]
    with open(os.path.join(HERE, 'z1_points.json'), 'w', encoding='utf-8') as f:
        json.dump({'frame': 'game: x east, y up, z north; yaw as Unity (+x toward -z), a stand-in\'s front is its -z side',
                   'seed': SEED, 'standins': POINTS, 'unity': unity}, f, indent=1)
    counts = {}
    for p in POINTS:
        counts[p['asset']] = counts.get(p['asset'], 0) + 1
    print('Z1 rules (%d):' % len(S.count), ', '.join('%s x%d' % kv for kv in sorted(S.count.items())))
    print('Z1 stand-ins (%d):' % len(POINTS), ', '.join('%s x%d' % kv for kv in sorted(counts.items())))
    print('Z1 Unity marks (%d):' % len(UNITY), ', '.join('%s x%d' % (k, UNITY.count(k)) for k in sorted(set(UNITY))))
    print('\n'.join(L.course_report()))
    if opt['models'] == '1':
        place_models()
    if opt['render'] == '1':
        scene_setup(opt['res'], int(opt['samples']))
        render(opt['out'], [v for v in opt['views'].split(',') if v])
    if opt['save'] == '1':
        os.makedirs(opt['out'], exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(opt['out'], 'z1_rules.blend'))


main()
