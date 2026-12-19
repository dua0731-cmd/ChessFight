# R1072 Knight stables sounds

User 12-19: "겹치는 테이크는 맵끼리 하나를 같이 써 맞는 소리는 모든 pc 에 내고 나이트 마구간 1~6번 까지 있는데 1번 부터 일레븐랩스에 연결해서 소리 넣어줘" (the list: Docs/PawnRush/PAWN_RUSH_KNIGHT_STABLES_SFX.md).

ElevenLabs flow "R1072 나이트 마구간 소리" (`yy3kvXXflMuV3keq8vWi`), model `eleven_text_to_sound_v3`, 4 takes a prompt, default length,
prompt_influence 0.3 (the backing: 3.5 s asked). Takes: `raw/<kind>_<n>.mp3` (not in git). `bake.py` picks by the numbers, or what
`picks.json` names (`{"snort": 3}`), and writes `Assets/Resources/KnightStablesSfx/<File>.wav`; every take trimmed the same way goes to
`takes/` for listening. **Not heard by the user yet; picked by the numbers.** Takes another map can use too are shared, not made again
(user 12-19): the wooden ladder climb, the sand landing (clock tower, portrait gallery).

| kind | file | picked | game length (s) | volume in code | when (s into a stall's 7 s cycle) | prompt |
|---|---|---|---|---|---|---|
| snort | `KsSnort` | 2 (picks.json) | 0.85 | 0.282 | 0.12 (the warning, 0 - 0.9) - stalls 1 and 4 | Agitated stabled warhorse, two sharp forceful snorts through the nostrils, one hoof scraping straw on packed earth, close-mic, dry, no music, no human voice |
| snort_big | `KsSnortBig` | snortv_1 (draft A) | 0.9 | 0.263 | as the snort - stalls 2 and 5 | (draft A's) |
| snort_angry | `KsSnortAngry` | snortv_2 (draft B) | 0.9 | 0.592 | as the snort - stalls 3 and 6 | (draft B's) |
| door_bang | `KsHalfDoorBang` | 1 | 0.61 | 1.0 | 0.9 (the bolt) | Horse barging out through a wooden stable half door, hard wooden bang, iron hinge rattle, close-mic, dry, no music, no voice |
| lunge_hooves | `KsLungeHooves` | 2 | 1.2 | 1.0 | 0.9 - 2.1 | Horse bolting two big lunging strides out of a stall, four heavy hoof thuds on straw over packed earth, straw scattering, close-mic, dry, no music, no voice |
| horse_bump | `KsHorseBump` | 3 | 0.28 | 1.0 | a pawn knocked down (course hit 60, every PC) | Small wooden toy figure knocked over by a horse's chest, dull body thump then a light wooden clatter, close-mic, dry, short, no music, no voice |
| horse_hold | `KsHorseHold` | 3 | 0.78 | 0.326 | 2.1 (standing out) | Horse standing still blowing out through its lips, one soft fluttering snort, close-mic, dry, short, no music, no voice |
| back_steps | `KsBackSteps` | 2 | 3.3 | 0.826 | 2.7 - 6.0 | Horse backing slowly into its stall on straw, about ten unhurried hoof steps, slowing at the end, close-mic, dry, no music, no voice |

Run: `uv run --no-project --python <a uv Python 3.12> --with miniaudio --with numpy python -I bake.py <this folder> <project root>`
(on this PC uv's `--python 3.12` link is broken: give `C:/Users/Makebot2/AppData/Roaming/uv/python/cpython-3.12.16-windows-x86_64-none/python.exe`).
The banquet hall's bake.py with two changes: a one-shot's lateness counts from its first sound (the clip starts there), and a
kept-whole clip is scored by the share of the take's sound its window holds.

## ② the hay bale stair and the loft (12-19, user: "다음 2번 사운드")

4 takes a prompt, every prompt ending "close-mic, dry, short, no music, no voice". Picked by the numbers; the three warnings
(bale_raise, lid_rattle, broom_windup) wait for the user's ear (all their takes on the listening page). `bake.py` cuts the lid
takes to their first knock (FIRST: they knock two or three times) and the bale take-off to 0.7 s round its loudest moment
(AROUND: it rustles 4 - 5 s).

| kind | file | picked | length | volume | when | prompt |
|---|---|---|---|---|---|---|
| bale_take | `KsBaleTake` | 3 | 0.70 | 0.757 | 6 · 7.5 · 9 s of a pile's 15 s | Hay bale pulled off a stack with a pitchfork and set down, hay rustle and a soft heavy thump |
| bale_raise | `KsBaleRaise` | 4 | 0.80 | 0.607 | 10.5 · 11.7 · 12.9 (the warning) | Heavy hay bale lifted overhead on a pitchfork and held up, dry hay rustling and crackling, a faint metal tine scrape |
| bale_fall | `KsBaleFall` | 1 | 0.60 | 0.947 | 0.8 s later | Hay bale tossed through the air, short airy whoosh with loose hay fluttering, no impact |
| bale_land | `KsBaleLand` | 3 | 0.72 | 1.0 | 0.6 s later | Hay bale landing hard on a stack of bales, deep soft thud and a burst of crackling straw |
| bale_hit | `KsBaleHit` | 2 | 0.13 | 0.962 | a pawn knocked down (course hit 61, every PC) | Small wooden toy figure hit and knocked over by a falling hay bale, muffled soft thump then a light wooden tumble |
| lid_rattle | `KsLidRattle` | 3 | 0.60 | 1.0 | 0 of a hatch's 6 s (the warning) | Wooden barn floor hatch lid rattling against its iron latch, three knocks growing louder and faster |
| lid_open | `KsLidOpen` | 2 | 0.37 | 0.896 | 0.6 | Heavy wooden floor hatch lid swinging open downward, wooden clunk and a short iron hinge creak |
| broom_windup | `KsBroomWindup` | 1 | 0.30 | 0.361 | 0.9 · 2.1 (the stroke's warning) | Stiff straw broom drawn back quickly over wooden planks, one short dry swish |
| broom_sweep | `KsBroomSweep` | 2 | 0.50 | 0.679 | 1.2 · 2.4 | One firm stroke of a stiff straw broom sweeping loose hay across wooden loft planks |
| hay_drop | `KsHayDrop` | 3 | 1.00 | 0.578 | 1.5 · 2.7 | Loose hay and chaff swept through a hole in a wooden floor, falling onto a hay pile below, soft rustling cascade |
| lid_shut | `KsLidShut` | 1 | 0.34 | 0.69 | 3.6 | Heavy wooden floor hatch lid swinging up and dropping shut, solid hollow wooden thud |
| broom_push | `KsBroomPush` | 3 | 0.34 | 1.0 | a pawn swept (course hit 62, every PC) | Small wooden toy figure swatted and pushed along by a stiff broom, brisk bristle swat and a light wooden scuff |
| heap_fall | `KsHayHeapFall` | 4 | 0.77 | 1.0 | a piece into a stall's hay heap (each PC) | Small wooden figure falling into a deep loose hay pile, soft muffled whump and straw spraying out |

## the loft ramp's water (12-19, the user with a picture of it: "물 사운드 넣어줘 여기 여기 어떤 시스템인지 정확히 알고 그 사운드가 자연스럽게 나게")

`KnightStablesFlume`: a shallow-water solve each PC runs for itself (picture only), 100 L/s welling out of a slot 1.55 - 1.67 m
down the 20.1 m, 19 deg deck, a sheet about 1.4 cm deep at 2.5 m/s breaking into roll waves, falling through a grate 1.1 - 1.9 m
from the foot; up to 8 feet standing in it part the water. So four loops, all the time: at the slot, along the sheet (one
source moved each frame to the deck's point nearest the listener between slot and grate - a line of water), at the grate
(0.4 m under the deck), and round the feet (the foot nearest the listener, its level up over 0.33 s as feet step in, down over
0.8 s as they leave, a little louder the more feet: 0.55 + 0.15 a foot). The deck collider `KS loft ramp` gets `WetFloor` where
the water is made, so the shared step sound splashes on it (the garden lock's wading steps). 4 takes each, ElevenLabs loop mode
(`duration_seconds` 4, wade 3; `loop` true; prompt_influence 0.45), picked by the numbers (steadiness, seam).

| kind | file | picked | volume (heard RMS) | prompt |
|---|---|---|---|---|
| flume_well | `KsFlumeWell` | 4 | 0.59 (-30) | Water welling up steadily out of a narrow slot in a wooden flume floor, a constant bubbling gush spilling onto wet boards, close-mic, dry, no music, no voice |
| flume_rush | `KsFlumeRush` | 3 | 0.629 (-28) | A thin shallow sheet of water racing fast down a steep wooden chute, constant bright rushing flow with small rolling wave slaps on wet planks, steady, no music, no voice |
| flume_grate | `KsFlumeGrate` | 3 | 0.46 (-29) | Water pouring steadily through an iron drain grate into a dark pit below, hollow gurgling splash and trickles echoing underneath, constant, no music, no voice |
| flume_wade | `KsFlumeWade` | 3 | 0.558 (-27) | Fast shallow water rushing around a leg standing in a stream, constant burbling churn and small splashes against it, close-mic, dry, no footsteps, no music, no voice |

Then (user: "이거 다이빙 할 때도 사운드 나게 해"): a pawn diving (or knocked) flat into the water. The dive is a RagdollLab movement
moment (`SkillFxKind.CourseDive` / `CourseLand` flop), an assembly Pawn Rush cannot see, so - the garden pool's way - each PC
reads the bodies on the deck: `ICharacterDriver.FollowTarget` (the hips) in the chute's frame; lying = the hips under
min(0.5 m, half their standing height); coming down to lying at 1 m/s or faster plays `KsFlumeDive` there (gain 0.65 - 1 for
1 - 4 m/s); while lying and moving over 0.8 m/s along the deck, one of three `KsFlumeSlide` loops follows it (level and pitch
0.92 - 1.08 with speed to 4 m/s; the three nearest the listener). The shared dry flop still sounds under the splash.

| kind | file | picked | length | volume | prompt |
|---|---|---|---|---|---|
| flume_dive | `KsFlumeDive` | 3 | 0.86 s | 1.0 (heard about -28, the slap at full peak) | A small body belly-flopping onto wet wooden planks covered by fast shallow running water, one sharp wet slap with a burst of spray scattering, short, close-mic, dry, no voice, no music |
| flume_slide | `KsFlumeSlide` | 4 (loop) | 3 s | 0.626 (-26) | A body sliding fast on its belly down a wet wooden water slide through shallow rushing water, continuous swishing hiss with water spraying off to the sides, steady, no voice, no music |

## ⑥ the bucking knights (12-19, user: "확인 6번 사운드")

Four takes each in the stables' flow (eleven_text_to_sound_v3, prompt influence 0.45), picked by the numbers.

| kind | file | picked | length | volume | prompt |
|---|---|---|---|---|---|
| saddle_step | `KsSaddleStep` | 1 | 0.48 s | 1.0 (-26) | A person stepping up onto a leather horse saddle: a short creak of saddle leather and a soft muffled thud, close, no human voice, no music (0.6 s) |
| buck | `KsBuckDraft1` (first, cut mid-whinny) | 1 | 1.25 s | 0.719 (-18) | An angry horse bucking: a sharp furious whinny as both hind hooves kick out hard, a heavy hoof bang on wood and straw bursting up, outdoors, no human voice, no music (1.3 s) |
| buckend | `KsBuck` (12-19, user: "말 소리가 자연스럽지 않아 기존 말 소리에서 자연스럽게 끝에 이어지게 해") | 4 | 2.3 s | 0.825 (-18) | An angry horse bucks once: a furious whinny as its hind hooves kick out with one heavy bang on wooden boards and straw bursting up, then the whinny trails off naturally into two heavy snorting breaths and it falls quiet, outdoors, no human voice, no music (2.6 s) |
| thrown | `KsThrown` | 1 | 0.65 s | 0.78 (-24) | A small body flung high through the air: one fast rising whoosh, short, outdoors, no human voice, no music (0.7 s) |
| calm_bow | `KsCalmBow` | 1 | 0.79 s | 0.233 (-28) | A calm gentle horse lowering its head: one soft low contented nicker through the nose, quiet, close, no human voice, no music (1 s) |
| idle_blow | `KsBuckIdleBlow` | 2 | 0.94 s | 0.213 (-30) | A calm horse standing still: one soft relaxed blow of air through its nostrils, quiet, close, no human voice, no music (1 s) |
| idle_shuffle | `KsBuckIdleShuffle` | 4 | 0.95 s | 0.601 (-30) | A calm horse shifting its weight: one hoof scuffing and stepping on straw over wooden boards, quiet, close, no human voice, no music (1 s) |
| idle_shake | `KsBuckIdleShake` | 1 | 0.93 s | 0.487 (-30) | A calm horse giving its head a quick shake: a soft flutter of mane and a faint jingle of bridle rings, quiet, close, no human voice, no music (1 s) |

The repeated hind kick (`rear_again`, `KsRearAgain`) and the fretting (`fret`, `KsFret`) were dropped the same day: the knight now kicks once a throw (the user: "말은 플레이어가 올라가면 1번만 차면 돼"). Straw and hay steps: `ArtSource/PawnRush/Sfx/bake_straw.py` (its own takes, `takes_straw/`).

## ⑤ the tack wall (12-19, user: "확인  5번 사운드")

Four takes each in the stables' flow (eleven_text_to_sound_v3, prompt influence 0.45), picked by the numbers.

| kind | file | picked | length | volume | prompt |
|---|---|---|---|---|---|
| tack_jingle | `KsTackJingle` | 4 | 0.8 s | 1.0 (-21) | A long wooden pole's iron hook catching a leather horse harness hanging on a wall and shaking it: small brass bells and steel buckles jingling and rattling briskly, short, outdoors, no voice, no music |
| tack_lift | `KsTackLift` | 3 | 0.8 s | 0.472 (-23) | A heavy leather horse harness lifted off an iron wall hook: a short scrape of iron ring on iron, leather straps creaking as it comes away, short, close, no voice, no music |
| tack_letgo | `KsTackLetGo` | 2 | 0.16 s | 1.0 (-22) | A leather strap whipping out of a grip: one quick swish and slap of leather slipping free, very short, close, no voice, no music (0.6 s) |
| tack_heap | `KsTackHeap` | 3 | 0.62 s | 0.492 (-25) | A leather horse harness tossed down onto a pile of other harnesses on a wooden table: a soft heavy leather thud with steel buckles and small bells clinking, short, outdoors, no voice, no music |
| tack_hang | `KsTackHang` | 1 | 0.31 s | 0.774 (-28) | An iron ring of a harness dropping onto an iron wall hook: one light metallic click-clack, very short, close, no voice, no music (0.6 s) |
| pole_swing | `KsPoleSwing` | 4 | 0.6 s | 0.202 (-30) | A long wooden pole swung quickly through the air: one soft low whoosh of the pole, short, outdoors, no voice, no music |

## ④ the forge chimneys (12-19, user: "다 확인 4번 진행")

Four takes each in the stables' flow (eleven_text_to_sound_v3, prompt influence 0.45), picked by the numbers.

| kind | file | picked | length | volume | prompt |
|---|---|---|---|---|---|
| bellows_wheeze | `KsBellowsWheeze` | 3 | 0.89 s | 0.558 (-21) | A large leather forge bellows drawing one deep breathing wheeze, air rushing through a vent as hot coals glow up with a low soft whoomph, short, outdoors, no voice, no music |
| spark_gust | `KsSparkGust` | 1 | 0.9 s | 0.657 (-19) | A sudden burst of fire sparks blasting sideways out of a forge chimney vent: a fiery whoosh of hot air with crackling, popping embers scattering, short, outdoors, no voice, no music |
| chimney_puff | `KsChimneyPuff` | 1 | 0.28 s | 0.279 (-28) | A single soft puff of smoke and hot air pushed out of the top of a stone chimney, one muffled low whoof, short, outdoors, no voice, no music |
| spark_hit | `KsSparkHit` | 1 | 0.68 s | 0.85 (-19) | A spray of hot sparks striking a small wooden figure: one sharp sizzling hiss with a few crackling ember pops, very short, close-mic, no voice, no music |
| ember_sizzle | `KsEmberSizzle` | 2 | 1.8 s | 1.0 (-30) | Small embers smouldering and cooling on scorched wood: a quiet soft sizzle with faint ticking crackles, fading out to silence, close-mic, no voice, no music |
| roof_slide | `KsRoofSlide` | 3 (loop 2 s) | 2 s | 0.789 (-24) | A small wooden figure sliding fast down a steep clay tile roof, continuous scraping and rattling of tiles and wood under it, steady, outdoors, no voice, no music |
| gutter_thud | `KsGutterThud` | 4 | 0.33 s | 1.0 (-22) | A small wooden body slamming into a lead-lined wooden rain gutter at a roof's edge: one dull wooden thunk with a short hollow metal ring, short, outdoors, no voice, no music |

Drafts the same day (user: "풀무 썍썍 예고음이 사람 숨소리음 같이 들려" — the first bellows take sounded like a person breathing), prompt influence 0.6, 1 s, four takes each; `KsBellowsWheeze` now bakes from A 3 (picks.json, volume 0.844) until the user picks by ear:
- A `bellowsv`: A heavy wooden blacksmith's bellows pumped once by a lever: wooden boards and leather creak, then a hard mechanical rush of air blasting into a coal fire that roars up with a crackle. Mechanical, no breathing, no voice, no human sounds, no music
- B `flarev`: Hot coals in a forge suddenly flaring up as air is forced in: a short rising roar of fire with sharp crackling and a low whoosh. No breathing, no voice, no human sounds, no music

## ③ the training knights (12-19, user: "확인 3번")

4 takes a prompt (the leap's wind and the stray's rocking 3.2 s asked), every prompt ending "close-mic, dry, short, no music,
no voice". Picked by the numbers; the two warnings (flag_snap, stomp_incoming) wait for the user's ear. The buck is cut to
0.8 s round its loudest moment (AROUND: the three bucks are 0.8 s apart). Timed from each knight's ride start
(`TrainingKnight.RideAt`), not the shared clock.

| kind | file | picked | length | volume | when (s into a ride) | prompt |
|---|---|---|---|---|---|---|
| knight_ready | `KsKnightReady` | 2 | 0.70 | 0.998 | 0 (mounted 0.4 s) | Horse shifting its weight eagerly before setting off, two quick hoof stamps on stone and a short snort |
| flag_snap | `KsFlagSnap` | 1 | 0.60 | 0.89 | 0 north · 6.8 south (the warning) | A rope zipping fast through a small pulley up a flagpole, then a heavy crimson cloth banner cracking open in the wind like a whip |
| leap_push | `KsLeapPush` | 4 | 0.24 | 1.0 | 0.8 · 7.6 | Heavy horse pushing off a stone block into a big jump, one hard hoof strike on stone with sand spraying |
| leap_air | `KsLeapAir` | 1 | 2.90 | 0.762 | 0.8 · 7.6, following it | Riding a leaping horse through the air, steady wind rush past the ears, light harness jingle, mane flapping, no hooves, no impact |
| flag_lower | `KsFlagLower` | 3 | 0.90 | 1.0 | 0.8 · 7.6 | Cloth banner sliding down a flagpole, cloth flapping limply, rope running loose through a pulley |
| stomp_incoming | `KsStompIncoming` | 2 | 0.80 | 0.546 | 3.0 · 9.8 (the warning) | A large horse falling from a high jump, rising rushing air whoosh and a heavy horse breath getting closer, ending just before the impact, no impact |
| stomp | `KsStomp` | 4 | 0.40 | 1.0 | 3.8 · 10.6 | Heavy horse landing from a big jump onto a stone pad, deep hoof impact with a stone thud and a burst of sand |
| stomped | `KsStomped` | 1 | 0.45 | 1.0 | a pawn stomped (course hit 63, every PC) | Small wooden toy figure stomped by a heavy hoof and knocked away, dull heavy thump then a light wooden tumble |
| stray_buck | `KsStrayBuck` | 1 | 0.47 | 1.0 | a stray: 4.3 · 5.1 · 5.9 | Upset horse bucking once, angry squealing whinny and a hard double hind hoof kick |
| stray_rock | `KsStrayRock` | 1 | 2.49 | 0.648 | a stray: 3.8, following it | Restless horse rocking and stamping in place on sand, quick uneven hoof stamps and a harness rattling, no whinny |

## Drafts 12-19: snort and hoof pawing (user: "콧소리 마음에 안들어 시안 보여줘고 앞발 긁기도 시안만들어서 3개 보여줘")

One take a prompt, `raw/snortv_<n>.mp3` and `raw/paw_<n>.mp3`; `page.py` makes the listening page `page/index.html`
(https://claude.ai/artifact/LGnRKEh2kCsX3Y2PEerQZV).
The user (12-19): "콧김은 지금 A B 3개가 다 들어가게 말의 성격마다 다르게 해 그리고 콧김 소리는 좀 작게 해줘" - the snort now, A and B
all in, one per stall horse (`KnightStablesSound.Snorts`, stall i takes i mod 3), each its first 0.9 s, heard 5 dB quieter (-26). The
pawing drafts are not picked yet. Not in the game until the user picks: then the snort replaces `KsSnort`
and the pawing becomes its own clip (`KsPaw`) in the same 0.9 s warning.

| draft | prompt |
|---|---|
| snort A | Big horse snorting twice in quick succession, deep powerful nostril blasts, wet and breathy, close-mic, dry, no hooves, no music, no voice |
| snort B | Angry stallion huffing, a short sharp snort then a longer fluttering lip snort, aggressive and impatient, close-mic, dry, no hooves, no music, no voice |
| snort C | Cartoon-ish but realistic horse snort, two punchy nasal puffs of air, clear and readable as a warning, close-mic, dry, no hooves, no music, no voice |
| paw A | Horse pawing the ground impatiently with one front hoof, two scraping strokes dragging through straw on packed earth, close-mic, dry, no snort, no music, no voice |
| paw B | Single heavy horse hoof scraping hard across a wooden stable floor scattered with hay, gritty drag and a knock, close-mic, dry, no snort, no music, no voice |
| paw C | Horse digging at the ground with a front hoof, three quick rhythmic scuffs kicking up dirt and straw, close-mic, dry, no snort, no music, no voice |

## Drafts 12-19: backing steps with less straw (user: "아 뒷걸음이네 뒷걸음 소리 시안 보여줘 바닥 건초 밟는 소리가 너무 커")

3.5 s asked, one take a prompt, `raw/backv_<n>.mp3`, on the listening page. Share of the sound above 3 kHz (the rustle), numpy: the game's
`KsBackSteps` 41 %, A 3 %, B 1 %, C 9 %. The user picked A ("시안 A로"): `back_steps` takes `backv_1` (picks.json), 3.3 s, vol 1.0 (heard about -26.4).

| draft | prompt |
|---|---|
| back A | Horse backing slowly on hard packed earth, about eight dull heavy hoof clops, unhurried, slowing at the end, no straw, no rustling, close-mic, dry, no music, no voice |
| back B | Horse stepping backwards on a stone stable floor, clear hollow hoof knocks in slow diagonal pairs, a faint scuff, close-mic, dry, no straw, no music, no voice |
| back C | Soft muffled hoof steps of a horse walking backwards on earth, gentle thuds with only a very faint whisper of straw underfoot, calm, slowing at the end, close-mic, dry, no music, no voice |

## Drafts 12-19: a punchier leap and landing with dust (user: "L자 말이 지금보다 뛸 때 착지 할 때 사운드가 마음에 안들어 지금 보다 먼지 효과나 이런 뛸 때 사운드 팡 하는 소리 시안 보여줘")

One take a prompt, `raw/leapv_<n>.mp3`, `raw/landv_<n>.mp3`. For the page each is cut from 0.02 s before its loudest hit's onset
(leap 1.0 s, landing 1.6 s, 0.3 s fade) into `takes/` by a scratch script, peak-normalised: hits at leap A 0.63 s, B 1.72 s
(B has several hits; the loudest kept), C 0.40 s; landing A 0.38 s, B 1.15 s, C 0.55 s. The user picked A of each ("도약 A, 착지 A"):
`leap_push` takes `leapv_1` (1.0 s, vol 1.0 - heard about -23, the tail of dust averaging the punch down; the "pang" itself is
at full peak), `stomp` takes `landv_1` (1.5 s, vol 0.547), cut in bake.py the same way (AROUND on `leapv` / `landv`, WHOLE).

| draft | prompt |
|---|---|
| leap A | Powerful horse launching into a huge jump, one explosive punchy hoof kick-off "pang" with a sharp burst of sand and dust blasting outward, short airy whoosh tail, game sound effect, close-mic, dry, no whinny, no music, no voice |
| leap B | Heavy war horse springing off a stone block, deep boomy thump with a cracking stone snap, then a thick cloud of dust and grit puffing out and scattering, close-mic, dry, no whinny, no music, no voice |
| leap C | Stylized action game jump launch, a tight punchy pop-thump like a small air cannon, quick bright whoosh rising up and a spray of sand grains pattering down, snappy and readable, close-mic, dry, no music, no voice |
| land A | Huge horse slamming down from a high jump onto a stone pad, massive punchy ground impact boom, then a big dust cloud whooshing out in a ring and sand raining down, game sound effect, close-mic, dry, no whinny, no music, no voice |
| land B | Armored horse landing hard on sand-covered stone, four hooves hitting almost together in a heavy crunching thud, harness clank, then a thick gritty dust puff settling, close-mic, dry, no whinny, no music, no voice |
| land C | Stylized action game ground slam, a deep punchy "pang" impact with low sub thump, short shockwave whoosh and a burst of dust and pebbles scattering, snappy and readable, close-mic, dry, no music, no voice |

## 남은 소리 (12-19, "확인 했고 남은 사운드") — 모두 eleven_text_to_sound_v3, 각 2개(모래 착지 · 안장 4개)

| 파일 | 길이 · 반복 | 영향 | 프롬프트 |
|---|---|---|---|
| climb_tack | 3초 반복 | .45 | Small hands climbing up a wall of hanging leather horse harnesses: steady soft creaks of leather straps being gripped and pulled, a few faint quiet clinks of steel buckles, even rhythm, close, no bells ringing, no human voice, no music |
| SandLand (Sfx/takes_sand) | 1초 | .5 | A small body dropping from a height onto the deep soft sand of a horse riding arena: one dull heavy thump as it sinks in, with a short spray of sand grains scattering after, close, outdoors, dry, no human voice, no music |
| SaddleWalk (Sfx/takes_saddle) | 4초 | .5 | Footsteps of a small light figure walking slowly on the leather saddle and broad back of a standing horse: about eight separate soft steps, each one a dull padded thud on leather with a faint creak of the saddle leather, no hard heel click, no hooves, close-mic, dry, no music, no voice |
| aisle_tone | 12초 반복 | .4 | Quiet ambience inside a long wooden horse stable: horses calmly munching hay, an occasional soft hoof shift on straw, a tail swish, faint creak of wooden stall boards, very distant soft whinny once, calm and even, no human voice, no music |
| loft_tone | 12초 반복 | .4 | Quiet ambience in a closed hay loft of an old barn: slow creaks of wooden roof beams, soft rustle of loose straw, a muffled low wind over the roof outside, faint horse sounds from below through the floorboards, calm and even, no human voice, no music |
| yard_tone | 15초 반복 | .4 | Bright morning ambience in an open castle stable yard: a few birds chirping, a soft light breeze, a distant blacksmith hammer ringing now and then, a far-off horse whinny once, calm and even, no human voice, no music |
| ditch_water | 6초 반복 | .45 | Small calm ripples of water lapping gently against a wooden plank wall of a shallow ditch, soft steady quiet water, close, outdoors, no human voice, no music |
| trough | 6초 반복 | .45 | A wooden horse water trough: slow single water drops falling into still water, soft plinks and a faint gentle ripple, quiet, close, outdoors, no human voice, no music |
| forge_loop | 8초 반복 | .4 | Inside a blacksmith forge heard through an open door: the low steady roar of the coal fire, a slow deep breath of bellows, and now and then a metal hammer striking an anvil twice, even, no human voice, no music |
| roof_wind | 12초 반복 | .4 | Wind blowing over a tiled barn roof beside a smoking forge chimney: a steady breezy wind, a low hum of the fire in the chimney flue, calm and even, outdoors, no human voice, no music |
| high_wind | 12초 반복 | .4 | High on a castle tower and stone bridge: a stronger open wind gusting gently, cloth banners and pennants flapping now and then, calm and even, outdoors, no human voice, no music |
| banner_flap | 6초 반복 | .45 | A heavy cloth banner hanging indoors slowly billowing in a light draft: soft slow fabric flaps and rustles, quiet, close, no human voice, no music |
| lantern | 4초 반복 | .45 | A small oil lantern flame burning: gentle soft crackle and faint flutter of the flame, quiet, very close, steady, no human voice, no music |
