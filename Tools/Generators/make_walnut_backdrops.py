# The menus' two walnut backdrops, made from nothing but numbers (no outside picture): leaning planks under a warm light.
#   python3 Tools/Generators/make_walnut_backdrops.py Assets/Resources/Backdrops
import sys, numpy as np
from PIL import Image, ImageFilter
W, H = 1600, 900
def noise(w, h, sx, sy, seed):
    r = np.random.default_rng(seed)
    small = r.random((max(2, int(h / sy) + 2), max(2, int(w / sx) + 2))).astype(np.float32)
    im = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return np.asarray(im).astype(np.float32) / 255
def boards(wide, lean, seed):
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    along = y / np.cos(np.arctan(lean))
    across = x + y * lean + 200          # the planks lean as the plates do
    n = np.floor(across / wide).astype(int)
    u = across / wide - n
    r = np.random.default_rng(seed)
    count = n.max() + 1
    tone = r.uniform(.92, 1.07, count)[n]
    shift = r.uniform(0, 5000, count)[n]
    warp = noise(W, H, 260, 420, seed + 1) * 1.6 + noise(W, H, 90, 300, seed + 2) * .5
    ring = (u * 2.6 + warp * 1.3 + noise(W, H, 40, 500, seed + 7) * .8 + shift); ring = ring - np.floor(ring)
    grain = np.where(ring < .8, ring / .8, (1 - ring) / .2) ** 1.5
    fine = noise(W * 2, H, 3, 160, seed + 3)[:, :W] * .6 + noise(W, H, 2, 60, seed + 4) * .4
    # the fine grain has to lean too: read it along the plank
    col = np.clip((across * 1.0) % (W - 1), 0, W - 1).astype(int); row = np.clip(y, 0, H - 1).astype(int)
    fine = fine[row, col]
    wood = tone * (.93 - .10 * grain + .22 * (fine - .5))
    gap = np.minimum(u, 1 - u) * wide
    wood *= np.clip(gap / 2.2, .28, 1)
    wood += np.exp(-((u * wide - 4) / 2.0) ** 2) * .07
    return wood
def mix(a, b, t): return a + (b - a) * t[..., None]
def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32)
def make(out, stops, centre, reach, foot, seed, wide):
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.sqrt(((x - centre[0] * W) / (reach[0] * W)) ** 2 + ((y - centre[1] * H) / (reach[1] * H)) ** 2)
    c = np.zeros((H, W, 3), np.float32)
    ps = [p for p, _ in stops]; cs = [hexc(q) for _, q in stops]
    for k in range(3): c[..., k] = np.interp(d, ps, [q[k] for q in cs])
    c *= boards(wide, .176, seed)[..., None]
    shade = 1 - foot[0] * np.clip(1 - y / (H * .2), 0, 1) ** 1.3 - foot[1] * np.clip((y - H * .66) / (H * .34), 0, 1) ** 1.4
    c *= shade[..., None]
    c += np.random.default_rng(9).normal(0, 1.1, (H, W, 1))
    Image.fromarray(np.clip(c, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.6)).save(out, quality=86, subsampling=0)
make(sys.argv[1] + '/Walnut.jpg', [(0, 'A5622F'), (.45, '7A451F'), (1, '43230F'), (1.6, '2A1409')], (.5, .32), (.72, .95), (.42, .5), 5, 178)
make(sys.argv[1] + '/WalnutBright.jpg', [(0, 'E9964A'), (.4, 'CC722F'), (.9, '99501F'), (1.6, '5F2F12')], (.28, .42), (.85, 1.05), (.22, .28), 12, 178)
