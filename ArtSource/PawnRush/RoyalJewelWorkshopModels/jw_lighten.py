"""Lightening and far halves of the jewel workshop (R1123, 12-22; the user: "시트랑 비교해가면서 경량화, LOD 적용시키고").

    blender -b --factory-startup --python jw_lighten.py -- tune <i> <n>     -> stills/lighten/light_<i>.json and *_pair.png
    blender -b --factory-startup --python jw_lighten.py -- join             -> jw_light.json (jw_map.py reads it)

Near: every shared mesh is built again with fewer sides on its round things, step by step; after each step the same three
pictures as before (two at its densest places from as near as a player gets to it, one of the whole). The step before more
than NEAR_MAX of its pixels change is kept. The measure was set by eye on the loft's capital and the stand's scroll: up to
5 % only the glints on the gold move; collapsing edges smears the gold at any ratio, so the near model never collapses.
Far (from FAR m, Unity's switch at LOD bias 1): fewer sides still, then collapsed; set by eye the same way (up to a third of
its pixels at 20 m, the glints again).
"""
import glob, json, math, os, sys, time
import bpy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import jw_kit as k, jw_map as m
from mathutils import Vector
import pg_top_lighten as P

OUT = os.path.join(k.STILLS, "lighten")
FAR = 20.0
NEAR_MAX, WHOLE_MAX, FAR_MAX = .055, .055, .35
MIN_PLACED = 2500
# how near the course lets one come (m); the rest NEAR
NEAR = 2.5
AT = {"half column": 5, "corbel": 4, "cornice bracket": 13, "cornice": 13, "ceiling rosette": 15, "window tracery": 6, "loft capital": 5,
      "loft column foot": 6, "column shaft": 5, "stand scroll": 5, "claw wall bracket": 7, "claw gantry": 6, "claw trolley": 6, "hanger": 5,
      "sieve collars": 7, "sieve shaft": 6, "sieve gantry": 5, "truss leg": 4, "grinding shaft": 4, "arm head": 3, "claw chain": 4, "spilt": 7,
      "big grindstone": 4, "pier": 3, "crown cushion": 3, "raw heap": 3, "grindstone well": 5, "mirror": 5}
# the pairs looked at by eye, and each piece beside its sheet cell (jw_light_cells.py): round joints, bolts and balls, and above
# all the scrolls (the user: "복잡한 소용돌이 장식품 ... 신경 써줘서"), showed their corners a step or two before the measure did
EYE = {"loft capital": 1.0, "half column": 1.0, "stand scroll": 1.0, "claw wall bracket": 1.0, "crown cushion": .8, "loft column foot": .8,
       "grindstone against": .85, "grindstone with": .85, "arm": .8, "saw housing": .8, "rail 43": .8, "rail 2.5": .8, "rail 3": .8}
EYE_MIN = .65
PAINTED = set()
SIDES = (.8, .65, .5, .4)
FARS = ((.8, .6), (.8, .45), (.7, .36), (.6, .28))


def at(name):
    hit = [q for q in AT if name.startswith(q)]
    return AT[max(hit, key=len)] if hit else NEAR


def dense(me, n=2):
    """The middles of the n densest .7 m cells."""
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v); v = v.reshape(-1, 3)
    key = np.floor(v / .7).astype(int)
    u, inv, cnt = np.unique(key, axis=0, return_inverse=True, return_counts=True)
    out = []
    for i in np.argsort(-cnt):
        c = v[inv.ravel() == i].mean(axis=0)
        if all(np.linalg.norm(c - q) > 1.2 for q in out):
            out.append(c)
        if len(out) == n:
            break
    return [Vector(q.tolist()) for q in (out * n)[:n]]


class Booth:
    def __init__(self):
        self.sc, self.cam = k.still_setup(800, 600, lens=40)
        m.interior_light(self.sc)
        self.sc.render.film_transparent = True
        self.sc.eevee.taa_render_samples = 8
        self.sc.render.image_settings.compression = 0
        self.cam.data.clip_start, self.cam.data.clip_end = .02, 500
        self.ob = bpy.data.objects.new("booth", bpy.data.meshes.new("none"))
        bpy.context.scene.collection.objects.link(self.ob)
        self.tmp = os.path.join(OUT, "_%d.png" % os.getpid())

    def views(self, me, name):
        c = [Vector(p) for p in self.bound(me)]
        lo, hi = Vector([min(p[i] for p in c) for i in range(3)]), Vector([max(p[i] for p in c) for i in range(3)])
        a, b = dense(me)
        d, mid, size = at(name), (lo + hi) / 2, (hi - lo).length
        hang = -20 if d >= 4 and name not in ("raw heap", "spilt", "loft column foot", "grindstone well", "big grindstone") else 15
        # -y is a wall piece's front
        return [("near", a, 25, hang, d), ("near2", b, -40, hang, d), ("whole", mid, 30, 12, max(size * 1.2, d)), ("far", mid, 25, 5, max(FAR, size * .8))]

    def bound(self, me):
        self.ob.data = me
        bpy.context.view_layer.update()
        return self.ob.bound_box

    def shot(self, me, v, keep=None):
        self.ob.data = me
        k.aim(self.cam, v[1], v[2], v[3], v[4])
        self.sc.render.filepath = keep or self.tmp
        bpy.ops.render.render(write_still=True)
        return P.pixels(keep or self.tmp)


