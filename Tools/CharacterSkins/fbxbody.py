"""The body in a character's FBX file: read it, change it, put it back. Everything else in the file stays as it is: bones, bind pose,
animation, props.

Points are in metres, z up; the character looks along -y, its left side is +x and it stands on 0.
"""
import numpy as np

from fbxfile import Node

STRIPES = 8
BODY, LIMB, EYE, GLINT, CHEEK, LASH = range(6)       # the colour stripes of the characters' atlas (CFCharacter.shader)
MOST, LEAST = 4, 1e-4                                # bones that hold a point in the game, and the smallest share that counts


def body_of(scene):
    """The skinned mesh of a file: its geometry, its skin and its node."""
    skin, = scene.of(b"Deformer", "Skin")
    geometry, = scene.over(skin, b"Geometry")
    model, = scene.over(geometry, b"Model")
    return geometry, skin, model


def ramp(a, b, x):
    """0 below a, 1 above b, soft at both ends."""
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def whole(hold):
    """The same shares of a point, with a sum of 1 and without the smallest. (What this has written already comes back unchanged, so
    that a file which is put through again stays the same.)"""
    total = sum(hold.values())
    total = 1. if abs(total - 1) < 3 * LEAST else total
    return {bone: round(share / total, 6) for bone, share in hold.items() if share / total > LEAST}


def clusters_of(scene, skin):
    """Each bone's hold on the body, by the bone's name without "mixamorig:"."""
    return {c.label.replace("mixamorig:", ""): c for c in scene.under(skin, b"Deformer")}


class Body:
    """points: an array; hold: for each point {bone: share}; faces: tuples of points, turned outward; stripes: the colour of each
    face; normals: for each face one at every corner; part: for each point the number of the loose part that it belongs to."""

    def __init__(self, scene):
        self.scene = scene
        geometry, skin, _ = body_of(scene)
        self.points = geometry.child(b"Vertices")[0].reshape(-1, 3)
        if abs(self.points[:, 2].min()) > .02 or not .8 < self.points[:, 2].max() < 1.9:
            raise ValueError("the file's body does not stand on z = 0 in metres")
        index = geometry.child(b"PolygonVertexIndex")[0]
        cut = np.flatnonzero(index < 0)[:-1] + 1
        self.faces = [tuple(f.tolist()) for f in np.split(np.where(index < 0, ~index, index), cut)]
        colour = _corners(geometry, b"LayerElementUV", b"UV", 2)
        self.stripes = np.floor(colour[np.r_[0, cut], 0] * STRIPES).astype(int).tolist()
        self.normals = np.split(_corners(geometry, b"LayerElementNormal", b"Normals", 3), cut)
        self.hold = [{} for _ in self.points]
        for bone, cluster in clusters_of(scene, skin).items():
            if cluster.child(b"Indexes") is not None:
                for i, share in zip(cluster.child(b"Indexes")[0].tolist(), cluster.child(b"Weights")[0].tolist()):
                    self.hold[i][bone] = share
        self.part = _parts(len(self.points), self.faces)

    def parts(self):
        """(its points, its colours, its faces) of every loose part."""
        faces = {}
        for i, f in enumerate(self.faces):
            faces.setdefault(self.part[f[0]], []).append(i)
        return [(np.flatnonzero(self.part == k), {self.stripes[i] for i in own}, own) for k, own in faces.items()]

    # ---- changes

    def drop(self, faces):
        """Without these faces, and without the points that only they used."""
        gone = set(faces)
        keep = [i for i in range(len(self.faces)) if i not in gone]
        used = np.unique(np.concatenate([self.faces[i] for i in keep]))
        now = np.full(len(self.points), -1)
        now[used] = np.arange(len(used))
        self.points, self.part, self.hold = self.points[used], self.part[used], [self.hold[i] for i in used]
        self.stripes, self.normals = [self.stripes[i] for i in keep], [self.normals[i] for i in keep]
        self.faces = [tuple(now[list(self.faces[i])].tolist()) for i in keep]

    def add(self, points, hold, faces, stripes, normals):
        """More points, and faces; those count the points of the whole body, these after the ones that were there. The points are kept to
        a millionth of a millimetre, so that every computer writes the same file."""
        self.points, self.hold = np.vstack([self.points, np.round(points, 9)]), self.hold + list(hold)
        self.faces += [tuple(int(i) for i in f) for f in faces]
        self.stripes += list(stripes)
        self.normals += list(normals)
        self.part = _parts(len(self.points), self.faces)

    # ---- back into the file

    def write_hold(self):
        """Only the bones' hold on the points."""
        clusters = clusters_of(self.scene, body_of(self.scene)[1])
        held = {bone: ([], []) for bone in clusters}
        for i, shares in enumerate(self.hold):
            for bone, share in whole(dict(sorted(shares.items(), key=lambda q: -q[1])[:MOST])).items():
                held[bone][0].append(i)
                held[bone][1].append(share)
        for bone, cluster in clusters.items():
            cluster.drop(b"Indexes")
            cluster.drop(b"Weights")
            points, shares = held[bone]
            if points:
                at = next(i for i, c in enumerate(cluster.children) if c.name == b"Transform")
                cluster.children[at:at] = [Node(b"Indexes", np.array(points, "<i4")), Node(b"Weights", np.array(shares, "<f8"))]

    def write_points(self):
        """Only where the points are and which way the skin looks there: the faces are the old ones."""
        geometry, _, _ = body_of(self.scene)
        geometry.put(b"Vertices", self.points.ravel().astype("<f8"))
        layer = geometry.child(b"LayerElementNormal")
        values, at = np.unique(np.concatenate(self.normals).round(6), axis=0, return_inverse=True)
        layer.put(b"MappingInformationType", "ByPolygonVertex")
        layer.put(b"ReferenceInformationType", "IndexToDirect")
        layer.put(b"Normals", values.ravel().astype("<f8"))
        layer.put(b"NormalsIndex", at.ravel().astype("<i4"))

    def write(self):
        """The whole body, with other faces than the file had."""
        geometry, _, _ = body_of(self.scene)
        size = [len(f) for f in self.faces]
        index = np.concatenate([np.array(f) for f in self.faces]).astype("<i4")
        last = np.cumsum(size) - 1
        index[last] = ~index[last]
        self.write_points()
        geometry.put(b"PolygonVertexIndex", index)
        geometry.drop(b"Edges")
        layer = geometry.child(b"LayerElementUV")
        used, at = np.unique(np.repeat(self.stripes, size), return_inverse=True)
        layer.put(b"UV", np.c_[(used + .5) / STRIPES, np.full(len(used), .5)].ravel())
        layer.put(b"UVIndex", at.ravel().astype("<i4"))
        layer = geometry.child(b"LayerElementSmoothing")
        if layer is not None:
            layer.put(b"Smoothing", np.ones(len(size), "<i4"))
        layer = geometry.child(b"LayerElementMaterial")
        layer.put(b"MappingInformationType", "AllSame")
        layer.put(b"Materials", np.zeros(1, "<i4"))
        # A layer of vertex colours, which no shader reads, would have to fit the new corners.
        geometry.drop(b"LayerElementColor")
        order = geometry.child(b"Layer")
        order.children = [c for c in order.children if c.name != b"LayerElement" or c.child(b"Type")[0] != b"LayerElementColor"]
        self.write_hold()


