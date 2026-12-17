# G3 the restorer's seesaw scaffold (물감통 시소 비계, pg-air) - precise part models for the portrait gallery's ③,
# one part at a time, each checked against its PG_A08 / A13 sheet cell (stills/g3/ref) before the next.
#
#   blender -b --factory-startup --python pg_g3_scaffold.py -- [part] [version]      (part: tower)
#
# Frame: Blender metres, Z up. The bridge's own frame (PortraitGalleryBuilder.Crossing): Blender X = Unity local x
# (across the bridge), Blender Y = Unity local z (along the way, east end -Y .. west end +Y). The tower's origin is the
# hall floor under the seesaw's pivot; the plank's top (the walking face and the turning axis) is at +9.5.
# Measures from the code (PortraitGalleryBuilder.ScaffoldBridge, PortraitGalleryTimes):
#   the grey box's trestle is four 0.15 poles at +-0.5 (pictures, floor .. 9.1) and an axle across x at 9.18;
#   the plank is 10.4 x 2.2 x 0.2 (|x| <= 1.1) turning about 9.5 up to 12 degrees -> over the tower its underside comes
#   down 0.21 m per metre from the pivot: at the tower's edge (|y| 1.5) it reaches 8.98.
# The user (12-11, after v3): "시트처럼 넓게" - the tower is drawn at the sheet's proportions: square bays 3 m wide (three
# bays to the 9 m top), chunky members. It is a picture (no collider). It now reaches x -1.5, so the portrait being
# restored (grey box: plane x -0.6 from y +0.43) must start at y >= +1.65 - moved by the dressing, not the builder.
# Material slots use PLAN 2-2 names ("PG | wood", "PG | iron", "PG | brass"); the preview shaders are stand-ins until
# G0's library (pg-floor) exists.
import bpy, bmesh, math, os, sys
from mathutils import Vector, Euler, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
STILLS = os.path.join(HERE, "stills", "g3")

PIVOT_Z = 9.5           # the plank's top = the turning axis
PLANK_UNDER = 9.3       # the plank's underside at the pivot
PLANK_HALF = 1.1        # the plank's half width
POLE = 1.26             # the posts' centres
POST = 0.48             # post section (the sheet: a fifth of the tower's width)
OUT = POLE + POST / 2   # 1.50, the posts' outer faces
TOP = 8.89              # posts' tops (under the plank picture's 12 degree sweep at the corners; 8.95 until the plank, v2)
DECK_TOP = 8.58         # the deck's top (the posts stand 0.37 proud, as in the sheet)
DECK_T = 0.14
LEDGER_H, LEDGER_D = 0.38, 0.30
BAYS = (1.05, 3.45, 5.85, 8.25)   # ledger centres: three bays of 2.45 m (the top one under the deck, the bottom one's plates clear of the shoes)
AXLE_Z = 9.40           # the axle runs through the plank's middle (0.1 off the turning line: 2 cm at 12 degrees)
CHEEK_X = 1.365         # the pillow blocks stand just outside the plank's sides


# ------------------------------------------------------------------ materials (slot names fixed, preview shading only)

def _bsdf(m):
    m.use_nodes = True
    return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def mat_wood():
    """Honey wood like A08: long soft grain streaks along each member (the UVs' U runs along the member), light warm
    orange with darker streaks, satin."""
    m = bpy.data.materials.get("PG | wood") or bpy.data.materials.new("PG | wood")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    uv = nt.nodes.new("ShaderNodeUVMap")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (0.35, 1.5, 1.0)          # stretched along the member
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.wave_type = 'BANDS'
    wave.bands_direction = 'Y'                                   # streaks run along U
    wave.inputs["Scale"].default_value = 0.9
    wave.inputs["Distortion"].default_value = 2.5
    wave.inputs["Detail"].default_value = 1.5
    wave.inputs["Detail Scale"].default_value = 1.2
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 3.0
    mix = nt.nodes.new("ShaderNodeMath")
    mix.operation = 'MULTIPLY_ADD'
    mix.inputs[1].default_value = 0.8
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    e0, e1 = ramp.color_ramp.elements
    e0.position, e0.color = 0.0, (0.62, 0.23, 0.03, 1)        # grain streak
    e1.position, e1.color = 0.85, (0.82, 0.33, 0.042, 1)       # honey (A08)
    mid = ramp.color_ramp.elements.new(0.55)
    mid.color = (0.74, 0.28, 0.034, 1)
    l = nt.links
    l.new(uv.outputs["UV"], mp.inputs["Vector"])
    l.new(mp.outputs["Vector"], wave.inputs["Vector"])
    l.new(mp.outputs["Vector"], noise.inputs["Vector"])
    l.new(wave.outputs["Fac"], mix.inputs[0])
    l.new(noise.outputs["Fac"], mix.inputs[2])
    mix.inputs[2].default_value = 0.0
    sub = nt.nodes.new("ShaderNodeMath")
    sub.operation = 'MULTIPLY'
    sub.inputs[1].default_value = 0.7
    l.new(mix.outputs[0], sub.inputs[0])
    l.new(sub.outputs[0], ramp.inputs["Fac"])
    l.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.52
    l.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return m


def mat_iron():
    """Gunmetal like A08's plates: dark grey, soft highlights on the rounded edges."""
    m = bpy.data.materials.get("PG | iron") or bpy.data.materials.new("PG | iron")
    b = _bsdf(m)
    nt = m.node_tree
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 18.0
    noise.inputs["Detail"].default_value = 8.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.35, (0.12, 0.11, 0.10, 1)   # worn, warm gunmetal
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.70, (0.21, 0.19, 0.18, 1)
    nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Metallic"].default_value = 0.75
    b.inputs["Roughness"].default_value = 0.40
    return m


def mat_brass():
    m = bpy.data.materials.get("PG | brass") or bpy.data.materials.new("PG | brass")
    b = _bsdf(m)
    b.inputs["Base Color"].default_value = (0.86, 0.55, 0.16, 1)
    b.inputs["Metallic"].default_value = 1.0
    b.inputs["Roughness"].default_value = 0.28
    return m


def _worn_metal(name, base_lo, base_hi, rust_lo, rust_hi, metallic, rough, scale=1.0, rust_amt=0.5, streaks=True):
    """A weathered metal for small props: object-space mottling between two tones, vertical scratches and drip
    streaks, rust blooms (noise masked to the lower part and the crevices), grime in the crevices (AO), and rough
    matte rust against a smoother worn metal."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    L = nt.links
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (scale, scale, scale)
    L.new(tc.outputs["Object"], mp.inputs["Vector"])
    # mottled base
    n1 = nt.nodes.new("ShaderNodeTexNoise")
    n1.inputs["Scale"].default_value = 22.0
    n1.inputs["Detail"].default_value = 10.0
    n1.inputs["Roughness"].default_value = 0.62
    L.new(mp.outputs["Vector"], n1.inputs["Vector"])
    r1 = nt.nodes.new("ShaderNodeValToRGB")
    r1.color_ramp.elements[0].position, r1.color_ramp.elements[0].color = 0.32, (*base_lo, 1)
    r1.color_ramp.elements[1].position, r1.color_ramp.elements[1].color = 0.72, (*base_hi, 1)
    L.new(n1.outputs["Fac"], r1.inputs["Fac"])
    col = r1.outputs["Color"]
    # vertical scratches / streaks: noise squashed across, long up and down
    if streaks:
        mps = nt.nodes.new("ShaderNodeMapping")
        mps.inputs["Scale"].default_value = (scale * 60, scale * 60, scale * 2.5)
        L.new(tc.outputs["Object"], mps.inputs["Vector"])
        ns = nt.nodes.new("ShaderNodeTexNoise")
        ns.inputs["Scale"].default_value = 1.0
        ns.inputs["Detail"].default_value = 4.0
        L.new(mps.outputs["Vector"], ns.inputs["Vector"])
        rs = nt.nodes.new("ShaderNodeValToRGB")
        rs.color_ramp.elements[0].position, rs.color_ramp.elements[0].color = 0.40, (0, 0, 0, 1)
        rs.color_ramp.elements[1].position, rs.color_ramp.elements[1].color = 0.75, (1, 1, 1, 1)
        L.new(ns.outputs["Fac"], rs.inputs["Fac"])
        mix_s = nt.nodes.new("ShaderNodeMix")
        mix_s.data_type = 'RGBA'
        mix_s.blend_type = 'OVERLAY'
        mix_s.inputs["Factor"].default_value = 0.16
        L.new(col, mix_s.inputs[6])
        L.new(rs.outputs["Color"], mix_s.inputs[7])
        col = mix_s.outputs[2]
    # rust: large blotches, more of it low down and in the crevices
    nr = nt.nodes.new("ShaderNodeTexNoise")
    nr.inputs["Scale"].default_value = 9.0
    nr.inputs["Detail"].default_value = 12.0
    nr.inputs["Roughness"].default_value = 0.7
    L.new(mp.outputs["Vector"], nr.inputs["Vector"])
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    L.new(tc.outputs["Object"], sep.inputs["Vector"])
    low = nt.nodes.new("ShaderNodeMapRange")                  # 1 at the foot .. 0 near the top
    low.inputs["From Min"].default_value, low.inputs["From Max"].default_value = 0.0, 0.34
    low.inputs["To Min"].default_value, low.inputs["To Max"].default_value = 0.22, -0.05
    L.new(sep.outputs["Z"], low.inputs["Value"])
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.03
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = 'SUBTRACT'
    inv.inputs[0].default_value = 1.0
    L.new(ao.outputs["AO"], inv.inputs[1])
    add1 = nt.nodes.new("ShaderNodeMath")
    add1.operation = 'ADD'
    L.new(nr.outputs["Fac"], add1.inputs[0])
    L.new(low.outputs["Result"], add1.inputs[1])
    add2 = nt.nodes.new("ShaderNodeMath")
    add2.operation = 'MULTIPLY_ADD'
    L.new(inv.outputs["Value"], add2.inputs[0])
    add2.inputs[1].default_value = 0.6
    L.new(add1.outputs["Value"], add2.inputs[2])
    mask = nt.nodes.new("ShaderNodeMapRange")
    t0 = 0.78 - 0.18 * rust_amt
    mask.inputs["From Min"].default_value, mask.inputs["From Max"].default_value = t0, t0 + 0.08
    L.new(add2.outputs["Value"], mask.inputs["Value"])
    rr = nt.nodes.new("ShaderNodeValToRGB")
    rr.color_ramp.elements[0].position, rr.color_ramp.elements[0].color = 0.3, (*rust_lo, 1)
    rr.color_ramp.elements[1].position, rr.color_ramp.elements[1].color = 0.7, (*rust_hi, 1)
    L.new(n1.outputs["Fac"], rr.inputs["Fac"])
    mix_r = nt.nodes.new("ShaderNodeMix")
    mix_r.data_type = 'RGBA'
    L.new(mask.outputs["Result"], mix_r.inputs["Factor"])
    L.new(col, mix_r.inputs[6])
    L.new(rr.outputs["Color"], mix_r.inputs[7])
    # grime in the crevices
    mix_g = nt.nodes.new("ShaderNodeMix")
    mix_g.data_type = 'RGBA'
    mix_g.blend_type = 'MULTIPLY'
    gm = nt.nodes.new("ShaderNodeMath")
    gm.operation = 'MULTIPLY'
    L.new(inv.outputs["Value"], gm.inputs[0])
    gm.inputs[1].default_value = 0.8
    L.new(gm.outputs["Value"], mix_g.inputs["Factor"])
    L.new(mix_r.outputs[2], mix_g.inputs[6])
    mix_g.inputs[7].default_value = (0.25, 0.2, 0.16, 1)
    L.new(mix_g.outputs[2], b.inputs["Base Color"])
    # rust is matte and not metal
    met = nt.nodes.new("ShaderNodeMapRange")
    met.inputs["To Min"].default_value, met.inputs["To Max"].default_value = metallic, 0.1
    L.new(mask.outputs["Result"], met.inputs["Value"])
    L.new(met.outputs["Result"], b.inputs["Metallic"])
    rg = nt.nodes.new("ShaderNodeMapRange")
    rg.inputs["To Min"].default_value, rg.inputs["To Max"].default_value = rough, 0.85
    L.new(mask.outputs["Result"], rg.inputs["Value"])
    L.new(rg.outputs["Result"], b.inputs["Roughness"])
    return m


def mat_pail_iron():
    """The paint buckets' iron (A08 cell 4): warmer and lighter than the tower's gunmetal, scratched, rust blooming
    at the foot and the seams. Exported to the 'PG | iron' slot's look as a preview until G0's library."""
    return _worn_metal("PG | iron (pail)", (0.24, 0.20, 0.16), (0.40, 0.35, 0.29), (0.22, 0.10, 0.04), (0.38, 0.18, 0.07),
                       0.8, 0.38, 1.0, 0.45)


def mat_grip_wood():
    """The bail's grip: the sheet's darker, oiled brown wood (a copy of the wood look, darker ramp)."""
    m = mat_wood().copy()
    m.name = "PG | wood (grip)"
    ramp = next(n for n in m.node_tree.nodes if n.type == "VALTORGB")
    cols = ((0.26, 0.08, 0.016), (0.36, 0.12, 0.024), (0.42, 0.15, 0.03))
    for e, c in zip(ramp.color_ramp.elements, cols):
        e.color = (*c, 1)
    return m


def mat_pail_brass():
    """The buckets' brass band: warm gold with dark tarnish in the crevices and a little verdigris-brown bloom."""
    return _worn_metal("PG | brass (pail)", (0.62, 0.36, 0.08), (0.90, 0.60, 0.18), (0.16, 0.12, 0.05), (0.30, 0.22, 0.08),
                       1.0, 0.30, 1.0, 0.25, streaks=False)


