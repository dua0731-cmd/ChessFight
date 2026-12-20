# R1098 Royal clock tower sounds

User 12-19: "나이트 마구간이랑 왕실 초상화 사운드 작업이랑 같이 1번 부터 시작" (the list: Docs/PawnRush/PAWN_RUSH_ROYAL_CLOCK_TOWER_SFX.md;
the way: the knight stables' R1072 and the portrait gallery's R1083). Beat ① first, the pendulum pit: the tower's tick and tock (A1)
and the pendulum's sounds (B1 - B4); the pit's sand steps and landings are the stables' shared sand takes (C1, `SandFloor` on
`CT sand pit`).

ElevenLabs flow "R1098 왕실 시계탑 소리" (`cDvFHH5DkelD3DAnCcSf`), model `eleven_text_to_sound_v3`, 4 takes a prompt, default length,
prompt_influence 0.3, loop off. Takes: `raw/<kind>_<n>.mp3` (not in git). `bake.py` picks by the numbers, or what `picks.json` names
(`{"tick": 3}`), and writes `Assets/Resources/RoyalClockTowerSfx/<File>.wav`; every take trimmed the same way goes to `takes/` for
listening. **Not heard by the user yet; picked by the numbers.** The tick and the tock are the user's to pick by ear: the tock must be
clearly lower than the tick (which causeway is open is heard by it).

