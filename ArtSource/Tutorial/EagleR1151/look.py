"""Quick looks at the parts with plain colours (shape work only): python look.py out.png view [view ...]"""
import sys, math, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, bpy
from rlib import reset, studio, camera, shoot
import eagle_gen as G
COL = {"prim": (.23, .085, .035), "sec": (.25, .095, .04), "cov": (.29, .115, .05), "chest": (.36, .15, .068), "back": (.27, .105, .047), "body": (.26, .10, .045),
       "arm": (.30, .12, .053), "thigh": (.30, .12, .055), "lock": (.80, .70, .50), "head": (.76, .65, .45), "brow": (.82, .72, .52), "lid": (.62, .50, .33), "tail": (.80, .70, .50),
       "gold": (.85, .50, .08), "collar": (.85, .50, .08), "medal": (.85, .50, .08), "beak": (.92, .55, .06), "jaw": (.88, .50, .05), "lip": (.88, .50, .05), "mouth": (.45, .08, .07), "dark": (.03, .015, .01), "eye": (.9, .5, .05)}
METAL = {"gold", "collar", "medal"}
def mats():
    m = {}
    for k, c in COL.items():
        x = bpy.data.materials.new(k); x.use_nodes = True
        b = x.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Roughness"].default_value = .32 if k in METAL or k in ("beak", "jaw", "lip") else .5
        b.inputs["Metallic"].default_value = .8 if k in METAL else 0
        if k == "eye":
            n = x.node_tree; uv = n.nodes.new("ShaderNodeUVMap"); s = n.nodes.new("ShaderNodeSeparateXYZ"); r = n.nodes.new("ShaderNodeValToRGB")
            n.links.new(uv.outputs[0], s.inputs[0]); n.links.new(s.outputs[1], r.inputs[0]); n.links.new(r.outputs[0], b.inputs["Base Color"])
            e = r.color_ramp; e.interpolation = "CONSTANT"; e.elements[0].color = (.012, .008, .006, 1); e.elements[1].position = .175; e.elements[1].color = (.85, .42, .03, 1)
            q = e.elements.new(.285); q.color = (.05, .02, .01, 1); b.inputs["Roughness"].default_value = .1
        m[k] = x
    return m
def mesh_all(parts, M, pose=None):
    for p in parts:
        me = bpy.data.meshes.new(p.name)
        v = p.v if pose is None else pose(p)
        me.from_pydata([tuple(q) for q in v], [], p.f)
        uv = me.uv_layers.new(name="UV"); flat = [c for f in p.uv for t in f for c in t]; uv.data.foreach_set("uv", flat)
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.materials.append(M[p.island.rstrip("0123456789")]); me.update()
        o = bpy.data.objects.new(p.name, me); bpy.context.scene.collection.objects.link(o)
VIEWS = {"q": ((-3.6, -4.4, 1.9), (0, -.15, .15), 50), "top": ((0, .1, 7.5), (0, .05, 0), 45), "below": ((.4, -1.0, -7), (0, 0, 0), 45), "side": ((-6.5, -.1, .3), (0, -.1, .1), 60),
         "front": ((0, -6.5, .35), (0, 0, .15), 55), "head": ((-1.45, -2.9, .95), (0, -.78, .52), 60), "headf": ((0, -4.4, .6), (0, -.8, .45), 75), "heads": ((-3.2, -.9, .7), (0, -.72, .5), 65),
         "back": ((-2.6, 4.6, 2.4), (0, 0, .1), 50), "legs": ((-2.0, -2.3, -.5), (0, .1, -.55), 55), "hq": ((-2.2, -2.1, .75), (0, -.72, .5), 62),
         "wf": ((-2.6, -3.4, 1.2), (-1.35, -.2, .3), 62), "wb": ((-2.4, -2.8, -1.6), (-1.35, -.1, .2), 62), "wt": ((-1.9, 1.9, 2.6), (-1.35, .1, .2), 62), "face": ((-1.55, -3.6, .95), (0, -.62, .62), 62), "nape": ((-1.5, 2.6, 1.5), (0, -.2, .45), 70)}
if __name__ == "__main__":
    out, views = sys.argv[1], sys.argv[2:]
    reset(); s = studio((960, 640), 10)
    P = G.build(); mesh_all(P, mats())
    files = []
    for v in views:
        e, a, l = VIEWS[v]; camera(e, a, l); f = f"/tmp/eagle/_v_{v}.png"; shoot(f); files.append(f)
    from PIL import Image
    n = len(files); c = 2 if n > 1 else 1; w, h = 960, 640
    S = Image.new("RGB", (w * c, h * ((n + c - 1) // c)))
    for i, f in enumerate(files): S.paste(Image.open(f).convert("RGB"), ((i % c) * w, (i // c) * h))
    S.save(out, quality=88)
