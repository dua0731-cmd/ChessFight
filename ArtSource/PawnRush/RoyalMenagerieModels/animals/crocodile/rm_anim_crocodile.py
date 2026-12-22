"""rm_anim_crocodile.py - the royal menagerie's crocodile, lightened, its mouth opened and rigged (R1121, 12-21; the user:
"애니메이션은 리깅 이런 부분 실사에 가깝게 자연스럽게 구현 할거고"). This stage stops at the bend test pictures: no clips,
nothing in Unity yet. The shared tools live in ../tiger/rm_anim_lib.py.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_crocodile.py
        -- [shape] [bake] [rig] [poses] [export]      (no stage: all of them, in order)

The map (RoyalMenagerieTimes.cs, the bridge pool): four crocodiles, CrocL 3.6 x CrocW 1 x CrocH 0.55, the snout CrocSnout
1.7 m ahead of the root. Each swims a loop beside the bridge (the body and tail in an S), rises with its front feet on
the deck's edge (the root 0.45 m under the deck), snaps at a runner and sinks back. So: a spine and a long tail of many
joints (the S and the curl), four splayed legs whose feet can be put on the planks (IK chains), and a jaw that opens
wide - the Tripo crocodile's mouth is shut and painted on (green over yellow), so it is cut open here and given an
inside: a pale palate and floor, rows of teeth, a flat tongue.

Stages (each reads the last one's .blend in WORK; the results land in this folder):
  shape   the Tripo crocodile (tripo/crocodile, read only; straight and symmetric already): scaled to 3.6 m long, the
          origin on the ground under the body's middle; lightened to about 12,000 triangles; the mouth cut along the
          green / yellow line and given a pocket, teeth and a tongue
  bake    fresh uvs; base colour, roughness (from the Tripo maps, nearest surface) and normal (baked) - 2048 / 1024; the
          mouth's palette strip painted; textures/Crocodile_{Albedo,Normal,Roughness}.png
  rig     the skeleton placed on the mesh, bone heat weights, then the jaw and mouth by rule, smoothed, checked
  poses   the bend test (stills/): rest | swim S | jaws wide | front feet on a plank, chest up | tail curled
  export  Crocodile_rig.fbx (mesh + deform bones, scale 1, no animation), rm_anim_crocodile.blend
"""
import json
import math
import os
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True     # no __pycache__ left in the animal folders
sys.path.insert(0, os.path.join(HERE, "..", "tiger"))
import rm_anim_lib as L  # noqa: E402

MODELS = os.path.abspath(os.path.join(HERE, "..", ".."))
FBX = os.path.join(MODELS, "tripo", "crocodile", "tripo_convert_02ab8915-7385-403a-aa9d-62d4ff4fa787.fbx")
WORK = os.path.join(os.environ.get("TEMP", HERE), "ChessFight_RM_Animals", "crocodile")
STILLS = os.path.join(HERE, "stills")
TEXTURES = os.path.join(HERE, "textures")
NAME = "Crocodile"

# ---- size (RoyalMenagerieTimes: CrocL 3.6, CrocW 1, CrocH 0.55, CrocSnout 1.7) ----------------------------------------
LENGTH = 3.6            # m, snout tip to tail tip
TRIS = 12000            # the whole crocodile with its mouth (the brief's aim)
BODY_TRIS = 10200       # the skin alone: the mouth (pocket, teeth, tongue) takes the rest
TEX, TEX_R = 2048, 1024

# ---- the Tripo crocodile's own numbers (model units: 1 m long, front -y, ground z 0), read off it (12-21) --------------
Y_MID = 0.0             # the body's middle: the origin (the snout then 1.80 m ahead, CrocSnout 1.7)
# the mouth line: where the green upper jaw meets the yellow lower one (side view), and the corner where it ends - the
# painted smile curls up there, under the front of the eye
LIP_PRIOR_Y = [-0.492, -0.485, -0.475, -0.465, -0.445, -0.425, -0.405, -0.385, -0.365, -0.355, -0.345, -0.335]
LIP_PRIOR_Z = [0.0720, 0.0720, 0.0740, 0.0760, 0.0750, 0.0800, 0.0810, 0.0810, 0.0850, 0.0890, 0.0970, 0.1080]
LIP_CORNER = -0.335
LIP_XMAX, LIP_BAND = 0.10, 0.012
YELLOW, GREEN = 0.62, 0.58   # the base colour's luminance (sRGB bytes): over YELLOW the lower jaw, under GREEN the upper


def mu(y=None, z=None, d=None):
    """Model units -> metres (after shape: S and the origin)."""
    S, Y0 = SHAPE["scale"], SHAPE["y_mid"]
    if y is not None:
        return (np.asarray(y) - Y0) * S
    if z is not None:
        return np.asarray(z) * S
    return np.asarray(d) * S


SHAPE = {}


def work(stage):
    os.makedirs(WORK, exist_ok=True)
    return os.path.join(WORK, "crocodile_%s.blend" % stage)


def save(stage):
    bpy.ops.wm.save_as_mainfile(filepath=work(stage))


def open_stage(stage):
    bpy.ops.wm.open_mainfile(filepath=work(stage))
    SHAPE.update(json.loads(bpy.context.scene["shape"]))


# ================================================================================================ shape

def fit_boundary(pts, lum, prior_y, prior_z, band, ys, step):
    """The mouth line as z(y): in each step of y, the height that best parts the yellow points (under it) from the
    green ones (over it), within `band` of a rough prior line; both sides together; smoothed."""
    pz = np.interp(pts[:, 1], prior_y, prior_z)
    near = np.abs(pts[:, 2] - pz) < band
    P, Lm = pts[near], lum[near]
    yel, grn = Lm > YELLOW, Lm < GREEN
    zs, ns = [], []
    for y in ys:
        s = np.abs(P[:, 1] - y) < step * 0.75
        ns.append(int(s.sum()))
        if (s & yel).sum() < 4 or (s & grn).sum() < 4:
            zs.append(np.nan)
            continue
        z, a, b = P[s, 2], yel[s], grn[s]
        cand = np.sort(z)
        err = [(a & (z > c)).sum() + (b & (z < c)).sum() for c in cand]
        best = cand[np.flatnonzero(np.array(err) == min(err))]
        zs.append(float(best.mean()))
    zs = np.array(zs)
    ok = ~np.isnan(zs)
    zs = np.interp(ys, ys[ok], zs[ok])
    sm = zs.copy()
    sm[1:-1] = np.convolve(zs, [0.25, 0.5, 0.25], "valid")
    return ys, sm, ns


