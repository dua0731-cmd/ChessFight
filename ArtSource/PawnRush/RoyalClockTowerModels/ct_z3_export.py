"""Z3 (ct-upper) to Unity (R1098, 2026-12-14; the user: "끝나면 보고하고 유니티에 조립해 느려지지 않게"; PLAN.md 6).

    blender -b --factory-startup --python ct_z3_export.py [-- <model> ...]

Opens ct_z3_all_lite.blend (ct_lighten.py lite z3) and writes, with ct_kit.export, one FBX per group of graybox pieces
the model covers to Assets/Resources/RoyalClockTower/Models/z3/ (and its far half to .../z3/LOD/). The file is not saved.

Static groups are written in the section's frame (Blender = the builder's coordinates; they hang on Content). The
things a device moves are written in the frame of the builder object they ride, given by the pivot empties the Z3
scripts put exactly on the builder's pivots:
  the great bell's hammer -> "CT great bell's hammer"
  a chime lever (one FBX, the ten are the same mesh) -> "CT chime lever <row> <side>"
  a chime bell (one FBX, the ten are the same mesh, 12-19) -> "CT chime bell <row> <side>" (its pins)
  a louvre slat (one FBX, the seven are the same mesh) -> "CT louvre slat <k>"
  the minute hand and its spade (two FBX: only the spade follows the warning) -> "CT minute hand's arbor"
  a lever's catch (one FBX, the ten are the same mesh) -> each "CT chime lever's catch" picture
RoyalClockTowerDressing.Z3.cs hangs them; its follower shows the catch gold when ChimeHammers paints the builder's.
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402

ZONE = "z3"

WALKED = ["Z3 bell frame west beam (north piece)", "Z3 bell frame west beam (middle piece)",
          "Z3 bell frame west beam (south piece)", "Z3 bell frame south beam (west piece)",
          "Z3 bell frame south beam (east piece)", "Z3 bell frame tie beam (west piece)",
          "Z3 bell frame tie beam (east piece)"]
HAMMER = "Z3 great bell's hammer"
LEVER = "Z3 chime lever 1 west"
SLAT = "Z3 louvre slat 1"
BELL = "Z3 chime bell 1 west"
# `-- z3_top z3_chime_bell`: write only these groups (12-19, the chime bells' yoke; the other FBX stay as they are)
ONLY = set(sys.argv[sys.argv.index("--") + 1:]) if "--" in sys.argv else set()


def meshes_of(col_name):
    return [o for o in bpy.data.collections[col_name].all_objects if o.type == "MESH" and not o.name.endswith("_LOD1")]


def obj(name):
    o = bpy.data.objects.get(name)
    if o is None:
        raise SystemExit("ct_z3_export: no object %r" % name)
    return o


def group(model, objs, pivot=None):
    """A temporary collection of `objs` exported as `model` (in the frame of `pivot`, an object, or the section's)."""
    if ONLY and model not in ONLY:
        return []
    col = bpy.data.collections.new("z3 export " + model)
    bpy.context.scene.collection.children.link(col)
    try:
        for o in objs:
            col.objects.link(o)
        return k.export(col.name, model, ZONE, pivot=pivot)
    finally:
        bpy.data.collections.remove(col)


def main():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "ct_z3_all_lite.blend"))
    out = []
    movers = set(WALKED + [HAMMER])
    out += group("z3_bell_loft", [o for o in meshes_of("Z3 bell loft") if o.name not in movers])
    out += group("z3_walked_beams", [obj(n) for n in WALKED])
    out += group("z3_bell_hammer", [obj(HAMMER)], pivot=obj(HAMMER + " (pivot)"))
    top = [o for o in meshes_of("Z3 top and hammers")
           if not o.name.startswith("Z3 chime lever") and not o.name.startswith("Z3 chime bell")]   # levers, catches, bells
    out += group("z3_top", top)
    out += group("z3_chime_lever", [obj(LEVER)], pivot=obj(LEVER + " (pivot)"))
    # the bell (12-19): one FBX in its turning frame on its pins -> "CT chime bell <row> <side>" (it swings on them)
    out += group("z3_chime_bell", [obj(BELL)], pivot=obj(BELL + " (pivot)"))
    # the catch: one FBX hung on each builder catch picture (its centre 0.1 over the instance's origin, no turn); the
    # dressing's Z3 follower shows it gold when ChimeHammers paints the builder's catch gold
    from mathutils import Matrix, Vector
    catch = obj(LEVER + " catch")
    out += group("z3_chime_catch", [catch], pivot=Matrix.Translation(catch.matrix_world.translation + Vector((0, 0, .1))))
    out += group("z3_louvre_frame", [o for o in meshes_of("Z3 louvres") if not o.name.startswith("Z3 louvre slat")])
    out += group("z3_louvre_slat", [obj(SLAT)], pivot=obj(SLAT + " (pivot)"))
    dial = [o for o in meshes_of("Z3 north dial") if not o.name.startswith("Z3 minute hand")]
    out += group("z3_dial", dial)
    arbor = obj("Z3 minute hand's arbor (pivot)")
    out += group("z3_minute_hand", [obj("Z3 minute hand")], pivot=arbor)
    out += group("z3_minute_spade", [obj("Z3 minute hand spade")], pivot=arbor)
    out += group("z3_porch", meshes_of("Z3 porch"))
    out += group("z3_gate_tower", meshes_of("Z3 gate tower"))
    out += group("z3_bridge", meshes_of("Z3 bridge") + meshes_of("Z3 bridge piers"))
    out += group("z3_exit_gate", meshes_of("Z3 exit gate"))
    print("[ct_z3_export] %d files" % len(out))
    for p in out:
        print("[ct_z3_export]", p)


main()
