"""IP_Mortar (R1120, 2026-12-21): the dark joint bed behind the modelled stones (ip_walls.py), seen only in the 1.4 cm
gaps between them. Made from the baked IP_Stone tile itself - blurred, darkened and greyed - so the joints read as the
same rose stone in shadow, a fine sandy grain on top. Adds its entry to ip_textures.json.

    blender -b --factory-startup --python ip_mortar.py
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels"))
import rcy_textures as rt   # noqa: E402

LIB = os.path.join(HERE, "textures", "library")
N = 256
LUM = np.array([.2126, .7152, .0722], np.float32)


def main():
    a = rt.load_png(os.path.join(LIB, "IP_Stone_Albedo.png"))[..., :3]
    step = a.shape[0] // N
    a = a[::step, ::step][:N, :N].astype(np.float32)
    base = np.stack([rt.blur(a[..., c].copy(), 6.0) for c in range(3)], -1)
    g = (base @ LUM)[..., None]
    col = g + (base - g) * .45                      # greyed toward its own grey
    col = col * .6                                  # (12-21) the painted joint's shade: the tiled walls' 3 mm gaps
    rng = np.random.default_rng(7)
    grain = rt.blur(rng.standard_normal((N, N)).astype(np.float32), .8)
    grain = grain / (np.abs(grain).max() + 1e-6)
    col = np.clip(col * (1 + .025 * grain[..., None]), 0, 1).astype(np.float32)
    sm = np.full((N, N, 1), .04, np.float32)
    rt.save_png(np.concatenate([col, sm], -1), os.path.join(LIB, "IP_Mortar_Albedo.png"))
    rt.save_png(rt.normal_map(grain * .5, .2), os.path.join(LIB, "IP_Mortar_Normal.png"))
    p = os.path.join(LIB, "ip_textures.json")
    info = json.load(open(p, encoding="utf-8"))
    hexs = "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in col.reshape(-1, 3).mean(0))
    info["IP_Mortar"] = {"tile": 1.0, "metallic": 0.0, "smoothness": .08, "size": N, "kind": "mortar", "cutout": False,
                         "view": 1.0, "mean": hexs, "sheet": hexs,
                         "source": "IP_Stone blurred and greyed: a pale lime joint (ip_mortar.py)"}
    json.dump(info, open(p, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    print("IP_MORTAR", hexs)


if __name__ == "__main__":
    main()
