"""Writes the wardrobe for Unity: models (FBX, each with its far copy), pictures, materials, the king's robe and the table of places, with their .meta files.

    python unity.py [models] [pictures] [robe] [lamps] [glow [apart]] [contact] [near] [table]  all of them without a word; RW_REPO: another folder to write into, laid out like the repository

Models: Assets/Resources/RoyalWardrobe/Models/<book>.fbx and LOD/<book>_LOD1.fbx, every model an object of its name (hall.py, course.py); slots are named
"RW | <material>". Pictures: Assets/Art/RoyalWardrobe/Textures. The robe on the ironing board: robe.bytes (robe.py; RoyalWardrobeRobe.cs reads it). The table:
Assets/Resources/RoyalWardrobe/dressing.txt (RoyalWardrobeDressing.cs reads it). The light: lamps.txt (lamps.py; RoyalWardrobeLighting.cs) and glow.bytes, what
the room itself gives back (bounce.py; RoyalWardrobeGlow.cs), contact.png and near.bytes, the shade things throw on one another and what the polished floors mirror
(contact.py, corners.py). A file whose content did not change is left alone, so that git and Unity see only what is new.
"""

import hashlib
import os
import re
import sys
import zlib
from io import BytesIO

import atlas as A
import bpy
import corners
import course as W
import hall as H
import lamps as Lamps
import look as L
import numpy as np
import place as P
import tiles
from grey import Grey
from PIL import Image
from where import REPO, out

GAME = "Assets/Resources/RoyalWardrobe"
ART = "Assets/Art/RoyalWardrobe"
MODEL_META = "ArtSource/Common/ModelImportTemplate.fbx.meta"
COLOUR_META, NORMAL_META = ("Assets/Art/RoyalClockTower/Textures/CT_Stone_%s.png.meta" % n for n in ("Albedo", "Normal"))
LIT = "Assets/Resources/RoyalClockTower/Materials/CT_Stone.mat"
SHADER_META = "Assets/Resources/RoyalKitchenFx/KitchenGlint.shader.meta"
# materials of our own shaders (Shaders/<name>.shader): the candles' flames and the drops of scent; everything else that does not shine by itself is ROOM's
OWN = {"flame": "RoyalWardrobeFlame", "drop": "RoyalWardrobeDrop"}
ROOM = "RoyalWardrobeLit"

# the repeating pictures: how polished, how strong their relief is, how much velvet (atlas.kinds), what their colour is multiplied with (linear)
TILES = {
    "walnut": (0.70, 1.0, 0, (0.93, 1.12, 1.08)),
    "walnut_dark": (0.40, 1.0, 0, (0.90, 1.13, 1.12)),
    "ink": (0.46, 1.0, 0, (0.81, 1.24, 1.08)),
    "crimson": (0.08, 1.0, 0.7, (0.66, 0.65, 0.76)),
    "claret": (0.08, 1.0, 0.8, (0.84, 0.62, 0.82)),
    "quilt": (0.08, 1.0, 0.8, (0.6, 0.75, 0.9)),
    "marble_cream": (0.85, 0.0, 0, (1.22, 0.93, 0.74)),
    "plaster": (0.12, 1.0, 0, (0.78, 0.67, 0.50)),
    "plaster_deep": (0.12, 1.0, 0, (0.78, 0.67, 0.50)),
    "floor": (0.86, 0.0, 0, (0.8, 0.8, 0.86)),
}
# RoyalWardrobeLit.shader, _SpecColor: from how near a lamp burns at most, how much of the lamps' own highlights shows, how much of the room is mirrored straight on,
# whether it is a lit glass ball. On the polished floors the lamps would stand as single white spots: they show the room instead.
POLISHED = {"floor": (0.8, 0.7, 0.14, 0), "marble_cream": (0.8, 0.7, 0.12, 0)}
BY_ITS_LAMPS = (8.0, 1, 0, 0)  # a chandelier, a wall light, the shade of a closet's lamp: their own lamps hang among or right beside them
BALL = (0.8, 0.5, 0, 1)
STONES = ("wall", "lanes", "chamber", "things")  # the books with jewels, pearls or glass in them: a clear skin over it costs a little
GLOW = 1.1  # how much brighter than white paper a lamp's light is: the game's bloom does the rest
# the red and the green of the signal lamps (linear; the grey box's own burn out to white in this dark room), how much light is in them
SIGNALS = {"lamp_green": ((0.012, 0.62, 0.10), 2.6), "lamp_red": ((0.80, 0.014, 0.010), 3.2)}
# linear: the light of a lamp's own candles on it (hall.lit; RoyalWardrobeLit.shader, _EmissionColor); of what lies beyond the gate in its cream curtains
OWN_LIGHT = {"wall": (1.0, 0.62, 0.32), "far": (1.0, 0.62, 0.32), "cloth": (0.42, 0.26, 0.15)}
AT_REST = (0.20, 0.12, 0.065)  # the same in the glass shade of a closet's lamp while it says nothing
# models that throw no shadow: the grey box's roof, ceiling and floor things throw none either
NO_SHADOW = re.compile("floor|skin|roof|ceiling_.*|beam_.*|rib|cove_.*|eye|chamber_arch|chandelier|terraces|lane_board|robe_trim")


