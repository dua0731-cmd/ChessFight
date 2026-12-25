"""Writes the rampart walk for Unity: models (FBX, each with its far copy), pictures, materials and their .meta files.

    python3 export.py <folder of the pickles (prepare.py, devices.py)> [models] [pictures]
    blender --background --factory-startup --python export.py -- pieces.npz models      (nothing but Blender; RR_REPO: where to write)

Models: Assets/Resources/RookRampart/Models/<zone>/<model>.fbx and <zone>/LOD/<model>_LOD1.fbx, zones castle, ground and land (all in the section's
frame) and devices (each in the frame of the grey-box object it hangs on, RookRampartDressing.cs). Slots are named "RR | <material>". Pictures:
Assets/Art/RookRampart/Textures.
A file whose content did not change is left alone, so that git and Unity see only what is new.
"""

import hashlib
import os
import pickle
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "preview")]
sys.dont_write_bytecode = True
import build as B  # noqa: E402
import cliff as CL  # noqa: E402
import colour as C  # noqa: E402
import ground as G  # noqa: E402
import land as LA  # noqa: E402
import light as L  # noqa: E402
import outfit as O  # noqa: E402
import pieces as Q  # noqa: E402
import place as P  # noqa: E402
import soup as S  # noqa: E402
import wood as WD  # noqa: E402
from paths import REPO, asset  # noqa: E402

GAME = "Assets/Resources/RookRampart"
ART = "Assets/Art/RookRampart"
MODEL_META = "ArtSource/Common/ModelImportTemplate.fbx.meta"
COLOUR_META, NORMAL_META = ("Assets/Art/RoyalClockTower/Textures/CT_Stone_%s.png.meta" % n for n in ("Albedo", "Normal"))
MATERIAL = "Assets/Resources/RoyalClockTower/Materials/CT_Stone.mat"
CHUNK = 18.0  # a long wall is drawn in pieces about this long, so that only the near ones are drawn whole
SIZES = {n: 2048 for n in ("wall", "tower", "gate", "siege", "rock", "floor", "rammed", "board light", "board dark")}  # pictures wider than 1024
SHARP = dict(rammed=2048)  # normal pictures that are as wide as the colours, not half as wide: that floor lives by its relief
SHARED = {"rook": "tower", "board dark": "board light"}  # whose normal picture is another's
EDGE = dict(x=(-34.0, 36.0), z=(-0.5, 64.0))  # the picture that says how far the bare earth's edge is (RR_Ground.shader) lies over this
SHADER = ART + "/Shaders/RR_Ground.shader"
WATER, WAVES = "Assets/Art/PawnRushMap/Shaders/PR_Water.shader", "Assets/Art/PawnRushMap/Resources/PR_Water_Normal.png"  # the other maps' water
# the generated pieces with a far copy; the floors have none
FAR = ("wall", "tower", "gate", "rook", "ladder", "siege", "knight", "wheel", "planks", "roof", "rock", "bush")
SMOOTH = dict(roof=0.3, rook=0.22)  # how polished; everything else is dull
DULL = 0.12


# ---------------------------------------------------------------- files with their .meta


def guid(path):
    return hashlib.md5(("chessfight:" + path).encode()).hexdigest()


def known(path):
    """the guid of a file that is not ours"""
    return open(os.path.join(REPO, path + ".meta"), encoding="utf-8").read().split("guid: ")[1].split()[0]


def write(path, data):
    """data: bytes; the file only if it changed"""
    here = os.path.join(REPO, path)
    os.makedirs(os.path.dirname(here), exist_ok=True)
    if os.path.exists(here) and open(here, "rb").read() == data:
        return False
    with open(here, "wb") as f:
        f.write(data)
    return True


def meta(path, template=None, **changes):
    """the .meta beside a file (template: another's, with its own guid), or a folder's"""
    if template is None:
        text = (
            "fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
            % guid(path)
        )
    else:
        lines = open(os.path.join(REPO, template), encoding="utf-8").read().split("\n")
        assert lines[1].startswith("guid: ")
        lines[1] = "guid: " + guid(path)
        text = "\n".join(lines)
        for k, v in changes.items():
            assert (k + ": ") in text, k
            text = "\n".join(line.split(k + ": ")[0] + k + ": " + str(v) if line.strip().startswith(k + ": ") else line for line in text.split("\n"))
    write(path + ".meta", text.encode())


