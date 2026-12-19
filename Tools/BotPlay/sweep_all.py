"""Sweep every Pawn Rush section: one section pilot a section, K at once, simulated time (PLAN_1219.md W0 / W1).

  python sweep_all.py <tag> [--keys id1,id2] [--parallel 6] [--instances 1] [--secs 420] [--seed 1000]
                      [--build build_way1] [--drafts] [--record] [--real] [--extra "-botFoo 1"]

Runs go to C:/cf-gfx/botplay/runs/<tag>_<section id>. Before each start it waits while another program has the PC (a
game this PC's owner plays, or the owner's bot build build_play1). One line a run when it ends; then
  python scoreboard.py C:/cf-gfx/botplay/runs/<tag>_*
prints the table. A draft section (never drawn) is skipped unless --drafts (the runner must be able to pin it).
"""
import argparse
import json
import os
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
RUNS = 'C:/cf-gfx/botplay/runs'
IDLE = 0x40
# The section's own id where it is not the prefab's name (the mini-game rooms are named for their game).
IDS = {
    'Early_MG_A_ParadeCourt': 'Early_A_Paint', 'Early_MG_C_MoatDrawbridge': 'Early_C_Drawbridge',
    'Early_MG_D_PortcullisCourt': 'Early_D_Capstan', 'Mid_MG_B_RepairWing': 'Mid_B_Planks',
    'Mid_MG_E_RoyalLibrary': 'Mid_E_Bells', 'Mid_MG_F_ClockworkBallroom': 'Mid_F_EnPassant',
    'Mid_MG_J_PalaceLaundry': 'Mid_J_KnightPads', 'Late_MG_G_RoyalProcession': 'Late_G_KingEscort',
    'Late_MG_H_KingsChessHall': 'Late_H_Checkmate', 'Late_MG_I_KingsBedchamber': 'Late_I_CheckBlock',
}


def course():
    """(slot, section id, prefab, draft) from the course table at the repository's HEAD."""
    text = subprocess.run(['git', '-C', REPO, 'show', 'HEAD:Assets/Resources/Loading/PawnRushCourse.txt'],
                          capture_output=True, check=True).stdout.decode('utf-8')
    rows = []
    for line in text.splitlines():
        if not line.strip() or line.startswith('#'):
            continue
        cols = line.split('\t')
        rows.append((int(cols[0]), IDS.get(cols[1], cols[1]), cols[1], len(cols) > 3 and cols[3].strip() == 'draft'))
    return rows


def busy():
    """Another program has the PC: the owner's game, or a bot build the owner plays (build_play1)."""
    # JY (12-19): the bot runs come first, so they no longer wait for other programs. Set BOTPLAY_WAIT_FOR_OTHERS=1
    # to wait again.
    if os.environ.get('BOTPLAY_WAIT_FOR_OTHERS') != '1':
        return False
    ps = ("$a = @(Get-Process -Name 'League of Legends' -ErrorAction SilentlyContinue).Count; "
          "$b = @(Get-Process ChessFightBots -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*build_play1*' }).Count; "
          "Write-Output ($a + $b)")
    out = subprocess.run(['powershell', '-NoProfile', '-Command', ps], capture_output=True, text=True).stdout.strip()
    try:
        return int(out) > 0
    except ValueError:
        return False


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('tag')
    ap.add_argument('--keys', default='')
    ap.add_argument('--parallel', type=int, default=6)
    ap.add_argument('--instances', type=int, default=1)
    ap.add_argument('--secs', type=int, default=420)
    ap.add_argument('--seed', type=int, default=1000)
    ap.add_argument('--build', default='build_way1')
    ap.add_argument('--drafts', action='store_true')
    ap.add_argument('--record', action='store_true')
    ap.add_argument('--real', action='store_true', help='real time at 60 fps instead of simulated time')
    ap.add_argument('--extra', default='')
    a = ap.parse_args()

    rows = course()
    if a.keys:
        want = [k.strip() for k in a.keys.split(',') if k.strip()]
        keys = [k for k in want]
    else:
        keys = [sid for slot, sid, prefab, draft in rows if a.drafts or not draft]
    flags = ('-botHuman start -botPeople practised -botPeopleFile {t}/people_fit.txt -botGait -botGaitFile {t}/gait_fit.txt '
             '-botEyes -botWay -botPilotReady -botWayBudgets').format(t=HERE.replace('\\', '/'))
    flags += ' -botRealtime -botFps 60' if a.real else ' -botFrame 60'
    if a.record:
        flags += ' -botRecord 20'
    exe = 'C:/cf-gfx/botplay/%s/ChessFightBots.exe' % a.build
    pending, running, done = list(keys), {}, []
    print('sweep %s: %d sections, %d at once, %s, build %s' % (a.tag, len(keys), a.parallel,
          'real time' if a.real else 'simulated time', a.build), flush=True)
    while pending or running:
        for k, (p, t0, out) in list(running.items()):
            if p.poll() is None:
                continue
            del running[k]
            info = {}
            try:
                info = json.load(open(os.path.join(out, 'throughput.json'), encoding='utf-8'))
            except (OSError, ValueError):
                pass
            line = '%-32s exit %s  %4.0f s wall  ends %s  speed %s' % (
                k, p.returncode, time.time() - t0, info.get('reasons'), info.get('per_instance_speed'))
            print(line, flush=True)
            done.append({'key': k, 'out': out, 'exit': p.returncode, 'wall': round(time.time() - t0), 'info': info})
        while pending and len(running) < a.parallel:
            if busy():
                print('another program has the PC: waiting', flush=True)
                time.sleep(60)
                break
            k = pending.pop(0)
            out = '%s/%s_%s' % (RUNS, a.tag, k)
            extra = '%s -botPilot %s -botPilotSeconds %d %s' % (flags, k, a.secs, a.extra)
            cmd = [sys.executable, os.path.join(HERE, 'run_bots.py'), '--exe', exe, '--out', out,
                   '--instances', str(a.instances), '--matches', '1', '--seed', str(a.seed), '--tag', a.tag, '--extra', extra]
            log = open(out + '.log', 'w', encoding='utf-8') if os.path.isdir(RUNS) else subprocess.DEVNULL
            running[k] = (subprocess.Popen(cmd, stdout=log, stderr=subprocess.STDOUT, creationflags=IDLE), time.time(), out)
        time.sleep(5)
    with open('%s/sweep_%s.json' % (RUNS, a.tag), 'w', encoding='utf-8') as f:
        json.dump(done, f, indent=1)
    print('sweep %s done: %d runs' % (a.tag, len(done)), flush=True)


if __name__ == '__main__':
    sys.exit(main())
