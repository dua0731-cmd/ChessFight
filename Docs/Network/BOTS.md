# AI 봇

사용자 요구(R2): 12명 테스트 인원을 구하기 어려우니 파티에 AI 봇을 넣게 해 달라. 구현 `3abe230`. 공개 매치 규칙(M6)은 `01dd655`.

**R1124(2026-12-20) 바뀜: 시험 규칙인 방에서는 봇이 움직인다**(사용자 "규칙 기반 봇으로 연결 해", [DECISIONS K23](../Project/DECISIONS.md), 아래 §7). 그 앞의 결정은 이랬다 — **R506(2026-11-08) 결정: 봇은 실제로 움직이게 하지 않는다**(승규 님, [DECISIONS K14](../Project/DECISIONS.md)). 실제 경기에서 폰 러쉬 봇은 출발점에 서 있고, 소드 파이트 봇은 서 있는 더미다. 아래 `BotDirector` → `BotBrain`(지점 걷기 · 가끔 뛰기)은 옛 캡슐 이동 시험(채널 31, `SteamMotion`)에서만 돈다. 봇으로 채운 경기는 사람 경기와 방장 부담 · 느낌이 달라서, 12명 부하 · 느낌 시험은 사람이나 `-autopilot` PC로 한다.

## 1. 정체

봇은 **Steam 계정이 없는 명단 항목**이다.
- 로비에 입장하지 않는다. 예약 정원만 차지한다.
- 경기 호스트가 이동을 계산한다(`BotDirector` → `BotBrain`).
- 봇에게는 절대 패킷을 보내지 않고, 봇에게서 받지도 않는다.
- `BotBrain`은 지점을 골라 걷고 가끔 뛰는 수준이다. **게임 AI가 아니다.**

## 2. ID

`[4비트 태그 0xB][44비트 소유 파티장 ID 하위][12비트 인덱스]` — `Core/BotIdentity.cs`

- 개인 SteamID64는 최상위 니블이 0이라 `0xB` 태그와 절대 겹치지 않는다.
- 소유자가 ID에 들어 있어 파티끼리 충돌하지 않고, 호스트가 "이 봇이 이 파티장 것인가"를 검증한다. 남의 봇을 사칭한 예약은 거절된다.
- **봇 ID는 `BotIdentity`만 만든다.**

## 3. 두 가지 사용법

| | 파티 봇 | 방 채우기 봇 |
|---|---|---|
| 누가 | 파티장, 매칭 전 | 경기 호스트, 시작 전 |
| API | `SetPartyBots(n)` (HUD `-` `+`) | `FillRoomWithBots()` / `ClearRoomBots()` |
| 상한 | 6 - 파티원 수 | 남은 자리 전부 |
| 예약 | `queuedMembers`에 포함되어 채팅 예약 | 호스트 로컬 `ReserveBots` |
| 용도 | PC 2대 × (1인 + 봇 5) = 6v6 | PC 1대로 12인 부하 측정 |

- PC 1대 12인: `+` 다섯 번 → `비공개 방 만들기` → `12명 채우기`.
- PC 2대 6v6: 양쪽 파티 봇 5 → 각자 빠른 매칭 → 예약 12면 자동 시작(개발 빌드).
- 명단에는 `BOT n`으로 보이고, Steam 로비 인원에는 안 보인다.

## 4. 공개 매치 규칙 (M6)

| 빌드 | 공개 매칭에 봇 | 비공개 테스트 방에 봇 |
|---|---|---|
| Editor, 개발 빌드 (`Debug.isDebugBuild`) | 허용 | 허용 |
| 릴리스 빌드 | **금지**: 빠른 매칭 버튼 꺼짐, `FindMatch` 거부, 호스트가 봇 포함 예약 거절(`|bots`), 공개 방 `12명 채우기` 불가 | 허용 |

개발 빌드와 릴리스 빌드는 build 값이 달라(`-dev`) 서로 매칭되지 않으므로 규칙이 섞이지 않는다.

## 5. R48 소드파이트: 정지 더미와 원하는 팀 인원

- 로비 **더미 테스트 (혼자 가능)** = 기존 비공개 방 생성. 상단 패널의 **아군 더미 / 적군 더미 `− / +`** → 오른쪽 아래 **테스트 시작**. 공개 매칭 중이면 먼저 취소한다.
- `SteamSession.AddTestBot(team)` / `RemoveTestBot(team)`: 시작 전 비공개 방장만. `TeamReservations.ReserveBots(..., team, ...)`로 요청 팀을 고정하고 정원을 넘으면 거절한다(반대 팀으로 넘기지 않음).
- 각 팀 사람+더미 최대 6명. 혼자는 아군 0~5·적군 0~6. `CanStartGame`을 UI와 세션이 공유하므로 나+더미 한 명으로 바로 시작하며, 공개는 여전히 12명이다.
- 추가 더미는 Steam 입장 대기가 없어 즉시 준비 완료. 사람·파티 봇 예약은 `−`나 비우기로 제거하지 않는다. 일괄 채운 그룹에서도 `−` 한 번은 한 명만 제거한다.
- **소드파이트의 모든 Bot 엔트리는 neutral input인 정지 더미**다. 기존 추격/공격 판단 제거, 물리 고정은 하지 않음. 피격·넘어짐·장외·부활은 일반 폰과 같다. 다른 모드의 BotBrain은 변경하지 않는다.
- 패킷과 로비 데이터 형식은 같아서 **프로토콜 v7 유지**. 사람끼리의 전송·승인 규칙도 그대로다.

