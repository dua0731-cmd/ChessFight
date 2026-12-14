"""Royal portrait gallery material library (G0, pg-floor, 2026-12-11; PLAN.md 2-2 slot names).

    blender -b --factory-startup --python pg_textures.py -- [names] [stills]

Into textures/library (+ pg_textures.json, read by pg_kit.preview_materials and later the Unity material writer):
PG_<Name>_Albedo.png (sRGB colour, alpha = smoothness; PG_Mesh: alpha = the wire, cut out) and _Normal.png (OpenGL +Y),
one seamless tile a material, `tile` = metres one tile covers on the models' metre UVs (Unity tiling = 1 / tile).

Source: the Codex swatch sheet PG_T1 (Docs/PawnRush/ConceptArt/PortraitGalleryAssets/AssetRefs/PG_T1_material_swatches.png,
3 x 4 on white, row-major: crimson fabric, cream ashlar, walnut, honey planks / gilt scrolls, riveted iron, wire mesh,
plaster / diamond floor, red runner, ivory, ebony), each cropped and made to tile the banquet hall's way (bh_textures:
Moisan periodic split + edge blend, broad drift flattened, pulled toward the plan's colour). Two are drawn instead:
  - PG_Floor: a checker cannot survive the tiling blend, so it is rebuilt exactly periodic from the swatch's own light
    and dark stone colours and its veins - square to the walls, 1 m squares (G8 floor, 12-12: PG_A02e's polished
    cream and grey checker; it was 45 degree diamonds, used by no model yet);
  - PG_FloorBorder: the same light stone alone in 1 m slabs, for the band between the gilt line and the walls (A02e);
  - PG_Mesh: a square wire grid, the swatch's wire colour, alpha = wire.
Slots with no swatch (glass, brass, cloth, paint) stay colour-only materials (pg_kit.SLOTS colours).
"""
import json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "BanquetHall"))
import bh_textures as bt          # noqa: E402  (swatch boxes, crop, tile_from)
rt = bt.rt                        # rcy_textures helpers

T1 = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "PortraitGalleryAssets", "AssetRefs", "PG_T1_material_swatches.png")
LIB = os.path.join(HERE, "textures", "library")
N = 1024
PULL = .6

# name: (T1 swatch (row-major 0..11) or None, target colour (sRGB, pg_kit's), tile m, metallic, normal strength,
#        smoothness, smoothness variation, inset (0..0.5 of the swatch cut off each side before tiling))
LIBRARY = {
    "PG_Fabric": (0, "#8E1622", .6, 0.0, .8, .14, .04, .04),      # crimson woven cloth
    "PG_Stone": (1, "#E4D2B0", 1.2, 0.0, 1.0, .30, .06, .03),     # cream dressed stone, its joints taken out (blocks are modelled)
    # the user 12-13 (via pg-air): "2번 째 사진 3번 째 사진 텍스쳐를 1번째 사진 텍스쳐로 변경해" - the foyer arch and the G8
    # pilasters ("PG | sandstone", was a plain #E6BE85) take the cream stone's own tile; the slot's name stays (no re-export)
    "PG_Sandstone": (1, "#E4D2B0", 1.2, 0.0, 1.0, .30, .06, .03),
    "PG_Walnut": (2, "#6A3C1E", 1.6, 0.0, .7, .55, .08, .05),     # dark walnut, flowing figure
    "PG_Wood": (3, "#C27A36", 1.0, 0.0, 1.0, .35, .06, .03),      # honey planks, a board about 0.2 m
    "PG_Gold": (4, "#F2BA3C", .8, 1.0, .05, .84, .03, .05),       # polished gilt: the swatch's leaf, its scrolls flattened away
    "PG_Iron": (5, "#3A3633", .8, .8, .6, .35, .08, .16),         # dark iron plate (the rivets cut off: the models' own)
    "PG_Steel": (5, "#8C8984", .8, .8, .6, .55, .08, .16),        # light grey steel: the iron swatch brightened (pg-air 12-13: A02c beam straps)
    "PG_Mesh": (6, "#4A4744", .4, .8, .5, .45, .04, .0),          # wire mesh, 5 cm squares (drawn; alpha = wire)
    "PG_Plaster": (7, "#EADFCB", 2.0, 0.0, .8, .12, .05, .05),    # pale plaster
    "PG_Floor": (8, "#D8CDB8", 2.0, 0.0, .2, .80, .04, .02),      # polished cream and grey stone, 1 m squares (drawn)
    "PG_FloorBorder": (8, "#E8DDC6", 2.0, 0.0, .2, .80, .04, .02),  # the border band: the light stone, 1 m slabs (drawn)
    "PG_Carpet": (9, "#8A1E26", 1.0, 0.0, .9, .10, .04, .22),     # the runner's red field (its gold borders cut off)
    "PG_Ivory": (10, "#EFE3C8", 1.0, 0.0, .3, .60, .04, .05),     # white pieces' glaze
    "PG_Ebony": (11, "#1E1A18", 1.0, 0.0, .4, .68, .05, .05),     # black pieces' glaze
}
LUM = np.array([.2126, .7152, .0722], np.float32)


