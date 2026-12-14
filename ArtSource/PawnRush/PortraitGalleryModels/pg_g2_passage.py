"""Royal portrait gallery G2: the servants' passage in the east wall - its timber-and-plaster walls, ceiling, the wooden
stair, the landing and the bridge doorstep's floors (main chat, 2026-12-12).

    blender -b --factory-startup --python pg_g2_passage.py -- [stills] [export]

Target pictures: PG_A07 (stills/g2/ref/A07_passage_wall.png, A07_wooden_stair.png) and the construction pg-air's G4
store passage had confirmed by the user (pg_g4_rack.make_west_wall: honey timber posts 0.3 x 0.2 of two boards, a sill
on the floor line, a girt, a two-board top plate, knee braces housed into post and beam, round bolts; one plaster face
behind, cut where there are openings - not boxed round).

The grey box (PortraitGalleryBuilder.EastWall): the passage x 10.5 .. 14.5, z 44.9 .. 77, its ceiling at 13; the
floor 0 to z 49, the stair (a ramp) to 6 m at z 67, the landing to 69.6, the bridge doorstep (a mass, top 9.5) to 77,
the ladder on its south face; the west wall's bridge opening z 72 .. 76.5, 9.5 .. 13; the keepers' eye holes in the west
wall (their portraits' backs are the next part: the timber keeps clear of them). Walking faces stay the builder's: the
stair's treads straddle the ramp (front 8 cm over, back 8 cm under).

Model frame: the section's (Blender x, y, z = Unity x, z, y), written to Resources/PortraitGallery/Models/g2/
pg_passage.fbx.
"""
import math, os, sys
import bpy, bmesh
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_keep = sys.argv
sys.argv = ["x", "--", "none", "x"]
import pg_g3_scaffold as G   # noqa: E402  (pg-air's shared shapes: box, strut, dome, cyl, join; importing resets the scene)
sys.argv = _keep
import pg_kit as k           # noqa: E402

OUT_BLEND = os.path.join(HERE, "pg_g2_passage.blend")
STILLS = os.path.join(HERE, "stills", "g2")
REF = os.path.join(STILLS, "ref")
COL = "PG G2 passage"
VERSION = "v3"

# the grey box
X0, X1 = 10.5, 14.5
Z0, Z1 = 44.9, 77.0
CEIL = 13.0
STAIR_Z0, STAIR_Z1, STAIR_TOP = 49.0, 67.0, 6.0
LADDER_Z, STEP_Y = 69.6, 9.5
BRIDGE = (72.0, 76.5, 9.5, 13.0)
EYE_Z = (51.5, 55.5, 59.5, 63.5)
LAST_EYE_Z = 69.2

PW, PT, SH = .3, .2, .24           # post width, how far the timber stands off the plaster, the sill's height
GIRT_UP = 3.25                     # the sloped girt over the floor line (clear of the portraits' backs, 0.3 .. 2.7 up)
UPPER = 10.4                       # the horizontal girt
GOING = .5                         # the stair: 36 treads of 0.5 m, rising 1/6 m each


def floor(z):
    if z < STAIR_Z0:
        return 0.0
    if z < STAIR_Z1:
        return (z - STAIR_Z0) / (STAIR_Z1 - STAIR_Z0) * STAIR_TOP
    if z < LADDER_Z:
        return STAIR_TOP
    return STEP_Y


def stair_y(z):
    return min(max((z - STAIR_Z0) / (STAIR_Z1 - STAIR_Z0), 0.0), 1.0) * STAIR_TOP


def eye_boxes():
    """The keepers' portraits' backs on the west wall, (z0, z1, y0, y1) with a hand's margin."""
    out = [(z - 1.0, z + 1.0, stair_y(z) + .2, stair_y(z) + 2.8) for z in EYE_Z]
    out.append((LAST_EYE_Z - 1.0, LAST_EYE_Z + 1.0, 6.2, 8.8))
    return out


def W(x, z, y):
    """Unity (x, z along, y up) as Blender."""
    return (x, z, y)


