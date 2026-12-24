"""Writes the rampart walk for Unity: models (FBX, each with its far copy), pictures, materials and their .meta files.

    python3 export.py <folder of the pickles (prepare.py, devices.py)> [models] [pictures]
    blender --background --factory-startup --python export.py -- pieces.npz models      (nothing but Blender; RR_REPO: where to write)

Models: Assets/Resources/RookRampart/Models/<zone>/<model>.fbx and <zone>/LOD/<model>_LOD1.fbx, zones castle (the section's frame), devices (each in the
frame of the grey-box object it hangs on, RookRampartDressing.cs) and ground. Slots are named "RR | <material>". Pictures: Assets/Art/RookRampart/Textures.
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
import colour as C  # noqa: E402
import ground as G  # noqa: E402
import light as L  # noqa: E402
import outfit as O  # noqa: E402
import pieces as Q  # noqa: E402
import place as P  # noqa: E402
import soup as S  # noqa: E402
from paths import REPO, asset  # noqa: E402

GAME = "Assets/Resources/RookRampart"
ART = "Assets/Art/RookRampart"
MODEL_META = "ArtSource/Common/ModelImportTemplate.fbx.meta"
COLOUR_META, NORMAL_META = ("Assets/Art/RoyalClockTower/Textures/CT_Stone_%s.png.meta" % n for n in ("Albedo", "Normal"))
MATERIAL = "Assets/Resources/RoyalClockTower/Materials/CT_Stone.mat"
CHUNK = 18.0  # a long wall is drawn in pieces about this long, so that only the near ones are drawn whole
SIZES = dict(wall=2048, tower=2048, gate=2048, siege=2048)  # pictures wider than 1024
LAWN = dict(x=(-69.0, 69.0), z=(-18.0, 60.0))  # the lawn's picture lies over this, 138 x 78 m
FAR = ("wall", "tower", "gate", "rook", "ladder", "siege", "knight", "wheel", "planks", "roof")  # the generated pieces; the floors' pictures repeat as well
SMOOTH = dict(roof=0.3, rook=0.22)  # how polished; everything else is dull
DULL = 0.12


# ---------------------------------------------------------------- files with their .meta


def guid(path):
    return hashlib.md5(("chessfight:" + path).encode()).hexdigest()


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


def fbx(path, objects):
    """objects: name -> [(material, soup)]; -> triangles"""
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
    meta(path, MODEL_META, isReadable=0)
    folders(path)
    print("%-62s %8d triangles in %3d objects, %5.1f MB" % (path[len(GAME) + 1 :], n, len(objects), os.path.getsize(here) / 1e6), flush=True)
    return n


def pieces(name, s):
    """a long wall in pieces along x; the same cuts for the far copy"""
    base = max((k for t in (B.OUTER, B.MIDDLE, B.INNER) for k in t if name == k or name.startswith(k + " ")), key=len, default=None)
    if base is None:
        return {name: s}
    (p, q) = next(t[base][:2] for t in (B.OUTER, B.MIDDLE, B.INNER) if base in t)
    a, b = sorted((p[0], q[0]))
    n = max(1, int(round((b - a) / CHUNK)))
    if n == 1:
        return {name: s}
    i = np.clip(((s.P.mean(1)[:, 0] - a) / (b - a) * n).astype(int), 0, n - 1)
    return {"%s %d" % (name, k + 1): s.pick(i == k) for k in range(n) if (i == k).any()}


ZONES = (("outer", ("outer", "gate ", "tower 1", "tower 2", "tower 3", "tower 4")), ("middle", ("middle", "tower 5", "tower 6", "great")), ("inner", ("",)))


def castle(folder, have, total):
    if folder.endswith(".npz"):
        near, far = (B.Castle(have["wall"], have["tower"], have["gate"], light).all() for light in (False, True))
    else:
        near, far = (P.castle(folder, have, light) for light in (False, True))
    near.update(O.statics(have))
    far.update(O.statics(have, True))
    flat = {}
    left = set(near)
    for zone, starts in ZONES:
        names = [n for n in near if n in left and n.startswith(starts)]
        left -= set(names)
        for light, src in ((False, near), (True, far)):
            objects = {}
            for n in names:
                m, s = src[n]
                if m in ("slabs", "dark"):
                    if not light:
                        flat[n] = [(m, s)]
                    continue
                objects.update({k: [(m, q)] for k, q in pieces(n, s).items()})
            total[light] += fbx("%s/Models/castle/%s%s.fbx" % (GAME, "LOD/" if light else "", zone + ("_LOD1" if light else "")), objects)
    flat["drill square"] = B.board()
    n = fbx(GAME + "/Models/castle/flat.fbx", flat)
    total[0] += n
    total[1] += n


def devices(have, total):
    near, far = O.devices(have)
    for n in near:
        total[0] += fbx("%s/Models/devices/%s.fbx" % (GAME, n), {n: near[n]})
        if len(far[n][0][1]) < len(near[n][0][1]):
            total[1] += fbx("%s/Models/devices/LOD/%s_LOD1.fbx" % (GAME, n), {n: far[n]})


def sheet(x, z, y, box):
    """a net of points (x, z north: growing) at heights y -> soup; its picture lies over box"""
    X, Z = np.meshgrid(x, z)
    d = 0.05
    n = np.stack([(y(X - d, Z) - y(X + d, Z)) / (2 * d), np.ones_like(X), -(y(X, Z - d) - y(X, Z + d)) / (2 * d)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    p = np.stack([X, y(X, Z), -Z], -1).reshape(-1, 3)
    (x0, x1), (z0, z1) = box["x"], box["z"]
    uv = np.stack([(X - x0) / (x1 - x0), (Z - z0) / (z1 - z0)], -1).reshape(-1, 2)
    w = len(x)
    i = (np.arange(len(z) - 1)[:, None] * w + np.arange(w - 1)).ravel()
    t = np.concatenate([np.stack([i, i + 1, i + w + 1], 1), np.stack([i, i + w + 1, i + w], 1)])
    return S.Soup(p[t].astype(np.float32), n.reshape(-1, 3)[t].astype(np.float32), uv[t].astype(np.float32))


def lawn():
    """the meadow before the walls and the lower ward up to the middle wall, with the attackers' bank; the inner bailey (the same picture again); the
    ditch's floor"""
    flat = lambda X, Z: np.zeros_like(X)  # noqa: E731
    x0, x1, z0, z1, _ = P.MOUND
    bank = (x0 - 1.0, x1 + 1.0, z0 - 6.0, z1 + 0.5)
    fine = lambda a, b, d: np.linspace(a, b, int(round((b - a) / d)) + 1)  # noqa: E731
    (a, b), (c, _) = LAWN["x"], LAWN["z"]
    out = [sheet(fine(*bank[:2], 0.35), fine(*bank[2:], 0.35), P.ground_height, LAWN)]
    out += [sheet([a, b], [c, bank[2]], flat, LAWN), sheet([a, bank[0]], [bank[2], bank[3]], flat, LAWN), sheet([bank[1], b], [bank[2], bank[3]], flat, LAWN)]
    # northward up to 5 m inside the middle wall's face, whose foot stands on it
    edge = [(-69.0, 81.0), (-17.4, 74.0), (-17.4, 60.0), (17.4, 60.0), (17.4, 62.0), (69.0, 76.0)]
    for (xa, za), (xb, zb) in zip(edge, edge[1:]):
        if xb > xa:
            s = sheet([xa, xb], [bank[3], za], flat, LAWN)
            if zb != za:
                s = s.moved(
                    lambda p: np.stack([p[:, 0], p[:, 1], np.where(p[:, 2] < -bank[3] - 0.1, -(za + (zb - za) * (p[:, 0] - xa) / (xb - xa)), p[:, 2])], 1)
                )  # noqa: B023
                s.N[:] = (0, 1, 0)
                s.UV = np.stack([(s.P[:, :, 0] - a) / (b - a), (-s.P[:, :, 2] - c) / (LAWN["z"][1] - c)], -1).astype(np.float32)
            out.append(s)
    high = lambda X, Z: np.full_like(X, B.BAILEY)  # noqa: E731
    bailey = sheet([a, b], [105.0, 153.0], high, dict(x=(a, b), z=(105.0 - 33.0, 105.0 + 45.0)))
    ditch = sheet([a, b], [66.0, 108.0], lambda X, Z: np.full_like(X, B.DITCH + 0.01), dict(x=(a, b), z=(66.0, 108.0)))
    made = {"lawn": [("lawn", B.joined(out))], "inner bailey": [("lawn", bailey)], "ditch floor": [("ditch", ditch)]}
    for i, (x, z, r, _, foot) in enumerate(B.TOWERS):
        if abs(x) + r > b:  # it stands over the edge
            low = z > bank[3] + 40
            top, side = apron(x, z, r + 2.1, B.DITCH + 0.01 if low else 0.0, b, LAWN if not low else dict(x=(a, b), z=(66.0, 108.0)))
            made["apron %d" % (i + 1)] = [("ditch" if low else "lawn", top), ("ditch", side)]
    return made


