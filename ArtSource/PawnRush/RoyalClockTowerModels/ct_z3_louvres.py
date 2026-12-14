"""Z3 ③→④ the louvres (R1098, ct-upper, 2026-12-14): the seven slats of LouvreWindow, each on its own pivot, and
their frame - sheet A06 cells 5 (open) and 6 (shut). The window bay, its sill, cheeks and corbel are ct-shell's.

    blender -b --factory-startup --python ct_z3_louvres.py [-- stills]

The builder (RoyalClockTowerBuilder.Devices.Louvres): x 4 .. 8, from the bracket (18.5) to the top (22), climbed facing
south from inside the tower; slat k's pivot at (6, 18.16, 18.75 + k * 0.5), the board 3.9 wide, 0.46 high, 0.06 thick,
turned about x by LouvreTilt (0 shut, 60 degrees open: Unity's +x turn is Blender's -x turn - the board's top swings
north, into the tower). Jambs: x 3.8 .. 4.0 and 8.0 .. 8.2, y 18.0 .. 18.3. Nothing over the top at 22: the climbers
go over it onto the sill.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ct_z3_common as z3   # noqa: E402
from ct_z3_common import *  # noqa: E402,F401,F403

SLOTS = ["wood", "brass", "gold", "rope", "iron"]
WOOD, BRASS, GOLD, ROPE, IRON = range(5)
N = 7
H = TopY - BeamY                     # 3.5
XM = (LouvreX0 + LouvreX1) / 2
YS = LouvreZ1 - .04                  # 18.16: the slats' pivots


def slat_mesh():
    """One slat about its pivot: a board with rounded edges, thicker in the middle (a shallow lens section, A06), a
    brass pin boss at each end."""
    bm = bmesh.new()
    w, h, t = LouvreX1 - LouvreX0 - .1, H / N - .012, .07
    sec = [(-h / 2, 0), (-h / 2 + .03, t * .45), (-h / 4, t * .62), (0, t * .7), (h / 4, t * .62), (h / 2 - .03, t * .45),
           (h / 2, 0), (h / 2 - .03, -t * .45), (h / 4, -t * .62), (0, -t * .7), (-h / 4, -t * .62), (-h / 2 + .03, -t * .45)]
    pts = [(y, z) for z, y in sec]       # (y thickness, z height)
    part = k.prism(pts, -w / 2, w / 2, WOOD)
    merge(bm, part, Matrix(((0, 0, 1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
    for sx in (-1, 1):
        tube(bm, (sx * (w / 2 - .02), 0, 0), (sx * (w / 2 + .06), 0, 0), .07, 12, BRASS)
        lathe_into(bm, [(0, 0), (.09, 0), (.09, .02), (.05, .05), (0, .05)], (sx * (w / 2 + .06), 0, 0), 12, BRASS, axis=(sx, 0, 0))
    return bm


def build(col=None, tilt=0.0):
    """tilt: LouvreTilt in degrees (0 shut, 60 open) - the reference pose is shut."""
    col = col or collection("Z3 louvres")
    src = z3.obj("Z3 louvre slat (mesh)", slat_mesh(), col, SLOTS)
    z3.auto_uvs(src, salt=1)
    col.objects.unlink(src)
    slats = []
    for kk in range(N):
        piv = empty("Z3 louvre slat %d (pivot)" % (kk + 1), col, (XM, YS, BeamY + .25 + kk * H / N))
        piv.rotation_euler = (-math.radians(tilt), 0, 0)
        o = bpy.data.objects.new("Z3 louvre slat %d" % (kk + 1), src.data)
        w = o.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        w.keep_sharp = True
        col.objects.link(o)
        o.parent = piv
        slats.append(o)
    # the frame: two moulded jambs (A06: a thick honey frame with a rounded edge), a bottom rail on the bracket, gold
    # pin plates where the slats turn, a turned cap on each jamb's head (no head over the top: the way goes over)
    bm = bmesh.new()
    # the jambs are wider than the builder's 0.2 m pictures (A06: a frame a sixth of the window's width), out over the
    # wall's inner face, never over the held face x 4 .. 8
    for x0, x1 in ((LouvreX0 - .55, LouvreX0), (LouvreX1, LouvreX1 + .55)):
        box(bm, x0, x1, Z0 + .02, Z0 + .3, BeamY, TopY, .06, 2, WOOD)
        xi = x1 if x0 < XM else x0
        # an inner bead (the frame's rebate) and an outer roll
        box(bm, xi - .1 if x0 < XM else xi, xi if x0 < XM else xi + .1, Z0 + .28, Z0 + .38, BeamY, TopY - .03, .035, 2, WOOD)
        xo = x0 if x0 < XM else x1
        tube(bm, (xo, Z0 + .3, BeamY), (xo, Z0 + .3, TopY - .03), .07, 12, WOOD)
        for kk in range(N):
            z = BeamY + .25 + kk * H / N
            box(bm, xi - .012 if x0 < XM else xi, xi if x0 < XM else xi + .012, YS - .12, YS + .12, z - .12, z + .12, .01, 1, GOLD)
        xc = (x0 + x1) / 2
        box(bm, x0 - .04, x1 + .04, Z0, Z0 + .42, TopY - .22, TopY - .02, .04, 2, WOOD)              # the impost
        lathe_into(bm, [(0, 0), (.2, 0), (.21, .06), (.15, .1), (.12, .16), (0, .17)], (xc, Z0 + .2, TopY - .02), 16, GOLD)
    box(bm, LouvreX0 - .6, LouvreX1 + .6, Z0 + .02, Z0 + .4, BeamY - .14, BeamY + .08, .05, 2, WOOD)
    rivets(bm, [(x, Z0 + .405, BeamY - .03) for x in (LouvreX0 + .3, XM, LouvreX1 - .3)], (0, 1, 0), .05, GOLD)
    frame = z3.obj("Z3 louvre frame", bm, col, SLOTS)
    z3.auto_uvs(frame, salt=2)
    # the boy's cord (builder: from the top slat's east end to the ringer's boy, a picture): a rope with a gold toggle
    bm = bmesh.new()
    a = Vector((LouvreX1 + .15, YS + .1, TopY - .3))
    b = Vector((LouvreX1 + 1.2, TopGapZ1 + .45, TopY + .55))
    tube(bm, a, (a + b) / 2 + Vector((0, 0, -.12)), .03, 8, ROPE)
    tube(bm, (a + b) / 2 + Vector((0, 0, -.12)), b, .03, 8, ROPE)
    tube(bm, b, b + Vector((.04, .05, -.18)), .05, 10, GOLD)
    cord = z3.obj("Z3 louvre cord", bm, col, SLOTS)
    z3.auto_uvs(cord, salt=3)
    return col, slats + [frame, cord]


if __name__ == "__main__":
    a = args()
    fresh()
    col, objs = build()
    save("ct_z3_louvres")
    if "stills" in a:
        S = z3.still
        # inside view, from the north-west a little up: the slats as the climbers see them
        render(S("louvre_shut"), (XM, Z0, 20.2), 160, 6, 9.5, 50, 900, 1000)
        compare(z3.ref("louvre_shut"), S("louvre_shut"), S("louvre_shut_compare"))
        for o in bpy.data.objects:
            if o.name.endswith("(pivot)"):
                o.rotation_euler = (-math.radians(LouvreAngle), 0, 0)
        render(S("louvre_open"), (XM, Z0, 20.2), 160, 6, 9.5, 50, 900, 1000)
        compare(z3.ref("louvre_open"), S("louvre_open"), S("louvre_open_compare"))
        print("[ct_z3_louvres] tris", tris_of(objs))
