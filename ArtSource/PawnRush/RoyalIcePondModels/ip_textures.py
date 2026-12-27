"""Royal ice pond material library (R1120, 2026-12-21: the user "확인, 재질부터" after the asset sheets). Made the clock
tower's way (RoyalClockTowerModels/ct_textures.py) - every tile is the sheet's own picture.

    blender -b --factory-startup --python ip_textures.py -- [names] [stills]

Into textures/library (+ ip_textures.json, for the stills and later the Unity material writer):
IP_<Name>_Albedo.png (sRGB colour, alpha = smoothness) and _Normal.png (OpenGL +Y), one seamless tile a material,
`tile` = metres one tile covers on the models' metre UVs (Unity tiling = 1 / tile).

Source: the Codex swatch sheet IP_T1 (Docs/PawnRush/ConceptArt/RoyalIcePondAssets/AssetRefs/IP_T1_material_swatches.png,
3 x 4 on white, row-major: pink-cream limestone, gold, honey wood, pond ice / pond water, snow, straw mat, candy stripe /
wrought iron, snowy shingles, cranberry wood, fir needles).

Kinds (ct_textures): "tile" (periodic split, broad light drift flattened), "exact" (the swatch's periodic component -
metal light bands, the straw mat's rope bands and the shingle courses stay as drawn), "mosaic" (the sheet's own stone
blocks cut joint to joint and laid again), and here "stripe": the candy stripe's two whole periods (pink, cream, pink,
cream), so the tile's edge falls on a band edge (the swatch has five bands - tiled whole, two pinks would touch).
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
for d in ("CarriageYardModels", "RoyalObservatory", "BanquetHall", "PortraitGalleryModels", "RoyalKitchenModels",
          "RoyalClockTowerModels"):
    sys.path.insert(0, os.path.join(HERE, "..", d))
import ct_textures as ct          # noqa: E402  (cells, resize, exact, mosaic)
bt, rk, rt = ct.bt, ct.rk, ct.rt

T1 = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalIcePondAssets", "AssetRefs", "IP_T1_material_swatches.png")
LIB = os.path.join(HERE, "textures", "library")
N = 1024
LUM = rk.LUM

# swatch: T1 cell (row-major 0..11); tile: metres one tile covers; normal strength; smoothness and its variation;
# inset: 0..0.5 of the swatch cut off each side first.
LIBRARY = {
    "IP_Stone": dict(swatch=0, kind="blocks", tile=3.0, metal=0.0, normal=1.0, smooth=.20, svar=.06, pillow=2.2),  # bank, yards, bridge
    "IP_Gold": dict(swatch=1, kind="exact", tile=.8, metal=1.0, normal=.3, smooth=.80, svar=.04, inset=.02),  # finials, trim
    "IP_Wood": dict(swatch=2, kind="tile", tile=1.6, metal=0.0, normal=.8, smooth=.40, svar=.08, inset=.02),  # honey planks
    "IP_Ice": dict(swatch=3, kind="tile", tile=4.0, metal=0.0, normal=.5, smooth=.88, svar=.05, inset=.02),   # band, floes
    "IP_Water": dict(swatch=4, kind="tile", tile=4.0, metal=0.0, normal=.6, smooth=.95, svar=.02, inset=.02),  # reference only (shader)
    "IP_Snow": dict(swatch=5, kind="snow", tile=3.0, metal=0.0, normal=.8, smooth=.22, svar=.06, inset=.02, shade=.85, gain=.9,
                    white=.9, sat=.45),   # 12-21 "눈이 지금 눈처럼 안보여": the swatch's mean (#CBC4E0) was its lavender shade
    "IP_Straw": dict(swatch=6, kind="exact", tile=1.75, metal=0.0, normal=1.0, smooth=.12, svar=.04, inset=.02),  # ice-house mats
    "IP_Stripe": dict(swatch=7, kind="stripe", tile=.6, metal=0.0, normal=.4, smooth=.45, svar=.05, inset=.02),  # slides, poles
    "IP_Iron": dict(swatch=8, kind="tile", tile=1.2, metal=.85, normal=.5, smooth=.45, svar=.08, inset=.02),  # rails, straps
    "IP_Shingle": dict(swatch=9, kind="exact", tile=1.6, metal=0.0, normal=1.0, smooth=.25, svar=.05, inset=.02),  # roofs
    "IP_Cranberry": dict(swatch=10, kind="tile", tile=1.6, metal=0.0, normal=.8, smooth=.40, svar=.08, inset=.02),  # fair
    "IP_Needles": dict(swatch=11, kind="tile", tile=1.0, metal=0.0, normal=1.0, smooth=.20, svar=.05, inset=.02),  # firs
}

# 12-21 second pass, the user "벽이랑 눈 시트처럼 더 다듬어" (seeing T1 beside the first bake):
# - the stone: the first bake was pulled toward the concept panel's paler wall (sat .6, panel HLS saturation about .25,
#   measured on IP_D's sunlit bank faces) - the user wants the sheet's: the swatch's own colour again (no `sat`). And the
#   sheet's raised, rounded blocks: "blocks" = the sheet's units relaid like "mosaic", but with their mirror images in place
#   of ct's half-and-half crossings (those blended two blocks mid-face), and a rounded pillow under each block in the height
#   (`pillow`), so the normal map lifts each face and rounds its edges the way the swatch draws them.
# - the snow: the first bake ("tile") flattened the broad light - and the sheet's soft round lumps were that light. "snow" =
#   the swatch's periodic component (lumps kept where drawn); the lumps go into the height (broad luminance) and the
#   colour keeps `shade` of their drawn shading, so the studio light gives back the rest.

# The stone swatch's joints (found on IP_T1, 12-21, ip_t1_probe): rows y 69 · 177 · 268; band 69-177 joints x 89 · 283,
# band 177-268 x 197 (its block starts at the swatch's left edge). Courses about 108 px, a block about 194 px wide.
MOSAIC = {
    "IP_Stone": dict(units=[(69, 177, 89, 283, None), (177, 268, 3, 197, None)],
                     course=106, rows=4, per_row=2, px=440, seed=11),
}


def _stripe(img, box, inset, size):
    """Whole periods of the candy stripe: the columns where the band colour changes (pink <-> cream, by red minus
    green), from the first whole pink band's left edge to the last one's (on IP_T1 one period, 135 px)."""
    src = bt.crop(img, box, inset)
    warm = (src[..., 0] - src[..., 1]).mean(0)                     # pink: red well above green; cream: nearly level
    warm = np.convolve(warm, np.ones(9) / 9, "same")               # the wood grain's flicker out
    pink = warm > (np.percentile(warm, 90) + np.percentile(warm, 10)) / 2
    edges = [i for i in range(1, len(pink)) if pink[i] and not pink[i - 1]]   # a pink band's left edge
    if edges and edges[0] <= 3:                                    # the swatch's own edge, not a band's
        edges = edges[1:]
    assert len(edges) >= 2, ("stripe edges", edges)
    a, b = edges[0], edges[-1]                                     # whole periods only (one or more)
    print("IP_STRIPE edges", edges, "window", a, b, "periods", len(edges) - 1)
    win = src[:, a:b]
    win = ct._resize(win, size, size)
    return np.clip(np.stack([rt.periodic(win[..., c]) for c in range(3)], -1), 0, 1).astype(np.float32)


def _blocks(name, img, box, size):
    """The sheet's stone units laid again in courses (ct._mosaic's layout), each unit or its mirror image, with a rounded
    pillow per unit in a second channel: (colour, pillow 0..1)."""
    o = MOSAIC[name]
    sw = img[box[0]:box[1], box[2]:box[3]].astype(np.float32)
    H = o["course"]
    units = []
    for (y0, y1, x0, x1, _fix) in o["units"]:
        u = ct._resize(sw[y0:y1, x0:x1], H, x1 - x0)
        units += [u, u[:, ::-1].copy()]

    def pillow(h, w, r):
        y = np.minimum(np.arange(h) + .5, h - np.arange(h) - .5)[:, None]
        x = np.minimum(np.arange(w) + .5, w - np.arange(w) - .5)[None, :]
        d = np.minimum(np.minimum(y, x) / r, 1.0)
        return (np.sin(d * np.pi / 2) ** .8).astype(np.float32)
    rng = np.random.default_rng(o["seed"])
    W, unit_w = o["px"], o["px"] / o["per_row"]
    bands, pills, last = [], [], None
    for k in range(o["rows"]):
        pick = []
        while len(pick) < o["per_row"]:
            c = int(rng.integers(0, len(units)))
            if c != last and (not pick or c != pick[-1]):
                pick.append(c)
                last = c
        band = np.concatenate([units[c] * rng.uniform(.97, 1.03) for c in pick], 1)
        pb = np.concatenate([pillow(H, units[c].shape[1], 13.0) for c in pick], 1)
        band, pb = ct._resize(band, H, W), ct._resize(pb[..., None], H, W)[..., 0]
        shift = int(round((k % 2) * unit_w / 2 + rng.uniform(-.08, .08) * unit_w))
        bands.append(np.roll(band, shift, 1))
        pills.append(np.roll(pb, shift, 1))
    wall = ct._resize(np.concatenate(bands, 0), W, W)
    pil = ct._resize(np.concatenate(pills, 0)[..., None], W, W)[..., 0]
    col = np.clip(ct._resize(wall, size, size), 0, 1).astype(np.float32)
    pil = np.clip(ct._resize(pil[..., None], size, size)[..., 0], 0, 1).astype(np.float32)
    return col, pil


def _snow(img, box, inset, shade, size):
    """The swatch's periodic component (its lumps where drawn); the colour keeps `shade` of the drawn light, the broad
    luminance becomes the height. (colour, height)."""
    col = ct._exact(box, img, inset, 0, size)
    lum = col @ LUM
    mean = col.reshape(-1, 3).mean(0)
    soft = mean + (col - mean) * shade
    broad = rt.blur(lum, size / 64.0)
    h = (broad - broad.mean()) * 6 + (lum - rt.blur(lum, 3.0)) * 2
    return np.clip(soft, 0, 1).astype(np.float32), h.astype(np.float32)


def build_material(name, img, boxes, size=N):
    s = LIBRARY[name]
    box = boxes[s["swatch"]]
    kind = s["kind"]
    if kind == "mosaic":
        col, h = ct._mosaic(name, img, box, size)
        source = "the sheet's own blocks relaid, IP_T1 swatch %d" % (s["swatch"] + 1)
    elif kind == "blocks":
        col, pil = _blocks(name, img, box, size)
        lum = col @ LUM
        h = pil * s["pillow"] + (lum - rt.blur(lum, size / 24.0)) * 4 + (rt.blur(lum, 1.5) - rt.blur(lum, 8.0)) * 3
        source = "the sheet's own blocks relaid (mirrors, pillows), IP_T1 swatch %d" % (s["swatch"] + 1)
    elif kind == "snow":
        col, h = _snow(img, box, s["inset"], s["shade"], size)
        col = (col * s.get("gain", 1.0)).astype(np.float32)   # PBR snow: albedo under about .9, the light does the rest
        if "white" in s:                                        # (12-21) lifted to the sheet's lit white, sat below
            col = np.clip(col * (s["white"] / float((col @ LUM).mean())), 0, 1).astype(np.float32)
        source = "IP_T1 swatch %d (snow: lumps kept, in the height)" % (s["swatch"] + 1)
    else:
        if kind == "exact":
            col = ct._exact(box, img, s["inset"], s.get("rim", 0), size)
        elif kind == "stripe":
            col = _stripe(img, box, s["inset"], size)
        else:
            col = bt.tile_from(bt.crop(img, box, s["inset"]), size)
        lum = col @ LUM
        h = (lum - rt.blur(lum, 12.0)) * 8 + (rt.blur(lum, 3.0) - rt.blur(lum, 24.0)) * 6
        source = "IP_T1 swatch %d (%s)" % (s["swatch"] + 1, kind)
    if "sat" in s:                                              # toward its own grey (see the note above LIBRARY's stone)
        g = (col @ LUM)[..., None]
        col = np.clip(g + (col - g) * s["sat"], 0, 1).astype(np.float32)
    lum = col @ LUM
    detail = np.clip(.5 + (lum - rt.blur(lum, 8.0)) * 4, 0, 1)
    sm = np.clip(s["smooth"] + s["svar"] * (detail - .5) * 2, 0, 1)
    rt.save_png(np.concatenate([col, sm[..., None]], -1).astype(np.float32), os.path.join(LIB, name + "_Albedo.png"))
    rt.save_png(rt.normal_map(h, s["normal"]), os.path.join(LIB, name + "_Normal.png"))
    swatch = bt.crop(img, box, .05).reshape(-1, 3)
    hexs = lambda c: "#%02X%02X%02X" % tuple(int(round(min(max(v, 0), 1) * 255)) for v in c)
    return {"tile": s["tile"], "metallic": s["metal"], "smoothness": float(sm.mean()), "size": size, "kind": kind,
            "cutout": False, "view": view(name), "mean": hexs(col.reshape(-1, 3).mean(0)),
            "sheet": hexs(np.median(swatch, 0)), "source": source}


def view(name):
    """Metres of material the sheet's swatch shows (the compare still draws each slab at that size)."""
    s = LIBRARY[name]
    if s["kind"] in ("mosaic", "blocks"):
        return 324 / (MOSAIC[name]["px"] / s["tile"])
    return s["tile"]


