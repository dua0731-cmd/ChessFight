# G6 skylight louvers (천창 덧살, pg-top) - precise part models for the portrait gallery's ⑥, one part at a time,
# each checked against its PG_A11 sheet cell (stills/g6/ref) before the next.
#
#   blender -b --factory-startup --python pg_g6_louvers.py -- [part]      (part: slat; default all made so far)
#
# Frame: Blender metres, a part's own pivot at the origin. The slat turns on its long axis (Blender X here = across the
# walk, Unity local x); its pivot is the builder's hinge (Unity y -0.05 under the walk's top). Measures from the code:
# PortraitGalleryTimes.SkyWide 4, SlatCount 21, BridgeL sqrt(20^2 + 6^2) -> slat pitch 0.994 m; the grey-box picture is
# 3.96 x 0.06 x 0.934. The model's top face sits on the walking face (pivot + 0.05) and stays inside the 0.994 pitch.
# Material slots use PLAN 2-2 names ("PG | wood", "PG | iron"); the preview shaders here are stand-ins until G0's library.
import bpy, bmesh, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
STILLS = os.path.join(HERE, "stills", "g6")

SKY_WIDE = 4.0
PITCH = math.sqrt(20 * 20 + 6 * 6) / 21           # 0.9942
SLAT_W = SKY_WIDE - 0.04                          # 3.96 along the turning axis
SLAT_D = PITCH - 0.06                             # 0.934 across (along the walk)
SLAT_T = 0.22                                     # thick like the sheet (about a quarter of its width); grows downward: top stays at +0.05 = the walking face
SLAT_ZC = 0.05 - SLAT_T / 2                      # the slat's centre under the pivot (-0.06)


# ------------------------------------------------------------------ materials (slot names fixed, preview shading only)

