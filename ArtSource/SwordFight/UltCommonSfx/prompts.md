# R1028 Sword Fight ultimate - common sounds (night and aura) - takes

User 12-08: "공통 작업인 밤 화면 오라 사운드 분위기는 공통으로 가져가고 각 기물에 필요한 궁극기 사운드 시작해 이 채팅은 킹이니
킹 사운드 일레븐 랩스에 해 일단 공통 사운드 부터 만들자". Every piece's ultimate in Sword Fight shares the night
(`SwordNightSteps`, four drops at 0 / 0.27 / 0.54 / 0.9 s), the aura (`SwordAura`: embers, lifted dust, a pressure wave from
the feet every 1.1 s), the key blast at the feet (`SwordCastBlast`) and the night lifting (`UltEnvelope`'s off). None of these
has a sound of its own yet (the cast plays `Cast<Piece>` only).

ElevenLabs flow "R1028 소드 파이트 궁극기 공통 소리 시안 (밤·오라)" (`EG1QnxyoIsvUkWDFHQJg`), model
`eleven_text_to_sound_v2`, `prompt_influence` 0.45, 4 takes per clip, 120 credits. Takes: `raw/<A-E>_<1-4>.mp3`.
The AI cannot listen: the user picks.

| | clip | when | seconds | prompt |
|---|---|---|---|---|
| A | NightDrop | each of the night's 4 drops (played 4 times, deeper each) | 0.8 | One deep heavy sub-bass thump with a short dark whoosh, like a giant lantern snuffed out in a vast stone hall and the world dropping into darkness, cinematic dark fantasy, close, tight, no voice, no music |
| B | UltAuraLoop | under the aura while the show plays (loop) | 4 (loop) | Low ominous rumbling drone of a powerful warrior's aura, crackling glowing embers and a hot rushing wind swirling around the body, dark fantasy power, steady and dense, no voice, no music |
| C | UltAuraPulse | the pressure wave from the feet every 1.1 s | 1.0 | A soft deep pressure wave whoomp rolling out across a stone floor, a low muffled thud with a rush of dusty air, powerful but restrained, no voice, no music |
| D | UltCastBlast | the key: the blast at the caster's feet | 1.5 | A massive ground impact blast at a warrior's feet, one heavy deep boom throwing out dust and sparks, sub-bass thud with crackling embers and scattering debris on stone, cinematic dark fantasy ultimate ability, no voice, no music |
| E | UltNightLift | the night lifting at the end | 1.8 | Darkness lifting, a slow airy reverse swell that exhales into a soft warm shimmer, tension released, cinematic, gentle, no voice, no music |

`page.py` + `page_template.html` → the listening page https://claude.ai/artifact/PfaqUrqZZ68EGQ1qFfyBrA (every take at a
-3 dB peak; "궁극기 한 번 듣기" plays the picked takes on the game's timeline under a stage that darkens in the four drops;
the aura loop is played 2.5 times on its own so its seam can be heard). Next, once the user picks: trim into
`Assets/Resources/SwordFightSkillSfx/` and play them from the common night/aura code (PawnRushSkillFx.SwordLook.cs) on
every screen; then the king's own ultimate sounds.

## Round 2 — "팡" (user 12-08: "뭔가 팡 터지는 듯한 걸로" / "지금은 좀 밋밋해" → 다섯 소리 전부 다시)

Same flow, `prompt_influence` 0.55, 4 takes each, 120 credits. Takes: `raw/<key>2_<n>.mp3` (B2_4 was still queued at the
ElevenLabs concurrency limit when the page went up). The page shows round 2 above round 1 for every clip.

| | clip | seconds | prompt |
|---|---|---|---|
| D2 | UltCastBlast | 1.5 | A huge punchy explosion pang, a sharp bright crack instantly followed by a massive deep boom, energy bursting outward with fiery crackle and flying debris, epic game ultimate ability activation, very loud and tight, short tail, no voice, no music |
| A2 | NightDrop | 0.9 | A punchy heavy cinematic impact hit, a sharp bang with a deep sub-bass boom and a fast dark whoosh, like every light of a huge arena slammed off at once, trailer hit, tight, no voice, no music |
| B2 | UltAuraLoop | 4 (loop) | Intense roaring aura of raw power, a deep pulsing rumble with crackling fire, sizzling sparks and a fierce swirling wind, energetic and aggressive, game ultimate ability active, no voice, no music |
| C2 | UltAuraPulse | 0.8 | A punchy shockwave pop, a quick hard thump with a sharp burst of air blasting outward over a stone floor, impactful and short, no voice, no music |
| E2 | UltNightLift | 1.6 | A bright powerful release burst, a fast reversed whoosh rising into a crisp shimmering pop of light, darkness shattering away, triumphant and punchy, no voice, no music |

## Round 3 — the night as a cave "팡팡팡" rising (user 12-08: "동굴같은 거에 팡팡팡(사운드 올라감) 이런식이야")

The night's four drops now pitch UP on the page (playback rate 1 / 1.12 / 1.26 / 1.41 at 0 / 0.27 / 0.54 / 0.9 s).
A3 (1.6 s, influence 0.55): One massive booming impact hit echoing through a huge empty stone cave, a deep resonant boom
with a long cavernous reverb tail rolling off the walls, cinematic, no voice, no music.
S (2.5 s, influence 0.6, played once at the key): Three massive booming impacts in a huge echoing stone cave, one after
another in quick rhythm, each hit higher in pitch than the last, rising tension, deep cavernous reverb rolling off the
walls, cinematic build-up, no voice, no music.

