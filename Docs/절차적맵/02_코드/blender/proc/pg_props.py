"""pg_props: small things by rule: tableware, candelabra, flowers, banners, wall lanterns, pedestals, the game's pawn.

Each function adds pieces to a Parts set (one mesh per material key). Turned things come from a drawn profile, rods
from a drawn path; nothing is sculpted by hand. Sizes are a little too big and too thick on purpose (toy scale).
"""
import bpy
import math
from mathutils import Vector, Matrix
from pg_core import Part, Rng, T, Rz, Rx, Ry, S, TAU, smooth_profile, collection, empty

PAWN_FBX = 'REPO/ChessFight/Assets/Art/PawnRushRig/Pawn_Rigged_PawnRush.fbx'   # set REPO to your checkout
I4 = Matrix.Identity(4)


def _ball(n=6):
    return [(max(0.0, math.sin(math.pi * i / n)) if 0 < i < n else 0.0, -math.cos(math.pi * i / n)) for i in range(n + 1)]


def align(d):
    """A matrix that turns +z to the direction d."""
    return Vector((0, 0, 1)).rotation_difference(Vector(d).normalized()).to_matrix().to_4x4()


# ------------------------------------------------------------------ tableware
def plate(P, M, rng, key='silver', r=0.165):
    k = r / 0.158
    prof = [(0, 0), (0.085, 0), (0.10, 0.004), (0.152, 0.022), (0.158, 0.027), (0.156, 0.033), (0.150, 0.033),
            (0.104, 0.016), (0.082, 0.012), (0, 0.012)]
    P[key].lathe([(a * k, b * k) for a, b in prof], seg=32, tone=rng.tone(), M=M)


def goblet(P, M, rng, key='silver', h=0.19):
    k = h / 0.17
    prof = [(0, 0), (0.052, 0), (0.054, 0.008), (0.034, 0.018), (0.016, 0.034), (0.013, 0.066), (0.022, 0.08),
            (0.050, 0.098), (0.061, 0.132), (0.062, 0.168), (0.062, 0.168), (0.054, 0.168), (0.054, 0.168),
            (0.052, 0.138), (0.042, 0.112), (0, 0.104)]
    P[key].lathe([(a * k, b * k) for a, b in smooth_profile(prof, per=2)], seg=24, tone=rng.tone(), M=M)


def candle(P, M, rng, h=0.2, r=0.024, lit=True):
    P['wax'].lathe([(0, 0), (r, 0), (r, h - 0.006), (r * 0.75, h), (0, h + 0.002)], seg=14, tone=rng.tone(), M=M)
    P['wick'].lathe([(0, h), (0.003, h), (0.003, h + 0.014), (0, h + 0.015)], seg=6, tone=0.5, M=M)
    if lit:
        fl = [(0, 0), (0.010, 0.008), (0.0135, 0.022), (0.010, 0.040), (0.004, 0.056), (0, 0.066)]
        P['flame'].lathe(fl, seg=10, tone=0.5, M=M @ T(0, 0, h + 0.012))


