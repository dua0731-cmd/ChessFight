"""rm_bake_crocodile_clips.py - the crocodile's tested swim and hunt baked into Unity clips (R1121).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_bake_crocodile_clips.py
        -- [--sheet] [--no-verify]

Writes Crocodile_anim.fbx: the mesh and the rig as Crocodile_rig.fbx has them (the same export settings, the same rest
pose) plus one take per clip, AN_Crocodile_<act> (NLA strips: no "Crocodile rig|" in front). 30 fps. In place: the rig
object never moves; BridgeCrocodile carries the crocodile (its point and its yaw), the clips bend it.

  AN_Crocodile_Swim       a straight swim, one tail beat (59 frames + the closing one, 0.51 Hz), loop: for anywhere
                          off the loop (the way back to it after a hunt)
  AN_Crocodile_Swim_In    one whole loop of crocodiles 0 and 1 (the inner side: two left half turns), loop
  AN_Crocodile_Swim_Out   one whole loop of crocodiles 2 and 3 (the outer side: two right half turns), loop
                          The swim test's centre line run on the device's own loop (RoyalMenagerieTimes.Croc, ported
                          below: the bridge's arc, the lanes, the half turns), the body following it and bending at
                          most each joint's limit, the inner hind foot stroking in the turns. Play position =
                          the device's own u along the loop / its length, so the bends meet the turns where the mover
                          turns. A whole number of tail beats a loop (6 in, 9 out).
  AN_Crocodile_Hunt_R     the hunt test (rm_anim_crocodile_hunt.py) from Track's start, the deck on its right, to the
                          swim away after the death roll (3.8 s), play once
  AN_Crocodile_Hunt_L     the same mirrored: the deck on its left
                          The root keeps the test's pitch (rearing up, the dive) and roll (the sideways bite, the
                          death roll, about the trunk's own axis); its place and its yaw are taken out (the mover's).
                          Both start and end on AN_Crocodile_Swim's first frame (blended over 0.2 s in, 0.4 s out).
  AN_Crocodile_HuntDeep_R / _L / _R_Miss / _L_Miss  (12-22, third pass) the same four for a pawn rm_anim_crocodile_hunt
                          DEEP_IN (1.6 m) in from the deck's edge instead of SHALLOW_IN (1.0): it climbs further up
                          in the Lock's second half and steps its hands further in at the bite. Unity blends each with
                          its shallow one by how far in the ring is; the jaws' grip point per frame goes to Unity too
                          (rm_dump_hunt_path.py), so the ring and the bite are where the jaws close.
  AN_Crocodile_Hunt_R_Miss the same hunt when nobody is in the ring at the bite (12-22, the user's video review): the
  AN_Crocodile_Hunt_L_Miss same frames up to the bite (1.27 s), then the jaws shut on nothing, it pushes back off the
                          planks into the water, swings round to its left about its shoulders and swims off ahead at
                          1 m/s (3.4 s, play once; ends on AN_Crocodile_Swim's first frame) - rm_anim_crocodile_hunt
                          design_miss.
"""
import math
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "tiger"))
_argv = sys.argv
sys.argv = _argv[:_argv.index("--")] if "--" in _argv else _argv   # the test modules read their own options: none
import rm_anim_crocodile_swim as S           # noqa: E402
import rm_anim_crocodile_hunt as H           # noqa: E402
sys.argv = _argv
import rm_anim_lib as L                      # noqa: E402
import rm_clip_lib as C                      # noqa: E402

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix, Vector         # noqa: E402

OPT = {}
for _a in (_argv[_argv.index("--") + 1:] if "--" in _argv else []):
    _k, _, _v = _a.lstrip("-").partition("=")
    OPT[_k] = _v if _v else True

FBX_RIG = os.path.join(HERE, "Crocodile_rig.fbx")
FBX_OUT = os.path.join(HERE, "Crocodile_anim.fbx")
BAKE_BLEND = os.path.join(HERE, "rm_bake_crocodile_clips.blend")
SHEET = os.path.join(HERE, "stills", "croc_clips_sheet.png")
FPS = C.FPS

# ------------------------------------------------------------------ the device's loop (RoyalMenagerieTimes.cs, ported)
CZ, L2 = 54.0, 8.8
BRIDGE_END_B0, BRIDGE_END_B1, BRIDGE_END_R, BRIDGE_SAG, BRIDGE_W = 20.6, -4.6, 45.0, 1.2, 2.8
CROC_LANE0 = BRIDGE_W * 0.5 + 1.0
CROC_LANE1 = CROC_LANE0 + 1.6
CROC_TURN_R = (CROC_LANE1 - CROC_LANE0) * 0.5
CROC_V = 1.0


