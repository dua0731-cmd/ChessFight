"""Royal kitchen K3 (rk-north, R1097): the hearth's roast, made to read as real roast meat (the user, 12-13: "고기는 고기
재질 다시 맞춰서 실사 느낌이 나게"). Used by rk_k3_hearth.roasts(); run alone for the roast stills:

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k3_roast.py

  - Its own painted texture, baked here with numpy into textures/k3/ (RK_K3_Roast_Albedo.png - alpha = smoothness, as the
    library's tiles - and RK_K3_Roast_Normal.png, 1024 x 1024 over the whole roast: u along it, v round it): a smooth,
    glossy, evenly browned crust (soft swells, shallow wrinkles, a few caramelised patches; the cracked, flecked crust of
    the first pass read as skin - the user, 12-13: "너무 징그러워 고기답게"), and on the belly the pale side of sheet A07's
    flipped roast (a band of cooked meat with its grain, then cream fat in soft wavy layers).
  - The mesh follows the same height only gently (a few cm): the joint pillows between the six ties, the ends round
    into the spit's collars.
  - Twine: real cord tubes lying on the displaced surface (six ties and two strings along the back), its own colour.
Materials: "RK | roast" and "RK | twine" are made here (not rk_kit slots: asked of the main chat in stills/k3/RESULTS.md);
the spit and its collars are "RK | iron".
"""
import math, os, random, sys

import bpy
import bmesh
import numpy as np
from mathutils import Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rk_k3_common as k3   # noqa: E402
from rk_k3_common import *  # noqa: E402,F401,F403

TEX = os.path.join(HERE, "textures", "k3")
SIZE = 1024
L, R = RoastL, RoastD / 2
CIRC = 2 * math.pi * R
BANDS = [-1.75, -1.05, -.35, .35, 1.05, 1.75]
BELLY = 1.5 * math.pi            # the pale side's centre: straight down (theta = atan2(z, y))
ROAST, TWINE, IRON = 0, 1, 2
# mesh density (12-14 lightening: 64 x 40, ties of 28 points and strings of 45, cords of 6 sides before)
NU, NV, TIE_PTS, STRING_PTS, CORD_SEG = 44, 32, 22, 33, 5
_tex = {}


# ------------------------------------------------------------------ noise (numpy)

def _smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def _value_noise(rng, nu, nv, xs, ss, len_u, len_v):
    """Smooth value noise on a grid nu x nv cells over (len_u, len_v metres), wrapping round v."""
    g = rng.random((nv, nu + 2)).astype(np.float32)
    fu = xs / len_u * nu
    fv = ss / len_v * nv
    iu, iv = np.floor(fu).astype(int), np.floor(fv).astype(int)
    tu, tv = fu - iu, fv - iv
    tu, tv = tu * tu * (3 - 2 * tu), tv * tv * (3 - 2 * tv)
    iu = np.clip(iu, 0, nu)
    a = g[iv % nv, iu]
    b = g[iv % nv, iu + 1]
    c = g[(iv + 1) % nv, iu]
    d = g[(iv + 1) % nv, iu + 1]
    return (a * (1 - tu) + b * tu) * (1 - tv) + (c * (1 - tu) + d * tu) * tv


def _fbm(rng, xs, ss, base_m, octaves=4):
    out = np.zeros_like(xs)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        cell = base_m / (2 ** o)
        nu = max(1, int(round(L / cell)))
        nv = max(1, int(round(CIRC / cell)))
        out += amp * _value_noise(rng, nu, nv, xs, ss, L, CIRC)
        tot += amp
        amp *= .5
    return out / tot


# ------------------------------------------------------------------ the roast's texture

def belly_mask(x, s):
    """1 on the pale side, 0 on the crust; x metres along (-L/2 .. L/2), s metres round (theta * R)."""
    th = s / R
    d = np.abs((th - BELLY + math.pi) % (2 * math.pi) - math.pi) * R     # metres from the belly's centre line
    half = R * np.radians(56 + 6 * np.sin(x * 1.3 + .7))
    return d, half


