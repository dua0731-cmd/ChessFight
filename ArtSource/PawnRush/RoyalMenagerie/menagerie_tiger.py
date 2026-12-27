# Sketches for swapping beat ① of the 1-7 Royal Menagerie (R1121). The user, 12-20: "고슴도치 빼고 호랑이로 해서
# 기획 해" - the hedgehogs leave the west lane under the hill and tigers take it. Three tiger devices for the same lane
# (32 m long, 5 m wide, the grass hill 4.4 m high on the left, the pit's rail on the right), each walked 400 times with a
# fixed seed the way menagerie_layout.py walks the hedgehogs, and the section's time budget with that one beat swapped.
# The lane, the budget rows and the pawn's numbers are read from menagerie_layout.py, the drawing helpers from
# menagerie_ideas.py. Sketches only: nothing here is in the game and nobody has run it.
#
# The user picked 가 (12-20, "가 먹이 줄로", then "크기는 확인 해보고 나머지도 확정"): menagerie_layout.py now carries
# the meat-line tigers at x1.5 in place of the hedgehogs, so it reads no hedgehog lane any more. This script, its SVG and
# its numbers file are the record of the pick, made while the layout still had the hedgehogs; run against today's layout
# its "hedgehog" row and the budget base would be the tigers' instead. Keep the files as they are; do not rerun it.
#
#   python menagerie_tiger.py [--png]
#
# Writes Docs/PawnRush/Mockups/R1121_RoyalMenagerie_Tiger.svg and menagerie_tiger_numbers.txt here; --png also writes a
# PNG next to the SVG (for looking at and sending; it stays out of the repo).
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import menagerie_layout as L    # noqa: E402  (runs its walks and flow model on import)
import menagerie_ideas as I     # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_SVG = os.path.join(ROOT, "Docs", "PawnRush", "Mockups", "R1121_RoyalMenagerie_Tiger.svg")
OUT_NUM = os.path.join(HERE, "menagerie_tiger_numbers.txt")

LANE = L.LANE_LEN
V = L.RUN
WALKS = 400

# the tiger: a big cat about the size of a Bengal tiger - body nose to rump, width, shoulder; the tail adds about 1 m
TIG_L, TIG_W, TIG_H = 2.8, 0.9, 1.0
KNOCK = L.DOWN + 1.6             # bowled over by a running tiger and rolled: about 2.8 s

# the six places along the lane shared by 가 and 다 (bearings round the cage; metres along the lane from its start)
LINE_B = tuple(218.0 + 8.4 * k for k in range(6))
LINE_S = tuple(L.LANE_R * math.radians(b - L.LANE_B[0]) for b in LINE_B)
ORDER = (0, 3, 1, 4, 2, 5)       # the places' start times are spread in this order so no wave runs along the lane
BANK = L.BANK_LEN                # the bank's slope length, 4.4 m up over 5.5 m
FOOT, RAIL, WAY = L.BANK_FOOT, L.RAIL_R, L.LANE_R
HALF = L.PAWN_W / 2.0

# ---------------------------------------------------------------- 가 the meat line (recommended)
# At each of the six places a rope runs in a groove from a winch post on the hill top, down the bank and across the
# lane, to a post by the rail; the winch (its wheel turns where everyone can see it) runs on the section's clock. It
# drags a lump of meat down to the rail and, once that is eaten, the next lump back up. The place's tiger chases each
# lump: it crouches and wiggles its rump while the lump starts down (the tell), sprints down the bank and across the
# lane, pins the lump by the rail and eats it lying along the rail (a hurdle by the rail; the way line in the lane's
# middle stays clear), then gets up when the next lump starts up, chases it back across the lane and up the bank, eats
# that on the hill top and goes again. Two crossings a turn.
A_WIGGLE, A_V_DOWN, A_TURN, A_EAT_RAIL = 1.0, 7.0, 0.3, 1.6
A_RISE, A_V_UP, A_V_BANK, A_EAT_TOP = 0.4, 6.0, 4.0, 1.4
A_LATE_DOWN, A_LATE_UP = 0.2, 0.35   # guesses: a long, plain charge down; a short tell (the tiger getting up) going up
A_PIN = RAIL + 0.5               # where the eating tiger's body lies (its middle), along the rail
A_DOWN_AT = A_WIGGLE + (BANK + FOOT - (WAY + HALF)) / A_V_DOWN          # its nose at the way strip, going down
A_DOWN_OCC = (TIG_L + L.PAWN_W) / A_V_DOWN + A_TURN
A_UP0 = A_WIGGLE + (BANK + FOOT - A_PIN) / A_V_DOWN + A_TURN + A_EAT_RAIL
A_UP_AT = A_UP0 + A_RISE + max(0.0, (WAY - HALF) - (A_PIN + TIG_L / 2.0)) / A_V_UP
A_UP_OCC = (TIG_L + L.PAWN_W) / A_V_UP + A_TURN
A_CYCLE = A_UP0 + A_RISE + (FOOT - A_PIN) / A_V_UP + BANK / A_V_BANK + A_EAT_TOP
A_EVENTS = ((A_DOWN_AT, A_DOWN_OCC, TIG_W, "dodge", A_LATE_DOWN, KNOCK),
            (A_UP_AT, A_UP_OCC, TIG_W, "dodge", A_LATE_UP, KNOCK))
A_OFF = tuple(ORDER.index(k) * A_CYCLE / len(LINE_S) for k in range(len(LINE_S)))

# ---------------------------------------------------------------- 나 the napping tigers ("don't wake them")
# After their meal three tigers doze on the bank's foot, heads on their paws at the lane's edge; each one's sight covers
# a stretch of the lane and the three stretches meet end to end. On the section's clock each one sleeps, twitches an
# ear (the tell), then opens its eyes for a while: anyone moving in its stretch then gets a paw swipe (knocked down and
# rolled). Standing still is safe. A frozen pawn that is pushed moves - and the pusher moved too. Each tiger dozes on
# its own rhythm (sleeps of different lengths), so a runner who waited out one is not locked into the next one's look.
B_S = (5.4, 16.1, 26.8)          # where the three lie along the lane
B_REACH = 5.35                   # each sees +-5.35 m along the lane: the stretches meet
B_SLEEP, B_TWITCH, B_LOOK = (4.4, 5.2, 6.0), 1.0, 1.6
B_CYCLE = tuple(sl + B_TWITCH + B_LOOK for sl in B_SLEEP)
B_OFF = (0.0, 2.0, 4.0)
B_REACT = 0.4                    # s an ordinary player takes to stop once the ear twitches
B_SWAT = L.DOWN + 1.6

