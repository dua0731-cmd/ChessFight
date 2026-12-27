"""rm_kangaroo_pouch.py - the kangaroo's bigger pouch (R1121, 2026-12-25, the user: "캥거루 주머니 늘려주고 ... 주머니에들어가면
약간 쳐지게").

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_kangaroo_pouch.py

From the rig as it was (rm_anim_kangaroo_before_1225.blend, never written): the old pouch - its front wall, its rim and the
hollow behind it, one shell with the inner thighs, which tore when they folded - is cut out, the hole in the belly closed by a
recessed patch, and a new sack of its own put in it: a pawn's room (a pawn stands 1.0 m, 0.64 m across its hands), an even
grid of quads round one rolled rim. It lies against the belly and between the thighs without being sewn to them, so a folding
thigh slides past it. Pouch bones: `pouch` (the whole sack, hung on the belly), `pouch_floor` (its bottom, that sinks under a
rider; new), `pouch_lip`, `pouch_l`, `pouch_r` (its front and sides). The sack is painted into an empty corner of the
kangaroo's own maps (the old maps are kept as *_before_1225.png). Writes rm_anim_kangaroo.blend, Kangaroo_rig.fbx,
roo_rig.npz (the mesh, weights and bones for the motion solver) and textures/.

The kangaroo's frame: +x its left (it faces -Y), z up, metres, origin on the ground between its feet.
"""
import math
import os
import shutil
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from rm_pouch_shape import (BACK_Y, BULGE, CY, FLOOR, RIM_R, WALL, bowl, off_ahead, plan, rim_height, smooth)   # noqa: E402
BEFORE = os.path.join(HERE, "rm_anim_kangaroo_before_1225.blend")
BLEND = os.path.join(HERE, "rm_anim_kangaroo.blend")
FBX = os.path.join(HERE, "Kangaroo_rig.fbx")
NPZ = os.path.join(HERE, "roo_rig.npz")
TEX = os.path.join(HERE, "textures")
NAME = "Kangaroo"
SACK = ("pouch", "pouch_lip", "pouch_l", "pouch_r")

# ------------------------------------------------------------------ the sack at rest (level: as it hangs in the crouch)
SEG = 36                         # round it; its measures: rm_pouch_shape.py
BONES = {"pouch": ((0, .15, 1.95), (0, -.36, 1.02)), "pouch_floor": ((0, -.40, 1.36), (0, -.40, 1.03)),
         "pouch_lip": ((0, -.52, 1.08), (0, -.94, 1.50)), "pouch_l": ((.34, -.40, 1.10), (.71, -.40, 1.68)),
         "pouch_r": ((-.34, -.40, 1.10), (-.71, -.40, 1.68))}


def log(*a):
    print("ROO", *a, flush=True)


def sack():
    """Its rings from the outside's bottom up, over the rim, down the inside: points (ring, seg, 3) and what each ring is."""
    rings, kind = [], []
    phis = [2 * math.pi * j / SEG for j in range(SEG)]
    for h in (.02, .10, .26, .48, .72, .94):
        k = BULGE * (1 - (1 - h) ** 3.1) ** .5 * (1 - .035 * float(smooth((h - .7) / .3)))
        ring = []
        for phi in phis:
            x, y = plan(phi, k)
            low = FLOOR - WALL
            ring.append((x, y, low + (rim_height(phi) - RIM_R * .55 - low) * h))
        rings.append(ring)
        kind.append("out")
    for a in (-35, 10, 55, 100, 145, 185):       # the rim, rolled from outside over the top to the inside
        ring = []
        for phi in phis:
            p = np.array(plan(phi))
            d = np.array(plan(phi, 1.05)) - p
            d /= max(np.linalg.norm(d), 1e-9)
            p = p + d * RIM_R * math.cos(math.radians(a))
            ring.append((p[0], p[1], rim_height(phi) + RIM_R * math.sin(math.radians(a))))
        rings.append(ring)
        kind.append("rim" if a < 140 else "lining")
    for h in (.75, .48, .24, .07, 0):
        k = max(float(bowl(h)), {.07: .55, 0: .27}.get(h, 0))
        ring = []
        for phi in phis:
            x, y = plan(phi, k)
            ring.append((x, y, FLOOR + (rim_height(phi) - RIM_R * .5 - FLOOR) * h))
        rings.append(ring)
        kind.append("lining")
    return np.array(rings), kind


