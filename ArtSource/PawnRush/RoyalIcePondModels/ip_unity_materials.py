"""Royal ice pond material library into Unity, without the editor (R1120, 2026-12-21; the user "확인, 다음 단계" after the
baked tiles). The clock tower's ct_unity_materials.py for ip_kit.SLOTS.

    blender -b --factory-startup --python ip_unity_materials.py

Through the carriage yard's writer, GUIDs fixed by the path (a rerun overwrites the files and keeps the .meta files):
  Assets/Art/RoyalIcePond/Textures/IP_<Name>_Albedo.png / _Normal.png + .meta
  Assets/Resources/RoyalIcePond/Materials/IP_<Name>.mat + .meta (URP Lit: albedo, alpha = smoothness, normal; tiling =
  1 / the tile's metres)
  Assets/Scripts/PawnRush/RoyalIcePondDressing.Slots.cs - the slot -> material table the dressing reads (do not edit it
  by hand).
IP_Water is not written: the pond's water stays the game's water shader (PLAN.md, step 4).
"""
import json, os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
import rcy_unity_materials as ru   # noqa: E402

ru.ROOT = ROOT
LIB = os.path.join(HERE, "textures", "library")
ART_REL = "Assets/Art/RoyalIcePond"
TEX_REL = ART_REL + "/Textures"
RES_REL = "Assets/Resources/RoyalIcePond"
MAT_REL = RES_REL + "/Materials"
SMALL = {"IP_Needles", "IP_Cranberry", "IP_Mortar", "IP_Mint", "IP_Sand", "IP_Ginger", "IP_Copper", "IP_Lilac", "IP_Steel", "IP_Holly", "IP_Knit", "IP_KnitGreen", "IP_Carrot", "IP_Satin", "IP_Lacquer", "IP_Twig", "IP_Pine", "IP_Wrap", "IP_SnowClay", "IP_Coal", "IP_Blush"}   # small or far surfaces: 512 is enough
SLOTS_CS = "Assets/Scripts/PawnRush/RoyalIcePondDressing.Slots.cs"
# (12-21, the user: "전체적인 눈 배치랑 눈 그래픽을 업그래이드 시켜 봐") the snow on its own shader: matte, the light past the
# terminator, crystals that flash (Assets/Art/RoyalIcePond/Shaders/IP_Snow.shader; its numbers are the shader's defaults)
SHADERS = {"IP_Snow": "Assets/Art/RoyalIcePond/Shaders/IP_Snow.shader"}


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


def library(info, names):
    for rel in (ART_REL, TEX_REL, RES_REL, MAT_REL):
        os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
        ru.folder_meta(rel)
    for name in sorted(names):
        spec = info[name]
        size = 512 if name in SMALL else 1024
        ga = texture(os.path.join(LIB, name + "_Albedo.png"), name + "_Albedo.png", size)
        gn = texture(os.path.join(LIB, name + "_Normal.png"), name + "_Normal.png", size, normal=True)
        rel = "%s/%s.mat" % (MAT_REL, name)
        if name in SHADERS:
            ru.write(rel, ru.material(name, ga, gn, spec["tile"], spec["metallic"], shader=ru.guid(SHADERS[name])))
        else:
            ru.write(rel, ru.material(name, ga, gn, spec["tile"], spec["metallic"]))
        mat_meta(rel)
        print("IP_MAT", name, "tile", spec["tile"], "metallic", spec["metallic"], "max", size)


def slots_table(rows):
    for key, asset in rows.items():
        if not os.path.exists(os.path.join(ROOT, MAT_REL, asset + ".mat")):
            raise RuntimeError("slots_table: %s -> %s has no material" % (key, asset))
    body = "".join('            { "%s", "%s" },\n' % (key[5:], asset) for key, asset in sorted(rows.items()))
    cs = ("namespace ChessFight.PawnRush\n{\n"
          "    // Written by ArtSource/PawnRush/RoyalIcePondModels/ip_unity_materials.py (the base chat's): every model slot\n"
          "    // \"IP | <slot>\" -> Resources/RoyalIcePond/Materials/<asset>. Do not edit by hand; run the script again.\n"
          "    public sealed partial class RoyalIcePondDressing\n    {\n"
          "        static readonly System.Collections.Generic.Dictionary<string, string> Slots =\n"
          "            new System.Collections.Generic.Dictionary<string, string>\n        {\n%s        };\n    }\n}\n" % body)
    ru.write(SLOTS_CS, cs.replace("\r\n", "\n").replace("\n", "\r\n"))   # the repo's C# is CRLF
    if not os.path.exists(os.path.join(ROOT, SLOTS_CS + ".meta")):
        ru.write(SLOTS_CS + ".meta", "fileFormatVersion: 2\nguid: %s\nMonoImporter:\n  externalObjects: {}\n"
                 "  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n"
                 "  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(SLOTS_CS))
    print("IP_SLOTS", len(rows), "->", SLOTS_CS)


def main():
    import ip_kit as k
    info = json.load(open(os.path.join(LIB, "ip_textures.json"), encoding="utf-8"))
    rows = {key: asset for key, (asset, _lin, _m, _r) in k.SLOTS.items()}
    missing = [a for a in rows.values() if a not in info]
    if missing:
        raise RuntimeError("no baked tile for %s (run ip_textures.py)" % missing)
    library(info, set(rows.values()))
    slots_table(rows)


if __name__ == "__main__":
    main()