def stills(info):
    """The twelve tiles on bevelled slabs in the sheet's 4 x 3 order beside IP_T1, then a 3 m stretch of each."""
    import bpy, bmesh
    import pg_kit as k
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rk.LIB = LIB
    names = sorted(LIBRARY, key=lambda n: LIBRARY[n]["swatch"])
    col = bpy.data.collections.new("IP T1 tiles")
    bpy.context.scene.collection.children.link(col)
    for i, name in enumerate(names):
        r, c = divmod(i, 4)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(1.2, .12, 1.2), verts=bm.verts)
        ob = k.new_object(name, bm, col)
        ob.data.materials.append(rk._material(bpy, name, info[name], info[name]["view"]))
        k.surface_uvs(ob)
        print("IP_ALIGN", name, ct._align(ob))
        k.bevel(ob, .03, 3)
        ob.location = (c * 1.4, 0, -r * 1.4)
    sc, cam = k.still_setup(1100, 820, lens=50)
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


def focus(info, names, img, boxes):
    """Each named swatch (left) beside its tile on a slab, head-on in the studio light (right), big: the close look the
    user asked for (12-21 "벽이랑 눈 시트처럼 더 다듬어") - stills/t0/focus_<name>.png."""
    import bpy, bmesh
    import pg_kit as k
    rk.LIB = LIB
    out_dir = os.path.join(HERE, "stills", "t0")
    os.makedirs(out_dir, exist_ok=True)
    for name in names:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        col = bpy.data.collections.new("focus")
        bpy.context.scene.collection.children.link(col)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(1.2, .12, 1.2), verts=bm.verts)
        ob = k.new_object(name, bm, col)
        ob.data.materials.append(rk._material(bpy, name, info[name], info[name]["view"]))
        k.surface_uvs(ob)
        ct._align(ob)
        sc, cam = k.still_setup(900, 900, lens=50)
        ramp = next(n for n in sc.world.node_tree.nodes if n.type == "VALTORGB")
        ramp.color_ramp.elements[0].color = (.45, .45, .45, 1)
        ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1)
        k.aim(cam, (0, 0, 0), 0, 0, 1.75)
        tmp = os.path.join(out_dir, "_tmp.png")
        ref = os.path.join(out_dir, "_ref.png")
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        sw = bt.crop(img, boxes[LIBRARY[name]["swatch"]], .01)
        rt.save_png(np.concatenate([sw, np.ones(sw.shape[:2] + (1,), np.float32)], -1), ref)
        k.compare(ref, tmp, os.path.join(out_dir, "focus_%s.png" % name))
        os.remove(tmp)
        os.remove(ref)
    print("FOCUS", out_dir)


