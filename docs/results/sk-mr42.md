# sk-mr42 (match): measured, not verified

- Queue note: the same, a second fresh seed
- Bot code: bot-cloud 39659e42b7f0; game build main 8a3d849c.
- Args: --instances 6 --matches 1 --batches 2 --batches 2 --seed 49600 --extra=-botWayPartial -botTeamSize 5
- Run tag on the PC: cq_sk-mr42
- Code taken in: 1 files changed from the last batch: Assets/Scripts/BotPlay/SmartBot.Eyes.cs
- Bot DLL: 028b674a0c420542 (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-20 15:44 KST after 27 min wall; runner exit 0.
- Batches: batch 0: exit 0, 983 s; batch 1: exit 0, 664 s
- Mini-games: 45 done, 0 late (stand-in). MgBells 2 (median 58 s), MgCapstan 8 (median 45 s), MgCheckBlock 2 (median 54 s), MgCheckmate 4 (median 33 s), MgDrawbridge 6 (median 52 s), MgEnPassant 4 (median 60 s), MgKnightPads 3 (median 32 s), MgPaint 10 (median 73 s), MgPlanks 6 (median 64 s)

# Game-test report: 12 logs, 12 matches

Match ends: {'crown': 11, 'timeout': 1}; match time median 614 s.

| section | crossings | time median / p90 s | falls a bot (novice / average / good) | worst beats (falls) | rescues | rescue hot spots | stood still at | slow sections |
|---|---|---|---|---|---|---|---|---|
| 왕실 옷방 | 10 | 328 / 420 | 9.75 / 8.25 / 7.88 | ③ 재단 가위 118, ⑤ 다림판 47, ⑥ 예복 걸이 2 34 | fall_loop 6 no_progress 5 | (2, 31, 482) x3, (4, 23, 432) x2, (-8, 21, 330) x2 | (4, 23, 432) x3, (-2, 21, 328) x2, (-8, 21, 330) x2 | 0 |
| 대계단 현관홀 | 48 | 195 / 243 | 3.88 / 3.25 / 4.19 | 3 휘어 오르는 계단과 떠 있는 발판 129, 5 왕실 단과 유리 징검다리 24, 2 중앙 계단참 샹들리에 낙하 17 | fall_loop 3 | (24, 12, 276) x1, (-10, 17, 282) x1, (-6, 17, 280) x1 | (2, 18, 280) x2, (24, 12, 280) x2, (8, 11, 252) x1 | 0 |
| 왕실 수로 정원 | 60 | 165 / 245 | 1.90 / 1.43 / 1.65 | 6 보트 건너기 57, 3 출렁 발판과 지름길 27, 2 물기둥 수로길 9 | no_progress 3 fall_loop 1 | (-28, 1, 50) x1, (28, 4, 70) x1, (32, 4, 74) x1 | (28, 4, 76) x4, (28, 4, 74) x4, (28, 4, 72) x4 | 0 |
| 왕실 천문대 (회색 상자) | 4 | 133 / 137 | 4.00 / 1.00 / 1.00 | 1 북두칠성 손잡이 13, 3 대천구 3, 4 카시오페이아 1 | no_progress 1 | (-8, 23, 488) x1 | (-6, 24, 492) x2, (-6, 24, 476) x1, (-2, 26, 482) x1 | 0 |
| 대연회장 | 94 | 197 / 240 | 0.88 / 1.35 / 1.06 | 4 왈츠 99, 5 팀파니 13, 6 초콜릿 분수 1 | no_progress 4 fall_loop 3 | (-2, 27, 268) x1, (-2, 26, 276) x1, (4, 26, 278) x1 | (2, 27, 268) x4, (2, 21, 228) x3, (-28, 24, 262) x2 | 0 |
| 보수 중인 동관 | 36 | 41 / 73 | 0.33 / 0.56 / 1.08 | 보수 중인 동관 25 | - | - | - | 0 |
| 왕실 금고실 | 8 | 126 / 135 | 0.00 / 0.83 / 0.75 | 3 서랍과 바람 4, 5 체스 함정판 4 | - | - | - | 0 |
| 왕실 마차뜰 | 84 | 147 / 165 | 0.14 / 0.48 / 0.43 | 2 운하 · 대형 물레방아 23, 3 왕실 하역 창고 · 물레방아 11 | - | - | (0, 0, 136) x8, (2, 0, 148) x4, (0, 0, 102) x3 | 0 |
| 왕의 서재 | 33 | 148 / 173 | 0.12 / 0.12 / 0.12 | 2 도장 탁자 3, 6 거인 체스판 2, 1 차원문 · 출발 탁자 1 | - | - | (-10, 22, 700) x2, (-2, 24, 466) x1, (-10, 23, 562) x1 | 0 |
| 정문 의장 광장 | 60 | 56 / 98 | 0.00 / 0.00 / 0.00 | - | - | - | (-2, 8, 230) x1 | 0 |
| 왕궁 서고 | 12 | 39 / 51 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 국왕 침실 | 12 | 39 / 52 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 국왕 체스 홀 | 24 | 26 / 42 | 0.00 / 0.00 / 0.00 | - | - | - | (12, 22, 460) x1 | 0 |
| 국왕 알현실 E · 왕좌 계단 | 0 | 0 / 0 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 대무도회장 | 24 | 42 / 67 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 국왕 작전실 | 28 | 40 / 44 | 0.00 / 0.00 / 0.00 | - | - | - | (-14, 15, 386) x2, (2, 25, 420) x1, (-12, 24, 386) x1 | 0 |
| 정문 쇠살문 누각 | 48 | 40 / 61 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 해자 도개교 | 36 | 44 / 57 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 왕궁 세탁장 | 33 | 55 / 164 | 0.00 / 0.00 / 0.00 | - | no_progress 4 | (-12, 17, 392) x1, (16, 18, 388) x1, (-16, 20, 390) x1 | (-12, 18, 396) x1, (-14, 18, 390) x1, (-12, 18, 392) x1 | 0 |

## Errors the game threw (grouped)

- 4 x Error: [대계단 홀] 계단 카펫 텍스처(Resources/PawnRushGrandStairHall/HallCarpet.png)를 불러오지 못했습니다

## Why bots stood still (rescues, measured)

### 왕실 옷방: 11 rescues
- **(2, 31, 482)** fall_loop 3
  - intent: 다음 구간으로 x2, 일어나기 x1; state: Active x2, Ragdoll x1; along/route: 168/191 170/191 168/191
  - last way line: way_robe.what=pick x2, way_robe.what=wait_pick x1
  - in the 30 s before: way_robe.what=pick x3, way_robe.what=start x3, way_robe.what=miss x3, way_hit x3, way_lost.why=off_map x2, fall x2
  - one bot, its last lines (s before the rescue): -13 way_robe.what=start > -13 way_robe.what=pick (in_s 0.9) > -12 way_robe.what=took (sta 1) > -11 way_robe.what=top > -8 fall > -7 way_lost.why=off_map > -6 way_social.on=W2 (d 2.9) > -6 way_social_end.why=dived > -4 way_robe.what=start > -4 way_robe.what=pick (in_s 4.4)
- **(4, 23, 432)** no_progress 2
  - intent: 다음 구간으로 x1, 복수하러 가기 x1; state: Active x2; along/route: 18/191 18/191
  - last way line: way_link_loop.link=11491 x1, way_quiet.why=walking x1
  - in the 30 s before: way_link_loop.link=11492 x2, way_land.why=climb x2, way_climb x2, way_link_loop.link=11491 x1, way_quiet.why=leap_climb x1, way_link_loop.link=11493 x1
  - one bot, its last lines (s before the rescue): -12 way_land.why=climb > -11 way_climb (sta 0.51) > -10 way_hit (sta 0.26) > -10 way_revenge_roll.on=B5 (d 1.3) > -9 way_quiet.why=leap_climb (v 112.8, mv 0.63) > -7 way_climb (sta 0.81) > -6 way_land.why=climb > -4 way_climb (sta 0.63) > -3 way_land.why=climb > -1 way_link_loop.link=11491
- **(-8, 21, 330)** no_progress 2
  - intent: 기어오르기 x1, 잡혀서 버둥대기 x1; state: Active x2; along/route: 12/191 12/191
  - last way line: way_social_end.why=threw x1, way_quiet.why=walking x1
  - in the 30 s before: way_social.on=W1 x1, way_social_end.why=threw x1, way_miss.why=climb x1, way_cancel.why=no_hold x1, way_social_grab.on=W1 x1, way_quiet.why=walking x1
  - one bot, its last lines (s before the rescue): -37 way_hit (sta 0.91) > -35 way_revenge_roll.on=W5 (d 0.9) > -33 way_hit (sta 1) > -33 way_walk_off > -33 way_revenge_roll.on=W5 (d 1.4) > -29 way_miss.why=climb > -29 way_cancel.why=no_hold > -28 way_social.on=W1 (d 0.9) > -28 way_social_grab.on=W1 > -27 way_social_end.why=threw

### 대연회장: 7 rescues
- **(-2, 27, 268)** fall_loop 1
  - intent: 건너뛰기 준비 x1; state: Active x1; along/route: 180/298
  - last way line: way_rope.what=back x1
  - in the 30 s before: way_leap.why=rope x1, way_rope.what=take x1, way_land.why=climb x1, way_rope.what=turn x1, way_rope.what=back x1, way_land.why=rope_off x1
  - one bot, its last lines (s before the rescue): -15 way_rope.what=early > -15 way_rope.what=back > -11 way_leap.why=rope > -11 way_rope.what=take > -9 way_rope.what=off > -8 way_land.why=rope_off > -6 way_rope.what=early > -6 way_rope.what=queue > -1 way_rope.what=turn > -1 way_rope.what=back
- **(-2, 26, 276)** fall_loop 1
  - intent: 건너뛰기 x1; state: Active x1; along/route: 181/298
  - last way line: way_land.why=rope_off x1
  - in the 30 s before: way_leap.why=rope x1, way_climb.what=leap x1, way_rope.what=take x1, way_leap.why=climb x1, way_land.why=climb x1, way_rope.what=turn x1
  - one bot, its last lines (s before the rescue): -13 way_rope.what=take > -10 way_rope.what=off > -10 way_land.why=rope_off > -8 way_rope.what=early > -8 way_rope.what=queue > -6 way_rope.what=turn > -3 way_leap.why=rope > -3 way_rope.what=take > -0 way_rope.what=off > -0 way_land.why=rope_off
- **(4, 26, 278)** no_progress 1
  - intent: 살펴보기 x1; state: Active x1; along/route: 196/298
  - last way line: way_rope.what=back x1
  - in the 30 s before: way_leap.why=rope x1, way_rope.what=take x1, way_rope.what=next x1, way_rope.what=back x1, way_land.why=rope_off x1, way_rope.what=early x1
  - one bot, its last lines (s before the rescue): -17 way_rope.what=off > -16 way_land.why=rope_off > -14 way_rope.what=early > -14 way_rope.what=back > -9 way_leap.why=rope > -9 way_rope.what=take > -7 way_rope.what=off > -6 way_land.why=rope_off > -5 way_rope.what=next > -5 way_rope.what=back

### 왕궁 세탁장: 4 rescues
- **(-12, 17, 392)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 55/81
  - last way line: none x1
  - in the 30 s before: 
- **(16, 18, 388)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 34/81
  - last way line: none x1
  - in the 30 s before: 
- **(-16, 20, 390)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 34/81
  - last way line: none x1
  - in the 30 s before: 
  - one bot, its last lines (s before the rescue): -35 way_route_quiet.why=no_eyes_route

### 왕실 수로 정원: 4 rescues
- **(-28, 1, 50)** fall_loop 1
  - intent: 공중에서 방향 잡기 x1; state: Active x1; along/route: 32/259
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1, fall x1
  - one bot, its last lines (s before the rescue): -40 way_miss.why=over > -39 way_cancel.why=late > -38 way_leap.why=over > -38 way_land.why=over > -38 way_miss.why=over > -35 way_leap.why=over > -35 way_land.why=over > -35 way_miss.why=over > -13 way_hit (sta 0.82) > -12 fall
- **(28, 4, 70)** no_progress 1
  - intent: 일어나기 x1; state: Ragdoll x1; along/route: 170/259
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1
  - one bot, its last lines (s before the rescue): -57 way_hit (sta 0.96) > -55 way_revenge_roll.on=B2 (d 2.3) > -55 way_social.on=B2 (d 1.5) > -51 way_social_end.why=dived > -51 way_social.on=B2 (d 1.1) > -45 way_social_end.why=time > -13 way_hit (sta 0.98)
- **(32, 4, 74)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 172/259
  - last way line: none x1
  - in the 30 s before: 
  - one bot, its last lines (s before the rescue): -56 way_social.on=B1 (d 0.9) > -56 way_social_grab.on=B1 > -54 way_social_end.why=threw > -53 way_hit (sta 0.87) > -52 way_revenge_roll.on=B2 (d 4) > -51 way_social.on=B5 (d 1.6) > -49 way_social_end.why=time > -49 way_social.on=B2 (d 10) > -46 way_social_end.why=not_calm

### 대계단 현관홀: 3 rescues
- **(24, 12, 276)** fall_loop 1
  - intent: 건너뛰기 준비 x1; state: Active x1; along/route: 64/303
  - last way line: way_lost.why=off_map x1
  - in the 30 s before: way_lost.why=off_map x1, fall x1
  - one bot, its last lines (s before the rescue): -54 way_hit (sta 0.92) > -52 way_leap.why=swept > -51 way_land.why=swept > -40 way_leap.why=jump > -40 way_land.why=jump > -40 way_miss.why=jump > -38 fall > -36 way_lost.why=off_map > -16 fall > -16 way_lost.why=off_map
- **(-10, 17, 282)** fall_loop 1
  - intent: 일어나기 x1; state: Ragdoll x1; along/route: 110/303
  - last way line: way_land.why=dive x1
  - in the 30 s before: way_land.why=ride x1, way_land.why=dive x1, way_land.why=board x1, way_land.why=throw x1, way_leap.why=dive x1, way_leap.why=throw x1
  - one bot, its last lines (s before the rescue): -20 way_land.why=ride > -18 way_leap.why=board > -18 way_land.why=board > -17 way_land.why=ride > -11 way_leap.why=throw > -10 way_land.why=throw > -9 way_leap.why=dive > -7 way_land.why=dive > -5 way_leap.why=dive > -3 way_land.why=dive
- **(-6, 17, 280)** fall_loop 1
  - intent: 넘어짐 x1; state: Ragdoll x1; along/route: 71/303
  - last way line: way_miss.why=throw x1
  - in the 30 s before: way_land.why=ride x1, way_land.why=board x1, way_land.why=throw x1, way_miss.why=throw x1, way_leap.why=throw x1, way_leap.why=board x1
  - one bot, its last lines (s before the rescue): -21 way_leap.why=board > -21 way_land.why=board > -20 way_leap.why=ride > -19 way_land.why=ride > -18 way_leap.why=board > -18 way_land.why=board > -16 way_land.why=ride > -12 way_leap.why=throw > -7 way_land.why=throw > -7 way_miss.why=throw

### 왕실 천문대 (회색 상자): 1 rescues
- **(-8, 23, 488)** no_progress 1
  - intent: 건너뛰기 준비 x1; state: Active x1; along/route: 103/206
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1
  - one bot, its last lines (s before the rescue): -54 way_hit (sta 0.68) > -49 way_hit (sta 1) > -39 way_leap.why=up > -39 way_hit (sta 0.5) > -34 way_hit (sta 1) > -29 way_hit (sta 0.61) > -24 way_hit (sta 0.27) > -19 way_hit (sta 0.32) > -9 way_hit (sta 1) > -4 way_hit (sta 0.99)


## People layer: dives and their gates (measured)

| skill | bots | live min | dives a min | due a min | went % | state | slow | breath | busy | ahead | turn | floor | edge | lane | social starts a min | shoves a min |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| novice | 24 | 241 | 7.0 | 129.5 | 5 | 22% | 16% | 0% | 32% | 9% | 4% | 7% | 3% | 3% | 0.74 | 0.25 |
| average | 72 | 705 | 10.1 | 143.4 | 7 | 22% | 15% | 0% | 31% | 8% | 5% | 8% | 4% | 3% | 1.13 | 0.45 |
| good | 48 | 466 | 10.7 | 142.6 | 7 | 23% | 12% | 1% | 32% | 7% | 5% | 8% | 3% | 3% | 1.09 | 0.42 |

- hop_busy by part: off 38%, deck 0%, leap 45%, hold 0%, rest 0%, board 16%, other 0%

### Falls after another bot put it down (6 s before; measured)

| section | falls | after a foe | after a teammate |
|---|---|---|---|
| 왕실 옷방 | 201 | 1 | 0 |
| 대계단 현관홀 | 176 | 2 | 0 |
| 대연회장 | 113 | 1 | 0 |
| 왕실 수로 정원 | 95 | 2 | 0 |
| 왕실 마차뜰 | 34 | 2 | 0 |
| 보수 중인 동관 | 25 | 0 | 0 |
| 왕실 천문대 (회색 상자) | 18 | 0 | 0 |
| 왕실 금고실 | 8 | 0 | 0 |
| 왕의 서재 | 6 | 0 | 0 |

### Falls: the faller's last way line in the 3 s before, worst beats (measured)

- **대계단 현관홀 / 3 휘어 오르는 계단과 떠 있는 발판** 129: nothing 68, way_leap.jump 19, way_hit 11, way_leap.throw 10, way_land.throw 7, way_lost.off_map 5
- **왕실 옷방 / ③ 재단 가위** 118: nothing 77, way_land.board 19, way_fumble.ride 8, way_land.ride 6, way_leap.ride 5, way_lost.off_map 3
- **대연회장 / 4 왈츠** 99: nothing 25, way_rope 25, way_hit 8, way_miss.ride 7, way_land.rope_off 6, way_leap.ride 5
- **왕실 수로 정원 / 6 보트 건너기** 57: way_leap.board 22, way_lost.off_map 9, way_leap.ride 8, way_cancel.late 6, nothing 3, way_stuck 2
- **왕실 옷방 / ⑤ 다림판** 47: way_hit 43, way_revenge_roll 1, way_leap.ride 1, way_cancel.too_far 1, way_fumble.board 1
- **왕실 옷방 / ⑥ 예복 걸이 2** 34: nothing 26, way_hit 7, way_robe 1

### The look of a person (measured; JY 12-20: no dead stops, moves not mechanical, flight)

| skill | bots | still s a min (out of queues) | of it waiting on the plan | by an edge | before a jump | lost (no way) | steps a min | looks round a min | hops a min | flights a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 24 | 5.3 | 0.9 | 2.5 | 0.0 | 0.0 | 0.8 | 0.7 | 0.2 | 0.93 |
| average | 72 | 5.5 | 0.9 | 2.2 | 0.0 | 0.1 | 0.9 | 1.0 | 0.3 | 0.66 |
| good | 48 | 5.8 | 0.7 | 1.3 | 0.1 | 0.0 | 1.2 | 1.4 | 0.4 | 0.81 |

By style. Turn = degrees turned for every 10 m walked on open floor (a ruler line is 0); pace spread = the spread of walking speed against its mean; near a foe = seconds a minute within 2.5 m of an opponent; social acts a minute by kind.

| style | bots | turn / 10 m | pace spread | near a foe s/min | flights /min | hunts | shoves | toys | revenge | grudge/feud | rescues |
|---|---|---|---|---|---|---|---|---|---|---|---|
| careful | 48 | 231 | 0.43 | 12.0 | 1.32 | 0.02 | 0.35 | 0.02 | 0.35 | 0.16 | 0.22 |
| rusher | 48 | 229 | 0.40 | 12.6 | 0.66 | 0.09 | 0.51 | 0.03 | 0.28 | 0.10 | 0.16 |
| troublemaker | 48 | 239 | 0.38 | 12.3 | 0.26 | 0.25 | 0.72 | 0.04 | 0.32 | 0.10 | 0.08 |

### Play types (-botMind, docs/play-types.md; measured)

Per a live minute. Intents: the three it spent most time on. Still without a reason: dead still, not waiting on the plan, not by an edge, not watching. Social acts from way_social.

| type | bots | intent changes /min | top intents (share of time) | still no reason s/min | of it lost (no way) | still with a reason s/min | falls /min | fumbled timed goes % | flights /min | near a foe s/min | shoves | hunts | paybacks | revenge |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| follower | 13 | 3.28 | follow 62%, race 20%, keep_lead 14% | 2.3 | 0.0 | 1.4 | 0.38 | 9 | 1.09 | 14.8 | 0.64 | 0.01 | 0.04 | 0.22 |
| goof | 26 | 4.90 | fool 57%, race 40%, payback 2% | 1.7 | 0.0 | 1.2 | 0.44 | 8 | 0.60 | 11.3 | 0.85 | 0.22 | 0.03 | 0.35 |
| hothead | 22 | 2.02 | race 71%, keep_lead 17%, catch_up 6% | 2.4 | 0.0 | 1.1 | 0.46 | 8 | 0.41 | 12.9 | 0.58 | 0.14 | 0.13 | 0.30 |
| newcomer | 22 | 1.52 | careful 91%, race 6%, watch 2% | 1.7 | 0.1 | 1.4 | 0.59 | 17 | 1.16 | 11.8 | 0.30 | 0.02 | 0.03 | 0.31 |
| safe | 20 | 1.35 | careful 89%, keep_lead 9%, payback 1% | 1.8 | 0.0 | 1.3 | 0.50 | 9 | 1.28 | 12.1 | 0.15 | 0.01 | 0.03 | 0.41 |
| troll | 19 | 0.37 | mess 97%, payback 3% | 2.3 | 0.2 | 1.2 | 0.50 | 8 | 0.29 | 11.0 | 0.83 | 0.27 | 0.10 | 0.29 |
| winner | 22 | 1.16 | race 90%, catch_up 8%, payback 2% | 2.6 | 0.1 | 0.8 | 0.58 | 7 | 0.51 | 13.2 | 0.34 | 0.10 | 0.26 | 0.28 |

- why the intents changed: time 1226, fell_last 355, took_lead 318, next_part 312, new_section 249, knocked 158, seen 147, fell 95, put_down 3
- went for the race leader (gang-ups): troll 39, winner 96

### Promotion pads (measured)

- promotion 8