def mat_wood():
    """Honey wood like PG_A11 / PG_T1: deep warm orange, a lacquered shine, sparse thin dark wavy grain lines along the
    length, broad tone drift, darker in the seams and on the rounded edges (AO)."""
    m = bpy.data.materials.get("PG | wood") or bpy.data.materials.new("PG | wood")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    N, l = nt.nodes.new, nt.links.new
    out = N("ShaderNodeOutputMaterial")
    bsdf = N("ShaderNodeBsdfPrincipled")
    coord = N("ShaderNodeTexCoord")
    mapn = N("ShaderNodeMapping")
    mapn.inputs["Scale"].default_value = (0.10, 1.0, 1.0)       # long grain along X (the slat's length)
    mapn.inputs["Rotation"].default_value = (math.radians(40), 0, 0)   # tilted about the grain: lines on the sides too, not blots
    l(coord.outputs["Object"], mapn.inputs["Vector"])
    # the grain lines: thin dark bands of a distorted wave
    wave = N("ShaderNodeTexWave")
    wave.wave_type = 'BANDS'
    wave.bands_direction = 'Y'
    wave.inputs["Scale"].default_value = 3.2
    wave.inputs["Distortion"].default_value = 4.0
    wave.inputs["Detail"].default_value = 3.0
    wave.inputs["Detail Scale"].default_value = 1.5
    # wobble the coordinates with a soft noise so the grain lines wander like the sheet's
    wob = N("ShaderNodeTexNoise")
    wob.inputs["Scale"].default_value = 0.9
    wob.inputs["Detail"].default_value = 3.0
    l(coord.outputs["Object"], wob.inputs["Vector"])
    wobc = N("ShaderNodeVectorMath"); wobc.operation = 'SUBTRACT'
    wobc.inputs[1].default_value = (0.5, 0.5, 0.5)
    l(wob.outputs["Color"], wobc.inputs[0])
    wobs = N("ShaderNodeVectorMath"); wobs.operation = 'MULTIPLY'
    wobs.inputs[1].default_value = (0.0, 0.22, 0.12)
    l(wobc.outputs["Vector"], wobs.inputs[0])
    wobv = N("ShaderNodeVectorMath"); wobv.operation = 'ADD'
    l(mapn.outputs["Vector"], wobv.inputs[0])
    l(wobs.outputs["Vector"], wobv.inputs[1])
    l(wobv.outputs["Vector"], wave.inputs["Vector"])
    lines = N("ShaderNodeValToRGB")
    lines.color_ramp.elements[0].position = 0.0
    lines.color_ramp.elements[0].color = (0, 0, 0, 1)
    lines.color_ramp.elements[1].position = 0.045
    lines.color_ramp.elements[1].color = (1, 1, 1, 1)
    # cathedral arches (flat-sawn figure): a second, ring wave stretched along the length
    map2 = N("ShaderNodeMapping")
    map2.inputs["Scale"].default_value = (0.22, 2.2, 0.5)
    map2.inputs["Location"].default_value = (0.0, 0.3, 0.0)
    l(coord.outputs["Object"], map2.inputs["Vector"])
    rings = N("ShaderNodeTexWave")
    rings.wave_type = 'RINGS'
    rings.inputs["Scale"].default_value = 1.4
    rings.inputs["Distortion"].default_value = 5.0
    rings.inputs["Detail"].default_value = 2.0
    l(map2.outputs["Vector"], rings.inputs["Vector"])
    both = N("ShaderNodeMath"); both.operation = 'MINIMUM'
    l(wave.outputs["Fac"], both.inputs[0])
    l(rings.outputs["Fac"], both.inputs[1])
    l(wave.outputs["Fac"], lines.inputs["Fac"])        # the rings read as stripes at this size: bands only
    # broad tone drift
    noise = N("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 1.2
    noise.inputs["Detail"].default_value = 2.0
    l(mapn.outputs["Vector"], noise.inputs["Vector"])
    tone = N("ShaderNodeValToRGB")
    tone.color_ramp.elements[0].position = 0.3
    tone.color_ramp.elements[0].color = (0.60, 0.18, 0.004, 1)   # deeper orange
    tone.color_ramp.elements[1].position = 0.7
    tone.color_ramp.elements[1].color = (0.86, 0.33, 0.006, 1)   # bright honey
    l(noise.outputs["Fac"], tone.inputs["Fac"])
    grain = N("ShaderNodeMix")
    grain.data_type = 'RGBA'
    grain.blend_type = 'MULTIPLY'
    grain.inputs["Factor"].default_value = 1.0
    l(tone.outputs["Color"], grain.inputs["A"])
    darkline = N("ShaderNodeMix")
    darkline.data_type = 'RGBA'
    darkline.inputs["A"].default_value = (0.50, 0.34, 0.24, 1)  # the lines: a darker brown of the wood
    darkline.inputs["B"].default_value = (1, 1, 1, 1)
    l(lines.outputs["Color"], darkline.inputs["Factor"])
    l(darkline.outputs["Result"], grain.inputs["B"])
    # darker in the seams and round the edges
    ao = N("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.06
    aor = N("ShaderNodeValToRGB")
    aor.color_ramp.elements[0].position = 0.2
    aor.color_ramp.elements[0].color = (0.45, 0.30, 0.25, 1)
    aor.color_ramp.elements[1].position = 1.0
    aor.color_ramp.elements[1].color = (1, 1, 1, 1)
    l(ao.outputs["AO"], aor.inputs["Fac"])
    final = N("ShaderNodeMix")
    final.data_type = 'RGBA'
    final.blend_type = 'MULTIPLY'
    final.inputs["Factor"].default_value = 1.0
    l(grain.outputs["Result"], final.inputs["A"])
    l(aor.outputs["Color"], final.inputs["B"])
    # the planks' seams: hairlines along X at y = +-D/6 (object space)
    sep = N("ShaderNodeSeparateXYZ")
    l(coord.outputs["Object"], sep.inputs["Vector"])
    absy = N("ShaderNodeMath"); absy.operation = 'ABSOLUTE'
    l(sep.outputs["Y"], absy.inputs[0])
    off = N("ShaderNodeMath"); off.operation = 'SUBTRACT'; off.inputs[1].default_value = SLAT_D / 6
    l(absy.outputs["Value"], off.inputs[0])
    dist = N("ShaderNodeMath"); dist.operation = 'ABSOLUTE'
    l(off.outputs["Value"], dist.inputs[0])
    seam = N("ShaderNodeMapRange")
    seam.inputs["From Min"].default_value = 0.002
    seam.inputs["From Max"].default_value = 0.008
    seam.inputs["To Min"].default_value = 1.0       # the planks are separate now; the grooves are geometry
    seam.inputs["To Max"].default_value = 1.0
    l(dist.outputs["Value"], seam.inputs["Value"])
    withseam = N("ShaderNodeMix")
    withseam.data_type = 'RGBA'
    withseam.blend_type = 'MULTIPLY'
    withseam.inputs["Factor"].default_value = 1.0
    l(final.outputs["Result"], withseam.inputs["A"])
    l(seam.outputs["Result"], withseam.inputs["B"])
    # worn, lighter rounded edges (Cycles pointiness)
    geo = N("ShaderNodeNewGeometry")
    edge = N("ShaderNodeMapRange")
    edge.inputs["From Min"].default_value = 0.52
    edge.inputs["From Max"].default_value = 0.62
    edge.inputs["To Min"].default_value = 0.0
    edge.inputs["To Max"].default_value = 0.45
    l(geo.outputs["Pointiness"], edge.inputs["Value"])
    worn = N("ShaderNodeMix")
    worn.data_type = 'RGBA'
    worn.blend_type = 'SCREEN'
    worn.inputs["B"].default_value = (0.95, 0.55, 0.18, 1)
    l(edge.outputs["Result"], worn.inputs["Factor"])
    l(withseam.outputs["Result"], worn.inputs["A"])
    l(worn.outputs["Result"], bsdf.inputs["Base Color"])
    # the grain lines lie a hair lower than the wood round them
    bump = N("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.35
    bump.inputs["Distance"].default_value = 0.003
    l(lines.outputs["Color"], bump.inputs["Height"])
    l(bump.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.42
    bsdf.inputs["Coat Weight"].default_value = 0.2
    bsdf.inputs["Coat Roughness"].default_value = 0.25
    l(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return m


def mat_iron():
    """Dark wrought iron like the sheet's caps: grey-brown, soft satin highlights, darker in the creases."""
    m = bpy.data.materials.get("PG | iron") or bpy.data.materials.new("PG | iron")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.05
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.2
    ramp.color_ramp.elements[0].color = (0.02, 0.016, 0.013, 1)
    ramp.color_ramp.elements[1].position = 1.0
    ramp.color_ramp.elements[1].color = (0.115, 0.085, 0.064, 1)    # warm brown-grey, the sheet's
    nt.links.new(ao.outputs["AO"], ramp.inputs["Fac"])
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    edge = nt.nodes.new("ShaderNodeMapRange")
    edge.inputs["From Min"].default_value = 0.53
    edge.inputs["From Max"].default_value = 0.58
    edge.inputs["To Max"].default_value = 0.7
    nt.links.new(geo.outputs["Pointiness"], edge.inputs["Value"])
    worn = nt.nodes.new("ShaderNodeMix")
    worn.data_type = 'RGBA'
    worn.inputs["B"].default_value = (0.40, 0.35, 0.30, 1)        # rubbed edges, lighter as the sheet's
    nt.links.new(edge.outputs["Result"], worn.inputs["Factor"])
    nt.links.new(ramp.outputs["Color"], worn.inputs["A"])
    # mottled, like the sheet's plates: a soft noise darkens patches
    mot = nt.nodes.new("ShaderNodeTexNoise")
    mot.inputs["Scale"].default_value = 6.0
    mot.inputs["Detail"].default_value = 4.0
    motr = nt.nodes.new("ShaderNodeMapRange")
    motr.inputs["To Min"].default_value = 0.6
    motr.inputs["To Max"].default_value = 1.15
    nt.links.new(mot.outputs["Fac"], motr.inputs["Value"])
    motm = nt.nodes.new("ShaderNodeMix")
    motm.data_type = 'RGBA'
    motm.blend_type = 'MULTIPLY'
    motm.inputs["Factor"].default_value = 1.0
    nt.links.new(worn.outputs["Result"], motm.inputs["A"])
    nt.links.new(motr.outputs["Result"], motm.inputs["B"])
    # a little worn: small rust specks scattered over the plates
    spk = nt.nodes.new("ShaderNodeTexNoise")
    spk.inputs["Scale"].default_value = 90.0
    spk.inputs["Detail"].default_value = 2.0
    spkr = nt.nodes.new("ShaderNodeMapRange")
    spkr.inputs["From Min"].default_value = 0.66
    spkr.inputs["From Max"].default_value = 0.72
    spkr.inputs["To Max"].default_value = 0.7
    nt.links.new(spk.outputs["Fac"], spkr.inputs["Value"])
    rust = nt.nodes.new("ShaderNodeMix")
    rust.data_type = 'RGBA'
    rust.inputs["B"].default_value = (0.30, 0.11, 0.035, 1)
    nt.links.new(spkr.outputs["Result"], rust.inputs["Factor"])
    nt.links.new(motm.outputs["Result"], rust.inputs["A"])
    nt.links.new(rust.outputs["Result"], bsdf.inputs["Base Color"])
    ham = nt.nodes.new("ShaderNodeTexVoronoi")
    ham.inputs["Scale"].default_value = 55.0
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.12
    bump.inputs["Distance"].default_value = 0.002
    nt.links.new(ham.outputs["Distance"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Metallic"].default_value = 0.3
    bsdf.inputs["Roughness"].default_value = 0.42
    return m


# ------------------------------------------------------------------ mesh helpers

def rounded_box(name, size, at, bevel, segs=3, mat=None, coll=None):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(at)
    bevel = min(bevel, 0.45 * min(size))           # a bevel wider than half a side self-intersects (and breaks booleans)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segs, profile=0.5, affect='EDGES')
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    if mat:
        me.materials.append(mat)
    (coll or bpy.context.scene.collection).objects.link(ob)
    return ob


def frustum(name, bottom, top, h, at, bevel, segs=3, mat=None, coll=None):
    """A block narrowing upward (bottom (w, d) to top (w, d), h tall), its foot centred on `at`, edges rounded."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        w, d = (top if v.co.z > 0 else bottom)
        v.co = Vector((v.co.x * w, v.co.y * d, (v.co.z + 0.5) * h)) + Vector(at)
    bevel = min(bevel, 0.45 * min(min(top), h))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segs, profile=0.5, affect='EDGES')
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    if mat:
        me.materials.append(mat)
    (coll or bpy.context.scene.collection).objects.link(ob)
    return ob


def cylinder(name, axis, r, length, at, segs=20, bevel=0.0, mat=None, coll=None):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=length)
    if bevel > 0:
        caps = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-6]
        bmesh.ops.bevel(bm, geom=caps, offset=bevel, segments=2, profile=0.5, affect='EDGES')
    rot = {'X': (0, math.pi / 2, 0), 'Y': (math.pi / 2, 0, 0), 'Z': (0, 0, 0)}[axis]
    from mathutils import Euler
    M = Euler(rot).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(at), verts=bm.verts)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    me.shade_smooth() if hasattr(me, "shade_smooth") else None
    ob = bpy.data.objects.new(name, me)
    if mat:
        me.materials.append(mat)
    (coll or bpy.context.scene.collection).objects.link(ob)
    return ob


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


# ------------------------------------------------------------------ part 1: the slat (A11a)

def boolean_cut(target, cutters):
    for c in cutters:
        mod = target.modifiers.new("cut", 'BOOLEAN')
        mod.operation = 'DIFFERENCE'
        mod.solver = 'EXACT'
        mod.object = c
        bpy.context.view_layer.objects.active = target
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.data.objects.remove(c, do_unlink=True)


def fuse(objs, name, fillet, segs=3):
    """Union the pieces into one closed iron shape and round every joint they make (a fillet of `fillet` m), so a
    bearing grows out of its plate and a knuckle out of its bar instead of sitting on it."""
    base = objs[0]
    for o in objs[1:]:
        mod = base.modifiers.new("fuse", 'BOOLEAN')
        mod.operation = 'UNION'
        mod.solver = 'EXACT'
        mod.object = o
        bpy.context.view_layer.objects.active = base
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.data.objects.remove(o, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(base.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bm.to_mesh(base.data)
    bm.free()
    bev = base.modifiers.new("fillet", 'BEVEL')
    bev.limit_method = 'ANGLE'
    bev.angle_limit = math.radians(40)
    bev.width = fillet
    bev.segments = segs
    bev.profile = 0.5
    bev.use_clamp_overlap = True
    bpy.context.view_layer.objects.active = base
    bpy.ops.object.modifier_apply(modifier=bev.name)
    for p in base.data.polygons:
        p.use_smooth = True
    base.name = name
    assert len(base.data.vertices) > 0, 'fuse lost ' + name
    return base


def dome(name, r, at, axis, squash, mat, coll):
    """A domed rivet / pin head: a UV half-sphere-ish ball squashed along its axis."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=10, radius=r)
    sx = {'X': (squash, 1, 1), 'Y': (1, squash, 1), 'Z': (1, 1, squash)}[axis]
    for v in bm.verts:
        v.co = Vector((v.co.x * sx[0], v.co.y * sx[1], v.co.z * sx[2])) + Vector(at)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    me.materials.append(mat)
    coll.objects.link(ob)
    return ob


def make_slat(coll):
    """One louver slat (A11a, the close-up decides). The board: three planks side by side, each rounded on every edge
    (0.03), so the seams read as soft rounded grooves and the plank ends are round - no iron on the wood. At each end,
    standing off the end grain: one iron 'dog-bone' hinge link across the end - a thick rounded bar with three knuckles on
    it (axes along the slat's length): a big middle one carrying the turning pin, two smaller at the sides with domed pin
    heads. Origin = the hinge pivot; the planks' top = the walking face (+0.05), the body grows downward; the iron stands
    about 1 cm over it at the walk's very edge."""
    wood, iron = mat_wood(), mat_iron()
    parts = []
    reach = 0.06                                       # the iron link's room at each end
    length = SLAT_W - 2 * reach
    planks = 3
    pw = SLAT_D / planks
    for i in range(planks):
        y = -SLAT_D / 2 + pw / 2 + i * pw
        dz = (0.0, -0.004, -0.002)[i]                  # a hair of unevenness; never above the walking face
        dl = (0.0, 0.016, -0.010)[i]
        parts.append(rounded_box("slat plank", (length + dl, pw - 0.002, SLAT_T + dz), (0, y, SLAT_ZC + dz / 2), 0.03, 5, wood, coll))
    for s in (-1, 1):
        x0 = s * (length / 2 + 0.005)                  # the link's inner face just off the end grain
        side = SLAT_D / 2 - 0.09
        # the bar joining the knuckles - fused with them below, a fillet where each knuckle leaves the bar
        link = []
        link.append(rounded_box("slat link bar", (0.11, 2 * side, 0.19), (x0 + s * 0.06, 0, SLAT_ZC), 0.06, 5, iron, coll))
        # knuckles: small - big - small
        for y, r, l in ((-side, 0.112, 0.13), (0.0, 0.128, 0.14), (side, 0.112, 0.13)):
            cx = x0 + s * l / 2
            link.append(cylinder("slat knuckle", 'X', r, l, (cx, y, SLAT_ZC), 36, 0.03, iron, coll))
            if y != 0.0:
                parts.append(cylinder("slat knuckle eye", 'X', r * 0.42, 0.02, (cx + s * (l / 2 + 0.004), y, SLAT_ZC), 24, 0.006, iron, coll))
                parts.append(dome("slat knuckle pin", r * 0.26, (cx + s * (l / 2 + 0.014), y, SLAT_ZC), 'X', 0.55, iron, coll))
        parts.append(fuse(link, "slat link", 0.02))
        # the turning pin out of the big knuckle: a collar, the pin, a domed head
        xm = x0 + s * 0.13
        parts.append(cylinder("slat pin collar", 'X', 0.075, 0.025, (xm + s * 0.012, 0, SLAT_ZC), 32, 0.008, iron, coll))
        parts.append(cylinder("slat pin", 'X', 0.045, 0.06, (xm + s * 0.05, 0, SLAT_ZC), 24, 0.01, iron, coll))
        parts.append(dome("slat pin head", 0.052, (xm + s * 0.08, 0, SLAT_ZC), 'X', 0.5, iron, coll))
    ob = join(parts, "pg_g6_louver_slat")
    return ob


# ------------------------------------------------------------------ part 2: the side iron rail (A11b's long rails)
#
# Walk frame (Blender): the walking face at z 0, the walk along Y, the slats' length along X. The slats' pins sit at
# the board's centre, z -0.11: the dressing moves each louver hinge PIVOT_DROP down from the builder's -0.05 (picture
# only - Louvers sets the hinge's rotation, never its position; the floors are separate colliders), so a slat turns on
# its pins. The grey box's stringer (0.1 x 0.3, centre x +-2.06, z -0.35) moves 7 cm out to RAIL_X: the slats' iron
# links reach x 2.05 and must clear its inner face while they turn; the pins run into it. Length as the grey box:
# the walk (21 slats) + 0.3 m into each doorstep.

PIVOT_DROP = 0.06
PIN_Z = -0.05 - PIVOT_DROP                        # -0.11
RAIL_T = 0.12
RAIL_X = 2.07 + RAIL_T / 2                         # 2.13: inner face 2.07
RAIL_TOP = PIN_Z - 0.01                            # the plate's top just under the pins
RAIL_BOT = -0.64                                   # a tall plate like the sheet's (about 0.55 of a slat's width)
RAIL_END = 0.30


def make_rail(coll, n=21, side=1):
    """One side rail (A11b): a riveted iron plate with rounded edges, a bearing on its top for every slat's pin (a round
    knuckle on a saddle, its cap ring outside), a row of big domed rivets along the outer face, a lip along the inner
    foot, and a squared end block with rivets at each end (buried in the doorsteps' stone). Origin = the walk's centre
    line at the walking face; side +1 east / -1 west."""
    iron = mat_iron()
    parts = []
    L = n * PITCH + 2 * RAIL_END
    xs = side * RAIL_X
    h = RAIL_TOP - RAIL_BOT
    zc = (RAIL_TOP + RAIL_BOT) / 2
    body = [rounded_box("rail plate", (RAIL_T, L, h), (xs, 0, zc), 0.045, 5, iron, coll)]
    # the inner foot's lip
    body.append(rounded_box("rail lip", (0.09, L - 0.02, 0.05), (xs - side * (RAIL_T / 2 + 0.035), 0, RAIL_BOT + 0.03), 0.015, 3, iron, coll))
    ys = [-(n * PITCH) / 2 + (i + 0.5) * PITCH for i in range(n)]
    xin = side * (RAIL_X - RAIL_T / 2 - 0.004)          # the housing's inner face: 1 mm off the slat's big knuckle
    for y in ys:
        # the bearing housing grows out of the plate's top: a saddle up to the pin, the round housing round it
        # reaching a hair past the plate's inner face to meet the slat's knuckle and pin collar
        body.append(rounded_box("rail saddle", (RAIL_T, 0.17, PIN_Z - RAIL_TOP + 0.04), (xs, y, (PIN_Z + RAIL_TOP) / 2 - 0.02), 0.02, 3, iron, coll))
        hl = abs(xs + side * RAIL_T / 2 - xin)
        body.append(cylinder("rail bearing", 'X', 0.085, hl, ((xin + xs + side * RAIL_T / 2) / 2, y, PIN_Z), 36, 0.02, iron, coll))
    for e in (-1, 1):
        ye = e * (L / 2 - RAIL_END / 2)
        body.append(rounded_box("rail end block", (RAIL_T + 0.05, RAIL_END, h + 0.05), (xs + side * 0.01, ye, zc + 0.02), 0.03, 4, iron, coll))
    parts = [fuse(body, "rail body", 0.022)]
    for y in ys:
        # the cap ring on the outer face with the pin's end
        parts.append(cylinder("rail bearing cap", 'X', 0.055, 0.02, (xs + side * (RAIL_T / 2 + 0.006), y, PIN_Z), 28, 0.007, iron, coll))
        parts.append(dome("rail pin end", 0.026, (xs + side * (RAIL_T / 2 + 0.018), y, PIN_Z), 'X', 0.5, iron, coll))
    # big domed rivets on the outer face, between the bearings
    for i in range(2 * n + 1):                          # every half pitch, like the sheet's close row
        y = -(n * PITCH) / 2 + i * PITCH / 2
        parts.append(dome("rail rivet", 0.058, (xs + side * RAIL_T / 2, y, zc - 0.02), 'X', 0.6, iron, coll))
    # the end blocks
    for e in (-1, 1):
        ye = e * (L / 2 - RAIL_END / 2)
        for dy in (-0.08, 0.08):
            for dz in (-0.1, 0.06):
                parts.append(dome("rail end rivet", 0.045, (xs + side * (RAIL_T / 2 + 0.035), ye + dy, zc + dz), 'X', 0.55, iron, coll))
    return join(parts, "pg_g6_louver_rail_" + ("E" if side > 0 else "W"))


def place_slats(coll, n, tilts):
    """n approved slats on the rails for a look: each on an empty at its pins (PIN_Z), the slat's origin (the builder's
    hinge) PIVOT_DROP above the pins; tilt in degrees about the pins."""
    src = make_slat(coll)
    obs = []
    for i in range(n):
        y = -(n * PITCH) / 2 + (i + 0.5) * PITCH
        piv = bpy.data.objects.new("louver pivot %d" % (i + 1), None)
        coll.objects.link(piv)
        piv.location = (0, y, PIN_Z)
        piv.rotation_euler = (math.radians(tilts[i % len(tilts)]), 0, 0)
        o = src if i == 0 else src.copy()
        if i:
            coll.objects.link(o)
        o.parent = piv
        o.location = (0, 0, PIVOT_DROP)
        o.rotation_euler = (0, 0, 0)
        obs.append(o)
    return obs


def look_crank(ob, out_png, ref_png):
    """The A11c view: 3/4 from the front, the handwheel facing the viewer's right-front, the cog on the left."""
    sc = bpy.context.scene
    setup_render(sc)
    ob.rotation_euler = (0, 0, math.radians(-44))      # the gearbox and cog show left of the wheel, as the sheet's      # the axle runs left (cog, back) to right (wheel, front)
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    d = Vector((0.0, -1.0, 0.36)).normalized()
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.view_layer.update()
    R = cam.matrix_world.to_3x3()
    right, up = R.col[0], R.col[1]
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]
    cd.ortho_scale = max(max(xs) - min(xs), max(ys) - min(ys)) * 1.1
    cam.location = d * 10 + right * (max(xs) + min(xs)) / 2 + up * (max(ys) + min(ys)) / 2
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 800, 880
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, out_png, out_png.replace(".png", "_cmp.png"), h=640)


def look_frame(objs, out_png, ref_png):
    """The A11b view: the frame's length across the screen, seen from the front and above, slats running away."""
    sc = bpy.context.scene
    setup_render(sc)
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    d = Vector((-1.0, -0.06, 0.48)).normalized()
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    cam.location = d * 15
    bpy.context.view_layer.update()
    R = cam.matrix_world.to_3x3()
    right, up = R.col[0], R.col[1]
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]
    cd.ortho_scale = max(max(xs) - min(xs), (max(ys) - min(ys)) * 1.6) * 1.08
    cam.location = d * 15 + right * (max(xs) + min(xs)) / 2 + up * (max(ys) + min(ys)) / 2
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1200, 750
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, out_png, out_png.replace(".png", "_cmp.png"), h=520)
    # close: the near rail's left end and two slats, beside the sheet's lower left corner
    corner = Vector((-RAIL_X + 0.4, -0.5 * PITCH, -0.12))   # the near rail's middle: a tilted and a flat slat on their bearings
    cd.ortho_scale = 2.4
    cam.location = d * 15 + right * corner.dot(right) + up * corner.dot(up)
    sc.render.resolution_x, sc.render.resolution_y = 900, 700
    close = out_png.replace(".png", "_end.png")
    sc.render.filepath = close
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, close, close.replace(".png", "_cmp.png"), h=520, box=(150, 0, 480, 260))


# ------------------------------------------------------------------ part 3: the crank machine (A11c)
#
# The grey box: "PG louver crank" - a cylinder on the east upper floor at (13.2, SkyY + 1, 129.6), its axis along x,
# the servant at (13.8, SkyY, 129.6) facing west. A picture (no collider). Machine frame (Blender): origin on the floor
# under the axle, the axle along X (+X = east, toward the servant), Y = Unity z. Axle 1.0 m up as the grey box; the
# handwheel on the servant's side, the cog on the far side of the gearbox; footprint about 0.9 x 0.7 m, held in the
# floor's north-east corner (x 12.7 .. 13.8, z 129.0 .. 130.3) - clear of the way from the ramp to the walk.

AXLE_Z = 1.0
WHEEL_R = 0.6


def torus_ring(name, r_major, r_minor, at, axis_scale, mat, coll, segs=64, ring=12):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    verts = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        row = []
        for j in range(ring):
            b = 2 * math.pi * j / ring
            rr = r_major + r_minor * math.cos(b)
            x = r_minor * math.sin(b) * axis_scale        # along X (the axle): the rim's depth
            row.append(bm.verts.new((at[0] + x, at[1] + rr * math.cos(a), at[2] + rr * math.sin(a))))
        verts.append(row)
    for i in range(segs):
        for j in range(ring):
            bm.faces.new((verts[i][j], verts[(i + 1) % segs][j], verts[(i + 1) % segs][(j + 1) % ring], verts[i][(j + 1) % ring]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    me.materials.append(mat)
    coll.objects.link(ob)
    return ob


def beam(name, a, b, w, d, mat, coll, bevel=0.02):
    """A rounded bar from point a to point b, w wide (local X) and d deep."""
    a, b = Vector(a), Vector(b)
    L = (b - a).length
    ob = rounded_box(name, (w, d, L), (0, 0, 0), bevel, 3, mat, coll)
    ob.location = (a + b) / 2
    ob.rotation_euler = Vector((0, 0, 1)).rotation_difference((b - a).normalized()).to_euler()
    bpy.context.view_layer.update()
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = ob.matrix_world.__class__.Identity(4)
    return ob


def make_crank(coll):
    """The louvers' crank (A11c): a heavy riveted iron stand - two A-frames of thick square posts splayed onto broad
    block feet, braced low with riveted cross bars - under a big bolted gearbox; the axle through it: a chunky toothed
    cog on the far side, on the servant's side a six-spoked handwheel with a broad flat riveted rim, and from its hub a
    crank arm out past the rim with a big turned honey-wood grip parallel to the axle. Origin = the floor under the
    axle; axle along X (+X toward the servant)."""
    iron, wood = mat_iron(), mat_wood()
    parts = []
    gb = Vector((-0.06, 0, AXLE_Z))                    # the gearbox centre
    GB = 0.46
    # --- the stand: two A-frames fused with braces, feet and the gearbox
    stand = []
    # two A-frames standing along the axle (as the sheet's: one A seen face-on under the gearbox, its twin behind),
    # each two square posts splayed fore and aft onto tapered block feet, a box cross bar low between them
    FY = 0.24                                           # the frames' half spacing across the axle
    TOP, BOT = AXLE_Z - 0.2, 0.12
    legs = ((gb.x - 0.10, gb.x - 0.36), (gb.x + 0.10, gb.x + 0.36))     # (top x, foot x) back and front
    BAR_Z = 0.34

    def leg_x(top_x, foot_x, z):
        return top_x + (foot_x - top_x) * (TOP - z) / (TOP - BOT)
    for sd in (-1, 1):
        y = sd * FY
        for (tx, fx) in legs:
            stand.append(beam("stand post", (tx, y, TOP), (fx, y, BOT), 0.12, 0.12, iron, coll, 0.018))
            stand.append(frustum("stand foot", (0.30, 0.24), (0.19, 0.16), 0.13, (fx, y, 0.0), 0.018, 2, iron, coll))
        xb, xf = leg_x(*legs[0], BAR_Z), leg_x(*legs[1], BAR_Z)
        stand.append(rounded_box("stand cross bar", (xf - xb, 0.10, 0.11), ((xb + xf) / 2, y, BAR_Z), 0.018, 2, iron, coll))
    for (tx, fx) in legs:
        # the rail joining the two frames low at each leg
        xr = leg_x(tx, fx, 0.22)
        stand.append(rounded_box("stand rail", (0.09, 2 * FY, 0.09), (xr, 0, 0.22), 0.018, 2, iron, coll))
    stand.append(rounded_box("gearbox", (GB, GB, GB), tuple(gb), 0.06, 4, iron, coll))
    parts.append(fuse(stand, "crank stand", 0.02))
    for sd in (-1, 1):
        yo = sd * (FY + 0.06)                           # the frames' outer faces
        for (tx, fx) in legs:
            parts.append(dome("joint rivet", 0.036, (leg_x(tx, fx, BAR_Z), yo, BAR_Z), 'Y', 0.6, iron, coll))
            parts.append(dome("post rivet", 0.026, (leg_x(tx, fx, 0.62), yo, 0.62), 'Y', 0.6, iron, coll))
            parts.append(dome("foot rivet", 0.03, (fx, sd * (FY + 0.115), 0.065), 'Y', 0.6, iron, coll))
        for k in (-1, 1):
            parts.append(dome("bar rivet", 0.022, (gb.x + k * 0.07, sd * (FY + 0.055), BAR_Z), 'Y', 0.6, iron, coll))
    for (u, v) in ((-0.16, -0.16), (-0.16, 0.16), (0.16, -0.16), (0.16, 0.16), (0.0, -0.16), (0.0, 0.16)):
        parts.append(dome("gearbox rivet", 0.026, (gb.x + u, -GB / 2, AXLE_Z + v), 'Y', 0.6, iron, coll))
        parts.append(dome("gearbox rivet", 0.026, (gb.x + u, GB / 2, AXLE_Z + v), 'Y', 0.6, iron, coll))
    for (u, v) in ((-0.16, -0.16), (-0.16, 0.16), (0.16, -0.16), (0.16, 0.16)):
        parts.append(dome("gearbox rivet", 0.026, (gb.x - GB / 2, u, AXLE_Z + v), 'X', 0.6, iron, coll))
    parts.append(cylinder("gearbox boss", 'X', 0.1, 0.06, (gb.x + GB / 2 + 0.02, 0, AXLE_Z), 32, 0.015, iron, coll))
    # the side shaft's boss on the gearbox face toward the walk (the sheet's big bolt on the box's side)
    parts.append(cylinder("side boss", 'Y', 0.09, 0.05, (gb.x, -GB / 2 - 0.02, AXLE_Z - 0.02), 32, 0.015, iron, coll))
    parts.append(cylinder("side boss nut", 'Y', 0.055, 0.05, (gb.x, -GB / 2 - 0.06, AXLE_Z - 0.02), 6, 0.008, iron, coll))
    parts.append(dome("side boss cap", 0.035, (gb.x, -GB / 2 - 0.085, AXLE_Z - 0.02), 'Y', 0.5, iron, coll))
    # --- the axle
    parts.append(cylinder("axle", 'X', 0.055, 1.0, (0.03, 0, AXLE_Z), 24, 0.012, iron, coll))
    # --- the cog on the far side: a thick toothed wheel, its teeth rounded blocks
    cog_x = gb.x - GB / 2 - 0.06
    CT = 0.12                                           # the cog's thickness along the axle
    cog = [cylinder("cog disc", 'X', 0.36, CT, (cog_x, 0, AXLE_Z), 72, 0.015, iron, coll)]
    teeth = 18
    for i in range(teeth):
        a = 2 * math.pi * i / teeth
        # a tooth: a block tapering outward, flat on top (the sheet's square teeth), rooted inside the disc
        t = frustum("cog tooth", (CT, 0.105), (CT - 0.01, 0.07), 0.11, (0, 0, 0), 0.012, 2, iron, coll)
        t.location = (cog_x, math.cos(a) * 0.335, AXLE_Z + math.sin(a) * 0.335)
        t.rotation_euler = (a - math.pi / 2, 0, 0)
        bpy.context.view_layer.update()
        t.data.transform(t.matrix_world)
        t.matrix_world = t.matrix_world.__class__.Identity(4)
        cog.append(t)
    cog.append(cylinder("cog hub", 'X', 0.12, 0.14, (cog_x - 0.03, 0, AXLE_Z), 32, 0.025, iron, coll))
    parts.append(fuse(cog, "crank cog", 0.012, 2))
    parts.append(cylinder("cog nut", 'X', 0.07, 0.05, (cog_x - 0.12, 0, AXLE_Z), 6, 0.01, iron, coll))
    parts.append(dome("cog nut cap", 0.045, (cog_x - 0.15, 0, AXLE_Z), 'X', 0.5, iron, coll))
    # --- the handwheel: a broad flat rim (an annulus with rounded edges), six square spokes, a deep hub
    wx = gb.x + GB / 2 + 0.17
    RW, RD = 0.15, 0.14                                 # rim's radial width, depth along the axle
    rim = cylinder("wheel rim", 'X', WHEEL_R, RD, (wx, 0, AXLE_Z), 72, 0.0, iron, coll)
    hole = cylinder("rim hole", 'X', WHEEL_R - RW, RD + 0.2, (wx, 0, AXLE_Z), 72, 0.0, iron, coll)
    boolean_cut(rim, [hole])
    wheel = [rim]
    for i in range(6):
        a = 2 * math.pi * i / 6 + math.pi / 6
        wheel.append(beam("wheel spoke", (wx, math.cos(a) * 0.1, AXLE_Z + math.sin(a) * 0.1),
                          (wx, math.cos(a) * (WHEEL_R - RW + 0.02), AXLE_Z + math.sin(a) * (WHEEL_R - RW + 0.02)), 0.07, 0.07, iron, coll, 0.022))
    wheel.append(cylinder("wheel hub", 'X', 0.13, 0.17, (wx, 0, AXLE_Z), 36, 0.03, iron, coll))
    parts.append(fuse(wheel, "crank wheel", 0.022, 3))
    for i in range(16):
        a = 2 * math.pi * (i + 0.5) / 16
        parts.append(dome("rim rivet", 0.036, (wx + RD / 2, math.cos(a) * (WHEEL_R - RW / 2), AXLE_Z + math.sin(a) * (WHEEL_R - RW / 2)), 'X', 0.6, iron, coll))
    parts.append(cylinder("hub collar", 'X', 0.095, 0.06, (wx + 0.11, 0, AXLE_Z), 32, 0.015, iron, coll))
    # the crank arm from the hub, out past the rim at the lower right, the grip parallel to the axle
    arm_a = -math.radians(30)
    ar = WHEEL_R - RW / 2                              # the grip sits over the rim, as the sheet's
    ax0 = wx + 0.15
    arm_end = Vector((ax0, math.cos(arm_a) * ar, AXLE_Z + math.sin(arm_a) * ar))
    parts.append(fuse([beam("crank arm", (ax0, 0, AXLE_Z), tuple(arm_end), 0.07, 0.1, iron, coll, 0.025),
                       cylinder("crank arm boss", 'X', 0.08, 0.08, (ax0, 0, AXLE_Z), 28, 0.02, iron, coll),
                       cylinder("crank arm eye", 'X', 0.07, 0.08, tuple(arm_end), 28, 0.02, iron, coll)], "crank arm", 0.012, 2))
    parts.append(dome("arm nut", 0.05, (ax0 + 0.045, 0, AXLE_Z), 'X', 0.5, iron, coll))
    gx = arm_end.x + 0.04
    parts.append(cylinder("grip ferrule", 'X', 0.08, 0.04, (gx + 0.02, arm_end.y, arm_end.z), 28, 0.01, iron, coll))
    # the grip: a turned barrel, fatter in the middle (a lathe of a profile)
    me = bpy.data.meshes.new("grip")
    bm = bmesh.new()
    prof = [(0.0, 0.07), (0.05, 0.088), (0.15, 0.1), (0.27, 0.095), (0.34, 0.08), (0.37, 0.06), (0.38, 0.0)]
    rings = []
    for (xx, rr) in prof:
        rings.append([bm.verts.new((gx + 0.04 + xx, arm_end.y + rr * math.cos(2 * math.pi * k / 28),
                                    arm_end.z + rr * math.sin(2 * math.pi * k / 28))) for k in range(28)])
    for i in range(len(rings) - 1):
        for k in range(28):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % 28], rings[i + 1][(k + 1) % 28], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    g = bpy.data.objects.new("grip", me)
    me.materials.append(wood)
    coll.objects.link(g)
    parts.append(g)
    parts.append(dome("grip end cap", 0.05, (gx + 0.43, arm_end.y, arm_end.z), 'X', 0.45, iron, coll))
    return join(parts, "pg_g6_louver_crank")


# ------------------------------------------------------------------ part 4: the doorsteps (A11d)
#
# The grey box: "PG skylight doorstep E ledge" x 8.8 .. 10.5 (1.7 m out of the east passage into the hall), z 126 .. 130,
# and "... W ledge" x -10 .. -8.8 (1.2 m), z 132 .. 136, both with tops at SkyY and 1 m deep (Deck). The walk's ends run
# onto them. Dressed as the sheet's: a wooden block of boards - deck boards across the top running along the ledge
# (Unity z), the hall face boarded in horizontal courses - capped at both ends by riveted iron straps wrapped over the
# top, the hall face and the end. Frame (Blender): origin at the top of the ledge's wall-side edge middle; +X = out
# into the hall (the dressing mirrors it for the east ledge), Y = Unity z, top at z 0 (the walking face).

STEP_H = 1.0
STEP_STRAP = 0.5


def bent_strap(name, x, width, out, T, H, rc, mat, coll):
    """An iron strap bent round the block like the sheet's: along the top from the wall (y 0) out to the hall face,
    down it and back under, the two bends round (centre-line radius rc), the section width x T, its edges rounded.
    The strap's inner faces lie on the block's top (z 0), hall face (y out) and bottom (z -H)."""
    yc, zt, zb = out + T / 2, T / 2, -H - T / 2          # the centre line's face, top and bottom
    path = [(0.0, zt)]
    seg = 10
    for k in range(seg + 1):                             # top bend: from straight along +Y to straight down
        a = math.pi / 2 * (1 - k / seg)
        path.append((yc - rc + rc * math.cos(a), zt - rc + rc * math.sin(a)))
    for k in range(seg + 1):                             # bottom bend
        a = -math.pi / 2 * k / seg
        path.append((yc - rc + rc * math.cos(a), zb + rc + rc * math.sin(a)))
    path.append((0.0, zb))
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    for i, (y, z) in enumerate(path):
        # the path's normal (in the YZ plane) from the neighbouring points
        p0 = Vector(path[max(i - 1, 0)]); p1 = Vector(path[min(i + 1, len(path) - 1)])
        t = (p1 - p0).normalized()
        n = Vector((-t.y, t.x))                          # left of the direction: outward for this winding
        ring = []
        for (dx, dn) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            q = Vector((y, z)) + n * (dn * T / 2)
            ring.append(bm.verts.new((x + dx * width / 2, q.x, q.y)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(4):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % 4], rings[i + 1][(k + 1) % 4], rings[i + 1][k]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    me.materials.append(mat)
    coll.objects.link(ob)
    bev = ob.modifiers.new("round", 'BEVEL')
    bev.limit_method = 'ANGLE'
    bev.angle_limit = math.radians(50)
    bev.width = min(0.022, T * 0.4)
    bev.segments = 3
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=bev.name)
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob


def make_doorstep(coll, out, along, name):
    """One doorstep: `out` m from the wall, `along` m long, STEP_H deep. Built with its length on X (the wood's grain
    runs along X): X = along the ledge (Unity z), +Y = out into the hall, top at z 0; origin at the wall-side top edge's
    middle. Thick deck boards on top, the hall face in three courses, end grain showing at the ends; near each end a
    broad iron strap over the top, down the hall face and under, with big domed rivets."""
    wood, iron = mat_wood(), mat_iron()
    parts = []
    L = along - 0.02
    n = max(2, round(out / 0.55))
    pw = out / n
    for i in range(n):
        dz = (0.0, -0.008, -0.003, -0.006)[i % 4]
        dl = (0.0, -0.02, 0.01, -0.01)[i % 4]
        parts.append(rounded_box("step deck board", (L + dl, pw - 0.014, 0.16 + dz), (0, pw * (i + 0.5), -0.08 + dz / 2), 0.045, 5, wood, coll))
    courses = 2
    ch = (STEP_H - 0.16) / courses
    for k in range(courses):
        z = -0.16 - ch * (k + 0.5)
        dy = (0.0, -0.012, 0.006)[k % 3]
        parts.append(rounded_box("step course", (L - 0.03 * (k % 2), out - 0.02 + dy, ch - 0.014), (0, (out - 0.02 + dy) / 2, z), 0.045, 5, wood, coll))
    T = 0.07                                            # the straps' thickness
    for e in (-1, 1):
        x = e * (along / 2 - STEP_STRAP / 2 - 0.12)
        parts.append(bent_strap("step strap", x, STEP_STRAP, out, T, STEP_H, 0.10, iron, coll))
        # big domed rivets: a row of three across the top, two down the hall face
        for yr in (0.25, out / 2, out - 0.25):
            parts.append(dome("strap rivet", 0.095, (x, yr, T), 'Z', 0.6, iron, coll))
        for zr in (-0.25, -STEP_H + 0.25):
            parts.append(dome("strap rivet", 0.12, (x, out + T, zr), 'Y', 0.6, iron, coll))
    return join(parts, name)


def look_step(ob, out_png, ref_png):
    """The A11d view: from the hall, a little above, the long side across the picture."""
    sc = bpy.context.scene
    setup_render(sc)
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    d = Vector((-0.2, 1.0, 0.75)).normalized()        # from the hall (+Y), a little above
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.view_layer.update()
    R = cam.matrix_world.to_3x3()
    right, up = R.col[0], R.col[1]
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]
    cd.ortho_scale = max(max(xs) - min(xs), max(ys) - min(ys)) * 1.08
    cam.location = d * 10 + right * (max(xs) + min(xs)) / 2 + up * (max(ys) + min(ys)) / 2
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1000, 560
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, out_png, out_png.replace(".png", "_cmp.png"), h=420)
    # close: the left strap's top bend, beside the sheet's (the user's crop)
    c = ob.matrix_world @ Vector((-(4.0 / 2 - STEP_STRAP / 2 - 0.12), 1.7, -0.25))
    cd.ortho_scale = 1.1
    cam.location = d * 10 + right * c.dot(right) + up * c.dot(up)
    sc.render.resolution_x, sc.render.resolution_y = 600, 700
    close = out_png.replace(".png", "_bend.png")
    sc.render.filepath = close
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, close, close.replace(".png", "_cmp.png"), h=520, box=(165, 0, 245, 120))


