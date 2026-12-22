"""rm_crab_grip.py - the crab's pinch tied to its claw (R1121, beat 5; the user 12-22: "게 판정이 실제 기물에 안집혔는데
판정이 돼 실제로 집게 손으로 꼬집고 던져야지 ... 프레임별로 손 집게가 기물을 잡는 지 사실적으로 묘사 해").

Not run on its own: rm_bake_crab_clips.py imports it for the strike clips and the claw table.

The old pinch threw whoever stood in a 2.4 x 2.8 m box in front of a crab, wherever its claws were. Now a crab strikes
with one claw at one pawn and the catch is decided by the claw itself:

  the grip point G   a point fixed in the propodus (the palm and the fixed finger): the middle of the largest round
                     body the jaws close on at GRIP_GAPE (measured from the game mesh below: 0.15 m). The device
                     (BeachCrab) knows where G is at every moment of every strike clip from the table this file writes,
                     so the PC that decides needs no model.
  a strike           side L / R x reach Near / Far: the claw is raised and opened wide (OPEN_GAPE), lunges so that G
                     comes to the reach's point (GRIP_H over the sand, REACH's distance and angle from the crab's
                     middle) with the jaws flat (the fingers close sideways round an upright piece), and snaps shut to
                     GRIP_GAPE at SNAP. The body's yaw (BeachCrab, at most CrabGrip.TurnMost) aims it.
  then               caught (a pawn's upright axis within GripR of G, G at its waist): Lift - G carried up and in to
                     the held point over the shoulder, the gape kept at the piece's width - then Toss_<Back|Left|Right>
                     - the swing, the jaws opening at RELEASE, back to guard; or missed: Recoil - the empty claw snaps
                     shut (SHUT_GAPE) and goes back.

Everything is in the rig's frame (front -Y, left +X, up +Z, origin on the sand under the shell's middle); the body
stands at the walk's mean height (W.DROP), as the gestures are baked. The table also carries the merus head S, the
propodus head E and the finger hinge J so the Unity check can lay the model's bones over it.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_anim_crab_acts as A                                    # noqa: E402
W, R = A.W, A.R

FPS = 30
TABLE_JSON = os.path.join(HERE, "claw_table.json")
TABLE_CS = os.path.join(HERE, "claw_table_cs.txt")

GRIP_GAPE = 40.0       # deg past the bind's gape: the inscribed round body is 0.15 m (grip_geometry prints it)
OPEN_GAPE = 66.0       # the strike's open claw: tips 0.58 m apart
SHUT_GAPE = -6.0       # an empty claw snapped shut
GRIP_H = 0.50          # G over the sand at the snap: a pawn's waist (its body 0.15 m round there)
# (G's distance from the crab's middle, its angle from straight ahead toward the claw's own side)
REACH = {"Near": (1.30, 25.0), "Far": (1.65, 50.0)}
# the moments, in frames of 30 fps (so the table's frames are the clips' own): the strike raised and opening by WIND,
# lunged by LUNGE, shut on the grip at SNAP (its last frame - the catch is decided there)
WIND, LUNGE, SNAP = 5, 10, 13
LIFT_F, HELD_F = 10, 14         # Lift: G carried to the held point by LIFT_F, still to HELD_F (the clip's last frame)
SWING_F, RELEASE_F = 9, 3       # Toss: swung onto the throw's pose by SWING_F, the jaws opening from RELEASE_F (let go
                                # while the piece is still clear of the shell's hidden box, the claw well under way)
TOSS_HOLD_F, TOSS_F = 17, 39    # held out there to TOSS_HOLD_F, back at guard at TOSS_F
MISS_F = 33                     # Miss: two empty snaps, back at guard
# where G is held up before the toss (left claw; the right mirrored): searched among these for the flattest jaws and
# the least turn of the wrist from the strike, in front of the face, the piece clear of the shell's hidden box (0.6 m
# ahead of the middle, 1 m high: its base 0.3 m round, its feet GRIP_H under G)
HELD_XS, HELD_YS, HELD_ZS = (0.45, 0.55, 0.65, 0.75, 0.85), (-1.0, -1.1, -1.2, -1.3), (0.85, 0.95, 1.05, 1.15, 1.25)


def unwrap(roll, near):
    """The roll's turn (deg) nearest `near`, so the lerp between two poses takes the short way round."""
    while roll - near > 180: roll -= 360
    while roll - near < -180: roll += 360
    return roll


def log(*a):
    print("[crab grip]", *a, flush=True)


