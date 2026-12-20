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
| plate_hit | `RkPlateHit` | 3 | 0.18 | 1.0 | B5: a pawn the rolling plates knock down (course hit 80, since 12-20 90, every PC) | Small wooden toy figure knocked over by rolling heavy ceramic plates, a hard porcelain thump then a light wooden tumble |
| wet_plate_in | `RkWetPlateIn` | 2 | 0.44 | 1.0 | B6: 0 of the other gap's half (3.0 · 6.0 of the gap's own) | Wet ceramic plates sliding down into a wooden rack slot and seating, one wet clack with a small water splash |
| wet_plate_push | `RkWetPlatePush` | 1 | 0.29 | 1.0 | B7: a pawn the wet plates push back (course hit 81, since 12-20 91, every PC) | Small wooden toy figure shoved back by a stack of wet plates, a short wet slap and a light wooden scuff |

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
| brush_hit | `RkBrushHit` | 4 | 0.38 | 0.898 | B15: a pawn a brush knocks down (course hit 82, since 12-20 92, every PC; pushed only: x0.45) | Small wooden toy figure swatted over by a big wet scrubbing brush: a wet bristle slap then a light wooden tumble |
| barrel_land | `RkBarrelLand0 - 2` | 4, 2, 3 | 0.3 - 0.4 | 1.0 | C4: a landing inside a drum (CourseSurfaceSound.land) | A small wooden figure jumping down and landing on the curved wet wooden floor inside a huge hollow barrel lying on its side: one hollow wooden boom with a wet slap |
| barrel_walk | `RkBarrelStep0 - 5` | steps cut from takes 1, 2, 4 | 0.11 - 0.22 | 0.5 (code) | C-1: a step inside a drum, walking or running (CourseSurfaceSound.step), each at -20 dB (50 ms) | Footsteps of a small light figure walking inside a huge hollow wet wooden barrel: about eight separate steps, each a soft hollow wooden thump that booms a little in the barrel, with a faint wet splat (4 s, influence 0.5) |

②→③ 펌프 손잡이 (12-20, 사용자 "확인 다음 사운드"). 같은 플로 · 모델, 프롬프트마다 4테이크, prompt influence 0.4, 길이는
장치 구간대로(`duration_seconds`: 오름 2초 · 물줄기 2.6초 · 내림 1초 · 한 번 소리 1초 · 고리 0.6초). 나는 때: 손잡이 4.4초
(`PumpRaise`: 오름 0 ~ 2.0, 위 2.0 ~ 2.6, 내림 2.6 ~ 3.6, 아래 3.6 ~ 4.4). **아직 아무도 안 들음, 숫자로 고름.** 다만 pump_spout은
`picks.json`으로 3번 — 숫자로 고른 4번은 끝에서 가장 세게 쏟아지고, 3번은 처음 세고 졸졸 줄어 목록과 맞음. A5 pump_low는 사용자가
귀로 고를 것. 코스 맞음 종류: 주방의 80 ~ 82가 시계탑과 겹쳐 90부터로 옮김 — 90 접시 구름, 91 젖은 접시 밀림, 92 솔, 93 펌프 던짐,
94 고리. (아래 표의 프롬프트 칸은 ElevenLabs에 보낸 그대로 영어.)

