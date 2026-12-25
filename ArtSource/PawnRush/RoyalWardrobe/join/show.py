"""Pieces in one scene, drawn by Blender's Cycles in a light like the hall's: a picture to judge by before anything goes to Unity."""

import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector


def _image(name, a, srgb):
    im = bpy.data.images.new(name, a.shape[1], a.shape[0], alpha=False)
    im.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    px = np.ones((a.shape[0], a.shape[1], 4), np.float32)
    px[..., :3] = a[::-1].astype(np.float32) / 255
    im.pixels.foreach_set(px.ravel())
    im.pack()
    return im


def one_sided(nt, shader):
    """a face seen from behind is not drawn, as in the game (Docs/Environment/PITFALLS.md 213); light and shadow take it as it is"""
    face, ray, both, clear, mix = (nt.nodes.new("ShaderNode" + n) for n in ("NewGeometry", "LightPath", "Math", "BsdfTransparent", "MixShader"))
    both.operation = "MULTIPLY"
    nt.links.new(face.outputs["Backfacing"], both.inputs[0])
    nt.links.new(ray.outputs["Is Camera Ray"], both.inputs[1])
    nt.links.new(both.outputs[0], mix.inputs[0])
    nt.links.new(shader.outputs[0], mix.inputs[1])
    nt.links.new(clear.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["Material Output"].inputs["Surface"])


