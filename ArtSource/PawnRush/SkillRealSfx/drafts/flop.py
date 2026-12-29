# 털썩: a piece falling down under a skill (CcFlop), on the film Logs/SkillReal/s18/ButtSlam; the skill's own sounds are left out.
TITLE, T0, T1 = '털썩 소리 시안', .7, 2.7
def flop(ls): return [('CcFlop', 1.57, .60, ls)]
N = (1, 2, 3, 4)
KINDS = [
 ('A', '말랑 인형', '솜 인형이 바닥에 "폭" 하고 엎어지는 쪽. 가장 짧고 부드러움.', [flop([L('df_plush', n, 150, .4)]) for n in N]),
 ('B', '고무 통통', '고무처럼 "봄봄" 튕기며 넘어지는 쪽. 가장 장난스러움.', [flop([L('df_bounce', n, 220, .7, 1.2)]) for n in N]),
 ('C', '통통 바람', '지금까지 고르신 느낌. "푸욱" 하고 바람이 빠지며 엎어지는 쪽.', [flop([L('dq_puff', n, 120, .5, .85), L('df_plush', n, 170, .3, 1, -3)]) for n in N]),
 ('D', '나무 기물', '체스 기물이 판 위에 "톡토독" 넘어지는 쪽. 체스 게임이라는 게 가장 잘 들림.', [flop([L('df_wood', n, 180, .6)]) for n in N])]
EXTRA = [('지금 게임에 있는 소리', '비교용. 첫 판에서 만든 것.', [('CcFlop', 1.57, .60, None)])]
