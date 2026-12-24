"""Writes the wardrobe for Unity: models (FBX, each with its far copy), pictures, materials and the table of places, with their .meta files.

    python unity.py [models] [pictures] [table]          all three without a word; RW_REPO: another folder to write into

Models: Assets/Resources/RoyalWardrobe/Models/<book>.fbx and LOD/<book>_LOD1.fbx, every model an object of its name (hall.py, course.py); slots are named
"RW | <material>". Pictures: Assets/Art/RoyalWardrobe/Textures. The table: Assets/Resources/RoyalWardrobe/dressing.txt (RoyalWardrobeDressing.cs reads it).
A file whose content did not change is left alone, so that git and Unity see only what is new.
"""

import hashlib
import os
import re
import sys
from io import BytesIO

import atlas as A
import bpy
import course as W
import hall as H
import numpy as np
import place as P
import plain as L
import tiles
import tone as C
from grey import Grey
from PIL import Image
from where import REPO

GAME = "Assets/Resources/RoyalWardrobe"
ART = "Assets/Art/RoyalWardrobe"
MODEL_META = "ArtSource/Common/ModelImportTemplate.fbx.meta"
COLOUR_META, NORMAL_META = ("Assets/Art/RoyalClockTower/Textures/CT_Stone_%s.png.meta" % n for n in ("Albedo", "Normal"))
LIT, UNLIT = "Assets/Resources/RoyalClockTower/Materials/CT_Stone.mat", "Assets/Resources/URPVariants/Unlit.mat"

# the repeating pictures: how polished, how strong their relief is, what they are multiplied with
TILES = {
    "mahogany": (0.38, 1.0, (1, 1, 1)),
    "velvet": (0.06, 1.0, (1, 1, 1)),
    "satin": (0.30, 1.0, (1, 1, 1)),
    "plaster": (0.08, 1.0, (1, 1, 1)),
    "marble": (0.55, 0.6, (1, 1, 1)),
    "marble_cream": (0.50, 0.6, (1, 1, 1)),
    "dress": (0.25, 1.0, (1, 1, 1)),
}
NICHE = (0.62, 0.50, 0.43)  # the niches' ivory lies in the shade: the plaster, darker
# models that throw no shadow: the grey box's roof, ceiling and floor things throw none either (the sun lights the hall through its roof)
NO_SHADOW = re.compile("floor|roof|ceiling_.*|beam_.*|rib|cove_.*|eye|chamber_arch|runner_.*|chandelier|dress|terraces|lane_board")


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
    meta(path, MODEL_META, isReadable=0)
    folders(path)
    print("%-26s %7d triangles in %3d models, %5.1f MB" % (path[len(GAME) + 8 :], sum(n.values()), len(n), os.path.getsize(here) / 1e6), flush=True)
    return n


def books():
    """book -> {model: its maker}"""
    both = set(H.MODELS) & set(W.MODELS)
    assert not both, both
    cloth = {n: f for n, f in H.MODELS.items() if n.startswith(("low_", "high_", "hats_"))}
    return dict(clothes=cloth, hall={n: f for n, f in H.MODELS.items() if n not in cloth}, course=dict(W.MODELS))


def models():
    """-> {model: (near, far) triangles}"""
    count = {}
    for book, made in books().items():
        near = {n: H.total(f("near")) for n, f in made.items()}
        near = {n: v for n, v in near.items() if v}
        a = fbx("%s/Models/%s.fbx" % (GAME, book), near)
        less = {n: H.total(made[n]("far")) for n in near}
        less = {n: v for n, v in less.items() if sum(len(s) for _, s in v) < 0.8 * a[n]}
        b = fbx("%s/Models/LOD/%s_LOD1.fbx" % (GAME, book), less)
        count.update({n: (a[n], b.get(n, a[n])) for n in near})
    return count


# ---------------------------------------------------------------- pictures and materials


