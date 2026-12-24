"""The new wing's joints on the old rig (carved_gen with other numbers): for pose.py."""
import sys
sys.path.insert(0, '/tmp/w3'); sys.path.insert(0, '/home/user/ChessFight/ArtSource/Tutorial/EagleR1151/Carved')
import work, numpy as np
import carved_gen as G
import wing as W, boards as B, feathers as FE, page as PG
from shapes import V

def M(X, Y, Z=0.0): return W.place(np.array([X, Y, Z], float))
G.SHOULDER, G.ELBOW, G.WRIST, G.HANDEND = M(215, 790), M(610, 745), M(985, 710), M(1240, 665)
NAMES = ["P5", "P4", "P3", "P2", "P1", "S1", "S2", "T1"]
ON = ["Hand_L", "Hand_L", "Hand_L", "Forearm_L", "Forearm_L", "Forearm_L", "Humerus_L", "Humerus_L"]
# each line: how far along the arm's turning plane it lies, how much of the arm's sweep there it takes
ALONG = [1.0, 1.0, .92, .52, .22, .06, 0.0, 0.0]
SHARE = [1.0, .95, .80, .62, .44, .28, .13, 0.0]      # where its sweep lies between the body's line (INNER of the upper arm's) and the hand's
INNER = .58
COV = {"C1": ("Humerus_L", 0.0, .02), "C2": ("Humerus_L", .10, .12), "C3": ("Humerus_L", .25, .28), "C4": ("Forearm_L", .45, .46), "C5": ("Forearm_L", .70, .64), "C6": ("Hand_L", .90, .84)}
G.mid_z = lambda x: W.ZW
def over():
    m = FE.poly(PG.ARM_HEM + [(1262, 633), (1262, 560), (60, 560), (60, 838), (118, 838)])
    for k, (a, o) in PG.COVERTS.items(): m = m | FE.poly(o)
    return m
_over = over()
def seen(i):
    """How long a closed feather shows (points from its tip to where it goes under)."""
    (t, deg) = W.CLOSED[i]; fr = B.Frame(t, deg); a = np.arange(0, 900.0); p = fr.page(-a, 0 * a).round().astype(int)
    if i == 0: return 690.0
    return float(np.argmax(_over[np.clip(p[:, 1], 0, 2047), np.clip(p[:, 0], 0, 2047)]))
SEEN = [seen(i) for i in range(9)]
ARM = FE.poly(PG.ARM_HEM + [(1262, 633), (1262, 560), (60, 560), (60, 838), (118, 838)])
DEEP = 38.        # a covert's joint this far from its hidden end
def cov_at(k):
    deg, o = PG.COVERTS[k]; o = np.array(o, float); f0 = B.Frame((0, 0), deg); a, b = f0.local(o); return f0.page(np.array(a.min() + DEEP), np.array((b.min() + b.max()) / 2))
CAT = {k: cov_at(k) for k in PG.COVERTS}
PIVOT = [np.array([1195., 690.])] + [B.Frame(W.CLOSED[i][0], W.CLOSED[i][1]).page(np.array(-SEEN[i] - (62. if i == 7 else 95.)), np.array(0.)) for i in range(1, 8)]
def lines():
    out = []
    for i, n in enumerate(NAMES):
        (t, deg) = W.CLOSED[i]; p = M(*PIVOT[i]); r = M(*B.Frame(t, deg).page(np.array(-SEEN[i] - 30), np.array(0.)))
        out.append((n, ON[i], (p[0], p[1]), deg, (r[0], r[1]), (SEEN[i] + 30) * W.S))
    return tuple(out)
G.LINES = lines()
_all = G.bones
def bones():
    b = _all(); m = np.array([-1., 1, 1])
    for k, (par, al, sw) in COV.items():
        h = M(*CAT[k]); t = h + G.plane_dir(PG.COVERTS[k][0]) * .2; b[k + "_L"] = (h, t, par); b[k + "_R"] = (h * m, t * m, par[:-1] + "R")
    return b
G.bones = G.all_bones = bones