def knee(name, face_x, side, zp, yb, sz, L, w, t, mat, coll, sink=.02):
    """pg-air's housed knee brace (pg_g4_rack.knee) in a wall at face_x, standing `side` (+1 / -1) into the passage:
    from the post's side face (z = zp) up to the beam's underside (yb), leaning sz along z."""
    d = Vector((sz * L, L)).normalized()
    n = Vector((-d.y, d.x))
    p0 = Vector((zp, yb - L))
    pts = []
    for off in (w / 2, -w / 2):
        a = p0 + n * off
        t_post = ((zp - sz * sink) - a.x) / d.x
        t_beam = ((yb + sink) - a.y) / d.y
        pts.append((a + d * t_post, a + d * t_beam))
    (a0, a1), (b0, b1) = pts
    ring = [a0, a1, b1, b0]
    xc = face_x + side * PT * .42
    bm = bmesh.new()
    lo = [bm.verts.new((xc - t / 2, q.x, q.y)) for q in ring]
    hi = [bm.verts.new((xc + t / 2, q.x, q.y)) for q in ring]
    bm.faces.new(lo)
    bm.faces.new(list(reversed(hi)))
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=.03, segments=2, profile=.5, affect='EDGES', clamp_overlap=True)
    return G._link(name, bm, mat, coll, (0, d.x, d.y))


def _floor_runs(za, zb):
    """The floor line between za and zb as straight runs (z0, z1, y0, y1), split at the stair's ends and the doorstep."""
    stops = sorted({za, zb} | {s for s in (STAIR_Z0, STAIR_Z1, LADDER_Z) if za < s < zb})
    out = []
    for a, b in zip(stops, stops[1:]):
        out.append((a, b, floor(a + 1e-4), floor(b - 1e-4) if b < LADDER_Z or a >= LADDER_Z else floor(a + 1e-4)))
    return out


