"""The arms of the new bodies in the emote films (Resources/Emotes), which were made for bodies of loose parts.

The pawn's films (ArtSource/Emotes/Pawn) lay two tubes and a ball between the body and the hand. The new body is one skin, so its
arm is drawn along the same points instead: from the shoulder to the film's own elbow to the hand. The bishop's films need no new
arm, but its hands are smaller now, and where it puts its fingertips together or rubs its hands they would no longer meet.

Either way an arm gets two bones of its own with a key at every frame; every bone, prop and curve a film already has stays as it is.
"""
import numpy as np

import bishop
import pawn
from fbxbody import Motion, angles, bind, body_of, clusters_of
from skin import ramp, unit

# The pawn's left arm at rest, in the body's own space.
SHOULDER, ELBOW, WRIST = pawn.along(.1330), pawn.along(.1745), pawn.along(.2150)
RISE = .5            # how much of the way the shoulder goes to where the film has it, while the arm works
FATTER = .26         # an arm drawn three times as long is this much wider too: it does not thin to a string
BALL = .0478         # the arm's radius at the elbow, which the film's ball fills when it bends

# The bishop's old left hand, and how near its hands' middles are where they touched, and where the new ones go exactly their way.
HAND_WAS, ROUND_WAS = np.array([.3320, .0137, .6346]), .0825
NEAR, FAR = .17, .30
SIDES = ("Left", np.ones(3)), ("Right", np.array([-1, 1, 1.]))


class Film:
    """An emote film open for new bones. Everything is told in the body's own space (metres, z up, looking along -y), free of what
    the film does to the whole figure (its armature turned, squashed): a bone hung on the armature takes that on by itself."""

    def __init__(self, scene):
        self.scene = scene
        _, self.skin, _ = body_of(scene)
        self.clusters = clusters_of(scene, self.skin)
        self.motion = Motion(scene)
        self.armature = scene.model("Armature")
        self.pose, = scene.of(b"Pose")
        self.armature_rest = next(p.child(b"Matrix")[0].reshape(4, 4).T for p in self.pose.all(b"PoseNode")
                                  if p.child(b"Node")[0] == self.armature.id)
        to_bone, bone = bind(self.clusters["Hips"])
        self.body_rest = bone @ to_bone
        # The body's space as the armature sees it at rest (a quarter turn: the skeleton lies y up).
        self.lay = np.linalg.inv(self.armature_rest) @ self.body_rest
        self.back = np.linalg.inv(self.lay) @ np.linalg.inv(self.motion.world(self.armature))

    def bone(self, *names):
        """[time] 4 x 4: the first of these bones that the film has, in the body's space."""
        found = (self.scene.model("mixamorig:" + n) or self.scene.model(n) for n in names)
        return self.back @ self.motion.world(next(m for m in found if m is not None))

    def carried(self, name):
        """[time] 4 x 4: from the body at rest to where that bone carries it."""
        return self.bone(name) @ bind(self.clusters[name])[0]

    def add_bone(self, name, still, carried):
        """One more bone under the armature, made as the film's own forearm bone is. still: its place at rest; carried: [time] what
        it does to the body around it; both in the body's space. The skin gets a cluster for it, still empty."""
        scene, times = self.scene, self.motion.times
        still = self.lay @ still
        moved = self.lay @ carried @ np.linalg.inv(self.lay) @ still
        like = scene.model("mixamorig:LeftForeArm")
        keys = np.empty((len(moved), 3, 3))
        near = None
        for f, m in enumerate(moved):
            size = np.linalg.norm(m[:3, :3], axis=0)
            near = angles(m[:3, :3] / size, near)
            keys[f] = m[:3, 3], near, size

        def label(kind):
            return name.encode() + b"\0\1" + kind

        new = like.copy()
        new[1] = label(b"Model")
        for (line, _), value in zip(Motion.PARTS, keys[0]):
            new.set_setting(line, *value)
        scene.add(new)
        scene.link(new, self.armature)
        shape = scene.under(like, b"NodeAttribute")[0].copy()
        shape[1] = label(b"NodeAttribute")
        scene.link(scene.add(shape), new)

        layer, = scene.of(b"AnimationLayer")
        for k, (line, _) in enumerate(Motion.PARTS):
            source = next(scene.by_id[i] for i, part in scene.sources[like.id] if part == line.decode())
            moves = source.copy()
            for axis, value in zip("XYZ", keys[0][k]):
                moves.set_setting(b"d|" + axis.encode(), value)
            scene.add(moves)
            scene.link(moves, layer)
            scene.link(moves, new, line.decode())
            for i, part in list(scene.sources[source.id]):
                curve = scene.by_id[i].copy()
                curve.put(b"KeyTime", times)
                curve.put(b"KeyValueFloat", keys[:, k, "XYZ".index(part[-1])].astype("<f4"))
                count = curve.child(b"KeyAttrRefCount")
                count[0] = np.array([len(times)], count[0].dtype)
                scene.add(curve)
                scene.link(curve, moves, part)

        rest = self.armature_rest @ still
        cluster = self.clusters["LeftForeArm"].copy()
        cluster[1] = label(b"SubDeformer")
        cluster.drop(b"Indexes")
        cluster.drop(b"Weights")
        cluster.put(b"Transform", (np.linalg.inv(rest) @ self.body_rest).T.ravel())
        cluster.put(b"TransformLink", rest.T.ravel())
        scene.add(cluster)
        scene.link(cluster, self.skin)
        scene.link(new, cluster)
        entry = self.pose.all(b"PoseNode")[-1].copy()
        entry.child(b"Node")[0] = np.int64(new.id)
        entry.put(b"Matrix", rest.T.ravel())
        self.pose.children.append(entry)
        self.pose.put(b"NbPoseNodes", len(self.pose.all(b"PoseNode")))