# ------------------------------------------------------------------ the old kangaroo

def read(low):
    me = low.data
    N = [g.name for g in low.vertex_groups]
    P = np.array([v.co[:] for v in me.vertices])
    W = np.zeros((len(P), len(N)))
    for v in me.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    F = np.array([list(p.vertices) for p in me.polygons])
    uv = np.array([d.uv[:] for d in me.uv_layers.active.data]).reshape(-1, 3, 2)
    return P, W, F, N, uv


def cut_faces(P, W, F, N):
    """The old pouch: every face of the hollow (seen from inside it) and of its wall and rim."""
    sk = W[:, [N.index(x) for x in SACK]].sum(1)
    bv = BVHTree.FromPolygons([tuple(p) for p in P], [tuple(map(int, f)) for f in F])
    C = P[F].mean(1)
    nr = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    nr /= np.maximum(np.linalg.norm(nr, axis=1, keepdims=True), 1e-12)
    o0 = Vector((0, -.02, 1.62))

    def inside(s):
        d = Vector(s) - o0
        return d.length < 1e-6 or bv.ray_cast(o0, d.normalized(), d.length + .03)[0] is None
    cav = np.zeros(len(F), bool)
    for z in (1.3, 1.38, 1.45, 1.6, 1.75, 1.85):
        for y in (-.12, -.05, .1, .25, .4):
            for x in (-.35, -.2, 0, .2, .35):
                if not inside((x, y, z)):
                    continue
                o = Vector((x, y, z))
                for i in np.nonzero(~cav & (C[:, 2] < 2.12) & (C[:, 2] > .9) & (C[:, 1] < .95))[0]:
                    d = Vector(C[i]) - o
                    if d.length > 1e-6 and nr[i] @ np.array(d) < 0 and bv.ray_cast(o, d.normalized(), d.length + .01)[2] == i:
                        cav[i] = True
    ax = np.abs(C[:, 0])
    wall = (sk[F] > .3).all(1) & ((ax < .5) | (sk[F] > .62).all(1))
    low = (ax < .46) & (C[:, 1] < .30) & (C[:, 2] < 1.62) & (C[:, 2] > .95)     # what the old sack's bottom leaves in front
    return cav | wall | low


def free_block(uv):
    """The biggest empty block of the maps (uv: x, y, w, h), at 1/512, three cells clear of every face in use."""
    n = 512
    used = np.zeros((n, n), bool)
    for T in uv:
        lo = np.clip(np.floor(T.min(0) * n).astype(int) - 2, 0, n - 1)
        hi = np.clip(np.ceil(T.max(0) * n).astype(int) + 2, 1, n)
        x, y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
        p = np.stack([(x + .5) / n, (y + .5) / n], -1)
        a, b, c = T
        den = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(den) < 1e-12:
            continue
        s = ((p[..., 0] - a[0]) * (c[1] - a[1]) - (p[..., 1] - a[1]) * (c[0] - a[0])) / den
        t = ((b[0] - a[0]) * (p[..., 1] - a[1]) - (b[1] - a[1]) * (p[..., 0] - a[0])) / den
        m = (s >= -.02) & (t >= -.02) & (s + t <= 1.02)
        used[y[m], x[m]] = True
    grow = used.copy()
    for dy in range(-3, 4):
        for dx in range(-3, 4):
            grow |= np.roll(np.roll(used, dy, 0), dx, 1)
    free = ~grow
    h = np.zeros(n, int)
    best = (0, None)
    for y in range(n):
        h = np.where(free[y], h + 1, 0)
        stack = []
        for x in range(n + 1):
            cur = h[x] if x < n else 0
            start = x
            while stack and stack[-1][1] >= cur:
                sx, sh = stack.pop()
                area = sh * (x - sx)
                if area > best[0] and sh > 60 and x - sx > 60:
                    best = (area, (sx, y - sh + 1, x - sx, sh))
                start = sx
            stack.append((start, cur))
    x, y, w, hh = best[1]
    return x / n, y / n, w / n, hh / n


