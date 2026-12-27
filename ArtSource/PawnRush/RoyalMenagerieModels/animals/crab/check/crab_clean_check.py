"""crab_clean_check.py - the crab's new skin (rm_crab_clean.py, 12-26) held against the one in the game (R1121).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python crab_clean_check.py
        -- [new RM_A_Crab.fbx] [old RM_A_Crab.fbx]

Says, for the near crab and the far one: that every object of the file but the mesh and its weights is the same data
(bones, bind pose, clips, materials); that the weights are whole (4 bones at most, sum 1, no bone left empty); how far the
skin went from the old one, part by part; and that the claws still hold what they held: the fingers, the grip table the game
reads against the skin on every frame that holds somebody, the soles. --claws: that last part alone.
"""
import json
import os
import sys

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import rm_crab_fbx as F                                                                             # noqa: E402

REPO = os.path.normpath(os.path.join(HERE, "..", "..", "..", "..", "..", ".."))
IN = os.path.join("Assets", "Resources", "RoyalMenagerie", "Animals")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
NEW = ARGS[0] if ARGS and not ARGS[0].startswith("--") else os.path.join(HERE, "..", "next_1226", IN, "RM_A_Crab.fbx")
OLD = ARGS[1] if len(ARGS) > 1 else os.path.join(REPO, IN, "RM_A_Crab.fbx")
HIGH = os.path.join(HERE, "..", "rm_anim_crab.blend")


def mesh(f):
    g = [e for e in f.objects if e.id == b"Geometry"][0]
    d = {c.id: c for c in g.elems}
    v = np.array(d[b"Vertices"].props[0], float).reshape(-1, 3)
    p = np.array(d[b"PolygonVertexIndex"].props[0]).reshape(-1, 3).copy()
    p[:, 2] = ~p[:, 2]
    m = np.array([c for c in d[b"LayerElementMaterial"].elems if c.id == b"Materials"][0].props[0])
    w = np.zeros((len(v), len(f.bones)))
    for e in f.objects:
        if e.id != b"Deformer" or e.props[2] != b"Cluster": continue
        bone = [f.model_name[c] for _, c, _ in f.down.get(e.props[0], ()) if c in f.model_name][0]
        c = {x.id: x.props[0] for x in e.elems if x.props}
        if b"Indexes" in c: w[np.array(c[b"Indexes"]), f.bones.index(bone)] = np.array(c[b"Weights"], float)
    return v, p, m, w


def tree(v, p):
    return BVHTree.FromPolygons([Vector(x) for x in v], [tuple(int(k) for k in x) for x in p])


def dots(v, p, step=0.008):
    """Points all over the skin, `step` apart, and the triangle of each."""
    P, T = [], []
    for i, (a, b, c) in enumerate(v[p]):
        n = max(1, int(np.ceil(max(np.linalg.norm(b - a), np.linalg.norm(c - a), np.linalg.norm(c - b)) / step)))
        for x in range(n + 1):
            for y in range(n + 1 - x):
                P.append(a + (b - a) * x / n + (c - a) * y / n)
                T.append(i)
    return np.array(P), np.array(T)


def far(P, t):
    return np.array([t.find_nearest(Vector(x))[3] for x in P])


def seen(P, T, v, p, t):
    """Whether a point of the skin can be seen at all by somebody standing about the crab: from 16 ways round, from just
    under level to straight above, with its face turned to them and nothing before it."""
    n = np.cross(v[p[:, 1]] - v[p[:, 0]], v[p[:, 2]] - v[p[:, 0]])
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    ways = [np.array((np.cos(a) * np.cos(e), np.sin(a) * np.cos(e), np.sin(e)))
            for e in np.radians((-8, 15, 40, 80)) for a in np.radians(np.arange(0, 360, 22.5))]
    return np.array([any(n[i] @ d > 0.15 and t.ray_cast(Vector(x + n[i] * 0.0005 + d * 0.001), Vector(d), 5.0)[0] is None for d in ways) for x, i in zip(P, T)])


