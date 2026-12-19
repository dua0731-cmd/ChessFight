# R1097 Royal kitchen sounds

User 12-19: "나이트 마구간이랑 왕실 초상화 사운드 작업이랑 같이 1번 부터 시작" (the list: Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_SFX.md;
the way: the knight stables' R1072, ArtSource/PawnRush/KnightStables/Sound, and the portrait gallery's R1083). Beat ① (the plate
racks) first, with its floor (the dresser's oak tiers: WoodFloor and the gallery's board knock PgWoodLand, one take for one thing).

ElevenLabs flow "MJI92LYa3FgxFZjV8iiX", model `eleven_text_to_sound_v3`, 4 takes a prompt, default length, prompt_influence 0.3,
loop off. Takes: `raw/<kind>_<n>.mp3` (not in git; `sessions.txt` keeps each take's run session). `bake.py` picks by the numbers,
or what `picks.json` names (`{"wet_drip": 3}`), and writes `Assets/Resources/RoyalKitchenSfx/<File>.wav`; every take trimmed the
same way goes to `takes/` for listening. **Not heard by the user yet; picked by the numbers.** The warnings (A1 wet_drip, A2
plate_lean) are the user's to pick by ear (the list's section 6, item 7). Every prompt ends "close-mic, dry, short, no music, no
voice".

