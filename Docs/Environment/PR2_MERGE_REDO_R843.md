# pr/2 병합 다시 하기 (R843, 2026-11-29)

pr/2(진호 님 포크, `pulsoop78`)에 main을 합친 두 커밋이 충돌을 풀지 않은 채 올라가 Unity가 열리지 않던 것을 고친 기록이다.
같은 일을 다시 할 때(포크에 main을 또 합칠 때)는 §5부터 본다.

## 1. 증상

- Unity Package Manager: `Error fetching package list (offline)`. `Packages/packages-lock.json`에 `<<<<<<< HEAD` 줄이 있어 JSON이 깨져 있었다.
- 같은 원인으로 **346개 파일, 7,502곳**에 충돌 표시가 커밋되어 있었다: C# 223 · 문서 42 · 프리팹 21 · 재질 21 · `.asset` 17 · 셰이더 8 · 씬 2 · `ProjectSettings/EditorBuildSettings.asset` 등. lock 파일만 고쳐도 다음 화면은 컴파일 오류 수백 개였다.
- 해당 커밋: `06aab11c` "main merge"(부모 = 포크 main `a17fb611` + main `d302d613` R842) → `abeebdcb` "merge2"(파일 611개 추가 · 38개 수정, 충돌 표시는 그대로).

## 2. 원인 세 가지

1. **병합 기준점이 틀렸다.** 포크는 11-08에 upstream main(R506, `98f7e0e3`)을 **커밋 하나로 복사**했다(`b93100f7` "upstream main 브랜치와 병합", 부모가 하나). git은 이 복사를 병합으로 모르므로 공통 조상을 10-06의 R67(`aaf4786f`)로 잡았고, 그 뒤 양쪽이 바꾼 거의 모든 파일이 충돌했다. R506을 기준점으로 주면 충돌은 56개 파일이다.
2. **포크에 LFS 파일 1,512개가 없었다.** 포크 트리에는 R506에 있던 LFS 파일 1,026개(png 607 · fbx 230 · mp3 89 · blend 59 · wav 32 …)와 그 `.meta` 486개가 지워져 있었다(전부 LFS 대상 — 포크가 LFS 내용 없이 작업한 흔적). 그대로 합치면 main에서 모델 · 텍스처 · 소리 1,475개가 사라지고 재질의 텍스처 연결이 풀린다(포크 쪽 `MG_*.mat`이 이미 그렇게 바뀌어 있었다). 이 삭제는 의도한 변경이 아니라고 보고 되돌렸다.
3. **장애물 구조가 갈라져 있었다.** 포크는 10월(10-09 ~ 10-17)에 `Obstacle`을 '시계만 있는 가벼운 기반'으로 바꾸고 원래 것을 `KinematicObstacle`로, `ObstacleMotion`을 추상 기반 + `CourseObstacleMotion`으로, `ObstacleSurface`를 `JumpPad` · `SpinningDisc`로 나누는 등 29개 클래스로 다시 썼다. main은 R506 뒤에 원래 구조 위에 장애물 코드 20여 개(`BanquetMovers` · `ChargingCarriage` · `ConveyorCrate` · `CraneCrate` · `ReliefWay` · `RoyalObservatoryBuilder` …)와 그 프리팹을 더했다. main은 R706(11-18)에서 포크의 서재 코스만 가져오며 "main의 Obstacle · ObstacleMotion은 안 건드린다"고 정했고, 서재 장치용으로 포크 기반 클래스의 사본(`RoyalLibraryObstacle` · `RoyalLibraryMotion`)을 따로 두었다.

## 3. 한 일

