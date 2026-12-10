"""Draw the rooks' rampart grey box in Blender from rr_layout.py and render clean views of it.

  blender -b --factory-startup --python rr_blockout.py -- --out <dir> [--views v1,v2] [--res 1600x900] [--samples 48] [--save 1]
                                                          [--pawns "x,y,z,heading,colour;..."] [--sun "elev,azim,strength"]

The game's frame (x east, y up, z north) becomes Blender's (x, z, y): no mirror. One mesh per material.
"""
import os
import sys
import math
import bpy
import bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), 'proc')]
import rr_layout as L          # noqa: E402
import pg_render as R          # noqa: E402
import pg_mats                 # noqa: E402
from pg_core import srgb       # noqa: E402

MATS = {
    'stone': ('#dccfb9', 0.8), 'walk': ('#cbbda3', 0.85), 'grass': ('#8fb76a', 0.95), 'earth': ('#b28f63', 0.95), 'rock': ('#8e8272', 0.9),
    'wood': ('#9b6b3e', 0.75), 'hide': ('#7a5232', 0.85), 'iron': ('#4b4e55', 0.5), 'roof': ('#2d3d6e', 0.6), 'cloth': ('#f2ede0', 0.85),
    'gold': ('#d4a336', 0.4), 'figure': ('#c9a77a', 0.85), 'defender': ('#5d7192', 0.6), 'rook': ('#efe6d2', 0.5), 'knight': ('#8a5a36', 0.6),
    'sq_light': ('#f2e8d2', 0.7), 'sq_dark': ('#7d6649', 0.7), 'line': ('#6f8fc9', 0.7), 'ladder': ('#e39a3c', 0.7), 'tower_floor': ('#c7b08a', 0.8),
    'pennant': ('#c8472f', 0.8), 'carpet': ('#b3263a', 0.9), 'arrow': ('#ffd45a', 0.5), 'mark': ('#e03131', 0.6),
    'gate_dark': ('#3a3530', 0.9),
    'pawn_white': ('#f3ead8', 0.35), 'pawn_black': ('#34343c', 0.35), 'scarf_blue': ('#2f6fe0', 0.6), 'scarf_red': ('#d83a30', 0.6),
}


def B(p):
    """A point of the game's frame in Blender's."""
    return Vector((p[0], p[2], p[1]))


def material(key):
    name = 'RR_' + key
    m = bpy.data.materials.get(name)
    if m:
        return m
    colour, rough = MATS[key]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = srgb(colour)
    bsdf.inputs['Roughness'].default_value = rough
    if key == 'gold':
        bsdf.inputs['Metallic'].default_value = 1.0
    return m


