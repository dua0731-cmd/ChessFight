"""Zone 2 R1095 (12-13, the user: "나이트 마구간 작업 이어 갈건데 구역 세션 3개 해서 모델링 진행해"): the grey box zone 2 still
showed after R1090 - the ring's fence, the mud ditch's sides and ramp, the forge stair and its rails, the forge roof (slates,
ridge catwalk, ridge cap, gutter, the sweep's ladders) - as Blender rule models over it, exported for KnightStablesDressing.

Every number comes from z2_numbers.py (the C# builder's constants). Nothing of the way changes: a judgment box keeps its
size; the art wraps it (a box the dressing may hide) or, where the box is a floor the dressing always keeps (M_ClockFloor:
the stair, the ditch ramp, the catwalk deck), sits 1 - 2 cm over its top and closes its sides 1 cm out. The climb colour
stays: the sweep's ladders are painted the climb orange. No fire, light, flags or cloth (Unity code).

Models (Assets/Resources/KnightStables/Models/Z2/<name>/<name>.fbx + one PNG per material, zone 1's pictures since the
3rd pass - see 'pictures' below):
  Z2_R03_ring_fence_bay        one bay (post at its start, two rails, iron collars), placed on every fence piece
  Z2_R03_ring_fence_end_post   the post where an arc or a ditch gap ends a run of bays
  Z2_R05_ditch                 the plank sides (posts and straps where the builder's planks are) and the ramp's skirt
  Z2_R09_forge_stair           the stone stair body round the ramp, its paving, its boarded rail, the landing's rails
  Z2_R12_forge_roof            slates W / E, eave log, ridge catwalk skin and east rail, ridge cap, gutter, ladders
The FBX settings and the place matrices are ks_unity_export.py's (-Z forward, Y up, baked; places x = M_game @ R).
Places go to Rules/unity/ks_Z2.json (this script's entries replaced, the rest kept) and the same entries to
Assets/Resources/KnightStables/ks_dressing.json (only these replaced/appended - never the full re-export).

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python z2_r1095_models.py --
        [--export 1] [--render 1] [--views ring,roof,stair,ditch] [--res 1280x720] [--samples 16]

CPU only. Previews to Rules/Z2/preview/r1095_<view>.png and, beside the concept sheet, r1095_compare_<view>.jpg
('sheet | 1st | 2nd' when preview/v1 holds the 1st pass's shots; --compare-only 1 rebuilds just those pictures).

2nd pass (12-13, the user to every zone: "시트랑 비슷하게 하기 위해 한 번더 돌린다 특히 얇은 건 두툼하게 진행"): the thin
parts made thick like the sheet - chamfered boxes (Part.cbox), pillowed stones and slates (Part.pillow), bolted iron
plates, banded logs - and the atlas's wood, slate and stone tones moved toward KSX / the asset sheet. The judgment boxes,
the kept floors' heights and the orange ladders stay; art reaches a few cm past a box at most, never over a walkway's top.
The 1st pass's script and shots are kept in preview/v1.
3rd pass (12-13, the user: "z1이랑 같은 걸로 색 텍스쳐 교체 해"): zone 1's pictures and its slate shape in place of the atlas;
the 2nd pass's script and shots in preview/v1 (z2_r1095_models_v2.py) and preview/v2, --before v2 compares against them.
"""
import json
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
sys.path.insert(0, HERE)
import z2_numbers as N   # noqa: E402

OUT_MODELS = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z2')
DRESSING = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'ks_dressing.json')
PART_JSON = os.path.join(HERE, '..', 'unity', 'ks_Z2.json')
PREVIEW = os.path.join(HERE, 'preview')
EXACT = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesExact')

FENCE_BAY, FENCE_POST = 'Z2_R03_ring_fence_bay', 'Z2_R03_ring_fence_end_post'
DITCH, STAIR, ROOF = 'Z2_R05_ditch', 'Z2_R09_forge_stair', 'Z2_R12_forge_roof'
RING_FLOOR = 'Z2_R14_ring_floor'      # R1072 (12-13): the ring's sand in one surface, its pads, sand spilt over the paving
# R1072 (12-13, the user: "물 체워주고 깃발 코덱스에 요청해서 모델링 한다음 나머지 작업도 모델링 시작해")
WATER, PLINTH = 'Z2_R15_ditch_water', 'Z2_R16_knight_plinth'
FLAG_POLE, FLAG_CLOTH = 'Z2_R17_trainer_flag_pole', 'Z2_R18_trainer_flag_cloth'
FORGE_DOOR, ANVIL = 'Z2_R19_forge_door', 'Z2_R20_forge_anvil'
TRAINER_KEY = '@FlagDrillYard/Models/Z1/Z1_A15_drill_instructor'   # reused (R1095 decision), the dressing loads it there
MINE = [FENCE_BAY, FENCE_POST, DITCH, STAIR, ROOF, RING_FLOOR, WATER, PLINTH, FLAG_POLE, FLAG_CLOTH, FORGE_DOOR, ANVIL]

S = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))    # Blender <-> game (y, z swapped)
R = Matrix(((-1, 0, 0, 0), (0, 1, 0, 0), (0, 0, -1, 0), (0, 0, 0, 1)))   # Unity takes the FBX half turned (ks_unity_export)


def V(x, y, z):
    return Vector((x, y, z))


def to_blender(p):
    return Vector((p.x, p.z, p.y))


# ---------------------------------------------------------------- pictures: zone 1's (3rd pass)
# 12-13, the user: "z1이랑 같은 걸로 색 텍스쳐 교체 해" - the 1st / 2nd pass's one 512 px atlas gave way to zone 1's R1095
# pictures (KSX_1's timber, slate, dark planks; R1090's iron and stone), a material per picture named as the file
# (KnightStablesDressing.Pictures gives each slot the picture of its name, as for zone 1). Zone 1 has no climb orange:
# the sweep's ladders keep a picture of their own in the climb orange, and the slates' underlay a dark one.
Z1RES = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z1')
TEX_SOURCES = {
    'z1_r1095_timber': os.path.join(Z1RES, 'Z1_B03_stall_timber', 'z1_r1095_timber.png'),
    'z1_r1095_planks': os.path.join(Z1RES, 'Z1_B05a_stall_partition', 'z1_r1095_planks.png'),
    'z1_r1095_slate': os.path.join(Z1RES, 'Z1_B01_stall_roofs', 'z1_r1095_slate.png'),
    'z1_simple_iron': os.path.join(Z1RES, 'Z1_B03_stall_timber', 'z1_simple_iron.png'),
    'z1_simple_stone': os.path.join(Z1RES, 'Z1_B11_feed_room', 'z1_simple_stone.png'),
}
TEX_DIR = os.path.join(PREVIEW, 'tex')       # local only (Rules/**/*.png is ignored)
CLIMB, UNDER = 'z2_r1095_climb', 'z2_r1095_under'
# R1072 (12-13, the user: the ring's sand "극 사실 적으로", its zigzag edge like blocks laid on the paving): Codex's
# realistic sand and pad pictures, each with a normal map made here from its brightness.
FLOOR_PICS = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Floors', 'Z2', 'r1072')
SAND, PADPIC = 'z2_r1072_ring_sand', 'z2_r1072_knight_pad'
SAND_M = 4.0                                 # metres one sand picture covers
WATER_PIC, MUD, MOVER, GOLD, FLAGPIC = 'z2_r1072_water', 'z2_r1072_mud', 'z2_r1072_mover_stone', 'z2_r1072_gold', 'z2_r1072_trainer_flag'
FLAGS_DIR = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Flags')
# R1072 (12-13, the user: "전투 나이트 밑에 돌 재질입히고"): the plinths in real dressed stone - the palace's cream
# ashlar (PR_CreamAshlar, its 4 courses of chiselled blocks), one whole block of it on each curved block's face.
PLINTH_PIC, WET, STRAW = 'z2_r1072_plinth_stone', 'z2_r1072_wet_boards', 'z2_r1072_straw'
# R1072 (12-16, the user: the knight and its stone plinth leap as one, like a piece of floor -> "받침을 체스말 굽으로"):
# the plinth turned as the chess piece's wooden foot, in the knight's own wood (a patch of its TRELLIS colour picture).
KNIGHT_WOOD = 'z2_r1072_knight_wood'
KNIGHT_PIC = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z2', 'Z2_A01_training_chess_knight',
                          'Z2_A01_training_chess_knight_trellis_BaseColor.png')
KNIGHT_PATCH = (100, 380, 320, 600)          # pixels (x0, y0 from the top, x1, y1) of plain body wood in that picture
ASHLAR = os.path.join(REPO, 'Assets', 'Art', 'PawnRushMap', 'Textures', 'PR_CreamAshlar_')
ASHLAR_ROWS = [(2, 255), (259, 510), (514, 766), (770, 1022)]           # pixel rows of its courses (from the top)
ASHLAR_BLOCKS = [[(380, 658), (662, 958), (962, 1336), (1340, 1598), (1602, 2046)],
                 [(116, 521), (525, 731), (735, 1101), (1105, 1476), (1480, 1882)],
                 [(308, 664), (668, 938), (942, 1193), (1197, 1626), (1630, 1988)],
                 [(155, 451), (457, 753), (757, 1123), (1127, 1426), (1430, 1833)]]
ASHLAR_JOINT = (377.0, 379.0, 60.0, 200.0)                              # a piece of its mortar joint
BAND = '--band' in sys.argv and sys.argv[sys.argv.index('--band') + 1] == '1'   # a thin violet band: a look to show only
WATER_Y = -0.5                               # R1072 2nd: the water up near the boards' top (was DITCH_Y + 0.4)
NORMALS = (SAND, PADPIC, WATER_PIC, PLINTH_PIC)          # pictures shipped with a <name>_Normal beside them
KIND = {   # the build's swatch names -> the picture (and material) each face takes
    'wood': 'z1_r1095_timber', 'wood2': 'z1_r1095_timber', 'log': 'z1_r1095_timber', 'dark': 'z1_r1095_planks',
    'iron': 'z1_simple_iron', 'slateA': 'z1_r1095_slate', 'slateB': 'z1_r1095_slate', 'slateC': 'z1_r1095_slate',
    'stone': 'z1_simple_stone', 'stone2': 'z1_simple_stone', 'paving': 'z1_simple_stone', 'mortar': 'z1_simple_stone',
    'orange': CLIMB, 'orange2': CLIMB, 'under': UNDER, 'sand': SAND, 'pad': PADPIC,
    'water': WATER_PIC, 'mud': MUD, 'mover': MOVER, 'gold': GOLD, 'flag': FLAGPIC,
    'plinth': PLINTH_PIC, 'wet': WET, 'straw': STRAW, 'foot': KNIGHT_WOOD,
}
TEX_M = 1.0                                  # metres one repeat of every picture covers (zone 1's TEX_M)
ROUGH = {'z1_r1095_timber': .7, 'z1_r1095_planks': .8, 'z1_r1095_slate': .5, 'z1_simple_iron': .45, 'z1_simple_stone': .88,
         CLIMB: .7, UNDER: .9, SAND: .95, PADPIC: .8,
         WATER_PIC: .1, MUD: .6, MOVER: .6, GOLD: .35, FLAGPIC: .9, PLINTH_PIC: .85, WET: .35, STRAW: .8, KNIGHT_WOOD: .45}
METAL = {'z1_simple_iron': .7, GOLD: .8}
SLATE_CELLS, SLATE_MARGIN = (4, 2), .07      # zone 1's slate atlas: 4 x 2 whole slates, the band its chamfers show


def srgb(h):
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], dtype=np.float32)


def shade(t, base):
    """t 0..1 -> dark (0.62 x) .. base (0.5) .. light (1.18 x), in sRGB."""
    t = np.clip(t, 0, 1)[..., None]
    dark, light = base * 0.62, np.clip(base * 1.18 + 0.02, 0, 1)
    return np.where(t < 0.5, dark + (base - dark) * (t / 0.5), base + (light - base) * ((t - 0.5) / 0.5))


def save_png(name, rgb):
    h, w, _ = rgb.shape
    rgba = np.concatenate([np.clip(rgb, 0, 1).astype(np.float32), np.ones((h, w, 1), np.float32)], axis=2)
    im = bpy.data.images.new(name, w, h, alpha=False)
    im.pixels.foreach_set(rgba.reshape(-1))
    im.filepath_raw = os.path.join(TEX_DIR, name + '.png')
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def prepare_textures():
    """Zone 1's pictures copied from its Unity folders, and the two of this zone's own made."""
    import shutil
    os.makedirs(TEX_DIR, exist_ok=True)
    for name, src in TEX_SOURCES.items():
        shutil.copyfile(src, os.path.join(TEX_DIR, name + '.png'))
    n = 512
    rnd = np.random.default_rng(1095)
    c = (np.arange(n) + 0.5) / n
    U, Vv = np.meshgrid(c, c)
    noise = rnd.normal(0, 1, U.shape).astype(np.float32)
    # the climb orange (#e0943a, M_ClockClimb's): wood grain along U as zone 1's timber, kept that orange
    t = (0.5 + 0.12 * np.sin(2 * math.pi * (Vv * 9 + 0.3 * np.sin(2 * math.pi * U * 2 + Vv * 3)))
         + 0.05 * np.sin(2 * math.pi * (Vv * 31 + U * 2)) + 0.025 * noise)
    t = t - 0.14 * (np.sin(2 * math.pi * (Vv * 13 + 0.4 * np.sin(2 * math.pi * U))) > 0.93)
    save_png(CLIMB, shade(t, srgb('#e0943a')))
    save_png(UNDER, shade(0.5 + 0.03 * noise[:64, :64], srgb('#30374c')))
    floor_textures()


def load_rgb(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)[..., :3]


