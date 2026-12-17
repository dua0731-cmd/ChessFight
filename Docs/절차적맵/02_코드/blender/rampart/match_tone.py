"""Bring a picture's colour cast and contrast to those of reference pictures, by measurement.

  blender -b --factory-startup --python match_tone.py -- <src> <dst> --ref a.png,b.png [--wb 1.0] [--levels 1.0]

The image tool leans peach-orange (lit stone hue 59 to 61 where JY's sheets have 69 to 74) and comes out flat. This
tool does two plain corrections and nothing else:
1. White balance: per-channel gains in linear light that move the picture's sunlit-stone colour (the lightest third
   of its stone-like pixels in the lower 60 %) onto the references' mean sunlit-stone colour. --wb scales the step.
2. Levels: one linear stretch of all three channels (display values) so that the 10th and 90th percentile of luma
   land on the references' means. --levels scales the step.
It prints what it measured and what it applied. No filter, no noise, no repainting.
"""
import sys
import numpy as np
import bpy


def load_full(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(im)
    return a[::-1].copy()                           # top row first, RGBA display values


def small(a, w=640):
    step = max(1, a.shape[1] // w)
    return a[::step, ::step, :3]


def to_lin(v):
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


def to_srgb(v):
    v = np.clip(v, 0.0, 1.0)
    return np.where(v <= 0.0031308, v * 12.92, 1.055 * v ** (1 / 2.4) - 0.055)


def lab(rgb):
    lin = to_lin(rgb)
    m = np.array([[0.4124564, 0.3575761, 0.1804375], [0.2126729, 0.7151522, 0.0721750], [0.0193339, 0.1191920, 0.9503041]])
    xyz = lin @ m.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16.0 / 116.0)
    return np.stack([116.0 * f[..., 1] - 16.0, 500.0 * (f[..., 0] - f[..., 1]), 200.0 * (f[..., 1] - f[..., 2])], axis=-1)


def lit_stone(rgb):
    """Median linear colour of the lightest third of the stone-like pixels in the lower 60 % of the picture."""
    h = rgb.shape[0]
    a = rgb[int(h * 0.4):].reshape(-1, 3)
    la = lab(a)
    keep = (np.hypot(la[:, 1], la[:, 2]) < 28.0) & (la[:, 0] > 30.0) & (la[:, 0] < 96.0)
    a, la = a[keep], la[keep]
    hi = np.percentile(la[:, 0], 66.7)
    return np.median(to_lin(a[la[:, 0] >= hi]), axis=0)


def luma_p(rgb):
    y = 0.2126 * rgb[..., 0] + 0.7152 * rgb[..., 1] + 0.0722 * rgb[..., 2]
    return np.percentile(y, [10, 90])


def hexs(lin):
    return '#%02x%02x%02x' % tuple(int(round(float(v) * 255)) for v in to_srgb(np.asarray(lin)))


def main():
    argv = sys.argv[sys.argv.index('--') + 1:]
    src, dst = argv[0], argv[1]
    opt = dict(zip(argv[2::2], argv[3::2]))
    refs = [p for p in opt.get('--ref', '').split(',') if p]
    wb, lv = float(opt.get('--wb', '1.0')), float(opt.get('--levels', '1.0'))

    ref_small = [small(load_full(p)) for p in refs]
    ref_lit = np.mean([lit_stone(r) for r in ref_small], axis=0)
    ref_p = np.mean([luma_p(r) for r in ref_small], axis=0)

    a = load_full(src)
    rgb = a[..., :3]
    s_lit = lit_stone(small(a))
    gains = 1.0 + wb * (ref_lit / s_lit - 1.0)
    if opt.get('--keep_luma', '1') == '1':              # change the hue of the cast only; brightness is the levels step
        y = np.array([0.2126, 0.7152, 0.0722])
        gains = gains * float((s_lit * y).sum() / (s_lit * gains * y).sum())
    print('TONE sunlit stone: picture %s, references %s, gains r %.3f g %.3f b %.3f' % (hexs(s_lit), hexs(ref_lit), *gains))
    rgb = to_srgb(to_lin(rgb) * gains)

    sat = float(opt.get('--sat', '1.0'))                # 3. optional: scale colourfulness round each pixel's own luma
    if abs(sat - 1.0) > 1e-3:
        y = (0.2126 * rgb[..., 0] + 0.7152 * rgb[..., 1] + 0.0722 * rgb[..., 2])[..., None]
        rgb = np.clip(y + (rgb - y) * sat, 0.0, 1.0)
        print('TONE colourfulness x%.2f' % sat)

    p = luma_p(rgb[::4, ::4])
    k = (ref_p[1] - ref_p[0]) / max(p[1] - p[0], 1e-4)
    k = 1.0 + lv * (k - 1.0)
    off = ref_p[0] - p[0] * k
    off = lv * off + (1.0 - lv) * 0.0
    print('TONE luma p10/p90: picture %.0f/%.0f, references %.0f/%.0f, stretch x%.3f offset %+.1f' % (
        p[0] * 255, p[1] * 255, ref_p[0] * 255, ref_p[1] * 255, k, off * 255))
    rgb = np.clip(rgb * k + off, 0.0, 1.0)

    out = np.concatenate([rgb, np.ones_like(rgb[..., :1])], axis=-1)[::-1]
    h, w = out.shape[:2]
    im = bpy.data.images.new('out', w, h, alpha=False)
    im.pixels.foreach_set(out.astype(np.float32).ravel())
    sc = bpy.context.scene
    sc.view_settings.view_transform = 'Standard'
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGB'
    im.filepath_raw = dst
    im.file_format = 'PNG'
    im.save()
    print('TONE wrote', dst)


main()