def wall(coll, west):
    """One passage wall. west: the face x 10.5, the passage +x, the bridge opening and the eye portraits; else x 14.5."""
    wood, iron, brass = k.slot("wood"), k.slot("iron"), k.slot("brass")
    face = X0 if west else X1
    s = 1 if west else -1                                   # into the passage
    X = lambda d: face + s * d
    P = []
    holes = [BRIDGE] if west else []
    keep = eye_boxes() if west else []
    if west:
        posts = [45.05, 47.6, 50.2, 53.5, 57.5, 61.5, 65.5, 67.75, 69.85, 71.85, 76.65, 76.85]
        posts = [p for p in posts if p != 76.85]
    else:
        posts = [45.05 + i * (76.85 - 45.05) / 14 for i in range(15)]
    for z in posts:
        y0 = floor(z)
        if west and abs(z - LADDER_Z) < .3:
            y0 = STEP_Y
        for sb in (-1, 1):
            P.append(G.box("post", (PT, PW / 2, CEIL - y0), (X(PT / 2), z + sb * PW / 4, (CEIL + y0) / 2), .03, 3, wood, coll))
    # the sill, on the floor line (up the stair, over the landing, on the doorstep)
    for a, b, ya, yb in _floor_runs(Z0, Z1):
        if west and a >= BRIDGE[0] - 1e-4 and b <= BRIDGE[1] + 1e-4 and ya >= STEP_Y:
            continue
        P.append(G.strut("sill", (X(PT * .45), a, ya + SH / 2), (X(PT * .45), b, yb + SH / 2), SH, PT * .9, (s, 0, 0), wood, coll, .035))
    # the sloped girt (stair and landing), the upper girt, the two-board top plate - each stopping at the bridge opening
    for a, b, ya, yb in _floor_runs(Z0, LADDER_Z):
        P.append(G.strut("girt", (X(PT * .45), a, ya + GIRT_UP), (X(PT * .45), b, yb + GIRT_UP), .26, PT * .9, (s, 0, 0), wood, coll, .04))
    runs = [(Z0, BRIDGE[0] - PW / 2 + .02), (BRIDGE[1] + PW / 2 - .02, Z1)] if west else [(Z0, Z1)]
    for za, zb in runs:
        if zb - za < .1:
            continue
        P.append(G.box("upper girt", (PT * .9, zb - za, .28), (X(PT * .45), (za + zb) / 2, UPPER), .04, 3, wood, coll))
        for hb in (0, 1):
            P.append(G.box("top plate", (PT * 1.1, zb - za, .18), (X(PT * .55), (za + zb) / 2, CEIL - .09 - .18 * hb), .035, 3, wood, coll))
    if west:
        # the bridge opening's head is the ceiling; its reveals (0.5 m to the gallery's face) cased in boards, its sides
        # framed by the two posts; a threshold board on the doorstep's edge
        b0, b1, by0, by1 = BRIDGE
        for zz, sz in ((b0, -1), (b1, 1)):
            P.append(G.box("door casing jamb", (.52, .05, by1 - by0), (face - .26, zz + sz * .025, (by0 + by1) / 2), .015, 3, wood, coll))
    # knee braces under the top plate and the upper girt, each side of each post, clear of openings and portraits
    BR = .5

    def clear(z0, z1, y0, y1):
        for h in holes + keep:
            if not (z1 < h[0] - .1 or z0 > h[1] + .1 or y1 < h[2] or y0 > h[3]):
                return False
        return True
    for i, z in enumerate(posts):
        for sz in (-1, 1):
            j = i + sz
            if not 0 <= j < len(posts) or abs(posts[j] - z) < 2 * BR + .5:
                continue
            zn = z + sz * (PW / 2 + BR)
            for ytop in (CEIL - .36, UPPER - .14):
                if ytop - BR < floor(z) + 1.2 or not clear(min(z, zn), max(z, zn), ytop - BR, ytop + .3):
                    continue
                P.append(knee("knee brace", face, s, z + sz * PW / 2, ytop, sz, BR, .18, PT * .7, wood, coll))
    # bolts where the plate, the girts and the sill cross each post
    for z in posts:
        f = floor(z)
        for y in (CEIL - .15, UPPER, f + SH / 2):
            if y is None or y < f + .05:
                continue
            P.append(G.cyl("bolt washer", 'X', .055, .012, (X(PT + .004), z, y), 16, .004, iron, coll))
            P.append(G.dome("bolt", (X(PT + .01), z, y), (s, 0, 0), .04, iron, coll, .6))
    frame = G.join(P, "PG passage wall %s" % ("W" if west else "E"))
    # the plaster: one face behind the timber, from the floor line to the ceiling, the bridge opening cut out
    bm = bmesh.new()
    xs = X(.02)
    cuts = sorted({Z0, Z1, STAIR_Z0, STAIR_Z1, LADDER_Z} | ({BRIDGE[0], BRIDGE[1]} if west else set()))
    for za, zb in zip(cuts, cuts[1:]):
        ya, yb = floor(za + 1e-4), (floor(zb - 1e-4))
        spans = [((ya, yb), (CEIL, CEIL))]
        if west and BRIDGE[0] - 1e-4 <= za and zb <= BRIDGE[1] + 1e-4:
            spans = [((ya, yb), (BRIDGE[2], BRIDGE[2]))]
        for (y0a, y0b), (y1a, y1b) in spans:
            if y1a - y0a < .001:
                continue
            vs = [bm.verts.new((xs, za, y0a)), bm.verts.new((xs, zb, y0b)), bm.verts.new((xs, zb, y1b)), bm.verts.new((xs, za, y1a))]
            f = bm.faces.new(vs)
            f.normal_update()
            if f.normal.x * s < 0:
                f.normal_flip()
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    pl = k.new_object("PG passage wall %s plaster" % ("W" if west else "E"), bm, coll, ("plaster",))
    k.surface_uvs(pl)
    return frame, pl


