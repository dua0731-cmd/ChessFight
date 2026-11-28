"""Quick feasibility numbers for the royal vault v4 ideas (Pawn Rush movement as in RoyalVaultRules)."""
import math, random

G = 9.81
UP_G, FALL_G = G * 1.4, G * 1.61          # Pawn Rush rise / fall gravity
JUMP_V = 4.9                               # jump up speed
RUN, SPRINT = 2.5, 3.6

def air_to(h, vy=JUMP_V):
    """Seconds from take-off until the feet come back down to height h (relative), or None if never reached."""
    t_up = vy / UP_G
    apex = vy * vy / (2 * UP_G)
    if h > apex:
        return None
    return t_up + math.sqrt(2 * (apex - h) / FALL_G)

print("apex", round(JUMP_V**2 / (2 * UP_G), 3), "air onto +0.5", round(air_to(0.5), 3), "reach run", round(RUN * air_to(0.5), 3))
print("flat air", round(air_to(0.0), 3), "flat jump run", round(RUN * air_to(0.0), 2), "sprint", round(SPRINT * air_to(0.0), 2))

# ---------------------------------------------------------------- 1. hydraulic coin stacks
BASE = [0.0, 0.5, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0]   # forecourt, rows 1..7 (row 4 = the static rest pair), J1
MOVING = [False, True, True, True, False, True, True, True, False]
A, T = 0.35, 4.0
GAP = 0.85  # edge to edge

def top(k, t, lane_shift=0.0):
    if not MOVING[k]:
        return BASE[k]
    phase = (k * T / 4 + lane_shift) % T
    return BASE[k] + A * math.sin(2 * math.pi * (t + phase) / T)

def vel(k, t, lane_shift=0.0):
    if not MOVING[k]:
        return 0.0
    phase = (k * T / 4 + lane_shift) % T
    return A * 2 * math.pi / T * math.cos(2 * math.pi * (t + phase) / T)

def hop_ok(k, t, v=RUN, margin=0.05, lane_shift=0.0):
    """Hop from k to k+1 pressed at t from the edge: the take-off stack's climb adds to the jump; the landing stack has moved."""
    vy = JUMP_V + max(0.0, vel(k, t, lane_shift))    # a rising stack throws the pawn higher, a falling one does not help
    rise_now = top(k + 1, t, lane_shift) - top(k, t, lane_shift)
    # find the landing: the feet come down onto the next top while the horizontal run covers the gap plus 0.3 m in
    for n in range(1, 200):
        s = n * 0.005
        y = vy * s - 0.5 * UP_G * s * s if s < vy / UP_G else vy * vy / (2 * UP_G) - 0.5 * FALL_G * (s - vy / UP_G) ** 2
        x = v * s
        if x >= GAP + 0.3:
            land = top(k + 1, t + s, lane_shift) - top(k, t, lane_shift)
            return y >= land + margin, land
    return False, rise_now

for v, name in ((RUN, "run"), (SPRINT, "sprint")):
    shares = []
    for k in range(8):
        ok = sum(hop_ok(k, i * 0.01, v)[0] for i in range(int(T / 0.01)))
        shares.append(ok / (T / 0.01))
    print("coins", name, "hop window share by hop", [round(s, 2) for s in shares])

def careful_chain(t0, v=RUN, reposition=0.6, react=0.15, lane_shift=0.0):
    """Wait on each stack for a hop that works, re-centre, hop. Returns the seconds for the 8 hops."""
    t = t0
    for k in range(8):
        while not hop_ok(k, t + react, v, 0.08, lane_shift)[0]:
            t += 0.02
        t += react + air_to(0.0) * 0.8 + reposition
    return t - t0

def static_chain(v=RUN, reposition=0.6):
    return 8 * (air_to(0.5) + reposition)

random.seed(7)
for v, name in ((RUN, "run"), (SPRINT, "sprint")):
    times = [careful_chain(random.uniform(0, 100), v) for _ in range(400)]
    print("coins careful", name, "mean %.1f s (static %.1f s) -> +%.1f s" % (sum(times) / len(times), static_chain(v), sum(times) / len(times) - static_chain(v)))

blind_falls = 0
trials = 4000
for _ in range(trials):
    t = random.uniform(0, 100)
    for k in range(8):
        ok, _ = hop_ok(k, t, RUN, 0.0)
        if not ok:
            blind_falls += 1
            break
        t += air_to(0.5) + 0.6
print("coins blind crossings that fall at least once: %.0f %%" % (100 * blind_falls / trials))

# ---------------------------------------------------------------- 2. gold key pendulum (swings across x, between rows 5 and 6)
L, AMP, TK = 6.0, math.radians(40), 4.0
BIT_X, BODY = 1.4, 0.6
def key_x(t):
    return L * math.sin(AMP * math.sin(2 * math.pi * t / TK))
vmax = L * AMP * 2 * math.pi / TK
print("key bottom speed %.1f m/s" % vmax)
lane = 2.2
hit_s = sum(1 for i in range(int(TK / 0.001)) if abs(key_x(i * 0.001) - lane) < (BIT_X + BODY) / 2) * 0.001
print("key over a lane per period: %.2f s (two passes)" % hit_s)
cross = (0.6 + BODY) / RUN
print("blind hop through the key's plane: P(hit) about %.0f %%" % (100 * min(1, (hit_s + 2 * cross) / TK)))
print("careful window per pass: about %.2f s" % (TK / 2 - hit_s / 2 - cross))

# ---------------------------------------------------------------- 3. the chess trap board
TILE = 1.5
print("board: flat jump over one open tile (1.5 m + 0.3 body) at a run", round(RUN * air_to(0.0), 2), "m, sprint", round(SPRINT * air_to(0.0), 2), "m")
print("board: a warned tile (0.9 s) can be left at a run over", round(RUN * 0.9, 2), "m")