def candelabra(P, M, rng, key='gold', lit=True):
    """A three-branch candlestick: a turned foot and stem with knops, two scrolled arms, three cups, three candles."""
    g = P[key]
    stem = [(0, 0), (0.13, 0), (0.135, 0.014), (0.11, 0.034), (0.066, 0.05), (0.04, 0.075), (0.030, 0.125),
            (0.052, 0.155), (0.056, 0.175), (0.034, 0.205), (0.024, 0.265), (0.024, 0.405), (0.046, 0.435),
            (0.050, 0.46), (0.030, 0.485), (0.022, 0.525), (0.022, 0.565), (0, 0.565)]
    g.lathe(smooth_profile(stem, per=2), seg=20, tone=rng.tone(), M=M)
    cup = [(0, 0), (0.024, 0), (0.054, 0.02), (0.060, 0.042), (0.050, 0.044), (0.044, 0.028), (0, 0.022)]
    g.lathe(cup, seg=16, tone=rng.tone(), M=M @ T(0, 0, 0.56))
    candle(P, M @ T(0, 0, 0.585), rng, h=0.25, lit=lit)
    for s in (-1, 1):
        path = smooth_profile([(s * 0.02, 0, 0.33), (s * 0.10, 0, 0.275), (s * 0.20, 0, 0.30), (s * 0.245, 0, 0.385), (s * 0.245, 0, 0.455)], per=5)
        g.tube(path, 0.016, seg=10, tone=rng.tone(), M=M)
        scroll = smooth_profile([(s * 0.11, 0, 0.285), (s * 0.085, 0, 0.36), (s * 0.13, 0, 0.405), (s * 0.165, 0, 0.365), (s * 0.14, 0, 0.335)], per=4)
        g.tube(scroll, [0.012 - 0.008 * i / (len(scroll) - 1) for i in range(len(scroll))], seg=8, tone=rng.tone(), M=M)
        g.lathe(cup, seg=16, tone=rng.tone(), M=M @ T(s * 0.245, 0, 0.45))
        candle(P, M @ T(s * 0.245, 0, 0.475), rng, h=0.20, lit=lit)


# ------------------------------------------------------------------ flowers
def flower(P, M, rng, var=0, size=1.0, petals=5):
    f = P['flower']
    t = rng.tone()
    for k in range(petals):
        f.lathe(_ball(5), seg=8, tone=t, var=var,
                M=M @ Rz(TAU * k / petals) @ T(0.036 * size, 0, 0.004 * size) @ Ry(math.radians(-28)) @ S(0.040 * size, 0.030 * size, 0.011 * size))
    f.lathe(_ball(4), seg=8, tone=0.5, var=3, M=M @ T(0, 0, 0.012 * size) @ S(0.019 * size, 0.019 * size, 0.013 * size))


def leaf(P, M, rng, size=1.0):
    prof = [(0, 0), (0.55, 0.14), (1.0, 0.42), (0.78, 0.74), (0.3, 0.93), (0, 1.0)]
    P['leaf'].lathe(prof, seg=8, tone=rng.tone(), var=float(rng.pick((0, 0, 1))), M=M @ S(0.036 * size, 0.007 * size, 0.14 * size))


def bouquet(P, M, rng, radius=0.17, heads=11, size=1.0, spread=72.0, leaves=9, mix=(0, 0, 1, 2)):
    """Flower heads set on a dome by the golden angle (never in rows, never clumped), leaves round the rim."""
    cmax = math.cos(math.radians(spread))
    for k in range(heads):
        ct = 1 - (k + 0.5) / heads * (1 - cmax)
        st = math.sqrt(max(0.0, 1 - ct * ct))
        ph = k * 2.399963 + rng.u(-0.2, 0.2)
        d = Vector((st * math.cos(ph), st * math.sin(ph), ct))
        pos = d * radius * rng.u(0.86, 1.05)
        flower(P, M @ T(*pos) @ align(d) @ Rz(rng.u(0, TAU)), rng, var=rng.pick(mix), size=size * rng.u(0.9, 1.15))
        if k % 3 == 0:                                         # a short stem so no head floats
            P['leaf'].tube([tuple(pos * 0.25), tuple(pos * 0.97)], 0.004 * size, seg=5, tone=0.4, M=M)
    for k in range(leaves):
        ph = TAU * k / leaves + rng.u(-0.15, 0.15)
        tilt = math.radians(rng.u(-28, 8))
        d = Vector((math.cos(ph) * math.cos(tilt), math.sin(ph) * math.cos(tilt), math.sin(tilt)))
        leaf(P, M @ T(*(d * radius * 0.45)) @ align(d) @ Rz(rng.u(-0.5, 0.5)), rng, size=size * rng.u(0.95, 1.25) * radius / 0.17)


