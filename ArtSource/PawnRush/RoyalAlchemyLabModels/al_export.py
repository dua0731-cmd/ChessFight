"""Royal alchemy lab (R1122): the models to Unity, 2026-12-29 (the user: "유니티에 넣어줘").

    blender -b --factory-startup --python al_export.py -- Stem      (Still, Pier, Tower, Flask, Hall, Props; Tower by itself: memory)
                                                                    -> Assets/Resources/RoyalAlchemyLab/Models/<zone>/AL_*.fbx
                                                                       and <zone>/LOD/AL_*_LOD1.fbx (the same object names)

A zone gives {file: [(object name, object, place)]}. A Static file stands in the builder's frame (x, y = Unity z, z = height;
the models are built round the hall's middle, 40 m on); a mover's file in its own pivot's (place None). What stands in several
places is one file and <zone>/places.txt: "name model x y z yaw sx sy sz material" a line, Unity's (material: "its own>another",
or -). The meshes are
al_light.py's as they are: triangles, their normals, "Color" = the baked shade, alpha = light of its own.
RoyalAlchemyLabDressing.cs hangs them. AL_UNITY_ROOT: write under another folder.
"""
import math, os, sys
import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ARGS, sys.argv = sys.argv[sys.argv.index("--") + 1:], sys.argv[:1] + ["--", "none"]
import al_test_pieces as T        # noqa: E402
import pg_kit as pg               # noqa: E402

ROOT = os.environ.get("AL_UNITY_ROOT") or os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = "Assets/Resources/RoyalAlchemyLab/Models"
HALL = Matrix.Translation((0, 40, 0))


def stem(lo):
    import al_stem as X
    X.build(lo)
    bpy.context.view_layer.update()
    P = X.PARTS
    still = [("stem " + n.lower(), P[n], P[n].matrix_world) for n in ("Entry", "Walk", "Posts", "Shaft")]
    still += [("bellows frame %d" % (k + 1), P["Frame", k], P["Frame", k].matrix_world) for k in (0, 1)]
    out = {"AL_Stem": still}
    for n in ("Leather", "Back", "Crank"):
        out["AL_Bellows" + n] = [("bellows " + n.lower(), P[n, 0], None)]
    for k in (0, 1):
        out["AL_BellowsRod%d" % (k + 1)] = [("bellows rod %d" % (k + 1), P["Rod", k], None)]
    return out


PLACES = []


def place(name, model, ob, mat=None):
    """Where a copy stands: T Rz(a) S of its matrix, in Unity's axes."""
    m = HALL @ ob.matrix_world
    a = math.atan2(-m[0][1], m[1][1])
    sx = m[0][0] * math.cos(a) + m[1][0] * math.sin(a)
    sy = math.hypot(m[0][1], m[1][1])
    assert abs(m[2][0]) + abs(m[2][1]) + abs(m[0][2]) + abs(m[1][2]) < 1e-5, ob.name
    assert abs(m[0][0] * m[0][1] + m[1][0] * m[1][1]) < 1e-5, ob.name
    PLACES.append("%s %s %.5f %.5f %.5f %.4f %.5f %.5f %.5f %s" % (name, model, m[0][3], m[2][3], m[1][3], -math.degrees(a), sx, m[2][2], sy, mat or "-"))


def stand(P, prefix, names):
    return [((prefix + " " + n).lower(), P[n], P[n].matrix_world) for n in names]


def still(lo):
    import al_still as X
    X.build(lo)
    bpy.context.view_layer.update()
    P = X.PARTS
    return {"AL_Still": stand(P, "still", [n for n in P if n != "Lid"]), "AL_StillLid": [("still lid", P["Lid"], None)]}


def pier(lo):
    import al_pier as X
    X.build(lo)
    bpy.context.view_layer.update()
    P = X.PARTS
    out = {"AL_Pier": stand(P, "pier", ("PierWest", "PierEast", "BridgeWest", "BridgeEast", "ForkLanding", "ForkTrunk", "Tank", "Gantry1", "Gantry2"))}
    for n in ("Joint", "Rim", "Grate", "SmallRim", "SmallGrate", "Riser", "Gauge", "Needle", "Wheel"):
        out["AL_" + n] = [("pier " + n.lower(), P[n + "1"], None)]
    out["AL_JointEnd"] = [("pier jointend", P["Joint%d" % len(X.JOINTS)], None)]     # the last one, cut to the athanor's rim
    for n in ("Rim", "Grate", "SmallRim", "SmallGrate", "Riser"):
        for i in range(1, 99):
            if n + str(i) in P:
                place(n + str(i), "AL_" + n, P[n + str(i)])
    return out


