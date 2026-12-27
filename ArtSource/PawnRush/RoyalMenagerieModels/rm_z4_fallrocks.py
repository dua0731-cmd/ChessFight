"""Royal menagerie zone 4: the rocks behind the crocodiles' pond's waterfall (R1121, 2026-12-22, the user: "좋은 방법이 있어
지금 동물원에 있는 돌을 폭포수 뒤에 빈 공간에 깔아서 빈 종이 처럼 된 부분을 가리고 돌에 따라 계산 되게 하는 건?").

    blender -b --factory-startup --python rm_z4_fallrocks.py -- [stills] [export]

The fall leaves the pond's lip at 2.5 m/s and lands 3 m out from the tier's wall: seen from the side it stood off the wall
like a sheet of paper with nothing behind it. The menagerie's own rock (the chiselled boulders of sheet A07 as
rm_z4_pond.boulder has them - broad flat facets, round edges; slot "RM | rock") heaped against that wall fills the gap:
 - the heap: boulders laid one by one in the lowest hollow of those under them, big at the pool's floor and small under
   the lip, each as deep as the gap is at its height (the water's back less a hand's breadth), its top uneven;
 - its shoulders: at the fall's two ends the heap comes out as far as the water's face, so the water runs down between
   them and its edge lies against rock (where one saw behind it), then falls back to the wall and down to the pool;
 - LEDGES: rocks that stand out through the water, no two alike: broad ones it leaps out from, leaning ones it runs off to
   one side, small ones that split it;
 - the bank: a rough face of the same rock against the wall, so no gap between the boulders shows the marble.

  RM_Z4_FallRocks - the section's frame; covers nothing of the graybox (a picture: no collider, nobody walks there).

RoyalMenagerieWater.cs reads this model's mesh as the map loads: where the rocks' faces stand is where the water breaks,
parts and splashes, and where the pool's waves turn back. Move a rock here and the water follows.

A boulder is the solid 15 - 19 planes cut (their dual's hull: exact, no slivers), its edges rounded; the far half (_LOD1)
is the solid itself. Only what can be seen is kept: faces in the wall, under the pool's floor or inside another boulder go.
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.environ.get("RM_MODELS", HERE))
import bmesh, bpy                                  # noqa: E402
from mathutils import Matrix, Vector, noise        # noqa: E402
import rm_kit as k                                 # noqa: E402
import rm_rings as rr                              # noqa: E402

MODEL = "RM_Z4_FallRocks"
WALL, FLOOR, LEVEL = 35.905, -1.8, -.6             # the pool's north face, its floor, its water (RoyalMenagerieBuilder)
# the fall (RoyalMenagerieWater.cs): its brink, its speed there in and down, its two ends, its thickness (Slab)
BRINK_R, SHEET_TOP, V_IN, V_DOWN, B0, B1, G = 35.965, 7.554, 2.452, .3, -3.85, 19.85, 9.81
THIN, THICK, GROWS = .224, .95, 1.25
FALL_TIME = (-V_DOWN + math.sqrt(V_DOWN ** 2 + 2 * G * (SHEET_TOP - LEVEL))) / G
DEG = math.pi / 180 * WALL                         # metres along the wall a degree
S0, S1 = B0 * DEG, B1 * DEG


def sheet(y):
    """The radius of the fall's front at height y, and how thick its body is there."""
    h = max(SHEET_TOP - y, 0)
    t = (-V_DOWN + math.sqrt(V_DOWN ** 2 + 2 * G * h)) / G
    return BRINK_R - V_IN * t, THIN + (THICK - THIN) * (t / FALL_TIME) ** GROWS


def back(y):
    r, thick = sheet(y)
    return r + thick


def solid(planes):
    """The points where the half-spaces n . x <= h meet (h > 0: the origin inside): the dual's hull's faces."""
    bm = bmesh.new()
    for n, h in planes:
        bm.verts.new(n / h)
    bmesh.ops.convex_hull(bm, input=bm.verts[:])
    bm.normal_update()
    pts = []
    for f in bm.faces:
        d = f.normal.dot(f.verts[0].co)
        if abs(d) > 1e-6:
            p = f.normal / d
            if all((p - q).length > .10 for q in pts):
                pts.append(p)
    bm.free()
    return pts