def vase(P, M, rng, key='potgold', scale=1.0, flowers=True, heads=11, mix=(0, 0, 1, 2)):
    prof = [(0, 0), (0.072, 0), (0.078, 0.012), (0.094, 0.045), (0.118, 0.105), (0.112, 0.165), (0.086, 0.205),
            (0.080, 0.228), (0.096, 0.243), (0.096, 0.243), (0.088, 0.249), (0.070, 0.228), (0, 0.222)]
    P[key].lathe(smooth_profile(prof, per=2), seg=24, tone=rng.tone(), M=M @ S(scale))
    if flowers:
        bouquet(P, M @ T(0, 0, 0.27 * scale), rng, radius=0.17 * scale, heads=heads, size=scale, mix=mix)


def fruit_bowl(P, M, rng, key='gold'):
    """A footed gold bowl heaped with a few big round fruits."""
    prof = [(0, 0), (0.07, 0), (0.075, 0.01), (0.03, 0.028), (0.026, 0.06), (0.09, 0.085), (0.15, 0.125), (0.158, 0.15),
            (0.158, 0.15), (0.148, 0.152), (0.085, 0.105), (0, 0.098)]
    P[key].lathe(smooth_profile(prof, per=2), seg=24, tone=rng.tone(), M=M)
    spots = [(0.0, 0.0, 0.19, 0.062), (0.075, 0.02, 0.165, 0.056), (-0.07, 0.035, 0.165, 0.055), (0.01, -0.08, 0.165, 0.054),
             (-0.02, 0.085, 0.16, 0.05), (0.07, -0.065, 0.155, 0.048), (-0.085, -0.045, 0.155, 0.05)]
    for (x, y, z, r) in spots:
        P['fruit'].lathe(_ball(6), seg=12, tone=rng.tone(), var=float(rng.pick((0, 0, 1, 2, 3))), M=M @ T(x, y, z) @ S(r, r, r * 0.95))


def chandelier(P, M, rng, radius=0.95, candles=8, drop=1.5, chain=4.0):
    """A wheel chandelier: a gold ring with a candle on each cup, spokes to a hub, chains up to one hook.
    The origin is the centre of the ring."""
    g = P['gold']
    n = 10
    ring = [(radius + 0.05 * math.cos(TAU * i / n), 0.06 * math.sin(TAU * i / n)) for i in range(n + 1)]
    g.lathe(ring, seg=40, tone=rng.tone(), M=M)
    g.lathe([(0, -0.16), (0.05, -0.13), (0.11, -0.04), (0.11, 0.04), (0.06, 0.10), (0.03, 0.2), (0, 0.22)], seg=16, tone=rng.tone(), M=M)
    g.lathe(_ball(6), seg=12, tone=rng.tone(), M=M @ T(0, 0, -0.2) @ S(0.055))
    cup = [(0, 0), (0.03, 0), (0.07, 0.025), (0.076, 0.05), (0.064, 0.052), (0.055, 0.032), (0, 0.026)]
    for k in range(candles):
        a = TAU * k / candles
        c, s_ = math.cos(a), math.sin(a)
        g.lathe(cup, seg=14, tone=rng.tone(), M=M @ T(radius * c, radius * s_, 0.05))
        candle(P, M @ T(radius * c, radius * s_, 0.08), rng, h=0.26, r=0.03)
        if k % 2 == 0:
            g.tube([(0.1 * c, 0.1 * s_, 0.0), (radius * 0.55 * c, radius * 0.55 * s_, -0.07), (radius * c, radius * s_, 0.0)], 0.022, seg=8, tone=rng.tone(), M=M)
            g.tube([(radius * c, radius * s_, 0.05), (0.0, 0.0, drop)], 0.012, seg=6, tone=0.5, M=M)
    g.tube([(0, 0, drop), (0, 0, drop + chain)], 0.014, seg=6, tone=0.5, M=M)
    g.lathe(_ball(6), seg=12, tone=rng.tone(), M=M @ T(0, 0, drop) @ S(0.06))