def tower(lo):
    import al_tower as X
    X.build(lo)
    bpy.context.view_layer.update()
    P = X.PARTS
    out = {"AL_Tower" + s: stand(P, "tower", [n for n in P if n.startswith(s)]) for s in ("West", "East")}
    for n in ("Pot", "PotLid"):
        out["AL_" + n] = [(n.lower(), P[n + "1"], None)]
        for i in (1, 2, 3):
            place(n + str(i), "AL_" + n, P[n + str(i)])
    return out


def flask(lo):
    import al_flask as X
    X.build(lo)
    bpy.context.view_layer.update()
    P = X.PARTS
    return {"AL_Flask": stand(P, "flask", ("Exit", "Cradle", "Glass", "Gold", "Pour", "Frame")), "AL_PumpRocker": [("pump rocker", P["Rocker"], None)],
            "AL_PumpRod": [("pump rod", P["Rod"], None)]}


def hall(lo):
    import al_hall as X
    X.ring(lo)
    bpy.context.view_layer.update()
    out, n = {}, 0
    for o in list(bpy.context.scene.objects):
        if o.type != "MESH":
            continue
        model = o.data.name.replace("_LOD1", "").split(".")[0]
        out.setdefault(model, [(model[3:].replace("_", " ").lower(), o, None)])
        n += 1
        place("Hall%d" % n, model, o)
    return out


def props(lo):
    import al_props as X
    X.build(lo)
    out = {"AL_" + n: [("prop " + n.lower(), o, None)] for n, o in X.PARTS.items()}
    names = {o.data.name: "AL_" + n for n, o in X.PARTS.items()}
    sets, n = X.furnish(), 0
    bpy.context.view_layer.update()
    for kinds in sets.values():
        for k in kinds:
            for o in k:
                n += 1
                slot = o.material_slots[0]
                place("Prop%d" % n, names[o.data.name], o, o.data.materials[0].name + ">" + slot.material.name if slot.link == "OBJECT" else None)
    return out


def floor(lo):
    import al_floor as X
    X.build(lo)
    bpy.context.view_layer.update()
    return {"AL_Floor": stand(X.PARTS, "floor", list(X.PARTS))}


ZONES = {"Floor": floor, "Stem": stem, "Still": still, "Pier": pier, "Tower": tower, "Flask": flask, "Hall": hall, "Props": props}
TEXT_META = "TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"


def folder(rel):
    at = "Assets/Resources"
    for q in rel.split("/")[2:]:
        at += "/" + q
        os.makedirs(os.path.join(ROOT, at), exist_ok=True)
        if not os.path.exists(os.path.join(ROOT, at + ".meta")):
            pg._write(at + ".meta", "fileFormatVersion: 2\nguid: %s\n%s" % (pg._guid(at), pg.FOLDER_META))


def write(zone, model, parts, lo):
    bpy.ops.object.select_all(action="DESELECT")
    made = []
    for name, src, place in parts:
        used = any(q.data == src.data for q in made)              # the exporter loses the slots of a mesh used twice
        o = bpy.data.objects.new("tmp", src.data.copy() if used else src.data)
        bpy.context.scene.collection.objects.link(o)
        o.name = name
        assert o.name == name, o.name
        o.matrix_world = HALL @ place if place is not None else Matrix.Identity(4)
        o.select_set(True)
        made.append(o)
    bpy.context.view_layer.objects.active = made[0]
    bpy.context.view_layer.update()
    rel = "%s/%s" % (OUT, zone) + ("/LOD" if lo else "")
    folder(rel)
    rel += "/%s%s.fbx" % (model, "_LOD1" if lo else "")
    bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT, rel), use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", bake_anim=False, use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
        lines = open(pg.FBX_META_TEMPLATE, encoding="utf-8").read().split("\n")
        lines[1] = "guid: " + pg._guid(rel)
        pg._write(rel + ".meta", "\n".join(lines))
    for o in made:
        c = [o.matrix_world @ v.co for v in o.data.vertices]
        box = " ".join("%.2f..%.2f" % (min(p[i] for p in c), max(p[i] for p in c)) for i in (0, 2, 1))
        print("AL_EXPORT", os.path.basename(rel), o.name, len(o.data.polygons), "Unity x y z", box, [m.name for m in o.data.materials])
        assert all(len(p.vertices) == 3 for p in o.data.polygons)
        bpy.data.objects.remove(o)


if __name__ == "__main__":
    pg.ROOT = ROOT
    for zone in ARGS[0].split(","):
        for lo in (False, True):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            T.A.rk.LIB = T.A.LIB
            PLACES.clear()
            for model, parts in ZONES[zone](lo).items():
                write(zone, model, parts, lo)
            if PLACES and not lo:
                rel = "%s/%s/places.txt" % (OUT, zone)
                pg._write(rel, "\n".join(PLACES) + "\n")
                if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
                    pg._write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\n%s" % (pg._guid(rel), TEXT_META))
                print("AL_EXPORT", zone, len(PLACES), "places")
