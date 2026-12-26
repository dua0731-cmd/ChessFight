"""Royal jewel workshop material library (R1123 production step 4, 2026-12-22: the user "T1e로 굽기 시작" after the wall
swatch T1e). Made the clock tower's / ice pond's way (ct_textures.py, ip_textures.py) - every tile is the sheet's picture.

    blender -b --factory-startup --python jw_textures.py -- [names] [stills] [focus]

Into textures/library (+ jw_textures.json, for the stills and later the Unity material writer):
JW_<Name>_Albedo.png (sRGB colour, alpha = smoothness) and _Normal.png (OpenGL +Y), one seamless tile a material,
`tile` = metres one tile covers on the models' metre UVs (Unity tiling = 1 / tile).

Sources (Docs/PawnRush/ConceptArt/RoyalJewelWorkshopAssets/AssetRefs/):
- JW_T1e_wall_stone.png - the hall's wall stone, the swatch the user picked after "벽돌 시트가 잘못된거 있어" (long
  blocks), "아니 약간 벽이 컨셉 시트 처럼 안보여" (one flat tone) and "여기 부분이 다르잖아" (T1d's double, grooved joint).
- JW_T1_material_swatches.png - 3 x 4 on white, row-major: (old long-block limestone, replaced by T1e) / white marble /
  grey-veined marble floor tiles / brushed brass // gold leaf / blue steel / whetstone / rose quartz and amethyst //
  ruby facets / milky teal water / gem dust / red velvet.

Kinds: "tile" / "exact" (ct_textures), and
- "blocks": T1e's own blocks, each cut out INSIDE its joints, laid again as T1e lays them (six courses of six equal
  blocks, every other course shifted by half a block - six blocks to the 1024 px tile keeps T1e's own resolution, so its
  blotches and specks stay sharp), T1e's own colour and a barely different tone a block. 12-22 second pass, the user
  "벽 더 시트처럼 다듬어 텍스쳐라든지 재질": the first bake (blocks 0.8 - 1.2 wide, tone +-3.5 %, saturation pulled to the
  concept's .72, four blocks a tile so each was enlarged 1.5 x, smoothness .22) read paler, patchier and softer than T1e. The
  joint is then drawn back as ONE line in T1e's own joint colour at T1e's own width - never cut from the picture, so it
  can not come back double or bevelled (the T1d joint the user pointed at). Height: the faces' own cloudy detail, the
  joint level with them and no chamfer (a lit chamfer drew a pale line beside the joint - T1d again).
- "grid": the floor swatch's nine slabs (joints found on JW_T1, 12-22: rows 112 · 223, columns 113 · 229), each cut
  inside its joints, laid 4 x 4 (mirrored and turned so no two neighbours repeat), the joint drawn in the swatch's grey.
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
for d in ("CarriageYardModels", "RoyalObservatory", "BanquetHall", "PortraitGalleryModels", "RoyalKitchenModels",
          "RoyalClockTowerModels"):
    sys.path.insert(0, os.path.join(HERE, "..", d))
import ct_textures as ct          # noqa: E402  (cells, resize, exact)
bt, rk, rt = ct.bt, ct.rk, ct.rt

REFS = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalJewelWorkshopAssets", "AssetRefs")
T1 = os.path.join(REFS, "JW_T1_material_swatches.png")
T1E = os.path.join(REFS, "JW_T1e_wall_stone.png")
CONCEPT_WALL = os.path.join(REFS, "ref8_concept_wall_JWX03.png")
LIB = os.path.join(HERE, "textures", "library")
N = 1024
LUM = rk.LUM

# swatch: T1 cell (row-major 0..11; the stone sits in cell 0's place in the stills); tile: metres one tile covers.
LIBRARY = {
    "JW_Stone": dict(swatch=0, kind="blocks", tile=6.6, metal=0.0, normal=.4, smooth=.12, svar=.03),  # hall walls, 6 x 6 blocks of 1.1 m
    "JW_Marble": dict(swatch=1, kind="tile", tile=2.5, metal=0.0, normal=.3, smooth=.72, svar=.05, inset=.02),  # column, trim
    "JW_Floor": dict(swatch=2, kind="grid", tile=4.0, metal=0.0, normal=.5, smooth=.62, svar=.05),   # 1 m slabs
    "JW_Brass": dict(swatch=3, kind="exact", tile=.8, metal=1.0, normal=.3, smooth=.70, svar=.05, inset=.02),
    "JW_Gold": dict(swatch=4, kind="exact", tile=.8, metal=1.0, normal=.35, smooth=.80, svar=.05, inset=.02),
    "JW_Steel": dict(swatch=5, kind="exact", tile=.8, metal=.9, normal=.3, smooth=.65, svar=.05, inset=.02),  # saws, claws
    "JW_Whetstone": dict(swatch=6, kind="tile", tile=1.0, metal=0.0, normal=1.0, smooth=.12, svar=.04, inset=.02),
    "JW_Crystal": dict(swatch=7, kind="tile", tile=1.2, metal=0.0, normal=.8, smooth=.70, svar=.08, inset=.02),  # heaps
    "JW_Ruby": dict(swatch=8, kind="tile", tile=.8, metal=0.0, normal=.6, smooth=.90, svar=.04, inset=.02),
    "JW_Water": dict(swatch=9, kind="tile", tile=3.0, metal=0.0, normal=.6, smooth=.95, svar=.02, inset=.02),  # reference
    "JW_GemDust": dict(swatch=10, kind="tile", tile=.8, metal=0.0, normal=1.0, smooth=.55, svar=.10, inset=.02),
    "JW_Velvet": dict(swatch=11, kind="tile", tile=1.0, metal=0.0, normal=.5, smooth=.08, svar=.03, inset=.02),
}

# T1e's joints (found 12-22 by the darkest rows and columns): the course joints, and in each course its block joints.
T1E_ROWS = [188, 363, 538, 713, 889, 1065]
T1E_EVEN = [205, 375, 541, 714, 879, 1058]          # courses 363-538, 713-889
T1E_ODD = [92, 271, 448, 626, 804, 982, 1161]       # courses 188-363, 538-713, 889-1065
FLOOR_ROWS, FLOOR_COLS = [112, 223], [113, 229]      # JW_T1 cell 2, in the swatch's own pixels
# The joint stays level with the faces on the wall: a chamfer lit its block edges into a pale line beside the joint (the
# first bake, 12-22) - the T1d look the user pointed at. The floor slabs keep a slight one.
CHAMFER = {"blocks": 0.0, "grid": .4}


def _joint(lum, at, axis, half=8):
    """A joint's width (px where it is darker than half way between its floor and the faces) and its pixels' rows."""
    if axis == 0:
        prof = lum[at - half:at + half + 1].mean(1)
    else:
        prof = lum[:, at - half:at + half + 1].mean(0)
    face, floor = np.median(np.r_[prof[:3], prof[-3:]]), prof.min()
    return int(((prof < (face + floor) / 2)).sum())


def _units_t1e(img, gap):
    lum = img @ LUM
    units, colours, widths = [], [], []
    for y0, y1 in zip(T1E_ROWS[:-1], T1E_ROWS[1:]):
        xs = T1E_EVEN if y0 in (363, 713) else T1E_ODD
        widths.append(_joint(lum, y0, 0))
        colours.append(img[y0 - 1:y0 + 2, 20:-20].reshape(-1, 3))
        for x0, x1 in zip(xs[:-1], xs[1:]):
            units.append(img[y0 + gap:y1 - gap + 1, x0 + gap:x1 - gap + 1].astype(np.float32))
            widths.append(_joint(lum[y0 + 20:y1 - 20], x0, 1))
            colours.append(img[y0 + 20:y1 - 20, x0 - 1:x0 + 2].reshape(-1, 3))
    c = np.concatenate(colours, 0)
    c = c[(c @ LUM) <= np.percentile(c @ LUM, 50)]                 # the line's own pixels, not the face beside it
    return units, np.median(c, 0), float(np.median(widths)), 175.0


def _units_floor(img, box, gap):
    sw = img[box[0]:box[1], box[2]:box[3]].astype(np.float32)
    lum = sw @ LUM
    ys = [2] + FLOOR_ROWS + [sw.shape[0] - 2]
    xs = [2] + FLOOR_COLS + [sw.shape[1] - 2]
    units = []
    for i, (y0, y1) in enumerate(zip(ys[:-1], ys[1:])):
        for j, (x0, x1) in enumerate(zip(xs[:-1], xs[1:])):
            a, b = (y0 if i == 0 else y0 + gap), (y1 if i == 2 else y1 - gap + 1)
            c, d = (x0 if j == 0 else x0 + gap), (x1 if j == 2 else x1 - gap + 1)
            units.append(sw[a:b, c:d])
    widths = [_joint(lum, y, 0) for y in FLOOR_ROWS] + [_joint(lum, x, 1) for x in FLOOR_COLS]
    px = np.concatenate([sw[y - 1:y + 2].reshape(-1, 3) for y in FLOOR_ROWS] +
                        [sw[:, x - 1:x + 2].reshape(-1, 3) for x in FLOOR_COLS], 0)
    px = px[(px @ LUM) <= np.percentile(px @ LUM, 40)]
    return units, np.median(px, 0), float(np.median(widths)), 113.0


def _chamfer(h, w, r):
    y = np.minimum(np.arange(h) + .5, h - np.arange(h) - .5)[:, None]
    x = np.minimum(np.arange(w) + .5, w - np.arange(w) - .5)[None, :]
    return np.clip(np.minimum(y, x) / r, 0, 1).astype(np.float32) ** .7


def _lay(units, joint_rgb, joint_px, rows, cols, size, seed, bond, tone, tint):
    """Units laid `rows` x `cols` in a `size` square, joints drawn as one line `joint_px` wide; bond: running courses
    of uneven widths (True) or a square grid (False). Returns colour, block mask (1 on faces), face chamfer."""
    rng = np.random.default_rng(seed)
    S = size * 2                                                   # laid at twice the size, then halved (soft line)
    jw = max(joint_px * 2, 2.0)
    col = np.empty((S, S, 3), np.float32)
    col[:] = joint_rgb
    mask = np.zeros((S, S), np.float32)
    cham = np.zeros((S, S), np.float32)
    H = S / rows
    pool = list(range(len(units)))
    for r in range(rows):
        if bond:
            edges = np.round(np.linspace(0, S, cols + 1)).astype(int)    # T1e: equal blocks, every other course
            off = int(round((r % 2) * S / cols / 2))                      # shifted by half a block
        else:
            edges = np.round(np.linspace(0, S, cols + 1)).astype(int)
            off = 0
        y0, y1 = int(round(r * H)), int(round((r + 1) * H))
        band = np.zeros((y1 - y0, S, 3), np.float32)
        bmask = np.zeros((y1 - y0, S), np.float32)
        bcham = np.zeros((y1 - y0, S), np.float32)
        for c in range(cols):
            x0, x1 = edges[c], edges[c + 1]
            k = int(rng.choice(pool))
            u = units[k]
            flip = rng.integers(0, 4)
            if flip & 1:
                u = u[:, ::-1]
            if flip & 2:
                u = u[::-1]
            j = int(round(jw / 2))
            hh, ww = (y1 - y0) - 2 * j, (x1 - x0) - 2 * j
            face = ct._resize(np.ascontiguousarray(u), hh, ww)
            t = tone * rng.uniform(-1, 1)
            face = face * (1 + t) * (1 + rng.uniform(-tint, tint, 3))[None, None, :]
            band[j:j + hh, x0 + j:x0 + j + ww] = face
            bmask[j:j + hh, x0 + j:x0 + j + ww] = 1
            bcham[j:j + hh, x0 + j:x0 + j + ww] = _chamfer(hh, ww, S / rows * .035)
        band = np.where(bmask[..., None] > 0, band, col[y0:y1])
        col[y0:y1] = np.roll(band, off, 1)
        mask[y0:y1] = np.roll(bmask, off, 1)
        cham[y0:y1] = np.roll(bcham, off, 1)
    half = lambda a: a.reshape(size, 2, size, 2, *a.shape[2:]).mean((1, 3))
    return np.clip(half(col), 0, 1), half(mask), half(cham)


def build_material(name, img, boxes, t1e, size=N):
    s = LIBRARY[name]
    kind = s["kind"]
    if kind in ("blocks", "grid"):
        if kind == "blocks":
            units, jrgb, jpx, unit_px = _units_t1e(t1e, 4)
            col, mask, cham = _lay(units, jrgb, jpx * (size / 6) / unit_px, 6, 6, size, 23, True, .012, .003)
            source = "JW_T1e's own blocks relaid in running bond, its joint drawn as one line"
            # laying (resize up, halve) softened T1e's specks (fine detail .74 of the sheet's): give it back on the faces
            m3 = mask[..., None]
            soft = np.stack([rt.blur(col[..., c], 1.0) for c in range(3)], -1)
            col = np.clip(col + (col - soft) * .8 * m3, 0, 1).astype(np.float32)
        else:
            units, jrgb, jpx, unit_px = _units_floor(img, boxes[s["swatch"]], 4)
            col, mask, cham = _lay(units, jrgb, jpx * (size / 4) / unit_px, 4, 4, size, 31, False, .03, 0.0)   # no tint: on grey it read green (12-22)
            source = "JW_T1 swatch 3's nine slabs relaid 4 x 4, its grey joint drawn as one line"
        print("JW_JOINT", name, "rgb", (jrgb * 255).round().astype(int).tolist(), "px in swatch", jpx, "units", len(units))
        lum = col @ LUM
        h = cham * CHAMFER[kind] + (lum - rt.blur(lum, size / 24.0)) * 2 * mask + (rt.blur(lum, 1.2) - rt.blur(lum, 6.0)) * 2 * mask
    else:
        box = boxes[s["swatch"]]
        if kind == "exact":
            col = ct._exact(box, img, s["inset"], s.get("rim", 0), size)
        else:
            col = bt.tile_from(bt.crop(img, box, s["inset"]), size)
        lum = col @ LUM
        h = (lum - rt.blur(lum, 12.0)) * 8 + (rt.blur(lum, 3.0) - rt.blur(lum, 24.0)) * 6
        source = "JW_T1 swatch %d (%s)" % (s["swatch"] + 1, kind)
    if "sat" in s:                                                  # toward its own grey (the concept wall is paler)
        g = (col @ LUM)[..., None]
        col = np.clip(g + (col - g) * s["sat"], 0, 1).astype(np.float32)
    lum = col @ LUM
    detail = np.clip(.5 + (lum - rt.blur(lum, 8.0)) * 4, 0, 1)
    sm = np.clip(s["smooth"] + s["svar"] * (detail - .5) * 2, 0, 1)
    rt.save_png(np.concatenate([col, sm[..., None]], -1).astype(np.float32), os.path.join(LIB, name + "_Albedo.png"))
    rt.save_png(rt.normal_map(h.astype(np.float32), s["normal"]), os.path.join(LIB, name + "_Normal.png"))
    ref = t1e[200:1050, 100:1150] if kind == "blocks" else bt.crop(img, boxes[s["swatch"]], .05)
    hexs = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(v, 0), 1) * 255)) for v in c)
    return {"tile": s["tile"], "metallic": s["metal"], "smoothness": float(sm.mean()), "size": size, "kind": kind,
            "cutout": False, "view": view(name), "mean": hexs(col.reshape(-1, 3).mean(0)),
            "sheet": hexs(np.median(ref.reshape(-1, 3), 0)), "source": source}


def view(name):
    """Metres of material the sheet's swatch shows (the compare stills draw each slab at that size)."""
    s = LIBRARY[name]
    if s["kind"] == "grid":
        return 3.0                                    # the swatch shows three slabs, a metre each
    if s["kind"] == "blocks":
        return s["tile"] * 4 / 6                      # the compare crop of T1e: four courses
    return s["tile"]