def pedestal(P, M, rng, key='trim', h=0.9, w=0.5):
    p = P[key]
    p.box((-w / 2 - 0.07, -w / 2 - 0.07, 0), (w / 2 + 0.07, w / 2 + 0.07, 0.16), rng.tone(), M=M)
    p.box((-w / 2 - 0.03, -w / 2 - 0.03, 0.165), (w / 2 + 0.03, w / 2 + 0.03, 0.24), rng.tone(), M=M)
    p.box((-w / 2, -w / 2, 0.245), (w / 2, w / 2, h - 0.2), rng.tone(), M=M)
    p.box((-w / 2 - 0.04, -w / 2 - 0.04, h - 0.195), (w / 2 + 0.04, w / 2 + 0.04, h - 0.11), rng.tone(), M=M)
    p.box((-w / 2 - 0.09, -w / 2 - 0.09, h - 0.105), (w / 2 + 0.09, w / 2 + 0.09, h), rng.tone(), M=M)


# ------------------------------------------------------------------ on the wall (wall space)
def banner(P, u, z_top, rng, w=1.05, length=2.5, tip=0.5, key='banner', off=0.13):
    """A banner on a rod: the rod on two brackets with ball ends, the cloth looped over it and hanging in a few soft
    folds to a pointed foot. UVs are planar so the drawn border follows the real outline."""
    rod, gold = P['woodrod'], P['gold']
    rod.tube([(u - w / 2 - 0.13, -off, z_top), (u + w / 2 + 0.13, -off, z_top)], 0.028, seg=12, tone=rng.tone())
    for s in (-1, 1):
        gold.lathe(_ball(6), seg=12, tone=rng.tone(), M=T(u + s * (w / 2 + 0.15), -off, z_top) @ S(0.052))
        gold.box((u + s * (w / 2 + 0.06) - 0.02, -off - 0.035, z_top - 0.05), (u + s * (w / 2 + 0.06) + 0.02, 0.01, z_top - 0.012), rng.tone())
    ni, nr, nt = 13, 14, 6
    H = length + tip
    ph1, ph2 = rng.u(0, TAU), rng.u(0, TAU)
    grid, uvs_grid = [], []
    for i in range(ni):
        x = u - w / 2 + w * i / (ni - 1)
        a = abs(x - u) / (w / 2)
        colm = [(x, -off + 0.03, z_top - 0.07), (x, -off + 0.031, z_top), (x, -off, z_top + 0.032)]
        for j in range(nr + 1):
            t = j / nr
            z = z_top - length * t
            y = -off - 0.031 - (0.022 * math.sin(2.4 * math.pi * (x - u) / w + ph1) + 0.009 * math.sin(5.1 * math.pi * (x - u) / w + ph2)) * t - 0.05 * math.sin(math.pi * min(1.0, t * 1.15)) * (1 - a * a * 0.6)
            colm.append((x, y, z))
        for j in range(1, nt + 1):
            s = j / nt
            z = z_top - length - tip * (1 - a) * s
            y = -off - 0.031 - (0.022 * math.sin(2.4 * math.pi * (x - u) / w + ph1) + 0.009 * math.sin(5.1 * math.pi * (x - u) / w + ph2)) - 0.05 * math.sin(math.pi * 0.87) * (1 - a * a * 0.6)
            colm.append((x, y, z))
        grid.append(colm)
    part = P[key]
    nj = len(grid[0])
    verts = [grid[i][j] for i in range(ni) for j in range(nj)]
    z_bot = z_top - H
    uvs = [((v[0] - u) / w + 0.5, min(1.0, max(0.0, (v[2] - z_bot) / H))) for v in verts]
    faces = [(i * nj + j, (i + 1) * nj + j, (i + 1) * nj + j + 1, i * nj + j + 1) for i in range(ni - 1) for j in range(nj - 1)]
    part._add(verts, faces, rng.tone(), 0.0, None, uvs)