def tune_one(bo, name):
    full = m.make(name)
    if any(x.name not in PAINTED for x in full.materials):
        k.preview_materials()
        PAINTED.update(x.name for x in bpy.data.materials)
    vs = bo.views(full, name)
    base = {v[0]: bo.shot(full, v) for v in vs}
    n0 = k.tri_count(full)

    def tryout(d, r, names, lim):
        me = m.make(name, d, r)
        ch = {}
        for v in vs:
            if v[0] in names:
                ch[v[0]] = P.changed(base[v[0]], bo.shot(me, v))
                if ch[v[0]] > lim[v[0]]:
                    break
        n = k.tri_count(me)
        ok = all(ch[q] <= lim[q] for q in ch)
        bo.ob.data = full                                  # removing a mesh takes its objects along
        bpy.data.meshes.remove(me)
        return ok, n, ch
    lim = {"near": NEAR_MAX, "near2": NEAR_MAX, "whole": WHOLE_MAX, "far": FAR_MAX}
    best, count = (1.0, 1.0), n0
    for d in SIDES:
        ok, n, ch = tryout(d, 1.0, ("near", "near2", "whole"), lim)
        if not ok:
            print("[light]    %s stops at %.2f: %s" % (name, d, {q: round(x, 3) for q, x in ch.items()}))
            break
        if n < count * .99:
            best, count = (d, 1.0), n
    far, fc = best, count
    for d, r in FARS:
        cand = (max(best[0] * d, .35), r)
        ok, n, ch = tryout(*cand, ("far",), lim)
        if ok and n < fc:
            far, fc = cand, n
    if best != (1.0, 1.0):
        me, safe = m.make(name, *best), name.replace(" ", "_")
        row = []
        for v in vs[:2]:
            a, b = os.path.join(OUT, safe + "_a.png"), os.path.join(OUT, safe + "_b.png")
            bo.shot(full, v, a); bo.shot(me, v, b)
            P.pair(a, b, os.path.join(OUT, "%s_%s_pair.png" % (safe, v[0])))
            os.remove(a); os.remove(b)
    return {"near": list(best), "far": list(far), "tris": [n0, count, fc]}


def main(argv):
    if argv[0] == "join":
        out = {}
        for f in sorted(glob.glob(os.path.join(OUT, "light_*.json"))):
            out.update(json.load(open(f)))
        for q, d in EYE.items():
            out.setdefault(q, {"near": [1.0, 1.0], "far": [.5, .5]})["near"][0] = d
        for q in out.values():
            q["near"][0] = max(q["near"][0], EYE_MIN)
        json.dump(out, open(os.path.join(k.HERE, "jw_light.json"), "w"), indent=0, sort_keys=True)
        print("joined", len(out))
        return
    i, n = int(argv[1]), int(argv[2])
    only = argv[3].split(",") if len(argv) > 3 else None
    os.makedirs(OUT, exist_ok=True)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    keep = k.preview_materials
    k.preview_materials = lambda: None
    m.build_all()
    k.preview_materials = keep
    placed = {}
    for c in m.ROOT.values():
        for o in list(c.objects):
            nm = o.data.name[3:]
            if nm in m.MAKE:
                placed[nm] = placed.get(nm, 0) + k.tri_count(o.data)
            bpy.data.objects.remove(o)
    names = sorted((q for q in placed if placed[q] >= MIN_PLACED), key=lambda q: -placed[q])
    names = [q for q in names if q in only] if only else names[i::n]
    bo, path, out = Booth(), os.path.join(OUT, "light_%d.json" % i), {}
    if os.path.exists(path) and only:
        out = json.load(open(path))
    for q in names:
        t = time.time()
        out[q] = tune_one(bo, q)
        r = out[q]
        print("[light] %-26s %6d -> %6d -> far %6d  near %s far %s  %.0fs" % (q, *r["tris"], r["near"], [round(x, 2) for x in r["far"]], time.time() - t), flush=True)
        json.dump(out, open(path, "w"))
    if os.path.exists(bo.tmp):
        os.remove(bo.tmp)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