def stage_shape():
    L.fresh()
    hi, maps = L.load_tripo(FBX)
    hi.name = hi.data.name = NAME + " hi"
    co = L.vco(hi.data)
    L.log("crocodile: mirror error (median, 95%%) %.4f %.4f - straight and symmetric, not straightened" % L.mirror_symmetry_error(co))
    S = LENGTH / float(co[:, 1].max() - co[:, 1].min())
    SHAPE.update(scale=S, y_mid=Y_MID)
    L.place(hi, S, (0.0, Y_MID), ground=float(co[:, 2].min()))
    co = L.vco(hi.data)
    lo_, hi_ = co.min(0), co.max(0)
    L.log("crocodile: scale %.3f; length %.2f m (snout %.2f, tail tip %.2f), width %.2f, height %.2f" % (
        S, hi_[1] - lo_[1], lo_[1], hi_[1], hi_[0] - lo_[0], hi_[2]))
    SHAPE.update(nose=float(lo_[1]), tail_tip=float(hi_[1]), top=float(hi_[2]), half_width=float(max(-lo_[0], hi_[0])))
    # ---- the mouth line, from the green / yellow parting (in metres now)
    img = maps["basecolor"]
    pY, pZ = mu(y=LIP_PRIOR_Y), mu(z=LIP_PRIOR_Z)
    corner = float(mu(y=LIP_CORNER))
    pts, rgb = L.sample_surface_colour(hi, img, lambda c: (c[:, 1] < corner + 0.05) & (np.abs(c[:, 2] - np.interp(c[:, 1], pY, pZ)) < 0.08), n=24)
    lum = rgb @ [0.2126, 0.7152, 0.0722]
    ly, lz, ns = fit_boundary(pts, lum, pY, pZ, band=float(mu(d=0.012)), ys=np.arange(float(pY[0]), corner + 1e-6, float(mu(d=0.004))),
                              step=float(mu(d=0.004)))
    L.log("lip line (m):", " ".join("%.3f:%.3f(%d)" % (a, b, n) for a, b, n in zip(ly, lz, ns)))
    SHAPE.update(lip_y=ly.tolist(), lip_z=lz.tolist(), corner=corner)
    # ---- lighten: the plain symmetric collapse (as the tiger, 12-21)
    low = L.decimate_copy(hi, BODY_TRIS, NAME, symmetry=True)
    bm = bmesh.new()
    bm.from_mesh(low.data)
    L.log("lightened skin: %d open edges, %d edges on more than two faces" % (
        sum(1 for e in bm.edges if len(e.link_faces) < 2), sum(1 for e in bm.edges if len(e.link_faces) > 2)))
    bm.free()
    # ---- the mouth
    upper, lower, nb = L.cut_mouth(low, ly, lz, corner, float(mu(d=LIP_XMAX)), float(mu(d=LIP_BAND)))
    old = len(low.data.vertices)
    build_mouth(low, upper, lower)
    L.lip_normals(low, upper, lower, nb, old)
    L.log("crocodile: %d tris with the mouth" % L.tris(low.data))
    bpy.context.scene["shape"] = json.dumps(SHAPE)
    hi.hide_render = True
    save("shape")
    shape_pictures(low)


# the mouth's insides (m)
DOME, DIP = 0.025, 0.02
# rows of teeth, left-right pairs: (how far from the middle of the lips, 0 .. 0.5 along them, upper?, length, base radius)
# - the upper and lower rows between each other (they interlock when the jaws shut), the fourth of each row bigger
TEETH = [(0.035 + 0.045 * k, True, 0.050 if k in (3, 4) else 0.036, 0.013 if k in (3, 4) else 0.010) for k in range(9)] \
      + [(0.055 + 0.045 * k, False, 0.050 if k in (0, 3) else 0.034, 0.013 if k in (0, 3) else 0.010) for k in range(8)]


def build_mouth(low, upper, lower):
    me = low.data
    co = L.vco(me)
    R = co[upper]
    corner = SHAPE["corner"]
    lz_c = float(np.interp(corner, SHAPE["lip_y"], SHAPE["lip_z"]))
    throat = (0.0, corner + 0.10, lz_c - 0.02)
    L.build_pocket(low, upper, lower, throat, rings=4, reach=0.93, dome=DOME, dip=DIP)
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    part_l = bm.faces.layers.int.get("part")
    skin = [f for f in bm.faces if f[part_l] == L.PART_SKIN]
    bvh = L.BVHTree.FromPolygons([v.co.copy() for v in bm.verts], [[v.index for v in f.verts] for f in skin])

    def outside(p):
        loc, n, _, _ = bvh.find_nearest(p)
        return loc is not None and n.dot(p - loc) > 0.002
    d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(R, axis=0), axis=1))])
    d /= d[-1]
    T = np.array(throat)

    def lip_at(f):
        return np.array([np.interp(f, d, R[:, i]) for i in range(3)])

    # each tooth sits just in from the lip (toward the middle line - the snout is long and narrow) and stays inside
    # the closed head: moved in till the skin under it (over it, for a lower tooth) leaves room for its length, then
    # shortened till no vertex is out; the -x tooth is the +x one's mirror image
    fitted = []
    mirror = Vector((-1, 1, 1))
    for dmid, up, length, rad in TEETH:
        a, b = lip_at(0.5 - dmid), lip_at(0.5 + dmid) * np.array([-1, 1, 1])
        p = (a + b) / 2
        inward = np.array([-p[0], 0.3 * abs(p[0]) + 0.02, 0.0])
        inward /= np.linalg.norm(inward)
        direction = Vector((0, 0, -1) if up else (0, 0, 1))

        def base_at(push):
            return Vector(p + inward * push + np.array([0, 0, (rad * 0.4) if up else -(rad * 0.4)]))
        room = []
        for k in range(16):
            push = rad * 0.8 + 0.003 + 0.003 * k
            bb = base_at(push)
            r = length
            for q in (bb, bb * mirror):
                hit = bvh.ray_cast(q, direction)
                if hit[0] is not None:
                    r = min(r, 0.8 * hit[3])
            room.append((push, r))
        ok = [r for r in room if r[1] >= length]
        push, ln = ok[0] if ok else max(room, key=lambda r: r[1])
        ln = min(ln, length)
        for attempt in range(10):
            base = base_at(push)
            vs = []
            for bb in (base, base * mirror):
                made = L.add_cone(bm, bb, direction, ln, rad, bend=0.004, bend_dir=(0, 1, 0), sides=6, rows=2,
                                  jaw=0.0 if up else 1.0, flat=1.0)
                vs += list({v for fc in made for v in fc.verts})
            if not any(outside(v.co) for v in vs):
                break
            bmesh.ops.delete(bm, geom=vs, context="VERTS")
            push += 0.003
            ln *= 0.9
        fitted.append((round(dmid, 3), up, round(push, 3), round(ln, 3), attempt))
    L.log("teeth fitted, both sides alike (from the middle, upper, pushed in m, length m, tries):", fitted)
    # the tongue: broad and flat, lying on the floor (a crocodile's is held down along its length)
    front = lip_at(0.5)
    hw = lambda y: float(np.interp(y, np.sort(R[:, 1]), np.abs(R[np.argsort(R[:, 1]), 0])))
    pts, widths = [], []
    for k in range(7):
        t = 0.12 + 0.68 * k / 6
        p = front + (T - front) * t
        p[2] -= DIP * math.sin(math.pi * min(1.0, t / 0.8)) * 0.85
        pts.append(p)
        widths.append(0.55 * hw(p[1]) * (0.7 + 0.3 * math.sin(math.pi * min(1.0, 0.2 + t))))
    L.add_tongue(bm, pts, widths, lift=0.008, thick=0.012, sides=8)
    bm.to_mesh(me)
    bm.free()
    me.update()
    check_teeth_inside(low)


