"""The measured light made ready for the game (R1136): groups added up in their colours, the noise taken out, the stones'
broad stains laid over it, and written as the light map (HK_Light.png) and the carved corners' colours.

    python hall_finish.py SAMPLES.npz BAKE_DIR OUT.png CORNERS.npy [group=scale ...]

BAKE_DIR holds still.npz (every still light at once, in its colours) or one file a group, and rose.npz (its bounce) and
lamps.npz. With still.npz a group's own file lets it be turned up or down (patch=1.6) without rendering all of them again.
warm=, deep=: hall_mix.settle. Kept as sqrt(l / (l + 1)) of the light l in 8 bits: fine steps in the dark, no upper end. RGB: all that is
still; A: the lanterns' light alone (the game tints it and lets it flicker).
"""
import os
import sys
import time

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hall_mix as X                                                # noqa: E402
from denoise import clean                                           # noqa: E402

WIDE, HIGH = 4096, 2048
CLASSES = ["blocks", "stone", "marble", "carpet", "velvet", "gold", "wood", "window", "lamp", "rose", "vault", "passage", "lead", "trim"]
STILL = ["vault", "window", "patch", "alcove", "front"]
T0 = time.time()


def say(*a):
    print("%5.1f s " % (time.time() - T0), *a, flush=True)


def lattice(p, wave, seed):
    """Smooth noise in space, -1 .. 1: the same at a texel and at a corner standing in the same place."""
    q = p / wave + 100.0
    i = np.floor(q).astype(np.int64)
    f = q - i
    f = f * f * (3 - 2 * f)
    out = np.zeros(len(p), np.float32)
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                h = ((i[:, 0] + dx) * 73856093 ^ (i[:, 1] + dy) * 19349663 ^ (i[:, 2] + dz) * 83492791 ^ seed * 2654435761) & 0xFFFFFFFF
                h = (h ^ (h >> 13)) * 1274126177 & 0xFFFFFFFF
                h = (h ^ (h >> 16)) & 0xFFFFFF
                w = np.where(dx, f[:, 0], 1 - f[:, 0]) * np.where(dy, f[:, 1], 1 - f[:, 1]) * np.where(dz, f[:, 2], 1 - f[:, 2])
                out += (w * (h / 8388607.5 - 1)).astype(np.float32)
    return out


def stains(p, stone):
    """What age did to the stone over metres: broad warm and pale patches, a little darker at the foot of the walls."""
    a = lattice(p, 3.4, 1) * .6 + lattice(p, 1.3, 2) * .3 + lattice(p, .5, 3) * .1
    b = lattice(p, 4.6, 4) * .7 + lattice(p, 1.7, 5) * .3
    foot = np.exp(-np.maximum(p[:, 2], 0) / .22) * (.6 + .4 * lattice(p, .35, 6))
    level = 1 + .085 * a - .10 * foot
    out = np.stack([level * (1 + .018 * b), level, level * (1 - .040 * b)], 1)
    return np.where(stone[:, None], out, 1).astype(np.float32)


