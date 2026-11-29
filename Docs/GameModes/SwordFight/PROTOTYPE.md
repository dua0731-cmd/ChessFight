# 소드 파이트 프로토타입 — 떨어뜨리고 빼앗기 (R149)

| 항목 | 내용 |
|---|---|
| 기준 문서 | [명세 v1.0 원문](PROTOTYPE_SPEC_v1.0.md) (사용자 10-21). 이 문서와 다른 문서가 다르면 **명세가 이긴다** |
| 상태 | **코드·Core 시험·컴파일까지.** Unity·Steam에서 사람이 본 것은 없다 → [VALIDATION R149 표](../../Network/VALIDATION.md) |
| 씬 | `Assets/Scenes/SwordFight.unity`(로비에서 소드 파이트를 고르면 들어가는 경기 씬). 에디터에서 이 씬을 바로 Play하면 혼자 + 더미 3명으로 같은 경기 |
| 연출 (R150) | 경기장·애니메이션·HUD는 시연 HTML을 따름 → [DEMO](DEMO.md) |
| 스킬 시험 씬 | `SkillTest/SwordFight_SkillTest`는 **예전 그대로**(시험 쿨 2초, 킹 F가 스킬도 막음, 폰 스킬 없음) |

## 1. 작업 전 저장소 확인 (명세 §2)

| # | 확인 | 결과 |
|---|---|---|
| 1 | 스킬 브랜치 | R124·R147에서 `skill-network-test`(bold-johnson 포함)가 이미 `main`에 합쳐져 있음. F·E 스킬 10종(`RagdollLab/SwordFightSkills/`)과 온라인(`LabNetLink.Sword.cs`, `Core/SwordSkillSync.cs`)이 `main`에 있다. 따로 합칠 것 없음 |
| 2 | 기존 경기 | `SwordFightGame`(장외 = 골반 −3 m, 3초 부활, 1.25초 보호, `Core/SwordFightRules` 점수) + 로비 연결 `SteamSwordFightLink`(스킬 없음, 채널 33). **확장**: 같은 `SwordFightGame`에 `SwordFightMatch`를 붙이고, 로비 연결은 스킬까지 나르는 `LabNetLink`로 바꿈(아래 §3) |
| 3 | 칼 | 클릭 베기(`SwordFightPawn.Click.cs`, 0.16/0.2/0.34초, 3.4+1.05 m/s, 0.65초) + 물리 드래그(F6). 경기에서는 **클릭 베기로 고정, F6 끔**, 드래그 코드는 그대로 |
| 4 | 다이빙·잡기·벽타기 | 소드 파이트 칼(`SwordFightPawn.SetInput`)은 원래 이동·점프·질주·조준만 래그돌에 넘겨서 이 셋이 이미 안 켜진다. 폰 러쉬 쪽 코드는 안 건드림 |
| 5 | 폰 러쉬 폰 스킬 | `RagdollPawn.PawnRushSkills`(폰 러쉬 수치·시험장에 묶임). 그대로 쓰지 않고 소드 파이트 스킬에 폰 F를 새로 넣음(`SwordFightSkills.Match.cs`, 명세 §7.2 값). 둘째 걸음 유도는 없음 |
| 6 | 피격 계약 | 게임 모드 규칙은 Core(`SwordMatchRules`, Unity·래그돌 모름). Unity 쪽은 기존처럼 RagdollLab 어셈블리 안(`SwordFightGame`이 원래 거기 있음) |

## 2. 무엇이 어디에