def check_teeth_inside(low):
    """The closed mouth hides its insides: every tooth, tongue and pocket vertex inside the skin (nearest skin face's
    normal), the pocket's lip row aside (it is the lip)."""
    me = low.data
    part = np.zeros(len(me.polygons), np.int64)
    me.attributes["part"].data.foreach_get("value", part)
    co = L.vco(me)
    skin = [p for p in me.polygons if part[p.index] == L.PART_SKIN]
    bvh = L.BVHTree.FromPolygons([v.co for v in me.vertices], [list(p.vertices) for p in skin])
    skinv = set()
    for p in skin:
        skinv |= set(p.vertices)
    total = 0
    for which, nm in ((L.PART_TEETH, "teeth"), (L.PART_TONGUE, "tongue"), (L.PART_POCKET, "pocket")):
        tv = set()
        for p in me.polygons:
            if part[p.index] == which:
                tv |= set(p.vertices)
        tv -= skinv
        out = 0
        for i in tv:
            loc, n, _, dist = bvh.find_nearest(Vector(co[i]))
            if loc is not None and n.dot(Vector(co[i]) - loc) > 0.002:
                out += 1
        L.log("%s: %d vertices, %d outside the closed skin" % (nm, len(tv), out))
        total += out
    return total


def shape_pictures(low):
    os.makedirs(os.path.join(STILLS, "work"), exist_ok=True)
    L.setup_workbench(1200, 900, colour_type="MATERIAL")
    mat = bpy.data.materials.new("clay")
    mat.diffuse_color = (0.62, 0.68, 0.45, 1)
    low.data.materials.clear()
    low.data.materials.append(mat)
    head = Vector((0, SHAPE["nose"] + 0.40, 0.30))
    for nm, dvec, size in (("side", (1, 0, 0.1), 4.0), ("head_side", (1, -0.1, 0.05), 1.1), ("head_front", (0.3, -1, 0.25), 1.0),
                          ("head_below", (0.4, -0.6, -0.7), 1.1)):
        tgt = head if nm.startswith("head") else Vector((0, 0, 0.3))
        L.look_camera(tgt, dvec, size=size)
        L.shoot(os.path.join(STILLS, "work", "shape_%s.png" % nm))


# ================================================================================================ bake

# the mouth's palette (sRGB): a crocodile's pale cream mouth - a yellow-olive lip rim, cream palate and floor darkening
# at the throat valve, yellowed ivory teeth, a cream-pink tongue
PAL_POCKET = [(0.0, (0.55, 0.47, 0.22)), (0.12, (0.80, 0.70, 0.48)), (0.40, (0.88, 0.78, 0.60)), (0.75, (0.74, 0.56, 0.44)),
              (1.0, (0.22, 0.13, 0.10))]
PAL_TEETH = [(0.0, (0.80, 0.74, 0.55)), (0.5, (0.90, 0.86, 0.72)), (1.0, (0.95, 0.93, 0.84))]
PAL_TONGUE = [(0.0, (0.86, 0.68, 0.56)), (1.0, (0.72, 0.50, 0.42))]
ROUGH = {L.PART_POCKET: 0.35, L.PART_TEETH: 0.30, L.PART_TONGUE: 0.40}   # wet
NORMAL_ZMIN = 0.45         # the baked normal's least z (about 63 degrees off the surface)


def ramp(stops, g):
    g = np.clip(g, 0, 1)
    xs = [s[0] for s in stops]
    return np.stack([np.interp(g, xs, [s[1][i] for s in stops]) for i in range(3)], -1)


def paint_strip(alb, rough, nrm):
    """The palette strip (u STRIP_U0 .. 1): each band's gradient down v, flat normal, wet roughness."""
    n = alb.shape[0]
    u = (np.arange(n) + 0.5) / n
    cols = u >= L.STRIP_U0 - 0.004
    v = (np.arange(n) + 0.5) / n
    bands = sorted(L.STRIP_BANDS.items(), key=lambda kv: kv[1][0])
    cuts = [(bands[i][1][1] + bands[i + 1][1][0]) / 2 for i in range(len(bands) - 1)]
    for row in range(n):
        k = 0 if v[row] < cuts[0] else (1 if v[row] < cuts[1] else 2)
        part, (v0, v1) = bands[k]
        g = (v[row] - v0) / (v1 - v0)
        stops = {L.PART_POCKET: PAL_POCKET, L.PART_TEETH: PAL_TEETH, L.PART_TONGUE: PAL_TONGUE}[part]
        alb[row, cols, :3] = ramp(stops, g)
        rough[row, cols] = ROUGH[part]
        nrm[row, cols, :3] = (0.5, 0.5, 1.0)