| 종류 | 파일 | 고른 테이크 | 게임 길이(초) | 코드 음량 | 나는 때 | 프롬프트 |
|---|---|---|---|---|---|---|
| pump_low | `RkPumpLow` | 3 | 0.55 | 1.0 | A5: 3.6초(손잡이가 바닥 멈춤에 닿음, 신호음 — 이제 고리를 잡을 수 있음), 손잡이 가운데 | A giant heavy iron water pump handle swinging down and hitting its bottom stop: one solid metal clunk at once, then a short gurgle of water sinking down in the iron pipe |
| pump_up | `RkPumpUp` | 3 | 1.83 | 1.0 | B16: 0초(끌어 올림), 펌프 축 | A giant old iron hand pump handle hauled up slowly and steadily: one long rising iron creak, a thick rope winding onto a wooden drum with soft creaks, water rising and glugging inside the pump body |
| pump_spout | `RkPumpSpout` | 3 (picks.json) | 2.56 | 0.642 | B17: 0초(손잡이가 오르는 동안 꼭지에서 쏟아지고 위에서 졸졸 — 효과 `Pump`의 물줄기 세기와 같게), 꼭지 | Water gushing from an iron pump spout into a long stone sink: starts at once, swells to a strong splashing pour, then trails off to a thin trickle at the end |
| pump_top | `RkPumpTop` | 3 | 0.21 | 1.0 | B18: 2.0초(위 멈춤 "깡"), 손잡이 가운데 | A giant heavy iron pump handle slamming into its top stop: one loud hard metallic clang at once with a short ring |
| pump_throw | `RkPumpThrow` | 1 | 0.31 | 1.0 | B19: 위에서 고리에서 던져진 폰(`PumpHandle.Threw`, 코스 맞음 93, 모든 PC) | A small wooden toy figure flung off a swinging iron handle through the air: one quick airy whoosh |
| pump_down | `RkPumpDown` | 1 | 0.84 | 0.768 | B20: 2.6초(다시 내려옴), 펌프 축 | An iron pump handle swinging back down quickly: a short light iron creak and a rope running out over a wooden drum, lighter than lifting |
| ring_strap | `RkRingStrap` | 3 | 0.27 | 0.645 | B21: 고리를 잡은 폰(`PumpHandle.Gripped`, 코스 맞음 94, 모든 PC; 공용 잡기 소리 위에) | A heavy iron ring hanging on leather straps grabbed and swinging: one metal clank and a short leather creak |

③ 송송 써는 칼과 작업대 도마 착지 C2 (12-20, 사용자 "확인 다음 사운드"). 같은 플로 · 모델, 프롬프트마다 4테이크(썰기 `chop`은
프롬프트 둘 × 4 = 8테이크, 1 ~ 4가 첫 프롬프트), prompt influence 0.4(썰기 0.45), 길이 0.5 ~ 1초. 나는 때: 칼잡이마다 `ChopAt`부터
3.6초(`Knife`: 썰기 0 · 0.45 · 0.9 · 1.35초 시작, 날이 0.06초에 닿음, 1.8초부터 멈춤). **아직 아무도 안 들음, 숫자로 고름.** A6
knife_ring은 사용자가 귀로 고를 것. 썰기는 숫자로 좋은 넷을 `RkChop0 ~ 3`으로 두고 한 칼잡이의 네 번에 돌려 씀(칼잡이마다 시작을
하나씩 밀어서). 칼 넷이 겹치니 귀에 가까운 칼 둘만 제 크기, 나머지는 −6 dB. 코스 맞음: 95 스침, 96 끼임, 97 털어 냄.

| 종류 | 파일 | 고른 테이크 | 게임 길이(초) | 코드 음량 | 나는 때 | 프롬프트 |
|---|---|---|---|---|---|---|
| knife_ring | `RkKnifeRing` | 3 | 0.70 | 1.0 | A6: 멈춤의 0.6(2.88초, 칼날 반짝임과 같은 때) — 2.6 m에 든 칼이 처음 자리로 내려옴, 칼날 | A huge steel cleaver lowered slowly through the air: one thin rising metallic shing of the long blade, ringing softly, starting at once |
| chop | `RkChop0 ~ 3` | 1, 2, 5, 8 | 0.1 ~ 0.3 | 1.0 · 1.0 · 1.0 · 0.903 | B22: 0.06 · 0.51 · 0.96 · 1.41초, 칼날 | 1 ~ 4: One single chop: a huge cleaver cutting through a thick leek onto an end-grain wooden chopping block, a deep solid wooden thock with a crisp vegetable crunch, at once · 5 ~ 8: A single heavy cleaver chop through a fat green onion onto a thick wooden butcher block: one hard wooden thunk and a crunchy snap, at once |
| knife_lift | `RkKnifeLift` | 3 | 0.56 | 0.328 | B23: 1.8초(멈춤 시작, 칼을 듦), 칼날 | A huge cleaver lifted high quickly through the air: one low soft whoosh |
| leek_sweep | `RkLeekSweep` | 1 | 0.70 | 0.37 | B24: 1.9초(썬 대파를 그릇에 쓸어 담음), 그 칼 앞의 대파 그릇 | The flat of a big cleaver sweeping chopped leek rings across a wooden board into a wooden bowl: one scraping swish, then the pieces pattering into the bowl |
| knife_graze | `RkKnifeGraze` | 2 | 0.53 | 1.0 | B25: 칼날에 스쳐 넘어진 폰(`ChopperKnife.Struck` 0, 코스 맞음 95, 모든 PC) | A small wooden toy figure clipped by a falling steel cleaver and knocked over: a metallic tink then a hollow wooden knock and a light tumble, at once |
| knife_wedge | `RkKnifeWedge` | 4 | 0.35 | 1.0 | B26: 칼에 낀 폰(`Struck` 1, 코스 맞음 96, 모든 PC) | A heavy cleaver biting deep into a block of wood and sticking fast: one heavy wooden chunk with a short dull metal shudder, at once |
| knife_shake | `RkKnifeShake` | 1 | 0.24 | 0.53 | B27: 멈춤 꼭대기에서 털어 낸 폰(`Struck` 2, 코스 맞음 97, 모든 PC) | A small wooden figure flicked off a raised cleaver: one quick whoosh and a light wooden release tok |
| board_land | `RkBoardLand0 ~ 2` | 1, 3, 2 | 0.1 ~ 0.3 | 1.0 | C2: 작업대 도마 줄에 착지(`CourseSurfaceSound.land`, 걷기는 `WoodFloor`) — 나르는 도마는 ③→④에서 | A small wooden figure jumping down and landing on a thick end-grain oak chopping board: one solid wooden thock, at once |

