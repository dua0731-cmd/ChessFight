"""Find the seams between the stones of a wall piece in its picture from the front, and pull them straight."""

import numpy as np

try:
    from scipy.ndimage import gaussian_filter1d, maximum_filter1d, uniform_filter1d
except ModuleNotFoundError:  # Blender's own Python has none: finding the seams (prepare.py) needs it, laying the stones (export.py) does not
    pass


def valley(D, r, axis):
    """how deep each point lies between the higher stone on its two sides, within r points along the axis"""
    D = np.where(np.isfinite(D), D, np.nanmin(np.where(np.isfinite(D), D, np.nan)))
    n = 2 * (r // 2) + 1
    before = maximum_filter1d(D, n, axis=axis, origin=n // 2, mode="nearest")
    after = maximum_filter1d(D, n, axis=axis, origin=-(n // 2), mode="nearest")
    return np.maximum(np.minimum(before, after) - D, 0)


def path(V, stiff=3.0, reach=2):
    """the deepest way through V from its first column to its last: a row for every column, at most `reach` rows further each time"""
    h, w = V.shape
    V = V / max(np.percentile(V, 99.5), 1e-9)
    best, came = V[:, 0].copy(), np.zeros((h, w), np.int16)
    steps = np.arange(-reach, reach + 1)
    for i in range(1, w):
        c = np.full((len(steps), h), -np.inf)
        for q, s in enumerate(steps):
            a, b = max(0, s), min(h, h + s)
            c[q, a - s : b - s] = best[a:b] - stiff * abs(s) / 10
        k = c.argmax(0)
        came[:, i] = steps[k]
        best = c[k, np.arange(h)] + V[:, i]
    y = np.empty(w, int)
    y[-1] = best.argmax()
    for i in range(w - 1, 0, -1):
        y[i - 1] = y[i] + came[y[i], i]
    return y


def level(D, y, guess, reach, r, smooth=25):
    """the seam near height `guess`: its height (metres) over every column of D; y = the rows' heights"""
    k = np.where(np.abs(y - guess) <= reach)[0]
    V = uniform_filter1d(valley(D, r, 0)[k[0] : k[-1] + 1], 9, axis=1)
    return gaussian_filter1d(y[k[0] + path(V)].astype(float), smooth, mode="nearest")


def heights(D, y, r, count, apart):
    """where the level seams of a piece lie, about: the `count` deepest grooves that run along most of its length, `apart` rows from each other"""
    s = gaussian_filter1d(np.quantile(valley(D, r, 0), 0.4, axis=1), 2)
    out = []
    for i in np.argsort(-s):
        if len(out) == count:
            break
        if all(abs(i - j) >= apart for j in out):
            out.append(int(i))
    return [float(y[i]) for i in sorted(out, reverse=True)], s


def joints(D, r, least, apart):
    """the upright seams of one course (D: that course only, straightened): columns, strongest pictures of a groove at least `apart` columns away
    from each other and `least` metres deep over most of the course's height"""
    V = valley(D, r, 1)
    V = maximum_filter1d(V, 5, axis=1)  # a seam that leans a little still counts as one
    s = gaussian_filter1d(np.quantile(V, 0.35, axis=0), 1.5)
    out = []
    for i in np.argsort(-s):
        if s[i] < least:
            break
        if all(abs(i - j) >= apart for j in out):
            out.append(int(i))
    return sorted(out), s


def upright(D, i, reach, r, smooth=12):
    """the column of the seam near column i, for every row of D"""
    a = max(0, i - reach)
    V = valley(D, r, 1)[:, a : i + reach + 1]
    V = uniform_filter1d(V, 5, axis=0)
    return gaussian_filter1d((a + path(V.T, stiff=2.0, reach=1)).astype(float), smooth, mode="nearest")