def pawn_arms(scene):
    """Adds the bones SkinLeftArm, SkinLeftForeArm and the right ones, and fits the film's elbow balls to the thinner arm."""
    if scene.model("SkinLeftArm"):
        return
    film = Film(scene)
    for side, mirror in SIDES:
        rest = [p * mirror for p in (SHOULDER, ELBOW, WRIST)]
        fore, upper = film.bone(side + "TubeFore", side + "ForeArm"), film.bone(side + "TubeUp", side + "Arm")
        shoulder, wrist, elbow = _at(film.carried("Spine2"), rest[0]), _at(film.carried(side + "Hand"), rest[2]), fore[:, :3, 3]
        # Where the film hides the forearm (scaled to nothing) there is no elbow; it comes and goes over a few frames.
        real = (np.linalg.norm(fore[:, :3, 1], axis=1) > .08).astype(float)
        real = np.minimum(real, np.convolve(np.pad(real, 2, mode="edge"), np.array([1, 2, 3, 2, 1]) / 9, "valid"))
        length = np.linalg.norm(elbow - shoulder, axis=1) + np.linalg.norm(wrist - elbow, axis=1)
        bent = np.minimum(real, ramp(.07, .115, length))[:, None]
        shoulder = shoulder + (upper[:, :3, 3] - shoulder) * RISE * bent
        elbow = elbow * bent + (shoulder + wrist) / 2 * (1 - bent)
        for name, a, b, starts, ends in (("Skin" + side + "Arm", rest[0], rest[1], shoulder, elbow), ("Skin" + side + "ForeArm", rest[1], rest[2], elbow, wrist)):
            film.add_bone(name, _bone_at(a, b - a), np.array([_drawn(a, b, start, end) for start, end in zip(starts, ends)]))
        ball = scene.model("Elbow" + side)
        if ball is not None:
            size = np.linalg.norm(film.motion.world(ball)[:, :3, 0], axis=1)
            want = BALL * _fatness(np.linalg.norm(elbow - shoulder, axis=1), np.linalg.norm(rest[1] - rest[0]))
            seen = size > .06
            points = scene.under(ball, b"Geometry")[0].child(b"Vertices")
            points[0] = points[0] * np.median(want[seen] / size[seen])