③→④ 도마째 솥으로 (12-20, 사용자 "확인 다음 사운드"). 같은 플로 · 모델, 4테이크씩, prompt influence 0.4, 길이 0.6 ~ 3.2초.
나는 때: 도마마다 `BoardAt`(0 · 5.6초)부터 11.2초(`Board`: 작업대 0 ~ 2.0 → 들기 → 나르기 3.0 ~ 6.2 → 화구 띠 위 → 올리기 7.2 →
기울이기 8.0 → 돌아오기). **아직 아무도 안 들음, 숫자로 고름.** A7 board_grip은 사용자가 귀로 고를 것. 나르는 삐걱(B29)은 도마마다
제 소리통이 도마를 따라감. 국솥 빠짐(B33)은 모든 PC가 보는 낙하(`KillVolume.Entered`, 이름 `RK stock pot`)라 보내지 않음.
나르는 도마 `RK board` 윗면도 나무 발소리 + 도마 착지(C2 `RkBoardLand0 ~ 2`).

| 종류 | 파일 | 고른 테이크 | 게임 길이(초) | 코드 음량 | 나는 때 | 프롬프트 |
|---|---|---|---|---|---|---|
| board_grip | `RkBoardGrip` | 4 | 0.61 | 1.0 | A7: 1.4초(칼잡이 손이 붉어짐, 0.6초 뒤 듦), 그 도마 | A huge thick oak chopping board gripped by its end and strained: one deep wood creak and a big knife set down on it with a tap, at once |
| board_lift | `RkBoardLift` | 2 | 0.95 | 1.0 | B28: 2.0초(듦), 그 도마 | A huge oak chopping board heaped with chopped leeks lifted off a wooden table: deep wood creak, the vegetables shifting, a knife rattling on it |
| board_carry | `RkBoardCarry` | 3 | 3.01 | 0.149 | B29: 3.0 ~ 6.2초(도랑 위로 나름), 도마를 따라감 | Riding on a big wooden board carried slowly over a pit of glowing embers: steady slow wood creaking and a soft rising rush of hot air from below |
| board_rise | `RkBoardRise` | 2 | 0.41 | 1.0 | B30: 7.2초(국솥 테로 올림), 그 도마 | A heavy wooden board lifted higher and starting to tilt: one long strained wooden creak and groan |
| board_tip | `RkBoardTip` | 2 | 1.00 | 1.0 | B31: 8.0초(칼로 쓸어 넣으며 기울임), 국솥 테 | Chopped leeks slid off a tilted wooden board with the flat of a big knife: one long sliding rustle and a blade scraping the wood |
| soup_splash | `RkSoupSplash` | 3 | 0.35 | 1.0 | B32: 8.0초(국솥에 쏟아짐), 국솥 국물 | A heap of chopped vegetables dumped into a giant pot of simmering soup: one heavy broth splash and a burst of hissing steam, at once |
| pot_fall | `RkPotFall` | 1 | 0.29 | 1.0 | B33: 폰이 국솥 상자(`RK stock pot n (1.5 s)`)에 든 순간, 그 폰 | A small wooden figure falling into a deep giant pot of hot soup: one deep plop and a short steam hiss, at once |
| ash_fall | `RkAshPitFall` | 1 | 0.49 | 1.0 | B44 (12-20): 폰이 아궁이 도랑 상자(`RK ash pit (1.5 s)`)에 든 순간, 그 폰 · 3 ~ 24 m | A small wooden figure falling into a trench of glowing embers and soft ash: one soft dusty thump into deep ash, a sharp hiss of hot coals, a few sparks crackling, at once (1 s, influence 0.5) |
| burner_fall | `RkBurnerFall` | 3 | 0.80 | 1.0 | B45 (12-20): 띠 뒤 화구 상자(`RK burners behind the strip (1.5 s)`)에 든 순간, 그 폰 · 3 ~ 20 m | A small wooden figure tumbling onto a row of gas-like burner flames over a hot iron plate: one quick whoosh of flame flaring up and a short sizzle on hot iron, at once (1 s, influence 0.5) |
| smoke_fall | `RkSmokeFall` | 3 | 0.72 | 0.822 | B46 (12-20): 화덕 연기 상자 · 통구이 칸 앞 받는 상자(둘 다 2초)에 든 순간, 그 폰 · 3 ~ 22 m | A small figure dropping into thick hot smoke above a big hearth fire: one muffled soft whoomph of smoke swallowing it, the fire's roar swelling close for a moment, at once (1 s, influence 0.5) |
| board_set_down | `RkBoardSetDown` | 1 | 0.30 | 0.934 | B34: 11.2초(= 0, 받침에 내려놓음), 작업대 끝 | A huge thick wooden board set down on a wooden table: one solid dull thud, at once |

