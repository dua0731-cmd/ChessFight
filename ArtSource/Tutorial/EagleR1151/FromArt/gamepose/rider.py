"""The game's pawn on the eagle's back, posed as YardRiderPose.Sit and TutorialIntro.PoseRider sit it there. Its mesh, weights and bodies are read out of the
game's own files (PawnSkinned.asset, RagdollPawn.prefab: both text); it is drawn in plain colours."""

import os
import re

import numpy as np

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 5))
PREFAB, MESH = "Assets/Prefabs/RagdollPawn.prefab", "Assets/Art/PawnGenerated/PawnSkinned.asset"
BODIES = ["Hips", "Chest", "Head", "Arm_L", "Hand_L", "Arm_R", "Hand_R", "Thigh_L", "Foot_L", "Thigh_R", "Foot_R"]  # RagdollPawn.BodyId
PARENT = [-1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9]
COLOURS = [(236, 222, 200), (222, 200, 176), (250, 248, 240), (40, 34, 30), (70, 40, 36)]  # by the palette's column: body, limbs, eyes, pupils, mouth
WORLD = np.array([[-1.0, 0, 0], [0, 0, -1], [0, 1, 0]])  # Unity's world -> Blender's axes (game.py)


def numbers(s):
    return [float(x) for x in re.findall(r"[xyzw]: ([-\d.e]+)", s)]


def matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def about(axis, degrees):
    """Quaternion.AngleAxis as a matrix."""
    a, k = np.radians(degrees), np.asarray(axis, float) / np.linalg.norm(axis)
    K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def part_of(bone):
    n = bone.split(":")[-1]
    side = "_L" if n.startswith("Left") else "_R"
    for word, part in (("Head", "Head"), ("Neck", "Head"), ("Spine", "Chest"), ("Shoulder", "Chest"), ("Hand", "Hand" + side), ("Arm", "Arm" + side), ("UpLeg", "Thigh" + side), ("Hips", "Hips")):
        if word in n:
            return part
    return "Foot" + side


