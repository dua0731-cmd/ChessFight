"""Build a room from a spec and render it.

  blender -b --factory-startup --python build_room.py -- --spec specs/banquet.json --out <dir> [--name v1]
      [--clay 1] [--res 1600x680] [--samples 256] [--set hall.bays=4 --set seed=3 ...] [--save 1] [--post 1]
"""
import sys, os, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import pg_room as RM
import pg_render as R

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
opt = {'spec': 'specs/banquet.json', 'out': r'C:\cf-art\gen\proc\out', 'name': 'room', 'clay': '0', 'res': '1600x680',
       'samples': '192', 'save': '0', 'post': '1'}
sets = []
i = 0
while i < len(argv):
    k = argv[i].lstrip('-')
    if k == 'set':
        sets.append(argv[i + 1])
    else:
        opt[k] = argv[i + 1]
    i += 2
here = os.path.dirname(os.path.abspath(__file__))
path = opt['spec'] if os.path.isabs(opt['spec']) else os.path.join(here, opt['spec'])
spec = json.load(open(path, encoding='utf-8'))
for s in sets:                                  # --set a.b.c=value  (value read as JSON when it can be)
    key, val = s.split('=', 1)
    try:
        val = json.loads(val)
    except Exception:
        pass
    d = spec
    ks = key.split('.')
    for k in ks[:-1]:
        d = d[int(k)] if isinstance(d, list) else d.setdefault(k, {})
    if isinstance(d, list):
        d[int(ks[-1])] = val
    else:
        d[ks[-1]] = val
t0 = time.time()
info = RM.build(spec, clay=opt['clay'] == '1')
print('ROOM built in %.1fs: %s' % (time.time() - t0, json.dumps(info)))
w, h = [int(v) for v in opt['res'].split('x')]
R.cycles(w, h, samples=int(opt['samples']), exposure=spec['light'].get('exposure', 0.0), bounces=spec['light'].get('bounces', 6))
os.makedirs(opt['out'], exist_ok=True)
raw = os.path.join(opt['out'], opt['name'] + '.png')
t1 = time.time()
R.render(raw)
print('ROOM rendered in %.1fs' % (time.time() - t1))
final = raw
g = spec.get('grade', {})
if opt['post'] == '1' and opt['clay'] != '1':
    final = R.post(raw, os.path.join(opt['out'], opt['name'] + '_post.png'), bloom=g.get('bloom', 0.22), threshold=g.get('threshold', 0.82),
                   sigma=g.get('sigma', 14.0) * w / 1600.0, saturation=g.get('saturation', 1.0), contrast=g.get('contrast', 1.0),
                   gamma=g.get('gamma', 1.0), brightness=g.get('brightness', 0.0))
print('STATS ' + R.fmt(R.stats(final)))
json.dump(spec, open(os.path.join(opt['out'], opt['name'] + '.json'), 'w', encoding='utf-8'), indent=1)
if opt['save'] == '1':
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(opt['out'], opt['name'] + '.blend'))
print('ROOM ok ' + final)
