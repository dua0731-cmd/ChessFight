"""Flag drill yard, zone 2 rules: the net tower and its yard, the west colour gallery and the crossbar bridge, built from
z2_layout.py (the builder C#'s numbers).

Rules only measure, place and repeat. Every sculpted thing is an asset (Docs/PawnRush/ConceptArt/FlagDrillYardAssets/
Z2_tower_gallery_bridge/NOTES.md, DECISIONS.md): its place gets a pink stand-in box named after the asset
(Z2_A01_crossbar_deck.b1, ...), the size the asset must have; the chosen 3D model replaces it when it exists. Zone 2 uses
three other zones' models (DECISIONS.md, R1085): the guard Z3_A01, the stone balustrade Z3_A06 + post Z3_A07, the drill
instructor Z1_A15 (for Z2_A10) and the hoister Z1_A14 (the crossbar hoisters). Colliders the game judges keep the C#'s
sizes (wire boxes in COL_Z2_judgment, not rendered). Cloth, light and motion are Unity code: only marked (COL_Z2_unity).

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python z2_rules.py --
        [--out <dir>] [--views overview,tower,gallery,bridge,store,ladder] [--res 960x540] [--samples 24]
        [--render 1] [--save 0] [--models 1]

--models 1 (default): a stand-in whose asset has a model folder ArtSource/PawnRush/FlagDrillYard/Models/<zone>/<asset>/
with an .fbx is hidden and the model instanced there (COL_Z2_models). The folder's <asset>.json says how it is fitted
("turn": degrees about up as Unity, "fit": "height" | "axes" | "run" | "none", "lift": metres, "flip_x": mirror). This script's
FIT table wins for the shared models (a balustrade bay is stretched along its run here, whatever zone 3 does).

No GPU: renders with Cycles on the CPU (the local 3D kit owns the graphics card). Writes z2_points.json (every stand-in:
asset, name, game-frame position, yaw, size) beside this file. The game's frame (x east, y up, z north) becomes
Blender's (x, z, y). Seeded, so the same numbers give the same scene.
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
import z2_layout as L  # noqa: E402

SEED = 1212

MATS = {   # the builder's palette (FlagDrillYardBuilder materials) and the concept sheet's
    'stone': ('#cfc4ae', 0.8), 'walk': ('#c2b79f', 0.85), 'sand': ('#d9c08e', 0.95), 'wood': ('#9b6b3e', 0.75),
    'plank': ('#b98a52', 0.75), 'rope': ('#b8925a', 0.9), 'mesh': ('#5a4632', 0.9), 'iron': ('#3f4248', 0.5),
    'gold': ('#c9972e', 0.45), 'shadow': ('#24201d', 0.9), 'netbed': ('#8d7350', 0.9), 'ground': ('#a9b98a', 0.95),
    'mast': ('#5b3b22', 0.7), 'standin': ('#e05aa8', 0.6),
}

# Skins from the concept sheets (peer request 12-12, as zone 1): the stone walls in zone 1's wall + plinth tiles (the same
# stone in every zone, R01; Models/Z1/_build, wall_from_sheet.py), the net tower's planked sides in z2_textures.py's plank
# tile (cut from ref2_FDX_06). Flat boxes with metre UVs - cheap in the game too. A missing tile falls back to flat colour.
Z1_BUILD = os.path.normpath(os.path.join(HERE, '..', '..', 'Models', 'Z1', '_build'))
SKINS = {}      # key -> (albedo, normal, tile w m, tile h m)
try:
    with open(os.path.join(Z1_BUILD, 'wall_tiles.json'), encoding='utf-8') as _f:
        _t = json.load(_f)
    for _k in ('wall', 'wallbase'):
        SKINS[_k] = (os.path.join(Z1_BUILD, 'textures', 'fdy_z1_%s.png' % _k), os.path.join(Z1_BUILD, 'textures', 'fdy_z1_%s_n.png' % _k)) + tuple(_t[_k])
    with open(os.path.join(HERE, 'textures', 'plank_tile.json'), encoding='utf-8') as _f:
        SKINS['plank'] = (os.path.join(HERE, 'textures', 'fdy_z2_plank.png'), os.path.join(HERE, 'textures', 'fdy_z2_plank_n.png')) + tuple(json.load(_f)['plank'])
except OSError as _e:
    print('Z2 skins: %s - flat colours where a tile is missing' % _e)
PLINTH = SKINS['wallbase'][3] if 'wallbase' in SKINS else 0.0
MATS.update({'wall': ('#e6c9b0', 0.7), 'wallbase': ('#e6c9b0', 0.7), 'plank': ('#b98a52', 0.75)})

# Every asset placed here: key -> its picture's name. Z2's own eight and the shared ones (DECISIONS.md).
ASSETS = {
    'Z2_A01': 'crossbar_deck', 'Z2_A02': 'bridge_ladder', 'Z2_A03': 'timber_rail', 'Z2_A05': 'colour_room',
    'Z2_A06': 'colour_store_house', 'Z2_A08': 'colour_bearer', 'Z2_A09': 'recruit_climbing', 'Z2_A11': 'recruit_bench',
    'Z3_A01': 'royal_guard', 'Z3_A06': 'balustrade_bay', 'Z3_A07': 'balustrade_post',
    'Z1_A14': 'hoister', 'Z1_A15': 'drill_instructor',
}
# How a model meets its stand-in, for the ones this zone fits its own way (else the model folder's json, else 'height').
#   height: uniform, to the stand-in's height.  axes: each axis to the stand-in's box.  run: along own x to the box's
#   length, the rest uniform by height (a rail or balustrade bay stretched to its run's even split).
#   none: as made (real size, its own origin on the stand-in's anchor): the Blender-made pieces built to the C#'s numbers.
FIT = {'Z3_A06': 'run'}


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opt = {'out': os.path.join(HERE, 'preview'), 'views': 'overview,tower,gallery,bridge,store,ladder', 'res': '960x540',
           'samples': '24', 'render': '1', 'save': '0', 'models': '1'}
    for i in range(0, len(a) - 1, 2):
        opt[a[i].lstrip('-')] = a[i + 1]
    return opt


def B(x, y, z):
    """A point of the game's frame in Blender's."""
    return Vector((x, z, y))


def srgb(hexcol):
    h = hexcol.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c) + (1.0,)


def material(key):
    name = 'MAT_Z2_' + key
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
    if key in SKINS:
        nt = m.node_tree
        node = nt.nodes.new('ShaderNodeTexImage')
        node.image = bpy.data.images.load(SKINS[key][0], check_existing=True)
        nt.links.new(node.outputs['Color'], bsdf.inputs['Base Color'])
        nrm = nt.nodes.new('ShaderNodeTexImage')
        nrm.image = bpy.data.images.load(SKINS[key][1], check_existing=True)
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
    """A box into bm: centre (Blender) and size in the game frame (w along x, h along y, d along z), optionally turned."""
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
        """An axis-aligned box. A stone box is skinned in the wall tile, and standing on the ground gets the plinth
        course at its foot (as zone 1)."""
        x0, x1, y0, y1, z0, z1 = min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1)
        if key == 'stone' and 'wall' in SKINS:
            if y0 < 0.05 and y1 - y0 > PLINTH + 0.3 and 'wallbase' in SKINS:
                cube(self.of('wallbase'), B((x0 + x1) / 2, y0 + PLINTH / 2, (z0 + z1) / 2), (x1 - x0, PLINTH, z1 - z0))
                y0 = y0 + PLINTH
            key = 'wall'
        cube(self.of(key), B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0))
        self.tally(rule)

    def slab(self, key, x0, x1, z0, z1, top, thick, along='z', rule=None):
        """A slab whose top runs from top[0] to top[1] along x or z (a ramp), `thick` deep under its top."""
        if key == 'stone' and 'wall' in SKINS:
            key = 'wall'
        bm = self.of(key)
        corners = [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]

        def ty(x, z):
            t = (z - z0) / (z1 - z0) if along == 'z' else (x - x0) / (x1 - x0)
            return top[0] + (top[1] - top[0]) * t
        lo = [bm.verts.new(B(x, ty(x, z) - thick, z)) for x, z in corners]
        hi = [bm.verts.new(B(x, ty(x, z), z)) for x, z in corners]
        bm.faces.new(lo[::-1])
        bm.faces.new(hi)
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
        self.tally(rule)

    def cyl(self, key, cx, cz, r, y0, y1, seg=24, rule=None):
        m = Matrix.Translation(B(cx, (y0 + y1) / 2, cz))
        bmesh.ops.create_cone(self.of(key), cap_ends=True, segments=seg, radius1=r, radius2=r, depth=y1 - y0, matrix=m)
        self.tally(rule)

    def rod(self, key, p, q, thick, rule=None):
        a, b = B(*p), B(*q)
        d = b - a
        rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        m = Matrix.Translation((a + b) / 2) @ rot @ Matrix.Diagonal((thick, thick, d.length, 1.0))
        bmesh.ops.create_cube(self.of(key), size=1.0, matrix=m)
        self.tally(rule)

    def finish(self, col):
        for key, bm in self.bm.items():
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if key in SKINS:
                self.metre_uvs(bm, key)
            me = bpy.data.meshes.new('SM_Z2_rules_' + key)
            bm.to_mesh(me)
            bm.free()
            me.materials.append(material(key))
            col.objects.link(bpy.data.objects.new('SM_Z2_rules_' + key, me))


def _metre_uvs(self, bm, key):
    """UVs in metres over one tile: u along each side, v up from the ground (the wall's courses start over the plinth)."""
    tw, th = SKINS[key][2], SKINS[key][3]
    v0 = PLINTH if key == 'wall' else 0.0
    uv = bm.loops.layers.uv.verify()
    bm.normal_update()
    for f in bm.faces:
        n = f.normal
        for lp in f.loops:
            c = lp.vert.co          # Blender frame: x, y (= game z), z (= up)
            if abs(n.z) > .5:
                lp[uv].uv = (c.x / tw, c.y / tw)
            elif abs(n.x) >= abs(n.y):
                lp[uv].uv = (c.y * (1 if n.x > 0 else -1) / tw, (c.z - v0) / th)
            else:
                lp[uv].uv = (c.x * (-1 if n.y > 0 else 1) / tw, (c.z - v0) / th)


Structure.metre_uvs = _metre_uvs
S = Structure()
POINTS = []
INDEX = {}
UNITY = []


def standin(asset, anchor, size, yaw=0.0, pitch=0.0, tag=None, judged=False, note=None):
    """The place of one asset: a pink box `size` (w along its own x, h, d along its own z) standing on `anchor` (game frame,
    the bottom centre), turned `yaw` degrees about up as Unity turns it (+x toward -z; the asset's front is its own -z),
    then `pitch` degrees about its own z (a bay on a slope: + lifts its own +x end)."""
    INDEX[asset] = INDEX.get(asset, 0) + 1
    name = '%s_%s.%s' % (asset, ASSETS[asset], tag or '%03d' % INDEX[asset])
    w, h, d = size
    bm = bmesh.new()
    cube(bm, Vector((0.0, 0.0, h / 2)), size)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material('standin'))
    ob = bpy.data.objects.new(name, me)
    ob.location = B(*anchor)
    ob.rotation_euler = (0.0, -math.radians(pitch), -math.radians(yaw))
    collection('COL_Z2_standins').objects.link(ob)
    ob['asset'] = asset
    ob['size_m'] = list(size)
    ob['judged'] = judged
    POINTS.append({'asset': '%s_%s' % (asset, ASSETS[asset]), 'name': name, 'pos': [round(v, 4) for v in anchor], 'yaw': yaw,
                   'pitch': round(pitch, 3), 'size': [round(v, 4) for v in size], 'judged': judged, **({'note': note} if note else {})})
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
    collection('COL_Z2_judgment').objects.link(ob)


