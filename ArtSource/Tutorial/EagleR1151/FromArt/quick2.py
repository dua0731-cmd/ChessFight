"""The bird drawn the way the game draws it, without Blender and in a fraction of a second: triangles seen from the front only, one evening sun with its
shadow, the yard's sky, equator and ground light, normal map, metal and smoothness, then the game's grade (yard.py). For films and quick looks."""

import os

import numba
import numpy as np
from PIL import Image

import work

SKY, EQUATOR, FLOOR_LIGHT, SUN = 0x8C84B4, 0xD49C78, 0x4E3E32, 0xFFB070  # TutorialSunset.cs
STONE, SUN_POWER = 0xD8C8B0, 2.4


def linear(rgb):
    c = np.asarray(rgb, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def colour(h):
    return linear(np.array([(h >> 16) & 255, (h >> 8) & 255, h & 255]) / 255)


class Sheets:
    """The textures, linear, in halves of their size (mips)."""

    def __init__(self, folder=work.SHEET):
        read = lambda n: np.asarray(Image.open(os.path.join(folder, f"TU_EagleCarved_{n}.png")).convert("RGBA")).astype(np.float32) / 255
        c, n, m = read("BaseColor")[..., :3], read("Normal")[..., :3], read("MetalSmooth")
        a = np.concatenate([linear(c), n * 2 - 1, m[..., :1], m[..., 3:]], -1).astype(np.float32)
        self.mips = [a]
        while len(a) > 256:
            a = (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4
            self.mips.append(np.ascontiguousarray(a))


@numba.njit(cache=True)
def raster(P, F, w, h, Z, T, B, both):
    """P (x, y, 1/depth) on the screen; the nearest triangle of each pixel, its place in it (perspective-correct). both: its back counts too."""
    for i in range(len(F)):
        a, b, c = P[F[i, 0]], P[F[i, 1]], P[F[i, 2]]
        if a[2] <= 0 or b[2] <= 0 or c[2] <= 0:
            continue
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9 or (d > 0 and not both):
            continue
        x0, x1 = max(0, int(np.ceil(min(a[0], b[0], c[0])))), min(w - 1, int(np.floor(max(a[0], b[0], c[0]))))
        y0, y1 = max(0, int(np.ceil(min(a[1], b[1], c[1])))), min(h - 1, int(np.floor(max(a[1], b[1], c[1]))))
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                u = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / d
                v = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / d
                q = 1 - u - v
                if u < 0 or v < 0 or q < 0:
                    continue
                z = u * a[2] + v * b[2] + q * c[2]
                if z > Z[y, x]:
                    Z[y, x], T[y, x] = z, i
                    B[y, x, 0], B[y, x, 1] = u * a[2] / z, v * b[2] / z


@numba.njit(cache=True)
def lit(shade, size, q):
    """0..1 how much of the sun reaches a point q (x, y, depth on the sun's map), 3 x 3 of the map's points."""
    s = 0.0
    x, y = int(q[0]), int(q[1])
    for j in range(-1, 2):
        for i in range(-1, 2):
            if 0 <= y + j < size and 0 <= x + i < size:
                s += 1.0 if shade[y + j, x + i] <= q[2] + 0.012 else 0.0
            else:
                s += 1.0
    return s / 9


@numba.njit(cache=True)
def row(y, out, T, B, V, F, UV, N, TX, TY, tex, eye, rays, sun, sun_c, sky, equator, below, S, size, sm, floor, stone):
    """The colours of one row of the picture."""
    n, wide = tex.shape[0], tex.shape[1]
    for x in range(T.shape[1]):
        ray = rays[0] + rays[1] * x + rays[2] * y
        ray = ray / np.sqrt((ray**2).sum())
        i = T[y, x]
        if i < 0:
            # the sky, or the yard's stone with the bird's shadow
            up = ray[2]
            far = equator + (sky - equator) * min(1.0, max(0.0, up) * 1.6)
            if floor > -1e8 and up < -1e-3:
                d = (floor - eye[2]) / up
                p = eye + ray * d
                q = np.array([(p * sm[0]).sum(), (p * sm[1]).sum(), (p * sm[2]).sum()]) + sm[3]
                l = lit(S, size, q)
                near = np.exp(-d * 0.028)
                # (slabs of a metre and a half, so that one sees it move over them)
                odd = (int(np.floor(p[0] / 1.5)) + int(np.floor(p[1] / 1.5))) % 2
                c = stone * (1 - (0.16 * odd - 0.08) * np.exp(-d * 0.05)) * (sun_c * max(0.0, sun[2]) * l + sky)
                out[y, x] = c * near + far * (1 - near)
            else:
                out[y, x] = far
            continue
        u, v = B[y, x, 0], B[y, x, 1]
        q = 1 - u - v
        a, b, c = F[i, 0], F[i, 1], F[i, 2]
        p = V[a] * u + V[b] * v + V[c] * q
        m = N[i, 0] * u + N[i, 1] * v + N[i, 2] * q
        m /= max(1e-9, np.sqrt((m**2).sum()))
        tu, tv = UV[i, 0, 0] * u + UV[i, 1, 0] * v + UV[i, 2, 0] * q, UV[i, 0, 1] * u + UV[i, 1, 1] * v + UV[i, 2, 1] * q
        fx, fy = tu * wide - 0.5, (1 - tv) * n - 0.5
        ix, iy = int(np.floor(fx)), int(np.floor(fy))
        ax, ay = fx - ix, fy - iy
        ix0, iy0, ix1, iy1 = min(max(ix, 0), wide - 1), min(max(iy, 0), n - 1), min(max(ix + 1, 0), wide - 1), min(max(iy + 1, 0), n - 1)
        t = (tex[iy0, ix0] * (1 - ax) + tex[iy0, ix1] * ax) * (1 - ay) + (tex[iy1, ix0] * (1 - ax) + tex[iy1, ix1] * ax) * ay
        # the normal map on the triangle's own axes
        tx = TX[i] - m * (TX[i] * m).sum()
        tx /= max(1e-9, np.sqrt((tx**2).sum()))
        ty = TY[i] - m * (TY[i] * m).sum()
        ty /= max(1e-9, np.sqrt((ty**2).sum()))
        k = tx * t[3] + ty * t[4] + m * max(0.05, t[5])
        k /= max(1e-9, np.sqrt((k**2).sum()))
        metal, rough = t[6], max(0.08, (1 - t[7]))
        base = np.array([t[0], t[1], t[2]])
        diff, spec = base * (1 - metal) * 0.96, 0.04 * (1 - metal) + base * metal
        # (looked up a little above the surface where the sun only grazes it: no stripes of its own shadow)
        ml = (m * sun).sum()
        o = p + m * 0.016 * np.sqrt(max(0.0, 1 - ml * ml))
        s = np.array([(o * sm[0]).sum(), (o * sm[1]).sum(), (o * sm[2]).sum()]) + sm[3]
        nl = max(0.0, (k * sun).sum())
        l = lit(S, size, s) if nl > 0 and ml > -0.05 else 0.0
        view = -ray
        half = sun + view
        half /= max(1e-9, np.sqrt((half**2).sum()))
        nh, lh, r2 = max(0.0, (k * half).sum()), max(0.0, (sun * half).sum()), rough**4
        d = nh * nh * (r2 - 1) + 1.00001
        g = r2 / (d * d * max(0.1, lh * lh) * (rough * rough * 4 + 2))  # URP's DirectBRDFSpecular
        up = k[2]
        ambient = equator + (sky - equator) * up if up > 0 else equator + (below - equator) * -up
        r = k * 2 * (k * view).sum() - view
        glow = equator + (sky - equator) * r[2] if r[2] > 0 else equator + (below - equator) * -r[2]
        f = (1 - max(0.0, (k * view).sum())) ** 4
        shine = spec + (min(1.0, 1 - rough + 0.04) - spec) * f
        out[y, x] = (diff + spec * g) * sun_c * nl * l + diff * ambient + glow * shine / (r2 + 1)


@numba.njit(cache=True, parallel=True)
def shade(T, B, V, F, UV, N, TX, TY, tex, eye, rays, sun, sun_c, sky, equator, below, S, size, sm, floor, stone):
    out = np.zeros((T.shape[0], T.shape[1], 3), np.float32)
    for y in numba.prange(T.shape[0]):
        row(y, out, T, B, V, F, UV, N, TX, TY, tex, eye, rays, sun, sun_c, sky, equator, below, S, size, sm, floor, stone)
    return out


class Light:
    def __init__(self, azimuth=-38, elevation=26, floor=None, size=1400, wide=2.9):
        a, e = np.radians(azimuth), np.radians(elevation)
        self.sun = np.array([np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e)])
        self.floor, self.size, self.wide = -1e9 if floor is None else floor, size, wide

    def map(self, V, F, middle):
        """What the sun sees: heights along its rays, and the way there from the world (three rows and an offset)."""
        s = self.sun
        x = np.cross([0, 0, 1.0], s)
        x /= np.linalg.norm(x)
        y = np.cross(s, x)
        k = self.size / (2 * self.wide)
        way = np.stack([x * k, y * k, s, np.zeros(3)])
        way[3] = [self.size / 2 - middle @ x * k, self.size / 2 - middle @ y * k, 0]
        P = V @ way[:3].T + way[3]
        S = np.full((self.size, self.size), -1e9)
        heights(P, F, self.size, S)
        return S, way


@numba.njit(cache=True)
def heights(P, F, n, S):
    for i in range(len(F)):
        a, b, c = P[F[i, 0]], P[F[i, 1]], P[F[i, 2]]
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9:
            continue
        for y in range(max(0, int(np.ceil(min(a[1], b[1], c[1])))), min(n - 1, int(np.floor(max(a[1], b[1], c[1])))) + 1):
            for x in range(max(0, int(np.ceil(min(a[0], b[0], c[0])))), min(n - 1, int(np.floor(max(a[0], b[0], c[0])))) + 1):
                u = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / d
                v = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / d
                if u >= 0 and v >= 0 and u + v <= 1:
                    z = u * a[2] + v * b[2] + (1 - u - v) * c[2]
                    if z > S[y, x]:
                        S[y, x] = z


_table = None


def graded(x):
    """yard.grade by a table (64 steps a colour, in its own log scale)."""
    global _table
    from scipy.ndimage import map_coordinates
    from yard import grade

    if _table is None:
        s = 2 ** np.linspace(-10, 4, 64)
        _table = grade(np.stack(np.meshgrid(s, s, s, indexing="ij"), -1).reshape(64, 4096, 3)).reshape(64, 64, 64, 3).astype(np.float32)
    at = ((np.log2(np.clip(x, 2**-10, 2**4)) + 10) / 14 * 63).reshape(-1, 3).T
    return np.stack([map_coordinates(_table[..., i], at, order=1) for i in range(3)], -1).reshape(x.shape)


def picture(size, view, v, f, uv, nn, sheets, light, finer=2, dense=500):
    """One picture (h, w, 3) uint8. v, nn: the posed points and corner normals; view: (eye, at, lens in mm on a 36 mm frame)."""
    eye, at, lens = np.array(view[0], float), np.array(view[1], float), view[2]
    w, h = size[0] * finer, size[1] * finer
    fw = (at - eye) / np.linalg.norm(at - eye)
    rt = np.cross(fw, [0, 0, 1.0])
    rt /= np.linalg.norm(rt)
    up, k = np.cross(rt, fw), lens / 36 * w
    q = v - eye
    z = q @ fw
    P = np.stack(
        [w / 2 + k * (q @ rt) / np.maximum(z, 1e-6), h / 2 - k * (q @ up) / np.maximum(z, 1e-6), np.where(z > 0.05, 1 / np.maximum(z, 0.05), 0)], 1
    )
    Z, T, B = np.zeros((h, w)), np.full((h, w), -1, np.int32), np.zeros((h, w, 2), np.float32)
    raster(P, f, w, h, Z, T, B, False)
    # each triangle's own directions along the sheet
    e1, e2, d1, d2 = v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]], uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
    det = np.where(np.abs(det) < 1e-14, 1e-14, det)[:, None]
    TX, TY = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det, (e2 * d1[:, :1] - e1 * d2[:, :1]) / det
    S, way = light.map(v, f, at if light.floor < -1e8 else v.mean(0))
    # (the sheet's level by how many of its points fall on one of the picture's)
    much = dense * np.median(z) / k / 1.0
    level = int(np.clip(np.round(np.log2(max(much, 1e-3))), 0, len(sheets.mips) - 1))
    rays = np.stack([fw * k - rt * w / 2 + up * h / 2, rt, -up])
    sun = colour(SUN) * SUN_POWER
    a = shade(
        T,
        B,
        v,
        f,
        uv,
        nn.astype(float),
        TX,
        TY,
        sheets.mips[level],
        eye,
        rays,
        light.sun,
        sun,
        colour(SKY),
        colour(EQUATOR),
        colour(FLOOR_LIGHT),
        S,
        light.size,
        way,
        light.floor,
        colour(STONE),
    )
    if finer > 1:
        a = a.reshape(size[1], finer, size[0], finer, 3).mean((1, 3))
    return np.clip(graded(a) + 0.5, 0, 255).astype(np.uint8)
