"""rm_bake_orangutan_clips.py - the orangutan's hands (beat ⑥ "which hand?") baked into Unity clips (R1121, the
production session 12-21: the user "일단 유니티에 동물 다 넣어줘").

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_bake_orangutan_clips.py
        -- [--sheet] [--no-verify] [--only=<clip,...>]

Writes Orangutan_anim.fbx: the mesh and the rig as Orangutan_rig.fbx has them (= Unity's RM_A_Orangutan.fbx: the same
export settings, the same rest pose, so the same Humanoid avatar takes these clips) plus one take per clip, NLA strips
(no "Orangutan_rig|" in front), 30 fps, all sat in place (the rig object never moves):

  AN_Orangutan_Idle                 4.0 s loop    both palms held out on its step, breathing, eyes on its palms
  AN_Orangutan_Trip_<R|L>_<Up|Down> 5.7 s once    hand R (= device hand 0) or L (hand 1) carries its rider a step up
                                                  (to its right) or a step down (to its left): HandTrip's times and
                                                  HandPath's shape, the other palm held still at home
  AN_Orangutan_Scratch_<R|L>        5.7 s loop    the wrong hand withdrawn onto its head, scratching in two bouts
                                                  (3 rubs, rest, 2 rubs, rest), the other palm at home
  AN_Orangutan_Trip_<R|L>_Up_Scratch<L|R>  5.7 s  the right hand's trip while the wrong one scratches: the trunk, the
                                                  head and the carrying arm frame for frame those of Trip_<R|L>_Up,
                                                  so the two blend (the withdrawal, 0.8 s) arm only

Where the palms are: this model's arms reach about 2.7 m ahead (NOTES.md 2단계); the grey box's palms are 5.1 / 11.1 m
ahead, its drops 8.7 m. The clips use a stand-in within reach (HOME, DROP below) and NOTES.md "Unity 클립" lists how far
each is from the device's own points. The trunk bends, turns and leans only as far as both arms need (a table of
shoulder places, the least effort that reaches), smoothed in time.
"""
import json
import math
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), "tiger"))
import rm_anim_orangutan as RO               # noqa: E402
import rm_clip_lib as C                      # noqa: E402

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Vector                 # noqa: E402

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OPT = {}
for _a in ARGV:
    _k, _, _v = _a.lstrip("-").partition("=")
    OPT[_k] = _v if _v else True

FBX_RIG = RO.FBX
FBX_OUT = os.path.join(HERE, "Orangutan_anim.fbx")
SHEET = os.path.join(HERE, "stills", "orangutan_clips_sheet.png")
NUMBERS = os.path.join(HERE, "stills", "orangutan_clips_numbers.json")
FPS = 30
TRIP, TRIP_N = RO.TRIP, RO.TRIP_FRAMES       # 5.7 s, 171 frames (+ the closing one)
IDLE, IDLE_N = 4.0, 120
SCRATCH, SCRATCH_N = RO.TRIP, RO.TRIP_FRAMES
RUB = SCRATCH / 8                            # 0.7125 s a rub: eight to the loop, so a trip's scratching ends in phase
BOUTS = ((0.0, 3), (5 * RUB, 2))             # (start, rubs): rubbing 0-3, resting 3-5, rubbing 5-7, resting 7-8
RUB_AMP = .12                                # m along the head, forward and back

# The stand-in places (model frame: it faces -Y, its right is -X): its palms on its own step 2.5 m ahead 1.45 m out;
# the step up on its right (the device: hand 0 = its right, the next step up toward the smaller bearing = its right),
# the step down on its left; each drop's palm wholly on that step.
HOME = {"r": Vector((-1.45, -2.5, 0.0)), "l": Vector((1.45, -2.5, 0.0))}
DROP = {"Up": Vector((-3.2, -1.8, 1.1)), "Down": Vector((3.1, -1.8, -1.1))}
# a hand carrying across its body (the left hand up, the right hand down) cannot reach those: it sets its rider down
# just past the step's near edge instead (the palm's middle 0.35 m onto the step, so the rider stands wholly on it)
CROSS = {("l", "Up"): Vector((-2.75, -2.1, 1.1)), ("r", "Down"): Vector((2.65, -2.1, -1.1))}


def drop_for(carry, dname):
    return CROSS.get((carry, dname), DROP[dname])
EDGE = (-2.4, 2.3)                           # its own step's sides
STEP = 1.1
NEUTRAL = Vector((0.0, -4.0, 1.2))           # where it looks while it waits: just past its palms
SIDE = {"l": 1, "r": -1}
OTHER = {"l": "r", "r": "l"}
CHAIN = ["upperarm_%s", "lowerarm_%s", "hand_%s"] + ["%s_%s_%%s" % (g, k) for g in RO.FINGERS for k in ("01", "02", "03")]


def floor_z(P):
    P = np.atleast_2d(P)
    return np.where(P[:, 0] < EDGE[0], STEP, np.where(P[:, 0] > EDGE[1], -STEP, 0.0))


def ease(k):
    return RO.t_ease(k)