def folders(path):
    """the .meta of every folder of ours above a file"""
    d = os.path.dirname(path)
    while d.startswith((GAME, ART)):
        meta(d)
        d = os.path.dirname(d)


# ---------------------------------------------------------------- models


def mesh(name, parts):
    """one object out of [(material, soup)]: points shared, every corner its own normal and UV. Blender's x east, y north, z up"""
    P_, N_, UV_, M_ = [], [], [], []
    slots = []
    split = []
    for m, s in parts:  # what comes from a far copy has a material of its own, without the normal picture
        k = L.is_far(s) & (m in FAR)
        split += [(m + " far" * f, s.pick(i)) for f, i in enumerate((~k, k)) if i.any()]
    for m, s in split:
        if m not in slots:
            slots.append(m)
        P_.append(s.P)
        N_.append(S.settled(s.P, s.N))
        UV_.append(s.UV - np.array([L.FAR * m.endswith(" far"), 0], np.float32))
        M_.append(np.full(len(s), slots.index(m), np.int32))
    p, n, uv, mi = np.concatenate(P_), np.concatenate(N_), np.concatenate(UV_), np.concatenate(M_)
    turn = lambda v: np.stack([v[..., 0], -v[..., 2], v[..., 1]], -1)  # noqa: E731
    v, idx = np.unique(np.round(turn(p).reshape(-1, 3), 4), axis=0, return_inverse=True)
    t = idx.reshape(-1, 3)
    ok = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])
    _, first = np.unique(np.sort(t, 1), axis=0, return_index=True)  # the same three points twice is one face to Blender
    once = np.zeros(len(t), bool)
    once[first] = True
    k = ok & once
    t, n, uv, mi = t[k], turn(n[k]), uv[k], mi[k]
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(v))
    me.vertices.foreach_set("co", v.astype(np.float32).ravel())
    me.loops.add(3 * len(t))
    me.loops.foreach_set("vertex_index", t.astype(np.int32).ravel())
    me.polygons.add(len(t))
    me.polygons.foreach_set("loop_start", np.arange(0, 3 * len(t), 3, dtype=np.int32))
    me.polygons.foreach_set("material_index", mi)
    me.polygons.foreach_set("use_smooth", np.ones(len(t), bool))
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.astype(np.float32).ravel())
    for m in slots:
        q = "RR | " + m
        me.materials.append(bpy.data.materials.get(q) or bpy.data.materials.new(q))
    me.update(calc_edges=True)
    n = n.reshape(-1, 3)
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    me.normals_split_custom_set(n.astype(np.float32))
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return len(t)


