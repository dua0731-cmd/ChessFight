"""Puts another body into an FBX of a character and leaves the rest of the file alone: bones, bind pose, animation, props.

A body is points in metres (z up, looking along -y, standing on 0), faces of any size turned outward, the colour stripe of each
face, each point's hold on the bones and a normal at every corner. The game's own files have their body in just that space.
"""
import numpy as np

from fbxfile import Node

STRIPES = 8


def body_of(scene):
    """The skinned mesh of a file: its geometry, its skin and its node."""
    skin, = scene.of(b"Deformer", "Skin")
    geometry, = scene.over(skin, b"Geometry")
    model, = scene.over(geometry, b"Model")
    return geometry, skin, model


def clusters_of(scene, skin):
    return {c.label.replace("mixamorig:", ""): c for c in scene.under(skin, b"Deformer")}


def put_body(scene, points, faces, stripes, weights, normals):
    """weights: for each point {bone: share}, bones without "mixamorig:". normals: one for each corner, face after face."""
    geometry, skin, _ = body_of(scene)
    old = geometry.child(b"Vertices")[0].reshape(-1, 3)
    if abs(old[:, 2].min()) > .02 or not .8 < old[:, 2].max() < 1.9:
        raise ValueError("the file's body does not stand on z = 0 in metres")
    points = np.asarray(points, float)
    corner = np.concatenate([np.asarray(f) for f in faces]).astype("<i4")
    last = np.cumsum([len(f) for f in faces]) - 1
    index = corner.copy()
    index[last] = ~index[last]
    geometry.put(b"Vertices", points.ravel())
    geometry.put(b"PolygonVertexIndex", index)
    geometry.drop(b"Edges")

    layer = geometry.child(b"LayerElementNormal")
    values, at = np.unique(np.round(normals, 6), axis=0, return_inverse=True)
    layer.put(b"MappingInformationType", "ByPolygonVertex")
    layer.put(b"ReferenceInformationType", "IndexToDirect")
    layer.put(b"Normals", values.ravel().astype(float))
    layer.put(b"NormalsIndex", at.ravel().astype("<i4"))
    layer = geometry.child(b"LayerElementUV")
    used, at = np.unique(np.repeat(stripes, [len(f) for f in faces]), return_inverse=True)
    layer.put(b"UV", np.c_[(used + .5) / STRIPES, np.full(len(used), .5)].ravel())
    layer.put(b"UVIndex", at.ravel().astype("<i4"))
    layer = geometry.child(b"LayerElementSmoothing")
    if layer is not None:
        layer.put(b"Smoothing", np.ones(len(faces), "<i4"))
    layer = geometry.child(b"LayerElementMaterial")
    layer.put(b"MappingInformationType", "AllSame")
    layer.put(b"Materials", np.zeros(1, "<i4"))
    # The old bodies carried a layer of vertex colours that no shader reads.
    geometry.drop(b"LayerElementColor")
    order = geometry.child(b"Layer")
    order.children = [c for c in order.children if c.name != b"LayerElement" or c.child(b"Type")[0] != b"LayerElementColor"]

    clusters = clusters_of(scene, skin)
    hold = {name: ([], []) for name in clusters}
    for i, share in enumerate(weights):
        whole = sum(share.values())
        for name, much in share.items():
            if much > 0:
                hold[name][0].append(i)
                hold[name][1].append(much / whole)
    for name, cluster in clusters.items():
        cluster.drop(b"Indexes")
        cluster.drop(b"Weights")
        ids, much = hold[name]
        if ids:
            at = next(i for i, c in enumerate(cluster.children) if c.name == b"Transform")
            cluster.children[at:at] = [Node(b"Indexes", np.array(ids, "<i4")), Node(b"Weights", np.array(much, "<f8"))]


def put_mark(scene, name, at, under=None):
    """An empty node at a point of the body, for the game's baker to read (PieceModelBaker), or of another node. One that is there
    already is moved."""
    mark = scene.model(name)
    if mark is None:
        mark = scene.model("Armature").copy()          # an empty node as well
        mark[1] = name.encode() + b"\0\1Model"
        scene.add(mark)
        scene.link(mark, under or body_of(scene)[2])
    _put(mark, at)


def _put(node, at):
    for (line, _), value in zip(Motion.PARTS, (at, (0, 0, 0), (1, 1, 1))):
        node.set_setting(line, *value)


# ---------------------------------------------------------------- bones of the body's own

def add_node(scene, name, like, over):
    """The node of one more bone, made as the bone `like` is and hung on another node."""
    new, shape = like.copy(), scene.under(like, b"NodeAttribute")[0].copy()
    new[1], shape[1] = name.encode() + b"\0\1Model", name.encode() + b"\0\1NodeAttribute"
    scene.link(scene.add(new), over)
    scene.link(scene.add(shape), new)
    return new


