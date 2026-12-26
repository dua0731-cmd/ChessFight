"""rm_anim_tiger.py - the royal menagerie's tiger, lightened, its mouth opened and rigged (R1121, 12-21; the user: "애니메이션은
리깅 이런 부분 실사에 가깝게 자연스럽게 구현 할거고" and, for the four rigging sessions, "추천대로 진행해주고 세션 4개 띄어서 각
세션당 2개씩"). This stage stops at the bend test pictures: no clips, nothing in Unity yet.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_tiger.py
        -- [shape] [bake] [rig] [poses] [export]      (no stage: all of them, in order)

The map (RoyalMenagerieTimes.cs, the design v0.1 beat 1): six tigers, one per meat line, at the scale x1.5 - shoulder
1.5 m (TigH; the grey box body TigL 4.2 x TigW 1.35 x TigH 1.5). Each crouches on the hill top wiggling its rump, runs
down the bumpy bank after the meat lump the line drags (about 0.5 m across), takes it in its mouth by the rail, lies down
to eat, runs back up. So: four legs whose paws can be put on the ground (IK chains, the feet planted on the bumps), a
spine of several joints (the back bends and stretches at a gallop), a tail of several joints, ears, and a jaw that opens
round the lump - the Tripo tiger's mouth is shut and painted on, so it is cut open here and given an inside.

Stages (each reads the last one's .blend in WORK; the results land in this folder):
  shape   the Tripo tiger (tripo/tiger, read only): its bent walk straightened (the head turned to face ahead), scaled
          to a 1.5 m shoulder, the origin on the ground under the body's middle; lightened to about 15,000 triangles
          (more kept round the joints); the mouth cut along its painted smile and given a pocket, teeth and a tongue
  bake    fresh uvs; base colour, roughness (from the Tripo maps, nearest surface) and normal (baked) - 2048 / 1024; the
          mouth's palette strip painted; textures/Tiger_{Albedo,Normal,Roughness}.png
  rig     the skeleton measured off the mesh, bone heat weights, then the jaw, ears and mouth by rule, smoothed, checked
  poses   the bend test (stills/): rest | run reach | run gather | meat in the mouth | crouch to pounce | sit | tail
  export  Tiger_rig.fbx (mesh + deform bones, scale 1, no animation), rm_anim_tiger.blend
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
sys.dont_write_bytecode = True     # no __pycache__ left in the animal folder
sys.path.insert(0, HERE)
import rm_anim_lib as L  # noqa: E402

MODELS = os.path.abspath(os.path.join(HERE, "..", ".."))
FBX = os.path.join(MODELS, "tripo", "tiger", "tripo_convert_6eeb50f1-496b-4c14-bfac-6606571be104.fbx")
WORK = os.path.join(os.environ.get("TEMP", HERE), "ChessFight_RM_Animals", "tiger")
STILLS = os.path.join(HERE, "stills")
TEXTURES = os.path.join(HERE, "textures")
NAME = "Tiger"

# ---- size (RoyalMenagerieTimes: TigScale 1.5, TigH 1.5 = the shoulder) -----------------------------------------------
SHOULDER = 1.5          # m, withers over the ground
TRIS = 15000            # the whole tiger with its mouth (the brief's aim)
BODY_TRIS = 13100       # the skin alone: the mouth (pocket, teeth, tongue) takes about 1,900 more
TEX, TEX_R = 2048, 1024

# ---- the Tripo tiger's own numbers (model units: 1 m long, front -y, ground z 0), read off it (12-21) ------------------
Y_REF = -0.06           # the body's middle along y: the straightening keeps it
HEAD_PIVOT = (0.0, -0.33)  # the head turns about the neck here...
HEAD_FROM, HEAD_TO = -0.30, -0.37   # ...not at all behind HEAD_FROM, fully in front of HEAD_TO
# the painted smile (side view): a rough line to look for it along; the corners where it ends
LIP_PRIOR_Y = [-0.505, -0.485, -0.474, -0.466, -0.458, -0.450, -0.440, -0.425, -0.410]
LIP_PRIOR_Z = [0.2905, 0.2915, 0.2932, 0.2960, 0.3020, 0.3110, 0.3220, 0.3300, 0.3350]
LIP_CORNER = -0.413
LIP_XMAX, LIP_BAND = 0.12, 0.03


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
    return os.path.join(WORK, "tiger_%s.blend" % stage)


def save(stage):
    bpy.ops.wm.save_as_mainfile(filepath=work(stage))


def open_stage(stage):
    bpy.ops.wm.open_mainfile(filepath=work(stage))
    SHAPE.update(json.loads(bpy.context.scene["shape"]))


# ================================================================================================ shape

def paws(co, y_mid):
    low = co[:, 2] < 0.03
    out = {}
    for k, m in (("fl", low & (co[:, 0] > 0) & (co[:, 1] < y_mid)), ("fr", low & (co[:, 0] < 0) & (co[:, 1] < y_mid)),
                 ("hl", low & (co[:, 0] > 0) & (co[:, 1] > y_mid)), ("hr", low & (co[:, 0] < 0) & (co[:, 1] > y_mid))):
        out[k] = co[m].mean(0)
    return out


def stage_shape():
    L.fresh()
    hi, maps = L.load_tripo(FBX)
    hi.name = hi.data.name = "Tiger hi"
    L.straighten(hi, Y_REF)
    L.turn_head(hi, HEAD_PIVOT, HEAD_FROM, HEAD_TO, sample_ymax=-0.37)
    co = L.vco(hi.data)
    P = paws(co, Y_REF)
    y_front = (P["fl"][1] + P["fr"][1]) / 2
    y_hind = (P["hl"][1] + P["hr"][1]) / 2
    y_mid = (y_front + y_hind) / 2
    band = np.abs(co[:, 1] - (y_front + 0.06)) < 0.02
    withers = float(co[band, 2].max())
    S = SHOULDER / withers
    SHAPE.update(scale=S, y_mid=float(y_mid), withers=withers)
    L.place(hi, S, (0.0, y_mid), ground=float(co[:, 2].min()))
    co = L.vco(hi.data)
    lo_, hi_ = co.min(0), co.max(0)
    L.log("tiger: scale %.3f, withers %.4f -> %.2f m; length %.2f m (nose %.2f, tail tip %.2f), width %.2f, height %.2f" % (
        S, withers, SHOULDER, hi_[1] - lo_[1], lo_[1], hi_[1], hi_[0] - lo_[0], hi_[2]))
    SHAPE.update(nose=float(lo_[1]), tail_tip=float(hi_[1]), top=float(hi_[2]), half_width=float(max(-lo_[0], hi_[0])))
    # ---- the lip line, from the painted smile (in metres now)
    img = maps["basecolor"]
    pY, pZ = mu(y=LIP_PRIOR_Y), mu(z=LIP_PRIOR_Z)
    corner = float(mu(y=LIP_CORNER))
    pts, rgb = L.sample_surface_colour(hi, img, lambda c: (c[:, 1] < corner + 0.05) & (np.abs(c[:, 2] - np.interp(c[:, 1], pY, pZ)) < 0.08))
    lum = rgb @ [0.2126, 0.7152, 0.0722]
    dark = pts[lum < 0.32]
    ly, lz, ns = L.fit_lip(dark, pY, pZ, band=float(mu(d=0.006)), y_lo=float(pY[0]), y_hi=corner, step=float(mu(d=0.004)))
    L.log("lip line (m):", " ".join("%.3f:%.3f(%d)" % (a, b, n) for a, b, n in zip(ly, lz, ns)))
    SHAPE.update(lip_y=ly.tolist(), lip_z=lz.tolist(), corner=corner)
    # ---- lighten: the plain collapse, left and right kept alike (12-21 test against the Tripo model, same spots: a
    # joint-sparing group collapsed the body to a cone, the plain symmetric one changed the face, paws and ruff least)
    low = L.decimate_copy(hi, BODY_TRIS, "Tiger", symmetry=True)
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
    L.log("tiger: %d tris with the mouth" % L.tris(low.data))
    bpy.context.scene["shape"] = json.dumps(SHAPE)
    hi.hide_render = True
    save("shape")
    shape_pictures(low)


# the mouth's insides (m)
DOME, DIP = 0.04, 0.03
TEETH = [  # left-right pairs: (how far from the middle of the lips, 0 .. 0.5 along them, upper?, length, base radius,
    #           bend back, flat)
    (0.105, True, 0.095, 0.024, 0.02, 1.0),    # upper canines
    (0.085, False, 0.075, 0.021, 0.015, 1.0),  # lower canines
] + [(d, up, 0.028, 0.011, 0.0, 0.8) for d in (0.018, 0.045, 0.07) for up in (True, False)] \
  + [(d, up, 0.04, 0.016, 0.0, 0.55) for d in (0.24, 0.31) for up in (True, False)]

def build_mouth(low, upper, lower):
    me = low.data
    co = L.vco(me)
    R = co[upper]
    corner = SHAPE["corner"]
    lz_c = float(np.interp(corner, SHAPE["lip_y"], SHAPE["lip_z"]))
    throat = (0.0, corner + mu(d=0.035), lz_c - mu(d=0.004))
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
    # the lips as a curve, arc length 0..1
    d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(R, axis=0), axis=1))])
    d /= d[-1]
    T = np.array(throat)

    def lip_at(f):
        return np.array([np.interp(f, d, R[:, i]) for i in range(3)])

    # each tooth sits behind the lip and stays inside the closed head (the lower jaw is narrower than the muzzle, so an
    # upper canine right behind the lip would come out of the chin's side): moved in from the lip till the skin below
    # (above, for a lower tooth) leaves room for its whole length, then shortened till no vertex is out
    fitted = []

    def base_at(p, inward, push, rad, up):
        return Vector(p + inward * push + np.array([0, 0, (rad * 0.4) if up else -(rad * 0.4)]))

    mirror = Vector((-1, 1, 1))
    for dmid, up, length, rad, bend, flat in TEETH:
        # the pair is fitted on the +x side with room taken on both, the -x tooth its mirror image
        sides_p = [lip_at(0.5 - dmid), lip_at(0.5 + dmid)]
        sides_p[1] = sides_p[1] * np.array([-1, 1, 1])        # the -x lip point folded onto +x
        p = (sides_p[0] + sides_p[1]) / 2
        inward = T - p
        inward[2] = 0
        inward /= np.linalg.norm(inward)
        direction = Vector((0, 0, -1) if up else (0, 0, 1))
        sides, rows = (8, 4) if rad > 0.02 else (6, 3)
        room = []
        for k in range(24):
            push = rad * 0.8 + 0.004 + 0.004 * k
            b = base_at(p, inward, push, rad, up)
            r = length
            for bb in (b, b * mirror):
                hit = bvh.ray_cast(bb, direction)
                if hit[0] is not None:
                    r = min(r, 0.8 * hit[3])
            room.append((push, r))
        ok = [r for r in room if r[1] >= length]
        push, ln = ok[0] if ok else max(room, key=lambda r: r[1])
        ln = min(ln, length)
        for attempt in range(10):
            base = base_at(p, inward, push, rad, up)
            vs = []
            for bb in (base, base * mirror):
                made = L.add_cone(bm, bb, direction, ln, rad, bend=bend, bend_dir=(0, 1, 0), sides=sides, rows=rows,
                                  jaw=0.0 if up else 1.0, flat=flat)
                vs += list({v for fc in made for v in fc.verts})
            if not any(outside(v.co) for v in vs):
                break
            bmesh.ops.delete(bm, geom=vs, context="VERTS")
            push += 0.004
            ln *= 0.9
        fitted.append((dmid, up, round(push, 3), round(ln, 3), attempt))
    L.log("teeth fitted, both sides alike (from the middle, upper, pushed in m, length m, tries):", fitted)
    # the tongue along the middle of the floor
    front = lip_at(0.5)
    pts, widths = [], []
    for k in range(7):
        t = 0.16 + 0.67 * k / 6
        p = front + (T - front) * t
        p[2] -= DIP * math.sin(math.pi * min(1.0, t / 0.8)) * 0.85
        pts.append(p)
        widths.append(mu(d=0.022) * (0.55 + 0.45 * math.sin(math.pi * min(1.0, 0.25 + t))))
    L.add_tongue(bm, pts, widths, lift=0.02, thick=0.02)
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
    L.setup_workbench(1200, 900, colour_type="ATTRIBUTE" if False else "MATERIAL")
    mat = bpy.data.materials.new("clay")
    mat.diffuse_color = (0.8, 0.62, 0.45, 1)
    low.data.materials.clear()
    low.data.materials.append(mat)
    co = L.vco(low.data)
    head = Vector((0, SHAPE["nose"] + 0.35, SHAPE["top"] - 0.35))
    for nm, dvec, size in (("side", (1, 0, 0), 4.6), ("head_side", (1, -0.15, 0.05), 1.0), ("head_front", (0.2, -1, 0.1), 1.0),
                          ("head_below", (0.3, -0.7, -0.8), 1.0)):
        tgt = head if nm.startswith("head") else Vector((0, (SHAPE["nose"] + SHAPE["tail_tip"]) / 2, 0.75))
        L.look_camera(tgt, dvec, size=size)
        L.shoot(os.path.join(STILLS, "work", "shape_%s.png" % nm))


# ================================================================================================ bake

# the mouth's palette (sRGB): a big cat's black lip rim, pink gums darkening to the throat, ivory teeth, a pink tongue
PAL_POCKET = [(0.0, (0.09, 0.06, 0.06)), (0.14, (0.11, 0.07, 0.07)), (0.30, (0.52, 0.27, 0.28)), (0.62, (0.44, 0.20, 0.21)),
              (1.0, (0.07, 0.03, 0.03))]
PAL_TEETH = [(0.0, (0.76, 0.68, 0.53)), (0.5, (0.90, 0.86, 0.74)), (1.0, (0.95, 0.93, 0.85))]
PAL_TONGUE = [(0.0, (0.80, 0.46, 0.48)), (1.0, (0.55, 0.27, 0.30))]
ROUGH = {L.PART_POCKET: 0.35, L.PART_TEETH: 0.30, L.PART_TONGUE: 0.40}   # wet
NORMAL_ZMIN = 0.45         # the baked normal's least z (about 63 degrees off the surface)
# Tripo's left ear left a print on the skin right behind it: a recess 2 - 4 cm deep with a crisp ear-shaped rim, in the
# shape and in the maps alike; lit, it read as a see-through plate in the side view (12-21 production). Centre and radii
# (m) of the patch smoothed (the skin) and painted out (the maps) from the skin round it; the ear itself is kept
GHOST = ((0.19, -1.15, 1.6), (0.13, 0.08, 0.13))
GHOST_Y0 = -1.19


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


def smooth_ghost(low, hi, grow=1.3):
    """The ear's print behind the left ear (GHOST): the skin's vertices inside it rebuilt as the smoothest surface that
    carries on the skin round it (bi-Laplacian over the skin's edges, two rings outside held: a plain relax would leave
    a flat plate with a crease at its rim); the ear and everything outside stay."""
    me = low.data
    co = L.vco(me)
    skinv, part, _ = L.mouth_parts(me)
    J = measure_joints(hi)
    b, t = np.array(J["ear_l"][0]), np.array(J["ear_l"][1])
    ax = (t - b) / np.linalg.norm(t - b)
    rel = co - b
    along = rel @ ax
    # the ear proper: round its axis and in front of its back face (the print starts right behind it)
    ear = (along > -0.03) & (np.linalg.norm(rel - along[:, None] * ax, axis=1) < 0.11) & (co[:, 1] < GHOST_Y0 - 0.01)
    d = np.sqrt((((co - np.array(GHOST[0])) / (np.array(GHOST[1]) * grow)) ** 2).sum(-1))
    free = skinv & ~ear & (co[:, 1] > GHOST_Y0 - 0.02) & (d < 1.0)
    edges = np.array([tuple(e.vertices) for e in me.edges])
    edges = edges[skinv[edges[:, 0]] & skinv[edges[:, 1]]]
    nbr = [[] for _ in range(len(co))]
    for a, b2 in edges:
        nbr[a].append(b2)
        nbr[b2].append(a)

    def ring(m):
        out = m.copy()
        for i in np.flatnonzero(m):
            out[nbr[i]] = True
        return out

    r1 = ring(free)
    r2 = ring(r1)
    S_ = np.flatnonzero(r2)
    R_ = np.flatnonzero(r1)
    F_ = np.flatnonzero(free)
    pos = {v: k for k, v in enumerate(S_)}
    Lm = np.zeros((len(R_), len(S_)))
    for k, i in enumerate(R_):
        Lm[k, pos[i]] = -1.0
        for j in nbr[i]:
            Lm[k, pos[j]] += 1.0 / len(nbr[i])
    rowpos = {v: k for k, v in enumerate(R_)}
    # (L L)[free, :] = L[free rows, R cols] @ L[R rows, S cols]; L[free rows] only reaches R
    Lfr = Lm[[rowpos[i] for i in F_]][:, [pos[i] for i in R_]]
    M = Lfr @ Lm
    fc = [pos[i] for i in F_]
    xc = [k for k in range(len(S_)) if not free[S_[k]]]
    p = co.copy()
    p[F_] = np.linalg.solve(M[:, fc], -M[:, xc] @ co[S_[xc]])
    w = free.astype(float)
    moved = np.linalg.norm(p - co, axis=1)
    old_n = np.array([c.vector[:] for c in me.corner_normals])
    L.set_vco(me, p)
    me.update()
    # the custom normals (set when the mouth was cut) still bent into the print: the skin's smooth normal again, on the
    # moved vertices and two rings round them
    near = w > 0
    for _ in range(2):
        grow = near.copy()
        grow[edges[near[edges[:, 0]], 1]] = True
        grow[edges[near[edges[:, 1]], 0]] = True
        near = grow
    vn = np.zeros((len(p), 3))
    for f in me.polygons:
        if part[f.index] == L.PART_SKIN:
            for v in f.vertices:
                vn[v] += np.array(f.normal[:]) * f.area
    loops = old_n.copy()
    for f in me.polygons:
        if part[f.index] != L.PART_SKIN:
            continue
        for li, v in zip(f.loop_indices, f.vertices):
            if near[v]:
                n = vn[v]
                loops[li] = n / max(np.linalg.norm(n), 1e-12)
    me.normals_split_custom_set([tuple(n) for n in loops])
    me.update()
    L.log("the ear's print behind the left ear rebuilt: %d vertices, moved up to %.3f m (median %.3f)" % (
        int((w > 0).sum()), moved.max(), float(np.median(moved[w > 0])) if (w > 0).any() else 0.0))


def paint_out(maps, where, valid, centre, radii, y0, rounds=60):
    """Texels whose point lies inside the ellipsoid (centre, radii) and behind y0 refilled from the valid texels round
    them (each round the blurred neighbours' mean, growing inward), blended into the old over the outer quarter."""
    d = np.sqrt((((where - np.array(centre)) / np.array(radii)) ** 2).sum(-1))
    patch = valid & (d < 1.0) & (where[..., 1] > y0)
    keep = (valid & ~patch).astype(np.float32)
    w = L.gate(d, 1.0, 0.75)[patch]
    out = []
    for img in maps:
        m = keep.copy()
        fill = img * (m[..., None] if img.ndim == 3 else m)
        for _ in range(rounds):
            den = L.blur(m, 2.0)
            num = L.blur(fill, 2.0)
            new = patch & (m < 0.5) & (den > 0.01)
            if not new.any():
                break
            fill[new] = num[new] / (den[new][..., None] if img.ndim == 3 else den[new])
            m[new] = 1.0
        res = img.copy()
        res[patch] = img[patch] * (1 - (w[..., None] if img.ndim == 3 else w)) + fill[patch] * (w[..., None] if img.ndim == 3 else w)
        out.append(res)
    return out, int(patch.sum())


def stage_bake():
    open_stage("shape")
    low, hi = bpy.data.objects["Tiger"], bpy.data.objects["Tiger hi"]
    me = low.data
    smooth_ghost(low, hi)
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
    # colour and roughness: the nearest point of the Tripo surface, read off its maps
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
    # the normal, baked
    nrm = L.bake_normal(low, hi, maps["normal"], TEX, cage=0.03, ray=0.08)
    # a ray that found the wrong side of a fur fold leaves a normal lying almost flat (yellow / green specks in the
    # map): tilted no further than ZMIN from the surface's own
    nv = nrm[..., :3] * 2 - 1
    bad = nv[..., 2] < NORMAL_ZMIN
    xy = nv[..., :2]
    k = np.sqrt(1 - NORMAL_ZMIN ** 2) / np.maximum(np.linalg.norm(xy, axis=-1), 1e-6)
    nv[bad, :2] = xy[bad] * k[bad, None]
    nv[bad, 2] = NORMAL_ZMIN
    nrm[..., :3] = (nv + 1) / 2
    L.log("normal: %d texels tilted past the limit, brought back" % int((bad & skin_tex).sum()))
    (alb, rgh, nrm), k = paint_out([alb, rgh, nrm], where, skin_tex, GHOST[0], GHOST[1], GHOST_Y0)
    nv = nrm[..., :3] * 2 - 1
    nv /= np.maximum(np.linalg.norm(nv, axis=-1, keepdims=True), 1e-6)
    nrm[..., :3] = (nv + 1) / 2
    L.log("the ear's print behind the left ear painted out: %d texels" % k)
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
    """Textured looks (Workbench, the maps' colour): the side, the head close, the head from the front and below."""
    os.makedirs(os.path.join(STILLS, "work"), exist_ok=True)
    L.setup_workbench(1400, 1000, colour_type="TEXTURE")
    head = Vector((0, SHAPE["nose"] + 0.35, SHAPE["top"] - 0.4))
    shots = []
    for nm, dvec, size in (("side", (1, 0, 0.05), 4.7), ("back_three_quarter", (-0.7, 0.8, 0.45), 5.0),
                          ("head_side", (1, -0.15, 0.05), 1.1), ("head_front", (0.25, -1, 0.15), 1.1)):
        tgt = head if nm.startswith("head") else Vector((0, (SHAPE["nose"] + SHAPE["tail_tip"]) / 2, 0.8))
        L.look_camera(tgt, dvec, size=size)
        shots.append(L.shoot(os.path.join(STILLS, "work", "bake_%s.png" % nm)))
    L.sheet(shots, 2, os.path.join(STILLS, "work", "bake_sheet.png"))


# ================================================================================================ rig

def ring(co, s, y0, y1, z, half=0.03, xmin=0.02):
    """The leg's slice at height z (side s, between y0 and y1): (mean x, mean y, min y, max y)."""
    m = (co[:, 0] * s > xmin) & (co[:, 1] > y0) & (co[:, 1] < y1) & (np.abs(co[:, 2] - z) < half)
    c = co[m]
    return float(c[:, 0].mean()), float(c[:, 1].mean()), float(c[:, 1].min()), float(c[:, 1].max())


def measure_joints(hi):
    """The joints (m), read off the straightened Tripo tiger's slices (12-21): the back's top line, the legs' rings, the
    paws, the tail's middle line, the ears' tips; the bones sit inside the body where a big cat's are (the spine a fifth
    of the body's depth under the back, the shoulder joint low in front of the chest, the elbow behind at the chest's
    floor, the knee forward at the belly line, the hock behind)."""
    co = L.vco(hi.data)
    x, y, z = co.T
    J = {}

    def top(yy):
        m = (np.abs(y - yy) < 0.05) & (np.abs(x) < 0.1)
        return float(z[m].max())

    def bottom(yy):
        m = (np.abs(y - yy) < 0.05) & (np.abs(x) < 0.1)
        return float(z[m].min())

    def spine(yy, k=0.22):
        return (0.0, yy, top(yy) - k * 1.0 - 0.0 * bottom(yy))

    J["hips"] = spine(0.55, 0.24)
    J["spine_01"] = spine(0.05, 0.24)
    J["spine_02"] = spine(-0.40, 0.25)
    J["spine_03"] = spine(-0.80, 0.30)
    corner = SHAPE["corner"]
    lzc = float(np.interp(corner, SHAPE["lip_y"], SHAPE["lip_z"]))
    J["neck_01"] = (0.0, -1.02, top(-1.02) - 0.30)
    J["head"] = (0.0, corner + 0.17, lzc + 0.12)                 # the skull's base, behind the jaw's hinge
    J["neck_02"] = tuple((np.array(J["neck_01"]) + np.array(J["head"])) / 2)
    yn = SHAPE["nose"] + 0.10
    J["head_end"] = (0.0, yn, (top(yn) + float(np.interp(yn, SHAPE["lip_y"], SHAPE["lip_z"]))) / 2)   # inside the muzzle
    # the hinge: under the ear, where a big cat's jaw joint is (12-21 production: it sat 8 cm behind the corner and the
    # cheek behind the jaw tore as it opened), about the lips' height
    J["jaw"] = (0.0, corner + 0.14, lzc + 0.01)
    chin = (y < corner - 0.1) & (np.abs(x) < 0.08) & (z < np.interp(y, SHAPE["lip_y"], SHAPE["lip_z"]))
    J["jaw_end"] = (0.0, float(y[chin].min()) + 0.05, float(np.percentile(z[chin & (y < y[chin].min() + 0.1)], 50)))
    # the tail: its middle line, from the rump on
    ts = []
    for yy in np.linspace(1.24, SHAPE["tail_tip"] - 0.04, 7):
        m = (np.abs(y - yy) < 0.04) & (z > 0.8)
        if yy > 1.28:
            m &= np.abs(x) < 0.3
        ts.append((float(x[m].mean()) if yy > 1.28 else 0.0, float(yy), float((z[m].min() + z[m].max()) / 2) if yy > 1.28 else top(yy) - 0.12))
    J["tail"] = ts
    # the ears: tip, and the base a ring under it
    for nm, s in (("ear_l", 1), ("ear_r", -1)):
        m = (x * s > 0.08) & (y < -1.0) & (z > 1.5)
        i = np.flatnonzero(m)[np.argmax(z[m])]
        tip = co[i]
        near = (np.linalg.norm(co - tip, axis=1) < 0.2) & (z > tip[2] - 0.16)
        base = co[near & (z < tip[2] - 0.12)].mean(0)
        J[nm] = (tuple(base.tolist()), tuple(tip.tolist()))
    # the legs
    for s, sd in ((1, "l"), (-1, "r")):
        y0, y1 = -1.35, -0.35
        paw = (x * s > 0.02) & (y > y0) & (y < y1) & (z < 0.12)
        px, pymin = float(x[paw].mean()), float(y[paw].min())
        wx, wy, _, _ = ring(co, s, y0, y1, 0.27)
        fx, fy, _, fymax = ring(co, s, y0, y1, 0.52)
        J["finger_end_" + sd] = (px, pymin + 0.05, 0.05)
        J["finger_" + sd] = (px, pymin + 0.21, 0.09)
        J["hand_" + sd] = (wx, wy - 0.02, 0.27)
        J["forearm_" + sd] = (fx, fymax - 0.10, 0.66)
        J["upperarm_" + sd] = (fx * 0.92, fymax - 0.10 - 0.38, 1.00)
        J["shoulder_" + sd] = (0.13 * s, J["upperarm_" + sd][1] + 0.24, 1.36)
        y0, y1 = 0.35, 1.5
        paw = (x * s > 0.02) & (y > y0) & (y < y1) & (z < 0.12)
        px, pymin = float(x[paw].mean()), float(y[paw].min())
        hx, hy, _, hymax = ring(co, s, y0, y1, 0.40)
        kx, ky, _, _ = ring(co, s, y0, y1, 0.60)
        J["toe_end_" + sd] = (px, pymin + 0.05, 0.05)
        J["toe_" + sd] = (px, pymin + 0.21, 0.09)
        J["foot_" + sd] = (hx, hymax - 0.10, 0.40)
        J["shin_" + sd] = (kx, ky - 0.10, 0.80)
        J["thigh_" + sd] = (0.24 * s, 0.92, 1.10)
    return J


def bone_list(J):
    """(name, parent, head, tail, deform) in order: 'root' on the ground, the deform bones, then the IK helpers."""
    sp = ["hips", "spine_01", "spine_02", "spine_03", "neck_01", "neck_02", "head"]
    t = J["tail"]
    out = [("root", None, (0, 0, 0), (0, 0.5, 0), False),      # deform again after the heat (no skin of its own)
           ("hips", "root", J["hips"], t[0], True),
           ("spine_01", "hips", J["hips"], J["spine_01"], True),
           ("spine_02", "spine_01", J["spine_01"], J["spine_02"], True),
           ("spine_03", "spine_02", J["spine_02"], J["spine_03"], True),
           ("neck_01", "spine_03", J["spine_03"], J["neck_01"], True),
           ("neck_02", "neck_01", J["neck_01"], J["neck_02"], True),
           ("head", "neck_02", J["neck_02"], J["head_end"], True),
           ("jaw", "head", J["jaw"], J["jaw_end"], True),
           ("ear_l", "head", J["ear_l"][0], J["ear_l"][1], True),
           ("ear_r", "head", J["ear_r"][0], J["ear_r"][1], True)]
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
    # IK helpers (not exported): a target at each wrist / hock lying like the hand / foot bone, a pole behind the elbow
    # and in front of the knee
    for sd in ("l", "r"):
        h, f = np.array(J["hand_" + sd]), np.array(J["finger_" + sd])
        out.append(("ik_hand_" + sd, "root", tuple(h), tuple(h + (f - h) * 0.5), False))
        out.append(("pole_arm_" + sd, "root") + pole(J["upperarm_" + sd], J["forearm_" + sd], J["hand_" + sd]) + (False,))
        h, f = np.array(J["foot_" + sd]), np.array(J["toe_" + sd])
        out.append(("ik_foot_" + sd, "root", tuple(h), tuple(h + (f - h) * 0.5), False))
        out.append(("pole_leg_" + sd, "root") + pole(J["thigh_" + sd], J["shin_" + sd], J["foot_" + sd]) + (False,))
    return out


def pole(a, b, c, reach=0.6):
    """A pole for the chain a-b-c: out from the a-c line through the middle joint b, in the chain's own plane (so the
    IK keeps the rest pose)."""
    a, b, c = np.array(a), np.array(b), np.array(c)
    ac = (c - a) / np.linalg.norm(c - a)
    d = (b - a) - ((b - a) @ ac) * ac
    d /= np.linalg.norm(d)
    p = b + d * reach
    return (tuple(p), tuple(p + d * 0.15))


DEFORM_EXEMPT = {"root"}   # no skin: Unity keeps it by name (Strip Bones off / optimizeBones false - NOTES)


def build_rig(J):
    arm = bpy.data.armatures.new("Tiger rig")
    rig = bpy.data.objects.new("Tiger rig", arm)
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
        if xax.length < 1e-4:
            xax = Vector((0, 1, 0)) - yax * yax.y
        xax.normalize()
        eb.align_roll(xax.cross(yax))          # the bone's x is the tiger's left: bending in the side plane is about x
        eb.use_deform = deform
        if parent:
            eb.parent = arm.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    # the IK: two bones (upper arm + forearm, thigh + shin) to the target, the hand / foot turning with the target
    bpy.ops.object.mode_set(mode="POSE")
    for sd in ("l", "r"):
        for lower, end, target, pole in (("forearm_", "hand_", "ik_hand_", "pole_arm_"), ("shin_", "foot_", "ik_foot_", "pole_leg_")):
            pb = rig.pose.bones[lower + sd]
            c = pb.constraints.new("IK")
            c.target = rig
            c.subtarget = target + sd
            c.pole_target = rig
            c.pole_subtarget = pole + sd
            c.chain_count = 2
            c.use_tail = True
            cr = rig.pose.bones[end + sd].constraints.new("COPY_ROTATION")
            cr.target = rig
            cr.subtarget = target + sd
            # the target's rest lies along half the end bone: same direction, so the copied rotation is the rest one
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


def jaw_field(co, skinv, lipv, inner, part_v, jattr, jw, cy, hinge, heady, reach=0.045, sweeps=600):
    """The jaw's share of each vertex (12-21 production: the jaw's rule stepped from 1 to 0 within a face or two behind the
    mouth's corner, and the cheek ruff tore in saw teeth there as the jaw opened). Fixed: in front of the corner the cut
    lips' rule (jw) and the lips' own edges; 1 on the lower jaw's own body (under its line, in front of the hinge, the
    band over it widening toward the hinge); 0 on the skull over the hinge and on the neck behind it. Between them -
    the cheek, the ruff over the jaw's angle, the throat - a smooth field over space (each free vertex the mean of the
    skin within `reach`, swept till it settles), so the layered ruff folds as one. The free band runs along the jaw's
    line on from the corner, narrow there and widening toward the hinge: the cheek over it stays the skull's (a share
    there folded the skin over the corner up toward the eye). The mouth's pocket behind the corner
    takes its nearest skin's share. Only the skin the heat gave mostly to the head, the jaw and the upper neck
    (`heady`) takes part; the rest is 0 (the chest, the forelegs). Returns (skin share, mouth pieces' share)."""
    from mathutils.kdtree import KDTree
    y, z = co[:, 1], co[:, 2]
    lz_c = np.interp(cy, SHAPE["lip_y"], SHAPE["lip_z"])
    line = np.where(y <= cy, np.interp(y, SHAPE["lip_y"], SHAPE["lip_z"]), lz_c - 0.35 * (y - cy))
    front = skinv & (y < cy - 0.03) & (z > 0.75)
    behind = skinv & ~front & ~lipv
    band = 0.015 + 0.10 * L.gate(y, cy, hinge[1] + 0.05)
    body = behind & heady & (y < hinge[1]) & (z < line - band)
    far = behind & ~body & (~heady | (y > hinge[1] + 0.22) | (z > line + band) | (z > hinge[2] + 0.12))
    free = behind & ~body & ~far
    f = np.zeros(len(co))
    f[front] = jw[front]
    f[lipv] = jattr[lipv]
    f[body] = 1.0
    f[free] = jw[free]
    sk = np.flatnonzero(skinv)
    kd = KDTree(len(sk))
    for k, i in enumerate(sk):
        kd.insert(co[i], int(i))
    kd.balance()
    rows, cols = [], []
    for i in np.flatnonzero(free):
        for _, j, _ in kd.find_range(co[i], reach):
            if j != i:
                rows.append(i)
                cols.append(j)
    rows, cols = np.array(rows), np.array(cols)
    cnt = np.bincount(rows, minlength=len(co)).astype(float)
    lone = free & (cnt == 0)
    for _ in range(sweeps):
        s = np.bincount(rows, weights=f[cols], minlength=len(co))
        f = np.where(free & ~lone, s / np.maximum(cnt, 1), f)
    # the pocket behind the corner lies just inside the cheek: its nearest skin's share there
    jin = np.clip(jattr, 0, 1)
    pk = np.flatnonzero(inner & (part_v == L.PART_POCKET))
    near = np.array([kd.find(co[i])[1] for i in pk]) if len(pk) else np.zeros(0, int)
    g = L.gate(co[pk, 1] - cy[pk], -0.04, 0.02)
    jin[pk] = jin[pk] * (1 - g) + f[near] * g
    band = free & (np.abs(co[:, 0]) < 0.6)
    L.log("jaw field: hinge (%.2f, %.2f); %d fixed on the jaw's body, %d free (cheek, ruff, throat; share %.2f .. %.2f, "
          "median %.2f), %d fixed 0 near the head" % (hinge[1], hinge[2], int(body.sum()), int(free.sum()),
                                                     f[band].min(), f[band].max(), float(np.median(f[band])),
                                                     int((far & (y < hinge[1] + 0.4)).sum())))
    return f, jin


def weigh(low, rig, J):
    """Bone heat, then by rule where the heat cannot see: the head / jaw split along the cut lips (jaw_rule), the mouth's
    pieces by their 'jaw' value, the ears from their base up; smoothed (the skin only, the lips kept apart), four bones a
    vertex, normalised; every bone but root checked for a weight over 0.05."""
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
    # a vertex the heat left bare takes the bone nearest it (its segment)
    if bare.any():
        segs = [(nm, np.array(rig.data.bones[nm].head_local), np.array(rig.data.bones[nm].tail_local)) for nm in deform]
        for i in np.flatnonzero(bare):
            p = co[i]
            best = min(segs, key=lambda s: np.linalg.norm(p - (s[1] + np.clip(np.dot(p - s[1], s[2] - s[1]) / max(np.dot(s[2] - s[1], s[2] - s[1]), 1e-9), 0, 1) * (s[2] - s[1]))))
            W[i, col[best[0]]] = 1.0
    inner = ~skinv
    lipv = skinv & (jattr >= 0)
    # each side's own corner: where its cut really ends (the lip vertex both lips share). The +x cut stops ~7 cm in
    # front of the -x one (the chain broke there); a clean step on that uncut cheek skin stood out as a fin (12-21)
    ends = np.flatnonzero(lipv & (np.abs(jattr - 0.5) < 1e-3))
    c_l = float(co[ends[co[ends, 0] > 0], 1].max())
    c_r = float(co[ends[co[ends, 0] < 0], 1].max())
    L.log("mouth corners: +x %.3f, -x %.3f (the fitted line's %.3f)" % (c_l, c_r, SHAPE["corner"]))
    side = L.gate(co[:, 0], -0.04, 0.04)
    jw = (L.jaw_rule(co, SHAPE["lip_y"], SHAPE["lip_z"], c_l) * side
          + L.jaw_rule(co, SHAPE["lip_y"], SHAPE["lip_z"], c_r) * (1 - side))
    cy = c_l * side + c_r * (1 - side)
    # the pocket behind the mouth's corner lies just inside the cheek: it takes the cheek's own rule there (by its place,
    # not its roof / floor value), or its floor swings down further than the cheek and shows through it (12-21)
    part_v = np.zeros(len(co), np.int64)
    for poly in me.polygons:
        part_v[list(poly.vertices)] = np.maximum(part_v[list(poly.vertices)], part[poly.index])
    edges = np.array([tuple(e.vertices) for e in me.edges])
    skin_e = edges[skinv[edges[:, 0]] & skinv[edges[:, 1]]]
    heady = skinv & ((W[:, col["head"]] + W[:, col["jaw"]] + W[:, col["neck_02"]]) >= 0.35)
    jf, jin = jaw_field(co, skinv, lipv, inner, part_v, jattr, jw, cy, np.array(rig.data.bones["jaw"].head_local), heady)
    front = skinv & (co[:, 1] < cy - 0.03) & (co[:, 2] > 0.75)
    behind = skinv & ~front & ~lipv

    def head_rules(W):
        # behind the mouth's corner the jaw takes the field's share and the other bones the rest, as the heat split it
        # (the jaw moves only what the field gives it: the heat also shared the eyes and the skull's back out to it)
        jc = col["jaw"]
        rest = W[behind].copy()
        rest[:, jc] = 0.0
        rs = rest.sum(1)
        rest[rs <= 1e-9, col["head"]] = 1.0
        rest /= np.maximum(rest.sum(1), 1e-9)[:, None]
        W[behind] = rest * (1 - jf[behind])[:, None]
        W[behind, jc] = jf[behind]
        # in front of the mouth's corner the head and the jaw own everything (no neck / spine bleeding into the lips)
        W[front] = 0.0
        W[front, col["jaw"]] = jw[front]
        W[front, col["head"]] = 1 - jw[front]
        # the two cut lips' own edges (skin vertices the pocket starts from): the upper 0, the lower 1, the corners half -
        # by the cut surface alone they sat on the line and took 0.5 both, so the lips' edges stayed together (12-21)
        W[lipv] = 0.0
        W[lipv, col["jaw"]] = jattr[lipv]
        W[lipv, col["head"]] = 1 - jattr[lipv]
        # the mouth's pieces
        W[inner] = 0.0
        W[inner, col["jaw"]] = jin[inner]
        W[inner, col["head"]] = 1 - jin[inner]
        # the ears: the ear itself, from its base up. Out to 16 cm round the base the skull's skin behind the ear went
        # with it and stood off as a pale sheet when the ear turned back (12-21 production); the ear is about 10 cm
        # across its base and the skull's skin lies below 8 cm up its axis
        for nm in ("ear_l", "ear_r"):
            b, t = np.array(J[nm][0]), np.array(J[nm][1])
            ax = (t - b) / np.linalg.norm(t - b)
            along = (co - b) @ ax
            radial = np.linalg.norm((co - b) - along[:, None] * ax, axis=1)
            ear = skinv & (along > -0.04) & (radial < 0.2) & (co[:, 2] > b[2] - 0.08)
            w = L.gate(along, 0.01, 0.07) * np.where(along > 0.075, 1.0, L.gate(radial, 0.13, 0.10))
            # nothing behind the ear's back face (about 5 cm behind its base): the skin rebuilt there (smooth_ghost)
            # stays with the head and does not fold when the ear turns back
            w = w * L.gate(co[:, 1] - b[1], 0.07, 0.04)
            ec = col[nm]
            # bone heat also hands the ear some of the neck's skin below and behind it (up to 0.4, 18 cm off the
            # base): outside the ear none, the rest share it
            off = skinv & ~ear & (W[:, ec] > 0)
            keep = W[off].copy()
            keep[:, ec] = 0.0
            keep[keep.sum(1) <= 1e-9, col["head"]] = 1.0
            W[off] = keep / np.maximum(keep.sum(1), 1e-9)[:, None]
            rest = W[ear].copy()
            rest[:, ec] = 0.0
            rest[rest.sum(1) <= 1e-9, col["head"]] = 1.0
            rest /= np.maximum(rest.sum(1), 1e-9)[:, None]
            W[ear] = rest * (1 - w[ear])[:, None]
            W[ear, ec] = w[ear]
        return W

    W = head_rules(W)
    W = limit_normalise(W)
    W = smooth(W, skin_e, 0.5, 4, fixed=inner)
    W = head_rules(W)
    W = limit_normalise(W)
    W = smooth(W, skin_e, 0.3, 2, fixed=inner | lipv | front)
    W = limit_normalise(W)
    write_weights(low, W, names)
    # the check
    mx = {nm: float(W[:, col[nm]].max()) for nm in deform}
    weak = [nm for nm, v in mx.items() if v <= 0.05]
    L.log("weights: %d deform bones (root unweighted by design), max bones a vertex %d, weak bones: %s" % (
        len(deform) + 1, int((W > 0).sum(1).max()), weak or "none"))
    return weak


def stage_rig():
    open_stage("bake")
    low, hi = bpy.data.objects["Tiger"], bpy.data.objects["Tiger hi"]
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


def bone_sticks(rig, name="bone sticks", radius=0.012):
    """The deform bones as thin red sticks (Workbench draws no armature in a render)."""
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
    """The skeleton inside the see-through tiger (side, top, front) and the weights of a few bones."""
    os.makedirs(os.path.join(STILLS, "work"), exist_ok=True)
    sticks = bone_sticks(rig)
    sc = L.setup_workbench(1600, 900, colour_type="MATERIAL")
    sh = sc.display.shading
    sh.show_xray = True
    sh.xray_alpha = 0.35
    clay = bpy.data.materials.new("clay")
    clay.diffuse_color = (0.8, 0.7, 0.55, 1)
    keep = list(low.data.materials)
    low.data.materials.clear()
    low.data.materials.append(clay)
    mid = Vector((0, (SHAPE["nose"] + SHAPE["tail_tip"]) / 2, 0.85))
    shots = []
    for nm, d in (("side", (1, 0, 0)), ("top", (0, 0, 1)), ("front", (0, -1, 0))):
        L.look_camera(mid if nm != "front" else Vector((0, 0, 0.85)), d, size=4.6 if nm != "front" else 2.0)
        shots.append(L.shoot(os.path.join(STILLS, "work", "rig_%s.png" % nm)))
    sh.show_xray = False
    bpy.data.objects.remove(sticks)
    low.data.materials.clear()
    for m in keep:
        low.data.materials.append(m)
    L.sheet(shots, 1, os.path.join(STILLS, "work", "rig_sheet.png"))


# ================================================================================================ poses

MEAT = 0.5   # m across: the lump the meat line drags (RoyalMenagerieTimes / design v0.1 beat 1)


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
    lying forward, up for one lying back, back for a leg), z swings it sideways, y twists."""
    pb = rig.pose.bones[name]
    pb.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))


def move(rig, name, dx=0.0, dy=0.0, dz=0.0):
    """Moves a bone by world metres (its rest axes)."""
    pb = rig.pose.bones[name]
    m = pb.bone.matrix_local.to_3x3().inverted()
    pb.location = m @ Vector((dx, dy, dz))


def place_target(rig, name, d=(0, 0, 0), turn=None, at=None):
    """An IK target moved by d (world m) from its rest - or put at `at` (y, z; its own x kept) -, turned by `turn`
    (degrees about world x) round its head."""
    pb = rig.pose.bones[name]
    rest = pb.bone.matrix_local
    r = rest.to_3x3()
    if turn:
        r = Matrix.Rotation(math.radians(turn), 3, "X") @ r
    pos = rest.translation + Vector(d) if at is None else Vector((rest.translation.x, at[0], at[1]))
    pb.matrix = Matrix.Translation(pos) @ r.to_4x4()
    bpy.context.view_layer.update()


def pose_run_reach(rig):
    """The gallop stretched out: the forelegs thrown forward, the hind legs pushed back, the back long, the head low."""
    ik(rig, False)
    for s in ("l", "r"):
        rot(rig, "shoulder_" + s, x=-22)
        rot(rig, "upperarm_" + s, x=-38)
        rot(rig, "forearm_" + s, x=-12)
        rot(rig, "hand_" + s, x=30)
        rot(rig, "finger_" + s, x=10)
        rot(rig, "thigh_" + s, x=42)
        rot(rig, "shin_" + s, x=-18)
        rot(rig, "foot_" + s, x=30)
        rot(rig, "toe_" + s, x=15)
    rot(rig, "spine_01", x=-4)
    rot(rig, "spine_02", x=-4)
    rot(rig, "spine_03", x=-3)
    rot(rig, "neck_01", x=10)
    rot(rig, "head", x=-8)
    for i in range(1, 7):
        rot(rig, "tail_%02d" % i, x=4 if i < 3 else 2)
    move(rig, "hips", dz=0.05)


def pose_run_gather(rig):
    """The gallop gathered: the forelegs swept back under the chest, the hind legs reaching far forward, the back round."""
    ik(rig, False)
    for s in ("l", "r"):
        rot(rig, "shoulder_" + s, x=10)
        rot(rig, "upperarm_" + s, x=22)
        rot(rig, "forearm_" + s, x=38)
        rot(rig, "hand_" + s, x=-45)
        rot(rig, "finger_" + s, x=-20)
        rot(rig, "thigh_" + s, x=-50)
        rot(rig, "shin_" + s, x=40)
        rot(rig, "foot_" + s, x=-20)
        rot(rig, "toe_" + s, x=-15)
    rot(rig, "hips", x=-14)          # the pelvis tucked under: with the spine's bend below, the back rounds up
    rot(rig, "spine_01", x=8)
    rot(rig, "spine_02", x=8)
    rot(rig, "spine_03", x=4)
    rot(rig, "neck_01", x=-4)
    rot(rig, "head", x=4)
    for i in range(1, 7):
        rot(rig, "tail_%02d" % i, x=4 if i < 3 else 3)
    move(rig, "hips", dz=0.06)


def pose_meat(rig):
    """The lump in the jaws: the mouth open round it, the head down a little, the paws planted."""
    rot(rig, "jaw", x=46)
    rot(rig, "neck_01", x=10)
    rot(rig, "neck_02", x=6)
    rot(rig, "head", x=-4)
    rot(rig, "ear_l", x=-15)
    rot(rig, "ear_r", x=-15)


def pose_crouch(rig):
    """Crouched to pounce: the body low over planted paws, the shoulder blades high, the head low and forward, the
    tail low with its tip up."""
    move(rig, "hips", dz=-0.36, dy=0.04)
    rot(rig, "hips", x=4)
    rot(rig, "spine_01", x=-2)
    rot(rig, "spine_02", x=4)
    rot(rig, "spine_03", x=-6)
    for s in ("l", "r"):
        rot(rig, "shoulder_" + s, x=10)
        place_target(rig, "ik_hand_" + s, (0, 0, 0))
        place_target(rig, "ik_foot_" + s, (0, 0.02, -0.12), turn=12)
    rot(rig, "neck_01", x=-4)
    rot(rig, "neck_02", x=-6)
    rot(rig, "head", x=-6)
    rot(rig, "tail_01", x=-18)
    rot(rig, "tail_02", x=-6)
    for i in range(3, 7):
        rot(rig, "tail_%02d" % i, x=9)


def pose_sit(rig):
    """Sitting: the rump on the ground, the hind legs folded under (the hocks down), the forelegs straight, the head up,
    the tail round the paws."""
    move(rig, "hips", dz=-0.45, dy=0.10)
    rot(rig, "hips", x=-30)
    rot(rig, "spine_01", x=-5)
    rot(rig, "spine_02", x=-4)
    for s in ("l", "r"):
        place_target(rig, "ik_hand_" + s, (0, 0.06, 0))
        place_target(rig, "ik_foot_" + s, at=(1.05, 0.13), turn=-48)    # both hocks down behind the hips
    rot(rig, "neck_01", x=-6)
    rot(rig, "neck_02", x=12)
    rot(rig, "head", x=22)
    rot(rig, "tail_01", x=-40)
    for i in range(2, 7):
        rot(rig, "tail_%02d" % i, z=20)


def pose_tail(rig):
    """The tail curled to its tip: each joint turned the same way, a little up."""
    for i in range(1, 7):
        rot(rig, "tail_%02d" % i, x=6, z=26)


POSES = [("run_reach", pose_run_reach, "legs"), ("run_gather", pose_run_gather, "legs"), ("meat", pose_meat, "head"),
         ("crouch", pose_crouch, "front"), ("sit", pose_sit, "hind"), ("tail", pose_tail, "tail")]


def meat_ball(low):
    """The 0.5 m lump between the opened jaws: in front of the canines, midway between the upper and lower teeth."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = low.evaluated_get(dg)
    me = ev.to_mesh()
    co = L.vco(me)
    low.evaluated_get(dg).to_mesh_clear()
    skinv, part, jaw = L.mouth_parts(low.data)
    teeth = np.zeros(len(co), bool)
    for p in low.data.polygons:
        if part[p.index] == L.PART_TEETH:
            teeth[list(p.vertices)] = True
    up = co[teeth & (jaw < 0.5)]
    dn = co[teeth & (jaw >= 0.5)]
    # the canines' tips (the longest teeth, each jaw's lowest / highest tooth point) and the middle between them
    ut = up[up[:, 2].argmin()]
    dt = dn[dn[:, 2].argmax()]
    mid = (ut + dt) / 2
    c = Vector((0, mid[1] - MEAT * 0.28, mid[2]))      # the teeth sunk into its back third
    bpy.ops.mesh.primitive_uv_sphere_add(radius=MEAT / 2, location=c, segments=24, ring_count=12)
    ball = bpy.context.object
    ball.name = "meat"
    m = bpy.data.materials.new("meat")
    m.diffuse_color = (0.62, 0.16, 0.14, 1)
    ball.data.materials.append(m)
    return ball