def apron(x, z, r, y, edge, box, deep=10.0, n=24):
    """the ground under a tower that stands over the grey box's edge: a piece of a disc out of the edge, and its side of rock going down and in. No
    collider: whoever stands outside the castle there falls as before"""
    side = np.sign(x)
    a = np.linspace(-1, 1, n + 1) * np.arccos((edge - abs(x)) / r)
    rim = np.stack([side * (abs(x) + r * np.cos(a)), np.full(n + 1, y), -(z + r * np.sin(a))], 1)
    foot = np.array([x, 0, -z]) + (rim - np.array([x, y, -z])) * np.array([0.7, 1, 0.7]) + np.array([0, y - deep, 0])
    mid = np.broadcast_to(np.array([side * edge, y, -z]), (n, 3))
    (x0, x1), (z0, z1) = box["x"], box["z"]
    top = np.stack([mid, rim[:-1], rim[1:]], 1)
    uv = np.stack([(top[:, :, 0] - x0) / (x1 - x0), (-top[:, :, 2] - z0) / (z1 - z0)], -1)
    up = np.broadcast_to(np.array([0, 1.0, 0]), top.shape)
    wall = np.concatenate([np.stack([rim[:-1], foot[:-1], foot[1:]], 1), np.stack([rim[:-1], foot[1:], rim[1:]], 1)])
    out = np.stack([side * np.cos(a), np.full(n + 1, -0.3), -np.sin(a)], 1)
    wn = np.concatenate([np.stack([out[:-1], out[:-1], out[1:]], 1), np.stack([out[:-1], out[1:], out[1:]], 1)])
    s, h = a * r / 138.0, np.array([0.0, deep / 42.0])
    wu = np.concatenate(
        [
            np.stack([np.stack([s[:-1], 0 * s[:-1] + h[0]], 1), np.stack([s[:-1], 0 * s[:-1] + h[1]], 1), np.stack([s[1:], 0 * s[1:] + h[1]], 1)], 1),
            np.stack([np.stack([s[:-1], 0 * s[:-1] + h[0]], 1), np.stack([s[1:], 0 * s[1:] + h[1]], 1), np.stack([s[1:], 0 * s[1:] + h[0]], 1)], 1),
        ]
    )
    made = []
    for p, n_, t in ((top, up, uv), (wall, wn, wu)):
        g = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        k = (g * n_.mean(1)).sum(1) < 0  # every triangle faces out
        p, n_, t = p.copy(), n_.copy(), t.copy()
        p[k], n_[k], t[k] = p[k][:, ::-1], n_[k][:, ::-1], t[k][:, ::-1]
        made.append(S.Soup(p.astype(np.float32), n_.astype(np.float32), t.astype(np.float32)))
    return made


