"""Pictures of the room outside Unity, to judge by before anything goes there: exactly the soups that unity.py exports, with the same pictures on them, where the
grey box has theirs; the grey box itself for what has no model yet.

    python look.py VIEW[,VIEW...] [draft] [holes] [bare]        <work>/game/look/<view>.jpg

A face seen from behind is not drawn, as in the game: a hole in a wall shows here, too. holes: the places that show nothing at all in magenta. bare: without the
grey box. The light is Blender's own guess at the concept's: the game's light is judged in the game.
"""

import math
import os
import sys
import time

import atlas as A
import bpy
import hall as H
import numpy as np
import place as P
import tiles
import tone as C
from grey import Grey
from mathutils import Matrix, Vector
from where import out

VIEWS = {  # eye, what it looks at, how wide (degrees); x east, y up, z = - north
    "w1": ((0, 5.2, -0.8), (0, 8.2, -30), 98),  # the concept's six cameras, near enough
    "w2": ((0, 12.6, -10.5), (0, 8.4, -40), 70),
    "w3": ((10.4, 20.6, -80.5), (-3.2, 4.2, -105), 74),
    "w4": ((0, 11.0, -121), (0, 10.0, -150), 72),
    "wall": ((8.0, 11.5, -45), (-15, 11.0, -45), 72),
    "bay": ((-3.0, 10.4, -39.5), (-15, 9.6, -42.5), 74),
    "wall2": ((6.0, 11.5, -100), (-15, 11.0, -100), 72),
    "along": ((-7.5, 11.2, -24), (-5.0, 10.5, -60), 62),
    "ceiling": ((0, 9.0, -30), (0, 27.0, -52), 72),
    "chamber": ((3, 13, -128), (-24, 12, -150), 72),
    "gate": ((0, 17.5, -160), (0, 18.5, -187), 72),
}
FINISH = dict(  # roughness, specular, metal, how strong the relief is
    walnut=(0.38, 0.45, 0, 1), ink=(0.42, 0.40, 0, 1), crimson=(0.95, 0.1, 0, 1), claret=(0.95, 0.1, 0, 1), marble_cream=(0.2, 0.5, 0, 0), plaster=(0.85, 0.2, 0, 1), floor=(0.16, 0.5, 0, 0)
)
PLAIN = dict(brass=((0.70, 0.386, 0.065), 0.26, 1.0, 0), night=((0.012, 0.016, 0.045), 0.12, 0.0, 0), glow=((1.0, 0.62, 0.26), 0.5, 0.0, 6.0), flame=((1.0, 0.70, 0.34), 0.5, 0.0, 9.0), dark=((0.01, 0.01, 0.012), 0.8, 0.0, 0), shade=((0.88, 0.84, 0.76), 0.25, 0.0, 0))
GREY = ((0.50, 0.485, 0.455), (0.155, 0.145, 0.135), (0.10, 0.62, 0.16))


def image(name, a, srgb):
    im = bpy.data.images.new(name, a.shape[1], a.shape[0], alpha=False)
    im.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    px = np.ones((a.shape[0], a.shape[1], 4), np.float32)
    px[..., :3] = a[::-1, :, :3].astype(np.float32) / 255
    im.pixels.foreach_set(px.ravel())
    im.pack()
    return im


