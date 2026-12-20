# sk-mr43 (match): measured, not verified

- Queue note: for the skill chat (JY): 5 a side again - sk-mr41/42 ran 6 a side (run_bots.py put its default -botTeamSize 6 first; fixed in the same commit); keep "Play types" and the people tables
- Bot code: bot-cloud b75a82d94509; game build main 8a3d849c.
- Args: --instances 6 --matches 1 --batches 2 --batches 2 --seed 49700 --extra=-botWayPartial -botTeamSize 5
- Run tag on the PC: cq_sk-mr43
- Bot DLL: a8589e215451a6fe (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-20 19:29 KST after 137 min wall; runner exit 0.
- Batches: batch 0: exit 0, 5106 s; batch 1: exit 0, 3117 s
- Mini-games: 48 done, 0 late (stand-in). MgBells 2 (median 68 s), MgCapstan 6 (median 42 s), MgCheckBlock 2 (median 66 s), MgCheckmate 4 (median 67 s), MgDrawbridge 8 (median 40 s), MgEnPassant 4 (median 56 s), MgKingEscort 2 (median 85 s), MgKnightPads 4 (median 54 s), MgPaint 10 (median 70 s), MgPlanks 6 (median 56 s)

# Game-test report: 12 logs, 12 matches

Match ends: {'crown': 12}; match time median 569 s; crown wins white 6, black 6.

| section | crossings | time median / p90 s | falls a bot (novice / average / good) | worst beats (falls) | rescues | rescue hot spots | stood still at | slow sections |
|---|---|---|---|---|---|---|---|---|
| 왕실 옷방 | 8 | 361 / 437 | 7.50 / 7.00 / 6.00 | ⑥ 예복 걸이 2 27, ③ 재단 가위 24, ⑤ 다림판 18 | fall_loop 6 | (0, 34, 644) x2, (2, 34, 644) x2, (-6, 35, 626) x1 | (-2, 35, 628) x1, (-6, 35, 624) x1, (-10, 34, 624) x1 | 0 |
| 대계단 현관홀 | 50 | 192 / 250 | 2.30 / 3.38 / 2.00 | 3 휘어 오르는 계단과 떠 있는 발판 89, 2 중앙 계단참 샹들리에 낙하 25, 5 왕실 단과 유리 징검다리 23 | fall_loop 6 | (-10, 17, 282) x1, (-2, 22, 346) x1, (-2, 18, 282) x1 | (4, 10, 250) x2, (6, 10, 250) x2, (0, 4, 218) x1 | 0 |
| 왕실 수로 정원 | 40 | 179 / 246 | 2.00 / 1.86 / 1.50 | 6 보트 건너기 54, 3 출렁 발판과 지름길 11, 2 물기둥 수로길 4 | no_progress 1 | (32, 5, 76) x1 | (28, 4, 72) x5, (28, 4, 76) x4, (30, 4, 72) x2 | 0 |
| 대연회장 | 70 | 206 / 272 | 0.40 / 1.13 / 1.18 | 4 왈츠 65, 5 팀파니 7, 6 초콜릿 분수 1 | no_progress 4 fall_loop 2 | (14, 9, 304) x1, (-2, 27, 276) x1, (2, 26, 286) x1 | (-2, 27, 268) x5, (-28, 21, 264) x3, (-2, 25, 292) x3 | 0 |
| 보수 중인 동관 | 29 | 45 / 71 | 0.00 / 0.86 / 0.92 | 보수 중인 동관 23 | - | - | - | 0 |
| 왕실 금고실 | 10 | 127 / 137 | 0.50 / 0.83 / 0.75 | 3 서랍과 바람 7, 5 체스 함정판 4, 1 금화 더미와 보석 3 | - | - | (-2, 28, 524) x1, (2, 28, 538) x1 | 0 |
| 왕실 마차뜰 | 80 | 149 / 189 | 0.42 / 0.26 / 0.27 | 2 운하 · 대형 물레방아 19, 3 왕실 하역 창고 · 물레방아 4 | no_progress 5 | (-8, 0, 100) x1, (4, 0, 100) x1, (-4, 0, 100) x1 | (-4, 0, 102) x5, (-2, 0, 100) x4, (4, 0, 102) x4 | 0 |
| 국왕 작전실 | 29 | 56 / 116 | 0.00 / 0.03 / 0.05 | 아래층 · 돌아가는 계단 2 | no_progress 4 | (-14, 11, 420) x1, (-14, 15, 386) x1, (-12, 15, 386) x1 | (-14, 15, 386) x10, (-14, 24, 386) x2, (-14, 15, 384) x2 | 0 |
| 왕의 서재 | 10 | 131 / 156 | 0.00 / 0.07 / 0.00 | 2 도장 탁자 1 | - | - | (-2, 22, 538) x1, (-8, 22, 538) x1, (2, 23, 438) x1 | 0 |
| 국왕 체스 홀 | 18 | 30 / 54 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 정문 쇠살문 누각 | 30 | 36 / 55 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 대무도회장 | 20 | 29 / 65 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 국왕 알현실 E · 왕좌 계단 | 0 | 0 / 0 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 왕궁 세탁장 | 20 | 32 / 61 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 왕궁 서고 | 10 | 40 / 69 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 국왕 침실 | 10 | 44 / 74 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 정문 의장 광장 | 50 | 51 / 82 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 왕의 행차 회랑 | 10 | 55 / 74 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 해자 도개교 | 40 | 48 / 59 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |

## Errors the game threw (grouped)

- 5 x Error: [대계단 홀] 계단 카펫 텍스처(Resources/PawnRushGrandStairHall/HallCarpet.png)를 불러오지 못했습니다

## Why bots stood still (rescues, measured)

### 대연회장: 6 rescues
- **(14, 9, 304)** no_progress 1
  - intent: 기다리기 x1; state: Active x1; along/route: 89/298
  - last way line: way_back.how=climb x1
  - in the 30 s before: way_idle.why=no_way x1, way_back.how=climb x1, way_quiet.why=no_plan x1
  - one bot, its last lines (s before the rescue): -20 way_quiet.why=no_plan (v 1000000, mv 1) > -20 way_back.how=climb (d 0.4, up 2.2) > -15 way_back.how=climb (d 0.5, up 2.2) > -14 way_idle.why=no_way (v 1000000) > -10 way_quiet.why=no_plan (v 1000000, mv 1) > -10 way_back.how=climb (d 0.4, up 2.2) > -6 way_idle.why=no_way (v 1000000) > -5 way_back.how=climb (d 0.4, up 2.2) > -0 way_quiet.why=no_plan (v 1000000, mv 1) > -0 way_back.how=climb (d 0.5, up 2.2)
- **(-2, 27, 276)** fall_loop 1
  - intent: 기어오르기 x1; state: Active x1; along/route: 190/298
  - last way line: way_miss.why=rope x1
  - in the 30 s before: way_hit x1, way_social.on=W1 x1, way_leap.why=climb x1, way_rope.what=take x1, way_miss.why=rope x1, way_revenge_roll.on=W1 x1
  - one bot, its last lines (s before the rescue): -14 way_rope.what=back > -10 way_leap.why=rope > -10 way_rope.what=take > -7 way_rope.what=off > -7 way_land.why=rope_off > -7 way_rope.what=early > -7 way_rope.what=back > -3 way_leap.why=rope > -3 way_rope.what=take > -0 way_miss.why=rope
- **(2, 26, 286)** fall_loop 1
  - intent: 기어오르기 x1; state: Active x1; along/route: 190/298
  - last way line: way_miss.why=rope_off x1
  - in the 30 s before: way_rope.what=turn x1, way_rope.what=take x1, way_rope.what=off x1, way_leap.why=rope x1, way_miss.why=rope_off x1, way_rope.what=back x1
  - one bot, its last lines (s before the rescue): -10 way_leap.why=rope > -10 way_rope.what=take > -7 way_rope.what=off > -7 way_land.why=rope_off > -6 way_rope.what=early > -6 way_rope.what=back > -3 way_leap.why=rope > -3 way_rope.what=take > -0 way_rope.what=off > -0 way_miss.why=rope_off

### 대계단 현관홀: 6 rescues
- **(-10, 17, 282)** fall_loop 1
  - intent: 넘어짐 x1; state: Ragdoll x1; along/route: 103/303
  - last way line: way_miss.why=throw x1
  - in the 30 s before: way_leap.why=ride x1, way_land.why=throw x1, way_land.why=board x1, way_land.why=ride x1, way_miss.why=throw x1, way_leap.why=throw x1
  - one bot, its last lines (s before the rescue): -20 way_leap.why=board > -19 way_land.why=board > -18 way_leap.why=ride > -17 way_land.why=ride > -16 way_leap.why=board > -16 way_land.why=board > -14 way_land.why=ride > -8 way_leap.why=throw > -4 way_land.why=throw > -4 way_miss.why=throw
- **(-2, 22, 346)** fall_loop 1
  - intent: 공중에서 방향 잡기 x1; state: Active x1; along/route: 208/303
  - last way line: way_quiet.why=no_plan x1
  - in the 30 s before: way_quiet.why=no_plan x1, way_idle.why= x1
  - one bot, its last lines (s before the rescue): -45 way_quiet.why=no_plan (v -1, mv 1) > -39 way_idle.why= (v -1) > -35 way_quiet.why=no_plan (v -1, mv 1) > -31 way_idle.why= (v -1) > -25 way_quiet.why=no_plan (v -1, mv 1) > -23 way_idle.why= (v -1) > -15 way_quiet.why=no_plan (v -1, mv 1) > -15 way_idle.why= (v -1) > -7 way_idle.why= (v -1) > -5 way_quiet.why=no_plan (v -1, mv 1)
- **(-2, 18, 282)** fall_loop 1
  - intent: 공중에서 방향 잡기 x1; state: Active x1; along/route: 209/303
  - last way line: way_quiet.why=no_plan x1
  - in the 30 s before: way_quiet.why=no_plan x1, way_idle.why= x1
  - one bot, its last lines (s before the rescue): -45 way_quiet.why=no_plan (v -1, mv 1) > -39 way_idle.why= (v -1) > -35 way_quiet.why=no_plan (v -1, mv 1) > -31 way_idle.why= (v -1) > -25 way_quiet.why=no_plan (v -1, mv 1) > -23 way_idle.why= (v -1) > -15 way_quiet.why=no_plan (v -1, mv 1) > -15 way_idle.why= (v -1) > -7 way_idle.why= (v -1) > -5 way_quiet.why=no_plan (v -1, mv 1)

### 왕실 옷방: 6 rescues
- **(0, 34, 644)** fall_loop 2
  - intent: 넘어짐 x2; state: Ragdoll x2; along/route: 179/191 170/191
  - last way line: way_social.on=B5 x1, way_robe.what=pick x1
  - in the 30 s before: way_hit x2, way_robe.what=wait_pick x2, way_robe.what=pick x2, way_social.on=B5 x1, way_robe.what=miss x1, way_revenge_roll.on=B5 x1
  - one bot, its last lines (s before the rescue): -34 fall > -33 way_lost.why=off_map > -31 way_robe.what=start > -31 way_robe.what=pick (in_s 21.7) > -16 way_robe.what=wait_pick (in_s 6.7, claims 5, sta 1, misses 0, d 1.6) > -9 way_robe.what=miss (sta 1) > -9 way_robe.what=pick (in_s 10.5) > -2 way_hit (sta 1) > -1 way_revenge_roll.on=B5 (d 1) > -0 way_social.on=B5 (d 0.5)
- **(2, 34, 644)** fall_loop 2
  - intent: 넘어짐 x2; state: Ragdoll x2; along/route: 178/191 176/191
  - last way line: way_robe.what=pick x1, way_revenge_roll.on=W2 x1
  - in the 30 s before: way_hit x2, way_robe.what=wait_pick x2, way_robe.what=pick x2, way_robe.what=start x2, way_quiet.why=leap_push x1, way_revenge_roll.on=B5 x1
  - one bot, its last lines (s before the rescue): -34 fall > -33 way_lost.why=off_map > -29 way_robe.what=start > -29 way_robe.what=pick (in_s 22.9) > -18 way_quiet.why=leap_push (v 23.1, mv 0.83) > -14 way_robe.what=wait_pick (in_s 7.9, claims 5, sta 1, misses 0, d 1.5) > -7 way_hit (sta 1) > -6 way_revenge_roll.on=B5 (d 1.4) > -4 way_robe.what=start > -4 way_robe.what=pick (in_s 5.1)
- **(-6, 35, 626)** fall_loop 1
  - intent: 내릴 때 기다리기 x1; state: Active x1; along/route: 152/191
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1, way_cancel.why=step_late x1, fall x1, way_cancel.why=step_far x1, way_revenge_roll.on=W1 x1, way_lost.why=off_map x1
  - one bot, its last lines (s before the rescue): -8 way_cancel.why=step_late > -8 way_land.why=board > -7 way_land.why=ride > -4 way_cancel.why=step_late > -3 way_land.why=board > -3 way_cancel.why=ground > -2 way_leap.why=board > -2 way_land.why=board > -2 way_land.why=ride > -1 way_hit (sta 0.96)

### 왕실 마차뜰: 5 rescues
- **(-8, 0, 100)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 98/210
  - last way line: way_idle.why=time_safest x1
  - in the 30 s before: way_idle.why=time_safest x1, way_quiet.why=walking x1
  - one bot, its last lines (s before the rescue): -46 way_revenge_roll.on=B3 (d 1.6) > -45 way_social.on=B3 (d 1.5) > -45 way_social_end.why=dived > -34 way_quiet.why=walking (v 47.9, mv 0) > -31 way_idle.why=time_safest (v 47.83) > -24 way_quiet.why=walking (v 47.8, mv 0) > -23 way_idle.why=time_safest (v 47.78) > -14 way_quiet.why=walking (v 47.7, mv 0.78) > -4 way_quiet.why=walking (v 47.7, mv 0) > -3 way_idle.why=time_safest (v 47.69)
- **(4, 0, 100)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 104/210
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1, way_quiet.why=walking x1, way_land.why=up x1, way_idle.why=time_safest x1, way_leap.why=up x1
  - one bot, its last lines (s before the rescue): -58 way_hit (sta 0.77) > -49 way_idle.why=time_safest (v 47.48) > -47 way_quiet.why=walking (v 47.6, mv 0.77) > -34 way_quiet.why=walking (v 47.1, mv 0.1) > -24 way_quiet.why=walking (v 47, mv 0) > -14 way_idle.why=time_safest (v 46.81) > -14 way_quiet.why=walking (v 46.1, mv 0.82) > -10 way_leap.why=up > -9 way_land.why=up > -9 way_hit (sta 0.92)
- **(-4, 0, 100)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 100/210
  - last way line: way_quiet.why=walking x1
  - in the 30 s before: way_quiet.why=walking x1
  - one bot, its last lines (s before the rescue): -43 way_miss.why=dive > -42 way_leap.why=up > -41 way_land.why=up > -41 way_hit (sta 0.72) > -33 way_leap.why=up > -33 way_land.why=up > -32 way_hit (sta 0.89) > -21 way_quiet.why=walking (v 47, mv 0) > -11 way_quiet.why=walking (v 47, mv 0) > -1 way_quiet.why=walking (v 47.3, mv 0)

### 국왕 작전실: 4 rescues
- **(-14, 11, 420)** no_progress 1
  - intent: 기어오르기 x1; state: Active x1; along/route: 4/54
  - last way line: way_cancel.why=not_ready x1
  - in the 30 s before: way_quiet.why=leap_jump x1, way_miss.why=climb x1, way_cancel.why=not_ready x1, way_cancel.why=no_hold x1, way_idle.why= x1, way_link_loop.link=32504 x1
  - one bot, its last lines (s before the rescue): -17 way_cancel.why=not_ready > -15 way_quiet.why=leap_jump (v 100.8, mv 0.87) > -13 way_cancel.why=not_ready > -13 way_link_loop.link=32504 > -11 way_idle.why= (v 100.82) > -9 way_cancel.why=not_ready > -5 way_cancel.why=not_ready > -5 way_quiet.why=leap_jump (v 100.8, mv 1) > -3 way_idle.why= (v 100.82) > -1 way_cancel.why=not_ready
- **(-14, 15, 386)** no_progress 1
  - intent: 기어오르기 x1; state: Active x1; along/route: 5/54
  - last way line: way_revenge_roll.on=W1 x1
  - in the 30 s before: way_hit x1, way_social_end.why=target_down x1, way_ride.what=board x1, way_quiet.why=walking x1, way_revenge_roll.on=W3 x1, way_partial_route x1
  - one bot, its last lines (s before the rescue): -25 way_partial_route (v 76.9) > -14 way_ride.what=board > -11 way_partial_route (v 111.4) > -11 way_route_help > -11 way_hit (sta 0.76) > -10 way_revenge_roll.on=W3 (d 3.5) > -8 way_social.on=W3 (d 0.7) > -8 way_social_end.why=dived > -2 way_hit (sta 0.82) > -1 way_revenge_roll.on=W1 (d 0.5)
- **(-12, 15, 386)** no_progress 1
  - intent: 넘어짐 x1; state: GettingUp x1; along/route: 5/54
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1, way_walk_off x1, way_link_loop.link=30712 x1, way_revenge_roll.on=W2 x1, way_leap.why=jump x1, way_revenge_roll.on=W3 x1
  - one bot, its last lines (s before the rescue): -7 way_hit (sta 0.44) > -7 way_revenge_roll.on=W2 (d 1.1) > -7 way_hit (sta 0.44) > -6 way_revenge_roll.on=W3 (d 1.4) > -5 way_hit (sta 0.44) > -4 way_revenge_roll.on=W3 (d 3.6) > -1 way_hit (sta 0.56) > -0 way_revenge_roll.on=W3 (d 0.8) > -0 way_link_loop.link=30712 > -0 way_hit (sta 0.56)

### 왕실 수로 정원: 1 rescues
- **(32, 5, 76)** no_progress 1
  - intent: 넘어짐 x1; state: Ragdoll x1; along/route: 168/259
  - last way line: way_land.why=swept x1
  - in the 30 s before: way_hit x1, way_social_end.why=target_down x1, way_leap.why=swept x1, way_social.on=W2 x1, way_revenge_roll.on=W5 x1, way_land.why=swept x1
  - one bot, its last lines (s before the rescue): -36 way_social.on=W2 (d 2) > -36 way_social_end.why=dived > -28 way_social.on=W2 (d 4.8) > -23 way_social_end.why=target_down > -20 way_hit (sta 0.94) > -19 way_revenge_roll.on=W5 (d 1) > -17 way_leap.why=swept > -16 way_land.why=swept > -16 way_leap.why=swept > -16 way_land.why=swept


## People layer: dives and their gates (measured)

| skill | bots | live min | dives a min | due a min | went % | state | slow | breath | busy | ahead | turn | floor | edge | lane | social starts a min | shoves a min |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| novice | 20 | 189 | 7.6 | 135.8 | 6 | 20% | 22% | 0% | 24% | 11% | 5% | 8% | 5% | 2% | 0.50 | 0.29 |
| average | 64 | 585 | 9.8 | 141.0 | 7 | 22% | 18% | 0% | 28% | 10% | 5% | 7% | 4% | 2% | 0.99 | 0.43 |
| good | 36 | 322 | 11.1 | 141.7 | 8 | 24% | 15% | 0% | 28% | 9% | 5% | 8% | 3% | 2% | 1.00 | 0.37 |

- hop_busy by part: off 35%, deck 0%, leap 47%, hold 0%, rest 1%, board 17%, other 0%

### Falls after another bot put it down (6 s before; measured)

| section | falls | after a foe | after a teammate |
|---|---|---|---|
| 대계단 현관홀 | 139 | 0 | 0 |
| 대연회장 | 73 | 0 | 0 |
| 왕실 수로 정원 | 72 | 0 | 0 |
| 왕실 옷방 | 69 | 0 | 0 |
| 왕실 마차뜰 | 23 | 2 | 0 |
| 보수 중인 동관 | 23 | 0 | 0 |
| 왕실 금고실 | 15 | 0 | 0 |
| 국왕 작전실 | 2 | 1 | 0 |
| 왕의 서재 | 1 | 0 | 0 |

### Falls: the faller's last way line in the 3 s before, worst beats (measured)

- **대계단 현관홀 / 3 휘어 오르는 계단과 떠 있는 발판** 89: nothing 54, way_land.throw 11, way_leap.jump 10, way_leap.throw 4, way_hit 3, way_cancel.too_far 1
- **대연회장 / 4 왈츠** 65: nothing 22, way_rope 19, way_leap.board 5, way_hit 5, way_leap.bail 4, way_miss.ride 4
- **왕실 수로 정원 / 6 보트 건너기** 54: way_leap.board 23, way_leap.ride 9, way_lost.off_map 5, way_stuck 4, way_land.board 4, way_leap.bail 3
- **왕실 옷방 / ⑥ 예복 걸이 2** 27: nothing 23, way_robe 3, way_hit 1
- **대계단 현관홀 / 2 중앙 계단참 샹들리에 낙하** 25: way_hit 22, nothing 2, way_leap.sprint 1
- **왕실 옷방 / ③ 재단 가위** 24: nothing 14, way_land.board 4, way_leap.ride 3, way_cancel.ground 1, way_lost.off_map 1, way_cancel.late 1

### The look of a person (measured; JY 12-20: no dead stops, moves not mechanical, flight)

| skill | bots | still s a min (out of queues) | of it waiting on the plan | by an edge | before a jump | lost (no way) | steps a min | looks round a min | hops a min | flights a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 20 | 7.2 | 0.7 | 3.2 | 0.1 | 0.0 | 1.4 | 1.4 | 0.5 | 0.90 |
| average | 64 | 7.8 | 1.2 | 2.3 | 0.0 | 0.0 | 1.6 | 1.7 | 0.6 | 0.54 |
| good | 36 | 6.5 | 0.7 | 1.7 | 0.1 | 0.0 | 1.1 | 1.2 | 0.4 | 0.75 |

By style. Turn = degrees turned for every 10 m walked on open floor (a ruler line is 0); pace spread = the spread of walking speed against its mean; near a foe = seconds a minute within 2.5 m of an opponent; social acts a minute by kind.

| style | bots | turn / 10 m | pace spread | near a foe s/min | flights /min | hunts | shoves | toys | revenge | grudge/feud | rescues |
|---|---|---|---|---|---|---|---|---|---|---|---|
| careful | 42 | 232 | 0.42 | 10.9 | 1.10 | 0.01 | 0.32 | 0.00 | 0.23 | 0.13 | 0.15 |
| rusher | 36 | 228 | 0.39 | 12.2 | 0.58 | 0.08 | 0.49 | 0.04 | 0.27 | 0.10 | 0.07 |
| troublemaker | 42 | 252 | 0.39 | 10.8 | 0.28 | 0.23 | 0.68 | 0.06 | 0.26 | 0.13 | 0.05 |

### Play types (-botMind, docs/play-types.md; measured)

Per a live minute. Intents: the three it spent most time on. Still without a reason: dead still, not waiting on the plan, not by an edge, not watching. Social acts from way_social.

| type | bots | intent changes /min | top intents (share of time) | still no reason s/min | of it lost (no way) | still with a reason s/min | falls /min | fumbled timed goes % | flights /min | near a foe s/min | shoves | hunts | paybacks | revenge |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| follower | 10 | 3.72 | follow 50%, race 32%, keep_lead 13% | 2.7 | 0.0 | 1.7 | 0.48 | 9 | 0.88 | 11.6 | 0.67 | 0.00 | 0.03 | 0.23 |
| goof | 24 | 4.92 | fool 59%, race 38%, payback 2% | 2.0 | 0.0 | 1.0 | 0.46 | 5 | 0.55 | 11.4 | 0.85 | 0.19 | 0.04 | 0.34 |
| hothead | 13 | 2.52 | race 70%, keep_lead 16%, catch_up 7% | 2.5 | 0.1 | 1.0 | 0.49 | 9 | 0.35 | 13.7 | 0.43 | 0.10 | 0.15 | 0.26 |
| newcomer | 18 | 1.64 | careful 86%, race 10%, watch 2% | 3.0 | 0.0 | 1.7 | 0.33 | 18 | 1.00 | 10.4 | 0.25 | 0.01 | 0.02 | 0.15 |
| safe | 21 | 1.78 | careful 85%, keep_lead 13%, watch 1% | 3.4 | 0.0 | 1.3 | 0.33 | 8 | 1.00 | 11.1 | 0.21 | 0.01 | 0.02 | 0.27 |
| troll | 12 | 0.49 | mess 98%, payback 2%, promote 0% | 2.6 | 0.1 | 1.2 | 0.33 | 5 | 0.26 | 10.6 | 0.97 | 0.36 | 0.09 | 0.26 |
| winner | 22 | 0.93 | race 91%, keep_lead 3%, catch_up 3% | 4.9 | 0.0 | 1.2 | 0.38 | 6 | 0.43 | 11.0 | 0.29 | 0.11 | 0.13 | 0.25 |

- why the intents changed: time 1030, took_lead 304, next_part 275, fell_last 272, new_section 227, seen 129, knocked 118, fell 71, pad 48, put_down 1
- went for the race leader (gang-ups): troll 23, winner 82

### Promotion pads (measured)

- off_time 6, off_used 42, pad_go 48, promotion 42