def stage_poses():
    open_stage("rig")
    low, rig = bpy.data.objects["Tiger"], bpy.data.objects["Tiger rig"]
    hi = bpy.data.objects.get("Tiger hi")
    if hi:
        hi.hide_render = True
    sc = L.setup_workbench(1500, 900, colour_type="TEXTURE")
    out = STILLS
    os.makedirs(out, exist_ok=True)
    mid = Vector((0, (SHAPE["nose"] + SHAPE["tail_tip"]) / 2, 0.85))
    close = {"legs": (Vector((0, -0.3, 0.75)), (1, 0, 0.05), 3.2), "head": (Vector((0, SHAPE["nose"] + 0.40, 1.15)), (1, -0.05, -0.12), 1.5),
             "front": (Vector((0, -0.85, 0.75)), (1, -0.5, 0.15), 2.2), "hind": (Vector((0, 0.75, 0.55)), (1, 0.35, 0.15), 2.4),
             "tail": (Vector((0, 1.8, 1.1)), (0.25, 0.3, 1), 2.6)}
    done = []
    for name, fn, focus in POSES:
        shots = []
        for posed in (False, True):
            reset_pose(rig)
            if posed:
                fn(rig)
            bpy.context.view_layer.update()
            ball = meat_ball(low) if (posed and name == "meat") else None
            L.look_camera(mid, (1, -0.35, 0.18), size=5.6)
            shots.append(L.shoot(os.path.join(out, "work", "pose_%s_%s_far.png" % (name, "pose" if posed else "rest"))))
            t, d, size = close[focus]
            L.look_camera(t, d, size=size)
            shots.append(L.shoot(os.path.join(out, "work", "pose_%s_%s_close.png" % (name, "pose" if posed else "rest"))))
            if ball:
                bpy.data.objects.remove(ball)
        # rest | pose, far over close
        sheet = os.path.join(out, "bend_%s.png" % name)
        L.sheet([shots[0], shots[2], shots[1], shots[3]], 2, sheet)
        done.append(sheet)
        if name == "meat":
            # the opened mouth itself, without the lump: gums, teeth, tongue, the corners
            reset_pose(rig)
            fn(rig)
            bpy.context.view_layer.update()
            sh = []
            for k, d in (("side", (1, -0.1, -0.05)), ("front", (0.45, -1, 0.1))):
                L.look_camera(Vector((0, SHAPE["nose"] + 0.40, 1.15)), d, size=1.3)
                sh.append(L.shoot(os.path.join(out, "work", "pose_meat_open_%s.png" % k)))
            L.sheet(sh, 2, os.path.join(out, "bend_meat_open.png"))
        L.log("pose %s -> %s" % (name, os.path.basename(sheet)))
    reset_pose(rig)
    save("poses")
    return done


# ================================================================================================ export

def stage_export():
    open_stage("poses")
    low, rig = bpy.data.objects["Tiger"], bpy.data.objects["Tiger rig"]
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
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_anim_tiger.blend"), relative_remap=True)


# ================================================================================================ main

STAGES = ["shape", "bake", "rig", "poses", "export"]

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    todo = [a for a in argv if a in STAGES] or STAGES
    for st in todo:
        globals()["stage_" + st]()
