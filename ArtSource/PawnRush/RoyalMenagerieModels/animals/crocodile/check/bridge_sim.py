"""Whole-bridge sim of the four BridgeCrocodiles (RoyalMenagerieMovers.cs) against pawns crossing: counts of hunts begun
(Track), Locks (rears) and bites, for the rule before 12-22 ('old'), the 12-22 second pass ('now') and the stalk ('stalk').
Straight bridge (the real one bows 1.2 m over 19.8 m): x = off its middle line (+ in), z = along it.
12-22 4th order (the bite only between the jaws): `amb GRIP=True LEAD=True STILL_NEAR=.3 REACH_ONLY=True` is the C# now
(the nearest within GRIP_R .35 of the ring, ring NEAR 1.0 .. FAR 1.6 in; it rears CrocLead before they get to its spot;
standing, within .3; only someone its jaws reach across)."""
import math, random, re, sys

# ---- constants (RoyalMenagerieTimes.cs) ----
BRIDGE_LEN, BRIDGE_W = 19.8, 2.8
EDGE = BRIDGE_W * .5
LANE0 = EDGE + 1.0; LANE1 = LANE0 + 1.6; TURN_R = (LANE1 - LANE0) * .5
CROC_V = 1.0
SNAP_R, SNAP_TRACK, SNAP_LOCK, LUNGE_T = 4.5, .6, .45, .22
SNAP_HIT_R, REACH_NEAR, REACH_FAR, REACH_PAST, APART = 1.2, .5, 1.8, 1.2, 2.5
SHOULDER, SWIM_MAX, RETURN_MAX, RETURN_V, ACC, BRAKE = .9, 3.8, 2.2, 1.4, 3.0, 3.0
TURN_MAX, TURN_STILL, TURN_ACC = 110.0, 70.0, 360.0
TRACK_MAX, PLAN_R, ARC_V, APPROACH, PLAN_KEEP, TRACK_GO = 4.0, .6, 1.0, .4, .9, 3.2
JOIN_MIN, JOIN_MAX, JOIN_R, MERGE_T = 1.0, 10.0, .9, .8
LOCK_H = .6
DT = .02
PLAN_STEP, PLAN_MAX = .05, 320
# the stalk (proposal): its lane (root off the middle line), how far ahead of them it keeps (s of their speed), the turns
# it tries, how long it may stalk, the commit's first guess and its most (s)
P = dict(STALK_LANE=EDGE + 1.95, STALK_T=.8, STALK_RS=(1.5, 1.0, .6), STALK_MAX=10.0, COMMIT_TAU=1.8, COMMIT_MAX=2.4,
         STALK_GAIN=1.2, AMBUSH=1.0, PRED_SLACK=.4, PRED_FROM=6.0,
         STILL_V=.5, AMB_NEAR=.5, AMB_STEP=.4, AMB_TRIES=16, AMB_MAX=4.0, AMB_LATE=.2, AMB_TRACK=6.0, AMB_EARLY=.3,
         AMB_LATE_M=2.5, AMB_SLOW=.5, AMB_PACE=1.6, RETURN_HUNTS=True, RETURN_SETTLE=.5, EARLIEST=False, RUN_EST=False, TURN_FLOOR=True, HOLD_MAX=1.0, STALK=False, LEAD_M=3.0, FOLLOW_LANE=EDGE + 2.4, FOLLOW_MAX=10.0, AHEAD=8.0, AHEAD_MIN=4.0, STALK_PER_SIDE=True, START_BACK=7.0, WATCH_BACK=4.0, RING_DEEP=True, ACROSS=False, FAR_WAIT=.4, LURK_V=.4, GRIP=False, GRIP_R=.35, NEAR=1.0, FAR=1.6, LEAD=False, LEAD_EARLY=.1, STILL_NEAR=1.0, RECHOOSE_M=1.0, REACH_ONLY=False, STILL_RECHOOSE=False, SNAP=False, HOLD=.1,
         GATE=0.0, SHIFT=0.0, SPARE=0.0, SHIFT_FROM=.1, REAR_LATE=99.0, FOLLOW_T=0.0, FOLLOW_M=0.0, VARY=0.0, BOB=0.0)   # FOLLOW_T s into its rearing the spot still goes with them, at most FOLLOW_M; SPARE s it is at its spot before it must rear; REAR_LATE m past its spot it no longer rears but chooses again; VARY, BOB: the runners' pace slowly up and down, and with each stride (parts of it). 12-22 5th pass: GATE deg/s its loop may turn as a hunt begins (0 any); SHIFT m a rearing's spot goes to where they will be
BOARD = {}
OFFS = []   # how far past its ring (along, the way they go) the one it hunts was as each pair of jaws shut

def load_paths(path):
    txt = open(path, encoding="utf-8-sig").read()
    out = {}
    for name in ("CrocHuntPath", "CrocMissPath"):
        m = re.search(name + r"\s*=\s*\{(.*?)\};", txt, re.S)
        nums = [float(x.rstrip("f")) for x in re.findall(r"-?\d+\.\d+f", m.group(1))]
        out[name] = [nums[i:i + 4] for i in range(0, len(nums), 4)]
    return out["CrocHuntPath"], out["CrocMissPath"]