def bishop_hands(scene):
    """Adds the bones SkinLeftArm, SkinLeftHand and the right ones: the film's own arm and hand, drawn together by what the hands
    have become smaller, where the old ones met."""
    if scene.model("SkinLeftArm"):
        return
    film = Film(scene)
    hands = {side: film.carried(side + "Hand") for side, _ in SIDES}
    was = [_at(hands[side], HAND_WAS * mirror) for side, mirror in SIDES]
    now = [_at(hands[side], bishop.HAND * mirror) for side, mirror in SIDES]
    apart = np.linalg.norm(was[1] - was[0], axis=1)
    between = now[1] - now[0]
    distance = np.linalg.norm(between, axis=1)
    wanted = np.minimum(distance, apart * bishop.HAND_ROUND / ROUND_WAS)
    move = between / np.maximum(distance, 1e-6)[:, None] * ((distance - wanted) / 2 * (1 - ramp(NEAR, FAR, apart)))[:, None]
    for (side, mirror), shift in zip(SIDES, (move, -move)):
        shoulder, wrist = bishop.SHOULDER * mirror, bishop.WRIST * mirror
        arm, moved = film.carried(side + "Arm"), hands[side].copy()
        moved[:, :3, 3] += shift
        roots, ends = _at(arm, shoulder), _at(hands[side], wrist)
        bent = np.array([_toward(root, end, end + by) @ m for root, end, by, m in zip(roots, ends, shift, arm)])
        film.add_bone("Skin" + side + "Arm", _bone_at(shoulder, wrist - shoulder), bent)
        film.add_bone("Skin" + side + "Hand", _bone_at(bishop.HAND * mirror, wrist - shoulder), moved)


def _at(m, p):
    return m[..., :3, :3] @ p + m[..., :3, 3]


def _bone_at(start, way):
    """A bone's place at rest: at a point, its y along a direction."""
    way = unit(way)
    across = unit(np.cross(way, [0, 1, 0]))
    m = np.eye(4)
    m[:3, :3], m[:3, 3] = np.c_[across, way, np.cross(across, way)], start
    return m


def _turned(a, b):
    """The shortest turn from one direction to another."""
    a, b = unit(a), unit(b)
    v, c = np.cross(a, b), a @ b
    if c < -.9999:
        v = unit(np.cross(a, [0, 0, 1]))
        return 2 * np.outer(v, v) - np.eye(3)
    cross = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + cross + cross @ cross / (1 + c)


def _fatness(length, rest):
    return 1 + FATTER * np.clip((length / rest - 1) / 2, 0, 1)


def _drawn(rest_from, rest_to, now_from, now_to):
    """The body's space at rest to now, for a stretch of arm between two points."""
    way, long = unit(rest_to - rest_from), np.linalg.norm(rest_to - rest_from)
    stretch = np.linalg.norm(now_to - now_from) / long
    wide = _fatness(stretch, 1)
    m = np.eye(4)
    m[:3, :3] = _turned(way, now_to - now_from) @ (wide * np.eye(3) + (stretch - wide) * np.outer(way, way))
    m[:3, 3] = now_from - m[:3, :3] @ rest_from
    return m


def _toward(root, end, new_end):
    """Turns and draws out an arm about its root so that its end comes to another point."""
    way = unit(end - root)
    stretch = np.linalg.norm(new_end - root) / np.linalg.norm(end - root)
    m = np.eye(4)
    m[:3, :3] = _turned(way, new_end - root) @ (np.eye(3) + (stretch - 1) * np.outer(way, way))
    m[:3, 3] = root - m[:3, :3] @ root
    return m