def _p(b, r, y=0.0):
    a = math.radians(b)
    return np.array((r * math.sin(a), y, CZ + r * math.cos(a)))


def _unit(v):
    return v / np.linalg.norm(v)


_UP = np.array((0.0, 1.0, 0.0))
_A, _B = _p(BRIDGE_END_B0, BRIDGE_END_R, L2), _p(BRIDGE_END_B1, BRIDGE_END_R, L2)
_M = (_A + _B) * 0.5
_U = _unit(_A - _M)
_IN_SIGN = 1.0 if np.dot(np.cross(_unit(_p(BRIDGE_END_B0, BRIDGE_END_R) - _p(BRIDGE_END_B1, BRIDGE_END_R)), _UP),
                         np.array((0.0, 0.0, CZ)) - (_p(BRIDGE_END_B0, BRIDGE_END_R) + _p(BRIDGE_END_B1, BRIDGE_END_R)) * 0.5) >= 0 else -1.0
_N = _unit(np.cross(_U, _UP)) * _IN_SIGN
_CHORD = np.linalg.norm(_A - _B)
BRIDGE_R = (_CHORD * _CHORD * 0.25 + BRIDGE_SAG * BRIDGE_SAG) / (2 * BRIDGE_SAG)
_O = _M + _N * (BRIDGE_SAG - BRIDGE_R)
_ARC_HALF = math.asin(_CHORD * 0.5 / BRIDGE_R)
BRIDGE_LEN = 2 * _ARC_HALF * BRIDGE_R


def bridge_at(along, side=0.0):
    a = _ARC_HALF - along / BRIDGE_R
    return _O + (_N * math.cos(a) + _U * math.sin(a)) * (BRIDGE_R + side)


def croc_stretch(k):
    half, end = BRIDGE_LEN * 0.5, (3.6 if k < 2 else 1.4)
    return (end, half - 0.9) if k % 2 == 0 else (half + 0.9, BRIDGE_LEN - end)


def croc_loop_length(k):
    a0, a1 = croc_stretch(k)
    return 2 * (a1 - a0 - 2 * CROC_TURN_R) + 2 * math.pi * CROC_TURN_R


def croc_at_u(k, u):
    """T.Croc's point for its own u along the loop (metres of `along` at CrocV; Unity x, y, z)."""
    a0, a1 = croc_stretch(k)
    side = 1.0 if k < 2 else -1.0
    straight, loop = a1 - a0 - 2 * CROC_TURN_R, croc_loop_length(k)
    u = u % loop
    mid, arc = (CROC_LANE0 + CROC_LANE1) * 0.5, math.pi * CROC_TURN_R
    if u < straight:
        along, off = a0 + CROC_TURN_R + u, CROC_LANE0
    elif u - straight < arc:
        w = (u - straight) / CROC_TURN_R
        along, off = a1 - CROC_TURN_R + CROC_TURN_R * math.sin(w), mid - CROC_TURN_R * math.cos(w)
    elif u - straight - arc < straight:
        along, off = a1 - CROC_TURN_R - (u - straight - arc), CROC_LANE1
    else:
        w = (u - 2 * straight - arc) / CROC_TURN_R
        along, off = a0 + CROC_TURN_R - CROC_TURN_R * math.sin(w), mid + CROC_TURN_R * math.cos(w)
    return bridge_at(along, side * off)


