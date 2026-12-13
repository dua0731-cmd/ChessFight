"""Zone 2's rope nets (R1080 12-13, the user "남은 모델링 작업 이어가": the climbing nets and the bridge's safety nets were
still the grey box - an orange board with painted lines, a grey floor with painted lines). Shared by make_Z2_A12_* and
make_Z2_A13_*: hemp rope as twisted tubes, knots, the materials with fixed colours (no asset picture: the nets were not in
the 12-11 sheets) - the hemp is the builder's rope colour (#B8925A), the timber the A03 rail's grain texture.

Blender frame as z2_make_common: x = the game's x (east), y = the game's z (north), z = up; a model's front toward -y.
"""
import math
import os
import shutil

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import z2_make_common as C

HEMP = (0.48, 0.29, 0.10)          # linear of the builder's M_DrillRope #B8925A
HEMP_DARK = (0.30, 0.17, 0.06)
TIMBER_DARK = (0.13, 0.065, 0.03)  # weathered boards behind a net
IRON = (0.12, 0.10, 0.09)
REPO_RES = os.path.join(C.REPO, 'Assets', 'Resources', 'FlagDrillYard', 'Models', 'Z2')


def rope_texture(path, colour, res=128, seed=11):
    """Twisted hemp: three strands as diagonal bands along U (the rope's length), fibre speckle."""
    rng = np.random.default_rng(seed)
    u, v = np.meshgrid(np.linspace(0, 1, res, endpoint=False), np.linspace(0, 1, res, endpoint=False))
    band = 0.5 + 0.5 * np.cos(2 * math.pi * (3 * u * 4 + v * 3))          # 3 strands, 4 lays a tile
    groove = np.clip((band - 0.15) / 0.85, 0, 1) ** 0.6
    shade = 0.62 + 0.38 * groove + rng.normal(0, 0.05, (res, res))
    rgb = np.stack([np.clip(np.array(colour)[i] * shade, 0, 1) for i in range(3)], -1)
    return C._save(path, rgb)


def kit(folder, name):
    """hemp (twist texture), dark hemp (knots, binding), dark timber (A03's grain, darkened), timber (A03's), iron."""
    tex = os.path.join(folder, 'textures')
    os.makedirs(tex, exist_ok=True)
    rimg = rope_texture(os.path.join(tex, name + '_hemp.png'), HEMP)
    a03 = os.path.join(REPO_RES, 'Z2_A03_timber_rail', 'Z2_A03_timber_rail_wood.png')
    wood_png = os.path.join(tex, name + '_wood.png')
    shutil.copyfile(a03, wood_png)
    wimg = bpy.data.images.load(wood_png)
    dimg = C.wood_texture(os.path.join(tex, name + '_board.png'), TIMBER_DARK, seed=7)
    return {
        'hemp': C.material(name + '_hemp', HEMP, 0.9, image=rimg),
        'knot': C.material(name + '_knot', HEMP_DARK, 0.92),
        'board': C.material(name + '_board', TIMBER_DARK, 0.8, image=dimg),
        'wood': C.material(name + '_wood', (0.55, 0.25, 0.07), 0.7, image=wimg),
        'iron': C.material(name + '_iron', IRON, 0.45, 0.6),
    }


def rope(p, mat, a, b, r, seg=8, uv_per_m=2.0):
    """A straight rope from a to b (tube, no caps), U along it (uv_per_m tiles a metre), V round it."""
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    if L < 1e-6:
        return
    q = d.normalized().to_track_quat('Z', 'Y')
    m = Matrix.Translation(a) @ q.to_matrix().to_4x4()
    before = set(p.bm.faces)
    ring = []
    for end in (0.0, L):
        ring.append([p.bm.verts.new(m @ Vector((r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), end)))
                     for i in range(seg)])
    slot = p._slot(mat)
    for i in range(seg):
        j = (i + 1) % seg
        f = p.bm.faces.new((ring[0][i], ring[0][j], ring[1][j], ring[1][i]))
        f.material_index = slot
        for lp, (uu, vv) in zip(f.loops, ((0, i / seg), (0, (i + 1) / seg), (L * uv_per_m, (i + 1) / seg), (L * uv_per_m, i / seg))):
            lp[p.uv].uv = (uu, vv)
    new = [f for f in p.bm.faces if f not in before]
    bmesh.ops.recalc_face_normals(p.bm, faces=new)


def knot(p, mat, at, r, squash=(1.0, 0.7, 1.0)):
    """A knot: a small squashed ball."""
    before = set(p.bm.faces)
    m = Matrix.Translation(Vector(at)) @ Matrix.Diagonal(Vector(squash)).to_4x4()
    bmesh.ops.create_icosphere(p.bm, subdivisions=1, radius=r, matrix=m)
    p._finish_new(before, mat, 1.0)
