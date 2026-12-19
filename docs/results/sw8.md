# sw8 (sword): measured, not verified

- Queue note: Sword Fight round 3, 5 a side (every piece once): whole matches end, styles and levels in a crowd; copy sword_report whole
- Bot code: bot-cloud 3e5e830dd178; game build main 8a3d849c.
- Args: --seed 56000 --instances 6 --matches 2 --extra=-botWayPartial -botTeamSize 5
- Run tag on the PC: cq_sw8
- Bot DLL: 9d4a7da7b5813ee5 (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-19 23:30 KST after 3 min wall; runner exit 0.

# Sword Fight bots: cq_sw8 (measured, not verified)

- Matches: 12 logs, 5 a side, seed 56000; ends {'result': 12}; winners {'black': 5, 'white': 7}.
- Falls a match (both sides): median 70; match clock median 240 s; wall a match median 73 s.

| level | bots | cuts a min | hits a min | hits a cut | knocked down a min | falls a min | down % | at the edge % | m a min | lapses a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 22 | 12.4 | 6.39 | 0.52 | 7.91 | 1.94 | 29 | 13 | 116 | 6.50 |
| average | 60 | 12.3 | 7.29 | 0.60 | 7.02 | 1.78 | 27 | 14 | 114 | 3.34 |
| good | 38 | 12.8 | 8.23 | 0.64 | 7.79 | 1.85 | 28 | 14 | 119 | 1.54 |

| style | bots | cuts a min | charges a min | step-backs a min | whiffs a min | hits a cut | falls a min |
|---|---|---|---|---|---|---|---|
| aggressive | 24 | 14.1 | 3.09 | 0.50 | 1.23 | 0.72 | 1.75 |
| careful | 32 | 11.4 | 2.67 | 3.31 | 0.94 | 0.56 | 1.81 |
| charger | 31 | 12.0 | 4.31 | 1.23 | 1.23 | 0.51 | 1.72 |
| plain | 33 | 12.7 | 2.90 | 1.99 | 0.93 | 0.60 | 2.02 |

- Reaction (set, a look every): average 0.25 s, good 0.19 s, novice 0.31 s

| piece | falls a min |
|---|---|
| Rook | 2.12 |
| Knight | 2.07 |
| Queen | 2.04 |
| Bishop | 1.69 |
| King | 1.27 |

- Charges a min 3.24, ultimates a min 0.35, king guards a min 0.31 (all bots).

## Errors (grouped)

- none

## Player log errors (grouped)

- 6283 x InvalidOperationException: Instancing is not supported.

- run_bots.py exit: 0
