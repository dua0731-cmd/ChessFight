# sw4 (sword): measured, not verified

- Queue note: Sword Fight round 2, one a side over the nine level pairs: win rate by level pair; copy sword_report whole
- Bot code: bot-cloud e45ede799946; game build main 8a3d849c.
- Args: --seed 52000 --instances 6 --matches 5 --extra=-botWayPartial -botSwordPairs 1
- Run tag on the PC: cq_sw4
- Code taken in: 1 files changed from the last batch: Assets/Scripts/BotPlay/PawnRushBotRunner.KitchenPans.cs
- Bot DLL: 918ed15a9bc11573 (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-19 22:27 KST after 2 min wall; runner exit 0.

# Sword Fight bots: cq_sw4 (measured, not verified)

- Matches: 30 logs, 3 a side, seed 52000; ends {'result': 30}; winners {'black': 14, 'white': 13, 'draw': 3}.
- Falls a match (both sides): median 5; match clock median 240 s; wall a match median 18 s.

| level | bots | cuts a min | hits a min | hits a cut | knocked down a min | falls a min | down % | at the edge % | m a min | lapses a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 22 | 12.1 | 5.80 | 0.48 | 7.42 | 0.87 | 27 | 23 | 63 | 6.17 |
| average | 22 | 12.2 | 5.79 | 0.48 | 5.82 | 0.57 | 23 | 24 | 61 | 3.12 |
| good | 16 | 12.9 | 7.28 | 0.56 | 5.06 | 0.61 | 21 | 19 | 64 | 1.50 |

| style | bots | cuts a min | charges a min | step-backs a min | whiffs a min | hits a cut | falls a min |
|---|---|---|---|---|---|---|---|
| aggressive | 14 | 15.0 | 3.06 | 0.55 | 0.84 | 0.60 | 0.75 |
| careful | 13 | 12.6 | 2.73 | 3.81 | 0.79 | 0.50 | 0.77 |
| charger | 17 | 11.1 | 3.88 | 1.11 | 0.80 | 0.44 | 0.48 |
| plain | 16 | 11.1 | 2.34 | 0.96 | 1.81 | 0.45 | 0.80 |

| one a side: levels | matches | first wins | second wins | draws | first win % |
|---|---|---|---|---|---|
| average vs average | 4 | 3 | 1 | 0 | 75 |
| average vs good | 5 | 1 | 3 | 1 | 20 |
| good vs good | 2 | 2 | 0 | 0 | 100 |
| novice vs average | 9 | 1 | 7 | 1 | 11 |
| novice vs good | 7 | 1 | 5 | 1 | 14 |
| novice vs novice | 3 | 1 | 2 | 0 | 33 |

(For equal levels "first" is white.)

- Reaction (set, a look every): average 0.25 s, good 0.21 s, novice 0.32 s

| piece | falls a min |
|---|---|
| King | 0.69 |

- Charges a min 3.03, ultimates a min 0.26, king guards a min 1.29 (all bots).

## Errors (grouped)

- none

## Player log errors (grouped)

- none

- run_bots.py exit: 0
