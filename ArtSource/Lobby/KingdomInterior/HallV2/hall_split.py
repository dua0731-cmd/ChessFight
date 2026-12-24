"""From the modelled hall to the game's meshes (R1136). Headless:

    blender -b HALL.blend --factory-startup --python hall_split.py -- READY.blend SAMPLES.npz FULL.blend

 1. pieces lying in one another's planes are drawn apart by a millimetre each (they flicker in a game, and shade
    each other black in a bake);
 2. faces no camera of the lobby can see (from the glide in to the walk to the gate, and in the floor's mirror) go;
 3. every surface gets its place for the baked light: big plain faces in the light maps (UVLight, metres to texels by
    how near the lobby's camera comes), small carved pieces in their corners' colours (UVLight.x < 0);
 4. one mesh a material and part of the hall, named for the code (LobbyStage.Hall*.cs).
FULL.blend: every face, drawn apart as in 1, to stand in the light's way in the bake.
SAMPLES.npz: where the light is to be measured (hall_bake.py), and where each measurement goes (hall_finish.py).
"""
import hashlib
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

T0 = time.time()
READY, SAMPLES, FULL = sys.argv[sys.argv.index("--") + 1:][:3]
CLASSES = ["blocks", "stone", "marble", "carpet", "velvet", "gold", "wood", "window", "lamp", "rose", "vault", "passage", "lead", "trim"]
CLS = {n: i for i, n in enumerate(CLASSES)}
CUTS = (-1.2, -12.5)                                               # the parts of the hall: stairs' end, middle, gate end
WIDE, HIGH = 4096, 2048                                            # the light map
GLASS = ("window", "lamp", "rose", "vault", "passage")
rnd = np.random.default_rng(11)


def say(*a):
    print("%6.1f s " % (time.time() - T0), *a, flush=True)


# ---------------------------------------------------------------- one list of all faces
objs = [o for o in bpy.data.objects if o.type == "MESH" and "cls" in o.data.attributes]
objs.sort(key=lambda o: o.name)
for o in objs:                                                     # long faces cut where the parts of the hall meet
    me = o.data
    if o.location.length > 1e-6:                                   # everything in the hall's own coordinates
        me.transform(o.matrix_basis)
        o.matrix_basis.identity()
        o["origin"] = 1
    n = len(me.vertices)
    co = np.empty(n * 3, np.float32)
    me.vertices.foreach_get("co", co)
    y = co[1::3]
    cuts = [c for c in CUTS if y.min() < c - .05 and y.max() > c + .05]
    if cuts and not o.name.startswith(("GateLeaf", "Vault")):
        bm = bmesh.new()
        bm.from_mesh(me)
        for c in cuts:
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=(0, c, 0), plane_no=(0, 1, 0))
        bm.to_mesh(me)
        bm.free()
        me.update()

