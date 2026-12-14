"""Royal clock tower material library (R1098, 2026-12-14: the user "재질부터 똑같이 구워" after picking concept A, the
bright festival-noon tower; then "다시 시트처럼 다듬어 완전 똑같이 해줘"). Made the kitchen's way
(RoyalKitchenModels/rk_textures.py, itself the portrait gallery's) - but every tile is the sheet's own picture.

    blender -b --factory-startup --python ct_textures.py -- [names] [stills]

Into textures/library (+ ct_textures.json, for the stills and later the Unity material writer):
CT_<Name>_Albedo.png (sRGB colour, alpha = smoothness - or, for a cutout, the opacity) and _Normal.png (OpenGL +Y), one
seamless tile a material, `tile` = metres one tile covers on the models' metre UVs (Unity tiling = 1 / tile).

Source: the Codex swatch sheet CT_T1 (Docs/PawnRush/ConceptArt/RoyalClockTowerAssets/AssetRefs/CT_T1_material_swatches.png,
3 x 4 on white, row-major: cream stone, honey wood, polished brass, brushed gold / royal-blue slate, white enamel, sand,
rope net / bronze, walnut, clear glass, ivory). The white enamel swatch is too close to the white page to be found, so the
cells are the grid of the rows and columns that are (_cells).

How each swatch becomes a tile (`kind`), so that the tile looks like the swatch and nothing else:
- "tile": the swatch made to tile the banquet hall's way (bh_textures.tile_from: periodic split, seam blend, the broad
  light drift flattened). Its own colours - no pull toward another colour.
- "exact": the swatch's periodic component only - the polished metals' light bands and the glass' streaks stay as drawn
  on the sheet (the user wants the sheet's look, 12-14; the first bake took them out and the metals read flat and dull).
- "mosaic": the stone and the slates. The sheet's own blocks and slates, cut gap to gap at the joint lines found on the
  sheet (MOSAIC: the darkest rows and columns), completed where the swatch's edge cut them off, crossed half and half for
  more of them, and laid again in courses at the sheet's own size - joints, rounded edges, pocks and slate streaks are the
  sheet's pixels. (First bake: drawn units with a dark mortar and stretched faces; then drawn slates - neither looked
  like the sheet.)
- "net": one window of two by two meshes of the sheet's net (the knot lattice repeats every 100 px exactly), made
  periodic, the white page turned into transparency: a cutout material (alpha = opacity).
- "rope": not on the sheet - twisted strands in the net's rope colours, for the bell ropes and the drum rope.
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "BanquetHall"))
sys.path.insert(0, os.path.join(HERE, "..", "PortraitGalleryModels"))
sys.path.insert(0, os.path.join(HERE, "..", "RoyalKitchenModels"))
import bh_textures as bt          # noqa: E402  (swatch boxes, crop, tile_from)
import rk_textures as rk          # noqa: E402  (noise, bilinear sampling, the still material)
rt = bt.rt                        # rcy_textures helpers

T1 = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalClockTowerAssets", "AssetRefs", "CT_T1_material_swatches.png")
LIB = os.path.join(HERE, "textures", "library")
N = 1024
LUM = rk.LUM

# swatch: T1 cell (row-major 0..11); tile: metres one tile covers; metal; normal: normal strength; smooth / svar:
# smoothness and its variation; inset: 0..0.5 of the swatch cut off each side first (its anti-aliased rim); rim: the
# rows cut off its top and bottom besides (the brass and bronze swatches are drawn as a cylinder with a lit rim at its
# top and foot - tiled, that rim made a line across every tile; their light bands run up and down and stay).
LIBRARY = {
    "CT_Stone": dict(swatch=0, kind="mosaic", tile=3.0, metal=0.0, normal=.8, smooth=.20, svar=.06),   # cream ashlar
    "CT_Wood": dict(swatch=1, kind="tile", tile=1.6, metal=0.0, normal=.8, smooth=.40, svar=.08, inset=.02),  # honey planks
    "CT_Brass": dict(swatch=2, kind="exact", tile=.8, metal=1.0, normal=.3, smooth=.85, svar=.04, inset=.02, rim=.07),  # polished
    "CT_Gold": dict(swatch=3, kind="exact", tile=.8, metal=1.0, normal=.35, smooth=.75, svar=.05, inset=.02),  # brushed
    "CT_Slate": dict(swatch=4, kind="mosaic", tile=2.4, metal=0.0, normal=.8, smooth=.45, svar=.08),   # royal-blue slates
    "CT_Enamel": dict(swatch=5, kind="tile", tile=1.0, metal=0.0, normal=.2, smooth=.86, svar=.03, inset=.04),  # dial
    "CT_Sand": dict(swatch=6, kind="tile", tile=1.2, metal=0.0, normal=1.0, smooth=.10, svar=.04, inset=.02),
    "CT_Net": dict(swatch=7, kind="net", tile=.8, metal=0.0, normal=1.0, smooth=.15, svar=0.0),       # the hammers' net
    "CT_Bronze": dict(swatch=8, kind="exact", tile=.8, metal=1.0, normal=.45, smooth=.62, svar=.08, inset=.02, rim=.04),  # bells
    "CT_Walnut": dict(swatch=9, kind="tile", tile=1.6, metal=0.0, normal=.8, smooth=.45, svar=.08, inset=.02),
    "CT_Glass": dict(swatch=10, kind="exact", tile=2.0, metal=0.0, normal=0.0, smooth=.95, svar=0.0, inset=.04),  # lens
    "CT_Ivory": dict(swatch=11, kind="tile", tile=1.0, metal=0.0, normal=.3, smooth=.60, svar=.04, inset=.04),  # people
    "CT_Rope": dict(swatch=7, kind="rope", tile=.3, metal=0.0, normal=1.0, smooth=.15, svar=.05),     # not on the sheet
}

# The sheet's whole units, in the swatch's own pixels (y0, y1, x0, x1): cut at the darkest rows (joints / the shadow
# line under each slate course) and the darkest columns in each band - found on CT_T1 (12-14):
#   stone joints y 67 · 173; band 67-173 joints x 32 · 191; band 173-262 x 108 · 254 (band 0-67 holds no whole block)
#   slate lines y 62 · 141 · 219; band 62-141 gaps x 98 · 221; band 141-219 x 31 · 164; band 0-62 x 45 · 167
# A unit cut off by the swatch's edge is completed from a whole one (`top` / `bottom`: that many rows from unit 0, its
# width scaled to fit; the swatch's outermost two rows are its anti-aliased edge and stay out). Each band starts with its joint (stone) or the course above's shadow line (slate).
MOSAIC = {
    "CT_Stone": dict(units=[(67, 173, 32, 191, None), (173, 260, 108, 254, ("bottom", 19))],
                     course=106, rows=4, per_row=3, px=440, seed=7),
    "CT_Slate": dict(units=[(62, 141, 98, 221, None), (141, 219, 31, 164, None), (2, 62, 45, 167, ("top", 19))],
                     course=79, rows=6, per_row=4, px=490, seed=17),
}
NET = dict(period=100, at=(20, 40), periods=2)     # the knot lattice's period (px), the window's corner (y, x) in the swatch


def _cells(img):
    """The 3 x 4 swatch boxes, row-major: the grid of the rows and columns bh_textures.cells_on_white finds (a swatch
    as pale as the page - the enamel - is missing from its list, never from its row or column)."""
    found = bt.cells_on_white(img, 3, 4)
    ys = sorted({(b[0], b[1]) for b in found})
    xs = sorted({(b[2], b[3]) for b in found})

    def merge(spans):                              # the same row / column found a pixel apart
        out = []
        for s in spans:
            if out and abs(s[0] - out[-1][0]) < 8:
                out[-1] = (min(out[-1][0], s[0]), max(out[-1][1], s[1]))
            else:
                out.append(s)
        return out
    ys, xs = merge(ys), merge(xs)
    assert len(ys) == 3 and len(xs) == 4, (ys, xs)
    return [(y0, y1, x0, x1) for (y0, y1) in ys for (x0, x1) in xs]


def _resize(a, h, w):
    """Bilinear resize of an (H, W, C) picture to (h, w)."""
    v, u = np.meshgrid((np.arange(h) + .5) / h, (np.arange(w) + .5) / w, indexing="ij")
    uu = (u * a.shape[1] - .5) / max(a.shape[1] - 1, 1)
    vv = (v * a.shape[0] - .5) / max(a.shape[0] - 1, 1)
    return rk._sample(a, uu, vv).astype(np.float32)


def view(name):
    """Metres of material the sheet's swatch shows (the compare still draws each slab at that size)."""
    s = LIBRARY[name]
    if s["kind"] == "mosaic":
        return 276 / (MOSAIC[name]["px"] / s["tile"])
    if s["kind"] == "net":
        return 274 / (NET["period"] * NET["periods"] / s["tile"])
    return s["tile"]


