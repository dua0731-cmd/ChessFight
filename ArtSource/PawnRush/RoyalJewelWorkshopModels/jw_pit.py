"""The ground under the claws (R1123, 2026-12-25).

The user, over a picture of it: "집게 뽑기 바닥 분위기 세공실 같은 느낌으로"; and over the sorting tray with cushions, panels and lamps
that this file first made of it: "굳이 이렇게 까지 안해도 전이 더 나아 전에서 조금만 더 느낌을 살리라는 거야". So the ground is the old
one (jw_map.ground_y: one drift of dust in the shade, the same clusters in the same places, bare stone walls) with two small
things: the dust round each cluster keeps a little of its colour, as where stones are ground, and a few stones already cut lie
among the raw ones. No furniture, no lamps.

Pictures only: the builder's collider (JW dust pit 2) is where it was.
Blender axes as in jw_map.py: x east, y north, z up, metres.
"""
import math, random
import bpy
import jw_bins as bins
import jw_kit as k
from jw_kit import Vector

TINT, REACH = .48, 2.2                   # how much of its colour the dust keeps at a cluster's foot, how far out (m)
STONES = 2                               # cut stones by each cluster


def dust(r, ground, feet):
    """The pit's dust, its colour in its corners: plain as ever, a little of the stones' round each cluster (feet: x, y, radius, slot)."""
    nx, ny = math.ceil((r[1] - r[0]) / .4), math.ceil((r[3] - r[2]) / .4)
    vs = [(r[0] + (r[1] - r[0]) * i / nx, r[2] + (r[3] - r[2]) * j / ny) for j in range(ny + 1) for i in range(nx + 1)]
    me = bpy.data.meshes.new("JW pit dust")
    me.from_pydata([(x, y, ground(x, y)) for x, y in vs], [], [(a, a + 1, a + nx + 2, a + nx + 1) for j in range(ny) for i in range(nx) for a in (j * (nx + 1) + i,)])
    tint = []
    for x, y in vs:
        c, lee, left = [0, 0, 0], 1.0, 1.0
        near = sorted((math.hypot(x - fx, y - fy) / s, s, slot) for fx, fy, s, slot in feet)
        for d, s, slot in near[:3]:
            a = TINT * (1 - bins.smooth(.35, REACH, d + .22 * math.sin(x * 2.3 + y * 1.1) * math.sin(y * 2.9 - x * .7))) * left      # its edge wanders
            c = [p + q * a for p, q in zip(c, bins.SAND[slot])]
            left -= a
            lee = min(lee, .70 + .30 * bins.smooth(.35, 1.15, d))
        tint.append([(p + left) * lee for p in c])
    uv, col = me.uv_layers.new(name="UVMap"), me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for lo in me.loops:
        x, y = vs[lo.vertex_index]
        uv.data[lo.index].uv = (x * .60 + y * .14, y * .60 - x * .14)
        col.data[lo.index].color = (*tint[lo.vertex_index], 1)
    me.shade_smooth()
    me.materials.append(k.slot("sand"))
    return me


def cut_stones(b, r, ground, feet):
    """A few stones already cut, lying as they fell in the dust by the raw ones of their colour."""
    rng = random.Random(12)
    laid = []
    for n, (fx, fy, s, slot) in enumerate(feet):
        for i in range(STONES):
            for _ in range(40):
                a, d = rng.uniform(0, 6.283), rng.uniform(1.0, 1.75) * s
                x, y, g = fx + math.cos(a) * d, fy + math.sin(a) * d, rng.uniform(.17, .27)
                if min(x - r[0], r[1] - x, y - r[2], r[3] - y) > .7 and all(math.hypot(x - p, y - q) > .95 * t for p, q, t, _s in feet) and all(math.hypot(x - p, y - q) > .8 for p, q in laid):
                    break
            else:
                continue
            laid.append((x, y))
            lean = Vector((rng.uniform(-.6, .6), rng.uniform(-.6, .6), 1))
            b.gem((x, y, ground(x, y) + g * .30), g, bins.CUT[slot], "step" if (n + i) % 3 == 0 else "round", 8, .85 if (n + i) % 3 == 0 else 1.0, lean, 1.0)
    print("JW pit cut stones", len(laid))


def lay(put, part, r, ground, feet):
    put("yard", "pit dust", dust(r, ground, feet))
    b = part("pit cut stones")
    cut_stones(b, r, ground, feet)
    put("yard", "pit cut stones", b.finish("JW pit cut stones"))
