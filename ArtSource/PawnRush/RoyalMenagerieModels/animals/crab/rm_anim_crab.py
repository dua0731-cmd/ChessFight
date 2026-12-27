"""rm_anim_crab.py - the royal menagerie's crab (R1121, 1-7 Early_1-7_RoyalMenagerie, beat 5: four crabs in a file across
the beach, walking sideways together): the user's Tripo model made light, coloured and rigged, and its bend-test stills.
No clips and nothing in Unity yet (the production session's brief, 12-21: lighten -> rig -> bend stills, then stop).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_crab.py
        -- [--stage=all|build|low|rig|view] [--render] [--views=a,b] [--samples=N] [--weights] [--export]
    (the whole run: --stage=all --render --weights --export; stills/ and Crab_rig.fbx come out the same each time)

What came in (tripo/crab/tripo_convert_190951c5-...fbx, read only): 93 pieces, no UV, no material, 99,526 triangles,
1.0 x 0.69 x 0.356 m, facing -Y. The pieces were cut from ONE closed surface: neighbours share their boundary loops to
0.1 mm, so welding at 1e-4 leaves no open edge at all. That decides the rig: every hard piece is held by one bone at 1.0
(a stiff segment), and only the narrow joint between two segments - the cream band of the sheet (an existing ring piece,
or a strip cut either side of the seam) - blends from one bone to the next, so a folded joint bends its band like a
crab's soft joint membrane instead of opening a gap into a hollow shell.

Stages (each saves rm_anim_crab.blend; the next one opens it):
  build  weld the pieces into Crab_high (face attribute "piece" = the Tripo part number; the parts split below get
         100 + their number), drop the two extra stub legs, close their holes, scale to the map, joint frames
         (seam loops) -> joints.json
  low    Crab: Crab_high decimated, joint bands cut in as edge loops, the mouth plates split free over a dark cavity,
         material slots
  rig    Crab_Rig: root, body, 8 legs (merus, carpus, propodus, dactyl, tip), 2 claws (merus, propodus, dactyl),
         2 eye stalks, 2 mouth plates; weights; IK targets (not exported); every bone checked for its own vertices
  view   only --render / --export on the saved rig

The crab's frame: Blender -Y is its front (claws), +Z up, +X its left (bones _l). Origin: the floor under the middle
of the shell (RoyalMenagerieBuilder.Devices.cs Crabs(): the crab's root is the file's reference point on the floor, the
shell centred over it). Size: CrabH 1.2 (RoyalMenagerieTimes.cs) = the top of the shell; the model's own proportions
then give 3.37 m from leg tip to leg tip and 2.3 m from claw tip to the hind legs - the grey box crab's legs reach
+-1.62 m and its claws 1.45 m forward of the middle, so the outline matches the grey box (CrabW 2.5 is the file's body
width, which the body box 2.3 m keeps; see NOTES.md).
"""
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.normpath(os.path.join(HERE, "..", "..", "tripo", "crab", "tripo_convert_190951c5-a9c6-4377-b24b-eefff382874f.fbx"))
BLEND = os.path.join(HERE, "rm_anim_crab.blend")
FBX = os.path.join(HERE, "Crab_rig.fbx")
STILLS = os.path.join(HERE, "stills")
JOINTS_JSON = os.path.join(HERE, "crab_joints.json")
FONT = "C:/Windows/Fonts/malgun.ttf"

OPT = {}
for a in sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []:
    k, _, v = a.lstrip("-").partition("=")
    OPT[k] = v if v else True

H = 1.2                 # RoyalMenagerieTimes.CrabH: the top of the shell
WELD = 1e-4             # Tripo units (the model 1 m long): the shared seam loops meet to 0.1 mm
LOW_TRIS = 8400         # decimation target; the joint cuts add the rest (target about 10,000, the brief)
EYE_RATIO = 0.5         # the eyes (stalk, ball, pupil) decimated once more on their own (0.3: the pupil's rim jagged)
CUT_R = 1.7             # a joint band's cuts reach this many seam radii from the joint's centre
Y_MOUTH = -0.05         # Tripo units: the two middle lobes in front of this are the mouth plates (third maxillipeds)

# The two stub legs: Tripo gave each side a fifth, short pair (3 pieces, no foot: it ends in the air beside the third
# leg's knee). A crab has a claw and four walking legs a side (the sheet RM_N06 too), so they go; their sockets on the
# body (31, 55) stay and are capped.
STUBS = (38, 89, 16, 11, 84, 41)

# Limbs: (name, side) -> segments from the body out. "band" = a ring piece between two segments (the sheet's cream
# joint band): it blends from the segment before to the one after. Pieces 100+ are parts split off below (SPLITS).
# The coxae (59 23 24 48 60 25 36 56 51) stay with the body: their joint with the merus is a ball (swing + lift).
LIMBS = {
    ("leg1", "l"): [("merus", [39]), ("carpus", [43]), ("propodus", [30]), ("dactyl", [63])],
    ("leg2", "l"): [("merus", [14]), ("band", [78]), ("carpus", [21]), ("band", [77]), ("propodus", [27]), ("dactyl", [62])],
    ("leg3", "l"): [("merus", [6]), ("band", [90, 91]), ("carpus", [34]), ("band", [69]), ("propodus", [45]), ("band", [88]),
                    ("dactyl", [65])],
    ("leg4", "l"): [("merus", [8]), ("carpus", [108]), ("propodus", [15]), ("dactyl", [115])],
    ("leg1", "r"): [("merus", [18]), ("band", [73]), ("carpus", [44]), ("band", [71]), ("propodus", [57]), ("dactyl", [58])],
    ("leg2", "r"): [("merus", [9]), ("band", [76]), ("carpus", [20]), ("propodus", [26]), ("dactyl", [64])],
    ("leg3", "r"): [("merus", [40]), ("band", [75]), ("carpus", [22]), ("band", [72]), ("propodus", [46]), ("dactyl", [52])],
    ("leg4", "r"): [("merus", [50]), ("carpus", [42]), ("propodus", [35]), ("dactyl", [61])],
    # the claw: merus, the wrist ring (carpus, a short cream ring: one joint), the hand with its fixed lower finger, the
    # moving upper finger
    ("claw", "l"): [("merus", [19]), ("band", [29]), ("propodus", [2, 10]), ("dactyl", [13])],
    ("claw", "r"): [("merus", [17]), ("band", [47]), ("propodus", [3, 4]), ("dactyl", [12])],
    ("eyestalk", "l"): [("", [74, 32, 83])],      # stalk, eyeball, pupil
    ("eyestalk", "r"): [("", [70, 33, 86])],
    ("mouth", "l"): [("", [107])],                # the front of the middle lobes: two plates over the mouth
    ("mouth", "r"): [("", [105])],
}
LEGS = [k for k in LIMBS if k[0].startswith("leg")]
# Parts split off a piece (Tripo units): the left hind leg came as two pieces where the right one has four - its long
# piece 8 is merus + carpus and 15 is propodus + dactyl, cut where the right leg's joints are (mirrored).
SPLITS = {
    108: (8, (0.1612, 0.2306, 0.1538), (0.402, 0.884, -0.237), 15),     # (from, plane point, normal, the piece it lies toward)
    115: (15, (0.1344, 0.3105, 0.0623), (-0.358, -0.022, -0.934), None),
}

