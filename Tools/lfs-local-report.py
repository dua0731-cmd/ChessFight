"""What this PC's LFS store (.git/lfs/objects) holds, and what of it can be fetched again: read only.
kept: in a tree now checked out (main, the worktrees). again: not in one, but pushed (on a remote branch's history).
here: only in local branches or stashes, never pushed. loose: in no commit at all.
Usage: python -I Tools/lfs-local-report.py [out-file for the 'again' oids]"""
import os, re, subprocess, sys
def git(*a, inp=None): return subprocess.run(['git', *a], input=inp, stdout=subprocess.PIPE, check=True).stdout
common = git('rev-parse', '--git-common-dir').decode().strip()
store = {}
for d, _, fs in os.walk(os.path.join(common, 'lfs', 'objects')):
    for f in fs:
        if re.fullmatch('[0-9a-f]{64}', f): store[f] = os.path.getsize(os.path.join(d, f))
def pointers(ids):
    """The LFS oids of the small blobs among these object ids."""
    ids = list(dict.fromkeys(ids))
    small = [l.split()[0] for l in git('cat-file', '--batch-check=%(objectname) %(objecttype) %(objectsize)', inp='\n'.join(ids).encode() + b'\n').decode().splitlines()
             if ' blob ' in l and 100 < int(l.split()[2]) < 200]
    out = git('cat-file', '--batch', inp='\n'.join(small).encode() + b'\n')
    return set(x.decode() for x in re.findall(rb'oid sha256:([0-9a-f]{64})\nsize', out))
def reach(*revs): return pointers(l.split(' ')[0] for l in git('rev-list', '--objects', *revs).decode('utf-8', 'replace').splitlines())
trees = [l.split()[1] for l in git('worktree', 'list', '--porcelain').decode().splitlines() if l.startswith('HEAD ')]
now = pointers(l.split()[2] for t in trees for l in git('ls-tree', '-r', t).decode('utf-8', 'replace').splitlines())
pushed = reach('--remotes=origin')
stash = [l for l in git('stash', 'list', '--format=%H').decode().split()]
mine = reach('--branches', 'HEAD', *stash, '--not', '--remotes=origin') | reach(*trees, '--not', '--remotes=origin')
def say(name, s): print(f'{name}: {len(s)} files, {sum(store[o] for o in s) / 2**30:.2f} GB')
all_ = set(store)
kept = all_ & now; again = (all_ & pushed) - kept; here = (all_ & mine) - kept - again; loose = all_ - kept - again - here
for n, s in (('all', all_), ('kept', kept), ('again', again), ('here', here), ('loose', loose)): say(n, s)
print('checked out but missing here:', len(now - all_))
if len(sys.argv) > 1:
    with open(sys.argv[1], 'w', newline='\n') as f: f.write('\n'.join(sorted(again)) + '\n')
    with open(sys.argv[1] + '.loose', 'w', newline='\n') as f: f.write('\n'.join(sorted(loose)) + '\n')
