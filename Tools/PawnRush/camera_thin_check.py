#!/usr/bin/env python3
# R1127: a check, without Unity, of what the follow camera's sweep counts as a wall and what it looks past
# (Assets/Scripts/Game/CameraThin.cs: At / Wall / Sweep), and where it may stand past that wall while the piece is seen
# (CameraSight.cs: Farthest - R1127 3), and what the round window may look through (CameraSight.Windowed - R1127 4).
# The same arithmetic, run on boxes:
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

print("-- R1127 3: past the wall the sweep met, while the piece is seen (CameraSight)")
STEP, SPOTS, FLOOR_REACH, SKIN2, FACES = .3, 10, 40, .03, 10
MARKS = [(0, .45), (0, .25), (0, .05), (0, -.17), (-.2, .25), (.2, .25)]

def touching(world, eye, r):
    return any(math.dist(eye, b.closest(eye)) <= r for b in world)

def open_line(world, a, b):
    d = sub(b, a); length = math.sqrt(dot(d, d)) - .05
    if length <= 0: return True
    return not line(world, a, norm(d), length)

def seen_count(world, eye, body, right):
    return sum(open_line(world, eye, add(add(body, mul(right, m[0])), (0, m[1], 0))) for m in MARKS)

def under(world, eye): return line(world, eye, (0, -1, 0), FLOOR_REACH)

def entered(world, a, b):
    d = sub(b, a); length = math.sqrt(dot(d, d))
    if length < 1e-3: return 0
    d = mul(d, 1 / length); n, s = 0, 0.0
    for _ in range(FACES):
        if s >= length: break
        hit = nearest(world, add(a, mul(d, s)), d, length - s)
        if not hit: break
        n += 1; s += hit[0] + SKIN2
    return n

def inside(world, pivot, eye): return entered(world, pivot, eye) - entered(world, eye, pivot)

# R1127 4: the round window (CameraCutaway) and what it may look through (CameraSight.Windowed)
CUT_AHEAD, FLOOR_UP, FEET_BELOW, MIN_DEPTH = .5, .15, .26, 1.2
WINDOW_THINGS, WINDOW_SOLID, WINDOW_GAP = 3, 3.0, .1

def faces_along(world, a, d, length):
    out, s = [], 0.0
    for _ in range(FACES):
        if s >= length: break
        hit = nearest(world, add(a, mul(d, s)), d, length - s)
        if not hit: break
        out.append(s + hit[0]); s += hit[0] + SKIN2
    return out

def window_spans(world, eye, body, shells=()):
    # colliders and the models' camera shells are paired each on their own (a shell's faces on its collider's would
    # hide one another), then merged
    chest = add(body, (0, MARKS[1][1], 0))
    dv = sub(chest, eye); length = math.sqrt(dot(dv, dv))
    if length < MIN_DEPTH: return None
    d = mul(dv, 1 / length)
    spans = []
    for kind in (world, shells):
        ins, outs = faces_along(kind, eye, d, length), faces_along(kind, chest, mul(d, -1), length)
        if len(ins) != len(outs) or len(ins) >= FACES: return None
        for i, a in enumerate(ins):
            b = length - outs[len(ins) - 1 - i]
            if b < a: return None
            spans.append((a, b))
    if not spans: return None
    spans.sort()
    merged = []
    for a, b in spans:
        if merged and a <= merged[-1][1] + SKIN2: merged[-1] = (merged[-1][0], max(merged[-1][1], b))
        else: merged.append((a, b))
    return merged, length, d

def windowed(world, eye, body):
    got = window_spans(world, eye, body)
    if got is None: return False
    merged, length, d = got
    solid, last = sum(b - a for a, b in merged), max(b for _, b in merged)
    floor_line = body[1] - FEET_BELOW + FLOOR_UP
    return (len(merged) <= WINDOW_THINGS and solid <= WINDOW_SOLID and last <= length - (CUT_AHEAD + WINDOW_GAP)
            and eye[1] + d[1] * merged[0][0] >= floor_line)

def farthest(world, pivot, back, safe, reach, body, right, standing=-1, window=False):
    if safe >= reach - .01: return safe
    step = max(STEP, (reach - safe) / SPOTS)
    d = reach
    while d > safe + step * .5:
        eye = add(pivot, mul(back, d))
        if not touching(world, eye, RADIUS) and under(world, eye):
            need = 1 if d <= standing + step * .5 else 2
            view = seen_count(world, eye, body, right) >= need or (window and windowed(world, eye, body))
            if view and inside(world, pivot, eye) == 0: return d
        d -= step
    return safe

def camera(world, pitch=15, yaw=0, reach=6, standing=-1, window=False, body=(0, .256, 0)):
    t, y = math.radians(pitch), math.radians(yaw)
    right = (math.cos(y), 0, -math.sin(y))
    back = (-math.sin(y) * math.cos(t), math.sin(t), -math.cos(y) * math.cos(t))
    pivot = add(add(body, (0, .6, 0)), mul(right, .45))
    safe = sweep(world, pivot, back, reach)[0]
    return round(safe, 2), round(farthest(world, pivot, back, safe, reach, body, right, standing, window), 2)

def eye_of(pitch=15, d=6, body=(0, .256, 0)):
    t = math.radians(pitch)
    return add(add(add(body, (0, .6, 0)), (.45, 0, 0)), mul((0, math.sin(t), -math.cos(t)), d))

