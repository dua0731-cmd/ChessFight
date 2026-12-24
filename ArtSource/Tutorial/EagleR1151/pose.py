"""The eagle's bones posed from numbers, as the game does it (EagleRig.Apply and the R1151 feathers): each bone's turn is about
the model's own axes from the rest pose, a child's on top of its parent's. For the pictures, and the model the C# follows."""
import numpy as np
from shapes import V, unit, turn, lerp, smooth
import eagle_gen as G

FWD, UP, LEFT = V(0, -1, 0), V(0, 0, 1), V(1, 0, 0)


def swing(a, b, deg):
    """Turns a toward b."""
    return turn(np.cross(a, b), deg)


def quat(m):
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2
        q = [.25 * s, (m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s]
    else:
        i = int(np.argmax(np.diag(m)))
        j, k = (i + 1) % 3, (i + 2) % 3
        s = np.sqrt(max(1e-12, 1 + m[i, i] - m[j, j] - m[k, k])) * 2
        q = [0, 0, 0, 0]
        q[0] = (m[k, j] - m[j, k]) / s
        q[1 + i], q[1 + j], q[1 + k] = .25 * s, (m[j, i] + m[i, j]) / s, (m[k, i] + m[i, k]) / s
    return np.array(q)


def mat(q):
    w, x, y, z = q / np.linalg.norm(q)
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def slerp(a, b, t):
    qa, qb = quat(a), quat(b)
    d = np.dot(qa, qb)
    if d < 0:
        qb, d = -qb, -d
    if d > .9995:
        return mat(qa + (qb - qa) * t)
    th = np.arccos(np.clip(d, -1, 1))
    return mat((np.sin((1 - t) * th) * qa + np.sin(t * th) * qb) / np.sin(th))


class Bird(dict):
    """Degrees, 0 unless set. The names of EagleRig.Bird; plus the feathers' own (spread, tail, face)."""
    def __missing__(self, k):
        return 0.0


LEGS = {"tucked": (12, -82, 2), "reach": (52, -22, -26), "stand": (20, -50, 22), "squat": (46, -104, 46), "hang": (22, -50, 4), "rest": (0, 0, 0)}


def legs(b, name, other=None, x=0.0):
    a = LEGS[name]
    if other:
        a = tuple(lerp(p, q, x) for p, q in zip(a, LEGS[other]))
    for k, v in zip(("thigh", "shank", "foot"), a):
        b[k + "L"] = b[k + "R"] = v


# Standing: the body's middle over the ground, the feet ahead of it, their joints over the ground (m; EagleBody.StandHeight,
# FeetAhead, SoleUnder).
STAND, AHEAD, SOLE = .84, .08, .22


def plant(b, nose, lift=0.0):
    """Both feet flat on the ground under a body that points its nose `nose` degrees down (- up), its middle `lift` m over
    where it usually stands (EagleBody.Stand). Returns the body's turn."""
    body = turn(LEFT, nose)
    hip, knee, ankle = (REST[n + "_L"][0] for n in ("Thigh", "Shank", "Foot"))
    a, c = knee - hip, ankle - knee
    l1, l2 = np.hypot(a @ FWD, a @ UP), np.hypot(c @ FWD, c @ UP)
    r1, r2 = np.degrees(np.arctan2(a @ FWD, -a @ UP)), np.degrees(np.arctan2(c @ FWD, -c @ UP))
    h = body @ hip + V(0, 0, STAND + lift)
    to = body.T @ (V(h[0], -AHEAD, SOLE) - h)
    ahead, below = to @ FWD, -to @ UP
    far = np.clip(np.hypot(ahead, below), abs(l1 - l2) + .01, l1 + l2 - .002)
    line = np.degrees(np.arctan2(ahead, below))
    bend = np.degrees(np.arccos((l1 * l1 + far * far - l2 * l2) / (2 * l1 * far)))
    back = np.degrees(np.arccos((l2 * l2 + far * far - l1 * l1) / (2 * l2 * far)))
    thigh = line + bend - r1
    shank = line - back - r2 - thigh
    for k, v in zip(("thigh", "shank", "foot"), (thigh, shank, nose - thigh - shank)):
        b[k + "L"] = b[k + "R"] = v
    return body


def glide(b, air=0.0):
    b["raiseL"] = b["raiseR"] = 10 + 1.5 * air
    b["handRaiseL"] = b["handRaiseR"] = 9
    b["sweep"], b["elbow"], b["handSweep"], b["twist"] = 1, -1, 2, 2


def fold(b, x):
    """The wings folded against the body, x 0..1: first drawn in level (the Z of a bird's arm), then laid on the flank."""
    p, r = float(smooth(0, .85, x)), float(smooth(.35, 1, x))
    for s in "LR":
        b["raise" + s] = lerp(b["raise" + s], FOLD["raise"], r)
        b["handRaise" + s] = lerp(b["handRaise" + s], FOLD["handRaise"], p)
    for k in ("sweep", "elbow", "handSweep", "twist", "elbowRaise", "handTwist"):
        b[k] = lerp(b[k], FOLD[k], p)
    b["fold"] = x


# (EagleBody.FoldRaise ... FoldHand. The wing is a deep carved plate: the Z of a real bird's arm, 52, -82, 118, crumples it at the elbow)
FOLD = {"raise": -64, "sweep": 95, "elbow": -10, "handSweep": 50, "twist": 0, "elbowRaise": 0, "handRaise": 0, "handTwist": 0}
DOWN = .56


def beat(b, phase, w, mid=6.0, reach=31.0):
    """One wing beat (EagleRig.Beat's shape, fuller with the wrist leading): returns the body's rise (m) and nod (degrees)."""
    p = phase % 1.0
    if p < DOWN:
        x = p / DOWN
        ang, speed = np.cos(x * np.pi), -np.sin(x * np.pi)
    else:
        x = (p - DOWN) / (1 - DOWN)
        ang, speed = -np.cos(x * np.pi), np.sin(x * np.pi)
    # the hand runs behind the arm: its own phase a little later
    ph = (p - .055) % 1.0
    hs = -np.sin(ph / DOWN * np.pi) if ph < DOWN else np.sin((ph - DOWN) / (1 - DOWN) * np.pi)
    us, ds, uh, dh = max(0, speed), max(0, -speed), max(0, hs), max(0, -hs)
    for s in "LR":
        b["raise" + s] = lerp(b["raise" + s], mid + reach * ang, w)
        b["handRaise" + s] = lerp(b["handRaise" + s], 15 * dh - 26 * uh, w)
    b["sweep"] = lerp(b["sweep"], 16 * us - 5 * ds, w)
    b["twist"] = lerp(b["twist"], 9 * ds - 14 * us, w)
    b["elbow"] = lerp(b["elbow"], -34 * us - 2 * ds, w)
    b["elbowRaise"] = lerp(b["elbowRaise"], 5 * ds - 9 * us, w)
    b["handSweep"] = lerp(b["handSweep"], 58 * uh, w)
    b["handTwist"] = lerp(b["handTwist"], 9 * dh - 16 * uh, w)
    b["spread"] = lerp(b["spread"], 4 * dh - 8 * uh, w)
    b["load"] = speed * w                                           # (the air on the feathers: - pressing them up on the way down)
    return -.085 * np.cos((p - .3) * 2 * np.pi) * w, -2.4 * speed * w


def use(module):
    """Poses that eagle from now on: eagle_gen, or Whole/whole_gen (the same bones where both have them)."""
    global G, REST, FLIGHT, SHARE
    G = module
    SHARE = getattr(G, "share", lambda ang: float(np.clip((91.0 - ang) / 82.0, 0, 1)))
    REST = G.all_bones()
    FLIGHT = {n: (par, root, ang, ln) for n, par, root, ang, ln, _ in G.flights()}


use(G)


# What it shows on its face (R1151, dy 12-23: "표정 기능도 있었으면 좋겠어"): the lids (lid + down over the eye, 62 shut, - wide open), the
# lower lids (under + up), the brows (brow + the outer end down, browUp mm), the beak (jaw degrees open, mouth mm the corners up),
# the crest, the eyes' turn, the slant of the upper lids' edges (+ the outer end down, sad; - the inner one, cross).
FACES = {
    "calm": {},
    "displeased": {"lid": 34, "under": 16, "slant": -8, "brow": -20, "browUp": -14, "mouth": -20, "lookYaw": 24, "lookPitch": -4, "headYaw": -16, "headPitch": 6, "headRoll": 7},
    "angry": {"lid": 8, "under": 8, "slant": -10, "brow": -20, "browUp": -20, "jaw": 27, "mouth": -8, "crest": 28, "headPitch": -9},
    "happy": {"lid": 12, "under": 24, "slant": 6, "brow": 11, "browUp": 18, "jaw": 15, "mouth": 18, "crest": 8, "headPitch": -5, "headRoll": -6},
    "surprised": {"lid": -14, "under": -9, "brow": 5, "browUp": 36, "jaw": 24, "crest": 34, "headPitch": -4},
    "sleepy": {"lid": 44, "under": 8, "slant": 8, "brow": 12, "browUp": -12, "lookPitch": -10, "headPitch": 12, "headRoll": 9},
    "sorry": {"lid": 30, "slant": 36, "brow": 46, "browUp": 16, "mouth": -18, "lookPitch": 14, "headPitch": 13, "headRoll": 8, "crest": -6},
    "wink": {"lidR": 58, "underR": 16, "browR": -4, "browUpR": -8, "lidL": -4, "browUpL": 18, "mouth": 16, "jaw": 8, "headRoll": -8},
}


def show(b, name, w=1.0):
    """A face laid over a pose, w 0..1."""
    for k, v in FACES[name].items():
        b[k] = b[k] + v * w


def solve(b, body=None):
    """Every bone's turn from rest and its joint's place, in the model's frame (body: a turn of the whole bird)."""
    D, P = {}, {}
    B0 = np.eye(3) if body is None else body

    def put(name, d, parent=None):
        if name not in REST:
            return
        h, _, par = REST[name]
        par = parent or par
        D[name] = d
        P[name] = h.copy() if par is None else P[par] + D[par] @ (h - REST[par][0])
    put("Body", B0)
    put("Chest", B0 @ swing(FWD, UP, b["breath"]))

    def wing_turn(out, raise_, sweep, twist):
        return swing(out, UP, raise_) @ swing(out, -FWD, sweep) @ swing(FWD, -UP, twist)
    for s, out in (("L", LEFT), ("R", -LEFT)):
        r = b["raise" + s]
        qh = B0 @ wing_turn(out, r, b["sweep"] + b["sweep" + s], b["twist"] + b["twist" + s])
        put("Humerus_" + s, qh)
        qf = qh @ wing_turn(out, b["elbowRaise"], b["elbow"] + b["elbow" + s], 0)
        put("Forearm_" + s, qf)
        hs = b["handSweep"] + b["handSweep" + s]
        q3 = qf @ wing_turn(out, b["handRaise" + s], hs, b["handTwist"])
        put("Hand_" + s, q3)
        inner = B0 @ wing_turn(out, r, 0, (b["twist"] + b["twist" + s]) * .5)
        f = b["fold"]
        for n, (par, root, ang, ln) in FLIGHT.items():
            share = SHARE(ang)
            d = slerp(inner, q3, share)
            fan = -b["spread"] * (share - .15) * (1 if s == "L" else 1)          # (opened: the outer ones further forward)
            extra = fan + f * FOLD_FAN(share)
            m = np.array([1.0 if s == "L" else -1.0, 1, 1])
            dir0 = G.plane_dir(ang) * m
            flex = b["flex" + s][n] if isinstance(b["flex" + s], dict) else 0.0
            d = d @ swing(out, -FWD, extra) @ swing(dir0, UP, flex * .35)
            name = n + "_" + s
            put(name, d, par[:-1] + s)
            if n[0] == "P":
                put(n + "t_" + s, d @ swing(dir0, UP, flex))
        t = b["thigh" + s]
        d = B0 @ swing(-UP, FWD, t)
        put("Thigh_" + s, d)
        d = d @ swing(-UP, FWD, b["shank" + s])
        put("Shank_" + s, d)
        d = d @ swing(-UP, FWD, b["foot" + s])
        put("Foot_" + s, d)
        for i, (yaw, _) in enumerate(G.TOES):
            m = np.array([1.0 if s == "L" else -1.0, 1, 1])
            td = (turn(UP, yaw) @ FWD) * m
            c = b["toes" + s] + b["toes"]
            put(f"Toe{i + 1}_{s}", d @ swing(td, -UP, c * .55))
            put(f"Claw{i + 1}_{s}", D[f"Toe{i + 1}_{s}"] @ swing(td, -UP, c))
    # neck, head and face (NECK: how much of a turn and of a bend its two bones take, the head has the rest)
    y1, y2, p1, p2 = getattr(G, "NECK", (1., 0., 0., .65))
    d = B0 @ swing(FWD, LEFT, b["neckYaw"] * y1) @ swing(FWD, -UP, b["neckPitch"] * p1)
    put("Neck1", d)
    d = d @ swing(FWD, LEFT, b["neckYaw"] * y2) @ swing(FWD, -UP, b["neckPitch"] * p2)
    put("Neck2", d)
    d = d @ swing(FWD, LEFT, b["neckYaw"] * (1 - y1 - y2) + b["headYaw"]) @ swing(FWD, -UP, b["neckPitch"] * (1 - p1 - p2) + b["headPitch"]) @ swing(UP, LEFT, b["headRoll"])
    put("Head", d)
    H = d
    put("Jaw", H @ swing(FWD, -UP, b["jaw"]))
    put("CrestMid", H @ swing(-FWD, UP, b["crest"]))
    for s, m in (("L", np.array([1.0, 1, 1])), ("R", np.array([-1.0, 1, 1]))):
        out = LEFT if s == "L" else -LEFT
        gz = G.GAZE * m
        up_, aside = unit(UP - gz * np.dot(gz, UP)), unit(out - gz * np.dot(gz, out))
        put("Eye_" + s, H @ swing(FWD, LEFT, b["lookYaw"]) @ swing(FWD, UP, b["lookPitch"]))
        lid = b["lid"] + b["lid" + s]
        put("LidUp_" + s, H @ swing(aside, -up_, b["slant"] * np.clip((62 - lid) / 20, 0, 1)) @ swing(up_, gz, lid * getattr(G, "LID_GAIN", 1.) + getattr(G, "LID_MORE", 0.) * float(smooth(0., 20., lid))))
        put("LidLo_" + s, H @ swing(-up_, gz, (b["under"] + b["under" + s]) * getattr(G, "UNDER_GAIN", 1.)))
        put("Brow_" + s, H @ swing(UP, out, b["brow"] + b["brow" + s]))          # (+ : the outer end down, a worried brow)
        P["Brow_" + s] = P["Brow_" + s] + H @ (UP * (b["browUp"] + b["browUp" + s]) * .001)
        put("Mouth_" + s, H)
        P["Mouth_" + s] = P["Mouth_" + s] + H @ (UP * b["mouth"] * .001)
        put("Crest_" + s, H @ swing(-FWD, UP, b["crest"]) @ swing(-FWD, out, b["crest"] * .35))
    d = B0 @ swing(-FWD, -LEFT, b["tailYaw"]) @ swing(-FWD, UP, b["tailPitch"]) @ swing(UP, LEFT, b["tailRoll"])
    put("Tail", d)
    for k in range(-3, 4):
        put(f"TailF{k + 4}", d @ swing(-FWD, LEFT, k * b["tailSpread"]) @ swing(UP, LEFT, k * b["tailCup"]))
    # (the whole tail: its two sides drawn out as far as the outer feathers went)
    for s, m in (("L", 1), ("R", -1)):
        put("TailS_" + s, d @ swing(-FWD, LEFT, m * min(getattr(G, "TAIL_SHUT", 0.) + getattr(G, "TAIL_SIDE", 2.4) * b["tailSpread"], getattr(G, "TAIL_MOST", 90.))) @ swing(UP, LEFT, m * 2.4 * b["tailCup"]))
    if "medal" in b:
        put("Medal", b["medal"])
    else:
        put("Medal", D["Chest"])
    return D, P


def FOLD_FAN(share):
    return -FAN_IN * (1 - share) - FAN_OUT * share


FAN_IN, FAN_OUT = 16.0, 2.0


def skinned(parts, D, P):
    """The parts' points as the pose bends them (the game's own way: up to four bones a point, mixed)."""
    out = []
    for p in parts:
        v = np.zeros_like(p.v)
        tot = np.zeros(len(p.v))
        for bone, w in p.w.items():
            w = np.broadcast_to(np.asarray(w, dtype=float), (len(p.v),))
            v += w[:, None] * ((p.v - REST[bone][0]) @ D[bone].T + P[bone])
            tot += w
        out.append(v / tot[:, None])
    return out
