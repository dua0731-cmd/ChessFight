"""Side by side in one light and one lens: the liked gate as it is in the game, and the wall laid by rule. Then the one dial: how crooked."""

import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import fbxread
from paths import OUT, REPO, asset
from stage import F, Stage, rot
from unroll import CASTLE

FONT = asset("Assets/Resources/Fonts/BlackHanSans-Regular.ttf")
O = OUT + "/"
BASE = (0.93, 0.69, 0.475)
q = sys.argv[1]
K = 1 if q == "draft" else 2
SPP = 10 if q == "draft" else 20
TINT = {"RcyCastle_OuterGate": (1.20, 1.17, 1.08), "RcyCastle_Towers": (1.33, 1.14, 1.06), "RcyCastle_Walls": (1.10, 1.05, 0.93)}


def floor(st):
    st.S.add(
        np.array([(-90, 0, -90), (90, 0, -90), (90, 0, 90), (-90, 0, 90)]) * F,
        [(0, 1, 2), (0, 2, 3)],
        st.S.mat(rough=0.95, spec=0.1, plainb=0.8),
        color=(0.105, 0.235, 0.045),
    )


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
    st.shoot(O + "c_theirs", (-15.4, 1.75, -15.2), (-12.1, 4.6, 0), 47, (640 * K, 600 * K), SPP)


def ours():
    st = Stage(BASE)
    st.run((-32, 0), (-8, 0), 0.0, 6.0, 11)
    st.battlement((-32, 0), (-8, 0), 6.0, 1.0, 12)
    st.tower(-7.4, 2.2, 4.0, 0.0, 11.0, 15, teeth=8, taper=0.45)
    st.finish()
    floor(st)
    st.piece("pawn", (-13.6, 0, -3.6), 1.02, 25)
    st.shoot(O + "c_ours", (-15.4, 1.75, -15.2), (-12.1, 4.6, 0), 47, (640 * K, 600 * K), SPP)


DIAL = [
    ("얌전하게", dict(jit=0.05, wander=0.02, lean=0.03, corner=0.01, stand=0.02, split=0.0, wonk=0.3)),
    ("지금", {}),
    ("더 엉성하게", dict(jit=0.20, wander=0.17, lean=0.27, corner=0.09, stand=0.10, split=0.08, wonk=2.0)),
]


def dial(i):
    st = Stage(BASE, DIAL[i][1])
    st.run((-32, 0), (12, 0), 0.0, 6.0, 41)
    st.battlement((-32, 0), (12, 0), 6.0, 1.2, 42)
    st.finish()
    floor(st)
    st.piece("pawn", (-10.9, 0, -2.6), 1.02, 20)
    st.piece("rook", (-8.9, 6.02, 2.55), 2.85, -4, rot("x", 6))
    st.shoot(O + f"d{i}", (-11.2, 1.8, -13.6), (-10.2, 4.55, 0), 46, (432 * K, 520 * K), SPP)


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
    w = sys.argv[2]
    if w == "theirs":
        theirs()
    elif w == "ours":
        ours()
    elif w.startswith("dial"):
        dial(int(w[4]))
    elif w == "sheet":
        label(["c_theirs", "c_ours"], ["승규님 성문 (지금 게임에 있는 것)", "그 돌을 규칙으로 쌓은 성벽 (시험)"], "sheet_compare")
        label(["d0", "d1", "d2"], [n for n, _ in DIAL], "sheet_dial")
