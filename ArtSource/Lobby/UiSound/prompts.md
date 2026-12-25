# R738 lobby and settings menu sounds

**R1184 (user 12-25): of what is below only `confirm` (now `MenuMatchStart`, 매칭 시작), `piece`, `MenuMatchFound` and `MenuGoal` are still
in the game; the others have new sounds (the section "R1184 drafts"). The old clips are in `retired/`.**

User 11-21: "설정창, 플레이, 기물도감, 전적 UI 사운드도 넣어야 해". The lobby and the settings window had no sound at all.

ElevenLabs flow "R737 로비 · 설정 UI 소리" (`2Rq0SFKq7Wg1BJSBEbw9`; made under R737 before the number was moved to R738,
another session had taken R737), model `eleven_text_to_sound_v2`, `prompt_influence` 0.45, 4 takes per node, 212 credits.
Take files: `raw/<kind>_<1-4>.mp3`. `bake.py` measures them, picks one per kind (or what `picks.json` names), and writes
`Assets/Resources/UiSound/Menu<Kind>.wav` (played by `Assets/Scripts/Game/MenuSound.cs`); `takes/` holds every take trimmed
the same way for the listening page (`page.py` + `page_template.html` →
https://claude.ai/artifact/FUVfWdvZvRFxTBQktpcUNS).

The AI cannot listen: the picks are by the numbers only (no ringing tone, an early hit, a short tail, not a faint take).
**User decision 11-21: "확정" — the nine picks below stay** (heard on the listening page; not yet heard in the game). To change one: edit `picks.json` (`"click": "2"`, or another kind's take `"hover": "toggle_1"`),
then run `bake.py` again (the command is at its top; uv's own Python failed to install on this PC on 11-21, so it ran on
Blender's: `uv run --no-project --python "C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" --with miniaudio --with numpy python -I bake.py <this folder> <project root>`).

| kind | seconds | prompt | in the game (11-21) |
|---|---|---|---|
| hover | 0.5 | Very soft short game menu hover tick, a tiny crisp muted tap with a faint airy flick, subtle and quiet, modern polished game UI, dry, no ring, no chime, no beep, no voice | not used: all four carry a ringing tone or are near silent → `toggle_1`, quiet (-17 dBFS) |
| click | 0.5 | Crisp punchy game menu button click, a tight satisfying tap with a small low thump under it, polished modern game UI, close-mic, dry, no ring, no chime, no beep, no voice | 4 |
| tab | 0.6 | Quick crisp game menu tab switch, a short light swipe whoosh ending on a tight snappy tap, polished modern game UI, dry, no chime, no voice | 3 |
| open | 0.8 | Smooth game menu panel opening, a soft airy swoosh in that lands on a gentle low thump, polished premium game UI, short, dry, no music, no chime, no voice | 3 |
| close | 0.6 | Game menu panel closing, a short soft reverse swoosh out ending on a muted tap, polished premium game UI, dry, no chime, no voice | 4 |
| toggle | 0.5 | Tiny crisp switch toggle click, a small precise mechanical flick, game settings option changed, very short, close-mic, dry, no ring, no beep, no voice | 3 |
| confirm | 0.7 | Satisfying game menu confirm, a punchy tight snap with a deep soft thump and a short airy tail, start button pressed, premium game UI, dry, no chime, no music, no voice | 2 |
| piece | 0.6 | A wooden chess piece set down firmly on a wooden chessboard, a clean hollow knock with a soft felt thud, close-mic, dry, satisfying, no ring, no voice | 2 |
| page | 0.5 | Quick crisp card flip, a single stiff paper card turned over fast with a light snap, close-mic, dry, no voice | 2 |

Peaks after trimming (dBFS, `bake.py` PEAK): hover -17, click -7, tab -7, open -6, close -8, toggle -9, confirm -3, piece -5, page -8.
The game plays them at the settings' 소리 → 버튼 소리 volume (default 60 %) under 전체 소리.

## R1184 drafts (12-25): 23 sounds in the matchmaking screen's tone

User 12-25: "먼저 빈자리 항목이랑 먼저 넣을 것부터 해서 일레븐 랩스에 시안 받아 와 사운드는 우리 매칭 분위기 느낌으로". The 12 empty places plus the 11 "먼저" additions of `Docs/Architecture/UI.md` 3-2. The tone is the
course reveal's (`ArtSource/Loading/CourseReveal/SoundC/prompts.md`): a tight low thump under a crisp top, a short swoosh into a
snap, steel latches, dry, no chime or beep.

ElevenLabs flow "R1184 UI sound drafts (matchmaking feel)" (`O5MdPnxHoKwEOqiqooCs`), model `eleven_text_to_sound_v3`,
`prompt_influence` 0.45 (c: 0.5), 2 takes a prompt, 108 takes, about 131 credits. Prompt a = game UI, b = wood and steel, c = a second try where a or b came
out near silent or not as asked. Files: `raw_R1184/<label><take>.mp3` (this PC only), prompts and generation ids in
`drafts_r1184.json`. `drafts_r1184.py` trims and levels them into `drafts_R1184/<kind>_<n>.wav` (numbers in `report.json`),
`drafts_page_r1184.py` + `drafts_r1184.html` build the listening page: https://claude.ai/artifact/LpHWfLDPea5CCJ2JdmHp36

**Picked by the user by ear (12-25), put into the game by `pick_r1184.py`:** "마우스 올림 3, 클릭 1, 탭 1, 창 열기 6, 창 닫기 3, 토글 4, 확정 1, 물건 고르기 3, 매칭 메달 착지 7, 쪽 넘김 3, 메시지 5, 파티 초대 5, 폰 러쉬 시작의 그물 4, 소드 파이트 시작의 두 칼 4, 메달이 날아감 3, 모드 도장 4, 파티원이 들어옴 4, 파티원이 나감 2, 구매 완료 2, 장착과 해제 2, 안 되는 일 알림 2, 화면 전환 닫힘 1, 화면 전환 열림 2". curtainclose and curtainopen were taken out again the same day ("씬 넘어 가는 장면은 아무 소리 없는게 좋아"). The AI cannot listen; "by numbers" below is only the
wave's shape (an early hit, no ringing, a low thump with a crisp top).

| label | seconds | prompt |
|---|---|---|
| hover_a | 0.5 | Tiny soft game menu hover tick, one very short muted click with a faint airy flick, esports matchmaking interface, close-mic, dry, quiet, no ring, no beep, no chime, no voice |
| hover_b | 0.5 | One very faint fingertip tap on polished hardwood, tiny and short, close-mic, dry, quiet, no ring, no voice |
| hover_c | 0.5 | One short crisp wooden tick, small hardwood peg tapped once, close-mic, dry, clear, no ring, no voice |
| click_a | 0.5 | Crisp punchy game menu button click, one tight short snap with a small low thump under it, esports matchmaking interface, close-mic, dry, no ring, no beep, no chime, no voice |
| click_b | 0.5 | Short firm press of a heavy steel latch button, one tight metal click with a muted low knock, close-mic, dry, no ring, no voice |
| tab_a | 0.6 | Quick light swipe whoosh ending on a tight crisp snap, menu tab switching, esports matchmaking interface, short, dry, no chime, no voice |
| tab_b | 0.6 | Small hardwood slider shoved fast and stopping with one crisp knock, close-mic, short, dry, no ring, no voice |
| tab_c | 0.6 | Loud quick wooden slide and a sharp solid clack at the end, drawer latch snapping into place, close-mic, punchy, dry, no ring, no voice |
| open_a | 0.8 | Fast airy swoosh in that lands on a tight low thump, game menu panel sliding open, esports matchmaking interface, dry, no music, no chime, no voice |
| open_b | 0.8 | Steel bolt sliding open quickly, short smooth metal slide ending in a soft heavy clunk, close-mic, dry, no ring, no voice |
| close_a | 0.6 | Short soft reverse swoosh pulling away and ending on a muted tap, game menu panel closing, esports interface, dry, no chime, no voice |
| close_b | 0.6 | Small heavy wooden lid closing quickly, soft short thud with a quiet steel latch click, close-mic, dry, no ring, no voice |
| close_c | 0.6 | Quick punchy UI swoosh out ending on a tight low tap, game menu panel snapping shut, modern esports interface, dry, no chime, no voice |
| toggle_a | 0.5 | Tiny precise switch flick, one sharp dry click with a small low tap under it, game option changed, esports interface, close-mic, very short, no ring, no beep, no voice |
| toggle_b | 0.5 | Small steel toggle lever snapped once, short crisp mechanical click, close-mic, dry, no ring, no voice |
| confirm_a | 0.7 | Punchy game UI confirm, a hard tight snap with a deep thick thump and a very short airy tail, choice locked in, esports matchmaking menu, dry, no chime, no music, no voice |
| confirm_b | 0.7 | Steel latch snapping shut with one solid heavy clunk, crisp and punchy, short and tight, close-mic, dry, no ring, no voice |
| confirm_c | 0.7 | Loud mechanical latch lock-in clunk, heavy steel bolt slamming shut at once, crisp and punchy, close-mic, short, no ring, no voice |
| item_a | 0.5 | Light crisp game UI selection tick with a small soft pop under it, item picked from a list, esports interface, close-mic, dry, short, no ring, no chime, no voice |
| item_b | 0.5 | Small polished steel object set down on felt covered hardwood, one soft short tap with a tiny clink, close-mic, dry, no voice |
| item_c | 0.5 | Loud crisp game UI selection tick, one sharp short plastic click with a tight low thump under it, close-mic, dry, punchy, no ring, no chime, no voice |
| land_a | 0.6 | Very short drop ending in a tight punchy thud with a crisp snap on top, heavy token locking into its slot, esports matchmaking interface, dry, no ring, no chime, no voice |
| land_b | 0.6 | Heavy brass medallion slapped flat onto a hardwood table, one short solid thud with a brief metal edge, close-mic, dry, no long ring, no voice |
| page_a | 0.5 | Quick thin swipe whoosh with a light crisp snap at the end, next page in a game menu, esports interface, short, dry, no chime, no voice |
| page_b | 0.5 | One stiff thick card flipped over fast onto a wooden table, light sharp snap, close-mic, dry, no voice |
| message_a | 0.6 | Short chat message notification, two quick low rounded synth blips, soft and tight, esports game interface, dry, not alarming, no long ring, no voice |
| message_b | 0.6 | Two quick gentle knocks on hollow hardwood, warm friendly message notice, close-mic, dry, short, no voice |
| invite_a | 1 | Party invite alert, a quick rising swoosh into two tight bright synth stabs with a low punch under them, confident and exciting, esports matchmaking interface, short tail, no voice |
| invite_b | 1 | Short royal brass horn stab, two quick rising notes over one low drum hit, tight and proud, dry, short tail, no voice |
| startnet_a | 1.1 | Net thrown fast, a quick spreading cloth whoosh followed by a rapid run of tiny crisp clicks fading out, energetic, tight, dry, no music, no voice |
| startnet_b | 1.1 | Racing flag snapping open hard, one sharp cloth crack with a fast short flutter after it, close-mic, dry, no crowd, no voice |
| startnet_c | 1.2 | Rapid run of tiny wooden beads rattling out across a wooden board over a soft cloth whoosh, fast and energetic, fading, close-mic, dry, no voice |
| clash_layer | 0.8 | Two steel sword blades striking once, hard sharp clash with a heavy low punch, very short tail, close-mic, dry, no voice |
| startsword_a | 1 | Two very fast sword swishes in quick succession ending in one sharp steel clash, tight and punchy, short tail, dry, no voice |
| swish_layer | 0.5 | Single very fast thin sword swing whoosh, sharp airy slice, close-mic, dry, no impact, no voice |
| flight_a | 0.6 | Fast light whoosh with a quick spinning flutter, tossed coin rushing past, esports interface, short, dry, no impact, no chime, no voice |
| flight_b | 0.6 | Heavy metal disc thrown through the air, short low whirring whoosh, close, dry, no impact, no voice |
| modestamp_a | 0.9 | Big punchy game UI stamp impact, deep tight sub thump with a hard crisp snap on top, short tail, mode selected, esports matchmaking, single hit, no chime, no voice |
| modestamp_b | 0.9 | Heavy steel seal stamped hard onto thick hardwood, loud solid thud with a sharp crack, single hit, close-mic, dry, no ring, no voice |
| partyjoin_a | 0.8 | Teammate joined the lobby, a tight punchy thump followed at once by one short bright rising synth blip, esports matchmaking interface, dry, short tail, no voice |
| partyjoin_b | 0.8 | Large wooden chess piece dropped upright onto a wooden board, clean hollow knock with a low thump and a tiny settling wobble, lively, close-mic, dry, no voice |
| partyleave_a | 0.7 | Teammate left the lobby, one short soft falling synth blip with a light whoosh pulling away, esports interface, subdued, dry, no voice |
| partyleave_b | 0.7 | Wooden chess piece dragged off a wooden board and lifted away, short soft scrape and one light hollow tap, subdued, close-mic, dry, no voice |
| buy_a | 1 | Purchase confirmed in a game shop, a hard tight snap then a quick burst of bright metal coins, punchy and satisfying, short tail, dry, no voice |
| buy_b | 1 | Small heavy pouch of gold coins dropped on a wooden counter, one solid thud with a rich short jingle, close-mic, dry, no voice |
| wear_a | 0.6 | Gear equipped, a very quick metallic slide into a tight snap lock with a low thump, esports game interface, short, dry, no chime, no voice |
| wear_b | 0.6 | Leather strap pulled tight and a steel buckle clicking shut, one quick short motion, close-mic, dry, no voice |
| error_a | 0.5 | Soft low denied UI sound, two quick muted dull synth thuds, not harsh, esports game interface, short, dry, no buzzer, no voice |
| error_b | 0.5 | Locked wooden door nudged once, one short dull low double knock, close-mic, dry, soft, no rattle, no voice |
| curtainclose_a | 0.8 | Fast sweeping whoosh rushing in and slamming into one tight deep thump at the end, screen transition closing, esports matchmaking interface, dry, no chime, no voice |
| curtainclose_b | 0.8 | Many small wooden tiles clattering together very fast and locking with one solid heavy knock at the end, close-mic, dry, no voice |
| curtainopen_a | 0.8 | Tight low punch releasing at once into a wide airy whoosh that opens outward and fades, screen transition opening, esports matchmaking interface, dry, no chime, no voice |
| curtainopen_b | 0.8 | One solid wooden knock, then many small wooden tiles flipping away very fast in a light clatter that spreads out and fades, close-mic, dry, no voice |
| curtainopen_c | 0.9 | Fast cascade of small wooden tiles flipping over one after another, rapid light clatter that thins out and fades, close-mic, dry, no voice |

`startsword` 3 and 4 are built from `swish_layer` at 0 and 0.12 s and `clash_layer` at 0.22 s, the times of the lobby's picture.

| kind | the page's numbers | by numbers |
|---|---|---|
| hover | 1 = a1, 2 = a2, 3 = c1, 4 = c2 | 4 |
| click | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 2 |
| tab | 1 = a1, 2 = a2, 3 = b2, 4 = c1, 5 = c2 | 5 |
| open | 1 = a1, 2 = a2, 3 = b1, 4 = b2, 5 = d1, 6 = d2, 7 = e1, 8 = e2, 9 = f1, 10 = f2 | 6 |
| close | 1 = a2, 2 = c1, 3 = c2, 4 = b1, 5 = b2 | 4 |
| toggle | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 1 |
| confirm | 1 = a1, 2 = a2, 3 = b2, 4 = c1, 5 = c2 | 1 |
| item | 1 = a1, 2 = c1, 3 = c2, 4 = b1, 5 = b2 | 3 |
| land | 1 = a1, 2 = a2, 3 = b1, 4 = b2, 5 = d1, 6 = d2, 7 = e1, 8 = e2, 9 = f1, 10 = f2 | 7 |
| page | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 1 |
| message | 1 = a1, 2 = a2, 3 = b1, 4 = b2, 5 = d1, 6 = d2, 7 = e1, 8 = e2, 9 = f1, 10 = f2 | 5 |
| invite | 1 = a1, 2 = a2, 3 = b1, 4 = b2, 5 = d1, 6 = d2, 7 = e1, 8 = e2, 9 = f1, 10 = f2 | 7 |
| startnet | 1 = a1, 2 = a2, 3 = b1, 4 = b2, 5 = c1, 6 = c2 | 6 |
| startsword | 1 = a1, 2 = a2, 3 = layers 1, 4 = layers 2 | 4 |
| flight | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 3 |
| modestamp | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 4 |
| partyjoin | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 1 |
| partyleave | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 1 |
| buy | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 2 |
| wear | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 2 |
| error | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 3 |
| curtainclose | 1 = a1, 2 = a2, 3 = b1, 4 = b2 | 1 |
| curtainopen | 1 = a1, 2 = a2, 3 = c1, 4 = c2 | 2 |

### Drafted again: open, land, message, invite

User 12-25, after listening: "창 열기, 메달 착지, 메시지, 파티 초대 다른 시안". Three new directions each (d, e, f), 2 takes, `prompt_influence` 0.5, 24 takes, 30 credits. They
are numbers 5 to 10 of the page, above the first four, which stay under "지난 시안". Two rode on the course reveal's picked tones (a heavy
mechanical clunk, a bright two-note); the rest are wood, a magnet, marimba, a door knock with a bell, a harp.

| label | seconds | prompt |
|---|---|---|
| open_d | 0.8 | Fast UI swoosh that ends in a hard punchy thud, a game menu panel slides in and slams into place, tight and heavy, modern game interface, dry, no voice |
| open_e | 0.8 | Sharp crisp snap at the very start opening into a short bright airy whoosh, sleek game menu window popping open, modern esports interface, dry, no chime, no voice |
| open_f | 0.8 | Heavy wooden panel slid open fast on a smooth rail, short woody rush ending in one solid knock, close-mic, punchy, dry, no squeak, no voice |
| land_d | 0.6 | Heavy mechanical clunk, big steel lever slamming into place, punchy single hit with a tight low thump, dry, no ring, no voice |
| land_e | 0.6 | Large wooden chess piece slammed down hard on a thick wooden board, loud crisp knock with a deep thump, single hit, close-mic, dry, no voice |
| land_f | 0.6 | Thick metal badge snapping onto a strong magnet, one sharp bright snap with a tight sub thump under it, satisfying, close-mic, dry, short, no voice |
| message_d | 0.6 | Bright short two-note glassy notification, second note higher, quick, clean and polished, premium game chat message, short tail, no voice |
| message_e | 0.6 | Two quick rising marimba notes, warm wooden mallet, bright and friendly, short chat message notification, close-mic, dry, no voice |
| message_f | 0.6 | Single rounded bubbly pop with a quick upward flick, chat message received, modern game interface, clear and tight, dry, no ring, no voice |
| invite_d | 1 | Bright rising two-note glassy chime over one tight low punch, party invite received, confident and inviting, premium esports game interface, short tail, no voice |
| invite_e | 1 | Two firm knocks on a big wooden door followed by one short warm bell note, royal invitation, clear and friendly, close-mic, short tail, no voice |
| invite_f | 1 | Three quick rising plucked harp notes ending on a bright metal sparkle, game party invitation, elegant and lively, short tail, no voice |

Hover again (user 12-25: "뭔가 버튼 위에 얹을 때 우리 게임 소리랑 잘 안어울리는 거 같아 다른 시안 줘"): `hover_d` ~ `hover_k`, 16 takes, 16 credits. Kept: h1 h2 i1 i2 j1 k2 f2 g2 as 5 ~ 12, leveled by
A-weighted loudness to the first four. Left out: d, g1 not needed, e near silent, k1 empty, f1 and j2 only a low thump. Picked: "둥근 나무 뚝으로" = 5 (h1); 6 (h2) is the other take of it.

Hover a third time (user 12-25: "너무 딱딱해 약간 물렁한 사운드 없어?"): `hover_l` ~ `hover_o`, 8 takes, 8 credits. Kept: m1 n1 n2 o1 o2 as 13 ~ 17 (l1, l2 near silent, m2 empty). None taken: hover stays 5, and hover 11 (f2, a flick of air) became the title's start click.
Game start (user 12-25: "게임 시작 소리도 넣자 게임시작 코드 보고 그에 맞는 소리 시안 3개 가져와"): `gamestart_a` ~ `gamestart_c`, 9 takes, 18 credits; on the page a2, b3, c1 as 1 ~ 3. For the title's 클릭해서 시작: the hit as the
button is let go, over before the silent curtain has closed (.3 + .6 s). Not used: the user took hover 11 for it (`MenuGameStart`, +11.6 dB).