## Round 4 — game-like, between 팡 and 둥둥 (user 12-08: "너무 실사야 ... 게임요소가 섞인 뭔가 팡과 둥둥의 사이")

A4 (1.2 s, 0.6): Stylized video game power-up hit, a punchy deep drum boom blended with a bright arcade pop, halfway
between a bang and a taiko thump, short roomy echo, clean and satisfying, game ultimate ability sound, not realistic, no
voice, no music.
A5 (1.0 s, 0.6): Big round bassy game impact, a deep rounded doom thump with a soft synth pop on top, punchy and cartoony,
short hall echo, mobile game ultimate activation, not realistic, no voice, no music.
S2 (2.0 s, 0.6, played once): Stylized video game ultimate charge-up, three punchy drum boom pops in quick rhythm, dum dum
DUM, each one higher in pitch than the last, arcade game feel blended with a deep taiko thump, short echo, clean and
exciting, not realistic, no voice, no music.
Rounds 3 + 4 cost 52 + 56 credits (all rounds so far: 348).

## Round 5: stitched in ElevenLabs (user 12-08 "지금 있는 소리를 일레븐 랩스에 넣어서 연결해봐 / 좀 멋있게")

No music generation on this connector, so the existing takes were wired into a Flow sandbox node
("OST 이어붙이기", script = ost_mix.sh) that lays them on the game timeline as one 9.5 s cue: D2 cast blast + sub,
A4/A5 pitched up on the four night drops (OST_1) or S2 played once (OST_2), B2 aura bed swelling 0.3-6 s, C2 pulse
every 1.1 s rising with a low A5 heartbeat, a reversed-reverb swell into 6 s, then E2 + a high A4 + D2 final hit,
all through a synthetic hall reverb and tanh glue. raw/OST_1.mp3 (variant drops), raw/OST_2.mp3 (variant whole).
Cost 60 credits per run estimate (sandbox seconds; the run reported 0).

## Round 6: the board painting (user 12-08 "공통으로 칸이 칠해지는 사운드도 만들어줘 일레븐 랩스에서")

BoardUnfold (PawnRushSkillFx.Brilliant.cs): rings 1-7 round the caster's square at 0.06 + 0.07*i s, an enemy's square turned red
as its ring reaches it (six at most, pitch 1.0 -> 1.5). Model eleven_text_to_sound_v3, prompt influence 0.6, 4 takes each.
P (1.2 s): Stylized video game sound: a chess board lighting up tile by tile from the center outward, seven quick soft
glassy tile clicks in a rapid rippling cascade over half a second, each one slightly higher in pitch and wider, with a
shimmering magical sweep under them, ending in a soft airy bloom. Clean, punchy, arcade game feel, not realistic, no
voice, no music.
Q (0.6 s): Stylized video game sound: one board square stamped red as a target mark, a short punchy low-mid thunk with a
quick bright glassy ping on top, like a lock-on marker snapping onto a tile, tight and clean with a tiny tail. Arcade
game feel, not realistic, no voice, no music.
Round 6 cost 4 x 4 + 4 x 2 = 24 credits.

Picked (user 12-08 "둘다 시안 2"): P_2 -> Assets/Resources/SwordFightUltSfx/UltBoardUnfold.wav, Q_2 ->
UltBoardMark.wav (process_board.py: lead-in and tail trimmed, -19 / -20 dBFS RMS, peak <= 0.95). Played by BoardUnfold
(PawnRushSkillFx.Brilliant.cs) through SwordBoardUnfold / SwordBoardMark (PawnRushSkillFx.SwordLook.cs), Sword Fight only.

## Round 7: the board lifting and settling back (user 12-08 "궁극기가 끝 날 때 판이 떠서 제자리로 오는 사운드도 공용으로 해서 시안 만들어줘")

UltShatter (PawnRushSkillFx.PrevizLook.cs) at the judgement (UltFlow.cs, grades !! and !): the floor's tiles round the blow
pop up in a wave outward (0.25 s), float 1.6-2.4 s, and settle back home over 0.9 s (show clock). Two clips so the float
can be any length: U at the judgement, V when the tiles come back. Model eleven_text_to_sound_v3, prompt influence 0.6, 4
takes each. Takes: raw/U_<n>.mp3, raw/V_<n>.mp3. On the page the whole run plays U with the night lifting (E) at 6 s and V
2.25 s later.
U (1.2 s): Stylized video game sound: square stone floor tiles of a chess board snapping loose and lifting into the air, a
quick rippling burst of crisp tile cracks and pops spreading from the center outward, then a rising airy whoosh that
floats up into a light weightless magical shimmer. Clean, punchy, arcade game feel, no big boom, not realistic, no voice,
no music.
V (1.5 s): Stylized video game sound: floating stone chess board tiles drifting back down and slotting into place one
after another, a soft descending whoosh followed by a quick cascade of solid satisfying stone clacks settling into the
floor, ending with one final clean click like a puzzle piece locking in. Tight, clean, arcade game feel, not realistic,
no voice, no music.
Round 7 cost 4 x 4 + 4 x 5 = 36 credits.