# Colour slots (no textures: the sheet's flat orange shell, cream underside and joint bands, black eyes)
SLOTS = [("RM | crab shell", "#D8532E", 0.5), ("RM | crab cream", "#F4C380", 0.6), ("RM | crab eye", "#FBF3E4", 0.25),
         ("RM | crab pupil", "#1E0F0A", 0.15), ("RM | crab mouth", "#3A1410", 0.7)]
SHELL, CREAM, EYE, PUPIL, MOUTH = range(5)
EYE_PIECES, PUPIL_PIECES = (32, 33), (83, 86)
FINGERS = (13, 10, 12, 4)


def log(*a):
    print("[crab]", *a, flush=True)


def bone_name(limb, side, seg):
    return f"{limb}_{seg}_{side}" if seg else f"{limb}_{side}"


def group_of():
    """piece -> (bone or band key). Bands: ("band", limb, side, index of the band in the limb's list)."""
    out = {}
    for (limb, side), segs in LIMBS.items():
        for i, (seg, pieces) in enumerate(segs):
            for p in pieces:
                out[p] = ("band", limb, side, i) if seg == "band" else bone_name(limb, side, seg)
    return out


GROUP = group_of()


def band_joint(g):
    """A band key -> the joint it sits on (named after the segment after it)."""
    _, limb, side, i = g
    segs = LIMBS[(limb, side)]
    return next(bone_name(limb, side, seg) for seg, _ in segs[i + 1:] if seg != "band")


def lin(hexstr):
    c = [int(hexstr[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c) + (1.0,)


def save():
    bpy.context.preferences.filepaths.save_version = 0       # no rm_anim_crab.blend1 beside it
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    log("saved", BLEND)


# ------------------------------------------------------------------------------------------------------------ build

def piece_array(me):
    return np.array([a.value for a in me.attributes["piece"].data], np.int32)


def seam(bm, fp, A, B):
    """The seam loop between face sets A and B (piece numbers): centre, unit normal A -> B, mean radius, points."""
    pts, bside = [], []
    for e in bm.edges:
        if len(e.link_faces) != 2: continue
        a, b = fp[e.link_faces[0].index], fp[e.link_faces[1].index]
        if (a in A and b in B) or (a in B and b in A):
            pts += [e.verts[0].co.copy(), e.verts[1].co.copy()]
            fb = e.link_faces[0] if a in B else e.link_faces[1]
            bside.append(fb.calc_center_median())
    if not pts: return None
    P = np.array(pts); c = P.mean(0)
    _, _, vt = np.linalg.svd(P - c); n = vt[2]
    if np.dot(np.array(bside).mean(0) - c, n) < 0: n = -n
    return dict(c=c.tolist(), n=(n / np.linalg.norm(n)).tolist(), r=float(np.linalg.norm(P - c, axis=1).mean()), count=len(pts) // 2)


def stage_build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC)
    parts = [o for o in bpy.data.objects if o.type == 'MESH']
    log("imported", len(parts), "pieces", sum(len(o.data.polygons) for o in parts), "faces")
    for o in parts:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix()
        n = int(o.name.split("_")[-1].split(".")[0])
        at = o.data.attributes.new("piece", 'INT', 'FACE')
        at.data.foreach_set("value", [n] * len(o.data.polygons))
    for o in [o for o in bpy.data.objects if o.type != 'MESH']: bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    high = bpy.context.object; high.name = high.data.name = "Crab_high"
    me = high.data
    fp = piece_array(me)
    # parts split off a piece
    cen = {p: np.array([me.polygons[i].center[:] for i in np.where(fp == p)[0]]).mean(0) for p in (8, 15)}
    for new, (src, co, no, toward) in SPLITS.items():
        co, no = np.array(co), np.array(no) / np.linalg.norm(no)
        ref = cen[toward] if toward else None
        sgn = np.sign(np.dot(ref - co, no)) if toward else -np.sign(np.dot(cen[8] - co, no))
        for i in np.where(fp == src)[0]:
            if np.sign(np.dot(np.array(me.polygons[i].center[:]) - co, no)) == sgn: fp[i] = new
    for i in np.where(fp == 5)[0]:
        if me.polygons[i].center.y < Y_MOUTH: fp[i] = 105
    for i in np.where(fp == 7)[0]:
        if me.polygons[i].center.y < Y_MOUTH: fp[i] = 107
    me.attributes["piece"].data.foreach_set("value", fp.tolist())
    bm = bmesh.new(); bm.from_mesh(me)
    pl = bm.faces.layers.int["piece"]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[pl] in STUBS], context='FACES')
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=WELD)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    # cap the stub sockets: fill each hole, poke it and push the middle out into a low dome
    holes = [e for e in bm.edges if e.is_boundary]
    log("open edges after the weld (the stub sockets)", len(holes))
    res = bmesh.ops.holes_fill(bm, edges=holes, sides=0)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for f in res["faces"]:
        ring = [v.co.copy() for v in f.verts]
        c = sum(ring, Vector()) / len(ring); r = sum((v - c).length for v in ring) / len(ring)
        neigh = {f2[pl] for e in f.edges for f2 in e.link_faces if f2 is not f}
        pid = min(neigh) if neigh else 31
        n = f.normal.copy()
        poked = bmesh.ops.poke(bm, faces=[f])
        for v in poked["verts"]: v.co += n * r * 0.35
        for f2 in poked["faces"]: f2[pl] = pid
    log("closed:", sum(1 for e in bm.edges if e.is_boundary) == 0, "faces", len(bm.faces))
    # scale to the map and stand it on its origin
    zs = [v.co.z for v in bm.verts]
    s = H / (max(zs) - min(zs))
    shell = [v.co for f in bm.faces if f[pl] == 0 for v in f.verts]
    cx = (min(c.x for c in shell) + max(c.x for c in shell)) / 2
    cy = (min(c.y for c in shell) + max(c.y for c in shell)) / 2
    move = Vector((-cx, -cy, -min(zs)))
    for v in bm.verts: v.co = (v.co + move) * s
    bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    log("scale %.4f, size %s" % (s, tuple(round(d, 3) for d in high.dimensions)))
    joints = joint_frames(me)
    json.dump(dict(scale=s, move=list(move), joints=joints), open(JOINTS_JSON, "w"), indent=1)
    save()


