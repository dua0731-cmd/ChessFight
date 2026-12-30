"""Royal alchemy lab (R1122): the three quarters' own metals and stones, 2026-12-29 (the user: "흰색 애매랄드 금색을 좀 더 그래픽
좋게 연금술실 느낌이 나게 해주고").

    blender -b --factory-startup --python al_mineral.py [-- names]

Into textures/library and al_textures.json beside al_textures.py's tiles (albedo sRGB with alpha = smoothness, normal OpenGL):
  AL_Argent        white silver that froze into crystals: the feathered grains of cast silver, pale veins between
  AL_Emerald       malachite: banded round its eyes, dark to bright green, a few threads of gold in its cracks
  AL_Aurum         beaten gold leaf: hammer marks, the red-brown bole showing in its fine cracks
  AL_FloorSilver, AL_FloorGold, AL_FloorGreen   the hall floor's stone (AL_FloorStone) with its cracks run full of the quarter's
                   metal; al_floor.py's colours multiply them, so the metal is white here and takes the quarter's own colour
A smoothness over VEIN is metal in a crack: AlchemyZone.hlsl lets the light run along it.
AL_Smoke.png: the four noises of the hall's smoke (AlchemyMist.shader and its fellows). AL_Topaz.png: the cinnabar crystal in gold.
Flasks in white and green: AL_FlaskSilver / AL_FlaskEmerald .png, al_flask.py's glass picture in the other two colours.
"""
import json, os, shutil, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ARGS, sys.argv = (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []), sys.argv[:1] + ["--", "none"]
import al_textures as X           # noqa: E402
rt, LIB, N, LUM = X.rt, X.LIB, X.N, X.LUM
VEIN = .90
V, U = np.meshgrid((np.arange(N) + .5) / N, (np.arange(N) + .5) / N, indexing="ij")


def noise(seed, waves, fall=1.6):
    """Smooth periodic noise, about -1..1: `waves` across the tile and finer, falling off."""
    rng, f = np.random.default_rng(seed), np.hypot(*np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N))
    a = np.where(f > 0, np.maximum(f / waves, 1) ** -fall * np.exp(-np.maximum(0, 1 - f / waves) * 3), 0)
    n = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * a))
    return (n / (2.2 * n.std())).astype(np.float32)


def cells(seed, k, warp=0.0, jitter=.9):
    """k x k jittered points, wrapped: distance to the nearest, to the second (in cells), the nearest's number, the way from it."""
    rng = np.random.default_rng(seed)
    P = rng.uniform(.5 - jitter / 2, .5 + jitter / 2, (k, k, 2))
    x, y = U * k + warp * noise(seed + 1, 5, 3.2), V * k + warp * noise(seed + 2, 5, 3.2)
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    f1, f2, who, dx, dy = np.full((N, N), 9.0), np.full((N, N), 9.0), np.zeros((N, N), int), np.zeros((N, N)), np.zeros((N, N))
    for a in range(-2, 3):
        for b in range(-2, 3):
            ii, jj = (i + a) % k, (j + b) % k
            ex, ey = x - (i + a + P[jj, ii, 0]), y - (j + b + P[jj, ii, 1])
            d = np.hypot(ex, ey)
            m = d < f1
            f2 = np.where(m, f1, np.minimum(f2, d))
            who, dx, dy, f1 = np.where(m, jj * k + ii, who), np.where(m, ex, dx), np.where(m, ey, dy), np.where(m, d, f1)
    return f1, f2, who, dx, dy


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def ramp(t, stops):
    xs, cs = [s[0] for s in stops], np.array([s[1] for s in stops], float) / 255.0
    return np.stack([np.interp(t, xs, cs[:, c]) for c in range(3)], -1)


def mix(a, b, t):
    return a * (1 - t[..., None]) + np.asarray(b, float) * t[..., None]


