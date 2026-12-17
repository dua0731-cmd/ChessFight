"""The whole clock tower in one Blender scene (R1098, 2026-12-14; the user: "블렌더에서 조립 후 넣을거야", then "유니티에 조립해
느려지지 않게"): the three zones' lightened blends - ct_z1_all_lite.blend (ct-shell), ct_z2_all_lite.blend (ct-lower),
ct_z3_all_lite.blend (ct-upper) - appended as they are (the builder's coordinates, nothing moved), their far LOD1
collections kept hidden. Saved as ct_all.blend, with a still from the south-east and the triangle counts. For looking at
the tower whole; the zones still export from their own blends (PLAN.md 6), so nothing here goes to Unity.

    blender -b --factory-startup --python ct_assemble.py
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ct_kit as k   # noqa: E402

ZONES = ("z1", "z2", "z3")


def append_zone(zone):
    path = os.path.join(HERE, "ct_%s_all_lite.blend" % zone)
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.collections = list(src.collections)
    names = set(c.name for c in dst.collections if c is not None)
    children = set()
    for c in dst.collections:
        if c is not None:
            children.update(ch.name for ch in c.children)
    top = [c for c in dst.collections if c is not None and c.name not in children]
    holder = bpy.data.collections.new("CT %s" % zone.upper())
    bpy.context.scene.collection.children.link(holder)
    for c in top:
        holder.children.link(c)
    far = bpy.data.collections.get("%s LOD1" % zone)
    if far is not None:
        lc = bpy.context.view_layer.layer_collection
        for l in lc.children[holder.name].children:
            if l.collection == far:
                l.exclude = True
    print("[ct assemble] %s: %d collections from %s" % (zone, len(names), os.path.basename(path)), flush=True)
    return holder


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    holders = [append_zone(z) for z in ZONES]
    bpy.context.view_layer.update()
    total = 0
    for h in holders:
        obs = [o for o in h.all_objects if o.type == "MESH" and not o.name.endswith("_LOD1")]
        far = [o for o in h.all_objects if o.type == "MESH" and o.name.endswith("_LOD1")]
        n = k.tris(obs)
        total += n
        print("[ct assemble] %s: %d objects, %d tris near; %d far copies, %d tris" % (h.name, len(obs), n, len(far), k.tris(far)), flush=True)
    print("[ct assemble] whole tower %d tris near" % total, flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ct_all.blend"))
    # a still of the whole: concept A's side (south-east, high)
    k.preview_materials()
    sc, cam = k.still_setup(1600, 1000, lens=40)
    k.neutral_light(sc)
    cam.data.clip_end = 2000
    k.aim(cam, k.at((0, 14, 40)), 35, 22, 125)
    out = os.path.join(HERE, "stills", "ct_all_south_east.png")
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    print("[ct assemble] still", out, flush=True)


if __name__ == "__main__":
    main()
