#!/usr/bin/env python3
# R1127: a check, without Unity, of what the follow camera's sweep counts as a wall and what it looks past
# (Assets/Scripts/Game/CameraThin.cs). The same arithmetic as CameraThin.At / Wall / Sweep / Blocked, run on boxes:
# a ray that starts inside a box does not meet it (as in the engine), a ball swept along a line touches a box at the
# box's nearest point. It proves the rule's geometry on the cases it was designed for, not how the game feels.
# Usage: python3 Tools/PawnRush/camera_thin_check.py   (exit code 1 if a case comes out wrong)
import math, sys

NEAR, FAR, LIFT, DEPTH, INSET, PASS, SKIN, PARTS = .15, .3, .15, .35, .02, .9, .03, 6
RADIUS = .2

def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def mul(a, k): return (a[0] * k, a[1] * k, a[2] * k)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def norm(a):
    l = math.sqrt(dot(a, a))
    return mul(a, 1 / l)

class Box:
    # centre, size, and a lean about the x axis (degrees, Unity's sense: the top goes towards +z)
    def __init__(self, name, centre, size, lean=0.0):
        self.name, self.c, self.h = name, centre, mul(size, .5)
        t = math.radians(lean)
        self.axes = ((1, 0, 0), (0, math.cos(t), math.sin(t)), (0, -math.sin(t), math.cos(t)))
    def local(self, p):
        d = sub(p, self.c)
        return tuple(dot(d, a) for a in self.axes)
    def turn(self, v): return tuple(dot(v, a) for a in self.axes)
    def world(self, q):
        p = self.c
        for k in range(3): p = add(p, mul(self.axes[k], q[k]))
        return p
    def inside(self, p):
        q = self.local(p)
        return all(abs(q[k]) < self.h[k] for k in range(3))
    def closest(self, p):
        q = self.local(p)
        return self.world(tuple(max(-self.h[k], min(self.h[k], q[k])) for k in range(3)))
    def ray(self, origin, direction, length):
        # distance and normal of the face a ray enters by; None from inside or past it
        if self.inside(origin): return None
        o, d = self.local(origin), self.turn(direction)
        t0, t1, face = 0.0, length, None
        for k in range(3):
            if abs(d[k]) < 1e-9:
                if abs(o[k]) > self.h[k]: return None
                continue
            a, b = (-self.h[k] - o[k]) / d[k], (self.h[k] - o[k]) / d[k]
            if a > b: a, b = b, a
            if a > t0: t0, face = a, (k, -1 if d[k] > 0 else 1)
            t1 = min(t1, b)
            if t0 > t1: return None
        if face is None: return None
        return t0, mul(self.axes[face[0]], face[1])

def nearest(world, origin, direction, length):
    best = None
    for b in world:
        r = b.ray(origin, direction, length)
        if r and (best is None or r[0] < best[0]): best = (r[0], r[1], add(origin, mul(direction, r[0])))
    return best

def line(world, origin, direction, length): return nearest(world, origin, direction, length) is not None

def narrow(world, over, axis, normal):
    back = mul(normal, -1)
    def on(k): return line(world, add(over, mul(axis, k)), back, LIFT + DEPTH)
    one, other = on(NEAR), on(-NEAR)
    if one and other: return False
    if one and on(FAR): return False
    return not (other and on(-FAR))

def thin_at(world, point, normal, direction):
    level = cross(normal, (0, 1, 0))
    if dot(level, level) < .01: level = cross(normal, (1, 0, 0))
    level = norm(level)
    over = add(point, mul(normal, LIFT))
    if not narrow(world, over, level, normal) and not narrow(world, over, cross(normal, level), normal): return False
    return line(world, add(sub(point, mul(normal, INSET)), mul(direction, PASS)), mul(direction, -1), PASS + .05)

def touch(box, start, direction, reach, radius=RADIUS, step=.002):
    # where a ball swept from `start` first touches the box; None if it starts touching it or never does
    def gap(t):
        centre = add(start, mul(direction, t))
        return math.sqrt(dot(sub(centre, box.closest(centre)), sub(centre, box.closest(centre))))
    if gap(0) <= radius: return None
    t = step
    while t <= reach:
        if gap(t) <= radius:
            lo, hi = t - step, t
            for _ in range(30):
                mid = (lo + hi) / 2
                if gap(mid) <= radius: hi = mid
                else: lo = mid
            centre = add(start, mul(direction, hi))
            return hi, box.closest(centre), centre
        t += step
    return None