def stage_bake():
    open_stage("shape")
    low, hi = bpy.data.objects[NAME], bpy.data.objects[NAME + " hi"]
    me = low.data
    maps = {}
    for img in bpy.data.images:
        for key in ("basecolor", "normal", "roughness"):
            if img.filepath.endswith("_%s.jpg" % key):
                maps[key] = img
    skinv, part, jaw = L.mouth_parts(me)
    skin_f = part == L.PART_SKIN
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    me.uv_layers.active = me.uv_layers["UVMap"]
    L.unwrap_pieces(low, skin_f, min_faces=120)
    L.squeeze_uvs(me, skin_f, L.SKIN_UV)
    L.palette_uvs(me, part, half_width=0.35)
    L.bake_setup(1)
    cov, huv, where = L.nearest_on_high(low, hi, TEX)
    n = TEX
    uu = (np.arange(n) + 0.5) / n
    skin_tex = cov & (uu[None, :] < L.SKIN_UV + 0.002)
    base_px = L.image_pixels(maps["basecolor"])
    rough_px = L.image_pixels(maps["roughness"])
    alb = np.zeros((n, n, 4), np.float32)
    rgh = np.zeros((n, n), np.float32)
    sel = skin_tex[cov]
    alb[skin_tex] = L.bilinear(base_px, huv[sel])
    rgh[skin_tex] = L.bilinear(rough_px, huv[sel])[:, 0]
    alb = L.grow(alb, skin_tex, rounds=12)
    rgh = L.grow(rgh, skin_tex, rounds=12)
    nrm = L.bake_normal(low, hi, maps["normal"], TEX, cage=0.03, ray=0.08)
    nv = nrm[..., :3] * 2 - 1
    bad = nv[..., 2] < NORMAL_ZMIN
    xy = nv[..., :2]
    k = np.sqrt(1 - NORMAL_ZMIN ** 2) / np.maximum(np.linalg.norm(xy, axis=-1), 1e-6)
    nv[bad, :2] = xy[bad] * k[bad, None]
    nv[bad, 2] = NORMAL_ZMIN
    nrm[..., :3] = (nv + 1) / 2
    L.log("normal: %d texels tilted past the limit, brought back" % int((bad & skin_tex).sum()))
    paint_strip(alb, rgh, nrm)
    alb[..., 3] = 1.0
    nrm[..., 3] = 1.0
    os.makedirs(TEXTURES, exist_ok=True)
    pa = os.path.join(TEXTURES, NAME + "_Albedo.png")
    pn = os.path.join(TEXTURES, NAME + "_Normal.png")
    pr = os.path.join(TEXTURES, NAME + "_Roughness.png")
    L.write_png(alb, pa, "sRGB")
    L.write_png(nrm, pn, "Non-Color")
    r2 = rgh.reshape(TEX_R, n // TEX_R, TEX_R, n // TEX_R).mean((1, 3))
    L.write_png(np.repeat(r2[..., None], 3, 2), pr, "Non-Color")
    L.log("textures: albedo %d, normal %d, roughness %d (skin texels %d, %.0f%% of the square)" % (
        n, n, TEX_R, int(skin_tex.sum()), 100.0 * skin_tex.sum() / n / n))
    for k in ("pos01", "covered"):
        a = me.color_attributes.get(k)
        if a:
            me.color_attributes.remove(a)
    L.wire_material(low, NAME, pa, pn, pr)
    hi.hide_render = True
    save("bake")
    bake_pictures(low)


def bake_pictures(low):
    os.makedirs(os.path.join(STILLS, "work"), exist_ok=True)
    L.setup_workbench(1400, 1000, colour_type="TEXTURE")
    head = Vector((0, SHAPE["nose"] + 0.40, 0.30))
    shots = []
    for nm, dvec, size in (("side", (1, 0, 0.1), 4.0), ("back_three_quarter", (-0.7, 0.8, 0.6), 4.2),
                          ("head_side", (1, -0.1, 0.05), 1.1), ("head_front", (0.3, -1, 0.25), 1.0)):
        tgt = head if nm.startswith("head") else Vector((0, 0, 0.3))
        L.look_camera(tgt, dvec, size=size)
        shots.append(L.shoot(os.path.join(STILLS, "work", "bake_%s.png" % nm)))
    L.sheet(shots, 2, os.path.join(STILLS, "work", "bake_sheet.png"))


# ================================================================================================ rig

# the joints in model units (x on the left side, y, z), read off the Tripo crocodile's slices (12-21): the back's spine
# high in the body (a fifth of its depth under the scutes), the legs short and splayed (the elbow and knee out to the
# side, the feet flat with the toes forward)
JM = {
    "hips": 0.03, "spine_01": -0.06, "spine_02": -0.15, "spine_03": -0.225, "head": -0.295,
    "shoulder": (0.030, -0.205, 0.125), "upperarm": (0.064, -0.235, 0.088), "forearm": (0.097, -0.218, 0.052),
    "hand": (0.098, -0.246, 0.020), "finger": (0.103, -0.262, 0.009), "finger_end": (0.108, -0.288, 0.005),
    "thigh": (0.055, 0.028, 0.088), "shin": (0.088, -0.004, 0.060), "foot": (0.090, 0.030, 0.022),
    "toe": (0.095, 0.010, 0.008), "toe_end": (0.100, -0.013, 0.004),
}
TAIL_N = 8


def measure_joints(hi):
    co = L.vco(hi.data)
    x, y, z = co.T
    J = {}

    def mid_line(yy, k):
        m = (np.abs(y - yy) < 0.04) & (np.abs(x) < 0.1)
        lo, top = float(z[m].min()), float(z[m].max())
        return lo + k * (top - lo)

    def spine(ym):
        yy = float(mu(y=ym))
        return (0.0, yy, mid_line(yy, 0.62))

    for nm in ("hips", "spine_01", "spine_02", "spine_03", "head"):
        J[nm] = spine(JM[nm])
    corner = SHAPE["corner"]
    lzc = float(np.interp(corner, SHAPE["lip_y"], SHAPE["lip_z"]))
    yn = SHAPE["nose"] + 0.12
    J["head_end"] = (0.0, yn, mid_line(yn, 0.55))
    J["jaw"] = (0.0, corner + 0.10, lzc + 0.03)                  # the hinge, behind the corner, at the skull's back
    chin = (y < corner - 0.1) & (np.abs(x) < 0.08) & (z < np.interp(y, SHAPE["lip_y"], SHAPE["lip_z"]))
    J["jaw_end"] = (0.0, float(y[chin].min()) + 0.06, float(np.percentile(z[chin & (y < y[chin].min() + 0.12)], 50)))
    # the tail: its middle line from the rump to near the tip
    ts = []
    for yy in np.linspace(J["hips"][1] + 0.18, SHAPE["tail_tip"] - 0.05, TAIL_N + 1):
        ts.append((0.0, float(yy), mid_line(float(yy), 0.5)))
    ts[0] = (0.0, ts[0][1], (ts[0][2] + J["hips"][2]) / 2)
    J["tail"] = ts
    for s, sd in ((1, "l"), (-1, "r")):
        for nm in ("shoulder", "upperarm", "forearm", "hand", "finger", "finger_end", "thigh", "shin", "foot", "toe", "toe_end"):
            a = JM[nm]
            J[nm + "_" + sd] = (float(mu(d=a[0])) * s, float(mu(y=a[1])), float(mu(z=a[2])))
    return J


def bone_list(J):
    """(name, parent, head, tail, deform) in order: 'root' on the ground, the deform bones, then the IK helpers."""
    t = J["tail"]
    out = [("root", None, (0, 0, 0), (0, 0.5, 0), False),      # deform again after the heat (no skin of its own)
           ("hips", "root", J["hips"], t[0], True),
           ("spine_01", "hips", J["hips"], J["spine_01"], True),
           ("spine_02", "spine_01", J["spine_01"], J["spine_02"], True),
           ("spine_03", "spine_02", J["spine_02"], J["spine_03"], True),
           ("neck_01", "spine_03", J["spine_03"], J["head"], True),
           ("head", "neck_01", J["head"], J["head_end"], True),
           ("jaw", "head", J["jaw"], J["jaw_end"], True)]
    for i in range(len(t) - 1):
        out.append(("tail_%02d" % (i + 1), "hips" if i == 0 else "tail_%02d" % i, t[i], t[i + 1], True))
    for sd in ("l", "r"):
        out += [("shoulder_" + sd, "spine_03", J["shoulder_" + sd], J["upperarm_" + sd], True),
                ("upperarm_" + sd, "shoulder_" + sd, J["upperarm_" + sd], J["forearm_" + sd], True),
                ("forearm_" + sd, "upperarm_" + sd, J["forearm_" + sd], J["hand_" + sd], True),
                ("hand_" + sd, "forearm_" + sd, J["hand_" + sd], J["finger_" + sd], True),
                ("finger_" + sd, "hand_" + sd, J["finger_" + sd], J["finger_end_" + sd], True),
                ("thigh_" + sd, "hips", J["thigh_" + sd], J["shin_" + sd], True),
                ("shin_" + sd, "thigh_" + sd, J["shin_" + sd], J["foot_" + sd], True),
                ("foot_" + sd, "shin_" + sd, J["foot_" + sd], J["toe_" + sd], True),
                ("toe_" + sd, "foot_" + sd, J["toe_" + sd], J["toe_end_" + sd], True)]
    for sd in ("l", "r"):
        h, f = np.array(J["hand_" + sd]), np.array(J["finger_" + sd])
        out.append(("ik_hand_" + sd, "root", tuple(h), tuple(h + (f - h) * 0.5), False))
        out.append(("pole_arm_" + sd, "root") + pole(J["upperarm_" + sd], J["forearm_" + sd], J["hand_" + sd]) + (False,))
        h, f = np.array(J["foot_" + sd]), np.array(J["toe_" + sd])
        out.append(("ik_foot_" + sd, "root", tuple(h), tuple(h + (f - h) * 0.5), False))
        out.append(("pole_leg_" + sd, "root") + pole(J["thigh_" + sd], J["shin_" + sd], J["foot_" + sd]) + (False,))
    return out


def pole(a, b, c, reach=0.4):
    """A pole for the chain a-b-c: out from the a-c line through the middle joint b, in the chain's own plane."""
    a, b, c = np.array(a), np.array(b), np.array(c)
    ac = (c - a) / np.linalg.norm(c - a)
    d = (b - a) - ((b - a) @ ac) * ac
    d /= np.linalg.norm(d)
    p = b + d * reach
    return (tuple(p), tuple(p + d * 0.1))


DEFORM_EXEMPT = {"root"}   # no skin: Unity keeps it by name (Strip Bones off / optimizeBones false - NOTES)


def build_rig(J):
    arm = bpy.data.armatures.new(NAME + " rig")
    rig = bpy.data.objects.new(NAME + " rig", arm)
    bpy.context.scene.collection.objects.link(rig)
    L.activate(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    left = Vector((1, 0, 0))
    for name, parent, h, t, deform in bone_list(J):
        eb = arm.edit_bones.new(name)
        eb.head = Vector(h)
        eb.tail = Vector(t)
        yax = (eb.tail - eb.head).normalized()
        xax = left - yax * left.dot(yax)
        if xax.length < 0.3:              # a bone lying across (a splayed leg): its x then the animal's forward
            xax = Vector((0, -1, 0)) - yax * (-yax.y)
        xax.normalize()
        eb.align_roll(xax.cross(yax))
        eb.use_deform = deform
        if parent:
            eb.parent = arm.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.mode_set(mode="POSE")
    for sd in ("l", "r"):
        for lower, end, target, pl in (("forearm_", "hand_", "ik_hand_", "pole_arm_"), ("shin_", "foot_", "ik_foot_", "pole_leg_")):
            pb = rig.pose.bones[lower + sd]
            c = pb.constraints.new("IK")
            c.target = rig
            c.subtarget = target + sd
            c.pole_target = rig
            c.pole_subtarget = pl + sd
            c.chain_count = 2
            c.use_tail = True
            cr = rig.pose.bones[end + sd].constraints.new("COPY_ROTATION")
            cr.target = rig
            cr.subtarget = target + sd
    bpy.ops.object.mode_set(mode="OBJECT")
    settle_poles(rig)
    return rig


def settle_poles(rig):
    """Each IK's pole angle chosen so the rest pose stays the rest pose (the bones' own matrices with the IK on)."""
    for c_bone in [b for b in rig.pose.bones if any(c.type == "IK" for c in b.constraints)]:
        c = next(c for c in c_bone.constraints if c.type == "IK")
        chain = [c_bone, c_bone.parent]
        best = None
        for deg in range(-180, 180, 1):
            c.pole_angle = math.radians(deg)
            bpy.context.view_layer.update()
            err = sum(sum(abs(v) for row in (pb.matrix.to_3x3() - pb.bone.matrix_local.to_3x3()) for v in row)
                      + (pb.matrix.translation - pb.bone.matrix_local.translation).length for pb in chain)
            if best is None or err < best[0]:
                best = (err, deg)
        c.pole_angle = math.radians(best[1])
        bpy.context.view_layer.update()
        L.log("ik %s: pole angle %d (rest error %.4f)" % (c_bone.name, best[1], best[0]))


def read_weights(ob):
    me = ob.data
    names = [g.name for g in ob.vertex_groups]
    W = np.zeros((len(me.vertices), len(names)))
    for v in me.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    return W, names


def write_weights(ob, W, names):
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    for j, nm in enumerate(names):
        g = ob.vertex_groups.new(name=nm)
        for i in np.flatnonzero(W[:, j] > 0):
            g.add([int(i)], float(W[i, j]), "REPLACE")


def limit_normalise(W, limit=4, floor=0.01):
    if W.shape[1] > limit:
        np.put_along_axis(W, np.argsort(-W, axis=1)[:, limit:], 0.0, axis=1)
    W[W < floor] = 0.0
    return W / np.maximum(W.sum(1, keepdims=True), 1e-9)


def smooth(W, edges, factor, repeat, fixed):
    nv = len(W)
    deg = np.bincount(edges.ravel(), minlength=nv).astype(float)
    for _ in range(repeat):
        S = np.zeros_like(W)
        np.add.at(S, edges[:, 0], W[edges[:, 1]])
        np.add.at(S, edges[:, 1], W[edges[:, 0]])
        new = W + factor * (S / np.maximum(deg, 1)[:, None] - W) * (deg > 0)[:, None]
        W = np.where(fixed[:, None], W, new)
    return W


JAW_BACK, JAW_SOFT = 0.22, 0.04    # behind the corner the cheek's jaw weight fades over JAW_BACK m (the step JAW_SOFT wide)


def weigh(low, rig, J):
    """Bone heat, then by rule where the heat cannot see: the head / jaw split along the cut lips (jaw_rule, each side
    from its own cut end), the mouth's pieces by their 'jaw' value (the pocket behind the corner by the cheek's rule);
    smoothed (the skin only, the lips kept apart), four bones a vertex, normalised; every bone but root checked."""
    me = low.data
    L.activate(low, rig)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    low.select_set(True)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    W, names = read_weights(low)
    deform = [b.name for b in rig.data.bones if b.use_deform and b.name not in DEFORM_EXEMPT]
    for nm in deform:
        if nm not in names:
            names.append(nm)
            W = np.concatenate([W, np.zeros((len(W), 1))], 1)
    col = {nm: i for i, nm in enumerate(names)}
    co = L.vco(me)
    skinv, part, jattr = L.mouth_parts(me)
    bare = W.sum(1) < 1e-6
    L.log("bone heat: %d of %d vertices got no weight" % (int(bare.sum()), len(W)))
    if bare.any():
        segs = [(nm, np.array(rig.data.bones[nm].head_local), np.array(rig.data.bones[nm].tail_local)) for nm in deform]
        for i in np.flatnonzero(bare):
            p = co[i]
            best = min(segs, key=lambda s: np.linalg.norm(p - (s[1] + np.clip(np.dot(p - s[1], s[2] - s[1]) / max(np.dot(s[2] - s[1], s[2] - s[1]), 1e-9), 0, 1) * (s[2] - s[1]))))
            W[i, col[best[0]]] = 1.0
    inner = ~skinv
    lipv = skinv & (jattr >= 0)
    ends = np.flatnonzero(lipv & (np.abs(jattr - 0.5) < 1e-3))
    c_l = float(co[ends[co[ends, 0] > 0], 1].max())
    c_r = float(co[ends[co[ends, 0] < 0], 1].max())
    L.log("mouth corners: +x %.3f, -x %.3f (the fitted line's %.3f)" % (c_l, c_r, SHAPE["corner"]))
    side = L.gate(co[:, 0], -0.03, 0.03)
    jw = (L.jaw_rule(co, SHAPE["lip_y"], SHAPE["lip_z"], c_l, back=JAW_BACK, soft=JAW_SOFT) * side
          + L.jaw_rule(co, SHAPE["lip_y"], SHAPE["lip_z"], c_r, back=JAW_BACK, soft=JAW_SOFT) * (1 - side))
    cy = c_l * side + c_r * (1 - side)
    part_v = np.zeros(len(co), np.int64)
    for poly in me.polygons:
        part_v[list(poly.vertices)] = np.maximum(part_v[list(poly.vertices)], part[poly.index])
    jin = np.clip(jattr, 0, 1)
    f = L.gate(co[:, 1] - cy, -0.04, 0.02)
    jin = np.where(inner & (part_v == L.PART_POCKET), jin * (1 - f) + jw * f, jin)
    edges = np.array([e.vertices[:] for e in me.edges])
    skin_e = edges[skinv[edges[:, 0]] & skinv[edges[:, 1]]]

    leak = skinv & (jw <= 1e-3) & (W[:, col["jaw"]] > 0.05)
    L.log("jaw weight the heat gave outside the jaw's rule (the eyes, the skull's back): %d vertices, moved to the head" % int(leak.sum()))

    def head_rules(W):
        hj = W[:, col["head"]] + W[:, col["jaw"]]
        zone = jw > 1e-3
        W[zone, col["jaw"]] = hj[zone] * jw[zone]
        W[zone, col["head"]] = hj[zone] * (1 - jw[zone])
        # the jaw moves only what its rule gives it (the eyes sit right over the hinge: the heat shared them out)
        out = skinv & ~zone
        W[out, col["head"]] += W[out, col["jaw"]]
        W[out, col["jaw"]] = 0.0
        front = skinv & (co[:, 1] < cy - 0.03)
        W[front] = 0.0
        W[front, col["jaw"]] = jw[front]
        W[front, col["head"]] = 1 - jw[front]
        W[lipv] = 0.0
        W[lipv, col["jaw"]] = jattr[lipv]
        W[lipv, col["head"]] = 1 - jattr[lipv]
        W[inner] = 0.0
        W[inner, col["jaw"]] = jin[inner]
        W[inner, col["head"]] = 1 - jin[inner]
        return W

    W = head_rules(W)
    W = limit_normalise(W)
    W = smooth(W, skin_e, 0.5, 4, fixed=inner)
    W = head_rules(W)
    W = limit_normalise(W)
    W = smooth(W, skin_e, 0.3, 2, fixed=inner | lipv | (skinv & (co[:, 1] < cy - 0.03)))
    W = limit_normalise(W)
    write_weights(low, W, names)
    mx = {nm: float(W[:, col[nm]].max()) for nm in deform}
    weak = [nm for nm, v in mx.items() if v <= 0.05]
    L.log("weights: %d deform bones (root unweighted by design), max bones a vertex %d, weak bones: %s" % (
        len(deform) + 1, int((W > 0).sum(1).max()), weak or "none"))
    return weak


def stage_rig():
    open_stage("bake")
    low, hi = bpy.data.objects[NAME], bpy.data.objects[NAME + " hi"]
    J = measure_joints(hi)
    bpy.context.scene["joints"] = json.dumps({k: v for k, v in J.items()})
    rig = build_rig(J)
    low.parent = None
    weak = weigh(low, rig, J)
    rig.data.bones["root"].use_deform = True    # exported with the deform bones, carrying no skin
    if weak:
        raise SystemExit("bones with no weight over 0.05: %s" % weak)
    save("rig")
    rig_pictures(low, rig)


def bone_sticks(rig, name="bone sticks", radius=0.010):
    bm = bmesh.new()
    for b in rig.data.bones:
        if not b.use_deform:
            continue
        h, t = b.head_local, b.tail_local
        d = t - h
        ln = d.length
        if ln < 1e-4:
            continue
        mat = Matrix.Translation((h + t) / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=radius * 1.6, radius2=radius * 0.6, depth=ln, matrix=mat)
        bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=radius * 1.8, matrix=Matrix.Translation(h))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.new("stick red")
    mat.diffuse_color = (0.9, 0.05, 0.05, 1)
    me.materials.append(mat)
    return ob


def rig_pictures(low, rig):
    os.makedirs(os.path.join(STILLS, "work"), exist_ok=True)
    sticks = bone_sticks(rig)
    sc = L.setup_workbench(1600, 900, colour_type="MATERIAL")
    sh = sc.display.shading
    sh.show_xray = True
    sh.xray_alpha = 0.35
    clay = bpy.data.materials.new("clay")
    clay.diffuse_color = (0.7, 0.75, 0.55, 1)
    keep = list(low.data.materials)
    low.data.materials.clear()
    low.data.materials.append(clay)
    shots = []
    for nm, tgt, d, size in (("side", Vector((0, 0, 0.3)), (1, 0, 0), 3.9), ("top", Vector((0, 0, 0.3)), (0, 0, 1), 3.9),
                             ("front_legs", Vector((0, -0.8, 0.25)), (1, -0.6, 0.5), 1.5),
                             ("hind_legs", Vector((0, 0.05, 0.25)), (1, 0.4, 0.5), 1.5),
                             ("front", Vector((0, 0, 0.3)), (0, -1, 0), 1.3)):
        L.look_camera(tgt, d, size=size)
        shots.append(L.shoot(os.path.join(STILLS, "work", "rig_%s.png" % nm)))
    sh.show_xray = False
    bpy.data.objects.remove(sticks)
    low.data.materials.clear()
    for m in keep:
        low.data.materials.append(m)
    L.sheet(shots[:2], 1, os.path.join(STILLS, "work", "rig_sheet.png"))
    L.sheet(shots[2:], 3, os.path.join(STILLS, "work", "rig_legs_sheet.png"))


# ================================================================================================ poses

DECK = 0.45      # m: the deck's top over the root when the crocodile rises at the bridge (RoyalMenagerieMovers: L2 - .45)


def reset_pose(rig):
    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
        pb.scale = (1, 1, 1)
    ik(rig, True)
    bpy.context.view_layer.update()


def ik(rig, on):
    for pb in rig.pose.bones:
        for c in pb.constraints:
            c.influence = 1.0 if on else 0.0


def rot(rig, name, x=0.0, y=0.0, z=0.0):
    """Degrees about the bone's own axes: x bends it in the side plane (its far end toward the bone's z: down for a bone
    lying forward, up for one lying back), z swings it sideways, y twists."""
    pb = rig.pose.bones[name]
    pb.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))


