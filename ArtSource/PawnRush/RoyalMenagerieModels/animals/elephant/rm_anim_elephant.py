"""rm_anim_elephant.py - the royal menagerie's elephant (R1121, 1-7 Early_1-7_RoyalMenagerie), from the user's Tripo model
to a rigged mesh (12-21; the user: "애니메이션은 리깅 이런 부분 실사에 가깝게 자연스럽게 구현 할거고" - and, on the advice to
rig the four-legged animals in Blender rather than Mixamo, "추천대로 진행해주고"). This step: lighten, clean, rig and the bend
test stills. No clips, nothing in Unity yet (the shared brief R1121_animal_rig_brief.md).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_elephant.py
        -- [prep] [low] [rig] [stills] [export] [all]

Source (read only): ../../tripo/elephant/*.fbx (+ .fbm, four 4096 maps), one watertight mesh of 99,958 triangles, 1 m
long (the tail included), facing -y, no bones.

The map (RoyalMenagerieTimes.cs ② and RoyalMenagerieBuilder.Devices.cs Elephants / WallElephant): nine elephants on the
board (3 x 3) and the wall elephant eating at the east tier's hay rack; grey box ElephantL 5 x ElephantW 3 x ElephantH 4.6
(the hidden body box 4.4 high from 2.6 m behind the pivot to 1.8 in front, the head box to 2.9). Each turns to whoever
comes near, raises its trunk, reaches down, grabs, lifts them 1.6 m and tosses them lightly back (the user, 12-20: "코로
잡고 살짝만 내던지는 거야").

Stages (each reads the last one's .blend in WORK, %TEMP%/ChessFight_RM_animals/elephant; results land beside this file):
  prep    the Tripo mesh in metres: 4.6 m to the top of the head (ElephantH), the origin on the ground between the four
          feet, the nose to -y. Two fixes of the Tripo pose, done on the 100k mesh so the bake sees them: the head (with
          trunk, tusks and both ears) was turned 22 degrees to its left - turned back about the neck, so the rig's rest is
          straight and the herd does not all look one way; the tail stood straight out behind - hung down (bent at the
          root, then straight down) as an elephant carries it.
  low     decimated to about TRIS triangles (the trunk, face and feet kept denser) on fresh UVs; the Tripo maps baked
          onto it (Cycles, selected to active): albedo and normal 2048, roughness 1024 (no metal map: the animal is not
          metal) -> textures/RM_Elephant_{Albedo, Normal, Roughness}.png.
  rig     the armature fitted to the mesh by measuring it (leg columns, the trunk's and the tail's middle lines, the
          ears), deform bones only in the FBX: root, hips, spine_01..03, neck_01, head, jaw, trunk_01..10 + trunk_tip,
          ear_01/02_l/r, tail_01..05, shoulder/upperarm/forearm/hand _l/_r, thigh/shin/foot _l/_r; IK targets and poles
          for the four legs (non-deform, the .blend only). Weights: bone heat, then the trunk, tail and ears by their
          middle lines (even bending), tusks and eyes stiff on the head, the jaw by hand; every bone over 0.05 somewhere
          (PITFALLS 153). -> rm_anim_elephant.blend
  stills  the bend test: rest | pose for each of the map's moves, at game distance and close -> stills/
  export  Elephant_rig.fbx (deform bones only, scale 1, no animation; not into Assets/ yet).
"""
import bpy, bmesh, glob, json, math, os, sys, tempfile, time
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", ".."))
SRC_DIR = os.path.join(MODELS, "tripo", "elephant")
STILLS = os.path.join(HERE, "stills")
TEXDIR = os.path.join(HERE, "textures")
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_animals", "elephant")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
NAME = "Elephant"
PREFIX = "RM_Elephant"

H = 4.6               # RoyalMenagerieTimes.ElephantH: the top of the head
TRIS = 12000          # the brief's budget (ten on one screen)
TEX, TEX_R = 2048, 1024
BAKE_SAMPLES = 4
TRUNK_BONES = 10      # trunk_01..10, then trunk_tip
TAIL_BONES = 5
CAGE_PAD = 0.02     # the bake cage's margin past the original
FIRST_PASS = 30000  # the even first decimation pass; the face, trunk end and toenails stay at this density

for d in (WORK, STILLS, TEXDIR):
    os.makedirs(d, exist_ok=True)


def log(*a):
    print("[elephant]", *a, flush=True)


def blend_path(stage):
    return os.path.join(WORK, "elephant_%s.blend" % stage)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.render.fps = 30
    return sc


def upd():
    bpy.context.view_layer.update()


def activate(ob, *others):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o in others:
        o.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def coords(me):
    a = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def set_coords(me, co):
    me.vertices.foreach_set("co", co.astype(np.float32).ravel())
    me.update()


def normals(me):
    a = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("normal", a)
    return a.reshape(-1, 3)


def edges(me):
    a = np.empty(len(me.edges) * 2, np.int64)
    me.edges.foreach_get("vertices", a)
    return a.reshape(-1, 2)


def smoothstep(x, a, b):
    t = np.clip((np.asarray(x, np.float64) - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def smooth_field(f, ed, iters, keep=None):
    """Laplacian smoothing of a per-vertex field along the mesh edges; `keep` (mask) stays as it is."""
    f = f.astype(np.float64).copy()
    n = len(f)
    a, b = ed[:, 0], ed[:, 1]
    cnt = np.maximum(np.bincount(a, minlength=n) + np.bincount(b, minlength=n), 1).astype(np.float64)
    base = f.copy()

    def nb_sum(g):
        return np.bincount(a, g[b], minlength=n) + np.bincount(b, g[a], minlength=n)

    for _ in range(iters):
        if f.ndim > 1:
            acc = np.stack([nb_sum(f[:, k]) for k in range(f.shape[1])], 1)
            f = 0.5 * f + 0.5 * acc / cnt[:, None]
        else:
            f = 0.5 * f + 0.5 * nb_sum(f) / cnt
        if keep is not None:
            f[keep] = base[keep]
    return f


# ---------------------------------------------------------------------------------------------- the Tripo source

def source_maps():
    fbm = glob.glob(os.path.join(SRC_DIR, "*.fbm"))[0]
    out = {}
    for key in ("basecolor", "normal", "roughness"):
        out[key] = glob.glob(os.path.join(fbm, "*_%s.jpg" % key))[0]
    return out


def import_tripo():
    fbx = glob.glob(os.path.join(SRC_DIR, "*.fbx"))[0]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == "MESH")
    mw = ob.matrix_world.copy()
    ob.parent = None
    ob.data.transform(mw)
    ob.matrix_world = Matrix.Identity(4)
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o)
    return ob


def vertex_rgb(me, path, size=1024):
    """Each vertex's colour in the Tripo base colour map (sRGB 0..1), the mean over its corners."""
    img = bpy.data.images.load(path, check_existing=True)
    im = img.copy()
    im.scale(size, size)
    px = np.empty(size * size * 4, np.float32)
    im.pixels.foreach_get(px)
    bpy.data.images.remove(im)
    px = px.reshape(size, size, 4)[..., :3]
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    lv = np.empty(len(me.loops), np.int64)
    me.loops.foreach_get("vertex_index", lv)
    ix = np.clip((uv[:, 0] % 1.0) * size, 0, size - 1).astype(np.int64)
    iy = np.clip((uv[:, 1] % 1.0) * size, 0, size - 1).astype(np.int64)
    acc = np.zeros((len(me.vertices), 3))
    cnt = np.zeros(len(me.vertices))
    np.add.at(acc, lv, px[iy, ix])
    np.add.at(cnt, lv, 1)
    return acc / np.maximum(cnt, 1)[:, None]


def thickness(ob, co, nrm, reach=0.8):
    """How far in from each vertex (against its normal) the mesh's other side is - an ear flap is thin, the body not."""
    me = ob.data
    polys = [tuple(p.vertices) for p in me.polygons]
    bvh = BVHTree.FromPolygons([tuple(v) for v in co], polys)
    out = np.full(len(co), reach)
    for i in range(len(co)):
        n = Vector(nrm[i])
        if n.length < 1e-6:
            continue
        hit = bvh.ray_cast(Vector(co[i]) - n * 0.004, -n, reach)
        if hit[0] is not None:
            out[i] = hit[3] + 0.004
    return out


def grow(mask, ed, allowed, rings):
    m = mask.copy()
    for _ in range(rings):
        nb = np.zeros_like(m)
        nb[ed[:, 0]] |= m[ed[:, 1]]
        nb[ed[:, 1]] |= m[ed[:, 0]]
        m = m | (nb & allowed)
    return m


def components(ed, mask):
    """Connected pieces of the vertices in `mask` (edges inside it only): a label per vertex, -1 outside."""
    n = len(mask)
    parent = np.arange(n)

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for a, b in ed[mask[ed[:, 0]] & mask[ed[:, 1]]]:
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[ra] = rb
    lab = np.array([find(i) for i in range(n)])
    lab[~mask] = -1
    return lab