# ---------------------------------------------------------------- files with their .meta (as the rook rampart's export.py writes them)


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
    elif template == "text":
        text = "fileFormatVersion: 2\nguid: %s\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid(
            path
        )
    else:
        lines = open(os.path.join(REPO, template), encoding="utf-8").read().split("\n")
        assert lines[1].startswith("guid: ")
        lines[1] = "guid: " + guid(path)
        for k, v in changes.items():
            hit = [i for i, line in enumerate(lines) if line.strip().startswith(k + ": ")]
            assert hit, k
            for i in hit:
                lines[i] = lines[i].split(k + ": ")[0] + k + ": " + str(v)
        text = "\n".join(lines)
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
    slots = [m for m, _ in parts]
    p, n, uv = (np.concatenate([getattr(s, k) for _, s in parts]) for k in ("P", "N", "UV"))
    mi = np.concatenate([np.full(len(s), i, np.int32) for i, (_, s) in enumerate(parts)])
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
        q = "RW | " + m.replace("_", " ")
        me.materials.append(bpy.data.materials.get(q) or bpy.data.materials.new(q))
    me.update(calc_edges=True)
    n = n.reshape(-1, 3)
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    me.normals_split_custom_set(n.astype(np.float32))
    bpy.context.collection.objects.link(bpy.data.objects.new(name, me))
    return len(t)