def place_target(rig, name, at, turn=None):
    """An IK target put at `at` (world m: x, y, z), turned by `turn` (degrees about world x) round its head."""
    pb = rig.pose.bones[name]
    r = pb.bone.matrix_local.to_3x3()
    if turn:
        r = Matrix.Rotation(math.radians(turn), 3, "X") @ r
    pb.matrix = Matrix.Translation(Vector(at)) @ r.to_4x4()
    bpy.context.view_layer.update()


def rest_head(rig, name):
    return Vector(rig.data.bones[name].head_local)


def pose_swim(rig):
    """Swimming: the body and the tail in an S seen from above, the legs laid back along the flanks, the head level."""
    for nm, z in (("neck_01", 12), ("spine_03", 10), ("spine_02", -2), ("spine_01", -12)):
        rot(rig, nm, z=z)
    for i, z in enumerate((-10, -14, -14, -6, 10, 18, 20, 18)):
        rot(rig, "tail_%02d" % (i + 1), z=z)
    for s, sg in (("l", 1), ("r", -1)):
        h = rest_head(rig, "ik_hand_" + s)
        place_target(rig, "ik_hand_" + s, (h.x + 0.04 * sg, h.y + 0.30, h.z + 0.14), turn=150)
        f = rest_head(rig, "ik_foot_" + s)
        place_target(rig, "ik_foot_" + s, (f.x + 0.04 * sg, f.y + 0.30, f.z + 0.14), turn=150)


