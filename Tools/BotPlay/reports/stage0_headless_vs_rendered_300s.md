# Compare runs: A = C:/cf-gfx/botplay/runs/speed,C:/cf-gfx/botplay/runs/speed_sound_partial,C:/cf-gfx/botplay/runs/v0 (headless [True]), B = C:/cf-gfx/botplay/runs/rendered,C:/cf-gfx/botplay/runs/rendered2 (headless [False]), first 300 s of each match

## Seed 1000: A played 9 times, B 1 times

| measure | A values | A mean | A sd | B values | B inside A? |
|---|---|---|---|---|---|
| falls | [535, 535, 563, 535, 535, 535, 535, 535, 535] | 538.1 | 9.3 | [557] | yes |
| downs | [92, 92, 101, 92, 92, 92, 92, 92, 92] | 93.0 | 3.0 | [76] | NO |
| stuck | [37, 37, 42, 37, 37, 37, 37, 37, 37] | 37.6 | 1.7 | [39] | yes |
| checkpoints | [81, 81, 82, 81, 81, 81, 81, 81, 81] | 81.1 | 0.3 | [80] | yes |
| furthest | [1, 1, 1, 1, 1, 1, 1, 1, 1] | 1.0 | 0.0 | [1] | yes |

## Seed 2000: A played 7 times, B 1 times

| measure | A values | A mean | A sd | B values | B inside A? |
|---|---|---|---|---|---|
| falls | [539, 545, 539, 539, 539, 595, 539] | 547.9 | 20.9 | [576] | yes |
| downs | [62, 60, 62, 62, 62, 68, 62] | 62.6 | 2.5 | [56] | yes |
| stuck | [34, 34, 34, 34, 34, 38, 34] | 34.6 | 1.5 | [38] | yes |
| checkpoints | [93, 104, 93, 93, 93, 89, 93] | 94.0 | 4.7 | [79] | NO |
| furthest | [2, 2, 2, 2, 2, 2, 2] | 2.0 | 0.0 | [1] | NO |

## Seed 3000: A played 5 times, B 1 times

| measure | A values | A mean | A sd | B values | B inside A? |
|---|---|---|---|---|---|
| falls | [558, 558, 574, 551, 558] | 559.8 | 8.5 | [536] | yes |
| downs | [78, 78, 79, 78, 78] | 78.2 | 0.4 | [78] | yes |
| stuck | [42, 42, 41, 43, 42] | 42.0 | 0.7 | [43] | yes |
| checkpoints | [86, 86, 85, 89, 86] | 86.4 | 1.5 | [83] | yes |
| furthest | [1, 1, 1, 1, 1] | 1.0 | 0.0 | [1] | yes |

## Seed 4000: A played 5 times, B 1 times

| measure | A values | A mean | A sd | B values | B inside A? |
|---|---|---|---|---|---|
| falls | [206, 230, 221, 250, 227] | 226.8 | 15.9 | [251] | yes |
| downs | [70, 63, 61, 73, 84] | 70.2 | 9.1 | [71] | yes |
| stuck | [47, 56, 47, 46, 50] | 49.2 | 4.1 | [52] | yes |
| checkpoints | [70, 39, 68, 63, 58] | 59.6 | 12.4 | [55] | yes |
| furthest | [2, 1, 2, 2, 2] | 1.8 | 0.4 | [2] | yes |

## Seed 5000: A played 3 times, B 1 times

| measure | A values | A mean | A sd | B values | B inside A? |
|---|---|---|---|---|---|
| falls | [489, 489, 489] | 489.0 | 0.0 | [524] | yes |
| downs | [116, 116, 116] | 116.0 | 0.0 | [96] | NO |
| stuck | [36, 36, 36] | 36.0 | 0.0 | [39] | yes |
| checkpoints | [104, 104, 104] | 104.0 | 0.0 | [103] | yes |
| furthest | [2, 2, 2] | 2.0 | 0.0 | [2] | yes |

## Seed 6000: A played 3 times, B 1 times

| measure | A values | A mean | A sd | B values | B inside A? |
|---|---|---|---|---|---|
| falls | [395, 396, 395] | 395.3 | 0.6 | [461] | NO |
| downs | [64, 67, 64] | 65.0 | 1.7 | [73] | yes |
| stuck | [31, 30, 31] | 30.7 | 0.6 | [37] | NO |
| checkpoints | [120, 119, 120] | 119.7 | 0.6 | [105] | NO |
| furthest | [2, 2, 2] | 2.0 | 0.0 | [2] | yes |

**23 of 30 B values inside A's spread.** Few plays a seed make the spread rough: read a NO next to a wide A range as "look again", not as a difference.

## Across seeds: B against A's mean, in % (+ = more in B)

| measure | each seed | mean | seeds higher / lower |
|---|---|---|---|
| falls | +4, +5, -4, +11, +7, +17 | +6.5 | 5 / 1 |
| downs | -18, -11, -0, +1, -17, +12 | -5.5 | 2 / 4 |
| stuck | +4, +10, +2, +6, +8, +21 | +8.5 | 6 / 0 |
| checkpoints | -1, -16, -4, -8, -1, -12 | -7.0 | 0 / 6 |
| furthest | +0, -50, +0, +11, +0, +0 | -6.5 | 1 / 1 |
