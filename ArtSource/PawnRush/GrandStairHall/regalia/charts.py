"""A light picture's layout: the faces of a shape unrolled into flat pieces, the pieces side by side on one square picture, and which
spots of the shape each dot of the picture stands for. bake.py gathers the light at those spots and writes the picture.

Light that is kept at the corners of triangles alone goes straight from corner to corner: where the sun's edge or a moulding's shade
crosses a broad face it comes out as a comb. In a picture it lies where it falls, however large the triangles are.
"""
import heapq

import numpy as np

REACH = 4.                                              # a piece grows no longer than this (m), and no further than it fills
FILL = .42                                              # this much of the box round it
WELD = .02                                              # corners of a round shape may be moved this far (m) to meet when it is laid flat
GUTTER = 2                                              # dots round a piece that go on as its edge does: the picture's smaller sizes look over it
SPOTS = np.array([(.28, .10), (-.23, .19), (-.05, -.29)])     # a dot stands for these, in dots from its middle


def beside(I):
    """Per triangle and side the corner at which the same edge begins on the triangle beyond it; -1 where the surface ends or has a crease."""
    a, b = I, np.roll(I, -1, 1)
    edge = (np.minimum(a, b) * (I.max() + 1) + np.maximum(a, b)).ravel()
    order = np.argsort(edge, kind='stable')
    x, y = order[:-1], order[1:]
    pair = (edge[x] == edge[y]) & (I.ravel()[x] != I.ravel()[y])                    # one surface: its two sides run opposite ways along the edge
    out = np.full(edge.shape, -1)
    out[x[pair]], out[y[pair]] = y[pair], x[pair]
    return out.reshape(-1, 3)


def covers(new, old, room=.004):
    """Whether a flat triangle lies over any of the others by more than `room`; touching is not lying over."""
    depth = np.full(len(old), np.inf)
    for ends, near, far in ((new[None], new[None], old), (old, old, new[None])):
        way = np.roll(ends, -1, 1) - ends                                           # the three sides' normals, one after the other
        way = np.stack([-way[..., 1], way[..., 0]], -1) / (np.linalg.norm(way, axis=2, keepdims=True) + 1e-12)
        mine, theirs = np.einsum('nkx,ncx->nkc', way, near), np.einsum('nkx,ncx->nkc', np.broadcast_to(way, (len(old), 3, 2)), np.broadcast_to(far, (len(old), 3, 2)))
        depth = np.minimum(depth, (np.minimum(mine.max(2), theirs.max(2)) - np.maximum(mine.min(2), theirs.min(2))).min(1))
    return bool((depth > room).any())


