"""Royal menagerie material library into Unity, without the editor (R1121, 2026-12-21, the test piece). The clock
tower's ct_unity_materials.py for rm_kit.SLOTS.

    blender -b --factory-startup --python rm_unity_materials.py

Through the carriage yard's writer, GUIDs fixed by the path (a rerun overwrites the files and keeps the .meta files):
  Assets/Art/RoyalMenagerie/Textures/RM_<Name>_Albedo.png / _Normal.png + .meta
  Assets/Resources/RoyalMenagerie/Materials/RM_<Name>.mat + .meta (URP Lit)
  Assets/Scripts/PawnRush/RoyalMenagerieDressing.Slots.cs - the slot -> material table the dressing reads (do not edit
  it by hand).
A library tile (rm_textures.py): albedo (alpha = smoothness) + normal, tiling = 1 / the tile's metres. RM_Water is not
written (the pond takes a water shader in Unity).
"""
import json, os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
import rcy_unity_materials as ru   # noqa: E402

ru.ROOT = ROOT
LIB = os.path.join(HERE, "textures", "library")
ART_REL = "Assets/Art/RoyalMenagerie"
TEX_REL = ART_REL + "/Textures"
RES_REL = "Assets/Resources/RoyalMenagerie"
MAT_REL = RES_REL + "/Materials"
SMALL = {"RM_Mint", "RM_Lavender", "RM_Stripes", "RM_Iron"}   # plain surfaces: 512 is enough
CUTOUT = set()
# The bevelled masonry wears Assets/Shaders/URP/LitSteady.shader: URP Lit whose reflections do not sparkle on bevels thinner
# than a pixel (12-22: the wall joints were bright broken lines from afar, PLAN.md 16-8)
STEADY = {"RM_Panel", "RM_Marble", "RM_Stone", "RM_Mint", "RM_Inset"}
STEADY_GUID = "6469a8ad18f90ca343efde3ec28482cb"
# The smooth metal wears Assets/Shaders/URP/LitGlint.shader: URP Lit with a ceiling on one pixel's brightness (12-23: the
# sun's mirror point on it was hundreds of times white, Docs/PawnRush/Checks/R1121_Glare/NOTES.md)
GLINT = {"RM_Gold", "RM_Gilt", "RM_Iron"}
GLINT_GUID = "6eab6ec6455949b9b17361150e26955a"
SKIP = {"RM_Water"}
LENS_ALPHA = .22
SLOTS_CS = "Assets/Scripts/PawnRush/RoyalMenagerieDressing.Slots.cs"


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


def _srgb(c):
    return c * 12.92 if c <= .0031308 else 1.055 * c ** (1 / 2.4) - .055


def _cutout(text, smooth):
    """URP Lit alpha-clipped, both sides, smoothness from the constant (the albedo's alpha is the opacity)."""
    text = text.replace("  m_ValidKeywords:\n  - _NORMALMAP\n  - _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A\n",
                        "  m_ValidKeywords:\n  - _ALPHATEST_ON\n  - _NORMALMAP\n")
    text = text.replace("  m_CustomRenderQueue: -1\n", "  m_CustomRenderQueue: 2450\n")
    text = text.replace("    RenderType: Opaque\n", "    RenderType: TransparentCutout\n")
    for a, b in (("_AlphaClip: 0", "_AlphaClip: 1"), ("_Cull: 2", "_Cull: 0"), ("_SmoothnessTextureChannel: 1", "_SmoothnessTextureChannel: 0"),
                 ("_Smoothness: 1", "_Smoothness: %g" % round(smooth, 3))):
        assert "    - %s\n" % a in text, a
        text = text.replace("    - %s\n" % a, "    - %s\n" % b)
    return text


def library(info):
    for rel in (ART_REL, TEX_REL, RES_REL, MAT_REL):
        os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
        ru.folder_meta(rel)
    for name in sorted(n for n in info if n not in SKIP):
        spec = info[name]
        size = 512 if name in SMALL else 1024
        ga = texture(os.path.join(LIB, name + "_Albedo.png"), name + "_Albedo.png", size)
        gn = texture(os.path.join(LIB, name + "_Normal.png"), name + "_Normal.png", size, normal=True)
        rel = "%s/%s.mat" % (MAT_REL, name)
        text = ru.material(name, ga, gn, spec["tile"], spec["metallic"])
        if name in CUTOUT or spec.get("cutout"):
            text = _cutout(text, spec["smoothness"])
        if name in STEADY:
            assert text.count(ru.LIT_GUID) == 1, name
            text = text.replace(ru.LIT_GUID, STEADY_GUID)
        if name in GLINT:
            assert text.count(ru.LIT_GUID) == 1, name
            text = text.replace(ru.LIT_GUID, GLINT_GUID)
        ru.write(rel, text)
        mat_meta(rel)
        print("RM_MAT", name, "tile", spec["tile"], "metallic", spec["metallic"], "max", size,
              "cutout" if name in CUTOUT or spec.get("cutout") else "")


