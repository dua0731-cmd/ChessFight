# Sword skins Set1 (King, Queen, Rook, Bishop, Knight): the painted model of a piece, cut from its own concept sheets
# (front, back, side). The shape and the numbers of each piece are in tools/<piece>.py; how it works: SET1_README.md.
# Run: blender -b --python-exit-code 1 --python paint_skin.py -- <King|Queen|Rook|Bishop|Knight> [nosave]
# Out: <Piece>/<piece>_skin_painted.blend and <Piece>/check/{full,blade,hilt,angle}.png, scores on the console.
# The model stands z 0 (pommel foot) .. 1 (blade tip), front -y; its material ends in the nodes OUT_ALB (colour),
# OUT_MET (metallic) and OUT_RGH (roughness) that build_skin.py bakes from. (The Tripo part painting this file did before
# 2026-12-22 is in git, commit 84a6142bc.)
import importlib, os, sys, time
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "tools"))
from sheet import Sheet
import stage
a = sys.argv[sys.argv.index("--") + 1:]; P = a[0]; t = time.time(); m = importlib.import_module(P.lower()); S = Sheet(P, m.CFG); M, cov, K = m.build(S); print("model %.0fs" % (time.time() - t))
stage.paint(P, m, S, M, cov, K, final="nosave" not in a)