def fingers(a, new, old):
    """The cream fingers out of the palm (past a third of the way from the hinge to the tip): how far the skin one can see
    went, both ways, and how far each finger reaches."""
    ta, tb = tree(*new[:2]), tree(*old[:2])
    for s in "lr":
        J = a.rest["claw_dactyl_" + s][:3, 3]
        for name, bone in (("up", "claw_dactyl_"), ("low", "claw_propodus_")):
            i = a.bones.index(bone + s)
            own = old[0][old[3][:, i] > 0.98] - J
            own = own[own @ (J - a.rest["claw_propodus_" + s][:3, 3]) > 0]                 # ahead of the hinge: not the palm's back
            to = own[np.linalg.norm(own, axis=1).argmax()]
            to /= np.linalg.norm(to)

            def skin(m, t):
                own = (m[3][m[1]].mean(1)[:, i] > 0.98) & (m[2] == 1)
                P, T = dots(m[0], m[1][own], 0.006)
                along = (P - J) @ to
                on = along > along.max() / 3
                P, T = P[on], T[on]
                return P[seen(P, T, m[0], m[1][own], t)], along.max()
            (P, x), (Q, y) = skin(new, ta), skin(old, tb)
            dp, dq = far(P, tb), far(Q, ta)
            print("   %s finger %s: new to old %.1f / %.1f / %.1f mm (50 %%, 95 %%, most), old to new %.1f / %.1f / %.1f; it reaches %.1f mm (was %.1f)" % (
                name, s, *(1e3 * np.percentile(dp, (50, 95, 100))), *(1e3 * np.percentile(dq, (50, 95, 100))), 1e3 * x, 1e3 * y))


def compare(new, old, what):
    a, b = F.CrabFile(new), F.CrabFile(old)
    other = {b"Geometry"}
    same, off = 0, []
    skins = lambda f: {e.props[0] for e in f.objects if e.id == b"Deformer" and e.props[2] == b"Cluster"}
    ka, kb = skins(a), skins(b)
    for x, y in zip(a.objects, b.objects):
        if x.id in other: continue
        if x.props[0] in ka:
            keep = lambda e: [c for c in e.elems if c.id not in (b"Indexes", b"Weights")]
            ok = list(x.props) == list(y.props) and all(F.same_data(p, q) for p, q in zip(keep(x), keep(y)))
        else: ok = F.same_data(x, y)
        same += ok
        if not ok: off.append(x.props[1])
    rest = all(F.same_data(x, y) for x, y in zip(a.root.elems, b.root.elems) if x.id != b"Objects")
    print("== %s: %d objects the same, %d not %s; links, definitions, settings the same: %s; clips %d / %d" % (
        what, same, len(off), off[:4], rest and len(a.objects) == len(b.objects) and ka == kb, len(a.clips), len(b.clips)))
    va, pa, ma, wa = mesh(a)
    vb, pb, mb, wb = mesh(b)
    print("   triangles %d (was %d), vertices %d (was %d), by slot %s (was %s)" % (
        len(pa), len(pb), len(va), len(vb), np.bincount(ma, minlength=5).tolist(), np.bincount(mb, minlength=5).tolist()))
    empty = [x for i, x in enumerate(a.bones) if not (wa[:, i] > 0).any()]
    print("   weights: most bones a vertex %d, sum off 1 by %.1e at most; bones without a vertex %s (was %s)" % (
        (wa > 0).sum(1).max(), np.abs(wa.sum(1) - 1).max(), empty, [x for i, x in enumerate(b.bones) if not (wb[:, i] > 0).any()]))
    print("   box %s .. %s (was %s .. %s)" % (va.min(0).round(3), va.max(0).round(3), vb.min(0).round(3), vb.max(0).round(3)))
    return a, b, (va, pa, ma, wa), (vb, pb, mb, wb)


def moved(a, new, old, high):
    """How far the skin that can be seen went, by limb: the new one from the old, the old one from the new, and the new one
    from the crab both were drawn after."""
    ta, tb = tree(*new[:2]), tree(*old[:2])

    def look(s, t):
        P, T = dots(s[0], s[1], 0.012)
        on = seen(P, T, s[0], s[1], t)
        P, T = P[on], T[on]
        k = s[3][s[1][T]].mean(1).argmax(1)
        return P, np.array([a.bones[i].rsplit("_", 1)[0] if "_" in a.bones[i] else a.bones[i] for i in k])
    P, kp = look(new, ta)
    Q, kq = look(old, tb)
    dp, dq, hp = far(P, tb), far(Q, ta), far(P, high)
    print("   the skin one can see, mm: 50 %, 95 %, most (where), share past 20 mm | new to old | old to new | new to Tripo's own")
    row = lambda P, d: "%4.1f %5.1f %5.1f %-22s %4.1f %%" % (*(1e3 * np.percentile(d, (50, 95, 100))), P[d.argmax()].round(2), 100 * (d > 0.02).mean())
    for k in sorted(set(kp)) + ["all"]:
        i, j = (kp == k, kq == k) if k != "all" else (kp != "", kq != "")
        if j.any(): print("     %-14s %s | %s | %s" % (k, row(P[i], dp[i]), row(Q[j], dq[j]), row(P[i], hp[i])))


