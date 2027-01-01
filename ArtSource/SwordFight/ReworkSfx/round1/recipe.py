"""Which take plays at which moment of each new skill, for the three directions. Times are REAL seconds after the key, read from the
running game (Unity MCP, 2026-12-31, SwordFight_ArenaSkillTest): hit stops are in them. A moment: (name shown, event in code, time,
level, [takes 1, 2, 3]). A take: "file" or (file, seconds cut from its start) or a list of (file, offset) laid together.
time=(from, to): a looped bed. "=Name": the clip the game already has."""
S = [
 dict(id='king', name='킹 · 왕명', key='E', len=3.1, m=[
  ('시작', 'ThirdCast', .01, .65, ['king_cast_1a','king_cast_2a','king_cast_3a']),
  ('칼로 바닥을 내려침', 'KingDecreeStrike', .58, .9, ['king_strike_1b','king_strike_2b','king_strike_3a']),
  ('칼을 박아 넣음', 'KingDecreePlant', 1.76, .8, ['king_plant_1b','king_plant_2b','king_plant_3b']),
  ('한 바퀴 베기', 'KingDecreeSpin', 2.0, .8, ['king_spin_1b',('king_spin_2xb',.06),'king_spin_3b']),
  ('맞음', 'KingDecreeHit', 2.07, .8, '=KingCounterHit')]),
 dict(id='rook', name='룩 · 성채검', key='우클릭', len=3.1, m=[
  ('돌이 모여 검이 됨', 'ThirdCast', .05, .6, [[('rook_build_1xa',0),('rook_build_1xb',.5)],'rook_build_2xa','rook_build_3b']),
  ('완성', '새 이름 필요', 1.38, .75, ['rook_lock_1a','rook_lock_2b',('rook_lock_3a',.15)]),
  ('휩쓸기', 'RookKeepSweep', 1.53, .9, [('rook_sweep_1b',.3),('rook_sweep_2xa',.62),'rook_sweep_3a']),
  ('맞음', 'RookKeepHit', 1.64, .8, '=RookHit'),
  ('무너져 내림', '새 이름 필요', 2.05, .6, ['rook_crumble_1a','rook_crumble_2b','rook_crumble_3a'])]),
 dict(id='knight', name='나이트 · 달빛 행마', key='우클릭', len=2.6, m=[
  ('세 번 뛰기', 'KnightMoonHop', (.08,.23,.38), .75, ['knight_hop_1b',('knight_hop_2b',.03),'knight_hop_3b']),
  ('달이 차오름', '새 이름 필요', .52, .45, ['knight_wait_1b','knight_wait_2b','knight_wait_3b']),
  ('지나온 길을 벰', 'KnightMoonCut', 1.36, .9, ['knight_cut_1xb',('knight_cut_2b',.1),'knight_cut_3b']),
  ('맞음', 'KnightMoonHit', 1.37, .8, '=KnightHit')]),
 dict(id='bishop', name='비숍 · 그림자 비숍', key='우클릭', len=3.7, m=[
  ('바닥으로 빠짐', 'BishopShadeDive', .01, .8, ['bishop_dive_1a','bishop_dive_2b','bishop_dive_3b']),
  ('판 아래에 있는 동안', '새 이름 필요 (반복)', [.45,2.05], .3, ['bishop_under_1b','bishop_under_2xa','bishop_under_3a']),
  ('자리를 정함', 'BishopShadeLock', 1.58, .65, [('bishop_lock_1b',.12),('bishop_lock_2b',.22),'bishop_lock_3xa']),
  ('솟구침', 'BishopShadeRise', 2.10, .9, ['bishop_rise_1b','bishop_rise_2b','bishop_rise_3b']),
  ('맞음', 'BishopShadeHit', 2.11, .8, '=BishopHit'),
  ('내려섬', '지금 있는 소리', 3.06, .55, '=BishopSlideStop')]),
 dict(id='crown', name='퀸 · 왕관 검진', key='F', len=4.0, m=[
  ('검 여덟 자루가 솟음', 'QueenCrownCast', .01, .7, ['crown_cast_1xa','crown_cast_2b','crown_cast_3b']),
  ('검이 도는 동안', '새 이름 필요 (반복)', [.35,2.98], .28, [('crown_turn_3xa','x.85'),'crown_turn_2a','crown_turn_3xb']),
  ('다가온 적을 쳐 냄', 'QueenCrownParry', 1.71, .8, ['crown_parry_1b','crown_parry_2a','crown_parry_3a']),
  ('검이 사방으로 날아감', 'QueenCrownBurst', 3.01, .9, [('crown_burst_1xa',.38),'crown_burst_2xb','crown_burst_3b']),
  ('맞음', 'QueenCrownHit', 3.02, .85, '=QueenHit')]),
 dict(id='dark', name='퀸 · 암전', key='E', len=3.6, m=[
  ('어둠이 덮임', 'QueenDarkCast', .01, .8, ['dark_cast_1b','dark_cast_2b','dark_cast_3a']),
  ('어둠 속에 있는 동안', '새 이름 필요 (반복)', [.5,2.68], .3, ['dark_hold_1xa','dark_hold_1xb','dark_hold_3a']),
  ('어둠 속 베기', '지금 있는 소리', (1.075,2.06), .42, '=SwingQueen'),
  ('베기가 맞음', '지금 있는 소리', 1.18, .9, '=SwordHit'),
  ('어둠을 가르는 마지막 베기', 'QueenDarkCut', 2.69, .9, [('dark_cut_1xb',.2),('dark_cut_2b',.1),'dark_cut_3b']),
  ('맞음', 'QueenDarkHit', 2.70, .85, '=QueenHit')]),
 dict(id='rose', name='퀸 · 장미 사슬검', key='우클릭', len=2.8, m=[
  ('사슬검을 던짐', 'QueenChainThrow', .29, .7, [('chain_throw_1xb',.1),('chain_throw_2a',.14),('chain_throw_3b',.05)]),
  ('감아서 끌어옴', 'QueenChainCatch', .53, .75, ['chain_catch_1b','chain_catch_2xb','chain_catch_3b']),
  ('장미가 터지며 넘어짐', 'QueenChainHit', 1.25, .85, [('chain_bloom_1b',.17),('chain_bloom_2a',.27),'chain_bloom_3a'])]),
 dict(id='miss', name='퀸 · 장미 사슬검이 빗나갈 때', key='우클릭', len=1.8, m=[
  ('사슬검을 던짐', 'QueenChainThrow', .29, .7, [('chain_throw_1xb',.1),('chain_throw_2a',.14),('chain_throw_3b',.05)]),
  ('헛나감', 'QueenChainMiss', .64, .6, ['chain_miss_1xa','chain_miss_2a','chain_miss_3b'])]),
]