# ------------------------------------------------------------------ mesh helpers (every mesh gets grain UVs)

def _grain_uvs(bm, axis):
    """U along `axis` (the member's length), V across the face: wood streaks follow the member."""
    A = Vector(axis).normalized()
    lay = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        if abs(n.dot(A)) > 0.7:                    # end grain: a small patch
            t = n.cross(Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))).normalized()
            s = n.cross(t)
            for lp in f.loops:
                lp[lay].uv = (lp.vert.co.dot(t) * .3, lp.vert.co.dot(s) * .3)
        else:
            B = n.cross(A).normalized()
            for lp in f.loops:
                lp[lay].uv = (lp.vert.co.dot(A), lp.vert.co.dot(B))


def _link(name, bm, mat, coll, axis=(0, 0, 1)):
    bm.normal_update()
    _grain_uvs(bm, axis)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    if mat:
        me.materials.append(mat)
    (coll or bpy.context.scene.collection).objects.link(ob)
    return ob


# Lightening (pg-air 12-13; the user "모양이 바뀌지 않는 선에서 경량화"): every G-made part of G3 / G4 / G5 / G8 rounds
# its edges in at most BOX_SEGS_MAX steps, its round bars in sides by their size, its bolt heads in fewer facets - the
# shape at the bevel's few centimetres did not change in the before / after stills (stills/lite/). PG_LIGHT=0 in the
# environment builds them as before (for those stills).
LIGHT = os.environ.get("PG_LIGHT", "1") != "0"
BOX_SEGS_MAX = 2 if LIGHT else 99


def cyl_sides(r, segs):
    """A round bar's sides: as asked, but no more than its size needs (8 for a bolt, ~12 at 10 cm, 24 at 20 cm)."""
    return segs if not LIGHT else max(8, min(segs, int(round(r * 120))))


def dome_facets(r):
    return (16, 8) if not LIGHT else (max(8, min(16, int(round(r * 220)))), 5)


def box(name, size, at, bevel=0.015, segs=2, mat=None, coll=None, rot=(0, 0, 0)):
    segs = min(segs, BOX_SEGS_MAX)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segs, profile=0.5, affect='EDGES')
    R = Euler(rot).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=R, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(at), verts=bm.verts)
    k = max(range(3), key=lambda i: size[i])
    axis = R.to_3x3() @ Vector([1 if i == k else 0 for i in range(3)])
    return _link(name, bm, mat, coll, axis)


def cyl(name, axis, r, length, at, segs=20, bevel=0.0, mat=None, coll=None):
    segs = cyl_sides(r, segs)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=length)
    if bevel > 0:
        caps = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-6]
        bmesh.ops.bevel(bm, geom=caps, offset=bevel, segments=2, profile=0.5, affect='EDGES')
    rot = {'X': (0, math.pi / 2, 0), 'Y': (math.pi / 2, 0, 0), 'Z': (0, 0, 0)}[axis]
    bmesh.ops.transform(bm, matrix=Euler(rot).to_matrix().to_4x4(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(at), verts=bm.verts)
    return _link(name, bm, mat, coll, {'X': (1, 0, 0), 'Y': (0, 1, 0), 'Z': (0, 0, 1)}[axis])


def dome(name, at, normal, r, mat, coll, height=0.55):
    """A domed bolt head (a squashed half sphere) on a face, its flat side on the face."""
    bm = bmesh.new()
    u, v_ = dome_facets(r)
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v_ * 2, radius=r)
    for v in list(bm.verts):
        if v.co.z < -1e-6:
            v.co.z = 0.0
        v.co.z *= height
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    n = Vector(normal).normalized()
    q = Vector((0, 0, 1)).rotation_difference(n)
    bmesh.ops.transform(bm, matrix=q.to_matrix().to_4x4(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(at), verts=bm.verts)
    return _link(name, bm, mat, coll, n)


def strut(name, a, b, w, t, normal, mat, coll, bevel=0.012):
    """A plank from point a to point b, w wide in the face, t thick along `normal` (the face's outward axis)."""
    a, b, n = Vector(a), Vector(b), Vector(normal).normalized()
    d = b - a
    L = d.length
    x = d.normalized()
    y = n.cross(x).normalized()
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * L, v.co.y * w, v.co.z * t))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=min(3, BOX_SEGS_MAX), profile=0.5, affect='EDGES')
    M = Matrix((x, y, n)).transposed().to_4x4()
    M.translation = (a + b) / 2
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
    return _link(name, bm, mat, coll, x)


def outline_plate(name, pts, thick, origin, u, v, mat, coll, bevel=0.02):
    """A flat plate from a 2D outline (in the u, v plane through `origin`), `thick` along u x v, edges rounded."""
    u, v = Vector(u).normalized(), Vector(v).normalized()
    n = u.cross(v)
    bm = bmesh.new()
    vs = [bm.verts.new(Vector(origin) + u * p[0] + v * p[1] - n * thick / 2) for p in pts]
    f = bm.faces.new(vs)
    bm.normal_update()
    if f.normal.dot(n) < 0:
        f.normal_flip()
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    moved = [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=n * thick, verts=moved)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    sharp = [e for e in bm.edges if e.calc_face_angle(0) > math.radians(40)]
    bmesh.ops.bevel(bm, geom=sharp, offset=bevel, segments=min(3, BOX_SEGS_MAX), profile=0.5, affect='EDGES', clamp_overlap=True)
    return _link(name, bm, mat, coll, v)


def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    return ob


# ------------------------------------------------------------------ part 1: the scaffold tower (A08 cell 1)

def pillow_block(P, side, wood, iron, brass, coll):
    """One pillow block as in A08's: a chamfered iron base plate with four domed bolts; two thick cheeks across the
    axle, each with flared feet and a round top; the brass axle through both, a little proud."""
    x0 = side * CHEEK_X
    # a timber bolster on the deck lifts the block so it keeps the sheet's squat shape under the plank-high axle
    P.append(box("pillow bolster", (0.70, 1.30, 0.30), (x0 + side * .02, 0, DECK_TOP + .15), 0.05, 4, wood, coll))
    base_z = DECK_TOP + 0.30
    P.append(box("pillow plate", (0.66, 1.14, 0.08), (x0, 0, base_z + .04), 0.03, 3, iron, coll))
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.append(dome("pillow plate bolt", (x0 + sx * .24, sy * .47, base_z + .08), (0, 0, 1), .05, iron, coll, .7))
    r = 0.27                                  # the cheeks' round top about the axle
    hgt = AXLE_Z - (base_z + .08)
    # the outline: flared feet, straight sides, the round top over the axle
    pts = [(-.48, 0), (.48, 0), (.48, .07), (r, .26), (r, hgt)] + \
          [(r * math.cos(math.radians(i * 180 / 12)), hgt + r * math.sin(math.radians(i * 180 / 12))) for i in range(1, 12)] + \
          [(-r, hgt), (-r, .26), (-.48, .07)]
    for c in (-1, 1):
        cx = x0 + c * 0.165
        P.append(outline_plate("pillow cheek", pts, 0.13, (cx, 0, base_z + .08), (0, 1, 0), (0, 0, 1), iron, coll, 0.03))
    P.append(cyl("pillow axle", 'X', 0.088, 0.53, (x0 + side * .035, 0, AXLE_Z), 28, .02, brass, coll))
    P.append(cyl("pillow axle cap", 'X', 0.145, 0.05, (x0 + side * .30, 0, AXLE_Z), 28, .014, brass, coll))