# ---------------------------------------------------------------- 다 tumbling cubs (the hedgehogs' rolls, as cubs)
# At each of the six places two cubs play-fight on the hill top, tumble down the bank and across the lane together as
# one ball (1.4 m: step aside), wrestle by the rail, then scamper back across one after the other (0.6 m: jump them)
# and up the bank. Their mother lies on the hill top watching (scenery).
C_WIGGLE, C_V_BALL, C_D_BALL, C_WRESTLE = 0.8, 5.0, 1.4, 1.2
C_V_RUN, C_V_BANK, C_D_CUB, C_L_CUB, C_GAP2, C_TOP = 4.0, 3.0, 0.6, 1.0, 0.8, 0.5
C_LATE, C_JUMP_FAIL = 0.3, 0.3   # the hedgehogs' guesses
C_KNOCK, C_TRIP = L.DOWN + 1.0, L.DOWN + 0.6
C_WR = RAIL + C_D_BALL / 2.0     # where the ball stops, against the rail
C_BALL_AT = C_WIGGLE + (BANK + FOOT - (WAY + HALF + C_D_BALL)) / C_V_BALL
C_BALL_OCC = (C_D_BALL + L.PAWN_W) / C_V_BALL
C_UP0 = C_WIGGLE + (BANK + FOOT - C_WR) / C_V_BALL + C_WRESTLE
C_CUB_AT = C_UP0 + max(0.0, (WAY - HALF) - (C_WR + C_L_CUB / 2.0)) / C_V_RUN
C_CUB_OCC = (C_L_CUB + L.PAWN_W) / C_V_RUN
C_CYCLE = C_UP0 + (FOOT - C_WR) / C_V_RUN + BANK / C_V_BANK + C_GAP2 + C_TOP
C_EVENTS = ((C_BALL_AT, C_BALL_OCC, C_D_BALL, "dodge", C_LATE, C_KNOCK),
            (C_CUB_AT, C_CUB_OCC, C_D_CUB, "jump", C_JUMP_FAIL, C_TRIP),
            (C_CUB_AT + C_GAP2, C_CUB_OCC, C_D_CUB, "jump", C_JUMP_FAIL, C_TRIP))
C_OFF = tuple(ORDER.index(k) * C_CYCLE / len(LINE_S) for k in range(len(LINE_S)))


def cross_walk(rng, sf, events, offs, cycle):
    # one ordinary runner along the lane at a random time, past things crossing it at the six places (the
    # hedgehogs' method): returns (seconds, waited, lost to knocks)
    t0 = rng.uniform(0.0, 100.0)
    v = V * sf
    t, s, waited, lost = t0, 0.0, 0.0, 0.0
    for k, sk in enumerate(LINE_S):
        t += (sk - s) / v
        s = sk
        n0 = int(math.floor((t - offs[k]) / cycle))
        hit = None
        for n in range(n0 - 1, n0 + 2):
            for at, occ, w, kind, p, c in events:
                tc = offs[k] + n * cycle + at
                near = t - (w / 2.0 + HALF) / v
                strip = (w + L.PAWN_W) / v
                if tc + occ < near or tc > near + strip:
                    continue
                if hit is None or tc < hit[0]:
                    hit = (tc, occ, near, kind, p, c)
        if hit:
            tc, occ, near, kind, p, c = hit
            if kind == "jump":
                if rng.random() < p:
                    lost += c
                    t += c
                else:
                    t += 0.1
            elif rng.random() < p:
                lost += c
                t += c
            else:
                w_ = tc + occ - near + 0.2
                waited += w_
                t += w_
    t += (LANE - s) / v
    return t - t0, waited, lost


def nap_phase(k, t):
    return (t - B_OFF[k]) % B_CYCLE[k]


def nap_walk(rng, sf):
    # one ordinary runner past the three napping tigers: runs while its stretch's tiger sleeps, stops when the ear
    # twitches (after B_REACT; misses the tell now and then and is swiped), waits at a stretch's edge while the tiger
    # ahead is twitching or looking
    t0 = rng.uniform(0.0, 100.0)
    v = V * sf
    t, s, waited, lost = t0, 0.0, 0.0, 0.0
    for k in range(len(B_S)):
        end = LANE if k == len(B_S) - 1 else B_S[k] + B_REACH
        u = nap_phase(k, t)
        if u >= B_SLEEP[k]:                               # the tiger ahead is twitching or looking: wait at the edge
            w_ = B_CYCLE[k] - u
            waited += w_
            t += w_
        while s < end - 1e-6:
            u = nap_phase(k, t)
            to_twitch = B_SLEEP[k] - u if u < B_SLEEP[k] else 0.0
            run = (end - s) / v
            if run <= to_twitch + B_REACT:
                t += run
                s = end
                break
            go = to_twitch + B_REACT
            t += go
            s += go * v
            if rng.random() < L.miss(B_TWITCH - B_REACT):  # did not stop in time: swiped
                lost += B_SWAT
                t += B_SWAT
                u = nap_phase(k, t)
                if u >= B_SLEEP[k]:
                    w_ = B_CYCLE[k] - u
                    waited += w_
                    t += w_
            else:
                w_ = B_CYCLE[k] - nap_phase(k, t)
                waited += w_
                t += w_
    return t - t0, waited, lost


def summarise(rows):
    tt = [r[0] for r in rows]
    return {"time": L.mean(tt), "wait": L.mean([r[1] for r in rows]), "lost": L.mean([r[2] for r in rows]),
            "p90": L.pct(tt, 0.9)}


def run_all():
    rng = random.Random(1121)
    out = {}
    out["hog"] = {"time": L.W["lane"][0], "wait": L.W["lane"][1], "lost": L.W["lane"][2], "p90": L.W["lane"][3]}
    out["가"] = summarise([cross_walk(rng, rng.uniform(0.95, 1.05), A_EVENTS, A_OFF, A_CYCLE) for _ in range(WALKS)])
    out["나"] = summarise([nap_walk(rng, rng.uniform(0.95, 1.05)) for _ in range(WALKS)])
    out["다"] = summarise([cross_walk(rng, rng.uniform(0.95, 1.05), C_EVENTS, C_OFF, C_CYCLE) for _ in range(WALKS)])
    return out


R = run_all()
HOG_ROW = L.ROWS[1]
assert HOG_ROW[0].startswith("①")


