"""Knight stables, zone 3 rules: the tack wall, the bucking-knight bridge and the gatehouse, built from z3_layout.py.

Rules only measure, place and repeat. Every sculpted thing is an asset (Docs/PawnRush/ConceptArt/KnightStablesAssets/
Z3_tack_bridge_gate/NOTES.md): its place gets a pink stand-in box named after the asset (Z3_A01_saddled_horse.r1S, ...),
the size the asset must have, to be swapped for the 3D model when it exists. Things the game judges keep the C#'s
collider sizes (wire boxes in COL_Z3_judgment, not rendered). Cloth, light and motion are Unity code: only marked
(empties in COL_Z3_unity).

  blender -b --factory-startup --python z3_rules.py -- [--out <dir>] [--views overview,tack,bridge,gate] [--res 960x540]
                                                       [--samples 24] [--render 1] [--save 1] [--models 1]

--models 1 (default): a stand-in whose asset has a chosen model in ArtSource/PawnRush/KnightStables/Models/Z3/<asset>/
(the merlon: Models/Z1/Z1_A14_merlon/) is hidden and the model is instanced there (COL_Z3_models), fitted to its height;
a *_split.fbx (the horse) is used as it is.

No GPU: renders with Cycles on the CPU (the local 3D kit owns the graphics card). Writes z3_points.json (every stand-in:
asset, name, game-frame position, yaw, size) beside this file - the point list Unity can read to place the prefabs.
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
import z3_layout as L  # noqa: E402

SEED = 1103          # the straw scatter's seed: the same numbers give the same piles

MATS = {
    'stone': ('#dccfb9', 0.8), 'walk': ('#cbbda3', 0.85), 'straw': ('#d9b65a', 0.95), 'wood': ('#9b6b3e', 0.75),
    'iron': ('#4b4e55', 0.5), 'slit': ('#2a2622', 0.9), 'ground': ('#9fbf7a', 0.95),
    'standin': ('#e05aa8', 0.6),
}

ASSETS = {
    'A01': 'saddled_horse', 'A02': 'mounting_block', 'A03': 'harness_strap', 'A04': 'tack_rack_beam', 'A05': 'harness_stand',
    'A06': 'merlon', 'A07': 'straw_pile', 'A08': 'gate_tower_top', 'A09': 'timber_gate_frame', 'A10': 'wall_lantern',
    'A11': 'exit_arch', 'A12': 'gatehouse_gate',
}


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opt = {'out': os.path.join(HERE, 'preview'), 'views': 'overview,tack,bridge,gate', 'res': '960x540', 'samples': '24', 'render': '1', 'save': '0',
           'models': '1'}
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
    name = 'MAT_Z3_' + key
    m = bpy.data.materials.get(name)
    if m:
        return m
    colour, rough = MATS[key]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = srgb(colour)
    bsdf.inputs['Roughness'].default_value = rough
    if key == 'iron':
        bsdf.inputs['Metallic'].default_value = 0.6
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

    def box(self, key, x0, x1, y0, y1, z0, z1, rot=None, rule=None):
        """An axis-aligned box in the game frame (min/max per axis), optionally turned about its centre."""
        cube(self.of(key), B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)), rot)
        self.tally(rule)

    def cyl(self, key, cx, cz, r, y0, y1, seg=32, rule=None):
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
            me = bpy.data.meshes.new('SM_Z3_rules_' + key)
            bm.to_mesh(me)
            bm.free()
            me.materials.append(material(key))
            col.objects.link(bpy.data.objects.new('SM_Z3_rules_' + key, me))


S = Structure()
POINTS = []          # the stand-ins, for z3_points.json
INDEX = {}
UNITY = []


def standin(asset, anchor, size, yaw=0.0, centre=(0.0, None, 0.0), extra=(), tag=None, judged=False, note=None):
    """The place of one asset: a pink box `size` (w along its own x, h, d along its own z) standing on `anchor` (game frame),
    turned `yaw` degrees about up as Unity turns it (+x toward -z). `centre` shifts the box in its own frame (y None = on the
    anchor). `extra` = more boxes (own frame: x0, x1, y0, y1, z0, z1) for a readable silhouette."""
    INDEX[asset] = INDEX.get(asset, 0) + 1
    name = 'Z3_%s_%s.%s' % (asset, ASSETS[asset], tag or '%03d' % INDEX[asset])
    w, h, d = size
    cy = h / 2 if centre[1] is None else centre[1]
    bm = bmesh.new()
    cube(bm, B(centre[0], cy, centre[2]), size)
    for x0, x1, y0, y1, z0, z1 in extra:
        cube(bm, B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material('standin'))
    ob = bpy.data.objects.new(name, me)
    ob.location = B(*anchor)
    ob.rotation_euler = (0.0, 0.0, -math.radians(yaw))
    collection('COL_Z3_standins').objects.link(ob)
    ob['asset'] = 'Z3_%s_%s' % (asset, ASSETS[asset])
    ob['size_m'] = list(size)
    ob['judged'] = judged
    POINTS.append({'asset': ob['asset'], 'name': name, 'pos': [round(v, 4) for v in anchor], 'yaw': yaw,
                   'size': [round(v, 4) for v in size], 'judged': judged, **({'note': note} if note else {})})
    return ob


def judgment(name, x0, x1, y0, y1, z0, z1, rot_y=0.0, pivot=None):
    """A collider the C# builds, as it is: a wire box, not rendered."""
    bm = bmesh.new()
    cube(bm, B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0))
    me = bpy.data.meshes.new('JUDGE_' + name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('JUDGE_' + name, me)
    if pivot is not None:
        ob.location = B(*pivot)
        ob.rotation_euler = (0.0, 0.0, -math.radians(rot_y))
    ob.display_type = 'WIRE'
    ob.hide_render = True
    collection('COL_Z3_judgment').objects.link(ob)


def unity_mark(kind, at, size, facing):
    """Cloth, light or motion the Unity code makes: an empty that says what and how big."""
    ob = bpy.data.objects.new('UNITY_%s.%03d' % (kind, len(UNITY) + 1), None)
    ob.empty_display_type = 'SINGLE_ARROW'
    ob.empty_display_size = max(size)
    ob.location = B(*at)
    ob['what'] = kind
    ob['size_m'] = list(size)
    ob['facing'] = list(facing)
    collection('COL_Z3_unity').objects.link(ob)
    UNITY.append(kind)


def merlons(a, b, across, top, thick, along_x):
    """The C#'s Merlons(): one A06 every MERLON_PITCH from a to b on a wall's top, 1.0 wide, 0.7 high, `thick` deep."""
    t = a
    while t <= b + 0.01:
        pos = (t, top, across) if along_x else (across, top, t)
        standin('A06', pos, (1.0, 0.7, thick), 0.0 if along_x else 90.0, note='depth %.2f' % thick)
        S.tally('R3 merlon placing')
        t += L.MERLON_PITCH


# ---------------------------------------------------------------- beat 5: the tower and the tack wall

def tower():
    rule = 'R1 tower and parapet'
    S.box('stone', L.TOWER_X0, L.TOWER_X1, 0.0, L.TOWER_Y, L.TOWER_Z0, L.TOWER_Z1, rule=rule)
    top, p = L.TOWER_Y + L.PARAPET, 0.3
    S.box('stone', L.TOWER_X0, L.TOWER_X0 + p, L.TOWER_Y, top, L.TOWER_Z0, L.TOWER_Z1, rule=rule)
    S.box('stone', L.TOWER_X1 - p, L.TOWER_X1, L.TOWER_Y, top, L.TOWER_Z0, L.TOWER_Z1, rule=rule)
    # (the south and north pieces stop at the side ones: overlapping coplanar faces shade dark)
    S.box('stone', L.TOWER_X0 + p, L.TACK_X0, L.TOWER_Y, top, L.TOWER_Z0, L.TOWER_Z0 + p, rule=rule)
    S.box('stone', L.TACK_X1, L.TOWER_X1 - p, L.TOWER_Y, top, L.TOWER_Z0, L.TOWER_Z0 + p, rule=rule)
    S.box('stone', L.BRIDGE_X1, L.TOWER_X1 - p, L.TOWER_Y, top, L.TOWER_Z1 - p, L.TOWER_Z1, rule=rule)
    # the sheet's merlons on the south parapet, either side of the top-out (Sheet.cs)
    merlons(L.TOWER_X0 + 0.5, L.TACK_X0 - 0.5, L.TOWER_Z0 + 0.15, top, 0.3, True)
    merlons(L.TACK_X1 + 0.5, L.TOWER_X1 - 0.5, L.TOWER_Z0 + 0.15, top, 0.3, True)


def tack_wall():
    """R2: the 3 x 5 straps on the tower's south face, each its collider's size; the hook is part of A03."""
    pitch = (L.TACK_X1 - L.TACK_X0) / L.TACK_COLS
    for c in range(L.TACK_COLS):
        for r in range(L.TACK_ROWS):
            x = L.TACK_X0 + pitch * (c + 0.5)
            y0, y1 = L.ROOF_Y + r * L.ROW_H + 0.02, L.ROOF_Y + (r + 1) * L.ROW_H - 0.02
            standin('A03', (x, y0, L.TOWER_Z0 - L.STRAP / 2), (1.2, y1 - y0, L.STRAP), 0.0, tag='c%dr%d' % (c + 1, r + 1), judged=True)
            judgment('strap_c%dr%d' % (c + 1, r + 1), x - 0.6, x + 0.6, y0, y1, L.TOWER_Z0 - L.STRAP, L.TOWER_Z0)
            S.tally('R2 tack grid')
    # the harness rack over the wall (A04): its posts stand on the parapet's ends, the beam RACK_Y high
    standin('A04', ((L.TACK_X0 + L.TACK_X1) / 2, L.TOWER_Y + L.PARAPET, L.TOWER_Z0 + 0.15), (4.8, L.RACK_Y + 0.11 - L.TOWER_Y - L.PARAPET, 0.25))
    # the groom's rack on the tower's top (A05), its width along z
    standin('A05', (38.6, L.TOWER_Y, 88.0), (3.0, 2.0, 0.3), 90.0)
    # R12 the groom's pole at rest over the first hook: a rod 3.4 long (it moves: TackWall), a small iron hook
    hook = (L.TACK_X0 + pitch * 0.5, L.ROOF_Y + L.ROW_H + 0.13, L.TOWER_Z0 - 0.45)
    S.rod('wood', (hook[0], hook[1] + 0.15, hook[2]), (hook[0], hook[1] + 3.4, hook[2] + 1.8), 0.07, rule='R12 groom pole')
    S.box('iron', hook[0] - 0.04, hook[0] + 0.04, hook[1] - 0.15, hook[1] + 0.15, hook[2] - 0.04, hook[2] + 0.04, rule='R12 groom pole')


# ---------------------------------------------------------------- beat 6: the bridge and the bucking knights

def bridge():
    rule = 'R4 bridge deck, walls, piers'
    deck = L.TOWER_Y
    S.box('walk', L.BRIDGE_X0, L.BRIDGE_X1, deck - 0.5, deck, L.BRIDGE_Z0, L.BRIDGE_Z1, rule=rule)
    zs, zn, top = L.BRIDGE_Z0 + 0.2, L.BRIDGE_Z1 - 0.2, deck + L.KN_WALL_H
    S.box('stone', L.BRIDGE_X0, L.TOWER_X0, deck - 0.5, top, zs - L.BRIDGE_WALL_T, zs, rule=rule)
    S.box('stone', L.BRIDGE_X0, L.BRIDGE_X1, deck - 0.5, top, zn, zn + L.BRIDGE_WALL_T, rule=rule)
    S.box('stone', L.BRIDGE_X1 - 0.2, L.BRIDGE_X1, deck, deck + L.PARAPET, L.BRIDGE_Z0, L.BRIDGE_Z1, rule=rule)
    for x in L.PIERS_X:
        S.box('stone', x - 0.6, x + 0.6, 0.0, deck - 0.5, L.BRIDGE_Z0 + 1.0, L.BRIDGE_Z1 - 1.0, rule=rule)
    merlons(L.BRIDGE_X0 + 1.5, L.TOWER_X0 - 0.5, zs - L.BRIDGE_WALL_T / 2, top, L.BRIDGE_WALL_T, True)
    merlons(L.BRIDGE_X0 + 1.5, L.BRIDGE_X1 - 0.5, zn + L.BRIDGE_WALL_T / 2, top, L.BRIDGE_WALL_T, True)
    for x in L.ROWS_X:   # the banners: cloth, Unity code
        bx = x - 1.75
        unity_mark('banner', (bx, deck + 3.0, zs + L.KN_LINING + 0.03), (1.0, 1.6), (0, 0, 1))
        unity_mark('banner', (bx, deck + 3.0, zn - L.KN_LINING - 0.03), (1.0, 1.6), (0, 0, -1))
        unity_mark('banner', (bx, deck + 2.6, zs - L.BRIDGE_WALL_T - 0.03), (1.1, 1.8), (0, 0, -1))
        unity_mark('banner', (bx, deck + 2.6, zn + L.BRIDGE_WALL_T + 0.03), (1.1, 1.8), (0, 0, 1))


def stalls():
    deck, floor = L.TOWER_Y, L.TOWER_Y + L.KN_FLOOR_H
    z0, z1 = L.BRIDGE_Z0 + 0.2, L.BRIDGE_Z1 - 0.2
    # R5 the straw floor and the stone steps at its ends: floors the game stands on, their sizes as they are
    S.box('straw', L.KN_STRAW_X0, L.KN_STRAW_X1, deck, floor, z0, z1, rule='R5 straw floor and steps')
    for sx0 in (L.KN_STRAW_X1, L.KN_STRAW_X0 - L.KN_STONE_D):
        S.box('walk', sx0, sx0 + L.KN_STONE_D, deck, deck + L.KN_STONE_H, z0, z1, rule='R5 straw floor and steps')
    # R6 the planks lining the walls and their iron bands every 2.1 m
    for z in (z0 + L.KN_LINING / 2, z1 - L.KN_LINING / 2):
        S.box('wood', L.KN_STRAW_X0, L.KN_STRAW_X1, floor, floor + 1.6, z - L.KN_LINING / 2, z + L.KN_LINING / 2, rule='R6 wall planks')
        bx = L.KN_STRAW_X0 + 0.6
        while bx < L.KN_STRAW_X1:
            S.box('iron', bx - 0.06, bx + 0.06, floor - 0.05, floor + 1.65, z - L.KN_LINING / 2 - 0.02, z + L.KN_LINING / 2 + 0.02, rule='R6 wall planks')
            bx += 2.1
    rnd = random.Random(SEED)
    for r, x in enumerate(L.ROWS_X):
        x0 = x + L.KN_BACK_X0
        iron_bars(x0, x + L.KN_BLOCK_X, (L.LANES_Z[0] + L.LANES_Z[1]) / 2)
        for lane in range(2):
            mid, side, tag = L.LANES_Z[lane], (-1.0 if lane == 0 else 1.0), 'r%d%s' % (r + 1, 'SN'[lane])
            chest = mid + side * L.KN_BACK_HALF_Z
            wall = chest + side * L.KN_NOOK
            # R7 the stall divider at the knight's west flank, chest to wall (a dead end before its chest)
            S.box('wood', x0 - 0.1, x0, floor, floor + L.KN_DIVIDER_H, min(chest, wall), max(chest, wall), rule='R7 stall dividers')
            # A02: the two-step block before the saddle, east flank; its two colliders as they are
            standin('A02', (x + (L.KN_BACK_X1 + L.KN_BLOCK_X) / 2, floor, mid), (L.KN_BLOCK_X - L.KN_BACK_X1, L.KN_WOOD_TOP, 2 * L.KN_WOOD_HALF_Z),
                    0.0, tag=tag, judged=True, note='high step west, low step east (the riders come from the east)')
            judgment('block_low_' + tag, x + L.KN_WOOD_MID_X, x + L.KN_WOOD_X, floor, floor + L.KN_WOOD_H, mid - L.KN_WOOD_HALF_Z, mid + L.KN_WOOD_HALF_Z)
            judgment('block_high_' + tag, x + L.KN_BACK_X1, x + L.KN_WOOD_MID_X, floor, floor + L.KN_WOOD_TOP, mid - L.KN_WOOD_HALF_Z, mid + L.KN_WOOD_HALF_Z)
            # A01: the knight, pivot at its front feet on the straw, its own x rump -> head (lane 0 looks south, yaw 90)
            yaw = 90.0 if lane == 0 else -90.0
            head = ((-0.35, 0.45, 1.6, 2.6, -0.2, 0.2), (0.1, 0.9, 2.55, 3.0, -0.21, 0.21))   # neck and head, to read
            standin('A01', (x, floor, chest), (L.KN_LENGTH, L.KN_BACK_H, 2 * L.KN_HALF_W), yaw, centre=(-L.KN_LENGTH / 2, None, 0.0), extra=head,
                    tag=tag, judged=True, note='pivot = front feet; neck pivot (-0.35, 1.8); rump lifts %g deg; ears own material' % L.BUCK_DEG)
            judgment('knight_' + tag, -L.KN_LENGTH, 0.0, 0.0, L.KN_BACK_H, -L.KN_HALF_W, L.KN_HALF_W, rot_y=yaw, pivot=(x, floor, chest))
            # A07: a straw pile in the dead-end nook under its head (off the way), jittered from the seed
            jx, jz, jy = rnd.uniform(-0.2, 0.3), rnd.uniform(-0.25, 0.25), rnd.uniform(0.0, 360.0)
            standin('A07', (x0 + 0.75 + jx, floor, (chest + wall) / 2 + jz), (1.2, 0.4, 1.0), round(jy, 1), tag=tag)
            S.tally('R9 straw scatter')
    middle_fence()


def iron_bars(x0, x1, z):
    """R8 a row's middle: the collider the gap between the rumps (as it is), a board each side, bars with tips, two rails."""
    rule = 'R8 iron bars and middle fence'
    deck, h, length = L.TOWER_Y + L.KN_FLOOR_H, L.BOARD_H, x1 - x0
    judgment('bars_x%.1f' % x0, x0, x1, deck, deck + h + 0.4, z - L.KN_WIRE / 2, z + L.KN_WIRE / 2)
    for side in (-1.0, 1.0):
        zc = z + side * (L.KN_WIRE / 2 - 0.07)
        S.box('wood', x0, x1, deck, deck + h, zc - 0.07, zc + 0.07, rule=rule)
    t = 0.15
    while t < length:
        S.box('iron', x0 + t - 0.025, x0 + t + 0.025, deck, deck + h + 0.4, z - 0.025, z + 0.025, rule=rule)
        S.box('iron', x0 + t - 0.05, x0 + t + 0.05, deck + h + 0.4, deck + h + 0.5, z - 0.05, z + 0.05, rot=Matrix.Rotation(math.radians(45), 4, 'Y'), rule=rule)
        t += 0.3
    for y in (0.9, h - 0.2):
        S.box('iron', x0, x1, deck + y - 0.04, deck + y + 0.04, z - 0.04, z + 0.04, rule=rule)


def middle_fence():
    rule = 'R8 iron bars and middle fence'
    z, floor, h = (L.LANES_Z[0] + L.LANES_Z[1]) / 2, L.TOWER_Y + L.KN_FLOOR_H, L.BOARD_H + 0.4
    east, west = L.KN_STRAW_X1 + L.KN_STONE_D - 0.15, L.KN_STRAW_X0 - L.KN_STONE_D + 0.15
    S.box('walk', L.KN_STRAW_X0, L.KN_STRAW_X1, floor, floor + 0.03, z - (L.KN_WIRE + 0.3) / 2, z + (L.KN_WIRE + 0.3) / 2, rule=rule)
    for x in (east, west):
        S.box('wood', x - 0.15, x + 0.15, L.TOWER_Y, floor + h, z - 0.15, z + 0.15, rule=rule)
        S.box('iron', x - 0.2, x + 0.2, floor + h, floor + h + 0.2, z - 0.2, z + 0.2, rule=rule)
    rows = len(L.ROWS_X)
    for k in range(rows + 1):
        a = west if k == rows else L.ROWS_X[k] + L.KN_BLOCK_X
        c = east if k == 0 else L.ROWS_X[k - 1] + L.KN_BACK_X0
        n = max(1, round((c - a) / L.KN_POST_GAP))
        for i in range(1, n):
            x = a + (c - a) * i / n
            S.box('iron', x - 0.07, x + 0.07, L.TOWER_Y, floor + h, z - 0.07, z + 0.07, rule=rule)
            S.box('iron', x - 0.08, x + 0.08, floor + h, floor + h + 0.16, z - 0.08, z + 0.08, rot=Matrix.Rotation(math.radians(45), 4, 'Y'), rule=rule)
            S.box('iron', x - 0.11, x + 0.11, floor + 0.86, floor + 0.94, z - 0.11, z + 0.11, rule=rule)


# ---------------------------------------------------------------- the gatehouse and the exit

def gatehouse():
    rule = 'R10 gatehouse and parapet'
    t, top = L.GATE_WALL_T, L.TOWER_Y + L.GATE_WALL_H
    S.box('stone', L.GATE_X0, L.GATE_X1, 0.0, L.TOWER_Y, L.GATE_Z0, L.GATE_Z1, rule=rule)
    for x0, x1, z0, z1 in ((L.GATE_X0, L.GATE_X0 + t, L.GATE_Z0 + t, L.GATE_Z1 - t), (L.GATE_X0, L.GATE_X1, L.GATE_Z0, L.GATE_Z0 + t),
                           (L.GATE_X1 - t, L.GATE_X1, L.GATE_Z0 + t, L.BRIDGE_Z0), (L.GATE_X1 - t, L.GATE_X1, L.BRIDGE_Z1, L.GATE_Z1 - t),
                           (L.GATE_X0, -L.EXIT_HALF, L.GATE_Z1 - t, L.GATE_Z1), (L.EXIT_HALF, L.GATE_X1, L.GATE_Z1 - t, L.GATE_Z1)):
        S.box('stone', x0, x1, L.TOWER_Y, top, z0, z1, rule=rule)
    merlons(L.GATE_X0 + 1.0, L.GATE_X1 - 1.0, L.GATE_Z0 + t / 2, top, t, True)
    merlons(L.GATE_Z0 + 1.0, L.GATE_Z1 - 1.0, L.GATE_X0 + t / 2, top, t, False)
    # R11 the round towers' drums (colliders as they are), arrow slits; A08 on each top
    x, r, ttop = L.GATE_TOWER_X, L.GATE_TOWER_R, L.TOWER_Y + L.GATE_TOWER_TOP
    for z in (L.GATE_TOWER_ZS, L.GATE_TOWER_ZN):
        out_z = 1.0 if z > (L.GATE_Z0 + L.GATE_Z1) / 2 else -1.0
        S.cyl('stone', x, z, r, 0.0, ttop - 1.0, rule='R11 gate tower drums')
        for y in (L.TOWER_Y + 2.5, L.TOWER_Y + 5.5):
            zc = z + out_z * (r + 0.01)
            S.box('slit', x - 0.15, x + 0.15, y - 0.55, y + 0.55, zc - 0.03, zc + 0.03, rule='R11 gate tower drums')
        standin('A08', (x, ttop - 1.0, z), (6.6, 9.1, 6.6), 0.0, tag='S' if out_z < 0 else 'N')
        unity_mark('pennant', (x + 0.55, ttop + 7.6, z), (1.0, 0.5), (1, 0, 0))
        unity_mark('banner', (x + r + 0.03, L.TOWER_Y + 5.2, z), (1.3, 2.2), (1, 0, 0))
    # the timber gate frame where the bridge comes in (A09): its posts' colliders as they are
    mid = (L.GATE_POST_Z0 + L.GATE_POST_Z1) / 2
    standin('A09', (x, L.TOWER_Y, mid), (6.8, L.GATE_FRAME_H + 1.225, 0.6), 90.0, judged=True)
    for z in (L.GATE_POST_Z0 - 0.225, L.GATE_POST_Z1 + 0.225):
        judgment('gate_post_z%.1f' % z, x - 0.25, x + 0.25, L.TOWER_Y, L.TOWER_Y + L.GATE_FRAME_H, z - 0.225, z + 0.225)
        standin('A10', (x + 0.6, L.TOWER_Y + 2.95, z), (0.8, 0.6, 0.35), 0.0, note='arm toward +x (east), wall plate at -x')
        unity_mark('lantern_light', (x + 0.72, L.TOWER_Y + 3.2, z), (0.3, 0.45), (0, -1, 0))
    # the exit arch beside the north tower (A11): its posts' colliders as they are; lanterns on its posts
    standin('A11', (0.0, L.TOWER_Y, L.GATE_Z1 - 0.7), (2 * L.EXIT_HALF + 1.8, 6.6, 1.4), 0.0, judged=True)
    for s in (-1.0, 1.0):
        x0, x1 = (-L.EXIT_HALF - 0.9, -L.EXIT_HALF) if s < 0 else (L.EXIT_HALF, L.EXIT_HALF + 0.9)
        judgment('exit_post_%s' % ('W' if s < 0 else 'E'), x0, x1, L.TOWER_Y, L.TOWER_Y + 4.8, L.GATE_Z1 - 1.4, L.GATE_Z1)
        standin('A10', (s * (L.EXIT_HALF + 0.45), L.TOWER_Y + 2.75, L.GATE_Z1 - 1.75), (0.8, 0.6, 0.35), 90.0, note='arm toward -z (south)')
        unity_mark('lantern_light', (s * (L.EXIT_HALF + 0.45), L.TOWER_Y + 3.0, L.GATE_Z1 - 1.85), (0.3, 0.45), (0, -1, 0))
    # the shut gates on the south face (A12) and the banner on the north face
    standin('A12', (0.0, 0.0, L.GATE_Z0 - 0.2), (6.0, 6.0, 0.4), 0.0)
    unity_mark('banner', (-4.5, L.TOWER_Y - 3.0, L.GATE_Z1 + 0.03), (1.6, 4.0), (0, 0, 1))


# ---------------------------------------------------------------- the 3D models in place of the stand-ins

MODELS = os.path.normpath(os.path.join(HERE, '..', '..', 'Models'))
# where an asset's chosen model lives (the merlon is zone 1's: the zones share one, user 12-11)
MODEL_DIR = {'A06': ('Z1', 'Z1_A14_merlon')}
# the model's own turn about up, degrees as Unity, when its front is not the stand-in's -z side (set per model after a look)
MODEL_TURN = {'A02': 180.0}      # A02: the kit's high step was east; the riders come from the east, so the low step goes there
MODEL_TURN['A10'] = 180.0       # A10: the kit's wall plate is at +x; the stand-ins want it at -x, the arm reaching out (+x)
# models fitted to the stand-in box on every axis, not just its height: asset -> copies side by side along the stand-in's
# own z. The mounting block's colliders are 0.7 across the steps and 1.44 along the stall; the model is 1.49 x 0.95, so two
# blocks side by side stretch it less than one (x 0.47, z 0.76 each, instead of z 1.52)
MODEL_FIT = {'A02': 2, 'A03': 1,      # A03: the strap model is 2.14 wide, its collider 1.2 x 0.86 x 0.15
             'A09': 1}                # A09: the frame model is 7.64 x 1.45 (post bases), its posts' colliders span 6.8 x 0.6
# models with an opening the runners pass through: asset -> (the model's half gap at its foot, the colliders' half gap, depth
# scale). The middle is stretched so the pillars' inner faces meet the colliders' and the pillars keep their own width (the
# whole arch shrunk to the stand-in's 5.8 would leave a 2.76 opening, runners through the stone); height as the stand-in.
# A11: the arch model is 7.21 x 2.67 x 6.6 with a 3.43 foot gap; the exit posts' colliders are 4.0 apart, 0.9 wide, 1.4 deep
MODEL_OPEN = {'A11': (1.72, 2.0, 0.7)}


def model_file(asset):
    zone, name = MODEL_DIR.get(asset, ('Z3', 'Z3_%s_%s' % (asset, ASSETS[asset])))
    folder = os.path.join(MODELS, zone, name)
    if not os.path.isdir(folder):
        return None
    fbx = sorted(f for f in os.listdir(folder) if f.lower().endswith('.fbx'))
    split = [f for f in fbx if f.endswith('_split.fbx')]
    return os.path.join(folder, (split or fbx)[0]) if fbx else None


def load_model(asset, path):
    """Import an FBX into a collection kept out of the scene (instanced at every place); its height and footprint."""
    lib = bpy.data.collections.new('LIB_Z3_' + asset)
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
    return lib, lo, hi


def open_middle(lib, half_gap, target):
    """Stretch a model's middle along x so its gap's half goes from `half_gap` to `target`; what is outside moves out whole."""
    k = target / half_gap
    for o in lib.objects:
        if o.type != 'MESH':
            continue
        mw, inv = o.matrix_world.copy(), o.matrix_world.inverted()
        for v in o.data.vertices:
            p = mw @ v.co
            p.x = p.x * k if abs(p.x) < half_gap else p.x + math.copysign(target - half_gap, p.x)
            v.co = inv @ p


def place_models():
    """Every stand-in whose asset has a chosen model gets that model (an instance), fitted to the stand-in's height."""
    report = {}
    for asset in sorted(ASSETS):
        path = model_file(asset)
        if not path:
            continue
        lib, lo, hi = load_model(asset, path)
        if asset in MODEL_OPEN:
            open_middle(lib, *MODEL_OPEN[asset][:2])
        split = path.endswith('_split.fbx')       # already at its real size, pivot where the code wants it
        h = hi.z - lo.z
        n = 0
        for ob in list(collection('COL_Z3_standins').objects):
            if ob.get('asset') != 'Z3_%s_%s' % (asset, ASSETS[asset]):
                continue
            k = 1.0 if split else ob['size_m'][1] / h
            copies = MODEL_FIT.get(asset, 1)
            scale = (k, k, k)
            if asset in MODEL_OPEN:
                scale = (1.0, MODEL_OPEN[asset][2], k)
            if asset in MODEL_FIT:     # model x along the stand-in's own x, model y (Blender) along its own z
                w, hh, d = ob['size_m']
                scale = (w / (hi.x - lo.x), d / copies / (hi.y - lo.y), k)
            yaw = ob.rotation_euler.z - math.radians(MODEL_TURN.get(asset, 0.0))
            for c in range(copies):
                inst = bpy.data.objects.new('MDL_%s.%d' % (ob.name, c), None)
                inst.instance_type = 'COLLECTION'
                inst.instance_collection = lib
                off = ((c + 0.5) / copies - 0.5) * ob['size_m'][2]       # along the stand-in's own z = Blender local y
                inst.location = ob.location + Vector((-math.sin(ob.rotation_euler.z) * off, math.cos(ob.rotation_euler.z) * off, 0.0))
                inst.rotation_euler = (0.0, 0.0, yaw)
                inst.scale = scale
                collection('COL_Z3_models').objects.link(inst)
            ob.hide_render = True
            ob.hide_viewport = True
            n += 1
        report[asset] = (os.path.relpath(path, MODELS), n, [round(v, 2) for v in (hi - lo)])
    for asset, (path, n, size) in report.items():
        print('Z3 model %s: %s at %d places, model size %s (Blender x, y, z)' % (asset, path, n, size))
    return report


# ---------------------------------------------------------------- previews (CPU only)

VIEWS = {   # game frame: eye, target, lens
    'overview': ((62.0, 46.0, 66.0), (16.0, 9.0, 97.0), 30),
    'tack': ((35.0, 12.0, 64.0), (35.0, 10.0, 82.0), 35),
    'bridge': ((41.0, 18.5, 99.0), (6.0, 12.5, 99.0), 24),
    'gate': ((-26.0, 26.0, 78.0), (3.0, 14.0, 98.0), 30),
    'block': ((14.6, 15.2, 99.6), (11.6, 12.8, 97.0), 30),          # one stall: the step block beside the horse
    'gate_south': ((6.0, 5.0, 74.0), (0.0, 4.0, 90.0), 30),     # the shut gates from the yard
    'frame_player': ((18.0, 15.5, 96.8), (5.5, 14.2, 98.5), 28),  # A09 as the player meets it: behind a runner on the bridge
    'rack': ((33.0, 14.6, 77.5), (35.0, 13.0, 82.2), 30),           # A04 on the parapet ends over the tack wall
    'exit': ((0.0, 13.6, 97.0), (0.0, 14.5, 105.3), 30),            # A11 from inside the gatehouse, as the runners leave
    'groom_rack': ((33.0, 14.4, 85.0), (38.6, 12.4, 88.0), 30),      # A05 on the tower's top, from where the pawns top out
    'lanterns': ((10.0, 13.4, 94.8), (5.8, 14.3, 96.0), 30),         # A10 on the gate frame's south post
    'lantern_exit': ((0.0, 13.2, 101.5), (2.4, 14.2, 104.4), 30),   # A10 on the exit arch's east pillar
    'frame_side': ((9.5, 13.0, 95.2), (5.5, 15.2, 99.5), 24),     # A09 at a slant from the bridge's south edge: its depth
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
    world = bpy.data.worlds.new('WORLD_Z3')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs['Color'].default_value = srgb('#bcd6f0')
    world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.8
    sc.world = world
    sun = bpy.data.lights.new('LGT_Z3_sun', 'SUN')
    sun.energy = 3.2
    sun.angle = math.radians(8)
    ob = bpy.data.objects.new('LGT_Z3_sun', sun)
    ob.rotation_euler = (math.radians(50), math.radians(10), math.radians(140))
    sc.collection.objects.link(ob)
    ground = bpy.data.meshes.new('SM_Z3_ground')
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=90.0, matrix=Matrix.Translation(B(10.0, -0.01, 90.0)))
    bm.to_mesh(ground)
    bm.free()
    ground.materials.append(material('ground'))
    sc.collection.objects.link(bpy.data.objects.new('SM_Z3_ground', ground))


def render(out, views):
    sc = bpy.context.scene
    os.makedirs(out, exist_ok=True)
    for v in views:
        eye, target, lens = VIEWS[v]
        cam = bpy.data.cameras.new('CAM_Z3_' + v)
        cam.lens = lens
        ob = bpy.data.objects.new('CAM_Z3_' + v, cam)
        sc.collection.objects.link(ob)
        ob.location = B(*eye)
        ob.rotation_euler = (B(*target) - B(*eye)).to_track_quat('-Z', 'Y').to_euler()
        sc.camera = ob
        sc.render.filepath = os.path.join(out, 'z3_%s.png' % v)
        bpy.ops.render.render(write_still=True)
        print('Z3 rendered', sc.render.filepath)


def main():
    opt = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    tower()
    tack_wall()
    bridge()
    stalls()
    gatehouse()
    S.finish(collection('COL_Z3_rules'))
    unity = [{'what': o['what'], 'name': o.name, 'pos': [round(o.location.x, 4), round(o.location.z, 4), round(o.location.y, 4)],
              'size': list(o['size_m']), 'facing': list(o['facing'])} for o in collection('COL_Z3_unity').objects]
    with open(os.path.join(HERE, 'z3_points.json'), 'w', encoding='utf-8') as f:
        json.dump({'frame': 'game: x east, y up, z north; yaw as Unity (+x toward -z)', 'seed': SEED, 'standins': POINTS, 'unity': unity}, f, indent=1)
    counts = {}
    for p in POINTS:
        counts[p['asset']] = counts.get(p['asset'], 0) + 1
    print('Z3 rules (%d):' % len(S.count), ', '.join('%s x%d' % kv for kv in sorted(S.count.items())))
    print('Z3 stand-ins (%d):' % len(POINTS), ', '.join('%s x%d' % kv for kv in sorted(counts.items())))
    print('Z3 Unity marks (%d):' % len(UNITY), ', '.join('%s x%d' % (k, UNITY.count(k)) for k in sorted(set(UNITY))))
    print('\n'.join(L.course_report()))
    if opt['models'] == '1':
        place_models()
    if opt['render'] == '1':
        scene_setup(opt['res'], int(opt['samples']))
        render(opt['out'], [v for v in opt['views'].split(',') if v])
    if opt['save'] == '1':
        os.makedirs(opt['out'], exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(opt['out'], 'z3_rules.blend'))


main()
