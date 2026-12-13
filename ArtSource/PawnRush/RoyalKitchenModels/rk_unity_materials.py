"""Royal kitchen material library into Unity, without the editor (R1097, 2026-12-13; the portrait gallery's
pg_unity_materials.py, tiled materials only).

    blender -b --factory-startup --python rk_unity_materials.py -- [names]

Through the carriage yard's writer, GUIDs fixed by the path:
  Assets/Art/RoyalKitchen/Textures/RK_<Name>_Albedo.png / _Normal.png + .meta
  Assets/Resources/RoyalKitchen/Materials/RK_<Name>.mat + .meta (URP Lit)
One material a library tile (rk_textures.py): albedo (alpha = smoothness) + normal, tiling = 1 / the tile's metres.
The kitchen's model slots ("RK | brick" -> RK_Brick) come with its kit when the modelling starts; colour-only slots
(aprons, leeks, food) are added then. Never run while Unity is in Play (Editor.log). Existing .meta files are kept.

    blender -b --factory-startup --python rk_unity_materials.py -- extras

(12-14, the user: "유니티에 넣어") the rest of the model slots: rk-mid's food pictures (textures/k2_food, the albedo's
alpha set to 1 - the slot's roughness), rk-north's roast (its alpha already the smoothness), the colour-only slots
(gold, ebony, apron, leather, leek, food, blade, twine: URP Lit with a base colour and a smoothness), and
Assets/Scripts/PawnRush/RoyalKitchenDressing.Slots.cs - the slot -> material table the dressing reads.
"""
import json, os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
import rcy_unity_materials as ru   # noqa: E402

ru.ROOT = ROOT
LIB = os.path.join(HERE, "textures", "library")
ART_REL = "Assets/Art/RoyalKitchen"
TEX_REL = ART_REL + "/Textures"
RES_REL = "Assets/Resources/RoyalKitchen"
MAT_REL = RES_REL + "/Materials"
SMALL = {"RK_Iron", "RK_Brass", "RK_Glaze", "RK_Ivory"}   # plain surfaces: 512 is enough
# 12-14 after rk-mid's first Unity pictures: Unity's reflections show more than Blender's stills did - the hammered copper
# read as scales on the big stock pots and the soup as glass. Normal strength and smoothness in Unity only.
BUMP = {"RK_Copper": .6}
SMOOTH = {"RK_K2_Soup": .5}
# 12-14: slots no exported model uses (scan of the *_lite.blend files) - no Unity material, so no LFS file for them
UNUSED = {"k2 crumb"}


def mat_meta(rel):
    if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
        ru.write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n"
                                "  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(rel))


def texture(src, dst_name, size, normal=False):
    rel = "%s/%s" % (TEX_REL, dst_name)
    shutil.copyfile(src, os.path.join(ROOT, rel))
    meta = os.path.join(ROOT, rel + ".meta")
    if os.path.exists(meta):
        with open(meta, encoding="utf-8") as f:
            return f.read().split("\n")[1].split()[1]
    g = ru.guid(rel)
    ru.write(rel + ".meta", ru.texture_meta(g, normal, size))
    return g


# ------------------------------------------------------------------ 12-14: the rest of the model slots (the user: "유니티에 넣어")

# own textures beside the library: slot -> (asset, folder under textures/, file stem, roughness or None (alpha already
# holds the smoothness), tile metres (1: the shape's own UVs), normal strength)
def _extra_textured():
    sys.path.insert(0, HERE)
    import rk_k2_food as food                  # rk-mid's food table (its own pictures in textures/k2_food/)
    out = {}
    for name, (lib, hexc, rough, tile, nstr) in food.FOOD.items():
        if name in UNUSED:
            continue
        out["RK | " + name] = (lib, "k2_food", lib, rough, tile or 1.0, nstr)
    out["RK | roast"] = ("RK_Roast", "k3", "RK_K3_Roast", None, 1.0, 1.0)     # rk-north's roasts (rk_k3_roast.py)
    return out


def _colour_only():
    """Slots with a colour and no picture: rk_kit.SLOTS' colour-only rows and rk-north's twine."""
    import rk_kit as k
    info = json.load(open(os.path.join(LIB, "rk_textures.json"), encoding="utf-8"))
    out = {}
    for key, (asset, lin, metal, rough) in k.SLOTS.items():
        if asset not in info and not key.startswith("RK | k2 ") and key not in ("RK | roast", "RK | twine"):
            out[key] = (asset, lin, metal, rough)
    out["RK | twine"] = ("RK_Twine", (.62, .46, .26), 0.0, .85)
    return out


def _srgb(c):
    return c * 12.92 if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055


