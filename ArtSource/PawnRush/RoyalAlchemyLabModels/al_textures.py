"""Royal alchemy lab material library (R1122 production step 4, 2026-12-28): walls, walkway and metals only, no models yet.
Made the jewel workshop's way (jw_textures.py): every tile is the T1 sheet's own picture.

    blender -b --factory-startup --python al_textures.py -- [names]        # then, side by side: -- compare  |  -- scale

Into textures/library (+ al_textures.json): AL_<Name>_Albedo.png (sRGB, alpha = smoothness) and _Normal.png (OpenGL +Y);
`tile` = metres one tile covers (Unity tiling = 1 / tile).
Source: Docs/PawnRush/ConceptArt/RoyalAlchemyLabAssets/AssetRefs/AL_T1_material_swatches.png, its four wall cells already
moved to the agreed colours (match_wall_tiles.ps1; the user: "벽 색이 살짝 어두워").

Kind "courses": the cell's stones, cut inside their joints, relaid at their own widths as the sheet lays them; the joint is
drawn from the sheet's own shade, measured by distance from the joint. (12-28 second pass, the user: "아니다 밝게 하지 말고
시트처럼만 다듬어"; the first pass cropped the stones to 1.5 : 1 and drew a ruled line.)
`mean`: the average colour the finished tile is moved to.
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "RoyalJewelWorkshopModels"))
import jw_textures as jw          # noqa: E402
ct, bt, rk, rt = jw.ct, jw.bt, jw.rk, jw.rt

T1 = os.path.join(jw.ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalAlchemyLabAssets", "AssetRefs", "AL_T1_material_swatches.png")
LIB = os.path.join(HERE, "textures", "library")
OUT = os.path.join(HERE, "stills", "t0")
N, LUM = 1024, rk.LUM

WALL = dict(kind="courses", lay="ashlar", rows=12, tile=9.6, metal=0.0, normal=.45, smooth=.12, svar=.03, tone=.06)   # courses about .80 m, stones .6 - 1.2 m wide
LIBRARY = {                                                        # wall means: the agreed colours, kept ("아니다 밝게 하지 말고 시트처럼만 다듬어")
    "AL_WallLead": dict(WALL, swatch=0, mean=(0x6A, 0x6E, 0x77), seed=11),
    "AL_WallSilver": dict(WALL, swatch=1, mean=(0xA3, 0xA9, 0xB3), seed=12, smooth=.18, veins=.2),
    "AL_WallRed": dict(WALL, swatch=2, mean=(0x8E, 0x6B, 0x64), seed=13, veins=.2),
    "AL_WallGold": dict(WALL, swatch=3, mean=(0xD0, 0xA2, 0x4C), seed=14, metal=.3, smooth=.42, svar=.08),
    "AL_Walkway": dict(swatch=4, kind="courses", rows=4, tile=4.8, metal=0.0, normal=.5, smooth=.16, svar=.04, tone=.05,
                       mean=(0x3A, 0x3C, 0x41), seed=15),                                                # courses 1.2 m
    # the hall's outer ring, its cap and piers (the user's crop of concept C, 12-28: "외곽 벽같은 경우는 이런 재질이여야 해"): warm
    # grey-brown stone, its hue measured on that crop, a step darker than its sunlit faces; the sheet has no such cell, so the lead cell's grain is recoloured
    "AL_WallOuter": dict(WALL, swatch=0, spot=12, mean=(0x85, 0x7B, 0x79), rows=8, seed=19, soft=.30, tint=((1.015, 1.0, .98), (.99, 1.0, 1.01)),
                         split=0.0, widths=(1.0, 1.55)),
    # metals: not fully metallic, so that they keep the sheet's colour where there is little to mirror
    "AL_Iron": dict(swatch=5, kind="tile", tile=2.0, metal=.55, normal=.4, smooth=.42, svar=.08, inset=.04, even=.5),
    "AL_IronLight": dict(swatch=5, spot=13, kind="tile", tile=2.0, metal=.55, normal=.4, smooth=.46, svar=.08, inset=.04, even=.6, gain=1.25),   # the walkways' rims
    "AL_LeadGold": dict(swatch=6, kind="tile", tile=3.0, metal=.4, normal=.6, smooth=.40, svar=.10, inset=.04, even=.5),
    "AL_Copper": dict(swatch=7, kind="tile", tile=1.8, metal=.65, normal=.7, smooth=.58, svar=.06, inset=.04, even=.6),
    # the still's copper (12-29, the user: "구리 모델링을 좀 더 연금술실 나게"): rolled sheet as on A02, no hammer marks, its colour from there
    "AL_CopperSheet": dict(swatch=7, spot=14, kind="tile", tile=3.0, metal=.68, normal=.16, smooth=.64, svar=.05, inset=.04, plain=(0xB6, 0x68, 0x47), cloud=.45, strokes=.10, seed=21),
    # the cauldron, lead that turns to gold ("시트 처럼 이런 효과가 나게 해줘"): plain sheet of both, the cracks are the model's (al_crack.py)
    "AL_LeadSheet": dict(swatch=5, spot=15, kind="tile", tile=3.2, metal=.42, normal=.16, smooth=.55, svar=.08, inset=.04, plain=(0x5A, 0x55, 0x58), cloud=.55, strokes=.27, seed=22),
    "AL_GoldSheet": dict(swatch=8, spot=15, kind="tile", tile=3.2, metal=.58, normal=.16, smooth=.54, svar=.08, inset=.04, plain=(0xBE, 0x7E, 0x2A), cloud=.8, strokes=.27, seed=23),
    "AL_BrassSheet": dict(swatch=8, spot=16, kind="tile", tile=3.0, metal=.66, normal=.10, smooth=.62, svar=.05, inset=.04, plain=(0xC2, 0x84, 0x34), cloud=.35, strokes=.10, seed=24),
    # the two athanors (12-29, sheet A03): the silver disc, the red sand of the pan and the brew in the pots
    "AL_Verdigris": dict(swatch=8, spot=15, kind="tile", tile=3.2, metal=.40, normal=.16, smooth=.50, svar=.08, inset=.04, plain=(0x2E, 0x9A, 0x5C), cloud=.8, strokes=.27, seed=29),   # the dome's northern plates (12-29)
    "AL_SilverSheet": dict(swatch=5, spot=17, kind="tile", tile=3.0, metal=.60, normal=.10, smooth=.60, svar=.05, inset=.04, plain=(0xAE, 0xA9, 0xB1), cloud=.25, strokes=.16, seed=25),
    "AL_FurnaceStone": dict(swatch=5, spot=18, kind="tile", tile=4.0, metal=0.0, normal=.22, smooth=.30, svar=.06, inset=.10, plain=(0x4F, 0x4A, 0x4E), cloud=.20, strokes=.24, seed=28),
    "AL_Dial": dict(swatch=5, spot=17, kind="tile", tile=2.0, metal=.0, normal=.04, smooth=.45, svar=.03, inset=.04, plain=(0xE6, 0xDC, 0xC4), cloud=.10, strokes=.05, seed=31),
    "AL_NeedleRed": dict(swatch=5, spot=17, kind="tile", tile=2.0, metal=.0, normal=.04, smooth=.45, svar=.03, inset=.04, plain=(0xC2, 0x2E, 0x26), cloud=.10, strokes=.05, seed=33),
    "AL_CrucibleClay": dict(swatch=5, spot=17, kind="tile", tile=2.4, metal=.0, normal=.30, smooth=.30, svar=.05, inset=.04, plain=(0x6A, 0x3A, 0x31), cloud=.30, strokes=.30, seed=39),
    "AL_MortarStone": dict(swatch=5, spot=17, kind="tile", tile=2.4, metal=.0, normal=.26, smooth=.28, svar=.05, inset=.04, plain=(0x84, 0x7B, 0x72), cloud=.28, strokes=.26, seed=41),
    "AL_IronSheet": dict(swatch=5, spot=19, kind="tile", tile=3.4, metal=.50, normal=.14, smooth=.54, svar=.06, inset=.04, plain=(0x46, 0x3F, 0x42), cloud=.18, strokes=.20, seed=29),
    # the hall's floor (12-29, the user's crop of concept C: "바닥도 이런식으로 만들어 줬으면 좋겠어 재질도"): clouded, scuffed stone with
    # hairline cracks; pale, for al_floor.py's vertex colours give each side of the hall its own
    "AL_FloorStone": dict(swatch=5, spot=20, kind="tile", tile=6.4, metal=.0, normal=.42, smooth=.36, svar=.10, inset=.04, plain=(0xB4, 0xA9, 0xAF), cloud=1.0, strokes=.30, hair=26, seed=47),
    "AL_RedSand": dict(swatch=10, spot=18, kind="tile", tile=2.0, metal=0.0, normal=.8, smooth=.12, svar=.05, inset=.05, plain=(0x98, 0x37, 0x2D), cloud=.6, grain=.62, seed=26),
    "AL_Brew": dict(swatch=10, spot=19, kind="tile", tile=3.0, metal=0.0, normal=.05, smooth=.82, svar=.03, inset=.05, plain=(0xB0, 0x3E, 0x35), cloud=.35, seed=27),
    "AL_Gold": dict(swatch=8, kind="tile", tile=2.0, metal=.65, normal=.3, smooth=.66, svar=.05, inset=.04, even=.45),
    "AL_Leather": dict(swatch=9, kind="tile", tile=2.6, metal=0.0, normal=.45, smooth=.26, svar=.10, inset=.05, even=.3),     # the bellows
    "AL_Salt": dict(swatch=10, kind="tile", tile=2.8, metal=0.0, normal=.8, smooth=.30, svar=.12, inset=.05, even=.4),        # the silver tower's crystals
    "AL_Slag": dict(swatch=11, kind="tile", tile=5.0, metal=0.0, normal=.9, smooth=.15, svar=.06, inset=.05, even=.3),        # the cooled melt far below
}


def _lines(prof, least, reach=9):
    """Places where a brightness profile dips below its neighbourhood by `least`: the joints."""
    base = np.array([np.median(prof[max(0, i - 25):i + 26]) for i in range(len(prof))])
    d = base - prof
    return [i for i in range(12, len(prof) - 12) if d[i] > least and d[i] == d[max(0, i - reach):i + reach + 1].max()]


REACH = 12                                                         # how far (sheet px) a joint's shade reaches into a stone


def _stones(sw, gap=6):
    """The cell's stones (cut inside the joints), and the joint's own shade: colour against the face, by distance (sheet px)."""
    lum = sw @ LUM
    k = float(np.median(lum))
    rows = _lines(lum.mean(1), k * .16)
    ys = [6] + rows + [sw.shape[0] - 15]                          # the cell's own lit rim and foot shadow stay out
    stones, prof = [], []

    def shade(strip):                                             # strip: (2 * REACH + 1, 3) across a joint
        i = int(np.argmin(strip[REACH - 2:REACH + 3] @ LUM)) - 2
        face = np.median(np.r_[strip[:4], strip[-4:]], 0)
        prof.append(np.array([(strip[np.clip(REACH + i + d, 0, 2 * REACH)] + strip[np.clip(REACH + i - d, 0, 2 * REACH)]) / 2 / face
                              for d in range(REACH + 1)]))
    for y in rows:
        shade(np.median(sw[y - REACH:y + REACH + 1], 1))
    for y0, y1 in zip(ys[:-1], ys[1:]):
        inner = _lines(lum[y0 + 10:y1 - 10].mean(0), k * .16)
        xs = [8] + inner + [sw.shape[1] - 9]
        for x in inner:
            shade(np.median(sw[y0 + 10:y1 - 10, x - REACH:x + REACH + 1], 0))
        stones += [sw[y0 + gap:y1 - gap + 1, x0 + gap:x1 - gap + 1] for x0, x1 in zip(xs[:-1], xs[1:])]
    prof = np.minimum(np.median(prof, 0), 1.0)                    # never brighter than the face: no pale line by the joint
    prof[-3:] = 1.0
    return stones, prof, float(np.median(np.diff(ys)))


def _cells(rng, S, rows, split_odds=.24, widths=None):
    """The concept wall's bond (the user's crop of ALX_04, 12-28: "벽이 불규칙한 정사각형식이잖아 이 부분으로 맞춰"): courses of
    uneven height, stones near square and of uneven width, now and then one split into two flat ones. -> (x, y, w, h)."""
    hs = rng.uniform(.84, 1.16, rows)
    ys = np.round(np.cumsum(np.r_[0, hs]) / hs.sum() * S).astype(int)
    cells, joints, first = [], None, None
    for r in range(rows):
        h, best = ys[r + 1] - ys[r], None
        for _ in range(300):
            ws = []
            while sum(ws) < S - .5 * h:
                ws.append(h * rng.uniform(*widths) if widths else h * rng.choice([rng.uniform(.72, .95), rng.uniform(.95, 1.2), rng.uniform(1.2, 1.5)], p=[.38, .42, .2]))
            f = S / sum(ws)
            xs = (np.cumsum([0] + ws[:-1]) * f + rng.uniform(0, S)) % S
            near = S
            for other in [joints] + ([first] if r == rows - 1 else []):
                if other is not None:
                    d = np.abs(xs[:, None] - other[None])
                    near = min(near, np.minimum(d, S - d).min())
            score = min(near / h, .16) - abs(np.log(f)) * .5      # no joint runs on straight into the next course
            if best is None or score > best[0]:
                best = (score, xs, np.array(ws) * f)
        _, joints, ws = best
        first = joints if r == 0 else first
        order, split = np.argsort(joints), -9
        xs = np.round(joints[order]).astype(int)
        for i, x in enumerate(xs):
            w = (xs[(i + 1) % len(xs)] - x) % S
            if w > .95 * h and i - split > 3 and rng.random() < split_odds:
                a, split = int(round(h * rng.uniform(.4, .6))), i
                cells += [(x, ys[r], w, a), (x, ys[r] + a, w, h - a)]
            else:
                cells.append((x, ys[r], w, h))
    return cells


CELLS = {}                                                        # material -> [(x, y, w, h)], metres on the tile, y up: the models cut their stones here


def _ashlar(s, rng, stones, w, prof, course, S):
    """`_cells` filled with windows cut out of the sheet's stones (cropped to the cell's shape, never stretched)."""
    col, shade = np.empty((S, S, 3), np.float32), np.empty((S, S, 3), np.float32)
    px, last = 1.7, []                                            # a joint as thin as the concept's: 1.7 texels (of S) a sheet px
    s["laid"] = []
    for x, y, cw, ch in _cells(rng, S, s["rows"], s.get("split", .24), s.get("widths")):
        s["laid"].append((x, y, cw, ch))
        p = w * [0 if i in last[-3:] else 1 for i in range(len(stones))]
        i = int(rng.choice(len(stones), p=p / p.sum()))
        last.append(i)
        u = stones[i]
        H, W = u.shape[:2]
        k = min(H / ch, W / cw, 48 * s["rows"] / S)              # small stones keep the big ones' grain
        hh, ww = max(8, int(ch * k)), max(8, int(cw * k))
        a, b = rng.integers(0, H - hh + 1), rng.integers(0, W - ww + 1)
        u, fl = u[a:a + hh, b:b + ww], rng.integers(0, 4)
        u = u[:, ::-1] if fl & 1 else u
        u = u[::-1] if fl & 2 else u
        face = ct._resize(np.ascontiguousarray(u), ch, cw) * (1 + s["tone"] * rng.uniform(-1, 1))
        rad = 4 * px
        QX, QY = np.meshgrid(np.abs(np.arange(cw) + .5 - cw / 2) - (cw / 2 - rad), np.abs(np.arange(ch) + .5 - ch / 2) - (ch / 2 - rad))
        d = np.maximum(rad - np.hypot(np.maximum(QX, 0), np.maximum(QY, 0)) - np.minimum(np.maximum(QX, QY), 0), 0) / px
        at = (np.arange(x, x + cw) % S)
        col[y:y + ch, at] = face
        shade[y:y + ch, at] = np.stack([np.interp(d, np.arange(REACH + 1), prof[:, c]) for c in range(3)], -1)
    return col, shade


def _courses(name, sw):
    """Courses of the cell's own stones at their own widths, as the sheet lays them, the measured joint shade drawn round each."""
    s = LIBRARY[name]
    rng = np.random.default_rng(s["seed"])
    stones, prof, course = _stones(sw)
    stones = [u for u in stones if u.shape[1] > (.8 if s["swatch"] < 4 else .45) * u.shape[0]]
    k = np.median([np.median(u @ LUM) for u in stones])           # even out what the sheet's own light did between stones
    stones = [(u * (1 + .6 * (k / np.median(u @ LUM) - 1))).astype(np.float32) for u in stones]
    if "soft" in s:                                               # quieter blotches than the sheet's lead stone
        stones = [np.median(u.reshape(-1, 3), 0) + (u - np.median(u.reshape(-1, 3), 0)) * s["soft"] for u in stones]
    vein = [float((np.abs(u - np.median(u.reshape(-1, 3), 0)).max(-1) > .16).mean()) > .03 for u in stones]
    w = np.ones(len(stones))
    if "veins" in s and any(vein) and not all(vein):              # veins are an accent
        v = np.array(vein)
        w = np.where(v, s["veins"] / v.sum(), (1 - s["veins"]) / (~v).sum())
    if s["swatch"] < 4:                                           # the cell cuts stones short at its rim: mostly whole ones
        w = w * np.where([u.shape[1] < 1.8 * u.shape[0] for u in stones], .2, 1.0)
    S, rows = 2 * N, s["rows"]
    H = S / rows
    scale = H / course
    col, shade = np.empty((S, S, 3), np.float32), np.empty((S, S, 3), np.float32)
    last, joints = None, np.array([0.0])
    if s.get("lay") == "ashlar":
        col, shade = _ashlar(s, rng, stones, w, prof, course, S)
        rows = 0
    laid = s.setdefault("laid", [])
    for r in range(rows):
        best = None
        for _ in range(60):                                       # widths that fill the course, joints clear of the course below
            pick, total = [], 0.0
            while total < S - .3 * H:
                i = int(rng.choice(len(stones), p=w / w.sum()))
                if (pick and i == pick[-1]) or (last and i == last[0] and not pick):
                    continue
                pick.append(i)
                total += (stones[i].shape[1] + 12) * scale
            f = S / total
            at = (np.cumsum([0] + [(stones[i].shape[1] + 12) * scale * f for i in pick[:-1]]) + rng.uniform(0, S)) % S
            d = np.abs(at[:, None] - joints[None])
            near = np.minimum(d, S - d).min() if r else H
            score = min(near, .45 * H) / H - abs(np.log(f)) * 1.5
            if best is None or score > best[0]:
                best = (score, pick, f, at)
        _, pick, f, at = best
        last, joints = pick, at
        y0, y1 = int(round(r * H)), int(round((r + 1) * H))
        x = np.round(np.cumsum([0] + [(stones[i].shape[1] + 12) * scale * f for i in pick])).astype(int)
        x[-1] = S
        band, bsh = np.empty((y1 - y0, S, 3), np.float32), np.empty((y1 - y0, S, 3), np.float32)
        for i, x0, x1 in zip(pick, x[:-1], x[1:]):
            u, fl = stones[i], rng.integers(0, 4)
            u = u[:, ::-1] if fl & 1 else u
            u = u[::-1] if fl & 2 else u
            h, ww = y1 - y0, x1 - x0
            band[:, x0:x1] = ct._resize(np.ascontiguousarray(u), h, ww) * (1 + s["tone"] * rng.uniform(-1, 1))
            rad = 7 * scale                                       # the sheet's stones have worn, rounded corners
            qx = np.abs(np.arange(ww) + .5 - ww / 2) - (ww / 2 - rad)
            qy = np.abs(np.arange(h) + .5 - h / 2) - (h / 2 - rad)
            QX, QY = np.meshgrid(qx, qy)
            d = rad - np.hypot(np.maximum(QX, 0), np.maximum(QY, 0)) - np.minimum(np.maximum(QX, QY), 0)
            for c in range(3):
                bsh[:, x0:x1, c] = np.interp(np.maximum(d, 0) / scale, np.arange(REACH + 1), prof[:, c])
        roll = int(round(at[0]))
        laid += [((x0 + roll) % S, y0, x1 - x0, y1 - y0) for x0, x1 in zip(x[:-1], x[1:])]
        col[y0:y1], shade[y0:y1] = np.roll(band, roll, 1), np.roll(bsh, roll, 1)
    m = s["tile"] / S
    CELLS[name] = [[round(float(v), 5) for v in (x * m, s["tile"] - (y + h) * m, w * m, h * m)] for x, y, w, h in laid]
    half = lambda a: a.reshape(N, 2, N, 2, 3).mean((1, 3))
    col, shade = half(col), half(shade)
    soft = np.stack([rt.blur(col[..., c], 1.2) for c in range(3)], -1)
    grain = rng.normal(0, 1, (N, N)).astype(np.float32)
    grain = grain - rt.blur(grain, 1.5)
    col = (col + (col - soft) * (.45 if "lay" in s else .9)) * (1 + .02 * grain)[..., None] * shade      # give back the specks lost by enlarging
    if "tint" in s:                                               # warm and cool clouds, as on the concept's stones
        a = rng.normal(0, 1, (N, N)).astype(np.float32)
        a = rt.blur(a, 9.0) / rt.blur(a, 9.0).std() * .6 + rt.blur(a, 28.0) / rt.blur(a, 28.0).std() * .4
        a = np.clip(.5 + a * .3, 0, 1)[..., None]
        col = col * (np.array(s["tint"][0]) * a + np.array(s["tint"][1]) * (1 - a))
    for _ in range(4):                                            # the agreed average colour
        col = np.clip(col * (np.array(s["mean"]) / 255.0 / col.reshape(-1, 3).mean(0)), 0, 1)
    col = col.astype(np.float32)
    lum, m = col @ LUM, shade @ LUM
    h = m * .5 + (lum - rt.blur(lum, N / 24.0)) * m + (rt.blur(lum, 1.2) - rt.blur(lum, 6.0)) * 2 * m
    print("AL_STONES", name, len(stones), "veined", sum(vein), "joint shade", (prof @ LUM).round(2).tolist())
    return col, h.astype(np.float32)