def pose_gape(rig):
    """Jaws wide: the lower jaw dropped, the head tipped up a little (a crocodile lifts its upper jaw as it gapes)."""
    rot(rig, "jaw", x=50)
    rot(rig, "head", x=-12)
    rot(rig, "neck_01", x=-4)


def pose_plank(rig):
    """Rising at the bridge: the front feet on the deck's edge (DECK over the root), the chest up, the head over the
    planks looking down; the hips and hind legs stay in the water."""
    rot(rig, "spine_01", x=-8)
    rot(rig, "spine_02", x=-12)
    rot(rig, "spine_03", x=-10)
    rot(rig, "neck_01", x=14)
    rot(rig, "head", x=10)
    for s, sg in (("l", 1), ("r", -1)):
        h = rest_head(rig, "ik_hand_" + s)
        place_target(rig, "ik_hand_" + s, (h.x + 0.02 * sg, h.y - 0.10, DECK + 0.04), turn=-10)
    for i in range(1, TAIL_N + 1):
        rot(rig, "tail_%02d" % i, x=-2)


def pose_tail(rig):
    """The tail curled to its tip: each joint turned the same way, a little up."""
    for i in range(1, TAIL_N + 1):
        rot(rig, "tail_%02d" % i, x=-2, z=22)


POSES = [("swim", pose_swim, "top"), ("gape", pose_gape, "head"), ("plank", pose_plank, "front"), ("tail", pose_tail, "tail")]