def make_tower(coll):
    """The trestle under the seesaw (A08 cell 1 at its own proportions, three square bays to 8.95 m): four chunky
    honey-wood posts with grain along their length; stout ledgers framed between the posts at the bay lines, the top
    ones under the deck; one X of braces in every bay of every face; at every post / ledger meeting an iron L plate
    wrapping the post's outer corner with one domed bolt on each face; at the feet two-tier iron shoes (a wide chamfered
    base, a sleeve with a domed bolt on each face); a plank deck with the posts standing proud and a rail between the
    two back posts; the iron pillow blocks with the brass axle at both sides of the plank."""
    wood, iron, brass = mat_wood(), mat_iron(), mat_brass()
    P = []
    h = POST / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * POLE, sy * POLE
            P.append(box("post", (POST, POST, TOP - .30), (x, y, .30 + (TOP - .30) / 2), 0.06, 4, wood, coll))
            # the two-tier shoe
            P.append(box("shoe base", (POST + .22, POST + .22, 0.30), (x, y, .15), 0.06, 4, iron, coll))
            P.append(box("shoe sleeve", (POST + .10, POST + .10, 0.32), (x, y, .30 + .16), 0.04, 3, iron, coll))
            for n in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0)):
                N = Vector(n)
                P.append(dome("shoe bolt", Vector((x, y, .46)) + N * ((POST + .10) / 2), N, .08, iron, coll, .8))
    li = 2 * (POLE - h)                                          # clear span between posts
    lo = OUT - LEDGER_D / 2 - 0.04                               # ledgers a little inside the posts' faces
    for z in BAYS:
        for s in (-1, 1):
            P.append(box("ledger", (LEDGER_D, li + .04, LEDGER_H), (s * lo, 0, z), 0.05, 4, wood, coll))
            P.append(box("ledger", (li + .04, LEDGER_D, LEDGER_H), (0, s * lo, z), 0.05, 4, wood, coll))
    # braces: one X per bay per face, corner to corner between the ledgers; one passes in front of the other
    bw, bt = 0.24, 0.12
    for i in range(len(BAYS) - 1):
        z0, z1 = BAYS[i] + LEDGER_H / 2 - .02, BAYS[i + 1] - LEDGER_H / 2 + .02
        for n in (Vector((1, 0, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0)), Vector((0, -1, 0))):
            t = Vector((-n.y, n.x, 0))
            for s, depth in ((1, lo - .02), (-1, lo - .02 - bt - .01)):
                a = n * depth + t * (-s * (POLE - h + .02)) + Vector((0, 0, z0))
                b = n * depth + t * (s * (POLE - h + .02)) + Vector((0, 0, z1))
                P.append(strut("brace", a, b, bw, bt, n, wood, coll, 0.04))
    # iron L plates wrapping each post's outer corner at every ledger line, a domed bolt on each leg
    pt, pw, ph = 0.04, POST * .82, POST * 1.0
    for z in BAYS:
        for sx in (-1, 1):
            for sy in (-1, 1):
                cx, cy = sx * POLE, sy * POLE
                P.append(box("corner plate", (pt, pw, ph), (sx * (OUT + pt / 2), cy + sy * (h - pw / 2 + pt), z), 0.014, 3, iron, coll))
                P.append(box("corner plate", (pw, pt, ph), (cx + sx * (h - pw / 2 + pt), sy * (OUT + pt / 2), z), 0.014, 3, iron, coll))
                P.append(cyl("corner plate round", 'Z', pt, ph - .028, (sx * (OUT + pt / 2 - .001), sy * (OUT + pt / 2 - .001), z), 12, 0, iron, coll))
                P.append(dome("plate bolt", (sx * (OUT + pt), cy + sy * (h - pw / 2 + pt), z), (sx, 0, 0), .09, iron, coll, .8))
                P.append(dome("plate bolt", (cx + sx * (h - pw / 2 + pt), sy * (OUT + pt), z), (0, sy, 0), .09, iron, coll, .8))
    # the deck: five planks running along y between the posts' outer faces, round-edged, seams along y
    dw = 2 * OUT
    n_pl, seam = 5, 0.02
    pwid = (dw - seam * (n_pl - 1)) / n_pl
    for i in range(n_pl):
        x = -dw / 2 + pwid / 2 + i * (pwid + seam)
        dz = (0, -.006, .003, -.004, .002)[i]
        dl = (0, .02, -.015, .01, -.01)[i]
        P.append(box("deck plank", (pwid, dw - .02 + dl, DECK_T + dz), (x, 0, DECK_TOP - (DECK_T - dz) / 2), 0.04, 4, wood, coll))
    # the rail between the two back (+y) posts' proud tops
    P.append(box("deck rail", (2 * (POLE - h) + .06, 0.22, 0.18), (0, POLE, DECK_TOP + .21), 0.05, 4, wood, coll))
    for side in (-1, 1):
        pillow_block(P, side, wood, iron, brass, coll)
    return join(P, "pg_g3_scaffold_tower")


# ------------------------------------------------------------------ part 2: the seesaw plank (A08 cell 2)

SEE_L, SEE_W, SEE_T = 10.4, 2.2, 0.27     # PortraitGalleryTimes.SeeL / SeeWide; the collider is 0.2, the picture is
                                          # thicker downward (the sheet's chunky board), never higher


def make_plank(coll):
    """The seesaw plank (A08 cell 2) in its own turning frame: origin = the pivot on the walking face, X across, Y along
    (east -Y .. west +Y), Z up; the walking face is z 0 and nothing rises above it (bolt heads sit flush), nothing
    reaches past the 10.4 x 2.2 board. Three long boards side by side with staggered butt joints (like the sheet's
    seams), soft rounded edges; flush iron bolt heads at the joints; under it three cross cleats and, at its middle, the
    iron hub plates on both sides with the brass bush the tower's axle goes into."""
    wood, iron, brass = mat_wood(), mat_iron(), mat_brass()
    P = []
    n_b, seam = 2, 0.024
    bw = (SEE_W - seam * (n_b - 1)) / n_b
    # two boards, their butt joints staggered (the sheet: one board jointed at a quarter, the other near the middle)
    joints = ((-2.6, 2.6), (0.0,))
    for i in range(n_b):
        x = -SEE_W / 2 + bw / 2 + i * (bw + seam)
        cuts = [-SEE_L / 2] + list(joints[i]) + [SEE_L / 2]
        for k in range(len(cuts) - 1):
            y0, y1 = cuts[k] + (0 if k == 0 else .011), cuts[k + 1] - (0 if k == len(cuts) - 2 else .011)
            dz = ((0, -.004, -.002), (-.003, 0))[i][k]                                # a hair of unevenness, never up
            P.append(box("plank board", (bw, y1 - y0, SEE_T + dz), (x, (y0 + y1) / 2, -(SEE_T - dz) / 2 + dz), 0.06, 5, wood, coll))
            # flush bolt heads at each board end (two across the board), top at -0.002
            for yy in ((y0 + .16), (y1 - .16)):
                if abs(yy) > SEE_L / 2 - .1:
                    continue
                P.append(cyl("plank bolt", 'Z', .075, .03, (x, yy, dz - .016), 20, .012, iron, coll))   # flush head, top -0.001
    # cross cleats under the boards (kept within |x| 0.95: the tower's posts stand at |x| >= 1.02)
    for y in (-3.9, 3.9):
        P.append(box("plank cleat", (1.90, 0.26, 0.09), (0, y, -SEE_T - .045), 0.03, 3, wood, coll))
    P.append(box("plank cleat", (1.90, 0.34, 0.08), (0, 0, -SEE_T - .04), 0.03, 3, wood, coll))
    # the hub: an iron plate on each side of the plank's middle, a brass bush where the axle (z -0.1 = 9.4) goes in
    for sx in (-1, 1):
        P.append(box("hub plate", (0.022, 0.62, SEE_T - .02), (sx * (SEE_W / 2 + .011), 0, -SEE_T / 2), 0.008, 2, iron, coll))
        for yy in (-.22, .22):
            for zz in (-.05, -.15):
                P.append(dome("hub bolt", (sx * (SEE_W / 2 + .022), yy, zz), (sx, 0, 0), .022, iron, coll, .6))
        P.append(cyl("hub bush", 'X', 0.092, 0.02, (sx * (SEE_W / 2 + .028), 0, AXLE_Z - PIVOT_Z), 28, .004, brass, coll))
    return join(P, "pg_g3_seesaw_plank")


def check_plank(plank, tower):
    """The plank's own extent, and its sweep (-12 .. +12 degrees about the pivot) against the tower's vertices."""
    vs = [v.co.copy() for v in plank.data.vertices]
    xs, ys, zs = [v.x for v in vs], [v.y for v in vs], [v.z for v in vs]
    print("PLANK x %.3f..%.3f  y %.3f..%.3f  z %.3f..%.3f  tris %d" % (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs),
          sum(len(p.vertices) - 2 for p in plank.data.polygons)))
    # the plank's underside profile (lowest z in plank frame per |x| band) is approximated by its body: |x| <= 1.1,
    # z >= -0.29 (cleats). A tower vertex inside that body at any tilt is a clash (the axle / bush zone excepted).
    tv = [tower.matrix_world @ v.co for v in tower.data.vertices]
    worst = -9.0
    for step in range(-12, 13):
        a = math.radians(step)
        ca, sa = math.cos(a), math.sin(a)
        for v in tv:
            if abs(v.x) > SEE_W / 2 + .03:
                continue
            ry, rz = v.y, v.z - PIVOT_Z
            ly, lz = ry * ca + rz * sa, -ry * sa + rz * ca                     # into the plank's turning frame
            if abs(ly) > SEE_L / 2 or lz > 0:
                continue
            if ly * ly + (lz - (AXLE_Z - PIVOT_Z)) ** 2 < 0.15 ** 2:
                continue
            body = -SEE_T if (abs(v.x) > .95 or not any(abs(ly - c) < .2 for c in (-3.9, 0, 3.9))) else -SEE_T - .09
            worst = max(worst, lz - body)
    print("PLANK sweep vs tower: deepest tower point inside the plank body %.3f m (<= 0 is clear)" % worst)


# ------------------------------------------------------------------ part 3: the fixed boards and their trestle (A08 cell 3)

FIXED_FROM, FIXED_TO = 5.24, 10.74         # PortraitGalleryBuilder.FixedFrom .. half + 0.3 (into the doorstep's ledge)
TRESTLE_Y = 8.30                           # the A-frame (the grey box's pole is at 7.84, a picture): clear of the
                                           # portrait being restored (moved to y <= 7.8) and of the ledge (y >= 8.85)
