# 성수병 (the bishop's flask), the moments of the film Logs/SkillReal/s15/WaterFlight. Its slip comes .08 s after the splash. No sigh for the tired
# (user 12-28: "중간에 에휴 가 들어가면 안되지"). Nobody walks in the film: the two wet steps at its end are to be heard only.
TITLE, T0, T1 = '성수병 소리 시안', .2, 3.4
def puff(n, pitch, gain=0, wait=0, longest=.6): return L('dq_puff', n, 120, longest, pitch, gain, wait)
def skill(throw, splash, slip, step, a=1, b=2):
    return [('BpFlaskThrow', .47, .51, throw), ('BpSplash', 1.17, .72, splash), ('BpSlip', 1.25, .45, slip), ('BpStep', 2.45, .34, step(a)), ('BpStep', 2.75, .34, step(b))]
def wet(pitch, low=170): return lambda n: [L('dw_step', n, low, .3, pitch)]
def slip(n, pitch=1): return [L('dw_slip', n, 170, .3, pitch)]
N = (1, 2, 3, 4)
NEXT = {1: 2, 2: 3, 3: 4, 4: 1}
KINDS = [
 ('A', '물풍선', '병이 물풍선처럼 "퐁" 하고 터지고 물이 후두둑. 가장 귀엽고 동글동글한 쪽.',
  [skill([puff(2, 1.35, longest=.35)], [L('dw_balloon', n, 150, .75)], slip(n), wet(.85), n, NEXT[n]) for n in N]),
 ('B', '유리병', '작은 유리병이 "챙" 깨지면서 물이 퍼지는 쪽. 병이라는 게 가장 잘 들림.',
  [skill([L('dr_throw', n, 150, .4, 1.15)], [L('dw_glass', n, 200, .45, .85, -4), L('dw_burst', n, 150, .7, 1.05)], slip(n, .95), wet(.8), n, NEXT[n]) for n in N]),
 ('C', '통통 바람', '무엄하다 · 힘세지기 · 점프&밟기에서 고르신 느낌. "푸왕" 던져서 "푸첨벙" 터지는 가볍고 쫀득한 쪽.',
  [skill([L('dk_jump', n, 170, .3, 1.15, -4), puff(n, 1.3, longest=.35)], [L('dw_burst', n, 170, .7, 1, -1), puff(n, .95, -2)], [L('dw_slip', n, 170, .3), puff(2, 1.5, -5, longest=.25)], wet(.75), n, NEXT[n]) for n in N]),
 ('D', '게임 스킬', '휙 날아가 "팡!" 하고 물 스킬이 터져 퍼지는 쪽. 가장 시원하고 또렷함.',
  [skill([L('dj_leap', n, 220, .4, 1.1)], [L('dw_burst', n, 150, .8, .9), L('dj_slam', n, 220, .35, 1.2, -7)], slip(n, 1.1), wet(.9), n, NEXT[n]) for n in N])]
EXTRA = [('지금 게임에 있는 소리', '비교용. 여기에는 아직 한숨이 들어 있습니다.', [('BpFlaskThrow', .47, .51, None), ('BpSplash', 1.17, .72, None), ('BpSlip', 1.17, .55, None), ('CcTired', 1.17, .43, None), ('BpStep', 2.45, .3, None), ('BpStep', 2.75, .3, None)])]