def png(path, im, width, template):
    i = Image.fromarray(im)
    if i.width > width:
        i = i.resize((width, width * i.height // i.width), Image.LANCZOS)
    f = BytesIO()
    i.save(f, "PNG")
    write(path, f.getvalue())
    meta(path, template, maxTextureSize=max(i.size))
    folders(path)
    print("%-34s %d x %d, %.1f MB" % (path[len(ART) + 10 :], *i.size, len(f.getvalue()) / 1e6), flush=True)
    return guid(path)


def material(name, colour, normal=None, base=(1, 1, 1), smooth=None, relief=1.0, lit=True):
    """a URP material: the clock tower's stone (or the plain unlit one) with other pictures; smooth: how polished (None: the colour picture's alpha says it)"""
    path, template = "%s/Materials/%s.mat" % (GAME, name), LIT if lit else UNLIT
    out, slot = [], None
    for line in open(os.path.join(REPO, template), encoding="utf-8").read().split("\n"):
        key = line.strip().split(":")[0]
        if key.startswith("- _") and key.endswith("Map") or key in ("- _MainTex", "- _DetailMask"):
            slot = key[2:]
        if key == "m_Name" and line.strip() != "m_Name:":
            line = "  m_Name: " + name
        elif key == "- _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A" and smooth is not None or key == "- _NORMALMAP" and not normal:
            continue
        elif key == "m_ValidKeywords" and not normal and smooth is not None:
            line = "  m_ValidKeywords: []"
        elif key == "m_Texture" and slot in ("_BaseMap", "_MainTex", "_BumpMap"):
            g = normal if slot == "_BumpMap" else colour
            line = "        m_Texture: " + ("{fileID: 2800000, guid: %s, type: 3}" % g if g else "{fileID: 0}")
        elif key == "m_Scale":
            line = "        m_Scale: {x: 1, y: 1}"
        elif key == "- _Smoothness":
            line = "    - _Smoothness: %g" % (1 if smooth is None else smooth)
        elif key == "- _SmoothnessTextureChannel":
            line = "    - _SmoothnessTextureChannel: %d" % (smooth is None)
        elif key == "- _BumpScale":
            line = "    - _BumpScale: %g" % relief
        elif key in ("- _BaseColor", "- _Color"):
            line = "    %s: {r: %.4f, g: %.4f, b: %.4f, a: 1}" % (key, *(np.array(base) ** (1 / 2.2)))
        out.append(line)
    write(path, "\n".join(out).encode())
    meta(path, template + ".meta")
    folders(path)


def asset_name(slot):
    return "RW_" + "".join(w.capitalize() for w in slot.split("_"))


def pictures():
    for g in [*A.GROUPS, "far"]:
        base, normal, _ = A.book(g)
        n = asset_name(g)
        c = png("%s/Textures/%s_Albedo.png" % (ART, n), base, 4096, COLOUR_META)
        k = None if g == "far" else png("%s/Textures/%s_Normal.png" % (ART, n), normal, 2048, NORMAL_META)
        material(n, c, k)
    for t, (smooth, relief, tint) in TILES.items():
        base, normal = tiles.load(t)
        n = asset_name(t)
        c = png("%s/Textures/%s_Albedo.png" % (ART, n), base[..., :3], 2048, COLOUR_META)
        k = None if normal is None else png("%s/Textures/%s_Normal.png" % (ART, n), normal, 1024, NORMAL_META)
        material(n, c, k, tint, smooth, relief)
        if t == "plaster":
            material("RW_Niche", c, k, NICHE, 0.04)
    c = png(ART + "/Textures/RW_Sky_Albedo.png", tiles.load("sky")[0][..., :3], 2048, COLOUR_META)
    material("RW_Sky", c, smooth=0.0, lit=False)
    for n, (colour, smooth) in L.COLOURS.items():
        material("RW_Plain" + n.capitalize(), None, None, tuple(C.linear(colour)), smooth)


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
    for name in names:  # what is left, when no model covers it: a plain colour
        c = L.of(name.replace("#", "1"))
        if c and ("*", name) not in seen:
            lines.append("plain %s %s %s" % (*c, name))
    path = GAME + "/dressing.txt"
    write(path, ("\n".join(lines) + "\n").encode())
    meta(path, "text")
    folders(path)
    print("%d places, %d kinds of grey pieces covered" % (sum(line.startswith("model ") for line in lines), len({n for _, n in seen})))
    return lines


def check(lines):
    """the table read back as the game does it: what it covers is what place.hidden says"""
    g = Grey()
    there = {line.split(" ")[1] for line in lines if line.startswith("model ")} | {"*"}
    names = {line.split(" ", 2)[2] for line in lines if line.startswith("grey ") and line.split(" ")[1] in there}
    a = {i for i, o in enumerate(g.objects) if o["mesh"] >= 0 and numberless(o["name"]) in names}
    b = P.hidden(g, lambda m: m in there)
    odd = {g.objects[i]["name"] for i in a ^ b}
    assert not odd, sorted(odd)[:40]
    left = {numberless(o["name"]) for i, o in enumerate(g.objects) if o["mesh"] >= 0 and o["shown"] and i not in a}
    plain = {line.split(" ", 3)[3] for line in lines if line.startswith("plain ")}
    print("in a plain colour:", ", ".join(sorted(left & plain)))
    print("still grey:", ", ".join(sorted(left - plain)))


if __name__ == "__main__":
    what = sys.argv[1:]
    count = {}
    if not what or "pictures" in what:
        pictures()
    if not what or "models" in what:
        count = models()
    if not what or "table" in what:
        lines = table((lambda m: m in count) if count else None)
        check(lines)
        if count:
            rows = [line.split(" ")[1] for line in lines if line.startswith("model ")]
            print("everything as it stands, near and far: {:,} and {:,} triangles".format(*(sum(count[m][i] for m in rows) for i in (0, 1))))
