# The knight's drafts, as rook_page.py: knight_page.py <this folder> <JumpStomp frames> <FlatPop frames> <BackKick4 frames> <out.html>
import sys, os, io, json, base64, numpy as np
from PIL import Image
S, FJ, FF, FK, OUT_HTML = sys.argv[1:6]
src = open(S + '/bake.py', encoding='utf-8').read().split('\nMETA =')[0]; sys.argv = ['x', S, '.']; exec(src); exec(open(S + '/game_cut.py', encoding='utf-8').read())
def L(k, n, low=170, longest=.7, pitch=1, gain=0, wait=0): return (k, n, low, longest, pitch, gain, wait)
def takes(k, *ns, **o): return [[L(k, n, **o)] for n in ns]
def puff(n, pitch, gain=0, wait=0, longest=.6): return L('dq_puff', n, 120, longest, pitch, gain, wait)
def burst(pitch, gain=0, wait=0): return L('dq_burst', 4, 220, .6, pitch, gain, wait)
M = {  # moment: (name in Korean, clip of the game, options, "가" 게임 스킬, "나" 통통 바람)
 'ready': ('움츠림', 'KnReady', [[L('dq_charge', 4, 120, .2, 1.1)], [L('dq_balloon', 3, 120, .2, 1.05)], [L('dq_balloon', 1, 120, .2, 1.05)]], 0, 1),
 'jump': ('뛰어오름', 'KnJump', takes('dk_jump', 1, 2, 3, 4) + [[L('dk_jump', 4, gain=-3), puff(2, 1.2)]], 1, 4),
 'dive': ('내리꽂음', 'KnDive', takes('dk_dive', 1, 2, 3, 4, longest=.32) + [[puff(2, 1.35, longest=.4)]], 3, 4),
 'stomp': ('납작하게 밟음', 'KnStomp', takes('dk_splat', 1, 2, 3, 4) + [[L('dk_splat', 2), puff(3, .85, -2)], [L('dk_splat', 1), burst(.85, -4)]], 5, 4),
 'fork': ('바닥에 퍼지는 고리', 'KnFork', [[burst(.75)], [puff(4, .8)], [puff(1, .9)]], 0, 1),
 'shackle': ('발목에 편자가 채워짐', 'KnShackle', takes('dk_ring', 1, 2, 3, 4), 0, 0),
 'land': ('착지', 'KnLand', [[L('dr_ready', 3, longest=.4)], [L('dr_step', 3, 150, .35)], [puff(3, .95, longest=.35)]], 1, 2),
 'press': ('납작해진 채 폴짝폴짝', 'KnFlatPress', takes('dk_unflat', 1, 2, 4) + [[L('dr_letgo', 1, 200)]], 0, 1),
 'unflat': ('다시 펴짐', 'KnUnflat', takes('dk_unflat', 3) + [[L('dk_unflat', 3), puff(2, 1.4, -2, .02)], [L('dk_jump', 4)], [puff(2, 1.4)]], 0, 1),
 'scrape': ('발굽으로 바닥 긁기', 'KnScrape', takes('dk_scrape', 1, 2, 3, 4, longest=.3, pitch=1.3) + [[L('dr_step', 1, 200, .2, 1.3)]], 1, 1),
 'kick': ('뒷발차기 명중', 'KnKickHit', takes('dk_kick', 1, 2, 3, 4) + [[L('dk_kick', 1), puff(3, .95, -2)], [L('dk_kick', 2), burst(.9, -3)]], 5, 4),
 'dizzy': ('어질어질', 'CcDizzy', takes('dk_dizzy', 1, 2, 3, 4, longest=1.0), 0, 0),
 'miss': ('뒷발차기 헛발', 'KnKickMiss', takes('dk_miss', 1, 2, 3, 4) + [[puff(2, 1.2)]], 3, 4),
 'snort': ('콧김', 'KnSnort', takes('dk_snort', 1, 2, 3, 4), 0, 1)}
STYLE = [{k: v[3] for k, v in M.items()}, {k: v[4] for k, v in M.items()}]; M = {k: v[:4] for k, v in M.items()}
SC = [('점프&밟기', FJ, 3.0, [(.63, 'ready', .60, 1), (.77, 'jump', .68, 1), (1.43, 'dive', .55, 1), (1.73, 'stomp', .85, 1), (1.73, 'fork', .51, 1), (1.79, 'shackle', .51, 1), (2.03, 'land', .60, 1)], ['ready', 'jump', 'dive', 'stomp', 'fork', 'shackle', 'land']),
      ('납작해진 폰', FF, 4.2, [(1.50, 'press', .47, 1.06), (1.90, 'press', .47, 1.12), (2.30, 'press', .47, 1.18), (2.70, 'press', .47, 1.24), (3.10, 'unflat', .68, 1)], ['press', 'unflat']),
      ('뒷발차기', FK, 2.4, [(.47, 'scrape', .51, 1), (.53, 'scrape', .51, 1.03), (.67, 'kick', .85, 1), (.67, 'dizzy', .47, 1)], ['scrape', 'kick', 'dizzy'])]
TITLE, OPTIONS = '나이트 소리 시안', '/knight_options.json'
exec(open(S + '/game_page.py', encoding='utf-8').read())
