"""Royal portrait gallery: the portrait canvas atlas (G0, pg-floor, 2026-12-11).

    blender -b --factory-startup --python pg_canvas.py -- atlas stills

Ten paintings of the chess-kingdom royals (Codex, Docs/PawnRush/ConceptArt/PortraitGalleryAssets/Canvases/PGC_*.png,
prompt PROMPT_canvases.md) packed at their own size into one 4096 x 4096 atlas, canvas/pg_canvas_atlas.png - the
"PG | canvas" slot (PG_Canvas, UVs kept). Every frame of the gallery shows one of them:

    pg_parts.gilt_frame(..., picture="queen")            # the middle of the painting, cropped to the opening's shape
    pg_canvas.uv(picture, aspect, s, t) -> (u, v)       # s, t in 0..1 across the opening

Layout (pixels, origin bottom left): seven portraits 1024 x 1536 (two rows of four, the last cell holding the
equestrian king turned a quarter, landscape), two landscapes 1536 x 1024 along the bottom, and a 1024 square of
plain linen (the back of a canvas: torn canvases, the backs in the picture store).
"""
import os, sys
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "PortraitGalleryAssets", "Canvases")
ATLAS = os.path.join(HERE, "canvas", "pg_canvas_atlas.png")
PX = 4096
INSET = 6            # pixels kept off a cell's edge, so mip levels never bleed the next painting in

# name: (source file, x, y, w, h, turned) - w, h the cell in the atlas; turned = a landscape stood up a quarter
# turn anticlockwise (its right edge at the cell's top)
CELLS = {
    "king_throne":     ("PGC_01_king_throne.png",       0, 2560, 1024, 1536, False),
    "queen":           ("PGC_02_queen.png",          1024, 2560, 1024, 1536, False),
    "bishop":          ("PGC_03_bishop.png",         2048, 2560, 1024, 1536, False),
    "knight":          ("PGC_04_knight.png",         3072, 2560, 1024, 1536, False),
    "rook":            ("PGC_05_rook.png",              0, 1024, 1024, 1536, False),
    "new_king":        ("PGC_08_new_king.png",       1024, 1024, 1024, 1536, False),
    "crown":           ("PGC_10_crown_still_life.png", 2048, 1024, 1024, 1536, False),
    "equestrian":      ("PGC_07_equestrian_king.png", 3072, 1024, 1024, 1536, True),
    "royal_family":    ("PGC_06_royal_family.png",      0,    0, 1536, 1024, False),
    "palace":          ("PGC_09_palace_view.png",    1536,    0, 1536, 1024, False),
    "linen":           (None,                        3072,    0, 1024, 1024, False),
}


def aspect_of(name):
    """The painting's own width / height."""
    _, _, _, w, h, turned = CELLS[name]
    return h / w if turned else w / h


def uv(name, aspect, s, t):
    """Atlas UV of the point (s, t) of an opening of shape `aspect` (w / h) showing the middle of painting `name`."""
    _, x, y, w, h, turned = CELLS[name]
    pa = aspect_of(name)
    if aspect > pa:                       # a wider opening: the painting's full width, its middle band of height
        t = .5 + (t - .5) * pa / aspect
    else:
        s = .5 + (s - .5) * aspect / pa
    if turned:
        lx, ly = 1 - t, s
    else:
        lx, ly = s, t
    i = INSET
    return ((x + i + lx * (w - 2 * i)) / PX, (y + i + ly * (h - 2 * i)) / PX)


def _load(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)


def _fit(a, h, w):
    """Bilinear resize to (h, w); the paintings already come at their cell size, this only guards odd ones."""
    if a.shape[:2] == (h, w):
        return a
    y = np.linspace(0, a.shape[0] - 1, h)
    x = np.linspace(0, a.shape[1] - 1, w)
    y0, x0 = np.floor(y).astype(int), np.floor(x).astype(int)
    y1, x1 = np.minimum(y0 + 1, a.shape[0] - 1), np.minimum(x0 + 1, a.shape[1] - 1)
    fy, fx = (y - y0)[:, None, None], (x - x0)[None, :, None]
    top = a[y0][:, x0] * (1 - fx) + a[y0][:, x1] * fx
    bot = a[y1][:, x0] * (1 - fx) + a[y1][:, x1] * fx
    return top * (1 - fy) + bot * fy


