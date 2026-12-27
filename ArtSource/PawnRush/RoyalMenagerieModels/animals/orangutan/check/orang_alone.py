"""One orangutan by itself, every clip as it is solved: what Unity's P35c and the eye would find in it, before it is baked.

    python orang_alone.py [moves.npz] [--only=Up1,Down1] [--share=.93]

  fast    fingertips, hands and elbows against what P35c lets through (share: of that; Unity adds a little between two moves)
  ends    how fast an elbow still goes as a move begins or ends: there every move stands still in one pose
  hands   its two hands in each other (orang_over's gauge), for how long
  tell    Up, Down and Flat are one and the same till TELL: nobody can see which way they go before they are lifted

moves.npz: rm_bake_orangutan_moves.py's (default: the last one it made, %TEMP%/ChessFight_RM_anim/orangutan_moves.npz). A few seconds.
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import orang_over as V                                              # (reads the same moves.npz from the command line)
from rm_orang_moves import TELL

OPT = dict(a[2:].partition("=")[::2] for a in sys.argv[1:] if a.startswith("--"))
SHARE = float(OPT.get("share", .93))
D, i = V.D, V.idx
FPS = float(D["fps"])
TIPS = [b for b in i if b[:-2] in ("thumb_03", "index_03", "middle_03", "ring_03")]
FASTEST = {"finger": (30.0, TIPS), "hand": (16.0, ["hand_l", "hand_r"]), "elbow": (14.0, ["lowerarm_l", "lowerarm_r"])}      # P35c's, m/s
ENDS, HANDS, SAME = 1.5, .31, .30                                   # m/s; m (orang_over's); m (the three ways' own paths, of an ape 3.5 m tall)


def stretches(on, near=2):
    k = np.nonzero(on)[0]
    return np.split(k, np.nonzero(np.diff(k) > near)[0] + 1) if len(k) else []


def main():
    names = sorted({k.split("/")[0] for k in D if "/" in k})
    names = [n for n in names if "only" not in OPT or n in OPT["only"].split(",")]
    bad = 0
    for n in names:
        G, p, say = D[n + "/G"], D[n + "/p"], []
        for what, (most, bones) in FASTEST.items():
            for b in bones:
                v = np.linalg.norm(np.diff(p[:, i[b]], axis=0), axis=1) * FPS
                say += ["%s %.1f m/s @%.2f-%.2f" % (b, v[g].max(), g[0] / FPS, g[-1] / FPS) for g in stretches(v > most * SHARE)]
                if what == "elbow" and max(v[0], v[-1]) > ENDS:
                    say.append("%s still at %.1f / %.1f m/s at its ends" % (b, v[0], v[-1]))
        deep = V.in_each_other(G, p)
        say += ["hands %.2f m in each other @%.2f-%.2f" % (deep[g].max(), g[0] / FPS, g[-1] / FPS) for g in stretches(deep > HANDS)]
        bad += bool(say)
        print("%-9s %s" % (n, " ; ".join(say) if say else "ok"))
    for h in "10":
        if any(m + h not in names for m in ("Up", "Down", "Flat")):
            continue
        k = int(1.25 * FPS) + 1                                     # (lifted straight up till then: RoyalMenagerieTimes)
        far = [np.linalg.norm(D["Up" + h + "/p"][:k] - D[m + h + "/p"][:k], axis=2) for m in ("Down", "Flat")]
        most = max(f.max() for f in far)
        first = min(int(np.argmax(f.max(1) > SAME)) if (f.max(1) > SAME).any() else k for f in far)
        bad += most > SAME
        print("tell %s: Up, Down and Flat at most %.3f m apart till 1.25 s%s (told apart from %.2f s on by the script)" % (
            h, most, "" if most <= SAME else ", over %.2f m from %.2f s" % (SAME, first / FPS), TELL))
    print("ALL PASS" if not bad else "%d to look at" % bad)
    return bad


if __name__ == "__main__":
    sys.exit(1 if main() else 0)
