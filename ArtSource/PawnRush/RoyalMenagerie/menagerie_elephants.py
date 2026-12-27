# R1121 1-7 Royal Menagerie, beat 2 after the user's change (12-21/12-22): "코끼리는 4마리로 줄이고 플레이어를 따라가는
# 추적을 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서 돌릴거야" and "장치 판정 변경하고 남은 점 보완". A flow model of
# the new board: four elephants that walk after whoever is nearest (1.2 m/s, turning by their steps), stop and reach with
# the trunk (the red ring), wind it round the one caught, lift, stare, unwind and set them down spinning (the penalty is
# the time lost in front of that elephant). The device rules here are the C# HuntingElephant's (RoyalMenagerieTimes ②,
# RoyalMenagerieMovers), copied by hand: change one, change the other.
#
# The pawns are a guess, not people: they run the decals' way at 2.5 m/s with jitter, steer off an elephant that tracks
# them, some hesitate when one comes at them, and when the ring under them turns red some react (a sprint or a dive out
# after a reaction time) and some keep running. Nobody has run the board; this only compares layouts and numbers.
#
#   "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" menagerie_elephants.py
#
# Writes menagerie_elephants_numbers.txt here.
import math
import os
import random

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "menagerie_elephants_numbers.txt")

# ---------------------------------------------------------------- the board (RoyalMenagerieTimes)
CZ, SQ = 54.0, 4.2
X0, X1, Z0, Z1 = -4 * SQ, 4 * SQ, CZ - 4 * SQ, CZ + 4 * SQ
GATE_W, GATE_E = (X0, CZ), (X1, CZ)

# ---------------------------------------------------------------- the device (keep equal to the C#)
WALK_V, WALK_ACC = 1.2, 1.7            # m/s, m/s^2 (the test's walk: 1.2 m/s reached in 0.7 s)
TURN_STAND, TURN_WALK = 50.0, 22.0     # deg/s: stepping round where it stands / while walking (NOTES '걱정거리 8', the test)
# 12-22: its turn speeds up and slows down by at most TURN_ACC deg/s^2, up to TURN_STAND standing and TURN_WALK at full
# pace; it walks off while turning (full pace within PACE_FULL of its face, none past PACE_NONE) (RoyalMenagerieTimes)
CURVE_PER_M, TURN_ACC, PACE_FULL, PACE_NONE = TURN_WALK / 1.2, 90.0, 20.0, 50.0
# walking it turns no faster than its feet hold: the curve plus TURN_HOLD_PER_M deg/s for each m/s, up to TURN_WALK;
# TURN_STAND only standing (faded out by TURN_CLIP_FADE m/s) - RoyalMenagerieTimes.TurnCap (12-22)
TURN_HOLD_PER_M, TURN_CLIP_FADE = 8.0, .12


def turn_cap(v):
    s = abs(v)
    hold = min(TURN_WALK, (CURVE_PER_M + TURN_HOLD_PER_M) * s)
    k = max(0.0, min(1.0, s / TURN_CLIP_FADE))
    k = k * k * (3 - 2 * k)
    return TURN_STAND + (hold - TURN_STAND) * k
# at rest every IDLE_BEAT s the next of stand, graze, stroll to a spot within STROLL_R of its home (at STROLL_V) and look
# round (IDLE_TURN deg/s at most), in an order shuffled every four beats; after a catch or a miss back home at BACK_V, at
# rest within BACK_NEAR of it
IDLE_BEAT, STROLL_R, STROLL_V, IDLE_TURN, BACK_V, BACK_NEAR = 7.0, 1.6, .45, 25.0, .8, 1.2
# 12-22: it stands, grazes and looks where it is (within REST_NEAR of its home), facing as it faces (within 70 deg of its
# rest heading); a stroll goes STROLL_MIN - STROLL_R from its home (RoyalMenagerieTimes StrollMin, RestNear)
STROLL_MIN, REST_NEAR, STROLL_AHEAD = .8, 1.6 + .3, 60.0


def pace(err):
    return WALK_V * max(0.0, min(1.0, (PACE_NONE - abs(err)) / (PACE_NONE - PACE_FULL)))