def plank_box():
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -1.35, DECK - 0.04))
    ob = bpy.context.object
    ob.scale = (1.6, 1.0, 0.08)
    ob.name = "plank"
    m = bpy.data.materials.new("plank")
    m.diffuse_color = (0.55, 0.40, 0.25, 1)
    ob.data.materials.append(m)
    return ob


def stage_poses():
    open_stage("rig")
    low, rig = bpy.data.objects[NAME], bpy.data.objects[NAME + " rig"]
    hi = bpy.data.objects.get(NAME + " hi")
    if hi:
        hi.hide_render = True
    L.setup_workbench(1500, 900, colour_type="TEXTURE")
    out = STILLS
    os.makedirs(os.path.join(out, "work"), exist_ok=True)
    mid = Vector((0, 0, 0.3))
    close = {"top": (Vector((0, 0, 0.3)), (0, 0, 1), 4.2), "head": (Vector((0, SHAPE["nose"] + 0.45, 0.4)), (1, -0.15, 0.1), 1.3),
             "front": (Vector((0, -0.9, 0.4)), (1, -0.45, 0.25), 2.2), "tail": (Vector((0, 0.7, 0.3)), (0.15, 0.15, 1), 3.0)}
    done = []
    for name, fn, focus in POSES:
        shots = []
        for posed in (False, True):
            reset_pose(rig)
            if posed:
                fn(rig)
            bpy.context.view_layer.update()
            extra = plank_box() if (posed and name == "plank") else None
            L.look_camera(mid, (1, -0.35, 0.3), size=4.6)
            shots.append(L.shoot(os.path.join(out, "work", "pose_%s_%s_far.png" % (name, "pose" if posed else "rest"))))
            t, d, size = close[focus]
            L.look_camera(t, d, size=size)
            shots.append(L.shoot(os.path.join(out, "work", "pose_%s_%s_close.png" % (name, "pose" if posed else "rest"))))
            if extra:
                bpy.data.objects.remove(extra)
        sheet = os.path.join(out, "bend_%s.png" % name)
        L.sheet([shots[0], shots[2], shots[1], shots[3]], 2, sheet)
        done.append(sheet)
        if name == "gape":
            reset_pose(rig)
            fn(rig)
            bpy.context.view_layer.update()
            sh = []
            for k, d in (("side", (1, -0.05, 0.05)), ("front", (0.45, -1, 0.35))):
                L.look_camera(Vector((0, SHAPE["nose"] + 0.45, 0.42)), d, size=1.3)
                sh.append(L.shoot(os.path.join(out, "work", "pose_gape_open_%s.png" % k)))
            L.sheet(sh, 2, os.path.join(out, "bend_gape_open.png"))
        L.log("pose %s -> %s" % (name, os.path.basename(sheet)))
    reset_pose(rig)
    save("poses")
    return done


