"""Painted-normal dabs: the second design of the paint layer (2026-11-26).

One dab layout drives normal, roughness and tint together, as paintlayer.py does, but every dab is a FLAT facet: one
small lean for the whole dab, one roughness step, one tint step. Real light and highlights then break dab by dab, which
is what a painted normal map does. There is no relief at all: no ridges along the edges, no bristle grooves, no cupped
middle, no lips. (Those made the first design read as scratches and embossing; the same lesson as the 11-22 Unity test:
normals need clean-edged strokes.)

Dabs are laid in passes, big ones first and smaller touches over them. The outline of a dab is a flat brush's: slightly
wavy sides, a rounded landing end, a lifting end that narrows and breaks into a few dry streaks.

Writes the same files as paintlayer.save_textures (stroke_normal / stroke_rough / stroke_tint / stroke_height), so
paintlayer.build_group and add_layer read them unchanged.

  import paintdabs as PD
  d = PD.save_textures('C:/cf-art/gen/study/paintdabs/tex')
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import paintlayer as PL  # noqa: E402

DEFAULTS = dict(
    size=2048,           # texture pixels across the tile
    tile_m=2.4,          # metres of surface one tile covers
    passes=((0.62, 0.30, 2.3), (0.40, 0.20, 0.9), (0.22, 0.11, 0.30)),   # (length m, width m, coverage) per pass
    jitter=0.35,         # +- fraction on length and width
    angle_deg=4.0,       # the dabs' common direction in texture space (0 = along u)
    patch_deg=42.0,      # broad swing of that direction between areas of the tile (a smooth tiling field)
    spread_deg=18.0,     # +- random spread per dab
    lean_deg=3.5,        # typical lean of a dab's facet (one sigma, any direction); cut at 2 sigma
    curve=0.30,          # how much the lean changes from the dab's start to its end (the brush pressing, then lifting)
    wobble=0.07,         # wavy sides (fraction of the half width)
    narrow=0.30,         # width lost toward the lifting end
    round=0.9,           # how round the ends are (x half width)
    ragged=0.07,         # uneven lifting end (fraction of the length)
    sheen=0.38,          # spread of the dabs' roughness step (one sigma of the signed -1..1 value)
    dry=0.12,            # the last part of the dab that breaks into dry streaks (fraction of the length; 0 = none)
    streaks=5,           # streaks across the dab there
    soft_px=1.6,         # edge softness in pixels (anti-aliasing only; the edges stay clean)
    value=0.035,         # +- value step of a dab's tint (most dabs sit near the ground colour)
    accent=0.06,         # share of dabs that take a stronger step (x2.2)
    hue=0.030,           # +- warm/cool lean of a dab's tint
    broad=0.030,         # +- broad value drift between areas (sampled per dab)
    seed=23,
)


def make_dabs(**kw):
    p = dict(DEFAULTS)
    p.update(kw)
    N = int(p['size'])
    px = p['tile_m'] / N
    rng = np.random.default_rng(p['seed'])
    GX = np.zeros((N, N), np.float32)                  # facet slope along texture u
    GY = np.zeros((N, N), np.float32)                  # along texture v (up)
    R = np.zeros((N, N), np.float32)
    T = np.ones((N, N, 3), np.float32)
    LV = np.full((N, N), 0.5, np.float32)              # a flat level per dab, for the preview only
    ID = np.full((N, N), -1, np.int32)
    dir_f = PL._field(N, rng)
    broad_f = PL._field(N, rng, terms=4)
    hue_f = PL._field(N, rng, terms=2)
    warm = np.array([1.0, 0.0, -1.0], np.float32)
    sig = math.tan(math.radians(p['lean_deg']))
    soft = float(p['soft_px'])
    s_id = 0
    for L_m, W_m, cover in p['passes']:
        L0, W0 = L_m / px, W_m / px
        count = int(cover * (N * N) / (L0 * W0 * 0.8))
        for _ in range(count):
            cx, cy = rng.uniform(0, N), rng.uniform(0, N)
            L = L0 * rng.uniform(1 - p['jitter'], 1 + p['jitter'])
            W = W0 * rng.uniform(1 - p['jitter'], 1 + p['jitter'])
            ang = math.radians(p['angle_deg'] + p['patch_deg'] * dir_f(cx / N, cy / N)
                               + rng.uniform(-p['spread_deg'], p['spread_deg']))
            if rng.random() < 0.5:
                ang += math.pi
            ca, sa = math.cos(ang), math.sin(ang)
            hw = W / 2
            reach = int(math.ceil(0.5 * math.hypot(L, W) * 1.15)) + 3
            xs = np.arange(int(cx) - reach, int(cx) + reach + 1)
            ys = np.arange(int(cy) - reach, int(cy) + reach + 1)
            dx = (xs[None, :] + 0.5 - cx).astype(np.float32)
            dy = -(ys[:, None] + 0.5 - cy).astype(np.float32)
            u = dx * ca + dy * sa + L / 2
            v = -dx * sa + dy * ca
            un = np.clip(u / L, 0, 1)
            ph = rng.uniform(0, 2 * math.pi, 5)
            # ---- outline
            wave = 0.6 * np.cos(2 * math.pi * 1.1 * un + ph[0]) + 0.4 * np.cos(2 * math.pi * 2.3 * un + ph[1])
            hw_e = hw * (1 + p['wobble'] * wave) * (1 - p['narrow'] * un ** 1.5)
            a = v / np.maximum(hw_e, 1e-3)
            aa = np.abs(a)
            endwave = 0.5 + 0.5 * (0.6 * np.cos(math.pi * 1.3 * a + ph[2]) + 0.4 * np.cos(math.pi * 2.9 * a + ph[3]))
            cap = 1 - np.sqrt(np.clip(1 - np.clip(aa, 0, 1) ** 2, 0, 1))
            end_u = L * (1 - p['ragged'] * endwave) - p['round'] * hw * cap
            start_u = 0.45 * p['round'] * hw * cap
            alpha = (np.clip((1 - aa) * hw_e / soft, 0, 1) * np.clip((end_u - u) / soft, 0, 1)
                     * np.clip((u - start_u) / soft, 0, 1))
            if p['dry'] > 0 and p['streaks'] > 0:
                # dry streaks at the lifting end: the dab's cover thins there strand by strand (outline only, no relief)
                t = np.clip((u - (end_u - p['dry'] * L)) / max(1.0, p['dry'] * L), 0, 1)       # 0 .. 1 over the dry part
                strand = 0.5 + 0.5 * (0.62 * np.cos(math.pi * p['streaks'] * 0.66 * a + ph[4])
                                      + 0.38 * np.cos(math.pi * p['streaks'] * 1.42 * a + ph[0]))   # uneven strands
                gap = np.clip((strand - (1.15 - 1.3 * t)) / 0.12, 0, 1)                        # gaps open toward the end
                alpha = alpha * (1 - gap)
            if not alpha.any():
                continue
            # ---- one facet: a lean for the whole dab, a little more at the start than at the end
            lean = np.clip(rng.normal(0, sig, 2), -2 * sig, 2 * sig)
            la = (lean[0] * ca + lean[1] * sa)                 # the lean's part along the dab
            k_along = 1 + p['curve'] * (1 - 2 * un)            # press, then lift
            gx = lean[0] + la * (k_along - 1) * ca
            gy = lean[1] + la * (k_along - 1) * sa
            # ---- one tint step, one sheen step
            # mostly LIGHTER than the ground: a darker dab reads as a damp stain, a lighter one as paint
            step = rng.uniform(-0.3, 1.0) * p['value'] * (1.8 if rng.random() < p['accent'] else 1.0)
            kv = step + p['broad'] * broad_f(cx / N, cy / N)
            hu = p['hue'] * (0.6 * rng.uniform(-1, 1) + 0.4 * hue_f(cx / N, cy / N))
            tint = (1 + kv) * (1 + hu * warm)
            rough = float(np.clip(rng.normal(0, p['sheen']), -1, 1))   # most dabs near the ground sheen, few far off
            level = rng.uniform(0.15, 0.85)
            iy, ix = np.ix_(ys % N, xs % N)
            al = alpha.astype(np.float32)
            GX[iy, ix] = GX[iy, ix] * (1 - al) + al * gx
            GY[iy, ix] = GY[iy, ix] * (1 - al) + al * gy
            R[iy, ix] = R[iy, ix] * (1 - al) + al * rough
            T[iy, ix] = T[iy, ix] * (1 - al[..., None]) + al[..., None] * tint[None, None, :]
            LV[iy, ix] = LV[iy, ix] * (1 - al) + al * level
            ID[iy, ix] = np.where(al > 0.5, s_id, ID[iy, ix])
            s_id += 1
    for ax in (0, 1):                                  # light 1-2-1 blur (anti-aliasing), wrapping
        GX = 0.25 * np.roll(GX, 1, ax) + 0.5 * GX + 0.25 * np.roll(GX, -1, ax)
        GY = 0.25 * np.roll(GY, 1, ax) + 0.5 * GY + 0.25 * np.roll(GY, -1, ax)
    nrm = np.stack([-GX, -GY, np.ones_like(GX)], -1)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    p['dabs'] = s_id
    p['uncovered'] = float((ID < 0).mean())
    return dict(height=LV, normal=nrm.astype(np.float32), rough=np.clip(R, -1, 1), tint=T, id=ID, params=p)


def save_textures(out_dir, **kw):
    d = make_dabs(**kw)
    PL.write_png(os.path.join(out_dir, 'stroke_normal.png'), d['normal'] * 0.5 + 0.5, 16)
    PL.write_png(os.path.join(out_dir, 'stroke_rough.png'), d['rough'] * 0.5 + 0.5, 8)
    PL.write_png(os.path.join(out_dir, 'stroke_tint.png'), d['tint'] * 0.5, 8)
    PL.write_png(os.path.join(out_dir, 'stroke_height.png'), d['height'], 16)
    np.save(os.path.join(out_dir, 'stroke_id.npy'), d['id'])          # which dab covers each texel (paintmesh.py)
    with open(os.path.join(out_dir, 'stroke_params.txt'), 'w') as f:
        for k, v in d['params'].items():
            f.write('%s = %r\n' % (k, v))
    return d


if __name__ == '__main__':
    import sys
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    out = args[0] if args else 'C:/cf-art/gen/study/paintdabs/tex'
    kv = {}
    for a in args[1:]:
        k, v = a.split('=', 1)
        kv[k] = int(v) if k in ('size', 'streaks', 'seed') else float(v)
    d = save_textures(out, **kv)
    PL.sheet(d, os.path.join(os.path.dirname(out.rstrip('/\\')), 'dab_textures.png'))
    print('PAINTDABS %d dabs, uncovered %.4f, written %s' % (d['params']['dabs'], d['params']['uncovered'], out))
