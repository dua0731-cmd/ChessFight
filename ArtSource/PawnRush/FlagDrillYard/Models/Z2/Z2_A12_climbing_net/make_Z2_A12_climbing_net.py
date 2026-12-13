"""Z2_A12 climbing net, made by hand in Blender (R1080 12-13, the user "남은 모델링 작업 이어가": the net tower's two nets were
the grey box - an orange board with painted lines).

One net face of the tower as the builder makes it (FlagDrillYardBuilder.NetFace): 8 m wide (NetZ0 95 .. NetZ1 103) and
4.2 m high (net 1 from the yard 0 -> 4.2, net 2 from the lower landing 4.2 -> 8.4). A hemp net hung on a wall of dark
boards: its rows where the builder paints them and where the climbers' fists close (0.5 + 0.6 k over the net's foot,
fdy_clips_z2 NET_ROW0 / NET_ROW), uprights every 0.6 m, a knot at each crossing, the two thick column ropes between the
three squads' columns (NetCols 3), a timber sill at the foot and the top beam (iron rings where the uprights are tied).

Origin: the net face's foot at its middle (game: x = the face, y = its foot, z = 99). Front toward -y: the rope's
middle 0.065 in front of the origin (the builder's mesh at x + 0.065, the climbers' fists there), the boards 0 .. +0.04
behind it, the top beam as the builder's (x - 0.1, top + 0.1, 0.3 x 0.2). FlagDrillYardDressing.Z2 places it at yaw 90
(front east) and stops drawing the builder's board, its painted lines, column ropes and top beam - the climbed box and
its collider stay.

  blender -b --factory-startup --python make_Z2_A12_climbing_net.py -- [--render 1]
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import z2_make_common as C  # noqa: E402
import z2_rope as R  # noqa: E402

NAME = 'Z2_A12_climbing_net'
W, H = 8.0, 4.2
ROW0, ROW = 0.5, 0.6            # the builder's mesh rows over the net's foot
UP = 0.6                        # uprights
FRONT = -0.065                  # the rope's middle (front is -y)
COLS = 3


def main():
    opt = C.args()
    C.reset()
    k = R.kit(HERE, NAME)
    p = C.Parts()
    # the board wall behind the net: vertical boards 0.25 wide, every other one a shade off by its grain's offset
    n = int(round(W / 0.25))
    for i in range(n):
        x = -W / 2 + (i + 0.5) * 0.25
        p.box(k['board'], (x, 0.02 - (0.004 if i % 2 else 0.0), H / 2), (0.24, 0.04, H), bevel=0.008, uv_scale=0.5)
    # battens across the boards (behind the rope) at the foot, the middle and the top
    for z in (0.3, H / 2, H - 0.3):
        p.box(k['board'], (0.0, -0.005, z), (W, 0.03, 0.12), bevel=0.01)
    # the sill at the foot and the top beam (as the builder's picture: x - 0.1, top + 0.1, 0.3 x 0.2, 0.2 longer each side)
    p.box(k['wood'], (0.0, -0.04, 0.07), (W + 0.2, 0.12, 0.14), bevel=0.02)
    p.box(k['wood'], (0.0, 0.10, H + 0.10), (W + 0.4, 0.30, 0.20), bevel=0.025)
    # side posts the net is laced to
    for sx in (-1, 1):
        p.box(k['wood'], (sx * (W / 2 + 0.05), -0.03, H / 2), (0.12, 0.14, H), bevel=0.02)
    # the hemp: rows (held), uprights, knots
    rows = []
    z = ROW0
    while z < H - 0.05:
        rows.append(z)
        z += ROW
    ups = [-W / 2 + 0.4 + UP * j for j in range(int((W - 0.8) / UP) + 1)]
    for z in rows:
        R.rope(p, k['hemp'], (-W / 2 + 0.05, FRONT, z), (W / 2 - 0.05, FRONT, z), 0.022)
    for x in ups:
        R.rope(p, k['hemp'], (x, FRONT + 0.012, 0.14), (x, FRONT + 0.012, H), 0.018)
        p.ring(k['iron'], (x, -0.06), 0.03, 0.045, H - 0.02, H + 0.02, seg=10)    # the ring it is tied to under the beam
        for z in rows:
            R.knot(p, k['knot'], (x, FRONT + 0.004, z), 0.034)
    # each row's end lashed round a side post
    for z in rows:
        for sx in (-1, 1):
            R.knot(p, k['knot'], (sx * (W / 2 - 0.02), FRONT + 0.01, z), 0.04, squash=(1.2, 0.9, 0.8))
    # the column ropes between the squads' columns, thicker, a little proud of the net
    for c in range(1, COLS):
        x = -W / 2 + c * W / COLS
        R.rope(p, k['hemp'], (x, FRONT - 0.035, 0.14), (x, FRONT - 0.035, H + 0.02), 0.045, seg=10)
        for z in rows:
            R.knot(p, k['knot'], (x, FRONT - 0.03, z), 0.06, squash=(1.0, 0.8, 1.2))
    ob = p.build(NAME)
    C.finish(ob, HERE, NAME, opt, view=(0.55, -1.0, 0.3))


main()
