"""Royal kitchen material library (R1097, 2026-12-13: the user "재질부터 구워" after picking concept C, the old vaulted
cellar kitchen). Made the portrait gallery's way (pg_textures.py).

    blender -b --factory-startup --python rk_textures.py -- [names] [stills]

Into textures/library (+ rk_textures.json, for the stills and later the Unity material writer):
RK_<Name>_Albedo.png (sRGB colour, alpha = smoothness) and _Normal.png (OpenGL +Y), one seamless tile a material,
`tile` = metres one tile covers on the models' metre UVs (Unity tiling = 1 / tile).

Source: the Codex swatch sheet RK_T1 (Docs/PawnRush/ConceptArt/RoyalKitchenAssets/AssetRefs/RK_T1_material_swatches.png,
3 x 4 on white, row-major: brick, rough stone, flagstones, soot stone / dark oak, riveted iron, hammered copper, brass /
lime plaster, wet stone, white glaze with a gold rim, ivory), each cropped and made to tile the banquet hall's way
(bh_textures: Moisan periodic split + edge blend, broad drift flattened, pulled toward the concept's colour).
Five are drawn instead (DRAWN), because a course of bricks or a row of stones cannot survive the tiling blend at the
seams: brick (running bond, 0.5 x 0.2 m - toy-chunky at the giant scale, as concept C's vaults), rough ashlar, flags,
soot ashlar and wet ashlar - each unit tinted from its swatch's own units, its face the swatch's grain with the joints
taken out, rounded corners and chipped shoulders, a darker rim, scorch patches, the swatch's own mortar or dark gap
sunk between (the user, 12-13: "시트랑 비슷해질 때 까지 계속 수정하면서 구워" - so the joints stay, as on the sheet).
The iron loses its rivets and the glaze its gold rim (both modelled).
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "BanquetHall"))
sys.path.insert(0, os.path.join(HERE, "..", "PortraitGalleryModels"))
import bh_textures as bt          # noqa: E402  (swatch boxes, crop, tile_from)
rt = bt.rt                        # rcy_textures helpers

T1 = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalKitchenAssets", "AssetRefs", "RK_T1_material_swatches.png")
LIB = os.path.join(HERE, "textures", "library")
N = 1024
PULL = .6
LUM = np.array([.2126, .7152, .0722], np.float32)

# name: (T1 swatch (row-major 0..11), target colour (sRGB, read off concept C), tile m, metallic, normal strength,
#        smoothness, smoothness variation, inset (0..0.5 of the swatch cut off each side before tiling))
LIBRARY = {
    "RK_Brick": (0, "#7C3F2A", 2.0, 0.0, 1.0, .18, .05, .03),       # red-brown brick, running bond (drawn)
    "RK_Stone": (1, "#A99A80", 2.4, 0.0, 1.0, .22, .06, .03),       # rough grey-beige ashlar (drawn)
    "RK_Flagstone": (2, "#6E6A64", 3.0, 0.0, 1.0, .30, .08, .03),   # worn grey flags (drawn)
    "RK_Soot": (3, "#352D27", 2.4, 0.0, 1.0, .12, .05, .03),        # soot-blackened ashlar round the hearth (drawn)
    "RK_Oak": (4, "#5E3A22", 1.6, 0.0, .8, .40, .08, .03),          # dark oak planks
    "RK_Iron": (5, "#35302C", .8, .8, .6, .35, .08, .16),           # black iron plate (rivets cut off: the models' own)
    "RK_Copper": (6, "#B8633A", .8, 1.0, .7, .70, .06, .05),        # hammered copper
    "RK_Brass": (7, "#C9993E", .8, 1.0, .35, .80, .05, .05),        # polished brass leaf, its crinkle kept faintly
    "RK_Plaster": (8, "#DCCBAE", 2.0, 0.0, .8, .12, .05, .04),      # lime plaster (the serving gallery's wall)
    "RK_WetStone": (9, "#38352F", 2.0, 0.0, .9, .80, .10, .03),     # wet dark ashlar (sink, wet floor) (drawn)
    "RK_Glaze": (10, "#EFEAE0", 1.0, 0.0, .3, .85, .03, .20),       # plates' white glaze (the gold rim cut off: modelled)
    "RK_Ivory": (11, "#EADBB8", 1.0, 0.0, .3, .60, .04, .05),       # the cooks' white pieces
}
# The units drawn exactly periodic (a course of bricks or a row of stones cannot survive the tiling blend at the seams):
# rows = ("bond", course m, brick m) | ("rows", row lo, row hi, unit lo, unit hi); joint = the gap's width (m);
# round = the shoulder's width (m); corner = the corners' radius (m); mortar = "pale" (the swatch's light grey grit) or
# "dark" (its dark gaps); edge = how much darker a unit's rim is; burn = extra dark scorch patches over the units;
# pull = how far the units (not the joints) are pulled to the target colour; mortar_tone = the pale mortar's brightness; jsat / jdepth, jreach = how the swatch's
# joints are found (pale: below this saturation percentile; dark: this much darker than a blur this wide). Each unit wears one whole unit cut out of
# the swatch (_unit_crops: a real brick / stone of the sheet, flipped at random), so faces and rims are the sheet's own.
DRAWN = {
    "RK_Brick": dict(rows=("bond", .2, .5), joint=.04, round=.025, corner=.02, seed=5, mortar="pale", edge=.2, burn=.35, pull=.5, mortar_tone=1.08),
    "RK_Stone": dict(rows=("rows", .55, .7, .7, 1.2), joint=.035, round=.05, corner=.06, seed=21, mortar="dark", edge=.08, burn=0, pull=.2),
    "RK_Flagstone": dict(rows=("rows", .7, 1.0, .6, 1.1), joint=.05, round=.06, corner=.16, seed=13, mortar="dark", edge=.1, burn=0, pull=.2),
    "RK_Soot": dict(rows=("rows", .55, .7, .7, 1.2), joint=.03, round=.05, corner=.05, seed=31, mortar="dark", edge=.1, burn=.1, pull=.2, jdepth=-.03, jreach=14.0),
    "RK_WetStone": dict(rows=("rows", .5, .65, .6, 1.0), joint=.03, round=.06, corner=.08, seed=41, mortar="dark", edge=.1, burn=0, pull=.2),
}
# metres of material one swatch of the sheet shows (the compare still draws each slab at that size)
# The swatch's whole stones, measured by eye on a 10 % grid over the swatch (y0, y1, x0, x1 as fractions of it): the
# rough stones' faces are full of dark crevices, so finding their joints by darkness cut them into fragments.
BLOCKS = {
    "RK_Stone": [(.01, .29, .25, .98), (.32, .63, .01, .47), (.32, .63, .49, .99), (.66, .99, .32, .89), (.66, .99, .01, .29)],
    "RK_Flagstone": [(.01, .25, .34, .93), (.23, .63, .01, .24), (.29, .64, .27, .65), (.29, .80, .68, .98), (.67, .99, .02, .62)],
    "RK_Soot": [(.21, .49, .01, .39), (.21, .49, .40, .91), (.51, .78, .18, .69), (.51, .78, .71, .99), (.80, .99, .01, .40),
                (.80, .99, .41, .99)],
    "RK_WetStone": [(.21, .68, .01, .47), (.21, .68, .49, .99), (.70, .99, .12, .81)],   # the top row's cut stone streaked
}
VIEW = {"RK_Brick": 1.6, "RK_Stone": 1.9, "RK_Flagstone": 2.6, "RK_Soot": 2.2, "RK_WetStone": 1.8}


def _pull(col, target, pull=PULL):
    tgt = rt.hexc(target)
    return np.clip(col * (1 + pull * (tgt / np.clip(col.reshape(-1, 3).mean(0), 1e-3, None) - 1))[None, None, :], 0, 1)


def _no_joints(c, depth=-.09, reach=10.0):
    """The long dark joint lines -> their surroundings (pg_textures._no_joints, made stricter: these stones are rough, and
    pg's -.035 also took out every crevice of their faces, leaving mush). Only pixels much darker than a wide
    neighbourhood are joints; the fill is a short reach, so the faces keep their grain."""
    lum = c @ LUM
    dark = (lum - rt.blur_any(lum, reach)) < depth
    m = np.clip(rt.blur_any(dark.astype(np.float32), 1.5) * 2.5, 0, 1)[..., None]
    fill = np.stack([rt.blur_any(c[..., i] * (1 - m[..., 0]), 6.0) / np.clip(rt.blur_any(1 - m[..., 0], 6.0), 1e-3, None)
                     for i in range(3)], -1)
    return (c * (1 - m) + fill * m).astype(np.float32)


def _noise(size, seed, falloff=2.2, low=2):
    """Exactly periodic fractal noise, -1 .. 1 (pg_textures._noise)."""
    r = np.random.default_rng(seed)
    f = np.fft.fftfreq(size) * size
    fy, fx = np.meshgrid(f, f, indexing="ij")
    k_ = np.hypot(fx, fy)
    amp = np.where(k_ >= low, 1.0 / np.maximum(k_, 1) ** falloff, 0.0)
    n = np.real(np.fft.ifft2(amp * np.exp(2j * np.pi * r.random((size, size)))))
    return n / np.abs(n).max()


def _swatch_parts(img, box):
    """A swatch's units and joints: the body with the joints taken out, the units' pixels, the dark gaps' colour and the
    pale grey grit's colour (brick mortar)."""
    c = bt.crop(img, box, .03)
    lum = c @ LUM
    local = lum - rt.blur_any(lum, 6.0)
    joints = c[local < -.06]
    body = _no_joints(c)
    sat = c.max(-1) - c.min(-1)
    pale = c[(sat < np.percentile(sat, 10)) & (lum > np.percentile(lum, 60))]   # brick: (.54, .46, .38), the sheet's mortar
    return (body, c[local > 0], np.median(joints, 0) if len(joints) else np.median(c.reshape(-1, 3), 0) * .6,
            np.median(pale, 0) if len(pale) else np.array([.7, .66, .6], np.float32))


def _units(size, tile, rows, corner):
    """Exactly periodic courses of units. rows: list of (row height m, unit widths m, offset m) - heights and each row's
    widths sum to the tile. Per pixel: unit id, distance to the unit's rounded-corner outline (m), (u, v) in the unit."""
    t = (np.arange(size) + .5) / size * tile
    y, x = np.meshgrid(t, t, indexing="ij")
    tops = np.cumsum([0] + [r[0] for r in rows])
    ri = np.clip(np.searchsorted(tops, y, side="right") - 1, 0, len(rows) - 1)
    uid = np.zeros((size, size), np.int32)
    dist = np.zeros((size, size), np.float32)
    uu = np.zeros((size, size), np.float32)
    vv = np.zeros((size, size), np.float32)
    base = 0
    for i, (h, widths, off) in enumerate(rows):
        m = ri == i
        lefts = np.cumsum([0] + list(widths))
        xs = (x[m] - off) % tile
        k = np.clip(np.searchsorted(lefts, xs, side="right") - 1, 0, len(widths) - 1)
        x0, w = lefts[k], np.asarray(widths)[k]
        dx = np.minimum(xs - x0, x0 + w - xs)
        dy = np.minimum(y[m] - tops[i], tops[i] + h - y[m])
        cr = min(corner, h / 2)
        in_c = (dx < cr) & (dy < cr)
        d = np.minimum(dx, dy)
        d = np.where(in_c, cr - np.hypot(cr - dx, cr - dy), d)
        uid[m] = base + k
        dist[m] = d
        uu[m] = (xs - x0) / w
        vv[m] = (y[m] - tops[i]) / h
        base += len(widths)
    return uid, dist, uu, vv, base


def _row_layout(spec, tile, seed):
    if spec[0] == "bond":
        _, course, brick = spec
        n = int(round(tile / course))
        return [(tile / n, [brick] * int(round(tile / brick)), (i % 2) * brick / 2) for i in range(n)]
    _, rlo, rhi, ulo, uhi = spec
    r = np.random.default_rng(seed)

    def split(total, lo, hi):
        parts = []
        while total - sum(parts) > hi:
            parts.append(r.uniform(lo, hi))
        rest = total - sum(parts)
        if rest < lo and parts:                        # fold a short end into the last
            parts[-1] += rest
        else:
            parts.append(rest)
        return parts
    return [(h, split(tile, ulo, uhi), r.uniform(0, tile)) for h in split(tile, rlo, rhi)]


def _label(mask):
    """4-connected components of a boolean mask: (labels, count). Plain BFS - the swatches are about 300 x 300."""
    from collections import deque
    h, w = mask.shape
    lab = np.zeros((h, w), np.int32)
    n = 0
    for y0 in range(h):
        for x0 in range(w):
            if not mask[y0, x0] or lab[y0, x0]:
                continue
            n += 1
            lab[y0, x0] = n
            q = deque([(y0, x0)])
            while q:
                y, x = q.popleft()
                for yy, xx in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
                    if 0 <= yy < h and 0 <= xx < w and mask[yy, xx] and not lab[yy, xx]:
                        lab[yy, xx] = n
                        q.append((yy, xx))
    return lab, n


def _unit_crops(c, o):
    """The swatch's whole units (bricks / stones), each its bounding box cut out with the joint pixels inside it filled
    from the unit around them. Joints: the pale grey grit (brick) or the pixels much darker than their surroundings."""
    lum = c @ LUM
    sat = c.max(-1) - c.min(-1)
    if o["mortar"] == "pale":
        joint = (sat < np.percentile(sat, o.get("jsat", 45))) & (lum > np.percentile(lum, 35))
    else:
        joint = ((lum - rt.blur_any(lum, o.get("jreach", 10.0))) < o.get("jdepth", -.06)) | (lum < np.percentile(lum, 4))
    joint = rt.blur_any(joint.astype(np.float32), 1.0) > .2                  # close the lines
    lab, n = _label(~joint)
    h, w = lum.shape
    crops = []
    for i in range(1, n + 1):
        ys, xs = np.nonzero(lab == i)
        if len(ys) < h * w * .012:
            continue
        y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
        if (y1 - y0) < 8 or (x1 - x0) < 8:
            continue
        inner = (y0 > 0 and x0 > 0 and y1 < h and x1 < w)
        mb = lab[y0:y1, x0:x1] == i
        hl, hn = _label(~mb)                                  # dark crevices shut inside the unit are the unit's own
        edge_l = set(np.unique(np.concatenate([hl[0], hl[-1], hl[:, 0], hl[:, -1]])))
        for j in range(1, hn + 1):
            if j not in edge_l:
                mb |= hl == j
        m = mb.astype(np.float32)
        cc = c[y0:y1, x0:x1]
        out = cc * m[..., None]
        got = m.copy()
        for rad in (3.0, 10.0, 30.0):                         # the corners outside the unit: filled from it, wider and wider
            wgt = rt.blur_any(m, rad)
            f = np.stack([rt.blur_any(cc[..., k] * m, rad) for k in range(3)], -1) / np.clip(wgt, 1e-4, None)[..., None]
            take = (got < .5) & (wgt > 1e-3)
            out[take] = f[take]
            got = np.where(take, 1.0, got)
        crops.append((inner, out.astype(np.float32)))
    whole = [cc for inner, cc in crops if inner]
    return whole if len(whole) >= 3 else [cc for _, cc in crops]


def _sample(crop, u, v):
    """Bilinear sample of a crop at unit coordinates u, v (0..1)."""
    h, w = crop.shape[:2]
    y, x = np.clip(v, 0, 1) * (h - 1), np.clip(u, 0, 1) * (w - 1)
    y0, x0 = np.floor(y).astype(int), np.floor(x).astype(int)
    y1, x1 = np.minimum(y0 + 1, h - 1), np.minimum(x0 + 1, w - 1)
    fy, fx = (y - y0)[..., None], (x - x0)[..., None]
    return (crop[y0, x0] * (1 - fy) * (1 - fx) + crop[y0, x1] * (1 - fy) * fx
            + crop[y1, x0] * fy * (1 - fx) + crop[y1, x1] * fy * fx)


def _drawn(name, img, box, size, tile):
    """Units laid by DRAWN[name], each wearing one of the swatch's own units (cut out whole, flipped at random), rounded
    corners and chipped shoulders, a slightly darker rim, the joint the swatch's pale grit or its dark gap, sunk."""
    o = DRAWN[name]
    c = bt.crop(img, box, .015)
    _, _, joint_col, pale_col = _swatch_parts(img, box)
    if name in BLOCKS:
        h_, w_ = c.shape[:2]
        crops = [c[int(y0 * h_):int(y1 * h_), int(x0 * w_):int(x1 * w_), :3].astype(np.float32)
                 for y0, y1, x0, x1 in BLOCKS[name]]
    else:
        crops = _unit_crops(c, o)
    uid, dist, uu, vv, n_units = _units(size, tile, _row_layout(o["rows"], tile, o["seed"]), o["corner"])
    r = np.random.default_rng(o["seed"])
    pick = r.integers(0, len(crops), n_units)
    fu, fv = r.random(n_units) < .5, r.random(n_units) < .5
    gain = r.uniform(.93, 1.07, (n_units, 1))
    col = np.zeros((size, size, 3), np.float32)
    for k in range(len(crops)):
        m = pick[uid] == k
        u, v = uu[m], vv[m]
        u = np.where(fu[uid[m]], 1 - u, u)
        v = np.where(fv[uid[m]], 1 - v, v)
        col[m] = _sample(crops[k], u, v) * gain[uid[m]]
    chip = _noise(size, o["seed"] + 7, 1.5, 6) * .6 + _noise(size, o["seed"] + 9, 2.2, 2) * .4
    d = dist - o["joint"] / 2 + chip * o["round"] * .5
    prof = np.clip(d / o["round"], 0, 1)
    prof = prof * prof * (3 - 2 * prof)                                 # round shoulder
    in_joint = d <= 0
    col = col * (1 - o["edge"] * (1 - prof))[..., None]
    if o["burn"]:
        burn = np.clip(_noise(size, o["seed"] + 11, 2.0, 3) * 1.6 + r.uniform(-.6, .3, n_units)[uid], 0, 1)
        col = col * (1 - o["burn"] * burn)[..., None]
    col = _pull(np.clip(col, 0, 1), LIBRARY[name][1], o["pull"])        # the units only: the joints keep the sheet's colour
    if o["mortar"] == "pale":                                           # gritty pale mortar with dark specks
        grit = _noise(size, o["seed"] + 3, 1.0, 60)
        mort = pale_col[None, None, :] * o.get("mortar_tone", 1.0) * (1 + .35 * grit[..., None]) \
            * np.where(grit < -.45, .55, 1.0)[..., None] * (.82 + .18 * np.clip(-d / (o["joint"] / 2), 0, 1))[..., None]
    else:                                                               # a dark gap, darkest in its middle
        mort = joint_col[None, None, :] * (.55 + .45 * np.clip(d / (o["joint"] / 2) + 1, 0, 1))[..., None]
    col = np.clip(np.where(in_joint[..., None], mort, col), 0, 1)
    lum = col @ LUM
    tilt = r.uniform(-.3, .3, (n_units, 2))                             # each unit set a little out of plane
    h = prof * 1.2 + (uu - .5) * tilt[uid, 0] * .3 + (vv - .5) * tilt[uid, 1] * .3 + (lum - rt.blur(lum, 6.0)) * 3
    h = np.where(in_joint, -.2 + (lum - rt.blur(lum, 6.0)) * 1.5, h)
    print("RK_UNITS", name, "units cut out of the swatch:", len(crops))
    return col.astype(np.float32), h.astype(np.float32)


def build_material(name, img, boxes, size=N):
    idx, target, tile, metal, strength, smooth0, smooth_var, inset = LIBRARY[name]
    source = "RK_T1 swatch %d" % (idx + 1)
    if name in DRAWN:
        col, h = _drawn(name, img, boxes[idx], size, tile)
        source = "drawn %s, RK_T1 swatch %d's units and joints" % (DRAWN[name]["rows"][0], idx + 1)
    else:
        col = bt.tile_from(bt.crop(img, boxes[idx], inset), size)
        if name == "RK_Brass":                                 # polished leaf: its crinkle kept faintly
            mean = col.reshape(-1, 3).mean(0)
            col = mean + (col - mean) * .75
        col = _pull(col, target)
        lum = col @ LUM
        h = (lum - rt.blur(lum, 12.0)) * 8 + (rt.blur(lum, 3.0) - rt.blur(lum, 24.0)) * 6
    lum = col @ LUM
    detail = np.clip(.5 + (lum - rt.blur(lum, 8.0)) * 4, 0, 1)
    sm = np.clip(smooth0 + smooth_var * (detail - .5) * 2, 0, 1)
    rt.save_png(np.concatenate([col, sm[..., None]], -1).astype(np.float32), os.path.join(LIB, name + "_Albedo.png"))
    rt.save_png(rt.normal_map(h, strength), os.path.join(LIB, name + "_Normal.png"))
    rgb = col.reshape(-1, 3).mean(0)
    return {"tile": tile, "metallic": metal, "smoothness": float(sm.mean()), "size": size,
            "mean": "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in rgb), "target": target, "source": source}


# ------------------------------------------------------------------ stills

def _material(bpy, name, spec, view=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (view / 1.2 / spec["tile"] if view else 1.0 / spec["tile"],) * 3
    nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])

    def img(kind, colour):
        im = bpy.data.images.load(os.path.join(LIB, "%s_%s.png" % (name, kind)))
        if not colour:
            im.colorspace_settings.name = "Non-Color"
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = im
        nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
        return t
    a = img("Albedo", True)
    nt.links.new(a.outputs["Color"], p.inputs["Base Color"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(a.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs["Value"], p.inputs["Roughness"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(img("Normal", False).outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], p.inputs["Normal"])
    p.inputs["Metallic"].default_value = spec["metallic"]
    return m


def stills(info):
    """The twelve tiles on bevelled slabs in the sheet's 4 x 3 order beside RK_T1, then a 3 m stretch of each (repeat)."""
    import bpy, bmesh
    import pg_kit as k                                          # shapes, metre UVs and the studio light only
    bpy.ops.wm.read_factory_settings(use_empty=True)
    names = list(LIBRARY)
    col = bpy.data.collections.new("RK T1 tiles")
    bpy.context.scene.collection.children.link(col)
    for i, name in enumerate(names):
        r, c = divmod(i, 4)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(1.2, .12, 1.2), verts=bm.verts)
        ob = k.new_object(name, bm, col)
        ob.data.materials.append(_material(bpy, name, info[name], VIEW.get(name, info[name]["tile"])))
        k.surface_uvs(ob)
        k.bevel(ob, .03, 3)
        ob.location = (c * 1.4, 0, -r * 1.4)
    sc, cam = k.still_setup(1100, 820, lens=50)
    k.aim(cam, (2.1, 0, -1.4), 0, 0, 9.6)
    out_dir = os.path.join(HERE, "stills", "k0")
    os.makedirs(out_dir, exist_ok=True)
    tmp = os.path.join(out_dir, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(T1, tmp, os.path.join(out_dir, "textures_compare.png"))
    os.remove(tmp)
    for ob in col.objects:                                      # game scale: 3 m plates seen at an angle, the real tile
        mp = next(n for n in ob.data.materials[0].node_tree.nodes if n.type == "MAPPING")
        mp.inputs["Scale"].default_value = (1.0 / info[ob.name]["tile"],) * 3
        ob.scale = (2.5, 1, 2.5)
        r, c = divmod(names.index(ob.name), 4)
        ob.location = (c * 3.3, 0, -r * 3.3)
        k.surface_uvs(ob)
    sc.render.resolution_x, sc.render.resolution_y = 1400, 900
    k.aim(cam, (4.95, 0, -3.3), -18, 10, 17)
    sc.render.filepath = os.path.join(out_dir, "textures_scale.png")
    bpy.ops.render.render(write_still=True)
    print("STILLS", out_dir)


def main(args):
    names = [a for a in (args[0].split(",") if args and args[0] != "stills" else []) if a] or list(LIBRARY)
    os.makedirs(LIB, exist_ok=True)
    path = os.path.join(LIB, "rk_textures.json")
    info = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    img = rt.load_png(T1)
    boxes = bt.cells_on_white(img, 3, 4)
    assert len(boxes) == 12, boxes
    for nm in names:
        info[nm] = build_material(nm, img, boxes)
        print("RK_TEX", nm, info[nm])
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)
    if "stills" in args:
        stills(info)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
