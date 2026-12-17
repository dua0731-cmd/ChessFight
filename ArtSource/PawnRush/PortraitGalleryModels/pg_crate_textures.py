"""Royal portrait gallery: the workshop crates' own wood and iron (pg-floor, 2026-12-11; the user: "재질이랑 텍스쳐 맞춰").

    blender -b --factory-startup --python pg_crate_textures.py

The library's PG_Wood is a tile of narrow planks (its joints drew boards across the crates' own boards) and PG_Iron is a
near-black plate; PG_A04's crate is broad satin honey boards with a soft long grain and warm grey-brown iron. Both are
drawn here, exactly periodic (filtered noise on the torus), in the colours measured on the sheet
(stills/g1/ref/A04_crate_long.png): wood median #D97E2A, dark #A65319, light #F7B55B; iron #644B45, dark #513A34,
light #8A726A. The grain runs along the tile's u: pg_g0_crates.py lays each board's u along its length.

Into textures/library as PG_CrateWood / PG_CrateIron (+ their rows in pg_textures.json), like pg_textures.py's tiles;
pg_unity_materials.py writes the Unity materials from there.
"""
import json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "BanquetHall"))
import bh_textures as bt          # noqa: E402
rt = bt.rt

LIB = os.path.join(HERE, "textures", "library")
N = 1024
LUM = np.array([.2126, .7152, .0722], np.float32)
rng = np.random.default_rng(1211)


def _noise(sx, sy):
    """Periodic noise, normalised: white noise filtered with a gaussian of `sx`, `sy` cycles per tile."""
    f = np.fft.fft2(rng.standard_normal((N, N)))
    fy = np.fft.fftfreq(N)[:, None] * N
    fx = np.fft.fftfreq(N)[None, :] * N
    g = np.real(np.fft.ifft2(f * np.exp(-(fx / sx) ** 2 - (fy / sy) ** 2)))
    return ((g - g.mean()) / g.std()).astype(np.float32)


def _ramp(t, dark, mid, light):
    d, m, l = (rt.hexc(c) for c in (dark, mid, light))
    t = np.clip(t, 0, 1)[..., None]
    lo = d + (m - d) * np.clip(t * 2, 0, 1)
    hi = m + (l - m) * np.clip(t * 2 - 1, 0, 1)
    return np.where(t < .5, lo, hi).astype(np.float32)


def wood():
    """Satin boards: a soft long figure that wanders (the sheet's cathedral lines), little streaking."""
    y = np.arange(N, dtype=np.float32)[:, None] / N
    streak = _noise(2, 24)                # broad soft light and dark along u
    warp = _noise(2, 2)                   # the figure's wander
    phase = (y * 5 + .28 * warp) * 2 * np.pi
    ring = np.clip(np.sin(phase) * 3 - 2.4, 0, 1)        # soft growth lines, five across a tile, wandering
    fine = _noise(4, 90)
    t = .55 + .06 * streak + .015 * fine - .12 * ring
    col = _ramp(t, "#A65319", "#D97E2A", "#F7B55B")
    h = .3 * streak + .1 * fine - .8 * ring
    sm = np.clip(.5 + .04 * streak - .06 * ring, 0, 1)
    return col, sm, h, .08


def iron():
    mott = _noise(5, 5)
    pit = _noise(60, 60)
    t = .5 + .14 * mott + .06 * pit
    col = _ramp(t, "#513A34", "#644B45", "#8A726A")
    sm = np.clip(.5 + .08 * mott - .05 * np.abs(pit), 0, 1)
    h = .6 * mott + .4 * pit
    return col, sm, h, .15


SPEC = {"PG_CrateWood": (wood, 1.2, 0.0, "#D97E2A"), "PG_CrateIron": (iron, .8, .6, "#644B45")}


def main():
    os.makedirs(LIB, exist_ok=True)
    path = os.path.join(LIB, "pg_textures.json")
    info = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    for name, (fn, tile, metal, target) in SPEC.items():
        col, sm, h, strength = fn()
        rt.save_png(np.concatenate([col, sm[..., None]], -1), os.path.join(LIB, name + "_Albedo.png"))
        rt.save_png(rt.normal_map(h, strength), os.path.join(LIB, name + "_Normal.png"))
        rgb = col.reshape(-1, 3).mean(0)
        info[name] = {"tile": tile, "metallic": metal, "smoothness": float(sm.mean()), "size": N,
                      "mean": "#%02X%02X%02X" % tuple(int(round(v * 255)) for v in rgb), "target": target,
                      "source": "drawn (pg_crate_textures.py), PG_A04 crate colours"}
        print("PG_TEX", name, info[name])
    json.dump(info, open(path, "w", encoding="utf-8"), indent=1)


if __name__ == "__main__":
    main()
