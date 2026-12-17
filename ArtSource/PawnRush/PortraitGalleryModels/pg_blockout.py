"""The royal portrait gallery's grey-box in Blender (G0, seoungtest R1083, 2026-12-11), made from rv_blockout.py.

    blender -b --python ArtSource/PawnRush/PortraitGalleryModels/pg_blockout.py      -> pg_blockout.blend
    (or in an open Blender: exec(open(r"...\\pg_blockout.py", encoding="utf-8").read()) - only the "PG ..." collections are
    rebuilt)

Reads pg_blockout.json, which Unity writes (Assets/Scripts/PawnRushEditor/PortraitGalleryBlockoutDump.cs: after a compile
when a PortraitGallery*.cs file is newer, ChessFight > Pawn Rush > Portrait Gallery > Dump Blockout For Blender, or its
RunBatch on a copy of the project), and stands every built object up where Unity has it. Collections:
    "PG 00 0 현관" .. "PG 09 7 그림 뒤의 문"  one per HUD beat (PortraitGalleryBuilder.Beats), in that order; a part goes
                                          where its top part under Content stands (first beat box that holds it, as
                                          PawnRushSection.BeatAt), so a mover's children stay with their root
    "PG Shell"                            what stands in no beat box (the gallery's walls, ceiling, skylight)
    "PG Cues", "PG Labels"                gameplay cues, the signs (TextMesh) and the way's gold arrows - never covered by a
                                          model (PLAN.md rules)
    "PG Course markers"                   checkpoints, kill volumes, the progress path, Start (hidden)
    "PG Concept art"                      the R1083 concept images (PortraitGalleryConcept) standing west of the course
Object names = Unity names (custom property unity_path holds the whole path; collider, components, text as properties).
Unity's cube / cylinder / sphere are shared unit meshes, the builder's own meshes are as built. Groups and movers are
empties (arrows for the ones with a mover component) so a moving part's frame can be seen; drawn objects are not parented
(their matrix is the world one). Colour = the Unity material's colour. Triggers, markers and inactive objects are hidden.
Axes: Blender (x, y, z) = Unity (x, z, y), metres; the way on is Blender +Y.
"""
import json, os
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else \
    os.path.join(os.environ.get("PG_ROOT", r"C:\Users\Makebot2\Documents\GitHub\ChessFight"), "ArtSource", "PawnRush", "PortraitGalleryModels")
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
DUMP = os.path.join(HERE, "pg_blockout.json")
OUT = os.path.join(HERE, "pg_blockout.blend")
CONCEPT = os.path.join(ROOT, "Docs", "PawnRush", "ConceptArt", "PortraitGalleryConcept")
TOP = "PG Blockout"
C = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
MOVERS = ("CarriedFrame", "RevolvingDoor", "EyeHoles", "SeesawPlank", "HangingRack", "BeamBoards", "Louvers",
          "PortraitRooms", "RampartMover", "StateDrivenMover")
VIEWPORT_HIDDEN = ("PG ceiling", "PG skylight pane")
MARKERS = ("CP", "PG kill volume", "ProgressPath", "Progress", "Start", "KillVolume")
LABELS = ("PG the way",)


def unit_meshes():
    import bmesh
    got = {}
    for kind in ("cube", "cylinder", "sphere"):
        name = "PG_unit_" + kind
        me = bpy.data.meshes.get(name)
        if me is None:
            me = bpy.data.meshes.new(name)
            bm = bmesh.new()
            if kind == "cube":
                bmesh.ops.create_cube(bm, size=1.0)
            elif kind == "cylinder":   # Unity's: radius 0.5, height 2 along its y (Blender z)
                bmesh.ops.create_cone(bm, cap_ends=True, segments=32, radius1=.5, radius2=.5, depth=2.0)
            else:
                bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=.5)
            bm.to_mesh(me)
            bm.free()
        got[kind] = me
    return got


def built_mesh(i, spec):
    name = "PG_built_%d_%s" % (i, spec["name"])
    me = bpy.data.meshes.get(name)
    if me is not None:
        return me
    v = spec["vertices"]
    verts = [(v[k], v[k + 2], v[k + 1]) for k in range(0, len(v), 3)]          # Unity (x, y, z) -> (x, z, y)
    t = spec["triangles"]
    faces = [(t[k], t[k + 2], t[k + 1]) for k in range(0, len(t), 3)]          # the swap mirrors: reverse the winding
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.validate()
    return me