def _strokes(rng, count=850):
    """Short curved hair strokes over the whole tile, wrapped at its edges; 0 .. about 1."""
    out = np.zeros((N, N), np.float32)
    for _ in range(count):
        n = int(rng.uniform(50, 260))
        t = np.linspace(0, 1, n)
        a = rng.uniform(0, 2 * np.pi) + rng.uniform(-2.2, 2.2) * t + .35 * np.sin(rng.uniform(3, 9) * t + rng.uniform(0, 6))
        x, y = rng.uniform(0, N) + np.cumsum(np.cos(a)), rng.uniform(0, N) + np.cumsum(np.sin(a))
        np.maximum.at(out, (y.astype(int) % N, x.astype(int) % N), (np.sin(np.pi * t) ** .7 * rng.uniform(.15, 1) ** 1.6).astype(np.float32))
    out = rt.blur(out, 1.8) * 1.5 + rt.blur(out, 6.0) * 3.2
    return out - out.mean()


def _hairlines(rng, count):
    """Fine branching cracks over the whole tile, wrapped: 0 .. 1."""
    out = np.zeros((N, N), np.float32)

    def run(x, y, a, n, deep):
        turn = 0.0
        for i in range(n):
            if i % 9 == 0:
                turn = rng.normal(0, .55)
            q = a + turn
            x, y = x + np.cos(q), y + np.sin(q)
            out[int(y) % N, int(x) % N] = max(out[int(y) % N, int(x) % N], deep * (1 - (i / n) ** 2))
            if deep > .45 and rng.random() < .010:
                run(x, y, a + rng.choice((-1, 1)) * rng.uniform(.5, 1.2), int(n * rng.uniform(.25, .5)), deep * .7)
    for _ in range(count):
        run(rng.uniform(0, N), rng.uniform(0, N), rng.uniform(0, 2 * np.pi), int(rng.uniform(90, 330)), rng.uniform(.5, 1))
    return np.clip(rt.blur(out, .8) * 2.0 + rt.blur(out, 2.2) * 1.2, 0, 1)


