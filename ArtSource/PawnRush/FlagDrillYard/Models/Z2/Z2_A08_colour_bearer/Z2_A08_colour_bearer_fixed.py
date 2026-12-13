"""Z2_A08_colour_bearer_fixed.py - the colour bearer's model fixes, run by ../z2_source_from_rigged.py before rigging.

R1080 (12-13, "기물 전체를 다듬어"): the kit built the pole down to the ground right in front of the toes, so the legs
could not step (and the pole's foot dragged along the walk at 1.8 m/s). A colour is carried, not leaned on: the pole now
stops 0.18 m under the lower fist (its butt at 0.80 m, a little below the belt) with a closed end. (Repainting the pole
gold in the texture was tried and dropped: the kit's pole is already a warm tan and the repaint streaked.)
"""
import bmesh
from mathutils import Vector

POLE_XY = Vector((0.015, -0.395))     # the pole's axis (m, the kit model's frame), measured off the mesh
POLE_R = 0.075                        # take everything within this of the axis
CUT_Z = 0.80                          # the pole's new butt


def fix(ob):
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    on_pole = lambda v: (Vector((v.co.x, v.co.y)) - POLE_XY).length < POLE_R
    gone = [v for v in bm.verts if v.co.z < CUT_Z and on_pole(v)]
    bmesh.ops.delete(bm, geom=gone, context='VERTS')
    # close the cut: the open edge ring round the pole's end becomes a fan on its centre
    edges = [e for e in bm.edges if e.is_boundary and all(on_pole(v) and v.co.z < CUT_Z + 0.15 for v in e.verts)]
    if edges:
        uv = bm.loops.layers.uv.active
        ring = {v for e in edges for v in e.verts}
        res = bmesh.ops.holes_fill(bm, edges=edges, sides=0)
        faces = res.get('faces', [])
        if uv is not None and faces:
            # the cap takes the pole's own texels (the average of the ring's)
            us = [lp[uv].uv.copy() for v in ring for lp in v.link_loops if lp.face not in faces]
            if us:
                mean = sum(us, Vector((0, 0))) / len(us)
                for fc in faces:
                    for lp in fc.loops:
                        lp[uv].uv = mean
        for v in ring:                 # square the end off at the cut
            v.co.z = CUT_Z
    bm.to_mesh(me)
    bm.free()
    me.update()
    print('Z2_A08 fix: pole cut at %.2f m (%d vertices off, %d edges capped)' % (CUT_Z, len(gone), len(edges)))

