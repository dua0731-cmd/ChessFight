# The four shared sounds the user asked for (12-29 "이거 해줘"): a miss, a fall, shrinking, a press with a hit. For shared_page.py.
# A part: (key, title, note, film, T0, T1, BED = what else is heard there [(clip, time, level)], KINDS, NOW).
# A draft is [(slot, time, level in the game, layers, played by PawnRushSkillSfx (evened its way) or not)].
N = (1, 2, 3, 4)
def miss(swish, aw): return [('FeelMiss', .67, .51, swish, 1), ('FeelMissAfter', .97, .43, aw, 1)]
def flop(ls): return [('CcFlop', 1.57, .60, ls, 0)]
def tiny(ls): return [('CcTiny', .87, .51, ls, 0)]
def feel(press, hit): return [('FeelPress', .47, .43, press, 1), ('FeelHit', .80, .75, hit, 1)]
def whiff(n): return [L('ds_whiff', n, 200, .3, .85)]
WOB = {1: (1, 1.35), 2: (3, 1.35), 3: (4, 1.35), 4: (3, 1.7)}
SAG = {1: ('ds_sag', 2, 1), 2: ('ds_sag', 4, .8), 3: ('dr_fail', 1, 1), 4: ('dr_fail', 2, 1)}
PARTS = [
 ('빗나감', '빗나갔을 때', '"휙" 하고 헛친 다음 아쉬운 소리가 따라옵니다. 사람 한숨은 넣지 않았습니다. 장면은 보기용으로 뒷발차기 헛발을 썼습니다.', 's18/BackKickNone', .3, 2.0, [('real:KnScrape', .47, .51), ('real:KnScrape', .53, .51)], [
  ('A', '고무줄', '"휙… 띠용용" 늘어진 고무줄처럼 처지는 쪽. 가장 장난스러움.', [miss(whiff(n), [L('ds_wobble', WOB[n][0], 200, .6, WOB[n][1])]) for n in N]),
  ('B', '김빠짐', '"휙… 푸쉬" 바람 새듯 힘이 빠지는 쪽.', [miss(whiff(n), [L(SAG[n][0], SAG[n][1], 200, .6, SAG[n][2])]) for n in N]),
  ('C', '통통 바람', '지금까지 고르신 느낌. "푸왁… 푸욱" 가볍고 쫀득한 바람 두 번.', [miss([L('dq_puff', n, 200, .3, 1.5)], [L('dq_puff', n, 150, .45, .8)]) for n in N]),
  ('D', '둥둥', '"휙… 둥둥" 낮아지는 두 음. 실패했다는 게 가장 잘 들림.', [miss(whiff(n), [L('ds_dum', n, 200, .6, 1.6)]) for n in N])],
  [('old:BishopRopeThrow', .67, .48, 2), ('old:SkillFail', .97, .43, 0)]),
 ('털썩', '넘어질 때', '스킬에 맞아 바닥에 엎어지는 순간입니다. 장면은 나이트 엉덩방아.', 's18/ButtSlam', .7, 2.7, [], [
  ('A', '말랑 인형', '솜 인형이 "폭" 하고 엎어지는 쪽. 가장 짧고 부드러움.', [flop([L('df_plush', n, 150, .4)]) for n in N]),
  ('B', '고무 통통', '"봄봄" 튕기며 넘어지는 쪽. 가장 장난스러움.', [flop([L('df_bounce', n, 200, .7, 1.2)]) for n in N]),
  ('C', '통통 바람', '지금까지 고르신 느낌. "푸욱" 바람이 빠지며 엎어지는 쪽.', [flop([L('dq_puff', n, 140, .5, .85), L('df_plush', n, 170, .3, 1, -3)]) for n in N]),
  ('D', '나무 기물', '"톡토독" 체스 기물이 판 위에 넘어지는 쪽.', [flop([L('df_wood', n, 180, .6)]) for n in N])],
  [('real:CcFlop0', 1.57, .60, 0)]),
 ('작아짐', '무엄하다에 맞아 작아질 때', '이미 고르신 무엄하다 소리(통통 바람 3번)는 그대로 두고, 상대가 쪼꼬미가 되는 소리만 바꿔 들려드립니다.', 's13/Insolent', .3, 2.3, [('real:QnBreath', .47, .51), ('real:QnShout', .87, .85)], [
  ('A', '퐁', '병마개가 "퐁" 빠지는 쪽. 가장 또렷함.', [tiny([L('ds_cork', n, 200, .3, .75, 0, .12)]) for n in N]),
  ('B', '고무 오리', '"뾱" 하고 눌려 작아지는 쪽. 가장 귀여움.', [tiny([L('ds_duck', n, 200, .3, .6, 0, .12)]) for n in N]),
  ('C', '통통 바람', '"푸슉-퐁" 바람이 빠지며 작아지는 쪽.', [tiny([L('dq_puff', n, 200, .3, 1.5, 0, .08), L('ds_cork', n, 200, .2, .7, -2, .24)]) for n in N]),
  ('D', '쪼그라듦', '"뾰로롱" 스르르 줄어드는 쪽. 3번이 지금 게임 소리와 같은 재료.', [tiny([L('dq_shrink', n, 170, .7)]) for n in N])],
  [('real:CcTiny', .87, .51, 0)]),
 ('누름맞음', '스킬을 누를 때와 맞았을 때', '번호 하나에 누름과 맞음이 함께 들어 있습니다. 장면은 퀸 팔방 밀치기이고, 밀치기 자체의 옛 소리는 그대로 깔았습니다.', 's20/RingShove', .3, 2.0, [('old:QueenWindup', .47, .60), ('old:QueenBlast', .80, .85)], [
  ('A', '말랑', '누르면 "뽁", 맞으면 "빡!" 고무 글러브처럼.', [feel([L('ds_ppok', n, 200, .2)], [L('ds_glove', n, 170, .35, 1.2)]) for n in N]),
  ('B', '나무 기물', '누르면 "톡", 맞으면 "딱!" 체스 기물이 부딪치는 쪽.', [feel([L('ds_tok', n, 200, .2, .8)], [L('ds_mallet', n, 180, .35, 1.1)]) for n in N]),
  ('C', '통통 바람', '누르면 "풉", 맞으면 "푸빡!" 지금까지 고르신 느낌.', [feel([L('dq_puff', n, 200, .16, 1.8)], [L('dk_kick', n, 170, .4), L('dq_puff', n, 200, .3, 1.3, -4)]) for n in N]),
  ('D', '퐁 찰싹', '누르면 "퐁", 맞으면 "찰싹" 납작해지는 쪽.', [feel([L('ds_cork', n, 200, .2, .65)], [L('dj_squash', n, 180, .4, 1.1)]) for n in N])],
  [('old:RookTick', .47, .30, 3), ('old:QueenHit', .80, .75, 0)])]
