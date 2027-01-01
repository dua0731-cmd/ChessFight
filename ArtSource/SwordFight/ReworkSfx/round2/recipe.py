"""Second drafts: which take plays at which moment of each new skill, for three directions. Times are REAL seconds after the key, read
from the running game (Unity MCP, 2026-12-31, SwordFight_ArenaSkillTest): hit stops are in them. The first drafts (all turned down) are in round1/.
A moment: (name shown, event in code, time, level, [takes 1, 2, 3]). A take: "file", or a list of parts P(...) laid together.
time=(from, to) as a list: a looped bed; a tuple: once at each time, a little higher every time. "=Name": the clip the game already has.
P: at = seconds after the moment, pk = the REAL time its loudest point must land on, cut/n = seconds dropped from the start / kept,
x = speed, db = level against the other parts, rev = played backwards, even = its quiet stretches raised,
low = how many dB the sub-180 Hz part is turned down (the player dislikes heavy lows)."""
def P(f,**k): return dict(f=f,**k)
THROW=['s1aa','s2aa','s3aa']
S = [
 dict(id='king', name='킹 · 왕명', key='E', len=3.1, d=['금빛 왕관','천둥 왕명','왕실 북'], m=[
  ('시작', 'ThirdCast', .01, .65, ['k1ab','k2ab','k3ab']),
  ('칼로 바닥을 내려침, 금빛 균열', 'KingDecreeStrike', .58, .9, [[P('k1bc',pk=.61),P('k1bxc',pk=.66,db=-3)],[P('k2ba',pk=.64)],[P('k3bxc',pk=.60)]]),
  ('칼을 박고 한 바퀴 베기, 왕관이 조각남', 'KingDecreePlant ~ KingDecreeSpin', 1.76, .85, [[P('r3ba',x=.8,db=-4),P('k1cb',pk=2.05)],[P('k2cb',pk=2.05)],[P('k3bxa',db=-4),P('k3cc',pk=2.03)]]),
  ('맞음', 'KingDecreeHit', 2.07, .6, '=KingCounterHit')]),
 dict(id='rook', name='룩 · 성채검', key='우클릭', len=3.1, d=['돌 블록 착착','거대한 성채','장난감 블록'], m=[
  ('돌이 모여 검이 됨', 'ThirdCast', .05, .65, [[P('r1ab'),P('r1aa',at=.62,db=-1),P('r3ba',x=.85,pk=1.39,db=2)],[P('r2ab'),P('r2aa',at=.6,db=-2),P('r3bb',x=.75,pk=1.39,db=2)],[P('r3ab'),P('r3ac',pk=1.39)]]),
  ('성벽만 한 검을 휩쓺', 'RookKeepSweep', 1.53, .9, [[P('r1bb',pk=1.62)],[P('r2bb',pk=1.64)],[P('r3ba',pk=1.60)]]),
  ('맞음', 'RookKeepHit', 1.64, .6, '=RookHit'),
  ('무너져 내림', '새 이름 필요', 2.05, .6, ['r1ca','r2cb','r3cb'])]),
 dict(id='knight', name='나이트 · 달빛 행마', key='우클릭', len=2.6, d=['달빛 마법','8비트 말','한 칼 승부'], m=[
  ('세 번 뛰기', 'KnightMoonHop', (.08,.23,.38), .7, ['n1ab','n2ab','n3aa']),
  ('달이 차오름', '새 이름 필요', .5, .5, [[P('n1bxa',pk=1.31)],'n2ba',[P('n3ba',pk=1.30)]]),
  ('지나온 길을 벰, 달이 갈라짐', 'KnightMoonCut', 1.36, .9, [[P('n1cb',pk=1.41)],[P('n2cb',pk=1.38)],[P('n3cb',pk=1.42,n=.5)]]),
  ('맞음', 'KnightMoonHit', 1.37, .6, '=KnightHit')]),
 dict(id='bishop', name='비숍 · 그림자 비숍', key='우클릭', len=3.7, d=['잉크 소용돌이','어두운 성당','수중 탐지기'], m=[
  ('그림자 속으로 빠짐', 'BishopShadeDive', .01, .8, [[P('b1ab',low=3)],'b2ab','b3ab']),
  ('판 아래에 있는 동안', '새 이름 필요 (반복)', [.45,2.05], .35, ['b1ba','b2bb','b3bxa']),
  ('자리를 정함', 'BishopShadeLock', 1.58, .65, ['b1cxc','b2ca','b3ca']),
  ('솟구쳐 벰', 'BishopShadeRise', 2.10, .9, [[P('b1da',pk=2.13)],[P('b2da',pk=2.13)],[P('b3dxc'),P('b1db',at=.03,db=-8,low=14)]]),
  ('맞음', 'BishopShadeHit', 2.11, .6, '=BishopHit'),
  ('내려섬', '지금 있는 소리', 3.06, .5, '=BishopSlideStop')]),
 dict(id='crown', name='퀸 · 왕관 검진', key='F', len=4.0, d=['노래하는 황금 검','만화풍 여왕','빛의 고리'], m=[
  ('검 여덟 자루가 솟음', 'QueenCrownCast', .01, .7, ['c1aa','c2aa','c3axb']),
  ('검이 도는 동안', '새 이름 필요 (반복)', [.35,2.98], .3, ['c1bxc','c2ba','c3bb']),
  ('다가온 적을 쳐 냄', 'QueenCrownParry', 1.71, .8, ['c1cb','c2ca','c3cb']),
  ('검이 사방으로 날아감', 'QueenCrownBurst', 3.01, .9, ['c1db','c2db','c3da']),
  ('맞음', 'QueenCrownHit', 3.02, .6, '=QueenHit')]),
 dict(id='dark', name='퀸 · 암전', key='E', len=3.6, d=['불타는 눈','빨려 드는 심연','만화풍 도깨비불'], m=[
  ('어둠이 덮임', 'QueenDarkCast', .01, .8, ['d1axa',[P('d2ca',rev=1,x=1.35),P('d2aa',x=1.4,low=0,db=-5)],'d3aa']),
  ('어둠 속에 있는 동안', '새 이름 필요 (반복)', [.5,2.68], .32, ['d1bxa',[P('d2bb',x=1.5,low=0)],[P('d3bxa',even=1)]]),
  ('어둠 속 베기', '지금 있는 소리', (1.075,2.06), .42, '=SwingQueen'),
  ('베기가 맞음', '지금 있는 소리', 1.18, .8, '=SwordHit'),
  ('어둠을 가르는 마지막 베기', 'QueenDarkCut', 2.69, .9, [[P('d1cb',pk=2.73)],[P('d2ca',pk=2.74)],[P('d3ca',pk=2.73)]]),
  ('맞음', 'QueenDarkHit', 2.70, .6, '=QueenHit')]),
 dict(id='rose', name='퀸 · 장미 사슬검', key='우클릭', len=2.8, d=['장미 마법','가시 채찍','만화 통통'], m=[
  ('사슬검을 던짐', 'QueenChainThrow', .29, .7, THROW),
  ('감아서 끌어옴', 'QueenChainCatch', .53, .75, ['s1ba',[P('s2ba',cut=.33,n=.38),P('s1bb',db=-4)],'s3bb']),
  ('장미가 터지며 넘어짐', 'QueenChainHit', 1.25, .85, [[P('s1cxb'),P('s1ca',pk=1.33,db=-4)],'s2cb','s3ca'])]),
 dict(id='miss', name='퀸 · 장미 사슬검이 빗나갈 때', key='우클릭', len=1.8, d=['장미 마법','가시 채찍','만화 통통'], m=[
  ('사슬검을 던짐', 'QueenChainThrow', .29, .7, THROW),
  ('헛나감', 'QueenChainMiss', .64, .6, ['s1da','s2da','s3db'])]),
]
