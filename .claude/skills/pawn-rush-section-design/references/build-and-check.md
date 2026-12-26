# 회색 상자 짓기 · 점검 · 마감

설계서에 "이 구성으로 진행"을 받은 뒤의 일이다. 본보기 코드: 대연회장(`GrandBanquetHallBuilder` + `.Course`, `BanquetMovers`, `BanquetDevices`, `BanquetLooseChandeliers`, 점검 `GrandBanquetHallValidation`)과 룩 성벽길(`RookRampartBuilder` + `.Devices` + `.Course`, `RookRampartMovers`, 점검 `RookRampartValidation`).

## 이름 짓기

장소의 영어 이름 하나를 정해 네 가지 꼴로 쓴다. 장소 문서에 영어 이름이 없으면 뜻을 그대로 옮기고(왕궁 주방 → Royal Kitchen), 처음 쓸 때 사용자에게 한 번 알린다.

| 어디에 | 꼴 | 본보기(대연회장) | 본보기(룩 성벽길) |
| --- | --- | --- | --- |
| 프리팹 · 클래스 | 붙여 쓴 대문자 꼴 | `Mid_2-4_GrandBanquetHall`, `GrandBanquetHallBuilder` | `Early_1-5_RookRampart`, `RookRampartBuilder` |
| `ArtSource/PawnRush/` 폴더 | 붙여 쓴 대문자 꼴(짧게) | `BanquetHall/` | `RookRampart/` |
| 그 폴더의 스크립트 · 자료 | 짧은 소문자 낱말 + `_` | `banquet_layout.py`, `banquet_options_sketch.py` | `rampart_layout.py` |
| `Docs/PawnRush/` 문서 | `PAWN_RUSH_` + 대문자와 밑줄 | `PAWN_RUSH_BANQUET_HALL_DESIGN_v0.4.md` | `PAWN_RUSH_ROOK_RAMPART_DESIGN_v0.1.md` |
| 그림 | `Docs/PawnRush/Mockups/R<번호>_<대문자 꼴>….svg` | `R805_BanquetHall_Options.svg` | `R843_RookRampart.svg` |

프리팹 이름 앞의 칸과 번호(`Early_1-5`, `Mid_2-4`, `Late_3-2`)는 `existing-sections.md`의 규칙으로 정한다.

## 프리팹과 빌더

- 프리팹은 **뿌리만** 있다: `Assets/Prefabs/PawnRushSections/<칸>_<번호>_<이름>.prefab`(예: `Mid_2-4_GrandBanquetHall`, `Early_1-5_RookRampart`)에 `PawnRushSection`과 `<이름>Section`만. Play 때 `<이름>Section.Awake`가 `<이름>Builder.Build`를 불러 `Content`를 코드로 짓는다. 프리팹의 `exit` 값은 빌더가 정한 출구와 같게 적어 둔다(크기를 바꾸면 같이 고친다 — R866에서 빠뜨릴 뻔했다).
- 처음에는 `Assets/Settings/PawnRushSections.asset`의 그 칸 `drafts`에 넣는다. 판은 뽑지 않고, **ChessFight → Pawn Rush → Open Course Prefab Test**에서 숫자로 열린다(번호가 하나씩 밀리는 것을 문서에 적는다).
- 빌더는 `static partial class`. 맨 위에 **모든 숫자를 상수로**(배치 스크립트 `…_layout.py`의 짝), 그 밑에 장소의 부분마다 함수 하나. 좌표는 구간 틀(x 동쪽, y 높이, z 북쪽 = 들어가는 방향, 입구가 원점).
- 모양은 `YardKit.Box / Cylinder / Ball / Slab / Cone`과 `CourseBuilder`의 `b.Box / b.Group / b.Trigger<T> / b.Checkpoint / b.Ramp`. 충돌의 종류: `Solid.None`(그림) · `Solid`(잡히고 설 수 있음) · `NoClimb`(못 잡는 면) · `GrabOnly`.
- **색이 말이다**(`RoyalClockTowerLook`): 주황 = 잡고 오르는 면, 청회색 = 못 잡는 면, 보라 = 움직이며 실어 가는 것, 초록 = 서서 쉬는 곳, 빨강 = 신호(곧 일어날 일), 회색 = 바닥. 떨어지면 끝나는 바닥은 짙게. 사람과 소품은 충돌 없는 그림. 설계서의 '회색 상자' 절에 이 뜻을 적는다.
- 회색 상자라도 **모양은 그 물건답게**: "샹들리에가 샹들리에처럼 안생겼어. 그레이박스라도 모델링과 텍스쳐를 입히는데 기본이 되는 모양이기 때문에 확실하게 생겨야 해."

