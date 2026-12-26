"""Royal menagerie test piece: the tigers' meat winch (R1121, 2026-12-21, the user: "확정, 시험 한 점").

    blender -b --factory-startup --python rm_t0_winch.py -- [stills] [export]

Sheet RM_A03 (left: a honey-wood lattice A-frame winch on small cream feet, a drum wound with rope, a honey-wood spoked
wheel with a gold hub on one side). Six of them stand on the tiger hill's top, one a meat line
(RoyalMenagerieBuilder.Devices: "RM winch wheel <k>" at T.LineGround(k, T.WinchR - .45, 1.3), turned
T.YawUp(lb) + T.LineTurn(k, T.WinchR) - its local x runs down the line toward the rail, its local z along the ring).

Two models, both written in that host's frame (Blender origin = the drum's axle, Blender x = the host's x = down the
line, Blender y = the host's z = the axle, Blender z = up; the ground 1.3 m below):
  RM_T0_WinchDrum  - drum, wound rope, side wheel, axle: hangs on "RM winch wheel <k>" and turns with it (the movers
                     spin it about the axle while a lump is on its way);
  RM_T0_WinchFrame - the two A-frames, base beams, bearing blocks, cream feet and the rope's run down to its groove:
                     placed by RoyalMenagerieDressing.Test.cs at the host's place and rest turn (it does not turn).
Covered graybox pieces: the wheel's cylinder and spoke, the winch post. The rope groove and rope strips stay.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bmesh, bpy                       # noqa: E402
from mathutils import Matrix, Vector    # noqa: E402
import rm_kit as k                      # noqa: E402

GROUND = -1.3            # the hill under the axle (the host stands 1.3 m above T.LineGround)
AXLE_Y = (-.72, .86)     # the axle's ends along Blender y
DRUM_R, DRUM_HALF = .34, .46
FLANGE_R, FLANGE_T = .52, .08
ROPE_TURNS = 7
ROPE_T = (2 * DRUM_HALF - .02) / ROPE_TURNS / 2      # a coil's half thickness
ROPE_COIL_R = DRUM_R + ROPE_T
WHEEL_Y, WHEEL_R, WHEEL_T = .76, .48, .07
FRAME_Y = .62            # the two ends' planes (the bearings)
LEG_T = .17


def _turn_to_y(bm):
    """A lathe is turned round Blender z; the axle runs along Blender y."""
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-90), 3, "X"))
    return bm


def _obj(name, bm, col, slots, at=(0, 0, 0), bev=None):
    ob = k.new_object(name, bm, col, slots)
    ob.location = at
    bpy.context.view_layer.update()
    k.surface_uvs(ob)
    if bev:
        k.bevel(ob, bev, 2)
    return ob


def _box(name, col, slot, size, at, rot=None, bev=.015):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if rot is not None:
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=rot)
    return _obj(name, bm, col, (slot,), at, bev)


def _beam(name, col, slot, a, b, t, bev=.015):
    """A square timber from a to b (Blender points), t thick."""
    a, b = Vector(a), Vector(b)
    d = b - a
    rot = d.to_track_quat("Z", "Y").to_matrix()
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(t, t, d.length), verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=rot)
    return _obj(name, bm, col, (slot,), (a + b) * .5, bev)


def _board(name, col, slot, a, b, width, thick, normal, bev=.03):
    """A flat timber from a to b: `width` across, `thick` along `normal` (the way its broad face looks)."""
    a, b = Vector(a), Vector(b)
    z = (b - a).normalized()
    y = Vector(normal)
    y = (y - z * y.dot(z)).normalized()
    x = y.cross(z)
    rot = Matrix((x, y, z)).transposed()
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(width, thick, (b - a).length), verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=rot)
    return _obj(name, bm, col, (slot,), (a + b) * .5, bev)


def _foot(name, col, slot, at, half=.2, top=.15, h=.25):
    """A cream block, its top edge chamfered in (the sheet's feet)."""
    c = math.sqrt(2)
    bm = k.lathe([(0, 0), (half * c, 0), (half * c, h * .55), (top * c, h), (0, h)], 4, start=45.0, smooth=False)
    return _obj(name, bm, col, (slot,), at, .035)


def _rod(name, col, slot, a, b, r, seg=16):
    """A round rod from a to b."""
    a, b = Vector(a), Vector(b)
    d = b - a
    bm = k.lathe([(0, 0), (r, 0), (r, d.length), (0, d.length)], seg)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=d.to_track_quat("Z", "Y").to_matrix())
    return _obj(name, bm, col, (slot,), a)


