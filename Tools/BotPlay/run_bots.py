"""Run bot self-play matches with the headless player, several copies at once (AI bot test, stage 0).

Usage:
  python run_bots.py --exe C:/cf-gfx/botplay/build/ChessFightBots.exe --out C:/cf-gfx/botplay/runs/<name>
                     [--instances 4] [--matches 2] [--seed 1000] [--team-size 6] [--tag text] [--extra "-botMiniGameSeconds 60"]

Instance i plays --matches matches from seed (seed + i * 1000), into <out>/i<i>/, with its own player log. When all
are done it prints the throughput: matches, simulated race seconds per real second, matches an hour, and the peak
memory (Windows: sampled with tasklist every 5 s). The players run at below-normal priority unless --priority normal,
so the PC stays usable. Standard library only.
"""
import argparse
import json
import os
import shlex
import subprocess
import sys
import time

BELOW = getattr(subprocess, 'BELOW_NORMAL_PRIORITY_CLASS', 0)


def memory_mb(exe):
    """Working set of each running copy of exe, in MB (Windows tasklist; empty elsewhere)."""
    try:
        out = subprocess.run(['tasklist', '/FI', f'IMAGENAME eq {os.path.basename(exe)}', '/FO', 'CSV', '/NH'],
                             capture_output=True, text=True, timeout=20).stdout
    except (OSError, subprocess.SubprocessError):
        return []
    sizes = []
    for line in out.splitlines():
        cells = [c.strip('"') for c in line.split('","')]
        if len(cells) >= 5:
            digits = ''.join(ch for ch in cells[4] if ch.isdigit())
            if digits:
                sizes.append(int(digits) / 1024.0)
    return sizes


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--exe', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--instances', type=int, default=1)
    ap.add_argument('--matches', type=int, default=1)
    ap.add_argument('--seed', type=int, default=1000)
    ap.add_argument('--team-size', type=int, default=6)
    ap.add_argument('--tag', default='')
    ap.add_argument('--extra', default='')
    ap.add_argument('--mode', default='pawnrush', choices=('pawnrush', 'sword'),
                    help='-botMatch: pawnrush (PawnRushBotRunner) or sword (SwordBotRunner, called by sword_run.py)')
    ap.add_argument('--graphics', action='store_true',
                    help='leave out -nographics: the player keeps a real graphics device (headless-vs-rendered check)')
    ap.add_argument('--priority', choices=('below', 'normal'), default='below')
    a = ap.parse_args()

    os.makedirs(a.out, exist_ok=True)
    procs = []
    began = time.time()
    for i in range(a.instances):
        folder = os.path.join(a.out, f'i{i}')
        os.makedirs(folder, exist_ok=True)
        args = [a.exe, '-batchmode'] + ([] if a.graphics else ['-nographics']) + [
            '-logFile', os.path.join(folder, 'player.log'),
            '-botMatch', a.mode, '-botMatches', str(a.matches), '-botSeed', str(a.seed + i * 1000),
            '-botOut', folder, '-botTag', a.tag or f'x{a.instances}']
        extra = shlex.split(a.extra)
        # -botTeamSize in --extra wins: the game reads the first one, so the default goes only when extra has none
        # (sk-mr41/42 ran 6 a side because the default came first)
        if '-botTeamSize' not in extra:
            args += ['-botTeamSize', str(a.team_size)]
        args += extra
        flags = BELOW if a.priority == 'below' else 0
        procs.append((i, subprocess.Popen(args, creationflags=flags), time.time()))
    codes = {}
    peak_each = peak_total = 0.0
    next_sample = 0.0
    while len(codes) < len(procs):
        for i, p, t0 in procs:
            if i not in codes and p.poll() is not None:
                codes[i] = p.returncode
                print(f'instance {i}: exit {codes[i]} after {time.time() - t0:.0f} s', flush=True)
        if time.time() >= next_sample:
            sizes = memory_mb(a.exe)
            if sizes:
                peak_each = max(peak_each, max(sizes))
                peak_total = max(peak_total, sum(sizes))
            next_sample = time.time() + 5
        time.sleep(1)
    wall = time.time() - began

    total_matches = 0
    race = 0.0
    speeds = []
    reasons = {}
    for i in range(a.instances):
        path = os.path.join(a.out, f'i{i}', 'matches.jsonl')
        if not os.path.exists(path):
            continue
        for line in open(path, encoding='utf-8'):
            m = json.loads(line)
            total_matches += 1
            reasons[m.get('reason')] = reasons.get(m.get('reason'), 0) + 1
            if m.get('clock') is not None:
                race += m['clock']
            if m.get('sim_per_wall'):
                speeds.append(m['sim_per_wall'])
    summary = {
        'instances': a.instances, 'matches': total_matches, 'reasons': reasons, 'wall_s': round(wall, 1),
        'race_s_total': round(race, 1), 'race_per_wall': round(race / wall, 2) if wall else None,
        'per_instance_speed': [round(s, 2) for s in speeds],
        'matches_per_hour': round(total_matches / wall * 3600, 1) if wall else None,
        'exit_codes': codes,
        'peak_mem_mb_each': round(peak_each), 'peak_mem_mb_total': round(peak_total),
        'priority': a.priority, 'graphics': a.graphics,
    }
    with open(os.path.join(a.out, 'throughput.json'), 'w', encoding='utf-8') as f:
        json.dump(summary, f, indent=1)
    print(json.dumps(summary, indent=1))
    return 0 if all(c == 0 for c in codes.values()) else 1


if __name__ == '__main__':
    sys.exit(main())
