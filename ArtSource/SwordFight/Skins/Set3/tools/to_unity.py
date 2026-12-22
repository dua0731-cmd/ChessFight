# Sword skins Set3: put the game models (<Piece>/Export) into Assets/Art/SwordFightSkins with their import settings and
# material. A .meta or .mat already there is kept (its GUID, and whatever was set in Unity).
#   blender -b --python-exit-code 1 --python tools/to_unity.py -- [Piece ...]
# Two things are made for the game here, the baked files stay as the painted model is:
# - silver(): half a metal and less polished. A full mirror showed the arena's dark horizon and the silver went nearly
#   black from the player's camera; half of it now is the silver's own light grey, lit like everything else.
# - PINCH: the king's and the bishop's grips are thicker than the piece's mitten (about 0.1 m), which vanished inside
#   them: thinner just where the hand covers it.
# The settings follow the 12-17 hookup of Set1 / Set2 (../Set2/unity_1217.patch): normal map type for _Normal, linear for
# _MetalSmooth; here every map is high quality (BC7, the shell's soft colours band in BC1), trilinear, aniso 4.
import bpy, os, re, shutil, sys, uuid
import numpy as np
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.abspath(os.path.join(HERE, *[".."] * 4)); DST = os.path.join(ROOT, "Assets", "Art", "SwordFightSkins"); os.makedirs(DST, exist_ok=True)
patch = open(os.path.join(HERE, "..", "Set2", "unity_1217.patch"), encoding="utf-8", newline="").read().replace("\r\n", "\n")
def sample(name):
    """one file added by the patch, as text"""
    body = patch.split(f"diff --git a/Assets/Art/{name} b/Assets/Art/{name}\n", 1)[1].split("\ndiff --git ", 1)[0]
    return "\n".join(l[1:] for l in body.split("\n@@ ", 1)[1].split("\n")[1:] if l.startswith("+")) + "\n"
def new(path, text):
    if not os.path.exists(path): open(path, "w", encoding="utf-8", newline="\n").write(text); print("  +", os.path.relpath(path, ROOT))
def guid(text, g): return re.sub(r"guid: \w{32}", "guid: " + g, text, count=1)
def of(path): return re.search(r"guid: (\w{32})", open(path, encoding="utf-8").read()).group(1)
REF = "SwordFightSkins/KingSkin_WhiteLion"
PINCH = {"King": .70, "Bishop": .85}
HAND = {"King": -0.2904 + .095, "Bishop": -0.1429 + .095}       # the hand's height on the model (build_skin3.py DEFAULT)
def load(path): im = bpy.data.images.load(path, check_existing=False); im.colorspace_settings.name = "Non-Color"; a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a); return im, a.reshape(im.size[1], im.size[0], 4)
def step(x, a, b): x = np.clip((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x)
def silver(ex, name):
    """_MetalSmooth for the game: what is bright metal (not the lacquer, a nearly black one)"""
    im, ms = load(os.path.join(ex, name + "_MetalSmooth.png")); _, al = load(os.path.join(ex, name + "_Albedo.png"))
    w = step((al[..., :3] ** 2.2).max(-1), .03, .14) * ms[..., 0]; ms[..., :3] *= (1 - .5 * w)[..., None]
    ms[..., 3] = ms[..., 3] * (1 - w) + np.minimum(ms[..., 3], .60) * w
    out = bpy.data.images.new("ms", im.size[0], im.size[1], alpha=True); out.colorspace_settings.name = "Non-Color"; out.pixels.foreach_set(ms.ravel()); out.filepath_raw = os.path.join(DST, name + "_MetalSmooth.png"); out.file_format = 'PNG'; out.save()
def model(piece, name):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, piece, piece.lower() + "_skin3_game.blend")); o = bpy.data.objects[name]
    if piece in PINCH:
        co = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("co", co); co = co.reshape(-1, 3); h = co[:, 2] - HAND[piece]
        k = np.where(h > 0, 1 - step(h, .055, .095), 1 - step(-h, .015, .045)); co[:, :2] *= (1 - (1 - PINCH[piece]) * k)[:, None]; o.data.vertices.foreach_set("co", co.ravel()); o.data.update()
    for x in bpy.data.objects: x.select_set(x == o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(DST, name + ".fbx"), use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE', path_mode='STRIP',
                             bake_anim=False, bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL')
new(DST + ".meta", guid(sample("SwordFightSkins.meta"), uuid.uuid4().hex))
for piece in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) or ["King", "Queen", "Rook", "Bishop", "Knight"]:
    ex = os.path.join(HERE, piece, "Export"); name = next(f[:-4] for f in os.listdir(ex) if f.endswith(".fbx")); print(name)
    for tail in (".fbx", "_Albedo.png", "_MetalSmooth.png", "_Normal.png"):
        if tail == ".fbx": model(piece, name)
        elif tail == "_MetalSmooth.png": silver(ex, name)
        else: shutil.copyfile(os.path.join(ex, name + tail), os.path.join(DST, name + tail))
        m = guid(sample(REF + tail + ".meta"), uuid.uuid4().hex)
        if tail != ".fbx":
            m = re.sub(r"textureCompression: \d", "textureCompression: 2", m); m = re.sub(r"filterMode: \d", "filterMode: 2", m); m = re.sub(r"aniso: \d", "aniso: 4", m)
        new(os.path.join(DST, name + tail + ".meta"), m)
    mat = sample(REF + ".mat").replace("KingSkin_WhiteLion", name)
    for tail in ("_Albedo.png", "_MetalSmooth.png", "_Normal.png"):
        mat = mat.replace(of_ref := re.search(r"guid: (\w{32})", sample(REF + tail + ".meta")).group(1), of(os.path.join(DST, name + tail + ".meta"))); assert of_ref not in mat
    new(os.path.join(DST, name + ".mat"), mat); new(os.path.join(DST, name + ".mat.meta"), guid(sample(REF + ".mat.meta"), uuid.uuid4().hex))