TRESTLE_HEAD = 0.92, 2.25                  # the A-frame's half spread at its head and at the floor (across x)


def make_fixed(coll):
    """The west fixed board (A08 cell 3, the sawhorse bench grown to 9.5 m) in the bridge's frame (origin = the pivot
    on the walking face, z 0 = 9.5); the east one is the same model turned 180 degrees about z. On top: the two boards of
    the seesaw plank's make, 5.24 .. 10.74 along the way, 2.2 wide, flush bolts, the walking face at z 0 and nothing
    higher. Under it at y 8.3 the A-frame trestle: a head beam across under the boards with iron L brackets and domed
    bolts where the legs meet it (the sheet's), a pair of splayed legs on each side (two frames 0.6 apart along the way)
    down to iron shoes on the hall floor, ledgers and one X of braces per bay between the legs, the two frames tied by
    short rails at each ledger line."""
    wood, iron, brass = mat_wood(), mat_iron(), mat_brass()
    P = []
    # the boards: short planks laid across the way like the sheet's bench (seams across), a bolt near each end
    n_p = 10
    seam = 0.022
    pl = (FIXED_TO - FIXED_FROM - seam * (n_p - 1)) / n_p
    for i in range(n_p):
        y = FIXED_FROM + pl / 2 + i * (pl + seam)
        dz = (0, -.004, -.002, 0, -.005, -.001, -.003, 0, -.004, -.002)[i]      # never up
        dw = (0, .01, -.008, .006, 0, -.01, .008, 0, -.006, .01)[i]
        P.append(box("fixed plank", (SEE_W - .01 + min(dw, 0), pl, SEE_T + dz), (dw * .5 if dw > 0 else 0, y, -(SEE_T - dz) / 2 + dz), 0.06, 5, wood, coll))
        for x in (-SEE_W / 2 + .2, SEE_W / 2 - .2):
            P.append(cyl("fixed bolt", 'Z', .07, .03, (x, y, dz - .016), 20, .012, iron, coll))
    under = -SEE_T
    # the trestle: the head beam across under the boards
    hw, hh = 0.34, 0.30
    head_z = under - hh / 2
    P.append(box("trestle head", (2 * TRESTLE_HEAD[0] + .6, 1.0, hh), (0, TRESTLE_Y, head_z), 0.05, 4, wood, coll))
    floor_z = -PIVOT_Z
    leg = 0.40
    top_z = under - hh                                   # the legs meet the head's underside
    ys = (TRESTLE_Y - .32, TRESTLE_Y + .32)
    def leg_x(z, side):                                  # the leg's centre line across x at height z
        t = (z - floor_z) / (top_z - floor_z)
        return side * (TRESTLE_HEAD[1] + (TRESTLE_HEAD[0] - TRESTLE_HEAD[1]) * t)
    for side in (-1, 1):
        for y in ys:
            a = Vector((leg_x(floor_z + .32, side), y, floor_z + .32))
            b = Vector((leg_x(top_z + .02, side), y, top_z + .02))
            P.append(strut("trestle leg", a, b, leg, leg, (0, 1, 0), wood, coll, 0.05))
            # the iron shoe at the foot (the tower's two tiers)
            fx = leg_x(floor_z, side)
            P.append(box("shoe base", (leg + .22, leg + .22, 0.30), (fx, y, floor_z + .15), 0.06, 4, iron, coll))
            P.append(box("shoe sleeve", (leg + .10, leg + .10, 0.20), (fx, y, floor_z + .40), 0.04, 3, iron, coll))
            for n in ((1, 0, 0), (-1, 0, 0)):
                N = Vector(n)
                P.append(dome("shoe bolt", Vector((fx, y, floor_z + .40)) + N * ((leg + .10) / 2), N, .07, iron, coll, .8))
            # an iron band wrapping the leg's top and the head's end (the sheet's), domed bolts on its faces
            bx = leg_x(top_z - .25, side)
            ny = 1 if y > TRESTLE_Y else -1
            P.append(box("leg band", (leg + .07, leg + .07, 0.42), (bx, y, top_z - .25), 0.03, 3, iron, coll))
            for k in (-1, 1):
                P.append(dome("band bolt", (bx + k * leg * .25, y + ny * ((leg + .07) / 2), top_z - .25), (0, ny, 0), .055, iron, coll, .8))
            P.append(dome("band bolt", (bx + side * ((leg + .07) / 2), y, top_z - .25), (side, 0, 0), .055, iron, coll, .8))
    # ledgers across between the legs, rails tying the two frames, one X of braces per bay in each frame
    levels = [floor_z + 1.0, floor_z + 3.6, floor_z + 6.2]
    lw, ld = 0.30, 0.22
    for z in levels:
        for y in ys:
            xl, xr = leg_x(z, -1), leg_x(z, 1)
            P.append(box("trestle ledger", (xr - xl + .04, ld, lw), (0, y, z), 0.05, 4, wood, coll))
        for side in (-1, 1):
            P.append(box("trestle rail", (ld, 0.64 - leg + .06, lw * .9), (leg_x(z, side), TRESTLE_Y, z), 0.04, 3, wood, coll))
            for y in ys:                                 # iron plates at each leg / ledger meeting (outer face)
                ny = 1 if y > TRESTLE_Y else -1
                P.append(box("ledger plate", (0.36, 0.035, 0.40), (leg_x(z, side), y + ny * (leg / 2 + .018), z), 0.012, 3, iron, coll))
                P.append(dome("plate bolt", (leg_x(z, side), y + ny * (leg / 2 + .036), z), (0, ny, 0), .075, iron, coll, .8))
    bays = levels + [top_z]
    for i in range(len(bays) - 1):
        z0, z1 = bays[i] + lw / 2, bays[i + 1] - (lw / 2 if i < len(bays) - 2 else 0.05)
        for y in ys:
            ny = 1 if y > TRESTLE_Y else -1
            for s_, dy in ((1, .0), (-1, -ny * .13)):
                a = Vector((leg_x(z0, -s_) + s_ * leg * .5, y + dy, z0))
                b = Vector((leg_x(z1, s_) - s_ * leg * .5, y + dy, z1))
                P.append(strut("trestle brace", a, b, 0.22, 0.11, (0, ny, 0), wood, coll, 0.04))
    return join(P, "pg_g3_fixed_board")


def check_fixed(ob):
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    xs, ys, zs = [v.x for v in vs], [v.y for v in vs], [v.z for v in vs]
    print("FIXED x %.3f..%.3f  y %.3f..%.3f  z %.3f..%.3f  tris %d" % (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs),
          sum(len(p.vertices) - 2 for p in ob.data.polygons)))
    above = max(v.z for v in vs)
    # the plank's end (|y| 5.2) sweeps 8.42 .. 10.58: nothing of the fixed board may reach |y| < 5.24
    print("FIXED top %.4f (<= 0: nothing above the walking face); nearest to the plank's end y %.3f (>= 5.24)" % (above, min(ys)))
    # the portrait being restored (west side, plane x -0.6, to hang y 1.65 .. 7.8, z 3.0 .. 7.7 -> bridge z -6.5 .. -1.8)
    hit = [v for v in vs if abs(v.x + 0.6) < .15 and 1.65 <= v.y <= 7.8 and -6.6 <= v.z <= -1.7]
    print("FIXED points in the portrait's slab: %d" % len(hit))


# ------------------------------------------------------------------ part 4: the paint buckets (A08 cell 4)

BUCKET_R0, BUCKET_R1, BUCKET_H = 0.135, 0.158, 0.34      # the grey box's bucket is a 0.32 x 0.36 x 0.32 box
PAINT_RGB = {"blue": (0.02, 0.16, 0.80), "yellow": (1.0, 0.50, 0.006)}
# the paint running over the rim: its grid (across x down) and its smoothing (pg-air 12-13, lightening: 56 x 36 with a
# subdivision was 1.6만 triangles a bucket, 4.3만 drawn for the pair with the pail; compared from the front at
# 1.6 m wide on the pair: 40 x 26 unsmoothed keeps every finger and bead, 36 x 24 thins the blue's left finger)
TONGUE_COLS, TONGUE_ROWS, TONGUE_SUBSURF = 40, 26, 0


def mat_paint():
    """The paint slot: one material, the colour from the mesh's colour attribute "paint" (blue / yellow buckets, the
    palette's dabs) so both buckets share it. Glossy like the sheet's wet paint."""
    m = bpy.data.materials.get("PG | paint") or bpy.data.materials.new("PG | paint")
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    at = nt.nodes.new("ShaderNodeAttribute")
    at.attribute_name = "paint"
    nt.links.new(at.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.18
    b.inputs["Metallic"].default_value = 0.0
    return m


def lathe_mesh(name, prof, mat, coll, segs=40, axis=(0, 0, 1)):
    """A turned shape: prof = [(r, z), ...] from the bottom up, revolved about z."""
    bm = bmesh.new()
    rings = []
    for r, z in prof:
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            ring.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(segs):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % segs], rings[i + 1][(k + 1) % segs], rings[i + 1][k]))
    if prof[0][0] > 1e-4:
        bm.faces.new(list(reversed(rings[0])))
    if prof[-1][0] > 1e-4:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _link(name, bm, mat, coll, (0, 0, 1))


def tube(name, pts, r, mat, coll, segs=10):
    """A round wire along a polyline."""
    bm = bmesh.new()
    pts = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        u = t.cross(Vector((0, 1, 0))) if abs(t.y) < .9 else t.cross(Vector((1, 0, 0)))
        u.normalize()
        v = t.cross(u)
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * k / segs) + v * math.sin(2 * math.pi * k / segs)) * r) for k in range(segs)])
    for i in range(len(rings) - 1):
        for k in range(segs):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % segs], rings[i + 1][(k + 1) % segs], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _link(name, bm, mat, coll, pts[-1] - pts[0])


def paint_colour(ob, rgb):
    me = ob.data
    at = me.color_attributes.new("paint", 'FLOAT_COLOR', 'POINT')
    for i in range(len(me.vertices)):
        at.data[i].color = (*rgb, 1.0)