def build(name, img, boxes):
    s = LIBRARY[name]
    if s["kind"] == "courses":
        col, h = _courses(name, bt.crop(img, boxes[s["swatch"]], 0.0)[..., :3])
    else:
        col = bt.tile_from(bt.crop(img, boxes[s["swatch"]], s["inset"]), N)[..., :3]
        col = np.clip(col * s.get("gain", 1.0), 0, 1).astype(np.float32)
        if "even" in s:                                           # broad blotches show the tile's grid on a big face: take most of them out
            low = np.stack([rt.blur(col[..., c], N / 14.0) for c in range(3)], -1)
            col = np.clip(col - (low - low.reshape(-1, 3).mean(0)) * s["even"], 0, 1).astype(np.float32)
        if "plain" in s:                                          # only the fine wear stays, over a soft tarnish of its own
            fine = np.stack([col[..., c] - rt.blur(col[..., c], 5.0) for c in range(3)], -1)
            rng, f = np.random.default_rng(s["seed"]), np.hypot(*np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N))
            soft = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * np.where(f > 0, np.exp(-(f / 7.0) ** 2) * np.maximum(f, 1) ** -.4, 0)))
            soft /= np.abs(soft).max()
            mean = np.array(s["plain"]) / 255.0
            col = mean * (1 + soft[..., None] * np.array((.20, .26, .28)) * s.get("cloud", 1.0)) + fine * .8
            if "grain" in s:                                      # sand: single grains, light and dark
                g = rt.blur(rng.standard_normal((N, N)).astype(np.float32), .9)
                fine, col = fine * .25, mean * (1 + soft[..., None] * np.array((.20, .26, .28)) * s["cloud"])
                col = col * (1 + s["grain"] * np.clip(g / g.std(), -2.2, 2.6)[..., None] * .5) + fine
            if "strokes" in s:                                    # the sheet's rubbed look: fine pale curved strokes
                col = col * (1 + s["strokes"] * _strokes(rng)[..., None])
            if "hair" in s:
                col = col * (1 - .62 * _hairlines(rng, s["hair"])[..., None])
            col = np.clip(col, 0, 1).astype(np.float32)
        lum = col @ LUM
        h = (lum - rt.blur(lum, 12.0)) * 8 + (rt.blur(lum, 3.0) - rt.blur(lum, 24.0)) * 6
    lum = col @ LUM
    sm = np.clip(s["smooth"] + s["svar"] * (np.clip(.5 + (lum - rt.blur(lum, 8.0)) * 4, 0, 1) - .5) * 2, 0, 1)
    rt.save_png(np.concatenate([col, sm[..., None]], -1).astype(np.float32), os.path.join(LIB, name + "_Albedo.png"))
    rt.save_png(rt.normal_map(h.astype(np.float32), s["normal"]), os.path.join(LIB, name + "_Normal.png"))
    hexs = lambda c: "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in c)
    # wrap check: the jump over the tile's edge against the usual jump between two neighbouring pixels
    seam = max(np.abs(lum[0] - lum[-1]).mean() / np.abs(np.diff(lum, axis=0)).mean(),
               np.abs(lum[:, 0] - lum[:, -1]).mean() / np.abs(np.diff(lum, axis=1)).mean())
    return {"tile": s["tile"], "metallic": s["metal"], "smoothness": float(sm.mean()), "size": N, "kind": s["kind"], "cutout": False,
            "view": s["tile"], "mean": hexs(col.reshape(-1, 3).mean(0)),
            "sheet": hexs(bt.crop(img, boxes[s["swatch"]], .05)[..., :3].reshape(-1, 3).mean(0)), "seam": round(float(seam), 2)}