V, F_start, F_total, F_vert, F_uv, F_nor, F_cls, F_obj, F_n, T_loop, T_face = [], [], [], [], [], [], [], [], [], [], []
nv = nl = 0
for i, o in enumerate(objs):
    me = o.data
    a = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", a)
    V.append(a.reshape(-1, 3))
    ls, lt, c = (np.empty(len(me.polygons), np.int32) for _ in range(3))
    me.polygons.foreach_get("loop_start", ls)
    me.polygons.foreach_get("loop_total", lt)
    me.attributes["cls"].data.foreach_get("value", c)
    v = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", v)
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers["UVMap"].data.foreach_get("uv", uv)
    no = np.empty(len(me.loops) * 3, np.float32)
    me.corner_normals.foreach_get("vector", no)
    fn = np.empty(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("normal", fn)
    me.calc_loop_triangles()
    tl, tf = np.empty(len(me.loop_triangles) * 3, np.int32), np.empty(len(me.loop_triangles), np.int32)
    me.loop_triangles.foreach_get("loops", tl)
    me.loop_triangles.foreach_get("polygon_index", tf)
    T_loop.append(tl.reshape(-1, 3) + nl)
    T_face.append(tf + sum(len(x) for x in F_total))
    F_start.append(ls + nl)
    F_total.append(lt)
    F_vert.append(v + nv)
    F_uv.append(uv.reshape(-1, 2))
    F_nor.append(no.reshape(-1, 3))
    F_cls.append(c)
    F_obj.append(np.full(len(ls), i, np.int32))
    F_n.append(fn.reshape(-1, 3))
    nv += len(me.vertices)
    nl += len(me.loops)
V = np.concatenate(V).astype(np.float64)
start, total = np.concatenate(F_start), np.concatenate(F_total)
vert, uv0, nor = np.concatenate(F_vert), np.concatenate(F_uv), np.concatenate(F_nor)
cls, obj, fnor = np.concatenate(F_cls), np.concatenate(F_obj), np.concatenate(F_n).astype(np.float64)
tri_loop, tri_face = np.concatenate(T_loop), np.concatenate(T_face)
tri_at = np.searchsorted(tri_face, np.arange(len(start) + 1))        # a face's triangles: tri_loop[tri_at[f]:tri_at[f + 1]]
nf = len(start)
corner_face = np.repeat(np.arange(nf), total)
# the old model carries some thousand corner normals that lie along their face or point away from it: those take the face's own
turned = ((nor * fnor[corner_face]).sum(1) < .2) & (np.linalg.norm(fnor[corner_face], axis=1) > .5)
nor[turned] = fnor[corner_face][turned]
say(int(turned.sum()), "corner normals put right")
NAMES = [o.name for o in objs]


def per_face(values, fn=np.add):
    out = np.zeros((nf,) + values.shape[1:]) if fn is np.add else np.full((nf,) + values.shape[1:], np.inf if fn is np.minimum else -np.inf)
    fn.at(out, corner_face, values)
    return out


centre = per_face(V[vert]) / total[:, None]
# area by Newell's sum
nxt = np.arange(nl) + 1
last = start + total - 1
nxt[last] = start
cr = np.cross(V[vert] - centre[corner_face], V[vert[nxt]] - centre[corner_face])
area = np.linalg.norm(per_face(cr), axis=1) / 2
say(nf, "faces,", len(V), "corners points,", int((total - 2).sum()), "triangles")


def components():
    """Which connected piece each face belongs to (numbers over the whole hall)."""
    par = np.arange(len(V))
    a, b = vert, vert[nxt]
    while True:
        lo = np.minimum(par[a], par[b])
        new = par.copy()
        np.minimum.at(new, par[a], lo)
        np.minimum.at(new, par[b], lo)
        new = np.minimum(new, new[new])
        new = new[new]
        if (new == par).all():
            return np.unique(par[vert[start]], return_inverse=True)[1]
        par = new


comp = components()
say(comp.max() + 1, "pieces")


def polygons():
    return [tuple(vert[s:s + t]) for s, t in zip(start.tolist(), total.tolist())]


# ---------------------------------------------------------------- 1. pieces in one another's planes
def inside_points(f, n):
    """n points inside face f: its middle, then towards the corners."""
    p = V[vert[start[f]:start[f] + total[f]]]
    c = p.mean(0)
    out = [c]
    for i in range(n - 1):
        a = p[i % len(p)]
        b = p[(i + 1) % len(p)]
        out.append(c + (a - c) * (.86 - .22 * (i % 3)) if i % 2 == 0 else c + ((a + b) / 2 - c) * .8)
    return out


polys = polygons()
bvh = BVHTree.FromPolygons([tuple(v) for v in V], polys, epsilon=0.0)
say("tree")
glass = np.isin(cls, [CLS[g] for g in GLASS])
near = {}
for f in np.nonzero((area > 4e-5) & ~glass)[0].tolist():
    nfv = fnor[f]
    k = 3 if area[f] < .02 else 7 if area[f] < .5 else 13
    for p in inside_points(f, k):
        for _, n, g, _ in bvh.find_nearest_range(Vector(p), 3e-4):
            if g != f and comp[g] != comp[f] and n.dot(Vector(nfv)) > .9995:
                near.setdefault(f, set()).add(g)
say(len(near), "faces lie in another piece's plane")
plane = lambda f: (int(comp[f]), *(int(round(v * 50)) for v in fnor[f]), int(round(float(fnor[f] @ centre[f]) * 1000)))
graph = {}
for f, gs in near.items():
    for g in gs:
        a, b = plane(f), plane(g)
        graph.setdefault(a, set()).add(b)
        graph.setdefault(b, set()).add(a)
level = {}
for a in sorted(graph):
    used = {level[b] for b in graph[a] if b in level}
    n = 0
    while n in used:
        n += 1
    level[a] = n
move = np.zeros_like(V)
moved = 0
if graph:
    planes = {}
    want = {a[0] for a in graph}
    for f in np.nonzero(np.isin(comp, list(want)))[0].tolist():
        a = plane(f)
        n = level.get(a, 0)
        if n:
            planes.setdefault((a, n), set()).update(vert[start[f]:start[f] + total[f]].tolist())
            planes.setdefault((a, n, "n"), fnor[f])
    for key, vs in planes.items():
        if len(key) == 2:
            move[list(vs)] -= planes[(key[0], key[1], "n")] * key[1] * .0012
            moved += 1
V += move
say(moved, "planes set back, the deepest by %.1f mm" % (max(level.values(), default=0) * 1.2))
centre = per_face(V[vert]) / total[:, None]
at_v = 0
for o in objs:
    n = len(o.data.vertices)
    o.data.vertices.foreach_set("co", V[at_v:at_v + n].astype(np.float32).ravel())
    o.data.update()
    at_v += n
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=FULL, compress=False, copy=True)

# ---------------------------------------------------------------- 2. what can be seen
bvh = BVHTree.FromPolygons([tuple(v) for v in V], polys, epsilon=0.0)
floorish = np.isin(obj, [i for i, n in enumerate(NAMES) if n.startswith(("Floor", "Runner"))])
up = [i for i in range(nf) if not floorish[i]]
bvh_mirror = BVHTree.FromPolygons([tuple(v) for v in V], [polys[i] for i in up], epsilon=0.0)
eyes = [(-.28, -12.5, 1.72), (-.45, -12.5, 1.66), (.19, -13.1, 1.86), (.47, -13.1, 1.8), (.4, -14.8, 2.25), (0, -15, 2.4)]
r = np.random.default_rng(3)
# the walk to the gate: round the party's right side, then after them (LobbyStage.Hall.cs HallCamera), and air to spare
for t in np.linspace(0, 1, 26):
    party = np.array([-1.0 * (1 - t), -6.3 + (-25 + 6.3) * t, 1.2])
    for lag in (-2.5, 0, 2.5):
        yaw = math.pi * min(1, t / .75 * 1.0) ** 1
        rad = 7 + (5.5 - 7) * min(1, t / .75)
        eyes.append((party[0] + math.sin(yaw) * rad, min(max(party[1] + lag - math.cos(yaw) * rad, -16), -2.5), party[2] + 1.0 + 1.2 * math.sin(yaw)))
eyes += [(r.uniform(-6.5, 6.5), r.uniform(-20, -3), r.uniform(.4, 4.6)) for _ in range(40)]
walked = len(eyes)
# and where the hall was looked at while it was made
eyes += [(3, -3, 2.4), (-3, -3, 2.4), (0, 0, 2.2), (0, 0, 3), (0, -9, 1.7), (0, -15, 2.6), (-3, -14, 1.7)]
eyes += [(r.uniform(-7, 7), r.uniform(-21, 1), r.uniform(.4, 5.5)) for _ in range(30)]
eyes = np.array(eyes)
mirrored = eyes[[0, 2, 4, 5, 12, 24, 36, 48, 60, 72]] * np.array([1, 1, -1])
seen = np.zeros(nf, bool)
keep_all = np.isin(obj, [i for i, n in enumerate(NAMES) if n.startswith(("GateLeaf", "Gate Passage End", "Vault Glass", "Window Glass", "Rose Glass", "Lantern Glass", "Floor", "Runner"))])
passage = np.isin(obj, [i for i, n in enumerate(NAMES) if n.startswith("Gate Passage") and n != "Gate Passage End"])
inward = -centre[:, 0] * fnor[:, 0] + (4 - centre[:, 2]) * fnor[:, 2] + 3 * np.maximum(fnor[:, 1], 0) > .05
seen[keep_all | passage & inward] = True                             # the leaves stand in its way until they open
rays = 0