def make_bucket(coll, colour):
    """One paint bucket (A08 cell 4): a dark iron pail a little wider at the top, a rolled rim, a brass band round its
    foot and a thin one under the rim with brass rivets; the paint (the 'paint' slot, colour attribute) standing near
    the top with fat drips running down over the rim on the front; a wire bail from two brass lugs with a turned
    wooden grip. Origin: the bottom's centre (the restorer's hand holds the grip)."""
    wood, iron, brass, paint = mat_wood(), mat_pail_iron(), mat_pail_brass(), mat_paint()
    P = []
    r0, r1, H, t = BUCKET_R0, BUCKET_R1, BUCKET_H, 0.008
    def rad(z):
        return r0 + (r1 - r0) * z / H
    # the pail: outer wall up, the rolled rim, the inner wall down to the floor of the paint
    prof = [(0.0, 0.006), (r0 - .006, 0.0), (r0, 0.008)]
    prof += [(rad(z), z) for z in (0.05, 0.12, 0.2, 0.28, H - .01)]
    prof += [(r1 + .010, H - .004), (r1 + .012, H + .006), (r1 + .004, H + .012), (r1 - t, H + .004), (rad(H - .03) - t, H - .03),
             (rad(.04) - t, .04), (0.0, .04)]
    P.append(lathe_mesh("bucket pail", prof, iron, coll))
    # an iron foot ring, a little flared, then the wide brass band above it with a row of rivets (the sheet's), and a
    # thin raised hoop under the rim
    P.append(lathe_mesh("bucket foot ring", [(rad(0) + .004, 0.0), (rad(0) + .014, .006), (rad(.02) + .014, .03),
                                              (rad(.04) + .008, .042), (rad(.045) + .002, .046)], iron, coll))
    zb0, zb1 = .058, .135
    P.append(lathe_mesh("bucket band", [(rad(zb0) + .002, zb0), (rad(zb0) + .011, zb0 + .005), (rad(zb1) + .011, zb1 - .005),
                                         (rad(zb1) + .002, zb1)], brass, coll))
    for k in range(9):
        a_ = 2 * math.pi * (k + .5) / 9
        n = Vector((math.cos(a_), math.sin(a_), 0))
        zc = (zb0 + zb1) / 2
        P.append(dome("band rivet", n * (rad(zc) + .011) + Vector((0, 0, zc)), n, .011, brass, coll, .7))
    P.append(lathe_mesh("bucket hoop", [(rad(H - .07) + .001, H - .078), (rad(H - .07) + .007, H - .073), (rad(H - .06) + .007, H - .062),
                                         (rad(H - .06) + .001, H - .057)], iron, coll))
    # the paint: a slightly domed surface standing near the rim
    pr = [(0.0, H - .010), (rad(H - .02) * .6, H - .012), (rad(H - .02) - t, H - .016)]
    pz = lathe_mesh("bucket paint", pr + [(rad(H - .02) - t - .001, H - .03), (0.0, H - .03)], paint, coll)
    paint_colour(pz, PAINT_RGB[colour])
    P.append(pz)
    # the overflow: one tongue of paint welling over the front rim and running down the wall, its lower edge breaking
    # into fingers of different lengths with a fat bead at each tip (the sheet's), lying on the iron
    centre = math.radians(-100 if colour == "blue" else -85)
    half = math.radians(30 if colour == "blue" else 26)
    fingers = ((-.5, .05, .028), (.12, .19, .034), (.62, .085, .026)) if colour == "blue" else \
              ((-.55, .065, .028), (-.02, .16, .032), (.6, .04, .024))
    base_len = .05
    cols, rows = TONGUE_COLS, TONGUE_ROWS
    over = [(rad(H - .02) - t - .002, H - .016), (r1 - t + .002, H + .004), (r1 + .004, H + .014), (r1 + .014, H + .008),
            (r1 + .014, H - .004)]
    def length_at(u):                                   # u in -1..1 across the tongue
        L = base_len * max(0.0, 1 - u * u) ** .5      # the tongue's own rounded edge
        for c, extra, w in fingers:                     # each finger: a round-ended column, w its half width (u)
            d = abs(u - c) / (w * 6)
            if d < 1:
                L = max(L, base_len * .7 + extra - (w * 6 * half * r1) * (1 - (1 - d * d) ** .5))
        return L
    bm = bmesh.new()
    grid = []
    for i in range(cols + 1):
        u = -1 + 2 * i / cols
        ang = centre + u * half
        n = Vector((math.cos(ang), math.sin(ang), 0))
        L = length_at(u)
        edge = max(0.0, 1 - u ** 8)
        path = list(over)
        zend = H - .004 - L
        nrow = rows - len(over)
        for j in range(1, nrow + 1):
            z = H - .004 - L * j / nrow
            path.append((rad(z) + .009, z))
        col = []
        for j, (r_, z_) in enumerate(path):
            # thickness: tapered at the tongue's sides and rounded at each finger's tip, a bead just above the tip
            if j < len(over):
                th = .010
            else:
                f = (j - len(over) + 1) / nrow
                th = .010 * (1 - f ** 6) ** .5 + .017 * math.exp(-((f - .9) / .075) ** 2) * min(1, L / .1)
            th *= edge ** .5
            col.append(bm.verts.new(n * (r_ + th) + Vector((0, 0, z_ + (th * .5 if j < 2 else 0)))))
        grid.append(col)
    for i in range(cols):
        for j in range(len(grid[i]) - 1):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    tongue = _link("paint overflow", bm, paint, coll)
    if TONGUE_SUBSURF > 0:
        sm = tongue.modifiers.new("smooth", 'SUBSURF')
        sm.levels = TONGUE_SUBSURF
        bpy.ops.object.select_all(action='DESELECT')
        bpy.context.view_layer.objects.active = tongue
        tongue.select_set(True)
        bpy.ops.object.modifier_apply(modifier=sm.name)
    else:
        for f in tongue.data.polygons:
            f.use_smooth = True
    paint_colour(tongue, PAINT_RGB[colour])
    P.append(tongue)
    # the rolled rim: a fat round lip
    rim = []
    for k in range(65):
        a_ = 2 * math.pi * k / 64
        rim.append((math.cos(a_) * (r1 + .006), math.sin(a_) * (r1 + .006), H + .002))
    P.append(tube("bucket rim", rim, .012, iron, coll, 12))
    # the bail: two brass lugs at the sides (x), a wire arc over the top, a wooden grip in the middle
    for sx in (-1, 1):
        n = Vector((sx, 0, 0))
        P.append(cyl("bail lug", 'X', .026, .018, n * (rad(H - .065) + .012) + Vector((0, 0, H - .065)), 16, .005, iron, coll))
    arc = []
    for i in range(17):
        a = math.pi * i / 16
        arc.append((-(r1 + .02) * math.cos(a), 0, H - .06 + (0.16 + 0.03) * math.sin(a) * (1.0 if 3 < i < 13 else .95)))
    P.append(tube("bail wire", arc, .0075, iron, coll, 10))
    grip = mat_grip_wood()
    P.append(cyl("bail grip", 'X', .022, .10, (0, 0, H - .06 + .19), 18, .01, grip, coll))
    for sx in (-1, 1):
        P.append(cyl("bail grip end", 'X', .016, .01, (sx * .055, 0, H - .06 + .19), 14, .003, grip, coll))
    ob = join(P, "pg_g3_paint_bucket_%s" % colour)
    return ob


# ------------------------------------------------------------------ part 5: the long brush (A08 cell 5)

BRUSH_LEN = 3.2                       # the restorer's long brush (PLAN / design: about 3.2 m, reaching the portrait)


def mat_bristle():
    m = bpy.data.materials.get("PG | bristle") or bpy.data.materials.new("PG | bristle")
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    at = nt.nodes.new("ShaderNodeAttribute")
    at.attribute_name = "paint"
    nt.links.new(at.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.55
    return m


def loft(name, sections, mat, coll):
    """A closed loft through cross-section rings (lists of Vector, same count), capped at both ends."""
    bm = bmesh.new()
    rings = [[bm.verts.new(v) for v in ring] for ring in sections]
    n = len(rings[0])
    for i in range(len(rings) - 1):
        for k in range(n):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % n], rings[i + 1][(k + 1) % n], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _link(name, bm, mat, coll, (1, 0, 0))


def rounded_rect(x, w, t, r, seg=4):
    """A rounded-rectangle ring in the YZ plane at x: width w (y), thickness t (z), corner radius r."""
    r = min(r, w / 2 - 1e-4, t / 2 - 1e-4)
    pts = []
    for cy, cz, a0 in ((w / 2 - r, t / 2 - r, 0), (-(w / 2 - r), t / 2 - r, 90), (-(w / 2 - r), -(t / 2 - r), 180), (w / 2 - r, -(t / 2 - r), 270)):
        for k in range(seg + 1):
            a = math.radians(a0 + 90 * k / seg)
            pts.append(Vector((x, cy + r * math.cos(a), cz + r * math.sin(a))))
    return pts