SIGHT = 9.0                            # m from where it stands: whoever is on the board that near is followed
LOSE = 11.0                            # followed out to here, then it gives up (or the board's edge)
LEASH = 4.6                            # m from its home it walks at most
APART = 7.6                            # m between two elephants' middles at least (a body 7.15 m long, ears 5.35 m)
FENCE = 3.9                            # m from a fence its middle keeps
GATE_CLEAR = 7.5                       # m from a gate's middle its middle keeps
REACH_MIN, REACH_MAX, REACH_CONE = 3.0, 5.0, 35.0   # where it stops and reaches: m from its middle, deg off its face
REACH_SIDE = 2.0                                    # and m to the side of its face at most (12-22, RoyalMenagerieTimes)
STOP_GAP = 4.45                        # walks no closer than this (the test's stop: trunk root 3.63 m ahead + 0.8)
LOCK = .45                             # s the ring is red, the trunk reaching (run 2.5 m/s: 1.1 m - inside the ring)
GRAB_R = 1.6                           # m, the ring's radius: the trunk reaches in here
# 12-22 (RoyalMenagerieTimes ReachV ...): in the reach the coil's middle follows the one in the ring (aimed where their pace
# puts them as it closes, at most REACH_LEAD ahead) at up to REACH_V, speeding up and slowing by at most REACH_ACC, in the
# ring and the trunk's reach; caught only whose neck is within GRAB_NECK of it as it closes (the wound trunk's open middle)
REACH_V, REACH_ACC, REACH_LEAD, GRAB_NECK = 3.2, 40.0, 1.0, .08   # the coil: slower than a sprint, faster than a run
LIFT, STARE, PULL, TRUMPET = 1.1, .35, .35, 1.6     # s from the grab: up 1.5 m, looked at, unwound down, the trumpet
SPIN = .83                             # s the pawn spins on the floor after the unwind (the test's top: 1.7 more turns)
DIZZY = 1.0                            # s staggered after it stops spinning
EMPTY = 2.3                            # s the empty coil: closed, stared at, let go
SPARE = 4.0                            # s nobody hunts one just set down
RETARGET = 1.5                         # m nearer before it changes whom it follows
HOLD = LIFT + STARE + PULL + TRUMPET
LOST = LIFT + STARE + PULL + SPIN + DIZZY   # a caught pawn's lost seconds from the grab

LAYOUTS = {
    # name: [home (x, z), rest yaw (deg, Unity: 0 = north +z, 90 = east)]
    "A slalom": [((-8.4, CZ + 6.3), -90.0), ((-4.2, CZ - 7.35), -90.0), ((4.2, CZ + 7.35), -90.0), ((8.4, CZ - 6.3), -90.0)],
    "B two pairs": [((-6.3, CZ + 8.4), -90.0), ((-6.3, CZ - 8.4), -90.0), ((6.3, CZ + 4.2), -90.0), ((6.3, CZ - 4.2), -90.0)],
    "C diamond": [((-8.4, CZ), -90.0), ((0.0, CZ + 8.4), -90.0), ((0.0, CZ - 8.4), -90.0), ((8.4, CZ), -90.0)],
}
PICK = "A slalom"

# ---------------------------------------------------------------- pawns
RUN, SPRINT, DIVE = 2.5, 3.6, 5.5      # m/s (dive: run + 3 m/s for ~0.6 s)
DT = .02


def yaw_of(dx, dz):
    return math.degrees(math.atan2(dx, dz))


def ahead(yaw):
    a = math.radians(yaw)
    return math.sin(a), math.cos(a)


def wrap(a):
    return (a + 180.0) % 360.0 - 180.0


def on_board(x, z, m=0.0):
    return X0 - m <= x <= X1 + m and Z0 - m <= z <= Z1 + m