def crevices(img, have, chart):
    """Texels under another stone read no light, but a thin strip of them may show beside a moulding: they take the light of the
    nearest lit texel of their chart, a little dimmer the deeper they lie; charts without any light a dim grey of the hall's."""
    size = HIGH * WIDE
    near = np.where(have, np.arange(size, dtype=np.int32), -1).reshape(HIGH, WIDE)
    ch = chart.reshape(HIGH, WIDE)
    Y, X = np.mgrid[0:HIGH, 0:WIDE].astype(np.int32)

    def away(n):
        return np.where(n >= 0, (n % WIDE - X) ** 2 + (n // WIDE - Y) ** 2, 1 << 30)
    best = away(near)
    for s in (64, 32, 16, 8, 4, 2, 1, 1):                          # jump flooding
        for dy in (-s, 0, s):
            for dx in (-s, 0, s):
                if not (dx or dy):
                    continue
                a = (slice(max(0, -dy), HIGH - max(0, dy)), slice(max(0, -dx), WIDE - max(0, dx)))
                b = (slice(max(0, dy), HIGH - max(0, -dy)), slice(max(0, dx), WIDE - max(0, -dx)))
                n = np.full((HIGH, WIDE), -1, np.int32)
                n[a] = np.where((ch[b] == ch[a]) & (ch[a] >= 0), near[b], -1)
                d = away(n)
                m = d < best
                near[m], best[m] = n[m], d[m]
    todo = ~have & (chart >= 0)
    n = near.reshape(-1)[todo]
    dim = np.maximum(.93 ** np.sqrt(np.where(n >= 0, best.reshape(-1)[todo], 0)), .45)[:, None].astype(np.float32)
    mean = img[have].mean(0) * .3
    img[todo] = np.where((n >= 0)[:, None], img[np.maximum(n, 0)] * dim, mean)
    have[todo] = True


def rims(img, have, chart):
    """A texel at the rim of its face often stands right in the corner of the next stone and reads almost no light: along a
    moulding those are dark dots, a texel big each. It takes at least most of what the texels a step further in have; strips too
    narrow to have any, most of the strip's own light round there."""
    lit = have.reshape(HIGH, WIDE)
    ch = chart.reshape(HIGH, WIDE)
    im = img.reshape(HIGH, WIDE, 4)

    def shifted(a, dy, dx, fill):
        out = np.full_like(a, fill)
        src = (slice(max(0, dy), HIGH - max(0, -dy)), slice(max(0, dx), WIDE - max(0, -dx)))
        dst = (slice(max(0, -dy), HIGH - max(0, dy)), slice(max(0, -dx), WIDE - max(0, dx)))
        out[dst] = a[src]
        return out
    inner = lit & (ch >= 0)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dx or dy:
                inner &= shifted(lit, dy, dx, False) & (shifted(ch, dy, dx, -1) == ch)
    yy, xx = np.nonzero(lit & ~inner & (ch >= 0))
    raised = 0
    for source, share, only in ((inner, .92, None), (lit, .85, .8)):
        acc, n = np.zeros((len(yy), 4), np.float32), np.zeros(len(yy), np.float32)
        for dy in range(-2, 3):
            for dx in range(-2, 3):
                y, x = yy + dy, xx + dx
                ok = (y >= 0) & (y < HIGH) & (x >= 0) & (x < WIDE)
                y, x = np.where(ok, y, 0), np.where(ok, x, 0)
                ok &= source[y, x] & (ch[y, x] == ch[yy, xx])
                acc += im[y, x] * ok[:, None]
                n += ok
        got = n > 0
        want = acc / np.maximum(n, 1)[:, None] * share
        own = im[yy, xx]
        up = got[:, None] & (own < want * (only or 1))
        im[yy, xx] = np.where(up, want, own)
        raised += int(up[:, 1].sum())
        yy, xx = yy[~got], xx[~got]
    say("%d texels at the rims raised" % raised)


LUM = np.array([.2126, .7152, .0722], np.float32)
WAYS = np.array([[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]], np.float32)


class Round:
    """The light the big plain stones round a place have, those that look its way first: kept in cells of a foot, by six ways."""
    CELL = .30

    def __init__(self, pos, nor, light, area):
        c = np.floor(pos / self.CELL).astype(np.int64) + 200
        way = (nor @ WAYS.T).argmax(1)
        key = ((c[:, 0] * 1000 + c[:, 1]) * 1000 + c[:, 2]) * 6 + way
        self.key, inv = np.unique(key, return_inverse=True)
        n = len(self.key)
        self.w = np.bincount(inv, area, n)
        self.sum = np.stack([np.bincount(inv, light[:, i] * area, n) for i in range(light.shape[1])], 1)
        self.pos = np.stack([np.bincount(inv, pos[:, i] * area, n) for i in range(3)], 1) / self.w[:, None]

    def at(self, pos, nor):
        c = np.floor(pos / self.CELL).astype(np.int64) + 200
        total, weight = np.zeros((len(pos), self.sum.shape[1])), np.full(len(pos), 1e-12)
        toward = np.maximum(nor @ WAYS.T, 0) ** 2 + .04
        toward[:, 5] *= np.where(nor[:, 2] > -.9, .15, 1)          # a moulding's lower arris goes with the wall, not with what faces the ground
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    base = ((c[:, 0] + dx) * 1000 + c[:, 1] + dy) * 1000 + c[:, 2] + dz
                    for w in range(6):
                        k = base * 6 + w
                        j = np.minimum(np.searchsorted(self.key, k), len(self.key) - 1)
                        hit = self.key[j] == k
                        d2 = ((self.pos[j] - pos) ** 2).sum(1)
                        g = np.where(hit, np.exp(-d2 / (2 * .22 ** 2)) * toward[:, w], 0)
                        total += self.sum[j] * g[:, None]
                        weight += self.w[j] * g
        return (total / weight[:, None]).astype(np.float32), weight > 1e-7


def held(own, ref, lo, hi):
    """own, not darker than lo and not brighter than hi times ref."""
    a, r = own[:, :3] @ LUM + own[:, 3] * .5, np.maximum(ref[:, :3] @ LUM + ref[:, 3] * .5, 1e-5)
    k = a / r
    out = own * (np.clip(k, lo, hi) / np.maximum(k, 1e-6))[:, None]
    return np.where((k < .15)[:, None], ref * lo, out)


def shares(pos, loop_corner, loop_face):
    """How much surface stands behind every carved corner: its part of the faces it belongs to."""
    first = np.append(True, loop_face[1:] != loop_face[:-1])
    start, run = np.nonzero(first)[0], np.cumsum(first) - 1
    nxt = np.arange(len(run)) + 1
    last = np.append(first[1:], True)
    nxt[last] = start[run[last]]
    p = pos[loop_corner]
    c = np.cross(p - p[start][run], p[nxt] - p[start][run])
    n = len(start)
    a = .5 * np.linalg.norm(np.stack([np.bincount(run, c[:, i], n) for i in range(3)], 1), axis=1)
    return np.bincount(loop_corner, (a / np.bincount(run, minlength=n))[run], len(pos)).astype(np.float32)


def calm(light, lit, pos, nor, chart, area, stone, slim, size, carved):
    """Strips thinner than a pixel break up into dashes when their light is not that of the stones they lie between: a worn
    arris in a corner is a dark dotted line, one beside a window a white one. They take their neighbours' light, a little of
    their own left. And small faces (the ends of the windows' imposts, a finger's breadth from the glass) are no white tags.
    lit: how much light was measured there; what lies inside another stone, or nearly, is no neighbour to go by (the arrises
    along the stairs' strings turned black after the stone behind them). carved: the same four of the stones lit from their
    corners, which are neighbours too (those strings themselves)."""
    small = ((size.max(1) < .62)[chart]) & stone & ~slim
    big = stone & ~slim & ~small & (lit > .004)
    weight = area[big] * lit[big] / (lit[big] + .06)
    l = carved[2][:, :3] @ LUM + carved[2][:, 3] * .5
    round_ = Round(*(np.concatenate([a, b]) for a, b in zip((pos[big], nor[big], light[big], weight), (*carved[:3], carved[3] * l / (l + .06)))))
    out = light.copy()
    k = np.nonzero(slim & stone)[0]
    if len(k):
        cell = np.floor(pos[k] / .12).astype(np.int64) + 500          # a hand's breadth at a time
        _, inv = np.unique(np.stack([cell[:, 0] * 4000 * 4000 + cell[:, 1] * 4000 + cell[:, 2], chart[k]], 1), axis=0, return_inverse=True)
        inv = inv.ravel()
        n = inv.max() + 1
        num = np.bincount(inv, minlength=n)
        p, v = (np.stack([np.bincount(inv, a[k][:, i], n) for i in range(3)], 1) / num[:, None] for a in (pos, nor))
        ref, ok = round_.at(p, v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-6))
        fit = ok[inv]
        out[k[fit]] = held(light[k[fit]], ref[inv[fit]], .84, 1.07)
        say("%d texels of slim faces calmed" % fit.sum())
    k = np.nonzero(small)[0]
    if len(k):
        ids, inv = np.unique(chart[k], return_inverse=True)
        n = len(ids)
        num = np.bincount(inv, minlength=n)
        p, v, l = (np.stack([np.bincount(inv, a[k][:, i], n) for i in range(a.shape[1])], 1) / num[:, None] for a in (pos, nor, light))
        ref, ok = round_.at(p, v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-6))
        was, may = l[:, :3] @ LUM + l[:, 3] * .5, (ref[:, :3] @ LUM + ref[:, 3] * .5) * 1.18
        f = np.where(ok & (was > may), may / np.maximum(was, 1e-6), 1).astype(np.float32)
        out[k] *= f[inv][:, None]
        say("%d of %d small charts dimmed, the most to %.2f" % ((f < 1).sum(), n, f.min()))
    return out, round_