# ----------------------------------------------------------------------------------------------- the grip point

def evaluated_mesh(low):
    dg = bpy.context.evaluated_depsgraph_get()
    ob = low.evaluated_get(dg)
    me = ob.to_mesh()
    co = np.array([tuple(ob.matrix_world @ v.co) for v in me.vertices])
    ob.to_mesh_clear()
    return co


def grip_geometry(rig, low):
    """Per side: G in the propodus bone's frame, the jaws' plane normal in it, and the inscribed radius at GRIP_GAPE."""
    pb = rig.pose.bones
    out = {}
    for s in "lr":
        gd = low.vertex_groups[R.bone_name("claw", s, "dactyl")].index
        gp = low.vertex_groups[R.bone_name("claw", s, "propodus")].index
        dv = [v.index for v in low.data.vertices if any(g.group == gd and g.weight > 0.5 for g in v.groups)]
        pv = [v.index for v in low.data.vertices if any(g.group == gp and g.weight > 0.5 for g in v.groups)]
        R.reset(rig)
        bpy.context.view_layer.update()
        co0 = evaluated_mesh(low)
        dac = pb[R.bone_name("claw", s, "dactyl")]
        J0, M0 = Vector(dac.head), Vector(dac.tail)
        ftip = Vector(max((co0[i] for i in pv), key=lambda p: (Vector(p) - J0).dot((M0 - J0).normalized())))
        fdir = (ftip - J0).normalized()
        R.bend(dac, GRIP_GAPE * R.claw_open_sign(rig, s))
        bpy.context.view_layer.update()
        co = evaluated_mesh(low)
        J, M = Vector(dac.head), Vector(dac.tail)
        fing = np.array([co[i] for i in pv if (Vector(co[i]) - J).dot(fdir) > 0.04])
        dact = np.array([co[i] for i in dv])
        best = (-1.0, None)
        for u in np.arange(0.0, 0.91, 0.01):
            for v in np.arange(0.0, 0.91 - u, 0.01):
                G = J + (ftip - J) * u + (M - J) * v
                g = np.array(tuple(G))
                r = min(np.min(np.linalg.norm(fing - g, axis=1)), np.min(np.linalg.norm(dact - g, axis=1)))
                if r > best[0]: best = (r, G)
        r, G = best
        P = pb[R.bone_name("claw", s, "propodus")]
        n = (M - J).cross(ftip - J).normalized()
        out[s] = dict(G_local=P.matrix.inverted() @ G, n_local=(P.matrix.to_3x3().inverted() @ n).normalized(),
                      radius=r, G_rest=G, tips=(M - ftip).length)
        log("%s: grip point %.3f m past the hinge, round body %.3f m, tips %.3f m apart at gape %.0f" % (
            s, (G - J).length, r, (M - ftip).length, GRIP_GAPE))
    R.reset(rig)
    return out


# ----------------------------------------------------------------------------------------------- posing

def rot_to(a, b):
    a, b = a.normalized(), b.normalized()
    ax = a.cross(b)
    if ax.length < 1e-9:
        if a.dot(b) > 0: return Matrix.Identity(3)
        ax = a.orthogonal()
    return Quaternion(ax.normalized(), a.angle(b)).to_matrix()


class GripClaws(A.Claws):
    """A.Claws with a wrist roll (deg about the propodus' own axis, after it is aimed) and poses given per side in
    the rig's frame (EXPLICIT: (side, name) -> (hinge J, pole, roll)) beside A.CLAW_POSES. A track value may be
    (pose, gape) as before or (pose, gape, roll); a named pose's roll is its own unless the value gives one."""

    def __init__(self, rig):
        super().__init__(rig)
        self.explicit = {}

    def target(self, s, name, body_delta):
        if (s, name) in self.explicit:
            J, pole, _ = self.explicit[(s, name)]
            return body_delta @ J, body_delta.to_3x3() @ pole
        return super().target(s, name, body_delta)

    def roll_of(self, s, v):
        if len(v) > 2: return v[2]
        e = self.explicit.get((s, v[0]))
        return e[2] if e else 0.0

    def pose(self, s, value, body_delta):
        v0, v1, u = value
        super().pose(s, ((v0[0], v0[1]), (v1[0], v1[1]), u), body_delta)
        roll = self.roll_of(s, v0) + (self.roll_of(s, v1) - self.roll_of(s, v0)) * u
        if abs(roll) > 1e-6:
            pb = self.rig.pose.bones
            prop, dac = pb[R.bone_name("claw", s, "propodus")], pb[R.bone_name("claw", s, "dactyl")]
            bpy.context.view_layer.update()
            axis = (prop.tail - prop.head).normalized()
            # the gape was bent about the dactyl's own axis: keep it, turn the propodus (the dactyl rides on it)
            R.rot_about(prop, axis, roll)


