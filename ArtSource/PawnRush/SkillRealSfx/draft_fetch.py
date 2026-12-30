# Takes of the 무엄하다 drafts (user 12-28: "게임 사운드쪽으로 ... 무엄하다는 지금 너무 무거워 ... 시안 보여줘") into raw/<kind>_<n>.mp3. python -I draft_fetch.py <this folder> <status json> [more]
import sys, json, urllib.request
from concurrent.futures import ThreadPoolExecutor
S = sys.argv[1]
KIND = [('swing whiff', 'ds_whiff'), ('Rubber band wobbling', 'ds_wobble'), ('Small balloon deflating', 'ds_sag'), ('plucked wooden bass', 'ds_dum'),   # the shared ones: a miss,
        ('Cork popping', 'ds_cork'), ('Squeaky rubber duck', 'ds_duck'), ('silicone button', 'ds_ppok'), ('Chess piece set down', 'ds_tok'), ('boxing glove', 'ds_glove'), ('Toy wooden mallet', 'ds_mallet'),   # shrinking, a press, a hit
        ('Plush toy', 'df_plush'), ('Rubber character tumbling', 'df_bounce'), ('Hollow wooden toy', 'df_wood'),   # a piece falling down
        ('Water balloon', 'dw_balloon'), ('toy glass bottle', 'dw_glass'), ('water skill burst', 'dw_burst'), ('slipping on a wet', 'dw_slip'), ('getting tired', 'dw_tired'), ('shallow puddle', 'dw_step'),   # the bishop's flask (first: the words below would take some of these)
        ('one haughty', 'dq_hah'), ('exaggerated gasp', 'dq_gasp'), ('royal trumpet', 'dq_horn'), ('air puff', 'dq_puff'), ('wind-up', 'dq_balloon'), ('skill burst', 'dq_burst'), ('skill charge', 'dq_charge'), ('shrinking small', 'dq_shrink'),
        # the rook's in the same manner ("게임스킬 4번 좋다 이런식으로 룩 다음 사운드")
        ('growing big', 'dr_grow'), ('ready stamp', 'dr_ready'), ('scooping someone', 'dr_lift'), ('throw skill', 'dr_throw'), ('bowls into', 'dr_crash'), ('power-down', 'dr_shrink'), ('footstep', 'dr_step'), ('slipping free', 'dr_letgo'),
        ('build skill start', 'dr_start'), ('block snapping', 'dr_brick'), ('build complete', 'dr_done'), ('trap skill', 'dr_trap'), ('fizzle', 'dr_fail'), ('wall breaking', 'dr_crumble'),
        # the knight's, springy like the picked shout and strong arms
        ('super jump', 'dk_jump'), ('pancake', 'dk_splat'), ('back into shape', 'dk_unflat'), ('hind kick', 'dk_kick'), ('horse snort', 'dk_snort'), ('hoof scraping', 'dk_scrape'), ('kick missing', 'dk_miss'), ('Toy ring', 'dk_ring'), ('diving down', 'dk_dive'), ('seeing stars', 'dk_dizzy'),
        # its jump and stomp once more, each draft the whole skill
        ('excited short whinny', 'dj_neigh'), ('stretching upward', 'dj_boing'), ('Rubber toy squashed', 'dj_squash'), ('Game leap', 'dj_leap'), ('ground slam', 'dj_slam')]
g, u = {}, {}
for f in sys.argv[2:]:
    j = json.load(open(f, encoding='utf-8'))
    for x in j['generations']: g[x['id']] = x['prompt']
    for x in j['generation_links']: u[x['generation_id']] = x['download_url']
n, jobs, pr = {}, [], {}   # (a kind's takes must all be in one call, or their numbers start over)
for i, p in g.items():
    k = next(k for w, k in KIND if w in p); n[k] = n.get(k, 0) + 1; pr[k] = p; jobs.append((k, n[k], u.get(i)))
def get(j):
    if not j[2]: return f'{j[0]}_{j[1]} no url'
    open(f'{S}/raw/{j[0]}_{j[1]}.mp3', 'wb').write(urllib.request.urlopen(j[2], timeout=30).read())
with ThreadPoolExecutor(8) as ex: print(len(jobs), [r for r in ex.map(get, jobs) if r])
p = json.load(open(S + '/prompts.json')); p.setdefault('game_drafts', p.pop('insolent_drafts', {})).update(pr); json.dump(p, open(S + '/prompts.json', 'w'), indent=1)