def ahead(f, p, d, far=45.0, tree=None, names=None):
    """What a ray from a place on face f meets first: the way that face looks, how far off it is (None: nothing). A wall whose
    corners were set back is not flat to a tenth of a millimetre and the ray may start under it: its own face does not count.
    (Starting farther off is no way out: two stones may lie a millimetre apart.)"""
    gone = 0.0
    for _ in range(4):
        at, n, g, k = (tree or bvh).ray_cast(p, d, far - gone)
        if at is None:
            return None, None
        gone += k
        if (names[g] if names else g) != f:
            return n, gone
        p = at + d * 2e-4
    return None, None


def look(tree, places, todo, mirror=False):
    global rays
    for f in todo:
        c, n = centre[f], fnor[f]
        d = places - c
        facing = np.nonzero(d @ n > 1e-4)[0]
        if mirror:                                                 # the way must go through the floor inside the hall
            if c[2] < .03:
                continue
            k = c[2] / (c[2] - places[facing, 2])
            q = c[:2] + d[facing, :2] * k[:, None]
            facing = facing[(np.abs(q[:, 0]) < 9.4) & (q[:, 1] > -25) & (q[:, 1] < 6.5)]
        if not len(facing):
            continue
        pts = [c] if area[f] < .003 else inside_points(f, 3 if area[f] < .05 else 9)
        done = False
        for p in pts:
            p = Vector(p + n * .0003)
            for e in facing:
                v = Vector(places[e]) - p
                dist = v.length
                rays += 1
                if ahead(f, p, v / dist, dist, tree, up if mirror else None)[0] is None:
                    seen[f] = True
                    done = True
                    break
            if done:
                break


look_key = hashlib.sha1(V.astype(np.float32).tobytes() + vert.tobytes() + eyes.astype(np.float32).tobytes() + b"3").hexdigest()
look_file = os.path.splitext(READY)[0] + "_seen.npz"
if os.path.exists(look_file) and str(np.load(look_file)["key"]) == look_key:
    seen = np.load(look_file)["seen"]
else:
    look(bvh, eyes, np.nonzero(~seen)[0].tolist())
    say(int(seen.sum()), "faces seen,", rays, "rays")
    look(bvh_mirror, mirrored, np.nonzero(~seen)[0].tolist(), True)
    np.savez(look_file, key=look_key, seen=seen)
# and by pictures: a few points a face miss the strips that show beside a carpet or between two stones
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hall_seen                                                    # noqa: E402
tilt = [(math.radians(90 + 2.5), 0, 0)]
if os.path.exists(look_file) and str(np.load(look_file)["key"]) == look_key and "got" in np.load(look_file):
    got = np.load(look_file)["got"]
else:
    pic = hall_seen.Pictures(V, polys)
    got = pic.seen(eyes[[0, 3]], (3840, 1620), tilt[0], math.radians(36))
    got += pic.seen(np.concatenate([eyes[[0, 3, 4, 5]], eyes[7:6 + 78:3], eyes[walked - 10:], mirrored[[0, 2, 4, 6, 8]]]), (2048, 1024))
    pic.close()
    np.savez(look_file, key=look_key, seen=seen, got=got)
new = (got > 0) & ~seen
say(int(new.sum()), "more by pictures,", int((total - 2)[new].sum()), "triangles")
seen |= got > 0
# a long strip only a finger wide left out beside a face that is seen (along a window's jamb, under a moulding) is a slit
# another eye looks through: it stays
long_ = per_face(np.linalg.norm(V[vert] - V[vert[nxt]], axis=1), np.maximum)
wide_ = area / np.maximum(long_, 1e-6)
lo_v, hi_v = np.minimum(vert, vert[nxt]), np.maximum(vert, vert[nxt])
ek = lo_v.astype(np.int64) * len(V) + hi_v
slits = np.zeros(nf, bool)                                          # lit from their corners: a page of strips no one looks at else
for _ in range(2):
    beside = np.isin(ek, np.unique(ek[seen[corner_face]]))
    slit = np.zeros(nf, bool)
    slit[corner_face[beside]] = True
    slit &= ~seen & (wide_ < .025) & (long_ > .3) & ~glass
    for f in np.nonzero(slit)[0].tolist():
        p, nv3 = Vector(centre[f] + fnor[f] * .0003), Vector(fnor[f])
        side = nv3.orthogonal().normalized()
        for d in (nv3, *((nv3 + 1.2 * (side * math.cos(t) + nv3.cross(side) * math.sin(t))).normalized() for t in np.arange(8) * math.pi / 4)):
            hn, far_ = ahead(f, p, d)
            if hn is None or (hn.dot(d) < 0 and far_ > .03):       # it looks into the hall, not into the stone beside it
                seen[f] = slits[f] = True
                break
say(int(slits.sum()), "slits beside what is seen kept")
seen[passage & ~inward] = False
say(int(seen.sum()), "with the floor's mirror,", rays, "rays;", int((total - 2)[seen].sum()), "triangles left")

# ---------------------------------------------------------------- 3. light maps or corners
edge = np.linalg.norm(V[vert] - V[vert[nxt]], axis=1)
longest = np.zeros(comp.max() + 1)
np.maximum.at(longest, comp[corner_face[seen[corner_face]]], edge[seen[corner_face]])
in_map = (longest[comp] > .45) & ~glass & seen
in_map &= ~np.isin(obj, [i for i, n in enumerate(NAMES) if n == "Vault Ribs"])
in_map |= np.isin(cls, [CLS["marble"]]) & seen
runner = np.isin(obj, [i for i, n in enumerate(NAMES) if n.startswith("Runner")])
in_map &= ~slits
in_map |= runner & seen
in_map &= ~np.isin(obj, [i for i, n in enumerate(NAMES) if n.startswith("GateLeaf")]) | np.isin(cls, [CLS["wood"]])
by_corner = seen & ~in_map & ~glass
say("light maps: %d faces %.0f m2; corners: %d faces, %d corners" % (in_map.sum(), area[in_map].sum(), by_corner.sum(), total[by_corner].sum()))

