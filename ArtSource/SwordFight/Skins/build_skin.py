# Sword skins (king / rook / bishop / knight): game model from the painted Tripo parts (paint_skin.py).
# Run: blender -b --python build_skin.py -- <King|Rook|Bishop|Knight>
# Out (<Piece>/Export/): <Piece>Skin_<Name>.fbx + _Albedo.png + _MetalSmooth.png (metal in RGB, smoothness in A),
# one mesh, one material, one UV set, standing along +Y like Assets/Resources/SwordFightSwords/<Piece>.fbx.
#
# Fit to the piece's default sword (mesh-local Y, measured from its FBX): the blade tip on the default's tip, and the
# skin's grip lower end where SwordFightPawn.UpdateSwordModel puts the hand on the default (its lowest point + the
# knob, 0.095, or 0.14 for the rook), so the cut reaches as far and the hand holds the same spot of the blade line.
# The skin's pommel then hangs lower than the default's: the hand sits KNOB (printed) above the skin's own lowest point,
# which the skin's equip code has to use in place of the default's knob. The grip's axis goes on the origin.
#
# Sheet pieces (the bishop): the colours come from the concept sheets themselves, not from the part paint. The Tripo
# blade (lumpy panes) is replaced by a clean blade of the same outline and cross-section, the sheets' front / back /
# side pictures are projected onto the model, and the sheet's tracery comes back as relief in a tangent-space normal
# map (OpenGL, Y+; Unity: texture type Normal map, URP Lit _BumpMap). Extra out: _Normal.png.
import bpy, bmesh, math, mathutils, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
PIECE = sys.argv[sys.argv.index("--") + 1]
L = PIECE.lower()
NAME = {"King": "KingSkin_JadeSeal", "Rook": "RookSkin_FrostCitadel", "Bishop": "BishopSkin_StainedGlass",
        "Knight": "KnightSkin_ForkedLightning"}[PIECE]
OUT = os.path.join(HERE, PIECE, "Export"); os.makedirs(OUT, exist_ok=True)
TEX = 2048
TARGET_FACES = int(os.environ.get("TARGET_FACES", "50000"))
# default sword: (lowest y, tip y, knob); skin: grip lower end in the Tripo model's height (0 pommel .. 1 tip)
DEFAULT = {"King": (-0.2904, 0.8800, 0.095), "Rook": (-0.4477, 0.8800, 0.14), "Bishop": (-0.1429, 0.9185, 0.095),
           "Knight": (-0.1804, 0.8800, 0.095)}[PIECE]
GRIP_LOW = {"King": 0.148, "Rook": 0.151, "Bishop": 0.112, "Knight": 0.165}[PIECE]
# Sheet pieces, in the Tripo model's units (x width, y thickness, z 0 pommel .. 1 tip):
#  drop_from / drop / cut_*: the Tripo blade parts taken out (parts starting above drop_from, the listed ones, and the
#    faces of the part cut_part above cut_z, the blade's frame that grows out of the hilt cage);
#  blade_from: the new blade starts inside the cage; blade_hw: its half width where the sides run straight;
#  profile: half thickness across the blade (0 middle .. 1 edge), measured off the Tripo blade;
#  kx / ky: how much wider / thicker the Tripo model is than the sheet pictures (hilt; the blade is matched exactly);
#  leather: the grip's height range, read as dark leather (only its bright wire stays silver).
SHEET = {"Bishop": dict(front="bishop_skin_front.png", back="bishop_skin_back.png", side="bishop_skin_side.png",
                        drop_from=0.46, drop=(15, 75), cut_part=0, cut_z=0.505, blade_from=0.44, blade_hw=0.0413,
                        profile=([0, .118, .235, .353, .47, .588, .706, .824, .941, 1.0],
                                 [.032, .031, .028, .024, .020, .0175, .0155, .0135, .011, .003]),
                        kx=1.04, ky=2.45, rows=140, cols=12, leather=(0.112, 0.212))}.get(PIECE)
