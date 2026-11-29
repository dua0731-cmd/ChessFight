# AI 작업 규칙

어떤 AI 도구든 이 저장소에서 작업할 때 따르는 절차다. 목표는 **도구가 바뀌어도 하나의 도구가 계속 작업한 것처럼 이어지는 것**이다.

## 1. 시작할 때

1. `HANDOFF.md`를 끝까지 읽는다.
2. `git status`, `git log --oneline -5`, 현재 브랜치를 확인한다. **사용자의 미커밋 변경은 보존한다.**
3. 작업 분야 문서를 읽는다([HANDOFF §6](../../HANDOFF.md#6-어디를-읽을까--작업-분야별-안내)).
4. [REQUIREMENTS](../Project/REQUIREMENTS.md)에서 비슷한 과거 요청을 찾는다. 이미 해결된 문제를 다른 방식으로 다시 풀지 않는다.
5. [DECISIONS](../Project/DECISIONS.md)와 어긋나는 변경이 필요하면 **먼저 사용자에게 묻는다.**

## 2. 작업 원칙

- 브랜치는 **HANDOFF §1의 최신 사용자 결정**을 따른다. **2026-10-06부터 작업 브랜치는 `main`**(R66). PR은 사용자가 요청할 때만.
- 커밋 메시지는 영어. 무엇을 왜 바꿨는지 쓴다. 따옴표가 많으면 파일로 써서 `git commit -F`.
- 코드 주석은 영어, 주변 코드의 밀도와 말투를 따른다. 사용자에게 보이는 문구는 한국어.
- 새 스크립트는 해당 어셈블리 폴더에 둔다([STRUCTURE](../Architecture/STRUCTURE.md)). 새 폴더가 필요하면 새 asmdef 여부를 먼저 정한다.
- Unity 밖에서 만든 파일(스크립트, Assets 아래 문서)에는 `python3 Tools/Generators/mkmeta.py <경로>`로 `.meta`를 만든다. GUID는 경로의 md5라 다시 만들어도 같다.
- 씬·프리팹·재질을 Unity 없이 만들어야 하면 `Tools/Generators/gen_scenes.py`의 방식(결정적 GUID, 내장 메시 fileID)을 따른다. **Unity에서 이미 저장된 자산은 생성기로 덮어쓰지 않는다.**
- 네트워크 호환이 깨지는 변경: `SteamSession.Protocol` 증가, 패킷 구조 변경 시 `MotionProtocol` magic 증가, Core 테스트 추가.
- 사용자가 요청하지 않은 대형 전환(URP 도입, uGUI 도입, 다른 네트워크 프레임워크)을 끼워 넣지 않는다.

## 3. 테스트

| 환경 | 명령 | 내용 |
|---|---|---|
<<<<<<< HEAD
| Linux / 클라우드 AI | `Tools/run-tests-linux.sh` | **어셈블리 경계 검사**(Steam은 Network·Bootstrap에만, `Assets/Scripts`는 래그돌을 참조하지 않음) + Core 테스트 + 모의 Steam 세션 테스트. Mono가 없으면 apt로 설치 |
=======
| Linux / 클라우드 AI | `Tools/run-tests-linux.sh` | **어셈블리 경계 검사**(Steam은 Network·Bootstrap에만, `Assets/Scripts`는 래그돌을 참조하지 않음) + 장애물 시계 검사 + (R526) 이름으로 찾는 효과 셰이더가 빌드에 들어가는지(`VfxShaderKeep`) + Core 테스트 + 모의 Steam 세션 테스트. Mono가 없으면 apt로 설치 |
>>>>>>> main
| 〃 | `Tools/run-tests-linux.sh --compile` | 위 + **Roslyn**(.NET 8 SDK, 없으면 apt로 설치)으로 Steamworks.NET 원본 소스(고정 커밋)와 Unity 참조 DLL(NuGet `UnityEngine.Modules` 2021.3)에 대해 Core·Network·Game·Gameplay·Bootstrap·RagdollLab·PawnRush 컴파일. 에디터 코드는 폰 러시 코스(`Assets/Scripts/PawnRushEditor`)만 NuGet `Unity3D.SDK` 2021.1의 `UnityEditor.dll`로 컴파일(R68), Input/·나머지 에디터 코드는 제외 |
| Windows (Unity 설치) | `./Tools/Test-NetworkCore.ps1` | Core + 세션 테스트 (Unity 내장 Mono 사용) |
| 〃 | `./Tools/Test-NetworkCompile.ps1 -SteamRuntimeSources <PackageCache의 Steamworks Runtime>` | 실제 Unity DLL로 컴파일(09-26부터 랩 Steam 다리 `RagdollLabSteam`과 랩 빌더도 asmdef 참조 그대로). 이 PC: `-SteamRuntimeSources Library/PackageCache/com.rlabrecque.steamworks.net@6fb66c768572/Runtime` |
| 〃 (래그돌 물리) | 프로젝트 사본 → `Unity.exe -batchmode -nographics -projectPath <사본> -executeMethod ChessFight.RagdollLab.Editor.RagdollLabBuilder.BuildPlayerBatch -labOut <사본>\build` → `RagdollLab.exe -batchmode -nographics -ragdollAutoTest report.txt` (`-ragdollQueenHillOnly`로 퀸 오브 더 힐 점검만, `-ragdollOnly Climb,ClimbBugs`처럼 묶음 이름으로 일부만(`-ragdollAutoTestOnly`도 같음; R513 폰 러쉬 점프 · 다이빙 반복 측정은 `PawnRushMove`), `-ragdollFeel <폴더>`로 조작감 녹화) | **실제 PhysX로 도는 래그돌 자동 점검.** 에디터가 같은 프로젝트를 열고 있으면 배치 모드를 못 쓰므로 사본(`Assets`·`Packages`·`ProjectSettings`·`Library`, 약 210 MB)에서 한다. 결과 기준: [RagdollLab README "자동 점검"](../RagdollLab/README.md#자동-점검). 사람의 Unity 확인을 대신하지 않는다 |
| Windows (프로젝트 사본, 실제 물리 · R660) | `./Tools/Run-CarriageYardBots.ps1 [-Runs 4] [-Zone 1\|2] [-NoCapture]` | 이 PC의 사본(`C:\유니티\ChessFight_TestCopy`, git 밖)을 이 폴더와 맞춘 뒤(robocopy, 사본의 Library는 그대로) 배치 모드 Play로 **왕실 마차뜰 시험 봇**: 래그돌 폰 12명이 1 · 2구역을 여러 번 달리며 넘어짐 · 시간 · 끼임 · 튕김 · 몸이 무언가 속에 든 것을 재고 사진을 남김(`<사본>/Logs/CarriageYardBots`). 2구역(R661)은 봇이 컨베이어를 뛰어 건너고 짐더미 줄의 빈칸을 찾아간다(조심하는 봇은 빈 벨트 · 열려 있을 빈칸만). R662부터 크레인 짐을 뛰어넘거나 기다리고 승강대 판을 골라 탄다; `crossings.csv`에 크레인 앞 · 승강대 입구 · 판 위 기다림(`crane_wait` · `hoist_wait` · `plate_wait`)과 타고 내려옴, `trace.csv`는 첫 판 80초 전체. 원본 에디터를 켜 둔 채로 돌린다. 사람 · 온라인 시험이 아니다([마차뜰 §16 · §17 · §18](../PawnRush/ROYAL_CARRIAGE_YARD.md)). 사본 경로에 한글이 있어 스크립트는 UTF-8 BOM이어야 한다([PITFALLS 58](PITFALLS.md)) |
| Windows (프로젝트 사본, 그래픽 · R719) | `./Tools/GrdProbe/Run-GrdProbe.ps1 [-Mode baseline\|ab\|sweep] [-Only courses,minigames]` | 사본을 맞추고(복사한 Library의 `ilpp.pid` · `EditorInstance.json` · 잠금 파일을 지움 — [PITFALLS 53](PITFALLS.md)) GRD 도구를 사본에만 넣어 배치 모드로 돌린다: 왕의 서재 세 구도에서 GRD 끔 · 켬 · 가림 컬링을 번갈아 잼(카메라 1회 그리기의 CPU · GPU 합계 · 게임 루프, GRD 통계), 같은 구도 사진의 픽셀 차이 · 분홍, 빠른 회전 · 문 통과, 장면 전체 사진. 결과 `<사본>/Logs/GrdProbe/<mode>`. 실제 FPS · 플레이어 빌드가 아니다([GPU_RESIDENT_DRAWER](GPU_RESIDENT_DRAWER.md)) |
| 컴파일러 없음 | `python3 Tools/Generators/check_braces.py` | 괄호 균형만 확인 |
| 이 PC Unity (승규 님 PC, R71) | Unity MCP 다리(MCP for Unity 10.2.0, `C:/Work/ChessFight`가 연 에디터, 포트는 `~/.unity-mcp/unity-mcp-port-*.json`, 보통 6401)에 TCP로 붙어 `refresh_unity`(컴파일) → `read_console`(오류) → `manage_editor play` → `execute_code`(예: `PawnRushSkillProbe.Run("all")`) → `manage_camera screenshot`(`Temp/Captures`) | **열린 에디터에서 바로 돌려 보고 재기.** 패키지 줄(`com.coplaydev.unity-mcp`)은 그 PC의 `Packages/manifest.json`에만 두고 **커밋하지 않는다**. 커밋 뒤 동기화 훅이 `C:/Work`로 옮긴 다음 **별도 명령으로** 새로고침한다(같은 명령에 넣으면 옛 코드로 컴파일). 사람의 Unity 확인을 대신하지 않는다 → [Skills README](../Skills/README.md#자동-시험-도구-ai용-사람도-가능) |
<<<<<<< HEAD
=======
| Makebot2 PC Unity (R748, 11-21) | 저장소 폴더(`Documents/GitHub/ChessFight`)를 연 에디터에 MCP for Unity **v10.2.0**(`"com.coplaydev.unity-mcp": "https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#v10.2.0"`). 이 버전은 기본이 HTTP라 TCP 포트를 안 연다 → **Window → MCP for Unity → Toggle MCP Window → Transport: Stdio → Start** 한 번(사람이). 그러면 `127.0.0.1:6400`, 상태 파일은 `~/.unity-mcp/unity-mcp-status-*.json`(포트 파일 아님). 붙는 법: 연결하면 `WELCOME UNITY-MCP 1 FRAMING=1\n` 한 줄, 그 뒤 8바이트 big-endian 길이 + JSON `{"type":"execute_code","params":{"action":"execute","code":"return …;"}}` · `{"type":"manage_editor","params":{"action":"play"}}`. 캡처는 `execute_code`에서 `ScreenCapture.CaptureScreenshot("Temp/Captures/x.png")` | 패키지 줄 · `packages-lock.json` 변경은 **커밋하지 않는다**(R71과 같음). 저장소 폴더 그대로라 동기화 훅 없음 — 파일을 고치면 에디터가 바로 다시 컴파일. 사람의 Unity 확인을 대신하지 않는다 |
>>>>>>> main

- 현재 기준(R497): **Core 162개, 세션 55개**, 래그돌 자동 점검 **56 통과 / 0 실패(09-27, `JY-ragdoll_v2`)**. 테스트 수가 줄면 삭제된 기능의 전용 검사인지 확인하고 근거를 남긴다. R497은 폐기 Queen 지도 검사2개만 제거했다.
- **새 래그돌 점검은 빌드한 플레이어에서 한 번 이상 돌려 보고 커밋한다.** Unity 없이 쓴 점검 9개가 처음부터 실패했고 그중 4개는 점검이 틀렸다([PITFALLS 21](PITFALLS.md)).
- 테스트 파일: `Tests/Network/NetworkCoreTests.cs`, `SessionFlowTests.cs`, `FakeSteam.cs`(Steam/Unity API 모사). 새 Steam API를 쓰면 `FakeSteam.cs`에도 스텁을 추가한다.
- 테스트 통과는 **Unity 실행 검증이 아니다.** Unity·Steam에서만 확인할 수 있는 항목은 [VALIDATION](../Network/VALIDATION.md) 최상단에 '미확인'으로 추가하고 사용자에게 확인 방법을 알려준다.

## 4. 끝낼 때

[HANDOFF §8 작업 종료 체크리스트](../../HANDOFF.md#8-작업-종료-체크리스트)를 그대로 따른다. 특히:

- `Docs/Project/REQUIREMENTS.md`에 요청 한 줄
- `HANDOFF.md` §1·§2·§3 갱신
- 바꾼 분야 문서 갱신
- 커밋 → `git push -u origin main` ([HANDOFF §1](../../HANDOFF.md), R66)

## 5. 사용자에게 보고할 때

GPT·Claude 연결 도구는 [Tools/AiBridge](../../Tools/AiBridge/README.md)를 따른다. **기본은 계정 로그인(R308)**: `Setup.cmd`에서 Codex(ChatGPT)·Claude Code(Claude 계정) 로그인, `Start.cmd`에서 요청 입력. API 키를 자식 프로그램에 전달하지 않으며 토큰은 공식 CLI가 관리한다. 요청·답변 파일로 교환하고 참고 문서는 `--context`로 명시한다. 원래 [API 방식(R307)](../../Tools/AiBridge/API.md)은 `Setup-Api.cmd`·`Api.cmd`로 분리했다. `.local/`·`runs/`는 Git 제외. 자동 시험은 `node --test Tools/AiBridge/cli-bridge.test.mjs Tools/AiBridge/bridge.test.mjs`, 기존 API 키 저장 시험은 `launcher.test.ps1`. `Start.ps1 -Check`는 두 계정 상태만 보며 모델 호출은 하지 않는다. 실제 계정 전달 시험은 짧은 GPT → Claude → GPT 3회까지 AI가 관찰했고 사용자 확인은 Claude 로그인 완료 응답까지다. 게임의 Unity·Steam 확인을 대신하지 않는다.

- 한국어로 쓰고, 무엇을 했는지 → 확인한 것과 못 한 것 → 사용자가 Unity에서 볼 것 순으로 쓴다.
- 확인하지 못한 것을 됐다고 쓰지 않는다. "테스트 통과"와 "Unity에서 동작"을 구분한다.