def held(a, new, old):
    """The table the game reads (claw_table.json, the same numbers as RoyalMenagerieCrabGripTable.cs), on both skins: on every
    frame that holds somebody, how far each jaw's skin is from the grip point G; and the table's hinge J against the clip's own
    bone (the table stands with the walking body's drop in it, the clip without). Only skin that is all one jaw's: the old
    crab had a web between the fingers that stretched into the open jaws."""
    table = json.load(open(os.path.join(HERE, "..", "claw_table.json"), encoding="utf-8"))
    rig = lambda q: np.array((q[2], -q[0], q[1]))                       # x front, y up, z the crab's left -> the file's
    print("   the grip table on the skin: each jaw's nearest skin to G, mm, new (was), over the frames that hold")
    hinge, worst = 0.0, 0.0
    skins = {}
    for s in "lr":
        for tag, m in (("new", new), ("old", old)):
            for jaw in ("claw_propodus_", "claw_dactyl_"):
                P, T = dots(m[0], m[1], 0.008)
                W = m[3][m[1][T]].mean(1)
                on = W[:, a.bones.index(jaw + s)] > 0.98
                skins[s, tag, jaw] = np.c_[P[on], np.ones(on.sum())]
    for clip in sorted(table["clips"]):
        row, s = table["clips"][clip], "l" if "_L_" in clip else "r"
        if "Miss" in clip: continue
        first = table["frames"]["snap"] if "Strike" in clip else 0
        last = table["frames"]["shake_release"] - 1 if "Shake" in clip else len(row["G"]) - 1
        out = {(t, j): [] for t in ("new", "old") for j in ("claw_propodus_", "claw_dactyl_")}
        for k in range(first, last + 1):
            W = a.world(a.local(clip, k))
            down = np.array((0, 0, table["walk"]["drop"]))
            hinge = max(hinge, np.linalg.norm(W["claw_dactyl_" + s][:3, 3] + down - rig(row["J"][k])))
            for t, j in out:
                M = W[j + s] @ np.linalg.inv(a.rest[j + s])
                out[t, j].append(np.linalg.norm((skins[s, t, j] @ M.T)[:, :3] - (rig(row["G"][k]) - down), axis=1).min())
        x = {q: 1e3 * np.array(v) for q, v in out.items()}
        d = [np.abs(x["new", j] - x["old", j]).max() for j in ("claw_propodus_", "claw_dactyl_")]
        worst = max(worst, *d)
        print("     %-24s low jaw %5.1f..%5.1f (was %5.1f..%5.1f)  up jaw %5.1f..%5.1f (was %5.1f..%5.1f)" % (
            clip, *(e for j in ("claw_propodus_", "claw_dactyl_") for t in ("new", "old") for e in (x[t, j].min(), x[t, j].max()))))
    print("     most a jaw's skin came nearer or went away at G: %.1f mm; the table's hinge J against the clips' bone: %.2f mm off at most" % (worst, 1e3 * hinge))


if __name__ == "__main__":
    import bpy
    with bpy.data.libraries.load(HIGH) as (src, dst):
        dst.objects = ["Crab_high"]
    me = dst.objects[0].data
    high = tree(np.array([x.co[:] for x in me.vertices]), np.array([q.vertices[:] for q in me.polygons]))
    a, b, new, old = compare(NEW, OLD, "near")
    if "--claws" not in ARGS: moved(a, new, old, high)
    fingers(a, new, old)
    held(a, new, old)
    for n in range(1, 5):
        for s in "lr":
            i = a.bones.index("leg%d_tip_%s" % (n, s))
            print("   sole %d%s %.1f mm (was %.1f)" % (n, s, 1e3 * new[0][new[3][:, i] > 0.5][:, 2].min(), 1e3 * old[0][old[3][:, i] > 0.5][:, 2].min()), end="")
    print()
    lod = lambda p: os.path.join(os.path.dirname(p), "LOD", "RM_A_Crab_LOD1.fbx")
    if "--claws" not in ARGS and os.path.exists(lod(NEW)) and os.path.exists(lod(OLD)):
        a, b, new, old = compare(lod(NEW), lod(OLD), "far (LOD1)")
        moved(a, new, old, high)
