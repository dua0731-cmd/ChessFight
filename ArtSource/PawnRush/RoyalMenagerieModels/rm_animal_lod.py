"""The rigged animals' far halves (R1121, 2026-12-21, the user: "동물 LOD는 약간만 걸어").

    blender -b --factory-startup --python rm_animal_lod.py [-- --ratio 0.6]

For each animals/<animal>/<Animal>_rig.fbx: imports it, keeps the armature, decimates every skinned mesh to RATIO of its
triangles (collapse, weights carried), and writes armature + the decimated meshes ("<mesh>_half") to
Assets/Resources/RoyalMenagerie/Animals/LOD/RM_A_<Animal>_LOD1.fbx (Unity makes the .meta).
RoyalMenagerieDressing.Animals binds the half to the full model's bones by name and puts both in a LODGroup: a light LOD
("약간만") - only RATIO 0.6 (not half), switched far (AnimalLodHeight), never culled. The original rig FBX are not touched.
Prints RM_LOD <animal> <full tris> -> <half tris> and the armature's size before and after (they must match).
"""
import os, sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_unity_materials as um   # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RATIO = float(ARGS[ARGS.index("--ratio") + 1]) if "--ratio" in ARGS else 0.6
ANIMALS = os.path.join(HERE, "animals")
OUT_REL = um.RES_REL + "/Animals/LOD"
NAMES = {"tiger": "Tiger", "crocodile": "Crocodile", "elephant": "Elephant", "giraffe": "Giraffe", "kangaroo": "Kangaroo",
         "orangutan": "Orangutan", "crab": "Crab"}


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def size(objs):
    import mathutils
    lo = mathutils.Vector((1e9,) * 3)
    hi = -lo
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ mathutils.Vector(c)
            lo = mathutils.Vector(map(min, lo, w))
            hi = mathutils.Vector(map(max, hi, w))
    return hi - lo


def half(folder):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    d = os.path.join(ANIMALS, folder)
    fbx = [f for f in os.listdir(d) if f.endswith("_rig.fbx")][0]
    bpy.ops.import_scene.fbx(filepath=os.path.join(d, fbx))
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    before = size(meshes)
    full = sum(tris(o.data) for o in meshes)
    for o in meshes:
        dec = o.modifiers.new("half", "DECIMATE")
        dec.decimate_type = "COLLAPSE"
        dec.ratio = RATIO
        dec.use_collapse_triangulate = True
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
            bpy.ops.object.modifier_move_to_index(modifier="half", index=0)
            bpy.ops.object.modifier_apply(modifier="half")
        o.name = o.name + "_half"
        o.data.name = o.data.name + "_half"
    halfs = sum(tris(o.data) for o in meshes)
    after = size(meshes)
    os.makedirs(os.path.join(um.ROOT, OUT_REL), exist_ok=True)
    path = os.path.join(um.ROOT, OUT_REL, "RM_A_%s_LOD1.fbx" % NAMES[folder])
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=False, path_mode="STRIP")
    print("RM_LOD %s %d -> %d (%.0f %%) size %s -> %s" % (folder, full, halfs, 100.0 * halfs / max(full, 1),
          tuple(round(v, 2) for v in before), tuple(round(v, 2) for v in after)))
    return full, halfs


def main():
    um.ru.folder_meta(OUT_REL)
    total = [0, 0]
    for folder in NAMES:
        f, h = half(folder)
        total[0] += f
        total[1] += h
    print("RM_LOD total one of each %d -> %d" % tuple(total))


main()
