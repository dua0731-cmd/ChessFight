# The Royal Chapel v8 (2026-12-25, R1131): off a shell of the font's wide ring once bubbles come up round it - how much of the time a dish of the
# middle ring can be reached, and how often one comes within the warning. Behind RoyalChapelRules.Font's SinkWarn. A sum, nobody played it.
# Run: python -B chapel_fountain_leave.py. It says:
#   at a run     open 18 % of the time, nine of ten within 1.6 s: half of them get off within a warning of 1.2 s, all within 2.4 s
#   at a sprint  open 66 % of the time, nine of ten within 0.6 s: 95 in 100 within 1.2 s, all within 1.8 s
# (half a second of each warning goes by before anybody moves; a jump off a dish is .6 s in the air and goes 1.9 m at a run, 2.35 m at a sprint,
# over the floor's own way, as the bots' hops.csv measured them)
import math, random

random.seed(5)
WIDE_R, OUTER_R, DISH_R = 13.1, 8.7, 1.5
WIDE_RATE, OUTER_RATE, OUTER_COUNT = -360 / 55, 360 / 36, 10
RUNUP, FLIGHT, SEES = 1.35, .6, .5


def point(r, a):
    return r * math.sin(math.radians(a)), r * math.cos(math.radians(a))


def windows(sprint, seconds=8):
    speed, leap = (3.6, 2.35) if sprint else (2.5, 1.9)
    a0, b0 = random.uniform(0, 360), random.uniform(0, 360 / OUTER_COUNT)
    out = []
    for i in range(int(seconds / .05)):
        t, a = i * .05, a0 + WIDE_RATE * i * .05
        x, z = point(WIDE_R, a)
        v = math.radians(WIDE_RATE) * WIDE_R
        dx, dz = v * math.cos(math.radians(a)), -v * math.sin(math.radians(a))
        after = RUNUP / speed + FLIGHT
        far = min(math.hypot(tx - x - dx * after, tz - z - dz * after)
                  for tx, tz in (point(OUTER_R, b0 + 360 / OUTER_COUNT * k + OUTER_RATE * (t + after)) for k in range(OUTER_COUNT)))
        out.append(far <= RUNUP + leap + DISH_R - .2)
    return out


for sprint in (False, True):
    share, waits = 0, []
    for _ in range(400):
        w = windows(sprint)
        share += sum(w) / len(w) / 400
        waits.append(next((i * .05 for i, ok in enumerate(w) if ok), 9))
    waits.sort()
    print("at a sprint" if sprint else "at a run", "open %.0f %% of the time, nine of ten within %.1f s;" % (100 * share, waits[360]),
          ", ".join("warned %.1f s before: %.0f %%" % (warn, 100 * sum(x <= warn - SEES for x in waits) / 400) for warn in (1.2, 1.8, 2.4, 3)))