def _mosaic(name, img, box, size):
    """The sheet's own units laid again: course bands of `per_row` units (each one starting at its left joint), every
    other band shifted by half a unit, `rows` bands - the whole made `px` square, then `size`."""
    o, s = MOSAIC[name], LIBRARY[name]
    sw = img[box[0]:box[1], box[2]:box[3]].astype(np.float32)
    H = o["course"]
    units = []
    for (y0, y1, x0, x1, fix) in o["units"]:
        u = sw[y0:y1, x0:x1]
        if fix:
            side, rows = fix
            ref = units[0]
            if side == "bottom":                   # the swatch cut it at its foot: the whole unit's foot, fitted
                u = np.concatenate([u, _resize(ref[-rows:], rows, u.shape[1])], 0)
            else:                                  # cut at its head: the whole unit's head (the shadow line), fitted
                u = np.concatenate([_resize(ref[:rows], rows, u.shape[1]), u], 0)
        units.append(_resize(u, H, u.shape[1]))
    base = list(units)
    feather = 14
    for i, p in enumerate(base):                   # half and half: the left of one, the right of another
        for j, q in enumerate(base):
            if i == j:
                continue
            a, b = p[:, :p.shape[1] // 2 + feather // 2], q[:, q.shape[1] // 2 - feather // 2:]
            t = np.linspace(0, 1, feather)[None, :, None]
            mid = a[:, -feather:] * (1 - t) + b[:, :feather] * t
            units.append(np.concatenate([a[:, :-feather], mid, b[:, feather:]], 1))
    r = np.random.default_rng(o["seed"])
    W = o["px"]
    unit_w = W / o["per_row"]
    bands, last = [], None
    for k in range(o["rows"]):
        pick = []
        while len(pick) < o["per_row"]:
            c = int(r.integers(0, len(units)))
            if c != last and (not pick or c != pick[-1]):
                pick.append(c)
                last = c
        band = np.concatenate([units[c] * r.uniform(.97, 1.03) for c in pick], 1)
        band = _resize(band, H, W)
        shift = int(round((k % 2) * unit_w / 2 + r.uniform(-.08, .08) * unit_w))
        bands.append(np.roll(band, shift, 1))
    wall = np.concatenate(bands, 0)                # rows x H by W, then square
    wall = _resize(wall, W, W)
    col = np.clip(_resize(wall, size, size), 0, 1)
    lum = col @ LUM
    h = (lum - rt.blur(lum, size / 24.0)) * 5 + (rt.blur(lum, 1.5) - rt.blur(lum, 8.0)) * 3
    print("CT_MOSAIC", name, "units", len(units), "band px", H, "x", W)
    return col.astype(np.float32), h.astype(np.float32)


def _exact(box, img, inset, rim, size):
    """The swatch's periodic component only: its light bands and streaks stay. The whole swatch (less its rim rows),
    fitted to the square - not its middle square, which would cut its outer bands."""
    src = bt.crop(img, box, inset)
    cut = int(round(src.shape[0] * rim))
    src = _resize(src[cut:src.shape[0] - cut] if cut else src, size, size)
    return np.clip(np.stack([rt.periodic(src[..., c]) for c in range(3)], -1), 0, 1).astype(np.float32)


def _net(img, box, size):
    """Two by two meshes of the sheet's net (the window), periodic; opacity from how far a pixel is from the white page
    (rope is saturated or darker); the colour under the holes is the rope's, spread out (no white fringe when mipped)."""
    o = NET
    sw = img[box[0]:box[1], box[2]:box[3]].astype(np.float32)
    n = o["period"] * o["periods"]
    y0, x0 = o["at"]
    win = sw[y0:y0 + n, x0:x0 + n]
    assert win.shape[:2] == (n, n), win.shape
    win = np.stack([rt.periodic(win[..., c]) for c in range(3)], -1)
    win = _resize(np.clip(win, 0, 1), size, size)
    mn, sat = win.min(-1), win.max(-1) - win.min(-1)
    a = np.clip(np.maximum((.93 - mn) / .25, sat / .22), 0, 1)
    a = np.clip((rt.blur(a, .8) - .5) * 1.6 + .5, 0, 1)            # crisp, still anti-aliased
    rope = win * a[..., None]
    fill = np.stack([rt.blur(rope[..., c], 10.0) for c in range(3)], -1) / np.clip(rt.blur(a, 10.0), 1e-4, None)[..., None]
    far = np.stack([rt.blur(rope[..., c], 40.0) for c in range(3)], -1) / np.clip(rt.blur(a, 40.0), 1e-4, None)[..., None]
    fill = np.where((rt.blur(a, 10.0) > .02)[..., None], fill, far)
    col = np.clip(win * a[..., None] + fill * (1 - a[..., None]), 0, 1)
    lum = col @ LUM
    h = rt.blur(a, 2.0) * 2 + (lum - rt.blur(lum, 4.0)) * 3
    return col.astype(np.float32), h.astype(np.float32), a.astype(np.float32)


def _rope(img, box, size):
    """Twisted rope (not on the sheet): strands winding round, seen flat, in the net swatch's rope colours."""
    c = bt.crop(img, box, .02)
    px = c.reshape(-1, 3)
    rope = px[(px.min(-1) < .82) & ((px.max(-1) - px.min(-1)) > .12)]
    lo, mid, hi = (np.percentile(rope @ LUM, q) for q in (15, 50, 90))
    base = np.median(rope, 0)
    t = (np.arange(size) + .5) / size
    v, u = np.meshgrid(t, t, indexing="ij")
    s = (u + v) * 6 % 1.0                                         # diagonal strand bands (exactly periodic)
    prof = np.sin(np.pi * s)
    fib = rk._noise(size, 51, 1.2, 40)
    fib = fib * .6 + np.roll(fib, size // 7, 1) * .4
    lum = lo + (hi - lo) * prof ** .6 + (mid - lo) * .25 * fib
    col = base[None, None, :] * (lum / max(base @ LUM, 1e-3))[..., None]
    return np.clip(col, 0, 1).astype(np.float32), (prof + fib * .15).astype(np.float32)


def build_material(name, img, boxes, size=N):
    s = LIBRARY[name]
    box = boxes[s["swatch"]]
    kind, cutout = s["kind"], None
    if kind == "mosaic":
        col, h = _mosaic(name, img, box, size)
        source = "the sheet's own units relaid, CT_T1 swatch %d" % (s["swatch"] + 1)
    elif kind == "net":
        col, h, cutout = _net(img, box, size)
        source = "CT_T1 swatch %d's lattice, two by two meshes, cutout" % (s["swatch"] + 1)
    elif kind == "rope":
        col, h = _rope(img, box, size)
        source = "drawn twisted strands, CT_T1 swatch %d's rope colours" % (s["swatch"] + 1)
    else:
        col = _exact(box, img, s["inset"], s.get("rim", 0), size) if kind == "exact" else bt.tile_from(bt.crop(img, box, s["inset"]), size)
        lum = col @ LUM
        h = (lum - rt.blur(lum, 12.0)) * 8 + (rt.blur(lum, 3.0) - rt.blur(lum, 24.0)) * 6
        source = "CT_T1 swatch %d (%s)" % (s["swatch"] + 1, kind)
    lum = col @ LUM
    detail = np.clip(.5 + (lum - rt.blur(lum, 8.0)) * 4, 0, 1)
    sm = np.clip(s["smooth"] + s["svar"] * (detail - .5) * 2, 0, 1)
    alpha = cutout if cutout is not None else sm
    rt.save_png(np.concatenate([col, alpha[..., None]], -1).astype(np.float32), os.path.join(LIB, name + "_Albedo.png"))
    rt.save_png(rt.normal_map(h, s["normal"]), os.path.join(LIB, name + "_Normal.png"))
    swatch = bt.crop(img, box, .05).reshape(-1, 3)
    if kind in ("net", "rope"):
        swatch = swatch[(swatch.min(-1) < .82)]
    rgb = col.reshape(-1, 3).mean(0) if cutout is None else (col * cutout[..., None]).reshape(-1, 3).sum(0) / cutout.sum()
    hexs = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(v, 0), 1) * 255)) for v in c)
    return {"tile": s["tile"], "metallic": s["metal"], "smoothness": float(sm.mean()), "size": size, "kind": kind,
            "cutout": cutout is not None, "view": view(name), "mean": hexs(rgb), "sheet": hexs(np.median(swatch, 0)),
            "source": source}


