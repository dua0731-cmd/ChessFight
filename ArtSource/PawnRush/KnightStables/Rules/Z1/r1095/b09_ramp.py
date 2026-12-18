"""R1095 B09: the ramp down from the hay door (KnightStablesBuilder.LoftRamp). The deck stays the grey box's blue (the
way-down colour); this dresses its two rails ('KS loft ramp rail', SlopeBetween 0.2 wide, 1 m over the deck's line)
as timber railings - posts every 2 m, a hand rail, a middle rail, a foot rail - and its three posts ('KS loft ramp
post', 0.4 x h x 2.4) as trestles - two posts, a cap, a sill, crossed braces - KSX_2. Two assets in the section's frame.

    blender -b --factory-startup --python b09_ramp.py [-- --export 1 --preview 1]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

C, P = K.C, K.PROUD
W = 'z1_simple_wood'


def deck(x):
    return C.LoftY * (x - C.RampFootX) / (C.RampTopX - C.RampFootX)


def rails():
    M = K.Mesh('Z1_B09a_ramp_rails', seed=1091)
    run = C.RampTopX - C.RampFootX
    ang = math.atan2(C.LoftY, abs(run))
    for z in (C.DoorZ0 - .1, C.DoorZ1 + .1):
        frm, to = (C.RampTopX, C.LoftY, z), (C.RampFootX, 0.0, z)
        # Rails along the slope, inside the grey-box rail's 0.2 x 1.0 (their heights along its normal).
        for lo, hi, wdt in ((.0, .2, .2), (.45, .57, .14), (.88, 1.0, .22)):
            M.slope_box(W, frm, to, wdt + 2 * P, -lo, hi, bevel=.015, proud=0)
        n = int(abs(run) / 2.0)
        for i in range(n + 1):
            x = C.RampTopX + (C.RampFootX - C.RampTopX) * i / n
            x = min(max(x, C.RampTopX + .1), C.RampFootX - .1)
            M.cbox(W, x - .07, x + .07, deck(x) - .02, deck(x) + 1.0 / math.cos(ang) - .02, z - .1 - P, z + .1 + P, bevel=.02)
    return ('Z1_B09a_ramp_rails', M.finish(), [Matrix()])


def trestles():
    M = K.Mesh('Z1_B09b_ramp_trestles', seed=1092)
    zm = (C.DoorZ0 + C.DoorZ1) * .5
    for x in (-26.0, -20.0, -15.0):                 # KnightStablesBuilder.LoftRamp
        h = max(.1, deck(x) - 1.0)
        z0, z1 = zm - 1.2, zm + 1.2
        if h < .6:                                  # near the foot: a sleeper block
            M.cbox(W, x - .2, x + .2, 0, h, z0, z1, bevel=.02, proud=P)
            continue
        for zc in (z0 + .16, z1 - .16):
            M.cbox(W, x - .2, x + .2, 0, h, zc - .16, zc + .16, bevel=.03, proud=P)
        M.cbox(W, x - .2, x + .2, h - .28, h, z0, z1, bevel=.03, proud=P)
        M.cbox(W, x - .2, x + .2, 0, .22, z0, z1, bevel=.03, proud=P)
        M.cbox(W, x - .2, x + .2, h * .5 - .07, h * .5 + .07, z0, z1, bevel=.02, proud=P)
        for a, b in (((x, .22, z0 + .3), (x, h - .28, z1 - .3)), ((x, .22, z1 - .3), (x, h - .28, z0 + .3))):
            A, B = K.v(*a), K.v(*b)
            d = (B - A).normalized()
            east = Vector((1, 0, 0))
            M.obox(W, (A + B) * .5, (east, d.cross(east).normalized(), d), (.4 + 2 * P, .12, (B - A).length), bevel=.015, ulong=2)
    return ('Z1_B09b_ramp_trestles', M.finish(), [Matrix()])


# ---------------------------------------------------------------- R1072 12-17: the deck as a water chute

# The user (12-17, a picture of the blue deck): "파란색 미끄럼틀을 모델로 교체 해주고 여기는 물을 흘려 보낼 거야" - the
# deck becomes a wooden flume that water runs down (KnightStablesFlume.cs solves it as shallow water). Its sizes are the
# water's: keep them equal to KS_FlumeCommon.hlsl and KnightStablesFlume.cs.
#   the channel  between B09a's foot rails' inner faces, z DoorZ0 + 0.015 .. DoorZ1 - 0.015 (2.97 m), the deck's top
#                PROUD over the grey box's line;
#   the boards   15 along the slope, 0.2 m apart from z DoorZ0, each in 4 m lengths, board k's joints at
#                (1.37 k mod 4) + 4 j m from the top (s, along the slope);
#   the inlet    a slot across the deck at s 1.55 - 1.67 (iron lips): the water wells up out of it from a header box
#                under the deck, fed by a pipe from the ground;
#   the grate    iron bars along the flow at s L - 1.9 .. L - 1.1 over a dark catch pit: the water falls through it.
SLOT = (1.55, 1.67)
GRATE = (1.9, 1.1)                                  # metres before the foot
BOARD, BOARDS, JOINT, STAGGER = .2, 15, 4.0, 1.37


def chute_frame():
    """The ramp's frame: s down the slope from the top edge, n out of the deck, both in the C# x-y plane."""
    run, rise = C.RampFootX - C.RampTopX, -C.LoftY
    L = math.hypot(run, rise)
    d = (run / L, rise / L)
    n = (-d[1], d[0])                              # out of the deck: (sin, cos) of the slope
    return L, d, n


