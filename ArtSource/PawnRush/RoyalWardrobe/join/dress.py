"""The gown laid out on the ironing board: the painted picture of it, seen from straight above (../concept/pieces.py, dress), cut out along its own outline and
laid on the board; what is wider than the board hangs down its two long sides. The irons run over it, so it is as flat as the grey box's own.

    python dress.py            <work>/out/tiles/dress.npz (the picture, its fine weave) and dress_shape.npz (its triangles)
"""

import os

import bpy  # before bmesh, which it brings

import bmesh
import numpy as np
import tiles
import tone as C
from PIL import Image
from scipy.ndimage import binary_opening, distance_transform_edt, gaussian_filter, label
from where import GLB, out

import soup as S

SIZE = 2048
BOARD, HANGS, LIES = 9.0, 0.18, 0.014  # the board's half width; how far before its side the cloth hangs; how high it lies over it
SKIRT = 22.8  # the skirt's width: over the board and 2.4 m down either side
HEM, WAIST, NECK = 140.9, 158.9, 162.7  # where they lie along the board (z north)


def cut_out():
    """(colour (h, w, 3) with the cloth's own colours carried on past its edge, a smooth field that is > .5 on the cloth, the skirt's box, the neck's row)"""
    pic = np.asarray(Image.open(os.path.join(GLB, "dress.png")).convert("RGB"))
    back = np.median(np.concatenate([pic[:6].reshape(-1, 3), pic[:, :6].reshape(-1, 3), pic[:, -6:].reshape(-1, 3)]), 0)
    c = pic.astype(np.float32)
    # the background is the one blue thing in the picture
    blue = (c[..., 2] - c[..., 0]) - 0.35 * (back[2] - back[0])
    on = binary_opening(blue < 0, iterations=2)
    n = label(on)[0]
    on = n == np.bincount(n[n > 0]).argmax()
    near = distance_transform_edt(~binary_opening(on, iterations=4), return_distances=False, return_indices=True)
    pic = pic[near[0], near[1]]
    rows, cols = np.flatnonzero(on.any(1)), np.flatnonzero(on.any(0))
    wide = on.sum(1)
    top = np.flatnonzero(wide > 0.75 * wide.max())[0]
    return pic, gaussian_filter(on.astype(np.float32), 1.0), (cols[0], cols[-1] + 1, top, rows[-1] + 1), rows[0]


