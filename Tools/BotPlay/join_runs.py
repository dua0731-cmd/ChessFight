"""Join run_bots.py runs into one run folder, so the report scripts read them as one batch.

Usage:
  python join_runs.py <out_dir> <run_dir> <run_dir> [...]

Each run's instance folders (i0, i1, ...) appear in <out_dir> as i0, i1, ... in the order given, as links (directory
junctions on Windows, symbolic links elsewhere): nothing is copied, and the runs stay where they are. A file
`joined.txt` in <out_dir> lists what each link points at. Standard library only.
"""
import glob
import os
import subprocess
import sys


def link(src, dst):
    if os.name == 'nt':
        r = subprocess.run(['cmd', '/c', 'mklink', '/J', os.path.normpath(dst), os.path.normpath(src)],
                           capture_output=True, text=True)
        if r.returncode != 0:
            raise SystemExit(f'mklink failed for {dst}: {r.stdout.strip()} {r.stderr.strip()}')
    else:
        os.symlink(os.path.abspath(src), dst, target_is_directory=True)


def main():
    if len(sys.argv) < 4:
        raise SystemExit(__doc__)
    out = sys.argv[1]
    if os.path.exists(out) and os.listdir(out):
        raise SystemExit(f'{out} exists and is not empty')
    os.makedirs(out, exist_ok=True)
    n = 0
    lines = []
    for run in sys.argv[2:]:
        inst = sorted(glob.glob(os.path.join(run, 'i*')), key=lambda p: int(os.path.basename(p)[1:]) if os.path.basename(p)[1:].isdigit() else 0)
        inst = [p for p in inst if os.path.isdir(p)]
        if not inst:
            raise SystemExit(f'no instance folders under {run}')
        for p in inst:
            dst = os.path.join(out, f'i{n}')
            link(p, dst)
            lines.append(f'i{n} -> {os.path.abspath(p)}')
            n += 1
    with open(os.path.join(out, 'joined.txt'), 'w', encoding='utf-8') as fh:
        fh.write('\n'.join(lines) + '\n')
    print(f'{out}: {n} instance folders from {len(sys.argv) - 2} runs')


if __name__ == '__main__':
    main()