class Stone:
    """b its bearing, r its middle, y its height; half sizes along the wall, out from it, up. `ledge`: its top - (how steep
    its west side falls, its east side, how it leans out toward the pit), rises a metre."""

    def __init__(self, b, r, y, wide, deep, high, rnd, ledge=None, turn=None, lean=.22, cuts=None):
        self.c = rr.P(b, r, y)
        self.size = min(wide, deep, high)
        planes = []
        golden, count, at = math.pi * (3 - math.sqrt(5)), cuts or rnd.randint(15, 19), rnd.uniform(0, 6.283)
        for i in range(count):                    # spread evenly round the ball, then each moved: no side left uncut
            z = 1 - 2 * (i + .5) / count
            q = math.sqrt(1 - z * z)
            n = Vector((q * math.cos(golden * i + at), q * math.sin(golden * i + at), z))
            n = (n + Vector((rnd.gauss(0, .24), rnd.gauss(0, .24), rnd.gauss(0, .2)))).normalized()
            planes.append((n, rnd.uniform(.74, .97)))
        if ledge:
            planes = [(n, h) for n, h in planes if n.z < .5]
            for sx, steep in ((-1, ledge[0]), (1, ledge[1])):
                n = Vector((sx * steep * wide, -ledge[2] * deep, high)).normalized()          # (undone by the half sizes below)
                planes.append((n, rnd.uniform(.60, .66)))
                n = Vector((sx * (steep + .5) * wide, -(ledge[2] - .25) * deep, high)).normalized()
                planes.append((n, rnd.uniform(.80, .88)))
        m = (Matrix.Translation(self.c)
             @ Matrix.Rotation(-math.radians(b) + (rnd.uniform(-.5, .5) if turn is None else turn), 4, "Z")
             @ Matrix.Rotation(rnd.uniform(-lean, lean), 4, "X") @ Matrix.Rotation(rnd.uniform(-lean, lean) * (.35 if ledge else 1), 4, "Y")
             @ Matrix.Diagonal((wide, deep, high, 1)))
        self.hull = bmesh.new()
        for p in solid(planes):
            self.hull.verts.new(m @ p)
        bmesh.ops.convex_hull(self.hull, input=self.hull.verts[:])
        bmesh.ops.dissolve_limit(self.hull, angle_limit=math.radians(7), verts=self.hull.verts[:], edges=self.hull.edges[:])
        self.hull.normal_update()
        self.planes = [(f.normal.copy(), f.calc_center_median()) for f in self.hull.faces]
        self.pts = [v.co.copy() for v in self.hull.verts]

    def holds(self, p, by=.012):
        return all(n.dot(p - c) < -by for n, c in self.planes)

    def front(self):
        return min(math.hypot(p.x, p.y - rr.CZ) for p in self.pts)

    def shift(self, by):
        self.c = self.c + by
        self.hull.transform(Matrix.Translation(by))
        self.hull.normal_update()
        self.planes = [(n, c + by) for n, c in self.planes]
        self.pts = [p + by for p in self.pts]


# ledges out through the water: bearing, height of the middle, how far past the water's face, half width, half height, its
# top (how steep its west side falls, its east side, how it leans out)
LEDGES = ((12.4, 2.3, .62, 1.75, .85, (.12, .22, .22)),       # the broad one: the water leaps out from it
          (3.0, 4.25, .42, 1.05, .62, (.55, .18, .12)),       # a leaning one: most of it runs off to the west
          (17.0, 5.05, .20, .55, .42, (.7, .8, .05)),         # splits it
          (.1, 1.3, .42, .85, .55, (.25, .75, .10)),          # leaning to the east
          (7.2, .75, .50, .70, .50, (.6, .35, .15)))          # low, by the pool


def past_end(s):
    """Metres past the fall's nearer end (less than nothing between them)."""
    return max(S0 - s, s - S1)