- R506을 기준점으로, 포크 트리에 빠진 LFS 파일을 R506에서 되살린 트리와 main을 3-way 병합(`git merge-tree --merge-base=98f7e0e3`). main의 파일은 하나도 빠지지 않는다.
- **공유 파일(main에 있는 파일)은 main 쪽**: 자동 병합으로 포크의 장애물 구조 변경이 섞여 들어간 코드 · 프리팹 · 씬 · 문서 123개를 main 것으로 되돌림. 충돌 19개(작전실 · 서재 장치 · `Obstacle` · `RagdollPawn` · `RagdollDriver` · `SeoungTest_PawnRush.unity` · `WarRoomComplete.prefab` · 문서)도 main 것 — 서재 장치는 R706이 포크 것을 가져와 온라인용으로 고친 상위 버전이다(포크의 마지막 커밋은 11-13, R706은 11-18).
- **예외(포크 것을 얹음):** `ImportedMovingSurface.cs`는 포크판(main은 R506 뒤 안 바꿈; 기존 `Bind` 동작은 같고 `BindDynamic`만 더함 — 체스 타이머가 씀). `WeightedBridge.cs`에 `Size` 속성 한 줄(장애물 연습 씬의 `WeightedBridgePracticeArea`가 씀). `Tests/Network/NetworkCoreTests.cs`(+422줄) · `SessionFlowTests.cs`(+13줄)는 포크의 체스 타이머 테스트만 더해진 것(지운 줄 없음).
- **포크 전용으로 남긴 것:** 체스 타이머 미니게임(`Scenes/ChessTimerMinigame.unity`, `RagdollLab/ChessTimerMinigame*.cs` · `ChessTimerPlate`, Core `ChessTimerProtocol` · `ChessTimerRules` · `ChessWirePuzzle`, `RagdollLabSteam/SteamChessTimerLink`, 편집기 도구, 문서 · PDF · 그림), 장애물 연습 씬(`Scenes/ObstacleRagdollTest.unity`, `ObstacleRagdollTest` · `WeightedBridgePracticeArea` — 이제 main의 장애물 프리팹 01 ~ 15를 씀), `AirVent_Round.prefab` · `WindVolume.mat`, `Resources/RoyalPalace/WarRoomComplete.prefab`, 편집기 도구 `GiantChessCourseTools` · `RoyalPalaceCourseTools`, `Tools/GiantChess` · `Tools/Art` · `Tools/Documents`, 포크 문서, `Assets/_Recovery`(Unity 복구 씬 두 개 — 포크가 커밋한 그대로).
- **뺀 것(사용자 결정 11-29 "빼기"):** 포크의 장애물 재작성 29개 클래스, 그것만 쓰던 윗궁 코스 프리팹 5개(`Resources/RoyalPalace/Courses/3-1 ~ 3-5`), `Scenes/ImportedChessFightMap.unity`(main은 10-08에 지운 씬). 이것들과 맞지 않게 된 포크 Python 테스트 9개 · 하네스 4개(R706 이전 포크판 서재 장치와 뺀 클래스를 기준으로 쓰여 있었음). 통과하는 `test_chess_timer_scene.py` · `test_war_room_complete.py`는 남기고, 뒤의 것이 쓰던 도우미 함수는 `Tests/Gameplay/prefab_yaml.py`로 옮김.
  - 뺀 클래스: `Gameplay/Obstacles/` ContactLaunchPad · KinematicObstacle · KingRushCastleWall · KingRushClockButton · KingRushDrawbridge · KingRushFallingStep · KingRushFerry · KingRushMace · KingRushOrbitPawn · KingRushPortcullis · KingRushRollingHead · KingRushSweepingHand · SpringLaunchPad, `Gameplay/ImportedObstacles/` ChessClockGate · ChessClockHand · CommandPointerSweep · ConveyorChessboard · CourseObstacleMotion · DualApprovalGate · JumpPad · ReciprocatingPusher · RisingFallingTiles · RollingMapBridge · RotatingHammer · RoyalDrawbridgeLeaf · SlidingWall · SpinningDisc · TacticalMapBarrage · TroopFormationSlide.
  - 되살리기: 모두 포크 main `a17fb611`에 그대로 있다. 예) `git checkout a17fb611 -- Assets/Resources/RoyalPalace/Courses` (단, 클래스들은 지금 main 구조와 컴파일되지 않으므로 R706처럼 기반 클래스 사본 위로 옮겨야 한다).
- 포크가 바꿨던 공유 문서(HANDOFF · REQUIREMENTS · HISTORY · VALIDATION · OBSTACLES 등)의 포크판은 `git show a17fb611:<경로>`로 본다.

## 4. 검사 (AI 자동, 11-29)

