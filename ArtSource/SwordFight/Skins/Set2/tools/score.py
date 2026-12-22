# Sword skins Set2: numbers and pictures from tools/shots.py's renders beside the sheets. Runs on Blender's python alone:
#   python tools/score.py numbers <shots dir> [Pieces]        mean difference on the sword, share over .15, outline misfits
#   python tools/score.py board <shots dir> <out.png> <height> <view> <z0> <z1> <Pieces ...>   sheet | model pairs
#   python tools/score.py diff <shots dir> <out.png> <height> <view> <z0> <z1> <Pieces ...>    red = too bright, blue = too
#                                                                                      dark, green = the colour is off
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import *
from register import sample
_s = {}
def sheet(P, v):
    if (P, v) not in _s: _s[P, v] = Sheet(P, v)
    return _s[P, v]
HAND_ROWS = True                                             # pictures of the finished model: brought back to the sheet's rows
def shot(D, P, v): a = load(os.path.join(D, f"{P}_{v}.png"), alpha=True); return unhand(P, sheet(P, v), a) if HAND_ROWS and "before" not in D else a
def white(a): return a[..., :3] * a[..., 3:] + (1 - a[..., 3:])
def both(S, r, z0=0.0, z1=1.0):
    """difference inside both outlines, both slightly blurred (as Set3's tone.py), rows z0..z1"""
    al = r[..., 3]; ok = (edt(S.ink, 4) > 1.2) & (al > 0.98); a, b = blur(S.px, 1), blur(white(r), 1)
    y = (np.arange(S.h) - S.rb) / S.sc; ok &= ((y >= z0) & (y < z1))[:, None]; return a, b, ok
def numbers(S, r, z0=0.0, z1=1.0):
    a, b, ok = both(S, r, z0, z1); d = np.abs(a - b).mean(2)[ok]; return d.mean(), 100 * (d > .15).mean()
def aligned(S, r, R=16, n=16):
    """the model's picture laid on a back or side sheet that was drawn a few pixels off the front one: one shift (columns, rows)
    for each sixteenth of the sword, blended between them. Returns the moved picture and the shifts"""
    w = white(r); z = np.linspace(0, 1, n + 1); B = []
    for i in range(n):
        y = slice(max(int(S.rb + z[i] * S.sc), R), min(int(S.rb + z[i + 1] * S.sc), S.h - R)); A = S.px[y][::2, R:-R:2].mean(2); best = (9e9, 0, 0)
        def err(dx, dy): return np.abs(A - w[y.start + dy:y.stop + dy][::2, R + dx:w.shape[1] - R + dx:2].mean(2)).mean() + 1e-5 * (dx * dx + dy * dy)
        for k, m in ((3, R // 3), (1, 2)):                    # coarse, then around the best
            c = best[1:]; best = min((err(x, q), x, q) for x in range(c[0] - k * m, c[0] + k * m + 1, k) for q in range(c[1] - k * m, c[1] + k * m + 1, k) if max(abs(x), abs(q)) <= R)
        B.append(best[1:])
    B = np.array(B, float); c = (z[1:] + z[:-1]) / 2; q = (np.arange(S.h) + .5 - S.rb) / S.sc; dx, dy = np.interp(q, c, B[:, 0]), np.interp(q, c, B[:, 1]); Y, X = np.mgrid[0:S.h, 0:S.w].astype(np.float32); return sample(r, Y + dy[:, None], X + dx[:, None]), B
def outline(S, r):
    """share of rows where an outer edge parts by more than 1.5 pixels, and the worst runs"""
    al = r[..., 3] > .5; o = []
    for y in range(S.rb + 3, S.rt - 1):
        a, b = np.nonzero(S.ink[y])[0], np.nonzero(al[y])[0]
        if len(a) and len(b): o.append((S.h - 1 - y, b.min() - a.min(), b.max() - a.max()))
        elif len(a): o.append((S.h - 1 - y, 99, 99))
    o = np.array(o); bad = np.abs(o[:, 1:]) > 1.5; runs = []
    for j, nm in ((0, "L"), (1, "R")):
        i = 0
        while i < len(o):
            if bad[i, j]:
                e = i
                while e + 1 < len(o) and bad[e + 1, j]: e += 1
                runs.append((e - i + 1, nm, o[e, 0], o[i, 0], int(np.median(o[i:e + 1, 1 + j])))); i = e
            i += 1
    runs.sort(reverse=True); return 100 * bad.mean(), runs
def crop(S, img, z0, z1, H, hw=None):
    y0, y1 = int(round(S.rb + z0 * S.sc)), int(round(S.rb + z1 * S.sc)); q = np.ones((y1 - y0, S.w, 3), np.float32); a, b = max(y0, 0), min(y1, S.h); q[a - y0:b - y0] = img[a:b]
    c = np.nonzero(S.ink[max(y0, 0):min(y1, S.h)].any(0))[0]; x0, x1 = (max(c.min() - 8, 0), min(c.max() + 9, S.w)) if hw is None else (int(S.cx - hw * S.sc), int(S.cx + hw * S.sc)); q = q[:, x0:x1]
    return resize(q, max(round(q.shape[1] * H / q.shape[0]), 1), H) if H != q.shape[0] else q
def row(L, gap=8):
    H = max(p.shape[0] for p in L); return np.concatenate([np.pad(p, ((H - p.shape[0], 0), (0, gap), (0, 0)), constant_values=1) for p in L], 1)
def diffmap(S, r):
    a, b = blur(S.px, 2), blur(white(r), 2); d = b.mean(2) - a.mean(2); hue = np.abs((b - b.mean(2, keepdims=True)) - (a - a.mean(2, keepdims=True))).max(2); g = np.ones(a.shape, np.float32)
    x, u, h_ = np.clip(d / .3, 0, 1), np.clip(-d / .3, 0, 1), np.clip((hue - .03) / .15, 0, 1); g[..., 1] -= np.maximum(x, u); g[..., 2] -= x; g[..., 0] -= u; k = h_ * (1 - np.maximum(x, u)); g[..., 0] -= k; g[..., 2] -= k; return np.clip(g, 0, 1)
if __name__ == "__main__":
    a = sys.argv[1:]; D = a[1]
    if a[0] == "numbers":
        for P in a[2:] or PIECES:
            for v in VIEWS:
                if not os.path.exists(os.path.join(D, f"{P}_{v}.png")): continue
                S, r = sheet(P, v), shot(D, P, v); m, o = numbers(S, r); bl, hi = numbers(S, r, .5), numbers(S, r, 0, .5); q, runs = outline(S, r)
                if v != "front": m2, o2 = numbers(S, aligned(S, r)[0]); print(f"{P:7}{v:6} laid on the sheet {m2:.4f} over .15 {o2:5.1f}%", end=" | ")
                print(f"{P:7}{v:6} mean {m:.4f} over .15 {o:5.1f}% | blade {bl[0]:.4f} {bl[1]:5.1f}% | hilt {hi[0]:.4f} {hi[1]:5.1f}% | outline off {q:4.1f}% " + " ".join(f"{n}{y0}-{y1}:{m_:+d}" for l, n, y0, y1, m_ in runs[:4]))
    else:
        out, H, v, z0, z1 = a[2], int(a[3]), a[4], float(a[5]), float(a[6]); L = []
        for P in a[7:]:
            for w in v.split(","):
                S, r = sheet(P, w), shot(D, P, w); L += [crop(S, S.px, z0, z1, H), crop(S, white(r), z0, z1, H)] if a[0] == "board" else [crop(S, diffmap(S, r), z0, z1, H)]
        o = row(L); save(out, o); print("BOARD", o.shape)