def _ball(name, col, slot, at, r, seg=16):
    prof = [(r * math.sin(math.pi * i / 8), -r * math.cos(math.pi * i / 8)) for i in range(9)]
    return _obj(name, k.lathe(prof, seg), col, (slot,), at)


def _ring(name, col, slot, R, r, y, seg=48, sides=10):
    """A torus round the axle: ring radius R, tube radius r, at y."""
    prof = [(R + r * math.cos(2 * math.pi * i / sides), r * math.sin(2 * math.pi * i / sides)) for i in range(sides + 1)]
    bm = _turn_to_y(k.lathe(prof, seg))
    return _obj(name, bm, col, (slot,), (0, y, 0))


def _twisted_coil(name, col, R, y, r, strands=3, twists=14, seg=60, sides=5):
    """A coil of laid rope round the axle at y: `strands` strands twisted about the coil's centre line (radius R, the
    rope's half thickness r) - the sheet's fat twisted rope as shape, not as a picture."""
    bm = bmesh.new()
    off, sr = r * .48, r * .58
    for k_ in range(strands):
        rings = []
        for i in range(seg):
            t = 2 * math.pi * i / seg
            ph = twists * t + 2 * math.pi * k_ / strands
            out = Vector((math.cos(t), 0, math.sin(t)))
            c = out * (R + off * math.cos(ph)) + Vector((0, y + off * math.sin(ph), 0))
            ring = []
            for j in range(sides):
                a = 2 * math.pi * j / sides
                ring.append(bm.verts.new(c + out * (sr * math.cos(a)) + Vector((0, sr * math.sin(a), 0))))
            rings.append(ring)
        for i in range(seg):
            r0, r1 = rings[i], rings[(i + 1) % seg]
            for j in range(sides):
                f = bm.faces.new((r0[j], r0[(j + 1) % sides], r1[(j + 1) % sides], r1[j]))
                f.smooth = True
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _obj(name, bm, col, ("rope",))
    uv = ob.data.uv_layers[0].data
    per = seg * sides                      # faces per strand, in build order: strand, segment, side
    for p in ob.data.polygons:
        i = (p.index % per) // sides
        j = p.index % sides
        for li, (di, dj) in zip(p.loop_indices, ((0, 0), (0, 1), (1, 1), (1, 0))):
            uv[li].uv = ((i + di) / seg * 2 * math.pi * R * .25, (j + dj) / sides * .06)
    return ob