## 6. 한계

- 호스트 한 대가 전부 시뮬레이션한다. 12인 봇 방의 호스트 CPU·대역폭은 미측정.
- Steam 로비 정원(사람)과 우리 예약 정원(사람 + 봇)이 다르다.
- 공개 방을 봇으로 채우면 사람이 못 들어온다(개발 빌드).

## 7. R1124 규칙 기반 두뇌 (시험 규칙인 방, 2026-12-20)

사용자 요청 "규칙 기반 봇으로 연결 해"(JY의 인계 초안 `multiplayer-bots-handoff.md`). 봇 코드는 JY의 `bot-cloud`에서 가져온 `Assets/Scripts/BotPlay`(어셈블리 `ChessFight.BotPlay`)다 — 12-20 처음 5d8e26da, 같은 날 "최신으로 맞춰"로 라운드 26b(49aad1e4). bot-cloud와 다른 파일은 main의 방장 모드뿐이다(아래 끝 항목). 강화 학습 실험 `BotPlayRL`은 가져오지 않았다(ML-Agents 미설치 · 모델 없음).

**언제 도나:** 물리 담당 PC가 경기를 돌리고, `NetworkRuntime.TestRules`가 켜져 있고(지금은 모든 빌드, R540), 명단에 봇이 있을 때. 두뇌는 물리 담당 PC에서만 돈다. 다른 PC는 사람과 똑같이 스냅샷으로 본다. 패킷 · 프로토콜은 그대로다.

**문:** 게임 어셈블리는 봇 코드를 모른다. `RagdollLab/MatchBotBrains.cs`의 두 자리(`Race` · `Sword`)를 봇 코드가 시작할 때(`PawnRushBotRunner.Boot` 첫 줄 → `HostedBots.Register`) 채운다. 비어 있으면(봇 코드 없음, 시험 규칙 꺼짐) 봇은 예전처럼 선다.

| | 폰 러쉬 | 소드 파이트 |
|---|---|---|
| 링크 | `SteamPawnRushLink.Bots.cs`: 출발 뒤 한 번 만들고 모든 자리를 넣음(봇 = 움직임, 사람 = 봇 눈에 보이는 자리). `FixedUpdate`가 그 봇을 세우지 않음(`BotDriven`), 리스폰 뒤 `Respawned` | `LabNetLink.Sword.cs`(`SyncSwordBots`, `NetBotBrains` — `SteamMatchLabLink`에서 `TestRules`). 로비 경기는 `SteamSwordFightLink`가 아니라 이 길로 돈다 |
| 두뇌 | `PawnRushBotRunner.Host.cs`: `SmartBot` + 길 계획 · 사람 수치(`Resources/BotPlay/people_fit.txt`) · 걸음(`gait_fit.txt`) · 마음 · 방마다의 걸음 · 미니게임 · 승급 발판과 카드(라운드 26), 매 스텝 봇 순서 돌리기(팀 0 쏠림 줄이기). 설정 `BotPlayConfig.ForHost`(JY의 12-20 측정과 같음, `-botWayPartial`은 호스트 기본 인자) | `SwordHostBots.cs`(-80): 봇마다 `SwordBrain` 하나를 매 물리 스텝. 그 안에서 게임의 더미 두뇌 `SwordReworkBot`(스킬 F/E/Q · 모아 베기 · 궁극기)이 정하고 사람 층(반응 0.2 ~ 0.3초 · 딴눈 · 물러서기 · 헛베기 · 놀이 유형)이 얹힘 = "두 두뇌 함께" |
| 성격 | 자리 번호로 초보 1 : 보통 3 : 잘함 2, 놀이 유형 섞음. 방 설정 창 '봇 성격' 탭이나 `-botTypes`로 자리별로 고를 수 있음(아래) | 판마다 섞은 수준 덱(같은 자리 번호는 두 팀 같은 수준) + 놀이 유형 7가지 중 무작위. 방 설정 창 '봇 성격' 탭이나 `-botSwordTypes`로 자리별로 고를 수 있음(아래) |
| 사람의 문만 | `SetInput`, 승급 카드는 클라이언트 요청과 같은 `StationPromotion.Choose` | `SetInput`과 스킬 키(`PressKey` · `PressEdge` · `PressUlt`) |

### 방 설정 창에서 고르기 (12-20 "방 생성에서 방 설정 누르면 봇 성격 고르는 걸로 해서 만들어")

방 생성 → 방 만들기 → 방 화면 오른쪽 아래 **"방 설정"** → 창 제목 옆 탭 **"봇 성격"**(폰 러쉬 · 소드 파이트 방). 맨 위 줄은 방의 봇 버튼 — **"모든 봇"** 다음에 봇마다 "백 BOT 2 · 훼방꾼 · 초보"처럼(자리 번호 = 카드의 BOT 번호, 고른 것이 같이 보임). 하나를 누른 뒤 아래 **"성격"**(무작위 + 그 모드의 7가지) · **"수준"**(무작위 · 초보 · 보통 · 잘함)을 누르면 그 봇(또는 모든 자리)에 들어간다. 무작위 = 평소처럼 섞음. 방장만 바꾸고 다른 사람은 고른 칸만 밝게 본다(규칙 · 코스와 같음). 사람이 앉은 자리는 고른 것이 있어도 안 씀.