def classes(ob, co, rgb):
    """Per vertex: 'tusk' (cream, the tusks and toenails), 'ear' (the two flaps), 'eye' (dark in the face)."""
    me = ob.data
    ed = edges(me)
    bright = rgb.mean(1)
    cream = (rgb[:, 0] > 0.90) & (rgb[:, 1] > 0.71)   # tusk and toenail ivory (0.95, 0.78, 0.53); the skin (0.85, 0.65, 0.47)
    tusk = cream & (co[:, 2] > 1.4) & (co[:, 2] < 2.85) & (co[:, 1] < -2.6)
    nail = cream & (co[:, 2] < 0.5)
    th = thickness(ob, co, normals(me))
    ax = np.abs(co[:, 0] - BODY_X)
    # The flaps: every piece of thin skin out beside the head, as connected pieces (the thick ear root cuts them off the
    # head), rolled rims included; a piece counts if it holds thin seeds and is big.
    loose = (co[:, 2] > 1.7) & (co[:, 1] < -0.6) & (co[:, 1] > -4.0) & (ax > 0.40) & (th < 0.62) & ~cream
    seeds = loose & (th < 0.28) & (ax > 0.55) & (co[:, 2] > 2.0)
    comp = components(ed, loose)
    ear = np.zeros(len(co), bool)
    for c in np.unique(comp[seeds]):
        m = comp == c
        if m.sum() > 400:
            ear |= m
    # the rolled rim is thick to the ray (it runs along the rim): taken in by growing over it from both faces
    ear = grow(ear, ed, (ax > 0.55) & (co[:, 2] > 1.7) & (co[:, 1] < -0.6) & (co[:, 1] > -4.0) & ~cream, 40)
    eye = (bright < 0.16) & (co[:, 2] > 3.2) & (co[:, 1] < -2.6)
    return {"tusk": tusk, "nail": nail, "ear": ear, "eye": eye, "thick": th}


BODY_X = 0.0   # the body's middle line across (set by prep from the mesh)


# ---------------------------------------------------------------------------------------------- stage: prep

def measure_tail(co, y0=2.45, y1=None, step=0.08):
    """The tail's middle line as it stands in the Tripo model (back from the rump): slice by slice along y."""
    y1 = y1 if y1 is not None else co[:, 1].max() - 0.02
    pts, rads = [], []
    prev = None
    y = y0
    while y < y1:
        m = (np.abs(co[:, 1] - y) < step * 0.5) & (co[:, 2] > 1.6)
        c = co[m]
        if prev is not None and len(c):
            d = np.hypot(c[:, 0] - prev[0], c[:, 2] - prev[1])
            c = c[d < 0.7]
        if len(c) < 4:
            y += step
            continue
        cx = 0.5 * (c[:, 0].min() + c[:, 0].max())
        cz = 0.5 * (c[:, 2].min() + c[:, 2].max())
        pts.append((cx, y, cz))
        rads.append(0.5 * max(np.ptp(c[:, 0]), np.ptp(c[:, 2])))
        prev = (cx, cz)
        y += step
    return np.array(pts), np.array(rads)


def polyline_param(pts):
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    return np.concatenate([[0.0], np.cumsum(seg)])


def project_polyline(co, pts):
    """For each point: the arc parameter of its nearest point on the polyline (extended linearly past both ends) and the
    distance to it."""
    s_at = polyline_param(pts)
    best_d = np.full(len(co), np.inf)
    best_s = np.zeros(len(co))
    n = len(pts) - 1
    for i in range(n):
        a, b = pts[i], pts[i + 1]
        ab = b - a
        L2 = max(ab.dot(ab), 1e-12)
        t = (co - a) @ ab / L2
        lo = -np.inf if i == 0 else 0.0
        hi = np.inf if i == n - 1 else 1.0
        t = np.clip(t, lo, hi)
        p = a + np.outer(t, ab)
        d = np.linalg.norm(co - p, axis=1)
        better = d < best_d
        best_d[better] = d[better]
        best_s[better] = s_at[i] + t[better] * math.sqrt(L2)
    return best_s, best_d


def resample(pts, n):
    """n+1 points evenly along the polyline."""
    s = polyline_param(pts)
    out = []
    for k in range(n + 1):
        u = s[-1] * k / n
        i = min(np.searchsorted(s, u, side="right") - 1, len(pts) - 2)
        t = (u - s[i]) / max(s[i + 1] - s[i], 1e-9)
        out.append(pts[i] + t * (pts[i + 1] - pts[i]))
    return np.array(out)


def chain_weights(s, joints_s):
    """Tent weights over a chain: bone k spans [joints_s[k], joints_s[k+1]], full at its middle, shared with the next
    bone toward the joint between them. Returns (n_verts, n_bones)."""
    mids = 0.5 * (np.asarray(joints_s[:-1]) + np.asarray(joints_s[1:]))
    nb = len(mids)
    w = np.zeros((len(s), nb))
    for k in range(nb):
        left = mids[k - 1] if k > 0 else -np.inf
        right = mids[k + 1] if k < nb - 1 else np.inf
        up = np.ones(len(s)) if k == 0 else np.clip((s - left) / (mids[k] - left), 0, 1)
        down = np.ones(len(s)) if k == nb - 1 else np.clip((right - s) / (right - mids[k]), 0, 1)
        w[:, k] = np.where(s < mids[k], up, down)
    tot = w.sum(1, keepdims=True)
    return w / np.maximum(tot, 1e-9)


def bend_chain(co, pts, new_pts, sel, root_blend):
    """Moves the vertices `sel` of a chain whose middle line was `pts` so that it runs along `new_pts` (the same segment
    lengths): each vertex keeps its offset from the line in the frame of its segment; the frames turn smoothly at the
    joints (slerp over the tent weights); near the root the move fades in over root_blend (arc metres)."""
    s, _ = project_polyline(co[sel], pts)
    js = polyline_param(pts)
    w = chain_weights(s, js)
    rots = []
    for i in range(len(pts) - 1):
        q = Vector(pts[i + 1] - pts[i]).rotation_difference(Vector(new_pts[i + 1] - new_pts[i]))
        rots.append(np.array(q.to_matrix()))
    out = co.copy()
    sub = co[sel]
    res = np.zeros_like(sub)
    for i in range(len(rots)):
        moved = (sub - pts[i]) @ rots[i].T + new_pts[i]
        res += w[:, i:i + 1] * moved
    k = smoothstep(s, 0.0, root_blend)[:, None]
    out[sel] = (1 - k) * sub + k * res
    return out