def drum(col):
    """The turning part: drum with flanges, its wound rope, the side wheel, the axle."""
    parts = []
    prof = [(0, -DRUM_HALF - FLANGE_T), (FLANGE_R - .02, -DRUM_HALF - FLANGE_T), (FLANGE_R, -DRUM_HALF - FLANGE_T + .02),
            (FLANGE_R, -DRUM_HALF - .02), (FLANGE_R - .02, -DRUM_HALF), (DRUM_R, -DRUM_HALF),
            (DRUM_R, DRUM_HALF), (FLANGE_R - .02, DRUM_HALF), (FLANGE_R, DRUM_HALF + .02),
            (FLANGE_R, DRUM_HALF + FLANGE_T - .02), (FLANGE_R - .02, DRUM_HALF + FLANGE_T), (0, DRUM_HALF + FLANGE_T)]
    parts.append(_obj("RM winch drum", _turn_to_y(k.lathe(prof, 48)), col, ("wood",)))
    # the wound rope: one layer of fat laid coils, side by side
    for i in range(ROPE_TURNS):
        y = -DRUM_HALF + .01 + ROPE_T * (2 * i + 1)
        parts.append(_twisted_coil("RM winch rope coil", col, ROPE_COIL_R, y, ROPE_T))
    # the side wheel: a fat wooden rim, six spokes, a gold hub with a ball
    parts.append(_ring("RM winch wheel rim", col, "wood", WHEEL_R, WHEEL_T, WHEEL_Y, 48, 10))
    for i in range(6):
        a = math.radians(30 + 60 * i)
        tip = Vector((math.cos(a) * WHEEL_R, WHEEL_Y, math.sin(a) * WHEEL_R))
        parts.append(_beam("RM winch wheel spoke", col, "wood", (0, WHEEL_Y, 0), tip, .085, .015))
    hub = [(0, -.06), (.15, -.06), (.17, -.03), (.17, .03), (.15, .06), (0, .06)]
    parts.append(_obj("RM winch wheel hub", _turn_to_y(k.lathe(hub, 24)), col, ("gold",), (0, WHEEL_Y, 0)))
    parts.append(_ball("RM winch wheel hub ball", col, "gold", (0, WHEEL_Y + .1, 0), .1, 20))
    # the axle, through the bearings
    parts.append(_rod("RM winch axle", col, "gold", (0, AXLE_Y[0], 0), (0, WHEEL_Y, 0), .05))
    parts.append(_ball("RM winch axle cap", col, "gold", (0, AXLE_Y[0], 0), .075, 16))
    return parts


