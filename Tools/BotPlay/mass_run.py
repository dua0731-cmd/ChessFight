"""The mass run (PLAN_1219.md W3): whole Pawn Rush matches in simulated time, batch after batch, until told to stop.

  python mass_run.py <tag> [--instances 6] [--matches 2] [--seed 20000] [--batches 999] [--hours 24] [--build build_way1]
                     [--people mixed] [--extra "..."]

Batch b goes to C:/cf-gfx/botplay/runs/<tag>_b<NN> (run_bots.py: --instances x --matches whole matches, seeds
seed + b*100 + i*1000 ...). Between batches it waits while another program has the PC (see sweep_all.busy) and stops
when C: has less than 8 GB free, when the file C:/cf-gfx/botplay/runs/<tag>.stop exists, or after --hours.
Read the result with scoreboard.py and gametest_report.py over C:/cf-gfx/botplay/runs/<tag>_b*.
"""
import argparse
import os
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from sweep_all import busy, RUNS, IDLE  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('tag')
    ap.add_argument('--instances', type=int, default=6)
    ap.add_argument('--matches', type=int, default=2)
    ap.add_argument('--seed', type=int, default=20000)
    ap.add_argument('--batches', type=int, default=999)
    ap.add_argument('--hours', type=float, default=24)
    ap.add_argument('--build', default='build_way1')
    ap.add_argument('--people', default='mixed')
    ap.add_argument('--extra', default='')  # (give it as --extra="-botFoo 1": a value that starts with - is taken for a flag)
    a = ap.parse_args()
    t = HERE.replace('\\', '/')
    flags = ('-botHuman start -botPeople %s -botPeopleFile %s/people_fit.txt -botGait -botGaitFile %s/gait_fit.txt '
             '-botEyes -botWay -botWayPrebuild -botWayBudgets -botFrame 60 -botMaxMatchSeconds 900 %s') % (a.people, t, t, a.extra)
    began = time.time()
    stop = '%s/%s.stop' % (RUNS, a.tag)
    for b in range(a.batches):
        if os.path.exists(stop) or time.time() - began > a.hours * 3600:
            break
        if shutil.disk_usage('C:/').free < 8e9:
            print('C: under 8 GB free: stopped', flush=True)
            break
        while busy():
            print('another program has the PC: waiting', flush=True)
            time.sleep(120)
        out = '%s/%s_b%02d' % (RUNS, a.tag, b)
        t0 = time.time()
        cmd = [sys.executable, os.path.join(HERE, 'run_bots.py'), '--exe', 'C:/cf-gfx/botplay/%s/ChessFightBots.exe' % a.build,
               '--out', out, '--instances', str(a.instances), '--matches', str(a.matches), '--seed', str(a.seed + b * 100),
               '--tag', a.tag, '--extra=' + flags]
        with open(out + '.log', 'w', encoding='utf-8') as log:
            code = subprocess.call(cmd, stdout=log, stderr=subprocess.STDOUT, creationflags=IDLE)
        print('batch %d: exit %s, %.0f s' % (b, code, time.time() - t0), flush=True)
    print('mass run %s done' % a.tag, flush=True)


if __name__ == '__main__':
    sys.exit(main())
