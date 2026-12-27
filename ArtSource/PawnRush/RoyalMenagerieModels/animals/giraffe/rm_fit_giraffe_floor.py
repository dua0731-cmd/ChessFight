"""rm_fit_giraffe_floor.py - the judged floor read off the lowered giraffe (R1121, 12-22 '판정 맞춤').

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_fit_giraffe_floor.py

Poses each giraffe as rm_bake_giraffe_clips.py bakes it, at u = 2.0 s (held down, between the two bites: the neck is
still all the down time), and casts rays straight down onto its skin (BVH of the evaluated mesh) along the walk line:
the back (rump at the tier's edge -> the withers' top, on the body's middle line) and the neck (the withers -> its bone
tails neck_01 .. neck_08, the highest hit across +-0.3 m). The walk line ends where the head begins (the skin jumps up:
the poll, the ossicones). Fitted with straight pieces (a knot every .3 m, more where a piece strays more than 3 cm).

Frames (the game's, RoyalMenagerieTimes):
  body  origin the withers' top (NeckFoot, L2 + GirWithers = 9.4 m: the model stands on PenFloor 3.2 m, its withers
        6.2 m up), z forward along the back (rump -> withers, `flat`), x to its right, y up.
  neck  the same origin, turned GirNeckYaw deg right about y (toward the walk line's end): the GiraffeNeck pivot's.
Prints the C# arrays for RoyalMenagerieTimes and writes floor_fit.json (the profile, the fit, the gaps, the slopes).
"""
import os
import sys
import json
import math

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_argv = sys.argv
sys.argv = _argv[:_argv.index("--")] if "--" in _argv else _argv
import rm_motion_giraffe as G                # noqa: E402
sys.argv = _argv
import bpy                                   # noqa: E402
from mathutils import Vector                 # noqa: E402
from mathutils.bvhtree import BVHTree        # noqa: E402

PEN = 3.2                 # RoyalMenagerieTimes.PenFloor (the model's z 0)
WITHERS = 9.4             # L2 + GirWithers
BACK = 4.4                # GirBack: rump -> withers along the back
U = 2.0
SLOPE_CAP = 18.4          # deg: the steepest the walk line may be (the steeper walkable ramps of the yard)
OUT = os.path.join(HERE, "floor_fit.json")


def body_of(p, w):
    """Blender (model faces -y, its right is -x) -> body frame (x right, y up, z forward) about the withers' top w."""
    return (-(p.x - w.x), p.z - w.z, -(p.y - w.y))


def tree_of(low):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    ev = low.evaluated_get(dg)
    me = ev.to_mesh()
    mw = low.matrix_world
    vs = [mw @ v.co for v in me.vertices]
    polys = [tuple(p.vertices) for p in me.polygons]
    zmin = min(v.z for v in vs)
    ev.to_mesh_clear()
    return BVHTree.FromPolygons(vs, polys), zmin


def top_at(tree, w, x, z, half=.3, n=7):
    """The skin's highest point at body (x, z), across +-half (body x): rays straight down."""
    best = None
    for k in range(n):
        xx = x + (-half + 2 * half * k / (n - 1)) if n > 1 else x
        hit = tree.ray_cast(Vector((w.x - xx, w.y - z, 40.0)), Vector((0, 0, -1)))
        if hit[0] is not None:
            y = hit[0].z - w.z
            best = y if best is None else max(best, y)
    return best


def capped(prof, deg=None):
    """The best line no steeper than `deg` (sup norm): the middle of the profile's upper and lower `deg` envelopes."""
    m = math.tan(math.radians(SLOPE_CAP if deg is None else deg))
    lo = [max(y2 - m * abs(s - s2) for s2, y2 in prof) for s, y in prof]
    hi = [min(y2 + m * abs(s - s2) for s2, y2 in prof) for s, y in prof]
    return [(s, (a + b) * .5) for (s, _), a, b in zip(prof, lo, hi)]