## 구간이 갖춰야 하는 것 (`.Course.cs`)

| 무엇 | 어떻게 | 조심할 것 |
| --- | --- | --- |
| 입구 · 출구 · 비트 | `PawnRushSection.Describe(id, 이름, SlotKind.Obstacle, entry, exit, exitYaw, Beats())` | 비트 상자는 먼저 맞는 것이 이긴다 — 좁은 것부터 |
| 체크포인트 | `b.Checkpoint(번호, 자리, 가는 방향, 자리 폭)` + `CourseBuilder.CheckpointBox` | 혼자 시험할 때 다시 태어나는 자리는 상자 바닥의 한가운데다 — 상자를 층 전체로 넓히면 기둥이나 분수 속에 박힌다(R825). 실패가 잦은 자리 **바로 앞**에 둔다 |
| 떨어지면 끝나는 곳 | `b.Trigger<KillVolume>` | 8 m 넘게 떨어지면 저절로 마지막 체크포인트(`FallDistanceRespawn`)이므로, 그보다 낮게 떨어져 길을 건너뛰게 되는 곳에만 따로 둔다 |
| 진행 경로 | `ProgressPath.Configure(점들, 점들, 비트 이름들)` | 한 줄. 탈것은 그 시계 함수의 자리를 따라 |
| 뜻한 틈 | `IntendedGap.Configure(크기, 까닭)` | 일부러 바닥이 없는 곳(타는 곳, 뛰어 붙는 곳)을 구간 검사에서 빼 준다 |
| 길 표시 | 빨간 카펫 + 금 화살표, `Look.Sign` | 표지는 다음에 할 일부터 말하고 다가오는 쪽을 본다 |

## 움직이는 것

- 움직이는 장치는 **공유 시계의 순수한 함수**다(`Obstacle`을 이어받아 `Evaluate(time)`; `ObstacleClock.Now`). 모든 PC가 같은 자리에서 보고, 보내는 것이 없다. 시계 함수들은 `<이름>Times` 같은 정적 클래스 하나에 모으고(배치 스크립트의 함수와 짝), 편집 모드 사진을 위해 `Preview(t)`로 그 시각의 자세를 놓을 수 있게 한다.
- 폰이 밟거나 타서 바뀌는 것(깨지는 유리, 풀리는 샹들리에)은 시계가 아니라 상태다: 캐릭터를 계산하는 PC만 판정하고(`ObstacleClock.Authority`), `ISectionNetPart`로 고정된 바이트 수의 상태를 보낸다. 판마다 달라지는 것은 `ISectionPart.OnSection`에서 구간의 씨앗으로.
- 움직이는 면에 매달린 폰은 실려 간다(`IMovingSurface`, `RagdollPawn.RideWall`). 줄은 `RopeLine`.
- **매달린 폰을 떨어뜨리려면** 면을 못 잡게 하는 것만으로는 안 된다(손으로 잡은 채 남는다). `IHitReceiver.ApplyHit(밀기, 넘어짐 초, 0, dropFromWallOrRide: true)`. 캐릭터를 계산하는 PC에서만.
- 오르기의 규칙을 기하에 먼저 대 본다: 55°보다 가파른 면만 잡힌다; 면의 꼭대기를 넘을 때는 꼭대기에서 0.63 m 안쪽에 올라선다(`RagdollPawn.TryStartTopOut`) — 그 자리가 벽 속이거나 구멍이면 넘지 못한다(성벽길의 턱 깊이, 공성탑의 구멍 자리).

## 점검 — 프로젝트 사본에서

사용자의 Unity가 원본을 열고 있을 수 있으므로 **사본**에서 배치 모드로 돌린다. 구간마다 실행 스크립트를 하나 둔다 — 본보기 `Tools/Run-RookRampart.ps1`, `Tools/Run-GrandBanquetHall.ps1`(사본을 만들거나 맞추고, 검사를 돌리고, 결과 글을 보여 준다).

