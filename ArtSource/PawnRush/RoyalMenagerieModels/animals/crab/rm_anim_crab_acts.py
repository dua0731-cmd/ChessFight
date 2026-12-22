"""rm_anim_crab_acts.py - the crab's claws, eyes and mouth on top of its sideways walk (R1121, beat 5), the second test.

(Its "pinch" is the first design, a box in front of the crab and a throw into the pond: in the game a claw has to shut
round a piece since 12-22 - rm_crab_grip.py - and shakes it up and down instead of throwing it - rm_crab_shake.py.)

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_crab_acts.py
        -- [--check] [--stills] [--video] [--samples=N]
    "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I rm_anim_crab_acts.py --sim
        (the schedule's numbers only, no Blender)

What the crab does besides walking (rm_anim_crab_walk.py keeps the walk; this file adds to it, crab 0's gait):

  scheduled gestures - picked from the map's clock and the crab's number (no random state: every PC sees the same).
      Two slots a cycle (one on the way out, one on the way back); in each a crab gestures with probability P_ACT.
      feed  : sand to the mouth, claws taking turns (fiddler crabs: 66 scoops a minute with one claw, 55-57 % more
              with two - NOTES.md), slowed by the walk's own tempo ratio (this crab's 0.78 Hz / Grapsus 1.17 Hz)
      look  : eyestalks up, each turning on its own
      spar  : a claw raised at the neighbour in the file (when two neighbours both spar, they face each other)
      chorus: when all four crabs gesture in one slot, all four do crab 0's gesture
  events - from where the pawns are (every PC from the pawns it sees, as the crocodiles; the throw itself stays the
      authority's, BeachCrab.FixedUpdate):
      display : someone comes within DISPLAY_R of the pinch box in front -> claws up and spread, open, the body raised
                on its legs (meral spread). One claw (the side they come on) 79 %, both 21 % (land crab field counts).
      pinch   : someone is in the box -> the claw on their side snaps shut, lifts and tosses them back over the shell,
                opens; the eyes snap down into their sockets and come up again looking after them. 1.3 s, under
                PinchAgain (2 s).

The test (--video) is one cycle and a bit of crab 0 with a scripted timeline: feed at 0.6 s, look at 5.3 s, a pawn
comes at 2.5 m/s, display at 7.8 s, pinch at 8.6 s. A spar is keyed after the video's frames (stills only).
"""
import math
import os
import sys

OPT = {}
for _a in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]):
    _k, _, _v = _a.lstrip("-").partition("=")
    OPT[_k] = _v if _v else True

FPS = 30
CRAB_CYCLE = 10.0
N_CRABS = 4

# ------------------------------------------------------------------------------------- the schedule (pure python)

P_ACT = 0.40                        # a slot's chance of a gesture: a passer (6.4 s at the file, design v0.1) misses
                                    # all with (1 - p) ^ 5.12; p >= 0.36 keeps that under 10 %
ACTS = (("feed", 0.45), ("look", 0.35), ("spar", 0.20))
DUR = {"feed": 2.85, "look": 2.0, "spar": 1.8}
SLOTS = ((0.3, 2.0), (5.3, 7.0))    # windows (s into the cycle) a slot's gesture starts in: out, back
ONE_CLAW = 0.79                     # display with one claw (Tomhata: major 0.595 + minor 0.190), both 0.214


def unit_hash(*k):
    """A fixed number in [0, 1) from integers - the same as rm_anim_crab_walk.unit_hash (FNV-1a)."""
    h = 2166136261
    for x in k:
        for b in int(x).to_bytes(4, "little", signed=True):
            h = ((h ^ b) * 16777619) & 0xFFFFFFFF
    return (h >> 8) / float(1 << 24)


def mix_hash(*k):
    """unit_hash with a final mix (murmur3 fmix32): neighbouring integers (crab 0 .. 3, slot 0 / 1) give unrelated
    numbers. Without it the four crabs' draws were a little alike: all four gestured together 3.2 % of the slots
    instead of 0.4 ^ 4 = 2.6 %."""
    h = 2166136261
    for x in k:
        for b in int(x).to_bytes(4, "little", signed=True):
            h = ((h ^ b) * 16777619) & 0xFFFFFFFF
    h ^= h >> 16; h = (h * 0x85EBCA6B) & 0xFFFFFFFF
    h ^= h >> 13; h = (h * 0xC2B2AE35) & 0xFFFFFFFF
    h ^= h >> 16
    return (h >> 8) / float(1 << 24)