class Room:
    def __init__(self):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        self.S, self.mats, self.n, self.lamps = bpy.context.scene, {}, 0, []

    def material(self, name):
        """a material by the name it has in the models"""
        if name in self.mats:
            return self.mats[name]
        m = self.mats[name] = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        b = nt.nodes["Principled BSDF"]
        link, new = nt.links.new, lambda k: nt.nodes.new("ShaderNode" + k)

        def picture(key, a, srgb):
            t = new("TexImage")
            t.image = image(name + key, a, srgb)
            return t.outputs[0]

        normal = None
        if name in PLAIN or name.startswith("grey"):
            colour, rough, metal, glow = PLAIN.get(name) or (GREY[int(name[4:])], 0.9, 0.0, 0)
            b.inputs["Base Color"].default_value = (*colour, 1)
            b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = rough, metal
            if glow:
                b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (*colour, 1), glow
        elif name in A.GROUPS or name in ("far", "robe"):
            base, normal, metal, _ = A.book(name)
            link(picture("c", base, True), b.inputs["Base Color"])
            both = np.dstack([metal[..., 0], 255 - metal[..., 3], metal[..., 0] * 0])
            k = new("SeparateColor")
            link(picture("m", both, False), k.inputs[0])
            link(k.outputs[0], b.inputs["Metallic"])
            link(k.outputs[1], b.inputs["Roughness"])
            dull = new("Math")  # cloth has next to no skin that shines: the rougher, the less
            dull.operation, dull.inputs[1].default_value, dull.inputs[2].default_value = "MULTIPLY_ADD", -0.5, 0.55
            link(k.outputs[1], dull.inputs[0])
            link(dull.outputs[0], b.inputs["Specular IOR Level"])
            normal, deep = None if name == "far" else normal, 1.0
        else:
            rough, spec, metal, deep = FINISH[name]
            base, normal = tiles.load(name)
            link(picture("c", base, True), b.inputs["Base Color"])
            b.inputs["Roughness"].default_value, b.inputs["Specular IOR Level"].default_value = rough, spec
        if normal is not None:
            k = new("NormalMap")
            k.inputs["Strength"].default_value = deep
            link(picture("n", normal, False), k.inputs["Color"])
            link(k.outputs[0], b.inputs["Normal"])
        face, ray, both, clear, mix = (new(k) for k in ("NewGeometry", "LightPath", "Math", "BsdfTransparent", "MixShader"))
        both.operation = "MULTIPLY"
        link(face.outputs["Backfacing"], both.inputs[0])
        link(ray.outputs["Is Camera Ray"], both.inputs[1])
        link(both.outputs[0], mix.inputs[0])
        link(b.outputs[0], mix.inputs[1])
        link(clear.outputs[0], mix.inputs[2])
        link(mix.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
        return m

    def mesh(self, parts):
        """[(material, soup)] -> one mesh to be put in many places"""
        turn = lambda v: np.stack([v[..., 0], -v[..., 2], v[..., 1]], -1)  # noqa: E731
        q, N, UV = (np.concatenate([getattr(s, k) for _, s in parts]) for k in ("P", "N", "UV"))
        n = len(q)
        me = bpy.data.meshes.new("p%d" % self.n)
        self.n += 1
        me.vertices.add(3 * n)
        me.vertices.foreach_set("co", turn(q).astype(np.float32).ravel())
        me.loops.add(3 * n)
        me.loops.foreach_set("vertex_index", np.arange(3 * n, dtype=np.int32))
        me.polygons.add(n)
        me.polygons.foreach_set("loop_start", np.arange(0, 3 * n, 3, dtype=np.int32))
        me.polygons.foreach_set("material_index", np.concatenate([np.full(len(s), i, np.int32) for i, (_, s) in enumerate(parts)]))
        me.polygons.foreach_set("use_smooth", np.ones(n, bool))
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", UV.astype(np.float32).ravel())
        for m, _ in parts:
            me.materials.append(self.material(m))
        me.update(calc_edges=True)
        N = turn(N).reshape(-1, 3)
        me.normals_split_custom_set((N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)).astype(np.float32))
        return me

    def hang(self, me, turn=np.eye(3), at=(0, 0, 0)):
        q = np.array([[1.0, 0, 0], [0, 0, -1], [0, 1, 0]])
        m = np.eye(4)
        m[:3, :3], m[:3, 3] = q @ turn @ q.T, q @ np.asarray(at, float)
        o = bpy.data.objects.new(me.name, me)
        o.matrix_world = Matrix(m.tolist())
        self.S.collection.objects.link(o)
        return o

    def lamp(self, kind, at, watts, size, colour, to=None):
        d = bpy.data.lights.new("l", kind)
        d.energy, d.color = watts, colour
        if kind == "AREA":
            d.shape, d.size = "DISK", size
        elif kind == "POINT":
            d.shadow_soft_size = size
        o = bpy.data.objects.new("l", d)
        o.location = (at[0], -at[2], at[1])
        if to is not None:
            o.rotation_euler = (Vector((to[0], -to[2], to[1])) - o.location).to_track_quat("-Z", "Y").to_euler()
        self.S.collection.objects.link(o)

    def world(self, colour, strength):
        w = bpy.data.worlds.new("w")
        self.S.world = w
        w.use_nodes = True
        w.node_tree.nodes["Background"].inputs[0].default_value = (*colour, 1)
        w.node_tree.nodes["Background"].inputs[1].default_value = strength

    def shoot(self, path, eye, to, fov, size, spp, exposure=0.0, view="AgX", look="AgX - Medium High Contrast", near=0.05):
        t = lambda v: Vector((v[0], -v[2], v[1]))  # noqa: E731
        S = self.S
        cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
        cam.location = t(eye)
        cam.rotation_euler = (t(to) - t(eye)).to_track_quat("-Z", "Y").to_euler()
        cam.data.clip_start, cam.data.clip_end, cam.data.angle = near, 1000, math.radians(fov)
        S.collection.objects.link(cam)
        S.camera, S.render.engine = cam, "CYCLES"
        c = S.cycles
        c.device, c.samples, c.use_denoising, c.transparent_max_bounces = "CPU", spp, spp > 2, 48
        c.max_bounces, c.diffuse_bounces, c.glossy_bounces, c.sample_clamp_indirect = 5, 3, 3, 5
        S.view_settings.view_transform, S.view_settings.exposure = view, exposure
        if look:
            S.view_settings.look = look
        S.render.resolution_x, S.render.resolution_y = size
        S.render.image_settings.file_format, S.render.image_settings.quality = "JPEG", 93
        S.render.filepath = os.path.abspath(path)
        bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(cam)


