"""Z3 grey box reference (R1098, ct-upper): the builder's colliders and pivots of the zone (BellLoft, Bell, Louvres,
Top, Hammers, Dial, Hand, Bridge), read off the constants in ct_z3_common - for overlay checks only (never exported).

    blender -b --factory-startup --python ct_z3_ref.py        (saves ct_z3_ref.blend)
    import ct_z3_ref; ct_z3_ref.build()                       (into the open scene: collection "Z3 ref grey box")
"""
import math, os, sys
import bpy, bmesh
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ct_z3_common import *   # noqa: E402,F401,F403
import ct_z3_common as z3    # noqa: E402


def _mat(name, rgba):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = rgba
    m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = rgba
    p.inputs["Alpha"].default_value = rgba[3]
    try:
        m.surface_render_method = "BLENDED"
    except AttributeError:
        pass
    return m


def build(alpha=.35):
    col = collection("Z3 ref grey box")
    mats = {"climb": _mat("ref climb", (1, .45, .1, alpha)), "noclimb": _mat("ref noclimb", (.3, .35, .5, alpha)),
            "floor": _mat("ref floor", (.6, .6, .6, alpha)), "rest": _mat("ref rest", (.2, .8, .3, alpha)),
            "mover": _mat("ref mover", (.6, .3, .9, alpha))}
    out = []

    def bx(name, x0, x1, y0, y1, z0, z1, kind):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)) @
                            Matrix.Diagonal((x1 - x0, y1 - y0, z1 - z0, 1)), verts=bm.verts)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("REF " + name, me)
        me.materials.append(mats[kind])
        col.objects.link(o)
        out.append(o)
        return o

    # the bell loft
    for i, (a, b, c, d) in enumerate(BEAMS):
        bx("walked beam %d" % i, a, b, c, d, BeamY - BeamDeep, BeamY, "climb")
    nz0, ex0 = FrameZ1 - BeamW, FrameX1 - BeamW
    bx("north beam", FrameX0 + BeamW, FrameX1, nz0, FrameZ1, BeamY - BeamDeep, BeamY + 1.8, "noclimb")
    bx("east beam", ex0, FrameX1, FrameZ0 + BeamW, nz0, BeamY - BeamDeep, BeamY + 1.8, "noclimb")
    bx("bracket", BracketX0, BracketX1, Z0, BracketZ1, BeamY - .5, BeamY, "rest")
    for d, z0_, h in ((BellD, BellMouth, 2.0), (BellD - .8, BellMouth + 2.0, 1.6), (BellD - 1.8, BellMouth + 3.6, 1.0)):
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=32, radius1=d / 2, radius2=d / 2, depth=h)
        bmesh.ops.translate(bm, verts=bm.verts, vec=(BellX, BellZ, z0_ + h / 2))
        me = bpy.data.meshes.new("bell part")
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("REF great bell part", me)
        me.materials.append(mats["noclimb"])
        col.objects.link(o)
        out.append(o)
    # the louvres' face (held while open)
    bx("louvres face", LouvreX0, LouvreX1, Z0, LouvreZ1, BeamY, TopY, "climb")
    # the top
    bx("south walk W", X0, LouvreX0, Z0, WalkZ1, TopY - .5, TopY, "floor")
    bx("south walk by louvres", LouvreX0, LouvreX1, TopGapZ1, WalkZ1, TopY - .5, TopY, "floor")
    bx("south walk E", LouvreX1, X1, Z0, WalkZ1, TopY - .5, TopY, "floor")
    bx("north walk", X0, X1, NorthWalkZ0, Z1, TopY - .5, TopY, "floor")
    for kk in range(Rows - 1):
        y0 = row_start(kk) + LeverL
        bx("row beam %d" % (kk + 1), -WellHalf, WellHalf, y0, y0 + RowBeam, TopY - .6, TopY, "rest")
    for s in (-1, 1):
        xa = -WellHalf - .3 if s < 0 else WellHalf
        far0, far1 = (X0, -WellHalf) if s < 0 else (WellHalf, X1)
        bx("kerb", xa, xa + .3, WalkZ1, NorthWalkZ0, TopY - .6, WallTop, "noclimb")
        bx("south rail", far0, far1, WalkZ1 - .15, WalkZ1, TopY, WallTop, "noclimb")
        bx("north rail", far0, far1, NorthWalkZ0, NorthWalkZ0 + .15, TopY, WallTop, "noclimb")
    bx("net", -WellHalf, WellHalf, WalkZ1, NorthWalkZ0, NetY - .2, NetY, "noclimb")
    for row in range(Rows):
        for x in LeverX:
            y0 = row_start(row)
            bx("lever", x - LeverW / 2, x + LeverW / 2, y0, y0 + LeverL, TopY - LeverThick, TopY, "mover")
    # the dial
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=DialR, radius2=DialR, depth=DialFace)
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0, DialZ0 + DialFace / 2, DialY)) @ Matrix.Rotation(math.pi / 2, 4, "X"), verts=bm.verts)
    me = bpy.data.meshes.new("dial")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("REF dial", me)
    me.materials.append(mats["noclimb"])
    col.objects.link(o)
    out.append(o)
    for kk in range(Ledges):
        nx, ny = numeral(kk)
        bx("ledge %d" % kk, nx - LedgeHalf, nx + LedgeHalf, DialZ0, LedgeZ1, ny - LedgeThick, ny, "rest")
    bx("north wall (way out over XII)", -NoonHalf, NoonHalf, Z1, DialZ0, -2.5, TopY, "floor")
    # the bridge
    bx("porch", PorchX0, PorchX1, LedgeZ1, PorchZ1, BridgeY - .5, BridgeY, "floor")
    bx("porch W wall", PorchX0 - .2, PorchX0, LedgeZ1, PorchZ1, BridgeY - .5, PorchEave, "noclimb")
    bx("porch E wall", PorchX1, PorchX1 + .2, LedgeZ1, PorchZ1, BridgeY - .5, PorchEave, "noclimb")
    bx("gate W wall", BridgeX0 - .2, BridgeX0, PorchZ1, GateZ1, BridgeY - 1, GateTop, "noclimb")
    bx("gate E wall", BridgeX1, BridgeX1 + .2, PorchZ1, GateZ1, BridgeY - 1, GateTop, "noclimb")
    bx("gate S wall", PorchX1, BridgeX1, PorchZ1, PorchZ1 + .3, BridgeY, GateTop, "noclimb")
    bx("gate S wall over porch", BridgeX0, PorchX1, PorchZ1, PorchZ1 + .3, PorchEave, GateTop, "noclimb")
    bx("gate N wall over arch", BridgeX0, BridgeX1, GateZ1 - .3, GateZ1, BridgeY + 3.5, GateTop, "noclimb")
    bx("bridge deck", BridgeX0, BridgeX1, PorchZ1, ExitZ, BridgeY - 1, BridgeY, "floor")
    bx("bridge rail W", BridgeX0 - .2, BridgeX0, GateZ1, ExitZ, BridgeY, BridgeY + Rail, "noclimb")
    bx("bridge rail E", BridgeX1, BridgeX1 + .2, GateZ1, ExitZ, BridgeY, BridgeY + Rail, "noclimb")

    # roofs (slabs): porch, gate tower
    def slab(name, a, b, length, thick, y_mid):
        (ax, az), (bxx, bz) = a, b
        d = Vector((bxx - ax, 0, bz - az))
        L = d.length
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        ang = math.atan2(bz - az, bxx - ax)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(((ax + bxx) / 2, y_mid, (az + bz) / 2)) @ Matrix.Rotation(-ang, 4, "Y") @
                            Matrix.Diagonal((L, length, thick, 1)), verts=bm.verts)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("REF " + name, me)
        me.materials.append(mats["noclimb"])
        col.objects.link(o)
        out.append(o)
    mid, pz, gz = (PorchX0 + PorchX1) / 2, (LedgeZ1 + PorchZ1) / 2, (PorchZ1 + GateZ1) / 2
    slab("porch eave W", (PorchX0 - .2, PorchEave), (mid, PorchRidge), PorchZ1 - LedgeZ1, .15, pz)
    slab("porch eave E", (PorchX1 + .2, PorchEave), (mid, PorchRidge), PorchZ1 - LedgeZ1, .15, pz)
    ridge = (BridgeX0 + BridgeX1) / 2
    slab("gate roof W", (BridgeX0 - .2, GateTop), (ridge, GateRidge), GateZ1 - PorchZ1, .25, gz)
    slab("gate roof E", (BridgeX1 + .2, GateTop), (ridge, GateRidge), GateZ1 - PorchZ1, .25, gz)
    for o in out:
        o.display_type = "WIRE"
    return col, out


if __name__ == "__main__":
    fresh()
    build()
    save("ct_z3_ref")
    print("[ct_z3_ref] saved")