def mat_handle_wood(name="PG | wood (handle)", cols=((0.10, 0.025, 0.006), (0.24, 0.07, 0.016), (0.34, 0.11, 0.03)),
                    scale=(0.6, 9.0, 9.0), along='X', grip=True):
    """Varnished hardwood with long visible grain (object space, along `along`), darker late-wood lines; the brush
    handle's (reddish brown, its varnish worn matte where the hands hold it) and, with other colours, the props'."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    L = nt.links
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = scale                     # long along the grain
    L.new(tc.outputs["Object"], mp.inputs["Vector"])
    wv = nt.nodes.new("ShaderNodeTexWave")
    wv.wave_type = 'RINGS'
    wv.inputs["Scale"].default_value = 2.2
    wv.inputs["Distortion"].default_value = 6.0
    wv.inputs["Detail"].default_value = 3.0
    wv.inputs["Detail Scale"].default_value = 1.5
    L.new(mp.outputs["Vector"], wv.inputs["Vector"])
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 3.0
    L.new(mp.outputs["Vector"], nz.inputs["Vector"])
    mx = nt.nodes.new("ShaderNodeMath")
    mx.operation = 'MULTIPLY_ADD'
    L.new(wv.outputs["Fac"], mx.inputs[0])
    mx.inputs[1].default_value = 0.75
    L.new(nz.outputs["Fac"], mx.inputs[2])
    rp = nt.nodes.new("ShaderNodeValToRGB")
    e = rp.color_ramp.elements
    e[0].position, e[0].color = 0.25, (*cols[0], 1)
    e[1].position, e[1].color = 0.85, (*cols[2], 1)
    e3 = e.new(0.6)
    e3.color = (*cols[1], 1)
    L.new(mx.outputs["Value"], rp.inputs["Fac"])
    L.new(rp.outputs["Color"], b.inputs["Base Color"])
    # varnish: glossy, worn matte in the grip zone (x 2.0 .. 3.0 from the tip)
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    L.new(tc.outputs["Object"], sep.inputs["Vector"])
    g = nt.nodes.new("ShaderNodeMapRange")
    g.interpolation_type = 'SMOOTHSTEP'
    g.inputs["From Min"].default_value, g.inputs["From Max"].default_value = 1.7, 2.2
    g.inputs["To Min"].default_value, g.inputs["To Max"].default_value = 0.26, 0.5
    L.new(sep.outputs["X"], g.inputs["Value"])
    if grip:
        L.new(g.outputs["Result"], b.inputs["Roughness"])
    else:
        b.inputs["Roughness"].default_value = 0.38
    try:
        b.inputs["Coat Weight"].default_value = 0.4
        b.inputs["Coat Roughness"].default_value = 0.15
    except KeyError:
        pass
    return m


def make_brush(coll):
    """The long flat brush (A08 cell 5) grown to 3.2 m along +x: the bristle tip at x 0, a flat brush head of cream
    bristles dipped blue at the tip (clumps of slightly different lengths), a brass ferrule with two raised ridges and
    rivets on both faces, a long flat handle swelling towards its rounded end with a hanging hole. Origin: the bristle
    tip's centre (the restorer's hands take it at 2.1 .. 2.9)."""
    wood, brass, bri, paint = mat_handle_wood(), mat_brass(), mat_bristle(), mat_paint()
    rng = __import__('random').Random(7)
    P = []
    BL, FL = 0.42, 0.22                         # bristle and ferrule length
    HL = BRUSH_LEN - BL - FL
    bw, bt = 0.30, 0.135                       # chunky like the sheet's (v6: thicker)
    # bristles: one fanned wedge, thinning to the tip, its faces combed into strands (fine grooves) and its tip edge
    # ragged; cream straw dipped blue at the tip with a ragged line between
    NS = 44                                    # samples along each long face
    def ring(xf, f):
        """Perimeter at length fraction f (0 tip .. 1 ferrule); xf(y) gives the x for each point."""
        w = bw * (1.06 - .06 * f) / 2
        t = bt * (0.38 + 0.62 * min(1.0, f * 1.6)) / 2
        pts = []
        for k in range(NS + 1):                # top face, +y .. -y
            y = w - 2 * w * k / NS
            pts.append(Vector((xf(y), y, t + .0035 * math.sin(y * 150) * (1 - .5 * f))))
        for k in range(1, 8):                  # the -y edge, rounded
            a_ = math.pi / 2 + math.pi * k / 8
            pts.append(Vector((xf(-w), -w + t * .6 * (1 + math.cos(a_)) * 0 - t * .25 * math.sin(math.pi * k / 8), t * math.sin(a_))))
        for k in range(NS + 1):                # bottom face, -y .. +y
            y = -w + 2 * w * k / NS
            pts.append(Vector((xf(y), y, -t - .0035 * math.sin(y * 150 + 1.3) * (1 - .5 * f))))
        for k in range(1, 8):
            a_ = -math.pi / 2 + math.pi * k / 8
            pts.append(Vector((xf(w), w + t * .25 * math.sin(math.pi * k / 8), t * math.sin(a_))))
        return pts
    def tip_x(y):
        return .012 * math.sin(y * 47) + .008 * math.sin(y * 113 + .7) + .02 * (2 * y / bw) ** 2
    secs = []
    NJ = 14
    for j in range(NJ + 1):
        f = j / NJ
        secs.append(ring(lambda y, f=f: tip_x(y) + (BL + .03 - tip_x(y)) * f, f))
    # round the very tip: an extra ring pulled in a little ahead of the first
    secs.insert(0, [v + Vector((-.012, 0, -v.z * .55)) for v in secs[0]])
    for sec in secs:                                       # the core sits a hair inside the strands
        for v in sec:
            v.y *= .93
            v.z *= .86
    bri_ob = loft("bristle core", secs, bri, coll)
    strands = []
    bm = bmesh.new()
    NSTR = 700
    for i in range(NSTR):
        # a root in the ferrule's mouth, spread over the wedge's cross-section (denser at the faces)
        u = rng.uniform(-1, 1)
        v = rng.choice((-1, 1)) * (1 - rng.random() ** 2.2)
        y0 = u * bw * .5 * .97
        z0 = v * bt * .5 * .95
        tipx = tip_x(y0) + rng.uniform(-.015, .03)
        # splay a little outward at the tip, a soft random wave along the hair
        ys, zs = y0 * (1.05 + rng.uniform(0, .05)), z0 * (.38 + rng.uniform(-.06, .1))
        r = rng.uniform(.0028, .0042)
        segs = 6
        ring_prev = None
        dy, dz = rng.uniform(-1, 1) * .004, rng.uniform(-1, 1) * .004
        for j in range(segs + 1):
            f = j / segs                                   # 0 at the root .. 1 at the tip
            x = (BL + .02) + (tipx - BL - .02) * f
            y = y0 + (ys - y0) * f ** 1.6 + dy * math.sin(f * math.pi)
            z = z0 + (zs - z0) * f ** 1.3 + dz * math.sin(f * math.pi)
            rr = r * (1 - .7 * f ** 2)
            ring = [bm.verts.new((x, y + rr * math.cos(a_), z + rr * math.sin(a_))) for a_ in (0, 2.094, 4.189)]
            if ring_prev:
                for k in range(3):
                    bm.faces.new((ring_prev[k], ring_prev[(k + 1) % 3], ring[(k + 1) % 3], ring[k]))
            ring_prev = ring
    st = _link("bristle strands", bm, bri, coll, (1, 0, 0))
    for ob in (bri_ob, st):
        me = ob.data
        at = me.color_attributes.new("paint", 'FLOAT_COLOR', 'POINT')
        cream, cream2, blue = Vector((0.52, 0.34, 0.12)), Vector((0.76, 0.57, 0.27)), Vector((0.02, 0.16, 0.80))
        for k, vv in enumerate(me.vertices):
            edge = 0.10 + .018 * math.sin(vv.co.y * 60) + .012 * math.sin(vv.co.y * 140 + 2) + .01 * math.sin(vv.co.z * 300)
            f = max(0.0, min(1.0, (vv.co.x - edge) / 0.045))
            straw = cream.lerp(cream2, .5 + .5 * math.sin(vv.co.y * 410 + vv.co.z * 170))
            c = blue.lerp(straw, f * f * (3 - 2 * f))
            at.data[k].color = (*c, 1.0)
        P.append(ob)
    # the ferrule: brass, slightly wider than the bristles, two ridges, three rivets a face
    fx0, fx1 = BL, BL + FL
    fw, ft = bw + .03, bt + .035
    P.append(box("ferrule", (FL, fw, ft), ((fx0 + fx1) / 2, 0, 0), 0.02, 4, brass, coll))
    for xr in (fx0 + .045, fx1 - .045):
        P.append(box("ferrule ridge", (.03, fw + .016, ft + .016), (xr, 0, 0), 0.008, 3, brass, coll))
    for zs in (1, -1):
        for yy in (-fw * .27, fw * .27):
            P.append(dome("ferrule rivet", (BL + FL / 2, yy, zs * ft / 2), (0, 0, zs), .03, brass, coll, .6))
    # the handle: a flat paddle like the sheet's - pinched neck out of the ferrule, widening into a broad flat blade
    # with a round end
    secs = []
    N = 60
    endR = 0.135                               # the round end's radius (half the blade's width)
    for j in range(N + 1):
        f = j / N
        x = fx1 - .01 + HL * f
        neck = math.exp(-((f - .035) / .03) ** 2)
        w = 0.19 + 0.06 * min(1.0, f / .2) - 0.05 * neck
        t = 0.105 - 0.012 * f
        dx = BRUSH_LEN - x                     # distance to the end
        if dx < endR:
            k = 1 - dx / endR
            w = 2 * endR * max(.04, (1 - k * k)) ** .5
            t *= .75 + .25 * max(0.0, 1 - k * k) ** .5
        secs.append(rounded_rect(x, w, t, t * .45, 4))
    handle = loft("handle", secs, wood, coll)
    # the hanging hole
    hole = cyl("hole", 'Z', 0.055, 0.2, (BRUSH_LEN - .115, 0, 0), 32, 0.0, wood, coll)
    bo = handle.modifiers.new("hole", 'BOOLEAN')
    bo.operation = 'DIFFERENCE'
    bo.object = hole
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = handle
    handle.select_set(True)
    bpy.ops.object.modifier_apply(modifier=bo.name)
    bpy.data.objects.remove(hole)
    P.append(handle)
    return join(P, "pg_g3_long_brush")


# ------------------------------------------------------------------ parts 6, 7: the palette and the stool (A08 cells 6, 7)

def _apply_bool(ob, cutter, op='DIFFERENCE'):
    m = ob.modifiers.new("b", 'BOOLEAN')
    m.operation = op
    m.object = cutter
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.data.objects.remove(cutter)


def _apply_mod(ob, kind, **kw):
    m = ob.modifiers.new("m", kind)
    for k, v in kw.items():
        setattr(m, k, v)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier=m.name)


def paint_blob(name, centre, R, H, seed, colour, paint, coll, tail_ang=0.0, tail_amt=0.0):
    """A thick squeezed dab of paint: a lobed outline, a soft dome, swirled ridges and a little peak."""
    rng = __import__('random').Random(seed)
    lob = [(rng.uniform(.05, .1), rng.randint(2, 4), rng.uniform(0, 6.28)) for _ in range(2)] + \
          [(rng.uniform(.02, .05), rng.randint(6, 13), rng.uniform(0, 6.28)) for _ in range(4)]
    bm = bmesh.new()
    NR, NA = 10, 48
    rows = []
    for i in range(NR + 1):
        rho = i / NR
        row = []
        for k in range(NA):
            a = 2 * math.pi * k / NA
            tail = tail_amt * math.exp(-((math.atan2(math.sin(a - tail_ang), math.cos(a - tail_ang))) / .32) ** 2)
            rr = R * (1 + sum(A * math.sin(n * a + ph) for A, n, ph in lob) + tail) * rho
            h = (H * (1 - rho ** 3) ** .45 + H * .18 * math.sin(a * 3 + rho * 14) * (1 - rho) * rho * 4) / (1 + 1.6 * tail)
            if i == NR:
                h = 0.0
            row.append(bm.verts.new((centre[0] + rr * math.cos(a), centre[1] + rr * math.sin(a), centre[2] + h)))
        rows.append(row)
    top = bm.verts.new((centre[0], centre[1], centre[2] + H * 1.1))
    for k in range(NA):
        bm.faces.new((top, rows[0][k], rows[0][(k + 1) % NA]))
    for i in range(NR):
        for k in range(NA):
            bm.faces.new((rows[i][k], rows[i + 1][k], rows[i + 1][(k + 1) % NA], rows[i][(k + 1) % NA]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _link(name, bm, paint, coll)
    _apply_mod(ob, 'SUBSURF', levels=1)
    paint_colour(ob, PAINT_RGB[colour])
    return ob


def mat_prop_wood():
    """The palette's and the stool's honey wood like the sheet's: warm honey with clear darker grain lines."""
    m = bpy.data.materials.get("PG | wood (prop)")
    if m:
        return m
    m = mat_wood().copy()                          # the scaffold's honey wood, grain along each member's UV U,
    m.name = "PG | wood (prop)"                    # scaled for small props and with clearer streaks
    nt = m.node_tree
    next(n for n in nt.nodes if n.type == "MAPPING").inputs["Scale"].default_value = (2.2, 9.0, 1.0)
    w = next(n for n in nt.nodes if n.type == "TEX_WAVE")
    w.inputs["Distortion"].default_value = 3.5
    w.inputs["Detail"].default_value = 2.5
    ramp = next(n for n in nt.nodes if n.type == "VALTORGB")
    els = sorted(ramp.color_ramp.elements, key=lambda e: e.position)
    for e, c in zip(els, ((0.42, 0.14, 0.02), (0.68, 0.26, 0.035), (0.80, 0.33, 0.045))):
        e.color = (*c, 1)
    els[0].position = 0.12
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Roughness"].default_value = 0.42
    return m


