"""Z2_A03 timber rail: one post where two bays meet (R1080 12-13, the user "남은 모델링 작업 이어가"; NOTES '3D 결과': "칸
이음마다 기둥이 둘 겹침" - every joint of a run showed two posts side by side, each bay bringing its own pair).

Each post (with its cap, collar and the collar's rivets) is squeezed to half its width against the bay's end, so the two
halves of neighbouring bays meet as one post on the joint; the three rails run on into it and the iron plates where the
rails meet a post slide along with it. The bay keeps its 2.02 m length and its look from the front; it is symmetric, so it
needs no turn in FlagDrillYardDressing.Z2Run. A run's two ends get a slimmer (half) post.

The make script (Z2_A03_timber_rail/make_Z2_A03_timber_rail.py) needs the asset picture, which is not on every PC: this
works on the game's FBX instead and is safe to run once on a fresh make's output (a second run would halve the posts again:
it refuses when the posts are already half).

  blender -b --factory-startup --python z2_a03_joined_posts.py -- <in.fbx> <out.fbx>
"""
import math
import sys

import bmesh
import bpy

END = 1.01          # the bay's half length (the cap's outer face)
POST_IN = 0.80      # an island whose inner side is past this belongs to a post
PLATE = (0.66, 0.83)
RAIL_END = 0.91


def islands(bm):
    seen, out = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, comp = [v], []
        seen.add(v.index)
        while stack:
            a = stack.pop()
            comp.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in seen:
                    seen.add(b.index)
                    stack.append(b)
        out.append(comp)
    return out


def main():
    a = sys.argv[sys.argv.index('--') + 1:]
    src, dst = a[0], a[1]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    ob = next(o for o in bpy.data.objects if o.type == 'MESH')
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    moved = {'post': 0, 'plate': 0, 'rail': 0}
    for comp in islands(bm):
        xs = [v.co.x for v in comp]
        lo, hi = min(xs), max(xs)
        s = 1.0 if (lo + hi) > 0 else -1.0
        inner = min(abs(lo), abs(hi))
        if lo < -0.5 and hi > 0.5:                       # a rail: its ends into the post
            for v in comp:
                if abs(v.co.x) > RAIL_END - 0.01:
                    v.co.x = math.copysign(END - 0.06, v.co.x)
            moved['rail'] += 1
        elif inner >= POST_IN:                            # post, cap, collar, collar rivets: squeezed against the end
            if len(comp) >= 50 and max(abs(lo), abs(hi)) - inner < 0.12 and inner > 0.9:
                raise SystemExit('z2_a03_joined_posts: the posts are already half - not run twice')
            for v in comp:
                x = END - (END - abs(v.co.x)) * 0.5
                # the joint side made flat (its bevel spread out to the end, 3 mm past it): the neighbour's half meets it
                # face to face, so the two read as one post with one cap, not two with a groove between
                if len(comp) >= 50 and x > END - 0.03:
                    x = END + 0.003
                v.co.x = s * x
            moved['post'] += 1
        elif PLATE[0] <= inner and max(abs(lo), abs(hi)) <= PLATE[1]:   # a plate or its rivets: along with the post
            for v in comp:
                v.co.x += s * 0.095
            moved['plate'] += 1
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    print('z2_a03_joined_posts:', moved)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, path_mode='RELATIVE', apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE')


main()