def fbx(path, objects):
    """objects: name -> [(material, soup)]; -> triangles of each"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    n = {k: mesh(k, v) for k, v in objects.items()}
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
    meta(path, MODEL_META)  # readable, as on the other maps: a build takes the camera's walls from them (CameraShells)
    folders(path)
    print("%-26s %7d triangles in %3d models, %5.1f MB" % (path[len(GAME) + 8 :], sum(n.values()), len(n), os.path.getsize(here) / 1e6), flush=True)
    return n


def books():
    """book -> {model: its maker}"""
    both = set(H.MODELS) & set(W.MODELS)
    assert not both, both
    cloth = {n: f for n, f in H.MODELS.items() if n.startswith(("low_", "high_", "hats_", "alcove_"))}
    return dict(clothes=cloth, hall={n: f for n, f in H.MODELS.items() if n not in cloth}, course={n: f for n, f in W.MODELS.items() if n not in W.PREVIEW})


def models():
    """-> {model: (near, far) triangles}"""
    count = {}
    for book, made in books().items():
        near = {n: H.whole(f, "near") for n, f in made.items()}
        near = {n: v for n, v in near.items() if v}
        a = fbx("%s/Models/%s.fbx" % (GAME, book), near)
        less = {n: H.whole(made[n], "far") for n in near}
        less = {n: v for n, v in less.items() if sum(len(s) for _, s in v) < 0.8 * a[n]}
        b = fbx("%s/Models/LOD/%s_LOD1.fbx" % (GAME, book), less)
        count.update({n: (a[n], b.get(n, a[n])) for n in near})
    return count


# ---------------------------------------------------------------- pictures and materials


def png(path, im, width, template, **more):
    i = Image.fromarray(im)
    if i.width > width:
        i = i.resize((width, width * i.height // i.width), Image.LANCZOS)
    f = BytesIO()
    i.save(f, "PNG")
    write(path, f.getvalue())
    meta(path, template, maxTextureSize=max(i.size), **more)
    folders(path)
    print("%-34s %d x %d, %.1f MB" % (os.path.basename(path), *i.size, len(f.getvalue()) / 1e6), flush=True)
    return guid(path)


def shines(name, base, glow):
    """a material that gives light by itself, of Unity's Lit shader, after the clock tower's stone; base: its colour (linear), glow: how much brighter than that"""
    path = "%s/Materials/%s.mat" % (GAME, name)
    rows = []
    for line in open(os.path.join(REPO, LIT), encoding="utf-8").read().split("\n"):
        key = line.strip().split(":")[0]
        if key == "m_Name" and line.strip() != "m_Name:":
            line = "  m_Name: " + name
        elif key == "m_ValidKeywords":
            line = "  m_ValidKeywords:\n  - _EMISSION"
        elif key.startswith("- _") and key == line.strip():  # the template's own keywords
            continue
        elif key == "m_LightmapFlags":
            line = "  m_LightmapFlags: 2"
        elif key == "m_Texture":
            line = "        m_Texture: {fileID: 0}"
        elif key == "m_Scale":
            line = "        m_Scale: {x: 1, y: 1}"
        elif key in ("- _Smoothness", "- _SmoothnessTextureChannel"):
            line = "    %s: %g" % (key, 0.5 if key == "- _Smoothness" else 0)
        elif key in ("- _BaseColor", "- _Color"):
            line = "    %s: {r: %.4f, g: %.4f, b: %.4f, a: 1}" % (key, *gamma(base))
        elif key == "- _EmissionColor":
            line = "    %s: {r: %.4f, g: %.4f, b: %.4f, a: 1}" % (key, *(np.array(base, float) * glow))
        rows.append(line)
    write(path, "\n".join(rows).encode())
    meta(path, LIT + ".meta")
    folders(path)


def gamma(c):
    c = np.array(c, float)
    return np.where(c <= 0.0031308, 12.92 * c, 1.055 * c ** (1 / 2.4) - 0.055)


def own_material(name, shader, keywords=(), pictures_=(), numbers=(), colours=()):
    """a material of one of our own shaders; what is not given stands in the shader. pictures_: {its name: the picture's guid}"""
    path, code = "%s/Materials/%s.mat" % (GAME, name), "%s/Shaders/%s.shader" % (GAME, shader)
    several = lambda key, them: ["%s:" % key] + them if them else ["%s: []" % key]  # noqa: E731
    rows = ["%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!21 &2100000", "Material:", "  serializedVersion: 8", "  m_ObjectHideFlags: 0"]
    rows += ["  %s: {fileID: 0}" % k for k in ("m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset")]
    rows += ["  m_Name: " + name, "  m_Shader: {fileID: 4800000, guid: %s, type: 3}" % guid(code), "  m_Parent: {fileID: 0}", "  m_ModifiedSerializedProperties: 0"]
    rows += several("  m_ValidKeywords", ["  - " + k for k in sorted(keywords)])
    rows += ["  m_InvalidKeywords: []", "  m_LightmapFlags: 4", "  m_EnableInstancingVariants: 0", "  m_DoubleSidedGI: 0", "  m_CustomRenderQueue: -1"]
    rows += ["  stringTagMap: {}", "  disabledShaderPasses: []", "  m_LockedProperties: ", "  m_SavedProperties:", "    serializedVersion: 3"]
    texture = "    - %s:\n        m_Texture: {fileID: 2800000, guid: %s, type: 3}\n        m_Scale: {x: 1, y: 1}\n        m_Offset: {x: 0, y: 0}"
    rows += several("    m_TexEnvs", [texture % kv for kv in sorted(dict(pictures_).items()) if kv[1]])
    rows += ["    m_Ints: []"] + several("    m_Floats", ["    - %s: %g" % kv for kv in sorted(dict(numbers).items())])
    rows += several("    m_Colors", ["    - %s: {r: %.4f, g: %.4f, b: %.4f, a: %g}" % (k, *v, *[1] * (4 - len(v))) for k, v in sorted(dict(colours).items())])
    rows += ["  m_BuildTextureStacks: []", "  m_AllowLocking: 1", ""]
    write(path, "\n".join(rows).encode())
    meta(path, LIT + ".meta")
    meta(code, SHADER_META)
    folders(path)
    folders(code)


def room_material(name, colour=None, normal=None, what=None, base=(1, 1, 1), smooth=0.5, metallic=0.0, relief=1.0, stones=False, candles=None, ways=None):
    """a material of the room's own shader: its pictures (their guids); base: what the colour is multiplied with (linear); what: the picture of atlas.kinds, else the
    numbers metallic and smooth do; stones: with a clear skin where that picture's blue asks for one; candles: light of its own on it or in it; ways: POLISHED"""
    keys = ["_NORMALMAP"] * bool(normal) + ["_METALLICSPECGLOSSMAP"] * bool(what) + ["_CLEARCOAT"] * bool(stones)
    numbers = {"_Smoothness": 1 if what else smooth, "_Metallic": 1 if what else metallic, "_BumpScale": relief}
    colours = {"_BaseColor": gamma(base), **({"_EmissionColor": candles} if candles else {}), **({"_SpecColor": ways} if ways else {})}
    own_material(name, ROOM, keys, {"_BaseMap": colour, "_BumpMap": normal, "_MetallicGlossMap": what}, numbers, colours)


def asset_name(slot):
    return "RW_" + "".join(w.capitalize() for w in slot.split("_"))


def pictures():
    for g in [*A.GROUPS, "far", "robe"]:
        base, normal, metal = A.book(g)[:3]
        n = asset_name(g)
        c = png("%s/Textures/%s_Albedo.png" % (ART, n), base, 4096, COLOUR_META)
        k = None if g == "far" else png("%s/Textures/%s_Normal.png" % (ART, n), normal, 2048, NORMAL_META)
        m = png("%s/Textures/%s_Metal.png" % (ART, n), metal, 1024 if g == "far" else 2048, COLOUR_META, sRGBTexture=0)
        room_material(n, c, k, m, stones=g in STONES)
        if g in OWN_LIGHT:
            room_material(asset_name(g + A.LIT), c, k, m, stones=g in STONES, candles=OWN_LIGHT[g], ways=BY_ITS_LAMPS)
    for t, (smooth, relief, velvet, tint) in TILES.items():
        of, tone = tiles.TINTED.get(t, (t, (1, 1, 1)))
        base, normal = tiles.load(of)
        n, tint = asset_name(t), np.multiply(tint, tone)
        c = png("%s/Textures/%s_Albedo.png" % (ART, asset_name(of)), base[..., :3], 2048, COLOUR_META)
        k = None if normal is None else png("%s/Textures/%s_Normal.png" % (ART, asset_name(of)), normal, 1024, NORMAL_META)
        kind = np.full((4, 4, 4), np.uint8(np.array((0, velvet, 0, smooth)) * 255 + 0.5), np.uint8)
        m = png("%s/Textures/%s_Metal.png" % (ART, n), kind, 4, COLOUR_META, sRGBTexture=0) if velvet else None
        room_material(n, c, k, m, base=tint, smooth=smooth, relief=relief, ways=POLISHED.get(t))
    for n, (colour, rough, metallic, glow) in L.PLAIN.items():
        if n in OWN:
            own_material(asset_name(n), OWN[n])
        elif glow:
            shines(asset_name(n), colour, GLOW * glow / 6)
        else:
            room_material(asset_name(n), base=colour, smooth=1 - rough, metallic=metallic, candles=AT_REST if n == "shade" else None, ways=BY_ITS_LAMPS if n == "shade" else None)
    for n, (colour, light) in SIGNALS.items():
        room_material(asset_name(n), base=colour, smooth=0.92, candles=(light,) * 3, ways=BALL)
    for n in set(OWN) - set(L.PLAIN):
        own_material(asset_name(n), OWN[n])


def robe():
    path = GAME + "/robe.bytes"
    write(path, open(out("robe.bytes"), "rb").read())
    meta(path, "text")
    folders(path)


# ---------------------------------------------------------------- the table


def numberless(name):
    return re.sub(r"[0-9]+$", "#", name)


def table(has=None):
    """RoyalWardrobeDressing.cs says what its lines mean. Unity's frame: x east, y up, z north; has(model): whether the model exists"""
    g = Grey()
    n3 = lambda v: " ".join("%.4f" % (x + 0.0) for x in np.round(np.asarray(v, float), 4) + 0.0)  # noqa: E731
    lines = ["# written by ArtSource/PawnRush/RoyalWardrobe/join/unity.py"]
    used = set()

    def row(model, at, yaw, flip, on):
        if has and not has(model):
            return
        used.add(model)
        yaw = (-yaw + 180) % 360 - 180
        lines.append("model %s %s %.4g %d %d %s" % (model, n3([at[0], at[1], -at[2]]), yaw + 0.0, flip, not NO_SHADOW.fullmatch(model), on))

    for model, at, yaw, flip in P.hall(g):
        row(model, at, yaw, flip, "-")
    for r in W.ROWS:
        row(r.model, r.at, r.yaw, r.flip, r.anchor or "-")
    grey = [("*", "RW hall.*"), ("skin", P.SHELL)] + [(r.model, h) for r in W.ROWS for h in r.hides if r.model in used]
    names = sorted({numberless(o["name"]) for o in g.objects if o["mesh"] >= 0} | {numberless(o["name"]) for o in g.objects if o["path"].startswith("RW hall")})
    under_hall = {numberless(o["name"]) for o in g.objects if o["path"].startswith("RW hall")}
    seen = set()
    for model, h in grey:
        want = re.compile("(?:%s)( [0-9]+|#)?" % h)
        for name in names:
            if (name in under_hall and "maid" not in name if model == "*" else want.fullmatch(name.replace("#", "1")) or want.fullmatch(name)) and (
                model,
                name,
            ) not in seen:
                seen.add((model, name))
                lines.append("grey %s %s" % (model, name))
    lines += ["move %s %s" % (n3([x, y, -z]), path) for path, (x, y, z) in W.MOVED.items()]
    path = GAME + "/dressing.txt"
    write(path, ("\n".join(lines) + "\n").encode())
    meta(path, "text")
    folders(path)
    print("%d places, %d kinds of grey pieces covered" % (sum(line.startswith("model ") for line in lines), len({n for _, n in seen})))
    return lines


def lamps():
    path = GAME + "/lamps.txt"
    write(path, Lamps.text(Grey()).encode())
    meta(path, "text")
    folders(path)


def glow(apart=False):
    """what bounce.py found, as RoyalWardrobeGlow.cs reads it (the file's shape stands there), Unity's z: north; apart: the kinds of lamps by themselves, to try them
    stronger and weaker in the game: three times as big"""
    z = np.load(out("glow.npz"))
    light, way, cell = z["glow"][:, ::-1], z["way"][:, ::-1] * (1, 1, -1), float(z["cell"])
    # reckoned with the lamps as they were then: as much more or less light as they give now
    light = light * (np.float32([Lamps.power(str(k)) * Lamps.BACK.get(str(k), 1.0) for k in z["kinds"]]) / z["made"])[:, None, None, None]
    low, sees = z["low"], z["open"][::-1]
    x, y, north = (low[0] + (np.arange(light.shape[3]) + 0.5) * cell, low[1] + (np.arange(light.shape[2]) + 0.5) * cell, -(low[2] + light.shape[1] * cell) + (np.arange(light.shape[1]) + 0.5) * cell)
    south, end, half, top, seen, kept = Lamps.PIT
    rim = lambda d: np.clip(d + 0.5, 0, 1)  # noqa: E731  (one cell wide)
    pit = rim(np.minimum(north - south, end - north))[:, None, None] * rim(top - y)[None, :, None] * rim(half - np.abs(x))[None, None]
    light, sees = light * (1 - (1 - kept) * pit)[None, ..., None], sees * (1 - (1 - seen) * pit)
    if not apart:
        much = light @ np.float32([0.2126, 0.7152, 0.0722])
        way = ((way * much[..., None]).sum(0) / np.maximum(much.sum(0), 1e-6)[..., None])[None]
        light = light.sum(0)[None]
    kinds, nz, ny, nx, _ = light.shape
    rows = [b"RWG1", np.int32([nx, ny, nz, kinds]), np.float32([cell, low[0], low[1], -(low[2] + nz * cell)]), (sees.clip(0, 1) * 255 + 0.5).astype(np.uint8)]
    for k in range(kinds):
        rows += [light[k].astype(np.float16), np.rint(way[k].clip(-1, 1) * 127).astype(np.int8)]
    path, data = GAME + "/glow.bytes", b"".join(r if isinstance(r, bytes) else np.ascontiguousarray(r).tobytes() for r in rows)
    write(path, data)
    meta(path, "text")
    folders(path)
    print("glow.bytes %.1f MB, %d kinds of lamps" % (len(data) / 1e6, kinds))


def contact():
    """contact.py's picture of the shade on the two walked floors, for RoyalWardrobeLit.shader; its lower edge lies at the doorway"""
    seen = np.load(out("contact.npz"))["seen"][::-1]
    im = np.zeros((*seen.shape[:2], 3), np.uint8)
    im[..., :2] = (seen.clip(0, 1) * 255 + 0.5).astype(np.uint8)
    png(GAME + "/contact.png", im, im.shape[1], COLOUR_META, sRGBTexture=0, wrapU=1, wrapV=1)


def near():
    """what corners.py measured and what the polished floors mirror, as RoyalWardrobeGlow.cs reads it (the file's shape stands there), Unity's z: north"""
    z = np.load(out("corners.npz"))
    d, low, cell = np.stack([z["near"], z["past"]])[:, ::-1], z["low"], float(z["cell"])
    parts = [d[0], d[1]]
    for level in corners.shown():
        c = level[..., :3].clip(0, 60).astype(np.float16).view(np.uint16).astype(np.uint32)
        parts += [c[..., 0] >> 4 | (c[..., 1] >> 4) << 11 | (c[..., 2] >> 5) << 22, (level[..., 3] * 255 + 0.5).astype(np.uint8)]  # B10G11R11, how much of the way
    pack = zlib.compressobj(9, zlib.DEFLATED, -15)
    head = np.int32([*d.shape[:0:-1], *corners.BOX, corners.LEAST]).tobytes()
    head += np.float32([cell, low[0], low[1], -(low[2] + d.shape[1] * cell), float(z["far"]), cell * corners.WIDE]).tobytes()
    path = GAME + "/near.bytes"
    write(path, b"RWN3" + head + b"".join(pack.compress(np.ascontiguousarray(a).tobytes()) for a in parts) + pack.flush())
    meta(path, "text")
    folders(path)
    print("near.bytes %.1f MB" % (os.path.getsize(os.path.join(REPO, path)) / 1e6))


def check(lines):
    """the table read back as the game does it: what it covers is what place.hidden says"""
    g = Grey()
    there = {line.split(" ")[1] for line in lines if line.startswith("model ")} | {"*"}
    names = {line.split(" ", 2)[2] for line in lines if line.startswith("grey ") and line.split(" ")[1] in there}
    a = {i for i, o in enumerate(g.objects) if o["mesh"] >= 0 and numberless(o["name"]) in names}
    b = P.hidden(g, lambda m: m in there)
    odd = {g.objects[i]["name"] for i in a ^ b}
    assert not odd, sorted(odd)[:40]
    print("still grey:", ", ".join(sorted({numberless(o["name"]) for i, o in enumerate(g.objects) if o["mesh"] >= 0 and o["shown"] and i not in a})))


if __name__ == "__main__":
    what = sys.argv[1:]
    count = {}
    if not what or "pictures" in what:
        pictures()
    if not what or "models" in what:
        count = models()
    if not what or "robe" in what:
        robe()
    if not what or "lamps" in what:
        lamps()
    if not what or "glow" in what:
        glow("apart" in what)
    if not what or "contact" in what:
        contact()
    if not what or "near" in what:
        near()
    if not what or "table" in what:
        lines = table((lambda m: m in count) if count else None)
        check(lines)
        if count:
            rows = [line.split(" ")[1] for line in lines if line.startswith("model ")]
            print("everything as it stands, near and far: {:,} and {:,} triangles".format(*(sum(count[m][i] for m in rows) for i in (0, 1))))