def base_pick(crab, n, slot):
    if mix_hash(crab, n, slot, 1) >= P_ACT: return None
    u, acc = mix_hash(crab, n, slot, 2), 0.0
    for name, w in ACTS:
        acc += w
        if u < acc: return name
    return ACTS[-1][0]


def prev_slot(n, slot):
    return (n, slot - 1) if slot else (n - 1, len(SLOTS) - 1)


def pick_name(crab, n, slot, depth=6):
    """The gesture's name after the two rules: the chorus (all four gesture -> crab 0's), and never the same as the
    crab's own gesture in the slot before (then one of the other two, by their weights)."""
    name = base_pick(crab, n, slot)
    if name is None: return None
    firsts = [base_pick(k, n, slot) for k in range(N_CRABS)]
    if all(firsts): return firsts[0]
    if depth and pick_name(crab, *prev_slot(n, slot), depth=depth - 1) == name:
        others = [(a, w) for a, w in ACTS if a != name]
        u, acc = mix_hash(crab, n, slot, 5) * sum(w for _, w in others), 0.0
        for a, w in others:
            acc += w
            if u < acc: return a
        return others[-1][0]
    return name


def pick(crab, n, slot):
    """A crab's gesture in slot `slot` of cycle n: (name, start s into the cycle, side, partner) or None."""
    name = pick_name(crab, n, slot)
    if name is None: return None
    lo, hi = SLOTS[slot]
    start = lo + (hi - lo) * mix_hash(crab, n, slot, 3)
    side, partner = None, None
    if name == "spar":
        # crab k's left (+X here, out from the cage's middle) is crab k + 1
        if crab == 0: side = "l"
        elif crab == N_CRABS - 1: side = "r"
        else: side = "l" if mix_hash(crab, n, slot, 4) < 0.5 else "r"
        # two neighbours both sparring face each other and start together (pairs 0-1 and 2-3 first, then 1-2)
        names = [pick_name(k, n, slot) for k in range(N_CRABS)]
        taken = set()
        for a_, b_ in ((0, 1), (2, 3), (1, 2)):
            if names[a_] == "spar" and names[b_] == "spar" and a_ not in taken and b_ not in taken:
                taken |= {a_, b_}
                if crab in (a_, b_):
                    side = "l" if crab == a_ else "r"
                    partner = b_ if crab == a_ else a_
                    start = lo + (hi - lo) * mix_hash(a_, n, slot, 3)
    return name, start, side, partner


def sim(cycles=20000):
    """The schedule's numbers over many cycles: how often, which, chorus, repeats, what a passer sees."""
    count, mix, chorus, repeats, pairs = 0, {}, 0, 0, 0
    spans = []                                              # (start, end) of every gesture, all crabs
    last = {}
    for n in range(cycles):
        for slot in range(len(SLOTS)):
            got = [pick(k, n, slot) for k in range(N_CRABS)]
            if all(got): chorus += 1
            for k, g in enumerate(got):
                if g is None: last[k] = None; continue
                count += 1
                mix[g[0]] = mix.get(g[0], 0) + 1
                if g[3] is not None and g[3] > k: pairs += 1
                if last.get(k) == g[0] and not all(got): repeats += 1
                last[k] = g[0]
                t0 = n * CRAB_CYCLE + g[1]
                spans.append((t0, t0 + DUR[g[0]]))
    slots = cycles * len(SLOTS) * N_CRABS
    spans.sort()
    # a passer at the file for 6.4 s from a random moment: does any gesture show (overlap at least 0.5 s)?
    import bisect
    starts = [s for s, _ in spans]
    total = cycles * CRAB_CYCLE
    seen = 0; N = 20000
    for i in range(N):
        w0 = (unit_hash(9, i) * (total - 20)) + 10; w1 = w0 + 6.4
        j = bisect.bisect_left(starts, w0 - 3.0)
        hit = False
        while j < len(spans) and spans[j][0] < w1:
            s, e = spans[j]
            if min(e, w1) - max(s, w0) >= 0.5: hit = True; break
            j += 1
        seen += hit
    minutes = total / 60
    print("[crab acts] slots %d, gestures %d (%.3f a slot; P_ACT %.2f)" % (slots, count, count / slots, P_ACT))
    print("[crab acts] mix: " + ", ".join("%s %.3f" % (k, v / count) for k, v in sorted(mix.items())))
    print("[crab acts] chorus (all four together): %d = %.4f a slot, once every %.1f min" % (
        chorus, chorus / (cycles * len(SLOTS)), minutes / max(1, chorus)))
    print("[crab acts] sparring pairs facing each other: %d, once every %.1f min" % (pairs, minutes / max(1, pairs)))
    print("[crab acts] same gesture twice running (outside a chorus): %d" % repeats)
    print("[crab acts] a passer 6.4 s at the file sees a gesture (>= 0.5 s of it): %.3f; misses all %.3f; "
          "formula (1 - p)^5.12 = %.3f" % (seen / N, 1 - seen / N, (1 - P_ACT) ** 5.12))