def rub(u):
    """The scratching hand's offset along the face's line (m) and its fingers' curl (deg) u into the loop."""
    u %= SCRATCH
    for start, n in BOUTS:
        end = start + n * RUB
        if start <= u < end + .15:
            env = min(ease((u - start) / .15), 1 - ease((u - end) / .15))
            ph = 2 * math.pi * (u - start) / RUB
            return RUB_AMP * env * math.sin(ph), 32 + env * (12 + 8 * math.sin(ph + math.pi / 2))
    return 0.0, 32.0


class Ape:
    """The rig file sat as the trip test sat it, with what the clips are posed by."""

    def __init__(self):
        bpy.ops.wm.open_mainfile(filepath=RO.work("rig"))
        sc = bpy.context.scene
        sc.render.fps = FPS
        self.arm = arm = bpy.data.objects[RO.NAME + "_rig"]
        self.low = low = bpy.data.objects[RO.NAME]
        hi = bpy.data.objects.get(RO.NAME + " hi")
        if hi:
            bpy.data.objects.remove(hi, do_unlink=True)
        self.mods = [m for m in low.modifiers if m.type == "ARMATURE"]
        self.body = body = RO.Body(low)
        RO.pose_reset(arm)
        self.sit_drop = RO.seat_on_floor(arm, body)
        RO.pose_sit(arm, body, arms=False)
        self.sit_q = {pb.name: pb.rotation_quaternion.copy() for pb in arm.pose.bones}
        self.sit_l = {pb.name: pb.location.copy() for pb in arm.pose.bones}
        RO.pose_reset(arm)
        P0 = body.P0
        self.centre, self.half, self.face_d = {}, {}, {}
        for s in "lr":
            q = P0[body.palm[s]]
            c = Vector(q.mean(0))
            hb = arm.data.bones["hand_" + s]
            self.centre[s] = hb.matrix_local.inverted() @ c
            d = (q - np.array(c)) @ np.array(RO.palm_normal(arm, s))
            self.half[s], self.face_d[s] = float(-d.min()), float(d.max())
        self.reach_len = {s: arm.pose.bones["upperarm_" + s].length + arm.pose.bones["lowerarm_" + s].length
                          for s in "lr"}
        self.to_wrist = {s: (Vector(arm.data.bones["hand_" + s].head_local) - arm.data.bones["hand_" + s].matrix_local
                             @ self.centre[s]).length for s in "lr"}
        # the crown the palm rests on: the head skin furthest out up and a little toward the scratching hand's side
        # (rest, world); the head's skin (a sample) to keep the fingers on it, not in it
        Hv = P0[body.part["head"]]
        self.head_c = Vector(Hv.mean(0))
        self.crown = {}
        for s, sx in SIDE.items():
            d = np.array((sx * .3, .08, 1.0))
            d /= np.linalg.norm(d)
            self.crown[s] = Vector(Hv[int(np.argmax((Hv - np.array(self.head_c)) @ d))])
        self.head_idx = np.flatnonzero(body.part["head"])[::3]
        self.deform = [b.name for b in arm.data.bones if b.use_deform]
        self.table()

    def mesh(self, on):
        for m in self.mods:
            m.show_viewport = on

    def base(self, flex, twist, lean):
        arm = self.arm
        for pb in arm.pose.bones:
            pb.rotation_quaternion = self.sit_q[pb.name]
            pb.location = self.sit_l[pb.name]
        bpy.context.view_layer.update()
        for n, k in (("spine_01", .3), ("spine_02", .35), ("spine_03", .35)):
            if flex:
                RO.turn(arm, n, RO.X, flex * k)
            if twist:
                RO.turn(arm, n, RO.Z, twist * k)
            if lean:
                RO.turn(arm, n, RO.Y, lean * k)

    def table(self):
        """The shoulders' places for every trunk bend (0-45), turn (-50-50) and sideways lean (-30-30)."""
        self.mesh(False)
        F, T, L, S = [], [], [], {"l": [], "r": []}
        for flex in range(0, 46, 3):
            for twist in range(-50, 51, 5):
                for lean in range(-30, 31, 5):
                    self.base(flex, twist, lean)
                    F.append(flex), T.append(twist), L.append(lean)
                    for s in "lr":
                        S[s].append(tuple(self.arm.pose.bones["upperarm_" + s].head))
        self.F, self.T, self.L = np.array(F, float), np.array(T, float), np.array(L, float)
        self.S = {s: np.array(v) for s, v in S.items()}
        C.log("trunk table: %d bends x turns x leans" % len(F))

    def short(self, s, t):
        """How far (m) each trunk pose leaves the palm middle t out of arm s's reach (under 0: within it)."""
        S = self.S[s]
        h = np.array(t) - S
        hl = np.linalg.norm(h, axis=1)
        line = np.stack([h[:, 0], h[:, 1], -.15 * hl], 1)
        line /= np.linalg.norm(line, axis=1)[:, None]
        wrist = np.array(t) - line * self.to_wrist[s]
        return np.linalg.norm(wrist - S, axis=1) - .97 * self.reach_len[s]

    def choose(self, targets, pref=0.0, anchors=()):
        """The least trunk effort (bend, turn off `pref`, lean) with every target palm middle in its arm's reach.
        If none reaches: the anchored hands (a palm held still on the floor) must still reach, and of those poses the
        one that brings the others nearest. Returns (bend, turn, lean, how far short)."""
        effort = (self.F / 45) ** 2 + ((self.T - pref) / 50) ** 2 + (self.L / 30) ** 2
        short = {s: self.short(s, t) for s, t in targets.items()}
        worst = np.max(np.stack(list(short.values())), 0)
        ok = worst <= 0
        if ok.any():
            k = int(np.argmin(np.where(ok, effort, np.inf)))
        else:
            held = np.ones(len(self.F), bool)
            for s in anchors:
                held &= short[s] <= 0
            free = [short[s] for s in targets if s not in anchors] or [worst]
            miss = np.max(np.stack(free), 0)
            k = int(np.argmin(np.where(held, miss + .01 * effort, np.inf))) if held.any() \
                else int(np.argmin(worst + .01 * effort))
        return self.F[k], self.T[k], self.L[k], max(0.0, float(worst[k]))

    def palm_mid(self, s):
        return self.arm.pose.bones["hand_" + s].matrix @ self.centre[s]

    def hand_line(self, s, t):
        h = t - self.arm.pose.bones["upperarm_" + s].head
        return Vector((h.x, h.y, -.15 * h.length)).normalized()

    def reset_chain(self, s):
        for n in CHAIN:
            self.arm.pose.bones[n % s].rotation_quaternion = self.sit_q[n % s]
        bpy.context.view_layer.update()

    def put_palm(self, s, floor_point, want, fingers, thumb):
        """The palm's back laid on `floor_point`, facing `want`, the fingers folded; raised until no skin of the hand
        is under the floor. Returns the lift."""
        arm, sx = self.arm, SIDE[s]
        t0 = floor_point + Vector((0, 0, self.half[s]))
        lift = 0.0
        for _ in range(4):
            self.reset_chain(s)
            t = t0 + Vector((0, 0, lift))
            wrist = t - self.hand_line(s, t) * self.to_wrist[s]
            for _ in range(3):
                RO.reach(arm, s, wrist, (sx * 1.0, .5, -.2))
                RO.aim(arm, "hand_" + s, self.hand_line(s, t))
                RO.twist_palm(arm, s, want)
                wrist = wrist + (t - self.palm_mid(s))
            RO.curl(arm, s, fingers, thumb)
            self.mesh(True)
            H = RO.posed_verts(self.low)[self.body.part["hand_" + s]]
            self.mesh(False)
            gap = float((H[:, 2] - floor_z(H[:, :2])).min())
            if gap >= .005:
                break
            lift += .02 - gap
        return lift

    def put_scratch(self, s, u):
        """The hand over its head (the ape's scratch): the palm down on the crown, the fingers across the top toward
        the far side, curled onto the scalp, rubbing forward and back; raised or lowered until the skin of the hand
        just touches the head's. Returns how far the palm ended from where it was asked (m)."""
        arm, sx = self.arm, SIDE[s]
        pb = arm.pose.bones["head"]
        M = pb.matrix @ pb.bone.matrix_local.inverted()
        R = M.to_3x3()
        spot0 = M @ self.crown[s]
        hc = M @ self.head_c
        n = (spot0 - hc).normalized()
        fwd = R @ Vector((0, -1, 0))
        across = R @ Vector((-sx, 0, 0))
        across = (across - n * across.dot(n)).normalized()
        line = (across - n * .3).normalized()
        off, claw = rub(u)
        spot = spot0 + (fwd - n * fwd.dot(n)).normalized() * off
        gap = self.half[s] + .03
        for _ in range(3):
            palm_t = spot + n * gap
            wrist = palm_t - line * self.to_wrist[s]
            self.reset_chain(s)
            for _ in range(3):
                RO.reach(arm, s, wrist, (sx * 1.0, .3, .7))
                RO.aim(arm, "hand_" + s, line)
                RO.twist_palm(arm, s, -n)
                wrist = wrist + (palm_t - self.palm_mid(s))
            RO.curl(arm, s, claw, 8)
            self.mesh(True)
            P = RO.posed_verts(self.low)
            self.mesh(False)
            Hd = P[self.head_idx]
            Hn = Hd - np.array(hc)
            Hn /= np.linalg.norm(Hn, axis=1)[:, None]
            hand = P[self.body.part["hand_" + s]][::2]
            near = np.argmin(((hand[:, None, :] - Hd[None, :, :]) ** 2).sum(2), 1)
            depth = float(((hand - Hd[near]) * Hn[near]).sum(1).min())
            if abs(depth - .02) < .015:
                break
            gap += .02 - depth
        return (self.palm_mid(s) - (spot + n * (self.half[s] + .03))).length

    def clavicles(self, targets):
        for s, t in targets.items():
            pb = self.arm.pose.bones["clavicle_" + s]
            d = (t - pb.head).normalized()
            RO.aim(self.arm, pb.name, RO.bone_dir(self.arm, pb.name).lerp(d, .12))

    def record(self):
        bpy.context.view_layer.update()
        return {n: self.arm.convert_space(pose_bone=self.arm.pose.bones[n], matrix=self.arm.pose.bones[n].matrix,
                                          from_space="POSE", to_space="LOCAL").copy() for n in self.deform}