def fit(prof, tol=.01, step=.3):
    """Straight pieces (a knot every `step`, more where a piece strays more than tol) through the capped line; the gap
    to the skin itself and the steepest piece."""
    line = capped(prof)
    s0, s1 = line[0][0], line[-1][0]
    knots = [s0 + step * k for k in range(int((s1 - s0) / step + 1e-6) + 1)]
    if s1 - knots[-1] > 1e-3:
        knots.append(s1)

    def y_at(s, pts):
        for (a, ya), (b, yb) in zip(pts, pts[1:]):
            if a - 1e-9 <= s <= b + 1e-9:
                return ya + (yb - ya) * (s - a) / max(1e-9, b - a)
        return pts[-1][1] if s > pts[-1][0] else pts[0][1]

    for _ in range(5):
        pts = [(s, y_at(s, line)) for s in knots]
        add = []
        for (a, ya), (b, yb) in zip(pts, pts[1:]):
            if any(a < s < b and abs(y_at(s, pts) - y) > tol for s, y in line):
                add.append((a + b) * .5)
        if not add:
            break
        knots = sorted(set(knots + add))
    pts = [(round(s, 3), round(y_at(s, line), 3)) for s in knots]
    gap = max(abs(y_at(s, pts) - y) for s, y in prof)
    slope = max(math.degrees(math.atan2(abs(yb - ya), b - a)) for (a, ya), (b, yb) in zip(pts, pts[1:]))
    return pts, gap, slope


def half_width(tree, w, x, z, ytop, drop=.08):
    """How far to each side (body x) the skin's top stays within `drop` of the walk line's top."""
    out = []
    for sgn in (-1, 1):
        d = 0.0
        while d < 1.5:
            hit = tree.ray_cast(Vector((w.x - (x + sgn * (d + .05)), w.y - z, 40.0)), Vector((0, 0, -1)))
            if hit[0] is None or hit[0].z - w.z < ytop - drop:
                break
            d += .05
        out.append(round(d, 2))
    return out