# Painted pieces that also get a tangent-space normal map baked from the full Tripo detail onto the decimated mesh
# (12-04, the king: "시트랑 비교해가면서 계속 맞춰" - the frets and seal blocks stay crisp after decimation; the rook
# and knight followed: castle bricks, frost leaves, lightning inlay and mane).
NORMAL_FROM_HIGH = PIECE in ("King", "Rook", "Knight")
# 2026-12-22: every painted blend is now cut from its sheets by the new paint_skin.py and carries the sheets' colours itself,
# so the bishop is baked like the others instead of having its pictures projected here (that path expects Tripo part numbers).
# Not run yet with the new models: check the fit line, the face count and the bake before exporting (SET1_README.md).
if SHEET: SHEET, NORMAL_FROM_HIGH = None, True
# Clean parts made by paint_skin.py (not Tripo's) kept whole in the game mesh instead of decimated with the rest
# (12-05, the king's blade 99: decimated, its long triangles baked the jade / silver line as a staircase).
KEEP = {"King": (99,)}.get(PIECE, ())
# Painted pieces baked at SS times the texture size and averaged down (12-05, the knight: the lightning's frame lines
# are about one texel wide, 0.8 mm against 0.7 mm a texel, and a bake reads one point per texel, so they came out as
# a sawtooth; SS x SS points per texel draw them smooth). The render samples drop by as much: same total per texel.
SS = {"Knight": 2}.get(PIECE, 1)

bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin_painted.blend"))
sc = bpy.context.scene
high = [o for o in bpy.data.objects if o.type == 'MESH']

# Grip axis: the middle of the grip's cross-section just above its lower end.
g = [v.co for o in high for v in o.data.vertices if GRIP_LOW + 0.02 <= v.co.z <= GRIP_LOW + 0.08]
gx = (min(p.x for p in g) + max(p.x for p in g)) / 2; gy = (min(p.y for p in g) + max(p.y for p in g)) / 2
lo, tip, knob = DEFAULT
hand = lo + knob
s = (tip - hand) / (1.0 - GRIP_LOW)
place = mathutils.Matrix.Translation((0, 0, hand)) @ mathutils.Matrix.Scale(s, 4) @ mathutils.Matrix.Translation((-gx, -gy, -GRIP_LOW))
for o in high: o.data.transform(place)
pts = [v.co for o in high for v in o.data.vertices]
zmin = min(p.z for p in pts)
print(f"FIT {PIECE} grip axis ({gx:.4f},{gy:.4f}) scale {s:.4f} y {zmin:.4f}..{max(p.z for p in pts):.4f} "
      f"width {max(p.x for p in pts) - min(p.x for p in pts):.3f} KNOB {hand - zmin:.4f}")
def to_raw(co): return (co - np.array([0.0, 0.0, hand])) / s + np.array([gx, gy, GRIP_LOW])
def raw_z(z): return (z - hand) / s + GRIP_LOW
def fit_z(zr): return hand + s * (zr - GRIP_LOW)


# ---- concept sheet pictures (sheet pieces) ----
def sstep(a, b, x): t = np.clip((x - a) / (b - a), 0.0, 1.0); return t * t * (3 - 2 * t)
def roll_sum(a, k):
    out = np.zeros(a.shape, dtype=np.float32)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)): out += np.roll(np.roll(a, dy, 0), dx, 1) * (k if k is not None else 1)
    return out
