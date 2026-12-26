"""The entry yard's cross walls (R1120, 2026-12-26): the user's pink lines on a screenshot, "분홍색으로 칠해진 부분 벽으로 막아주고" -
from the sled hill's north corners to the cut's two walls, so that nobody runs past the hill to the empty strip by the pond.

    blender -b --factory-startup --python ip_yard_walls.py [-- stills] [-- export]

Covers the builder's "IP yard wall (west)", "IP yard wall (east)" and "IP yard wall pier (...)" (RoyalIcePondBuilder.EntryYard);
their colliders stay. In the builder's frame (ip_kit: Blender (x, y, z) = builder (x, z, y)): x +-4.5 .. 18 at z 17.5 .. 18 (the
hill deck's north face), from the yard's floor 4.4 up to 7.1 - a jump is 0.87 m and the wall is not held, yet the pond shows over
it - with one gold-ball pier in the middle (x +-10.85 .. 11.65). The stones are the entry's own (ip_walls), faces 5 cm proud,
plinth and coping 8 - 10 cm, both ends run into the hill's skirt and the cut's wall.
"""
import os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import ip_walls as w   # noqa: E402
import ip_parts as p   # noqa: E402
import bpy   # noqa: E402
from mathutils import Vector   # noqa: E402

BANK, TOP, COPE, PLINTH = 4.4, 7.1, 6.8, 4.85
Y0, Y1 = 17.5, 18.0
X0, X1 = 4.44, 18.04
PX0, PX1 = 10.9, 11.6
COL = "ip yard walls"
OUT = os.path.join(HERE, "stills", "yard_walls")
BLEND = os.path.join(HERE, "ip_yard_walls.blend")
p.DEFAULT = COL


def wall(s):
    tag = "west" if s < 0 else "east"
    rng = random.Random(261 + s)
    st = w.Stones()
    parts = []
    for i, (a, b) in enumerate(((X0, PX0 + .02), (PX1 - .02, X1))):
        x0, x1 = sorted((s * a, s * b))
        for p0, p1 in (((x0, Y0), (x1, Y0)), ((x1, Y1), (x0, Y1))):
            st.course_run(w.frame(p0, p1), 0.0, x1 - x0, BANK - .02, PLINTH, rng, 1.6, 2.6, yf=-.1)
            st.slab(w.frame(p0, p1), 0.0, x1 - x0, BANK - .02, PLINTH, -.1 + w.RECESS, .1)
            w.tiled_face(st, p0, p1, PLINTH, COPE, rng, u0=.7 * i + (1.1 if p0[1] > Y0 else 0.0))
        p.coping(st, (x0, Y0), (x1, Y0), COPE, TOP, .08, .5, rng)
        parts.append(p.snow("ip yard wall %s snow %d" % (tag, i), (x0, (Y0 + Y1) * .5), (x1, (Y0 + Y1) * .5), .66, TOP, .34,
                            271 + s + 5 * i, droop=.18, over=.16, taper=(False, False), flush=True))
    parts.insert(0, st.obj("ip yard wall %s" % tag, p.collection(COL), bev=w.TBEV))
    x0, x1 = sorted((s * PX0, s * PX1))
    parts += p.pier("ip yard wall pier %s" % tag, x0, x1, 17.4, 18.1, BANK - .02, 7.55, 281 + s, v0=PLINTH)
    # snow blown against both feet, piled into the hill's and the cut wall's corners
    parts.append(p.drift("ip yard wall %s drift" % tag, [((s * 18.0, Y0, BANK), (s * 4.5, Y0, BANK), (0, -1), (1.6, 1.6)),
                                                         ((s * 18.0, Y1, BANK), (s * 4.5, Y1, BANK), (0, 1), (1.6, 0))], .75, .24, 291 + s))
    return parts


def stills():
    os.makedirs(OUT, exist_ok=True)
    c = p.collection("ip context")
    p.box("ctx yard", -18, 18, 0, 22, BANK - 1, BANK, slot="stone", bev=0, col=c)
    p.box("ctx hill", -4.5, 4.5, 12, 18, BANK, 6.6, slot="wood", bev=0, col=c)
    k.preview_materials()
    sc, cam = k.still_setup(1200, 700, 35)
    k.neutral_light(sc)
    for name, eye, target, lens in (("from_the_yard", (-6.0, 4.0, 7.2), (-11.5, 18.0, 5.6), 24), ("close", (-9.0, 13.0, 6.6), (-12.0, 17.6, 6.2), 30),
                                    ("over_it", (13.0, 9.0, 11.0), (9.0, 18.0, 5.5), 24)):
        cam.data.lens = lens
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT, name + ".png")
        bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    parts = wall(-1) + wall(1)
    print("IP_YARD_WALLS", len(parts), "objects", k.tris(parts), "tris")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "export" in args:
        print("IP_EXPORT", k.export(COL, "ip_yard_walls", "Entry", lod=False))
    if "stills" in args:
        stills()


if __name__ == "__main__":
    main()
