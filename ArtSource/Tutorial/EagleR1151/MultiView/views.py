"""Do the views show one and the same bird? Measures the painted views against the original front picture, and lays them out at one scale.

python views.py check <view>=<picture> ...            view: front back left q34; prints heights, widths and colours in the front's units
python views.py lay <out folder> front=.. back=.. left=..     one 2048 square a view (front left back right), all at one scale, the right
                                                              one the mirror image of the left one (the bird is the same on both sides)
python views.py body <out folder> front=.. back=.. left=..    the same for the bird without its wings
python views.py wing <out folder> front=.. back=.. left=..    the same for the wing alone (left: from its tip; there is no right one)
python views.py fan <out folder> front=.. back=..             the same for the wing with its feathers spread; the gap between its two topmost
                                                              feathers, which the painter left closed at the root, is opened (GAP)
Units: 100 = the bird's height in the front picture, head to claws; 0 at the top of the head."""

import os
import sys

import numpy as np
from PIL import Image, ImageDraw


def cut(path):
    """(picture on white, its bird's mask, box of the bird)."""
    im = Image.open(path).convert("RGB")
    a = np.asarray(im).astype(np.int16)
    m = (a.min(2) < 232) | ((a.max(2) - a.min(2)) > 16)
    m = biggest(m)
    ys, xs = np.nonzero(m)
    return im, m, (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)


def biggest(m):
    """The largest connected patch (at a quarter of the size: specks and texts go)."""
    s = m[::4, ::4].copy()
    label, best, size = np.zeros(s.shape, np.int32), 0, 0
    n = 0
    for y, x in zip(*np.nonzero(s)):
        if label[y, x]:
            continue
        n += 1
        stack, k = [(y, x)], 0
        label[y, x] = n
        while stack:
            j, i = stack.pop()
            k += 1
            for v, u in ((j + 1, i), (j - 1, i), (j, i + 1), (j, i - 1)):
                if 0 <= v < s.shape[0] and 0 <= u < s.shape[1] and s[v, u] and not label[v, u]:
                    label[v, u] = n
                    stack.append((v, u))
        if k > size:
            best, size = n, k
    big = np.kron(label == best, np.ones((4, 4), bool))[: m.shape[0], : m.shape[1]]
    grown = big.copy()
    for d in (4, -4):
        grown |= np.roll(big, d, 0) | np.roll(big, d, 1)
    out = np.zeros_like(m)
    h, w = grown.shape
    out[:h, :w] = m[:h, :w] & grown
    return out


def kinds(im, m):
    """Masks of the cream, the brown and the gold parts."""
    hsv = np.asarray(im.convert("HSV")).astype(np.int16)
    h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    cream = m & (s < 105) & (v > 140)
    brown = m & (h < 19) & (s >= 105)
    gold = m & (h >= 19) & (h < 40) & (s >= 105) & (v > 110)
    return dict(cream=cream, brown=brown, gold=gold)


def measure(name, path):
    im, m, (x0, y0, x1, y1) = cut(path)
    k = 100.0 / (y1 - y0)
    a = np.asarray(im)
    print(f"{name}: picture {im.size}, bird {x1 - x0} x {y1 - y0} px, {(x1 - x0) * k:.1f} wide")
    for part, mm in kinds(im, m).items():
        n = mm.sum(1)
        rows = np.nonzero(n > max(6, .12 * n.max()))[0]        # (a few pixels of one part's colour in another part do not count)
        if len(rows):
            c = np.median(a[mm], 0).astype(int)
            print(f"   {part}: rows {(rows[0] - y0) * k:.1f} .. {(rows[-1] - y0) * k:.1f}, colour {tuple(int(q) for q in c)}")
    wide = m.sum(1)
    print("   width every 10 rows:", " ".join(f"{(np.ptp(np.nonzero(m[int(y0 + t / k)])[0]) + 1) * k:.0f}" if wide[int(y0 + t / k)] else "-" for t in range(2, 100, 8)))
    return im, m, (x0, y0, x1, y1), k


