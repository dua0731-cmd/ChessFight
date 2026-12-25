"""The bird in poses and faces, in the studio's light: python pictures.py out.jpg pose/face:view ... [-b] [-p] [-s]

pose: rest, glide, beat0.3 (a beat's phase), fold0.5 (the wings folding), perch (standing). face, any of them joined by +: a mood of
pose.py by name (angry, happy*0.5 ...) or a number of the pose (neckYaw=40). view: a name of VIEWS.
-b what the game would not draw (a triangle seen from behind) in pink; -p plain colours by kind; -s small.
load, posed, bend and show also serve the other looking tools here."""

import os
import sys

import bpy
import numpy as np
from PIL import Image

import work
import carved_gen as G
import pose as Q
from rlib import camera, reset, shoot, studio

Q.use(G)
VIEWS = {
    "side": ((6.6, 0.2, 0.6), (0.6, 0.1, -0.1), 50),
    "front": ((3.4, -5.4, 1.6), (0.8, -0.2, 0), 50),
    "back": ((1.6, 6.0, 1.6), (0.8, 0, 0), 50),
    "top": ((1.2, 0.2, 6.2), (1.0, -0.2, 0), 50),
    "bot": ((1.2, -0.2, -6.2), (1.0, -0.2, 0), 50),
    "q": ((4.2, 3.2, 2.4), (1.0, -0.1, 0), 50),
    "hero": ((3.6, -4.6, 1.5), (0.1, -0.1, 0.1), 55),
    "heroR": ((-3.6, -4.6, 1.2), (0.1, -0.1, 0.1), 55),
    "low": ((3.4, -3.2, -1.4), (0.2, -0.1, 0), 55),
    "legs": ((3.0, -1.6, -0.7), (0.1, 0.1, -0.45), 70),
    "tail": ((1.6, 3.4, 2.0), (0, 0.7, 0.2), 70),
    "pside": ((-4.8, 0.3, 0.5), (0, 0.1, 0.05), 42),
    "pfront": ((-2.4, -4.6, 0.9), (0, -0.1, 0.05), 42),
    "pback": ((-2.2, 4.2, 1.6), (0, 0.1, 0.05), 42),
    "ffront": ((0.10, -3.1, 0.55), (0.02, -0.95, 0.5), 80),
    "fq": ((1.35, -2.6, 0.75), (0.05, -0.95, 0.5), 80),
    "fqR": ((-1.35, -2.6, 0.75), (0.0, -0.95, 0.5), 80),
    "fside": ((2.5, -1.0, 0.60), (0.08, -0.95, 0.50), 80),
    "fbelow": ((0.9, -2.4, -0.3), (0.05, -1.05, 0.42), 90),
    "fupper": ((0.7, -2.4, 1.6), (0.02, -0.95, 0.55), 80),
    "feye": ((1.25, -1.75, 0.75), (0.22, -0.98, 0.60), 130),
    "feyeR": ((-1.0, -2.0, 0.75), (-0.18, -0.98, 0.58), 130),
}
KINDS = ((0.5, 0.4, 0.3), (0.8, 0.2, 0.1), (0.1, 0.4, 0.7), (0.2, 0.7, 0.2), (0.05, 0.05, 0.05), (0.9, 0.6, 0.1), (0.7, 0.3, 0.7), (0.7, 0.1, 0.1))


def load():
    """(points, triangles, uv, normals, each triangle's kind, its piece, {bone: share})."""
    d = np.load(work.at("bird.npz"))
    W = d["W"]
    return d["v"], d["f"], d["uv"], d["nn"], d["kind"], d["tag"], {str(b): W[:, i] for i, b in enumerate(d["bones"]) if W[:, i].any()}


def named(name):
    """A pose by its name: (the pose, the body's turn)."""
    b, body = Q.Bird(), np.eye(3)
    if name != "rest":
        Q.glide(b)
        Q.legs(b, "tucked")
        b["tailSpread"] = 1
    if name.startswith("beat"):
        Q.beat(b, float(name[4:]), 1.0)
    elif name.startswith("fold"):
        Q.fold(b, float(name[4:] or 1))
        Q.legs(b, "stand")
    elif name.startswith("perch"):
        Q.fold(b, 1.0)
        b["tailSpread"], b["tailPitch"], b["neckPitch"] = 2, 4, 24
        body = Q.plant(b, -30)
    for s in "LR":
        b["flex" + s] = {n: -b["load"] * (5 + 20 * G.share(a)) for n, _, _, a, _, _ in G.LINES}
    return b, body


def posed(name):
    """({bone: turn}, {bone: place}) of 'pose/face'."""
    pose, _, face = name.partition("/")
    b, body = named(pose)
    for x in filter(None, face.split("+")):
        what, _, much = x.partition("*")
        if "=" in what:
            k, value = what.split("=")
            b[k] = float(value)
        else:
            Q.show(b, what, float(much or 1))
    return Q.solve(b, body)