def stage_prep():
    global BODY_X
    t0 = time.time()
    fresh()
    ob = import_tripo()
    ob.name = "elephant hi"
    me = ob.data
    co = coords(me)
    s = H / co[:, 2].max()
    feet = co[co[:, 2] < 0.03 * co[:, 2].max()]
    x0 = 0.5 * (feet[:, 0].min() + feet[:, 0].max())
    y0 = 0.5 * (feet[:, 1].min() + feet[:, 1].max())
    co = (co - np.array([x0, y0, 0.0])) * s
    log("scale %.4f, feet middle (%.4f, %.4f) tripo" % (s, x0, y0))
    BODY_X = float(np.median(co[(np.abs(co[:, 1]) < 0.6) & (co[:, 2] > 2.8), 0]))
    rgb = vertex_rgb(me, source_maps()["basecolor"])
    set_coords(me, co)
    cl = classes(ob, co, rgb)

    # --- the head turned back. Its turn is read off the two tusks (set in the skull as a pair): the line between their
    # roots (where they leave the lip) and the line between their tips, each square to the head when it looks ahead.
    # (A mirror-plane fit of the face missed by 0.24 m on average - the eyes look aside and the mouth smiles on one side.)
    tk = np.where(cl["tusk"])[0]
    side = co[tk, 0] > np.median(co[tk, 0])
    pair = []
    for part in (tk[side], tk[~side]):
        top = part[co[part, 2] > co[part, 2].max() - 0.12]
        root = co[top].mean(0)
        tip = co[part[co[part, 2] < co[part, 2].min() + 0.04]].mean(0)
        pair.append((root, tip))
        log("  tusk: root %s, tip %s" % (np.round(root, 2), np.round(tip, 2)))
    (root_l, tip_l), (root_r, tip_r) = pair
    yaw_root = math.degrees(math.atan2(*(root_l - root_r)[[1, 0]]))
    yaw_tusk = math.degrees(math.atan2(*(tip_l - tip_r)[[1, 0]]))
    yaw = 0.5 * (yaw_root + yaw_tusk)
    yaw_eye = None
    log("head: tusk roots' line turned %.1f deg, tips' line %.1f deg -> %.1f" % (yaw_root, yaw_tusk, yaw))
    pivot = np.array([BODY_X, -2.10, 0.0])
    ang = -math.radians(yaw)
    rel = 0.5 * (root_l + root_r) - pivot
    xr = rel[0] * math.cos(ang) - rel[1] * math.sin(ang)
    dx = BODY_X - (pivot[0] + xr)
    w = np.where(co[:, 1] < -2.55, 1.0, smoothstep(-co[:, 1], 1.85, 2.55) * smoothstep(co[:, 2], 2.15, 2.75))
    w = np.maximum(w, cl["ear"].astype(np.float64))
    ed = edges(me)
    # Held: the face and the outer flaps turn fully, the body behind the neck not at all; the rest (neck, ear roots)
    # is let settle in between, long enough that no seam is left between a flap and its root.
    ax = np.abs(co[:, 0] - BODY_X)
    hold_one = (cl["ear"] & (ax > 1.3)) | (co[:, 1] < -2.7)
    hold_zero = (co[:, 1] > -1.3) & ~cl["ear"] & (ax < 1.6)   # the flaps' far tips reach back past it
    w[hold_zero] = 0.0
    w = smooth_field(w, ed, 160, keep=hold_one | hold_zero)
    a = ang * w
    rx, ry = co[:, 0] - pivot[0], co[:, 1] - pivot[1]
    co2 = co.copy()
    co2[:, 0] = pivot[0] + rx * np.cos(a) - ry * np.sin(a) + dx * w
    co2[:, 1] = pivot[1] + rx * np.sin(a) + ry * np.cos(a)
    log("head turned %.1f deg about (%.2f, %.2f), shifted %.3f m across" % (math.degrees(ang), pivot[0], pivot[1], dx))
    co = co2

    # --- the tail hung down
    pts, rads = measure_tail(co)
    root_y = 1.95
    first = pts[0] - (pts[1] - pts[0]) * ((pts[0][1] - root_y) / max(pts[1][1] - pts[0][1], 1e-6))
    pts = np.vstack([first, pts])
    line = resample(pts, 8)
    seg = np.linalg.norm(np.diff(line, axis=0), axis=1)
    # down-angles (from the horizontal, back) of the eight segments: a short arch out of the rump, then hanging
    downs = [28, 48, 66, 78, 85, 88, 89, 89]
    new = [np.array([BODY_X, line[0][1], line[0][2]])]
    for L, dn in zip(seg, downs):
        r = math.radians(dn)
        new.append(new[-1] + L * np.array([0.0, math.cos(r), -math.sin(r)]))
    new = np.array(new)
    sp, dist = project_polyline(co, line)
    rad_at = np.interp(sp, polyline_param(pts), np.concatenate([[rads[0]], rads]))
    tail = (co[:, 1] > 1.85) & (dist < rad_at + 0.10) & (sp > -0.10)
    co = bend_chain(co, line, new, tail, 0.30)
    log("tail: %d vertices, %.2f m long, its end from (%.2f, %.2f) to (%.2f, %.2f) (y, z)"
        % (tail.sum(), seg.sum(), line[-1][1], line[-1][2], new[-1][1], new[-1][2]))
    set_coords(me, co)
    for p in me.polygons:
        p.use_smooth = True
    info = {"scale": s, "feet_middle_tripo": [x0, y0], "body_x": BODY_X, "head_yaw_deg": yaw,
            "head_yaw_tusks": yaw_tusk, "head_yaw_eyes": yaw_eye, "tail_line_old": line.tolist(),
            "tail_line_new": new.tolist(), "size": (co.max(0) - co.min(0)).tolist(), "min": co.min(0).tolist(),
            "max": co.max(0).tolist(), "tris": tris(me)}
    with open(os.path.join(WORK, "prep.json"), "w") as f:
        json.dump(info, f, indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path("prep"))
    log("prep done in %.0f s: size %s" % (time.time() - t0, np.round(co.max(0) - co.min(0), 2)))


# ---------------------------------------------------------------------------------------------- stage: low

def load_maps():
    out = {}
    for key, path in source_maps().items():
        img = bpy.data.images.load(path, check_existing=True)
        img.colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
        out[key] = img
    return out


def wire(ob, name, imgs):
    """A Principled material on `ob` from images {basecolor, roughness, normal} (metal 0); returns (material, nodes)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    bsdf.inputs["Metallic"].default_value = 0.0
    tex = {}
    for key, socket in (("basecolor", "Base Color"), ("roughness", "Roughness")):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = imgs[key]
        nt.links.new(t.outputs[0], bsdf.inputs[socket])
        tex[key] = t
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = imgs["normal"]
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    tex["normal"] = tn
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    return mat, dict(bsdf=bsdf, out=out, tex=tex)


def trunk_tip(co):
    """The trunk's end: the lowest skin in front of the face."""
    m = (co[:, 1] < -2.9) & (co[:, 2] < 1.6)
    c = co[m]
    low = c[c[:, 2] < c[:, 2].min() + 0.15]
    return low.mean(0)


def keep_group(ob):
    """Where the second decimation pass does not reach: the face (eyes, mouth, tusk roots), the whole trunk (it bends all
    along, and grabs with its end) and the toenails. (The Decimate modifier's group is a mask, not a strength: a vertex out of it is never collapsed.)"""
    co = coords(ob.data)
    tip = trunk_tip(co)
    keep = (co[:, 1] < -2.75) & (co[:, 2] > 2.3) & (co[:, 2] < 4.0) & (np.abs(co[:, 0] - BODY_X) < 0.95)
    keep |= np.linalg.norm(co - tip, axis=1) < 0.45
    keep |= (co[:, 1] < -2.95) & (co[:, 2] < 3.1) & (np.abs(co[:, 0] - BODY_X) < 0.6)   # the trunk bends all along
    keep |= co[:, 2] < 0.5
    g = ob.vertex_groups.new(name="keep")
    g.add(np.where(keep)[0].tolist(), 1.0, "REPLACE")
    return g


def decimate(ob, ratio, group=None):
    d = ob.modifiers.new("lighten", "DECIMATE")
    d.ratio = ratio
    d.use_collapse_triangulate = True
    if group:
        d.vertex_group = group
        d.invert_vertex_group = True
    activate(ob)
    bpy.ops.object.modifier_apply(modifier=d.name)


def loop_uvs(me):
    uv = np.empty(len(me.loops) * 2, np.float64)
    me.uv_layers.active.data.foreach_get("uv", uv)
    return uv.reshape(-1, 2)


def uv_overlaps(me, res=1024):
    """Faces (a mask) whose uv lies over another face's (tu_eagle_v2.uv_overlaps): each triangle's inside (kept off its
    own edges, which its neighbours share) drawn on a res x res grid, every texel owned by the first face drawn there."""
    uv = loop_uvs(me) * res
    tri = uv[np.array([list(p.loop_indices) for p in me.polygons])]
    owner = -np.ones((res, res), np.int64)
    bad = np.zeros(len(tri), bool)
    for f, (a, b, c) in enumerate(tri):
        lo = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0)
        hi = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int), res - 1)
        xs, ys = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        xs, ys = xs.ravel(), ys.ravel()
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12:
            continue
        px, py = xs + 0.5, ys + 0.5
        l1 = ((b[1] - c[1]) * (px - c[0]) + (c[0] - b[0]) * (py - c[1])) / den
        l2 = ((c[1] - a[1]) * (px - c[0]) + (a[0] - c[0]) * (py - c[1])) / den
        inside = (l1 > 0.02) & (l2 > 0.02) & (1.0 - l1 - l2 > 0.02)
        xs, ys = xs[inside], ys[inside]
        hit = owner[ys, xs]
        if (hit >= 0).any():
            bad[f] = True
            bad[np.unique(hit[hit >= 0])] = True
        owner[ys[hit < 0], xs[hit < 0]] = f
    return bad


def fix_uv_overlaps(low):
    """A smart-projected piece can lie over itself where the surface folds away from its projection (a leg's crease: a
    patch of the leg baked the belly's darker colour, PITFALLS 153). The faces that do, with three rings round them, are
    cut out as pieces of their own (seams round them, the projection's own island edges kept as seams) and the whole is
    unwrapped again, until none does."""
    me = low.data
    activate(low)
    for attempt in range(6):
        bad = uv_overlaps(me)
        log("uv: %d faces lying over another" % int(bad.sum()))
        if not bad.any():
            return
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.seams_from_islands()
        bpy.ops.object.mode_set(mode="OBJECT")
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        pairs = np.array([(e.link_faces[0].index, e.link_faces[1].index) for e in bm.edges if len(e.link_faces) == 2])
        cut = bad.copy()
        for _ in range(3):
            g = cut.copy()
            g[pairs[cut[pairs[:, 0]], 1]] = True
            g[pairs[cut[pairs[:, 1]], 0]] = True
            cut = g
        for e in bm.edges:
            if len(e.link_faces) == 2 and cut[e.link_faces[0].index] != cut[e.link_faces[1].index]:
                e.seam = True
        bm.to_mesh(me)
        bm.free()
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.004)
        bpy.ops.uv.average_islands_scale()
        bpy.ops.uv.pack_islands(margin=0.004, rotate=True)
        bpy.ops.object.mode_set(mode="OBJECT")


