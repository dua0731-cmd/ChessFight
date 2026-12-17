"""K3 the brick vault and the iron-banded round stone columns (R1097, rk-north, 2026-12-13).

    blender -b --factory-startup --python rk_k3_vault.py [-- stills]

Sheets A02 (the brick vault: brick webs, stone-edged arches) and A01 (the column: a square plinth, a torus base, a shaft of
stone drums with two riveted iron bands, a cushion capital and an abacus), concept C (groined brick vaults on round
columns, deep red brick arches between the bays).

The builder has no ceiling (its walls stop at WallTop 24; the design says a 32 m ceiling): the vault springs at 24 and
rises 8 m. The room (x -38 .. 52, y 0 .. 112) is cut into bays on the lines x -38, -15.5, 5.5, 26.6, 52 and y 0, 26, 52,
78, 112: groin vaults (two elliptic barrels crossed; each of a bay's four webs is one barrel, so the groins are sharp)
of brick, a brick arch rib under every bay line, the walls' lunettes filled in brick, a stone corbel where a rib lands
on a wall. The nine columns stand on the inside crossings, all on the cooks' floor and clear of the way, the devices
and the cooks (checked against RoyalKitchenBuilder: the worktable y 61 .. 69, the range and ash pit x 28 .. 50 from
y 56, the hearth from y 96, the cooks' places; a column is 3 m across, its plinth 3.8). Pictures only (no colliders in
the builder for them: nobody walks there - the cooks' floor is a KillVolume).
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rk_k3_common as k3   # noqa: E402
from rk_k3_common import *  # noqa: E402,F401,F403
import rk_k3_hearth as hearth   # noqa: E402  (arch_ring)

SLOTS = ["brick", "stone", "iron", "brass"]
BRICK, STONE, IRON, BRASS = range(4)

XS = [RoomX0, -15.5, 5.5, 26.6, RoomX1]
YS = [0.0, 26.0, 52.0, 78.0, RoomZ1]
SPRING, RISE = WallTop, 8.0
RIB_D, RIB_W = .95, 1.5       # the arch ribs: depth under the web, width
COL_R = 1.45


def ell_arc(half, rise, n=400):
    """Arc length table of the quarter ellipse x = half * u, z = rise * sqrt(1 - u^2) for u in [-1, 1]."""
    us = [-1 + 2 * i / n for i in range(n + 1)]
    pts = [(half * u, rise * math.sqrt(max(0.0, 1 - u * u))) for u in us]
    acc = [0.0]
    for a, b in zip(pts, pts[1:]):
        acc.append(acc[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    return us, acc


def arc_at(table, u):
    us, acc = table
    i = min(len(us) - 2, max(0, int((u + 1) / 2 * (len(us) - 1))))
    f = (u - us[i]) / (us[i + 1] - us[i])
    return acc[i] + (acc[i + 1] - acc[i]) * f


def bay(bm, uv, x0, x1, y0, y1, n=14):
    """A groin vault over the bay: four webs, each a triangle from a bay edge to the centre, on its own barrel."""
    xc, yc, hx, hy = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
    tx, ty = ell_arc(hx, RISE), ell_arc(hy, RISE)

    def p_of(u, v, along_y):
        # along_y: the barrel whose axis runs along y (its section is in x): z from u; else from v
        z = SPRING + RISE * math.sqrt(max(0.0, 1 - (u * u if along_y else v * v)))
        return Vector((xc + u * hx, yc + v * hy, z))

    def uv_of(u, v, along_y):
        # bricks: courses along the barrel's axis, U along the axis, V the arc length round the section
        return (yc + v * hy, arc_at(tx, u)) if along_y else (xc + u * hx, arc_at(ty, v))
    for side in range(4):
        # 0: south edge (v = -1), 1: north (v = 1) -> the barrel along y; 2: west (u = -1), 3: east (u = 1) -> along x
        along_y = side < 2
        sgn = -1 if side in (0, 2) else 1
        grid = []
        for i in range(n + 1):
            t = i / n                      # 0 at the edge, 1 at the centre
            row = []
            m = n - i
            for j in range(m + 1):
                s = (j / m * 2 - 1) if m else 0.0
                w = s * (1 - t)
                e = sgn * (1 - t)
                u, v = (w, e) if along_y else (e, w)
                row.append((p_of(u, v, along_y), uv_of(u, v, along_y)))
            grid.append(row)
        vmap = {}

        def vert(i, j):
            key = (i, j)
            if key not in vmap:
                vmap[key] = bm.verts.new(grid[i][j][0])
            return vmap[key]
        for i in range(n):
            for j in range(n - i):
                tri = [(i, j), (i, j + 1), (i + 1, j)]
                f = bm.faces.new([vert(*a) for a in tri])
                f.material_index = BRICK
                for l, a in zip(f.loops, tri):
                    l[uv].uv = grid[a[0]][a[1]][1]
                if j < n - i - 1:
                    tri = [(i, j + 1), (i + 1, j + 1), (i + 1, j)]
                    f = bm.faces.new([vert(*a) for a in tri])
                    f.material_index = BRICK
                    for l, a in zip(f.loops, tri):
                        l[uv].uv = grid[a[0]][a[1]][1]


def vault(col):
    bm = bmesh.new()
    uv = bm.loops.layers.uv.verify()
    for i in range(len(XS) - 1):
        for j in range(len(YS) - 1):
            bay(bm, uv, XS[i], XS[i + 1], YS[j], YS[j + 1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.002)
    # every face looks down into the room
    for f in bm.faces:
        if f.normal.z > 0:
            f.normal_flip()
    me = bpy.data.meshes.new("K3 vault")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("K3 vault", me)
    col.objects.link(ob)
    me.materials.append(k3.k.slot(BRICK and "brick" or "brick"))
    for p in me.polygons:
        p.use_smooth = True
    return ob


def ribs(col):
    """A dressed stone arch (sheet A02) under every bay line (the walls' lines too, against the wall)."""
    bm = bmesh.new()
    for x in XS:
        for j in range(len(YS) - 1):
            y0, y1 = YS[j], YS[j + 1]
            hy = (y1 - y0) / 2
            if x in (RoomX0, RoomX1):
                off = .75 if x == RoomX0 else -.75
            else:
                off = 0.0
            part = bmesh.new()
            n = max(9, int(math.pi * (hy + RISE) / 2 / 2.1))
            hearth.arch_ring(part, 0.0, 0.0, hy - RIB_D, RISE - RIB_D, RIB_D, RIB_W, -RIB_W / 2, n, STONE, gap=.05,
                             r=.07, seg=1)
            m = Matrix.Translation((x + off, (y0 + y1) / 2, SPRING)) @ Matrix.Rotation(math.pi / 2, 4, "Z")
            k3.merge(bm, part, m)
    for y in YS:
        for i in range(len(XS) - 1):
            x0, x1 = XS[i], XS[i + 1]
            hx = (x1 - x0) / 2
            off = .75 if y == 0.0 else (-.75 if y == RoomZ1 else 0.0)
            part = bmesh.new()
            n = max(9, int(math.pi * (hx + RISE) / 2 / 2.1))
            hearth.arch_ring(part, 0.0, 0.0, hx - RIB_D, RISE - RIB_D, RIB_D, RIB_W, -RIB_W / 2, n, STONE, gap=.05,
                             r=.07, seg=1)
            k3.merge(bm, part, Matrix.Translation(((x0 + x1) / 2, y + off, SPRING)))
    ob = k3.obj("K3 vault ribs", bm, col, SLOTS)
    k3.uvs(ob, salt=31)
    return ob


def lunettes(col):
    """The walls over 24: brick filling each bay's arch against the wall (the wall's face plane)."""
    bm = bmesh.new()
    for x, nx in ((RoomX0, 1), (RoomX1, -1)):
        for j in range(len(YS) - 1):
            y0, y1 = YS[j], YS[j + 1]
            hy, yc = (y1 - y0) / 2, (y0 + y1) / 2
            pts = [(yc + hy * math.cos(math.pi * i / 32), SPRING + RISE * math.sin(math.pi * i / 32)) for i in range(33)]
            vs = [bm.verts.new((x, y, z)) for y, z in pts]
            f = bm.faces.new(vs)
            f.normal_update()   # a new face has no normal yet: the flip test below needs it (12-14: two lunettes faced out)
            f.material_index = BRICK
            if f.normal.x * nx < 0:
                f.normal_flip()
    for y, ny in ((0.0, 1), (RoomZ1, -1)):
        for i in range(len(XS) - 1):
            x0, x1 = XS[i], XS[i + 1]
            hx, xc = (x1 - x0) / 2, (x0 + x1) / 2
            pts = [(xc + hx * math.cos(math.pi * k / 32), SPRING + RISE * math.sin(math.pi * k / 32)) for k in range(33)]
            vs = [bm.verts.new((x, y, z)) for x, z in pts]
            f = bm.faces.new(vs)
            f.normal_update()   # a new face has no normal yet: the flip test below needs it (12-14: two lunettes faced out)
            f.material_index = BRICK
            if f.normal.y * ny < 0:
                f.normal_flip()
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    ob = k3.obj("K3 vault lunettes", bm, col, SLOTS, smooth_angle=None)
    k3.uvs(ob, salt=32)
    return ob


def corbels(col):
    """Stone corbels where the ribs land on the walls (22.4 .. 24)."""
    bm = bmesh.new()

    def corbel(p, n):
        p, n = Vector(p), Vector(n)
        for k_, (dz, out, w) in enumerate(((.0, 1.0, 2.2), (-.55, .7, 1.8), (-1.0, .4, 1.4))):
            c = p + n * (out / 2) + Vector((0, 0, -.25 + dz))
            sx, sy = (out, w) if abs(n.x) > .5 else (w, out)
            block(bm, c, (sx, sy, .5 if k_ == 0 else .45), .07, 2, STONE)
    for y in YS:
        for x, n in ((RoomX0, (1, 0, 0)), (RoomX1, (-1, 0, 0))):
            yy = min(max(y, .9), RoomZ1 - .9)
            corbel((x, yy, SPRING), n)
    for x in XS[1:-1]:
        corbel((x, 0.0, SPRING), (0, 1, 0))
        corbel((x, RoomZ1, SPRING), (0, -1, 0))
    ob = k3.obj("K3 vault corbels", bm, col, SLOTS)
    k3.uvs(ob, salt=33)
    return ob


def column_mesh(col, name="K3 column", seed=0, height=SPRING):
    """One column (A01): a square plinth (two courses), a torus base, a shaft of stone drums - each drum two half rings
    with staggered vertical joints over a dark core - two riveted iron bands, a cushion capital, a square abacus.
    Origin at the foot."""
    bm = bmesh.new()
    rnd = random.Random(seed)
    R = COL_R
    # plinth
    block(bm, (0, 0, .5), (3.9, 3.9, 1.0), .12, 2, STONE)
    block(bm, (0, 0, 1.35), (3.5, 3.5, .7), .1, 2, STONE)
    k3.lathe_into(bm, [(0, 1.7), (R + .45, 1.7), (R + .55, 1.85), (R + .5, 2.05), (R + .3, 2.2), (R + .1, 2.25),
                       (0, 2.25)], (0, 0, 0), 40, STONE)
    # shaft drums up to the capital
    cap0 = height - 2.4
    k3.lathe_into(bm, [(0, 2.2), (R - .12, 2.2), (R - .12, cap0), (0, cap0)], (0, 0, 0), 20, STONE)   # the core
    z = 2.25
    i = 0
    while z < cap0 - .05:
        h = min(rnd.uniform(1.1, 1.45), cap0 - z)
        start = rnd.uniform(0, 180) if i % 2 == 0 else (i * 67) % 180
        for half in range(2):
            a0 = start + half * 180 + 1.2
            prof = [(R - .1, .03), (R - .03, .04), (R, .1), (R, h - .1), (R - .03, h - .04), (R - .1, h - .03)]
            part = k3.k.lathe(prof, 14, mat=STONE, angle=177.6, start=a0)
            k3.merge(bm, part, Matrix.Translation((0, 0, z)))
        z += h
        i += 1
    # iron bands with rivets at a third and two thirds
    for zb in (2.25 + (cap0 - 2.25) * .3, 2.25 + (cap0 - 2.25) * .68):
        k3.lathe_into(bm, [(R - .02, -.28), (R + .09, -.27), (R + .1, .27), (R - .02, .28)], (0, 0, zb), 40, IRON, False,
                      False)
        for k_ in range(14):
            a = 2 * math.pi * k_ / 14
            n = (math.cos(a), math.sin(a), 0)
            k3.rivets(bm, [(n[0] * (R + .1), n[1] * (R + .1), zb + dz) for dz in (-.14, .14)], n, .07, IRON, 6)
    # capital: an astragal, a cushion, the abacus
    k3.lathe_into(bm, [(R - .05, cap0), (R + .12, cap0 + .05), (R + .14, cap0 + .25), (R + .02, cap0 + .32),
                       (R + .1, cap0 + .45), (R + .45, cap0 + .9), (R + .75, cap0 + 1.35), (R + .8, cap0 + 1.6),
                       (0, cap0 + 1.6)], (0, 0, 0), 40, STONE, False, True)
    block(bm, (0, 0, cap0 + 1.6 + .4), (4.6, 4.6, .8), .12, 2, STONE)
    ob = k3.obj(name, bm, col, SLOTS)
    k3.cyl_uvs(ob, "z", Vector((0, 0, 0)), salt=seed)
    return ob


def columns(col):
    src = column_mesh(col, "K3 column 1", 1)
    obs = [src]
    n = 0
    for y in YS[1:-1]:
        for x in XS[1:-1]:
            if n == 0:
                src.location = (x, y, 0)
            else:
                ob = src.copy()
                ob.name = "K3 column %d" % (n + 1)
                col.objects.link(ob)
                ob.location = (x, y, 0)
                ob.rotation_euler = (0, 0, n * .7)
                obs.append(ob)
            n += 1
    return obs


def build():
    col = k3.collection("K3 vault")
    vault(col)
    ribs(col)
    lunettes(col)
    corbels(col)
    columns(col)
    return col


if __name__ == "__main__":
    k3.fresh()
    col = build()
    for o in sorted(col.all_objects, key=lambda o: o.name):
        if not o.name.startswith("K3 column ") or o.name == "K3 column 1":
            print("[k3 vault]", o.name, k3.k.tris([o]))
    print("[k3 vault] total", k3.tris_of(col))
    k3.save("rk_k3_vault")
    if "stills" in sys.argv:
        S, R = k3.STILLS, k3.REF
        c1 = bpy.data.objects["K3 column 1"]
        others = [o for o in col.all_objects if o is not c1]
        k3.render(os.path.join(S, "column.png"), c1.location + Vector((0, 0, 12)), -25, 8, 62, 40, 600, 1400, hide=others)
        k3.compare(os.path.join(R, "column.png"), os.path.join(S, "column.png"), os.path.join(S, "column_compare.png"))
        # one bay of vault seen from below at an angle, like the sheet's vault cell
        k3.render(os.path.join(S, "vault.png"), (-5, 39, 27), -30, -18, 46, 30, 1200, 900,
                  hide=[o for o in col.all_objects if o.name.startswith("K3 column")])
        k3.compare(os.path.join(R, "vault.png"), os.path.join(S, "vault.png"), os.path.join(S, "vault_compare.png"))
        k3.render(os.path.join(S, "vault_wide.png"), (7, 56, 14), 0, 4, 150, 30, 1600, 900)
