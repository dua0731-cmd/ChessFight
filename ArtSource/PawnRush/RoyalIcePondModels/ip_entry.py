"""The royal ice pond's trial piece (R1120 step 5, 2026-12-21): the entry - the cut's two walls, the gate's walls, the
gate lintel and their gold-ball piers - from sheet IP_A01 (wall, pier, gate) and the exact concept IPX_01 (from the entry).

    blender -b --factory-startup --python ip_entry.py [-- stills] [-- export]

Covers the builder's "IP entry yard west wall", "IP entry yard east wall", "IP gate wall (west)", "IP gate wall (east)" and
"IP gate arch" (RoyalIcePondBuilder.EntryYard); their colliders stay. In the builder's frame (ip_kit: Blender (x, y, z) =
builder (x, z, y)): the yard's floor at 4.4, the cut's walls x +-18..18.5 from z -0.5 to 26 up to 10.4, the gate's walls
x +-6..18 at z -0.5..0 up to 8.4, the lintel over the 12 m opening from 8.4.

How far a face stands off the grey box (PLAN.md): wall faces 2 cm, plinths and copings 8 cm, piers 10 cm into the yard
(the corner piers' south faces 8 cm into the corridor), the snow at the walls' feet 0.3 m out on the floor and 0.12 m high
(a picture: feet go through it). Stone courses: the baked IP_Stone tile has its joints every 0.75 m (rows 0, 254, 508,
766 of 1024), so the walls' UVs start at a plinth's top and the copings sit on a joint.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
from ip_parts import world_uvs, box, snow, snow_along, drips, ball, span_blocks, coping, pier, drift   # noqa: E402,F401
import bpy, bmesh   # noqa: E402
from mathutils import Vector, noise   # noqa: E402

BANK, RIM = 4.4, 10.4
YX = 18.0
COURSE = .75
COL = "ip entry"
OUT = os.path.join(HERE, "stills", "entry")
BLEND = os.path.join(HERE, "ip_entry.blend")
p.DEFAULT = COL


# ------------------------------------------------------------------ helpers (Blender coordinates)

def collection(name):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(c)
    return c


stone_windows = w.stone_windows


# ------------------------------------------------------------------ the entry

def cut_wall(side):
    """The cut's wall on one side (side -1 west, +1 east): x 18 .. 18.5 from the yard's middle, z -0.5 .. 26. Separate
    stones on both faces (5 cm proud of the grey box's yard face, the outer face 12 cm out), a plinth course 10 cm
    proud, long coping slabs, the snow cap, the foot drift; the gold-ball piers at both ends."""
    s = side
    tag = "west" if s < 0 else "east"
    rng = random.Random(11 + s)
    plinth_top, cope = 4.85, 10.1
    a, b = .62, 24.85                                  # between the piers
    xi, xo = s * YX, s * (YX + .62)                   # the beds: the grey box's yard face, the outer face 12 cm out
    inner = ((xi, a), (xi, b)) if s < 0 else ((xi, b), (xi, a))
    outer = ((xo, b), (xo, a)) if s < 0 else ((xo, a), (xo, b))
    st = w.Stones()
    st.course_run(w.frame(*inner), 0.0, b - a, BANK - .02, plinth_top, rng, 1.6, 2.6, yf=-.1)
    st.slab(w.frame(*inner), 0.0, b - a, BANK - .02, plinth_top, -.1 + w.RECESS, .1)
    w.tiled_face(st, inner[0], inner[1], plinth_top, cope, rng)
    w.tiled_face(st, outer[0], outer[1], 3.4, cope, rng, u0=1.3, v0=plinth_top)
    coping(st, inner[0], inner[1], cope, RIM, .08, .62, rng)
    parts = [st.obj("ip cut wall %s" % tag, collection(COL), bev=w.TBEV)]
    mid = s * (YX + .3)
    # (12-21) the cap as the sheet's: a fat lumpy roll 0.4 m high hanging 0.22 m down past both edges
    parts.append(snow("ip cut wall %s snow" % tag, (mid, a), (mid, b), .76, RIM, .5, 3 + s, droop=.24, over=.2,
                      taper=(False, False), flush=True))
    # (12-21, the user: "전체적인 눈 배치랑 눈 그래픽을 업그래이드 시켜 봐 사진같이 어색한 부분이 많아") the wall's foot drift was one
    # 23 m bar: now drifts blown against it, piled into the gate wall's corner, bare between
    parts.append(drift("ip cut wall %s drift" % tag, [((s * YX, 0.0, BANK), (s * YX, 24.5, BANK), (-s, 0), (1.6, 0))],
                       .8, .26, 21 + s))
    # the piers: at the gate's corner and at the bank's end, 10 cm into the yard, standing 0.75 m over the coping
    px0, px1 = sorted((s * (YX - .05), s * (YX + .67)))
    parts += pier("ip corner pier %s" % tag, px0, px1, -.53, .67, BANK - .02, 10.85, 31 + s, v0=plinth_top)
    parts += pier("ip bank pier %s" % tag, px0, px1, 24.85, 25.97, BANK - .02, 10.85, 41 + s, v0=plinth_top)
    return parts


def gate_wall(side):
    """The gate's wall on one side: x 6 .. 18 at z -0.5 .. 0 up to 8.4 (the arch's pier stands at its opening end):
    separate stones on both faces, a plinth course, coping slabs, the snow cap and the yard-side drift."""
    s = side
    tag = "west" if s < 0 else "east"
    rng = random.Random(61 + s)
    plinth_top, cope = 5.1, 8.1
    x0, x1 = sorted((s * 8.4, s * (YX - .05)))
    corridor = ((x0, -.5), (x1, -.5))
    yard = ((x1, 0.0), (x0, 0.0))
    st = w.Stones()
    for p0, p1 in (corridor, yard):
        st.course_run(w.frame(p0, p1), 0.0, x1 - x0, BANK - .02, plinth_top, rng, 1.6, 2.6, yf=-.1)
        st.slab(w.frame(p0, p1), 0.0, x1 - x0, BANK - .02, plinth_top, -.1 + w.RECESS, .1)
        w.tiled_face(st, p0, p1, plinth_top, cope, rng, u0=.7 if p0[1] < -.1 else 0.0)
    coping(st, corridor[0], corridor[1], cope, 8.4, .08, .5, rng)
    parts = [st.obj("ip gate wall %s" % tag, collection(COL), bev=w.TBEV)]
    parts.append(snow("ip gate wall %s snow" % tag, (x0, -.25), (x1, -.25), .66, 8.4, .46, 51 + s, droop=.22, over=.18,
                      taper=(False, False), flush=True))
    # (12-21) the yard side's drifts from the gate's pier to the corner (piled there); the corridor side under the pier
    parts.append(drift("ip gate wall %s drift" % tag, [((s * 6.1, 0.0, BANK), (s * YX, 0.0, BANK), (0, 1), (0, 1.6)),
                                                       ((s * 6.1, -.5, BANK), (s * 8.45, -.5, BANK), (0, -1), (0, 0))],
                       .7, .22, 81 + s))
    return parts


def prism_xz(bm, outline, ya, yb, uvl=None, local=None, win=None):
    """An outline in Blender's xz plane (a list of (x, z), either winding) extruded from y ya to yb into bm. With uvl,
    local(co, normal) -> (s, t) in 0..1 maps each face into the UV window win = (u0, u1, v0, v1)."""
    vs = [[bm.verts.new((x, y, z)) for x, z in outline] for y in (ya, yb)]
    n = len(outline)
    faces = [bm.faces.new(vs[0][::-1]), bm.faces.new(vs[1])]
    for j in range(n):
        faces.append(bm.faces.new((vs[0][j], vs[0][(j + 1) % n], vs[1][(j + 1) % n], vs[1][j])))
    if uvl is not None:
        for f in faces:
            f.normal_update()
            for lp in f.loops:
                s, t = local(lp.vert.co, f)
                lp[uvl].uv = (win[0] + s * (win[1] - win[0]), win[2] + t * (win[3] - win[2]))
    return faces


SPRING, RI, RO, KEY = 8.4, 6.0, 7.6, 7.92      # the arch: springing 4 m over the floor (the grey box's opening), radii
BAND = .2                                       # the moulded band round the ring
YC = -.25                                       # the gate's middle plane (the grey walls z -0.5 .. 0)


def arch():
    """(12-21, the user: "시트 처럼 아치로 만들어") The sheet's gate: a round arch of eleven voussoirs over the 12 m opening,
    springing 4 m over the floor where the grey box's opening ends, a moulded band round it, the keystone taller and
    proud with a gold frame each side (no text), the piers 2.4 m wide on base blocks with an impost course at the
    springing, caps, snow mounds and gold balls, snow over the ring between the caps. Every part of it over the
    opening stands at or above 4 m (the grey "IP gate arch"'s underside); the piers' 6-8 cm courses stand into it."""
    col = collection(COL)
    parts = []
    wins = stone_windows()
    plinth_top, shaft_top = 5.1, 5.1 + 13 * COURSE   # 14.85: the caps on a joint
    cap_top = shaft_top + .35
    for s in (-1, 1):
        tag = "west" if s < 0 else "east"
        x0, x1 = sorted((s * 6.03, s * 8.4))   # (12-21) 2.4 m with the stones: the sheet's piers are half the half-opening
        cx = (x0 + x1) * .5
        parts += pier("ip gate pier %s" % tag, x0, x1, -.55, .05, BANK - .02, shaft_top, 91 + s,
                      bands=((BANK - .02, plinth_top, .06 + w.STAND), (SPRING - .3, SPRING, .08 + w.STAND)), v0=plinth_top)
        # (12-21) the piers' foot drifts are the gate walls' now (gate_wall: from the opening's edge on)
        # the spandrel between the band and the pier, up to the cap: courses of stones cut to the band's curve
        rb = RO + BAND
        zs = SPRING + math.sqrt(rb * rb - 36.0)
        sb = bmesh.new()
        uvl = sb.loops.layers.uv.new("UVMap")
        g = w.JOINT * .5
        for ci, (za, zb) in enumerate(w.courses(zs, shaft_top, .72)):
            za, zb = za + (g if ci else 0), zb - g
            xc = lambda z: math.sqrt(max(0.0, rb * rb - (z - SPRING) ** 2))
            zz = [za + (zb - za) * j / 5 for j in range(6)]
            xmin = xc(zb)
            pts = [(s * (xc(z) + .01), z) for z in zz] + [(s * 6.03, zb), (s * 6.03, za)]

            def local(co, f, za=za, zb=zb, xmin=xmin):
                return (abs(co.x) - xmin) / max(.05, 6.03 - xmin), (co.z - za) / (zb - za)
            prism_xz(sb, pts, -.5, 0.0, uvl, local, stone_windows()[(ci * 5 + (s > 0)) % len(stone_windows())])
        bmesh.ops.recalc_face_normals(sb, faces=sb.faces)
        sp = k.new_object("ip gate spandrel %s" % tag, sb, col, slots=("stone",))
        k.bevel(sp, .03, 2, angle=40)
        parts.append(sp)
    # the ring: eleven voussoirs, each one stone of the tile
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    n, g = 11, .012
    for i in range(n):
        a0, a1 = math.pi * i / n, math.pi * (i + 1) / n
        ro, ya, yb = (KEY, -.6, .1) if i == n // 2 else (RO, -.56, .06)
        ri0, ri1 = a0 + g / RI, a1 - g / RI
        ro0, ro1 = a0 + g / ro, a1 - g / ro
        inner = [(RI * math.cos(ri0 + (ri1 - ri0) * j / 3), SPRING + RI * math.sin(ri0 + (ri1 - ri0) * j / 3)) for j in range(4)]
        outer = [(ro * math.cos(ro1 - (ro1 - ro0) * j / 3), SPRING + ro * math.sin(ro1 - (ro1 - ro0) * j / 3)) for j in range(4)]

        def local(co, f, a0=a0, a1=a1, ro=ro, ya=ya, yb=yb):
            ang = math.atan2(co.z - SPRING, co.x)
            sa = min(1.0, max(0.0, (ang - a0) / (a1 - a0)))
            tr = min(1.0, max(0.0, (math.hypot(co.x, co.z - SPRING) - RI) / (ro - RI)))
            td = (co.y - ya) / (yb - ya)
            nrm = f.normal
            c = f.calc_center_median()
            rad = Vector((c.x, 0.0, c.z - SPRING)).normalized()
            if abs(nrm.y) > .7:
                return sa, tr
            if abs(nrm.dot(rad)) > .7:
                return sa, td
            return td, tr
        win = max(wins, key=lambda w: w[1] - w[0]) if i == n // 2 else wins[(i * 3) % len(wins)]
        prism_xz(bm, inner + outer, ya, yb, uvl, local, win)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ring = k.new_object("ip gate ring", bm, col, slots=("stone",))
    k.bevel(ring, .07, 3)
    parts.append(ring)
    # the moulded band round the ring (2 cm behind the piers' faces)
    bb = bmesh.new()
    m = 40
    pts = [((RO + BAND) * math.cos(math.pi * j / m), SPRING + (RO + BAND) * math.sin(math.pi * j / m)) for j in range(m + 1)]
    pts += [(RO * math.cos(math.pi * j / m), SPRING + RO * math.sin(math.pi * j / m)) for j in range(m, -1, -1)]
    prism_xz(bb, pts, -.58, .08)
    bmesh.ops.recalc_face_normals(bb, faces=bb.faces)
    band = k.new_object("ip gate band", bb, col, slots=("stone",))
    world_uvs(band, SPRING)
    k.bevel(band, .04, 2, angle=60)
    parts.append(band)
    # the keystone's gold frames, each side, 1 cm off its face, inset 7 cm, the bar 8 cm, 3 cm deep
    ka0, ka1 = math.pi * (n // 2) / n, math.pi * (n // 2 + 1) / n

    def corners(inset):
        r0, r1 = RI + inset, KEY - inset
        b0, b1 = ka0 + inset / RI, ka1 - inset / RI
        return [(r * math.cos(a), SPRING + r * math.sin(a)) for r, a in ((r0, b0), (r0, b1), (r1, b1), (r1, b0))]
    fb = bmesh.new()
    for yf, d in ((-.6 - .01, -.03), (.1 + .01, .03)):
        o, q = corners(.07), corners(.15)
        vo = [[fb.verts.new((x, y, z)) for x, z in o] for y in (yf, yf + d)]
        vi = [[fb.verts.new((x, y, z)) for x, z in q] for y in (yf, yf + d)]
        for j in range(4):
            jn = (j + 1) % 4
            fb.faces.new((vo[1][j], vo[1][jn], vi[1][jn], vi[1][j]))
            fb.faces.new((vo[0][j], vi[0][j], vi[0][jn], vo[0][jn]))
            fb.faces.new((vo[0][j], vo[0][jn], vo[1][jn], vo[1][j]))
            fb.faces.new((vi[0][j], vi[1][j], vi[1][jn], vi[0][jn]))
    bmesh.ops.recalc_face_normals(fb, faces=fb.faces)
    fo = k.new_object("ip gate keystone frames", fb, col, slots=("gold",))
    world_uvs(fo)
    k.bevel(fo, .012, 2)
    parts.append(fo)
    # snow over the ring between the caps
    rs = RO + BAND
    lo = math.asin(min(1.0, (cap_top - SPRING - .1) / rs))
    m = 140
    cs, us = [], []
    for j in range(m + 1):
        a = lo + (math.pi - 2 * lo) * j / m
        cs.append((rs * math.cos(a), YC, SPRING + rs * math.sin(a)))
        us.append((math.cos(a), 0.0, math.sin(a)))
    parts.append(snow_along("ip gate ring snow", cs, us, (0.0, 1.0, 0.0), .66, .52, 101, droop=.24, over=.2, flush=True))
    return parts


def build():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    parts = []
    for s in (-1, 1):
        parts += cut_wall(s)
        parts += gate_wall(s)
    parts += arch()
    return parts


# ------------------------------------------------------------------ stills and export

def context_floor():
    """For stills only (not exported): the yard's floor and the corridor's, in stone, and a wide snow ground."""
    c = collection("ip context")
    box("ctx yard floor", -YX, YX, -12, 26, BANK - 1, BANK, slot="stone", bev=0, col=c)
    snow_g = box("ctx ground", -80, 80, -80, 120, -.1, 0, slot="snow", bev=0, col=c)
    return [snow_g]


def stills():
    import numpy as np   # noqa: F401
    os.makedirs(OUT, exist_ok=True)
    context_floor()
    k.preview_materials()
    sc, cam = k.still_setup(1200, 900, 35)
    k.neutral_light(sc)
    sheet = k.sheet("A01")
    shots = [
        # (name, eye, target, lens, reference crop (png, box) or None)
        ("pier_and_wall", (-12.5, 19.5, 7.2), (-18.0, 24.6, 8.6), 32, (sheet, (10, 400, 470, 660))),
        ("snow_close", (-14.2, 14.0, 12.2), (-18.3, 19.5, 10.2), 30, (sheet, (10, 400, 470, 520))),
        ("gate_from_the_yard", (0.0, 24.0, 8.0), (0.0, 0.0, 10.6), 30, (sheet, (720, 310, 1065, 660))),
        ("from_the_entry", (0.0, -4.0, 7.0), (0.0, 60.0, 5.0 + 4.4 - 4.4), 22, (k.exact("01"), None)),
    ]
    for name, eye, target, lens, ref in shots:
        cam.data.lens = lens
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        render = os.path.join(OUT, "render_%s.png" % name)
        sc.render.filepath = render
        bpy.ops.render.render(write_still=True)
        png, crop_box = ref
        if crop_box is not None:
            png = k.crop(png, crop_box, os.path.join(OUT, "ref_%s.png" % name))
        k.compare(png, render, os.path.join(OUT, "compare_%s.png" % name))
        print("IP_STILL", name)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parts = build()
    print("IP_ENTRY", len(parts), "objects", k.tris(parts), "tris")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_entry", "Entry", lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()
