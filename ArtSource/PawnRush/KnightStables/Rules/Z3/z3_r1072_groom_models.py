"""Knight stables zone 3, R1072 (12-17): the tack wall groom's table and long pole, made in Blender.

The user, 12-17: "탁자 모델링 해주고 실제 마구에 걸리게 다듬어주고 팔 애니메이션을 다듬어 손잡이 붙잡게" - the groom
(KnightStablesDressing.Groom.cs) stood on a table of plain Unity boxes and worked a pole of Unity cylinders. These two
models take their place; the C# places them (no ks_dressing.json entry: the groom is not a grey-box piece).

  Z3_A23_groom_table      the table on the east wing's roof: five planks on two ledgers, four legs on two sills lying on
                          the 36 degree roof, side braces, iron corner plates and nails. Origin the top's middle, at the
                          C#'s (BoardX, BoardY, BoardZ); 2.0 (x) x 1.6 (z), the legs cut to the roof under them.
  Z3_A24_groom_long_pole  the pole's shaft: origin its front end, along game +z 6 m (the C# stretches it so the butt
                          stays behind the back hand); a ferrule, a leather grip wrap, a butt cap.
  Z3_A25_groom_pole_hook  the hook head: origin the crook, a U opening downward that hangs over a harness's top lip, the
                          tine down on the wall side, a neck to the knuckle the shaft goes into. Turned only about up, so
                          it stays upright whatever the shaft's slope.

The same atlas, frame and export as z3_r1095_models.py (its definitions are read from it, its main() is not run):
Blender x = game x, Blender y = game z, Blender z = up; FBX straight to Assets/Resources/KnightStables/Models/Z3/<name>/.
In Unity a model's own frame is the game frame turned 180 degrees about up (z3_r1095's R), so the C# lays it under a root
turned so.

  blender -b --factory-startup --python z3_r1072_groom_models.py
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
_src = open(os.path.join(HERE, 'z3_r1095_models.py'), encoding='utf-8').read()
_src = _src.replace('\nmain()\n', '\n')
_ns = {'__file__': os.path.join(HERE, 'z3_r1095_models.py'), '__name__': 'z3_r1095_models'}
exec(compile(_src, 'z3_r1095_models.py', 'exec'), _ns)

Parts, IRON, DARK, LIGHT = _ns['Parts'], _ns['IRON'], _ns['DARK'], _ns['LIGHT']
atlas, palette, material, export, OUT = _ns['atlas'], _ns['palette'], _ns['material'], _ns['export'], _ns['OUT']
from mathutils import Matrix, Vector  # noqa: E402

# The C#'s numbers (KnightStablesBuilder, KnightStablesTackGroom)
ROOF_Y, EAVE_Y, CAT_X1, EAST_X1 = 7.0, 4.1, 36.0, 40.0
BOARD_X, BOARD_Y = CAT_X1 + 1.9, ROOF_Y + 0.2
W, D = 2.0, 1.6
POLE = 6.6
SLOPE = (ROOF_Y - EAVE_Y) / (EAST_X1 - CAT_X1)          # 0.725: the east roof falls this much per metre east


def roof(lx):
    """The roof's height under the table's local x, from the top (z 0)."""
    return (ROOF_Y - (BOARD_X + lx - CAT_X1) * SLOPE) - BOARD_Y


def groom_table():
    P = Parts(23)
    rnd = P.rnd
    # the top: five planks along x, a little uneven (a few mm), their ends not quite in line
    n, gap = 5, 0.022
    pw = (D - gap * (n - 1)) / n
    for i in range(n):
        y0 = -D / 2 + i * (pw + gap)
        dz = float(rnd.uniform(-0.004, 0.003))
        x0, x1 = -W / 2 + float(rnd.uniform(-0.03, 0.02)), W / 2 + float(rnd.uniform(-0.02, 0.03))
        tilt = Matrix.Rotation(float(rnd.uniform(-0.006, 0.006)), 4, 'X')
        P.box(LIGHT, (x0, y0, -0.065 + dz), (x1, y0 + pw, dz), along='x', bevel=0.012, segs=2,
              rot=tilt, pivot=Vector(((x0 + x1) / 2, y0 + pw / 2, -0.03)))
        for lx in (-0.86, 0.86):                                         # nails into the ledgers
            for f in (0.3, 0.7):
                P.cyl(IRON, Vector((lx + float(rnd.uniform(-0.02, 0.02)), y0 + pw * f, dz + 0.002)), 0.011, 0.008, segs=6)
    # two ledgers under the planks, across (along y), over the legs
    for lx in (-0.86, 0.86):
        P.box(DARK, (lx - 0.06, -D / 2 + 0.02, -0.2), (lx + 0.06, D / 2 - 0.02, -0.065), along='y', bevel=0.015)
    # four legs, 0.11 square, just outside the ledgers' ends, down to the sills on the roof
    legs = [(lx, ly) for lx in (-0.86, 0.86) for ly in (-D / 2 + 0.1, D / 2 - 0.1)]
    sill_t = 0.1
    for lx, ly in legs:
        bottom = roof(lx) + sill_t * 0.9
        P.box(DARK, (lx - 0.055, ly - 0.055, bottom), (lx + 0.055, ly + 0.055, -0.07), along='z', bevel=0.014)
        # an iron corner plate where the leg meets the ledger, two bolts
        P.box(IRON, (lx - 0.07, ly - 0.075, -0.19), (lx + 0.07, ly - 0.06, -0.08) if ly < 0 else (lx + 0.07, ly + 0.075, -0.08),
              along='x', bevel=0.003, segs=1)
        for bz in (-0.165, -0.105):
            P.cyl(IRON, Vector((lx, ly + (-0.08 if ly < 0 else 0.08), bz)), 0.014, 0.014, axis='y', segs=6)
    # the sills: one under each long side, lying on the roof (36 degrees), the legs' feet on them
    ang = math.atan(SLOPE)
    for ly in (-D / 2 + 0.1, D / 2 - 0.1):
        xa, xb = -1.02, 1.02
        za, zb = roof(xa), roof(xb)
        mid = Vector(((xa + xb) / 2, ly, (za + zb) / 2 + sill_t / 2))
        ln = math.hypot(xb - xa, zb - za)
        rot = Matrix.Rotation(ang, 4, 'Y')                             # turned down toward +x as the roof falls
        P.box(DARK, (mid.x - ln / 2, ly - 0.07, mid.z - sill_t / 2), (mid.x + ln / 2, ly + 0.07, mid.z + sill_t / 2),
              along='x', bevel=0.015, rot=rot, pivot=mid)
        # a cleat nailed into the roof below each sill's low end (it would slide otherwise)
        cx = xb - 0.05
        P.box(IRON, (cx - 0.04, ly - 0.05, roof(cx) - 0.02), (cx + 0.04, ly + 0.05, roof(cx) + 0.1), along='z', bevel=0.004, segs=1)
    # the tall (east) side: a rail halfway down and a brace each long side, so the table stands square
    hx = 0.86
    rail_z = (roof(hx) + -0.2) / 2
    for ly in (-D / 2 + 0.1, D / 2 - 0.1):
        side = -1 if ly < 0 else 1
        y = ly + side * 0.085
        P.box(DARK, (-0.86, y - 0.03, rail_z - 0.05), (0.86, y + 0.03, rail_z + 0.05), along='x', bevel=0.01)
        a = Vector((-0.8, y, -0.22))
        b = Vector((0.8, y, roof(0.8) + 0.25))
        d = b - a
        mid = (a + b) / 2
        rot = Matrix.Rotation(math.atan2(-d.z, d.x), 4, 'Y')
        P.box(DARK, (mid.x - d.length / 2, y - 0.025, mid.z - 0.04), (mid.x + d.length / 2, y + 0.025, mid.z + 0.04),
              along='x', bevel=0.01, rot=rot, pivot=mid)
    # a cross rail between the tall legs (game z), under the rail
    P.box(DARK, (hx - 0.045, -D / 2 + 0.1, rail_z - 0.25), (hx + 0.045, D / 2 - 0.1, rail_z - 0.17), along='y', bevel=0.01)
    return P.object('Z3_A23_groom_table')


SHAFT = 6.0      # the shaft model's length; the C# stretches it (0.6 - 1.2) so its butt stays behind the back hand
NECK = (0.0, -0.034, 0.17)   # game frame of the hook head: where the shaft's front end meets it (the knuckle)


def groom_long_pole():
    """The shaft alone: origin its front end (in the hook head's knuckle), along game +z (Blender +y) SHAFT long, round
    about its own axis; an iron ferrule at the front, a leather grip wrap toward the butt, an iron butt cap."""
    P = Parts(24)
    P.rod(LIGHT, Vector((0, 0.02, 0)), Vector((0, SHAFT, 0)), 0.042, 12)                 # the ash shaft
    P.rod(IRON, Vector((0, 0, 0)), Vector((0, 0.22, 0)), 0.052, 12)                      # the ferrule
    for y in (0.22, 0.25):
        P.rod(IRON, Vector((0, y, 0)), Vector((0, y + 0.015, 0)), 0.058, 12)             # its two rings
    P.rod(DARK, Vector((0, SHAFT - 1.7, 0)), Vector((0, SHAFT - 0.3, 0)), 0.047, 12)     # the leather grip wrap
    P.rod(IRON, Vector((0, SHAFT - 0.07, 0)), Vector((0, SHAFT + 0.01, 0)), 0.05, 12)    # the butt cap
    return P.object('Z3_A24_groom_long_pole')


def groom_pole_hook():
    """The hook head, upright whatever the shaft's slope (it turns only about up): origin the crook - the inside top of
    a U that opens downward (7 cm wide inside), so it hangs over a harness's top lip and lifts it from above. Its +y
    (the C# root's +z) points toward the groom: the tine down on the far side (behind the lip, against the wall), a neck
    back toward the groom to the knuckle (NECK) where the shaft goes in."""
    P = Parts(25)
    rc, r = 0.05, 0.016
    cz = r - rc                                                                           # -0.034: the U's centre
    pts = [Vector((0, rc * math.cos(t), cz + rc * math.sin(t))) for t in [math.pi * i / 8 for i in range(9)]]
    for p, q in zip(pts, pts[1:]):                                                        # over the top, groom side to wall side
        P.rod(IRON, p, q, r, 8)
    tine1 = pts[-1] + Vector((0, 0.004, -0.11))
    P.rod(IRON, pts[-1], tine1, r, 8)                                                     # the tine, down behind the lip
    P.diamond(IRON, tine1 + Vector((0, 0, -0.012)), 0.022, 0.04)
    knuckle = Vector((0, NECK[2], NECK[1]))
    P.rod(IRON, pts[0], knuckle, r + 0.005, 8)                                            # the neck
    bm = __import__('bmesh').new()
    __import__('bmesh').ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.058)
    __import__('bmesh').ops.translate(bm, verts=list(bm.verts), vec=knuckle)
    P.add(bm, IRON)                                                                       # the knuckle the shaft turns in
    return P.object('Z3_A25_groom_pole_hook')


def main():
    wood, _straw, iron = palette()
    for i, fn in enumerate((groom_table, groom_long_pole, groom_pole_hook)):
        ob = fn()
        name = ob.name
        folder = os.path.join(OUT, name)
        os.makedirs(folder, exist_ok=True)
        png = os.path.join(folder, name + '_BaseColor.png')
        atlas(png, name, wood, iron, 70 + i)
        ob.data.materials.append(material(name, png))
        export(ob, name)


main()
