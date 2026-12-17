"""Royal portrait gallery material library into Unity, without the editor (G0, pg-floor, 2026-12-11).

    blender -b --factory-startup --python pg_unity_materials.py -- [names]

Through the carriage yard's writer (as bh_unity_materials.py), GUIDs fixed by the path:
  Assets/Art/PortraitGallery/Textures/PG_<Name>_*.png + .meta
  Assets/Resources/PortraitGallery/Materials/PG_<Name>.mat + .meta (URP Lit)
One material a pg_kit slot ("PG | gold" -> PG_Gold), drawn by PortraitGalleryDressing:
  - the twelve PG_T1 tiles (pg_textures.py): albedo (alpha = smoothness) + normal, tiling = 1 / the tile's metres;
    PG_Mesh cut out on its alpha, two-sided;
  - UVs kept (pg_kit.KEEP_UVS): PG_Canvas (the portrait atlas, pg_canvas.py), PG_People (the user's Tripo people's own
    maps, taken out of the GLB here), PG_Wall (the baked bay, clamped) and PG_WallCloth (its cloth tile; the wall's UVs
    already count tiles) - tiling 1, smoothness a number;
  - colour only: PG_Brass, PG_Cloth, PG_Paint (pg_kit's colours); PG_Glass clear and transparent.
Never run while Unity is in Play (Editor.log). Existing .meta files are kept (their GUIDs stay).
"""
import json, os, shutil, sys
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
sys.path.insert(0, os.path.join(HERE, "..", "RoyalLibraryModels"))
import rcy_unity_materials as ru   # noqa: E402
import rl_unity_materials as rlm   # noqa: E402  (write_glass)
import pg_kit as k                 # noqa: E402

ru.ROOT = ROOT
rlm.ROOT = ROOT
LIB = os.path.join(HERE, "textures", "library")
ART_REL = "Assets/Art/PortraitGallery"
TEX_REL = ART_REL + "/Textures"
RES_REL = "Assets/Resources/PortraitGallery"
MAT_REL = RES_REL + "/Materials"
rlm.MAT_REL = MAT_REL
rlm.GLASS = {"PG_Glass": (.85, .9, 1.0, .22, .95, False)}
SMALL = {"PG_Ivory", "PG_Ebony", "PG_Mesh", "PG_Iron", "PG_CrateIron"}
PEOPLE_GLB = os.path.join(HERE, "people_src", "pg_people_tripo_a13_four.glb")
# UVs kept: name -> ((albedo file, normal file or None), max size, smoothness, metallic, clamp)
KEPT = {
    "PG_Canvas": ((os.path.join(HERE, "canvas", "pg_canvas_atlas.png"), None), 4096, .45, 0.0, True),
    "PG_People": ((os.path.join(HERE, "people_src", "pg_people_basecolor.png"),
                   os.path.join(HERE, "people_src", "pg_people_normal.png")), 2048, .35, 0.0, True),
    # the G6 crank servant: the people's mesh with pg-top's black base colour; the normal is PG_People's own texture
    "PG_PeopleDark": ((os.path.join(HERE, "g6_src", "pg_g6_servant_basecolor.png"), None), 2048, .35, 0.0, True),
    # G5 white rook worker (pg-air, 12-12): its own Tripo maps; Tripo's roughness/metal map is not used (one smoothness)
    "PG_PeopleRook": ((os.path.join(HERE, "people_src", "pg_people_rook_basecolor.png"),
                       os.path.join(HERE, "people_src", "pg_people_rook_normal.png")), 2048, .35, 0.0, True),
    "PG_Wall": ((os.path.join(HERE, "wall_src", "pg_wall_basecolor.png"),
                 os.path.join(HERE, "wall_src", "pg_wall_normal.png")), 4096, .3, 0.0, True),
    "PG_WallCloth": ((os.path.join(HERE, "wall_src", "pg_wall_cloth_basecolor.png"),
                      os.path.join(HERE, "wall_src", "pg_wall_cloth_normal.png")), 512, .15, 0.0, False),
}
COLOURED = ("PG_Brass", "PG_Cloth", "PG_Paint", "PG_Shavings")   # PG_Sandstone: the stone tile since 12-13 (pg_textures)


def mat_meta(rel):
    if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
        ru.write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n"
                                "  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(rel))


def texture(src, dst_name, size, normal=False, clamp=False):
    rel = "%s/%s" % (TEX_REL, dst_name)
    shutil.copyfile(src, os.path.join(ROOT, rel))
    meta = os.path.join(ROOT, rel + ".meta")
    if os.path.exists(meta):
        with open(meta, encoding="utf-8") as f:
            return f.read().split("\n")[1].split()[1]
    g = ru.guid(rel)
    text = ru.texture_meta(g, normal, size)
    if clamp:
        text = text.replace("    wrapU: 0\n    wrapV: 0\n", "    wrapU: 1\n    wrapV: 1\n")
    ru.write(rel + ".meta", text)
    return g


