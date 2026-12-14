"""Blender: make the five new Pawn Rush maps' game materials in the open scene, from Docs/PawnRush/NEW_MAP_MATERIALS.json
(Tools/PawnRush/new_map_materials.py) and the textures under Assets/ - so a new piece (an easy way course, a fix) modelled
on any PC after a pull looks like the map and lands on the right Unity material (R1060, 2026-12-14).

Names: for the clock tower (CT), kitchen (RK) and portrait gallery (PG) each slot becomes a material named
"<prefix> | <slot>" (e.g. "CT | stone"). Keep that name on the model: the map's dressing component swaps it in Play
for the library material (RoyalClockTowerDressing / RoyalKitchenDressing / PortraitGalleryDressing .Library()). The
knight stables and flag yard have no slots - their floor and wall materials are made under their Unity names
(e.g. "PR_KS_Floor_YardPaving"), which Unity code loads by name (Resources.Load<Material>).

    blender -b my.blend --python Tools/PawnRush/map_materials_blender.py -- clock_tower [kitchen ...] [--save out.blend]
    # or inside a script:
    import sys; sys.path.insert(0, "<repo>/Tools/PawnRush"); import map_materials_blender as mm
    mats = mm.load("clock_tower")      # {"CT | stone": <bpy material>, ...}
    obj.data.materials.append(mats["CT | stone"])

Map ids: clock_tower, kitchen, portrait_gallery, knight_stables, flag_drill_yard. UVs: the libraries are drawn on
metre UVs (1 UV unit = 1 m) - Unity's tiling is copied into the mapping node. World-tiled floors (PR_WorldTiled) repeat
by world metres in Unity whatever the UVs; here they are shown with box projection in object space (close, not exact).
"""
import json
import os
import sys

import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
INDEX = os.path.join(ROOT, "Docs", "PawnRush", "NEW_MAP_MATERIALS.json")


def _image(path, colour):
    full = os.path.join(ROOT, path)
    if not os.path.exists(full):
        print("[map materials] missing texture", path)
        return None
    im = bpy.data.images.load(full, check_existing=True)
    if not colour:
        im.colorspace_settings.name = "Non-Color"
    return im


def _build(name, row):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    p = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(p.outputs["BSDF"], out.inputs["Surface"])
    colour = row.get("base_color") or [1, 1, 1, 1]
    smooth = row.get("smoothness")
    smooth = 0.5 if smooth is None else smooth
    p.inputs["Metallic"].default_value = row.get("metallic") or 0.0
    p.inputs["Roughness"].default_value = 1.0 - smooth
    p.inputs["Base Color"].default_value = colour
    vec = None
    if row.get("base_map") or row.get("normal_map"):
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        if row.get("world_tile_m"):
            x, y = row["world_tile_m"]
            mp.inputs["Scale"].default_value = (1.0 / x, 1.0 / x, 1.0 / y)
            nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
        else:
            t = row.get("tiling") or [1, 1]
            mp.inputs["Scale"].default_value = (t[0], t[1], 1.0)
            nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
        vec = mp.outputs["Vector"]

    def tex(path, colour):
        im = _image(path, colour)
        if im is None:
            return None
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = im
        if row.get("world_tile_m"):
            n.projection = "BOX"
            n.projection_blend = 0.2
        nt.links.new(vec, n.inputs["Vector"])
        return n

    base = tex(row["base_map"], True) if row.get("base_map") else None
    if base is not None:
        if colour[:3] != [1, 1, 1]:
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs["Factor"].default_value = 1.0
            nt.links.new(base.outputs["Color"], mix.inputs[6])
            mix.inputs[7].default_value = colour
            nt.links.new(mix.outputs[2], p.inputs["Base Color"])
        else:
            nt.links.new(base.outputs["Color"], p.inputs["Base Color"])
        if row.get("smoothness_from_base_alpha"):
            mul = nt.nodes.new("ShaderNodeMath")
            mul.operation = "MULTIPLY"
            mul.inputs[1].default_value = smooth
            nt.links.new(base.outputs["Alpha"], mul.inputs[0])
            inv = nt.nodes.new("ShaderNodeMath")
            inv.operation = "SUBTRACT"
            inv.inputs[0].default_value = 1.0
            nt.links.new(mul.outputs["Value"], inv.inputs[1])
            nt.links.new(inv.outputs["Value"], p.inputs["Roughness"])
        if row.get("surface") == "cutout":
            nt.links.new(base.outputs["Alpha"], p.inputs["Alpha"])
    if row.get("normal_map"):
        nm_tex = tex(row["normal_map"], False)
        if nm_tex is not None:
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nm.inputs["Strength"].default_value = row.get("normal_strength") or 1.0
            nt.links.new(nm_tex.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], p.inputs["Normal"])
    if row.get("surface") == "transparent":
        p.inputs["Alpha"].default_value = colour[3]
    if row.get("surface") in ("cutout", "transparent"):
        for attr, value in (("surface_render_method", "BLENDED" if row["surface"] == "transparent" else "DITHERED"),
                            ("blend_method", "BLEND" if row["surface"] == "transparent" else "CLIP")):
            if hasattr(m, attr):
                try:
                    setattr(m, attr, value)
                except TypeError:
                    pass
    m["unity_material"] = row["path"]
    m["unity_resources_key"] = row.get("resources_key") or ""
    return m


def load(map_id):
    index = json.load(open(INDEX, encoding="utf-8"))
    entry = next((m for m in index["maps"] if m["id"] == map_id), None)
    if entry is None:
        raise KeyError("%s: not in %s (ids: %s)" % (map_id, INDEX, ", ".join(m["id"] for m in index["maps"])))
    made = {}
    for row in entry["materials"]:
        if entry["prefix"]:
            for slot in row["slots"]:
                made["%s | %s" % (entry["prefix"], slot)] = _build("%s | %s" % (entry["prefix"], slot), row)
        else:
            made[row["name"]] = _build(row["name"], row)
    print("[map materials] %s: %d Blender materials" % (map_id, len(made)))
    return made


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    save = None
    if "--save" in args:
        save = args[args.index("--save") + 1]
        args = args[:args.index("--save")]
    for map_id in args:
        load(map_id)
    if save:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(save))