if __name__ == "__main__" and "sim" in OPT:
    sim()
    sys.exit(0)

# ------------------------------------------------------------------------------------------------ Blender

import bpy                                                       # noqa: E402
from mathutils import Matrix, Vector                             # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_anim_crab_walk as W                                    # noqa: E402
R = W.R
assert abs(W.unit_hash(3, 7, 1) - unit_hash(3, 7, 1)) < 1e-12

ACTS_BLEND = os.path.join(HERE, "rm_anim_crab_acts.blend")
CRAB = 0

# The pinch box (BeachCrab.FixedUpdate) in this rig's frame: front -Y, left +X. Its front edge CrabReach + 0.2 m.
CRAB_REACH, CRAB_DEPTH, CRAB_W = 1.05, 1.2, 2.5
BOX_FRONT = CRAB_REACH + 0.2
DISPLAY_R = 2.0                    # display when someone is this close to the box's front edge: 0.8 s at walking
                                   # speed (2.5 m/s), the claws are up in 0.35 s
# Where a pinched pawn lands, from this crab: RoyalMenagerieTimes PinchB 18, PinchR 38.2, PoolWater + .2, the crab
# file at bearing 23.5 (crab 0's middle r 35.75 + CrabShift): 3.66 m behind (+Y here) and 38.02 - 35.75 = 2.27 m to
# the left of the file's start, 0.8 m under the beach - see NOTES.md
POND = Vector((2.27, 3.66, -0.8))
PINCH_CLEAR, G = 1.5, 9.81
PAWN_V = 2.5

# Claw poses: where the hinge of the moving finger (propodus tail) goes, in the rest body's frame, left side (the
# right is mirrored in X), the elbow's side (pole), and the gape (deg, + open; the bind pose is 0, shut is -6).
CLAW_POSES = {
    "guard": (None, None),                                       # the bind pose's arm
    "ready": ((0.62, -1.08, 0.80), (1.0, 0.0, 0.3)),             # up in front, about to take hold
    "spread": ((0.90, -0.95, 0.92), (1.0, 0.2, 0.7)),            # meral spread: elbow out and up, the claw
                                                                 # held at the opponent (lobsters: long axes
                                                                 # "pointing directly at the opponent")
    "lift": ((0.66, -0.56, 1.26), (1.0, -0.4, 0.0)),             # up over the shoulder with the catch
    "toss": ((0.58, -0.32, 1.28), (1.0, -0.6, 0.2)),             # on back over the shell: let go
    "scoop": ((0.40, -0.98, 0.30), (1.0, 0.0, 0.5)),             # z here is over the sand, not the body
    "mouth": ((0.22, -0.74, 0.56), (1.0, -0.4, 0.6)),            # the fingers in at the mouth plates
    "spar": ((1.02, -0.52, 0.95), (1.0, 0.5, -0.2)),             # raised at the neighbour along the file
    "jab": ((1.16, -0.60, 0.90), (1.0, 0.5, -0.2)),              # a short push of it
}
EYE0 = (0.0, 0.0, 0.0, 0.0, 0.0)      # (lean back, apart, turn left eye, turn right eye, into the socket 0..1)
BODY0 = (0.0, 0.0)                     # (up m, front up deg - negative rotation about X)


def smoother(u):
    u = min(1.0, max(0.0, u))
    return u * u * u * (u * (6 * u - 15) + 10)                  # slow at both ends (Levinton & Allen 2005)


def lerp(a, b, u):
    return tuple(x + (y - x) * u for x, y in zip(a, b))


def track(keys, s):
    """keys: [(time, value)] sorted; value any; returns (v0, v1, u) for the segment s falls in."""
    if s <= keys[0][0]: return keys[0][1], keys[0][1], 0.0
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if s <= t1: return v0, v1, smoother((s - t0) / max(1e-6, t1 - t0))
    return keys[-1][1], keys[-1][1], 0.0


# ------------------------------------------------------------------------------------------- the acts as tracks

