# sk-mr44 (match): measured, not verified

- Queue note: the same, a second fresh seed
- Bot code: bot-cloud 2ca201c82ee8; game build main 8a3d849c.
- Args: --instances 6 --matches 1 --batches 2 --batches 2 --seed 49800 --extra=-botWayPartial -botTeamSize 5
- Run tag on the PC: cq_sk-mr44
- Code taken in: 1 files changed from the last batch: Tools/BotPlay/people_gates.py
- Bot DLL: a8589e215451a6fe (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-20 19:55 KST after 26 min wall; runner exit 0.
- Batches: batch 0: exit 0, 761 s; batch 1: exit 0, 778 s
- Mini-games: 48 done, 0 late (stand-in). MgBells 8 (median 49 s), MgCapstan 10 (median 55 s), MgCheckBlock 4 (median 62 s), MgCheckmate 2 (median 41 s), MgDrawbridge 8 (median 51 s), MgEnPassant 6 (median 62 s), MgKingEscort 2 (median 75 s), MgKnightPads 2 (median 78 s), MgPaint 6 (median 67 s)

# Game-test report: 12 logs, 12 matches

Match ends: {'crown': 12}; match time median 613 s; crown wins white 9, black 3.

| section | crossings | time median / p90 s | falls a bot (novice / average / good) | worst beats (falls) | rescues | rescue hot spots | stood still at | slow sections |
|---|---|---|---|---|---|---|---|---|
| 왕실 옷방 | 10 | 212 / 401 | 3.75 / 5.70 / 6.17 | ③ 재단 가위 41, ⑥ 예복 걸이 2 36, ⑤ 다림판 30 | fall_loop 4 | (2, 34, 644) x3, (0, 35, 624) x1 | (0, 34, 644) x2, (8, 29, 520) x1, (0, 34, 634) x1 | 0 |
| 왕실 천문대 (회색 상자) | 5 | 127 / 162 | 5.50 / 3.50 / 2.25 | 1 북두칠성 손잡이 15, 3 대천구 8, 4 카시오페이아 7 | no_progress 1 fall_loop 1 | (-10, 24, 390) x1, (-8, 25, 382) x1 | (-12, 23, 384) x2, (-10, 24, 384) x1, (-16, 23, 382) x1 | 0 |
| 대계단 현관홀 | 50 | 191 / 252 | 2.70 / 2.62 / 3.57 | 3 휘어 오르는 계단과 떠 있는 발판 100, 2 중앙 계단참 샹들리에 낙하 21, 5 왕실 단과 유리 징검다리 17 | fall_loop 4 | (-2, 22, 344) x1, (6, 15, 314) x1, (-2, 22, 346) x1 | (6, 11, 250) x2, (0, 11, 258) x1, (4, 4, 218) x1 | 0 |
| 왕실 수로 정원 | 80 | 174 / 266 | 2.94 / 1.53 / 1.38 | 6 보트 건너기 89, 3 출렁 발판과 지름길 35, 2 물기둥 수로길 15 | no_progress 6 | (30, 4, 72) x2, (32, 4, 76) x1, (28, 5, 82) x1 | (28, 4, 76) x7, (28, 4, 72) x7, (28, 4, 78) x6 | 0 |
| 대연회장 | 70 | 195 / 250 | 0.57 / 1.24 / 1.45 | 4 왈츠 73, 5 팀파니 9 | no_progress 3 fall_loop 3 | (14, 9, 304) x2, (-2, 27, 268) x1, (-2, 23, 204) x1 | (2, 20, 240) x3, (14, 9, 304) x2, (-28, 17, 200) x2 | 0 |
| 왕실 금고실 | 21 | 133 / 161 | 0.00 / 0.88 / 0.25 | 3 서랍과 바람 10, 5 체스 함정판 3, 1 금화 더미와 보석 2 | - | - | (4, 29, 496) x1 | 0 |
| 왕실 마차뜰 | 40 | 148 / 163 | 0.12 / 0.36 / 0.00 | 2 운하 · 대형 물레방아 5, 3 왕실 하역 창고 · 물레방아 4 | - | - | (0, 0, 136) x2, (-6, 1, 108) x1, (4, 0, 98) x1 | 0 |
| 국왕 작전실 | 15 | 54 / 93 | 0.00 / 0.06 / 0.00 | 아래층 · 돌아가는 계단 1 | no_progress 3 | (-2, 25, 420) x1, (0, 19, 338) x1, (0, 19, 330) x1 | (-14, 15, 386) x3, (-12, 15, 386) x2, (-14, 19, 386) x2 | 0 |
| 왕의 서재 | 15 | 145 / 166 | 0.00 / 0.00 / 0.10 | 2 도장 탁자 1 | - | - | (0, 18, 548) x1, (-10, 21, 590) x1, (-2, 18, 468) x1 | 0 |
| 국왕 침실 | 20 | 45 / 73 | 0.00 / 0.00 / 0.00 | - | - | - | (8, 19, 296) x1 | 0 |
| 국왕 알현실 E · 왕좌 계단 | 0 | 0 / 0 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 정문 쇠살문 누각 | 50 | 37 / 74 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 대무도회장 | 30 | 33 / 64 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 국왕 체스 홀 | 10 | 36 / 53 | 0.00 / 0.00 / 0.00 | - | no_progress 1 | (0, 24, 358) x1 | (0, 24, 358) x2 | 0 |
| 왕궁 세탁장 | 10 | 43 / 84 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 해자 도개교 | 40 | 41 / 61 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 왕의 행차 회랑 | 10 | 53 / 84 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 왕궁 서고 | 40 | 42 / 58 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 정문 의장 광장 | 30 | 52 / 79 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |

## Errors the game threw (grouped)

- 5 x Error: [대계단 홀] 계단 카펫 텍스처(Resources/PawnRushGrandStairHall/HallCarpet.png)를 불러오지 못했습니다
- 1 x Error: Destroying components immediately is not permitted during physics trigger/contact, animation event callbacks, rendering 
- 1 x Exception: IndexOutOfRangeException: Index was outside the bounds of the array.

## Why bots stood still (rescues, measured)

### 대연회장: 6 rescues
- **(14, 9, 304)** no_progress 2
  - intent: 기다리기 x1, 길로 돌아가기 x1; state: Active x2; along/route: 89/298 90/298
  - last way line: way_quiet.why=no_plan x2
  - in the 30 s before: way_back.how=climb x2, way_idle.why=no_way x2, way_quiet.why=no_plan x2
  - one bot, its last lines (s before the rescue): -25 way_back.how=climb (d 0.4, up 2.2) > -22 way_quiet.why=no_plan (v 1000000, mv 1) > -20 way_idle.why=no_way (v 1000000) > -20 way_back.how=climb (d 0.4, up 2.2) > -15 way_back.how=climb (d 0.5, up 2.2) > -12 way_quiet.why=no_plan (v 1000000, mv 1) > -10 way_back.how=climb (d 0.4, up 2.2) > -7 way_idle.why=no_way (v 1000000) > -5 way_back.how=climb (d 0.4, up 2.2) > -2 way_quiet.why=no_plan (v 1000000, mv 1)
- **(-2, 27, 268)** fall_loop 1
  - intent: 살펴보기 x1; state: Active x1; along/route: 186/298
  - last way line: way_land.why=rope_off x1
  - in the 30 s before: way_land.why=climb x1, way_rope.what=early x1, way_land.why=rope_off x1, way_rope.what=off x1, way_rope.what=take x1, way_leap.why=rope x1
  - one bot, its last lines (s before the rescue): -36 way_climb (sta 0.62) > -34 way_land.why=climb > -31 way_leap.why=climb > -31 way_climb.what=leap (sta 0.79) > -28 way_land.why=climb > -6 way_rope.what=early > -5 way_leap.why=rope > -5 way_rope.what=take > -2 way_rope.what=off > -2 way_land.why=rope_off
- **(-2, 23, 204)** fall_loop 1
  - intent: 공중에서 방향 잡기 x1; state: Active x1; along/route: 182/298
  - last way line: way_miss.why=rope x1
  - in the 30 s before: way_land.why=climb x1, way_rope.what=queue x1, way_rope.what=turn x1, way_leap.why=climb x1, way_rope.what=early x1, way_climb.what=leap x1
  - one bot, its last lines (s before the rescue): -26 way_leap.why=climb > -26 way_climb.what=leap (sta 0.68) > -24 way_land.why=climb > -14 way_rope.what=early > -14 way_rope.what=queue > -8 way_rope.what=turn > -8 way_rope.what=back > -3 way_leap.why=rope > -3 way_rope.what=take > -0 way_miss.why=rope

### 왕실 수로 정원: 6 rescues
- **(30, 4, 72)** no_progress 2
  - intent: 장애물 기다리기 x1, 다음 구간으로 x1; state: Active x2; along/route: 171/259 173/259
  - last way line: none x2
  - in the 30 s before: 
  - one bot, its last lines (s before the rescue): -60 way_land.why=swept > -59 way_hit (sta 0.91) > -57 way_revenge_roll.on=W4 (d 3.6) > -54 way_social.on=W5 (d 2.4) > -54 way_social_end.why=dived > -50 way_social.on=W1 (d 2.6) > -50 way_social_end.why=dived > -49 way_hit (sta 0.6) > -47 way_revenge_roll.on=W5 (d 2.1)
- **(32, 4, 76)** no_progress 1
  - intent: 일어나기 x1; state: GettingUp x1; along/route: 175/259
  - last way line: way_quiet.why=walking x1
  - in the 30 s before: way_quiet.why=walking x1
  - one bot, its last lines (s before the rescue): -47 way_social.on=W1 (d 1.2) > -47 way_social_grab.on=W1 > -46 way_social_end.why=threw > -39 way_social.on=W5 (d 1.6) > -39 way_social_grab.on=W5 > -38 way_social_end.why=threw > -23 way_quiet.why=walking (v 37.6, mv 1)
- **(28, 5, 82)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 170/259
  - last way line: way_revenge_roll.on=W4 x1
  - in the 30 s before: way_hit x1, way_miss.why=swept x1, way_revenge_roll.on=W4 x1, way_leap.why=swept x1, way_revenge_roll.on=W2 x1, way_land.why=swept x1
  - one bot, its last lines (s before the rescue): -22 way_revenge_roll.on=W2 (d 0.3) > -21 way_leap.why=swept > -20 way_land.why=swept > -20 way_miss.why=swept > -19 way_hit (sta 0.36) > -18 way_revenge_roll.on=W4 (d 1.3) > -17 way_leap.why=swept > -17 way_land.why=swept > -10 way_hit (sta 0.31) > -10 way_revenge_roll.on=W4 (d 1.7)

### 대계단 현관홀: 4 rescues
- **(-2, 22, 344)** fall_loop 1
  - intent: 넘어짐 x1; state: Ragdoll x1; along/route: 220/303
  - last way line: way_land.why=dive x1
  - in the 30 s before: way_land.why=board x1, way_leap.why=ride x1, way_leap.why=throw x1, way_land.why=dive x1, way_land.why=ride x1, way_leap.why=dive x1
  - one bot, its last lines (s before the rescue): -23 way_leap.why=board > -22 way_land.why=board > -22 way_fumble.why=ride > -21 way_land.why=ride > -16 way_leap.why=throw > -14 way_land.why=throw > -13 way_leap.why=dive > -12 way_land.why=dive > -10 way_leap.why=dive > -8 way_land.why=dive
- **(6, 15, 314)** fall_loop 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 52/303
  - last way line: way_cancel.why=late x1
  - in the 30 s before: way_cancel.why=late x1, way_hit x1, way_leap.why=swept x1, way_lost.why=off_map x1, way_land.why=swept x1, way_fumble.why=over x1
  - one bot, its last lines (s before the rescue): -25 way_hit (sta 1) > -18 way_hit (sta 1) > -16 fall > -16 way_lost.why=off_map > -14 way_leap.why=swept > -14 way_hit (sta 0.94) > -12 way_leap.why=swept > -11 way_land.why=swept > -8 way_fumble.why=over > -7 way_cancel.why=late
- **(-2, 22, 346)** fall_loop 1
  - intent: 공중에서 방향 잡기 x1; state: Active x1; along/route: 209/303
  - last way line: way_quiet.why=no_plan x1
  - in the 30 s before: way_quiet.why=no_plan x1, way_idle.why= x1
  - one bot, its last lines (s before the rescue): -46 way_quiet.why=no_plan (v -1, mv 1) > -40 way_idle.why= (v -1) > -36 way_quiet.why=no_plan (v -1, mv 1) > -32 way_idle.why= (v -1) > -26 way_quiet.why=no_plan (v -1, mv 1) > -24 way_idle.why= (v -1) > -16 way_quiet.why=no_plan (v -1, mv 1) > -16 way_idle.why= (v -1) > -8 way_idle.why= (v -1) > -6 way_quiet.why=no_plan (v -1, mv 1)

### 왕실 옷방: 4 rescues
- **(2, 34, 644)** fall_loop 3
  - intent: 넘어짐 x1, 예복 기다리기 x1, 예복 타고 오르기 x1; state: Active x2, Ragdoll x1; along/route: 168/191 169/191 171/191
  - last way line: way_robe.what=pick x3
  - in the 30 s before: way_hit x3, way_robe.what=pick x3, way_robe.what=miss x3, way_robe.what=start x3, way_robe.what=took x2, way_lost.why=off_map x2
  - one bot, its last lines (s before the rescue): -10 way_robe.what=pick (in_s 4.6) > -6 way_robe.what=took (sta 1) > -6 way_hit (sta 1) > -5 way_revenge_roll.on=B1 (d 0.8) > -5 way_robe.what=start > -5 way_robe.what=pick (in_s 2.8) > -4 way_hit (sta 1) > -3 way_revenge_roll.on=B1 (d 2.7) > -2 way_robe.what=start > -2 way_robe.what=pick (in_s 3.5)
- **(0, 35, 624)** fall_loop 1
  - intent: 공중에서 방향 잡기 x1; state: Active x1; along/route: 156/191
  - last way line: way_land.why=ride x1
  - in the 30 s before: way_leap.why=ride x1, way_cancel.why=step_late x1, way_hit x1, way_land.why=ride x1, way_lost.why=off_map x1, way_land.why=board x1
  - one bot, its last lines (s before the rescue): -11 way_hit (sta 1) > -9 fall > -8 way_lost.why=off_map > -6 way_land.why=board > -5 way_land.why=ride > -4 way_land.why=ride > -4 way_hit (sta 0.99) > -2 way_land.why=board > -1 way_land.why=ride > -0 way_land.why=ride

### 국왕 작전실: 3 rescues
- **(-2, 25, 420)** no_progress 1
  - intent: 건너뛰기 x1; state: Active x1; along/route: 39/54
  - last way line: way_quiet.why=leap_jump x1
  - in the 30 s before: way_quiet.why=leap_jump x1, way_idle.why= x1, way_quiet.why=walking x1
  - one bot, its last lines (s before the rescue): -46 way_idle.why= (v 9.84) > -44 way_link_loop.link=1021 > -44 way_quiet.why=leap_jump (v 9.8, mv 1) > -34 way_quiet.why=leap_jump (v 5.7, mv 1) > -29 way_idle.why= (v 5.69) > -24 way_quiet.why=leap_jump (v 5.7, mv 1) > -21 way_idle.why= (v 5.69) > -14 way_quiet.why=walking (v 5.9, mv 0) > -3 way_idle.why= (v 5.69) > -1 way_quiet.why=leap_jump (v 5.7, mv 1)
- **(0, 19, 338)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 6/54
  - last way line: way_ride.what=ride x1
  - in the 30 s before: way_back x1, way_quiet.why=leap_climb x1, way_ride.what=board x1, way_idle.why= x1, way_trust.what=route x1, way_back_end x1
  - one bot, its last lines (s before the rescue): -32 way_idle.why= (v 102.02) > -28 way_quiet.why=leap_climb (v 102, mv 1) > -24 way_idle.why= (v 103.68) > -23 way_cancel.why=no_leap > -23 way_trust.what=route (v 103.7) > -23 way_partial_route (v 103.7) > -23 way_back (v 13.2) > -5 way_back_end > -5 way_ride.what=board > -4 way_ride.what=ride
- **(0, 19, 330)** no_progress 1
  - intent: 살펴보기 x1; state: Active x1; along/route: 10/54
  - last way line: way_ride.what=ride x1
  - in the 30 s before: way_ride.what=wait x1, way_ride.what=board x1, way_back_end x1, way_ride.what=ride x1, way_trust.what=again x1
  - one bot, its last lines (s before the rescue): -35 way_miss.why=climb > -35 way_trust.what=route (v 105.8) > -35 way_partial_route (v 105.8) > -35 way_back (v 13.2) > -18 way_back_end > -18 way_ride.what=board > -18 way_ride.what=wait > -5 way_trust.what=again (v 77.2) > -4 way_ride.what=board > -2 way_ride.what=ride

### 왕실 천문대 (회색 상자): 2 rescues
- **(-10, 24, 390)** no_progress 1
  - intent: 넘어짐 x1; state: Ragdoll x1; along/route: 81/206
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1, way_revenge_roll.on=W2 x1
  - one bot, its last lines (s before the rescue): -51 way_social.on=W5 (d 3.4) > -51 way_social_end.why=target_down > -47 way_hit (sta 0.84) > -41 way_hit (sta 0.89) > -27 way_hit (sta 1) > -25 way_revenge_roll.on=W2 (d 3) > -17 way_hit (sta 0.97) > -15 way_revenge_roll.on=W2 (d 2.4) > -7 way_hit (sta 1) > -2 way_hit (sta 0.63)
- **(-8, 25, 382)** fall_loop 1
  - intent: 장애물 기다리기 x1; state: Active x1; along/route: 90/206
  - last way line: way_revenge_roll.on=B1 x1
  - in the 30 s before: way_hit x1, way_revenge_roll.on=B4 x1, way_revenge_roll.on=B1 x1, fall x1
  - one bot, its last lines (s before the rescue): -29 way_hit (sta 1) > -27 way_revenge_roll.on=B4 (d 2.8) > -24 way_hit (sta 0.75) > -21 fall > -20 way_revenge_roll.on=B1 (d 15.2) > -13 way_hit (sta 0.99) > -9 way_hit (sta 0.82) > -7 way_revenge_roll.on=B1 (d 4) > -4 way_hit (sta 0.47) > -2 way_revenge_roll.on=B1 (d 9)


## People layer: dives and their gates (measured)

| skill | bots | live min | dives a min | due a min | went % | state | slow | breath | busy | ahead | turn | floor | edge | lane | social starts a min | shoves a min |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| novice | 24 | 240 | 7.6 | 134.2 | 6 | 20% | 17% | 0% | 30% | 9% | 5% | 9% | 4% | 2% | 0.60 | 0.27 |
| average | 60 | 586 | 10.0 | 145.4 | 7 | 21% | 14% | 0% | 31% | 8% | 6% | 9% | 4% | 2% | 0.97 | 0.40 |
| good | 36 | 351 | 11.1 | 148.9 | 7 | 22% | 13% | 1% | 32% | 7% | 6% | 9% | 4% | 2% | 0.90 | 0.38 |

- hop_busy by part: off 42%, deck 0%, leap 39%, hold 0%, rest 1%, board 18%, other 0%
- social thinks 144988: stopped at state 23%, calm 39%, brawl 2%, cool 4%, budget 0%, none 28%, far 3%, roll 2%; acts 1027
- not calm, by why (WayPilot.CalmWhy): off_map 30%, leap 31%, rest 0%, board 11%, edge 18%, not_quiet 9%

### Falls after another bot put it down (6 s before; measured)

| section | falls | after a foe | after a teammate |
|---|---|---|---|
| 대계단 현관홀 | 145 | 2 | 0 |
| 왕실 수로 정원 | 141 | 2 | 0 |
| 왕실 옷방 | 109 | 0 | 0 |
| 대연회장 | 82 | 0 | 0 |
| 왕실 천문대 (회색 상자) | 34 | 2 | 0 |
| 왕실 금고실 | 16 | 0 | 0 |
| 왕실 마차뜰 | 9 | 0 | 0 |
| 국왕 작전실 | 1 | 0 | 0 |
| 왕의 서재 | 1 | 0 | 0 |

### Falls: the faller's last way line in the 3 s before, worst beats (measured)

- **대계단 현관홀 / 3 휘어 오르는 계단과 떠 있는 발판** 100: nothing 51, way_land.throw 13, way_leap.jump 13, way_hit 6, way_leap.throw 5, way_lost.off_map 3
- **왕실 수로 정원 / 6 보트 건너기** 89: way_leap.board 32, way_lost.off_map 15, way_leap.ride 10, way_stuck 10, way_bail 4, way_cancel.late 4
- **대연회장 / 4 왈츠** 73: nothing 22, way_rope 21, way_hit 7, way_land.rope_off 6, way_leap.board 4, way_bail 2
- **왕실 옷방 / ③ 재단 가위** 41: nothing 26, way_leap.ride 5, way_land.board 4, way_land.ride 4, way_fumble.ride 2
- **왕실 옷방 / ⑥ 예복 걸이 2** 36: nothing 25, way_robe 5, way_hit 5, way_revenge_roll 1
- **왕실 수로 정원 / 3 출렁 발판과 지름길** 35: way_hit 14, way_leap.ride 8, way_leap.board 6, nothing 5, way_miss.ride 2

### The look of a person (measured; JY 12-20: no dead stops, moves not mechanical, flight)

| skill | bots | still s a min (out of queues) | of it waiting on the plan | by an edge | before a jump | lost (no way) | steps a min | looks round a min | hops a min | flights a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 24 | 5.5 | 1.3 | 2.7 | 0.0 | 0.0 | 0.5 | 0.6 | 0.2 | 0.75 |
| average | 60 | 5.8 | 1.2 | 2.1 | 0.0 | 0.0 | 1.0 | 0.9 | 0.3 | 0.66 |
| good | 36 | 4.9 | 1.0 | 1.7 | 0.0 | 0.0 | 0.9 | 1.0 | 0.3 | 0.64 |

By style. Turn = degrees turned for every 10 m walked on open floor (a ruler line is 0); pace spread = the spread of walking speed against its mean; near a foe = seconds a minute within 2.5 m of an opponent; social acts a minute by kind.

| style | bots | turn / 10 m | pace spread | near a foe s/min | flights /min | hunts | shoves | toys | revenge | grudge/feud | rescues |
|---|---|---|---|---|---|---|---|---|---|---|---|
| careful | 36 | 231 | 0.43 | 11.7 | 1.29 | 0.02 | 0.34 | 0.01 | 0.30 | 0.13 | 0.14 |
| rusher | 40 | 229 | 0.41 | 10.9 | 0.63 | 0.08 | 0.43 | 0.02 | 0.17 | 0.11 | 0.08 |
| troublemaker | 44 | 228 | 0.40 | 11.1 | 0.22 | 0.23 | 0.60 | 0.04 | 0.20 | 0.11 | 0.08 |

### Play types (-botMind, docs/play-types.md; measured)

Per a live minute. Intents: the three it spent most time on. Still without a reason: dead still, not waiting on the plan, not by an edge, not watching. Social acts from way_social.

| type | bots | intent changes /min | top intents (share of time) | still no reason s/min | of it lost (no way) | still with a reason s/min | falls /min | fumbled timed goes % | flights /min | near a foe s/min | shoves | hunts | paybacks | revenge |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| follower | 14 | 3.43 | follow 48%, race 24%, keep_lead 20% | 2.2 | 0.1 | 1.8 | 0.40 | 6 | 0.63 | 12.2 | 0.56 | 0.03 | 0.02 | 0.22 |
| goof | 18 | 5.37 | fool 57%, race 40%, payback 2% | 0.8 | 0.0 | 0.9 | 0.67 | 5 | 0.67 | 11.6 | 0.85 | 0.25 | 0.03 | 0.28 |
| hothead | 11 | 2.16 | race 63%, keep_lead 21%, catch_up 12% | 3.3 | 0.0 | 0.8 | 0.32 | 10 | 0.20 | 11.4 | 0.38 | 0.18 | 0.08 | 0.21 |
| newcomer | 26 | 1.48 | careful 89%, race 8%, watch 2% | 0.8 | 0.0 | 1.9 | 0.48 | 18 | 1.02 | 11.1 | 0.26 | 0.06 | 0.01 | 0.18 |
| safe | 13 | 1.34 | careful 91%, keep_lead 8%, watch 1% | 1.5 | 0.0 | 1.1 | 0.47 | 8 | 1.31 | 12.9 | 0.20 | 0.00 | 0.03 | 0.32 |
| troll | 14 | 0.43 | mess 98%, payback 2%, promote 0% | 2.7 | 0.0 | 1.2 | 0.49 | 5 | 0.21 | 10.8 | 0.84 | 0.19 | 0.14 | 0.23 |
| winner | 24 | 0.93 | race 91%, catch_up 5%, keep_lead 2% | 2.0 | 0.0 | 1.6 | 0.47 | 6 | 0.42 | 9.7 | 0.30 | 0.10 | 0.13 | 0.17 |

- why the intents changed: time 954, fell_last 329, next_part 296, took_lead 245, new_section 207, seen 121, fell 85, knocked 76, pad 48
- went for the race leader (gang-ups): troll 44, winner 73

### Promotion pads (measured)

- off_time 12, off_used 36, pad_go 48, promotion 36