# charts: faces of a piece side by side that look the same way (one of six), laid flat along that axis
axis = np.abs(fnor).argmax(1)
sign = np.take_along_axis(fnor, axis[:, None], 1)[:, 0] > 0
way = axis * 2 + sign
key = {}
par = np.arange(nf)
lo_v, hi_v = np.minimum(vert, vert[nxt]), np.maximum(vert, vert[nxt])
ek = lo_v.astype(np.int64) * len(V) + hi_v
sel = in_map[corner_face]
order = np.argsort(ek[sel], kind="stable")
ids = np.nonzero(sel)[0][order]
same = ek[ids][1:] == ek[ids][:-1]
fa, fb = corner_face[ids[:-1][same]], corner_face[ids[1:][same]]
ok = way[fa] == way[fb]
fa, fb = fa[ok], fb[ok]
while True:
    lo = np.minimum(par[fa], par[fb])
    new = par.copy()
    np.minimum.at(new, par[fa], lo)
    np.minimum.at(new, par[fb], lo)
    new = new[new]
    if (new == par).all():
        break
    par = new
U_AX, V_AX = np.array([1, 0, 0]), np.array([2, 2, 1])               # x-faces: y, z; y-faces: x, z; z-faces: x, y
cu = V[vert, U_AX[axis[corner_face]]]
cv = V[vert, V_AX[axis[corner_face]]]
# a fluted shaft: its narrow faces in one chart, rolled off the column (across: a little finer), the seam towards the wall
rolled = np.zeros(nf, bool)
for i, n in enumerate(NAMES):
    if n != "Columns":
        continue
    for k in np.unique(comp[in_map & (obj == i)]):
        fs = np.nonzero((comp == k) & in_map)[0]
        m = np.isin(corner_face, fs)
        P, C = V[vert[m]], centre[corner_face[m]]
        mid = (P.min(0) + P.max(0)) / 2
        out = np.sign(mid[0])
        a, b = (np.arctan2(p[:, 1] - mid[1], -(p[:, 0] - mid[0]) * out) for p in (P, C))    # 0: towards the hall's middle
        cu[m] = (b + (a - b + np.pi) % (2 * np.pi) - np.pi) * np.ptp(P[:, 0]) / 2 * 1.5
        cv[m] = P[:, 2]
        par[fs] = fs.min()
        rolled[fs] = True
say(int(rolled.sum()), "faces of", len(np.unique(comp[rolled])), "shafts rolled off")


gate_floor = (cls[corner_face] == CLS["marble"]) & (V[vert, 1] < CUTS[1])
cv[gate_floor] = CUTS[1] + (cv[gate_floor] - CUTS[1]) * .5


def number():
    global chart, nc
    chart = np.full(nf, -1)
    u, inv = np.unique(par[in_map], return_inverse=True)
    chart[in_map] = inv
    nc = len(u)


number()
m = in_map[corner_face]
b4 = np.full((nc, 4), np.inf)
for i, v in enumerate((cu, cv, -cu, -cv)):
    np.minimum.at(b4[:, i], chart[corner_face[m]], v[m])
wide = (-b4[:, 2] - b4[:, 0]) * (-b4[:, 3] - b4[:, 1])
flat_area = np.bincount(chart[in_map], (area * np.abs(fnor).max(1))[in_map], nc)
far = np.zeros(nc)
np.maximum.at(far, chart[corner_face[m]], edge[m])
thin = (flat_area < wide * .30) & (far < .8) & (wide > .02)
gone = np.zeros(nf, bool)
gone[in_map] = thin[chart[in_map]]
in_map &= ~gone
by_corner = seen & ~in_map & ~glass
number()
say("%d thin charts to their corners; light maps %d faces, corners %d" % (thin.sum(), in_map.sum(), total[by_corner].sum()))
m = in_map[corner_face]
cc = chart[corner_face]
box = np.full((nc, 4), np.inf)
np.minimum.at(box[:, 0], cc[m], cu[m])
np.minimum.at(box[:, 1], cc[m], cv[m])
np.minimum.at(box[:, 2], cc[m], -cu[m])
np.minimum.at(box[:, 3], cc[m], -cv[m])
box[:, 2:] *= -1
# many faces run on inside another stone (a step's side goes down to the floor behind the steps before it): only what
# comes out of the stone gets texels
open_box = np.full((nc, 4), np.inf)
around = [(math.cos(t), math.sin(t)) for t in np.arange(10) * math.pi / 5]
rescued = np.zeros(nf, bool)
doubt = []


def shows(f, p, n, nv3):
    """The ray straight up from this place ends at the back of a stone. It is inside one only if all rays do; else it is to be
    seen if one of the lobby's eyes sees it (a panel's sunk edge, the strip under a moulding)."""
    side = nv3.orthogonal().normalized()
    up_ = nv3.cross(side)
    q = Vector(p + n * .0003)
    for i, (a, b) in enumerate(around):
        d = (nv3 + (.6 + 1.1 * (i % 3)) * (side * a + up_ * b)).normalized()
        hn, _ = ahead(f, q, d)
        if hn is None or hn.dot(d) <= 0:
            break
    else:
        return False
    d = eyes - p
    q = Vector(p + n * .0003)
    for e in np.nonzero(d @ n > 1e-4)[0].tolist():
        v = Vector(eyes[e]) - q
        if ahead(f, q, v / v.length, v.length)[0] is None:
            return True
    return False


