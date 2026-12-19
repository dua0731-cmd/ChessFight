"""The water garden's boat lanes for a round seed, and whether a pawn can get from each lane's boats to the next lane's
(AI bot pilot finding, 2026-12-05). Standard library only.

2026-12-12: follows main's R1025 lane roll (neighbouring lanes always run opposite ways; one draw picks lane 0's way,
then a speed and an offset a lane). The 12-05 game rolled a way for every lane, so the same seed gives other lanes for
lanes 1-3 than the 12-05 notes quote, and the finding that led to R1025 (two neighbours the same way at the same speed
never meet) cannot happen any more: --scan should print 0 % for "never crosses".

  python boat_lanes_check.py 5000 7002          lanes and hop windows of those round seeds (garden in slot 0)
  python boat_lanes_check.py --scan 10000 600   how many of 600 round seeds from 10000 have a lane pair that never meets

It replicates RoyalWaterGardenRules.RollBoatLanes (Core/RoyalWaterGarden.cs: mulberry32 on SeededSchedule.Hash). Check
it against a main build's own lanes before trusting a figure: the boat_lanes text of a race_start log line.
A hop from lane i to lane i+1 is counted possible at a moment when the two boats' centres are within `tol` metres
along x (taking the take-off boat's carry during the 0.69 s flight into account), both in sight:
  tol 5.1  the smart bot's safe hop: take off up to 2.3 m from the deck's middle, land within 1.8 m of the other
           deck's middle, up to 1.44 m/s sideways
  tol 7.1  corner to corner: take off and land 0.3 m from the deck ends, a full sprint (3.6 m/s) for the 0.69 s flight
(On the 12-05 game two lanes moving the same way at the same speed kept the same gap for ever; since R1025 the next
lane's boat comes alongside every 24 / (va + vb) = 4-6 s.)

  python boat_lanes_check.py --chain 4004 2000  also the whole crossing: quay -> four boats -> gate yard

--chain follows every boat a pawn could be on, second by second, from arriving on the quay: it rides a boat only
while it is out of the tunnels (a pawn at the deck's back end goes under the eave at |x| 17.6), lands only on a boat
whose middle is within 15.5 of the centre, takes off from the quay within 8.6 and lands in the gate yard within 12.5
(the smart bot's own limits, SmartBot.TryHop), and may hop back a lane to wait. It prints the share of arrival
moments (one a second over the 48 s the boats take to repeat) from which the yard can be reached within 60 s, and
the median time it takes. Hop windows alone miss lanes that meet only while one of the boats is in a tunnel.
"""
import sys

M = 0xFFFFFFFF
SPEEDS = [2.0, 2.5, 3.0]
LOOP, SPACING, FLIGHT, SIGHT = 48.0, 24.0, .69, 15.5


def hash2(a, b):
    a &= M
    b &= M
    x = (a * 0x9E3779B1 + b * 0x85EBCA77 + 0x27D4EB2F) & M
    x ^= x >> 16
    x = (x * 0x7FEB352D) & M
    x ^= x >> 15
    x = (x * 0x846CA68B) & M
    x ^= x >> 16
    return x


class Mulberry:
    def __init__(self, seed):
        self.state = seed & M

    def next_uint(self):
        self.state = (self.state + 0x6D2B79F5) & M
        t = self.state
        t = ((t ^ (t >> 15)) * (t | 1)) & M
        t ^= (t + ((t ^ (t >> 7)) * (t | 61)) & M) & M
        return (t ^ (t >> 14)) & M

    def next_double(self):
        return self.next_uint() / 4294967296.0

    def range(self, lo, hi):
        return lo + (hi - lo) * self.next_double()

    def next(self, n):
        return 0 if n <= 1 else int(self.next_double() * n)


def signed(x):
    return x - (1 << 32) if x >= 1 << 31 else x


def lanes_for_round(round_seed, slot=0):
    section_seed = signed(hash2(round_seed, slot + 1))      # PawnRushSections.SectionSeed
    rng = Mulberry(hash2(section_seed, 6))                  # BoatSalt
    lanes = []
    first = 1 if (rng.next_uint() & 1) == 0 else -1         # R1025: lane 0's way, then turn about lane by lane
    for i in range(4):
        way = first if i % 2 == 0 else -first
        speed = SPEEDS[rng.next(3)]
        offset = rng.range(0.0, SPACING)
        lanes.append([way, speed, offset])
    return lanes


def boat_x(lane, boat, t):
    u = (lane[2] + boat * SPACING + lane[0] * lane[1] * t) % LOOP
    return u - LOOP / 2


def window_share(a, b, tol, seconds=300.0, step=.1):
    ok = n = 0
    t = 0.0
    while t < seconds:
        n += 1
        good = False
        for i in range(2):
            xa = boat_x(a, i, t)
            if abs(xa) > SIGHT:
                continue
            for j in range(2):
                xb = boat_x(b, j, t + FLIGHT)
                if abs(xb) <= SIGHT and abs(xa + a[0] * a[1] * FLIGHT - xb) <= tol:
                    good = True
        ok += good
        t += step
    return ok / n


