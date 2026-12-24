#!/usr/bin/env python3
# R1127: a check, without Unity, of what the follow camera's sweep counts as a wall and what it looks past
# (Assets/Scripts/Game/CameraThin.cs: At / Wall / Sweep), and where it may stand past that wall while the piece is seen
# (CameraSight.cs: Farthest - R1127 3), and which hiding things are walls that bring it in and which obstacles the piece
# shows behind (CameraSight.Hit - R1127 5; 6: shown as its silhouette, CameraSilhouette, where 5 cut a round window), and
# where the silhouette shows (a drawn thing more than its pull in front of the piece). The same arithmetic, run on boxes:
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
    # centre, size, and a lean about the x axis (degrees, Unity's sense: the top goes towards +z); R1127 5: `see` a part
    # the camera passes through (CameraSeeThrough), `drawn` whether a model is drawn there (False: an invisible blocker);
    # R1127 6: `met` whether it has a collider (False: drawn only), `skill` whether a skill draws it (a rope wound round
    # the piece: drawn only, under the root of the skills' effects)
    def __init__(self, name, centre, size, lean=0.0, see=False, drawn=True, met=True, skill=False):
        self.name, self.c, self.h = name, centre, mul(size, .5)
        self.see, self.drawn, self.met, self.skill = see, drawn, met and not skill, skill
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

print("-- R1127 3 / 5 / 6: past the wall the sweep met, while the piece is shown (CameraSight)")
STEP, SPOTS, FLOOR_REACH, SKIN2, FACES, CLOSEST = .3, 10, 40, .03, 10, .3
SEEN_ENOUGH, SEEN_STAY = 3, 2          # R1127 5 (3 had 2 / 1)
MARKS = [(0, .45), (0, .25), (0, .05), (0, -.17), (-.2, .25), (.2, .25)]
FLOOR_UP, FEET_BELOW, WALL_SIDE = .15, .26, 3.0
# CameraSilhouette's: what stands nearer than this in front of the piece does not hide it - PULL with a skill's rope on it
# (unless something of the place begins within COVER_NEAR of its middle), else PULL_LOW; with something of the place on its
# sight lines PULL_LOW at its lowest part and PULL_HIGH above it (the heights over its lowest point between the two)
PULL, PULL_LOW, PULL_HIGH, LOW_TO, HIGH_FROM, COVER_NEAR = .4, .25, .05, .06, .14, .8
CLEAR, BEHIND, BLOCKED = 0, 1, 2
SILHOUETTE = [True]                     # CameraSilhouette.Works (the URP and its shader there)

def solid(world): return [b for b in world if b.met and not b.see]   # what the sweep, the eye's checks and Inside meet (Stops)

def touching(world, eye, r):
    return any(math.dist(eye, b.closest(eye)) <= r for b in solid(world))

def under(world, eye): return line(solid(world), eye, (0, -1, 0), FLOOR_REACH)

def entered(world, a, b):
    d = sub(b, a); length = math.sqrt(dot(d, d))
    if length < 1e-3: return 0
    d = mul(d, 1 / length); n, s = 0, 0.0
    for _ in range(FACES):
        if s >= length: break
        hit = nearest(solid(world), add(a, mul(d, s)), d, length - s)
        if not hit: break
        n += 1; s += hit[0] + SKIN2
    return n

def inside(world, pivot, eye): return entered(world, pivot, eye) - entered(world, eye, pivot)

def sides(box): return [2 * box.h[k] for k in range(3)]
def is_wall(box): return sorted(sides(box))[1] >= WALL_SIDE      # CameraSight.IsWall: both longer sides

def floor_line(body): return body[1] - FEET_BELOW + FLOOR_UP      # CameraSight.PieceAt

def hit_cover(box, point, body):
    # CameraSight.Hit: the floor line, then (with the silhouette) a wall or an obstacle the piece shows behind
    if point[1] < floor_line(body): return BLOCKED
    if not SILHOUETTE[0]: return CLEAR if box.see else BLOCKED
    if not box.see and is_wall(box): return BLOCKED
    return BEHIND

def line_cover(world, a, b, body, found=None):
    d = sub(b, a); length = math.sqrt(dot(d, d))
    if length <= .05: return CLEAR
    d = mul(d, 1 / length); length -= .05
    worst = CLEAR
    for box in world:
        r = box.ray(a, d, length) if box.met else None
        if r is None: continue
        cover = hit_cover(box, add(a, mul(d, r[0])), body)
        if cover == BEHIND and found is not None: found.append(box.name)
        worst = max(worst, cover)
    return worst

