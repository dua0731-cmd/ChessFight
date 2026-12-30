"""Royal alchemy lab (R1122): the baked materials into Unity without the editor, 2026-12-29.

    "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" al_unity_materials.py AL_Iron,AL_Gold,...

Through the carriage yard's writer (rcy_unity_materials.py), GUIDs fixed by the path; .meta files that stand are kept:
  Assets/Art/RoyalAlchemyLab/Textures/<name>_Albedo.png (smoothness in alpha) / _Normal.png
  Assets/Resources/RoyalAlchemyLab/Materials/<name>.mat, on ChessFight/AlchemyLit (al_unity_shader.py)
An FBX slot has the material's own name, so there is no table of slots. The crystals (al_gems.py's pictures: LIT of the room's light, OWN of
their own), the glass (by facing, AlchemyGlass) and what only shines (AlchemyGlow) have none in the library. AL_UNITY_ROOT: write
under another folder.
"""
import json, os, re, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
import rcy_unity_materials as ru  # noqa: E402

ROOT = ru.ROOT = os.environ.get("AL_UNITY_ROOT") or os.path.abspath(os.path.join(HERE, "..", "..", ".."))
LIB = os.path.join(HERE, "textures", "library")
ART, RES = "Assets/Art/RoyalAlchemyLab", "Assets/Resources/RoyalAlchemyLab"
SHADER = ru.guid(ART + "/Shaders/AlchemyLit.shader")
GLOW = {"AL_LeadSheet": (1.0, .36, .045), "AL_GoldSheet": (1.0, .36, .045), "AL_SilverSheet": (.55, .72, 1.0), "AL_Verdigris": (.05, 1.0, .28),
        "AL_FloorSilver": (.62, .78, 1.0), "AL_FloorGold": (1.0, .50, .07), "AL_FloorGreen": (.05, .80, .30)}      # linear, as in al_test_pieces.shaded

GLINT = {"AL_SilverSheet": 1.0, "AL_Verdigris": 1.0, "AL_GoldSheet": .55, "AL_FloorSilver": 1.0, "AL_FloorGold": 1.0, "AL_FloorGreen": 1.0}                              # AlchemyZone.hlsl's AlchemyGlint
GEMS = {"AL_Topaz": (.42, .52), "AL_Cinnabar": (.42, .50), "AL_Vitriol": (.42, .46), "AL_Quartz": (.62, .52), "AL_Sulphur": (.46, .42), "AL_Ore": (.85, .10), "AL_SaltCrystal": (.42, .42)}       # al_gems.LIT, OWN
GLASS = {"AL_FlaskGlass": (.99, .82, .44), "AL_FlaskSilver": (.86, .92, 1.0), "AL_FlaskEmerald": (.30, .90, .56), "AL_ClearGlass": (.90, .90, .92)}                                          # al_flask.TINT, al_props.clear_glass
SHINE = {"AL_Melt": 1.4, "AL_FlaskGold": .95, "AL_FlaskPour": 1.15, "AL_Flow": 1.35, "AL_DrinkSilver": .95, "AL_DrinkEmerald": .95}
HUE = {"AL_DrinkSilver": (.80, .90, 1.05), "AL_DrinkEmerald": (.05, .95, .40)}                                       # AlchemyGlow's _Hue, linear
AIR = {"AL_Mist": ("AlchemyMist", {"_Dense": 1.1, "_Cover": .57, "_Steps": 6}), "AL_Wisp": ("AlchemyWisp", {"_Thick": .55}),
       "AL_Motes": ("AlchemyMotes", {"_Glow": 7}), "AL_Plume": ("AlchemyPlume", {"_Thick": .85}),
       "AL_Charge": ("AlchemyCharge", {"_Glow": 1.6}), "AL_Puff": ("AlchemyPuff", {"_Thick": .6, "_Glow": 5}),
       "AL_Liquid": ("AlchemyLiquid", {"_Glow": .9, "_Thick": 1}),       # RoyalAlchemyLabDressing.Air.cs, .Charge.cs, .Draught.cs
       "AL_Jet": ("AlchemyJet", {"_Thick": .8, "_Glow": 1}), "AL_Speck": ("AlchemySpeck", {"_Glow": 3}), "AL_Molten": ("AlchemyMolten", {"_Glow": 1}),
       "AL_Boil": ("AlchemyBoil", {"_Glow": 1}), "AL_SteamRing": ("AlchemyRing", {"_Thick": .95}), "AL_Mark": ("AlchemyMark", {"_Glow": 1.6}),   # .Devices.cs
       "AL_Jump": ("AlchemyJump", {"_Thick": .86, "_Glow": 1}), "AL_JumpScreen": ("AlchemyJumpScreen", {"_Thick": .8, "_Glow": 1})}  # .Jumps.cs, RoyalAlchemyLabJumpScreen.cs