class DeviceLoop:
    """Crocodile k's loop in Blender's plan (Unity x -> X, Unity z -> Y: the same picture from above, a left turn
    stays a left turn), round its own middle; by the device's u and by the length along it."""
    def __init__(self, k, steps=40000):
        self.k = k
        self.length = croc_loop_length(k)
        a0, a1 = croc_stretch(k)
        straight, arc = a1 - a0 - 2 * CROC_TURN_R, math.pi * CROC_TURN_R
        self.us = np.linspace(0.0, self.length, steps + 1)
        pts = np.array([croc_at_u(k, u)[[0, 2]] for u in self.us])
        self.mid = pts[:-1].mean(axis=0)
        self.P = pts - self.mid
        self.S = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(self.P, axis=0), axis=1))])
        self.total = float(self.S[-1])
        self.arcs = [(self.s_of_u(straight), self.s_of_u(straight + arc)),
                     (self.s_of_u(2 * straight + arc), self.s_of_u(2 * straight + 2 * arc))]
        self.inner = "ik_foot_l" if k < 2 else "ik_foot_r"
        self.name = "In" if k < 2 else "Out"

    def at_u(self, u):
        u = u % self.length
        return Vector((float(np.interp(u, self.us, self.P[:, 0])), float(np.interp(u, self.us, self.P[:, 1])), 0.0))

    def s_of_u(self, u):
        n = math.floor(u / self.length)
        return n * self.total + float(np.interp(u - n * self.length, self.us, self.S))

    def _xy(self, s):
        s = s % self.total
        return Vector((float(np.interp(s, self.S, self.P[:, 0])), float(np.interp(s, self.S, self.P[:, 1])), 0.0))

    def at_s(self, s):
        p = self._xy(s)
        t = (self._xy(s + 0.01) - self._xy(s - 0.01)).normalized()
        return p, t

    def turning(self, s):
        s = s % self.total
        for s0, s1 in self.arcs:
            if s0 <= s <= s1:
                return (s - s0) / (s1 - s0)
        return 0.0


class StraightLine:
    length = None
    inner = None
    name = "Straight"

    def at_u(self, u):
        return Vector((0.0, -u, 0.0))

    def s_of_u(self, u):
        return u

    def at_s(self, s):
        return Vector((0.0, -s, 0.0)), Vector((0.0, -1.0, 0.0))

    def turning(self, s):
        return 0.0


# ------------------------------------------------------------------ the swim (rm_anim_crocodile_swim.pose_at on a given loop)
KEYED = ["root", "jaw"] + [s[0] for s in S.SEGMENTS] + list(S.FOLD)


def swim_basis(body, line, u, t, freq):
    S.path = line.at_s                       # Body.centre reads the module's path and FREQ
    S.FREQ = freq
    basis, pose = {}, {}
    p, pa = line.at_u(u), line.at_u(u + 0.05 * CROC_V)
    fwd = (pa - p).normalized()
    yaw = math.atan2(fwd.x, -fwd.y)
    basis["root"] = body.rest["root"].inverted() @ (Matrix.Translation(p) @ Matrix.Rotation(yaw, 4, "Z")) @ body.rest["root"]
    pose["root"] = body.fk_one("root", basis, pose)
    s = line.s_of_u(u)
    targets, bends = body.centre(s, t)
    j = body.rigid(targets)
    for nm, a, b in S.SEGMENTS:
        head, tail = j[a], j[b]
        fwd_body = (j[a - 1] - j[a]) if a > 0 else (j[0] - j[1])
        if nm.startswith("tail") or nm == "hips":
            fwd_body = head - tail
        fwd_body.z = 0.0
        left = Vector((-fwd_body.y, fwd_body.x, 0.0)).normalized()
        want = S.bone_frame(head, tail - head, left)
        par = body.parent[nm]
        if par not in pose:
            pose[par] = body.fk_one(par, basis, pose)
        basis[nm] = body.basis_for(nm, want, pose)
        pose[nm] = want
    k = line.turning(s + body.d[0])          # the snout's way into a half turn
    stroke = math.sin(math.pi * k) * max(0.0, math.sin(2 * math.pi * freq * t)) if 0.0 < k < 1.0 else 0.0
    sg = 1.0 if line.inner == "ik_foot_l" else -1.0
    for tgt, (ride, at, way) in S.FOLD.items():
        ride_m = pose[ride] @ body.rest[ride].inverted()
        pt, dr = at.copy(), way.copy()
        if tgt == line.inner and stroke > 0.0:
            out = Vector((S.STROKE_OUT.x * sg, S.STROKE_OUT.y, S.STROKE_OUT.z))
            pt = at.lerp(out, stroke)
            dr = way.lerp(Vector((0.6 * sg, 0.8, -0.2)), stroke)
        wp = ride_m @ pt
        wd = (ride_m.to_3x3() @ dr).normalized()
        left = (ride_m.to_3x3() @ Vector((1.0, 0.0, 0.0))).normalized()
        basis[tgt] = body.basis_for(tgt, S.bone_frame(wp, wd, left), pose)
    basis["root"] = Matrix.Identity(4)       # in place: the point and the yaw are the mover's
    return basis, max(abs(b) for b in bends)