def unity_mark(kind, at, size, facing):
    ob = bpy.data.objects.new('UNITY_%s.%03d' % (kind, len(UNITY) + 1), None)
    ob.empty_display_type = 'SINGLE_ARROW'
    ob.empty_display_size = max(size)
    ob.location = B(*at)
    ob['what'] = kind
    ob['size_m'] = list(size)
    ob['facing'] = list(facing)
    collection('COL_Z2_unity').objects.link(ob)
    UNITY.append(kind)


def run(asset, a, b, base, depth, height, front, rule, post=None, tag=''):
    """Bays of `asset` from a to b ((x, z) points on a straight line along x or z), each standing on base(x, z), split evenly
    into ~L.BAY lengths (R04 / R05). `front` = the yaw that turns the bays' own -z face outward. Balustrade runs (post set)
    get a post at both ends and every L.POST_EVERY bays."""
    (ax, az), (bx, bz) = a, b
    length = math.hypot(bx - ax, bz - az)
    if length < 0.3:
        return
    n = max(1, round(length / L.BAY))
    ux, uz = (bx - ax) / length, (bz - az) / length
    # the yaw's own +x in the game frame is (cos, -sin); pitch lifts that end
    ox, oz = math.cos(math.radians(front)), -math.sin(math.radians(front))
    sgn = 1.0 if ox * ux + oz * uz > 0 else -1.0
    seg = length / n
    for i in range(n):
        c0, c1 = i * seg, (i + 1) * seg
        p0, p1 = (ax + ux * c0, az + uz * c0), (ax + ux * c1, az + uz * c1)
        mx, mz = (p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2
        rise = sgn * (base(*p1) - base(*p0))
        pitch = math.degrees(math.atan2(rise, seg))
        standin(asset, (mx, base(mx, mz), mz), (seg, height, depth), front, pitch=pitch, tag='%s%d' % (tag, i + 1),
                note='bay %.2f m of a %.2f m run' % (seg, length))
        S.tally(rule)
    if post:
        for i in range(n + 1):
            if i in (0, n) or i % L.POST_EVERY == 0:
                c = i * seg
                px, pz = ax + ux * c, az + uz * c
                standin(post, (px, base(px, pz), pz), (0.45, 1.55, 0.45), front, tag='%sp%d' % (tag, i))


# ---------------------------------------------------------------- beat 3: the tower yard and the net tower

def tower_yard():
    S.box('sand', L.YARD_X0, L.YARD_X1, -0.3, 0.0, L.FOREST_Z1, L.YARD_Z1, rule='R06 floors')
    S.box('stone', L.YARD_X0 - L.WALL, L.YARD_X0, 0.0, L.PARAPET, L.TOWER_Z1, L.YARD_Z1, rule='R01 stone walls')
    (cx, cy, cz), (w, h, d) = L.BENCH
    standin('Z2_A11', (cx, 0.0, cz), (w, h, d), 0.0, tag='bench', note='the waiting recruits sit facing south')
    # the drill sergeant beside the bench and the net instructor at the tower's foot: the one instructor model (Z1_A15)
    standin('Z1_A15', L.SERGEANT, (0.7, 2.4, 0.5), -90.0, tag='sergeant', note='Z2_A10 -> Z1_A15 (DECISIONS.md); faces the bench')
    standin('Z1_A15', L.NET_INSTRUCTOR, (0.7, 2.4, 0.5), 90.0, tag='net', note='Z2_A10 -> Z1_A15; faces the nets (west)')


def net_tower():
    rule = 'R02 tower plank sides'
    side = 'plank' if 'plank' in SKINS else 'wood'      # R02: the plank tile carries the iron band every 1.4 m
    S.box(side, L.TOWER_MID_X, L.TOWER_X1, 0.0, L.NET_Y1 - 0.05, L.TOWER_Z0, L.TOWER_Z1, rule=rule)
    S.box(side, L.TOWER_X0, L.TOWER_MID_X, 0.0, L.NET_Y2 - 0.05, L.TOWER_Z0, L.TOWER_Z1, rule=rule)
    S.box('wood', L.TOWER_MID_X, L.TOWER_X1, L.NET_Y1 - 0.05, L.NET_Y1, L.TOWER_Z0, L.TOWER_Z1, rule='R06 floors')
    S.box('wood', L.TOWER_X0, L.TOWER_MID_X, L.NET_Y2 - 0.05, L.NET_Y2, L.TOWER_Z0, L.TOWER_Z1, rule='R06 floors')
    if side == 'wood':
        for y in range(1, 6):
            yy = y * 1.4
            if yy < L.NET_Y1:
                S.box('iron', L.TOWER_X1, L.TOWER_X1 + 0.03, yy - 0.06, yy + 0.06, L.TOWER_Z0, L.NET_Z0, rule=rule)
                S.box('iron', L.TOWER_X1, L.TOWER_X1 + 0.03, yy - 0.06, yy + 0.06, L.NET_Z1, L.TOWER_Z1, rule=rule)
            for z in (L.TOWER_Z0 - 0.03, L.TOWER_Z1):
                S.box('iron', L.TOWER_X0, L.TOWER_X1 if yy < L.NET_Y1 else L.TOWER_MID_X, yy - 0.06, yy + 0.06, z, z + 0.03, rule=rule)
    net_face(L.TOWER_X1, 0.0, L.NET_Y1, 1)
    net_face(L.TOWER_MID_X, L.NET_Y1, L.NET_Y2, 2)
    # R04 the landings' timber rails (A03 bays), 1.2 high, inside the C#'s 0.2 rail boxes
    lo, up, half = (lambda x, z: L.NET_Y1), (lambda x, z: L.NET_Y2), L.RAIL / 2
    r = 'R04 timber rails'
    run('Z2_A03', (L.TOWER_MID_X, L.TOWER_Z0 + half), (L.TOWER_X1, L.TOWER_Z0 + half), lo, L.RAIL, L.PARAPET, 0.0, r, tag='loS')
    run('Z2_A03', (L.TOWER_MID_X, L.TOWER_Z1 - half), (L.TOWER_X1, L.TOWER_Z1 - half), lo, L.RAIL, L.PARAPET, 180.0, r, tag='loN')
    run('Z2_A03', (L.TOWER_X1 - half, L.TOWER_Z0), (L.TOWER_X1 - half, L.NET_Z0), lo, L.RAIL, L.PARAPET, -90.0, r, tag='loES')
    run('Z2_A03', (L.TOWER_X1 - half, L.NET_Z1), (L.TOWER_X1 - half, L.TOWER_Z1), lo, L.RAIL, L.PARAPET, -90.0, r, tag='loEN')
    run('Z2_A03', (L.TOWER_X0 + half, L.TOWER_Z0), (L.TOWER_X0 + half, L.TOWER_Z1), up, L.RAIL, L.PARAPET, 90.0, r, tag='upW')
    run('Z2_A03', (L.TOWER_X0, L.TOWER_Z1 - half), (L.TOWER_MID_X, L.TOWER_Z1 - half), up, L.RAIL, L.PARAPET, 180.0, r, tag='upN')
    run('Z2_A03', (L.TOWER_MID_X - half, L.TOWER_Z0), (L.TOWER_MID_X - half, L.NET_Z0), up, L.RAIL, L.PARAPET, -90.0, r, tag='upES')
    run('Z2_A03', (L.TOWER_MID_X - half, L.NET_Z1), (L.TOWER_MID_X - half, L.TOWER_Z1), up, L.RAIL, L.PARAPET, -90.0, r, tag='upEN')
    run('Z2_A03', (L.TOWER_X0, L.TOWER_Z0 + half), (L.WEST_X0, L.TOWER_Z0 + half), up, L.RAIL, L.PARAPET, 0.0, r, tag='upS')
    for x0, x1, y, z0, z1 in ((L.TOWER_MID_X, L.TOWER_X1, L.NET_Y1, L.TOWER_Z0, L.TOWER_Z0 + L.RAIL),
                              (L.TOWER_X0, L.TOWER_X0 + L.RAIL, L.NET_Y2, L.TOWER_Z0, L.TOWER_Z1)):
        judgment('tower_rail_%g_%g' % (x0, z0), x0, x1, y, y + L.PARAPET, z0, z1)
    # A05 the colour room on the upper landing's back, door south; R11 its gold plate
    x0, x1, z0, z1, h = L.COLOUR_ROOM
    standin('Z2_A05', ((x0 + x1) / 2, L.NET_Y2, (z0 + z1) / 2), (x1 - x0, h, z1 - z0), 0.0, tag='room', judged=True,
            note='door 1.6 x 2.4 on the south face, its centre x %.1f' % L.COLOUR_ROOM_DOOR_X)
    judgment('colour_room', x0, x1, L.NET_Y2, L.NET_Y2 + h, z0, z1)
    unity_mark('flag', (-25.15, L.NET_Y2 + h + 1.5, 101.6), (1.2, 0.8), (1, 0, 0))
    # the ramp up to the gallery's walk (8.4 -> 9) and its east rail (A03 bays on the slope)
    S.slab('plank', L.WALK_X0, L.TOWER_RAMP_X1, L.TOWER_Z0, L.TOWER_RAMP_Z, (L.GAL_NY, L.NET_Y2), 0.3, 'z', rule='R06 floors')
    ramp_y = (lambda x, z: L.GAL_NY + (z - L.TOWER_Z0) / (L.TOWER_RAMP_Z - L.TOWER_Z0) * (L.NET_Y2 - L.GAL_NY))
    run('Z2_A03', (L.TOWER_RAMP_X1 + 0.1, L.TOWER_Z0), (L.TOWER_RAMP_X1 + 0.1, L.TOWER_RAMP_Z), ramp_y, L.RAIL, L.PARAPET, -90.0, r, tag='ramp')
    # A09 the squads on the nets: three recruits a column, SQUAD_OUT off the face, facing the net (west). They climb on
    # the clock (RecruitNets); this snapshot shows them at three heights to read the pose
    w = (L.NET_Z1 - L.NET_Z0) / L.NET_COLS
    for net, (fx, fy) in enumerate(((L.TOWER_X1, 0.0), (L.TOWER_MID_X, L.NET_Y1))):
        for col in range(L.NET_COLS):
            zc = L.NET_Z0 + (col + 0.5) * w
            climb = (0.0, 1.0, 2.0)[col]
            for j in (-1, 0, 1):
                standin('Z2_A09', (fx + L.SQUAD_OUT, fy + climb, zc + j * L.SQUAD_STEP), (0.7, 1.7, 0.5), 90.0,
                        tag='n%dc%d_%d' % (net + 1, col + 1, j + 2), note='snapshot height +%.1f (the clock moves them)' % climb)
            S.tally('R12 net squads')


def net_face(x, foot, top, n):
    """R03 a net on a landing's east face: the collider as it is, the mesh as thin cords (texture in Unity), two column
    ropes and the top beam."""
    judgment('net_%d' % n, x - 0.2, x + 0.05, foot, top, L.NET_Z0, L.NET_Z1)
    rule = 'R03 nets'
    y = foot + 0.5
    while y < top:
        S.box('mesh', x + 0.055, x + 0.075, y - 0.02, y + 0.02, L.NET_Z0, L.NET_Z1, rule=rule)
        y += 0.6
    z = L.NET_Z0 + 0.3
    while z < L.NET_Z1:
        S.box('mesh', x + 0.055, x + 0.075, foot, top, z - 0.02, z + 0.02, rule=rule)
        z += 0.6
    w = (L.NET_Z1 - L.NET_Z0) / L.NET_COLS
    for c in range(1, L.NET_COLS):
        S.cyl('rope', x + 0.1, L.NET_Z0 + c * w, 0.07, foot, top, seg=12, rule=rule)
    S.box('wood', x - 0.25, x + 0.05, top, top + 0.2, L.NET_Z0 - 0.2, L.NET_Z1 + 0.2, rule=rule)


# ---------------------------------------------------------------- beat 4: the west gallery and the colour march

def west_gallery():
    # R01 the stone body under the walk (its top follows the walk), R06 the walk
    S.slab('stone', L.WEST_X0, L.WEST_X1, 50.0, L.GALLERY_IN, (L.GAL_SY - 0.1, L.GAL_NY - 0.1), L.GAL_SY, 'z', rule='R01 stone walls')
    S.box('stone', L.WEST_X0, L.WEST_X1, 0.0, L.GAL_SY - 0.1, L.STORE_Z1, 50.0, rule='R01 stone walls')
    S.slab('walk', L.WALK_X0, L.WALK_X1, 50.0, L.GALLERY_IN, (L.GAL_SY, L.GAL_NY), 0.1, 'z', rule='R06 floors')
    S.box('walk', L.WALK_X0, L.WALK_X1, L.GAL_SY - 0.1, L.GAL_SY, L.STORE_Z1, 50.0, rule='R06 floors')
    # R05 the parapets: zone 3's balustrade (Z3_A06 bays + Z3_A07 posts), west whole length, east open at the bridge's mouth
    walk = (lambda x, z: L.gal_y(z))
    r = 'R05 stone balustrade'
    run('Z3_A06', (L.WEST_X0 + L.RAIL / 2, L.STORE_Z1), (L.WEST_X0 + L.RAIL / 2, L.GALLERY_IN), walk, L.RAIL, L.PARAPET, 90.0, r,
        post='Z3_A07', tag='galW')
    run('Z3_A06', (L.WEST_X1 - L.RAIL / 2, L.BRIDGE_Z1), (L.WEST_X1 - L.RAIL / 2, L.GALLERY_IN), walk, L.RAIL, L.PARAPET, -90.0, r,
        post='Z3_A07', tag='galE')
    run('Z3_A06', (L.TOWER_RAMP_X1 + 0.2, L.GALLERY_IN - L.RAIL / 2), (L.WEST_X1, L.GALLERY_IN - L.RAIL / 2), walk, L.RAIL, L.PARAPET,
        180.0, r, post='Z3_A07', tag='galN')
    judgment('gallery_parapet_W', L.WEST_X0, L.WEST_X0 + L.RAIL, L.GAL_SY - 0.2, L.GAL_SY + L.PARAPET, L.STORE_Z1, 50.0)
    # R09 the guard rows: zone 3's guard (Z3_A01) on every judged body, facing north (the way the runner comes)
    edges = L.guard_edges()
    for r_i, z in enumerate(L.GUARD_ROWS_Z):
        y = L.gal_y(z)
        for i in range(L.GUARDS_A_ROW):
            x0, x1 = edges[i], edges[i + 1]
            gap = i in (2, 3)
            standin('Z3_A01', ((x0 + x1) / 2, y, z), (x1 - x0 - (0.02 if gap else 0.0), L.GUARD_H, 0.6), 180.0,
                    tag='r%dg%d' % (r_i + 1, i + 1), judged=True, note='steps aside %.1f m (RowGuard)' % (L.GUARD_GAP / 2) if gap else None)
            judgment('guard_r%d_%d' % (r_i + 1, i + 1), x0, x1, y, y + L.GUARD_H, z - 0.3, z + 0.3)
        S.tally('R09 guard rows')
    # A08 one colour party between rows 2 and 3 (they come round the clock): the bearer ahead, two escorts (Z3_A01) behind
    pz = 80.0
    py = L.gal_y(pz)
    standin('Z2_A08', (L.COLOUR_X, py, pz - 0.6), (1.0, 3.8, 0.6), 0.0, tag='party', note='marches south; its gold pole at own x +0.3')
    for s in (-1.0, 1.0):
        standin('Z3_A01', (L.COLOUR_X + s * 0.75, py, pz + 0.6), (0.6, L.GUARD_H, 0.5), 0.0, tag='escort%s' % ('W' if s < 0 else 'E'))
    unity_mark('colours', (L.COLOUR_X + 0.3, py + 3.15, pz + 0.2), (1.6, 1.1), (1, 0, 0))
    # the banners on the gallery's outer (east) wall: cloth, Unity code
    for z in L.BANNERS_Z:
        unity_mark('banner', (L.WEST_X1 + 0.03, L.gal_y(z) - 3.0, z), (1.6, 4.0), (1, 0, 0))
    # the colour store's body under the walk (R01), its house over the walk (A06, door north) and R11 the gold plate
    S.box('stone', L.WEST_X0, L.WEST_X1, 0.0, L.GAL_SY, L.WEST_Z0, L.STORE_Z1, rule='R01 stone walls')
    standin('Z2_A06', ((L.WEST_X0 + L.WEST_X1) / 2, L.GAL_SY, (L.WEST_Z0 + L.STORE_Z1) / 2),
            (L.WEST_X1 - L.WEST_X0, L.STORE_H_OVER, L.STORE_Z1 - L.WEST_Z0), 180.0, tag='store', judged=True,
            note='door 2.6 x 2.6 on the north face at x %.0f' % L.COLOUR_X)
    judgment('colour_store', L.WEST_X0, L.WEST_X1, 0.0, L.GAL_SY + L.STORE_H_OVER, L.WEST_Z0, L.STORE_Z1)


# ---------------------------------------------------------------- beat 5: the crossbar bridge and the safety nets

def bridge():
    deck = (lambda x, z: L.BRIDGE_Y)
    for x0, x1 in zip(L.FIXED_X0, L.FIXED_X1):
        S.box('walk', x0, x1, L.BRIDGE_Y - L.DECK_T, L.BRIDGE_Y, L.BRIDGE_Z0, L.BRIDGE_Z1, rule='R07 fixed deck')
        for z in (L.BRIDGE_Z0 + 0.5, L.BRIDGE_Z1 - 0.5):   # R07 the beams under it
            S.box('wood', x0, x1, L.BRIDGE_Y - L.DECK_T - 0.3, L.BRIDGE_Y - L.DECK_T, z - 0.15, z + 0.15, rule='R07 fixed deck')
        judgment('fixed_deck_%g' % x0, x0, x1, L.BRIDGE_Y - L.DECK_T, L.BRIDGE_Y, L.BRIDGE_Z0, L.BRIDGE_Z1)
        # R05 balustrade both sides, open 1 m where each ladder tops out
        for z, front, side in ((L.BRIDGE_Z0 + L.RAIL / 2, 0.0, 'S'), (L.BRIDGE_Z1 - L.RAIL / 2, 180.0, 'N')):
            frm = x0
            k = 0
            for lx in L.LADDER_X:
                if x0 < lx < x1:
                    run('Z3_A06', (frm, z), (lx - 0.5, z), deck, L.RAIL, L.PARAPET, front, 'R05 stone balustrade', post='Z3_A07',
                        tag='br%g%s%d_' % (x0, side, k))
                    frm, k = lx + 0.5, k + 1
            run('Z3_A06', (frm, z), (x1, z), deck, L.RAIL, L.PARAPET, front, 'R05 stone balustrade', post='Z3_A07',
                tag='br%g%s%d_' % (x0, side, k))
    S.slab('walk', L.GAL_RAMP_X, -L.BRIDGE_X, L.BRIDGE_Z0, L.BRIDGE_Z1, (L.GAL_SY, L.BRIDGE_Y), 0.5, 'x', rule='R06 floors')
    # A01 the crossbars: the deck round each mast, 4 x 0.4 x 4 under the deck line, the iron band 0.5 high round the hole
    for i, (x0, x1) in enumerate(zip(L.BAR_X0, L.BAR_X1)):
        mast = (x0 + x1) / 2
        standin('Z2_A01', (mast, L.BRIDGE_Y - 0.4, L.BRIDGE_MAST_Z), (x1 - x0, 0.4, L.BRIDGE_Z1 - L.BRIDGE_Z0), 0.0, tag='b%d' % (i + 1),
                judged=True, note='top = deck line 10.5; hole 0.8 for the mast; cants %g deg about x (CantingBar)' % L.CANT)
        judgment('crossbar_%d' % (i + 1), x0, x1, L.BRIDGE_Y - 0.4, L.BRIDGE_Y, L.BRIDGE_Z0, L.BRIDGE_Z1)
        # zone 1's mast through it (context, not this zone's asset) and the hoisters below (Z1_A14) with their lines (R10)
        S.cyl('mast', mast, L.BRIDGE_MAST_Z, L.MAST_R, 0.0, L.MAST_H, rule='(zone 1 mast, context)')
        hw = (L.BRIDGE_Z1 - L.BRIDGE_Z0) / 2
        for s in (-1.0, 1.0):
            foot_z = L.BRIDGE_MAST_Z + s * (hw + L.HOISTER_OUT)
            standin('Z1_A14', (mast + 0.6, 0.0, foot_z), (0.7, 2.3, 0.5), 180.0 if s < 0 else 0.0, tag='b%d%s' % (i + 1, 'S' if s < 0 else 'N'),
                    note='crossbar hoister; the hoister model (Z1_A14) for Z2_A10\'s hoisters')
            S.rod('rope', (mast, L.BRIDGE_Y - 0.4, L.BRIDGE_MAST_Z + s * hw), (mast + 0.6, 1.3, foot_z), 0.05, rule='R10 hoist lines')
    # the safety nets (R08), their timber rims and split walls (A03 bays), the ladders (A02)
    for s in (-1.0, 1.0):
        z0, z1 = (L.BRIDGE_Z0 - L.NET_OUT, L.BRIDGE_Z0) if s < 0 else (L.BRIDGE_Z1, L.BRIDGE_Z1 + L.NET_OUT)
        side = 'S' if s < 0 else 'N'
        S.box('netbed', -L.BRIDGE_X, L.BRIDGE_X, L.SAFETY_Y - 0.3, L.SAFETY_Y - 0.02, z0, z1, rule='R08 safety nets')
        z = z0 + 0.4
        while z < z1:
            S.box('mesh', -L.BRIDGE_X, L.BRIDGE_X, L.SAFETY_Y - 0.02, L.SAFETY_Y, z - 0.02, z + 0.02, rule='R08 safety nets')
            z += 0.6
        x = -L.BRIDGE_X + 0.4
        while x < L.BRIDGE_X:
            S.box('mesh', x - 0.02, x + 0.02, L.SAFETY_Y - 0.02, L.SAFETY_Y, z0, z1, rule='R08 safety nets')
            x += 0.6
        judgment('safety_net_' + side, -L.BRIDGE_X, L.BRIDGE_X, L.SAFETY_Y - 0.3, L.SAFETY_Y, z0, z1)
        net = (lambda x, z: L.SAFETY_Y)
        r = 'R04 timber rails'
        outer = z0 + L.RAIL / 2 if s < 0 else z1 - L.RAIL / 2
        run('Z2_A03', (-L.BRIDGE_X - L.RAIL, outer), (L.BRIDGE_X + L.RAIL, outer), net, L.RAIL, L.PARAPET, 0.0 if s < 0 else 180.0, r,
            tag='rim%s_' % side)
        run('Z2_A03', (-L.BRIDGE_X - L.RAIL / 2, z0), (-L.BRIDGE_X - L.RAIL / 2, z1), net, L.RAIL, L.PARAPET, 90.0, r, tag='rimW%s_' % side)
        run('Z2_A03', (L.BRIDGE_X + L.RAIL / 2, z0), (L.BRIDGE_X + L.RAIL / 2, z1), net, L.RAIL, L.PARAPET, -90.0, r, tag='rimE%s_' % side)
        for sx in L.NET_SPLIT_X:
            run('Z2_A03', (sx, z0), (sx, z1), net, L.RAIL, L.PARAPET, 90.0, r, tag='split%g%s_' % (sx, side))
        for lx in L.LADDER_X:
            f0, f1 = (L.BRIDGE_Z0 - 0.05, L.BRIDGE_Z0 + 0.2) if s < 0 else (L.BRIDGE_Z1 - 0.2, L.BRIDGE_Z1 + 0.05)
            standin('Z2_A02', (lx, L.SAFETY_Y, (f0 + f1) / 2), (1.0, L.BRIDGE_Y - L.SAFETY_Y, f1 - f0), 0.0 if s < 0 else 180.0,
                    tag='x%g%s' % (lx, side), judged=True, note='climbed (5 cm proud of the deck side)')
            judgment('ladder_%g%s' % (lx, side), lx - 0.5, lx + 0.5, L.SAFETY_Y, L.BRIDGE_Y, f0, f1)


# ---------------------------------------------------------------- the 3D models in place of the stand-ins

MODELS = os.path.normpath(os.path.join(HERE, '..', '..', 'Models'))


def model_folder(asset):
    zone = asset.split('_')[0]
    return os.path.join(MODELS, zone, '%s_%s' % (asset, ASSETS[asset]))


def model_file(asset):
    folder = model_folder(asset)
    if not os.path.isdir(folder):
        return None
    # the still model, not the rig tool's skinned copy (<name>_rigged.fbx, Rig/fdy_rig.py) beside it
    fbx = sorted(f for f in os.listdir(folder) if f.lower().endswith('.fbx') and not f.lower().endswith('_rigged.fbx'))
    return os.path.join(folder, fbx[0]) if fbx else None


def model_fix(asset):
    path = os.path.join(model_folder(asset), '%s_%s.json' % (asset, ASSETS[asset]))
    fix = {}
    if os.path.isfile(path):
        with open(path, encoding='utf-8') as f:
            fix = json.load(f)
    if asset in FIT:
        fix['fit'] = FIT[asset]
    return fix


def load_model(asset, path):
    """Import an FBX into a collection kept out of the scene (instanced at every place); its bounds (Blender frame).
    The collection's instance offset is the bounds' bottom centre, so an instance stands on its location."""
    lib = bpy.data.collections.new('LIB_Z2_' + asset)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        lib.objects.link(o)
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in new if o.type == 'MESH' for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    lib.instance_offset = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    return lib, lo, hi


def place_models():
    """Every stand-in whose asset has a model gets that model (an instance), fitted as its json / FIT says."""
    report = {}
    for asset in sorted(ASSETS):
        path = model_file(asset)
        if not path:
            continue
        fix = model_fix(asset)
        lib, lo, hi = load_model(asset, path)
        if fix.get('fit') == 'none':
            lib.instance_offset = Vector((0.0, 0.0, 0.0))     # the model's own origin stands on the anchor
        ex, ey, ez = hi - lo                     # model x, depth (Blender y), height
        turn = fix.get('turn', 0.0) % 360.0
        if round(turn) % 180 == 90:             # a quarter turn puts the model's depth along the stand-in's own x
            ex, ey = ey, ex
        fit = fix.get('fit', 'height')
        n = 0
        for ob in list(collection('COL_Z2_standins').objects):
            if ob.get('asset') != asset:
                continue
            w, h, d = ob['size_m']
            k = h / ez
            if fit == 'none':
                sx, sy, sz = 1.0, 1.0, 1.0
            elif fit == 'axes':
                sx, sy, sz = w / ex, d / ey, k
            elif fit == 'run':
                sx, sy, sz = w / ex, k, k
            else:
                sx, sy, sz = k, k, k
            if round(turn) % 180 == 90:
                sx, sy = sy, sx
            if fix.get('flip_x'):
                sx = -sx
            inst = bpy.data.objects.new('MDL_' + ob.name, None)
            inst.instance_type = 'COLLECTION'
            inst.instance_collection = lib
            inst.location = ob.location + Vector((0.0, 0.0, fix.get('lift', 0.0)))
            yaw, pitch = ob.rotation_euler.z, ob.rotation_euler.y
            inst.rotation_euler = (0.0, pitch, yaw - math.radians(fix.get('turn', 0.0)))
            inst.scale = (sx, sy, sz)
            collection('COL_Z2_models').objects.link(inst)
            ob.hide_render = True
            ob.hide_viewport = True
            n += 1
        report[asset] = (os.path.relpath(path, MODELS), n, fit, [round(v, 2) for v in (hi - lo)])
    for asset, (path, n, fit, size) in report.items():
        print('Z2 model %s: %s at %d places, fit %s, model size %s (Blender x, y, z)' % (asset, path, n, fit, size))
    missing = sorted(a for a in ASSETS if a not in report)
    print('Z2 still stand-ins (no model yet): ' + (', '.join(missing) if missing else 'none'))
    return report


# ---------------------------------------------------------------- previews (CPU only)

VIEWS = {   # game frame: eye, target, lens
    'overview': ((26.0, 40.0, 24.0), (-8.0, 6.0, 76.0), 24),
    'tower': ((-2.0, 9.0, 92.0), (-20.0, 5.0, 99.5), 26),
    'gallery': ((-22.0, 14.0, 99.0), (-22.0, 9.5, 72.0), 30),
    'bridge': ((8.0, 17.0, 66.0), (-4.0, 9.0, 50.0), 24),
    'store': ((-12.0, 14.5, 60.0), (-22.0, 11.0, 47.0), 30),
    'ladder': ((-11.0, 9.8, 40.0), (-16.0, 8.6, 48.0), 28),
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
    world = bpy.data.worlds.new('WORLD_Z2')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = srgb('#bcd6f0')
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.8
    sc.world = world
    sun = bpy.data.lights.new('LGT_Z2_sun', 'SUN')
    sun.energy = 3.2
    sun.angle = math.radians(8)
    ob = bpy.data.objects.new('LGT_Z2_sun', sun)
    ob.rotation_euler = (math.radians(50), math.radians(10), math.radians(140))
    sc.collection.objects.link(ob)
    ground = bpy.data.meshes.new('SM_Z2_ground')
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=80.0, matrix=Matrix.Translation(B(-4.0, -0.01, 75.0)))
    bm.to_mesh(ground)
    bm.free()
    ground.materials.append(material('ground'))
    sc.collection.objects.link(bpy.data.objects.new('SM_Z2_ground', ground))


def render(out, views):
    sc = bpy.context.scene
    os.makedirs(out, exist_ok=True)
    for v in views:
        eye, target, lens = VIEWS[v]
        cam = bpy.data.cameras.new('CAM_Z2_' + v)
        cam.lens = lens
        cam.clip_end = 500.0
        ob = bpy.data.objects.new('CAM_Z2_' + v, cam)
        sc.collection.objects.link(ob)
        ob.location = B(*eye)
        ob.rotation_euler = (B(*target) - B(*eye)).to_track_quat('-Z', 'Y').to_euler()
        sc.camera = ob
        sc.render.filepath = os.path.join(out, 'z2_%s.png' % v)
        bpy.ops.render.render(write_still=True)
        print('Z2 rendered', sc.render.filepath)


def main():
    opt = args()
    random.seed(SEED)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    tower_yard()
    net_tower()
    west_gallery()
    bridge()
    S.finish(collection('COL_Z2_rules'))
    unity = [{'what': o['what'], 'name': o.name, 'pos': [round(o.location.x, 4), round(o.location.z, 4), round(o.location.y, 4)],
              'size': list(o['size_m']), 'facing': list(o['facing'])} for o in collection('COL_Z2_unity').objects]
    with open(os.path.join(HERE, 'z2_points.json'), 'w', encoding='utf-8') as f:
        json.dump({'frame': 'game: x east, y up, z north; yaw as Unity (+x toward -z); pos = bottom centre', 'seed': SEED,
                   'standins': POINTS, 'unity': unity}, f, indent=1)
    counts = {}
    for p in POINTS:
        counts[p['asset']] = counts.get(p['asset'], 0) + 1
    print('Z2 rules (%d):' % len(S.count), ', '.join('%s x%d' % kv for kv in sorted(S.count.items())))
    print('Z2 stand-ins (%d):' % len(POINTS), ', '.join('%s x%d' % kv for kv in sorted(counts.items())))
    print('Z2 Unity marks (%d):' % len(UNITY), ', '.join('%s x%d' % (k, UNITY.count(k)) for k in sorted(set(UNITY))))
    if opt['models'] == '1':
        place_models()
    if opt['render'] == '1':
        scene_setup(opt['res'], int(opt['samples']))
        render(opt['out'], [v for v in opt['views'].split(',') if v])
    if opt['save'] == '1':
        os.makedirs(opt['out'], exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(opt['out'], 'z2_rules.blend'))


main()
