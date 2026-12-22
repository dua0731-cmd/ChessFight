# Sword skins Set2, queen (Morpho Wing A2): Tripo model fixed in Blender instead of a re-roll (user, 12-16:
# "퀸은 블렌더에서 조절 해주고").
#  1. Guard too thick from the side (a boxy block, 0.104 deep against the 0.064 grip): the guard body (part 0) is
#     squashed to GUARD_Y of its depth around the blade plane; its pearls, sapphire and wing panels keep their shape
#     and only move in with the surface (their centre depth times GUARD_Y).
#  2. Grip rings came out as one smooth cylinder cut into 9 parts: each of the 9 grip parts is replaced by a clean
#     lathed ring over the same height range (same part name, so the part list stays the same): silver rings stand
#     out and are rounded, black bands sit a little lower, the thin middle ring is the blue one (sheet: black / silver
#     bands with one blue ring).
# Run: blender -b --python fix_queen_tripo.py
# In:  queen_skin2_tripo.fbx (Tripo export as the user sent it, 68 parts, z 0 pommel .. 1 tip, y = thickness)
# Out: queen_skin2_fixed.blend + queen_skin2_tripo_fixed.fbx (the model the later paint / build steps start from)
import bpy, bmesh, math, os, mathutils
HERE = os.path.dirname(os.path.abspath(__file__))
GUARD_Y = 0.6
GUARD_BODY = "tripo_part_0"
# guard ornaments (pearls, sapphire, wing panels) that move in with the squashed surface
GUARD_ORN = [64, 16, 35, 28, 12, 13, 31, 40, 39, 18, 37, 4, 38, 7, 50, 33, 51, 14, 25, 41, 45, 46, 15, 17]
# grip parts, pommel to guard: (part, look) - look decides the ring profile; colours are decided at paint time
# (README: black = thick bands, silver = thin raised rings, blue = the thinnest middle ring)
GRIP = [(23, "black"), (32, "silver"), (24, "black"), (29, "silver"), (20, "silver"), (26, "blue"),
        (27, "black"), (34, "silver"), (21, "black")]
GRIP_LO, GRIP_HI = 0.121, 0.267      # pommel collar top .. guard bottom
R_BLACK, R_SILVER, R_BLUE = 0.0305, 0.0345, 0.0335
SEG = 72

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(HERE, "queen_skin2_tripo.fbx"))
obj = {o.name: o for o in bpy.data.objects if o.type == 'MESH'}
for o in obj.values():  # bake transforms so every part works in the same model space
    o.data.transform(o.matrix_world); o.matrix_world = mathutils.Matrix.Identity(4)

def wco(o):
    return [v.co for v in o.data.vertices]

# 1. guard
body = obj[GUARD_BODY]
for v in body.data.vertices:
    v.co.y *= GUARD_Y
for i in GUARD_ORN:
    o = obj[f"tripo_part_{i}"]
    ys = [c.y for c in wco(o)]
    cy = (min(ys) + max(ys)) / 2
    dy = cy * (GUARD_Y - 1)
    for v in o.data.vertices:
        v.co.y += dy

# 2. grip: bounds between neighbouring parts (midpoints of their overlaps), then one lathed ring per part
spans = []
for i, _ in GRIP:
    zs = [c.z for c in wco(obj[f"tripo_part_{i}"])]
    spans.append((min(zs), max(zs)))
cuts = [GRIP_LO] + [(spans[k][1] + spans[k + 1][0]) / 2 for k in range(len(spans) - 1)] + [GRIP_HI]

def profile(look, z0, z1):
    """(z, r) points from bottom to top of one ring."""
    h = z1 - z0; pts = []
    n = 14
    for k in range(n + 1):
        t = k / n; z = z0 + h * t
        if look == "black":       # flat band, small round-over at both ends
            e = min(t, 1 - t) * h
            r = R_BLACK - max(0.0, 0.0012 - e) * 0.8
        else:                     # rounded bead
            rr = R_SILVER if look == "silver" else R_BLUE
            r = R_BLACK - 0.0008 + (rr - R_BLACK + 0.0008) * math.sin(math.pi * t) ** 0.6
        pts.append((z, r))
    return pts

for (i, look), z0, z1 in zip(GRIP, cuts[:-1], cuts[1:]):
    name = f"tripo_part_{i}"
    old = obj[name]; mats = list(old.data.materials)
    bpy.data.objects.remove(old, do_unlink=True)
    bm = bmesh.new()
    pts = profile(look, z0, z1)
    rings = []
    for z, r in pts:
        rings.append([bm.verts.new((r * math.cos(2 * math.pi * s / SEG), r * math.sin(2 * math.pi * s / SEG), z))
                      for s in range(SEG)])
    for a, b in zip(rings[:-1], rings[1:]):
        for s in range(SEG):
            bm.faces.new((a[s], a[(s + 1) % SEG], b[(s + 1) % SEG], b[s]))
    for ring, flip in ((rings[0], True), (rings[-1], False)):   # caps (hidden inside the stack, keep it closed)
        f = bm.faces.new(ring[::-1] if flip else ring)
    bm.normal_update()
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    print(f"{name}: {look} ring z {z0:.4f}..{z1:.4f}")

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "queen_skin2_fixed.blend"))
bpy.ops.export_scene.fbx(filepath=os.path.join(HERE, "queen_skin2_tripo_fixed.fbx"), use_selection=False,
                         object_types={'MESH'}, mesh_smooth_type='FACE')
print("done")
