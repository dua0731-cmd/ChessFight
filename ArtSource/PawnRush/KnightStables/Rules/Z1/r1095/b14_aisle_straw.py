"""R1072 B14 (12-13, the user in Unity: "여기 바닥도 극 사실적인 건초 입혀줘" - the stall aisle's floor): the aisle a straw
floor, not sand.

Two parts:
  1. The floor's picture (KS stall aisle floor's PR_KS_Floor_AisleStraw, KnightStablesBuilder.FloorPic, world-tiled): Codex's
     straw picture of KSX_1's straw (Docs/.../Floors/Z1/Z1_F2_stall_straw.png) laid three times across 4 m, taken to a deep
     ochre with gold (the user before: "건초 바닥을 좀더 짙은 색으로"), with slow lighter / browner drifts over the 4 m so the
     repeat does not show; a normal picture from its brightness. Written to Assets/Art/PawnRushMap/Textures/KS_AisleStraw_*.
  2. Z1_B14_aisle_straw, one model placed once: loose straws lying on it - thin down the middle of the aisle (trodden), piled
     and tangled along the stall fronts, the walls and the stair's foot, a few tufts there. Flat cards (a straw is two thin
     quads, bent), at most 2 cm over the floor in the middle and 6 cm in the piles at the edges; none over the gold arrows
     (KnightStablesBuilder.Course's chevrons). Visual only: no collider, the floor's box and its arrows stay.

    blender -b --factory-startup --python b14_aisle_straw.py [-- --export 1 --preview 1]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r1095_common as K  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

ASSET = 'Z1_B14_aisle_straw'
C = K.C
STRAND = 'z1_r1095_strand'
FLOOR_TEX = os.path.join(K.REPO, 'Assets', 'Art', 'PawnRushMap', 'Textures')
F2 = os.path.join(K.REPO, 'Docs', 'PawnRush', 'ConceptArt', 'KnightStablesAssets', 'Floors', 'Z1', 'Z1_F2_stall_straw.png')

# The floor walked on: the aisle, the south door's passage, the stair's foot (x0, x1, z0, z1).
AREAS = [(C.InX0, C.AisleEndX, C.AisleZ0, C.AisleZ1),
         (-C.DoorX, C.DoorX, C.BarZ0 + C.Wall, C.AisleZ0),
         (C.InX0, C.InX1, C.AisleZ1, C.Pile1Z)]           # the stair's foot up to the first bales (none under them)
# Where straw piles up: the stall fronts, the walls, the stair's foot (segments x0, z0, x1, z1).
EDGES = [(C.InX0, C.AisleZ0, -C.DoorX, C.AisleZ0), (C.DoorX, C.AisleZ0, C.AisleEndX, C.AisleZ0),
         (C.InX1, C.AisleZ1, C.AisleEndX, C.AisleZ1), (C.InX0, C.AisleZ0, C.InX0, C.WingZ0),
         (C.AisleEndX, C.AisleZ0, C.AisleEndX, C.AisleZ1), (C.InX1, C.AisleZ1, C.InX1, C.WingZ0),
         (-C.DoorX, C.BarZ0 + C.Wall, -C.DoorX, C.AisleZ0), (C.DoorX, C.BarZ0 + C.Wall, C.DoorX, C.AisleZ0),
         (C.InX0, C.Pile1Z, C.InX1, C.Pile1Z)]


def arrows():
    """The chevrons on this floor (KnightStablesBuilder.Course: Lay(0, (0, 1.5), (0, 11), (-36, 11)), one every 4 m from
    1.5 m on): their centres, a little behind the point."""
    out = []
    pts = [(0.0, 1.5), (0.0, 11.0), (-36.0, 11.0)]
    for (ax, az), (bx, bz) in zip(pts, pts[1:]):
        L = math.hypot(bx - ax, bz - az)
        dx, dz = (bx - ax) / L, (bz - az) / L
        s = 1.5
        while s < L - .5:
            out.append((ax + dx * (s - .35), az + dz * (s - .35)))
            s += 4.0
    return out


def seg_dist(x, z, s):
    x0, z0, x1, z1 = s
    dx, dz = x1 - x0, z1 - z0
    t = max(0.0, min(1.0, ((x - x0) * dx + (z - z0) * dz) / max(dx * dx + dz * dz, 1e-9)))
    return math.hypot(x - x0 - dx * t, z - z0 - dz * t)


# ------------------------------------------------------------------ the pictures

def _load(path):
    import numpy as np
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1, :, :3]
    bpy.data.images.remove(im)
    return a


def _save(rgb, path):
    import numpy as np
    h, w, _ = rgb.shape
    img = bpy.data.images.new('o', w, h, alpha=False)
    px = np.ones((h, w, 4), np.float32)
    px[:, :, :3] = np.clip(rgb[::-1], 0, 1)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def make_floor():
    """KS_AisleStraw_Albedo / _Normal: 2048 px over 4 m (PR_KS_Floor_AisleStraw's _TileSize 4)."""
    import numpy as np
    a = _load(F2)
    h, w, _ = a.shape
    n, reps = 2048, 3
    t = (np.arange(n) + .5) * reps / n                      # bilinear, three pictures across
    fy, fx = t * h, t * w
    y0, x0 = np.floor(fy).astype(int), np.floor(fx).astype(int)
    wy, wx = (fy - y0)[:, None, None], (fx - x0)[None, :, None]
    y1, x1 = (y0 + 1) % h, (x0 + 1) % w
    y0, x0 = y0 % h, x0 % w
    img = (a[y0][:, x0] * (1 - wy) * (1 - wx) + a[y0][:, x1] * (1 - wy) * wx +
           a[y1][:, x0] * wy * (1 - wx) + a[y1][:, x1] * wy * wx)
    mean = img.reshape(-1, 3).mean(0)
    img = (img - mean) * 1.3 + mean
    img = img * (np.array(K.hexc('#DA9A4C'), np.float32) / mean)          # deep ochre with gold (#A87238 read near black in Unity)
    u = np.arange(n) / n * 2 * np.pi
    X, Y = np.meshgrid(u, u)
    drift = (.11 * np.sin(X + 1.1) * np.sin(Y + .3) + .07 * np.sin(2 * X + Y + 2.0) + .05 * np.sin(3 * X - 2 * Y + .7)
             + .04 * np.sin(X - 3 * Y + 4.1))
    img = img * (1 + drift[..., None])
    brown = np.clip(-drift, 0, None)[..., None] * np.array([.0, .25, .6], np.float32)   # the darker patches browner
    img = img * (1 - brown)
    img = np.clip(img, 0, 1)
    _save(img, os.path.join(FLOOR_TEX, 'KS_AisleStraw_Albedo.png'))
    lum = img[..., 0] * .3 + img[..., 1] * .59 + img[..., 2] * .11
    k = np.ones(5, np.float32) / 5
    for ax in (0, 1):
        lum = np.apply_along_axis(lambda v: np.convolve(np.concatenate([v[-2:], v, v[:2]]), k, 'valid'), ax, lum)
    dx = (np.roll(lum, -1, 1) - np.roll(lum, 1, 1)) * 5
    dy = (np.roll(lum, -1, 0) - np.roll(lum, 1, 0)) * 5
    nrm = np.stack([-dx, dy, np.ones_like(dx)], -1)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    _save(nrm * .5 + .5, os.path.join(FLOOR_TEX, 'KS_AisleStraw_Normal.png'))
    print('B14 floor picture: mean', [round(float(c), 3) for c in img.reshape(-1, 3).mean(0)])


def make_strand():
    """z1_r1095_strand: eight bands across U, each one straw seen from above (dark edges, a light middle), pale gold to
    brown; V along the straw (a little darker at the ends). 256 x 256."""
    import numpy as np
    n = 256
    cols = [K.hexc(c) for c in ('#F0C060', '#E2AA48', '#D49838', '#C8882E', '#B87A28', '#A86A22', '#94581C', '#7E4A18')]
    img = np.zeros((n, n, 3), np.float32)
    bw = n // 8
    for b, c in enumerate(cols):
        x = (np.arange(bw) + .5) / bw * 2 - 1
        across = (1 - .55 * np.abs(x) ** 2)[None, :, None]
        v = (np.arange(n) + .5) / n
        along = (1 - .25 * np.abs(v * 2 - 1) ** 4)[:, None, None]
        img[:, b * bw:(b + 1) * bw] = np.array(c, np.float32) * across * along
    K._save_png(STRAND, img)


# ------------------------------------------------------------------ the straws

def straw(bm, uvl, rng, p, yaw, L, wid, lift, tip, band):
    """One straw lying from Blender point p along yaw, L long, wid wide, its middle `lift` up, its far end `tip` up: two thin
    quads (double sided where it stands up)."""
    d = Vector((math.cos(yaw), math.sin(yaw), 0))
    s = Vector((-d.y, d.x, 0)) * (wid * .5)
    bend = rng.uniform(-.25, .25)
    d2 = Vector((math.cos(yaw + bend), math.sin(yaw + bend), 0))
    a = p
    b = a + d * (L * .5) + Vector((0, 0, lift))
    c = b + d2 * (L * .5) + Vector((0, 0, tip - lift))
    u0 = band / 8.0
    u1 = u0 + 1 / 8.0
    v0 = rng.uniform(0, .5)
    quads = [((a - s, a + s, b + s, b - s), (v0, v0 + .25)), ((b - s, b + s, c + s * .7, c - s * .7), (v0 + .25, v0 + .5))]
    two = tip > .012 or lift > .012
    for (q0, q1, q2, q3), (va, vb) in quads:
        uv = ((u0, va), (u1, va), (u1, vb), (u0, vb))
        vs = [bm.verts.new(q) for q in (q0, q1, q2, q3)]
        sides = [(vs, uv)]
        if two:                                            # its own corners: bmesh takes no second face on the same four
            sides.append(([bm.verts.new(q - Vector((0, 0, .0006))) for q in (q3, q2, q1, q0)], uv[::-1]))
        for ring, uvs in sides:
            f = bm.faces.new(ring)
            f.normal_update()
            if f.normal.z < 0 and not two:
                f.normal_flip()
                uvs = uvs[::-1]
            for lp, t in zip(f.loops, uvs):
                lp[uvl].uv = t


def build():
    make_floor()
    make_strand()
    M = K.Mesh(ASSET, seed=114)
    rng = M.rng
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.verify()
    keep = arrows()
    total = 0
    for x0, x1, z0, z1 in AREAS:
        area = (x1 - x0) * (z1 - z0)
        tries = int(area * 115)
        for _ in range(tries):
            x, z = rng.uniform(x0, x1), rng.uniform(z0, z1)
            if any(math.hypot(x - ax, z - az) < 1.0 for ax, az in keep):
                continue
            e = min(seg_dist(x, z, s) for s in EDGES)
            w = math.exp(-e / .3)                          # 1 at an edge, 0 a metre out
            if rng.random() > .12 + .88 * w:                 # thin in the middle, thick at the edges
                continue
            pile = w * rng.uniform(.3, 1.0)
            lift = rng.uniform(.0, .006) + pile * rng.uniform(0, .03)
            tip = lift + rng.uniform(-.004, .006) + (pile * rng.uniform(0, .025) if rng.random() < .3 else 0)
            y = .003 + pile * rng.uniform(0, .02)
            L = rng.uniform(.08, .26)
            band = rng.randrange(8) if w > .2 else rng.choice((1, 2, 3, 4, 5))
            straw(bm, uvl, rng, K.v(x, y, z), rng.uniform(0, 2 * math.pi), L, rng.uniform(.006, .012), lift, max(tip, 0.0), band)
            total += 1
        # Tufts along the edges: a knot of straws crossing over each other.
        for s in EDGES:
            sx0, sz0, sx1, sz1 = s
            if not (x0 - .01 <= (sx0 + sx1) * .5 <= x1 + .01 and z0 - .01 <= (sz0 + sz1) * .5 <= z1 + .01):
                continue
            length = math.hypot(sx1 - sx0, sz1 - sz0)
            for _ in range(int(length / 1.3)):
                t = rng.random()
                cx, cz = sx0 + (sx1 - sx0) * t, sz0 + (sz1 - sz0) * t
                nx, nz = (-(sz1 - sz0), sx1 - sx0)
                nl = math.hypot(nx, nz) or 1.0
                off = rng.uniform(.05, .3)
                for sign in (1, -1):
                    px, pz = cx + nx / nl * off * sign, cz + nz / nl * off * sign
                    if not (x0 <= px <= x1 and z0 <= pz <= z1):
                        continue
                    if any(math.hypot(px - ax, pz - az) < 1.0 for ax, az in keep):
                        continue
                    for _k in range(rng.randrange(10, 22)):
                        qx, qz = px + rng.gauss(0, .1), pz + rng.gauss(0, .1)
                        h = .02 + rng.uniform(0, .03)
                        straw(bm, uvl, rng, K.v(qx, .003 + rng.uniform(0, .02), qz), rng.uniform(0, 2 * math.pi),
                              rng.uniform(.1, .24), rng.uniform(.007, .012), h, rng.uniform(.005, .05), rng.randrange(8))
                        total += 1
    print('B14 straws:', total)
    M._merge(bm, STRAND)
    return [(ASSET, M.finish(), [Matrix()])]


if __name__ == '__main__':
    import r1095_build
    r1095_build.run([build])
