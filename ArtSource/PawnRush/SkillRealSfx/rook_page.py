# The rook's drafts, every moment to pick by number and the whole skill to hear on its film: rook_page.py <this folder> <Strongman frames> <WallBuild frames> <out.html>
import sys, os, io, json, base64, numpy as np
from PIL import Image
S, FA, FB, OUT_HTML = sys.argv[1:5]
src = open(S + '/bake.py', encoding='utf-8').read().split('\nMETA =')[0]; sys.argv = ['x', S, '.']; exec(src); exec(open(S + '/game_cut.py', encoding='utf-8').read())
def one(k, n, low=200, longest=.7, pitch=1): return [(k, n, low, longest, pitch, 0, 0)]
air = lambda pitch, gain: ('dq_burst', 4, 220, .6, pitch, gain, 0)      # the picked shout's burst, under the big hits
M = {  # moment: (name in Korean, clip of the game, options, the one lit first)
 'grow': ('몸이 커짐', 'RkGrow', [one('dr_grow', 2, 200, .34), one('dr_grow', 4, 200, .34), one('dq_charge', 4, 120, .37, .78), one('dq_balloon', 3, 120, .36, .9)], 2),
 'ready': ('쿵 하고 준비', 'RkReady', [one('dr_ready', n, 170) for n in (1, 2, 3)] + [one('dq_burst', 4, 200, .6, .8)], 3),
 'lift': ('들어 올림', 'RkLift', [one('dr_lift', n, 150, .5) for n in (1, 2, 3, 4)], 0),
 'throw': ('던짐', 'RkThrow', [one('dr_throw', 2), one('dr_throw', 4), [('dr_lift', 4, 150, .3, .85, 0, 0), ('dr_throw', 2, 300, .6, 1, -3, .03)]], 0),
 'crash': ('맞고 와장창', 'RkCrash', [[('dr_crash', n, 180, .5, 1, 0, 0), air(.85, -5)] for n in (1, 2, 3, 4)], 1),
 'start': ('짓기 시작', 'RkBuildStart', [one('dr_start', 4), one('dr_start', 3), one('dq_charge', 4, 120, .37, .85)], 0),
 'brick': ('벽돌 쌓임', 'RkBrick', [one('dr_brick', n, 150, .2) for n in (1, 2, 3, 4)], 3),
 'done': ('완성', 'RkDone', [one('dr_done', n, 170) for n in (1, 2, 4)] + [[('dr_brick', 4, 150, .2, .75, 0, 0), air(.9, -2)]], 3),
 'step': ('힘세진 동안 발걸음', 'RkStep', [one('dr_step', n, 150, .35) for n in (1, 3, 4)], 1),
 'letgo': ('잡은 적이 빠져나감', 'RkLetGo', [one('dr_letgo', n) for n in (1, 2, 4)], 2),
 'shrink': ('원래 크기로 돌아옴', 'RkShrink', [one('dr_shrink', 2), one('dr_shrink', 3), one('dq_shrink', 4, 120, .5, .75)], 2),
 'trap': ('성벽에 적을 가둠', 'RkTrap', [one('dr_trap', 3), one('dr_trap', 4), [('dr_brick', 4, 150, .2, .7, 0, 0), ('dr_brick', 4, 150, .2, .6, 0, .07), air(.8, -4)]], 2),
 'fail': ('짓기 실패', 'RkFail', [one('dr_fail', n) for n in (1, 2, 4)], 0),
 'crumble': ('성벽 무너짐', 'RkCrumble', [one('dr_crumble', 2, 170, 1.2), one('dr_crumble', 3, 170, 1.2)], 0)}
bricks = [(.60 + .1667 * i, 'brick', .38, .92 + .25 * i / 13) for i in range(14)]
# The queen's shout went to C 3 (the springy puff) after all: the same moments in that manner, one more number each.
def puff(n, pitch, gain=0, wait=0): return ('dq_puff', n, 120, .6, pitch, gain, wait)
SPRING = {'grow': 3, 'start': one('dq_balloon', 3, 120, .36, .8), 'ready': [puff(3, .8)], 'lift': [('dr_lift', 4, 150, .3, .9, 0, 0), ('dq_balloon', 3, 120, .3, 1.15, -4, .02)], 'throw': [puff(2, 1.12)],
          'crash': [('dr_crash', 2, 180, .5, 1, -1, 0), puff(3, .88, -2)], 'done': [('dr_brick', 4, 150, .2, .75, -1, 0), puff(4, .95)], 'trap': [('dr_brick', 4, 150, .2, .7, -1, 0), puff(1, .8, 0, .05)], 'letgo': [puff(2, 1.5)], 'shrink': 2}
STYLE = [{k: v[3] for k, v in M.items()}, {}]
for k, v in M.items():
    o = SPRING.get(k, v[3])
    if not isinstance(o, int): v[2].append(o); o = len(v[2]) - 1
    STYLE[1][k] = o
SC = [('힘세지기', FA, 4.3, [(.47, 'grow', .64, 1), (.77, 'ready', .77, 1), (1.13, 'lift', .60, 1), (2.13, 'throw', .68, 1), (2.70, 'crash', .77, 1)], ['grow', 'ready', 'lift', 'throw', 'crash']),
      ('성벽 짓기', FB, 4.0, [(.47, 'start', .60, 1), (.47, 'brick', .54, .85)] + bricks + [(2.87, 'done', .72, 1)], ['start', 'brick', 'done'])]
TITLE, OPTIONS = '룩 소리 시안', '/rook_options.json'
exec(open(S + '/game_page.py', encoding='utf-8').read())