# ------------------------------------------------------------------ part 5: the west landing's stone rail (A11e)
#
# The grey box: "PG west landing rail" x -10 .. -9.8, y 18.5 .. 19.6, z 136.2 .. 137.9 - the low wall on the landing's
# hall edge between the west doorstep and the balcony's apron. Dressed as the sheet's: soft cream stone blocks, a coping
# course of slabs on top, faint veins. Frame (Blender): X = along the rail (Unity z), +Y = toward the hall, origin at the
# middle of the rail's foot on its landing-side face (Unity x -10, y 18.5). The landing-side face stays where the
# collider's is; the picture is 0.3 thick (0.1 more into the hall than the collider, out of anyone's way).

RAIL_LEN = 1.7
RAIL_TALL = 1.1
RAIL_THK = 0.3


def mat_stone():
    """Cream stone like PG_A11e / the kit's PG | stone (#E4D2B0): warm, matte, softly mottled, a few faint veins."""
    m = bpy.data.materials.get("PG | stone") or bpy.data.materials.new("PG | stone")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    N, l = nt.nodes.new, nt.links.new
    out = N("ShaderNodeOutputMaterial")
    bsdf = N("ShaderNodeBsdfPrincipled")
    coord = N("ShaderNodeTexCoord")
    mot = N("ShaderNodeTexNoise")
    mot.inputs["Scale"].default_value = 3.0
    mot.inputs["Detail"].default_value = 4.0
    l(coord.outputs["Object"], mot.inputs["Vector"])
    tone = N("ShaderNodeValToRGB")
    tone.color_ramp.elements[0].position = 0.3
    tone.color_ramp.elements[0].color = (0.62, 0.40, 0.19, 1)
    tone.color_ramp.elements[1].position = 0.75
    tone.color_ramp.elements[1].color = (0.82, 0.58, 0.32, 1)
    l(mot.outputs["Fac"], tone.inputs["Fac"])
    # faint veins: the thin edges of a distorted voronoi
    vor = N("ShaderNodeTexVoronoi")
    vor.feature = 'DISTANCE_TO_EDGE'
    vor.inputs["Scale"].default_value = 2.2
    warp = N("ShaderNodeTexNoise")
    warp.inputs["Scale"].default_value = 2.0
    l(coord.outputs["Object"], warp.inputs["Vector"])
    wv = N("ShaderNodeVectorMath"); wv.operation = 'MULTIPLY_ADD'
    wv.inputs[1].default_value = (0.25, 0.25, 0.25)
    l(warp.outputs["Color"], wv.inputs[0])
    l(coord.outputs["Object"], wv.inputs[2])
    l(wv.outputs["Vector"], vor.inputs["Vector"])
    vr = N("ShaderNodeMapRange")
    vr.inputs["From Min"].default_value = 0.0
    vr.inputs["From Max"].default_value = 0.018
    vr.inputs["To Min"].default_value = 0.88
    vr.inputs["To Max"].default_value = 1.0
    l(vor.outputs["Distance"], vr.inputs["Value"])
    mul = N("ShaderNodeMix"); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'
    mul.inputs["Factor"].default_value = 1.0
    l(tone.outputs["Color"], mul.inputs["A"])
    l(vr.outputs["Result"], mul.inputs["B"])
    # darker in the joints (AO)
    ao = N("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.06
    aor = N("ShaderNodeValToRGB")
    aor.color_ramp.elements[0].position = 0.2
    aor.color_ramp.elements[0].color = (0.55, 0.45, 0.38, 1)
    l(ao.outputs["AO"], aor.inputs["Fac"])
    mul2 = N("ShaderNodeMix"); mul2.data_type = 'RGBA'; mul2.blend_type = 'MULTIPLY'
    mul2.inputs["Factor"].default_value = 1.0
    l(mul.outputs["Result"], mul2.inputs["A"])
    l(aor.outputs["Color"], mul2.inputs["B"])
    l(mul2.outputs["Result"], bsdf.inputs["Base Color"])
    bump = N("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.15
    bump.inputs["Distance"].default_value = 0.004
    l(mot.outputs["Fac"], bump.inputs["Height"])
    l(bump.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.55
    bsdf.inputs["Coat Weight"].default_value = 0.12
    l(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return m


def make_stone_rail(coll):
    """The landing's stone rail (A11e): two pillowy body blocks under two coping slabs that stand a little proud of
    the body on the hall side and the ends, each with its own slight size and tilt so the joints read as laid stone."""
    stone = mat_stone()
    parts = []
    cap = 0.3
    body = RAIL_TALL - cap
    # the body: three blocks, the middle one long, their joints off the coping's (like the sheet's bond)
    cuts = [0.0, 0.5, 1.2, RAIL_LEN]
    for i in range(3):
        a, b = cuts[i], cuts[i + 1]
        dz = (0.0, -0.012, -0.004)[i]
        dy = (0.0, 0.008, -0.006)[i]
        parts.append(rounded_box("rail block", (b - a - 0.025, RAIL_THK - 0.03 + dy, body - 0.015 + dz),
                                 (-RAIL_LEN / 2 + (a + b) / 2, (RAIL_THK + dy) / 2 - 0.015, (body + dz) / 2), 0.06, 5, stone, coll))
    # the coping: three slabs standing proud of the body toward the hall and past the ends, softly pillowed
    ccuts = [0.0, RAIL_LEN / 3, 2 * RAIL_LEN / 3, RAIL_LEN]
    for i in range(3):
        a, b = ccuts[i], ccuts[i + 1]
        ext = (-0.07 if i == 0 else 0.0, 0.07 if i == 2 else 0.0)
        dz = (0.0, 0.01, -0.006)[i]
        slab = rounded_box("rail coping", (b - a - 0.014 - ext[0] + ext[1], RAIL_THK + 0.12, cap - 0.01 + dz),
                           (-RAIL_LEN / 2 + (a + b) / 2 + (ext[0] + ext[1]) / 2, RAIL_THK / 2 + 0.06, body + (cap + dz) / 2), 0.09, 6, stone, coll)
        slab.rotation_euler = (math.radians((0.3, -0.25, 0.15)[i]), 0, 0)
        parts.append(slab)
    return join(parts, "pg_g6_landing_rail")


TRIPO_STONE = os.path.join(HERE, "g6_src", "pg_g6_tripo_in.glb")   # the user's Tripo model of A11e (12-11)


def stone_rail_tripo(coll, courses=1):
    """The landing's stone rail from the user's Tripo model of A11e: the model is a long low bench (1 x 0.25 x 0.3,
    length on X, its hall face toward -Y as it comes). The grey box's rail stands 1.1 m, so two courses of it: scaled
    to the rail's 1.7 m length (0.51 m tall each, 1.078 tall-wise so the two make 1.1), the lower one turned end for
    end so its joints do not line up with the upper's. The landing-side faces lie on y 0 (the collider's face).
    courses=1 (the user's pick, 12-11): one course at the sheet's own proportion, 0.51 m tall under the 1.1 m
    collider."""
    def load():
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=TRIPO_STONE)
        ob = [o for o in bpy.data.objects if o not in before and o.type == 'MESH'][0]
        for c in list(ob.users_collection):
            c.objects.unlink(ob)
        coll.objects.link(ob)
        return ob
    k = RAIL_LEN / 1.0
    zk = RAIL_TALL / (2 * 0.3 * k) if courses == 2 else 1.0
    obs = []
    for course in range(courses):
        ob = load()
        ob.scale = (k, k, k * zk)
        # its front (-Y as it comes) turned to the hall (+Y) by a half turn, never a mirror (negative scale flips faces);
        # two courses: the lower one not turned, so the joints differ
        ob.rotation_euler = (0, 0, 0.0 if (course == 0 and courses == 2) else math.pi)
        bpy.context.view_layer.update()
        pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        ob.location.x -= (min(p.x for p in pts) + max(p.x for p in pts)) / 2
        ob.location.y -= min(p.y for p in pts)              # the landing-side face on y 0
        ob.location.z -= min(p.z for p in pts) - course * RAIL_TALL / 2
        bpy.context.view_layer.update()
        obs.append(ob)
    return obs


def look_stone_multi(obs, out_png, ref_png):
    pts = [o.matrix_world @ Vector(c) for o in obs for c in o.bound_box]
    e = bpy.data.objects.new("bounds", None)
    bpy.context.scene.collection.objects.link(e)

    class B:                                             # a stand-in with the joint bound box for look_stone
        matrix_world = e.matrix_world
        bound_box = [(x, y, z) for x in (min(p.x for p in pts), max(p.x for p in pts))
                     for y in (min(p.y for p in pts), max(p.y for p in pts))
                     for z in (min(p.z for p in pts), max(p.z for p in pts))]
    look_stone(B, out_png, ref_png)


def look_stone(ob, out_png, ref_png):
    """The A11e view: from the hall side a little above, the rail's length across the picture."""
    sc = bpy.context.scene
    setup_render(sc)
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    d = Vector((-0.35, 1.0, 0.5)).normalized()
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.view_layer.update()
    R = cam.matrix_world.to_3x3()
    right, up = R.col[0], R.col[1]
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]
    cd.ortho_scale = max(max(xs) - min(xs), max(ys) - min(ys)) * 1.1
    cam.location = d * 10 + right * (max(xs) + min(xs)) / 2 + up * (max(ys) + min(ys)) / 2
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 900, 700
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, out_png, out_png.replace(".png", "_cmp.png"), h=420)


# ------------------------------------------------------------------ part 6: the crank servant (A13f)
#
# The user's pick (12-11): the white knight worker from pg-floor's people split (the user's Tripo GLB of A13), painted
# black - no new model. Its cream body, head, shirt and hands go dark like the sheet's black knight; the apron's brown,
# the boots and the brass keep their colour. A copy of the shared people atlas (2K) carries the dark paint, so the
# other people keep theirs. The grey box stands him at (13.8, SkyY, 129.6) facing west (-90).

PEOPLE_BLEND = os.path.join(HERE, "people_src", "pg_people_split.blend")
SERVANT_TEX = os.path.join(HERE, "g6_src", "pg_g6_servant_basecolor.png")


def paint_dark(src_img, out_path, size=2048):
    """The atlas with its pale, low-saturation colours (the white pieces' cream, skin) turned to the sheet's dark
    brown-black, keeping their shading; saturated colours (leather, brass) stay."""
    import numpy as np
    w, h = src_img.size
    a = np.array(src_img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    rgb = a[..., :3]
    mx, mn = rgb.max(-1), rgb.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    val = mx
    # weight: pale and greyish -> 1, saturated or dark -> 0 (soft edges)
    ws = np.clip((0.64 - sat) / 0.05, 0, 1)            # takes the skin (gloved dark like the sheet's), leaves brass
    wv = np.clip((val - 0.68) / 0.08, 0, 1)            # the apron's brown stays under 0.68
    wgt = (ws * wv)[..., None]
    dark = np.array([0.33, 0.255, 0.21], dtype=np.float32)        # the sheet's knight, in sRGB
    shade = (val / 0.92)[..., None] ** 1.3
    rgb[:] = rgb * (1 - wgt) + dark * shade * wgt
    out = bpy.data.images.new("servant", w, h, alpha=True)
    out.pixels[:] = a.ravel()
    if size and size < w:
        out.scale(size, size)
    out.filepath_raw = out_path
    out.file_format = 'PNG'
    out.save()
    return out


def make_servant(coll):
    with bpy.data.libraries.load(PEOPLE_BLEND, link=False) as (src, dst):
        dst.objects = ["PG person knight worker"]
    ob = dst.objects[0]
    coll.objects.link(ob)
    ob.location = (0, 0, 0)
    ob.name = "pg_g6_crank_servant"
    m = ob.data.materials[0].copy()
    m.name = "PG | people_dark"
    tex = next(n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image and n.image.colorspace_settings.name == 'sRGB')
    os.makedirs(os.path.dirname(SERVANT_TEX), exist_ok=True)
    tex.image = paint_dark(tex.image, SERVANT_TEX)
    ob.data.materials[0] = m
    return ob


def look_servant(ob, out_png, ref_png):
    """The A13f view: 3/4 from his front left."""
    sc = bpy.context.scene
    setup_render(sc)
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    d = Vector((0.55, -1.0, 0.12)).normalized()                  # he faces -Y
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.view_layer.update()
    R = cam.matrix_world.to_3x3()
    right, up = R.col[0], R.col[1]
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]
    cd.ortho_scale = max(max(xs) - min(xs), max(ys) - min(ys)) * 1.08
    cam.location = d * 10 + right * (max(xs) + min(xs)) / 2 + up * (max(ys) + min(ys)) / 2
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 500, 900
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, out_png, out_png.replace(".png", "_cmp.png"), h=700)


