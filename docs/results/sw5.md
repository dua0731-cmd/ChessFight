# sw5 (sword): measured, not verified

- Queue note: sw3 again with pieces picked in each bot's own order (bishops and knights too); copy sword_report whole
- Bot code: bot-cloud 2a5d8e6538aa; game build main 8a3d849c.
- Args: --seed 53000 --instances 6 --matches 2 --extra=-botWayPartial
- Run tag on the PC: cq_sw5
- Code taken in: 1 files changed from the last batch: Assets/Scripts/BotPlay/SwordBotRunner.cs
- Bot DLL: fed35506f22c8887 (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-19 22:31 KST after 2 min wall; runner exit 0.

# Sword Fight bots: cq_sw5 (measured, not verified)

- Matches: 12 logs, 3 a side, seed 53000; ends {'result': 12}; winners {'white': 8, 'black': 4}.
- Falls a match (both sides): median 40; match clock median 240 s; wall a match median 43 s.

| level | bots | cuts a min | hits a min | hits a cut | knocked down a min | falls a min | down % | at the edge % | m a min | lapses a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 8 | 12.0 | 6.99 | 0.58 | 8.00 | 1.73 | 29 | 19 | 95 | 6.55 |
| average | 38 | 13.1 | 7.56 | 0.58 | 8.03 | 1.72 | 28 | 18 | 99 | 3.31 |
| good | 26 | 14.3 | 9.05 | 0.63 | 8.05 | 1.75 | 27 | 19 | 114 | 1.46 |

| style | bots | cuts a min | charges a min | step-backs a min | whiffs a min | hits a cut | falls a min |
|---|---|---|---|---|---|---|---|
| aggressive | 18 | 14.8 | 3.29 | 0.60 | 0.78 | 0.70 | 1.65 |
| careful | 15 | 11.7 | 2.47 | 4.32 | 0.82 | 0.56 | 1.76 |
| charger | 18 | 12.6 | 4.84 | 1.45 | 0.94 | 0.51 | 1.57 |
| plain | 21 | 14.0 | 2.57 | 2.30 | 0.82 | 0.60 | 1.93 |

- Reaction (set, a look every): average 0.25 s, good 0.19 s, novice 0.34 s

| piece | falls a min |
|---|---|
| Rook | 2.24 |
| Queen | 1.87 |
| Bishop | 1.81 |
| Knight | 1.75 |
| King | 1.16 |

- Charges a min 3.30, ultimates a min 0.38, king guards a min 0.35 (all bots).

## Errors (grouped)

- none

## Player log errors (grouped)

- 3213 x InvalidOperationException: Instancing is not supported.

- run_bots.py exit: 0