SWIM_N = 59                                  # one tail beat: 59 frames, 0.508 Hz (the test's 0.512)
SWIM_FREQ = FPS / SWIM_N
BENDS = {}


def swim_clips(body):
    clips = []
    line = StraightLine()

    def straight(f):
        b, most = swim_basis(body, line, f / FPS, f / FPS, SWIM_FREQ)
        BENDS["AN_Crocodile_Swim"] = max(BENDS.get("AN_Crocodile_Swim", 0.0), most)
        return b
    clips.append(dict(name="AN_Crocodile_Swim", frames=list(range(SWIM_N + 1)), loop=True, bones=KEYED, basis=straight))
    for k in (0, 2):
        loop = DeviceLoop(k)
        beats = max(1, round(loop.length * S.FREQ))
        freq = beats / loop.length
        n = int(round(loop.length * FPS))
        name = "AN_Crocodile_Swim_" + loop.name
        C.log("%s: crocodile %d's loop %.4f m of u (%.4f m along the water, %.4f s), %d frames; %d beats, %.4f Hz; "
              "half turns at %.2f .. %.2f and %.2f .. %.2f m" % (name, k, loop.length, loop.total, loop.length / CROC_V,
                                                                  n, beats, freq, loop.arcs[0][0], loop.arcs[0][1],
                                                                  loop.arcs[1][0], loop.arcs[1][1]))

        def on_loop(f, loop=loop, freq=freq, n=n, name=name):
            u = f * loop.length / n
            b, most = swim_basis(body, loop, u, u / CROC_V, freq)
            BENDS[name] = max(BENDS.get(name, 0.0), most)
            return b
        clips.append(dict(name=name, frames=list(range(n + 1)), loop=True, bones=KEYED, basis=on_loop,
                          loop_length=loop.length))
    return clips


# ------------------------------------------------------------------ the hunt (rm_anim_crocodile_hunt.solve, in place)
U_END = 3.8                                  # the let-go at 3.23, the swim away; ends on the swim's first frame
U_MISS_END = H.U_MISS_END                    # the miss: swimming off ahead at 1 m/s
BLEND_IN, BLEND_OUT = 0.2, 0.4
HUNT = {}                                    # clip frame -> (bases, what the test's root did)
MISS = {}                                    # the same for the miss
HUNT_DEEP = {}                               # the same two for the deep bite (H.DEEP_IN)
MISS_DEEP = {}