def mark(body, right, m): return add(add(body, mul(right, m[0])), (0, m[1], 0))

def look(world, eye, body, right, found=None):
    covers = [line_cover(world, eye, mark(body, right, m), body, found) for m in MARKS]
    return covers.count(CLEAR), covers.count(BEHIND), covers.count(BLOCKED)

def shown_count(world, eye, body, right):
    c, k, _ = look(world, eye, body, right)
    return c + k

def covered(world, eye, body, right, within=math.inf):
    # CameraSight.Covered
    def near(to):
        d = sub(eye, to); length = math.sqrt(dot(d, d))
        return add(to, mul(d, min(within, length) / length))
    return any(line_cover(world, near(mark(body, right, m)), mark(body, right, m), body) != CLEAR for m in MARKS)

def roped(world, body):
    # CameraSilhouette.Roped: a skill's drawing whose box meets the piece's (0.8 x 1 x 0.54 m on its feet, 0.1 m larger all round)
    middle, half = add(body, (0, .244, 0)), (.5, .6, .37)
    return any(b.skill and b.drawn and all(abs(b.c[k] - middle[k]) <= b.h[k] + half[k] for k in range(3)) for b in world)

def pull_at(world, eye, point, body, right):
    # CameraSilhouette.Reach (the piece's lowest point: its feet, on the floor)
    rope = roped(world, body)
    if not covered(world, eye, body, right, COVER_NEAR if rope else math.inf): return PULL if rope else PULL_LOW
    up = point[1] - (body[1] - .256)
    return PULL_LOW + (PULL_HIGH - PULL_LOW) * max(0, min(1, (up - LOW_TO) / (HIGH_FROM - LOW_TO)))

def silhouette_at(world, eye, point, body=(0, .256, 0), right=(1, 0, 0)):
    # CameraSilhouette's fill at one pixel of the piece (`point` on its surface): something drawn - a wall, an obstacle or
    # the floor alike, see-through or not - stands more than the pull in front of it
    d = sub(point, eye); length = math.sqrt(dot(d, d)); d = mul(d, 1 / length)
    pull = pull_at(world, eye, point, body, right)
    return any(b.drawn and b.ray(eye, d, length) is not None and b.ray(eye, d, length)[0] < length - pull for b in world)

def outlined(world, eye, body, right):
    return sum(silhouette_at(world, eye, mark(body, right, m), body, right) for m in MARKS)

def need(d, standing, step): return SEEN_STAY if d <= standing + step * .5 else SEEN_ENOUGH

def farthest(world, pivot, back, safe, reach, body, right, standing=-1):
    step = max(STEP, (reach - safe) / SPOTS)
    d = reach
    while d > safe + step * .5:
        eye = add(pivot, mul(back, d))
        if not touching(world, eye, RADIUS) and shown_count(world, eye, body, right) >= need(d, standing, step) \
                and under(world, eye) and inside(world, pivot, eye) == 0:
            return d
        d -= step
    # R1127 5: the sweep's answer if the piece is shown from there; else the furthest spot nearer that shows it
    in_step = max(STEP, safe / SPOTS)
    if safe <= CLOSEST + in_step * .5 or shown_count(world, add(pivot, mul(back, safe)), body, right) >= need(safe, standing, in_step):
        return safe
    some, d = -1, safe - in_step
    while d >= CLOSEST:
        seen = shown_count(world, add(pivot, mul(back, d)), body, right)
        if seen >= need(d, standing, in_step): return d
        if some < 0 and seen > 0: some = d
        d -= in_step
    return some if some > 0 else safe

def camera(world, pitch=15, yaw=0, reach=6, standing=-1, silhouette=True, body=(0, .256, 0)):
    SILHOUETTE[0] = silhouette
    t, y = math.radians(pitch), math.radians(yaw)
    right = (math.cos(y), 0, -math.sin(y))
    back = (-math.sin(y) * math.cos(t), math.sin(t), -math.cos(y) * math.cos(t))
    pivot = add(add(body, (0, .6, 0)), mul(right, .45))
    safe = sweep(solid(world), pivot, back, reach)[0]
    at = farthest(world, pivot, back, safe, reach, body, right, standing)
    SILHOUETTE[0] = True
    return round(safe, 2), round(at, 2)

def eye_of(pitch=15, d=6, body=(0, .256, 0)):
    t = math.radians(pitch)
    return add(add(add(body, (0, .6, 0)), (.45, 0, 0)), mul((0, math.sin(t), -math.cos(t)), d))

