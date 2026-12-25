"""Which faces of the hall show, by pictures of the faces' numbers (R1136). Used by hall_split.py; on its own it lists the faces that
show their backs (the game looks through those):

    blender -b FULL.blend --factory-startup --python hall_seen.py
    blender -b FULL.blend --factory-startup --python hall_seen.py -- READY.blend     what the split left out and should not have
"""
import math
import os
import sys
import tempfile
import time

import bpy
import numpy as np


class Pictures:
    """All faces as one mesh; every picture is taken with Cycles, one ray a pixel, and read back as numbers."""

    def __init__(self, points, polygons, cull=True):
        self.old = bpy.context.window.scene if bpy.context.window else bpy.context.scene
        self.scene = sc = bpy.data.scenes.new("Seen")
        me = bpy.data.meshes.new("Seen")
        me.from_pydata([tuple(p) for p in points], [], polygons)
        a = me.attributes.new("fid", "FLOAT", "FACE")
        a.data.foreach_set("value", np.arange(1, len(polygons) + 1, dtype=np.float32))
        me.update()
        self.count = len(polygons)
        self.ob = o = bpy.data.objects.new("Seen", me)
        sc.collection.objects.link(o)
        mat = bpy.data.materials.new("Seen")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        n = nt.nodes.new
        em, out, at, geo = n("ShaderNodeEmission"), n("ShaderNodeOutputMaterial"), n("ShaderNodeAttribute"), n("ShaderNodeNewGeometry")
        at.attribute_name = "fid"
        mix = n("ShaderNodeCombineXYZ")
        nt.links.new(at.outputs["Fac"], mix.inputs[0])
        nt.links.new(geo.outputs["Backfacing"], mix.inputs[1])
        nt.links.new(n("ShaderNodeLightPath").outputs["Ray Length"], mix.inputs[2])
        nt.links.new(mix.outputs[0], em.inputs["Color"])
        nt.links.new(em.outputs[0], out.inputs[0])
        me.materials.append(mat)
        if cull:
            self._cull(o)
        self.cam = bpy.data.cameras.new("Seen")
        self.eye = bpy.data.objects.new("Seen Eye", self.cam)
        sc.collection.objects.link(self.eye)
        sc.camera = self.eye
        sc.render.engine = "CYCLES"
        c = sc.cycles
        c.samples, c.use_denoising, c.use_adaptive_sampling, c.max_bounces = 1, False, False, 0
        c.pixel_filter_type, c.filter_width = "BOX", .01
        sc.render.use_persistent_data = False
        sc.view_settings.view_transform = "Raw"
        sc.render.image_settings.file_format = "OPEN_EXR"
        sc.render.image_settings.color_depth = "32"
        sc.render.image_settings.color_mode = "RGB"
        self.file = os.path.join(tempfile.gettempdir(), "hall_seen_%d.exr" % os.getpid())

    def _cull(self, o):
        ng = bpy.data.node_groups.new("Seen Cull", "GeometryNodeTree")
        ng.interface.new_socket("Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
        ng.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
        g = ng.nodes.new
        gi, go, gp, gn, self.at = g("NodeGroupInput"), g("NodeGroupOutput"), g("GeometryNodeInputPosition"), g("GeometryNodeInputNormal"), g("FunctionNodeInputVector")
        sub, dot, less, cut = g("ShaderNodeVectorMath"), g("ShaderNodeVectorMath"), g("FunctionNodeCompare"), g("GeometryNodeDeleteGeometry")
        sub.operation, dot.operation, less.operation, cut.domain = "SUBTRACT", "DOT_PRODUCT", "LESS_THAN", "FACE"
        for a, b in ((self.at.outputs[0], sub.inputs[0]), (gp.outputs[0], sub.inputs[1]), (sub.outputs[0], dot.inputs[0]), (gn.outputs[0], dot.inputs[1]),
                     (dot.outputs["Value"], less.inputs[0]), (gi.outputs[0], cut.inputs["Geometry"]), (less.outputs[0], cut.inputs["Selection"]), (cut.outputs[0], go.inputs[0])):
            ng.links.new(a, b)
        less.inputs[1].default_value = 0
        m = o.modifiers.new("Cull", "NODES")
        m.node_group = ng

    def take(self, eye, size, rotation=None, fov=None):
        """The numbers (1 = face 0; 0 = nothing) and which of them show their backs; self.far: how far off. No rotation:
        the whole round."""
        self.eye.location = eye
        if hasattr(self, "at"):
            self.at.vector = eye
        c, sc = self.cam, self.scene
        if rotation is None:
            c.type, c.panorama_type = "PANO", "EQUIRECTANGULAR"
            self.eye.rotation_euler = (math.pi / 2, 0, 0)
        else:
            c.type, c.sensor_fit, c.angle_y = "PERSP", "VERTICAL", fov
            self.eye.rotation_euler = rotation
        sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = size[0], size[1], 100
        sc.render.filepath = self.file
        bpy.ops.render.render(write_still=True, scene=sc.name)
        im = bpy.data.images.load(self.file)
        im.colorspace_settings.is_data = True
        a = np.empty(size[0] * size[1] * im.channels, np.float32)
        im.pixels.foreach_get(a)
        a = a.reshape(size[1], size[0], -1)
        bpy.data.images.remove(im)
        self.far = a[..., 2]
        return np.rint(a[..., 0]).astype(np.int64), a[..., 1] > .5

    def seen(self, eyes, size=(2048, 1024), rotation=None, fov=None):
        got = np.zeros(self.count + 1, np.int64)
        for e in eyes:
            f, _ = self.take(tuple(float(v) for v in e), size, rotation, fov)
            got += np.bincount(f.ravel(), minlength=self.count + 1)
        return got[1:]

    def close(self):
        bpy.data.objects.remove(self.ob)
        bpy.data.objects.remove(self.eye)
        bpy.data.scenes.remove(self.scene)
        if os.path.exists(self.file):
            os.remove(self.file)


def hall(objs=None):
    """Every mesh of the open file as one list, in hall_split.py's order: points, polygons, object of each face, names."""
    objs = objs or sorted((o for o in bpy.data.objects if o.type == "MESH" and "cls" in o.data.attributes), key=lambda o: o.name)
    points, polys, owner = [], [], []
    for i, o in enumerate(objs):
        me = o.data
        a = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", a)
        a = a.reshape(-1, 3)
        m = np.array(o.matrix_world)
        k = sum(len(p) for p in points)
        points.append(a @ m[:3, :3].T + m[:3, 3])
        polys += [tuple(v + k for v in p.vertices) for p in me.polygons]
        owner += [i] * len(me.polygons)
    return np.concatenate(points), polys, np.array(owner), [o.name for o in objs]


def holes(ready):
    """The same pictures of all faces and of the ones the game gets: where the second looks further, something is missing."""
    P, F, own, names = hall()
    with bpy.data.libraries.load(ready) as (src, dst):
        dst.objects = src.objects
    got = [o for o in dst.objects if o and o.type == "MESH"]
    for o in got:
        bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    Q, E, own2, names2 = hall(sorted(got, key=lambda o: o.name))
    r = np.random.default_rng(23)
    places = [((-.28, -12.5, 1.72), (1920, 1080)), ((.47, -13.1, 1.8), (1920, 1080))]
    places += [((a, b, c), None) for a, b, c in ((-.28, -12.5, 1.72), (.47, -13.1, 1.8), (3, -9.5, 2.6), (6, -8.5, 3.1), (4, -4, 3), (.8, -11, 2.2), (0, -16, 2), (-.28, -12.5, -1.72))]
    places += [((r.uniform(-6, 6), r.uniform(-16, -3), r.uniform(1, 4)), None) for _ in range(4)]
    a, b = Pictures(P, F), Pictures(Q, E)
    lost, all_px, bad = {}, 0, 0
    for e, size in places:
        k = (e, size, (math.radians(92.5), 0, 0), math.radians(36)) if size else (e, (2048, 1024))
        f, _ = a.take(*k)
        d = a.far.copy()
        g, _ = b.take(*k)
        gap = (f > 0) & ((g == 0) | (b.far > d + .03 + .004 * d))
        all_px += f.size
        bad += gap.sum()
        print("AT %s %s  %d pixels look through" % (tuple(round(v, 1) for v in e), "lobby view" if size else "all round", gap.sum()))
        n, c = np.unique(f[gap], return_counts=True)
        for q, w in zip(n.tolist(), c.tolist()):
            lost[q] = lost.get(q, 0) + w
    print("HOLES %d of %d pixels, %d faces" % (bad, all_px, len(lost)))
    for q in sorted(lost, key=lost.get, reverse=True)[:16]:
        p = P[list(F[q - 1])]
        print("  %6d px  %-20s at %s" % (lost[q], names[own[q - 1]], p.mean(0).round(2)))


if __name__ == "__main__":
    t0 = time.time()
    if "--" in sys.argv:
        holes(sys.argv[-1])
        print("SEEN %.1f s" % (time.time() - t0))
        sys.exit()
    P, F, own, names = hall()
    pic = Pictures(P, F, cull=False)
    r = np.random.default_rng(5)
    eyes = [(-.28, -12.5, 1.72), (.47, -13.1, 1.8), (0, -4.45, 2.0), (0, -15, 2.4), (5, -9, 2.2), (-5, -9, 2.2), (0, -21, 1.8), (6, 2, 3), (-6, 2, 3), (0, 5, 4)]
    eyes += [(r.uniform(-6.5, 6.5), r.uniform(-20, 5), r.uniform(.4, 5)) for _ in range(10)]
    px, back = {}, {}
    each = np.zeros(len(F) + 1)
    for e in eyes:
        f, b = pic.take(e, (2048, 1024))
        each += np.bincount(f.ravel(), b.ravel(), len(each))
        k = own[f[f > 0] - 1]
        c, d = np.bincount(k, minlength=len(names)), np.bincount(k, b[f > 0], len(names))
        for i in np.nonzero(d)[0]:
            back[names[i]] = back.get(names[i], 0) + int(d[i])
            px[names[i]] = px.get(names[i], 0) + int(c[i])
    for n in sorted(back, key=back.get, reverse=True)[:40]:
        print("BACK %-28s %8d of %8d pixels show a back" % (n, back[n], px[n]))
    each[0] = 0
    for q in np.argsort(-each)[:24]:
        p = P[list(F[q - 1])]
        print("BACK FACE %5d px  %-24s at %s  size %s" % (each[q], names[own[q - 1]], p.mean(0).round(2), np.ptp(p, axis=0).round(2)))
    print("SEEN %.1f s" % (time.time() - t0))