def material(name, colour):
    key = "PG_blk_" + (name or "none")
    m = bpy.data.materials.get(key)
    if m is None:
        m = bpy.data.materials.new(key)
        m.use_nodes = True
        p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        c = tuple(colour[:3]) + (1.0,) if colour else (.6, .6, .6, 1)
        p.inputs["Base Color"].default_value = c
        if colour and len(colour) > 3 and colour[3] < .99:
            p.inputs["Alpha"].default_value = max(.15, colour[3])
            try:
                m.surface_render_method = "BLENDED"
            except (AttributeError, TypeError):
                pass
        m.diffuse_color = (c[0], c[1], c[2], colour[3] if colour and len(colour) > 3 else 1)
    return m


def collection(name, parent):
    col = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if col.name not in [c.name for c in parent.children]:
        parent.children.link(col)
    return col


def clear():
    old = bpy.data.collections.get(TOP)
    if old:
        for o in list(old.all_objects):
            bpy.data.objects.remove(o, do_unlink=True)
        for c in list(old.children_recursive):
            bpy.data.collections.remove(c)
        bpy.data.collections.remove(old)


def beat_of(point, beats):
    """The first beat box holding a Unity section-local point (PawnRushSection.BeatAt's rule), or -1."""
    for i, b in enumerate(beats):
        lo, hi = b["min"], b["max"]
        if all(lo[k] <= point[k] <= hi[k] for k in range(3)):
            return i
    return -1


def special(name):
    if name.startswith("Cue "):
        return "PG Cues"
    if name.startswith("Label ") or any(name.startswith(m) for m in LABELS):
        return "PG Labels"
    if any(name == m or name.startswith(m) for m in MARKERS):
        return "PG Course markers"
    return None


def build():
    with open(DUMP, encoding="utf-8") as f:
        dump = json.load(f)
    clear()
    top = collection(TOP, bpy.context.scene.collection)
    beats = dump["beats"]
    beat_cols = [collection("PG %02d %s" % (i, b["name"]), top) for i, b in enumerate(beats)]
    shell = collection("PG Shell", top)
    units = unit_meshes()
    meshes = {}
    nodes = dump["nodes"]
    hidden_chain, group_of = {}, {}
    count = 0
    for i, n in enumerate(nodes):
        parts = n["path"].split("/")
        # the top part under Content decides the collection for itself and everything under it
        if len(parts) <= 2 or n["parent"] < 0 or n["parent"] not in group_of:
            sp = special(n["name"]) or ("PG Labels" if n.get("text") else None)
            if sp:
                col = collection(sp, top)
            else:
                t = (n["matrix"][3], n["matrix"][7], n["matrix"][11])
                k = beat_of(t, beats)
                col = beat_cols[k] if k >= 0 else shell
        else:
            col = group_of[n["parent"]]
            sp = special(n["name"]) or ("PG Labels" if n.get("text") else None)
            if sp:
                col = collection(sp, top)
        group_of[i] = col if len(parts) > 1 else shell
        m = C @ Matrix([n["matrix"][0:4], n["matrix"][4:8], n["matrix"][8:12], n["matrix"][12:16]]) @ C
        draws = n.get("draws")
        comps = n.get("components") or []
        if draws:
            if draws.startswith("mesh:"):
                k = int(draws[5:])
                if k not in meshes:
                    meshes[k] = built_mesh(k, dump["meshes"][k])
                me = meshes[k]
            else:
                me = units[draws]
            if len(me.materials) == 0:
                me.materials.append(None)
            ob = bpy.data.objects.new(n["name"], me)
            ob.matrix_world = m
            mat = material(n.get("material"), n.get("colour"))
            ob["material"] = n.get("material", "")
            ob.color = mat.diffuse_color
            ob.material_slots[0].link = "OBJECT"      # one material per object without touching the shared mesh
            ob.material_slots[0].material = mat
        else:
            ob = bpy.data.objects.new(n["name"], None)
            mover = any(c in MOVERS for c in comps)
            ob.empty_display_type = "ARROWS" if mover else "PLAIN_AXES"
            ob.empty_display_size = 1.5 if mover else .3
            ob.matrix_world = m
        ob["unity_path"] = n["path"]
        for key in ("collider", "text"):
            if n.get(key):
                ob[key] = n[key]
        if comps:
            ob["components"] = ", ".join(comps)
        if n["name"] == "Content":
            shell.objects.link(ob)
        else:
            col.objects.link(ob)
        inactive = (not n["active"]) or hidden_chain.get(n["parent"], False)
        hidden_chain[i] = inactive
        hide = inactive or "trigger" in (n.get("collider") or "") or (special(n["name"]) == "PG Course markers")
        if hide:
            ob.hide_set(True)
            ob.hide_render = True
        elif n["name"] in VIEWPORT_HIDDEN:
            ob.hide_set(True)                   # viewport only, so the course shows from above; still renders
        count += 1
    print("[pg_blockout]", count, "objects,", len(meshes), "built meshes,", len(beats), "beats, from", DUMP)
    for c in [shell] + beat_cols + [bpy.data.collections.get(s) for s in ("PG Cues", "PG Labels", "PG Course markers")]:
        if c:
            print("   %-28s %d" % (c.name, len(c.objects)))
    return dump