WARM = (1.0, 0.80, 0.56)


def build(eye, near=30.0, keep=None, grey=True, books=(H,), rows=None):
    """the placed models: the near copies round the eye, the far ones beyond; keep(model, at): which to draw"""
    g, room, meshes, lacking, n = Grey(), Room(), {}, {}, [0, 0]
    rows = rows if rows is not None else [(name, H, P.turned(yaw, flip), at) for name, at, yaw, flip in P.hall(g)]
    for name, book, turn, at in rows:
        if keep and not keep(name, at):
            continue
        which = "near" if np.linalg.norm(np.asarray(at) - eye) < near or name in ("floor", "skin", "roof") or name.startswith("cove") else "far"
        if (name, which) not in meshes:
            parts = book.made(name, which) if name in book.MODELS else []
            meshes[name, which] = (room.mesh(parts), sum(len(s) for _, s in parts)) if parts else None
        have = meshes[name, which]
        if not have:
            lacking[name] = lacking.get(name, 0) + 1
            continue
        room.hang(have[0], turn, at)
        n[0] += have[1]
        n[1] += 1
        if which == "near" and name in H.LAMPS:
            room.lamps += [(turn @ np.array(p[:3]) + at, turn @ np.array([0, -1.0, -0.35]), p[3]) for p in H.LAMPS[name]]
    print("%d models placed, %d triangles" % (n[1], n[0]))
    if lacking:
        print("no model:", ", ".join("%s x%d" % kv for kv in sorted(lacking.items())))
    if grey:
        for k, s in grey_left(g, lacking).items():
            room.hang(room.mesh([("grey%d" % k, s)]))
    return room


def grey_left(g, lacking):
    """what of the grey box no model stands for"""
    gone = {i for i, o in enumerate(g.objects) if o["path"].startswith("RW hall") and "maid" not in o["name"]}
    gone |= {i for i, o in enumerate(g.objects) if P.re.fullmatch("(%s)( \\d+)?" % P.SHELL, o["name"])}
    have = {}
    for i, o in enumerate(g.objects):
        if o["mesh"] < 0 or not o["shown"] or i in gone or "perfume mist" in o["name"]:
            continue
        s, kind = g.soup(lambda q, o=o: q is o)
        for k in np.unique(kind):
            have.setdefault(int(k), []).append(s.pick(kind == k))
    return {k: H.joined(v) for k, v in have.items()}


def light(room, power=1.0):
    room.world((0.70, 0.66, 0.85), 0.16)
    for k in range(18):  # the chandeliers
        z = 13.34 + 9.314 * k
        for x in (-9.0, 9.0) if z > 121 else (0.0,):
            room.lamp("POINT", (x, 25.4, -z), 3000 * power, 1.3, WARM)
    for z in range(12, 186, 16):  # a soft light from the ceiling
        room.lamp("AREA", (0, 24.0, -z), 1000 * power, 16, (1.0, 0.86, 0.72), (0, 0, -z))
    for at, way, long in room.lamps:  # the picture lamps close by
        d = bpy.data.lights.new("l", "AREA")
        d.energy, d.color, d.shape, d.size, d.size_y = 42 * long * power, (1.0, 0.66, 0.34), "RECTANGLE", long, 0.12
        o = bpy.data.objects.new("l", d)
        o.location = (at[0], -at[2], at[1] - 0.06)
        o.rotation_euler = Vector((way[0], -way[2], way[1])).to_track_quat("-Z", "X").to_euler()
        room.S.collection.objects.link(o)


def main(args):
    views, draft = args[0].split(","), "draft" in args
    for v in views:
        t = time.time()
        eye, to, fov = VIEWS[v]
        room = build(np.array(eye), grey="bare" not in args)
        light(room)
        size, spp = ((960, 540), 14) if draft else ((1600, 900), 40)
        room.shoot(out("look/" + v + ".jpg"), eye, to, fov, size, spp, exposure=0.55)
        print("%s: %.0f s" % (v, time.time() - t), flush=True)
    print("pieces not made yet:", *sorted(H.lacking))


if __name__ == "__main__":
    main(sys.argv[1:])
