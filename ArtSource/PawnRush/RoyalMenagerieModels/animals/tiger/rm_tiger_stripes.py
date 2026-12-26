# R1121 2026-12-25: the tiger's stripes as dark on its right side as on its left (the user: "검은색 띠가 오른쪽은 잘 칠해져 있는데 반대가
# 검은색이 흐려 이 부분도 텍스쳐 맞춰줘"). Tripo painted one flank from the picture (+X, the tiger's own left) and only guessed the other,
# where the stripes are smears. Every texel of the smeared flank, its legs and its half of the tail takes the colour (and the
# roughness) of the same place on the good side: mirrored across the body's middle line, the legs bone by bone, since the rest
# pose is a stride and no leg stands where its twin does. Its face and its paws stay as they were. The stripes that fade out
# toward the spine are drawn on over it, so the two halves meet in one stripe.
#
#   blender -b --factory-startup --python rm_tiger_stripes.py -- [--out=<folder>]
#
# Reads textures/*_before_1225.png (the first run keeps them there), writes textures/Tiger_Albedo.png and Tiger_Roughness.png and
# the game's packed albedo (alpha = 1 - roughness, as rm_unity_animals.py packs it); with --out only into that folder.
import os
import shutil
import sys

import bpy
import mathutils
import numpy as np
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
TEX = os.path.join(HERE, "textures")
GAME = os.path.join(ROOT, "Assets", "Art", "RoyalMenagerie", "Animals", "RM_A_Tiger_Albedo.png")
OUT = next((a[6:] for a in sys.argv if a.startswith("--out=")), None)

PAW = (0.10, 0.24)              # m over the ground: under it the paw as painted, over it the good side's leg
MOUTH_U = 0.95                  # the strip of the mouth's colours
MEET = (0.03, 0.24)             # m off the middle line: the legs' own shift, none .. all of it
INSIDE = (-0.30, 0.05)          # how far the skin faces the other leg: as painted from there
EVEN = (4, 12)                  # how often each vertex looks for its twin again, how many times its move is evened out between
SPINE = (0.16, 0.42)            # m off the middle line: the stripes drawn full to here, as painted from there
SHARP = (0.10, 0.50)            # how dark a faded stripe is (0 the orange beside it, 1 a full one) -> none .. full
PAD = 14                        # texels painted past an island's edge

ease = lambda x: np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))


def load(path):
    img = bpy.data.images.load(path)
    px = np.empty(len(img.pixels), np.float32)
    img.pixels.foreach_get(px)
    return px.reshape(img.size[1], img.size[0], img.channels)


