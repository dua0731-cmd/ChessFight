"""Z2_A13 safety net, made by hand in Blender (R1080 12-13, the user "남은 모델링 작업 이어가": the crossbar bridge's two
safety nets were the grey box - a grey floor with painted lines).

One side's net as the builder makes it (FlagDrillYardBuilder, the safety nets): 3.5 m under the bridge deck (SafetyY 7),
36 m long (x -18 .. 18) and 4 m out from the bridge (NetOut). A hemp net in 0.3 m squares with a thick border rope; it
runs on under the split walls (their rails stand on it), so it is the same both ways round and needs no turn. The rope's
top is at the deck's top (the origin), so a runner who lands on it stands on the rope; through its squares the yard 7 m
below shows (FlagDrillYardDressing.Z2 stops drawing the builder's grey deck and its painted lines - the deck's collider
stays).

Origin: the net's middle at the deck's top (game: x 0, y 7, z the net's middle). Front toward -y (no matter: symmetric).

  blender -b --factory-startup --python make_Z2_A13_safety_net.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_rope as R  # noqa: E402

NAME = 'Z2_A13_safety_net'
L, D = 36.0, 4.0
MESH = 0.3
r = 0.018
EDGE = 0.035


def main():
    opt = C.args()
    C.reset()
    k = R.kit(HERE, NAME)
    p = C.Parts()
    z = -r - 0.002
    ny = int(round(D / MESH))
    for j in range(1, ny):
        y = -D / 2 + j * MESH
        R.rope(p, k['hemp'], (-L / 2, y, z), (L / 2, y, z), r, seg=6)
    nx = int(round(L / MESH))
    for i in range(1, nx):
        x = -L / 2 + i * MESH
        R.rope(p, k['hemp'], (x, -D / 2, z - 0.004), (x, D / 2, z - 0.004), r, seg=6)
    # the border rope round it, a little lower so the net's squares lie on it
    ze = -EDGE - 0.004
    for (a, b) in (((-L / 2, -D / 2), (L / 2, -D / 2)), ((-L / 2, D / 2), (L / 2, D / 2)),
                   ((-L / 2, -D / 2), (-L / 2, D / 2)), ((L / 2, -D / 2), (L / 2, D / 2))):
        R.rope(p, k['knot'], (a[0], a[1], ze), (b[0], b[1], ze), EDGE, seg=8)
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.25, -1.0, 0.9))


main()