def pixels(im):
    A = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(A)
    return A.reshape(im.size[1], im.size[0], 4)


def old_map(kind):
    """One of the maps as it was before the new pouch (kept aside the first time), and where the new one goes."""
    path = os.path.join(TEX, "RM_Kangaroo_%s.png" % kind)
    old = os.path.join(TEX, "RM_Kangaroo_%s_before_1225.png" % kind)
    if not os.path.exists(old):
        shutil.copy2(path, old)
    im = next(i for i in bpy.data.images if kind in i.name)
    im.filepath = old
    im.reload()
    return im, path


def old_look(P, F, uv, rm):
    """The old pouch's own colours - its front wall's cream, its hollow's brown - and its roughness."""
    C = P[F].mean(1)
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])

    def mean(kind, m):
        A = pixels(old_map(kind)[0])
        c = uv[m].mean(1)
        return np.median(A[(c[:, 1] * len(A)).astype(int) % len(A), (c[:, 0] * len(A[0])).astype(int) % len(A[0]), :3], axis=0)
    front = rm & (C[:, 1] < -.1) & (C[:, 2] < 1.55) & (np.abs(C[:, 0]) < .4) & (n[:, 1] < 0)
    hollow = rm & (C[:, 1] > .15) & (np.abs(C[:, 0]) < .4)
    return mean("Albedo", front), mean("Albedo", hollow), mean("Roughness", front)


# ------------------------------------------------------------------ the new pouch

def paint(block, vv, kind, look):
    """The sack's strip in the three maps: the belly's cream outside and over the rim, the old hollow's brown inside, the
    shade a soft bag has in its folds; flat normals; the belly's roughness."""
    x0, y0, w, h = block
    cream, brown, rough = look
    for k in ("Albedo", "Normal", "Roughness"):
        im, path = old_map(k)
        W_, H_ = im.size
        A = pixels(im)
        px0, py0 = int(round(x0 * W_)), int(round(y0 * H_))
        pw, ph = int(round(w * W_)), int(round(h * H_))
        U, V = np.meshgrid((np.arange(pw) + .5) / pw, (np.arange(ph) + .5) / ph)
        if k == "Albedo":
            v_out = vv[max(i for i, x in enumerate(kind) if x == "out")]
            edge = vv[max(i for i, x in enumerate(kind) if x == "rim")] + .012
            a = np.abs((U + .5) % 1 - .5) * 360                        # degrees from straight ahead
            shade = 1 - .20 * (1 - smooth(V / (v_out * .75)))          # darker toward its bottom
            shade *= 1 - .16 * np.exp(-((V - v_out) / .018) ** 2)      # the fold under the rim
            shade *= 1 - .22 * smooth((a - 75) / 45) * (V < v_out)     # against the thighs
            rng = np.random.default_rng(7)
            fur = np.zeros_like(U)
            for cells, amp in ((18, .5), (60, .3), (170, .2)):
                g = rng.normal(size=(cells + 2, cells * 2 + 2))
                yy, xx = V * cells, U * cells * 2
                i0, j0 = yy.astype(int), xx.astype(int)
                fy, fx = smooth(yy - i0), smooth(xx - j0)
                fur += amp * (g[i0, j0] * (1 - fy) * (1 - fx) + g[i0 + 1, j0] * fy * (1 - fx) + g[i0, j0 + 1] * (1 - fy) * fx
                              + g[i0 + 1, j0 + 1] * fy * fx)
            c_out = cream[None, None] * (shade * (1 + .018 * fur))[..., None]
            deep = smooth((V - edge) / (1 - edge))
            c_in = brown[None, None] * ((1.02 - .42 * deep) * (1 + .03 * fur))[..., None]
            t = smooth((V - edge + .008) / .016)[..., None]
            A[py0:py0 + ph, px0:px0 + pw, :3] = np.clip(c_out * (1 - t) + c_in * t, 0, 1)
        else:
            A[py0:py0 + ph, px0:px0 + pw, :3] = (.5, .5, 1.0) if k == "Normal" else rough
        im.pixels.foreach_set(A.ravel())
        im.filepath_raw = path
        im.file_format = "PNG"
        im.save()
        im.filepath = path
        im.reload()


