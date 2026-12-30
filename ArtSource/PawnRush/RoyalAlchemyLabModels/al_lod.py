"""Royal alchemy lab (R1122): the whole hall with its near and far models, to choose where one takes over from the other, 2026-12-29.

    al_lod.py -- count            what is drawn from every still's eye, by the distance of the change
    al_lod.py -- shot VIEW,VIEW MODE MODE   MODE near | far | mix (the far model beyond FAR metres of a part's box; mix14: beyond 14) | heavy (with AL_HEAVY=1: before al_light.py)
"""
import math, os, sys
import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.argv, ARGS = sys.argv[:1] + ["--", "none"], sys.argv[sys.argv.index("--") + 1:]
import al_props as D              # noqa: E402
H, T, W, F = D.H, D.T, D.W, D.F
OUT = os.path.join(HERE, "stills", "lod")
FAR = {"Hall": 28.0, "": 20.0}                                    # metres from a part's box: the walls are looked at longest


def far_from(o):
    return FAR["Hall" if o.data.name.startswith("AL_Hall") else ""]


def scene():
    """[(near object, far object, box middle, half size)]"""
    T.A.rk.LIB = T.A.LIB
    H.ring(False), H.ring(True)
    import al_floor
    for q in (D.X, D.S, D.W, D.P, D.F, al_floor, D):
        for lo in (False, True):
            q.build(lo)
            if q is D:
                D.furnish()
    bpy.context.view_layer.update()
    made = {}
    for o in bpy.data.objects:
        if o.type != "MESH" or not len(o.data.polygons) or (o.name.startswith("AL_Prop_") and tuple(o.matrix_world.translation) == (0, 0, 0)):
            continue
        lo = "_LOD1" in o.data.name
        kind = (o.data.name.replace("_LOD1", "").split(".")[0], tuple(np.round(np.array(o.matrix_world).ravel(), 2)))
        made.setdefault(kind, {})[lo] = o
    out, odd = [], []
    for kind, pair in made.items():
        if len(pair) < 2:
            odd.append(kind[0])
            continue
        a, b = pair[False], pair[True]
        P = np.array([a.matrix_world @ Vector(c) for c in a.bound_box])
        out.append((a, b, (P.min(0) + P.max(0)) / 2, np.ptp(P, 0) / 2))
    print("AL_LOD pairs", len(out), "without a pair", sorted(set(odd)))
    return out


def size(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def away(eye, mid, half):
    return float(np.linalg.norm(np.maximum(np.abs(np.array(eye) - mid) - half, 0)))


def views():
    out = {}
    for n, q in (("stem", D.X), ("still", D.S), ("tower", D.W), ("pier", D.P), ("flask", D.F), ("props", D)):
        for k, v in getattr(q, "VIEWS", {}).items():
            if len(v) == 3 and len(tuple(v[0])) == 3 and k != "whole":
                out[n + "_" + k] = (tuple(v[0]), tuple(v[1]), v[2])
    return out


def count():
    parts = scene()
    n = {o.data.name: size(o) for a, b, *_ in parts for o in (a, b)}
    seen = {a.data.name: len(a.data.vertices) for a, *_ in parts}
    print("AL_LOD near %d far %d objects %d; meshes: near vertices %d" % (sum(n[a.data.name] for a, *_ in parts), sum(n[b.data.name] for _, b, *_ in parts), len(parts), sum(seen.values())))
    group = {}
    for a, b, *_ in parts:
        g = group.setdefault(a.data.name.split("_")[1][:7], [0, 0, 0])
        g[0] += n[a.data.name]
        g[1] += n[b.data.name]
        g[2] += 1
    print("AL_LOD groups", group)
    for name, (eye, to, lens) in views().items():
        look = np.array(to) - np.array(eye)
        look = look / np.linalg.norm(look)
        row = []
        for far in (0, 16, 20, None, 28, 999):
            every = front = 0
            for a, b, mid, half in parts:
                k = n[(a if away(eye, mid, half) < (far_from(a) if far is None else far) else b).data.name]
                every += k
                d = mid - np.array(eye)
                r = np.linalg.norm(half)
                if np.linalg.norm(d) < r or (d @ look) > -r and math.acos(np.clip(d @ look / max(1e-6, np.linalg.norm(d)), -1, 1)) < math.radians(50) + math.asin(min(1, r / max(r, np.linalg.norm(d)))):
                    front += k
            row.append("%s:%dk/%dk" % ("chosen" if far is None else far, every // 1000, front // 1000))
        print("AL_LOD", name, "z %.0f" % eye[2], *row)


def shot(names, modes):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    sc, cam = T.A.jw._studio(T.k, 1400, 900)
    parts = scene()
    T.mood(sc)
    W.lights(sc, (((-34, -8, 22), (-22, 12, 4), (.78, .85, 1.0), 9000, 8), ((26, -20, 27), (20, -2, 12), (1.0, .74, .62), 9000, 8), ((14, 28, 20), (19, 12, 9), (1.0, .78, .60), 6500, 8),
                  ((-14, 6, 30), (-3, 20, 17), (1.0, .80, .52), 7000, 8), ((-9, 24, 27), (0, 37, 17), (1.0, .72, .38), 5000, 7), ((-14, -14, 12), (-18, 0, 3), (.86, .88, 1.0), 3500, 6),
                  ((-10, -6, 24), (-38, -6, 13), (.80, .88, 1.0), 9000, 9), ((10, -6, 24), (38, -6, 13), (1.0, .66, .54), 9000, 9), ((8, -12, 24), (24, -34, 13), (.92, .86, .92), 6000, 8)))
    keep = {o for a, b, *_ in parts for o in (a, b)}
    for o in bpy.data.objects:
        if o.type == "MESH" and o not in keep and o.data.name.startswith("AL_"):
            o.hide_render = True
    for name in names:
        eye, to, lens = views()[name]
        cam.data.lens, cam.location = lens, Vector(eye)
        cam.rotation_euler = (Vector(to) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        for mode in modes:
            for a, b, mid, half in parts:
                near = mode in ("near", "heavy") or mode.startswith("mix") and away(eye, mid, half) < float(mode[3:] or far_from(a))
                a.hide_render, b.hide_render = not near, near
            sc.render.filepath = os.path.join(OUT, name + "_" + mode + ".png")
            bpy.ops.render.render(write_still=True)
            print("AL_LOD shot", name, mode, flush=True)


if __name__ == "__main__":
    count() if ARGS[0] == "count" else shot(ARGS[1].split(","), ARGS[2:])
