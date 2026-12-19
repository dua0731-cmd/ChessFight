# Draws a race section as the bots' eyes know it (-botEyesDump files): the course's own floor by height, where there is no room to
# stand, the route with its metres, the checkpoints, and every mover's shapes where they are at a moment (dotted: the box swept).
# Usage: python map_view.py <dump.json> <out.png> [--from <route m>] [--to <route m>] [--at <seconds>] [--px <pixels a metre>]
#        [--runs <run folder>]   marks where that run's bots gave up (eyes_stuck, orange) and fell (fall, red)
# Needs numpy and Pillow (on this PC: the Python 3.10 install).
import argparse, glob, io, json, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont


def qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz)


def qrot(q, v):
    x, y, z, w = q
    u = np.array([x, y, z])
    v = np.array(v, float)
    return v + 2*np.cross(u, np.cross(u, v) + w*v)


def pose_at(m, t, now):
    P = m['poses']
    if len(P) == 1:
        return P[0]
    i = (t - now)/.2
    a = max(0, min(len(P)-2, int(i)))
    f = min(1, max(0, i-a))
    p, q = P[a], P[a+1]
    s = -1 if sum(p[k]*q[k] for k in range(4, 8)) < 0 else 1
    r = [p[k]*(1-f) + (q[k] if k < 4 else s*q[k])*f for k in range(8)]
    n = math.sqrt(sum(r[k]**2 for k in range(4, 8))) or 1
    return r[:4] + [r[k]/n for k in range(4, 8)]


def shape_top(m, s, t, now):
    p = pose_at(m, t, now)
    q = tuple(p[4:8])
    c = np.array(p[1:4]) + qrot(q, s['c'])
    r = qmul(q, tuple(s['r']))
    h = s['h']
    ax = [qrot(r, e) for e in ((1, 0, 0), (0, 1, 0), (0, 0, 1))]
    if s['t'] == 0:
        k = max(range(3), key=lambda i: abs(ax[i][1]))
        i, j = [x for x in range(3) if x != k]
        top = c + ax[k]*h[k]*(1 if ax[k][1] > 0 else -1)
        pts = [top + ax[i]*h[i]*sa + ax[j]*h[j]*sb for sa, sb in ((1, 1), (1, -1), (-1, -1), (-1, 1))]
        return 'poly', pts, top[1], abs(ax[k][1])
    if s['t'] == 3:
        return 'disc', (c + ax[1]*h[1]*(1 if ax[1][1] > 0 else -1), h[0]), c[1]+abs(ax[1][1])*h[1], abs(ax[1][1])
    if s['t'] == 1:
        return 'ball', (c, h[0]), c[1]+h[0], 0
    a, b = c+ax[1]*h[1], c-ax[1]*h[1]
    return 'rod', (a, b, h[0]), max(a[1], b[1])+h[0], 0


def ramp(f):
    f = max(0., min(1., f))
    stops = [(60, 40, 110), (50, 100, 150), (40, 160, 130), (130, 200, 90), (245, 225, 70)]
    x = f*(len(stops)-1)
    i = min(len(stops)-2, int(x))
    g = x-i
    return tuple(int(stops[i][k]*(1-g)+stops[i+1][k]*g) for k in range(3))