ground = Box("floor", (0, -.5, 0), (60, 1, 60))
crate = Box("crate", (1.3, 1.3, -2.5), (2, 2.6, 2))
safe, at = camera([ground, crate])
case("a crate's end beside the boom (the sweep stops at %.2f m): the camera stays out at" % safe, at, 6)
case("  ... the piece is in view from there (of six points)", seen_count([ground, crate], add(add((0, .856, 0), (.45, 0, 0)), mul((0, math.sin(math.radians(15)), -math.cos(math.radians(15))), 6)), (0, .256, 0), (1, 0, 0)) >= 2, True)
wall = Box("wall", (0, 1.5, -2.2), (8, 3, .4))
safe, at = camera([ground, wall])
case("a wall right behind the piece hides it: in front of the wall (%.2f m)" % safe, at, safe)
crate_row = Box("crates", (0, 1.3, -3), (8, 2.6, 2))
safe, at = camera([ground, crate_row], pitch=15)
case("a row of crates behind, the camera low (15 degrees): hidden, in front of them", at, safe)
safe, at = camera([ground, crate_row], pitch=50)
case("  ... the camera looking down (50 degrees), over the crates: stays out at", at, 6)
block = Box("block", (0, 2.5, -6), (8, 5, 2))
safe, at = camera([ground, block])
case("a block where the eye would be: in front of it, as the sweep (%.2f m)" % safe, at, safe)
door = [ground, Box("wall W", (-2.6, 1.5, -2.2), (4, 3, .4)), Box("wall E", (2.95, 1.5, -2.2), (4, 3, .4)), Box("lintel", (0, 2.75, -2.2), (8, .5, .4))]
safe, at = camera(door)
case("a door's jamb clipped by the boom, the piece seen through the door: stays out past it at", at, 6)
edge = [Box("floor", (0, -.5, 4), (20, 1, 12)), crate]
safe, at = camera(edge)
case("past the crate is the void round the course (no floor under the eye): in front of the crate", at, safe)
EYE6 = add((.45, .856, 0), mul((0, math.sin(math.radians(15)), -math.cos(math.radians(15))), 6))
one = None
for k in range(200):
    trial = [ground, Box("crate", (-1.2 + k * .01, 1.3, -2.5), (2, 2.6, 2))]
    if seen_count(trial, EYE6, (0, .256, 0), (1, 0, 0)) == 1 and camera(trial)[0] < 5:
        one = trial
        break
case("(a crate placed so that one point of six is seen from 6 m)", one is not None, True)
safe, at = camera(one)
case("  ... a new spot needs two: in front of the crate (%.2f m)" % safe, at < 6, True)
safe, at = camera(one, standing=6)
case("  ... where the camera stands already, one is enough: stays out at", at, 6)

big = Box("big", (0, 2, -6), (4, 4, 4))
case("the line out to an eye inside a box meets one face more than the line back (inside)", inside([ground, big], (0, 1, 0), (0, 1.5, -6)), 1)
case("  ... and none more for an eye past it", inside([ground, big], (0, 1, 0), (0, 1.5, -9)), 0)

print("-- R1127 4: through the round window (CameraSight.Windowed; the window: CameraCutaway)")
safe, at = camera([ground, wall], window=True)
case("the wall right behind the piece (0.4 m, 2 m from it): the camera stays out at", at, 6)
case("  ... from there the piece is hidden (of six seen; the window shows at 3 or fewer)", seen_count([ground, wall], eye_of(), (0, .256, 0), (1, 0, 0)) <= 3, True)
safe, at = camera([ground, crate_row], pitch=15, window=True)
case("the row of crates (2 m deep), the camera low: stays out at", at, 6)
deep = Box("deep block", (0, 1.5, -4), (8, 3, 4))
safe, at = camera([ground, deep], window=True)
case("a block 4 m deep (more than %.0f m of solid to look through): in front of it (%.2f m)" % (WINDOW_SOLID, safe), at, safe)
close = Box("panel at the back", (0, 1.5, -.55), (8, 3, .2))
safe, at = camera([ground, close], window=True)
case("a panel 0.45 m behind the piece (the window cuts nothing nearer it than %.1f m): in front of it" % CUT_AHEAD, at, safe)
walls = [ground] + [Box("thin wall %d" % k, (0, 1.5, -1.2 - k * .9), (8, 3, .1)) for k in range(4)]
case("four thin walls one behind the other (more than %d things): not through them from 6 m" % WINDOW_THINGS, windowed(walls, eye_of(), (0, .256, 0)), False)
safe, at = camera(walls, window=True)
case("  ... the camera comes in between them, to where %d are left (%.2f m)" % (WINDOW_THINGS, at), safe < at < 6, True)
spans = window_spans([ground, Box("wall", (0, 1.5, -2.2), (8, 3, .4))], eye_of(), (0, .256, 0), [Box("its shell", (0, 1.5, -2.25), (8, 3, .5))])
case("a wall and its model's shell (faces on one another) count as one thing, as thick as the shell", (len(spans[0]), round(spans[0][0][1] - spans[0][0][0], 2) >= .5), (1, True))
top = (0, 1.256, 0)
platform = [ground, Box("platform", (0, .5, 1), (8, 1, 6))]
low_eye = add(top, (.45, -1.2, -5))
case("the piece on a platform, the camera low: the line goes in through the platform's side", window_spans(platform, low_eye, top) is not None, True)
case("  ... under the floor line (the window keeps the floor): not windowed", windowed(platform, low_eye, top), False)
safe, at = camera([ground, wall], window=False)
case("the window off (no URP, CameraCutaway.On false): in front of the wall as in 3 (%.2f m)" % safe, at, safe)

print()
print("%d wrong" % len(FAILS) if FAILS else "all as designed")
sys.exit(1 if FAILS else 0)