def unroll(P, I):
    """Lays the triangles I of the points P flat. P holds one point for every place and normal, so triangles hang together only where the
    surface goes on smoothly. Gives each triangle's piece and where on it its corners lie (m)."""
    T = P[I]
    normal = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    area = np.linalg.norm(normal, axis=1)
    normal /= area[:, None] + 1e-20
    other = beside(I)
    turn = np.where(other >= 0, 1 - (normal[:, None] * normal[other // 3]).sum(2), 0)
    side = np.linalg.norm(np.roll(T, -1, 1) - T, axis=2)
    # the third corner over each side: how far along the side, and how far from it
    way = (np.roll(T, -1, 1) - T) / (side[..., None] + 1e-20)
    third = np.roll(T, -2, 1) - T
    along = (third * way).sum(2)
    high = np.linalg.norm(third - along[..., None] * way, axis=2)

    piece, flat, count = np.full(len(I), -1), np.zeros((len(I), 3, 2)), 0
    for seed in np.argsort(-area, kind='stable'):
        if piece[seed] >= 0:
            continue
        k = int(side[seed].argmax())
        flat[seed][[k, (k + 1) % 3, (k + 2) % 3]] = (0, 0), (side[seed, k], 0), (along[seed, k], high[seed, k])
        piece[seed] = count
        low, top = flat[seed].min(0), flat[seed].max(0)
        laid, mine, even, whole = {}, [seed], True, area[seed] / 2
        for c in range(3):
            laid.setdefault(I[seed, c], []).append(flat[seed, c])
        queue = [(turn[seed, s], -area[seed], seed, s) for s in range(3) if other[seed, s] >= 0]
        heapq.heapify(queue)
        while queue:
            bent, _, t, s = heapq.heappop(queue)
            n, m = divmod(int(other[t, s]), 3)
            if piece[n] >= 0:
                continue
            # hung on the edge a..b, on the other side of it than the triangle that is there
            a, b = flat[t, s], flat[t, (s + 1) % 3]
            u = (a - b) / (side[n, m] + 1e-20)
            at = b + u * along[n, m] + np.array([-u[1], u[0]]) * high[n, m]
            c = I[n, (m + 2) % 3]
            for known in laid.get(c, ()):
                if np.abs(known - at).max() < WELD:
                    at = known
                    break
            tri = np.zeros((3, 2))
            tri[m], tri[(m + 1) % 3], tri[(m + 2) % 3] = b, a, at
            lower, higher = np.minimum(low, at), np.maximum(top, at)
            (x0, y0), (x1, y1), (x2, y2) = tri
            box = higher - lower
            if (box.max() > max(REACH, 1.02 * (top - low).max()) or box.prod() > max(.05, (whole + area[n] / 2) / FILL)
                    or (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0) < .5 * area[n]):
                continue
            still = even and bent < 1e-6
            if not still and covers(tri, flat[mine]):
                continue
            even, low, top, whole = still, lower, higher, whole + area[n] / 2
            piece[n], flat[n] = count, tri
            mine.append(n)
            laid.setdefault(c, []).append(at)
            for e in range(3):
                if e != m and other[n, e] >= 0 and piece[other[n, e] // 3] < 0:
                    heapq.heappush(queue, (turn[n, e], -area[n], n, e))
        flat[mine] = upright(flat[mine], side[mine])
        count += 1
    return piece, flat


def upright(Q, side):
    """A flat piece turned so that the box round it is the smallest, its long side along the first axis, its corner at 0, 0."""
    edges = (np.roll(Q, -1, 1) - Q).reshape(-1, 2)[np.argsort(-side.ravel())[:40]]
    best = None
    for a in np.unique(np.round(np.arctan2(edges[:, 1], edges[:, 0]) % (np.pi / 2), 4)):
        c, s = np.cos(a), np.sin(a)
        R = Q @ np.array([[c, -s], [s, c]])
        size = np.ptp(R.reshape(-1, 2), 0)
        if best is None or size.prod() < best[0] - 1e-9:
            best = size.prod(), R, size
    R = best[1] if best[2][0] >= best[2][1] else best[1][..., ::-1]
    return R - R.reshape(-1, 2).min(0)


def rows(wide, high, across):
    """Boxes in rows `across` wide, the highest first. Gives their corners and how high they reach."""
    at, x, y, row = np.zeros((len(wide), 2), int), 0, 0, 0
    for k in np.lexsort((-wide, -high)):
        if x + wide[k] > across:
            x, y, row = 0, y + row, 0
        row = row or high[k]
        at[k] = x, y
        x += wide[k]
    return at, y + row


class Layout:
    """The pieces side by side on a picture of `size` dots (across, up), a dot every `dot` metres (one number a piece), coarser if they do not fit."""

    def __init__(self, piece, flat, dot, size):
        self.size, self.piece = size, piece
        n = piece.max() + 1
        long = np.zeros((n, 2))
        np.maximum.at(long, piece, flat.max(1))
        self.coarser = 1.
        while True:
            steps = np.maximum(np.ceil(long / (dot * self.coarser)[:, None] - .15).astype(int), 1)
            self.at, used = rows(steps[:, 0] + 1 + 2 * GUTTER, steps[:, 1] + 1 + 2 * GUTTER, size[0])
            if used <= size[1]:
                break
            self.coarser *= 1.03
        self.steps, self.used = steps, used / size[1]
        # the dots at a piece's edges lie on its edges
        self.flat = flat * (steps / np.maximum(long, 1e-9))[piece][:, None]
        self.place = (self.flat + self.at[piece][:, None] + GUTTER + .5) / size     # of the triangles' corners, for the shader

    def dots(self):
        """Every dot of the pieces: its piece, and where on the piece it is."""
        many = (self.steps + 1).prod(1)
        first = np.cumsum(many) - many
        owner = np.repeat(np.arange(len(many)), many)
        k = np.arange(many.sum()) - first[owner]
        wide = self.steps[owner, 0] + 1
        return owner, np.stack([k % wide, k // wide], 1), first

    def spots(self):
        """What the dots stand for. Gives the dots (piece, place on the picture), and per dot three spots: the triangle each lies on and its share of
        that triangle's corners. A spot beyond the edge is turned back over it. Dots that no triangle comes near are left out."""
        owner, grid, first = self.dots()
        spot = (grid[:, None] + SPOTS).astype('f4')
        near, on, share, away = self.find(spot, first, np.arange(len(grid)))
        out = away > 1e-3
        turned = np.where(out[..., None], 2 * near - spot, spot)
        ask = np.nonzero(out.any(1) & (away.min(1) < 1.2))[0]
        _, on2, share2, _ = self.find(turned[ask], first, ask)
        on[ask], share[ask] = on2, share2
        keep = away.min(1) < 1.2
        pixel = self.at[owner] + GUTTER + grid
        return owner[keep], pixel[keep], on[keep], share[keep]

    def find(self, spot, first, dot):
        """For the spots (n, 3, 2) of the dots `dot` the nearest place on their pieces: the place, the triangle, its corners' shares, how far."""
        slot = np.full(int((self.steps + 1).prod(1).sum()), -1)
        slot[dot] = np.arange(len(dot))
        near, on = np.zeros(spot.shape, 'f4'), np.zeros(spot.shape[:2], int)
        share, away = np.zeros((*spot.shape[:2], 3), 'f4'), np.full(spot.shape[:2], 9., 'f4')
        # every triangle with every dot within a dot and a half of its box
        steps = self.steps[self.piece]
        low = np.clip(np.floor(self.flat.min(1) - 1.5).astype(int), 0, steps)
        high = np.clip(np.ceil(self.flat.max(1) + 1.5).astype(int), 0, steps)
        box = high - low + 1
        many = box.prod(1)
        for part in np.array_split(np.arange(len(many)), max(1, int(many.sum() // 1500000) + 1)):
            t = np.repeat(part, many[part])
            k = np.arange(len(t)) - np.repeat(np.cumsum(many[part]) - many[part], many[part])
            u, v = low[t, 0] + k % box[t, 0], low[t, 1] + k // box[t, 0]
            d = slot[first[self.piece[t]] + v * (steps[t, 0] + 1) + u]
            t, d = t[d >= 0], d[d >= 0]
            for s in range(3):
                q, w, far = nearest(self.flat[t], spot[d, s])
                order = np.lexsort((far, d))
                best = order[np.concatenate([[True], d[order][1:] != d[order][:-1]])] if len(order) else order
                best = best[far[best] < away[d[best], s]]
                near[d[best], s], on[d[best], s], share[d[best], s], away[d[best], s] = q[best], t[best], w[best], far[best]
        return near, on, share, away


    def seams(self, I):
        """Edges of the triangles I that are one line on the shape and two on the picture: per line and side where it begins and where it ends, in dots."""
        other = beside(I)
        t, s = np.nonzero(other > np.arange(other.size).reshape(other.shape))
        n, m = np.divmod(other[t, s], 3)
        on = self.flat + self.at[self.piece][:, None] + GUTTER
        lines = np.stack([np.stack([on[t, s], on[t, (s + 1) % 3]], 1), np.stack([on[n, (m + 1) % 3], on[n, m]], 1)], 1)
        return lines[np.abs(lines[:, 0] - lines[:, 1]).max((1, 2)) > 1e-3]


def dots_of(place, size):
    """The four dots round each place on a picture (across, up) `size` large, as one number each, and their shares."""
    low = np.floor(place).astype(np.int64)
    x, y = (place - low).T
    first = low[:, 1] * size[0] + low[:, 0]
    return np.stack([first, first + 1, first + size[0], first + size[0] + 1], 1), np.stack([(1 - x) * (1 - y), x * (1 - y), (1 - x) * y, x * y], 1).astype('f4')


def sew(picture, own, under, lines, reach=8.):
    """Takes away the step in the light (high, wide, n) where the two sides of a seam (Layout.seams) meet. own: which piece a dot is on, or -1;
    under: the dots that lie under something, which nobody sees. What is added to the dots is as even as can be on every piece and fades
    within some `reach` dots: least squares, found by conjugate gradients."""
    size = own.shape[::-1]
    many = np.ceil(np.linalg.norm(lines[:, :, 1] - lines[:, :, 0], axis=2).max(1)).astype(int) + 1
    line = np.repeat(np.arange(len(lines)), many)
    along = (np.arange(len(line)) - np.repeat(np.cumsum(many) - many, many)) / np.maximum(many - 1, 1)[line]
    dot, share = zip(*(dots_of(lines[line, k, 0] + (lines[line, k, 1] - lines[line, k, 0]) * along[:, None], size) for k in (0, 1)))
    dot, share = np.concatenate(dot, 1), np.concatenate([share[0], -share[1]], 1)                       # one side's light less the other's
    # only the pieces that have seams
    used = np.zeros(own.max() + 1, bool)
    used[own.ravel()[dot]] = True
    keep = np.nonzero((own >= 0) & used[own])
    slot = np.full(own.size, -1)
    slot[keep[0] * size[0] + keep[1]] = np.arange(len(keep[0]))
    dot, own, under = slot[dot], own[keep], under[keep]
    ties = []
    for down, across in ((0, 1), (1, 0)):
        there = np.minimum(keep[0] + down, size[1] - 1) * size[0] + np.minimum(keep[1] + across, size[0] - 1)
        there = slot[there]
        here = np.nonzero((there > np.arange(len(there))) & (own == own[there]))[0]
        ties.append((here, there[here], np.where(under[here] | under[there[here]], .1, 1.).astype('f4')))
    hold = np.where(under, .01, 1.).astype('f4') / reach ** 2
    TIGHT = 4.

    def pull(e):
        out = hold * e
        for a, b, w in ties:
            step = (e[a] - e[b]) * w
            out[a] += step
            out[b] -= step
        return out + TIGHT * np.bincount(dot.ravel(), (share * (e[dot] * share).sum(1)[:, None]).ravel(), len(e)).astype('f4')

    scale = hold + TIGHT * np.bincount(dot.ravel(), (share ** 2).ravel(), len(hold)).astype('f4')
    for a, b, w in ties:
        scale[a] += w
        scale[b] += w
    picture = picture.copy()
    for k in range(picture.shape[2]):
        value = picture[..., k][keep]
        off = -TIGHT * np.bincount(dot.ravel(), (share * (value[dot] * share).sum(1)[:, None]).ravel(), len(value)).astype('f4')
        e, way = np.zeros_like(value), off / scale
        power = float((off * way).sum(dtype=float))
        enough = power * 1e-6
        for _ in range(300):
            if power <= enough:
                break
            pushed = pull(way)
            far = power / float((way * pushed).sum(dtype=float))
            e += far * way
            off -= far * pushed
            now = float((off * off / scale).sum(dtype=float))
            way, power = off / scale + way * (now / power), now
        picture[..., k][keep] = value + e
    return picture


def nearest(T, Q):
    """The place on each flat triangle nearest to a point: the place, the corners' shares there, how far it is."""
    a, u, v, p = T[:, 0], T[:, 1] - T[:, 0], T[:, 2] - T[:, 0], Q - T[:, 0]
    d = u[:, 0] * v[:, 1] - u[:, 1] * v[:, 0]
    d = np.where(np.abs(d) < 1e-12, 1e-12, d)
    x, y = (p[:, 0] * v[:, 1] - p[:, 1] * v[:, 0]) / d, (u[:, 0] * p[:, 1] - u[:, 1] * p[:, 0]) / d
    w = np.stack([1 - x - y, x, y], 1)
    outside = np.nonzero(w.min(1) < -1e-6)[0]
    if len(outside):
        far = np.full(len(outside), np.inf)
        for k in range(3):                                                          # then it is on one of the edges
            e, f = T[outside, k], T[outside, (k + 1) % 3]
            way = f - e
            go = np.clip(((Q[outside] - e) * way).sum(1) / np.maximum((way ** 2).sum(1), 1e-20), 0, 1)
            gap = np.linalg.norm(e + way * go[:, None] - Q[outside], axis=1)
            better = gap < far
            far[better] = gap[better]
            one = np.zeros((better.sum(), 3))
            one[:, k], one[:, (k + 1) % 3] = 1 - go[better], go[better]
            w[outside[better]] = one
    w = np.clip(w, 0, 1)
    place = (T * w[..., None]).sum(1)
    return place, w, np.linalg.norm(place - Q, axis=1)
