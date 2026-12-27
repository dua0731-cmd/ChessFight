"""Collects triangles, materials and textures and hands them to the renderer (pt)."""

import os
import struct
import subprocess

import numpy as np
from paths import HERE, WORK
from paths import out as outfile
from PIL import Image


def renderer():
    """the built renderer; built on first use and after every change of pt.cpp"""
    src, exe = os.path.join(HERE, "pt.cpp"), os.path.join(WORK, "pt")
    if not os.path.exists(exe) or os.path.getmtime(exe) < os.path.getmtime(src):
        subprocess.run(["g++", "-O3", "-march=native", "-ffast-math", "-std=c++17", "-pthread", src, "-o", exe], check=True)
    return exe


class Scene:
    def __init__(self):
        self.P, self.N, self.C, self.UV, self.TM, self.M, self.T, self.tn = [], [], [], [], [], [], [], {}

    def tex(self, path, srgb=True, size=None, cut=False):
        k = (path if isinstance(path, str) else id(path), srgb)
        if k in self.tn:
            return self.tn[k]
        im = Image.open(path) if isinstance(path, str) else Image.fromarray(path)
        a = np.asarray(im.getchannel("A")) if (cut and im.mode == "RGBA") else None
        im = im.convert("RGB")
        if size:
            im = im.resize((size, size), Image.LANCZOS)
        self.T.append((im.width, im.height, int(srgb) | (2 if a is not None else 0), np.asarray(im, np.uint8), a))
        self.tn[k] = len(self.T) - 1
        return self.tn[k]

    def mat(self, rough=0.7, spec=0.6, metal=0.0, emit=0.0, tex=-1, ntex=-1, nscale=1.0, plainb=0.0):
        self.M.append((rough, spec, metal, emit, tex, ntex, nscale, plainb))
        return len(self.M) - 1

    def add(self, P, tri, m, color=(1, 1, 1), N=None, UV=None, C=None):
        """P (n,3), tri (k,3) into P; N/C/UV per vertex (n) or per corner (k,3,..). color linear."""
        P = np.asarray(P, np.float32)
        tri = np.asarray(tri)
        if len(tri) == 0:
            return
        p = P[tri]
        if N is None:
            n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
            n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
            n = np.repeat(n[:, None], 3, 1)
        else:
            N = np.asarray(N, np.float32)
            n = N if N.ndim == 3 else N[tri]
        if C is None:
            c = np.broadcast_to(np.asarray(color, np.float32), p.shape)
        else:
            C = np.asarray(C, np.float32)
            c = C if C.ndim == 3 else C[tri]
        if UV is None:
            u = np.zeros((len(tri), 3, 2), np.float32)
        else:
            UV = np.asarray(UV, np.float32)
            u = UV if UV.ndim == 3 else UV[tri]
        self.P.append(p)
        self.N.append(n.astype(np.float32))
        self.C.append(np.ascontiguousarray(c, np.float32))
        self.UV.append(u.astype(np.float32))
        self.TM.append(np.full(len(tri), m, np.int32))

    def tris(self):
        return sum(len(t) for t in self.TM)

    def render(
        self,
        out,
        eye,
        target,
        fov=45,
        size=(1600, 900),
        spp=48,
        bounce=3,
        passes=4,
        sun=(-0.55, 0.62, -0.55),
        sunc=(3.6, 3.15, 2.55),
        sunr=0.012,
        top=(0.10, 0.30, 0.82),
        hor=(0.62, 0.80, 1.05),
        gnd=(0.45, 0.40, 0.34),
        clouds=0.55,
        expo=1.0,
        fogd=0.0,
        fogc=(0.70, 0.84, 1.0),
        seed=3.0,
        sky=None,
        skyrot=0.0,
        skygain=1.0,
        seegain=1.0,
        grade=False,
        fill=(0, 1, 0),
        fillc=(0, 0, 0),
        ss=2,
    ):
        """ss: drawn that many times larger with as many rays in all, then brought down: clean edges"""
        size, spp, passes = (size[0] * ss, size[1] * ss), max(2, -(-spp // (ss * ss))), passes + (ss > 1)
        f = out + ".bin"
        with open(f, "wb") as h:
            h.write(struct.pack("<8i", size[0], size[1], spp, bounce, self.tris(), len(self.M), len(self.T), passes))
            g = [*eye, *target, fov, *sun, *sunc, sunr, *top, *hor, *gnd, clouds, expo, fogd, *fogc, seed, seegain, float(grade), *fill, *fillc]
            h.write(np.array(g + [0.0] * (40 - len(g)), np.float32).tobytes())
            for L in (self.P, self.N, self.C, self.UV):
                h.write(np.concatenate(L).astype(np.float32).tobytes())
            h.write(np.concatenate(self.TM).tobytes())
            for m in self.M:
                h.write(struct.pack("<4f2i2f", *m[:4], *m[4:6], *m[6:]))
            for w, hh, s, d, a in self.T:
                h.write(struct.pack("<3i", w, hh, s))
                h.write(d.tobytes())
                if a is not None:
                    h.write(a.tobytes())
            if sky is not None:
                h.write(struct.pack("<2i2f", sky.shape[1], sky.shape[0], skyrot, skygain))
                h.write(sky.astype(np.float32).tobytes())
        subprocess.run([renderer(), f, out + ".ppm"], check=True)
        im = Image.open(out + ".ppm")
        im = im.reduce(ss) if ss > 1 else im
        im.save(out + ".png")
        os.remove(f)
        os.remove(out + ".ppm")
        return im

    def cast(self, O, D):
        """rays -> (t or -1, triangle index in order of adding, u, v)"""
        tmp = outfile("cast")
        O = np.asarray(O, np.float32).reshape(-1, 3)
        D = np.broadcast_to(np.asarray(D, np.float32), O.shape)
        with open(tmp + ".bin", "wb") as h:
            h.write(struct.pack("<8i", 1, 1, 1, 0, self.tris(), len(self.M), 0, 0))
            h.write(np.zeros(40, np.float32).tobytes())
            for L in (self.P, self.N, self.C, self.UV):
                h.write(np.concatenate(L).astype(np.float32).tobytes())
            h.write(np.concatenate(self.TM).tobytes())
            for m in self.M:
                h.write(struct.pack("<4f2i2f", *m[:4], -1, -1, *m[6:]))
        with open(tmp + ".rays", "wb") as h:
            h.write(struct.pack("<i", len(O)))
            h.write(np.concatenate([O, D], 1).astype(np.float32).tobytes())
        subprocess.run([renderer(), tmp + ".bin", "-rays", tmp + ".rays", tmp + ".hits"], check=True)
        r = np.fromfile(tmp + ".hits", np.float32).reshape(-1, 4)
        return r[:, 0], r[:, 1].astype(int), r[:, 2], r[:, 3]
