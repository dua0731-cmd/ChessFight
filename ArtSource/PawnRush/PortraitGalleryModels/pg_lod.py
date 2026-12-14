# The royal portrait gallery's far LOD (pg-air, 2026-12-13; the user "LOD 넣어", after G9's lighting cost the frame rate:
# 3.9 M triangles drawn from the foyer). The Royal Water Garden's way (R816/R820, Optimization20261124/lod_garden.py):
# one level, half the triangles; the Unity side is PortraitGalleryDressing.Lod.cs.
#
#   "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup
#       --python ArtSource/PawnRush/PortraitGalleryModels/pg_lod.py -- [<zone>/<model> ...]
#
# With no models named: every Models/<zone>/<model>.fbx of at least MIN_MODEL triangles, but for SKIP. For each: imports
# the FBX as Unity has it, decimates each object of at least MIN_PART triangles (collapse, RATIO, triangulated), shades
# it by its angles, and writes Models/<zone>/LOD/<model>_LOD1.fbx with pg_kit's export settings - the same object names
# and material slots, only those objects (the small ones keep no far view; PortraitGalleryDressing.Cull hides them when
# small) - and a .meta copied from the model's own (a deterministic GUID, Unity's own Mesh LOD off: on 11-13 it always
# kept LOD0). The written file is read back and each object's box compared with the original's.
# Run it again after re-exporting a model: the LOD1 is not remade by the export.

import bpy, glob, hashlib, math, os, sys

RATIO = 0.5
SHARP_DEGREES = 30.0
MIN_MODEL = 20000          # triangles in the whole model
MIN_PART = 1500            # triangles in one object
# people (atlas UVs, rigs; they keep their own shadows), and models a script repaints or switches piece by piece
SKIP = ("pg_keepers", "pg_servant", "pg_g3_restorer", "pg_g5_crew", "pg_g6_crank_servant", "pg_people",
        "pg_door_niche", "pg_g5_beam_board")

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
MODELS = "Assets/Resources/PortraitGallery/Models"

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def guid(rel):
    return hashlib.md5(("chessfight:" + rel).encode()).hexdigest()


def write(rel, text):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def boxes(names=None):
    out = {}
    for o in bpy.data.objects:
        if o.type != "MESH" or (names is not None and o.name not in names):
            continue
        pts = [o.matrix_world @ v.co for v in o.data.vertices]
        if pts:
            out[o.name] = ([min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)])
    return out


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)


def targets():
    if args:
        return [os.path.join(ROOT, MODELS, a + ".fbx") for a in args]
    out = []
    for f in sorted(glob.glob(os.path.join(ROOT, MODELS, "*", "*.fbx"))):
        name = os.path.splitext(os.path.basename(f))[0]
        if not name.startswith(SKIP):
            out.append(f)
    return out


report = []
for src in targets():
    zone = os.path.basename(os.path.dirname(src))
    name = os.path.splitext(os.path.basename(src))[0]
    load(src)
    if any(o.type == "ARMATURE" for o in bpy.data.objects):
        report.append("%s/%s: rigged, skipped" % (zone, name))
        continue
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    total = sum(tris(o) for o in meshes)
    if not args and total < MIN_MODEL:
        continue
    parts = [o for o in meshes if tris(o) >= MIN_PART]
    if not parts:
        report.append("%s/%s: %d triangles, no object of %d+, skipped" % (zone, name, total, MIN_PART))
        continue
    for o in meshes:
        if o not in parts:
            bpy.data.objects.remove(o)
    original = boxes()
    before = after = 0
    for o in parts:
        before += tris(o)
        if o.data.users > 1:
            o.data = o.data.copy()
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        mod = o.modifiers.new("LOD1", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = RATIO
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        if o.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(SHARP_DEGREES))
        after += tris(o)
    folder = "%s/%s/LOD" % (MODELS, zone)
    if not os.path.exists(os.path.join(ROOT, folder + ".meta")):
        write(folder + ".meta", "fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n"
              "  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid(folder))
    rel = "%s/%s_LOD1.fbx" % (folder, name)
    os.makedirs(os.path.join(ROOT, folder), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT, rel), use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             bake_anim=False, use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False,
                             path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    with open(src + ".meta", encoding="utf-8") as f:
        lines = f.read().replace("\r\n", "\n").split("\n")
    lines[1] = "guid: " + guid(rel)
    lines = [l.replace("generateMeshLods: 1", "generateMeshLods: 0") for l in lines]
    write(rel + ".meta", "\n".join(lines))
    load(os.path.join(ROOT, rel))
    back = boxes()
    worst = 0.0
    missing = [n for n in original if n not in back]
    for n, (lo, hi) in original.items():
        if n in back:
            b = back[n]
            worst = max(worst, max(abs(lo[i] - b[0][i]) for i in range(3)), max(abs(hi[i] - b[1][i]) for i in range(3)))
    report.append("%s/%s: %d of %d objects, %d -> %d triangles (model %d), box drift %.3f m%s" % (
        zone, name, len(parts), len(meshes), before, after, total, worst,
        (", MISSING " + ", ".join(missing[:5])) if missing else ""))
    print(report[-1], flush=True)

# the report keeps one line per model: a run on a few models replaces only theirs
path = os.path.join(HERE, "pg_lod_report.txt")
lines = {}
if os.path.exists(path):
    for l in open(path, encoding="utf-8").read().splitlines()[1:]:
        if ":" in l:
            lines[l.split(":")[0]] = l
for l in report:
    lines[l.split(":")[0]] = l
with open(path, "w", encoding="utf-8", newline="\n") as f:
    f.write("pg_lod.py ratio %.2f, sharp %.0f deg, models of %d+ triangles, objects of %d+\n" % (
        RATIO, SHARP_DEGREES, MIN_MODEL, MIN_PART) + "\n".join(lines[k] for k in sorted(lines)) + "\n")