def _slab(bpy, k, name, info, col):
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(1.2, .12, 1.2), verts=bm.verts)
    ob = k.new_object(name, bm, col)
    ob.data.materials.append(rk._material(bpy, name, info[name], info[name]["view"]))
    k.surface_uvs(ob)
    ct._align(ob)
    return ob


def _studio(k, w, h):
    sc, cam = k.still_setup(w, h, lens=50)
    ramp = next(n for n in sc.world.node_tree.nodes if n.type == "VALTORGB")
    ramp.color_ramp.elements[0].color = (.45, .45, .45, 1)
    ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1)
    return sc, cam


def stills(info):
    """The twelve tiles on slabs in the sheet's 4 x 3 order beside JW_T1 (the stone in the old limestone's place), then
    a 3 m stretch of each at game scale."""
    import bpy
    import pg_kit as k
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rk.LIB = LIB
    names = sorted(LIBRARY, key=lambda n: LIBRARY[n]["swatch"])
    col = bpy.data.collections.new("JW T1 tiles")
    bpy.context.scene.collection.children.link(col)
    for i, name in enumerate(names):
        r, c = divmod(i, 4)
        ob = _slab(bpy, k, name, info, col)
        k.bevel(ob, .03, 3)
        ob.location = (c * 1.4, 0, -r * 1.4)
    sc, cam = _studio(k, 1100, 820)
    k.aim(cam, (2.1, 0, -1.4), 0, 0, 9.6)
    out_dir = os.path.join(HERE, "stills", "t0")
    os.makedirs(out_dir, exist_ok=True)
    tmp = os.path.join(out_dir, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(T1, tmp, os.path.join(out_dir, "textures_compare.png"))
    os.remove(tmp)
    for ob in col.objects:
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


def focus(info, names, img, boxes, t1e):
    """Each named swatch (left) beside its tile on a slab, head-on in the studio light (right); for the stone also the
    concept's wall (ref8) beside a wider stretch - stills/t0/focus_<name>.png (+ focus_JW_Stone_concept.png)."""
    import bpy
    import pg_kit as k
    rk.LIB = LIB
    out_dir = os.path.join(HERE, "stills", "t0")
    os.makedirs(out_dir, exist_ok=True)
    for name in names:
        shots = [(None, 1.0, "focus_%s.png" % name)]
        if name == "JW_Stone":
            shots.append((CONCEPT_WALL, 2.0, "focus_JW_Stone_concept.png"))
        for ref_path, widen, out in shots:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            col = bpy.data.collections.new("focus")
            bpy.context.scene.collection.children.link(col)
            spec = dict(info[name])
            spec["view"] = spec["view"] * widen
            info2 = {name: spec}
            _slab(bpy, k, name, info2, col)
            sc, cam = _studio(k, 900, 900)
            if LIBRARY[name]["kind"] == "blocks":       # the studio light lifts this pale stone (lightness .87 for the
                sc.view_settings.exposure = -.4          # sheet's .79): darkened to the sheet's, so the two compare
            k.aim(cam, (0, 0, 0), 0, 0, 1.75)
            tmp = os.path.join(out_dir, "_tmp.png")
            ref = os.path.join(out_dir, "_ref.png")
            sc.render.filepath = tmp
            bpy.ops.render.render(write_still=True)
            if ref_path:
                sw = rt.load_png(ref_path)
            elif LIBRARY[name]["kind"] == "blocks":
                sw = t1e[188:888, 92:792]                       # four courses, as the slab shows one tile
            else:
                sw = bt.crop(img, boxes[LIBRARY[name]["swatch"]], .01)
            rt.save_png(np.concatenate([sw[..., :3], np.ones(sw.shape[:2] + (1,), np.float32)], -1), ref)
            k.compare(ref, tmp, os.path.join(out_dir, out))
            os.remove(tmp)
            os.remove(ref)
    print("FOCUS", out_dir)


def main(args):
    flags = {"stills", "focus"}
    names = [a for a in (args[0].split(",") if args and args[0] not in flags else []) if a] or list(LIBRARY)
    os.makedirs(LIB, exist_ok=True)
    path = os.path.join(LIB, "jw_textures.json")
    info = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    info = {k_: v for k_, v in info.items() if k_ in LIBRARY}
    img = rt.load_png(T1)
    t1e = rt.load_png(T1E)[..., :3]
    boxes = ct._cells(img)
    for nm in names:
        info[nm] = build_material(nm, img, boxes, t1e)
        print("JW_TEX", nm, info[nm])
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)
    if "focus" in args:
        focus(info, names, img, boxes, t1e)
    if "stills" in args:
        stills(info)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
