"""Royal jewel workshop material library into Unity, without the editor (R1123, 12-22; the menagerie's
rm_unity_materials.py for jw_kit.SLOTS).

    blender -b --factory-startup --python jw_unity_materials.py [-- sand,dust]      (named: only those slots' materials, no textures)

Through the carriage yard's writer, GUIDs fixed by the path (a rerun overwrites the files and keeps the .meta files):
  Assets/Art/RoyalJewelWorkshop/Textures/JW_<Name>_Albedo.png / _Normal.png + .meta
  Assets/Resources/RoyalJewelWorkshop/Materials/JW_<Name>.mat + .meta (URP Lit)
  Assets/Scripts/PawnRush/RoyalJewelWorkshopDressing.Slots.cs - the slot -> material table (do not edit it by hand)
As in jw_kit.preview_materials: tiling 1 / the tile's metres, the slots' normal strengths, the water's tint; the sieve's net
is cut out by JW_Mesh_Mask (put into its albedo's alpha here); glass and the prisms are see-through.
"""
import json, os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
import bpy
import numpy as np
import rcy_unity_materials as ru   # noqa: E402
import jw_kit as k                 # noqa: E402

ROOT = ru.ROOT = k.ROOT
ART, TEX = "Assets/Art/RoyalJewelWorkshop", "Assets/Art/RoyalJewelWorkshop/Textures"
RES, MAT = "Assets/Resources/RoyalJewelWorkshop", "Assets/Resources/RoyalJewelWorkshop/Materials"
SLOTS_CS = "Assets/Scripts/PawnRush/RoyalJewelWorkshopDressing.Slots.cs"
BIG = {"JW_Stone", "JW_Floor", "JW_Marble", "JW_Gold", "JW_Brass", "JW_Steel", "JW_Water", "JW_Whetstone", "JW_GemDust", "JW_Mesh"}
BUMP = {"gold": .4, "carpet": .5, "water": .6}
SEE = {"glass": .16, "prism": .7}
GEMS = "Assets/Resources/RoyalJewelWorkshopFx/Gems"
# 12-25: the raw crystals and the bins' dust have shaders of their own (light goes into them; grains that glint): how much is seen through
RAW = {"raw_rose": .55, "raw_amethyst": .55, "raw_aqua": .55, "raw_clear": .62, "raw_citrine": .55}
# 12-25: lit from within (linear): the lamps' globes, and the ceiling stones where JewelGem.shader does not run
GLOW = {"lamp": (2.6, 2.05, 1.35), "sunstone": (.55, .50, .40)}
MATT = {"crownvelvet"}             # 12-26: cloth that mirrors nothing (the hall's light greyed its red)
KEYS = "  m_ValidKeywords:\n  - _NORMALMAP\n  - _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A\n"


def swap(text, a, b):
    assert a in text, a
    return text.replace(a, b)


def png(path):
    im = bpy.data.images.load(path)
    im.colorspace_settings.name = "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    a = np.array(im.pixels[:], np.float32).reshape(im.size[1], im.size[0], 4)
    bpy.data.images.remove(im)
    return a


def texture(name, kind, size, cutout):
    rel = "%s/%s_%s.png" % (TEX, name, kind)
    src, dst = os.path.join(k.LIB, "%s_%s.png" % (name, kind)), os.path.join(ROOT, rel)
    if cutout and kind == "Albedo":
        a, m = png(src), png(os.path.join(k.LIB, name + "_Mask.png"))
        a[..., 3] = m[..., 0]
        im = bpy.data.images.new("cut", a.shape[1], a.shape[0], alpha=True)
        im.colorspace_settings.name = "Non-Color"
        im.alpha_mode = "CHANNEL_PACKED"
        im.pixels = a.ravel().tolist()
        im.filepath_raw, im.file_format = dst, "PNG"
        im.save()
        bpy.data.images.remove(im)
    else:
        shutil.copyfile(src, dst)
    meta = os.path.join(ROOT, rel + ".meta")
    if not os.path.exists(meta):
        text = ru.texture_meta(ru.guid(rel), kind == "Normal", size)
        if cutout:
            text = swap(text, "mipMapsPreserveCoverage: 0", "mipMapsPreserveCoverage: 1")
        ru.write(rel + ".meta", text)
    return open(meta, encoding="utf-8").read().split("\n")[1].split()[1]


