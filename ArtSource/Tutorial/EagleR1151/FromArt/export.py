"""The new bird as the game's files, in <folder>: python export.py /tmp/b/out. TU_Eagle.fbx (one skinned mesh on one material, with its skeleton and the ridges' two shapes, Pad_L and Pad_R) and the three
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
    pads = {f"Pad_{s}": (b["pad" + s][used], b[f"pad{s}n"][used]) for s in "LR"}
    return {"v": b["v"][used], "W": b["W"][used], "f": f.reshape(-1, 3), "uv": b["uv"], "nn": b["nn"], "pads": pads}


class own_turns:
    """Blender works out what a shape does to the normals from its own smooth ones; the pads bring theirs. While this is open the FBX exporter writes a
    shape as every point that moves or whose normal turns, with the shift and the turn given here (shapes in their order in the mesh)."""

    def __init__(self, pads):
        self.left = list(pads.values())

    def __enter__(self):
        from io_scene_fbx import export_fbx_bin as X

        self.X, self.was = X, X.shape_difference_exclude_similar
        X.shape_difference_exclude_similar = self.write

    def __exit__(self, *a):
        self.X.shape_difference_exclude_similar = self.was
        assert not self.left, "the exporter wrote its shapes some other way"

    def write(self, shape, base, e=1e-6):
        move, turn = self.left.pop(0)
        assert np.abs((shape[0] - base[0]).reshape(-1, 3) - move).max() < 1e-5
        idx = np.nonzero((np.abs(move) > 1e-6).any(1) | (np.abs(turn) > 1e-4).any(1))[0]
        return move[idx].astype(float), turn[idx].astype(float), idx.astype(np.int32)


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
    o.shape_key_add(name="Basis", from_mix=False)
    for name, (move, _) in b["pads"].items():
        k = o.shape_key_add(name=name, from_mix=False)
        k.points.foreach_set("co", (v + move).astype(np.float32).ravel())
        k.value = 0
    r = EB.rig()
    o.parent = r
    o.modifiers.new("Armature", "ARMATURE").object = r
    return o, r


def shape_turns(path, name):
    """A shape's points and what it does to their normals, as they stand in the file (Blender's importer leaves these out)."""
    from io_scene_fbx import parse_fbx

    root, _ = parse_fbx.parse(path)
    for objects in (e for e in root.elems if e.id == b"Objects"):
        for g in objects.elems:
            if g.id == b"Geometry" and g.props[2] == b"Shape" and g.props[1].split(b"\x00")[0] == name.encode():
                got = {e.id: np.array(e.props[0]) for e in g.elems if e.id in (b"Indexes", b"Normals")}
                return got[b"Indexes"], got[b"Normals"].reshape(-1, 3)
    raise KeyError(name)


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
    for name, (move, turn) in b["pads"].items():
        k = np.empty(len(v) * 3, np.float32)
        me.shape_keys.key_blocks[name].points.foreach_get("co", k)
        d = np.abs(k.reshape(-1, 3).astype(float) @ M[:3, :3].T + M[:3, 3] - v2 - move).max()
        i, dn = shape_turns(os.path.join(out, "TU_Eagle.fbx"), name)
        rest = np.setdiff1d(np.arange(len(v)), i)
        print(f"  {name}: {len(i)} points, off by at most {d * 1000:.4f} mm, turns by {np.abs(dn - turn[i]).max():.6f}, and none left out over {np.abs(turn[rest]).max():.6f}")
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
    with own_turns(bird()["pads"]):
        EB.export(out, o, r)
    read_back(out)
    print(*(f"{n} {os.path.getsize(os.path.join(out, n)) / 1e6:.2f} MB" for n in sorted(os.listdir(out))), sep=", ")


if __name__ == "__main__":
    main()