SAME = {"AL_SilverSheet": "AL_Argent", "AL_GoldSheet": "AL_Aurum", "AL_Verdigris": "AL_Emerald"}                       # al_mineral.py's pictures on the sheets' slots


def must(text, a, b):
    assert a in text, a
    return text.replace(a, b)


def other(name):
    """A crystal, glass or light: the common .mat with what it has not taken out."""
    g, pic = "0" * 32, "%s/Textures/%s.png" % (ART, name)
    if name not in SHINE:
        shutil.copyfile(os.path.join(HERE, "textures", name + ".png"), os.path.join(ROOT, pic))
        g = ru.guid(pic)
        if not os.path.exists(os.path.join(ROOT, pic + ".meta")):
            meta = ru.texture_meta(g, False, 1024 if name in GEMS else 512)
            ru.write(pic + ".meta", must(meta, "    wrapU: 0\n    wrapV: 0\n", "    wrapU: 1\n    wrapV: 1\n") if name in GLASS else meta)
    shader = SHADER if name in GEMS else ru.guid(ART + "/Shaders/%s.shader" % ("AlchemyGlass" if name in GLASS else "AlchemyFlow" if name in ("AL_Flow", "AL_FlaskPour") else "AlchemyGlow"))
    text = ru.material(name, g, g, 1.0, 0.0, shader)
    text = text.replace("{fileID: 2800000, guid: %s, type: 3}" % ("0" * 32), "{fileID: 0}")
    text = must(text, ru.tex_env("_BumpMap", g, 1.0) if name not in SHINE else "    - _BumpMap:", ru.tex_env("_BumpMap") if name not in SHINE else "    - _BumpMap:")
    keys = "  m_ValidKeywords:\n  - _NORMALMAP\n  - _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A\n"
    if name in GEMS:
        lit, own = GEMS[name]
        text = must(text, keys, "  m_ValidKeywords:\n  - _ENVIRONMENTREFLECTIONS_OFF\n  - _SPECULARHIGHLIGHTS_OFF\n")
        text = must(text, "    - _BaseColor: {r: 1, g: 1, b: 1, a: 1}\n", "    - _BaseColor: {r: %g, g: %g, b: %g, a: 1}\n" % ((lin(lit),) * 3))
        text = must(must(text, "    - _SpecularHighlights: 1\n", "    - _SpecularHighlights: 0\n"), "    - _EnvironmentReflections: 1\n", "    - _EnvironmentReflections: 0\n")
        text = must(text, "    - _Smoothness: 1\n", "    - _Smoothness: 0.4\n")
        return must(text, "    - _BumpScale: 1\n", "    - _BumpScale: 1\n    - _ClearCoatMask: %g\n" % (own / lit))
    text = must(text, keys, "  m_ValidKeywords: []\n")
    text = must(text, "    - _BumpScale: 1\n", "    - _BumpScale: 1\n    - _Glow: %g\n" % SHINE.get(name, .95))
    if name in HUE:
        text = must(text, "    - _SpecColor:", "    - _Hue: {r: %g, g: %g, b: %g, a: 1}\n    - _SpecColor:" % tuple(lin(v) for v in HUE[name]))
    if name in GLASS:
        text = must(text, "    RenderType: Opaque\n", "    RenderType: Transparent\n")
        text = must(text, "    - _SpecColor:", "    - _Tint: {r: %g, g: %g, b: %g, a: 1}\n    - _SpecColor:" % tuple(lin(v) for v in GLASS[name]))
    return text


