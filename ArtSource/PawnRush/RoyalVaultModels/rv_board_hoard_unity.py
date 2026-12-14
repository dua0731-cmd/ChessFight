# The hoard under the chess trap board into Unity (the user 12-02: "금괴 더미도 넣어", after "금괴·금고 더미로" and
# "금괴가 더 크고 우람했으면", v2): rv_board_hoard.blend's hoard as one model, Assets/Resources/RoyalVault/Models/Hall/
# RvBoardHoard.fbx with two LOD levels (RvBoardHoard_LOD0/1), its slots named "RV | <slot>" for RoyalVaultDressing's
# library: the safes' steel is vault_green, their insides chest_inside (the guard arches' dark lining), the bars gold_bar
# (new: RV_GoldBar.mat, a deeper gold than RV_Gold), the edges and dials gold, the loose coins gold, the bed coin_floor
# (RoyalVaultGoldFloor draws it with the floor's own glowing material), the gems ruby / emerald / sapphire.
# Its origin is the shaft floor's middle (game x 0, y -9, z BoardZ0 + 6): RoyalVaultDressing.BoardHoard.cs hangs it there.
#   & "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python ArtSource/PawnRush/RoyalVaultModels/rv_board_hoard_unity.py
import bpy, os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BLEND = os.path.join(HERE, "rv_board_hoard.blend")
FBX = os.path.join(ROOT, "Assets", "Resources", "RoyalVault", "Models", "Hall", "RvBoardHoard.fbx")
LOD1 = .3                                     # the far level: this share of the near one's triangles
RENAME = {"RVH | safe_inside": "RV | chest_inside", "RVH | gold_bar": "RV | gold_bar", "RV | gold_coin": "RV | gold",
          "RVG | sapphire": "RV | sapphire"}


def flat(o):
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o], selected_editable_objects=[o]):
        if o.data.has_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()


def export(objs, path):
    """rv_kit.export's FBX: every face a triangle, -Z forward, Y up (rv_guard_arch_unity.export)."""
    mods = []
    for o in objs:
        m = o.modifiers.new("export triangulate", "TRIANGULATE")
        m.quad_method = m.ngon_method = "BEAUTY"
        mods.append((o, m))
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", bake_anim=False,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="AUTO",
                             embed_textures=False, colors_type="LINEAR")
    for o, m in mods:
        o.modifiers.remove(m)
    print("[RVH unity] wrote", path)


bpy.ops.wm.open_mainfile(filepath=BLEND)
col = bpy.data.collections["RVH board hoard"]
for m in list(bpy.data.materials):
    if m.name in RENAME:
        m.name = RENAME[m.name]
meshes = [o for o in col.all_objects if o.type == "MESH"]
for o in list(bpy.context.scene.objects):
    if o not in meshes:
        bpy.data.objects.remove(o)
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.join()
lod0 = bpy.context.view_layer.objects.active
lod0.name = lod0.data.name = "RvBoardHoard_LOD0"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
flat(lod0)
lod1 = lod0.copy()
lod1.data = lod0.data.copy()
lod1.name = lod1.data.name = "RvBoardHoard_LOD1"
bpy.context.scene.collection.objects.link(lod1)
d = lod1.modifiers.new("lod", "DECIMATE")
d.ratio = LOD1
with bpy.context.temp_override(object=lod1, active_object=lod1):
    bpy.ops.object.modifier_apply(modifier=d.name)
print("[RVH unity] slots", sorted({m.name for m in lod0.data.materials if m}))
for o in (lod0, lod1):
    o.data.calc_loop_triangles()
    print("[RVH unity]", o.name, len(o.data.loop_triangles), "tris")
export([lod0, lod1], FBX)
