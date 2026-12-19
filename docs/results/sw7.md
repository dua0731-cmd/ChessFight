# sw7 (sword): measured, not verified

- Queue note: round 3 again, another 48 duels: level pairs and white's edge (sw6: white 29 of 48); copy sword_report whole
- Bot code: bot-cloud 8a8f7a578f9b; game build main 8a3d849c.
- Args: --seed 55000 --instances 6 --matches 8 --extra=-botWayPartial -botSwordPairs 1
- Run tag on the PC: cq_sw7
- Bot DLL: 9d4a7da7b5813ee5 (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-19 22:57 KST after 3 min wall; runner exit 0.

# Sword Fight bots: cq_sw7 (measured, not verified)

- Matches: 48 logs, 1 a side, seed 55000; ends {'result': 48}; winners {'draw': 3, 'black': 21, 'white': 24}.
- Falls a match (both sides): median 9; match clock median 240 s; wall a match median 19 s.

| level | bots | cuts a min | hits a min | hits a cut | knocked down a min | falls a min | down % | at the edge % | m a min | lapses a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 31 | 13.3 | 7.31 | 0.55 | 8.80 | 1.30 | 26 | 18 | 77 | 6.39 |
| average | 31 | 12.9 | 7.44 | 0.58 | 7.92 | 1.19 | 24 | 21 | 78 | 3.27 |
| good | 34 | 14.6 | 9.29 | 0.64 | 7.48 | 1.16 | 22 | 16 | 85 | 1.45 |

| style | bots | cuts a min | charges a min | step-backs a min | whiffs a min | hits a cut | falls a min |
|---|---|---|---|---|---|---|---|
| aggressive | 24 | 15.4 | 2.99 | 0.74 | 0.81 | 0.68 | 0.93 |
| careful | 24 | 13.4 | 2.45 | 4.32 | 0.64 | 0.57 | 1.46 |
| charger | 25 | 12.3 | 3.10 | 1.51 | 0.87 | 0.54 | 1.10 |
| plain | 23 | 13.5 | 2.30 | 1.44 | 1.49 | 0.55 | 1.40 |

| one a side: levels | matches | first wins | second wins | draws | first win % |
|---|---|---|---|---|---|
| average vs average | 5 | 3 | 2 | 0 | 60 |
| average vs good | 11 | 3 | 8 | 0 | 27 |
| good vs good | 6 | 4 | 2 | 0 | 67 |
| novice vs average | 10 | 3 | 5 | 2 | 30 |
| novice vs good | 11 | 2 | 8 | 1 | 18 |
| novice vs novice | 5 | 4 | 1 | 0 | 80 |

(For equal levels "first" is white.)

- Reaction (set, a look every): average 0.25 s, good 0.20 s, novice 0.32 s

| piece | falls a min |
|---|---|
| Knight | 1.47 |
| Rook | 1.43 |
| Bishop | 1.31 |
| Queen | 1.08 |
| King | 0.69 |

- Charges a min 2.72, ultimates a min 0.29, king guards a min 0.23 (all bots).

## Errors (grouped)

- none

## Player log errors (grouped)

- 5030 x InvalidOperationException: Instancing is not supported.

- run_bots.py exit: 0