def load_sheet(fname):
    im = bpy.data.images.load(os.path.join(HERE, PIECE, fname)); w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3]      # row 0 = bottom, sRGB values
    mask = px.min(axis=2) < 0.93
    ys, xs = np.nonzero(mask); rbot, rtop = ys.min(), ys.max()
    # Background: the sword's own colours pushed outward (after trimming the white-blended rim), so a projection that
    # lands a little outside the drawn outline still finds sword colours.
    known = mask.copy()
    for _ in range(2):
        known &= np.roll(known, 1, 0) & np.roll(known, -1, 0) & np.roll(known, 1, 1) & np.roll(known, -1, 1)
    col = np.where(known[..., None], px, 0.0).astype(np.float32)
    for _ in range(60):
        k = known.astype(np.float32); cnt = roll_sum(k, None)
        acc = np.zeros_like(col)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(np.roll(col * k[..., None], dy, 0), dx, 1)
        new = (~known) & (cnt > 0)
        col[new] = acc[new] / cnt[new][:, None]; known |= new
    col[~known] = col[known].mean(axis=0)
    # metal / smoothness / height read off the colours: grey-white = silver tracery (metal, raised), saturated =
    # glass (no metal, glossy, a step lower), near black = lead lines and the leather grip (lowest).
    mx = col.max(axis=2); mn = col.min(axis=2); sat = (mx - mn) / (mx + 1e-4)
    zrow = (np.arange(h) - rbot) / float(rtop - rbot); g0, g1 = SHEET["leather"]
    lz = (sstep(g0 - 0.005, g0 + 0.005, zrow) * (1.0 - sstep(g1 - 0.005, g1 + 0.005, zrow)))[:, None]
    dark = 1.0 - sstep(0.10 + 0.28 * lz, 0.26 + 0.32 * lz, mx)
    glass = (1.0 - dark) * sstep(0.22, 0.42, sat)
    silver = (1.0 - dark) * (1.0 - glass)
    # The sheet's leather already carries painted sheen; under real light it would read grey, so it goes darker.
    col = col * (1.0 - 0.55 * lz * dark)[..., None]
    aux = np.zeros((h, w, 4), dtype=np.float32)
    aux[..., 0] = silver
    aux[..., 1] = 0.70 * silver + 0.90 * glass + (0.42 + 0.30 * lz) * dark     # glossy leather (rough reads grey)
    hgt = 1.0 * silver + 0.55 * glass
    for _ in range(2): hgt = (hgt * 2 + roll_sum(hgt, None)) / 6.0
    aux[..., 2] = hgt; aux[..., 3] = 1.0
    r6 = int(round(rbot + 0.6 * (rtop - rbot))); c6 = np.nonzero(mask[r6])[0]
    sh = dict(w=w, h=h, rbot=rbot, rtop=rtop, scale=float(rtop - rbot), cx=(c6.min() + c6.max()) / 2.0, mask=mask)
    def image(name, arr, noncolor):
        img = bpy.data.images.new(name, w, h, alpha=True, float_buffer=False)
        if noncolor: img.colorspace_settings.name = "Non-Color"
        a = np.ones((h, w, 4), dtype=np.float32); a[..., :arr.shape[2]] = arr[..., :4]
        img.pixels[:] = a.ravel(); return img
    sh["col"] = image(fname + "_col", col, False); sh["aux"] = image(fname + "_aux", aux, True)
    return sh
def sheet_hw(sh, zr):
    r = int(round(sh["rbot"] + zr * (sh["rtop"] - sh["rbot"])))
    c = np.nonzero(sh["mask"][min(max(r, 0), sh["h"] - 1)])[0]
    return (c.max() - c.min() + 1) / 2.0 / sh["scale"] if len(c) else 0.0


# Low: a joined copy, decimated.
for o in bpy.data.objects: o.select_set(False)
copies = []; kept = []
if SHEET:
    sheets = {k: load_sheet(SHEET[k]) for k in ("front", "back", "side")}
for o in high:
    pid = int(o.name.split("_")[-1]) if o.name.split("_")[-1].isdigit() else -1
    if SHEET:
        zr0 = raw_z(min(v.co.z for v in o.data.vertices))
        if zr0 >= SHEET["drop_from"] or pid in SHEET["drop"]: continue
    c = o.copy(); c.data = o.data.copy(); sc.collection.objects.link(c)
    if pid in KEEP: kept.append(c); continue
    copies.append(c)
    if SHEET and pid == SHEET["cut_part"]:
        bm = bmesh.new(); bm.from_mesh(c.data); zc = fit_z(SHEET["cut_z"])
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > zc], context='FACES')
        bm.to_mesh(c.data); bm.free()
bpy.context.view_layer.objects.active = copies[0]
for c in copies: c.select_set(True)
bpy.ops.object.join()
low = bpy.context.view_layer.objects.active; low.name = NAME; low.data.name = NAME
for a in [a for a in low.data.attributes if a.name.startswith("skinw")]: low.data.attributes.remove(a)
src = len(low.data.polygons)
blade_quads = SHEET["rows"] * (4 * SHEET["cols"] + 2) if SHEET else 0
kept_tris = sum(len(p.vertices) - 2 for c in kept for p in c.data.polygons)
mod = low.modifiers.new("dec", 'DECIMATE'); mod.ratio = (TARGET_FACES - 2 * blade_quads - kept_tris) / src
bpy.ops.object.modifier_apply(modifier=mod.name)
print("faces", src, "->", len(low.data.polygons))
if kept:
    for o in bpy.data.objects: o.select_set(False)
    for c in kept:
        for a in [a for a in c.data.attributes if a.name.startswith("skinw")]: c.data.attributes.remove(a)
        c.select_set(True)
    low.select_set(True); bpy.context.view_layer.objects.active = low; bpy.ops.object.join()
    print("kept whole", [c for c in KEEP], "triangles", kept_tris, "-> faces", len(low.data.polygons),
          "triangles", sum(len(p.vertices) - 2 for p in low.data.polygons))

