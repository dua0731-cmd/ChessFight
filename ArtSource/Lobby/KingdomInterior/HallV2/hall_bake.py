"""The hall's light measured with Cycles at the places hall_split.py chose (R1136). Headless:

    blender -b FULL.blend --factory-startup --python hall_bake.py -- SAMPLES.npz OUT_DIR TEXEL_SPP CORNER_SPP GROUP ...
        [same=OLD_SAMPLES.npz,OLD_DIR] [anew=x0,y0,z0,x1,y1,z1 ...]

Every texel of the light map and every carved corner is a tiny triangle just off the surface, turned the way the
surface looks; its three points are three measurements (spread over the texel), so edges of light come out smooth and
no light leaks or black rims come from an image's gutters. hall_finish.py takes the noise out.
GROUP: one of hall_light.py's lights, white and of strength 1, or "still": every light but the lanterns and the rose at
once, in the colours of hall_mix.py. The rose's own light on the floor is live in the game: only what bounces off is
measured of it. Writes OUT_DIR/<group>.npz: tex, cor (light on a white surface; 0 = buried).
same=: after a small change of the model, take over what was measured for the model before it wherever the place and the way
it looks are the same, and measure only the rest and what lies in the boxes anew= (metres) round the change: minutes, not an hour.
More than one same=: the first that has the place.
"""
import os
import sys
import time

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hall_light as H                                              # noqa: E402
import hall_mix as X                                                # noqa: E402

T0 = time.time()
a = sys.argv[sys.argv.index("--") + 1:]
SAME = [x[5:].split(",") for x in a if x.startswith("same=")]
ANEW = [np.array([float(v) for v in x[5:].split(",")]) for x in a if x.startswith("anew=")]
a = [x for x in a if not x.startswith(("same=", "anew="))]
SAMPLES, OUT, SPP, SPP_CORNER, GROUPS = a[0], a[1], int(a[2]), int(a[3]), a[4:]
CHUNK = 1_000_000
STILL = ["vault", "window", "patch", "alcove", "front"]
os.makedirs(OUT, exist_ok=True)
S = np.load(SAMPLES)

sc = bpy.context.scene
H.dress("", False)
extra = bpy.data.collections.new("Extra")
sc.collection.children.link(extra)
H.board(extra)
w = bpy.data.worlds.new("Black")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[1].default_value = 0
sc.world = w
sc.render.engine = "CYCLES"
c = sc.cycles
c.device, c.use_adaptive_sampling = "CPU", False
c.max_bounces, c.diffuse_bounces, c.glossy_bounces, c.transmission_bounces = 5, 4, 1, 0
c.sample_clamp_indirect, c.blur_glossy, c.caustics_reflective = 4.0, 1.0, False
b = sc.render.bake
b.target = "VERTEX_COLORS"
b.use_clear, b.margin = True, 0
white = bpy.data.materials.new("White")
white.use_nodes = True
nt_ = white.node_tree
nt_.nodes.clear()
d_, o_ = nt_.nodes.new("ShaderNodeBsdfDiffuse"), nt_.nodes.new("ShaderNodeOutputMaterial")
d_.inputs[0].default_value = (1, 1, 1, 1)
nt_.links.new(d_.outputs[0], o_.inputs[0])


def cloud(p, n, r, seed):
    """One small triangle a place, facing n, a little off the surface."""
    m = len(p)
    up = np.where(np.abs(n[:, 2:3]) < .9, np.array([[0, 0, 1]], np.float32), np.array([[1, 0, 0]], np.float32))
    t = np.cross(up, n)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    q = np.cross(n, t)
    turn = np.random.default_rng(seed).uniform(0, 2 * np.pi, m).astype(np.float32)
    v = np.empty((m, 3, 3), np.float32)
    for i in range(3):
        g = turn + i * 2 * np.pi / 3
        v[:, i] = p + n * .0035 + (t * np.cos(g)[:, None] + q * np.sin(g)[:, None]) * r[:, None]
    me = bpy.data.meshes.new("Cloud")
    me.vertices.add(m * 3)
    me.vertices.foreach_set("co", v.ravel())
    me.loops.add(m * 3)
    me.loops.foreach_set("vertex_index", np.arange(m * 3, dtype=np.int32))
    me.polygons.add(m)
    me.polygons.foreach_set("loop_start", np.arange(0, m * 3, 3, dtype=np.int32))
    me.update(calc_edges=False)
    me.materials.append(white)
    col = me.color_attributes.new("L", "FLOAT_COLOR", "CORNER")
    me.color_attributes.active_color = col
    o = bpy.data.objects.new("Cloud", me)
    sc.collection.objects.link(o)
    o.visible_diffuse = o.visible_glossy = o.visible_transmission = o.visible_volume_scatter = o.visible_shadow = False
    return o