def save(name, col, sm, h, strength, tile, metal, tilt=None):
    n = rt.normal_map(h.astype(np.float32), strength) * 2 - 1
    if tilt is not None:
        n = n + np.stack((*tilt, np.zeros((N, N))), -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
    col = np.clip(col, 0, 1)
    rt.save_png(np.concatenate([col, np.clip(sm, 0, 1)[..., None]], -1).astype(np.float32), os.path.join(LIB, name + "_Albedo.png"))
    rt.save_png((n * .5 + .5).astype(np.float32), os.path.join(LIB, name + "_Normal.png"))
    mean = "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in col.reshape(-1, 3).mean(0))
    print("AL_MINERAL", name, mean, "smooth", round(float(sm.mean()), 2))
    return {"tile": tile, "metallic": metal, "smoothness": float(sm.mean()), "size": N, "kind": "tile", "cutout": False, "view": tile, "mean": mean, "sheet": mean, "seam": 1.0}


def grains(seed, k, warp):
    """Cast silver's crystals: (tone -1..1, feather -1..1, border 0..1, tilt x, tilt y)."""
    f1, f2, who, dx, dy = cells(seed, k, warp)
    rng = np.random.default_rng(seed + 9)
    a, tone, lean = rng.uniform(0, np.pi, k * k)[who], rng.uniform(-1, 1, k * k)[who], rng.uniform(.4, 1, k * k)[who]
    along, over = dx * np.cos(a) + dy * np.sin(a), -dx * np.sin(a) + dy * np.cos(a)
    wob = noise(seed + 3, 8, 3.0)
    feather = np.sin((np.abs(over) * 1.0 + np.abs(along) * .62) * 34 + wob * 1.6) * step(.02, .16, f1)      # barbs off a middle rib
    border = 1 - step(.0, .085, f2 - f1)
    way = np.sign(over + 1e-6)
    return tone, feather, border, (np.cos(a + 1.3) * tone * .10 + -np.sin(a) * way * .05) * lean, (np.sin(a + 1.3) * tone * .10 + np.cos(a) * way * .05) * lean


def argent():
    tone, feather, border, tx, ty = grains(61, 6, .16)
    cloud, fine, vein = noise(64, 3), noise(65, 60, 1.0), X._hairlines(np.random.default_rng(66), 9)
    t = .58 + .20 * tone + .11 * feather + .08 * cloud + .02 * fine - .16 * border
    col = ramp(np.clip(t, 0, 1), [(0, (0x9C, 0xA8, 0xBC)), (.35, (0xCD, 0xD5, 0xE2)), (.65, (0xEC, 0xF0, 0xF5)), (1, (0xFF, 0xFF, 0xFF))])
    col = mix(col, (.99, .97, .92), np.clip(vein * 1.1, 0, 1))
    sm = np.where(vein > .35, .97, np.clip(.74 + .05 * tone + .03 * feather - .16 * border, 0, .86))
    return save("AL_Argent", col, sm, feather * .5 + border * -3.0 + vein * 3, .30, 3.0, .62, (tx, ty))


def malachite(seed, k, turns):
    """Bands round eyes: 0 dark .. 1 bright."""
    wx, wy = noise(seed, 3, 3.4) * .26, noise(seed + 1, 3, 3.4) * .26
    rng = np.random.default_rng(seed + 5)
    P, r = rng.uniform(0, 1, (k, 2)), rng.uniform(.75, 1.35, k)
    d = np.full((N, N), 9.0)
    for (x, y), s in zip(P, r):
        ex, ey = (U + wx * .5 - x + .5) % 1 - .5, (V + wy * .5 - y + .5) % 1 - .5
        q = np.hypot(ex, ey) * s
        h = np.clip(.5 + .5 * (d - q) / .035, 0, 1)
        d = d * (1 - h) + q * h - .035 * h * (1 - h)              # one eye's rings run into the next one's
    p = d * turns + noise(seed + 2, 7, 3.0) * .22
    i, f = np.floor(p).astype(int), p - np.floor(p)
    tone = rng.uniform(0, 1, 256)
    tone[::2] = tone[::2] * .45                                   # dark and bright by turns, never the same width
    edge = step(.55, 1.0, f)
    return tone[i % 256] * (1 - edge) + tone[(i + 1) % 256] * edge, f


def emerald():
    band, f = malachite(71, 8, 44)
    cloud, fine = noise(76, 3), noise(77, 90, .9)
    line = np.exp(-((f - .5) / .10) ** 2)
    t = np.clip(.10 + .74 * band + .14 * cloud + .04 * fine - .12 * line * (1 - band), 0, 1)
    col = ramp(t, [(0, (0x02, 0x2A, 0x1C)), (.25, (0x06, 0x5A, 0x3A)), (.55, (0x12, 0x94, 0x5E)), (.8, (0x3F, 0xC9, 0x8A)), (1, (0x9C, 0xF0, 0xC4))])
    gold = np.clip(X._hairlines(np.random.default_rng(78), 11) * 1.25, 0, 1)
    col = mix(col, (.98, .74, .30), gold)
    sm = np.where(gold > .4, .97, .80 + .04 * band)
    return save("AL_Emerald", col, sm, band * .5 + gold * 3, .22, 3.2, .16)


def aurum():
    f1, f2, who, *_ = cells(81, 15, .10)
    f3, *_ = cells(82, 34, .10)
    rng = np.random.default_rng(83)
    dent = np.minimum(f1, .75) ** 2 * 1.6 + np.minimum(f3, .7) ** 2 * .35
    tone, cloud, fine = rng.uniform(-1, 1, 225)[who], noise(84, 3), noise(85, 70, 1.0)
    t = np.clip(.55 + .13 * (dent - dent.mean()) + .07 * tone + .15 * cloud + .02 * fine, 0, 1)
    col = ramp(t, [(0, (0xB4, 0x62, 0x14)), (.3, (0xE6, 0x92, 0x24)), (.6, (0xFC, 0xB6, 0x42)), (1, (0xFF, 0xE4, 0x9C))])
    bole = np.clip(X._hairlines(np.random.default_rng(86), 16) * .70, 0, 1) * step(-.25, .4, noise(87, 4))
    col = mix(col, (.42, .16, .05), bole)
    sm = np.clip(.78 + .05 * tone, 0, .87) * (1 - .55 * bole)
    return save("AL_Aurum", col, sm, dent * 7 - bole * 2, .26, 3.0, .62)


def floors():
    base = rt.load_png(os.path.join(LIB, "AL_FloorStone_Albedo.png"))[..., :3]
    lum = base @ LUM
    dark = np.clip((rt.blur(lum, 5.0) - lum) * 9, 0, 1)              # the stone's own cracks
    out = {}
    for name, seed, lines in (("AL_FloorSilver", 91, 34), ("AL_FloorGold", 92, 30), ("AL_FloorGreen", 93, 24)):
        rng = np.random.default_rng(seed)
        vein = np.clip(np.maximum(X._hairlines(rng, lines) * 1.35, dark * .9), 0, 1)
        patch = step(-.10, .55, noise(seed + 10, 4))
        sm = .40 + .08 * noise(seed + 11, 12)
        if name == "AL_FloorSilver":
            tone, feather, border, tx, ty = grains(seed + 20, 7, .20)
            col = base * (1 + patch * (.16 * tone + .10 * feather - .16 * border))[..., None]
            h, sm = feather * .3 * patch - border * patch, sm + patch * .20
        elif name == "AL_FloorGold":
            f1, f2, who, *_ = cells(seed + 20, 30, .5)
            leaf = (rng.uniform(0, 1, 900)[who] < .05 + .17 * patch) * step(.05, .16, f2 - f1) * step(.0, .45, patch + .35)      # flakes of leaf pressed into the stone
            col = mix(base * (1 - .10 * patch)[..., None], (1.0, .98, .96), leaf * .72)
            h, sm, vein = leaf * 1.2, sm + leaf * .36, np.maximum(vein, 0)
        else:
            band, _ = malachite(seed + 20, 6, 22)
            col = base * (1 + patch * (1.05 * band - .52))[..., None]
            h, sm = band * .3 * patch, sm + patch * .24
        col = mix(col, (1.0, 1.0, 1.0), vein)
        sm = np.where(vein > .45, .97, np.minimum(sm, .84))
        height = (lum - rt.blur(lum, 12.0)) * 8 + h + vein * 2.4
        out[name] = save(name, col, sm, height, .40, 6.4, 0.0)
    return out


def flasks():
    import bpy
    img = bpy.data.images.load(os.path.join(HERE, "textures", "AL_FlaskGlass.png"))
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    a = a.reshape(h, w, 4)
    lum, sat = a[..., :3].max(-1), a[..., :3].max(-1) - a[..., :3].min(-1)
    for name, hue in (("AL_FlaskSilver", (.86, .93, 1.0)), ("AL_FlaskEmerald", (.10, .92, .50))):
        c = a.copy()
        c[..., :3] = lum[..., None] * (np.array(hue) * sat[..., None] + (1 - sat[..., None]))
        o = bpy.data.images.new(name, w, h, alpha=True)
        o.colorspace_settings.name = "Non-Color"
        o.pixels.foreach_set(np.clip(c, 0, 1).ravel())
        o.filepath_raw, o.file_format = os.path.join(HERE, "textures", name + ".png"), "PNG"
        o.save()
        print("AL_MINERAL", name)


def smoke():
    """Four noises in one tile (numbers): r, g soft clouds of the same kind, b finer ones, a round heads."""
    def even(a):
        a = a - a.mean()
        return np.clip(.5 + .5 * np.tanh(a / a.std() * .48), 0, 1)

    def pushed(a, seed, far):
        x, y = noise(seed, 3, 2.6) * far, noise(seed + 1, 3, 2.6) * far
        i, j = (np.arange(N)[:, None] + y * N) % N, (np.arange(N)[None] + x * N) % N
        i0, j0 = i.astype(int) % N, j.astype(int) % N
        i1, j1, p, q = (i0 + 1) % N, (j0 + 1) % N, i - np.floor(i), j - np.floor(j)
        return (a[i0, j0] * (1 - q) + a[i0, j1] * q) * (1 - p) + (a[i1, j0] * (1 - q) + a[i1, j1] * q) * p

    def cloud(seed, waves, far):
        return even(pushed(pushed(noise(seed, waves, 2.1), seed + 20, far), seed + 40, far * .6))

    def heads(seed, k):
        """Round heads of smoke, smaller ones on them."""
        a = 0
        for n, w in ((k, 1.0), (2 * k, .50), (4 * k, .24)):
            f1, *_ = cells(seed + n, n, .10)
            a = a + w * (1 - np.minimum(f1, 1.0) ** 1.5)
        return even(rt.blur(a.astype(np.float32), 2.0))
    chans = [cloud(201, 3, .035), cloud(231, 3, .035), cloud(261, 7, .012), heads(291, 6)]
    out = np.stack(chans, -1).reshape(N // 2, 2, N // 2, 2, 4).mean((1, 3)).astype(np.float32)
    rt.save_png(out, os.path.join(LIB, "AL_Smoke.png"))
    print("AL_MINERAL AL_Smoke", out.shape, out.reshape(-1, 4).mean(0).round(2))


def goldsand():
    """The east tower's hot sand, the red one's grains in gold."""
    c = rt.load_png(os.path.join(LIB, "AL_RedSand_Albedo.png"))
    t = c[..., :3] @ LUM
    t = np.clip(.5 + (t - t.mean()) / t.std() * .16, 0, 1)
    c[..., :3] = ramp(t, [(0, (0x6E, 0x3A, 0x06)), (.5, (0xC8, 0x80, 0x12)), (1, (0xF8, 0xCC, 0x52))])
    rt.save_png(c.astype(np.float32), os.path.join(LIB, "AL_GoldSand_Albedo.png"))
    shutil.copyfile(os.path.join(LIB, "AL_RedSand_Normal.png"), os.path.join(LIB, "AL_GoldSand_Normal.png"))
    print("AL_MINERAL AL_GoldSand")
    return dict(json.load(open(os.path.join(LIB, "al_textures.json"), encoding="utf-8"))["AL_RedSand"], mean="#C88012")


def topaz():
    """The red crystal's picture in the east's gold."""
    c = rt.load_png(os.path.join(HERE, "textures", "AL_Cinnabar.png"))
    lo, hi = c.min(-1), c.max(-1)
    out = np.stack((hi * 1.02, hi * .60 + lo * .42, lo * .72 + hi * .05), -1)
    rt.save_png(np.clip(out, 0, 1).astype(np.float32), os.path.join(HERE, "textures", "AL_Topaz.png"))
    print("AL_MINERAL AL_Topaz")


def main():
    path = os.path.join(LIB, "al_textures.json")
    info = json.load(open(path, encoding="utf-8"))
    want = ARGS[0].split(",") if ARGS else ["argent", "emerald", "aurum", "floors", "flasks", "smoke", "topaz", "goldsand"]
    for w in want:
        got = globals()[w]()
        if w == "floors":
            info.update(got)
        elif got:
            info["AL_GoldSand" if w == "goldsand" else "AL_" + w.capitalize()] = got
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)


main()
