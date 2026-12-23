import os, sys
import numpy as np
P = "C:/Users/Makebot2/Documents/GitHub/ChessFight_seoungtest/ArtSource/PawnRush/"
sys.path.insert(0, P + "CarriageYardModels"); sys.path.insert(0, P + "RoyalObservatory"); sys.path.insert(0, P + "BanquetHall")
sys.path.insert(0, P + "RoyalClockTowerModels"); sys.path.insert(0, P + "PortraitGalleryModels"); sys.path.insert(0, P + "RoyalKitchenModels")
import ct_textures as ct
T1 = "C:/Users/Makebot2/Documents/GitHub/ChessFight_seoungtest/Docs/PawnRush/ConceptArt/RoyalIcePondAssets/AssetRefs/IP_T1_material_swatches.png"
img = ct.rt.load_png(T1)
print("IMG", img.shape)
boxes = ct._cells(img)
for i, b in enumerate(boxes):
    print("BOX", i, b, b[1] - b[0], b[3] - b[2])
LUM = np.array([.2126, .7152, .0722], np.float32)
for idx in (0, 9):
    y0, y1, x0, x1 = boxes[idx]
    sw = img[y0:y1, x0:x1] @ LUM
    rows = sw.mean(1)
    print("SWATCH", idx, "rows: darkest", [int(i) for i in np.argsort(rows)[:30]])
    # local minima of rows
    sm = np.convolve(rows, np.ones(3) / 3, "same")
    mins = [i for i in range(3, len(sm) - 3) if sm[i] == sm[i - 3:i + 4].min() and sm[i] < np.median(sm) - .02]
    print("ROWMIN", idx, mins, [round(float(sm[i]), 3) for i in mins])
    if idx == 0:
        bands = [0] + mins + [len(rows)]
        for a, b in zip(bands[:-1], bands[1:]):
            if b - a < 20:
                continue
            cols = sw[a + 5:b - 5].mean(0)
            cs = np.convolve(cols, np.ones(3) / 3, "same")
            cm = [i for i in range(3, len(cs) - 3) if cs[i] == cs[i - 3:i + 4].min() and cs[i] < np.median(cs) - .04]
            print("COLMIN band", a, b, cm, [round(float(cs[i]), 3) for i in cm])