# ------------------------------------------------------------------ stills (the kitchen's, this library's names)

def _still_material(bpy, name, spec):
    m = rk._material(bpy, name, spec, spec["view"])
    if spec.get("cutout"):                          # the albedo's alpha is the opacity here, not the smoothness
        nt = m.node_tree
        p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        inv = next(n for n in nt.nodes if n.type == "MATH")
        alb = next(n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image.name.endswith("_Albedo.png"))
        nt.nodes.remove(inv)
        p.inputs["Roughness"].default_value = 1 - spec["smoothness"]
        nt.links.new(alb.outputs["Alpha"], p.inputs["Alpha"])
    return m


def _align(ob):
    """The tile's corner on the slab's lower-left front corner, so the slab shows the swatch's own part of the tile (the
    metre UVs start wherever the box projection puts them). Prints how u and v run on the front face."""
    me = ob.data
    uv = me.uv_layers[0].data
    pts = [(me.vertices[me.loops[li].vertex_index].co, uv[li].uv) for p in me.polygons if p.normal.y < -.9
           for li in p.loop_indices]
    left = min(pts, key=lambda t: (t[0].x, t[0].z))
    right = max(pts, key=lambda t: (t[0].x, -t[0].z))
    top = max(pts, key=lambda t: (t[0].z, -t[0].x))
    su = 1 if right[1][0] > left[1][0] else -1
    sv = 1 if top[1][1] > left[1][1] else -1
    mp = next(n for n in me.materials[0].node_tree.nodes if n.type == "MAPPING")
    s = mp.inputs["Scale"].default_value[0]
    mp.inputs["Scale"].default_value = (s * su, s * sv, s)
    mp.inputs["Location"].default_value = (-left[1][0] * s * su, -left[1][1] * s * sv, 0)
    return su, sv