- **실어 나르기:** 방 데이터 `botpicks`(Core `BotSeatPicks`, 자리 12개에 한 글자씩: 성격 0 ~ 7 + 8 × 수준 0 ~ 3, 모두 무작위면 빈 값), 방장 요청 `bottype` · `botlevel`(대상 = 자리 0 ~ 11, 12 = 모든 자리). 시작 전 · 방 생성 방에서만(`rules` · `course`와 같은 길). 같은 방에서 다음 판에도 남는다. **프로토콜 그대로(v90)** — 모르는 PC는 요청 · 키를 무시하고 봇을 평소처럼 뽑을 뿐, 판의 다른 것은 같다.
- **경기에서:** 경기를 불러올 때 모든 PC가 `BotSeatPicks.Current`에 옮겨 둔다(폰 러쉬 `SteamPawnRushLink`, 소드 파이트 `SteamMatchLabLink.NetTick` — 물리 담당이 바뀌어도 새 PC가 같은 것을 씀). 경기가 끝나면 비움. 봇 두뇌는 방의 것을 먼저, 방이 무작위로 둔 성격 · 수준만 아래 `botplay_args.txt` 스위치에서 읽는다(`BotSeatTypes.TryGetWithRoom`).
- **코드:** 창 `Game/LoadingScreenView.RoomBots.cs`(탭 · 봇 쪽, `.load-rules-tabs` · `.load-bot-chip` 등 `NetworkHud.uss`), 화면 상태 `LoadingState.BotPicks` · `BotSeats` · `SwordRoom`(`MatchLoader`가 채움), 세션 `SteamSession.RoomBotPicks` · `SetBotPick`. 시험: 코어 "R1124 a room's bot picks", 모의 세션 "R1124: the manager … picks its bots' play types".

### 자리별 성격 정하기 (`-botTypes` · `-botSwordTypes`, 12-20 "스위치 만들어")

성격별 팀 시험용(방 생성 방이면 위 방 설정 창이 더 쉽다 — 방에서 고른 것이 먼저고, 방이 무작위로 둔 부분만 이 스위치를 따른다). **방장(물리 담당) PC에서만** 쓴다(봇 두뇌가 거기서만 돈다). 게임 실행 파일(.exe)이 있는 폴더에 `botplay_args.txt`를 두거나(에디터는 프로젝트 폴더), Steam 실행 옵션에 같은 말을 넣는다. 게임을 켤 때 한 번 읽으니 바꾸면 게임을 다시 켠다. 코드: `BotPlay/BotSeatTypes.cs`(읽기), `PawnRushBotRunner.HostTypes.cs`(폰 러쉬), `SwordHostBots.cs`(소드 파이트).

```
# 폰 러쉬: 자리=성격, 성격/수준
-botTypes W1=훼방꾼 W2=승부사/초보 B1=안전주의자
# 소드 파이트: 성격 하나만 쓰면 모든 봇
-botSwordTypes 돌격형
```

- 자리: `W1` ~ `W6` 흰 팀, `B1` ~ `B6` 검은 팀(움직임 기록의 자리 이름과 같음). 사람이 앉은 자리는 건너뜀.
- 성격만 쓰면(또는 `모두=성격`) 이름을 안 적은 모든 봇. 성격을 여러 개 나열하면 자리 번호대로 돌아가며 줌(k번째를 두 팀의 k번 자리에 — 양 팀 같은 조합).
- 수준: `/초보` · `/보통` · `/잘함`(영어 novice · average · good). `B3=잘함`처럼 수준만 정해도 됨. 수준을 고르면 두 팀의 수준 균형(초보 1 : 보통 3 : 잘함 2)은 방장 책임.
- 폰 러쉬 성격: 승부사 · 훼방꾼 · 안전주의자 · 뉴비 · 장난꾸러기 · 다혈질 · 따라쟁이. 소드 파이트 성격: 돌격형 · 받아치기형 · 치고빠지기형 · 기회주의자 · 팀플레이어 · 생존형 · 과시형("형"은 빼도 됨). 띄어쓰기는 붙여 쓴다. 영어 이름(`troll`, `counter` …)도 됨. 쉼표로 이어 써도 됨.
- 폰 러쉬는 성격에 맞춰 밑바탕도 같이 바꾼다: 승부사 · 다혈질 = 서두르는 몸, 훼방꾼 · 장난꾸러기 = 말썽꾼 몸, 안전주의자 · 따라쟁이 · 뉴비 = 조심하는 몸(평소 뽑기가 기우는 방향과 같음). 남 건드리는 성향도 맞춤(훼방꾼 = 사냥꾼, 다혈질 = 앙갚음, 따라쟁이 = 받아침, 장난꾸러기 = 장난, 뉴비 = 초보, 승부사 · 안전주의자 = 달리기만). 뉴비는 수준을 안 적으면 초보.
- 확인: 방장 `Player.log`에 `[BotPlay] host: -botTypes …`(읽은 것), 봇마다 `[BotPlay] host: bot W1 - novice / troublemaker / hunter / 훼방꾼`, 소드 파이트는 `[BotPlay] host sword: bot W1 - good / rusher`. 못 알아들은 말은 `… words not understood, left to the usual draw: …` 경고가 남고 그 자리는 평소대로 뽑는다.
- 주의: 이 파일의 다른 봇 스위치(`-botNoPads` 등)도 일반 게임에서 읽힌다. `-botMatch`는 넣지 않는다(봇 전용 실행이 됨). 시험이 끝나면 파일을 치운다.

### R1128 물리 담당 PC의 봇 비용 · 렉 줄이기 · 봇 AI 스위치 (2026-12-21)

