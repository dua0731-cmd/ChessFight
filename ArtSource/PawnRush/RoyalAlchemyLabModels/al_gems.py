"""Royal alchemy lab (R1122): crystals and broken stones as the sheet paints them (A05), 2026-12-29 (the user: "보석 재질이랑 모양이
마음에 안들어 시트처럼 더 다듬어봐").

A heap is convex solids sunk into one another. Every visible face gets its own place in one picture (textures/<name>.png), and each
pixel is painted knowing where it is: the light on its face, clouds and veins inside the stone, the thin bright line along an edge and
its soft glow, the light in the heap's heart. The colours are the sheet's own, measured from dark to light (RAMPS). paint() keeps the picture until
the heap or this file changes.
"""
import hashlib, math, os
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SIZE, PAD = 2048, 4
AT = (0, .10, .25, .50, .75, .90, 1.0)
RAMPS = {"AL_Cinnabar": ("4E0A0C", "741214", "8F191A", "AC2422", "D23E3B", "F36C65", "FFB4A6"), "AL_Sulphur": ("7C4E04", "AC7405", "D09407", "EBB20E", "FACF37", "FDE258", "FFF6A8"),
         "AL_Ore": ("232126", "34323A", "45434B", "5A5861", "6C6A74", "7E7C86", "9A98A2"), "AL_SaltCrystal": ("9C8B90", "B4A3A6", "CBBABC", "DCCECE", "E9DEDE", "F3EBEB", "FFFAF8")}
LIT = {"AL_Cinnabar": .42, "AL_Sulphur": .46, "AL_Ore": .85, "AL_SaltCrystal": .42}               # how much of the room's: the picture holds light and shade already
LIGHT = np.array((-.36, -.36, .86))
OWN = {"AL_Cinnabar": .50, "AL_Sulphur": .42, "AL_Ore": .10, "AL_SaltCrystal": .42}                 # the light it has of its own


def lattice(seed):
    return np.random.default_rng(seed).random((32, 32, 32)).astype(np.float32)


GRID = [lattice(900 + i) for i in range(3)]


def noise(p, g):
    i = np.floor(p).astype(int)
    f = p - i
    f = f * f * (3 - 2 * f)
    out = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                w = (f[:, 0] if a else 1 - f[:, 0]) * (f[:, 1] if b else 1 - f[:, 1]) * (f[:, 2] if c else 1 - f[:, 2])
                out = out + w * g[(i[:, 0] + a) % 32, (i[:, 1] + b) % 32, (i[:, 2] + c) % 32]
    return out


def fbm(p, g, n=4):
    s, k, t = 0, 1.0, 0.0
    for o in range(n):
        s, t, k, p = s + k * noise(p, g), t + k, k * .5, p * 2.03 + 7.3
    return s / t


class Heap:
    def __init__(self, back):
        self.back, self.solids = back, []

    def add(self, planes, small=False):
        """[(normal, distance)]; small: left out of the far model."""
        n = [(np.array(a, float) / np.linalg.norm(a), d / np.linalg.norm(a)) for a, d in planes]
        self.solids.append((n, small))

    def faces(self, cut):
        """[(solid, normal, polygon, which edges are real)], without what is buried in another solid, under the shelf or at the wall."""
        out = []
        for k, (planes, _) in enumerate(self.solids):
            stop = [(np.array((0, 0, -1.0)), 0.0), (np.array((0, 1.0, 0)), self.back)]
            for i, q in cut(planes + stop):
                if i >= len(planes):
                    continue
                q = np.array(q)
                hidden = False
                for j, (other, _) in enumerate(self.solids):
                    if j != k and all((q @ n).max() < d - 1e-4 for n, d in other):
                        hidden = True
                        break
                if hidden:
                    continue
                r = np.roll(q, -1, 0)
                real = ~(((np.abs(q[:, 2]) < 1e-4) & (np.abs(r[:, 2]) < 1e-4)) | ((np.abs(q[:, 1] - self.back) < 1e-4) & (np.abs(r[:, 1] - self.back) < 1e-4)))
                out.append((k, planes[i][0], q, real))
        return out