def row_for(key):
    # the ① budget row with this lane device: same metres and move, its wait and loss
    r = R[key]
    wait = r["time"] - LANE / V - r["lost"]
    return HOG_ROW[2], wait, r["lost"], HOG_ROW[5]


def section_total(key):
    move, wait, lost, read = row_for(key)
    return L.budget_total() - L.row_total(HOG_ROW) + move + wait + lost + read


CANDS = [
    {"key": "가", "name": "먹이 줄을 쫓는 호랑이", "rec": True, "tigers": "어른 호랑이 6", "act": "피하기",
     "tell": "언덕 위 도르래가 돌고 고기 덩이가 홈을 따라 먼저 미끄러진다 · 호랑이가 엎드려 엉덩이를 씰룩(1초)",
     "fail": "가로지르는 호랑이에 받혀 넘어짐 약 %.1f초(그 자리)" % KNOCK},
    {"key": "나", "name": "낮잠 자는 호랑이 — 깨우지 마", "rec": False, "tigers": "어른 호랑이 3", "act": "멈추기",
     "tell": "귀가 쫑긋하고 1초 뒤 눈을 뜬다(%.1f초) — 셋이 저마다 다른 박자로 존다" % B_LOOK,
     "fail": "눈 뜬 동안 움직이면 앞발로 툭 — 넘어짐 약 %.1f초(그 자리)" % B_SWAT},
    {"key": "다", "name": "뒹구는 새끼 호랑이", "rec": False, "tigers": "새끼 12 + 어미 1(구경)", "act": "피하기 · 뛰어넘기",
     "tell": "언덕 위에서 둘이 엉겨 씰룩(0.8초) · 홈을 따라 굴러옴",
     "fail": "엉긴 공에 받혀 약 %.1f초 · 새끼에 걸려 약 %.1f초" % (C_KNOCK, C_TRIP)},
]


