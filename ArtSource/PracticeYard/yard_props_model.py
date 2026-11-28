"""Practice yard props (R893, 2026-11-28, user: "체스 판도 모델링 해줘. 피아노 곡 선정 및 분신 클릭도 모델링 해줘"):
the yard chess board (its frame and one square, the code lays 64) and the five round pads in front of the keyboard -
the three tune pads (one, two, three brass notes), the clone record pad (a brass ring round a red dot) and the
clear pad (a red cross). The pieces are the giant chess course's own (RoyalLibrary/Models/Chess/RlChess*).

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ArtSource/PracticeYard/yard_props_model.py [-- --no-export] [-- --stills]

Built with the Royal Library kit (rl_kit: its material slots, metre UVs and FBX export), written to
Assets/Resources/PracticeYard/Models/<name>.fbx. Frames: Blender x, y, z = Unity x, z, y, metres at the yard's own
size (a chess square 1.2 m, a pad 0.6 m in radius - PracticeYardLayout.ChessSquare / ChessPadRadius). The floor is
z 0; nothing stands more than 6 cm above it (the pawn walks on the floor: these are drawn only, no colliders).

  YardChessFrame   the board's border round the 9.6 m of squares (x, y +-4.8): a walnut band to +-5.25 sloping down
                   to the floor, a brass inlay line, brass corner plates with studs; origin the board's centre
  YardChessSquare  one square, 1.18 m (a 2 cm groove between squares), top z .03 with a soft bevel, one slot
                   ("stone"): the code paints it light / dark / lit; origin its centre
  YardPadTune1..3  a pad: a brass rim, a face (its own object "Face", slot parchment, painted by the code: off / on)
                   and one, two or three brass eighth notes standing on it; origin its centre, the notes read from -y
  YardPadRecord    the same pad, a brass ring and a raised dot ("Mark", slot wax, painted by the code)
  YardPadClear     the same pad, a raised cross ("Mark", slot wax)
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.join(HERE, "..", "PawnRush", "RoyalLibraryModels")
sys.path.insert(0, KIT)
import rl_kit as k   # noqa: E402

k.OUT_REL = "Assets/Resources/PracticeYard"
ZONE = "Models"
BLEND = os.path.join(HERE, "yard_props.blend")
STILLS = os.path.join(HERE, "stills")

SQ = 1.2            # PracticeYardLayout.ChessSquare
HALF = SQ * 4       # 4.8
PAD_R = 0.6         # PracticeYardLayout.ChessPadRadius
SEGS = 48


class Builder:
    """Parts made in scratch bmeshes, copied into one mesh with their slot (rl_r6_chess_model's way)."""

    def __init__(self):
        self.bm = bmesh.new(); self.slots = []

    def add(self, src, slot, M=Matrix.Identity(4)):
        if slot not in self.slots:
            self.slots.append(slot)
        mi = self.slots.index(slot)
        vm = {v: self.bm.verts.new(M @ v.co) for v in src.verts}
        for f in src.faces:
            try:
                nf = self.bm.faces.new([vm[v] for v in f.verts])
            except ValueError:
                continue
            nf.material_index = mi; nf.smooth = f.smooth
        src.free()

    def obj(self, name, col, sharp=math.radians(40)):
        me = bpy.data.meshes.new(name)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        self.bm.to_mesh(me); self.bm.free()
        for s in self.slots:
            me.materials.append(k.slot(s))
        for p in me.polygons:
            p.use_smooth = True
        me.set_sharp_from_angle(angle=sharp)
        o = bpy.data.objects.new(name, me)
        col.objects.link(o)
        k.surface_uvs(o)
        return o


def box_bm(lo, hi, bevel=0.0, segs=1, top_only=False):
    lo, hi = Vector(lo), Vector(hi)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=hi - lo, verts=bm.verts)
    bmesh.ops.translate(bm, vec=(lo + hi) / 2, verts=bm.verts)
    if bevel > 0:
        b = min(bevel, min(hi - lo) * .45)
        edges = list(bm.edges)
        if top_only:
            edges = [e for e in edges if all(v.co.z > hi.z - 1e-6 for v in e.verts)]
        bmesh.ops.bevel(bm, geom=edges, offset=b, segments=segs, profile=.5, affect="EDGES", clamp_overlap=True)
    return bm


