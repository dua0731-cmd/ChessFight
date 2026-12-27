import os, sys, colorsys
import numpy as np
P = "C:/Users/Makebot2/Documents/GitHub/ChessFight_seoungtest/ArtSource/PawnRush/"
for d in ("CarriageYardModels", "RoyalObservatory", "BanquetHall", "PortraitGalleryModels", "RoyalKitchenModels", "RoyalClockTowerModels"):
    sys.path.insert(0, P + d)
import rcy_textures as rt
D = "C:/Users/Makebot2/Documents/GitHub/ChessFight_seoungtest/Docs/PawnRush/ConceptArt/RoyalIcePondConcept/IP_D_pastel_sweet_fair.png"
T1 = "C:/Users/Makebot2/Documents/GitHub/ChessFight_seoungtest/Docs/PawnRush/ConceptArt/RoyalIcePondAssets/AssetRefs/IP_T1_material_swatches.png"
TILE = P + "RoyalIcePondModels/textures/library/IP_Stone_Albedo.png"
d = rt.load_png(D); t1 = rt.load_png(T1); tile = rt.load_png(TILE)
# the bank wall's sunlit outer face, front (south) arc of the concept (pixel rows/cols of the 1536x1024 picture)
crops = {"panel_front": d[835:905, 240:700], "panel_entry": d[740:800, 1000:1090], "sheet": t1[20:320, 130:430], "tile": tile}
def stats(a):
    px = a.reshape(-1, 3)
    m = np.median(px, 0)
    h, l, s = colorsys.rgb_to_hls(*m)
    lum = px @ np.array([.2126, .7152, .0722])
    return "#%02X%02X%02X" % tuple(int(v * 255) for v in m), round(h * 360, 1), round(s, 3), round(l, 3), round(float(lum.std()), 3)
for k, a in crops.items():
    print("WALL", k, stats(a))

def fit(a, h=300):
    import math
    w = int(round(a.shape[1] * h / a.shape[0]))
    ys = (np.arange(h) * a.shape[0] / h).astype(int); xs = (np.arange(w) * a.shape[1] / w).astype(int)
    return a[ys][:, xs]
row = [fit(d[600:1000, 150:800], 300), fit(t1[9:335, 120:444], 300), fit(tile, 300)]
gap = np.ones((300, 12, 3), np.float32)
out = np.concatenate(sum([[r, gap] for r in row], [])[:-1], 1)
rt.save_png(np.concatenate([out, np.ones(out.shape[:2] + (1,), np.float32)], -1), "C:/Users/Makebot2/AppData/Local/Temp/claude/s/869231870301/scratchpad/wall_3way.png")
print("WALL saved")