class Pawn:
    def __init__(self):
        docs = {}
        for part in open(os.path.join(REPO, PREFAB)).read().split("\n--- ")[1:]:
            m = re.match(r"!u!(\d+) &(-?\d+)", part)
            docs[m[2]] = (int(m[1]), part)
        names = {k: re.search(r"m_Name: (.*)", p)[1] for k, (c, p) in docs.items() if c == 1}

        def world(t):
            M = np.eye(4)
            while t != "0":
                p, m = docs[t][1], np.eye(4)
                at, q, s = (numbers(re.search(k + r": (\{.*\})", p)[1]) for k in ("m_LocalPosition", "m_LocalRotation", "m_LocalScale"))
                m[:3, :3], m[:3, 3] = matrix(q) * np.array(s), at
                M, t = m @ M, re.search(r"m_Father: \{fileID: (-?\d+)\}", p)[1]
            return M

        name_of = lambda p: names[re.search(r"m_GameObject: \{fileID: (-?\d+)\}", p)[1]]
        by = {name_of(p): k for k, (c, p) in docs.items() if c == 4}
        self.at = np.array([world(by[n])[:3, 3] for n in BODIES])
        skinned = next(p for c, p in docs.values() if c == 137)
        bones = re.findall(r"fileID: (-?\d+)", re.search(r"m_Bones:\n((?:  - \{.*\}\n)+)", skinned)[1])
        s = open(os.path.join(REPO, MESH)).read()
        n = int(re.search(r"m_VertexCount: (\d+)", s)[1])
        raw = bytes.fromhex(re.search(r"_typelessdata: ([0-9a-f]+)", s)[1])
        self.f = np.frombuffer(bytes.fromhex(re.search(r"m_IndexBuffer: ([0-9a-f]+)", s)[1]), "<u2").reshape(-1, 3).astype(int)
        # three streams: place, normal, tangent; colour, uv; weights, bones
        a = n * 40
        b = (a + 15) // 16 * 16
        c = (b + n * 12 + 15) // 16 * 16
        place, way = np.frombuffer(raw[:a], "<f4").reshape(n, 10)[:, :3], np.frombuffer(raw[:a], "<f4").reshape(n, 10)[:, 3:6]
        uv = np.frombuffer(np.frombuffer(raw[b : b + n * 12], np.uint8).reshape(n, 12)[:, 4:].tobytes(), "<f4").reshape(n, 2)
        w, which = np.frombuffer(raw[c : c + n * 32], "<f4").reshape(n, 8)[:, :4], np.frombuffer(raw[c : c + n * 32], "<u4").reshape(n, 8)[:, 4:]
        bind = np.array([float(x) for x in re.findall(r"e\d\d: ([-\d.e]+)", s[s.index("m_BindPose") : s.index("m_BoneNameHashes")])]).reshape(-1, 4, 4)
        T = np.array([world(t) for t in bones]) @ bind
        owner = np.array([BODIES.index(part_of(name_of(docs[t][1]))) for t in bones])
        self.v, self.n, self.W = np.zeros((n, 3)), np.zeros((n, 3)), np.zeros((n, len(BODIES)))
        for i in range(4):
            self.v += w[:, i : i + 1] * (np.einsum("nij,nj->ni", T[which[:, i], :3, :3], place) + T[which[:, i], :3, 3])
            self.n += w[:, i : i + 1] * np.einsum("nij,nj->ni", T[which[:, i], :3, :3], way)
            np.add.at(self.W, (np.arange(n), owner[which[:, i]]), w[:, i])
        # (its normals are flat facet by facet; drawn round: each corner takes the facets round it within 50 degrees of its own)
        _, same = np.unique(np.round(self.v, 5), axis=0, return_inverse=True)
        same = same.ravel()
        e = np.cross(self.v[self.f[:, 1]] - self.v[self.f[:, 0]], self.v[self.f[:, 2]] - self.v[self.f[:, 0]])
        e *= np.sign(np.einsum("ni,ni->n", e, self.n[self.f].sum(1)))[:, None]
        flat, soft = e / np.maximum(np.linalg.norm(e, axis=1, keepdims=True), 1e-12), np.zeros((len(self.f), 3, 3))
        by_point = [[] for _ in range(same.max() + 1)]
        for i, t in enumerate(same[self.f]):
            for p in t:
                by_point[p].append(i)
        for i, t in enumerate(same[self.f]):
            for k, p in enumerate(t):
                near = np.array(by_point[p])
                soft[i, k] = e[near[flat[near] @ flat[i] > 0.64]].sum(0)
        self.v, self.W, uv, self.f = self.v[self.f].reshape(-1, 3), self.W[self.f].reshape(-1, len(BODIES)), uv[self.f].reshape(-1, 2), np.arange(self.f.size).reshape(-1, 3)
        self.n = soft.reshape(-1, 3)
        self.n /= np.maximum(np.linalg.norm(self.n, axis=1, keepdims=True), 1e-12)
        self.colour = np.clip((uv[:, 0] * 8).astype(int), 0, len(COLOURS) - 1)

    def sit(self, body, seat, lean=14.0, arms=-72.0, flail=0.0, look=0.0, time=0.0):
        """The pawn's points and their normals astride a back turned `body` (forward = nose, up = back) with its hips at `seat`: in, inside and out in Unity's world."""
        up = np.array([0, 1.0, 0])
        ahead = body[:, 2] * [1, 0, 1]
        ahead /= np.linalg.norm(ahead)
        right = np.cross(up, ahead)
        turn = np.stack([right, up, ahead], 1)
        q = body @ turn.T
        a = np.degrees(np.arccos(np.clip((np.trace(q) - 1) / 2, -1, 1)))
        axis = np.array([q[2, 1] - q[1, 2], q[0, 2] - q[2, 0], q[1, 0] - q[0, 1]])
        tilt = about(axis, 0.8 * a) if a > 1e-3 else np.eye(3)
        at = seat + (self.at - self.at[0]) @ turn.T
        forward = lambda d: about(right, d)
        turned, now = [], []
        for i, p in enumerate(PARENT):
            out = np.sign((at[i] - at[0]) @ right)
            swing = flail * 28 * np.sin(time * 17 + i * 1.7)
            if i == 0:
                local = forward(lean * 0.4)
            elif i == 1:
                local = forward(lean * 0.6 + 8)
            elif i == 2:
                local = about(up, look) @ forward(-lean - 6)
            elif i in (3, 5):
                local = about(up, -out * 10) @ forward(arms + swing)
            elif i in (4, 6):
                local = forward(-16 + swing * 0.5)
            elif i in (7, 9):
                local = about(ahead, out * 55) @ forward(-38 + swing * 0.3)
            else:
                local = about(ahead, -out * 35) @ forward(48)
            turned.append(tilt @ local if p < 0 else turned[p] @ local)
            now.append(np.array(seat) if p < 0 else now[p] + turned[p] @ (at[i] - at[p]))
        A = np.array(turned) @ turn
        n = np.einsum("nb,bij,nj->ni", self.W, A, self.n)
        return np.einsum("nb,bij,nbj->ni", self.W, A, self.v[:, None] - self.at) + self.W @ np.array(now), n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)

    def stand(self, hips, ahead, over=0.0):
        """Upright with its hips there, looking `ahead` (Unity's world); over: tipped forward so many degrees about its middle."""
        up, ahead = np.array([0, 1.0, 0]), np.asarray(ahead, float) * [1, 0, 1] / np.linalg.norm(np.asarray(ahead, float) * [1, 0, 1])
        turn = np.stack([np.cross(up, ahead), up, ahead], 1)
        middle = np.array([0, 0.5, 0])
        A = about(turn[:, 0], over) @ turn
        return (self.v - middle) @ A.T + hips + middle - self.at[0], self.n @ A.T


class Sheets:
    """The bird's sheets with a strip of the pawn's colours beside them; joined() puts both into one mesh."""

    WIDE = 256

    def __init__(self, sheets):
        from quick2 import linear

        self.mips = []
        for k, m in enumerate(sheets.mips):
            w = self.WIDE >> k
            strip = np.zeros((m.shape[0], w, 8), np.float32)
            strip[..., 5], strip[..., 7] = 1, 0.42
            for i, c in enumerate(COLOURS):
                strip[i * m.shape[0] // 8 : (i + 1) * m.shape[0] // 8, :, :3] = linear(np.array(c) / 255)
            self.mips.append(np.ascontiguousarray(np.concatenate([m, strip], 1)))
        self.share = sheets.mips[0].shape[1] / self.mips[0].shape[1]

    def joined(self, bird, pawn, points):
        """bird: pose2.skin's (points, triangles, uv, corner normals); points: Pawn.sit's, in Unity's world."""
        v, f, uv, nn = bird
        p, n = (x @ WORLD.T for x in points)
        g = pawn.f[:, ::-1]  # (Unity's front side is the other way round)
        spot = np.stack([np.full(len(p), (self.share + 1) / 2), 1 - (pawn.colour + 0.5) / 8], 1)
        # (a hair's width of a slope in the uv, or the triangle has no directions along the sheet)
        jitter = np.array([[0, 0], [1e-4, 0], [0, 1e-4]])
        return (np.concatenate([v, p]), np.concatenate([f, g + len(v)]), np.concatenate([uv * [self.share, 1], spot[g] + jitter]), np.concatenate([nn, n[g]]))