JY 요청(12-21, 다른 계정 Claude의 인계 `RigWork/ai-bot-test/bot-lag-onoff-handoff.md`): "실제 경기(스팀 방)에서 봇 때문에 생기는 렉 없애기 … 봇 AI를 켜고 끌 수 있게 하기 … 고치기 전에 먼저 봇이 한 프레임에 시간을 얼마나 쓰는지, 어디가 무거운지 재서 숫자로". 숫자는 모두 **측정**(이 PC: Ryzen 9 9950X · RTX 4080, 개발 빌드, 1600×900 창)이고 Steam에서 본 것이 아니다.

**봇 AI 스위치(JY 답 12-21 — DECISIONS K24):** 방 설정 → '봇 성격' 탭 맨 위 **봇 AI [켜짐][꺼짐]**. 방을 만들면 켜짐, 방장만 시작 전에 바꿈(다른 사람은 밝은 칸만 봄). 꺼짐이면 물리 담당 PC가 두뇌를 만들지 않아 폰 러쉬 봇은 출발점에, 소드 파이트 봇은 서 있는 더미로(R1124 전처럼) 서 있다.
- 실어 나르기: 방 데이터 `botai`("0" = 꺼짐, 없거나 다른 값 = 켜짐), 방장 요청 `botai`(team = 1 켜짐 · 0 꺼짐) — `botpicks`와 같은 길(방 생성 방 · 시작 전), **프로토콜 그대로(v90)**. 키를 모르는 PC · 랜덤 매칭 방은 켜짐.
- 경기에서: 경기를 불러올 때 모든 PC가 `BotSeatPicks.AiOn`에 옮김(폰 러쉬 `SteamPawnRushLink`, 소드 파이트 `SteamMatchLabLink.NetTick`), 끝나면 켜짐으로. 폰 러쉬 `SyncBotBrains`는 꺼져 있으면 두뇌를 만들지 않고(링크 `FixedUpdate`가 봇을 세움), 소드 파이트는 `NetBotBrains => TestRules && AiOn`(첫 스텝에 먼저 만들어진 두뇌는 다음 스텝에 버림 → `StopCombat`). 물리 담당이 바뀌어도 새 PC가 같은 값을 씀.
- 코드: Core `BotSeatPicks.AiKey` · `AiOn` · `AiOnOf` · `AiValue`, `SteamSession.RoomBotAi` · `SetBotAi` · `SetBotAiNow`(요청 `botai`), 창 `LoadingScreenView.RoomBots.cs`(`BotAiRequested`, `.load-bots-ai` · `.load-bot-ai-btn`), 화면 상태 `LoadingState.BotAi`(`MatchLoader`). 말 "봇 AI" · "끄면 봇이 제자리에 서 있습니다"(`Strings.txt`, 켜짐 · 꺼짐은 원래 있던 말). 시험: 코어 "R1128 a room's bots' AI switch", 모의 세션 "R1128: the manager … turns its bots' AI off and on …".

**재는 법:** 물리 담당 PC의 `Player.log`에 10초마다 `[BotPlay] host cost (R1128) pawnrush: …`(소드 파이트는 `swordfight`) — 프레임 수 · fps · 가장 긴 프레임 · 33 / 50 ms 넘은 프레임 · 한 프레임의 물리 단계 · **물리 루프 시간**(모든 FixedUpdate + 물리, `HostFrameClock`) · 봇 수 · **봇 일**(평균 · 최대, 부분별: roles · eyes · way_tick · nav · think · rooms · mind · human · input · people · way_build) · 미룬 생각 · GC. 0.1초 넘는 프레임마다 `[BotPlay] host slow frame (R1128) …: 523 ms - physics loop … (N steps, … ms a step), bot work … (most …), the rest … , gc +k, at … s | way_spike …`(한 판 60줄까지) — 게임의 `[끊김]` 줄과 같은 프레임. 숫자뿐(이름 · Steam ID · 사람 자리 없음). 출발 순간 한 번 `race start: the eyes and the way maps N ms`.
- Steam 없이 재기: `ChessFight.exe -botMatch pawnrush -botMatches 1 -botSeed <씨앗> -botTeamSize 3 -botRealtime -botMaxMatchSeconds 900 -botBrain route -botHostBench 240 -botWayPartial -botSeat W1 -botRecord 0 -botOut <폴더> -logFile <폴더>\player.log` — 오프라인 판을 출발 순간 방장 러너(`Host`, 실제 경기와 같은 `HostedUpdate`)에 넘기고 240초 뒤 끝(`BotHostBench.cs`, `PawnRushBotRunner.HostBench.cs`). W1은 사람 자리(아무도 안 움직임). 비교용 스위치: `-botHostEveryFrame`(봇마다 매 프레임 생각, 12-20까지) · `-botHostBudgets`(옛 예산) · `-botWayRebuildNow`(구간 지도를 한 번에 다시 짓기) · `-botOnlineClock`(장애물이 실제 시간으로 — 아래) · `-botHostBenchLog`(방장 봇 세계의 길 줄 `way_map` · `way_rebuild` · `way_caught` · `way_swap` · `way_spike` · `way_build_spike`를 `-botOut`의 `host_world.jsonl`로 — 실제 경기엔 없음). 게임의 움직임 기록이 사용자 `PlayRecords`에 남으니 필요 없으면 `-noPlayRecord`(PITFALLS 167).

**고치기 전(12-21 측정, 봇 일 = 한 프레임 평균):**