def make_palette(coll):
    """The painter's palette (A08 cell 6): a rounded wooden board with a thumb notch and a thumb hole, its edge
    softly rounded, two thick dabs of paint (blue, yellow). 0.56 x 0.44, 0.03 thick; origin at its centre underneath."""
    wood, paint = mat_prop_wood(), mat_paint()
    T = 0.036
    pts = []
    N = 96
    for k in range(N):
        a = 2 * math.pi * k / N
        rx, ry = .22, .28
        x, y = rx * math.cos(a), ry * math.sin(a)
        # the thumb notch: pull the outline in near angle -20 degrees
        d = (a - math.radians(12)) % (2 * math.pi)
        d = min(d, 2 * math.pi - d)
        pull = .085 * math.exp(-(d / .28) ** 2)
        x -= pull * math.cos(a)
        y -= pull * math.sin(a)
        pts.append((x, y))
    bm = bmesh.new()
    bot = [bm.verts.new((x, y, 0)) for x, y in pts]
    topv = [bm.verts.new((x, y, T)) for x, y in pts]
    bm.faces.new(list(reversed(bot)))
    bm.faces.new(topv)
    for k in range(N):
        bm.faces.new((bot[k], bot[(k + 1) % N], topv[(k + 1) % N], topv[k]))
    bmesh.ops.bevel(bm, geom=[e for e in bm.edges if len(e.link_faces) == 2 and abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-6],
                    offset=.016, segments=min(5, BOX_SEGS_MAX), profile=.5, affect='EDGES')
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    board = _link("palette board", bm, wood, coll, (1, .3, 0))
    hole = cyl("thumb hole", 'Z', .036, .2, (.11, -.10, 0), 32, 0.0, wood, coll)
    _apply_bool(board, hole)
    P = [board]
    P.append(paint_blob("palette blue", (-.02, .11, T - .002), .115, .03, 3, "blue", paint, coll, math.radians(215), .55))
    P.append(paint_blob("palette yellow", (-.06, -.12, T - .002), .105, .028, 11, "yellow", paint, coll, math.radians(250), .3))
    return join(P, "pg_g3_palette")


def make_stool(coll):
    """The painter's stool (A08 cell 7): a thick round seat of three glued boards (seams on top), its edge rounded,
    three round legs tapering a little to the foot and splayed out. Seat top at 0.46; origin on the floor."""
    wood = mat_prop_wood()
    P = []
    SH, ST, SR = 0.46, 0.085, 0.20
    bm = bmesh.new()                               # the seat, its grain running across (along x) on top and round the side
    bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=SR, radius2=SR, depth=ST)
    bmesh.ops.bevel(bm, geom=[e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-6], offset=.022,
                    segments=3, profile=.5, affect='EDGES')
    bmesh.ops.translate(bm, vec=(0, 0, SH - ST / 2), verts=bm.verts)
    seat = _link("stool seat", bm, wood, coll, (1, 0, 0))
    for yy, tilt in ((-.075, 4.0), (.06, -3.0)):
        g = box("seam", (2 * SR + .1, .005, .014), (0, yy, SH), 0.0, 1, wood, coll)
        g.rotation_euler = (0, 0, math.radians(tilt))
        _apply_bool(seat, g)
    # a short split in the end of one board (the sheet's)
    g = box("split", (.09, .004, .02), (SR - .04, .13, SH), 0.0, 1, wood, coll)
    g.rotation_euler = (0, 0, math.radians(-12))
    _apply_bool(seat, g)
    P.append(seat)
    for k in range(3):
        a = 2 * math.pi * k / 3 + math.pi / 2
        top = Vector((math.cos(a) * .11, math.sin(a) * .11, SH - ST + .01))
        foot = Vector((math.cos(a) * .175, math.sin(a) * .175, .0))
        d = top - foot
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=.031, radius2=.037, depth=d.length)
        bmesh.ops.bevel(bm, geom=[e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-6 and e.verts[0].co.z < 0],
                        offset=.014, segments=min(3, BOX_SEGS_MAX), profile=.5, affect='EDGES')
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=q.to_matrix())
        bmesh.ops.translate(bm, vec=(top + foot) / 2, verts=bm.verts)
        P.append(_link("stool leg", bm, wood, coll, d))
    return join(P, "pg_g3_stool")


# ------------------------------------------------------------------ checks against the plank's sweep

def check_tower(ob):
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    worst, worst_out = -9.0, -9.0
    t12 = math.tan(math.radians(12))
    for v in vs:
        if v.y * v.y + (v.z - AXLE_Z) ** 2 < 0.125 ** 2:
            continue                                           # the brass axle: it goes into the plank's hub
        if abs(v.x) <= PLANK_HALF + .02:                     # under the plank: below its underside at 12 degrees
            worst = max(worst, v.z - (PLANK_UNDER - abs(v.y) * t12))
        else:                                                  # beside it: only the pillow blocks may rise
            if abs(v.y) > 0.4:
                worst_out = max(worst_out, v.z - (PLANK_UNDER - abs(v.y) * t12))
    xs, ys, zs = [v.x for v in vs], [v.y for v in vs], [v.z for v in vs]
    print("TOWER x %.3f..%.3f  y %.3f..%.3f  z %.3f..%.3f  tris %d" % (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs),
          sum(len(p.vertices) - 2 for p in ob.data.polygons)))
    print("TOWER under the plank: deepest reach into its 12 deg sweep %.3f m (<= 0 is clear)" % worst)
    print("TOWER beside the plank away from the pivot: %.3f m (<= 0 is clear)" % worst_out)


# ------------------------------------------------------------------ preview render + side-by-side with the sheet cell

