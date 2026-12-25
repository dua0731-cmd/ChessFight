# One long unattended run on the PC: draws what is missing, scores it, packs it. See README.md.
#   python draw_all.py <moss model folder> <clap model folder> <sounds.json> <takes folder> <result.zip> [any option of gen_moss.py]
# The zip appears under its name only when it is complete, so whoever waits for it can simply look whether it is there. What
# happened is in <takes folder>/log.txt. Safe to start again: takes that are there are not drawn again.
import glob, os, subprocess, sys, time, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    moss, clap, sounds, takes, result = sys.argv[1:6]
    os.makedirs(takes, exist_ok=True)

    def step(tool, *args):
        with open(os.path.join(takes, 'log.txt'), 'a', encoding='utf-8') as log:
            code = subprocess.call([sys.executable, os.path.join(HERE, tool), *args], stdout=log if tool != 'gen_moss.py' else subprocess.DEVNULL, stderr=log)
            print(time.strftime('%H:%M:%S ') + f'{tool} ended with {code}', file=log)
        return code

    if step('gen_moss.py', moss, sounds, takes, *sys.argv[6:]) not in (0, 5): sys.exit(1)       # 5: its time was up, what is there still counts
    if step('match_clap.py', clap, sounds, takes): sys.exit(2)
    files = sorted(glob.glob(os.path.join(takes, '*.flac'))) + [os.path.join(takes, n) for n in ('takes.jsonl', 'match.json', 'log.txt')]
    with zipfile.ZipFile(result + '.part', 'w') as z:
        for f in files: z.write(f, os.path.basename(f))
    os.replace(result + '.part', result)


if __name__ == '__main__': main()