| kind | file | picked | game length (s) | volume in code | when (s into a row's 6 s from its `RackAt`, gap o at o x 3 s) | prompt |
|---|---|---|---|---|---|---|
| wet_drip | `RkWetPlateDrip` | 2 | 0.60 | 0.895 | A1: 2.4 (the wet plates held over the gap, the warning) | A stack of big wet ceramic plates held up in the air, water dripping off them in quick heavy drops onto wood, a faint wet porcelain squeak |
| plate_lean | `RkPlateLean` | 1 | 0.42 | 1.0 | A2: 0.9, rows 1 - 2 (the handful leans on the rack below; its gap opens 0.6 s later). The takes roll in for 1 - 2 s: only 0.12 s before - 0.4 s after the clunk | A stack of large heavy ceramic plates rolling to a stop and tipping against a wooden plate rack, one solid wooden clunk with a porcelain clink |
| handful_pull | `RkHandfulPull` | 4 | 0.50 | 0.798 | B1: 0, row 1 (the washer pulls the handful) | A handful of ten large dry ceramic plates pulled out of a wooden plate rack in one go, stacked porcelain clinking and rattling |
| handful_knock | `RkHandfulKnock` | 4 | 0.47 | 1.0 | B2: 0, rows 2 - 3 (knocked out by the row above's) | Heavy ceramic plates knocked out of a wooden rack by other plates falling against them, one sharp porcelain clash and rattle, nothing breaks |
| plate_crash | `RkPlateCrash` | 2 | 0.82 | 0.605 | B3: 0.55, rows 1 - 2 (onto the oak tier below) | A stack of thick heavy ceramic plates dropping a short way onto thick oak planks, a loud ceramic clatter on wood, nothing breaks |
| plate_crash_stone | `RkPlateCrashStone` | 1 | 0.72 | 1.0 | B3: 0.55, row 3 (onto the scullery's flagstones) | A stack of thick heavy ceramic plates dropping a short way onto a stone flagstone floor, a loud hard ceramic clatter on stone, nothing breaks |
| plate_shatter_stone | `RkPlateShatterStone` | 4 | 0.69 | 1.0 | B3: 0.55, row 3 - since 12-19 (the user: "최종 밑은 깨지게 해줘") the last tier's plates break on the flagstones and the pieces skid on north, so this plays there in place of plate_crash_stone, and row 3's roll (plate_roll_stone) is not played | A handful of thick heavy ceramic plates dropping a short way onto a stone flagstone floor and shattering, one loud porcelain smash, then sharp shards skittering and tinkling across the stone and settling, close-mic, dry, short, no music, no voice |
| plate_roll | `RkPlateRoll` | 3 | 0.35 | 0.796 | B4: 0.55 - 0.9, rows 1 - 2 | Big ceramic plates rolling on their rims across wooden planks, a fast rumbling porcelain rattle |
| plate_roll_stone | `RkPlateRollStone` | 1 | 0.70 | 0.612 | B4: 0.55 - 1.25, row 3 (into the first drum) | Big ceramic plates rolling on their rims across a stone flagstone floor and away, a fast hard rumbling porcelain rattle fading off |
| plate_hit | `RkPlateHit` | 3 | 0.18 | 1.0 | B5: a pawn the rolling plates knock down (course hit 80, every PC) | Small wooden toy figure knocked over by rolling heavy ceramic plates, a hard porcelain thump then a light wooden tumble |
| wet_plate_in | `RkWetPlateIn` | 2 | 0.44 | 1.0 | B6: 0 of the other gap's half (3.0 · 6.0 of the gap's own) | Wet ceramic plates sliding down into a wooden rack slot and seating, one wet clack with a small water splash |
| wet_plate_push | `RkWetPlatePush` | 1 | 0.29 | 1.0 | B7: a pawn the wet plates push back (course hit 81, every PC) | Small wooden toy figure shoved back by a stack of wet plates, a short wet slap and a light wooden scuff |

Beat ② (12-20, the user: "확인 다음 사운드"): the pot drums and the brushes, with the drums' floor. Same flow and model; the loops
(drum_roll, crank_gear) in ElevenLabs loop mode (4 s / 3 s, prompt influence 0.45), the barrel steps 4 s takes at influence 0.5. The one-shots
came 2 - 6 s long with their moment late, so `bake.py` cuts each round its loudest moment (`AROUND`). When: the drums' 14 s
(`DrumSpin`), each brush's 9.6 s from its turn in `BrushOrder` (2.4 s each). **Not heard by the user yet; picked by the numbers.** A3
crank_swap and A4 brush_swing are the user's to pick by ear.

| kind | file | picked | game length (s) | volume in code | when | prompt |
|---|---|---|---|---|---|---|
| crank_swap | `RkCrankSwap` | 1 | 0.80 | 0.664 | A3: 5.6 · 12.6 (the crank changing hands, the warning), at the crank wheel | A giant wooden crank wheel's grip changing hands: a palm slapping a worn oak handle, an iron ratchet pawl clicking three times, the big wheel creaking as it slows |
| brush_swing | `RkBrushSwing` | 1 | 0.55 | 0.501 | A4: 0.5 s before a brush's turn (swung in over the screen), at its gap | A long soaking wet scrubbing brush on a wooden pole swung down through the air into a gap between two big barrels, one quick bristle whoosh with water flicking off |
| drum_roll | `RkDrumRoll` | 4 (loop) | 4.00 | 0.395 (RMS -30) | B8: while the drums turn (0 - 6.4 · 7 - 13.4), one per drum at its axis' point nearest the ear | A huge wet oak barrel lying on its side turning steadily on wooden rollers: rumbling wooden staves, iron hoops grinding softly over iron collars, water sloshing inside, steady |
| drum_stop | `RkDrumStop` | 1 | 0.57 | 1.0 | B9: 6.4 · 13.4, at the middle drum | A huge rolling wooden barrel on wooden rollers jolting to a stop: one deep wooden thunk and a short iron squeal |
| drum_start | `RkDrumStart` | 1 | 0.70 | 0.767 | B10: 7 · 0, at the middle drum | A huge wooden barrel on wooden rollers lurching into motion the other way: a heavy wooden creak then a low wooden rumble starting |
| crank_gear | `RkCrankGear` | 3 (loop) | 3.00 | 0.314 (RMS -32) | B11: with B8, at the crank wheel | A large wooden crank wheel and heavy iron gear teeth turning steadily behind a stone wall: rhythmic deep gear clatter and a creaking oak shaft, steady |
| brush_scrub | (none since 12-20) | - | - | - | was B12 - its takes scrub four times in 0.8 s (the user: "솔로 닦을 때 사운드가 안맞아 1번 닦을 때 사운드는 여러번 슥삭슥삭 거려"); kept as a draft | One hard stroke of a big stiff wet scrubbing brush across wet wooden boards: a fast scratchy bristle scrape with soapy water splashing |
| brush_sweep | `RkBrushScrub` | 5 (one stroke, loudest 0.4 s in) | 0.80 | 0.487 | B12: 0 · 0.8 · 1.6 of a brush's turn (each swing across its gap), at the head. 8 takes of 1 s (influence 0.5), takes 1 - 4 the first prompt, 5 - 8 the second; `bake.py` counts each take's strokes (`STROKES`) and passes over any with more than one | 1 - 4: A single slow sweep of a big stiff wet scrubbing brush pushed once across wet wooden boards from one side to the other: one smooth continuous bristle swish that swells and fades, with a soapy wet hiss, only one stroke, not repeated · 5 - 8: One long push-broom stroke with a giant wet bristle brush sliding along a soaked oak floor, a single continuous scrape-swish rising and falling, then silence, one stroke only |
| brush_out | `RkBrushOut` | 2 | 0.65 | 0.308 | B14: 2.4 of a brush's turn (drawn out and up), at its gap | A long wooden brush pole lifted out of a barrel and swung up and aside: a low airy whoosh, then water dripping |
| brush_hit | `RkBrushHit` | 4 | 0.38 | 0.898 | B15: a pawn a brush knocks down (course hit 82, every PC; pushed only: x0.45) | Small wooden toy figure swatted over by a big wet scrubbing brush: a wet bristle slap then a light wooden tumble |
| barrel_land | `RkBarrelLand0 - 2` | 4, 2, 3 | 0.3 - 0.4 | 1.0 | C4: a landing inside a drum (CourseSurfaceSound.land) | A small wooden figure jumping down and landing on the curved wet wooden floor inside a huge hollow barrel lying on its side: one hollow wooden boom with a wet slap |
| barrel_walk | `RkBarrelStep0 - 5` | steps cut from takes 1, 2, 4 | 0.11 - 0.22 | 0.5 (code) | C-1: a step inside a drum, walking or running (CourseSurfaceSound.step), each at -20 dB (50 ms) | Footsteps of a small light figure walking inside a huge hollow wet wooden barrel: about eight separate steps, each a soft hollow wooden thump that booms a little in the barrel, with a faint wet splat (4 s, influence 0.5) |

Run: `uv run --no-project --python <a uv Python 3.12> --with miniaudio --with numpy python -I bake.py <this folder> <project root>`
(on this PC uv's `--python 3.12` link is broken: give `C:/Users/Makebot2/AppData/Roaming/uv/python/cpython-3.12.16-windows-x86_64-none/python.exe`).
Download: `creative_get_flow_run_status` with the run's session ids gives each take's `download_url` (curl it to `raw/`).