def make_low(hi):
    """The game mesh: the prepared original decimated in two passes - all of it evenly to FIRST_PASS triangles, then all
    but the face, the trunk's end and the toenails (keep_group) on to about TRIS - smooth, on fresh smart-projected UVs."""
    me = hi.data.copy()
    low = bpy.data.objects.new(NAME, me)
    me.name = NAME
    bpy.context.scene.collection.objects.link(low)
    activate(low)
    before = tris(me)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0004 * H)
    bpy.ops.object.mode_set(mode="OBJECT")
    for g in list(low.vertex_groups):
        low.vertex_groups.remove(g)
    decimate(low, FIRST_PASS / before)
    first = tris(me)
    g = keep_group(low)
    # the second pass's ratio found by halving (each try on a copy)
    lo, hi_r = 0.05, 1.0
    best = None
    for _ in range(9):
        r = 0.5 * (lo + hi_r)
        t = low.copy()
        t.data = me.copy()
        bpy.context.scene.collection.objects.link(t)
        decimate(t, r, "keep")
        n = tris(t.data)
        m = t.data
        bpy.data.objects.remove(t)
        bpy.data.meshes.remove(m)
        if best is None or abs(n - TRIS) < abs(best[1] - TRIS):
            best = (r, n)
        if abs(n - TRIS) < 0.015 * TRIS:
            break
        if n > TRIS:
            hi_r = r
        else:
            lo = r
    decimate(low, best[0], "keep")
    low.vertex_groups.remove(low.vertex_groups["keep"])
    log("lightened: %d -> %d (even) -> %d triangles (second pass ratio %.3f), %d vertices"
        % (before, first, tris(me), best[0], len(me.vertices)))
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004, area_weight=0.0, correct_aspect=True,
                             scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    fix_uv_overlaps(low)
    for p in me.polygons:
        p.use_smooth = True
    low.data.materials.clear()
    return low, before


def bake_cage(hi, low):
    """The low mesh blown out just past the original at every vertex: where the decimation cut a curve (a leg's big flat
    faces sit inside the round original by a few cm) a fixed extrusion left the ray starting inside, and it baked the
    leg's far side (a dark patch); a long one reached from the tusks across to the trunk. Each vertex moves out along its
    normal by how far the original lies outside it (0 if inside), plus CAGE_PAD, the most of it and its ring."""
    co = coords(hi.data)
    bvh = BVHTree.FromPolygons([tuple(v) for v in co], [tuple(p.vertices) for p in hi.data.polygons])
    lco = coords(low.data)
    nrm = normals(low.data)
    out = np.zeros(len(lco))
    for i in range(len(lco)):
        hit = bvh.find_nearest(Vector(lco[i]), 0.5)
        if hit[0] is not None:
            out[i] = max(0.0, (np.array(hit[0]) - lco[i]) @ nrm[i])
    ed = edges(low.data)
    ring = out.copy()
    np.maximum.at(ring, ed[:, 0], out[ed[:, 1]])
    np.maximum.at(ring, ed[:, 1], out[ed[:, 0]])
    off = ring + CAGE_PAD
    cage = bpy.data.objects.new(NAME + " cage", low.data.copy())
    bpy.context.scene.collection.objects.link(cage)
    set_coords(cage.data, lco + nrm * off[:, None])
    log("bake cage: out by %.3f m on average, %.3f at most" % (off.mean(), off.max()))
    return cage