def main(args):
    flags = {"stills", "focus"}
    names = [a for a in (args[0].split(",") if args and args[0] not in flags else []) if a] or list(LIBRARY)
    os.makedirs(LIB, exist_ok=True)
    ct.LIBRARY.update(LIBRARY)                                  # ct._mosaic reads its module's tables
    ct.MOSAIC.update(MOSAIC)
    path = os.path.join(LIB, "ip_textures.json")
    info = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    info = {k_: v for k_, v in info.items() if k_ in LIBRARY or k_ in ("IP_Mortar", "IP_Mint", "IP_Sand", "IP_Ginger", "IP_Copper", "IP_Lilac", "IP_Steel", "IP_Holly", "IP_Knit", "IP_KnitGreen", "IP_Carrot", "IP_Satin", "IP_Lacquer", "IP_Twig", "IP_Pine", "IP_Wrap", "IP_SnowClay", "IP_Coal", "IP_Blush")}   # (ip_mortar.py's, ip_mint.py's, ip_treats.py's)
    img = rt.load_png(T1)
    boxes = ct._cells(img)
    for nm in names:
        info[nm] = build_material(nm, img, boxes)
        print("IP_TEX", nm, info[nm])
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)
    if "focus" in args:
        focus(info, names, img, boxes)
    if "stills" in args:
        stills(info)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
