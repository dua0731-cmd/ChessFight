# sk-mr41 (match): measured, not verified

- Queue note: for the skill chat (JY, 12-20 ~15:00): 5 a side, bots as they are (mind by default, no skills); keep "Play types" and the people tables
- Bot code: bot-cloud af88eae26204; game build main 8a3d849c.
- Args: --instances 6 --matches 1 --batches 2 --batches 2 --seed 49500 --extra=-botWayPartial -botTeamSize 5
- Run tag on the PC: cq_sk-mr41
- Code taken in: 5 files changed from the last batch: Assets/Scripts/BotPlay/PawnRushBotRunner.cs, Assets/Scripts/BotPlay/PawnRushBotRunner.Human.cs, Assets/Scripts/BotPlay/PawnRushBotRunner.Mind.cs, Assets/Scripts/BotPlay/PawnRushBotRunner.Pads.cs, Tools/BotPlay/people_gates.py
- Bot DLL: 488352fb80d65b08 (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-20 15:16 KST after 30 min wall; runner exit 0.
- Batches: batch 0: exit 0, 778 s; batch 1: exit 0, 993 s
- Mini-games: 44 done, 0 late (stand-in). MgBells 2 (median 50 s), MgCapstan 12 (median 48 s), MgCheckBlock 4 (median 67 s), MgCheckmate 6 (median 72 s), MgDrawbridge 4 (median 59 s), MgEnPassant 4 (median 56 s), MgKingEscort 2 (median 100 s), MgKnightPads 2 (median 151 s), MgPaint 8 (median 79 s)

# Game-test report: 12 logs, 12 matches

Match ends: {'timeout': 1, 'crown': 11}; match time median 696 s.

| section | crossings | time median / p90 s | falls a bot (novice / average / good) | worst beats (falls) | rescues | rescue hot spots | stood still at | slow sections |
|---|---|---|---|---|---|---|---|---|
| 왕실 옷방 | 26 | 364 / 413 | 5.67 / 5.61 / 6.58 | ⑤ 다림판 72, ⑥ 예복 걸이 2 68, ③ 재단 가위 62 | fall_loop 21 no_progress 1 | (2, 31, 482) x4, (2, 34, 644) x3, (0, 34, 622) x2 | (2, 34, 644) x4, (2, 34, 622) x2, (2, 30, 580) x2 | 0 |
| 왕실 천문대 (회색 상자) | 23 | 176 / 204 | 7.17 / 5.61 / 4.83 | 1 북두칠성 손잡이 132, 4 카시오페이아 26, 2 북두칠성 국자 23 | fall_loop 3 no_progress 3 | (-12, 24, 410) x1, (-10, 28, 448) x1, (-8, 29, 452) x1 | (-6, 24, 484) x3, (4, 32, 448) x2, (-8, 24, 484) x2 | 0 |
| 대계단 현관홀 | 72 | 186 / 264 | 2.42 / 3.44 / 4.04 | 3 휘어 오르는 계단과 떠 있는 발판 169, 2 중앙 계단참 샹들리에 낙하 40, 5 왕실 단과 유리 징검다리 29 | fall_loop 12 | (14, 15, 322) x1, (18, 16, 334) x1, (26, 12, 284) x1 | (4, 18, 282) x3, (4, 22, 346) x2, (24, 13, 284) x2 | 0 |
| 왕실 수로 정원 | 84 | 166 / 249 | 2.86 / 2.00 / 0.75 | 6 보트 건너기 85, 3 출렁 발판과 지름길 47, 2 물기둥 수로길 8 | no_progress 7 fall_loop 6 | (-26, 2, 64) x6, (32, 4, 70) x2, (28, 4, 82) x2 | (28, 4, 72) x8, (28, 4, 82) x6, (28, 4, 76) x6 | 0 |
| 대연회장 | 72 | 193 / 236 | 0.75 / 1.06 / 1.12 | 4 왈츠 60, 5 팀파니 14 | no_progress 5 fall_loop 2 | (-2, 26, 278) x1, (2, 25, 286) x1, (2, 26, 276) x1 | (-28, 24, 262) x2, (-28, 21, 264) x2, (-28, 21, 260) x1 | 0 |
| 왕실 금고실 | 7 | 122 / 142 | 0.50 / 0.83 / 0.75 | 1 금화 더미와 보석 4, 3 서랍과 바람 3, 4 거대한 저울 1 | - | - | - | 0 |
| 왕실 마차뜰 | 60 | 145 / 181 | 0.30 / 0.37 / 0.15 | 2 운하 · 대형 물레방아 10, 3 왕실 하역 창고 · 물레방아 7 | - | - | (0, 0, 148) x9, (0, 0, 136) x3, (-2, 0, 136) x2 | 0 |
| 왕의 서재 | 41 | 161 / 195 | 0.10 / 0.03 / 0.15 | 6 거인 체스판 2, 2 도장 탁자 2, 1 차원문 · 출발 탁자 1 | no_progress 3 | (0, 18, 626) x1, (-30, 23, 542) x1, (-30, 23, 524) x1 | (2, 18, 472) x1, (30, 18, 622) x1, (10, 18, 636) x1 | 0 |
| 국왕 침실 | 24 | 43 / 75 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 왕궁 세탁장 | 36 | 139 / 164 | 0.00 / 0.00 / 0.00 | - | no_progress 3 | (-12, 23, 358) x1, (-12, 24, 350) x1, (12, 18, 390) x1 | (-16, 24, 354) x1, (-12, 22, 358) x1, (-14, 25, 350) x1 | 0 |
| 왕궁 서고 | 12 | 37 / 53 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 대무도회장 | 24 | 45 / 61 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 국왕 알현실 E · 왕좌 계단 | 0 | 0 / 0 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 정문 의장 광장 | 48 | 57 / 98 | 0.00 / 0.00 / 0.00 | - | - | - | (0, 8, 230) x1 | 0 |
| 왕의 행차 회랑 | 12 | 40 / 101 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 정문 쇠살문 누각 | 72 | 40 / 66 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 해자 도개교 | 24 | 36 / 65 | 0.00 / 0.00 / 0.00 | - | - | - | - | 0 |
| 국왕 체스 홀 | 36 | 35 / 86 | 0.00 / 0.00 / 0.00 | - | no_progress 3 | (-12, 22, 460) x1, (0, 23, 458) x1, (0, 18, 394) x1 | (0, 23, 458) x2, (-12, 22, 460) x1, (-12, 19, 396) x1 | 0 |

## Errors the game threw (grouped)

- 6 x Error: [대계단 홀] 계단 카펫 텍스처(Resources/PawnRushGrandStairHall/HallCarpet.png)를 불러오지 못했습니다

## Why bots stood still (rescues, measured)

### 왕실 옷방: 22 rescues
- **(2, 31, 482)** fall_loop 4
  - intent: 넘어짐 x2, 다음 구간으로 x1, 떨어지는 중 x1; state: Active x2, Ragdoll x2; along/route: 178/191 178/191 169/191 170/191
  - last way line: way_robe.what=pick x3, way_hit x1
  - in the 30 s before: way_lost.why=off_map x4, way_robe.what=pick x4, way_hit x4, fall x4, way_robe.what=start x4, way_revenge_roll.on=W2 x3
  - one bot, its last lines (s before the rescue): -9 way_revenge_roll.on=W4 (d 2.1) > -9 way_lost.why=off_map > -7 way_robe.what=start > -7 way_robe.what=pick (in_s 1.6) > -6 way_robe.what=took (sta 1) > -6 way_hit (sta 1) > -5 way_revenge_roll.on=W2 (d 0.9) > -5 way_robe.what=start > -5 way_robe.what=pick (in_s 4.5) > -0 way_hit (sta 1)
- **(2, 34, 644)** fall_loop 3
  - intent: 살펴보기 x1, 넘어짐 x1, 예복 타고 오르기 x1; state: Active x2, Ragdoll x1; along/route: 168/191 170/191 171/191
  - last way line: way_robe.what=pick x2, way_robe.what=wait_pick x1
  - in the 30 s before: way_robe.what=pick x3, way_robe.what=miss x3, way_hit x3, way_robe.what=start x3, way_robe.what=took x2, way_robe.what=wait_pick x2
  - one bot, its last lines (s before the rescue): -16 way_robe.what=pick (in_s 1.4) > -14 way_robe.what=miss (sta 1) > -14 way_robe.what=pick (in_s 3.2) > -10 way_robe.what=miss (sta 1) > -10 way_robe.what=pick (in_s 8.7) > -2 way_robe.what=took (sta 1) > -2 way_hit (sta 1) > -1 way_revenge_roll.on=B5 (d 1.5) > -1 way_robe.what=start > -1 way_robe.what=pick (in_s 6.6)
- **(0, 34, 622)** fall_loop 2
  - intent: 올라타기 x1, 넘어짐 x1; state: Active x1, Ragdoll x1; along/route: 158/191 150/191
  - last way line: way_land.why=ride x1, way_hit x1
  - in the 30 s before: way_lost.why=off_map x2, way_land.why=ride x2, way_land.why=board x2, way_hit x2, fall x2, way_cancel.why=step_late x2
  - one bot, its last lines (s before the rescue): -11 way_cancel.why=step_late > -10 way_land.why=board > -10 way_land.why=ride > -9 way_leap.why=board > -8 way_land.why=board > -8 way_land.why=ride > -6 way_hit (sta 0.82) > -6 fall > -2 way_land.why=board > -2 way_land.why=ride

### 왕실 수로 정원: 13 rescues
- **(-26, 2, 64)** fall_loop 5 no_progress 1
  - intent: 다음 구간으로 x3, 틈 기다리기 x1, 잡힌 동료 구하기 x1; state: Active x6; along/route: 102/259 101/259 101/259 102/259 101/259 101/259
  - last way line: none x2, way_revenge_roll.on=W3 x1, way_hit x1
  - in the 30 s before: way_hit x3, way_revenge_roll.on=W3 x2, fall x2, way_revenge_roll.on=W6 x1, way_revenge_roll.on=B5 x1, way_quiet.why=walking x1
  - one bot, its last lines (s before the rescue): -39 fall > -37 way_social.on=W4 (d 1.5) > -33 way_social_end.why=not_calm > -32 fall > -29 way_hit (sta 0.83) > -28 way_revenge_roll.on=W6 (d 1.2) > -28 way_hit (sta 1) > -27 way_revenge_roll.on=W6 (d 2.1) > -8 way_hit (sta 0.71) > -7 way_revenge_roll.on=W3 (d 1.3)
- **(32, 4, 70)** no_progress 1 fall_loop 1
  - intent: 다음 구간으로 x2; state: Active x2; along/route: 166/259 171/259
  - last way line: way_quiet.why=walking x1, way_revenge_roll.on=B3 x1
  - in the 30 s before: way_quiet.why=walking x1, fall x1, way_hit x1, way_revenge_roll.on=B3 x1
  - one bot, its last lines (s before the rescue): -55 way_hit (sta 1) > -54 way_revenge_roll.on=B3 (d 2.6) > -53 way_social.on=B3 (d 1.6) > -51 way_hit (sta 1) > -48 way_social_end.why=dived > -48 way_toy.on=B3 (d 0.6) > -47 way_social.on=B3 (d 1.7) > -47 way_social_end.why=dived > -21 way_quiet.why=walking (v 39.6, mv 0.95)
- **(28, 4, 82)** no_progress 2
  - intent: 장애물 기다리기 x1, 다음 구간으로 x1; state: Active x2; along/route: 180/259 176/259
  - last way line: none x1, way_social_end.why=target_down x1
  - in the 30 s before: way_social.on=W5 x1, way_social_end.why=target_down x1

### 대계단 현관홀: 12 rescues
- **(14, 15, 322)** fall_loop 1
  - intent: 일어나기 x1; state: Ragdoll x1; along/route: 67/303
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1, way_leap.why=swept x1, way_land.why=swept x1
  - one bot, its last lines (s before the rescue): -52 way_lost.why=off_map > -51 way_hit (sta 1) > -49 way_leap.why=swept > -48 way_land.why=swept > -32 fall > -31 way_lost.why=off_map > -27 way_hit (sta 0.73) > -18 way_leap.why=swept > -18 way_land.why=swept > -6 way_hit (sta 0.1)
- **(18, 16, 334)** fall_loop 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 110/303
  - last way line: way_lost.why=off_map x1
  - in the 30 s before: way_lost.why=off_map x1, way_hit x1, fall x1
  - one bot, its last lines (s before the rescue): -39 way_hit (sta 1) > -37 way_leap.why=swept > -37 way_land.why=swept > -36 way_leap.why=swept > -35 way_land.why=swept > -35 way_miss.why=swept > -29 way_hit (sta 1) > -13 way_hit (sta 0.35) > -11 fall > -11 way_lost.why=off_map
- **(26, 12, 284)** fall_loop 1
  - intent: 넘어짐 x1; state: Ragdoll x1; along/route: 63/303
  - last way line: way_hit x1
  - in the 30 s before: way_lost.why=off_map x1, way_revenge_roll.on=B2 x1, way_toy_end.why=off x1, way_toy.on=B2 x1, way_social_end.why=dived x1, way_hit x1
  - one bot, its last lines (s before the rescue): -44 way_lost.why=off_map > -29 way_social.on=B2 (d 5) > -29 way_social_end.why=dived > -28 way_toy.on=B2 (d 1.3) > -28 way_toy_end.why=off > -22 way_hit (sta 0.22) > -20 way_revenge_roll.on=B2 (d 4.8) > -18 fall > -18 way_lost.why=off_map > -4 way_hit (sta 0.33)

### 대연회장: 7 rescues
- **(-2, 26, 278)** fall_loop 1
  - intent: 숨 고르기 x1; state: Active x1; along/route: 189/298
  - last way line: way_rope.what=back x1
  - in the 30 s before: way_rope.what=back x1, way_leap.why=rope x1, way_land.why=rope_off x1, way_rope.what=take x1, way_rope.what=early x1, way_rope.what=off x1
  - one bot, its last lines (s before the rescue): -11 way_rope.what=off > -11 way_land.why=rope_off > -10 way_rope.what=early > -10 way_rope.what=back > -6 way_leap.why=rope > -6 way_rope.what=take > -4 way_rope.what=off > -3 way_land.why=rope_off > -2 way_rope.what=early > -2 way_rope.what=back
- **(2, 25, 286)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 193/298
  - last way line: way_land.why=rope_off x1
  - in the 30 s before: way_leap.why=rope x1, way_rope.what=back x1, way_rope.what=turn x1, way_land.why=rope_off x1, way_rope.what=take x1, way_rope.what=early x1
  - one bot, its last lines (s before the rescue): -10 way_rope.what=off > -10 way_land.why=rope_off > -8 way_rope.what=early > -8 way_rope.what=queue > -8 way_rope.what=turn > -8 way_rope.what=back > -3 way_leap.why=rope > -3 way_rope.what=take > -1 way_rope.what=off > -0 way_land.why=rope_off
- **(2, 26, 276)** no_progress 1
  - intent: 숨 고르기 x1; state: Active x1; along/route: 189/298
  - last way line: way_land.why=rope_off x1
  - in the 30 s before: way_rope.what=back x1, way_leap.why=rope x1, way_land.why=rope_off x1, way_rope.what=take x1, way_rope.what=early x1, way_rope.what=off x1
  - one bot, its last lines (s before the rescue): -14 way_leap.why=rope > -14 way_rope.what=take > -12 way_rope.what=off > -11 way_land.why=rope_off > -8 way_rope.what=early > -8 way_rope.what=back > -4 way_leap.why=rope > -4 way_rope.what=take > -2 way_rope.what=off > -1 way_land.why=rope_off

### 왕실 천문대 (회색 상자): 6 rescues
- **(-12, 24, 410)** fall_loop 1
  - intent: 내릴 때 기다리기 x1; state: Active x1; along/route: 28/206
  - last way line: way_land.why=ride x1
  - in the 30 s before: way_leap.why=ride x1, way_land.why=ride x1, way_land.why=board x1, way_hit x1, fall x1, way_leap.why=board x1
  - one bot, its last lines (s before the rescue): -12 way_land.why=ride > -11 way_land.why=ride > -10 way_hit (sta 0.8) > -8 fall > -4 way_leap.why=board > -3 way_land.why=board > -2 way_leap.why=ride > -2 way_land.why=ride > -1 way_land.why=ride > -0 way_land.why=ride
- **(-10, 28, 448)** no_progress 1
  - intent: 잡혀서 버둥대기 x1; state: Active x1; along/route: 94/206
  - last way line: way_hit x1
  - in the 30 s before: way_hit x1, way_revenge_roll.on=W2 x1
  - one bot, its last lines (s before the rescue): -50 way_hit (sta 0.4) > -48 way_social_end.why=not_calm > -41 way_social.on=W5 (d 3.2) > -40 way_hit (sta 1) > -38 way_social_end.why=time > -24 way_hit (sta 1) > -21 way_hit (sta 1) > -18 way_revenge_roll.on=W2 (d 2.1) > -10 way_hit (sta 0.94) > -5 way_hit (sta 0.9)
- **(-8, 29, 452)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 89/206
  - last way line: way_revenge_roll.on=W2 x1
  - in the 30 s before: way_social_end.why=time x1, way_social.on=W2 x1, way_social_grab.on=W2 x1, way_hit x1, way_revenge_roll.on=W2 x1, way_revenge_roll.on=W1 x1
  - one bot, its last lines (s before the rescue): -20 way_social.on=W2 (d 3.3) > -19 way_social_grab.on=W2 > -18 way_hit (sta 0.53) > -16 way_revenge_roll.on=W1 (d 1.5) > -16 way_social_end.why=time > -14 way_hit (sta 1) > -12 way_revenge_roll.on=W1 (d 3.4) > -9 way_hit (sta 0.7) > -4 way_hit (sta 1) > -2 way_revenge_roll.on=W2 (d 2.2)

### 국왕 체스 홀: 3 rescues
- **(-12, 22, 460)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 38/59
  - last way line: none x1
  - in the 30 s before: 
- **(0, 23, 458)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 56/59
  - last way line: none x1
  - in the 30 s before: 
- **(0, 18, 394)** no_progress 1
  - intent: 다음 구간으로 x1; state: Active x1; along/route: 56/59
  - last way line: none x1
  - in the 30 s before: 


## People layer: dives and their gates (measured)

| skill | bots | live min | dives a min | due a min | went % | state | slow | breath | busy | ahead | turn | floor | edge | lane | social starts a min | shoves a min |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| novice | 24 | 277 | 6.6 | 133.7 | 5 | 19% | 15% | 0% | 34% | 9% | 5% | 9% | 5% | 2% | 0.53 | 0.23 |
| average | 72 | 786 | 10.1 | 146.1 | 7 | 20% | 13% | 0% | 31% | 8% | 6% | 10% | 5% | 2% | 1.04 | 0.46 |
| good | 48 | 528 | 10.0 | 141.1 | 7 | 22% | 11% | 0% | 35% | 7% | 6% | 9% | 4% | 3% | 0.80 | 0.37 |

- hop_busy by part: off 41%, deck 0%, leap 41%, hold 0%, rest 0%, board 18%, other 0%

### Falls after another bot put it down (6 s before; measured)

| section | falls | after a foe | after a teammate |
|---|---|---|---|
| 대계단 현관홀 | 250 | 1 | 0 |
| 왕실 옷방 | 214 | 3 | 0 |
| 왕실 천문대 (회색 상자) | 202 | 1 | 0 |
| 왕실 수로 정원 | 145 | 2 | 0 |
| 대연회장 | 74 | 0 | 0 |
| 왕실 마차뜰 | 17 | 0 | 0 |
| 왕실 금고실 | 9 | 0 | 0 |
| 왕의 서재 | 5 | 1 | 0 |

### Falls: the faller's last way line in the 3 s before, worst beats (measured)

- **대계단 현관홀 / 3 휘어 오르는 계단과 떠 있는 발판** 169: nothing 96, way_leap.jump 28, way_land.throw 14, way_hit 9, way_leap.throw 5, way_lost.off_map 5
- **왕실 천문대 (회색 상자) / 1 북두칠성 손잡이** 132: way_hit 80, way_leap.jump 14, way_bail 10, nothing 9, way_land.board 7, way_fumble.board 3
- **왕실 수로 정원 / 6 보트 건너기** 85: way_leap.board 25, way_leap.ride 15, way_cancel.late 11, way_lost.off_map 10, nothing 7, way_stuck 5
- **왕실 옷방 / ⑤ 다림판** 72: way_hit 66, way_revenge_roll 2, nothing 2, way_land.ride 1, way_cancel.too_far 1
- **왕실 옷방 / ⑥ 예복 걸이 2** 68: nothing 58, way_hit 9, way_robe 1
- **왕실 옷방 / ③ 재단 가위** 62: nothing 37, way_land.board 9, way_leap.ride 7, way_fumble.ride 6, way_cancel.ground 1, way_deck_loop 1

### The look of a person (measured; JY 12-20: no dead stops, moves not mechanical, flight)

| skill | bots | still s a min (out of queues) | of it waiting on the plan | by an edge | before a jump | lost (no way) | steps a min | looks round a min | hops a min | flights a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 24 | 4.5 | 0.6 | 2.5 | 0.1 | 0.0 | 0.5 | 0.7 | 0.2 | 0.84 |
| average | 72 | 5.9 | 0.7 | 1.9 | 0.0 | 0.0 | 1.3 | 1.4 | 0.5 | 0.60 |
| good | 48 | 5.6 | 0.5 | 1.1 | 0.0 | 0.0 | 1.4 | 1.4 | 0.5 | 0.62 |

By style. Turn = degrees turned for every 10 m walked on open floor (a ruler line is 0); pace spread = the spread of walking speed against its mean; near a foe = seconds a minute within 2.5 m of an opponent; social acts a minute by kind.

| style | bots | turn / 10 m | pace spread | near a foe s/min | flights /min | hunts | shoves | toys | revenge | grudge/feud | rescues |
|---|---|---|---|---|---|---|---|---|---|---|---|
| careful | 48 | 243 | 0.42 | 10.2 | 1.10 | 0.04 | 0.43 | 0.01 | 0.23 | 0.07 | 0.15 |
| rusher | 48 | 244 | 0.39 | 11.6 | 0.59 | 0.07 | 0.43 | 0.02 | 0.22 | 0.09 | 0.09 |
| troublemaker | 48 | 235 | 0.38 | 11.9 | 0.22 | 0.24 | 0.63 | 0.03 | 0.28 | 0.06 | 0.08 |

### Play types (-botMind, docs/play-types.md; measured)

Per a live minute. Intents: the three it spent most time on. Still without a reason: dead still, not waiting on the plan, not by an edge, not watching. Social acts from way_social.

| type | bots | intent changes /min | top intents (share of time) | still no reason s/min | of it lost (no way) | still with a reason s/min | falls /min | fumbled timed goes % | flights /min | near a foe s/min | shoves | hunts | paybacks | revenge |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| follower | 16 | 3.21 | follow 55%, race 28%, keep_lead 12% | 1.7 | 0.0 | 1.1 | 0.56 | 7 | 0.82 | 12.9 | 0.65 | 0.05 | 0.04 | 0.21 |
| goof | 21 | 4.70 | fool 59%, race 39%, payback 2% | 2.4 | 0.0 | 0.8 | 0.51 | 6 | 0.72 | 11.5 | 0.77 | 0.17 | 0.05 | 0.32 |
| hothead | 23 | 1.93 | race 71%, keep_lead 14%, catch_up 9% | 3.3 | 0.0 | 0.8 | 0.61 | 11 | 0.41 | 12.3 | 0.48 | 0.17 | 0.09 | 0.27 |
| newcomer | 22 | 1.30 | careful 90%, race 8%, watch 1% | 1.1 | 0.0 | 1.1 | 0.57 | 18 | 0.98 | 10.5 | 0.33 | 0.03 | 0.02 | 0.17 |
| safe | 19 | 1.03 | careful 92%, keep_lead 6%, payback 1% | 1.4 | 0.0 | 1.3 | 0.74 | 7 | 1.10 | 9.7 | 0.24 | 0.03 | 0.01 | 0.25 |
| troll | 21 | 0.33 | mess 98%, payback 2% | 2.9 | 0.0 | 0.7 | 0.72 | 8 | 0.21 | 11.8 | 0.80 | 0.32 | 0.06 | 0.27 |
| winner | 22 | 0.75 | race 93%, catch_up 3%, payback 3% | 4.3 | 0.0 | 0.6 | 0.52 | 8 | 0.29 | 10.3 | 0.25 | 0.05 | 0.10 | 0.19 |

- why the intents changed: time 1249, fell_last 368, next_part 298, new_section 252, took_lead 236, knocked 179, seen 136, fell 98, put_down 2
- went for the race leader (gang-ups): troll 51, winner 59

### Promotion pads (measured)

- promotion 6