class Elephant:
    def __init__(self, i, home, rest):
        self.i, self.home, self.rest = i, home, rest
        self.x, self.z = home
        self.yaw, self.v = rest, 0.0
        self.does, self.since = "idle", 0.0
        self.target, self.ring, self.caught = None, None, None
        self.reach, self.reach_v, self.reach_goal, self.reach_for = None, (0.0, 0.0), None, None
        self.seen, self.seen_v = None, (0.0, 0.0)
        self.close_gaps = []
        self.walked = self.turned = 0.0
        self.hunts = self.catches = self.misses = 0

    def can_stand(self, x, z, herd):
        if math.hypot(x - self.home[0], z - self.home[1]) > LEASH:
            return False
        if x < X0 + FENCE or x > X1 - FENCE or z < Z0 + FENCE or z > Z1 - FENCE:
            return False
        for g in (GATE_W, GATE_E):
            if math.hypot(x - g[0], z - g[1]) < GATE_CLEAR:
                return False
        for o in herd:
            if o is not self and math.hypot(x - o.x, z - o.z) < APART:
                return False
        return True

    def room(self, herd):
        """How far it can walk straight on before a stand it may not take (0.1 m probes, up to 3 m)."""
        fx, fz = ahead(self.yaw)
        d = 0.0
        while d < 3.0:
            if not self.can_stand(self.x + fx * (d + .1), self.z + fz * (d + .1), herd):
                return d
            d += .1
        return d

    def steer(self, aim, dt, want_v, herd, most=1e9):
        nxt = min(want_v, self.v + WALK_ACC * dt) if want_v > self.v else self.v
        cap = min(most, turn_cap(self.v), turn_cap(nxt))   # setting off it first slows its turn (RoyalMenagerieMovers Steer)
        err = wrap(aim - self.yaw)
        want = math.copysign(min(cap, 2.0 * abs(err), math.sqrt(2.0 * TURN_ACC * abs(err))), err)
        rate = getattr(self, "rate", 0.0)
        rate = rate + max(-TURN_ACC * dt, min(TURN_ACC * dt, want - rate))
        self.rate = rate
        turn = rate * dt
        self.yaw += turn
        self.turned += turn
        stop = self.v * self.v / (2 * WALK_ACC)
        if self.room(herd) < stop + .15:
            want_v = 0.0
        if want_v > self.v and abs(rate) > turn_cap(nxt) + .5:
            want_v = self.v                    # no faster while it turns more than its feet hold at the faster pace
        self.v = min(want_v, self.v + WALK_ACC * dt) if want_v > self.v else max(want_v, self.v - WALK_ACC * dt)
        fx, fz = ahead(self.yaw)
        self.x += fx * self.v * dt
        self.z += fz * self.v * dt
        self.walked += self.v * dt

    def nearest(self, pawns, t):
        best, bd = None, SIGHT
        for p in pawns:
            if not p.huntable(t):
                continue
            d = math.hypot(p.x - self.x, p.z - self.z)
            if d < bd:
                best, bd = p, d
        return best, bd

    def step(self, t, dt, pawns, herd):
        u = t - self.since
        if self.does in ("idle", "back"):
            one, _ = self.nearest(pawns, t)
            if one is not None:
                self.does, self.since, self.target = "track", t, one
                self.hunts += 1
                return
            if self.does == "back":
                d = math.hypot(self.home[0] - self.x, self.home[1] - self.z)
                if d >= BACK_NEAR:
                    aim = yaw_of(self.home[0] - self.x, self.home[1] - self.z)
                    self.steer(aim, dt, min(BACK_V, pace(wrap(aim - self.yaw))), herd, IDLE_TURN * 1.4)
                    return
                self.does = "idle"
            # at rest: this beat's plan (the four in an order shuffled every four beats, as RoyalMenagerieTimes.RestPlan)
            beat = int(math.floor(t / IDLE_BEAT))
            order = ["stand", "graze", "stroll", "look"]
            random.Random(self.i * 1000003 + beat // 4).shuffle(order)
            r = random.Random(self.i * 1000003 + beat * 7 + 1)
            a, rr, look = r.random(), r.random(), r.random()
            sx, sz, head = self.home[0], self.home[1], self.rest + (look * 2 - 1) * 70.0
            what = order[beat % 4]
            if what == "stroll":
                ang, dd = a * 2 * math.pi, STROLL_MIN + (STROLL_R - STROLL_MIN) * math.sqrt(rr)
                px, pz = sx + math.sin(ang) * dd, sz + math.cos(ang) * dd
                if self.can_stand(px, pz, []):
                    # off ahead within STROLL_AHEAD of its face as the beat begins, its end within STROLL_R of home
                    if getattr(self, "stroll_beat", None) != beat:
                        self.stroll_beat = beat
                        yy = math.radians(self.yaw + (look * 2 - 1) * STROLL_AHEAD)
                        qx, qz = self.x + math.sin(yy) * dd, self.z + math.cos(yy) * dd
                        hx, hz = qx - self.home[0], qz - self.home[1]
                        hd = math.hypot(hx, hz)
                        if hd > STROLL_R:
                            qx, qz = self.home[0] + hx / hd * STROLL_R, self.home[1] + hz / hd * STROLL_R
                        self.stroll_to = (qx, qz) if self.can_stand(qx, qz, []) else (px, pz)
                    px, pz = self.stroll_to
                    sx, sz, head = px, pz, yaw_of(px - self.home[0], pz - self.home[1])
                else:
                    what = "graze"
            if what != "stroll" and math.hypot(self.home[0] - self.x, self.home[1] - self.z) < REST_NEAR:
                sx, sz = self.x, self.z
            if what in ("stand", "graze"):
                head = self.rest + max(-70.0, min(70.0, wrap(self.yaw - self.rest)))
            elif what == "stroll" and math.hypot(sx - self.x, sz - self.z) <= .3:
                head = self.yaw
            d = math.hypot(sx - self.x, sz - self.z)
            if d > .3:
                aim = yaw_of(sx - self.x, sz - self.z)
                self.steer(aim, dt, min(STROLL_V, pace(wrap(aim - self.yaw))) * min(1.0, d / .8), herd, IDLE_TURN)
            else:
                self.steer(head, dt, 0.0, herd, IDLE_TURN)
            return
        if self.does == "track":
            p = self.target
            dp = math.hypot(p.x - self.x, p.z - self.z)
            if not p.huntable(t) or dp > LOSE:
                one, _ = self.nearest(pawns, t)
                if one is None:
                    self.does, self.since, self.target = "back", t, None
                    return
                self.target, p = one, one
                dp = math.hypot(p.x - self.x, p.z - self.z)
            one, d1 = self.nearest(pawns, t)
            if one is not None and one is not p and d1 < dp - RETARGET:
                self.target, p, dp = one, one, d1
            aim = yaw_of(p.x - self.x, p.z - self.z)
            err = abs(wrap(aim - self.yaw))
            if REACH_MIN <= dp <= REACH_MAX and err <= REACH_CONE and dp * math.sin(math.radians(err)) <= REACH_SIDE:
                self.does, self.since, self.ring = "lock", t, (p.x, p.z)
                self.reach = self.reach_goal = self.in_reach(p.x, p.z)
                self.reach_v, self.reach_for, self.seen, self.seen_v = (0.0, 0.0), p, (p.x, p.z), (0.0, 0.0)
                return
            go = pace(err) if dp > STOP_GAP else 0.0
            self.steer(aim, dt, go, herd)
            return
        if self.does == "lock":
            self.follow_reach(t, u, dt, pawns)
            self.steer(yaw_of(self.reach[0] - self.x, self.reach[1] - self.z), dt, 0.0, herd)
            if u < LOCK:
                return
            best, bd = None, GRAB_NECK
            for p in pawns:
                if not p.huntable(t):
                    continue
                d = math.hypot(p.x - self.reach[0], p.z - self.reach[1])
                if d <= bd:
                    best, bd = p, d
            if best is not None:
                self.close_gaps.append(bd)
            if best is not None:
                self.caught = best
                self.catches += 1
                best.catch(t, self)
                self.does, self.since = "hold", t
            else:
                self.misses += 1
                self.does, self.since = "empty", t
            return
        if self.does in ("hold", "empty"):
            self.steer(self.yaw, dt, 0.0, herd)
            if u >= (HOLD if self.does == "hold" else EMPTY):
                self.does, self.since, self.caught = "back", t, None


def _clamp_disc(x, z, cx, cz, r):
    dx, dz = x - cx, z - cz
    d = math.hypot(dx, dz)
    if d > r:
        return cx + dx / d * r, cz + dz / d * r
    return x, z


def _in_reach(e, x, z):
    # in the ring, REACH_MIN - REACH_MAX from its middle, REACH_SIDE off its face (RoyalMenagerieMovers InReach)
    fx, fz = ahead(e.yaw)
    sx, sz = fz, -fx                   # the face's right (Unity: Cross(up, forward))
    for _ in range(2):
        x, z = _clamp_disc(x, z, e.ring[0], e.ring[1], GRAB_R)
        dx, dz = x - e.x, z - e.z
        r = math.hypot(dx, dz)
        if r > 1e-3:
            k = min(REACH_MAX, max(REACH_MIN, r)) / r
            dx, dz = dx * k, dz * k
        else:
            dx, dz = fx * REACH_MIN, fz * REACH_MIN
        side = dx * sx + dz * sz
        fwd = max(dx * fx + dz * fz, REACH_MIN * .5)
        side = max(-REACH_SIDE, min(REACH_SIDE, side))
        x, z = e.x + fx * fwd + sx * side, e.z + fz * fwd + sz * side
    return _clamp_disc(x, z, e.ring[0], e.ring[1], GRAB_R)


def _follow_reach(e, t, u, dt, pawns):
    # after the one it locked on while in the ring, else the nearest other in it; aimed ahead by their pace; capped pace
    p = e.reach_for
    if p is None or not p.huntable(t) or math.hypot(p.x - e.ring[0], p.z - e.ring[1]) > GRAB_R:
        if p is not None:
            e.seen = None
        e.reach_for = p = None
        best = 1e9
        for o in pawns:
            if o.huntable(t) and math.hypot(o.x - e.ring[0], o.z - e.ring[1]) <= GRAB_R:
                d = math.hypot(o.x - e.reach[0], o.z - e.reach[1])
                if d < best:
                    best, p = d, o
        e.reach_for = p
    if p is not None:
        if e.seen is not None:
            vx, vz = (p.x - e.seen[0]) / dt, (p.z - e.seen[1]) / dt
            e.seen_v = (e.seen_v[0] + (vx - e.seen_v[0]) * .5, e.seen_v[1] + (vz - e.seen_v[1]) * .5)
        else:
            e.seen_v = (0.0, 0.0)
        e.seen = (p.x, p.z)
        left = max(0.0, LOCK - u)
        lx, lz = e.seen_v[0] * left, e.seen_v[1] * left
        n = math.hypot(lx, lz)
        if n > REACH_LEAD:
            lx, lz = lx / n * REACH_LEAD, lz / n * REACH_LEAD
        e.reach_goal = _in_reach(e, p.x + lx, p.z + lz)
    tx, tz = e.reach_goal[0] - e.reach[0], e.reach_goal[1] - e.reach[1]
    gap = math.hypot(tx, tz)
    if gap > 1e-5:
        w = min(REACH_V, math.sqrt(2 * REACH_ACC * gap)) / gap
        wx, wz = tx * w, tz * w
    else:
        wx, wz = 0.0, 0.0
    ddx, ddz = wx - e.reach_v[0], wz - e.reach_v[1]
    dn = math.hypot(ddx, ddz)
    if dn > REACH_ACC * dt:
        ddx, ddz = ddx / dn * REACH_ACC * dt, ddz / dn * REACH_ACC * dt
    e.reach_v = (e.reach_v[0] + ddx, e.reach_v[1] + ddz)
    nx, nz = e.reach[0] + e.reach_v[0] * dt, e.reach[1] + e.reach_v[1] * dt
    if gap <= 1e-5 or (e.reach_goal[0] - nx) * tx + (e.reach_goal[1] - nz) * tz <= 0:
        nx, nz = e.reach_goal
        e.reach_v = ((nx - e.reach[0]) / dt, (nz - e.reach[1]) / dt)
    e.reach = (nx, nz)


Elephant.in_reach = lambda self, x, z: _in_reach(self, x, z)
Elephant.follow_reach = lambda self, t, u, dt, pawns: _follow_reach(self, t, u, dt, pawns)


class Pawn:
    def __init__(self, k, rng, way, start):
        self.k, self.rng = k, rng
        self.start = start
        self.x, self.z = GATE_W[0] - 3.0, GATE_W[1] + rng.uniform(-1.5, 1.5)
        self.side = rng.uniform(-1.4, 1.4)
        self.way = [(x, z + (self.side if X0 + 2 < x < X1 - 2 else self.side * .4)) for x, z in way]
        self.leg = 0
        self.skill = rng.uniform(.45, .95)     # the chance it reacts to the red ring under it
        self.hesitant = rng.uniform(0.0, .5)   # the chance it falters when an elephant comes at it
        self.busy_until = -1.0                 # caught: frozen until
        self.spared_until = -1.0
        self.react_at = None
        self.dash_until = -1.0
        self.dash = (0.0, 0.0)
        self.falter_until = -1.0
        self.faltered = set()
        self.entered = self.left = None
        self.lost = 0.0
        self.caught_by = []
        self.locks = 0

    def huntable(self, t):
        return (self.entered is not None and self.left is None and t >= self.busy_until and t >= self.spared_until
                and on_board(self.x, self.z))

    def catch(self, t, e):
        self.busy_until = t + LOST
        self.spared_until = t + LOST + SPARE - SPIN - DIZZY
        self.lost += LOST
        self.caught_by.append(e.i)
        self.react_at = None
        self.dash_until = -1.0

    def step(self, t, dt, herd, pawns):
        if t < self.start or self.left is not None or t < self.busy_until:
            return
        if self.entered is None and self.x >= X0:
            self.entered = t
        if self.x >= X1:
            self.left = t
            return
        # the ring under it: red now?
        for e in herd:
            if e.does == "lock" and e.since == e.since and e.ring is not None:
                d = math.hypot(self.x - e.ring[0], self.z - e.ring[1])
                if d <= GRAB_R and self.react_at is None and t - e.since < .05:
                    self.locks += 1
                    if self.rng.random() < self.skill:
                        self.react_at = t + self.rng.uniform(.22, .5)
                        self.dash_from = e.ring
        if self.react_at is not None and t >= self.react_at:
            dx, dz = self.x - self.dash_from[0], self.z - self.dash_from[1]
            n = math.hypot(dx, dz) or 1.0
            fx, fz = self.heading()
            # away from the ring's middle, bent on toward the way
            ax, az = dx / n + .6 * fx, dz / n + .6 * fz
            m = math.hypot(ax, az) or 1.0
            self.dash = (ax / m, az / m)
            self.dash_until = t + .6
            self.dash_speed = DIVE if self.rng.random() < .35 else SPRINT
            self.react_at = None
        if t < self.dash_until:
            self.x += self.dash[0] * self.dash_speed * dt
            self.z += self.dash[1] * self.dash_speed * dt
            self.clamp()
            return
        speed = RUN
        # an elephant coming at it from in front: some falter (once per elephant)
        for e in herd:
            if e.does == "track" and e.target is self and e.i not in self.faltered:
                d = math.hypot(self.x - e.x, self.z - e.z)
                if d < 7.0:
                    self.faltered.add(e.i)
                    if self.rng.random() < self.hesitant:
                        self.falter_until = t + self.rng.uniform(.4, 1.0)
        if t < self.falter_until:
            speed = 1.0
        for o in pawns:
            if o is not self and o.left is None and o.entered is not None and math.hypot(o.x - self.x, o.z - self.z) < .8:
                speed *= .75
                break
        fx, fz = self.heading()
        # steer off the elephants: away from each within 6.5 m, more from the one following it
        sx = sz = 0.0
        for e in herd:
            dx, dz = self.x - e.x, self.z - e.z
            d = math.hypot(dx, dz)
            if d < 6.5 and d > .1:
                w = (6.5 - d) / 6.5 * (1.6 if e.target is self else .8)
                sx += dx / d * w
                sz += dz / d * w
        hx, hz = fx + sx, fz + sz
        m = math.hypot(hx, hz) or 1.0
        self.x += hx / m * speed * dt
        self.z += hz / m * speed * dt
        self.clamp()
        for e in herd:      # the elephants' bodies (a 2.2 m circle about the middle; the box is 3 x 5.2)
            dx, dz = self.x - e.x, self.z - e.z
            d = math.hypot(dx, dz)
            if d < 2.4:
                self.x, self.z = e.x + dx / (d or 1) * 2.4, e.z + dz / (d or 1) * 2.4

    def heading(self):
        while self.leg < len(self.way) - 1:
            tx, tz = self.way[self.leg]
            if math.hypot(tx - self.x, tz - self.z) < 1.5 or tx < self.x - .5:
                self.leg += 1
            else:
                break
        tx, tz = self.way[self.leg]
        n = math.hypot(tx - self.x, tz - self.z) or 1.0
        return (tx - self.x) / n, (tz - self.z) / n

    def clamp(self):
        if X0 - 3 < self.x < X1:
            self.z = max(Z0 + .4, min(Z1 - .4, self.z))


# a round starts at a random time of the zoo's clock (its rest plans differ from round to round, as the clock a run
# arrives at does in the game), the elephants WARM s at rest before the first pawn is on the board
CLOCK_SPAN, WARM = 4 * IDLE_BEAT * 12, 4.0


def run(layout, way, n, rng, spread):
    herd = [Elephant(i, h, r) for i, (h, r) in enumerate(LAYOUTS[layout])]
    t0 = rng.uniform(0.0, CLOCK_SPAN)
    pawns = [Pawn(k, rng, way, t0 + WARM + rng.uniform(0.0, spread)) for k in range(n)]
    t = t0
    while t < t0 + WARM + 90.0 and any(p.left is None for p in pawns):
        for e in herd:
            e.step(t, DT, pawns, herd)
        for p in pawns:
            p.step(t, DT, herd, pawns)
        t += DT
    return herd, pawns


def way_for(layout):
    # the decals' line: in at the west gate, between the elephants, out at the east gate
    homes = [h for h, _ in LAYOUTS[layout]]
    if layout == "A slalom":
        return [(X0, CZ), (-8.4, CZ - 1.0), (-2.0, CZ + 1.2), (4.2, CZ - 1.0), (X1 - 1.0, CZ), (X1 + 1.0, CZ)]
    if layout == "B two pairs":
        return [(X0, CZ), (-6.3, CZ), (1.0, CZ + 9.5), (10.0, CZ + 6.5), (X1, CZ), (X1 + 1.0, CZ)]
    return [(X0, CZ), (-6.0, CZ + 4.5), (4.0, CZ + 4.5), (X1, CZ), (X1 + 1.0, CZ)]


def straight():
    return X1 - X0


def summary(layout, rounds=300, n=12, spread=6.0, seed=7):
    rng = random.Random(seed)
    way = way_for(layout)
    caught = locks = 0
    lost = []
    cross = []
    per_e = [0, 0, 0, 0]
    misses = 0
    multi = 0
    clean = 0
    first_lost = []   # the first pawn in: its seconds lost
    last_lost = []
    gap_in, gap_out = [], []
    worst_e = 0.0
    for _ in range(rounds):
        herd, pawns = run(layout, way, n, rng, spread)
        for e in herd:
            per_e[e.i] += e.catches
            misses += e.misses
            worst_e = max(worst_e, max(math.hypot(e.x - e.home[0], e.z - e.home[1]), 0.0))
        done = [p for p in pawns if p.left is not None and p.entered is not None]
        for p in done:
            caught += 1 if p.caught_by else 0
            multi += 1 if len(p.caught_by) > 1 else 0
            locks += p.locks
            clean += 1 if p.locks == 0 else 0
            lost.append(p.lost)
            cross.append(p.left - p.entered)
        if done:
            order_in = sorted(done, key=lambda p: p.entered)
            first_lost.append(order_in[0].lost)
            last_lost.append(order_in[-1].lost)
            gap_in.append(order_in[-1].entered - order_in[0].entered)
            gap_out.append(max(p.left for p in done) - min(p.left for p in done))
    m = len(cross)
    mean = lambda a: sum(a) / max(1, len(a))
    return {
        "layout": layout, "n": n, "rounds": rounds, "crossings": m,
        "caught %": 100.0 * caught / m, "twice %": 100.0 * multi / m, "never locked %": 100.0 * clean / m,
        "locks per pawn": locks / m, "lost s (all)": mean(lost), "lost s (caught)": mean([x for x in lost if x > 0]),
        "cross s": mean(cross), "cross s straight run": straight() / RUN,
        "catches by elephant": per_e, "grabs that missed %": 100.0 * misses / max(1, misses + sum(per_e)),
        "first in lost s": mean(first_lost), "last in lost s": mean(last_lost),
        "spread in s": mean(gap_in), "spread out s": mean(gap_out),
    }


def fmt(d):
    out = []
    for k, v in d.items():
        if isinstance(v, float):
            out.append("  %-22s %.2f" % (k, v))
        else:
            out.append("  %-22s %s" % (k, v))
    return "\n".join(out)


def main():
    lines = ["R1121 ② elephants: four that follow, reach and wind (flow model, guessed pawns, nobody ran it)", ""]
    lines.append("device: walk %.1f m/s (acc %.1f), turn %g deg/s standing / %g walking, sight %g m, leash %g m, apart %g m, "
                 "reach %g-%g m within %g deg, lock %g s, ring r %g m, held %g s (lift %g, stare %g, unwind %g, trumpet %g), "
                 "a caught pawn loses %.2f s (+ spin %g, dizzy %g), empty coil %g s, spared %g s"
                 % (WALK_V, WALK_ACC, TURN_STAND, TURN_WALK, SIGHT, LEASH, APART, REACH_MIN, REACH_MAX, REACH_CONE, LOCK,
                    GRAB_R, HOLD, LIFT, STARE, PULL, TRUMPET, LOST, SPIN, DIZZY, EMPTY, SPARE))
    lines.append("pawns: run %.1f, sprint %.1f, dive %.1f m/s; react to the red ring 45-95 %% (0.22-0.5 s), falter 0-50 %%" % (RUN, SPRINT, DIVE))
    lines.append("")
    for layout in LAYOUTS:
        for n, spread in ((6, 4.0), (12, 6.0)):
            s = summary(layout, rounds=150 if layout != PICK else 300, n=n, spread=spread)
            lines.append("%s, %d pawns (in over %.0f s)%s" % (layout, n, spread, "  <- picked" if layout == PICK else ""))
            lines.append(fmt(s))
            lines.append("")
    # the picked layout alone: a lone runner who never reacts and one who always does
    lines.append("one pawn alone on " + PICK + ":")
    for skill, label in ((0.0, "never reacts"), (1.0, "always reacts")):
        rng = random.Random(11)
        caught = 0
        lost = []
        for _ in range(300):
            herd = [Elephant(i, h, r) for i, (h, r) in enumerate(LAYOUTS[PICK])]
            t0 = rng.uniform(0.0, CLOCK_SPAN)
            p = Pawn(0, rng, way_for(PICK), t0 + WARM)
            p.skill, p.hesitant = skill, 0.0
            t = t0
            while t < t0 + WARM + 60 and p.left is None:
                for e in herd:
                    e.step(t, DT, [p], herd)
                p.step(t, DT, herd, [p])
                t += DT
            caught += 1 if p.caught_by else 0
            lost.append(p.lost)
        lines.append("  %-14s caught %.0f %%, lost %.2f s on average" % (label, 100.0 * caught / 300, sum(lost) / 300))
    lines.append("")
    text = "\n".join(lines)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text + "\n")
    print(text)


if __name__ == "__main__":
    main()