def flume():
    M = K.Mesh('Z1_B09c_ramp_flume', seed=1093, chunk=0)       # floor pieces: no chunky timber (r1095_common.CHUNK)
    L, d, n = chute_frame()
    D, N, Z = Vector((d[0], 0, d[1])), Vector((n[0], 0, n[1])), Vector((0, 1, 0))
    planks, timber, iron = 'z1_simple_wood_in', W, 'z1_simple_iron'

    def at(s, h, z):
        return K.v(C.RampTopX + s * d[0] + h * n[0], C.LoftY + s * d[1] + h * n[1], z)

    def piece(kind, s0, s1, h0, h1, z0, z1, bevel=.006):
        M.obox(kind, at((s0 + s1) * .5, (h0 + h1) * .5, (z0 + z1) * .5), (D, Z, N), (s1 - s0, z1 - z0, h1 - h0),
               bevel=bevel, ulong=0)

    top = P                                         # the deck's top over the grey box's line
    zin0, zin1 = C.DoorZ0 + P, C.DoorZ1 - P         # the channel between the foot rails
    g0, g1 = L - GRATE[0], L - GRATE[1]
    cuts = [SLOT, (g0, g1)]

    # 1. the deck boards, cut round the slot and the grate
    for k in range(BOARDS):
        z0, z1 = C.DoorZ0 + k * BOARD + .0025, C.DoorZ0 + (k + 1) * BOARD - .0025
        off = (k * STAGGER) % JOINT
        ends = sorted({0.0, L} | {off + JOINT * j for j in range(-1, 7) if 0 < off + JOINT * j < L}
                      | {c for cut in cuts for c in cut})
        for a, b in zip(ends, ends[1:]):
            if any(a >= c0 - 1e-6 and b <= c1 + 1e-6 for c0, c1 in cuts) or b - a < .02:
                continue
            piece(planks, a + .002, b - .002, top - .04, top, z0, z1, bevel=.005)

    # 2. the slab's sides: three boards a side (the foot rails stand on them), iron straps every 2.5 m
    for z0, z1, out in ((C.DoorZ0 - P - .045, C.DoorZ0 - P, -1), (C.DoorZ1 + P, C.DoorZ1 + P + .045, 1)):
        for i in range(3):
            h1 = -i * (1.0 + P) / 3 - .003
            piece(timber, .05, L - .02, h1 - (1.0 + P) / 3 + .006, h1, z0, z1, bevel=.008)
        face = z1 if out > 0 else z0
        s = 1.25
        while s < L - .5:
            piece(iron, s - .035, s + .035, -1.0 - P, -.02, face - .001 if out > 0 else face - .006,
                  face + .006 if out > 0 else face + .001, bevel=.003)
            s += 2.5
    # 3. the underside: boards along the slope
    for i in range(6):
        z0 = C.DoorZ0 - P - .045 + i * (3.0 + 2 * P + .09) / 6
        piece(timber, .05, L - .3, -1.0 - P - .045, -1.0 - P, z0 + .003, z0 + (3.0 + 2 * P + .09) / 6 - .003, bevel=.006)

    # 4. the inlet: iron lips either side of a dark slot, the header box under the deck, its pipe to the ground
    piece(iron, SLOT[0] - .05, SLOT[0], top - .05, top + .002, zin0, zin1, bevel=.004)
    piece(iron, SLOT[1], SLOT[1] + .05, top - .05, top + .002, zin0, zin1, bevel=.004)
    piece(iron, SLOT[0], SLOT[1], top - .11, top - .09, zin0, zin1, bevel=.0)
    box0, box1 = .7, 2.6
    piece(timber, box0, box1, -1.0 - P - .75, -1.0 - P - .045, C.DoorZ0 + .1, C.DoorZ1 - .1, bevel=.02)
    for s in (box0 + .15, (box0 + box1) * .5, box1 - .15):
        piece(iron, s - .04, s + .04, -1.0 - P - .765, -1.0 - P - .03, C.DoorZ0 + .085, C.DoorZ1 - .085, bevel=.004)
    pipe_s, pipe_z = 1.25, C.DoorZ0 + .45
    p_top = at(pipe_s, -1.0 - P - .75, pipe_z)
    p_bot = Vector((p_top.x, p_top.y, 0.0))
    M.cyl_b(iron, p_top, p_bot, .07, segs=12)
    for zc, r, t in ((p_top.z - .03, .11, .04), (2.0, .1, .04), (.03, .12, .06)):
        M.cyl_b(iron, Vector((p_top.x, p_top.y, zc - t * .5)), Vector((p_top.x, p_top.y, zc + t * .5)), r, segs=12)
    M.cbox('z1_simple_stone', p_top.x - .3, p_top.x + .3, -.02, .1, pipe_z - .3, pipe_z + .3, bevel=.02)

    # 5. the grate: an angle iron frame, bars along the flow 5 cm apart over a dark pit inside the slab
    piece(iron, g0 - .06, g0, top - .05, top + .002, zin0, zin1, bevel=.004)
    piece(iron, g1, g1 + .06, top - .05, top + .002, zin0, zin1, bevel=.004)
    piece(iron, (g0 + g1) * .5 - .015, (g0 + g1) * .5 + .015, top - .06, top - .02, zin0, zin1, bevel=.0)
    nbar = int((zin1 - zin0 - .03) / .05)
    for i in range(nbar + 1):
        zc = zin0 + .015 + (zin1 - zin0 - .03) * i / nbar
        piece(iron, g0, g1, top - .05, top - .002, zc - .011, zc + .011, bevel=.0)
    piece(iron, g0 - .06, g1 + .06, -.46, -.43, zin0, zin1, bevel=.0)
    for s0, s1 in ((g0 - .06, g0 - .04), (g1 + .04, g1 + .06)):
        piece(iron, s0, s1, -.45, top - .05, zin0, zin1, bevel=.0)
    for z0, z1 in ((zin0, zin0 + .02), (zin1 - .02, zin1)):
        piece(iron, g0 - .06, g1 + .06, -.45, top - .05, z0, z1, bevel=.0)
    return ('Z1_B09c_ramp_flume', M.finish(), [Matrix()])


def build():
    part = K.opts().get('part')                     # --part flume: only Z1_B09c (the rails' and trestles' FBX untouched)
    out = [rails(), trestles(), flume()] if not part else [flume()] if part == 'flume' else [rails(), trestles()]
    return out


if __name__ == '__main__':
    import r1095_build
    if K.opts().get('part') == 'flume':              # only its four textures (some others' sources are not on every PC)
        _all = K.make_textures
        K.make_textures = lambda names=None: _all(['z1_r1095_timber', 'z1_r1095_planks', 'z1_simple_iron', 'z1_simple_stone'])
    r1095_build.run([build])