def _linen(h, w):
    """Plain unprimed linen: warm grey-brown with a faint weave."""
    rng = np.random.default_rng(7)
    yy, xx = np.mgrid[0:h, 0:w]
    weave = .5 + .25 * np.sin(xx * 1.9) * np.sin(yy * 1.7) + .25 * rng.random((h, w))
    base = np.array([.42, .34, .24])
    rgb = base[None, None, :] * (.86 + .14 * weave[..., None])
    return np.concatenate([rgb, np.ones((h, w, 1))], 2).astype(np.float32)


def build_atlas():
    atlas = np.zeros((PX, PX, 4), np.float32)
    atlas[..., 3] = 1
    missing = []
    for name, (fn, x, y, w, h, turned) in CELLS.items():
        if fn is None:
            atlas[y:y + h, x:x + w] = _linen(h, w)
            continue
        p = os.path.join(SRC, fn)
        if not os.path.exists(p):
            missing.append(fn)
            continue
        a = _load(p)                                   # rows bottom-up
        if turned:
            a = _fit(a, w, h)                          # the landscape at (cell h) x (cell w) ...
            a = a[::-1, :].transpose(1, 0, 2)          # ... stood up: its right edge at the cell's top
        else:
            a = _fit(a, h, w)
        a[..., 3] = 1
        atlas[y:y + h, x:x + w] = a
    os.makedirs(os.path.dirname(ATLAS), exist_ok=True)
    img = bpy.data.images.new("pg canvas atlas", PX, PX, alpha=False)
    img.pixels.foreach_set(atlas.ravel())
    img.filepath_raw = ATLAS
    img.file_format = "PNG"
    img.save()
    print("ATLAS", ATLAS, "missing:", missing or "none")
    return img


def canvas_material_preview():
    """For stills: the PG | canvas slot shows the atlas."""
    import pg_kit as k
    m = k.slot("canvas")
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    t = next((n for n in nt.nodes if n.type == "TEX_IMAGE"), None) or nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(ATLAS, check_existing=True)
    t.interpolation = "Cubic"
    nt.links.new(t.outputs["Color"], p.inputs["Base Color"])
    p.inputs["Roughness"].default_value = .55          # a varnished oil


# The salon hang for the still: (picture, inner w, inner h, rail, x, z) on a 9 m wall, x along the wall
HANG = (
    ("rook",         .6, .9, .14, .7, 3.4),
    ("king_throne",  1.1, 1.65, .2, 2.0, 3.4),
    ("royal_family", 2.0, 1.33, .22, 4.25, 3.4),
    ("queen",        1.1, 1.65, .2, 6.5, 3.4),
    ("new_king",     .6, .9, .14, 7.8, 3.4),
    ("equestrian",   2.4, 1.6, .26, 4.25, 6.0),
    ("bishop",       .7, 1.05, .14, 1.9, 5.6),
    ("knight",       .7, 1.05, .14, 6.6, 5.6),
    ("palace",       1.1, .73, .12, 1.9, 7.2),
    ("crown",        .6, .9, .12, 6.6, 7.2),
)


def main(args):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sys.path.insert(0, HERE)
    import pg_kit as k
    import pg_parts
    import pg_walls_tripo as w
    if "atlas" in args or not os.path.exists(ATLAS):
        build_atlas()
    if "stills" not in args:
        return
    col = bpy.data.collections.new("PG G0 canvases")
    bpy.context.scene.collection.children.link(col)
    src = w.load_bay()
    sec = w.Section(src)
    w.bake(src, sec)
    src.hide_render = True
    L = 7 * w.REPEAT
    w.wall_run(sec, [(0, 0), (L, 0)], 9.0, "PG wall salon test", origin=0, collection=col)
    tris = 0
    for pic, iw, ih, rail, x, z in HANG:
        fr = pg_parts.gilt_frame("PG frame " + pic, iw, ih, rail=rail, depth=rail * .7, collection=col, picture=pic)
        fr.location = (x, -.02, z)
        tris += k.tris([fr] + list(fr.children))
    canvas_material_preview()
    print("FRAMES %d, %d tris" % (len(HANG), tris))
    out_dir = os.path.join(HERE, "stills", "g0", "parts")
    sc, cam = k.still_setup(1100, 1300, lens=50)
    k.aim(cam, (L / 2, 0, 4.9), 0, 4, 19)
    sc.render.filepath = os.path.join(out_dir, "canvas_salon_wall.png")
    bpy.ops.render.render(write_still=True)
    sc.render.resolution_x, sc.render.resolution_y = 1100, 800
    k.aim(cam, (4.25, 0, 3.6), -22, 6, 6.2)
    sc.render.filepath = os.path.join(out_dir, "canvas_salon_close.png")
    bpy.ops.render.render(write_still=True)
    print("STILLS", out_dir)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