def bend(v, f, nn, W, D, P):
    """The mesh as the bones bend it, as the game mixes them: (points, normals by corner)."""
    o, total, M = np.zeros_like(v), np.zeros(len(v)), np.zeros((len(v), 3, 3))
    for b, w in W.items():
        i = np.nonzero(w > 1e-4)[0]
        o[i] += w[i, None] * ((v[i] - Q.REST[b][0]) @ D[b].T + P[b])
        M[i] += w[i, None, None] * D[b]
        total[i] += w[i]
    n = np.einsum("mkij,mkj->mki", M[f], nn)
    return o / total[:, None], n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)


def material(folder=work.SHEET):
    """The game's material: colour, normal, metal in red and smoothness in alpha."""
    m = bpy.data.materials.new("TU_EagleCarved")
    m.use_nodes = True
    n = m.node_tree
    b = n.nodes["Principled BSDF"]

    def tex(name, space):
        t = n.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(folder, f"TU_EagleCarved_{name}.png"))
        t.image.colorspace_settings.name = space
        t.image.alpha_mode = "CHANNEL_PACKED"
        return t

    normal, invert, split = n.nodes.new("ShaderNodeNormalMap"), n.nodes.new("ShaderNodeMath"), n.nodes.new("ShaderNodeSeparateColor")
    metal = tex("MetalSmooth", "Non-Color")
    n.links.new(tex("BaseColor", "sRGB").outputs[0], b.inputs["Base Color"])
    n.links.new(tex("Normal", "Non-Color").outputs[0], normal.inputs[1])
    n.links.new(normal.outputs[0], b.inputs["Normal"])
    n.links.new(metal.outputs[0], split.inputs[0])
    n.links.new(split.outputs[0], b.inputs["Metallic"])
    invert.operation = "SUBTRACT"
    invert.inputs[0].default_value = 1.0
    n.links.new(metal.outputs[1], invert.inputs[1])
    n.links.new(invert.outputs[0], b.inputs["Roughness"])
    return m


def plain(name, colour):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*colour, 1)
    return m


def inside_out(m):
    """What the game does not draw shines pink."""
    n = m.node_tree
    seen, pink, mix = n.nodes.new("ShaderNodeNewGeometry"), n.nodes.new("ShaderNodeEmission"), n.nodes.new("ShaderNodeMixShader")
    pink.inputs[0].default_value = (1, 0, 0.6, 1)
    pink.inputs[1].default_value = 1.5
    n.links.new(seen.outputs["Backfacing"], mix.inputs[0])
    n.links.new(n.nodes["Principled BSDF"].outputs[0], mix.inputs[1])
    n.links.new(pink.outputs[0], mix.inputs[2])
    n.links.new(mix.outputs[0], n.nodes["Material Output"].inputs["Surface"])
    return m


def show(v, f, uv, nn, materials, which=None):
    """The mesh as an object in the open Blender scene, its corners' normals kept."""
    me = bpy.data.meshes.new("eagle")
    me.from_pydata(v.tolist(), [], f.tolist())
    for m in materials:
        me.materials.append(m)
    if which is not None:
        me.polygons.foreach_set("material_index", which.astype(np.int32))
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.ravel())
    me.polygons.foreach_set("use_smooth", [True] * len(f))
    me.update()
    me.normals_split_custom_set(nn.reshape(-1, 3).tolist())
    o = bpy.data.objects.new("eagle", me)
    bpy.context.scene.collection.objects.link(o)
    return o


def board(pictures, columns, out):
    """Pictures of one size side by side in one file."""
    w, h = pictures[0].size
    I = Image.new("RGB", (w * columns, h * ((len(pictures) + columns - 1) // columns)), (214, 224, 236))
    for i, p in enumerate(pictures):
        I.paste(p, ((i % columns) * w, i // columns * h))
    I.save(out, quality=90)


def main():
    out, items = sys.argv[1], [a for a in sys.argv[2:] if a[0] != "-"]
    v, f, uv, nn, kind, _, W = load()
    reset()
    studio((640, 480) if "-s" in sys.argv else (960, 700), 10)
    materials = [plain(f"kind {i}", c) for i, c in enumerate(KINDS)] if "-p" in sys.argv else [material()]
    if "-b" in sys.argv:
        materials = [inside_out(m) for m in materials]
    pictures, last, o = [], None, None
    for it in items:
        pose, view = it.split(":")
        if pose != last:
            if o:
                bpy.data.objects.remove(o)
            v2, n2 = bend(v, f, nn, W, *posed(pose))
            o, last = show(v2, f, uv, n2, materials, kind if "-p" in sys.argv else None), pose
        camera(*VIEWS[view])
        shoot(work.at("_shot.png"))
        pictures.append(Image.open(work.at("_shot.png")).convert("RGB"))
    board(pictures, min(2, len(pictures)), out)


if __name__ == "__main__":
    main()