# ---------------------------------------------------------------- pictures and materials


def png(path, im, width, template, kind):
    from io import BytesIO

    from PIL import Image

    i = Image.fromarray(im)
    if i.width > width:
        i = i.resize((width, width * i.height // i.width), Image.LANCZOS)
    f = BytesIO()
    i.save(f, "PNG")
    write(path, f.getvalue())
    meta(path, template, maxTextureSize=max(i.size))
    folders(path)
    print("%-62s %d x %d, %.1f MB (%s)" % (path[len(ART) + 1 :], *i.size, len(f.getvalue()) / 1e6, kind), flush=True)
    return guid(path)


def material(name, colour=None, normal=None, base=(1, 1, 1), smooth=DULL):
    """a URP Lit material: the clock tower's stone with other pictures, no smoothness in the picture's alpha"""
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
        elif key == "m_ValidKeywords" and not normal:
            line = "  m_ValidKeywords: []"
        elif key == "m_Texture" and slot in ("_BaseMap", "_MainTex", "_BumpMap"):
            g = normal if slot == "_BumpMap" else colour
            line = "        m_Texture: " + ("{fileID: 2800000, guid: %s, type: 3}" % g if g else "{fileID: 0}")
        elif key == "m_Scale":
            line = "        m_Scale: {x: 1, y: 1}"
        elif key == "- _Smoothness":
            line = "    - _Smoothness: %g" % smooth
        elif key == "- _SmoothnessTextureChannel":
            line = "    - _SmoothnessTextureChannel: 0"
        elif key in ("- _BaseColor", "- _Color"):
            line = "    %s: {r: %.4f, g: %.4f, b: %.4f, a: 1}" % (key, *base)
        out.append(line)
    write(path, "\n".join(out).encode())
    meta(path, MATERIAL + ".meta")
    folders(path)


def asset_name(slot):
    return "RR_" + "".join(w.capitalize() for w in slot.split())


def pictures(folder, have):
    for slot, (im, normal) in P.pictures(have, folder).items():
        n = asset_name(slot)
        size = SIZES.get(slot, 512 if slot.startswith("board") else 1024)
        g = png("%s/Textures/%s_Albedo.png" % (ART, n), im, size, COLOUR_META, "colour")
        k = png("%s/Textures/%s_Normal.png" % (ART, n), normal, max(512, size // 2), NORMAL_META, "normals") if normal is not None and slot != "rook" else None
        if slot == "rook":
            k = guid("%s/Textures/RR_Tower_Normal.png" % ART)
        material(n, g, k, smooth=SMOOTH.get(slot, DULL))
        if k:
            material(n + "Far", g, smooth=SMOOTH.get(slot, DULL))
    (x0, x1), (z0, z1) = LAWN["x"], LAWN["z"]
    im = P.meadow_picture(folder, x0, x1, z0, z1, 4096, 2048)
    material("RR_Lawn", png(ART + "/Textures/RR_Lawn_Albedo.png", im, 4096, COLOUR_META, "colour"), smooth=0.05)
    im = P.meadow_picture(folder, x0, x1, 66.0, 108.0, 2048, 1024, bare=True)
    material("RR_Ditch", png(ART + "/Textures/RR_Ditch_Albedo.png", im, 2048, COLOUR_META, "colour"), smooth=0.05)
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
        fbx(GAME + "/Models/ground/ground.fbx", lawn())
        print("one of every model, near and far: {:,} and {:,} triangles".format(*total))