def colour(text, rgb, alpha=1.0):
    for q in ("_BaseColor", "_Color"):
        text = swap(text, "    - %s: {r: 1, g: 1, b: 1, a: 1}\n" % q, "    - %s: {r: %.4f, g: %.4f, b: %.4f, a: %g}\n" % (q, *rgb, alpha))
    return text


def constant_smoothness(text, v):
    return swap(swap(text, "_SmoothnessTextureChannel: 1", "_SmoothnessTextureChannel: 0"), "    - _Smoothness: 1\n", "    - _Smoothness: %g\n" % round(v, 3))


def own_shader(text, name, **floats):
    """The same material on a shader of the workshop's own (its .meta made once, Tools/Generators/mkmeta.py's guid)."""
    guid = open(os.path.join(ROOT, GEMS, name + ".shader.meta"), encoding="utf-8").read().split("\n")[1].split()[1]
    text = swap(swap(text, ru.LIT_GUID, guid), KEYS, "  m_ValidKeywords: []\n")
    text = swap(text, "    - _BumpScale: 1\n", "    - _BumpScale: %g\n" % floats.pop("_BumpScale"))
    return swap(text, "    m_Floats:\n", "    m_Floats:\n" + "".join("    - %s: %g\n" % kv for kv in floats.items()))


def glowing(text, rgb):
    text = swap(text, "  m_ValidKeywords: []\n", "  m_ValidKeywords:\n  - _EMISSION\n") if "  m_ValidKeywords: []\n" in text else swap(text, "  m_ValidKeywords:\n", "  m_ValidKeywords:\n  - _EMISSION\n")
    text = swap(text, "  m_LightmapFlags: 4\n", "  m_LightmapFlags: 2\n")
    return swap(text, "    - _EmissionColor: {r: 0, g: 0, b: 0, a: 1}\n", "    - _EmissionColor: {r: %g, g: %g, b: %g, a: 1}\n" % rgb)


def see_through(text, keys):
    text = swap(text, keys, "  m_ValidKeywords:\n%s  - _SURFACE_TYPE_TRANSPARENT\n" % ("  - _NORMALMAP\n" if "_NORMALMAP" in keys else ""))
    text = swap(text, "  m_CustomRenderQueue: -1\n", "  m_CustomRenderQueue: 3000\n")
    text = swap(text, "    RenderType: Opaque\n", "    RenderType: Transparent\n")
    text = swap(text, "  disabledShaderPasses:\n  - MOTIONVECTORS\n", "  disabledShaderPasses:\n  - MOTIONVECTORS\n  - DepthOnly\n  - SHADOWCASTER\n")
    for a, b in (("_Surface: 0", "_Surface: 1"), ("_SrcBlend: 1", "_SrcBlend: 5"), ("_DstBlend: 0", "_DstBlend: 10"), ("_DstBlendAlpha: 0", "_DstBlendAlpha: 10"),
                 ("_ZWrite: 1", "_ZWrite: 0")):
        text = swap(text, "    - %s\n" % a, "    - %s\n" % b)
    return text


