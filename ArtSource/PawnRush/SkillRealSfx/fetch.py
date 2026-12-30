import json,sys,re,glob,os,urllib.request
from concurrent.futures import ThreadPoolExecutor
KIND=[('horse whinny','kn_ready'),('spring launches','kn_jump'),('diving down','kn_dive'),('stomp squash','kn_stomp'),('suction cup tugged','kn_flatpress'),('popping back into','kn_unflat'),('horseshoe','kn_fork'),('shackle','kn_shackle'),('landing from a jump','kn_land'),('hoof scraping','kn_scrape'),('snorting','kn_snort'),('hooves kick','kn_kick_hit'),('Powerful kick','kn_kick_miss'),('lasso','bp_throw'),('snaps tight','bp_hook'),('under heavy tension','bp_strain'),('strong tug','bp_reel'),('band released','bp_release'),('breaking under','bp_snap'),('boot slipping','bp_slip'),('inflating','rk_grow'),('Massive stone block','rk_ready'),('giant heavy footstep','rk_step'),('Cork','bp_flask_throw'),('Glass bottle','bp_splash'),('shallow puddle','bp_step'),('statue yanked','rk_lift'),('hurled','rk_throw'),('Bowling','rk_crash'),('letting its air','rk_shrink'),('mortar','rk_build_start'),('One stone brick','rk_brick'),('stone door','rk_trap'),('Last heavy stone','rk_done'),('bricks tipping','rk_fail'),('wall collapsing','rk_crumble'),('bellows','qn_breath'),('Giant air cannon','qn_shout'),('Rubber ball bouncing','qn_pop'),('membrane','qn_windup'),('Deep punchy air','qn_blast'),('mallet','qn_hit'),('belly-flopping','cc_flop'),('ruler','cc_dizzy'),('squeezed down','cc_tiny'),('leather cushion','cc_tired'),('Worn-out','feel_aw'),('letting go together','rk_letgo'),('Pillow','feel_miss'),('chess piece set down','feel_press')]
# Second round (thin, too high or too short takes of the first): numbered on after the first takes, a prompt may serve two kinds.
MORE=[('Rubber plunger',['kn_unflat']),('Heavy boot stomping',['kn_stomp']),('Big ball of dough',['cc_flop']),('thick balloon',['cc_tiny']),('bulb horn',['feel_aw']),('cloth cape',['feel_miss','kn_kick_miss']),('Trowel slapping',['rk_build_start']),('Big drum hit',['qn_blast'])]
s=json.load(open('sessions.json')); urls={}
for f in glob.glob(sys.argv[1]+'/tool-results/toolu_*.txt'):
    t=open(f,encoding='utf-8').read()
    if 'mO8iSDEEuR66FKigRhfC' not in t: continue
    for g in json.loads(t).get('generation_links',[]): urls[g['generation_id']]=(g['download_url'],g['fallback_download_url'])
jobs=[]; pr={}
more={}
for p,v in s.items():
    m=[ks for w,ks in MORE if w in p]
    if m:
        for n in m[0]:
            more[n]=p
            for i,(ss,g) in enumerate(v,5): jobs.append((n+'_%d.mp3'%i,urls.get(g)))
        continue
    k=[n for w,n in KIND if w in p]; assert len(k)==1,(p,k)
    pr[k[0]]=p
    for i,(ss,g) in enumerate(v,1): jobs.append((k[0]+'_%d.mp3'%i,urls.get(g)))
os.makedirs('raw',exist_ok=True)
def get(j):
    n,u=j
    if u is None: return n+' NO URL'
    for x in u:
        try:
            d=urllib.request.urlopen(x,timeout=30).read(); open('raw/'+n,'wb').write(d); return None
        except Exception as e: err=str(e)
    return n+' '+err
with ThreadPoolExecutor(12) as ex: bad=[r for r in ex.map(get,jobs) if r]
json.dump(dict(first=pr,second=more),open('prompts.json','w'),indent=1)
print(len(jobs),'bad',bad,'missing kinds',[n for _,n in KIND if n not in pr])