def describe(seed):
    lanes = lanes_for_round(seed)
    text = ' '.join(f"{'E' if l[0] > 0 else 'W'}{l[1]:.1f}@{l[2]:.2f}" for l in lanes)
    safe = [window_share(lanes[i], lanes[i + 1], 5.1) for i in range(3)]
    corner = [window_share(lanes[i], lanes[i + 1], 7.1) for i in range(3)]
    return lanes, text, safe, corner


MODES = {'safe': (2.3, 1.8, 1.44), 'corner': (2.7, 2.7, 2.46)}   # take-off from the middle, landing, sideways m/s
EAVE, LAND_SIGHT, LAND_LIMIT, QUAY_HALF, YARD_HALF, DWELL = 17.6, 15.5, 16.5, 8.6, 12.5, .6


def reach(base, v_from, lo, hi, eave, u, want_lo, want_hi):
    """Some take-off spot base+rel (rel in lo..hi, under no eave) and sideways speed within u land in want_lo..want_hi."""
    if eave is not None:
        lo, hi = max(lo, -eave - base), min(hi, eave - base)
    if lo > hi:
        return False
    a = base + lo + (v_from - u) * FLIGHT
    b = base + hi + (v_from + u) * FLIGHT
    return a <= want_hi and b >= want_lo


def first_yard(lanes, start, mode='safe', horizon=60.0, dt=.1):
    """Seconds from arriving on the quay at `start` to the earliest landing in the gate yard, or None."""
    r, half, u = MODES[mode]
    fl = int(round(FLIGHT / dt))
    dwell = int(round(DWELL / dt))
    since = [[None, None] for _ in range(4)]
    arrivals = {}
    for k in range(int(horizon / dt)):
        t = start + k * dt
        for lane, boat in arrivals.pop(k, ()):
            if lane == 4:
                return t - start
            if since[lane][boat] is None:
                since[lane][boat] = k
        for lane in range(4):
            for boat in range(2):
                if since[lane][boat] is not None and lanes[lane][0] * boat_x(lanes[lane], boat, t) > EAVE + r:
                    since[lane][boat] = None
        land = []
        for boat in range(2):
            xc = boat_x(lanes[0], boat, t + FLIGHT)
            if abs(xc) <= LAND_SIGHT and reach(0.0, 0.0, -QUAY_HALF, QUAY_HALF, None, u,
                                               max(xc - half, -LAND_LIMIT), min(xc + half, LAND_LIMIT)):
                land.append((0, boat))
        for lane in range(4):
            v = lanes[lane][0] * lanes[lane][1]
            for boat in range(2):
                k0 = since[lane][boat]
                if k0 is None or k - k0 < dwell:
                    continue
                base = boat_x(lanes[lane], boat, t)
                if lane == 3 and reach(base, v, -r, r, EAVE, u, -YARD_HALF, YARD_HALF):
                    land.append((4, 0))
                for to in (lane + 1, lane - 1):
                    if not 0 <= to < 4:
                        continue
                    for other in range(2):
                        xc = boat_x(lanes[to], other, t + FLIGHT)
                        if abs(xc) <= LAND_SIGHT and reach(base, v, -r, r, EAVE, u,
                                                           max(xc - half, -LAND_LIMIT), min(xc + half, LAND_LIMIT)):
                            land.append((to, other))
        if land:
            arrivals.setdefault(k + fl, []).extend(land)
    return None


def chain_stats(lanes, mode='safe', starts=48, step=1.0):
    times = [first_yard(lanes, i * step, mode) for i in range(starts)]
    ok = sorted(x for x in times if x is not None)
    return len(ok) / len(times), (ok[len(ok) // 2] if ok else None)


def main():
    chain = '--chain' in sys.argv
    if chain:
        sys.argv.remove('--chain')
    if len(sys.argv) >= 2 and sys.argv[1] == '--scan':
        start, count = int(sys.argv[2]), int(sys.argv[3])
        never_safe = never_corner = no_way = 0
        for s in range(start, start + count):
            lanes, _, safe, corner = describe(s)
            never_safe += min(safe) == 0
            never_corner += min(corner) == 0
            if chain:
                no_way += chain_stats(lanes, 'safe', starts=12, step=4.0)[0] == 0
        print(f'{count} round seeds from {start}: a lane pair the safe hop never crosses {100 * never_safe / count:.1f}%, '
              f'never even corner to corner {100 * never_corner / count:.1f}%'
              + (f', no whole crossing for the safe hop {100 * no_way / count:.1f}%' if chain else ''))
        return
    for s in (int(x) for x in sys.argv[1:]):
        lanes, text, safe, corner = describe(s)
        line = (f'{s}: {text} | safe hop windows ' + ' '.join(f'{i}>{i + 1} {100 * v:.0f}%' for i, v in enumerate(safe))
                + ' | corner ' + ' '.join(f'{i}>{i + 1} {100 * v:.0f}%' for i, v in enumerate(corner)))
        if chain:
            for mode in ('safe', 'corner'):
                share, mid = chain_stats(lanes, mode)
                line += f' | whole crossing ({mode}) {100 * share:.0f}%' + (f', median {mid:.0f}s' if mid is not None else '')
        print(line)


if __name__ == '__main__':
    main()