def smooth(series, loop, k=7, keep=None):
    n = len(series)
    if loop:
        ext = series[-k:] + series + series[:k]
    else:
        ext = [series[0]] * k + series + [series[-1]] * k
    out = [sum(ext[i:i + 2 * k + 1]) / (2 * k + 1) for i in range(n)]
    if keep is not None:
        out = [max(o, s * keep) for o, s in zip(out, series)]
    return out


def ang(p):
    return math.degrees(math.atan2(p.x, -p.y))


# ------------------------------------------------------------------ the clips' motions

def trip_targets(ape, carry, drop, u):
    home = HOME[carry]
    return {carry: RO.hand_path(u, home, drop) + Vector((0, 0, ape.half[carry])),
            OTHER[carry]: HOME[OTHER[carry]] + Vector((0, 0, ape.half[OTHER[carry]]))}


def trunk_series(ape, n, loop, targets_at, pref_at=lambda u: 0.0, anchors=()):
    raw = [ape.choose(targets_at(f / FPS), pref_at(f / FPS), anchors) for f in range(n)]
    flex = smooth([r[0] for r in raw], loop, keep=.85)
    twist = smooth([r[1] for r in raw], loop)
    lean = smooth([r[2] for r in raw], loop)
    return list(zip(flex, twist, lean)), [r[3] for r in raw]