def mean_body(rig):
    R.reset(rig)
    R.body_to(rig, (0.0, 0.0, W.DROP))
    bpy.context.view_layer.update()
    pb = rig.pose.bones
    return pb["body"].matrix @ rig.data.bones["body"].matrix_local.inverted()


def solve(rig, claws, geo, s, G, ref=None):
    """The arm that puts the grip point on G with the jaws flat: (J, pole, roll) and how flat (deg off) it came.
    ref: an orientation of the propodus to stay near (the strike's, for the wind-up and the held point), so the
    wrist does not turn over on the way between them."""
    pb = rig.pose.bones
    delta = mean_body(rig)
    S = Vector(pb[R.bone_name("claw", s, "merus")].head)
    P0 = pb[R.bone_name("claw", s, "propodus")].matrix.to_3x3()
    a, b = claws.a[s], claws.b[s]
    gl, nl = geo[s]["G_local"], geo[s]["n_local"]
    c0 = (P0 @ gl).normalized()
    sx = 1 if s == "l" else -1
    d = G - S
    L, rg = d.length, gl.length
    if L > a + rg or L < abs(rg - a): raise ValueError("%s: G %s out of reach (%.3f)" % (s, tuple(G), L))
    un = d.normalized()
    x = (a * a - rg * rg + L * L) / (2 * L)
    h = math.sqrt(max(0.0, a * a - x * x))
    e1 = un.orthogonal().normalized()
    e2 = un.cross(e1).normalized()
    best = None
    for bi in range(0, 360, 2):
        beta = math.radians(bi)
        E = S + un * x + (e1 * math.cos(beta) + e2 * math.sin(beta)) * h
        cw = (G - E).normalized()
        Qa = rot_to(c0, cw) @ P0
        # the elbow: out to the claw's side and up, as the bind pose has it (a penalty in degrees)
        out_dir = Vector((0.7 * sx, 0.0, 0.7)).normalized()
        perp = (E - S) - un * (E - S).dot(un)
        elbow = math.degrees(perp.angle(out_dir - un * out_dir.dot(un))) if perp.length > 1e-6 else 90.0
        for fi in range(0, 360, 2):
            Q = Quaternion(cw, math.radians(fi)).to_matrix() @ Qa
            n = Q @ nl
            tilt = math.degrees(math.acos(min(1.0, abs(n.z))))
            twist = math.degrees((Q @ P0.inverted()).to_quaternion().angle)
            cost = tilt + 0.25 * elbow + 0.05 * twist
            if ref is not None: cost += 0.5 * math.degrees((Q @ ref.inverted()).to_quaternion().angle)
            if best is None or cost < best[0]: best = (cost, tilt, elbow, E, Q)
    cost, tilt, elbow, E, Q = best
    J = E + Q @ Vector((0.0, b, 0.0))
    u = (J - S).normalized()
    pole = ((E - S) - u * (E - S).dot(u)).normalized()
    # pose it without the roll, read the roll that turns the aimed propodus onto Q
    inv = delta.inverted()
    claws.explicit[(s, "_probe")] = (inv @ J, inv.to_3x3() @ pole, 0.0)
    R.reset(rig)
    R.body_to(rig, (0.0, 0.0, W.DROP))
    claws.pose(s, ((("_probe", 0.0)), ("_probe", 0.0), 0.0), delta)
    bpy.context.view_layer.update()
    Qaim = pb[R.bone_name("claw", s, "propodus")].matrix.to_3x3()
    rel = (Q @ Qaim.inverted()).to_quaternion()
    axis = (J - E).normalized()
    ang = math.degrees(rel.angle) * (1 if Vector(rel.axis).dot(axis) >= 0 else -1)
    if ang > 180: ang -= 360
    if ang < -180: ang += 360
    del claws.explicit[(s, "_probe")]
    return dict(J=inv @ J, pole=inv.to_3x3() @ pole, roll=ang, tilt=tilt, elbow=elbow, E=E, Q=Q)


def grip_point(rig, geo, s):
    P = rig.pose.bones[R.bone_name("claw", s, "propodus")]
    return P.matrix @ geo[s]["G_local"]