def _pull(col, target, pull=PULL):
    tgt = rt.hexc(target)
    return np.clip(col * (1 + pull * (tgt / np.clip(col.reshape(-1, 3).mean(0), 1e-3, None) - 1))[None, None, :], 0, 1)


def _no_joints(c):
    lum = c @ LUM
    k = np.stack([rt.blur_any(c[..., i], 6.0) for i in range(3)], -1)
    dark = (lum - rt.blur_any(lum, 6.0)) < -.035
    m = rt.blur_any(dark.astype(np.float32), 2.0)
    m = np.clip(m * 3, 0, 1)[..., None]
    fill = np.stack([rt.blur_any(c[..., i] * (1 - m[..., 0]), 12.0) / np.clip(rt.blur_any(1 - m[..., 0], 12.0), 1e-3, None)
                     for i in range(3)], -1)
    return (c * (1 - m) + fill * m).astype(np.float32)


def _noise(size, seed, falloff=2.2, low=2):
    """Exactly periodic fractal noise (random phases, 1/f^falloff spectrum, no frequencies under `low`), -1 .. 1."""
    r = np.random.default_rng(seed)
    f = np.fft.fftfreq(size) * size
    fy, fx = np.meshgrid(f, f, indexing="ij")
    k_ = np.hypot(fx, fy)
    amp = np.where(k_ >= low, 1.0 / np.maximum(k_, 1) ** falloff, 0.0)
    n = np.real(np.fft.ifft2(amp * np.exp(2j * np.pi * r.random((size, size)))))
    return n / np.abs(n).max()


# A02e's two stones (sampled off pg_g8_ref_A02e_floor_stone.png, the PNG's own values; the grey a shade cooler)
FLOOR_LIGHT = np.array([.955, .905, .820], np.float32)
FLOOR_DARK = np.array([.800, .765, .720], np.float32)


def _floor(img, box, size, target, plain=False):
    """Exactly periodic square checker (PG_A02e, 12-12): two 1 m squares a tile each way, its cream and grey stones, soft
    marble veins drawn from periodic noise (each square its own: the noise is shifted per square), a thin dark joint.
    plain: the light stone alone in the same 1 m slabs (the border band). The T1 swatch is no longer read: its diamond
    joints showed through as veins."""
    y, x = (np.mgrid[0:size, 0:size] + .5) / size * 2          # two squares a tile
    u, v = x, y
    sq = (np.floor(u) + np.floor(v) * 2).astype(int)           # which of the tile's four squares
    chk = np.ones_like(u) if plain else (np.floor(u) + np.floor(v)) % 2
    veins = np.zeros((size, size), np.float32)
    for i in range(4):                                          # each square's own veins (a different noise field)
        n1, n2 = _noise(size, 11 + i, 1.8, 2), _noise(size, 31 + i, 2.4, 3)
        line = np.exp(-(np.abs(n1 + .35 * n2) / .035) ** 2)        # thin meandering level lines
        fine = np.exp(-(np.abs(_noise(size, 51 + i, 1.6, 6)) / .02) ** 2) * .4
        cloud = _noise(size, 71 + i, 2.6, 1) * .5
        veins = np.where(sq == i, line + fine + cloud * .25, veins)
    body = np.where(chk[..., None] > .5, FLOOR_LIGHT[None, None, :], FLOOR_DARK[None, None, :])
    tone = np.where(chk > .5, -.06, -.09)                       # veins a little darker than the stone
    col = body * (1 + tone[..., None] * veins[..., None])
    edge = np.minimum(np.minimum(u % 1, 1 - u % 1), np.minimum(v % 1, 1 - v % 1))   # distance to a joint (squares)
    joint = np.clip(1 - edge / .004, 0, 1)
    col = col * (1 - .3 * joint[..., None])
    h = -veins * .15 - joint * .6
    return np.clip(col, 0, 1).astype(np.float32), h.astype(np.float32), "drawn: PG_A02e's square checker, noise veins"


def _mesh(img, box, size):
    """Square wire grid, 8 x 8 squares a tile; the swatch's wire colour; alpha = wire (cut out in Unity)."""
    c = bt.crop(img, box, .03)
    lum = c @ LUM
    wire = np.median(c[lum < np.percentile(lum, 15)], 0)
    t = (np.arange(size) + .5) / size * 8
    d = np.minimum(t % 1, 1 - t % 1)
    r = .075                                                   # half the wire's width, in squares
    a1 = np.clip((r - d) / .02 + .5, 0, 1)
    cover = np.maximum(a1[None, :], a1[:, None])
    # round wires: a highlight down the middle, the crossings sit one over the other (woven)
    prof = np.clip(1 - d / r, 0, 1)
    hx, hy = prof[None, :] * np.ones((size, 1)), prof[:, None] * np.ones((1, size))
    over = ((np.floor(t)[None, :] + np.floor(t)[:, None]) % 2) > .5
    h = np.where(over, np.maximum(hx * 1.2, hy), np.maximum(hx, hy * 1.2))
    col = wire[None, None, :] * (.75 + .5 * h[..., None])
    return np.clip(col, 0, 1).astype(np.float32), cover.astype(np.float32), (h * 3).astype(np.float32)


