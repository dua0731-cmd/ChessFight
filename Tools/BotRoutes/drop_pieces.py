"""Pieces that go where the course no longer is: python drop_pieces.py <lib folder> <out folder>

The banquet hall's way in moved on 12-24 (R1176): the passage behind the screens and the counter's ramp are gone, and a pawn
comes down a stair instead. The pieces recorded on the old way would send a bot into a wall. Here they are taken out, the
others are numbered anew, and whoever went on into one of them no longer does. The bots walk the new way with their live ways
and join the pieces on the counter. New records of the hall make this unnecessary: then take the course out of GONE.
"""
import argparse, glob, os
from twin_routes import read, write

# course: is this place (the hips, m from the section's origin) on floor that is gone?
GONE = {"mid_2-4": lambda x, y, z: z < 13.8 and y < 2.5}
GROUND = 0


def drop(f, gone):
    keep = [c for c in f.clips if not any(r[3] == GROUND and gone(*(v / 100 for v in r[:3])) for r in c.rows)]
    number = {c.i: i for i, c in enumerate(keep)}
    for i, c in enumerate(keep):
        c.i = i
        c.next = [(number[s], w) for s, w in c.next if s in number]
    f.clips = keep


def main():
    a = argparse.ArgumentParser()
    a.add_argument("lib")
    a.add_argument("out")
    a = a.parse_args()
    os.makedirs(a.out, exist_ok=True)
    for path in sorted(glob.glob(os.path.join(a.lib, "*.bytes"))):
        key = os.path.basename(path)[:-6]
        if key not in GONE:
            continue
        f = read(open(path, "rb").read())
        old = len(f.clips)
        drop(f, GONE[key])
        data = write(f)
        first = min(c.rows[0][2] for c in f.clips) / 100
        ends = sum(1 for c in f.clips if not c.next and not c.goal)
        print(f"== {key}: {old} pieces, {len(f.clips)} left; the first begins at z {first:.1f}; {ends} end without a next one")
        open(os.path.join(a.out, key + ".bytes"), "wb").write(data)


if __name__ == "__main__":
    main()