def feed_tracks(first):
    """Three scoops, claws taking turns, `first` claw first: sand -> shut -> mouth -> open -> back."""
    other = "r" if first == "l" else "l"
    claw = {"l": [(0.0, ("guard", 10))], "r": [(0.0, ("guard", 10))]}
    mouth = [(0.0, 0.0)]
    for i, o in enumerate((0.0, 0.88, 1.76)):
        s = first if i % 2 == 0 else other
        claw[s] += [(o + 0.25, ("scoop", 32)), (o + 0.33, ("scoop", -4)), (o + 0.62, ("mouth", -4)),
                    (o + 0.80, ("mouth", 8)), (o + 1.05, ("guard", 10))]
        mouth += [(o + 0.50, 0.0), (o + 0.62, 14.0), (o + 0.72, 4.0), (o + 0.82, 14.0), (o + 0.95, 0.0)]
    body = [(0.0, BODY0), (0.4, (0.0, 3.0)), (2.4, (0.0, 3.0)), (2.85, BODY0)]   # the front tipped down to the sand
    eyes = [(0.0, EYE0), (0.4, (6.0, 0.0, 0.0, 0.0, 0.0)), (2.4, (6.0, 0.0, 0.0, 0.0, 0.0)), (2.85, EYE0)]
    return dict(claw_l=claw["l"], claw_r=claw["r"], mouth=mouth, body=body, eyes=eyes)


def look_tracks(seed):
    a = 18 + 14 * unit_hash(seed, 1); b = -(14 + 12 * unit_hash(seed, 2))
    up = (-16.0, 8.0)
    eyes = [(0.0, EYE0), (0.3, up + (0.0, 0.0, 0.0)), (0.55, up + (a, 0.0, 0.0)), (0.8, up + (a, b, 0.0)),
            (1.15, up + (-a * 0.7, b, 0.0)), (1.35, up + (-a * 0.7, -b * 0.8, 0.0)), (1.7, up + (0.0, 0.0, 0.0)),
            (2.0, EYE0)]
    return dict(eyes=eyes)


def spar_tracks(side):
    sx = 1 if side == "l" else -1
    other = "r" if side == "l" else "l"
    claw = [(0.0, ("guard", 10)), (0.3, ("spar", 36)), (0.55, ("jab", -6)), (0.75, ("spar", 36)),
            (0.98, ("jab", -6)), (1.2, ("spar", 36)), (1.8, ("guard", 10))]
    rest = [(0.0, ("guard", 10)), (0.35, ("ready", 20)), (1.4, ("ready", 20)), (1.8, ("guard", 10))]
    turn = 30.0 * sx
    eyes = [(0.0, EYE0), (0.3, (-10.0, 0.0, turn, turn, 0.0)), (1.4, (-10.0, 0.0, turn, turn, 0.0)), (1.8, EYE0)]
    body = [(0.0, BODY0), (0.3, (0.05, -3.0)), (1.4, (0.05, -3.0)), (1.8, BODY0)]
    return {"claw_" + side: claw, "claw_" + other: rest, "eyes": eyes, "body": body}


def display_tracks(side, both, hold):
    """Up in 0.35 s, held `hold` s, down in 0.5 s."""
    tr = {}
    for s in "lr":
        if s == side or both:
            tr["claw_" + s] = [(0.0, ("guard", 10)), (0.35, ("spread", 36)), (0.35 + hold, ("spread", 36)),
                               (0.85 + hold, ("guard", 10))]
    tr["body"] = [(0.0, BODY0), (0.35, (0.07, -5.0)), (0.35 + hold, (0.07, -5.0)), (0.85 + hold, BODY0)]
    tr["eyes"] = [(0.0, EYE0), (0.35, (-14.0, 4.0, 0.0, 0.0, 0.0)), (0.35 + hold, (-14.0, 4.0, 0.0, 0.0, 0.0)),
                  (0.85 + hold, EYE0)]
    return tr


def pinch_tracks(side, from_claw, other_from, turn, look_up):
    """The catch: snap 0.12 s, lift 0.30, toss and open 0.40, back by 1.3 s. Eyes into their sockets in 0.1 s."""
    other = "r" if side == "l" else "l"
    claw = [(0.0, from_claw), (0.12, (from_claw[0], -6)), (0.30, ("lift", -6)), (0.40, ("toss", 45)),
            (0.62, ("toss", 45)), (1.30, ("guard", 10))]
    rest = [(0.0, other_from), (0.40, other_from), (1.30, ("guard", 10))]
    eyes = [(0.0, EYE0), (0.10, (0.0, 0.0, 0.0, 0.0, 1.0)), (0.55, (0.0, 0.0, 0.0, 0.0, 1.0)),
            (1.20, (look_up, 6.0, turn, turn, 0.0)), (1.85, (look_up, 6.0, turn, turn, 0.0)), (2.30, EYE0)]
    body = [(0.0, (0.07, -5.0)), (0.12, (0.07, -5.0)), (0.35, (0.10, -7.0)), (1.0, BODY0)]
    mouth = [(0.0, 0.0), (0.15, 0.0), (0.30, 18.0), (0.90, 0.0)]
    return {"claw_" + side: claw, "claw_" + other: rest, "eyes": eyes, "body": body, "mouth": mouth}