def sweep(world, start, direction, reach):
    # CameraThin.Sweep: each box's touch, nearest first, up to the first that is a wall
    touches = sorted((t for t in ((touch(b, start, direction, reach), b) for b in world) if t[0]), key=lambda t: t[0][0])
    passed = []
    for (along, point, centre), box in touches:
        if thin_at(world, point, norm(sub(centre, point)), direction):
            passed.append(box.name)
            continue
        return along, box.name, passed
    return reach, None, passed

def blocked(world, origin, direction, reach):
    s = 0.0
    for _ in range(PARTS):
        if s >= reach: break
        hit = nearest(world, add(origin, mul(direction, s)), direction, reach - s)
        if not hit: return False
        if not thin_at(world, hit[2], hit[1], direction): return True
        s += hit[0] + SKIN
    return False

FAILS = []
def case(name, got, want):
    ok = got == want
    if not ok: FAILS.append(name)
    print(("ok   " if ok else "FAIL ") + name + ": " + str(got) + ("" if ok else "   (wanted " + str(want) + ")"))

BACK = (0, 0, -1)
PIVOT = (0, 1.6, 0)
floor = Box("floor", (0, -.5, 0), (40, 1, 40))
wall6 = Box("wall", (0, 2.5, -5.15), (20, 5, .3))          # its face 5 m behind the pivot

print("-- thin things standing free are looked past; the camera goes on to the wall or its full reach")
w = [floor, wall6, Box("post", (0, 1.5, -2), (.15, 3, .15))]
a, at, passed = sweep(w, PIVOT, BACK, 6)
case("a 0.15 m post 2 m behind, a wall at 5 m: stops at", at, "wall")
case("  ... the post was looked past", passed, ["post"])
w = [floor, Box("bar", (0, 1.6, -2), (3.6, .15, .15))]
case("a frame's top bar across the boom: stops at", sweep(w, PIVOT, BACK, 6)[1], None)
w = [floor] + [Box("rung", (0, .3 + .35 * i, -2), (1.8, .06, .06)) for i in range(8)]
case("a ladder's rungs with nothing behind them: stops at", sweep(w, PIVOT, BACK, 6)[1], None)
for off in (0, .07, .13, .2, .25, .29):
    w = [floor, Box("post", (off, 1.5, -2), (.2, 3, .2))]
    case("a 0.2 m square post, its middle %.2f m off the boom: stops at" % off, sweep(w, PIVOT, BACK, 6)[1], None)
for off in (0, .07, .13, .2):
    w = [floor, Box("post", (off, 1.5, -2), (.28, 3, .28))]
    case("a 0.28 m square post met on its face (%.2f m off): stops at" % off, sweep(w, PIVOT, BACK, 6)[1], None)
w = [floor, Box("post", (.3, 1.5, -2), (.28, 3, .28))]
case("  ... met on its corner it is a wall still (two faces of it are found): stops at", sweep(w, PIVOT, BACK, 6)[1], "post")
w = [floor, Box("plank", (0, 1.6, -2), (2, .05, .6))]
case("a plank met edge on (0.6 m deep): stops at", sweep(w, PIVOT, BACK, 6)[1], None)

print("-- walls stay walls")
case("a wall met face on: stops at", sweep([floor, wall6], PIVOT, BACK, 6)[1], "wall")
for off in (0, .1, .2, .3, .4):
    w = [floor, Box("pier", (off, 1.5, -2), (.5, 3, .5))]
    case("a 0.5 m pier, its middle %.2f m off the boom: stops at" % off, sweep(w, PIVOT, BACK, 6)[1], "pier")
for off in (.25, .3, .35, .4, .44):
    w = [floor, Box("block", (1 + off, 1.5, -3), (2, 3, 2))]
    case("a 2 m block's corner, the boom passing %.2f m from its side: stops at" % off, sweep(w, PIVOT, BACK, 6)[1],
         "block" if off < .2 + 1e-6 else None)
for off in (-.15, -.05, .05, .15):
    w = [floor, Box("block", (1 + off, 1.5, -3), (2, 3, 2))]
    case("a 2 m block's corner clipped by the ball (%+.2f m): stops at" % off, sweep(w, PIVOT, BACK, 6)[1], "block")
for yaw in (20, 45, 70):
    d = (math.sin(math.radians(yaw)), 0, -math.cos(math.radians(yaw)))
    w = [floor, Box("block", (0, 1.5, -5), (30, 3, 4))]
    case("a wall met at %d degrees off straight: stops at" % yaw, sweep(w, PIVOT, d, 12)[1], "block")
# a doorway: a 0.2 m wall with an opening; the boom goes through the opening, the ball clips the jamb
for clip in (.05, .12, .19):
    w = [floor, Box("jamb", (.2 - clip + 2, 1.5, -2), (4, 3, .2))]
    case("a door's jamb clipped by %.2f m: stops at" % clip, sweep(w, PIVOT, BACK, 6)[1], "jamb")
