"""How fast bot self-play runs on this PC (AI bot test, stage 0): 1, 2, 4, 6, 8 headless players at once.

Usage: python speed_test.py --exe C:/cf-gfx/botplay/build/ChessFightBots.exe --out C:/cf-gfx/botplay/runs/speed
                            [--counts 1,2,4,6,8] [--race 300]

Each step runs N players, one match each, cut at --race simulated seconds, and reads run_bots.py's throughput.json.
Prints a table: N, per-player speed (simulated seconds per real second), all players together, what that means
in 10-minute matches an hour, and the peak memory.
"""
import argparse
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--exe', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--counts', default='1,2,4,6,8')
    ap.add_argument('--race', type=int, default=300)
    a = ap.parse_args()
    rows = []
    for n in [int(x) for x in a.counts.split(',')]:
        out = os.path.join(a.out, f'n{n}')
        subprocess.run([sys.executable, os.path.join(HERE, 'run_bots.py'), '--exe', a.exe, '--out', out,
                        '--instances', str(n), '--matches', '1', '--tag', f'speed_n{n}',
                        '--extra', f'-botMaxMatchSeconds {a.race}'], check=False)
        t = json.load(open(os.path.join(out, 'throughput.json'), encoding='utf-8'))
        speeds = t.get('per_instance_speed') or []
        each = sum(speeds) / len(speeds) if speeds else float('nan')
        together = each * len(speeds)
        rows.append((n, len(speeds), each, together, together * 3600 / 600, t.get('wall_s'),
                     t.get('peak_mem_mb_each'), t.get('peak_mem_mb_total')))
        print(f'N={n}: {len(speeds)} finished, {each:.2f}x each, {together:.2f}x together, wall {t.get("wall_s")} s, '
              f'memory {t.get("peak_mem_mb_each")} MB each / {t.get("peak_mem_mb_total")} MB in all', flush=True)
    lines = ['| players | finished | speed each | together | 10-min matches an hour | wall s | peak MB each | peak MB in all |',
             '|---|---|---|---|---|---|---|---|']
    for n, done, each, together, per_hour, wall, mem_each, mem_total in rows:
        lines.append(f'| {n} | {done} | {each:.2f}x | {together:.2f}x | {per_hour:.0f} | {wall} | {mem_each} | {mem_total} |')
    text = '\n'.join(lines) + '\n'
    open(os.path.join(a.out, 'speed.md'), 'w', encoding='utf-8').write(text)
    print(text)


if __name__ == '__main__':
    main()
