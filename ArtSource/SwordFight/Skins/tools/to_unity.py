# Sword skins Set1: put the game models (<Piece>/Export) into Assets/Art/SwordFightSkins with their
# import settings and material. A .meta or .mat already there is kept (its GUID, and whatever was set in Unity).
#   blender -b --python-exit-code 1 --python tools/to_unity.py -- [Piece ...]        (any Python will do: python tools/to_unity.py -- King)
# The way of Set3/tools/to_unity.py; the metal toned down for the game is already in the baked files here (gamecolor.py).
# No grip had to be made thinner (Set3's PINCH): as wide as they are drawn in the game (model x the piece's sword size) they
# are 0.075 king, 0.071 queen, 0.082 rook, 0.067 bishop, 0.062 knight, the piece's mitten about 0.1 m.
# The settings and the material are those of the Set3 skins already there (only read), with new GUIDs.
import os, re, shutil, sys, uuid
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.abspath(os.path.join(HERE, *[".."] * 3)); DST = os.path.join(ROOT, "Assets", "Art", "SwordFightSkins"); REF = "KingSkin_SunMoonPeaks"
NAME = {"King": "KingSkin_JadeSeal", "Queen": "QueenSkin_Constellation", "Rook": "RookSkin_FrostCitadel",
        "Bishop": "BishopSkin_StainedGlass", "Knight": "KnightSkin_ForkedLightning"}
def sample(tail): return open(os.path.join(DST, REF + tail), encoding="utf-8", newline="").read().replace("\r\n", "\n")
def new(path, text):
    if not os.path.exists(path): open(path, "w", encoding="utf-8", newline="\n").write(text); print("  +", os.path.relpath(path, ROOT))
def fresh(text): return re.sub(r"guid: \w{32}", "guid: " + uuid.uuid4().hex, text, count=1)
def of(text): return re.search(r"guid: (\w{32})", text).group(1)
for piece in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) or list(NAME):
    ex = os.path.join(HERE, piece, "Export"); name = NAME[piece]; print(name); mat = sample(".mat").replace(REF, name)
    for tail in (".fbx", "_Albedo.png", "_MetalSmooth.png", "_Normal.png"): shutil.copyfile(os.path.join(ex, name + tail), os.path.join(DST, name + tail))
    for tail in (".fbx", "_Albedo.png", "_MetalSmooth.png", "_Normal.png"):
        meta = os.path.join(DST, name + tail + ".meta"); new(meta, fresh(sample(tail + ".meta")))
        if tail != ".fbx": was, now = of(sample(tail + ".meta")), of(open(meta, encoding="utf-8").read()); assert was in mat; mat = mat.replace(was, now)
    new(os.path.join(DST, name + ".mat"), mat); new(os.path.join(DST, name + ".mat.meta"), fresh(sample(".mat.meta")))
