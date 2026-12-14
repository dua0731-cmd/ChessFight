"""Z3 assembled (R1098, ct-upper, 2026-12-14): every Z3 collection appended from the part files (ct_z3_bell / louvres /
hammers / dial / bridge .blend) into one scene in the builder's coordinates - nothing moved - and the final stills.

    blender -b --factory-startup --python ct_z3_zone.py [-- stills]

Run the part scripts first (each saves its .blend). With `stills`: the zone alone from the south-east above (3/4), the
concept A side (a cutaway from the east, ct-shell's Z1 and ct-lower's Z2 assemblies as context with the east walls
left out), the north side with the walls (dial and bridge), and stills/z3/final/: every part's sheet | final compare and
the architecture's sheet | concept | final.
"""
import os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k  # noqa: E402
import ct_walls as w  # noqa: E402
import ct_z3_common as z3  # noqa: E402
import bpy  # noqa: E402

PARTS = ["ct_z3_bell", "ct_z3_louvres", "ct_z3_hammers", "ct_z3_dial", "ct_z3_bridge"]
CONTEXT = ["ct_z1_all", "ct_z2_all"]


def append(blend, prefix):
    """Every collection whose name starts with prefix, with its meshes and empties (no lights or cameras)."""
    path = os.path.join(HERE, blend + ".blend")
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.collections = [c for c in src.collections if c.startswith(prefix)]
    out = []
    for c in dst.collections:
        if c is None:
            continue
        bpy.context.scene.collection.children.link(c)
        for o in list(c.all_objects):
            if o.type in ("LIGHT", "CAMERA"):
                for cc in o.users_collection:
                    cc.objects.unlink(o)
                continue
            out.append(o)
    return out


def merge_materials():
    """Appending the same slot from several files makes 'CT | stone.001' ...: point them all at one."""
    for m in list(bpy.data.materials):
        base, _, num = m.name.rpartition(".")
        if base and num.isdigit() and base in bpy.data.materials:
            m.user_remap(bpy.data.materials[base])
            bpy.data.materials.remove(m)


def main():
    a = z3.args()
    z3.fresh()
    objs = []
    for p in PARTS:
        objs += append(p, "Z3")
    merge_materials()
    z3_objs = [o for o in objs if o.type == "MESH"]
    print("[ct_z3_zone] Z3 objects", len(z3_objs), "tris", z3.tris_of(z3_objs))
    print("[ct_z3_zone] collections", sorted(c.name for c in bpy.data.collections if c.name.startswith("Z3")))
    z3.save("ct_z3_all")
    if "stills" not in a:
        return
    ctx = []
    for p in CONTEXT:
        if os.path.exists(os.path.join(HERE, p + ".blend")):
            ctx += append(p, "Z1" if "z1" in p else "Z2")
    merge_materials()
    S, R = z3.still, z3.ref
    F = lambda n: os.path.join(z3.STILLS, "final", n + ".png")
    os.makedirs(os.path.join(z3.STILLS, "final"), exist_ok=True)
    # the zone alone from the south-east above
    z3.only(z3_objs, lambda: w.render(F("zone_se"), (0, 46, 15), 50, 26, 120, (1600, 1100), 50))
    # concept A's side: a cutaway from the east (the east walls, spire and roofs of the context left out)
    east = [o for o in ctx if o.type == "MESH" and ("east" in o.name.lower() or "yard" in o.name.lower()
                                                     or "gate wall" in o.name.lower())]
    keep = z3_objs + [o for o in ctx if o.type == "MESH" and o not in east]
    z3.only(keep, lambda: w.render(F("zone_concept_side"), (2, 44, 12), 90, 6, 118, (1600, 1080), 50))
    w.compare2(R("c_zone"), F("zone_concept_side"), F("zone_concept_compare"))
    # the north side with the walls: the dial, the porch, the gate tower and the bridge
    z3.only(keep + [o for o in ctx if o.type == "MESH" and "yard" not in o.name.lower()],
            lambda: w.render(F("zone_north"), (0, 58, 12), 140, 12, 80, (1600, 1100), 50))
    # every part's compare, and the architecture's three-way compares
    for f in sorted(os.listdir(z3.STILLS)):
        if f.endswith("_compare.png"):
            shutil.copy(os.path.join(z3.STILLS, f), F(f[:-4]))
    for sheet, concept, final in (("gate_tower", "c_gate_tower", "gate_tower"), ("bridge_span", "c_bridge", "bridge_all"),
                                  ("dial_wall", "c_dial", "dial_all")):
        w.compare3(R(sheet), R(concept), S(final), F(final + "_3way"))


main()
