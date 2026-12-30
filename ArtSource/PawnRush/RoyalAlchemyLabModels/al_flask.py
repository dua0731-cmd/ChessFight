"""Royal alchemy lab (R1122), the receiving flask with the way out's floor over it, and the beam pump beside the east pipe bridge,
2026-12-29. Blender only, not in Unity yet.

    blender -b --factory-startup --python al_flask.py -- check (or near, far) | exit | flask | pump | whole | sheet_flask | sheet_pump (far_exit ...)

The floor is the builder's (Landings), the beak's mouth stands over its drain. The flask stands upright before the wall as the sheet's and
the concept's do (the user: "더 다듬어"); since "여기 통을 열고 실제 플레이어들이 들어갈 수 있게" (12-29) its mouth is 4 m wide and open, and the brass spout
ends short of it: the gold jumps in. The glass is a picture looked up by the way
its skin faces the eye (AL_FlaskGlass.png, painted here from the sheet's colours); the gold's colour is the mesh's own.
The pump: Frame stands still, Rocker turns about its pivot (+12 .. -14 degrees as CoolingWorm turns it), Rod hangs on the beam's thin
end and only goes up and down with it.
"""
import copy, math, os, sys
import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_test_pieces as T        # noqa: E402
import al_hall as H               # noqa: E402
import al_stem as S               # noqa: E402
import al_still as X              # noqa: E402
import al_tower as W              # noqa: E402
import al_pier as P               # noqa: E402
import al_ao                      # noqa: E402

IRON, LIGHT, BRASS, COPPER = P.IRON, P.LIGHT, P.BRASS, P.COPPER
GLASS, LIQUID = "AL_FlaskGlass", "AL_FlaskGold"
FLOOR, L2, L4, UP = -9.0, 8.8, 17.6, (0, 0, 1)
EXIT, DRAIN, DRAIN_R = P.rect(-6, 6, 36.4, 40), np.array((0.0, 38.0)), .95
BALL, BALL_R = np.array((0, 33.8, 5.7)), 4.0                       # RoyalAlchemyLabFlask.cs: FlaskC, FlaskR (open since the user's "여기 통을 열고")
LEVEL = .50                                                       # the gold's height against the ball's middle
D = (P.EB - P.EA) / np.linalg.norm(P.EB - P.EA)
BACK, OUT_ = 5.2, 2.2                                             # the pump's pivot: back along the bridge from the worm, out from its middle line
PUMP = np.array((*(P.EB - D * BACK + np.array((-D[1], D[0])) * OUT_), L2))
TURN, PIVOT = math.atan2(D[1], D[0]), 3.2
ARM, ROD, REACH = 2.4, 2.05, 1.35                                 # the rod's arm, the rod, the weight's arm
CYL = ARM * (1 + math.cos(math.radians(14))) / 2                  # the cylinder: the middle of the 7 cm the beam's end moves along
POUR = (36.27, 15.27)                                             # the spout's mouth (y, z)
POURED = "AL_FlaskPour"
OUT = os.path.join(HERE, "stills", "flask")
PARTS = {}
GLOW = .95                                                         # how much of its light the glass has of its own
TINT = (.99, .82, .44, 1)                                           # coloured glass: what is behind it is seen through amber
for n_ in (GLASS, LIQUID, POURED):
    T.INFO.setdefault(n_, {"tile": 2.0})