def standing(rel):
    """The GUID of the .meta that stands (the jump's two were made without this script), else the path's."""
    at = os.path.join(ROOT, rel + ".meta")
    return re.search(r"guid: (\w+)", open(at, encoding="utf-8").read()).group(1) if os.path.exists(at) else ru.guid(rel)


def air(name):
    """The smoke and sparks: AL_Smoke's four noises (al_mineral.py; numbers, not colours) and the shader's own floats."""
    rel = "%s/Textures/AL_Smoke.png" % ART
    if os.path.exists(os.path.join(LIB, "AL_Smoke.png")):       # (the library is not in the repository; without it the picture in Unity stands)
        shutil.copyfile(os.path.join(LIB, "AL_Smoke.png"), os.path.join(ROOT, rel))
    if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
        ru.write(rel + ".meta", must(ru.texture_meta(ru.guid(rel), False, 512), "    sRGBTexture: 1\n", "    sRGBTexture: 0\n"))
    shader, floats = AIR[name]
    text = ru.material(name, None, None, 1.0, 0.0, standing(ART + "/Shaders/%s.shader" % shader))
    text = must(text, "  m_ValidKeywords:\n  - _NORMALMAP\n  - _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A\n", "  m_ValidKeywords: []\n")
    text = must(text, "    RenderType: Opaque\n", "    RenderType: Transparent\n")
    if name not in ("AL_Motes", "AL_Speck", "AL_Molten", "AL_Boil", "AL_Mark"):
        text = must(text, "    - _SpecGlossMap:", ru.tex_env("_Smoke", ru.guid(rel)) + "    - _SpecGlossMap:")
    return must(text, "    - _BumpScale: 1\n", "    - _BumpScale: 1\n" + "".join("    - %s: %g\n" % kv for kv in floats.items()))


def finish(name, text):
    rel = "%s/Materials/%s.mat" % (RES, name)
    ru.write(rel, text)
    if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
        ru.write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n"
                                "  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(rel))


def lin(v):
    """A colour in a .mat is sRGB: the number whose linear value is v."""
    return 12.92 * v if v <= .0031308 else 1.055 * v ** (1 / 2.4) - .055


def main(names):
    info = json.load(open(os.path.join(LIB, "al_textures.json"), encoding="utf-8"))
    for rel in (ART, ART + "/Textures", RES, RES + "/Materials"):
        os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
        ru.folder_meta(rel)
    for name in names:
        if name in AIR:
            finish(name, air(name))
            print("AL_MAT", name)
            continue
        if name in GEMS or name in GLASS or name in SHINE:
            finish(name, other(name))
            print("AL_MAT", name)
            continue
        g, src = [], SAME.get(name, name)
        for kind in ("Albedo", "Normal"):
            rel = "%s/Textures/%s_%s.png" % (ART, src, kind)
            shutil.copyfile(os.path.join(LIB, "%s_%s.png" % (src, kind)), os.path.join(ROOT, rel))
            g.append(ru.guid(rel))
            if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
                ru.write(rel + ".meta", ru.texture_meta(g[-1], kind == "Normal", info[src]["size"]))
        text = ru.material(name, *g, info[src]["tile"], info[src]["metallic"], SHADER)
        if name in GLOW:
            a = "    - _EmissionColor: {r: 0, g: 0, b: 0, a: 1}\n"
            assert a in text
            text = text.replace(a, "    - _EmissionColor: {r: %g, g: %g, b: %g, a: 1}\n" % GLOW[name])
        if name in GLINT:
            text = must(text, "    - _BumpScale: 1\n", "    - _BumpScale: 1\n    - _ClearCoatSmoothness: %g\n" % GLINT[name])
        finish(name, text)
        print("AL_MAT", name, info[src]["tile"], info[src]["metallic"])


if __name__ == "__main__":
    main(sys.argv[1].split(","))
