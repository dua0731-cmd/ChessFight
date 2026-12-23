"""Side by side in one light and one lens: the liked gate as it is in the game and the wall laid by rule; then how crooked, at one size of stone.
python3 compare.py draft|final ours|theirs|calm|now|wild|sheet"""

import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import fbxread
from paths import OUT, REPO, asset
from rampart import LEVELS
from stage import F, Stage, rot
from unroll import CASTLE

FONT = asset("Assets/Resources/Fonts/BlackHanSans-Regular.ttf")
O = OUT + "/"
BASE = (0.92, 0.69, 0.475)
q = sys.argv[1]
K = 1 if q == "draft" else 2
SPP = 10 if q == "draft" else 12
TINT = {"RcyCastle_OuterGate": (1.20, 1.17, 1.08), "RcyCastle_Towers": (1.33, 1.14, 1.06), "RcyCastle_Walls": (1.10, 1.05, 0.93)}
NAMES = dict(calm="얌전하게", now="지금 정도", wild="더 엉성하게")


def floor(st, tufts=True):
    flat = lambda X, Z: np.zeros_like(np.asarray(X, float))
    worn = lambda X, Z: np.clip(0.95 - np.abs(Z + 7.0 + 0.7 * np.sin(X * 0.5)) / 3.4 + 0.12 * np.sin(X * 1.1) * np.sin(Z * 0.9), 0, 1)
    st.ground(-44, 24, -22, 8, flat, worn, px=0.03, step=1.0)
    st.S.add(
        np.array([(-90, -0.05, -90), (90, -0.05, -90), (90, -0.05, 90), (-90, -0.05, 90)]) * F,
        [(0, 1, 2), (0, 2, 3)],
        st.plain,
        color=(0.14, 0.235, 0.044),
    )
    if tufts:
        rng = np.random.default_rng(8)
        c = rng.uniform((-30, -13), (8, -0.6), (150, 2))
        p = np.concatenate([a + rng.normal(0, 0.28, (int(rng.integers(4, 15)), 2)) for a in c])
        p = p[(worn(p[:, 0], p[:, 1]) < 0.25) & (p[:, 1] < -0.5)]
        st.tufts(np.stack([p[:, 0], 0 * p[:, 0], p[:, 1]], 1), size=(0.30, 0.22), seed=5)


def theirs():
    st = Stage(BASE)
    S = st.S
    o = fbxread.load(asset(CASTLE + "RcyCastleOuterGate.fbx"))[0]
    P = o["P"] / 100.0
    for i, m in enumerate(o["mats"]):
        t = o["tri"][o["mat"] == i]
        n = CASTLE + m + "_N.png"
        mid = S.mat(
            rough=0.78, spec=0.5, tex=S.tex(asset(CASTLE + m + ".png")), ntex=S.tex(asset(n), False) if os.path.exists(os.path.join(REPO, n)) else -1
        )
        S.add(P[o["cp"][t].reshape(-1)], np.arange(3 * len(t)).reshape(-1, 3), mid, N=o["N"][t], UV=o["UV"][t], color=TINT[m])
    floor(st)
    st.piece("pawn", (-13.6, 0, -3.6), 1.02, 25)
    st.shoot(O + "c_theirs", (-15.4, 1.75, -15.2), (-12.1, 4.6, 0), 47, (800 * K, 600 * K), SPP)


def ours():
    st = Stage(BASE)
    st.run((-32, 0), (-8, 0), 0.0, 5.85, 11, foot=0.06)
    st.battlement((-32, 0), (-8, 0), 6.0, 1.0, 12)
    st.tower(-7.4, 2.2, 4.0, 0.0, 11.0, 15, teeth=8)
    st.finish()
    floor(st)
    st.piece("pawn", (-13.6, 0, -3.6), 1.02, 25)
    st.shoot(O + "c_ours", (-15.4, 1.75, -15.2), (-12.1, 4.6, 0), 47, (800 * K, 600 * K), SPP)


def dial(level):
    st = Stage(BASE, LEVELS[level])
    st.run((-32, 0), (12, 0), 0.0, 5.85, 41, foot=0.06)
    st.battlement((-32, 0), (12, 0), 6.0, 1.2, 42)
    st.finish()
    floor(st)
    st.piece("pawn", (-10.9, 0, -2.6), 1.02, 20)
    st.piece("rook", (-8.9, 6.02, 2.55), 2.85, -4, rot("x", 6))
    st.shoot(O + "d_" + level, (-11.2, 1.8, -13.6), (-10.2, 4.55, 0), 46, (800 * K, 600 * K), SPP)


def label(files, names, out, gap=8):
    ims = [Image.open(O + f + ".png") for f in files]
    h = ims[0].height
    f = ImageFont.truetype(FONT, 26 * K)
    H = 48 * K
    W = sum(i.width for i in ims) + gap * K * (len(ims) - 1)
    S = Image.new("RGB", (W, h + H), (250, 247, 240))
    d = ImageDraw.Draw(S)
    x = 0
    for im, n in zip(ims, names):
        S.paste(im, (x, H))
        d.text((x + im.width / 2, H / 2), n, font=f, fill=(60, 48, 40), anchor="mm")
        x += im.width + gap * K
    S.save(O + out + ".png")


if __name__ == "__main__":
    for w in sys.argv[2:]:
        if w == "sheet":
            label(["c_theirs", "c_ours"], ["승규님 성문 (지금 게임에 있는 것)", "룩 성벽 두 번째 시험"], "sheet_compare")
            label(["d_now", "d_wild"], [NAMES[k] for k in ("now", "wild")], "sheet_dial")
        else:
            dict(theirs=theirs, ours=ours).get(w, lambda: dial(w))()