def normal_from(rgb, strength, tile):
    """A tangent-space normal map (OpenGL, Unity's) from the picture's brightness, blurred a little: bright = high."""
    lum = (rgb * np.array([.3, .59, .11], np.float32)).sum(axis=2)
    for _ in range(2):                                    # a small box blur, wrapping when the picture tiles
        lum = (lum + np.roll(lum, 1, 0) + np.roll(lum, -1, 0) + np.roll(lum, 1, 1) + np.roll(lum, -1, 1)) / 5.0
    if tile:
        dx = (np.roll(lum, -1, 1) - np.roll(lum, 1, 1)) * 0.5
        dy = (np.roll(lum, -1, 0) - np.roll(lum, 1, 0)) * 0.5
    else:
        dy, dx = np.gradient(lum)
    n = np.stack([-dx * strength, -dy * strength, np.ones_like(lum)], axis=2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def shipped(name):
    """R1072 (12-16): a picture this script made before, as shipped beside a zone 2 FBX - the source pictures under Docs/
    went out of git with the LFS clean-up (R1098), so a rebuild on a PC without them takes what Unity already has."""
    import glob
    import shutil
    found = glob.glob(os.path.join(OUT_MODELS, '*', name + '.png'))
    if found:
        shutil.copyfile(found[0], tex_path(name))
    return bool(found)


def floor_textures():
    if os.path.exists(os.path.join(FLOOR_PICS, 'Z2_F5_ring_sand_real.png')):
        sand = load_rgb(os.path.join(FLOOR_PICS, 'Z2_F5_ring_sand_real.png'))
        grey = sand.mean(axis=2, keepdims=True)
        sand = np.clip(sand * 0.86 + grey * 0.14 + 0.015, 0, 1)    # a little less orange, toward the sheet's pale gold
        save_png(SAND, sand)
        save_png(SAND + '_Normal', normal_from(sand, 9.0, True))
        pad = load_rgb(os.path.join(FLOOR_PICS, 'Z2_F6_knight_pad_real.png'))
        save_png(PADPIC, pad)
        save_png(PADPIC + '_Normal', normal_from(pad, 7.0, False))
    else:
        for name in (SAND, SAND + '_Normal', PADPIC, PADPIC + '_Normal'):
            shipped(name)
    # the ditch's water: murky brown-green, soft ripples (tiling), its normal map from the ripples
    n = 512
    c = (np.arange(n) + 0.5) / n
    U, Vv = np.meshgrid(c, c)
    rip = np.zeros_like(U)
    rnd = np.random.default_rng(1072)
    for _ in range(14):
        kx, ky = rnd.integers(-6, 7), rnd.integers(-6, 7)
        if kx == 0 and ky == 0:
            continue
        rip += np.sin(2 * math.pi * (kx * U + ky * Vv) + rnd.uniform(0, 6.3)) / math.hypot(kx, ky)
    rip = (rip - rip.min()) / (rip.max() - rip.min())
    murk = srgb('#5d6346')
    col = murk[None, None, :] * (0.82 + 0.3 * rip[..., None])
    save_png(WATER_PIC, col)
    save_png(WATER_PIC + '_Normal', normal_from(np.repeat(rip[..., None], 3, axis=2) * 0.35, 6.0, True))
    mud_src = os.path.join(REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Floors', 'Z2', 'Z2_F3_ditch_bed.png')
    if os.path.exists(mud_src):
        mud = load_rgb(mud_src)
        g = mud.mean(axis=2, keepdims=True)
        save_png(MUD, np.clip((mud * 0.5 + g * 0.5) * 0.62 + np.array([.03, .02, 0], np.float32), 0, 1))
    else:
        shipped(MUD)
    # the knights' plinths keep the mover violet (#A99CE8, M_ClockMover): zone 1's stone picture's light and dark in it
    st = load_rgb(tex_path('z1_simple_stone'))
    l = st.mean(axis=2, keepdims=True)
    save_png(MOVER, np.clip(srgb('#A99CE8')[None, None, :] * (0.72 + 0.4 * (l - l.mean()) / max(1e-3, float(l.std()) * 4) + 0.28), 0, 1))
    # the plinth's stone: the cream ashlar a little greyer and less pink (the sheet's pale limestone), its normal map
    ash = load_rgb(ASHLAR + 'Albedo.png')
    g = ash.mean(axis=2, keepdims=True)
    save_png(PLINTH_PIC, np.clip(ash * 0.82 + g * 0.18 - 0.03, 0, 1))
    save_png(PLINTH_PIC + '_Normal', load_rgb(ASHLAR + 'Normal.png'))
    # the knight's wood for its turned foot: a patch of the knight's own picture, mirrored to a seamless 2 x 2 tile
    kn = load_rgb(KNIGHT_PIC)
    x0, y0, x1, y1 = KNIGHT_PATCH
    hgt = kn.shape[0]
    patch = kn[hgt - y1:hgt - y0, x0:x1]          # Blender's pixel rows run from the bottom
    patch = np.concatenate([patch, patch[:, ::-1]], axis=1)
    save_png(KNIGHT_WOOD, np.concatenate([patch, patch[::-1]], axis=0))
    # the boards just over the water: wet, darker, glossier timber
    tim = load_rgb(tex_path('z1_r1095_timber'))
    save_png(WET, np.clip(tim * 0.5 + np.array([0, .01, 0], np.float32), 0, 1))
    # floating straw: zone 1's hay picture, paler and drier
    hay = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', 'Z1', 'Z1_A10_hay_heap', 'z1_simple_hay.png')
    save_png(STRAW, np.clip(load_rgb(hay) * 1.05 + 0.03, 0, 1) if os.path.exists(hay)
             else shade(np.full((8, 8), .5, np.float32), srgb('#d8b866')))
    save_png(GOLD, shade(0.5 + 0.06 * rnd.normal(0, 1, (64, 64)).astype(np.float32), srgb('#d9a84a')))
    flag = os.path.join(FLAGS_DIR, 'Z_FLAG_3_trainer_flag.png')
    if os.path.exists(flag):                     # the cloth alone: the white margin cut away
        f = load_rgb(flag)
        mask = f.min(axis=2) < 0.93
        ys, xs = np.where(mask)
        save_png(FLAGPIC, f[ys.min() + 2:ys.max() - 1, xs.min() + 2:xs.max() - 1])
    else:
        save_png(FLAGPIC, shade(np.full((8, 8), 0.5, np.float32), srgb('#f2ede0')))


def tex_path(kind):
    return os.path.join(TEX_DIR, kind + '.png')


def material(kind):
    m = bpy.data.materials.get(kind)
    if m:
        return m
    m = bpy.data.materials.new(kind)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tx = nt.nodes.new('ShaderNodeTexImage')
    tx.image = bpy.data.images.load(tex_path(kind), check_existing=True)
    nt.links.new(tx.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = ROUGH.get(kind, .8)
    bsdf.inputs['Metallic'].default_value = METAL.get(kind, 0.0)
    return m


# ---------------------------------------------------------------- geometry in the game frame, faces with their outside

def newell(pts):
    n = Vector((0, 0, 0))
    for a, b in zip(pts, pts[1:] + pts[:1]):
        n.x += (a.y - b.y) * (a.z + b.z)
        n.y += (a.z - b.z) * (a.x + b.x)
        n.z += (a.x - b.x) * (a.y + b.y)
    return n


class Part:
    """Faces (game frame points, swatch, a vector pointing out of the solid) for one mesh object."""

    def __init__(self, name):
        self.name = name
        self.faces = []

    def poly(self, pts, sw, out, uvs=None):
        self.faces.append(([p.copy() for p in pts], sw, out.copy(), uvs))

    def box(self, sw, c, ax, ay, az, skip=()):
        for key, n, e1, e2 in (('+x', ax, ay, az), ('-x', -ax, ay, az), ('+y', ay, ax, az), ('-y', -ay, ax, az),
                               ('+z', az, ax, ay), ('-z', -az, ax, ay)):
            if key in skip:
                continue
            fc = c + n
            self.poly([fc - e1 - e2, fc + e1 - e2, fc + e1 + e2, fc - e1 + e2], sw, n)

    def aabb(self, sw, x0, x1, y0, y1, z0, z1, skip=()):
        self.box(sw, V((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), V((x1 - x0) / 2, 0, 0), V(0, (y1 - y0) / 2, 0),
                 V(0, 0, (z1 - z0) / 2), skip)

    def frame_box(self, sw, o, u, n, s, u0, u1, n0, n1, s0, s1, skip=()):
        """A box in a frame (origin o, unit axes u, n, s): u0..u1 x n0..n1 x s0..s1."""
        c = o + u * ((u0 + u1) / 2) + n * ((n0 + n1) / 2) + s * ((s0 + s1) / 2)
        self.box(sw, c, u * ((u1 - u0) / 2), n * ((n1 - n0) / 2), s * ((s1 - s0) / 2), skip)

    def extrude(self, sw, profile, d, caps=(True, True), side_skip=(), cap_sw=None):
        """A convex planar profile swept by d: its caps and sides (side i runs from profile[i] to profile[i + 1])."""
        k = len(profile)
        centre = sum(profile, Vector((0, 0, 0))) / k + d / 2
        if caps[0]:
            self.poly(profile, cap_sw or sw, -d)
        if caps[1]:
            self.poly([p + d for p in profile], cap_sw or sw, d)
        for i in range(k):
            if i in side_skip:
                continue
            a, b = profile[i], profile[(i + 1) % k]
            q = [a, b, b + d, a + d]
            self.poly(q, sw, sum(q, Vector((0, 0, 0))) / 4 - centre)

    def cbox(self, sw, c, ax, ay, az, r, skip=()):
        """A box (centre c, orthogonal half axes ax, ay, az) with every edge chamfered by r - the sheet's soft, thick
        timber and stone (2nd pass). skip drops a face and the chamfers and corners that touch it."""
        hs = [ax.length, ay.length, az.length]
        es = [ax.normalized(), ay.normalized(), az.normalized()]
        r = min(r, 0.45 * min(hs))
        keys = (('-x', '+x'), ('-y', '+y'), ('-z', '+z'))

        def P(co):
            return c + es[0] * co[0] + es[1] * co[1] + es[2] * co[2]

        def skipped(*axsg):
            return any(keys[a][(1 + s) // 2] in skip for a, s in axsg)
        for k in range(3):                      # the six faces, inset by r
            i, j = [a for a in range(3) if a != k]
            for s in (-1, 1):
                if skipped((k, s)):
                    continue
                pts = []
                for si, sj in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    co = [0, 0, 0]
                    co[k], co[i], co[j] = s * hs[k], si * (hs[i] - r), sj * (hs[j] - r)
                    pts.append(P(co))
                self.poly(pts, sw, es[k] * s)
        if r <= 1e-5:
            return
        for i, j in ((0, 1), (0, 2), (1, 2)):  # the twelve chamfers
            t = 3 - i - j
            for si in (-1, 1):
                for sj in (-1, 1):
                    if skipped((i, si), (j, sj)):
                        continue
                    pts = []
                    for st, first in ((-1, True), (1, True), (1, False), (-1, False)):
                        co = [0, 0, 0]
                        co[t] = st * (hs[t] - r)
                        if first:
                            co[i], co[j] = si * hs[i], sj * (hs[j] - r)
                        else:
                            co[i], co[j] = si * (hs[i] - r), sj * hs[j]
                        pts.append(P(co))
                    self.poly(pts, sw, es[i] * si + es[j] * sj)
        for sx in (-1, 1):                      # the eight corners
            for sy in (-1, 1):
                for sz in (-1, 1):
                    if skipped((0, sx), (1, sy), (2, sz)):
                        continue
                    sg = (sx, sy, sz)
                    pts = []
                    for a in range(3):
                        co = [sg[b] * (hs[b] - r) for b in range(3)]
                        co[a] = sg[a] * hs[a]
                        pts.append(P(co))
                    self.poly(pts, sw, es[0] * sx + es[1] * sy + es[2] * sz)

    def caabb(self, sw, x0, x1, y0, y1, z0, z1, r, skip=()):
        self.cbox(sw, V((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), V((x1 - x0) / 2, 0, 0), V(0, (y1 - y0) / 2, 0),
                  V(0, 0, (z1 - z0) / 2), r, skip)

    def frame_cbox(self, sw, o, u, n, s, u0, u1, n0, n1, s0, s1, r, skip=()):
        c = o + u * ((u0 + u1) / 2) + n * ((n0 + n1) / 2) + s * ((s0 + s1) / 2)
        self.cbox(sw, c, u * ((u1 - u0) / 2), n * ((n1 - n0) / 2), s * ((s1 - s0) / 2), r, skip)

    def pillow(self, pts, sw, out, depth, inset, front=None):
        """A convex planar polygon raised by depth along out (unit), its top inset by inset: a stone or slate with
        bevelled edges (2nd pass). front: (edge index, depth down) closes that edge's side further toward the base."""
        top = inset_poly(pts, out, inset)
        top = [p + out * depth for p in (pts if top is None else top)]     # too small to bevel: a plain slab
        self.poly(top, sw, out)
        k = len(pts)
        cen = sum(pts, Vector((0, 0, 0))) / k
        for i in range(k):
            a, b = pts[i], pts[(i + 1) % k]
            q = [a, b, top[(i + 1) % k], top[i]]
            mid = (a + b) / 2
            self.poly(q, sw, (mid - cen).normalized() + out * 0.5)
        if front is not None:
            i, down = front
            a, b = pts[i], pts[(i + 1) % k]
            mid = (a + b) / 2
            self.poly([a, b, b - out * down, a - out * down], sw, (mid - cen).normalized())

    def tris(self):
        return sum(len(f[0]) - 2 for f in self.faces)


def inset_poly(pts, out, r):
    """The convex polygon pts (planar, normal out) with every edge moved r inward, or None where it would collapse."""
    k = len(pts)
    if k < 3 or r <= 0:
        return None
    o = pts[0]
    e1 = None
    for p in pts[1:]:
        if (p - o).length > 1e-6:
            e1 = (p - o).normalized()
            break
    if e1 is None:
        return None
    nn = out.normalized()
    e2 = nn.cross(e1)
    q = [((p - o).dot(e1), (p - o).dot(e2)) for p in pts]
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(q, q[1:] + q[:1])) / 2
    flip = area < 0
    if flip:
        q = q[::-1]
    lines = []
    for i in range(k):
        a, b = q[i], q[(i + 1) % k]
        dx, dy = b[0] - a[0], b[1] - a[1]
        ln = math.hypot(dx, dy)
        if ln < 1e-6:
            return None
        dx, dy = dx / ln, dy / ln
        lines.append(((a[0] - dy * r, a[1] + dx * r), (dx, dy)))
    res = []
    for i in range(k):
        (p1, d1), (p2, d2) = lines[i - 1], lines[i]
        cr = d1[0] * d2[1] - d1[1] * d2[0]
        if abs(cr) < 1e-6:
            res.append(p2)
            continue
        t = ((p2[0] - p1[0]) * d2[1] - (p2[1] - p1[1]) * d2[0]) / cr
        res.append((p1[0] + d1[0] * t, p1[1] + d1[1] * t))
    for (px, py) in res:                       # every new corner must stay r / 2 inside every old edge
        for i in range(k):
            a, b = q[i], q[(i + 1) % k]
            dx, dy = b[0] - a[0], b[1] - a[1]
            ln = math.hypot(dx, dy)
            if ((px - a[0]) * (-dy) + (py - a[1]) * dx) / ln < r * 0.5:
                return None
    if flip:
        res = res[::-1]
    return [o + e1 * x + e2 * y for x, y in res]


def face_uv(pts, sw, rnd):
    """Metres on the face's own plane / TEX_M, U along its longer side (the grain of zone 1's wood runs along U), a
    random offset per face."""
    o = pts[0]
    n = newell(pts)
    e1 = None
    for p in pts[1:]:
        if (p - o).length > 1e-6:
            e1 = (p - o).normalized()
            break
    e2 = n.normalized().cross(e1)
    a = [(p - o).dot(e1) for p in pts]
    b = [(p - o).dot(e2) for p in pts]
    if max(b) - min(b) > max(a) - min(a):
        a, b = b, a
    ou, ov = rnd.uniform(0, 7), rnd.uniform(0, 7)
    return [(x / TEX_M + ou, y / TEX_M + ov) for x, y in zip(a, b)]


def mesh_object(part, col, seed, textured=True):
    """The part as a Blender mesh object (Blender frame), every face turned to its outside, its UVs in metres (or its
    own, slates), a material per picture (textured) named as the picture."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    kinds = []
    for pts, sw, out, uvs in part.faces:
        if newell(pts).length < 1e-9:
            continue
        uvs = list(uvs) if uvs else face_uv(pts, sw, rnd)
        bp = [to_blender(p) for p in pts]
        if newell(bp).dot(to_blender(out)) < 0:
            bp.reverse()
            uvs.reverse()
        f = bm.faces.new([bm.verts.new(p) for p in bp])
        k = KIND[sw]
        if k not in kinds:
            kinds.append(k)
        f.material_index = kinds.index(k)
        for loop, t in zip(f.loops, uvs):
            loop[uv].uv = t
    me = bpy.data.meshes.new(part.name)
    bm.to_mesh(me)
    bm.free()
    if textured:
        for k in kinds:
            me.materials.append(material(k))
    ob = bpy.data.objects.new(part.name, me)
    col.objects.link(ob)
    ob['kinds'] = kinds
    return ob


# ---------------------------------------------------------------- shapes used in several places

def bolts(m, centre, e1, e2, out, half1, half2, size=0.022, rise=0.018):
    """Four round-ish bolt heads at a plate's corners (centre on the plate face, e1 / e2 its axes, out its normal)."""
    for s1 in (-1, 1):
        for s2 in (-1, 1):
            c = centre + e1 * (s1 * half1) + e2 * (s2 * half2) + out * (rise / 2)
            m.cbox('iron', c, e1 * size, out * (rise / 2), e2 * size, 0.0, skip=('-y',))   # 10 triangles a bolt


def boarded(m, x0, x1, y0, y1, z0, z1, post_step=2.0):
    """A boarded rail wrapping a held block x0..x1, y0..y1, z0..z1 (long along x or z): posts at both ends and every
    post_step, three boards and a cap, iron collars. 2nd pass: boards 3 cm out of the block on each side and chamfered,
    a rounded cap timber 7 cm over each side, square posts 6 cm out, bolted iron straps (the sheet's thick timber)."""
    along_x = (x1 - x0) >= (z1 - z0)
    a0, a1 = (x0, x1) if along_x else (z0, z1)
    c0, c1 = (z0, z1) if along_x else (x0, x1)
    t = 0.03

    def put(sw, p0, p1, q0, q1, h0, h1, r=0.0):     # along p, across q
        if along_x:
            m.caabb(sw, p0, p1, h0, h1, q0, q1, r)
        else:
            m.caabb(sw, q0, q1, h0, h1, p0, p1, r)
    h = y1 - y0
    bh = (h - 0.1) / 3
    for i in range(3):
        put('wood', a0 - 0.01, a1 + 0.01, c0 - t, c1 + t, y0 + i * bh + 0.006, y0 + (i + 1) * bh - 0.006, 0.022)
    put('dark', a0 - 0.01, a1 + 0.01, c0 + 0.0, c1 - 0.0, y0 - 0.01, y1 - 0.06)        # the dark backing the joints show
    put('log', a0 - 0.05, a1 + 0.05, c0 - 0.07, c1 + 0.07, y1 - 0.12, y1 + 0.05, 0.055)
    n = max(1, math.ceil((a1 - a0) / post_step))
    across = V(0, 0, 1) if along_x else V(1, 0, 0)
    alongv = V(1, 0, 0) if along_x else V(0, 0, 1)
    for k in range(n + 1):
        p = a0 + (a1 - a0) * k / n
        put('wood2', p - 0.12, p + 0.12, c0 - 0.06, c1 + 0.06, y0 - 0.02, y1 + 0.09, 0.035)
        for yc in (y1 - 0.22, y0 + 0.2):
            put('iron', p - 0.145, p + 0.145, c0 - 0.075, c1 + 0.075, yc - 0.07, yc + 0.07, 0.012)
            for side, cq in ((-1, c0 - 0.075), (1, c1 + 0.075)):
                ctr = (alongv * p + across * cq) + V(0, yc, 0)
                bolts(m, ctr, alongv, V(0, 1, 0), across * side, 0.095, 0.035)


def log_z(m, sw, x, y, r, z0, z1, gaps=(), seg=10, bands=None):
    """A round timber along z (centre x, y), broken where gaps (z0, z1) are; 2nd pass: iron bands every `bands` m."""
    cuts = sorted(gaps)
    runs, z = [], z0
    for g0, g1 in cuts:
        if g0 > z:
            runs.append((z, g0))
        z = max(z, g1)
    if z < z1:
        runs.append((z, z1))

    def ring(rr):
        return [V(x + rr * math.cos(2 * math.pi * (i + 0.5) / seg), y + rr * math.sin(2 * math.pi * (i + 0.5) / seg), 0)
                for i in range(seg)]
    prof = ring(r)
    for a, b in runs:
        m.extrude(sw, [p + V(0, 0, a) for p in prof], V(0, 0, b - a))
        if bands:
            k = max(1, int((b - a) / bands))
            for i in range(k):
                zc = a + (b - a) * (i + 0.5) / k
                m.extrude('iron', [p + V(0, 0, zc - 0.06) for p in ring(r + 0.018)], V(0, 0, 0.12))
    return len(runs)


def stone_face_x(m, x, z0, z1, top, y0, rnd, out, depth=0.045, inset=0.035):
    """Stone blocks (0.6 m courses, 0.7 - 1.2 m long) on the plane x = const between z0 and z1, from y0 up to the line
    top(z) (straight), each block clipped by it; 2nd pass: each block a pillow standing depth out, its face inset."""
    y = y0
    row = 0
    while y < max(top(z0), top(z1)) - 0.01:
        z = z0 - (0.45 if row % 2 else 0.0)
        while z < z1:
            za, zb = max(z, z0), min(z + rnd.uniform(0.7, 1.2), z1)
            ya, yb = y, y + 0.6
            poly = [(za, ya), (zb, ya), (zb, yb), (za, yb)]
            poly = clip_below(poly, top)
            if len(poly) >= 3:
                m.pillow([V(x, py, pz) for pz, py in poly], 'stone' if rnd.random() < 0.55 else 'stone2', out, depth, inset)
            z = zb
        y += 0.6
        row += 1


def clip_below(poly, top):
    """Keep the part of a (z, y) polygon under the line y = top(z) (top is straight)."""
    out = []
    k = len(poly)
    for i in range(k):
        a, b = poly[i], poly[(i + 1) % k]
        ina, inb = a[1] <= top(a[0]) + 1e-9, b[1] <= top(b[0]) + 1e-9
        if ina:
            out.append(a)
        if ina != inb:
            fa, fb = a[1] - top(a[0]), b[1] - top(b[0])
            t = fa / (fa - fb)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


# ---------------------------------------------------------------- ③ the ring fence

BAY_L = 2.68     # the fence pieces' chord: 2.66 - 2.69 m (KSB Ring: arcs in pieces of at most 8 degrees on a 20 m circle)
RAILS = (0.55, 1.28)    # 2nd pass: the top rail higher, near the post's top as the sheet draws it


def on_ring(deg):
    a = math.radians(deg)
    return V(N.RING_X + N.RING_R * math.cos(a), 0.0, N.RING_Z + N.RING_R * math.sin(a))


def fence_post(m):
    """2nd pass: a 0.3 m square post (was 0.22) with soft edges and a capped top, bolted iron plates where the rails
    meet it on both faces (KSX_3, the asset sheet's crates and gates)."""
    m.caabb('wood2', -0.15, 0.15, 0.0, 1.66, -0.15, 0.15, 0.04, skip=('-y',))
    m.caabb('wood2', -0.165, 0.165, 1.62, 1.74, -0.165, 0.165, 0.04)
    for y in RAILS:
        for sx in (-1, 1):
            x0, x1 = sorted((sx * 0.15, sx * 0.172))
            m.caabb('iron', x0, x1, y - 0.15, y + 0.15, -0.16, 0.16, 0.008)
            bolts(m, V(sx * 0.172, y, 0), V(0, 0, 1), V(0, 1, 0), V(sx, 0, 0), 0.105, 0.1)


def fence_bay():
    """One bay in its own frame: the post at the origin, the chord along +z (BAY_L), x across. 2nd pass: the rails 0.2
    thick and 0.28 high (were 0.14 x 0.2) with chamfered edges - 4 cm out of the NoClimb box (0.12 x 1.6) on each side -
    so every point of the box is still near them."""
    m = Part(FENCE_BAY)
    fence_post(m)
    for y in RAILS:
        m.caabb('wood', -0.1, 0.1, y - 0.14, y + 0.14, 0.14, BAY_L - 0.14, 0.04)
    return m


def fence_end_post():
    m = Part(FENCE_POST)
    fence_post(m)
    return m


def fence_places():
    """The builder's fence pieces (KSB Ring: Arc(GateN + 20, 360 + GateSE - 5), Arc(GateSE + 5, GateN - 5), skipping a piece
    whose middle is within 0.6 m of the ditch): a bay matrix per piece, an end post where a run stops."""
    bays, posts = [], []
    for a0, a1 in N.FENCE_ARCS:
        n = max(1, math.ceil((a1 - a0) / N.FENCE_STEP_DEG))
        kept = []
        for k in range(n):
            p, q = on_ring(a0 + (a1 - a0) * k / n), on_ring(a0 + (a1 - a0) * (k + 1) / n)
            mid = (p + q) / 2
            kept.append(None if N.DITCH_Z0 - 0.6 < mid.z < N.DITCH_Z1 + 0.6 else (p, q))
        for k, pq in enumerate(kept):
            if pq is None:
                continue
            p, q = pq
            d = q - p
            zd = d.normalized()
            yd = V(0, 1, 0)
            xd = yd.cross(zd)
            M = Matrix.Identity(4)
            for r in range(3):
                M[r][0], M[r][1], M[r][2], M[r][3] = xd[r], yd[r], zd[r] * d.length / BAY_L, p[r]
            bays.append(M)
            if k + 1 >= len(kept) or kept[k + 1] is None:
                R3 = Matrix.Identity(4)
                for r in range(3):
                    R3[r][0], R3[r][1], R3[r][2] = xd[r], yd[r], zd[r]
                posts.append(Matrix.Translation(q) @ R3)
    return bays, posts


# ---------------------------------------------------------------- ③ the mud ditch

def ditch():
    """The two plank sides (KSB "KS ditch side N/S": x -30..30, y -2.5..0, 0.55 deep) wrapped: a body 5 mm out of the
    box, upright boards on the face toward the ditch, posts with iron straps where the builder's planks stand (x -29 +
    2.4 k), a cap over the top. The ramp (a kept floor): its boards over it, a planked body closing its open side.
    2nd pass (KSX_3): upright 0.4 m boards 6 cm thick with soft edges (were flat, lying boards), 0.3 m posts with
    bolted straps, a rounded cap timber along the edge (4 cm over the yard, 16 cm into the ditch), thicker ramp boards."""
    parts = []
    posts = []
    x = N.DITCH_X0 + 1.0
    while x < N.DITCH_X1:
        posts.append(x)
        x += N.DITCH_POST_STEP
    bays = [N.DITCH_X0] + posts + [N.DITCH_X1]
    for side, face, back, into in (('S', N.DITCH_Z0 + 0.05, N.DITCH_Z0 - 0.5, 1.0), ('N', N.DITCH_Z1 - 0.05, N.DITCH_Z1 + 0.5, -1.0)):
        m = Part(DITCH + '_side_' + side)
        zs = lambda a, b: sorted((face + into * a, face + into * b))   # noqa: E731 - depths measured into the ditch
        zb0, zb1 = sorted((back - into * 0.01, face + into * 0.005))
        m.aabb('dark', N.DITCH_X0 - 0.01, N.DITCH_X1 + 0.01, N.DITCH_Y, 0.005, zb0, zb1, skip=('-y',))
        # a hidden rib through the body's middle so the whole of the box reads as inside the model
        m.aabb('wood2', N.DITCH_X0 + 0.1, N.DITCH_X1 - 0.1, N.DITCH_Y + 0.3, -0.3, *zs(-0.3, -0.25))
        m.aabb('log', N.DITCH_X0 - 0.02, N.DITCH_X1 + 0.02, 0.0, 0.016, *zs(-0.57, -0.1))
        back_key = '-z' if into > 0 else '+z'
        for b0, b1 in zip(bays[:-1], bays[1:]):
            k = max(1, round((b1 - b0) / 0.4))
            w = (b1 - b0) / k
            for i in range(k):
                xa = b0 + i * w
                m.caabb('wood', xa + 0.006, xa + w - 0.006, N.DITCH_Y, -0.05, *zs(0.0, 0.06), 0.018, skip=('-y', back_key))
            m.caabb('log', b0 + 0.004, b1 - 0.004, -0.2, 0.04, *zs(-0.12, 0.16), 0.045)
        for px in posts:
            m.caabb('wood2', px - 0.15, px + 0.15, N.DITCH_Y, -0.1, *zs(0.04, 0.17), 0.035, skip=('-y', back_key))
            for sy in (-0.55, -1.85):
                m.caabb('iron', px - 0.18, px + 0.18, sy - 0.08, sy + 0.08, *zs(0.03, 0.19), 0.01)
                fz = zs(0.19, 0.19)[0]
                bolts(m, V(px, sy, fz), V(1, 0, 0), V(0, 1, 0), V(0, 0, into), 0.12, 0.04)
        parts.append(m)
    # the ramp up the north side: x -6 (y -2.5) -> x -14 (y 0), z from DITCH_Z1 - 0.05 - DITCH_RAMP_W to DITCH_Z1 - 0.05
    m = Part(DITCH + '_ramp')
    z1 = N.DITCH_Z1 - 0.05
    z0 = z1 - N.DITCH_RAMP_W
    xa, xb = N.DITCH_RAMP_X1, N.DITCH_RAMP_X0
    lift = 0.015
    prof = [V(xa + 0.05, N.DITCH_Y, z0 - 0.01), V(xa, N.DITCH_Y + lift, z0 - 0.01), V(xb, lift, z0 - 0.01),
            V(xb - 0.02, lift, z0 - 0.01), V(xb - 0.02, N.DITCH_Y, z0 - 0.01)]
    m.extrude('wood2', prof, V(0, 0, z1 - z0 - 0.02), side_skip=(4,), cap_sw='wood2')
    a, b = V(xa, N.DITCH_Y, 0), V(xb, 0.0, 0)
    d = b - a
    u = d.normalized()
    up = V(-u.y, u.x, 0) if u.x > 0 else V(u.y, -u.x, 0)
    if up.y < 0:
        up = -up
    k = math.ceil(d.length / 0.3)
    for i in range(k):
        o = a + d * (i / k)
        m.frame_cbox('wood', o, u, up, V(0, 0, 1), 0.006, d.length / k - 0.006, lift - 0.01, lift + 0.035, z0, z1 - 0.005, 0.014)
    for i in range(1, 4):          # battens on the open side
        p = a + d * (i / 4)
        m.caabb('log', p.x - 0.11, p.x + 0.11, N.DITCH_Y, p.y + lift + 0.02, z0 - 0.08, z0 - 0.01, 0.025, skip=('-y',))
    parts.append(m)
    return parts


# ---------------------------------------------------------------- the forge stair and the roof's landing

def stair_top(z):
    return N.ROOF_Y * (z - N.STAIR_Z0) / (N.STAIR_Z1 - N.STAIR_Z0)


def forge_stair():
    """The stair ramp (KSB "KS forge stair", a kept floor: x 26.5..30, z 24 -> 44, y 0 -> 7, 3.5 deep) as KSX_0 draws it:
    a stone ramp on a stone body. The body runs from the ground to 1.5 cm under the ramp line, out to x 26.29 so the
    rail stands on it; paving slabs 1.5 cm over the ramp; stone blocks on its yard face and its north end (under the
    landing). The rail (SlopeBetween x 26.4, 0.2 wide, 1.1 over the line) boarded; the landing's three rails boarded."""
    rnd = random.Random(1095)
    lift = 0.015
    xw, xe = N.STAIR_X0 - 0.21, N.EAST_X0 - 0.005
    m = Part(STAIR + '_body')
    prof = [V(xw, 0.0, N.STAIR_Z0 - 0.06), V(xw, lift, N.STAIR_Z0 - 0.01), V(xw, N.ROOF_Y + lift, N.STAIR_Z1),
            V(xw, N.ROOF_Y + lift, N.STAIR_Z1 + 0.01), V(xw, 0.0, N.STAIR_Z1 + 0.01)]
    # sides: 0 the foot's nose, 1 the top (paving instead), 2 the top's lip, 3 the north end (blocks instead), 4 the bottom
    m.extrude('mortar', prof, V(xe - xw, 0, 0), caps=(False, True), side_skip=(1, 3, 4))
    top = lambda z: stair_top(z) + lift       # noqa: E731
    stone_face_x(m, xw - 0.002, N.STAIR_Z0 - 0.06, N.STAIR_Z1 + 0.01, top, 0.0, rnd, V(-1, 0, 0))
    m.poly([V(xw, 0, N.STAIR_Z1 + 0.012), V(xe, 0, N.STAIR_Z1 + 0.012), V(xe, N.ROOF_Y + lift, N.STAIR_Z1 + 0.012),
            V(xw, N.ROOF_Y + lift, N.STAIR_Z1 + 0.012)], 'mortar', V(0, 0, 1))
    y = 0.0
    row = 0
    while y < N.ROOF_Y:                                   # the north end under the landing
        x = xw - (0.4 if row % 2 else 0.0)
        while x < xe:
            xa, xb = max(x, xw), min(x + rnd.uniform(0.7, 1.2), xe)
            yb = min(y + 0.6, N.ROOF_Y + lift)
            m.pillow([V(xa, y, N.STAIR_Z1 + 0.014), V(xb, y, N.STAIR_Z1 + 0.014), V(xb, yb, N.STAIR_Z1 + 0.014),
                      V(xa, yb, N.STAIR_Z1 + 0.014)], 'stone' if rnd.random() < 0.55 else 'stone2', V(0, 0, 1), 0.04, 0.035)
            x = xb
        y += 0.6
        row += 1
    # paving: two slabs across, 1 m along the slope
    a, b = V(0, lift, N.STAIR_Z0), V(0, N.ROOF_Y + lift, N.STAIR_Z1)
    d = b - a
    k = math.ceil(d.length / 1.0)
    up = V(0, d.z, -d.y).normalized()
    for i in range(k):
        p0, p1 = a + d * (i / k), a + d * ((i + 1) / k)
        cuts = [xw, (xw + xe) / 2 + (0.15 if i % 2 else -0.15), xe]
        for xa, xb in zip(cuts[:-1], cuts[1:]):
            m.pillow([V(xa, p0.y, p0.z), V(xb, p0.y, p0.z), V(xb, p1.y, p1.z), V(xa, p1.y, p1.z)],
                     'paving', up, 0.018, 0.028)
    parts = [m]
    # the rail: in its slab's frame (u along the slope, n its up, s across)
    r = Part(STAIR + '_rail')
    A, B = V(N.STAIR_RAIL_X, 0.0, N.STAIR_Z0), V(N.STAIR_RAIL_X, N.ROOF_Y, N.STAIR_Z1)
    u = (B - A).normalized()
    n = V(0, u.z, -u.y)
    s = V(1, 0, 0)
    L = (B - A).length
    H = N.STAIR_RAIL_H
    bh = (H - 0.08) / 3
    # 2nd pass: boards 0.26 thick (were 0.22), a rounded cap timber 0.32 wide, 0.28 posts, bolted straps
    for i in range(3):
        r.frame_cbox('wood', A, u, n, s, -0.01, L + 0.01, i * bh + 0.006, (i + 1) * bh - 0.006, -0.13, 0.13, 0.022)
    r.frame_box('dark', A, u, n, s, -0.01, L + 0.01, 0.0, H - 0.06, -0.1, 0.1)
    r.frame_cbox('log', A, u, n, s, -0.05, L + 0.05, H - 0.12, H + 0.06, -0.16, 0.16, 0.055)
    kp = math.ceil(L / 2.5)
    for i in range(kp + 1):
        c = L * i / kp
        r.frame_cbox('wood2', A, u, n, s, c - 0.13, c + 0.13, -0.05, H + 0.1, -0.15, 0.15, 0.035)
        for hc in (H - 0.24, 0.24):
            r.frame_cbox('iron', A, u, n, s, c - 0.155, c + 0.155, hc - 0.07, hc + 0.07, -0.165, 0.165, 0.012)
            for side in (-1, 1):
                bolts(r, A + u * c + n * hc + s * (side * 0.165), u, n, s * side, 0.1, 0.035)
    parts.append(r)
    # the landing's rails (KSB "KS roof landing rail W / N / S")
    w = Part(STAIR + '_landing_rails')
    boarded(w, N.LAND_X0, N.LAND_X0 + 0.2, N.ROOF_Y, N.ROOF_Y + N.PARAPET, N.LAND_Z0, N.LAND_Z1)
    boarded(w, N.LAND_X0, N.EAST_X0, N.ROOF_Y, N.ROOF_Y + N.PARAPET, N.LAND_Z1 - 0.2, N.LAND_Z1)
    boarded(w, N.EAST_X0, N.CAT_X0, N.ROOF_Y, N.ROOF_Y + N.PARAPET, N.LAND_Z0, N.LAND_Z0 + 0.2)
    parts.append(w)
    return parts


# ---------------------------------------------------------------- ④ the forge roof

def slope_frame(top, eave):
    """u from the ridge line down to the eave line (both (x, y)), n its outward up, L its length."""
    a, b = V(top[0], top[1], 0), V(eave[0], eave[1], 0)
    d = b - a
    u = d.normalized()
    n = V(-u.y, u.x, 0)
    if n.y < 0:
        n = -n
    return a, u, n, d.length


def slates(m, top, eave, z0, z1, holes, rnd, extra=0.0):
    """2nd pass (KSX_4's big, thick slates): courses 0.45 m down the slope, tiles 0.5 m along z with 3 cm gaps, every
    other course half a tile over; each tile a bevelled slab 2.6 - 3.2 cm thick laid as a shingle - its underside 1.2 cm
    over the slab at the upper edge and 3 cm at the lower (top at most about 6 cm over the judgment surface), its
    lower edge closed down to the underlay."""
    a, u, n, L = slope_frame(top, eave)
    L += extra
    courses = math.ceil(L / 0.45)
    step = L / courses
    tiles = 0
    zz = V(0, 0, 1)
    for c in range(courses):
        u0, u1 = c * step, (c + 1) * step
        z = z0 - (0.25 if c % 2 else 0.0)
        while z < z1:
            za, zb = max(z, z0) + 0.015, min(z + 0.5, z1) - 0.015
            mid = a + u * ((u0 + u1) / 2)
            hit = any(h[0] - 0.05 < mid.x < h[1] + 0.05 and h[2] - 0.05 < (za + zb) / 2 < h[3] + 0.05 for h in holes)
            if zb - za > 0.08 and not hit:
                sw = ('slateA', 'slateB', 'slateC')[min(2, int(rnd.random() * 3.2))]
                h0, h1 = 0.012, 0.03
                tilt = (h1 - h0) / (u1 - u0 - 0.01)
                # the shingle's own plane: through the upper edge at h0, the lower at h1
                p00 = a + u * (u0 + 0.005) + n * h0
                p10 = a + u * (u1 - 0.005) + n * h1
                out = (n - u * tilt).normalized()
                slate(m, (p00 + p10) / 2 + zz * ((za + zb) / 2), zz, (p00 - p10).normalized(), out, zb - za,
                      (p00 - p10).length, 0.026 + rnd.uniform(0, 0.006), rnd.randrange(8), rnd.random() < 0.5, h1 - 0.008)
                tiles += 1
            z += 0.5
    # a dark underlay 8 mm over the slab: the dressing hides the slab, and the tiles' gaps would show the roof's inside
    m.poly([a + n * 0.008 + zz * z0, a + u * L + n * 0.008 + zz * z0, a + u * L + n * 0.008 + zz * z1, a + n * 0.008 + zz * z1], 'under', n)
    # R1072 (12-13, the user: "밑에서 보면 기와가 뚫려있어"): the underlay seen from below too - the dressing hides the
    # code roof under it, and a face only drawn from above let the sky through between the slates' edges
    m.poly([a + n * 0.004 + zz * z0, a + u * L + n * 0.004 + zz * z0, a + u * L + n * 0.004 + zz * z1, a + n * 0.004 + zz * z1], 'under', -n)
    return tiles


def slate(m, centre, a, b, c, w, d, t, cell, flip, drop):
    """3rd pass: one slate as zone 1 makes them (r1095_common.Mesh.slates) - its lower corners cut, its top a chamfer in
    from the underside, the top showing zone 1's slate atlas face `cell` inside its band, the chamfers the band; the back
    edge (under the next course) left open; the foot closed `drop` down toward the underlay. centre: the underside's
    middle, a across, b up the roof, c out."""
    nx, ny = SLATE_CELLS
    mg = SLATE_MARGIN
    k1, e = min(.055, w * .12), min(.016, t * .45)
    ring = [(-w / 2 + k1, -d / 2), (w / 2 - k1, -d / 2), (w / 2, -d / 2 + k1), (w / 2, d / 2), (-w / 2, d / 2), (-w / 2, -d / 2 + k1)]
    lo = [centre + a * x + b * y for x, y in ring]
    top = inset_poly(lo, c, e) or lo
    hi = [p + c * t for p in top]
    u0, v0 = (cell % nx) / nx, (cell // nx) / ny

    def uv(p, ww, dd, mm):
        x, y = (p - centre).dot(a), (p - centre).dot(b)
        U = mm + (1 - 2 * mm) * (x + ww / 2) / ww
        V = mm + (1 - 2 * mm) * (y + dd / 2) / dd
        return (u0 + (1 - U if flip else U) / nx, v0 + V / ny)
    luv = [uv(p, w, d, 0.0) for p in lo]
    huv = [uv(p, w - 2 * e, d - 2 * e, mg) for p in top]
    m.poly(hi, 'slateA', c, huv)
    for i in range(6):
        if i == 3:                                   # the back edge, under the next course
            continue
        j = (i + 1) % 6
        mid = (lo[i] + lo[j]) / 2
        m.poly([lo[i], lo[j], hi[j], hi[i]], 'slateA', (mid - centre).normalized() + c * 0.5, [luv[i], luv[j], huv[j], huv[i]])
    m.poly([lo[0], lo[1], lo[1] - c * drop, lo[0] - c * drop], 'slateA', -b,
           [luv[0], luv[1], (luv[1][0], v0 + 0.002), (luv[0][0], v0 + 0.002)])


def forge_roof():
    """KSX_4: blue-grey slates on both slopes, round timbers along the eaves and the catwalk's west edge, the catwalk's
    boards over its (kept) deck with skirts and iron brackets, its east rail boarded, the ridge cap timbered with iron
    straps, the gutter's lip and cross walls in stone, its floor in slabs, the sweep's ladders orange. No gables: the roof
    runs into the south bar (z 18) and the wing-end tower (z 82). 2nd pass: everything thicker and soft-edged - big
    bevelled slates, 0.36 m logs with iron bands, chamfered catwalk planks with nail heads, a heavier east rail, a timber
    ridge with side boards and a 0.52 m log, the gutter in pillowed blocks with a coping, round ladder rungs."""
    rnd = random.Random(1212)
    parts = []
    holes = [(N.CHIM_X - N.CHIM_W / 2, N.CHIM_X + N.CHIM_W / 2, cz - N.CHIM_W / 2, cz + N.CHIM_W / 2) for cz in N.CHIMNEY_Z]
    w = Part(ROOF + '_slates_W')
    tiles = slates(w, (N.CAT_X0, N.ROOF_Y), (N.GUTTER_X1, N.EAVE_Y), N.WING_Z0, N.WING_Z1, [], rnd)
    gaps = [(cz - 0.65, cz + 0.65) for cz in N.CHIMNEY_Z]
    # the catwalk's west timber: 0.36 m, its east side 1 cm short of the walkway (x 34), 10 cm over it
    log_z(w, 'log', N.CAT_X0 - 0.19, N.ROOF_Y - 0.08, 0.18, N.WING_Z0, N.WING_Z1, gaps, bands=2.2)
    parts.append(w)
    e = Part(ROOF + '_slates_E')
    tiles += slates(e, (N.CAT_X1, N.ROOF_Y), (N.EAST_X1, N.EAVE_Y), N.WING_Z0, N.WING_Z1, holes, rnd, extra=0.3)
    log_z(e, 'log', N.EAST_X1 + 0.15, N.EAVE_Y - 0.2, 0.21, N.WING_Z0 - 0.05, N.WING_Z1 + 0.05, bands=2.5)
    parts.append(e)
    # the catwalk (KSB "KS ridge catwalk", kept floor x 34..36, top 7, 0.4 deep; z 47..82 - its south 3 m are the landing)
    c = Part(ROOF + '_catwalk')
    z = N.LAND_Z1
    while z < N.CAT_Z1 - 0.01:
        zb = min(z + 0.3, N.CAT_Z1)
        c.caabb('wood', N.CAT_X0 - 0.01, N.CAT_X1 + 0.01, N.ROOF_Y - 0.035, N.ROOF_Y + 0.014, z + 0.004, zb - 0.004, 0.012)
        for nx in (N.CAT_X0 + 0.12, N.CAT_X0 + 1.0, N.CAT_X1 - 0.3):           # nail heads, 2 per joist
            for nz in (z + 0.08, zb - 0.08):
                c.poly([V(nx - 0.018, N.ROOF_Y + 0.0145, nz - 0.018), V(nx + 0.018, N.ROOF_Y + 0.0145, nz - 0.018),
                        V(nx + 0.018, N.ROOF_Y + 0.0145, nz + 0.018), V(nx - 0.018, N.ROOF_Y + 0.0145, nz + 0.018)],
                       'iron', V(0, 1, 0))
        z = zb
    c.aabb('dark', N.CAT_X0 + 0.02, N.CAT_X1 - 0.02, N.ROOF_Y + 0.003, N.ROOF_Y + 0.006, N.LAND_Z1, N.CAT_Z1)
    for x0, x1 in ((N.CAT_X0 - 0.07, N.CAT_X0 - 0.01), (N.CAT_X1 + 0.01, N.CAT_X1 + 0.07)):
        c.caabb('wood2', x0, x1, N.ROOF_Y - N.DECK_T - 0.04, N.ROOF_Y + 0.02, N.LAND_Z1, N.CAT_Z1 + 0.01, 0.018)
    z = N.LAND_Z1 + 1.0
    while z < N.CAT_Z1:
        for x0, x1, sx in ((N.CAT_X0 - 0.12, N.CAT_X0 - 0.06, -1), (N.CAT_X1 + 0.06, N.CAT_X1 + 0.12, 1)):
            c.caabb('iron', x0, x1, N.ROOF_Y - 0.36, N.ROOF_Y + 0.03, z - 0.13, z + 0.13, 0.012)
            bolts(c, V(x1 if sx > 0 else x0, N.ROOF_Y - 0.17, z), V(0, 0, 1), V(0, 1, 0), V(sx, 0, 0), 0.08, 0.12)
        z += 2.0
    boarded(c, N.CAT_X1 - 0.15, N.CAT_X1, N.ROOF_Y, N.ROOF_Y + N.PARAPET, N.LAND_Z1, N.CAT_Z1)
    parts.append(c)
    # the ridge cap south of the landing (KSB "KS ridge cap": x 34..36, y 6..7.8, z 18..44)
    x0, x1, y0, y1, z0, z1 = N.RIDGE_CAP
    rc = Part(ROOF + '_ridge_cap')
    rc.caabb('wood2', x0 - 0.02, x1 + 0.02, y0 - 0.02, y1 + 0.0, z0 - 0.02, z1 + 0.02, 0.06)
    rc.aabb('wood2', (x0 + x1) / 2 - 0.1, (x0 + x1) / 2 + 0.1, y0 + 0.3, y1 - 0.3, z0 + 0.2, z1 - 0.2)    # hidden rib
    for xs, sx in ((x0 - 0.02, -1), (x1 + 0.02, 1)):                                # side boards over the slopes
        for b0, b1 in ((N.ROOF_Y - 0.05, N.ROOF_Y + 0.36), (N.ROOF_Y + 0.36, y1 - 0.02)):
            xa, xb = sorted((xs, xs + sx * 0.045))
            zb = z0
            while zb < z1 - 0.01:
                ze = min(zb + 2.6, z1)
                rc.caabb('wood', xa, xb, b0 + 0.006, b1 - 0.006, zb + 0.005, ze - 0.005, 0.016)
                zb = ze
    log_z(rc, 'log', (x0 + x1) / 2, y1 - 0.02, 0.26, z0 - 0.04, z1 + 0.02, seg=12)
    z = z0 + 1.5
    while z < z1 - 0.5:
        rc.caabb('iron', x0 - 0.07, x1 + 0.07, y0 + 0.9, y1 + 0.03, z - 0.08, z + 0.08, 0.012)
        rc.extrude('iron', [V((x0 + x1) / 2 + 0.28 * math.cos(2 * math.pi * (i + 0.5) / 12),
                              y1 - 0.02 + 0.28 * math.sin(2 * math.pi * (i + 0.5) / 12), z - 0.08) for i in range(12)], V(0, 0, 0.16))
        for sx in (-1, 1):
            bolts(rc, V(x1 + 0.07 if sx > 0 else x0 - 0.07, N.ROOF_Y + 0.45, z), V(0, 0, 1), V(0, 1, 0), V(sx, 0, 0), 0.04, 0.2)
        z += 3.0
    parts.append(rc)
    # the gutter: the lip (x 30..30.2, 1 m, z 44..82) and the three cross walls in stone blocks, its floor in slabs
    gu = Part(ROOF + '_gutter')
    z, k = N.LAND_Z0, 0
    while z < N.WING_Z1 - 0.01:
        zb = min(z + 0.8, N.WING_Z1)
        sw = 'stone' if k % 2 else 'stone2'
        gu.caabb(sw, N.EAST_X0 - 0.04, N.EAST_X0 + 0.25, N.EAVE_Y - 0.01, N.EAVE_Y + N.LIP - 0.06, z + 0.006, zb - 0.006, 0.035, skip=('-y',))
        gu.caabb('stone' if k % 2 == 0 else 'stone2', N.EAST_X0 - 0.07, N.EAST_X0 + 0.28, N.EAVE_Y + N.LIP - 0.07,
                 N.EAVE_Y + N.LIP + 0.04, z + 0.006, zb - 0.006, 0.03)                   # the coping
        z, k = zb, k + 1
    for gz in N.GUTTER_WALLS:
        xm = (N.EAST_X0 + 0.2 + N.GUTTER_X1 + 0.11) / 2
        for xa, xb, sw in ((N.EAST_X0 + 0.2, xm, 'stone'), (xm, N.GUTTER_X1 + 0.11, 'stone2')):
            gu.caabb(sw, xa + 0.006, xb - 0.006, N.EAVE_Y - 0.01, N.EAVE_Y + 0.75, gz - 0.19, gz + 0.19, 0.035, skip=('-y',))
            gu.caabb('stone2' if sw == 'stone' else 'stone', xa + 0.006, xb - 0.006, N.EAVE_Y + 0.75, N.EAVE_Y + 1.53,
                     gz - 0.19, gz + 0.19, 0.035)
    zz = N.WING_Z0
    while zz < N.WING_Z1 - 0.01:
        zb = min(zz + 1.0, N.WING_Z1)
        xs = [N.EAST_X0 + 0.25, (N.EAST_X0 + N.GUTTER_X1) / 2 + rnd.uniform(-0.2, 0.2), N.GUTTER_X1 + 0.05]
        for xa, xb in zip(xs[:-1], xs[1:]):
            gu.pillow([V(xa, N.EAVE_Y + 0.006, zz), V(xb, N.EAVE_Y + 0.006, zz), V(xb, N.EAVE_Y + 0.006, zb),
                       V(xa, N.EAVE_Y + 0.006, zb)], 'paving', V(0, 1, 0), 0.016, 0.025)
        zz = zb
    parts.append(gu)
    # the sweep's ladders (KSB "KS sweep's ladder", held: slabs 1 m wide, 0.1 over the 60 degree roof) - climb orange
    la = Part(ROOF + '_ladders')
    a, u, n, L = slope_frame((N.GUTTER_X1, N.EAVE_Y), (N.CAT_X0, N.ROOF_Y))
    zv = V(0, 0, 1)
    for cz in N.CHIMNEY_Z:
        for s0, s1 in ((-0.53, -0.36), (0.36, 0.53)):
            la.frame_cbox('orange2', a, u, n, zv, -0.02, L + 0.01, 0.0, 0.17, cz + s0, cz + s1, 0.025)
        k = math.floor(L / 0.3)
        for i in range(1, k + 1):
            c0 = L * i / (k + 1)
            rung = [a + u * (c0 + 0.042 * math.cos(2 * math.pi * j / 8)) + n * (0.11 + 0.042 * math.sin(2 * math.pi * j / 8))
                    + zv * (cz - 0.37) for j in range(8)]
            la.extrude('orange', rung, zv * 0.74)
    parts.append(la)
    return parts, tiles


# ---------------------------------------------------------------- R1072: the ring's floor

SAND_TOP, SAND_FOOT, SPILL_Y, PAD_TOP = 0.0085, 0.002, 0.0018, 0.0105
# heights: over the code's sand strips (top 0.006, covered now) and under every mark - the ring lines (top 0.011), the
# knight shadows (0.014 up), the arrows; the pads 2 mm over the sand. The edge runs down to 2 mm over the paving, so no
# side shows.


def ring_floor():
    """KSX_3's ring: one sand surface on each bank (no 1 m strips, no seams), its edge a soft irregular line just past
    the fence sloping down onto the paving, sand spilt over the paving in small patches outside it; the six landing pads
    as one picture each. UVs: the sand in the world's metres / SAND_M (one picture across every piece), a pad 0..1."""
    rnd = random.Random(1072)
    ph = [rnd.uniform(0, 2 * math.pi) for _ in range(6)]

    def outer(t):
        return (N.RING_R + 0.28 + 0.12 * math.sin(3 * t + ph[0]) + 0.08 * math.sin(7 * t + ph[1])
                + 0.05 * math.sin(13 * t + ph[2]) + 0.03 * math.sin(29 * t + ph[3]))

    def width(t):
        return 0.38 + 0.1 * math.sin(5 * t + ph[4]) + 0.05 * math.sin(11 * t + ph[5])

    def at(t, d, y):
        return V(N.RING_X + d * math.cos(t), y, N.RING_Z + d * math.sin(t))

    def suv(p):
        return (p.x / SAND_M, p.z / SAND_M)

    up = V(0, 1, 0)
    sand = Part(RING_FLOOR + '_sand')
    for sign, zc in ((-1, N.DITCH_Z0 - 0.1), (1, N.DITCH_Z1 + 0.1)):      # under the ditch's cap beams
        rays = []
        for i in range(1440):
            t = math.radians(i * 0.25)
            s = math.sin(t) * sign
            ro = outer(t)
            if s <= 0.0:
                rays.append(None)
                continue
            d0 = abs(zc - N.RING_Z) / s
            if d0 >= ro - 0.01:
                rays.append(None)
                continue
            rays.append((at(t, d0, SAND_TOP), at(t, max(d0, ro - width(t)), SAND_TOP), at(t, ro, SAND_FOOT)))
        for i in range(1440):
            a, b = rays[i], rays[(i + 1) % 1440]
            if a is None or b is None:
                continue
            for q in ([a[0], a[1], b[1], b[0]], [a[1], a[2], b[2], b[1]]):
                if newell(q).length > 1e-7:
                    sand.poly(q, 'sand', up, [suv(p) for p in q])
    # sand spilt over the paving outside the edge, thinning out within 0.8 m
    k = 0
    while k < 90:
        t = rnd.uniform(0, 2 * math.pi)
        d = outer(t) + 0.04 + 0.75 * rnd.random() ** 1.6
        c = at(t, d, SPILL_Y)
        if N.DITCH_Z0 - 0.4 < c.z < N.DITCH_Z1 + 0.4:
            continue
        r = rnd.uniform(0.05, 0.22) * (1.2 - (d - outer(t)) / 0.8)
        pts = []
        for j in range(9):
            a = 2 * math.pi * j / 9 + rnd.uniform(-0.15, 0.15)
            rr = r * rnd.uniform(0.6, 1.25)
            pts.append(V(c.x + rr * math.cos(a), SPILL_Y, c.z + rr * math.sin(a)))
        sand.poly(pts, 'sand', up, [suv(p) for p in pts])
        k += 1
    pads = Part(RING_FLOOR + '_pads')
    h = N.PAD / 2
    for x, z in N.PAD_NORTH + N.PAD_SOUTH:
        q = [V(x - h, PAD_TOP, z - h), V(x + h, PAD_TOP, z - h), V(x + h, PAD_TOP, z + h), V(x - h, PAD_TOP, z + h)]
        pads.poly(q, 'pad', up, [(0, 0), (1, 0), (1, 1), (0, 1)])
    return [sand, pads]


def ditch_water():
    """The ditch filled 0.4 m deep (the pawns wade; the judgment stays the dry floor at -2.5): one water face between
    the boards' inner faces, wall to wall; under the ramp the ramp's model hides it. A wet mud band floats along each
    board wall, its inner edge ragged."""
    rnd = random.Random(10721)
    y = WATER_Y
    z0, z1 = N.DITCH_Z0 + 0.08, N.DITCH_Z1 - 0.08
    up = V(0, 1, 0)
    w = Part(WATER + '_water')
    x = N.DITCH_X0
    while x < N.DITCH_X1 - 1e-6:
        xb = min(x + 5.0, N.DITCH_X1)
        q = [V(x, y, z0), V(xb, y, z0), V(xb, y, z1), V(x, y, z1)]
        w.poly(q, 'water', up, [(p.x / 3.0, p.z / 3.0) for p in q])
        x = xb
    m = Part(WATER + '_mud')
    for zw, sgn in ((z0, 1), (z1, -1)):
        xs = [N.DITCH_X0 + 0.5 * i for i in range(int((N.DITCH_X1 - N.DITCH_X0) / 0.5) + 1)]
        ws = [0.05 + 0.1 * rnd.random() for _ in xs]
        for i in range(len(xs) - 1):
            q = [V(xs[i], y + 0.004, zw), V(xs[i + 1], y + 0.004, zw), V(xs[i + 1], y + 0.004, zw + sgn * ws[i + 1]),
                 V(xs[i], y + 0.004, zw + sgn * ws[i])]
            m.poly(q, 'mud', up, [(p.x / 2.0, p.z / 2.0) for p in q])
    # R1072 2nd: the boards wet a hand over the water (a dark, glossy band on their inner faces) ...
    for zf, sgn in ((N.DITCH_Z0 + 0.114, 1), (N.DITCH_Z1 - 0.114, -1)):
        x = N.DITCH_X0
        while x < N.DITCH_X1 - 1e-6:
            xb = min(x + 2.0, N.DITCH_X1)
            h0, h1 = 0.10 + 0.06 * rnd.random(), 0.10 + 0.06 * rnd.random()
            q = [V(x, y - 0.03, zf), V(xb, y - 0.03, zf), V(xb, y + h1, zf), V(x, y + h0, zf)]
            m.poly(q, 'wet', V(0, 0, sgn), [(p.x / 1.0, (p.y - y) / 1.0) for p in q])
            x = xb
    # ... and a few wisps of straw blown in from the stables, floating in loose clumps
    for _ in range(14):
        cx, cz = rnd.uniform(N.DITCH_X0 + 1, N.DITCH_X1 - 1), rnd.uniform(z0 + 0.3, z1 - 0.3)
        for _ in range(rnd.randint(3, 7)):
            a = rnd.uniform(0, math.pi)
            ln, wd = rnd.uniform(0.18, 0.45), rnd.uniform(0.008, 0.014)
            c = V(cx + rnd.uniform(-0.25, 0.25), y + 0.003 + rnd.uniform(0, 0.004), cz + rnd.uniform(-0.2, 0.2))
            d, sd = V(math.cos(a), 0, math.sin(a)) * (ln / 2), V(-math.sin(a), 0, math.cos(a)) * (wd / 2)
            u0 = rnd.random() * 0.8
            m.poly([c - d - sd, c + d - sd, c + d + sd, c - d + sd], 'straw', up,
                   [(u0, 0.0), (u0 + 0.2, 0.0), (u0 + 0.2, 0.02), (u0, 0.02)])
    return [w, m]


def plinth_tier(m, r, y0, y1, blocks, rnd, top_open=False):
    """One round tier of the sheet's plinth: `blocks` curved stone blocks round it, soft chamfers, a groove between
    each, the top a disc (open under the next tier: still closed, the next tier covers it)."""
    # R1072 2nd: real stone - each block one whole ashlar block of the picture (its chiselled face, rounded rim, its
    # own shade), joints 2 cm of mortar (the picture's joint), no coloured gap
    ch, back = 0.035, 0.03
    gap = 0.011 / r
    jt = ASHLAR_JOINT
    joint_uv = [((jt[0] + (jt[1] - jt[0]) * a) / 2048.0, 1 - (jt[2] + (jt[3] - jt[2]) * b) / 1024.0)
                for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))]
    picks = [(ri, bi) for ri in range(4) for bi in range(5)]
    rnd.shuffle(picks)
    sub = 4
    rows = [(y0, r - ch), (y0 + ch, r), (y1 - ch, r), (y1, r - ch)]
    for i in range(blocks):
        a0 = 2 * math.pi * i / blocks + gap
        a1 = 2 * math.pi * (i + 1) / blocks - gap
        angs = [a0 + (a1 - a0) * k / sub for k in range(sub + 1)]
        def pt(a, row, inset=0.0):
            yy, rr = row
            return V(rr * math.cos(a) - inset * math.cos(a), yy, rr * math.sin(a) - inset * math.sin(a))
        ri, bi = picks[i % len(picks)]
        (bx0, bx1), (by0, by1) = ASHLAR_BLOCKS[ri][bi], ASHLAR_ROWS[ri]
        if rnd.random() < 0.5:
            bx0, bx1 = bx1, bx0                    # mirrored now and then, so no two read the same

        def buv(a, yy, bx0=bx0, bx1=bx1, by0=by0, by1=by1, a0=a0, a1=a1):
            t = (a - a0) / (a1 - a0)
            h = (yy - y0) / (y1 - y0)
            return ((bx0 + (bx1 - bx0) * t) / 2048.0, 1 - (by1 + (by0 - by1) * h) / 1024.0)
        for k in range(sub):
            for j in range(3):
                q = [pt(angs[k], rows[j]), pt(angs[k + 1], rows[j]), pt(angs[k + 1], rows[j + 1]), pt(angs[k], rows[j + 1])]
                mid = (angs[k] + angs[k + 1]) / 2
                uvq = [buv(angs[k], rows[j][0]), buv(angs[k + 1], rows[j][0]), buv(angs[k + 1], rows[j + 1][0]),
                       buv(angs[k], rows[j + 1][0])]
                m.poly(q, 'plinth', V(math.cos(mid), 0, math.sin(mid)), uvq)
        for a, sgn in ((a0, -1), (a1, 1)):            # the block's ends, chamfered into the joint
            q = [pt(a, rows[0]), pt(a, rows[3]), pt(a, (y1, r - back)), pt(a, (y0, r - back))]
            m.poly(q, 'plinth', V(-math.sin(a) * sgn, 0, math.cos(a) * sgn), joint_uv)
        # the groove's back
        g0, g1 = a1, 2 * math.pi * (i + 1) / blocks + gap
        q = [V((r - back) * math.cos(g0), y0, (r - back) * math.sin(g0)), V((r - back) * math.cos(g1), y0, (r - back) * math.sin(g1)),
             V((r - back) * math.cos(g1), y1, (r - back) * math.sin(g1)), V((r - back) * math.cos(g0), y1, (r - back) * math.sin(g0))]
        m.poly(q, 'plinth', V(math.cos((g0 + g1) / 2), 0, math.sin((g0 + g1) / 2)), joint_uv)
    seg = blocks * sub
    top = [V((r - ch) * math.cos(2 * math.pi * k / seg), y1, (r - ch) * math.sin(2 * math.pi * k / seg)) for k in range(seg)]
    # the top: laid slabs (the picture flat, 4 m x 2 m a repeat), shifted per tier
    off = rnd.random()
    m.poly(top, 'plinth', V(0, 1, 0), [(p.x / 4.0 + off, p.z / 2.0 + off) for p in top])
    if BAND:                                       # the look to show: a thin violet inlay under the top's chamfer
        for k in range(seg):
            a, b = 2 * math.pi * k / seg, 2 * math.pi * (k + 1) / seg
            rr = r + 0.004
            q = [V(rr * math.cos(a), y1 - 0.11, rr * math.sin(a)), V(rr * math.cos(b), y1 - 0.11, rr * math.sin(b)),
                 V(rr * math.cos(b), y1 - 0.07, rr * math.sin(b)), V(rr * math.cos(a), y1 - 0.07, rr * math.sin(a))]
            m.poly(q, 'mover', V(math.cos((a + b) / 2), 0, math.sin((a + b) / 2)))


def knight_plinth():
    """R1072 (12-16, the user: "광장의 전투말이 바닥이랑 같이 붙어서 움직이는 점" -> "받침을 체스말 굽으로"): the knight's
    two tiers - the step (3.6 m, 0.5 high) and the top (2.6 m, to 1.0) the pawns ride on - are no longer cream stone
    blocks (they read as a piece of the yard's floor flying off with the knight) but the chess piece's own turned wooden
    foot, in the knight's wood, with iron hoops and turned beads: one piece leaps. Same two parts as before, each riding
    its code tier (KnightStablesDressing), drawn within a centimetre of the tiers' colliders so a pawn on the step or the
    top stands on what it sees. The stone build (plinth_tier) is kept below, unused. Origin: the home pad's centre."""
    step = Part(PLINTH + '_step')
    turned(step, [(1.70, 0.0), (1.77, 0.012), (1.80, 0.045), (1.80, 0.085), ('hoop', 0.085, 0.165), (1.80, 0.165),
                  (1.80, 0.29), ('bead', 0.29, 0.35), (1.80, 0.35), (1.80, 0.44), (1.785, 0.475), (1.75, 0.495),
                  (1.71, 0.5), (1.24, 0.5)])
    # 12-16 (the user, from under a leaping knight: "바닥이 안그려졌어"): the step's underside closed - a turned ring has
    # no bottom, and in the air one sees up into the hollow foot
    rim = [(1.70 * math.cos(2 * math.pi * k / FOOT_SEG), 1.70 * math.sin(2 * math.pi * k / FOOT_SEG)) for k in range(FOOT_SEG)]
    for k in range(FOOT_SEG):   # a fan of triangles (an n-gon keeps the FBX from carrying the step's tangents)
        tri = [V(0.0, 0.0, 0.0), V(rim[k][0], 0.0, rim[k][1]), V(rim[(k + 1) % FOOT_SEG][0], 0.0, rim[(k + 1) % FOOT_SEG][1])]
        step.poly(tri, 'foot', V(0, -1, 0), [(q.x / TEX_M, q.z / TEX_M) for q in tri])
    top = Part(PLINTH + '_top')
    turned(top, [(1.29, 0.5), (1.30, 0.52), (1.30, 0.6), ('hoop', 0.6, 0.67), (1.30, 0.67), (1.30, 0.8),
                 ('bead', 0.8, 0.85), (1.30, 0.85), (1.30, 0.94), (1.285, 0.975), (1.25, 0.995), (1.21, 1.0), (0.0, 1.0)])
    return [step, top]


FOOT_SEG = 64                                   # sides round a turned tier


def turned(m, profile):
    """A lathe-turned ring from a (radius, height) profile bottom to top, round the y axis. ('hoop', y0, y1): an iron
    band 1 cm proud with a lip at each edge; ('bead', y0, y1): a half-round wooden bead 1 cm proud (both on the
    radius just before). UVs: the wood picture round the ring in metres (one picture TEX_M across), up its profile;
    the last flat ring (or disc) in the plane."""
    seg = FOOT_SEG
    ring = [(math.cos(2 * math.pi * k / seg), math.sin(2 * math.pi * k / seg)) for k in range(seg + 1)]
    pts, kinds = [], []
    r_last = None
    for p in profile:
        if isinstance(p[0], str):
            kind, y0, y1 = p
            rr = r_last
            if kind == 'hoop':
                for r_, y_ in ((rr + .006, y0), (rr + .011, y0 + .006), (rr + .009, y0 + .012), (rr + .009, y1 - .012),
                               (rr + .011, y1 - .006), (rr + .006, y1), (rr, y1)):
                    pts.append((r_, y_))
                    kinds.append('iron')
            else:
                h = (y1 - y0) / 2
                for k in range(1, 8):
                    a = math.pi * k / 8
                    pts.append((rr + .012 * math.sin(a), y0 + h - h * math.cos(a)))
                    kinds.append('foot')
                pts.append((rr, y1))
                kinds.append('foot')
            continue
        pts.append(p)
        kinds.append('foot')
        r_last = p[0]
    v = 0.0
    for i in range(len(pts) - 1):
        (r0, y0), (r1, y1) = pts[i], pts[i + 1]
        dv = math.hypot(r1 - r0, y1 - y0)
        if dv < 1e-6:
            continue
        sw = kinds[i + 1]
        flat = abs(y1 - y0) < 1e-6
        for k in range(seg):
            (c0, s0), (c1, s1) = ring[k], ring[k + 1]
            q = [V(r0 * c0, y0, r0 * s0), V(r0 * c1, y0, r0 * s1), V(r1 * c1, y1, r1 * s1), V(r1 * c0, y1, r1 * s0)]
            if r1 < 1e-6:
                q = q[:2] + [V(0, y1, 0)]
            if flat:
                uvs = [(p.x / TEX_M, p.z / TEX_M) for p in q]
            else:
                rm = (r0 + r1) / 2
                u0, u1 = 2 * math.pi * rm * k / seg / TEX_M, 2 * math.pi * rm * (k + 1) / seg / TEX_M
                uvs = [(u0, v / TEX_M), (u1, v / TEX_M), (u1, (v + dv) / TEX_M), (u0, (v + dv) / TEX_M)][:len(q)]
            mid = 2 * math.pi * (k + .5) / seg
            out = V(0, 1, 0) if flat else V((y1 - y0) * math.cos(mid), r0 - r1, (y1 - y0) * math.sin(mid))
            m.poly(q, sw, out, uvs)
        v += dv


def flag_pole():
    """The trainer's flag pole (KSB Flag: 0.1 m, 3.8 m): a turned wooden pole, an iron shoe at its foot, a gold ball
    on top. Origin: its foot."""
    m = Part(FLAG_POLE)
    log_z_up(m, 'wood', 0.0, 0.0, 0.05, 0.08, 3.8, 10)
    log_z_up(m, 'iron', 0.0, 0.0, 0.065, 0.0, 0.25, 10)
    ball(m, 'gold', V(0, 3.86, 0), 0.075, 8, 6)
    return [m]


def log_z_up(m, sw, x, z, r, y0, y1, seg):
    ring = [(math.cos(2 * math.pi * k / seg), math.sin(2 * math.pi * k / seg)) for k in range(seg)]
    for k in range(seg):
        (c0, s0), (c1, s1) = ring[k], ring[(k + 1) % seg]
        q = [V(x + r * c0, y0, z + r * s0), V(x + r * c1, y0, z + r * s1), V(x + r * c1, y1, z + r * s1), V(x + r * c0, y1, z + r * s0)]
        m.poly(q, sw, V((c0 + c1) / 2, 0, (s0 + s1) / 2))
    m.poly([V(x + r * c, y1, z + r * s) for c, s in ring], sw, V(0, 1, 0))
    m.poly([V(x + r * c, y0, z + r * s) for c, s in ring], sw, V(0, -1, 0))


def ball(m, sw, c, r, seg, rings):
    for i in range(rings):
        t0, t1 = math.pi * i / rings - math.pi / 2, math.pi * (i + 1) / rings - math.pi / 2
        for k in range(seg):
            a0, a1 = 2 * math.pi * k / seg, 2 * math.pi * (k + 1) / seg
            pts = [c + V(r * math.cos(t) * math.cos(a), r * math.sin(t), r * math.cos(t) * math.sin(a)) for t, a in ((t0, a0), (t0, a1), (t1, a1), (t1, a0))]
            mid = (pts[0] + pts[2]) / 2 - c
            uniq = []
            for p in pts:
                if all((p - u).length > 1e-6 for u in uniq):
                    uniq.append(p)
            if len(uniq) >= 3:
                m.poly(uniq, sw, mid)


def flag_cloth():
    """The trainer's flag cloth (KSB: 0.8 x 0.5, centred 0.45 m off the pole): the Codex cloth picture (Flags/
    Z_FLAG_3) on a cloth cut in 8 x 5, both faces (the wind is the Unity code's: nothing baked). Origin: the cloth's centre.
    When the trainer's warning turns it red the code's red cloth draws again and this hides (the dressing's rule)."""
    m = Part(FLAG_CLOTH)
    nx, ny, w, h, t = 8, 5, 0.8, 0.5, 0.004
    for zz, out in ((t, 1), (-t, -1)):
        for i in range(nx):
            for j in range(ny):
                u0, u1, v0, v1 = i / nx, (i + 1) / nx, j / ny, (j + 1) / ny
                q = [V(-w / 2 + w * u0, -h / 2 + h * v0, zz), V(-w / 2 + w * u1, -h / 2 + h * v0, zz),
                     V(-w / 2 + w * u1, -h / 2 + h * v1, zz), V(-w / 2 + w * u0, -h / 2 + h * v1, zz)]
                uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
                if out < 0:
                    uv = [(1 - a, b) for a, b in uv]
                m.poly(q, 'flag', V(0, 0, out), uv)
    return [m]


def forge_door():
    """The forge's door in the east wing's west face (KSB 'KS forge door': x 30, z 62, 2.4 x 2.8, a black hole): a
    stone frame of pillowed blocks, a heavy lintel timber, a boarded double door with iron straps and ring pulls, shut."""
    rnd = random.Random(1019)
    xf, zc, wd, ht = N.FORGE_DOOR
    m = Part(FORGE_DOOR)
    z0, z1 = zc - wd / 2, zc + wd / 2
    # jambs: four stone blocks each side
    for zs0, zs1 in ((z0 - 0.42, z0), (z1, z1 + 0.42)):
        y = 0.0
        for k in range(4):
            yb = min(y + 0.75, ht)
            m.caabb('stone' if k % 2 else 'stone2', xf - 0.16, xf + 0.02, y + 0.005, yb - 0.005, zs0 + 0.005, zs1 - 0.005, 0.03)
            y = yb
    m.caabb('wood2', xf - 0.2, xf + 0.02, ht, ht + 0.38, z0 - 0.5, z1 + 0.5, 0.035)        # the lintel
    bolts(m, V(xf - 0.2, ht + 0.19, z0 - 0.25), V(0, 0, 1), V(0, 1, 0), V(-1, 0, 0), 0.0, 0.0)
    bolts(m, V(xf - 0.2, ht + 0.19, z1 + 0.25), V(0, 0, 1), V(0, 1, 0), V(-1, 0, 0), 0.0, 0.0)
    # the two leaves: 0.2 m boards, a 1 cm gap in the middle
    for za, zb in ((z0, zc - 0.005), (zc + 0.005, z1)):
        z = za
        while z < zb - 0.01:
            ze = min(z + 0.2, zb)
            m.caabb('dark' if rnd.random() < 0.4 else 'wood', xf - 0.08, xf + 0.01, 0.0, ht, z + 0.004, ze - 0.004, 0.012)
            z = ze
        for y in (0.45, 1.4, 2.35):
            m.caabb('iron', xf - 0.1, xf - 0.08, y - 0.06, y + 0.06, za + 0.06, zb - 0.06, 0.008)
        zr = zb - 0.25 if za < zc else za + 0.25
        ring_pull(m, V(xf - 0.1, 1.25, zr))
    return [m]


def ring_pull(m, c):
    seg = 10
    for k in range(seg):
        a0, a1 = 2 * math.pi * k / seg, 2 * math.pi * (k + 1) / seg
        for r0, r1 in ((0.07, 0.09),):
            q = [c + V(-0.015, r0 * math.sin(a0) - 0.05, r0 * math.cos(a0)), c + V(-0.015, r0 * math.sin(a1) - 0.05, r0 * math.cos(a1)),
                 c + V(-0.015, r1 * math.sin(a1) - 0.05, r1 * math.cos(a1)), c + V(-0.015, r1 * math.sin(a0) - 0.05, r1 * math.cos(a0))]
            m.poly(q, 'iron', V(-1, 0, 0))
    m.caabb('iron', c.x - 0.01, c.x + 0.02, c.y - 0.03, c.y + 0.03, c.z - 0.03, c.z + 0.03, 0.006)


def forge_anvil():
    """KSB 'KS forge anvil' (x 28.6, z 64, 0.6 x 0.9 x 1.1): a banded oak stump and an iron anvil with its horn
    pointing north."""
    m = Part(ANVIL)
    x, z = 28.6, 64.0
    log_z_up(m, 'log', x, z, 0.3, 0.0, 0.55, 12)
    log_z_up(m, 'iron', x, z, 0.31, 0.1, 0.16, 12)
    log_z_up(m, 'iron', x, z, 0.31, 0.42, 0.48, 12)
    m.caabb('iron', x - 0.17, x + 0.17, 0.55, 0.66, z - 0.3, z + 0.3, 0.02)               # foot
    m.caabb('iron', x - 0.09, x + 0.09, 0.66, 0.76, z - 0.2, z + 0.2, 0.015)              # waist
    m.caabb('iron', x - 0.15, x + 0.15, 0.76, 0.9, z - 0.36, z + 0.3, 0.02)               # face
    horn = [V(x - 0.13, 0.9, z + 0.3), V(x + 0.13, 0.9, z + 0.3), V(x, 0.86, z + 0.55)]
    m.poly(horn, 'iron', V(0, 1, 0))
    for a, b in ((0, 2), (2, 1)):
        p, q = horn[a], horn[b]
        m.poly([V(p.x, 0.77, p.z), V(q.x, 0.77, q.z), q, p], 'iron', V((p.x + q.x) / 2 - x, 0, 0.3))
    return [m]


def floor_normals(folder):
    """The sand's and pads' normal maps beside the FBX, imported as normal maps (a .meta written once, kept after)."""
    import shutil
    import uuid
    for k in NORMALS:
        if not os.path.exists(tex_path(k + '_Normal')) or not os.path.exists(os.path.join(folder, k + '.png')):
            continue
        name = k + '_Normal.png'
        shutil.copyfile(tex_path(k + '_Normal'), os.path.join(folder, name))
        meta = os.path.join(folder, name + '.meta')
        if not os.path.exists(meta):
            with open(meta, 'w', encoding='utf-8', newline='\n') as f:
                f.write(NORMAL_META % uuid.uuid4().hex)


NORMAL_META = """fileFormatVersion: 2
guid: %s
TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 1
    sRGBTexture: 0
  bumpmap:
    convertToNormalMap: 0
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  textureType: 1
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
  userData:
  assetBundleName:
  assetBundleVariant:
"""


# ---------------------------------------------------------------- export and places (ks_unity_export.py's way)

def export(objects, name):
    """The FBX (ks_unity_export's settings) and, beside it, the picture of each of its materials; the 1st / 2nd pass's
    atlas (<name>_BaseColor.png and its .meta) taken away - a _BaseColor picture would make the dressing use it alone."""
    import shutil
    folder = os.path.join(OUT_MODELS, name)
    os.makedirs(folder, exist_ok=True)
    for f in os.listdir(folder):
        if f.startswith(name + '_BaseColor.png'):
            os.remove(os.path.join(folder, f))
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_tspace=True,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    kinds = []
    for ob in objects:
        kinds += [k for k in ob['kinds'] if k not in kinds]
    for k in kinds:
        shutil.copyfile(tex_path(k), os.path.join(folder, k + '.png'))
    tris = sum(sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in objects)
    print('z2_r1095: exported %s  %d objects  %d triangles  pictures %s' % (name, len(objects), tris, ', '.join(kinds)))
    return tris


def unity_place(name, M_game):
    u = M_game @ R
    return {'m': 'Z2/' + name, 'x': [round(u[r][c], 5) for r in range(3) for c in range(4)]}


def write_places(places):
    with open(PART_JSON, encoding='utf-8') as f:
        part = json.load(f)
    keys = {'Z2/' + n for n in MINE} | {TRAINER_KEY}
    kept = [p for p in part['places'] if p['m'] not in keys]
    part['places'] = kept + places
    counts = {}
    for p in part['places']:
        counts[p['m']] = counts.get(p['m'], 0) + 1
    part['counts'] = counts
    with open(PART_JSON, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(part, f, indent=0)
    # the merged file: read now (other zones' sessions may have changed it), only this script's entries replaced
    with open(DRESSING, encoding='utf-8') as f:
        merged = json.load(f)
    before = len(merged['places'])
    others = [p for p in merged['places'] if p['m'] not in keys]
    merged['places'] = others + places
    with open(DRESSING, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(merged, f, separators=(',', ':'))
    print('z2_r1095: ks_Z2.json %d places, ks_dressing.json %d -> %d places' % (len(part['places']), before, len(merged['places'])))


# ---------------------------------------------------------------- previews

def atlas_material(img):
    m = bpy.data.materials.new('z2_r1095_atlas')
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    tex.interpolation = 'Closest' if False else 'Linear'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.75
    return m


def flat_material(name, hx, rough=0.8):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    rgb = srgb(hx)
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
    bsdf.inputs['Base Color'].default_value = (*lin, 1.0)
    bsdf.inputs['Roughness'].default_value = rough
    return m


def context_scene(col):
    """What stands round the new models in the game, roughly: the yard and the ring's sand, the forge wing's walls, the
    violet plinths (the mover colour stays), the pads, the flag poles, and zone 2's R1090 models from Resources."""
    def box(name, mat, x0, x1, y0, y1, z0, z1):
        p = Part(name)
        p.aabb('wood', x0, x1, y0, y1, z0, z1)
        ob = mesh_object(p, col, 1, textured=False)
        ob.data.materials.append(mat)
        return ob
    yard, sand, wall, violet, pad, wood, grey = (flat_material('c_yard', '#d9ccb4', 0.9), flat_material('c_sand', '#e4cfa3', 0.95),
                                                 flat_material('c_wall', '#e3d3bb', 0.85), flat_material('c_mover', '#a99ce8', 0.5),
                                                 flat_material('c_pad', '#cfc6b4', 0.85), flat_material('c_wood', '#9b6b3e', 0.8),
                                                 flat_material('c_floor', '#bdb9b1', 0.9))
    box('c_yard_S', yard, -40, 30, -1, 0, 0, N.DITCH_Z0 - 0.5)
    box('c_yard_N', yard, -40, 30, -1, 0, N.DITCH_Z1 + 0.5, 112)
    box('c_yard_E', yard, 26, 40, -1, -0.001, 0, 112)
    box('c_ditch_floor', grey, N.DITCH_X0, N.DITCH_X1, N.DITCH_Y - 1, N.DITCH_Y, N.DITCH_Z0, N.DITCH_Z1)
    for zc0, zc1 in ((N.RING_Z - N.RING_R, N.DITCH_Z0 - 0.5), (N.DITCH_Z1 + 0.5, N.RING_Z + N.RING_R)):
        p = Part('c_sand')
        prof = []
        for i in range(97):
            a = 2 * math.pi * i / 96
            prof.append((N.RING_X + N.RING_R * math.cos(a), N.RING_Z + N.RING_R * math.sin(a)))
        pts = [V(x, 0.003, min(max(z, zc0), zc1)) for x, z in prof]
        p.poly(pts, 'wood', V(0, 1, 0))
        ob = mesh_object(p, col, 1, textured=False)
        ob.data.materials.append(sand)
    box('c_forge', wall, N.EAST_X0, N.EAST_X1, 0, N.EAVE_Y, N.WING_Z0, N.WING_Z1)
    box('c_roof_landing', flat_material('c_rest', '#5dcaa5', 0.8), N.LAND_X0, N.CAT_X1, N.ROOF_Y - 0.4, N.ROOF_Y, N.LAND_Z0, N.LAND_Z1)
    box('c_catwalk_deck', grey, N.CAT_X0, N.CAT_X1, N.ROOF_Y - 0.4, N.ROOF_Y, N.CAT_Z0, N.CAT_Z1)
    for x, z in N.PAD_NORTH + N.PAD_SOUTH:
        box('c_pad', pad, x - 2.5, x + 2.5, 0, 0.01, z - 2.5, z + 2.5)
    for x, z in N.PAD_NORTH:
        for r, y0, y1 in ((N.KN_STEP_D / 2, 0, N.KN_STEP), (N.KN_TOP_D / 2, N.KN_STEP, N.KN_TOP)):
            p = Part('c_plinth')
            p.extrude('wood', [V(x + r * math.cos(2 * math.pi * i / 24), y0, z + r * math.sin(2 * math.pi * i / 24)) for i in range(24)], V(0, y1 - y0, 0))
            ob = mesh_object(p, col, 1, textured=False)
            ob.data.materials.append(violet)
    for (nx, nz), (sx, sz) in zip(N.PAD_NORTH, N.PAD_SOUTH):
        for fx, fz in ((nx - N.PAD / 2 - 0.4, nz + 1.5), (sx + N.PAD / 2 + 0.4, sz - 1.5)):
            box('c_pole', wood, fx - 0.05, fx + 0.05, 0, N.FLAG_POLE_H, fz - 0.05, fz + 0.05)
    # zone 2's R1090 models where ks_Z2.json puts them
    with open(PART_JSON, encoding='utf-8') as f:
        places = json.load(f)['places']
    cache = {}
    for p in places:
        key = p['m']
        name = key.split('/')[-1]
        if name in MINE:
            continue
        folder = os.path.join(REPO, 'Assets', 'Resources', 'KnightStables', 'Models', key)
        if key not in cache:
            before = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), axis_forward='-Z', axis_up='Y',
                                     bake_space_transform=True)
            obs = [o for o in bpy.data.objects if o not in before]
            tex = [f for f in os.listdir(folder) if f.lower().endswith('.png') and 'normal' not in f.lower() and 'metallic' not in f.lower()]
            mat = None
            if tex:
                img = bpy.data.images.load(os.path.join(folder, sorted(tex, key=lambda f: 'basecolor' not in f.lower())[0]))
                mat = atlas_material(img)
            for o in obs:
                if o.type == 'MESH' and mat:
                    o.data.materials.clear()
                    o.data.materials.append(mat)
                for c in list(o.users_collection):
                    c.objects.unlink(o)
            cache[key] = [o for o in obs if o.type == 'MESH']
        x = p['x']
        U = Matrix(((x[0], x[1], x[2], x[3]), (x[4], x[5], x[6], x[7]), (x[8], x[9], x[10], x[11]), (0, 0, 0, 1)))
        W = S @ (U @ R) @ S
        for src in cache[key]:
            o = bpy.data.objects.new(src.name + '_inst', src.data)
            col.objects.link(o)
            o.matrix_world = W @ src.matrix_world


VIEWS = {   # camera, target (game frame), lens; the concept sheet it is set beside
    'ring': ((-24.0, 20.0, 18.0), (2.0, -1.0, 52.0), 28.0, 'KSX_3_training_ring.png'),
    'roof': ((33.2, 9.3, 45.3), (35.4, 6.9, 76.0), 26.0, 'KSX_4_forge_roof.png'),
    'stair': ((8.0, 8.5, 22.0), (30.0, 3.5, 42.0), 30.0, 'KSX_0_overview.png'),
    'ditch': ((-9.0, 3.2, 40.0), (-3.0, -1.5, 52.0), 26.0, 'KSX_3_training_ring.png'),
}


def render(view, res, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = 'Standard'
    if sc.world is None:
        w = bpy.data.worlds.new('sky')
        w.use_nodes = True
        bg = w.node_tree.nodes.get('Background')
        bg.inputs['Color'].default_value = (0.55, 0.72, 0.95, 1.0)
        bg.inputs['Strength'].default_value = 0.9
        sc.world = w
        sun = bpy.data.lights.new('sun', 'SUN')
        sun.energy, sun.angle = 3.2, math.radians(3.0)
        so = bpy.data.objects.new('sun', sun)
        sc.collection.objects.link(so)
        so.rotation_euler = (math.radians(48.0), 0.0, math.radians(35.0))
    (cx, cy, cz), (tx, ty, tz), lens, _ = VIEWS[view]
    cam = bpy.data.cameras.new('cam_' + view)
    cam.lens = lens
    cam.clip_end = 500.0
    ob = bpy.data.objects.new('cam_' + view, cam)
    sc.collection.objects.link(ob)
    loc, tgt = to_blender(V(cx, cy, cz)), to_blender(V(tx, ty, tz))
    ob.location = loc
    ob.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = ob
    out = os.path.join(PREVIEW, 'r1095_%s.png' % view)
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    return out


def pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)


def compare(view, shot, before='v1'):
    """The concept sheet (left, scaled to the shot's height), the 1st pass's shot (preview/v1, when it is there) and
    the shot (right) as one JPG: 'sheet | 1st | 2nd'."""
    sheet = bpy.data.images.load(os.path.join(EXACT, VIEWS[view][3]))
    pic = bpy.data.images.load(shot)
    h = pic.size[1]
    sheet.scale(int(round(sheet.size[0] * h / sheet.size[1])), h)
    gap = np.ones((h, 12, 4), np.float32)
    row = [pixels(sheet), gap]
    first = os.path.join(PREVIEW, before, os.path.basename(shot))
    if os.path.exists(first):
        old = bpy.data.images.load(first)
        old.scale(int(round(old.size[0] * h / old.size[1])), h)
        row += [pixels(old), gap]
    row.append(pixels(pic))
    both = np.concatenate(row, axis=1)
    out = bpy.data.images.new('cmp_' + view, both.shape[1], h, alpha=False)
    out.pixels.foreach_set(both.reshape(-1))
    path = os.path.join(PREVIEW, 'r1095_compare_%s.jpg' % view)
    out.filepath_raw = path
    out.file_format = 'JPEG'
    bpy.context.scene.render.image_settings.quality = 88
    out.save()
    return path


# ---------------------------------------------------------------- main

def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'export': '0', 'render': '1', 'views': 'ring,roof,stair,ditch', 'res': '1280x720', 'samples': '16', 'before': 'v1',
         'groups': 'all'}
    for i in range(0, len(a) - 1, 2):
        o[a[i].lstrip('-').replace('-', '_')] = a[i + 1]
    return o


def main():
    o = args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if o.get('compare_only') == '1':          # the comparison pictures again from the shots already on disk
        for view in o['views'].split(','):
            print('z2_r1095: compared', compare(view, os.path.join(PREVIEW, 'r1095_%s.png' % view), o['before']))
        return
    os.makedirs(PREVIEW, exist_ok=True)
    prepare_textures()
    col = bpy.data.collections.new('Z2_R1095')
    bpy.context.scene.collection.children.link(col)

    bay, post = fence_bay(), fence_end_post()
    bays, posts = fence_places()
    ditch_parts = ditch()
    stair_parts = forge_stair()
    roof_parts, tiles = forge_roof()
    groups = {FENCE_BAY: [bay], FENCE_POST: [post], DITCH: ditch_parts, STAIR: stair_parts, ROOF: roof_parts,
              RING_FLOOR: ring_floor(), WATER: ditch_water(), PLINTH: knight_plinth(), FLAG_POLE: flag_pole(),
              FLAG_CLOTH: flag_cloth(), FORGE_DOOR: forge_door(), ANVIL: forge_anvil()}
    obs = {}
    for name, parts in groups.items():
        obs[name] = []
        for i, p in enumerate(parts):
            ob = mesh_object(p, col, 1095 + i)
            obs[name].append(ob)
    report = {'fence bays': len(bays), 'fence end posts': len(posts), 'slates': tiles,
              'triangles': {n: sum(p.tris() for p in parts) for n, parts in groups.items()}}
    print('z2_r1095:', json.dumps(report))

    places = [unity_place(FENCE_BAY, M) for M in bays] + [unity_place(FENCE_POST, M) for M in posts]
    places += [unity_place(n, Matrix.Identity(4)) for n in (DITCH, STAIR, ROOF, RING_FLOOR, WATER, FORGE_DOOR, ANVIL)]
    places += [unity_place(PLINTH, Matrix.Translation(V(x, 0, z))) for x, z in N.PAD_NORTH]
    for k in range(len(N.PAD_NORTH)):           # the trainer's flags (KSB Flag): north by the pad's west, south by its east
        (nx_, nz_), (sx_, sz_) = N.PAD_NORTH[k], N.PAD_SOUTH[k]
        for fx, fz in ((nx_ - N.PAD / 2 - 0.4, nz_ + 1.5), (sx_ + N.PAD / 2 + 0.4, sz_ - 1.5)):
            places.append(unity_place(FLAG_POLE, Matrix.Translation(V(fx, 0, fz))))
            places.append(unity_place(FLAG_CLOTH, Matrix.Translation(V(fx + 0.45, 1.2, fz))))
    # the trainer on his stand (KSB Trainer -12, 58, the stand's top 1.2): the flag yard's drill instructor (2.4 m in its
    # file) at 1.75 m, facing east to the knights
    tr = Matrix.Translation(V(-12.0, 1.2, 58.0)) @ Matrix.Rotation(math.radians(-90), 4, 'Y') @ Matrix.Scale(0.73, 4)
    places.append({'m': TRAINER_KEY, 'x': [round((tr @ R)[r][c], 5) for r in range(3) for c in range(4)]})
    if o['export'] == '1':
        for name, ob_list in obs.items():
            if o['groups'] == 'all' or name in o['groups'].split(','):
                export(ob_list, name)
                floor_normals(os.path.join(OUT_MODELS, name))
        write_places(places)

    if o['render'] == '1':
        # the fence's library objects stay at the origin: lay the placed copies for the pictures, hide the originals
        for ob in obs[FENCE_BAY] + obs[FENCE_POST]:
            ob.hide_render = True
        for name, mats in ((FENCE_BAY, bays), (FENCE_POST, posts)):
            for M in mats:
                c = bpy.data.objects.new(name + '_place', obs[name][0].data)
                col.objects.link(c)
                c.matrix_world = S @ M @ S
        ctx = bpy.data.collections.new('context')
        bpy.context.scene.collection.children.link(ctx)
        context_scene(ctx)
        w, h = (int(v) for v in o['res'].split('x'))
        for view in o['views'].split(','):
            shot = render(view, (w, h), int(o['samples']))
            print('z2_r1095: rendered', shot, '->', compare(view, shot, o['before']))


main()