def setup_scene():
    sc = bpy.context.scene
    for engine in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            sc.render.engine = engine
            break
        except TypeError:
            pass
    sc.render.film_transparent = True
    for attr, val in (("use_raytracing", True), ("use_gtao", True), ("gtao_distance", 0.6)):
        try:
            setattr(sc.eevee, attr, val)
        except (AttributeError, TypeError):
            pass
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("pg_white")
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    nt = w.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.35, (0.38, 0.36, 0.34, 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.75, (1.0, 1.0, 1.0, 1)
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = -1.0, 1.0
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 0.55
    sc.world = w
    for name, rot, energy in (("key", (math.radians(48), 0, math.radians(-40)), 3.6),
                              ("fill", (math.radians(65), 0, math.radians(140)), 0.7)):
        ld = bpy.data.lights.new(name, 'SUN')
        ld.energy = energy
        ld.angle = math.radians(12)
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = rot
        sc.collection.objects.link(lo)
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, cam


def shoot(sc, cam, target, scale, res, out_png, view=(-1.0, -1.25, 0.75)):
    cam.data.ortho_scale = scale
    d = Vector(view).normalized()
    cam.location = Vector(target) + d * 40
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


def whiten(png):
    import numpy as np
    im = bpy.data.images.load(png)
    w, hh = im.size
    a = np.empty(w * hh * 4, dtype=np.float32)
    im.pixels.foreach_get(a)
    a = a.reshape(hh, w, 4)
    al = a[..., 3:4]
    a[..., :3] = a[..., :3] * al + (1 - al)
    a[..., 3] = 1
    out = bpy.data.images.new("w", w, hh, alpha=False)
    out.pixels.foreach_set(a.ravel())
    out.filepath_raw = png
    out.file_format = 'PNG'
    out.save()


def side_by_side(pngs, out_png, h=760):
    import numpy as np
    def load(p):
        im = bpy.data.images.load(p)
        w, hh = im.size
        a = np.empty(w * hh * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        a = a.reshape(hh, w, 4)
        ys = (np.arange(h) * hh / h).astype(int)
        nw = int(w * h / hh)
        xs = (np.arange(nw) * w / nw).astype(int)
        a = a[ys][:, xs]
        al = a[..., 3:4]
        a[..., :3] = a[..., :3] * al + (1 - al)            # onto the sheet's white
        return a
    parts = []
    for p in pngs:
        if parts:
            parts.append(np.ones((h, 30, 4), dtype=np.float32))
        parts.append(load(p))
    C = np.concatenate(parts, axis=1)
    C[..., 3] = 1
    im = bpy.data.images.new("cmp", C.shape[1], C.shape[0], alpha=False)
    im.pixels.foreach_set(C.ravel())
    im.filepath_raw = out_png
    im.file_format = 'PNG'
    im.save()


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    part = argv[0] if argv else "tower"
    ver = argv[1] if len(argv) > 1 else "v1"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G3 scaffold")
    bpy.context.scene.collection.children.link(coll)
    os.makedirs(STILLS, exist_ok=True)
    if part == "restorer":
        # The restorer at work (G3 part 8): pg-floor's split Tripo restorer (people_src, the user OK'd it) on the plank
        # at the grey box's place - x 0.55, the east end (where he paints 2.5 s), facing out over the +x edge - with
        # the two paint buckets beside him (+-0.45) and the long brush from his hands down past the plank's edge
        # (the grey box's slab: the hand at (0.4, 1.2), reaching out and down). Layout only: Unity's dressing places
        # them; this still checks the sizes and that nothing goes through the plank.
        def append(blend, names):
            with bpy.data.libraries.load(os.path.join(HERE, blend)) as (src, dst):
                dst.objects = [n for n in src.objects if n in names]
            for o in dst.objects:
                coll.objects.link(o)
            return {o.name: o for o in dst.objects}
        got = {}
        got.update(append("pg_g3_scaffold.blend", ("pg_g3_seesaw_plank", "pg_g3_scaffold_tower", "pg_g3_fixed_board", "pg_g3_fixed_board (east)")))
        got.update(append("pg_g3_buckets.blend", ("pg_g3_paint_bucket_blue", "pg_g3_paint_bucket_yellow")))
        got.update(append("pg_g3_brush.blend", ("pg_g3_long_brush",)))
        got.update(append(os.path.join("people_src", "pg_people_split.blend"), ("PG person bishop restorer",)))
        plank = got["pg_g3_seesaw_plank"]
        plank.location = (0, 0, PIVOT_Z)
        plank.rotation_euler = (math.radians(12), 0, 0)          # his weight at the east end: that end down
        man = got["PG person bishop restorer"]
        bl, by = got["pg_g3_paint_bucket_blue"], got["pg_g3_paint_bucket_yellow"]
        brush = got["pg_g3_long_brush"]
        end_y = -SEE_L / 2 + 0.6                                   # the east end (his origin is -SeeHalf; kept on the board)
        for o in (man, bl, by, brush):
            o.parent = plank
            o.matrix_parent_inverse.identity()
        man.location = (0.55, end_y, 0)
        man.rotation_euler = (0, 0, math.radians(90))            # his front (-y) turned to +x, out over the edge
        bl.location = (0.55, end_y + 0.45, 0)                    # the buckets beside him (along the way)
        by.location = (0.55, end_y - 0.45, 0)
        by.rotation_euler = (0, 0, math.radians(40))
        hand = Vector((0.55 + 0.32, end_y + 0.1, 1.15))
        tip = Vector((0.55 + 1.15, end_y + 0.3, -1.95))
        d = (hand - tip).normalized()
        brush.location = tip
        brush.rotation_mode = 'QUATERNION'
        brush.rotation_quaternion = Vector((1, 0, 0)).rotation_difference(d)
        bpy.context.view_layer.update()
        # nothing through the plank's body: the brush's points inside the plank's box (local)
        inv = plank.matrix_world.inverted()
        bad = 0
        for v in brush.data.vertices:
            q = inv @ (brush.matrix_world @ v.co)
            if abs(q.x) < SEE_W / 2 and abs(q.y) < SEE_L / 2 and -SEE_T < q.z < 0:
                bad += 1
        print("RESTORER brush points inside the plank: %d; his height %.2f m" % (bad, man.dimensions.z))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g3_restorer.blend"))
        sc, cam = setup_scene()
        wp = plank.matrix_world @ Vector((0.6, end_y, 0.3))
        close = os.path.join(STILLS, "pg_g3_restorer_%s_close.png" % ver)
        shoot(sc, cam, tuple(wp - Vector((0, 0, .6))), 4.6, (900, 1000), close, view=(1.0, -0.7, 0.35))
        whiten(close)
        whole = os.path.join(STILLS, "pg_g3_restorer_%s_whole.png" % ver)
        shoot(sc, cam, (0, 0, 5.2), 24.0, (1400, 900), whole, view=(1.0, -0.35, 0.40))
        whiten(whole)
        side_by_side([os.path.join(STILLS, "ref", "pg_g3_ref_A13_4_restorer_bishop.png"), close],
                     os.path.join(STILLS, "pg_g3_restorer_%s_cmp.png" % ver), h=700)
    if part == "palstool":
        pal = make_palette(coll)
        st = make_stool(coll)
        for o in (pal, st):
            d = o.dimensions
            print("PART %s %.3f x %.3f x %.3f  tris %d" % (o.name, d.x, d.y, d.z, sum(len(p.vertices) - 2 for p in o.data.polygons)))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g3_palette_stool.blend"))
        sc, cam = setup_scene()
        st.hide_render = True
        a = os.path.join(STILLS, "pg_g3_palette_%s.png" % ver)
        shoot(sc, cam, (0, 0, .03), .66, (700, 700), a, view=(-0.3, -1.0, 2.2))
        st.hide_render = False
        pal.hide_render = True
        b = os.path.join(STILLS, "pg_g3_stool_%s.png" % ver)
        shoot(sc, cam, (0, 0, .24), .62, (700, 700), b, view=(0.2, -1.0, 0.45))
        side_by_side([os.path.join(STILLS, "ref", "pg_g3_ref_A08_6_palette.png"), a,
                      os.path.join(STILLS, "ref", "pg_g3_ref_A08_7_stool.png"), b],
                     os.path.join(STILLS, "pg_g3_palstool_%s_cmp.png" % ver), h=420)
    if part == "brush":
        ob = make_brush(coll)
        d = ob.dimensions
        print("BRUSH %.3f x %.3f x %.3f  tris %d" % (d.x, d.y, d.z, sum(len(p.vertices) - 2 for p in ob.data.polygons)))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g3_brush.blend"))
        sc, cam = setup_scene()
        whole = os.path.join(STILLS, "pg_g3_brush_%s_whole.png" % ver)
        shoot(sc, cam, (1.6, 0, 0), 3.5, (1200, 360), whole, view=(-0.15, -1.0, 0.75))
        head = os.path.join(STILLS, "pg_g3_brush_%s_head.png" % ver)
        shoot(sc, cam, (0.62, 0, 0), 1.45, (900, 520), head, view=(-0.15, -1.0, 0.75))
        side_by_side([os.path.join(STILLS, "ref", "pg_g3_ref_A08_5_long_brush.png"), head, whole],
                     os.path.join(STILLS, "pg_g3_brush_%s_cmp.png" % ver), h=360)
    if part == "buckets":
        blue = make_bucket(coll, "blue")
        yellow = make_bucket(coll, "yellow")
        blue.location = (-0.21, 0, 0)
        yellow.location = (0.21, 0, 0)
        for o in (blue, yellow):
            d = o.dimensions
            print("BUCKET %s %.3f x %.3f x %.3f  tris %d" % (o.name, d.x, d.y, d.z, sum(len(p.vertices) - 2 for p in o.data.polygons)))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g3_buckets.blend"))
        sc, cam = setup_scene()
        out = os.path.join(STILLS, "pg_g3_buckets_%s.png" % ver)
        shoot(sc, cam, (0, 0, 0.24), 0.82, (1000, 720), out, view=(0.0, -1.0, 0.42))
        side_by_side([os.path.join(STILLS, "ref", "pg_g3_ref_A08_4_paint_buckets.png"), out],
                     os.path.join(STILLS, "pg_g3_buckets_%s_cmp.png" % ver), h=520)
    if part == "fixed":
        tc = bpy.data.collections.new("G3 tower + plank (confirmed)")
        bpy.context.scene.collection.children.link(tc)
        tower = make_tower(tc)
        plank = make_plank(tc)
        plank.location = (0, 0, PIVOT_Z)
        ob = make_fixed(coll)
        ob.location = (0, 0, PIVOT_Z)
        check_fixed(ob)
        east = ob.copy()
        east.data = ob.data                                  # the east board: the same mesh, turned about z
        east.name = "pg_g3_fixed_board (east)"
        east.rotation_euler = (0, 0, math.pi)
        coll.objects.link(east)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g3_scaffold.blend"))
        sc, cam = setup_scene()
        for o in (tower, plank, east):
            o.hide_render = True
        head = os.path.join(STILLS, "pg_g3_fixed_%s_head.png" % ver)
        shoot(sc, cam, (0, 7.95, PIVOT_Z - 1.0), 6.4, (1000, 760), head, view=(1.0, -0.35, 0.55))
        alone = os.path.join(STILLS, "pg_g3_fixed_%s_alone.png" % ver)
        shoot(sc, cam, (0, 8.0, PIVOT_Z / 2), 11.5, (800, 1000), alone, view=(1.0, -0.35, 0.35))
        for o in (tower, plank, east):
            o.hide_render = False
        plank.rotation_euler = (math.radians(12), 0, 0)
        whole = os.path.join(STILLS, "pg_g3_fixed_%s_whole.png" % ver)
        shoot(sc, cam, (0, 0, 5.2), 24.0, (1400, 900), whole, view=(1.0, -0.35, 0.40))
        whiten(whole)
        side_by_side([os.path.join(STILLS, "ref", "pg_g3_ref_A08_3_fixed_board.png"), head, alone],
                     os.path.join(STILLS, "pg_g3_fixed_%s_cmp.png" % ver), h=620)
    if part == "plank":
        tc = bpy.data.collections.new("G3 tower (confirmed v11)")
        bpy.context.scene.collection.children.link(tc)
        tower = make_tower(tc)
        ob = make_plank(coll)
        check_plank(ob, tower)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g3_scaffold.blend"))
        sc, cam = setup_scene()
        # alone, tilted like the sheet's (its west end down 12 deg), seen as the sheet's 3/4 view
        tower.hide_render = True
        ob.location = (0, 0, PIVOT_Z)
        ob.rotation_euler = (math.radians(12), 0, 0)              # the east (-Y, near) end down, like the sheet
        alone = os.path.join(STILLS, "pg_g3_plank_%s_alone.png" % ver)
        shoot(sc, cam, (0, 0, PIVOT_Z - .3), 11.0, (1000, 620), alone, view=(1.0, -0.35, 0.7))
        tower.hide_render = False
        onto = os.path.join(STILLS, "pg_g3_plank_%s_on_tower.png" % ver)
        shoot(sc, cam, (0, 0, 7.2), 12.5, (1000, 900), onto, view=(1.0, -0.35, 0.45))
        whiten(onto)
        side_by_side([os.path.join(STILLS, "ref", "pg_g3_ref_A08_2_seesaw_plank.png"), alone],
                     os.path.join(STILLS, "pg_g3_plank_%s_cmp.png" % ver), h=520)
    if part == "tower":
        ob = make_tower(coll)
        check_tower(ob)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g3_scaffold.blend"))
        sc, cam = setup_scene()
        full = os.path.join(STILLS, "pg_g3_tower_%s_full.png" % ver)
        top = os.path.join(STILLS, "pg_g3_tower_%s_top.png" % ver)
        shoot(sc, cam, (0, 0, 4.5), 10.6, (720, 1000), full)
        shoot(sc, cam, (0, 0, 6.4), 6.6, (700, 1000), top)       # the top two bays, as many as the sheet draws
        side_by_side([os.path.join(STILLS, "ref", "pg_g3_ref_A08_1_scaffold_tower.png"), top, full],
                     os.path.join(STILLS, "pg_g3_tower_%s_cmp.png" % ver))


main()