④ 팬 뒤집기와 화구 앞 쇠판 C1 (12-20, 사용자 "확인 다음 사운드"). 같은 플로 · 모델, 4테이크씩, prompt influence 0.4(불 커짐 0.45,
쇠 발소리 0.5), 길이 0.5 ~ 4초. 나는 때: 팬마다 제 차례(`TossOrder`: 팬 1 0 · 팬 3 1.6 · 팬 2 3.2초)부터 4.8초(`Pan`: 예고 0 ~ 0.5,
뒤집기 0.5 ~ 1.2, 가만히 1.2 ~ 4.8). **아직 아무도 안 들음, 숫자로 고름.** A8 pan_build는 사용자가 귀로 고를 것. 쇠 발소리는
`iron_walk` 테이크에서 걸음을 잘라(통 발소리와 같은 `cut_steps`) `RkIronStep0 ~ 5`. 코스 맞음 98 = 팬에 던져짐.

| 종류 | 파일 | 고른 테이크 | 게임 길이(초) | 코드 음량 | 나는 때 | 프롬프트 |
|---|---|---|---|---|---|---|
| pan_build | `RkPanBuild` | 3 | 1.70 | 1.0 | A8: 3.6초(불이 커지기 시작) ~ 다음 0.5초(뒤집힘)에서 가장 셈, 그 팬 | Oil in a huge iron frying pan heating up fast on a fire: sizzling growing louder and louder with popping spits, the heavy pan rattling on its burner faster, ending at its peak (2 s, influence 0.45) |
| pan_flick | `RkPanFlick` | 1 | 0.82 | 1.0 | B35: 0.5초(뒤집힘), 그 팬 | A giant iron frying pan jerked up and flipped: one heavy iron clunk, a big splash of sizzling oil and a gust of steam, at once |
| pan_land | `RkPanLand` | 4 | 0.48 | 1.0 | B36: 1.2초(도로 내려앉음), 그 팬 | A giant iron frying pan set back down on an iron stove: one short metallic clank, at once |
| pan_toss | `RkPanToss` | 3 | 0.66 | 1.0 | B37: 팬에 던져진 폰(`FlipPan.Flung`, 새 이벤트, 코스 맞음 98, 모든 PC) | A small wooden figure tossed high out of a hot oily pan: a sharp oil sizzle and an upward whoosh, at once |
| pan_simmer | `RkPanSimmer` (반복) | 2 | 4.00 | 1.0 | B38: 1.2 ~ 3.6초 가만히 있는 동안(0.3초에 걸쳐 커지고 작아짐), 팬마다 하나 | Oil gently sizzling in a large iron pan on a low fire, steady soft crackle, even and continuous (loop) |
| saucier_pan | `RkSaucierPan` | 2 | 0.50 | 0.563 | B39: 1.6초 고리의 0.62초, 소스 담당 | A small frying pan sizzling, food flipped up and caught again: a light sizzle, a quick toss and a soft tap as it lands back in the pan |
| iron_walk | `RkIronStep0 ~ 5` | 4, 2, 4, 1, 2, 2에서 자름 | 0.18 ~ 0.22 | 0.5(코드) | C-1: 화구 앞 띠 · 팬 걸음(`CourseSurfaceSound.step`), 각각 −20 dB(50 ms) | Footsteps of a small light wooden figure walking on a thick riveted iron plate: about eight separate steps, each a dull metallic tonk (4 s, influence 0.5) |
| iron_land | `RkIronLand0 ~ 2` | 1, 4, 3 | 0.1 ~ 0.4 | 1.0 | C1: 화구 앞 띠 · 팬에 착지(도마에서 1.3 m 뛰어내림, 팬에서 튀어 떨어짐) | A small wooden figure landing on a thick iron plate: one heavy metallic tonk with a short ring, at once |