def joint_frames(me):
    """Every joint from the seam loops of Crab_high: centre, normal (parent -> child), radius, band half-width h."""
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    fp = piece_array(me)
    limb_pieces = {p for segs in LIMBS.values() for _, ps in segs for p in ps}
    body = set(np.unique(fp).tolist()) - limb_pieces
    out = {}
    for (limb, side), segs in LIMBS.items():
        prev_name, prev_set, band = "body", ({7} if side == "l" else {5}) if limb == "mouth" else body, None
        for seg, ps in segs:
            if seg == "band":
                band = set(ps); continue
            name = bone_name(limb, side, seg)
            if band:
                a, b = seam(bm, fp, prev_set, band), seam(bm, fp, band, set(ps))
                if a is None or b is None: raise RuntimeError("no band seam for " + name)
                c = (np.array(a["c"]) + np.array(b["c"])) / 2
                n = np.array(a["n"]) + np.array(b["n"]); n /= np.linalg.norm(n)
                r = (a["r"] + b["r"]) / 2
                half = abs(np.dot(np.array(b["c"]) - np.array(a["c"]), n)) / 2
                out[name] = dict(parent=prev_name, c=c.tolist(), n=n.tolist(), r=r, h=max(half, 0.4 * r), band=True)
            else:
                j = seam(bm, fp, prev_set, set(ps))
                if j is None: raise RuntimeError("no seam for " + name)
                eye = limb == "eyestalk"
                out[name] = dict(parent=prev_name, c=j["c"], n=j["n"], r=j["r"], h=(0.7 if eye else 0.4) * j["r"], band=False)
            prev_name, prev_set, band = name, set(ps), None
    for name, j in out.items():
        log("joint %-20s <- %-18s r %.3f h %.3f %s" % (name, j["parent"], j["r"], j["h"], "band" if j["band"] else ""))
    bm.free()
    return out


# ------------------------------------------------------------------------------------------------------------- low

def high_bvh(high):
    """Crab_high's faces as a BVH straight from its mesh (it is hidden after the rig stage)."""
    me = high.data
    return BVHTree.FromPolygons([v.co[:] for v in me.vertices], [p.vertices[:] for p in me.polygons])


def nearest_pieces(obj, high):
    """Each face and vertex of obj -> the piece of the nearest face of Crab_high."""
    bvh = high_bvh(high)
    hp = piece_array(high.data)
    me = obj.data
    fpc = np.array([hp[bvh.find_nearest(p.center)[2]] for p in me.polygons], np.int32)
    vpc = np.array([hp[bvh.find_nearest(v.co)[2]] for v in me.vertices], np.int32)
    return fpc, vpc


def stage_low():
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    high = bpy.data.objects["Crab_high"]
    J = json.load(open(JOINTS_JSON))["joints"]
    for o in [o for o in bpy.data.objects if o.name != "Crab_high"]: bpy.data.objects.remove(o)
    low = high.copy(); low.data = high.data.copy(); low.name = low.data.name = "Crab"
    bpy.context.scene.collection.objects.link(low)
    low.hide_viewport = low.hide_render = False
    # decimate the whole crab with the eyes held back (left to it they fall to 280 faces and go faceted), then the
    # eyes on their own to EYE_RATIO (held back they stay at 1,800 triangles: too dense for a fist-sized eye)
    hp = piece_array(high.data)
    keep = low.vertex_groups.new(name="decimate")
    eye_v = {v for p in low.data.polygons if hp[p.index] in (74, 32, 83, 70, 33, 86) for v in p.vertices}
    keep.add([i for i in range(len(low.data.vertices)) if i not in eye_v], 1.0, 'REPLACE')
    keep.add(list(eye_v), 0.0, 'REPLACE')
    tris = sum(len(p.vertices) - 2 for p in low.data.polygons)
    mod = low.modifiers.new("dec", 'DECIMATE'); mod.decimate_type = 'COLLAPSE'
    mod.ratio = LOW_TRIS / tris; mod.use_collapse_triangulate = True
    mod.vertex_group = "decimate"; mod.vertex_group_factor = 1.0
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.modifier_apply(modifier="dec")
    low.vertex_groups.clear()
    log("decimated", tris, "->", sum(len(p.vertices) - 2 for p in low.data.polygons), "triangles")
    fpc, _ = nearest_pieces(low, high)
    eyes = [i for i, p in enumerate(fpc) if p in (74, 32, 83, 70, 33, 86)]
    bpy.ops.object.select_all(action='DESELECT'); low.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bme = bmesh.from_edit_mesh(low.data); bme.faces.ensure_lookup_table()
    for f in bme.faces: f.select_set(False)
    for i in eyes: bme.faces[i].select_set(True)
    bmesh.update_edit_mesh(low.data)
    bpy.ops.mesh.decimate(ratio=EYE_RATIO)
    bpy.ops.object.mode_set(mode='OBJECT')
    log("eyes", len(eyes), "->", sum(1 for p in nearest_pieces(low, high)[0] if p in (74, 32, 83, 70, 33, 86)), "faces")
    # the joint bands cut in as edge loops (both edges of each band), only near that joint
    bm = bmesh.new(); bm.from_mesh(low.data); bm.faces.ensure_lookup_table()
    near_sets = joint_piece_sets()
    cuts = 0
    for name, j in J.items():
        c, n, R = Vector(j["c"]), Vector(j["n"]), CUT_R * j["r"]
        allowed = near_sets[name]
        for off in (-j["h"], j["h"]):
            bm.faces.ensure_lookup_table()
            fpc = face_pieces_bm(bm, high)
            faces = [f for f in bm.faces if fpc[f] in allowed and (f.calc_center_median() - c).length < R]
            if not faces: continue
            geom = list({e for f in faces for e in f.edges}) + faces + list({v for f in faces for v in f.verts})
            bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=c + n * off, plane_no=n)
            cuts += 1
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    # slivers the cuts leave next to old vertices (a plane passing a millimetre from one) - they shade badly
    before = len(bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=0.003, edges=list(bm.edges))
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bm.verts.index_update()
    seen, dupes = set(), []
    for f in bm.faces:
        k = tuple(sorted(v.index for v in f.verts))
        if k in seen: dupes.append(f)
        seen.add(k)
    bmesh.ops.delete(bm, geom=dupes, context='FACES_ONLY')
    log("slivers dissolved", before, "->", len(bm.faces))
    bm.to_mesh(low.data); bm.free()
    log("joint cuts", cuts, "->", len(low.data.polygons), "triangles")
    mouth_free(low, high)
    paint(low, high, J)
    for p in low.data.polygons: p.use_smooth = True
    save()