def main(only=()):
    info = {}
    for f in ("jw_textures.json", "jw_extra.json"):
        info.update(json.load(open(os.path.join(k.LIB, f), encoding="utf-8")))
    for rel in (ART, TEX, RES, MAT):
        os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
        ru.folder_meta(rel)
    rows, g = {}, {}
    for key, (tile, hexa, metal, rough) in k.SLOTS.items():
        if key == "sky":                                   # the pictures' own background
            continue
        asset = tile if tile and key not in BUMP and key != "slab" or key in ("gold", "water") else None
        asset = {"slab": "JW_Marble", "carpet": "JW_Carpet", "sand": "JW_GemSand", "sunstone": "JW_Sunstone"}.get(key, asset or tile or "JW_" + key.capitalize())
        rows[key] = asset
        if key == "slab" or only and key not in only:
            continue
        if tile:
            s = info[tile]
            if tile not in g:
                size = 1024 if tile in BIG else 512
                if only:                                    # the textures stand already
                    g[tile] = [open(os.path.join(ROOT, "%s/%s_%s.png.meta" % (TEX, tile, q)), encoding="utf-8").read().split("\n")[1].split()[1] for q in ("Albedo", "Normal")]
            if tile not in g:
                g[tile] = [texture(tile, q, size, bool(s.get("cutout"))) for q in ("Albedo", "Normal")]
            text = ru.material(asset, *g[tile], s["tile"], s["metallic"])
            if key in BUMP:
                text = swap(text, "    - _BumpScale: 1\n", "    - _BumpScale: %g\n" % BUMP[key])
            if key in k.TINT:
                lin = k.TINT[key]
                text = colour(text, [c * 12.92 if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055 for c in lin])
            if key == "sand":
                text = own_shader(text, "JewelSand", _BumpScale=.7, _Glint=1.6, _Grain=22)
            if key in RAW:
                text = own_shader(text, "JewelRaw", _BumpScale=.35, _Clear=RAW[key], _Mirror=.09, _Near=32)
            if s.get("cutout"):
                text = swap(text, KEYS, "  m_ValidKeywords:\n  - _ALPHATEST_ON\n  - _NORMALMAP\n")
                text = swap(swap(text, "  m_CustomRenderQueue: -1\n", "  m_CustomRenderQueue: 2450\n"), "    RenderType: Opaque\n", "    RenderType: TransparentCutout\n")
                text = constant_smoothness(swap(swap(text, "_AlphaClip: 0", "_AlphaClip: 1"), "_Cull: 2", "_Cull: 0"), s["smoothness"])
            if key in SEE:
                text = constant_smoothness(see_through(colour(text, (1, 1, 1), SEE[key]), KEYS), s["smoothness"])
        else:
            rgb = [int(hexa[i:i + 2], 16) / 255 for i in (1, 3, 5)]
            text = swap(ru.material(asset, None, None, 1.0, metal), KEYS, "  m_ValidKeywords: []\n")
            text = colour(constant_smoothness(text, 1 - rough), rgb, SEE.get(key, 1.0))
            if key in SEE:
                text = see_through(text, "  m_ValidKeywords: []\n")
            if key in MATT:
                text = swap(text, "  m_ValidKeywords: []\n", "  m_ValidKeywords:\n  - _ENVIRONMENTREFLECTIONS_OFF\n  - _SPECULARHIGHLIGHTS_OFF\n")
                text = swap(swap(text, "_EnvironmentReflections: 1", "_EnvironmentReflections: 0"), "_SpecularHighlights: 1", "_SpecularHighlights: 0")
        if key in GLOW:
            text = glowing(text, GLOW[key])
        rel = "%s/%s.mat" % (MAT, asset)
        ru.write(rel, text)
        if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
            ru.write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n"
                                    "  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(rel))
        print("JW_MAT", key, "->", asset)
    body = "".join('            { "%s", "%s" },\n' % kv for kv in sorted(rows.items()))
    ru.write(SLOTS_CS, "namespace ChessFight.PawnRush\n{\n"
             "    // Written by ArtSource/PawnRush/RoyalJewelWorkshopModels/jw_unity_materials.py: every model slot\n"
             "    // \"JW | <slot>\" -> Resources/RoyalJewelWorkshop/Materials/<asset>. Do not edit by hand; run the script again.\n"
             "    public sealed partial class RoyalJewelWorkshopDressing\n    {\n"
             "        static readonly System.Collections.Generic.Dictionary<string, string> Slots =\n"
             "            new System.Collections.Generic.Dictionary<string, string>\n        {\n%s        };\n    }\n}\n" % body)
    if not os.path.exists(os.path.join(ROOT, SLOTS_CS + ".meta")):
        ru.write(SLOTS_CS + ".meta", "fileFormatVersion: 2\nguid: %s\nMonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n"
                 "  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(SLOTS_CS))
    print("JW_SLOTS", len(rows))


main(sys.argv[sys.argv.index("--") + 1].split(",") if "--" in sys.argv else ())