class Timeline:
    """Acts (start, kind, tracks, priority) for crab 0; what each group does at time t."""
    PRI = {"feed": 1, "look": 1, "spar": 1, "display": 2, "pinch": 3}

    def __init__(self):
        self.acts = []

    def add(self, kind, t0, tracks):
        end = max(k[-1][0] for k in tracks.values())
        self.acts.append(dict(kind=kind, t0=t0, t1=t0 + end, tracks=tracks))

    def at(self, t, group):
        """The highest-priority act that holds `group` at t: (value0, value1, u) or None."""
        best = None
        for a in self.acts:
            if group in a["tracks"] and a["t0"] <= t <= a["t1"]:
                if best is None or self.PRI[a["kind"]] >= self.PRI[best["kind"]]: best = a
        if best is None: return None
        return track(best["tracks"][group], t - best["t0"])

    def names(self, t):
        return [a["kind"] for a in self.acts if a["t0"] <= t <= a["t1"]]


def demo_timeline():
    tl = Timeline()
    tl.add("feed", 0.6, feed_tracks("l"))
    tl.add("look", 5.3, look_tracks(5))
    t_contact = 8.6
    t_display = t_contact - DISPLAY_R / PAWN_V
    side = "l"
    tl.add("display", t_display, display_tracks(side, False, t_contact - t_display - 0.35 + 0.05))
    # the eyes after the catch look after the pawn: back over the shell toward the pond, as far as they turn
    x_crab = W.crab_shift(t_contact)
    d = POND - Vector((x_crab, 0, 0))
    turn = max(-60.0, min(60.0, math.degrees(math.atan2(d.x, -d.y))))
    tl.add("pinch", t_contact, pinch_tracks(side, ("spread", 36), ("guard", 10), turn * 0.75, -38.0))
    return tl, t_contact, side


SPAR_F0 = 400                         # spar keyed from this frame on (not in the video): map time 5.3 s on


def spar_timeline():
    tl = Timeline()
    tl.add("spar", 5.3, spar_tracks("l"))
    return tl


# ----------------------------------------------------------------------------------------------- posing

class Claws:
    def __init__(self, rig):
        self.rig = rig
        bones = rig.data.bones
        self.a, self.b, self.rest_T, self.rest_pole, self.sign = {}, {}, {}, {}, {}
        for s in "lr":
            m, p = bones[R.bone_name("claw", s, "merus")], bones[R.bone_name("claw", s, "propodus")]
            self.a[s], self.b[s] = m.length, p.length
            S, E, T = m.head_local, p.head_local, p.tail_local
            u = (T - S).normalized()
            pole = (E - S) - u * (E - S).dot(u)
            self.rest_T[s], self.rest_pole[s] = T.copy(), pole.normalized()
            self.sign[s] = R.claw_open_sign(rig, s)
        self.clamped = 0

    def target(self, s, name, body_delta):
        """(hinge point in the armature frame, pole) of a pose for side s, the body posed by body_delta."""
        sx = 1 if s == "l" else -1
        T, pole = CLAW_POSES[name]
        if T is None:
            return body_delta @ self.rest_T[s], body_delta.to_3x3() @ self.rest_pole[s]
        v = body_delta @ Vector((T[0] * sx, T[1], T[2]))
        if name == "scoop": v.z = T[2]
        return v, body_delta.to_3x3() @ Vector((pole[0] * sx, pole[1], pole[2]))

    def pose(self, s, value, body_delta):
        """value: (v0, v1, u) of (pose name, gape)."""
        (n0, g0), (n1, g1), u = value
        T0, P0 = self.target(s, n0, body_delta)
        T1, P1 = self.target(s, n1, body_delta)
        T, pole, gape = T0.lerp(T1, u), P0.lerp(P1, u), g0 + (g1 - g0) * u
        pb = self.rig.pose.bones
        bpy.context.view_layer.update()
        S = pb[R.bone_name("claw", s, "merus")].head.copy()
        a, b = self.a[s], self.b[s]
        d = T - S; L = d.length
        if L > a + b - 1e-3 or L < abs(a - b) + 1e-3:
            self.clamped += 1
            L = min(a + b - 1e-3, max(abs(a - b) + 1e-3, L))
        un = d.normalized()
        x = (a * a - b * b + L * L) / (2 * L); y = math.sqrt(max(0.0, a * a - x * x))
        p = pole - un * pole.dot(un)
        p = p.normalized() if p.length > 1e-6 else Vector((1, 0, 0))
        E = S + un * x + p * y
        R.aim(pb[R.bone_name("claw", s, "merus")], E - S)
        R.aim(pb[R.bone_name("claw", s, "propodus")], S + un * L - E)
        R.bend(pb[R.bone_name("claw", s, "dactyl")], gape * self.sign[s])


