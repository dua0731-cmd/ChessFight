# 움직임 기록 (폰 러쉬 R1116 · 소드 파이트 R1125, AI 학습용)

2026-12-15 팀원 dy의 요청 문서 "AI 학습용으로 게임에 추가할 기록과 기능"(for_log_teammate_1215.zip)을 게임에 넣은 것이다. 이 문서는 무엇이 언제 어디에 기록되고, 무엇은 기록하지 않는지를 적는다. **사용자 Unity · Steam 확인 전**이다([VALIDATION R1116](VALIDATION.md)).

**R1125(2026-12-20, 사용자 "소드 파이트도 기록 남게 만들어"):** 소드 파이트에도 같은 기록을 남긴다 — [§7](#7-소드-파이트-r1125-2026-12-20). 폴더 · 동의 스위치 · 경기 방 표시(`cfrec`) · 로그 공유 · 익명 키는 폰 러쉬와 같고 파일만 `sf_`로 따로다. **사용자 Unity · Steam 확인 전**([VALIDATION R1125](VALIDATION.md)).

관련: [PLAY_LOGS](PLAY_LOGS.md)(로그 공유, R1013 — 기록 파일도 이 길로 모인다), 봇 빌드의 기록 형식 `RigWork/ai-bot-test/human_ref/RECORD_FORMAT.md`(버전 1, 이 기록이 따르는 형식).

## 1. 무엇이 켜지나

| 항목 | 내용 |
|---|---|
| `[PRLOG]` (R1017) | 예전엔 재미 시험(`PawnRushFunTest`)에서만 켜짐 → **시험 빌드의 모든 폰 러쉬 경기**(`NetworkRuntime.TestRules`이고 `TestSwitch.Logs`, 지금은 모든 빌드)에서 켜짐. 시작 줄에 `buildId=`(빌드 GUID) · `room=`(방의 몇 번째 경기, `SteamSession.RoomRound`) · `key=`(기록 파일의 경기 키)가 붙음. `-noPlayLog`는 그대로 끔 |
| 움직임 기록 (`PawnRushPlayRecord`) | 시험 빌드(`TestSwitch.Logs`가 켜진 것)에서만 켜짐. `-noPlayRecord`로 끔(출시 빌드에서 켜던 `-playRecord`는 R1183에서 없앰). 아무것도 보내지 않고 게임 판정을 바꾸지 않음(패킷 · 프로토콜 그대로) |
| 구간 CSV (`SectionPlaytest`) | 열 넷 추가: `race_clock`(공유 장애물 시계로 출발 신호부터 초) · `build` · `match`(경기 키) · `seat`(이 PC의 자리) |

## 2. 파일 두 종류

`<게임 데이터 폴더>\PlayRecords\` (편집기는 `<프로젝트>\Logs\PlayRecords\`). 경기가 끝나고 3초 뒤(또는 게임을 끌 때) 닫고 `.jsonl.gz`로 압축한다. 꺼지거나 튕겨 남은 `.jsonl`은 다음 실행이 압축한다.

| 파일 | 누가 | 내용 |
|---|---|---|
| `pr_<세션>_<경기 키>_host.jsonl.gz` | 폰을 물리로 움직이는 PC — 온라인은 방장, 오프라인은 이 PC | 모든 자리의 움직임 · 입력 20 Hz, 누름 · 넘어짐 · 떨어짐 순간, 원격 플레이어별 네트워크 수치, 방장 자신의 카메라 |
| `pr_<세션>_<경기 키>_pc.jsonl.gz` | 클라이언트 PC | 자기 카메라 · 날 키 · 키가 막혔는지 · fps, 자기 익명 키 · 경험 · 설정 |

- **경기 키** = 방 해시(FNV-1a 8자리, `[PRLOG]`의 `match=`와 같은 값) + `-` + 방의 몇 번째 경기. 같은 경기의 모든 PC 파일이 같은 키를 갖는다. 오프라인은 `off<이번 실행의 몇 번째>`.
- 방장이 바뀌면 그 PC는 파일을 닫고 새 종류로 다시 연다(`_1`, `_2` 조각 번호).
- 로그 공유(R1013)가 최근 3일의 `pr_*.jsonl.gz`를 CSV처럼 같이 보낸다(받는 사람 폴더에 그대로 쌓임). 압축 중엔 `.gz.part` 이름이라 반쯤 된 파일은 안 나간다.

## 3. 줄 (JSON Lines, 모든 줄에 `ev`와 `t`)

`t` = 공유 장애물 시계(`ObstacleClock.Now`) − 판의 시작 시계(`PawnRushRound.StartClock`), 초 · 밀리초. 출발 신호가 0. 숫자는 문화권 상관없이 점(`1.5`).

| ev | 언제 | 필드 |
|---|---|---|
| `match_start` | 파일 첫 줄 | version 1, recorder "game", kind host/pc, seed, team_size, sections(구간 이름들), build(빌드 GUID), protocol, dev, editor, match(경기 키), room, role(host/client/offline), mode(fun/normal), start_clock, shared_start(방의 `go`), utc, physics_hz, solver, solver_vel, notice(동의 문구 버전), hz |
| `seat_info` | 출발 때 · 새 자리 | bot(자리 W1..B6), team, human, input(keyboard_mouse/bot), self, host, consent, pc(기물). **자기 자리에만**: pk(익명 키), party(파티 익명 키), games · rush_games(이 PC 전적의 판 수), first(첫 폰 러쉬), run_min(이번 실행 분), sens · invert · sprint(hold/toggle) · fov · cam_dist **(R1149)** 자기 자리는 판마다 처음부터 다시 정한다: 전에는 앞 판의 자리가 남아, 한 번 켜서 여러 판을 한 PC의 둘째 판부터 자리 이름이 틀릴 수 있었다(12-22 기록 넷에서 B1로 적힌 사람이 실제로는 W2 — 경기 로그의 `self=1` 줄이 맞다) |
| `race_start` | 출발 신호 | oc(장애물 시계), utc |
| `rec_info` | 출발 · 자리 늘 때 | seats(열 순서), humans, cols, pr · held · fl · st 이름표, pc(기물 이름), cam 열, oc0 |
| `beat_name` | 그 비트가 처음 나올 때 | id, name("구간 이름 / 비트" 또는 "구간 사이 복도"), idx(구간 번호) |
| `rec` | 초당 20번 | oc, p(자리마다 20칸 또는 null), cam({자리: 카메라 행}, 방장 자기 자리) |
| `press` | 누른 순간 | bot, k(jump/shove/skill/ability/ability2/ability3/emote), st, gr(땅), dv(다이브 중), 원격이면 seq(입력 번호) · cms(클라이언트가 보낸 시각 ms) |
| `down` | 넘어진 순간 | bot, cause(게임의 원인 말 "다이빙 태클" · "회전 봉" · "캐릭터 충돌" · "충격·낙하" …), by(부딪친 폰의 자리), what(부딪친 물체 이름), diving(제 다이브 중이었나), pos, section, beat |
| `fall` | 떨어짐(킬 볼륨 · 물 · 낙하 거리) | bot, cause(kill/water/drop), section · beat(**마지막으로 서 있던** 비트), pos(그 자리), at(떨어진 자리), into(떨어진 곳의 비트) |
| `net` | 초당 1번, 원격 플레이어마다 | bot, age(최신 입력이 몇 초 전 것), stale(0.35초 넘어 방장이 빈 입력을 쓰는 중), rtt, delay, loss |
| `send` | 초당 1번, 방장 파일 (R1134) | target(고른 초당 횟수), sent(보낸 스냅샷), to(받는 사람), bytes(그 1초에 보낸 바이트), held(60번 대상인데 지금 30번인지), fails(회선 시험 실패), trips(60 → 30으로 내려간 횟수), why(까닭) |
| `fx` | 스킬 효과 | kind, by, on, at |
| `cam` | pc 파일, 초당 20번 | oc, bot, cam 행, fps |
| `join` · `left` · `consent` · `host_change` | 그때 | bot / on / from · to |
| `match_end` | 승부가 남 | winner, reason |
| `seat_summary` | 승부 뒤 사람 자리마다 | downs, fails, presses(누름 7종 합) |
| `quit` · `left_scene` · `rebuilt` | 게임 끔 · 장면 떠남 · 판 다시 지음 | racing |

`rec`의 한 자리 20칸: `x y z vx vy vz yaw mx mz ay ap held pr st fl sta sec beat gs pc` (봇 빌드 RECORD_FORMAT.md와 같음).
- 위치 · 속도는 골반(Hips). yaw = 폰이 보는 방향, mx · mz = 입력 이동(월드), ay · ap = 조준(카메라 앞) 방향 · 기울기.
- held 비트 1 sprint · 2 grab · 4 shove_held · 8 interact · 16 skill_held · 32 support_held.
- pr = 그 50 ms 동안 누른 횟수 `[jump, shove, skill, ability, ability2, ability3, emote]`.
- st 0 Active · 1 Ragdoll · 2 GettingUp. fl 비트 1 땅 · 2 다이브 · 4 잡힘 · 8 잡는 중 · 16 달리기 · 32 지침 · 64 오르기 · 128 뜸 · 256 바깥으로 날아감 · 1024 되살아나는 중.
- sec · beat = 구간 번호 · beat_name id(없으면 −1). gs는 −1(정원 상태 없음).
- 카메라 행 `[cx, cy, cz, cyaw, cpitch, fov, kx, ky, blocked]`: kx · ky = 날 이동 키(카메라 기준 오른쪽 · 앞), blocked 1 = 채팅 · 메뉴 · 창이 뒤에 있음 · 자유 카메라라 키가 안 들어감.

## 4. 무엇을 기록하지 않나 · 끄기 (동의)

- **이름 · Steam ID · 표시 이름 · 채팅 · 음성은 쓰지 않는다.** 자리(W1..B6)와 자기/방장/봇 표시, 익명 키만.
- **익명 키 pk** = Steam ID의 HMAC-SHA256(시험 빌드에 든 비밀값) 앞 12자리(`PlayRecordFiles.PlayerKey`). 같은 사람은 같은 키, 비밀값 없이 ID로 되돌릴 수 없음. **출시 빌드에 이 비밀값을 넣으면 안 된다** — 출시 전에는 서버에서 해시하거나 이 기록을 끈다(`TestSwitch.Logs`나 `InEveryBuild`를 false로 돌리면 기록도 꺼짐).
- **Steam 심사 빌드에는 이 기록을 넣지 않는다. main 빌드에는 남긴다**(R1135, 12-22, 사용자 "main에는 남기고 스팀 심사 빌드는 넣지 않을 것임"). 스위치(`TestSwitch.Logs`)로 끌 수 있지만 비밀값은 빌드에 남는다. 빌드 정의로 코드를 빼는 방법을 [작업 계획 4-3](../Project/WORKPLAN_UI_BOTS_STEAM.md)에 제안했다.
- **설정 → 게임플레이 → 플레이 로그 → "움직임 · 입력 기록 허용"**(기본 켬, `cfrec`). 위에 안내문. 끄면: 이 PC는 pc 파일을 만들지 않고, 경기 방 멤버 데이터 `cfrec=0`을 걸어 방장의 host 파일에서 그 자리는 seat_info(consent false)만 남고 rec 행은 null, 누름 · 넘어짐 · 떨어짐 · 네트워크 줄도 없음. 멤버 데이터는 값이 바뀔 때만 건다. 끈 사람은 방장에게도 말한다(요청 문서).
- **R1125 고침(12-20):** 처음부터 스위치를 끈 손님 PC는 파일을 열지 않고 바로 돌아가느라 경기 방에 `cfrec=0`을 걸지 못했다 — 그러면 방장 파일에 그 자리가 그대로 남는다. 이제 파일과 상관없이 먼저 건다(폰 러쉬 · 소드 파이트 둘 다). R1116 표 7번은 판 도중에 끈 경우였던 것으로 보고, [VALIDATION R1125](VALIDATION.md) 6번에서 처음부터 끈 경우를 다시 본다.
- 원본 기록은 팀 밖으로 공개하지 않는다.

## 5. 코드

| 파일 | 할 일 |
|---|---|
| `Core/PlayRecordFiles.cs` | 경기 키 · 파일 이름 · 익명 키 · 숫자/문자 JSON (Unity 없음, NetworkCoreTests "R1116 play records") |
| `RagdollLab/RagdollPawn.Record.cs` | 폰 이벤트 셋: `InputGiven`(SetInput 첫 줄), `EmoteAsked`(PlayEmote, 이 PC가 움직이는 폰만), `KnockedDown`(원인 · 부딪친 폰 · 물체 · 다이브 중). 접촉 자리(`OnPartCollision`의 다이빙 태클 · 회전 봉 · 캐릭터 충돌/충격)가 `KnockCause`로 누가 · 무엇을 먼저 적어 둠 |
| `RagdollLabSteam/SteamPawnRushLink.Record.cs` | 기록기가 읽는 방장의 자리별 상태(봇 · 자기 · 되살아나는 중 · 입력 나이 · rtt · delay · loss · seq · 클라이언트 시각), 이 PC의 날 키 · 막힘 |
| `RagdollLabSteam/PawnRushPlayRecord.cs` | 기록기 본체(쓰기 · 5초마다 디스크 · 끝에 gzip · 동의 멤버 데이터) |
| `RagdollLabSteam/PawnRushPlayLog.cs` | `[PRLOG]` 모든 시험 경기에서 켜기, 시작 줄 buildId · room · key |
| `PawnRush/SectionPlaytest.cs` | CSV 열 넷(`RecordTags`) |
| `Network/SteamPlayLogs.cs` | 공유 목록에 `PlayRecords/pr_*.jsonl.gz`(R1125부터 `sf_*.jsonl.gz`도) |
| `RagdollLabSteam/SwordFightPlayRecord.cs` | R1125 소드 파이트 기록기(§7). 폴더 · gzip · 비밀값은 `PawnRushPlayRecord`의 것(`Folder` · `Zip` · `Secret`) |
| `RagdollLab/SwordFightPawn.Record.cs` · `SwordFightSkills/SwordFightSkills.Record.cs` · `SwordFightMatch.Record.cs` | R1125: 칼잡이가 받은 입력(`InputGiven`, `SetInput`의 권한 확인 뒤 첫 줄), 스킬 키(`KeyGiven`: F · E · 조준 취소 · Q, 손님 쪽 사본은 안 냄), 지금 경기(`Playing` · `Game` · `View`) |
| `RagdollLab/Net/LabNetLink.Record.cs` | R1125: 방장이 본 원격 플레이어의 입력 나이 · rtt · delay · loss · 입력 번호 · 보낸 시각(`RecordPeerOf`) |
| `RagdollLab/MatchBotBrains.cs` `SwordPlayOf` · `BotPlay/SwordHostBots.cs` `PlayOf` | R1125: 방장 봇의 수준 · 성격(`bot_info`) |
| `Game/SettingsWindow.cs` + `Resources/Localization/Strings.txt` | 안내문 · "움직임 · 입력 기록 허용" 스위치(`RecordSwitch = "cfrec"`), 4개 언어 |

## 6. 아직 아닌 것 (요청 문서의 나머지)

- 초보 시험 세션(코드 아님), 학습 자체, 봇 빌드 쪽 `record_report.py`가 새 줄(`press` · `down` · `net` · `cam` · `seat_summary`)을 읽게 하는 일 — 모르는 줄은 건너뛰니 지금 형식으로도 읽힘.
- 클라이언트가 한 누름을 방장이 받은 시각과 클라이언트 시각 사이의 정확한 맞춤은 seq · cms로 나중에 함(시계 차이 보정 없음).
- `reel`(마우스 휠, 비숍 밧줄)은 12-29(R1227)부터 방장에게 가지만 기록에는 아직 없음.

## 7. 소드 파이트 (R1125, 2026-12-20)

사용자 "소드 파이트도 기록 남게 만들어"(봇 학습 순환 R1124: 팀 시험 기록 → JY 분석 → 봇 고침 → main 맞춤). 폰 러쉬 기록과 같은 틀에 소드 파이트에 맞는 줄 · 열. **사용자 Unity · Steam 확인 전**([VALIDATION R1125](VALIDATION.md)).

- **켜짐 · 끄기 · 동의:** 폰 러쉬와 같다 — 시험 빌드의 모든 소드 파이트 경기(`NetworkRuntime.TestRules`이고 `TestSwitch.Logs`), `-noPlayRecord`로 끔, 같은 설정 스위치("움직임 · 입력 기록 허용")와 경기 방 표시 `cfrec`. 안내문이 이미 "시험 경기"를 말하니 문구 · 동의 문구 버전(1)은 그대로. 아무것도 보내지 않고 판정 · 프로토콜 그대로.
- **파일:** 같은 `PlayRecords` 폴더에 `sf_<세션>_<경기 키>_host|pc[_조각].jsonl.gz`(Core `PlayRecordFiles.SwordPrefix` — `pr_*`를 읽는 폰 러쉬 도구가 칼 싸움 파일을 만나지 않게). 경기 키 · 익명 키 `pk`는 폰 러쉬와 같다(같은 비밀값이라 한 사람은 두 게임에서 같은 키). 로그 공유가 `sf_*.jsonl.gz`도 같이 보낸다.
- **언제:** 경기가 고르기 단계를 벗어나면(3 · 2 · 1) 파일을 열고, 싸움이 시작되면(`Playing`) `fight_start` · 자리 줄 · `rec_info`를 쓰고 기록을 시작한다. 결과가 나오고 3초(실제 시간 — 끝의 느린 화면과 상관없이) 뒤 닫는다. 방장이 바뀌면 그 PC는 파일을 닫고 새 종류로 다시 연다(`_1`, …). 경기 키는 첫 파일을 열 때 정한다(온라인 연결 전이면 오프라인 키가 되지 않게).
- **시각:** `t` = 경기 시계(`SwordFightMatch.Clock`, 싸운 초 — 모든 PC가 같고, 싸움 밖에선 멈춰 있음). `rec` · `cam` 줄에는 `rt`(파일을 연 뒤 실제 초)도 있어 순서가 늘 맞다.
- **JY 봇 기록과 같은 이름:** 봇 빌드의 소드 파이트 기록(`SwordBotRunner`, `sw_*.jsonl`)의 줄 이름 · 수치 이름을 그대로 썼다 — `bot_info` · `phase` · `score` · `ult` · `fall` · `struck` · `match_end`(winner "white" · "black" · "draw"), 요약의 `cuts` · `charges` · `ults` · `guards` · `hits` · `struck` · `falls` · `play_s` · `down_s` · `edge_s` · `moved_m`(같은 셈법). 사람 판과 봇 판을 그대로 나란히 읽는다.

| ev | 파일 | 언제 | 필드 |
|---|---|---|---|
| `match_start` | 둘 다 | 첫 줄 | version 1(소드 파이트 형식 `SwordVersion`), recorder "game", game "sword", kind, seed, variant(Final …), features, team_size, target, duration, double_s, cell(칸 m), phase, build, protocol, dev, editor, match, room, role, custom(방 생성 방), utc, physics_hz, solver, solver_vel, notice, hz |
| `seat_info` | 둘 다 | 싸움 시작 · 새 자리 | bot(W1..B6), team, human, input, self, host, consent, pc(기물). 자기 자리에만 pk · party · games · sword_games · first · run_min · sens · invert · fov · cam_dist · classic |
| `bot_info` | host | 봇 두뇌가 수준 · 성격을 정했을 때 | bot, team, skill(novice · average · good), style(rusher · counter · kiter · opportunist · team · survivor · showoff) — 방 설정 창 '봇 성격'이나 `botplay_args.txt`로 고른 것도 여기 나온다 |
| `phase` | 둘 다 | 단계가 바뀔 때 | phase(Countdown · Playing · SuddenDeath · Result), clock, white, black |
| `fight_start` | 둘 다 | 싸움 시작 | clock, utc |
| `rec_info` | host | 싸움 시작 · 자리 늘 때 | seats, humans, cols, pr · held · fl · st · pc · sk · ed · us 이름표, cam 열 |
| `rec` | host | 초당 20번 | rt, p(자리마다 24칸 또는 null), cam({자리: 카메라 행}, 방장 자기 자리) |
| `press` | host | 누른 순간 | bot, k(jump · cut · skill · edge · cancel · ult), st, gr, alive, sk, ed, cd(그 키의 남은 재사용 대기), 원격이면 seq · cms |
| `hit` | host | 칼이 맞은 순간(맞는 소리 때) | bot(벤 쪽), on(맞은 쪽), at (chg는 모아 베기와 함께 2027-01-01에 없어짐) |
| `struck` | host | 칼이 기물을 쓰러뜨림(떨어짐 점수의 공) | by, victim, team_hit |
| `down` | host | 래그돌이 제 접촉으로 넘어짐 | bot, cause, by, what, pos |
| `fx` | host | 스킬 순간(시전 · 맞음 · 착지 · 궁극기 박자 …) | kind(`SfFxKind`), by, pc, on, at |
| `ult` | host | 궁극기가 시작됨 | bot, piece |
| `fall` | host | 판 밖으로 떨어짐(규칙의 떨어짐 기록) | bot, team, piece, at(마지막으로 살아 서 있던 곳), by(공을 받는 자리, 없으면 null), self_fall, cause(`SwordCause`: Sword · Skill · Edge · Charge · Ultimate · Board · Self …), by_piece |
| `score` | host | 점수가 바뀔 때 | white, black(두 배 시간엔 한 번에 2) |
| `board` | host | 스킬이 붙잡은 칸이 바뀔 때 | off(칸마다 한 비트, 16진) |
| `net` | host | 초당 1번, 원격 플레이어마다 | bot, age, stale(0.35초 넘어 방장이 그 칼잡이를 세움), rtt, delay, loss |
| `cam` | pc | 초당 20번 | rt, bot, cam 행, fps |
| `join` · `left` · `consent` · `host_change` | host(host_change는 둘 다) | 그때 | bot / on / from · to |
| `match_end` | 둘 다 | 결과 | reason(target · time · draw), winner, white, black, clock |
| `seat_summary` | host | 결과 뒤 **모든 자리**(사람 · 봇) | bot, team, human, skill · style(사람은 "person"), piece, cuts, ults, guards, hits, struck, falls, points(공을 받은 떨어짐), landed(맞은 칼), skills · edges(F · E 쓴 수), presses(6종 합), play_s, down_s, edge_s(가장자리 1 m 안), moved_m |
| `quit` · `left_scene` · `rebuilt` | 둘 다 | 게임 끔 · 장면 떠남 · 새 판 | fighting |

`rec`의 한 자리 24칸: `x y z vx vy vz yaw mx mz ay ap held pr st fl pc hurt ult chg sk ed us cd ecd`.
- 위치 · 속도는 골반(Hips). yaw = 기물이 보는 방향, mx · mz = 입력 이동(월드), ay · ap = 조준(카메라 앞) 방향 · 기울기.
- held 비트 1 달리기 · 2 좌클릭 누르고 있음 · 4 우클릭 누르고 있음 · 8 E 누르고 있음.
- pr = 그 50 ms 동안 누른 수 `[jump, cut, skill, edge, cancel, ult]` — cut = 좌클릭 베기, skill = F, edge = E, cancel = 조준 취소(우클릭), ult = Q.
- st 0 Active · 1 Ragdoll · 2 GettingUp. fl 비트 1 땅 · 2 살아 있음 · 4 베는 중 · 8 (빈 자리, 늘 0: 없어진 모아 베기) · 16 되살아난 보호 · 32 달리기 · 64 지침 · 128 궁극기 중 · 256 묶임 · 512 느려짐 · 1024 붙잡힘.
- pc = 기물(`PieceKind`), hurt = 상처 게이지, ult = 궁극기 게이지, chg = 늘 0(없어진 모아 베기의 자리), sk · ed · us = F · E · 궁극기 단계(`SfStage` · `SfEdge` · `SfUlt`, 스킬 없으면 −1), cd · ecd = F · E 남은 재사용 대기(초).
- 카메라 행 `[cx, cy, cz, cyaw, cpitch, fov, kx, ky, blocked]`: kx · ky = 날 이동 키, blocked 1 = 메뉴 · 채팅 · 창이 뒤에 있음 · 마우스가 풀려 키가 안 들어감.

**기록하지 않는 것:** 이름 · Steam ID · 채팅 · 음성(폰 러쉬와 같음). 고르기 단계(로비 경기는 입장 화면에서 고름). 손님 PC 파일엔 누름이 없다(방장 파일에 있음). 비숍 · 나이트의 조준점(손님 카메라가 가리키는 곳), 유령이 지우는 칸(시드와 시계로 모든 PC가 같게 지움 — 다시 만들 수 있음).
