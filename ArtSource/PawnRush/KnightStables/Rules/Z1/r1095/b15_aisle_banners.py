"""R1072 B15 (12-13, the user "깃발 코덱스에 요청해서 모델링"): the two banners at the stall aisle's ends (KnightStablesBuilder.Sheet
①: "KS banner" 1.1 x 2 m at y 4.4, z 11, on the east end wall x = AisleEndX facing west and on the west wall x = BarX0 + Wall
facing east) as models with zone 2's Codex banner (Docs/.../KnightStablesAssets/Flags/Z_FLAG_1_wall_banner.png: cream
cloth, gold border, gold crown, V foot).

  Z1_B15_banner_cloth  the cloths only: a finely divided panel each (10 x 28), cut to the picture's V foot, the picture laid
                       on it; a few soft vertical folds, nothing baked. KnightStablesCloth.cs sways it in Unity (the bottom
                       more than the top, out from the wall, on the obstacle clock).
  Z1_B15_banner_pole   what holds them: a gold pole with knobbed ends over each, the cloth's sleeve round it, two iron
                       brackets to the wall.

Both placed once where they are (identity). KnightStablesCloth.cs switches the builder's banner pieces there off (the
dressing's Banner() rule keeps every "KS banner*" uncovered). Visual only.

    blender -b --factory-startup --python r1095_build.py -- --only b15 --export 1
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

C = K.C
CLOTH = 'z1_r1095_banner'
GOLD = 'z1_r1095_gold'
IRON = 'z1_simple_iron'
FLAG = os.path.join(K.REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Flags', 'Z_FLAG_1_wall_banner.png')

W = 1.1                     # the builder's banner width
TOP = 4.4 + 1.0             # its top (centre 4.4, 2 m high)
OFF = .1                    # cloth off the wall face
POLE_Y, POLE_R, POLE_L = TOP + .05, .028, W + .3
# (wall face x, way out (+1 east / -1 west), z)
BANNERS = [(C.AisleEndX, -1.0, (C.AisleZ0 + C.AisleZ1) * .5), (-40.0 + .5, 1.0, (C.AisleZ0 + C.AisleZ1) * .5)]
VSTART = .677               # where the picture's V foot starts, from the top (fraction of its height)
NX, NY = 10, 28


def make_pictures():
    """z1_r1095_banner: the Codex banner cropped to its cloth, the white outside the V filled with the border's gold (no
    white bleeding in at the V's edges). z1_r1095_gold: the pole's gold."""
    import numpy as np
    im = bpy.data.images.load(FLAG)
    w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1, :, :3]
    bpy.data.images.remove(im)
    ink = a.min(-1) < .9
    ys, xs = np.where(ink)
    a = a[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    white = a.min(-1) > .9
    border = np.median(a[~white][a[~white][:, 2] < .35], 0)        # the gold border's colour
    a[white] = border
    K._save_png(CLOTH, a)
    n = 64
    rng = np.random.default_rng(5)
    g = np.ones((n, n, 3), np.float32) * np.array(K.hexc('#D8A030'), np.float32)
    g *= (1 + .06 * rng.standard_normal((n, n, 1))).astype(np.float32)
    K._save_png(GOLD, g)
    ar = a.shape[0] / a.shape[1]
    print('B15 picture', a.shape, 'height', round(W * ar, 3), 'border', [round(float(c), 3) for c in border])
    return W * ar


def cloth(bm, uvl, wall_x, out, z, H):
    """One banner's cloth, its front facing `out` (x)."""
    rows = []
    for j in range(NY + 1):
        s = j / NY                                    # 0 at the top, 1 at the tip
        hw = 1.0 if s <= VSTART else max((1 - s) / (1 - VSTART), 0.0)
        row = []
        for i in range(NX + 1):
            u = .5 + (i / NX - .5) * hw
            fold = .014 * math.sin(2 * math.pi * u * 2.5 + .7) * (.3 + .7 * s) + .01 * s
            x = wall_x + out * (OFF + fold)
            lat = (u - .5) * W
            y = TOP - .02 - s * H
            # the banner's own frame: its right (seen from the front) is +z on the west wall (facing east), -z on the east
            zz = z + lat * out
            v = bm.verts.new(K.v(x, y, zz))
            row.append((v, (u, 1 - s)))
        rows.append(row)
    want = Vector(K.v(out, 0, 0)) - Vector(K.v(0, 0, 0))
    for j in range(NY):
        for i in range(NX):
            q = [rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]]
            f = bm.faces.new([p[0] for p in q])
            f.normal_update()
            uvs = [p[1] for p in q]
            if f.normal.length > 1e-9 and f.normal.dot(want) < 0:
                f.normal_flip()
                uvs = [uvs[0]] + uvs[1:][::-1]
            for lp, t in zip(f.loops, uvs):
                lp[uvl].uv = t
    return want


def build():
    H = make_pictures()
    CM = K.Mesh('Z1_B15_banner_cloth', seed=115)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.verify()
    PM = K.Mesh('Z1_B15_banner_pole', seed=116)
    for wall_x, out, z in BANNERS:
        cloth(bm, uvl, wall_x, out, z, H)
        px = wall_x + out * (OFF + .005)
        a, b = K.v(px, POLE_Y, z - POLE_L * .5), K.v(px, POLE_Y, z + POLE_L * .5)
        PM.cyl_b(GOLD, Vector(a), Vector(b), POLE_R, segs=10)
        for e in (Vector(a), Vector(b)):                              # the knobs
            d = (e - (Vector(a) + Vector(b)) * .5).normalized()
            PM.cyl_b(GOLD, e, e + d * .05, .05, segs=10)
            PM.cyl_b(GOLD, e + d * .05, e + d * .09, .03, segs=10)
        # the cloth's sleeve round the pole (its gold border)
        PM.cyl_b(GOLD, Vector(K.v(px, POLE_Y, z - W * .5)), Vector(K.v(px, POLE_Y, z + W * .5)), POLE_R + .014, segs=10)
        for s in (-1, 1):                                              # iron brackets: a plate on the wall, an arm out
            bz = z + s * (W * .5 + .08)
            PM.cbox(IRON, *sorted((wall_x, wall_x + out * .015)), POLE_Y - .09, POLE_Y + .09, bz - .05, bz + .05, bevel=.004)
            PM.cbox(IRON, *sorted((wall_x, px)), POLE_Y - .018, POLE_Y + .018, bz - .018, bz + .018, bevel=.004)
    CM._merge(bm, CLOTH)
    return [('Z1_B15_banner_cloth', CM.finish(), [Matrix()]), ('Z1_B15_banner_pole', PM.finish(), [Matrix()])]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