def _corners(geometry, layer, name, wide):
    """A layer's value at every corner, face after face."""
    layer = geometry.child(layer)
    if layer.child(b"MappingInformationType")[0] != b"ByPolygonVertex":
        raise ValueError(f"{name.decode()} is not given for every corner")
    values, index = layer.child(name)[0].reshape(-1, wide), layer.child(name + b"Index")
    return values[index[0]] if index is not None else values


def _parts(count, faces):
    """Which points hang together through faces: a number for each point."""
    above = list(range(count))

    def top(i):
        while above[i] != i:
            above[i] = above[above[i]]
            i = above[i]
        return i

    for f in faces:
        a = top(f[0])
        for b in f[1:]:
            above[top(b)] = a
    return np.array([top(i) for i in range(count)])


# ---------------------------------------------------------------- bones of the body's own

def put_bone(scene, name, over, root, tip):
    """A bone of the body's own that hangs on another (named without "mixamorig:"), turned as that one is, from one point of the
    body to another: an empty node Name + Tip marks its end. No film moves it; the game does. One that is there stays."""
    if scene.model(name):
        return
    above, held = scene.model("mixamorig:" + over), clusters_of(scene, body_of(scene)[1])[over]
    to_above, above_rest = (held.child(part)[0].reshape(4, 4).T for part in (b"Transform", b"TransformLink"))
    inside = lambda p: (to_above @ np.append(p, 1.))[:3]
    step = np.eye(4)
    step[:3, 3] = inside(root)
    bone = _node(scene, name, above, above)
    _place(bone, inside(root))
    _cluster(scene, bone, held, above_rest @ step, above_rest @ to_above)
    end = scene.model("Armature").copy()             # an empty node as well
    end[1] = name.encode() + b"Tip\0\1Model"
    scene.link(scene.add(end), bone)
    _place(end, inside(tip) - inside(root))


def _node(scene, name, like, over):
    """The node of one more bone, made as the bone `like` is and hung on another node."""
    new, shape = like.copy(), scene.under(like, b"NodeAttribute")[0].copy()
    new[1], shape[1] = name.encode() + b"\0\1Model", name.encode() + b"\0\1NodeAttribute"
    scene.link(scene.add(new), over)
    scene.link(scene.add(shape), new)
    return new


def _place(node, at):
    for line, value in ((b"Lcl Translation", at), (b"Lcl Rotation", (0, 0, 0)), (b"Lcl Scaling", (1, 1, 1))):
        node.set_setting(line, *value)


def _cluster(scene, node, like, rest, body_rest):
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
