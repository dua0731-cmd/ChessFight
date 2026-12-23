"""Pack the cut stones into one picture: relative colour (what differs from the stone's own middle tone) and normal; relief kept beside it."""

import pickle

import numpy as np
from PIL import Image

from paths import out as outfile

s2l = lambda c: np.where(c <= 0.04045, c / 12.92, ((np.maximum(c, 0) + 0.055) / 1.055) ** 2.4)
l2s = lambda c: np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)
st = pickle.load(open(outfile("stones.pkl"), "rb"))
PAD = 3
SX, SY = 4096, 2048


def grow(a, s=2):
    h, w = a.shape[:2]
    f = lambda q: np.asarray(Image.fromarray(q.astype(np.float32), "F").resize((w * s, h * s), Image.BICUBIC))
    return f(a) if a.ndim == 2 else np.dstack([f(a[..., k]) for k in range(a.shape[2])])


col = np.full((SY, SX, 3), 0.5, np.float32)
nor = np.zeros((SY, SX, 3), np.float32)
nor[..., 2] = 1
out = []
x = y = row = 0
for i in sorted(range(len(st)), key=lambda i: -st[i]["rel"].shape[0]):
    s = st[i]
    R, C, N = (grow(s[k]) for k in ("rel", "col", "nor"))
    h, w = R.shape
    C = s2l(np.clip(C, 0, 1))
    m = (slice(int(0.3 * h), int(0.7 * h)), slice(int(0.25 * w), int(0.75 * w)))
    # the painter's light on the whole tower (paler below, darker under the crown) taken out: a plane through the face's log tone
    v, u = np.meshgrid(np.linspace(-0.5, 0.5, h), np.linspace(-0.5, 0.5, w), indexing="ij")
    A = np.stack([np.ones_like(u), u, v], -1)
    L = np.log(C.mean(-1) + 1e-4)
    co = np.linalg.lstsq(A[m].reshape(-1, 3), L[m].ravel(), rcond=None)[0]
    rel = C / np.exp(A @ co)[..., None]
    rel /= np.median(rel[m].reshape(-1, 3), 0)  # 1 = the stone's own tone
    # slow stains (the shade of the gate's block, of the crown) out, away from the edges: fine blotches, worn edges and joints stay
    k = 44
    sm = lambda a: np.asarray(
        Image.fromarray(a.astype(np.float32), "F").resize((max(3, w // k), max(3, h // k)), Image.BOX).resize((w, h), Image.BICUBIC)
    )
    ex = np.minimum(np.arange(w), np.arange(w)[::-1])[None] / 160.0
    ey = np.minimum(np.arange(h), np.arange(h)[::-1])[:, None] / 160.0
    e = np.clip((np.minimum(ex, ey) - 0.06) / 0.16, 0, 1)
    e = e * e * (3 - 2 * e)
    for q in range(3):
        rel[..., q] /= np.exp(e * np.clip(np.log(np.maximum(sm(rel[..., q]), 0.05)), -0.9, 0.5) * 0.92)
    sx = N[..., 0] / np.maximum(N[..., 2], 0.25)
    sy = N[..., 1] / np.maximum(N[..., 2], 0.25)
    sx = sx - np.median(sx[m])
    sy = sy - np.median(sy[m])
    sx = sx - e * sm(sx)
    sy = sy - e * sm(sy)  # the tower's roundness and slow dents out too: they read as dirt once the stone lies in a flat wall
    # bread edges: the last 34 cm of every side roll away 8 cm more than the source did (relief and normal alike)
    ED, RD = 0.08, 0.34
    mx, my = (np.arange(w) + 0.5) / w * s["w"], (np.arange(h) + 0.5) / h * s["h"]
    t = lambda d: np.clip(1 - d / RD, 0, 1)
    sl_ = lambda d: 3 * ED / RD * t(d) ** 2
    sx = sx + (-sl_(mx) + sl_(s["w"] - mx))[None]
    sy = sy + (sl_(my) - sl_(s["h"] - my))[:, None]
    rh, rw = s["rel"].shape
    qx, qy = (np.arange(rw) + 0.5) / rw * s["w"], (np.arange(rh) + 0.5) / rh * s["h"]
    puff = -ED * ((t(qx) ** 3 + t(s["w"] - qx) ** 3)[None] + (t(qy) ** 3 + t(s["h"] - qy) ** 3)[:, None])
    g = rel.mean(-1, keepdims=True)
    rel = g + (rel - g) * 0.18  # the source's bluish wear nearly neutral
    if x + w + 2 * PAD > SX:
        x = 0
        y += row
        row = 0
    assert y + h + 2 * PAD <= SY, "atlas full"
    ps = ((PAD, PAD), (PAD, PAD))
    f = lambda a: np.pad(a, ps, "edge")
    Q = np.dstack([f(rel[..., k]) for k in range(3)])
    sl = (slice(y, y + h + 2 * PAD), slice(x, x + w + 2 * PAD))
    col[sl] = np.clip(Q * 0.5, 0, 1)
    gx, gy = f(sx) * 1.35, f(sy) * 1.35
    nn = np.dstack([gx, gy, np.ones_like(gx)])
    nor[sl] = nn / np.linalg.norm(nn, axis=2, keepdims=True)
    out.append(
        dict(id=i, w=s["w"], h=s["h"], rel=s["rel"], puff=puff.astype(np.float32), uv=((x + PAD) / SX, 1 - (y + PAD + h) / SY, w / SX, h / SY))
    )
    x += w + 2 * PAD
    row = max(row, h + 2 * PAD)
print("used rows", y + row, "of", SY)
Image.fromarray((l2s(col) * 255 + 0.5).clip(0, 255).astype(np.uint8)).save(outfile("atlas_col.png"))
Image.fromarray(((nor * 0.5 + 0.5) * 255 + 0.5).clip(0, 255).astype(np.uint8)).save(outfile("atlas_nor.png"))
pickle.dump(out, open(outfile("lib.pkl"), "wb"))
