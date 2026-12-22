"""The tigers' hill's lawn (R1121, 2026-12-21, the user on the Play: "호랑이 언덕이 텍스쳐가 허전해 보임").

    blender -b --factory-startup --python rm_hill_grass.py

The concept panel's hill (RM_A2_playful_feeding_day.png): a mown lawn in big soft light and dark patches, yellow-green where
the sun dries it, little white, pink and yellow flowers dotted over it, a few clover-dark spots. One 2048 tile for 16 m of
the hill (the builder's hill mesh has UV = x, z / 4 m; RM_HillGrass's scale is 1/4): the zoo's grass tile (RM_Grass, 8 m a
1024 px tile) repeated 2 x 2 under the patches, everything periodic over the tile so it repeats without seams.
Writes Assets/Art/RoyalMenagerie/Textures/RM_HillGrass_Albedo.png (+ _Normal: RM_Grass's repeated) and
Assets/Resources/RoyalMenagerie/Materials/RM_HillGrass.mat (URP Lit); RoyalMenagerieDressing.Hill puts it on the hill.
"""
import math, os, random, sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_unity_materials as um   # noqa: E402

ru = um.ru
ROOT = um.ROOT
TEX_REL = um.ART_REL + "/Textures"
N = 2048
TILE_M = 16.0


def load(rel):
    img = bpy.data.images.load(os.path.join(ROOT, rel))
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, img.channels)
    return px[..., :3]


def tiled(px):
    """The 1024 tile 2 x 2 into N (8 m each -> 16 m)."""
    h, w = px.shape[:2]
    big = np.tile(px, (2, 2, 1))
    if big.shape[0] != N:
        ys = (np.arange(N) * big.shape[0] / N).astype(int)
        xs = (np.arange(N) * big.shape[1] / N).astype(int)
        big = big[ys][:, xs]
    return big


def periodic_noise(rnd, octaves):
    """Smooth noise that repeats over the tile: a sum of waves with whole-number frequencies."""
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N * 2 * math.pi
    out = np.zeros((N, N), np.float32)
    for freq, amp, count in octaves:
        for _ in range(count):
            fx, fy = rnd.randint(-freq, freq), rnd.randint(-freq, freq)
            if fx == 0 and fy == 0:
                fx = freq
            out += amp * np.sin(fx * x + fy * y + rnd.uniform(0, 2 * math.pi))
    out -= out.min()
    return out / max(out.max(), 1e-6)


def save(px, rel, alpha=None):
    img = bpy.data.images.new("out", N, N, alpha=True)
    rgba = np.ones((N, N, 4), np.float32)
    rgba[..., :3] = np.clip(px, 0, 1)
    if alpha is not None:
        rgba[..., 3] = alpha
    img.pixels[:] = rgba.ravel()
    img.filepath_raw = os.path.join(ROOT, rel)
    img.file_format = "PNG"
    img.save()


def main():
    rnd = random.Random(1121)
    base = tiled(load(TEX_REL + "/RM_Grass_Albedo.png"))
    # big soft patches (2 - 4 m): mown light and shaded dark, a sun-dried yellow-green in places
    patch = periodic_noise(rnd, [(2, 1.0, 5), (4, .55, 6), (8, .25, 8)])
    dry = periodic_noise(rnd, [(3, 1.0, 5), (6, .5, 6)])
    shade = 0.80 + 0.36 * patch                                          # 0.80 .. 1.16
    px = base * shade[..., None]
    yellow = np.clip((dry - .55) * 2.4, 0, 1)[..., None] * .35
    px = px * (1 - yellow) + (px * np.array([1.18, 1.08, .62], np.float32)) * yellow
    # clover-dark spots, soft (15 - 40 cm)
    y, x = np.mgrid[0:N, 0:N]
    m_per_px = TILE_M / N
    for _ in range(140):
        cx, cy, r = rnd.uniform(0, N), rnd.uniform(0, N), rnd.uniform(.15, .4) / m_per_px
        dx = (x - cx + N / 2) % N - N / 2
        dy = (y - cy + N / 2) % N - N / 2
        d2 = (dx * dx + dy * dy) / (r * r)
        k = np.exp(-d2 * 2.2)[..., None] * .22
        px = px * (1 - k) + px * np.array([.72, .86, .7], np.float32) * k
    # little flowers: daisies (white, yellow eye), pink clover heads, yellow buttercups; 2 - 4 cm, in loose drifts
    drift = periodic_noise(rnd, [(3, 1.0, 6), (7, .4, 6)])
    colours = [((.97, .96, .9), (1.0, .82, .2), .5), ((.98, .7, .82), None, .3), ((1.0, .86, .18), None, .2)]
    placed = 0
    while placed < 5200:
        fx, fy = rnd.randrange(N), rnd.randrange(N)
        if rnd.random() > drift[fy, fx] ** 2.2:
            continue
        roll, acc = rnd.random(), 0.0
        for petal, eye, share in colours:
            acc += share
            if roll <= acc:
                break
        r = rnd.uniform(.012, .022) / m_per_px                           # 1.2 - 2.2 cm a radius
        ri = int(math.ceil(r)) + 1
        for oy in range(-ri, ri + 1):
            for ox in range(-ri, ri + 1):
                d = math.hypot(ox, oy) / r
                if d > 1.0:
                    continue
                py, pxx = (fy + oy) % N, (fx + ox) % N
                c = eye if eye is not None and d < .38 else petal
                a = .95 if d < .8 else .95 * (1 - (d - .8) / .2)
                px[py, pxx] = px[py, pxx] * (1 - a) + np.array(c, np.float32) * a
        placed += 1
    a_rel = TEX_REL + "/RM_HillGrass_Albedo.png"
    n_rel = TEX_REL + "/RM_HillGrass_Normal.png"
    rough = np.clip(.86 + .08 * (1 - patch), 0, 1)
    save(px, a_rel, alpha=1.0 - rough)                                   # URP Lit smoothness in the albedo's alpha
    nimg = bpy.data.images.load(os.path.join(ROOT, TEX_REL + "/RM_Grass_Normal.png"))
    nw, nh = nimg.size
    npx = np.array(nimg.pixels[:], dtype=np.float32).reshape(nh, nw, nimg.channels)[..., :3]
    save(tiled(npx), n_rel)

    def tmeta(rel, normal):
        meta = os.path.join(ROOT, rel + ".meta")
        if os.path.exists(meta):
            with open(meta, encoding="utf-8") as f:
                return f.read().split("\n")[1].split()[1]
        g = ru.guid(rel)
        ru.write(rel + ".meta", ru.texture_meta(g, normal, N))
        return g

    ga, gn = tmeta(a_rel, False), tmeta(n_rel, True)
    mat = "%s/RM_HillGrass.mat" % um.MAT_REL
    ru.write(mat, ru.material("RM_HillGrass", ga, gn, 4.0, 0.0))   # tile 4: uv (x/4 m) * 1/4 = one tile per 16 m
    um.mat_meta(mat)
    print("RM_HILL wrote", a_rel, n_rel, mat)


main()