class Drawer:
    def __init__(self):
        self.bm = {}

    def of(self, key):
        if key not in self.bm:
            self.bm[key] = bmesh.new()
        return self.bm[key]

    def box(self, s):
        dx, dz = s['dir']
        along = Vector((dx, dz, 0.0))
        depth = Vector((-dz, dx, 0.0))
        up = Vector((0.0, 0.0, 1.0))
        t = math.radians(s.get('tilt', 0.0))
        if t:
            up, depth = up * math.cos(t) + depth * math.sin(t), depth * math.cos(t) - up * math.sin(t)
        sx, sy, sz = s['size']
        M = Matrix.Identity(4)
        M.col[0].xyz = along * sx
        M.col[1].xyz = depth * sz
        M.col[2].xyz = up * sy
        M.col[3].xyz = B(s['c'])
        bmesh.ops.create_cube(self.of(s['mat']), size=1.0, matrix=M)

    def round(self, key, M, r1, r2, depth, seg=36):
        bm = self.of(key)
        out = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=depth, matrix=M)
        faces = set()
        for v in out['verts']:
            faces.update(v.link_faces)
        for f in faces:
            if len(f.verts) <= 4:
                f.smooth = True
            else:
                for e in f.edges:
                    e.smooth = False

    def cyl(self, s):
        M = Matrix.Translation(B(s['c']))
        if s['axis'] == 'x':
            M = M @ Matrix.Rotation(math.radians(90.0), 4, 'Y')
        seg = 12 if s['d'] < 0.4 else (20 if s['d'] < 2.0 else 40)
        self.round(s['mat'], M, s['d'] * 0.5, s['d'] * 0.5, s['length'], seg)

    def cone(self, s):
        b = s['base']
        M = Matrix.Translation(B((b[0], b[1] + s['h'] * 0.5, b[2])))
        self.round(s['mat'], M, s['d'] * 0.5, 0.0, s['h'], 40)

    def ball(self, s):
        bm = self.of(s['mat'])
        out = bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=s['d'] * 0.5, matrix=Matrix.Translation(B(s['c'])))
        for v in out['verts']:
            for f in v.link_faces:
                f.smooth = True

    def slab(self, s):
        a, b = B(s['a']), B(s['b'])
        along = b - a
        length = along.length
        along.normalize()
        w = Vector((0.0, 0.0, 1.0)).cross(along)
        if w.length < 1e-4:
            w = Vector((1.0, 0.0, 0.0))
        w.normalize()
        t = along.cross(w)
        M = Matrix.Identity(4)
        M.col[0].xyz = w * s['width']
        M.col[1].xyz = along * length
        M.col[2].xyz = t * s['thick']
        M.col[3].xyz = (a + b) * 0.5
        bmesh.ops.create_cube(self.of(s['mat']), size=1.0, matrix=M)

    def ramp(self, s):
        bm = self.of(s['mat'])
        x0, x1, z0, z1, y0, y1 = s['x0'], s['x1'], s['z0'], s['z1'], s['y0'], s['y1']
        pts = [(x0, y0 - 0.5, z0), (x1, y0 - 0.5, z0), (x1, y0 - 0.5, z1), (x0, y0 - 0.5, z1), (x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)]
        vs = [bm.verts.new(B(p)) for p in pts]
        for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            bm.faces.new([vs[i] for i in f])

    def pawn(self, at, heading, colour):
        x, y, z = at
        body = 'pawn_white' if colour == 'white' else 'pawn_black'
        self.round(body, Matrix.Translation(B((x, y + 0.06, z))), 0.30, 0.30, 0.12, 24)
        self.round(body, Matrix.Translation(B((x, y + 0.40, z))), 0.27, 0.15, 0.60, 24)
        self.ball(dict(mat=body, c=(x, y + 0.80, z), d=0.52))
        self.round('scarf_blue' if colour == 'white' else 'scarf_red', Matrix.Translation(B((x, y + 0.60, z))), 0.19, 0.17, 0.09, 20)

    def art_hints(self):
        """Marks that are not in the game's grey box, drawn so every view paints the same design (2026-12-02): the outer
        gate's face gets a dark arched gateway behind its portcullis bars."""
        bm = self.of('gate_dark')
        z = 3 * L.K - 0.02
        x0, x1, spring = L.GATE_X0 + 2.2, L.GATE_X1 - 2.2, 2.6
        cx, r = (x0 + x1) * 0.5, (x1 - x0) * 0.5
        pts = [(x0, 0.0), (x1, 0.0), (x1, spring)]
        pts += [(cx + r * math.cos(math.radians(a)), spring + r * math.sin(math.radians(a))) for a in range(10, 180, 10)]
        pts += [(x0, spring)]
        bm.faces.new([bm.verts.new(B((x, y, z))) for (x, y) in reversed(pts)])
        x = x0 + 0.6
        while x < x1 - 0.3:                                   # the bars carried up to the arch
            top = spring + math.sqrt(max(r * r - (x - cx) ** 2, 0.0)) - 0.15
            self.box(dict(mat='iron', c=(x, top * 0.5, z - 0.08), size=(0.18, top, 0.12), dir=(1.0, 0.0)))
            x += 1.1
        for y in (1.6, 3.4, 5.2):
            half = r if y <= spring else math.sqrt(max(r * r - (y - spring) ** 2, 0.0))
            self.box(dict(mat='iron', c=(cx, y, z - 0.1), size=(2 * half - 0.3, 0.18, 0.1), dir=(1.0, 0.0)))

    def build(self, shapes, col, extra_pawns=(), figures=True):
        for s in shapes:
            if s['name'] == 'portcullis bar':
                continue                                      # replaced by the arched gateway of art_hints
            if not figures and (s.get('tag') == 'figure' or s['name'].startswith(('ladder crew', 'rook defender'))):
                continue                                      # map art without characters (JY 2026-12-03)
            getattr(self, s['kind'])(s)
        self.art_hints()
        for (x, y, z, heading, colour) in (list(L.PAWNS) + list(extra_pawns)) if figures else []:
            self.pawn((x, y, z), heading, colour)
        for key, bm in self.bm.items():
            me = bpy.data.meshes.new('RR_' + key)
            bm.normal_update()
            bm.to_mesh(me)
            bm.free()
            ob = bpy.data.objects.new('RR_' + key, me)
            ob.data.materials.append(material(key))
            col.objects.link(ob)