| 판 | 출발 ~ 60초 | 그 뒤 | 가장 긴 멈춤 |
|---|---|---|---|
| 3 대 3 JY 코스(씨앗 1911451879, 왕실 마차뜰 먼저) | 48 ~ 58 fps, 봇 일 4.8 ~ 8.6 ms(최대 50) — 길 지도 짓기 1.4 ~ 6 · nav 1.1 · think ~1.7 | 68 ~ 92 fps, 2 ~ 4.5 ms(마차뜰 way_tick 1.6 ~ 3) | 67 ms |
| 6 대 6(씨앗 1000, 봇 11) | 48 ~ 58 fps, 5.3 ~ 7.8 ms(최대 42) | 70 ~ 97 fps, 1.3 ~ 2.3 ms | **461 ms**(180초, 봇 일 450.7 ms — 구간 지도를 한 번에 다시 지음, PITFALLS 166) |
| 3 대 3 오프라인 봇 판(씨앗 1000) | | | **453 ms**(172초, 같은 원인 434 ms) |

출발 순간 눈 · 길 지도 72 ~ 104 ms(한 번). 물리 한 단계 1.6 ~ 2.2 ms(물리 루프 / 단계).

**고친 것(코드 `PawnRushBotRunner.Host.cs`, `WayWorld.cs` · `WayWorld.Rebuild.cs` · `WayMap.Danger.cs`):**
1. 방장 봇은 봇마다 **1초에 30번** 생각한다(`ThinkDue`, 출발 때 봇마다 엇갈려 시작 — 프레임마다 모든 봇이 몰리지 않음, 봇이 받는 dt는 지난 생각부터의 시간). 눈(`Eyes.Tick`) · 역할은 매 프레임, 길 틱은 원래 1/30초.
2. 방장 예산을 줄임(`HostBudgets`): 계획 2.5 ms · 짓기 1.5 · 원하는 지도 3 · 데우기 1.5 · fresh 1.5 · solve 1.5(오프라인 실시간 실행은 그대로).
3. 팀이 새 구간에 들어가 그 지도를 다시 지을 때 **옛 지도를 쓰면서 새 지도를 조금씩 짓고 다 되면 바꿔 끼움**(`RebuildLater` · `SwapIn`, 실시간에서만).
4. 첫 구간 지도가 다 된 직후 그 구간 위험물 8개의 새 묶음을 한 프레임에 다 깔던 것(3 대 3 JY 코스 출발 10 ~ 17초 뒤 73 ~ 116 ms — JY 판은 10.4 · 10.7초에 0.95 · 1.87초 멈춤)을 **한 틱에 4 ms까지, 나머지는 다음 틱**에(묻는 순서는 틱마다 하나씩 돌림, 한 묶음의 첫 단계도 한 단계씩 — 둘은 꼭, `WayMap.FreshCapMs`, 방장만). 확인(실제 시간 시계, JY 3 대 3 코스, 측정): 첫 구간 지도가 다 된 직후 위험물 계산 116 ms → 22 ms(틱마다 나눔) → 25 ms 넘는 조각 없음(묶음의 첫 단계도 한 단계씩, 150초), 출발 ~ 70초 60 ~ 61 fps · 봇 일 4.6 ms(옛 방식 47 fps · 8.0 ms). 그 뒤 남은 0.1초 넘는 프레임(둘째 구간, 102 ~ 226 ms)은 대부분 물리 루프(한 단계 6 ~ 12 ms)였고 봇 일은 22 ~ 56 ms(길 지도 틱 `spots` · `hops`).

**고친 뒤(측정, 같은 PC · 같은 빌드에서 `-botHostEveryFrame -botHostBudgets`와 비교):**

| 판(이 PC, 각 한 판) | 고친 뒤 | 옛 방식(같은 빌드, 스위치) |
|---|---|---|
| 3 대 3 JY 코스, 장면 시계(오프라인처럼) | 출발 ~ 70초 63.3 fps · 봇 일 3.99 ms/프레임 | 50.2 fps · 6.73 ms |
| 3 대 3 JY 코스, 실제 시간 시계(`-botOnlineClock`) | 53.7 fps · 5.47 ms(4번 전), 60.5 fps · 4.60 ms(4번 뒤) | 47.0 fps · 7.95 ms |
| 6 대 6 JY 코스(씨앗 964761724, 봇 11, 왕실 수로 정원 먼저), 실제 시간 시계 | 처음 40초 71.3 fps · 2.67 ms, 240초 83.4 fps, 가장 긴 프레임 59 ms | 71.8 fps · 3.09 ms, 76.3 fps, **473 ms**(240초, 봇 일 459 ms — 구간 지도를 한 번에 다시 지음) |
| 6 대 6 씨앗 1000(고치기 전 빌드와) | 가장 긴 프레임 199 ms(물리 루프 143 ms, 봇 일 15 ms) | 461 ms(봇 일 450.7 ms) |

봇이 덜 가지는 않았다(마지막 진행 p 평균, 장면 시계): 3 대 3 1.37(고친 뒤) · 1.37(고치기 전), 6 대 6 2.35 · 2.28. 남은 큰 조각(측정): 출발 순간 55 ~ 256 ms(한 번), 첫 구간 지도가 다 된 직후 위험물(마차 등) 계산 73 ~ 116 ms(→ 4번), 지도 조각 `b_table` 20 ~ 40 ms(`way_build_spike`), 생각 중 길 찾기 프레임 최대 ~ 65 ms.

