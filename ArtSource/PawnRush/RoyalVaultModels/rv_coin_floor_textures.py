# The royal vault's pit floor: a sea of gold coins (user 12-02: "금고실 바닥 ... 바닥에서 은은한 골드 향이 나는 분위기").
# Bakes one seamless tile (it repeats every RoyalVaultGoldFloor.TileMetres in the game) into
#   Assets/Art/RoyalVault/Textures/RV_CoinFloor_Albedo.png   RGB gold, A smoothness (URP Lit, albedo-alpha smoothness)
#   Assets/Art/RoyalVault/Textures/RV_CoinFloor_Normal.png   tangent-space normal (OpenGL, green up)
# Coins are dropped in layers, painter's order: each a slightly tilted disc with a raised rim and a struck face (ring and
# boss); the gaps between them are dark old gold. Run with Blender's bundled Python (it has numpy; `python` on this PC is
# a Store stub):
#   & "C:\Program Files\Blender Foundation\Blender 5.2\5.2\python\bin\python.exe" ArtSource/PawnRush/RoyalVaultModels/rv_coin_floor_textures.py
import os, struct, zlib
import numpy as np

N = 1024                      # pixels a tile
TILE_M = 4.0                  # metres a tile in the game (RoyalVaultGoldFloor.TileMetres)
PX = N / TILE_M               # pixels a metre
SEED = 20261202
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "RoyalVault", "Textures")

rng = np.random.default_rng(SEED)
height = np.zeros((N, N), np.float32)
albedo = np.zeros((N, N, 3), np.float32)
smooth = np.zeros((N, N), np.float32)

# the floor under the coins: dark old gold, a little mottled
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
def tile_noise(scale, octaves=3):
    out = np.zeros((N, N), np.float32)
    amp = 1.0
    for o in range(octaves):
        k = scale * (2 ** o)
        ph = rng.uniform(0, 2 * np.pi, 4)
        out += amp * (np.sin(2 * np.pi * k * xx / N + ph[0]) * np.sin(2 * np.pi * k * yy / N + ph[1])
                      + np.sin(2 * np.pi * (k + 1) * (xx + yy) / N + ph[2]) * .5)
        amp *= .5
    return (out - out.min()) / (out.max() - out.min() + 1e-6)
mottle = tile_noise(3)
albedo[:] = np.stack([.34, .22, .07]) * (.75 + .5 * mottle[..., None])
smooth[:] = .35
height[:] = -.5

GOLD = [np.array(c, np.float32) / 255 for c in [(255, 205, 96), (246, 190, 80), (236, 176, 70), (255, 214, 120), (214, 158, 62)]]

def coin(cx, cy, radius, base, tilt_dir, tilt, squash, rot, colour, worn):
    r = int(np.ceil(radius)) + 2
    ix = (np.arange(int(cx) - r, int(cx) + r + 1)) % N
    iy = (np.arange(int(cy) - r, int(cy) + r + 1)) % N
    gx, gy = np.meshgrid(np.arange(int(cx) - r, int(cx) + r + 1) - cx, np.arange(int(cy) - r, int(cy) + r + 1) - cy)
    # a disc squashed along `rot` (a coin lying a little on its edge)
    c, s = np.cos(rot), np.sin(rot)
    u = (gx * c + gy * s) / squash
    v = -gx * s + gy * c
    d = np.sqrt(u * u + v * v) / radius            # 0 centre .. 1 edge
    inside = d < 1.0
    if not inside.any():
        return
    # struck face: raised rim, a ring, a boss in the middle; the edge rounds off
    rim = np.clip((d - .82) / .1, 0, 1) * np.clip((1 - d) / .06, 0, 1)
    ring = np.exp(-((d - .55) / .05) ** 2) * .35
    boss = np.exp(-(d / .28) ** 2) * .45
    relief = (rim * .9 + ring + boss) * worn
    slope = (gx * np.cos(tilt_dir) + gy * np.sin(tilt_dir)) / radius * tilt
    h = base + .35 + relief * .25 + slope
    sub_h = height[np.ix_(iy, ix)]
    sub_a = albedo[np.ix_(iy, ix)]
    sub_s = smooth[np.ix_(iy, ix)]
    shade = (.9 + .2 * relief)[..., None] * (1 - .25 * np.clip(d - .9, 0, 1)[..., None] / .1)
    col = colour[None, None, :] * shade
    sub_h[inside] = h[inside]
    sub_a[inside] = col[inside]
    sub_s[inside] = (.78 + .12 * relief - .1 * (1 - worn))[inside]
    height[np.ix_(iy, ix)] = sub_h
    albedo[np.ix_(iy, ix)] = sub_a
    smooth[np.ix_(iy, ix)] = sub_s

layers = [(520, 0.0), (420, .45), (260, .9), (90, 1.35)]
for count, base in layers:
    for _ in range(count):
        radius = rng.uniform(.09, .14) * PX             # 18 - 28 cm across (read from the way, 9 m up)
        colour = GOLD[rng.integers(len(GOLD))] * rng.uniform(.88, 1.06)
        coin(rng.uniform(0, N), rng.uniform(0, N), radius, base + rng.uniform(-.15, .15),
             rng.uniform(0, 2 * np.pi), rng.uniform(.05, .45), rng.uniform(.62, 1.0), rng.uniform(0, np.pi),
             colour, rng.uniform(.55, 1.0))

# contact shadows: a pixel well under its neighbourhood is darker (a cheap cavity)
def blur(a, r):
    out = a.copy()
    for axis in (0, 1):
        acc = np.zeros_like(out)
        for k in range(-r, r + 1):
            acc += np.roll(out, k, axis)
        out = acc / (2 * r + 1)
    return out
cavity = np.clip((blur(height, 6) - height) * 1.4, 0, .6)
albedo *= (1 - cavity)[..., None]
smooth *= (1 - .5 * cavity)
albedo = np.clip(albedo * (.96 + .08 * tile_noise(17, 2))[..., None], 0, 1)

# normal from height (wrapping), OpenGL green-up
strength = 3.2
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * .5 * strength
dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * .5 * strength
# (array row y becomes the texture's v once the rows are flipped for the PNG, so both slopes are plain -dh)
nx, ny, nz = -dx, -dy, np.ones_like(dx)
ln = np.sqrt(nx * nx + ny * ny + nz * nz)
normal = np.stack([nx / ln, ny / ln, nz / ln], -1) * .5 + .5

def write_png(path, rgb_or_rgba):
    a = (np.clip(rgb_or_rgba, 0, 1) * 255 + .5).astype(np.uint8)
    h, w, ch = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if ch == 4 else 2, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    open(path, "wb").write(png)
    print("wrote", path)

os.makedirs(OUT, exist_ok=True)
# PNG rows run top to bottom; flip so the image's v matches Unity's (row 0 at the bottom)
write_png(os.path.join(OUT, "RV_CoinFloor_Albedo.png"), np.concatenate([albedo, smooth[..., None]], -1)[::-1])
write_png(os.path.join(OUT, "RV_CoinFloor_Normal.png"), normal[::-1])