PAL = [(230, 80, 60), (70, 140, 250), (250, 160, 40), (170, 90, 220), (40, 200, 220), (220, 70, 160), (150, 110, 60), (120, 200, 60), (90, 90, 230), (200, 200, 60)]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('dump')
    ap.add_argument('out')
    ap.add_argument('--from', dest='a0', type=float, default=0)
    ap.add_argument('--to', dest='a1', type=float, default=1e9)
    ap.add_argument('--at', type=float, default=0)
    ap.add_argument('--px', type=float, default=14)
    ap.add_argument('--runs', default='')
    a = ap.parse_args()
    d = json.load(io.open(a.dump, encoding='utf-8'))
    now = d['now']
    route = np.array(d['routes'][0])
    seg = np.linalg.norm(np.diff(route, axis=0), axis=1)
    cum = np.r_[0, np.cumsum(seg)]
    F = [r for r in d['floor'] if a.a0 - 1 <= r[3] <= a.a1 + 1]
    xs = [r[0] for r in F]
    zs = [r[1] for r in F]
    x0, x1, z0, z1 = min(xs)-.5, max(xs)+.5, min(zs)-.5, max(zs)+.5
    # long sections lie on their side: the map's z runs to the right
    side = (z1-z0) > (x1-x0)
    W, H = ((z1-z0), (x1-x0)) if side else ((x1-x0), (z1-z0))
    k = a.px
    top = 40
    img = Image.new('RGB', (int(W*k)+1, int(H*k)+1+top), (12, 12, 20))
    dr = ImageDraw.Draw(img, 'RGBA')
    try:
        font = ImageFont.truetype('arial.ttf', 11)
        big = ImageFont.truetype('arial.ttf', 14)
    except Exception:
        font = big = ImageFont.load_default()

    def P(x, z):
        return ((z-z0)*k, (x1-x)*k+top) if side else ((x-x0)*k, (z1-z)*k+top)

    hs = [r[2] for r in F if r[2] is not None]
    lo, hi = (min(hs), max(hs)) if hs else (0, 1)
    s = .125*k+.6
    for r in F:
        if r[5] == 1:
            continue
        x, y = P(r[0], r[1])
        c = (95, 95, 95) if r[5] == 2 else ramp((r[2]-lo)/max(.01, hi-lo))
        dr.rectangle([x-s, y-s, x+s, y+s], fill=c)
    cols = {}
    for m in d['movers']:
        mn, mx = m['swept']
        if mx[0] < x0 or mn[0] > x1 or mx[2] < z0 or mn[2] > z1:
            continue
        c = cols.setdefault(m['type'], PAL[len(cols) % len(PAL)])
        q = [P(mn[0], mn[2]), P(mx[0], mn[2]), P(mx[0], mx[2]), P(mn[0], mx[2])]
        dr.line(q+[q[0]], fill=c+(120,), width=1)
        tops = []
        for sh in m['shapes']:
            kind, g, t, up = shape_top(m, sh, now + a.at, now)
            tops.append(t)
            if kind == 'poly':
                dr.polygon([P(p[0], p[2]) for p in g], fill=c+(120,), outline=(0, 0, 0, 255))
            elif kind in ('disc', 'ball'):
                x, y = P(g[0][0], g[0][2])
                R = g[1]*k
                dr.ellipse([x-R, y-R, x+R, y+R], fill=c+(120,), outline=(0, 0, 0, 255))
            else:
                dr.line([P(g[0][0], g[0][2]), P(g[1][0], g[1][2])], fill=c+(120,), width=max(1, int(g[2]*2*k)))
        p = pose_at(m, now + a.at, now)
        x, y = P(p[1], p[3])
        dr.text((x-8, y-6), f"{max(tops):.1f}", fill=(255, 255, 255, 255), font=font)
    dr.line([P(p[0], p[2]) for p in route], fill=(255, 40, 40, 255), width=2)
    for mtr in range(0, int(cum[-1])+1, 5):
        if not a.a0-1 <= mtr <= a.a1+1:
            continue
        i = min(len(seg)-1, int(np.searchsorted(cum, mtr, 'right'))-1)
        f = (mtr-cum[i])/max(seg[i], 1e-6)
        p = route[i]+(route[i+1]-route[i])*f
        x, y = P(p[0], p[2])
        dr.ellipse([x-2, y-2, x+2, y+2], fill=(255, 255, 255, 255))
        dr.text((x+3, y+2), str(mtr), fill=(255, 190, 190, 255), font=font)
    for cp in d['checkpoints']:
        x, y, z = cp['pos']
        u, v = P(x, z)
        dr.text((u, v), f"CP{cp['n']}", fill=(120, 255, 255, 255), font=big)
    tail = ''
    if a.runs:
        S, L = [], []
        for p in glob.glob(a.runs + '/i*/pr_*.jsonl'):
            for l in io.open(p, encoding='utf-8'):
                if '"ev":"eyes_stuck"' in l or '"ev":"fall"' in l:
                    o = json.loads(l)
                    (S if o['ev'] == 'eyes_stuck' else L).append(o['pos'])
        for q, c, n in ((S, (255, 150, 0, 200), 'gave up'), (L, (255, 0, 0, 220), 'fell')):
            q = [p for p in q if x0 <= p[0] <= x1 and z0 <= p[2] <= z1]
            for p in q:
                x, y = P(p[0], p[2])
                dr.ellipse([x-2.5, y-2.5, x+2.5, y+2.5], fill=c)
            tail += f'   {n} {len(q)}'
    dr.text((4, 3), f"{d['section']}  route {max(0, a.a0):.0f}-{min(a.a1, cum[-1]):.0f} m  t+{a.at:.1f} s  floor {lo:.1f}..{hi:.1f} m{tail}", fill=(255, 255, 255, 255), font=big)
    x = 4
    for t, c in cols.items():
        dr.rectangle([x, 23, x+9, 32], fill=c)
        dr.text((x+12, 21), t, fill=(230, 230, 230, 255), font=font)
        x += 22 + 7*len(t)
    img.save(a.out)
    print(a.out, img.size, 'route', round(float(cum[-1]), 1), 'floor', lo, hi)


main()