w = [floor] + [Box("step", (0, .1 * (i + 1), -1 - .3 * i), (4, .2 * (i + 1), .3)) for i in range(24)]
case("a stair's nosings (the boom running into the stair): stops at a step", sweep(w, (0, 1.2, .5), norm((0, .2, -1)), 6)[1], "step")
case("  ... and nearly along the stair, from a piece on its third step", sweep(w, (0, 1.6, -1.6), norm((0, .45, -1)), 6)[1], "step")
w = [floor, wall6, Box("pilaster", (0, 1.5, -4.85), (.4, 3, .3))]
case("a 0.4 m pilaster lying on a wall: stops at", sweep(w, PIVOT, BACK, 6)[1], "pilaster")
w = [floor, Box("partition", (0, 1.5, -4), (.2, 3, 4))]
case("a 0.2 m partition met end on (the boom along it): stops at", sweep(w, PIVOT, BACK, 6)[1], "partition")
w = [floor, Box("table", (0, 1.6, -3), (2, .05, 1.2))]
case("a table top met edge on (1.2 m deep): stops at", sweep(w, PIVOT, BACK, 6)[1], "table")

print("-- the portrait gallery's stair ladder: the leaning face (R1127) is a wall for the camera and holds the rungs")
lean = math.degrees(math.asin(.6 / 3.5))
lip = (12.5, 9.5, 69.5)
def on_ladder(p):
    t = math.radians(lean)
    d = sub(p, lip)
    return add(lip, (d[0], d[1] * math.cos(t) - d[2] * math.sin(t), d[1] * math.sin(t) + d[2] * math.cos(t)))
slab = Box("ladder", on_ladder((12.5, (5.75 + 9.47) / 2, 69.34 + .43)), (2, 9.47 - 5.75, .86), lean)
landing = Box("landing", (12.5, 3, 68.3), (4, 6, 2.6))
doorstep = Box("doorstep", (12.5, 4.75, 73.3), (4, 9.5, 7.4))
w = [landing, doorstep, slab]
hit = nearest(w, (12.5, 6.02, 68), (0, 0, 1), 3)
case("the face meets the landing at z (LadderFootZ 68.73)", round(hit[2][2], 2), 68.73)
hit = nearest(w, (12.5, 7.5, 68.6), (0, 0, 1), 3)
case("H1's look (12.5, 7.5, 68.6) forward meets the leaning face, held (|normal.y| <= 0.57)", abs(hit[1][1]) <= .57 and 68.9 < hit[2][2] < 69.1, True)
top = max(slab.world((sx * slab.h[0], slab.h[1], sz * slab.h[2]))[1] for sx in (-1, 1) for sz in (-1, 1))
case("the slab's top is under the doorstep's lip (9.5)", 9.45 < top <= 9.5, True)
low = slab.world((0, -slab.h[1], -slab.h[2]))
case("the slab's foot is under the landing's floor", low[1] < 6 and low[2] < 69.6, True)
# a bot's look up the face (WayMap.WallUp): every 0.2 m the face is no more than LeanStep further than at the look before
feet, far, steps = (12.5, 6, 68.3), None, []
y = .5
while y < 3.5:
    hit = nearest(w, (feet[0], feet[1] + y, feet[2]), (0, 0, 1), 3)
    if far is not None: steps.append(hit[0] - far)
    far = hit[0]
    y += .2
case("a bot's looks up the face: each at most 0.08 m further than the last", max(steps) <= .08 and min(steps) > 0, True)
climber = (12.5, 8, on_ladder((12.5, 8, 69.34))[2] - .35)
case("a climber's camera, behind it: stops at", sweep(w, add(climber, (.45, .6, 0)), BACK, 6)[1], None)

print("-- is the piece hidden from an eye? (the camera cuts in only then)")
w = [floor, Box("post", (0, 1.5, -2), (.15, 3, .15))]
case("an eye 4 m back, a post between: hidden", blocked(w, (0, 1.6, -4), (0, 0, 1), 3.95), False)
w = [floor, Box("thin wall", (0, 1.5, -2), (6, 3, .2))]
case("an eye 4 m back, a 0.2 m wall between: hidden", blocked(w, (0, 1.6, -4), (0, 0, 1), 3.95), True)
w = [floor, Box("jamb", (2.35, 1.5, -2), (4, 3, .2))]
case("an eye 4 m back, a jamb beside the line of sight: hidden", blocked(w, (0, 1.6, -4), (0, 0, 1), 3.95), False)

print()
print("%d wrong" % len(FAILS) if FAILS else "all as designed")
sys.exit(1 if FAILS else 0)