def measure(pos, nor, rad, spp, what, seed):
    o = cloud(pos, nor, rad, seed)
    for x in bpy.context.selected_objects:
        x.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    c.samples, c.seed = spp, seed % 9973
    bpy.ops.object.bake(type="DIFFUSE", pass_filter=what, target="VERTEX_COLORS")
    me = o.data
    r = np.empty(len(me.loops) * 4, np.float32)
    me.color_attributes["L"].data.foreach_get("color", r)
    r = r.reshape(-1, 3, 4)[..., :3]
    good = (r.max(-1) > 1e-6).sum(1)                                # a point inside another stone sees nothing
    bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.meshes.remove(me)
    return (r.sum(1) / np.maximum(good, 1)[:, None]).astype(np.float16)


tex = S["pos"], S["nor"], S["step"] * .36
cor = S["corner_pos"], S["corner_nor"], np.full(len(S["corner_pos"]), .002, np.float32)
print("READY %.1f s, %d texels, %d corners" % (time.time() - T0, len(tex[0]), len(cor[0])), flush=True)


def known(p, n, p_old, n_old):
    """Which old measurement is this place's: -1 for none."""
    def key(p, n):
        k = np.concatenate([np.round(p * 10000), np.round(n * 200)], 1).astype(np.int64)
        h = np.zeros(len(k), np.uint64)
        for i in range(6):                                         # a mixing of the six numbers; clashes: 1 in 10^6 runs
            h = (h ^ k[:, i].astype(np.uint64)) * np.uint64(0x9E3779B97F4A7C15)
            h ^= h >> np.uint64(29)
        return h
    a_, b_ = key(p, n), key(p_old, n_old)
    order = np.argsort(b_, kind="stable")
    at = np.minimum(np.searchsorted(b_[order], a_), len(b_) - 1)
    was = np.where(b_[order][at] == a_, order[at], -1)
    for box in ANEW:
        was[((p > box[:3]) & (p < box[3:])).all(1)] = -1
    return was


was, whose = {}, {}
for i, (old, _) in enumerate(SAME):
    O = np.load(old)
    for k, (p, n, _), pre in (("tex", tex, ""), ("cor", cor, "corner_")):
        if k not in was:
            was[k], whose[k] = np.full(len(p), -1), np.full(len(p), -1)
        w = known(p, n, O[pre + "pos"], O[pre + "nor"])
        new = (was[k] < 0) & (w >= 0)
        was[k][new], whose[k][new] = w[new], i
        print("%6.1f s  %s: %d of %d places as in %s" % (time.time() - T0, k, new.sum(), len(w), old), flush=True)
for g in GROUPS:
    t = time.time()
    lamps = H.lights(None, only=STILL if g == "still" else [g])
    if g == "still":
        for x in lamps:                                            # each in its colour and strength
            col = X.weight(x["group"])
            if x.type == "LIGHT":
                x.data.color = col / col.max()
                x.data.energy *= col.max()
            else:
                e = next(n for n in x.data.materials[0].node_tree.nodes if n.type == "EMISSION")
                e.inputs["Color"].default_value = (*(col / col.max()), 1)
                e.inputs["Strength"].default_value *= col.max()
    what = {"INDIRECT"} if g == "rose" else {"DIRECT", "INDIRECT"}
    got = {}
    for name, (p, n, r), spp in (("cor", cor, SPP_CORNER), ("tex", tex, SPP)):
        if spp <= 0:
            continue
        rows = []
        if name in was:
            todo = np.nonzero(was[name] < 0)[0]
            p, n, r = p[todo], n[todo], r[todo]
        for i in range(0, len(p), CHUNK):
            rows.append(measure(p[i:i + CHUNK], n[i:i + CHUNK], r[i:i + CHUNK], spp, what, i + 7))
            print("%6.1f s  %s %s %d..%d  mean %s" % (time.time() - T0, g, name, i, i + len(rows[-1]), rows[-1].astype(np.float32).mean(0).round(4)), flush=True)
        got[name] = np.concatenate(rows) if rows else np.zeros((0, 3), np.float16)
        if name in was:
            all_ = np.zeros((len(was[name]), 3), np.float16)
            for i, (_, old) in enumerate(SAME):
                m = whose[name] == i
                all_[m] = np.load(os.path.join(old, g + ".npz"))[name][was[name][m]]
            all_[todo] = got[name]
            got[name] = all_
    np.savez(os.path.join(OUT, g + ".npz"), **got)
    for x in lamps:
        bpy.data.objects.remove(x, do_unlink=True)
    print("%6.1f s  %s took %.0f s" % (time.time() - T0, g, time.time() - t), flush=True)
print("DONE %.1f s" % (time.time() - T0))