def fbx(path, objects, readable=False):
    """objects: name -> [(material, soup)]; readable: the game's code reads its points (RookRampartChains joins links, CameraShells
    makes the follow camera's walls of the far copies); -> triangles"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    n = sum(mesh(k, v) for k, v in objects.items())
    here = os.path.join(REPO, path)
    os.makedirs(os.path.dirname(here), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=here,
        use_selection=False,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE",
        axis_forward="-Z",
        axis_up="Y",
        bake_anim=False,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="AUTO",
        embed_textures=False,
        colors_type="LINEAR",
    )
    meta(path, MODEL_META, isReadable=int(readable))
    folders(path)
    print("%-62s %8d triangles in %3d objects, %5.1f MB" % (path[len(GAME) + 1 :], n, len(objects), os.path.getsize(here) / 1e6), flush=True)
    return n


def pieces(name, s):
    """a long wall in pieces along x, cut at planes that are the same for the far copy: were every triangle given whole to one piece or the
    other, a near piece beside a far one would leave parts of the stones between them out"""
    base = max((k for t in (B.OUTER, B.MIDDLE, B.INNER) for k in t if name == k or name.startswith(k + " ")), key=len, default=None)
    if base is None:
        return {name: s}
    (p, q) = next(t[base][:2] for t in (B.OUTER, B.MIDDLE, B.INNER) if base in t)
    a, b = sorted((p[0], q[0]))
    n = max(1, int(round((b - a) / CHUNK)))
    if n == 1:
        return {name: s}
    at = a + (b - a) * np.arange(1, n) / n
    out = {}
    for k in range(n):
        c = s if k == 0 else s.cut(0, at[k - 1], 1)
        c = c if k == n - 1 else c.cut(0, at[k], -1)
        if len(c):
            out["%s %d" % (name, k + 1)] = c
    return out


ZONES = (
    ("outer", ("outer", "gate ", "tower 1", "tower 2", "tower 3", "tower 4")),
    ("middle", ("middle", "tower 5", "tower 6", "great")),
    ("way", ("way ",)),  # hung only where a round leads on (RookRampartDressing.LeadOn)
    ("inner", ("",)),
)


def castle(folder, have, total):
    if folder.endswith(".npz"):
        near, far = (B.Castle(have["wall"], have["tower"], have["gate"], light).all() for light in (False, True))
    else:
        near, far = (P.castle(folder, have, light) for light in (False, True))
    near.update(O.statics(have))
    far.update(O.statics(have, True))
    flat, beyond = {}, {}
    left = set(near)
    for zone, starts in ZONES:
        names = [n for n in near if n in left and n.startswith(starts)]
        left -= set(names)
        for light, src in ((False, near), (True, far)):
            objects = {}
            for n in names:
                m, s = src[n]
                if m in ("floor", "rammed", "dark"):
                    if not light:
                        (beyond if zone == "way" else flat)[n] = [(m, s)]
                    continue
                objects.update({k: [(m, q)] for k, q in pieces(n, s).items()})
            total[light] += fbx("%s/Models/castle/%s%s.fbx" % (GAME, "LOD/" if light else "", zone + ("_LOD1" if light else "")), objects, bool(light))
    flat["drill square"] = B.board()
    n = fbx(GAME + "/Models/castle/flat.fbx", flat) + fbx(GAME + "/Models/castle/way_floor.fbx", beyond)
    total[0] += n
    total[1] += n


def devices(have, total):
    near, far = O.devices(have)
    for n in near:
        total[0] += fbx("%s/Models/devices/%s.fbx" % (GAME, n), {n: near[n]}, n == "chain")
        if len(far[n][0][1]) < len(near[n][0][1]):
            total[1] += fbx("%s/Models/devices/LOD/%s_LOD1.fbx" % (GAME, n), {n: far[n]}, True)


def sheet(x, z, y):
    """a net of points (x, z north: growing) at heights y -> soup; its uv are metres (x, z)"""
    X, Z = np.meshgrid(x, z)
    d = 0.05
    n = np.stack([(y(X - d, Z) - y(X + d, Z)) / (2 * d), np.ones_like(X), -(y(X, Z - d) - y(X, Z + d)) / (2 * d)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    p = np.stack([X, y(X, Z), -Z], -1).reshape(-1, 3)
    w = len(x)
    i = (np.arange(len(z) - 1)[:, None] * w + np.arange(w - 1)).ravel()
    t = np.concatenate([np.stack([i, i + 1, i + w + 1], 1), np.stack([i, i + w + 1, i + w], 1)])
    return S.Soup(p[t].astype(np.float32), n.reshape(-1, 3)[t].astype(np.float32), metres(p[t]))


def metres(p):
    """the ground's uv: where a point lies in the section, x and z north"""
    return np.stack([p[..., 0], -p[..., 2]], -1).astype(np.float32)


def lines(*spans):
    """points along a line: (from, to, about how far apart), one after the other"""
    return np.unique(np.round(np.concatenate([np.linspace(a, b, max(int(round((b - a) / d)), 1) + 1) for a, b, d in spans]), 6))