def grip_axis(rig, geo, s):
    """The jaws' normal, upward: the axis a gripped upright piece keeps while the claw holds it."""
    P = rig.pose.bones[R.bone_name("claw", s, "propodus")]
    n = (P.matrix.to_3x3() @ geo[s]["n_local"]).normalized()
    return n if n.z >= 0 else -n


def reach_point(s, reach):
    rho, ang = REACH[reach]
    sx = 1 if s == "l" else -1
    a = math.radians(ang)
    return Vector((rho * math.sin(a) * sx, -rho * math.cos(a), GRIP_H))


def setup(rig, low):
    """The grip geometry and the explicit poses: strike_<reach> (G on the reach's point), wind_<reach> (raised and
    drawn back on the way there), held (G over the shoulder)."""
    geo = grip_geometry(rig, low)
    claws = GripClaws(rig)
    for s in "lr":
        sx = 1 if s == "l" else -1
        for reach in REACH:
            G = reach_point(s, reach)
            sol = solve(rig, claws, geo, s, G)
            claws.explicit[(s, "strike_" + reach)] = (sol["J"], sol["pole"], sol["roll"])
            log("%s %s: G %s, roll %.0f, jaws %.0f deg off flat, elbow %.0f deg off out-and-up" % (
                s, reach, tuple(round(x, 2) for x in G), sol["roll"], sol["tilt"], sol["elbow"]))
            # the wind-up: G drawn back toward the shoulder and up, the same heading
            mean_body(rig)
            S = Vector(rig.pose.bones[R.bone_name("claw", s, "merus")].head)
            d = G - S
            Gw = S + d.normalized() * max(0.66, 0.78 * d.length) + Vector((0.0, 0.0, 0.22))
            sw = solve(rig, claws, geo, s, Gw, ref=sol["Q"])
            if reach == "Near": near_q, near_roll = sol["Q"], sol["roll"]
            claws.explicit[(s, "wind_" + reach)] = (sw["J"], sw["pole"], unwrap(sw["roll"], sol["roll"]))
            log("   wind: G %s, roll %.0f, jaws %.0f deg off flat" % (tuple(round(x, 2) for x in Gw), sw["roll"], sw["tilt"]))
        best = None
        for hx in HELD_XS:
            for hy in HELD_YS:
                for hz in HELD_ZS:
                    Gh = Vector((hx * sx, hy, hz))
                    if hz - GRIP_H < 1.0 and -hy < 0.6 + 0.3 + 0.05: continue
                    try: sh = solve(rig, claws, geo, s, Gh, ref=near_q)
                    except ValueError: continue
                    turn = math.degrees((sh["Q"] @ near_q.inverted()).to_quaternion().angle)
                    score = sh["tilt"] + 0.5 * turn - 60.0 * (hz - HELD_ZS[0])   # higher is better
                    if best is None or score < best[2] - 1e-6: best = (Gh, sh, score)
        Gh, sh, _ = best
        held_roll = unwrap(sh["roll"], near_roll)
        claws.explicit[(s, "held")] = (sh["J"], sh["pole"], held_roll)
        log("%s held: G %s, roll %.0f, jaws %.0f deg off flat, wrist %.0f deg from the strike's" % (
            s, tuple(round(x, 2) for x in Gh), held_roll, sh["tilt"],
            math.degrees((sh["Q"] @ near_q.inverted()).to_quaternion().angle)))
        # the throw's poses keep the held wrist turn until the piece is gone (the swing back to guard turns it back)
        for name in ("toss_back", "toss_out", "toss_in"):
            J, pole = A.Claws.target(claws, s, name, Matrix.Identity(4))
            claws.explicit[(s, name)] = (J, pole, held_roll)
    return geo, claws


# ----------------------------------------------------------------------------------------------- the clips

EYE0 = A.EYE0
TOSS_EYES = {"Back": (0.0, -45.0), "Left": (45.0, -30.0), "Right": (-45.0, -30.0)}


def toss_pose(side, direction):
    if direction == "Back": return "toss_back"
    return "toss_out" if (side == "l") == (direction == "Left") else "toss_in"


def strike_eyes(side):
    sx = 1 if side == "l" else -1
    return (-8.0, 0.0, 20.0 * sx, 20.0 * sx, 0.0)


def up_eyes(side):
    sx = 1 if side == "l" else -1
    return (-28.0, 4.0, 10.0 * sx, 10.0 * sx, 0.0)


def f(n): return n / FPS


