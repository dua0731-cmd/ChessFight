# sw3 (sword): measured, not verified

- Queue note: Sword Fight round 2 (styles, step-backs, whiffs, 0.2-0.32 s looks), 3 a side; copy sword_report whole, with its player log errors
- Bot code: bot-cloud 5d1cae35a67e; game build main 8a3d849c.
- Args: --seed 51000 --instances 6 --matches 2 --extra=-botWayPartial
- Run tag on the PC: cq_sw3
- Bot DLL: 5e3d02ebd609fb1e (the build's own: 93e849ad3e8fc9b4)
- Finished 2026-12-19 22:25 KST after 2 min wall; runner exit 0.

# Sword Fight bots: cq_sw3 (measured, not verified)

- Matches: 12 logs, 3 a side, seed 51000; ends {'result': 12}; winners {'black': 6, 'white': 6}.
- Falls a match (both sides): median 39; match clock median 240 s; wall a match median 43 s.

| level | bots | cuts a min | hits a min | hits a cut | knocked down a min | falls a min | down % | at the edge % | m a min | lapses a min |
|---|---|---|---|---|---|---|---|---|---|---|
| novice | 8 | 12.6 | 6.66 | 0.53 | 8.90 | 2.03 | 26 | 26 | 96 | 6.66 |
| average | 38 | 13.2 | 7.41 | 0.56 | 7.82 | 1.85 | 26 | 20 | 102 | 3.30 |
| good | 26 | 13.1 | 8.43 | 0.64 | 7.15 | 1.72 | 24 | 20 | 101 | 1.55 |

| style | bots | cuts a min | charges a min | step-backs a min | whiffs a min | hits a cut | falls a min |
|---|---|---|---|---|---|---|---|
| aggressive | 19 | 14.9 | 3.19 | 0.80 | 0.89 | 0.70 | 1.74 |
| careful | 17 | 11.5 | 2.91 | 3.93 | 0.72 | 0.53 | 1.74 |
| charger | 18 | 12.4 | 4.85 | 1.71 | 0.95 | 0.49 | 1.78 |
| plain | 18 | 13.4 | 2.49 | 1.85 | 1.10 | 0.60 | 2.03 |

- Reaction (set, a look every): average 0.25 s, good 0.19 s, novice 0.32 s

| piece | falls a min |
|---|---|
| Rook | 2.17 |
| Queen | 1.98 |
| King | 1.34 |

- Charges a min 3.37, ultimates a min 0.39, king guards a min 0.54 (all bots).

## Errors (grouped)

- none

## Player log errors (grouped)

- none

- run_bots.py exit: 0