1. **복사**: `robocopy`로 프로젝트를 짧은 경로에(Library의 경로가 길다). 처음에는 Library까지(다시 임포트하지 않게), 다시 맞출 때는 Library를 빼고. `.git` · `Temp` · `Logs` · `obj` · `.vs`는 뺀다 — `/XD`에 `Build` · `Tests` 같은 흔한 이름을 이름만으로 주면 Library 속 패키지의 같은 이름 폴더까지 빠져 사본이 컴파일되지 않으니, 그런 것은 맨 위 폴더의 전체 경로로 준다. 복사한 Library에 남은 `ilpp.pid` · `EditorInstance.json` · `*-lock`은 지운다.
2. **실행**: `"C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe" -batchmode -projectPath <사본> -executeMethod ChessFight.PawnRush.Editor.<이름>Validation.RunBatch -logFile <파일>`. 사진을 찍으므로 `-nographics`를 붙이지 않는다. Play 모드까지 가는 검사(`RunPlayBatch`)는 끝나면 스스로 나가므로 `-quit`도 붙이지 않는다. 결과는 `<사본>/Logs/<이름>Validation/`의 글과 사진.
3. 코드를 고칠 때마다 사본을 다시 맞추고 다시 돌린다. Unity에 넣기 전에 바깥에서 먼저 컴파일해 보면(`Tools/Test-NetworkCompile.ps1 -SteamRuntimeSources <Runtime 경로>`, `HANDOFF.md` §8) 오타 하나에 한 번 도는 2 ~ 3분을 버리지 않는다.
4. 결과 글과 사진을 읽고, 사진 몇 장을 사용자에게 먼저 보낸다.
5. 임시 경로에 만든 사본은 끝나면 지운다: `cmd /c rmdir /s /q "\\?\<사본의 전체 경로>"`(Library의 긴 경로 때문에 다른 방법은 반쯤 남긴다). 그 사본을 연 Unity가 남아 있으면 그 프로세스만 끝낸다 — 사용자의 Unity는 건드리지 않는다.

점검에 넣는 것(구간마다 `<이름>Validation`):

- **편집 모드**: 빌더로 지은 뒤 `SectionValidator.Run`(오류 0 — 아래 표), 있는 것의 개수, 잡혀야 하는 면과 잡히면 안 되는 면마다 광선 하나, 오르막마다 '넘어 올라서는 자리'가 맞는 바닥인지, 시계 함수가 설계의 시각에 설계의 자리인지, 길이 지나는 곳에 바닥이 있는지(벽이 만나는 틈).
- **Play 13 ~ 14초**: 움직이는 것이 전부 kinematic이고 시계가 놓는 자리에 있는지, 오류 0.
- **대역**: 폰 없이도 "떨어뜨린다 · 실어 간다"를 볼 수 있다 — 몸(콜라이더)이 있고 `ILaunchable` / `ICharacterDriver`와 `IHitReceiver`를 가진 작은 물체를 장치에 붙여, 떨어져야 할 때 '놓기'를 받는지, 받으면 안 되는 자리에서는 안 받는지 센다(`RookRampartPlayCheck.ShakeProbe`, `GrandBanquetHallValidation.RideProbe`).
- **사진**: 전체(위 · 비스듬히), 비트마다 한 장(장치가 일하는 시각에), 폰의 눈높이에서 한 장(크기감), 길이 보이는지 한 장. 그리고 **구간이 시작하는 자리마다 게임 카메라 사진**(`ChessFight > Development > Graphics > Pictures of the sections (Play)`, `GfxShots.cs` — 폰 뒤 6 m, 15° 내려다보기, 시야 60°)으로 앞으로 갈 40 m 중 보이는 길(평균 70 % 이상)과 앞이 10 m도 안 보이는 자리(15 % 이하)를 잰다(12-18 분석의 방법, `Docs/PawnRush/PAWN_RUSH_PATH_VISIBILITY_2026-12-18.md`).

`SectionValidator.Run`이 보는 것:

| # | 검사 |
| --- | --- |
| 1 | 장애물 묶음(`ObstacleSpan`)이 걸을 수 있는 폭 전체를 덮는가 |
| 2 | `ProgressPath`가 있고, 두 팀의 길이가 0.1 m 안에서 같고, `IntendedGap` 밖에 1.5 m 넘는 틈이 없는가 |
| 3 | 체크포인트의 되살아나는 자리(팀마다 여섯, 2 m 간격)마다 발밑에 바닥이 있는가 |
| 4 | 못 잡는 면의 재질 ⇔ `NoClimbSurface`가 짝이 맞는가 |
| 5 | `KillVolume`이 있고 입구와 출구에 바닥이 있는가 |

**사진은 사용자에게 보여 주려고 찍는다.** 저장소에는 설계서가 링크하는 몇 장만 둔다(`Docs/PawnRush/Checks/R<번호>_<이름>/`, 결과 글과 함께) — 2026-11-30에 프로젝트를 14.7 GB에서 5.9 GB로 줄이면서 옛 검사 캡처와 흐름 영상을 지웠다(R961). 영상과 나머지 사진은 사용자에게 보내고, 스크립트로 다시 만들 수 있게만 해 둔다.

자동 점검이 말해 주지 않는 것 — 사람이 달려 봐야 아는 것 — 은 설계서의 "회색 상자에서 가장 먼저 볼 것"과 `Docs/Network/VALIDATION.md`의 표로 사용자에게 넘긴다.

## 마감 (`HANDOFF.md` §8)

- 번호: 다른 세션이 요청 번호를 먼저 쓰는 일이 잦다. 문서를 쓰기 직전에 `git fetch` 하고 `HANDOFF.md` §0 맨 위를 다시 본다. 네 기록 문서(`HANDOFF.md` · `REQUIREMENTS.md` · `HISTORY.md` · `VALIDATION.md`)는 맨 나중에, 번호를 인자로 받아 다시 돌릴 수 있는 스크립트로 쓴다 — 쓰는 사이에 번호를 뺏기면 번호만 바꿔 다시 돌린다.
- 작업 폴더에 다른 사람이 고치던 파일이 있을 수 있다. 이 작업이 만든 파일만 경로를 하나씩 적어 올린다(`git add -A`를 쓰지 않는다).
- 고칠 문서: 설계서(새 절), `Docs/PawnRush/README.md`와 `PAWN_RUSH_SECTIONS.md`, `HANDOFF.md`(§0 맨 위 기록 · §6의 그 구간 줄 · 다음 번호), `Docs/Project/REQUIREMENTS.md`(사용자의 말 그대로), `Docs/Project/HISTORY.md`, `Docs/Network/VALIDATION.md`(사용자가 볼 것 표 — 전부 '미확인'으로 시작), 쉬운 길을 지었으면 `PAWN_RUSH_RELIEF_WAYS.md`. 새 함정을 밟았으면 `Docs/Environment/PITFALLS.md`.
- **사용자가 Unity나 Steam에서 본 것만 '확인'이라고 적는다.** 자동 점검 통과는 "사람이 달려 본 적 없다"와 함께 적는다.
- `Tools/Test-NetworkCore.ps1`을 돌리고, 이 작업이 건드린 파일만 골라 커밋(메시지는 영어), `main`에 푸시.
- 이 PC의 도구: PATH에 python이 없으니 Blender에 든 것을 쓴다(`references/visuals.md`의 경로). 새 파일의 `.meta`는 `Tools/Generators/mkmeta.py`. 작업 폴더의 `.cs`와 문서는 줄 끝이 CRLF다 — Git Bash의 `sed -i`는 CR을 지우므로 쓰지 않는다.
- 사용자의 새 피드백을 이 스킬에 옮긴다(`SKILL.md`의 '이 스킬을 고칠 때'). 구간을 새로 지었거나 뼈대 · 대표 장치를 바꿨으면 `existing-sections.md`의 줄도 고친다.
- 회색 상자를 고쳐 설계서의 숫자와 달라졌으면 설계서 맨 위에 새 절로 적고(어느 절이 맞는지의 순서도), 배치 스크립트와 그 그림이 낡았으면 낡았다고 적는다 — 지은 뒤에는 빌더의 상수가 기준이다.
