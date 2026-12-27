# R844 Grand banquet hall sounds

User 11-26: "커밋 푸쉬 하지 말고 대연회장 사운드 작업 읽고 시작해" (design: Docs/PawnRush/PAWN_RUSH_BANQUET_HALL_SFX.md, R843).

ElevenLabs flow "R844 대연회장 소리" (`qw0YQDFYqX3Q4pU1s5TP`), model `eleven_text_to_sound_v2`, 4 takes a prompt. One-shots: the default
duration, prompt_influence 0.3. Loops: asked again with `duration_seconds`, `loop: true`, prompt_influence 0.45 (the first default-length
takes came out 1 - 2 s; kept in raw/short_first_takes, not used). Every prompt ends with "dry, close, no reverb tail, no music, no voice"
(loops: "dry, close, no music, no voice"; the fanfare: no "no music"). Takes: `raw/<kind>_<n>.mp3`. `bake.py` picks by the numbers, or
what `picks.json` names, and writes `Assets/Resources/BanquetHallSfx/<File>.wav`; `page.py` + `page_template.html` -> the listening page
https://claude.ai/artifact/6k3xV1LpiLyTiEpFJrUyyu. **Not heard by the user yet; the six cue sounds are theirs to pick by ear.**

| kind | file | seconds asked | picked | game length (s) | volume in code | prompt |
|---|---|---|---|---|---|---|
| drum_roll | `BhDrumRoll` | default | 2 | 2.0 | 0.575 | Circus snare drum roll building steadily from soft to loud over two seconds, tight and bright, ends abruptly with no final hit |
| cloth_pull | `BhClothPull` | default | 3 | 0.543 | 0.977 | A magician whips a large tablecloth off a table in one fast pull: sharp fabric whoosh-snap with a bright cymbal crash on top, short |
| service_bell | `BhServiceBell` | default | 2 | 0.753 | 0.771 | Single clear ding of a small brass hotel service bell, one pure note, short ring |
| cloche_shut | `BhClocheShut` | default | 2 | 0.405 | 1.0 | A large silver dish cover set down on a silver platter: wide hollow metallic clang with a short low shimmer |
| lamp_chime | `BhLampChime` | default | 2 | 0.845 | 0.856 | Two soft rising glockenspiel notes, gentle and friendly, a short ready signal |
| curtain_cue | `BhCurtainCue` | default | 1 | 1.1 | 1.0 | A conductor taps a wooden baton three times on a music stand, crisp dry wooden taps, evenly spaced |
| hall_ambience | `BhHallAmbience` | 12 loop | 3 | 12.0 | 0.249 | Large palace banquet hall room tone: distant cutlery on porcelain, occasional crystal glasses clinking, soft airy space, no speech, seamless loop |
| kitchen_door | `BhKitchenDoor` | default | 4 | 0.422 | 0.526 | Wooden swinging kitchen half-door pushed open and flapping once, soft thump and hinge squeak, short |
| tray_clink | `BhTrayClink` | 4 loop | 3 | 4.0 | 0.935 | A tall stack of porcelain plates rattling gently on a carried silver tray, light steady clinking, seamless loop |
| cloth_thrown | `BhClothThrown` | default | 2 | 0.971 | 0.504 | Short cartoon whoosh of a small wooden toy flung through the air, rising pitch |
| cloth_lay | `BhClothLay` | default | 3 | 0.9 | 0.483 | A large linen tablecloth unfurled and settling over a long table, soft billowing fabric flaps |
| cloche_open | `BhClocheOpen` | default | 4 | 0.918 | 0.718 | A silver dish cover lifted off a platter, light bright metallic ring sliding upward, short |
| hoist_loop | `BhHoistLoop` | 3 loop | 2 | 3.0 | 1.0 | Wooden dumbwaiter hoist running: rope pulleys turning with a fine gold chain rattling, steady, seamless loop |
| gown_loop | `BhGownLoop` | 4 loop | 3 | 4.0 | 0.556 | Music-box clockwork whirring softly with silk gown fabric swishing in slow turns, seamless loop, no melody |
| curtain_draw | `BhCurtainDraw` | 2.5 loop | 3 | 2.61 | 0.558 | Heavy velvet stage curtain drawn along a brass rail: metal rings sliding and thick fabric dragging, seamless loop |
| chocolate_loop | `BhChocolateLoop` | 6 loop | 1 | 6.0 | 0.395 | Thick melted chocolate pouring down a fountain in slow heavy sheets, glossy viscous glugging, seamless loop |
| chandelier_swing | `BhChandelierSwing` | default | 4 | 0.671 | 0.61 | A swinging crystal chandelier reaching the end of its swing: scattered crystal drops tinkling with a soft brass chain creak, short |
| arrival | `BhArrival` | default | 3 | 1.6 | 0.388 | Very short royal trumpet fanfare flourish in F major, two bright trumpets, a clear ending |

