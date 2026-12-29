# 점프&밟기, the moments of the film Logs/SkillReal/s10b/JumpStomp
TITLE, T0, T1 = '점프&밟기 소리 시안', .2, 3.0
def puff(n, pitch, gain=0, wait=0, longest=.6): return L('dq_puff', n, 120, longest, pitch, gain, wait)
def burst(n, pitch, gain=0, wait=0): return L('dq_burst', n, 220, .6, pitch, gain, wait)
def skill(jump, dive, stomp, land, ready=None, fork=None, ring=1):
    d = [('KnReady', .63, .60, ready or [L('dq_balloon', 3, 120, .2, 1.05)]), ('KnJump', .77, .68, jump), ('KnDive', 1.43, .55, dive), ('KnStomp', 1.73, .85, stomp), ('KnShackle', 1.79, .40, [L('dk_ring', ring)]), ('KnLand', 2.03, .60, land)]
    return d + ([('KnFork', 1.73, .45, fork)] if fork else [])
N = (1, 2, 3, 4)
B = {1: 1, 2: 3, 3: 4, 4: 4}      # (the burst has no take 2)
KINDS = [
 ('A', '말 목소리', '뛰면서 "히힝!", 밟으면 납작 "뿌왁", 내려서 "푸르르" 콧김. 가장 웃기고 캐릭터가 사는 쪽.',
  [skill([L('dj_neigh', n, 200, .62)], [puff(2, 1.35, longest=.4)], [L('dk_splat', n), puff(3, .85, -3)], [L('dk_snort', n, 200, .5)], ring=n) for n in N]),
 ('B', '띠용 스프링', '스프링처럼 "띠용" 튀어 올라 휘파람처럼 떨어지고, 고무처럼 납작해지는 쪽.',
  [skill([L('dj_boing', n, 170, .6)], [L('dk_dive', n, 170, .32)], [L('dk_splat', n), L('dj_squash', n, 200, .5, .8, -7)], [L('dk_jump', n, 170, .3, 1.1)], ring=n) for n in N]),
 ('C', '통통 바람', '무엄하다 · 힘세지기에서 고르신 느낌. "푸왕" 하고 떠서 "푸욱" 밟는 가볍고 쫀득한 쪽.',
  [skill([L('dk_jump', n, gain=-3), puff(n, 1.2)], [puff(2, 1.35, longest=.4)], [L('dk_splat', 2, gain=-1), puff(n, .85)], [puff(3, 1.0, longest=.35)], ring=1) for n in N]),
 ('D', '게임 스킬', '휙 솟구쳤다가 "팡" 내리찍고 바닥으로 퍼지는 소리. 가장 깔끔하고 시원한 쪽.',
  [skill([L('dj_leap', n, 200, .5)], [L('dj_leap', n, 250, .3, 1.35)], [L('dk_splat', 1, gain=-2), L('dj_slam', n, 200, .6)], [L('dr_step', 3, 150, .35)], ready=[L('dq_charge', 4, 120, .2, 1.1)], fork=[burst(B[n], .8)], ring=1) for n in N])]
o = json.load(open(S + '/knight_options.json')); p = lambda k, n: o[k]['options'][n - 1]
EXTRA = [('방금 고르신 번호', '1 · 1 · 5 · 2 · 1 · 1 · 2를 이어 붙인 것. 비교용.',
  [('KnReady', .63, .60, p('ready', 1)), ('KnJump', .77, .68, p('jump', 1)), ('KnDive', 1.43, .55, p('dive', 5)), ('KnStomp', 1.73, .85, p('stomp', 2)), ('KnFork', 1.73, .51, p('fork', 1)), ('KnShackle', 1.79, .51, p('shackle', 1)), ('KnLand', 2.03, .60, p('land', 2))])]