def trip_gaze(ape, carry, drop, u):
    """Eyes on its palms; through the trip they lead the hand by 0.3 s, watch the rider step off, follow the hand home."""
    if u < 4.4:
        look = RO.hand_path(min(u + .3, TRIP), HOME[carry], drop)
    elif u < 5.3:
        look = drop + Vector((0, 0, .8))
    else:
        look = RO.hand_path(min(u + .3, TRIP), HOME[carry], drop)
    k = min(ease(u / .3), ease((TRIP - u) / .45))
    return NEUTRAL.lerp(look + Vector((0, 0, .3)), k)


def look(ape, target, tilt=0.0):
    RO.look_at(ape.arm, target)
    if tilt:
        RO.turn(ape.arm, "head", RO.face(ape.arm)[0], -tilt)


def pose_trip(ape, carry, drop, trunk, u, f, scratch=None):
    """One frame of a trip (scratch: the other hand on the head instead of at home)."""
    ape.mesh(False)
    ape.base(*trunk[f])
    look(ape, trip_gaze(ape, carry, drop, u), RO.trip_curve(RO.TILT, u))
    tg = trip_targets(ape, carry, drop, u)
    if scratch:
        del tg[scratch]
    ape.clavicles(tg)
    out = (drop - Vector((0, 0, drop.z))).normalized()
    p = math.radians(RO.trip_curve(RO.POUR, u))
    want = Vector((0, 0, math.cos(p))) + out * math.sin(p)
    lifts = {carry: ape.put_palm(carry, RO.hand_path(u, HOME[carry], drop), want, RO.trip_curve(RO.CURL, u),
                                 RO.trip_curve(RO.THUMB, u))}
    o = OTHER[carry]
    if scratch:
        lifts[o] = ape.put_scratch(o, u)
    else:
        lifts[o] = ape.put_palm(o, HOME[o], Vector((0, 0, 1)), 12.0, 4.0)
    return lifts


def pose_idle(ape, trunk, u, f):
    ape.mesh(False)
    flex, twist, lean = trunk[f]
    ape.base(flex + 1.5 * math.sin(2 * math.pi * u / IDLE), twist, lean)
    look(ape, NEUTRAL + Vector((1.2 * math.sin(2 * math.pi * u / IDLE), 0, .3 * math.sin(4 * math.pi * u / IDLE))))
    tg = {s: HOME[s] + Vector((0, 0, ape.half[s])) for s in "lr"}
    ape.clavicles(tg)
    return {s: ape.put_palm(s, HOME[s], Vector((0, 0, 1)), 12.0, 4.0) for s in "lr"}


def pose_scratch(ape, wrong, trunk, u, f):
    """The wrong hand on its head: the head tipped toward it, eyes up and away - "this one, was it?"."""
    ape.mesh(False)
    flex, twist, lean = trunk[f % len(trunk)]
    ape.base(flex + 1.5 * math.sin(2 * math.pi * u / SCRATCH), twist, lean)
    sx = SIDE[wrong]
    drift = .5 * math.sin(2 * math.pi * u / SCRATCH)
    look(ape, Vector((-sx * 1.6 + drift, -4.0, 3.6)), 9.0 * sx)      # the head's top tipped toward the hand
    right = OTHER[wrong]
    ape.clavicles({right: HOME[right] + Vector((0, 0, ape.half[right]))})
    lifts = {right: ape.put_palm(right, HOME[right], Vector((0, 0, 1)), 12.0, 4.0)}
    lifts[wrong] = ape.put_scratch(wrong, u)
    return lifts