def make_texture(seed=7):
    """Bake the roast's albedo (+ smoothness in alpha), normal and height (kept for the mesh) at SIZE x SIZE."""
    if _tex:
        return _tex
    rng = np.random.default_rng(seed)
    u = (np.arange(SIZE) + .5) / SIZE
    v = (np.arange(SIZE) + .5) / SIZE
    U, V = np.meshgrid(u, v)                    # rows = v (Blender's pixel rows run bottom-up = v up)
    xs = (U * L).astype(np.float32)             # metres along (0 .. L)
    ss = (V * CIRC).astype(np.float32)          # metres round
    x_c = xs - L / 2
    # an appetising roast (the user, 12-13: "너무 징그러워 고기답게"): no dark crevice network, no flecks. A smooth,
    # glossy, evenly browned crust: soft swells, shallow ridged wrinkles that catch the light, browner where it sat
    # closer to the fire, a few soft caramelised patches.
    swell = _fbm(rng, xs, ss, .55, 3)                              # big soft swells
    r1 = _fbm(rng, xs, ss, .16, 3)
    ridge = 1 - np.abs(r1 * 2 - 1)                                # soft ridged wrinkles
    ridge = _smooth(.55, 1.0, ridge)
    fine = _fbm(rng, xs, ss, .035, 3)                             # the crust's grain
    tone = _fbm(rng, xs, ss, .9, 3)
    patch = _fbm(rng, xs, ss, .3, 3)
    d, half = belly_mask(x_c, ss)
    wob = (_fbm(rng, xs, ss, .25, 2) - .5) * .16
    belly = 1 - _smooth(half - .05, half + .05, d + wob)
    height = .5 * swell + .3 * ridge + .2 * fine
    height = height * (1 - belly) + (.62 + .08 * swell) * belly

    def col(hexs):
        return np.array([int(hexs[i:i + 2], 16) / 255.0 for i in (1, 3, 5)], np.float32)
    low, mid, hi = col("#7A300F"), col("#AE5419"), col("#DA853A")
    t = np.clip(.5 + (swell - .5) * .9 + (tone - .5) * .45 + (ridge - .4) * .22 + (fine - .5) * .1, 0, 1)[..., None]
    crust = low + (mid - low) * _smooth(.0, .5, t)
    crust = crust + (hi - crust) * _smooth(.5, 1.0, t)
    caramel = col("#5E260B")
    crust = crust + (caramel - crust) * (_smooth(.62, .8, patch) * .35)[..., None]
    # the pale side (sheet A07's flipped roast): a band of cooked meat, then cream fat in soft wavy layers
    # R1097 12-17 (the user: "흰색 부분 칠해주고"): the cream fat is now the cut face's rosy meat (was #F1DFC4, #E6BFA3);
    # the game's texture was repainted by rk_k3_roast_cut_side.py.
    cream, blush, meat, meat_d = col("#C27559"), col("#A85E46"), col("#B7765B"), col("#8C4A33")
    into = np.clip(half - (d + wob), 0, None)                      # metres in from the pale side's edge
    phase = into / .13 + .35 * np.sin(x_c * 2.6 + 1.0) + .2 * np.sin(x_c * 6.1) + .5 * (fine - .5)
    line = _smooth(.8, 1.0, np.abs((phase % 1.0) - .5) * 2)
    fat = cream + (blush - cream) * (.25 + .25 * (np.floor(phase) % 2))[..., None]
    fat = fat * (1 - .12 * line[..., None])
    grain = _fbm(rng, xs * .25, ss * 2.5, .05, 2)                  # meat fibres running along the joint
    flesh = meat_d + (meat - meat_d) * np.clip(grain * 1.3 - .1, 0, 1)[..., None]
    band = _smooth(.16, .26, into)[..., None]                      # 0 in the meat band, 1 in the fat
    pale = flesh + (fat - flesh) * band
    rgb = crust * (1 - belly[..., None]) + pale * belly[..., None]
    smooth = (.55 + .12 * ridge + .08 * fine) * (1 - belly) + (.5 - .1 * band[..., 0]) * belly
    # normals from the height (metres: crust relief up to 2.5 cm), tangent = u (along), bitangent = v (round)
    hm = height * .025
    gx = (np.roll(hm, -1, axis=1) - np.roll(hm, 1, axis=1)) / (2 * L / SIZE)
    gx[:, 0] = gx[:, 1]
    gx[:, -1] = gx[:, -2]
    gs = (np.roll(hm, -1, axis=0) - np.roll(hm, 1, axis=0)) / (2 * CIRC / SIZE)
    k = 2.4
    n = np.stack([-gx * k, -gs * k, np.ones_like(gx)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    _tex.update(height=height, albedo=np.concatenate([rgb, smooth[..., None]], axis=-1), normal=n * .5 + .5)
    os.makedirs(TEX, exist_ok=True)
    _save(os.path.join(TEX, "RK_K3_Roast_Albedo.png"), _tex["albedo"], True)
    _save(os.path.join(TEX, "RK_K3_Roast_Normal.png"), np.concatenate([_tex["normal"], np.ones((SIZE, SIZE, 1))], -1),
          False)
    return _tex


def _save(path, rgba, colour):
    name = os.path.basename(path)
    im = bpy.data.images.get(name)
    if im is not None:
        bpy.data.images.remove(im)
    im = bpy.data.images.new(name, SIZE, SIZE, alpha=True, float_buffer=False)
    if not colour:
        im.colorspace_settings.name = "Non-Color"
    px = np.clip(rgba, 0, 1).astype(np.float32)
    if colour:   # the arrays are display (sRGB) colours: the 8-bit sRGB image stores them as given
        pass
    im.pixels.foreach_set(px.ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    return im


def height_at(u, v):
    """The baked height (0 .. 1) at a UV (bilinear, v wrapping)."""
    h = make_texture()["height"]
    fu = min(max(u * SIZE - .5, 0.0), SIZE - 1.001)
    fv = (v * SIZE - .5) % SIZE
    i, j = int(fu), int(fv)
    tu, tv = fu - i, fv - j
    j1 = (j + 1) % SIZE
    a = h[j, i] * (1 - tu) + h[j, i + 1] * tu
    b = h[j1, i] * (1 - tu) + h[j1, i + 1] * tu
    return float(a * (1 - tv) + b * tv)


# ------------------------------------------------------------------ materials

def _image(path, colour):
    im = bpy.data.images.get(os.path.basename(path)) or bpy.data.images.load(path, check_existing=True)
    im.colorspace_settings.name = "sRGB" if colour else "Non-Color"
    return im


def roast_material():
    m = bpy.data.materials.get("RK | roast")
    if m is not None:
        return m
    make_texture()
    m = bpy.data.materials.new("RK | roast")
    m.use_nodes = True
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    a = nt.nodes.new("ShaderNodeTexImage")
    a.image = _image(os.path.join(TEX, "RK_K3_Roast_Albedo.png"), True)
    a.image.alpha_mode = "CHANNEL_PACKED"
    nm_t = nt.nodes.new("ShaderNodeTexImage")
    nm_t.image = _image(os.path.join(TEX, "RK_K3_Roast_Normal.png"), False)
    for t in (a, nm_t):
        nt.links.new(tc.outputs["UV"], t.inputs["Vector"])
    nt.links.new(a.outputs["Color"], p.inputs["Base Color"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(a.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs["Value"], p.inputs["Roughness"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nm_t.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], p.inputs["Normal"])
    p.inputs["Metallic"].default_value = 0.0
    m.diffuse_color = (.35, .12, .04, 1)
    return m


def twine_material():
    m = bpy.data.materials.get("RK | twine")
    if m is None:
        m = bpy.data.materials.new("RK | twine")
        m.use_nodes = True
        p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        p.inputs["Base Color"].default_value = (.62, .46, .26, 1)    # linear: a warm, slightly singed cord
        p.inputs["Roughness"].default_value = .85
        m.diffuse_color = (.62, .46, .26, 1)
    return m


# ------------------------------------------------------------------ the mesh

def profile(x):
    """The joint's radius before the crust (pillowed between the ties, rounding into the ends)."""
    e = min(1.0, (L / 2 - abs(x)) / .6)
    r = R * (.42 + .58 * math.sqrt(max(0.0, 1 - (1 - e) ** 2)))
    d = min(abs(x - b) for b in BANDS)
    return r * (.9 + .1 * math.sin(min(1.0, d / .33) * math.pi / 2))


def surface(x, th, off):
    """The roast's radius at x (metres along, 0 at the middle) and theta round the spit."""
    u, v = (x + L / 2) / L, (th % (2 * math.pi)) / (2 * math.pi)
    p = Vector((x, math.cos(th), math.sin(th)))
    low = noise.noise(p * .9 + off) * .025 + noise.noise(p * 2.2 + off) * .01
    d = abs(((th - BELLY + math.pi) % (2 * math.pi)) - math.pi)
    flat = .05 * max(0.0, 1 - d / math.radians(50))           # the pale side a little flatter (it was cut)
    end = min(1.0, (L / 2 - abs(x)) / .6)
    return profile(x) * (1 + low - flat) + .04 * (height_at(u, v) - .5) * end


def _tube_path(bm, pts, radius, seg, mat, closed):
    """A round cord along pts (Vectors), its section kept upright to the spit's axis."""
    n = len(pts)
    rings = []
    for i, p in enumerate(pts):
        a = pts[(i - 1) % n] if (closed or i > 0) else p
        b = pts[(i + 1) % n] if (closed or i < n - 1) else p
        t = (b - a).normalized()
        out = Vector((0, p.y, p.z))
        out = (out - t * out.dot(t)).normalized() if out.length > 1e-6 else Vector((0, 0, 1))
        side = t.cross(out)
        rings.append([bm.verts.new(p + (out * math.cos(2 * math.pi * k / seg) + side * math.sin(2 * math.pi * k / seg))
                                   * radius) for k in range(seg)])
    last = n if closed else n - 1
    for i in range(last):
        r0, r1 = rings[i], rings[(i + 1) % n]
        for k in range(seg):
            f = bm.faces.new((r0[k], r0[(k + 1) % seg], r1[(k + 1) % seg], r1[k]))
            f.material_index = mat
            f.smooth = True
    return rings


def roast_mesh(name, col, seed=3, nu=NU, nv=NV):
    """One roast on its spit, the pivot at the spit (the origin), pale side down (-z)."""
    make_texture()
    rnd = random.Random(seed)
    off = Vector((rnd.random() * 10, rnd.random() * 10, rnd.random() * 10))
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    xs = [-L / 2 + L * (i / nu) for i in range(nu + 1)]
    grid = []
    for x in xs:
        row = []
        for j in range(nv + 1):                    # the seam: the last column repeats the first (its own UVs)
            th = 2 * math.pi * j / nv
            r = max(.05, surface(x, th % (2 * math.pi), off))
            row.append(bm.verts.new((x, r * math.cos(th), r * math.sin(th))))
        grid.append(row)
    for i in range(nu):
        for j in range(nv):
            vs = (grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])
            f = bm.faces.new(vs)
            f.material_index = ROAST
            f.smooth = True
            for l, (a, b) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                l[uvl].uv = (a / nu, b / nv)
    # the ends: a fan to the spit (hidden behind the collars)
    for i, s in ((0, -1), (nu, 1)):
        c = bm.verts.new((s * L / 2, 0, 0))
        for j in range(nv):
            vs = (grid[i][j + 1], grid[i][j], c) if s < 0 else (grid[i][j], grid[i][j + 1], c)
            f = bm.faces.new(vs)
            f.material_index = ROAST
            f.smooth = True
            for l in f.loops:
                l[uvl].uv = (i / nu, j / nv)
    bmesh.ops.remove_doubles(bm, verts=[v for row in grid for v in (row[0], row[-1])], dist=1e-6)
    # twine: six ties round the pinches, two strings along the back over them
    for b in BANDS:
        pts = []
        for j in range(TIE_PTS):
            th = 2 * math.pi * j / TIE_PTS
            r = surface(b, th, off) + .018
            pts.append(Vector((b, r * math.cos(th), r * math.sin(th))))
        _tube_path(bm, pts, .034, CORD_SEG, TWINE, True)
    for th in (math.radians(62), math.radians(118)):
        pts = []
        for i in range(STRING_PTS):
            x = -2.05 + 4.1 * i / (STRING_PTS - 1)
            r = surface(x, th, off) + .028
            pts.append(Vector((x, r * math.cos(th), r * math.sin(th))))
        _tube_path(bm, pts, .03, CORD_SEG, TWINE, False)
    # every face of the meat and the cords outward (12-14: the grid was wound inward - Unity, drawing fronts only,
    # showed the roast hollow)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # the spit (6.3 m), its square ends and the collars on the joint's ends
    iron_from = len(bm.faces)
    tube(bm, (-(RoastGap + .3) / 2, 0, 0), ((RoastGap + .3) / 2, 0, 0), .1, 12, IRON)
    for s in (-1, 1):
        block(bm, (s * (RoastGap / 2 + .02), 0, 0), (.26, .26, .26), .03, 1, IRON)
        k3.lathe_into(bm, [(.12, -.07), (.62, -.07), (.66, 0), (.62, .07), (.12, .07)], (s * (L / 2 + .02), 0, 0), 24,
                      IRON, True, True, axis="x")
        k3.lathe_into(bm, [(.1, -.12), (.2, -.12), (.2, .12), (.1, .12)], (s * (L / 2 + .2), 0, 0), 12, IRON,
                      True, True, axis="x")
    bm.faces.ensure_lookup_table()
    for f in bm.faces:
        if f.material_index != IRON:
            continue
        f.smooth = True
        n = f.normal
        for l in f.loops:
            p = l.vert.co
            l[uvl].uv = ((p.y, p.z) if abs(n.x) > .8 else (math.atan2(p.z, p.y) * max(.3, math.hypot(p.y, p.z)), p.x))
    # twine UVs: metres along the cord (colour only, kept tidy)
    for f in bm.faces:
        if f.material_index == TWINE:
            for l in f.loops:
                l[uvl].uv = (l.vert.co.x, math.atan2(l.vert.co.z, l.vert.co.y))
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for m in (roast_material(), twine_material(), k.slot("iron")):
        me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    col.objects.link(ob)
    return ob


def stills():
    """The roast alone (as sheet A07's) and swung pale side up, next to the sheet's two cells."""
    col = k3.collection("K3 roast test")
    a = roast_mesh("K3 roast A", col)
    b = a.copy()
    col.objects.link(b)
    b.rotation_euler = (math.pi, 0, 0)
    a.location = (0, 0, 0)
    b.location = (0, 40, 0)
    S, Rf = k3.STILLS, k3.REF
    k3.render(os.path.join(S, "roast.png"), a.location, -25, 15, 9.5, 50, 1100, 600, hide=[b])
    k3.compare(os.path.join(Rf, "roast.png"), os.path.join(S, "roast.png"), os.path.join(S, "roast_compare.png"))
    k3.render(os.path.join(S, "roast_flipped.png"), b.location, -25, 15, 9.5, 50, 1100, 650, hide=[a])
    k3.compare(os.path.join(Rf, "roast_flipped.png"), os.path.join(S, "roast_flipped.png"),
               os.path.join(S, "roast_flipped_compare.png"))
    print("[k3 roast] tris", k.tris([a]))


if __name__ == "__main__":
    k3.fresh()
    stills()
