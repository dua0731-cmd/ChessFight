"""K1 parts the Tripo cooks work (R1097, the 12-15 rework; rk_k3_cook_roles.py has the cooks' side).

The user, on the first cooks: "아직 기물마다 어색한 동작이 많고 ..." - the scrubber worked a crank that did not turn and
the pump hand pulled at nothing. Here:

  rk_k1_crank_wheel / rk_k1_crank_stand - the scullery's crank stand ("RK crank stand (wheel, gears, frame, shaft)" in
      rk_k1_scullery.fbx and its LOD1) split in two: the wheel with the gear behind it on its axle, which the dressing
      turns with the drums (RoyalKitchenDressing.Cooks.cs CrankWheel: WHEEL_PER_DRUM degrees for each of theirs), and the
      rest, which stands. The scullery's own copy of the stand is switched off in Unity. Both in the kitchen's frame.
      (The kitchen zones' .blend files are not on this PC, so the split is made from the exported FBXs.)
  rk_k1_pump_drum - a rope drum on the pump's axle, carried out east past the kerb, in the pump handle's frame (it hangs
      on "RK pump handle" and turns with it: the handle rising 64.7 degrees winds 1.41 m of rope);
  rk_k1_pump_post - the oak post holding the axle's east end, the rope hanging off the drum's south side to the floor and
      its coil, in the kitchen's frame. The pump cook hauls on this rope (rk_k3_cook_roles.pump).

    blender -b --factory-startup --python rk_k1_cook_devices.py
"""
import math
import os
import re
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k            # noqa: E402
import rk_k3_common as k3      # noqa: E402
import rk_k3_cook_roles as cr  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "Resources", "RoyalKitchen", "Models", "K1")
STAND = "RK crank stand (wheel, gears, frame, shaft)"
WHEEL_NAME = "RK crank wheel and its gear"
REST_NAME = "RK crank stand (frame, shaft, chain)"
C = Vector((cr.WHEEL_C[0], cr.WHEEL_C[2], cr.WHEEL_C[1]))   # the wheel's axle at the rim, Blender


def turning(p):
    """Does a face (its middle, Blender) belong to what the wheel's axle turns: the wheel, its hub, the gear behind?"""
    r = math.hypot(p.y - C.y, p.z - C.z)
    return (-25.88 <= p.x <= -25.3 and r < 1.68) or (-26.45 <= p.x <= -26.21 and r < 1.25)