class Show:
    def __init__(self):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        self.S = bpy.context.scene
        self.mats, self.n = {}, 0

    def material(self, base, normal=None, rough=0.6, spec=0.22, key=None, tint=(1, 1, 1), glow=0.0):
        """base: bytes picture (a fourth channel: how polished) or a colour (linear); tint: what it is multiplied with; glow: how much it shines by itself"""
        k = key or (id(base) if isinstance(base, np.ndarray) else tuple(base), id(normal), rough, spec, tuple(tint))
        if k in self.mats:
            return self.mats[k]
        m = bpy.data.materials.new("m%d" % len(self.mats))
        m.use_nodes = True
        nt = m.node_tree
        b = nt.nodes["Principled BSDF"]
        b.inputs["Roughness"].default_value, b.inputs["Specular IOR Level"].default_value = rough, spec
        if isinstance(base, np.ndarray) and base.ndim == 3:
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = _image("c%d" % len(self.mats), base[..., :3], True)
            c = nt.nodes.new("ShaderNodeVectorMath")
            c.operation = "MULTIPLY"
            c.inputs[1].default_value = tint
            nt.links.new(t.outputs[0], c.inputs[0])
            nt.links.new(c.outputs[0], b.inputs["Base Color"])
            if glow:
                nt.links.new(c.outputs[0], b.inputs["Emission Color"])
                seen, k2 = nt.nodes.new("ShaderNodeLightPath"), nt.nodes.new("ShaderNodeMath")  # it is seen, but lights nothing round it, as in the game
                k2.operation, k2.inputs[1].default_value = "MULTIPLY", glow
                nt.links.new(seen.outputs["Is Camera Ray"], k2.inputs[0])
                nt.links.new(k2.outputs[0], b.inputs["Emission Strength"])
            if base.shape[2] == 4:
                r = nt.nodes.new("ShaderNodeTexImage")
                r.image = _image("r%d" % len(self.mats), np.repeat(255 - base[..., 3:], 3, 2), False)
                nt.links.new(r.outputs[0], b.inputs["Roughness"])
        else:
            b.inputs["Base Color"].default_value = (*base, 1)
        if normal is not None:
            t, k2 = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeNormalMap")
            t.image = _image("n%d" % len(self.mats), normal, False)
            nt.links.new(t.outputs[0], k2.inputs["Color"])
            nt.links.new(k2.outputs[0], b.inputs["Normal"])
        one_sided(nt, b)
        self.mats[k] = m
        return m

    def mesh(self, soup, mat):
        """soup in the pieces' frame (x right, y up, z toward the viewer); a mesh to be put in many places (put)"""
        turn = lambda v: np.stack([v[..., 0], -v[..., 2], v[..., 1]], -1)  # noqa: E731
        P = turn(soup.P).reshape(-1, 3)
        n = len(soup)
        me = bpy.data.meshes.new("p%d" % self.n)
        self.n += 1
        me.vertices.add(3 * n)
        me.vertices.foreach_set("co", P.astype(np.float32).ravel())
        me.loops.add(3 * n)
        me.loops.foreach_set("vertex_index", np.arange(3 * n, dtype=np.int32))
        me.polygons.add(n)
        me.polygons.foreach_set("loop_start", np.arange(0, 3 * n, 3, dtype=np.int32))
        me.polygons.foreach_set("use_smooth", np.ones(n, bool))
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", soup.UV.astype(np.float32).ravel())
        me.materials.append(mat)
        me.update(calc_edges=True)
        N = turn(soup.N).reshape(-1, 3)
        N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        me.normals_split_custom_set(N.astype(np.float32))
        return me

    def add(self, soup, mat):
        return self.put(self.mesh(soup, mat))

    def put(self, me, at=(0, 0, 0), yaw=0.0, flip=False):
        """at: in the pieces' frame; yaw: degrees about y, the way x turns to -z; flip: left for right first"""
        o = bpy.data.objects.new(me.name, me)
        o.location = (at[0], -at[2], at[1])
        o.rotation_euler = (0, 0, math.radians(yaw))
        if flip:
            o.scale = (-1, 1, 1)
        self.S.collection.objects.link(o)
        return o

    def hang(self, me, turn, at):
        """turn (3 x 3), at: in the pieces' frame"""
        q = np.array([[1.0, 0, 0], [0, 0, -1], [0, 1, 0]])
        m = np.eye(4)
        m[:3, :3], m[:3, 3] = q @ turn @ q.T, q @ at
        o = bpy.data.objects.new(me.name, me)
        o.matrix_world = Matrix(m.tolist())
        self.S.collection.objects.link(o)
        return o

    def lights(self, sky=0.8, sun=1.7, fill=1.0, skyc=(0.93, 0.95, 1), sundir=(48, -32)):
        w = bpy.data.worlds.new("w")
        self.S.world = w
        w.use_nodes = True
        w.node_tree.nodes["Background"].inputs[0].default_value = (*skyc, 1)
        w.node_tree.nodes["Background"].inputs[1].default_value = sky
        nt = w.node_tree  # what the camera sees where there is nothing is a colour of its own (holes)
        ray, self.beyond, mix = (nt.nodes.new("ShaderNode" + n) for n in ("LightPath", "Background", "MixShader"))
        self.beyond.inputs[0].default_value, self.beyond.inputs[1].default_value = (*skyc, 1), sky
        nt.links.new(ray.outputs["Is Camera Ray"], mix.inputs[0])
        nt.links.new(nt.nodes["Background"].outputs[0], mix.inputs[1])
        nt.links.new(self.beyond.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], nt.nodes["World Output"].inputs["Surface"])
        s = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        s.data.energy, s.data.angle, s.data.color = sun, math.radians(12), (1, 0.96, 0.9)
        s.rotation_euler = (math.radians(sundir[0]), 0, math.radians(sundir[1]))
        self.S.collection.objects.link(s)
        f = bpy.data.objects.new("fill", bpy.data.lights.new("fill", "SUN"))  # as the game's sky light: it reaches into the niches
        f.data.energy, f.data.color, f.data.use_shadow = fill, (1, 0.97, 0.93), False
        f.rotation_euler = (math.radians(74), 0, math.radians(14))
        self.S.collection.objects.link(f)

    def floor(self, y=0.0, colour=(0.72, 0.68, 0.62), r=200):
        me = bpy.data.meshes.new("floor")
        me.from_pydata([(-r, -r, y), (r, -r, y), (r, r, y), (-r, r, y)], [], [(0, 1, 2, 3)])
        me.materials.append(self.material(colour, rough=1.0, spec=0.1))
        self.S.collection.objects.link(bpy.data.objects.new("floor", me))

    def holes(self, path, eye, to, fov=30, size=(960, 540)):
        """how many thousandths of the picture show nothing at all, where the game would show its sky; path: that picture, with those places in magenta"""
        colour, strength = (i.default_value for i in self.beyond.inputs[:2])
        colour = tuple(colour)
        self.beyond.inputs[0].default_value, self.beyond.inputs[1].default_value = (1, 0, 1, 1), 1
        self.shoot(path, eye, to, fov=fov, size=size, spp=2)
        self.beyond.inputs[0].default_value, self.beyond.inputs[1].default_value = colour, strength
        im = bpy.data.images.load(os.path.abspath(path))
        px = np.empty(4 * im.size[0] * im.size[1], np.float32)
        im.pixels.foreach_get(px)
        bpy.data.images.remove(im)
        px = px.reshape(-1, 4)
        return 1000 * float(np.mean((px[:, 0] > 0.8) & (px[:, 1] < 0.35) & (px[:, 2] > 0.8)))

    def shoot(self, path, eye, to, fov=30, size=(1200, 900), spp=48, ortho=None):
        """eye, to: in the pieces' frame"""
        t = lambda v: Vector((v[0], -v[2], v[1]))  # noqa: E731
        eye, to = t(eye), t(to)
        cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
        cam.location = eye
        cam.rotation_euler = (to - eye).to_track_quat("-Z", "Y").to_euler()
        cam.data.clip_end = 1000
        if ortho:
            cam.data.type, cam.data.ortho_scale = "ORTHO", ortho
        else:
            cam.data.angle = math.radians(fov)
        S = self.S
        S.collection.objects.link(cam)
        S.camera = cam
        S.render.engine = "CYCLES"
        S.cycles.device, S.cycles.samples, S.cycles.use_denoising = "CPU", spp, spp > 2
        S.cycles.transparent_max_bounces = 64  # as many faces seen from behind may stand one before the other
        S.view_settings.view_transform = "Standard"
        S.render.resolution_x, S.render.resolution_y = size
        S.render.image_settings.file_format = "PNG" if path.endswith(".png") else "JPEG"
        S.render.filepath = os.path.abspath(path)
        bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(cam)