def lantern(P, u, z, rng, off=0.24, scale=1.6):
    """A wall lantern: a shield plate, a scrolled arm, a dish, a glowing glass and a little roof. Returns where its
    light sits (wall space). Drawn at 1 : 1 round its fixing point, then scaled (toy scale: a lantern is big)."""
    g = P['gold']
    B = T(u, 0, z) @ S(scale)
    plate = [(-0.085, -0.19), (0.085, -0.19), (0.10, 0.10), (0.06, 0.17), (0, 0.20), (-0.06, 0.17), (-0.10, 0.10)]
    g.prism(plate, -0.03, 0.005, axis='y', tone=rng.tone(), M=B)
    arm = smooth_profile([(0, -0.02, -0.08), (0, -0.10, -0.15), (0, -0.20, -0.14), (0, -off, -0.07), (0, -off, -0.02)], per=5)
    g.tube(arm, 0.017, seg=10, tone=rng.tone(), M=B)
    M = B @ T(0, -off, -0.02)
    g.lathe([(0, 0), (0.03, 0), (0.085, 0.022), (0.09, 0.04), (0.07, 0.042), (0, 0.035)], seg=16, tone=rng.tone(), M=M)
    P['lamp'].lathe([(0, 0.04), (0.058, 0.04), (0.064, 0.14), (0.058, 0.25), (0, 0.25)], seg=16, tone=0.5, M=M)
    g.lathe([(0, 0.245), (0.078, 0.245), (0.082, 0.262), (0.045, 0.30), (0.018, 0.335), (0.022, 0.355), (0, 0.37)], seg=16, tone=rng.tone(), M=M)
    for k in range(4):
        a = TAU * (k + 0.5) / 4
        g.tube([(0.066 * math.cos(a), 0.066 * math.sin(a), 0.04), (0.066 * math.cos(a), 0.066 * math.sin(a), 0.25)], 0.006, seg=6, tone=0.5, M=M)
    return (u, -off * scale, z + 0.13 * scale)


# ------------------------------------------------------------------ the game's own pawn
def _components(mesh):
    adj = [[] for _ in mesh.vertices]
    for e in mesh.edges:
        a, b = e.vertices
        adj[a].append(b)
        adj[b].append(a)
    seen = [False] * len(mesh.vertices)
    parts = []
    for v in range(len(mesh.vertices)):
        if seen[v]:
            continue
        stack, ids = [v], []
        seen[v] = True
        while stack:
            a = stack.pop()
            ids.append(a)
            for b in adj[a]:
                if not seen[b]:
                    seen[b] = True
                    stack.append(b)
        parts.append(ids)
    return parts


def _aim(arm, bone, direction):
    pb = arm.pose.bones[bone]
    d = (arm.matrix_world.to_3x3().inverted() @ Vector(direction)).normalized()
    cur = pb.matrix.to_3x3().normalized()
    q = cur.col[1].rotation_difference(d)
    head = pb.matrix.translation.copy()
    pb.matrix = Matrix.Translation(head) @ (q.to_matrix() @ cur).to_4x4()
    bpy.context.view_layer.update()


_PAWN_SRC = {}