# ------------------------------------------------------------------ checks and numbers

def measure(ape, rows, f, u, plan, lifts, path_of=None):
    ape.mesh(True)
    P = RO.posed_verts(ape.low)
    ape.mesh(False)
    under = P[:, 2] - floor_z(P[:, :2])
    row = {"f": f, "u": round(u, 3), "lowest": round(float(under.min()), 3),
           "lowest_bone": ape.body.names[int(np.argmax(ape.body.W[int(np.argmin(under))]))],
           "lifts": {s: round(v, 3) for s, v in lifts.items()}}
    if path_of:
        for s, fp in path_of.items():
            want = fp + Vector((0, 0, ape.half[s] + (lifts.get(s, 0.0) if plan.get(s) != "scratch" else 0.0)))
            row["off_" + s] = round((ape.palm_mid(s) - want).length, 3)
    if f % 6 == 0:
        st = ape.body.stretch()
        row["p99"], row["max"], row["max_at"] = st["p99"], st["max"], st["max_at"]
    rows.append(row)


def summary(rows):
    st = [r for r in rows if "p99" in r]
    out = {"lowest_under_floor_m": min(r["lowest"] for r in rows),
           "lowest_at": min(rows, key=lambda r: r["lowest"]),
           "stretch_p99_max": max(r["p99"] for r in st), "stretch_worst": max(st, key=lambda r: r["max"])}
    for s in "lr":
        offs = [r["off_" + s] for r in rows if "off_" + s in r]
        if offs:
            out["palm_off_target_max_m_" + s] = max(offs)
    return out


# ------------------------------------------------------------------ the device's own points, for the mismatch table

CZ, L2, L3 = 54.0, 8.8, 13.2
STEP_B0 = (-4.0, -12.0, -16.5, -21.0)
STEP_B1 = (-12.0, -16.5, -21.0, -25.5)
STEP_Y = (L2, L2 + 1.1, L2 + 2.2, L2 + 3.3)
PALM_B = (-9.8, -14.25, -18.75, -23.25)
PALM_R = (39.5, 45.5)
ORANG_R = 50.6


def u_p(b, r, y=0.0):
    a = math.radians(b)
    return np.array((r * math.sin(a), y, CZ + r * math.cos(a)))


def device_points():
    """Each orangutan's palms and drops in its own frame (right, ahead, up; m), the clip's stand-ins beside them."""
    rows = []
    for o in range(4):
        mid = (STEP_B0[o] + STEP_B1[o]) / 2
        origin = u_p(mid, ORANG_R, STEP_Y[o])
        a = math.radians(mid)
        radial = np.array((math.sin(a), 0, math.cos(a)))
        right = np.array((-math.cos(a), 0, math.sin(a)))

        def local(q):
            d = q - origin
            return [round(float(d @ right), 2), round(float(-(d @ radial)), 2), round(float(d[1]), 2)]
        up = u_p(PALM_B[o + 1], 42.0, STEP_Y[o + 1]) if o < 3 else u_p(-29.0, 42.0, L3)
        down = u_p(PALM_B[o - 1], 42.0, STEP_Y[o - 1]) if o > 0 else u_p(-5.0, 42.0, L2)
        rows.append({"orangutan": o, "palm_hand0_R": local(u_p(PALM_B[o], PALM_R[0], STEP_Y[o])),
                     "palm_hand1_L": local(u_p(PALM_B[o], PALM_R[1], STEP_Y[o])), "drop_up": local(up),
                     "drop_down": local(down)})
    def mine(v):
        return [round(-v.x, 2), round(-v.y, 2), round(v.z, 2)]
    clip = {"palm_hand0_R": mine(HOME["r"]), "palm_hand1_L": mine(HOME["l"])}
    for c in "rl":
        for dn in ("Up", "Down"):
            clip["drop_%s_%s" % (dn.lower(), c.upper())] = mine(drop_for(c, dn))
    for r in rows:
        r["clip_minus_device_m"] = {k: round(float(np.linalg.norm(np.array(v) - np.array(r[k if k.startswith("palm")
                                    else k[:-2]]))), 2) for k, v in clip.items()}
    return {"frame": "right (+ = its right, toward the step up), ahead (toward the cage's middle), up; from its middle "
                     "(OrangR 50.6) on its step", "clip": clip, "device": rows}


# ------------------------------------------------------------------ pictures

def workbench(sc, w, h):
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.display.shading.show_shadows = False
    sc.display.shading.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
    sc.render.image_settings.file_format = "PNG"


def flat(name, colour):
    m = bpy.data.materials.new(name)
    m.diffuse_color = colour
    return m


def slab(name, x0, x1, y0, y1, z0, z1, colour):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    ob = bpy.context.active_object
    ob.name = name
    ob.scale = (x1 - x0, y1 - y0, z1 - z0)
    ob.data.materials.append(flat(name, colour))
    return ob


