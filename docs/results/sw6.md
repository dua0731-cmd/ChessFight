# sw6 (sword): measured, not verified

- Queue note: Sword Fight round 3: aim wobble by level (novice x1.6, good x0.5), pieces picked; one a side over the nine level pairs, 48 duels; copy sword_report whole
- Bot code: bot-cloud 57a90892cb8f; game build main 8a3d849c.
- Args: --seed 54000 --instances 6 --matches 8 --extra=-botWayPartial -botSwordPairs 1
- Run tag on the PC: cq_sw6
- Code taken in: 2 files changed from the last batch: Assets/Scripts/BotPlay/SwordBrain.cs, Tools/BotPlay/sword_run.py
- Bot DLL: 9d4a7da7b5813ee5 (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-19 22:36 KST after 3 min wall; runner exit 0.

# Sword Fight bots: cq_sw6 (measured, not verified)

- Matches: 48 logs, 1 a side, seed 54000; ends {'result': 48}; winners {'white': 29, 'black': 19}.
- Falls a match (both sides): median 9; match clock median 240 s; wall a match median 19 s.

| level | bots | cuts a min | hits a min | hits a cut | knocked down a min | falls a min | down % | at the edge % | m a min | lapses a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 31 | 14.1 | 7.37 | 0.52 | 9.46 | 1.37 | 28 | 19 | 83 | 6.40 |
| average | 32 | 13.7 | 7.76 | 0.57 | 8.57 | 1.44 | 24 | 22 | 82 | 3.33 |
| good | 33 | 14.6 | 9.64 | 0.66 | 6.93 | 1.00 | 21 | 18 | 83 | 1.37 |

| style | bots | cuts a min | charges a min | step-backs a min | whiffs a min | hits a cut | falls a min |
|---|---|---|---|---|---|---|---|
| aggressive | 20 | 15.9 | 2.67 | 0.55 | 0.87 | 0.70 | 1.00 |
| careful | 28 | 14.1 | 2.37 | 4.28 | 0.72 | 0.59 | 1.49 |
| charger | 21 | 13.1 | 3.67 | 1.38 | 0.72 | 0.53 | 1.22 |
| plain | 27 | 13.7 | 2.41 | 1.63 | 1.27 | 0.52 | 1.27 |

| one a side: levels | matches | first wins | second wins | draws | first win % |
|---|---|---|---|---|---|
| average vs average | 5 | 2 | 3 | 0 | 40 |
| average vs good | 12 | 3 | 9 | 0 | 25 |
| good vs good | 5 | 4 | 1 | 0 | 80 |
| novice vs average | 10 | 4 | 6 | 0 | 40 |
| novice vs good | 11 | 1 | 10 | 0 | 9 |
| novice vs novice | 5 | 4 | 1 | 0 | 80 |

(For equal levels "first" is white.)

- Reaction (set, a look every): average 0.25 s, good 0.20 s, novice 0.31 s

| piece | falls a min |
|---|---|
| Rook | 1.43 |
| Knight | 1.40 |
| Bishop | 1.36 |
| Queen | 1.35 |
| King | 0.76 |

- Charges a min 2.73, ultimates a min 0.31, king guards a min 0.29 (all bots).

## Errors (grouped)

- none

## Player log errors (grouped)

- 6011 x InvalidOperationException: Instancing is not supported.

- run_bots.py exit: 0