def joint_piece_sets():
    """For each joint: the pieces whose faces its band may cut (the segment before, the band, the segment after)."""
    out = {}
    limb_pieces = {p for segs in LIMBS.values() for _, ps in segs for p in ps}
    for (limb, side), segs in LIMBS.items():
        prev, band = None, set()
        for seg, ps in segs:
            if seg == "band": band |= set(ps); continue
            name = bone_name(limb, side, seg)
            out[name] = (set(prev) if prev else set(range(0, 200)) - limb_pieces) | band | set(ps)
            prev, band = ps, set()
    return out


def face_pieces_bm(bm, high, _cache={}):
    key = id(high)
    if key not in _cache:
        _cache[key] = (high_bvh(high), piece_array(high.data))
    bvh, hp = _cache[key]
    return {f: hp[bvh.find_nearest(f.calc_center_median())[2]] for f in bm.faces}


def mouth_free(low, high):
    """Split the two mouth plates free along their front and sides (they stay joined at the hinge, their back edge),
    and lay a dark cavity sheet 2 cm inside, so an opened plate shows a dark mouth, not the hollow."""
    bm = bmesh.new(); bm.from_mesh(low.data)
    mat = bm.faces.layers.int.new("cavity")          # before any face is held: a new layer invalidates them
    bm.faces.ensure_lookup_table()
    fpc = face_pieces_bm(bm, high)
    plate = {f for f in bm.faces if fpc[f] in (105, 107)}
    split = []
    for e in bm.edges:
        fs = e.link_faces
        if len(fs) != 2: continue
        a, b = fs[0] in plate, fs[1] in plate
        if a == b:
            if a and fpc[fs[0]] != fpc[fs[1]]: split.append(e)                    # between the two plates
            continue
        other = fs[1] if a else fs[0]
        mine = fs[0] if a else fs[1]
        hinge = {105: 5, 107: 7}[fpc[mine]]
        if fpc[other] != hinge: split.append(e)
    bmesh.ops.split_edges(bm, edges=split)
    plate_faces = [f for f in plate]
    dup = bmesh.ops.duplicate(bm, geom=plate_faces)
    new_faces = [g for g in dup["geom"] if isinstance(g, bmesh.types.BMFace)]
    new_verts = [g for g in dup["geom"] if isinstance(g, bmesh.types.BMVert)]
    bm.normal_update()
    c = sum((v.co for v in new_verts), Vector()) / len(new_verts)
    for v in new_verts:
        v.co = c + (v.co - c) * 0.97 - v.normal * 0.035
    for f in new_faces: f[mat] = 1
    bm.to_mesh(low.data); bm.free()
    log("mouth: split edges", len(split), "cavity faces", len(new_faces))


def paint(low, high, J):
    me = low.data
    me.materials.clear()
    for name, hexc, rough in SLOTS:
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Base Color"].default_value = lin(hexc); bsdf.inputs["Roughness"].default_value = rough
        m.diffuse_color = lin(hexc)
        me.materials.append(m)
    fpc, _ = nearest_pieces(low, high)
    cav = me.attributes.get("cavity")
    cavity = np.array([a.value for a in cav.data]) if cav else np.zeros(len(me.polygons))
    bvh_low = high_bvh(low)
    zones = [(Vector(j["c"]), Vector(j["n"]), j["h"], CUT_R * j["r"], name) for name, j in J.items()]
    limb_pieces = {p for segs in LIMBS.values() for _, ps in segs for p in ps}
    near = joint_piece_sets()
    # the fixed finger pieces run back along the palm's underside: cream only from the finger joint's band on
    fixed = {10: J[bone_name("claw", "l", "dactyl")], 4: J[bone_name("claw", "r", "dactyl")]}
    counts = [0] * len(SLOTS)
    for p in me.polygons:
        pc = int(fpc[p.index]); c = p.center
        g = GROUP.get(pc)
        if cavity[p.index]: slot = MOUTH
        elif pc in EYE_PIECES: slot = EYE
        elif pc in PUPIL_PIECES: slot = PUPIL
        elif pc == 0 or pc == 1:
            # shell: orange where it is open to the sky; the face and the underside of the rim (anything with shell
            # over it) cream; the rim's scallops cream underneath
            hit = bvh_low.ray_cast(c + Vector((0, 0, 0.004)), Vector((0, 0, 1)))
            slot = CREAM if hit[0] is not None else SHELL
        elif pc in fixed and (c - Vector(fixed[pc]["c"])).dot(Vector(fixed[pc]["n"])) < -fixed[pc]["h"] * 1.02:
            slot = SHELL                                   # the palm part of a fixed finger piece
        elif isinstance(g, tuple):
            # a band piece: its own edge is Tripo's slanted cut, ragged once decimated; cream only between the two
            # straight cuts of its joint, the rest takes the segments' colour
            j = J[band_joint(g)]
            slot = CREAM if abs((c - Vector(j["c"])).dot(Vector(j["n"]))) < j["h"] * 1.02 else SHELL
        elif pc not in limb_pieces or pc in FINGERS or pc in (74, 70, 105, 107):
            slot = CREAM                                   # body underside, coxae, bands, fingers, eye stalks
        elif g.split("_")[1] == "dactyl" if g.count("_") == 2 else False:
            slot = CREAM                                   # the feet
        else:
            slot = SHELL
            for zc, zn, h, R, name in zones:
                if (c - zc).length < R and abs((c - zc).dot(zn)) < h * 1.02 and pc in near[name] \
                        and not name.startswith(("eyestalk", "mouth")):
                    slot = CREAM; break                    # a joint band
        p.material_index = slot; counts[slot] += 1
    log("faces per slot", dict(zip([s[0] for s in SLOTS], counts)))