import os
HUNT, MISS = load_paths(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../../../../Assets/Scripts/PawnRush/RoyalMenagerieTimes.CrocodileCatch.cs"))
FPS = 30.0
def path_end(miss): return ((len(MISS) if miss else len(HUNT)) - 1) / FPS

def fwd(y): r = math.radians(y); return (math.sin(r), math.cos(r))
def yaw_of(v): return math.degrees(math.atan2(v[0], v[1]))
def dang(a, b): return (b - a + 180.0) % 360.0 - 180.0
def add(a, b, k=1.0): return (a[0] + b[0] * k, a[1] + b[1] * k)
def sub(a, b): return (a[0] - b[0], a[1] - b[1])
def norm(a): return math.hypot(a[0], a[1])
def lerp(a, b, k): return a + (b - a) * k
def clamp(x, a, b): return a if x < a else b if x > b else x
def move_towards(a, b, d): return b if abs(b - a) <= d else a + math.copysign(d, b - a)

def side_of(k): return 1.0 if k < 2 else -1.0
def stretch(k):
    half, end = BRIDGE_LEN * .5, (3.6 if side_of(k) > 0 else 1.4)
    return (end, half - .9) if k % 2 == 0 else (half + .9, BRIDGE_LEN - end)
def reach(k):
    a0, a1 = stretch(k); end = 3.4 if side_of(k) > 0 else 1.0
    return max(a0 - REACH_PAST, end), min(a1 + REACH_PAST, BRIDGE_LEN - end)
def loop_len(k):
    a0, a1 = stretch(k); return 2 * (a1 - a0 - 2 * TURN_R) + 2 * math.pi * TURN_R
def loop_pt(k, t):
    a0, a1 = stretch(k); side = side_of(k); straight = a1 - a0 - 2 * TURN_R; L = loop_len(k)
    u = (t * CROC_V + (0.0 if k < 2 else L * .5)) % L
    mid, arc = (LANE0 + LANE1) * .5, math.pi * TURN_R
    if u < straight: along, off = a0 + TURN_R + u, LANE0
    else:
        u -= straight
        if u < arc: w = u / TURN_R; along, off = a1 - TURN_R + TURN_R * math.sin(w), mid - TURN_R * math.cos(w)
        else:
            u -= arc
            if u < straight: along, off = a1 - TURN_R - u, LANE1
            else: u -= straight; w = u / TURN_R; along, off = a0 + TURN_R - TURN_R * math.sin(w), mid + TURN_R * math.cos(w)
    return (side * off, along)
def croc_loop(k, t):
    p = loop_pt(k, t); q = loop_pt(k, t + .05)
    return p, yaw_of(sub(q, p))

def path_pose(miss, h, along, path_dir, side):
    t = MISS if miss else HUNT; n = len(t)
    f = clamp(h * FPS, 0, n - 1); i = min(int(f), n - 2); s = f - i
    x, y, z, w = [lerp(t[i][c], t[i + 1][c], s) for c in range(4)]
    w = math.radians(w); a = along - path_dir * y
    return (side * (EDGE + x), a), yaw_of((math.sin(w) * side, math.cos(w) * path_dir))

def on_bridge(p): return .4 < p[1] < BRIDGE_LEN - .4 and abs(p[0]) <= EDGE + .4
def watched(p):
    """On the bridge, or coming to it (WATCH_BACK m before an end, heading in)."""
    a = p.pos[1]
    if on_bridge(p.pos): return True
    return abs(p.pos[0]) <= EDGE + .4 and (-P["WATCH_BACK"] < a <= .4 and p.va > .5 or BRIDGE_LEN - .4 <= a < BRIDGE_LEN + P["WATCH_BACK"] and p.va < -.5)
def ring_for(k, p, slack):
    side = side_of(k); lo, hi = reach(k)
    off = clamp(p[0] * side, EDGE - REACH_FAR, EDGE - REACH_NEAR) * side; along = clamp(p[1], .6, BRIDGE_LEN - .6)
    if along < lo - slack or along > hi + slack: return None
    return (off, clamp(along, lo, hi))

def wrap(a):
    a %= 2 * math.pi
    return a + 2 * math.pi if a < 0 else a
def csc(kind, p, y, g, gy, r):
    f0, f1 = math.radians(90 - y), math.radians(90 - gy)
    t0 = 1 if kind in (0, 2) else -1; t1 = 1 if kind in (0, 3) else -1
    c0x, c0z = p[0] - t0 * r * math.sin(f0), p[1] + t0 * r * math.cos(f0)
    c1x, c1z = g[0] - t1 * r * math.sin(f1), g[1] + t1 * r * math.cos(f1)
    dx, dz = c1x - c0x, c1z - c0z; d = math.hypot(dx, dz); a = math.atan2(dz, dx)
    if t0 == t1: th, l = a, d
    else:
        if d < 2 * r: return None
        l = math.sqrt(d * d - 4 * r * r); th = a + t0 * math.atan2(2 * r, l)
    return [t0, 0, t1], [wrap(t0 * (th - f0)) * r, l, wrap(t1 * (f1 - th)) * r]
def walk(p, y, turn, ln, dist, r):
    f = math.radians(90 - y); x, z = p
    for t, L in zip(turn, ln):
        if dist <= 1e-6: break
        d = min(dist, L)
        if t == 0: x += math.cos(f) * d; z += math.sin(f) * d
        else:
            cx, cz = x - t * r * math.sin(f), z + t * r * math.cos(f)
            f += t * d / r; x, z = cx + t * r * math.sin(f), cz - t * r * math.cos(f)
        dist -= d
    return (x, z), 90 - math.degrees(f)

def run_time(l, v0, vmax):
    """Time to swim a straight l from v0 back to v0, speeding up to vmax at ACC and braking at BRAKE."""
    if vmax <= v0 or l <= 0: return l / max(v0, 1e-3)
    d_up = (vmax * vmax - v0 * v0) / (2 * ACC) + (vmax * vmax - v0 * v0) / (2 * BRAKE)
    if l <= d_up:
        vp = math.sqrt(v0 * v0 + l * 2 * ACC * BRAKE / (ACC + BRAKE))
        return (vp - v0) / ACC + (vp - v0) / BRAKE
    return (vmax - v0) / ACC + (vmax - v0) / BRAKE + (l - d_up) / vmax

class Croc:
    def vmax_for(s, straight):
        return SWIM_MAX if s.does != "Return" and straight >= 2.0 else straight

    def __init__(s, k, rule):
        s.k, s.rule, s.side = k, rule, side_of(k)
        s.does = "Idle"; s.since = 0.0; s.target = None; s.tried = -9.0
        s.at, s.yaw = croc_loop(k, 0.0); s.speed = CROC_V; s.turn = 0.0
        s.plan = []; s.plan_arc = []; s.plan_len = 0.0; s.plan_at = 0; s.plan_yaw = 0.0; s.plan_along = 0.0; s.left = 0.0
        s.frame_along = -99.0; s.ring = None; s.join_at = 0.0; s.caught = False; s.path_dir = 1.0; s.est = 0.0
        s.closing = False; s.arcv = ARC_V; s.replan_at = -9.0; s.ready_at = -99.0; s.va = 0.0; s.stalk_dir = 1.0; s.merge_from = None
        s.snaps = s.locks = s.bites = s.gave = s.commits = s.uncommits = s.follows = 0
        s.spot_min = 9.0; s.track_time = 0.0; s.max_speed = 0.0

    def plan_to(s, g, gy, approach, most, straight, r, keep, arcv=ARC_V):
        gf = fwd(gy); sh = add(s.at, fwd(s.yaw), SHOULDER); pre = add(g, gf, SHOULDER - approach)
        best = None
        for kind in range(4):
            c = csc(kind, sh, s.yaw, pre, gy, r)
            if c is None: continue
            turn, ln = c[0] + [0], c[1] + [approach]
            total = sum(ln); arcs = ln[0] + ln[2]
            est = arcs / arcv + (run_time(ln[1], arcv, s.vmax_for(straight)) if P["RUN_EST"] else ln[1] / straight) + ln[3] / straight + .45
            if best is not None and est >= best[0] or est > most or total > (PLAN_MAX - 1) * PLAN_STEP: continue
            if keep and not s.keeps_off(sh, s.yaw, turn, ln, total, r): continue
            best = (est, turn, ln, total)
        if best is None: return False
        est, turn, ln, total = best
        n = min(PLAN_MAX, int(math.ceil(total / PLAN_STEP)) + 1)
        s.plan = []; s.plan_arc = []
        for i in range(n):
            d = min(i * PLAN_STEP, total)
            s.plan.append(walk(sh, s.yaw, turn, ln, d, r)[0])
            seg = 0 if d < ln[0] else 1 if d < ln[0] + ln[1] else 2 if d < ln[0] + ln[1] + ln[2] else 3
            s.plan_arc.append(turn[seg] != 0)
        s.plan_len, s.plan_at, s.plan_yaw, s.est, s.arcv = total, 0, gy, est, arcv
        return True

    def keeps_off(s, sh, yaw, turn, ln, total, r):
        lo, hi = reach(s.k); d = .5
        while d < total - 1.0:
            q = walk(sh, yaw, turn, ln, d, r)[0]; off = q[0] * s.side
            if off < EDGE + PLAN_KEEP or off > EDGE + 4.3 or q[1] < lo - .6 or q[1] > hi + .6: return False
            d += .1
        return True

    def follow(s):
        sh = add(s.at, fwd(s.yaw), SHOULDER); best, bd = s.plan_at, 1e9
        for i in range(s.plan_at, min(len(s.plan), s.plan_at + 20)):
            d = norm(sub(s.plan[i], sh))
            if d < bd: best, bd = i, d
        s.plan_at = best; return bd

    def plan_point(s, d):
        if d >= s.plan_len or len(s.plan) < 2: return add(s.plan[-1], fwd(s.plan_yaw), max(d - s.plan_len, 0))
        f = d / PLAN_STEP; i = min(int(f), len(s.plan) - 2); k = clamp(f - i, 0, 1)
        return (lerp(s.plan[i][0], s.plan[i + 1][0], k), lerp(s.plan[i][1], s.plan[i + 1][1], k))

    def swim_plan(s, now, want_fn):
        sh = add(s.at, fwd(s.yaw), SHOULDER)
        here = min(s.plan_at * PLAN_STEP, s.plan_len); la = clamp(.3 + .2 * s.speed, .3, .7)
        s.left = s.plan_len - here
        to = sub(s.plan_point(here + la), sh)
        err = dang(s.yaw, yaw_of(to)) if norm(to) > 1e-3 else dang(s.yaw, s.plan_yaw)
        most = lerp(TURN_STILL, TURN_MAX, clamp(s.speed / 1.5, 0, 1))
        wish = math.degrees(2 * max(s.speed, .25) * math.sin(math.radians(err)) / la)
        s.turn = move_towards(s.turn, clamp(wish, -most, most), TURN_ACC * DT)
        want = want_fn(now)
        for i in range(s.plan_at, len(s.plan), 4):
            if s.plan_arc[i]:
                want = min(want, math.sqrt(s.arcv ** 2 + 2 * BRAKE * (i - s.plan_at) * PLAN_STEP)); break
        want *= lerp(.3, 1, clamp(math.cos(math.radians(err)), 0, 1))
        if P["TURN_FLOOR"]: want = max(want, math.radians(abs(s.turn)) * PLAN_R) if s.left > .3 else want
        s.speed = move_towards(s.speed, want, (ACC if want > s.speed else BRAKE) * DT)
        sh = add(sh, fwd(s.yaw + s.turn * DT * .5), s.speed * DT)
        s.yaw = dang(0, s.yaw + s.turn * DT)
        s.at = add(sh, fwd(s.yaw), -SHOULDER)
        if abs(s.turn) > 60: s.spot_min = min(s.spot_min, s.speed)
        s.max_speed = max(s.max_speed, s.speed)

    def lock_pose(s, along): return path_pose(False, LOCK_H, along, 1.0, s.side)

    def plan_track(s, along, most):
        g, gy = s.lock_pose(along)
        if not s.plan_to(g, gy, APPROACH, most, 2.0, PLAN_R, True): return False
        s.plan_along = along; return True

    def plan_join(s, now):
        tau = JOIN_MIN
        while tau <= JOIN_MAX + 1e-3:
            g, gy = croc_loop(s.k, now + tau)
            if s.plan_to(g, gy, 0.0, tau, RETURN_V, JOIN_R, True): s.join_at = now + tau; return
            tau += .25
        s.join_at = now + JOIN_MAX; g, gy = croc_loop(s.k, s.join_at)
        if not s.plan_to(g, gy, 0.0, 99, RETURN_V, JOIN_R, True): s.plan_to(g, gy, 0.0, 99, RETURN_V, JOIN_R, False)

    def snap_x(s, x, fresh):
        # 12-22 4th pass: the shallow bite's line or the deep one's (no blend), kept HOLD past halfway while tracking
        depth = EDGE - x * s.side; mid = (REACH_NEAR + REACH_FAR) * .5
        pick = getattr(s, "deep_pick", None)
        if fresh or pick is None: pick = depth >= mid
        elif pick and depth < mid - P["HOLD"]: pick = False
        elif not pick and depth > mid + P["HOLD"]: pick = True
        s.deep_pick = pick
        return (EDGE - (REACH_FAR if pick else REACH_NEAR)) * s.side

    def home(s, now, gave):
        if gave: s.gave += 1
        s.target = None; s.closing = False
        if s.rule == "old": s.does = "Idle"; s.since = now; s.at, s.yaw = croc_loop(s.k, now); return
        s.does = "Return"; s.since = now; s.plan_join(now)

    def taken(s, crocs, one, ring):
        for c in crocs:
            if c is s or c.does in ("Idle", "Return", "Stalk"): continue
            if c.does != "Recover" and c.target is one: return True
            if c.side == s.side and abs(c.frame_along - ring[1]) < APART: return True
        return False

    def nearest(s, crocs, pawns):
        best, bd = None, 1e9
        for p in pawns:
            if not p.live: continue
            d = norm(sub(p.pos, s.at))
            if s.rule in ("pred", "amb"):
                lo, hi = reach(s.k); a = p.pos[1] + p.va * 1.5
                if not on_bridge(p.pos) or not lo - .3 <= a <= hi + .3 or abs(p.pos[1] - s.at[1]) > P["PRED_FROM"] or d >= bd: continue
                r = (side_of(s.k) * (EDGE - .5), clamp(a, lo, hi))
                if s.taken(crocs, p, r): continue
                best, bd = p, d; continue
            if not on_bridge(p.pos) or d > SNAP_R or d >= bd: continue
            r = ring_for(s.k, p.pos, .3)
            if r is None or s.taken(crocs, p, r): continue
            best, bd = p, d
        return best

    def step(s, now, crocs, pawns):
        u = now - s.since; s.now = now
        if s.does == "Stalk":
            s.stalk_tick(now, crocs)
            return s.move(now)
        if s.does == "Idle" or s.does == "Return" and s.rule == "amb" and P["RETURN_HUNTS"] and u > P["RETURN_SETTLE"]:
            if s.does == "Idle" and P["GATE"] and s.loop_turn(now) > P["GATE"]: return s.move(now)
            if now - s.tried >= .1 and s.rule == "amb":
                s.tried = now
                for one in sorted((p for p in pawns if p.live and watched(p)), key=lambda p: norm(sub(p.pos, s.at))):
                    lo, hi = reach(s.k); a, va = one.pos[1], one.va
                    inside = lo - .3 <= a <= hi + .3
                    coming = abs(va) >= P["STILL_V"] and ((hi - a) * va > 0 or (lo - a) * va > 0)
                    if not (inside or coming): continue
                    if P["REACH_ONLY"]:   # only someone its jaws can get to across (the rest is the far crocodile's)
                        depth = EDGE - one.pos[0] * s.side
                        if not (REACH_NEAR - SNAP_HIT_R <= depth <= REACH_FAR + SNAP_HIT_R): continue
                    if P["ACROSS"] and s.across(now, crocs, one): continue
                    if s.try_claim(now, crocs, one): break
                    if P["STALK"] and s.want_stalk_on(crocs, one, now): break
            elif now - s.tried >= .1:
                s.tried = now
                one = s.nearest(crocs, pawns)
                if one is not None:
                    r = ring_for(s.k, one.pos, .3)
                    if s.rule == "pred" or s.rule == "amb" and not P["RING_DEEP"]: r = (side_of(s.k) * (EDGE - .5), s.aim(one, 0.0))
                    elif s.rule == "amb": r = (ring_for(s.k, one.pos, 99.0)[0], s.aim(one, 0.0))
                    if s.rule == "amb" and P["SNAP"]: r = (s.snap_x(r[0], True), r[1])
                    if s.rule == "old": go = True
                    elif s.rule == "now": go = s.plan_track(r[1], TRACK_GO)
                    elif s.rule == "pred": go = s.plan_pred(one, TRACK_GO)
                    elif s.rule == "amb": go = s.choose_lock(now, one, TRACK_GO)
                    else: go = s.start_stalk(now, one, r)
                    if go:
                        s.ring, s.frame_along, s.target = r, r[1], one
                        s.does, s.since = "Track", now; s.snaps += 1
        elif s.does == "Track":
            s.track_time += DT
            p = s.target
            r = ring_for(s.k, p.pos, 1.0) if p.live and on_bridge(p.pos) else None
            if s.rule in ("pred", "amb") and p.live and watched(p): r = ((ring_for(s.k, p.pos, 99.0)[0] if s.rule == "amb" and P["RING_DEEP"] else side_of(s.k) * (EDGE - .5)), s.aim(p, 0.0))
            if r is not None and s.rule == "amb" and P["SNAP"]: r = (s.snap_x(r[0], False), r[1])
            if r is None or s.taken(crocs, p, r): s.home(now, True); return s.move(now)
            s.ring, s.frame_along = r, r[1]
            if s.rule == "old":
                if u >= SNAP_TRACK: s.rear(now, r[1])
            elif s.rule == "amb":
                s.amb_step(now, p, u); return s.move(now)
            elif s.rule == "pred":
                s.va = p.va
                rem = max(s.est - (now - s.planned_at), .0)
                aP = s.aim(p, rem)
                if s.follow() > .35 or abs(aP - s.plan_along) > P["PRED_SLACK"]:
                    if not s.plan_pred(p, max(TRACK_MAX - u, .5)):
                        s.home(now, True); return s.move(now)
                if u >= SNAP_TRACK and s.at_lock(u): s.rear(now, s.plan_along)
                elif u >= TRACK_MAX: s.home(now, True)
            elif s.rule == "now":
                if (s.follow() > .35 or abs(s.frame_along - s.plan_along) > .15) and not s.plan_track(s.frame_along, max(TRACK_MAX - u, .5)):
                    s.home(now, True); return s.move(now)
                if u >= SNAP_TRACK and s.at_lock(u): s.rear(now, s.plan_along)
                elif u >= TRACK_MAX: s.home(now, True)
            else:
                s.stalk_step(now, p)
        elif s.does == "Lock":
            if P["FOLLOW_M"] and u <= P["FOLLOW_T"] and s.target is not None and abs(s.target.va) >= P["STILL_V"]:
                lo, hi = reach(s.k); to = s.target.pos[1] + s.target.va * (SNAP_LOCK + LUNGE_T - u)
                to = clamp(clamp(to, s.plan_along - P["FOLLOW_M"], s.plan_along + P["FOLLOW_M"]), lo, hi)
                s.ring = (s.ring[0], to); s.frame_along = to
            if u >= SNAP_LOCK: s.does, s.since = "Bite", now
        elif s.does == "Bite":
            if u >= LUNGE_T:
                s.caught = False
                if P["GRIP"]:     # 12-22 third pass, 4th order: the nearest body between the jaws only
                    near = [(norm(sub(p.pos, s.ring)), i) for i, p in enumerate(pawns) if p.live and norm(sub(p.pos, s.ring)) <= SNAP_HIT_R]
                    if s.target is not None: OFFS.append((s.target.pos[1] - s.ring[1]) * (math.copysign(1.0, s.target.va) if abs(s.target.va) > .5 else 1.0))
                    if near:
                        pawns[min(near)[1]].bitten(now); s.caught = True; s.bites += 1
                else:
                    for p in pawns:
                        if p.live and norm(sub(p.pos, s.ring)) <= SNAP_HIT_R:
                            p.bitten(now); s.caught = True; s.bites += 1
                s.target = None; s.does, s.since = "Recover", now
        elif s.does == "Recover":
            if LOCK_H + LUNGE_T + SNAP_LOCK + u >= path_end(not s.caught):
                s.at, s.yaw = path_pose(not s.caught, path_end(not s.caught), s.frame_along, s.path_dir, s.side)
                s.speed = CROC_V; s.turn = 0.0
                if s.rule == "old": s.at, s.yaw = croc_loop(s.k, now + .4); s.does, s.since = "Idle", now + .4; s.frame_along = -99.0
                else: s.home(now, False)
        if s.does == "Return" and s.since != now:
            lp, ly = croc_loop(s.k, now); off = norm(sub(lp, s.at)); tn = abs(dang(ly, s.yaw))
            if off < .35 and tn < 15 or s.left < .1 and off < 1.5 and tn < 30 or u > 12:
                s.does, s.since = "Idle", now; s.merge_from = (s.at, now); s.frame_along = -99.0
            elif now > s.join_at + .4 or s.join_at - now < .3 and s.left > 1.2 or s.follow() > .35: s.plan_join(now)
        s.move(now)

    def loop_turn(s, now): return abs(dang(croc_loop(s.k, now - DT)[1], croc_loop(s.k, now)[1])) / DT

    def at_lock(s, u):
        g, gy = s.lock_pose(s.plan_along); off = norm(sub(s.at, g)); gap = abs(dang(gy, s.yaw))
        return off < .15 and gap < 10 and s.speed < .6 or u >= TRACK_MAX and off < .5 and gap < 30

    def rear(s, now, along):
        if P["SHIFT"] and s.target is not None and s.amb_dir and (s.target.pos[1] + s.target.va * (SNAP_LOCK + LUNGE_T) - along) * s.amb_dir > P["SHIFT_FROM"]:
            lo, hi = reach(s.k); lead = SNAP_LOCK + LUNGE_T
            along = clamp(clamp(s.target.pos[1] + s.target.va * lead, along - P["SHIFT"], along + P["SHIFT"]), lo, hi)
        s.frame_along = along; a0, a1 = stretch(s.k)
        s.path_dir = 1.0 if (a0 + a1) * .5 >= along else -1.0
        s.ring = (s.ring[0], along); s.locks += 1; s.does, s.since = "Lock", now; s.closing = False
        if s.target is not None: s.far_rears = getattr(s, "far_rears", 0) + (EDGE - s.target.pos[0] * s.side > 1.2)

    # ---- prediction: lock where they will be as it rears ----
    def aim(s, p, tau):
        lo, hi = reach(s.k)
        return clamp(p.pos[1] + p.va * tau, lo, hi)

    def plan_pred(s, p, most):
        tau = 1.5
        for _ in range(3):
            a = s.aim(p, tau)
            if not s.plan_track(a, 99): return False
            if abs(s.est - tau) < .1: break
            tau = s.est
        a_true = p.pos[1] + p.va * s.est
        if s.est > most or abs(a_true - s.plan_along) > P["PRED_SLACK"]: return False
        s.planned_at = s.now; return True

    # ---- ambush: swim to where they will be and rear as they come ----
    def choose_lock(s, now, p, most):
        lo, hi = reach(s.k); a, va = p.pos[1], p.va
        if abs(va) < P["STILL_V"]:
            L = clamp(a, lo, hi)
            if abs(a - L) > .3 or not s.plan_track(L, most): return False
            s.due = now + s.est; s.amb_dir = 0.0; return True
        d = math.copysign(1.0, va)
        L = clamp(a + d * P["AMB_NEAR"], lo, hi) if lo <= a <= hi else (lo if d > 0 else hi)
        if (L - a) * d < 0: return False
        tries = 0
        while lo - 1e-3 <= L <= hi + 1e-3 and tries < P["AMB_TRIES"]:
            t_p = (L - a) / va
            if t_p > P["AMB_MAX"]: return False
            lead = SNAP_LOCK + LUNGE_T if P["LEAD"] else 0.0     # it rears that long before they get to the spot
            if t_p - lead > 0 and s.plan_track(L, t_p - lead + P["AMB_LATE"]):
                s.due = now + t_p - lead; s.amb_dir = d; return True
            L += d * P["AMB_STEP"]; tries += 1
        return False

    def across(s, now, crocs, p):
        if p.pos[0] * s.side >= 0: return False
        o = crocs[s.k ^ 2]
        if not (o.does == "Idle" or o.does == "Return" and now - o.since > P["RETURN_SETTLE"]): return False
        if not hasattr(s, "left_across"): s.left_across = {}
        first = s.left_across.get(id(p))
        if first is None or now - first > 2.0: s.left_across[id(p)] = first = now
        s.far_defers = getattr(s, "far_defers", 0) + 1
        return now - first < P["FAR_WAIT"]

    def amb_step(s, now, p, u):
        a, va = p.pos[1], p.va
        R = P["RECHOOSE_M"]
        if s.amb_dir and (abs(va) < P["STILL_V"] or va * s.amb_dir < 0) and abs(a - s.plan_along) > R or \
           not s.amb_dir and abs(va) >= P["STILL_V"] and abs(a + va * max(s.due - now, 0) - s.plan_along) > R or \
           not s.amb_dir and abs(va) < P["STILL_V"] and abs(a - s.plan_along) > P["STILL_NEAR"] and (P["LEAD"] or P["STILL_RECHOOSE"]):
            # they stopped short of it, turned back or ran off: choose again
            if not s.choose_lock(now, p, max(P["AMB_TRACK"] - u, .6)): s.home(now, True); return
            s.rechoose = getattr(s, "rechoose", 0) + 1
        elif s.amb_dir:
            s.due = now + max((s.plan_along - a) / va - (SNAP_LOCK + LUNGE_T if P["LEAD"] else 0.0), 0.0)
        if s.follow() > .35 and not s.plan_track(s.plan_along, max(P["AMB_TRACK"] - u, .6)): s.home(now, True); return
        if u >= SNAP_TRACK and s.at_lock(0.0):
            lead = SNAP_LOCK + LUNGE_T if P["LEAD"] and s.amb_dir else 0.0
            gap = (a + va * lead - s.plan_along) * (s.amb_dir or 1.0) if s.amb_dir else -abs(a - s.plan_along)
            s.held = getattr(s, "held", 0.0)
            if gap > P["REAR_LATE"] and s.amb_dir:
                if not s.choose_lock(now, p, max(P["AMB_TRACK"] - u, .6)): s.home(now, True)
                return
            if gap >= -(P["LEAD_EARLY"] if lead else P["AMB_EARLY"]) or abs(va) < P["STILL_V"] and abs(a - s.plan_along) < P["STILL_NEAR"] or now - (getattr(s, "arrived", None) or now) >= P["HOLD_MAX"]:
                if abs(a - s.plan_along) <= P["AMB_LATE_M"]: s.rear(now, s.plan_along); return
                s.home(now, True); return
            s.held += DT
            if not hasattr(s, "arrived") or s.arrived is None: s.arrived = now
        else: s.arrived = None
        if u >= P["AMB_TRACK"]: s.home(now, True)

    def want_amb(s, now):
        w = min(SWIM_MAX, math.sqrt(2 * BRAKE * max(0.0, s.left - .02)))
        rem = s.due - now - P["SPARE"]
        if rem > .2 and s.amb_dir: w = min(w, max(P["AMB_SLOW"], P["AMB_PACE"] * s.left / rem))
        return w

    # ---- following alongside: one more crocodile swims with them, ready to take over ----
    def ready_pose(s, p):
        """Where it lies in wait for them: a spot it keeps ahead of a runner, or beside someone standing - in the
        follow lane, swimming toward it (it rears 1.5 m on, turned to the deck)."""
        lo, hi = reach(s.k); a, va = p.pos[1], p.va
        L = None
        if abs(va) >= P["STILL_V"]:
            d = math.copysign(1.0, va)
            if s.does == "Stalk" and s.ready_at > -90:
                L = s.ready_at + 1.5 * s.stalk_dir
                if (L - a) * d < P["AHEAD_MIN"]: L = None
            if L is None:
                L = clamp(a + d * P["AHEAD"], lo, hi)
                if (L - a) * d < P["AHEAD_MIN"]: return None, 0.0, 0.0
        else:
            L = clamp(a, lo, hi)
            if abs(L - a) > .5: return None, 0.0, 0.0
        if s.does == "Stalk" and s.ready_at > -90 and abs(L - (s.ready_at + 1.5 * s.stalk_dir)) < .5: dd = s.stalk_dir
        else:
            gap = L - s.at[1]
            dd = math.copysign(1.0, gap) if abs(gap) > 2.5 else math.copysign(1.0, fwd(s.yaw)[1] or 1.0)
        R = L - 1.5 * dd
        return (s.side * P["FOLLOW_LANE"], R), yaw_of((0.0, dd)), dd

    def follow_plan(s, now, p):
        g, gy, d = s.ready_pose(p)
        if g is None: return False
        s.stalk_dir = d; s.replan_at = now; s.ready_at = g[1]
        for r in (1.0, .6):
            if s.plan_to(g, gy, 0.0, 99, SWIM_MAX, r, True, arcv=min(SWIM_MAX, ARC_V * r / PLAN_R)): return True
        return False

    def try_claim(s, now, crocs, one):
        lo, hi = reach(s.k); a = one.pos[1]
        if s.taken(crocs, one, (0.0, clamp(a, lo, hi))) or not s.choose_lock(now, one, TRACK_GO): return False
        board = BOARD.setdefault(id(one), {})
        board[s.k] = (now, s.due)
        if P["EARLIEST"] and any(k != s.k and now - t < .25 and d < s.due - .3 for k, (t, d) in board.items()):
            if s.does == "Return": s.plan_join(now)
            elif s.does == "Stalk": s.follow_plan(now, one)
            return False
        s.ring, s.frame_along, s.target = (side_of(s.k) * (EDGE - .5), clamp(a, lo, hi)), clamp(a, lo, hi), one
        s.deep_pick = None   # 4th pass: its bite chosen afresh for each hunt
        s.does, s.since = "Track", now; s.snaps += 1
        return True

    def want_stalk_on(s, crocs, one, now):
        """Hunted by another (or nothing it could rear on yet): follow them, if nobody else does."""
        if any(c is not s and c.does == "Stalk" and c.target is one and (P["STALK_PER_SIDE"] is False or c.side == s.side) for c in crocs): return False
        for c in crocs:
            if c is not s and c.side == s.side and c.does != "Idle" and abs(c.at[1] - one.pos[1] - math.copysign(P["LEAD_M"], one.va or 1)) < APART: return False
        if not s.follow_plan(now, one): return False
        s.target = one; s.does, s.since = "Stalk", now; s.follows += 1; s.frame_along = -99.0
        return True

    def stalk_tick(s, now, crocs):
        p = s.target; u = now - s.since
        lo, hi = reach(s.k)
        if not p.live or not watched(p) or u > P["FOLLOW_MAX"] or (p.pos[1] - hi) * (p.va or 1) > 1.0 and (p.pos[1] > hi + 1 or p.pos[1] < lo - 1):
            s.home(now, False); return
        if now - s.tried >= .1:
            s.tried = now
            if s.try_claim(now, crocs, p): return
        g, gy, d = s.ready_pose(p)
        if g is None: s.home(now, False); return
        if abs(g[1] - s.ready_at) > .5 or d != s.stalk_dir or s.follow() > .35:
            if not s.follow_plan(now, p): s.home(now, False)

    def want_follow(s, now):
        return clamp(1.2 * s.left, P["LURK_V"], SWIM_MAX)

    # ---- the stalk (proposal) ----
    def start_stalk(s, now, one, r):
        s.closing = False; s.replan_at = -9.0; s.va = 0.0; s.track_t0 = now
        return s.stalk_plan(now, one)

    def predict(s, p, tau):
        lo, hi = reach(s.k)
        return clamp(p.pos[1] + s.va * tau, lo, hi)

    def try_commit(s, now, p):
        tau = P["COMMIT_TAU"]
        for _ in range(2):
            aP = s.predict(p, tau)
            if not s.plan_track(aP, P["COMMIT_MAX"]): return False
            tau = max(s.est - .2, .6)
        s.closing = True; s.commit_t = now; s.commits += 1
        return True

    def stalk_plan(s, now, p):
        lo, hi = reach(s.k); a_c = s.at[1]
        aS = clamp(p.pos[1] + s.va * P["STALK_T"], lo, hi)
        if abs(s.va) > .5:
            dirn = math.copysign(1.0, s.va)
            if (a_c - aS) * dirn > P["AMBUSH"]: dirn = -dirn            # ahead of them: face them (an ambush)
        else:
            dirn = math.copysign(1.0, aS - a_c) if abs(aS - a_c) > .5 else (1.0 if fwd(s.yaw)[1] >= 0 else -1.0)
        g = (s.side * P["STALK_LANE"], aS); gy = yaw_of((0.0, dirn))
        s.stalk_dir = dirn
        s.replan_at = now
        for r in P["STALK_RS"]:
            if s.plan_to(g, gy, 0.0, 99, SWIM_MAX, r, True, arcv=min(SWIM_MAX, ARC_V * r / PLAN_R)): return True
        s.stalk_fail = getattr(s, "stalk_fail", 0) + 1
        return False

    def stalk_step(s, now, p):
        v = p.vel()[1]; s.va += (v - s.va) * (1 - math.exp(-DT / .25))
        u = now - s.track_t0
        if s.closing:
            aP = s.predict(p, max(s.est - (now - s.commit_t), .3))
            if s.follow() > .35 or abs(aP - s.plan_along) > .5:
                if not s.plan_track(aP, max(P["COMMIT_MAX"] - (now - s.commit_t), .6)):
                    s.closing = False; s.uncommits += 1
            if s.closing and u >= SNAP_TRACK and s.at_lock(0.0):
                s.rear(now, s.plan_along); return
            if s.closing and now - s.commit_t > P["COMMIT_MAX"] + 1.5: s.closing = False; s.uncommits += 1
            if s.closing: return
        if u > P["STALK_MAX"]: s.home(now, True); return
        if now - s.tried >= .1:
            s.tried = now
            if s.try_commit(now, p): return
        if now - s.replan_at > .3 or s.follow() > .35: s.stalk_plan(now, p)

    def move(s, now):
        if s.does == "Idle":
            if s.rule != "old" and s.merge_from and now - s.merge_from[1] < MERGE_T:
                lp, ly = croc_loop(s.k, now); k = (now - s.merge_from[1]) / MERGE_T; k0 = 2 * k ** 3 - 3 * k * k + 1
                s.at = add(lp, sub(s.merge_from[0], croc_loop(s.k, s.merge_from[1])[0]), k0); s.yaw = ly
            else: s.at, s.yaw = croc_loop(s.k, now)
            s.speed = CROC_V
        elif s.does == "Stalk":
            s.swim_plan(now, s.want_follow)
        elif s.does in ("Track", "Return"):
            if s.rule == "old": return
            if s.does == "Track": s.swim_plan(now, s.want_amb if s.rule == "amb" else s.want_track if s.rule != "stalk" or s.closing else s.want_stalk)
            else: s.swim_plan(now, s.want_return)

    def want_track(s, now): return min(SWIM_MAX, math.sqrt(2 * BRAKE * max(0.0, s.left - .02)))
    def want_stalk(s, now):
        v_end = max(0.0, s.va * s.stalk_dir)
        return clamp(v_end + P["STALK_GAIN"] * s.left, .5, SWIM_MAX)
    def want_return(s, now):
        due = s.join_at - now
        on = clamp(2 * s.left / due - CROC_V, .35, RETURN_MAX) if due > .15 else CROC_V
        return min(on, math.sqrt(CROC_V ** 2 + 2 * BRAKE * s.left))

class Pawn:
    def __init__(s, start, off, v, stops):
        s.start, s.off, s.v, s.stops = start, off, v, stops   # stops: [(along, seconds)]
        s.live = True; s.pos = (off, -5.0); s.prev = s.pos; s.t_bitten = None; s.va = 0.0
    def update(s, now):
        if not s.live: return
        t = now - s.start
        x = t * s.v - P["START_BACK"]
        if P["VARY"] or P["BOB"]:
            if not hasattr(s, "ph"): s.ph = (random.Random(int(s.start * 1000)).uniform(0, 6.28), random.Random(int(s.off * 1000)).uniform(1.2, 2.6))
            w, wb = 2 * math.pi / s.ph[1], 2 * math.pi / .35
            x += s.v * (P["VARY"] * (math.sin(w * t + s.ph[0]) - math.sin(s.ph[0])) / w + P["BOB"] * math.sin(wb * t) / wb)
        for a, d in sorted(s.stops):
            if x > a: x -= min(d, (x - a) / s.v) * s.v
        s.prev = s.pos; s.pos = (s.off, x)
        s.va += ((s.pos[1] - s.prev[1]) / DT - s.va) * (1 - math.exp(-DT / .2))
        if x > BRIDGE_LEN + 1: s.live = False
    def vel(s): return ((s.pos[0] - s.prev[0]) / DT, (s.pos[1] - s.prev[1]) / DT)
    def bitten(s, now): s.live = False; s.t_bitten = now

def run(rule, n_pawns, stops, seed, t0, gap=.6):
    BOARD.clear()
    rnd = random.Random(seed)
    crocs = [Croc(k, rule) for k in range(4)]
    pawns = []
    for i in range(n_pawns):
        st = [(rnd.uniform(2.0, 17.0), rnd.uniform(1.0, 2.5))] if stops else []
        pawns.append(Pawn(t0 + i * gap + rnd.uniform(0, .3), rnd.uniform(-1.0, 1.0), 2.5, st))
    end = t0 + n_pawns * gap + 22.0 / 2.5 + sum(d for p in pawns for a, d in p.stops) + 1.0
    now = 0.0
    while now < end:
        for p in pawns: p.update(now)
        for c in crocs: c.step(now, crocs, pawns)
        now += DT
    return crocs, pawns

def summary(rule, n_pawns, stops, trials):
    OFFS.clear()
    S = L = B = G = C = U = 0; spot = 9.0; vmax = 0.0; tt = 0.0; FR = 0
    for tr in range(trials):
        rnd = random.Random(1000 + tr)
        crocs, pawns = run(rule, n_pawns, stops, tr, rnd.uniform(0, 13.0))
        S += sum(c.snaps for c in crocs); L += sum(c.locks for c in crocs); B += sum(c.bites for c in crocs); G += sum(c.gave for c in crocs)
        FR += sum(getattr(c, "far_rears", 0) for c in crocs)
        C += sum(c.follows for c in crocs); U += sum(c.uncommits for c in crocs); tt += sum(c.track_time for c in crocs)
        spot = min(spot, min(c.spot_min for c in crocs)); vmax = max(vmax, max(c.max_speed for c in crocs))
    n = trials * n_pawns
    return "%-5s %d %-8s: per pawn hunts %.2f, rears %.2f, bites %.2f, gave up %.2f (follows %.2f, uncommits %.2f); per hunt %.1f s; slowest turning >60 deg/s %.2f m/s, fastest %.1f m/s; rears on someone over 1.2 m in %.0f %%; off along at the bite: mean %.2f, |off| median %.2f, 90 %% %.2f" % (
        rule, n_pawns, "stopping" if stops else "running", S / n, L / n, B / n, G / n, C / n, U / n, tt / max(S, 1), spot, vmax, 100.0 * FR / max(L, 1),
        sum(OFFS) / max(len(OFFS), 1), *(sorted(abs(o) for o in OFFS)[int(q * (len(OFFS) - 1))] if OFFS else -1.0 for q in (.5, .9)))

if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if "=" not in a]
    for a in sys.argv[1:]:
        if "=" in a:
            k, v = a.split("="); P[k] = eval(v)
    if P["GRIP"]:
        SNAP_HIT_R, REACH_NEAR, REACH_FAR = P["GRIP_R"], P["NEAR"], P["FAR"]
    rules = args or ["old", "now", "stalk"]
    for rule in rules:
        for n in (1, 6):
            for stops in (False, True):
                print(summary(rule, n, stops, 40 if n == 1 else 20), flush=True)