def import_stand(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    stand = next(o for o in new if o.type == "MESH" and o.name.startswith(STAND))
    bpy.context.view_layer.update()
    stand.data.transform(stand.matrix_world)
    stand.parent = None
    stand.matrix_world = Matrix.Identity(4)
    for o in new:
        if o is not stand:
            bpy.data.objects.remove(o)
    for i, m in enumerate(stand.data.materials):   # back to the kit's slots ("RK | iron.001" -> "RK | iron")
        stand.data.materials[i] = k.slot(re.sub(r"\.\d{3}$", "", m.name))
    return stand


def keep_faces(ob, want):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    gone = [f for f in bm.faces if turning(f.calc_center_median()) != want]
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    bm.to_mesh(ob.data)
    bm.free()
    return len(ob.data.polygons)


def split_crank():
    cols = {}
    for suffix, path in (("", os.path.join(MODELS, "rk_k1_scullery.fbx")),
                         ("_LOD1", os.path.join(MODELS, "LOD", "rk_k1_scullery_LOD1.fbx"))):
        stand = import_stand(path)
        wheel = stand.copy()
        wheel.data = stand.data.copy()
        bpy.context.scene.collection.objects.link(wheel)
        nw, ns = keep_faces(wheel, True), keep_faces(stand, False)
        wheel.name, stand.name = WHEEL_NAME + suffix, REST_NAME + suffix
        print("[k1 cook devices] crank%s: wheel %d tris, stand %d tris" % (suffix or " LOD0", nw, ns))
        for ob, model in ((wheel, "rk_k1_crank_wheel"), (stand, "rk_k1_crank_stand")):
            if suffix:
                ob.hide_render = ob.hide_viewport = True
                continue
            col = bpy.data.collections.new("export " + model)
            bpy.context.scene.collection.children.link(col)
            bpy.context.scene.collection.objects.unlink(ob) if ob.name in bpy.context.scene.collection.objects else None
            for c in list(ob.users_collection):
                c.objects.unlink(ob)
            col.objects.link(ob)
            cols[model] = col.name
    for model, col in cols.items():
        for p in k.export(col, model, "K1", pivot=None, lod=True):
            print("[k1 cook devices]", model, "->", p)


# ------------------------------------------------------------------ the pump's rope drum and its post

AX_Y, AX_Z = cr.PUMP_PIVOT[2], cr.PUMP_PIVOT[1]   # the pump axle (Blender y, z)
DRUM_X0, DRUM_X1 = cr.DRUM_X - .4, cr.DRUM_X + .4
AXLE_END = -25.55
POST_X = -25.6


def ring_x(bm, x, r, tube, mat, seg=24, n=6):
    """A torus round the x axis at x, radius r, its tube `tube`."""
    prof = [(r + tube * math.cos(2 * math.pi * i / n), tube * math.sin(2 * math.pi * i / n)) for i in range(n + 1)]
    k3.lathe_into(bm, prof, (x, AX_Y, AX_Z), seg, mat, False, False, axis="x")


def drum():
    bm = bmesh.new()
    R = cr.DRUM_R
    k3.tube(bm, (cr.PUMP_PIVOT[0] + .2, AX_Y, AX_Z), (AXLE_END, AX_Y, AX_Z), .17, 12, 1)            # the axle, out east
    k3.lathe_into(bm, [(.17, 0), (R, 0), (R, DRUM_X1 - DRUM_X0), (.17, DRUM_X1 - DRUM_X0)], (DRUM_X0, AX_Y, AX_Z), 28, 0,
                  True, True, axis="x")                                                                # the oak barrel
    for x0 in (DRUM_X0 - .1, DRUM_X1):                                                                 # iron flanges
        k3.lathe_into(bm, [(.17, 0), (R + .22, 0), (R + .22, .1), (.17, .1)], (x0, AX_Y, AX_Z), 28, 1, True, True,
                      axis="x")
        xo = x0 if x0 < DRUM_X0 else x0 + .1
        for j in range(6):
            a = 2 * math.pi * j / 6 + .3
            d = Vector((0, math.cos(a), math.sin(a)))
            k3.tube(bm, Vector((xo + (-.03 if x0 < DRUM_X0 else .03), AX_Y, AX_Z)) + d * .25,
                    Vector((xo + (-.03 if x0 < DRUM_X0 else .03), AX_Y, AX_Z)) + d * (R + .12), .06, 6, 1)
        k3.lathe_into(bm, [(.17, 0), (.38, 0), (.38, .14), (.17, .14)], (xo - (.14 if x0 < DRUM_X0 else 0), AX_Y, AX_Z), 14,
                      1, True, True, axis="x")
    n = 7
    for i in range(n):                                                                                 # the wound rope
        ring_x(bm, DRUM_X0 + .06 + (DRUM_X1 - DRUM_X0 - .12) * i / (n - 1), R + .07, .07, 2)
    for x in (DRUM_X0 + .02, DRUM_X1 - .02):                                                           # iron hoops
        ring_x(bm, x, R + .005, .03, 1, n=4)
    return bm, ["oak", "iron", "twine"]


def post():
    bm = bmesh.new()
    top = AX_Z + .45
    k3.block(bm, (POST_X, AX_Y, .15), (.9, .9, .3), r=.05, seg=1, mat=2)                 # stone plinth
    k3.block(bm, (POST_X, AX_Y, (.3 + top) * .5), (.46, .46, top - .3), r=.04, seg=1, mat=0)
    for z in (1.0, 3.6, 6.0):                                                            # iron straps
        k3.block(bm, (POST_X, AX_Y, z), (.5, .5, .1), r=.015, seg=1, mat=1)
    k3.block(bm, (POST_X - .02, AX_Y, AX_Z), (.62, .62, .55), r=.04, seg=1, mat=1)      # the bearing
    k3.lathe_into(bm, [(0, 0), (.22, 0), (.22, .06), (0, .1)], (POST_X - .33, AX_Y, AX_Z), 12, 1, True, True, axis="x")
    k3.block(bm, (POST_X, AX_Y, top + .06), (.56, .56, .12), r=.03, seg=1, mat=0)        # cap
    # the rope off the drum's south side down to the floor, and its coil
    rx, rz = cr.DRUM_X, AX_Y - cr.DRUM_R - .07
    k3.tube(bm, (rx, rz, AX_Z), (rx, rz, .55), .075, 8, 3)
    k3.tube(bm, (rx, rz, .55), (rx + .15, rz - .45, .2), .075, 8, 3)
    for i, (r, z) in enumerate(((.5, .08), (.36, .08), (.44, .22), (.3, .22))):
        prof = [(r + .075 * math.cos(2 * math.pi * j / 6), .075 * math.sin(2 * math.pi * j / 6)) for j in range(7)]
        k3.lathe_into(bm, prof, (rx + .2, rz - .8, z), 18, 3, False, False)
    return bm, ["oak", "iron", "stone", "twine"]


def pump_parts():
    for model, fn, pivot in (("rk_k1_pump_drum", drum, cr.PUMP_PIVOT), ("rk_k1_pump_post", post, None)):
        col = bpy.data.collections.new("export " + model)
        bpy.context.scene.collection.children.link(col)
        bm, slots = fn()
        ob = k3.obj("RK pump " + ("rope drum" if "drum" in model else "post and rope"), bm, col, slots)
        k3.uvs(ob, salt=len(model))
        print("[k1 cook devices] %s: %d tris" % (model, sum(len(p.vertices) - 2 for p in ob.data.polygons)))
        for p in k.export(col.name, model, "K1", pivot=pivot, lod=False):
            print("[k1 cook devices]", model, "->", p)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    split_crank()
    pump_parts()