def main():
    rig, sk = G.open_scene()
    G.log("rig matrix_world", [list(r) for r in rig.matrix_world])
    low = bpy.data.objects["Giraffe"]
    out = {}
    for g in G.GIRAFFES:
        G.use(g)
        G.pose(sk, U)
        bpy.context.view_layer.update()
        tree, zmin = tree_of(low)
        pb = rig.pose.bones
        w = Vector(G.WITHERS_TOP)                      # the withers' top (model space, rest: the body never moves)
        mw = rig.matrix_world
        # the back: rump (BACK behind, on the tier: L2) -> the withers, on the body's middle line
        back = []
        for k in range(int(BACK * 10) + 1):
            z = -BACK + k * .1
            y = top_at(tree, w, 0.0, z, half=.25, n=5)
            back.append((round(z, 3), round(y, 4)))
        # the neck: withers -> neck bone tails (the walk line), highest hit across +-.3
        line = [(0.0, 0.0)]
        for n in G.NECK:
            bx, by, bz = body_of(mw @ pb[n].tail, w)
            line.append((bx, bz))
        cum = [0.0]
        for (x0, z0), (x1, z1) in zip(line, line[1:]):
            cum.append(cum[-1] + math.hypot(x1 - x0, z1 - z0))
        prof = []
        s = 0.0
        while s <= cum[-1] + 1e-6:
            k = max(i for i in range(len(cum) - 1) if cum[i] <= s + 1e-9) if s < cum[-1] else len(cum) - 2
            (x0, z0), (x1, z1) = line[k], line[k + 1]
            t = (s - cum[k]) / max(1e-9, cum[k + 1] - cum[k])
            x, z = x0 + (x1 - x0) * t, z0 + (z1 - z0) * t
            prof.append((round(s, 3), round(x, 4), round(z, 4), top_at(tree, w, x, z)))
            s += .1
        # where the head begins: the first jump of more than .2 m in .1 m past 2 m
        end = prof[-1][0]
        for (s0, _, _, y0), (s1, _, _, y1) in zip(prof, prof[1:]):
            if s0 > 2.0 and y0 is not None and y1 is not None and y1 - y0 > .2:
                end = round(s0 - .1, 3)
                break
        neck = [p for p in prof if p[0] <= end + 1e-6]
        ex, ez = neck[-1][1], neck[-1][2]
        yaw = math.degrees(math.atan2(ex, ez))           # + right of the body
        c, si = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        # in the neck's frame: along = z', across = x'
        neck_local = [(round(x * c - z * si, 4), y, round(x * si + z * c, 4)) for s, x, z, y in neck]
        nprof = [(p[2], p[1]) for p in neck_local]
        npts, ngap, nslope = fit(nprof)
        across = {}
        for zz, _ in npts:
            best = min(neck_local, key=lambda p: abs(p[2] - zz))
            across[zz] = best[0]
        bpts, bgap, bslope = fit([(z, y) for z, y in back])
        widths = [(p[0], half_width(tree, w, p[1], p[2], p[3])) for p in prof if p[0] <= end and round(p[0] * 10) % 10 == 0]
        jaw = body_of(mw @ pb["jaw"].tail, w)
        root = body_of(mw @ pb["neck_01"].head, w)
        out[g] = {"neck_yaw": yaw, "end": end, "neck_fit": [(across[z], y, z) for z, y in npts], "neck_gap": ngap,
                  "neck_slope": nslope, "back_fit": bpts, "back_gap": bgap, "back_slope": bslope,
                  "neck_profile": neck_local, "back_profile": back, "jaw_tip": jaw, "half_widths": widths, "neck_01": root, "zmin": zmin}
        # how far the neck rises: neck_01 -> neck_08's head, held down vs up (the middle of GirUp), in the neck's plane
        def chain(u):
            G.pose(sk, u)
            bpy.context.view_layer.update()
            a, b = body_of(mw @ pb["neck_01"].head, w), body_of(mw @ pb["neck_08"].head, w)
            d = [b[0] - a[0], b[1] - a[1], b[2] - a[2]]
            return math.degrees(math.atan2(d[1], math.hypot(d[0], d[2]))), math.degrees(math.atan2(d[0], d[2]))
        down_pitch, down_yaw = chain(U)
        up_pitch, up_yaw = chain(G.T_UP + G.GIR_UP * .5)
        G.pose(sk, U)
        bpy.context.view_layer.update()
        out[g]["rise"] = up_pitch - down_pitch
        out[g]["chain_down"] = (down_pitch, down_yaw)
        out[g]["chain_up"] = (up_pitch, up_yaw)
        G.log("giraffe %d: neck_01 -> neck_08 %.1f deg up / %.1f right held down, %.1f up / %.1f right raised: rises %.1f deg"
              % (g, down_pitch, down_yaw, up_pitch, up_yaw, up_pitch - down_pitch))
        G.log("giraffe %d: walk line %.2f m, %.1f deg right; neck fit gap %.3f slope %.1f; back gap %.3f slope %.1f; "
              "jaw tip %s; hooves z %.3f" % (g, end, yaw, ngap, nslope, bgap, bslope, [round(v, 2) for v in jaw], zmin))
    json.dump(out, open(OUT, "w"), indent=1)
    # the C# tables
    print("---- C#")
    print("        public static readonly float[] GirNeckYaw = { %s };" % ", ".join("%.2ff" % out[g]["neck_yaw"] for g in sorted(out)))
    for name, key in (("GirNeckLine", "neck_fit"),):
        print("        public static readonly Vector3[][] %s =\n        {" % name)
        for g in sorted(out):
            print("            new[] { %s }," % ", ".join("new Vector3(%.3ff, %.3ff, %.3ff)" % p for p in out[g][key]))
        print("        };")
    print("        public static readonly Vector2[][] GirBackLine =\n        {")
    for g in sorted(out):
        print("            new[] { %s }," % ", ".join("new Vector2(%.3ff, %.3ff)" % p for p in out[g]["back_fit"]))
    print("        };")
    print("        // rises: %s" % ", ".join("%.2f" % out[g]["rise"] for g in sorted(out)))
    r = out[sorted(out)[0]]["neck_01"]
    print("        public static readonly Vector3 GirNeckRoot = new Vector3(%.3ff, %.3ff, %.3ff);" % tuple(r))
    print("---- end")


main()
