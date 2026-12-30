"""Files for Unity with their .meta beside them, and models as FBX: what unity.py and meets.py both write with (nothing outside the repository is needed)."""

import hashlib
import os

import bpy
import numpy as np
from where import REPO

GAME = "Assets/Resources/RoyalWardrobe"
ART = "Assets/Art/RoyalWardrobe"
MODEL_META = "ArtSource/Common/ModelImportTemplate.fbx.meta"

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