def lay(faces):
    """Every face flat into the picture: [(origin, along, up, x, y, width, height in pixels)], pixels a metre."""
    flat = []
    for _, n, q, _ in faces:
        e = np.roll(q, -1, 0) - q
        u = e[np.argmax(np.linalg.norm(e, axis=1))]
        u = u / np.linalg.norm(u)
        v = np.cross(n, u)
        a, b = q @ u, q @ v
        flat.append((u, v, a.min(), b.min(), np.ptp(a), np.ptp(b)))

    def shelves(k):
        spots, x, y, tall = {}, 0, 0, 0
        for i in sorted(range(len(flat)), key=lambda i: -flat[i][5]):
            w, h = int(math.ceil(flat[i][4] * k)) + 2 * PAD, int(math.ceil(flat[i][5] * k)) + 2 * PAD
            if x + w > SIZE:
                x, y, tall = 0, y + tall, 0
            if w > SIZE or y + h > SIZE:
                return None
            spots[i] = (x, y, w, h)
            x, tall = x + w, max(tall, h)
        return spots
    lo, hi = 20.0, 900.0
    for _ in range(16):
        mid = (lo + hi) / 2
        lo, hi = (mid, hi) if shelves(mid) else (lo, mid)
    return flat, shelves(lo), lo


def paint(names, faces, flat, spots, k, heart, line, clouds, shade):
    """One picture a name, all from the same strokes."""
    paths = [os.path.join(HERE, "textures", n + ".png") for n in names]
    mark = os.path.join(HERE, "textures", names[0] + ".key")
    h = hashlib.md5(open(__file__, "rb").read() + repr((names, heart, line, clouds, shade)).encode() + b"".join(np.round(f[2], 4).tobytes() for f in faces)).hexdigest()
    if all(os.path.exists(p) for p in paths) and os.path.exists(mark) and open(mark).read() == h:
        return [bpy.data.images.load(p, check_existing=True) for p in paths]
    v_, warm = np.full((SIZE, SIZE), .3, np.float32), np.zeros((SIZE, SIZE), np.float32)
    sun = LIGHT / np.linalg.norm(LIGHT)
    for i, (solid, n, q, real) in enumerate(faces):
        u, v, a0, b0, _, _ = flat[i]
        x, y, w, tall = spots[i]
        s, t = np.meshgrid((np.arange(w) - PAD + .5) / k + a0, (np.arange(tall) - PAD + .5) / k + b0)
        s, t = s.ravel(), t.ravel()
        p = np.outer(s, u) + np.outer(t, v) + n * float(q[0] @ n)
        rnd = np.random.default_rng(solid * 7919 + int(abs(n @ (31.7, 57.1, 91.3)) * 1000))
        near, shine = np.full(len(s), 9.0), np.zeros(len(s))
        c = np.stack((q @ u, q @ v), 1)
        for e in range(len(q)):
            if not real[e]:
                continue
            a, b = c[e], c[(e + 1) % len(q)]
            d = (b - a) / max(1e-9, np.linalg.norm(b - a))
            dist = np.abs((s - a[0]) * -d[1] + (t - a[1]) * d[0])
            m = np.round((q[e] + q[(e + 1) % len(q)]) * 50)
            much = .55 + .45 * (abs(math.sin(m @ (12.99, 78.23, 37.72))) ** .8)               # the same on both faces of the edge
            shine = np.where(dist < near, much, shine)
            near = np.minimum(near, dist)
        cloud = fbm(p * 2.3 + solid * 3.1, GRID[0], 5)
        fine = fbm(p * 8.0 + solid * 1.7, GRID[1], 4)
        streak = np.abs(fbm(p * (3.4, 3.4, 2.2) + 11 + solid * 5.3, GRID[2], 4) - .5)                # short light marks
        bend = (fbm(p * 2.2 + 31 + solid, GRID[2], 3) - .5) * .30
        crack = np.full(len(s), 9.0)                                                              # nearly straight cracks through the solid
        way = np.random.default_rng(solid * 131 + 7)
        mid = q.mean(0)
        for _ in range(5):
            w3 = way.normal(size=3)
            w3 /= np.linalg.norm(w3)
            crack = np.minimum(crack, np.abs((p - mid) @ w3 + way.uniform(-.7, .7) + bend))
        lit = float(max(0, n @ sun))
        z = shade[0] + shade[1] * lit + rnd.uniform(-.05, .05) + clouds * ((cloud - .5) * 2.1 + (fine - .5) * .8)
        z += .30 * np.exp(-(crack / .008) ** 2) * np.clip((fine - .42) * 6, 0, 1) + .07 * np.exp(-crack / .05)
        z += .16 * np.exp(-(streak / .020) ** 2) * np.clip((cloud - .46) * 7, 0, 1)
        z += shine * (.17 * np.exp(-near / .11) + .10 * np.exp(-near / .035))
        rough = np.clip(.80 + (fine - .5) * 2.4, .35, 1)
        edge = np.clip(1.35 - near / (line * (.75 + .7 * shine)), 0, 1) * shine * rough
        z = z + (1.0 - z) * np.clip(edge * 1.05, 0, .96)
        g = np.exp(-(((p - np.array(heart[0])) / np.array(heart[1])) ** 2).sum(1)) * (.55 + .9 * cloud)
        z = z + heart[2] * g
        v_[y:y + tall, x:x + w] = z.reshape(tall, w)
        warm[y:y + tall, x:x + w] = (g * (1 - .75 * edge)).reshape(tall, w)
    out = []
    for name, path in zip(names, paths):
        ramp = np.array([[int(c[j:j + 2], 16) for j in (0, 2, 4)] for c in RAMPS[name]], np.float32) / 255
        rgb = np.stack([np.interp(v_, AT, ramp[:, j]) for j in range(3)], -1)
        if name == "AL_Cinnabar":
            rgb = rgb + (np.array((1.0, .16, .06), np.float32) - rgb) * np.clip(warm * 1.0, 0, .85)[..., None]
        img = bpy.data.images.new(name, SIZE, SIZE)
        img.pixels.foreach_set(np.concatenate([np.clip(rgb, 0, 1), np.ones((SIZE, SIZE, 1), np.float32)], -1).astype(np.float32).ravel())
        img.filepath_raw, img.file_format = path, "PNG"
        img.save()
        out.append(img)
    open(mark, "w").write(h)
    return out