def label(cam, text):
    fc = bpy.data.curves.new("label", "FONT")
    fc.font = bpy.data.fonts.load("C:/Windows/Fonts/malgun.ttf", check_existing=True)
    fc.size = .045
    fc.body = text
    ob = bpy.data.objects.new("label", fc)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = cam
    hw = 18.0 / cam.data.lens
    ob.location = (-.95 * hw, -.86 * hw * 10 / 16, -1.0)
    fc.materials.append(flat("label", (.08, .08, .08, 1)))
    return ob


def tile(paths, cols, out):
    imgs = [bpy.data.images.load(p) for p in paths]
    w, h = imgs[0].size
    rows = (len(imgs) + cols - 1) // cols
    big = np.ones((rows * h + (rows - 1) * 6, cols * w + (cols - 1) * 6, 4), np.float32)
    for k, im in enumerate(imgs):
        a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)
        r, c = divmod(k, cols)
        y0 = (rows - 1 - r) * (h + 6)
        big[y0:y0 + h, c * (w + 6):c * (w + 6) + w] = a
    img = bpy.data.images.new("sheet", big.shape[1], big.shape[0], alpha=True)
    img.pixels.foreach_set(big.ravel())
    img.filepath_raw = out
    img.file_format = "PNG"
    img.save()
    C.log("sheet", out)


def sheet(rig, pawns):
    sc = bpy.context.scene
    workbench(sc, 400, 250)
    made = [slab("own step", EDGE[0], EDGE[1], -7, 3, -.6, 0.0, (.80, .77, .70, 1)),
            slab("step up", -9, EDGE[0], -7, 3, -.6, STEP, (.70, .74, .66, 1)),
            slab("step down", EDGE[1], 9, -7, 3, -.6, -STEP, (.66, .68, .74, 1))]
    bpy.ops.mesh.primitive_cylinder_add(radius=.32, depth=1.3)
    pawn = bpy.context.active_object
    pawn.data.materials.append(flat("pawn", (.95, .95, .95, 1)))
    made.append(pawn)
    cam_d = bpy.data.cameras.new("sheet")
    cam_d.lens = 30
    cam = bpy.data.objects.new("sheet", cam_d)
    sc.collection.objects.link(cam)
    made.append(cam)
    target = Vector((-.4, -1.2, 2.0))
    d = Vector((.18, -1.0, .5)).normalized()
    cam.location = target + d * 11.5
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    shots = [("AN_Orangutan_Idle", 0.0, "기다림"), ("AN_Orangutan_Idle", 2.0, "기다림"),
             ("AN_Orangutan_Scratch_R", .36, "오른손 머리 긁기"), ("AN_Orangutan_Scratch_R", 2.8, "쉼"),
             ("AN_Orangutan_Scratch_L", .36, "왼손 머리 긁기"), ("AN_Orangutan_Scratch_L", 2.8, "쉼")]
    for name in ("Trip_R_Up", "Trip_L_Up", "Trip_R_Down", "Trip_L_Down"):
        for t, what in ((.5, "쥠"), (1.6, "듦"), (2.8, "옮김"), (3.9, "내림"), (4.3, "폄"), (5.0, "돌아옴")):
            shots.append(("AN_Orangutan_" + name, t, what))
    for name in ("Trip_R_Up_ScratchL", "Trip_L_Up_ScratchR"):
        for t, what in ((1.6, "듦"), (2.8, "옮김"), (4.3, "폄")):
            shots.append(("AN_Orangutan_" + name, t, what + " · 다른 손 긁기"))
    for t in rig.animation_data.nla_tracks:
        t.mute = True
    os.makedirs(os.path.join(RO.WORK, "clip_sheet"), exist_ok=True)
    paths = []
    for k, (name, t, what) in enumerate(shots):
        if name not in bpy.data.actions:
            continue
        C.assign(rig, bpy.data.actions[name])
        f = int(round(t * FPS))
        sc.frame_set(f)
        pw = pawns.get(name, {}).get(f)
        pawn.hide_render = pw is None
        if pw is not None:
            pawn.location = Vector(pw) + Vector((0, 0, .65))
        lab = label(cam, "%s  %d프레임  %s" % (name[13:], f, what))
        p = os.path.join(RO.WORK, "clip_sheet", "orang_%02d.png" % k)
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
        bpy.data.objects.remove(lab, do_unlink=True)
    C.assign(rig, None)
    for t in rig.animation_data.nla_tracks:
        t.mute = False
    tile(paths, 6, SHEET)
    for o in made:
        bpy.data.objects.remove(o, do_unlink=True)


def drop_constant_scale_curves():
    """The exporter keys every channel of every node in a take; leave out the scale ones that never change: the
    bones' (1) and the armature object's (100: this rig's export settings put the unit scale on it, as in the rig
    FBX itself). No scale key reaches Unity."""
    import io_scene_fbx.fbx_utils as FU
    cls = FU.AnimationCurveNodeWrapper
    if getattr(cls, "_rm_const_patched", False):
        return
    orig = cls.get_final_data

    def get_final_data(self, scene, ref_id, force_keep=False):
        for item in orig(self, scene, ref_id, force_keep):
            if item[3] == "Lcl Scaling":
                vals = [c[2][1] for c in item[2].values()]
                if all(len(v) == 0 or float(np.ptp(np.asarray(v, float))) < 1e-5 for v in vals):
                    continue
            yield item
    cls.get_final_data = get_final_data
    cls._rm_const_patched = True