def apply_eyes(rig, value, lean):
    pb = rig.pose.bones
    if value is None: v = EYE0
    else:
        v0, v1, u = value; v = lerp(v0, v1, u)
    back, apart, turn_l, turn_r, sock = v
    for s in "lr":
        sx = 1 if s == "l" else -1
        e = pb[R.bone_name("eyestalk", s, "")]
        R.rot_about(e, (0, 1, 0), -lean)                          # upright while the body leans (statocysts)
        if sock: R.rot_about(e, (0, 1, 0), 65 * sx * sock); R.rot_about(e, (1, 0, 0), 8 * sock)   # into the socket
        if back: R.rot_about(e, (1, 0, 0), back * (1 - sock))
        if apart: R.rot_about(e, (0, 1, 0), apart * sx * (1 - sock))
        turn = turn_l if s == "l" else turn_r
        if turn: R.rot_about(e, (0, 0, 1), turn * (1 - sock))


def apply_mouth(rig, value):
    if value is None: return
    v0, v1, u = value
    deg = v0 + (v1 - v0) * u
    if abs(deg) < 1e-3: return
    pb = rig.pose.bones
    for s in "lr":
        R.rot_about(pb[R.bone_name("mouth", s, "")], (1, 0, 0), deg)
        R.rot_about(pb[R.bone_name("mouth", s, "")], (0, 0, 1), (10 if s == "l" else -10) * deg / 35)


def key_acts(rig, gait, frames, timeline_for):
    sc = bpy.context.scene
    pb = rig.pose.bones
    for leg in R.LEGS:
        for con in pb[R.bone_name(leg[0], leg[1], "dactyl")].constraints: con.mute = True
    legs, claws = W.Legs(rig), Claws(rig)
    body_bone = rig.data.bones["body"]
    rig.animation_data_create()
    rig.animation_data.action = bpy.data.actions.new("CrabActs")
    for f in frames:
        t, tl = timeline_for(f)
        R.reset(rig)
        x = W.crab_shift(t)
        rig.location = (x, 0.0, 0.0)
        rig.keyframe_insert("location", frame=f)
        off, lean, yaw, v = gait.body(t)
        bv = tl.at(t, "body")
        up, front = lerp(bv[0], bv[1], bv[2]) if bv else BODY0
        R.body_to(rig, off + Vector((0, 0, up)), tilt_x=front, tilt_y=lean)
        if yaw: R.rot_about(pb["body"], (0, 0, 1), yaw)
        for leg in R.LEGS:
            p, _ = gait.foot(t, leg)
            legs.pose(leg, p - Vector((x, 0.0, 0.0)))
        bpy.context.view_layer.update()
        delta = pb["body"].matrix @ body_bone.matrix_local.inverted()
        apply_eyes(rig, tl.at(t, "eyes"), lean)
        apply_mouth(rig, tl.at(t, "mouth"))
        sway = math.degrees(W.spring(t - 0.04, 2 * math.pi * 2.2, 0.45) / 0.9)
        for s in "lr":
            cv = tl.at(t, "claw_" + s)
            claws.pose(s, cv if cv else (("guard", 10), ("guard", 10), 0.0), delta)
            R.rot_about(pb[R.bone_name("claw", s, "merus")], (0, 0, 1), -sway * (1 if s == "l" else -1))
        for b in pb:
            b.keyframe_insert("location", frame=f)
            b.keyframe_insert("rotation_quaternion", frame=f)
    sc.frame_start, sc.frame_end = frames[0], frames[-1]
    W.log("legs clamped %d, claws clamped %d of %d frames" % (legs.clamped, claws.clamped, len(frames)))
    return claws


# ------------------------------------------------------------------------------------------------ the pawn