def _with_alpha(src, dst, smooth):
    """The albedo with its alpha set to the smoothness (the library's way: Lit reads it from the albedo's alpha)."""
    import bpy
    im = bpy.data.images.load(src, check_existing=False)
    px = list(im.pixels[:])
    px[3::4] = [smooth] * (len(px) // 4)
    out = bpy.data.images.new("rk_alpha", im.size[0], im.size[1], alpha=True)
    out.pixels = px
    out.filepath_raw = dst
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(im)
    bpy.data.images.remove(out)


def textured_extra(key, spec):
    asset, folder, stem, rough, tile, nstr = spec
    src = os.path.join(HERE, "textures", folder)
    if rough is None:
        ga = texture(os.path.join(src, stem + "_Albedo.png"), asset + "_Albedo.png", 512)
    else:
        rel = "%s/%s_Albedo.png" % (TEX_REL, asset)
        _with_alpha(os.path.join(src, stem + "_Albedo.png"), os.path.join(ROOT, rel), SMOOTH.get(asset, 1.0 - rough))
        meta = os.path.join(ROOT, rel + ".meta")
        if os.path.exists(meta):
            ga = open(meta, encoding="utf-8").read().split("\n")[1].split()[1]
        else:
            ga = ru.guid(rel)
            ru.write(rel + ".meta", ru.texture_meta(ga, False, 512))
    gn = texture(os.path.join(src, stem + "_Normal.png"), asset + "_Normal.png", 512, normal=True)
    rel = "%s/%s.mat" % (MAT_REL, asset)
    text = ru.material(asset, ga, gn, tile, 0.0).replace("    - _BumpScale: 1\n", "    - _BumpScale: %g\n" % nstr)
    ru.write(rel, text)
    mat_meta(rel)
    print("RK_MAT", key, "->", asset, "tile", tile, "normal", nstr, "smooth", "alpha" if rough is None else round(SMOOTH.get(asset, 1 - rough), 3))


def colour_only(key, spec):
    asset, lin, metal, rough = spec
    r, g, b = (_srgb(c) for c in lin[:3])
    text = ru.material(asset, None, None, 1.0, metal)
    text = text.replace("  m_ValidKeywords:\n  - _NORMALMAP\n  - _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A\n", "  m_ValidKeywords: []\n")
    text = text.replace("    - _SmoothnessTextureChannel: 1\n", "    - _SmoothnessTextureChannel: 0\n")
    text = text.replace("    - _Smoothness: 1\n", "    - _Smoothness: %g\n" % round(1 - rough, 3))
    text = text.replace("    - _BaseColor: {r: 1, g: 1, b: 1, a: 1}\n", "    - _BaseColor: {r: %.4f, g: %.4f, b: %.4f, a: 1}\n" % (r, g, b))
    text = text.replace("    - _Color: {r: 1, g: 1, b: 1, a: 1}\n", "    - _Color: {r: %.4f, g: %.4f, b: %.4f, a: 1}\n" % (r, g, b))
    assert "_NORMALMAP" not in text and "_Smoothness: 1\n" not in text
    rel = "%s/%s.mat" % (MAT_REL, asset)
    ru.write(rel, text)
    mat_meta(rel)
    print("RK_MAT", key, "->", asset, "colour", "%.3f %.3f %.3f" % (r, g, b), "metal", metal, "smooth", round(1 - rough, 3))


SLOTS_CS = "Assets/Scripts/PawnRush/RoyalKitchenDressing.Slots.cs"


def slots_table():
    """Every slot -> its material asset, for the dressing (written here so it never drifts from the materials)."""
    import rk_kit as k
    info = json.load(open(os.path.join(LIB, "rk_textures.json"), encoding="utf-8"))
    rows = {}
    for key, row in k.SLOTS.items():
        if row[0] in info:
            rows[key] = row[0]
    rows.update({key: spec[0] for key, spec in _extra_textured().items()})
    rows.update({key: spec[0] for key, spec in _colour_only().items()})
    for key, asset in rows.items():
        if not os.path.exists(os.path.join(ROOT, MAT_REL, asset + ".mat")):
            raise RuntimeError("slots_table: %s -> %s has no material" % (key, asset))
    body = "".join('            { "%s", "%s" },\n' % (key[5:], asset) for key, asset in sorted(rows.items()))
    cs = ("namespace ChessFight.PawnRush\n{\n"
          "    // Written by ArtSource/PawnRush/RoyalKitchenModels/rk_unity_materials.py (the main chat's): every model slot\n"
          "    // \"RK | <slot>\" -> Resources/RoyalKitchen/Materials/<asset>. Do not edit by hand; run the script again.\n"
          "    public sealed partial class RoyalKitchenDressing\n    {\n"
          "        static readonly System.Collections.Generic.Dictionary<string, string> Slots =\n"
          "            new System.Collections.Generic.Dictionary<string, string>\n        {\n%s        };\n    }\n}\n" % body)
    ru.write(SLOTS_CS, cs)
    if not os.path.exists(os.path.join(ROOT, SLOTS_CS + ".meta")):
        ru.write(SLOTS_CS + ".meta", "fileFormatVersion: 2\nguid: %s\nMonoImporter:\n  externalObjects: {}\n"
                 "  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n"
                 "  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(SLOTS_CS))
    print("RK_SLOTS", len(rows), "->", SLOTS_CS)


def extras():
    for key, spec in sorted(_extra_textured().items()):
        textured_extra(key, spec)
    for key, spec in sorted(_colour_only().items()):
        colour_only(key, spec)
    slots_table()


def main(names):
    info = json.load(open(os.path.join(LIB, "rk_textures.json"), encoding="utf-8"))
    for rel in (ART_REL, TEX_REL, RES_REL, MAT_REL):
        os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
        ru.folder_meta(rel)
    for name in names or sorted(info):
        spec = info[name]
        size = 512 if name in SMALL else 1024
        ga = texture(os.path.join(LIB, name + "_Albedo.png"), name + "_Albedo.png", size)
        gn = texture(os.path.join(LIB, name + "_Normal.png"), name + "_Normal.png", size, normal=True)
        rel = "%s/%s.mat" % (MAT_REL, name)
        text = ru.material(name, ga, gn, spec["tile"], spec["metallic"])
        if name in BUMP:
            text = text.replace("    - _BumpScale: 1\n", "    - _BumpScale: %g\n" % BUMP[name])
        ru.write(rel, text)
        mat_meta(rel)
        print("RK_MAT", name, "tile", spec["tile"], "metallic", spec["metallic"], "max", size)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if a and a[0] == "extras":
        extras()
    else:
        main([n for n in a[0].split(",") if n] if a else [])