def lathe_bm(profile, segs=SEGS):
    """Turned solid: profile [(r, z)] bottom to top; r 0 at an end closes it with a pole."""
    bm = bmesh.new()
    rings = []
    for r, z in profile:
        if r < 1e-6:
            rings.append([bm.verts.new((0, 0, z))])
        else:
            rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / segs), r * math.sin(2 * math.pi * i / segs), z))
                          for i in range(segs)])
    for a, b in zip(rings, rings[1:]):
        for i in range(segs):
            j = (i + 1) % segs
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                bm.faces.new((a[0], b[j], b[i]))
            elif len(b) == 1:
                bm.faces.new((a[i], a[j], b[0]))
            else:
                bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    return bm


def arc(cx, cz, r, a0, a1, n):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cz + r * math.sin(math.radians(a0 + (a1 - a0) * i / n)))
            for i in range(n + 1)]


def prism_bm(outline, z0, z1):
    """A flat shape (outline [(x, y)] counter-clockwise) raised from z0 to z1."""
    bm = bmesh.new()
    f = bm.faces.new([bm.verts.new((x, y, z0)) for x, y in outline])
    ex = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=(0, 0, z1 - z0), verts=[e for e in ex["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def collection(name):
    col = bpy.data.collections.get(name)
    if col:
        for o in list(col.all_objects):
            me = o.data; bpy.data.objects.remove(o)
            if me and me.users == 0:
                bpy.data.meshes.remove(me)
    else:
        col = bpy.data.collections.new(name); bpy.context.scene.collection.children.link(col)
    return col


# ------------------------------------------------------------------ the board
def build_square(col):
    b = Builder()
    h = (SQ - .02) / 2
    b.add(box_bm((-h, -h, -.05), (h, h, .03), .018, 2, top_only=True), "stone")
    return [b.obj("YardChessSquare", col)]


def build_frame(col):
    """The border: walnut from the squares' edge (+-4.8) out to +-5.25, its top at .045 falling in a rounded slope to
    the floor at +-5.4; a brass line inlaid at +-5.0; brass corner plates with a stud each."""
    b = Builder()
    E, W, OUT = HALF, 5.25, 5.42
    # one side's section (distance out from the squares' edge d, height z), swept along a side and mitred at corners
    sect = [(E - .01, -.05), (E - .01, .045)] + [(W - .06 + .06 * math.sin(math.radians(a)), .045 - .06 + .06 * math.cos(math.radians(a)))
                                                    for a in (20, 45, 70)] + [(W + .02, -.03), (OUT, 0.0), (OUT, -.05)]
    for side in range(4):
        rot = Matrix.Rotation(math.radians(90 * side), 4, "Z")
        bm = bmesh.new()
        rows = []
        for d, z in sect:
            # the side along +x at distance d out (y = d); its ends mitred on the diagonals (x = +-d)
            rows.append((bm.verts.new((-d, d, z)), bm.verts.new((d, d, z))))
        for (a0, a1), (c0, c1) in zip(rows, rows[1:]):
            bm.faces.new((a0, a1, c1, c0))
        bm.faces.new((rows[0][0], rows[-1][0], rows[-1][1], rows[0][1]))   # underneath
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        b.add(bm, "varnished", rot)
        # the brass line inlaid in the band, stopping short of the corner plates
        line = box_bm((-4.55, 5.0 - .035, .03), (4.55, 5.0 + .035, .052), .01)
        b.add(line, "brass", rot)
        # a small brass diamond at each square's middle along the side (the ranks and files, without letters)
        for i in range(8):
            x = (i - 3.5) * SQ
            dia = prism_bm([(x, 4.93 + .0), (x + .07, 5.0), (x, 5.07), (x - .07, 5.0)], .03, .056)
            b.add(dia, "brass", rot)
        # the corner plate and its stud
        plate = box_bm((4.62, 4.62, -.04), (5.36, 5.36, .056), .03, 2, top_only=True)
        b.add(plate, "brass", rot)
        stud = lathe_bm([(0, .05), (.11, .05)] + arc(0, .05, .11, 0, 90, 4)[1:], 20)
        bmesh.ops.scale(stud, vec=(1, 1, .35), verts=stud.verts)
        bmesh.ops.translate(stud, vec=(4.99, 4.99, .038), verts=stud.verts)
        b.add(stud, "walnut", rot)
    return [b.obj("YardChessFrame", col)]


# ------------------------------------------------------------------ the pads
def pad_rim(b):
    """The pad's brass rim: a low ring PAD_R + .05 at the floor, rising to .055 round the face."""
    prof = [(PAD_R - .07, -.02), (PAD_R + .06, -.02), (PAD_R + .06, 0.0)] + arc(PAD_R + .0, .0, .06, 0, 60, 3)[1:] \
        + arc(PAD_R - .02, .035, .02, 30, 90, 3)[1:] + [(PAD_R - .07, .055), (PAD_R - .07, -.02)]
    b.add(lathe_bm(prof), "brass")


def pad_face(col, name, slot="parchment"):
    """The face: a disc inside the rim, top .035 (its own object "Face": the code paints it)."""
    f = Builder()
    f.add(lathe_bm([(0, -.01), (PAD_R - .065, -.01), (PAD_R - .065, .03)] + arc(PAD_R - .075, .03, .01, 0, 90, 2)[1:]
                   + [(0, .04)]), slot)
    o = f.obj("Face", col)
    return o


def note_bm(cx, cy, flag=True, h=.034):
    """An eighth note lying on the face, read from -y: a tilted oval head, a stem up (+y) from its right side, a flag."""
    b = bmesh.new()
    head = []
    for i in range(20):
        a = 2 * math.pi * i / 20
        x, y = .075 * math.cos(a), .052 * math.sin(a)
        c, s = math.cos(math.radians(25)), math.sin(math.radians(25))
        head.append((cx + x * c - y * s, cy + x * s + y * c))
    parts = [prism_bm(head, .03, .03 + h)]
    sx = cx + .062
    parts.append(prism_bm([(sx - .014, cy + .01), (sx + .014, cy + .01), (sx + .014, cy + .3), (sx - .014, cy + .3)], .03, .03 + h * .9))
    if flag:
        pts = [(sx + .014, cy + .3), (sx + .014, cy + .23)]
        for i in range(1, 7):
            t = i / 6
            pts.append((sx + .014 + .11 * math.sin(t * math.pi * .8), cy + .23 - .12 * t))
        for i in range(6, 0, -1):
            t = i / 6
            pts.append((sx + .014 + .07 * math.sin(t * math.pi * .8) + .0, cy + .3 - .14 * t))
        parts.append(prism_bm(pts, .03, .03 + h * .8))
    for p in parts:
        bm_copy = p
        vm = {v: b.verts.new(v.co) for v in bm_copy.verts}
        for f in bm_copy.faces:
            b.faces.new([vm[v] for v in f.verts])
        bm_copy.free()
    return b


def beam_bm(x0, x1, y, h=.034):
    return prism_bm([(x0, y - .022), (x1, y - .022), (x1, y + .022), (x0, y + .022)], .03, .03 + h * .85)


def build_tune(col, n):
    root_col = col
    b = Builder()
    pad_rim(b)
    if n == 1:
        b.add(note_bm(-.04, -.15, True), "brass")
    elif n == 2:
        # two eighths beamed together
        for x in (-.2, .1):
            b.add(note_bm(x, -.15, False), "brass")
        b.add(beam_bm(-.2 + .048, .1 + .076, .15 - .01), "brass")
    else:
        for x in (-.3, -.06, .18):
            b.add(note_bm(x, -.15, False), "brass")
        b.add(beam_bm(-.3 + .048, .18 + .076, .15 - .01), "brass")
    body = b.obj("YardPadTune%d" % n, root_col)
    face = pad_face(root_col, "Face")
    face.parent = body
    return [body, face]


def build_record(col):
    b = Builder()
    pad_rim(b)
    ring = lathe_bm([(.27, .03), (.36, .03), (.36, .06), (.27, .06), (.27, .03)])
    b.add(ring, "brass")
    body = b.obj("YardPadRecord", col)
    face = pad_face(col, "Face"); face.parent = body
    m = Builder()
    m.add(lathe_bm([(0, .03), (.19, .03)] + arc(0, .03, .19, 0, 90, 6)[1:], 32), "wax")
    mark = m.obj("Mark", col)
    bpy.context.view_layer.update()
    for v in mark.data.vertices:   # a low dome: .19 across .. 6 cm up
        if v.co.z > .03:
            v.co.z = .03 + (v.co.z - .03) * .3
    mark.parent = body
    return [body, face, mark]


def build_clear(col):
    b = Builder()
    pad_rim(b)
    body = b.obj("YardPadClear", col)
    face = pad_face(col, "Face"); face.parent = body
    m = Builder()
    for a in (45, -45):
        bar = box_bm((-.3, -.055, .03), (.3, .055, .065), .02, 2, top_only=True)
        m.add(bar, "wax", Matrix.Rotation(math.radians(a), 4, "Z"))
    mark = m.obj("Mark", col)
    mark.parent = body
    return [body, face, mark]


# ------------------------------------------------------------------ the chess marks (R894: "그래픽 좋게 … 효과 추가")
# Drawn over a square while a game is played; the code paints each in its own glowing material (one slot each), so
# the squares themselves keep their stone and walnut. Origin the square's centre at the floor; the square's top is .03.
def rounded_square_bm(half, r, z0, z1, n=4):
    pts = []
    for cx, cy, a0 in ((half - r, half - r, 0), (-half + r, half - r, 90), (-half + r, -half + r, 180), (half - r, -half + r, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return prism_bm(pts, z0, z1)


def build_mark_plate(col):
    """A thin glow plate over the whole square (last move, check, the picked square's underglow)."""
    b = Builder()
    b.add(rounded_square_bm(.565, .08, .031, .034), "stone")
    return [b.obj("YardMarkPlate", col)]


def build_mark_select(col):
    """The picked square: a raised rounded frame just inside the square with a diamond at each side's middle."""
    b = Builder()
    outer = rounded_square_bm(.56, .1, .03, .062)
    inner = rounded_square_bm(.47, .05, .02, .08)
    o = bpy.data.objects.new("o", bpy.data.meshes.new("o")); outer.to_mesh(o.data); bpy.context.scene.collection.objects.link(o)
    c = bpy.data.objects.new("c", bpy.data.meshes.new("c")); inner.to_mesh(c.data); bpy.context.scene.collection.objects.link(c)
    m = o.modifiers.new("b", "BOOLEAN"); m.operation = "DIFFERENCE"; m.object = c; m.solver = "EXACT"
    bm = bmesh.new(); bm.from_object(o, bpy.context.evaluated_depsgraph_get())
    bpy.data.objects.remove(o); bpy.data.objects.remove(c)
    bmesh.ops.bevel(bm, geom=[e for e in bm.edges if all(v.co.z > .061 for v in e.verts)], offset=.012, segments=2,
                    profile=.5, affect="EDGES", clamp_overlap=True)
    b.add(bm, "brass")
    for a in range(4):
        d = prism_bm([(0, .45), (.06, .515), (0, .58), (-.06, .515)], .03, .075)
        b.add(d, "brass", Matrix.Rotation(math.radians(90 * a), 4, "Z"))
    return [b.obj("YardMarkSelect", col)]


def build_mark_move(col):
    """An empty square the picked piece may go to: a glowing domed gem and a thin ring round it."""
    b = Builder()
    gem = lathe_bm([(0, .03), (.15, .03)] + arc(0, .03, .15, 0, 90, 8)[1:], 32)
    for v in gem.verts:
        if v.co.z > .03:
            v.co.z = .03 + (v.co.z - .03) * .45
    b.add(gem, "brass")
    b.add(lathe_bm([(.21, .03), (.25, .03), (.25, .045), (.21, .045), (.21, .03)], 40), "brass")
    return [b.obj("YardMarkMove", col)]


def build_mark_capture(col):
    """A square the picked piece may take on: an L-shaped bracket in each corner, raised a little."""
    b = Builder()
    for a in range(4):
        L = [(.56, .56), (.24, .56), (.24, .48), (.48, .48), (.48, .24), (.56, .24)]
        L = [(x - .0, y - .0) for x, y in L]
        b.add(prism_bm(list(reversed(L)), .03, .07), "wax", Matrix.Rotation(math.radians(90 * a), 4, "Z"))
    return [b.obj("YardMarkCapture", col)]


def build_mark_ring(col):
    """The ring that spreads out when a piece is picked up, set down or taken (the code grows and fades it)."""
    b = Builder()
    b.add(lathe_bm([(.42, .035), (.5, .035), (.5, .045), (.42, .045), (.42, .035)], 64), "stone")
    return [b.obj("YardMarkRing", col)]


BUILD = {
    "square": build_square, "frame": build_frame,
    "tune1": lambda c: build_tune(c, 1), "tune2": lambda c: build_tune(c, 2), "tune3": lambda c: build_tune(c, 3),
    "record": build_record, "clear": build_clear,
    "plate": build_mark_plate, "select": build_mark_select, "move": build_mark_move, "capture": build_mark_capture,
    "ring": build_mark_ring,
}


def stills():
    """A look at everything laid out, from the south a little above (stills/yard_props.png)."""
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.get("yw") or bpy.data.worlds.new("yw"); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (.9, .85, .75, 1); bg.inputs["Strength"].default_value = .8
    sun = bpy.data.objects.get("y sun")
    if sun is None:
        sun = bpy.data.objects.new("y sun", bpy.data.lights.new("y sun", "SUN")); sc.collection.objects.link(sun)
    sun.data.energy = 4; sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
    cam = bpy.data.objects.get("y cam")
    if cam is None:
        cam = bpy.data.objects.new("y cam", bpy.data.cameras.new("y cam")); sc.collection.objects.link(cam)
    sc.camera = cam
    os.makedirs(STILLS, exist_ok=True)
    for name, tgt, eye, lens in (("board", (0, 0, 0), (0, -11, 7), 30), ("board_corner", (4.6, -4.6, 0), (2.2, -7.4, 1.8), 35),
                                 ("pads", (0, 0, 0), (0, -3.2, 3.2), 35)):
        cam.location = Vector(eye); cam.data.lens = lens
        cam.rotation_euler = (Vector(tgt) - cam.location).to_track_quat("-Z", "Y").to_euler()
        for o in bpy.data.objects:
            if o.type == "MESH":
                o.hide_render = o.get("skip", False) or (name == "pads") != o.get("pad", False)
        sc.render.filepath = os.path.join(STILLS, name + ".png")
        bpy.ops.render.render(write_still=True)
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = False


def lay_out(objs_by_part):
    """For the stills: the 64 squares as linked copies, the pads in a row off the board (only the .blend sees this)."""
    sq = objs_by_part["square"][0]
    col = collection("Y look squares")
    for s in range(64):
        c = sq.copy(); col.objects.link(c)
        c.location = ((s % 8 - 3.5) * SQ, (s // 8 - 3.5) * SQ, 0)
        c.data = sq.data
        light = (s % 8 + s // 8) % 2 == 1
        c.material_slots[0].link = "OBJECT"
        c.material_slots[0].material = k.slot("stone" if light else "walnut")
    sq["skip"] = True
    # the marks over some squares, as a game shows them (preview colours only; the code paints them)
    for part, (f, r) in (("select", (4, 1)), ("move", (4, 2)), ("plate", (4, 3)), ("capture", (5, 2)), ("ring", (2, 2))):
        objs_by_part[part][0].location = ((f - 3.5) * SQ, (r - 3.5) * SQ, 0)
    for i, part in enumerate(("tune1", "tune2", "tune3", "record", "clear")):
        body = objs_by_part[part][0]
        body.location = ((i - 2) * 1.5, 0, 0)
        for o in objs_by_part[part]:
            o["pad"] = True


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    export = "--no-export" not in argv
    bpy.ops.wm.read_factory_settings(use_empty=True)
    built = {}
    for part, fn in BUILD.items():
        col = collection("Y " + part)
        objs = fn(col)
        built[part] = objs
        for o in objs:
            print("[yard]", part, o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), "tris")
        if export:
            k.export(col.name, objs[0].name, ZONE)
    if "--stills" in argv:
        lay_out(built)
        stills()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("[yard] saved", BLEND)


main()