def heap(rnd):
    """Boulders laid in the lowest hollow of the ones under them until the heap's top is reached."""
    cell = .12
    n = int((S1 - S0 + 9.6) / cell)
    s_of = [S0 - 4.8 + cell * (i + .5) for i in range(n)]
    line = [FLOOR - .25] * n                      # how high the heap stands along the wall
    top = []
    for s in s_of:
        u, rough = past_end(s), .75 * noise.noise(Vector((s * .33, 1.7, 0))) + .35 * noise.noise(Vector((s * 1.1, 5.1, 0)))
        high = 5.55 if u < -.9 else 5.55 + 1.1 * min((u + .9) / .9, 1) if u < .5 else 6.65 - 2.0 * (u - .5)
        top.append(high + rough * (1 if u < -.9 else .6))
    out = []
    for _ in range(600):
        low = min(range(n), key=lambda i: line[i] - top[i] * .0 + (9 if line[i] >= top[i] - .15 else 0) + .25 * rnd.random())
        if line[low] >= top[low] - .15:
            break
        y = line[low]
        up = min(max((y - FLOOR) / 7.4, 0), 1)     # 0 at the floor, 1 at the lip
        u = past_end(s_of[low])
        high = (1.18 - .52 * up) * rnd.uniform(.74, 1.16)
        if u > .9:
            high *= max(1.0 - .12 * (u - .9), .6)
        wide = high * rnd.uniform(1.05, 1.6)
        mid = y + high * .66
        # its face: just behind the water; out to the water's own face at the two ends; back to the wall past them
        at = min(mid + high * .2, SHEET_TOP - .3)
        behind, before = back(at) + .10 + rnd.uniform(0, .26), sheet(at)[0] - rnd.uniform(-.12, .24)
        k = min(max((u + .75) / .7, 0), 1)
        face = behind + (before - behind) * k * k * (3 - 2 * k)
        if u > .7:
            face += (WALL - .25 - face) * min((u - .7) / 3.4, 1) ** .8
        deep = max((WALL + .3 - face) * .5, .25) + .06
        st = Stone(s_of[low] / DEG, face + deep * .95, mid, wide, deep, high, rnd)
        st.shift(rr.out_dir(s_of[low] / DEG) * (face - st.front()))         # its face just where the water leaves off
        out.append(st)
        for i in range(n):
            d = (s_of[i] - s_of[low]) / (wide * .86)
            if abs(d) < 1:
                line[i] = max(line[i], mid + high * .62 * math.sqrt(1 - d * d) - high * .10)
    return out


def stones():
    rnd = random.Random(1222)
    out = heap(rnd)
    for b, y, past, wide, high, top in LEDGES:
        face = sheet(y + high * .4)[0] - past
        deep = (WALL + .2 - face) * .5
        st = Stone(b, face + deep * .92, y, wide, deep, high, rnd, ledge=top, turn=rnd.uniform(-.3, .3), lean=.06)
        st.shift(rr.out_dir(b) * (face - st.front()))
        out.append(st)
    return out


