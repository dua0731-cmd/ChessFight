# The royal vault's walls: old slate-indigo lime plaster (user 12-02, with a crop of the concept art:
# "금고실 벽을 지금보다 사진처럼 텍스쳐를 만들고 싶어"). Replaces the flat navy linen weave of R963 - R987.
# The crop's wall reads as a greyed blue-violet (about sRGB 55 55 78 under the art's light), cloudy, with darker
# blotches and a matte face; this bakes that as one seamless tile into
#   Assets/Art/RoyalVault/Textures/RV_WallNavy_Albedo.png   RGB plaster, A smoothness (URP Lit, albedo-alpha smoothness)
#   Assets/Art/RoyalVault/Textures/RV_WallNavy_Normal.png   tangent-space normal (OpenGL, green up)
# The walls carry metre UVs (rv_kit), so the tile covers TILE_M metres when RV_WallNavy.mat's tiling is 1 / TILE_M.
# Every field is noise shaped in the frequency domain, so the tile wraps without seams. Run with Blender's bundled Python
# (it has numpy; `python` on this PC is a Store stub):
#   & "C:\Program Files\Blender Foundation\Blender 5.2\5.2\python\bin\python.exe" ArtSource/PawnRush/RoyalVaultModels/rv_wall_plaster_textures.py [out_dir]
import os, struct, sys, zlib
import numpy as np

N = 1024                      # pixels a tile (the import caps at 1024)
TILE_M = 4.0                  # metres a tile in the game (RV_WallNavy.mat tiling .25)
SEED = 20261202
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "Art", "RoyalVault", "Textures")

rng = np.random.default_rng(SEED)
fy = np.fft.fftfreq(N)[:, None] * N           # cycles a tile, rows (v)
fx = np.fft.fftfreq(N)[None, :] * N           # cycles a tile, columns (u)

def field(lo, hi, beta=1.0, stretch_v=1.0):
    """Seamless noise with features between lo and hi cycles a tile; stretch_v > 1 makes them run up the wall."""
    f = np.sqrt(fx * fx + (fy * stretch_v) ** 2)
    f[0, 0] = 1e9
    band = np.exp(-(lo / f) ** 4) * np.exp(-(f / hi) ** 2) / f ** beta
    spec = np.fft.fft2(rng.standard_normal((N, N))) * band
    out = np.real(np.fft.ifft2(spec)).astype(np.float32)
    return (out - out.mean()) / (out.std() + 1e-9)

def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)

# --- the plaster's colour -----------------------------------------------------------------------------------------
# metres -> cycles a tile: feature size s metres is TILE_M / s cycles
cloud = field(1.0, 4.0, 1.2)                  # broad 1 - 4 m clouds of lighter and darker wash
blot = field(3.0, 10.0, .8)                   # .4 - 1.3 m blotches (the dark patches in the crop)
spot = field(10.0, 40.0, .6)                  # 10 - 40 cm stains
tint = field(1.5, 5.0, 1.0)                   # where the wash leans blue or violet
streak = field(1.0, 14.0, .9, stretch_v=6.0)  # faint vertical run-down marks
grain = field(120.0, 400.0, .2)               # sand in the lime

BLUE = np.array([49, 54, 82], np.float32) / 255     # sRGB, a little lighter than the crop (it is lit darkly there)
VIOLET = np.array([57, 53, 82], np.float32) / 255
w = smoothstep(-1.2, 1.2, tint)[..., None]
albedo = BLUE * (1 - w) + VIOLET * w

shade = 1 + .15 * cloud
dark = smoothstep(-.4, 2.4, blot) * .24 + smoothstep(1.2, 3.0, spot) * .07 + smoothstep(.4, 2.4, streak) * .10
light = smoothstep(.6, 2.6, -blot) * .08                                  # a few paler, worn-thin patches
shade = shade * (1 - dark) * (1 + light) * (1 + .035 * grain)
albedo = np.clip(albedo * shade[..., None], 0, 1)

# --- the plaster's face ---------------------------------------------------------------------------------------------
trowel = field(6.0, 30.0, 1.0, stretch_v=.35)       # long, low trowel swells (wider than tall)
pits = field(60.0, 200.0, .3)
height = .55 * trowel + .25 * field(20.0, 80.0, .8) + .10 * pits + .20 * smoothstep(-.4, 2.4, blot)
height -= .35 * smoothstep(1.4, 2.6, -pits)                                # small pits
cavity = np.clip(-height * .04, 0, .08)
albedo *= (1 - cavity)[..., None]

# matte lime with a faint sheen where it was burnished; stains are duller
smooth = np.clip(.20 + .05 * cloud - .08 * dark - .04 * smoothstep(1.4, 2.6, -pits), .06, .32)

# normal from height (wrapping), OpenGL green-up; same convention as rv_coin_floor_textures.py
strength = .9
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * .5 * strength
dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * .5 * strength
nx, ny, nz = -dx, -dy, np.ones_like(dx)
ln = np.sqrt(nx * nx + ny * ny + nz * nz)
normal = np.stack([nx / ln, ny / ln, nz / ln], -1) * .5 + .5

def write_png(path, rgb_or_rgba):
    a = (np.clip(rgb_or_rgba, 0, 1) * 255 + .5).astype(np.uint8)
    h, w_, ch = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w_, h, 8, 6 if ch == 4 else 2, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    open(path, "wb").write(png)
    print("wrote", path)

os.makedirs(OUT, exist_ok=True)
print("albedo mean sRGB", (albedo.reshape(-1, 3).mean(0) * 255).round(1), "smoothness mean", round(float(smooth.mean()), 3))
# PNG rows run top to bottom; flip so the image's v matches Unity's (row 0 at the bottom)
write_png(os.path.join(OUT, "RV_WallNavy_Albedo.png"), np.concatenate([albedo, smooth[..., None]], -1)[::-1])
write_png(os.path.join(OUT, "RV_WallNavy_Normal.png"), normal[::-1])