for f in np.nonzero(in_map)[0].tolist():
    s, t = start[f], total[f]
    P3, n, c = V[vert[s:s + t]], fnor[f], chart[f]
    ua, va = U_AX[axis[f]], V_AX[axis[f]]
    if area[f] < .05 and np.ptp(P3, axis=0).max() < .3:
        q = P3
    else:
        q2 = P3[:, [ua, va]]
        lo2, hi2 = q2.min(0), q2.max(0)
        g = max(.05, float(np.sqrt((hi2 - lo2).prod() / 900)))
        gx, gy = (np.linspace(a + 1e-3, b - 1e-3, int((b - a) / g) + 2) if b - a > .01 else np.array([(a + b) / 2]) for a, b in zip(lo2, hi2))
        X, Y = (a.ravel() for a in np.meshgrid(gx, gy))
        inside = np.zeros(len(X), bool)                            # even-odd over the outline
        for a, b in zip(q2, np.roll(q2, -1, 0)):
            k = (a[1] > Y) != (b[1] > Y)
            with np.errstate(divide="ignore", invalid="ignore"):
                inside ^= k & (X < (b[0] - a[0]) * (Y - a[1]) / (b[1] - a[1]) + a[0])
        X, Y = X[inside], Y[inside]
        # a slanted strip slips between the points of the grid: along its outline, a hair inside
        mid = q2.mean(0)
        for a, b in zip(q2, np.roll(q2, -1, 0)) if len(X) < 12 else ():
            t = (np.arange(max(1, int(np.hypot(*(b - a)) / .06))) + .5)[:, None]
            e = a + (b - a) * t / len(t)
            e += (mid - e) * np.minimum(.004 / np.maximum(np.linalg.norm(mid - e, axis=1, keepdims=True), 1e-6), .3)
            X, Y = np.append(X, e[:, 0]), np.append(Y, e[:, 1])
        wa = axis[f]
        W = P3[0][wa] - (n[ua] * (X - P3[0][ua]) + n[va] * (Y - P3[0][va])) / n[wa]
        q = np.empty((len(X), 3))
        q[:, ua], q[:, va], q[:, wa] = X, Y, W
        free = []
        nv3 = Vector(n)
        for p in q:
            hn, _ = ahead(f, Vector(p + n * .0003), nv3)
            free.append(hn is None or hn.dot(nv3) <= 0)
        free = np.array(free, bool)
        if len(free) and not free.all():
            doubt.append((f, q[~free], g))
        q = q[free] if len(free) else q
        if len(q):
            pad = np.zeros(3)
            pad[ua] = pad[va] = g + .01
            q = np.concatenate([np.maximum(q - pad, P3.min(0)), np.minimum(q + pad, P3.max(0))])
    if len(q):
        open_box[c] = np.minimum(open_box[c], [q[:, ua].min(), q[:, va].min(), -q[:, ua].max(), -q[:, va].max()])
for f, q, g in doubt:                                              # only what would lie outside its chart is worth a second look
    c, n, ua, va = chart[f], fnor[f], U_AX[axis[f]], V_AX[axis[f]]
    nv3 = Vector(n)
    P3 = V[vert[start[f]:start[f] + total[f]]]
    lo, hi = np.maximum(P3.min(0), -1e9), P3.max(0)
    out_ = (q[:, ua] < open_box[c, 0]) | (q[:, va] < open_box[c, 1]) | (-q[:, ua] < open_box[c, 2]) | (-q[:, va] < open_box[c, 3])
    for p in q[out_]:
        a, b = p[ua], p[va]
        if min(a - open_box[c, 0], b - open_box[c, 1], -a - open_box[c, 2], -b - open_box[c, 3]) >= 0 or not shows(f, p, n, nv3):
            continue
        rescued[f] = True
        a0, a1, b0, b1 = max(a - g, lo[ua]), min(a + g, hi[ua]), max(b - g, lo[va]), min(b + g, hi[va])
        open_box[c] = np.minimum(open_box[c], [a0, b0, -a1, -b1])
open_box[:, 2:] *= -1
say(int(rescued.sum()), "faces with places in the open the first ray took for hidden")
roll_c = np.unique(chart[rolled & in_map])
open_box[roll_c] = box[roll_c]
shut = ~np.isfinite(open_box).all(1)
open_box[shut] = np.stack([box[shut, 0], box[shut, 1], box[shut, 0] + .01, box[shut, 1] + .01], 1)
say("charts cut to what is in the open: %.0f -> %.0f m2, %d shut in" % ((box[:, 2:] - box[:, :2]).prod(1).sum(), (open_box[:, 2:] - open_box[:, :2]).prod(1).sum(), shut.sum()))
box = open_box
size = np.maximum(box[:, 2:] - box[:, :2], 1e-4)
cy = np.full(nc, -np.inf)
np.maximum.at(cy, chart[in_map], centre[in_map, 1])
cz = np.full(nc, np.inf)
np.minimum.at(cz, chart[in_map], centre[in_map, 2])
is_floor = np.zeros(nc, bool)
is_floor[chart[in_map & ((cls == CLS["marble"]) | runner)]] = True


def texel(scale):
    """Metres a texel, by the part of the hall."""
    t = np.where(cy > CUTS[0], .026, np.where(cy > CUTS[1], .040, .042))
    t = np.where(is_floor, np.where(cy > CUTS[0], .025, np.where(cy > CUTS[1], .026, .045)), t)
    t = np.where((cz > 10.0) & ~is_floor, .05, t)                    # up in the vault
    return t * scale


