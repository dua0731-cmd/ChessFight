"""The gallery's outside skin (R1083, 2026-12-15): out to Unity as g0/pg_outside.

    blender -b --factory-startup --python pg_g0_outside.py [-- --dry]

The user, with pictures from a free camera outside the building ("성벽 외곽 ... 블록아웃", "북쪽 끝 ... 벽이 뚫려
보여"): the gallery's models are built for the inside - their faces look into the rooms - so from outside the building
showed the grey boxes' navy (where a box still draws) or nothing at all (where a model covers the box and turns it off:
the north end looked cut open into the hall).

This lays the cream ashlar (the slot "stone", PG_Stone) over every outward face of the grey box's shell, 3 cm out,
facing out. From inside each such face looks away and is culled, so the rooms look as before; openings stay open
(there is no box there to skin). The shell is read from pg_blockout.json (the Play dump of the grey box): a 1 m cell
of a box face is outside when a point just off it is in no box and in none of the rooms' air below, and at least
MIN_OUT of nine rays from it (the face's normal and eight tilted 45 degrees) leave the section without meeting a box.
Cells are merged into rectangles along each face. The vault's skylight floor ("PG ceiling"'s top over the hall) is left bare: the
vault is glass and the sky shows through it from the hall.
Hung on Content by PortraitGalleryDressing.Outside.cs; pictures only, covering nothing.
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
DRY = "--dry" in sys.argv
CELL = 1.0
GAP = .03
MIN_OUT = 4
REACH = 400.0
# the rooms' air (section frame: x, y up, z on), so a cell facing into a room is never skinned even where a few rays
# find the way out through an opening
AIR = [((-10, 0, 8), (10, 25.2, 160)), ((-6, 0, -1.5), (6, 6, 7.5)), ((-12, 18.5, 131.5), (-10, 22.5, 143)),
       ((10.5, 0, 44.9), (14.5, 13, 77)), ((-14.5, 9.5, 78), (-10.5, 17.5, 105.5)), ((-20, 9.5, 81), (-14.5, 17.5, 103)),
       ((10.5, 13.5, 108), (14.5, 24, 131))]
# (box, axis, sign) -> the part of that face left bare: the vault's floor under the glass, over the hall (|x| < 10.5);
# the ceiling's outer strips over the side rooms are skinned
SKIP = {("PG ceiling", 1, 1): lambda p: abs(p[0]) < 10.5}


def boxes():
    d = json.load(open(os.path.join(HERE, "pg_blockout.json"), encoding="utf-8"))
    nodes = d["nodes"]
    out = []
    for n in nodes:
        if n.get("draws") != "cube" or not n.get("active", True):
            continue
        m = n["matrix"]
        if abs(m[1]) + abs(m[2]) + abs(m[4]) + abs(m[6]) + abs(m[8]) + abs(m[9]) > 1e-4:
            continue
        c = np.array((m[3], m[7], m[11]))
        s = np.abs(np.array((m[0], m[5], m[10])))
        if s.min() < .02:
            continue
        out.append((n["name"], n["path"], c - s / 2, c + s / 2))
    return out


def main():
    bx = boxes()
    lo = np.array([b[2] for b in bx])
    hi = np.array([b[3] for b in bx])
    air_lo = np.array([a[0] for a in AIR], float)
    air_hi = np.array([a[1] for a in AIR], float)

    def inside(p, skip):
        hit = np.all((lo - 1e-3 <= p) & (p <= hi + 1e-3), axis=1)
        hit[skip] = False
        return hit.any()

    def in_air(p):
        return np.all((air_lo <= p) & (p <= air_hi), axis=1).any()

    def escapes(p, d):
        inv = 1.0 / np.where(np.abs(d) < 1e-9, 1e-9, d)
        t0 = (lo - p) * inv
        t1 = (hi - p) * inv
        tn = np.minimum(t0, t1).max(axis=1)
        tf = np.maximum(t0, t1).min(axis=1)
        return not np.any((tn <= tf) & (tf > 0) & (tn < REACH))

    rects = []
    for bi, (name, path, a, b) in enumerate(bx):
        if path.count("/") != 1:          # only the shell (Content's own boxes), not pieces riding devices
            continue
        for ax in range(3):
            for sg in (-1, 1):
                bare = SKIP.get((name, ax, sg), lambda p: False)
                u, v = [k for k in range(3) if k != ax]
                du, dv = b[u] - a[u], b[v] - a[v]
                if du < .1 or dv < .1:
                    continue
                nu, nv = max(1, int(round(du / CELL))), max(1, int(round(dv / CELL)))
                face = b[ax] if sg > 0 else a[ax]
                n = np.zeros(3)
                n[ax] = sg
                dirs = [n]
                for tu in (-1, 0, 1):
                    for tv in (-1, 0, 1):
                        if tu or tv:
                            d = n.copy()
                            d[u], d[v] = tu, tv
                            dirs.append(d / np.linalg.norm(d))
                grid = np.zeros((nu, nv), bool)
                for i in range(nu):
                    for j in range(nv):
                        p = np.zeros(3)
                        p[ax] = face + sg * .05
                        p[u] = a[u] + (i + .5) * du / nu
                        p[v] = a[v] + (j + .5) * dv / nv
                        if bare(p) or inside(p, bi) or in_air(p):
                            continue
                        grid[i, j] = sum(escapes(p, d) for d in dirs) >= MIN_OUT
                # merge: runs along v per column, then equal runs across neighbouring columns
                runs = {}
                for i in range(nu):
                    j = 0
                    while j < nv:
                        if not grid[i, j]:
                            j += 1
                            continue
                        j0 = j
                        while j < nv and grid[i, j]:
                            j += 1
                        runs.setdefault((j0, j), []).append(i)
                for (j0, j1), cols in runs.items():
                    cols.sort()
                    i0 = prev = cols[0]
                    for i in cols[1:] + [None]:
                        if i is not None and i == prev + 1:
                            prev = i
                            continue
                        r0, r1 = np.zeros(3), np.zeros(3)
                        r0[ax] = r1[ax] = face + sg * GAP
                        r0[u], r1[u] = a[u] + i0 * du / nu, a[u] + (prev + 1) * du / nu
                        r0[v], r1[v] = a[v] + j0 * dv / nv, a[v] + j1 * dv / nv
                        rects.append((name, ax, sg, r0, r1))
                        if i is not None:
                            i0 = prev = i
    area = {}
    for name, ax, sg, r0, r1 in rects:
        dd = np.abs(r1 - r0)
        dd[ax] = 1
        area[name] = area.get(name, 0) + dd.prod()
    for name in sorted(area, key=lambda k: -area[k]):
        print("[pg_outside] %-40s %7.1f m2" % (name, area[name]))
    print("[pg_outside] %d rectangles, %.0f m2" % (len(rects), sum(area.values())))
    if DRY:
        return

    sys.path.insert(0, HERE)
    src = open(os.path.join(HERE, "pg_g7_export.py"), encoding="utf-8").read()
    assert src.rstrip().endswith("main()")
    X = {"__file__": os.path.join(HERE, "pg_g7_export.py"), "__name__": "pg_g7_export_lib"}
    exec(compile(src.rstrip()[:-len("main()")], X["__file__"], "exec"), X)
    import bmesh
    col = X["fresh"]("outside")
    k = X["k"]
    bm = bmesh.new()
    for name, ax, sg, r0, r1 in rects:
        u, v = [q for q in range(3) if q != ax]
        corners = []
        for cu, cv in ((0, 0), (1, 0), (1, 1), (0, 1)):
            p = r0.copy()
            p[u] = r1[u] if cu else r0[u]
            p[v] = r1[v] if cv else r0[v]
            corners.append(bm.verts.new((p[0], p[2], p[1])))   # section (x, y up, z on) -> Blender (x, y on, z up)
        f = bm.faces.new(corners)
        f.normal_update()
        want = np.zeros(3)
        want[ax] = sg
        want = (want[0], want[2], want[1])
        if sum(f.normal[q] * want[q] for q in range(3)) < 0:
            f.normal_flip()
    k.new_object("pg_outside stone", bm, col, ("stone",))
    X["ZONE"] = "g0"
    X["finish"](col, "pg_outside")


main()