def stills(info):
    """The twelve sheet tiles on bevelled slabs in the sheet's 4 x 3 order, each showing as many metres as its swatch,
    beside CT_T1; then a 3 m stretch of each (the repeat)."""
    import bpy, bmesh
    import pg_kit as k                                          # shapes, metre UVs and the studio light only
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rk.LIB = LIB                                                # the still material reads this library
    names = sorted((n for n in LIBRARY if LIBRARY[n]["kind"] != "rope"), key=lambda n: LIBRARY[n]["swatch"])
    col = bpy.data.collections.new("CT T1 tiles")
    bpy.context.scene.collection.children.link(col)
    for i, name in enumerate(names):
        r, c = divmod(i, 4)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(1.2, .12, 1.2), verts=bm.verts)
        ob = k.new_object(name, bm, col)
        ob.data.materials.append(_still_material(bpy, name, info[name]))
        k.surface_uvs(ob)
        print("CT_ALIGN", name, _align(ob))
        k.bevel(ob, .03, 3)
        ob.location = (c * 1.4, 0, -r * 1.4)
    sc, cam = k.still_setup(1100, 820, lens=50)
    # The sheet's swatches sit in a neutral white studio; pg_kit's reflections are warm (its gilt), which turned the
    # white enamel, the ivory and the glass cream here. Neutral greys for this check only.
    ramp = next(n for n in sc.world.node_tree.nodes if n.type == "VALTORGB")
    ramp.color_ramp.elements[0].color = (.45, .45, .45, 1)
    ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1)
    k.aim(cam, (2.1, 0, -1.4), 0, 0, 9.6)
    out_dir = os.path.join(HERE, "stills", "t0")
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
    path = os.path.join(LIB, "ct_textures.json")
    info = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    info = {k_: v for k_, v in info.items() if k_ in LIBRARY}
    img = rt.load_png(T1)
    boxes = _cells(img)
    for nm in names:
        info[nm] = build_material(nm, img, boxes)
        print("CT_TEX", nm, info[nm])
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)
    if "stills" in args:
        stills(info)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