def lay(scale, by):
    """A skyline: every chart where it rises least, the small ones first into the holes left under the big ones.
    x, y, turned, w, h in texels, and the rows it takes."""
    t = texel(scale)
    w = np.maximum(np.ceil(size[:, 0] / t).astype(int) + 1, 2)
    h = np.maximum(np.ceil(size[:, 1] / t).astype(int) + 1, 2)
    w, h = np.minimum(w, WIDE - 2), np.minimum(h, WIDE - 2)
    turn = h > w
    a, b = np.where(turn, h, w) + 1, np.where(turn, w, h) + 1       # one texel between charts
    place = np.zeros((nc, 2), int)
    xs, ys = [0, WIDE], [0]                                         # steps of the skyline
    hole = np.zeros((4 * nc + 8, 4), int)                           # x, y, w, h
    holes = 0
    for i in np.lexsort((np.random.default_rng(by).random(nc) if by else -a, -b)).tolist():
        wi, hi, best = int(a[i]), int(b[i]), None
        fits = np.nonzero((hole[:holes, 2] >= wi) & (hole[:holes, 3] >= hi))[0]
        if len(fits):
            k = fits[(hole[fits, 2] * hole[fits, 3]).argmin()]
            x, y, wk, hk = hole[k].tolist()
            place[i] = (x, y)
            if (wk - wi) * hk > wk * (hk - hi):                     # what is left of it: one long piece, one small
                parts = (x + wi, y, wk - wi, hk), (x, y + hi, wi, hk - hi)
            else:
                parts = (x + wi, y, wk - wi, hi), (x, y + hi, wk, hk - hi)
            hole[k] = parts[0]
            hole[holes] = parts[1]
            holes += 1
            continue
        for k in range(len(ys)):
            x = xs[k]
            if x + wi > WIDE:
                break
            y, j, waste = ys[k], k, 0
            while xs[j + 1] < x + wi:
                j += 1
                y = max(y, ys[j])
            if best is None or y < best[0]:
                best = (y, k, j)
        y, k, j = best
        x, end = xs[k], xs[k] + wi
        for m in range(k, j + 1):
            if y - ys[m] > 1:
                hole[holes] = (xs[m], ys[m], min(xs[m + 1], end) - xs[m], y - ys[m])
                holes += 1
        place[i] = (x, y)
        old, rest = ys[j], xs[j + 1]
        if rest > end:
            xs[k:j + 1], ys[k:j + 1] = [x, end], [y + hi, old]
        else:
            xs[k:j + 1], ys[k:j + 1] = [x], [y + hi]
        m = k                                                      # level neighbours become one step
        while m + 1 < len(ys) and ys[m + 1] == ys[m]:
            del ys[m + 1], xs[m + 1]
        while m > 0 and ys[m - 1] == ys[m]:
            del ys[m], xs[m]
            m -= 1
    return place, turn, w, h, max(ys)


def pack(scale):
    """The tallest first; when that does not go in, those of a height shuffled. The size of the texels should not change with
    every small change of the model: hall_bake.py's same= takes over only places that stay where they were."""
    best = lay(scale, 0)
    for by in range(1, 80):
        if best[4] <= HIGH:
            break
        best = min(best, lay(scale, by), key=lambda p: p[4])
    return best


lo_s, hi_s = 1.0, 3.0
if pack(1.0)[4] <= HIGH:
    hi_s = 1.0
else:
    for _ in range(6):
        mid = (lo_s * hi_s) ** .5
        if pack(mid)[4] <= HIGH:
            hi_s = mid
        else:
            lo_s = mid
place, turn, cw, ch, used = pack(hi_s)
say("%d charts at %.2f of the wished texels (stairs' end %.1f cm), rows used %d" % (nc, 1 / hi_s, 2.6 * hi_s, used))
sx, sy = np.where(turn, ch, cw), np.where(turn, cw, ch)             # on the page
# corners to the page: a chart's edges lie on the middle of its outer texels, so nothing beside it is ever read
fu = (cu[m] - box[cc[m], 0]) / size[cc[m], 0]
fv = (cv[m] - box[cc[m], 1]) / size[cc[m], 1]
tu, tv = np.where(turn[cc[m]], fv, fu), np.where(turn[cc[m]], fu, fv)
px = place[cc[m], 0] + .5 + tu * (sx[cc[m]] - 1)
py = place[cc[m], 1] + .5 + tv * (sy[cc[m]] - 1)
uv1 = np.full((nl, 2), -1.0, np.float64)
uv1[np.nonzero(m)[0]] = np.stack([px / WIDE, py / HIGH], 1)
pxy = np.zeros((nl, 2))
pxy[np.nonzero(m)[0]] = np.stack([px, py], 1)

# the worn arrises and the thinnest steps of the mouldings: less than a pixel wide from where the lobby looks (hall_finish.py calms them)
face_edge = per_face(edge, np.maximum)
slim = (area / np.maximum(face_edge, 1e-6) < .016) & ~rolled
say(int((slim & seen).sum()), "slim faces")

# ---------------------------------------------------------------- where the light is measured
P_tex, N_tex, A_tex, B_tex, at, own = [], [], [], [], [], []
taken = np.zeros((HIGH, WIDE), bool)
faces_in = np.nonzero(in_map)[0]
faces_in = faces_in[np.argsort(-area[faces_in])]
for f in faces_in.tolist():
    s, t = start[f], total[f]
    c = chart[f]
    q = pxy[s:s + t]
    x0, y0 = np.floor(q.min(0) - .02).astype(int)
    x1, y1 = np.ceil(q.max(0) + .02).astype(int)
    x0, y0 = max(x0, place[c, 0]), max(y0, place[c, 1])
    x1, y1 = min(x1, place[c, 0] + sx[c]), min(y1, place[c, 1] + sy[c])
    if x1 <= x0 or y1 <= y0:
        continue
    X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
    free = ~taken[y0:y1, x0:x1]
    P3, N3 = V[vert[s:s + t]], nor[s:s + t]
    for a, b, d in (tri_loop[tri_at[f]:tri_at[f + 1]] - s).tolist():
        A, B, C = q[a], q[b], q[d]
        det = (B[0] - A[0]) * (C[1] - A[1]) - (C[0] - A[0]) * (B[1] - A[1])
        if abs(det) < 1e-9:
            continue
        w1 = ((X - A[0]) * (C[1] - A[1]) - (C[0] - A[0]) * (Y - A[1])) / det
        w2 = ((B[0] - A[0]) * (Y - A[1]) - (X - A[0]) * (B[1] - A[1])) / det
        w0 = 1 - w1 - w2
        eps = .02 / max(abs(det) ** .5, 1)
        hit = (w0 >= -eps) & (w1 >= -eps) & (w2 >= -eps) & free
        if not hit.any():
            continue
        free &= ~hit
        w = np.stack([w0[hit], w1[hit], w2[hit]], 1).clip(0, 1)
        w /= w.sum(1, keepdims=True)
        iy, ix = np.nonzero(hit)
        nn = w @ N3[[a, b, d]]
        nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-6)
        pp = w @ P3[[a, b, d]]
        tx, ty = ix + x0 - place[c, 0], iy + y0 - place[c, 1]
        ex = ((tx == 0) * 1.0 - (tx == sx[c] - 1)) * min(.36, .25 * (sx[c] - 1)) / max(sx[c] - 1, 1)
        ey = ((ty == 0) * 1.0 - (ty == sy[c] - 1)) * min(.36, .25 * (sy[c] - 1)) / max(sy[c] - 1, 1)
        gu, gv = (ey, ex) if turn[c] else (ex, ey)
        into = np.zeros_like(pp)
        if not rolled[f]:
            into[:, U_AX[axis[f]]], into[:, V_AX[axis[f]]] = gu * size[c, 0], gv * size[c, 1]
            pp += into - nn * (into * nn).sum(1, keepdims=True)
        P_tex.append(pp)
        N_tex.append(nn)
        at.append(np.stack([ix + x0, iy + y0], 1))
        own.append(np.full(len(ix), f))
        taken[y0:y1, x0:x1] |= hit
