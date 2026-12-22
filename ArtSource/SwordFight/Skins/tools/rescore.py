# Scores of the last renders (work/shots.npz) against the sheets as they were drawn: only the ends and the axis are lined up. The
# numbers paint_skin.py prints compare with the sheets as the model uses them (back sheet shifted by a few pixels onto the front,
# the queen's side rows moved, side grips moved onto the model's cords, a back grip wound the wrong way mirrored).
# "<Blender>/5.2/python/bin/python.exe" -X utf8 tools/rescore.py [Piece ..] [shots=<folder with <Piece>_<f|b|s>.npy>]
import importlib, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheet import Sheet
import score
A = [a for a in sys.argv[1:] if "=" not in a]; F = next((a[6:] for a in sys.argv[1:] if a.startswith("shots=")), None)
for P in A or ("King", "Queen", "Rook", "Bishop", "Knight"):
    m = importlib.import_module(P.lower()); S = Sheet(P, dict(m.CFG, raw=True)); d = None if F else np.load(os.path.join(S.work, "shots.npz")); H = getattr(m, "HOLES", {})
    for k in "FBS":
        q = np.load(os.path.join(F, "%s_%s.npy" % (P, k.lower()))) if F else d[k]; q = q.astype(np.float32) / (255 if q.dtype == np.uint8 else 1)
        print(score.line(P, k.lower(), score.score(S, k.lower(), q[..., :3], q[..., 3], holes=H.get(k, ()))))
