"""Third drafts (the user chose 1 for all but the rook and the dark; those two are new, takes3/; the second drafts are in round2/): which take plays at which moment of each new skill, for three directions. Times are REAL seconds after the key, read
from the running game (Unity MCP, 2026-12-31, SwordFight_ArenaSkillTest): hit stops are in them. The first drafts (all turned down) are in round1/.
A moment: (name shown, event in code, time, level, [takes 1, 2, 3]). A take: "file", or a list of parts P(...) laid together.
time=(from, to) as a list: a looped bed; a tuple: once at each time, a little higher every time. "=Name": the clip the game already has.
P: at = seconds after the moment, pk = the REAL time its loudest point must land on, cut/n = seconds dropped from the start / kept,
x = speed, db = level against the other parts, rev = played backwards, even = its quiet stretches raised,
low = how many dB the sub-180 Hz part is turned down (the player dislikes heavy lows)."""
def P(f,**k): return dict(f=f,**k)
# When the parts of the rook's sword shut (SwordFightSkills.RookBeats + the 0.01 s a frame adds): towers, gates, four wall courses; the tip at 1.15.
BEATS=(.41,.53,.65,.78,.90,1.02)
THROW=['s1aa','s2aa','s3aa']
# The queen's crown (drafts 4 and 5, 2027-01-01, takes4/): her eight swords reach their places at 0.22 s and 0.028 s after each other (CrownFall, CrownNext).
def SWORDS(db=0): return [P(('c4ac','c4ad')[i%2],pk=.22+.028*i,x=.92+.035*i,n=.16 if i<7 else .4,db=db-5+.7*i) for i in range(8)]
# Drafts 6 and 7 (the user: "살짝 칼 타격음이랑 타격감 생각해서 … 근데 칼 소리가 너무 강하면 안돼"): a blow in front, the steel dulled (hi) and thin behind it. 4 and 5: round5/.
def TAPS(f,db=0,**k): return [P(f[i%len(f)],pk=.22+.028*i,x=.92+.035*i,n=.10 if i<7 else .3,db=db-5+.7*i,**k) for i in range(8)]
S = [
 dict(id='dark', pick=1, nums=[1,4], name='퀸 · 암전', key='E', len=3.6, d=['검은 비단 장막','불이 탁 꺼지는 암전'], m=[
  ('어둠이 덮임', 'QueenDarkCast', .01, .8, ['e4ac',[P('baab'),P('babc',at=.01,db=-3)]]),
  ('어둠 속에 있는 동안', '새 이름 필요 (반복)', [.5,2.68], .32, ['e4bb',[P('bbbc',x=1.6,low=3,up=5),P('bbac',db=-13)]]),
  ('어둠 속 베기', '지금 있는 소리', (1.075,2.06), .42, '=SwingQueen'),
  ('베기가 맞음', '지금 있는 소리', 1.18, .8, '=SwordHit'),
  ('어둠을 가르는 마지막 베기', 'QueenDarkCut', 2.69, .9, [[P('e4ca',pk=2.73)],[P('bcaa',pk=2.74,n=.42),P('baab',x=1.15,pk=2.74,db=-3)]]),
  ('맞음', 'QueenDarkHit', 2.70, .6, '=QueenHit')]),
 dict(id='rook', pick=2, name='룩 · 성채검', key='우클릭', len=3.1, d=['돌 블록 착착','철컥철컥 변신','장난감 블록 톡톡'], m=[
  ('빛의 칼날이 뻗음', 'ThirdCast', .05, .42, ['rsab',[P('rsaa',db=-2)],[P('rsab',x=1.25)]]),
  ('부품이 하나씩 착착 붙음 (탑, 성문, 성벽 네 층)', '새 이름 필요 (부품마다 한 번)', BEATS, .8, [
   dict(seq=[[P('roaa',x=.84),P('rkaa',x=.92,db=-3)],[P('roac',x=.88),P('rkab',x=.96,db=-3)],[P('road',x=.94),P('rkac',db=-2)],[P('roaa',x=1.),P('rkaa',x=1.04,db=-2)],[P('roac',x=1.05),P('rkab',x=1.1,db=-2)],[P('road',x=1.12),P('rkac',x=1.14,db=-1)]]),
   dict(seq=[[P('rnab',x=.86,n=.2),P('roaa',x=.8,db=-3)],[P('rnaa',x=.92),P('roac',x=.85,db=-4)],[P('rnac',x=.8),P('road',x=.9,db=-3)],[P('rnab',x=1.,n=.2),P('roaa',x=.95,db=-4)],[P('rnaa',x=1.06),P('roac',x=1.,db=-4)],[P('rnac',x=.94),P('road',x=1.06,db=-3)]]),
   dict(seq=[[P('roab',x=.8),P('rmab',x=.8,db=-3)],[P('roab',x=.88),P('rmaa',x=.7,db=-5)],[P('roab',x=.96),P('rmab',x=.95,db=-3)],[P('roab',x=1.05),P('rmac',x=.8,db=-5)],[P('roab',x=1.15),P('rmab',x=1.12,db=-3)],[P('roab',x=1.26),P('rmaa',x=.85,db=-5)]])]),
  ('창끝이 꽂히며 완성', 'RookKeepDone (새 이름)', 1.15, .9, [
   [P('rkbb',pk=1.15),P('roaa',x=.75,pk=1.15,db=-1),P('rkbc',pk=1.2,db=-5,low=12)],
   [P('rnab',x=.8,pk=1.15),P('roaa',x=.72,pk=1.15,db=-1),P('rlbc',pk=1.2,db=-4,low=14)],
   [P('rmbb',pk=1.15),P('roab',x=.75,pk=1.15,db=-1)]]),
  ('성벽만 한 검을 휩쓺', 'RookKeepSweep', 1.53, .9, [[P('r1bb',pk=1.62)],[P('r2bb',pk=1.64)],[P('r3ba',pk=1.60)]]),
  ('맞음 (돌 검이 쳐 냄)', 'RookKeepHit', 1.64, 1.2, [[P('r6bc',pk=1.65),P('r6aa',pk=1.65,db=-3,low=12)]]*3),
  ('무너져 내림', '새 이름 필요', 2.05, .6, ['r1ca','r2cb','r3cb'])]),
 dict(id='king', pick=1, name='킹 · 왕명', key='E', len=3.1, d=['금빛 왕관','천둥 왕명','왕실 북'], m=[
  ('시작', 'ThirdCast', .01, .65, ['k1ab','k2ab','k3ab']),
  ('칼로 바닥을 내려침, 금빛 균열', 'KingDecreeStrike', .58, .9, [[P('k1bc',pk=.61),P('k1bxc',pk=.66,db=-3)],[P('k2ba',pk=.64)],[P('k3bxc',pk=.60)]]),
  ('칼을 박고 한 바퀴 베기, 왕관이 조각남', 'KingDecreePlant ~ KingDecreeSpin', 1.76, .85, [[P('r3ba',x=.8,db=-4),P('k1cb',pk=2.05)],[P('k2cb',pk=2.05)],[P('k3bxa',db=-4),P('k3cc',pk=2.03)]]),
  ('맞음', 'KingDecreeHit', 2.07, .6, '=KingCounterHit')]),
 dict(id='knight', pick=1, name='나이트 · 달빛 행마', key='우클릭', len=2.6, d=['달빛 마법','8비트 말','한 칼 승부'], m=[
  ('세 번 뛰기', 'KnightMoonHop', (.08,.23,.38), .7, ['n1ab','n2ab','n3aa']),
  ('달이 차오름', '새 이름 필요', .5, .5, [[P('n1bxa',pk=1.31)],'n2ba',[P('n3ba',pk=1.30)]]),
  ('지나온 길을 벰, 달이 갈라짐', 'KnightMoonCut', 1.36, .9, [[P('n1cb',pk=1.41)],[P('n2cb',pk=1.38)],[P('n3cb',pk=1.42,n=.5)]]),
  ('맞음', 'KnightMoonHit', 1.37, .6, '=KnightHit')]),
 dict(id='bishop', pick=1, name='비숍 · 그림자 비숍', key='우클릭', len=3.7, d=['잉크 소용돌이','어두운 성당','수중 탐지기'], m=[
  ('그림자 속으로 빠짐', 'BishopShadeDive', .01, .8, [[P('b1ab',low=3)],'b2ab','b3ab']),
  ('판 아래에 있는 동안', '새 이름 필요 (반복)', [.45,2.05], .35, ['b1ba','b2bb','b3bxa']),
  ('자리를 정함', 'BishopShadeLock', 1.58, .65, ['b1cxc','b2ca','b3ca']),
  ('솟구쳐 벰', 'BishopShadeRise', 2.10, .9, [[P('b1da',pk=2.13)],[P('b2da',pk=2.13)],[P('b3dxc'),P('b1db',at=.03,db=-8,low=14)]]),
  ('맞음', 'BishopShadeHit', 2.11, .6, '=BishopHit'),
  ('내려섬', '지금 있는 소리', 3.06, .5, '=BishopSlideStop')]),
 dict(id='crown', pick=1, nums=['1+6'], name='퀸 · 왕관 검진', key='F', len=4.0, d=['1번 시작음에 6번 타격감'], m=[
  ('검 여덟 자루가 솟음', 'QueenCrownCast', .01, .7, ['c1aa',[P('c4aa',at=.01,db=-12,hi=10),*TAPS(['c6ac'],hi=12),P('c6da',pk=.42,db=-2)],[*TAPS(['c7ab','c7ac']),P('c5cd',pk=.42,db=-11,hi=6)]]),
  ('검이 도는 동안', '새 이름 필요 (반복)', [.35,2.98], .3, ['c1bxc',[P('c4bc',hi=10)],[P('c5bc',even=1),P('c4bc',hi=10,db=-5)]]),
  ('다가온 적을 쳐 냄', 'QueenCrownParry', 1.71, .8, [[P('c6da',pk=1.74),P('c6ca',pk=1.74,db=-5,hi=10)],[P('c7cc',pk=1.74,hi=14),P('c7cb',pk=1.74,db=-4),P('c6cb',pk=1.74,db=-10,hi=10)]]),
  ('검이 사방으로 날아감', 'QueenCrownBurst', 3.01, .9, [[P('c6db',pk=3.06),P('c4dd',pk=3.10,db=-10,hi=10),*[P('c6da',pk=3.21+.03*k,x=1.3+.1*k,n=.06,db=-11) for k in range(4)]],[P('c7db',pk=3.05,low=14),P('c7cb',pk=3.05,db=-4),P('c4dd',pk=3.10,db=-13,hi=12)]]),
  ('맞음', 'QueenCrownHit', 3.02, .6, '=QueenHit')]),
 dict(id='rose', pick=1, name='퀸 · 장미 사슬검', key='우클릭', len=2.8, d=['장미 마법','가시 채찍','만화 통통'], m=[
  ('사슬검을 던짐', 'QueenChainThrow', .29, .7, THROW),
  ('감아서 끌어옴', 'QueenChainCatch', .53, .75, ['s1ba',[P('s2ba',cut=.33,n=.38),P('s1bb',db=-4)],'s3bb']),
  ('장미가 터지며 넘어짐', 'QueenChainHit', 1.25, .85, [[P('s1cxb'),P('s1ca',pk=1.33,db=-4)],'s2cb','s3ca'])]),
 dict(id='miss', pick=1, name='퀸 · 장미 사슬검이 빗나갈 때', key='우클릭', len=1.8, d=['장미 마법','가시 채찍','만화 통통'], m=[
  ('사슬검을 던짐', 'QueenChainThrow', .29, .7, THROW),
  ('헛나감', 'QueenChainMiss', .64, .6, ['s1da','s2da','s3db'])]),
]
