"""The new bird as the game's files, in <folder>: python export.py /tmp/b/out. TU_Eagle.fbx (one skinned mesh on one material, with its skeleton) and the three
textures, under the names the game already uses: put into Assets/Art/Tutorial they swap the model with its material and every reference kept."""

import os
import shutil
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import eagle_build as EB
import pose2 as P
import rig2 as G

SHEET = os.environ.get("EAGLE_SHEET", "/tmp/b/sheet")


class Skeleton:
    """What eagle_build.rig asks its bird for."""

    @staticmethod
    def all_bones():
        return G.BONES


EB.G = Skeleton


def bird():
    """The bird without the points that no triangle uses."""
    b = P.bird()
    used, f = np.unique(b["f"], return_inverse=True)
    return {"v": b["v"][used], "W": b["W"][used], "f": f.reshape(-1, 3), "uv": b["uv"], "nn": b["nn"]}


def scene(out):
    import bpy

    bpy.ops.wm.read_factory_settings(use_empty=True)
    b = bird()
    v, f, W = b["v"], b["f"], b["W"]
    me = bpy.data.meshes.new("TU_Eagle_Mesh")
    me.from_pydata(v.tolist(), [], f.tolist())
    me.materials.append(EB.material(out))
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", b["uv"].astype(np.float32).ravel())
    me.polygons.foreach_set("use_smooth", [True] * len(f))
    me.update()
    me.normals_split_custom_set(b["nn"].reshape(-1, 3).tolist())
    o = bpy.data.objects.new("TU_Eagle_Mesh", me)
    bpy.context.scene.collection.objects.link(o)
    for k, bone in enumerate(G.NAMES):
        g = o.vertex_groups.new(name=bone)
        for i in np.nonzero(W[:, k] > 0)[0]:
            g.add([int(i)], float(W[i, k]), "REPLACE")
    r = EB.rig()
    o.parent = r
    o.modifiers.new("Armature", "ARMATURE").object = r
    return o, r


def read_back(out):
    """The FBX read in again, against what went into it."""
    import bpy

    b = bird()
    v, f, uv, nn, W = b["v"], b["f"], b["uv"], b["nn"], b["W"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(out, "TU_Eagle.fbx"))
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
    n1 = nn.reshape(-1, 3) / np.linalg.norm(nn.reshape(-1, 3), axis=1, keepdims=True)
    f2 = np.array([tuple(p.vertices) for p in me.polygons])
    assert (f2 == f).all()
    turned = np.degrees(np.arccos(np.clip((n2 * n1).sum(1), -1, 1)))
    W2 = np.zeros((len(v2), len(G.NAMES)))
    names = [g.name for g in o.vertex_groups]
    for i, x in enumerate(me.vertices):
        for g in x.groups:
            W2[i, G.NAMES.index(names[g.group])] = g.weight
    bones = {b.name: (np.array(r.matrix_world @ b.head_local), np.array(r.matrix_world @ b.tail_local), b.parent.name if b.parent else None) for b in r.data.bones}
    assert set(bones) == set(G.BONES) and all(bones[k][2] == G.BONES[k][2] for k in bones)
    way = lambda q: (q[1] - q[0]) / np.linalg.norm(q[1] - q[0])
    lean = max(np.degrees(np.arccos(np.clip(way(bones[k]) @ way(G.BONES[k]), -1, 1))) for k in bones)
    corners = np.concatenate([f.reshape(-1, 1), np.round(uv.reshape(-1, 2) * 65536), np.round(n1 * 1024)], 1).astype(int)
    print(f"read back: {len(v2)} points ({len(np.unique(corners, axis=0))} once split for the game), {len(f2)} triangles, {len(bones)} bones, at most {(W2 > 0).sum(1).max()} a point")
    print(
        f"  off by at most {np.abs(v2 - v).max() * 1000:.4f} mm, normals {turned.max():.3f} degrees, uv {np.abs(got(me.uv_layers.active.data, 'uv', 2) - uv.reshape(-1, 2)).max():.6f},"
        f" shares {np.abs(W2 - W).max():.5f}, joints {max(np.abs(bones[k][0] - G.BONES[k][0]).max() for k in bones) * 1000:.4f} mm, bones' ways {lean:.3f} degrees"
    )


def main():
    out = os.path.abspath(sys.argv[1])
    os.makedirs(out, exist_ok=True)
    for n in ("BaseColor", "Normal", "MetalSmooth"):
        shutil.copy(os.path.join(SHEET, f"TU_EagleCarved_{n}.png"), out)
    o, r = scene(out)
    EB.export(out, o, r)
    read_back(out)
    print(*(f"{n} {os.path.getsize(os.path.join(out, n)) / 1e6:.2f} MB" for n in sorted(os.listdir(out))), sep=", ")


if __name__ == "__main__":
    main()