def walls():
    """stills/t0/walls_concept.png: the concept's own wall (ALX_04, left) beside the four baked walls, five courses each, unlit."""
    c = rt.load_png(os.path.join(jw.ROOT, "Docs", "PawnRush", "ConceptArt", "RoyalAlchemyLabConcept", "Exact", "ALX_04_gold_four_circles.png"))
    H, W, g = 760, 415, 16
    n = int(N * 5 / LIBRARY["AL_WallGold"]["rows"])
    pics = [c[60:540, 0:262, :3]] + [rt.load_png(os.path.join(LIB, x + "_Albedo.png"))[-n:, :int(n * W / H), :3]
                                   for x in ("AL_WallGold", "AL_WallLead", "AL_WallSilver", "AL_WallRed")]
    out = np.ones((H + 2 * g, 5 * (W + g) + g, 4), np.float32)
    for i, a in enumerate(pics):
        out[g:g + H, g + i * (W + g):g + i * (W + g) + W, :3] = ct._resize(np.ascontiguousarray(a).astype(np.float32), H, W)
    rt.save_png(np.clip(out, 0, 1), os.path.join(OUT, "walls_concept.png"))


def outer():
    """stills/t0/outer_wall_concept.png: the concept's outer wall (left) beside the baked stone on a slab, four courses."""
    import bpy
    import pg_kit as k
    rk.LIB = LIB
    info = json.load(open(os.path.join(LIB, "al_textures.json"), encoding="utf-8"))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("AL")
    bpy.context.scene.collection.children.link(col)
    ob = jw._slab(bpy, k, "AL_WallOuter", {"AL_WallOuter": dict(info["AL_WallOuter"], view=3.2)}, col)
    k.bevel(ob, .02, 3)
    sc, cam = jw._studio(k, 900, 900)
    k.aim(cam, (0, 0, 0), 0, 0, 1.75)
    tmp = os.path.join(OUT, "_tmp_outer.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(os.path.join(OUT, "ref_outer_wall.png"), tmp, os.path.join(OUT, "outer_wall_concept.png"))
    os.remove(tmp)


def flat(img, boxes, info):
    """stills/t0/materials_flat.png: sheet cell above, baked colour below, unlit, at the same scale."""
    c, g = 280, 14
    rows = -(-sum("spot" not in v for v in LIBRARY.values()) // 5)
    out = np.ones((rows * (2 * (c + g) + g), 5 * (c + g) + g, 4), np.float32)
    for i, (name, s) in enumerate((n, v) for n, v in LIBRARY.items() if "spot" not in v):
        r, k = divmod(i, 5)
        x, y = g + k * (c + g), g + r * (2 * (c + g) + g)
        t = rt.load_png(os.path.join(LIB, name + "_Albedo.png"))[..., :3]
        n = int(N * (5 / s["rows"] if s["swatch"] < 4 else .5 if s["swatch"] == 4 else 1))
        for j, a in enumerate((bt.crop(img, boxes[s["swatch"]], .02)[..., :3], t[-n:, :n])):
            out[y + j * (c + g):y + j * (c + g) + c, x:x + c, :3] = ct._resize(np.ascontiguousarray(a).astype(np.float32), c, c)
    os.makedirs(OUT, exist_ok=True)
    rt.save_png(np.clip(out, 0, 1), os.path.join(OUT, "materials_flat.png"))


def stills(info, only):
    import bpy
    import pg_kit as k
    rk.LIB = LIB
    os.makedirs(OUT, exist_ok=True)
    for shot, step in (("compare", 1.4), ("scale", 4.3)):
        if shot != only:
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        col = bpy.data.collections.new("AL")
        bpy.context.scene.collection.children.link(col)
        for name, s in LIBRARY.items():
            spec = dict(info[name])
            if shot == "compare":                                 # as much of each as the sheet shows: five courses, two slabs
                spec["view"] = s["tile"] * (5 / s["rows"] if s["swatch"] < 4 else .5 if s["swatch"] == 4 else 1)
            ob = jw._slab(bpy, k, name, {name: spec}, col)
            if shot == "compare":
                k.bevel(ob, .03, 3)
            else:                                                 # every slab 4 x 4 m at the game's own scale
                mp = next(n for n in ob.data.materials[0].node_tree.nodes if n.type == "MAPPING")
                mp.inputs["Scale"].default_value = (1.0 / s["tile"],) * 3
                ob.scale = (4 / 1.2, 1, 4 / 1.2)
                bpy.context.view_layer.update()
                k.surface_uvs(ob)
            r, c = divmod(s.get("spot", s["swatch"]), 4)
            ob.location = (c * step, 0, -r * step)
        sc, cam = jw._studio(k, 1100, 820)
        k.aim(cam, (1.5 * step, 0, -step), 0 if shot == "compare" else -14, 0 if shot == "compare" else 8, 9.6 * step / 1.4)
        tmp = os.path.join(OUT, "_tmp_%s.png" % shot)
        sc.render.filepath = tmp if shot == "compare" else os.path.join(OUT, "materials_scale.png")
        bpy.ops.render.render(write_still=True)
        if shot == "compare":
            k.compare(T1, tmp, os.path.join(OUT, "materials_compare.png"))
            os.remove(tmp)
    print("STILLS", OUT)


def last():
    """stills/t0/materials_last.png: the sheet's leather, salt and slag (left) beside 4 x 4 m of each as baked."""
    import bpy
    import pg_kit as k
    rk.LIB = LIB
    info = json.load(open(os.path.join(LIB, "al_textures.json"), encoding="utf-8"))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new("AL")
    bpy.context.scene.collection.children.link(col)
    for i, name in enumerate(("AL_Leather", "AL_Salt", "AL_Slag")):
        ob = jw._slab(bpy, k, name, info, col)
        mp = next(n for n in ob.data.materials[0].node_tree.nodes if n.type == "MAPPING")
        mp.inputs["Scale"].default_value = (1.0 / LIBRARY[name]["tile"],) * 3
        ob.scale = (4 / 1.2, 1, 4 / 1.2)
        bpy.context.view_layer.update()
        k.surface_uvs(ob)
        ob.location = (i * 4.3, 0, 0)
    sc, cam = jw._studio(k, 1500, 560)
    for n in sc.world.node_tree.nodes:                            # dimmer than the usual studio: the salt burns out in it
        if n.type == "VALTORGB":
            n.color_ramp.elements[0].color, n.color_ramp.elements[1].color = (.2, .2, .2, 1), (.5, .5, .5, 1)
    for l in bpy.data.lights:
        l.color, l.energy = (1, 1, 1), l.energy * .7
    k.aim(cam, (4.3, 0, 0), -8, 6, 18.5)
    tmp, ref = os.path.join(OUT, "_tmp_last.png"), os.path.join(OUT, "_ref_last.png")
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    rt.save_png(np.ascontiguousarray(rt.load_png(T1)[670:990, 440:1425]), ref)
    k.compare(ref, tmp, os.path.join(OUT, "materials_last.png"), 500)
    os.remove(tmp)
    os.remove(ref)


def main(args):
    names = [a for a in (args[0].split(",") if args and args[0] not in ("compare", "scale", "outer", "last") else []) if a] or list(LIBRARY)
    os.makedirs(LIB, exist_ok=True)
    path = os.path.join(LIB, "al_textures.json")
    info = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    if args and args[0] == "outer":
        return outer()
    if args and args[0] == "last":
        return last()
    if args and args[0] in ("compare", "scale"):                  # pictures only, of the tiles already baked
        return stills(info, args[0])
    img = rt.load_png(T1)
    boxes = ct._cells(img)
    for nm in names:
        info[nm] = build(nm, img, boxes)
        print("AL_TEX", nm, info[nm])
    flat(img, boxes, info)
    walls()
    cp = os.path.join(LIB, "al_cells.json")
    old = json.load(open(cp)) if os.path.exists(cp) else {}
    json.dump(dict(old, **CELLS), open(cp, "w"))
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)
    for shot in ("compare", "scale"):
        if shot in args:
            stills(info, shot)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