**JY의 12-21 Steam 판(방장 = JY PC, `Player.log`의 `[끊김]` · `[프레임]` · `[PRLOG]` 합계만):** 6 대 6(봇 11, 왕실 수로 정원) 131초 평균 65 fps, 0.1초 넘는 멈춤 76번(대부분 0.52 ~ 0.56초, '물기둥 수로길'), 3 대 3(봇 5, 마차뜰) 23초 평균 33 fps, 멈춤 10번(0.95 ~ 1.87초 — 출발 직후 · 넘어짐 때)에 JY가 나감. 6 대 6에선 봇 셋이 함께 넘어진 순간 한 봇 몸이 물리 단계마다 3.6 m씩 0.3초 튀다 146 m 날아감(`warp` 52줄), `[Obstacle] … 한 물리 단계에 5.9 m` 경고 3줄. **이 멈춤은 같은 코스 · 씨앗의 오프라인 측정에서 나오지 않았다** — 오프라인은 장애물이 장면 시간(물리와 같이 느려짐)으로 돌고, Steam 판은 실제 시간(`NetworkRuntime.SharedClock`)으로 돌아 긴 프레임 뒤 장애물이 한 번에 건너뛴다. 같은 코스 · 씨앗을 `-botOnlineClock`(장애물이 실제 시간으로)으로 재도 0.5초 넘는 멈춤은 나오지 않았다(가장 긴 프레임: 고친 뒤 205 ms(출발 직후) · 59 ms(6 대 6), 옛 방식 113 ms · 473 ms(지도 다시 짓기)). 두 판 모두 사람은 JY 하나(이 PC가 방장, 물리 120 Hz)였으니 같은 PC인데 측정에선 멈춤이 없다 — 처음엔 측정에 없는 것(JY의 몸 · 화면 · 소리)을 의심했으나 **아니었다 — 원인은 시계 크기(아래 '렉의 진짜 원인', PITFALLS 169)**: 측정은 장면 크기 시계(몇 초 ~ 몇 분)로 돌아, Steam 판의 18억 초 시계에서만 나는 봇 계산을 못 봤다. 이 판들의 0.5초 · 1 ~ 2초 멈춤도 같은 모양(0.45초의 배수)이라 같은 원인으로 본다(그때 빌드엔 나눠 보는 줄이 없었음). 대신 실제 시간 시계에선 장애물이 프레임의 첫 물리 단계에서 몰아서 움직여 3 대 3 마차뜰에서 봇의 '충격 · 낙하' 넘어짐이 1번 → 23번, 봇이 4분 동안 첫 구간을 못 벗어났다(고친 뒤 · 옛 방식 모두, 6 대 6도 첫 구간) — 실제 경기의 봇은 오프라인 시험보다 더 넘어질 수 있다(PITFALLS 168).

**렉의 진짜 원인(JY의 두 번째 Steam 시험 12-21 뒤, 측정):** 4d88cf42 빌드로 5 대 5(사람 1 + 봇 9, 씨앗 656008499, 왕실 수로 정원 먼저)를 했는데 JY: "여전히 렉 너무 심한데? 전보다 아주 살짝만 나아졌을 뿐 여전히 플레이가 아예 불가능할정도야". 방장 `Player.log`의 새 줄: 0.1초 넘는 프레임 31번이 모두 0.46 ~ 1.04초이고, 그 안의 **봇 일 거의 전부가 `mind` 440 ~ 970 ms**(물리 루프 2 ~ 56 ms, 나머지 9 ~ 57 ms, GC 0). 10초 줄의 봇 일 평균 10 ~ 13 ms/프레임 중 mind 7.5. 까닭: `MindStep`의 걸음 빠르기 조건 `wp.Calm(clock)`이 **경주 시계**(`RaceClock`, 출발부터 초)를 넘겼는데 길 지도의 위험물 칸은 **봇 시계**(`GardenModel.Now` = `ObstacleClock.Now`)로 매겨진다. 온라인 그 시계는 Steam 서버 시간(약 18억 초)이라 `WayMap.ClearFast`가 물은 칸부터 지도의 '지금'까지 64칸씩 약 2억 8천만 번 돌았다(한 번에 약 0.45초 — 위험물이 닿는 열린 바닥을 걷는 봇마다, 한 프레임에 둘이면 0.9초). 오프라인은 두 시계 차이가 출발 시각(몇 초)뿐이라 싸고 답은 늘 참(지도의 지금 앞 칸은 빈 것으로 셈)이었다. 고침(7d6d4014): `wp.Calm(smart.Now)` — 봇 자기 시계(소셜 층 `wayPilot.Calm(T)`와 같음). `-botMindRaceClock`: 예전처럼(비교용). 같은 실수(경주 시계를 길 지도 · 장치에)는 러너의 다른 곳엔 없다(주방 팬 · 성벽 구멍 · 마구간 굴뚝은 `ObstacleClock.Now`).

`-botOnlineSize`(측정 전용, `BotHostBench.Boot` → `ObstacleClock.UseOnlineSize(true)`): 장애물 시계를 Steam 판 크기(오늘의 유닉스 초)로 — 봇 시계도 따라감, `-botOnlineClock`과 함께 쓰면 Steam 판 시계와 같은 모양. **봇 비용은 이것을 켜고 잰다**(18억 초에서만 나는 문제 — PITFALLS 158 · 167).