Round 7b (user 12-08 "v 다른 소리로 교체"): V's stone clacks one by one are off the page (raw/V_<n>.mp3 kept); two new
directions, 1.2 s, eleven_text_to_sound_v3, influence 0.6, 4 takes each. Takes: raw/VB_<n>.mp3, raw/VC_<n>.mp3.
VB (the board snapping back like a magnet): Stylized video game sound: a magical board snapping back together, a short
reversed swell sucking inward, then one deep soft satisfying magnetic thump with a bright shimmering chime ring on top
that fades out smoothly. Feels like everything clicking back into place at once. Clean, polished, arcade game feel, not
realistic, no voice, no music.
VC (the whole board landing at once): Stylized video game sound: a whole game board dropping back down and landing all at
once, a quick falling whoosh into one heavy punchy low thud with a short airy dust puff and a soft rumbling tail, solid
and final. Clean, punchy, arcade game feel, not realistic, no voice, no music.
Round 7b cost 8 x 4 = 32 credits.

Picked (user 12-08 "판이 떠오르는 건 2차 자석처럼 착 붙은의 시안 1 사운드로 판이 제자리로 돌아옴은 2차 판 전체가 한 번에 쿵
내려 않음의 시안 2"): VB_1 -> Assets/Resources/SwordFightUltSfx/UltBoardLift.wav, VC_2 -> UltBoardSettle.wav
(process_board.py, -19 dBFS RMS; the settle's thud is 0.2 s in). Played by UltShatter (PawnRushSkillFx.PrevizLook.cs)
through SwordBoardShatterSound (PawnRushSkillFx.SwordLook.cs), Sword Fight only.

## Round 8 (user 12-08 "1 2 3 넣어줘"): judgement by grade, each capture and check, the !! stamp

The moments left quiet when the code-made sounds went off in Sword Fight (R1028 ⑦). eleven_text_to_sound_v3,
prompt_influence 0.6, 4 takes each, 112 credits (H 4x5.33, I 4x4, J 4x2.67, L 4x4, K 4x2, M 4x3, N 4x3.33).

- H 판정 !! (1.6 s): Stylized video game sound: a brilliant result stinger, a bright triumphant magical shimmer burst with a rising sparkling sweep and a warm golden bloom ringing out, glorious and rewarding, like landing a perfect combo. Short, polished, arcade game feel, no voice, no music, no melody.
- I 판정 ! (1.2 s): Stylized video game sound: a great result stinger, a crisp bright positive chime pop with a short sparkling shimmer tail, satisfying and clearly good but smaller than a jackpot. Clean, polished, arcade game feel, no voice, no music, no melody.
- J 판정 무난 (0.8 s): Stylized video game sound: a neutral confirmation result, one soft clean wooden chess piece placement knock with a gentle warm airy tone after it, calm and plain, neither exciting nor bad. Clean, arcade game feel, no voice, no music.
- L 판정 ?! / ?? (1.2 s): Stylized video game sound: a disappointing result stinger, a dull deflating low thud with a downward sliding wobbly tone fading out, like a fizzled miss, a little comedic but not silly. Clean, arcade game feel, no voice, no music.
- K 적 잡기 (0.6 s): Stylized video game sound: an enemy piece captured, a sharp punchy wooden chess piece knock combined with a bright clean metallic ding on top, short and satisfying like a combo counter tick. Arcade game feel, not realistic, no voice, no music.
- M 체크 (0.9 s): Stylized video game sound: a check warning alert when the king is hit, two quick tense bright metallic stabs, urgent and sharp with a short ringing tail, like a danger alarm in a strategy game. Clean, arcade game feel, no voice, no music.
- N !! 도장 (1.0 s): Stylized video game sound: a dramatic freeze-frame stamp, time stops with a heavy punchy impact slam and a bright crystalline flash ring, then a short suspended airy hang. Cinematic hit, arcade game feel, no voice, no music.

In the game until the user picks: take 1 of each -> Assets/Resources/SwordFightUltSfx/UltJudgeBrilliant (H_1, -18 dBFS),
UltJudgeGreat (I_1, -19), UltJudgePlain (J_1, -21), UltJudgeBad (L_1, -20), UltCapture (K_1, -21), UltCheck (M_1, -20),
UltKeyStamp (N_1, -18) (process_board.py). Played by SwordJudgeSound / SwordCaptureSound / SwordStampSound
(PawnRushSkillFx.SwordLook.cs), Sword Fight only.

## Round 9 (user 12-08 "오키 좋아 이제 킹 개인 사운드 적용 시키자"): the king's own (킹 워크)

R1028's order ③ for the king: the walk's beats, quiet in Sword Fight since the code-made sounds went off (⑦).
eleven_text_to_sound_v3, prompt_influence 0.6, 4 takes each, 136 credits (WA 4x5, WB 4x3, WC 4x3, WD 4x2, WE 4x6, WF 4x2,
WG 4x2, WH 4x5, WI 4x3, WJ 4x3).

- WA start, the gold hologram giant (1.6 s): Epic video game ultimate ability sound: a mighty king rises as a giant, a deep resonant regal power surge swelling up with a heavy armored low boom, a shimmering golden holographic energy bloom and crackle growing over it, majestic and overwhelming. Cinematic, no voice, no music, no melody.
- WB a teammate pulled in (0.9 s): Video game sound: an ally being magically pulled toward a king, a warm rising whoosh with a soft magnetic tug and drifting ember crackles trailing behind it, smooth and quick. Cinematic, no voice, no music.
- WC taken into the train (0.8 s): Video game sound: a soldier joins the king's procession, a solid armored clank and a firm boot step locking into place with a bright golden star shimmer ring on top, proud and satisfying. Cinematic, no voice, no music, no melody.
- WD the march's step (0.5 s): A single heavy marching step of an armored royal procession, several armored boots stomping the stone floor in perfect unison with a short metallic jingle of armor, one step only, tight and punchy. No voice, no music.
- WE the majority (1.8 s): Epic video game power-up sound: the king's army reaches full strength, a huge rallying armored stomp in unison followed by a massive swelling regal power surge, deep sub boom and a radiant golden energy roar spreading out, triumphant and overwhelming. Cinematic, no voice, no music, no melody.
- WF knocked out of the train (0.7 s): Video game sound: a soldier knocked out of the king's procession, a dull armored stumble thud and golden embers fizzling out and dying with a short descending hiss, a small loss. No voice, no music.
- WG the wave gathering (0.6 s): Video game sound: a king gathering power for a shockwave, air and dust violently sucked inward in a fast rising reverse whoosh, a tightening low rumble and crackling energy charging up to a peak, then cut. Cinematic, no voice, no music.
- WH the wave's blast (1.5 s): Epic video game ultimate sound: a king unleashes a massive shockwave, an enormous concussive blast with a deep sub-bass boom, a wall of air and dust roaring outward across a stone floor, debris and crackling golden energy, powerful and devastating. Cinematic, no voice, no music.
- WI thrown by the wave (0.9 s): Video game sound: an armored warrior hit by a shockwave and thrown through the air, a heavy crunching body impact with a sharp burst of shoved air, then a fast whoosh of flying away with sparks. Cinematic, no voice, no music.
- WJ the walk's shove (0.8 s): Video game sound: a giant king shoves an enemy aside as he walks, a heavy body bump thud with a thick liquid ink splash and rippling watery whoosh spreading outward, weighty and smooth. No voice, no music.

In the game until the user picks: take 1 of each -> Assets/Resources/SwordFightUltSfx/KingUltRise (WA_1, -18 dBFS),
KingUltPull (WB_1, -21), KingUltJoin (WC_1, -20), KingUltMarch (WD_1, -22), KingUltMajority (WE_1, -17), KingUltFall
(WF_1, -21), KingUltGather (WG_1, -20; its peak 0.28 s in), KingUltWave (WH_1, -17), KingUltHit (WI_1, -19), KingUltShove
(WJ_1, -20) (process_board.py). Played by KwSound (PawnRushSkillFx.KingWalk.cs), Sword Fight only.

Picked (user 12-08 "킹 충격파 모으기 시안 2 교체"): WG_2 -> KingUltGather.wav (-20 dBFS, its peak 0.38 s in: played
at the warning without delay, just before the blast at 0.4 s).

## Round 10 (user 12-09 "그냥 밀칠 때 뿅뿅뿅 소리나는 거 교체 해"): the walk's shove again

WJ_1 (ink splash, watery whoosh) came out as bloops, played at every first shove of the walk. 4 takes, 0.7 s, ~9 credits:

- WK: Video game sound: a giant armored king barges into an enemy and shoves him aside, one heavy dull body slam thud with a deep low punch, a short crunch of armor plates and a quick dry whoosh of air as the body is thrown, weighty and solid. Single impact only. No water, no bubbles, no bloops, no beeps, no electronic tones, no voice, no music.

In the game until the user picks: WK_1 -> KingUltShove (-20 dBFS, process_board.py).

## Round 11 (user 12-09 "그 소리 대체 할 만한 사운드 넣어"): the push going on

The bloops were the pawn's bump (PawnRushSkillSfx, PawnHit) at every shove 0.2 s apart; it is left out for the king's walk in
Sword Fight. In its place, 4 takes, 0.5 s:

- WL: A single short soft shove of a body being pushed along by a giant: a muffled low cloth-and-leather thump with a brief gritty scrape of boots skidding on a stone floor, subtle and dry, very short, made to repeat quietly. No water, no bubbles, no bloops, no beeps, no tones, no voice, no music.

In the game until the user picks: WL_1 -> KingUltPush (-22 dBFS), played by KwShoveGoing at 0.4, pitch 0.92-1.06.

Then (user 12-09 "그냥 계속 때리기 넣어주면 안돼?"): WL out of the game (KingUltPush gone); the push going on plays WK
(KingUltShove) again at 0.6, pitch 0.9-1.08.

## Round 12 (user 12-09 "퀸 사운드 넣어"): the queen's own (여왕 강림)

R1030's order ③ for the queen, as the king's round 9. eleven_text_to_sound_v3, prompt_influence 0.6, 4 takes each, 168
credits (XA 4x5, XB 4x10, XC 4x3, XD 4x7, XE 4x3, XF 4x3, XG 4x8, XH 4x3). Flow pHT9pbZNYJmKtgiJNoR1.

- XA start, launching into the sky (1.5 s): Epic video game ultimate ability sound: a warrior queen launches herself high into the night sky, a deep heavy bass thump as she pushes off a stone floor, then a powerful rising rush of wind tearing upward with roaring fire and crackling embers swirling around her, swelling and majestic. Realistic, cinematic, no voice, no music, no melody, no electronic tones.
- XB the wind while she flies (3 s, loop on): Seamless loop: steady strong wind rushing past a figure flying high in the air at night, a low airy roar with a soft flutter and a quiet crackle of burning embers riding along, even and continuous with no beginning or end. Realistic ambience, no voice, no music, no tones.
- XC a dive (1 s): A fiery meteor diving straight down from the sky: a fast rising roaring whoosh of tearing air and rushing fire growing louder and closer over one second, building to a peak right at the end and cut just before impact. Realistic, cinematic, no impact, no voice, no music, no electronic tones.
- XD the dive's blow (2 s): A massive meteor-like impact as an armored warrior slams down onto a stone floor from the sky: an enormous concussive boom with a deep sub-bass thud, stone cracking and splitting, debris chunks clattering back down, a burst of fire and sparks, then a rolling rumble and settling dust. Realistic, cinematic, devastating, no voice, no music, no electronic tones.
- XE one she strikes (0.8 s): An armored warrior struck by a crushing blow from above and thrown through the air: a heavy crunching body impact with clanking armor, a sharp burst of sparks, then a fast fiery whoosh flying away. Realistic, cinematic, no voice, no music, no electronic tones.
- XF rising again after a dive (0.8 s): A warrior pushes off the ground and springs back up into the air: a short firm stomp on stone, a puff of dust, then a quick strong upward whoosh of wind with a few crackling embers. Realistic, no voice, no music, no electronic tones.
- XG the sacrifice (2.5 s): A cataclysmic sacrificial blast: a warrior queen crashes down and explodes in a huge burst of fire, a colossal deep boom shaking the ground, stone floor shattering, a roaring fireball and a long storm of crackling embers falling and fading into a low rumble. Realistic, cinematic, overwhelming, no voice, no music, no electronic tones.
- XH coming down at the end (0.8 s): A warrior descends from the air and lands softly but heavily on a stone floor: a fading wind, a solid armored boot landing thud, a small puff of dust and the last embers fizzling out. Calm ending, realistic, no voice, no music, no electronic tones.

In the game until the user picks: take 1 of each -> Assets/Resources/SwordFightUltSfx/QueenUltRise (XA_1, -18 dBFS),
QueenUltWind (XB_1, -24, kept whole as a loop), QueenUltDive (XC_1 played backwards and kept whole: all four XC takes came
out loudest at 0.1 - 0.2 s, a whoosh going past; reversed it peaks at 0.83 s, just before she lands), QueenUltImpact (XD_1,
-16), QueenUltHit (XE_1, -19), QueenUltLift (XF_1, -21), QueenUltSacrifice (XG_1, -16), QueenUltDown (XH_1, -21)
(process_board.py, `ONLY=Queen`). Played by QdSound / QdWindLoop (PawnRushSkillFx.QueenDescent.cs), Sword Fight only.
Listening page: `KEYS=X` page.py -> listen_queen.html.

## Round 13 (user 12-09 "퀸도 … 홀로그램 자이언트 … 날아다니면서 잔상 … 그에 따른 사운드도"): her hologram

R1030 ② 다듬기 7: she flies as a hologram giant leaving hologram afterimages. These three are for the hologram itself, so
(unlike round 12) they are digital/shimmer sounds. eleven_text_to_sound_v3, prompt_influence 0.6, 4 takes each, 92 credits
(XI 4x6, XJ 4x13, XK 4x4). Flow pHT9pbZNYJmKtgiJNoR1.

- XI the hologram switched on (1.8 s): A large hologram projector powering on: a quick rising digital shimmer and crystalline glassy sparkle sweep, a soft electric crackle and a warm resonant hum swelling up underneath, ending in a bright airy sustain. Clean, cinematic, no music, no voice.
- XJ its hum while she flies (4 s, loop on): Seamless loop of a hovering hologram's steady energy hum: a warm low electric drone with a soft shimmering high glassy tone, faint flickering digital crackles now and then, gentle and even, no swells, no music, no voice.
- XK turning solid again (1.2 s): A hologram turning back into a solid body: a downward sweeping digital shimmer that narrows and condenses, a short glassy crackle, then a soft weighty settle thump as the form becomes solid. Short, clean, cinematic, no music, no voice.

In the game until the user picks: take 1 of each -> QueenUltHolo (XI_1, -19 dBFS), QueenUltHoloHum (XJ_1, -26, kept whole
as a loop), QueenUltSolid (XK_1, -20) (process_board.py, `ONLY=QueenUltHolo` / `ONLY=QueenUltSolid`). Played by QdHoloStart
/ QdHumLoop / QdHolo (PawnRushSkillFx.QueenDescent.cs), Sword Fight only. Listening page: the same listen_queen.html.

## Round 14 (user 12-09 "공통작업 밤화면에 오로라도 실제로 멋있게 보이게 해줘 그에 대한 사운드도 추가 해주고"): the aurora

Every ultimate's night in Sword Fight brings the northern lights into the hall (PawnRushSkillFx.SwordAurora.cs). Flow
EG1QnxyoIsvUkWDFHQJg, 4 takes each, ~140 credits. (Downloaded first as XA / XB by mistake over the queen's round 12 raw
takes; those were fetched again from flow pHT9pbZNYJmKtgiJNoR1 by their session ids, same sizes, and these renamed.)

- AUR the aurora breaking out (2.5 s): Cinematic video game sound: the northern lights suddenly blaze across a dark night sky, a deep soft airy swell rising from silence, cold shimmering glassy harmonics and a high crystalline sparkle unfurling like a vast curtain of light, ethereal, awe-inspiring and calm, fading into a gentle hum. No voice, no music, no melody, no drums.
- AUB while it hangs (8 s, loop on): Seamless ambient loop: the hum of the northern lights over a frozen night, a soft cold airy drone with slow breathing swells, faint whispering crackle and delicate glassy shimmering overtones drifting slowly, mysterious and vast, steady and quiet. No voice, no music, no melody, no beat.

In the game until the user picks: AUR_1 -> AuroraBloom (-19 dBFS, played at 0.75 as the curtains break out), AUB_1 ->
AuroraBed (-26, kept whole as a loop, 0.6 times how bright the curtains are) (process_board.py).

## Round 15 (user 12-09 "비숍 사운드 넣어줘 기존에 있는 내려 찍기 사운드도 교체 해주고"): the bishop's own (성검 소환)

R1033 ③, Sword Fight only (PawnRushSkillFx.HolyDescent.cs, HdSound). Realistic, like the king's and queen's: iron, chains
and stone; only the hologram sword's own sounds lean on shimmer. Flow 0CwIFnyzDfnDJOTcXcgO, eleven_text_to_sound_v3,
prompt_influence 0.6, 4 takes each, 276 credits. Raw takes `raw/YA_1 ~ YJ_4.mp3`.

- YA the rise (1.5 s): Epic video game ultimate ability sound: a holy knight slowly rises into the air above a stone floor, a deep soft bass rumble and an upward rush of air lifting dust, a bright silvery crystalline shimmer of sacred light swirling up around him, solemn and majestic. Realistic, cinematic, no voice, no choir, no music, no melody, no electronic tones.
- YB the winch coming up (2 s): A heavy iron chain winch rising up out of a hatch in a stone floor: a metal hatch grinding open, stone scraping, big iron gears clanking and chains rattling as the machine pushes up, ending in one heavy solid iron landing thud with a puff of dust. Realistic, cinematic, mechanical, no voice, no music, no electronic tones.
- YC a chain thrown and wrapping (1.2 s): A heavy metal chain shot out like a whip and wrapping around an armored warrior: a fast rattling chain lash whooshing through the air, then the links coiling around a body with a quick metallic rattle and one hard snap as it pulls tight. Realistic, cinematic, no voice, no music, no electronic tones.
- YD one heave of the winch (0.8 s): One heavy heave of a big iron winch: a loud ratchet clank and a deep gear thunk as the drum turns once, chains snapping taut with a short metal strain creak and a rattle of links. Short, weighty, realistic, no voice, no music, no electronic tones.
- YE the reel (3 s, loop on): Seamless loop: heavy chains being slowly reeled in onto a turning iron drum, a steady low grinding of gears, a continuous rattle of chain links sliding over metal and a faint scrape of armored bodies dragged across a stone floor, even and continuous with no beginning or end. Realistic, no voice, no music, no tones.
- YF the sword up, the gate open (2.5 s): A sword flies up into a dark stormy sky and a gate of light tears open in the clouds: a sharp ringing blade whoosh shooting upward, then a deep rolling rumble of storm clouds parting and a vast bright shimmering swell of holy light pouring down, awe-inspiring. Cinematic, no voice, no choir, no music, no melody.
- YG the giant sword coming down (3.4 s): A gigantic glowing hologram sword slowly descending from the sky: a deep resonant energy hum with a glassy shimmering tone and soft flickering digital crackles, a low metallic sword resonance slowly swelling and building tension, getting louder and closer toward the end, ominous and vast, no impact. Cinematic, no voice, no music, no melody.
- YH the blow (2.5 s): A colossal holy sword plunges straight down and stabs through an iron machine into a stone floor: a sharp ringing blade swoosh into an enormous concussive impact boom with a deep sub-bass thud, iron machinery bursting apart, chains snapping and metal shrapnel clattering, stone cracking, a bright crystalline ring of the blade, then a rolling rumble. Realistic, cinematic, devastating, no voice, no music, no electronic tones.
- YI the sword crumbling to dust (2.4 s): A giant glowing crystal blade softly crumbling away into fine glittering dust: a gentle sparkling granular hiss like sand and powdered glass trickling and scattering on a light wind, tiny crystalline tinkles, a faint fading shimmer, slowly thinning out to silence. Delicate, cinematic, no voice, no music, no melody, no impact.
- YJ his way down (1.4 s): A knight descends from the air and lands on a stone floor: a fading soft whoosh, a solid armored boot landing thud, the clink of a sword sliding back into its sheath, while a heavy iron hatch in the floor grinds shut with a low thump. Calm ending, realistic, no voice, no music, no electronic tones.

In the game until the user picks, take 1 of each (process_board.py, `ONLY=Bishop`): YA_1 -> BishopUltRise (-18 dBFS, at
the key over the common cue), YB_1 -> BishopUltWinch (-20, its landing thud moved to 0.9 s, when the winch is up), YC_1
-> BishopUltChain (-21, its snap at 0.25 s = the chain's flight, 0.6 per one bound), YD_1 -> BishopUltHeave (-20, its
thunk at 0.3 s = the drum's turn, on each of the five heaves, a little higher each), YE_1 -> BishopUltReel (-24, kept whole
as a loop, 0.4 through the drag), YF_1 -> BishopUltGate (-19, as the sword shoots up), YG_1 -> BishopUltDescend (-20; all
four YG takes came out loudest at the start and dying away, so it is played **backwards**, its swell 3.1 s in = just
before the blow, cut at the blow), YH_1 -> BishopUltBlow (-16, its boom moved to 0.04 s = on the blow; it replaces the hit
knock FeelHit / QueenHit there), YI_1 -> BishopUltDust (-20, 0.8 s after the blow, as the blaze ends), YJ_1 ->
BishopUltDown (-21, his landing at 0.55 s of his 0.6 s way down). Listening page: `listen_bishop.html` (`KEYS=Y`, not for
commit).

## Round 16 (user 12-09 "룩 궁극기 소리 작업 시작해"): the rook's own (룩앤롤)

R1029 ③, Sword Fight only (PawnRushSkillFx.RookRoll.cs, RrSound / RrRollLoop). Realistic and heavy like the king's,
queen's and bishop's: stone, grit, armour, no tones. It replaces what Sword Fight played for the rook: the knight's leap
at the topple and the lift, the knight's stomp on each pin, the Pawn Rush rook's wall. Flow FjPEtkE04LdjsIcebIww,
eleven_text_to_sound_v3, prompt_influence 0.6, 4 takes each, 184 credits (RRA 4x6, RRB 4x13, RRC 4x3, RRD 4x5, RRE 4x3,
RRF 4x7, RRG 4x4, RRH 4x5). Raw takes `raw/RRA_1 ~ RRH_4.mp3` (RR = rook roll; the single letters are taken).

- RRA the topple, at the key (1.8 s): Epic video game ultimate ability sound: a colossal stone castle tower slams down onto its side on a stone floor, starting right away with a massive concussive crash and a deep sub-bass boom, stone cracking and grinding, debris and grit bursting out, then a heavy groaning rumble as the huge column starts to roll. Realistic, cinematic, overwhelming, no voice, no music, no melody, no electronic tones.
- RRB the roll (4 s, loop on): Seamless loop: a giant heavy stone column rolling fast across a wooden and stone floor, a deep continuous rumbling roar like rolling thunder, heavy grinding and crunching of grit under its weight, floor boards creaking and rattling as it passes, powerful and even, continuous with no beginning or end. Realistic, no voice, no music, no tones.
- RRC the rook lift (1 s): A massive stone column bounces up off a stone floor into the air: a heavy deep thud as it pushes off, a crunch of grit and stone, then a big heavy whoosh of air rising upward. Realistic, cinematic, weighty, no voice, no music, no electronic tones.
- RRD coming down (1.5 s): A massive stone column crashes down from the air onto a stone floor: an enormous heavy slam right at the start with a deep sub-bass boom, the floor cracking, gravel and debris bouncing, then a short rolling rumble. Realistic, cinematic, devastating, no voice, no music, no electronic tones.
- RRE a pin (1 s): A giant rolling stone column ploughs into an armored warrior and flings him away: a heavy crunching blunt impact of stone against steel armor right at the start, a loud metallic clang and armor plates rattling, then a fast whoosh of a body thrown through the air. Realistic, cinematic, weighty, no voice, no screams, no music, no electronic tones.
- RRF the strike (2 s): Epic video game sound: a colossal stone column smashes through a whole group of armored warriors at once like a giant bowling strike, a huge thunderous crash with a deep boom, many steel armor pieces clanging and scattering in every direction, a burst of stone debris, then a satisfying rolling rumble fading out. Realistic, cinematic, triumphant, no voice, no cheering, no music, no electronic tones.
- RRG a wall (1.3 s): A rolling giant stone column slams into a thick stone wall and bounces back: a massive blunt crash right at the start, stone chipping and cracking, chunks of rubble clattering down, a deep heavy thud echoing in a big hall. Realistic, cinematic, no voice, no music, no electronic tones.
- RRH standing up at the end (1.4 s): A huge stone castle tower is set back upright on a stone floor: starting right away with one solid heavy settling thud, a short deep grinding of stone on stone, a low creak, then a little dust and grit trickling down into silence. Calm ending, realistic, cinematic, no voice, no music, no electronic tones.

In the game until the user picks, take 1 of each (process_board.py, `ONLY=Rook`): RRA_1 -> RookUltTopple (-17 dBFS, at
the key over the common cue, SwordCueLevel), RRB_1 -> RookUltRoll (-24, kept whole as a loop: 0.3 slow to 0.5 fast of the
viewer's level, 0.12 in the air, pitch 0.88 - 1.12 by speed, eased in 0.25 s, faded out in 0.3 s), RRC_1 -> RookUltJump
(-20), RRD_1 -> RookUltLand (-17, a crash while it was in the air), RRE_1 -> RookUltHit (-19; all four RRE takes swell
0.15 - 0.25 s before the crunch, so its loudest is moved to 0.06 s = on the pin; pitch 0.94 - 1.06), RRF_1 ->
RookUltStrike (-16), RRG_1 -> RookUltWall (-18, pitch 0.96 - 1.04), RRH_1 -> RookUltStand (-20; all four RRH takes came
out as a grind swelling to its loudest at 0.5 - 0.8 s rather than a thud first). Listening page: `listen_rook.html`
(`KEYS=RR`, not for commit).

## Round 17 (user 12-09 "사운드 추가해줘", right after "바닥에 칼이 떨어질 때 파티클이 크게 퍼져 보이게 해줘"): the bishop's blow spreading out

R1033 ② 다듬기 7: the blow now throws its dust, sparks and motes of light out over the whole board; these three play
under the blow (BishopUltBlow), one each for what it throws out. Same flow 0CwIFnyzDfnDJOTcXcgO, eleven_text_to_sound_v3,
prompt_influence 0.6, 4 takes each, 96 credits. Raw takes `raw/YK_1 ~ YM_4.mp3`.

- YK the dust's shock wave (2.2 s): The shockwave right after a colossal impact, without the impact itself: a huge rush of air and dust bursting outward in all directions across a vast stone floor, a deep low whoosh sweeping away from the listener, grit and gravel sprayed hissing over the stone, then a long rolling rumble trailing off into the distance. Realistic, cinematic, no boom at the start, no voice, no music, no electronic tones.
- YL the sparks skidding out (2.2 s): Hundreds of hot metal sparks and small stone chips flung out low across a stone floor: a bright crackling sizzle of sparks skittering, skidding and bouncing away in every direction, many tiny metallic ticks and pings and a dry rattle of chips scattering, spreading far out and thinning away. Realistic, no impact, no boom, no voice, no music, no electronic tones.
- YM the motes of light scattering (3 s): Countless tiny motes and flakes of holy silver light flung out wide over a great hall and drifting there: a soft airy outward whoosh opening into a delicate glittering shimmer of crystalline twinkles and tiny glassy tinkles floating in the air, slowly settling and fading away to silence. Magical, calm, no impact, no voice, no music, no melody, no choir.

In the game until the user picks, take 1 of each (process_board.py): YK_1 -> BishopUltWave (-19 dBFS, 0.75 of the
viewer's level, 0.03 s after the blow), YL_1 -> BishopUltSkid (-21, 0.55, 0.08 s after, pitch 0.97 - 1.03), YM_1 ->
BishopUltScatter (-22, 0.5, 0.15 s after). Listening page: `listen_bishop.html` (`KEYS=Y`, not for commit).

## Round 18 (user 12-09 "나이트 전용 사운드 넣어줘"): the knight's own (나이트메어)

R1038 ③, Sword Fight only (PawnRushSkillFx.Nightmare.cs, NkSound in PawnRushSkillFx.NightmareLook.cs). Realistic and
heavy like the king's, queen's, bishop's and rook's: a black armoured war horse, iron shoes, steel barding, stone, the fire
off its hooves, no tones. It replaces what Sword Fight played for the knight: Pawn Rush's leap and stomp clips (the chime
and the code-made miss were off there already). Flow B1FntEYjRGR0C4qj0VQr, eleven_text_to_sound_v3, prompt_influence 0.3
(the connector's default this time), 4 takes each, 476 credits (17 a take). Raw takes `raw/NMA_1 ~ NMG_4.mp3` (NM =
nightmare; N alone is taken).

- NMA the horse rearing, at the key (1.76 s): Epic video game ultimate ability sound, 1.8 seconds: a huge black armored war horse rears up, starting right away with a fierce, deep, menacing neigh and a heavy snort, iron-shod hooves crashing down onto a stone floor with a deep sub-bass boom, steel barding and chain mail rattling, a crackle of fire bursting from its hooves. Dark, powerful, realistic, cinematic, no human voice, no music, no melody, no electronic tones.
- NMB the leap (1 - 3 s): A heavy armored war horse leaps high into the air, 1 second: starting right away with its iron-shod hooves kicking off a stone floor in one powerful thud and crack, steel armor plates clanking, a burst of grit, then a big heavy whoosh of air rising upward. Realistic, cinematic, weighty, no neigh, no voice, no music, no electronic tones.
- NMC the plunge (1 s): A massive armored war horse plunging straight down from high in the sky, 1 second: a fast rushing roar of wind that grows louder and deeper and closer, armor rattling in the wind, a hiss of fire trailing from its hooves, building up and cutting off right before the impact. Realistic, cinematic, no impact, no voice, no music, no electronic tones.
- NMD the iron shoe on a head (3 - 4 s): An iron horseshoe stomps down hard on an armored warrior's steel helmet and flings him away, 1 second: starting right away with a loud crushing metallic clang and crunch, steel crumpling, a deep heavy thud, then a fast whoosh of a body thrown through the air. Realistic, cinematic, brutal, no voice, no screams, no music, no electronic tones.
- NME the landing's slam (1.76 s): Epic video game sound, 1.8 seconds: a huge armored war horse crashes down from the sky onto a stone and wooden floor, starting right away with an enormous concussive slam and a deep sub-bass boom, the floor cracking and splitting in long branching lines, chips and debris bouncing, a hiss of fire from its hooves, then a short heavy rumble. Realistic, cinematic, devastating, no neigh, no voice, no music, no electronic tones.
- NMF a fork (2 s): Epic video game sound, 2 seconds: a heavy war horse lands in the middle of several armored warriors and scatters them all at once, starting right away with a huge thunderous crash, many steel armor pieces clanging and flying in every direction, then a fierce triumphant war horse neigh over a rolling rumble fading out. Realistic, cinematic, triumphant, no human voice, no cheering, no music, no electronic tones.
- NMG an empty landing (1.2 - 5 s): An armored war horse lands on an empty stone floor and misses, 1.2 seconds: starting right away with a heavy thud of hooves, iron horseshoes clattering and skidding on stone, armor jingling, a puff of dust, then one short frustrated snort. Realistic, plain, a little disappointing, no boom, no voice, no music, no electronic tones.

In the game until the user picks (process_board.py, `ONLY=Knight`), take 1 but where it does not fit the moment (measured,
not heard): NMA_1 -> KnightUltRear (-17 dBFS, at the key over the common cue, SwordCueLevel), NMB_3 -> KnightUltLeap (-20;
NMB_1 and _2 are 3 s with 0.4 s before the push-off; its loudest moved to 0.06 s; 0.85 of the viewer's level, a step higher
each chained leap), NMC_2 -> KnightUltDive (-22; the only take that swells - to 0.63 s - the others peak at 0.3 s and die;
cut 0.06 s after its loudest, 0.56 s, played to end as the knight lands, 0.75), NMD_1 -> KnightUltStomp (-19, its crunch
moved to 0.04 s, 0.9, pitch 0.95 - 1.05), NME_1 -> KnightUltLand (-17, its slam moved to 0.05 s, 0.95), NMF_1 ->
KnightUltFork (-16, 0.9, 0.04 s after the landing's slam), NMG_4 -> KnightUltMiss (-21, 0.75; NMG_1 - 3 are 3 - 5 s of
clattering). Listening page: `listen_knight.html` (`KEYS=NM`, not for commit).