# ================================================================================================ export

def stage_export():
    open_stage("poses")
    low, rig = bpy.data.objects[NAME], bpy.data.objects[NAME + " rig"]
    reset_pose(rig)
    for o in list(bpy.data.objects):
        if o not in (low, rig):
            bpy.data.objects.remove(o)
    path = os.path.join(HERE, NAME + "_rig.fbx")
    tm = low.modifiers.new("triangulate", "TRIANGULATE")
    tm.quad_method = tm.ngon_method = "BEAUTY"
    tm.keep_custom_normals = True
    L.activate(low)
    bpy.ops.object.modifier_move_to_index(modifier="triangulate", index=0)
    L.activate(rig, low)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False,
                             use_armature_deform_only=True, bake_anim=False, path_mode="STRIP", mesh_smooth_type="FACE",
                             use_mesh_modifiers=True)
    low.modifiers.remove(tm)
    L.log("exported %s (%d tris, %d deform bones)" % (path, L.tris(low.data), sum(1 for b in rig.data.bones if b.use_deform)))
    try:
        bpy.ops.file.make_paths_relative()
    except RuntimeError:
        pass
    bpy.context.preferences.filepaths.save_version = 0     # no .blend1 left beside it
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_anim_crocodile.blend"), relative_remap=True)


# ================================================================================================ main

STAGES = ["shape", "bake", "rig", "poses", "export"]

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    todo = [a for a in argv if a in STAGES] or STAGES
    for st in todo:
        globals()["stage_" + st]()