def material(name, img):
    """The picture lit by the room, and by itself, in the crevices' shade."""
    if name in bpy.data.materials:
        return
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    p = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    pic, at, mul = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeAttribute"), nt.nodes.new("ShaderNodeVectorMath")
    pic.image, at.attribute_name, mul.operation = img, "Color", "MULTIPLY"
    nt.links.new(pic.outputs["Color"], mul.inputs[0])
    nt.links.new(at.outputs["Color"], mul.inputs[1])
    room = nt.nodes.new("ShaderNodeVectorMath")
    room.operation = "SCALE"
    room.inputs["Scale"].default_value = LIT[name]
    nt.links.new(mul.outputs[0], room.inputs[0])
    nt.links.new(room.outputs[0], p.inputs["Base Color"])
    nt.links.new(mul.outputs[0], p.inputs["Emission Color"])
    p.inputs["Emission Strength"].default_value = OWN[name]
    p.inputs["Roughness"].default_value, p.inputs["Specular IOR Level"].default_value = .38, .06


def mesh(m, heap, cut, names, heart, line=.013, clouds=.32, shade=(.12, .46)):
    """The heap into m, its picture and materials made. The far model leaves out the small solids."""
    faces = heap.faces(cut)
    flat, spots, k = lay(faces)
    for name, img in zip(names, paint(names, faces, flat, spots, k, heart, line, clouds, shade)):
        material(name, img)
    for i, (solid, n, q, _) in enumerate(faces):
        if m.lo and heap.solids[solid][1]:
            continue
        u, v, a0, b0, _, _ = flat[i]
        x, y, _, _ = spots[i]
        m.poly([tuple(p) for p in q], [n] * len(q), [(((p @ u - a0) * k + PAD + x) / SIZE, ((p @ v - b0) * k + PAD + y) / SIZE) for p in q], names[0])
    return k
