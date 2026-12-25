# One long unattended run on the PC: draws what is missing, scores it and packs it, one map after the other. See README.md.
#   python draw_all.py <moss model folder> <clap model folder> <sounds.json> <takes folder> <folder for the zips> <parts> [any option of gen_moss.py]
# <parts> is a map (rampart, wardrobe) or a set of sounds.json, or several with commas between them. Each part gets its own
# <part>.zip, and that name only appears when the zip is complete, so whoever waits for it can simply look whether it is there.
# What happened is in <takes folder>/log.txt. Safe to start again: takes that are there are not drawn again.
import glob, json, os, subprocess, sys, time, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    moss, clap, sounds, takes, zips, parts, *options = sys.argv[1:]
    with open(sounds, encoding='utf-8') as f: table = json.load(f)
    names_of = {p: table['sets'].get(p) or [s['name'] for s in table['sounds'] if s['map'] == p] for p in parts.split(',')}
    unknown = [p for p, names in names_of.items() if not names]
    if unknown: sys.exit('no such map or set: ' + ', '.join(unknown))
    os.makedirs(takes, exist_ok=True)

    def step(tool, *args):
        with open(os.path.join(takes, 'log.txt'), 'a', encoding='utf-8') as log:
            code = subprocess.call([sys.executable, os.path.join(HERE, tool), *args], stdout=log if tool != 'gen_moss.py' else subprocess.DEVNULL, stderr=log)
            print(time.strftime('%H:%M:%S ') + f'{tool} ended with {code}', file=log)
        return code

    for part, names in names_of.items():
        only = ('--only', ','.join(names))
        if step('gen_moss.py', moss, sounds, takes, *only, *options) not in (0, 5): sys.exit(1)     # 5: its time was up, what is there still counts
        if step('match_clap.py', clap, sounds, takes, *only): sys.exit(2)
        files = [f for n in names for f in sorted(glob.glob(os.path.join(takes, n + '_*.flac')))]
        files += [os.path.join(takes, n) for n in ('takes.jsonl', 'match.json', 'log.txt')]
        result = os.path.join(zips, part + '.zip')
        with zipfile.ZipFile(result + '.part', 'w') as z:
            for f in files: z.write(f, os.path.basename(f))
        os.replace(result + '.part', result)


if __name__ == '__main__': main()
