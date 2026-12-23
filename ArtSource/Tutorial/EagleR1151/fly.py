"""A flight to look at: python fly.py <build folder> <frames folder> <first> <last> <step> [fps] [whole]     (whole: the second eagle, Whole/)

What the code in the game will do, done here first: the beats with the hand behind the arm, the feathers bent by the air
(each lags by its own time, the outer ones the most), a glide with a bank, the head kept level and on its way.
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import pose as Q
from shapes import V, lerp, smooth, turn


class Flight:
    """The state that is carried from frame to frame: the wing beat's phase, the feathers' bend, the tail's and neck's lag."""

    def __init__(self):
        self.phase = 0.0
        out = {n: float(np.clip((91.0 - q[2]) / 82.0, 0, 1)) for n, q in Q.FLIGHT.items()}      # (0 by the body, 1 the wing's tip)
        # how late a feather follows the load on the wing, s: the inner ones at once, the tips behind
        self.lag = {n: .05 + .16 * x for n, x in out.items()}
        self.bend = {n: 5.0 + 20.0 * x for n, x in out.items()}
        self.flex = {s: {n: 0.0 for n in out} for s in "LR"}
        self.tail = self.yaw = self.head = 0.0
        self.sway = 0.0
        self.rise = 0.0

    def step(self, dt, beat_w, rate, bank, turn_, climb, look=0.0, face=None):
        """beat_w 0..1 how much it beats; rate beats a second; bank, turn (degrees; degrees a second); climb -1..1."""
        self.phase += rate * dt
        b = Q.Bird()
        Q.glide(b, air=np.sin(self.phase * 6.28 * .5) * (1 - beat_w))
        up, nod = Q.beat(b, self.phase, beat_w, mid=6 + 4 * max(0, climb), reach=30 + 6 * max(0, climb))
        load = b["load"] - .22 * (1 - beat_w)                      # (gliding: the air holds the feathers up a little)
        for s, sg in (("L", 1), ("R", -1)):
            here = load - .10 * bank / 30 * sg
            f = self.flex[s]
            for n in f:
                f[n] += (-here * self.bend[n] - f[n]) * (1 - np.exp(-dt / self.lag[n]))
            b["flex" + s] = dict(f)
        # banked: the lower wing a little drawn in, the higher one reaching
        k = bank / 30.0
        b["raiseL"] += -3 * k
        b["raiseR"] += 3 * k
        b["twistL"], b["twistR"] = 3 * k, -3 * k
        b["elbowL"], b["elbowR"] = -6 * max(0, -k), -6 * max(0, k)
        # the tail steers and lags the body
        a = 1 - np.exp(-dt / .18)
        self.tail += (nod * 1.6 - 5 * climb - self.tail) * a
        self.yaw += (turn_ * .35 - self.yaw) * a
        b["tailPitch"], b["tailYaw"], b["tailRoll"] = self.tail, self.yaw, bank * .35
        b["tailSpread"] = 1.2 + 2.2 * (1 - beat_w) + 1.6 * abs(k)
        b["tailCup"] = 2.0
        Q.legs(b, "tucked")
        b["toes"] = 35
        pitch = -7 * climb + nod
        # the head keeps the horizon and looks where it goes
        a = 1 - np.exp(-dt / .10)
        self.head += (turn_ * .45 + look - self.head) * a
        b["neckYaw"], b["headYaw"] = self.head * .45, self.head * .55
        b["neckPitch"], b["headPitch"] = -pitch * .5, -pitch * .5
        b["headRoll"] = -bank * .8
        b["crest"] = 4 + 5 * beat_w * max(0, -b["load"]) + 3 * np.sin(self.phase * 11)
        for q, val in (face or {}).items():
            b[q] = val
        self.rise = up
        body = turn(V(0, 1, 0), bank) @ turn(V(1, 0, 0), pitch)
        return b, body, up


def script(t):
    """The flight's own story over 8 s: strong beats, one long glide with a bank to its left, beats again."""
    beat_w = 1 - float(smooth(2.7, 3.3, t)) * (1 - float(smooth(6.0, 6.5, t)))
    rate = 1 / 1.05
    bank = -22 * float(smooth(3.0, 3.9, t)) * (1 - float(smooth(5.4, 6.3, t)))
    turn_ = bank * .9
    climb = .5 * float(smooth(0, .4, t)) * (1 - float(smooth(2.5, 3.2, t))) - .25 * float(smooth(3.3, 4.2, t)) * (1 - float(smooth(5.4, 6.2, t))) + .4 * float(smooth(6.2, 6.9, t))
    look = 0.0
    # a blink now and then
    lid = 0.0
    for c in (1.35, 4.35, 7.1):
        lid = max(lid, 1 - abs(t - c) / .09)
    return beat_w, rate, bank, turn_, climb, look, {"lid": 62 * max(0, lid), "under": 14 * max(0, lid)}


KEYS = ((0.0, -48, 1.1), (2.4, -66, .7), (3.9, -24, 1.7), (5.7, -14, 1.5), (8.2, -78, 1.0))   # s, degrees round it (0 ahead, -90 its right side), m up


def camera_at(t, B):
    """Beside it for the beats, ahead of it for the glide (a wing seen from its tip is a stump): (eye, at, lens)."""
    for (t0, a0, h0), (t1, a1, h1) in zip(KEYS, KEYS[1:]):
        if t <= t1:
            break
    x = float(smooth(t0, t1, t))
    a, h, r = np.radians(lerp(a0, a1, x)), lerp(h0, h1, x), 6.4
    return (r * np.sin(a), -r * np.cos(a), h), (0, 0, .12), 37


if __name__ == "__main__":
    import bpy
    from rlib import studio, camera, shoot
    from look3 import fast
    folder, out, first, last, step = sys.argv[1], sys.argv[2], *map(int, sys.argv[3:6])
    fps = int(sys.argv[6]) if len(sys.argv) > 6 else 24
    if "whole" in sys.argv[7:]:
        sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "Whole"))
        import whole_gen
        whole_gen.pieces()                                     # (its medal's bone hangs where the collar is)
        Q.use(whole_gen)
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(folder, "TU_Eagle.blend"))
    s = studio((960, 540), 8, sun=3.0, strength=.85)
    s.render.image_settings.file_format = "JPEG"
    bird = bpy.data.objects["TU_Eagle_Rig"]
    fl, SUB = Flight(), 4
    for i in range(last + 1):
        t = i / fps
        for k in range(SUB):
            b, body, up = fl.step(1 / fps / SUB, *script(t + (k + 1 - SUB) / fps / SUB))
        if i < first or (i - first) % step:
            continue
        D, P = Q.solve(b, body)
        fast(bird, D, P)
        bird.location = (0, 0, up * 1.2)
        e, a, l = camera_at(t, None)
        camera(e, a, l)
        f = os.path.join(out, f"f{i:04d}.jpg")
        s.render.filepath = f
        s.render.image_settings.quality = 90
        bpy.ops.render.render(write_still=True)