def edge_loops(bm):
    """The open edges in order, each loop running so a patch on it faces out."""
    nxt = {}
    for e in bm.edges:
        if len(e.link_faces) == 1:
            lp = e.link_loops[0]
            nxt[lp.link_loop_next.vert] = lp.vert
    loops, left = [], set(nxt)
    while left:
        s = next(iter(left))
        ring, v = [s], nxt[s]
        left.discard(s)
        while v is not s and v in left:
            ring.append(v)
            left.discard(v)
            v = nxt[v]
        loops.append(ring)
    return sorted(loops, key=len)


def even_edge(bm, hole, short=.055):
    """The hole's edge without its shortest steps (they would draw as slivers across the patch): the loop left."""
    hole = list(hole)
    while len(hole) > 24:
        i = min(range(len(hole)), key=lambda k: (hole[k].co - hole[k - 1].co).length)
        a, b = hole[i - 1], hole[i]
        if (a.co - b.co).length > short:
            break
        e = bm.edges.get((a, b))
        shared = sum(1 for x in a.link_edges for y in b.link_edges if x.other_vert(a) is y.other_vert(b))
        if e is None or shared > 1:          # a fold: leave this step (it is moved out of the way of the search)
            break
        bmesh.ops.pointmerge(bm, verts=[a, b], merge_co=(a.co + b.co) * .5)
        hole = [v for v in hole if v.is_valid]
    return hole


def keep_biggest(bm):
    seen, parts = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        stack, part = [v], []
        seen.add(v)
        while stack:
            a = stack.pop()
            part.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b not in seen:
                    seen.add(b)
                    stack.append(b)
        parts.append(part)
    parts.sort(key=len)
    bmesh.ops.delete(bm, geom=[v for p in parts[:-1] for v in p], context="VERTS")


def bones(arm):
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for name, (a, b) in BONES.items():
        e = eb.get(name) or eb.new(name)
        e.use_connect = False
        e.head, e.tail = a, b
        d = (Vector(b) - Vector(a)).normalized()
        e.align_roll(Vector((0, -1, 0)) if abs(d.z) > .7 else Vector((0, 0, 1)))
        e.parent = eb["hips"] if name == "pouch" else eb["pouch"]
        e.use_deform = True
    bpy.ops.object.mode_set(mode="OBJECT")


def even_hips(low, rounds=14):
    """The thighs' and the hips' shares evened out where the one runs into the other: with a sharp step between them the
    skin over a folded thigh's joint stood up in a corner."""
    P, W, F, N, _ = read(low)
    par = [[] for _ in P]
    for a, b, c in F:
        par[a] += [b, c]
        par[b] += [a, c]
        par[c] += [a, b]
    near = [np.array(sorted(set(q)), int) for q in par]
    ax = np.abs(P[:, 0])
    old = W[:, [N.index(x) for x in ("pouch", "pouch_lip", "pouch_l", "pouch_r", "pouch_floor")]].sum(1) > 0
    k = np.clip((P[:, 2] - 1.35) / .3, 0, 1) * np.clip((2.9 - P[:, 2]) / .3, 0, 1) * np.clip((ax - .18) / .15, 0, 1) * np.clip((1.9 - P[:, 1]) / .3, 0, 1)
    k[old] = 0
    # the crotch hangs on the hips, not half on each thigh (folded thighs swung it up into the pouch)
    c = (1 - smooth((ax - .16) / .24)) * (P[:, 2] < 1.45) * (P[:, 1] > .15) * (P[:, 1] < 1.25) * ~old
    th = [N.index("thigh_l"), N.index("thigh_r")]
    W[:, N.index("hips")] += W[:, th].sum(1) * c
    W[:, th] *= (1 - c)[:, None]
    arm = W[:, [N.index(x) for x in N if "arm" in x or "hand" in x]].sum(1)
    k *= 1 - np.clip(arm * 4, 0, 1)
    k = np.maximum(k, .8 * c)
    which = np.nonzero(k > 0)[0]
    for _ in range(rounds):
        W[which] = np.array([W[i] + (W[near[i]].mean(0) - W[i]) * .6 * k[i] for i in which])
    for i in which:
        top = np.argsort(-W[i])[:4]
        s = W[i][top].sum()
        for g in low.vertex_groups:
            g.remove([int(i)])
        for g in top:
            if W[i][g] / s > .004:
                low.vertex_groups[int(g)].add([int(i)], float(W[i][g] / s), "REPLACE")
    log("weights evened over the hips: %d vertices" % len(which))