def colour_only(key, asset, lin, metal, rough, alpha=1.0):
    r, g, b = (_srgb(c) for c in lin[:3])
    text = ru.material(asset, None, None, 1.0, metal)
    text = text.replace("  m_ValidKeywords:\n  - _NORMALMAP\n  - _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A\n", "  m_ValidKeywords: []\n")
    text = text.replace("    - _SmoothnessTextureChannel: 1\n", "    - _SmoothnessTextureChannel: 0\n")
    text = text.replace("    - _Smoothness: 1\n", "    - _Smoothness: %g\n" % round(1 - rough, 3))
    text = text.replace("    - _BaseColor: {r: 1, g: 1, b: 1, a: 1}\n", "    - _BaseColor: {r: %.4f, g: %.4f, b: %.4f, a: %g}\n" % (r, g, b, alpha))
    text = text.replace("    - _Color: {r: 1, g: 1, b: 1, a: 1}\n", "    - _Color: {r: %.4f, g: %.4f, b: %.4f, a: %g}\n" % (r, g, b, alpha))
    if alpha < 1.0:                                   # transparent, alpha blended, no depth write, both sides
        text = text.replace("  m_ValidKeywords: []\n", "  m_ValidKeywords:\n  - _SURFACE_TYPE_TRANSPARENT\n")
        text = text.replace("  m_CustomRenderQueue: -1\n", "  m_CustomRenderQueue: 3000\n")
        text = text.replace("    RenderType: Opaque\n", "    RenderType: Transparent\n")
        text = text.replace("  disabledShaderPasses:\n  - MOTIONVECTORS\n",
                            "  disabledShaderPasses:\n  - MOTIONVECTORS\n  - DepthOnly\n  - SHADOWCASTER\n")
        for was, now in (("_Surface: 0", "_Surface: 1"), ("_SrcBlend: 1", "_SrcBlend: 5"), ("_DstBlend: 0", "_DstBlend: 10"),
                     ("_DstBlendAlpha: 0", "_DstBlendAlpha: 10"), ("_ZWrite: 1", "_ZWrite: 0"), ("_Cull: 2", "_Cull: 0"),
                     # 12-20 (user: "렌즈 투명도 적용 해"): reflections fade with alpha too, or the sky in them
                     # made the clear lens a white mirror
                     ("_BlendModePreserveSpecular: 1", "_BlendModePreserveSpecular: 0")):
            assert "    - %s\n" % was in text, was
            text = text.replace("    - %s\n" % was, "    - %s\n" % now)
    assert "_NORMALMAP" not in text and "_Smoothness: 1\n" not in text
    rel = "%s/%s.mat" % (MAT_REL, asset)
    ru.write(rel, text)
    mat_meta(rel)
    print("RM_MAT", key, "->", asset, "colour", "%.3f %.3f %.3f" % (r, g, b), "metal", metal, "smooth", round(1 - rough, 3),
          "alpha", alpha)


def slots_table(rows):
    for key, asset in rows.items():
        if not os.path.exists(os.path.join(ROOT, MAT_REL, asset + ".mat")):
            raise RuntimeError("slots_table: %s -> %s has no material" % (key, asset))
    body = "".join('            { "%s", "%s" },\n' % (key[5:], asset) for key, asset in sorted(rows.items()))
    cs = ("namespace ChessFight.PawnRush\n{\n"
          "    // Written by ArtSource/PawnRush/RoyalMenagerieModels/rm_unity_materials.py: every model slot\n"
          "    // \"RM | <slot>\" -> Resources/RoyalMenagerie/Materials/<asset>. Do not edit by hand; run the script again.\n"
          "    public sealed partial class RoyalMenagerieDressing\n    {\n"
          "        static readonly System.Collections.Generic.Dictionary<string, string> Slots =\n"
          "            new System.Collections.Generic.Dictionary<string, string>\n        {\n%s        };\n    }\n}\n" % body)
    ru.write(SLOTS_CS, cs)
    if not os.path.exists(os.path.join(ROOT, SLOTS_CS + ".meta")):
        ru.write(SLOTS_CS + ".meta", "fileFormatVersion: 2\nguid: %s\nMonoImporter:\n  externalObjects: {}\n"
                 "  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n"
                 "  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(SLOTS_CS))
    print("RM_SLOTS", len(rows), "->", SLOTS_CS)


def main():
    import rm_kit as k
    info = json.load(open(os.path.join(LIB, "rm_textures.json"), encoding="utf-8"))
    library(info)
    rows = {}
    for key, (asset, lin, metal, rough) in k.SLOTS.items():
        if asset in info:
            rows[key] = asset
        else:
            colour_only(key, asset, lin, metal, rough)
            rows[key] = asset
    slots_table(rows)


if __name__ == "__main__":
    main()