def bake_hunt_raw(rig, miss=False, deep=False):
    out, end = ((MISS_DEEP if deep else MISS), U_MISS_END) if miss else ((HUNT_DEEP if deep else HUNT), U_END)
    H.set_depth(H.DEEP_IN if deep else H.SHALLOW_IN)
    H.MISS = miss
    hunt = H.Hunt(rig)
    H.SHIFT.clear()
    _, info = H.solve(hunt, H.U_DRAG - 1e-6, {}, 0.0)
    H.CACHE["bite_fb"] = dict(info["used"])
    _, info = H.solve(hunt, H.U_SPLASH - 1e-6, {}, 0.0)
    H.CACHE["splash"] = info["O_design"].copy()
    H.prepare_shift(hunt, end)                 # the catch's root jerks smoothed (12-22; nothing for the miss)
    rr = hunt.rest_root
    last, phase = {}, 0.0
    f0 = H.frame_of(0.0)
    for f in range(H.frame_of(end) + 1):
        u = H.U0 + f / H.RATE
        basis, info = H.solve(hunt, u, last, phase)
        phase += 2 * math.pi * info["q"].wave[1] / H.RATE
        last = info["targets"]
        if f >= f0 and (f - f0) % (H.RATE // FPS) == 0:
            q = info["q"]
            M = Matrix.Rotation(math.radians(-q.psi), 4, "Z") @ Matrix.Translation(-info["O_design"])
            basis["root"] = rr.inverted() @ M @ rr @ basis["root"]
            out[(f - f0) // (H.RATE // FPS)] = (basis, dict(u=u, O=info["O_design"].copy(), psi=q.psi, theta=q.theta,
                                                            phi=q.phi, jaw=q.jaw, miss=info["miss"],
                                                            grip=info["grip"].copy(), P1=info["P"][1].copy(),
                                                            P0=info["P"][0].copy()))
    H.MISS = False
    H.SHIFT.clear()
    H.set_depth(H.SHALLOW_IN)
    C.log("%s%s: %d frames kept (0 .. %.2f s of the test, every %dth of its %d keys a second)" % (
        "miss" if miss else "hunt", " (deep)" if deep else "", len(out), end, H.RATE // FPS, H.RATE))


def hunt_clips(body, sk):
    neutral, _ = swim_basis(body, StraightLine(), 0.0, 0.0, SWIM_FREQ)
    out = []
    for table, end, tag in ((HUNT, U_END, ""), (MISS, U_MISS_END, "_Miss"),
                            (HUNT_DEEP, U_END, "Deep"), (MISS_DEEP, U_MISS_END, "Deep_Miss")):
        n = int(round(end * FPS))
        deep, tag = tag.startswith("Deep"), tag[4:] if tag.startswith("Deep") else tag

        def weight(f, end=end):
            u = f / FPS
            return H.ease(u / BLEND_IN) * (1.0 - H.ease((u - (end - BLEND_OUT)) / BLEND_OUT))

        def right(f, table=table, weight=weight):
            return C.blend(neutral, table[f][0], weight(f), KEYED)

        def left(f, table=table, weight=weight):
            return C.blend(neutral, C.mirror_pose(sk, table[f][0], KEYED), weight(f), KEYED)
        hunt = "AN_Crocodile_HuntDeep" if deep else "AN_Crocodile_Hunt"
        out += [dict(name=hunt + "_R" + tag, frames=list(range(n + 1)), loop=False, bones=KEYED, basis=right),
                dict(name=hunt + "_L" + tag, frames=list(range(n + 1)), loop=False, bones=KEYED, basis=left)]
    return out


def root_table():
    """What the test's root did (the deck's edge at x = 0, the water at z = 0, y along the bridge) - the mover's part."""
    C.log("the test's root (taken out of the clips; x off the deck's edge, z over the water) and the pitch / roll kept:")
    rows = [("hunt", HUNT, u) for u in (0.0, 0.3, 0.6, 0.85, 1.05, 1.16, 1.27, 1.45, 1.7, 1.9, 2.1, 2.3, 2.6, 2.93, 3.23,
                                        3.5, 3.8)]
    rows += [("miss", MISS, u) for u in (1.27, 1.35, 1.5, 1.7, 2.05, 2.3, 2.5, 2.77, 3.0, 3.2, 3.4)]
    rows += [("deep", HUNT_DEEP, u) for u in (0.6, 0.85, 1.05, 1.16, 1.27, 1.45, 1.7, 2.1, 2.3, 2.93)]
    rows += [("deep miss", MISS_DEEP, u) for u in (1.27, 1.5, 2.05, 2.5, 3.0)]
    for what, table, u in rows:
        f = int(round(u * FPS))
        _, r = table[f]
        C.log(what + "  u %.2f: x %+.2f y %+.2f z %+.2f, yaw %+6.1f (taken out), pitch %+5.1f, roll %+6.1f, jaw %.2f, grip miss %.3f"
              ", grip (%+.2f %+.2f %+.2f)"
              % (r["u"], r["O"].x, r["O"].y, r["O"].z, r["psi"], r["theta"], r["phi"], r["jaw"], r["miss"],
                 r["grip"].x, r["grip"].y, r["grip"].z))


# ------------------------------------------------------------------ checks in Blender (the rig's IK on)
LIMBS = {"hand_l": ("forearm_l", "ik_hand_l"), "hand_r": ("forearm_r", "ik_hand_r"),
         "foot_l": ("shin_l", "ik_foot_l"), "foot_r": ("shin_r", "ik_foot_r")}


def mute_strips(rig, mute):
    for t in rig.animation_data.nla_tracks:
        t.mute = mute


def check(rig, clips):
    """The IK's reach (the forearm's / shin's end at its target) and the most sideways bend per clip."""
    sc = bpy.context.scene
    mute_strips(rig, True)
    for c in clips:
        C.assign(rig, bpy.data.actions[c["name"]])
        miss = {k: 0.0 for k in LIMBS}
        for f in c["frames"][::2]:
            sc.frame_set(f)
            for k, (bone, tgt) in LIMBS.items():
                miss[k] = max(miss[k], (rig.pose.bones[bone].tail - rig.pose.bones[tgt].head).length)
        C.log("%-24s IK reach misses (m): %s%s" % (c["name"], " ".join("%s %.3f" % kv for kv in miss.items()),
                                                    ("; most sideways bend %.1f deg" % BENDS[c["name"]])
                                                    if c["name"] in BENDS else ""))
    C.assign(rig, None)
    mute_strips(rig, False)


def sheet(rig, clips):
    sc = bpy.context.scene
    L.setup_workbench(480, 300, "TEXTURE", shadows=False)
    cam = L.look_camera(Vector((0.0, -0.1, 0.45)), (0.78, -0.50, 0.46), lens=62, dist=8.5, name="sheet")
    sc.camera = cam
    mute_strips(rig, True)
    by_name = {c["name"]: c for c in clips}
    shots = [("AN_Crocodile_Swim", 0), ("AN_Crocodile_Swim", 30)]
    for nm in ("AN_Crocodile_Swim_In", "AN_Crocodile_Swim_Out"):
        c = by_name[nm]
        k = 0 if nm.endswith("In") else 2
        a0, a1 = croc_stretch(k)
        straight = a1 - a0 - 2 * CROC_TURN_R
        u = straight + math.pi * CROC_TURN_R * 0.6          # the root past the middle of the first half turn
        shots.append((nm, int(round(u / c["loop_length"] * (len(c["frames"]) - 1)))))
    shots += [("AN_Crocodile_Hunt_R", int(round(u * FPS))) for u in (0.3, 0.85, 1.2, 1.6, 2.2, 2.6, 3.1)]
    shots.append(("AN_Crocodile_Hunt_L", int(round(1.2 * FPS))))
    shots += [("AN_Crocodile_Hunt_R_Miss", int(round(u * FPS))) for u in (1.35, 1.7, 2.3, 2.8)]
    shots += [("AN_Crocodile_HuntDeep_R", int(round(u * FPS))) for u in (0.85, 1.2, 1.6, 2.2)]
    os.makedirs(os.path.join(HERE, "stills", "work"), exist_ok=True)
    paths = []
    for i, (nm, f) in enumerate(shots):
        C.assign(rig, bpy.data.actions[nm])
        sc.frame_set(f)
        paths.append(L.shoot(os.path.join(HERE, "stills", "work", "croc_clip_%02d.png" % i)))
    L.sheet(paths, 4, SHEET)
    C.assign(rig, None)
    mute_strips(rig, False)
    bpy.data.objects.remove(cam)
    C.log("sheet", SHEET, "in order:", ", ".join("%s %d" % (nm[13:], f) for nm, f in shots))


def main():
    bpy.ops.wm.open_mainfile(filepath=S.RIG_BLEND)
    rig, low = bpy.data.objects["Crocodile rig"], bpy.data.objects["Crocodile"]
    C.log("objects in the rig file:", [o.name for o in bpy.data.objects])
    C.prepare(rig)
    body = S.Body(rig)
    sk = C.Skeleton(rig)
    err, who = C.symmetry_error(sk)
    C.log("rest pose against its mirror: at most %.4f (%s)" % (err, who))
    C.log("bridge: arc radius %.3f m, length %.3f m (the device's: in sign %+.0f)" % (BRIDGE_R, BRIDGE_LEN, _IN_SIGN))
    clips = swim_clips(body)
    bake_hunt_raw(rig)
    bake_hunt_raw(rig, miss=True)
    bake_hunt_raw(rig, deep=True)
    bake_hunt_raw(rig, miss=True, deep=True)
    root_table()
    clips += hunt_clips(body, sk)
    C.bake(rig, clips)
    C.export_like_rig(rig, low, FBX_OUT)
    check(rig, clips)
    if "sheet" in OPT:
        sheet(rig, clips)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=BAKE_BLEND, copy=True)
    C.log("saved", BAKE_BLEND)
    if "no-verify" not in OPT:
        C.verify(FBX_RIG, FBX_OUT, clips, ends_like={nm: ("AN_Crocodile_Swim", 0) for nm in (
            "AN_Crocodile_Hunt_R", "AN_Crocodile_Hunt_L", "AN_Crocodile_Hunt_R_Miss", "AN_Crocodile_Hunt_L_Miss",
            "AN_Crocodile_HuntDeep_R", "AN_Crocodile_HuntDeep_L", "AN_Crocodile_HuntDeep_R_Miss",
            "AN_Crocodile_HuntDeep_L_Miss")})


if __name__ == "__main__":
    main()