def pawn(col, mats, loc, rot_z=0.0, scarf='scarf_blue', stride=0.0, name='Pawn'):
    """The game's pawn (Pawn_Rigged_PawnRush.fbx, 1 m tall, front toward -y before rot_z): cream body, dark hands
    and feet, its collar ring in the team colour. Arms hang; `stride` swings arms and legs a little (-1 .. 1)."""
    root = empty('EMPTY_' + name, col, loc, rot_z)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=PAWN_FBX)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    body = next(o for o in new if o.type == 'MESH')
    for o in new:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        col.objects.link(o)
        o.animation_data_clear()
    bpy.context.view_layer.update()
    m = body.data
    m.materials.clear()
    keys = ['pawn', 'pawn_dark', 'pawn_eye', 'pawn_shine', 'pawn_cheek', scarf]
    for k in keys:
        m.materials.append(mats[k])
    cols = m.color_attributes[0]
    vcol = [0.0] * len(m.vertices)
    for p in m.polygons:
        for li in p.loop_indices:
            vcol[m.loops[li].vertex_index] = cols.data[li].color[0]
    mw = body.matrix_world
    part_of = [0] * len(m.vertices)
    face_parts = []
    for ids in _components(m):
        avg = sum(vcol[i] for i in ids) / len(ids)
        zs = [(mw @ m.vertices[i].co).z for i in ids]
        if avg > 0.5:
            kind = 5 if (min(zs) > 0.58 and max(zs) < 0.70) else 0
        elif avg > 0.012:
            kind = 1
        else:
            kind = 2
            face_parts.append((len(ids), ids))
        for i in ids:
            part_of[i] = kind
    sizes = sorted({s for s, _ in face_parts}, reverse=True)
    for s, ids in face_parts:
        kind = {sizes[0]: 2, sizes[1]: 4, sizes[2]: 3}.get(s, 2) if len(sizes) >= 3 else 2
        for i in ids:
            part_of[i] = kind
    for p in m.polygons:
        p.material_index = part_of[p.vertices[0]]
    try:
        bpy.ops.object.select_all(action='DESELECT')
        body.select_set(True)
        bpy.context.view_layer.objects.active = body
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception as exc:
        print('PAWN normals kept:', exc)
    for a in ('sharp_edge', 'sharp_face', 'custom_normal'):
        if a in m.attributes:
            try:
                m.attributes.remove(m.attributes[a])
            except Exception:
                pass
    m.polygons.foreach_set('use_smooth', [True] * len(m.polygons))
    try:
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode='POSE')
        R_, L_ = 'mixamorig:Right', 'mixamorig:Left'
        sw = 0.35 * stride
        _aim(arm, R_ + 'Arm', (-0.50, -0.1 - sw, -1.0))
        _aim(arm, R_ + 'ForeArm', (-0.40, -0.15 - sw, -1.0))
        _aim(arm, L_ + 'Arm', (0.50, -0.1 + sw, -1.0))
        _aim(arm, L_ + 'ForeArm', (0.40, -0.15 + sw, -1.0))
        if abs(stride) > 1e-3:
            _aim(arm, R_ + 'UpLeg', (0.0, 0.55 * stride, -1.0))
            _aim(arm, L_ + 'UpLeg', (0.0, -0.55 * stride, -1.0))
        bpy.ops.object.mode_set(mode='OBJECT')
        bpy.ops.object.select_all(action='DESELECT')
        body.select_set(True)
        bpy.context.view_layer.objects.active = body
        mod = next(md for md in body.modifiers if md.type == 'ARMATURE')
        bpy.ops.object.modifier_apply(modifier=mod.name)
    except Exception as exc:
        print('PAWN pose not applied:', exc)
        try:
            bpy.ops.object.mode_set(mode='OBJECT')
        except Exception:
            pass
    wm = body.matrix_world.copy()
    body.parent = None
    body.matrix_world = wm
    bpy.data.objects.remove(arm, do_unlink=True)
    sub = body.modifiers.new('sub', 'SUBSURF')
    sub.levels = 1
    sub.render_levels = 2
    body.name = 'SM_' + name
    sp = Part('SM_%s_Scarf' % name)                      # the team scarf: a soft band round the neck
    n = 12
    ring = [(0.150 + 0.030 * math.cos(TAU * i / n), 0.646 + 0.036 * math.sin(TAU * i / n)) for i in range(n + 1)]
    sp.lathe(ring, seg=28, tone=0.5)
    sc_obj = sp.build(col, mats[scarf], bevel=0, edge_attr=False, parent=root)
    body.parent = root
    body.matrix_parent_inverse = Matrix.Identity(4)
    body.matrix_basis = wm
    return root