def save(px, path, data=False):
    h, w = px.shape[:2]
    full = np.ones((h, w, 4), np.float32)
    full[..., :px.shape[2]] = px
    img = bpy.data.images.new("out", w, h, alpha=px.shape[2] == 4)
    img.colorspace_settings.name = "Non-Color" if data else "sRGB"
    img.pixels.foreach_set(full.ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()


def sample(px, uv):
    h, w = px.shape[:2]
    x, y = uv[:, 0] * w - .5, uv[:, 1] * h - .5
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = (x - i)[:, None], (y - j)[:, None]
    at = lambda a, b: px[np.clip(b, 0, h - 1), np.clip(a, 0, w - 1)]
    return (at(i, j) * (1 - fx) + at(i + 1, j) * fx) * (1 - fy) + (at(i, j + 1) * (1 - fx) + at(i + 1, j + 1) * fx) * fy


def raster(uv, size):
    """Every texel an island covers: (row, column, triangle, the three weights)."""
    rows, cols, tris, ws = [], [], [], []
    p = uv * size - .5
    for t in range(len(p)):
        a, b, c = p[t]
        x0, x1 = int(np.floor(min(a[0], b[0], c[0]))), int(np.ceil(max(a[0], b[0], c[0])))
        y0, y1 = int(np.floor(min(a[1], b[1], c[1]))), int(np.ceil(max(a[1], b[1], c[1])))
        det = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(det) < 1e-9:
            continue
        gx, gy = np.meshgrid(np.arange(max(x0, 0), min(x1, size - 1) + 1), np.arange(max(y0, 0), min(y1, size - 1) + 1))
        v = ((gx - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (gy - a[1])) / det
        w = ((b[0] - a[0]) * (gy - a[1]) - (gx - a[0]) * (b[1] - a[1])) / det
        edge = 1e-4 + .75 / max(1.0, np.sqrt(abs(det)))         # half a texel past the edge: no seams between triangles
        ok = (v >= -edge) & (w >= -edge) & (v + w <= 1 + edge)
        if ok.any():
            v, w = np.clip(v[ok], 0, 1), np.clip(w[ok], 0, 1)
            s = np.maximum(v + w, 1.0)
            v, w = v / s, w / s
            rows.append(gy[ok]); cols.append(gx[ok]); tris.append(np.full(ok.sum(), t)); ws.append(np.stack([1 - v - w, v, w], 1))
    return np.concatenate(rows), np.concatenate(cols), np.concatenate(tris), np.concatenate(ws)


def onto(tree, normals, p, n):
    """The nearest place on the good skin that faces the same way."""
    place, _, f, d = tree.find_nearest(mathutils.Vector(p))
    if normals[f] @ n < .3:
        best = [x for x in tree.find_nearest_range(mathutils.Vector(p), d + .08) if normals[x[2]] @ n > .45]
        if best:
            place, _, f, d = min(best, key=lambda x: x[3])
    return place, f, d


def twin(arm):
    """Each right-hand bone -> how a mirrored point about it is carried onto its twin: (mirrored head, turn, the twin's head)."""
    out = {}
    for b in arm.data.bones:
        if b.name.endswith("_r") and b.name[:-1] + "l" in arm.data.bones and not b.name.startswith("ear"):
            m, o = b, arm.data.bones[b.name[:-1] + "l"]
            flip = lambda v: mathutils.Vector((-v.x, v.y, v.z))
            d, e = flip(m.tail_local - m.head_local), o.tail_local - o.head_local
            out[b.name] = (np.array(flip(m.head_local)), np.array(d.rotation_difference(e).to_matrix()) * (e.length / d.length), np.array(o.head_local))
    return out


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(HERE, "Tiger_rig.fbx"))
    ob = next(o for o in bpy.data.objects if o.type == "MESH")
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    me = ob.data
    me.calc_loop_triangles()
    P = np.array([v.co for v in me.vertices])
    tv = np.array([t.vertices for t in me.loop_triangles])
    UV = np.array([d.uv for d in me.uv_layers[0].data])[np.array([t.loops for t in me.loop_triangles])]
    names = [g.name for g in ob.vertex_groups]
    W = np.zeros((len(P), len(names)))
    for v in me.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)

    # where each vertex has its twin: across the middle line (the tail's own bends), the right legs bone by bone
    tail = [b for b in arm.data.bones if b.name.startswith("tail_")]
    ay = [b.head_local.y for b in tail] + [tail[-1].tail_local.y]
    ax = [b.head_local.x for b in tail] + [tail[-1].tail_local.x]
    mid = np.interp(P[:, 1], [ay[0] - .01] + ay, [0.0] + ax)
    plain = np.stack([2 * mid - P[:, 0], P[:, 1], P[:, 2]], 1)
    Q, limb = np.zeros_like(P), np.zeros(len(P))
    turned = twin(arm)
    for i, name in enumerate(names):
        w = W[:, i:i + 1]
        if name in turned:
            h, r, o = turned[name]
            Q += w * ((plain - h) @ r.T + o)
            limb += W[:, i]
        else:
            Q += w * plain
    head = sum(W[:, i] for i, n in enumerate(names) if n in ("head", "jaw", "ear_l", "ear_r"))
    left = sum(W[:, i] for i, n in enumerate(names) if n.endswith("_l") and not n.startswith("ear"))
    side = P[:, 0] - mid
    # its shoulders and hips stand a hand's breadth further on than their twins: that shift let go toward the middle line, where
    # the halves meet
    Q = plain + (Q - plain) * ease((np.abs(side) - MEET[0]) / (MEET[1] - MEET[0]))[:, None]

    keep = lambda p: os.path.join(TEX, p + "_before_1225.png")
    for p in ("Tiger_Albedo", "Tiger_Roughness"):
        if not os.path.exists(keep(p)):
            shutil.copyfile(os.path.join(TEX, p + ".png"), keep(p))
    colour, rough = load(keep("Tiger_Albedo"))[..., :3], load(keep("Tiger_Roughness"))[..., :1]

    # the good side's skin only (not the mouth), to find each twin on
    good = (UV[:, :, 0].max(1) < MOUTH_U) & (side[tv].max(1) > -.03) & (limb[tv].max(1) < .5)
    tree = BVHTree.FromPolygons([tuple(p) for p in P], [tuple(int(i) for i in t) for t in tv[good]])
    gt, gu = tv[good], UV[good]
    normal = np.cross(P[tv[:, 1]] - P[tv[:, 0]], P[tv[:, 2]] - P[tv[:, 0]])
    normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-12)
    mirrored = np.cross(Q[tv[:, 1]] - Q[tv[:, 0]], Q[tv[:, 2]] - Q[tv[:, 0]])
    mirrored /= -np.maximum(np.linalg.norm(mirrored, axis=1, keepdims=True), 1e-12)

    # each vertex onto the good side's skin, and what it had to move made even with its neighbours': where the two chests differ,
    # the picture stretches over the difference and does not break
    GN = normal[good]
    vn = np.zeros_like(P)
    for c in range(3):
        np.add.at(vn, tv[:, c], mirrored)
    vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
    e = np.array([x.vertices for x in me.edges])
    e = np.concatenate([e, e[:, ::-1]])
    move = np.zeros_like(P)
    for lap in range(EVEN[0]):
        got, sure = np.zeros_like(P), np.zeros(len(P))
        for i in range(len(P)):
            place, f, d = onto(tree, GN, Q[i] + move[i], vn[i])
            got[i] = np.array(place) - Q[i]
            sure[i] = max(0.02, float(GN[f] @ vn[i])) * np.exp(-(np.linalg.norm(got[i]) / .08) ** 2) + 1e-3
        move = got
        for _ in range(EVEN[1]):
            total, count = got * sure[:, None] * .5, sure * .5
            np.add.at(total, e[:, 0], move[e[:, 1]] * sure[e[:, 1]][:, None])
            np.add.at(count, e[:, 0], sure[e[:, 1]])
            move = total / count[:, None]
    Q = Q + move
    # the insides of its legs and the chest between them are plain cream on both sides: left as painted
    sn = np.zeros_like(P)
    for c in range(3):
        np.add.at(sn, tv[:, c], normal)
    sn /= np.maximum(np.linalg.norm(sn, axis=1, keepdims=True), 1e-12)
    inside = ease((sn[:, 0] - INSIDE[0]) / (INSIDE[1] - INSIDE[0])) * ease((1.04 - P[:, 2]) / .12) * np.maximum(ease((limb - .2) / .4), ease((-.45 - P[:, 1]) / .1))
    under = ease((-sn[:, 2] - .15) / .4) * ease((1.0 - P[:, 2]) / .1) * ease((-.35 - P[:, 1]) / .1) * ease((.8 - limb) / .4)
    cream = np.maximum(inside, under)
    for _ in range(2):
        total, count = cream.copy(), np.ones(len(P))
        np.add.at(total, e[:, 0], cream[e[:, 1]])
        np.add.at(count, e[:, 0], 1.0)
        cream = total / count

    def paint(px, first):
        size = px.shape[0]
        row, col, tri, w = raster(UV, size)
        at = lambda a: (a[tv[tri]] * (w[..., None] if a.ndim == 2 else w)).sum(1)
        skin = UV[tri].max(1)[:, 0] < MOUTH_U
        p, s, h, l, g = at(P), at(side), at(head), at(limb), at(left)
        # how much of its twin's colour each texel takes
        take = np.where((s < 0) & (g < .5) | (l > .5), 1.0, 0.0) * (1 - ease((h - .15) / .5)) * skin
        take *= 1 - ease((at(cream) - .15) / .5)
        leg = ease(l / .4)
        take *= 1 - leg * (1 - ease((p[:, 2] - PAW[0]) / (PAW[1] - PAW[0])))
        q = at(Q)
        out, src = px.copy(), px[row, col]
        far = np.zeros(len(row))
        uv = np.zeros((len(row), 2))
        for i in np.nonzero(take > 0)[0]:
            place, f, d = onto(tree, GN, q[i], mirrored[tri[i]])
            a, b, c = P[gt[f]]
            v0, v1, v2 = b - a, c - a, np.array(place) - a
            d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
            den = d00 * d11 - d01 * d01
            y, z = ((d11 * d20 - d01 * d21) / den, (d00 * d21 - d01 * d20) / den) if den > 1e-16 else (0.0, 0.0)
            uv[i], far[i] = (1 - y - z) * gu[f][0] + y * gu[f][1] + z * gu[f][2], d
        t = take[:, None]
        new = src * (1 - t) + sample(px, uv) * t
        print("[stripes] %d texels, %d take their twin's; the twin lies %.3f m off the skin at the middle, %.3f m at the worst hundredth"
              % (len(row), (take > .5).sum(), np.median(far[take > .5]), np.quantile(far[take > .5], .99)))
        if first:
            new = deepen(new, p, s, h, skin)
        out[row, col] = new
        return pad(out, px, row, col), None

    a, _ = paint(colour, True)
    r, _ = paint(rough, False)
    where = OUT or TEX
    save(a, os.path.join(where, "Tiger_Albedo.png"))
    save(np.repeat(r, 3, 2), os.path.join(where, "Tiger_Roughness.png"), True)
    k = a.shape[0] // r.shape[0]
    big = sample(r, np.stack(np.meshgrid((np.arange(a.shape[1]) + .5) / a.shape[1], (np.arange(a.shape[0]) + .5) / a.shape[0]), -1).reshape(-1, 2)).reshape(a.shape[0], a.shape[1], 1) if k > 1 else r
    save(np.concatenate([a, 1 - big], 2), os.path.join(OUT, "RM_A_Tiger_Albedo.png") if OUT else GAME)
    print("[stripes] written to", where)