⑤ 헐거운 통구이와 고기 등 C3 (12-20, 사용자 "확인 다음 사운드"). 같은 플로 · 모델, 4테이크씩, prompt influence 0.6(불 솟음 0.55,
고기 발소리 0.5), 길이 0.6 ~ 4초. **신호음 없음** — 누가 한가운데를 밟기 전까지 한 칸의 두 고기는 소리가 똑같다(정답이 새지 않게).
나는 때는 시계가 아니라 통구이 상태(`LooseRoasts.Turns` · `Crossed`, 모든 PC가 같은 값): 돈 횟수가 는 순간, 좋은 고기가 처음 건너진
순간. 판이 처음 보일 때는 내지 않는다(그때의 값을 그대로 받아 둠). **아직 아무도 안 들음, 숫자로 고름.** 고기 발소리는
`roast_walk` 테이크에서 걸음을 잘라 `RkRoastStep0 ~ 5`. 코스 맞음 99 = 통구이에서 던져짐.

| 종류 | 파일 | 고른 테이크 | 게임 길이(초) | 코드 음량 | 나는 때 | 프롬프트 |
|---|---|---|---|---|---|---|
| roast_swing | `RkRoastSwing` | 2 | 0.78 | 1.0(목표 −18 dB보다 약 5 dB 작음) | B40: 고기의 `Turns`가 는 순간(첫 반 바퀴 · 뒤의 한 바퀴 같은 소리), 그 고기 꼬치 · 4 ~ 40 m | A huge roast on an iron spit suddenly swinging over: an iron spit squealing in its fork, a heavy meaty whump as it turns, a burnt string snapping, at once (1 s) |
| roast_throw | `RkRoastThrow` | 1 | 0.18 | 0.552 | B41: 돈 고기 위에서 던져진 폰마다(`LooseRoasts.Flung`, 새 이벤트, 코스 맞음 99, 방장 판정 → 모든 PC) · 3 ~ 24 m | A small wooden figure flung off a turning roast, one quick sideways whoosh, at once (0.6 s) |
| fire_flare | `RkFireFlare` | 4 | 1.40 | 0.613 | B42: B40과 같은 순간, 그 칸 밑 화덕 불(높이 2 m, 효과 `Flare` 1.4초) · 4 ~ 40 m | Fat pouring into a big open hearth fire: the flames flaring up with a roaring whoosh, loud sizzling and crackling sparks, then settling, at once (1.6 s, influence 0.55) |
| roast_baste | `RkRoastBaste` | 4 | 0.78 | 0.584 | B43: 좋은 고기의 `Crossed`가 처음 켜진 순간, 그 고기 서쪽 끝 · 3 ~ 18 m | Hot fat glazing over the crisp skin of a big roast, one short bright sizzle, at once (0.8 s) |
| roast_walk | (안 씀) | — | — | — | 12-20 사용자 "고기 밟았을 떄 풀 소리가 나": 4 kHz 위가 48 ~ 63 %(쉭쉭 = 풀). 다시 뽑은 roast_slap(같은 표 아래)도 몸통 대역이 비어 안 씀, 걸음은 roast_land 머리에서 자름 | Footsteps of a small light wooden figure walking on the crisp greasy skin of a huge roast: about eight separate steps, each a soft crackly squelch (4 s, influence 0.5) |
| roast_land | `RkRoastLand0 ~ 2` | 4, 3, 2 | 0.1 ~ 0.3 | 0.66(코드) | C3: 두 고기 등에 착지(맨틀 토막에서 0.3 m 올라섬). 12-20: 테이크 1 ~ 4의 첫 0.16초 = 고기 걸음 `RkRoastStep0 ~ 3`(`cut_heads`, 80 ~ 300 Hz 56 ~ 92 %, 각각 −20 dB(50 ms), 코드 0.5) | A small wooden figure landing on a huge greasy roast: one soft meaty thump with a squelch, at once (0.6 s) |
| roast_slap | (안 씀) | — | — | — | 12-20 고기 걸음 다시 뽑음: 몸통(80 ~ 1500 Hz)이 거의 없고 나머지는 들리지 않는 낮은 울림(80 Hz 아래 75 ~ 89 %)이라 안 씀 | Footsteps of a small light wooden figure walking along the top of a huge cooked roast of meat: about eight separate steps, each a soft dull wet slap on thick meat with a faint greasy squish. No crunch, no rustle, no leaves, no grass (4 s, influence 0.65) |
| copper_walk | `RkCopperStep0 ~ 5` | 3, 4, 3, 3, 2, 2 | 0.22 | 0.5(코드) | C-1 (12-20): 냄비 계단 `RK pot stair step 1 ~ 8` 걸음, 각각 −20 dB(50 ms). 4 kHz 위 2 ~ 22 %(풀처럼 안 들림) | Footsteps of a small light wooden figure walking across a stack of upturned big copper cooking pots: about eight separate steps, each a hollow resonant metal bong with a short ringing tail, no music, no bells (4 s, influence 0.55) |
| copper_land | `RkCopperLand0 ~ 2` | 4, 2, 1 | 0.59 ~ 0.67 | 0.63(코드) | C-2 (12-20): 냄비 계단에 착지 | A small wooden figure landing on the bottom of a big upturned copper pot: one hollow deep metal bong with a short warm ring, at once (1 s, influence 0.5) |
| pipe_climb | `RkClimbPipe` | 3 | 1.0 | 1.0 | C5 (12-20): 물관 `RK riser pipe (held)`을 오를 때 반복(공용 벽타기 소리 대신, `CourseSurfaceSound.climb`) | Small hands climbing up a thick old iron water pipe on a wall: steady hollow metallic taps as it is gripped hand over hand, a faint gurgle of water inside the pipe, even rhythm, close, no music, no voice (3 s 반복, influence 0.45) |
| kitchen_tone | `RkKitchenTone` | 2 | 0.249 | 0.249 | D1 (12-20): 주방 전체 2D 반복 15초 | Room tone of a huge old castle kitchen under a brick vaulted ceiling: a wide soft reverberant hush, distant faint clatter of copper pots and ladles now and then, the low breathing of a wood fire far away, steady, no voices, no music (15 s 반복, influence 0.4) |
| hearth_roar | `RkHearthRoar` | 4 | 1.0 | 1.0 | D2: 큰 화덕 선(x −12 ~ 30) 위 가장 가까운 점, 4 ~ 40 m | A huge long open hearth fire of big logs burning steadily: a low deep rumbling roar of flames, air being drawn up a wide stone chimney, soft crackle, steady, no music (8 s 반복, influence 0.45) |
| hearth_pop | `RkHearthPop0 ~ 3` | 2, 1, 3, 4 | 0.55 ~ 1.0 | 같음 | D3: 효과가 불똥 한 줌을 튀기는 순간 그 자리(`RoyalKitchenFx.HearthPopped`), 3 ~ 30 m | A single burning log in a big fire popping once: one sharp crisp wood crack and a little burst of sparks, at once (0.5 s, influence 0.5) |
| fat_drip | `RkFatDrip` | 4 | 0.467 | 0.467 | D4: 꼬치걸이 다섯 칸 밑, 칸마다 같게, 3 ~ 20 m | Fat dripping from roasting meat onto glowing coals below: irregular soft sizzling hisses, drop after drop, a quiet steady fire underneath, no music (6 s 반복, influence 0.45) |
| ash_loop | `RkAshPitLoop` | 2 | 1.0 | 1.0 | D5: 아궁이 도랑 선(z 56 ~ 96), 3 ~ 25 m | A long trench of glowing embers and ash under a kitchen range: a low soft breathing of hot coals, small sparks crackling and ticking now and then, steady, no music (8 s 반복, influence 0.45) |
| stock_pot | `RkStockPot` | 1 | 0.395 | 0.395 | D6: 국솥 둘, 3 ~ 25 m | A giant iron stock pot of thick soup simmering slowly on a fire: big lazy bubbles plopping and bursting, soft steam hiss, steady, close, no music (6 s 반복, influence 0.45) |
| sink_water | `RkSinkWater` | 4 | 0.668 | 0.668 | D7: 서쪽 돌 개수대 선(z 20 ~ 61), 2 ~ 12 m | A big old stone kitchen sink full of water: gentle lapping water, slow drips falling from a brass tap into the basin, quiet and steady, no music (8 s 반복, influence 0.45) |
| washer | `RkWasher` (안 씀, 12-20 둘로 나눔) | 2 | 0.354 | 0.354 | D8: 설거지 담당(−23, 15), 시계의 4초 고리 처음마다, 3 ~ 18 m | A cook washing a plate in a wooden tub: first a brush scrubbing a wet ceramic plate in circles, squeaky, for about one and a half seconds, then a short pause, then the plate dipped and rinsed in the tub with a splash and slosh, then quiet (4 s, influence 0.5) |
| washer_scrub | `RkWasherScrub` | 4 | 0.5 | 0.5 | D8 (12-20): 솔이 접시에 닿는 3.6초 ~ 다음 고리 1.65초 | A stiff brush scrubbing a wet ceramic plate in quick small circles: steady squeaky wet scrubbing for two seconds, close, no water splash, no voice, no music (2 s, influence 0.55) |
| washer_rinse | `RkWasherRinse` | 4 | 0.282 | 0.282 | D8 (12-20): 통에 담그는 2.35초 | A ceramic plate dipped into a wooden tub of water and swished: one soft splash as it goes in, a short slosh of water, then the plate lifted out dripping, close, no voice, no music (1.3 s, influence 0.55) |
| keeper_rake | `RkKeeperRake` | 2 | 1.0 | 1.0 | D9: 화덕지기(20, 97), 시계의 4.8초 고리 처음마다, 3 ~ 20 m | A fire keeper working a big hearth with an iron poker: the poker slides into glowing embers with a soft scrape, scrapes twice through the coals with a crunchy crackle, flips the embers with a burst of sparks, then is drawn out, then quiet (4.8 s, influence 0.5) |
| range_heat | `RkRangeHeat` | 3 | 0.249 | 0.249 | D10: 띠 뒤 화구 선(z 56 ~ 90), 2 ~ 14 m | A hot cast iron kitchen range: the iron plate ticking and pinging softly as it expands in the heat, a low steady hum of burner flames under it, no music (6 s 반복, influence 0.45) |
| serving_lift | `RkServingLift` | 2 | 0.249 | 0.249 | D11: 배식 승강기(−35.5, 109), 20 ~ 40초마다, 3 ~ 18 m | An old wooden dumbwaiter going up: a rope running over a creaking pulley for a moment, then far above a small bright service bell rings once, ding (2 s, influence 0.5) |
| banquet_above | `RkBanquetAbove` | 4 | 0.125 | 0.125 | D12: 2D, z 85 아래 없음 ~ z 98 위 다(화덕 · 배식대 쪽) | A grand banquet hall heard muffled through a thick stone ceiling from the kitchen below: faint thuds of footsteps, soft distant clinks of plates and goblets, very muffled and low, steady, no music, no voices (15 s 반복, influence 0.4) |

Run: `uv run --no-project --python <a uv Python 3.12> --with miniaudio --with numpy python -I bake.py <this folder> <project root>`
(on this PC uv's `--python 3.12` link is broken: give `C:/Users/Makebot2/AppData/Roaming/uv/python/cpython-3.12.16-windows-x86_64-none/python.exe`).
Download: `creative_get_flow_run_status` with the run's session ids gives each take's `download_url` (curl it to `raw/`).