def pawn_arc(t_contact, x_pawn):
    """The stand-in pawn's base: walking in (+Y) at PAWN_V, then LaunchPad.ArcVelocity to POND (clearance 1.5)."""
    y_contact = -(BOX_FRONT + 0.3)                                  # its 0.3 m radius touching the box's front
    start = Vector((x_pawn, y_contact, 0.0))
    rise = POND.z - start.z
    apex = max(rise, 0.0) + PINCH_CLEAR
    up = math.sqrt(2 * G * apex)
    t_air = up / G + math.sqrt(2 * max(0.0, apex - rise) / G)
    across = Vector((POND.x - start.x, POND.y - start.y, 0.0)) / t_air

    def at(t):
        if t <= t_contact:
            return start + Vector((0, -PAWN_V * (t_contact - t), 0)), 0.0
        s = min(t - t_contact, t_air)
        return start + across * s + Vector((0, 0, up * s - G * s * s / 2)), s / t_air
    return at, t_air


def make_pawn(sc):
    import bmesh
    me = bpy.data.meshes.new("Pawn"); bm = bmesh.new()
    for r1, r2, z0, h in ((0.30, 0.28, 0.0, 0.10), (0.28, 0.22, 0.10, 0.08), (0.20, 0.11, 0.18, 0.42), (0.19, 0.19, 0.58, 0.05)):
        g = bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=r1, radius2=r2, depth=h)
        bmesh.ops.translate(bm, verts=g["verts"], vec=(0, 0, z0 + h / 2))
    g = bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=0.17)
    bmesh.ops.translate(bm, verts=g["verts"], vec=(0, 0, 0.78))
    bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    m = bpy.data.materials.new("PawnMat"); m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (0.86, 0.84, 0.80, 1); bsdf.inputs["Roughness"].default_value = 0.4
    me.materials.append(m)
    ob = bpy.data.objects.new("Pawn", me); sc.collection.objects.link(ob)
    return ob


def ground_and_pond(sc):
    """Sand up to 2.7 m behind the file, a bank, and water 0.8 m under the beach (where the pinch throws to)."""
    import bmesh
    def plane(name, x0, x1, y0, y1, z0, z1, rgb):
        me = bpy.data.meshes.new(name); bm = bmesh.new()
        vs = [bm.verts.new(v) for v in ((x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1))]
        bm.faces.new(vs); bm.to_mesh(me); bm.free()
        ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob)
        m = bpy.data.materials.new(name + "Mat"); m.use_nodes = True
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Base Color"].default_value = rgb + (1,); bsdf.inputs["Roughness"].default_value = 0.9
        me.materials.append(m)
        return ob, m
    sand, m = plane("Sand", -6, 12, -9, 2.7, 0, 0, (0.50, 0.40, 0.27))
    nt = m.node_tree; bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    chk = nt.nodes.new("ShaderNodeTexChecker"); chk.inputs["Scale"].default_value = 36.0
    chk.inputs["Color1"].default_value = (0.52, 0.42, 0.28, 1); chk.inputs["Color2"].default_value = (0.47, 0.38, 0.25, 1)
    nt.links.new(chk.outputs[0], bsdf.inputs["Base Color"])
    plane("Bank", -6, 12, 2.7, 3.1, 0, -0.9, (0.40, 0.32, 0.22))
    water, wm = plane("Pond", -6, 12, 3.1, 12, -0.8, -0.8, (0.16, 0.30, 0.34))
    bsdf = next(n for n in wm.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); bsdf.inputs["Roughness"].default_value = 0.15


# ------------------------------------------------------------------------------------------------ check

def check(rig, frames, claws_obj):
    sc = bpy.context.scene; pb = rig.pose.bones
    low = {s: 9.0 for s in "lr"}; high = {s: -9.0 for s in "lr"}
    for f in frames:
        sc.frame_set(f)
        for s in "lr":
            tip = rig.matrix_world @ pb[R.bone_name("claw", s, "dactyl")].tail
            hinge = rig.matrix_world @ pb[R.bone_name("claw", s, "propodus")].tail
            low[s] = min(low[s], tip.z, hinge.z); high[s] = max(high[s], tip.z)
    W.log("claw lowest point l %.3f r %.3f m, highest l %.2f r %.2f m" % (low["l"], low["r"], high["l"], high["r"]))


# ------------------------------------------------------------------------------------------------ main