| 판(이 PC, 같은 빌드 7d6d4014, 각 한 판 180초) | 고친 뒤 | 예전(`-botMindRaceClock`) |
|---|---|---|
| 5 대 5 JY 판 그대로(봇 9, 씨앗 656008499), Steam 크기 시계(`-botOnlineSize -botOnlineClock`) | 0.1초 넘는 프레임 **0번**, 가장 긴 89 ms, 72.6 fps, 봇 일 2.73 ms/프레임(mind 0.01) | **60번(0.46 ~ 1.25초, 매번 mind 0.44 ~ 1.2초)**, 59.4 fps, 봇 일 6.04(mind 3.51) — JY Steam 판과 같은 모양 |
| 같은 판의 봇 진행(봇마다 마지막 진행 p — 구간 수 + 그 구간 안 진행, 평균) | 0.72, 넘어짐 37(충격·낙하 10) | 0.43, 87(충격·낙하 60 — 긴 프레임 뒤 물리 따라잡기) |
| 같은 판, 장면 시계(오프라인처럼) | 0번, 84.5 fps, 진행 0.79, 넘어짐 27 | 0번, 79.5 fps, 진행 0.63, 넘어짐 35 |
| 6 대 6(봇 11, 씨앗 964761724, 300초), Steam 크기 시계 | 0.1초 넘는 프레임 0번, 가장 긴 81 ms(50 ms 넘은 것 6번), 91.9 fps, 봇 일 1.50 ms/프레임(mind 0.01), 진행 p 평균 0.83 | — |

고친 쪽이 오프라인(장면 시계)에서도 봇 진행이 나빠지지 않았다(한 판씩이라 흔들림 있음). 걸음 빠르기 조건의 '1.5초 조용함' 검사가 이제 실제로 된다(전엔 늘 참).

**되돌림 — JY의 세 번째 Steam 시험(12-21, 7d6d4014, 5 대 5 봇 9) 뒤:** 260초 103.8 fps, 0.1초 넘는 프레임 0번(가장 긴 95 ms) — 렉은 없어졌으나 JY: "해봤어. 이제 렉은 없는데, 너무 멍청해졌어. 훨씬 더 봇같아졌고. 결국 렉은 고칠 수 없는거지?" 렉은 마음 시계였으니 위 '고친 것' 1 · 2 · 4번(생각 1초 30번, 작은 예산, 위험물 묶음 나눔)은 필요 없다. 기본을 R1124 그대로 되돌림(21d64ab2): 매 프레임 생각, `MakeEyes`의 실시간 예산(계획 5 ms · 짓기 3 · 원하는 지도 8 · 데우기 / fresh / solve 3), 위험물 묶음 한 번에. 비교 스위치만 남김: `-botHostThinkSlices`(1초 30번) · `-botHostSmallBudgets`(작은 예산 + 묶음 나눔). 마음의 걸음 빠르기 조건도 옛 답으로 — 옛 호출의 '1.5초 조용함' 검사는 어디서나 늘 참이었으니 바닥만 본다(`WayPilot.Calm(T, quiet: false)`, 값싸게; `-botMindQuiet`: 조용함 검사를 실제로). 3번(지도 나중에 다시 짓기)은 그대로(0.46초 멈춤). 봇은 시뮬레이션(30 프레임, 예산 없음)으로 만들어졌다 — 실제 경기의 예산은 그보다 늦고, 작은 예산 · 1초 30번은 더 늦었다(계획이 미뤄지면 봇은 다음 생각까지 기다림).

| 6 대 6 씨앗 1000, 장면 시계, 300초(각 한 판) | 넘어짐 · 떨어짐 · 길 잃음(`lost`) | 진행 p 평균 |
|---|---|---|
| R1124 빌드(고치기 전) | 40 · 27 · 13 | 2.28 |
| 생각 줄인 것(1초 30번 + 작은 예산 + 묶음 나눔) | 58 · 34 · 22 | 2.35 |
| 되돌린 것 | 38 · 26 · 8 | 2.45 |
| 되돌린 것 + 다시 데우기(아래), 330초 | 78 · 44 · 16 | 2.58 |

같은 설정 두 판이 38 → 78번만큼 흔들려, 한 판씩으로는 생각 줄이기가 봇 실수를 늘렸다고 **단정할 수 없다**. 되돌린 까닭은 JY가 직접 본 것과, R1124 설정이 봇이 만들어진 조건(시뮬레이션 30 프레임, 예산 없음)에 더 가깝다는 것. 봇이 똑똑한지는 Steam에서 사람이 본다.

Steam 크기 시계 5 대 5(JY 판 씨앗, 180초): 0.1초 넘는 프레임 0번, 가장 긴 59 ms, 77.1 fps, 봇 일 2.84 ms/프레임(줄인 것: 72.6 fps, 2.73 ms, 가장 긴 89 ms).

**데운 지도가 시계에 뒤처진 채 남았다 — 4.1초 멈춤(되돌린 빌드의 6 대 6 측정에서 찾음, R1124부터 있던 것):** 291초에 한 프레임 4132 ms, `way_tick` 4121 ms(`way_spike sec 4` — 왕실 금고실, spots 1984 · hops 2111). 3구간(대무도회장)은 길 지도로 계획하지 않는 구간이라 `WayWorld.Warm`이 팀이 2구간 끝에 가까우면 4구간 지도를 미리 데운다. 데워진 지도는 `Warmed`가 계속 참이고, 앞 봇들이 떨어져 끝에서 멀어지면 아무도 그 지도를 틱하지 않는다(쓴 지 5초 넘은 지도는 틱 안 함). 38초 넘게 지나 다시 끝에 가까워지면 `Warmed`라서 바로 '씀'으로 표시 → 다음 틱의 `WayMap.Advance`가 창이 시계에 너무 뒤처졌다며 44초 창(440칸)을 한 번에 다시 채웠다. 고침: 데워진 지도가 그만큼 뒤처졌으면(`WayMap.Behind` — `Advance`와 같은 검사) `Unwarm` → 다시 조금씩 데움(`WarmBudgetMs`), `way_rewarm` 줄 · `WayWorld.Rewarmed` 수. 측정: 같은 6 대 6을 다시 330초(`-botHostBenchLog`): `way_rewarm` 한 번(4구간 팀 1, 319초 — R2에서 멈춘 바로 그 경우), 0.1초 넘는 프레임 0번, 가장 긴 83 ms, 79.5 fps, 봇 일 2.47 ms/프레임.