def strike_tracks(side, reach):
    other = "r" if side == "l" else "l"
    return {"claw_" + side: [(0.0, ("guard", 10)), (f(WIND), ("wind_" + reach, OPEN_GAPE)),
                             (f(LUNGE), ("strike_" + reach, OPEN_GAPE)), (f(SNAP), ("strike_" + reach, GRIP_GAPE))],
            "claw_" + other: [(0.0, ("guard", 10)), (f(LUNGE), ("ready", 20))],
            "eyes": [(0.0, EYE0), (f(WIND), strike_eyes(side))],
            "mouth": [(0.0, 0.0)]}


def lift_tracks(side, reach):
    other = "r" if side == "l" else "l"
    return {"claw_" + side: [(0.0, ("strike_" + reach, GRIP_GAPE)), (f(LIFT_F), ("held", GRIP_GAPE)),
                             (f(HELD_F), ("held", GRIP_GAPE))],
            "claw_" + other: [(0.0, ("ready", 20))],
            "eyes": [(0.0, strike_eyes(side)), (f(LIFT_F), up_eyes(side))],
            "mouth": [(0.0, 0.0), (f(LIFT_F), 12.0)]}


def toss_tracks(side, direction):
    """The swing has one ease from the held point to the throw's pose; the jaws open on their own keys (let go at
    RELEASE_F, nearly the swing's fastest), so the claw is moving when the piece leaves it."""
    other = "r" if side == "l" else "l"
    turn, up = TOSS_EYES[direction]
    tp = toss_pose(side, direction)
    return {"claw_" + side: dict(swing=[(0.0, "held"), (f(SWING_F), tp), (f(TOSS_HOLD_F), tp), (f(TOSS_F), "guard")],
                                 gape=[(0.0, GRIP_GAPE), (f(RELEASE_F), GRIP_GAPE), (f(RELEASE_F + 3), 50.0),
                                       (f(TOSS_HOLD_F), 45.0), (f(TOSS_F), 10.0)]),
            "claw_" + other: [(0.0, ("ready", 20)), (f(TOSS_HOLD_F), ("ready", 20)), (f(TOSS_F), ("guard", 10))],
            "eyes": [(0.0, up_eyes(side)), (f(SWING_F + 3), (up, 6.0, turn, turn, 0.0)),
                     (f(TOSS_HOLD_F + 12), (up, 6.0, turn, turn, 0.0)), (f(TOSS_F), EYE0)],
            "mouth": [(0.0, 12.0), (f(TOSS_HOLD_F), 0.0)]}


def miss_tracks(side, reach):
    """The empty claw: snapped shut, opened a little and snapped again, then back to guard."""
    other = "r" if side == "l" else "l"
    st = "strike_" + reach
    return {"claw_" + side: [(0.0, (st, GRIP_GAPE)), (f(2), (st, SHUT_GAPE)), (f(5), (st, 14.0)), (f(7), (st, SHUT_GAPE)),
                             (f(12), (st, SHUT_GAPE)), (f(MISS_F), ("guard", 10))],
            "claw_" + other: [(0.0, ("ready", 20)), (f(12), ("ready", 20)), (f(MISS_F), ("guard", 10))],
            "eyes": [(0.0, strike_eyes(side)), (f(12), strike_eyes(side)), (f(MISS_F), EYE0)],
            "mouth": [(0.0, 0.0)]}


def clip_list():
    """(name, spec, frames): the strike's 18 clips. spec: dict(kind="grip", tracks=..., side=...)."""
    out = []
    for s, S in (("l", "L"), ("r", "R")):
        for reach in REACH:
            out.append(("AN_Crab_Strike_%s_%s" % (S, reach), dict(kind="grip", side=s, tracks=strike_tracks(s, reach)), SNAP))
            out.append(("AN_Crab_Lift_%s_%s" % (S, reach), dict(kind="grip", side=s, tracks=lift_tracks(s, reach)), HELD_F))
            out.append(("AN_Crab_Miss_%s_%s" % (S, reach), dict(kind="grip", side=s, tracks=miss_tracks(s, reach)), MISS_F))
        for d in ("Back", "Left", "Right"):
            out.append(("AN_Crab_Toss_%s_%s" % (S, d), dict(kind="grip", side=s, tracks=toss_tracks(s, d)), TOSS_F))
    return [(n, spec, list(range(0, last + 1))) for n, spec, last in out]