| 명세 | 구현 |
|---|---|
<<<<<<< HEAD
| §4 상태 기계 | `Core/SwordMatch.cs` `SwordMatchRules`: Pick 15초 → Countdown 3초 → Playing 4:00 / 10점 → SuddenDeath(다음 1점, 60초 넘으면 무승부) → Result. 방장만 진행, 수치는 `SwordMatchSettings` 한 곳 |
| §5 경기장 | 판 8×8, 칸 2 m(한 팀 4명 이상이면 2.5 m) — 씬의 바닥 상자를 Play 때 키우고 `ChessFight/Skill Ground` 체스판 셰이더를 입힘(`SwordFightMatch.Board.cs`). 출발 칸 = 1·2랭크(흑 7·8) 가운데부터 한 명씩(`SwordBoard.StartCell`). 부활 칸 = 2·3랭크, 1.2 m 비어 있고 가장 가까운 적이 가장 먼 칸(`ChooseSpawn`) |
| §6 조작 | F 기물 스킬(조준형은 좌클릭 발동, 우클릭/F 취소), E 가장자리 스킬, 좌클릭 클릭 베기. 고르기 화면에서 1~5·클릭 |
=======
| §4 상태 기계 | (R624) **로비 경기는 입장 화면에서 기물을 고른다**(`Game/LoadingScreenView.SwordPick.cs`: ① 매칭 완료 3초 → ② 기물을 선택하십시오 15초 → ③ 우리 팀이 선택한 기물 3초 → ④ A 갈라지는 결투 3.5초, Core `SwordPickDraft`, [P50](../../Project/DECISIONS.md)) — 씬의 Pick은 공유 시작 시각까지 멈췄다가 그 기물로 바로 Countdown(`SwordFightMatch.PresetPicks`), 아래 카드는 오프라인 · 랩 · 스킬 시험 장면에서만. `Core/SwordMatch.cs` `SwordMatchRules`: Pick 15초 → Countdown 3초 → Playing 4:00 / 10점 → SuddenDeath(다음 1점, 60초 넘으면 무승부) → Result. 방장만 진행, 수치는 `SwordMatchSettings` 한 곳 |
| §5 경기장 | 판 8×8, 칸 2 m(한 팀 4명 이상이면 2.5 m) — 씬의 바닥 상자를 Play 때 키우고 `ChessFight/Skill Ground` 체스판 셰이더를 입힘(`SwordFightMatch.Board.cs`). 출발 칸 = 1·2랭크(흑 7·8) 가운데부터 한 명씩(`SwordBoard.StartCell`). 부활 칸 = 2·3랭크, 1.2 m 비어 있고 가장 가까운 적이 가장 먼 칸(`ChooseSpawn`) |
| §6 조작 | F 기물 스킬(조준형은 F 조준 → F 한 번 더 발동, 좌·우클릭 취소 — R702), E 가장자리 스킬, 좌클릭 클릭 베기. 고르기 화면에서 1~5·클릭 |
>>>>>>> main
| §7.1 칼 | 기존 클릭 베기 그대로(README 값). 판정은 기존 칼 캡슐(명세의 "원뿔 ±45°·1.45 m"와 모양이 다름 → §5 미정) |
| §7.2 폰 F | `SwordFightSkills.Match.cs`: 1.5 m/0.2초 ×2, 간격 0.22초, 둘째 걸음은 그때 누른 방향, 0.84 m 안의 적: 25~75° 넘어뜨림(4.5+1.2 m/s), 25° 미만 둘 다 2 m/s 튕김·폰 휘청·남은 걸음 취소, 쿨 5초 |
| §7.3 기물 F·E | 기획 쿨(F 8/8/7/8/7, E 20/15/18/18/16 — `SwordFightMatch.skills/edge`, `testCooldown = 0`). 시작 때 F·E 준비, 빼앗은 기물 F 준비·E 절반, 부활 폰 F 준비. **킹 F는 칼만 받아냄**(`GuardTakesSwordOnly`) |
| §8 장외·점수·빼앗기·부활 | `SwordMatchRules.RingOut`: 상대 +1 → 공로자(3초 안의 마지막 적: 칼·F·E·폰 걸음·룩 붕괴) → 빼앗기(공로자가 그 순간 폰이고 떨어진 말이 폰이 아니면) → 3초 대기 → 킬 피드. 부활 때 장외 플래그 초기화(`TryRespawn`), 늘 폰, 1.25초 보호(깜빡임), 공격하면 보호 끝 |
| §9 판 축소 | `SwordGhosts.Plan(seed)`: 2:00 룩 한 줄 6칸, 2:30 비숍 대각선 4칸, 3:00 나이트 L자 3칸, 3:30 퀸 가장자리 28칸. 1.5초 빨갛게 깜빡임 + 반투명 유령 기물이 칸을 따라 지나감 → 칸이 떨어지고 다시 안 생김(`SwordFightEdgeFloor.Erase`). 20번 다시 뽑기·연결 검사·부활 칸 2개. 퀸 뒤 부활 칸은 자기 진영 안쪽 칸 |
| §10 네트워크 | 로비 경기 = `LabNetLink`(스킬 시험 씬 온라인과 같은 방장 판정·스킬 상태·순간 신호) + 새 운반자 `RagdollLabSteam/SteamMatchLabLink`(로비의 세션 그대로, 채널 35, 팀 = 방 자리). 경기 상태(단계·시계·씨앗값·점수·말마다 기물·생존·E 준비·부활 칸·킬 피드 6줄)는 글자로 0.1초마다(`SwordMatchWire`, `TypeMatch`). 판 축소는 씨앗값과 시계로 각 PC가 계산. 방장 이전 때 새 방장이 마지막 상태에서 이어감. 프로토콜 **v23** |
| §11 HUD | `SwordFightMatch.Hud.cs`(IMGUI): 위 가운데 점수·남은 시간(30초부터 빨강, 10초부터 초마다 소리)·양 팀 기물(떨어지면 흐림), 머리 위 이름·기물·금색 E, "장외! +1" 도장·킬 피드, "빼앗음! ○○" + 금색 빛기둥 0.8초, 부활 칸 빛 고리 0.8초, 고르기 카드, 3·2·1, 결과(승패·점수·팀별 장외·빼앗기, 로비로) |
| 기물 고르기 카드 (10-30, R239) | 사용자 시안 "기물 고르기 A"([캔버스](https://claude.ai/artifact/GA6MaACNmS8iCFmLj5StYu)): 어두운 유리 패널, 제목 "시작 기물 고르기" + 오른쪽 금색 원 안의 남은 초 + 줄어드는 막대, 어두운 카드 5장(마우스를 올리면 금 테두리로 떠오름, 왼쪽 위 번호, F·E는 작은 키캡 + 스킬 이름, 팀원이 고른 카드는 흐리게 "이름 고름"), 아래 "우리 팀" 칩(나 먼저, 고른 기물 · 고르는 중) + 오른쪽 안내. **고르는 법(10-30 사용자 "마우스를 누르면 바로 시작 하지 말고 더블클릭으로 하거나 마우스 한 번 터치 후 엔터 키로")**: 클릭 · 1~5는 선택만(카드가 떠오르고 "Enter · 더블클릭으로 확정"), Enter나 더블클릭이 확정(`pickChosen`, `PickKeys`), 마우스만 올린 카드는 금 테두리만. `DrawPick` · `SkillLine` · `TeamChip` |
| §12 디버그 | `SwordFightMatch.Dev.cs`(개발 빌드·에디터만, 방장에서): F7 보는 적을 판 밖으로(공로자 = 나), F8 내 기물 순환(폰 포함), F9 시계 1:55, F10 쿨 초기화, F11 정지 더미(누를 때마다 다음 기물), F12 판정 표시(칼 원뿔·장외 선·"떨어지기 시작") |
| 로비 | 공개 소드 파이트 방도 3 대 3부터 방장 "게임 시작"(R148 규칙을 소드 파이트에도), 모드 카드 "3 VS 3 · 떨어뜨리고 빼앗기", 로딩 화면 문구 |

## 3. 바뀐 공용 코드

- `SwordFightEdgeFloor`: 지워진 칸 `Erased`(영구 구멍), 가장자리 계산을 일반화(구멍 둘이 붙어도 가짜 가장자리 없음), 지워진 칸과 겹친 룩 덩어리는 다시 안 솟음(§7.4-5), `KnockedLoose` 알림, `Platform`·`Refind`.
- `SwordFightSkills`: 경기에서만 켜는 두 스위치(`GuardTakesSwordOnly`, `PawnSteps`), 입력 잠금, 공격 시 보호 해제, 순간 신호 `PawnStep`·`PawnHit`·`PawnBounce`(목록 끝).
- `SwordFightPawn`: `Struck` 알림(칼이 넘어뜨림), `EndProtection`, 입력 잠금.
- `SwordFightGame`: `Match`, `InputLocked`, `PieceRequest`, `KeysFree`, 출발 칸을 경기에서 받음, 경기가 있으면 예전 점수 단계(`StepRound`)·HUD·F6 끔.
- `LabNetLink`: `RealMatch`(F3 패널·F12 지연·F5 팀 섞기 없음, 팀 = 자리, 봇은 서 있는 더미), `PieceRequest`로 고르기를 경기에 넘김, 경기 상태 글자 송수신, `ReportMatchOver` → `SteamSession.EndMatch`.
- `SteamSwordFightLink`: 경기 씬이 프로토타입이면 자신 대신 `SteamMatchLabLink`를 붙임(예전 코드는 남김).

## 4. 완료 기준 (명세 §13) — 모두 Unity 미확인

| 단계 | 기준 | 상태 |
|---|---|---|
| 1 | 폰 러쉬·소드 파이트 둘 다 실행, 폰 러쉬 벽타기 정상 | 폰 러쉬 코드는 안 바뀜. 미확인 |
| 2 | F7로 10점 → Result, 부활은 늘 폰, 장외마다 1점 | Core 시험 통과(`Sword Fight prototype: pick…`), Unity 미확인 |
| 3 | F8로 폰 → F7로 적 나이트 → 나이트가 됨, 폰이 아니면 안 바뀜 | Core 시험 통과(`…a pawn steals…`), Unity 미확인 |
| 4 | F9 뒤 2:00에 룩 줄이 사라짐, 20 시드에 섬 없음 | 20 시드 Core 시험 통과(`Sword Fight board…`), Unity 미확인 |
| 5 | 2명 접속에서 점수·기물·판 축소·E 표시가 같음 | 미확인 |
| 6 | 처음 보는 사람이 점수·빼앗기를 이해 | 미확인 |

## 5. 미정 · 구현하며 정한 가장 단순한 쪽 (명세 §14에 덧붙임)

명세의 기본값은 그대로: 룩 자기 붕괴 장외도 상대 1점, 서든데스 60초 뒤 무승부, 빼앗기 중복 허용, 나이트 E 16초, 4 대 4 이상 2.5 m.

- **퀸(3:30) 뒤에도 섬이 없게**: 2:00~3:00의 무작위 위치는 그 순간뿐 아니라 "퀸이 가장자리를 지운 뒤"에도 연결·부활 칸 2개를 지키는지 같이 검사한다. 그래서 룩 줄은 사실상 가장자리 쪽 두 줄(1·2·7·8랭크/파일)에만 나온다(가운데 줄을 지우면 퀸 뒤 판이 둘로 갈라짐).
- 비숍·나이트가 20번 안에 못 뽑혀 건너뛰는 경우: 시드 1000개 중 비숍 약 2%, 나이트 약 1%.
- 칼 판정: 명세 §7.1의 "원뿔 ±45°·1.45 m·가장 가까운 1명" 대신 기존 칼 캡슐(맞은 사람 모두, 한 번 휘두를 때 한 명당 1번) — 명세가 "README 값이 맞다"고 해서. F12 원뿔은 참고 그림.
- 공로자: "스킬로 날아온 몸에 맞음"(다른 말에 부딪힘)은 아직 안 셈. 칼·F·E·폰 걸음·룩 붕괴만.
- 고르기: 한 번 누르면 확정(바꾸기 없음).
- 부활 보호의 "반투명"은 깜빡임으로 대신.
- 머리 위·위 가운데 기물 표시는 글자(킹·퀸…). 아이콘은 미술 단계.
- 부활 칸: 판 축소 전 자기 2·3랭크 16칸, 퀸 뒤 자기 진영 2~4랭크의 b~g.
- 폰 휘청 0.3초 = 래그돌의 짧은 휘청(넘어짐 0초)으로. 둘째 걸음 유도 없음.
- 킹 밀림: 기존 기물 무게(킹 3 → 1/3)를 그대로 씀(명세 40%와 조금 다름).
- F11 더미는 온라인이면 방장 화면에만 보인다(방 명단에 없어서).
- F12 스킬 범위 표시는 아직 없음.
- 온라인 E 슬로 0.3초는 R121처럼 짧은 멈춤 + 화면 당김(스킬 시험 씬과 같음). 결과 1.5초 슬로는 방장 물리를 늦춰 모두에게 보임.
- 소리: 마지막 10초 초읽기는 합성한 짧은 삐 소리.
<<<<<<< HEAD
=======

## 실제 경기 퇴장 시 옛 선택 화면 재등장 방지 (R629, 2026-11-13)

`RagdollLab/Net/LabNetLink.Sword.cs`의 `SwordExit`는 랩 시험방을 나가면 원래 오프라인 연습을 다시 만든다. 이 처리가 로비 경기(`SteamMatchLabLink.RealMatch`)에도 적용돼, `PresetPicks`가 지워지고 새 15초 Pick과 오프라인 더미가 로비 복귀 직전에 표시됐다.

실제 경기는 공통 네트워크/기물 정리 뒤 `SwordFightMatch`와 `SwordFightGame`을 비활성화하고, 로비가 열릴 때까지 HUD/시뮬레이션을 멈춘다. `ResetRound`·`SpawnOffline`과 입장 선택 설정 초기화는 시험방 복귀에만 실행한다. 실제 로비 복귀·세션 취소/탈주 기록은 기존 흐름을 사용한다. 입장 화면의 새 선택과 프로토콜은 바뀌지 않는다.

Core 192·모의 세션 81·전체 Unity DLL 컴파일·Unity 오류 0. Unity에서 실제 오프라인 SwordFight 경기 객체에 비활성 운반자의 생산용 `SwordExit`를 호출해 4건 통과: 시험방 4명 복구, 실제 경기 HUD/더미 재생성 없음, 두 번 호출해도 없음, 후속 프레임에도 없음(`Temp/SwordExit/runtime-result.txt`). Steam 세션 가입·나가기 메뉴 클릭은 하지 않았다. 사용자 재확인 전, 커밋·푸시하지 않음.

> R630(2026-11-13): 사용자 요청으로 이 채팅의 R626~R629 변경과 관련 문서를 main 커밋·푸시 대상으로 전환했다. 경량화 작업은 제외하며, 사용자 실기 확인은 여전히 대기다.

## 처음 고른 기물로 부활 · 폰 빼앗기 삭제 (R640, 2026-11-14)

승규 님 팀 시험 뒤: "떨어져도 처음 고른 기물 되살아나게 폰 뺴앗기 규칙은 빼줘"([SF6](../../Project/DECISIONS.md)). 명세 §3.3 · §8.3 · §8.4의 "폰으로 부활"과 "빼앗기"를 대신한다.

| | 지금 |
|---|---|
| 부활 | 3초 뒤 처음 고른 기물로(`SwordMatchRules.TryRespawn` · `Adopt`은 기물을 안 바꿈, `SwordFightMatch.Respawn`은 규칙의 기물을 입힘). 부활 칸 · 1.25초 보호는 그대로 |
| 빼앗기 | 없음(`RingOut`). `SwordRingOut.Stole` · 킬 피드 `Stolen`(255) · `Steals`는 늘 비어 있고 글자 형식은 그대로라 프로토콜 그대로 |
| 쿨 | 떨어진 동안에도 F · E 쿨이 줄고(방장, `SwordFightSkills.StepSkills`), 부활 때 다시 채우지 않음(`Ready` 안 부름) |
| 문구 | 결과 화면 '빼앗기' 줄 · 안내, 떨어진 동안 안내, 로비 모드 카드, 로딩 화면 부제 · 안내 · TIP, 매칭 완료 화면 부제에서 빼앗기를 지움. 부제 자리는 비움 |
| 남은 것 | 폰 F(첫 두 걸음) 코드 · F8 개발 키(폰 포함 순환) · 금색 빛기둥 그림 코드는 남지만 경기에서는 안 나옴 |

같은 R640: 결과 화면에서 나간 참가자가 탈주로 셀 수 있던 것(방장만 `SawResult`) → 참가자도 결과 상태 글자를 받으면 `ReportMatchOver`, 결과 뒤 나가기는 `LabNetLink.LeftAfterResult`(탈주 아님). 사용자 확인 전 → [VALIDATION](../../Network/VALIDATION.md) 맨 위.
>>>>>>> main