# ------------------------------------------------------------------ export, read back

def export(rig, low, path):
    """rm_anim_orangutan.py stage_export's settings with the takes on (NLA strips; scale channels holding 1 left out)."""
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = C.FPS, 1.0
    rig.animation_data.action = None
    C.reset(rig)
    drop_constant_scale_curves()
    # the file's own node pose must be the rest pose (Unity takes it as the model's pose before any clip, and the LOD1
    # meshes are bound through it): the exporter writes the pose of the current frame, where the NLA strips would hold
    # their first frame - so no strip extends past its ends, and the export starts on a frame before all of them
    for t in rig.animation_data.nla_tracks:
        for st in t.strips:
            st.extrapolation = "NOTHING"
    sc.frame_set(-1000)
    C.activate(rig, low)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                             bake_anim_simplify_factor=0.0, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    C.log("exported %s (%.0f KB)" % (path, os.path.getsize(path) / 1024))


PROBE = ("hand_r", "middle_03_r", "hand_l", "middle_03_l", "head", "spine_03")


def readback(path, probes):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm, _mesh, acts = C.import_fbx(path)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = C.FPS, 1.0
    JJ = RO.mirrored()
    lengths = {n: (Vector(JJ[n][1]) - Vector(JJ[n][0])).length for n in PROBE}
    got = {a.name.split("|")[-1]: a for a in acts}
    ad = arm.animation_data_create()
    worst = {}
    for name, frames in probes.items():
        ad.action = got[name]
        if ad.action.slots:
            ad.action_slot = ad.action.slots[0]
        err = 0.0
        for f, want in frames.items():
            sc.frame_set(int(f))
            for n, w in want.items():
                p = arm.matrix_world @ (arm.pose.bones[n].matrix @ Vector((0, lengths[n], 0)))
                err = max(err, (p - Vector(w)).length)
        worst[name] = round(err, 5)
    C.log("takes read back against their poses (m):", worst)
    return worst


# ------------------------------------------------------------------ main