def dug_out(light, loop_corner, loop_face):
    """A carved piece's corner inside another stone reads no light at all: it takes most of its face's other corners'."""
    out = light.copy()
    lit = light.max(1) > 2e-5
    for share in (.75, .85):
        n = loop_face.max() + 1
        ok = lit[loop_corner]
        num = np.bincount(loop_face[ok], minlength=n)
        mean = np.stack([np.bincount(loop_face[ok], out[loop_corner[ok], i], n) for i in range(out.shape[1])], 1) / np.maximum(num, 1)[:, None]
        k = ~ok & (num[loop_face] > 0)
        m = len(out)
        cnt = np.bincount(loop_corner[k], minlength=m)
        add = np.stack([np.bincount(loop_corner[k], mean[loop_face[k], i], m) for i in range(out.shape[1])], 1)
        new = cnt > 0
        out[new] = add[new] / cnt[new, None] * share
        lit = lit | new
    say("%d corners inside other stones lit from their faces, %d left dark" % ((lit & (light.max(1) <= 2e-5)).sum(), (~lit).sum()))
    return out.astype(np.float32)


def shoulder(l, start=1.35, top=2.5):
    """What stands a hand's breadth from a window or a lantern would be a white tag: the strongest light levels off."""
    lum = l[:, :3] @ np.array([.2126, .7152, .0722], np.float32)
    over = np.maximum(lum - start, 0)
    new = np.where(over > 0, start + (top - start) * (1 - np.exp(-over / (top - start))), lum)
    return l * (new / np.maximum(lum, 1e-6))[:, None]