**실제 경기에서 끈 것(오프라인 러너에만 있는 것):** 구조 순간이동(`Rescue` — 보는 사람에겐 치트, 진행 시계는 그대로 돎), 미니게임 대신 끝내기, 시간 제한 · 경기 끝내기, 결승 등록 · 재시작, 로그 · 기억 · 기록 파일과 오버레이(`BotPlayLog.Off` — 이름 · Steam ID가 어디에도 남지 않음), 음소거 · 프레임 · 화면 설정, 스킬 묶음 손대기, 씬 다시 불러오기.

**그대로 둔 것:** 랭킹 R745(봇 낀 판은 순위 판이 아님 — 봇 낀 판 랭킹은 사용자 "확정 되지 않음"), 왕관 과반은 사람만 셈(`counts: !r.Bot`), 공개 매치 봇 규칙(§4 · K7), 소드 파이트 잠긴 규칙(R1025).

**알려진 한계 · 할 일:**
- **학습 재료(사람 · 봇 기록):** 폰 러쉬 `pr_*`(R1116), 소드 파이트 `sf_*`(R1125, 12-20 "소드 파이트도 기록 남게 만들어") — 소드 파이트 것은 봇 빌드 `sw_*`와 같은 줄 이름 · 요약 수치이고, 봇 자리에는 `bot_info`(수준 · 성격)가 붙는다. 로그 공유로 모인다. [PLAY_RECORDS §7](PLAY_RECORDS.md).
- 출발 순간 눈 · 길 지도를 만드느라 물리 담당 화면이 멈춘다 — JY 12-18 측정 2초쯤, R1128 측정(이 PC, 첫 구간 지도는 조금씩 지음) 72 ~ 104 ms. 물리 담당 PC의 봇 비용은 위 R1128 절.
- 막힌 봇은 구조되지 않고 그 자리에 남는다(떨어지면 보통처럼 리스폰).
- 물리 담당이 바뀌면 새 PC가 두뇌를 새로 만든다(기억 · 경기 시계는 그 자리부터).
- JY 문서와 다른 점: 소드 파이트 위치(위 표), 랭킹 파일엔 봇 처리가 이미 있음(R745), "성격 4가지"는 소드 파이트 놀이 유형 7가지로 바뀜.
- `bot-cloud`를 main에 맞출 때 main의 BotPlay 변경(방장 모드 · 자리별 성격 `BotSeatTypes` · `HostTypes` · `FromText` · `BotPlayLog.Off` · `ForHost` · 호스트 기본 인자 · `Rescue` 막기 · `Boot` 첫 줄 · R1125 `SwordHostBots.PlayOf`와 `HostedBots`의 `MatchBotBrains.SwordPlayOf`)을 지킨다. 봇 걸음을 바꾸면 `PawnRushBotRunner.Update`와 `HostedUpdate`를 함께 고친다.
- **R1128에서 main이 바꾼 공용 BotPlay 파일(`bot-cloud`를 main에 맞출 때 지킬 것):** `WayWorld.cs`(`BuildJob.Old` · 완료 때 `SwapIn` · `SpikeNote`/`SpikeFrame`), `WayWorld.Rebuild.cs`(실시간이면 `RebuildLater`, `-botWayRebuildNow`), `SwordBotRunner.cs`(비용 줄), 새 파일 `HostBotCost.cs`(+ `HostFrameClock`) · `BotHostBench.cs`(+ `BenchOnlineClock`) · `PawnRushBotRunner.HostBench.cs`, `PawnRushBotRunner.Host.cs`(`ThinkDue` · `HostBudgets` · 비용 랩), `SwordHostBots.cs`(비용 줄). 새 인자 `-botHostBench` · `-botHostThinkSlices` · `-botHostSmallBudgets`(처음엔 반대로 `-botHostEveryFrame` · `-botHostBudgets`) · `-botWayRebuildNow` · `-botOnlineClock` · `-botOnlineSize` · `-botMindRaceClock` · `-botMindQuiet` · `-botHostBenchLog`. `WayPilot.cs`(`Calm`의 `quiet`), `WayWorld.cs` · `WayMap.Warm.cs`(뒤처진 데운 지도 다시 데우기 — `Behind` · `Unwarm` · `way_rewarm`). **`PawnRushBotRunner.Mind.cs`의 `MindStep` — `wp.Calm(smart.Now)`(경주 시계 아님, PITFALLS 169): `bot-cloud`도 꼭 가져갈 것(안 가져가면 Steam 판에서 봇마다 0.45초 멈춤이 돌아옴).** 오프라인 봇 실행의 동작은 지도 다시 짓기(실시간 실행이면 조금씩)와 걸음 빠르기 조건의 조용함 검사(이제 실제로 됨)만 달라졌다.
- 팀 확인 순서: [VALIDATION R1124](VALIDATION.md).