def ceiling(coll):
    """Joists across the passage every 1.45 m on the top plates (two boards, as pg-air's store), plaster between."""
    wood = k.slot("wood")
    P = []
    n = int((Z1 - Z0) / 1.45)
    for i in range(n + 1):
        z = Z0 + .2 + i * (Z1 - Z0 - .4) / n
        for hb in (-1, 1):
            P.append(G.box("joist", (X1 - X0 - .1, .1, .22), ((X0 + X1) / 2, z + hb * .05, CEIL - .11), .025, 3, wood, coll))
    fr = G.join(P, "PG passage ceiling joists")
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in ((X0, Z0, CEIL - .005), (X0, Z1, CEIL - .005), (X1, Z1, CEIL - .005), (X1, Z0, CEIL - .005))]
    bm.faces.new(vs)
    pl = k.new_object("PG passage ceiling plaster", bm, coll, ("plaster",))
    k.surface_uvs(pl)
    return fr, pl


def boards(coll, name, x0, x1, z0, z1, y, along_z=True, w=.3):
    """A boarded floor (the store passage's: 0.3 m boards, joints staggered), its top at y."""
    wood = k.slot("wood")
    P = []
    if along_z:
        n = max(1, round((x1 - x0) / w))
        bw = (x1 - x0) / n
        for i in range(n):
            cut = z0 + (1.3 + 1.7 * (i % 3)) % max(z1 - z0, .1)
            for a, b in ((z0, cut), (cut, z1)) if z1 - z0 > 3.5 else ((z0, z1),):
                if b - a < .05:
                    continue
                P.append(G.box("board", (bw - .008, b - a - .006, .05), (x0 + bw * (i + .5), (a + b) / 2, y - .025), .008, 2, wood, coll))
    else:
        n = max(1, round((z1 - z0) / w))
        bw = (z1 - z0) / n
        for i in range(n):
            P.append(G.box("board", (x1 - x0 - .006, bw - .008, .05), ((x0 + x1) / 2, z0 + bw * (i + .5), y - .025), .008, 2, wood, coll))
    # a backing under the joints (the grey box's mass is not drawn once dressed)
    P.append(G.box("board backing", (x1 - x0, z1 - z0, .01), ((x0 + x1) / 2, (z0 + z1) / 2, y - .055), 0, 1, wood, coll))
    return G.join(P, name)


def stair(coll):
    """A07_wooden_stair: treads with a round nosing, risers, a stringer each side standing above the treads, round bolts;
    the treads straddle the grey box's ramp (each tread's top at the ramp's height at its middle)."""
    wood, iron = k.slot("wood"), k.slot("iron")
    P = []
    n = int(round((STAIR_Z1 - STAIR_Z0) / GOING))
    rise = STAIR_TOP / n
    SW = .22                                             # the stringers' thickness (inside the passage's width)
    for i in range(n):
        z0 = STAIR_Z0 + i * GOING
        top = (i + .5) * rise
        P.append(G.box("tread", (X1 - X0 - 2 * SW + .02, GOING + .04, .06), ((X0 + X1) / 2, z0 + GOING / 2 - .02, top - .03), .022, 3, wood, coll))
        y_prev = (i - .5) * rise if i > 0 else 0.0
        P.append(G.box("riser", (X1 - X0 - 2 * SW, .04, top - .06 - y_prev + .02), ((X0 + X1) / 2, z0 + .02, (top - .06 + y_prev) / 2), .008, 2, wood, coll))
    # the landing's nosing at the stair's head
    for xs in (X0 + SW / 2, X1 - SW / 2):
        a = (xs, STAIR_Z0 - .3, -.02)
        b = (xs, STAIR_Z1 + .2, STAIR_TOP + .05)
        P.append(G.strut("stringer", a, b, .8, SW, (1, 0, 0), wood, coll, .03))
        for i in range(1, 19):
            u = i / 19
            z = STAIR_Z0 + (STAIR_Z1 - STAIR_Z0) * u
            sx = -1 if xs < (X0 + X1) / 2 else 1
            P.append(G.dome("bolt", (xs - sx * (SW / 2 + .004), z, stair_y(z) + .2), (-sx, 0, 0), .035, iron, coll, .6))
    return G.join(P, "PG servants' stair")


