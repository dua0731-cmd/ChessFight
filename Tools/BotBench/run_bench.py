"""Bench runs of the match bots, many at once (R1156). See README.md.

  python run_bench.py --player work=D:/x/ChessFight.exe --player main=D:/y/ChessFight.exe --out D:/bench/a
                      [--maps live|draft|all|<key>,<key>] [--seeds 3] [--seed0 5000] [--jobs 3] [--seconds 300] [--frame 60]
                      [--extra "-botHostBenchTrace"]          one course a run, simulated time, no window
  python run_bench.py ... --match                              whole matches instead of one course
  python run_bench.py ... --real --match --seconds 180         real time in a window, one at a time: the frames
  python run_bench.py ... --maps early_1-1 --film              simulated time in a window, one at a time: film/f_00001.jpg ...
                                                               in the run's folder (FilmFromPictures or ffmpeg makes a video)

Every run gets a folder <out>/<tag>/<map>_<seed> with bench.json, player.log (and trace.bin.gz). A run that is there is
not made again. Only processes this script started are ever stopped.

On Linux (a cloud session without Unity) the same Windows player runs under Wine: apt install wine64, and
WINEPREFIX=<an empty folder> in the environment. No window there: neither --real nor --film.
"""
import argparse, os, shlex, subprocess, sys, time

LIVE = ["early_1-1", "early_1-2", "mid_2-1", "mid_2-4", "final_warroom", "late_3-1", "late_3-2", "late_3-3", "late_3-4", "final_audiencehall_e"]
DRAFT = ["early_1-3", "early_1-4", "early_1-5", "mid_2-2", "mid_2-5", "mid_2-6", "late_3-5"]


WINE = os.name != "nt"


def seen(path):                              # a path as the player sees it
    return "Z:" + path if WINE else path


def command(player, key, seed, out, a):
    c = ["wine", os.path.basename(player)] if WINE else [player]
    if a.film:
        c += ["-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720", "-botFilm", os.path.join(out, "film")]
    elif not a.real:
        c += ["-batchmode", "-nographics", "-botNoDraw"]
    else:
        c += ["-screen-fullscreen", "0", "-screen-width", str(a.width), "-screen-height", str(a.width * 9 // 16)]
    c += ["-botMatch", "pawnrush", "-botMatches", "1", "-botSeed", str(seed), "-botTeamSize", str(a.team), "-botBrain", "route",
          "-botHostBench", str(a.seconds), "-botMaxMatchSeconds", str(a.seconds + 600), "-botWayPartial", "-botRecord", "0", "-noPlayRecord",
          "-botOut", seen(out), "-logFile", seen(os.path.join(out, "player.log"))]
    if not a.small_clock:
        c += ["-botOnlineSize"]
    if key:
        c += ["-botPilot", key]
    c += ["-botRealtime", "-botOnlineClock"] if a.real else ["-botFrame", str(a.frame)]
    return c + shlex.split(a.extra)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--player", action="append", required=True, help="tag=path of ChessFight.exe")
    a.add_argument("--out", required=True)
    a.add_argument("--maps", default="live")
    a.add_argument("--seeds", type=int, default=3)
    a.add_argument("--seed0", type=int, default=5000)
    a.add_argument("--seed", type=int, action="append", help="these seeds")
    a.add_argument("--jobs", type=int, default=3)
    a.add_argument("--team", type=int, default=6)
    a.add_argument("--seconds", type=int, default=300)
    a.add_argument("--frame", type=int, default=60, help="game frames a simulated second: 17 is a PC with something else to do as well")
    a.add_argument("--match", action="store_true")
    a.add_argument("--real", action="store_true")
    a.add_argument("--film", action="store_true")
    a.add_argument("--width", type=int, default=1920)
    a.add_argument("--small-clock", action="store_true", help="the obstacles' clock from 0, as offline, not a Steam match's size")
    a.add_argument("--extra", default="")
    a = a.parse_args()
    if a.real or a.film:
        if WINE:
            sys.exit("--real and --film need a PC with a screen")
        a.jobs = 1
    env = dict(os.environ)
    if WINE:
        env.update(WINEDEBUG="-all", WINEDLLOVERRIDES="mscoree,mshtml=")
    keys = [None] if a.match else LIVE if a.maps == "live" else DRAFT if a.maps == "draft" else LIVE + DRAFT if a.maps == "all" else a.maps.split(",")
    seeds = a.seed or [a.seed0 + i for i in range(a.seeds)]
    todo = []
    for seed in seeds:                       # (a seed at a time, so that a stopped batch has every map)
        for key in keys:
            for p in a.player:
                tag, _, exe = p.partition("=")
                out = os.path.abspath(os.path.join(a.out, tag, f"{key or 'match'}_{seed}"))
                if os.path.exists(os.path.join(out, "bench.json")):
                    continue
                todo.append((tag, key, seed, out, os.path.abspath(exe)))
    print(f"{len(todo)} runs, {a.jobs} at a time", flush=True)
    running, done, t0 = [], 0, time.time()
    limit = a.seconds * 1.5 + 300 if a.real else max(3600, a.seconds * 4 + 300)
    flags = 0x00004000 if os.name == "nt" and not a.real else 0      # BELOW_NORMAL_PRIORITY_CLASS
    while todo or running:
        while todo and len(running) < a.jobs:
            tag, key, seed, out, exe = todo.pop(0)
            os.makedirs(out, exist_ok=True)
            p = subprocess.Popen(command(exe, key, seed, out, a), cwd=os.path.dirname(exe), creationflags=flags, env=env,
                                 stdout=subprocess.DEVNULL if WINE else None, stderr=subprocess.DEVNULL if WINE else None)
            running.append((p, tag, key, seed, out, time.time()))
            time.sleep(1.5)
        time.sleep(1)
        for r in running[:]:
            p, tag, key, seed, out, at = r
            if p.poll() is None and time.time() - at < limit:
                continue
            if p.poll() is None:
                p.kill()
            running.remove(r)
            done += 1
            ok = os.path.exists(os.path.join(out, "bench.json"))
            print(f"{time.time() - t0:6.0f} s  {done} done, {len(todo) + len(running)} left: {tag} {key or 'match'} {seed} "
                  f"{'ok' if ok else 'NO bench.json, exit ' + str(p.returncode)} ({time.time() - at:.0f} s)", flush=True)
    subprocess.run([sys.executable, os.path.join(os.path.dirname(os.path.abspath(__file__)), "sum_bench.py"), a.out])


if __name__ == "__main__":
    main()