def main():
    bpy.ops.wm.open_mainfile(filepath=R.BLEND)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    rig = bpy.data.objects["Crab_Rig"]
    gait = W.Gait(CRAB, rig)
    tl, t_contact, side = demo_timeline()
    sp = spar_timeline()
    video = list(range(0, 360))                                     # 12.0 s
    spar_frames = list(range(SPAR_F0, SPAR_F0 + 55))

    def timeline_for(f):
        if f >= SPAR_F0: return 5.3 + (f - SPAR_F0) / FPS, sp
        return f / FPS, tl
    frames = video + spar_frames
    claws = key_acts(rig, gait, frames, timeline_for)
    if "check" in OPT:
        W.check(rig, gait, video)
        check(rig, frames, claws)
        for f in (0, 30, 60, 160, 240, 258, 262, 268, 272, 290, 330):
            W.log("t %.2f: %s" % (f / FPS, ", ".join(tl.names(f / FPS)) or "walk"))
    # the pawn stand-in
    x_pawn = W.crab_shift(t_contact) + 0.5
    arc, t_air = pawn_arc(t_contact, x_pawn)
    W.log("pawn: in at %.1f m/s, display from %.2f s, caught at %.2f s, %.2f s in the air to the pond" % (
        PAWN_V, t_contact - DISPLAY_R / PAWN_V, t_contact, t_air))
    n = 0
    if "video" in OPT or "stills" in OPT:
        ground_and_pond(sc)
        n = W.footprints(sc, gait, video)
        pawn = make_pawn(sc)
        for f in video:
            p, spin = arc(f / FPS)
            pawn.location = p
            pawn.rotation_euler = (math.radians(-400 * spin), math.radians(120 * spin), 0.0)
            pawn.keyframe_insert("location", frame=f); pawn.keyframe_insert("rotation_euler", frame=f)
        pawn.hide_render = False
        cam, txt = W.render_setup(sc, int(OPT.get("samples", 16)))
        sc.render.resolution_x, sc.render.resolution_y = int(OPT.get("width", 1280)), int(OPT.get("height", 720))
        head = "게 동작 시험 (사용자 확인 전)"
        names = {"feed": "먹기", "look": "두리번", "spar": "이웃에게 집게", "display": "위협 과시", "pinch": "집어 던지기"}

        def label(f):
            if f >= SPAR_F0: t, tt = timeline_for(f); now = tt.names(t)
            else: t = f / FPS; now = tl.names(t)
            what = " · ".join(names[k] for k in now) or "걷기"
            return "%s — %.2f초: %s\n먹기 0.6초 · 두리번 5.3초 · 폰 대역 2.5 m/s · 위협 과시 7.8초 · 집어 던지기 8.6초" % (
                head, t if f < SPAR_F0 else t, what)

        def on_frame(scene, *_):
            txt.data.body = label(scene.frame_current)
        bpy.app.handlers.frame_change_pre.append(on_frame)

        # the camera: front-left, high enough to see the toss over the shell to the water, following with a lag
        follow, xx = {}, 0.0
        for f in range(-360, 360):
            xx += (W.crab_shift(f / FPS) - xx) * (1 - math.exp(-1.0 / FPS / 0.35))
            if f >= 0: follow[f] = xx

        def cam_at(f, close=False):
            fx = follow[f] if f < SPAR_F0 else W.crab_shift(timeline_for(f)[0])
            if close: W.aim_cam(cam, (fx + 2.2, -4.6, 1.9), (fx + 0.2, -0.2, 0.75), 35)
            else: W.aim_cam(cam, (fx + 3.4, -7.6, 3.1), (fx + 0.7, 0.9, 0.7), 28)
        if "stills" in OPT:
            os.makedirs(R.STILLS, exist_ok=True)
            shots = [(28, "feed_sand"), (40, "feed_mouth"), (176, "look"), (250, "display"), (262, "snap"),
                     (267, "lift"), (271, "toss"), (296, "after"), (SPAR_F0 + 25, "spar")]
            for f, name in shots:
                sc.frame_set(f)
                cam_at(f, close=True)
                on_frame(sc)
                sc.render.filepath = os.path.join(R.STILLS, "crab_acts_%03d_%s.png" % (f, name))
                bpy.ops.render.render(write_still=True)
                W.log("still", sc.render.filepath)
        if "video" in OPT:
            for f in video:
                cam_at(f)
                cam.keyframe_insert("location", frame=f); cam.keyframe_insert("rotation_euler", frame=f)
            ims = sc.render.image_settings
            try: ims.media_type = 'VIDEO'
            except Exception: pass
            ims.file_format = 'FFMPEG'
            sc.render.ffmpeg.format = 'MPEG4'; sc.render.ffmpeg.codec = 'H264'
            sc.render.ffmpeg.constant_rate_factor = 'HIGH'
            sc.frame_start, sc.frame_end = video[0], video[-1]
            sc.render.filepath = os.path.join(R.STILLS, "crab_acts.mp4")
            bpy.ops.render.render(animation=True)
            W.log("video", sc.render.filepath)
        bpy.app.handlers.frame_change_pre.remove(on_frame)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=ACTS_BLEND)
    W.log("saved", ACTS_BLEND, "footprints", n)


if __name__ == "__main__":
    main()