if SHEET:
    # The new blade: rings from inside the cage to the tip; the outline follows the front sheet (scaled so the
    # straight part is as wide as the Tripo blade), the cross-section is the Tripo blade's (thinner toward the tip).
    f = sheets["front"]; kb = SHEET["blade_hw"] / sheet_hw(f, 0.6)
    xp, tp = SHEET["profile"]
    xr = np.linspace(-1.0, 1.0, 2 * SHEET["cols"] + 1)
    verts, faces = [], []
    # 12-05 (user: "칼 끝을 시트처럼 날카롭게"): seen from the side the point was a round bullet (the Tripo blade is about
    # 2.5x the sheet's thickness, and it only thinned with the width). From z 0.88, where the outline starts to close,
    # the thickness now runs to nothing at the point along a slightly full curve, (1 - u)(1 + 0.4 u) of its thickness
    # there, like the side picture's convex point; the rings are closer together toward the tip.
    zs = np.r_[np.linspace(SHEET["blade_from"], 0.95, SHEET["rows"] - 38), np.linspace(0.9515, 0.9992, 39)]
    ZT, CV = 0.88, 0.4
    kt = min(1.0, max(sheet_hw(f, ZT) * kb, 0.0006) / SHEET["blade_hw"]) ** 0.6
    print("BISHOP TIP thickness at z", ZT, round(2 * tp[0] * kt, 4), "runs out to the point")
    for z in zs:
        hw = SHEET["blade_hw"] if z < 0.5 else max(sheet_hw(f, z) * kb, 0.0006)
        k = min(1.0, hw / SHEET["blade_hw"]) ** 0.6
        if z > ZT:
            u = (z - ZT) / (1.0 - ZT); k = min(k, kt * (1.0 - u) * (1.0 + CV * u))
        t = np.interp(np.abs(xr), xp, tp) * k
        ring = [(x * hw, -tt, z) for x, tt in zip(xr, t)] + [(x * hw, tt, z) for x, tt in zip(xr[::-1], t[::-1])]
        verts += ring
    n = 2 * len(xr)
    for r in range(len(zs) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append((r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i))
    tipv = len(verts); verts.append((0.0, 0.0, 1.0)); top = (len(zs) - 1) * n
    for i in range(n): faces.append((top + i, top + (i + 1) % n, tipv))
    me = bpy.data.meshes.new("blade"); me.from_pydata(verts, [], faces); me.update()
    me.transform(place)
    bl = bpy.data.objects.new("blade", me); sc.collection.objects.link(bl)
    for o in bpy.data.objects: o.select_set(False)
    bl.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
    bpy.ops.object.join()
    low.data.shade_smooth()
    try: low.data.set_sharp_from_angle(angle=math.radians(40))
    except AttributeError: bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    print("faces with the new blade", len(low.data.polygons),
          "triangles", sum(len(p.vertices) - 2 for p in low.data.polygons))

if NORMAL_FROM_HIGH:
    low.data.shade_smooth()
    try: low.data.set_sharp_from_angle(angle=math.radians(40))
    except AttributeError: bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))

# UV: one fresh set, smart projected and packed.
while low.data.uv_layers: low.data.uv_layers.remove(low.data.uv_layers[0])
low.data.uv_layers.new(name="UVMap")
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.001)
# 12-05: the margin is a fixed 2 texels between islands (FRACTION). The scaled default kept thousands of small Tripo
# islands so far apart that they filled a tenth of the texture (1.4 mm a texel; the jade line baked as a staircase);
# now about 0.42 of it (0.7 mm a texel).
bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=0.001)
bpy.ops.object.mode_set(mode='OBJECT')

low.data.materials.clear()
bake_mat = bpy.data.materials.new(NAME); bake_mat.use_nodes = True
low.data.materials.append(bake_mat)
img_node = bake_mat.node_tree.nodes.new("ShaderNodeTexImage")
bake_mat.node_tree.nodes.active = img_node