say(sum(len(x) for x in P_tex), "texels to light")
# The game reads four texels at a place. Strips finer than a texel and the steps of slanted edges read some whose middle no
# face covers: those are lit as the nearest place on the nearest face is (black cracks and specks along the mouldings else).
best = np.full((HIGH, WIDE), np.inf, np.float32)
best_f = np.full((HIGH, WIDE), -1, np.int32)
best_p = np.zeros((HIGH, WIDE, 2), np.float64)
for f in faces_in.tolist():
    s, t, c = start[f], total[f], chart[f]
    q = pxy[s:s + t]
    x0, y0 = np.maximum(np.floor(q.min(0) - .5).astype(int), place[c])
    x1, y1 = np.minimum(np.floor(q.max(0) - .5).astype(int) + 2, place[c] + [sx[c], sy[c]])
    if x1 <= x0 or y1 <= y0:
        continue
    iy, ix = np.nonzero(~taken[y0:y1, x0:x1])
    if not len(ix):
        continue
    d = np.roll(q, -1, 0) - q
    long2 = np.maximum((d * d).sum(1), 1e-12)
    for i in range(0, len(ix), 40000):
        jx, jy = ix[i:i + 40000] + x0, iy[i:i + 40000] + y0
        X, Y = jx + .5, jy + .5
        k = np.clip(((X[:, None] - q[:, 0]) * d[:, 0] + (Y[:, None] - q[:, 1]) * d[:, 1]) / long2, 0, 1)
        nx, ny = q[:, 0] + k * d[:, 0], q[:, 1] + k * d[:, 1]
        far = (X[:, None] - nx) ** 2 + (Y[:, None] - ny) ** 2
        j = far.argmin(1)[:, None]
        nx, ny, far = (np.take_along_axis(a, j, 1)[:, 0] for a in (nx, ny, far))
        use = (np.abs(X - nx) < 1) & (np.abs(Y - ny) < 1) & (far < best[jy, jx])
        if not use.any():
            continue
        jx, jy, nx, ny, far, X, Y = (a[use] for a in (jx, jy, nx, ny, far, X, Y))
        # a step into the face: to the middle of a thin strip, a third of a texel into a wide one
        way = np.stack([nx - X, ny - Y], 1)
        way = np.where(far[:, None] > 1e-6, way, q.mean(0) - np.stack([nx, ny], 1))
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        cr = way[:, :1] * d[:, 1] - way[:, 1:] * d[:, 0]
        ax_, ay_ = q[:, 0] - nx[:, None], q[:, 1] - ny[:, None]
        with np.errstate(divide="ignore", invalid="ignore"):
            along = (ax_ * d[:, 1] - ay_ * d[:, 0]) / cr
            on = (ax_ * way[:, 1:] - ay_ * way[:, :1]) / cr
        along = np.where((np.abs(cr) > 1e-9) & (on > -1e-6) & (on < 1 + 1e-6) & (along > 1e-3), along, np.inf).min(1)
        go = np.minimum(.35, np.where(np.isfinite(along), along / 2, 0))
        best[jy, jx], best_f[jy, jx] = far, f
        best_p[jy, jx] = np.stack([nx, ny], 1) + way * go[:, None]
gy, gx = np.nonzero(best_f >= 0)
gf = best_f[gy, gx]
order = np.argsort(gf, kind="stable")
gy, gx, gf = gy[order], gx[order], gf[order]
cut = np.concatenate([[0], np.nonzero(np.diff(gf))[0] + 1, [len(gf)]])
for i0, i1 in zip(cut[:-1], cut[1:]):
    if i1 <= i0:
        continue
    f = int(gf[i0])
    s, t = start[f], total[f]
    q, P3, N3 = pxy[s:s + t], V[vert[s:s + t]], nor[s:s + t]
    p = best_p[gy[i0:i1], gx[i0:i1]]
    top, pp, nn = np.full(i1 - i0, -np.inf), np.zeros((i1 - i0, 3)), np.zeros((i1 - i0, 3))
    for a, b, e in (tri_loop[tri_at[f]:tri_at[f + 1]] - s).tolist():
        A, B, C = q[a], q[b], q[e]
        det = (B[0] - A[0]) * (C[1] - A[1]) - (C[0] - A[0]) * (B[1] - A[1])
        if abs(det) < 1e-9:
            continue
        w1 = ((p[:, 0] - A[0]) * (C[1] - A[1]) - (C[0] - A[0]) * (p[:, 1] - A[1])) / det
        w2 = ((B[0] - A[0]) * (p[:, 1] - A[1]) - (p[:, 0] - A[0]) * (B[1] - A[1])) / det
        w = np.stack([1 - w1 - w2, w1, w2], 1)
        better = w.min(1) > top
        top = np.where(better, w.min(1), top)
        w = w.clip(0, 1)
        w /= w.sum(1, keepdims=True)
        pp = np.where(better[:, None], w @ P3[[a, b, e]], pp)
        nn = np.where(better[:, None], w @ N3[[a, b, e]], nn)
    if not np.isfinite(top).all():                                 # a sliver without area on the page
        pp[:], nn[:] = P3.mean(0), fnor[f]
    nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-6)
    P_tex.append(pp)
    N_tex.append(nn)
    at.append(np.stack([gx[i0:i1], gy[i0:i1]], 1))
    own.append(np.full(i1 - i0, f))
