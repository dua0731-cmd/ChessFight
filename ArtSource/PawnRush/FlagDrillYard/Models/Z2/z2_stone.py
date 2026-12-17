"""Zone 2's arcade stone kit (R1080 12-13, the user "직접 블렌더에서 만들어", then on the first in-game look "여기 벽을 실제
시트처럼 퀄리티를 훨씬 높여줘": the arcade as sheet Z2_S2 draws it).

Sheet Z2_S2's look, measured on the sheet: warm sandstone blocks of clearly different brightness (lit faces about
sRGB 226..246 / 187..210 / 148..184), big soft rounded edges, narrow darker joints, a brown arch recess (about 115 / 80 /
59). Here: five sandstone shades (mottled textures made here, the colour baked in: Unity's imported material shows the
texture as it is), a warm darker mortar behind every joint, the recess brown; every stone a box with wide two-step
bevels whose normals are weighted to the big faces (soft() below), so an edge reads round and a face stays flat.

Every piece is laid against a vertical back plane (the model's y = Y0, the gallery's face side) and stands proud toward -y:
d0 .. d1 below are distances in front of that plane.
"""
import os

import bpy

import z2_make_common as C

Y0 = -0.006         # the back plane, 6 mm in front of the origin
GAP = 0.03          # the joint between two stones
BEVEL = 0.05        # a stone's rounded edge

SANDSTONE = [(232, 196, 152), (241, 207, 165), (224, 186, 144), (236, 203, 161), (245, 214, 177)]   # sRGB
MORTAR = (188, 152, 118)
RECESS = (112, 78, 57)


def _lin(c):
    return tuple(((v / 255) / 12.92) if v / 255 <= 0.04045 else (((v / 255) + 0.055) / 1.055) ** 2.4 for v in c)


def mottled(path, colour, res=256, seed=1):
    """A sandstone face as the sheet's: soft irregular blotches in two sizes, a little warmer where darker; it tiles
    (noise filtered in the frequency domain, so it wraps), no regular pattern."""
    import numpy as np
    rng = np.random.default_rng(seed)
    f = np.fft.fftfreq(res)
    r2 = f[None, :] ** 2 + f[:, None] ** 2
    n = np.zeros((res, res))
    for sigma, amp in ((0.01, 0.55), (0.03, 0.3), (0.09, 0.15)):
        g = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((res, res))) * np.exp(-r2 / (2 * sigma * sigma))))
        n += amp * g / g.std()
    t = np.clip(n / 2.2, -1, 1)[..., None]
    c = np.array(colour, dtype=np.float32)
    rgb = c * (1.0 + 0.09 * t) * np.array([1.0, 1.0 + 0.02 * 0, 1.0])
    rgb[..., 2:] *= (1.0 + 0.05 * t[..., 0:1])          # the darker spots a touch warmer
    return C._save(path, np.clip(rgb, 0, 1).astype(np.float32))


def kit(folder, name):
    tex = os.path.join(folder, 'textures')
    k = {'stone': [C.material('%s_stone%d' % (name, i), _lin(c), 0.85,
                              image=mottled(os.path.join(tex, '%s_stone%d.png' % (name, i)), _lin(c), seed=11 + 7 * i))
                   for i, c in enumerate(SANDSTONE)],
         'mortar': C.material(name + '_mortar', _lin(MORTAR), 0.95,
                              image=mottled(os.path.join(tex, name + '_mortar.png'), _lin(MORTAR), seed=3)),
         'shadow': C.material(name + '_shadow', _lin(RECESS), 0.95)}
    return k


class Mason:
    """Lays stones on the back plane: a random sandstone shade each, joints GAP wide, edges BEVEL round."""

    def __init__(self, parts, kit, seed):
        import random
        self.p, self.k, self.rnd = parts, kit, random.Random(seed)
        self.last = -1

    def shade(self):
        i = self.rnd.randrange(len(self.k['stone']))
        if i == self.last:                       # two neighbours never the same shade
            i = (i + 1) % len(self.k['stone'])
        self.last = i
        return self.k['stone'][i]

    def stone(self, x0, x1, z0, z1, d0, d1, mat=None, bevel=BEVEL, gap=GAP):
        """A block x0..x1 along the wall, z0..z1 up, d0..d1 out of the back plane; the joint is taken off its sides."""
        g = gap / 2
        w, h, d = x1 - x0 - gap, z1 - z0 - gap, d1 - d0
        if w <= 0.02 or h <= 0.02:
            return
        self.p.box(mat or self.shade(), ((x0 + x1) / 2, Y0 - (d0 + d1) / 2, (z0 + z1) / 2), (w, d, h),
                   bevel=min(bevel, 0.3 * min(w, h, d)))

    def stepped(self, xa, xs, xb, z0, z1, d0, d_in, d_out):
        """One stone with a step in its face: xa..xs at d_in, xs..xb standing out to d_out (a jamb and its pier in one,
        so no joint between them); xa / xb either way round."""
        mat = self.shade()
        lo, hi = sorted((xa, xb))
        out_lo, out_hi = sorted((xs, xb))
        self.stone(lo, hi, z0, z1, d0, d_in, mat=mat, gap=GAP + 0.006)
        self.stone(out_lo, out_hi, z0, z1, d0, d_out, mat=mat)

    def course(self, x0, x1, z0, z1, d0, d1, mean, first=1.0, keep=None):
        """One course of stones over x0..x1, widths about `mean` (the first `first` times it, to break the joints);
        keep(xa, xb) -> list of (a, b) pieces to lay of each block (cut round an opening), None for all of it."""
        x = x0
        w = mean * first
        while x < x1 - 1e-6:
            if x1 - x - w < 0.45 * mean:
                w = x1 - x
            xa, xb = x, min(x1, x + w)
            for a, b in (keep(xa, xb) if keep else [(xa, xb)]):
                if b - a > 0.08:
                    self.stone(a, b, z0, z1, d0, d1)
            x = xb
            w = mean * self.rnd.uniform(0.75, 1.25)


def backing(p, k, x0, x1, z0, z1, d=0.08):
    """The mortar bed behind the stones (it shows in the joints)."""
    p.box(k['mortar'], ((x0 + x1) / 2, Y0 - d / 2, (z0 + z1) / 2), (x1 - x0, d, z1 - z0))


def soft(ob):
    """Round-looking bevels with flat faces: smooth shading, normals weighted to the biggest faces (exported as they are)."""
    for poly in ob.data.polygons:
        poly.use_smooth = True
    mod = ob.modifiers.new('soft', 'WEIGHTED_NORMAL')
    mod.mode = 'FACE_AREA'
    mod.weight = 50
    mod.thresh = 0.01
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier=mod.name)