def concept_art(dump):
    """The R1083 concept images as upright boards 40 m west of the gallery, each beside the beats it shows."""
    if not os.path.isdir(CONCEPT):
        return
    col = collection("PG Concept art", bpy.data.collections[TOP])
    beats = {b["name"]: b for b in dump["beats"]}

    def mid_z(*names):
        zs = [(beats[n]["min"][2] + beats[n]["max"][2]) / 2 for n in names if n in beats]
        return sum(zs) / len(zs) if zs else 0.0

    boards = [
        ("PG_C0_gallery_mood.png", -30.0),
        ("PG_C1_workshop_frames.png", mid_z("1 빈 액자 나르기")),
        ("PG_C2_portrait_door.png", mid_z("1→2 빙글 도는 초상화 문") + 4.0),
        ("PG_C3_servants_stair_eyes.png", mid_z("2 눈구멍의 회랑지기")),
        ("PG_C4_scaffold_seesaw.png", mid_z("3 물감통 시소 비계")),
        ("PG_C5_picture_store_racks.png", mid_z("4 그림 걸이 철망")),
        ("PG_C6_frame_beam.png", mid_z("5 옮겨 까는 발판")),
        ("PG_C7_skylight_louvers.png", mid_z("6 빛 가림 덧살")),
        ("PG_C8_portrait_rooms.png", mid_z("7 그림 뒤의 문") - 2.0),
        ("PG_C9_equestrian_exit.png", mid_z("7 그림 뒤의 문") + 26.0),
    ]
    x = min(b["min"][0] for b in dump["beats"]) - 40.0
    for file, z in boards:
        path = os.path.join(CONCEPT, file)
        if not os.path.exists(path):
            continue
        img = bpy.data.images.load(path, check_existing=True)
        w, h = img.size if img.size[0] else (1536, 1024)
        width = 24.0
        height = width * h / w
        me = bpy.data.meshes.new("PG_concept_" + file)
        me.from_pydata([(0, -width / 2, 0), (0, width / 2, 0), (0, width / 2, height), (0, -width / 2, height)], [], [(0, 1, 2, 3)])
        uv = me.uv_layers.new()
        for li, co in zip(range(4), ((0, 0), (1, 0), (1, 1), (0, 1))):
            uv.data[li].uv = co
        mat = bpy.data.materials.new("PG_concept_" + file)
        mat.use_nodes = True
        nt = mat.node_tree
        p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs["Color"], p.inputs["Base Color"])
        nt.links.new(tex.outputs["Color"], p.inputs["Emission Color"])
        p.inputs["Emission Strength"].default_value = 1.0
        me.materials.append(mat)
        ob = bpy.data.objects.new("Concept " + os.path.splitext(file)[0], me)
        ob.location = (x, z, 2.0)            # Blender y = Unity z; the board faces +x, toward the course
        ob.color = (1, 1, 1, 1)
        ob["note"] = "R1083 concept art - reference only, not exported"
        col.objects.link(ob)


def scene_setup():
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    for area in (bpy.context.screen.areas if bpy.context.screen else []):
        if area.type == "VIEW_3D":
            for sp in area.spaces:
                if sp.type == "VIEW_3D":
                    sp.shading.color_type = "OBJECT"
                    sp.clip_end = 2000


if bpy.app.background:
    for o in list(bpy.data.objects):          # the factory scene's cube, light and camera
        bpy.data.objects.remove(o, do_unlink=True)
dump = build()
concept_art(dump)
scene_setup()
if bpy.app.background:
    bpy.ops.wm.save_as_mainfile(filepath=OUT)
    print("[pg_blockout] saved", OUT)
