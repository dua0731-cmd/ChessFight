# AI 봇

**JY 인계 · 2026-12-22** — 기존 호스트의 경로 계산·판단 분산과 스킬 입력을 포함한다. `NetworkRuntime.TestRules`와 승리 규칙은 팀 기준 그대로다. 사용자가 제자리 걷기와 느린 진행을 확인했다. 점프·다이빙 연계, 스태미나 관리, 실력별 행동은 후속 과제다.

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

**실제 경기에서 끈 것(오프라인 러너에만 있는 것):** 구조 순간이동(`Rescue` — 보는 사람에겐 치트. 진행 시계 `SafetyNet`은 R1140부터 실제 경기에서도 돌고, 봇을 옮기지는 않음), 미니게임 대신 끝내기, 시간 제한 · 경기 끝내기, 결승 등록 · 재시작, 로그 · 기억 · 기록 파일과 오버레이(`BotPlayLog.Off` — 이름 · Steam ID가 어디에도 남지 않음), 음소거 · 프레임 · 화면 설정, 스킬 묶음 손대기, 씬 다시 불러오기.

**그대로 둔 것:** 랭킹 R745(봇 낀 판은 순위 판이 아님 — 봇 낀 판 랭킹은 사용자 "확정 되지 않음"), 왕관 과반은 사람만 셈(`counts: !r.Bot`), 공개 매치 봇 규칙(§4 · K7), 소드 파이트 잠긴 규칙(R1025).

**알려진 한계 · 할 일:**
- **학습 재료(사람 · 봇 기록):** 폰 러쉬 `pr_*`(R1116), 소드 파이트 `sf_*`(R1125, 12-20 "소드 파이트도 기록 남게 만들어") — 소드 파이트 것은 봇 빌드 `sw_*`와 같은 줄 이름 · 요약 수치이고, 봇 자리에는 `bot_info`(수준 · 성격)가 붙는다. 로그 공유로 모인다. [PLAY_RECORDS §7](PLAY_RECORDS.md).
- 출발 순간 눈 · 길 지도를 만드느라 물리 담당 화면이 2초쯤 멈출 수 있다(JY 12-18 측정). 물리 담당 PC의 봇당 비용은 미측정.
- 막힌 봇(R1140, `PawnRushBotRunner.Unstick.cs` · Core `BotUnstick`): 4초 밀어도 1 m 안이면 물러나기 → 한쪽 → 반대쪽 → 12초 다른 길 방식 → 사람의 R(`StuckWatch` 규칙 그대로, `SteamPawnRushLink.StepUnstuck`이 판정). 20초 넘게 앞으로 못 가면 길 찾기 방식을 12초씩 번갈아. 줄 · 배 · 밧줄 · 미니게임 · 승급 발판에서는 안 함. `-botNoUnstick`으로 끔. 숫자는 재 보지 않은 첫 값이다.
- 방장 PC의 봇 비용 재기(R1128, JY): `Player.log`에 10초마다 `[BotPlay] host cost (R1128)`, 0.1초 넘는 프레임마다 `host slow frame`. Steam 없이: `ChessFight.exe -botMatch pawnrush -botMatches 1 -botSeed <씨앗> -botTeamSize 3 -botRealtime -botMaxMatchSeconds 900 -botBrain route -botHostBench 240 -botWayPartial -botSeat W1 -botRecord 0 -noPlayRecord -botOnlineClock -botOut <폴더> -logFile <폴더>\player.log`.
- 물리 담당이 바뀌면 새 PC가 두뇌를 새로 만든다(기억 · 경기 시계는 그 자리부터).
- JY 문서와 다른 점: 소드 파이트 위치(위 표), 랭킹 파일엔 봇 처리가 이미 있음(R745), "성격 4가지"는 소드 파이트 놀이 유형 7가지로 바뀜.
- `bot-cloud`를 main에 맞출 때 main의 BotPlay 변경(방장 모드 · 자리별 성격 `BotSeatTypes` · `HostTypes` · `FromText` · `BotPlayLog.Off` · `ForHost` · 호스트 기본 인자 · `Rescue` 막기 · `Boot` 첫 줄 · R1125 `SwordHostBots.PlayOf`와 `HostedBots`의 `MatchBotBrains.SwordPlayOf`)을 지킨다. 봇 걸음을 바꾸면 `PawnRushBotRunner.Update`와 `HostedUpdate`를 함께 고친다.
- 팀 확인 순서: [VALIDATION R1124](VALIDATION.md).