def build_material(name, img, boxes, size=N):
    idx, target, tile, metal, strength, smooth0, smooth_var, inset = LIBRARY[name]
    source = "PG_T1 swatch %d" % (idx + 1)
    alpha = None
    if name in ("PG_Floor", "PG_FloorBorder"):
        col, h, source = _floor(img, boxes[idx], size, target, plain=name == "PG_FloorBorder")
    elif name == "PG_Mesh":
        col, alpha, h = _mesh(img, boxes[idx], size)
        source = "drawn grid, PG_T1 swatch 7's wire colour"
    else:
        c = bt.crop(img, boxes[idx], inset)
        if name == "PG_Carpet":                                # the field between the gold borders only
            w = c.shape[1]
            c = c[:, int(w * .12):int(w * .88)]
        if name in ("PG_Stone", "PG_Sandstone"):               # take the ashlar's joints out: thin dark lines -> their surroundings
            c = _no_joints(c)
        col = bt.tile_from(c, size)
        if name == "PG_Gold":                                  # plain polished leaf: keep only a whisper of the scrolls
            mean = col.reshape(-1, 3).mean(0)
            col = mean + (col - mean) * .06
        col = _pull(col, target)
        lum = col @ LUM
        h = (lum - rt.blur(lum, 12.0)) * 8 + (rt.blur(lum, 3.0) - rt.blur(lum, 24.0)) * 6
    lum = col @ LUM
    detail = np.clip(.5 + (lum - rt.blur(lum, 8.0)) * 4, 0, 1)
    sm = np.clip(smooth0 + smooth_var * (detail - .5) * 2, 0, 1)
    a = alpha if alpha is not None else sm
    rt.save_png(np.concatenate([col, a[..., None]], -1).astype(np.float32), os.path.join(LIB, name + "_Albedo.png"))
    rt.save_png(rt.normal_map(h, strength), os.path.join(LIB, name + "_Normal.png"))
    rgb = col.reshape(-1, 3).mean(0)
    got = {"tile": tile, "metallic": metal, "smoothness": float(sm.mean()), "size": size,
           "mean": "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in rgb), "target": target, "source": source}
    if alpha is not None:
        got["alpha"] = "cutout"
    return got


def stills():
    """The twelve tiles on bevelled slabs in the sheet's 4 x 3 order, rendered and set beside PG_T1."""
    import bpy, bmesh
    import pg_kit as k
    bpy.ops.wm.read_factory_settings(use_empty=True)
    k.preview_materials()
    names = list(LIBRARY)
    slots = {v[0]: key for key, v in k.SLOTS.items()}
    col = bpy.data.collections.new("PG T1 tiles")
    bpy.context.scene.collection.children.link(col)
    for i, name in enumerate(names):
        r, c = divmod(i, 4)
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(1.2, .12, 1.2), verts=bm.verts)
        ob = k.new_object(name, bm, col, (slots[name][5:],))
        k.surface_uvs(ob)
        k.bevel(ob, .03, 3)
        ob.location = (c * 1.4, 0, -r * 1.4)
        if name == "PG_Mesh":
            ob.scale.y = .1
    k.preview_materials()
    m = k.slot("mesh")                                         # the wire cut out, as Unity will
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    t = next(n for n in nt.nodes if n.type == "TEX_IMAGE" and "Albedo" in n.image.name)
    for l in list(p.inputs["Roughness"].links):
        nt.links.remove(l)
    p.inputs["Roughness"].default_value = .5
    nt.links.new(t.outputs["Alpha"], p.inputs["Alpha"])
    try:
        m.surface_render_method = "DITHERED"
    except Exception:
        m.blend_method = "CLIP"
    sc, cam = k.still_setup(1100, 820, lens=50)
    k.aim(cam, (2.1, 0, -1.4), 0, 0, 9.6)
    out_dir = os.path.join(HERE, "stills", "g0", "parts")
    tmp = os.path.join(out_dir, "_tmp.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(T1, tmp, os.path.join(out_dir, "textures_compare.png"))
    os.remove(tmp)
    # the tiles at game scale: a stretch of each on a 3 m plate seen at an angle (repeat visible or not)
    for ob in col.objects:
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
    names = [a for a in (args[0].split(",") if args and args[0] not in ("stills",) else []) if a] or list(LIBRARY)
    os.makedirs(LIB, exist_ok=True)
    path = os.path.join(LIB, "pg_textures.json")
    info = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    img = rt.load_png(T1)
    boxes = bt.cells_on_white(img, 3, 4)
    assert len(boxes) == 12, boxes
    for nm in names:
        info[nm] = build_material(nm, img, boxes)
        print("PG_TEX", nm, info[nm])
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