BODY, RIGHT = (0, .256, 0), (1, 0, 0)
ground = Box("floor", (0, -.5, 0), (60, 1, 60))
crate = Box("crate", (1.3, 1.3, -2.5), (2, 2.6, 2))
wall = Box("wall", (0, 1.5, -2.2), (8, 3, .4))
crate_row = Box("crates", (0, 1.3, -3), (8, 2.6, 2))
block = Box("block", (0, 2.5, -6), (8, 5, 2))

print("   (3's rules with the silhouette off: whatever hides the piece is a wall)")
safe, at = camera([ground, crate], silhouette=False)
case("a crate's end beside the boom (the sweep stops at %.2f m): the camera stays out at" % safe, at, 6)
SILHOUETTE[0] = False
case("  ... the piece is shown from there (three of six or more)", shown_count([ground, crate], eye_of(), BODY, RIGHT) >= SEEN_ENOUGH, True)
SILHOUETTE[0] = True
safe, at = camera([ground, wall], silhouette=False)
case("a wall right behind the piece hides it: in front of the wall (%.2f m)" % safe, at, safe)
safe, at = camera([ground, crate_row], pitch=15, silhouette=False)
case("a row of crates behind, the camera low (15 degrees): hidden, in front of them", at, safe)
safe, at = camera([ground, crate_row], pitch=50, silhouette=False)
case("  ... the camera looking down (50 degrees), over the crates: stays out at", at, 6)
safe, at = camera([ground, block], silhouette=False)
case("a block where the eye would be: in front of it, as the sweep (%.2f m)" % safe, at, safe)
door = [ground, Box("wall W", (-2.6, 1.5, -2.2), (4, 3, .4)), Box("wall E", (2.95, 1.5, -2.2), (4, 3, .4)), Box("lintel", (0, 2.75, -2.2), (8, .5, .4))]
safe, at = camera(door, silhouette=False)
case("a door's jamb clipped by the boom, the piece seen through the door: stays out past it at", at, 6)
edge = [Box("floor", (0, -.5, 4), (20, 1, 12)), crate]
safe, at = camera(edge, silhouette=False)
case("past the crate is the void round the course (no floor under the eye): in front of the crate", at, safe)
EYE6 = eye_of()
low2 = [ground, Box("low crate", (-.8, .55, -2.5), (2, 1.1, 2))]
SILHOUETTE[0] = False
case("(a low crate, 1.1 m, placed so that two points of six are shown from 6 m: the head over it and a shoulder)", shown_count(low2, EYE6, BODY, RIGHT), 2)
SILHOUETTE[0] = True
safe, at = camera(low2, silhouette=False)
case("  ... after a cut a spot needs three (R1127 5): nearer (%.2f m)" % at, at < 6, True)
safe, at = camera(low2, standing=6, silhouette=False)
case("  ... where the camera stands already, two are enough: stays out at", at, 6)
low1 = [ground, Box("low crate", (0, .55, -2.5), (2, 1.1, 2))]
SILHOUETTE[0] = False
case("(the low crate moved so that one point of six is shown)", shown_count(low1, EYE6, BODY, RIGHT), 1)
SILHOUETTE[0] = True
safe, at = camera(low1, standing=6, silhouette=False)
case("  ... one is no longer enough where it stands (R1127 5; 3 stayed out): comes in (%.2f m)" % at, at < 6, True)

big = Box("big", (0, 2, -6), (4, 4, 4))
case("the line out to an eye inside a box meets one face more than the line back (inside)", inside([ground, big], (0, 1, 0), (0, 1.5, -6)), 1)
case("  ... and none more for an eye past it", inside([ground, big], (0, 1, 0), (0, 1.5, -9)), 0)

print("-- R1127 5: what is a wall (both longer sides 3 m or more) and what an obstacle")
for name, size, want in (("a hall's wall 20 x 4.4 x 0.5", (20, 4.4, .5), True), ("a corner wall 6 x 4 x 0.4", (6, 4, .4), True),
                         ("a pier 3 x 6 x 3", (3, 6, 3), True), ("a ceiling 8 x 0.3 x 8", (8, .3, 8), True),
                         ("a walkway 3 x 0.3 x 20", (3, .3, 20), True), ("a column 0.7 x 17 x 0.7", (.7, 17, .7), False),
                         ("a row of crates 8 x 2.6 x 2", (8, 2.6, 2), False), ("a rolling shelf 1.94 x 2.4 x 5", (1.94, 2.4, 5), False),
                         ("a railing 3 x 1 x 0.12", (3, 1, .12), False), ("a low partition 6 x 2.5 x 0.2", (6, 2.5, .2), False),
                         ("a beam 0.5 x 0.5 x 6", (.5, .5, 6), False), ("a table 6 x 1 x 2", (6, 1, 2), False),
                         ("a paternoster cabin's side 2.4 x 0.9 x 0.08", (2.4, .9, .08), False)):
    case(name + ": a wall", is_wall(Box(name, (0, 0, 0), size)), want)
