# 실제로 겪은 사고와 재발 방지

모두 이 프로젝트에서 **실제로 일어난 일**이다. 비슷한 증상이 보이면 여기부터 본다. 새 사고를 겪으면 맨 아래에 추가한다.

번호는 아래 표의 줄과 그 뒤의 절이 따로 매겨 와 22 ~ 56에서 겹친다(인용할 때는 '표 N' · '절 N'이나 제목으로). R725부터 새 절은 표의 마지막 줄(89) 다음 번호(90 ~)를 쓴다.

## 증상 → 원인 → 해결

| # | 증상 | 원인 | 해결·재발 방지 | 관련 |
|---|---|---|---|---|
| 1 | **HUD가 보이는데 아무것도 안 눌림.** 로그도 없음 | Active Input Handling을 Both/New로 바꿈. uGUI가 없어 UI Toolkit 런타임 패널이 EventSystem 경로를 못 쓰고, 자체 이벤트 시스템은 Input System 백엔드에서 포인터·키 이벤트를 못 받는다 | **Old(0)로 둔다.** `InputSettingsGuard`가 강제하고, 켜진 Editor가 설정 파일을 덮어쓰는 문제 때문에 SerializedObject로 쓴다. 적용 후 Unity 재시작. 그래도 안 되면 `NetworkHudView`의 대체 클릭 경로(panel.Pick)가 동작 | R8, R9 |
| 2 | **Safe Mode** + CS0234 `UnityEngine.EventSystems` | uGUI가 없는데 EventSystem 코드를 넣음 | 없는 패키지를 Assembly-CSharp에서 참조하지 않는다 | R4 |
| 3 | **Safe Mode** + CS0246 `InputAction` (다른 PC, 또는 로컬 변경을 지운 뒤) | `ENABLE_INPUT_SYSTEM`을 "패키지 설치됨"으로 착각. 이 define은 **설정**을 따르므로 패키지가 없어도 정의된다 | 선택 패키지 코드는 전용 asmdef(`ChessFight.Game.Input`)에 두고 `versionDefines`로 `CHESSFIGHT_INPUTSYSTEM` 정의 + `defineConstraints`로 게이트. **Safe Mode에서는 `[InitializeOnLoad]`가 돌지 않으므로 패키지 없이도 컴파일되어야 한다** | R5 |
| 4 | **Play해도 HUD가 전혀 안 보임** | `ScrollView`가 기본 테마 없이 크기 0으로 무너짐 | 프로젝트 TSS는 기본 테마를 가져오지 않는다. 복합 컨트롤(ScrollView, Dropdown 등) 금지, 평범한 VisualElement + `flex-shrink: 0` | R6 |
| 5 | **변경점이 저절로 생기고** Discard하면 재시작 요구 후 또 생김 (manifest, lock, ProjectSettings) | 설치 스크립트가 버전 없이 패키지를 추가해 PC마다 결과가 다름. Discard하면 다시 설치 | 버전을 manifest/lock에 **고정하고 커밋**. 설치 결과는 절대 Discard하지 않는다 | R6 |
| 6 | `The referenced script (Unknown) on this Behaviour is missing!` (MainCamera 등) | URP 패키지가 없는데 템플릿 씬에 URP 컴포넌트(UniversalAdditionalCameraData, Volume 등)가 남음 | SampleScene에서 제거. 새 씬에는 URP 컴포넌트를 넣지 않는다 | R3 |
| 7 | 한글이 네모로 나옴 | 기본 LegacyRuntime 폰트에 한글 없음 | `RuntimePanels.KoreanFont`가 OS 폰트(맑은 고딕 → 나눔고딕 → Noto Sans KR)를 잡는다. Console의 폰트 로그 확인 | R7 |
| 8 | 씬을 바꾸면 파티가 끊길 구조 | 로비 씬 오브젝트가 Steam 세션을 소유 | `NetworkRuntime`(DontDestroyOnLoad)이 단일 소유 | R11 |
| 9 | 래그돌 골반이 주저앉음 | 물리 50Hz | 해당 씬에 `PhysicsProfile`(120Hz/24회) | R11 |
| 10 | 장애물이 PC마다 다른 위치 (래그돌 랩 `SpinningBar`) | `angle += 속도 × dt` 누적 | 시간의 순수 함수(`Obstacle.Evaluate`) | R11 |
| 11 | 시간 기반 회전이 흔들림 | Steam 서버 시계(유닉스 초)가 커서 float 곱셈 정밀도 손실 | `Obstacle.WrapDegrees`로 감싸고 double로 계산. **12-18 새 맵 다섯에서 다시**(`(float)시각`, `long × float`은 float 곱셈 — 아래 158번) | R11 · R1118 |
| 12 | 코드 내용이 Unity에 안 보임 | 다른 폴더(작업 복사본)에 Push하고 Unity가 여는 원본에는 Pull하지 않음 | 실제 경로 확인 후 Pull | 이전 도구 |
| 13 | Steam 초기화 실패 후 복구 불가 | Steam을 켜기 전에 Play | HUD의 `Steam 다시 연결` 버튼(`SteamSession.Retry`) | R3 |
| 15 | 브랜치 병합 때 래그돌 파일 118개가 `Assets/Scripts/RagdollLab/`로 옮겨지는 충돌 | `Network`가 예전에 `Assets/ChessFight/*`를 옮긴 이력을 git이 "폴더 이름 변경"으로 보고 새 파일까지 따라 옮기려 함 | `git merge --abort` 후 `git -c merge.directoryRenames=false merge …`. 옛 구조에서 갈라진 브랜치를 병합할 때 같은 문제가 난다 | R16 |
| 16 | Pull 후 `Assets/ChessFight.meta` 같은 폴더 메타가 저절로 생김 | 폴더는 병합으로 되살아났는데 폴더 `.meta`는 예전에 지워져 있었다. Unity가 PC마다 다른 GUID로 만든다 | 원래 GUID로 `.meta`를 커밋한다(`git show <옛 커밋>:경로.meta`) | R16 |
| 17 | Unity를 켤 때마다 **"Input System native platform backend not enabled"** 창(Enable Restart / Don't Enable) | Input System 패키지는 설치돼 있는데 Active Input Handling은 Old. `Enable Restart`를 누르면 HUD 클릭이 죽고 `InputSettingsGuard`가 되돌리며 또 재시작 요구 | 패키지 제거(R20), `NetworkSetup`의 자동 설치에서도 뺌. 이미 눌렀다면 Pull 후 Unity 재시작, Player 설정이 Old인지 확인 | R20 |
| 18 | **위쪽 카드는 보이는데 아래쪽에 붙인 카드가 전부 안 보임**(새 로비의 파티 바·모드 카드·게임 시작) | UIDocument 루트를 화면 전체로 늘리는 규칙은 Unity **기본 테마**에 있다. 우리 테마는 기본 테마를 안 가져오므로(U3) 루트 높이 = 내용 높이. 카드를 전부 `position: absolute`로 두면 내용 높이가 0이 되어 `bottom:`으로 붙인 것이 화면 위쪽 밖으로 나간다 | `RuntimePanels.Create`가 `root.StretchToParentSize()`로 루트를 늘린다. 새 HUD도 이 함수로 만든다 | R22 |
| 19 | 래그돌이 **물에서 부활한 직후 다시 물 쪽으로 초속 20 m로 끌려감**(상자를 쥔 채 빠졌을 때). 로그: `Destroying components immediately is not permitted during physics trigger/contact…` | 충돌로 넘어질 때(`OnCollisionEnter` 안) 손을 놓으며 `DestroyImmediate`로 잡기 관절을 지웠는데 Unity가 물리 콜백 안에서는 거부했다. 관절은 남고 추적만 끊겨, 일어나 다시 잡으면 관절이 2개가 됐고, 순간이동 뒤 남은 관절이 폰을 끌고 갔다 | `PawnHand`가 손을 놓을 때 그 손의 잡기 관절을 **전부** 지우고, 물리 콜백 안이면 `Destroy`(프레임 끝)로 미룬다(`PhysicsCallbackDepth`). **물리 콜백 안에서는 순간이동·관절 삭제를 하지 않고 다음 Update로 미룬다**(HANDOFF 규칙 14). 자동 점검 `M4 물: 무언가를 잡은 채…`가 손 관절 수와 부활 직후 속도를 본다 | R34 |
| 20 | 래그돌이 **벽에 몸을 대고 W를 누르고 있으면 뒤로 튕겨 나감** — 등반으로 턱에 올라선 뒤 W를 조금 더 누르면 다음 블록 벽에서 튕겨 턱 아래로 떨어짐(플레이 영상의 "되튐") | 이동 앵커(kinematic)가 벽 속으로 최대 0.6 m 앞서 몸을 누르고 있다가, 벽에서 0.28 m/s로 살짝 되튀는 것을 "반대 방향 전환"(`anchorBrakeLeash`)으로 착각해 **앵커를 한 스텝에 0.3 m 뒤로 옮겼다.** kinematic 몸의 순간이동은 PhysX에서 초속 33 m 속도가 되고, 관절 감쇠기가 그 속도로 골반을 끌어 **3.8 m/s로 뒤로 걷어찼다** | 제동은 몸이 실제로 1 m/s 넘게 반대로 달릴 때만(`RagdollPawn.BrakeMinSpeed`). **kinematic 관절 목표(앵커)는 한 스텝에 크게 옮기지 않는다** — 옮긴 거리가 곧 속도다. 자동 점검 `등반: 턱에 올라선 뒤 뒤로 떨어지지 않음` | R36 |
| 21 | 자동 점검 9개가 **처음부터 계속 실패** — 그중 4개는 동작이 아니라 **점검이 틀렸다**(끝난 뒤의 속도를 잼, 두 폰의 출발선이 다름, 올라선 뒤에도 앞으로 계속 누름) | 점검을 Linux 세션에서 **Unity 없이 쓰고 한 번도 돌리지 않은 채** 커밋했다. 파이썬 모델로 잰 값은 실제 PhysX와 달랐다(벽의 튀어나온 밑면, 머리 박치기, 앵커 되튐) | 새 점검은 **빌드한 랩 플레이어에서 한 번 이상 돌려 보고** 커밋한다([RagdollLab README "자동 점검"](../RagdollLab/README.md#자동-점검)의 사본 빌드 절차, `-ragdollOnly`로 일부만). 실패하면 먼저 추적값을 찍어 점검과 동작 중 무엇이 틀렸는지 가른다 | R36 |
| 25 | 온라인에서 방장이 아닌 PC의 **움직이는 장애물이 전부** 판정과 어긋남("안 맞았는데 맞음") | 참가자가 장애물을 자기 Steam 시계로 돌림. Steam 서버 시계는 초 단위이고 PC 간 정밀도가 없으며, 인형은 방장 스냅샷 시각(전송 지연 + 110 ms 과거)으로 그려져 두 시계가 다름. 랩 회전 봉은 각도를 PC마다 누적해 더 심함 | 방장이 스냅샷에 장애물 시각을 싣고 참가자는 그 시각으로 장애물을 돌린다(`HostObstacleClock`). 스스로 움직이는 물체는 `Obstacle` 상속(테스트 스크립트가 검사). **공유 시계는 "같은 시계"가 아니라 "같은 장면"이어야 한다: 인형과 장애물은 같은 시점으로 그린다** | R51(`JY-lobby`) |
| 14 | 문서가 코드와 어긋남 (예: Both로 바꿨다는 옛 문장) | 여러 도구가 문서를 부분만 갱신 | [HANDOFF §8](../../HANDOFF.md) 체크리스트. 옛 문서는 삭제하거나 새 트리로 안내 | R15 |
| 24 | **로딩 화면이 안 뜨고** 경기 씬이 그냥 열림. Console: `AssertionException: Assertion failure. Values are not equal.` (`UIDocument.set_panelSettings`, `MatchLoader.cs` 70) | 채팅(`ChatBox`)의 UIDocument를 `NetworkRuntime` 오브젝트에 직접 붙였다. 그 **자식 오브젝트**인 로딩 화면의 UIDocument가 채팅 문서의 자식 문서가 되고, 부모와 다른 PanelSettings를 받자 Unity가 Assert. `MatchLoader`는 이 오류를 잡고 로딩 화면 없이 씬을 불러서 경기는 되지만 화면은 없다 | UIDocument끼리는 부모·자식 오브젝트에 두지 않는다. 자기 PanelSettings(정렬 순서)를 가진 화면은 **형제 오브젝트**로(`ChessFight Network Runtime` 아래 `Chat`, `Loading Screen`). `3bf8981`에서 고침(AI가 Unity에서 확인) | R61 |
| 26 | 코드로 만든 어두운 홀인데 **반짝이는 바닥·체스판·말이 파랗게** 보임(R76 첫 결과 화면) | 씬의 기본 반사가 템플릿 씬의 파란 절차 하늘에서 구워진 것. Play 중에 `RenderSettings.skybox`를 바꿔도 반사는 그대로 | 반사를 코드로 만든 큐브맵으로: `RenderSettings.defaultReflectionMode = Custom`, `customReflectionTexture`(`PawnRushResultStage.HallReflection`). 앰비언트도 직접 정한다 | R76 |
| 27 | UI Toolkit 글자가 **안 보이거나 다른 글자가 엉뚱한 곳에** 찍힘. Console: `Unable to load font face for [Cascadia Mono]`, `Can't Generate Mesh, No Font Asset has been assigned.` | `Font.CreateDynamicFontFromOSFont(이름 목록)`의 첫 이름이 이 PC에 없음. 그 글꼴을 쓴 라벨이 망가지고 이웃 라벨까지 깨져 보임 | `Font.GetOSInstalledFontNames()`로 있는 이름 하나를 골라 만든다(`PawnRushResultHud.Build`) | R76 |
| 28 | Painter2D로 그린 반투명 줄·판이 **불투명**하게 나옴 | `FillGradient.MakeLinearGradient(Color, Color, …)`(두 색 도우미)가 알파를 버림 | 알파 키를 넣은 `Gradient`로 만든다(`PawnRushResultHud.Paint.Fill`) | R76 |
| 29 | Windows `Tools/Test-NetworkCompile.ps1`이 **Ragdoll lab compilation failed**(`PawnRushSkills`·`SkillSpeedScale`·`PreSkills` 등이 없다는 CS0103) | 스크립트가 `RagdollLab/Scripts`의 맨 위 `.cs`만 읽고 R71에 생긴 하위 폴더 `PawnRushSkills/`의 partial 파일을 빠뜨림(코드는 멀쩡함, Unity는 컴파일됨) | `-Recurse`로 하위 폴더까지 읽게 고침(R76 병합 때). 스크립트 폴더를 새로 나누면 컴파일 도구가 그 폴더를 읽는지 확인한다 | R76 |
| 30 | Unity UI의 반투명 색이 웹 시안과 다르게 보임: 밝은 테두리·옅은 바탕은 **훨씬 진하게**, 어두운 그늘·판은 **훨씬 옅게**(뒤가 비침) | 프로젝트가 선형(Linear) 색 공간이라 UI Toolkit도 선형으로 섞는다. 시안(CSS)의 알파는 sRGB에서 섞은 값이다 | 시안 값을 그대로 쓰지 않는다: 어두운 것은 `StageKit.Darkening(a)`(.78 → .96), 어두운 바탕 위 밝은 것은 sRGB 곡선(`Mathf.GammaToLinearSpace`, .38 → .12). 그라데이션은 `MenuArt.Ramp(…, HudBlend.Shade/Tint)`, 모드 카드처럼 겹이 많은 판은 sRGB로 합친 불투명 텍스처(`MenuArt.LineCard`) | R83 |
| 31 | 라벨 글자가 **한 글자씩 세로로 줄바꿈**(로비 "플레이" 탭) | UI Toolkit의 Label(TextElement)에 자식 요소를 붙이면 글자 크기를 재지 않아 폭이 0이 된다 | 밑줄 같은 장식은 라벨을 감싼 상자에 붙인다(`a-tab-box`). 버튼에 아이콘을 넣을 때는 글자를 자식 Label로 옮긴다(`NetworkHudView.IconText`) | R83 |
| 32 | 게임을 켜면(에디터 Play) **시작 로고가 영상이 나오기 전에 1초 만에 사라짐**. 코드로 다시 부르면 끝까지 잘 나옴 | Play 뒤 첫 프레임까지 3.7초가 걸리는데(씬·Steam 준비), `Time.unscaledTime`으로 잰 "영상 준비 기다림 4초"에 그 시간이 들어가 영상 준비(약 1.6초)가 끝나기 전에 포기함 | 기다림·연출 시간은 **보인 프레임으로 센다**: 한 프레임은 최대 0.05초(`LogoIntro.shown`, `SceneTransition.clock`). 로딩으로 멈춘 프레임이 기다림을 다 써 버리거나 움직임을 건너뛰게 하지 않는다 | R84 |
| 33 | **빌드에서만** 스킬 이펙트가 맞는 순간부터 안 나오고 신호가 약 1초 막힘. 플레이어 기록: `ArgumentNullException: Value cannot be null. Parameter name: shader` | `Shader.Find("Unlit/Color")`(URP Unlit도)가 플레이어 빌드에 없다. 편집기에서는 찾아서 편집기 시험으로는 안 보인다. `new Material(null)`이 오류를 내고 그 이펙트 처리가 거기서 멈췄다 | 빌드에 늘 있는 `Sprites/Default`로 대신(`SkillInkKit.Flat`, `QueenHillSkillFx.Kit.Flat`, `PawnRushSkillFx.Unlit`). `Shader.Find`로 찾는 셰이더는 빌드에도 들어가는지(Resources 아래, Always Included) 확인하고 null에 대비한다. 온라인 신호 처리는 하나가 오류를 내도 다음 것을 그린다(`LabNetLink.DispatchEvents`) | R111 |
| 34 | F3 창 왕복 지연이 재생 지연만큼 들쑥날쑥(+300 ms에서 396 ms), 참가자가 들어오자마자 몇 초짜리 값 | 스냅샷을 **그릴 때**(재생 지연 뒤) 쟀고, 입력을 아직 못 들은 사람에게 방장이 자기 시계를 되돌려 줘서 참가자가 서로 다른 두 시계를 뺐다 | 도착할 때 재고, 못 들은 사람에게는 0(`LabNetLink.ReceiveSnapshot`). 두 PC의 시계를 빼지 않는다 | R111 |
| 35 | 손실 10%에서 재생 지연의 "한 장 더"가 1초에 한 번 넘게 켜졌다 꺼짐(로컬 시험에서는 꺼진 채 남음) | 켜고 끄는 기준이 한 줄(8%)이고 1초 평균이라 10% 근처에서 흔들렸다 | 켜짐 8%·꺼짐 5%, 4초 평균(`PlaybackDelay`). 기준은 작은 시뮬레이션 프로그램으로 바뀌는 횟수를 세어 정했고, Core 시험이 "손실 10%에서 100초 동안 95% 넘게 켜져 있고 2번 이하로 바뀜"을 본다 | R111 |
| 36 | (막은 사고) 따로 쓰려던 브랜치의 커밋이 `C:/Work/ChessFight`(bold-johnson)에 섞일 뻔함 | 커밋 훅(`~/.claude/scripts/chessfight-sync-unity.sh`)은 워크트리 브랜치가 `claude/*`이면 그 커밋을 `C:/Work/ChessFight`의 지금 브랜치로 빨리 감는다. 새 브랜치가 bold-johnson에서 갈라졌으면 빨리 감기가 그대로 된다 | bold-johnson과 섞이면 안 되는 브랜치는 `claude/` 없이 짓는다(`skill-network-test`). 그 브랜치의 Unity 폴더(`C:\Work\ChessFight-SkillNet`)는 손으로 맞춘다: `git -C C:/Work/ChessFight-SkillNet fetch <워크트리 저장소> skill-network-test` → `merge --ff-only FETCH_HEAD` | R112 |
| 37 | 시험 브랜치와 bold-johnson을 서로 합칠 때 스킬 시험 씬이 지워지거나 되살아남 | bold-johnson은 씬을 지웠고(`9a94131`) 시험 브랜치는 둔다 | 시험 브랜치에는 `9a94131`을 `merge -s ours`로 기록해 두어 bold-johnson → 시험 브랜치 합치기는 씬을 안 지운다. 시험 브랜치 → bold-johnson으로 합치면 씬이 되살아나니 그 뒤 `Assets/Scenes/SkillTest`를 다시 지운다(DECISIONS SK9) | R112 |
| 38 | 온라인 폰 러쉬(코스 01)에서 방장 화면만 맞고, 다른 PC에서는 다른 플레이어가 실제와 다른 곳에 보임(10-11, 5인 시험) | 래그돌 스냅샷 위치를 16비트로 ±80 m(`RagdollNetProtocol.PositionRange`)까지만 담음. 랩(작은 경기장)에 맞춘 값을 길이 246 m 코스에 그대로 써서 z 80 m 너머의 폰이 참가자 화면에서 80 m에 붙음. 방장은 자기 물리를 그대로 그려서 맞게 보임 | 범위 ±320 m(약 1 cm 단위), `CFRA`·v19. **새 맵을 온라인에 올릴 때는 맵 전체가 `PositionRange` 안에 드는지 먼저 본다.** 스킬 순간 신호의 위치(`Core/SkillSync.cs` `SkillWire.PositionRange`)는 아직 ±80 m라, 스킬을 코스 경기에 넣을 때 같이 넓혀야 한다. **11-11에 7구간 판(약 580 m)에서 ±320 m로 다시 일어남 → 81번(R541, Core `WirePoint`)** | R124 · R541 |
| 39 | 온라인 폰 러쉬에서 망치·떨어지는 기물·바람·도약대·컨베이어가 **모든 화면에서 맞는 것처럼 보이는데 아무도 밀리지 않음**(방장 포함). 오프라인에서는 됨 | 가져온 장애물이 "내가 판정하는 PC인가"를 `ObstacleContext.Authority` = "장애물 시계가 공유되지 않음"으로 읽었다. 경기에서는 방장도 공유 시계를 쓰므로 방장에서도 거짓 | `ObstacleClock.Authority`(오프라인 또는 방장, 경기 연결이 설정)로 읽는다. **판정 여부를 시계 종류로 추론하지 않는다** | R126 |
| 40 | 참가자 화면에서 장애물과 폰이 어긋나 "맞은 것 같은데 안 맞고, 안 맞은 것 같은데 맞음" | 참가자는 장애물을 공유 시계의 "지금"으로, 폰은 재생 지연(70~160 ms) 전 모습으로 그렸다. 방장 시계도 물리 걸음과 따로 흘렀다 | 방장은 물리 걸음으로 센 장애물 시각을 스냅샷에 찍고(공유 시계 쪽으로 천천히 맞춤), 참가자는 그리는 순간의 그 시각으로 장애물을 돌린다(`HostObstacleClock`). 상태(미니게임)도 그 순간에 적용(`CFP3` 대기열) | R126 |
| 41 | (막은 사고) 미니게임 효과음을 낼 때마다 다른 물결·빛기둥이 그 자리로 끌려감 | 효과음 목소리 16개를 효과 루트 하나에 붙여 두고 소리마다 루트를 옮겼다. 물결·빛기둥은 그 루트의 자식 | 목소리마다 자식 오브젝트(`ArenaFx.NewVoice`). 위치를 옮길 것은 따로 떼어 둔다 | R126 |
| 42 | 미니게임 손잡이를 잡고 밀면 **벽타기로 바뀌고**, 밀어야 할 조각상은 **아예 안 잡힘** | 우클릭 = 잡기 + 벽타기. 잡은 채 가파른 면 쪽으로 이동 입력이면 벽타기가 시작됨(키네마틱 물체도 오를 수 있는 면). 오르지 못하게 `NoClimbSurface`를 붙이면 손도 못 잡음(손잡이 블록을 따로 둔 이유) | `GrabOnlySurface`(잡히지만 안 오름, 볼트도 안 됨). **손으로 미는 물체에는 `NoClimbSurface`를 쓰지 않는다** | R128 |
| 43 | 새 HUD의 USS가 **하나도 안 먹음**: 모든 글자가 왼쪽 위에 줄줄이 쌓이고 판은 화면 가득 늘어남. 오류 메시지 없음 | `Resources.Load<StyleSheet>("VoiceHud")`가 같은 이름의 `VoiceHud.uxml` 안에 Unity가 만든 하위 에셋 **`inlineStyle`**(StyleSheet)을 돌려줌. `.uss`는 읽히지 않았다 | 코드에서 직접 읽는 `.uss`는 **UXML과 다른 이름**으로(`VoiceChat.uss`). 이름이 같은 짝(KingRushHud 등)은 `.tss` 테마가 `@import`로 읽어서 괜찮았다. 읽은 뒤 `AssetDatabase.GetAssetPath`로 어느 파일인지 확인하면 바로 보인다 | R131 |
| 44 | MCP 화면 캡처가 **3D 장면만 찍히고 UI가 하나도 없음**(새로 연 에디터) | Game 뷰가 다른 탭 뒤에 있어 그려지지 않았다. 캡처는 Game 뷰의 그림을 쓰므로 UI Toolkit 패널이 빠진다 | `execute_code`로 `EditorApplication.ExecuteMenuItem("Window/General/Game")` 뒤 Game 뷰 `Focus()`를 하고 찍는다 | R131 |
| 45 | URP를 깔았는데 **Play만 하면 거의 모든 것이 분홍**(편집 모드에서는 정상, 하늘·스프라이트·글자만 보임) | `Game/RenderPipelineOverride.cs`(URP 패키지가 없던 때의 우회)가 Play 시작(`BeforeSceneLoad`)에 URP 에셋 참조를 비워 Built-in으로 URP 셰이더를 그렸다 | 지움(R151). 렌더 파이프라인을 런타임에 바꾸는 코드를 두지 않는다. `Camera.Render()`는 URP 17에서도 그대로 된다 | R151 |
| 46 | URP에서 **스킬 블룸이 붙는 씬만 색이 바램**(하늘·바닥이 회색빛, 후처리를 끄면 정상) | 템플릿 URP 에셋(`PC_RPAsset`·`Mobile_RPAsset`)의 Volume Profile 칸에 `SampleSceneProfile`(Neutral 톤매핑·비네트 0.2)이 들어 있었다 | 에셋의 Volume Profile을 비웠다. 남은 것은 전역 기본 프로필(모두 중립)뿐 | R151 |
| 47 | URP로 바꾸니 **로비·결과 화면이 어두움**(스포트라이트 무대) | Built-in 점·스포트 빛은 1 / (1 + 25 (거리/범위)²)로, URP는 1 / 거리²로 줄어든다(먼 빛은 훨씬 어둡고, 가까운 빛은 훨씬 밝다) | `MenuArt.SpotIntensity`(비추는 곳에서 같게)·`PipelineSettings.PointIntensity`(범위 1/4에서 같게)로 세기를 준다 | R151 |
| 48 | 코드와 같은 설정으로 만든 **URP 재질 에셋을 저장하면 키워드가 바뀜**(검은 발광이면 `_EMISSION` 꺼짐, 반투명이면 `_ALPHAPREMULTIPLY_ON` 켜짐, 큐가 3000으로) | URP는 재질 에셋을 가져올 때 인스펙터와 같은 규칙으로 다시 맞춘다(반투명은 "반사 유지" = 셰이더에서 알파 곱하기) | `LitMaterials.MakeTransparent`를 URP 규칙과 같게 하고, 빌드용 조합 재질(`Resources/URPVariants`)의 발광은 검정이 아닌 값으로 둔다 | R151 |
| 49 | **기물 모양이 바뀐 직후 그 기물이 안 그려짐**(콘솔: `SkinnedMeshRenderer: Rendering stopped because the data for mesh ... does not match the expected mesh data size and vertex stride`) | 켜진 채로 `skin.sharedMesh`를 정점 수가 다른 메시로 바꾸면 GPU 스키닝 버퍼가 옛 크기로 남는다. 같은 프레임에 또 그리는 일(정지 화면 캡처·렌더 텍스처)이 있으면 Unity가 그 스킨 그리기를 멈춘다 | `RagdollPawn.SwapSkinMesh`: 바꾸는 동안 스킨을 껐다 켠다(버퍼를 새로 만든다) | R157 |
| 50 | 소드 파이트 경기 시작 때 `UnityException: CreateImpl is not allowed to be called from a MonoBehaviour constructor` (`SwordFightMatch`) | `static readonly MaterialPropertyBlock block = new …` 필드 초기화: 클래스의 정적 초기화가 컴포넌트를 만드는 순간(생성자) 돌아서 Unity가 거부. Linux 컴파일 검사로는 안 잡힘 | Unity 객체(`MaterialPropertyBlock`·`Material`·`Texture2D`·`Mesh`…)는 필드 초기화에서 만들지 않는다. 처음 쓸 때(`Awake`·`OnGUI`·`??=`) 만든다 | R149 |
| 51 | 에디터 스크립트로 카메라를 RenderTexture에 그려 캡처하면 **블룸이 없고 흰색이 0.89 근처에서 납작, 진한 빨강이 분홍**(게임 화면과 다름) | URP는 카메라 색 버퍼 형식을 대상 RenderTexture 형식에서 정한다. 8비트(`ARGB32`) 대상이면 1을 넘는 HDR 값이 블룸·톤매핑 전에 잘린다 | 대상을 `ARGBHalf`(`sRGB = false`)로 만들고, 읽을 때 `Mathf.LinearToGammaSpace`로 바꿔 PNG로 쓴다(`VfxCapture.Read`). **12-28에 같은 일을 또 겪음(R1203):** 맵 사진 도구 `GfxShots`와 봇 영상 도구 `BotRunFilm`이 8비트에 그리고 있어서, 흰 대리석 홀의 햇빛 든 바닥이 무늬 없이 납작하게(밝기 215), 금이 누렇게 찍힌 사진과 영상이 사용자에게까지 갔다(게임에서는 245 ~ 250까지 올라가고 결이 옅게 남는다). 이제 둘은 `ToolPicture.Drawn`(ARGBHalf, 선형)에 그리고 8비트 사본(`Shown`)을 떠서 읽는다. `Run-SectionCourts.ps1`의 사진과 통로 영상도 같게 고쳤다(그 도구의 밝기 숫자 C4 · P4는 전의 기록과 견주려고 8비트 그대로다). 다른 사진 도구는 대부분 아직 8비트다: 밝은 곳이나 색을 판단할 사진이면 먼저 이것으로 바꾼다. 시간을 재는 `-gfxTime`은 일부러 32비트에 그린다(게임 화면과 무게가 같게) | R172 · R1203 |
| 52 | `Tools/Test-NetworkCompile.ps1`(또는 `run-tests-linux.sh`)이 `The type or namespace name 'Universal' does not exist in the namespace 'UnityEngine.Rendering'` · `VolumeProfile`을 못 찾음으로 실패(Unity 안에서는 잘 컴파일됨) | 두 스크립트는 URP 패키지 DLL 없이 컴파일한다. URP 코드는 asmdef `versionDefines`가 켜는 `CF_URP`로 감싸는 약속인데, R172의 `VfxCapture.cs` · `VfxWorkbenchSetup.cs`가 감싸지 않았다 | URP 타입(`UnityEngine.Rendering.Universal`, `Volume` · `VolumeProfile` 같은 SRP Core)을 쓰는 파일은 `#if CF_URP` … `#endif`로 감싸고, 그 어셈블리 asmdef에 `versionDefines`(`com.unity.render-pipelines.universal`, `17.0`, `CF_URP`)를 둔다(Game · RagdollLab · VFX.Editor). 이 PC의 Unity는 Program Files가 아니라 `%USERPROFILE%\OneDrive\문서\6000.3.11f1\Editor` → `-UnityEditor`로 넘긴다 | R174 |
| 53 | Play 중에 스크립트가 다시 컴파일된 직후 `ArgumentNullException: Value cannot be null. Parameter name: dest`(`VfxSigil.Draw` ← `OnEnable`) | 편집기 설정이 "Recompile And Continue Playing"이라 Play 중에 도메인을 다시 불러온다. 직렬화되지 않는 `MaterialPropertyBlock` 필드는 null이 되고 `Awake`는 다시 돌지 않는다(`OnEnable`은 다시 돎). `Awake`에서만 블록을 만드는 부품(예: `VfxSigil`)이 그때 떠 있으면 오류 | Play를 다시 시작하면 사라진다. 새 부품은 쓰기 직전에 `if (block == null) block = new MaterialPropertyBlock();`로 만든다(`VfxPhantom` · `VfxCue`처럼) | R174 |
| 54 | LineRenderer 폭 곡선을 `Mathf.Pow(Mathf.Sin(Mathf.PI * u), k)` 키로 만들었더니 **선 뒤쪽 4분의 1이 안 그려짐**(비숍 F6 X의 아래 두 팔이 반에서 뚝 끊김, 깊이 흐림을 꺼도 같음) | `Mathf.Sin(Mathf.PI)`가 float에서 0이 아니라 -8.7e-8 → 음수의 소수 거듭제곱 = NaN → 마지막 키가 NaN이고 `SmoothTangents`가 이웃 키 접선까지 NaN으로 만들어 u 0.75 뒤 폭이 전부 NaN | 거듭제곱 전에 `Mathf.Max(0f, …)`로 자른다(`VfxSlash.Shape`). 선이 이상하게 끊기면 `widthCurve.Evaluate`부터 본다 | R175 |
| 55 | Stretched Billboard 파티클(비숍 F7 공기 줄)을 길게 하려고 `lengthScale`을 2 → 4로 올렸는데 **길이가 거의 그대로**(밝기를 같이 올려서 진해지기만 함) | `lengthScale`은 파티클 **굵기(크기)에 곱하는 값**이다. 굵기가 0.8~1.4 cm라 ×2를 더해도 2~3 cm. 빠른 파티클의 길이는 거의 `velocityScale` × 속도(7~11 m/s × 0.06 ≈ 0.4~0.7 m)가 정한다 | 가늘고 빠른 줄은 `velocityScale`로 길이를 바꾼다(0.06 → 0.12면 두 배). `lengthScale`은 느리거나 굵은 파티클에만 쓴다 | R178 |
| 56 | 새 HLSL 셰이더(`VFX_SpinBlurAdd`)에서 변수 이름을 `line`으로 했더니 셰이더 컴파일 오류 | `line`은 HLSL 예약어(지오메트리 셰이더 입력 종류)라 변수 이름으로 못 쓴다. `point` · `triangle` · `lineadj` · `triangleadj`도 같다 | 다른 이름(`stripe` 등)을 쓴다. 셰이더를 고친 뒤에는 콘솔과 셰이더 인스펙터의 오류를 본다 | R181 |
| 57 | 셰이더 프로퍼티 기본값을 바꿨는데 **이미 있는 재질(`M_*.mat`)의 그림이 그대로** | 재질은 만들 때의 값을 자기 파일에 저장하고, 셰이더 기본값은 그 프로퍼티가 재질에 없을 때만 쓴다. 빌더의 `Material()`도 재질이 없을 때만 새로 만든다 | 기본값을 바꿀 때 이미 있는 재질 값도 코드로 같이 넣는다(`material.SetFloat` → `EditorUtility.SetDirty` → `AssetDatabase.SaveAssets`). 부품 값도 같다: 빌더의 `Keep`이 옛 프리팹 값을 되살리므로 프리팹 값을 직접 바꾼다(`PrefabUtility.LoadPrefabContents` → `SaveAsPrefabAsset`, R178) | R181 |
| 58 | Windows PowerShell 5.1로 돌린 `.ps1`이 한국어 글자가 든 줄에서 `The string is missing the terminator` · `Missing ')' in method call`로 파싱 실패 | 5.1은 BOM 없는 스크립트를 시스템 코드 페이지(한국어 Windows = CP949)로 읽어 UTF-8 한글이 깨지고 따옴표가 어긋난다. AI 편집 도구는 BOM 없는 UTF-8로 저장한다 | 한글이 든 `.ps1`은 UTF-8 **BOM**으로 저장한다(`[IO.File]::WriteAllText(path, text, (New-Object Text.UTF8Encoding($true)))`). 파싱이 되더라도 한글 기본값(경로)은 깨진다: R660 `Run-CarriageYardBots.ps1`의 사본 경로 `C:\유니티\…`가 깨져 robocopy 16으로 실패(R661에 BOM) | R181, R661 |
| 59 | 새 셰이더를 `Assets/VFX/Shaders`에 복사했더니 다른 채팅이 쓰던 같은 이름 파일(`VFX_StarburstAdd.shader` = 퀸 R162 불 광선)이 덮어써짐. `git status`에 그 파일이 `M`으로 뜸 | 새 파일 이름이 이미 있는지 보지 않고 복사했다. 여러 채팅이 같은 `Assets/VFX` 폴더에 파일을 만든다 | 새 파일을 만들기 전에 `ls` · `git ls-files '*이름*'`으로 이름이 비었는지 확인한다(셰이더는 `Shader "…"` 이름도). 덮어썼으면 Unity가 가져오기 전에 `git checkout -- <파일>`로 되돌리고 내 파일은 다른 이름으로, 그 파일을 쓰는 채팅에 알린다 | R185 |
| 60 | (모의 시험에서 재현) 대기실에서 더 좋은 PC에게 방장을 넘기는 중에 Steam의 방 주인 변경이 몇 초 늦으면 "방장이 나가 경기가 끝났습니다"로 방이 끝남 | `PollMatch`는 "방 주인 ≠ 기록의 방장"이 2초 넘으면 방장이 사라졌다고 봤다. `SetLobbyOwner`의 결과는 Steam에서 늦게 올 수 있다 | 기록의 방장(`host`)이 아직 방에 있으면 넘기는 중으로 보고 `WaitingHandoffGrace`(10초)까지 기다린다(정말 사라졌으면 예전처럼 2초). 모의 Steam은 `FakeSteam.OwnerDelay`로 늦춰 시험한다 | R294 |
| 61 | Unity 편집기가 열어 둔 프로젝트 폴더로는 batchmode 빌드(`NetworkSetup.Build`)를 돌릴 수 없음. `robocopy`가 끝 코드 1을 내면 도구가 "실패"로 알림 | 한 프로젝트 폴더는 Unity 하나만 열 수 있다. `robocopy`의 끝 코드 0~7은 성공이다(1 = 파일을 복사함) | 임시 git worktree를 만들고 `Library`를 `robocopy /E /XD Bee`로 복사(약 3 GB)한 뒤 그 폴더에서 `-batchmode -quit -executeMethod ChessFight.Editor.NetworkSetup.Build`. 나온 `Builds/NetworkTest`를 본 폴더로 옮기고 `git worktree remove --force`로 지운다. robocopy 결과는 출력 표의 `FAILED` 칸으로 본다 | R294 |
| 62 | (코드 검토) 방장이 바뀌는 순간 옛 방장과의 음성 채팅이 잠깐 끊김 | `SteamNetworkingMessages.CloseSessionWithUser`는 그 사람과의 **모든 채널**(음성 40 포함)을 닫는다. 옛 방장은 보통 경기에 남아 있다 | 방장 교체 때는 자기 스트림 채널만 `CloseChannelWithUser(ref id, 채널)`로 닫는다(모든 채널이 닫히면 Steam이 세션도 닫는다). 세션 통째로는 상대가 명단에서 빠졌거나 경기를 나갈 때만 | R295 |
| 63 | (코드 검토) 경기 씬을 늦게 불러오는 느린 PC가 방장을 "응답 없음"으로 보고 방장을 넘기려 나서거나 12초 뒤 파티로 나감 | 폰 러쉬 · 소드 파이트(`customMatchSimulation`) 씬은 로비 캡슐 스트림(`SteamMotion`)을 쓰지 않아, 방장이 먼저 씬에 들어가면 그 스트림이 멈춘다. 로딩 중인 PC에게는 침묵으로 보인다 | 로딩 중(`loading` 또는 `MatchLoader.Blocking`)에는 캡슐 스트림이 침묵을 재지 않고(`SteamMotion.Loading`), 경기 씬의 링크가 방장의 첫 패킷이나 공동 시작 시각(`go`) 중 먼저 온 때부터 잰다(Core `HostSilence`) | R295 |
| 64 | (코드 검토) 폰 러쉬에서 방장이 나가면 방장을 받지 않은 셋째 PC의 시계 · 발판 · 스킬이 멈춤 | 역할이 바뀐 두 PC(`IsHost`가 바뀐 PC)만 받은 것을 지웠다. 셋째 PC는 옛 방장의 상태 번호를 들고 있어 새 방장의 작은 번호를 "옛것"으로 버렸다 | 모든 PC가 `session.Host` 바뀜을 보고(Core `HostWatch`) 받은 것을 지운다. 새 방장은 받은 번호에서 이어 센다(`stateTick = lastState`) | R295 |
| 65 | (R297부터 지킬 것) 패킷 배열을 리스트 · 큐에 넣어 두었다가 나중에 보내거나 읽으면 **다른 패킷의 내용**이 들어 있음 | 패킷을 만드는 함수(`MotionProtocol` · `RagdollNetProtocol` · `PawnRushNetState` 등)와 받기 루프는 길이별 배열 하나를 다시 쓴다(`PacketPool`). 같은 길이의 다음 패킷이 그 배열을 덮는다 | 만든 · 받은 그 프레임에 쓰고 버린다. 쥐어야 하면 `(byte[])bytes.Clone()`(지연 시뮬레이터가 이렇게 함). 새 프로토콜도 `PacketStreams`를 쓰고, 바꾸기 전에 Core의 바이트 해시 시험(`GoldenBytes`)에 넣는다 | R297 [3] |
| 66 | (코드 검토) 받기 루프에서 메시지 하나가 예외를 던지면 같은 묶음의 나머지 메시지를 잃고 Steam 메모리도 남음 | 메시지마다 `try`/`finally`(`Release`)만 있고 `catch`가 없어 예외가 루프 밖으로 나갔다 | 메시지마다 `catch` → `ReceiveErrors.Log(채널, 예외)`. 새 받기 루프도 같은 모양으로(31 · 32 · 33 · 34 · 35 · 40 참고) | R297 [5] |
| 67 | 폰 러쉬: **폰 발 · 무릎 높이 턱에 붙어서 점프하면 뒤로 튕겨 나감**(모든 턱, 미니게임도). 가슴 높이 벽에서는 안 그럼 | 20번과 같은 원리가 다른 길로 남아 있었다. 벽에 막힘 판정이 가슴 높이 광선 하나라 낮은 턱은 못 봐서 앵커가 서 있을 때 한도 0.6 m만큼 턱 안에 있었고, 점프 스텝에 공중 한도 0.12 m로 **한 번에 0.48 m(= 그 스텝 24 m/s)** 당겨져 관절 감쇠기가 몸을 뒤로 끌었다 | 폰 러쉬(`lipNoRecoil`): 발 · 골반 높이 광선도 막힘으로 보고(`PawnRushLowLip`), 땅을 떠날 때 앵커는 초당 0.8 / 감쇠비보다 빠르게 당기지 않는다(`PawnRushAirLeash`). **앵커 한도를 바꾸는 코드는 한도가 줄어드는 순간(땅 → 공중, 막힘 → 풀림)에 앵커가 한 스텝에 얼마나 옮겨지는지 본다** | R398 |
| 68 | 폰 러시 구간 시험: **대계단 현관홀 다음 미니게임이 홀 안(왕실 단)에 겹쳐 붙음** — 코드의 출구는 맞는데 | `PawnRushRound`는 구간 프리팹을 꺼진 묶음 안에 만들고 **깨어나기 전에** 프리팹에 저장된 입구 · 출구 값으로 이어 붙인다. 홀 프리팹은 R303 전 출구 (0, 19, 132)를 들고 있었고, 코드(`GrandStairHallBuilder.Exit` (0, 15, 158.3))는 Awake의 `Describe`에서야 들어갔다 | 프리팹 값을 코드와 같게(R493). **입구 · 출구를 바꾸면 그 구간 프리팹 YAML의 `entry` · `exit`도 같은 값으로**(구워지지 않는 뿌리만 프리팹 — 정원 · 홀 · 작전 회의실 — 은 특히) | R493 |
| 69 | 작전 회의실 **대포 회전 소리가 구간 시험의 모든 구간에서 들림**(SeoungTest 장면에서는 괜찮음) | 소리가 나는 "방 상자"를 홀의 `Renderer` 전부의 `bounds`로 쟀는데, 골 룩의 레이저 예고 선(`LineRenderer`, `useWorldSpace`, 꺼짐)이 처음 겨누기 전까지 **월드 원점 (0, 0, 0)**에 있어 상자가 원점까지 늘었다. 원점에 서 있던 구역 E에서는 상자 모서리라 티가 안 났다 | 방 상자는 `MeshRenderer`(모델 · 효과의 판)만으로(R494). **월드 공간 선 · 궤적 · 파티클 렌더러의 `bounds`는 그 물체 자리와 상관없을 수 있으니 공간을 잴 때 쓰지 않는다**; 원점이 아닌 곳에 놓고도 확인한다 | R494 |
| 70 | IMGUI(`OnGUI`) **글자 색이 지정한 색보다 어둡고 진하게** 나옴: 주황 `#FFA23A` → `#FF5C0A`, 초록 `#3DDC84` → `#0BB63A`, 회색 설명 `#939EAF` → 거의 검정. 같은 색으로 칠한 `GUI.DrawTexture` 점 · 판은 정확 | 선형 색 공간에서 IMGUI 글자만 색이 sRGB → 선형으로 한 번 더 바뀐 것처럼 그려진다(개발 빌드 캡처 값이 정확히 c^2.2). 흰색에 가까운 글자는 거의 차이가 없어 잘 드러나지 않는다 | 글자 색은 선형 색 공간일 때 `colour.gamma`로 넘긴다(`NetMetricsOverlay.Label`). 개발 빌드 캡처로 점과 같은 색 확인, 에디터 Game 뷰는 사람 확인 전 | R521 |
| 71 | IMGUI 상자를 **처음 켤 때 게임이 1초 가까이 멈춤**(F3 측정 카드 0.9초. 방장이면 모두의 경기가 멈춘다) | Unity 6 IMGUI는 글자를 처음 재거나 그릴 때 그 글자를 만든다: 한글 한 글자 1.5~3 ms(개발 빌드, 그 뒤로는 어떤 크기 · 굵기든 0에 가까움), 글꼴의 첫 글자는 약 120 ms. `Font.RequestCharactersInTexture`로 미리 불러도 줄지 않는다(그 글꼴 텍스처와 따로). OS 글꼴 만들기(`CreateDynamicFontFromOSFont`) 자체는 2 ms | 상자가 붙은 첫 프레임(장면 시작)에 쓸 글자를 `GUIStyle.CalcSize`로 한 번씩 재 둔다(`NetMetricsOverlay.Warm`, 상자 자신의 문장 만들기를 샘플 숫자로). 다른 IMGUI 상자도 글자가 많으면 같은 방법 | R521 |
| 72 | **빌드(exe)만 Steam에 연결하지 못함**: Steam이 켜져 있고 로그인돼 있는데도 "Steam 초기화 실패. Steam을 실행하고 로그인한 뒤 다시 연결하세요"만 뜨고, 다시 연결해도 같음. 에디터 Play는 됨. Player.log에는 아무 말도 없음 | Steam은 자기가 띄우지 않은 프로그램에게서 App ID를 환경 변수 `SteamAppId`나 게임 옆 `steam_appid.txt`로만 받는다. 에디터는 프로젝트 루트(`steam_appid.txt` = 480)에서 돌아 되지만, **Unity의 File › Build Profiles 빌드는 그 파일을 복사하지 않는다**(Steamworks.NET의 빌드 단계도 안 함). 복사하던 것은 `ChessFight` 빌드 메뉴뿐이었다. Steam의 진짜 이유("No appID found")는 `SteamAPI.Init()`이 참/거짓만 돌려줘 화면 · 로그 어디에도 남지 않았다 | `SteamAppIdBuildStep`(빌드 후처리)이 모든 Windows · Linux 빌드의 exe 옆에 파일을 복사하고, `SteamSession.EnsureAppId`가 둘 다 없으면 초기화 전에 `SteamAppId`를 넣는다(exe 옆 파일 → 없으면 `DevAppId` 480). 실패하면 `InitEx`가 준 Steam의 이유를 `[ChessFight] Steam 초기화 실패` 경고로 Player.log에 남긴다. 빌드가 Steam에 못 붙으면 먼저 exe 옆 `steam_appid.txt`와 Player.log(`%USERPROFILE%\AppData\LocalLow\DefaultCompany\ChessFighter`)를 본다 | R523 |
| 73 | 미니게임에서 **썰매를 출구 벽 속까지 밀어야 끝남**(G 행차 회랑: 길 끝에서 가마가 판 끝을 1.1 m 넘어 팀 문 통로 안, 0.4 m 낮은 바닥 위에 떠 있음. R524, 사용자 "마지막 구간은 룩이 있는 그 라인 후에 출구 벽 속까지 밀어야 되는 현상을 말하는거야") | 게임 규칙(Core `KingEscortPath`)의 끝점 u 20.3이 스테이션 바닥(u 0~20) 밖이었다. 코드로 지은 예전 방에서는 아무것도 없던 자리지만, R504 모델 작업이 북쪽 벽 앞면을 판 끝(u 20)에 맞추고 팀 문 통로는 0.4 m 낮은 바닥으로 이어져 끝점이 벽 두께 속이 됐다. 게임 숫자와 방 모델이 따로 바뀌어 어느 검사도 못 잡았다(썰매는 키네마틱이라 벽을 그냥 지나감) | 게임이 물체를 보내는 자리(길 끝 · 멈춤 자리)는 스테이션 바닥 안에 둔다(물체 반 크기만큼 안쪽). G는 Core 테스트로 고정(썰매 앞면 u < 20). 방 모델 · 벽을 옮길 때는 게임의 끝점 · 문 자리와 겹치지 않는지 캡처로 본다 | R524 |
| 74 | 여러 PC 공개 매칭에서 **참가자가 대기실 · 시작 순간에 말없이 튕김**, 방장 Player.log에는 아무 이유도 없음(11-09 빌드 시험) | 세 가지가 겹칠 수 있었다. (1) 시작이 방을 닫는데, 대기실이 성능 1등 PC로 넘어가는 동안(Steam 방 주인 이전 동안은 아무도 자리를 못 줌) 들어온 사람은 아직 자리가 없어 "자리가 없습니다" · "입장 승인 시간 초과"로 튕김. (2) 시작 순간 방장이 바뀌면 새 방장이 한 폴 전 명단을 게시해 막 앉은 사람이 빠짐. (3) 대기실 움직임 패킷이 12초 안 오면 `SteamMotion`이 조용히 `Cancel` — 파티원이면 파티 매칭 전체 취소. 어느 것도 Player.log에 안 남았다(`Fail`은 화면 글만) | R525: 시작이 자리 받는 중인 사람을 최대 8초 기다림, 새 방장은 방 명단부터 읽음, 대기실에서는 움직임 끊김으로 안 나감, 모든 퇴장 · 방장 교체를 `[ChessFight] 세션:` 줄로. 다음에 튕기면 그 PC의 Player.log(다시 켜면 Player-prev.log)부터 본다. 모의 Steam(`SessionFlowTests`)의 방 주인 이전 지연(`FakeSteam.OwnerDelay`)을 1~3초로 두면 재현된다 | R525 |
| 75 | **에디터에서는 보이는 효과가 빌드에서만 안 보임**, Player.log에 `셰이더가 없습니다(ChessFight/VFX/…)`(11-09 빌드, 대계단 홀의 떨어지는 말 · 샹들리에 · 환풍기) | 코드가 `Shader.Find(이름)`으로 셰이더를 찾아 재질을 만들었다. 에디터는 프로젝트의 모든 셰이더를 찾지만, 플레이어 빌드는 장면 · Resources · 그 의존물이 참조하는 셰이더만 넣고 `Shader.Find`는 빠진 것을 못 본다. 원래는 메뉴(ChessFight/VFX/Hazard/Build)가 만든 재질이 참조할 예정이었는데 그 메뉴 결과가 저장소에 없었다 | 이름으로 찾는 셰이더는 빌드가 참조하게 둔다: `Resources` 폴더에 두거나(스킬 효과 셰이더 방식) `Assets/Resources/VfxShaderKeep.asset` 목록에 넣고 `VfxShaderKeep.Find`로 찾는다. `Tools/run-tests-linux.sh --checks-only`가 `ChessFight/VFX/…` 이름을 검사한다. 빌드의 Player.log에서 "셰이더가 없습니다" · 분홍 재질을 먼저 본다 | R526 |
| 76 | 미니게임에서 **바닥에 놓인 물건을 잡기로 못 집음**(R528 B 판자를 처음 실제 잡기로 바꿀 때 Unity 사본 측정) / 재질 `.meta`를 복사해 새 재질을 만들 뻔함 | 서 있는 폰의 손은 잡기 키를 누르면 0.40 ~ 0.48 m 높이로 앞에 나오고, 잡기 반경은 0.25 m(+ 접촉 0.05 m)라 높이 0.12 m 판자 윗면에 닿지 않는다(0.34 · 0.68 m 더미는 닿음). 또 `Assets/Resources/PawnRushMiniGames/Materials`의 `.mat.meta` 73개는 meta 형식이 아니다(첫 줄이 `fileFormatVersion`이 아니라 재질 내용 조각, R502~R507 아트 커밋 그대로 — Unity는 지금 그대로 불러옴) | 바닥 물건을 집는 게임은 손의 물리 쥐기 대신 "잡기 키 + 손에서 N m 안"으로 판정한다(`PlankBridge.PickReach` 0.5 m, `IMiniGamePawn.GrabHeld`). 새 재질 meta는 그 폴더 것을 복사하지 말고 `NativeFormatImporter` 형식으로 새로 쓴다(예: `PR_Mid_WoodKit_Maple.mat.meta`) |
| 77 | **어떤 PC에서만 질주(Shift) 중 점프(Space)가 안 됨**, 서서 · 걸으며는 됨(11-09 빌드 시험, 참가자 PC들; 사용자는 "키 3개 이상"으로 봄) | Unity는 입력기(IME)를 Windows에 맡겨 둔다(`Input.imeCompositionMode` Auto, 게임 코드는 정하지 않았음). 한국어 Microsoft 입력기는 **Shift+Space를 한/영 전환 키**로 쓰는 설정이 흔하고, 그 창에 입력기가 켜져 있으면 Shift+Space를 입력기가 가져가 Space가 게임에 안 온다(PC마다 설정이 달라 어떤 PC만) | 게임 중엔 입력기를 끈다: `ImeGuard`(Game)가 시작부터 Off, `ImeGuard.Watch(텍스트필드)`로 등록한 입력칸에 키보드가 있을 때만 On(R530). 새 입력칸을 만들면 Watch에 등록할 것(한글 입력이 필요하면 꼭) |
| 78 | **가만히 서 있던 폰이 갑자기 수백 ~ 수천 m/s로 하늘로 튕김**(11-09 빌드 시험 "진자에 튐", 정원 선착장 · 둑; 진자 · 로봇 팔 탓으로 보였음) | 움직이는 장애물(`Obstacle`)은 키네마틱 몸을 `MovePosition`으로 옮기고 미리 충돌(`ContinuousSpeculative`)을 쓴다. 자세 함수가 **한 프레임에 크게 건너뛰면**(정원 보트가 고리 끝 |x| 24에서 반대쪽 끝으로: 48 m / (1/120초) ≈ 5,760 m/s) 그 건너뜀을 움직임으로 쓸고, 그렇게 빠른 몸의 미리 충돌 범위가 수십 m로 커져 멀리 서 있는 폰까지 쳐 낸다(보트는 물속 9.8 m 아래인데도). 방장은 코스 아래로 떨어진 폰만 되돌려 하늘의 폰이 남았다 | 자세가 끊기는 순간은 `Obstacle.JumpsBetween`으로 '끊김'이라고 알린다(그러면 쓸지 않고 그 자리에 놓음 — 마차뜰 화물 · 문 · 순회 마차가 이미 씀, R531에 정원 보트). 새 장애물의 자세 함수에 `%`(고리) · 순간이동이 있으면 꼭. 안전망: 골반 50 m/s를 넘은 폰은 곧바로 체크포인트로(`PawnRushRunaway`, R531) |
| 79 | **방장이 아닌 PC의 화면이 방 상태를 틀리게 읽음**(R533에서 발견: 입장 화면의 인원 줄이 방장 아닌 PC에서 "0 대 0") | `SteamSession`의 자리 예약 장부(`reservations`)와 자리 못 받은 사람 수는 방 주인(물리 담당) PC에만 있다. 그것을 읽는 속성(`TeamCount` · `TestBots` · `SeatingJoiners`)은 다른 PC에서 0을 돌려줬다 | 화면에 쓰는 값은 방 데이터에서 읽게 한다: 인원 = 6 − `free0` · `free1`, 자리 못 받은 사람 수 = 방장이 쓰는 `seating`(R533). 새 화면 값을 만들 때 그 값이 방 주인 PC에만 있는지 먼저 본다(R533부터 방장(관리)은 방 주인이 아닐 수 있다) |
| 80 | **경기 장면을 나중에 띄운 PC는 그 전의 일을 모른다**(R538에서 발견: 돌아온 PC가 물리 담당이 되면 떨어진 폰을 출발 칸에 되살릴 뻔함) | 폰 러쉬의 체크포인트는 PC마다 자기 물리가 트리거를 지나는 것을 보고 기록했다(R502: 새 물리 담당도 알게 하려고 모든 PC에서). 그런데 경기 도중에 장면을 띄운 PC(돌아온 사람, R536 전의 빈자리 입장)는 이미 지나간 트리거를 볼 수 없어 모든 폰의 체크포인트가 '없음'이다. 그 PC가 물리 담당이 되면(R536은 좋은 PC에게 바로 넘긴다) 누가 떨어질 때 출발 칸으로 보낸다 | '모든 PC가 스스로 알아낸다'는 값은 늦게 온 PC에게 없다. 그런 값은 코스 상태에 실어 보낸다(R538: 자리별 체크포인트 · 기물, `PawnRushNetState` CFP6 — 매번은 아니고 바뀔 때와 가끔). 새 경기 상태를 만들 때 '경기 도중에 장면을 띄운 PC도 이 값을 갖게 되는가'를 본다 |
| 81 | **38번이 다시: 참가자만 대관홀 마지막 유리 발판에서 투명 벽에 막힘**(11-11 팀원 온라인 시험, 물리 담당은 지나감, 오프라인은 괜찮음) | 7구간 판(R508 · R517, 구간 사이 복도 10 m)은 약 540 ~ 580 m까지 간다. 래그돌 스냅샷 · 스킬 패킷의 위치는 R124 뒤에도 ±320 m(16비트)라, 320 m 너머의 말은 참가자 화면에서 320 m 선에 붙어 그려졌다. 정원으로 시작한 판에서는 대관홀 안 z 118.5(마지막 유리 줄), 마차뜰로 시작한 판에서는 z 72쯤이 그 선이다. 38번의 규칙("맵 전체가 범위 안에 드는지 본다")은 코스 하나를 올릴 때 지켰지만, 구간을 이어 붙인 판이 길어질 때는 아무도 다시 보지 않았다. 디자인 차이(main · seoungtest 대관홀)와는 상관없다 | 위치를 Core `WirePoint`로(R541): 가로 x · z 24비트 1 mm 단위 ±8388 m, 높이 y 16비트 ±320 m, magic `CFRE` · v36(말 65 → 67바이트, 6명 60번은 그대로). 판을 만들 때 구간 끝이 범위에서 가로 200 m · 높이 60 m 안쪽으로 들어오지 않으면 `PawnRushRound`가 빨간 오류를 남긴다. **판에 구간 · 복도를 더하거나 판을 길게 · 높게 만들 때도 `WirePoint` 범위를 본다.** 소드 파이트 칼 상태(`SwordWire.PositionRange`)는 경기장 안이라 ±320 m 그대로 — 큰 경기장을 만들면 같이 본다 |
| 82 | **개수 · 자리가 정해진 채 한 덩어리로 구운 모델은 그 게임의 규칙을 못 바꾸게 한다**(R543: 종탑 6개를 제자리에 구운 `E_StationEnv.fbx`, 막대 4개를 한 메시로 합친 `D_Capstan_Bars.fbx` — 탑 수 · 막대 수를 인원수에 맞추려니 충돌체만 옮겨지고 그림은 옛 자리에 남을 뻔함) | 게임 코드가 만드는 상자는 숨기고 모델 하나를 통째로 걸어 둔 방식이라, 코드의 배치를 바꿔도 화면에는 드러나지 않는다(컴파일 · 자동 검사 모두 통과) | 개수나 자리가 달라질 수 있는 것은 **낱개 모델**을 내보내 게임 오브젝트마다 건다(`E_Tower_9` · `D_Capstan_Bar`, `MiniGameModels.Library` · `.Capstan`). 미니게임의 배치를 바꾸기 전에 `MiniGameModels.<방>.cs`가 무엇을 통째로 거는지 먼저 본다. 방 모델이 차지한 자리(2층 회랑 · 샹들리에 · 벽 책장)는 Blender로 FBX를 열어 잰다(R543: 회랑이 방 안으로 1.3 m, 샹들리에 반지름 1.5 m · 바닥 10.3 m). 덤: Unity 배치 점검을 `-nographics`로 돌리면 F 무도회장의 거울(RenderTexture)이 오류를 내 런타임 점검이 FAIL로 끝난다 — 그래픽을 켜고 돌린다 |
| 83 | **작업하는 동안 다른 사람이 `main`에 같은 요청 번호를 먼저 올림**(R543, 11-11: 시작할 때 HANDOFF의 '다음 빈 번호' R542로 코드 주석 · 테스트 이름 · 문서 · 그림 폴더 이름까지 다 적었는데, 푸시 직전에 fetch해 보니 팀원의 R542 커밋(경기 이름표)이 먼저 올라와 있었다) | HANDOFF의 다음 번호는 작업을 **시작한 순간**의 값이다. 몇 시간 걸리는 작업 사이에 `main`은 움직인다(팀원 · 다른 AI 채팅). 둘 다 문서 맨 위에 끼워 넣으므로 HANDOFF · VALIDATION · HISTORY · REQUIREMENTS는 늘 충돌한다 | 문서를 마감하기 전과 커밋 전에 `git fetch origin main` → `git log HEAD..origin/main`으로 번호와 겹치는 파일을 본다. 번호가 겹치면 **내가 더한 줄에서만** 바꾼다(`git diff -U0 HEAD`의 추가 줄 범위만 — 통째로 바꾸면 seoungtest가 같은 번호로 남긴 기록까지 바뀐다; 새 파일 · 폴더 이름 · 링크 앵커 `#…-r543-…`도 함께). 충돌한 문서는 상대 것을 그대로 받고(`git checkout --ours`, rebase 중에는 ours가 원격) 내 문단 · 표 · 줄을 그 위에 다시 얹는다. 합친 뒤 테스트 · 전체 컴파일을 다시 돌리고 푸시한다 |
| 84 | **작전 회의실 컨베이어를 겨눈 탄이 갑판 위 0.31 m 허공에서 터졌다**(R616 사본 점검이 "400발 중 400발이 갑판 위가 아님"으로 잡음, R454부터 있던 것). 같은 조사에서: 큰 문 조형은 문짝이 따로 없는 한 덩어리 메시였다 | 컨베이어 갑판의 충돌 상자(`Conveyor collision`)는 지을 때 캐리지 위 0.06 m에 놓였다가 **첫 물리 스텝에** `LibraryConveyorSurface`가 벨트 판의 걷는 면으로 0.31 m 내려 맞춘다. `LibraryRookTurret.Start`는 그 전에 갑판 높이를 재서 계속 썼다. 문 조형(`V09_Arched_double_door`)은 UV 없는 점토 한 덩어리(삼각형 24,000개)에 그림을 물체 원점 기준으로 투영(`PR_LibraryFacade`)한 것이라 "문짝 노드"가 없다 | 포탑은 갑판이 맞춰진 뒤(`LibraryConveyorSurface.Fitted`)에 높이를 재고 그때부터 쏜다. **Play 때 한 번 자리를 고쳐 잡는 물체의 위치를 다른 스크립트의 `Start`에서 재서 기억하지 말 것.** 탄착 · 높이 같은 것은 눈으로 안 보여도 배치 점검에서 "어디에 떨어졌나"를 숫자로 확인한다(`WarRoomEndingValidation`). 한 덩어리 조형을 움직이는 부품으로 쓰려면 런타임에 상자로 잘라낸다(`Course01v4Builder.CutDoor`: 삼각형을 상자 면에서 나눠 가장자리가 곧음) — 튀어나온 부속(문고리)이 자르는 면 앞에 남지 않는지 사진으로 확인하고, 자른 조각은 원래 물체와 같은 자리 · 축의 자식으로 둬야 투영 그림이 그대로 따라온다. TextMesh 글씨(`YardKit.Label`)는 벽 · 문을 뚫고 보이므로 문 뒤에 표지를 두지 않는다 |
| 85 | **Steam 방 기록을 쓰고 같은 순간에 방 주인을 넘기면 그 기록이 사라질 수 있다**(R644, 11-14 팀 시험: 대기실 물리 담당이 3 ~ 4초마다 왔다 갔다, 방이 터짐). `SetLobbyData`는 "조금 뒤에 묶어서" 보내고 `SetLobbyOwner` · `LeaveLobby`는 바로 보낸다(Steamworks 문서의 표현, 실제 순서를 로그로 확인한 것은 아님 · 가짜 Steam에 이 순서를 넣으니 증상이 그대로 재현됨). 방 기록은 방 주인 것만 받으므로 늦게 도착한 기록은 버려진다 | 기록을 쓴 뒤 **받는 쪽이 그 기록을 읽고 답할 때까지**(자기 member data `wclaim` / `claim` = 기록의 번호) 방 주인을 넘기지 않는다. 나가는 PC의 마지막 기록에는 기대지 않는다(남은 PC들이 순서대로 이어받는다). 가짜 Steam: `FakeSteam.DataDelay` |
| 86 | **물리 담당이 같은 PC로 되돌아오면 스냅샷 번호가 0부터 다시 시작해 다른 PC가 전부 버렸다**(R644). `SteamMotion.OnHostChanged`가 `tick = lastSnapshot`인데, 잠깐 물리 담당이 아니었던 PC는 그사이 받은 것이 없어 0이었다. 물리 담당이 바뀐 줄 모르는 다른 PC는 옛 큰 번호를 들고 있어 새 스냅샷을 옛것으로 버렸고, 대기실에서 물리 담당이 12초 넘게 "안 들리는" 상태로 있다가 경기가 시작되는 프레임에 나갔다(`Started`는 이미 참, `Loading`은 아직 거짓) | `tick = Math.Max(tick, lastSnapshot)`, 경기가 시작되는 순간 침묵을 새로 센다. 경기 씬 링크(`HostWatch`)에도 같은 모양이 있는지는 보지 않았다 |
| 87 | **Git Bash의 `sed -i`는 파일의 CRLF를 LF로 바꾼다**(R644: 시험 파일 전체가 LF가 됨) | C# · 문서를 고칠 때는 Edit 도구나 `newline=''`로 여는 파이썬을 쓴다. 바뀌었으면 `unix2dos`. heredoc 두 개를 `||`로 잇는 것도 안 된다(뒤 명령이 입력을 못 받아 대화형으로 멈춤) |
| 88 | **코드로 빈 장면에 맵을 지은 시험의 폰은 폰 러쉬 움직임 없이 달렸다**(R661: R660 마차뜰 시험 봇) | `PawnRushCourseSkills`(폰 러쉬 점프 · 중력 · 0.25 m 자동 턱 오르기 · 모서리 도움 = `PawnRushPhysicsParams`, 기물 스킬)는 `CourseSkills.PawnRush`가 켜진 채 플레이테스트 스포너가 있는 코스 장면이 열릴 때만 스스로 붙는다. 빈 장면에서 Play한 뒤 `PawnRush`를 켜면 아무도 붙이지 않아 공용 래그돌 움직임이 된다(0.55 m 턱 앞에서 점프가 계속 미끄러져 원인을 맵에서 찾게 됨) | 장면을 코드로 짓는 시험은 `PawnRushCourseSkills`를 직접 붙인다(`CarriageYardBotTest.Build`: 어셈블리 참조가 없으면 형식 이름으로 찾아서). 결과 기록에 "Pawn Rush movement and skills: … added" 줄이 있는지 본다 |
| 89 | **넘어뜨린 폰을 "그 물체를 통과하게" 해 둔 사이 일어나 걸어가면 물체 위가 아니라 속으로 들어간다**(R662 시험 봇: 승강대 판 속에 1.5초 넘게 선 봇, 조급한 봇이 같은 판에 7.4초마다 다시 맞음. 같은 판에서 우물 사이 기둥을 대각선으로 뚫고 가려던 봇은 판 밑에 남아 7.4초마다 맞음) | `YardImpact`는 넘어뜨린 폰이 그 물체와 부딪히지 않게(ghost) 두고, 경계 상자 + 0.1 m가 겹치지 않거나 `ghostSeconds`가 지나야 되돌린다. 바닥에 앉는 판 가장자리 0.1 m 안에 누운 폰은 3초 동안 판을 통과하고, 그사이 일어나 판으로 걸어가면 판 속에 선다. 또 우물 깊이(2.4 m)는 내려오는 판에 맞고 판이 닿기까지(약 0.7초) 밀려서 다 빠져나갈 수 있는 거리가 아니다. 밀기의 옆 몫(15%)은 판 가운데에서 바깥 = 기둥 쪽이었다 | 바닥에 앉는 물체는 `liftOut`: 물체가 멈추면 실제로 박힌(`Physics.ComputePenetration` 2 cm 넘게) 폰만 위로 들어 올리고(0.5초마다 다시), 박히지 않은 폰은 바로 되돌려 그 위로 올라서게 한다. 기둥 옆에서는 밀기를 곧장 바깥으로(`alongShare` 1). 물체가 내려오는 동안에도 그 발자국 아래에 있는 동안은 통과를 유지하고(`Beneath` — R662 검토: 판보다 5 cm 넘게 아래에 누운 폰은 '겹침' 검사에서 빠져 판이 닿기 전에 통과가 끝났다), 멈췄다 다시 움직이는 물체(크레인 짐)는 통과 시간을 멈춤보다 길게(4초). 물체에 얹힌 단단한 장식(자루)도 통과 대상에 넣거나 그림으로만 둔다. 시험 봇의 "몸이 무언가 속 1.5초" 이상 검사는 오래 갇힌 것을 찾지만 짧게 눌리는 것은 못 잡는다 — 검토로 본다 |

## 22. 빠른 발도 시 물리 칼이 수납 방향으로 돌아감 (R50)

R50 실행 로그에서 수동 설정했던 무게중심이 검날 중앙 `z=0.5`로 되돌아가고, 발도 첫 프레임의 방향도 수납 방향을 유지했다. 0.1초 뒤 조준 오차 약117도였지만 충분히 기다리면 정렬돼 이전 느린 검사에서는 놓쳤다. 초기화 순서가 중요하다.

- 충돌체를 먼저 켠 뒤 **표시 Transform와 Rigidbody 양쪽에 시작 자세**를 설정한다. 이후 동적인 베기는 순간 회전이 아니라 torque로 계산한다.
- `automaticCenterOfMass`와 `automaticInertiaTensor`를 명시적으로 끄고, 발도 때도 손잡이 지지 무게중심/회전 관성을 재설정한다. API 의미는 [Unity 6.3 automaticCenterOfMass](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Rigidbody-automaticCenterOfMass.html), [automaticInertiaTensor](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Rigidbody-automaticInertiaTensor.html) 참고. 여기의 재초기화 현상은 이 프로젝트 실행에서 측정한 것이다.
- **10회 수납/발도 각각 0.1초 시점**의 실제 칼 방향과 무게중심/자동 계산 플래그를 검사한다. 단순히 Drawn=true 또는 1초 뒤 안정화만 검사하지 않는다.
- 접촉 콜백이 아닌 다음 FixedUpdate에서 처리한다. 공유 Pawn·카메라·튜닝을 이 문제 때문에 바꾸지 않는다.

## 23. 느린 칼 접촉의 반동을 강한 베기로 오인 (R51)

실제 검의 회전 에너지만 제한한 첫 실행은 **49/1**이었다. 느린52°/초 드래그에서 충돌 반동이 빠르게 계산돼 명시적 칼 타격/넘어짐이1회 발생했다. **평활한 조준 입력 속도도 요구**한 다음 실행은50/0, 느린 접촉681회 중 타격0/넘어짐0이었다. 물리 반동과 플레이어의 공격 의도를 구분한다.

- 약한 접촉 시험은 실제 겹침/접촉이 있었는지와 `Hits`·`Knockdowns`·최종 Active 상태를 함께 검사한다. 칼이 빗나간 것만으로 통과시키지 않는다.
- 강한 베기는 카메라 보정까지 거친 입력으로도 명중을 검사한다. 아군/부활 보호 시험에도 강한 동작을 사용한다.
- 공통 래그돌의 충돌/넘어짐 튜닝은 그대로 둔다. 판정 임계값과 손맛은 사용자/2PC 재확인이 필요하다.

## 24. Blender → Unity FBX가 반 바퀴 돌아 들어옴, Blender 배치 목록이 (0, 0, 0) (R256)

- **증상:** 엔드게임 모델을 배치 목록 그대로 놓으니 바닥이 z 반대쪽(S1 바닥이 z −7)에 있고, 난간 · 홀 장식은 모두 원점에 몰림.
- **원인 1:** Blender FBX 내보내기(앞 −Z, 위 Y)를 Unity가 가져오면 메시가 (x, y, z) → (−x, y, −z), 즉 Y축 180° 돈다. 대칭인 장치 스킨에서는 안 보여서 늦게 찾음.
- **해결 1:** Unity에서 놓을 때 배치 목록의 회전 뒤에 180°를 더 돌린다(`Course01v4Builder.WarRoomModels.FbxTurn`).
- **원인 2:** Blender에서 `obj.location`을 정한 직후 `obj.matrix_world`는 depsgraph 갱신 전이라 옛 값(0)이다. 또 타이밍 MP4가 장치에 단 드라이버 · 키는 그 뒤 `rest()`로 놓은 자리를 덮어쓴다.
- **해결 2:** 부모 없는 물체는 `location`을 읽는다(`eg_bl_scene.record`), MP4 뒤에 드라이버 · 키 · 프레임 핸들러를 지운다(`eg_bl_anim.clear`). 배치 목록을 다시 내보낸 뒤 Unity 메뉴로 다시 가져온다.

## 25. 합쳐진 메시에서 떼어낸 움직이는 부품이 고정 부분 조각을 데려감 (R277)

- **증상:** 정원 광장에서 회전봉이 돌 때 화단 안쪽 경계석이 뜯겨 나가는 것처럼 틈이 생기고, 조각이 회전봉과 함께 돈다(사용자 영상, 11-01).
- **원인:** R275에서 통합 광장 메시의 회전봉을 따로 떼어낼 때 반지름 기준 선택에 경계석 고리(13.2~13.8m)와 허브 바닥 고리(2.5~3.1m) 조각이 함께 들어갔다. 회전봉 메시 충돌체에도 그 조각이 들어가 바닥 근처에서 캐릭터를 밀었다.
- **해결:** 떼어낸 메시를 연결 조각(island)별로 반지름·높이로 나눠 본다. 고정 부분 조각은 쉬는 자세(프레임1) 그대로 고정 오브젝트로 되돌린다(`ArtSource/PawnRush/Garden/build_v21.py` 1a2). 떼어낸 뒤 **프레임1과 몇 초 뒤를 위에서 렌더해 비교**하면 바로 보인다.

## 26. `Physics.RaycastAll`은 거리순이 아님 (R278)

- **증상:** 시험 씬 구역 G(정원)의 시작점이 출발 발판이 아니라 다른 높이에 잡힘(사용자: 시작점이 바닥에 안 맞음).
- **원인:** `SeoungTestCourse.TryFloor`가 `RaycastAll` 결과의 첫 바닥을 썼는데, 결과 순서는 정해져 있지 않다. 발판 아래 해자 기단(-2m) 등 겹친 바닥이 먼저 나올 수 있다.
- **해결:** `distance`로 정렬한 뒤 첫 바닥을 쓴다. 여러 겹 바닥이 있는 맵에서 `RaycastAll`을 쓸 때는 항상 정렬한다.

## 27. GLB 메시를 깎아 메우면 사용자 지정 법선이 남아 얼룩이 생김 (R279)

- **증상:** 원형 광장 구멍을 지우고 평평하게 메웠는데 렌더에 작은 방사형 어두운 얼룩이 남음(형상은 완전히 평평).
- **원인:** 받은 GLB 메시에 `custom_normal`이 있어, 남은 모서리(corner)의 법선이 옛 구멍 테두리 쪽으로 기운 채 유지됨. 평면 셰이딩으로 바꿔도 사용자 지정 법선이 우선한다.
- **해결:** 수정 부위의 위쪽을 향한 면 모서리 법선을 (0, 0, 1)로 다시 정해 `normals_split_custom_set`(`build_v23.py` 1번). Unity는 FBX 법선을 가져오므로(normalImportMode 0) Blender에서 고쳐야 한다.

## 28. 버전마다 Resources 모델 이름을 바꾸면 저장된 씬이 지워진 파일을 가리킴 (R282)

- **증상:** Pull 뒤 시험 씬의 정원이 통째로 안 보임(사용자: "맵이 사라졌어").
- **원인 후보:** 정원 FBX를 `RoyalWaterGarden_v2x.fbx`로 버전마다 새로 넣고 이전 파일을 지웠다. 메뉴로 지어 저장한 씬의 정원은 이전 FBX의 메시를 GUID로 가리키므로, 다시 짓기 전까지 모두 Missing이 된다. 또 `SeoungTestCourse.Build`는 루트를 꺼 둔 채 구역을 짓기 때문에 구역 하나가 예외를 내면 맵 전체가 꺼진 채 남았다.
- **해결:** 이름(과 GUID)을 `RoyalWaterGarden.fbx` · `RoyalWaterGarden_Motion.json`으로 고정하고 내보내기가 덮어쓴다. 구역마다 try/catch, 루트는 finally에서 켠다. 모델을 못 읽으면 LFS 포인터(수백 바이트)인지 검사해 알린다.

## 29. 셰이더 전역 배열은 처음 정한 크기가 편집기 세션 내내 고정됨 (R283)

- **증상(예상):** `Shader.SetGlobalVectorArray`로 넘기는 배열 길이를 늘렸는데(정원 착수선 12 → 24), 이미 열려 있던 Unity에서는 뒤쪽 항목이 셰이더에 안 들어가거나 크기 경고가 뜬다.
- **원인:** Unity는 전역 배열의 크기를 처음 설정할 때 정하고, 스크립트를 다시 컴파일해도 그 세션 동안 바꾸지 않는다.
- **해결:** 크기를 바꿀 때는 전역 이름도 바꾼다(`_GardenSplash*` → `_GardenLanding*`). 이름을 못 바꾸면 Unity를 껐다 켠다.
- **같이 겪은 것(Blender 조사):** `scene.ray_cast`는 렌더에서 숨긴 물체와 커브(`V07 … lip foam`)도 맞힌다. 맞은 물체 이름 · 종류를 함께 출력해 확인할 것.

## 30. Blender의 면 하나짜리 메시는 Unity에서 반쯤 사라질 수 있음 (R284)

- **증상:** 정원 분출구의 어두운 입구(`V26 | spout shadow …`, 면 하나) 9개 중 4개가 Unity에서 안 보여 입구가 벽으로 막혀 보였다. Blender 렌더에서는 모두 보인다(Blender는 뒷면도 그림).
- **원인:** `bmesh.ops.recalc_face_normals`는 닫히지 않은 면 하나의 앞뒤를 정할 기준이 없어 방향이 제각각이다. Unity 셰이더는 뒷면을 잘라 낸다.
- **해결:** 면 하나짜리 판은 보는 쪽 방향을 직접 정해 `reverse_faces`로 맞춘다(`build_v27.py`). 확인은 Blender 렌더가 아니라 월드 법선과 바깥 방향의 내적으로.
- **같이 겪은 것:** 아주 얕은 물(정원 수조 3cm)에 깊은 물과 같은 물결 높이를 주면 골마다 바닥이 물 위로 튀어나온다. 물 높이 아래 바닥까지의 깊이를 재고, 얕은 물은 물결이 작은 재질을 따로 쓴다.

## 31. 정원의 V19 돌 블록은 메시 하나를 같이 씀 (R287)

- **증상:** 정원 테라스 판 2장의 메시 꼭짓점을 고쳐(안쪽 끝 줄이기) 내보냈더니, 테라스 판 사이가 벌어지고 저수지 · 광장 · 길 등 상관없는 `V19 |` 구조물 수십 개의 크기가 바뀌었다(승규 님: "구조물이 빠지거나 그래").
- **원인:** `V19 |` 블록은 모두 같은 깎은 모서리 상자 메시(꼭짓점 10706개)를 공유하고, 크기는 물체 변환(배율)으로 정한다. 메시를 고치면 그 메시를 쓰는 모든 블록이 바뀐다.
- **해결:** 구조물은 물체 변환만 바꾼다(옮기기). 모양을 꼭 바꿔야 하면 `o.data = o.data.copy()`로 먼저 떼어 낸다. 고친 뒤에는 이전 판과 모든 물체의 경계 상자를 비교해 "그대로 / 통째로 옮김 / 지움" 말고 다른 변화가 없는지 확인한다.

## 32. 정원을 다시 내보내면 이미 지은 씬이 엉뚱한 부품을 꾸밈 (R287)

- **증상:** 승규 님 Unity에서 정원이 엉망(갈색 판이 물 위로, 숨은 충돌 판이 보임, 성벽 · 탑이 흩어짐). 씬은 첫 v30 내보내기로 지어 저장됐고, 그 뒤 같은 `Version`으로 두 번 더 내보냄.
- **원인:** FBX 부품 이름이 `GW_0000`처럼 정렬 순서 번호였다. 물체 하나를 더하거나 빼면 뒤 번호가 모두 밀리고, 저장된 씬은 재질 · 충돌체 · 렌더러 끔 · 움직임 대상을 이름으로 붙들고 있어 다른 메시에 붙는다. `Version`이 같으면 씬을 다시 짓지 않는다.
- **해결:** 부품 이름을 Blender 이름의 해시로(`export_unity_v30.py`: `GW_` + sha1 12자리) — 물체가 더해지거나 빠져도 다른 이름은 그대로. 정원 FBX/JSON을 다시 내보낼 때마다 `SeoungTestCourse.Version`을 올린다(같은 R 안에서도).

## AI 도구 작업 시 주의

- **R496 사용자가 보는 기존 프로젝트를 유지:** 이 사용자는 `C:\Users\dua07\GitHub\ChessFighter`에서 `main`을 직접 확인하도록 명시했다. 수정 중인 파일 보존을 이유로 새 워크트리를 만들어 결과 위치를 바꾸지 않는다. 먼저 외부 사본·해시·patch·명명 stash·원래 브랜치로 보존한 뒤 같은 프로젝트를 전환한다. 당시 C 프리팹은 main에 없는 `EarlyPlaza`를 참조하므로 stash 전체 자동 적용은 Missing Script를 만들 수 있다. 기존 보관 worktree가 main을 점유하면 파일을 삭제하지 않고 같은 HEAD에서 detach하여 점유만 해제한다. 앞으로 별도 worktree를 열라는 R313 안내 대신 고정 경로/main을 따른다(T13). LFS 필터를 끈 상태에서 `.blend`·WAV가 modified로 보이면 실제 SHA256과 HEAD LFS oid를 대조하고 일치 파일을 되돌리거나 다시 저장하지 않는다.

- **R313 GitHub Desktop 작업 폴더와 Unity 프로젝트 루트 불일치:** Desktop의 `api-bridge-main`은 `C:\Users\dua07\GitHub\ChessFighter\.worktrees\api-bridge-main`의 `main`이고, Unity는 원래 `C:\Users\dua07\GitHub\ChessFighter`의 `claude/bold-johnson-8ez95n`을 열고 있었다. 전자는 R312 미니게임10종·메뉴를 갖고 후자는 R155 프리팹2개만 가져 제보 화면과 일치했다. Pull은 선택한 폴더에만 반영된다. **Repository → Show in Explorer**가 여는 폴더와 Unity 프로젝트 루트를 대조하고 Hub **Add project from disk**로 같은 폴더를 연다. 이름이 같아 창 제목만으로 구분하지 않는다. 원래 사용자 수정2개를 보존하고 경로를 바로잡으며, 기존 브랜치를 강제로 바꾸거나 생성기로 자산을 덮어쓰지 않는다. 올바른 폴더의 별도 Unity에서 실제 저장 시험 씬 Start·C 궁전·캐릭터·HUD를 AI가 관찰했지만 사용자 입력을 감지한 뒤 숫자키·팀 전환은 더 조작하지 않았다. 화면 관찰과 사용자 직접 퍼즐 성공은 구분한다. [실제 경로·순서·결과](../PawnRush/PAWN_RUSH_MINIGAME_SECTIONS.md).

- **R312 구운 프리팹과 실제 실행의 차이:** 게임의 비직렬화 배열·참조는 저장만으로 복구되지 않아 Play에 Game socket만 재설치한다. A판 정적 캐시는 구간 인스턴스로 묶고 비활성 계층의 다른 팀도 연결한다. `ArenaDressing`처럼 별도 MonoBehaviour를 다른 이름의 파일 안에 두면 저장된 컴포넌트의 스크립트를 잃을 수 있어 동일 이름 파일로 분리했다. OS 동적 폰트/atlas는 저장용 기본 폰트와 live 바인딩을 분리하고, 자산 참조 검사는 ExecuteAlways 실행 전 영속 프리팹에서 한다. 재질/메시 캐시 원본을 자산화하지 말고 복제한다.

- **R312 편집기 작업/검사의 범위:** 미리보기 굽기는 `NewPreviewScene`을 쓰며 새 Untitled 씬을 additive로 만들어 닫는 방식은 피한다. 시험 씬을 고칠 때 대상 active scene을 명시하고 복원하지 않으면 다른 씬의 RenderSettings를 바꾼다. batch 시작 직후 Play는 Unity SearchDatabase 초기화 예외로2회 실패했고, import/compile 완료 뒤2초 idle 후 시작하자 통과했다(실패 로그 보존·예외 필터 완화 없음). Unity 종료가 Temp를 지워 보고서는 `Logs/MiniGameValidation`에 남긴다. 오래된 Mono csc는 기존 C#9 문법을 못 읽으므로 Windows 전체 컴파일은 해당 Unity의 `NetCoreRuntime/dotnet` + `DotNetSdkRoslyn/csc.dll`을 먼저 쓴다. 강제 완료·참조/문 검사와 실제 플레이 입력으로 퍼즐을 푸는 검사는 구분한다.

- **R311 3D 설계의 일반화와 빈 컨트롤:** A는 공유판 하나, C는 전체 폭 해자라서 모든 게임을 같은 좌우 스테이션 반복으로 만들면 틀린다. 권양기처럼 낮은 소품도 완성된 길을 가릴 수 있으므로 도개교4m 접근폭과 장치 경계를 확인한다. 표시 버튼은 클릭 가능 여부만이 아니라 실제 표시 메시 수가 줄어드는지도 검사한다. 중후반에 비어 있던 주변장식 그룹의 버튼은 초반 전용으로 정리했다. 생성 이미지는 정확한 개수·경로·치수를 보장하지 않으므로 [모델링 지침](../PawnRush/PAWN_RUSH_MINIGAME_MODELING.md)·3D를 우선한다.

- **R310 로컬 3D 페이지 확인 범위:** 앱 브라우저가 로컬 페이지 접근을 정책으로 거부하면 다른 브라우저·전달 경로로 우회하지 않는다. 일반 브라우저에서 사용자가 열 HTML을 제공하고, 가능하면 장면 생성·좌표·카메라·팀 문을 별도로 검사한다. CPU로 만든 배치 그림은 브라우저 캡처가 아니며 실제 WebGL·마우스·모바일 확인을 대신하지 않는다. [미리보기 확인 범위](../PawnRush/PAWN_RUSH_MINIGAME_PREFABS.md#5-파일과-검사)에 구분해 기록한다.

- **R56 높은 계단/결승 시험:** 시각 단차만 촘촘히 배치하면 래그돌 치마·발이 모서리에 걸린다. 코스에 연속 경사 충돌면을 두고 시각 단차의 충돌을 끈다. 경사는 수평 회전 발판의 중심이 아니라 **가까운 모서리 높이**에 맞춰야 숨은 큰 턱이 사라진다. 위층 길이 아래층을 덮어 머리를 막지 않게 분리한다. 공통 조작을 바꿔 지형 오류를 가리지 않는다. 왕좌 게이지 검사는 실제 착지/점유를 기다리고, 탑 재진입 검사는 종료 시점만 보는 대신 비행 중 한 번이라도 실제 공중 발사가 있었는지와 이후 착지를 함께 검사한다.

- **R56 순서 차이의 실제 원인:** 계단 단독 통과만 보면 놓친다. 결승 후 다시 시작한 경우 두 번째 회전 발판 직전에 넘어지고, 일어나는 동안 남은 전진 속도로 바깥 가장자리를 넘어갔다. 위치·Ragdoll/GettingUp 기록으로 분리한 뒤, 넓은 길의 회전부 바깥에1m 난간을 추가했다. 같은 넘어진 경로에서 난간에 멈추고 실제로 회복해 통과하는지 재검사했다. 시험의 넉다운을 무시하거나 공동 물리 임계값을 바꾸지 않는다.

- **R55 이동 코스 시험:** 고정된 목표점을 좇으며 움직이는 발판 위에서 계속 점프하면, 실제 탑승이 아니라 물에 뛰어드는 시험이 된다. 도착 시점까지 기다려 걷기로 타고, 실제 `Riding`과 반대편까지 운반된 위치를 별도로 측정한다. 맵의 발판 끝은 육지와 여유 있게 겹치고 상단을15cm 낮춰 발과 정면으로 부딪히는 접합부를 줄였다. 시소 진입은 중앙 축으로 경로를 나눈다. 낙하한 뒤 **모드 예약을 남긴 채** Pawn만 순간 배치하면5초 뒤 옛 물 복귀가 다음 시험을 오염시킨다. 독립 지형 시험을 시작할 때 모드도 초기화하고, 앞선 실패는 그대로 기록한다. 최종 전체 시험에서도 시소 출구의 수평 좌표에 도착했지만 아직 공중이라 통과 인원이0인 실패가 있었다. 수평 거리만으로 종료하는 이동 도우미 뒤에는 **실제 착지와 출구 계수**를 함께 기다린다. 사용자가 보존하도록 한 움직이는 발판의 추가 점프 높이를 시험 편의로 제거하지 않는다.

- **R54 맵의 TextMesh 안내판:** 편집기에서 OS 동적 폰트로 생성한 프리팹은 폰트/atlas를 영속 자산으로 저장하지 못한다. 실행 시 폰트를 다시 연결하고 atlas 재생성 이벤트에 텍스처를 갱신한다. 기본 GUI 글자 재질은 벽을 뚫고 보여 여러 간판이 겹치므로, 맵 안내판에만 깊이 검사를 하는 글자 셰이더를 사용한다. 가까운 간판/전체 코스 렌더와 별도 HUD 렌더를 함께 확인한다. 공통 이름표 재질은 이 문제 때문에 바꾸지 않는다.

- **R54 상자 판정만 통과해도 미션이 플레이 가능한 것은 아니다.** 적을 상자에 순간 배치하는 검사는31개 통과했지만 실제 잡기/던지기 경로는0.8m 턱에 막혔다. 공유 물리를 바꾸지 않고 앞쪽 접근 경사를 추가해 실제 운반→득점까지 재검사했다. 규칙 검사와 물리적 달성 경로를 분리해 둘 다 검사한다.

- **R49 물리 칼:** 첫 실행에서 손에 연결한 긴 칼이 아래로 처지고 바닥을 파고들었다. 손목 제어의 무게 지지, 매끄러운 칼 접촉 재질, 바닥 아래로 향하는 불가능한 목표 제한을 모드 안에서 적용했다. 공유 중력/래그돌 튜닝을 바꿔 덮지 않는다. 칼 접촉은 콜백에서 기록만 하고 다음 FixedUpdate에서 처리한다. 실제 플레이어의 저공 베기·벽·12칼 검사를 실행하고 궤적/렌더도 본다.

- 쉘 heredoc 안에 복잡한 따옴표가 든 커밋 메시지를 넣으면 쉘 문법 오류가 난다. 메시지는 파일로 써서 `git commit -F`로 넣는다.
- `mcs`(Mono 컴파일러)는 최신 문법(튜플 분해, 괄호 식에 메서드 호출 등)을 못 읽는다. 래그돌 코드는 mcs로 컴파일되지 않는다. 그래서 `Tools/run-tests-linux.sh --compile`은 **Roslyn**(.NET 8 SDK의 csc, Unity와 같은 컴파일러)을 쓴다. 테스트 실행에만 mcs를 쓰므로 **Core·SteamSession·테스트 코드는 mcs가 읽을 수 있게**(이름 있는 튜플 대신 작은 struct) 유지한다.
- 참조 DLL이 Unity 2021.3이라 Unity 6에서 바뀐 이름(`linearVelocity`, `linearDamping`, `PhysicsMaterial` 등)은 스크립트가 임시 복사본에서만 옛 이름으로 바꾼다. 새 Unity 6 API를 쓰다 컴파일 검사가 실패하면 `unity6_to_2021`에 규칙을 추가한다.
- 이름 충돌: `CameraRig`의 속성 이름을 `Camera`로 두면 `UnityEngine.Camera` 타입을 가린다(`Target`으로 바꿈).
- Unity가 한 번 저장한 씬·프리팹에 생성기(`Tools/Generators/gen_scenes.py`)를 다시 돌리면 편집 내용이 사라진다.
- 이전 도구 시절: GitHub 연동 앱이 저장소 쓰기에 403을 냈다. 사용자가 GitHub Desktop으로 커밋·푸시해 해결했다. 권한 문제는 코드 오류가 아니다. 도구마다 쓰기 권한을 먼저 확인한다.
- 이전 도구 시절: 샌드박스의 headless Unity가 라이선스 IPC 문제로 실패했다. 이후 사용자 Unity Hub에서 빌드에 성공했다. 과거 장애를 지금의 검증 불가 사유로 재사용하지 않는다.
- Steam 로그인은 사용자가 직접 한다. 비밀번호·인증 코드·토큰을 문서나 저장소에 적지 않는다.
- **R111 Unity MCP `execute_code`:** Play에 들어가면 도메인을 다시 불러와 연결이 잠깐 끊기고, 명령이 실패하거나 다시 보내질 수 있다. 부작용 있는 명령(로컬 시험 방장 시작 등)은 "이미 있으면 안 함"으로 막는다. 막지 않았을 때 방장이 여러 개 떠서 UDP 47611이 "이미 사용 중"이었다. 빌드도 한 번에 하나씩 부른다.
- **R111 로컬 시험으로 지연을 잴 때:** 편집기 방장이 자기 화면을 연속 저장(`burst`)하면 약 3프레임/초로 느려져 스냅샷이 몰려 오고 신호가 최대 250 ms 늦게 그려진다. 시간은 저장 없이 `report`·기록 줄로 재고, 화면은 참가자 창만 저장한다. `ScreenCapture`는 프레임 끝에 저장된다.
- **R112 Unity 편집기 두 개(MCP):** `C:/Work/ChessFight`와 `C:/Work/ChessFight-SkillNet`이 함께 켜져 있으면 MCP 명령은 "지금 고른 쪽"으로 간다. 먼저 `mcpforunity://instances`를 읽고 `set_active_instance`로 고른 뒤, 명령 안에서도 `Directory.GetCurrentDirectory()`로 폴더를 확인한다(사용자가 다른 편집기에서 Play 중일 수 있다). Play에 들어간 직후 몇 초는 그 편집기가 목록에서 빠져 "not found"가 나는데, 다른 편집기로 넘어가지 않으니 잠깐 기다렸다 다시 부른다. 새 폴더의 첫 열기는 약 3분, 첫 빌드는 셰이더 때문에 약 2분 반 걸렸다.
- **R111 개발 명령과 지연 시뮬레이터:** 시험 명령 패킷까지 시뮬레이터를 지나면 손실 10%에 빠져 "10번 눌러 8번" 같은 틀린 결과가 나온다. 시험 도구의 패킷은 시뮬레이터를 건너뛰게 한다(`TypeDev`).

## 33. 낱개 조각으로 된 메시는 Decimate로 줄이면 구멍이 남 (R296)

- **증상:** 작전 회의실 벽 패널(`PR_EG_HallWallPanel`, 벽돌 수백 개)을 Decimate(collapse)로 줄였더니 LOD0은 벽돌이 뭉개지고, 먼 거리 LOD2는 면이 뒤집혀 렌더에서 검은 삼각형(Unity는 뒷면을 안 그리니 구멍)이 생겼다. 정원 V19 블록은 2,000 삼각형까지 줄이니 부드러운 음영이 넓은 평면에 사선 줄무늬를 남겼다.
- **원인:** collapse는 따로 떨어진 조각 사이도 합치고 경계를 지키지 않는다. 남은 큰 삼각형 위에서 부드러운 음영이 번진다.
- **해결:** 조각 모음 메시는 줄이지 않고 원래 LOD를 쓴다(`relod_r296.py`의 `KEEP`). 줄인 뒤에는 각진 모서리를 다시 정한다(`set_sharp_from_angle`, 정원 35° · 회의실 30°). 면 뒤집힘은 메시 자기 자신에게 면 앞 2 mm에서 법선 방향으로 광선을 쏴 뒷면에 먼저 닿는 넓이로 잰다. 예전 LOD0에 대고 재면 몇 mm 가라앉은 면도 뒤집힌 것으로 잡히고, 가장 가까운 면으로 재면 얇은 판(바닥 · 책)에서 틀린다. 줄이기 전과 후를 꼭 렌더로 비교한다.

## 34. Unity를 연 채로 LFS 바이너리를 받으면 `.meta`가 새 GUID로 바뀜 (R325)

- **증상:** 11-03 이 PC(seoungtest)에서 홀 · 도서관 · 정원 · 엔드게임 FBX와 도서관 WAV 83개의 `.meta`가 지워졌다가, Unity가 새 GUID · 기본 가져오기 설정으로 다시 만들었다. Console에 "Air cannon sound missing" 등.
- **까닭:** Unity가 켜질 때 LFS 파일이 아직 없어서 짝 없는 `.meta`를 지웠고, 파일이 들어온 뒤 새로 만들었다.
- **고침:** 새로 생긴 `.meta`를 커밋하지 말고 저장소 것으로 되돌린다: `git checkout -- <경로>.meta`(원격에만 있으면 그 브랜치를 먼저 맞춘다). 받기 · 체크아웃은 Unity를 닫고 하거나, 끝나자마자 `git status`에서 바이너리 `.meta`가 지워지거나 바뀌었는지 본다.

## 35. mkmeta로 만든 PNG `.meta`를 Unity가 큐브맵으로 가져옴 (R330)

- **증상:** R329의 카펫(`Assets/Resources/PawnRushGrandStairHall/HallCarpet.png`)이 안 깔리고 Console에 "카펫을 깔지 못했습니다". `Resources.Load<Texture2D>`가 null, `Resources.Load`는 Cubemap.
- **까닭:** `Tools/Generators/mkmeta.py`는 guid만 쓴 `.meta`를 만든다. 텍스처 설정이 없는 그 `.meta`로 Unity가 1024² PNG를 TextureCube로 가져왔다.
- **고침:** 텍스처는 가져온 뒤 설정을 확인한다. 열린 에디터가 있으면 `unity command get_import_settings --asset <경로>` / `set_import_settings --settings '{"textureShape":"Texture2D"}'`로 바꾸면 `.meta`에 `textureShape: 1`이 저장된다.

## 36. 시험 씬 구역은 지은 뒤 옮겨짐 — 셰이더에 월드 좌표를 지을 때 넣으면 어긋남 (R406)

- **증상:** R405 대계단 홀 돔의 금 모서리가 뼈대마다 들쭉날쭉(어떤 뼈대는 면 전체가 금, 어떤 것은 금 없음). R403 나선 금 문턱도 같은 까닭으로 엉뚱한 곳을 가리킴.
- **까닭:** `SeoungTestCourse`는 구역을 원점에서 지은 뒤 `Place`로 줄 자리(수십 ~ 수백 m 옆)로 옮긴다. 빌더가 그때 잰 월드 좌표(`_DomeCentre`, `_FootPoint` 등)를 재질에 넣으면 옮긴 뒤에는 틀린 점이 된다.
- **고침:** 위치 · 방향은 움직이는 물체 기준으로 들고 있다가 월드 값으로 다시 쓰는 `PawnRush/HallAnchoredMaterials`로 넣는다(`HallAnchors(hallModel).Add(재질, 속성, 월드 값, 방향이면 true, w)`). 높이 띠처럼 셰이더가 물체 원점 기준으로 재는 값은 괜찮다.

## 37. Unity가 FBX 재질 이름의 `|`를 `_`로 바꿔 가져옴 (R420)

- **증상:** 정원 광장 컨셉 장식이 Unity에서 바닥 마젠타 · 통나무 흰색 · 돌 주황. Editor.log에 "[정원] 컨셉 재질이 없습니다: …/GC___cream_stone".
- **까닭:** Blender 재질 "GC | cream stone"이 Unity에서 "GC _ cream stone"이 됨. 이름에서 " | "만 바꾸는 규칙으로는 `GC___cream_stone`이 되어 `Resources`의 `GC_cream_stone.mat`을 못 찾고, FBX가 만든 기본 재질(텍스처 없음)이 남음.
- **막는 법:** 재질 이름은 글자 · 숫자가 아닌 것 묶음을 밑줄 하나로 바꿔 맞춘다(`RoyalWaterGardenBuilder.ConceptMaterial`). 새 Blender 재질 이름에 `|`를 써도 되지만, Unity 쪽 찾기는 이 규칙으로만 한다.

## 38. 손으로 만든 Blender 면이 안쪽을 보면 Unity에서 사라짐 (R434)

- **증상:** 정원 로봇 허브가 Unity에서 깨져 보이고 속이 비침. Blender 렌더에서는 멀쩡함.
- **까닭:** Blender 렌더는 뒷면도 그리지만 Unity(URP Lit, Cull Back)는 그리지 않는다. bmesh에서 링을 잇는 `faces.new`로 만든 금 띠가 안쪽을 향해 있었다.
- **막는 법:** 손으로 만든 면은 `bmesh.ops.recalc_face_normals`로 법선을 바깥으로 맞춘다(gc_kit `Mesh.done`은 이미 함). 렌더로 확인할 때 모든 재질에 `use_backface_culling = True`를 켜고 가까이 찍어 본다.

## 39. 장식 면이 다른 면과 같은 평면이면 Unity에서 깜빡임 (R435)

- **증상:** 정원 수문 가로보 아래 · 문 기둥 · 수로 바닥이 카메라를 움직이면 반짝반짝 깜빡임.
- **까닭:** 두 면이 같은 평면(또는 몇 mm 차이)에 겹치면 깊이 버퍼가 어느 쪽을 그릴지 매 프레임 바뀐다(z-fighting). 금 띠 바닥 = 돌 가로보 바닥, 벽 홈 면 = 기둥 면, 수로 바닥 윗면 = 블록아웃 물 그림 − 5 mm였다.
- **막는 법:** 겹치는 장식은 최소 1–3 cm 떼어 놓는다(덧대는 쪽이 밖으로). 덮지 않고 남겨 두는 블록아웃 그림(물 · 화살표 · 유리 폭포) 바로 옆 · 밑에는 장식 면을 두지 않는다. 블록 뒤 줄눈 심은 블록보다 안쪽 · 짧게. 내보내기 전 `blender -b --python check_coplanar.py -- <Sample.blend> "*"`로 검사(R438). R474부터 검사기는 모든 방향의 면(비스듬한 벽 · 지붕)을 보고, 상자 겹침이 아니라 삼각형의 실제 공통 면적(1 cm² 넘으면)으로 판정하며 종류별 예시를 3개씩 보여 준다. 다른 부품이 같은 높이에서 만나는 수평 면(성벽 길 띠 ↔ 탑 띠, 두 벽이 함께 덮는 모서리의 갓돌)도 잘 걸린다 — 한쪽을 1~2 cm 키우거나 한쪽을 다른 쪽 뒤에서 시작한다.
- **R498 미니게임:** 코드로 만든 게임 부품도 같다. 바닥 판 가장자리에 묻은 벽(해자·물 벽), 판 밑에 깔린 금 테두리, 연석 바깥 면 = 도로 옆면이 깜빡였다. 충돌체는 그대로 두고 그림만 `MissionGames.Proud`(1 cm) 떼어 놓는다(`MissionGames.LinedWall`, `PaintBoard.ClipRims`).
- **R904 꾸민 모델(대연회장 · 왕의 서재):** Play에서 회색 상자 위에 거는 Blender 모델은 서로(단 ↔ 벽, 체스판 덱 ↔ 타자기 탁자, 왈츠 받침 ↔ 춤 바닥) · 자기 안에서(금 테두리 ↔ 나무 판, 러너 ↔ 식탁보, Blender 링크 복제 천장 격자판) 같은 평면에 겹쳤다. 눈으로 찾지 말고 `Tools/Run-CoplanarScan.ps1`(사본 Play, 그려지는 삼각형 전부 비교)로 찾는다. 한 FBX 안은 가져오기 `CoplanarLiftImporter`가, 나머지는 `-Bake`가 면 단위로 들어 올린다(`coplanar_nudges.txt`). 물체를 통째로 미는 방식은 이웃이 많은 부품(단 · 벽 칸 · 기둥)이 서로 쫓아가 4 cm까지 밀려 실패했다. 모델을 다시 내보내면 면 번호가 바뀌니 `-Bake`를 다시 돌린다. Unity의 서브메시는 꼭짓점을 같이 쓰므로 한 재질의 면만 들려면 꼭짓점을 복사해야 하고, 링크 복제 메시는 한 번만 고친다.

## 40. FBX 정점 색은 Blender로 다시 불러오면 값이 달라 보임 (R440)

- **증상:** 정원 폭포 메시(정점 색에 셰이더용 데이터)를 내보낸 뒤 Blender로 다시 불러오면 b(씨앗) 값이 0.412 → 0.141처럼 달라져 있음.
- **까닭:** `export_concept.py`는 정점 색을 선형 그대로(`colors_type="LINEAR"`) 쓰고, Blender의 FBX 가져오기는 그것을 sRGB로 보고 선형으로 바꾼다. 파일 속 값은 원래 값이고 Unity는 그 값을 그대로 읽는다(정점 색은 색 공간 변환 없음).
- **막는 법:** 데이터용 정점 색은 0과 1(그대로 남음)과 중간 값의 sRGB→선형 관계로 검사하거나, 원래 스크립트의 값과 직접 비교한다. 다시 불러온 값을 고치려 하지 말 것.

## 41. Tripo 에셋을 줄이면 큰 평면 삼각형이 옆 재질 색을 먹음 · 잎은 모양만으로 못 찾음 (R485)

- **증상:** Tripo 성문(UV · 텍스처 없는 메시 하나)을 자리별로 칠한 뒤 Decimate(Collapse)로 54만 → 9만 면으로 줄이자, 벽의 넓은 평면에 녹색 · 파란 큰 삼각형이 생김. 또 잎을 법선 회전 · 법선 퍼짐(침식 포함) · 뒤로 쏜 광선으로 찾으려 하면 잎은 못 찾고 줄눈 · 모서리 · 얇은 벽 뒤 면이 잎이 됨.
- **까닭:** Collapse는 재질 경계를 지키지 않아, 평평한 돌 면이 합쳐진 큰 삼각형이 이웃 잎 · 깃발 면의 재질을 가져간다. Tripo 잎은 돌처럼 매끈한 덩어리이고 벽에 붙어 있어 틈도 없다.
- **막는 법:** 칠한 뒤 재질이 다른 두 면 사이의 꼭짓점을 꼭짓점 그룹 가중치 0으로 두고 Decimate의 `vertex_group` · `vertex_group_factor`로 고정한다(`gate_asset.py`). 잎 · 깃발은 정사영 렌더에서 잰 자리 상자 안에서 "뒤 벽 평면(주변 광선으로 맞춤, 앞으로 나온 것 빼고 다시)보다 앞" 또는 "자라는 윗면 위"로 고르고, 이웃 다수결로 다듬는다.

## 42. Tripo 메시의 빈 속을 판으로 막을 때 판 뒤 끝이 옆면과 "맞닿기만" 하면 틈으로 하늘이 보임 (R490)

- **증상:** 출구 성문 탑 앞 돌 판 옆에 세로 틈이 있어 Unity에서 하늘 · 뒤쪽 처마가 비침(둥근 판 모서리가 어두운 기둥처럼 보임).
- **까닭:** Tripo 탑 몸통은 앞면이 없는 빈 껍질이고 Unity는 안쪽 면을 그리지 않는다. 판 뒤 끝(−0.0485)이 몸통 옆면 앞 끝(−0.048)과 붙어만 있었고, 판 모서리를 둥글게 깎아 그 사이가 벌어졌다.
- **막는 법:** 막는 판은 몸통 속으로 충분히 들어가게 하거나(뒤로 겹치기), 판 뒤에 옆면 바로 안쪽까지 오는 마개를 넣는다(`gate_arch_asset.py` `PLUG_*`). 확인은 하늘을 자홍색으로 두고 뒷면을 안 그리게 한 렌더에서 돌 사이 자홍 픽셀을 센다.

## R497 파일·폐기 모드 정리 시 참조 보존

파일과 `.meta`를 같이 옮겨도 `Resources.Load`·`AssetDatabase`·씬 문자열·생성기·검사 도구의 경로는 자동으로 바뀌지 않는다. 공유 Queen 효과/음원을 `Resources/SharedSkills/Fx`·`Sfx`로 옮긴 뒤 실제 로드 문자열도 수정하고, 진짜 삭제된 Queen 메타63GUID가 현재 Assets YAML에 남지 않았는지 대조했다(참조0). 기물 Queen과 폐기 게임 모드를 같은 것으로 삭제하지 않는다.

Prototype 코드41개는 새 asmdef로 분리하면 기존 어셈블리 내부 참조가 끊기므로7개 asmref로 원래 소속을 유지했다. 외부 컴파일/테스트의 소스 수집도 Prototype을 포함하고 중복을 제외한다. 브랜치 bundle은 Git 참조 복구용이며 LFS 바이너리 전체 백업은 아니다. 원문 HANDOFF를 archive에 bytecopy 보존한 뒤 현재 인계를 줄여 과거 결정의 근거를 잃지 않게 했다.

## R498 파티클 Orbital XYZ 모드와 검사 도구의 재생 상태

작전 회의실의 `LibraryAirCannonFx`는 Orbital X·Y가 Constant 0인데 Z만 `MinMaxCurve(2.5f, 5f)`의 TwoConstants라 `Particle Orbital Velocity curves must all be in the same mode`를 냈다. `MinMaxCurve(0f)`와 `MinMaxCurve(0f, 0f)`는 값이 모두0이어도 모드가 다르다. X·Y를 두 인자 생성자로 맞추고 설정 완료 후 모듈을 켠다. Z 범위와 로컬 공간·외형은 유지한다. 같은 Orbital XYZ 묶음 안의 모드를 맞추며, 선형 XYZ와 Orbital XYZ 사이의 모드는 달라도 된다(실제 Unity 대조군 통과).

실제 충전/발사·입자 방출·시뮬레이션의 세 방향 검사에서 수정 전 엔진 오류30건+모드 실패3건, 수정 후 오류0·세 방향 통과를 AI가 기록했다. 자동 검사 결과와 사용자 회의실 외형 확인은 구분한다. 검사기 자체의 첫 실행은 재생 중 `randomSeed`를 설정한 assertion도 냈으므로, 먼저 `Stop(...StopEmittingAndClear)`한 뒤 씨앗을 넣도록 고쳤다. 운영 효과가 collider를 `Object.Destroy`로 정리하므로 이 경로의 회귀 검사는 Play Mode에서 실행한다. 초기 검사기 실패 기록도 `Logs/AirCannonFxValidation/R498-initial-harness-failure.txt`에 보존한다. [VFX 상세](../VFX/README.md#r498-작전-회의실-공기-대포의-orbital-velocity-오류-2026-11-06).

## R520 편집 모드에서는 맞고 Play에서만 겹쳐 보이던 무도회장 인형 (`?? statue`)

F 대무도회장의 석상(상대 팀 폰, 팀마다 16개)은 게임이 설치될 때마다 `MiniGameModels.Apply` → `Dancer`가 옛 모양(게임의 폰 몸통, R312 코드 옷)을 끄고 태엽 인형을 씌운다. 끄는 반복문이 "인형 부품은 건너뛰기"를 `r.transform.IsChildOf(look.Find(RideName) ?? statue)`로 썼는데, 인형이 아직 없으면 `?? statue` 때문에 석상 전체가 기준이 되어 **모든 부품을 건너뛰었다**. 편집기 Build는 `Apply`를 두 번 돌려(두 번째에는 인형이 있어 제대로 끔) 프리팹 · 편집 화면에서는 멀쩡했고, Play는 게임을 새로 깔고 한 번만 돌아 주황 원통 · 쇠 상자 옷과 검은 폰이 인형을 덮었다(사용자 11-09 "표적들이 이상하게 생긴 애들이 있음"). 인형의 금빛(잡을 수 있는 때)도 몸통을 못 찾아 한 번도 켜지지 않았다.

- "건너뛸 것"을 고르는 조건에 `??`로 넓은 기본값을 주지 않는다. 없으면 아무것도 건너뛰지 않는 쪽이 맞다.
- 그림을 끄고 켜는 코드는 Play(한 번 설치)에서 확인한다. 편집 화면은 Build가 같은 단계를 여러 번 돌린 결과다. `MiniGamePrefabValidation.RunPlayBatch`가 R520부터 F 방 석상마다 인형 말고 켜진 그림이 없는지 본다.

## R516 배치 모드 Play 점검이 편집기 오류 하나로 일시정지돼 시간 초과된다

미니게임 런타임 점검(`MiniGamePrefabValidation.RunPlayBatch`, 프로젝트 사본에서 배치 모드)이 첫 방 캡처 직후, 또는 F 무도회장을 띄운 직후 멈춰 1200초 뒤 실패했다. 로그에는 화면 갱신("no audio listeners" 수십만 줄)이 계속되는데 점검은 `Time.fixedTime`이 늘기를 기다리고 있었다. Play 중 렌더 파이프라인이 자기 편집기 에셋(`TraceRenderingLayerMask.urtshader`)에 대해 `Host type is not matching any asset type` 오류를 찍으면, 이 PC의 콘솔 설정 **Error Pause**(에디터 설정이라 사본에도 적용)가 Play를 일시정지시키기 때문이다. 게임 오류가 아니니 점검은 그 메시지를 실패로 세지 않고, 매 프레임 `EditorApplication.isPaused`를 풀어 둔다(R516). 배치 모드 Play 자동화를 새로 짤 때도 같은 함정을 본다. (R533에서 다시 밟음: 입장 화면을 그려 보는 프로브가 첫 프레임에서 멈춘 화면을 두 번 찍었다 — 사진 두 장의 파일 크기가 똑같고 카드가 "입장!"에 머물러 있으면 이것이다. 프로브는 매 틱 `EditorApplication.isPaused = false`로 풀고, 기다림은 편집기 시계가 아니라 `Time.unscaledTime`과 **프레임 수**로 센다: 사진을 찍은 직후의 한 프레임은 길어서(ReadPixels · PNG) "0.5초 뒤"가 몇 프레임 뒤일 뿐이고, 그러면 USS 색 전환 도중이 찍혀 스타일이 안 먹은 것처럼 보인다.)

## R513 걸음이 정한 높이에 있던 이동 앵커가 점프 순간 한 스텝에 내려가 점프를 끌어내린다

서 있는 동안 래그돌의 이동 앵커(키네마틱)는 걸음이 원하는 골반 높이에 있다. 질주 출렁임(`sprintLift` + `sprintBob`)이 있으면 그 높이는 처지는 골반보다 최대 0.12 m 위다. 점프하면 공중 규칙대로 앵커를 "골반 + 한 스텝"으로 보내는데, 키네마틱은 한 스텝에 움직인 거리가 곧 속도라(PITFALLS 20) 앵커가 아래로 약 7 m/s로 움직인 셈이 되고, 관절 감쇠기(945 N·s/m)가 50 kg 몸을 같이 끌어내려 상승 2 m/s를 잃었다. 상승 보정(`GuardJumpRise`)은 한 스텝 0.5 m/s 넘는 손실을 천장 부딪힘으로 보고 포기해서, 폰 러쉬 질주 점프가 0.58~0.86 m(정상 1.09)로 낮고 들쭉날쭉했다. 코드만 읽어서는 안 보였고 단계별 기록(`LabAutoTest.PawnRushMove`의 가장 낮은 점프 추적)에서 첫 스텝에 2 m/s가 사라지는 것으로 찾았다. R513는 점프 순간 앵커를 골반 높이로 옮겨 놓고(`Rigidbody.position`, 속도 없이) 시작한다(폰 러쉬만, `Launch`도 같은 방법). 앵커를 공중 · 땅 규칙 사이로 바꾸는 다른 순간(착지 등)도 같은 함정을 본다.

## R508 경기 시작 전의 임시 시작 시각을 1시간 넘게 잡으면 마차뜰 마차가 바로 출발한다

구간 라운드는 장면이 열리자마자 지어지지만 로비의 go는 모든 PC가 로딩을 마친 뒤에 온다. 그 사이 구간의 시작 시각을 "아주 먼 뒤"로 잡고 싶어지는데, 왕실 마차뜰의 마차 무리(Core `RoamingFleet`)는 계획한 시작보다 `Leap`(3600초) 넘게 이른 시각을 **시계가 뛴 것**으로 읽어 그 시각에서 바로 다시 시작한다. 지금+3600초로 잡으면 go 전에 PC마다 제 시각에 마차가 출발한다. R508은 임시 시작을 지금+600초(`SteamPawnRushLink.ProvisionalStart`)로 두어 성문은 닫혀 있고 마차는 집에서 기다리게 했고, go가 오면 `SetStartClock`으로 다시 계획한다. 시간으로 움직이는 새 장치가 시계 뜀을 따로 다루면 같은 함정이 있는지 본다.

## R507 seoungtest 계열 브랜치를 main에 병합하면 Intro·Lobby가 지워진다

`seoungtest`는 시험 브랜치로 만들며 Intro·Lobby·RagdollTest 같은 main 장면과 빌드 장면 목록을 지웠다. 그 브랜치에서 갈라진 브랜치(예: `claude/nifty-tesla-8212va`)에도 이 장면들이 없다. 그런 브랜치가 main을 한 번 합친 적이 있으면(그 브랜치 쪽 병합 `afd5de6`가 장면 삭제를 그대로 둠) git은 "그 브랜치가 장면을 지웠다"로 읽어, 다시 main에 합칠 때 Intro·Lobby 삭제와 옛 빌드 목록·옛 네트워크 코드가 충돌 없이 딸려 올 수 있다. 사용자도 그 브랜치를 Unity에서 열면 Scenes 폴더에 Intro·Lobby가 안 보여 "지워졌나" 하고 묻게 된다(R492·R507 두 번).

R507은 `git merge -s ours --no-commit`으로 main 트리를 그대로 둔 채 병합 기록만 만들고, 그 브랜치가 **직접 만든 커밋의 변경**(`git diff <갈라진 점> <그 브랜치 커밋>`, 병합 커밋은 빼고)만 `git apply --3way`로 얹었다. 마지막에 `git diff --cached --name-status HEAD`에 `D`가 없고 `A`·`M`이 모두 그 브랜치 작업인지 확인한다. 같은 이유로 그 브랜치의 요청 번호(R283~R288)는 main 번호와 겹치니 "· nifty-tesla"처럼 브랜치를 붙여 옮긴다.

Linux 검사(`Tools/run-tests-linux.sh --compile`)에는 R507 때 main 자체에 이미 두 가지 Linux 전용 실패가 있었다(병합 전 `98f7e0e`에서도 같음). ① Core "Packets (R297 [3])" 고정 바이트의 6번째 값(`PawnRushNetState`)이 mono에서 다르게 나와 첫 실패에서 Core 시험 전체가 멈춘다(Windows `Test-NetworkCore.ps1` 기록은 통과). ② PawnRush 에디터 어셈블리 컴파일이 쓰는 UnityEditor.dll(2021.1)에 `Texture.imageContentsHash`·`EditorSceneManager.OpenPreviewScene`·`RenderPipeline.StandardRequest`가 없어 `MiniGamePrefabMenu`·`MiniGamePrefabValidation`에서 오류 6개가 난다. 검사를 끄거나 고정값을 바꾸지 말고, 로컬에서만 그 한 줄을 출력으로 바꿔 나머지 시험·컴파일을 돌린 뒤 되돌리고, 두 실패를 따로 보고한다.
## 43. MonoBehaviour 필드 초기화에서 `new MaterialPropertyBlock()` 금지 (R506)

`readonly MaterialPropertyBlock b = new MaterialPropertyBlock();`처럼 필드에서 만들면 Unity가 "CreateImpl is not allowed to be called from a MonoBehaviour constructor (or instance field initializer)"를 내고 b가 null로 남는다. 그 뒤 필드 초기화(배열 등)도 함께 실패해 Update가 매 프레임 예외로 멈추고, 화면에는 "아무 일도 안 일어남"으로만 보인다. Awake/Update에서 처음 쓸 때 만든다. 증상이 안 보이면 먼저 Editor.log를 본다.

## R652 세션이 갑자기 끝난 뒤 직전에 쓴 파일이 0으로 채워져 있다

11-14 22:50에 `git checkout`으로 되살린 `Tests/Network/FakeSteam.cs`는 시험을 통과했는데, 앱 세션이 다시 시작된 뒤 같은 크기(19,362바이트)에 내용이 전부 0x00이 되어 있었다(수정 시각은 그대로). 디스크에 다 쓰기 전에 꺼진 것으로 보인다. git에는 "수정됨"으로만 보이고 컴파일러는 `CS1056 Unexpected character`를 낸다. 세션이 끊긴 뒤에는 그 전후로 쓴 파일을 `tr -d '\000' < 파일 | wc -c`(0이 아닌 바이트 수)로 훑어 0으로 찬 파일을 찾고, 커밋이나 원본에서 다시 꺼낸다. `git fsck`는 저장소 쪽만 본다.

## R654 Unity 오디오 버퍼 1024에서는 소리가 누른 뒤 약 85 ms 늦게 난다

`ProjectSettings/AudioManager.asset`의 DSP 버퍼가 1024(Best performance)이면 Windows에서 AudioSource.Play부터 소리까지 버퍼 넷, 48 kHz에서 약 85 ms가 걸린다. 사용자에게는 "앞에 빈소리가 있는 것처럼" 들렸다. R654에서 512(Good latency, 약 43 ms)로 낮추고 소리 파일의 앞부분도 타격 2 ms 앞에서 자르게 했다. 256(Best latency)은 사양 낮은 PC에서 끊길 수 있어 쓰지 않았다.

## 44. 메쉬 에셋을 `EditorUtility.CopySerialized`로 덮으면 정점 수가 섞임 (JY-piece-rig 11-12)

- **증상:** 새 로우폴리 폰(10,630정점)으로 다시 구운 뒤, 폰이 모든 모드에서 늘어난 조각으로 그려졌다. 물리 자동 테스트는 통과했다. 충돌체는 메쉬 에셋이 아니라 계산한 위치로 만들기 때문이다.
- **원인:**
  - `RagdollLabBuilder.SaveAsset`이 새 메쉬를 기존 `PawnSkinned.asset`(옛 폰 6,960정점)에 `CopySerialized`로 복사했다.
  - 저장된 YAML에 `vertexCount: 10630`과 `m_VertexCount: 6960`이 함께 남았다.
  - Unity는 6,960개로 읽었고, 웨이트 번호가 엉뚱한 뼈(오른팔·손가락)를 가리켰다.
- **해결:** 메쉬는 `Clear()` 뒤 제자리에서 채운다(`RagdollLabBuilder.FillMesh`, `PieceModelBaker`가 이미 쓰던 방식).
- **확인 방법:**
  - 에셋 파일에서 `vertexCount`와 `m_VertexCount`가 같은지 본다.
  - 배치에서 프리팹을 장면에 꺼내 그려 본다. 자동 물리 테스트만으로는 겉모습이 깨진 것을 못 잡는다.

## 45. 팔 뼈를 다른 물체 밑으로 옮기면 뼈대의 100배를 잃어 팔뚝이 한 점으로 그려짐 (R669, 11-15)
- **증상:** 폰과 모든 기물이 손 공만 보이고 팔뚝이 없음(승규 님: "손은 있는데 팔이 없어"). 편집 모드 미리보기는 정상.
- **원인:** JY-piece-rig 뼈대는 Armature 크기가 100이고 메쉬는 1/100 단위다. `RagdollVisualSync.Setup`이 팔 뼈를 늘이기 보조 물체(크기 1) 밑으로 `SetParent(helper, false)`로 옮겨, 팔 뼈의 세계 크기가 1이 되었다. 스키닝 행렬이 1/100이 되어 팔뚝 정점이 뼈 자리 한 점에 모였다.
- **해결:** 옮기기 전 `lossyScale`을 기억했다가 새 부모 밑에서 같게 맞춘다. 뼈를 옮기는 코드는 늘 세계 크기를 지킨다(`SetParent(…, true)` 또는 크기 다시 맞춤).
- **확인 방법:** Play 중 `SkinnedMeshRenderer.BakeMesh`로 그린 정점을 뼈별로 모아 폭을 잰다(0이면 이 문제). `bone.localToWorldMatrix * bindposes[i]`의 열 길이가 뼈마다 같은지 본다.

## 46. 물리 스텝마다 줄어드는 짧은 표시값은 다른 PC가 놓친다 (R670, 11-15)
- **증상:** 소드 파이트 온라인에서 참가자 화면에 타격 소리 · 타격 이펙트가 안 나오는 타격이 생김(상대는 넘어짐). 승규 님 보고는 "온라인에서 피격 할 때 잘 안맞는 경우가 있는 것 같고"였고, 아래 원인은 코드로 따진 것이다(두 PC에서 직접 보지는 못함).
- **원인:** 맞은 표시(`SwordFightPawn.HitFlash`)를 0.14초로 켜고 물리 스텝(1/120초)마다 줄였는데, 다른 PC는 상태 패킷에 실린 값이 0.13 이상으로 뛰어야 타격으로 본다. 0.13 이상인 시간이 8 ~ 17 ms뿐이라 17 ~ 33 ms 간격 패킷이 자주 건너뛰었다. 맞은 기물의 스텝이 벤 기물보다 뒤에 도는 짝은 같은 스텝에서 바로 한 번 줄어 더 짧았다.
- **해결:** 0.3초(`CutFlash`)로 켠다: 0.13 이상 170 ms, 가장 느린 전송(30 Hz)에서도 다섯 장에 실린다.
- **규칙:** "값이 뛰면 일이 일어난 것"으로 읽는 표시값은 문턱 위에 **패킷 간격의 세 배 이상** 머물게 하거나, 눌린 횟수처럼 세는 값(`PressCount`) · 번호 붙은 순간(`SkillWire` 이벤트)으로 보낸다. 방장 화면에서는 직접 불려서 늘 잘 나오므로, 한 PC 시험으로는 드러나지 않는다.

## R679 경기 중 클릭하는 화면이 `PointerTaken`을 안 세우면 첫 클릭에 커서가 다시 잠긴다 (11-16)

승격 카드(`PromotionChooser`)는 커서를 풀고 `GUI.Button`으로 클릭을 받게 돼 있었는데, 6 대 6 시험에서 "마우스로 선택이 안 된다". `OrbitCamera.Update`는 커서가 풀려 있을 때 마우스 버튼이 눌리면 **다시 잠근다**(`GameSettings.PointerTaken`이 꺼져 있으면). 그래서 카드를 누른 그 클릭에 커서가 잠겨 포인터가 화면 가운데(2 · 3번 카드 사이 틈)로 가고, 같은 클릭이 다이빙으로도 나갔다. 카드는 커서를 한 번만 풀었으므로 그 뒤로는 계속 못 눌렀다.

- 경기 중에 마우스로 누르는 화면(메뉴 `GameMenu`, 경기 표 `VoiceHud`, 승격 카드)은 떠 있는 동안 `GameSettings.PointerTaken = true`.
- 커서는 한 번이 아니라 **떠 있는 동안 매 프레임** 풀어 둔다(다른 화면이 닫히며 잠그거나 창이 뒤로 갔다 오면 다시 잠긴다).
- 돌려줄 때 다른 화면(메뉴 · 경기 표)이 아직 열려 있으면 `PointerTaken`을 끄지 않는다.

## 47. 스텝 뒤쪽에서 바뀌는 단계는 '앞뒤 비교'로 못 본다 (R683, 11-15)
- **증상:** 소드 파이트가 끝난 방이 계속 '경기 중'으로 남아, 나간 사람 모두에게 '경기로 돌아가기'가 뜨고 새 매칭이 막힘(11-15 빌드 시험, 다섯 PC). 마지막 점수의 슬로 모션도 없었음.
- **원인:** 물리 담당(`SwordFightMatch.FixedUpdate`)이 `rules.Advance` 앞뒤로만 단계를 비교했는데, 경기를 끝내는 득점(10점 · 서든데스)은 같은 스텝 뒤쪽의 낙하 처리(`RingOut`)에서 난다. 다음 스텝에는 처음부터 결과 단계라 '바뀜'이 한 번도 참이 아니었고, 결과 진입에 달린 것(방에 끝 알리기 · 슬로 모션 · 싸움 멈춤)이 R149부터 득점 종료에서는 한 번도 안 돌았다. 시간 종료(`Advance`가 끝냄)만 정상이라 시험에서 안 드러났다.
- **규칙:** 상태가 한 스텝 안 여러 곳에서 바뀔 수 있으면, 읽는 쪽이 비교하지 말고 **바꾸는 쪽이 알리게** 한다(Core `SwordMatchRules.TakeEntered`: 들어간 단계를 순서대로 한 번씩 건넴, Core 시험 "R683 Sword Fight …").

## 48. 코드로 건 UI Toolkit 필터(blur · grayscale)는 빌드에 셰이더가 없다 (R683, 11-15)
- **증상:** 빌드에서만 `ArgumentNullException: shader`(`FilterFunctionDefinitionUtils.CreateBlurFilterFunctionDefinition`) — 입장 화면의 코스 공개 · 기물 선택이 열릴 때마다. 뒤 배경이 안 흐려지고 그 프레임의 `Update` 나머지가 건너뛰어짐. 편집기에서는 멀쩡함.
- **원인:** Unity는 `style.filter`의 재질을 `new Material(Shader.Find("Hidden/UIR/GaussianBlur"))`(회색 등은 `"Hidden/UIR/ColorEffect"`)로 만든다(6000.3.11f1의 `UnityEngine.UIElementsModule.dll`을 풀어 확인). 이 두 내장 셰이더는 PanelSettings **에셋**(`m_RuntimeGaussianBlurShader` · `m_RuntimeColorEffectShader`)이 참조해야 빌드에 들어가는데, 이 게임은 PanelSettings를 코드로 만든다(`RuntimePanels` · `ScreenOverlay`의 `CreateInstance`) → 어느 빌드에도 없어 `Shader.Find`가 null.
- **고침 · 규칙:** `ProjectSettings/GraphicsSettings.asset`의 Always Included Shaders에 내장 20300 · 20301을 넣었다(`Tools/run-tests-linux.sh --checks-only`가 본다). 필터를 거는 코드는 셰이더가 있는지 먼저 묻고 실패해도 화면이 이어지게 한다(`LoadingScreenView.SoftenStage`). 다른 필터 종류를 새로 쓰면 그 셰이더 번호를 편집기에서 확인한다(`AssetDatabase.TryGetGUIDAndLocalFileIdentifier(Shader.Find(이름), …)`). 빌드로는 아직 확인 못 함.

## 49. 실패한 Steam P2P 세션은 저절로 다시 열리지 않는다 (R683, 11-15)
- **증상:** 경기 시작 약 12 ~ 20초 뒤 "물리 계산을 맡은 PC와 연결이 끊어졌습니다"로 나가짐 — 로딩 중 Player.log에 `Steam P2P 연결 실패 … 5008`(또는 시간 초과)이 한 줄 있고, '경기로 돌아가기'로 돌아가면 바로 연결됨(11-15, 두 PC).
- **원인:** `SteamNetworkingMessages.SendMessageToUser`는 세션이 한 번 실패하면 `CloseSessionWithUser`를 부르거나 `k_nSteamNetworkingSend_AutoRestartBrokenSession`을 줄 때까지 계속 `k_EResultNoConnection`을 돌려준다(SDK 설명). 실패 콜백은 로그만 남겼고 전송에는 그 깃발이 없어, 한 번 실패한 연결이 방을 나갈 때까지 죽어 있었다. (상대 PC가 아직 이 PC를 명단에 안 올려 세션 요청을 안 받는 순간에도 실패할 수 있다.)
- **규칙:** Steam P2P 전송은 `SteamSend.Unreliable` · `Reliable` · `Flags`로만 한다(새 전송 줄을 만들 때도). 실제 Steam에서는 확인 전.

## 50. kinematic 몸에는 속도를 넣을 수 없다 — 먼저 풀고 넣는다 (R683, 11-15)
- **증상:** 물리 담당을 이어받는 순간 Player.log에 "Setting linear velocity of a kinematic body is not supported" · "angular"가 기물마다 22줄(몸 11조각 × 2). 11-15 한 PC에서 770줄.
- **원인 · 고침:** `RagdollPawn.SetNetworkPuppet(false)`가 `isKinematic = false`보다 먼저 속도를 0으로 넣었다(Unity는 무시하고 경고). 순서를 바꿨다. 꼭두각시(kinematic) 몸을 물리로 되돌릴 때는 늘 푼 다음에 속도를 정한다.

## 51. Steam 방 사람 목록은 PC마다 잠깐 다를 수 있다 — 넘겨받자마자 자리를 빼지 않는다 (R689, 11-15)
- **증상:** 대기실 물리 담당이 성능 1등 PC로 넘어간 1초 뒤, 방을 만든 사람이 "예약이 해제되었거나 파티원 연결이 끊겼습니다"로 튕겼다가 4초 뒤 다시 들어옴. 넘겨받은 PC의 Player.log에 그 순간 "자리 정리: ○○ 님 파티가 모두 방을 나감"(그 사람 이름이 방 안 이름이 아니라 Steam 이름으로 — 그 PC의 Steam 목록에 없었다는 표시).
- **원인:** 넘겨받은 PC는 방이 자기 것이 되는 순간 자리 장부를 Steam 방 목록과 맞춰 보고(`TeamReservations.Reconcile`) 목록에 없는 사람의 자리를 바로 풀었다. 그 순간 그 PC의 Steam만 방에 있던 사람을 목록에 안 보였다(이유는 모름).
- **규칙:** 다른 PC에서 넘겨받은 장부를 처음 맞출 때는 Steam 목록 한 번만 보고 자리를 빼지 않는다 — 앞 물리 담당이 앉힌 사람은 3초 지킨다(`SteamSession.HoldAdoptedSeats`).

## 52. 경기에서 나간 물리 담당의 명단은 방에 남는다 — 돌아온 PC는 명단이 아니라 답을 믿는다 (R689, 11-15)
- **증상:** 물리 담당이던 PC가 경기에서 나갔다가 곧바로 '경기로 돌아가기'로 돌아온 지 2초 뒤 "예약이 해제되었거나 파티원 연결이 끊겼습니다"로 다시 나가짐(명단 1, 자기 없음).
- **원인:** 방 데이터는 방 주인만 쓴다. 나간 물리 담당이 마지막에 쓴 명단(자기가 든)은 다음 물리 담당이 방 주인이 될 때까지 그대로 남는다. 돌아온 PC는 그 명단에서 자기를 보고 입장된 것으로 여겨 자리 요청을 멈췄고, 다음 물리 담당이 방을 받은 뒤 쓴 첫 명단(나가 있던 동안 빠진)에서 빠져 나갔다.
- **규칙:** 돌아오는 PC는 물리 담당의 답(`grant` = `ok`)을 받은 뒤에만 앉은 것으로 본다(`SteamSession.PollMatch`). 방의 명단은 누가 언제 썼는지 모르는 값이다.

## 53. 사본에 복사한 Library 때문에 사본의 Unity가 열린 에디터의 IL 후처리 도우미를 끈다 (R719, 11-19)
- **증상:** 원본 Library를 사본(`C:\유니티\ChessFight_TestCopy`)으로 통째로 복사해 배치 Unity를 돌린 뒤, 원본 에디터의 `Library/ilpp.pid`에 적힌 `Unity.ILPP.Runner`가 사라졌다. 원본 에디터는 다음 스크립트 컴파일 때 다시 띄운다(R684 마차뜰 충돌 점검도 11-16에 "Found a lingering IL Post Processing runner process ... Killing it"을 봤다).
- **원인:** 복사한 Library의 `ilpp.pid` · `EditorInstance.json` · `ArtifactDB-lock` · `SourceAssetDB-lock`은 원본 에디터의 것이다. 사본의 Unity가 그 PID를 남은 프로세스로 보고 끈다.
- **규칙:** 사본에서 Unity를 켜기 전에 그 네 파일을 지운다(`Tools/GrdProbe/Run-GrdProbe.ps1` · `Tools/ColliderAudit/Run-CarriageYardColliderAudit.ps1`은 지움, `Tools/Run-CarriageYardBots.ps1`은 아직 안 지움). Library를 복사해 사본을 새로 만들 때 특히 조심한다.

## 54. BatchRendererGroup Variants "Keep All"의 저장 값은 2다 — 1은 Strip All (R719, 11-19)
- **증상(예상):** GRD 작업 프롬프트가 `ProjectSettings/GraphicsSettings.asset`의 `m_BrgStripping`을 1로 예상했다. 1로 쓰면 DOTS 인스턴싱 변형이 모두 빠지고 GRD는 경고와 함께 꺼진다.
- **확인:** 6000.3.11f1의 `UnityEditor.Rendering.BatchRendererGroupStrippingMode` = KeepIfEntitiesGraphics 0 · StripAll 1 · KeepAll 2(DLL에서 직접 읽음). 코드 속성 `EditorGraphicsSettings.batchRendererGroupShaderStrippingMode`는 이 버전에서 읽기 전용이다(쓰면 CS0200). 편집기 코드로 바꾸려면 `SerializedObject`로 GraphicsSettings의 `m_BrgStripping`을 쓴다. 켜진 에디터는 파일을 고쳐도 새로고침 때 다시 읽는다.
- **같이 겪은 것:** `GPUResidentDrawer` · `GPUResidentDrawerMode`는 `Unity.RenderPipelines.GPUDriven.Runtime` 어셈블리에 있다. URP 에셋의 `gpuResidentDrawerMode`를 쓰는 편집기 코드는 asmdef에 그 참조가 있어야 한다(없으면 CS0012). Unity 밖에서 컴파일을 미리 볼 때 ScriptAssemblies의 DLL을 다 넣으면 이걸 못 잡으니, asmdef에 적힌 참조만 넣고 본다.

## 55. GPU 가림 컬링을 켜면 큰 메시(바닥 · 벽 · 천장 · 성문)가 사라진다 (R719, 11-19, AI 측정)
- **증상:** 사본 배치 모드(Intel Iris Xe · D3D11)에서 GRD + GPU Occlusion Culling을 켜면 마차뜰 입구의 바닥 · 성문 · 탑, 왕의 서재의 벽 · 천장 · 문, 대무도회장 · 침실 · 거인 체스의 큰 껍데기가 사라지고 작은 물체만 남는다. 순간이동 직후만이 아니라 가만히 있어도, Unity가 카메라를 스스로 그려도 그렇다. GRD만 켜면 이상 없다.
- **원인:** 확정 못 했다. 카메라를 감싸는 큰 메시(경계 구 안에 카메라가 있음)가 가려진 것으로 판정되는 것으로 보인다. 서재의 벽은 Play 때 코드가 만드는 메시(`RoyalLibraryDressing.Reskin`)라 Unity 이슈 UUM-108782(런타임 메시 + GRD에서 사라짐)와도 비슷하다.
- **규칙:** 가림 컬링은 켜지 않는다(승규 11-19). 다시 볼 때는 다른 GPU · 새 Unity 버전에서 `Tools/GrdProbe/Run-GrdProbe.ps1 -Mode sweep`으로 장면 전체 사진을 비교하고, 사람이 Game 창에서 본다. [GPU_RESIDENT_DRAWER §6](GPU_RESIDENT_DRAWER.md)

## 56. 배치 모드에서 렌더링을 잴 때의 함정 (R719, 11-19)
- Unity의 Batches · SetPass · Draw Calls · Triangles 카운터(ProfilerRecorder · `UnityStats`)는 배치 모드에서 프로파일러를 켜도 0이다. 프로파일러를 켜 두니 "running out of memory" 경고까지 났다(16 GB 노트북, 원본 에디터와 동시). 그리기 수는 사람이 Game 창 Stats로 본다.
- 배치 모드에서는 아무것도 스스로 그려지지 않는다. Play 중에 URP 에셋 값(GRD 등)을 바꾸면 파이프라인은 다음 카메라 렌더 때 다시 만들어지므로, 바꾼 뒤 한 번 그려야 GRD가 켜지고 꺼진다(그리기 전에 상태를 보면 한 박자 늦다).
- 렌더 스레드가 없다(`threading SingleThreaded`). "CPU main · render thread"를 나눌 수 없고 `Gfx.WaitForPresentOnGfxThread`도 없다. 카메라를 렌더 텍스처에 그린 시간(CPU)과 GPU가 끝날 때까지(합계)로 잰다.
- 렌더링 디버거용 GRD 통계(`debugStats.enabled`)를 켠 채 재면 GRD 쪽이 3 ~ 4 ms 더 나온다. 시간을 재는 구간에서는 끈다.
- 꺼 둔 카메라를 `Camera.Render()`로 손으로 그리는 것과, 켜 두고 targetTexture를 줘서 플레이어 루프가 매 프레임 그리게 하는 것(게임과 같은 길)을 둘 다 써서 결과를 맞춰 봤다 — 가림 컬링 누락은 둘 다에서 났다.

## 90. 에디터 검사로 지은 구간에서는 Awake가 돌지 않는다 — 자식은 Configure에서 짓는다 (R725, 11-18)
- **증상:** 에디터 검사(배치, Play 아님)가 구간 프리팹을 빈 장면에 놓고 빌더를 불러 지으면, Awake에서 자식을 만드는 부품(왕실 금고실의 뒤집히는 판 갑판 등)이 비어 있어 바닥 · 이름 검사가 틀린 답을 낸다.
- **원인:** Edit 모드에서 `Instantiate`한 오브젝트의 MonoBehaviour는 Awake가 불리지 않는다(`ExecuteInEditMode`가 아니면).
- **규칙:** 부품의 자식(갑판 · 충돌체 · 신호)은 빌더가 부르는 `Configure`에서 바로 짓고, 두 번 짓지 않게 막는다(`VaultPlate.Configure`의 `built`). Awake는 이미 지은 것을 찾기만 한다. 검사는 Awake 없이도 모든 것이 있어야 통과하게 쓴다(금고실 E4).

## 91. for 문 안의 람다는 반복 변수를 함께 쓴다 — 번호를 복사해 넘긴다 (R725, 11-18)
- **증상:** 장애물 여러 개를 `for (int k …)`로 지으며 `t => Rules.DrawerOut(k, t)`를 넘기면 모든 장애물이 마지막 번호의 박자로 움직인다(마지막 실행 때 k 값).
- **원인:** C#의 `for` 반복 변수는 반복마다 새로 생기지 않는다(`foreach`만 C# 5부터 새로 생김). 람다는 변수 자체를 잡는다.
- **규칙:** 람다 앞에서 `int d = k;`로 복사하고 그것을 쓴다(금고실 빌더의 서랍 · 격벽 · 판, 주석 "copied: each lambda keeps its own").

## 92. Windows에서 mkmeta.py가 만든 .meta는 CRLF다 — LF로 바꿔 커밋한다 (R725, 11-18)
- **증상:** 새 .meta 20개가 CRLF였다. `.gitattributes`가 `*.meta eol=lf`라 커밋하면 줄 끝이 바뀌어 다음 체크아웃마다 '바뀐 파일'로 보이거나 Unity가 다시 쓸 수 있다.
- **규칙:** `Tools/Generators/mkmeta.py`로 만든 뒤 내용이 mkmeta 출력 그대로인지 보고 LF로 바꾼다. 커밋 전 `file <path>.meta`로 확인.

## 93. 소수점이 정확히 맞아떨어지는 경계는 시계 크기에 따라 다르게 반올림된다 (R725, 11-18)
- **증상:** Core 시험이 같은 계산을 시계 0과 실제 크기 시계(약 1.76e9초)에서 돌리자 벨트 타는 시간이 10,000개 출발 위상 중 717개에서 0.02초 달랐다(`RoyalVaultRules.BeltRideSeconds`).
- **원인:** 동쪽 벨트의 두 경사가 정확히 250걸음 떨어져 걸음마다 상쇄돼, 430걸음 뒤 거리가 정확히 14.0 m가 되는 경우가 많았다. 그때 한 걸음을 더 갈지(`z < length`)를 반올림 오차가 정했고, 큰 시계에서는 오차가 달랐다.
- **규칙:** 걸음을 세는 반복의 끝 조건은 작은 여유를 둔다(`z < length - 1e-9`). 박자 규칙의 Core 시험은 시계 0과 실제 크기 시계 둘 다에서 같은 답이 나오는지 본다(Core 시험 "Royal vault clock").

## 94. Obstacle은 Update에서 한 물리 스텝 늦은 자세를 보여 준다 — 검사는 시계를 멈추고 FixedUpdate를 기다린다 (R725, 11-18)
- **증상:** Play 검사가 장애물 자세를 규칙 함수와 비교하면 격벽 3.3 cm, 판 0.63°, 떨어지는 프레스 다이 약 25 cm가 어긋나 허용치(±0.02 m · ±0.5°)를 넘었다.
- **원인:** `Obstacle`은 transform을 보간한다. Update에서 읽으면 최대 한 스텝(120 Hz) 전 자세다.
- **규칙:** 검사는 `ObstacleClock.Use(() => T)`로 시계를 멈추고 FixedUpdate 두세 번 뒤에 읽거나, `VaultMover.AlongAt` · `DegreesAt`처럼 규칙 값과 비교한다.

## 95. 움직이는 부품 하나에 YardImpact 껍데기 둘이면 두 껍데기에 걸친 폰이 한 스텝에 두 번 맞는다 (R725, 11-18)
- **증상:** 왕관 프레스 다이의 두 껍데기(남쪽 −z · 북쪽 +z 밀기) 경계 z 110에 걸친 폰이 같은 물리 스텝에 6.3 m/s, 이어 9.6 m/s로 서로 반대로 밀렸다.
- **원인:** YardImpact의 대기 시간(`cooldown`) · `lastHit`은 껍데기마다 따로다. 장애물 사이의 연속 타격 유예(`YardKit.RecentlyDown`)는 두 번째 넘어짐만 막고 두 번째 밀기는 그대로 넣는다. `replaceSpeed`면 두 번째가 첫 번째를 지우고 자기 속도를 더한다.
- **규칙:** 움직이는 부품 하나 = 껍데기 하나. 방향은 껍데기 하나의 `lane` · `alongShare`로 낸다(프레스: 길 가로 방향 lane + alongShare 0 → 다이 가운데 선에서 몸이 있는 쪽으로). 같은 장애물이 따로 미는 것(충격파)은 그 껍데기에 맞은 폰을 건너뛴다(`YardKit.HitGiven`).

## 96. YardKit 표지 글자는 벽을 뚫고 보인다 (R725, 11-18)
- **증상:** 왕실 금고실 아치의 "7"이 12 m 앞 닫힌 문 너머로 보였다. 다른 맵의 YardKit 표지도 같다.
- **원인:** `YardKit.Label`의 글꼴 재질이 GUI/Text Shader(ZTest Always)를 쓴다.
- **규칙:** 12-25(R1178)부터 `YardKit.Label`은 가려지고 뒤에서 뒤집혀 보이지 않는 재질(`FlagDrillYardText.For`)을 쓴다. 새 `TextMesh`에 `font.material`을 그대로 넣으면 같은 일이 다시 생기니 이 재질을 쓴다. 미니게임의 글자도 구간 끝의 공간에 설 때는 이 재질이다(`PalaceTextBinding`).

## 97. 봇의 점프 판단이 '장애물이 지금 내 자리에 오는 때'만 보면 자기 움직임을 놓친다 (R725, 11-18)
- **증상:** 금고실 허들 회랑(안전한 길)에서 봇의 75%가 넘어졌다(목표 15 ~ 55%). 정확한 박자를 읽는 봇도 12번 중 8번 넘어졌다.
- **원인:** 명세의 봇 규칙은 막대가 골반의 '지금' 자리에 오는 시각이 점프 창에 들면 뛰었다. 봇은 그동안 1 ~ 2 m 움직인다. 둘째 허들은 거의 질주 속도로 뒤에서 오므로 그 규칙으로는 맞는 점프가 거의 없다.
- **규칙:** 봇의 점프는 '지금 누르면'을 흉내 낸다: 0.01초씩 날아가는 동안 골반도 자기 속도로, 막대도 규칙 함수로 움직여 발이 막대 위인지 본다(`RoyalVaultBotTest.HurdleFlight`). 길도 막대가 정면에서 오는 쪽을 고른다. 결과: 조심하는 봇의 허들 넘어짐 0, 회랑 넘어짐 비율 36%(눈 감은 봇의 몫). 사람 판단은 아니다.

## 98. YardImpact의 `ghostSeconds`만 늘려서는 통과가 길어지지 않는다 — 몸이 부품 상자와 겹치는 동안만 이어진다 (R725, 11-18)
- **증상:** 금고실 허들이 넘어뜨린 폰을 다른 팔이 그냥 지나가게 하려고 `ghostSeconds`를 2.5초로 했다. 그런데 모형(맞은 99번)에서 통과는 맞고 0.35 ~ 1.06초(중앙값 0.35)에 끝났고, 다른 팔이 올 때까지 이어진 적은 한 번도 없었다.
- **원인:** YardImpact는 0.35초가 지나면 `Overlaps`(`solid` + `alsoSolid` AABB, 0.1 m 여유)가 참인 동안만 통과를 유지하고, 한 번 거짓이 되면 끝낸다. 도는 가는 막대의 AABB는 반 바퀴에 두 번 막대 선을 따라 얇아진다.
- **규칙:** 오래 통과시켜야 하는 부품은 충돌하지 않는 트리거 상자를 `alsoSolid`에 넣어 AABB를 넓힌다(`RV hurdle k zone`: 스크립트 없음, 부딪히는 껍데기와 다른 자식이라 그 OnTriggerStay가 받지 않음). 그 전에 그 맵의 물리 질의가 모두 `QueryTriggerInteraction.Ignore`인지 확인한다. 검사기(E14)가 그 트리거를 받아들이게 한다.

## 99. YardImpact `cooldown`을 길게 하면 비틀거린 몸에도 걸린다 — 비틀린 몸은 통과되지 않아 그동안 단단한 부품이 그냥 민다 (R725, 11-20)
- **증상:** 허들 대기 시간을 1.94 / 2.1초로 늘리자 허브 가까이에서 비틀거린(넘어지지 않은) 폰이 그동안 타격 판정 없이 굴대에 밀렸다(모형: 한 번 지나갈 때 1.69번).
- **원인:** `lastHit`는 넘어짐과 비틀거림을 다 기록한다. 통과(LetThrough)는 넘어짐에만 있다.
- **규칙:** 넘어짐에만 긴 대기를 주려면 `staggerCooldown`(R725, 음수면 `cooldown`과 같음 — 다른 장애물은 그대로)으로 비틀거림의 대기를 따로 짧게 한다(허들 1초).

## 100. `knockdownSeconds`는 '잃는 시간'이 아니다 — 래그돌은 낮게 누워 있거나 멈춰 있을 때만 센다 (R725, 11-20)
- **증상:** 서랍의 밀기를 넉다운(기본 0.9초)으로 바꾸면 손해가 1.5초쯤 늘 줄 알았는데 모형으로는 약 0.6초만 늘었다.
- **원인:** RagdollPawn은 땅이 있고 골반이 서는 높이 + 0.05 m 아래이거나 멈춰 있을 때만 넉다운 시간을 센다. 서랍에서 4 m 떨어지는 0.71초는 세지 않는다. 폰 러쉬의 일어서기는 `PawnRushPhysicsParams`의 0.1 + 0.1초라 RagdollPawn 상수(0.4초)가 아니다.
- **규칙:** 원하는 손해(맞음 → 다시 달림)를 먼저 정하고 세는 시간을 거꾸로 맞춘다(금고실 서랍: `DrawerKnockdown` 1.8초 → 맞고 2.7초 뒤 달림).

## 101. 매 프레임 `Quaternion.Angle`을 더하면 프레임이 빠를수록 회전이 적게 잡힌다 (R725 측정 중 발견, 11-20 — R724 검사, 고치지 않음)
- **증상:** 왕실 천문대 Play 검사의 구르는 행성 줄("1 m에 26.0° ± 6 %")이 사본에서 23.6 / 23.5로 두 번 실패했다. R724에 저장된 보고서는 24.8로 통과했지만 이미 4.7 % 낮았다. R725는 그 파일들을 건드리지 않았다.
- **원인(추정):** Unity `Quaternion.Angle`은 두 회전의 내적이 1 − 1e-6보다 크면(약 0.16° 아래) 0을 돌려준다. 프레임 사이 회전이 작을수록 더 많이 버린다(`RoyalObservatoryValidation.cs:366`이 편집기 틱마다 더함).
- **규칙:** 쌓인 회전은 작은 걸음을 더하지 말고 시작 자세와 지금 자세 사이의 각이나 규칙 함수의 값으로 잰다.

## 102. 주변광을 '하늘 모드 ↔ 3색 모드'로 바꾸는 순간 빛이 튄다 — 섞을 땐 구면 조화(`ambientProbe`)로, 하늘 모드에서 써 넣는다 (R734, 11-21)
- **증상:** 사용자 "마차뜰에서 도개교로 넘어갈 때 후처리 때문에 조명이 확 바껴". 마차뜰 · 서재 · 천문대 조명은 무게가 0을 넘는 첫 프레임에 판 장면의 하늘 주변광(구면 조화)을 위 · 옆 · 아래 세 점만 재서 3색(Trilight) 모드로 바꾸고, 무게 0에서 하늘 모드로 되돌렸다. 세 점짜리 3색은 원래 하늘 빛과 같지 않아 들어오는 순간과 나가는 순간에 한 프레임에 빛이 바뀌었다. 게다가 섞는 거리가 8 ~ 14 m(대부분 10 m 복도 안)에 0.5초라 달리는 폰은 1초 남짓에 전부 지나갔다.
- **사실(Unity 6000.3, `ZoneLightCheck`가 빈 장면의 흰 구로 잼):** ① 3색 모드에서 색을 넣으면 Unity가 **바로** 그 구면 조화를 `RenderSettings.ambientProbe`에 만든다(읽어 오면 그려진 것과 같음) ② **하늘 모드에서 써 넣은 `ambientProbe`는 그대로 그려지고**, 두 값의 반반은 화면에서도 정확히 반반 ③ **3색 모드에서 써 넣은 `ambientProbe`는 무시된다**(색에서 다시 만듦) ④ 3색을 '하늘이 위에서 오는 빛'으로 직접 적분한 근사는 Unity 것과 0.2 넘게 다르다(Unity의 3색은 훨씬 진하다).
- **규칙:** 지역 조명을 섞을 때는 모드를 바꾸지 말고 구면 조화끼리 섞어 **하늘 모드**에서 `ambientProbe`로 써 넣는다. 목표 3색의 조화는 Unity에게 만들게 해서 읽어 온다(`ZoneLight.Gradient`: 잠깐 3색을 넣고 읽은 뒤 되돌림). 장면 빛을 '처음 들어올 때 적어 두고 0에서 되돌리는' 일은 곳마다 따로 하지 말고 하나(`ZoneLightMixer`)가 한다 — 두 곳이 동시에 걸리면 서로의 빛을 장면 빛으로 적어 잘못 되돌린다.

## 103. FBX 안 메시 오브젝트가 파일과 같은 이름이면, 이름으로 모델을 찾는 코드가 두 번 걸린다 (11-22, 동관 보이지 않는 벽)
- **증상:** 사용자 사진 + "동관 쪽에 여기 보이지 않는 벽에 막히는 문제". 보수 중인 동관(B) 입구 띠(체크무늬 바닥)의 가운데 통로 옆에서 폰이 막힘.
- **원인:** R701 소품 충돌 상자(`MiniGameModels.TableBoxes`)는 `B_StationEnv` · `B_HallEnv`라는 이름의 Transform을 찾아 그 '매단 틀'(180° 피벗의 부모)에 표의 상자를 깐다. B의 FBX는 메시 오브젝트도 파일과 같은 이름이라 모델 뿌리와 그 안 메시가 둘 다 걸렸고, 메시 쪽에서는 '틀'이 180° 돌아간 피벗이라 상자 표가 거울처럼 뒤집혀 한 번 더 깔렸다 — 소품이 없는 자리(입구 띠 x ±3.4 · z 1.8~4.4, 높이 1.3 m, 홀 쪽은 입구 밖 z −23)에 보이지 않는 상자. E · J는 메시 이름이 달라 괜찮았다.
- **규칙:** 이름으로 모델 뿌리를 찾을 때는 부모가 같은 이름이면 건너뛴다(`TableBoxes`). `MiniGamePrefabValidation.CheckPropBoxes`가 `PROP_COL <모델>` 그룹이 그 모델 바로 옆(모델의 돌아간 틀)에 있으면 실패로 잡는다. 확인 방법: 사본 Unity에서 방을 짓고 '그림 없는 단단한 충돌체'를 꼭짓점 8개로 재어 목록 · 빨간 상자로 보기(두 꼭짓점만 바꾸면 상자 크기가 틀리게 나온다).

## 104. Blender 5.2 Cycles에서 볼륨 상자가 겹치면 겹친 곳의 구름이 네모나게 잘린다 (R793, 11-23, 인트로 구름 층)
- **증상:** 구름 층을 정사영으로 렌더하니 구름 여러 개가 곧은 세로 · 가로 선으로 잘려 네모난 홈이 났다(상자 가장자리에서 밀도를 0으로 줄여도 그대로).
- **원인:** 구름마다 볼륨 상자(재질 따로)를 두었는데 상자가 서로 겹쳤다. 겹친 곳에서 두 볼륨이 더해지지 않고 한쪽이 지워졌다(Blender 5.2.3에서 본 것, 원인 코드는 확인 안 함).
- **규칙:** 볼륨 상자끼리 겹치지 않게 둔다. 정사영 렌더면 깊이(카메라 방향)로 떼어 놓으면 화면은 그대로다(`render_sky.py`: 구름마다 y를 40씩, 상자 깊이 32).

## 105. 코드로 메시 꼭짓점을 늘릴 때 법선 · UV · 탄젠트를 한 꼭짓점만 붙이면 방 전체가 하얗게 날아간다 (R904, 11-28, 대연회장 · 왕의 서재)

- **증상:** 겹친 면 고침(R904) 뒤 대연회장과 왕의 서재가 통째로 하얀 빛에 묻히고 모서리만 검은 줄로 보였다(사용자 사진). 자동 점검(`CoplanarScan`)은 '겹침 0'으로 통과했다 — 점검이 위치만 보고 그림은 안 봤기 때문.
- **까닭:** 면을 따로 띄우려고 꼭짓점을 복사하면서 `if (normals.Count == n) normals.Add(...)`로 썼다(n = 원래 꼭짓점 수). 첫 복사 뒤 개수가 n+1이 되어 두 번째 복사부터 법선 · 탄젠트 · 색 · UV가 붙지 않았고, 개수가 꼭짓점 수와 달라 `SetNormals` · `SetUVs`를 건너뛰었다. Unity는 꼭짓점 수가 바뀌면 나머지 속성을 버리거나 0으로 채운다 → 법선 0 · UV 0이라 조명 · 반사가 터진다.
- **규칙:** 꼭짓점을 추가하는 코드는 ① 속성마다 '원래 있었는지'를 처음에 한 번 정하고(`list.Count >= n`) 복사할 때마다 빠짐없이 같은 수를 붙인다. ② 끝에 모든 속성 목록의 길이 = 꼭짓점 수인지 확인하고 다르면 오류로 멈춘다. ③ 점검이 통과해도 **반드시 그림 한 장**을 찍어 본다(`Tools/Run-GrandBanquetHall.ps1`처럼 사진을 남기는 점검). ④ 서브메시끼리는 꼭짓점을 같이 쓴다 — 한 재질의 면만 움직이려면 그 꼭짓점을 복사해야 하고, Blender 링크 복제(같은 메시를 여러 오브젝트가 씀)는 메시 한 번만 고친다(`CoplanarLiftImporter`, Gameplay `CoplanarNudges.LiftFaces`).

## 106. YardImpact · ClimbPeel은 벽에 매달린 폰을 절대 치지 못한다 — 매달린 폰의 몸은 전부 키네마틱이다 (R927, 11-25, 금고실 서랍장 벽)
- **증상:** 금고실 재구성에서 서랍장 벽의 서랍이 매달린 폰을 떼어 내야 했다. 서랍에 YardImpact를 달면 코드상 한 번도 맞지 않는다. 대연회장 R817의 샴페인 층(`ClimbPeel`로 손 떼기)도 사용자가 달려 보니 "아무 일도 일어나지 않음"이었다.
- **원인:** `YardKit.Movable`은 골반이 키네마틱인 캐릭터(온라인의 남의 폰 인형)를 거른다. 그런데 `RagdollPawn.ApplyClimbPose`가 벽을 타는 동안 몸 전체를 키네마틱으로 만든다. 그래서 `Movable`을 거치는 YardImpact · `ClimbPeel` · SlamChest · VaultPressWave는 매달린 폰을 모두 건너뛴다. 트리거 이벤트는 오지만 `Movable`에서 끝난다.
- **규칙:** 매달린 폰을 쳐야 하는 장치는 자기 판정을 쓴다. 금고실의 `VaultDrawerPunch`는 `ObstacleClock.Authority`인 PC에서 FixedUpdate마다 `Physics.OverlapBox`(키네마틱 몸도 잡힘)로 찾고 `IHitReceiver.ApplyHit(…, drop: true)`를 준다. 한 번 칠 때 한 캐릭터에 한 번이다. 왕실 시계탑(R775)의 빗살 `ClimbPeel`도 같은 이유로 지금 손을 떼게 하지 못할 것이다(사용자 확인 전, 고치지 않음). `YardKit.Movable` 자체는 모든 장애물이 쓰므로 바꾸지 않았다.

## 107. 벽에 붙어 서도록 접히는 여닫이 문짝은 그 쐐기 안에 선 폰을 벽에 짓누른다 (R927, 11-25, 금고실 문짝)
- **증상:** 금고실 낮은 길의 금고문 문짝(벽 경첩, 벽을 따라 서 있다가 반쪽을 닫음)이 다시 열릴 때, 벽 가까이 선 검사 몸 20개 중 8개가 문짝과 벽 사이에 0.17 ~ 0.28초 끼였다(0.5 m 깊이, Play 검사 P7).
- **원인:** 문짝이 벽으로 돌아가며 문짝과 벽 사이 쐐기가 닫힌다. 그 안의 몸은 쐐기의 열린 끝(문짝 끝 너머)으로만 나갈 수 있는데, 벽 가까이 있으면 +z로 밀어도 쐐기가 닫히기 전에 못 빠져나간다. 밀기만 하는 YardImpact는 넘어진 몸만 상자를 통과시킨다.
- **규칙:** 닫히는 쐐기가 생기는 부품은 미는 껍데기에 `YardImpact.shoveThrough`(R927, 기본 꺼짐)를 켜고 `ghostSeconds`를 남은 움직임만큼 준다. 넘어뜨리지 않고 밀면서 그 몸을 문짝 상자에서 통과시킨다. 검사는 통과 중인 짝(`Physics.GetIgnoreCollision`)을 '끼임'으로 세지 않는다. 통과가 끝나는 순간 겹쳐 있던 몸이 0.1초 안에 밀려나는 것은 끼임이 아니다.

## 108. ObstacleSpan의 `probeY` · `across` · `faceDirection`은 세계 값이다 (R927, 11-25, 금고실 검사)
- **증상:** 금고실 Play 검사는 구간을 (100, 5, 200)에 놓고 돈다. 빌더가 구간 좌표로 적은 `probeY`를 그대로 두면 5 m 어긋나 SectionValidator의 폭 검사가 엉뚱한 높이를 잰다(R927 검사기를 쓰며 코드에서 찾음).
- **원인:** `ObstacleSpan`의 세 값은 툴팁대로 세계 값인데, 빌더는 구간을 원점에 두고 지을 때의 값을 적는다. 원점에 돌림 없이 선 구간(Edit 검사, 코스 프리팹 시험)에서만 맞는다. 이 값은 검사기만 읽어 게임에는 영향이 없다.
- **규칙:** 구간을 옮겨 놓고 검사할 때는 span을 세계 값으로 바꿔 재고 되돌린다(`RoyalVaultValidation` P10). 새 빌더는 구간 기준으로 적고, 검사기가 바꾼다.

## 109. 격자 속으로 가라앉는 키네마틱 굴림은 그 위에 선 폰을 초속 10 ~ 12 m로 튕긴다 (R927, 11-29, 금고실 굴림)
- **증상:** 금고실 첫 전체 봇 측정에서 '튕김' 15건이 모두 두 자리, 동쪽 회랑 끝 격자(z 101)와 금화 비탈길 아래 격자(z 143.4)에서 났다. 폰이 수평 10 ~ 12 m/s로 날아갔다.
- **원인:** `RollingSpawner`는 굴림을 마지막 1 m 동안 격자 속으로 내린다. 지름 1.6 m 금화는 초속 4.5 m로 오면서 초속 약 8.5 m로 내려간다. 키네마틱 몸이 그 속도로 발밑을 파고들면 물리가 겹친 몸을 옆으로 밀어낸다. 타격(`Strike`)도 가라앉는 동안 계속 쳤다.
- **규칙:** 코드로 설정한 굴림(`RollingSpawner.Setup`)은 `drainZ`를 지나면 충돌체를 끄고 치지 않는다(`Sinking` · `Sink`, 놓을 때 다시 켬). 사용자가 해 본 대계단(Setup 없음)은 그대로 두었다. 가라앉거나 땅에서 솟는 키네마틱 부품은 그동안 몸을 통과시킨다.

## 110. 걷는 방향을 축으로 기우는 판은 그 위의 폰을 떨어뜨리지 못한다 — 폰은 45° 비탈도 걷는다 (R927, 11-29, 금고실 샹들리에)
- **증상:** 샹들리에(지름 3.8 m, z축으로 35°까지 기움)에서 눈 감은 봇이 한 번도 떨어지지 않았다. 미끄럼 보조를 두 배(12 m/s², 6 m/s)로 올려도 0 %였다. 기울 때 판 위에 있던 봇은 75 ~ 100 %였다.
- **원인:** 판이 진행 방향(z)을 축으로 기울어, 축 위를 걷는 몸은 거의 움직이지 않는다. 폰의 걷기 제어는 45° 비탈도 걷고(래그돌 실험실 15 · 30 · 45° 비탈), `ImportedObstacleActor.Accelerate`의 속도 더하기를 다음 스텝에 되돌린다. 잎판(VaultPlate)이 미끄러뜨리는 건 60°까지 기울어 중력이 이기기 때문이다.
- **규칙:** 35° 안팎으로 기우는 바닥이 사람을 떨어뜨려야 하면 기울 때 한 번 넘어뜨린다(`VaultTipDeck`의 throw: `ChandelierThrowAngle` 20°를 넘으면 캐릭터마다 한 번, 넘어뜨림 1초 · 비탈 아래로 3 m/s). 넘어진 래그돌은 젖은 판에서 미끄러진다. 경고 램프가 그보다 먼저 켜져야 한다(0.92초 전).

## 111. 걷는 사람 쪽으로 오는 기울기 물결은 기다릴 곳이 없어 거의 못 건넌다 (R927, 11-29, 금고실 샹들리에)
- **증상:** 샹들리에 셋이 k × 0.9초 일찍 기울면(3 → 2 → 1번 순서), 신중한 봇은 출발 시각의 1 ~ 4 %에서만 세 판을 이어 건넜다. 넘어뜨리기를 넣자 질주 봇이 같은 판에서 12초마다 다시 떨어졌다(한 번에 19번).
- **원인:** 지금 판에서 다음 판을 기다리면 지금 판이 0.9초 뒤 기우는데, 다음 판은 1.3초 동안 기운 채다. 판 위에서 기다릴 수 없으니 세 판을 '수평 시간 − 2 × 간격' = 2.9초 안에 이어 건너야 하는데, 실제 걸음(판 건너기 + 점프)은 3.2 ~ 3.9초다.
- **규칙:** 차례로 움직이는 발판의 물결은 걷는 방향으로 보낸다(지금 k × 0.6초 늦게: 1번 판이 평평해지자마자 따라가면 이어진다). 설계할 때 '판 위 기다림'이 가능한지와 이어 건너기 창(수평 시간 ± 간격 × 판 수)을 먼저 계산한다.

## 112. 오르는 발판 위로 바깥에 걸친 난간은 발판 가장자리의 몸을 난간 밑으로 짓누른다 (R927, 11-29, 금고실 저울)
- **증상:** 발코니 남쪽 난간이 가장자리 바깥(z 182.2 ~ 182.5, 바닥 1 m 아래까지)에 서 있었다. 저울판 북쪽 끝에 선 몸이 난간 밑으로 0.2 m까지 들어가, 판이 오를 때(데크 높이 약 10 m부터) 난간 밑면에 눌릴 자리였다(코드 검토의 계산).
- **원인:** `Rail`은 기본으로 바닥 1 m 아래까지 내려오고 가장자리 바깥에 선다. 그 아래로 오르는 발판이 지나가면 발판 위 몸의 윗부분이 난간 발치와 겹친다.
- **규칙:** 오르내리는 발판이 닿는 가장자리의 난간은 바닥 위에, 가장자리 안쪽에 세운다(`Rail(…, z0, z0 + 두께, y, 0f)`). 발판 위 몸(골반 + BodyHalf)과 난간 면 사이를 계산으로 확인한다(지금 0.145 m).

## 113. 봇 대기열에서 '앞사람이 없을 때 출발'은 밀려난 봇 하나로 영영 멈춘다 (R927, 11-29, 금고실 봇)
- **증상:** 금고실 전체 봇 측정에서 원형 금고문 앞 봇 5명, 다음엔 12명 전원이 3분 동안 기다렸다(한 판 통과 0). 체스판에서는 한 봇이 계급 1에서 두 파일 사이를 112초 오갔다.
- **원인:** 첫 자리 봇은 '문간 쪽 1.2 m 앞에 아무도 없을 때'만 출발했다. 그런데 닫히는 문에 밀려난 봇이나 뒤에서 밀려 닫힌 문짝에 붙은 봇이 그 자리에 서면, 그 봇은 뒤 자리로 못 돌아가고 첫 봇은 그 봇을 기다린다. 체스판에서는 '자기 파일로 걷기' 가지가 옆 칸으로 비킨 선택을 매번 되돌렸다.
- **규칙:** 봇의 '앞사람' 조건은 실제로 지나가는 중(Going)인 봇만 센다. 한 걸음의 선택을 다른 가지가 되돌리지 않게, 목표를 고른 뒤에는 처음 줄 서기 가지를 건너뛴다. 사람과 달리 봇은 비켜 서지 않으므로 대기열 시험은 12명이 한꺼번에 오는 경우를 꼭 돌린다.

## 114. 두꺼운 둥근 바닥의 테를 스치는 바닥 광선은 그 옆면의 발치를 '바닥'으로 읽는다 — 위를 보지 않는 면은 바닥이 아니다 (R928, 11-29, 금고실 검사)
- **증상:** 금고실 v6 검사기의 바닥 광선이 도는 금화(지름 9 m, 두께 1 m, 96각 충돌체)의 테를 스치면 금화의 옆면에 맞아, 윗면보다 1 m 아래인 발치를 바닥 높이로 읽었다. 틈 · 턱을 재는 줄이 1 m 턱으로 틀린다.
- **원인:** 다각형 테의 옆면도 윗면과 같은 `CourseFloor` 충돌체다. 아래로 쏜 광선이 테 바로 바깥을 지나면 윗면이 아니라 옆면에 맞는다. 도는 바닥은 자세마다 모서리 자리가 바뀌어 어떤 시각에만 나타난다.
- **규칙:** 바닥 광선은 맞은 면의 법선이 위를 볼 때(`Vector3.Dot(hit.normal, up) ≥ 0.5`)만 바닥으로 센다(`RoyalVaultValidation.Ground`). 두꺼운 둥근 바닥(금화 탑 · 도는 금화 · 저울판)을 재는 다른 검사도 같다.

## 115. YardImpact는 `solid` 상자의 가장 가까운 면으로 맞는 쪽을 가린다 — 끝이 좁아지는 부품(보석)은 가운데를 지나는 얇은 판으로 가린다 (R928, 11-29, 금고실 보석)
- **증상:** 금고실의 보석 추(브릴리언트 컷 · 팔면체처럼 끝이 좁아지는 볼록 메시)에 보석을 감싸는 상자를 `solid`로 주면, 흔드는 쪽 면 대신 위아래나 앞뒤 면이 '가장 가까운 면'이 되어 맞지 않는다. 공처럼 가운데에서 재면 움직임에서 60° 넘게 벗어난 아래쪽 빗면에 닿은 몸을 놓친다(빌더가 코드를 읽으며 찾음, Unity 확인 전).
- **원인:** `YardImpact.solid`는 BoxCollider이고 맞는 쪽을 그 상자의 가장 가까운 면으로 가린다. `solid`가 없으면 넘어진 폰을 통과시키지도 않는다(`LetThrough`가 바로 끝남). 트리거 메시지는 그 충돌체의 오브젝트와 Rigidbody의 오브젝트에만 온다.
- **규칙:** 끝이 좁아지는 부품은 돌의 가운데 면을 지나는 얇은 트리거 판(흔드는 방향에 수직, 껍데기보다 크게)을 **자기 오브젝트에** 두어 `solid`로 주고, 돌은 `alsoSolid`, `judgePart`를 켠다(`RV gem <이름> (hit) side`). YardImpact와 같은 오브젝트에 두면 그 판도 맞는 트리거가 된다. 검사기의 이름 · 트리거 검사(E14)가 그 판을 받아들여야 한다.

## 116. 틈 위에 선 뿌리에 단 ObstacleSpan은 SectionValidator에서 바닥을 못 찾는다 — 장치가 쓰는 줄의 바닥 위 정적 뿌리에 단다 (R928, 11-29, 금고실 망치)
- **증상:** 금고실 v6에서 망치 축을 도는 금화 다리의 이음매(0.3 m 틈) 위로 옮기자, v5처럼 망치 뿌리에 단 span은 그 밑에 바닥이 없어 SectionValidator가 '장애물 자리에 바닥 없음'으로 실패할 자리가 되었다(빌더가 짓기 전에 찾음, Unity 확인 전).
- **원인:** SectionValidator는 span의 자리에서 아래로 바닥을 찾고 그 줄을 따라 양쪽 폭을 잰다. span을 단 움직이는 뿌리의 충돌체는 건너뛰므로, 움직이는 바닥(피스톤 · 도는 금화 · 저울판 · 타일)의 뿌리에 달면 잴 바닥까지 가린다.
- **규칙:** 장치가 틈이나 다른 부품 위에 서면 그 장치가 쓸고 지나가는 줄 위 바닥에 정적 `RV span …` 뿌리를 만들어 단다(금고실: 이음매 앞 금화 위, 매달린 머리 자리에서 0.2 m 남쪽). 그 줄에서도 장치가 길 폭을 다 덮는지 빌더가 확인한다(금화 반폭 3.005 m < 머리 반폭 3.2 m, 어긋나면 오류 로그). 움직이는 바닥과 보석에는 span을 달지 않는다.

## 117. YardKit.Cylinder의 20각 충돌체는 큰 둥근 바닥의 테보다 몇 cm 안쪽이다 — 둥근 바닥 사이를 뛰는 곳은 96각 그림 메시를 충돌체로 쓴다 (R928, 11-29, 금고실 도는 금화 · 저울판)
- **증상:** 지름 9 m 금화에서 20각 충돌체의 변은 테보다 5.5 cm, 지름 6.5 m 저울판에서는 4 cm 안쪽이다. 규칙이 1.3 m 이하로 잡은 두 테 사이 틈이 충돌체로는 두 몫(8 ~ 11 cm)만큼 넓어진다(빌더의 계산).
- **원인:** `YardKit.Cylinder`는 Unity 원기둥의 20각 충돌체를 그대로 둔다. `CourseBuilder.Cylinder`는 그림의 매끈한 96각 메시를 충돌체로 쓴다.
- **규칙:** 둥근 바닥끼리 뛰어 건너는 곳은 그림의 96각 메시를 볼록 MeshCollider로 준다(금고실 빌더의 `TrueRound` · 저울판). 검사기는 96각의 처짐만큼만 틈을 넓게 봐준다(금고실 E5 · P4).

## 118. AI 도구의 Write는 LF로 쓴다 — CRLF였던 파일을 통째로 다시 쓰면 줄 끝이 바뀐다 (R928, 11-29, 금고실 작업)
- **증상:** 금고실 v6 작업에서 통째로 다시 쓴 `.cs` · 문서가 LF가 되었다. 이 PC는 `core.autocrlf=true`라 작업 사본의 `.cs` · 문서는 CRLF다. 일부만 고친 파일은 두 줄 끝이 섞일 수 있다.
- **원인:** Write 도구는 늘 LF로 쓴다(부분 고침은 원래 줄 끝을 따른다). 프리팹 · 에셋 같은 Unity YAML은 `.gitattributes`(`unity-yaml eol=lf`)라 작업 사본도 LF다 — 파일마다 다르다.
- **규칙:** 고치기 전에 줄 끝과 BOM을 센다(python으로 `b'\r\n'`과 `b'\n'`의 수, 앞 3바이트). 통째로 다시 썼으면 원래 줄 끝으로 파일 전체를 바꾼다(python으로 읽고 쓰기). Git Bash의 `sed -i 's/$/\r/'`와 그 셸의 grep으로 센 수는 이 PC에서 틀리게 나왔다. 새 `.meta`는 LF(#92).

## 119. 검사용 캡슐 몸은 `ImportedObstacleActor`가 땅에 선 것으로 보지 않는다 — 땅과 공중을 나누는 장치는 캡슐을 공중 값으로 다룬다 (R928, 11-29, 금고실 바람 시험)
- **증상:** 금고실 검사기의 바람 시험(P7)에서 캡슐(0.3 × 1.2 m) 몸은 바람에 폰의 3.2 m/s가 아니라 공중 값 3.84 m/s(× 1.2)로 실려 간다(검사기를 쓰며 코드로 찾음).
- **원인:** `ImportedObstacleActor.Grounded`의 땅 판정(아래로 짧게 쏘는 검사)이 캡슐 가운데(0.6 m 위)에서는 땅에 닿지 않는다.
- **규칙:** 땅 · 공중에 따라 값이 다른 장치(바람의 `WindAirScale`)를 캡슐로 시험하면 공중 값으로 판정하거나 그 차이를 적어 둔다. 폰의 실제 값은 봇 · 사람으로 본다. 금고실 저울은 땅에 선 캐릭터만 '탄 사람'으로 세므로, 캡슐로는 시험 고리(`VaultScales.Hold`)로 탄 사람 수를 준다.

## 120. 도는 바닥 위에서는 같은 거리도 걸리는 시간이 다르다 — 봇의 박자 계산에 바닥이 실어 가는 것을 넣는다 (R928, 11-29, 금고실 봇)
- **증상:** v5의 망치 박자(구역을 땅 위 달리기 속도로 지나는 시간)를 도는 금화 다리에 그대로 쓰면, 계산으로 Jumper가 둘째 망치 구역에 약 0.4초 늦게 들어간다(봇 도구를 쓰며 찾음, Unity 확인 전).
- **원인:** 봇은 금화가 실어 가는 것을 거슬러 걷는다(옆으로 실리는 것을 먼저 지우고 남은 속도로 앞으로). 그래서 땅 위로는 더 느리다: 달리기에서 구역 하나가 땅 위 2.78초 대신 가운데 줄 동쪽에서 2.9초(첫째), 서쪽에서 3.1초(둘째)다. 가운데 줄 동쪽 1.2 m부터는 둘째 구역에서 Jumper의 여유를 지킬 수 없다.
- **규칙:** 움직이는 바닥 위의 박자는 바닥이 실어 가는 것까지 넣어 잰다(`RoyalVaultBotTest`의 `BridgeSeconds` · `HammerGoes`). 기다리는 자리도 계산이 맞는 줄에 둔다(J1 앞자리 x 0.8, 쉬는 칸 x −0.8). 규칙의 조심스러운 모형(`CarefulRunSeconds`)에는 실어 감이 없어 다리를 봇보다 빨리 잰다.

## 121. 가장자리에 걸쳐 멈춘 다이빙은 골반 밑에 바닥이 없어 '공중'으로 세어져 영영 일어나지 않는다 (R928, 11-29, 금고실 저울 · 공용 래그돌)
- **증상:** 금고실 저울판 사이를 3.3 m 다이빙 틈으로 넓힌 뒤 봇 측정에서, 조폐소 마루 가장자리에 다이빙으로 내린 봇 하나가 60초 동안 엎드린 채 굳었다. 가슴은 바닥 위, 골반은 낭떠러지 위였다.
- **원인:** `RagdollPawn`은 다이빙이 끝났는지 볼 때 골반 밑의 바닥을 찾는다(`aloft`). 가장자리에 걸치면 골반 밑에 바닥이 없어 늘 '공중'이었고, 공중이면 일으키는 조건(멈춤 · 시간 · 키 입력)을 아예 보지 않았다.
- **규칙:** 다이빙이 `DiveStuckTime`(0.3초) 넘게 멈춰 있으면 '공중'이어도 일으킨다 — 무엇엔가 얹혀 있는 것이지 날고 있는 게 아니다(가장자리에 서거나 구덩이로 떨어짐). 공용 폰 러시 다이빙 코드라 대계단 홀의 다이빙 틈 같은 다른 맵에도 닿는다(사용자 확인 전). 다이빙으로만 건너는 틈을 만들면 가장자리에 걸치는 경우를 봇 · 사람으로 꼭 본다.

## 122. 해시로 고른 슬롯의 끝이 시험의 1 ms 격자 위에 놓이면 그 순간이 두 슬롯 사이를 오간다 — 슬롯을 격자에서 어긋나게 둔다 (R929, 11-30, 금고실 도는 금화)
- **증상:** 도는 금화 셋이 슬롯을 함께 쓰게 바꿀 때(R929b) 슬롯 어긋남을 0으로 두면 슬롯 끝이 시계의 정수 ms(6.3초의 배수) 위에 놓인다. Core 시험은 시계를 1 ms씩 밟으며 `BridgeCoinCut(i, t - dt, t)`가 '앞 걸음과 이번 걸음의 슬롯 번호가 다를 때'와 같은지 보는데(`BridgeCoinCut exactly where the slot changes`), 끝에 놓인 tick에서는 `t - dt`와 앞 걸음의 `origin + (k - 1) dt`가 부동소수 반올림으로 끝의 서로 다른 쪽에 떨어져 둘이 다른 슬롯을 말해 실패했다. 시계 0 근처와 Unix 크기(1.76e9초) 시계에서 반올림이 다르다.
- **원인:** 슬롯 번호와 슬롯 안의 시각을 `Wrap(t + phase, slot)`의 나머지로 내므로 끝에서는 나머지가 0이나 slot 가까이로 나온다. 해시가 슬롯 번호로 돌기 · 멈춤 · 쪽을 고르니, 그 tick 하나의 자세가 다른 슬롯의 것이 된다.
- **규칙:** 시계에서 해시로 슬롯을 고르는 장치는 슬롯의 어긋남을 어느 정수 ms에서도 떨어진 값으로 둔다(금화 `BridgeSlotPhase` 0.3705초 — 7초 슬롯의 끝이 늘 ms 사이에 온다). 슬롯 번호와 슬롯 안의 시각은 한 번의 `Wrap`에서 함께 낸다(`BridgeU`, 함정판 `BoardPatternAt`과 같이) — 따로 내면 끝에서 서로 다른 슬롯을 말한다. 검사기는 슬롯 끝 바로 앞 · 위 · 뒤를 따로 읽는다(P1 `CoinEdge`). 이런 장치는 주기로 되풀이되지 않으므로 시계 시험은 '슬롯 안의 시각과 슬롯 번호가 같으면 같은 자세'를 본다.

## 123. 봇 · 검사 배치가 Unity가 끝난 뒤에도 안 끝난다 — 배치 Unity가 남긴 라이선스 도우미를 PowerShell이 기다린다 (R958, 11-30, 금고실 봇)
- **증상:** `Tools/Run-RoyalVault.ps1 -What Bots`(사본)가 Unity 로그는 끝났는데(`MemoryLeaks` 줄까지) 돌아오지 않는다. 사본의 `Unity.exe`는 없고, 연결 스크립트는 다음 단계로 넘어가지 않는다(씨앗 23 단계가 8분 일을 27분 붙잡음).
- **원인:** Windows PowerShell 5.1의 `Start-Process -Wait`는 그 프로세스의 자식까지 다 끝나기를 기다린다. 배치 Unity가 띄운 `Unity.Licensing.Client.exe`(부모가 끝난 배치 Unity)가 남아 있었다. 앞의 단계들(금화 · 씨앗 7)에서는 안 남았다 — 늘 그런 것은 아니다.
- **규칙:** 배치가 멈추면 `Get-CimInstance Win32_Process`로 부모 PID가 **끝난 배치 Unity**인 `Unity.Licensing.Client.exe`만 찾아 멈춘다(그 뒤 스크립트가 결과를 모으고 끝난다). 사용자가 본 프로젝트에 연 Unity와 그 자식, Unity Hub의 라이선스 도우미는 건드리지 않는다. 고치려면 `Start-Process -PassThru` 뒤 `$p.WaitForExit()`(그 프로세스만 기다림)로 바꿀 수 있다 — 아직 안 바꿈.

## 124. `partial` 클래스의 다른 파일에 있는 `static readonly` 값을 `static readonly` 필드로 받으면 0이 들어올 수 있다 (R960, 11-30, 대연회장 쉬운 길)

- **증상:** 대연회장 쉬운 길의 왕의 계단과 옮긴 체크포인트가 z 59.25가 아니라 z −1.33에 놓였다. 컴파일도 되고 오류도 없었다 — 사본 Unity의 걷기 검사(P24 · P25)와 사진에서 드러났다.
- **까닭:** `GrandBanquetHallBuilder.Relief.cs`의 `static readonly float EasyStairZ = BalconyZ0 - …`가, 같은 `partial` 클래스의 다른 파일(`GrandBanquetHallBuilder.cs`)에 있는 `static readonly float BalconyZ0 = LandZ - .8f`보다 먼저 계산됐다. 한 파일 안에서는 정적 필드가 적힌 순서대로 정해지지만, **파일과 파일 사이의 순서는 정해져 있지 않다.** 아직 정해지지 않은 `static readonly`는 0이다. `const`는 컴파일할 때 값이 박혀 괜찮다.
- **규칙:** `partial` 클래스의 다른 파일에서 `const`가 아닌 정적 값을 읽어 만드는 값은 필드가 아니라 **속성**(`public static float X => …;`)으로 쓴다. 좌표를 코드로 정하는 빌더에서는 자리를 숫자로 다시 읽는 검사(여기서는 `GrandBanquetHallValidation` P24 · P25)와 사진이 이런 것을 잡는다.

## 125. "게임이 안 읽는 파일"도 아트 스크립트는 읽는다 — 지우거나 형식을 바꾸기 전에 세 가지를 본다 (R961, 11-30, 용량 정리)

- **증상(잡은 것):** 용량 정리에서 셋이 지워지거나 바뀔 뻔했다. ① 코드 · 씬 · 프리팹 어디서도 읽지 않는 옛 정원 모델 `Assets/Resources/PawnRushGarden/RoyalWaterGarden.fbx` — 그런데 모델 내보내기 스크립트 14개(`bh_kit.py` · `ro_kit.py` · `rl_kit.py` …)가 그 `.meta`를 새 FBX의 설정 틀로 읽고 있었다. ② `Docs/**/ConceptArt`의 PNG — 문서용 그림으로 보고 JPEG로 바꿨더니 스크립트 46개의 경로가 함께 바뀌었다. 색 견본 · 텍스처 · 초상화의 **입력**이었다(`bh_textures.py`, `ro_textures.py`, `rl_textures.py`, `r5xx_material_swatches.py`). ③ "Assets와 똑같은 복사본"과 "옛 버전"으로 분류된 파일 150개를 남길 `.blend`가 링크하고 있었다(`BoatsSample_v1.blend`, `Materials/Textures/*.png`).
- **까닭:** Unity의 참조 검색(`AssetDatabase.GetDependencies`, GUID 검색)과 C# 문자열 검색은 `ArtSource`의 Python이 경로로 여는 파일을 모른다. 스크립트는 폴더를 변수로 잡고 이름을 조립해 읽으므로(`os.path.join(SHEETS, name)`) 파일 이름 검색에도 안 잡힌다. `.blend`의 링크는 이진 파일 안에 있다.
- **규칙:** 아트 · 문서 파일을 지우거나 형식을 바꾸기 전에 ① 남길 `.blend`를 Blender로 열어 `bpy.utils.blend_paths(absolute=True, packed=False, local=False)`로 읽는 파일을 뽑고 ② `ArtSource`와 `Tools`의 스크립트가 그 **폴더 이름**을 적는지 찾고(파일 이름이 아니라) ③ `Assets/` 안의 파일도 저장소의 스크립트가 경로로 읽는지 찾는다. 하나라도 걸리면 남기거나, 틀처럼 내용만 쓰는 것은 도구 쪽으로 옮기고 경로를 고친다(`ArtSource/Common/ModelImportTemplate.fbx.meta`). 기준과 결과는 [R961 용량 정리 기록](../Architecture/PROJECT_CLEANUP_R961.md).

## 126. 오래 갈라져 있던 브랜치를 합치면 main이 지운 코드가 충돌 조각을 타고 되살아난다 — 지운 이름으로 검색한다 (R965, 11-30, `JY-skill-test-1127` 병합)

- **증상(잡은 것):** R853에서 갈라진 스킬 브랜치를 R964의 main에 합쳤다. 충돌 다섯을 푼 뒤 테스트 파일에 main이 R963에 지운 왕좌 차지전 시험(`PawnRushThrone`)이 그대로 들어와 있었다 — 그 시험은 브랜치 쪽 충돌 조각(브랜치가 새로 넣은 시험 묶음 사이) 안에 있어서, 조각을 통째로 받으면 함께 들어온다. `CrownFinish`의 브랜치 조각도 차지전(`Contest`)을 불렀다.
- **까닭:** git은 "main이 지웠다"를 줄 단위로만 안다. 브랜치 쪽 조각이 지워진 줄과 새 줄을 함께 갖고 있으면, 조각을 받는 순간 지워진 줄이 돌아온다. 컴파일이 잡아 주지 못하는 경우도 있다(문자열 · 주석 · 테스트 이름만 남는 경우).
- **이렇게 한다:** 병합 전에 main이 그 사이 지운 이름을 모은다(`git log --diff-filter=D --name-only <갈라진 곳>..origin/main`, 그 커밋들의 제목). 충돌을 푼 뒤 그 이름들로 `Assets/` · `Tests/`를 검색해 0건인지 본다(이번: `ThroneContest|PawnRushThrone|IThroneStage|ChessSummons|\.Contest\b`). 그다음 컴파일과 테스트. 같은 병합에서 하나 더: 브랜치가 쓰던 `PlayerPrefs` 키(`ChessFight.PawnRushLoadout`)에 예전 구성이 남아 있어, 새 기본값을 쓰려면 키를 바꿨다(`.R965`) — 저장 형식의 뜻이 바뀌면(해금 치트 비트 → 해금 타이밍) 키도 바꾼다.

## 127. 스킬이 공중의 몸을 당기는 힘이 중력보다 크면 그 몸은 떨어지지 않는다 — 떨어지는 쪽은 당기지 않는다 (R966, 12-01, 비숍 교차 밧줄)

- **증상:** 비숍 밧줄에 걸린 상대가 낭떠러지로 떨어지면 낙사하지 않고 밧줄에 매달려 남았다(사용자: "줄이 안끊기고 귀속되는 버그"). 끊어짐(제 길이 + 3 m)에도 닿지 않았다.
- **까닭:** 공중의 몸에 주는 밧줄의 당김이 한 걸음에 초당 25 m/s까지 속도를 더했다(`ApplyLassoDrag`). 중력(9.8)보다 커서, 당김 쪽에 위 성분이 있는 한(상대가 비숍보다 아래) 몸이 늘어남 1 m 안쪽에서 버티는 평형이 생긴다 — 줄은 팽팽하지도 끊어지지도 않는다.
- **이렇게 한다:** 기물을 끌거나 붙잡는 스킬은 "상대가 공중이고 시전자보다 아래"일 때 상대를 당기지 말고(떨어지게 두고), 줄이 다 늘어나면 그 힘을 시전자 쪽에 준다(`TowLasso`). 되살아남(`Teleport`)에서는 상대 · 시전자 쪽의 줄을 모두 푼다(`DropLassoTies`). 확인은 사본 Unity의 `PawnRushSkillProbe` "bishop-r965" 4번(7 m 단에서 떨어뜨려 적 골반이 바닥 근처까지 내려가는지, 비숍이 끌려가는지).
- **같은 작업에서 하나 더:** 비숍이 끌려가는 한계를 밧줄의 '제 길이'(`lassoRest`)로 잡았더니 한계가 오지 않았다 — 그 길이는 상대가 멀어지면 `bishopRopeHaul`만큼 뒤에서 따라 늘어난다(감아 들일 때 덜컥거리지 않게 한 옛 규칙). 한계는 걸린 순간의 길이 · 휠로 고른 길이(`lassoCatch` · `lassoRestWant`)로 잡는다. 시험(봇 · 탐침)으로 "끌려간 거리"를 직접 재지 않았으면 몰랐다.

## 128. 빌드가 몇 시간 걸린다 — 라이트맵 모드를 '전부 유지'로 두면 Lit 계열 셰이더의 변형이 약 8배가 된다 (R981, 12-01, 11.30 빌드)

- **증상:** 11.30 빌드가 3시간 19분 돌다가 취소됐다(`Library/LastBuild.buildreport` — 취소된 빌드도 남는다: `Packaging assets - resources.assets` 11,769초, 결과물 없음). 11.23 빌드는 약 4분이었다. 사본에서 다시 빌드해 보니 `Universal Render Pipeline/Lit`의 ForwardLit 조각 셰이더 한 패스만 변형 34,048개, CPU 24스레드(i7-14650HX)를 다 써도 초당 약 1.5개 — 이 패스 하나에 4시간 가까이.
- **까닭:** 11-24 JY-gfx(`cb082068`, 실행 중에 놓는 구간에 구운 간접광)가 Project Settings › Graphics › Lightmap Modes를 Automatic에서 Custom으로 바꾸며 여섯 모드를 모두 켰다(`m_LightmapStripping: 1`, `m_LightmapKeep*: 1`). Custom은 맞다 — 자동은 빌드에 든 장면의 라이트맵만 보고 남기는데 구간은 실행 중에 놓여 장면에는 라이트맵이 없으니, 자동이면 구운 빛이 빌드에서 안 그려진다. 그러나 굽는 방식(`GfxBake`)은 간접광만 · 방향 없음 · 실시간 GI 끔이라 쓰는 모드는 Plain 하나뿐이다. 나머지 다섯(방향 · 실시간 GI 둘 · 섀도마스크 · 서브트랙티브)이 키워드 다섯(`LIGHTMAP_ON` · `DIRLIGHTMAP_COMBINED` · `DYNAMICLIGHTMAP_ON` · `SHADOWS_SHADOWMASK` · `LIGHTMAP_SHADOW_MIXING`)의 조합을 모두 남겨, URP Lit와 그 복사본(GfxLit · RcyTintLit)마다 변형이 불었다. 셰이더 · 설정이 바뀐 뒤의 첫 빌드(셰이더 캐시 `Library/ShaderCache`에 없는 변형)가 이것을 모두 컴파일한다.
- **이렇게 한다:** Custom에 Plain만 켠다(R981). 굽는 설정을 바꾸면(방향 · 섀도마스크 · 실시간 GI) 맞는 모드를 함께 켠다 — `GfxBake.cs`에 주석. 빌드가 오래 걸리면 `Library/LastBuild.buildreport`의 단계별 시간(Unity의 `BuildReport.GetLatestReport()`)과 빌드 로그의 `Compiling shader "…"` 아래 `After scriptable stripping: N` · `[Ns] a / b variants ready`로 어느 셰이더 · 패스가 많은지 본다. 첫 빌드가 길어도 끝까지 두면 다음 빌드는 캐시로 몇 분이다(취소해도 컴파일된 것은 캐시에 남는다). 같은 PC에서 다른 Unity가 셰이더를 컴파일하면 CPU를 나눠 쓴다. IL2CPP는 Mono보다 C++ 컴파일만큼 더 걸린다(11.30은 IL2CPP, 11.23은 Mono).

## 129. kinematic 몸에 속도를 넣으면 Unity가 몸마다 경고 한 줄 — 매 프레임 그러면 Player.log가 몇 분에 수백 MB (R982 · R983, 12-01, 연습장 · 룩 벽)

- **증상:** 12-01 빌드 시험에서 참가자 PC의 Player.log 263 MB 중 433만 줄이 `Setting linear velocity of a kinematic body is not supported.` · `Setting angular velocity …` 두 줄이었다(연습장 4분 35초, 초당 약 1만 5,800줄). 물리 담당 PC에도 경기 중 '선 속도'만 341줄(11조각 × 31걸음)씩 네 번. 11-15 빌드(R683)의 770줄과 같은 경고다.
- **까닭:** kinematic `Rigidbody`는 속도를 받지 않는다 — Unity는 넣은 값을 버리고 몸마다 경고를 쓴다. 꼭두각시(`SetNetworkPuppet`) · 벽 오르기(`ApplyClimbPose`) · 매달리기(`PlaceHanging`)는 폰의 11조각을 모두 kinematic으로 둔다. ① 연습장은 독수리를 탄 폰을 그 화면에서도 등에 앉히는데(`YardEagle.Seat` → `EagleRig.Ride` → `RagdollPawn.Teleport`, Update · LateUpdate · FixedUpdate마다), 연습장을 돌리지 않는 PC에서는 그 폰이 꼭두각시라 `Teleport`가 넣는 속도 0이 한 번에 22줄이 됐다. ② 룩 스킬 벽(`PawnRushKitWall`)이 벽 앞의 상대를 물리 걸음마다 `AddVelocity`로 밀었고, 벽을 타고 오르는 폰은 kinematic이었다.
- **이렇게 한다:** 폰 몸에 속도를 넣는 공용 길(`Teleport` · `SnapPose` · `AddVelocity`)은 `rb.isKinematic`이면 건너뛴다(R683의 `SetNetworkPuppet`, R983). 움직임은 같다(어차피 버려지는 값). 새 코드가 다른 기물의 몸에 속도를 줄 때는 이 공용 길을 쓰거나 같은 검사를 한다. 연습장 자동 점검(`Tools/Run-PracticeYard.ps1`)의 P10이 Play 동안 이 경고를 센다. 빌드 시험 로그를 받으면 `grep -c "kinematic body"`부터 본다.

## 130. 대기실의 물리 담당이 파티원이면, 파티가 통째로 떠날 때 그 PC는 자기만 장부에서 빼고 방을 넘겼다 — 떠난 파티가 다음 담당의 장부에 남는다 (R1011, 12-05, 매칭 부하 모의)

- **증상:** R1011에서 여러 파티가 든 공개 대기방도 파티째 더 오래된 방으로 옮겨 가게 하자, 매칭 부하 모의(6,000명 몰림, Steam 지연 흉내)에서 "한 사람이 두 방의 명단에 3초 넘게" 0 → 27번, "공개 방이 덜 찬 채 시작" 2 → 8번, "시작 때 자리 주인이 다른 방에 있음" 3 → 11번이 생겼다. 지연 없는 Steam 흉내(`ideal`)에서는 0이었다.
- **까닭:** ① 파티원(파티장 아님)이 물리 담당인 파티가 방을 떠날 때(파티장이 다른 방으로 옮김 · 다시 찾음 · 매칭 취소 — 파티원은 파티 route를 보고 따라 나감), 그 PC는 파티원 한 명이 혼자 나갈 때의 길(R644 "그 사람만 자리를 내놓는다")로 나가 **자기 자리만** 빼고 같이 떠나는 파티원의 자리는 장부에 남긴 채, 아직 Steam 목록에 보이는 앉은 사람(같이 떠나는 자기 파티원일 수도)에게 방을 넘겼다. ② 방 주인이 나가면 Steam은 주인을 바로 옮기고 나가는 PC가 마지막에 쓴 방 데이터는 버릴 수 있다(빈틈 B) — 다음 담당은 더 낡은 장부를 이어받아 넘겨받은 자리를 3초 지킨다(R689 `AdoptedSeatHold`).
- **이렇게 한다:** 파티와 함께 나가는 길(파티장의 이동 · 다시 찾기 · 취소와 그것을 따라 나가는 파티원)은 `LeaveMatchInternal(withParty: true)` — 물리 담당이면 파티 전원의 자리를 장부에서 빼고 **남는 사람**에게 넘기며, 남는 사람이 없으면 방을 닫는다. 물리 담당이나 Steam 방 주인이 든 파티는 다른 파티가 앉아 있는 방에서 옮겨 가지 않는다(`MayMoveParty` — 다른 파티가 먼저 옮겨 가고, 혼자 남으면 그때). 매칭 쪽을 바꾸면 Steam 지연을 넣은 부하 모의로 위반 표를 본다: 지연 없는 모의 세션 시험만으로는 이런 일이 안 보인다(모의기 위치는 [SESSION §14](../Network/SESSION.md)).

## 131. 한국어 입력 직후 코드로 입력 칸을 비우면 다음 글자들이 서로를 덮어써 한 글자만 남는다 — 칸을 새것으로 바꿔 끼운다 (R1024, 12-08, 12-07 내부 테스트)

- 증상(사용자): "채팅친 후에 한 글자 밖에 안쳐지는 버그". 채팅은 Enter로 보낸 뒤 `field.value = ""`로 칸을 비우고 닫았다. 한국어 입력기가 Enter에 마지막 글자를 넣은 바로 뒤라, UI Toolkit의 입력 칸에 조합 상태가 남아 다음에 친 글자들이 '아직 조합 중인 글자'를 덮어쓴 것으로 본다(Unity 이슈 UUM-102003 "not cleared when entering Korean characters" · UUM-122283 — 6000.3에서 일부 고쳐졌지만 이 길은 남음). 영상은 못 보고 짚은 원인이라 사용자 확인이 필요하다.
- 피하기: 텍스트 칸을 코드로 비우지 말고 `Game/FreshTextField.Replace`로 **같은 자리에 새 칸**을 넣는다(이름 · 클래스 · 길이 그대로, `ImeGuard.Watch`, 콜백은 주인이 다시 등록). 칸 자신의 이벤트 처리 중이 아니라 `Update`에서 바꾼다. 경기 채팅 `ChatBox`, 로비 1:1 창 `FriendChatWindow`가 이렇게 한다. 이름 칸 등 한 번 쓰고 닫는 칸은 아직 그대로.

## 132. Unity 에디터 하나를 여러 AI 세션 · 사용자가 같이 쓴다 — Play로 확인하는 동안 다른 세션이 스크립트를 고치면 시험 도우미의 기억이 사라지고, 에디터를 가져가기도 한다 (R1034, 12-09, 폰 러쉬 스킬 우선순위 확인)

- **증상:** MCP `execute_code`로 스킬 시험 씬을 Play해 장면들을 차례로 돌리던 중, 마지막 장면 뒤에 시험 도우미(예약 목록 · 기록을 `AppDomain` 데이터에 둔 것)가 "설치 안 됨" · "기록 없음"을 돌려줬다. 조금 뒤에는 에디터가 다른 씬(소드 파이트 아레나 시험)을 Play하고 있었다.
- **까닭:** 같은 PC의 다른 세션이 그사이 스크립트를 고쳤다. 편집기 설정이 "Recompile And Continue Playing"이라 Play 중에 도메인이 다시 올라오고(표 53), static · `AppDomain` 데이터 · 걸어 둔 콜백이 모두 사라진다. `Time.time`은 이어져서 겉으로는 계속 도는 것처럼 보인다. 그 뒤 다른 쪽이 그 Play를 끄고 자기 씬으로 바꿨다.
- **이렇게 한다:** ① 시작 전에 `EditorApplication.isPlaying`과 열린 씬을 보고, 남이 켠 Play면 기다린다(끄거나 컴파일을 시키지 않는다). ② 장면 하나가 끝날 때마다 숫자 기록과 사진을 바로 꺼내 파일로 둔다(`Logs/…`) — 도우미의 기억에 모아 두었다가 끝에 꺼내지 않는다. ③ 명령마다 도우미가 살아 있는지 먼저 묻고, 죽었으면 다시 설치해 그 장면만 다시 돌린다. ④ 끝나면 내가 켠 Play만 끄고 전에 열려 있던 씬으로 돌린다 — 이미 다른 쪽이 에디터를 가져갔으면 건드리지 않고 그 사실을 보고한다.

## 133. 대기실에서 파티가 다른 방으로 '옮기려고 나가는' 순간과 그 방이 '차서 시작하는' 순간이 겹친다 — 옮기는 규칙을 느슨하게 두면 나간 사람을 넣고 시작한다 (R1037, 12-09, 매칭 부하 모의)

- **증상:** 가정한 Steam 지연을 넣은 부하 모의(`Tools/MatchLoadSim`)에서 '시작 명단에 있는데 경기에 안 들어옴' · '파티원 일부만 경기에 들어감' · '두 방 명단에 함께 있음'. 지연 없는 모의 세션 시험(`SessionFlowTests`)으로는 한 번도 안 보인다.
- **까닭(셋이 겹친다):** ① 방을 나간 것이 방 담당 PC에 보이기까지 잠깐 걸린다(모의 0.3초). 그 사이 마지막 자리가 차면 나간 사람을 넣고 시작한다. ② R1011의 합치기는 '더 오래된 방 · 그 방 사람이 내 방에서 우리를 뺀 것 이상'이면 옮겨서, 11명이 앉은 방의 4인 파티가 7명 있는 더 오래된 방으로 떠났다 — 가장 자주 찰 방에서 가장 자주 사람이 나갔다. 후보 순서를 섞어 매칭이 빨라지자 이 겹침이 몇 배로 늘었다. ③ 대기실을 넘겨받은 PC는 앞 담당이 앉힌 사람을 3초 지키는데(R689), 담당이 몇 초마다 바뀌는 방(더 좋은 PC가 계속 들어옴)에서는 새 담당마다 3초를 처음부터 세어 나간 사람이 명단에 계속 남았다.
- **이렇게 한다:** 대기실에서 스스로 방을 떠나는 길(합치기 · 옆으로 옮기기)을 새로 넣거나 고칠 때 — ① 더 찬 방을 떠나 덜 찬 방으로 가는 규칙을 만들지 않는다(`Gathers`: 사람 수 → 오래된 순의 한 줄 순서). ② 방이 가만히 있을 때만 떠난다(`GatherQuiet` 5초 동안 인원 그대로, `RoomSettled`: Steam 방에 자리를 기다리는 사람이 없고 방이 넘어가는 중이 아님 — 넘어가는 동안은 방 기록이 멈춰 인원이 그대로로 보인다). ③ 검색이 돌아온 뒤에 한 번 더 본다(`roomChangedAt > asked`). ④ 시작 쪽에서도 막는다(`HoldingUnlistedSeat`). ⑤ 바꾼 뒤에는 `Tools/MatchLoadSim`로 [SESSION §16-2](../Network/SESSION.md)의 판(특히 초당 20 · 40명과 `trace=1`)을 돌려 위반 수를 본다. 취소 · 포기가 그 0.3초에 겹치는 것은 남는다(막을 수 없음).

## 134. 같은 PC의 다른 AI 세션이 `Tools/Test-NetworkCore.ps1`을 돌리는 중이면 "Core test compilation failed"가 난다 — 코드 오류가 아니라 실행 파일이 잠긴 것 (R1037, 12-09)

- **증상:** `error CS2012: Cannot open '…\Temp\NetworkTests\NetworkCoreTests.exe' for writing … Win32 IO returned 1224` 뒤 `Core test compilation failed.`. 스크립트의 마지막 줄만 보면 컴파일이 깨진 것처럼 보인다.
- **까닭:** 시험 스크립트는 늘 같은 자리(`Temp/NetworkTests/`)에 실행 파일을 만들고 돌린다. 다른 세션이 그 파일을 돌리는 동안에는 덮어쓸 수 없다.
- **이렇게 한다:** 오류 줄에 `CS2012` · `1224`가 있으면 잠깐 뒤에 다시 돌린다. 급하면 같은 소스 목록을 다른 출력 폴더로 컴파일해 돌린다 — 다만 Core 시험은 실행 파일 위치로 저장소를 찾으므로(`Assets/Resources/Localization/Strings.txt not found`) 세션 시험만 그렇게 하고, Core 시험은 정식 스크립트가 풀릴 때 돌린다. 부하 모의도 같다: `Build-MatchLoadSim.ps1 -Output <다른 경로>`.

## 135. 그림자 전용 '뚜껑'은 그림자 거리 안에서만 해를 가린다 — 그림자 거리보다 넓은 지붕 없는 홀은 먼 쪽 바닥에 해가 든다 (R1052, 12-10, 대연회장)

- **증상:** 사용자(12-09 빌드 시험 뒤) "특히 대연회장 같은 경우는 그 맵 안에서도 조명이 확 바뀌니까 어색했어". 64 × 72 m 대연회장에서 가까운 바닥은 실내 그늘, 카메라에서 40 m 넘는 바닥은 햇빛 — 그 경계가 카메라를 따라 움직인다(코드 · 모양으로 짚은 원인).
- **까닭:** JY 그래픽은 지붕 없는 홀을 실내로 보이게 하려고 그림자만 드리우는 판(`GfxMapLights.Lid`)을 위에 얹는다. 해(주 조명)의 그림자는 URP 그림자 거리(`PC_RPAsset` 40 m, 12-05 되돌림 — [GRAPHICS_ROLLBACK](GRAPHICS_ROLLBACK.md))까지만 그려지고, 그 너머 픽셀은 그림자 없이 해를 그대로 받는다. 창 칸이 막혀 있어도 마찬가지(대연회장은 22칸 모두 막힘).
- **이렇게 한다:** 그림자 거리보다 넓은 지붕 없는 방을 뚜껑으로 실내처럼 만들 때는 해 자체를 줄인다 — 그 구간의 맵 조명(`GfxMapLights.Maps`)에 `Look.SunInside = 0`(카메라가 그 안에 있는 동안 해 세기 0, `ZoneLight.SunScale`, 섞는 거리 · 0.7초로 들고 남). 그림자 거리를 늘리면 모든 씬의 그림자 해상도와 비용이 바뀐다.

## 136. '미리 읽기(Preload Audio Data)'를 끈 소리는 처음 울리는 순간 주 스레드에서 읽고 푼다 — 같은 소리를 듣는 모든 PC가 같은 순간 멈춘다 (R1052, 12-10)

- **증상:** 12-09 빌드 시험 — 폰 러쉬 세 판 모두, 모든 PC가 출발 1 ~ 10초 뒤 함께 0.13 ~ 0.32초 멈춤(원인은 추정 — 처음 쓰는 효과와 함께).
- **까닭:** `preloadAudioData: 0` · `loadInBackground: 0` · Decompress On Load인 소리는 `AudioClip` 물체가 있어도 데이터는 첫 `Play` 때 주 스레드에서 읽고 전부 푼다. 스킬 · 장치 소리는 모든 PC가 거의 같은 순간 처음 들으니 함께 멈춘다. 12-10 기준 폰 러쉬 스킬 25 · 정원 59 · 서재 26 · 홀 22 · 미니 게임 36 · 공용 스킬 3 · 감정 표현 179 · 소드 파이트 스킬 52 · 궁극기 64가 이렇다(마차뜰 · 대연회장 · 금고실 · 천문대 · 발소리는 미리 읽기 켬).
- **이렇게 한다:** 판의 소리는 불러오기 화면 뒤에서 `LoadAudioData()`로 읽어 둔다 — 폰 러쉬 `RoundPrewarm`(판이 들고 있는 소리 전부, 프레임마다 0.03초씩, 60초 넘는 것 · 스트리밍 빼고 풀린 크기 160 MB까지), 소드 파이트 `SwordFightPrewarm`(스킬 · 궁극기 소리 폴더를 통째로 불러 데이터를 읽고 경기 장면이 끝날 때까지 붙잡음). 처음 울릴 때야 `Resources.Load`하는 소리(감정 표현 등)는 미리 읽기로도 못 잡으니, 새 소리 폴더는 '미리 읽기'를 켜거나 판이 시작할 때 물체를 불러 두게 한다.

## 137. `Application.version`으로는 빌드를 못 가린다 — 이 프로젝트는 모든 빌드가 0.1.0이다 (R1054, 12-10)

- **증상:** [빌드 시험 12-09 §13-2](../Network/BUILD_TEST_2026-12-09.md)에 '플레이 로그 표시 줄의 `Application.version`으로 지난 실행 로그의 빌드를 가릴 수 있다'고 적었는데, 그 값은 빌드가 달라도 같다.
- **까닭:** `Application.version`은 Player Settings의 Version(`ProjectSettings.asset` `bundleVersion: 0.1.0`) 그대로이고 빌드를 뽑을 때 저절로 바뀌지 않는다. 이 프로젝트는 그 값을 올린 적이 없다.
- **이렇게 한다:** 빌드를 가릴 땐 빌드마다 새로 생기는 `Application.buildGUID`를 쓴다 — 편집기에서는 빈 값일 수 있어 그땐 프로토콜 문자열 끝(`SteamSession.Protocol`의 'v84')으로(`SteamPlayLogs.BuildId`). 사람이 읽는 버전이 필요해지면(출시 빌드 표시 등) Player Settings의 Version을 빌드마다 올린다.

## 138. Steam 연결 수치로 '물리 담당 업로드가 찼는지'는 핑으로만 바로 보인다 — 대기열은 고정 256 KB/초 기준, 받은 비율은 20 ~ 30초 늦은 보고 (R1054, 12-10)

- **증상:** 60장 안정장치(`FastSnapshotGuard`)를 처음엔 '한 사람이라도 Steam 대기열이 차면' · '절반 이상이 받은 비율 90 % 밑이면'으로 짰다. 따로 띄운 검토에서 둘 다 물리 담당 집 회선을 제때 못 본다는 것이 나왔다 — 판 전의 낮은 받은 비율이 판 시작 1초 만에 30장으로 내리고 같은 값이 기다림을 계속 늘릴 수 있었다.
- **까닭:** ① Steam 네트워킹(GameNetworkingSockets)은 연결마다 보내는 속도를 `SendRateMin` = `SendRateMax` 기본 256 KB/초로 고정한다(소스 `DEFINE_CONNECTON_DEFAULT_CONFIGVAL( int32, SendRateMin, 256*1024, … )`, 설명에 회선 추정은 '언젠가'). 이 프로젝트는 그 값을 정하지 않는다. `m_cbPendingUnreliable` · `m_usecQueueTime`은 이 고정 속도에 견준 것이라, 4 대 4 한 사람 약 50 KB/초로는 집 회선이 차도 거의 안 오르고 넘친 것은 공유기에서 기다리거나 버려진다. ② `m_flConnectionQualityRemote`는 상대 Steam이 보낸 마지막 보고의 `1 − 잃은 몫 − 순서 바뀐 몫`이다 — 보고는 약 20초(늦어도 30초)마다 오고(`k_usecLinkStatsInstantaneousReportInterval` 20 s · `…MaxInterval` 30 s) 그 보고는 지난 약 5초(`k_usecSteamDatagramLinkStatsDefaultInterval`) 것이다. 보고가 오기 전엔 −1. 순서가 바뀐 패킷도 못 받은 몫에 들어가고 패킷 수가 적은 보고도 그대로 온다. ③ `m_nPing`은 오가는 패킷으로 늘 잰다 — 업로드가 차서 공유기에 쌓이면 바로 오른다.
- **이렇게 한다:** 물리 담당 회선이 붐비는지는 절반 이상의 핑 오름을 주된 신호로 본다. 받은 비율은 판의 첫 읽기 · 전환 뒤 5.5초가 지나 **바뀐** 값(새 보고)만, 대기열은 보조로만(절반 이상) 쓴다. 음수 · 0은 Steam이 아직 모르는 값이라 나쁨으로 세지 않는다. 보내기 속도를 직접 정하게 되면(`k_ESteamNetworkingConfig_SendRateMin/Max`) 대기열이 회선을 보게 되니 이 칸과 안정장치를 다시 본다.

## 139. YardImpact는 엉덩이에서 가장 가까운 면이 다가올 때만 맞히고, 밀기는 늘 수평이다 — 밑에서 솟는 것의 껍데기는 선 폰의 엉덩이보다 낮게, 위로는 `lift`로 (R969, 12-01, 옷방 시침핀)
- **증상:** 왕실 옷방의 시침핀이 솟아도 그 위에 선 폰을 맞히지 않았고(껍데기 상자가 핀 머리 위 0 ~ 0.9 m), 그 전에는(R967) 맞아도 위가 아니라 옆으로 4 m/s 밀렸다.
- **원인:** `YardImpact.Facing`은 껍데기 상자의 면 가운데 엉덩이(`FollowTarget`, 발바닥 위 0.256 m)에서 가장 밖에 있는(또는 가장 덜 안쪽인) 면을 고르고, 그 면이 엉덩이 쪽으로 움직일 때만 맞힌다. 엉덩이가 상자 **안**에 있으면 가까운 면이 밑면이 되어 '멀어지는 중'이 된다. 그리고 밀기는 `Flat(direction) * push`라 늘 수평이고, 위로 가는 것은 `lift` 한 숫자뿐이다.
- **규칙:** 밑에서 솟아 위에 선 폰을 치는 부품의 껍데기는 **윗면이 선 폰의 엉덩이보다 낮게**(옷방 핀: 머리 위 0.2 m까지) 둔다. 위로 던지려면 `lift`에 그 빠르기를 넣고 `knockbackForce`는 작게. 반지름마다 빠르기가 다른 것(오르골 빗살)은 `YardImpact`가 아니라 자기 부품이 직접 `ApplyHit`을 준다(`WardrobePluck`). 타격을 붙이면 대역 몸통 시험(`RoyalWardrobeValidation` P11, 금고실의 Probe)으로 실제로 맞는지 본다 — 자리와 박자만 보는 검사로는 안 잡힌다.

## 140. 꼭대기에 설 바닥이 없는 벽은 넘어 오르다 떨어지고, 벽에서의 점프는 벽을 떠나지 않는다 (R968, 12-01, 옷방 예복 걸이)
- **증상(설계 단계에서 찾음):** 도는 옷(오르는 면)의 꼭대기 위로 계속 오르면 떨어지고, '벽에서 뛰어 옆 레일의 옷으로 갈아타기'는 할 수 없었다.
- **원인:** `RagdollPawn.UpdateClimb`는 가슴 높이에서 면이 끝나면 `TryStartTopOut`으로 면에서 0.63 m 안쪽의 바닥을 찾고, 없으면 0.15초 뒤 손을 놓는다(위로 가는 것을 막는 것은 없다). 벽에서의 Space는 위로 1 m 솟는 것(`climbLunge`)이고 벽을 떠나려면 잡기를 놓는다. 잡는 면은 `NoClimbSurface` · `GrabOnlySurface`가 없는 것이고, 움직이는 면은 `IMovingSurface`(모든 `Obstacle`)라야 실어 간다.
- **규칙:** 오르는 면의 꼭대기에는 면에서 0.63 m 안쪽(양쪽 가장자리에서 0.3 m 넘게)에 **설 바닥**을 두고, 그 위 0.9 m는 비운다(옷방: 옷의 꼭대기를 안쪽으로 0.7 m 잇는 옷걸이 선반, 옷장 사다리 뒤의 회랑 띠 0.9 m). 한쪽 면만 오르게 하려면 반대 면 앞에 얇은 못 오르는 판을 댄다. 면에서 면으로 옮겨 타는 것은 '놓고 떨어져 다시 잡기' 아니면 '올라서서 뛰기'로 설계한다. 벽타는 폰은 kinematic이라 `YardImpact` · `ClimbPeel`이 닿지 않는다 — 떼어내려면 상자를 직접 겹쳐 보는 부품(`VaultDrawerPunch`, `WardrobeBrush`, `WardrobeDoors`)을 쓴다.

## 141. 폰의 키는 1.02 m다 — 사람 크기로 짐작하지 않는다 (R968, 12-01, 옷방)
- **증상:** 옷방 설계가 폰을 1.65 m쯤으로 보고 '밑 0.95 m 가로대는 다이빙으로만', '옷자락이 섬에서 1.5 m'를 잡았다. 실제로는 걸어서 가로대 밑을 거의 지나고, 점프(0.87 m)로 옷자락에 가슴이 닿지 않았다.
- **원인:** `RagdollPawn`의 엉덩이는 발바닥 위 0.256 m(`standHeight`), 머리 중심은 엉덩이 위 0.566 m, 머리 반지름 0.195 m — 머리 꼭대기 1.02 m. 벽을 찾는 광선은 가슴(엉덩이 + 0.2 m)에서 0.53 m 나간다.
- **규칙:** 높이를 잡을 때 `RoyalWardrobeRules.PawnHips · PawnTall · PawnChest · JumpRise`처럼 폰의 치수를 숫자로 두고 시험으로 묶는다(가로대 밑 < 키 − 0.3, 뛰어 잡는 면의 밑 < 가슴 + 점프 − 0.15). 그림 폰(시녀 등)도 1.02 m로 세워 크기의 기준이 되게 한다. 스킬의 숫자 표에도 옮긴다(병합 뒤).

## 142. 구간 검사의 길 틈은 가장 넓은 것 하나만 알린다 — 하나를 메우면 다음 것이 드러난다; 길의 점은 바닥 바로 위에 둔다 (R968, 12-01, 옷방)
- **증상:** 옷방 1막의 Edit 검사가 '오르골 자리의 틈 23.6 m 하나'만 알려 예상된 것으로 넘겼는데, 2막에서 오르골을 짓자 재단 가위(14.8 m)와 비단 길(11.1 m)의 틈이 차례로 나왔다.
- **원인:** `SectionValidator.Gaps`는 길을 5 cm씩 따라가며 **바로 아래** 바닥을 찾고 가장 넓은 틈 하나만 오류로 낸다. 옷방의 길은 두 비단 줄 사이의 가운데 선, 두 가윗날의 이음매(6 cm) 위로 지나가 그 아래에 바닥이 없었다.
- **규칙:** 진행 경로의 점은 실제로 밟는 바닥 위에 둔다(줄이 둘이면 한 줄 위, 이음매는 한쪽 판 위). '이 단계에서 예상'으로 넘긴 틈이 있으면 그보다 좁은 틈은 가려져 있다고 본다 — 장치를 지을 때마다 다시 돌린다.

## 143. 검사의 사진은 시계를 다음 시각으로 넘기기 전에 찍는다 (R968, 12-01, 옷방 검사)
- **증상:** 옷방 검사의 사진 로그가 전부 '다음 장면의 시각'으로 찍혔다(벌어진 가위를 찍으려던 둘째 사진에 닫힌 가위가 나옴).
- **원인:** 자세를 확인한 틱에서 사진을 줄에 넣자마자 시계를 다음 시각으로 옮겼고, 사진은 그 뒤 프레임에 한 장씩 찍혔다.
- **규칙:** 사진 줄이 빌 때까지 시계를 그 시각에 둔다(`RoyalWardrobeValidation`의 `posed`). 사진 로그에 찍힌 시각을 적어 두면 바로 보인다.

## 144. 원점에서 멀리 선 Rigidbody의 조각은 광선이 몇 cm 어긋난 곳에서 찾는다 — 정밀한 광선 검사는 원점에서, 그리고 '어디서' 틀렸는지를 먼저 찍는다 (R1027, 12-08, 옷방 검사)
- **증상:** 옷방 Edit 검사 E7(오므린 가위의 길을 따라 아래로 쏜 광선이 양 끝 두 곳에서만 바닥을 놓쳐야 한다)이 "세 곳"으로 떨어졌다. 셋째 틈은 고리와 자루가 겹쳐 있어 틈이 있을 수 없는 자리였다.
- **원인:** Edit 검사의 임시 장면은 열린 장면의 것이 광선에 걸리지 않도록 (0, 0, 20000)에 선다. 거기서 Rigidbody(가위 팔 — Edit 모드라 아직 kinematic도 아니다)에 딸린 볼록 `MeshCollider`에 아래로 쏜 광선은 조각을 **메시보다 4.5 ~ 7.4 cm 북쪽에서** 찾았다. 붙박이 콜라이더(발코니 · 재단대)는 정확했고, 같은 조각의 `Collider.bounds`도 메시와 같았다. 구간을 장면의 원점으로 옮기면 같은 광선이 기하대로 두 틈만 찾는다. PhysX 안의 어디서 생기는지는 확인하지 못했다(멀리 있는 몸의 자세를 단정도 실수로 다루는 탓으로 짐작한다 — 좁은 판정은 밀리고 bounds는 안 밀린다).
- **규칙:** ① 몇 cm를 따지는 광선 검사는 **장면의 원점에서** 한다 — 구간 뿌리를 잠깐 원점으로 옮기고 `Physics.SyncTransforms()`, 끝나면 `finally`에서 되돌린다. 다른 것이 걸리지 않게 하려면 `Physics.Raycast` 대신 그 구간의 콜라이더마다 `Collider.Raycast`로 묻는다(`RoyalWardrobeValidation.E7Shears` · `FloorUnder`). 붙박이 바닥만 보는 검사(E6 미끄럼)는 20 km에서도 맞았다 — 움직이는 몸에 딸린 조각이 문제다. ② 검사가 떨어지면 원인을 짐작하기 전에 **어디서** 떨어졌는지를 찍게 한다. 이번에는 "길이 두 조각의 이음선 위를 지나서"라고 짐작해 길을 옮겼다가 같은 숫자가 다시 나왔다 — 틈의 좌표와 그 광선이 맞힌 콜라이더의 이름을 찍고서야 보였다. ③ 두 조각이 만나는 선은 틈이 아니다: 놓친 광선은 길을 따라 ±2 mm 옮겨 다시 묻는다(`SeamSkip`).

## 145. `WardrobeMover`의 offset은 놓인 회전 안에서 더해진다 — 돌려 놓은 뿌리에 구간 좌표의 차이를 그대로 주면 길이 그만큼 돌아간다 (R1055, 12-10, 옷방 다리미)
- **증상:** 옷방 Play 검사 P5가 다리미 셋이 규칙의 자리에서 최대 25 m 떨어져 있다고 알렸다 — 가로 왕복 다리미가 x를 따라 가지 않고 z를 따라 남쪽으로 갔고, 8자 · 타원 다리미도 같은 크기로 다른 방향에 그렸다. 늘 0°를 보는 출구 지킴이만 맞았다. 그래서 P11의 왕복 다리미 타격 시험도 '맞지 않음'이었다. Edit 검사는 다 통과했다(깨우지 않아 첫 자세만 본다).
- **원인:** `WardrobeMover.Evaluate`는 `StartPosition + StartRotation * OffsetAt(t)`다 — offset은 **놓인 자리의 회전 안의** 좌표다(주석: "in the frame it was placed in"). 다리미는 처음 방향(yaw0 — 왕복은 90°)으로 돌려 놓고 offset에 구간 좌표의 차이(`IronXAt − x0`, `IronZAt − z0`)를 주어 길 전체가 yaw0만큼 돌아갔다.
- **규칙:** 돌려 놓은 뿌리에 `Configure(offset, turn)`을 줄 때 offset은 `Quaternion.Inverse(놓인 회전) * (구간 좌표의 차이)`로 준다(`RoyalWardrobeBuilder.Dress`의 `back`). 아니면 뿌리는 0°로 두고 방향은 turn에만 맡긴다. 시계로 움직이는 것은 자세를 규칙과 맞대는 Play 검사(P3 ~ P8)가 있어야 잡힌다.

## 146. `YardImpact`가 넘어뜨린 몸은 `solid`(상자)를 줘야만 그 부품을 지나간다 — 안 주면 움직이는 고체가 몸을 제가 가던 쪽으로 쓸고 가서, 정한 '던지는 방향'이 무색해진다 (R1057, 12-13, 옷방 귀걸이)
- **증상:** 귀걸이 나무의 방울에 맞으면 낮은 테(0.35 m)를 넘어 떨어져야 하는데, 봇이 빠른 방울에 네 번 맞고도 한 번도 넘지 않았다. 궤적을 보니 맞은 몸이 테 쪽이 아니라 **상자의 길이 방향으로 3 m** 쓸려 갔다. 던지는 방향을 기둥 바깥쪽으로 바꾼 뒤에도 같았다. 대역 몸통 시험(P11)은 처음부터 통과했다(첫 밀림의 크기만 봤다).
- **원인:** ① `YardImpact`가 미는 방향은 '부품이 가는 쪽'(`alongShare`)과 '부품의 선에서 바깥'을 섞은 것이다. 팔 끝에서 도는 공이 가는 쪽은 접선이고, 상자의 긴 변 옆에서는 그것이 길 방향이다 — 테 쪽이 아니다. ② 넘어뜨린 몸을 부품이 통과시키는 것(`LetThrough`)은 **`solid`(BoxCollider)가 있을 때만** 한다. 방울은 `SphereCollider`뿐이라 넘어진 몸이 계속 부딪혔고, 초속 5 m의 공이 그 몸을 제가 가는 쪽으로 쓸었다 — 타격이 준 속도는 한두 걸음 만에 덮였다.
- **규칙:** ① 던지는 방향을 정해야 하면 `lane`에 방향을 가진 Transform을 준다(그 +z로 민다 — 도는 방울 뿌리의 +z가 기둥 바깥쪽이다: `RoyalWardrobeBuilder.Chests`의 `hit.lane = drop`). ② 넘어뜨린 몸이 부품에 쓸리지 않아야 하면 `solid`에 상자를 주고(공 안에 닿지 않는 0.2 m 상자를 심었다) `alsoSolid`에 실제 고체를 준다. ③ "맞으면 어디로 가는가"는 첫 밀림의 숫자가 아니라 **맞은 뒤 1초의 궤적**으로 본다(봇의 `trace.csv`, 또는 대역 몸통의 나중 자리).

## 147. 기하 모형이 '통과한다'고 한 순간은 래그돌의 순간이 아니다 — 움직이는 장치를 언제 지날 수 있는지는 재서 정한다; 늦게 보는 봇에게 '계속 누르기'를 시키면 흔들린다 (R1057, 12-13, 옷방 반지 · 왕홀 봇)
- **증상:** ① 반지 상자에서 '때를 기다렸다 뛰는' 봇이 '무작정 뛰는' 봇만큼 걸렸다(통과 54 % 대 47 %) — 그래서 반지에 닿는 손해를 올려도 두 봇의 시간이 같았고, 맵을 잘못 조정할 뻔했다. ② 왕홀 위에서 '사람처럼'(0.35초 늦게 보고, 벗어난 쪽의 반대 대각선을 누름) 고친 봇이 한 판에 수십 번 떨어졌다(문간부터 3판에 83번) — 굴림이 센 것으로 읽힐 뻔했다.
- **원인:** ① 봇과 Core 시험이 함께 쓰던 반지 통과 모형(원통 여섯으로 된 몸 · 포물선)은 누운 반지 밑으로의 다이빙을 통과로 보았다(다이빙은 점프에서 시작해 먼저 위로 간다). 팔다리가 띠에 닿는 것, 서서 기다리는 자리가 반지의 휩쓰는 반경 안인 것도 모른다. 게다가 반지가 도는 방향에 따라 통과하는 때가 0.5초쯤 달랐다. ② 늦게 본 자리에 대고 한쪽을 계속 누르면(늦음 0.35초 × 옆 속도 1.8 ~ 2.5 m/s = 0.6 ~ 0.9 m) 지나쳤다가 되돌아오기를 점점 크게 되풀이한다 — 굴림과 상관없는 봇의 진동이다.
- **규칙:** ① 움직이는 장치를 '언제 지날 수 있나'는 모형으로 가늠만 하고 **탐침으로 잰다**: 봇이 아무 때나 시도하게 하고 시도마다 장치의 자세와 결과를 적는다(`RoyalWardrobeBotTest -wardrobeBotProbe` → `ringjumps.csv` — 뛴 순간의 각 · 속도 · '정면까지 남은 초'; 걸렸는지는 `hits.csv`와 잇는다). 봇의 판단은 그 잰 규칙으로 한다(`RingGoes`). Core 시험의 모형은 "되는 때와 안 되는 때가 다 있다"까지만 믿는다. ② 사람을 흉내 내는 봇은 **짧게 끊어 누르게** 한다(0.16 ~ 0.24초 박자, 누르는 몫은 벗어난 만큼), 그리고 늦게 본 자리에서 지금 자리를 어림하게 한다. ③ 봇의 낙하 · 타격 수가 이상하게 크면 맵을 고치기 전에 `trace.csv`에서 그 봇의 몇 초를 먼저 본다 — 이번에는 좌우로 커지는 흔들림이 바로 보였다.

## 148. 그림끼리의 틈을 부품의 `bounds`로 재면 틀린다 — 돌려 놓은 반달 뚜껑의 상자에는 뚜껑에 없는 모서리가 있다; 삼각형으로, 높이별로 잘라 잰다. 그리고 가만히 선 검사는 움직이는 것의 한 자세만 본다 (R1061, 12-13, 옷방 홀의 배경)
- **증상:** 홀 벽의 장식이 코스와 겹치지 않는지 보는 검사(E10)가 처음에 "상자 뚜껑의 끝이 벽 **밖** 0.09 m까지 나갔다"고 했다(실제로는 벽에서 0.5 m 안쪽). 삼각형으로 바꾼 뒤에는 Edit에서 통과했는데, Play에 같은 검사(P12)를 넣자 "큰 상자의 뚜껑이 벽의 까치발보다 0.2 m 더 벽 쪽에 있다"고 했다 — 이것도 실제 틈은 0.2 m쯤 있었다.
- **원인:** ① `Renderer.bounds`는 메시의 제 상자를 돌려 놓은 것을 다시 싼 상자다. 105° 젖힌 반달 뚜껑의 끝판은 제 상자(7 × 2.4 m)의 모서리 — 반달에는 없는 곳 — 가 벽을 지나간다. ② 삼각형 하나를 통째로 '가장 벽에 가까운 값'으로 칸마다 적으면, 기울어진 널이나 까치발의 옆면처럼 **높이에 따라 벽과의 거리가 달라지는** 삼각형은 한 높이의 값이 다른 높이의 칸에 적힌다. ③ Edit 검사는 움직이는 것을 지은 자세로만 본다: 큰 상자의 뚜껑은 Edit에서 닫혀 있고, 열리면 다른 상자의 뚜껑보다 1 m 높이(경첩이 높다) 벽에 다가온다.
- **규칙:** ① 그림과 그림 사이의 틈은 **삼각형으로** 잰다 — `bounds`는 먼저 거르는 데만 쓴다. ② 한 방향의 깊이를 지도(칸)로 견줄 때는 삼각형을 **지도의 행마다 잘라**(높이 y에서 자른 조각의 꼭짓점으로) 그 행의 값만 적는다(`RoyalWardrobeValidation.WallRoom` · `CutAt`). ③ 움직이는 것과의 틈은 **가장 다가오는 자세에서** 다시 잰다 — Play에서 시계를 그 순간에 세우고 같은 함수를 부른다(P12: 큰 상자 뚜껑이 활짝 열린 순간). ④ 벽의 장식 깊이처럼 '코스에서 물러나 있어야 할 거리'는 Rules에 두고(`RoyalWardrobeRules.Hall.cs`) 장식을 고칠 때가 아니라 **코스를 고칠 때도** 검사가 걸리게 한다.

## 149. 벽에 매달린 폰은 `YardKit.Movable`에 안 잡힌다 — 매달리는 동안 몸이 전부 키네마틱이라 네트워크 꼭두각시로 여긴다; 매달린 사람을 맞히려면 상자 안에서 `ICharacterDriver`를 찾는다 (R1062, 12-14, 옷방의 향수병)
- **증상:** 예복에 매달린 폰에게 향수의 김(트리거)이 닿아도 아무 일이 없었다. 바닥에 선 폰은 맞았다.
- **원인:** 벽 타기(`RagdollPawn.UpdateClimb`) 동안 폰의 모든 몸은 키네마틱이다(`ApplyClimbPose`). `YardKit.Movable`은 키네마틱 골반을 "네트워크로 움직이는 꼭두각시"로 보고 거른다. 그래서 `OnTriggerStay` + `Movable`로 맞히는 장치(반지 · 왕관 · 티아라의 `WardrobeTouch` 같은 것)는 매달린 사람을 못 본다.
- **규칙:** 매달린 사람도 맞혀야 하는 장치는 `WardrobeDoors`(옷장 사다리)와 `WardrobeSpray`처럼 **권한 쪽에서(`ObstacleClock.Authority`) 제 상자를 `Physics.OverlapBoxNonAlloc`로 보고, 닿은 콜라이더의 `GetComponentInParent<ICharacterDriver>()`** 로 사람을 찾는다(사람마다 한 번). 맞힐 때는 `ApplyHit(..., true)`로 손을 놓게 한다. 같은 장치를 Play 검사(P11)에서 **매달린 대역**으로도 한 번 시험한다.
- **다시 (R1101, 12-15, 지팡이 상자):** 벽을 타는 사람을 쓸어야 하는 지팡이를 처음에 `WardrobeTouch`(반지와 같은 `OnTriggerStay`)로 지어 같은 함정에 빠졌다 — P11의 매달린 대역이 '맞은 것 0'. `WardrobeTouch`에 `overlap`을 더해 권한 쪽에서 제 트리거 상자를 `OverlapBoxNonAlloc`로 본다(`Configure(..., overlap: true)`). 키네마틱인 사람에게는 속도를 넣지 않는다(치기만 — 손을 놓게).

## 150. 벽을 타기 시작하는 폰은 한 걸음에 오르기 자세로 옮겨지는, 질량이 끝없는 몸이다 — 옆에 선 폰을 차고, 그 폰을 잡은 폰을 날린다; 튕김은 짐작하기 전에 무엇에 부딪혔는지부터 적는다 (R1063, 12-14, 옷방의 올라타는 곳)
- **증상:** 재단대에서 예복 걸이 1에 올라타는 곳(아래 혀)에서 봇이 22 ~ 70 m/s로 튕겼다(재단대부터 네 판에 4 ~ 6번). 예복 자락과 혀 사이에 낀다고 짐작해 자락을 0.25 → 0.04 m로 낮췄지만 튕김은 남았다.
- **원인:** `RagdollPawn.UpdateClimb`가 오르기를 시작하면 `ApplyClimbPose`가 모든 몸을 키네마틱으로 바꾸고 `MovePosition`으로 오르기 자세에 놓는다. 첫 물리 걸음에 달리던 발 · 손이 0.3 ~ 0.6 m 옮겨진다 — 질량이 끝없는 몸이 15 ~ 30 m/s로 움직인 셈이다. ① 옆에 붙어 선 폰을 찬다(접촉 충격 1288). ② 그 폰을 잡은 손(`PawnHand`의 FixedJoint)은 키네마틱 몸에 매여 끌려가다 날아간다. ③ 매달린 두 폰은 서로 지나가 겹치고, 한쪽이 손을 놓아 움직이는 몸이 되면 겹친 채 밀려난다. 여럿이 한 벽에 몰리는 곳이면 어느 맵에서나 생긴다.
- **규칙:** ① 튕김은 원인을 짐작하기 전에 **기록**한다: 봇마다 마지막 2초(0.02초마다 골반 · 속도 · 상태 · 잡은 것 · 가장 센 접촉의 `Collision.impulse`와 상대 · `Physics.ComputePenetration`으로 박힌 것)와 튕긴 뒤 0.6초 — `RoyalWardrobeBotTest`의 `Ear` · `Remember` · `Recall` · `After`(`flings.txt`). 상대 이름 뒤의 "(moving)"은 키네마틱이라는 뜻이다 — 다른 폰의 몸이면 그 폰이 매달려 있다. ② 한 프레임에 잰 속도만으로 '튕김'이라 하지 말고 그 뒤에 어디로 갔는지 본다. ③ 맵에서 틈을 막는 것(자락 0.04 m)은 눈에 띄는 끼임을 없앨 뿐이다 — 폰끼리의 튕김은 공용 코드의 문제이고, 고치려면 사용자에게 묻는다(옷방 설계서 §32.3).

## 151. 맞물려 도는 두 팔은 가장 벌어진 각에서 날과 다른 팔의 손잡이가 만나는지 재고, 건너뛰기는 움직이는 부품만이 아니라 고정된 판까지 잰다 (R1102, 12-15, 옷방의 재단 가위)
- **증상:** 사용자가 Unity에서 본 재단 가위(R1060): 벌어질 때 한쪽 날과 다른 팔의 손잡이가 "거의 겹칠 정도로" 만났고, 승강장 → 첫 가위 · 둘째 가위 → 재단대를 달려 점프 + 다이빙("점프 슬라이딩")으로 손잡이를 밟지 않고 한 번에 건넜다. Core · Edit · Play · 봇 검사는 모두 PASS였다.
- **원인:** ① 가위의 두 팔은 서로 반대로 돌아 **한 팔의 날과 다른 팔의 손잡이가 같은 쪽으로 모인다.** 팔마다 75°면 사이가 30°뿐이라 날 뿌리와 자루가 약 56°부터, 날과 고리가 약 67°부터 실제로 겹쳤다 — 시험은 날 끝 사이 · 손잡이와 바닥 사이만 쟀다. ② 건너뛰기 시험은 **움직이는 손잡이**가 바닥에서 얼마나 떨어지는지만 봤다. 움직이지 않는 **나사 판**(반지름 2.3 m)은 바닥에서 4.85 m였고, 가장 먼 도약(전력 질주 점프 + 가장 이른 다이빙, 가슴까지 — `RoyalWardrobeRules.LongestLeap`)은 5.03 m였다.
- **규칙:** ① 맞물려 움직이는 부품은 **0° ~ 가장 큰 각을 5°마다** 서로의 윤곽 사이를 잰다(가위: `RoyalWardrobeRules.BladeToHandle` ≥ `BladeHandleClear` 0.5 m — 나사 판 아래에 숨는 곳은 빼고). 가장 벌어진 순간을 바로 위에서 찍은 사진을 함께 둔다(Play 63). ② "이 틈은 손잡이를 밟아야만 건넌다"를 지키려면 **디딜 수 있는 모든 것**(고정된 판 · 난간 위 · 다른 단)에서 다음 디딜 곳까지가 `LongestLeap` + 0.5 m를 넘는지 잰다(`BossGap`). ③ 입구 폭도 숫자다: 가장자리가 넓게 열려 있으면 옆으로 비켜 간 부품에 대각선으로 닿는다 — 열린 폭을 정하고(`ShearMouth`) 그 밖은 난간으로 막는다. 거리는 입구 선분에서 가장 가까운 부품까지 잰다(`HandleGap`).

## 152. 다 만들어진 영상에서 요소 하나만 지우기는 자국이 남는다 · Claude 앱 브라우저의 `canvas.toBlob`은 한 장에 1초 (R1104, 12-15, 시작 로고)

- **증상:** 시작 로고 영상(R84)의 퍼지는 고리만 지우려고 프레임마다 손봤다 — 시간 중앙값은 로고 흔들림 때문에 글자 테두리가 겹쳐 보이고 박힘 번쩍임까지 지웠고, 고주파 거르기도 흔들림 자국, 원을 찾아 빼는 방법은 고리가 글자 · 왕관 · 광택 · 빛 원판과 겹친 곳에 어두운 호가 남았다. 다시 만든 페이지를 앱 내장 브라우저에서 찍을 때는 `canvas.toBlob`(PNG · JPEG 모두)이 1920 × 1080 한 장에 약 1초 걸려 372장이 몇 분, 브라우저 창이 숨어 있으면 한 장에 3초 넘게 걸렸다.
- **까닭:** 고리는 흔들리고 번쩍이는 로고 위에 반투명으로 그려져 있어 '고리 없는 픽셀'이 영상 어디에도 없다. `toBlob`은 브라우저가 따로 미뤄 처리하는 일이라 이 브라우저에서 느리고, 숨은 페이지는 더 늦춰진다(`getImageData`는 8 ms).
- **이렇게 한다:** 영상의 한 요소를 빼거나 바꿀 일이면 원본(디자인 페이지 · 장면)을 고쳐 다시 찍는다. 원본이 없으면 영상에서 잰 값으로 원본을 다시 만든다(`ArtSource/Lobby/LogoIntro/logo.html`, `?cal=N`으로 옛 프레임과 맞댐). 페이지에서 프레임을 뽑을 때는 `getImageData` → RGB 줄 → `CompressionStream('deflate')`로 PNG를 직접 만든다(`logo.html`의 `png()`, 한 장 약 0.1초). 찍는 동안 브라우저 창을 띄워 둔다. 찍을 서버는 Bash 뒤에서 띄우지 말고 `.claude/launch.json` + `preview_start`로 띄운다(Bash로 띄운 서버는 이 세션에서 막혔다).

## 153. 한 덩어리 생물 모델에 옛 뼈 이름을 입힐 때 — 무게 없는 뼈는 Unity가 지우고, 앉은 자세는 게임 몸 기울기로 봐야 한다 (R1105, 12-15, 독수리 v2)

- **증상:** Tripo 한 덩어리 독수리에 v1 뼈 17개를 자동 무게로 입히자 Neck2에 무게가 0이었다(목이 머리 덮개 속이라 가장 가까운 겉면이 없음). Unity는 무게 없는 뼈를 가져올 때 지워(`optimizeBones`) `EagleRig`가 뼈를 못 찾는다. 앉은 자세 사진에서는 목걸이가 구겨지고 부리가 가슴에 묻혀 보여 무게를 몇 번 고쳤는데, 사진이 몸을 수평에 두고 있었다. 또 스크립트를 고치는 짧은 Python이 `io.open(p, "w", newline="잘못된 값")`에서 오류를 냈는데, 파일을 비운 뒤 오류가 나서 962줄 스크립트가 빈 파일이 됐다(대화 기록의 고친 순서를 다시 밟아 되살림).
- **까닭:** 자동 무게는 뼈에서 겉면까지 보이는 거리로 나눠, 속에 묻힌 뼈는 0이 된다. 게임은 앉은 독수리를 코 30° 위로 세우고(`Apply` pitch −30) 목을 그만큼 숙인다 — 수평 몸에 목만 숙이면 실제보다 30° 더 숙인 모양이다. `open(…, "w")`는 인자를 다 검사하기 전에 파일을 연다.
- **이렇게 한다:** 내보내기 전에 모든 뼈의 무게가 어딘가에서 0.05를 넘는지 검사해 안 넘으면 멈춘다(`tu_eagle_v2.py` stage_rig). 목처럼 속에 묻힌 사슬은 관절을 겉에 보이는 자리(목걸이 높이)로 옮기고 무게를 직접 나눈다. 자세 사진은 게임 수식(`EagleRig.Apply`) 그대로 — 몸 기울기 · 목 나눔까지 — 그린다. 스크립트를 코드로 고칠 때는 먼저 사본을 두고 `.new`에 다 쓴 뒤 `os.replace`로 바꾼다.
- **2차에 더 겪은 것(R1105, 12-15):** ① 낮은 모델로 색을 굽는 광선(`use_selected_to_active`, 우리 상자 0.04 m)은 눈구멍 · 부리 밑 · 목걸이 둘레처럼 깊은 홈에서 바로 옆 면(눈썹 · 부리)을 맞혀 회색 얼룩 · 흰 점이 생겼다 — 낮은 모델이 높은 모델에서 2 mm 안에 붙어 있으면 텍셀마다 위치를 굽고 `BVHTree.find_nearest`로 가장 가까운 높은 면의 UV를 읽는 쪽이 정확하다(`paint_low`). ② 높은 모델 제 UV에 AO를 구울 때 낮은 모델을 그대로 두면 그 면이 2 mm 위를 덮은 곳마다 광선이 바로 막혀 얼룩무늬로 까매진다 — 굽는 동안 `hide_render`. ③ 색으로만 금속을 정하면 금빛 홍채가 반쯤 금속이 되어(초승달) Unity 저녁빛에서 빨간 테로 보인다 — 눈은 따로 분류.
- **3차에 더 겪은 것(R1105, 12-15):** ① 가슴에 금빛 "✓" 긁힘이 찍혔는데 색 다듬기를 어떻게 바꿔도 안 지워졌다 — `smart_project`/`unwrap` 뒤 한 조각이 제 위에 겹쳐(가슴 면과 목걸이 메달이 같은 텍셀) 텍셀 하나가 두 곳에 칠해진 것. 텍셀의 3D 위치(위치 굽기)를 면 위치와 비교하면 바로 보인다. 펼친 뒤 면을 래스터로 찍어 이미 주인 있는 텍셀을 밟는 면을 찾고, 둘레 몇 줄과 함께 이음매로 떼어 다시 펼친다(`uv_overlaps` · `unwrap`, 몇 번 돌아도 완전히 0이 되지는 않으니 남은 곳이 같은 색끼리인지 본다). ② "찢어져 보이는" 어깨가 노멀을 꺼도 같으면 텍스처가 아니라 무게다 — 무게를 색으로 그려(Head 빨강 · Neck1 파랑 · 날개 초록) 같은 각도로 보면 빨리 찾는다. 이번에는 Tripo 부위 표시의 부리 상자가 목걸이 앞까지 품었고(부리는 끝에서 이어진 금만 셀 것), 둘레 몸이 가장 가까운 덮개 점의 뼈 사슬 전부를 받아 고개와 함께 끄덕였고, 자동 무게가 날개 뼈를 목걸이 바로 옆까지 줘 접은 날개가 목걸이 옆 줄을 끌어냈다. ③ 부위 덩어리(덮개)를 경계 상자 · 가까운 점으로 정하면 그 안에 갇힌 다른 색 조각(홍채 갈색)이 빠진다 — 덮개 밖 몸 덩어리와 이어지지 않은 조각은 덮개로.

## 154. 장치가 자기 아래 렌더러를 켜고 끄면 '덮기(렌더러 끔)'는 다음 프레임에 풀린다 — 메시를 비워야 한다 (R1088, 12-12, 깃발 연무뜰)

- **증상:** 모델 입히기(`FlagDrillYardDressing`)로 훈련병 회색 원통을 덮었는데(렌더러 끔), Play에서 모델 몸통 자리에 원통이 그대로 보여 훈련병이 '원통 + 모자 · 배낭'처럼 됨(사용자 화면).
- **까닭:** 훈련 블록(`DrillBlock.PosePicture`)이 연병장 끝 밖에서 블록을 숨기려고 매 `LateUpdate`마다 자기 아래 모든 `Renderer.enabled`를 다시 정함 — 꺼 둔 회색 상자도 다시 켜짐.
- **이렇게 한다:** 렌더러를 직접 켜고 끄는 장치(그림을 보였다 숨기는 무버) 아래의 회색 상자는 `covers`가 아니라 `blank`(MeshFilter의 메시를 비움)로 덮는다. 새 구간에 모델을 입힐 때 무버 코드에서 `.enabled =`를 먼저 찾아본다.

## 155. 모델의 겉 상자로 '회색 상자가 덮였다'고 보면 옆 빈 공간의 구조물까지 지워진다 (R1090, 12-12, 나이트 마구간)

- **증상:** 모델로 바뀐 회색 상자를 지우게 했더니 다락 아래 돌벽 · 기둥, 다락 통로의 사다리 구멍 난간까지 사라져 다락이 떠 보임(사용자 화면 두 번). 날뛰는 말은 몸통 모델이 안 보이고 머리 상자만 남음.
- **까닭:** ① 모델(건초 벽 등)의 바깥 상자 안이면 '덮임'으로 셌다 — 상자는 모델 옆 빈 공간도 품는다. ② 말 몸통이 처음부터 렌더러가 꺼진 충돌 전용 조각을 따라가 함께 숨었다. ③ 인형을 '부모 하나'로 묶어 한 단계 아래 머리 묶음이 빠졌다. ④ 같은 설정으로 내보낸 FBX가 Unity에서 반 바퀴 돌아 들어왔다(24번 재발).
- **이렇게 한다:** 덮임은 모델 메시의 실제 겉면(칸 단위 표본)으로 판정하고, 콜라이더가 있는 조각은 거의 다(64점 중 45점) 들어가야 지운다. 처음부터 꺼진 렌더러는 따라갈 조각에서 뺀다. 인형은 장치 바로 아래 자식 단위로 묶는다. 모델 방향은 Unity 로그(메시 bounds)로 한 번 재서 정한다. 지운 조각 목록을 검사에 남겨(`-Dressed`의 `covered by a model`) 그림과 같이 본다.

## 156. Unity가 새 `.cs` 파일 하나를 컴파일 목록에 끝내 넣지 않았다 — 같은 내용을 새 이름으로 옮기면 들어간다 (R1098, 12-14, 왕실 시계탑)

- **증상:** 사용자 Unity Play에서 시계탑 Z2(진자 · 드럼 · 추 · 계단 · 기계실)만 회색 상자로 남음. Console `[왕실 시계탑 입히기] 모델 44개`, 같은 파일로 사본 Unity는 65개.
- **까닭:** 사용자 Unity의 컴파일 목록 `Library/Bee/artifacts/<dag>/ChessFight.PawnRush.rsp`에 `RoyalClockTowerDressing.Z2.cs`가 없었다(같은 폴더의 `.Z1` · `.Z3`는 있음). 파일은 Unity가 켜져 있는 동안 다른 세션이 써 넣었고 meta도 생겼지만, 목록과 DLL(`Library/ScriptAssemblies/ChessFight.PawnRush.dll`)에 들어가지 않았다. 시각만 바꾸기(변경 0으로 봄), 내용 고치기(컴파일은 돌지만 목록은 그대로), 임시 새 파일 넣기(목록은 다시 만들었지만 Z2는 여전히 빠짐), meta 지우기(같은 GUID로 다시 생김) 모두 안 됐다. 왜 그 파일만 빠졌는지는 모른다.
- **이렇게 한다:** 입힌 모델이 사용자 Unity에서만 안 보이면 먼저 Console 숫자를 사본과 비교하고, 그 PC의 `.rsp`에 파일이 있는지 본다(`grep 파일이름 Library/Bee/artifacts/*/ChessFight.PawnRush.rsp`). 없으면 같은 내용을 **새 파일 이름**으로 옮기고 옛 파일 · meta를 지운다(`RoyalClockTowerDressing.Z2Lower.cs`는 곧바로 컴파일됨). DLL에 들어갔는지는 코드 속 문자열을 UTF-16으로 찾아 확인할 수 있다.

## 157. 경기 장면 안에서 다른 조명으로 그린 화면(로딩 · 대결 소개)이 주변광 프로브를 바꿔 둔 채 끝났다 — 판 전체가 어두운 갈색 (R1118, 12-18 Steam 빌드 시험)

- **증상:** "전체적으로 너무 어두워 … 코스 미니 게임 프리팹 씬이랑 실제 인 게임 … 재질이 바껴보이고 너무 무거운 느낌". 코스 프리팹 시험(로딩 화면이 없음)에선 괜찮음.
- **까닭:** 로딩 화면(`LoadingStudio.Render` — 경기 장면을 불러오는 동안 매 `LateUpdate`, 경기 장면이 켜진 뒤에도)과 대결 소개(`VersusStage.Render`)가 `RenderSettings.ambientMode = Trilight` + 홀 색으로 그린 뒤 모드와 색만 되돌렸다. Trilight 색을 넣는 순간 Unity가 `RenderSettings.ambientProbe`를 새로 만들고, Skybox 모드로 돌려놓아도 하늘 프로브는 `DynamicGI.UpdateEnvironment()` 전엔 돌아오지 않는다. 경기는 내내 홀의 어두운 갈색 프로브로 그려졌고, 맵 조명(`ZoneLightMixer`)은 그것을 '장면의 주변광'으로 적어 섞었다.
- **이렇게 한다:** 장면 안에서 `RenderSettings`를 바꿔 그리는 코드는 `ambientProbe`도 적어 뒀다가 **맨 마지막에**(색을 되돌린 뒤) 되돌린다(`LoadingStudio` · `VersusStage` · `MenuArt` 초상 · `SwordClashFigures`, `ZoneLight.Gradient`가 원래 하던 것). 결과 화면(`PawnRushResultStage`)은 따로 장면이라 괜찮고, 궁극기 화면(`PawnRushSkillFx.UltScreen`)은 프로브까지 되돌린다.

## 158. 11번이 새 맵 다섯 모두에서 다시 — `(float)시각`과 `long × float` (싱글은 시계가 0부터라 안 보인다) (R1072 · R1080 · R1083 · R1097 · R1098, 12-18 Steam 빌드 시험)

- **증상:** 싱글(코스 프리팹 시험)에선 괜찮고 온라인에서만: 깃발 연무뜰 훈련 블록이 10.2초마다 수백 m 순간이동하며 마당의 폰을 모두 날림 → 튕김 복구(`PawnRushRunaway`)가 체크포인트로 — 처음 98 m 동안은 출발 칸이라 "처음 장면으로 돌아가"(방장 로그: 10.2초 간격으로 전원 warp, 최대 1,361 m). 기우는 가로대가 128초에 한 번만 기움, 의장병 · 마구간 말 · 일꾼 · 회랑 사람들이 굳었다가 2분마다 튐, 주방 접시 · 팬이 안 흔들림, 시계탑 장치(시계탑 기록 참고).
- **까닭:** 온라인 `ObstacleClock.Now`는 Steam 서버 유닉스 초(약 18억 초)라 float로는 128초 단위로만 움직인다. ① `(float)time`을 `Mathf.Sin` · `Mathf.Repeat` · 애니메이션 시각에 바로 넣음 ② `long legs * float About`은 C#에서 **float 곱셈**(long이 float로 바뀜) — `t - legs * About`이 0 ~ 10.2가 아니라 −140 ~ +140.
- **이렇게 한다:** 시각은 double로 줄인 뒤 float로(`T.Mod(t, 주기)`, `(float)(t % 3600.0)`, `Obstacle.WrapDegrees`, `(float)Math.Sin(t * w)`), 횟수 × 주기는 `n * (double)P`. 새 맵을 온라인에 내기 전에 `(float)`과 시각 이름(`t` · `time` · `now` · `clock`), `long`/`int` × float 상수를 찾아본다. 안전망: 한 물리 단계에 5 m · 90° 넘게 움직인 장애물 자세는 쓸지 않고 옮긴다(`Obstacle.Leapt`, 로그 `[Obstacle] … 한 물리 단계에` 한 번).
- **싱글에서 미리 보기(R1118, 사용자 12-18 "넣어 줘"):** 코스 · 미니게임 프리팹 시험에서 **F12 온라인 시계**를 켜면 장치 시계가 장면 시간 + 지금 Unix 초(`ObstacleClock.SceneOffset`)라 경기와 같은 크기 — 새 맵을 Steam 빌드에 넣기 전에 켜고 2분 넘게 두고 장치 · 사람 · 말이 멈췄다 튀는지 본다. `Shared`는 false라 경기 시작 신호를 기다리는 장치(마차 · 시간 문)는 싱글처럼 움직인다.

## 159. 온라인 카메라 울렁임 — 다른 폰 · 한 프레임 스침 · GPU 메시 쓰레기가 카메라 벽이 됐다 (R1118, 12-18 Steam 빌드 시험)

- **증상:** "카메라가 너무 울렁거려 … 움직일 때마다 걸리고", 몇 사람은 특히 심함.
- **까닭:** ① `OrbitCamera`가 다른 폰 몸을 벽으로 봄(소드 파이트 `LabCamera`는 이미 무시) — 뒤에서 달려오는 폰마다 확 당겨졌다 풀림 ② R1083의 '이번 프레임 허용 거리로 바로 자름'이 기둥 · 모서리 · 모델을 한 프레임 스칠 때마다 당겼다 놓음 ③ 카메라 전용 껍데기(`CameraShells`)가 GPU에서 정점 번호로만 그리는 메시(마구간 지푸라기 "KS straw particles": 위치 Float16 4칸, 값을 안 채움)까지 구워, PC마다 다른 쓰레기 삼각형(500 m 넘는 것, PhysX 경고 — jiseong · 성한 PC)이 보이지 않는 카메라 벽이 됨.
- **이렇게 한다:** 카메라 부딪힘에서 자기 몸 · 다른 폰(`OrbitCamera.LooksThrough`) · 지나가는 장치를 빼고, 조준점 뒤 2 m 안의 벽만 곧바로 막고 나머지는 부드럽게. 껍데기는 위치가 Float32 3칸이고 꼭짓점이 상자 안인 메시만 굽는다. GPU에서 정점 번호로 그리는 메시는 이름에 particle · strand를 넣는다.

## 160. 깊이 텍스처로 표면 방향을 다시 만들 때 ddx/ddy는 모서리에서 틀린다 — 점선 띠 (R1118 · R1072, 12-18 Steam 빌드 시험)

- **증상:** 나이트 마구간 "이상한 줄무늬" — 조명 볼륨이 판자 · 건초 · 폰 외곽선마다 점선처럼 밝은 띠를 그림.
- **까닭:** `normalize(cross(ddy(P), ddx(P)))`는 2×2 픽셀 묶음 안의 차이다. 묶음이 깊이 모서리에 걸치면 앞 · 뒤 표면이 섞여 시선에 거의 수직인 방향이 나오고, 묶음 격자라 점선이 된다.
- **이렇게 한다:** 깊이로 다시 만드는 방향은 좌우 · 상하 이웃 가운데 가까운 쪽(같은 표면)으로 만든다(`KS_StableLight` · `ClockTowerLight` · `VaultWindowShafts`의 `SceneAt` / `DepthNormal`). 로비 장미창 빛줄기(`RoseShafts.shader`)도 같은 꼴이지만 이번엔 안 바꿈(경기 밖). 메시 자기 위치의 ddx/ddy(평면 음영, `PR_PalaceTrim` · `SkillWood` 등)는 괜찮다.

## 161. 구간 상자가 몇 km — 2 m씩 더하는 float 반복이 끝나지 않아 메모리 부족 (R1118, 12-18 Steam 빌드 시험)

- **증상:** 2판 시작에 모든 PC가 `OutOfMemoryException`(`GfxMapRig.Lid` ← `GfxMapLights.Dress` ← `GfxSections.Find`), 왕궁 주방을 입히던 중.
- **까닭:** `GfxMapLights.Box`가 크기 300 m 넘는 부품만 빼서, 작지만 아주 먼(또는 값이 무한인) 부품 하나로 상자가 몇 km가 됐다. `for (float x = …; x < …; x += 2f)`는 아주 큰 float에선 2를 더해도 값이 안 변해 끝없이 타일을 더한다. 주방은 그 뚜껑을 쓰지도 않음(`Lid = false`). 예외가 `Find`를 끊어 그 뒤 구간과 깨우기가 2초 미뤄졌고, 그 판엔 주방의 조명 구역(`GameCourses.Add`)도 같은 거대 상자였을 수 있다. 범인 부품은 코드에서 못 찾음.
- **이렇게 한다:** 상자에서 값이 없거나 구간에서 600 m 넘게 떨어진 부품을 빼고 앞 셋을 로그에 이름(`[JY-gfx] … 구간 상자에서 뺀 부품`), 타일은 정수 칸으로 1 km까지, 안 쓰는 뚜껑은 만들지 않음, `Dress`는 try/catch. 큰 좌표를 float 반복 변수로 걷지 않는다.

## 162. 8 m 낙하 규칙(`FallDistanceRespawn`)이 R86부터 어느 폰에도 없었다 — 새 맵 설계 · 코드 주석은 그걸 믿었다 (R1098 · R1118, 12-18 Steam 빌드 시험)

- **증상:** "왕실 시계탑에서는 바닥에 데드 존이 없어" — 종틀에서 계단으로, 꼭대기에서 다리로 14 m 떨어져도 그냥 착지(방장 로그: 한 명은 50초를 잃음). 싱글에서도 같았다.
- **까닭:** R69(10-07) 코스 01 v0.2가 캐릭터에 붙이던 `AddComponent<FallDistanceRespawn>()`가 R86(10-08) 코스 01 v0.4 재구성 때 빠졌고, 캐릭터 프리팹(`RagdollPawn.prefab`)에도 없었다. 듣는 쪽(`SteamPawnRushLink` · `PlaytestSpawner` · 낙하 알림 · 기록 · 탓)은 그대로라 오류가 없었다. 그 뒤 만든 구간들(대연회장 · 국왕 집무실 · 룩 성벽길 · 나이트 마구간 · 깃발 연무뜰 · 초상화 회랑 · 왕궁 주방 · 왕실 시계탑)의 주석이 "8 m 넘는 낙하는 캐릭터의 FallDistanceRespawn"이라 적었다. 금고실 재작업(11-25) 조사 문서와 대연회장 R1025는 이미 알아채고 낙하 상자로 갔다.
- **이렇게 한다:** 이제 모든 폰이 규칙을 들고(`SteamPawnRushLink.Spawn` · `PlaytestSpawner`), 서 있던 바닥이 구간이 등록한 상자(`FallDistanceRespawn.Cover(구간, 상자)`) 안일 때만 잰다 — 지금은 왕실 시계탑(`RoyalClockTowerSection.FallRuleArea`)과 왕실 예배당(`RoyalChapelSection.FallRuleArea`, R1186 12-22 — 홀 전체). 새 구간이 8 m 규칙을 믿으면 그 구간 루트의 `OnEnable` · `OnDisable`에서 `Cover` · `Uncover`를 부르고, 아니면 낙하 상자(`KillVolume`, 위에서 떨어진 것만 `CatchOnlyFallsFromAbove`)를 둔다. "캐릭터 컴포넌트가 한다"는 주석은 그 컴포넌트가 실제로 붙는 곳(프리팹 · `AddComponent`)을 찾아 확인한다.

## 163. 겹친 면 떼기 표(`zfix.txt`)만 커밋되고 굽는 도구는 GitHub Desktop stash로 갔다 — 모델이 바뀌자 표가 어긋났는데 다시 구울 스위치가 없었다 (R1072 · R1080, 12-18)

- **증상:** 12-18 Steam 플레이 로그 · 편집기 로그에 `[깃발 연무뜰 입히기] 겹친 면 앞으로: … 맞는 메시 없음 18개`, `[나이트 마구간 입히기] … 맞는 메시 없음 1개`(그 메시는 안 밀려 z-fighting 줄무늬가 돌아올 수 있음). `Tools/Run-KnightStables.ps1` · `Run-FlagDrillYard.ps1`에 표를 다시 굽는 스위치가 없었다.
- **까닭:** 새 맵 다섯의 표 `Assets/Resources/<맵>/zfix.txt`(12-16)는 메시를 `이름|정점|인덱스`로, 연무뜰 회색 상자 · 따로 민 모델은 Content 형제 번호 경로로 찾는다. 표를 굽는 편집기 도구(`KnightStablesZFight` · `FlagDrillYardZFight` · `FlagDrillYardPlayShots` · 회랑 · 시계탑 · 주방 것)와 `Run-*.ps1` 스위치는 "게임 파일만" 커밋에서 빠진 채 12-17 seoungtest → main 전환 때 GitHub Desktop stash(`stash@{0}`)에 들어갔다. 그 뒤 12-16 고침이 대장간 문 모델을 빼고(마구간 — FBX는 그대로라 '다시 내보냄'으로 보이지 않음), 12-17에 깃대 발 · 깃대를 다시 내보내고 Content 앞쪽에 자식이 늘어(연무뜰) 키가 바뀌었다. 다시 구울 때 두 가지가 더 나왔다: 밀기 **뒤에** 메시를 바꾸는 코드(마방 지푸라기 입자 `KnightStablesStraw`의 '짚 가닥 뺀' 사본)는 검사에 '못 미는 런타임 메시'로 보여 표에서 빠지고, GPU가 채우는 메시(지푸라기 · 물길 물 · 물보라, 위치가 반정밀 4개 — PITFALLS 159의 카메라 벽)는 쓰레기 정점이라 검사가 끝없이 돌았다.
- **이렇게 한다:** 표를 굽는 도구는 표와 함께 둔다(지금 마구간 · 연무뜰 도구는 작업 폴더에만, 커밋 안 함 — 커밋할 때 같이). 모델을 다시 내보내거나 빼거나 Content 앞쪽에 자식을 더한 뒤, 또는 Play 로그에 '맞는 메시 없음'이 보이면 사본에서 다시 굽는다: `./Tools/Run-KnightStables.ps1 -Dressed -ZFix`, `./Tools/Run-FlagDrillYard.ps1 -Shots -ZFix -Pick zf_none`(표를 이 폴더로 복사), 확인은 `-Dressed -ZFight` · `-Shots -ZFight -Pick zf_none`의 `겹친 면 앞으로` 줄. 굽기 때는 밀기 뒤에 메시를 바꾸는 장치를 끄고(마구간 `-ksZFix`가 `KnightStablesStraw.On`을 끔), 검사는 위치가 float 3개가 아닌 메시를 건너뛴다(`CameraShells`와 같은 기준). **다시 구운 뒤엔 꼭 밀기 켠 확인의 남은 겹침을 전과 견준다** — 12-18 마구간 다시 굽기는 원형 바닥 모래(`Z2_R14_ring_floor_sand`)를 패드 밑으로 3 mm 밀어 그린 대로 1 mm · 120 m²가 남았다(옛 표로 같은 장면을 재면 없음). 그래서 모래와 도랑 옆면 둘(`Z2_R05_ditch_side_N` · `_S`)은 12-16 밀기를 이어 붙였다(표 둘째 줄). 원인은 못 찾음(그 자리 이웃에 LOD1은 없고, 밀 수 없는 회색 상자 `KS yard south` · `north`가 모래와 1.8 mm) — 마구간을 다시 구우면 같은 일이 나니 세 블록을 다시 이어 붙이거나 검사의 층 정하기(`KnightStablesZFight.Layers`)를 고친다. 회랑 · 시계탑 · 주방 도구는 아직 stash에만 있다.

## 164. 하늘빛 모드에서 `RenderSettings.ambientProbe`를 읽어 그대로 되써도 같은 빛이 아니다 — 읽을 때 세기가 곱해져 나온다 (R1126, 12-20)

- **증상:** 국왕 집무실(장소 빛이 있는 맵)을 다녀오면 초상화 회랑 등 다른 맵이 어두워졌다. 주변광 위쪽 0.13 → 0.078 → 0.047 …, 다녀올 때마다 0.6배.
- **까닭:** `ambientMode`가 Skybox일 때 `ambientProbe`의 getter는 저장된 프로브에 `ambientIntensity`를 선형 배율로 곱해 돌려준다(0.8 → ×0.6). setter는 받은 값을 그대로 저장한다. 그래서 '읽어 두었다가 되돌리기'가 매번 40 %를 잃었다. `ZoneLightMixer.Restore`가 마지막 장소에서 나올 때마다 이렇게 했다.
- **이렇게 한다:** 읽어 둔 프로브를 되돌릴 때는 `ZoneLight.PutBackAmbient(probe)` — 써 보고 다시 읽어 밝기가 다르면 그만큼 나눠 다시 쓴다. 새 코드에서 `RenderSettings.ambientProbe = 읽어둔값`을 쓰지 않는다. 확인: `Tools/Run-CabinetLightLeak.ps1`(회랑 → 집무실 → 회랑 숫자가 같아야 함).

## 165. 기울어 선 모델 뒤에 판정은 곧게 섰다 · 얇은 것과 지나가는 장치가 카메라 벽이었다 — 줌이 요동쳤다 (R1127, 12-20 ~ 22, ①~⑥ main · 사용자는 ④까지 봄)

- **증상:** 초상화 회랑 하인 계단의 사다리에서 폰이 사다리 모델 속으로 들어가 뒤의 벽을 탔고, 카메라가 초근접으로 왔다 갔다 했다(사용자 "사다리에 콜라이더가 없어 뒤에 벽을 타게 되는데"). 얇은 기둥 · 나르는 액자 같은 "굳이 카메라가 가까워지지 않아도 되는" 것에도 카메라가 "급격히 가까워졌다 멀어졌다" 했다.
- **까닭:** ① 모델 `pg_ladder`는 발을 0.6 m 내밀고 기대 서 있는데 오르는 판(`PG stair ladder`)은 곧게 서 있었다 — 발치에서 둘 사이가 0.6 m 벌어져 폰이 모델 안에서 올랐고, 모델의 카메라 껍데기(가로대)가 폰과 카메라 사이에 끼었다. ② `OrbitCamera`의 쓸기는 닿은 것을 굵기와 상관없이 벽으로 봤다. ③ 나르는 액자의 일꾼 판정은 통로 폭을 채우는 상자인데 `CameraSeeThrough`가 없었다.
- **이렇게 한다:** 판정은 모델이 서 있는 대로 세운다(모델을 기울이면 오르는 면도 — 기운 면은 봇의 `WayMap.WallUp`도 따라 올라가는지 본다). 길을 가로질러 지나가는 장치의 판정과 그 뿌리에 `CameraSeeThrough`를 붙인다. 얇고 홀로 선 것은 카메라가 지나친다(`CameraThin` — 0.2 m 이하는 늘 얇은 것, 0.45 m 이상은 늘 벽; 그 사이 굵기의 홀로 선 기둥은 피한다). 카메라가 넘어가면 안 되는 자리를 얇은 살만으로 막지 않는다. 규칙 전체는 [CAMERA_FOLLOW](../Player/CAMERA_FOLLOW.md), 계산 시험은 `python3 Tools/PawnRush/camera_thin_check.py`.
- **③ (같은 날, 영상):** 그래도 "불필요한 급격한 줌인 줌아웃" — 쓸기는 처음 만난 벽(궤짝 끝 · 모서리) 앞에서 멈추므로, 폰이 그 옆 · 위로 잘 보이는데도 카메라가 벽과 폰 사이로 들어왔다. 벽에서 멈추는 것만으로는 부족하다: 폰이 어느 정도 보이면 그 너머에 서야 한다(`CameraSight` — 눈이 트이고 · 무엇의 속이 아니고 · 아래에 세상이 있고 · 폰 여섯 점 중 둘). 들어오는 것은 눈이 위험할 때만 곧바로, 보기 때문이면 0.3초 기다린다.
- **④ (12-21, "카메라 컷오프가 필요할 것 같아 … 좁은 공간을 이동하는 부분이 많아"):** 좁은 곳에서 가린 것을 피하려고 카메라를 당기는 것 자체가 줌 요동이다. 가려진 폰은 **동그란 창**으로 보여 준다(`CameraCutaway` — 근평면을 폰 앞 0.5 m에 둔 두 번째 카메라의 그림을 원 안, 가린 화소에만). 맵 쪽에서 지킬 것: ① **바닥 판정 · 모델이 폰 발보다 0.15 m 넘게 솟은 턱**은 창이 뚫으므로 낮은 턱은 0.15 m 안에 두거나 뚫려도 괜찮게 만든다. ② 창은 폰 앞 0.5 m 안의 것은 뚫지 못한다 — 폰에 바짝 붙어 시야를 가리는 큰 판은 여전히 카메라를 당긴다. ③ 창 카메라는 오클루전 컬링을 끈다(카메라 자리에서 안 보이는 것을 그려야 하므로) — 맵이 오클루전 컬링에 기대 무거운 곳이면 창이 열린 동안 프레임을 본다. ④ 맵 셰이더에 손대지 않아도 된다(디더 · 투명 처리 없음).
- **⑤ (12-21, ④를 해 본 뒤 국왕 집무실 스크린샷 일곱 장 — "되는 곳이 있고 안되는 곳이 있어 … 컷오프가 되는 기준을 명확히 해야 해"):** 서가 · 탑 기둥 · 난간 · 승강 칸 옆판에 가려진 곳은 창이 안 열렸고, 롤러 앞에서는 원 아래쪽에 검은 띠(바닥 밑)가 보였고, 코너 벽은 얇게 걸칠 땐 창이 열렸다가 더 가려지면 카메라가 다가왔다. 까닭: ① 카메라가 통과하는 장치(`CameraSeeThrough`)는 가림 판정에서 아예 건너뛰었다 — 국왕 집무실의 서가 · 탑 · 승강 칸은 다 통과 장치다. ② 근평면 자르기는 폰 0.5 m 안의 것을 못 자르고, 거꾸로 폰 앞 바닥(0.5 m 밖)은 잘랐다. ③ 창을 열지 다가올지를 **얼마나** 가렸나(물체 셋 · 두께 3 m)로 정해 같은 벽이 두께에 따라 갈렸다. **이렇게 한다:** **무엇이** 가렸나로 정한다(`CameraSight.Hit`) — 딛고 선 바닥(선이 발 + 0.15 m 아래로 들어감)과 벽(판정 상자의 긴 두 변이 다 3 m 이상, `WallSide`)은 창으로 안 뚫고 폰 가운데가 가려지면 다가온다. 그 밖(장애물, 통과 장치 포함)은 창 카메라가 그리는 동안만 그 모델을 '그림자만'으로 바꿔 빼고, 카메라는 다가오지 않는다. 맵 쪽에서 지킬 것: ① **벽은 한 덩어리 판정으로** — 3 m 안쪽 조각으로 쌓으면 조각마다 장애물이 되어 뚫린다(국왕 집무실 둥근 벽은 10°마다 4.65 m 조각이라 벽). ② 기둥 줄 · 궤짝 줄을 3 m × 3 m 넘는 한 판정으로 묶으면 벽이 되어 안 뚫린다. ③ 판정이 안 그려지면 그림을 판정 자리에(자식으로 두면 가장 확실) — 구간마다 만드는 모델 목록(`SectionCameraVisuals`, 시작 2초 · 12초)에서 판정이 지나는 세 점에 선 모델을 찾는다. 효과 · 불 · 물 · 유리 · 빛 이름, 반투명, 12초 뒤에 생긴 모델은 안 빠진다. ④ 카메라마다 렌더러를 숨겼다 되돌리는 코드가 둘이면 순서가 꼬일 수 있다 — 마구간 말 숨기기(`KnightStablesHorseHide`)는 창 카메라(`CameraCutaway.IsWindow`)를 건너뛴다. 규칙 표는 [CAMERA_FOLLOW 4-4절](../Player/CAMERA_FOLLOW.md).
- **⑥ (12-22, "이전에 카메라 컷오프로 원형 창을 내는 방식으로 구현했었는데, 이거 대신 실루엣만 보이게 하는 식으로 수정해줘"):** 창을 지우고, 가린 것은 그대로 그린 채 따라가는 폰만 가려진 화소에 반투명 단색으로 덧그린다(`CameraSilhouette` — 폰 모델을 그 카메라에만 두 번 더: 스텐실로 '폰이 보이는 화소'를 표시하고, 깊이 시험 `Greater`로 가려진 화소만 채움). ⑤의 모델 찾기 · 구간 모델 목록은 필요 없어져 지웠다. 맵 쪽에서 지킬 것: ① 실루엣은 **그려진 것**으로 정해지고 카메라가 머물지 다가올지는 **판정 크기**로 정해진다 — 판정 없는 큰 벽 모델 뒤에서는 카메라가 머문 채 실루엣만 보이고, 안 그려지는 벽 크기 판정(보이지 않는 경계벽) 앞에서는 카메라가 그 앞에 선다(⑤는 그 너머에 섰다). 그림은 판정 자리에. ② 폰에 바짝 붙은 것은 가린 것으로 안 친다: 눈과 폰 사이에 코스 판정이 하나라도 걸려 있으면 0.05 m(발밑은 0.25 m), 하나도 없으면 0.25 m 안쪽. 그래서 폰이 드나드는 자리의 큰 그림(커튼 · 사람 · 덤불)에 판정이 없으면 폰이 거기 바짝 붙었을 때 실루엣이 그만큼 빈다. 스킬이 폰에 감는 불투명한 그림(밧줄 · 사슬)은 `SkillInkKit`의 뿌리 아래에 둔다 — 그 아래 있어야 실루엣이 그 위를 칠하지 않는다(다른 뿌리를 쓰면 `CameraSilhouette.SkillsUnder`로 알린다). ③ 폰 메시는 읽기 가능(Read/Write)이어야 매 프레임 자세로 구울 수 있다 — 새 기물 모델을 넣을 때 끄지 말 것(끄면 경고 한 번 · 그 모델만 실루엣 없음). ④ 스텐실 낮은 비트 8 · 4를 실루엣이 쓴다 — 맵 셰이더 · 렌더러 기능이 이 비트를 쓰면 실루엣이 깨진다. 규칙 표는 [CAMERA_FOLLOW 4-3 · 4-4절](../Player/CAMERA_FOLLOW.md).

## 166. 구운 스킨 메시에는 렌더러 배율이 빠져 있다 — 자리 · 방향만으로 그리면 기물이 1/100 크기가 된다 (R1127 ⑥, 12-22)

- **증상:** 카메라 컷오프를 실루엣으로 바꿔 main에 합친 뒤 사용자 "아예 컷오프 기능이 사라졌는데? 메인 브런치 다시 확인해줘". 코드 · 셰이더는 main에 있었고 콘솔도 조용했는데, 실루엣이 폰의 1/100(약 1 cm)로 그려지고 있었다.
- **까닭:** 기물 모델은 센티미터 리그라 스킨 렌더러의 배율이 100이다. `SkinnedMeshRenderer.BakeMesh(mesh, true)`는 정점을 **렌더러 자신의 공간**(배율을 나눈 값)으로 내놓는데, `CameraSilhouette`가 그것을 `TRS(자리, 방향, 1)`로 그렸다. `true`를 '배율을 넣어 준다'로 거꾸로 읽었다.
- **이렇게 한다:** `BakeMesh(mesh, true)`로 구웠으면 렌더러의 `transform.localToWorldMatrix`로(오브젝트로 세우면 `localScale = lossyScale`) 그린다. 배율 1로 세울 것이면 `BakeMesh(mesh, false)`로 굽는다. 11-24에도 같은 일이 있었다(`PawnRushSkillFx.BakeSkin`의 주석 — 구운 룩이 1/100).
- **또 있었다(12-31, R1229):** 소드 파이트의 잔상 `RealGhost`(고침)와 퀸의 `VfxPhantom`(**2027-01-01에 고침, R1030 이어서:** 구운 정점에 `lossyScale`을 곱함. 이미 세워 둔 자세는 `Take(mesh, at, …)`로 넘김). `VfxPhantom`은 `localScale`만 키우면 사라지기 직전에 몸 전체가 하얗게 번쩍인다: 타들어 가는 무늬를 오브젝트 공간에서 1 m당 칸 수로 세기 때문이다. 정점에 배율을 곱하면(`PawnRushSkillFx.BakeSkin`처럼) 조각조각 탄다. 잔상의 크기는 구운 메시의 가장 긴 길이를 몸과 견주어 잰다.
- **순간이동한 바로 그 순간에 구우면 그림은 아직 옛 자리에 있다(R1229, 12-31, 암전):** 몸(물리)은 옮겨졌어도 스킨의 뼈는 그 프레임 뒤에 따라온다. "옮긴 만큼 되돌려" 놓으면 두 배로 밀린 자리에 그려진다. 구운 메시의 가운데가 어디 있는지 보고 옮길지 정한다(`SwordFightSkillFx.DarkLeft`).
- **더 큰 배움:** 그리기 코드는 컴파일과 계산 시험이 다 통과해도 화면에 아무것도 없을 수 있다. main에 올리기 전에 Unity에서 그려진 그림을 본다. 실루엣은 `Tools/Run-CameraSilhouette.ps1`이 폰의 가려진 화소와 실루엣 화소를 견준다. `Graphics.DrawMesh`로 그린 것은 그 프레임에 한 번 그려지면 사라진다: `EditorApplication.update`에서 찍으면 이미 없으니 플레이어 루프의 `PostLateUpdate.FinishFrameRendering` **앞**에서 찍고(뒤인 `ClearImmediateRenderers` 앞에서도 이미 없었다), 렌더 요청 한 번이 그 프레임 것을 다 쓰므로 두 장째부터는 다시 그려 달라고 해야 한다(12-22 PC에서 확인). 실루엣은 그래서 `LateUpdate`가 아니라 그 카메라가 그려지기 시작할 때(`RenderPipelineManager.beginCameraRendering`)마다 부탁한다. 스텐실로 뺄 곳을 표시하고 나머지를 칠할 때는 두 그리기의 깊이 당김을 똑같이 둔다 — 다르면 앞뒤로 겹친 부분이 따로 시험을 통과해 칠해진다(실루엣이 폰에 감긴 밧줄 위에 반대쪽 팔을 칠하던 것).

## 167. 방장 PC에만 서는 단단한 것을 짧은 순간 신호로만 알렸다 — 안 보이는 벽 (R1134, 12-22, 코드 · 모의로 찾음)

- **증상:** 룩의 성벽이 끊겼다 돌아온 사람 · 막 들어온 사람 화면에는 없는데 몸은 막힌다(한 번에 최대 약 3 ~ 4초).
- **까닭:** 성벽 · 가두기 탑 · 납작이 발판의 콜라이더는 물리를 맡은 방장 PC에만 있다. 다른 PC에는 "섰다"는 순간 신호 하나로만 가고, 그 신호는 1.5초 뒤 버려졌다. 받는 쪽도 1초 넘게 늦은 신호를 안 그렸다.
- **이렇게 한다:** 서 있는 것의 신호는 서 있을 수 있는 동안 보관하고(`SkillFxEvent.KeepMs`), 받는 쪽은 지난 시간만큼 앞당겨 그린다(`e.late`, 1초 넘으면 `e.Old` — 소리 · 흔들림 없이 모습만). 부서지면 그것도 알린다(`TellWallBroken`). 새 스킬이 방장에만 콜라이더를 세우면 이 셋을 함께 넣는다.

## 168. 상태는 도착하자마자, 순간 신호는 재생 여유만큼 늦게 — 둘을 섞어 그림을 멈추면 어긋난다 (R1134, 12-22)

- **증상:** 성벽을 짓던 룩이 「핀!」에 얼면 다른 PC의 벽 그림이 진짜보다 최대 약 20 m 길게 자랐다. 처음 고침(얼면 그 자리에서 멈춤)은 거꾸로 1 ~ 4 m 짧게 멈췄다 — 안 보이는데 막음.
- **까닭:** 참가자는 스킬 상태(`ActiveSkill` · `PlanPoint` · `CurrentCc`)를 받자마자 쓰고, 순간 신호로 시작한 그림은 재생 여유(37 ~ 160 ms)만큼 늦은 시계(`Clock`)로 자란다. 벽은 초속 26 m까지 자라 그 차이가 몇 미터다.
- **이렇게 한다:** 그림을 멈추거나 맞출 때는 상태의 '언제'가 아니라 '어디까지'를 쓴다 — 방장이 머리 자리를 `planPoint`에 적고, 그림은 거기까지 자란 뒤 선다(`JyWallLegFx`).

## 169. 한 바이트에 0.1초 단위로 담은 쿨타임은 25.5초에서 잘린다 (R1134, 12-22)

- **증상:** 30초 쿨타임 스킬의 숫자가 참가자 화면에서만 26에 약 4.5초 멈춰 있다가 다시 줄어든다.
- **까닭:** 스킬 상태의 남은 쿨타임이 1바이트(0.1초 단위)라 25.5초가 한계인데, 새 스킬 구성의 쿨타임은 30초다.
- **이렇게 한다:** 값이 꽉 차 있으면 받는 쪽이 전체 쿨타임에서 스스로 센다(`PawnRushSkillTiming.Seen`). 전선에 숫자를 담을 때는 그 숫자의 가장 큰 값이 들어가는지 먼저 본다.

## 170. 출발 막대(`StartBar`)는 시험 장면에만 있다 — 온라인 경기에는 코스 비행 · 3 · 2 · 1 · "출발!"이 없다 (R1134, 12-22)

- **증상:** R1051의 7초 코스 비행과 카운트다운, R1052의 '기록 시간은 막대가 내려간 때부터'가 온라인 경기에서 안 켜진다. 문서와 확인표는 켜지는 것으로 적혀 있었다.
- **까닭:** 둘 다 `StartBar.Current`가 있어야 돈다. 막대는 `Course01v4Builder`가 지은 시험 장면(`PawnRush_Course01`)에만 있고, 온라인 경기 장면(`Assets/Scenes/PawnRush_Round.unity`)에는 없다. 입장 화면의 3 · 2 · 1은 R1051이 껐다.
- **이렇게 한다:** 경기 흐름을 바꾸면 `PawnRush_Round`에서 도는지 본다. 기록 시간은 R1138이 공통 출발 시각부터 재게 고쳤다(`CrownFinish.StartAtClock`). 비행과 3 · 2 · 1을 넣을지는 사용자 결정([버그 목록](../Project/BUGS_FOUND_R1134.md) D1).

## 171. 같은 방에서 이어 하는 둘째 판에는 앞 판의 것이 남는다 (R1134, 12-22)

- **증상:** 다시 열린 방(R1048)에서 방장만 먼저 돌아오면 방이 막히거나 새 판이 '이미 끝남'으로 보인다. 드물게 둘째 판에서 말이나 화면이 안 움직인다.
- **까닭:** 방 번호가 같아 앞 판의 결과 표시(`resultSeen`)와 늦게 도착한 앞 판의 패킷이 새 판의 것으로 받아들여진다. 앞 판 입력의 번호가 더 커서 새 입력이 '옛것'으로 버려졌다.
- **이렇게 한다:** 판이 시작된 때(`SteamSession.StartedHere`) 전에 받은 메시지는 버리고, 번호가 크게 되돌아가면 새로 시작한 것으로 본다(`InputRestart`). 판마다 지울 것은 `LeaveMatchInternal`에 모은다.

## 172. 말과 따로 만든 단단한 물체는 말이 사라져도 남는다 (R1134, 12-22)

- **증상:** 납작해진 말 · 탑에 갇힌 말이 게임에서 나간 자리에 안 보이는 발판이나 탑이 남는다. 방장이 바뀌면 옛 방장 화면에 남는다.
- **까닭:** `flatTop` · `trapTower` · 성벽은 말의 자식이 아니라 따로 만든 물체라 말을 `Destroy`해도 같이 없어지지 않는다.
- **이렇게 한다:** 말이 없어질 때 `RagdollPawn.DropSkillSolids()`, 물리 담당이 아니게 될 때 `DropTrapTower()` · `DropLaid()`. 새로 만드는 것도 이 셋에 넣는다.

## 173. 패킷 배열(`PacketPool`)은 같은 길이의 다음 패킷이 덮어쓴다 — 들고 있으려면 베낀다 (R1134, 12-22)

- **증상:** (시험에서 잡음) 나중에 한 번 더 보내려고 들고 있던 스냅샷이 그 사이 만든 다른 패킷의 바이트로 바뀐다.
- **까닭:** R297부터 같은 길이의 배열을 다시 쓴다. 보내는 순간까지만 그 패킷이다.
- **이렇게 한다:** 다음 차례까지 들고 있을 바이트는 제 배열에 베낀다(`SteamPawnRushLink.copied`).

## 174. 방장만 계산해 가진 값은 방장이 바뀌면 없다 (R1134, 12-22)

- **증상:** 독수리(R1131)가 사람을 나르는 중 방장이 바뀌면 새 방장 PC에서 물리 걸음마다 예외가 나고 그 구간의 독수리가 모두 멈춘다.
- **까닭:** 비행 경로(`run`)를 방장만 계산해 들고 있었고, 새 방장은 상태(무엇을 하는 중)만 받아 경로 없이 이어 하려 했다.
- **이렇게 한다:** 방장만 가진 값마다 "이어받는 PC는 이것을 어디서 얻나"를 적는다. 다시 계산할 수 있으면 이어받을 때 계산한다(`CourseEagleFlights.TakeOver`).

## 175. 골든 바이트 시험의 값이 반올림 경계에 있으면 Windows와 리눅스가 다르게 나온다 (R1134, 12-22)

- **증상:** 리눅스 시험은 통과하는데 `Tools/Test-NetworkCore.ps1`(Windows)과 Unity에서만 코스 상태 골든 바이트 하나가 다르다.
- **까닭:** 시험에 넣은 진행률 0.3f · 0.6f를 255로 곱하면 정확히 반(76.5 · 153)에 걸려, 부동소수점 계산 정밀도에 따라 올림과 내림이 갈린다. 게임에서는 진행률 1/255 차이라 영향이 없다.
- **이렇게 한다:** 골든 시험의 값은 반올림 경계에서 떨어뜨려 고른다(0.31f).

## 176. 장면을 새로 열 때 보내는 번호를 1로 되돌리면, 같은 방 번호로 이어 할 때 상대가 전부 '옛것'으로 버린다 (R1134, 12-22, 모의로 다시 일으킴)

- **증상:** 방 생성 방에서 한 판 뒤 결과 화면을 물리 담당보다 몇 초 더 보고 '방으로'를 누른 사람이 약 3초 뒤 방에서 쫓겨난다. 둘 다 거의 같이 누르면 괜찮아서 드물게만 보였다.
- **까닭:** 대기실 줄기(`SteamMotion`, 채널 31)는 장면이 새로 열릴 때 보내는 번호를 0으로 되돌렸다. 방 번호가 같으므로 물리 담당은 앞 장면에서 본 큰 번호를 기억하고 있어, 새 입력을 모두 옛것으로 버리고 3초 뒤 '끊긴 사람'의 자리를 뺐다.
- **이렇게 한다:** 보내는 번호는 게임이 켜져 있는 동안 되돌리지 않는다. 받는 쪽이 기억을 지우는 때(새 방 · 새 물리 담당)와 보내는 쪽이 번호를 되돌리는 때가 늘 같다고 믿지 않는다.
- **같은 자리에서 하나 더:** 로비는 한 번에(동기로) 불러와 그동안 아무것도 못 보낸다. '몇 초 조용하면 나간 사람'이라는 규칙은 장면을 불러오는 PC를 먼저 빼고 세야 한다 — 결과를 보는 중이거나 막 돌아온 사람은 12초까지 봐준다(`ReturnGrace`).

## 177. 새 스킬이 지연 보정에서 빠졌다 — 방장 PC에서는 안 보이는 빗나감 (R1137, 2026-12-23, 코드 · 모의로 찾음)

- **증상:** 방장이 아닌 사람의 핀! · 대각선 공격 · 뒷발차기가 자기 화면에서는 맞는데 빗나간다. 방장 · 혼자 하는 시험 · 봇에서는 아무 일도 없다.
- **까닭:** 온라인 판정을 되돌려 보는 것(R819)은 그때 있던 스킬 안에 하나씩 넣은 것이라, 그 뒤에 만든 스킬에는 저절로 붙지 않았다. 게다가 옛 방식은 상대만 되돌리는데, 자기 몸에서 재는 스킬(칸 · 등 · 가슴에서 나가는 빛줄)은 시전자도 같은 시각으로 되돌려야 한다 — 참가자 화면은 자기 기물도 늦게 그린다. 어긋나는 거리를 코드 기본값 9.6 m/s로 셈해 문서에 적어 둔 것도 틀렸다(실제 값은 `RagdollTuning.asset`의 2.5 · 3.6 m/s).
- **이렇게 한다:** 키나 조준으로 상대를 고르는 새 스킬은 지금 자리(`LookNow4`)와 그림(`SeenSelf4` · `LookAt4`)에서 한 번씩 고르고, 다르면 `NearerAim4`(또는 `OffLine4`)로 견준 뒤 `StillThere4`로 확인한다(`RagdollPawn.SkillLag.cs`). 시야를 머리로 보는 스킬(설교)은 가슴으로 보는 `StillThere4` 대신 `AimedFoe4`처럼 `Stayed4` + 거리 + 그 스킬의 시야로 확인한다. 예고 뒤 저절로 터지는 것 · 바닥 자리 · 몸이 닿아야 하는 것은 거치지 않는다. 규칙 표는 [SKILLS_ONLINE §20](../Network/SKILLS_ONLINE.md). 시험은 반드시 **방장이 아닌 PC**로 한다.
- **고치다가 밟은 것(반박 검토가 잡음):** ① 그림에서 고른 적이 사라졌을 때 그림의 **둘째**로 넘어가면 엉뚱한 적(등 뒤의 적까지)이 맞는다 — 첫째만 보고, 아니면 옛 규칙으로. ② 그림에만 있던 적을 확인할 때 스킬이 원래 보는 시야(설교는 머리)와 다른 시야(가슴)를 쓰면, **아무도 안 움직여도** 낮은 턱 너머의 겨눈 적을 버린다. ③ 빛줄은 하나인데 그림 속 적을 모두 멈추면 **그려진 빛줄 밖**의 적이 멈춘다. 그래서 시험에는 늘 "아무도 안 움직이면 옛 코드와 결과가 같다", "옛 코드가 맞히던 적을 잃지 않는다", "맞은 사람은 그려진 효과 위에 있다"를 넣고, 기물의 높이는 프리팹의 실제 값을 쓴다(처음 시험대는 가슴 0.56 · 머리 0.88 m로 잘못 두어 ②를 못 봤다). ④ 빛줄을 돌릴지를 멈추는 **수**로만 견주면, 조준점에 가만히 선 적을 버리고 뒤의 둘에게 꺾는다 — 겨눈 그대로 멈출 사람을 이름까지 다 지킬 때만 돌린다. ⑤ 그림의 1등만 믿으면 막 돌아섰을 때 카메라 등 뒤로 튀어 나가고(몸은 카메라보다 늦게 돈다), 정면에서 막 사거리 안에 들어온 적 대신 옆 사람을 고르고, 움직이는 바닥에서는 가만히 서 있어도 딴 적을 고른다 — 지금의 1등과 그림의 1등을 그 화면의 조준으로 견준다. ⑥ ⑤는 시험이 늘 "그림의 1등을 겨눈 장면"만 만들어서 못 봤다. 몸과 카메라가 어긋난 장면, 아무 적이나 겨눈 장면, 바닥이 움직이는 장면도 넣는다.

## 178. 화면이 바뀌는 버튼을 두 번 누르면 다음 화면의 버튼까지 눌린다 (R1135, 2026-12-23, 코드 검토로 찾음)

- **증상:** 모드 선택의 "선택 완료"를 두 번 누르면 로비로 오면서 매칭까지 시작된다. 꾸미기의 "구매하기"를 두 번 누르면 묻는 단계를 건너뛰고 사진다. 마우스를 떼기도 전에 새 화면이 같은 자리에 버튼을 놓기 때문이다.
- **이렇게 한다:** 화면을 바꾸는 곳은 끝에서 `Turned()`를 부른다(`NetworkHudView.cs`). 그 뒤 0.45초 안에 **같은 자리(12칸 안)** 를 누르는 것만 버린다. 다른 자리는 바로 받으므로 느려진 느낌이 없다. Enter는 0.35초 쉰다. 새 화면을 만들면 여는 곳과 닫는 곳에 모두 넣는다.
- **같이 볼 것:** 꾸미기의 카드 고르기처럼 **두 번째 누르기에 뜻이 있는 곳**(더블 클릭하면 크게 보기)에서는 부르지 않는다. 점검은 `Tools/Run-LobbyTabsCapture.ps1 -Only "1_,21"`이 진짜 마우스 신호로 한다.

## 179. 창 없는 Unity로 시작 화면부터 끝까지 돌려 볼 때 (R1135, 2026-12-23)

- **Steam을 막는 법:** 사용자 계정이 켜져 있으면 진짜 방이 만들어진다. 환경 변수 `SteamAppId=0` · `SteamGameId=0`으로 Unity를 켜고, 그 사본의 `steam_appid.txt`를 잠시 `0`으로 바꾼다. `SteamAPI.InitEx`가 `No appID found`를 돌려주는지 먼저 본다. 끝나면 `480`으로 되돌린다.
- **Steam이 없으면** 로비의 연습장 버튼은 꺼져 있고, 연습장에 들어가도 곧 로비로 돌아온다(방이 끝난 것으로 본다). 연습장만 보려면 `PracticeYard` 씬을 바로 연다.
- **키가 안 먹는다:** `-batchmode`에서는 `Application.isFocused`가 false라 연습장이 키를 모두 무시한다. 키가 부르는 함수(`YardRide.Read(seat, true)`, `CourtAppearance.TryShow`)를 직접 부른다. 로비 화면의 키는 `LegacyKeys.Pretend`로 누를 수 있다.
- **시간을 재는 규칙은 멈춘 장면을 세지 않게 한다.** 다리로 코드를 보내면 컴파일하느라 한 장면이 1초쯤 멈추고, `unscaledTime`으로 잰 0.8초 기다림이 그 한 장면에 끝나 버렸다. 사용자의 느린 PC에서도 같은 일이 생긴다. `Mathf.Min(Time.unscaledDeltaTime, .1f)`을 더해 간다.

## 180. UI Toolkit 글 칸의 커서가 열 때마다 크기가 다르다 (R1135, 2026-12-23, 사본 Unity에서 확인)

- **증상:** 글자가 큰 칸(이름 화면 30)에서 커서가 어떤 때는 토막, 어떤 때는 긴 막대로 나온다. 글자를 하나 쓰면 바로잡힌다. 실행 화면에서는 깜박이지도 않는다.
- **까닭:** 커서를 처음 그릴 때 그 칸의 글 정보가 아직 자기 것이 아니라 모든 글이 함께 쓰는 자리에 있어서, 높이를 바로 앞에 놓인 다른 글에서 읽는다.
- **이렇게 한다:** 칸을 만들고 `FieldCaret.Attach(칸, 색)`을 부르고, 스타일에서 `--unity-cursor-color`를 투명으로 둔다. 새 칸으로 바꿔 끼우는 곳(`FreshTextField`)에서는 새 칸마다 부른다.

## 181. 구운 그림에서 한 칸보다 가는 면은 까만 줄이 된다 (R1136, 2026-12-23, 그림과 숫자로 확인)

- **증상:** 로비 왕국 홀의 벽 · 계단 · 난간의 돌 사이가 모두 새까만 줄이고, 카메라가 움직이면 지글거렸다. 화면의 1.06 %가 새까맸다.
- **까닭:** 조각마다 펴서 구운 그림(`Hall_Shell.png` 등)은 빈 곳이 검정이다(벽 71 %, 난간 45 %). 폭이 그림의 한 칸보다 가는 면은 칸의 가운데를 덮지 못해 아무것도 칠해지지 않고, 넓은 면도 가장자리와 작은 크기(밉맵)에서 옆의 검정을 섞어 읽는다. 돌을 얇은 판 2,000장으로 만들어 이런 가장자리가 수만 개였다.
- **이렇게 한다:** 되풀이되는 무늬(돌 · 줄눈 · 나뭇결)는 미터 단위로 이어 붙는 그림과 노멀로 만들고, 굽는 것은 빛만 한다. 빛 그림은 면이 실제로 읽는 칸마다 값을 재고, 한 칸보다 가는 조각은 꼭짓점 색으로 옮긴다. 화면에서 한 점보다 가는 띠(둥글린 모서리)는 빛을 이웃 면에 맞춘다. 방법은 `ArtSource/Lobby/KingdomInterior/HallV2/README.md`.

## 182. 실시간 반사 프로브는 이 프로젝트에서 그려지지 않는다 (R1136, 2026-12-23)

- **증상:** R580이 바닥 광택으로 넣은 실시간 반사 프로브가 그림에 아무 차이도 만들지 않았다. 오류도 없다.
- **까닭:** 화질 설정(`ProjectSettings/QualitySettings.asset`)의 Realtime Reflection Probes가 모든 단계에서 꺼져 있어, 코드로 만든 프로브가 조용히 비어 있었다.
- **이렇게 한다:** 비침이 필요하면 카메라로 큐브 그림을 직접 찍는다(`LobbyStage.HallReflection`, 한 프레임에 한 면). 화질 설정을 켜는 것은 모든 장면에 번지므로 하지 않는다.

## 183. 자리에 맞춰 글자를 줄이는 코드가 두 크기 사이를 오간다 (R1135, 2026-12-23, 사본 Unity에서 확인)

- **증상:** 러시아어 4:3에서 모드 이름이 가끔 잘리고, 로그에 "Layout update is struggling to process current layout"이 나온다.
- **까닭:** 잰 너비를 글자 크기의 비로 바꿔 셈했는데, 글자 너비는 크기마다 딱 비례하지 않는다. 작은 크기에서 재면 "들어간다", 큰 크기에서 재면 "안 들어간다"가 되어 배치가 끝나지 않는다.
- **이렇게 한다:** 같은 글 · 같은 자리에서는 줄어들기만 하고, 글이나 자리가 바뀔 때만 처음 크기에서 다시 잰다(`NetworkHudView.Tabs.cs`의 `KeepIn`). 글 칸(TextField)은 글자가 작아져도 밀려 있던 자리에 남으므로, 칸을 넉넉히 넓게 두어 처음부터 밀리지 않게 한다(`NameScreen.FitLetters`).

## 184. '처음 한 번' 준비는 새 방장에게도 돈다 — 이어받은 판을 지운다 (R1138, 2026-12-23)

- **증상:** 방장이 나가면 국왕 체스 홀의 잡은 킹이 0부터, 판자 방의 다리가 한 번에 떨어짐.
- **까닭:** 판정하는 PC에서만 켜지는 `started` 같은 표시가 새 방장에서는 꺼져 있어, 첫 걸음에 '새 판' 준비를 한다. 참가자였던 동안 받은 상태는 그림에만 쓰였다. 전에 방장이던 PC가 다시 맡으면 거꾸로 자기의 옛 판에서 이어 간다.
- **이렇게 한다:** 새로 맡은 첫 걸음 · 첫 상태를 보내기 앞에서 화면에 있던 것으로 판을 되살린다(`MgCheckmate.TakeOver`). 말이 안 되는 값이면 옛 방식(새 판)으로 간다. 다 깬 방은 걸음이 안 돌 수 있으니 보내는 자리에서도 부른다.

## 185. 같은 방에서 이어 하면 방 번호로 만든 씨앗은 매번 같다 (R1138, 2026-12-23)

- **증상:** 방 생성 방에서 이어 하면 '무작위' 코스가 늘 똑같다.
- **까닭:** 방 번호가 같은 채 판만 바뀐다(R1048). 번호로 만든 씨앗 · 번호로 적은 전적 이름 · 번호로 가린 옛 패킷이 모두 같은 함정이다(§171).
- **이렇게 한다:** 판마다 달라야 하는 것에는 `SteamSession.RoomRound`(방을 다시 연 횟수)를 같이 넣는다. 코스처럼 모든 PC가 따로 셈하는 값이면 프로토콜도 올린다. 소드 파이트 기물 뽑기(`SwordPickDraft.Seed`)는 규칙 잠금이라 아직 번호뿐이다.

## 186. 그림이 '끝났다'는 순간 하나만 기다리면 언젠가 남는다 (R1138, 2026-12-23)

- **증상:** 끊긴 룩 힘세지기의 커진 몸이 15초, 든 팔이 계속 남는다. 성벽 모퉁이 탑만 6초 더 서 있다.
- **까닭:** 끊는 길이 여럿인데(방해 · 부활 · 방장 교체 · 나감) 끝 순간은 정상으로 끝날 때만 나갔고, 순간은 잃거나 늦을 수 있다.
- **이렇게 한다:** 순간은 빠르게 끝내는 데 쓰고, 상태(그 스킬을 쓰는 중인가 · 그 벽이 서 있는가)로도 스스로 끝낸다. 안전망의 여유는 상태와 순간이 어긋날 수 있는 시간(최대 0.41초)보다 길게. 얼어 있는 동안은 그림의 나이도 멈춘다.

## 187. 갓 만든 UI Toolkit 화면은 숨겨 두기 전까지 "열려 있음"이다 (R1135 고침, 2026-12-23, 코드로 찾음)

- **증상:** 게임을 켤 때와 연습장에서 돌아올 때마다 로비의 홀이 흐리고 기물이 없다. 다른 메뉴에 갔다 오면 멀쩡해진다.
- **까닭:** 첫 배치 전에는 스타일시트의 `display: none`이 아직 `resolvedStyle`에 없어 `Visible()`이 참이다. `NetworkHudView.Build`가 모드 선택 화면을 숨기기 전에 `SetTab`을 불렀고, `SetStage`가 `ModeSelectOpen`을 참으로 보고 무대를 흐렸다. 점검 도구는 HUD를 만든 뒤 무대를 직접 되돌려 놓아 이것을 가렸다.
- **이렇게 한다:** 화면을 만들면 닫혀 있어야 할 패널을 코드로 먼저 숨기고(`Show(…, false)`), 그 상태를 읽는 코드는 그다음에 부른다. 점검 도구가 게임에는 없는 되돌리기를 해야 그림이 맞는다면 그것이 버그다.

## 188. VideoPlayer의 기본 시계는 소리 시계라, 소리 없는 영상도 끊겨 보인다 (R1139 고침 ①, 2026-12-23, 작은 Unity 프로젝트에서 잼)

- **증상:** 로비 모드 카드의 영상이 툭툭 끊긴다. 파일에는 빠지거나 겹친 장면이 없다.
- **까닭:** `VideoPlayer.timeUpdateMode`의 기본값 `DSPTime`은 소리 버퍼 단위로 띄엄띄엄 나아간다. 초당 30장 영상의 한 장면이 33 ms가 아니라 16 ~ 66 ms씩 섰다(편차 15 ms).
- **이렇게 한다:** 소리와 맞출 일이 없는 영상은 `VideoTimeUpdateMode.UnscaledGameTime`으로 재생한다(같은 영상에서 편차 5 ms). 화면보다 작게 그리는 영상은 밉맵이 있는 그림으로 옮겨 그린다. 카메라가 흐르는 영상은 초당 60장으로 찍는다.

## 189. 글자 크기를 첫 프레임에 한 번만 재서 정하면 글자가 사라진다 (R1148, 2026-12-23, 사본 Unity에서 확인)

- **증상:** 로비의 "상대를 찾았습니다" 카드에 큰 글씨만 없다. 오류도 없다.
- **까닭:** UI Toolkit의 새 라벨은 스타일이 들어오기 전 몇 프레임 동안 `MeasureTextSize`가 제 글꼴의 폭을 주지 않는다. 그 값으로 크기를 한 번 정하고 다시 재지 않으면 틀린 크기가 굳는다.
- **이렇게 한다:** 폭이 제대로 나온 뒤에만 세고(`wide > 1f`), 처음 몇 프레임은 다시 잰다(`FitFrames`, `NetworkHudView.Found.cs`와 `LoadingScreenView.SideCards.cs`). 화면을 바꾸면 그림을 찍어 눈으로 본다.

## 190. 배치 모드의 촬영에서는 화면이 까맣거나 카메라가 안 그려진다 (R1148, 2026-12-23, 사본 Unity에서 확인)

- **까닭:** 배치 모드의 Play에서는 카메라가 스스로 그리지 않고, `RuntimePanels`가 촬영용으로 만든 패널은 불투명한 검정으로 지운 뒤 그려 뒤의 경기장을 덮는다. IMGUI(점수판, 이름표)는 아예 안 그려진다.
- **이렇게 한다:** 장마다 `Camera.main`을 직접 그리고 그 위의 패널은 `clearColor`를 끈다(`EntranceFilm.ClearPanels`). 점수판과 이름표는 사용자 화면에서 본다. 영상을 다른 형식으로 바꾸면 원본과 색을 숫자로 견준다(밝기 범위를 잘못 읽어 색이 진해진 적이 있다).

## 191. 꼭두각시를 풀 때 폰만 옮기면 튕긴다 — 붙잡는 몸체도 같이 옮긴다 (R1149, 2026-12-23)

- **증상:** 방장이 나가 새 PC가 물리를 이어받는 순간, 폰 몇이 최대 초속 175 m로 튕겨 체크포인트로 되돌아간다(12-22 D판에서 열 가운데 둘).
- **까닭:** 래그돌에는 폰을 세워 두는 보이지 않는 몸체(앵커)가 있다. 참가자 화면에서는 폰만 그림대로 움직이고 앵커는 폰이 처음 선 자리에 남는다. 꼭두각시를 풀 때 `Rigidbody.position`만 바꾸면 관절이 기억하는 쪽(Transform)은 아직 옛 자리라, 첫 물리 걸음에 수십 m 떨어진 앵커로 잡아당겨진다.
- **이렇게 한다:** `RagdollPawn.SetNetworkPuppet(false)`에서 앵커의 Transform과 Rigidbody를 **둘 다** 폰 자리로 옮긴다. 몸체를 옮기는 코드는 늘 둘을 함께 바꾼다.

## 192. 공통 시계가 한 번에 뛰면 장치가 그 거리를 한 걸음에 쓸고 간다 (R1149, 2026-12-23)

- **증상:** 방장이 바뀌거나 늦게 들어온 직후, 도는 장치 앞에 서 있던 사람들이 한꺼번에 넘어진다.
- **까닭:** 새 방장이 시계를 맞추느라 0.07 ~ 0.25초를 한 번에 뛰면, 장애물은 '한 걸음에 그만큼 움직였다'고 알아 평소의 3 ~ 17배 속도로 민다. 구간 26곳을 담은 여섯 코스에서(시계로 도는 장치가 없는 '보수 중인 동관'만 빠짐) 0.12초를 뛰게 해 보니 움직이던 장치 382개(겹쳐 셈) 가운데 182개가 그랬다(룩 성벽길의 훈련용 룩은 초속 10 → 154 m). 옛 방장이 말없이 사라졌으면 1 ~ 4초를 뛰어 더 크다. 지금은 0개다.
- **이렇게 한다:** 시계를 한 번에 옮긴 쪽이 `ObstacleClock.Jumped()`를 부른다. `Obstacle`을 잇는 장치는 다음 걸음에 밀지 않고 새 자리에 놓인다(`Obstacle.jumped`, 순간이동과 같은 길).
- **`Obstacle`을 잇지 않고 스스로 시계를 읽어 `MovePosition` · `MoveRotation`하는 장치는 직접 물어야 한다:** 물리 걸음마다 `ObstacleClock.Cut(ref clockJumps)`를 부르고, 참이면 그 걸음만 `body.position` · `body.rotation`에 바로 놓는다. 지금 여덟 종류가 그렇다(`ObstacleMotion` · `RoyalLibraryObstacle` · `PendulumSwing` · `FoldingBridge` · `CastlingCrossingBridges` · `FloorPiston` · `RollingSpawner` · `MgEnPassant`). 걸음마다 정해진 속도로만 다가가는 장치(`MoveTowards`)와 몸이 트리거인 것(기사 돌격)은 필요 없다.
- **재는 법:** 움직이는 kinematic 몸체 **전부**의 속도를 시계가 뛴 바로 그 걸음에 본다. 처음에는 `Obstacle`만 세어 "0개"로 보고 여덟 종류를 놓쳤다.

## 193. 온라인의 장애물 시계는 유닉스 시각이다 — 게임 시각과 섞지 않는다 (R1149, 2026-12-23)

- **증상:** 봇이 있는 온라인 경기만 버벅이고 봇이 움직이는 장치 앞에서 멍하다. 혼자 돌리는 시험은 멀쩡하다.
- **까닭:** `ObstacleClock.Now`는 온라인에서 약 18억(초)이다. ① `Time.fixedTime`과 빼면 18억 초 차이가 나 "이 자세는 믿을 수 없다"가 되고 ② float에 담으면 128초 단위로 뭉개지고 ③ 0부터 지금까지 한 칸씩 도는 반복문은 2억 8천만 번 돈다(한 번에 0.36초). 오프라인 시계는 0에서 시작해 셋 다 안 보인다.
- **이렇게 한다:** 시각은 double로, 빼고 나서 float로. 지난 때는 '지금'에서 거꾸로 센다. 새 장치 · 봇 코드는 F12(장애물 시각을 온라인 크기로, `ObstacleClock.UseOnlineSize`)를 켠 채로도 한 번 돌려 본다 — 봇 측정도 같다. §158(새 맵의 float 버그)과 같은 뿌리다.

## 194. 자리(출발 · 체크포인트)는 놓은 뒤 폰을 세워 본다 (R1149, 2026-12-23)

- **증상:** 봇 둘이 나이트 마구간의 첫 벽 앞에서 경기 내내 못 나아간다.
- **까닭:** 출발 자리가 모든 구간에서 입구 안쪽 4 m · 8 m로 같았는데, 마구간은 4 m부터 벽이고 룩 성벽길은 2.5 m부터 경사로 · 4.5 m부터 성문이다. 열두 자리 가운데 여덟이 벽 속이거나 막힌 칸이었다. 되살아나는 자리도 구간 셋에서 움직이는 장치나 기울기 속에 있었다.
- **이렇게 한다:** 출발 줄은 구간마다 정할 수 있다(`PawnRushRound.StartRows`). 되살아나는 자리는 `FreeSpot.Near`가 막힌 자리를 옮긴다(온라인 · 혼자 하기 모두). 먼저 같은 체크포인트의 다른 자리(몸이 들어가고 바닥이 있는지만 본다), 그런 곳이 없고 막은 것이 움직이는 것뿐이면 한 걸음 옆, 아니면 덮고 있는 것의 위다. 한 걸음 옆은 발밑 가운데와 사방 20 cm에 **움직이지 않는 바닥**이 있는 곳만 — 그것을 안 보면 국왕 집무실에서 낭떠러지 끝이나 미끄러지는 주판알 위로 옮긴다. 사방이 막혔어도 몸이 들어가는 칸은 옮기지 않는다. 새 구간을 만들면 여섯 자리 모두에 폰을 세워 본다.

## 195. 게임 위의 화면을 만들 때 걸린 세 가지: 겹친 UIDocument, IMGUI의 어둡게, 넓은 창 (R1157, 2026-12-24, 사본 Unity에서 확인)

- **`UIDocument`를 다른 `UIDocument`의 자식으로 두고 `PanelSettings`를 따로 주면 켜지는 순간 오류로 멈춘다**(컴파일과 시험은 통과한다). 판이 따로 필요하면 옆에 놓고(`transform.parent`) 지울 때 같이 지운다(`PracticeYardHud.Match.cs`).
- **어둡게 까는 색의 세기가 다르다:** UI Toolkit은 선형으로 섞여 `StageKit.Darkening(a)`로 고쳐 주어야 눈에 보이는 세기가 되고, IMGUI는 그대로 `a`를 쓴다. IMGUI에 `Darkening`을 쓰면 거의 까맣게 된다.
- **`RuntimePanels.Create`의 판은 너비에 맞춘다**(`match` 0). 높이 720에 맞춰 짠 화면은 21:9 창에서 아래가 잘린다. 무대 전체가 늘 보여야 하는 화면은 `PanelScreenMatchMode.Expand`로 한다(`PawnRushResultHud`). 새 화면은 2560 x 1080과 1440 x 1080으로도 찍어 본다.

## 196. 바닥을 찾는 선이 스킬이 세운 투명한 상자를 바닥으로 읽는다 (R1165, 2026-12-24)

- **증상:** 점프&밟기에 밟힌 기물(납작이)이 약 0.3 m 떠서 그려진다. 물리 담당 PC, 혼자 하는 판, 도감에서만.
- **까닭:** 납작이의 발판(`HoldFlatTop`)은 기물의 자식이 아닌 따로 선 물체라, "기물의 콜라이더는 뺀다"는 거르기를 지나간다. `FloorUnder`가 발판의 윗면(0.42 m)을 바닥으로 삼고 그 높이를 기준으로 몸을 25%로 눌렀다: 0.42 × (1 − 0.25) = 0.31 m.
- **이렇게 한다:** 기물에 딸린 상자를 따로 세우는 스킬은 그 기물의 바닥 찾기에서 자기 상자를 빼는 것까지 함께 넣는다(`IsOwnFlatTop`처럼 물체를 직접 비교). 남에게는 바닥이 맞으니 통째로 빼지 않는다.
- **재는 법:** Play 없이 연 편집기에서 임시 물체(`HideAndDontSave`)로 함수를 불러 높이를 견줄 수 있다. 이때 임시 물체끼리는 `Physics.IgnoreCollision`을 불러도 `GetIgnoreCollision`이 false로 읽혔다(까닭은 모름). 서로 통과하는지로 거르는 코드(`PassesThrough`)는 이 방법으로 시험할 수 없다.

## 197. Unity가 Font에서 저절로 만드는 글꼴은 80자쯤이 지나면 글자마다 재질을 복사한다 (R1166, 2026-12-24)

- **증상:** 한글이나 한자가 많은 글을 새로 띄울 때마다 화면이 20 ~ 45 ms 멈칫한다. 이미 본 글자뿐이어도 그렇다. 영어만 쓰면 안 보인다.
- **까닭:** `style.unityFont`로 준 Font는 UI Toolkit이 90포인트 · 여백 9 · 1024 x 1024짜리 `FontAsset`으로 만든다. 한 장에 80자쯤만 들어가고 나머지는 둘째 장부터 쌓인다. 둘째 장부터의 글자와 대체 글꼴의 글자는, 줄을 만들 때마다 **글자 하나에 한 번씩** 재질을 통째로 복사한다(TextCore `MaterialManager.GetFallbackMaterial`). 줄 여덟 개를 다시 그리면 수백 번이다.
- **이렇게 한다:** ① 바뀌지 않은 글은 다시 만들지 않는다(같은 요소를 그대로 둔다) ② 한글 · 한자가 자주 바뀌는 화면은 큰 장을 가진 글꼴을 준다(`RuntimePanels.ChatFace`, `unityFontDefinition`이 `unityFont`를 이긴다).
- **글꼴을 만들 때의 함정 셋:** ① `FontAsset.CreateFontAsset(Font, 크기, …)`와 이름으로 만드는 길은 OS 글꼴이면 준 크기를 버리고 90 · 1024로 돌아간다. `Font.GetPathsToOSFonts()`의 **파일 경로**로 만든다 ② `getFontFeatures`가 켜져 있으면 새 글자가 나온 프레임마다 글꼴 파일의 글자 쌍 표 전체를 뒤져 맑은 고딕에서 25 ms가 든다. 끈다(글자 쌍 간격을 안 맞추지만 채팅 크기에서는 차이가 안 보였다) ③ 굵은 글씨의 두께는 (여백 + 1) ÷ 크기를 따른다. 원래의 (9 + 1) / 90과 같게 고른다(45와 4).
- **배치 Unity에서 글자를 치는 법:** 창에 초점이 없으면 UI Toolkit이 키를 버린다. `Event.QueueEvent`(리플렉션)로 넣고 `DefaultEventSystem.IsEditorRemoteConnected`가 참을 돌려주게 하면 실제 입력 칸까지 간다(`ChatTypingCheck.cs`).

## 198. 벽 오르기 · 종줄 구간의 봇: 앞의 폰을 잡고 놓지 않았고, 음파는 '닿을 때' 뛰면 늦었다 (R1186, 12-22)
- **증상:** 왕실 예배당 v2의 첫 봇 실행에서 24명 중 11명이 오르간 파이프 벽에서 못 끝냈다(평균 79초 '숨 고르기'). 유리 앞에서 기다린 봇이 음파에 101번 맞았다.
- **까닭:** ① 같은 줄(레인)을 고른 봇 둘이 벽 앞에 나란히 서서 잡기를 누르면 잡기가 벽 대신 옆 · 앞의 폰을 잡았다 — 붙잡힌 폰은 기력이 안 찬다(`RagdollPawn.UpdateStamina`의 쉬기는 `!BeingHeld`일 때만), 잡은 폰은 오르지 못한다. ② 질주를 누른 채 벽으로 가던 봇은 오르기를 시작하지 못하고 기력 0.9 아래를 맴돌았다(질주가 왜 오르기를 막는지는 확인 안 함 — 오르기 시작 조건 자체에 질주는 없다). ③ 음파는 종이 울릴 때 줄에서 떠나 14 m/s로 가므로 유리 1.4 m 앞에는 0.33초 뒤에 닿는다 — 봇은 앞머리가 '제 자리에 왔을 때' 뛰었다. ④ 신호를 안 보는 봇의 재시도 간격(기력 회복 + 오르기)이 곡의 5초 주기와 맞물려 250초 동안 매번 우는 입 앞을 지났다.
- **이렇게 한다:** 오르는 벽의 봇은 줄을 나눠 1.1 m 떨어져 서고, 잡기 전에 앞 0.75 m 안에 다른 폰이 있으면 비키거나 기다리며, 남을 잡았으면 0.6초 놓는다(`RoyalChapelBotTest.InTheWay` · `Above`). 오르는 단계에서는 질주하지 않는다. 음파를 뛰는 봇은 울릴 때(앞머리가 1.1 ~ 7 m 뒤일 때) 뛴다(`JumpWave`). 눈 감은 봇도 세 번 떨어지면 곡을 읽는다. 결과 24/24 통과. 맵 숫자는 그대로 — 사람의 판단은 아니다. 사람에게도 같은 것: 벽 앞에서 잡기를 누르면 옆 사람을 잡을 수 있다(방해 수단으로 둔다).

## 199. 줄이 둘인 다리의 봇: 빈 줄과 유리 앞을 오가다 음파를 맞았다 (R1186, 12-22)
- **증상:** 왕실 예배당 다리 1에 진짜 줄을 하나 더 달자(대기열을 줄이려고) 봇의 다리 1 시간이 31.8 → 53.4초로 늘었다. 음파에 맞은 횟수 31 → 82.
- **까닭:** 봇은 '줄이 비었으면 줄로, 아니면 유리 앞에서 기다림'이었다. 줄이 둘이면 한쪽이 비는 일이 잦아, 유리 앞(줄에서 5 m 앞)의 봇이 빈 줄로 달려갔다가 — 그새 남이 잡으면 — 다시 유리 앞으로 오기를 되풀이했고, 오가는 길은 다른 줄의 음파가 지나가는 곳이었다(봇 하나가 63초 동안 9번 맞음, trace.csv). 또 같은 줄을 고른 봇 둘이 손잡이 밑에서 6초씩 멈췄다(서로 붙잡은 것으로 보임 — #198 ①과 같은 것, 그 판 궤적이 없어 확인 안 됨).
- **이렇게 한다:** 유리 앞에 선 봇은 종이 3초 안에 울린 적이 있으면 그 자리를 지키고 음파를 뛰어넘는다(`RoyalChapelBotTest`의 `stay` · `lastRing`). 한 줄 밑에 둘이면 손잡이에서 먼 쪽이 빈 줄로 옮긴다. 결과 다리 1 14.3초 · 이상 0. 장치를 늘렸는데 봇 시간이 나빠지면 먼저 봇의 고르기가 왔다 갔다 하지 않는지 궤적에서 본다 — 맵 탓으로 단정하지 않는다.

## 200. 얕은 물에 뜬 발판 밑에 틈을 두지 않는다 — 폰이 밑으로 밀려 들어가 못 나온다 (R1186, 12-23)
- **증상:** 왕실 예배당 세례반에서 물에 빠진 봇 하나가 접시와 함께 27초를 돌았다. 접시를 향해 걷고 잡기를 누르고 있었는데 오르기가 한 번도 시작되지 않았다.
- **까닭:** 접시 밑(−1.4 m)과 웅덩이 바닥(−1.7 m) 사이에 30 cm가 비어 있었다. 접시로 걸어가던 폰의 엉덩이(바닥에서 0.26 m)가 그 밑으로 들어가 몸이 접시 속 1.3 m 자리에 걸렸고(반지름 1.5 m), 손 앞에는 잡을 옆면이 없었다. 물이 불투명해 사람에게는 까닭이 안 보인다.
- **이렇게 한다:** 폰이 서는 얕은 물 · 바닥 위에 뜬 발판은 옆면을 바닥 아래까지 내린다 — 가장 크게 기울었을 때 들린 쪽도(`DishDeep` 1.4, `NetworkCoreTests`의 "Royal chapel's font"가 지킴). 고친 뒤 물에 빠진 봇은 0.6 ~ 2.2초에 나왔다(그 뒤 더 오래 있던 몇은 봇 탓, 202). 움직이는 발판을 새로 놓으면 봇의 '물(바닥)에서 나오는 데 걸린 시간'의 가장 큰 값을 본다 — 중앙값(2초)만 보면 안 보였다.

- **같은 날 뒤에:** 세례반의 물은 이제 빠지면 죽는 깊은 물이라(사용자 요구, [기록 v3.9](../PawnRush/PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md)) 이 자리는 없어졌다. 규칙은 다른 얕은 물 · 바닥에 그대로 쓴다.

## 201. 폰을 던져 올리는 장치(`Launch`)를 한 번 던지고 놓지 않는다 — 쓰러진 폰 · 다이빙한 폰 · 서로 부딪힌 폰이 못 미친다 (R1186, 12-23)
- **증상:** 왕실 예배당 천사의 물기둥이 서 있던 폰 32명 가운데 22명만 발코니에 올려놓았다. 쓰러진 넷은 2.5 m 낮게 날아 모두 떨어졌다. 봇 달리기에서는 24명 가운데 한 명이 발코니 밑에 걸린 것으로만 보였다.
- **까닭 셋:** ① 가운데 받침돌(0.7 m)이 뒤쪽에 선 폰의 길을 막았다 — 맵 점검은 그 받침돌을 일부러 빼고 보아 통과했다. ② 내릴 자리를 한데 모으니 여럿이 타면 공중에서 부딪혔다. ③ `RagdollPawn.Launch`는 쓰러졌거나 다이빙 중인 폰에게는 '던져짐'(`launched`)을 걸지 않는다. 폰러시의 추가 중력을 그대로 받아 낮게 날고, 날다가 일어나면 제 걸음 빠르기로 돌아가 0.2초에 1.6 m씩 뒤처진다.
- **이렇게 한다:** 곧장 위로 먼저 띄워 장애물을 벗어난 뒤 넘기고, 매 물리 걸음마다 있어야 할 자리에서 0.3 m 넘게 벗어난 폰만 남은 시간에 맞춰 다시 던진다(`ChapelFont.Carry`). 기술을 쓴 폰과 다시 태어난 폰은 놓아준다. 점검에서 무엇을 빼고 볼 때는 그 까닭이 맞는지 진짜 폰으로 던져 본다(`Tools/Run-RoyalChapel.ps1 -What Jet`: 서 있기 · 붙어 서기 · 달려들기 · 다이빙 · 쓰러짐 · 열둘이 한꺼번에).

## 202. 봇이 못 끝냈다고 맵 탓이 아니고, 맵 탓이 아니라고 넘겨짚지도 않는다 — 도는 발판과 모서리에서 봇이 스스로 갇혔다 (R1186, 12-23)
- **증상:** 왕실 예배당 세례반에서 봇 36명 가운데 다섯이 도는 접시에 탄 채 내릴 발치 앞을 끝까지 지나치기만 했다. 하나는 입구 발코니 모서리에 55초 서 있었고, 하나는 접시 옆 물속을 19초 걷기만 했다.
- **까닭 셋(모두 봇):** ① 뛰면 닿는지 잴 때 지금 서 있는 각도의 발치를 겨눴다. 움직이는 발판에서 뛴 몸은 발판의 빠르기로 함께 흐르므로 닿는 곳을 못 닿는다고 보았다. ② 발 딛음을 엉덩이 밑 광선 하나로 보아, 모서리에 걸터서면 '공중'이 되어 아무 키도 안 눌렀다. ③ 붐비는 접시를 피하려고 벌점을 더한 거리로 손을 뻗을지까지 정했다.
- **이렇게 한다:** 뛸 곳은 흘러갈 자리(지금 자리 + 발판 빠르기 × 나는 시간)에서 잰다. 0.3초 넘게 오르내림이 없으면 딛고 선 것으로 본다(`RoyalChapelBotTest`의 `Perch`). 고르는 값과 닿는 값을 따로 둔다. 못 끝낸 봇은 `trace.csv`(모든 판, 0.25초마다 자리)로 먼저 갈라 본다 — 같은 날 다른 두 자리(접시 밑 틈 200, 물기둥 201)는 정말 맵 탓이었다.
- **까닭을 끝내 확정하지 못한 하나:** 봇 하나가 접시 테두리 옆에 16.6초 매달린 채 접시와 함께 돌았다. 짐작 셋 — 손을 일찍 놓는다 · 한 번 뜰 때 한 번뿐인 턱 넘기(`pullUpUsed`)를 이미 썼다 · 접시가 매달린 쪽으로 기울었다 — 을 하나씩 시험하니 모두 아니었다: 잡기와 앞으로를 누르고 있으면 조건을 바꿔 가며 336번 모두 3.6초 안에 올라섰다. 그때 봇이 누르던 그대로(허리가 물 밖으로 나오면 모든 키를 놓고 시선을 돌림) 하면 96번 중 2번이 5초 안에 못 올라와 봇의 키 탓으로 보이지만, 16초 매달림 자체는 되살리지 못했다. 봇이 올라설 때까지 누르게 고친 뒤 세 판에서는 가장 오래 3.6초다. 사람이 매달린 채 못 오르는 일을 보면 여기서부터 다시 본다.

- **같은 날 뒤에:** 세례반에서는 아무도 접시로 기어오르지 않게 되어(빠지면 죽음) 이 매달림을 볼 자리도 없어졌다. 봇이 접시에서 뛴 몸이 어디에 닿는지는 `hops.csv`로 잰다(205).

## 203. 여럿이 뒤엉켜 오르는 곳에서는 막 오르기 시작한 폰이 옆 폰을 차 날린다 — 맵에서 막는 법, 그리고 곧게 세워 놓은 시험은 아무것도 보여 주지 못한다 (R1186, 12-23)
- **증상:** 왕실 예배당 세례반에서 봇 36명 가운데 셋이 첫 7초 안에 27 ~ 70 m/s로 튕겼다(하나는 47 m 위, 하나는 건물 밖). 그 자리만 열 판 돌리니 120명에 여섯 번이었다.
- **까닭:** 150의 ① 그대로다. 막 오르기 시작해 키네마틱이 된 폰의 머리 · 발이 옆 폰을 친다(충격 625 ~ 1502). 오르기 자세는 곧게 선 자세라, 쓰러졌다 일어나거나 떠밀리던 폰이 벽을 잡을 때 머리가 가장 멀리 휩쓴다. 맞는 쪽도 나란히 선 폰이 아니라 그 발치에 쓰러졌거나 머리 위에 얹힌 폰이다.
- **맵에서 막은 법(`ChapelElbows`):** 폰의 걸음(실행 순서 −50) 뒤 · 물리 앞에서, 골반이 막 키네마틱이 되었거나 막 풀린 폰을 찾아 1.4 m 안의 폰과 충돌을 끈다(`Physics.IgnoreCollision`). 0.15초 뒤부터 보아 2 cm 넘게 겹치지 않으면 다시 켠다(늦어도 4초). 풀리는 순간에도 해야 한다 — 매달린 둘은 서로 지나가 겹쳐 있다가 하나가 손을 놓으면 밀려난다(11 m/s). 시작하는 순간 그를 잡고 있던 손은 놓게 한다(용접된 손이 109 m/s로 끌렸다).
- **시험하는 법:** 처음에는 접시 앞에 곧게 세워 짝을 지었더니 막는 장치를 꺼도 54쌍이 모두 멀쩡했다 — 통과해도 아무 뜻이 없는 시험이었다. 여섯씩 쓰러뜨려 뒤엉킨 채 오르게 하니 끄면 144명 중 43명이 튕기고(최고 47.5 m/s) 켜면 차여 날아가는 폰이 없다(판에 따라 0 ~ 4명이 8 m/s를 넘는데, 오르는 폰을 붙든 채 딸려 갔거나 그와 접시 사이에 한순간 끼인 것이고 — 최고 11.9 — 그 자리에 남는다, `Tools/Run-RoyalChapel.ps1 -What Elbows`). **고친 것을 재는 시험은 먼저 고치지 않은 채로 돌려 실패하는지 본다.**
- 뿌리(공용 `RagdollPawn.ApplyClimbPose`)를 고칠지는 사용자에게 물어 두었다(12-14). 고치면 `ChapelElbows`는 없애도 된다.
- **같은 날 뒤에:** 세례반에서 기어오르기가 없어져 `ChapelElbows`와 뒤엉킴 시험(`-What Elbows`)은 오르간 발치에만 남았다.

## 204. 시드로 자리가 정해지는 장애물은 구간이 시작되는 첫 두 물리 걸음에 쓸고 지나간다 — 프리팹에 저장된 자리에서 제자리까지 (R1186, 12-23)
- **증상:** 왕실 예배당 봇 시험에서 첫 봇이 시작 전에 입구 발코니에서 64 m/s로 날아가 6 km 아래까지 떨어졌다. 접시는 6 m 떨어져 있었다. 같은 시드면 매번 똑같이 났고, 접시 자리가 시드를 따르게 된 날부터 생겼다.
- **까닭:** `Obstacle.Awake`가 `transform`을 시계의 자리로 옮겨 놓아도 몸(`Rigidbody`)은 프리팹에 저장된 자리에 그대로 있고, 첫 걸음이 끝나기 전에 보간이 `transform`을 그 자리로 되돌린다. 첫 걸음에 넣은 `body.position`도 함께 되돌아간다(찍어 보니 1걸음 뒤 프리팹 자리, 2걸음에 1,915 m/s). 그다음 걸음의 `MovePosition`이 저장된 자리 → 지금 자리 17 m를 한 걸음에 쓸고, `ContinuousSpeculative`는 그 빠르기만큼(17 m 안) 떨어진 폰에게도 닿은 것으로 쳐서 밀어낸다. 게다가 시드는 `Awake` 뒤에 오므로 `Awake`의 자리 자체가 다른 시드(1)의 자리다. `Leapt`(5 m 끊김)는 `Awake`가 셈한 자리와 견주므로 이것을 못 본다.
- **이렇게 한다:** 자리가 시드나 시계로 크게 달라지는 장애물은 `JumpsBetween`이 **처음 두 걸음**에 참을 돌려준다(`ChapelDish`). 한 걸음만으로는 낫지 않는다 — 고친 뒤 첫 걸음들을 찍어 확인했다. 저장된 자리와 시작 자리가 가까운 장치는 해당 없다. 공용 `Obstacle.Awake`는 고치지 않았다(모든 맵이 쓴다).

## 205. 봇이 자주 떨어지면 맵이 어려운 것인지 봇이 못 뛰는 것인지 점프마다 재어 가른다 (R1186, 12-23)
- **증상:** 왕실 예배당 세례반의 새 접시에서 봇의 점프 열에 넷이 물에 빠졌다. 그대로 믿었으면 맵을 쉽게 고쳤을 것이다.
- **까닭 셋(모두 봇):** ① 접시가 있던 자리로 뛰었다 — 두 고리는 서로 거꾸로 3.3 m/s로 지나가므로 내릴 때 있을 자리로 뛰어야 한다. ② 나는 시간을 0.8초로 보았다(재어 보니 0.6초, 달리기 1.9 m · 질주 2.35 m — 폰러시의 내려오는 힘은 9.81이 아니라 12.8쯤). ③ 뛰라고 누른 다음 한두 걸음은 엉덩이 밑 광선이 아직 바닥을 찾는데, 그때 목표를 잊고 공중에서 멈춰 섰다.
- **이렇게 한다:** 점프마다 '어디서 · 어디로 · 얼마나 가야 했고 · 얼마나 갔고 · 어디서 끝났나'를 한 줄씩 적는다(`hops.csv`). 못 미친 점프가 닿은 것(`flings.txt`의 부딪힘)이 아무것도 없는데 공중에서 느려졌으면 봇 탓이다.

## 206. 뿌리의 높이를 한 번 더 더한 부품은 검사를 다 통과하고 그림에서만 보인다 (R1186, 12-24)
- **증상:** 왕실 예배당의 회전 드럼 옆을 막는 나무 덮개 여섯이 v3부터 바닥이 아니라 5 m 위에 떠 있었다. Edit · Play 검사와 봇은 모두 통과했고, 색을 입힌 그림에서 '공중에 걸린 판자'로 보여 알았다.
- **까닭:** 드럼의 뿌리(`Root`)가 이미 다락 바닥 높이에 있는데 덮개에 바닥 높이를 또 더했다. v1은 바닥이 0이라 같은 코드가 맞았고, v3에서 바닥이 +5 m로 올라가며 틀렸다. 검사는 드럼의 앞(격자 · 껍질 · 칸막이)만 재고 옆은 재지 않았다.
- **이렇게 한다:** 뿌리가 있는 장치의 부품은 뿌리의 자리로만 적는다. 구역을 옮기면 장치의 모든 부품이 저마다 제자리에 있는지 겹침으로 잰다(E6에 덮개 검사를 더함). 검사가 통과해도 그림은 한 장씩 본다.

## 207. `Stagger`(비틀거림)로 벌주는 장애물은 다이빙해 미끄러지는 폰에게 아무 일도 하지 않는다 (R1186, 12-24)
- **증상:** 왕실 예배당 촛농 미끄럼길에서 방울을 맞아도 미끄러지는 사람은 그대로 내려갔다. 사용자: "그 촌농 방울이라는 장애물 요소가 사실 있으나 없으나 필요가 없거든."
- **까닭:** `RagdollPawn.Stagger`는 `State == PawnState.Ragdoll`이면 거짓을 돌려주는데, 다이빙도 Ragdoll이다. `ChapelWax.Drip`은 참일 때만 밀었다. 비탈은 다이빙이 제일 빠르니 거의 모두가 그 상태로 지나간다. 게다가 봇 기록의 '방울에 맞은 수'(`Dripped`)는 비틀거리지 않은 사람까지 세어, 잘 맞고 있는 것처럼 보였다.
- **이렇게 한다:** 미끄럼길 · 빠른 길의 장애물은 **다이빙 중인 폰으로도** 시험한다. 그런 곳의 벌은 Ragdoll에도 듣는 것(`ChapelReach.Launch`, `AddVelocity`)으로 준다. 맞은 수는 효과가 난 것만 센다. 그리고 지을 때 '다이빙 한 번에 곧게 지나가지지 않나'부터 본다.

## 208. 다이빙한 폰은 지름 1.7 m 구멍을 그냥 넘어간다 — 빠지는 구멍은 2.3 m, 판정은 구멍 끝까지 (R1186 예배당 v5, 12-24)
- **증상:** 봉헌초 핀볼에서 초가 빠진 자리(지름 1.7 m, 깊이 1.6 m)를 봇의 26 ~ 35 %가 위로 지나갔는데 빠진 것은 2 ~ 8 %뿐이었다. 눈으로는 "빠졌어야 하는" 자리라 규칙이 거짓말로 보인다. 넓힌 뒤에는 거꾸로 봇 하나가 구멍 안에서 죽지 않고 18초를 갇혀 있었다.
- **까닭:** 다이빙한 폰은 6 m/s 안팎이고 폭 1.7 m를 0.28초에 지난다. 그사이 떨어지는 높이는 0.5 m쯤이라 몸이 먼 쪽 턱을 타고 넘는다. 갇힌 쪽은 '빠짐' 상자(`KillVolume`)가 맨 아랫줄 구멍의 **가운데에서** 끝나 아래쪽 절반에 판정이 없었다.
- **이렇게 한다:** 빠르게 지나는 길의 구멍은 (빠르기 × 0.37초)보다 넓게 — 여기서는 지름 2.3 m — 하고, 봇이 구멍 위를 지난 수와 빠진 수를 줄마다 따로 센다(`slideways.csv`). Edit 검사 E6은 구멍의 가운데만이 아니라 네 가장자리에서도 '빠짐'을 확인한다.

## 209. 점을 이어 그린 물결은 점과 점 사이에서 얇은 벽을 뚫고 나온다 — 점만 보는 검사는 모두 통과한다 (R1186 예배당 v6, 12-24)
- **증상:** 촛농 물결은 조개 뒤를 적시지 않는 규칙이고 규칙 시험도 통과했는데, 그림에서는 조개 속 마른 자리에 주황 촛농이 비쳤다. 한 번 고친 뒤 '그린 점이 규칙의 높이와 같은가'를 보는 검사(P10)까지 통과했지만, 조개 받침 안쪽에 가는 주황 뾰족이가 남아 있었다(그림을 확대해서 앎, 셈으로는 최대 43 cm).
- **까닭:** 물결 그림은 13 × 15 cm 간격의 점을 이은 그물이다. 마지막 젖은 점(높이 1 m 넘음)과 첫 마른 점(바닥 아래)을 잇는 비탈이 그 사이에 있는 두께 26 cm의 받침을 지나 뒤로 나온다. 조개 옆구리처럼 그물과 비스듬한 벽에서는 그물의 대각선만큼 더 나온다. 점만 견주는 검사는 점 사이를 보지 않는다.
- **이렇게 한다:** 그림 쪽만 벽에서 미리 끝낸다 — 길 방향이 아니라 **벽에 직각으로** 그물 한 칸의 대각선보다 넉넉히(여기서는 25 cm, 줄 간격은 12 cm로 좁힘 — 22 cm로는 새 검사가 4 cm를 더 잡아냈다). 판정은 규칙의 높이를 그대로 쓴다. 검사는 그물의 점이 아니라 **세모 면을 잘게 나눈 점**으로, 물결 하나가 지나가는 내내 본다(`RoyalChapelValidation.Hollows`).

## 210. 그물이 휘어진 벽에서 끝날 때는 점을 숨기지 말고 화소에서 자른다 — 점에 '속 깊이'를 적는다 (R1186 예배당 v7, 12-25)
- **증상:** 3 m 촛농 파도가 조개 등에서 끝나고 조개 속은 비어 있어야 하는데, 조개 속에 주황 조각이 떴다. 209의 방법(벽 앞 25 cm에서 그림을 내려 앉힘)은 물결이 조개를 **넘어가야** 하는 v7에서는 쓸 수 없다 — 조개 앞에 틈이 보인다.
- **까닭:** 바닥 아래로 가라앉힌 점과 젖은 점을 잇는 세모 면이 벽 뒤로 선다. 점을 아무리 촘촘히 해도 면의 비탈은 남는다.
- **이렇게 한다:** 점은 제자리에 두고, 점마다 '촛농 속으로 얼마나 들어와 있나'(벽 · 지붕 · 바닥까지 가운데 가장 가까운 거리, 밖이면 음수)를 uv의 셋째 값에 적는다. 셰이더가 그 값을 화소마다 이어 0 아래를 그리지 않는다. 두 가지를 지킨다: ① 거리는 **그 점의 높이에서** 잰다(조개 등은 위로 갈수록 기운다), ② 벽을 지난 점은 음수를 크게(여기서는 네 배) 적어 끝이 두 점의 가운데보다 벽 쪽으로 오게 한다. 검사는 세모 면을 잘게 나눠 넓이로 본다(`RoyalChapelValidation.Hollows`: 한순간 최대 3.6 dm²).
- **같이 배운 것:** 폰보다 큰 것이 폰을 덮는 장치는 3인칭 카메라를 통째로 가린다. 카메라 바로 앞과 카메라 — 내 폰 사이만 4 × 4 체로 성기게 그리면(`_ChapelOwn`) 반투명 정렬 없이 내 폰이 보인다.

## 211. 법선으로 무늬의 면을 고르는 셰이더는 45도로 선 벽에서 화소마다 다른 면을 골라 점박이가 된다 (R1186 예배당 v8, 12-25)
- **증상:** 팔각 안뜰의 비스듬한 벽 넷에서만 돌 무늬가 모래를 뿌린 것처럼 얼룩졌다. Edit · Play 검사(밝기 · 재질 · 겹침)는 모두 통과했고 그림에서만 보였다. 면이 겹쳐 깜빡이는 것(z-fighting)과 똑같이 생겼지만 겹친 면은 없었다.
- **까닭:** `RoyalChapel.shader`의 `plane()`은 법선의 x가 z보다 크면 (z, y), 아니면 (x, y)를 무늬 자리로 쓴다. 45도 벽에서는 둘이 같아 소수점 끝자리의 흔들림으로 화소마다 답이 갈린다.
- **이렇게 한다:** 한쪽에 조금 치우치게 견준다(`a.x > a.z + 0.01`). 방을 45도로 돌려 짓는 맵은 비스듬한 벽을 가까이서 한 장 찍어 본다.

## 212. `ApplyHit`의 미는 힘은 지금 속도에 더해질 뿐이라, 달려든 폰은 밀려나지 않고 뚫고 지나간다 (R1186 예배당 v9, 12-25)
- **증상:** 물벽에 서서 실려 간 폰은 뒤로 튕겨 났는데, 물벽으로 뛰어든 폰은 그대로 지나가 반대편에 넘어졌다가 출발점으로 갔다. 봇은 물벽을 피하기만 해서 봇 달리기로는 보이지 않았고, 일부러 뛰어들게 한 시험대(`-What Walls`)에서만 나왔다.
- **까닭:** `RagdollPawn.TakeHit`은 `AddVelocity(push)`다. 초당 5 m로 뛰어든 폰에 3.4 m를 거꾸로 더해도 여전히 앞으로 간다.
- **이렇게 한다:** 막아 세우는 장치는 `IMiniGamePawn.HipsVelocity`에서 장치 쪽으로 가던 속도를 먼저 빼고(`AddVelocity`) 민다(`ChapelFont.Sweep`). 막는 장치의 시험에는 피하는 봇 말고 달려드는 폰을 넣는다.

## 213. 기물은 파일보다 작게 그려진다: 뼈 무게의 높이는 그려진 크기로 잰다 (R1171, 2026-12-25)

- **증상:** 퀸이 벽을 타고 오를 때 허리가 좌우로 꺾인다. 킹, 비숍, 나이트도 조금씩 그렇다. 폰 러쉬의 룩은 넘어질 때 눈이 벽에 묻힌다.
- **까닭:** 게임은 기물을 바닥을 중심으로 줄여(R668: 킹 0.68배, 퀸 0.72배, 비숍 0.77배, 나이트 0.84배, 룩 0.92배) 폰의 관절 위에 그린다. 허리는 0.327 m, 목은 0.609 m다. 그런데 무게는 파일 크기 그대로 정해져 있어서, 그려진 허리 위쪽이 거의 다 머리뼈에 달려 있었다. 고개가 도는 만큼 몸통이 돌았다. Blender에서 파일만 보면 멀쩡하다.
- **이렇게 한다:** 뼈가 바뀌는 높이는 그려진 크기의 미터로 정하고 배율로 나누어 파일에 쓴다(`Tools/CharacterSkins/bends.py`). 고친 뒤에는 벽 타기를 뒤에서 찍어 본다(`CharacterSkinFilm`).
- **얼굴의 눈과 볼은 밑의 살과 같은 점을 따라야 한다.** 눈은 살 위에 얹힌 얇은 판이다. 밑의 살이 뼈가 바뀌는 높이를 점 없이 건너는 긴 면이면(룩의 벽 50 cm), 무게를 어떻게 주어도 살은 곧고 눈은 휘어서 뜨거나 묻힌다. 서 있는 모습과 Blender의 정지 그림으로는 보이지 않는다. 그 살에 점을 넣고 판과 같은 무게를 준다(`Tools/CharacterSkins/rook.py`의 `wall`).
- **떨어진 조각을 셀 때는 면의 모서리로 잇는다.** 점으로 이으면 점 하나만 같이 쓰는 두 조각(나이트의 목과 갈기 한 갈래)이 하나로 세어진다.
- **모델의 모양을 바꿀 때 함께 볼 것:** 소드 파이트는 그려진 장갑의 가운데와 몸의 윤곽을 재어 칼을 쥐고 돌린다. 모델이 바뀌면 칼도 바뀌므로 `Resources/SwordBodies.asset`의 숫자를 읽게 했다(R1025 잠금). 구운 메시는 이름 있는 조각의 순서가 아니라 파일의 순서를 따르니, 고치는 도구를 두 번 돌려도 같은 파일이 나오는지 본다.

## 214. 닫힌 모양의 면이 안팎이 뒤집히면 "아래 것이 뚫고 올라온" 것처럼 보인다 (R1176, 2026-12-24)

- **증상:** 식탁보가 접시 바닥을 뚫는 것처럼 보인다. 높이를 재면 접시가 분명히 위에 있다.
- **까닭:** `bh_kit.lathe`는 단면을 아래에서 위로 적는다고 보고 면의 방향을 정한다. 접시 · 쟁반처럼 단면이 바깥으로 나갔다가 되돌아오면 면이 안쪽을 향한다. 그러면 앞면은 안 그려지고 안쪽 바닥면만 그려져 접시 아래의 천이 비친다.
- **이렇게 한다:** 닫힌 모양은 부피의 부호를 본다(음수면 뒤집힘). `lathe`가 이제 스스로 뒤집고, 이미 만든 FBX는 `ArtSource/PawnRush/BanquetHall/bh_flip_fbx.py`로 고친다. "겹쳐 보인다"는 말을 들으면 높이보다 먼저 면의 방향을 본다.

## 215. 구간의 입구 자리는 프리팹에도 저장돼 있다 (R1176, 2026-12-24)

- **증상:** 코드의 `Section.Entry`를 옮겼는데 판을 이어 붙일 때는 옛 자리로 붙는다(겪기 전에 코드에서 찾음).
- **까닭:** 코드로 짓는 구간도 프리팹의 `PawnRushSection.entry`가 저장된 값이다. 빌더의 `Describe`는 깨어난 뒤에야 덮어쓴다.
- **이렇게 한다:** 입구 · 출구를 옮기면 `Assets/Prefabs/PawnRushSections/<구간>.prefab`의 `entry` · `exit`와 `Tools/BotRoutes/sections.json`을 함께 고친다. 그 자리를 지나던 봇 길 조각은 `Tools/BotRoutes/drop_pieces.py`로 뺀다.

## 216. 돌마다 깊이가 다른 벽 위의 부품은 고정 간격으로 띄우면 겹친다 (R1178, 2026-12-24, 계산으로 찾음)

- **증상:** 문틀 · 들보 · 감실 바닥처럼 벽에 얹은 부품이 뒤의 돌과 1 mm도 안 떨어져, 멀리서 두 면이 번갈아 깜빡인다(z-fighting). 새 공간 열 곳을 만들며 여러 군데에서 나왔다.
- **까닭:** 벽의 돌은 하나하나 깊이를 조금씩 다르게 쌓는다. 벽의 기준면에서 1.5 cm를 띄워도, 그만큼 튀어나온 돌과는 거의 같은 면이 된다. 어느 돌이 튀어나올지는 무작위라 그림 한 장으로는 안 보인다.
- **이렇게 한다:** 띄우는 거리는 숫자로 적지 말고 그 벽의 돌에서 셈한다(`돌의 깊이 + 흔들림`보다 더 멀리). `ArtSource/PawnRush/Courts/upper_gate.py`의 들보가 그렇게 되어 있다. 한 부품을 여러 구간의 돌 위에 얹을 때는 구간마다 다시 본다.

## 217. 판의 복도 목록에는 빈 칸이 있을 수 있다 (R1178, 2026-12-24)

- **까닭:** 초반 · 중반 미니게임은 앞 장애물 구간의 출구에 바로 붙어서 그 앞에 복도가 없다(`SectionCourt`). `PawnRushRound.Corridors[i]`는 여전히 "`Sections[i]` 다음의 이음"이지만 그 자리에는 `null`이 들어 있다.
- **이렇게 한다:** 복도를 도는 코드는 `null`을 건너뛰고, 구간과 구간 사이를 물을 때는 복도 대신 `PawnRushRound.TryLocate` · `AheadOnRoute`를 쓴다.

## 218. 코드의 기본값만 바꾸면 이미 열어 본 PC는 프리팹의 옛 값을 계속 쓴다 (R1175, 2026-12-25)

- **증상:** `[Serializable]` 설정의 기본값을 3.2에서 2.5로 바꿨는데 Unity 사본에서는 3.2로 돈다. 프리팹 파일에는 그 칸이 없다.
- **까닭:** 프리팹에 없는 칸은 불러올 때 기본값으로 채워져 `Library`에 저장된다. 기본값만 바뀌면 프리팹을 다시 불러오지 않는다. PC마다 값이 달라져 온라인에서도 어긋난다.
- **이렇게 한다:** 프리팹에 매달린 설정의 기본값을 바꿀 때는 칸의 이름을 바꾸거나(마차뜰: `slam…` → `berth…`, `cranePush` → `raftPush`) 프리팹에 값을 적는다. 급하면 그 프리팹을 Reimport한다.

## 219. 재질을 빌리면 그 셰이더의 규칙도 따라온다: 꼭짓점 색, 위를 보는 면 (R1178, 2026-12-25, 사용자가 봄)

- **증상:** 마차뜰 끝의 미니게임 바닥만 돌이 붉은색 · 초록색으로 얼룩졌다. 같은 코드가 까는 다른 구간의 바닥은 멀쩡했다. 그것을 "꼭짓점 색은 회색으로만 쓴다"로 고쳤더니 이번에는 수로 정원 끝마당의 바닥이 때와 이끼로 덮여 어두워졌다. 대계단 끝의 바닥 테두리는 노란 줄이 됐다.
- **까닭:** 꼭짓점 색의 뜻이 셰이더마다 다르다. 마차뜰의 `ChessFight/RcyTintLit`은 색으로 곱한다. 정원의 `ChessFight/Garden Weathered`는 r = 돌마다의 색조, g = 때, b = 이끼, a = 물 자국으로 읽어서 **흰색이 가장 더러운 값**이다. 나머지 바닥 셰이더는 읽지 않는다. 노란 줄은 몰딩용 재질(`PR_FloorMoulding`)이 위를 보는 면을 금색으로 칠하기 때문이다.
- **이렇게 한다:** 한 코드가 여러 재질로 메시를 깔면 꼭짓점 색은 **그 재질의 셰이더를 보고** 적는다(`SectionCourtFloor`의 `Face.Colour`). 공용 바닥을 고친 뒤에는 고친 구간만 보지 말고 재질이 다른 구간을 모두 다시 그려 본다. 밝기 숫자(`Run-SectionCourts.ps1`의 C4)를 고치기 전과 견주면 눈으로 놓친 것도 드러난다.

## 220. 돌을 하나씩 쌓은 벽은 줄눈으로 햇빛이 샌다 (R1178, 2026-12-25, PC의 Unity에서 봄)

- **증상:** 성문 앞 다리 바닥에 밝은 줄이 여러 개 그어졌다(1-5). 문은 단단히 닫힌 돌벽인데도.
- **까닭:** 돌 사이가 실제로 몇 mm 벌어져 있고, 그림자 지도는 뒷면을 안 그려서 뒤쪽 돌의 안쪽 면도 해를 막지 못한다. 샹들리에처럼 가는 것은 반대로 나뭇가지 같은 그림자를 벽에 크게 드리운다.
- **이렇게 한다:** 벽 안에 그림자에만 그려지는 상자를 넣는다(배치 파일 `bodies`의 `shade`, `SectionCourtKit.Shade`). 가늘고 높은 것은 그림자를 끈다(배치 파일 조각의 `still`).

## 221. 콜라이더만 보는 길 찾기는 콜라이더 없이 그려진 모델을 빈 곳으로 본다 (R1131 (7), 2026-12-24)

- **증상:** 독수리(R1131)가 지붕까지 오른 벽 · 아치 · 들보 · 샹들리에 · 액자를 그대로 뚫고 날아간다. 회색 상자 시험에서는 멀쩡하다.
- **까닭:** 모델을 입힌 맵은 회색 상자만 콜라이더를 갖고, 그 위의 모델이 상자보다 크게 서 있는 곳이 많다. 물리 쿼리는 그 모델을 모른다.
- **이렇게 한다:** 그려진 것까지 피해야 하는 계산은 모델을 따로 물리 장면에 MeshCollider로 복사해 함께 묻는다(`CourseEagleWalls`, 카메라의 `CameraSolids`와 같은 방식). 읽기 꺼진 FBX(`isReadable` false)는 복사도 자르기도 안 되니 로그에 남긴다.

## 222. 스킨 모델을 BakeMesh로 구우면 배율이 이미 들어 있다 (R1131 (9), 2026-12-25, PC 점검에서 봄)

- **증상:** 독수리만 보는 모델 벽에 깃발 · 휘장이 수백 m 위(y 388)에 거대하게 선다. 길이 엉뚱한 곳에서 막힌다.
- **까닭:** `SkinnedMeshRenderer.BakeMesh`의 결과에는 렌더러의 배율이 들어가 있는데, 복사본에 `lossyScale`을 또 주었다.
- **이렇게 한다:** 구운 메시의 복사본은 배율 1로 둔다(`CourseEagleWalls.posed`). 구운 메시를 다른 곳에 놓을 때는 늘 이것부터 본다.

## 223. 코루틴의 "이 프레임에 쓴 시간" 시계를 yield 뒤에 다시 시작하지 않으면 한 프레임에 하나씩만 한다 (R1131 (9), 2026-12-25)

- **증상:** 모델 벽을 짓는 데 깃발 연무뜰에서 60초가 걸렸다(고친 뒤 0.2초). 프레임은 느리지 않았다.
- **까닭:** "2 ms 넘게 썼으면 다음 프레임으로"의 시계가 `yield return null` 동안에도 흘러, 다음 프레임에 들어오자마자 이미 넘은 것으로 보였다.
- **이렇게 한다:** 나눠 하는 코루틴은 `yield` 바로 뒤에 시계를 다시 시작한다(`clock.Restart()`).

## 224. 도착 칸을 고르는 검사가 몸 크기를 기본값으로 쓰면 혼자 나는 독수리도 매달린 폰 크기로 잰다 (R1131 (9), 2026-12-25)

- **증상:** 데리러 오는 독수리가 처마 밑 · 발코니 · 좁은 곳의 폰에게 30초 넘게 못 오고, 로그에 "도착 칸 없음"이 쌓인다.
- **까닭:** `NearestFree`가 끝 칸이 비었는지 볼 때 아래 깊이를 넘기지 않아 기본값(매달린 폰까지 2.8 m)으로 잼 — 혼자 나는 독수리에게는 1.2 m면 된다.
- **이렇게 한다:** 크기가 둘 이상인 검사(혼자 · 나르는 중)는 기본 인자를 두지 말고 부르는 곳마다 크기를 넘긴다.

## 225. 날면서 부수는 것은 '무엇이 바닥인가'를 이름과 발밑 높이로 같이 막아야 한다 (R1131 (11) ~ (13), 2026-12-25, PC 점검에서 봄)

- **증상:** 아래층 폰에게 곧장 내려가던 독수리가 작전실 · 주방 · 연회장의 위층 바닥을 부숴 폰이 떨어졌다. 벽 옆 계단 그림이 같이 잘리고, 대계단 둥근 벽은 콜라이더만 부서지고 그림은 그대로였다. 그림을 자르는 프레임이 1.6초 멈췄다.
- **까닭:** 몸의 발밑만 바닥으로 쳤고, 그림은 구멍 상자 전체로 잘라 옆의 모델까지 잘렸다. 읽기 꺼진 모델은 잘 수 없는데 콜라이더는 부쉈다. 6만 삼각형 넘는 모델도 한 프레임에 잘랐다.
- **이렇게 한다:** 이름(부모 셋까지)에 floor · deck · ledge · landing · stair · step · ground · bridge · walk · platform이 든 것은 콜라이더도 그림도 안 부순다. 그림은 '구멍 ∩ 부순 콜라이더 자리'만 자르고, 데리러 오는 독수리는 그림을 자를 수 있는 것만 부순다. 자르기는 줄에 넣어 한 프레임 3 ms씩(`CourseEagleBreach`).

## 226. 콜라이더를 나눠 새로 세우면, 그 콜라이더를 처음에 모아 둔 스크립트는 새 조각을 모른다 (R1131 (14), 2026-12-25, 봇 한 판에서 봄)

- **증상:** 봇만의 한 판에서 미니게임 출구의 팀 문 자리에 늦게 온 폰들이 두 팀 모두 막혀 끝까지 못 나갔다.
- **까닭:** 독수리의 부수기(`CourseEagleBreach`)가 팀 막이(`TeamBarrier`)의 상자를 구멍 둘레 조각으로 나눴다. 팀 막이는 `Start`에서 모은 자기 콜라이더에만 자기 팀 통과(`IgnoreCollision`)를 걸어서, 새 조각은 자기 팀에게도 벽이었다. 독수리가 그곳까지 간 것은 독수리를 안 타는 봇을 따라 미니게임 안까지 갔기 때문.
- **이렇게 한다:** 런타임에 남의 콜라이더를 끄거나 나누는 코드는 자기 영역(그 구간 아래)의 것만 건드리고, 규칙을 가진 것(팀 문 · 팀 막이 · 미니게임)은 아예 빼낸다. 따라다니는 것은 따라갈 대상이 영역을 나가면 멈춘다.

## 227. 이름으로 '무엇인지'를 볼 때 부모 이름까지 보면, 모델 전체를 담은 부모의 이름이 모든 자식에게 붙는다 (R1131 (14), 2026-12-25, PC 점검에서 봄)

- **증상:** 독수리가 대계단의 둥근 벽 콜라이더를 부쉈는데 벽 그림은 그대로였다(투명하게 뚫은 것과 같음).
- **까닭:** 계단 그림을 자르지 않으려고 렌더러와 그 부모 둘의 이름에 stair가 있는지 봤다. 대계단은 모델 전체가 'Grand stair hall v15 model' 아래에 있어, 둥근 벽 그림도 '밟는 것'으로 빠졌고, 그 벽에는 그려진 것이 없다고 보았다.
- **이렇게 한다:** 부모의 이름은 그 아래 렌더러가 몇 개 안 되는 작은 묶음일 때만 센다(`CourseEagleBreach.Group`). 뺀 것도 따로 들고 있다가, 그것이 남아 보일 자리에서는 부수지 않는다(`KeptIn`).

## 228. 다 꾸민 미니게임에 더한 것은, 그 게임이 경기 도중 자기를 다시 지을 때 사라진다 (R1178, 2026-12-25)

- **증상:** 온라인에서 방장이 아닌 PC만, 킹 호위(G)와 체크 막기(I)의 표지판에서 공간이 단 기둥과 판이 없어질 수 있다. 싱글과 방장 PC에서는 멀쩡하다(코드로 찾음, 온라인에서 본 것은 아님).
- **까닭:** 두 게임은 방장의 씨앗이 도착하면 길 · 배치를 다시 짓고 간판도 새로 만든다(`MgKingEscort.Redress`, `MgCheckBlock.Make`). `MiniGameSectionBuilder.RebuildGames`를 거치지 않아서, 그 끝에서 붙이던 것(`SectionCourtDock.Apply`)이 새 간판에는 붙지 않는다.
- **이렇게 한다:** 미니게임을 꾸미는 단계를 새로 더하면, 게임이 스스로 다시 짓는 자리에서도 부른다(`SectionCourtDock.Again`). 단계는 여러 번 불러도 같은 결과가 나오게(이미 있으면 건너뜀) 만든다.

## 229. 배치 모드로 찍은 사진에서만 거울이 뭉개지고, 꺼 둔 물건이 다시 나온다 (R1178, 2026-12-25)

- **증상:** 코스 공개 화면에 쓸 사진(`Run-SectionCourts.ps1 -Reveal`)에서 무도회장(F)의 거울 문만 네모난 덩어리로 뭉개지고, 세탁실(J)의 노란 목표 표시가 공중에 떠 있었다. 게임에서는 둘 다 멀쩡하다.
- **까닭:** ① 거울의 그림은 `Screen.width / 2`로 만드는데 창 없는 배치 모드의 화면은 아주 작다. ② 표시를 `SetActive(false)`로 껐지만 게임의 `Update`가 상태에 맞춰 매 장 다시 켠다.
- **이렇게 한다:** 화면 크기로 만드는 그림에는 크기를 정해 주는 자리를 둔다(`MiniGameMirrorGlass.Size`, 0이면 전처럼 화면의 절반). 사진에서 숨길 것은 게임이 건드리지 않는 `Renderer.forceRenderingOff`로 끈다.

## 230. 구간의 바깥은 볼 사람이 없다고 지은 것이라, 새로 트인 자리에서는 민무늬 판과 틈이 드러난다 (R1178, 2026-12-25, 그림으로 찾음)

- **증상:** 왕궁 성벽 위와 대연회장 끝 방의 창 밖에 다음 구간의 회색 판이 솟아 있었다. 왕궁 정면의 탑 옆, 문널 사이, 계단 밑으로는 하늘이 실금처럼 비쳤다.
- **까닭:** 구간은 안에서 보라고 지어 바깥 면이 민무늬이고, 판마다 뒤에 오는 구간이 달라 한 조합만 보면 놓친다. 속이 빈 껍데기 모델은 둥근 면과 평평한 면이 만나는 곳, 얇은 판의 가장자리에 틈이 남는다.
- **이렇게 한다:** 하늘이 보이는 곳을 새로 지으면 뒤에 올 수 있는 구간을 모두 세워 보고 본다. 가릴 것은 하늘 벽(`SectionCourtSky`)으로 가린다. 틈은 하늘만 자홍색으로 칠해 그리면 한눈에 보인다(Unity에서는 카메라의 배경을 단색으로).

## 231. 거울로 뒤집은 조각은 Unity에서만 속이 뒤집혀 보인다 (R1153, 2026-12-24, 사본 Unity에서 확인)

- **증상:** 룩 성벽길에서 난간이 열린 끝의 돌이 껍질 없이 속만 보이고 가장자리에 톱니 같은 구멍이 난다. Unity 밖에서 그린 미리보기에서는 멀쩡하다.
- **까닭:** 조각을 거울처럼 뒤집거나 음수로 늘이면 삼각형이 도는 방향도 뒤집힌다. Unity는 뒷면을 그리지 않는데, 미리보기는 앞뒤를 다 그려서 이것을 가렸다.
- **이렇게 한다:** 뒤집은 조각은 꼭짓점 순서도 뒤집거나, 뒤집지 말고 돌려서 놓는다. Unity 밖의 미리보기는 뒷면을 그리지 않게 하고 본다. 새 모델은 면의 방향과 법선이 어긋난 넓이를 세어 0인지 본다.
- **또 났다(R1154, 12-24):** 왕실 옷방의 미리보기 도구에는 이 규칙을 옮기지 않아서, 옷장 위와 기둥 머리 뒤의 뚫린 자리를 바깥 껍질의 뒷면이 가렸고 Unity 사진에서야 하늘이 보였다. Blender에서 그리는 미리보기는 카메라가 보는 뒷면만 투명하게 하고(재질에서 Geometry의 `Backfacing` × Light Path의 `Is Camera Ray`로 Transparent를 섞는다), 아무것도 없는 곳을 자홍으로 칠해 그 넓이를 잰다(`one_sided`와 `holes`, 커밋 `863b2d7f6`의 `ArtSource/PawnRush/RoyalWardrobe/join/show.py`).

## 232. 화면이 왜 좋아 보이는지 잴 때 속은 것 다섯 (R1153, 2026-12-25, 사본 Unity에서 확인)

- **"예전보다 좋아졌다"는 말한 사람이 실제로 하던 빌드와 견준다.** 처음에는 오늘 버전 안에서 조명을 끄고 켜 보고 답했다가 틀렸다. dy가 그동안 한 것은 끝난 빌드였고, 거기서는 하늘이 한 가지 색이었다. 끝난 빌드를 창 없이 에디터와 같은 자리에서 찍는 도구는 `Tools/BuildLook`이다([기준 화면 §1](GRAPHICS_LOOK.md)).

- **구역 조명이 들어오면 하늘빛이 약 0.6배가 된다.** `ZoneLight.AmbientScale = 1`은 "하늘빛 그대로"가 아니다. `ZoneLightMixer.Apply`가 장면 몫에만 `sceneGain`을 곱해, 구역 몫에는 장면의 하늘빛 세기(.8, 선형으로 .60)가 한 번 더 걸린다. 지금 맵들의 조명은 이 상태에서 맞춘 것이라 **믹서를 고치지 않는다.** 새 구역 조명은 숫자가 아니라 화면을 보고 맞춘다.
- **장면 파일의 빛은 게임의 빛이 아닐 수 있다.** 연습장은 장면 파일에 낮 빛이 있지만 게임에서는 `TutorialSunset`이 노을로 바꾼다. 장면 파일의 값으로 찍은 비교 사진은 처음부터 다시 찍었다. 견줄 화면은 Play에서 찍은 실제 사진과 먼저 맞춰 본다.
- **덮인 회색 상자의 재질을 바꾸면 모델이 치워진다.** 나이트 마구간은 회색 상자의 재질이 바뀐 것을 장치의 경고로 읽어 모델 대신 상자를 보여 준다(`KnightStablesDressing.Follow`). 맵 전체의 재질을 시험으로 갈아입힐 때는 그리기를 끈 렌더러(`enabled` · `forceRenderingOff`)를 건너뛴다. 금속과 광택을 그림으로 가진 재질은 그림을 남기고 `_Smoothness`만 바꾼다(그림까지 빼면 금이 형광 노랑이 된다).
- **실행마다 '지금'이 다른 맵이 있다.** 1-4(말이 뛰는 순간)와 3-2(반사)는 같은 조건도 실행마다 평균 밝기가 4 ~ 7 다르다. 같은 실행 안의 모습끼리만 견준다.

## 233. AI가 만든 조각을 규칙으로 이으면 이음매에 생기는 얼룩과 틈 (R1153, 2026-12-25, Unity 밖의 미리보기에서 확인)

- **돌에 묻은 검은 줄:** 색을 새 UV로 구우면 조각 사이의 빈 바탕이 검게 남는다. 가까이서는 안 보이지만 밉맵이 바탕을 섞어 멀리서 돌 가장자리마다 검은 줄이 된다. 빈 바탕을 가장 가까운 색으로 끝까지 채운다(`light.whole`).
- **평평한 돌의 비스듬한 그늘:** 노멀 그림은 구울 때의 모서리 노멀과 한 쌍이다. 모서리 노멀을 고치거나 부드럽게 하면 그림이 되돌려 주던 만큼이 그늘로 남는다. 노멀을 바꾸면 그림도 다시 풀어 쓴다(`light.told_anew`). 노멀 그림이 없는 먼 모델은 가까운 모델의 노멀이 아니라 **제 모양의 노멀**을 쓴다.
- **늘이면 노멀이 어긋난다:** 널빤지처럼 한 조각을 여러 크기로 늘여 쓰는 것은 면이 똑바로 보게 세워 두고 늘인다(`devices.straight`). 제 면에서 72도 넘게 돌아간 모서리 노멀은 면의 노멀로 바꾼다(`soup.settled`).
- **속이 비쳐 보인다:** 조각은 속이 빈 껍질이라, 단이 어긋나거나 카메라가 가까우면 틈으로 안이 보인다. 어두운 판만으로는 안 되는 자리에 그 돌의 색 한 점으로 칠한 단순한 속을 넣는다. 고치기 전후를 "안쪽 면이 보이는 화소의 비율"로 재면 놓치지 않는다(0.523 %에서 0.051 %).
- **톱니 모서리의 가는 검은 줄:** 텍스처의 점보다 얇은 삼각형은 구울 때 제 점을 하나도 받지 못한다. 빈 바탕을 "가장 가까운 점"으로 채우면 옆에 놓인 다른 돌의 모서리 색과 결을 빌려 와서, 모서리마다 머리카락 같은 줄이 된다. 그런 삼각형은 조각 위에서 이웃한 삼각형의 평균색과 평평한 결로 칠한다(`light.untold`).
- **가까운 모델과 먼 모델이 만나는 자리의 빈 돌:** 긴 벽을 여러 오브젝트로 나눌 때 삼각형을 중심점으로 나눠 담으면, 가까운 모델과 먼 모델에서 같은 돌의 조각이 서로 다른 오브젝트에 들어간다. 옆끼리 LOD가 다르면 그 조각이 빠져 뒤의 어두운 판이 보인다. 두 모델을 **같은 평면으로 자른다**(`export.pieces`). 한 가지 모델만 그리는 미리보기로는 보이지 않으니, 거리에 따라 섞어 그린 화면과 가까운 모델만 그린 화면을 견준다(어두운 판이 보이는 화소 687개에서 21개).
- **땅끼리 만나는 줄의 흰 점선:** 들판과 잔디 턱처럼 두 메시가 한 가장자리에서 만나면 **가장자리의 점이 똑같아야** 한다. 곡선 위에 점을 서로 다르게 찍으면 그 사이가 머리카락만큼 벌어져 하늘이 점선으로 비친다. 밑에 덧댄 띠로는 납작한 각도에서 가려지지 않는다(`land.Edges.rims`).
- **바위 토막을 이어 세울 때의 틈:** AI가 만든 바위의 옆 기둥은 앞뒤로 들쭉날쭉하다. 옆 토막보다 뒤에 선 끝 기둥은 앞으로 당기고(`cliff.forward`), 깊은 홈이 아랫단까지 내려오는 토막은 그 홈의 바닥에서 자르며, 줄의 끝에는 놓지 않는다. 토막 하나씩 따로 그려 보면(정면, 위) 어느 것이 문제인지 바로 보인다.

## 234. Claude 앱에서 바로 띄운 프로그램은 레지스트리의 따로 떼어 둔 사본을 읽는다 (R1153, 2026-12-25, dy의 PC에서 확인)

- **증상:** 같은 빌드인데 dy가 직접 켠 것과 AI가 켜 준 것의 품질 설정이 다르다. AI가 켜 준 판은 "중간"으로 그려져 그림자와 LOD가 한 단계 낮았다.
- **까닭:** 스토어 앱(MSIX) 안에서 시작한 프로그램은 레지스트리를 앱만의 사본으로 읽고 쓴다. `PlayerPrefs`(`cf.s2.*`)도 거기에 들어가, 예전 시험 때 남은 값이 그대로 쓰였다.
- **이렇게 한다:** 사용자가 할 판은 탐색기를 거쳐 켠다(`explorer.exe "<exe의 전체 경로>"`). 앱의 셸에서 바로 켠 판으로 화면이나 설정을 판단하지 않는다. 사용자의 설정값은 바꾸지 않는다.

## 235. Unity 6000.3.11f1로 만든 게임 빌드가 DirectX 12에서 경기 도중 꺼진다 (R1153, 2026-12-26, dy의 PC에서 확인)

- **증상:** 끝난 빌드(Release)가 경기 도중 말없이 닫힌다. 종료 코드는 `0xC0000005`, `Player.log`의 끝은 `Crash!!!`와 함수 이름이 없는 `UnityPlayer` 줄들이다. 룩 성벽길을 넣은 빌드를 봇 12명으로 여섯 번 돌렸더니, 화면을 찍으며 돌린 네 번은 출발하고 7 ~ 16초 만에 모두 꺼지고 찍지 않은 두 번은 끝까지 갔다. 찍지 않는다고 안전한 것은 아니다.
- **까닭:** 우리 코드가 아니라 엔진의 알려진 버그로 본다. Unity 6000.3의 이른 판으로 만든 Release 빌드가 DirectX 12에서 임시 메모리를 정리하다 죽는다(["Crash in Release builds in ScratchAllocator::ReleaseExcessScratch (#10698)"](https://discussions.unity.com/t/crash-in-release-builds-in-scratchallocator-releaseexcessscratch-10698/1737247)). Development 빌드에서는 나지 않는다고 보고돼 있어 에디터의 검사로는 걸리지 않고, [6000.3.15f1](https://unityreleases.com/releases/6000.3.15f1)에서 고쳤다고 한다. 우리 로그에는 함수 이름이 없으니, 같은 버그라는 판단은 조건이 모두 맞는다는 데서 온 것이다(Release이고 DirectX 12일 때만 꺼지고 DirectX 11에서는 멀쩡함). main을 포함해 이 버전으로 만든 모든 빌드가 해당한다.
- **당장 켜는 법:** 실행 인자 `-force-d3d11`. 빌드 폴더에 이 인자를 붙인 바로가기 "여기로 켜기 (DirectX 11)"를 넣는다. 느려지지 않는다(한 프레임 평균 9.17 ms, DirectX 12는 9.99 ms). `boot.config`에 `force-d3d11=1`이나 `force-d3d11=`을 적는 것은 듣지 않았다. 바로가기는 전체 경로를 담으므로 폴더를 옮기면 끊기고, exe를 직접 켜거나 게임이 스스로 다시 켜지면 DirectX 12로 뜬다.
- **오래가는 길 둘:** Unity를 6000.3.15f1 이상으로 올리거나, 프로젝트 설정의 Windows 그래픽 API 목록에서 Direct3D11을 맨 앞에 둔다. Steam에 내는 빌드 전에 하나는 필요하다. 둘 다 프로젝트 전체의 설정이라 dy와 박승규가 정한다.
- **시험하며 속은 것:** 카메라가 꺼진 채 돈 판은 그리기를 시험하지 못한다. `BotFilm`의 촬영 목록에 빈 시간이 있으면 그 사이에 카메라가 꺼지고 다시는 켜지지 않아, 사진은 0장인데 "6.65 ms, 안 꺼짐"이라는 좋은 숫자가 나왔다. 목록은 빈 시간 없이 잇는다. 화면을 읽어 오는 촬영이 이 버그를 몇 초 안에 불러내므로, 빌드가 안전한지는 **찍으면서** 돌려 보고 말한다.

## 236. 랩의 자동 점검에서 그려진 모습을 재면, 그 모습은 몸보다 한참 뒤의 것이다 (R1155, 2026-12-26, 클라우드의 랩에서 봄)

- **증상:** 손을 놓고 0.6초를 기다린 뒤 잰 팔이 아직 앞으로 뻗어 있었다. 몸(강체)의 팔은 이미 제자리였다. 느린 PC에서만 그랬다.
- **까닭:** 랩의 점검은 4배속으로 돈다. 그려진 뼈는 화면 한 장에 한 번(`LateUpdate`)만 몸을 따라가므로, 한 장이 오래 걸리면 게임 시간으로 0.5초 가까이 뒤에 있다.
- **이렇게 한다:** 그려진 것을 재는 점검은 `Time.timeScale = 1`, `Time.captureFramerate = 60`으로 바꾸고 재고, 끝나면 되돌린다(`GrabLook`). 물리만 재는 점검은 그대로 둔다. (231 ~ 235는 `develop`과 룩 성벽길 브랜치가 쓰는 번호라 건너뛰었다.)

## 237. 기물의 메시는 나타난 뒤 1초 안에 다른 메시로 바뀐다 (R1155, 2026-12-26, 클라우드의 랩에서 봄)

- **증상:** 기물이 처음 나올 때 메시마다 한 번 재 두게 한 값(장갑의 크기, 몸의 겉면)을, 첫 붙잡기 도중에 다시 재고 있었다. 같은 장면을 두 번 녹화하면 한 번은 폰이 각져 보이고 한 번은 매끈했다.
- **까닭:** `GameCharacters`가 1초마다 새로 나온 기물을 찾아 메시를 매끈한 사본("… (smooth)")으로 바꾼다. 꼭짓점은 같아도 다른 `Mesh`라서, 메시로 찾는 표에는 없는 것이 된다.
- **이렇게 한다:** 메시마다 재 두는 것은 `sharedMesh`가 바뀌었는지를 쓰기 전에 늘 보고 미리 잰다(`RagdollVisualSync.ReadyGrips`). 기물을 녹화하거나 찍을 때는 먼저 `GameCharacters.Again`이나 `SweepSkinned`를 부른다.

## 238. "닿았는가"만 재는 점검은 팔이 네 배로 늘어난 그림도 통과시킨다 (R1155, 2026-12-26, dy가 영상을 보고 거절)

- **증상:** 붙잡은 장갑과 적의 몸 사이가 36가지 짝 모두 0 cm라서 다 됐다고 보고 영상을 보냈는데, 팔이 막대기처럼 늘어나 있어 dy가 "기괴하게"라고 했다.
- **까닭:** 고치려던 수 하나(틈)만 재고, 그 수를 맞추느라 망가질 수 있는 것(팔 길이)은 재지 않았다. 그림은 몇 짝만 봤다.
- **이렇게 한다:** 모습을 고치면 그 대가로 바뀐 것도 함께 잰다(`GrabLook`이 이제 팔 길이를 1.2배까지만 봐 준다). 보내기 전에 여섯 기물의 장면을 눈으로 본다.

## 239. 맵에 등을 새로 걸 때: 세기가 되돌아가고, 폰이 하얗게 타고, 바닥에 그림자 모양이 찍힌다 (R1154, 2026-12-26, dy PC의 Unity에서 찍은 사진으로 찾음)

- **증상:** ① 코드로 바꾼 등의 세기가 다음 장면에 처음 값으로 돌아간다. ② "방만 비추는 등"(rendering layer)인데 폰도 하얗게 탄다. ③ 등의 `shadowResolution`을 코드에서 넣으면 오류가 난다. ④ 반짝이는 바닥에 샹들리에 그림자의 딱딱한 모양이 찍힌다.
- **까닭:** ① `GfxMapLights`가 구간이 지어질 때의 세기로 매번 되돌린다. ② 폰의 셰이더는 등의 rendering layer를 보지 않고 모든 등을 받는다. ③ URP에서는 스크립트로 넣을 수 없는 값이다. ④ 넓게 번지는 반짝임이 그 등의 그림자로 잘린다.
- **이렇게 한다:** ① 등 이름 끝에 `(JY-gfx)`를 붙이고 세기를 스스로 정한다. ② 등은 폰에게 알맞은 세기로 걸고, 방의 셰이더에서 그만큼 되돌려 곱한다(`RoyalWardrobeLighting.closetPieces`). ③ 값을 넣어 둔 프리팹에서 등을 만든다(`SharpLamp`). ④ 넓은 반짝임은 그림자가 없는 등에만 준다. 나머지 함정은 [옷방 PLAN §2](../../ArtSource/PawnRush/RoyalWardrobe/PLAN.md).

## 240. 셰이더를 고친 뒤 유니티를 처음 열면 그 물건이 몇 분 동안 안 보인다: 조건 하나가 컴파일을 열다섯 배 늘렸다 (R1154, 2026-12-26, dy PC에서 잼)

- **증상:** 옷방 셰이더를 처음 쓰는 PC에서 방이 몇 분 동안 비어 보이고, 빌드는 셰이더 하나에 5분을 쓴다. 이미 한 번 연 PC에서는 `Library`에 남아 있어서 모른다.
- **까닭:** DirectX 11 컴파일러(`d3dcompiler_47`)는 같은 조건(`if (coatMask > 0)`)이 한 줄로 여러 번 이어지면 그 사이의 코드를 나누고 합치는 데 시간을 다 쓴다. 옷방 셰이더는 한 꼴에 56초였고, 결과가 같은 조건 하나를 빼니 3.6초가 되었다. 명령어 수는 거의 같아서 크기를 봐서는 알 수 없다.
- **이렇게 한다:** 셰이더를 크게 고치면 시간을 잰다. `ArtSource/PawnRush/RoyalWardrobe/join/shader_flat.py`가 한 꼴을 한 장으로 펴고, `join/pc/shader_time.ps1`이 유니티 없이 여러 꼴을 한꺼번에 잰다(1분 안). 10초가 넘으면 `--without`으로 한 부분씩 빼 보며 까닭을 찾는다. 값이 0이면 어차피 아무 일도 안 하는 식에는 조건을 붙이지 않는다.

## 241. 바닥 데칼이 그 위에 선 폰 · 동물 몸에도 비친다 — 데칼 상자가 바닥 위 0.6 m까지 솟아 있었다 (R1121, 12-22)

- **증상:** 폰 러쉬 맵의 금빛 길 안내 화살표가 그 위에 선 폰 다리와 악어 · 게 몸에 노랗게 칠해짐.
- **까닭:** URP `DecalProjector`는 상자 안의 모든 표면을 칠한다. 화살표 상자는 깊이 1.2 m에 가운데가 바닥이라 폰 허리 가까이까지 들어갔다.
- **이렇게 한다:** 상자를 길의 선 위 0.04 m · 아래 0.3 m로 얇게 하고, 비탈 · 계단에서는 상자를 비탈에 맞춰 눕힌다(`WayDecalBox`). 새 바닥 데칼도 이 값에서 시작한다. 선이 눈에 보이는 바닥보다 낮으면 화살표가 사라진다(주방 작업대는 모델이 회색 상자보다 높음) — `Tools/Run-WayDecals.ps1`로 잰다.
- **계단에서 조각날 때:** 얇은 상자라서 선이 디딤판과 몇 cm만 어긋나도 화살표가 잘린다. 선을 계단 앞뒤로 한 줄로 늘이지 말고 계단이 시작하고 끝나는 모서리에서 꺾는다. 순간 사진 몇 장으로는 안 걸리므로 검사는 화살표를 0.25 m씩 옮겨 가며 잰다.
- **데칼 레이어(Use Rendering Layers)를 쓰지 않은 까닭:** 게임 전체의 불투명 그리기가 렌더 타깃을 하나 더 쓰고 MSAA를 켜면 장면 전체의 깊이 · 노멀 선행 그리기가 붙는다. 모든 맵의 바닥에 전용 레이어를 줘야 하고, 레이어를 쓰지 않는 프로젝트 셰이더의 바닥에서는 화살표가 사라진다. URP 소스를 읽고 판단한 것이며 두 방법의 프레임을 재서 견주지는 않았다.

## 242. 매끈한 돌 벽의 이음매가 멀리서 밝은 점선으로 보인다 — 한 픽셀보다 얇은 베벨이 하늘을 비춘다 (R1121, 12-22)

- **증상:** 판을 맞댄 벽(동물원 못 둘레)의 이음매가 멀리서 끊긴 밝은 선. 그늘진 벽에서 더 잘 보인다.
- **까닭:** 베벨 면이 하늘을 거울처럼 비추는데 화면에서 한 픽셀보다 얇아 MSAA 표본에 드문드문 걸린다. URP Lit에는 이것을 누르는 기능이 없다(HDRP에는 Geometric Specular AA가 있음). 먼 모델을 Decimate로 줄이면 베벨이 벽에 직각인 좁은 옆면으로 뭉개져 더 밝아진다.
- **이렇게 한다:** 매끈함이 높고 베벨이 있는 돌 재질은 `ChessFight/Lit Steady`를 쓴다(값은 URP Lit 그대로). 먼 모델의 벽 판은 베벨을 빼고 상자로 만든다(`rm_lighten.py` `_panels()`). 셰이더는 면이 부드럽게 도는 베벨만 잡고 뭉개진 옆면은 못 잡으므로 둘 다 필요하다.
- **가려내는 법:** 재질 색을 검정으로 바꿔 찍는다. 이음매만 밝게 남으면 반사, 같이 까매지면 틈이나 색이다. 재질을 바꿔 찍을 때는 그 벽에 정말 걸렸는지 재질 이름을 로그로 확인한다(이번에 다른 가지만 바꾼 채 결과를 읽을 뻔함).

## 243. HLSL에서 `pass`는 변수 이름으로 못 쓴다 — C# 컴파일은 통과하고 Unity에서만 깨진다 (R1120, 12-22)

- **증상:** 셰이더의 지역 변수를 `pass`로 지었더니 셰이더 컴파일만 실패했다. `Test-NetworkCompile`은 셰이더를 보지 않아 통과한다.
- **이렇게 한다:** `pass` · `technique` · `sample` · `line` · `point` 같은 HLSL 예약어를 피한다(`went`, `line_`). 셰이더를 고치면 Unity 사본에서 한 번 돌리고 로그의 셰이더 오류까지 본다.

## 244. 규칙 테스트는 다 통과했는데 집게가 폰을 한 번도 못 봤다 — 맵 상수의 엉덩이 높이가 진짜 폰과 달랐다 (R1123, 12-22)

- **증상:** 세공실 집게가 진짜 폰 앞에서 가만히 있었다. 세공실의 `HipsUp`은 1 m(빛 타기에 쓰는 값)인데 서 있는 게임 폰의 엉덩이(`FollowTarget`)는 바닥에서 0.25 m라, 폰이 바닥 밑에 있는 것으로 계산됐다.
- **이렇게 한다:** 폰을 찾거나 잡는 장치는 `RagdollPawn` 프리팹을 세운 Play 검사까지 돌린다. 엉덩이 높이는 0.25 m로 본다(`PawnHips`).
- **같이 나온 것:** 단계의 시작 시각을 들고 있는 장치는 시계가 뒤로 뛰면(시험의 F12 끄기) 그 단계에 멈춰 있다. 시작 시각이 지금보다 한참 뒤면 처음 상태로 돌린다(`RawStoneClaw.Wake`).

## 245. "그림자만"으로 덮은 회색 유리가 다시 그려져 모델 거울을 가렸다 — 맵 공용 조명이 매 프레임 그림자를 끈다 (R1123, 12-22)

- **증상:** 거울 모델의 재질을 바꿔도 화면이 픽셀까지 그대로였다. 보이던 것은 회색상자 `JW mirror glass`였다.
- **원인:** `Dressing`의 `covers`는 조각을 `ShadowsOnly`로 숨긴다. `GfxMapLights`(`ClearGlass`)는 유리 조각의 `shadowCastingMode`를 매 프레임 `Off`로 써서 다시 보이게 한다.
- **이렇게 한다:** 유리 재질 회색 조각은 `covers`가 아니라 `off`(렌더러 끔)에 넣는다. 세공실 검사의 `covered grey pieces stay hidden`이 되살아난 조각을 찾는다. 공용 코드와 다른 맵은 확인도 수정도 안 했다.
- **빨리 가리는 법:** 의심되는 면마다 다른 단색 재질을 칠해 한 장 찍는다.

## 246. 천수방정식 물의 부피가 저절로 변했다 — 벽과 재배치 (R1123 세공실, R1120 연못, 12-22)

- **증상:** 세공실 물통의 물이 초당 약 0.05 m³씩 늘었다. 얼음 연못은 1분에 47 m³가 줄어 수면이 1.06 cm 낮아졌다.
- **원인 1(벽):** 벽 너머 두 번째 칸을 첫 칸의 복사로 채워 벽 양쪽이 대칭이 아니었다.
- **이렇게 한다:** 두 번째 칸도 거울로 비춘다(`JW_WaterSWE.compute`의 `Beyond`: `q2 = Mirror(Load(c - dir))`). 고친 뒤 1분 넘게 0.001 m³ 안. `IP_PondSWE.compute`도 같이 고쳤다(연못에서 이 몫은 1분에 +4.5 m³).
- **원인 2(연못의 재배치):** 톱 띠가 갈라질 때는 물이 천천히 흘러드는데, 다시 얼 때는 `Reseat`이 그만큼의 물을 한 번에 지웠다(1분에 약 -51 m³). `ReseatSum`이 달라진 총량을 먼저 세고 `Reseat`이 연못 전체에 고르게 돌려준다.
- **빨리 가리는 법:** 부피를 10초마다 재고 원인 후보를 하나씩만 고쳐 비교한다. 연못은 벽만 고쳤을 때 거의 그대로였다. 쉬는 물 8초로는 안 드러났다(-0.015 m³), 장치가 도는 1분을 재야 한다(`Run-RoyalIcePondEffects.ps1 -Water`).

## 247. 셰이더가 0으로 나눈 픽셀 하나를 블룸이 화면만 한 흰 덩어리로 번지게 했다 — 다른 맵까지 따라갔다 (R1120 · R1121, 12-23)

- **증상:** 얼음 연못과 동물원에서 화면 일부가 하얗게 터진다. 덩어리 안에 검은 점선이 보인다. 동물원은 연못을 지나온 뒤에만 나온다.
- **원인:** `normalize(cross(ddy(p), ddx(p)))`에서 외적이 0인 픽셀이 NaN이 된다. 블룸은 NaN을 65472배 밝기로 읽는다. 실시간 반사 프로브에 찍힌 NaN은 프로브를 다시 놓을 때까지 남아, 씬을 둔 채 맵을 바꾸면 다음 맵의 매끈한 면에 비친다.
- **이렇게 한다:** 길이가 0에 가까우면 보는 방향을 쓴다(`IP_SlideCover.shader`의 `FaceOf`).
- **깨진 픽셀 없이도 같은 일이 난다(R1229, 12-31, 킹 왕명):** 점 조명을 칼끝 같은 면 위에 두면 거리의 제곱에 반비례하는 밝기에 끝이 없어, 그 면의 한 점이 약 6만 배가 되고 블룸이 화면을 하얗게 덮는다. 스킬의 점 조명은 어느 면에서도 0.5 m 넘게 떨어뜨린다. `Tools/Run-SwordThirdFilm.ps1`의 `report.txt`가 장면마다 깨진 픽셀 수와 가장 밝은 값을 적는다.
- **보는 방향과 마주 보는 면도 그렇다(R1028, 2027-01-01, 궁극기의 밤하늘 돔):** `abs(dot(normalize(n), normalize(v)))`는 반올림으로 1을 아주 조금 넘을 수 있고, 그러면 `pow(1 - facing, k)`가 음수의 거듭제곱이라 NaN이다. 카메라를 한가운데에 둔 공에서는 어디서나 그럴 수 있다. `lerp(1, NaN, 0)`도 NaN이라 그 기능을 꺼 둔 재질도 깨진다. `saturate()`로 감싼다(`SkillGlow.shader`). 어느 물체인지는 그 자리를 지나는 렌더러를 하나씩 끄고 다시 세면 바로 나온다.
- **빨리 가리는 법:** 8비트 사진에는 NaN과 1 넘는 밝기가 안 찍힌다. `Tools/Run-PawnRushGlare.ps1`로 블룸 앞 화면을 읽고, 앞 맵에서 넘어온 것은 `-Walk -KeepProbes`로 본다.

## 248. 클립이 움직이지 않는 뼈에 코드가 회전을 더하면 프레임마다 쌓인다 (R1121, 2026-12-25, 사본 Unity에서 확인)

- **증상:** 코끼리에 허리 · 어깨 회전을 더했더니 몇 초 만에 몸이 접혔다. 같은 코드를 Unity 밖의 시험대에서 돌리면 멀쩡하다.
- **원인:** Unity는 FBX를 가져올 때 값이 변하지 않는 곡선을 지운다. 그 뼈는 Animator가 매 프레임 써 주지 않으므로, 코드가 더한 회전이 지난 프레임의 회전 위에 또 얹힌다.
- **이렇게 한다:** 코드가 회전을 더하는 뼈는 클립을 얹기 전에 처음 자세로 되돌린다(`ElephantMotion.added`).
- **빨리 가리는 법:** 시험대도 클립에 곡선이 있는 뼈만 쓰게 한다(`animals/elephant/bench`, `CURVES=1`이 곡선 없는 뼈를 적는다).

## 249. 상대를 끄는 폰이 초당 15번 떨렸다 — 앵커의 가속 쪽으로 몸을 기울이는 규칙이 끄는 힘과 맞물렸다 (R1155, 2026-12-26, 클라우드 물리에서 확인)

- **증상:** 붙잡은 상대를 끌고 가는 동안 잡은 쪽의 골반이 3 ~ 5도 폭으로 초당 14 ~ 16번 떨렸다. 혼자 달릴 때는 없다. 멈춘 그림으로는 안 보이고 영상에서만 보인다.
- **원인:** `LeanIntoAcceleration`은 이동 앵커가 빨라지는 쪽으로 몸을 기울인다. 붙잡고 있으면 앵커와 골반 사이의 거리가 곧 끄는 힘이라, 몸이 기울면 거리가 바뀌고, 앵커가 다시 빨라지고 느려지고, 몸이 또 기운다.
- **이렇게 한다:** 붙잡기 안(`InHold`)에서는 그 가속을 0으로 본다. 떨림이 0.15 ~ 0.44도로 줄었다. 앵커의 움직임으로 몸을 움직이는 규칙을 새로 넣을 때는 짐이 달린 폰에서도 본다.
- **빨리 가리는 법:** 골반 각도에서 0.2초 평균을 뺀 나머지의 크기(rms)와 주기를 잰다. 달리는 걸음은 초당 3 ~ 4번이고, 10번이 넘으면 떨림이다.

## 250. 방장이 아닌 화면에서 머리를 잡힌 상대의 짝을 놓쳤다 — 인형에는 "누구를 잡았나"가 오지 않는다 (R1155, 2026-12-26, 클라우드에서 확인)

- **증상:** 머리를 잡혀 매달린 기물을 남의 화면이 그릴 때 잡은 손이 허공에 있거나, 두 기물의 짝이 매 순간 바뀌었다. 몸을 계산하는 PC에서는 멀쩡하다.
- **원인:** 스냅샷에는 손이 무엇을 쥐었다는 것만 있고 누구인지는 없다. 인형은 손바닥에서 가까운 몸을 찾아 짝을 정하는데(`NearestHeld`), 그 거리는 뼈의 가운데까지다. 넘어져 매달린 기물은 손바닥에서 가장 가까운 뼈까지가 0.88 m나 됐고, 전의 한계(0.55 m)를 넘었다.
- **이렇게 한다:** 상대가 15도 넘게 기울면 한계를 0.95 m까지 넓히고(`RagdollPawn.GripReach`), 한번 정한 짝은 다른 몸이 0.2 m 넘게 더 가까울 때만 바꾼다(`GripKept` · `GripNearer`). 인형이 거리로 무엇을 알아낼 때는 서 있는 자세만이 아니라 넘어져 매달린 자세로도 잰다.
- **빨리 가리는 법:** 점검 `GrabLook`은 두 화면을 함께 잰다. 한쪽에서만 손이 뜨면 짝을 놓친 것이다.

## 251. 그림이 없는 벽 판정 앞에서 카메라가 폰 뒤통수에 붙는다 (R1127 ⑦, 2026-12-26, 사용자 영상 · 유니티 밖의 계산으로 찾음)

- **증상:** 미니게임을 끝내고 팀 문을 지나 다음 코스로 가는 순간, 카메라가 6 m 뒤에서 폰 뒤통수까지 한 프레임에 당겨졌다(사용자 "카메라가 급격히 줌 인되는 버그가 있어"). 화면에는 막는 것이 아무것도 없다.
- **까닭:** 따라가는 카메라는 **판정**을 보고 멈춘다. 그것이 그려지는지는 모른다. ① 팀 문의 통로를 꽉 채운 `Team barrier`는 상대 팀만 막는 안 보이는 상자인데, 크기가 벽(긴 두 변이 3 m 이상)이라 자기 팀 폰 뒤에서도 벽으로 쳤다. ② R1178에서 미니게임 방의 그림을 끄고 구간 끝의 공간을 대신 세웠는데, 방의 앞벽 판정(`Palace entry …`)은 그 자리에 남았다. 도개교 방(R502의 새 모델은 앞이 트여 있다)도 같은 꼴이었다. 절 165 ⑥(12-22)부터 안 그려지는 벽도 벽으로 치므로 둘 다 카메라를 당겼다.
- **이렇게 한다:** 폰만 막고 그림이 없는 판정에는 `CameraSeeThrough`를 붙인다. **방의 그림을 끄거나 다른 모델로 바꿀 때는 남은 판정이 어디에 서 있는지 함께 본다.** 거꾸로 판정보다 안쪽으로 나온 큰 돌 모델은 껍데기(`CameraShells`)를 갖게 한다(구간 끝의 공간은 배치의 `solid`). 프리팹 둘이 만나는 자리는 `Tools/Run-SectionCourts.ps1 -Camera`로 잰다. 규칙은 [카메라 4-5절 · 6절](../Player/CAMERA_FOLLOW.md).

## 252. Blender에서 마지막에 놓은 물체의 자리가 FBX에 안 적힌다 (R1127 ⑦, 2026-12-26, 카메라가 걸리는 자리를 좇다 찾음)

- **증상:** 초상화 회랑에 들어서는 문 앞의 빈 바닥에서 카메라가 당겨졌다. 그 자리에 판자 더미 하나가 놓여 있었다. `pg_g5_spare_boards.fbx`의 두 더미 가운데 동쪽 것에 자리가 안 적혀, 109 m 떨어진 창고 대신 회랑의 원점(입구)에 그려진 것이다.
- **까닭:** Blender는 물체의 `matrix_world`를 다음 갱신 때 계산한다. 물체를 놓자마자 `matrix_world`를 읽어 저장하면(`pg_kit.py`의 `export`) 마지막에 놓은 것은 아직 단위 행렬이다.
- **이렇게 한다:** 내보내기에서 자리를 읽기 전에 `bpy.context.view_layer.update()`를 부른다. 다시 내보낼 수 없을 때는 FBX에서 그 노드의 `Lcl Translation` · `Lcl Rotation`만 고쳐 넣어도 된다(이번에 그렇게 했고 나머지는 한 바이트도 같다). 모델을 넣은 뒤에는 맵의 **원점**에 길 잃은 물체가 없는지 본다.

## 253. 창 없는 Unity(배치 모드)에서는 OnGUI가 불리지 않아 IMGUI 화면을 못 찍는다 (R1193, 2026-12-26, dy PC에서 확인)

- **증상:** 말풍선처럼 `OnGUI`로 그리는 것을 `-batchmode` 점검에서 찍으면 빈 그림만 나온다(게임 화면 창이 없어 그리는 때가 오지 않는다). 대신 UI Toolkit의 `IMGUIContainer`에 넣어 보면 Unity 6은 "IMGUIContainer cannot be used in a runtime panel."을 되풀이하고 그리지 않는다.
- **이렇게 한다:** 점검 안에서 엔진의 안쪽 함수로 그리는 때를 직접 연다(`VoiceCheck.Paint`: `GUIUtility.BeginContainer`, `GUIClip.Internal_PushParentClip`을 리플렉션으로). 화면 크기는 640x480이라 실제 게임보다 말풍선이 크고 빽빽하게 보인다. 함수가 없어지면 오류 줄이 "there is:" 뒤에 있는 이름들을 적는다. 게임 코드에는 쓰지 않는다.
- **빨리 가리는 법:** 그림이 배경색뿐이면 먼저 `OnGUI`가 불렸는지 센다.

## 254. 방장의 컴퓨터가 느릴수록 붙잡은 손이 느리게 미끄러졌다 — 화면은 한 장에 한 번 말하고, 물리는 한 걸음에 한 번만 들었다 (R1155, 2026-12-26, 클라우드 물리에서 확인)

- **증상:** 머리를 잡혔던 쪽이 일어설 때 두 머리가 겹쳐 있는 시간이 1초에 144장이면 0.5초, 60장이면 0.7초, 30장이면 1.3초였다. 60장으로만 재던 동안에는 드러나지 않았다.
- **원인:** 그림(`LateUpdate`)이 "손이 여기 있다"고 깃발을 세우면, 물리(`FixedUpdate`, 1초에 120걸음)가 정해진 빠르기 × 한 걸음만큼 옮기고 깃발을 내렸다. 그래서 그림 한 장에 한 걸음만 움직였고, 30장에서는 정해 둔 빠르기의 4분의 1이었다.
- **이렇게 한다:** 그림이 한 말은 그 장면이 이어지는 동안 유효하다. 깃발 대신 남은 시간을 둔다(`gripSlides += Time.deltaTime`, 물리는 한 걸음마다 `dt`씩 쓴다). 그림이 물리에 무언가를 시킬 때는 깃발 하나로 넘기지 않는다.
- **빨리 가리는 법:** 같은 장면을 `Time.captureFramerate` 30, 60, 144로 돌려 같은 값이 나오는지 본다. 60장에서 맞춘 값은 절반의 빠르기로 맞춰졌을 수 있다.

## 255. 버둥대던 상대의 손이 잡은 쪽을 쳐서 둘 다 쓰러졌다 — 두 손이 저마다 "여기를 잡고 있다"고 알려 나중 것이 이겼다 (R1155, 2026-12-26, 회의의 플레이 기록과 클라우드 물리에서 확인)

- **증상:** 붙잡기 스무 번에 한 번, 잡힌 쪽이 좌클릭을 누르는 순간 두 기물이 "캐릭터 충돌"로 같이 쓰러지며 풀렸다. 사람이 만든 장면(가만히, 걷기, 달리기, 점프, 맞돌기에 연타 천 번)으로는 한 번도 나오지 않았다.
- **원인:** 붙잡기에서는 한 손이 무게를 지고 다른 손은 얹혀만 있다. 그런데 두 손이 걸음마다 `NotifyHeld`로 "이 부위를 잡고 있다"고 알리고, 나중에 도는 오른손의 말이 남았다. 둘이 비스듬히 만나면 그 오른손이 상대의 손을 쥐고 있을 때가 많고(클릭 520번 가운데 93번), 클릭의 힘(`StruggleClick`, 무거운 몸을 흔들 만큼의 힘)이 가벼운 손 하나에 다 실렸다. 손은 초속 17 ~ 30 m로 날아가고 몸은 가만히 있었다.
- **이렇게 한다:** 붙잡힌 부위는 무게를 지는 손이 정한다(`HeldPart`). 처음에는 "붙잡기 안에서는 서로 부딪쳐도 쓰러지지 않는다"는 예외로 가렸지만, 까닭을 고치니 필요 없어서 지웠다. 힘을 어느 몸에 줄지를 남이 알려 준 값으로 정할 때는, 그 몸의 무게가 힘에 맞는지 본다.
- **빨리 가리는 법:** 만든 입력으로는 안 나오는 일은 사람이 누른 키로 찾는다. 플레이 기록의 입력(1초 20번)을 랩의 두 폰에게 그대로 다시 눌러 주고, 쓰러진 까닭과 부딪친 부위와 빠르기를 적게 한다.

## 256. 쓰러졌다 일어나던 기물이 바닥에 붙어 있었다 — 손은 가장 가까운 것을 잡고, 누운 폰에게 가장 가까운 것은 바닥이다 (R1155, 2026-12-27, 회의의 플레이 기록과 클라우드 물리에서 확인)

- **증상:** 잡기 키를 누른 채 일어나면 키를 놓을 때까지 누워 있었다. 상태는 `Active`인데 골반은 28 ~ 100도 기울어 있다. 넘어진 채 끌려가던 쪽이 누르면 끌던 쪽이 그 자리에 멈췄고, 사람이 누른 키를 다시 눌러 본 붙잡기의 열다섯 번에 한 번은 아예 상대를 잡지 못했다(1,476번 가운데 96번, 고친 뒤 1번).
- **원인:** `PawnHand.Tick`은 손 둘레의 충돌체 가운데 가장 가까운 것을 잡는다. 서 있으면 바닥이 손에 안 닿아서 몇 달 동안 아무도 몰랐다. 튜토리얼 봇이 "바닥을 잡고 멈춰" 버린 것(11-25)도 같은 까닭이었는데, 그때는 봇이 키를 누르는 거리만 줄였다.
- **이렇게 한다:** 제가 딛고 있는 바닥의 윗면은 후보에서 뺀다(`RagdollPawn.OwnFloor`). 바닥에 놓인 손잡이와 매달린 가장자리는 잡혀야 하므로 "낮은 것은 모두 뺀다"로 하지 않는다. 봇이 이상하게 멈추면 봇의 숫자를 고치기 전에, 사람이 같은 키를 눌러도 그런지 본다.
- **빨리 가리는 법:** 붙잡기가 헛나간 것 같으면 그 순간 손이 무엇을 쥐고 있었는지부터 적는다(`HeldCollider`). 플레이 기록에는 상태와 누른 키가 있으니, 잡기 키가 눌린 채 `Active`인데 골반이 낮은 시간을 센다.

## 257. 벽을 타기 시작한 기물이 뒤에 선 사람을 쳐서 둘 다 쓰러졌다 — 물리에서 뺀 몸도 한 걸음에 옮기면 그 빠르기로 때린다 (R1155, 2026-12-27, 클라우드 물리에서 확인)

- **증상:** 벽으로 달려가 타기 시작하는 순간, 바로 뒤(1.2 m 안)에 붙어 선 사람과 둘 다 "캐릭터 충돌"로 쓰러졌다(여섯 기물의 짝으로 108번 가운데 84번). 뒤에 아무도 없으면 멀쩡해서 몇 달 동안 아무도 몰랐다.
- **원인:** 등반은 몸 열한 개를 모두 kinematic으로 바꾸고 자세를 직접 놓는다. 달려온 몸은 30도쯤 숙어 있고 벽 자세는 똑바로라서, 머리가 물리 한 걸음(1/120초) 만에 반 미터를 갔다. `MovePosition`으로 옮긴 몸은 그 거리를 걸음으로 나눈 빠르기로 다른 몸을 민다: 초속 60 m다.
- **안 된 것:** 부딪친 빠르기를 따로 재서 세게 친 것만 가려내려 했다. 방금 kinematic이 된 몸의 `Collision.relativeVelocity`는 한 걸음 늦게 오고 도는 빠르기까지 섞여 있어, 108번 가운데 49번이 그대로 쓰러졌다.
- **이렇게 한다:** 자세를 놓는 코드는 지금 몸이 있는 자리에서 새 자세까지 짧게 이어 준다(`climbTook`, 0.25초). 벽의 자리가 아니라 **붙은 순간의 세계 자리**에서 이어야 머리가 벽 속으로 잠깐 들어가지 않는다. 움직이는 벽이면 그 자리도 벽과 함께 옮긴다(`RideWall`).
- **빨리 가리는 법:** 몸을 직접 놓는 동작(등반, 밧줄, 갈고리)을 만들면 바로 뒤와 옆에 사람을 세워 놓고 시작해 본다. 첫 걸음에 몸마다 옮겨 간 거리 ÷ 걸음 시간을 적으면 바로 보인다.

## 258. 편집기 코드는 클라우드에서 컴파일되지 않아, 이름 하나가 `develop`을 받은 모두의 Unity를 막는다 (R1192, 2026-12-27, PC의 Unity 점검에서 나옴)

- **증상:** `develop`을 받은 PC 사본에서 편집기 어셈블리가 컴파일되지 않아(CS0103 `VideoBitrateMode`) 배치 점검도 Play도 되지 않았다. 올린 뒤 50분 동안 그대로였다.
- **까닭:** `Tools/run-tests-linux.sh --compile`은 실행 코드만 본다. 편집기 코드(`*Editor/`)는 손으로 만든 대역으로 형만 맞춰 봤는데, 대역이 그 이름을 `UnityEditor.Media`에 두고 있었다(실제로는 `UnityEditor`).
- **이렇게 한다:** 편집기 코드에서 처음 쓰는 Unity 이름은 저장소에서 이미 Unity로 돌려 본 파일의 `using`과 쓰임을 그대로 따른다(영상은 `RookRampartPlayShots.Film.cs`). 편집기 코드를 바꿔 올렸으면 PC 사본에서 한 번 컴파일해 보기 전까지 다른 작업에 "받아도 된다"고 하지 않는다.

## 259. 방장이 보내는 "지난 시간"을 0.1초 단위로 보내면 빠른 장치는 크게 벌어진다 (R1194, 2026-12-26, 한 PC 온라인 점검에서 확인)

- **증상:** 초당 333°로 열리는 옷장 지붕 문이 참가자 화면에서 28° 달랐다. 떨어지는 샹들리에는 1 m까지 벌어질 수 있었다.
- **원인:** 0.1초의 반올림이 그대로 거리와 각도가 된다.
- **이렇게 한다:** 바이트를 늘리기 전에, 빠른 처음만 잘게(5 ~ 10 ms), 뒤는 거칠게 나눈다(`BanquetLooseChandeliers`, `RoyalWardrobeRules`). 뜻이 바뀌므로 프로토콜을 올린다.

## 260. 참가자 PC에서 그려진 폰의 빠르기를 물리 걸음 하나로 재면 0이나 두 배가 나온다 (R1194, 2026-12-26, 한 PC 온라인 점검에서 확인)

- **증상:** 참가자에게만 물보라와 착지 소리가 세거나 없고, 그물이 더 깊이 꺼졌다. 닿는 순간을 찾는 점프 패드는 아예 터지지 않았다.
- **원인:** 참가자의 폰은 소식과 소식 사이를 이어 그린 것이라 물리 걸음마다 고르게 움직이지 않고, 닿은 바로 그 순간의 자리에 놓이지도 않는다. `linearVelocity`는 늘 0이다.
- **이렇게 한다:** 0.03초 넘게 걸쳐 재고(`RoyalClockTowerNet`), 닿음 대신 그 뒤의 움직임(솟는 빠르기)으로도 찾는다(`JumpPadFx`).

## 261. 워크트리의 모델과 소리가 Git LFS 자리표시(132바이트)면 점검이 빈 맵에서 통과한다 (R1194, 2026-12-26, 겪음)

- **증상:** 온라인 점검에서 소리가 하나도 적히지 않고 모델이 없는데 오류도 없다.
- **원인:** 워크트리를 만들 때 LFS 파일을 받지 않으면 글 파일만 놓인다.
- **이렇게 한다:** `git lfs checkout`. `Run-SectionOnline.ps1`은 이제 자리표시가 있으면 시작하지 않는다.

## 262. 뒤따르는 점까지 공으로 비스듬히 쓸면, 방금 떠난 모서리에 스친다 (R1127 ⑦, 2026-12-27, PC의 Unity 점검에서 나와 유니티 밖의 계산으로 까닭을 찾음)

- **증상:** 코스 끝의 계단 네 칸을 달려 내려설 때, 어떤 때만(열두 번 가운데 여덟 번) 카메라가 한 프레임에 6 m에서 0.6 m로 붙었다. 같은 걸음을 되풀이하는 도구로는 한 번도 안 나왔다.
- **까닭:** 따라가는 카메라의 조준점은 달리는 폰보다 0.36 m쯤 뒤에 있다. 폰에서 거기까지 0.2 m 공을 비스듬히 쓸면, 폰의 가운데가 모서리를 0.2 m쯤 지난 한두 프레임에 공이 그 모서리를 스친다. 다리가 0에서 잘려 조준점이 폰 높이로 떨어지고, 거기서는 계단이 폰을 가려 다음 규칙이 카메라를 끝까지 당겼다. 걸음이 몇 mm만 달라도 스치거나 안 스친다.
- **짝이 되는 함정:** Unity의 쓸기(`SphereCast`)는 **출발할 때 이미 닿아 있는 판정을 세지 않는다**(거리 0으로만 돌려준다). 벽에서 0.2 m 안에 붙은 폰에서 어깨 쪽으로 쓸면 벽이 없는 것처럼 지나가 조준점이 벽 속에 놓였다.
- **이렇게 한다:** 몸에서 어떤 점까지 "길이 비었나"를 볼 때는 몸이 이미 차지한 쪽(위)으로 먼저 가고 그다음 옆이나 뒤로 간다. 출발부터 닿아 있을 수 있으면 가는 선을 함께 보낸다(`OrbitCamera.LegShare`). 스치는 것은 걸음마다 달라지므로, 재는 도구는 **빠르기를 조금씩 바꿔 수십 번** 걸린다. 자리만 바꾸면 같은 걸음이 되풀이될 수 있다.

## 263. 스타일에 건 `RenderTexture`는 되읽히지 않는다 (R1194, 2026-12-27, 시험 빌드의 플레이 로그에서 확인)

- **증상:** 이름 바꾸기로 들어갈 때 체스판 카드의 막대가 거의 다 찬 채 오래 멈춘다.
- **까닭:** `element.style.backgroundImage.value.renderTexture`는 `RenderTexture`를 걸어 둔 뒤에도 비어 있다(되읽기는 `Texture2D` · `Sprite` · `VectorImage`만 돌려준다). 이것으로 "걸렸나"를 물으면 늘 아니다. 12-26 시험 빌드의 플레이 로그에서 확인: PC 세 대에서 네 번 모두 `ready after`가 20.00 ~ 20.06초, 그동안 프레임은 정상. 포기 시간(20초)과 똑같다.
- **이렇게 한다:** 건 것을 필드에 기억해 견준다. 화면이 열리는 조건이 그림 하나에 달려 있으면 짧은 한도를 함께 둔다.

## 270. 시계로 도는 장치라도 "마지막에 한 일"을 PC가 기억하면 늦게 들어온 PC와 어긋난다 (R1194, 2026-12-26, 한 PC 온라인 점검에서 확인)

- **증상:** 쏘지 않는 룩 포탑의 포신이 PC마다 17.7° 다른 쪽을 봤다. 쏘는 때와 겨누는 곳은 같았다.
- **원인:** 마지막에 쏜 쪽을 필드에 적어 두고 썼다. 그 발을 못 본 PC(늦게 들어옴, 멀어서 멈춤)는 다른 값을 들고 있다.
- **이렇게 한다:** 지난 일도 시계와 판의 씨앗에서 다시 찾는다(`LibraryRookTurret.LastYaw`).

## 271. 참가자 PC에서는 소식이 끊기면 장애물 시계만 서고 `Time.time`은 계속 간다 (R1194, 2026-12-27, 코드 검토에서 찾음)

- **증상:** 소식이 0.3 ~ 4초 끊기는 동안 참가자에게서만 마구간 말의 콧소리가 0.2초마다 되풀이되고, 훈련 기사가 혼자 앞서가다 소식이 오면 최대 1.6 m 뒤로 튀고, 초상화 회랑의 문이 서 있는데 도는 소리가 이어졌다.
- **원인:** 참가자의 `ObstacleClock.Now`는 가장 새 소식에서 선다. '언제인가'를 장애물 시계로, '얼마나 쉬었나 · 얼마나 지났나'를 `Time.time`으로 재면 끊긴 동안 둘이 갈라진다. 방장과 혼자 할 때는 두 시계가 함께 가서 드러나지 않는다.
- **이렇게 한다:** 참가자의 그림과 소리는 장애물 시계 하나로 잰다(`TrainingKnight.Ridden`). 한 번만 나야 하는 것은 쉬는 시간이 아니라 차례의 번호를 기억한다(`KnightStablesSound.stallBeat`). 이어지는 소리는 소식이 0.25초 없으면 줄인다(`RevolvingDoor.Silent`). 밀린 소식은 한꺼번에 오므로 첫 말("방금 시작했다")에 맞춘 채 두지 않고 뒤의 말로 당긴다(`BanquetLooseChandeliers`).
- **`Time.time`으로 두고 시계를 따라가게 할 때는 소식을 읽기 전에 먼저 맞춘다:** 회선이 돌아온 프레임에는 시계가 뛰고 소식도 온다. 소식을 먼저 읽으면 뛴 만큼이 두 번 더해진다(옷장의 모자 상자가 0.24초 앞서감). `WardrobeDoors.GoByTheClock`처럼 시계와 제 시간의 차이가 바뀐 만큼을 `FixedUpdate`와 `ReadNet`의 맨 앞에서 옮긴다. 방장이 바뀔 때(`ObstacleClock.Cut`)의 뜀은 따르지 않는다.
- **"움직임이 0이 됐다"를 "다 와서 멈췄다"로 듣지 않는다:** 시계가 서도 움직임은 0이다. 회랑의 액자 틀이 먼 회선에서 28번 대신 36번 멈추는 소리를 냈다(`PortraitGallerySound.Racks`: 시계가 서거나 뛴 프레임은 세지 않는다). 방장의 시계도 물리 걸음마다 가므로 초당 120장 넘게 그리면 같은 프레임이 생긴다(코드로 봄).
- **"시작한 지 얼마"로 적힌 소식은 늦게 온 만큼 늦게 읽힌다:** 제때 온 다음 소식이 더 이른 때를 말하면 새 사건으로 잘못 안다. 금고실의 총 21발이 24번 들렸다(`VaultGuards.ReadNet`: 다음 것이 생길 수 없는 사이면 같은 사건이고, 가장 이른 때를 따른다).
- **방장이 바뀔 때:** 새 방장의 시계는 조용했던 만큼(길면 4초) 한 번에 뛴다. 지난 걸음부터 지금까지를 훑는 판정은 그 첫 걸음에 지난 길을 통째로 훑으므로, 참가자였다가 이어받은 첫 걸음만 건너뛴다(`VaultGuards.followed`). 새 방장이 자기 자리에서 이어 가면 떠난 때가 그만큼 뒤로 밀리는데, **세 번째 PC**는 시계가 먼저 뛰고 그 말은 0.07 ~ 0.16초 뒤에 받는다. 그 사이 앞으로 튀었다 돌아오므로 다음 말까지 그린 자리에서 기다린다(`TrainingKnight.held`). 시계가 뛴 만큼의 소리도 한 프레임에 몰아 내지 않는다.
- **빨리 가리는 법:** `Tools/Run-SectionOnline.ps1 -Far`(늦고 잃고 0.5초씩 끊기는 회선).

## 272. 매칭 모의: 가짜 Steam에서 빠뜨린 지연 하나가 답을 두 배로 만들고, 2만 명에서 좋던 고침이 15만 명에서 매칭을 무너뜨리고, 할 일이 없는 조건에서 잰 고침은 쓸모없어 보인다 (R1196, 2026-12-26, 모의로 찾음)

- **증상:** 처음 셈한 "한 지역 약 10만 명"이 반박 뒤 약 5만 명이 됐다. 2만 명에서 대기를 절반으로 줄이던 고침 묶음은 15만 명에서 넷 가운데 셋을 1분 넘게 기다리게 했다. 검색 답의 사람 수로 꽉 찬 방을 거르는 고침은 Steam이 그 수를 틀리게 준다고 놓자 매칭을 아예 멎게 했다. 다 고쳤다고 본 묶음은 친구 파티가 아주 많은 날 지금 코드보다 나빴다.
- **까닭:** ① 가짜 Steam의 다른 필터는 1초쯤 늦게 했으면서 빈자리 필터만 늘 지금 값으로 쳤다(이전 모의기 `Tools/MatchLoadSim`도 같다). ② "두 번 거절되면 자기 방"은 방이 이미 넘칠 때에도 방을 더 만드는데, 검색은 50개까지만 보여 주므로 새 방이 아무에게도 안 보였다. ③ 바깥에서 오는 값(필터의 결과, 방의 사람 수)이 틀릴 때 되돌아갈 길이 없었다. ④ 파티 크기를 한 가지 분포로만 돌렸다: "자리가 많은 방을 더 자주"는 4인 파티의 빈자리를 채울 혼자 온 사람을 흩는다.
- **거꾸로 좋은 고침을 버릴 뻔한 일도 있었다:** "사람마다 방의 다른 무리를 보게 하기"를 가짜 Steam이 방을 이미 섞어 주는 조건(`order=random`)에서만 돌려 "효과 없음"으로 적었다. 그 조건에서는 할 일이 없는 고침이었다. 결론과 같은 조건(`order=oldest`, 10만 명 이상)에서 다시 돌리니 효과가 가장 큰 고침이었다(이전 가정 15만 명: 절반(51 %)이 1분을 넘기던 것이, 열에 아홉의 대기 35초가 됐다). **"효과 없음"도 "해가 없음"도 그 고침이 실제로 몇 번 쓰였는지(횟수)를 함께 본 뒤에만 적는다.** 같은 고침의 "친구 파티가 많은 날에도 해가 없다"도 쓰일 일이 드문 2만 명으로만 잰 말이었다.
- **모의에서 좋던 고침 셋이 게임의 규칙을 깼다(마지막 검토가 찾음):** 고침을 넣은 사본을 저장소의 세션 시험(`Tools/Test-NetworkCore.ps1`, 279개)으로 돌려 보지 않고 있었다. 돌리니 꽉 찬 방 거르기가 1개(R1138), 다 찬 방의 이른 시작을 막는 한 줄이 29개를 떨어뜨렸고, 늦게 온 파티원 고침은 시험은 통과했지만 사용자가 정한 규칙(R644, 혼자 나간 사람만 나가고 파티와 방은 그대로)을 어겼다. 그것을 고치다가 이미 막았던 사건 하나를 다시 놓치기도 했다: 시험과 장면은 모두 통과했고, 그 사건 그대로를 다시 돌려서야 알았다. 그렇게 고친 모양도 또 틀렸다: 기다린 시간을 파티에 하나로 재서, 셋이 한 명씩 들어오면 방장이 이미 앉힌 파티까지 데리고 나갔다. **여러 사람을 보는 규칙은 시간을 사람마다 따로 재고, 둘짜리만이 아니라 셋이 따로따로 들어오는 장면으로도 시험한다.** 드문 일을 막는 고침이 두 번 넘게 틀리면 덧대지 말고 더 단순하게 다시 쓰거나 빼고, 먼저 기록으로 얼마나 나는지 본다.
- **씨앗이 고정된 난수를 게임에 옮기면 고침이 조용히 사라진다:** 모의의 무리 번호(`Improve.Dice`)는 늘 같은 차례로 나온다. 그대로 옮기면 모든 PC가 같은 무리를 보고, 오류도 나지 않는다. 게임에서는 `UnityEngine.Random`을 쓴다.
- **이렇게 한다:** 매칭 코드를 고치면 적은 인원 · 2만 명 · 한계 근처 · 친구 파티가 아주 많은 날 · 한 모드로 몰린 날을 모두 돌린다(`Tools/CapacitySim/runs/`의 다섯 목록). 적은 인원은 씨앗을 열 개 넘게. 모르는 Steam의 값은 나쁜 쪽에서도 돌린 뒤에 답을 말한다. 늦게 보이는 것을 하나 고쳤으면 같은 목록에서 거르는 다른 것(빈자리 · 방 데이터 · 방 문 닫힘)도 함께 늦춘다: 방 문만 0초로 남아 있어 한계가 2만 5천 명쯤 높게 나왔다(이전 가정에서 8만 4천 ~ 9만 3천 명 → 6만 ~ 6만 6천 명). Steam이 준 값으로 방을 거르는 고침에는 "모두 걸러졌으면 다음 한 번은 거르지 않기"를 함께 넣는다. 드문 사건 하나를 막는 고침도 2만 명에서 돌려 헛나가는 횟수를 센다: "파티원이 6초 넘게 명단에 없으면 방을 옮긴다"는 그 사건은 막았지만 멀쩡한 방까지 200번 넘게 버렸다(2만 명 네 판, 약 3,700경기에서. 빈틈 AB). 고친 사본은 저장소의 세션 시험 279개를 스위치 묶음마다 통과해야 하고(`Tools/CapacitySim/Test-Improve.ps1`), 고침을 다시 다듬었으면 그 고침이 막던 사건도 그대로 다시 돌린다. 자세한 것은 [수용 인원 연구](../Network/CAPACITY_STUDY.md) 3장 · 5-7 · 8-1.

## 273. 설정으로 껐다 켜는 그리기 효과를 직접 읽는 셰이더는 빌드에서만 어두워진다 (R1197, 2026-12-27, 시험 빌드에서 겪음)

- **증상:** 대계단의 새 벽과 양탄자가 빌드에서만 55 ~ 80 % 밝기로 어두웠다. 에디터의 사진과 점검은 모두 멀쩡했다. 금속과 하늘은 같았다.
- **원인:** PC 렌더러 에셋에는 SSAO가 켜져 있고, 게임이 시작할 때 설정(주변 그림자, 기본 끔)에 따라 끈다(`PipelineSettings.SetAmbientOcclusion`). 유니티는 에셋에 켜져 있는 효과의 "끔" 쪽 셰이더를 빌드에서 덜어 낸다. 그래서 꺼 두어도 `_SCREEN_SPACE_OCCLUSION` 쪽이 돌고, `SampleAmbientOcclusion`은 아무도 그리지 않은 그림을 읽는다.
- **이렇게 한다:** 셰이더에서 `GetScreenSpaceAmbientOcclusion(uv).indirectAmbientOcclusion`으로 묻는다(꺼져 있으면 1을 준다). 새 셰이더는 에디터의 사진만 믿지 말고 빌드에서도 찍어 견준다.

## 274. 자리의 빛은 빌드에서 무게가 바뀔 때만 다시 입혀진다 (R1197, 2026-12-27, 시험 빌드에서 겪음)

- **증상:** 대계단의 방마다 다른 빛이 빌드에서만 들어온 곳의 값에 멈춰 있었다(어디서 재도 0.913, 에디터는 0.88 ~ 1.09). 코스 시험에서 대계단 다음에 다른 코스를 바로 열면 해가 대계단의 쪽에 남아 있었다.
- **원인:** `ZoneLightMixer.Unchanged`는 자리들의 무게가 그대로면 빛을 다시 입히지 않는다. 에디터에서는 이 건너뛰기를 하지 않아 보이지 않는다. 해의 쪽도 해를 돌리는 자리가 남아 있을 때만 다시 쓴다.
- **이렇게 한다:** 한 자리 안에서 카메라를 따라 빛(`ZoneLight.Bounced`)이 바뀌는 곳은 `ZoneLight.Follows`를 켠다. 지금은 대계단만 켠다(`GameCourses.Look.RoomLight`). 켜지 않은 자리는 예전과 똑같이 섞인다. `Application.isEditor`로 갈라지는 코드를 쓸 때는 빌드 쪽을 따로 본다.

## 275. 구간의 그림을 통째로 바꾸면 빛 상자가 그 그림의 크기로 커져 옆 방이 하얗게 날아간다 (R1197, 2026-12-27, 사본 Unity에서 겪음)

- **증상:** 대계단에 새 그림을 얹자 옆 통로와 접견실이 하얗게 날아갔다. `SectionCourtCheck`는 그래도 모두 통과했다.
- **원인:** 2-1의 빛 상자(`ZoneLight`)는 그 구간에 그려지는 것들의 크기로 셈한다. 창밖에 놓인 새 그림의 부품까지 세어 상자가 옆 방까지 넘어갔다. 점검은 자리의 빛이 다 바뀌기 전에 사진을 찍어서 못 봤다.
- **이렇게 한다:** 자기 빛이 센 방은 상자를 예전 그림이나 정한 숫자로 잡는다(`GrandStairHallPicture.Lit`). 문 앞뒤의 밝기를 사진으로 볼 때는 `ZoneLight.Instant`를 켠다.

## 276. 점검을 돌리면 재질 파일 여섯과 로딩 목록이 바뀐다 (R1197, 2026-12-27, 사본 Unity에서 겪음)

- **증상:** 고치지 않은 파일이 변경점에 나온다. `SectionCourtCheck`는 `PR_Mid_CheckerMarble` · `PR_Mid_CreamFloor` · `PR_Mid_SlateFloor`, 코스 시험 열기(`CoursePrefabMenu.RunPlayBatch`)는 `KS_CastleStone` · `CT_Iron` · `IP_Ice`를 바꾸고, Unity를 열거나 빌드하면 `Resources/Loading/PawnRushCourse.txt`가 다시 써진다.
- **원인:** 실행 중의 코드가 복사본이 아니라 에셋인 재질의 값을 바꾸면 Unity가 저장한다.
- **이렇게 한다:** 커밋하기 전에 `git status`로 보고 그 파일들을 되돌린다(`git checkout -- <파일>`). 되돌리기 전에 정말 고친 것이 아닌지 본다.

## 277. 블렌더로 저장한 EXR의 머리글에 그 PC의 폴더 경로가 남는다 (R1197, 2026-12-27, 커밋하기 전에 찾음)

- **증상:** 넣으려던 EXR 일곱 장의 머리글에 `.blend` 파일의 전체 경로(윈도우 사용자 이름까지)와 만든 날짜가 들어 있었다. 그림으로 열어서는 보이지 않는다. 저장소는 공개다.
- **원인:** 블렌더는 저장할 때 `File` · `Date` 같은 기록을 머리글에 적는다.
- **이렇게 한다:** 굽기 전에 `scene.render.use_stamp_filename = False`(날짜는 `use_stamp_date`)로 둔다. 새 그림과 모델을 커밋하기 전에 `grep -a -l "Users" <파일들>`로 한 번 훑는다.

## 278. 창 없는 배치 모드와 Direct3D 12를 함께 쓰면 장치가 죽는다 (R1197, 2026-12-27, 사본 Unity에서 겪음)

- **증상:** `-batchmode`로 카메라를 직접 그리며 찍으면 얼마 뒤 `887A0006`(장치 멈춤)으로 끝난다. 같은 일을 Direct3D 11이나 창이 있는 Unity로 하면 멀쩡하다.
- **원인:** 화면에 내보내는 프레임이 없어 임시 메모리를 치우는 때가 어긋나는 것으로 보인다(짐작).
- **이렇게 한다:** 인자 `-d3d12-scratch-release-delay 100000`을 붙이거나 `-force-d3d11`로 찍는다. 235번(빌드가 경기 도중 꺼짐)에도 듣는지는 모른다.

## 279. 재질에 배열을 넣으면 그 셰이더 전체가 SRP 배처에서 빠진다 (R1197, 2026-12-27, 사본 Unity에서 잼)

- **증상:** 새 셰이더로 그리는 부품마다 준비 시간이 늘고, 프레임 디버거에 SRP 배처 밖으로 나온다.
- **원인:** `Material.SetVectorArray`의 값은 재질의 상수 묶음(`UnityPerMaterial`)에 들어갈 수 없다.
- **이렇게 한다:** 여러 재질이 함께 읽는 배열은 상수 버퍼 하나로 만들어 전역으로 건다(`Shader.SetGlobalConstantBuffer`, `Look3RoomBoxes`).

## 280. Unity가 켜지는 중에 `Tools/Test-Network*.ps1`을 돌리면 거짓으로 실패한다 (R1197, 2026-12-27, 겪음)

- **증상:** 고친 것이 없는데 시험의 컴파일이 파일을 못 찾는다며 실패한다. 다시 돌리면 통과한다.
- **원인:** 시험은 만든 실행 파일을 프로젝트의 `Temp/`에 두는데, Unity가 켜질 때 그 폴더를 비운다.
- **이렇게 한다:** 같은 폴더의 Unity가 다 켜진 뒤나 켜기 전에 돌린다. 다른 세션이 시험을 돌리는 중인 경우는 134번이다. `Test-NetworkCore.ps1`은 프로젝트 폴더에서 부른다(다른 폴더에서 부르면 `Strings.txt not found`로 실패한다).

## 281. 시험이 모두 통과해도 고침이 지켜지는 것은 아니다: 고침을 한 줄씩 되돌려 보니 서른여덟 곳에서 시험이 그대로 통과했다 (R1197, 2026-12-27, 시험으로 찾음)

- **증상:** 매칭 고침의 새 장면 57개가 모두 통과했다. 그런데 고침을 한 줄씩 일부러 되돌려 돌려 보니 서른여덟 곳에서 시험이 그대로 통과했다. 누가 그 줄을 지우거나 합치다 빠뜨려도 아무도 모른다는 뜻이다. 한 곳은 시험이 떨어지는 대신 끝없이 돌았다.
- **까닭:** ① 장면이 "된다"만 보고 "언제, 몇 번 만에"를 보지 않았다(쉼의 길이, 다시 두드리기까지의 시간, 잇달아 센 수가 0으로 돌아가는지). ② 겹겹이 막은 곳은 한 겹을 빼도 다른 겹이 막아 준다. ③ `while(…)`로 기다리는 장면은 고침이 깨지면 영원히 기다린다.
- **이렇게 한다:** 고침의 시험을 쓰면 **그 고침을 되돌려 시험이 떨어지는지 먼저 본다**(`MatchFixTests`의 `Mended`: 끈 채로는 옛 탈이 나고 켠 채로는 안 나야 통과). 통과해 버린 줄은 장면을 더하거나, 왜 탈이 없는지 따져 보고 넘어간다(겹친 조건은 함께 빼 본다). 기다리는 고리에는 횟수의 끝을 둔다(`Comes`).
- **시험이 그 빌드의 스위치에 기대지 않게 한다:** 새 값 둘이 `TestSwitch.InEveryBuild`를 따르게 되자, 제출하려고 그 스위치를 끄는 날 규칙 시험 2개와 세션 시험 3개가 떨어지고 고침을 켠 시험은 말없이 사라지게 돼 있었다. 시험이 시작할 때 스스로 정한다(`GameModes.FunOffered`, `MatchFixes.On`).
- **큰 모의가 그대로여도 딱 한 판 인원에서 따로 잰다:** 5만 명이 도는 모의의 대기 시간은 고침을 넣기 전후가 같았다. 그런데 열 명뿐인 판에서 한 명이 한 번만 막히거나 답 하나가 사라지면, 그 사람이 따로 연 방으로 아홉 명이 하나씩 옮겨 가 시작까지 17 ~ 26초이던 것이 150 ~ 189초가 되었다. 사람이 많으면 다른 사람이 자리를 채워 드러나지 않는다. **고침마다 "딱 한 판 인원, 한 명만 탈"인 장면을 시간까지 재서 넣는다**(`MatchFixTests`의 "ten players for one match …", "nine wait, and Steam does not answer …").
- **씨앗 마흔에서 본 차이는 새 씨앗으로 다시 본다:** 사람이 왔다가 뚝 끊기는 판의 못 잡힌 사람이 8.8명 → 13.1명으로 나빠 보였는데(이전 모의기, 씨앗 마흔) 새 씨앗 삼백에서는 10.9명 → 11.9명이었다(차이 1.0 ± 0.4). 네 명이 아니라 한 명이다. 거꾸로 씨앗 여든에서는 "가를 수 없다"고 적었던 것이 삼백에서는 작지만 진짜 차이로 드러났다: **차이가 작으면 판을 늘리고, 모르는 것을 "없다"고 적지 않는다.**

## 282. 지연을 줄이려다 되레 나빠지는 다섯 가지: 재생 지연만 줄이기, 내 몸만 앞당기기, 방장을 처음에만 다시 뽑기, 잡힌 몸만 세우기, 물리 단계의 시각을 찍기 (R1198, 2026-12-27, 모의와 코드로 찾음. 게임에는 아직 아무것도 넣지 않음)

- **증상(모의):** ① 재생 지연만 줄이면 50 ms 넘는 멈칫이 2 ~ 4배가 된다. ② 내 몸 그림만 앞당기면 "화면에서는 넘었는데 맞았다"가 새로 생긴다(왕복 100에서 도는 막대 100번에 35번). ③ 방장을 시작할 때만 회선으로 뽑으면 출발 5초 뒤의 `ElectLive`가 옛 규칙으로 절반 넘게 되돌린다. ④ 이어 그릴 때 "잡혔거나 넘어진 몸은 세운다"를 넣으면 10 cm 넘는 튐이 약 7배가 된다. ⑤ 스냅샷에 "마지막 물리 단계의 시각"을 찍으면 거꾸로 0 ~ 8.33 ms의 톱니가 새로 생긴다. 스냅샷에 담는 자세는 물리 단계의 자세가 아니라 Unity가 프레임 시각에 맞춰 섞은 자세라서(`RagdollPawn.cs`의 몸 보간), 지금처럼 보내는 순간의 시계를 찍는 것이 더 고르다.
- **까닭:** 지금 게임은 나 · 남 · 장애물 · 칼 · 소리를 모두 같은 방장 시각에 그리고, 재생 지연으로 멈칫을 막는다. 하나만 앞당기거나 하나만 세우면 그 하나가 나머지와 어긋난다. 방장을 정하는 순서도 여섯 자리(`ElectWaiting` · `StartNow` · `PublishWaitingSuccessors` · `PublishSuccessors` · `ElectLive` · `CheckStruggle`)가 같은 식을 쓴다는 약속 위에 있다.
- **이렇게 한다:** 지연을 줄이는 고침은 모든 것을 같은 만큼 옮기고(장애물 시각까지), 모자란 순간만 짧게 이어 그린다. 나쁜 회선에 걸리면 한 단계씩만 내린다(3단계에서 곧장 1단계로 내리면 긴 프레임이 잦은 방장에서 5 대 5의 이득이 29 → 4 ms로 사라진다). 단계가 바뀌면 센 횟수를 0으로 되돌리고 쉬는 시간은 단계마다 따로 센다(횟수를 안 비우면 같은 판에서 29 → 15 ms). 방장 고르는 식을 바꾸면 위의 여섯 자리와, 방장이 스스로 나갈 때 · 대기실에서 넘길 때 쓰는 순서표까지 한 커밋에서 함께 바꾼다(모두가 부르는 `HostElection`의 `Rank`와 `Worth`에서 바꾸면 한 번에 된다. 후보에 새 값을 더했으면 후보를 새로 만드는 `Alone` · `Heirs` · `LineHeirs` · `WaitingHeirs`에서도 그 값을 옮겨 담는다). 방장을 바꾸는 일은 출발 전에 끝낸다: 실제 경기 장면에는 출발 막대가 없어(170번) 출발한 뒤는 모두가 달리는 중이고, 회선 시험은 출발 5초 전에야 새로 시작해 멀쩡한 방장의 "지나감"도 출발 뒤에 나온다. 규칙은 [해외 지연 연구](../Network/GLOBAL_LATENCY_STUDY.md) 8.2 · 8.3.
- **모의로 견줄 때 속기 쉬운 것:** 같은 시드를 왕복 100 · 150 · 200에 쓰면 세 줄이 똑같이 나온다. 세 번 확인한 것이 아니라 한 번이다. 나라 사이를 흔들림 없는 고정 시간으로 놓은 모의에서 나온 "멈칫은 거리와 상관없다"는 결과가 아니라 전제다. 방법을 고를 때 쓴 시드로 이득을 적으면 좋게 나온다: 새 시드로 다시 돌린다. 이어 그리기의 이득은 방장 PC의 긴 프레임을 어떻게 놓느냐에 10 ~ 57 ms로 움직인다. 80초 판으로 재면 좋게 나온다: 나쁜 상태로 돌아가 쉬는 시간이 판이 길수록 늘어, 실제 한 판에 가까운 10분으로 다시 돌린다. 크기는 실제 기록으로 다시 잰 뒤에 말한다.

## 283. 봇의 길이 "끝"이라고 적힌 뒤에 몸이 되돌려지면, 그 뒤로는 아무도 그 봇을 몰지 않는다 (R1199, 12-27, 봇 측정에서 되살려 확인)

- **증상:** 세탁장(J 나이트의 길)에서 봇이 문까지 다 건넌 뒤 밀려 빨래통 위로 돌아오면, 2초마다 물에 빠지고 되돌아오기를 판이 끝날 때까지 되풀이했다.
- **원인:** `KnightStep`의 길이 문에서 `Done`이 되면 다시 켜지지 않았다. 그다음은 보통 길 셈이 맡는데, 그것은 빨래통 사이를 걸어서 건너려 한다. 게다가 이 되돌림은 장치가 직접 하는 순간이동이라 되살아난 횟수(`Respawns`)에도 안 세어져, 막힌 봇을 찾는 눈에 안 걸렸다.
- **이렇게 한다:** 장치 전용 도우미는 "끝"을 상태로 기억하지 말고 지금 서 있는 자리로 다시 묻는다. 장치가 스스로 되돌려 보내는 곳도 되돌림으로 센다(`PawnRushBotRunner.FallNet.cs`의 `DeviceReturns`).

## 284. 일꾼 스레드를 모두 쓰는 준비 작업은 배경에서 돌려도 화면을 멈춘다 (R1199, 12-27, 빌드에서 잼)

- **증상:** 독수리가 오기로 한 순간 PC마다 0.10 ~ 0.19초 멈춤(12-26). 벽 충돌체 굽기는 이미 배경 작업이었다.
- **원인:** 굽기가 일꾼 스레드를 **모두** 차지해, 그 프레임의 물리 · 스키닝 · 컬링이 빈 일꾼을 기다렸다. 그 뒤 독수리가 벽을 부수면 삼각형 6만 개짜리 모델을 주 스레드에서 한 번에 잘랐다(모델 하나에 35 ~ 109 ms).
- **이렇게 한다:** 경기 중에 도는 긴 `IJobParallelFor`는 일꾼 수를 묶는다(굽기는 둘, `CourseEagleWalls.BakeJob`). 메시 손질은 읽기와 쓰기만 주 스레드에서, 셈은 `Task`에서(`CourseEagleBreach.Cutter`). 같은 입력으로 옛 방법과 견줘 점 · 삼각형이 마지막 숫자까지 같은지 본다.

## 285. 셰이더가 URP의 패스를 `UsePass`로 빌리면 빌드에서만 분홍색이 된다 (R1120 · R1121, 2026-12-26, 빌드 시험에서 사용자가 봄 · 작은 시험 빌드로 확인)

- **증상:** 에디터와 시험 사본에서는 멀쩡한 동물원 · 얼음 연못의 대리석 · 돌 · 쇠 · 나무 난간 · 금 · 얼음이 빌드에서 모두 분홍색이었다. 오류 창도, 플레이 로그의 오류도 없다.
- **까닭:** `ChessFight/Lit Glint` · `Lit Steady`가 그림자 · 깊이 같은 여덟 패스를 `UsePass "Universal Render Pipeline/Lit/…"`로 빌렸다. 빌드는 이 프로젝트가 안 그리는 패스(GBuffer · Meta · Universal2D · XR)를 URP Lit에서 빼는데, **빠진 패스를 빌린 셰이더는 서브셰이더가 통째로 사라진다.** 남은 것이 없으니 `FallBack`의 분홍 셰이더로 그린다. 에디터는 빼지 않아서 아무 표시가 없다. 작은 시험 빌드에서 옛 두 셰이더의 재질 넷은 모두 자홍, 남는 패스 셋(그림자 · 깊이 · 법선)만 빌린 시험판과 아무것도 안 빌린 시험판, URP Lit은 멀쩡했다.
- **이렇게 한다:** URP 셰이더의 패스가 필요하면 `UsePass`가 아니라 그 패스의 글을 셰이더 안에 그대로 적는다(`HLSLPROGRAM`과 `#include`는 패키지 것을 쓴다). 지금 남는 패스만 빌리는 것도 하지 않는다. 설정이 바뀌면 그 패스도 빠질 수 있다. URP를 올릴 때는 `LitGlint.shader` · `LitSteady.shader`의 패스를 새 `Lit.shader`와 다시 맞춘다.
- **빨리 가리는 법:** `Assets`에서 `UsePass`를 찾는다(지금은 하나도 없다). 빌드 기록의 `All subshaders removed`는 빌린 패스를 아직 못 찾은 때에도 나와(URP의 Terrain Lit, 멀쩡했던 시험판) 그것만으로는 모른다. 빌드한 실행 파일로 본다. **새 셰이더를 만든 맵은 에디터 확인만으로 끝내지 말고 빌드에서 한 번 본다.**

## 286. Unity의 기본 공을 볼록 `MeshCollider`로 쓰면 일부만 남는다 (R1200, 2026-12-26, 빌드 시험의 로그로 찾음)

- **증상:** 로그에 `Couldn't create a Convex Mesh from source mesh, within the maximum polygons limit (256). The partial hull will be used. … Source mesh name: Sphere`. 게임은 돌아가지만 충돌체가 보이는 공과 다르다.
- **까닭:** 볼록 충돌체는 면이 256개까지다. 기본 공은 삼각형 768개라, Unity가 한도까지만 만든 "일부"를 쓴다.
- **이렇게 한다:** 찌그러뜨린 공이라 `SphereCollider`를 못 쓸 때는 충돌체용으로 면이 적은 공을 따로 만든다(`RoyalAlchemyLabBuilder.DomeHull`: 20각 × 8단, 면 160개, 부피는 진짜 공의 95%). 보이는 그림은 그대로 둔다. 옆면은 위아래 두 삼각형이 한 평면이면 면 하나로 센다.
- **빨리 가리는 법:** 로그나 Console에서 `Convex Mesh`를 찾는다. 줄에 적힌 이름이 `Sphere`면 기본 공이다. 어느 물체인지는 안 적히므로 코드에서 `convex = true`를 찾는다.

## 287. 자동 점검이 세워 놓은 폰이 상대를 못 붙잡는다 — 잡기 키를 한 번 뗄 때까지 손이 안 나간다 (R1155, 2026-12-27, 클라우드 물리로 확인)

- **증상:** 튜토리얼 자동 점검의 L7-2(달아나는 봇 붙잡기)와 B10이 돌릴 때마다 되다 안 되다 했다(11-25 R839, 12-24, 12-26, 12-27). 봇이 0.5 m 앞에 있고 잡기 키를 누르고 있는데 6초 내내 손이 아무것도 못 찾는다.
- **원인:** `RagdollPawn.Teleport`는 `climbGrabLatch`를 켠다. 되살아난 사람이 키를 누르고 있었다고 눈앞의 것을 바로 붙잡거나 타지 않게 하는 것이고, 키가 올라간 물리 스텝이 한 번 있어야 꺼진다. 점검은 플레이어를 세운 바로 그 프레임에 키를 눌렀다. 그 사이에 물리 스텝이 하나 끼면 되고 안 끼면 끝까지 안 된다. 그래서 컴퓨터의 빠르기에 따라 결과가 달랐다.
- **이렇게 한다:** 점검이나 시험 코드에서 폰을 `Teleport`(튜토리얼 점검의 `Put`도 같다)로 세운 뒤에는 잡기 키를 0.05초 넘게 뗐다가 누른다. 게임의 규칙은 일부러 만든 것이니 바꾸지 않는다.
- **빨리 가리는 법:** 손이 하나도 안 나가면(`PawnHand.HasReach`가 내내 거짓) 이 문제다. 손은 나가는데 못 잡으면 거리나 각도 문제다.
- **함께 배운 것:** 다이빙 태클 점검(`DiveTackle`)도 12-23부터 늘 실패했는데, 설정의 다이빙이 짧아진 뒤에도 상대를 예전 거리(5 m)에 세워 둔 탓이었다(지금은 2.1 m 앞까지 넘어뜨린다). **오래 실패하던 점검은 "전부터 그랬다"로 넘기지 말고 게임이 틀렸는지 점검이 틀렸는지 한 번은 가린다.**

## 288. 머리를 잡힌 채 일어서던 상대가 다시 넘어졌다 — 손은 몸이 펴지기를, 몸은 손이 내려가기를 기다렸다 (R1155, 2026-12-26, 클라우드 물리에서 확인)

- **증상:** 머리를 잡혀 넘어졌던 쪽이 걸어 나가 일어서다가, 36가지 짝 중 다섯에서 0.6초쯤 뒤에 다시 넘어졌다. 손을 바로 놓게 하면 반쯤 숙인 몸이 튀고, 손을 머리에 둔 채 기다리면 더 많이 넘어졌다(18가지).
- **원인:** 잡은 쪽의 손 높이는 정해져 있어서, 손이 머리를 쥐고 있는 한 상대의 가슴은 40도쯤 숙여진 채로 남는다. "상대가 다 서면 손을 내린다"는 조건은 그래서 이루어지지 않는다. 그 사이에 일어서는 동안만 주던 힘(`heldRising`)이 끝나 버렸다.
- **이렇게 한다:** 기다리지 않고 손이 겉면을 따라 머리에서 몸으로 내려가고, 그 일이 끝날 때까지 일어설 힘을 준다(`headOut`, 1.5초까지). 두 몸이 서로를 붙들고 있을 때는 "저쪽이 끝나면"이라는 조건을 쓰지 않는다.
- **빨리 가리는 법:** 36가지 짝을 모두 돌려, 일어선 뒤 2초 안에 골반이 다시 50도 넘게 기우는 짝을 센다. 짝 하나로는 안 드러났다.

## 289. 네이티브 DLL을 게임에 실을 때: 윈도우에 이름이 같은 옛 DLL이 있고, Unity 폴더의 mono.exe는 32비트다 (R1193, 2026-12-26, dy PC에서 확인)

- **증상:** ① 윈도우 11의 `System32`에 옛 `onnxruntime.dll`(1.17)이 있어서, 이름만으로 부르면 우리 것(1.28.2)이 아니라 그것이 걸릴 수 있다. ② 게임 밖에서 시험하려고 Unity 폴더의 `MonoBleedingEdge\bin\mono.exe`로 돌리면 64비트 DLL을 못 읽는다("not a 64-bit game").
- **이렇게 한다:** ① 딸린 DLL부터 전체 경로로 먼저 불러온다(`SpeechReader`: `LoadLibraryExW`, 플래그 8). 한글이 든 폴더는 짧은 이름(8.3)으로 바꿔 넘긴다. ② 게임 밖 시험은 64비트 .NET Framework로 컴파일해 돌린다(`Tests/Speech/SpeechCheck.cs`). 게임과 같은 64비트 Mono로는 창 없는 Unity 점검 `VoiceCheck -voicePieces`를 돌리거나, 빌드를 켜서 `Player.log`의 "말풍선: 음성 인식 준비됨"을 본다.
- **빨리 가리는 법:** 불러온 뒤 라이브러리가 말하는 판 번호를 견준다(`SpeechReader`는 "2.0.4"가 아니면 켜지 않는다. 구조체의 자리가 판마다 다르다).

## 290. 말소리에 정해진 문턱을 대면 작은 마이크에서는 말이 끊긴다 — 마이크마다 40 dB까지 다르다 (R1193, 2026-12-27, 회의에서 겪고 클라우드에서 잼)

- **증상:** 12-26 회의에서 어떤 사람은 목소리가 작고, 기물 목소리와 말풍선이 나왔다 안 나왔다 했다. 개발한 PC에서는 멀쩡했다.
- **원인:** "이보다 작으면 말이 아니다"라는 문턱이 정해진 숫자였다(`PieceEar`의 0.006 = -44 dB, 음성 감지의 -39 dB). 보통 마이크의 말소리는 -20 dB 안팎인데, 작은 마이크는 -45 dB까지 내려가 말의 센 곳만 문턱을 넘는다.
- **이렇게 한다:** 소리를 재거나 고르기 전에 먼저 그 사람의 평소 크기로 맞춘다(`MicLevel`). 새로 소리를 듣는 코드는 맞춘 크기(`SteamVoice.Gain`)를 곱한 뒤의 소리에 문턱을 댄다.
- **조심할 것:** 한순간의 크기를 따라가면(보통의 자동 음량) 속삭임과 비명이 같아져 말풍선의 뾰족한 테두리와 기물 목소리의 세기가 사라진다. 평소 크기만 천천히 배운다. 치직거림까지 키우면 음성 감지가 저절로 열리니 말이 없을 때의 소리로 키우는 한도를 잡는다.
- **빨리 가리는 법:** 경기 뒤 `Player.log`의 "음성 정리" 줄 끝 "내 마이크 평소 n dB". 시험할 때는 윈도우의 마이크 볼륨을 10쯤으로 낮춰 본다.

## 291. 독수리에 매달려 가던 사람이 튕겨 나갔다 — 벽 타기는 손이 비어 있는지도, 무엇에 실려 가는지도 묻지 않았다 (R1155, 2026-12-27, 회의의 기록에서 찾아 클라우드 물리로 되살림)

- **증상:** 12-26 회의의 판에서 낙오자를 나르는 독수리에 매달린 사람이 얼음 연못의 출구에서 52 m/s로 튕겨 나가 체크포인트로 되돌려졌다. 옆에 다른 사람이 붙어 있어 둘의 충돌로 보였다(R1199에서 720번 견줘도 못 찾은 까닭).
- **원인:** 벽 타기(`UpdateClimb`)는 손이 닿지 않아도 **잡기 키와 앞의 벽**만 있으면 시작한다. 독수리에 매달린 사람은 대개 키를 계속 누르고 있어서, 벽 옆을 지나는 순간 타기 시작했다. 벽 타기는 몸을 물리에서 빼고(kinematic) 제자리에 붙들고, 독수리의 비행은 닻을 계속 끌고 간다. 매달릴 자리에서 1 m쯤 멀어졌다가 떨어져 나올 때 그 거리가 한꺼번에 빠르기가 된다. 네 판의 기록에서 세 번 있었고(2.0 ~ 3.5초 동안 벽을 탐), 키를 떼고 매달린 사람에게는 한 번도 없었다.
- **이렇게 한다:** 폰을 밖에서 나르는 것(`RagdollPawn.Fly`)이 도는 동안에는 폰이 스스로 무엇을 붙잡거나 타기 시작하지 못하게 한다(`CarriedOff` → `handsFull`). 새로 나르는 장치를 만들 때는 `Fly`로 나르면 저절로 지켜진다. 몸을 직접 옮기는 장치라면 `MiniGameHooks.HandsFull`과 같은 길로 손을 묶는다.
- **빨리 가리는 법:** 경기 기록의 `fl`에서 256(실려 감)과 64(벽 탐)가 함께 켜진 순간을 찾는다. 이제는 둘이 함께 켜지면 안 된다. 자동 점검은 `-ragdollOnly GrabCarried`.
- **까닭을 찾을 때 배운 것:** 튕긴 순간의 옆 사람보다, **그 앞 몇 초 동안 그 사람이 무엇을 누르고 있었고 몸이 무슨 상태였는지**를 먼저 본다. 같은 상태가 다른 판에도 있는지 세어 보니(셋 다 벽 탐 + 실려 감) 바로 드러났다.

## 292. 봇의 길 지도는 사람이 한 번 연 문짝을 영영 벽으로 볼 수 있다 (R1152, 2026-12-27, 회의 기록에서 찾아 시험으로 확인)

- **증상:** 옷방의 옷장 갈림길에서 봇 넷이 100초 넘게 서 있었다. 혼자 돌린 시험에서는 한 번도 안 나왔다.
- **원인:** 봇의 길은 그 순간의 바닥과 벽을 다시 살펴 막힌 조각을 뺀다. 옷장의 천장 문은 누가 밀어 열면 열린 채로 걸리는데, 열린 문짝이 옆 조각들의 길을 가로막는 "벽"으로 셈해져 옷장 길이 모두 닫혔다. 앞에 사람이 지나간 판에서만 나온다.
- **이렇게 한다:** 몸으로 밀면 비켜나는 것(문짝 · 커튼)은 벽으로 치지 않는다(`RouteCourse.LetsBy`). 새 문이나 밀어 여는 장치를 만들면 "누가 이미 열어 둔 상태"에서도 봇을 한 판 돌려 본다.

## 293. 목표로 똑바로 걷기만 하는 봇 도우미는 턱 하나에 끝없이 매달린다: 막힘 풀기는 도우미가 모는 동안 꺼져 있다 (R1152, 2026-12-27, 회의 기록에서 찾아 시험으로 확인)

- **증상:** 팀 미니게임 방에서 봇이 0.4 m 단 턱이나 옆 종탑의 벽에 대고 30초에서 판 끝까지 달렸다. 종탑 방은 팀 모두가 종 위에 서야 하므로 한 명이 그러면 그 팀은 방을 못 깬다.
- **원인:** 방의 도우미(`MgGoTo`)는 목표로 똑바로만 걷는다. 넘어지거나 던져져 뜻밖의 자리에서 다시 시작하면 그 사이에 무엇이 있는지 모른다. 게다가 도우미가 모는 동안은 `b.Waiting`이라 막힘 풀기(`UnstickStep`)가 일부러 쉰다.
- **이렇게 한다:** 도우미가 걷게 할 때는 "나아가고 있나"를 함께 본다(`WorkWalk`: 0.8초에 0.45 m를 못 가면 바닥을 살펴 돌아가거나 뛰어오른다). 시험은 제자리에서 시작한 판만 보지 말고, 넘어뜨리고 던지는 판에서도 돌린다. 그 전의 시험은 봇끼리 방에서 싸우지 않아 이 잘못이 거의 안 보였다.
- **도우미는 공중에서도 몬다:** 턱을 뛰어오른 순간 도우미가 "땅에 없으니 쉰다"며 입력을 손대지 않자, 그 밑에 깔려 있던 코스 길잡이의 입력(자기 문 쪽)이 그대로 나가 뛴 자리로 되돌아왔다. 상대 편으로 건너가던 봇 열여덟 가운데 다섯이 그래서 못 건넜다. 입력을 받은 도우미는 그 프레임의 입력을 끝까지 자기가 정한다.
- **도우미가 손을 떼는 자리를 하나씩 세어 본다:** 자기 편 단을 벗어나면 방의 도우미가 모두 쉬어서, 팀이 아직 일하는데 가운데 통로로 던져진 봇이 문 사이의 벽을 18초 밀었다. 시험에서는 봇을 그 자리에 옮겨 놓고 본다(고치기 전 20초 넘게 벽, 고친 뒤 4초 안에 일터로).

## 294. 구멍을 여러 번 뚫는 모델은 조각이 끝없이 불어날 수 있다: 삼각형 32개가 구멍 일흔한 번에 388만 개 (R1152, 2026-12-27, 시험 게임이 메모리 8.5 GB를 먹고 꺼져서 찾음)

- **증상:** 왕궁 주방(2-5)에서 봇 여덟이 한꺼번에 독수리를 타자 게임이 메모리 1.4 GB → 8.5 GB를 먹고 꺼졌다. 화면 · 로그에는 오류가 없다. main의 R1200(자르기를 다른 스레드로 옮긴 `CourseEagleCut`)에서도 세 씨앗 가운데 둘이 꺼지고 하나가 2.1 GB였다. 한두 마리로는 잘 안 보인다.
- **원인:** 벽 그림을 자를 때 구멍에 들어가지도 않고 구멍 면의 연장선만 지나는 삼각형까지 면마다 잘라 새 삼각형으로 바꿨다. 다음 구멍(0.1 m 앞)이 그 조각들을 또 잘라 두 배, 네 배로 불었다. "너무 큰 모델은 자르지 않는다"는 검사(60,000개)는 줄을 설 때만 보아서, 이미 줄 선 것은 그대로 잘랐다.
- **이렇게 한다:** ① 구멍 안에 들어간 부분이 없으면 원래 삼각형을 그대로 둔다. ② 3 cm보다 얇게 걸친 것은 자르지 않고, 큰 쪽을 따라 통째로 두거나 통째로 뺀다. ③ 바뀐 것이 없으면 새 그림을 만들지 않는다. 고친 뒤 삼각형 32개짜리 벽에 구멍 160번 = 2,025개, 48,000개짜리 = 31,589개(그전 셈 35,613개). 같은 세 씨앗의 게임 메모리는 1.3 ~ 1.5 GB에서 더 늘지 않았다.
- **재는 법:** 자르기처럼 결과를 다시 입력으로 쓰는 셈은 한 번이 아니라 백 번 되풀이해 크기가 어떻게 자라는지 본다. 게임을 길게 돌릴 때는 메모리도 함께 적는다.

## 295. 바닥에 놓는 그림을 충돌체에 맞추면 충돌체 없는 카펫 밑에 깔린다 (R1211, 2026-12-27, 사용자가 카펫 위에서 봄 · 38개 맵을 재서 확인)

- **증상:** 스킬 표시가 맨바닥에서는 보이고 카펫 · 체스판 · 덧댄 포장 위에서는 통째로 사라진다. 오류는 없다. 회색 상자 단계에서는 멀쩡하다가 맵에 그림을 입힌 뒤에 생긴다.
- **까닭:** 맵의 카펫은 밟는 높이를 바꾸지 않으려고 충돌체 없이 2 ~ 8 cm(옷방 망토는 20 cm까지) 높게 그린다. `Raycast`로 잰 바닥에 1.5 ~ 10 cm 띄운 표시는 그보다 낮다. 표시를 더 띄우면 맨바닥에서 떠 보이고 폰의 발을 덮는다.
- **이렇게 한다:** 높이를 올리지 말고 `SkillFloor.cginc`를 쓴다([EFFECTS R1211](../Skills/EFFECTS.md)). 깊이만 앞당기는 것으로 끝내면 발과 상자까지 뚫고 나오므로 픽셀 단계의 확인을 빼지 않는다.
- **빨리 가리는 법:** `Tools/Run-SkillFloors.ps1 -Maps <맵>`. `marks_maps.txt`에 전과 후의 보이는 비율이 나온다.

## 296. 한 Unity에서 맵을 차례로 여는 배치 검사는 메모리가 쌓여 PC 전체를 멈출 수 있다 (R1211, 2026-12-27, 이 PC에서 잼)

- **증상:** 38개 맵을 이어서 짓는 검사가 열 몇 번째 맵에서 13.5 GB를 쥐었고 PC의 남은 메모리가 0.8 GB로 떨어졌다. 엉뚱하게 Bash가 `fork` 오류로 먼저 알렸다. 사용자의 Unity와 다른 세션의 검사까지 함께 꺼질 뻔했다.
- **까닭:** 맵을 지워도 텍스처 · 메시는 `Resources.UnloadUnusedAssets`를 부르기 전까지 남는다. 배치 모드에서는 장면이 바뀌지 않아 저절로 비워지지 않는다.
- **이렇게 한다:** 맵 하나가 끝날 때마다 `Resources.UnloadUnusedAssets()`를 기다리고 `GC.Collect()`를 부른다. 그래도 3 GB를 넘으면 남은 맵을 적어 두고 끝낸 뒤 새 Unity로 잇는다(`SkillFloorScan` · `Run-SkillFloors.ps1`이 그렇게 한다). 고친 뒤에는 맵 여덟 개를 이어 지어도 0.9 ~ 1.9 GB였다. 사용자의 Unity와 다른 프로그램이 이미 많이 쓰고 있으면 이만큼도 모자랄 수 있으니 남은 메모리를 보고 시작한다.
- **빨리 가리는 법:** 로그에 맵마다 `Profiler.GetTotalReservedMemoryLong()`을 한 줄씩 남긴다. 맵 수에 따라 늘기만 하면 이것이다.

## 297. 이름으로만 "바닥"을 가리면 되살아나는 자리의 바닥이 부서진다: 같은 구멍으로 열두 번 떨어짐 (R1152, 2026-12-28, 봇 시험에서 찾음)

- **증상:** 대연회장(2-4)에서 한 봇이 되살아나자마자 떨어지기를 열두 번(다른 판에서 열일곱 번) 되풀이했다. 되살아나는 자리인 촛대 들보에 구멍이 나 있었다. 사람이어도 똑같이 떨어진다.
- **원인:** 독수리의 부수기(`CourseEagleBreach`)는 "바닥은 부수지 않는다"를 물체 이름의 말(`floor` · `deck` · `ledge` · `bridge` …)로만 가렸다. 촛대 들보의 이름에는 그 말이 없다. 실제 부수기 코드를 되살아나는 자리 옆에서 하나씩 풀어 보니 맵 서른두 개의 1,406곳 가운데 863곳에서 바닥이 사라졌다.
- **이렇게 한다:** 이름이 아니라 쓰임으로 가린다. 되살아나는 자리(`Checkpoint.RespawnPosition` · `CourseCheckpoint.SpotWorld`)의 바닥은 둘레 0.8 m를 남기고, 데리러 오는 독수리는 `CourseFloor`가 붙은 얇은 판을 부수지 않는다. 무엇을 부수거나 끄거나 옮기는 장치를 새로 만들 때는 "이 자리로 누가 되살아나나"를 함께 묻는다.
- **빨리 가리는 법:** 봇 한 명의 떨어짐이 한자리에서 되풀이되면 길보다 바닥을 먼저 본다. 바닥 밑의 콜라이더가 꺼져 있고 자식에 "(eagle breach)"가 있으면 독수리가 부순 것이다.

## 298. 할 일을 "처음 있는 사람 수"로만 나누면, 하나씩 늦게 온 팀은 남은 일을 아무도 안 한다 (R1152, 2026-12-28, 한 판 전체를 돌린 기록에서 찾아 시험으로 되살림)

- **증상:** 세탁장(J)에서 백팀 여섯이 닫힌 문 앞에 서서 시간이 다 되었다. 옆길의 말 셋이 그대로 남아 있었다. 방만 따로 돌린 시험에서는 한 번도 안 나왔다.
- **원인:** 봇마다 길 하나를 맡기는 셈이 "지금 길 위에 몇 명 있나"만 보고 **무엇이 이미 끝났나**를 안 봤다. 여섯이 한꺼번에 들어오면 길마다 하나씩이라 맞는다. 한 판에서는 1분에 걸쳐 하나씩 들어와, 앞의 봇이 일을 마치고 떠난 길을 뒤의 봇이 또 걷는다.
- **이렇게 한다:** ① 맡길 일은 남은 일에서 고른다(게임이 아는 "잡힌 말"을 읽는다). ② 다 한 봇도 남은 일이 있으면 되돌아간다. ③ 어디에 놓이든(문 앞, 문 사이 통로, 입구로 되돌려짐) 이끄는 코드가 있어야 한다. 한 군데라도 비면 거기서 선다. ④ 기다리는 봇은 지나갈 봇에게 자리를 비킨다. 안 그러면 되돌아가는 봇과 기다리는 봇이 서로를 끝없이 기다린다.
- **시험하는 법:** 방 시험은 셋을 더 돌린다: 하나씩 1분에 걸쳐 들어오기, 둘뿐인 팀, 모두가 문 앞에 가 있는 채로 시작하기. 벽을 차례로 오르는 것처럼 줄을 서는 장치도 같은 셈이다: "자리가 비기를 기다리는 봇"과 "차례를 기다리는 봇"이 서로의 자리를 막지 않는지 본다(옷방의 벽 앞에서 둘이 28초). 서는 자리가 여럿이면 누가 먼저 왔는지도 센다(얼음 연못의 해자 앞에서는 첫 자리에 막 온 봇이 번번이 먼저 타서 가운데 자리의 봇이 37초를 서 있었고, 집무실의 순번판 앞에서는 셈하는 차례가 앞인 봇이 번번이 먼저 뛰었다).
- **함께 미는 일도 같다:** 자기 자리로 돌아가는 봇이 동료의 일을 거꾸로 밀지 않는지 본다. 쇠살문 누각의 손잡이는 둘이 앞으로, 둘이 뒤로 밀어 25초를 서 있었다. 돌고 있는 것 안에 들어와 있으면 맡은 자리가 아니라 바로 앞의 것을 민다.

## 299. PowerShell 7에서 띄운 Windows PowerShell 5.1은 `Get-FileHash`를 못 찾는다 (R1193, 2026-12-28, dy PC에서 확인)

- **증상:** `Tools/*.ps1`을 탐색기나 5.1 창에서 켜면 되는데, AI 세션이나 PowerShell 7 창에서 `powershell.exe -File …`로 켜면 "Get-FileHash 용어가 … 인식되지 않습니다"로 멈춘다.
- **원인:** 7의 모듈 경로(`PSModulePath`)를 5.1이 물려받아, 5.1에 맞지 않는 모듈을 먼저 찾는다. 모듈 안의 스크립트 함수(`Get-FileHash` 등)만 그렇고, `Test-Path`나 `Copy-Item` 같은 것은 된다.
- **이렇게 한다:** 도구 스크립트에서는 그런 함수 대신 .NET을 바로 쓴다(`Get-SpeechFiles.ps1`의 `Test-Good`: `[Security.Cryptography.SHA256]::Create()`).

## 300. 지친 봇이 코앞에 서서 다시 붙잡지 않았다 — "다 왔다"고 여기는 거리가 손이 닿는 거리보다 멀었다 (R1155, 2026-12-28, Unity 점검에서 찾고 클라우드 물리로 확인)

- **증상:** 튜토리얼 7-3(붙잡힌 뒤 버둥대서 빠져나오기)에서 가만히 있으면, 봇이 붙잡고 있다가 지쳐서 놓은 뒤 0.56 m 앞에 잡기 키를 누른 채 서서 끝까지 다시 붙잡지 않았다. 붙잡아 줄 봇이 없으면 과제가 끝나지 않고, 처음 하는 튜토리얼은 건너뛸 수 없다. 붙잡고 있어도 지치지 않던 때에는 봇이 놓는 일이 없어서 드러나지 않았다.
- **원인:** 봇은 골반 사이가 0.6 m 안이면 다 왔다고 보고 걷기를 멈췄는데, 서서 내민 손은 0.55 m쯤까지만 닿는다. 걸어 들어오던 힘이 남아 있을 때만 잡혔다. 같은 봇에 둘이 더 있었다: 벽이나 턱을 타고 오른 뒤에는 잡기 키를 한 번 뗄 때까지 아무것도 안 잡히고(287), 똑바로 걷기만 해서 등반 벽 뒤로 밀려가면 돌아오지 못했다.
- **이렇게 한다:** 붙잡으려는 봇은 몸이 닿을 때까지(0.3 m) 천천히 더 걷는다. 지치면 1.4 m까지 물러섰다가 다시 온다. 키를 0.8초 눌러도 손에 아무것도 없으면 잠깐 뗐다 누른다. 6초 동안 1 m도 못 나아가면 제자리로 옮긴다(`TutorialBots`의 `Hunt` · `Lost`).
- **빨리 가리는 법:** 플레이어를 가만히 세워 두고 붙잡힌 횟수와 가장 긴 틈을 센다(40초에 고치기 전 2 ~ 4번 · 21 ~ 29초, 고친 뒤 7 ~ 9번 · 3초 안). 튜토리얼 점검의 B11이 두 번째로 붙잡는지를 본다. 붙잡기의 규칙을 바꾸면 "붙잡는 쪽이 놓는 일"을 모르는 곳(튜토리얼, 연습장, 봇)이 없는지 모두 찾아본다.
- **점검도 속을 수 있다:** 7-2의 추격이 진짜로 끌고 밀게 되자 봇이 등반 벽 틈으로 빠져나갔는데, 점검은 플레이어만 제자리로 옮겼다. 봇도 함께 옮긴다.

## 301. 빌드에서 경기 화면(IMGUI)의 글자가 정한 색보다 어둡게 나왔다 — 에디터에서는 그렇지 않다 (R1185, 2026-12-28, 화면을 재서 찾음)

- **증상:** 같은 색을 준 판과 글자가 다른 색으로 보인다. 상아색 글자가 누런 회색, 금색 글자가 갈색으로 나와 "글씨가 흐리다"고 읽힌다. 에디터의 Game 창에서는 멀쩡해서 빌드를 켜기 전에는 모른다.
- **잰 값:** 진짜 빌드(12-25의 녹화)에서 "실시간 순위"의 금색 (217, 174, 98)이 (167, 103, 34)로 나왔다. 선형 색으로 한 번 더 바뀐 값 (177, 108, 31)과 맞는다. dy의 PC의 에디터에서는 준 색이 그대로 나왔다(버튼 글자에 (43, 24, 10)을 밝힌 값을 주었더니 밝힌 값 그대로 (114, 86, 56)).
- **원인:** 이 프로젝트는 선형 색 공간이다. `GUI.DrawTexture`는 `GUI.color`를 화면 색으로 다루지만, 빌드에서 `GUI.Label`의 글자는 `GUI.color`(또는 스타일의 글자색)를 한 번 더 바꿔 어둡게 한다. 여기에 기본 스킨의 라벨은 글자색이 흰색이 아니라 회색(약 .8)이라, 그 스타일을 그대로 쓰면 두 번 어두워진다.
- **이렇게 한다:** 글자는 `HudGlass.Lettered(색, 투명도)`를 `GUI.color`로 주고(빌드에서만 색을 바꾸고 에디터에서는 그대로 둔다), 스타일의 `normal.textColor`는 흰색으로 둔다. `HudGlass`의 글자 함수들은 이미 그렇게 한다. 새 `GUIStyle(GUI.skin.label)`을 만들면 글자색부터 흰색으로 바꾼다.
- **빨리 가리는 법:** 같은 색의 칸과 글자를 나란히 그려 사진에서 두 점의 값을 잰다. **에디터 사진으로 글자색을 정하지 않는다.** 반투명도 같은 까닭으로 다르게 섞인다: 짙은 갈색 판은 투명도 .92에서도 뒤가 밝게 비쳐 회색으로 보이므로 .98이나 불투명으로 둔다.

## 302. 기울여 그린 가는 선이 계단처럼 깨졌다 — 9조각 테두리가 선의 굵기보다 두꺼웠다 (R1185, 2026-12-28)

- **증상:** 판의 옆면은 매끈한데 2 ~ 6 px짜리 세로선(팀 색 띠, 막대의 끝)만 기울이면 계단이 생긴다.
- **원인:** 가장자리를 부드럽게 구운 그림을 9조각(`GUIStyle.border`)으로 늘려 쓰는데, 그리는 너비가 양쪽 테두리의 합보다 작으면 부드러운 가장자리가 눌려 없어진다. IMGUI에는 안티앨리어싱이 없어 남은 것은 딱딱한 변이다.
- **이렇게 한다:** 7 px보다 좁은 것은 그 너비만큼만 불투명하고 양옆 1 px이 투명한 그림을 따로 만들어 그대로 그린다(`HudGlass.Thread`). 글자나 판을 기울일 때는 `GUI.matrix`로 하고, 그림은 화면의 픽셀 크기로 한 번 굽는다.

## 303. 기계가 실어 가던 폰이 막히자 초속 30 m로 튕겨 나갔다 (R1122, 2026-12-28, 연금술실 Play 점검에서 찾음)

- **증상:** 증기가 호를 따라 실어 가던 폰 하나가 단단한 것에 막힌 뒤, 놓이는 순간 옆으로 8 m 날아갔다.
- **원인:** `IMachineCarry.Carry`(`RagdollPawn.Fly`)는 폰이 제자리에서 벗어난 만큼 세게(초당 14배, 최고 30 m/s) 당긴다. 막혀 있는 동안에도 당기는 빠르기가 몸에 남아 있어서, 그냥 손을 떼면 그 빠르기로 날아간다.
- **이렇게 한다:** 너무 벗어난 폰은 `Drop(원래 가려던 빠르기)`로 놓는다(`SteamJump.CarryOn`). 체크포인트로 옮겨진 듯 아주 멀면 거의 0으로 놓는다.
- **점검을 짤 때:** 앞 점검의 단단한 대역(`StandIn`)을 치우고 진짜 폰을 세운다. `if (standIn == null) 세운다`로 짜면 치운 다음 프레임에 다시 선다(파괴된 Unity 오브젝트는 `== null`이다).

## 304. 실려 가던 폰이 내리는 순간 넘어졌다 — 발끝이 바닥 이음매를 초속 13 m로 스쳤다 (R1122, 2026-12-28, 연금술실 Play 점검에서 찾음)

- **증상:** 슈퍼 점프의 착지에서 36번 중 늘 같은 폰 하나가 닿자마자 넘어졌다. 누르는 힘을 나눠도 그대로였다.
- **원인:** 몸의 어느 부분이든 초속 8 m 넘게 바닥이나 다른 폰에 닿으면 넘어진다(`RagdollPawn`의 `knockdownImpulseThreshold`). 내려오는 빠르기는 초속 5.5 m뿐이었지만 옆으로 12.7 m로 날고 있었고, 발이 바닥에 거의 옆에서 부딪쳤다.
- **이렇게 한다:** 바닥 4 cm 위에서 먼저 나는 것을 멈추고, 곧게 내려 바닥에 닿게 한 뒤, 되미는 빠르기를 주고 놓는다(`SteamJump.Touch`). 폰의 물리가 장치보다 먼저 돌아(실행 순서 -50) 장치가 시킨 것은 다음 걸음에 된다. 그래서 다음 자리를 셈해서 시킨다.
- **찾는 법:** 짐작으로 고치지 말고, 사본에서 넘어뜨린 접촉의 부위 · 상대 · 빠르기 · 방향을 기록해 본다.

## 401. 폰 앞을 가로지르는 가는 그림(로프 · 사슬)에 파란 실루엣이 그어진다 (R1191, 2026-12-26, 그림으로 찾음)

- **증상:** 대계단의 벨벳 로프(12-27에 뺌, 다리의 사슬은 남음)를 처음 그렸을 때, 로프가 내 폰 앞을 지나는 곳마다 로프 위에 파란 토막이 칠해졌다.
- **까닭:** 가려진 내 폰의 실루엣(R1127 ⑥)은 불투명한 것을 다 그린 뒤(큐 2990 ~ 2997) 폰의 화소 가운데 가려진 곳에 칠한다. 로프가 폰을 가린 것으로 쳐진다. 충돌이 없는 그림이라도 같다.
- **이렇게 한다:** 늘 폰 앞에 걸리는 가는 것은 재질의 사본을 만들어 `renderQueue`를 3000으로 둔다(깊이 쓰기는 그대로라 단단해 보인다). 실루엣이 먼저 칠해지고 로프가 그 위에 그려진다. 본보기는 `Course01v4Builder.ChainMaterial`(유리 다리의 사슬). 대신 유리 셰이더(`PR_Glass`)는 불투명한 것만 비추므로 그 너머로는 안 보인다. 벽이나 굵은 기둥에는 쓰지 않는다(실루엣이 가려진다).

## 402. 따로 지은 두 껍데기를 맞대면 이음새로 하늘과 햇빛이 샌다 (R1192, 2026-12-26, 그림으로 찾음)

- **증상:** 미니게임 뒤 통로의 앞 절반과 뒤 절반, 통로와 코스의 첫 방이 만나는 자리에 하늘이 가는 줄로 보였다. 벽 꼭대기에는 햇빛 얼룩이, 바닥에는 햇빛 줄이 생겼다.
- **까닭:** 모델은 보이는 쪽 면만 짓는다. 벽의 끝, 5 cm 나온 허리벽의 옆면, 둥근 천장의 끝과 문 위 벽 사이, 책장의 윗면처럼 "안 보일" 면이 다른 모델 옆에 서면 보인다. 해는 벽의 뒷면을 그냥 지나온다. 지붕 판이 바깥벽보다 2 cm 좁은 것만으로도 벽 꼭대기에 얼룩이 생겼다. 코스의 첫 바닥은 돌 사이가 실제로 벌어져 있거나 문 앞에서 한 뼘 모자라기도 했다.
- **이렇게 한다:** 끝나는 자리마다 마구리를 단다(벽 · 허리벽 · 둥근 천장 · 책장 위). 벽 뒤에 바깥벽을 한 겹 더 세우고, 지붕 판은 그 벽보다 넓게, 벽은 지붕보다 높게 지어 서로 겹친다. 바닥은 옆 바닥 밑으로 10 cm 밀어 넣되 조금 낮게 둔다(같은 높이면 깜빡인다). 남은 틈은 하늘만 자홍색으로 칠해 여러 방향에서 그리면 한눈에 보인다(절 230). 햇빛 얼룩은 그 점에서 해 쪽으로 줄을 그어 보면 어느 틈인지 안다.

## 403. 스크립트로 지은 모델의 뒤집힌 면과 빠진 면은 내보내기 도구가 알려 주지 않는다 (R1192, 2026-12-26, 그림으로 찾음)

- **증상:** 통로의 벽 금테마다 네 변 가운데 하나가 없고 세로 변이 꼬여 있었다. 벽등의 지붕, 샹들리에의 유리 방울, 망원경 받침이 속이 빈 것처럼 보였다. 넓고 납작한 아치는 꼭대기에서 곧은 토막이 구멍 안으로 처져 각져 보였다. 오류는 하나도 없었다.
- **까닭:** ① 줄을 따라 살을 붙이는 함수(`Kit.tube`)가 `closed=True`를 받고도 무시했다. 처음과 끝이 이어지지 않고, 모서리마다 단면이 조금씩 돌아갔다. ② 돌려 깎는 모양(`lathe`)은 옆모습의 점을 아래에서 위로 적느냐, 위에서 아래로 적느냐에 따라 안팎이 바뀐다. 면의 방향을 스스로 맞추지 않으므로 거꾸로 적으면 안쪽만 그려진다. ③ 아치 옆의 돌은 **높이로** 나누어 잘랐는데, 납작한 아치는 꼭대기 근처에서 높이가 거의 안 변해 마지막 한 토막이 길게 남았다.
- **이렇게 한다:** 닫힌 테는 모서리를 맞대어 자른 고리로 짓는다(`court_kit._hoop`). 납작한 아치는 각도로 고르게 나눈다(`_beside`). 다 지은 뒤에는 **뒤에서 보인 면만 자홍색으로 칠한 그림**을 폰의 자리와 카메라의 자리에서 여러 장 그려 본다. 하늘을 칠하는 훑기(절 402)로는 뒤집힌 면이 안 걸린다. 다른 면이 그 뒤를 막고 있으면 하늘이 아니라 "없는 것"으로 보이기 때문이다. 겹친 선에 점점이 찍히는 자홍색은 같은 자리의 두 면이 다투는 것이라 괜찮다.

## 404. 세계에 세운 글자(`TextMesh`)는 글꼴의 기본 재질로는 벽을 뚫고 보인다 (R1192, 2026-12-26, PC의 Unity 점검 그림으로 찾음)

- **증상:** 왕실 서재로 들어가는 통로의 벽과 책장 위로 하얀 글자가 떠 있었다. 100 m 앞의 점수판, 타자기 자판, 출구 표지의 글자였다. 뒤에서 보면 거울처럼 뒤집혀 읽히기도 한다.
- **까닭:** 글꼴에 딸린 재질(`font.material`, `GUI/Text Shader`)은 화면 글자용이라 깊이를 보지 않고 앞뒷면을 모두 그린다. 그 글자 하나만 있는 방에서는 티가 나지 않다가, 앞에 벽이 생기면 드러난다. 연무뜰에서 12-13에 이미 한 번 겪었는데(`FlagDrillYardText`) 그 해결이 폰 러쉬 어셈블리 안에만 있었다.
- **이렇게 한다:** 세계에 서는 글자에는 `WorldText.For(글꼴)`(어셈블리 `ChessFight.Game`)의 재질을 쓴다. 앞면만 그리고 앞에 선 것에 가려진다. 글자가 모델의 면에 박혀 있어 사라지면 `WorldText.For(글꼴, .35f)`처럼 그만큼은 뚫고 보이게 한다. `Tools/Run-SectionCourts.ps1 -Passages`의 P6이 아직 기본 재질을 쓰는 글자를 코스마다 센다.

## 405. 깊이를 쓰지 않는 유리는 앞의 유리 속으로 뒤의 옆면이 비친다 (R1191, 2026-12-26, PC의 Unity 점검 그림으로 찾음)

- **증상:** 대계단의 쉬운 길이 유리 다리 위에 덮는 금빛 유리에서, 판과 판 사이마다 더 밝은 쐐기 모양이 비쳤다. 발코니의 몰딩을 덮는 끝에서는 두 면이 깜빡였다.
- **까닭:** `PR_Glass`는 투명 순서에 있고 깊이를 쓰지 않는다. 서로 맞닿은 판의 옆면은 위에서 보이지 않을 자리인데도, 나중에 그려지면 앞의 판을 뚫고 그 위에 칠해진다. 깜빡임은 유리의 윗면이 다른 바닥과 정확히 같은 높이였기 때문이다.
- **이렇게 한다:** 이웃과 맞닿는 옆면은 자라는 동안에만 그리고 다 자라면 그리지 않는다(`HallSteppingStone.Prism`의 `inner`가 그 면을 셋째 재질 칸으로 나누고, `HallGlassSpread`가 끝나면 그 칸을 뺀다). 그림만 4 mm 낮추고 판정 상자는 제자리에 둔다.

## 406. 그늘에서 짙은 색이 검게 죽고, 가는 것은 하늘을 비춰 잿빛이 된다 (R1191, 2026-12-26, PC의 Unity 점검 그림으로 찾음)

- **증상:** 붉은 벨벳 로프가 그늘에서는 회색 플라스틱 관으로 보였다. 장미와 잎, 붉은 대리석 판은 거의 검정이었고 초는 잿빛이었다. 햇빛이 드는 곳에서는 멀쩡했다.
- **까닭:** 짙은 색은 주변 빛을 거의 돌려주지 않아, 같은 그늘의 크림색 벽과 나란히 있으면 검게 보인다. 로프처럼 가늘고 둥근 것은 어느 쪽에서 봐도 비스듬한 면이 대부분이라, 윤을 0.2만 줘도 비친 하늘이 제 색보다 밝다.
- **이렇게 한다:** 윤을 0에 가깝게 내리고 제 색으로 아주 조금 스스로 빛나게 한다(`Course01v4Builder.Glowing`). 투명도 없는 빛나는 재질의 셰이더 조합은 빌드에 이미 들어 있다(`Resources/URPVariants`의 "Lit Emission"). 새 색을 고르면 해가 드는 곳과 그늘에서 한 장씩 찍어 본다.
- **해가 드는 곳에서는 거꾸로 하얗게 지워진다(12-27):** 바닥에 새긴 검은 체스판과 문 위의 체스판 띠를 윤나는 검정(윤 0.8)으로 만들었더니, 해나 등불이 비치는 자리에서 검은 칸이 흰 칸만큼 밝아져 무늬가 사라졌다. 넓은 무늬는 비친 빛의 밝기를 막는 셰이더로 그린다(`PR_VeinedMarble`과 `CFGlare.hlsl`, 막는 법은 408). 바닥에 누운 금속 금도 같은 자리에서 형광 노랑으로 튀므로 같은 셰이더로 그린다.

## 407. 게임이 나중에 덧붙이는 것(`CourseFinish`)을 모르고 같은 자리에 새로 지었다 (R1191, 2026-12-26, PC의 Unity 점검 그림으로 찾음)

- **증상:** 대계단 발코니 밑에 붉은 문 셋을 지었는데 Unity에서는 문이 하나도 보이지 않고 밋밋한 돌덩이만 있었다. Unity 없이 그린 그림에서는 문이 보였다.
- **까닭:** 홀의 프리팹과 빌더만 보고 지었다. 전에 하늘이 보이던 그 자리를 `CourseFinish.Mid`의 `Stairs()`가 Play 때 상자 여럿으로 막고 있었고, 그림을 그리는 도구는 `CourseFinish`를 부르지 않아 드러나지 않았다.
- **이렇게 한다:** 맵의 빈 곳이나 이음매를 새로 메우기 전에 `CourseFinish*.cs`에서 그 맵의 함수를 먼저 읽는다. 새로 지은 것이 그 일을 대신하면 옛 상자는 지운다. 겹쳐 두면 하나가 다른 하나를 덮거나 깜빡인다.

## 408. 눈부신 자리의 밝기를 빨강 · 초록 · 파랑마다 따로 자르면 색이 바뀐다 (R1191, 2026-12-27, PC의 Unity 점검 그림으로 찾음)

- **증상:** 해가 거울처럼 비치는 자리만 누르려고 고친 뒤에, 대계단의 햇빛 드는 흰 대리석 바닥 전체가 누런 크림색이 됐고 하늘이 비친 그늘은 초록빛이 됐다. 결이 지나가는 검은 칸은 오히려 하얘졌다.
- **까닭:** 비친 빛을 `min(빛, 돌의 색 × 햇빛의 색 × 배수)`로 잘랐다. 따뜻한 햇빛은 파랑이 빨강의 0.57배라 파랑이 먼저 잘리고, 눈부시지 않은 곳까지 걸렸다. 검은 돌은 제 색이 거의 0이라 배수를 40으로 키웠더니, 조금 밝은 결이 그 40배까지 밝아졌다.
- **이렇게 한다:** 가장 밝은 색 하나로 한도를 재고 셋을 같은 비율로 낮춘다. 한도는 `돌의 밝기 × 배수 + 조금`이라 검은 돌은 배수가 아니라 더하는 값으로 정한다. 한도의 0.7배부터 부드럽게 눕혀 둥근 얼룩이 생기지 않게 한다(`Assets/Shaders/URP/CFGlare.hlsl`).
- **빨리 가리는 법:** Unity 없이 그린 그림에는 햇빛의 반짝임이 없어 이런 잘못이 보이지 않는다. 고치기 전후의 Unity 사진을 같은 카메라로 찍어 같은 자리의 색을 숫자로 견준다. 눈부신 자리가 아닌데 바뀌었으면 한도가 너무 낮거나 채널마다 자른 것이다.

## 409. 떨어지는 폰을 곧바로 따라 내려가는 카메라는, 폰이 방금 떠난 바닥에 막힌다 (R1127 ⑦, 2026-12-27, PC의 Unity 점검에서 나와 유니티 밖의 계산으로 찾음)

- **증상:** 가장자리에서 떨어질 때마다 카메라가 6 m 뒤에서 폰 뒤통수로 한두 프레임에 붙거나 폰이 화면 밖으로 나갔다. 641번 떨어뜨려 173번.
- **까닭:** "바닥은 벽으로 친다"와 "벽이 폰을 가리면 다가간다"는 둘 다 맞는 규칙인데, 떨어질 때는 폰이 떠난 바닥이 **반드시** 둘 사이에 놓인다. 들어가는 빠르기를 부드럽게 해도 눈이 폰을 따라 가라앉다가 그 바닥을 위에서 만나 한 번에 잘린다. 규칙을 다듬어서는 안 없어진다.
- **이렇게 한다:** 떨어지는 동안을 따로 가려내어 카메라를 그 자리에 세우고 화면만 돌린다(`CameraFall`). 가려내는 데 폰의 상태를 쓰지 않고 자리와 빠르기만 본다: 마지막으로 선 높이에서 얼마나 아래인가, 그 깊이의 자유낙하만큼 빠른가. 그래야 네트워크로 받은 자세만 있는 참가자 PC에서도 같고, 밧줄이나 독수리로 내려오는 것과 갈린다.
- **땅에 닿은 뒤에도 같은 일이 세 번 더 일어난다.** ① 폰이 다른 바닥 밑에 내려앉으면 조준점과 폰 사이가 막힌다. 막혀 있는 동안에도 다가가지 않게 해야 한다(보기 때문에도, 미리 보기로도. 하나만 막으면 다른 하나가 당긴다). ② 폰이 떠난 바닥을 넘어 앞으로 나올 때, 비스듬한 붐을 따라 나오면 눈이 그 바닥으로 가라앉다가 닿아서 잘린다. 눈의 높이를 지키며 모서리를 넘고 나서 내린다(`CameraFall.Lift`). ③ 착지한 순간에는 방금 떠난 턱이 이미 폰을 가려 남은 시간이 0이다. 남은 시간으로 빠르기를 정하는 미리 보기는 이때 가장 서두른다(0.25초에 6 m에서 1.2 m로). 착지한 뒤의 빠르기는 까닭과 상관없이 하나로 둔다(`InSettling`, 12-28).
- **한 번에 자를 때는 가려던 데까지가 아니라 걸린 것을 비킬 만큼만.** 다가가던 눈이 난간에 닿았다고 목적지까지 자르니 1.9 m를 튀었다(시계탑, 12-28). 벽 앞에서는 둘이 같다.
- **해 보고 버린 것:** 땅에 닿은 뒤 내내 미리 보기를 끄기(당겨지는 것이 10 → 18번으로 늘었다), 들어오는 동안 조준점을 멈추기(마구간의 두 곳이 더 나빠졌다).
- **점검할 때:** 폰을 가장자리마다 앞으로 · 옆으로, 달려서 · 뛰어서 떨어뜨려 본다(`Run-SectionCourts.ps1 -Falls`). 길을 잘 달리는 점검만으로는 안 나온다. 그리고 카메라가 조준점에 바짝 붙어 있을 때(좁은 곳)는 "폰이 전보다 몇 도 더 아래인가"로 화면을 돌리면 거의 돌지 않는다. 몇 m 더 아래인가로 정한다. 일부러 한 번에 옮긴 프레임(조준점이 1 m 넘게 옮겨 간 것)은 당겨진 것과 따로 센다. 섞어 세면 고친 것이 나빠진 것으로 보인다.

## 410. 꼭짓점에만 빛을 담으면, 모서리가 다른 돌에 묻힌 넓은 면이 통째로 검어진다 (R1203, 2026-12-27, 구운 뒤의 그림으로 찾음)

- **증상:** 대계단의 단장에 빛을 구웠더니 원통의 붉은 판과 기둥 받침 같은 넓은 면 몇이 새까맸다. 바로 옆의 면은 멀쩡했다. 가까이 가 보니 기둥 옆의 긴 돌림띠에는 검은 빗살이 졌다.
- **까닭:** 그 면의 꼭짓점은 모두 테두리나 받침 속에 묻혀 있다. 묻힌 점의 빛은 0이고, 면은 꼭짓점의 빛을 이어 칠하므로 보이는 가운데까지 0이다. 빛이 꺾이는 모서리를 잘게 나누는 단계도 양 끝이 똑같이 0이라 나눌 까닭을 찾지 못한다. 구석에 닿은 꼭짓점도 같다: 구석 5 cm의 그늘이 그 꼭짓점을 가진 긴 면의 반대쪽 끝까지 번져 빗살이 된다.
- **이렇게 한다:** 꼭짓점의 빛을 그 자리에서 잰 값으로 두지 않는다. **면의 가운데마다 빛을 재고**(넓은 면은 네 곳), 이어 칠했을 때 그 값들에 가장 가까워지는 꼭짓점의 값을 푼다(최소제곱). 묻힌 자리에서 잰 값은 셈에서 뺀다. 모두 묻힌 면은 아무도 볼 수 없으니 지우되, 가운데와 꼭짓점만 보고 정하지 않는다. 큰 면의 한 귀퉁이만 장식 밖으로 나와 있던 것을 지워서 벽에 작은 구멍이 났다. 면 전체를 3.5 cm쯤마다, 모서리와 꼭짓점 바로 곁까지 물어보고 **어디서나 완전히 갇힌 면만** 지운다. 반쯤 둘러싸인 것까지 지웠더니 금 잔에 담긴 등불의 유리알 밑이 사라져, 위에서 내려다보면 구멍이 보였다(`ArtSource/PawnRush/GrandStairHall/regalia/bake.py`의 `fit`, `shed`). 그리고 장식이 붙는 벽은 처음부터 장식의 테두리를 따라 나눠 만든다. 면의 모서리가 테두리와 나란하면 그늘이 고르게 눕는다.
- **빨리 가리는 법:** 구운 값에서 세 꼭짓점이 모두 0에 가까운 면의 넓이를 큰 것부터 늘어놓는다. 빗살은 먼 그림에서는 안 보이니 폰이 지나가는 거리(2 ~ 3 m)에서 그려 본다. 빛 그림(라이트맵)에서도 같은 일이 난다: 다른 돌에 묻힌 채로 구운 띠는 나중에 그 돌을 치우면 검은 줄로 남는다(층계참 가장자리의 검은 줄이 그것이었다).

## 411. 그려지는 조각을 카메라 자리에 따라 그림자 전용으로 바꾸면 PC마다 독수리가 다른 길로 난다 (R1203, 2026-12-27, 코드를 되짚다 찾음, 게임에서 난 적은 없음)

- **증상(날 뻔한 것):** 홀의 옛 조각 아홉을 "가까이서는 새 그림이 대신하니 그림자만" 남기려고 `ShadowCastingMode.ShadowsOnly`로 바꿨다. 화면은 맞았다.
- **까닭:** 코스 독수리의 길 짜기(`CourseEagleWalls`)는 PC마다 따로, 그려지는 메시를 벽으로 읽어 셈한다. `forceRenderingOff`인 것은 벽으로 치지만 `ShadowsOnly`인 것은 치지 않는다. 바뀌는 때가 **그 PC의 카메라 자리**라서, 홀 안에 있는 사람과 밖에 있는 사람의 독수리가 서로 다른 벽을 읽는다. 통신은 길을 보내지 않으므로 서로 다른 자리에서 난다.
- **이렇게 한다:** 게임이 지은 조각의 상태는 모든 PC에서 같게 둔다. 그림을 숨기는 것은 `forceRenderingOff`로만 하고, 그림자만 필요하면 이름과 자리가 같은 **그림자 전용 사본**을 하나 더 만든다(`GrandStairHallPicture.Shade`).
- **점검할 때:** 카메라 자리, 그래픽 설정, LOD에 따라 바뀌는 것을 새로 만들면 `CourseEagleWalls`가 그것을 읽는지 먼저 본다.

## 412. 게임은 면의 뒤를 그리지 않는다. 블렌더 미리보기에는 없던 틈이 게임에서만 뚫려 보인다 (R1203, 2026-12-27, Unity 영상에서 실마리를 얻어 광선으로 찾음)

- **증상:** 유리 판이 깨진 자리의 금테가 네모가 아니라 ㄱ자 막대로 보였다(PC의 Unity에서 찍은 영상). 블렌더로 그린 그림에서는 같은 금테가 멀쩡한 네모였다. 같은 까닭을 홀 전체에서 재 보니 둥근 길의 돌림띠와 바닥 사이가 최대 11 cm, 아치의 창턱과 띠 밑이 3 ~ 4 cm 벌어져 있었다. 그대로 냈으면 그 틈으로 홀의 뒤편이 비쳤을 것이다.
- **까닭:** Unity의 재질은 보통 면의 앞만 그리고, Cycles는 뒤도 그린다. 안쪽 면을 만들지 않은 조각은 미리보기에서 속이 찬 것처럼 보이고 게임에서는 그 면이 아예 없다. 곡선을 따라 붙이는 조각은 더 잘 벌어진다. 이 홀의 둥근 바닥은 곧은 조각을 이어 깐 것이라, 그 가장자리가 걷는 길의 가장자리보다 11 cm 바깥에서 16 cm 안쪽 사이를 오간다.
- **찾는 법:** 눈으로 찾지 않고 잰다. 폰이 지나가는 길을 따라 카메라를 1,500곳쯤 놓고 시야 전체에 광선을 쏘아, 처음 만난 면이 **등을 보이는** 자리를 적는다(`ArtSource/PawnRush/GrandStairHall/regalia/holes.py`, 30초쯤). 구운 뒤에는 `--baked`로 굽기가 버린 면이 보이는 면은 아니었는지도 잰다. 눈으로 볼 때는 블렌더 재질에 `Geometry`의 Backfacing으로 투명을 섞으면 게임처럼 그려진다.
- **지을 때:** 돌림띠의 위와 아래는 붙는 돌 속으로 한 뼘 더 넣는다. 액자와 턱의 옆면은 벽 속 2 cm에서 시작한다. 나란한 벽 조각은 같은 눈금에서 나누고 2 mm 겹친다. 열린 끝은 막는다. 양쪽에서 보이는 얇은 것(잎, 왕관의 뾰족한 끝)은 뒷면을 따로 만든다. 깨지거나 치워지는 것이 가리던 면은 그때만 보이는 조각으로 따로 둔다(`StairHallRegalia.EmptyFrame`).

## 413. 꼭짓점에만 빛을 담으면, 햇빛의 경계가 넓은 벽을 비스듬히 지나는 곳에 빗살 같은 얼룩이 진다 (R1203, 2026-12-28, PC의 Unity에서 찍은 사진을 확대해 찾음)

- **증상:** 대계단 층계참의 옆면과 원통처럼 넓은 돌벽에, 햇빛과 그늘이 만나는 선을 따라 갈색 빗살과 톱니가 보였다. 블렌더로 그린 그림에서도 있었지만 먼 자리에서만 봐서 알아채지 못했다. Unity에서 폰의 카메라 자리로 찍은 사진을 두 배로 키우자 바로 보였다.
- **까닭:** 이어 칠하는 빛은 삼각형의 꼭짓점 사이를 곧게 간다. 햇빛의 경계나 몰딩의 그늘이 넓은 면을 비스듬히 지나가면, 그 선이 삼각형마다 다르게 꺾여 빗살이 된다. 꼭짓점을 늘리는 것으로는 끝이 없다: 면을 24 cm까지 잘게 나눠도 남았고 삼각형만 두 배 넘게 늘었다. 410의 최소제곱은 밝기를 맞출 뿐 선의 모양은 못 맞춘다.
- **이렇게 한다:** **넓은 면의 빛은 그림(라이트맵)에 담고, 꼭짓점의 빛은 작은 조각과 금, 꽃에만 쓴다.** 면을 펴서 한 장에 나란히 눕히고(`ArtSource/PawnRush/GrandStairHall/regalia/charts.py`), 점마다 빛을 잰다(4 cm, 바로 옆을 지나가는 곳은 2 cm). 삼각형은 도리어 크게 줄었다. 점마다 적게 재고(16번) 남는 알갱이는 **둘레가 비슷한 점끼리** 고르게 해서 없앤다. 밝기만 비슷한 점끼리 고르게 하면 혼자 튀는 점이 남고, 그냥 흐리게 하면 햇빛의 경계까지 번진다.
- **그림으로 옮긴 뒤에는 이음매를 맞춘다:** 알갱이는 조각마다 따로 없애므로, 둥근 기둥을 말아 붙인 자리처럼 한 면이 그림에서 둘로 갈라진 곳에서 양쪽의 빛이 어긋난다(이음매의 반은 3.4 %, 열에 하나는 12 % 넘게). 가까이서 보면 기둥이 각져 보였다. 이음매를 따라 양쪽을 같게 맞추고 그 차이를 둘레로 풀면(`charts.sew`, 최소제곱, 30초) .3 %와 1.6 %로 줄어 보이지 않는다.
- **볼 때:** 구운 빛은 먼 그림으로 합격시키지 않는다. 폰이 지나가는 자리에서 1600 × 900으로 그려 100 %보다 크게 본다. 해가 드는 넓은 면, 조각이 이어지는 자리, 바닥의 옆면(두께)을 먼저 본다.

## 414. 지나가는 장치라도 판정이 3 m에 닿으면 카메라는 벽으로 친다 (R1127 ⑦, 2026-12-28, PC의 Unity 점검에서 찾음)

- **증상:** 대연회장 입구에서 뛰어내려 웨이터 행렬 곁에 서 있으면, 웨이터가 지나갈 때마다 카메라가 한 프레임에 1.2 m 가까이 당겨졌다가 나갔다.
- **까닭:** 카메라는 벽과 장애물을 판정 상자의 크기로 가른다(긴 두 변이 모두 3 m 이상이면 벽). 웨이터가 든 쟁반은 지름이 꼭 3.0 m인 원판이라 벽이 됐다. 눈에는 얇은 쟁반이고, 곧 지나간다.
- **이렇게 한다:** 폰과 카메라 사이를 지나가는 장치에는 판정마다, 그리고 모델이 달린 뿌리에도 `CameraSeeThrough`를 붙인다. 장치의 `Awake`에서 스스로 붙이면 새로 놓을 때 빠뜨리지 않는다(`BanquetWaiter`). 폰이 딛고 타는 넓은 바닥(물의 정원의 북, 은 뚜껑의 접시)과 여닫는 진짜 문은 벽 그대로 둔다.
- **점검할 때:** 장치가 움직이는 채로 재야 나온다. 장치를 멈춰 두고 641번 떨어뜨린 계산에서는 한 번도 안 걸렸다.

## 415. 돌림띠의 단면을 거꾸로 적으면, 시험은 통과하는데 게임에서는 그 면이 안 보인다 (R1203, 2026-12-28, 굽기 전에 광선으로 찾음)

- **증상:** 대계단의 단상 앞 디딤판 테두리와 단상 둘레의 띠를 새로 지었다. 코드 시험은 모두 통과했고 블렌더로 그린 그림도 멀쩡했는데, `regalia/holes.py`가 등을 보이는 면을 만난 광선을 두 띠에서 6,955줄 찾았다. 그대로 구웠으면 게임에서 두 띠가 뚫려 보였을 것이다.
- **까닭:** `HallMason.Sweep`과 `Lathe`는 단면에 점을 적은 차례로 면의 앞을 정한다. 점 a에서 b로 가는 변의 앞은 (b, −a) 쪽이다. 거꾸로 적으면 적힌 앞도, 삼각형이 감긴 방향도 **함께** 뒤집힌다. 시험은 그 둘이 서로 맞는지만 보므로 통과한다. 블렌더는 면의 뒤도 그려서 그림으로도 안 보인다(412).
- **이렇게 한다:** 단면은 **아래에서 시작해 바깥으로, 위로, 다시 안으로** 적는다. 새 조각을 지으면 굽기(31분) 전에 `holes.py`(30초)를 돌리고, 목록에 그 조각의 이름이 나오면 단면의 차례부터 본다.

## 416. 카메라가 다가와야 켜지는 그림은, 멀리서 자리를 재면 없다 (R1203, 2026-12-28, PC의 Unity에서 찍은 사진에서 찾음)

- **증상:** 대계단 현관홀에서 입구 쪽을 돌아보면 창이 난 흰 남쪽 벽이 있어야 할 자리에 하늘만 보였다. 이 홀만 여는 시험에서는 멀쩡하고, 앞 코스에서부터 달려 들어온 판에서만 그랬다.
- **까닭:** 지나온 코스를 가리는 하늘 벽(`CourseVeil`)은 그 코스의 그림이 통로 안 어디까지 나와 있는지 재서 바로 뒤에 선다. 그런데 자리를 재는 때는 카메라가 아직 앞 코스에 있을 때이고, 이 홀의 새 그림은 카메라가 다가와야 켜진다(`GrandStairHallPicture.Follow`). 그때 재이는 것은 밑에 남아 있는 예전 홀뿐이라, 하늘 벽이 새 그림의 남쪽 벽보다 1.9 m 앞에 섰다. 오류도 경고도 없다. 검사 기록의 "입구에서 1.3 m"와 새 그림이 시작하는 3.15 m를 견줘야 보인다.
- **이렇게 한다:** 카메라 자리, 그래픽 설정, 거리(LOD)에 따라 켜지고 꺼지는 그림은 재지 말고 **그 그림이 적어 둔 숫자를 쓴다**(`GrandStairHallPicture.Before`). 그런 그림을 새로 만들면, 그 코스를 재는 것(`CourseVeil.Sky`, `MiniGamePalaceArt.CorridorOverdoor`)이 무엇을 읽는지 먼저 본다.
- **점검할 때:** 코스 하나만 여는 시험은 이음매의 흠을 보여 주지 못한다. `CourseVeilCheck.RunBatch -veilRound 0`처럼 앞 코스에서 시작해 들어와 뒤를 돌아본다. 카메라를 홀 안에 먼저 세워 두고 재면 그림이 켜져 있어서 멀쩡하게 나온다. 처음에 이것 때문에 다른 까닭(앞 구역의 궁전 벽)만 고치고 끝난 줄 알았다.

## 417. 이름으로 부르는 함수는, 기본값이 있는 매개변수가 하나 늘어도 부를 때 터진다 (R1226을 `develop`에 합친 뒤, 2026-12-28, PC의 봇 시험에서 찾음)

- **증상:** 봇을 한 구간에 묶는 `-botPilot`이 듣지 않았다. 봇 영상 도구가 그 구간이 나오기를 3,400초 기다리다가 아무것도 찍지 못하고 끝났다. 컴파일 오류는 없고 기록에 `TargetParameterCountException`만 남는다.
- **까닭:** `PawnRushSectionSet.RoomList(slot)`에 기본값이 있는 둘째 매개변수(`everything`)가 생겼다. 보통 호출은 그대로 돌지만 `MethodInfo.Invoke`는 기본값을 대신 넣어 주지 않는다. `PawnRushBotRunner.PinPilotSection`은 이 함수를 이름으로 찾아 값 하나만 넘기고 있었다.
- **이렇게 한다:** 이름으로 부르는 쪽은 `GetParameters()`의 `DefaultValue`로 자리를 모두 채운 뒤, 아는 값만 바꿔 넣는다. 함수의 매개변수를 바꿀 때는 컴파일만 믿지 말고 `git grep '"RoomList"'`처럼 따옴표째 찾아 이름으로 부르는 곳을 본다.

## 418. 모델을 회색 상자에 입힌 맵은 그림과 충돌이 서로 다른 자리일 수 있고, 충돌만 보는 점검과 봇은 그것을 모른다 (R1154, 2026-12-27, 사용자가 Unity에서 봄)

- **증상:** 3-4 옷방의 큰 상자에서 길로 보이는 곳이 안 보이는 벽으로 막히고, 칸막이가 그려진 곳은 뚫려 있었다. 점검과 봇은 모두 통과였다.
- **까닭:** 칸막이의 틈이 번갈아 좌우로 나는데 모델을 만드는 코드가 첫 틈의 쪽을 반대로 잡았다. 봇과 점검은 충돌과 규칙만 보고, 그림은 Play에서야 얹힌다.
- **이렇게 한다:** 좌우로 번갈아 놓이거나 한쪽만 열린 물건은 쪽을 규칙(`DividerSide` 같은 것)에서 읽는다. 모델을 얹은 뒤 그 모델의 점들이 충돌의 끝에서 끝까지 있고 틈에는 없는지 점검한다(`RoyalWardrobeValidation.DividersSeen`, P14).
- **빨리 가리는 법:** 모델을 입힌 위에서 본 사진과 규칙의 틈 자리를 견준다. 모델 표(`dressing.txt`)의 `flip`이 좌우만 다른 것을 FBX를 다시 만들지 않고 고친다. 구운 그늘도 옛 자리에 남는지 본다.

## 419. 켜기를 미뤄 둔 씬 뒤에 배경으로 부른 것은, 씬이 켜질 때까지 오지 않는다 (R1236, 2026-12-30, 12-29 제출용 빌드의 테스트 영상에서 찾음)

- **증상:** 소드 파이트 기물 선택의 무대와 카드 다섯이 모두 비어 있었다. 오류 줄은 없다.
- **까닭:** `LoadSceneAsync`에 `allowSceneActivation = false`를 걸면 Unity의 비동기 줄이 그 자리에서 멈춘다. 그 뒤에 부른 `Resources.LoadAsync`는 씬이 켜져야 끝나는데, 그때는 고르기 화면이 이미 끝났다. Unity 문서와 코드로 짚은 것이고 빌드에서 확인하지는 않았다.
- **이렇게 한다:** 붙잡아 둔 씬이 있는 동안 화면에 쓸 것은 `LoadSceneAsync`보다 먼저 부른다(`EntranceAhead.Ask`). 늦게 알게 되는 것(다른 사람의 스킨)은 잠깐 기다린 뒤 `Resources.Load`로 바로 부른다.
- **빨리 가리는 법:** 입장 화면에 `LoadAsync`를 새로 쓰면 그 호출이 `MatchLoader.Begin`의 앞인지 뒤인지 본다. 에디터의 화면 찍기는 씬을 붙잡지 않아 이것을 못 잡는다.

## 420. 모델에서 안팎이 뒤집힌 얇은 조각은 안 보이는 데서 그치지 않고, 밑면이 바닥과 다툰다 (R1236, 2026-12-30, 같은 영상)

- **증상:** 왕좌 앞 발판이 검고 흰 조각으로 깨져 깜빡였다.
- **까닭:** 바닥에 얹은 3 cm 금 고리의 면이 뒤집혀, 윗면은 그려지지 않고 밑면(가득 찬 원판)이 바닥과 똑같은 높이에서 위를 봤다. 구운 빛도 그 원판을 덮개로 보아, 밑의 바닥 모서리까지 검게 구웠다.
- **이렇게 한다:** 바닥에 얹는 조각은 밑면을 지우고 내보낸다. 내보내기 전에 조각마다 부호 있는 부피를 재어 음수면 뒤집힌 것이다. 이 고리는 게임에서 고쳐 두었다(`ThroneHallSection.CrownRing.cs`). `ArtSource`의 홀 모델을 다시 뽑을 때 바로잡으면 된다.

## 419. 끝날 때부터 쿨이 도는 스킬은, 도중에 지우는 모든 길에서 쿨을 따로 시작해 주어야 한다 (R1234, 2026-12-30, 사용자가 플레이에서 봄)

- **증상:** 힘세지기를 쓰는 중에 떨어져 되살아나면 쿨이 없어서 바로 다시 쓸 수 있었다. 같은 구조의 스킬 열둘이 모두 그랬다.
- **까닭:** 쿨은 스킬이 제 발로 끝나는 자리에서만 시작했다. 되살아나기(`Teleport`)는 쓰던 스킬을 그냥 지웠다.
- **이렇게 한다:** 몸을 통째로 되돌리는 코드는 스킬을 지우기 전에 `SpendCutSkill()`을 부른다. 조준만 한 것과 손에 쥔 앙파상 밧줄은 쿨이 없다(`PlanSpent`).
- **빨리 가리는 법:** `Tools/Run-PlayCheck.ps1 -Method ChessFight.RagdollLab.Editor.SkillRespawnCheck.RunBatch -Report SkillRespawn/respawn.txt`가 스킬마다 쓰는 중에 되살려 쿨을 읽는다. 새 스킬을 넣으면 여기에 한 줄 더한다.

## 420. `Graphics.DrawMesh`로 그린 것은 한 프레임에 손으로 부른 첫 `Camera.Render()`에만 나온다 (R1028 ⑯, 2027-01-01, 촬영 도구에서 찾음)

- **증상:** 게임에서는 보이는 그림(찢어지는 밤)이 촬영 도구의 사진에만 없었다. 오류도 없었다.
- **까닭:** 도구가 한 프레임에 카메라를 두 번 그렸다. 먼저 깨진 픽셀을 세려고 그리고, 그다음 사진을 찍었다. `DrawMesh`는 첫 번째에서 써 버려 두 번째 사진에는 없다.
- **이렇게 한다:** 사진을 먼저 찍고 나머지 검사를 뒤에 한다. 여러 번 그려야 하면 프레임을 나누거나 `MeshRenderer`로 그린다.
- **빨리 가리는 법:** 같은 프레임에 두 번 찍어 견준다. 둘째에만 없으면 이것이다. 그림 쪽을 고치기 전에 먼저 본다.

## 420. 내 PC가 먼저 시작한 동작을 방장의 시각에 그냥 맞추면 화면이 뒤로 튄다 (R1250, 2026-12-30, 클라우드의 시험에서 찾음)

- **증상:** 참가자 비숍이 클릭하면 밧줄이 바로 돌기 시작하는데, 방장의 답이 오는 순간 이미 돌던 고리가 늦은 만큼 뒤로 되돌아갔다(방장이 클릭을 0.12초 늦게 받게 한 시험).
- **까닭:** 누른 순간 내 화면에 먼저 그리는 것(R111 "내 누름")은 방장보다 왕복 시간만큼 앞서 있다. 상태를 받을 때 단계의 시간을 방장 것으로 덮어썼다.
- **이렇게 한다:** 앞서 있는 것은 되돌리지 않고, 앞선 만큼을 적어 두었다가(`ropeAhead`) 0.6배 빠르기로 흘려 방장의 시각과 만나게 한다(`RagdollPawn.SkillNet.cs`의 `AdvanceSkillView`). 0.7초 넘게 앞섰거나 단계가 다르면 그때만 덮어쓴다.
- **빨리 가리는 법:** 참가자의 상태를 매 프레임 적고 방장의 상태를 0.1 ~ 0.3초 늦게 넣어, 단계의 시간이 줄어드는 프레임이 있는지 센다.

## 421. 래그돌 패킷의 표시(매직)를 바꾸면 규칙 시험의 지문이 스킬 말고도 바뀐다 (R1250, 2026-12-30)

- **증상:** 스킬 패킷의 모양을 바꾸고 스킬 지문만 새로 적었더니 코어 시험의 `Golden`이 다시 틀렸다.
- **까닭:** 표시는 스냅샷, 입력, 스킬 패킷이 함께 쓴다. 스킬 패킷만 바뀌어도 래그돌 스냅샷 둘의 첫 네 바이트가 달라진다.
- **이렇게 한다:** 표시를 올릴 때는 `Golden`의 첫째와 둘째(스냅샷), 여덟째와 아홉째(스킬 패킷) 값을 함께 새로 적고, 나머지가 그대로인지 본다. 나머지까지 바뀌면 의도하지 않은 변경이다.

## 422. 작업 브랜치의 기록 번호는 main이 먼저 쓸 수 있다 (R1250, 2026-12-30)

- **증상:** 비숍 밧줄을 R1235로 적고 코드 주석과 커밋까지 썼는데, 같은 날 main이 R1235 ~ R1237을 컨트롤러에 썼다.
- **까닭:** 다음 번호는 main의 `HANDOFF.md` §3에 적혀 있지만, 아직 커밋하지 않은 일의 번호는 다른 사람에게 보이지 않는다.
- **이렇게 한다:** 문서를 쓰기 직전에 `git fetch origin main` 뒤 §3의 "다음 새 요청은"을 다시 본다. 겹치면 작업 브랜치 쪽이 멀리 떨어진 번호로 옮긴다(내 파일에서만 바꾸고, 옛 번호가 남은 커밋은 기록에 적는다).