def lawn(edges):
    """the castle's own ground: the meadow before the walls and the lower ward up to the middle wall, with the attackers' bank; the inner bailey; the
    ditch's floor; and round them the turf down to the rock's edge (land.py)"""
    flat = lambda X, Z: np.zeros_like(X)  # noqa: E731
    x0, x1, z0, z1, _ = P.MOUND
    bank = (x0 - 1.0, x1 + 1.0, z0 - 6.0, z1 + 0.5)
    lap = 0.03  # flat sheets run on a finger under their neighbours, so that no crack stands open where only one of them has a point
    b, c, north = LA.FLAT[0] + lap, LA.FLAT[1] - lap, LA.FLAT[2] - 4.0 + lap
    a = -b
    across = lines((bank[0], x0 - 0.7, 0.3), (x0 - 0.7, x0 + 0.7, 0.1), (x0 + 0.7, x1 - 0.7, 0.9), (x1 - 0.7, x1 + 0.7, 0.1), (x1 + 0.7, bank[1], 0.3))
    out = [sheet(across, lines((bank[2], z0 - 5.0, 0.5), (z0 - 5.0, z0, 0.36), (z0, bank[3], 0.8)), P.ground_height)]
    out += [sheet([a, b], [c, bank[2] + lap], flat), sheet([a, bank[0] + lap], [bank[2], bank[3]], flat), sheet([bank[1] - lap, b], [bank[2], bank[3]], flat)]
    # northward up to 5 m inside the middle wall's face, whose foot stands on it
    edge = [(a, 81.0), (-17.4, 74.0), (-17.4, 60.0), (17.4, 60.0), (17.4, 62.0), (b, 76.0)]
    for (xa, za), (xb, zb) in zip(edge, edge[1:]):
        if xb > xa:
            s = sheet([xa, xb], [bank[3] - lap, za], flat)
            if zb != za:
                far = s.P[:, :, 2] < -bank[3] - 0.1
                s.P[:, :, 2] = np.where(far, -(za + (zb - za) * (s.P[:, :, 0] - xa) / (xb - xa)), s.P[:, :, 2])
                s = S.Soup(s.P, s.N, metres(s.P))
            out.append(s)
    high = lambda X, Z: np.full_like(X, B.BAILEY)  # noqa: E731
    # under the gatehouse it begins behind that one's front, whose joints would show it; in the north it runs on into the ridge's clefts
    bailey = [sheet([a, -16.0], [105.0, north], high), sheet([-16.0 - lap, 16.0 + lap], [106.0, north], high), sheet([16.0, b], [105.0, north], high)]
    bailey = B.joined([*bailey, sheet([-48.1, 48.1], [north - lap, 158.0], high)])
    ditch = sheet([a, b], [66.0, 108.0], lambda X, Z: np.full_like(X, B.DITCH + 0.01))
    return {"lawn": [("lawn", B.joined(out))], "inner bailey": [("lawn", bailey)], "ditch floor": [("ditch", ditch)], **LA.ground(edges)}


def land(edges, have):
    """what lies round the castle: the meadows, their edge over the river's rocks, the river (land.py), the rocks and the bushes (cliff.py)"""
    n = fbx(GAME + "/Models/land/meadow.fbx", {**LA.meadow(edges), **LA.river(edges)})
    near, far, away = CL.cliffs(have["rock"], edges)
    n += fbx(GAME + "/Models/land/rocks.fbx", near)
    fbx(GAME + "/Models/land/LOD/rocks_LOD1.fbx", far)
    return n + fbx(GAME + "/Models/land/far_side.fbx", {**away, **CL.bushland(have["bush"], edges)})


# ---------------------------------------------------------------- pictures and materials