# ------------------------------------------------------------------ preview render + side-by-side with the sheet cell

def setup_render(sc):
    # Cycles: the AO in the shaders and the soft contact shading the sheet has
    try:
        sc.render.engine = 'CYCLES'
    except TypeError:
        sc.render.engine = 'BLENDER_EEVEE_NEXT'
    if sc.render.engine == 'CYCLES':
        sc.cycles.samples = 96
        sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 900, 900
    sc.render.film_transparent = True             # composited onto white in side_by_side; the world only lights
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("pg_white")
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (1, 1, 1, 1)
    bg.inputs["Strength"].default_value = 0.55
    sc.world = w
    # key + fill like the sheet: soft light from upper left front
    for name, rot, energy in (("key", (math.radians(45), 0, math.radians(-30)), 4.0),
                              ("fill", (math.radians(65), 0, math.radians(140)), 1.2)):
        ld = bpy.data.lights.new(name, 'SUN')
        ld.energy = energy
        ld.angle = math.radians(12)
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = rot
        sc.collection.objects.link(lo)


def look(ob, out_png, ref_png):
    sc = bpy.context.scene
    setup_render(sc)
    # sheet view: seen 3/4 from above, the slat's length rising from lower left to upper right at about 58 degrees on
    # screen; the object's yaw is searched so the projection matches, the ortho frame fitted to the part.
    cd = bpy.data.cameras.new("cam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    d = Vector((1.0, -1.0, 1.15)).normalized()
    cam.location = d * 12
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.view_layer.update()
    R = cam.matrix_world.to_3x3()
    right, up = R.col[0], R.col[1]
    best = None
    for deg in range(0, 360, 1):
        a = math.radians(deg)
        ax = Vector((math.cos(a), math.sin(a), 0))
        ang = math.degrees(math.atan2(ax.dot(up), ax.dot(right)))
        err = abs(ang - 58)
        if best is None or err < best[0]:
            best = (err, a)
    ob.rotation_euler = (0, 0, best[1])
    bpy.context.view_layer.update()
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]
    cd.ortho_scale = max(max(xs) - min(xs), max(ys) - min(ys)) * 1.12
    cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
    cam.location = d * 12 + right * cx + up * cy
    sc.camera = cam
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, out_png, out_png.replace(".png", "_cmp.png"))
    # the near (lower left) end, close: same view, the frame on the end's bosses
    end = Vector((-SLAT_W / 2, 0, SLAT_ZC))
    pw = ob.matrix_world @ end
    cd.ortho_scale = 1.35
    cam.location = d * 12 + right * pw.dot(right) + up * (pw.dot(up) + 0.15)
    close = out_png.replace(".png", "_end.png")
    sc.render.filepath = close
    bpy.ops.render.render(write_still=True)
    side_by_side(ref_png, close, close.replace(".png", "_cmp.png"), box=REF_END)