R848 (11-26, user "나머지 사운드 작업 시작"): the third tier, same flow, 4 takes each, picked by the numbers.

| kind | file | seconds asked | picked | game length (s) | volume in code | prompt |
|---|---|---|---|---|---|---|
| curtain_meet | `BhCurtainMeet` | default | 2 | 0.83 | 0.535 | Two heavy velvet stage curtains swinging closed and meeting in the middle, one soft deep fabric thud, short |
| great_chandelier | `BhGreatChandelier` | 6 loop | 2 | 6.0 | 0.317 | Very quiet shimmer of many crystal drops gently trembling on a huge palace chandelier, delicate and sparse tinkles, calm, seamless loop |
| guests_toast | `BhGuestsToast` | default | 3 | 1.08 | 0.416 | A dozen dinner guests tapping silver spoons on crystal wine glasses in approval, bright scattered ringing for one second, no speech |
| bass_bump | `BhBassBump` | default | 4 | 0.9 | 0.271 | A double bass bumped by accident: low open strings booming once with a hollow wooden knock, short |
| magic_build | `BhMagicBuild` (replaces the drum as the trick's cue, user 11-26) | 2.2 | 4 | 2.0 | 0.606 | A magician's spell charging up over two seconds: sparkling twinkling fairy chimes and a shimmering harp glissando rising steadily in pitch and intensity, magical whoosh swelling underneath, ends abruptly at its peak with no final hit |
| choco_step | `ChocoStep0..2` (PawnRushStepSfx) | 0.5 | 4, 3, 1 | - | x0.35 in PawnRushStepSfx | A single sticky footstep in thick melted chocolate, one soft wet squelch, very short |

R1040 (12-09, user "이 소리로 넣어주고"): beat 5's timpani (R1027). The user made the take themselves in ElevenLabs Sound
Effects (1.5 s, loop off) from this prompt and sent the one they liked (their download
`A_single_hard_stroke_3-1796798092467.wav` = `raw/timpani_3.wav`); baked by `bake_timpani.py`, not bake.py.

| kind | file | seconds asked | picked | game length (s) | volume in code | prompt |
|---|---|---|---|---|---|---|
| timpani | `BhTimpani` | 1.5 | the user's | 1.094 | 0.852 | A single hard stroke on a large orchestral timpani kettledrum with a felt mallet: a deep round resonant boom with a punchy attack and a short springy drumhead rebound, warm and a little playful, about 1.2 seconds of natural decay, close and dry, no reverb tail, single hit only, no drum roll, no other instruments, no voice |

R1205 (12-27, user "초콜릿 오르는 사운드로 전용 사운드로 만들어줘"): the climb of the fountain's bowl and tiers, a loop. Same flow, 4 s,
`loop: true`, prompt_influence 0.45, 4 takes a prompt = `raw/choco_climb_<n>.mp3`; baked by `bake_choco_climb.py`. By the numbers:
takes 1 - 8 thin clicks over 3 kHz, 9 - 12 faint and uneven, 13 - 16 with body. Used: 14 with 13 under it (-3 dB). Volume in code 0.558.

| takes | model | prompt |
|---|---|---|
| 1 - 4 | v2 | Small hands climbing quickly up a wall of thick melted chocolate: continuous sticky wet squelches as each hand presses in and pulls out, about four per second with no gaps, gooey and viscous, even rhythm, close-mic, dry, seamless loop, no music, no voice |
| 5 - 8 | v2 | Continuous quick hand-over-hand climbing through thick syrupy chocolate: soft plump gooey slaps and sticky suction pops, about four per second with no gaps, a little chocolate sliding and dripping between them, playful, close-mic, dry, seamless loop, no music, no voice |
| 9 - 12 | v3 | Deep gooey squelching, hands plunging into thick warm chocolate pudding and pulling out again and again at a quick steady pace, full-bodied low wet squish and sticky suck, constant loudness, continuous, close and dry, no clicks, no music, no voice |
| 13 - 16 (used) | v2 | Fast walking through deep thick mud, heavy wet sticky squelches one after another without pause, low plump and gooey, steady rhythm, close and dry, loud and full, no music, no voice |