def dump(low, arm):
    """What the motion solver works on, away from Blender: the mesh, its weights and places in the maps, the bones."""
    me = low.data
    names = [b.name for b in arm.data.bones if b.use_deform]
    gi = {g.index: g.name for g in low.vertex_groups}
    P = np.array([v.co[:] for v in me.vertices])
    W = np.zeros((len(P), len(names)))
    for v in me.vertices:
        for g in v.groups:
            W[v.index, names.index(gi[g.group])] += g.weight
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    F = np.array([list(p.vertices) for p in me.polygons])
    uv = np.array([d.uv[:] for d in me.uv_layers.active.data]).reshape(-1, 3, 2)
    par = [names.index(arm.data.bones[n].parent.name) if arm.data.bones[n].parent else -1 for n in names]
    B = np.array([np.array(arm.data.bones[n].matrix_local) for n in names])
    L = np.array([arm.data.bones[n].length for n in names])
    peak = {n: round(float(W[:, i].max()), 2) for i, n in enumerate(names)}
    log("bones %d, weakest %s" % (len(names), sorted((v, k) for k, v in peak.items() if k != "root")[:4]))
    weak = [n for n in names if n != "root" and peak[n] <= .05]      # PITFALLS 153
    if weak:
        raise SystemExit("bones without weight: %s" % weak)
    np.savez_compressed(NPZ, P=P, W=W, F=F, uv=uv, names=np.array(names), parent=np.array(par), B=B, L=L)


def export(low, arm):
    """Kangaroo_rig.fbx: rm_anim_kangaroo.py stage_export's settings."""
    for o in list(bpy.data.objects):
        if o not in (low, arm):
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                             use_armature_deform_only=True, bake_anim=False, path_mode="AUTO", embed_textures=False,
                             colors_type="LINEAR")
    log("exported", FBX)