def even(col, pos, nor, bar):
    """The windows' leading: every bar as bright as the bars round it, not dark wherever two of them cross."""
    k = np.nonzero(bar)[0]
    out = col.copy()
    p, n, c = pos[k].astype(np.float32), nor[k].astype(np.float32), col[k]
    for i in range(0, len(k), 1500):
        d2 = ((p[i:i + 1500, None] - p[None]) ** 2).sum(2)
        w = np.exp(-d2 / .32 ** 2) * (n[i:i + 1500] @ n.T > .7) * (c.max(1) > 1e-4)[None]
        w = w * np.sqrt(c[:, 1] + 1e-3)[None]                       # what is lit counts more than what is buried
        s = w.sum(1, keepdims=True)
        out[k[i:i + 1500]] = np.where(s > 1e-6, w @ c / np.maximum(s, 1e-6), c[i:i + 1500])
    # their undersides, a pixel high against the bright glass: a soft shade, not a dotted black line
    c = out[k].copy()
    for i in range(0, len(k), 1500):
        d2 = ((p[i:i + 1500, None] - p[None]) ** 2).sum(2)
        w = np.exp(-d2 / .32 ** 2) * (n[None, :, 0] * np.sign(-p[None, :, 0]) > .7)      # the bars' faces towards the hall
        s = w.sum(1, keepdims=True)
        out[k[i:i + 1500]] = np.where(s > 1e-6, np.maximum(c[i:i + 1500], .62 * (w @ c) / np.maximum(s, 1e-6)), c[i:i + 1500])
    return out