def main():
    only = set(OPT["only"].split(",")) if isinstance(OPT.get("only"), str) else None
    ape = Ape()
    C.log("sat: drop %.2f; palm back half-thickness %s; arm %s; wrist to palm %s" % (
        ape.sit_drop, {k: round(v, 2) for k, v in ape.half.items()}, {k: round(v, 2) for k, v in ape.reach_len.items()},
        {k: round(v, 2) for k, v in ape.to_wrist.items()}))
    solved, numbers, pawns = {}, {}, {}

    def want(name):
        return only is None or name in only

    # idle
    home_t = {s: HOME[s] + Vector((0, 0, ape.half[s])) for s in "lr"}
    idle_trunk, idle_short = trunk_series(ape, IDLE_N, True, lambda u: home_t)
    if want("AN_Orangutan_Idle"):
        baked, rows = [], []
        for f in range(IDLE_N):
            u = f / FPS
            lifts = pose_idle(ape, idle_trunk, u, f)
            baked.append(ape.record())
            if f % 3 == 0:
                measure(ape, rows, f, u, {}, lifts, {s: HOME[s] for s in "lr"})
        solved["AN_Orangutan_Idle"] = (baked, True)
        numbers["AN_Orangutan_Idle"] = dict(summary(rows), trunk=[round(v, 1) for v in idle_trunk[0]],
                                            arms_short_m=round(max(idle_short), 3))
    # the trips (and their trunks, for the scratching versions)
    trunks = {}
    for carry, dname in (("r", "Up"), ("l", "Up"), ("r", "Down"), ("l", "Down")):
        name = "AN_Orangutan_Trip_%s_%s" % (carry.upper(), dname)
        drop = drop_for(carry, dname)
        a_home = ang(HOME[carry] - Vector((0, .4, 0)))

        def pref(u, carry=carry, drop=drop, a_home=a_home):
            t = RO.hand_path(u, HOME[carry], drop) - Vector((0, .4, 0))
            return max(-35.0, min(35.0, .3 * (ang(t) - a_home)))
        trunk, short = trunk_series(ape, TRIP_N, False, lambda u, c=carry, d=drop: trip_targets(ape, c, d, u), pref,
                                    anchors=(OTHER[carry],))
        trunks[(carry, dname)] = trunk
        if not want(name):
            continue
        baked, rows, pw = [], [], {}
        for f in range(TRIP_N):
            u = f / FPS
            lifts = pose_trip(ape, carry, drop, trunk, u, f)
            baked.append(ape.record())
            if u < 4.1:
                pw[f] = list(ape.palm_mid(carry) + RO.palm_normal(ape.arm, carry) * ape.face_d[carry])
            else:
                k2 = ease((u - 4.1) / .4)
                off = drop + (drop - Vector((0, 0, drop.z))).normalized() * 1.0
                pw[f] = list(Vector(pw[int(4.1 * FPS) - 1]).lerp(off, k2) + Vector((0, 0, .35 * math.sin(math.pi * k2)))) \
                    if u < 4.5 else list(off)
            if f % 3 == 0:
                measure(ape, rows, f, u, {}, lifts, {carry: RO.hand_path(u, HOME[carry], drop), OTHER[carry]: HOME[OTHER[carry]]})
        solved[name] = (baked, False)
        pawns[name] = pw
        numbers[name] = dict(summary(rows), trunk_bend_deg=[round(min(t[0] for t in trunk), 1), round(max(t[0] for t in trunk), 1)],
                             trunk_turn_deg=[round(min(t[1] for t in trunk), 1), round(max(t[1] for t in trunk), 1)],
                             trunk_lean_deg=[round(min(t[2] for t in trunk), 1), round(max(t[2] for t in trunk), 1)],
                             arms_short_m=round(max(short), 3))
        C.log(name, json.dumps({k: v for k, v in numbers[name].items() if k not in ("lowest_at", "stretch_worst")}))
    # scratching: alone (the right hand at home) and while the right hand carries
    for wrong in "rl":
        right = OTHER[wrong]
        name = "AN_Orangutan_Scratch_%s" % wrong.upper()
        if want(name):
            tr, short = trunk_series(ape, SCRATCH_N, True,
                                     lambda u, r=right: {r: HOME[r] + Vector((0, 0, ape.half[r]))})
            baked, rows = [], []
            for f in range(SCRATCH_N):
                u = f / FPS
                lifts = pose_scratch(ape, wrong, tr, u, f)
                baked.append(ape.record())
                if f % 3 == 0:
                    measure(ape, rows, f, u, {wrong: "scratch"}, lifts, {right: HOME[right]})
            solved[name] = (baked, True)
            numbers[name] = dict(summary(rows), scratch_palm_miss_max_m=max(r["lifts"][wrong] for r in rows))
            C.log(name, json.dumps({k: v for k, v in numbers[name].items() if k not in ("lowest_at", "stretch_worst")}))
        name = "AN_Orangutan_Trip_%s_Up_Scratch%s" % (right.upper(), wrong.upper())
        if want(name):
            trunk = trunks[(right, "Up")]
            baked, rows = [], []
            for f in range(TRIP_N):
                u = f / FPS
                lifts = pose_trip(ape, right, drop_for(right, "Up"), trunk, u, f, scratch=wrong)
                baked.append(ape.record())
                if f % 3 == 0:
                    measure(ape, rows, f, u, {wrong: "scratch"}, lifts,
                            {right: RO.hand_path(u, HOME[right], drop_for(right, "Up"))})
            solved[name] = (baked, False)
            pawns[name] = pawns.get("AN_Orangutan_Trip_%s_Up" % right.upper(), {})
            numbers[name] = dict(summary(rows), scratch_palm_miss_max_m=max(r["lifts"][wrong] for r in rows))
            C.log(name, json.dumps({k: v for k, v in numbers[name].items() if k not in ("lowest_at", "stretch_worst")}))

    # bake on the rig as the rig FBX was made: nothing else in the file, no constraints
    rig, low = ape.arm, ape.low
    ape.mesh(True)
    for o in list(bpy.data.objects):
        if o not in (rig, low):
            bpy.data.objects.remove(o, do_unlink=True)
    for pb in rig.pose.bones:
        for c in list(pb.constraints):
            pb.constraints.remove(c)
    C.prepare(rig)
    clips = []
    for name, (baked, loop) in solved.items():
        n = len(baked)
        clips.append(dict(name=name, frames=list(range(n + 1)), loop=loop, bones=ape.deform,
                          basis=lambda f, b=baked, n=n: b[f % n]))
    C.bake(rig, clips)
    probes = {}
    for t in rig.animation_data.nla_tracks:
        t.mute = True
    for c in clips:
        C.assign(rig, bpy.data.actions[c["name"]])
        probes[c["name"]] = {}
        for f in sorted({0, 15, 45, 75, 105, 123, 135, 150, len(c["frames"]) - 1}):
            if f < len(c["frames"]):
                bpy.context.scene.frame_set(f)
                probes[c["name"]][f] = {n: list(rig.matrix_world @ rig.pose.bones[n].tail) for n in PROBE}
    C.assign(rig, None)
    for t in rig.animation_data.nla_tracks:
        t.mute = False
    export(rig, low, FBX_OUT)
    if "sheet" in OPT:
        sheet(rig, pawns)
    numbers["device_vs_clip"] = device_points()
    if "no-verify" not in OPT:
        ends = {c["name"]: ("AN_Orangutan_Idle", 0) for c in clips if "_Trip_" in c["name"] and "Scratch" not in c["name"]}
        C.verify(FBX_RIG, FBX_OUT, clips, ends_like=ends)
        numbers["readback_m"] = readback(FBX_OUT, probes)
    json.dump(numbers, open(NUMBERS, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    C.log("numbers", NUMBERS)


if __name__ == "__main__":
    main()