def bake_maps(hi, low):
    """The Tripo maps onto the low mesh's fresh UVs (Cycles CPU, selected to active): albedo and roughness through an
    emission shader, the normal in tangent space with the original's normal map in it. Writes
    textures/RM_Elephant_{Albedo, Normal, Roughness}.png and wires the low mesh with them (material "RM_Elephant")."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = BAKE_SAMPLES
    bk = sc.render.bake
    bk.use_selected_to_active = True
    cage = bake_cage(hi, low)
    bk.use_cage = True
    bk.cage_object = cage
    bk.cage_extrusion = 0.0
    bk.max_ray_distance = 0.0
    bk.margin = 16
    try:
        bk.margin_type = "EXTEND"
    except (TypeError, AttributeError):
        pass
    bk.use_clear = True
    _, hn = wire(hi, "hi elephant", load_maps())
    hnt = hi.data.materials[0].node_tree
    emit = hnt.nodes.new("ShaderNodeEmission")
    lmat = bpy.data.materials.new("bake target")
    lmat.use_nodes = True
    target = lmat.node_tree.nodes.new("ShaderNodeTexImage")
    lmat.node_tree.nodes.active = target
    low.data.materials.clear()
    low.data.materials.append(lmat)
    baked = {}
    for key, size, cs in (("basecolor", TEX, "sRGB"), ("roughness", TEX_R, "Non-Color"), ("normal", TEX, "Non-Color")):
        t0 = time.time()
        img = bpy.data.images.new("%s %s" % (PREFIX, key), size, size, alpha=False)
        img.colorspace_settings.name = cs
        target.image = img
        for l in list(hnt.links):
            if l.to_node == hn["out"]:
                hnt.links.remove(l)
        if key == "normal":
            hnt.links.new(hn["bsdf"].outputs[0], hn["out"].inputs["Surface"])
        else:
            hnt.links.new(hn["tex"][key].outputs[0], emit.inputs["Color"])
            hnt.links.new(emit.outputs[0], hn["out"].inputs["Surface"])
        activate(low, hi)
        bpy.ops.object.bake(type="NORMAL" if key == "normal" else "EMIT", normal_space="TANGENT")
        baked[key] = img
        log("baked %s %d in %.0f s" % (key, size, time.time() - t0))
    for key, kind in (("basecolor", "Albedo"), ("normal", "Normal"), ("roughness", "Roughness")):
        img = baked[key]
        img.filepath_raw = os.path.join(TEXDIR, "%s_%s.png" % (PREFIX, kind))
        img.file_format = "PNG"
        img.save()
        img.pack()
    wire(low, PREFIX, baked)
    bpy.data.materials.remove(lmat)
    m = cage.data
    bpy.data.objects.remove(cage)
    bpy.data.meshes.remove(m)
    for l in list(hnt.links):
        if l.to_node == hn["out"]:
            hnt.links.remove(l)
    hnt.links.new(hn["bsdf"].outputs[0], hn["out"].inputs["Surface"])


# ---------------------------------------------------------------------------------------------- stills helpers

def still_setup(width=800, height=800, lens=50):
    """White ground for the camera, a key and a fill sun (pg_kit.still_setup's light); returns (scene, camera)."""
    sc = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = width, height
    sc.render.film_transparent = False
    w = sc.world or bpy.data.worlds.new("white")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    bg.inputs[1].default_value = 0.9
    if not any(n.type == "LIGHT_PATH" for n in nt.nodes):
        lp = nt.nodes.new("ShaderNodeLightPath")
        mix = nt.nodes.new("ShaderNodeMixRGB")
        mix.inputs[1].default_value = (0.75, 0.7, 0.62, 1)
        mix.inputs[2].default_value = (1, 1, 1, 1)
        nt.links.new(lp.outputs["Is Camera Ray"], mix.inputs[0])
        nt.links.new(mix.outputs["Color"], bg.inputs[0])
    for name, rot, e in (("key", (math.radians(50), 0, math.radians(-35)), 3.0),
                         ("fill", (math.radians(65), 0, math.radians(150)), 1.0)):
        if name not in bpy.data.objects:
            l = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
            l.data.energy = e
            l.rotation_euler = rot
            sc.collection.objects.link(l)
    cam = bpy.data.objects.get("still cam") or bpy.data.objects.new("still cam", bpy.data.cameras.new("still cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam.data.lens = lens
    cam.data.clip_end = 500
    sc.camera = cam
    return sc, cam


def aim(cam, target, yaw_deg, pitch_deg, dist):
    """Camera `dist` from target; yaw 0 = from the front (-y), positive = from the animal's left (+x); pitch up."""
    a, p = math.radians(yaw_deg), math.radians(pitch_deg)
    d = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def render_to(path):
    sc = bpy.context.scene
    sc.render.filepath = path
    sc.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)


def read_png(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)


def write_png(arr, path):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.pixels.foreach_set(arr.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def side_by_side(paths, out, gap=8):
    arrs = [read_png(p) for p in paths]
    h = max(a.shape[0] for a in arrs)
    parts = []
    for i, a in enumerate(arrs):
        if i:
            parts.append(np.ones((h, gap, 4), np.float32) * np.array([0.55, 0.55, 0.55, 1.0], np.float32))
        parts.append(a)
    write_png(np.concatenate(parts, axis=1), out)
    for p in paths:
        try:
            os.remove(p)
        except OSError:
            pass


def show_only(*obs):
    for o in bpy.context.scene.objects:
        if o.type in ("MESH", "ARMATURE"):
            o.hide_render = o not in obs


def stage_low():
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=blend_path("prep"))
    global BODY_X
    with open(os.path.join(WORK, "prep.json")) as f:
        BODY_X = json.load(f)["body_x"]
    hi = bpy.data.objects["elephant hi"]
    low, before = make_low(hi)
    bake_maps(hi, low)
    # before | after at the dense places, the same camera
    sc, cam = still_setup(700, 700, 50)
    co = coords(hi.data)
    tip = trunk_tip(co)
    views = [("face", (BODY_X, -3.0, 3.2), -30, 8, 4.2), ("trunk_tip", tuple(tip + np.array([0, 0, 0.25])), -60, 15, 2.2),
             ("front_foot", (0.85, -1.6, 0.45), -40, 12, 2.6), ("ear", (2.0, -2.3, 3.2), 70, 10, 4.2),
             ("whole", (BODY_X, -0.3, 2.2), -40, 12, 16.0)]
    for name, tgt, yaw, pitch, dist in views:
        aim(cam, tgt, yaw, pitch, dist)
        parts = []
        for ob, tag in ((hi, "before"), (low, "after")):
            show_only(ob)
            p = os.path.join(WORK, "lighten_%s_%s.png" % (name, tag))
            render_to(p)
            parts.append(p)
        side_by_side(parts, os.path.join(STILLS, "elephant_lighten_%s.png" % name))
    bpy.data.objects.remove(hi)
    for l in [o for o in bpy.data.objects if o.type in ("LIGHT", "CAMERA")]:
        bpy.data.objects.remove(l)
    info = {"tris_before": before, "tris_after": tris(low.data), "verts_after": len(low.data.vertices),
            "first_pass": FIRST_PASS}
    with open(os.path.join(WORK, "low.json"), "w") as f:
        json.dump(info, f, indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path("low"))
    log("low done in %.0f s" % (time.time() - t0))


# ---------------------------------------------------------------------------------------------- stage: rig

FRONT_LEG = ("upperarm", "forearm", "hand")
HIND_LEG = ("thigh", "shin", "foot")
TRUNK_TOP = 3.25     # where the trunk's middle line starts in the face (between the eyes and the tusk roots)
TIP_LEN = 0.32       # trunk_tip: the grasping end
TAIL_FROM = 0.35     # tail_01 starts this far (arc metres) along the hung tail's line, at the rump's skin
PALETTE = [tuple(__import__("colorsys").hsv_to_rgb((k * 0.618034) % 1.0, 0.75 if k % 2 else 0.55, 0.95 if k % 3 else 0.75))
           for k in range(48)]


def load_hi():
    with bpy.data.libraries.load(blend_path("prep")) as (src, dst):
        dst.objects = ["elephant hi"]
    hi = dst.objects[0]
    bpy.context.scene.collection.objects.link(hi)
    return hi


def kd_of(pts):
    kd = KDTree(len(pts))
    for i, p in enumerate(pts):
        kd.insert(Vector(p), i)
    kd.balance()
    return kd


def measure(hi):
    """Joint places read off the prepared 100k mesh (metres, the animal's frame)."""
    co = coords(hi.data)
    J = {}
    # each leg: its column's middle at the shin (z 0.35 - 0.95; the belly is at 1.25) and its sole's front and back
    for fore, key in ((True, "front"), (False, "hind")):
        for side, sgn in (("l", 1.0), ("r", -1.0)):
            q = ((co[:, 1] < 0) if fore else (co[:, 1] > 0)) & ((co[:, 0] - BODY_X) * sgn > 0.15) & (np.abs(co[:, 1]) < 2.6)
            xs, ys = [], []
            for z in (0.35, 0.55, 0.75, 0.95):
                c = co[q & (np.abs(co[:, 2] - z) < 0.03)]
                xs.append(0.5 * (c[:, 0].min() + c[:, 0].max()))
                ys.append(0.5 * (c[:, 1].min() + c[:, 1].max()))
            sole = co[q & (co[:, 2] < 0.10)]
            J[key + "_" + side] = dict(x=float(np.mean(xs)), y=float(np.mean(ys)), toe=float(sole[:, 1].min()),
                                        heel=float(sole[:, 1].max()))
    # the trunk's middle line: slices up from its end while it hangs free (to z 1.9), then up the face with its front
    # half the trunk's depth behind the face's front
    tip = trunk_tip(co)
    pts, rads = [tip], [None]
    prev = tip[:2]
    c = None
    for z in np.arange(tip[2] + 0.15, 1.95, 0.1):
        m = (np.abs(co[:, 2] - z) < 0.03) & (co[:, 1] < -2.9)
        cc = co[m]
        cc = cc[np.hypot(cc[:, 0] - prev[0], cc[:, 1] - prev[1]) < 0.55]
        if len(cc) < 6:
            continue
        c = cc
        cx, cy = 0.5 * (c[:, 0].min() + c[:, 0].max()), 0.5 * (c[:, 1].min() + c[:, 1].max())
        pts.append(np.array([cx, cy, z]))
        rads.append(0.25 * (np.ptp(c[:, 0]) + np.ptp(c[:, 1])))
        prev = (cx, cy)
    half = 0.5 * np.ptp(c[:, 1])
    for z in np.arange(2.1, TRUNK_TOP + 0.01, 0.15):
        m = (np.abs(co[:, 2] - z) < 0.03) & (np.abs(co[:, 0] - BODY_X) < 0.25) & (co[:, 1] < -2.6)
        pts.append(np.array([BODY_X, co[m, 1].min() + half, z]))
        rads.append(half)
    rads[0] = rads[1]
    pts, rads = np.array(pts[::-1]), np.array(rads[::-1])   # from the base down to the end
    J["trunk_line"], J["trunk_rad"] = pts, rads
    return J


def ear_flaps(hi, co, cl):
    """The two ear flaps for the weights (the prep's wider class let them reach onto the cheeks): beside the head, the
    thin skin (thin to a ray through it) and the rolled rims right next to it out from the head (thick to the ray, which
    runs along them); on each side only the biggest connected piece."""
    ed = edges(hi.data)
    th = cl["thick"]
    cream = cl["tusk"] | cl["nail"]
    ax = np.abs(co[:, 0] - BODY_X)
    C = (ax > 0.62) & (co[:, 2] > 1.85) & (co[:, 1] < -1.75) & (co[:, 1] > -3.3) & ~cream & ~cl["eye"]
    thin = C & (th < 0.75)          # a ray through the head or the body runs out (0.8) first
    kd = kd_of(co[thin])
    ci = np.where(C & ~thin)[0]
    dist = np.array([kd.find(Vector(co[i]))[2] for i in ci])
    rim = np.zeros(len(co), bool)
    rim[ci[(dist < 0.15) & (ax[ci] > 0.95)]] = True
    rim[ci[(dist < 0.30) & (ax[ci] > 0.95) & (co[ci, 2] > 3.3)]] = True     # the thick rolled top edges
    ear = thin | rim
    ear = grow(ear, ed, C & (ax > 0.95), 3)
    comp = components(ed, ear)
    keep = np.zeros(len(co), bool)
    for sgn in (1.0, -1.0):
        m = ear & ((co[:, 0] - BODY_X) * sgn > 0)
        labels, counts = np.unique(comp[m], return_counts=True)
        keep |= comp == labels[np.argmax(counts)]
    return keep


def tusk_axes(co, tusk):
    """Each tusk's axis (root in the lip, tip) and its radius at both ends, from the ivory-coloured vertices."""
    tk = np.where(tusk)[0]
    side = co[tk, 0] > BODY_X
    out = []
    for part in (tk[side], tk[~side]):
        p = co[part]
        root = p[p[:, 2] > p[:, 2].max() - 0.12].mean(0)
        tip = p[p[:, 2] < p[:, 2].min() + 0.04].mean(0)
        u = tip - root
        t = (p - root) @ u / u.dot(u)
        d = np.linalg.norm(p - (root + np.outer(t, u)), axis=1)
        out.append((root, tip, float(np.percentile(d[t < 0.3], 95)), float(np.percentile(d[t > 0.7], 95))))
    return out


def tusk_mask(co, axes, extra=0.035):
    """The tusks by their shape, a little of the lip round their roots with them."""
    m = np.zeros(len(co), bool)
    for root, tip, r0, r1 in axes:
        u = tip - root
        t = (co - root) @ u / u.dot(u)
        tc = np.clip(t, 0.0, 1.0)
        d = np.linalg.norm(co - (root + np.outer(tc, u)), axis=1)
        r = r0 + (r1 - r0) * tc
        m |= (d < r + extra) & (t > -0.35) & (t < 1.08)
    return m


def ear_ends(co, ear):
    out = {}
    for side, sgn in (("l", 1.0), ("r", -1.0)):
        m = ear & ((co[:, 0] - BODY_X) * sgn > 0)
        p = co[m]
        ax = (p[:, 0] - BODY_X) * sgn
        root = p[ax <= np.percentile(ax, 6)].mean(0)
        tip = p[ax >= np.percentile(ax, 94)].mean(0)
        out[side] = (root, tip)
    return out


def chain_points(line, n, first=0.0, last_len=None, shrink=0.9):
    """n+1 joints along the polyline from arc `first` to its end; each bone `shrink` times the one before; with
    last_len the last bone has that length and the n-1 before it share the rest."""
    s_at = polyline_param(line)
    L = s_at[-1]
    if last_len:
        body = L - last_len - first
        ls = np.array([shrink ** k for k in range(n - 1)])
        cuts = first + np.concatenate([[0.0], np.cumsum(ls / ls.sum() * body), [body + last_len]])
    else:
        ls = np.array([shrink ** k for k in range(n)])
        cuts = first + np.concatenate([[0.0], np.cumsum(ls / ls.sum() * (L - first))])

    def at(u):
        i = min(np.searchsorted(s_at, u, side="right") - 1, len(line) - 2)
        t = (u - s_at[i]) / max(s_at[i + 1] - s_at[i], 1e-9)
        return line[i] + t * (line[i + 1] - line[i])

    return np.array([at(u) for u in cuts]), cuts


def bone_specs(J, ears, tail_line):
    """(name, parent, head, tail, deform, roll reference) in order; roll reference = the world direction the bone's x
    leans to: +X (the animal's left: bending is a turn about the bone's x) for all but the ears (up, down: a turn about
    it swings the flap forward and back)."""
    BX = BODY_X
    V = lambda x, y, z: Vector((x, y, z))
    X, Z = Vector((1, 0, 0)), Vector((0, 0, 1))
    out = [("root", None, V(BX, 0, 0), V(BX, -1.0, 0), True, X),
           ("hips", "root", V(BX, 0.55, 2.95), V(BX, 1.85, 2.85), True, X)]
    spine = [V(BX, 0.55, 2.95), V(BX, -0.35, 3.0), V(BX, -1.15, 3.05), V(BX, -1.8, 3.15)]
    parent = "hips"
    for i in range(3):
        out.append(("spine_%02d" % (i + 1), parent, spine[i], spine[i + 1], True, X))
        parent = "spine_%02d" % (i + 1)
    out += [("neck_01", "spine_03", V(BX, -1.8, 3.15), V(BX, -2.4, 3.3), True, X),
            ("head", "neck_01", V(BX, -2.4, 3.3), V(BX, -3.0, 4.2), True, X),
            ("jaw", "head", V(BX, -2.62, 2.98), V(BX, -3.18, 2.42), True, X)]
    tj, _ = chain_points(J["trunk_line"], TRUNK_BONES + 1, last_len=TIP_LEN, shrink=0.93)
    parent = "head"
    for i in range(TRUNK_BONES + 1):
        name = "trunk_%02d" % (i + 1) if i < TRUNK_BONES else "trunk_tip"
        out.append((name, parent, Vector(tj[i]), Vector(tj[i + 1]), True, X))
        parent = name
    for side, ref in (("l", Z), ("r", -Z)):
        root, tip = ears[side]
        mid = 0.5 * (root + tip)
        out += [("ear_01_" + side, "head", Vector(root), Vector(mid), True, ref),
                ("ear_02_" + side, "ear_01_" + side, Vector(mid), Vector(tip), True, ref)]
    tl, _ = chain_points(tail_line, TAIL_BONES, first=TAIL_FROM, shrink=0.92)
    parent = "hips"
    for i in range(TAIL_BONES):
        out.append(("tail_%02d" % (i + 1), parent, Vector(tl[i]), Vector(tl[i + 1]), True, X))
        parent = "tail_%02d" % (i + 1)
    for side in ("l", "r"):
        f, h = J["front_" + side], J["hind_" + side]
        x = f["x"]
        sh = V(x, -1.6, 2.55)
        el = V(x, f["y"] + 0.14, 1.45)          # the elbow behind the shoulder-wrist line (a column leg, a little)
        wr = V(x, f["y"], 0.5)
        ht = V(x, f["toe"] + 0.15, 0.04)
        out += [("shoulder_" + side, "spine_03", V(BX + 0.55 * (x - BX), -1.05, 3.6), sh, True, X),
                ("upperarm_" + side, "shoulder_" + side, sh, el, True, X),
                ("forearm_" + side, "upperarm_" + side, el, wr, True, X),
                ("hand_" + side, "forearm_" + side, wr, ht, True, X),
                ("ik_hand_" + side, "root", wr, ht, False, X),
                ("pole_arm_" + side, "root", el + V(0, 1.4, 0), el + V(0, 1.4, 0.3), False, X)]
        x = h["x"]
        hp = V(x, 1.6, 2.85)
        kn = V(x, h["y"] - 0.2, 1.4)            # the knee in front of the hip-ankle line
        an = V(x, h["y"] + 0.05, 0.5)
        ft = V(x, h["toe"] + 0.15, 0.04)
        out += [("thigh_" + side, "hips", hp, kn, True, X),
                ("shin_" + side, "thigh_" + side, kn, an, True, X),
                ("foot_" + side, "shin_" + side, an, ft, True, X),
                ("ik_foot_" + side, "root", an, ft, False, X),
                ("pole_leg_" + side, "root", kn + V(0, -1.4, 0), kn + V(0, -1.4, 0.3), False, X)]
    return out


def build_rig(specs):
    arm = bpy.data.armatures.new("Elephant rig")
    rig = bpy.data.objects.new("Armature", arm)
    bpy.context.scene.collection.objects.link(rig)
    activate(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, h, t, deform, ref in specs:
        eb = arm.edit_bones.new(name)
        eb.head, eb.tail = h, t
        y = (t - h).normalized()
        x = (ref - y * ref.dot(y)).normalized()
        eb.align_roll(x.cross(y))
        eb.use_deform = deform
        if parent:
            eb.parent = arm.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    # the leg IK: two bones to the wrist / ankle, the hand / foot keeping its IK bone's turn (flat on the ground)
    for side in ("l", "r"):
        for mid, end, tgt, pole in (("forearm", "hand", "ik_hand", "pole_arm"), ("shin", "foot", "ik_foot", "pole_leg")):
            pb = rig.pose.bones["%s_%s" % (mid, side)]
            c = pb.constraints.new("IK")
            c.name = "leg IK"
            c.target, c.subtarget = rig, "%s_%s" % (tgt, side)
            c.pole_target, c.pole_subtarget = rig, "%s_%s" % (pole, side)
            c.chain_count = 2
            c.pole_angle = best_pole_angle(rig, pb, c)
            cr = rig.pose.bones["%s_%s" % (end, side)].constraints.new("COPY_ROTATION")
            cr.target, cr.subtarget = rig, "%s_%s" % (tgt, side)
    return rig


def best_pole_angle(rig, pb, c):
    """The pole angle that leaves the chain where it was built (the targets at rest): tried, not worked out."""
    best = (1e9, 0.0)
    for deg in range(-180, 180, 5):
        c.pole_angle = math.radians(deg)
        upd()
        err = (rig.matrix_world @ pb.head - rig.matrix_world @ rig.data.bones[pb.name].head_local).length
        err += (pb.tail - rig.data.bones[pb.name].tail_local).length
        if err < best[0]:
            best = (err, math.radians(deg))
    c.pole_angle = best[1]
    upd()
    log("  %s pole angle %.0f deg (rest miss %.4f m)" % (pb.name, math.degrees(best[1]), best[0]))
    return best[1]


def read_weights(ob, names):
    W = np.zeros((len(ob.data.vertices), len(names)))
    gi = {g.index: names.index(g.name) for g in ob.vertex_groups if g.name in names}
    for v in ob.data.vertices:
        for g in v.groups:
            if g.group in gi:
                W[v.index, gi[g.group]] = g.weight
    return W


def write_weights(ob, names, W):
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    groups = [ob.vertex_groups.new(name=n) for n in names]
    for j, g in enumerate(groups):
        idx = np.where(W[:, j] > 1e-4)[0]
        for i in idx:
            g.add([int(i)], float(W[i, j]), "REPLACE")


def move_to(W, cols, into, rows=None):
    """The weight of bones `cols` (in `rows`, default all) given to bone `into`."""
    rows = np.arange(len(W)) if rows is None else rows
    sub = W[np.ix_(rows, cols)].sum(1)
    W[np.ix_(rows, cols)] = 0.0
    W[rows, into] += sub


def limit_normalize(W, n=4):
    out = np.zeros_like(W)
    top = np.argsort(-W, axis=1)[:, :n]
    r = np.arange(len(W))[:, None]
    out[r, top] = W[r, top]
    s = out.sum(1, keepdims=True)
    return out / np.maximum(s, 1e-9)


def weigh(low, rig, names, J, cls, specs):
    co = coords(low.data)
    ed = edges(low.data)
    col = {n: i for i, n in enumerate(names)}
    # 1. bone heat over the deform bones (root off: it carries the rest, no skin of its own)
    rig.data.bones["root"].use_deform = False
    activate(rig, low)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    rig.data.bones["root"].use_deform = True
    W = read_weights(low, names)
    log("  bone heat: %d vertices got nothing" % int((W.sum(1) < 1e-6).sum()))
    head = col["head"]
    sp = {s[0]: s for s in specs}
    # 1b. the body's share: the spine sits 1.1 m under the back in a 2.9 m barrel, so the heat gave its middle bones
    # almost nothing - what the heat gave the spine family (hips .. neck) is shared out again by tents along the body
    fam = [col[n] for n in ("hips", "spine_01", "spine_02", "spine_03", "neck_01")]
    joints_u = [-sp["hips"][3].y, -sp["spine_01"][2].y, -sp["spine_02"][2].y, -sp["spine_03"][2].y,
                -sp["neck_01"][2].y, -sp["neck_01"][3].y]
    S = W[:, fam].sum(1)
    W[:, fam] = chain_weights(-co[:, 1], joints_u) * S[:, None]
    trunk_cols = [col["trunk_%02d" % (i + 1)] for i in range(TRUNK_BONES)] + [col["trunk_tip"]]
    tail_cols = [col["tail_%02d" % (i + 1)] for i in range(TAIL_BONES)]
    ear_cols = {s: [col["ear_01_" + s], col["ear_02_" + s]] for s in ("l", "r")}
    rigid = cls["tusk"] | cls["eye"]
    # 2. the trunk: even tents along its middle line, coming in from the head over its base
    line = np.array([np.array(sp["trunk_01"][2])] + [np.array(sp[names[c]][3]) for c in trunk_cols])
    s, d = project_polyline(co, line)
    rad = np.interp(s, polyline_param(J["trunk_line"]), J["trunk_rad"])
    trunk = (d < rad + 0.05) & (s > -0.25) & ~rigid & ~cls["ear"] & (co[:, 1] < -2.9)
    others = np.where(~trunk)[0]
    move_to(W, trunk_cols, head, others)
    t_idx = np.where(trunk)[0]
    chain = chain_weights(s[t_idx], polyline_param(line))
    k = smoothstep(s[t_idx], 0.0, 0.45)[:, None]
    base = W[t_idx].copy()
    base[:, trunk_cols] = 0.0
    empty = base.sum(1) < 1e-6
    base[empty, head] = 1.0
    base /= base.sum(1, keepdims=True)
    W[t_idx] = (1 - k) * base
    W[np.ix_(t_idx, trunk_cols)] += k * chain
    # 3. the tail likewise from the hips
    tline = np.array([np.array(sp["tail_01"][2])] + [np.array(sp[names[c]][3]) for c in tail_cols])
    s, d = project_polyline(co, tline)
    tail = (d < 0.42) & (s > -0.25) & (co[:, 1] > 2.2)
    move_to(W, tail_cols, col["hips"], np.where(~tail)[0])
    t_idx = np.where(tail)[0]
    chain = chain_weights(s[t_idx], polyline_param(tline))
    k = smoothstep(s[t_idx], -0.15, 0.15)[:, None]
    base = W[t_idx].copy()
    base[:, tail_cols] = 0.0
    empty = base.sum(1) < 1e-6
    base[empty, col["hips"]] = 1.0
    base /= base.sum(1, keepdims=True)
    W[t_idx] = (1 - k) * base
    W[np.ix_(t_idx, tail_cols)] += k * chain
    # 4. the ears: the flap's own vertices along root -> edge (head at the root, ear_02 on the outer half); nothing else
    # moves with an ear
    for side, sgn in (("l", 1.0), ("r", -1.0)):
        e1, e2 = ear_cols[side]
        flap = cls["ear"] & ((co[:, 0] - BODY_X) * sgn > 0)
        move_to(W, [e1, e2], head, np.where(~flap)[0])
        root, tip = np.array(sp["ear_01_" + side][2]), np.array(sp["ear_02_" + side][3])
        ax = tip - root
        t = (co[flap] - root) @ ax / ax.dot(ax)
        wh = 1.0 - smoothstep(t, -0.05, 0.30)
        w2 = smoothstep(t, 0.40, 0.80)
        w1 = np.clip(1.0 - wh - w2, 0.0, 1.0)
        f_idx = np.where(flap)[0]
        W[f_idx] = 0.0
        W[f_idx, head] = wh
        W[f_idx, e1] = w1
        W[f_idx, e2] = w2
    # 5. the tusks and the eyes stiff on the head
    W[rigid] = 0.0
    W[rigid, head] = 1.0
    # 6. the jaw by hand: the chin and lower lip behind the trunk, under the mouth's corners
    jcol = col["jaw"]
    move_to(W, [jcol], head)
    trunk_k = np.zeros(len(co))
    trunk_k[trunk] = 1.0
    jaw = (smoothstep(-co[:, 1], 2.6, 2.85) * (1.0 - smoothstep(co[:, 2], 2.72, 2.95)) * smoothstep(co[:, 2], 2.05, 2.3)
           * (1.0 - smoothstep(np.abs(co[:, 0] - BODY_X), 0.42, 0.62)) * (co[:, 1] > -3.45))
    jaw *= (1.0 - trunk_k) * ~rigid * ~cls["ear"]
    W *= (1.0 - jaw)[:, None]
    W[:, jcol] += jaw
    # 7. smoothed along the edges (the stiff tusks and eyes kept), at most four bones, normalized
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    W = smooth_field(W, ed, 3, keep=rigid)
    W = limit_normalize(W, 4)
    write_weights(low, names, W)
    share = {n: int((W[:, i] > 0.05).sum()) for i, n in enumerate(names)}
    log("  vertices each bone moves (weight > 0.05):", share)
    bad = [n for n, k in share.items() if k == 0]
    assert not bad, "bones with no vertex of their own (Unity would strip them): %s" % bad
    return W


def part_colours(low, cls, out_prefix):
    """The parts the weights are built on: ear flaps red, tusks (stiff) blue, eyes black, the rest grey."""
    W = np.zeros((len(low.data.vertices), 4))
    W[:, 3] = 1.0
    for k, i in (("ear", 0), ("tusk", 1), ("eye", 2)):
        W[cls[k]] = 0.0
        W[cls[k], i] = 1.0
    weight_colours(low, W, ["ear", "tusk", "eye", "rest"], out_prefix,
                   colours=np.array([(0.9, 0.15, 0.1), (0.15, 0.35, 0.95), (0.05, 0.05, 0.05), (0.7, 0.7, 0.68)]))


def weight_colours(low, W, names, out_prefix, colours=None):
    """The mesh painted by its strongest bone (a palette by bone), side, front and top views."""
    me = low.data
    top = np.argmax(W, 1)
    colr = colours if colours is not None else np.array([PALETTE[i % len(PALETTE)] for i in range(len(names))])
    c = (W[:, :, None] * colr[None]).sum(1)
    c = 0.75 * c + 0.25 * colr[top]
    rgba = np.concatenate([c, np.ones((len(c), 1))], 1).astype(np.float32)
    attr = me.color_attributes.new("bones", "FLOAT_COLOR", "POINT")
    attr.data.foreach_set("color", rgba.ravel())
    sc = bpy.context.scene
    keep = (sc.render.engine, low.data.materials[:])
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "VERTEX"
    me.color_attributes.active_color = attr
    cam = bpy.data.objects.new("wcam", bpy.data.cameras.new("wcam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.resolution_x = sc.render.resolution_y = 900
    for view, yaw, pitch in (("side", 90, 5), ("front", 0, 5), ("q34", -40, 20), ("back", 160, 15)):
        aim(cam, (BODY_X, -0.3, 2.3), yaw, pitch, 15.0)
        render_to(out_prefix + "_" + view + ".png")
    bpy.data.objects.remove(cam)
    me.color_attributes.remove(me.color_attributes["bones"])
    sc.render.engine = keep[0]


def stage_rig():
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=blend_path("low"))
    global BODY_X
    with open(os.path.join(WORK, "prep.json")) as f:
        prep = json.load(f)
    BODY_X = prep["body_x"]
    low = bpy.data.objects[NAME]
    hi = load_hi()
    hco = coords(hi.data)
    cl = classes(hi, hco, vertex_rgb(hi.data, source_maps()["basecolor"]))
    J = measure(hi)
    cl["ear"] = ear_flaps(hi, hco, cl)
    ears = ear_ends(hco, cl["ear"])
    kd = kd_of(hco)
    lco = coords(low.data)
    near = np.array([kd.find(Vector(p))[1] for p in lco])
    cls = {k: cl[k][near] for k in ("ear", "tusk", "eye", "nail")}
    axes = tusk_axes(hco, cl["tusk"])
    cls["tusk"] = tusk_mask(lco, axes)
    log("  tusks: %s; %d low vertices stiff on the head" % ([(np.round(a, 2).tolist(), np.round(b, 2).tolist(),
        round(r0, 2), round(r1, 2)) for a, b, r0, r1 in axes], int(cls["tusk"].sum())))
    m = hi.data
    bpy.data.objects.remove(hi)
    bpy.data.meshes.remove(m)
    for k, v in J.items():
        if isinstance(v, dict):
            log("  %s: x %.2f, y %.2f, sole %.2f .. %.2f" % (k, v["x"], v["y"], v["toe"], v["heel"]))
    log("  trunk: %.2f m along its middle line, %d points; ears %s" % (polyline_param(J["trunk_line"])[-1],
        len(J["trunk_line"]), {s: (np.round(a, 2).tolist(), np.round(b, 2).tolist()) for s, (a, b) in ears.items()}))
    specs = bone_specs(J, ears, np.array(prep["tail_line_new"]))
    rig = build_rig(specs)
    names = [s[0] for s in specs if s[4] and s[0] != "root"]
    W = weigh(low, rig, names, J, cls, specs)
    weight_colours(low, W, names, os.path.join(STILLS, "elephant_weights"))
    part_colours(low, cls, os.path.join(STILLS, "elephant_parts"))
    info = {"bones": [s[0] for s in specs], "deform": [s[0] for s in specs if s[4]],
            "legs": J, "ears": {s: [a.tolist(), b.tolist()] for s, (a, b) in ears.items()}}
    info["legs"] = {k: v for k, v in J.items() if isinstance(v, dict)}
    info["trunk_line"] = J["trunk_line"].tolist()
    with open(os.path.join(WORK, "rig.json"), "w") as f:
        json.dump(info, f, indent=1)
    rig.data.pose_position = "REST"
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_anim_elephant.blend"))
    log("rig done in %.0f s: %d bones (%d deform)" % (time.time() - t0, len(specs), len(info["deform"])))


# ---------------------------------------------------------------------------------------------- stage: stills

def reset_pose(rig):
    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    upd()


def rot(rig, name, x=0.0, y=0.0, z=0.0):
    """A turn in the bone's own axes, degrees: x bends (positive tips the bone toward the animal's back / under), y
    twists, z swings it sideways."""
    pb = rig.pose.bones[name]
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))


def chain(rig, names, xs, zs=None):
    for i, n in enumerate(names):
        rot(rig, n, xs[i], 0.0, zs[i] if zs else 0.0)


def place_ik(rig, name, move=(0.0, 0.0, 0.0), pitch=0.0, world=None):
    """An IK bone to its rest place moved by `move` (armature space) and tipped `pitch` degrees about its own x (toe
    down = positive); `world`: the armature-space matrix to keep instead (a planted foot while the body turns)."""
    pb = rig.pose.bones[name]
    rest = rig.data.bones[name].matrix_local
    if world is not None:
        pb.matrix = world
    else:
        m = Matrix.Translation(Vector(move)) @ rest @ Matrix.Rotation(math.radians(pitch), 4, "X")
        pb.matrix = m
    upd()


TRUNK = ["trunk_%02d" % (i + 1) for i in range(TRUNK_BONES)] + ["trunk_tip"]
TAIL = ["tail_%02d" % (i + 1) for i in range(TAIL_BONES)]


def pose_trunk_up(rig):
    """코를 높이 든 모습: the head up, the trunk curled forward and up over the brow, the mouth a little open."""
    rot(rig, "neck_01", -6)
    rot(rig, "head", -14)
    rot(rig, "jaw", 14)
    chain(rig, TRUNK, [-5, -9, -14, -19, -23, -25, -26, -26, -24, -21, -18])
    rot(rig, "ear_01_l", -12)
    rot(rig, "ear_01_r", -12)


def pose_trunk_grab(rig):
    """코를 내려 바닥에서 감아 쥠: the head down, the trunk reaching forward to the floor, its end curled back round."""
    rot(rig, "spine_03", 4)
    rot(rig, "neck_01", 8)
    rot(rig, "head", 14)
    chain(rig, TRUNK, [-10, -12, -8, -4, 0, 6, 14, 24, 34, 40, 44])


def pose_trunk_toss(rig):
    """코로 든 채 앞으로 내던짐: the head up, the trunk swung out level in front and its end flicked up (the throw)."""
    rot(rig, "neck_01", -4)
    rot(rig, "head", -10)
    rot(rig, "jaw", 8)
    chain(rig, TRUNK, [-5, -8, -11, -13, -13, -12, -11, -10, -12, -16, -22])
    rot(rig, "ear_01_l", -25)
    rot(rig, "ear_01_r", -25)
    chain(rig, TAIL, [6, 4, 4, 4, 4], [0, 8, 10, 10, 10])


def pose_turn_step(rig):
    """몸 돌리며 걷기 한 걸음: the body turned 12 degrees to its left, the left fore and the right hind foot lifted and
    set forward, the other two planted where they stood."""
    keep = {n: rig.pose.bones[n].matrix.copy() for n in ("ik_hand_r", "ik_foot_l")}
    rot(rig, "root", 0, 0, -12)
    upd()
    for n, m in keep.items():
        place_ik(rig, n, world=m)
    rot(rig, "spine_02", 0, 0, -3)
    rot(rig, "spine_03", 0, 0, -4)
    rot(rig, "neck_01", 0, 0, -5)
    rot(rig, "head", 0, 0, -6)
    chain(rig, TRUNK, [4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4], [-3] * 11)
    upd()
    place_ik(rig, "ik_hand_l", move=(0.12, -0.38, 0.30), pitch=32)
    place_ik(rig, "ik_foot_r", move=(0.06, -0.32, 0.26), pitch=26)
    chain(rig, TAIL, [0, 0, 0, 0, 0], [6, 8, 8, 8, 8])


def pose_ears(rig):
    """귀 벌림: both flaps swung forward wide (the elephant facing someone), the outer halves cupped, the tail swished."""
    for s in ("l", "r"):
        rot(rig, "ear_01_" + s, -32)
        rot(rig, "ear_02_" + s, -16)
    rot(rig, "head", -6)
    chain(rig, TRUNK, [-4, -6, -6, -6, -4, -2, 0, 4, 8, 12, 14])
    chain(rig, TAIL, [10, 8, 6, 6, 6], [0, -16, -18, -18, -18])


def pose_ears_folded(rig):
    """귀 접기: the flaps laid back against the neck (the other end of the ear swing)."""
    for s in ("l", "r"):
        rot(rig, "ear_01_" + s, 30)
        rot(rig, "ear_02_" + s, 12)


POSES = [("trunk_up", pose_trunk_up, "head"), ("trunk_grab", pose_trunk_grab, "head_side"),
         ("trunk_toss", pose_trunk_toss, "head"), ("turn_step", pose_turn_step, "body"),
         ("turn_step_side", pose_turn_step, "body_side"),
         ("ears_spread", pose_ears, "front"), ("ears_folded", pose_ears_folded, "front")]
VIEWS = {   # (target, yaw, pitch, close distance); the game distance is 16 m at the same angle
    "head": ((BODY_X, -2.8, 3.0), -50, 12, 8.5),
    "head_side": ((BODY_X, -2.8, 2.2), -80, 8, 8.5),
    "body": ((BODY_X, -0.5, 1.6), -45, 18, 10.0),
    "body_side": ((BODY_X, -0.3, 1.8), 90, 4, 11.0),
    "front": ((BODY_X, -2.2, 3.0), -15, 10, 9.0),
}
GAME_DIST = 16.0


def floor_plane():
    me = bpy.data.meshes.new("floor")
    s = 30.0
    me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
    ob = bpy.data.objects.new("floor", me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.new("floor")
    mat.use_nodes = True
    b = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (0.82, 0.82, 0.8, 1)
    b.inputs["Roughness"].default_value = 0.9
    me.materials.append(mat)
    return ob


def stage_stills():
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "rm_anim_elephant.blend"))
    global BODY_X
    with open(os.path.join(WORK, "prep.json")) as f:
        BODY_X = json.load(f)["body_x"]
    rig = bpy.data.objects["Armature"]
    low = bpy.data.objects[NAME]
    rig.data.pose_position = "POSE"
    sc, cam = still_setup(800, 800, 50)
    floor_plane()
    which = [a for a in ARGS if a not in ("stills",)]
    for name, fn, view in POSES:
        if which and name not in which and not any(w in name for w in which):
            continue
        tgt, yaw, pitch, dist = VIEWS[view]
        tgt = (BODY_X, tgt[1], tgt[2])
        for tag, d in (("close", dist), ("game", GAME_DIST)):
            aim(cam, tgt, yaw, pitch, d)
            parts = []
            for state in ("rest", "pose"):
                reset_pose(rig)
                if state == "pose":
                    fn(rig)
                    upd()
                p = os.path.join(WORK, "bend_%s_%s_%s.png" % (name, tag, state))
                render_to(p)
                parts.append(p)
            side_by_side(parts, os.path.join(STILLS, "elephant_bend_%s_%s.png" % (name, tag)))
        log("  still %s" % name)
    reset_pose(rig)
    rig.data.pose_position = "REST"
    log("stills done in %.0f s" % (time.time() - t0))


# ---------------------------------------------------------------------------------------------- stage: export

def stage_export():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "rm_anim_elephant.blend"))
    rig = bpy.data.objects["Armature"]
    low = bpy.data.objects[NAME]
    reset_pose(rig)
    rig.data.pose_position = "REST"
    for o in bpy.context.scene.objects:
        o.select_set(False)
    rig.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = os.path.join(HERE, NAME + "_rig.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=False, path_mode="STRIP")
    # read back: the bones, the skin, the size
    fresh()
    bpy.ops.import_scene.fbx(filepath=path)
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    me = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    upd()
    co = np.array([me.matrix_world @ v.co for v in me.data.vertices])
    most = max(len(v.groups) for v in me.data.vertices)
    log("exported %s: %d bones %s, mesh %d triangles, %d vertex groups, at most %d bones a vertex, size %s"
        % (os.path.basename(path), len(arm.data.bones), [b.name for b in arm.data.bones][:6] + ["..."],
           tris(me.data), len(me.vertex_groups), most, np.round(co.max(0) - co.min(0), 2)))


if __name__ == "__main__":
    stages = ARGS or ["all"]
    order = ["prep", "low", "rig", "stills", "export"]
    if "all" in stages:
        stages = order
    for st in order:
        if st in stages:
            globals()["stage_" + st]()
