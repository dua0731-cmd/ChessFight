# The guard treasure arch's navy stone (rv_guard_arch_model.py), one seamless tile every STONE_M metres:
#   textures/RV_ArchStone_Albedo.png   RGB navy stone, A smoothness (URP Lit, albedo-alpha smoothness)
#   textures/RV_ArchStone_Normal.png   tangent-space normal (OpenGL, green up)
# Kept under ArtSource until the door goes into Unity (the user, 12-02: not in Unity yet). Fine grain, cloudy darker and
# lighter patches, small pits and chips; the blocks' joints are the model's own gaps. Run with Blender's bundled Python:
#   & "C:\Program Files\Blender Foundation\Blender 5.2\5.2\python\bin\python.exe" ArtSource/PawnRush/RoyalVaultModels/rv_guard_arch_textures.py
import os, struct, zlib
import numpy as np

N = 1024
STONE_M = 2.0                 # metres a tile in the game
SEED = 2026120203
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "textures")
rng = np.random.default_rng(SEED)
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)


def tile_noise(scale, octaves=4, falloff=.55):
    """Seamless noise: sums of waves whose whole periods fit the tile."""
    out = np.zeros((N, N), np.float32)
    amp = 1.0
    for o in range(octaves):
        k = scale * (2 ** o)
        for _ in range(3):
            fx, fy = rng.integers(-k, k + 1, 2)
            if fx == 0 and fy == 0:
                fx = k
            ph = rng.uniform(0, 2 * np.pi)
            out += amp * np.sin(2 * np.pi * (fx * xx + fy * yy) / N + ph)
        amp *= falloff
    return (out - out.min()) / (out.max() - out.min() + 1e-6)


def blur(a, r):
    out = a.copy()
    for axis in (0, 1):
        acc = np.zeros_like(out)
        for k in range(-r, r + 1):
            acc += np.roll(out, k, axis)
        out = acc / (2 * r + 1)
    return out


cloud = tile_noise(2, 4)
mottle = tile_noise(6, 3)
grain = blur(rng.random((N, N)).astype(np.float32), 1)
height = .55 * cloud + .3 * mottle + .15 * grain

# pits and chips: small dark dents
pits = np.zeros((N, N), np.float32)
for _ in range(420):
    cx, cy, r = rng.uniform(0, N), rng.uniform(0, N), rng.uniform(2, 9)
    dx = (xx - cx + N / 2) % N - N / 2
    dy = (yy - cy + N / 2) % N - N / 2
    pits = np.maximum(pits, np.clip(1 - np.sqrt(dx * dx + dy * dy) / r, 0, 1) ** 1.5 * rng.uniform(.4, 1))
height -= .35 * pits

# colour: deep navy, cloudy lighter slate-blue, cool grey speckle; pits darker
dark = np.array([.050, .062, .120], np.float32)
light = np.array([.135, .160, .265], np.float32)
t = np.clip(.25 + .9 * (cloud - .5) + .35 * (mottle - .5), 0, 1)[..., None]
albedo = dark * (1 - t) + light * t
albedo *= (.88 + .24 * grain)[..., None]
speck = (rng.random((N, N)) > .992).astype(np.float32)
albedo += blur(speck, 1)[..., None] * np.array([.10, .11, .13], np.float32)
albedo *= (1 - .55 * pits)[..., None]
albedo = np.clip(albedo, 0, 1)
smooth = np.clip(.22 + .12 * (1 - grain) - .15 * pits, 0, 1)

strength = 2.2
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * .5 * strength
dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * .5 * strength
nx, ny, nz = -dx, -dy, np.ones_like(dx)
ln = np.sqrt(nx * nx + ny * ny + nz * nz)
normal = np.stack([nx / ln, ny / ln, nz / ln], -1) * .5 + .5


def write_png(path, a):
    a = (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
    h, w, ch = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if ch == 4 else 2, 0, 0, 0))
                           + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))
    print("wrote", path)


os.makedirs(OUT, exist_ok=True)
# albedo is linear above; PNG albedo is sRGB
srgb = np.where(albedo <= .0031308, albedo * 12.92, 1.055 * np.power(albedo, 1 / 2.4) - .055)
write_png(os.path.join(OUT, "RV_ArchStone_Albedo.png"), np.concatenate([srgb, smooth[..., None]], -1)[::-1])
write_png(os.path.join(OUT, "RV_ArchStone_Normal.png"), normal[::-1])