def add_cluster(scene, node, like, rest, body_rest):
    """That bone's hold on the body, made as another's is and still empty, and its place in the bind pose. rest, body_rest: where
    the bone and the body are at rest, 4 x 4 in the file's space."""
    cluster = like.copy()
    cluster[1] = node.label.encode() + b"\0\1SubDeformer"
    cluster.drop(b"Indexes")
    cluster.drop(b"Weights")
    cluster.put(b"Transform", (np.linalg.inv(rest) @ body_rest).T.ravel())
    cluster.put(b"TransformLink", rest.T.ravel())
    scene.link(scene.add(cluster), body_of(scene)[1])
    scene.link(node, cluster)
    pose, = scene.of(b"Pose")
    entry = pose.all(b"PoseNode")[-1].copy()
    entry.child(b"Node")[0] = np.int64(node.id)
    entry.put(b"Matrix", rest.T.ravel())
    pose.children.append(entry)
    pose.put(b"NbPoseNodes", len(pose.all(b"PoseNode")))


def put_bone(scene, name, over, root, tip):
    """A bone of the body's own that hangs on another (named without "mixamorig:"), turned as that one is, from one point of the
    body to another: an empty node Name + Tip marks its end. No film moves it; the game does. One that is there stays."""
    if scene.model(name):
        return
    above, held = scene.model("mixamorig:" + over), clusters_of(scene, body_of(scene)[1])[over]
    to_above, above_rest = bind(held)
    inside = lambda p: (to_above @ np.append(p, 1.))[:3]
    step = np.eye(4)
    step[:3, 3] = inside(root)
    bone = add_node(scene, name, above, above)
    _put(bone, inside(root))
    add_cluster(scene, bone, held, above_rest @ step, above_rest @ to_above)
    put_mark(scene, name + "Tip", inside(tip) - inside(root), bone)


# ---------------------------------------------------------------- where things are

def turn(x, y, z):
    """An FBX rotation (degrees, about x first, then y, then z)."""
    (cx, cy, cz), (sx, sy, sz) = np.cos(np.radians([x, y, z])), np.sin(np.radians([x, y, z]))
    return np.array([[cy * cz, sx * sy * cz - cx * sz, cx * sy * cz + sx * sz],
                     [cy * sz, sx * sy * sz + cx * cz, cx * sy * sz - sx * cz],
                     [-sy, sx * cy, cx * cy]])


def angles(m, near=None):
    """The degrees that give a rotation, the ones closest to `near` (so that a curve does not jump)."""
    y = np.arcsin(np.clip(-m[2, 0], -1, 1))
    if abs(m[2, 0]) < .9999999:
        found = np.array([np.arctan2(m[2, 1], m[2, 2]), y, np.arctan2(m[1, 0], m[0, 0])])
    else:
        found = np.array([np.arctan2(-m[1, 2], m[1, 1]), y, 0.])
    found = np.degrees(found)
    if near is None:
        return found
    other = np.array([found[0] + 180, 180 - found[1], found[2] + 180])
    both = [a + 360 * np.round((near - a) / 360) for a in (found, other)]
    return min(both, key=lambda a: np.abs(a - near).sum())


def placed(t, r, s):
    m = np.eye(4)
    m[:3, :3] = turn(*r) * np.asarray(s, float)
    m[:3, 3] = t
    return m


class Motion:
    """The nodes of a file through its animation: each one's place at every key of the film."""

    PARTS = (b"Lcl Translation", (0., 0., 0.)), (b"Lcl Rotation", (0., 0., 0.)), (b"Lcl Scaling", (1., 1., 1.))

    def __init__(self, scene):
        self.scene = scene
        curves = scene.of(b"AnimationCurve")
        self.times = max((c.child(b"KeyTime")[0] for c in curves), key=len) if curves else np.zeros(1, "<i8")
        self.done = {}

    def local(self, model):
        """[time][translation, rotation, scale][x, y, z] of a node under its parent."""
        out = np.empty((len(self.times), 3, 3))
        for k, (name, plain) in enumerate(self.PARTS):
            out[:, k] = model.setting(name) or plain
            for source, part in self.scene.sources.get(model.id, []):
                node = self.scene.by_id.get(source)
                if part != name.decode() or node is None:
                    continue
                for value, axis in self.scene.sources[node.id]:
                    curve = self.scene.by_id[value]
                    out[:, k, "XYZ".index(axis[-1])] = np.interp(self.times, curve.child(b"KeyTime")[0], curve.child(b"KeyValueFloat")[0])
        return out

    def parent(self, model):
        return next(iter(self.scene.over(model, b"Model")), None)

    def world(self, model):
        """[time] 4 x 4: a node in the file's own space."""
        if model.id not in self.done:
            m = np.array([placed(*trs) for trs in self.local(model)])
            above = self.parent(model)
            self.done[model.id] = m if above is None else self.world(above) @ m
        return self.done[model.id]


def bind(cluster):
    """The body's points into a bone's space and that bone in the file's space, at rest."""
    square = lambda name: cluster.child(name)[0].reshape(4, 4).T
    return square(b"Transform"), square(b"TransformLink")