def deepen(px, p, s, head, skin):
    """The stripes that fade toward the spine drawn on over it: a texel between the orange and the dark goes to the nearer."""
    light = px @ np.array([.3, .59, .11])
    warm = skin & (head < .3) & (px[:, 0] - px[:, 2] > .25) & (px[:, 2] < .35)
    orange = np.median(px[warm & (light > .5) & (light < .62)], axis=0) if (warm & (light > .5) & (light < .62)).any() else np.array([.84, .45, .05])
    dark = np.median(px[skin & (light > .2) & (light < .3)], axis=0)
    lo, ld = orange @ [.3, .59, .11], dark @ [.3, .59, .11]
    t = np.clip((lo - light) / (lo - ld), 0, 1)
    sharp = ease((t - SHARP[0]) / (SHARP[1] - SHARP[0]))
    w = (1 - ease((np.abs(s) - SPINE[0]) / (SPINE[1] - SPINE[0]))) * (1 - ease((head - .1) / .4)) * ease((p[:, 2] - 1.0) / .15) * (px[:, 2] < .4)
    print("[stripes] orange", np.round(orange * 255), "dark", np.round(dark * 255), "drawn on", int((w * np.abs(sharp - t) > .1).sum()), "texels")
    return np.clip(px + (dark - orange) * ((sharp - t) * w)[:, None], 0, 1)


def pad(out, was, row, col):
    """The margin round every island, as wide as it was painted before, in the island's own new colours."""
    done = np.zeros(out.shape[:2], bool)
    done[row, col] = True
    for _ in range(PAD * out.shape[0] // 1024):
        total, count = np.zeros_like(out), np.zeros(out.shape[:2], np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            d, c = np.roll(done, (dy, dx), (0, 1)), np.roll(out, (dy, dx), (0, 1))
            total += c * d[..., None]
            count += d
        edge = ~done & (count > 0)
        out[edge] = total[edge] / count[edge][:, None]
        done |= edge
    return out


main()