def png(path, im, width, template, kind, **changes):
    from io import BytesIO

    from PIL import Image

    i = Image.fromarray(im)
    if i.width > width:
        i = i.resize((width, width * i.height // i.width), Image.LANCZOS)
    f = BytesIO()
    i.save(f, "PNG")
    write(path, f.getvalue())
    meta(path, template, maxTextureSize=max(i.size), **changes)
    folders(path)
    print("%-62s %d x %d, %.1f MB (%s)" % (path[len(ART) + 1 :], *i.size, len(f.getvalue()) / 1e6, kind), flush=True)
    return guid(path)


def material(name, colour=None, normal=None, base=(1, 1, 1), smooth=DULL, mask=None):
    """a URP Lit material: the clock tower's stone with other pictures, no smoothness in the picture's alpha. mask: a picture that tells how smooth every
    spot is (alpha) and how much of the sky it sees (green), instead of smooth"""
    path = "%s/Materials/%s.mat" % (GAME, name)
    out, slot = [], None
    for line in open(asset(MATERIAL), encoding="utf-8").read().split("\n"):
        key = line.strip().split(":")[0]
        if key.startswith("- _") and key.endswith("Map") or key == "- _MainTex" or key == "- _DetailMask":
            slot = key[2:]
        if key == "m_Name" and "CT_Stone" in line:
            line = "  m_Name: " + name
        elif key == "- _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A" or key == "- _NORMALMAP" and not normal:
            continue
        elif key == "- _NORMALMAP" and mask:
            line = "  - _METALLICSPECGLOSSMAP\n  - _NORMALMAP\n  - _OCCLUSIONMAP"
        elif key == "m_ValidKeywords" and not normal:
            line = "  m_ValidKeywords: []"
        elif key == "m_Texture" and slot in ("_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap"):
            g = normal if slot == "_BumpMap" else mask if slot in ("_MetallicGlossMap", "_OcclusionMap") else colour
            line = "        m_Texture: " + ("{fileID: 2800000, guid: %s, type: 3}" % g if g else "{fileID: 0}")
        elif key == "m_Scale":
            line = "        m_Scale: {x: 1, y: 1}"
        elif key == "- _Smoothness":
            line = "    - _Smoothness: %g" % (1 if mask else smooth)
        elif key == "- _SmoothnessTextureChannel":
            line = "    - _SmoothnessTextureChannel: 0"
        elif key in ("- _BaseColor", "- _Color"):
            line = "    %s: {r: %.4f, g: %.4f, b: %.4f, a: 1}" % (key, *base)
        out.append(line)
    write(path, "\n".join(out).encode())
    meta(path, MATERIAL + ".meta")
    folders(path)


def ground(folder):
    """the ground: the two ordered pictures, how far the bare earth's edge is, and the shader's materials"""
    from PIL import Image

    write(SHADER + ".meta", SHADER_META.format(guid(SHADER)).encode())
    folders(SHADER)
    g, looks = {}, {}
    for n in ("grass", "earth"):
        pic = np.asarray(Image.open(os.path.join(folder, n + ".png")).convert("RGB"))
        w, lap = pic.shape[1], 64  # it repeats, so it is made smaller together with its own other side
        big = Image.fromarray(np.pad(pic, ((lap, lap), (lap, lap), (0, 0)), "wrap"))
        k = 1024 / w
        im = np.asarray(big.resize((1024, 1024), Image.LANCZOS, box=(lap, lap, lap + w, lap + w), reducing_gap=None)) if k < 1 else pic
        g[n] = png("%s/Textures/RR_%s_Albedo.png" % (ART, n.capitalize()), im, 1024, COLOUR_META, "colour", aniso=8)
        looks[n] = G.linear(im).reshape(-1, 3).mean(0)
    (x0, x1), (z0, z1) = EDGE["x"], EDGE["z"]
    w, h = 1024, 1024
    X, Z = np.meshgrid(x0 + (np.arange(w) + 0.5) * (x1 - x0) / w, z1 - (np.arange(h) + 0.5) * (z1 - z0) / h)
    im = np.clip((0.5 - P.earth(X, Z) / 3) * 255 + 0.5, 0, 255).astype(np.uint8)
    assert not np.concatenate([im[0], im[-1], im[:, 0], im[:, -1]]).any()  # the lawn goes on beyond it
    plain = dict(sRGBTexture=0, textureCompression=0, textureType=10, singleChannelComponent=1, wrapU=1, wrapV=1)
    e = png(ART + "/Textures/RR_GroundEdge.png", im, w, COLOUR_META, "metres", **plain)
    for name, earth, edge, bare, slow in (("RR_Lawn", "earth", e, 0, P.SLOW), ("RR_Meadow", "earth", None, 0, LA.SLOW), ("RR_Ditch", "ditch", None, 1, P.SLOW)):
        colours = {
            "_EdgeBox": (x0, z0, 1 / (x1 - x0), 1 / (z1 - z0)),
            "_Slow": (*slow, 0, 0),
            "_GrassLook": (P.TALL, *P.SOFT, P.FADE),
            "_GrassSwing": (*P.SWING, 0),
        }
        for slot, n, m in (("_Grass", "grass", "grass"), ("_Earth", "earth", earth)):
            colour, strong, size, _ = P.GROUND[m]
            colours[slot + "Mean"] = (*looks[n], size)
            colours[slot + "Color"] = (*colour, strong)
        shaded(name, guid(SHADER), {"_Grass": g["grass"], "_Earth": g["earth"], "_Edge": edge}, dict(_Bare=bare, _Smoothness=0.05), colours)
    shaded("RR_River", known(WATER), {"_WaveMap": known(WAVES)}, LA.RIVER["floats"], LA.RIVER["colours"])


def shaded(name, shader, pictures, floats, colours):
    """a material of a shader (its guid) that is not URP's"""
    path = "%s/Materials/%s.mat" % (GAME, name)
    tex = "    - %s:\n        m_Texture: %s\n        m_Scale: {x: 1, y: 1}\n        m_Offset: {x: 0, y: 0}\n"
    text = MATERIAL_HEAD % (name, shader)
    text += "".join(tex % (k, "{fileID: 2800000, guid: %s, type: 3}" % v if v else "{fileID: 0}") for k, v in sorted(pictures.items()))
    text += "    m_Ints: []\n    m_Floats:\n" + "".join("    - %s: %g\n" % i for i in sorted(floats.items()))
    text += "    m_Colors:\n" + "".join("    - %s: {r: %.6g, g: %.6g, b: %.6g, a: %.6g}\n" % (k, *v) for k, v in sorted(colours.items()))
    write(path, (text + "  m_BuildTextureStacks: []\n  m_AllowLocking: 1\n").encode())
    meta(path, MATERIAL + ".meta")
    folders(path)


SHADER_META = """fileFormatVersion: 2
guid: {}
ShaderImporter:
  externalObjects: {{}}
  defaultTextures: []
  nonModifiableTextures: []
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
MATERIAL_HEAD = """%%YAML 1.1
%%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: %s
  m_Shader: {fileID: 4800000, guid: %s, type: 3}
  m_Parent: {fileID: 0}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {}
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
"""


def asset_name(slot):
    return "RR_" + "".join(w.capitalize() for w in slot.split())


def pictures(folder, have):
    for slot, (im, normal) in P.pictures(have, folder).items():
        n = asset_name(slot)
        size = SIZES.get(slot, 1024)
        more = dict(aniso=8) if slot in ("timber", "rammed") else {}  # looked at along their length
        g = png("%s/Textures/%s_Albedo.png" % (ART, n), im, WD.SIZES.get(slot, size), COLOUR_META, "colour", **more)
        k = None
        if slot in SHARED:
            k = guid("%s/Textures/%s_Normal.png" % (ART, asset_name(SHARED[slot])))
        elif normal is not None:
            k = png("%s/Textures/%s_Normal.png" % (ART, n), normal, SHARP.get(slot, max(512, size // 2)), NORMAL_META, "normals", **more)
        mask = None
        if slot == "rammed":
            im = pickle.load(open(os.path.join(folder, "rammed.pkl"), "rb"))[2]
            mask = png("%s/Textures/%s_Mask.png" % (ART, n), im, 1024, COLOUR_META, "sky and smoothness", sRGBTexture=0, **more)
        material(n, g, k, smooth=SMOOTH.get(slot, DULL), mask=mask)
        if slot in FAR:
            material(n + "Far", g, smooth=SMOOTH.get(slot, DULL))
    ground(folder)
    dark = G.srgb8(C.of(C.STONE)[None, None] * 0.35)[0, 0] / 255
    material("RR_Dark", base=tuple(dark), smooth=0.0)


if __name__ == "__main__":
    folder, *what = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else sys.argv[1:]
    if folder.endswith(".npz"):
        have, what = Q.unpack(folder), ["models"]
    else:
        have = {n: pickle.load(open(os.path.join(folder, n + ".pkl"), "rb")) for n in Q.NAMES}
    if not what or "pictures" in what:
        pictures(folder, have)
    if not what or "models" in what:
        total = [0, 0]
        castle(folder, have, total)
        devices(have, total)
        edges = LA.Edges()
        print("one of every model, near and far: {:,} and {:,} triangles".format(*total))
        print("the ground and the land: {:,} triangles".format(fbx(GAME + "/Models/ground/ground.fbx", lawn(edges)) + land(edges, have)))