# ------------------------------------------------------------------------------------------------------------- rig

def stage_rig():
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    for o in [o for o in bpy.data.objects if o.type == 'ARMATURE']: bpy.data.objects.remove(o)
    high, low = bpy.data.objects["Crab_high"], bpy.data.objects["Crab"]
    J = json.load(open(JOINTS_JSON))["joints"]
    hco = np.array([v.co[:] for v in high.data.vertices])
    hp = piece_array(high.data)
    hv_piece = np.zeros(len(hco), np.int32)
    for p in high.data.polygons:
        for v in p.vertices: hv_piece[v] = hp[p.index]

    def pts(pieces):
        return hco[np.isin(hv_piece, list(pieces))]

    # bone ends
    tails, tips, roll_axis = {}, {}, {}
    for (limb, side), segs in LIMBS.items():
        names = [bone_name(limb, side, s) for s, _ in segs if s != "band"]
        for a, b in zip(names, names[1:]): tails[a] = np.array(J[b]["c"])
        last = names[-1]; last_pieces = [p for s, ps in segs if s != "band" for p in ps if bone_name(limb, side, s) == last]
        head = np.array(J[last]["c"])
        P = pts([p for p in last_pieces if p not in (32, 33, 83, 86, 74, 70)] if limb == "eyestalk" else last_pieces)
        if limb == "eyestalk":
            tails[last] = pts([32, 33][0 if side == "l" else 1:][:1]).mean(0)
        elif limb == "mouth":
            front = P[P[:, 1] < np.percentile(P[:, 1], 12)]
            tails[last] = front.mean(0)
        else:
            far = P[np.argmax(np.linalg.norm(P - head, axis=1))]
            tails[last] = far
            if limb.startswith("leg"): tips[(limb, side)] = far
    # hinge axes: a leg's joints bend in the upright plane through its root and its foot; the claw's finger in the
    # plane of its two fingers; eye stalks and mouth plates about the horizontal across them
    for (limb, side) in LIMBS:
        root = np.array(J[bone_name(limb, side, LIMBS[(limb, side)][0][0])]["c"])
        if limb.startswith("leg"):
            d = tips[(limb, side)] - root; d[2] = 0; d /= np.linalg.norm(d)
            roll_axis[(limb, side)] = np.cross(d, [0, 0, 1])
        elif limb == "claw":
            jd = np.array(J[bone_name(limb, side, "dactyl")]["c"])
            t_up = tails[bone_name(limb, side, "dactyl")]
            low_f = pts([10 if side == "l" else 4]); t_lo = low_f[np.argmax(np.linalg.norm(low_f - jd, axis=1))]
            n = np.cross(t_up - jd, t_lo - jd); roll_axis[(limb, side)] = n / np.linalg.norm(n)
        else:
            roll_axis[(limb, side)] = np.array([1.0, 0, 0])
    arm_data = bpy.data.armatures.new("Crab_Rig"); rig = bpy.data.objects.new("Crab_Rig", arm_data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones
    root = eb.new("root"); root.head = (0, 0, 0); root.tail = (0, 0.4, 0); root.use_deform = False
    body = eb.new("body"); body.parent = root
    legroots = [np.array(J[bone_name(l, s, "merus")]["c"]) for (l, s) in LEGS]
    bz = float(np.mean([p[2] for p in legroots]))
    body.head = (0, 0, bz); body.tail = (0, 0, bz + 0.35)
    for (limb, side), segs in LIMBS.items():
        parent = body
        ax = Vector(roll_axis[(limb, side)])
        for seg, _ in segs:
            if seg == "band": continue
            name = bone_name(limb, side, seg)
            b = eb.new(name); b.head = J[name]["c"]; b.tail = tuple(tails[name]); b.parent = parent
            b.use_connect = False
            y = (b.tail - b.head).normalized()
            z = ax.cross(y)
            if z.length > 1e-4: b.align_roll(z)
            parent = b
        if limb.startswith("leg"):
            t = eb.new(bone_name(limb, side, "tip")); t.parent = parent
            d = (parent.tail - parent.head).normalized()
            t.head = parent.tail; t.tail = parent.tail + d * 0.06; t.align_roll(ax.cross(d))
            ik = eb.new(bone_name(limb, side, "ik")); ik.parent = root; ik.use_deform = False
            ik.head = parent.tail; ik.tail = parent.tail + Vector((0, 0, 0.12))
    bpy.ops.object.mode_set(mode='OBJECT')
    # IK on each leg: dactyl -> merus (4 bones), the three outer joints hinges about their X (the leg's plane), the
    # merus a ball without twist
    for (limb, side) in LEGS:
        pb = rig.pose.bones
        c = pb[bone_name(limb, side, "dactyl")].constraints.new('IK')
        c.target = rig; c.subtarget = bone_name(limb, side, "ik"); c.chain_count = 4; c.use_tail = True
        for seg in ("carpus", "propodus", "dactyl"):
            p = pb[bone_name(limb, side, seg)]; p.lock_ik_y = p.lock_ik_z = True
        pb[bone_name(limb, side, "merus")].lock_ik_y = True
    for pbn in rig.pose.bones: pbn.rotation_mode = 'QUATERNION'
    weights(low, high, rig, J, tips)
    mod = low.modifiers.new("Armature", 'ARMATURE'); mod.object = rig
    low.parent = rig
    high.hide_viewport = high.hide_render = True
    log("bones", len(arm_data.bones), "deform", sum(1 for b in arm_data.bones if b.use_deform))
    save()


def weights(low, high, rig, J, tips):
    me = low.data
    _, vpc = nearest_pieces(low, high)
    cav = me.attributes.get("cavity")
    cav_v = set()
    if cav:
        for p in me.polygons:
            if cav.data[p.index].value: cav_v.update(p.vertices)
    deform = [b.name for b in rig.data.bones if b.use_deform]
    vg = {n: low.vertex_groups.new(name=n) for n in deform}
    joints = [(name, j["parent"], Vector(j["c"]), Vector(j["n"]), j["h"], CUT_R * j["r"]) for name, j in J.items()]
    near = joint_piece_sets()
    band_joint = {}
    for (limb, side), segs in LIMBS.items():
        pend = []
        for seg, ps in segs:
            if seg == "band": pend += ps; continue
            for p in pend: band_joint[p] = bone_name(limb, side, seg)
            pend = []
    jd = {j[0]: j for j in joints}
    tip_len = {}
    for (limb, side), tip in tips.items():
        d = bone_name(limb, side, "dactyl")
        tip_len[d] = (Vector(tip), (Vector(tip) - Vector(J[d]["c"])).length * 0.22, bone_name(limb, side, "tip"))
    for v in me.vertices:
        co = v.co; pc = int(vpc[v.index])
        if v.index in cav_v:
            vg["body"].add([v.index], 1.0, 'REPLACE'); continue
        g = GROUP.get(pc, "body")
        own = None if isinstance(g, tuple) else g
        best = None
        if pc in band_joint:
            name, parent, c, n, h, R = jd[band_joint[pc]]
            best = (0, name, parent, max(-h, min(h, (co - c).dot(n))), h)
        for name, parent, c, n, h, R in ([] if best else joints):
            if (co - c).length > R or pc not in near[name]: continue
            s = (co - c).dot(n)
            if abs(s) >= h: continue
            if best is None or abs(s) / h < best[0]: best = (abs(s) / h, name, parent, s, h)
        if best:
            _, child, parent, s, h = best
            t = (s + h) / (2 * h); t = t * t * (3 - 2 * t)
            w = {parent: 1 - t, child: t}
        elif own:
            w = {own: 1.0}
        else:   # a band vertex outside its zone (shouldn't happen): nearest joint's side
            nm = min(joints, key=lambda j: (co - j[2]).length)
            w = {nm[0] if (co - nm[2]).dot(nm[3]) > 0 else nm[1]: 1.0}
        if len(w) == 1:
            only = next(iter(w))
            if only in tip_len:
                tip, L, tipb = tip_len[only]
                if (co - tip).length < L: w = {tipb: 1.0}
        for b, x in w.items():
            if x > 1e-4: vg[b].add([v.index], x, 'ADD')
    share = {n: 0 for n in deform}
    for v in me.vertices:
        for g in v.groups:
            if g.weight > 0.05: share[low.vertex_groups[g.group].name] += 1
    log("vertices each bone moves (weight > 0.05)", share)
    bad = [n for n, c in share.items() if c == 0]
    assert not bad, "bones with no vertex of their own (Unity would strip them): %s" % bad
    empty = sum(1 for v in me.vertices if not v.groups or sum(g.weight for g in v.groups) < 0.99)
    log("vertices whose weights do not add up to 1:", empty)


# --------------------------------------------------------------------------------------------------------- poses

def rot_about(pb, axis_arm, deg):
    """Turn a pose bone by deg about an armature-space axis, as the bone stands now (its parents already posed)."""
    bpy.context.view_layer.update()
    q = pb.rotation_quaternion.copy()
    a = (q.to_matrix() @ (pb.matrix.to_3x3().inverted() @ Vector(axis_arm))).normalized()
    pb.rotation_quaternion = Quaternion(a, math.radians(deg)) @ q


def bend(pb, deg):
    """Turn a pose bone about its own X (the hinge axis its roll was set to)."""
    pb.rotation_quaternion = pb.rotation_quaternion @ Quaternion((1, 0, 0), math.radians(deg))


def aim(pb, direction):
    """Turn a pose bone (the shortest way) until it points along an armature-space direction."""
    bpy.context.view_layer.update()
    cur, want = (pb.tail - pb.head).normalized(), Vector(direction).normalized()
    ax = cur.cross(want)
    if ax.length > 1e-6: rot_about(pb, ax, math.degrees(cur.angle(want)))


def reset(rig):
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion(); pb.location = (0, 0, 0)


def leg_tip_rest(rig, limb, side):
    return rig.pose.bones[bone_name(limb, side, "ik")].bone.head_local.copy()


def set_target(rig, limb, side, world):
    pb = rig.pose.bones[bone_name(limb, side, "ik")]
    pb.location = pb.bone.matrix_local.to_3x3().inverted() @ (Vector(world) - pb.bone.head_local)


def plant(rig, limb, side, dx=0.0):
    """A foot set down on the sand (the model's hind feet hang 8 cm up in the bind pose)."""
    t = leg_tip_rest(rig, limb, side)
    set_target(rig, limb, side, Vector((t.x + dx, t.y, 0.0)))


def body_to(rig, offset, tilt_x=0.0, tilt_y=0.0):
    pb = rig.pose.bones["body"]
    pb.location = pb.bone.matrix_local.to_3x3().inverted() @ Vector(offset)
    if tilt_x: rot_about(pb, (1, 0, 0), tilt_x)
    if tilt_y: rot_about(pb, (0, 1, 0), tilt_y)


def claws_up(rig, open_deg):
    """Both claws raised up and out in front of the shell (the display a crab makes at a passer-by)."""
    pb = rig.pose.bones
    for side in "lr":
        sx = 1 if side == "l" else -1
        aim(pb[bone_name("claw", side, "merus")], (0.62 * sx, -0.5, 0.6))
        aim(pb[bone_name("claw", side, "propodus")], (0.18 * sx, -0.62, 0.76))
        bend(pb[bone_name("claw", side, "dactyl")], open_deg * claw_open_sign(rig, side))


GROUP_A = [("leg1", "l"), ("leg3", "l"), ("leg2", "r"), ("leg4", "r")]
GROUP_B = [("leg2", "l"), ("leg4", "l"), ("leg1", "r"), ("leg3", "r")]


def pose(rig, name):
    reset(rig)
    pb = rig.pose.bones
    if name == "rest":
        return
    for limb, side in LEGS: plant(rig, limb, side)
    if name in ("step_a", "step_b"):
        # one sideways step to the crab's left (+X, along the file): half the legs lifted and reaching, half planted
        swing, stand = (GROUP_A, GROUP_B) if name == "step_a" else (GROUP_B, GROUP_A)
        sh = 0.08 if name == "step_a" else -0.04
        body_to(rig, (sh, 0, -0.04), tilt_y=-3.0 if name == "step_a" else 2.0)
        for limb, side in swing:
            t = leg_tip_rest(rig, limb, side)
            reach = 0.04 if side == "l" else -0.1          # the leading side reaches out, the trailing one draws in
            set_target(rig, limb, side, Vector((t.x + reach + sh, t.y, 0.28)))
        for limb, side in stand:
            plant(rig, limb, side, -0.06 if side == "l" else 0.08)   # the body has moved over the planted feet
        for side in "lr":
            bend(pb[bone_name("claw", side, "merus")], 8)
    elif name in ("claws_open", "claws_shut"):
        body_to(rig, (0, 0.03, 0.06), tilt_x=-6)
        claws_up(rig, 34 if name == "claws_open" else -6)
        for side in "lr":
            rot_about(pb[bone_name("eyestalk", side, "")], (1, 0, 0), -12)
    elif name == "crouch":
        body_to(rig, (0, 0.04, -0.3), tilt_x=4)
        for side in "lr":
            sx = 1 if side == "l" else -1
            aim(pb[bone_name("claw", side, "merus")], (0.55 * sx, -0.75, -0.35))     # claws drawn in, low
            aim(pb[bone_name("claw", side, "propodus")], (-0.55 * sx, -0.8, -0.25))
            rot_about(pb[bone_name("mouth", side, "")], (1, 0, 0), 14)               # the mouth plates part
            rot_about(pb[bone_name("eyestalk", side, "")], (0, 1, 0), 55 * sx)        # eyes half laid down
    elif name == "eyes_up":
        for side in "lr":
            e = pb[bone_name("eyestalk", side, "")]
            rot_about(e, (1, 0, 0), -16)                                    # leaned back to look over the shell
            rot_about(e, (0, 1, 0), 10 if side == "l" else -10)            # and a little apart (+ about Y: up -> +X)
    elif name == "eyes_down":
        for side in "lr":
            e = pb[bone_name("eyestalk", side, "")]
            rot_about(e, (0, 1, 0), 65 if side == "l" else -65)           # laid outward along the shell's front edge
            rot_about(e, (1, 0, 0), 8)
    elif name in ("claws_aside", "mouth_open"):
        claws_up(rig, 0)                                                    # the claws out of the way of the mouth
        if name == "mouth_open":
            for side in "lr":
                rot_about(pb[bone_name("mouth", side, "")], (1, 0, 0), 35)
                rot_about(pb[bone_name("mouth", side, "")], (0, 0, 1), 10 if side == "l" else -10)


def claw_open_sign(rig, side):
    """+1 if turning the upper finger about its hinge axis by + opens the claw (moves away from the lower finger)."""
    pb = rig.pose.bones[bone_name("claw", side, "dactyl")]
    b = pb.bone
    head, tail = b.head_local, b.tail_local
    ax = (b.matrix_local.to_3x3() @ Vector((1, 0, 0))).normalized()
    q = Quaternion(ax, math.radians(10))
    new_tail = head + q @ (tail - head)
    return 1 if new_tail.z > tail.z else -1


# --------------------------------------------------------------------------------------------------------- render

SHOTS = {
    # name: (pose, camera location, aim, lens, label[, the pose on the left instead of rest, its label])
    "rest_game": ("rest", (5.2, -5.6, 2.7), (0.0, -0.1, 0.45), 50, "쉰 자세"),
    "step_a_game": ("step_a", (1.6, -7.4, 1.5), (0.0, 0.0, 0.45), 50, "옆걸음 A (다리 넷 들고 왼쪽으로) — 앞에서"),
    "step_b_game": ("step_b", (1.6, -7.4, 1.5), (0.0, 0.0, 0.45), 50, "옆걸음 B (나머지 넷) — 앞에서"),
    "claws_open_game": ("claws_open", (3.2, -6.6, 2.2), (0.0, -0.3, 0.7), 50, "집게 들어 벌림"),
    "claws_shut_game": ("claws_shut", (3.2, -6.6, 2.2), (0.0, -0.3, 0.7), 50, "집게 들어 닫음"),
    "crouch_game": ("crouch", (5.2, -5.6, 2.7), (0.0, -0.1, 0.35), 50, "몸 낮춰 웅크림"),
    "eyes_up_close": ("eyes_up", (1.2, -3.0, 1.6), (0.0, -0.55, 0.95), 50, "눈자루 세움"),
    "eyes_down_close": ("eyes_down", (1.2, -3.0, 1.6), (0.0, -0.55, 0.95), 50, "눈자루 눕힘"),
    "mouth_open_close": ("mouth_open", (0.55, -3.3, 0.12), (0.05, -0.45, 0.62), 50, "입 판 벌림 (아래에서)", "claws_aside",
                         "입 닫음 (집게는 들어 비킴)"),
    "step_a_knee_close": ("step_a", (2.4, -2.4, 1.0), (1.05, -0.1, 0.45), 50, "옆걸음 A 가까이 — 무릎"),
    "crouch_knee_close": ("crouch", (2.3, -2.2, 0.9), (1.0, 0.0, 0.35), 50, "웅크림 가까이 — 무릎"),
    "claws_open_close": ("claws_open", (2.4, -2.5, 1.6), (0.7, -0.6, 1.05), 50, "집게 벌림 가까이 — 어깨 · 손목 · 손가락"),
}


def setup_render(samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.samples = samples
    try: sc.cycles.use_denoising = True
    except Exception: pass
    sc.render.resolution_x, sc.render.resolution_y = 1100, 800
    sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.get("White") or bpy.data.worlds.new("White"); world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (1, 1, 1, 1); bg.inputs[1].default_value = 0.9
    sc.world = world
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN'))
    sun.data.energy = 3.0; sun.data.angle = math.radians(10)
    sun.rotation_euler = (math.radians(40), 0, math.radians(30)); sc.collection.objects.link(sun)
    floor = bpy.data.meshes.new("Floor"); fo = bpy.data.objects.new("Floor", floor); sc.collection.objects.link(fo)
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=20); bm.to_mesh(floor); bm.free()
    fm = bpy.data.materials.new("FloorMat"); fm.use_nodes = True
    fb = next(n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    fb.inputs["Base Color"].default_value = (0.92, 0.92, 0.92, 1); fb.inputs["Roughness"].default_value = 0.9
    floor.materials.append(fm)
    fo.is_shadow_catcher = True
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    txt = None
    if os.path.exists(FONT):
        cu = bpy.data.curves.new("Label", 'FONT'); cu.font = bpy.data.fonts.load(FONT); cu.size = 0.035
        txt = bpy.data.objects.new("Label", cu); sc.collection.objects.link(txt); txt.parent = cam
        txt.location = (-0.32, 0.205, -1.0)
        tm = bpy.data.materials.new("LabelMat"); tm.use_nodes = True
        e = tm.node_tree.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = (0.05, 0.05, 0.05, 1)
        out = next(n for n in tm.node_tree.nodes if n.type == "OUTPUT_MATERIAL")
        tm.node_tree.links.new(e.outputs[0], out.inputs[0]); cu.materials.append(tm)
        txt.visible_shadow = False
    return cam, txt, (sun, fo)


def render(views, samples):
    os.makedirs(STILLS, exist_ok=True)
    sc = bpy.context.scene
    rig = bpy.data.objects["Crab_Rig"]
    cam, txt, extra = setup_render(samples)
    for name in views:
        p, loc, aim, lens, label = SHOTS[name][:5]
        base, base_label = SHOTS[name][5:] or ("rest", "쉰 자세")
        cam.location = loc; cam.data.lens = lens
        cam.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        halves = []
        for which in (base, p) if p != base else (base,):
            pose(rig, which)
            bpy.context.view_layer.update()
            if txt: txt.data.body = base_label if which == base else label
            path = os.path.join(STILLS, "_tmp_%s.png" % which)
            sc.render.filepath = path
            bpy.ops.render.render(write_still=True)
            halves.append(path)
        out = os.path.join(STILLS, "crab_bend_%s.png" % name)
        side_by_side(halves, out)
        for hpath in halves: os.remove(hpath)
        log("render", out)
    pose(rig, "rest")
    for o in (cam, txt) + extra:
        if o: bpy.data.objects.remove(o)


def side_by_side(paths, out):
    imgs = [bpy.data.images.load(p) for p in paths]
    arrs = [np.array(i.pixels[:], np.float32).reshape(i.size[1], i.size[0], 4) for i in imgs]
    gap = np.ones((arrs[0].shape[0], 12, 4), np.float32); gap[..., :3] = 0.75
    parts = []
    for a in arrs: parts += [a, gap]
    full = np.concatenate(parts[:-1], axis=1)
    img = bpy.data.images.new("sbs", full.shape[1], full.shape[0], alpha=False)
    img.pixels.foreach_set(full.ravel()); img.filepath_raw = out; img.file_format = 'PNG'; img.save()
    for i in imgs + [img]: bpy.data.images.remove(i)


def render_weights():
    """Every vertex coloured by its strongest bone, from above and from the front-left (stills/crab_weights.png)."""
    low = bpy.data.objects["Crab"]; me = low.data
    import colorsys
    cols = {g.index: colorsys.hsv_to_rgb((g.index * 0.618034) % 1.0, 0.8 if g.name != "body" else 0.0, 0.95)
            for g in low.vertex_groups}                     # the body white, the limbs' bones in spread-out hues
    ca = me.color_attributes.new("w", 'FLOAT_COLOR', 'POINT'); me.color_attributes.active_color = ca
    for v in me.vertices:
        g = max(v.groups, key=lambda g: g.weight, default=None)
        c = cols[g.group] if g else (1, 0, 1)
        blend = sorted(v.groups, key=lambda g: -g.weight)
        if len(blend) > 1 and blend[1].weight > 0.2:
            c2 = cols[blend[1].group]; t = blend[1].weight
            c = tuple(a * (1 - t) + b * t for a, b in zip(c, c2))
        ca.data[v.index].color = c + (1,)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.color_type = 'VERTEX'; sc.display.shading.light = 'STUDIO'
    sc.render.resolution_x, sc.render.resolution_y = 1100, 800
    world = bpy.data.worlds.get("White") or bpy.data.worlds.new("White"); sc.world = world; world.color = (1, 1, 1)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    paths = []
    for i, (loc, aim) in enumerate((((0, -0.3, 7.5), (0, -0.3, 0)), ((3.6, -4.6, 2.4), (0, -0.2, 0.4)))):
        cam.location = loc; cam.data.lens = 40
        cam.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(STILLS, "_tmp_w%d.png" % i); sc.render.filepath = p; bpy.ops.render.render(write_still=True)
        paths.append(p)
    side_by_side(paths, os.path.join(STILLS, "crab_weights.png"))
    for p in paths: os.remove(p)
    me.color_attributes.remove(me.color_attributes["w"])
    bpy.data.objects.remove(cam)
    log("render weights")


# --------------------------------------------------------------------------------------------------------- export

def export():
    rig, low = bpy.data.objects["Crab_Rig"], bpy.data.objects["Crab"]
    pose(rig, "rest"); bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False,
                             object_types={'ARMATURE', 'MESH'}, mesh_smooth_type='OFF', use_mesh_modifiers=False,
                             use_armature_deform_only=True, path_mode='STRIP', add_leaf_bones=False, bake_anim=False)
    log("export", FBX)


if __name__ == "__main__":
    stage = OPT.get("stage", "all")
    order = ["build", "low", "rig"]
    for s in (order if stage == "all" else [] if stage == "view" else [stage]):
        {"build": stage_build, "low": stage_low, "rig": stage_rig}[s]()
    if "render" in OPT or "export" in OPT or "weights" in OPT:
        if stage not in ("rig", "all"): bpy.ops.wm.open_mainfile(filepath=BLEND)
        if "weights" in OPT: render_weights()
        if "render" in OPT:
            views = OPT["views"].split(",") if isinstance(OPT.get("views"), str) else list(SHOTS)
            render(views, int(OPT.get("samples", 24)))
        if "export" in OPT: export()