- 충돌 표시: 저장소 전체 0. `Packages/packages-lock.json` · `manifest.json`은 main과 같음(JSON 정상). `.meta` GUID 중복 0, 남긴 포크 씬 · 프리팹의 GUID 참조가 모두 트리 안에서 풀림. 포크가 더한 LFS 파일 4개(PDF · PNG)의 내용이 서버에 있음.
- 컴파일(Roslyn, Unity 2021.3 참조 DLL, asmdef 단위 — `Tools/run-tests-linux.sh`의 `compile_all` 순서): 런타임 9개(Core · Network.Steam · Game · Gameplay · VFX · Game.Steam · RagdollLab · PawnRush · RagdollLab.Net) **PASS**, main도 같음. 편집기 어셈블리(RagdollLab.Editor · PawnRush.Editor)의 오류는 main과 **완전히 같다**(Unity 6 편집기 API가 참조 DLL에 없어서 — `RenderPipeline.SubmitRenderRequest` 등).
  - 비교용 사본에서만 Unity 6 UI Toolkit 줄(`style.filter` · `style.backgroundSize`)을 지우고 `FilterFunction` 형만 흉내 냄 — main도 이것 없이는 Linux에서 컴파일되지 않는다(§6).
- Core 테스트(Roslyn으로 빌드, Mono로 실행): main 232 통과 → 이 트리 **262 통과**(체스 타이머 30개 추가). 실패 3개는 main과 같은 것(Mono에서 패킷 고정 바이트가 다름 · 번역 표 경로).
- 모의 세션: main 115 → **116 통과**(체스 타이머 방 1개 추가).
- Python: `Tests/Gameplay` 2개 파일 통과. `Tests/GiantChess/test_library.py`는 `python-chess` 패키지가 없어 못 돌림(`Tools/GiantChess/requirements.txt`).
- **Unity에서는 아무도 열어 보지 않았다.** 확인 목록은 [VALIDATION](../Network/VALIDATION.md) 맨 위 R843.

## 5. 다음에 포크에 main을 합칠 때

- `git merge`를 그냥 하지 않는다. 지금은 이 커밋(R843)이 main `d302d613`의 내용을 담고 있지만 git이 아는 병합은 `06aab11c`뿐이라, 다음 병합의 기준점은 git이 맞게 잡는다(`git merge-base`가 `d302d613`이면 정상). 그래도 먼저 `git merge-base HEAD origin/main`이 무엇인지 본다.
- 기준점이 틀리면: `git merge-tree --write-tree --name-only --merge-base=<실제 기준> <ours> <theirs>`로 충돌 수를 먼저 보고, 풀 때는 그 트리를 쓴다.
- 커밋 전에 `git diff --cached --check`와 `git grep -nE '^(<<<<<<<|>>>>>>>) '`로 충돌 표시가 없는지 본다.
- 포크 트리에서 LFS 파일이 지워졌는지 본다: `git diff --diff-filter=D --name-only <기준> <포크>`가 LFS 대상(`git check-attr filter`)뿐이면 의도한 삭제가 아니다.

## 6. 남은 문제 (이번에 고치지 않음)

- `Tools/run-tests-linux.sh`는 main에서도 통과하지 않는다: ① 경계 검사가 main 파일 `Gameplay/RoyalLibrary/RoyalLibraryFlyCam.cs`의 `"LabGame"` 문자열에 걸림 ② Mono `mcs`가 main 코드의 튜플 문법(`RoamingFleet.cs` · `NetworkCoreTests.cs`)을 못 읽어 테스트 빌드 실패 ③ Unity 2021.3 참조 DLL에 Unity 6 UI Toolkit API(`FilterFunction` · `style.filter` · `BackgroundSize`)가 없어 Game 어셈블리가 컴파일 안 됨. main은 Windows의 `Test-NetworkCore.ps1` · `Test-NetworkCompile.ps1`로 검사하고 있다.
- 체스 타이머 씬은 main의 빌드 목록(`EditorBuildSettings`)에 없다 — 편집기에서 씬을 열어 시험하는 용도 그대로.
- 장애물 연습 씬은 포크에서 장애물 종류별로 조절하던 값이 빠지고 main의 프리팹 값을 쓴다. 씬 안 프리팹 인스턴스의 덮어쓴 값 중 main 프리팹에 없는 컴포넌트를 가리키던 것은 Unity가 무시한다.
