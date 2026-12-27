"""The rampart's grey box in plain colours, out of dy's own list of the level (rr_layout.py): the layout pictures a concept order is painted over.

python3 greybox.py draft|final <view> [<view> ...]
"""

import math
import os
import sys

import numpy as np
from paths import REPO
from paths import out as outfile

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(REPO, "Docs/절차적맵/02_코드/blender/rampart"))
import rr_layout as rl  # noqa: E402
from stage import F, Stage, ico  # noqa: E402

# view -> (eye, look at, degrees)
VIEWS = dict(
    over=((-116, 46, -50), (-15, 3, 55), 40),  # the whole place from its front left corner
    wall=((-31, 2.6, -7.5), (-15.2, 5.0, 17), 58),  # the outer wall and its ladders from the meadow
)
# Map art has no figures: people, workers and chess pieces stay out, and so do the marks on the ground.
FIGURES = ("person", "crew", "worker", "rook defender", "drill rook", "drill line", "landing mark")

HEX = dict(
    stone="dccfb9",
    walk="cbbda3",
    grass="8fb76a",
    earth="b28f63",
    rock="8e8272",
    wood="9b6b3e",
    hide="7a5232",
    iron="4b4e55",
    roof="2d3d6e",
    cloth="f2ede0",
    gold="d4a336",
    figure="c9a77a",
    defender="5d7192",
    rook="efe6d2",
    knight="8a5a36",
    sq_light="f2e8d2",
    sq_dark="7d6649",
    line="6f8fc9",
    ladder="e39a3c",
    tower_floor="c7b08a",
    pennant="c8472f",
    carpet="b3263a",
    arrow="ffd45a",
    mark="e03131",
)  # dy's rr_blockout.MATS
_l = lambda c: c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
COL = {k: tuple(_l(int(v[i : i + 2], 16) / 255) for i in (0, 2, 4)) for k, v in HEX.items()}


def draw(st, keep=lambda s: True):
    S = st.S
    m = S.mat(rough=0.9, spec=0.2, plainb=0.8)
    col = COL

    def hexa(p, c):
        S.add(
            np.array(p) * F,
            [(0, 1, 2), (0, 2, 3), (4, 5, 6), (4, 6, 7), (0, 1, 5), (0, 5, 4), (1, 2, 6), (1, 6, 5), (2, 3, 7), (2, 7, 6), (3, 0, 4), (3, 4, 7)],
            m,
            color=c,
        )

    def ring(p0, p1, r0, r1, c, n=28):
        p0, p1 = np.array(p0, float), np.array(p1, float)
        d = p1 - p0
        d /= np.linalg.norm(d)
        u = np.cross(d, [1, 0, 0] if abs(d[0]) < 0.9 else [0, 1, 0])
        u /= np.linalg.norm(u)
        v = np.cross(d, u)
        t = np.arange(n) * 2 * math.pi / n
        o = np.cos(t)[:, None] * u + np.sin(t)[:, None] * v
        P = np.vstack([p0 + o * r0, p1 + o * r1, p0, p1])
        T = (
            [(j, (j + 1) % n, n + (j + 1) % n) for j in range(n)]
            + [(j, n + (j + 1) % n, n + j) for j in range(n)]
            + [(2 * n, j, (j + 1) % n) for j in range(n)]
            + [(2 * n + 1, n + j, n + (j + 1) % n) for j in range(n)]
        )
        S.add(P * F, T, m, color=c)

    for s in rl.shapes():
        if not keep(s):
            continue
        c = col.get(s["mat"], (0.5, 0.5, 0.5))
        k = s["kind"]
        if k == "box":
            L, H, D = (v / 2 for v in s["size"])
            dx, dz = s["dir"]
            ax = np.array([dx, 0, dz])
            de = np.array([-dz, 0, dx])
            up = np.array([0, 1.0, 0])
            a = math.radians(s["tilt"])
            u2 = up * math.cos(a) + de * math.sin(a)
            d2 = de * math.cos(a) - up * math.sin(a)
            C = np.array(s["c"])
            hexa([C + ax * i * L + u2 * j * H + d2 * q * D for q in (-1, 1) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], c)
        elif k == "cyl":
            C = np.array(s["c"])
            h = np.array([0, s["length"] / 2, 0]) if s["axis"] == "y" else np.array([s["length"] / 2, 0, 0])
            ring(C - h, C + h, s["d"] / 2, s["d"] / 2, c)
        elif k == "cone":
            b = np.array(s["base"])
            ring(b, b + [0, s["h"], 0], s["d"] / 2, 0.01, c)
        elif k == "ball":
            V, T = ico(3)
            S.add((np.array(s["c"]) + V * s["d"] / 2) * F, T, m, N=V * F, color=c)
        elif k == "slab":
            a, b = np.array(s["a"], float), np.array(s["b"], float)
            d = b - a
            d /= np.linalg.norm(d)
            w = np.cross([0, 1, 0], d)
            w /= np.linalg.norm(w)
            w = w * s["width"] / 2
            u = np.cross(d, w)
            u = u / np.linalg.norm(u) * s["thick"] / 2
            hexa([p + i * w + j * u for p in (a, b) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], c)
        elif k == "ramp":
            hexa(
                [
                    (s["x0"], s["y0"], s["z0"]),
                    (s["x1"], s["y0"], s["z0"]),
                    (s["x1"], s["y0"] - 0.5, s["z0"]),
                    (s["x0"], s["y0"] - 0.5, s["z0"]),
                    (s["x0"], s["y1"], s["z1"]),
                    (s["x1"], s["y1"], s["z1"]),
                    (s["x1"], s["y0"] - 0.5, s["z1"]),
                    (s["x0"], s["y0"] - 0.5, s["z1"]),
                ],
                c,
            )


def place(s):
    """a shape of the place itself: no figure, no mark"""
    return s["tag"] not in ("figure", "way") and not any(f in s["name"] for f in FIGURES)


def gorges(st):
    """the land around the spur, which the layout does not have: a river to the left and right, meadows beyond, the ground before and behind"""
    m = st.S.mat(rough=0.95, spec=0.1, plainb=0.8)
    water = tuple(_l(v / 255) for v in (70, 150, 190))
    edge, far = rl.SPUR_X + 1.5, 112

    def box(x0, x1, y0, y1, z0, z1, c):
        P = np.array([(x, y, z) for z in (z0, z1) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))], float)
        S = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        st.S.add(P * F, [t for a, b, c_, d in S for t in ((a, b, c_), (a, c_, d))], m, color=c)

    for s in (-1, 1):
        box(*sorted((s * far, s * 420)), -40, -5, -320, 520, COL["rock"])
        box(*sorted((s * far, s * 420)), -5, -4, -320, 520, COL["grass"])
        box(*sorted((s * edge, s * far)), -40, -37, -320, 520, water)
    for z0, z1, top in ((-320, -18, 0.0), (rl.KEEP_Z + 3, 520, rl.BAILEY_Y)):
        box(-edge, edge, -40, top - 1, z0, z1, COL["rock"])
        box(-edge, edge, top - 1, top, z0, z1, COL["grass"])


if __name__ == "__main__":
    st = Stage()
    draw(st, place)
    gorges(st)
    size, spp = ((768, 512), 6) if sys.argv[1] == "draft" else ((1536, 1024), 24)
    for v in sys.argv[2:]:
        st.shoot(outfile("grey_" + v), *VIEWS[v], size, spp)