def frame(col):
    """The standing part (sheet A03): a chunky trestle of broad planks - four legs splayed out both ways on chamfered
    cream feet, a deep top rail and bottom rail along each long side and each end with a flat X brace set in between,
    big gold dome bolts where timbers meet; the rope's drop to its groove. (12-21, the user: "시트처럼 두툼하게 해줘".)"""
    parts = []
    top_x, top_z = .6, -.3                       # the legs' tops (the top rails clear the flanges: radius .52)
    foot_x, foot_z = .76, GROUND + .25
    spread_y = .24                               # how much further out along the axle a foot stands than its top
    low_z = GROUND + .42                         # the bottom rails, just over the feet
    LEG, RAIL_H, RAIL_D, BRACE_W, BRACE_T = .26, .22, .16, .2, .1

    def f(z):                                    # 0 at the top, 1 at the foot
        return (z - top_z) / (foot_z - top_z)

    def lx(z):
        return top_x + (foot_x - top_x) * f(z)

    def ly(z):
        return FRAME_Y + spread_y * f(z)
    X, Y = (1, 0, 0), (0, 1, 0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(_board("RM winch leg", col, "wood", (sx * foot_x, sy * (FRAME_Y + spread_y), foot_z - .08),
                                (sx * top_x, sy * FRAME_Y, top_z + .12), LEG, LEG, X, .035))
            parts.append(_foot("RM winch foot", col, "marble", (sx * foot_x, sy * (FRAME_Y + spread_y), GROUND)))
            for z in (top_z, low_z):             # gold dome bolts: on the leg's long-side face and its end face
                parts.append(_ball("RM winch bolt", col, "gold", (sx * (lx(z) + LEG * .5), sy * (ly(z) - .02), z), .055, 14))
                parts.append(_ball("RM winch bolt", col, "gold", (sx * (lx(z) - .02), sy * (ly(z) + LEG * .5), z), .055, 14))
        # the long side: a deep top rail and bottom rail, a flat X between them set just inside
        parts.append(_board("RM winch top rail", col, "wood", (sx * top_x, -FRAME_Y - .16, top_z), (sx * top_x, FRAME_Y + .16, top_z),
                            RAIL_H, RAIL_D, X))
        parts.append(_board("RM winch bottom rail", col, "wood", (sx * lx(low_z), -ly(low_z) - .14, low_z),
                            (sx * lx(low_z), ly(low_z) + .14, low_z), RAIL_H, RAIL_D, X))
        z0, z1 = top_z - RAIL_H * .5, low_z + RAIL_H * .5
        for a in (-1, 1):
            p0 = Vector((sx * (lx(z0) + .04), a * (ly(z0) - LEG * .4), z0))
            p1 = Vector((sx * (lx(z1) + .04), -a * (ly(z1) - LEG * .4), z1))
            parts.append(_board("RM winch side brace", col, "wood", p0, p1, BRACE_W, BRACE_T, X, .02))
    # the ends: the same rails and X, a post up to the bearing block and its gold cap
    for sy in (-1, 1):
        parts.append(_board("RM winch end bar", col, "wood", (-top_x - .14, sy * FRAME_Y, top_z), (top_x + .14, sy * FRAME_Y, top_z),
                            RAIL_H, RAIL_D, Y))
        parts.append(_board("RM winch end low bar", col, "wood", (-lx(low_z) - .14, sy * ly(low_z), low_z),
                            (lx(low_z) + .14, sy * ly(low_z), low_z), RAIL_H, RAIL_D, Y))
        z0, z1 = top_z - RAIL_H * .5, low_z + RAIL_H * .5
        for a in (-1, 1):
            p0 = Vector((a * (lx(z0) - LEG * .4), sy * (ly(z0) + .04), z0))
            p1 = Vector((-a * (lx(z1) - LEG * .4), sy * (ly(z1) + .04), z1))
            parts.append(_board("RM winch end brace", col, "wood", p0, p1, BRACE_W, BRACE_T, Y, .02))
        parts.append(_board("RM winch bearing post", col, "wood", (0, sy * FRAME_Y, top_z), (0, sy * FRAME_Y, -.1), .2, .16, Y))
        parts.append(_box("RM winch bearing", col, "wood", (.28, .16, .2), (0, sy * FRAME_Y, -.02), bev=.03))
        parts.append(_box("RM winch bearing cap", col, "gold", (.3, .18, .045), (0, sy * FRAME_Y, .1), bev=.012))
    # the rope's drop: off the drum's underside to the groove's start (the graybox rope runs on from there)
    parts.append(_rod("RM winch rope run", col, "rope", (.04, 0, -ROPE_COIL_R - .02), (.2, 0, GROUND + .05), ROPE_T * .8, 10))
    return parts


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cd = bpy.data.collections.new("RM t0 drum")
    cf = bpy.data.collections.new("RM t0 frame")
    for c in (cd, cf):
        bpy.context.scene.collection.children.link(c)
    drum(cd)
    frame(cf)
    bpy.context.view_layer.update()
    k.join([o for o in cd.all_objects if o.type == "MESH"], "RM t0 drum")     # one renderer a model
    k.join([o for o in cf.all_objects if o.type == "MESH"], "RM t0 frame")
    print("RM_T0 tris drum", k.tris(cd.all_objects), "frame", k.tris(cf.all_objects))
    return cd, cf


def stills():
    k.preview_materials()
    sc, cam = k.still_setup(900, 760, lens=60)
    k.neutral_light(sc)
    out = os.path.join(HERE, "stills", "t0")
    os.makedirs(out, exist_ok=True)
    ref = k.crop(k.sheet("A03"), (15, 385, 265, 620), os.path.join(out, "_ref_winch.png"))
    tmp = os.path.join(out, "_tmp.png")
    # the sheet's view: the wheel to the left and front, the drum going away to the right, from a little above
    k.aim(cam, (0, .1, -.45), 118, 14, 5.0)
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    k.compare(ref, tmp, os.path.join(out, "winch_compare.png"))
    k.aim(cam, (0, .1, -.45), -40, 22, 5.4)
    sc.render.filepath = os.path.join(out, "winch_back.png")
    bpy.ops.render.render(write_still=True)
    os.remove(tmp)
    print("STILLS", out)


def export(cd, cf):
    for c, model in ((cd, "RM_T0_WinchDrum"), (cf, "RM_T0_WinchFrame")):
        print("RM_EXPORT", k.export(c.name, model, "T0", None, lod=False))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    cd, cf = build()
    if "stills" in args:
        stills()
    if "export" in args:
        export(cd, cf)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_t0_winch.blend"))