def write_numbers():
    out = []
    out.append("1-7 Royal Menagerie (R1121) - beat ① with tigers instead of hedgehogs (the user, 12-20). Lane %.1f m, %d walks each, seed 1121." % (LANE, WALKS))
    out.append("Nobody has run any of this; the lane, the pawn and the budget rows come from menagerie_layout.py.")
    out.append("")
    out.append("가 meat line: 6 tigers, cycle %.2f s (wiggle %.1f, down %.1f m/s, eat by the rail %.1f, rise %.1f, up %.1f m/s, bank up %.1f m/s, eat on top %.1f)"
               % (A_CYCLE, A_WIGGLE, A_V_DOWN, A_EAT_RAIL, A_RISE, A_V_UP, A_V_BANK, A_EAT_TOP))
    out.append("   crossings at the way line: down at %.2f s (holds %.2f s), up at %.2f s (holds %.2f s); late %.2f / %.2f"
               % (A_DOWN_AT, A_DOWN_OCC, A_UP_AT, A_UP_OCC, A_LATE_DOWN, A_LATE_UP))
    out.append("나 naps: 3 tigers at %s m, sight +-%.2f m, sleep %s / twitch %.1f / look %.1f (cycles %s), offsets %s, react %.1f s, missed stop %.2f"
               % (", ".join("%.1f" % s for s in B_S), B_REACH, B_SLEEP, B_TWITCH, B_LOOK, B_CYCLE, B_OFF, B_REACT, L.miss(B_TWITCH - B_REACT)))
    out.append("다 cubs: 6 places x 2 cubs, cycle %.2f s: ball %.1f m at %.2f s (holds %.2f), cubs %.1f m at %.2f and %.2f s (hold %.2f)"
               % (C_CYCLE, C_D_BALL, C_BALL_AT, C_BALL_OCC, C_D_CUB, C_CUB_AT, C_CUB_AT + C_GAP2, C_CUB_OCC))
    out.append("")
    out.append("lane walks (mean s | waited | lost to knocks | 9 in 10 within):")
    for key, lab in (("hog", "hedgehogs (design v0.1)"), ("가", "가 meat line"), ("나", "나 naps"), ("다", "다 cubs")):
        r = R[key]
        out.append("  %-24s %5.1f | %4.1f | %4.1f | %5.1f" % (lab, r["time"], r["wait"], r["lost"], r["p90"]))
    out.append("")
    out.append("section budget, one ordinary runner (only row ① changes; the stair share stays):")
    base = L.budget_total()
    out.append("  hedgehogs: row ① %.1f s, section %.1f s, twelve %.0f s" % (L.row_total(HOG_ROW), base, base * L.CROWD))
    for key in ("가", "나", "다"):
        move, wait, lost, read = row_for(key)
        tot = section_total(key)
        out.append("  %s: row ① %.1f s (move %.1f wait %.1f lost %.1f read %.1f), section %.1f s (%+.1f), twelve %.0f s"
                   % (key, move + wait + lost + read, move, wait, lost, read, tot, tot - base, tot * L.CROWD))
    with open(OUT_NUM, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")
    print("\n".join(out))


# ---------------------------------------------------------------- drawing
INK, COL = I.INK, I.COL
TIGER, STRIPE, MUZZLE, MEAT, ROPE = "#e48a2e", "#2b1d12", "#f6ead6", "#b5473a", "#8a6a3a"
SW, SH = I.SW, I.SH


def head(g, hx, hy, r, f, eyes="open", op=1.0):
    g.circle(hx - 0.45 * r, hy - 0.85 * r, 0.3 * r, TIGER, STRIPE, 0.6, op)
    g.circle(hx + 0.35 * r, hy - 0.9 * r, 0.3 * r, TIGER, STRIPE, 0.6, op)
    g.circle(hx, hy, r, TIGER, STRIPE, 0.8, op)
    g.ellipse(hx + f * 0.55 * r, hy + 0.3 * r, 0.5 * r, 0.35 * r, MUZZLE, STRIPE, 0.5, op)
    g.circle(hx + f * 0.95 * r, hy + 0.15 * r, max(0.8, 0.13 * r), STRIPE, STRIPE, 0.3, op)
    ex, ey = hx + f * 0.25 * r, hy - 0.25 * r
    if eyes == "closed":
        g.path("M%.1f,%.1f q%.1f,%.1f %.1f,0" % (ex - 0.18 * r, ey, 0.18 * r, 0.15 * r, 0.36 * r), "none", STRIPE, 0.8)
    elif eyes == "wide":
        g.circle(ex, ey, max(1.6, 0.26 * r), "#ffffff", STRIPE, 0.6, op)
        g.circle(ex + f * 0.06 * r, ey, max(0.9, 0.12 * r), STRIPE, STRIPE, 0.3, op)
    else:
        g.circle(ex, ey, max(0.8, 0.1 * r), STRIPE, STRIPE, 0.3, op)
    for dy in (-0.55, -0.35):
        g.line(hx - f * 0.1 * r, hy + dy * r, hx + f * 0.1 * r, hy + (dy + 0.12) * r, STRIPE, 0.6)


def torso(g, cx, cy, rx, ry, op=1.0):
    g.ellipse(cx, cy, rx, ry, TIGER, STRIPE, 0.9, op)
    for i in range(6):
        sx = cx - rx * 0.7 + i * rx * 0.28
        g.path("M%.1f,%.1f q%.1f,%.1f %.1f,%.1f" % (sx, cy - ry * 0.95, ry * 0.18, ry * 0.5, ry * 0.05, ry * 1.05), "none", STRIPE, max(0.8, ry * 0.14))


def tail(g, pts, k):
    d = "M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (pts[0][0], pts[0][1], pts[1][0], pts[1][1], pts[2][0], pts[2][1])
    g.path(d, "none", STRIPE, max(1.6, 0.16 * k) + 0.8)
    g.path(d, "none", TIGER, max(1.2, 0.16 * k))


def tiger(g, x, gy, M, f=1, pose="stand", s=1.0, op=1.0, eyes=None):
    # side view; x = the body's middle, gy = the ground, f = facing (1 right, -1 left), s = size (cubs about 0.4)
    k = M * s

    def X(dx):
        return x + f * dx * k

    def Y(dy):
        return gy - dy * k

    if pose in ("stand", "run", "crouch"):
        if pose == "run":
            for bx, ex in ((0.55, 1.2), (0.4, 0.85), (-0.6, -1.25), (-0.75, -0.95)):
                g.line(X(bx), Y(0.5), X(ex), Y(0.03), STRIPE, max(2.0, 0.2 * k) + 0.6)
                g.line(X(bx), Y(0.5), X(ex), Y(0.03), TIGER, max(1.4, 0.2 * k))
            tail(g, ((X(-1.0), Y(0.7)), (X(-1.6), Y(0.75)), (X(-1.9), Y(1.0))), k)
            torso(g, x, Y(0.64), 1.08 * k, 0.3 * k, op)
            head(g, X(1.2), Y(0.78), 0.3 * k, f, eyes or "open", op)
        elif pose == "crouch":
            for bx in (0.85, 1.0, -0.7, -0.85):
                g.ellipse(X(bx), Y(0.08), 0.16 * k, 0.08 * k, TIGER, STRIPE, 0.6, op)
            tail(g, ((X(-0.95), Y(0.6)), (X(-1.5), Y(0.9)), (X(-1.4), Y(1.25))), k)
            g.rot(f * 7, x, Y(0.4))
            torso(g, x, Y(0.4), 0.95 * k, 0.28 * k, op)
            g.end()
            head(g, X(1.1), Y(0.32), 0.3 * k, f, eyes or "wide", op)
            for i in (0, 1):
                g.path("M%.1f,%.1f q%.1f,%.1f 0,%.1f" % (X(-1.15 - 0.18 * i), Y(0.75), -f * 0.12 * k, 0.15 * k, 0.3 * k), "none", INK, 0.9)
        else:
            for bx in (0.62, 0.4, -0.55, -0.77):
                g.rect(X(bx) - 0.08 * k, Y(0.55), 0.16 * k, 0.55 * k, TIGER, STRIPE, 0.6, 0, op)
            tail(g, ((X(-0.95), Y(0.75)), (X(-1.55), Y(0.55)), (X(-1.7), Y(0.95))), k)
            torso(g, x, Y(0.68), 0.95 * k, 0.32 * k, op)
            head(g, X(1.05), Y(0.92), 0.3 * k, f, eyes or "open", op)
        return
    # lying: "lie" (head up), "eat" (head down to the meat), "sleep" (head on the paws), "look" (head up, eyes wide),
    # "swat" (head up, a front paw swiping)
    tail(g, ((X(-0.95), Y(0.15)), (X(-1.6), Y(0.0)), (X(-1.7), Y(0.3))), k)
    torso(g, x, Y(0.3), 1.0 * k, 0.28 * k, op)
    g.ellipse(X(1.15), Y(0.07), 0.32 * k, 0.07 * k, TIGER, STRIPE, 0.6, op)
    if pose == "eat":
        meat(g, X(1.45), Y(0.12), M * s)
        head(g, X(1.15), Y(0.33), 0.3 * k, f, "closed", op)
    elif pose == "sleep":
        head(g, X(1.12), Y(0.3), 0.3 * k, f, "closed", op)
        g.text(X(1.2), Y(0.95), "z z", max(8, int(0.5 * k)), "#6a6a8a", True, "middle")
    elif pose == "swat":
        g.line(X(0.75), Y(0.4), X(1.75), Y(0.85), STRIPE, max(2.2, 0.2 * k) + 0.6)
        g.line(X(0.75), Y(0.4), X(1.75), Y(0.85), TIGER, max(1.6, 0.2 * k))
        g.circle(X(1.8), Y(0.88), 0.12 * k, TIGER, STRIPE, 0.6, op)
        for i in range(3):
            g.path("M%.1f,%.1f q%.1f,%.1f %.1f,%.1f" % (X(1.95 + 0.12 * i), Y(1.15 - 0.15 * i), f * 0.2 * k, 0.15 * k, f * 0.1 * k, 0.4 * k), "none", INK, 0.8)
        head(g, X(0.95), Y(0.62), 0.3 * k, f, "wide", op)
    else:
        head(g, X(1.0), Y(0.62), 0.3 * k, f, eyes or ("wide" if pose == "look" else "open"), op)


def cub_ball(g, cx, gy, M, d=C_D_BALL, spin=True):
    r = d * M / 2.0
    cy = gy - r
    for a in (20, 110, 200, 290):
        ra = math.radians(a)
        g.line(cx + r * 0.8 * math.cos(ra), cy + r * 0.8 * math.sin(ra), cx + r * 1.25 * math.cos(ra), cy + r * 1.25 * math.sin(ra), STRIPE, 2.2)
        g.line(cx + r * 0.8 * math.cos(ra), cy + r * 0.8 * math.sin(ra), cx + r * 1.22 * math.cos(ra), cy + r * 1.22 * math.sin(ra), TIGER, 1.4)
    g.circle(cx, cy, r, TIGER, STRIPE, 0.9)
    for a in (-60, 0, 60, 120, 180, 240):
        ra = math.radians(a)
        g.line(cx + r * 0.35 * math.cos(ra), cy + r * 0.35 * math.sin(ra), cx + r * 0.95 * math.cos(ra), cy + r * 0.95 * math.sin(ra), STRIPE, 0.9)
    for a, hf in ((-35, 1), (150, -1)):
        ra = math.radians(a)
        head(g, cx + r * 0.95 * math.cos(ra), cy + r * 0.95 * math.sin(ra), 0.32 * r, hf, "closed")
    if spin:
        g.path("M%.1f,%.1f a%.1f,%.1f 0 0 1 %.1f,%.1f" % (cx - r - 3, cy - 2, r + 3, r + 3, r * 0.7, -r - 2), "none", INK, 0.8, arrow=True)


def meat(g, x, y, M):
    g.line(x + 0.15 * M, y, x + 0.42 * M, y - 0.06 * M, "#f4efe6", max(1.6, 0.08 * M))
    g.circle(x + 0.45 * M, y - 0.06 * M, max(1.2, 0.06 * M), "#f4efe6", INK, 0.4)
    g.ellipse(x, y, 0.26 * M, 0.15 * M, MEAT, INK, 0.7)


def winch(g, x, gy, M):
    g.rect(x - 0.12 * M, gy - 1.6 * M, 0.24 * M, 1.6 * M, COL["wood"], INK, 0.7)
    g.circle(x, gy - 1.6 * M, 0.45 * M, "none", INK, 1.1)
    for a in range(0, 180, 45):
        ra = math.radians(a)
        g.line(x - 0.45 * M * math.cos(ra), gy - 1.6 * M - 0.45 * M * math.sin(ra), x + 0.45 * M * math.cos(ra), gy - 1.6 * M + 0.45 * M * math.sin(ra), INK, 0.7)


def note(g, x, y, s, size=9, fill=None, bold=False, anchor="start"):
    g.text(x, y, s, size, fill or "#5a3d22", bold, anchor)


def frame(g, x, y, title, M=None):
    g.rect(x, y, SW, SH, COL["sky"], "#9a8f80", 1)
    g.text(x + 6, y + 13, title, 10, COL["note"])
    if M:
        I.ruler(g, x + SW - 10 - 5 * M, y + SH - 4, M, 5)


def section(g, x, y, M=10.0, rope=False):
    # a cut across the lane: hill top (4.4 m) and bank on the left, the lane, the rail, the pit on the right
    gy = y + 116
    x0 = x + 4
    top_x1 = x0 + 2.4 * M
    foot = top_x1 + (L.HILL_R - FOOT) * M
    rail = foot + (FOOT - RAIL) * M
    ty = gy - L.HILL_Y * M
    g.poly([(x0, gy), (x0, ty), (top_x1, ty), (foot, gy)], COL["grass"], "#6f9a5a", 1)
    g.rect(foot, gy, rail - foot, 5, COL["sand"], INK, 0.6)
    I.board_ground(g, rail, x + SW - 4, gy, M)
    g.rect(x0, gy, foot - x0, 5, "#a9c993", INK, 0.6)
    I.rail(g, rail - 2.5, rail + 2.5, gy, M, 1.2)
    way = foot + (FOOT - WAY) * M
    g.line(way, gy + 6, way, gy + 11, COL["red"], 1.2)
    if rope:
        g.path("M%.1f,%.1f L%.1f,%.1f L%.1f,%.1f L%.1f,%.1f" % (top_x1 - 0.8 * M, ty - 1, top_x1, ty - 1, foot, gy - 1, rail - 2, gy - 1),
               "none", ROPE, 1.2, "4 2")
        winch(g, top_x1 - 0.8 * M, ty, M)
        g.rect(rail - 4, gy - 0.9 * M, 2.4, 0.9 * M, COL["wood"], INK, 0.5)
    return {"gy": gy, "ty": ty, "x0": x0, "top": top_x1, "foot": foot, "rail": rail, "way": way, "M": M}


def bank_at(c, frac):
    # a point on the bank's slope, frac 0 at the top edge, 1 at the foot
    return c["top"] + frac * (c["foot"] - c["top"]), c["ty"] + frac * (c["gy"] - c["ty"])


def plan(g, x, y, title, Mt=6.2):
    # the lane seen from above, unrolled: the hill above, the lane, the rail and the pit below; the way runs left to right
    frame(g, x, y, title)
    x0 = x + 10

    def SX(s):
        return x0 + s * Mt

    def YR(r):
        return y + 20 + (L.HILL_R - r) * Mt

    g.rect(x0 - 6, YR(L.HILL_R), (LANE + 4) * Mt, (L.HILL_R - FOOT) * Mt, COL["grass"], "none", 0)
    g.rect(x0 - 6, YR(FOOT), (LANE + 4) * Mt, (FOOT - RAIL) * Mt, COL["sand"], "none", 0)
    g.line(x0 - 6, YR(FOOT), SX(LANE) + 4, YR(FOOT), "#6f9a5a", 1.0)
    g.line(x0 - 6, YR(RAIL), SX(LANE) - 2, YR(RAIL), COL["iron"], 2.0)
    for i in range(int((LANE + 4) / 5)):
        g.rect(x0 - 6 + i * 5 * Mt, YR(RAIL) + 2, 5 * Mt, 5 * Mt, COL["cream"] if i % 2 else COL["wood"], "none", 0, 0, 0.5)
    g.line(SX(0), YR(WAY), SX(LANE) + 2, YR(WAY), COL["red"], 1.3, "5 3", arrow=True)
    note(g, SX(LANE) + 4, YR(RAIL) + 4, "문", 9, INK, True)
    note(g, x0 - 4, YR(L.HILL_R) + 9, "언덕 4.4 m", 8, "#3f6a2e")
    note(g, x0 - 4, YR(RAIL) + 30, "체스판 구덩이", 8, COL["note"])
    return SX, YR, Mt


def tiger_top(g, cx, cy, Mt, deg, s=1.0, sleep=False):
    g.rot(deg, cx, cy)
    k = Mt * s
    g.path("M%.1f,%.1f q%.1f,%.1f %.1f,%.1f" % (cx - 1.4 * k, cy, -0.5 * k, 0.1 * k, -0.9 * k, 0.5 * k), "none", STRIPE, max(1.6, 0.18 * k))
    g.ellipse(cx, cy, 1.4 * k, 0.45 * k, TIGER, STRIPE, 0.8)
    for i in range(5):
        sx = cx - 0.9 * k + i * 0.42 * k
        g.line(sx, cy - 0.42 * k, sx + 0.1 * k, cy + 0.42 * k, STRIPE, max(0.8, 0.12 * k))
    g.circle(cx + 1.55 * k, cy, 0.36 * k, TIGER, STRIPE, 0.8)
    g.circle(cx + 1.45 * k, cy - 0.33 * k, 0.12 * k, TIGER, STRIPE, 0.5)
    g.circle(cx + 1.45 * k, cy + 0.33 * k, 0.12 * k, TIGER, STRIPE, 0.5)
    g.end()


def a_plan(g, x, y):
    SX, YR, Mt = plan(g, x, y, "위에서: 먹이 줄 여섯")
    for s in LINE_S:
        g.line(SX(s), YR(L.HILL_R - 0.6), SX(s), YR(RAIL + 0.4), ROPE, 1.0, "3 2")
        g.circle(SX(s), YR(L.HILL_R - 0.6), 2.2, "none", INK, 0.8)
    st = [("crouch", 40.0), ("down", 33.6), ("eat", A_PIN), ("up", 34.6), ("top", 39.8), ("crouch", 40.0)]
    for (kind, r), s in zip(st, LINE_S):
        if kind == "eat":
            tiger_top(g, SX(s) + 3, YR(r), Mt, 0)
            meat(g, SX(s) + 15, YR(r) + 2, Mt * 1.3)
        elif kind == "down":
            tiger_top(g, SX(s), YR(r), Mt, 90)
            meat(g, SX(s), YR(RAIL + 0.9), Mt * 1.3)
        elif kind == "up":
            tiger_top(g, SX(s), YR(r), Mt, -90)
            meat(g, SX(s), YR(37.6), Mt * 1.3)
        else:
            tiger_top(g, SX(s), YR(r), Mt, 90, 0.95)
            if kind == "crouch":
                meat(g, SX(s), YR(38.4), Mt * 1.3)
    for s, team in ((2.5, "w"), (LINE_S[1] - 3.2, "b"), (17.5, "w"), (24.0, "b")):
        I.tpawn(g, SX(s), YR(WAY), team, 3.6)
    note(g, SX(LINE_S[1]) - 3.2 * Mt, YR(RAIL) + 12, "멈춰 보낸다", 8, COL["red"], True, "middle")
    note(g, SX(LINE_S[2]) - 2, YR(RAIL) + 12, "먹는 동안 난간 곁 허들", 8, "#5a3d22")


def a_side1(g, x, y):
    M = 10.0
    frame(g, x, y, "고기가 홈을 따라 내려가면 1초 뒤 뛰어나온다", M)
    c = section(g, x, y, M, rope=True)
    tiger(g, c["top"] - 1.1 * M, c["ty"], M, 1, "crouch", 0.85)
    px, py = bank_at(c, 0.55)
    meat(g, px, py - 2, M)
    g.line(px + 6, py - 8, px + 16, py + 3, INK, 0.9, arrow=True)
    I.pawn(g, c["way"], c["gy"], I.ps(M))
    note(g, c["x0"] + 2, c["ty"] - 22, "엉덩이 씰룩 = 곧 뛴다", 9, COL["red"], True)


def a_side2(g, x, y):
    M = 10.0
    frame(g, x, y, "받히면 약 %.1f초 · 먹고 나면 다시 언덕으로" % KNOCK, M)
    c = section(g, x, y, M, rope=True)
    tiger(g, c["rail"] - 1.25 * M, c["gy"], M, 1, "run", 0.85)
    meat(g, c["rail"] + 0.2 * M, c["gy"] - 3, M)
    I.pawn(g, c["way"] - 1.6 * M, c["gy"], I.ps(M), "b", fallen=True)
    note(g, c["way"] - 2.4 * M, c["gy"] - 14, "쿵", 9, COL["red"], True)
    note(g, c["rail"] + 10, c["gy"] - 26, "다음 고기를 쫓아", 8)
    note(g, c["rail"] + 10, c["gy"] - 16, "다시 언덕으로(두 번째)", 8)
    g.path("M%.1f,%.1f Q%.1f,%.1f %.1f,%.1f" % (c["rail"] + 8, c["gy"] - 36, c["foot"], c["ty"] - 30, c["top"] - 4, c["ty"] - 8), "none", INK, 0.9, "3 2", arrow=True)


def b_plan(g, x, y):
    SX, YR, Mt = plan(g, x, y, "위에서: 자는 호랑이 셋이 길을 나눠 본다")
    states = ("look", "twitch", "sleep")
    fills = {"look": "#e7a39a", "twitch": "#f1d98a", "sleep": "#cfe3c0"}
    for s, st in zip(B_S, states):
        g.rect(SX(s - B_REACH), YR(FOOT), 2 * B_REACH * Mt, (FOOT - RAIL) * Mt, fills[st], "none", 0, 0, 0.55)
        tiger_top(g, SX(s) - 4, YR(FOOT + 1.0), Mt, 90 if st != "sleep" else 60, 0.95)
    note(g, SX(B_S[0]), YR(RAIL) - 3, "눈 뜸 — 멈춤", 8, COL["red"], anchor="middle")
    note(g, SX(B_S[1]), YR(RAIL) - 3, "귀 쫑긋", 8, "#8a6a10", anchor="middle")
    note(g, SX(B_S[2]), YR(RAIL) - 3, "잠 — 달린다", 8, "#2f6f4e", anchor="middle")
    for s, team in ((2.0, "w"), (6.5, "b"), (9.4, "w"), (15.0, "b"), (25.0, "w"), (29.0, "b")):
        I.tpawn(g, SX(s), YR(WAY), team, 3.6)


def along(g, x, y, M):
    # the lane seen from the pit side: the hill's bank behind, the lane's floor in front; the way runs left to right
    gy = y + 116
    g.rect(x + 4, y + 52, SW - 8, gy - 14 - (y + 52), COL["grass"], "none", 0)
    g.line(x + 4, y + 52, x + SW - 4, y + 52, "#6f9a5a", 1.2)
    g.rect(x + 4, gy - 14, SW - 8, 14, COL["sand"], "none", 0, 0, 0.8)
    g.line(x + 4, gy, x + SW - 4, gy, INK, 0.8)
    g.line(x + 14, gy - 4, x + SW - 18, gy - 4, COL["red"], 1.1, "5 3", arrow=True)
    return gy


def zone(g, x0, x1, gy, fill):
    g.rect(x0, gy - 14, x1 - x0, 14, fill, "none", 0, 0, 0.7)


def b_side1(g, x, y):
    M = 9.0
    frame(g, x, y, "귀가 쫑긋하면 1초 뒤 눈을 뜬다 — 멈춘다", M)
    gy = along(g, x, y, M)
    zone(g, x + 6, x + 120, gy, "#f1d98a")
    zone(g, x + 120, x + SW - 6, gy, "#cfe3c0")
    tiger(g, x + 62, gy - 12, M, 1, "lie", 0.9, eyes="closed")
    for i in (0, 1):
        g.path("M%.1f,%.1f q2,-4 0,-8" % (x + 66 + 4 * i, gy - 30 - 2 * i), "none", COL["red"], 1.1)
    tiger(g, x + 185, gy - 12, M, 1, "sleep", 0.9)
    I.pawn(g, x + 30, gy, I.ps(M))
    I.pawn(g, x + 100, gy, I.ps(M), "b")
    I.pawn(g, x + 150, gy, I.ps(M))
    g.line(x + 156, gy - 9, x + 168, gy - 9, INK, 0.9, arrow=True)
    note(g, x + 10, y + 34, "귀 쫑긋 = 곧 눈을 뜬다", 9, COL["red"], True)
    note(g, x + 132, y + 34, "자는 쪽은 달린다", 8, "#2f6f4e")


def b_side2(g, x, y):
    M = 9.0
    frame(g, x, y, "눈 뜬 동안 움직이면 앞발로 툭 — 약 %.1f초" % B_SWAT, M)
    gy = along(g, x, y, M)
    zone(g, x + 6, x + SW - 6, gy, "#e7a39a")
    tiger(g, x + 48, gy - 12, M, 1, "swat", 0.9)
    I.pawn(g, x + 92, gy - 4, I.ps(M), "b", fallen=True)
    for i in range(3):
        g.line(x + 78 - 4 * i, gy - 18 + 5 * i, x + 70 - 4 * i, gy - 20 + 5 * i, INK, 0.8)
    I.pawn(g, x + 150, gy, I.ps(M))
    I.pawn(g, x + 172, gy, I.ps(M), "b")
    g.line(x + 166, gy - 9, x + 157, gy - 9, INK, 1.0, arrow=True)
    note(g, x + 86, y + 34, "얼어 있는 상대를 밀면 그가 맞는다", 8)
    note(g, x + 86, y + 45, "(미는 쪽도 움직였으니 위험)", 8)


def c_plan(g, x, y):
    SX, YR, Mt = plan(g, x, y, "위에서: 홈 여섯과 구경하는 어미")
    for s in LINE_S:
        g.line(SX(s), YR(L.HILL_R - 0.6), SX(s), YR(FOOT), "#7f6a4a", 1.0, "3 2")
    for i, s in enumerate(LINE_S):
        if i % 3 == 0:
            g.circle(SX(s), YR(33.8), C_D_BALL / 2 * Mt, TIGER, STRIPE, 0.8)
        elif i % 3 == 1:
            tiger_top(g, SX(s), YR(34.0), Mt, -90, 0.38)
            tiger_top(g, SX(s), YR(36.5), Mt, -90, 0.38)
        else:
            g.circle(SX(s), YR(L.HILL_R - 1.2), C_D_BALL / 2 * Mt, TIGER, STRIPE, 0.8)
    tiger_top(g, SX(14.0), YR(L.HILL_R - 2.4), Mt, 0, 0.9, True)
    note(g, SX(14.0), YR(L.HILL_R) + 8, "어미", 8, INK, True, "middle")
    for s, team in ((3.0, "w"), (13.0, "b"), (20.5, "w")):
        I.tpawn(g, SX(s), YR(WAY), team, 3.6)


def c_side1(g, x, y):
    M = 10.0
    frame(g, x, y, "둘이 엉겨 굴러 내려온다(%.1f m) — 비킨다" % C_D_BALL, M)
    c = section(g, x, y, M)
    tiger(g, c["x0"] + 1.0 * M, c["ty"], M, 1, "lie", 0.75)
    px, py = bank_at(c, 0.6)
    cub_ball(g, px + 2, py + 3, M)
    I.pawn(g, c["way"] + 0.4 * M, c["gy"], I.ps(M))
    note(g, c["rail"] + 6, c["gy"] - 30, "받히면 약 %.1f초" % C_KNOCK, 8, COL["red"])


def c_side2(g, x, y):
    M = 10.0
    frame(g, x, y, "흩어져 하나씩 뛰어 오른다(%.1f m) — 뛰어넘는다" % C_D_CUB, M)
    c = section(g, x, y, M)
    tiger(g, c["way"] - 0.3 * M, c["gy"], M, -1, "run", 0.36)
    tiger(g, c["rail"] - 0.6 * M, c["gy"], M, -1, "run", 0.36)
    I.pawn(g, c["way"] - 0.3 * M, c["gy"] - 13, I.ps(M))
    g.path("M%.1f,%.1f q%.1f,%.1f %.1f,0" % (c["way"] - 1.6 * M, c["gy"] - 3, 1.3 * M, -16, 2.6 * M), "none", INK, 0.8, "3 2", arrow=True)
    note(g, c["rail"] + 6, c["gy"] - 30, "걸리면 약 %.1f초" % C_TRIP, 8, COL["red"])


SCENES = {"가": (a_plan, a_side1, a_side2), "나": (b_plan, b_side1, b_side2), "다": (c_plan, c_side1, c_side2)}


def nums(c):
    key = c["key"]
    r = R[key]
    move, wait, lost, read = row_for(key)
    tot = section_total(key)
    base = L.budget_total()
    hog = R["hog"]
    rows = [("호랑이", c["tigers"]), ("폰의 동작", c["act"]), ("예고", c["tell"]), ("실패하면", c["fail"]),
            ("길 32 m", "평균 %.1f초(기다림 %.1f · 넘어짐 %.1f) — 고슴도치 %.1f초(%.1f · %.1f)"
             % (r["time"], r["wait"], r["lost"], hog["time"], hog["wait"], hog["lost"])),
            ("구간 합", "보통 한 명 %.1f초(%+.1f) · 열두 명 %.0f초" % (tot, tot - base, tot * L.CROWD))]
    if key == "가":
        rows += [("부딪치는 자리", "폭 5 m 길에 열두 명이 뭉친 채 든다. 달려오는 호랑이 앞으로 밀면 받힌다 — 미는 사람도 그 줄 위에 선다. 먹는 호랑이가 난간 곁 1 m를 막아 길이 4 m로 준다"),
                 ("구제 때", "줄이 멈추고 호랑이들이 언덕 위에서 큰 고기를 먹는다. 평지라 덧붙이는 것 없음"),
                 ("좋은 점", "\"고기가 지나가면 호랑이가 온다\"가 한눈에 읽힌다. 고슴도치와 같은 피하기라 ② 먼지 읽기와 다르고, 예산이 거의 그대로다. 공통 시계라 온라인 0바이트"),
                 ("걸리는 점", "호랑이가 언덕에서 길로 되올라가며 두 번 가로지른다 — 올라갈 때의 예고(일어서기)가 짧다. 큰 몸이 빠르게 지나가니 래그돌이 얼마나 날아가는지 회색 상자에서 본다")]
    elif key == "나":
        rows += [("부딪치는 자리", "열두 명이 눈 앞에서 한꺼번에 얼어 선다. 얼어 있는 상대를 밀면 그가 움직인 셈이라 맞는다 — 미는 사람도 움직였으니 같이 맞을 수 있다. 가장 '우당탕'"),
                 ("구제 때", "셋이 깊이 잠들어 코를 곤다(눈을 안 뜬다). 평지라 덧붙이는 것 없음"),
                 ("좋은 점", "'무궁화 꽃이 피었습니다'처럼 누구나 아는 놀이. 동작이 새로 하나 는다(멈추기). 호랑이 셋이면 되어 모델이 가볍다"),
                 ("걸리는 점", "초상화 회랑(2-6)의 '빛 속에서 멈추기'와 같은 동작. 첫 비트가 멈춤이라 출발이 느리게 느껴질 수 있다. '움직였다'를 PC마다 판정해야 한다")]
    else:
        rows += [("부딪치는 자리", "고슴도치 때와 같다: 홈 앞으로 밀면 공에 받힌다. 미는 사람도 같은 홈 앞"),
                 ("구제 때", "새끼들이 어미 곁에 둥글게 붙어 잠든다. 덧붙이는 것 없음"),
                 ("좋은 점", "고슴도치 설계를 거의 그대로 옮긴다(크기 두 가지 — 비키기와 뛰어넘기). 귀엽고 웃기다"),
                 ("걸리는 점", "'호랑이'라기보다 새끼 고양이 — 큰 호랑이의 위압감이 없다. 새끼 열둘에 어미까지 모델 둘")]
    return rows


def compare(g, x, y):
    heads = ("후보", "호랑이", "폰의 동작", "길 32 m 평균", "구간 합(보통 한 명)", "열두 명")
    xs = (x, x + 230, x + 420, x + 560, x + 720, x + 900)
    g.text(x, y, "견주기 — ① 한 줄만 바꾸고 나머지 비트는 설계서 v0.1 그대로", 15, INK, True)
    y += 26
    for hx, h in zip(xs, heads):
        g.text(hx, y, h, 12, COL["note"], True)
    y += 8
    g.line(x, y, x + 1000, y, "#9a8f80", 1)
    hog = R["hog"]
    base = L.budget_total()
    rows = [("고슴도치 (설계서 v0.1)", "—", "피하기 · 뛰어넘기", "%.1f초" % hog["time"], "%.1f초" % base, "%.0f초" % (base * L.CROWD))]
    for c in CANDS:
        t = section_total(c["key"])
        rows.append(("%s %s%s" % (c["key"], c["name"], " (권장)" if c["rec"] else ""), c["tigers"], c["act"],
                     "%.1f초" % R[c["key"]]["time"], "%.1f초 (%+.1f)" % (t, t - base), "%.0f초" % (t * L.CROWD)))
    for r in rows:
        y += 20
        for hx, v in zip(xs, r):
            g.text(hx, y, v, 12, INK, "권장" in r[0])
    y += 26
    g.lines(x, y, "생각했다가 올리지 않은 것: 장대에 매단 고기를 덮치는 호랑이 — 종이 울리면 언덕에서 길로 날아와 착지하는 자리를 피한다. 바로 다음 ② 코끼리의 '먼지 칸 피하기'와 같은 동작이라 뺐다. "
            "어미가 길을 따라 서성이는 호랑이 — 길 폭 5 m에 몸 폭 0.9 m라 비켜서기만 하면 되어 장치가 되지 않는다.", 150, 11, "#4a4036")
    return y + 40


def sheet(path):
    W, TOP = 1600, 92
    band = 300
    H = TOP + 3 * (band + 14) + 200
    g = I.Svg(W, H)
    g.text(30, 40, "1-7 왕실 동물원 ① 고슴도치 자리에 호랑이 — 장치 후보 셋", 24, INK, True)
    g.text(30, 64, "사용자 12-20 \"고슴도치 빼고 호랑이로 해서 기획 해\" · 서쪽 언덕 밑 길(길이 32 m, 폭 5 m, 왼쪽 언덕 4.4 m, 오른쪽 구덩이 난간) · 숫자는 고정 씨앗으로 400번 걸어 본 것 · 사람이 달려 본 적 없음 · 장면은 설계를 그린 것",
           12, COL["note"])
    for i, c in enumerate(CANDS):
        y0 = TOP + 8 + i * (band + 14)
        g.rect(20, y0 - 8, W - 40, band, "#fffaf0" if c["rec"] else "#ffffff", "#c9a23f" if c["rec"] else "#9a8f80", 2 if c["rec"] else 1, 8)
        g.text(36, y0 + 18, "%s  %s%s" % (c["key"], c["name"], "  (권장)" if c["rec"] else ""), 17, INK, True)
        for k, sc in enumerate(SCENES[c["key"]]):
            sc(g, 36 + k * (SW + 10), y0 + 34)
        nx = 36 + 3 * (SW + 10) + 14
        yy = y0 + 46
        for lab, val in nums(c):
            g.text(nx, yy, lab, 11, "#8a3a12" if lab == "걸리는 점" else "#2f6f4e", True)
            yy = g.lines(nx + 96, yy, val, 62, 11) + 3
        assert yy < y0 + band - 4, (c["key"], yy - y0)
    yb = TOP + 3 * (band + 14) + 16
    g.h = H = int(compare(g, 30, yb))
    g.save(path)
    return W, H


if __name__ == "__main__":
    write_numbers()
    w_, h_ = sheet(OUT_SVG)
    print("drawn %s (%d x %d)" % (OUT_SVG, w_, h_))
    if "--png" in sys.argv[1:]:
        L.to_png(OUT_SVG, w_, h_)