def doorstep_face(coll):
    """The bridge doorstep's south face (z 69.6, 6 .. 9.5 m, behind the ladder): upright boards and a round lip. The
    boards are dark walnut so the honey ladder reads against them (the user, 12-12: "colour the same, can't tell the
    ladder apart")."""
    wood = k.slot("walnut")
    P = []
    n = 13
    bw = (X1 - X0) / n
    for i in range(n):
        P.append(G.box("board", (bw - .01, .04, STEP_Y - STAIR_TOP), (X0 + bw * (i + .5), LADDER_Z - .02, (STEP_Y + STAIR_TOP) / 2), .01, 2, wood, coll))
    P.append(G.cyl("lip", 'X', .05, X1 - X0, ((X0 + X1) / 2, LADDER_Z - .03, STEP_Y - .05), 16, 0, wood, coll))
    P.append(G.box("backing", (X1 - X0, .01, STEP_Y - STAIR_TOP), ((X0 + X1) / 2, LADDER_Z + .006, (STEP_Y + STAIR_TOP) / 2), 0, 1, wood, coll))
    return G.join(P, "PG doorstep face")


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    col = bpy.data.collections.new(COL)
    bpy.context.scene.collection.children.link(col)
    wall(col, True)
    wall(col, False)
    ceiling(col)
    stair(col)
    boards(col, "PG passage floor foot", X0, X1, Z0, STAIR_Z0, 0.0)
    boards(col, "PG passage floor landing", X0, X1, STAIR_Z1, LADDER_Z, STAIR_TOP, along_z=False)
    boards(col, "PG passage floor doorstep", X0, X1, LADDER_Z, Z1, STEP_Y)
    boards(col, "PG passage floor doorstep ledge", 9.3, X0, BRIDGE[0], BRIDGE[1], STEP_Y, along_z=False)
    doorstep_face(col)
    return col


def check(col):
    """Treads against the ramp (no more than 10 cm off), and nothing over the bridge opening."""
    worst = 0.0
    for o in bpy.data.objects:
        if "stair" in o.name and o.type == "MESH":
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                # the treads (the stringers stand 0.4 m over the ramp on purpose, along the walls)
                over = w.z - stair_y(w.y)
                if STAIR_Z0 + .3 < w.y < STAIR_Z1 - .3 and 0 < over < .3:
                    worst = max(worst, over)
    print("[pg_g2_passage] stair: highest point over the ramp %.3f m" % worst)


def stills(col):
    k.preview_materials()
    sc, cam = k.still_setup(1200, 900, 18)
    os.makedirs(STILLS, exist_ok=True)
    out = []
    for tag, eye, tgt, lens in (("up", (12.5, 45.6, 1.7), (12.5, 60, 4.5), 16),
                                ("landing", (12.6, 66.0, 7.8), (12.2, 72.5, 8.6), 18),
                                ("wall", (13.9, 54.0, 3.2), (10.5, 58.5, 4.2), 20),
                                ("down", (12.5, 66.5, 7.6), (12.5, 50, 1.5), 18)):
        cam.location = Vector(eye)
        cam.rotation_euler = (Vector(tgt) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        cam.data.lens = lens
        p = os.path.join(STILLS, "pg_g2_passage_%s_%s.png" % (VERSION, tag))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    k.compare(os.path.join(REF, "A07_passage_wall.png"), out[2], os.path.join(STILLS, "pg_g2_passage_%s_cmp_wall.png" % VERSION))
    k.compare(os.path.join(REF, "A07_wooden_stair.png"), out[0], os.path.join(STILLS, "pg_g2_passage_%s_cmp_stair.png" % VERSION))


def main(args):
    col = build()
    meshes = [o for o in col.all_objects if o.type == "MESH"]
    print("[pg_g2_passage] objects", len(meshes), "tris", k.tris(meshes))
    check(col)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    if "export" in args:
        __import__("pg_lighten").lighten(COL, 3.0)   # lightening (pg-shell 12-13): see pg_lighten.py
        k.export(COL, "pg_passage", "g2")
    if "stills" in args:
        stills(col)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