| kind | file | picked | game length (s) | volume in code | when (s into the pendulum's 5 s cycle) | prompt |
|---|---|---|---|---|---|---|
| tick | `CtTick` | 2 | 0.14 | 1.0 | 0 (even ticks: the lens through the bottom going east), at the escapement (4, 9.7, 36), 3 - 60 m | A large antique tower clock escapement, one single crisp bright tick: a brass escape wheel tooth catching a steel pallet, a small wooden knock of the oak case, then silence, close-mic, dry, short, no music, no voice |
| tock | `CtTock` | 1 | 0.29 | 1.0 | 2.5 (odd ticks: going west), the same place | A large antique tower clock escapement, one single deep tock: the other steel pallet catching the brass escape wheel, lower and rounder than a tick, a hollow wooden knock of the oak case, then silence, close-mic, dry, short, no music, no voice |
| lens_swoosh | `CtLensSwoosh` | 2 | 1.51 | 0.239 | 0.662 s before each tick (its loudest point on the tick), at the lens's lowest point, 3 - 22 m | A giant heavy brass pendulum disc swinging past close by once, a deep rising and falling whoosh of displaced air, heaviest in the middle, close-mic, dry, short, no music, no voice |
| sand_draught | `CtSandDraught` | 3 | 1.20 | 0.24 | its loudest point 0.08 s after each tick (build-up cut to 0.45 s), on the sand under the lens, 2 - 12 m | A short gust of air sweeping low across a dry sand pit, fine sand hissing across the surface and a few grains pattering down, close-mic, dry, short, no music, no voice |
| lens_hit | `CtLensHit` | 3 | 0.61 | 1.0 | a pawn the lens knocks away (course hit 80, every PC), 3 - 24 m | A heavy swinging brass pendulum disc knocking a small wooden toy figure away, one deep metallic bonk then a light wooden tumble, close-mic, dry, short, no music, no voice |
| suspension_creak | `CtSuspensionCreak` | 3 | 0.36 | 0.43 | 1.25 · 3.75 (each end of the swing), at the pivot (0, 8.3, 36), 2 - 10 m | The old iron pivot of a heavy hanging pendulum turning at the end of its swing, one small dry metal creak, close-mic, dry, short, no music, no voice |

Run: `uv run --no-project --python <a uv Python 3.12> --with miniaudio --with numpy python -I bake.py <this folder> <project root>`
(on this PC uv's `--python 3.12` link is broken: give `C:/Users/Makebot2/AppData/Roaming/uv/python/cpython-3.12.16-windows-x86_64-none/python.exe`).
Download: `creative_get_flow_run_status` with the run's session ids gives each take's `download_url` (curl it to `raw/`).
The portrait gallery's bake.py with two changes: it reports each one-shot's `lead` (its loudest point after the clip's start; the code
starts a swelling sound that much early), and a swelling sound's build-up is cut to `LEADMAX` (the draught lies under every tick,
2.5 s apart).

## ② the winding drums (12-19, user: "확인 2번")

Beat ① checked by the user. 4 takes a prompt; the wind and the weight's rise asked at 4.5 s, the weight's fall at 2.5 s (kept whole:
`WHOLE`, scored by how even they are, `STEADY`). The crank's clack and the let-go's pawl come 0.67 · 0.70 s into their clips: the
code starts them that much early, so the clack is on the warning's start (5.4 s) and the pawl on the wind's end (4 s). Each landing
is three takes of one prompt (`SAME`: the best three). The machine room's oak floors land with the portrait gallery's
`PgWoodLand0 - 2` (one take for one thing).

| kind | file | picked | length | volume | when (s into a drum's 6 s cycle) | prompt |
|---|---|---|---|---|---|---|
| crank_grip | `CtCrankGrip` | 3 | 1.19 | 0.786 | its clack at 5.4 (the warning, 0.6 s before the wind), at the crank | A heavy iron winding crank on an old tower clock gripped and set: a ratchet pawl lifted with one firm metallic clack and a short squeak of the iron handle, close-mic, dry, short, no music, no voice |
| drum_wind | `CtDrumWind` | 3 | 4.0 | 0.608 | 0 - 4, at the drum's middle, 3 - 20 m | A clockmaker winding a big wooden tower clock drum by hand crank: a steady fast ratchet clicking about nine times a second, the drum's low wooden rumble as it turns, a thick rope coiling on with creaks, steady, close-mic, dry, no music, no voice |
| drum_stop | `CtDrumStop` | 1 | 1.25 | 0.867 | its pawl at 4.0, at the crank | A winding crank let go on a big wooden clock drum: a ratchet pawl dropping into place with one solid clack and the heavy drum stopping with a wooden thud, close-mic, dry, short, no music, no voice |
| drum_jolt | `CtDrumJolt` | 4 | 0.51 | 1.0 | a tick in the rest (4 - 6), at the drum | A large wooden clock drum jerking back one gear tooth under a heavy weight: a single iron gear clunk and a hollow wooden knock, close-mic, dry, short, no music, no voice |
| weight_rise | `CtWeightRise` | 4 | 3.96 | 0.387 | 0 - 4, in the shaft under the drum's rope, 3 - 16 m | A heavy iron clock weight hauled slowly up a stone shaft on a rope through a pulley block: a slow pulley squeal, the thick rope straining, the weight swaying slightly, steady, close-mic, dry, no music, no voice |
| weight_lower | `CtWeightLower` | 4 | 2.0 | 0.342 | 4 - 6, at the clock barrel, 3 - 14 m | A rope paying out smoothly from a small iron clock barrel as a heavy weight sinks down a shaft: soft rope hiss and a gently turning pulley, close-mic, dry, no music, no voice |
| drum_land | `CtDrumLand0 - 2` | 1 · 4 · 3 | 0.55 - 0.57 | 0.58 (landGain) | a landing on a drum's back (C4) | A small wooden figure landing on top of a big hollow wooden drum with iron hoops, one hollow wooden boom with a faint iron hoop ring, close-mic, dry, short, no music, no voice |
| brass_land | `CtBrassLand0 - 2` | 2 · 1 · 4 | 0.25 - 0.39 | 1.0 (landGain) | a landing on a bearing block's brass cap (C3) | A small wooden figure landing on a brass-capped stone block, one bright metallic clank with a dull stone thud under it, close-mic, dry, short, no music, no voice |

## ③ the oiler and the great bell (12-19, user: "확인 3번")

Beat ② checked by the user. 4 takes a prompt. The bell is kept whole for 7 s (it rings on to the next strike, 7.5 s); the
roof's slide 1.2 s from its first sound (the most even scrape wins); the loops are ElevenLabs loop-mode takes kept as they
come (`NATIVE`). The first beam-climb prompt gave sparse thumps with silence between (no loop): asked again, 4 more takes
(`climb_beam_5 - 8`), take 6 picked. The pawn's climb of the oiler's ladders is the portrait gallery's `PgClimbLadder` (the
stables use it too: one take for one thing) - the clock tower's own ladder-climb takes (`climb_ladder_1 - 4`) were made
and are not used.

| kind | file | picked | length | volume | when | prompt |
|---|---|---|---|---|---|---|
| oiler_step | `CtOilerLadder` | 1 | 1.78 | 0.898 | 0 and 3.7 s into his 10.1 s round, at the ladder | Someone stepping onto an old wooden ladder carrying a brass oil can: one wooden rung creaks under the weight, oil sloshes inside the can, the can's brass handle rattles, close-mic, dry, short, no music, no voice |
| oiler_climb | `CtOilerClimb` (loop) | 3 | 3.0 | 0.867 | while he is on a ladder (0 - 2.2, 3.7 - 6.6), at him | Someone climbing an old wooden ladder steadily while carrying a brass oil can: rung creaks at each step, soft oil slosh, even pace, close-mic, dry, seamless loop, no music, no voice |
| oiler_knock | `CtOilerKnock` | 3 | 0.29 | 1.0 | a pawn he knocks off (course hit 81) | A small wooden toy figure knocked off a wooden ladder by a passing worker: one sharp wooden clack and a hollow tin oil can bump, close-mic, dry, short, no music, no voice |
| oil_drip | `CtOilDrip` | 4 | 0.36 | 0.33 | a drop reaching the floor (RoyalClockTowerFx.OilDripped) | A single drop of thick machine oil falling onto a wooden floor, one small soft wet drip, close-mic, dry, very short, no music, no voice |
| hammer_notch1 | `CtHammerNotch1` | 3 | 1.21 | 0.904 | the first notch, its clack (0.61 s in) as the notch settles (0.9 s after the drawing tick) | The striking train of an old tower clock lifting a big bell hammer by one notch: a short iron gear-wheel whirr, then one iron pawl clack locking it, close-mic, dry, short, no music, no voice |
| hammer_notch2 | `CtHammerNotch2` | 4 | 1.50 | 1.0 | the second notch (the warning), its clack 0.9 s in | The striking train of an old tower clock drawing a big spring-loaded bell hammer back a second notch under more tension: a tighter, higher, strained gear whirr and a sharp heavy pawl clack, the spring creaking taut, close-mic, dry, short, no music, no voice |
| bell_strike | `CtBellStrike` | 1 | 6.89 | 0.749 | the strike (5.4 s into the 7.5 s cycle), at the bell, 5 - 90 m | A huge bronze tower bell struck once by a spring-loaded iron hammer: a brief metallic snap of release, one enormous deep bong, the hammer bouncing off twice with tiny ting-ting, then a long rich ring-out fading away, natural ring-out, no music, no voice |
| frame_shake | `CtFrameShake` | 2 | 1.46 | 0.678 | the strike, at the walked beam nearest the ear | A massive oak bell frame shaking right after its bell is struck: thick timbers humming and knocking, brass joint plates rattling, a little grit trickling, close-mic, dry, short, no music, no voice |
| shaken_off | `CtShakenOff` | 4 | 0.20 | 1.0 | a pawn the frame shakes off (course hit 82) | A small wooden toy figure shaken off a vibrating oak beam: a wooden rattle and one dull thump, close-mic, dry, short, no music, no voice |
| grit_fall | `CtGritFall` | 3 | 2.69 | 0.574 | the strike, in the bell well | Dust and small grit trickling down from old wooden beams onto a stone floor after a jolt, faint dry patter fading out, close-mic, dry, short, no music, no voice |
| climb_beam | `CtClimbBeam` (loop) | 6 | 3.0 | 0.558 (climbGain) | a pawn climbing a frame beam's side | Continuous quick scrambling up a thick wooden beam: steady dull hand and knee thumps on solid oak, about five per second with no gaps, a faint brass scrape now and then, close-mic, dry, seamless loop, no music, no voice |
| roof_slide | `CtRoofSlide0` | 3 | 0.71 | 1.0 (landGain) | a landing on the bell roof's slates | A small wooden figure landing on a steep slate roof and sliding down it: a light wooden knock then a rattling scrape over slate tiles for about a second, close-mic, dry, short, no music, no voice |
| climb_ladder (not used) | - | - | - | - | - | A small wooden figure climbing a wooden ladder quickly: light wooden hand taps on the rungs at an even quick pace and soft rung creaks, close-mic, dry, seamless loop, no music, no voice |

## ③→④ the louvres and ④ the noon chime hammers (12-19, user: "확인 다음 사운드")

Beat ③ checked by the user. 4 takes a prompt. The bell-ringer's cord and a pawn let go by the louvres have their build-up
cut to 0.25 / 0.2 s (`LEADMAX`); the chime note is kept whole for 6 s and played at five pitches (row 1 - 5: 0, +2, +4,
+7, +9 semitones; no random pitch on a note); the louvre climb is a loop-mode take kept whole (`NATIVE`); the net's three
landing takes come from one prompt (`SAME`).

| kind | file | picked | length | volume | when | prompt |
|---|---|---|---|---|---|---|
| louvre_cord | `CtLouvreCord` | 3 | 1.00 | 0.762 | the warning (4.2 s into the louvres' 8 s), its squeal on the mark | A rope pulled through a small wooden pulley block high in a bell tower: one sharp pulley squeal, then wooden louvre slats rattling in their latches, close-mic, dry, short, no music, no voice |
| louvre_open | `CtLouvreOpen` | 3 | 0.61 | 0.844 | 0 s, the slats lifting open | Seven wooden louvre slats of a bell tower window tilting open together: a quick wooden rattle ending in one firm knock, a rope slackening, close-mic, dry, short, no music, no voice |
| louvre_shut | `CtLouvreShut` | 2 | 0.33 | 1.0 | 5 s, the slats slamming shut | Seven wooden louvre slats slamming shut one after another in quick succession, tak-tak-tak-tak and a final flat clack, a puff of dust, close-mic, dry, short, no music, no voice |
| louvre_drop | `CtLouvreDrop` | 2 | 0.58 | 1.0 | a pawn the shutting louvres let go (course hit 83) | A small wooden figure losing its grip and sliding down a row of closed wooden slats: a short scraping wooden rattle, close-mic, dry, short, no music, no voice |
| climb_louvre | `CtClimbLouvre` (loop) | 4 | 3.0 | 1.0 (climbGain) | a pawn climbing the open louvres | Continuous quick climbing up tilted wooden louvre slats: light hand taps on thin wood about five per second with no gaps, each slat clicking slightly in its latch, close-mic, dry, seamless loop, no music, no voice |
| lever_creak | `CtLeverCreak` | 4 | 0.38 | 0.791 | someone stepping on a lever, and again past its trip point (all ten levers alike) | A heavy oak lever on an iron pivot taking weight as someone steps onto it: one short wooden creak and a faint iron latch tick, close-mic, dry, short, no music, no voice |
| catch_slip | `CtCatchSlip` | 1 | 0.18 | 1.0 | a lever struck, at its pivot | A shallow iron catch slipping free under load: one sharp metallic clack, close-mic, dry, very short, no music, no voice |
| lever_swing | `CtLeverSwing` | 4 | 0.74 | 0.486 | a lever struck, at its pivot | A heavy wooden hammer lever swinging down fast on its pivot: one deep heavy whoosh with a wooden creak, close-mic, dry, short, no music, no voice |
| chime | `CtChime` | 2 | 5.78 | 1.0 | 0.4 s after a strike, at that row's bell, 5 - 70 m, the row's pitch | A medium bronze chime bell struck once by a wooden hammer that stays resting against it: one clear musical bell tone, then a humming buzzing ring-out that slowly fades, natural ring-out, no music, no voice |
| catch_gold | `CtCatchGold` | 2 | 0.17 | 0.636 | a good lever crossed, at its pivot | A small brass catch snapping into place on a wooden lever: one bright clean click with a tiny ring, close-mic, dry, very short, no music, no voice |
| net_land | `CtNetLand0 - 2` | 4 · 1 · 3 | 0.49 · 0.47 · 0.43 | 0.93 (landGain) | a fall into the net under the hammers | A small wooden figure dropping into a taut rope safety net: a springy rope stretch, two small bounces, a rope creak, close-mic, dry, short, no music, no voice |

## ⑤ the chasing minute hand (12-19, user: "확인 다음 사운드")

Beats ③→④ and ④ checked by the user. 4 takes a prompt. The warning's and the scrape's takes came long (several clunks, a
1.5 s scrape loudest late): their build-up is cut to 0.15 / 0.25 s before the loudest point (`LEADMAX`), so the scrape's peak
lands on the sweep (0.2 s after the tick) and the warning's clunk 0.6 s before the hand moves. The step's clunk is 0.04 s into
its take: it lands as the Step ends (0.4 s). The numeral ledges and the bridge are stone: the default steps and landings.

| kind | file | picked | length | volume | when (s into a tick) | prompt |
|---|---|---|---|---|---|---|
| hand_warn | `CtHandWarn` | 1 | 0.75 | 1.0 | its clunk at 1.9 (HandWarn before the tick), only before a tick onto a ledge (XII .. V), at the arbor, 4 - 40 m | Behind a huge tower clock dial, a heavy iron gear train catching its warning before it moves: one deep iron click-clunk and a short ratcheting creak, then holding still, close-mic, dry, short, no music, no voice |
| hand_step | `CtHandStep` | 2 | 0.69 | 1.0 | every tick, its clunk at 0.4 (the Step's end), at the spade's numeral, 5 - 50 m | A giant iron minute hand on a tower clock face jumping forward one step: a heavy deep clunk as it drops into place, with a metallic clatch of big gears behind the dial, close-mic, dry, short, no music, no voice |
| spade_scrape | `CtSpadeScrape` | 2 | 0.78 | 0.628 | its loudest at 0.2 (the sweep) on a ledge tick, at that ledge, 3 - 30 m | A heavy iron blade sweeping fast across a cream stone ledge: one rough stone scrape and loose grit spilling off the edge into the air, close-mic, dry, short, no music, no voice |
| hand_swept | `CtHandSwept` | 3 | 0.58 | 1.0 | a pawn swept off (course hit 84, every PC), 3 - 30 m | A small wooden toy figure swept off a high stone ledge by a heavy iron blade: one dull wooden knock against iron, then a short falling whoosh away into open air, close-mic, dry, short, no music, no voice |

### ⑤ re-take (12-19, user: "큰 시계침 소리가 맷돌 소리 같아 교체 해")

The step's gear clatch and the stone scrape read as a millstone grinding. Both re-taken, nothing grinding: a clean escapement
tock for the step, a whoosh with one iron clang for the sweep. The old takes are in `raw/replaced_1219/`. Picked by the numbers;
the leads moved to the code (`HandStepLead` .05, `ScrapeLead` .07), the scrape's volume 1.0 (was .628).

| kind | file | picked | length | volume | prompt |
|---|---|---|---|---|---|
| hand_step | `CtHandStep` | 1 | 0.70 | 1.0 | A huge tower clock's minute hand jumping one minute forward: one crisp heavy iron TOCK with a short bright metallic ring fading out, like a giant clock escapement, no grinding, no rumble, close-mic, dry, short, no music, no voice |
| spade_scrape | `CtSpadeScrape` | 3 | 0.77 | 1.0 | A giant iron clock hand swinging fast past a stone ledge: a quick heavy air whoosh with a single short metallic clang as the blade clips the edge, ringing briefly, no grinding, no scraping, no rumble, close-mic, dry, short, no music, no voice |

## D the ambience (12-19, user: "확인 다음 사운드" after ⑤)

Beat ⑥ (the upper palace bridge) has no device, so the next sounds are section D. ElevenLabs loop mode (`loop` true,
`duration_seconds` the list's length, prompt_influence 0.45), 4 takes each (the machine room's 4th was still running: 3), kept
whole, picked by the numbers. `RoyalClockTowerAmbience`: one 2D room tone for the part of the tower the camera is in (1.2 s
crossfade), the going train 3D at the escapement (4, 9.7, PivotZ), 2 - 12 m.

| kind | file | picked | length | volume | where | prompt |
|---|---|---|---|---|---|---|
| pit_tone | `CtPitTone` | 1 | 12 | 0.249 | D1 the pit and ground floor (y < 6.5) | Room tone of a tall stone room at the bottom of a clock tower: low hollow air, fine sand faintly shifting, big wooden machinery heard muffled through the ceiling, a thin rope creaking now and then, quiet and even, no ticking, seamless loop, no music, no voice |
| machine_tone | `CtMachineTone` | 1 | 12 | 0.249 | D2 the machine room (6.5 - 13) | Room tone inside an old tower clock machine room: oiled wooden shafts creaking softly, distant smooth gear rumble with no regular ticking, the hollow air of a deep weight shaft, quiet and even, seamless loop, no music, no voice |
| going_train | `CtGoingTrain` | 3 | 6 | 0.212 | D3 at the escapement, 3D 2 - 12 m | Close to a running brass clock gear train: a very soft continuous whir of small brass wheels turning smoothly, steady, no ticking, no clicks, seamless loop, no music, no voice |
| loft_tone | `CtLoftTone` | 1 | 12 | 0.276 | D4 the bell loft (13 - 21.5) | Room tone of a dark high bell loft in a clock tower: wind whistling softly through wooden louvres, a very low lingering hum of a great bronze bell, old oak beams creaking now and then, quiet and even, seamless loop, no music, no voice |
| belfry_wind | `CtBelfryWind` | 1 | 12 | 0.927 | D5 the open top (over 21.5) and the louvre sill | An open bell cote on top of a tower at noon: steady wind under open sky, small bronze bells faintly humming in the wind, a few pigeon wing flaps far off, seamless loop, no music, no voice |
| yard_tone | `CtYardTone` | 3 | 15 | 0.333 | D6 the clock yard (south of the tower) | A sunny castle courtyard on a festival day at noon: birdsong, distant festival drums, a far brass fanfare and church bells, light breeze over stone walls, no voices, no crowd, seamless loop, no music melody up close |
| dial_wind | `CtDialWind` | 4 | 12 | 0.314 | D7 out on the north dial (over 12.8) | Strong wind high on the outside of a clock tower over a deep valley, gusts brushing a huge metal clock face, a hollow empty echo far below, seamless loop, no music, no voice |
| bridge_tone | `CtBridgeTone` | 1 | 15 | 0.249 | D8 the porch, gate tower and bridge | Wind on a high stone bridge between palace towers, a hollow echo under a stone gate arch, distant festival drums and bells far away, no voices, seamless loop, no music, no voice |

## C-1 놋쇠 받침 · 드럼 등 발소리, 다리 머리 처마 (12-20, 사용자: "같이 만들기" · "붙이기")

쇠 받침의 놋쇠 뚜껑(`CT bearing block 1` · `2`, 목록의 "새 `MetalFloor`")과, 사용자가 목록 정할 것 2에서 고른 대로 감는 드럼 등(`CT winding drum 1 - 3 body`)이 제 테이크로 걷는다. 공용 코드는 안 바꿈: 왕궁 주방이 12-20에 더한 `CourseSurfaceSound.step`(주방 통 발소리와 같은 길) — `RoyalClockTowerSound.MarkMachineRoom`이 이미 있던 착지(`CtBrassLand0 - 2` · `CtDrumLand0 - 2`) 옆에 `step`(테이크 6, 크기 0.5)을 붙인다. 흐름은 위와 같고, 프롬프트마다 4테이크 · 4초 · prompt influence 0.5(주방 통 발소리 설정), 세션 id는 `sessionsC.txt`. `bake.py <이 폴더> <프로젝트 루트> steps`는 발소리만 자른다(다른 소리는 그대로): 주방의 걸음 자르기로 가장 또렷한 6개(0.1초 넘는 것만 — 그 하한 없이 돌렸더니 0.04 · 0.07초 조각이 끼었음), 각각 −20 dB(50 ms)로 맞춤. 숫자로 골랐고 아무도 안 들음.

| 종류 | 파일 | 자른 테이크 | 길이 | 크기 | 어디 | 프롬프트 |
|---|---|---|---|---|---|---|
| brass_walk | `CtBrassStep0 - 5` | 2 · 4 · 4 · 3 · 2 · 1 (걸음 44개 중) | 0.22 | 0.5 (코드) | 쇠 받침 놋쇠 뚜껑 위 걷기 · 달리기 | Footsteps of a small light wooden figure walking on a thick polished brass plate set on a stone block: about eight separate steps, each a light bright metallic tap with a short clean ring, a faint dull stone thud under it, close-mic, dry, no music, no voice |
| drum_walk | `CtDrumStep0 - 5` | 2 · 3 · 2 · 2 · 3 · 1 (걸음 40개 중) | 0.22 | 0.5 (코드) | 감는 드럼 등 위 걷기 · 달리기(`WoodFloor`보다 앞섬) | Footsteps of a small light wooden figure walking on the curved back of a huge hollow dry oak drum bound with iron hoops: about eight separate steps, each a boomy hollow wooden knock that resonates inside the empty drum, now and then a faint iron hoop ring, close-mic, dry, no music, no voice |

목록 C5는 다리 머리 처마(`CT porch eave (west)` · `(east)`)도 적었는데, 목록과 코드를 맞춰 보니 표시가 없었다 — 이제 종 지붕처럼 착지가 슬레이트 미끄러짐(`CtRoofSlide0`, 새 테이크 없음).

## E 지붕 위 까마귀 (12-20, 사용자: "옥상에 비둘기 같은 연출 메모 적어 둔거 있어 시작해")

`PLAN.md` 17절 1안. 흐름은 위와 같고 세션 id는 `sessionsE.txt`. 울음은 네 테이크를 모두 쓴다(`SAME`으로 점수 순서 1 ~ 4등). D5는 같은 길이 · 설정으로 새 없는 테이크를 다시 받아 숫자로 골랐다(옛 테이크는 `raw/old/`). 아무도 안 들음.

| 종류 | 파일 | 고른 테이크 | 길이 | 크기 | 어디 | 프롬프트 |
|---|---|---|---|---|---|---|
| crow_caw | `CtCrowCaw0 - 3` | 3 · 2 · 4 · 1 | 1.8 ~ 2.8 | 0.677 · 0.608 · 0.584 · 0.613 | 우는 까마귀 자리, 3D 6 ~ 75 m | A single large black crow perched on a high stone tower roof gives three or four loud harsh caws, open sky, a little natural outdoor reverb, no other birds, no music, no voice |
| crow_takeoff | `CtCrowTakeOff` | 4 | 2.42 | 1.0 | 첫 까마귀 자리, 5 ~ 60 m | A small flock of six crows suddenly taking off together from a stone rooftop: a burst of heavy wing flaps, feathers rustling, the flapping fading quickly into the distance, one or two short caws as they leave, open air, no music, no voice |
| crow_land | `CtCrowLand` | 2 | 0.83 | 0.524 | 앉는 자리, 3 ~ 35 m | One crow landing on a stone ledge: three soft wing flaps slowing down, then the wings folding with a short dry feather snap and a light claw scratch on stone, close, dry, no caw, no music, no voice |
| belfry_wind | `CtBelfryWind` | 2 (새 테이크) | 12 | 0.314 | D5 (다시) | An open bell cote on top of a tower at noon: steady wind under open sky, small bronze bells faintly humming in the wind, no birds at all, no crows, no wing flaps, seamless loop, no music, no voice |
