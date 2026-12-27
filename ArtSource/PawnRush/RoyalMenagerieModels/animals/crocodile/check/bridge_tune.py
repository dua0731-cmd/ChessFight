"""12-23 (the user: "악어 구간이 너무 쉽고"): bridge_sim's crocodiles against the crossings it never had - a sprint (3.6 m/s, what
players do), and people who see the red ring and dodge. Several rules side by side, each case in its own process.
    python check/bridge_tune.py            the table (about a minute)
People: run 2.5 m/s, sprint 3.6 m/s, stop (runs, stops once for 1 .. 2.5 s), dodge (runs or sprints; REACT s after a ring on
them turns red three in four stop short of it, run on past it or jump, as is nearest), watch (the same, every one of them)."""
import sys, random, math
from concurrent.futures import ProcessPoolExecutor
import bridge_sim as S

NOW = dict(GRIP=True, LEAD=True, STILL_NEAR=.3, REACH_ONLY=True, SNAP=True, AMB_LATE=.05, SHIFT=.4, REAR_LATE=1, VARY=.02, BOB=.1)

class Dodger(S.Pawn):
    """Stops, runs on or jumps REACT s after the ring that is on it stands still and red."""
    def __init__(s, start, off, v, stops, rnd, looks=.75):
        super().__init__(start, off, v, stops)
        s.rnd, s.looks, s.seen, s.act, s.shift = rnd, looks, {}, None, 0.0
        s.air = (0, 0)
    def look(s, now, crocs):
        if not s.live: return
        for c in crocs:
            if c.does not in ("Lock", "Bite"): 
                s.seen.pop(c.k, None); continue
            red = c.lock_t + (S.P["FOLLOW_T"] if S.P["FOLLOW_M"] else 0.0)
            if now < red or c.k in s.seen and s.seen[c.k] is None: continue
            if c.k not in s.seen:
                s.seen[c.k] = now + max(.15, s.rnd.gauss(REACT, .06)) if s.rnd.random() < s.looks else None
                continue
            if now < s.seen[c.k]: continue
            s.seen[c.k] = None
            left = c.lock_t + S.SNAP_LOCK + S.LUNGE_T - now
            at = s.pos[1] + s.va * left; gap = (c.ring[1] - s.pos[1]) * (1 if s.v > 0 else -1)
            if abs(at - c.ring[1]) > .6 and abs(s.va) > .5 or abs(c.ring[0] - s.pos[0]) > .7: continue
            r = s.rnd.random()
            if r < .3: s.air = (now + .1, now + .55)                       # a jump: over the jaws from 0.1 s on
            elif gap > .45 + .1 * s.v: s.act = ("stop", now, c.lock_t + S.SNAP_LOCK + S.LUNGE_T + .25)
            else: s.act = ("on", now, now + 1.0)
    def update(s, now):
        if s.live and s.act:
            what, a, b = s.act
            if now > b: s.act = None
            else:
                k = min(1.0, (now - a) / .15)
                s.start += S.DT * k if what == "stop" else -S.DT * k * max(0.0, 3.6 / s.v - 1.0)
        super().update(now)
    def bitten(s, now):
        if s.air[0] <= now <= s.air[1]: s.jumped = getattr(s, "jumped", 0) + 1; return
        super().bitten(now)

REACT = .28
# (every case from the same start: the processes are used again, and a rule's numbers must not stay for the next one)
P0 = dict(S.P); G0 = {k: v for k, v in vars(S).items() if k.isupper() and isinstance(v, (int, float))}; END0 = S.path_end

def case(args):
    name, opts, who, n, trials = args
    S.P.clear(); S.P.update(P0); S.path_end = END0
    for k, v in G0.items(): setattr(S, k, v)
    S.P.update(NOW); S.P.update({k: v for k, v in opts.items() if k in S.P})
    S.SNAP_HIT_R, S.REACH_NEAR, S.REACH_FAR = S.P["GRIP_R"], S.P["NEAR"], S.P["FAR"]
    for k, v in opts.items():
        if k in G0: setattr(S, k, v)
    end_c, end_m = opts.get("END_C"), opts.get("END_M")
    base_end = END0
    if end_c: S.path_end = lambda miss: end_m or base_end(True) if miss else end_c
    if not hasattr(S.Croc, "_rear"):
        S.Croc._rear = S.Croc.rear
        def rear(s, now, along): s.lock_t = now; s._rear(now, along)
        S.Croc.rear = rear
    hunts = locks = bites = free = tot = seen1 = 0
    for tr in range(trials):
        S.BOARD.clear(); rnd = random.Random(tr); t0 = random.Random(1000 + tr).uniform(0, 13)
        crocs = [S.Croc(k, "amb") for k in range(4)]; pawns = []
        for i in range(n):
            v = 3.6 if who == "sprint" or who in ("dodge", "watch") and rnd.random() < .5 else 2.5
            st = [(rnd.uniform(2, 17), rnd.uniform(1, 2.5))] if who == "stop" else []
            a = (t0 + i * .6 + rnd.uniform(0, .3), rnd.uniform(-1.1, 1.1), v, st)
            pawns.append(Dodger(*a, random.Random(tr * 97 + i), 1.0 if who == "watch" else .75) if who in ("dodge", "watch") else S.Pawn(*a))
        now, end = 0.0, t0 + n * .6 + 22 / 2.5 + 6
        while now < end and any(p.live for p in pawns):
            for p in pawns: p.update(now)
            if who in ("dodge", "watch"):
                for p in pawns: p.look(now, crocs)
            for c in crocs: c.step(now, crocs, pawns)
            now += S.DT
        hunts += sum(c.snaps for c in crocs); locks += sum(c.locks for c in crocs)
        bites += sum(p.t_bitten is not None for p in pawns); tot += n
    return name, who, n, hunts / tot, locks / tot, bites / tot

def table(rules, trials=(120, 30), whos=("run", "sprint", "stop", "dodge", "watch")):
    jobs = [(r, o, w, n, trials[0] if n == 1 else trials[1]) for r, o in rules.items() for n in (1, 6) for w in whos]
    got = {}
    with ProcessPoolExecutor(5) as ex:
        for name, who, n, h, l, b in ex.map(case, jobs): got[name, who, n] = (h, l, b)
    for n in (1, 6):
        print("%d crossing: hunts / rears / bitten, each" % n)
        for r in rules: print("  %-34s" % r + "  ".join("%s %.2f/%.2f/%.2f" % ((w,) + got[r, w, n]) for w in whos), flush=True)

if __name__ == "__main__":
    # the rules one by one, from 12-22's to the game's of 12-23 (RoyalMenagerieTimes: ReachNear, CrocFollowT, CrocAimShift,
    # CrocWatch, CrocAimMax, CrocAimNear, CrocAimLate, SnapLock)
    OLD = dict(END_C=3.8, END_M=3.6)
    E = dict(NEAR=.65, FAR=1.6, SNAP=False)
    F = dict(E, FOLLOW_T=.22, FOLLOW_M=.7, SHIFT=.7)
    W = dict(F, WATCH_BACK=8.0, AMB_MAX=5.0, AMB_NEAR=.3, AMB_LATE=.3)
    table({"12-22": OLD, "bites where they are": E, "+ its spot follows .22 s": F, "+ sees 8 m, swims out sooner": W,
           "12-23 (red .54 s before the bite)": dict(W, SNAP_LOCK=.42, FOLLOW_T=.1)})