try: sc.render.engine = 'CYCLES'
except TypeError: pass
sc.cycles.samples = max(1, 8 // (SS * SS))
sc.render.bake.use_selected_to_active = True
sc.render.bake.cage_extrusion = 0.003
sc.render.bake.max_ray_distance = 0.012
sc.render.bake.margin = 8 * SS

def principled(m): return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
def sock(n, ident): return next(x for x in list(n.inputs) + list(n.outputs) if x.identifier == ident)
def new_img(label, noncolor, res=TEX):
    img = bpy.data.images.new(f"{NAME}_{label}", res, res, alpha=True, float_buffer=False)
    if noncolor: img.colorspace_settings.name = "Non-Color"
    img_node.image = img; return img
def px(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)

normal = None
if not SHEET:
    mats = {m.name: m for o in high for m in o.data.materials if m}
    # paint_skin.py ends every material in OUT_ALB / OUT_MET / OUT_RGH; each pass feeds one of them into Base Color
    # of a surface with no metal (the colour bake reads Base Color only then).
    inv = {}; white = {}
    for m in mats.values():
        nt = m.node_tree; b = principled(m)
        for sk in ("Base Color", "Metallic", "Roughness"):
            for l in list(b.inputs[sk].links): nt.links.remove(l)
        b.inputs["Metallic"].default_value = 0.0
        n = nt.nodes.new("ShaderNodeMath"); n.operation = 'SUBTRACT'; n.inputs[0].default_value = 1.0
        nt.links.new(nt.nodes["OUT_RGH"].outputs[0], n.inputs[1]); inv[m.name] = n
        w_ = nt.nodes.new("ShaderNodeRGB"); w_.outputs[0].default_value = (1, 1, 1, 1); white[m.name] = w_
    def feed(label):
        for m in mats.values():
            nt = m.node_tree
            src = {"Albedo": sock(nt.nodes["OUT_ALB"], "Result_Color"), "Cover": white[m.name].outputs[0],
                   "Metal": nt.nodes["OUT_MET"].outputs[0], "Smooth": inv[m.name].outputs[0]}[label]
            nt.links.new(src, principled(m).inputs["Base Color"])
    def bake(label):
        feed(label); img = new_img(label, label != "Albedo", TEX * SS)
        for o in bpy.data.objects: o.select_set(False)
        for o in high: o.select_set(True)
        low.select_set(True); bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'})
        return px(img)
    # 12-05 (user: "텍스쳐가 안깨끗해"): where a ray from the decimated mesh finds no full-detail surface (gaps and
    # overlaps between Tripo parts) every map kept black specks, which read as black cracks in the game. A coverage
    # pass (white everywhere) finds those points: each texel averages only its covered points (SS), and texels with
    # none take their neighbours' values.
    cov = (bake("Cover")[..., 0] >= 0.5).reshape(TEX, SS, TEX, SS, 1)
    kw = cov.sum((1, 3))
    def down(a): return (a.reshape(TEX, SS, TEX, SS, -1) * cov).sum((1, 3)) / np.maximum(kw, 1)
    albedo = down(bake("Albedo")); metal = down(bake("Metal"))[..., 0]; smooth = down(bake("Smooth"))[..., 0]
    if NORMAL_FROM_HIGH:
        sc.render.bake.normal_space = 'TANGENT'
        sc.render.bake.normal_r, sc.render.bake.normal_g, sc.render.bake.normal_b = 'POS_X', 'POS_Y', 'POS_Z'
        img = new_img("NormalBake", True, TEX * SS)
        for o in bpy.data.objects: o.select_set(False)
        for o in high: o.select_set(True)
        low.select_set(True); bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type='NORMAL'); normal = down(px(img))
        if SS > 1:                                       # averaged normals are shorter: back to unit length
            v = normal[..., :3] * 2 - 1; v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6)
            normal[..., :3] = (v + 1) / 2
    hole = kw[..., 0] == 0
    maps = [albedo, metal[..., None], smooth[..., None]] + ([normal] if normal is not None else [])
    known = ~hole; n_hole = int(hole.sum())
    for _ in range(16):
        k = known.astype(np.float32); cnt = sum(np.roll(np.roll(k, dy, 0), dx, 1) for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)))
        new = (~known) & (cnt > 0)
        if not new.any(): break
        for a_ in maps:
            acc = sum(np.roll(np.roll(a_ * k[..., None], dy, 0), dx, 1) for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            a_[new] = acc[new] / cnt[new][:, None]
        known |= new
    print("bake misses filled (texels, incl. outside the islands)", n_hole)
else:
    # Projection UVs: where each vertex lands on the front, back and side pictures.
    co = np.empty(len(low.data.vertices) * 3); low.data.vertices.foreach_get("co", co); raw = to_raw(co.reshape(-1, 3))
    li = np.empty(len(low.data.loops), dtype=np.int64); low.data.loops.foreach_get("vertex_index", li)
    def kx_at(zr): return np.interp(zr, [0.45, 0.50], [SHEET["kx"], kb])
    def proj(name, sh, u_px):
        v_px = sh["rbot"] + raw[:, 2] * (sh["rtop"] - sh["rbot"])
        uv = np.stack([(u_px + 0.5) / sh["w"], (v_px + 0.5) / sh["h"]], axis=1)[li]
        lay = low.data.uv_layers.new(name=name); lay.data.foreach_set("uv", uv.astype(np.float32).ravel())
    proj("PF", sheets["front"], sheets["front"]["cx"] + raw[:, 0] * sheets["front"]["scale"] / kx_at(raw[:, 2]))
    proj("PB", sheets["back"], sheets["back"]["cx"] - raw[:, 0] * sheets["back"]["scale"] / kx_at(raw[:, 2]))
    proj("PS", sheets["side"], sheets["side"]["cx"] + raw[:, 1] * sheets["side"]["scale"] / SHEET["ky"])
    low.data.uv_layers["UVMap"].active = True; low.data.uv_layers["UVMap"].active_render = True
    for o in high: o.hide_render = True; o.hide_set(True)

    nt = bake_mat.node_tree; N = nt.nodes; Lk = nt.links
    def mth(op, a, b=None, clamp=False):
        n = N.new("ShaderNodeMath"); n.operation = op; n.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: Lk.new(v, n.inputs[i])
        return n.outputs[0]
    def mix(fac, a, b):
        n = N.new("ShaderNodeMix"); n.data_type = 'RGBA'
        Lk.new(fac, sock(n, "Factor_Float")); Lk.new(a, sock(n, "A_Color")); Lk.new(b, sock(n, "B_Color"))
        return sock(n, "Result_Color")
    def tex(img, uvname):
        u = N.new("ShaderNodeUVMap"); u.uv_map = uvname
        t = N.new("ShaderNodeTexImage"); t.image = img; t.extension = 'EXTEND'
        Lk.new(u.outputs[0], t.inputs["Vector"]); return t.outputs["Color"]
    geo = N.new("ShaderNodeNewGeometry")
    sp = N.new("ShaderNodeSeparateXYZ"); Lk.new(geo.outputs["Position"], sp.inputs[0])
    sn = N.new("ShaderNodeSeparateXYZ"); Lk.new(geo.outputs["Normal"], sn.inputs[0])
    p4 = lambda o: mth('POWER', mth('ABSOLUTE', o), 4.0)
    wx = p4(sn.outputs[0]); wyz = mth('ADD', p4(sn.outputs[1]), p4(sn.outputs[2]))
    side_w = mth('DIVIDE', wx, mth('ADD', mth('ADD', wx, wyz), 1e-6))
    front_w = mth('ADD', mth('MULTIPLY', sp.outputs[1], -250.0), 0.5, clamp=True)   # front picture on the -Y half
    # Faces looking up or down have no picture of their own (both would smear along them): plain silver there.
    mr = N.new("ShaderNodeMapRange"); mr.interpolation_type = 'SMOOTHSTEP'; mr.clamp = True
    Lk.new(mth('ABSOLUTE', sn.outputs[2]), mr.inputs["Value"])
    mr.inputs["From Min"].default_value = 0.75; mr.inputs["From Max"].default_value = 0.95
    top_w = mr.outputs["Result"]
    def const(rgb):
        n = N.new("ShaderNodeRGB"); n.outputs[0].default_value = (*rgb, 1.0); return n.outputs[0]
    def blend(kind, flat):
        fb = mix(front_w, tex(sheets["back"][kind], "PB"), tex(sheets["front"][kind], "PF"))
        return mix(top_w, mix(side_w, fb, tex(sheets["side"][kind], "PS")), const(flat))
    col = blend("col", (0.52, 0.53, 0.56)); aux = blend("aux", (1.0, 0.70, 1.0))
    if PIECE == "Bishop":
        # 12-05 (user: "다른 칼들도 손잡이 부분 특히 유심히 … 시트랑 맞춰"): projected from the sheets, the grip's wire pairs
        # landed beside Tripo's real grip ridges (the drawing's spiral and the model's do not line up), so the grip read
        # torn and grey. On the grip the paint now follows the shape: the ridge is a two-start helix (fitted on the
        # Tripo grip: lead 0.0456, phase 1.1432, axis -0.00027 / 0.00009, in the Tripo model's units; raised from about
        # -4 to +3 mm across it), and a thin silver wire runs along each edge of it, the sheet's double wire (4.7 mm
        # apart, 1.8 mm thick there); black leather everywhere else.
        GH = dict(cx=-0.00027, cy=0.00009, n=2, lead=0.0456, a0=1.1432, wires=(-0.0029, 0.0019), hw=0.0009, aa=0.0003)
        def ss(x, a, b):
            n_ = N.new("ShaderNodeMapRange"); n_.interpolation_type = 'SMOOTHSTEP'; n_.clamp = True
            Lk.new(x, n_.inputs["Value"]); n_.inputs["From Min"].default_value = a; n_.inputs["From Max"].default_value = b
            return n_.outputs["Result"]
        dx = mth('SUBTRACT', mth('ADD', mth('DIVIDE', sp.outputs[0], s), gx), GH["cx"])
        dy = mth('SUBTRACT', mth('ADD', mth('DIVIDE', sp.outputs[1], s), gy), GH["cy"])
        zr = mth('ADD', mth('DIVIDE', mth('SUBTRACT', sp.outputs[2], hand), s), GRIP_LOW)
        th = mth('ARCTAN2', dx, mth('MULTIPLY', dy, -1.0))
        u = mth('DIVIDE', mth('SUBTRACT', mth('MULTIPLY', mth('SUBTRACT', th, mth('MULTIPLY', zr, 2 * math.pi / GH["lead"])),
                                                     GH["n"]), GH["a0"]), 2 * math.pi)
        off = mth('MULTIPLY', mth('SUBTRACT', mth('FRACT', mth('ADD', u, 0.5)), 0.5), GH["lead"] / GH["n"])
        wire = None
        for c in GH["wires"]:
            w = mth('SUBTRACT', 1.0, ss(mth('ABSOLUTE', mth('SUBTRACT', off, c)), GH["hw"] - GH["aa"], GH["hw"] + GH["aa"]))
            wire = w if wire is None else mth('MAXIMUM', wire, w)
        rr = mth('SQRT', mth('ADD', mth('MULTIPLY', dx, dx), mth('MULTIPLY', dy, dy)))
        g0, g1 = SHEET["leather"]
        grip = mth('MULTIPLY', mth('MULTIPLY', ss(zr, g0 + 0.001, g0 + 0.006), mth('SUBTRACT', 1.0, ss(zr, g1 - 0.006, g1 - 0.001))),
                   mth('SUBTRACT', 1.0, ss(rr, 0.0305, 0.0320)))
        nz = N.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 900.0; nz.inputs["Detail"].default_value = 6
        Lk.new(geo.outputs["Position"], nz.inputs["Vector"])
        leather = mix(ss(nz.outputs["Fac"], 0.35, 0.70), const((0.008, 0.008, 0.010)), const((0.018, 0.018, 0.022)))
        col = mix(grip, col, mix(wire, leather, const((0.62, 0.64, 0.68))))
        # Glossy like the sheet's black leather (a rougher one spreads the sky over it and reads grey).
        aux = mix(grip, aux, mix(wire, const((0.0, 0.80, 0.0)), const((1.0, 0.72, 1.0))))
    emit = N.new("ShaderNodeEmission"); outn = next(n for n in N if n.type == "OUTPUT_MATERIAL")
    b = principled(bake_mat)
    sep = N.new("ShaderNodeSeparateColor"); Lk.new(aux, sep.inputs[0])
    bump = N.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 1.0
    bump.inputs["Distance"].default_value = float(os.environ.get("BUMP", "0.0016"))
    Lk.new(sep.outputs[2], bump.inputs["Height"]); Lk.new(bump.outputs["Normal"], b.inputs["Normal"])
    sc.render.bake.use_selected_to_active = False
    sc.render.bake.normal_space = 'TANGENT'
    sc.render.bake.normal_r, sc.render.bake.normal_g, sc.render.bake.normal_b = 'POS_X', 'POS_Y', 'POS_Z'
    for o in bpy.data.objects: o.select_set(False)
    low.select_set(True); bpy.context.view_layer.objects.active = low
    def bake_emit(src, label):
        Lk.new(src, emit.inputs["Color"]); Lk.new(emit.outputs[0], outn.inputs["Surface"])
        img = new_img(label, label != "Albedo"); bpy.ops.object.bake(type='EMIT'); return px(img)
    albedo = bake_emit(col, "Albedo")
    a = bake_emit(aux, "Aux"); metal = a[..., 0]; smooth = a[..., 1]
    Lk.new(b.outputs[0], outn.inputs["Surface"])
    nimg = new_img("NormalBake", True); bpy.ops.object.bake(type='NORMAL'); normal = px(nimg)
    for nm in ("PF", "PB", "PS"): low.data.uv_layers.remove(low.data.uv_layers[nm])
    keep = {img_node.name, b.name, outn.name}
    for n in [n for n in N if n.name not in keep]: N.remove(n)
    b.inputs["Normal"].default_value = (0, 0, 0)

def save(name, arr, noncolor=False):
    img = bpy.data.images.new(name, TEX, TEX, alpha=True)
    if noncolor: img.colorspace_settings.name = 'Non-Color'
    img.pixels[:] = arr.ravel(); img.filepath_raw = os.path.join(OUT, name + ".png"); img.file_format = 'PNG'; img.save()
    return img
alb = albedo.copy(); alb[..., 3] = 1.0
alb_img = save(f"{NAME}_Albedo", alb)
ms = np.zeros_like(albedo); ms[..., 0] = ms[..., 1] = ms[..., 2] = metal; ms[..., 3] = smooth
ms_img = save(f"{NAME}_MetalSmooth", ms, True)
nrm_img = None
if normal is not None:
    nn = normal.copy(); nn[..., 3] = 1.0
    nrm_img = save(f"{NAME}_Normal", nn, True)

# Preview material on the low mesh, then export only it (axis handling as Queen/build_queen_skin.py: Z-up data,
# turned into the file's +Y by bake_space_transform, at scale 1).
nt = bake_mat.node_tree; b = principled(bake_mat)
img_node.image = alb_img; nt.links.new(img_node.outputs["Color"], b.inputs["Base Color"])
outn = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"); nt.links.new(b.outputs[0], outn.inputs["Surface"])
t2 = nt.nodes.new("ShaderNodeTexImage"); t2.image = ms_img
sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(t2.outputs["Color"], sep.inputs[0])
nt.links.new(sep.outputs[0], b.inputs["Metallic"])
iv = nt.nodes.new("ShaderNodeMath"); iv.operation = 'SUBTRACT'; iv.inputs[0].default_value = 1.0
nt.links.new(t2.outputs["Alpha"], iv.inputs[1]); nt.links.new(iv.outputs[0], b.inputs["Roughness"])
if nrm_img:
    t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = nrm_img
    nm = nt.nodes.new("ShaderNodeNormalMap"); nm.space = 'TANGENT'; nm.uv_map = "UVMap"
    nt.links.new(t3.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
for o in bpy.data.objects: o.select_set(False)
low.select_set(True); bpy.context.view_layer.objects.active = low
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={'MESH'},
                         mesh_smooth_type='FACE', path_mode='STRIP', bake_anim=False, bake_space_transform=True,
                         apply_scale_options='FBX_SCALE_ALL')
for o in high: o.hide_render = True; o.hide_set(True)
for img in list(bpy.data.images):
    if img.name.endswith(("_col", "_aux", "Aux", "NormalBake")) or img.name.startswith(f"{L}_skin_"): bpy.data.images.remove(img)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, PIECE, f"{L}_skin_game.blend"))
print("done", len(low.data.polygons), "faces")