def swap(mat, pairs):
    for a, b in pairs:
        assert mat.count(a) == 1, a
        mat = mat.replace(a, b)
    return mat


def constant_smoothness(mat, smooth, normal):
    kw = "  - _NORMALMAP\n" if normal else ""
    return swap(mat, [("  - _NORMALMAP\n  - _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A\n", kw),
                      ("    - _SmoothnessTextureChannel: 1\n", "    - _SmoothnessTextureChannel: 0\n"),
                      ("    - _Smoothness: 1\n", "    - _Smoothness: %g\n" % smooth)])


def save(name, mat):
    rel = "%s/%s.mat" % (MAT_REL, name)
    ru.write(rel, mat)
    mat_meta(rel)


def people_maps():
    """The people GLB's base colour and normal, out to PNG (once)."""
    alb, nrm = KEPT["PG_People"][0]
    if os.path.exists(alb) and os.path.exists(nrm):
        return
    bpy.ops.import_scene.gltf(filepath=PEOPLE_GLB)
    for m in bpy.data.materials:
        if not m.use_nodes:
            continue
        p = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if p is None:
            continue
        for sock, path in (("Base Color", alb), ("Normal", nrm)):
            link = p.inputs[sock].links[0] if p.inputs[sock].links else None
            node = link.from_node if link else None
            if node is not None and node.type == "NORMAL_MAP":
                node = node.inputs["Color"].links[0].from_node
            if node is not None and node.type == "TEX_IMAGE" and not os.path.exists(path):
                im = node.image
                im.filepath_raw = path
                im.file_format = "PNG"
                im.save()
    assert os.path.exists(alb) and os.path.exists(nrm), "people maps not found in the GLB"


def main(names):
    info = json.load(open(os.path.join(LIB, "pg_textures.json"), encoding="utf-8"))
    for rel in (ART_REL, TEX_REL, RES_REL, MAT_REL):
        os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
        ru.folder_meta(rel)
    everything = sorted(info) + sorted(KEPT) + list(COLOURED) + ["PG_Glass"]
    for name in names or everything:
        if name == "PG_Glass":
            rlm.write_glass(name)
            continue
        if name in COLOURED:
            row = next(v for v in k.SLOTS.values() if v[0] == name)
            r, g, b, _ = row[1]
            mat = constant_smoothness(ru.material(name, None, None, 1.0, row[2]), 1 - row[3], False)
            mat = swap(mat, [("    - _BaseColor: {r: 1, g: 1, b: 1, a: 1}\n", "    - _BaseColor: {r: %g, g: %g, b: %g, a: 1}\n" % (r, g, b)),
                             ("    - _Color: {r: 1, g: 1, b: 1, a: 1}\n", "    - _Color: {r: %g, g: %g, b: %g, a: 1}\n" % (r, g, b))])
            save(name, mat)
            print("PG_MAT", name, "colour", (round(r, 3), round(g, 3), round(b, 3)))
            continue
        if name in KEPT:
            (alb, nrm), size, smooth, metal, clamp = KEPT[name]
            if name == "PG_People":
                people_maps()
            ga = texture(alb, name + "_Albedo.png", size, clamp=clamp)
            gn = texture(nrm, name + "_Normal.png", size, normal=True, clamp=clamp) if nrm else None
            if name == "PG_PeopleDark":        # shares PG_People's normal map (written first, sorted order)
                with open(os.path.join(ROOT, TEX_REL, "PG_People_Normal.png.meta"), encoding="utf-8") as f:
                    gn = f.read().split("\n")[1].split()[1]
            save(name, constant_smoothness(ru.material(name, ga, gn, 1.0, metal), smooth, gn is not None))
            print("PG_MAT", name, "kept UVs, max", size)
            continue
        spec = info[name]
        size = 512 if name in SMALL else 1024
        ga = texture(os.path.join(LIB, name + "_Albedo.png"), name + "_Albedo.png", size)
        gn = texture(os.path.join(LIB, name + "_Normal.png"), name + "_Normal.png", size, normal=True)
        mat = ru.material(name, ga, gn, spec["tile"], spec["metallic"])
        if spec.get("alpha") == "cutout":      # the wire: alpha test, both sides, smoothness a number
            mat = constant_smoothness(mat, spec["smoothness"], True)
            mat = swap(mat, [("  m_ValidKeywords:\n  - _NORMALMAP\n", "  m_ValidKeywords:\n  - _ALPHATEST_ON\n  - _NORMALMAP\n"),
                             ("    - _AlphaClip: 0\n", "    - _AlphaClip: 1\n"), ("    - _Cull: 2\n", "    - _Cull: 0\n"),
                             ("  m_CustomRenderQueue: -1\n", "  m_CustomRenderQueue: 2450\n"),
                             ("    RenderType: Opaque\n", "    RenderType: TransparentCutout\n")])
        save(name, mat)
        print("PG_MAT", name, "tile", spec["tile"], "metallic", spec["metallic"], "max", size)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    main([n for n in a[0].split(",") if n] if a else [])
