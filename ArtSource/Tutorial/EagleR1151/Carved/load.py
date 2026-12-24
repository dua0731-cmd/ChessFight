"""main's eagle (R1105) out of its FBX into arrays: v2.npz (points, triangles, corner uvs and normals, weights, bones)."""

import os

import bpy
import numpy as np

import work


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(work.SOURCE, "TU_Eagle.fbx"))
    o = next(o for o in bpy.data.objects if o.type == "MESH")
    r = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    me = o.data
    n = len(me.vertices)
    v = np.empty(n * 3, np.float32)
    me.vertices.foreach_get("co", v)
    M = np.array(o.matrix_world)
    v = v.reshape(-1, 3).astype(np.float64) @ M[:3, :3].T + M[:3, 3]
    f = np.array([tuple(p.vertices) for p in me.polygons])
    corners = np.array([tuple(p.loop_indices) for p in me.polygons])
    assert f.shape[1] == 3 and (corners == np.arange(corners.size).reshape(-1, 3)).all()
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    nn = np.empty(len(me.loops) * 3, np.float32)
    me.corner_normals.foreach_get("vector", nn)
    names = [g.name for g in o.vertex_groups]
    W = np.zeros((n, len(names)))
    for i, x in enumerate(me.vertices):
        for g in x.groups:
            W[i, g.group] = g.weight
    np.savez(work.at("v2.npz"), v=v, f=f, uv=uv.reshape(-1, 3, 2).astype(np.float64), nn=nn.reshape(-1, 3, 3), W=W, names=np.array(names))
    print(f"main's eagle: {n} points, {len(f)} triangles, {len(r.data.bones)} bones")


if __name__ == "__main__":
    main()
