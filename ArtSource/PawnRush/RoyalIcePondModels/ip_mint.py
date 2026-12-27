"""IP_Mint (R1120, 2026-12-21, asked by the Z4 market session): the sage green of sheet A10's first stall (its striped
awning), A11's green gift boxes and the snowman's scarf - about #7FA36F on the sheets. T1 has no green paint (only the
fir needles), so this is IP_Cranberry's painted board grain re-coloured: the same light and grain, the sheet's green.
Adds its entry to ip_textures.json.

    blender -b --factory-startup --python ip_mint.py
"""
import json, os, shutil, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels"))
import rcy_textures as rt   # noqa: E402

LIB = os.path.join(HERE, "textures", "library")
N = 512
LUM = np.array([.2126, .7152, .0722], np.float32)
TARGET = np.array([0x7F, 0xA3, 0x6F], np.float32) / 255.0


def main():
    a = rt.load_png(os.path.join(LIB, "IP_Cranberry_Albedo.png")).astype(np.float32)
    step = a.shape[0] // N
    a = a[::step, ::step][:N, :N]
    rgb, sm = a[..., :3], a[..., 3:4]
    lum = rgb @ LUM
    shade = lum / float(lum.mean())                     # the boards' light and grain, 1 on average
    col = np.clip(TARGET[None, None, :] * shade[..., None], 0, 1).astype(np.float32)
    rt.save_png(np.concatenate([col, sm], -1), os.path.join(LIB, "IP_Mint_Albedo.png"))
    shutil.copyfile(os.path.join(LIB, "IP_Cranberry_Normal.png"), os.path.join(LIB, "IP_Mint_Normal.png"))
    p = os.path.join(LIB, "ip_textures.json")
    info = json.load(open(p, encoding="utf-8"))
    cran = info["IP_Cranberry"]
    hexs = "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in col.reshape(-1, 3).mean(0))
    info["IP_Mint"] = {"tile": cran["tile"], "metallic": 0.0, "smoothness": cran["smoothness"], "size": N, "kind": "tile",
                       "cutout": False, "view": cran["view"], "mean": hexs, "sheet": "#7FA36F",
                       "source": "IP_Cranberry's painted boards re-coloured to A10/A11's sage green (ip_mint.py)"}
    json.dump(info, open(p, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    print("IP_MINT", hexs)


if __name__ == "__main__":
    main()