def paint(path, n=512, streaks=1.0):
    """The glass seen from the front, as a ball: amber, thick and dark towards its edge, a lit rim, the room's windows in it (sheet A02)."""
    y, x = np.mgrid[1:-1:n * 1j, -1:1:n * 1j]
    r = np.hypot(x, y)
    ease = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))
    keys = (0, .50, .72, .82, .865, .895, .925, .955, .978, 1.0)
    rgb = np.stack([np.interp(r, keys, c) for c in ((214, 208, 190, 160, 146, 244, 196, 250, 206, 150), (150, 142, 122, 94, 82, 184, 128, 196, 140, 96), (42, 34, 22, 14, 12, 66, 26, 78, 40, 26))], -1) / 255
    a = np.interp(r, keys, (.24, .28, .44, .70, .88, .90, .92, .97, .98, .98))      # (12-29: clearer in the middle, somebody may be in there)
    # the dark room mirrored low on both sides, under a curved line (the sheet's two brown sweeps)
    sweep = ease(.02, -.02, y - .10 + .55 * (np.abs(x) - .62) ** 2 * np.sign(.62 - np.abs(x)) + .10 * np.abs(x)) * ease(.34, .60, np.abs(x)) * ease(.90, .84, r) * ease(-.62, -.18, y)
    rgb, a = rgb + (np.array((150, 92, 16)) / 255 - rgb) * (sweep * .55)[..., None], np.maximum(a, sweep * .72)
    glow = ease(.60, .90, r) * ease(.30, .85, -y)                 # the gold's own light gathered in the lower edge
    rgb, a = rgb + (np.array((255, 202, 62)) / 255 - rgb) * (glow * .8)[..., None], np.maximum(a, glow * .95)

    def light(mask, colour, strong):
        nonlocal rgb, a
        k = (np.clip(mask, 0, 1) * strong)
        rgb, a = rgb + (np.array(colour) / 255 - rgb) * k[..., None], np.maximum(a, k * .97)

    def window(cx, cy, w, h, lean, bend, strong):
        u = (x - cx) - lean * (y - cy) - bend * (y - cy) ** 2
        v = (y - cy) + .25 * (x - cx)
        light(ease(w + .015, w - .015, np.abs(u)) * ease(h + .02, h - .02, np.abs(v)) * (.62 + .38 * ease(-h, h, v)), (255, 251, 226), strong)

    light(np.exp(-((x + .20) / .42) ** 2 - ((y - .36) / .34) ** 2), (255, 214, 120), .42)      # the light round the big window
    window(-.25, .43, .115, .095, .42, -.35, 1.0)                 # two panes with a bar between them
    window(-.30, .215, .115, .095, .42, -.35, .92)
    window(-.57, .33, .055, .19, .62, -.55, .86)
    window(.47, .42, .062, .17, -.62, .55, .92)
    window(.27, -.36, .062, .13, .55, .3, .55)
    window(.62, -.44, .045, .13, .75, .3, .62)
    window(-.60, -.44, .040, .10, -.75, .3, .50)
    for cx, w, strong in ((-.70, .05, .85), (-.50, .07, .35), (.74, .05, .75), (.52, .03, .45), (-.10, .10, .30)):     # what the straight neck shows: upright streaks
        light(np.exp(-((x - cx) / w) ** 2) * ease(.30, .12, np.abs(y + .04)), (255, 226, 132), strong * streaks)
    light(np.exp(-(r - .800) ** 2 / .012 ** 2) * ease(.05, .7, y - .5 * x), (255, 236, 160), .55)
    img = bpy.data.images.new("AL_FlaskGlass", n, n, alpha=True)
    img.alpha_mode = "CHANNEL_PACKED"
    out = np.concatenate([np.clip(rgb, 0, 1), np.clip(a, 0, 1)[..., None]], -1)[::-1]
    img.pixels.foreach_set(np.ascontiguousarray(out, np.float32).ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    return img


def see_through(name, img, tint):
    """Glass: the picture by the way the skin faces the eye, one layer; what is behind it is seen through `tint`."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    new = lambda kind: nt.nodes.new("ShaderNode" + kind)
    geo, side, unit, over, dx, dy, turn, half, pic, em, clear, mix, out = (new(k) for k in ("NewGeometry", "VectorMath", "VectorMath", "VectorMath", "VectorMath", "VectorMath", "CombineXYZ", "Mapping", "TexImage", "Emission", "BsdfTransparent", "MixShader", "OutputMaterial"))
    # the eye's own right and up at this point (not the camera's: at the picture's edge the reflections would slide off the ball)
    side.operation, unit.operation, over.operation, dx.operation, dy.operation = "CROSS_PRODUCT", "NORMALIZE", "CROSS_PRODUCT", "DOT_PRODUCT", "DOT_PRODUCT"
    side.inputs[0].default_value = UP
    for a, b in ((geo.outputs["Incoming"], side.inputs[1]), (side.outputs["Vector"], unit.inputs[0]), (geo.outputs["Incoming"], over.inputs[0]), (unit.outputs["Vector"], over.inputs[1]), (geo.outputs["Normal"], dx.inputs[0]),
                 (unit.outputs["Vector"], dx.inputs[1]), (geo.outputs["Normal"], dy.inputs[0]), (over.outputs["Vector"], dy.inputs[1]), (dx.outputs["Value"], turn.inputs[0]), (dy.outputs["Value"], turn.inputs[1])):
        nt.links.new(a, b)
    half.inputs["Location"].default_value, half.inputs["Scale"].default_value = (.5, .5, 0), (.495, .495, 0)
    pic.image, pic.extension = img, "EXTEND"
    em.inputs["Strength"].default_value = GLOW
    clear.inputs[0].default_value = tint
    for a, b in ((turn.outputs[0], half.inputs[0]), (half.outputs[0], pic.inputs[0]), (pic.outputs["Color"], em.inputs[0]),
                 (pic.outputs["Alpha"], mix.inputs[0]), (clear.outputs[0], mix.inputs[1]), (em.outputs[0], mix.inputs[2]), (mix.outputs[0], out.inputs[0])):
        nt.links.new(a, b)
    m.surface_render_method, m.use_backface_culling, m.use_transparency_overlap = "BLENDED", True, False


def stuff():
    """The glass, and the gold: light only, its colour the mesh's own."""
    see_through(GLASS, paint(os.path.join(HERE, "textures", GLASS + ".png")), TINT)
    X.glowing()
    bpy.data.materials["AL_Melt"].name = LIQUID
    bpy.data.materials[LIQUID].copy().name = POURED


# ------------------------------------------------------------------ the way out

def exit_floor(lo=False):
    m, rng = S.new(lo), np.random.default_rng(70)
    line, flags = P.shape([EXIT], [P.rect(-9, 9, 40, 42)])
    P.floor(m, rng, line, flags, L4, 1.2, BRASS, [(DRAIN, DRAIN_R)], .9)
    o = (*DRAIN, L4)
    S.lathe(m, o, UP, [(DRAIN_R + .30, -.01), (DRAIN_R + .30, .02), (DRAIN_R + .27, .045), (DRAIN_R - .03, .045), (DRAIN_R - .06, .02), (DRAIN_R - .06, -.10)], 44, BRASS)
    S.lathe(m, o, UP, [(DRAIN_R, -.10), (.45, -.55), (0, -.55)], 44, IRON)             # the funnel
    for i in range(8):                                            # bars to its middle, level with the floor
        a = math.radians(22.5 + 45 * i)
        c, s = math.cos(a), math.sin(a)
        m.box((*(DRAIN + np.array((c, s)) * .56), L4 - .06), (.34, .055, .06), BRASS, rng, .018, frame=np.array(((c, -s, 0), (s, c, 0), (0, 0, 1.0))))
    S.lathe(m, o, UP, [(.26, -.14), (.26, -.02), (.235, 0), (0, 0)], 24, BRASS)
    return m


# ------------------------------------------------------------------ the flask

def glass(lo=False):
    """A round ball, a short shoulder, a long neck, a thick rolled lip and the mouth's inside (sheet A02)."""
    m, R = S.new(lo), BALL_R
    ball = [(R * math.sin(t), -R * math.cos(t)) for t in np.radians(np.linspace(0, 150, 12 if lo else 34))]
    # the builder's wall (FlaskWall): in at the shoulder, a waist one drops through, out again to a mouth 4 m wide
    neck = X.curve([ball[-1], (1.68, 3.98), (1.52, 4.80), (1.50, 5.60), (1.53, 6.50), (1.64, 7.40), (1.82, 8.10), (2.02, 8.55)], 2 if lo else 6)[1:]
    lip = [(2.02 + .27 * math.sin(t), 8.75 - .26 * math.cos(t)) for t in np.radians(np.linspace(20, 180, 5 if lo else 14))]
    skin(m, [tuple(map(float, q)) for q in ball + neck])
    skin(m, lip + [(1.90, 8.93), (1.86, 8.55), (1.70, 8.05), (1.52, 7.40), (1.41, 6.50), (1.38, 5.60), (1.40, 4.80), (1.50, 4.10), (1.68, 3.60)])
    return m


def skin(m, prof, seg=72):
    """S.lathe round the flask's axis, but smooth from ring to ring."""
    seg = seg // 3 if m.lo else seg
    q = np.array(prof)
    g = np.gradient(q, axis=0)
    n = np.stack((g[:, 1], -g[:, 0]), 1) / np.linalg.norm(g, axis=1)[:, None]
    for i in range(len(q) - 1):
        for k in range(seg):
            p, nr, uv = [], [], []
            for j, t in ((i, k), (i, k + 1), (i + 1, k + 1), (i + 1, k)):
                e = np.array((math.cos(2 * math.pi * t / seg), math.sin(2 * math.pi * t / seg), 0))
                p.append(BALL + (0, 0, q[j][1]) + e * q[j][0])
                nr.append(e * n[j][0] + np.array((0, 0, n[j][1])))
                uv.append((t / seg * 8, q[j][1]))
            keep = [1, 2, 3] if q[i][0] < 1e-6 else range(4)
            m.poly([p[j] for j in keep], [nr[j] for j in keep], [uv[j] for j in keep], GLASS)


def gold(lo=False, level=LEVEL):
    """What has dripped into it: deep amber below, brighter towards a level top with slow swirls and a lit edge."""
    m, r = S.new(lo), BALL_R - .17
    m.c = []
    low, z0, seg = np.array((126, 66, 6)), level, 24 if lo else 96
    lin = lambda c: tuple(float(v) for v in (np.clip(c, 0, 255) / 255) ** 2.2)
    side = lambda z, a: low + (np.array((240, 166, 34)) - low) * (np.clip((z + r) / (z0 + r), 0, 1) ** 1.5) * (1 + .13 * math.sin(3 * a + 2.1 * z) * math.sin(1.7 * z + 2 * a))

    def top(d, a):
        p, q_ = d * math.cos(a), d * math.sin(a)
        s = math.sin(7 * p + 3.2 * math.sin(3.1 * q_ + .6)) * .6 + math.sin(9 * q_ - 2.6 * math.sin(4 * p + 1.7)) * .4
        c = np.array((238, 168, 40)) + np.array((17, 50, 70)) * max(0, s) * (1 - d ** 6) - np.array((40, 48, 22)) * max(0, -s) * (1 - d ** 6)
        return c + (np.array((255, 232, 140)) - c) * np.clip((d - .90) / .08, 0, 1)

    end = math.acos(-z0 / r)
    rows = [(r * math.sin(t), -r * math.cos(t), None) for t in np.linspace(0, end, 8 if lo else 22)]
    rim = rows[-1][0]
    face = [(rim * d, z0, d) for d in ((1, .9, .6, .3, 0) if lo else (1, .97, .92, .86, .79, .72, .64, .56, .48, .4, .32, .24, .16, .08, 0))]
    for ring in (rows, face):
        for (r0, a0, d0), (r1, a1, d1) in zip(ring, ring[1:]):
            for k in range(seg):
                q = []
                for rr, zz, dd, t in ((r0, a0, d0, k), (r0, a0, d0, k + 1), (r1, a1, d1, k + 1), (r1, a1, d1, k)):
                    a = 2 * math.pi * t / seg
                    e = np.array((math.cos(a), math.sin(a), 0))
                    q.append((BALL + e * rr + (0, 0, zz), np.array(UP, float) if dd is not None else (e * rr + (0, 0, zz)) / r, lin(top(dd, a) if dd is not None else side(zz, a))))
                q = q[1:] if r0 < 1e-6 else q[:3] if r1 < 1e-6 else q
                m.poly([v[0] for v in q], [v[1] for v in q], [(0, 0)] * len(q), LIQUID)
                m.c += [v[2] for v in q]
    return m


def cradle(lo=False):
    """Four iron legs in brass feet, a brass ring the ball sits in, the brass collar that takes the neck in under the sill."""
    m, rng = S.new(lo), np.random.default_rng(71)
    low = 1.95
    r, z = math.sqrt(BALL_R ** 2 - low ** 2), BALL[2] - low
    o = (BALL[0], BALL[1], 0)
    S.lathe(m, o, UP, [(r - .16, z - .24), (r + .30, z - .24), (r + .36, z - .18), (r + .36, z + .16), (r + .30, z + .22), (r + .10, z + .22), (r + .02, z + .06), (r - .16, z - .24)], 56, BRASS)
    for k in range(4):
        d = 45 + 90 * k
        fr = W.facing(d)
        c = np.array(W.at(r + .36, d, 0)) + o
        m.box((c[0], c[1], (FLOOR + z) / 2), (.30, .30, (z - FLOOR) / 2 + .05), IRON, rng, .06, frame=fr)
        m.box((c[0], c[1], FLOOR + .42), (.40, .40, .42), BRASS, rng, .06, frame=fr)
        m.box((c[0], c[1], z - .02), (.38, .38, .34), BRASS, rng, .06, frame=fr)
        S.rivet(m, c + np.array(W.at(.38, d, z)), W.at(1, d, 0), .10, LIGHT)
        e = np.array(W.at(r + .36, d + 90, 0)) + o                # ties from leg to leg
        for h in (-1.6, -5.6):
            mid, g = (c + e) / 2, (e - c) / np.linalg.norm(e - c)
            m.box((mid[0], mid[1], h), (np.linalg.norm(e - c) / 2 - .2, .11, .16), IRON, rng, .03, frame=np.array(((g[0], -g[1], 0), (g[1], g[0], 0), (0, 0, 1.0))))
    y0 = 37.02                                                    # the spout: from under the floor before the sill, short, over the mouth's rim; the gold jumps the rest
    S.lathe(m, (0, y0, 0), UP, [(.50, 15.98), (.72, 15.98), (.76, 16.04), (.76, 16.20), (.92, 16.28), (.92, 16.74)], 36, BRASS)
    line = X.curve([(0, y0, 16.10, .52), (0, y0 - .03, 15.86, .52), (0, y0 - .25, 15.56, .50), (0, POUR[0] + .30, 15.40, .46), (0, *POUR, .42)], 2 if lo else 6)
    X.tube(m, line, 28, BRASS)
    way = np.array((0, -.30, -.12)) / math.hypot(.30, .12)
    S.lathe(m, np.array((0, *POUR)), way, [(.42, -.16), (.50, -.14), (.50, .02), (.46, .05), (.36, .05), (.34, 0), (.30, -.5)], 28, BRASS)
    for i in range(8):
        a = 360 * (i + .5) / 8
        S.rivet(m, (0, y0, 0) + np.array(W.at(.92, a, 16.50)), W.at(1, a, 0), .07, BRASS)
    return m


# ------------------------------------------------------------------ the pump (its own axes: x along the bridge to the worm, y away from it)

def pour(lo=False):
    """The gold's jump from the spout into the mouth and down to its face: a round thread, thinner as it falls (uv: across, metres along)."""
    m, n = S.new(lo), 7 if lo else 14
    m.c, rows, along = [], [], 0.0
    for i in range((10 if lo else 26) + 1):
        t = 1.33 * i / (10 if lo else 26)
        p = np.array((0, POUR[0] + .10 - 1.9 * t, POUR[1] - .04 - .45 * t - 4.905 * t * t))
        v = np.array((0, -1.9, -.45 - 9.81 * t))
        along += np.linalg.norm(p - rows[-1][0]) if rows else 0
        rows.append((p, v / np.linalg.norm(v), max(.085, .27 / math.sqrt(1 + 1.1 * t * 9.81 / 1.95)), along))
    for (p0, w0, r0, a0), (p1, w1, r1, a1) in zip(rows, rows[1:]):
        if p1[2] < BALL[2] + LEVEL - .25:
            break
        for k in range(n):
            q = []
            for p, w, r, a, j in ((p0, w0, r0, a0, k), (p0, w0, r0, a0, k + 1), (p1, w1, r1, a1, k + 1), (p1, w1, r1, a1, k)):
                x, g = np.array((1.0, 0, 0)), 2 * math.pi * j / n
                e = x * math.cos(g) + np.cross(w, x) * math.sin(g)
                q.append((p + e * r, e, (math.cos(g), a)))
            m.poly([v[0] for v in q], [v[1] for v in q], [v[2] for v in q], POURED)
            m.c += [tuple(float(c) for c in (np.array((255, 176, 44)) / 255) ** 2.2)] * 4
    m.glow = [1.0] * len(m.c)                                     # AlchemyFlow's alpha: it covers
    return m


def cheek_place(p, n):
    return np.array((p[1], p[0], p[2])), np.array((n[1], n[0], n[2]))


def frame(lo=False):
    m, rng = S.new(lo), np.random.default_rng(72)
    # two iron beams that carry it, open between them (nothing to stand on), tied to the bridge, on a column
    for sy in (-.42, .42):
        m.box((-1.05, sy, -.27), (2.15, .045, .20), IRON, rng, .012)
        for z in (-.08, -.46):
            m.box((-1.05, sy, z), (2.15, .14, .035), IRON, rng, .012)
    for x in (-3.1, -1.4, .95):
        m.box((x, -.28, -.27), (.10, .72 if x > -3 else .62, .15), IRON, rng, .02)
        m.box((x, -.93, -.30), (.24, .05, .22), IRON, rng, .02)
    S.lathe(m, (-.75, 0, 0), UP, [(.85, FLOOR - L2), (.85, FLOOR - L2 + .30), (.78, FLOOR - L2 + .38), (.52, FLOOR - L2 + .42), (.46, FLOOR - L2 + .75), (.42, FLOOR - L2 + .85), (.42, -1.3), (.50, -1.1), (.66, -1.0), (.66, -.49)], 28, IRON)
    for i in range(4):
        S.ring(m, (-.75, 0, 0), UP, FLOOR - L2 + 2.4 + 4.0 * i, .41, .13, .08, LIGHT, 28)
    # the tapered foot on its plinth, brass belts, two cheeks with the brass axle
    m.box((0, 0, .10), (.82, .72, .16), IRON, rng, .05)
    m.box((0, 0, .36), (.70, .60, .12), IRON, rng, .05)
    m.box((0, 0, 1.45), (.60, .50, 1.0), IRON, rng, .05, taper=.66)
    m.box((0, 0, .56), (.635, .535, .07), BRASS, rng, .025)
    m.box((0, 0, 2.38), (.47, .56, .075), BRASS, rng, .025)
    m.box((0, 0, 2.52), (.42, .50, .07), IRON, rng, .03)
    m.place = cheek_place
    for sg in (-1, 1):
        a, b = sorted((sg * .27, sg * .47))
        k = 5 if lo else 13
        for x, s_ in ((a, -1), (b, 1)):                           # a cheek: straight sides, a round head on the axle
            edge = [(-.40, 2.55), (-.40, PIVOT)] + [(-.40 * math.cos(t), PIVOT + .40 * math.sin(t)) for t in np.linspace(0, math.pi, k)[1:]] + [(.40, 2.55)]
            m.poly([(x, *q) for q in edge], [(s_, 0, 0)] * len(edge), edge, IRON)
        for p, q in zip(edge, edge[1:]):
            n = np.array((0, -(q[1] - p[1]), q[0] - p[0]))
            r0, r1 = (np.array((0, e[0], max(0.0, e[1] - PIVOT))) for e in (p, q))
            soft = p[1] >= PIVOT and q[1] >= PIVOT
            m.poly([(a, *p), (a, *q), (b, *q), (b, *p)], [r0, r1, r1, r0] if soft else [n] * 4, [(0, p[1]), (0, q[1]), (.2, q[1]), (.2, p[1])], IRON)
    m.place = W.still_place
    for sg in (-1, 1):
        S.lathe(m, (0, sg * .47, PIVOT), (0, sg, 0), [(.24, 0), (.24, .06), (.20, .10), (.12, .11), (.10, .16), (0, .17)], 24, BRASS)
    # the pump's cylinder under the thin end
    c = (-CYL, 0, 0)
    m.box((-CYL, 0, .10), (.62, .62, .16), IRON, rng, .05)
    S.lathe(m, c, UP, [(.44, .25), (.44, 1.50), (.52, 1.55), (.55, 1.60), (.55, 1.74), (.50, 1.80), (.22, 1.80), (.20, 1.76)], 32, IRON)
    S.lathe(m, c, UP, [(.22, 1.78), (.22, 1.98), (.18, 2.02), (.150, 2.02), (.150, 1.80)], 24, BRASS)
    S.ring(m, c, UP, .42, .43, .10, .08, BRASS, 32)
    S.ring(m, c, UP, 1.08, .43, .06, .05, BRASS, 32)
    # its copper pipe along the bridge's side to the worm's landing
    y, z = 1.52 - OUT_, -.33
    line = [(-ARM, -.40, .62), (-ARM, y + .10, .62), (-ARM, y, .52), (-ARM, y, -.13), (-ARM + .06, y, -.27), (-ARM + .20, y, z), (0, y, z), (BACK - 2.86, y, z)]
    X.tube(m, [(*q, .125) for q in line], 14, COPPER, (0, 0, 1.0) if abs(line[1][1] - line[0][1]) > 0 else UP)
    for x in np.arange(-1.7, BACK - 3.0, 1.1):
        S.ring(m, (x, y, z), (1, 0, 0), 0, .12, .05, .05, BRASS, 14)
    S.lathe(m, (BACK - 2.86, y, z), (1, 0, 0), [(.12, -.16), (.23, -.16), (.23, -.05), (.12, -.05)], 18, BRASS)
    return m


def rocker(lo=False):
    """The beam on its axle: 0 = the pivot."""
    m, rng = S.new(lo), np.random.default_rng(73)
    m.box((-(ARM - REACH) / 2 - .10, 0, 0), ((ARM + REACH) / 2 - .05, .17, .20), IRON, rng, .045)
    S.lathe(m, (0, -.255, 0), (0, 1, 0), [(0, 0), (.33, 0), (.33, .51), (0, .51)], 28, IRON)
    m.box((REACH + .05, 0, -.10), (.40, .36, .68), IRON, rng, .07, taper=.90, turn=math.radians(-8))
    for sg in (-1, 1):                                            # the weight's brass plate line (the sheet's worn edge)
        m.box((REACH + .05, sg * .355, -.10), (.27, .02, .52), BRASS, rng, .012, taper=.90, turn=math.radians(-8))
        m.box((REACH + .05, sg * .372, -.10), (.235, .02, .485), IRON, rng, .012, taper=.90, turn=math.radians(-8))
        S.lathe(m, (-ARM, sg * .15, 0), (0, sg, 0), [(.27, 0), (.27, .10), (.23, .14), (.15, .15), (.13, .19), (0, .20)], 24, BRASS)
    S.lathe(m, (-ARM, -.16, 0), (0, 1, 0), [(0, 0), (.27, 0), (.27, .32), (0, .32)], 24, IRON)
    return m


def rod(lo=False):
    """0 = the pin on the beam's end."""
    m, rng = S.new(lo), np.random.default_rng(74)
    for sg in (-1, 1):
        m.box((0, sg * .235, -.13), (.085, .035, .27), LIGHT, rng, .015)
    m.box((0, 0, -.42), (.12, .27, .07), BRASS, rng, .025)
    S.lathe(m, (0, 0, 0), UP, [(.105, -ROD), (.105, -.45)], 18, LIGHT)
    return m


# ------------------------------------------------------------------ the set

def pose(deg):
    """The rocker at `deg` (+ = the weight up, as CoolingWorm's z turn), the rod under its end."""
    r = math.radians(deg)
    PARTS["Rocker"].rotation_euler = (0, -r, TURN)
    PARTS["Rod"].location = PUMP + np.array((*(-ARM * math.cos(r) * D), PIVOT - ARM * math.sin(r)))


def build(lo=False):
    PARTS.clear()
    stuff()
    zero, end, tag = np.zeros(3), "_LOD1" if lo else "", "far" if lo else "near"
    ex, cr, fr, ro, rd = exit_floor(lo), cradle(lo), frame(lo), rocker(lo), rod(lo)
    axle = PUMP + (0, 0, PIVOT)
    al_ao.bake([(ex, zero, 1.0), (cr, zero, 1.0)], "al_flask_exit_" + tag, lo, (), 1.0, .30)
    al_ao.bake([(fr, PUMP, 1.0, TURN), (ro, axle, 1.0, TURN), (rd, axle + (*(-ARM * D), 0), 1.0, TURN)], "al_flask_pump_" + tag, lo, (), 1.0, .30)
    for n, m, at in (("Exit", ex, zero), ("Cradle", cr, zero), ("Glass", glass(lo), zero), ("Gold", gold(lo), zero), ("Pour", pour(lo), zero), ("Frame", fr, PUMP), ("Rocker", ro, axle), ("Rod", rd, axle)):
        PARTS[n] = m.object("AL_" + {"Exit": "ExitFloor", "Cradle": "FlaskCradle", "Glass": "FlaskGlass", "Gold": "FlaskGold", "Pour": "FlaskPour"}.get(n, "Pump" + n) + end)
        PARTS[n].location = at
    for n in ("Frame", "Rocker", "Rod"):
        PARTS[n].rotation_euler = (0, 0, TURN)
    pose(12)


# ------------------------------------------------------------------ checks and stills

def check(which):
    from mathutils.bvhtree import BVHTree
    tree = lambda obs: BVHTree.FromPolygons([o.matrix_world @ v.co for o in obs for v in o.data.vertices],
                                            [[i + sum(len(q.data.vertices) for q in obs[:k]) for i in t.vertices] for k, o in enumerate(obs) for t in (o.data.calc_loop_triangles(), o.data.loop_triangles)[1]])
    for lo in [q for q in (False, True) if which in ("check", "far" if q else "near")]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        T.A.rk.LIB = T.A.LIB
        build(lo)
        bpy.context.view_layer.update()
        tri = {n: (o.data.calc_loop_triangles(), len(o.data.loop_triangles))[1] for n, o in PARTS.items()}
        print("AL_FLASK", "far" if lo else "near", sum(tri.values()), tri)
        t, holes, over, low, count = tree([PARTS["Exit"]]), 0, 0.0, 0.0, 0
        for x in np.arange(-5.97, 5.98, .06):
            for y in np.arange(36.43, 39.98, .06):
                q, *_ = t.ray_cast(Vector((x, y, L4 + 2.6)), Vector((0, 0, -1)), 4)
                count += 1
                if q is None or q.z < L4 - .6:
                    holes += 1
                else:
                    over, low = max(over, q.z - L4), min(low, q.z - L4)
        print("AL_FLASK exit floor: rays", count, "holes", holes, "over it", round(over, 3), "deepest", round(low, 3))
        if lo:
            continue
        still, bad, tip = tree([PARTS["Frame"]]), {}, []
        for deg in range(-14, 13, 2):                             # the whole swing against what stands still
            pose(deg)
            bpy.context.view_layer.update()
            n = [len(still.overlap(tree([PARTS[k]]))) for k in ("Rocker", "Rod")]
            foot = (PARTS["Rod"].matrix_world @ Vector((0, 0, -ROD))).z - L2
            tip.append(round(foot, 2))
            bad[deg] = n
        print("AL_FLASK pump: cut faces [rocker, rod] by angle", bad, "the rod's foot over the bridge's floor", min(tip), max(tip), "(cylinder .25 .. 1.80)")
        fr = W.facing(W.WORM)                                     # clear of what is walked on: the bridge's 2.6 m, the worm's landing and 1.6 m before its face
        near = 99.0
        for n in ("Frame", "Rocker", "Rod"):
            for v in PARTS[n].data.vertices:
                p = PARTS[n].matrix_world @ v.co
                if p.z > L2 - .05:
                    rel = np.array((p.x, p.y)) - P.EA
                    near = min(near, abs(rel[0] * -D[1] + rel[1] * D[0]) - 1.3)
        q = fr.T @ np.array((PUMP[0] - P.EAST[0], PUMP[1] - P.EAST[1], 0))
        print("AL_FLASK pump: beside the walk by at least", round(near, 3), "m; the pivot from the worm's middle line", round(q[0], 2), "m, out from the tower's wall", round(q[1] - W.R, 2), "m")
        H.ring(True)
        bpy.context.view_layer.update()
        hall = tree([o for o in bpy.context.scene.objects if o.type == "MESH" and o not in PARTS.values() and not o.hide_render])
        P.build(True)
        bpy.context.view_layer.update()
        near = tree([o for o in P.PARTS.values()])
        print("AL_FLASK against the drums and floors:", {n: len(near.overlap(tree([PARTS[n]]))) for n in ("Glass", "Cradle")})
        print("AL_FLASK against the hall's wall: glass", len(hall.overlap(tree([PARTS["Glass"]]))), "cradle", len(hits := hall.overlap(tree([PARTS["Cradle"]]))))
        me = PARTS["Cradle"].data
        me.calc_loop_triangles()
        mid = np.array([np.mean([me.vertices[i].co for i in me.loop_triangles[b].vertices], 0) for _, b in hits] or [(0, 0, 0)])
        print("AL_FLASK where", mid.min(0).round(2), mid.max(0).round(2))


VIEWS = {"exit": ((-7.5, 25.5, 24.0), (.3, 37.8, 16.6), 24), "flask": ((13.5, 24.0, 7.5), (.2, 35.6, 7.2), 18), "pump": ((13.6, 23.5, 13.4), (20.6, 13.2, 9.6), 28), "bridge": ((8.0, 15.0, 12.2), (22.0, 11.2, 10.0), 24)}


def shoot(what):
    lo, what = what.startswith("far_"), what.replace("far_", "")
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T.A.rk.LIB = T.A.LIB
    V = Vector
    if what.startswith("sheet_"):
        sc, cam = T.A.jw._studio(T.k, 700, 700)
        build(lo)
        mine = ("Glass", "Gold", "Pour") if what == "sheet_flask" else ("Frame", "Rocker", "Rod")
        for n, o in PARTS.items():
            o.hide_render = n not in mine
        if what == "sheet_pump":                                  # as the sheet stands: only what is over the beams
            pose(-10)
        W.lights(sc, ())
        for way, watts in (((9, 13, -26), 3.4), ((14, 8, -10), 1.0)):
            s = bpy.data.lights.new("sun", "SUN")
            s.energy, s.angle = watts, .2
            o = bpy.data.objects.new("sun", s)
            sc.collection.objects.link(o)
            o.rotation_euler = V(way).to_track_quat("-Z", "Y").to_euler()
        to, dist, yaw, up_, lens = (V((0, 34.8, 8.2)), 90, 262, 13, 168) if what == "sheet_flask" else (V(PUMP) + V((*(-D * .7), 1.5)), 40, math.degrees(TURN) + 128, 24, 190)
        t, e = math.radians(yaw), math.radians(up_)
        cam.location = to + V((math.cos(t) * math.cos(e), math.sin(t) * math.cos(e), math.sin(e))) * dist
        cam.data.lens, cam.data.clip_end = lens, 400
    else:
        sc, cam = T.A.jw._studio(T.k, 1400, 900)
        build(lo)
        H.ring(True)
        for q in (X, S, W, P):
            q.build(True)
        T.mood(sc)
        W.lights(sc, (((-34, -8, 22), (-22, 12, 4), (.78, .85, 1.0), 9000, 8), ((26, -20, 27), (20, -2, 12), (1.0, .74, .62), 9000, 8), ((14, 28, 20), (19, 12, 9), (1.0, .78, .60), 6500, 8),
                      ((-14, 6, 30), (-3, 20, 17), (1.0, .80, .52), 7000, 8), ((-9, 24, 27), (0, 37, 17), (1.0, .72, .38), 5000, 7), ((-8, 25, 8), (0, 35, 4), (1.0, .74, .42), 3500, 6),
                      ((-14, -14, 12), (-18, 0, 3), (.86, .88, 1.0), 3500, 6)))
        bpy.ops.mesh.primitive_plane_add(size=86, location=(0, 0, FLOOR))
        ob = bpy.context.object
        for d in ob.data.uv_layers[0].data:
            d.uv = d.uv * 86
        ob.data.materials.append(T.A.rk._material(bpy, "AL_Slag", T.INFO["AL_Slag"]))
        if what == "whole":
            eye, to, lens = V((-14, -33, 26)), V((0, 8, 6)), 18
        else:
            eye, to, lens = V(VIEWS[what][0]), V(VIEWS[what][1]), VIEWS[what][2]
        cam.data.lens, cam.location = lens, eye
    cam.rotation_euler = (to - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, ("far_" if lo else "") + what + ".png")
    bpy.ops.render.render(write_still=True)
    if what == "exit" and not lo:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "al_flask.blend"), compress=True)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1]
    check(a) if a in ("check", "near", "far") else shoot(a)