def picture(pic, times=8):
    """square, with the satin's weave in it, as big as on the other linings; times: how often its tile goes across"""
    pic = C.tuned(np.asarray(Image.fromarray(pic).resize((SIZE, SIZE), Image.LANCZOS)))
    weave, relief = (np.tile(tiles.resized(t, SIZE // times), (times, times, 1)) for t in tiles.load("satin"))
    k = C.linear(weave) @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    k = (k / gaussian_filter(k, 24, mode="wrap")) ** 0.6
    return C.srgb8(C.linear(pic) * k[..., None]), relief


def shape(field, box, neck, step=12):
    """the cloth's triangles: a net over the picture, cut along the outline, then as few as show the same"""
    h, w = field.shape
    ys, xs = np.arange(0, h - 1, step), np.arange(0, w - 1, step)
    bm = bmesh.new()
    rows = [[bm.verts.new((x, y, 0)) for x in xs] for y in ys]
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            bm.faces.new((rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]))
    # cut the net along the outline: every edge that crosses it gets a corner there
    at = lambda v: field[min(h - 1, int(round(v.co.y))), min(w - 1, int(round(v.co.x)))]  # noqa: E731
    for e in list(bm.edges):
        a, b = e.verts
        fa, fb = at(a) - 0.5, at(b) - 0.5
        if fa * fb < 0:
            lo, hi = 0.0, 1.0
            for _ in range(12):
                m = (lo + hi) / 2
                p = a.co.lerp(b.co, m)
                f = field[min(h - 1, int(round(p.y))), min(w - 1, int(round(p.x)))] - 0.5
                lo, hi = (m, hi) if f * fa > 0 else (lo, m)
            _, v = bmesh.utils.edge_split(e, a, (lo + hi) / 2)
            v.tag = True
    for f in list(bm.faces):
        vs = [v for v in f.verts if v.tag]
        if len(vs) == 2 and not any(set(e.verts) == set(vs) for e in f.edges):
            bmesh.utils.face_split(f, vs[0], vs[1])
    for f in list(bm.faces):
        p = f.calc_center_median()
        if field[min(h - 1, int(round(p.y))), min(w - 1, int(round(p.x)))] < 0.5:
            bm.faces.remove(f)
    # the lines along which it bends over the board's edges stay
    x0, x1 = box[:2]
    mid, px = (x0 + x1) / 2, (x1 - x0) / SKIRT
    for s in (-1, 1):
        for d in (0.0, 0.12, 0.25):
            bmesh.ops.bisect_plane(
                bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=(mid + s * (BOARD - 0.02 + d) * px, 0, 0), plane_no=(1, 0, 0), dist=1e-3
            )
    keep = [mid + s * (BOARD - 0.02 + d) * px for s in (-1, 1) for d in (0.0, 0.12, 0.25)]
    bend = {e for e in bm.edges for k in keep if abs(e.verts[0].co.x - k) < 1e-2 and abs(e.verts[1].co.x - k) < 1e-2}
    for e in bm.edges:
        e.seam = e in bend
    bmesh.ops.dissolve_limit(bm, angle_limit=np.radians(4), verts=bm.verts, edges=bm.edges, delimit={"SEAM"})
    bmesh.ops.triangulate(bm, faces=bm.faces)
    t = np.array([[v.co[:2] for v in f.verts] for f in bm.faces], np.float64)
    bm.free()
    return t


def main():
    pic, field, box, neck = cut_out()
    base, weave = picture(pic)
    np.savez(out("tiles/dress.npz"), base=base, normal=weave)
    t = shape(field, box, neck)
    h, w = field.shape
    x0, x1, top, foot = box
    mid, px = (x0 + x1) / 2, (x1 - x0) / SKIRT
    a = (t[..., 0] - mid) / px  # metres across, along the cloth
    z = np.interp(t[..., 1], [neck, top, foot], [NECK, WAIST, HEM])
    over = np.maximum(np.abs(a) - (BOARD - 0.02), 0)
    x = np.sign(a) * (np.minimum(np.abs(a), BOARD - 0.02) + np.interp(over, [0, 0.12, 0.25], [0, 0.12, HANGS + 0.02]))
    y = LIES - np.interp(over, [0, 0.12, 0.25, 9], [0, 0.03, 0.14, 8.89])
    P = np.stack([x, y, -z], -1).astype(np.float32)
    UV = np.stack([t[..., 0] / w, 1 - t[..., 1] / h], -1).astype(np.float32)
    n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    out_ = n[:, 1] + 0.2 * np.sign(P[..., 0].mean(1)) * n[:, 0] < 0
    P[out_], UV[out_] = P[out_][:, ::-1], UV[out_][:, ::-1]
    n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    s = S.Soup(P, np.repeat(n[:, None], 3, 1).astype(np.float32), UV)
    s = S.Soup(s.P, S.smooth_normals(s.P, 60).astype(np.float32), s.UV)
    np.savez(out("tiles/dress_shape.npz"), P=s.P, N=s.N, UV=s.UV)
    lo, hi = s.box()
    print("%d triangles, x %.2f to %.2f, y %.2f to %.2f, z north %.2f to %.2f" % (len(s), lo[0], hi[0], lo[1], hi[1], -hi[2], -lo[2]))


def load():
    z = np.load(out("tiles/dress_shape.npz"))
    return S.Soup(z["P"], z["N"], z["UV"])


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    main()