P_tex, N_tex = np.concatenate(P_tex), np.concatenate(N_tex)
at, own = np.concatenate(at), np.concatenate(own)
say(len(P_tex), "with those at the edges of strips")
step = texel(hi_s)[chart[own]]
# corners: a little in from the corner, off the piece's edge
bc = np.nonzero(by_corner[corner_face])[0]
cf = corner_face[bc]
pull = np.minimum(.12, .012 / np.maximum(np.linalg.norm(centre[cf] - V[vert[bc]], axis=1), 1e-4))[:, None]
P_cor = V[vert[bc]] * (1 - pull) + centre[cf] * pull
N_cor = nor[bc].astype(np.float64)
# one measurement for corners that share a place and a way (smooth surfaces)
k = np.concatenate([np.round(V[vert[bc]] * 2000).astype(np.int64), np.round(N_cor * 40).astype(np.int64), comp[cf][:, None]], 1)
_, first, back = np.unique(k, axis=0, return_index=True, return_inverse=True)
back = back.ravel()
P_c = np.zeros((len(first), 3))
cnt = np.bincount(back, minlength=len(first))
for i in range(3):
    P_c[:, i] = np.bincount(back, P_cor[:, i], len(first)) / cnt
N_c = N_cor[first]
say(len(P_c), "corner places to light")

# ---------------------------------------------------------------- 4. the game's meshes
part = np.where(centre[:, 1] > CUTS[0], 0, np.where(centre[:, 1] > CUTS[1], 1, 2))
PART = ["Stair", "Middle", "Gate"]
name_of = np.empty(nf, object)
for f in np.nonzero(seen)[0]:
    n, c = NAMES[obj[f]], CLASSES[cls[f]]
    if n.startswith("GateLeaf"):
        name_of[f] = n[:10] + "_" + ("Wood" if c == "wood" else "Gold")
    elif c in GLASS:
        name_of[f] = {"window": "Window_Glass", "lamp": "Lantern_Glass", "rose": "Rose_Glass", "vault": "Vault_Glass", "passage": "Gate_Passage_End"}[c]
    elif n == "Vault Ribs":
        name_of[f] = "Hall_Vault"
    elif n == "Rose Tracery":
        name_of[f] = "Rose_Tracery"
    elif c == "marble":
        name_of[f] = "Hall_Floor"
    elif c == "carpet":
        name_of[f] = ("Stair_Carpet" if not runner[f] else "Runner_Stair" if part[f] == 0 else "Runner_Gate")
    else:
        name_of[f] = PART[part[f]] + "_" + {"blocks": "Blocks", "stone": "Stone", "gold": "Gold", "velvet": "Velvet", "trim": "Trim", "wood": "Wood", "lead": "Lead"}[c]
out = bpy.data.collections.new("Ready")
bpy.context.scene.collection.children.link(out)
sample_of_corner = np.full(nl, -1)
sample_of_corner[bc] = back
RZ, HX = 7.8, 3.042
where = {"Rose_Tracery": Vector((0, 15.5, RZ)), "Rose_Glass": Vector((0, 15.5, RZ))}
corner_src, mesh_of = [], []
for name in sorted({n for n in name_of if n}):
    fs = np.nonzero(name_of == name)[0]
    cs = np.concatenate([np.arange(start[f], start[f] + total[f]) for f in fs])
    vu, vi = np.unique(vert[cs], return_inverse=True)
    org = where.get(name, Vector((0, 0, 0)))
    if name.startswith("GateLeaf"):
        org = Vector((-HX if "_L" in name else HX, -26.05, 0))
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(vu))
    me.vertices.foreach_set("co", (V[vu] - np.array(org)).astype(np.float32).ravel())
    me.loops.add(len(cs))
    me.loops.foreach_set("vertex_index", vi.astype(np.int32))
    me.polygons.add(len(fs))
    tt = total[fs]
    me.polygons.foreach_set("loop_start", np.concatenate([[0], np.cumsum(tt)[:-1]]).astype(np.int32))
    me.polygons.foreach_set("loop_total", tt.astype(np.int32))
    me.polygons.foreach_set("use_smooth", np.ones(len(fs), bool))
    a = me.uv_layers.new(name="UVMap")
    a.data.foreach_set("uv", uv0[cs].astype(np.float32).ravel())
    b = me.uv_layers.new(name="UVLight")
    b.data.foreach_set("uv", uv1[cs].astype(np.float32).ravel())
    src = me.attributes.new("src", "INT", "CORNER")                  # which measurement lights this corner
    src.data.foreach_set("value", sample_of_corner[cs].astype(np.int32))
    kind = me.attributes.new("cls", "INT", "FACE")
    kind.data.foreach_set("value", cls[fs].astype(np.int32))
    me.update(calc_edges=True)
    me.normals_split_custom_set([tuple(n) for n in nor[cs]])
    o = bpy.data.objects.new(name, me)
    o.location = org
    out.objects.link(o)
    print("MESH %-18s %6d tris  map %5.0f%%" % (name, int((tt - 2).sum()), 100 * in_map[fs].mean()))
say("TRIS", int((total - 2)[seen].sum()))
for c in list(bpy.data.collections):
    if c != out and c.name != "Ready":
        bpy.data.collections.remove(c)
for o in list(bpy.data.objects):
    if o.name not in out.objects:
        bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=READY, compress=False)
np.savez(SAMPLES, pos=P_tex.astype(np.float32), nor=N_tex.astype(np.float32), at=at.astype(np.int16), step=step.astype(np.float32), chart=chart[own].astype(np.int32), cls=cls[own].astype(np.int8),
         charts=np.concatenate([place, np.stack([sx, sy], 1)], 1).astype(np.int32), corner_pos=P_c.astype(np.float32), corner_nor=N_c.astype(np.float32), corner_cls=cls[cf][first].astype(np.int8),
         corner_bar=np.isin(obj[cf][first], [i for i, n in enumerate(NAMES) if n == "Side Windows"]),
         slim=slim[own], corner_slim=(slim & gone)[cf][first], loop_corner=back.astype(np.int32), loop_face=cf.astype(np.int32))
say("WROTE")
