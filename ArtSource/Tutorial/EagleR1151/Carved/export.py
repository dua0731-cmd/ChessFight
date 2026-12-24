"""The bird as the game's files, in <work>/out: TU_Eagle.fbx (one skinned mesh on one material, with its skeleton) and the textures. The names are
those the game already uses, so that putting them into Assets/Art/Tutorial swaps the model with its material and every reference kept."""

import os
import shutil

import bpy
import numpy as np

import work
import carved_gen as G
import eagle_build as EB
import pictures as P

EB.G = G  # (its skeleton is this bird's)
NAMES = ("BaseColor", "Normal", "MetalSmooth")


def scene():
    """The mesh on its skeleton in an empty Blender scene: (mesh object, rig object)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    v, f, uv, nn, _, _, W = P.load()
    used = np.unique(f)
    assert len(used) == len(v), "points that no triangle uses"
    o = P.show(v, f, uv, nn, [EB.material(work.OUT)])
    o.name = o.data.name = "TU_Eagle_Mesh"
    for bone, w in W.items():
        g = o.vertex_groups.new(name=bone)
        for i in np.nonzero(w > 0)[0]:
            g.add([int(i)], float(w[i]), "REPLACE")
    r = EB.rig()
    o.parent = r
    o.modifiers.new("Armature", "ARMATURE").object = r
    return o, r


def read_back():
    """The FBX read in again, against what went into it."""
    v, f, uv, nn, _, _, W = P.load()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(work.OUT, "TU_Eagle.fbx"))
    o = next(o for o in bpy.data.objects if o.type == "MESH")
    r = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    me, M = o.data, np.array(o.matrix_world)

    def got(items, what, n):
        a = np.empty(len(items) * n, np.float32)
        items.foreach_get(what, a)
        return a.reshape(-1, n).astype(float)

    v2 = got(me.vertices, "co", 3) @ M[:3, :3].T + M[:3, 3]
    n2 = got(me.corner_normals, "vector", 3) @ np.linalg.inv(M[:3, :3])
    n2 /= np.linalg.norm(n2, axis=1, keepdims=True)
    f2 = np.array([tuple(p.vertices) for p in me.polygons])
    assert (f2 == f).all()
    turned = np.degrees(np.arccos(np.clip((n2 * nn.reshape(-1, 3)).sum(1), -1, 1)))
    names = [g.name for g in o.vertex_groups]
    W2 = np.zeros((len(v2), len(names)))
    for i, x in enumerate(me.vertices):
        for g in x.groups:
            W2[i, g.group] = g.weight
    far = max(np.abs(W2[:, i] - W[n]).max() for i, n in enumerate(names))
    bones = {b.name: np.array(r.matrix_world @ b.head_local) for b in r.data.bones}
    want = G.all_bones()
    assert set(bones) == set(want) and all((b.parent.name if b.parent else None) == want[b.name][2] for b in r.data.bones)
    print(
        f"read back: {len(v2)} points, {len(f2)} triangles, {len(bones)} bones, {len(names)} of them with skin, at most {(W2 > 0).sum(1).max()} a point"
    )
    print(
        f"  off by at most {np.abs(v2 - v).max() * 1000:.4f} mm, normals {turned.max():.3f} degrees, uv {np.abs(got(me.uv_layers.active.data, 'uv', 2) - uv.reshape(-1, 2)).max():.6f},"
        f" shares {far:.5f}, joints {max(np.abs(bones[k] - want[k][0]).max() for k in want) * 1000:.4f} mm"
    )


def main():
    for n in NAMES:
        shutil.copy(os.path.join(work.SHEET, f"TU_EagleCarved_{n}.png"), work.OUT)
    o, r = scene()
    EB.export(work.OUT, o, r)
    read_back()


if __name__ == "__main__":
    main()
