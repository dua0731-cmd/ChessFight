# 폰 러쉬 움직임 기록 (R1116, AI 학습용)

2026-12-15 팀원 dy의 요청 문서 "AI 학습용으로 게임에 추가할 기록과 기능"(for_log_teammate_1215.zip)을 게임에 넣은 것이다. 이 문서는 무엇이 언제 어디에 기록되고, 무엇은 기록하지 않는지를 적는다. **사용자 Unity · Steam 확인 전**이다([VALIDATION R1116](VALIDATION.md)).

관련: [PLAY_LOGS](PLAY_LOGS.md)(로그 공유, R1013 — 기록 파일도 이 길로 모인다), 봇 빌드의 기록 형식 `RigWork/ai-bot-test/human_ref/RECORD_FORMAT.md`(버전 1, 이 기록이 따르는 형식).

## 1. 무엇이 켜지나

| 항목 | 내용 |
|---|---|
| `[PRLOG]` (R1017) | 예전엔 재미 시험(`PawnRushFunTest`)에서만 켜짐 → **시험 빌드의 모든 폰 러쉬 경기**(`NetworkRuntime.TestRules`, 지금은 모든 빌드)에서 켜짐. 시작 줄에 `buildId=`(빌드 GUID) · `room=`(방의 몇 번째 경기, `SteamSession.RoomRound`) · `key=`(기록 파일의 경기 키)가 붙음. `-noPlayLog`는 그대로 끔 |
| 움직임 기록 (`PawnRushPlayRecord`) | 시험 빌드에서 켜짐. `-noPlayRecord`로 끔, `-playRecord`로 출시 빌드에서도 켬. 아무것도 보내지 않고 게임 판정을 바꾸지 않음(패킷 · 프로토콜 그대로) |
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
| `seat_info` | 출발 때 · 새 자리 | bot(자리 W1..B6), team, human, input(keyboard_mouse/bot), self, host, consent, pc(기물). **자기 자리에만**: pk(익명 키), party(파티 익명 키), games · rush_games(이 PC 전적의 판 수), first(첫 폰 러쉬), run_min(이번 실행 분), sens · invert · sprint(hold/toggle) · fov · cam_dist |
| `race_start` | 출발 신호 | oc(장애물 시계), utc |
| `rec_info` | 출발 · 자리 늘 때 | seats(열 순서), humans, cols, pr · held · fl · st 이름표, pc(기물 이름), cam 열, oc0 |
| `beat_name` | 그 비트가 처음 나올 때 | id, name("구간 이름 / 비트" 또는 "구간 사이 복도"), idx(구간 번호) |
| `rec` | 초당 20번 | oc, p(자리마다 20칸 또는 null), cam({자리: 카메라 행}, 방장 자기 자리) |
| `press` | 누른 순간 | bot, k(jump/shove/skill/ability/ability2/ability3/emote), st, gr(땅), dv(다이브 중), 원격이면 seq(입력 번호) · cms(클라이언트가 보낸 시각 ms) |
| `down` | 넘어진 순간 | bot, cause(게임의 원인 말 "다이빙 태클" · "회전 봉" · "캐릭터 충돌" · "충격·낙하" …), by(부딪친 폰의 자리), what(부딪친 물체 이름), diving(제 다이브 중이었나), pos, section, beat |
| `fall` | 떨어짐(킬 볼륨 · 물 · 낙하 거리) | bot, cause(kill/water/drop), section · beat(**마지막으로 서 있던** 비트), pos(그 자리), at(떨어진 자리), into(떨어진 곳의 비트) |
| `net` | 초당 1번, 원격 플레이어마다 | bot, age(최신 입력이 몇 초 전 것), stale(0.35초 넘어 방장이 빈 입력을 쓰는 중), rtt, delay, loss |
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
- **익명 키 pk** = Steam ID의 HMAC-SHA256(시험 빌드에 든 비밀값) 앞 12자리(`PlayRecordFiles.PlayerKey`). 같은 사람은 같은 키, 비밀값 없이 ID로 되돌릴 수 없음. **출시 빌드에 이 비밀값을 넣으면 안 된다** — 출시 전에는 서버에서 해시하거나 이 기록을 끈다(`TestRulesInEveryBuild`를 false로 돌리면 기록도 꺼짐).
- **설정 → 게임플레이 → 플레이 로그 → "움직임 · 입력 기록 허용"**(기본 켬, `cfrec`). 위에 안내문. 끄면: 이 PC는 pc 파일을 만들지 않고, 경기 방 멤버 데이터 `cfrec=0`을 걸어 방장의 host 파일에서 그 자리는 seat_info(consent false)만 남고 rec 행은 null, 누름 · 넘어짐 · 떨어짐 · 네트워크 줄도 없음. 멤버 데이터는 값이 바뀔 때만 건다. 끈 사람은 방장에게도 말한다(요청 문서).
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
| `Network/SteamPlayLogs.cs` | 공유 목록에 `PlayRecords/pr_*.jsonl.gz` |
| `Game/SettingsWindow.cs` + `Resources/Localization/Strings.txt` | 안내문 · "움직임 · 입력 기록 허용" 스위치(`RecordSwitch = "cfrec"`), 4개 언어 |

## 6. 아직 아닌 것 (요청 문서의 나머지)

- 초보 시험 세션(코드 아님), 학습 자체, 봇 빌드 쪽 `record_report.py`가 새 줄(`press` · `down` · `net` · `cam` · `seat_summary`)을 읽게 하는 일 — 모르는 줄은 건너뛰니 지금 형식으로도 읽힘.
- 클라이언트가 한 누름을 방장이 받은 시각과 클라이언트 시각 사이의 정확한 맞춤은 seq · cms로 나중에 함(시계 차이 보정 없음).
- `reel`(마우스 휠, 비숍 밧줄)은 네트워크로 안 가서 방장 기록엔 없음.