def main():
    bpy.ops.wm.open_mainfile(filepath=BEFORE)
    low, arm = bpy.data.objects[NAME], bpy.data.objects[NAME + "_rig"]
    me = low.data
    P, W, F, N, uv = read(low)
    rm = cut_faces(P, W, F, N)
    look = old_look(P, F, uv, rm)
    log("old colours: cream %s, brown %s, roughness %s" % tuple(c.round(3) for c in look))
    x0, y0, w, h = block = free_block(uv[~rm])
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if rm[f.index]], context="FACES")
    for _ in range(3):           # crumbs: faces hanging on the hole's edge by one side
        crumbs = [f for f in bm.faces if sum(len(e.link_faces) == 1 for e in f.edges) >= 2]
        if not crumbs:
            break
        bmesh.ops.delete(bm, geom=crumbs, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    keep_biggest(bm)
    dl, uvl = bm.verts.layers.deform.verify(), bm.loops.layers.uv.active
    loops = edge_loops(bm)
    hole = loops[-1]
    for l in loops[:-1]:
        if len(l) >= 3:
            bm.faces.new(l)
    hole = even_edge(bm, hole)
    for _ in range(2):           # the edge evened out a little (its zigzag shows beside the sack)
        now = [v.co.copy() for v in hole]
        for i, v in enumerate(hole):
            v.co = now[i].lerp((now[i - 1] + now[(i + 1) % len(now)]) * .5, .4)
    col = {name: i for i, name in enumerate(N)}
    hips = col["hips"]
    for v in bm.verts:           # the old pouch bones' share of the body's skin goes to the hips
        d = v[dl]
        s = 0.0
        for g in (col[x] for x in SACK):
            if g in d:
                s += d[g]
                del d[g]
        if s > 0:
            d[hips] = d.get(hips, 0.0) + s
    # the patch: a belly's skin stretched over the hole, sunk behind the sack; its weights spread in from the edge
    n = len(hole)
    ring1 = {v for h in hole for e in h.link_edges for v in (e.other_vert(h),)} - set(hole)
    for v, k in [(v, .75) for v in hole] + [(v, .35) for v in ring1]:      # folded thighs would push the edge into the sack
        if v.co.z < 1.95 and v.co.y < .55:
            k *= float(smooth((v.co.z - 1.25) / .35)) if abs(v.co.x) > .3 else 1.0      # by the knee it stays the leg's
            d = v[dl]
            moved = 0.0
            for g in (col[x] for x in ("thigh_l", "thigh_r") if x in col):
                if g in d:
                    moved += d[g] * k
                    d[g] = d[g] * (1 - k)
            if moved > 0:
                d[hips] = d.get(hips, 0.0) + moved
    names = sorted({gi for v in hole for gi in v[dl].keys()} | {hips})
    edge = np.array([v.co[:] for v in hole])
    share = np.array([[v[dl].get(gi, 0.0) for gi in names] for v in hole])
    mid, m_share = edge.mean(0), share.mean(0)
    keep = [1 - k for k in (.36, .72)]
    X = np.concatenate([edge] + [mid + (edge - mid) * k for k in keep] + [mid[None]])
    Y = np.concatenate([share] + [m_share + (share - m_share) * k for k in keep] + [m_share[None]])
    near = {i: [] for i in range(n, len(X))}
    for r in (1, 2):
        for i in range(n):
            near[r * n + i] = [r * n + (i - 1) % n, r * n + (i + 1) % n, (r - 1) * n + i, (r + 1) * n + i if r < 2 else len(X) - 1]
    near[len(X) - 1] = list(range(2 * n, 3 * n))
    for _ in range(300):
        for i, q in near.items():
            X[i], Y[i] = X[q].mean(0), Y[q].mean(0)
    deep = np.array([0.0] * n + [.20] * n + [.36] * (n + 1))       # (thighs folded in the crouch push it forward)
    X[:, 1] = np.maximum(X[:, 1], np.where(X[:, 2] < rim_height(math.pi) + RIM_R, BACK_Y + deep, -9))
    Y *= (1 - np.array([0.0] * n + [.6] * n + [1.0] * (n + 1)))[:, None]
    Y[:, names.index(hips)] += 1 - Y.sum(1)
    rings, vs = [hole], []
    for p, q in zip(X[n:], Y[n:]):
        v = bm.verts.new(p)
        for gi, w_ in zip(names, q):
            if w_ > .004:
                v[dl][gi] = float(w_)
        vs.append(v)
    rings += [vs[:n], vs[n:2 * n]]
    centre = vs[-1]
    patch = [bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i])) for a, b in zip(rings, rings[1:]) for i in range(n)]
    patch += [bm.faces.new((rings[-1][i], rings[-1][(i + 1) % n], centre)) for i in range(n)]
    # the sack
    R, kind = sack()
    M = len(R)
    sv = [[bm.verts.new(p) for p in ring] for ring in R]
    out_mid = bm.verts.new((0, CY, FLOOR - WALL - .004))
    in_mid = bm.verts.new((0, CY, FLOOR))
    s0 = np.linalg.norm(R[0] - np.array([0, CY, FLOOR - WALL]), axis=1).mean()
    s1 = np.linalg.norm(R[-1] - np.array([0, CY, FLOOR]), axis=1).mean()
    prof = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(R, axis=0), axis=2).mean(1))])
    vv = (s0 + prof) / (s0 + prof[-1] + s1)
    pad = 6 / 2048

    def place(j, v):
        return x0 + pad + (w - 2 * pad) * j / SEG, y0 + pad + (h - 2 * pad) * v

    def face(verts, places):
        f = bm.faces.new(verts)
        f.smooth = True
        for lp, p in zip(f.loops, places):
            lp[uvl].uv = p
    for j in range(SEG):         # phi runs from straight ahead toward its left (+x): seen from outside, left to right
        jj = (j + 1) % SEG
        for r in range(M - 1):
            face((sv[r][j], sv[r][jj], sv[r + 1][jj], sv[r + 1][j]),
                 (place(j, vv[r]), place(j + 1, vv[r]), place(j + 1, vv[r + 1]), place(j, vv[r + 1])))
        face((out_mid, sv[0][jj], sv[0][j]), (place(j + .5, 0), place(j + 1, vv[0]), place(j, vv[0])))
        face((in_mid, sv[-1][j], sv[-1][jj]), (place(j + .5, 1), place(j, vv[-1]), place(j + 1, vv[-1])))
    for f in patch:
        f.smooth = True
        for lp in f.loops:
            lp[uvl].uv = place(4 + 2 * lp.vert.co.x, vv[4] + .02 * lp.vert.co.z)
    # the sack's weights: its bottom, its front, its sides, its back; the back edge goes with the belly's skin
    g = {x: col[x] for x in SACK}
    g["pouch_floor"] = low.vertex_groups.new(name="pouch_floor").index
    belly = [v for v in hole if v.co.z > 1.85]
    for ring in sv:
        for j, v in enumerate(ring):
            phi = 2 * math.pi * j / SEG
            a = off_ahead(phi)
            up = float(smooth((v.co.z - FLOOR - .06) / max(rim_height(phi) - FLOOR - .1, .1)))   # 0 at the bottom, 1 at the rim
            ahead = float(1 - smooth((a - 25) / 50))
            back = float(smooth((a - 105) / 50))
            side = max(1 - ahead - back, 0.0)
            hold = back * float(smooth((v.co.z - 1.72) / .2))
            share = {"pouch_floor": (1 - up) * (1 - .7 * back), "pouch": (1 - up) * .7 * back + up * (back + (1 - back) * .12),
                     "pouch_lip": up * ahead * .88, "pouch_l" if math.sin(phi) > 0 else "pouch_r": up * side * .88}
            d = v[dl]
            for name, w_ in share.items():
                if w_ > .004:
                    d[g[name]] = w_ * (1 - hold)
            if hold > .01:
                near = min(belly, key=lambda q: (q.co - v.co).length)
                for gi, w_ in near[dl].items():
                    d[gi] = d.get(gi, 0.0) + w_ * hold
    out_mid[dl][g["pouch_floor"]] = 1.0
    in_mid[dl][g["pouch_floor"]] = 1.0
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    for v in bm.verts:           # at most four bones a vertex, their weights one in all
        d = v[dl]
        items = sorted(d.items(), key=lambda kv: -kv[1])
        for gi, _ in items:
            del d[gi]
        s = sum(w_ for _, w_ in items[:4])
        for gi, w_ in items[:4]:
            if w_ / s > .004:
                d[gi] = w_ / s
    bm.to_mesh(me)
    bm.free()
    if me.has_custom_normals:
        with bpy.context.temp_override(object=low, active_object=low, selected_objects=[low]):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    me.update()
    even_hips(low)
    bones(arm)
    paint(block, vv, kind, look)
    log("faces %d (was %d), vertices %d; a hole of %d, %d small ones; the sack's corner of the maps %s px"
        % (len(me.polygons), len(F), len(me.vertices), n, len(loops) - 1, [round(c * 2048) for c in block]))
    dump(low, arm)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, relative_remap=False)
    export(low, arm)


if __name__ == "__main__":
    main()