ramp = Box("ramp", (0, 0, 0), (4, .4, 10), lean=30)
case("a ramp 4 wide, 10 long, leaning 30 degrees: a wall (its own sides)", is_wall(ramp), True)
case("a 6 m beam leaning 45 degrees: an obstacle (long in one way only)", is_wall(Box("brace", (0, 0, 0), (.5, .5, 6), lean=45)), False)

print("-- R1127 5 / 6: obstacles do not bring the camera in - the piece shows behind them as its silhouette; walls, slabs and the floor do")
pillar = Box("pillar", (.19, 3, -2.5), (.7, 6, .7))
safe, at = camera([ground, pillar])
case("a 0.7 m pillar hides the piece's middle (the sweep stops at %.2f m): an obstacle - the camera stays out at" % safe, at, 6)
case("  ... and the silhouette shows where it hides the piece (points of six)", outlined([ground, pillar], eye_of(), BODY, RIGHT) >= 2, True)
safe, at = camera([ground, crate_row], pitch=15)
case("the row of crates 2.6 m high, the camera low: an obstacle - stays out at", at, 6)
case("  ... the silhouette shows over the crates", outlined([ground, crate_row], eye_of(), BODY, RIGHT) >= 2, True)
safe, at = camera([ground, wall])
case("the 3 m wall 2 m behind the piece: a wall - in front of it as before (%.2f m)" % safe, at, safe)
case("  ... from there the piece is in plain view: no silhouette", outlined([ground, wall], eye_of(d=at), BODY, RIGHT), 0)
corner = Box("corner wall", (-2.78, 2, -2.5), (6, 4, .4))     # its end 0.22 m right of the piece; the boom passes it
safe, at = camera([ground, corner])
case("a corner wall (6 x 4 m) over the piece's middle, off the boom (the sweep goes on to %.2f m): comes in from the start (%.2f m)" % (safe, at), at < safe, True)
case("  ... from 6 m only the right shoulder is shown (the wall hides the rest: no obstacle there)", look([ground, corner], eye_of(), BODY, RIGHT), (1, 0, 5))
case("  ... from where it comes in, the piece is shown", shown_count([ground, corner], eye_of(d=at), BODY, RIGHT) >= SEEN_STAY, True)
low_wall = Box("crates at the corner", (-2.78, 1.3, -2.5), (6, 2.6, .4))
safe, at = camera([ground, low_wall])
case("the same corner as a row of crates 2.6 m high: an obstacle - stays out at", at, 6)
shelf = Box("rolling shelf", (.2, 1.2, -2), (1.94, 2.4, 5), see=True)
safe, at = camera([ground, shelf])
case("a rolling shelf the camera passes through (the cabinet's aisle): stays out at", at, 6)
found = []
look([ground, shelf], eye_of(), BODY, RIGHT, found)
case("  ... the piece is behind it, not skipped (R1127 4 skipped it), and the silhouette shows", ("rolling shelf" in found, outlined([ground, shelf], eye_of(), BODY, RIGHT) >= 2), (True, True))
rail = Box("tower railing", (0, .5, -.35), (3, 1, .12), see=True)
case("a railing 0.35 m behind the piece (4's near cut could not reach it): stays out, the silhouette shows over it", (camera([ground, rail], pitch=5)[1], outlined([ground, rail], eye_of(pitch=5), BODY, RIGHT) > 0), (6, True))
board = Box("board", (0, .9, -.33), (2, 1.2, .06))
back = (0, .45, -.2)     # a point on the piece's back
case("a board 0.1 m behind its back: the silhouette shows over it", silhouette_at([ground, board], eye_of(), back), True)
figure = Box("figure", (-.5, .8, .15), (1.4, 1.6, 1.1), met=False)     # its near face 0.4 m from the piece's middle, 0.2 m from its back
rail_off = Box("rail 2 m off", (0, 1.16, -2), (4, .16, .16))
case("a figure drawn only that it stands half inside (the banquet's timpanist), a rail further off on its sight lines: the silhouette shows over it", silhouette_at([ground, figure, rail_off], eye_of(), back), True)
case("  ... the limit: with nothing of the place on its sight lines what is drawn only and lies nearer than %.2f m leaves it bare" % PULL_LOW, silhouette_at([ground, figure], eye_of(), back), False)
rope = [Box("rope", (0, .36, -.36), (.72, .06, .04), skill=True)]     # its near side; the points behind it: its back, its two sides
behind_rope = [(0, .3, -.2), (-.2, .25, -.1), (.2, .25, -.1)]
case("a rope a skill winds round it, 0.36 m from its middle (drawn only): in front of its back and both sides", all(nearest(rope, eye_of(), mul(sub(p, eye_of()), 1 / math.dist(p, eye_of())), math.dist(p, eye_of())) for p in behind_rope), True)
case("  ... no silhouette over it", [silhouette_at([ground] + rope, eye_of(), p) for p in behind_rope], [False] * 3)
aside = Box("pillar aside", (.62, 2, -2), (.7, 4, .7))
case("  ... nor beside a pillar 2 m off that hides its right side - which shows over the pillar", [silhouette_at([ground, aside] + rope, eye_of(), p) for p in behind_rope], [False, False, True])
case("  ... the limit: with a board right at its back as well the rope is painted too", silhouette_at([ground, board] + rope, eye_of(), back), True)
case("  ... a skill's rope that lies elsewhere (2 m to the side) changes nothing: the figure's place as without it", silhouette_at([ground, figure, rail_off, Box("rope", (2, .36, 0), (.72, .06, .72), skill=True)], eye_of(), back), True)
cabin_body = (0, 6 + .256, 0)
cabin = [ground, Box("cabin floor", (0, 5.925, 0), (2.4, .15, 1.9), see=True)]
safe, at = camera(cabin, pitch=-40, body=cabin_body)
case("standing on a paternoster cabin's floor, the camera under it looking up (the sweep passes the floor: %.2f m): the floor brings it up (%.2f m)" % (safe, at), at < 2, True)
case("  ... from there the piece is shown", shown_count(cabin, eye_of(pitch=-40, d=at, body=cabin_body), cabin_body, RIGHT) >= SEEN_STAY, True)
balcony = Box("balcony", (0, 2.75, -5), (8, .3, 8))
safe, at = camera([ground, balcony], pitch=50)
case("a balcony slab (8 x 8 m) between the piece and the camera over it: a slab - under it (%.2f m)" % safe, at, safe)
beam = Box("beam", (0, 2.75, -2.5), (8, .3, .5))
safe, at = camera([ground, beam], pitch=50)
case("  ... a 0.5 m beam in its place: an obstacle - stays out over it at", at, 6)
ghost = Box("invisible crates", (0, 1.3, -3), (8, 2.6, 2), drawn=False)
safe, at = camera([ground, ghost])
case("an invisible blocker (nothing drawn): stays out at", at, 6)
case("  ... the piece is in plain view: no silhouette", outlined([ground, ghost], eye_of(), BODY, RIGHT), 0)
wire = Box("rail across", (0, .88, -2), (8, .06, .06))     # across the line to the feet only
case("a thin rail across one point only: stays out, the silhouette only on that strip", (camera([ground, wire])[1], outlined([ground, wire], eye_of(), BODY, RIGHT)), (6, 1))
top = (0, 1.256, 0)
platform = [ground, Box("platform", (0, .5, 1), (8, 1, 6))]
low_eye = add(top, (.45, -1.2, -5))
case("the piece on a platform, the camera low: lines in through the platform's side are under the floor line - none behind an obstacle", look(platform, low_eye, top, RIGHT)[1], 0)
sole = (0, -.05, 0)                     # the bottom of a foot 5 cm into the floor
case("a foot 5 cm into the floor, the camera at 15 degrees: no silhouette there (the floor is less than %.2f m in front)" % PULL_LOW, silhouette_at([ground], eye_of(), sole), False)
case("  ... nor from a low camera (5 degrees)", silhouette_at([ground], eye_of(pitch=5), sole), False)
case("  ... but behind a 0.3 m step ending 0.5 m in front of it, the foot shows", silhouette_at([ground, Box("step", (0, .15, -1.5), (4, .3, 2))], eye_of(pitch=5), (0, .02, 0)), True)
safe, at = camera([ground, crate_row], silhouette=False)
case("the silhouette off (no URP, CameraSilhouette.On false): the crates are a wall again, as in 3 (%.2f m)" % safe, at, safe)

print()
print("%d wrong" % len(FAILS) if FAILS else "all as designed")
sys.exit(1 if FAILS else 0)