def keep(l):
    return np.sqrt(np.maximum(l, 0) / (np.maximum(l, 0) + 1))


def main():
    samples, bake, png, corners = sys.argv[1:5]
    scales = dict((k, float(v)) for k, v in (s.split("=") for s in sys.argv[5:] if "=" in s))
    S = np.load(samples)
    at, cls = S["at"].astype(np.int64), S["cls"]
    files = {f[:-4]: np.load(os.path.join(bake, f)) for f in os.listdir(bake) if f.endswith(".npz")}
    lum = np.array([.2126, .7152, .0722], np.float32)
    more = [g for g in STILL if "still" in files and g in files and scales.get(g, 1) != 1]

    def total(part):
        out = 0
        if "still" in files:
            out = files["still"][part].astype(np.float32)
        else:
            for g in STILL:
                if g in files:
                    out = out + files[g][part].astype(np.float32) * X.weight(g, scales.get(g, 1)).astype(np.float32)
        if "rose" in files:
            out = out + files["rose"][part].astype(np.float32) * X.weight("rose", scales.get("rose", 1)).astype(np.float32)
        for g in more:                                             # a light that is in "still" already: some more of it, or less
            out = out + files[g][part].astype(np.float32) * (X.weight(g).astype(np.float32) * (scales[g] - 1))
        out = np.maximum(out, 0)
        lamp = files["lamps"][part].astype(np.float32) @ lum * (X.MIX["lamps"][1] * scales.get("lamps", 1)) if "lamps" in files else 0
        return out, lamp

    # ---- the map
    still, lamp = total("tex")
    say("light, mean", still.mean(0).round(3), "lanterns %.3f" % np.mean(lamp), "over", len(at), "texels")
    k = at[:, 1] * WIDE + at[:, 0]
    img = np.zeros((HIGH * WIDE, 4), np.float32)
    img[k, :3], img[k, 3] = still, lamp
    have = np.zeros(HIGH * WIDE, bool)
    have[k] = (still.max(1) + lamp) > 2e-5
    chart = np.full(HIGH * WIDE, -1, np.int32)
    chart[k] = S["chart"]

    def spread(rounds, inside):
        """Empty texels take their neighbours' mean: first within a chart, at last into the gutters."""
        for _ in range(rounds):
            todo = np.nonzero(~have & ((chart >= 0) if inside else True))[0]
            if not len(todo):
                return
            acc, n = np.zeros((len(todo), 4), np.float32), np.zeros(len(todo), np.float32)
            x, y = todo % WIDE, todo // WIDE
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1)):
                xx, yy = x + dx, y + dy
                ok = (xx >= 0) & (xx < WIDE) & (yy >= 0) & (yy < HIGH)
                j = np.where(ok, yy * WIDE + xx, 0)
                ok &= have[j] & ((chart[j] == chart[todo]) if inside else True)
                acc[ok] += img[j[ok]]
                n[ok] += 1
            got = n > 0
            img[todo[got]] = acc[got] / n[got, None]
            have[todo[got]] = True

    say("%.1f%% of the texels lie buried" % (100 * (1 - have[k].mean())))
    rims(img, have, chart)
    spread(3, True)
    crevices(img, have, chart)
    # guides without noise: the way each texel looks, and a colour of its own for every chart
    guide_n = np.zeros((HIGH * WIDE, 3), np.float32)
    guide_n[k] = S["nor"]
    own = np.random.default_rng(5).uniform(.25, 1, (int(S["chart"].max()) + 1, 3)).astype(np.float32)
    guide_a = np.zeros((HIGH * WIDE, 3), np.float32)
    guide_a[k] = own[S["chart"]]
    shape = (HIGH, WIDE, 3)
    before = img[k].copy()
    img[:, :3] = clean(img[:, :3].reshape(shape), guide_n.reshape(shape), guide_a.reshape(shape)).reshape(-1, 3)
    img[:, 3] = clean(np.repeat(img[:, 3:4], 3, 1).reshape(shape), guide_n.reshape(shape), guide_a.reshape(shape)).reshape(-1, 3)[:, 0]
    img = np.maximum(img, 0)
    # small charts lose a little light to the gutters round them: each chart keeps the light it had
    n = len(own)
    c = S["chart"]
    for ch in range(4):
        was, now = np.bincount(c, before[:, ch], n), np.bincount(c, img[k, ch], n)
        img[k, ch] *= np.clip(was / np.maximum(now, 1e-6), .5, 2)[c]
    stone = np.isin(cls, [CLASSES.index(x) for x in ("blocks", "stone")])
    cstill, clamp = total("cor")
    dark = (cstill.max(1) + clamp) < 2e-5
    both = dug_out(np.concatenate([cstill, clamp[:, None]], 1).astype(np.float32), S["loop_corner"], S["loop_face"])
    cstone = np.isin(S["corner_cls"], [CLASSES.index(x) for x in ("blocks", "stone")])
    j = cstone & ~S["corner_slim"] & (cstill @ lum + clamp * .5 > .004)
    carved = S["corner_pos"][j], S["corner_nor"][j], both[j], shares(S["corner_pos"], S["loop_corner"], S["loop_face"])[j]
    img[k], round_ = calm(img[k], still @ lum + lamp * .5, S["pos"], S["nor"], c, S["step"] ** 2, stone, S["slim"], S["charts"][:, 2:] * np.maximum(np.bincount(c, S["step"], n) / np.maximum(np.bincount(c, minlength=n), 1), 1e-6)[:, None], carved)
    img[:, :3] = shoulder(X.settle(img[:, :3], scales.get("warm", X.WARM), scales.get("deep", X.DEEP)))
    say("cleaned")
    tint = stains(S["pos"], stone)
    img[k, :3] *= tint
    img[k, 3] *= tint[:, 1]
    have[:] = False
    have[k] = True
    spread(3, False)
    out = keep(img) * 255
    r = np.random.default_rng(9)
    out += r.uniform(-.5, .5, out.shape).astype(np.float32)           # no steps in soft light
    out = np.clip(out + .5, 0, 255).astype(np.uint8).reshape(HIGH, WIDE, 4)[::-1]
    import OpenImageIO as oiio
    spec = oiio.ImageSpec(WIDE, HIGH, 4, "uint8")
    spec.attribute("oiio:UnassociatedAlpha", 1)
    spec.attribute("png:compressionLevel", 5)
    o = oiio.ImageOutput.create(png)
    o.open(png, spec)
    o.write_image(np.ascontiguousarray(out))
    o.close()
    say("WROTE", png, "%.1f MB" % (os.path.getsize(png) / 1e6))

    # ---- the carved corners
    # the arrises, and what no corner of its face has light for (a slit between two stones, the bars of a lantern): from the
    # stones round them
    j = np.nonzero(S["corner_slim"] & cstone | (both.max(1) <= 2e-5))[0]
    ref, ok = round_.at(S["corner_pos"][j], S["corner_nor"][j])
    both[j[ok]] = held(both[j[ok]], ref[ok], .84, 1.07)
    still, lamp = both[:, :3], both[:, 3]
    tint = stains(S["corner_pos"], cstone)
    if "corner_bar" in S.files:
        still = even(still, S["corner_pos"], S["corner_nor"], S["corner_bar"])
        lamp = even(np.repeat(lamp[:, None], 3, 1), S["corner_pos"], S["corner_nor"], S["corner_bar"])[:, 0]
    still = shoulder(X.settle(still, scales.get("warm", X.WARM), scales.get("deep", X.DEEP)))
    col = np.concatenate([still * tint, (lamp * tint[:, 1])[:, None]], 1)
    np.save(corners, keep(col).astype(np.float32))
    say("WROTE", corners, len(col), "corners, %.1f%% buried" % (100 * dark.mean()))


if __name__ == "__main__":
    main()