# name: (camera position, target, lens) in the game's frame
VIEWS = {
    'v1_overview': ((112, 78, -66), (-2, 6, 60), 24),
    'v2_glacis': ((6.0, 3.4, -9.5), (-12.0, 4.5, 17.0), 20),
    'v3_outer_walk': ((-13.5, L.W1 + 2.7, L.FACE1 + 5.6), (20.0, L.W1 + 2.5, L.FACE1 + 9.0), 18),
    'v3b_outer_wall': ((-17.0, 11.0, 38.0), (14.0, 3.5, 23.0), 20),
    'v4_lower_ward': ((13.0, L.W1 + 3.2, L.FACE1 + 6.8), (26.0, 9.5, 60.0), 18),
    'v5_drill_square': ((21.0, L.W2 + 4.2, 60.0), (-14.0, L.W2 + 1.5, 76.0), 18),
    'v6_cranes': ((-26.5, L.W2 + 2.8, L.wall2_face(-26.5) + 4.5), (-43.0, 22.0, 97.0), 18),
    'v7_inner_walk': ((-27.5, L.W3 + 2.9, L.wall3_face(-27.5) + 6.2), (-12.0, 27.0, 112.5), 18),
    'v8_keep_bridge': ((-4.0, L.GATE_Y + 3.2, 109.5), (0.5, L.GATE_Y + 2.5, 147.0), 18),
    # Eye-level views behind the player's pawn, as JY's measure sheets are framed (2026-12-03). Each wants its own
    # foreground pawn: pass it with --pawns.
    'e2_glacis': ((-3.5, 2.2, -13.0), (-8.0, 0.6, 14.0), 20),          # --pawns "-4.2,0,-8.8,0,white" --sun "36,135,4.6"
    # Elevated three-quarter views from above and behind the racers, on a diagonal, as the game's own concept sheets
    # are framed (the map-generation hand-off of 2026-10-27: "from just above balcony height").
    'q2_glacis': ((9.0, 7.5, -15.0), (-15.0, 2.0, 13.0), 24),          # --pawns "4.5,0,-9.5,315,white" --sun "42,135,4.4"
}


def main():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    arg = dict(zip(argv[0::2], argv[1::2]))
    out = arg.get('--out', os.path.join(HERE, 'out'))
    views = [v for v in arg.get('--views', ','.join(VIEWS)).split(',') if v]
    w, h = (int(v) for v in arg.get('--res', '1600x900').split('x'))
    samples = int(arg.get('--samples', '48'))

    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    col = bpy.data.collections.new('Rampart')
    sc.collection.children.link(col)
    extra = []
    for item in [p for p in arg.get('--pawns', '').split(';') if p]:        # "x,y,z,heading,colour;..."
        x, y, z, heading, colour = item.split(',')
        extra.append((float(x), float(y), float(z), float(heading), colour))
    Drawer().build(L.shapes(), col, extra, figures=arg.get('--figures', '1') != '0')

    sc.world = pg_mats.world(top='#4f9ff0', horizon='#cfe6ff', ground='#9aa58f', light=1.0, seen=1.0)
    if '--sun' in arg:                                                       # "elevation,azimuth,strength": a low warm sun
        elev, azim, power = (float(v) for v in arg['--sun'].split(','))
        R.sun('Sun', elev, azim, power, colour=(1.0, 0.95, 0.86), angle_deg=2.0, col=col)   # late morning, not golden hour
    else:
        R.sun('Sun', 48.0, 118.0, 4.2, colour=(1.0, 0.96, 0.9), angle_deg=1.5, col=col)
    R.cycles(w, h, samples=samples, exposure=0.0, bounces=3)
    os.makedirs(out, exist_ok=True)
    for name in views:
        pos, tgt, lens = VIEWS[name]
        cam = R.camera(name, tuple(B(pos)), tuple(B(tgt)), lens=lens, col=col)
        sc.camera = cam
        R.render(os.path.join(out, name + '.png'))
        print('RR rendered', name)
    if arg.get('--save') == '1':
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'rampart_blockout.blend'))


if __name__ == '__main__':          # rr_scene.py imports the Drawer from this file
    main()