def bank(rocks, step):
    """The rough face against the wall behind the boulders: a grid `step` metres a cell, in and out by a noise."""
    s0, s1 = S0 - 1.4, S1 + 1.4
    nx, ny = int((s1 - s0) / step), int((6.1 - FLOOR) / step)
    bm = bmesh.new()
    grid = []
    for j in range(ny + 1):
        y = FLOOR + (6.1 - FLOOR) * j / ny
        row = []
        for i in range(nx + 1):
            s = s0 + (s1 - s0) * i / nx
            q = Vector((s * .8, y * .95, 3.1))
            rise = .16 + .42 * max(noise.noise(q) + .5 * noise.noise(q * 2.3), -.3)
            # it runs into the wall at its top and its ends
            over = 5.35 + .7 * noise.noise(Vector((s * .4, 9.3, 0)))
            edge = min(max((over - y) / .8, 0), 1) * min((s - s0) / 1.2, 1) * min((s1 - s) / 1.2, 1)
            row.append(bm.verts.new(rr.P(s / DEG, WALL + .12 - (rise + .22) * edge, y)))
        grid.append(row)
    for j in range(ny):
        for i in range(nx):
            a, b, c, d = grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]
            tris = ((a, b, c), (a, c, d)) if (i + j) % 2 else ((a, b, d), (b, c, d))
            for t in tris:
                bm.faces.new(t)
    bm.normal_update()
    if sum(f.normal.dot(-rr.out_dir(8)) for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    return bm


def lay(rocks, col, name, far):
    parts = []
    for i, st in enumerate(rocks):
        bm = st.hull.copy()
        bm.transform(Matrix.Translation(-st.c))
        ob = k.new_object("%s %d" % (name, i), bm, col, ("rock",))
        ob.location = st.c
        bpy.context.view_layer.update()
        k.surface_uvs(ob, i)
        if far:
            for p in ob.data.polygons:
                p.use_smooth = False
        else:
            m = k.bevel(ob, st.size * .2, 2)
            m.angle_limit = math.radians(9)
        parts.append((ob, i))
    ob = k.new_object("%s bank" % name, bank(rocks, .95 if far else .62), col, ("rock",))
    bpy.context.view_layer.update()
    k.surface_uvs(ob, 7)
    parts.append((ob, -1))
    kept = hidden = 0
    for ob, i in parts:
        if ob.modifiers:
            k.apply_modifiers(ob)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        # The shading by hand, each corner turned by the areas of the faces round it. The bevel's own (WeightedNormal) is
        # nothing at all at a corner where an edge came out with no length - a stone's whole top drew black - and a mesh
        # keeps them against the faces round the corner, which change as the hidden ones go.
        shade = None
        if ob.data.has_custom_normals:
            bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.0008)
            bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=.0005)
            bm.normal_update()
            shade = bm.loops.layers.float_vector.new("shade")
            for v in bm.verts:
                n = sum((f.normal * f.calc_area() for f in v.link_faces), Vector()).normalized()
                for loop in v.link_loops:
                    loop[shade] = n if n.dot(loop.face.normal) > .2 else loop.face.normal
        gone = []

        def away(p):
            return math.hypot(p.x, p.y - rr.CZ) > WALL + .02 or p.z < FLOOR - .01
        for f in bm.faces:
            pts = [ob.matrix_world @ v.co for v in f.verts] + [ob.matrix_world @ f.calc_center_median()]
            pts[:0] = [p.lerp(pts[-1], t) for p in pts[:-1] for t in (.33, .67)] + \
                      [p.lerp(q, .5) for p, q in zip(pts[:-1], pts[1:-1] + pts[:1])]
            inside = all(away(p) for p in pts)
            # turned to the wall and not up, behind the middle of the heap: nobody can stand there
            if not inside and i >= 0:
                n = f.normal
                o = rr.out_dir(math.degrees(math.atan2(pts[-1].x, pts[-1].y - rr.CZ)))
                inside = n.dot(o) > .6 and n.z < .28 and math.hypot(pts[-1].x, pts[-1].y - rr.CZ) > 35.0
            for j, other in enumerate(rocks):
                if inside:
                    break
                if j != i and (other.c - pts[-1]).length < 3.2 and all(other.holds(p) or away(p) for p in pts):
                    inside = True
            if inside:
                gone.append(f)
        hidden += len(gone)
        kept += len(bm.faces) - len(gone)
        bmesh.ops.delete(bm, geom=gone, context="FACES")
        bm.to_mesh(ob.data)
        bm.free()
        if shade is not None:
            normals = [Vector(d.vector) for d in ob.data.attributes["shade"].data]
            ob.data.attributes.remove(ob.data.attributes["shade"])
            if normals:
                ob.data.normals_split_custom_set(normals)
    obs = [o for o, _ in parts if len(o.data.polygons)]
    far_out = max((ob.matrix_world @ v.co - rr.P(8, 34.5, 3)).length for ob in obs for v in ob.data.vertices)
    k.join(obs, name)
    print("[fall rocks] %s: %d stones, faces %d kept %d hidden, the farthest point %.1f m from the middle" % (name, len(rocks), kept, hidden, far_out))


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rocks = stones()
    col = bpy.data.collections.new("RM z4 fallrocks")
    bpy.context.scene.collection.children.link(col)
    lay(rocks, col, "RM z4 fallrocks", False)
    far = bpy.data.collections.new("RM z4 fallrocks far")
    bpy.context.scene.collection.children.link(far)
    lay(rocks, far, "RM z4 fallrocks_LOD1", True)
    print("[fall rocks] tris", k.tris(col.all_objects), "far", k.tris(far.all_objects))
    return rocks


def stills():
    k.preview_materials()
    out = os.path.join(os.environ.get("RM_OUT", HERE), "stills", "z4")
    os.makedirs(out, exist_ok=True)
    sc, cam = k.still_setup(1600, 900, lens=28)
    k.neutral_light(sc)
    mid = rr.P((B0 + B1) * .5, 34.5, 2.6)
    for name, hide, at, frm in (("fallrocks_front", "RM z4 fallrocks far", mid, rr.P((B0 + B1) * .5, 16.5, 4.5)),
                                ("fallrocks_front_far", "RM z4 fallrocks", mid, rr.P((B0 + B1) * .5, 16.5, 4.5)),
                                ("fallrocks_west", "RM z4 fallrocks far", rr.P(2, 34.5, 2.2), rr.P(-22, 27, 2.4))):
        for c in ("RM z4 fallrocks far", "RM z4 fallrocks"):
            bpy.data.collections[c].hide_render = c == hide
        cam.location = frm
        cam.rotation_euler = (Vector(at) - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(out, name + ".png")
        bpy.ops.render.render(write_still=True)
    for c in ("RM z4 fallrocks far", "RM z4 fallrocks"):
        bpy.data.collections[c].hide_render = False


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if os.environ.get("RM_ROOT"):
        k._pg.ROOT = os.environ["RM_ROOT"]         # (a test project)
    build()
    if "stills" in args:
        stills()
    if "export" in args:
        print("RM_EXPORT", k.export("RM z4 fallrocks", MODEL, "Z4", None, lod=True))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.environ.get("RM_OUT", HERE), "rm_z4_fallrocks.blend"))
