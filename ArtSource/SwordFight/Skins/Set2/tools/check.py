# Sword skins Set2: puts finished models in their place and lays their pictures beside the sheets (no Blender).
#   python tools/check.py pictures <shots dir> [Pieces]     <Piece>/check/{full,blade,hilt,angle}.png + overview_set2.png, overview_angle.png
#   python tools/check.py accept [Pieces]                   work/painted.blend -> <Piece>/<piece>_skin2_painted.blend
# The pictures of the model are brought back to the sheet's rows (sheetlib.unhand), as in tools/score.py.
import sys, os, shutil
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheetlib import *
import score
HILT = {"King": .53, "Queen": .48, "Rook": .62, "Bishop": .54, "Knight": .40}

def pair(D, P, v, z0, z1, H): S = score.sheet(P, v); return [score.crop(S, S.px, z0, z1, H), score.crop(S, score.white(score.shot(D, P, v)), z0, z1, H)]
def oblique(D, P, v, H, z0=-.02, z1=1.02):
    p = load(os.path.join(D, f"{P}_{v}.png"), alpha=True); h = p.shape[0]; al = p[..., 3] > .02; w = score.white(p); r = np.nonzero(al.any(1))[0]; a, b = max(r.min() - 10, 0), min(r.max() + 11, h); n = b - a; w, al = w[a:b], al[a:b]; c = np.nonzero(al.any(0))[0]; w = w[:, max(c.min() - 10, 0):c.max() + 11]; return resize(w, round(w.shape[1] * H / n), H)
if __name__ == "__main__":
    if sys.argv[1] == "accept":
        for P in sys.argv[2:] or PIECES: a, b = os.path.join(HERE, P, "work", "painted.blend"), os.path.join(HERE, P, f"{P.lower()}_skin2_painted.blend"); shutil.copyfile(a, b); print("ACCEPT", b, os.path.getsize(b) // 2 ** 20, "MB")
    else:
        D = sys.argv[2]; Ps = sys.argv[3:] or PIECES
        for P in Ps:
            o = os.path.join(HERE, P, "check"); os.makedirs(o, exist_ok=True); j = lambda n: os.path.join(o, n); t = HILT[P]
            save(j("full.png"), score.row(sum((pair(D, P, v, -.01, 1.01, 1200) for v in VIEWS), [])))
            save(j("blade.png"), score.row(sum((pair(D, P, v, t - .04, 1.01, 1300) for v in ("front", "side")), [])))
            save(j("hilt.png"), score.row(sum((pair(D, P, v, -.01, t, 1000) for v in VIEWS), [])))
            save(j("angle.png"), score.row([oblique(D, P, v, 1300) for v in ("q", "q2", "low")])); print("CHECK", P)
        if len(Ps) == 5:
            save(os.path.join(HERE, "overview_set2.png"), score.row(sum((pair(D, P, "front", -.01, 1.01, 1000) for P in PIECES), []), 14)); save(os.path.join(HERE, "overview_angle.png"), score.row([oblique(D, P, v, 1000) for P in PIECES for v in ("q", "low")], 14)); print("OVERVIEW")