# the sheet cell's near end (pixels, top-left origin) for the close-up
REF_END = (0, 120, 140, 220)


def side_by_side(a_png, b_png, out_png, h=700, box=None):
    import numpy as np
    def load(p):
        im = bpy.data.images.load(p)
        w, hh = im.size
        a = np.empty(w * hh * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        a = a.reshape(hh, w, 4)
        if box is not None and p == a_png:
            x0, y0, x1, y1 = box
            a = a[hh - y1:hh - y0, x0:x1]
            hh, w = a.shape[0], a.shape[1]
        # nearest resample to height h
        ys = (np.arange(h) * hh / h).astype(int)
        nw = int(w * h / hh)
        xs = (np.arange(nw) * w / nw).astype(int)
        return a[ys][:, xs]
    A, B = load(a_png), load(b_png)
    # the render is transparent: over white like the sheet
    B[..., :3] = B[..., :3] * B[..., 3:4] + (1 - B[..., 3:4])
    gap = np.ones((h, 30, 4), dtype=np.float32)
    C = np.concatenate([A, gap, B], axis=1)
    C[..., 3] = 1
    im = bpy.data.images.new("cmp", C.shape[1], C.shape[0], alpha=False)
    im.pixels.foreach_set(C.ravel())
    im.filepath_raw = out_png
    im.file_format = 'PNG'
    im.save()


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    part = argv[0] if argv else "slat"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new("G6 louvers")
    bpy.context.scene.collection.children.link(coll)
    os.makedirs(STILLS, exist_ok=True)
    if part == "slat":
        ob = make_slat(coll)
        dims = ob.dimensions
        print("SLAT dims (m): %.3f x %.3f x %.3f" % tuple(dims))
        bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        print("SLAT z range: %.3f .. %.3f" % (min(p.z for p in bb), max(p.z for p in bb)))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g6_louvers.blend"))
        look(ob, os.path.join(STILLS, "pg_g6_slat_v15.png"), os.path.join(STILLS, "ref", "pg_g6_ref_A11a_louver_slat.png"))
    elif part == "stone":
        ob = make_stone_rail(coll)
        print("STONE dims (m): %.3f x %.3f x %.3f" % tuple(ob.dimensions))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g6_louvers.blend"))
        look_stone(ob, os.path.join(STILLS, "pg_g6_stone_v3.png"), os.path.join(STILLS, "ref", "pg_g6_ref_A11e_stone_ledge.png"))
    elif part == "stone_tripo":
        obs = stone_rail_tripo(coll)
        for o in obs:
            print("STONE course dims (m): %.3f x %.3f x %.3f" % tuple(o.dimensions))
        bpy.ops.object.select_all(action='DESELECT')
        for o in obs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = obs[0]
        both = obs[0]
        look_stone_multi(obs, os.path.join(STILLS, "pg_g6_stone_tripo_v2.png"), os.path.join(STILLS, "ref", "pg_g6_ref_A11e_stone_ledge.png"))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g6_louvers.blend"))
    elif part == "servant":
        ob = make_servant(coll)
        print("SERVANT dims (m): %.3f x %.3f x %.3f" % tuple(ob.dimensions))
        look_servant(ob, os.path.join(STILLS, "pg_g6_servant_v3.png"), os.path.join(STILLS, "ref", "pg_g6_ref_A13f_crank_servant.png"))
    elif part == "step":
        e = make_doorstep(coll, 1.7, 4.0, "pg_g6_doorstep_E")
        w = make_doorstep(coll, 1.2, 4.0, "pg_g6_doorstep_W")
        w.location = (5.5, 0, 0)
        print("STEP E dims (m): %.3f x %.3f x %.3f" % tuple(e.dimensions))
        print("STEP W dims (m): %.3f x %.3f x %.3f" % tuple(w.dimensions))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g6_louvers.blend"))
        bpy.data.objects.remove(w, do_unlink=True)
        look_step(e, os.path.join(STILLS, "pg_g6_step_v5.png"), os.path.join(STILLS, "ref", "pg_g6_ref_A11d_doorstep.png"))
    elif part == "crank":
        ob = make_crank(coll)
        print("CRANK dims (m): %.3f x %.3f x %.3f" % tuple(ob.dimensions))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g6_louvers.blend"))
        look_crank(ob, os.path.join(STILLS, "pg_g6_crank_v9.png"), os.path.join(STILLS, "ref", "pg_g6_ref_A11c_crank_machine.png"))
    elif part == "rail":
        # the A11b look: six slats (tilted - flat - tilted ...) between the two rails cut to six
        slats = place_slats(coll, 6, (68, 0))
        rails = [make_rail(coll, 6, -1), make_rail(coll, 6, 1)]
        full = make_rail(coll, 21, 1)
        print("RAIL full: length %.2f, z %.3f .. %.3f, x %.3f .. %.3f" % (full.dimensions.y, RAIL_BOT, RAIL_TOP,
              min((full.matrix_world @ Vector(c)).x for c in full.bound_box), max((full.matrix_world @ Vector(c)).x for c in full.bound_box)))
        bpy.data.objects.remove(full, do_unlink=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "pg_g6_louvers.blend"))
        look_frame(slats + rails, os.path.join(STILLS, "pg_g6_rail_v7.png"), os.path.join(STILLS, "ref", "pg_g6_ref_A11b_louver_frame_six.png"))


main()