def outline(front, back):
    """How much the back view's outline agrees with the front's mirror image (1 = the same)."""
    def norm(im, m, box, k):
        s = Image.fromarray((m * 255).astype(np.uint8)).crop(box)
        return np.asarray(s.resize((int((box[2] - box[0]) * k * 4), 400), Image.BILINEAR)) > 127
    A, B = norm(*front)[:, ::-1], norm(*back)
    w = max(A.shape[1], B.shape[1])
    pad = lambda q: np.pad(q, ((0, 0), ((w - q.shape[1]) // 2, w - q.shape[1] - (w - q.shape[1]) // 2)))
    A, B = pad(A), pad(B)
    print(f"back against the front's mirror image: {(A & B).sum() / (A | B).sum():.3f}")


UNDER = ((0, 22, 30, 50), (64.4, 64.4, 66.6, 69.5))                # (measured on the back view that was picked)


def fitted(front, back, body=25.0):
    """The back view with its wings as long as the front's: the body, the tail and the feet stay, each wing is stretched along
    its length only (the painter keeps the picture's edge and makes the wings a little short)."""
    im, m, b = back
    k, q = 100.0 / (b[3] - b[1]), 100.0 / (front[2][3] - front[2][1])
    a = np.asarray(im).astype(np.float32)
    feet = kinds(im, m)["gold"]
    feet[: int(b[1] + 84 / k)] = False
    cols = np.nonzero(feet.any(0))[0]
    mid = (cols.min() + cols.max()) / 2                          # between the feet
    # the tail and the feet are what lies under the wings: a line from the rump out, between the wings' lower edge and the fan
    y, x = np.mgrid[: im.height, : im.width]
    line = np.interp(np.abs(x - mid) * k, UNDER[0], UNDER[1], right=200)
    tail = (y - b[1]) * k > line
    wings = a.copy()
    wings[tail] = 255
    r = body / k                                                 # the wings begin here, in the back picture's pixels
    grown = Image.new("RGB", (im.width * 5 // 4, im.height), (255, 255, 255))
    off = (grown.width - im.width) // 2
    x = np.arange(grown.width) - off - mid
    half = (front[2][2] - front[2][0]) / 2 * q / k               # half the span the front has, in the back picture's pixels
    src = np.zeros_like(x, float)
    for s, edge in ((-1, mid - b[0]), (1, b[2] - mid)):
        g = (half - r) / (edge - r)
        t = x * s
        side = t >= 0
        src[side] = (np.where(t <= r, t, r + (t - r) / g) * s)[side]
    sx = np.clip(src + mid, 0, im.width - 1.001)
    i, f = sx.astype(int), (sx % 1)[None, :, None].astype(np.float32)
    out = wings[:, i] * (1 - f) + wings[:, i + 1] * f
    keep = np.zeros(out.shape[:2], bool)
    keep[:, off: off + im.width] = tail
    full = np.full(out.shape, 255, np.float32)
    full[:, off: off + im.width] = a
    out[keep] = full[keep]
    im2 = Image.fromarray(np.clip(out + 0.5, 0, 255).astype(np.uint8))
    print(f"wings of the back view {100 * (half - r) / (((b[2] - b[0]) / 2) - r) - 100:.0f} % longer")
    return im2


def lay(folder, paths, side=2048, wide=0.95):
    os.makedirs(folder, exist_ok=True)
    got = {n: cut(p) for n, p in paths.items()}
    if "back" in got:
        fitted(got["front"], got["back"]).save(os.path.join(folder, "_back.png"))
        got["back"] = cut(os.path.join(folder, "_back.png"))
        os.remove(os.path.join(folder, "_back.png"))
    fx = got["front"][2]
    px = side * wide / (fx[2] - fx[0])                         # the canvas' pixels a pixel of the front picture
    tall = (fx[3] - fx[1]) * px
    for n, (im, m, b) in got.items():
        k = tall / (b[3] - b[1])
        a = np.asarray(im).copy()
        near = m.copy()
        for d in range(1, 4):
            near |= np.roll(m, d, 0) | np.roll(m, -d, 0) | np.roll(m, d, 1) | np.roll(m, -d, 1)
        a[~near] = 255
        c = Image.fromarray(a).crop(b)
        c = c.resize((round(c.width * k), round(c.height * k)), Image.LANCZOS)
        page = Image.new("RGB", (side, side), (255, 255, 255))
        page.paste(c, ((side - c.width) // 2, (side - c.height) // 2))
        page.save(os.path.join(folder, f"eagle_{n}.png"))
        if n == "left":
            page.transpose(Image.FLIP_LEFT_RIGHT).save(os.path.join(folder, "eagle_right.png"))
    print("laid out in", folder)


# Where the picked spread wing's topmost gap ends too early: the wedge to add, in the pictures' own points.
GAP = {
    "front": ((968, 402.2), (1090, 396.6), (1090, 409.2), (968, 405.8)),
    "back": ((567, 402.2), (441, 396.6), (441, 409.2), (567, 405.8)),
}


def opened(path, name):
    """The picture with that gap open to the edge of the feather over it."""
    im = Image.open(path).convert("RGB")
    m = Image.new("L", (im.width * 4, im.height * 4), 0)
    ImageDraw.Draw(m).polygon([(x * 4, y * 4) for x, y in GAP[name]], fill=255)
    im.paste((255, 255, 255), (0, 0), m.resize(im.size, Image.BOX))
    return im


def lay_part(folder, paths, name, side=2048, wide=0.92):
    """The views of a part: all as tall as the front one, each in the middle of its square."""
    os.makedirs(folder, exist_ok=True)
    got = {n: cut(p) for n, p in paths.items()}
    b = got["front"][2]
    k = side * wide / max(q * (b[3] - b[1]) / (c[3] - c[1]) for _, _, c in got.values() for q in (c[2] - c[0], c[3] - c[1]))
    for n, (im, m, c) in got.items():
        s = k * (b[3] - b[1]) / (c[3] - c[1])
        a = np.asarray(im).copy()
        near = m.copy()
        for d in range(1, 4):
            near |= np.roll(m, d, 0) | np.roll(m, -d, 0) | np.roll(m, d, 1) | np.roll(m, -d, 1)
        a[~near] = 255
        q = Image.fromarray(a).crop(c)
        # (the back is the front's outline from behind: just as wide)
        w = (b[2] - b[0]) * k if n == "back" else q.width * s
        q = q.resize((round(w), round(q.height * s)), Image.LANCZOS)
        page = Image.new("RGB", (side, side), (255, 255, 255))
        page.paste(q, ((side - q.width) // 2, (side - q.height) // 2))
        page.save(os.path.join(folder, f"{name}_{n}.png"))
        if n == "left" and name == "body":
            page.transpose(Image.FLIP_LEFT_RIGHT).save(os.path.join(folder, "body_right.png"))
        print(f"{name} {n}: {q.width} x {q.height} of {side}")


if __name__ == "__main__":
    pairs = dict(a.split("=", 1) for a in sys.argv[2:] if "=" in a)
    if sys.argv[1] == "check":
        seen = {n: measure(n, p) for n, p in pairs.items()}
        for n in seen:
            if n.startswith("back") and "front" in seen:
                print(n, end=" ")
                outline(seen["front"], seen[n])
    elif sys.argv[1] == "fan":
        os.makedirs(sys.argv[2], exist_ok=True)
        for n in pairs:
            opened(pairs[n], n).save(os.path.join(sys.argv[2], f"_{n}.png"))
            pairs[n] = os.path.join(sys.argv[2], f"_{n}.png")
        lay_part(sys.argv[2], pairs, "fan")
        for n in pairs:
            os.remove(pairs[n])
    elif sys.argv[1] in ("body", "wing"):
        lay_part(sys.argv[2], pairs, sys.argv[1])
    else:
        lay(sys.argv[2], pairs)