def claw_value(track, t):
    """A claw track's value at t for GripClaws.pose: plain keys, or the toss's swing / gape pair."""
    if isinstance(track, dict):
        p0, p1, u = A.track(track["swing"], t)
        g0, g1, v = A.track(track["gape"], t)
        g = g0 + (g1 - g0) * v
        return (p0, g), (p1, g), u
    return A.track(track, t)


def pose_grip(rig, claws, spec, t):
    """The claws, eyes and mouth at clip time t, the body at the walk's mean height (as the other gestures)."""
    tr = spec["tracks"]
    R.reset(rig)
    R.body_to(rig, (0.0, 0.0, W.DROP))
    bpy.context.view_layer.update()
    delta = rig.pose.bones["body"].matrix @ rig.data.bones["body"].matrix_local.inverted()
    A.apply_eyes(rig, A.track(tr["eyes"], t), 0.0)
    m = A.track(tr["mouth"], t)
    A.apply_mouth(rig, m)
    for side in "lr":
        key = "claw_" + side
        claws.pose(side, claw_value(tr[key], t) if key in tr else (("guard", 10), ("guard", 10), 0.0), delta)


# ----------------------------------------------------------------------------------------------- the table

def to_host(v):
    """The rig's frame to BeachCrab's (Unity, left-handed): front -Y -> +x, up +Z -> +y, the crab's left +X -> +z."""
    return (-v[1], v[2], v[0])


def write_table(rows, geo, cs_path):
    """rows: [(clip, [(G, J, E, N), ...])] in the rig's frame. Writes claw_table.json and the C# table (host frame)."""
    data = dict(fps=FPS, frame="BeachCrab local: x front, y up, z the crab's left (rig: -Y, +Z, +X)",
                grip_gape=GRIP_GAPE, open_gape=OPEN_GAPE, grip_h=GRIP_H, reach=REACH,
                frames=dict(wind=WIND, lunge=LUNGE, snap=SNAP, lift=LIFT_F, held=HELD_F, swing=SWING_F,
                            release=RELEASE_F, toss=TOSS_F, miss=MISS_F),
                grip=dict((s, dict(radius=round(geo[s]["radius"], 4), tips=round(geo[s]["tips"], 4))) for s in "lr"),
                walk=dict(drop=W.DROP, bob=W.BOB, tilt=W.TILT, yaw=W.YAW, duty=W.DUTY, body_head=0.5944,
                          crabs=[dict(M=c["M"], phi0=c["phi0"]) for c in W.CRABS]),
                clips={})
    for name, frames in rows:
        data["clips"][name] = dict(G=[[round(x, 5) for x in to_host(r[0])] for r in frames],
                                   J=[[round(x, 5) for x in to_host(r[1])] for r in frames],
                                   E=[[round(x, 5) for x in to_host(r[2])] for r in frames],
                                   N=[[round(x, 5) for x in to_host(r[3])] for r in frames])
    with open(TABLE_JSON, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(data, fh, indent=1)
    lines = ["// <auto-generated> by ArtSource/PawnRush/RoyalMenagerieModels/animals/crab/rm_bake_crab_clips.py",
             "// (rm_crab_grip.write_table): do not edit by hand - bake again. claw_table.json is the same table.",
             "namespace ChessFight.PawnRush",
             "{",
             "    static partial class CrabGrip",
             "    {",
             "        // the strike clips, in the order of TableStart; per frame (30 fps) the grip point G, the hinge J, the",
             "        // propodus head E (x, y, z in BeachCrab's frame, the body at the walk's mean height) and the jaws' normal N",
             "        static readonly string[] TableClips =",
             "        {"]
    names = [n for n, _ in rows]
    for n in names: lines.append('            "%s",' % n)
    lines += ["        };", "", "        static readonly int[] TableStart =", "        {"]
    at, starts = 0, []
    for _, frames in rows:
        starts.append(at); at += len(frames)
    starts.append(at)
    lines.append("            " + ", ".join(str(x) for x in starts) + ",")
    lines += ["        };", "", "        static readonly float[] TableData =", "        {"]
    for name, frames in rows:
        lines.append("            // %s" % name)
        for r in frames:
            lines.append("            " + ", ".join("%.5ff" % x for v in r for x in to_host(v)) + ",")
    lines += ["        };", "    }", "}", ""]
    with open(cs_path, "w", encoding="utf-8", newline="") as fh:
        fh.write("\r\n".join(lines))
    log("table: %d clips, %d frames -> %s, %s" % (len(rows), at, TABLE_JSON, cs_path))
