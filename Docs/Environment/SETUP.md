# 개발 환경 설정

## 1. 버전과 패키지

| 항목 | 값 |
|---|---|
| Unity | **6000.3.11f1** (`ProjectSettings/ProjectVersion.txt`). 다른 버전으로 열지 않는다 |
| 플랫폼 | Windows x64 (확인된 유일한 플랫폼) |
| Steamworks.NET | 2025.164.1, git 커밋 `c21a8f0e31c56ae8707130967faf491f7dd7c0d8`에 고정 |
| Input System | **설치하지 않는다**(2026-09-25, R20 `JY-lobby`). 설치돼 있으면 Unity가 켤 때마다 "native platform backend not enabled" 창을 띄우고, 켜면 HUD 클릭이 죽는다. 입력은 Active Input Handling = Old |
| uGUI (`com.unity.ugui`) | **없다.** UI는 UI Toolkit |
| URP | `com.unity.render-pipelines.universal` 17.3.0(R151, `urp-conversion` 브랜치 — `Packages/manifest.json`에 그 줄이 있어야 함). `Settings/PC_RPAsset`(PC 품질, Forward+)·`Mobile_RPAsset` |
| Multiplayer Center | 템플릿 기본. **UGS를 쓴다는 뜻이 아니다** |
| Steam App ID | 480 (루트 `steam_appid.txt` · `SteamSession.DevAppId`). 출시 전에 자체 App ID로 둘 다 바꾼다. 모든 Windows · Linux 빌드는 exe 옆에 이 파일을 받는다(`SteamAppIdBuildStep`, R523) |

manifest/lock은 커밋되어 있어 Pull하면 Unity가 복원한다. 복원이 실패하면 메뉴 `ChessFight > Setup > Install dependencies`로 설치하고, **바뀐 manifest/lock을 커밋한다**(Discard 금지).

## 2. 처음 열기

1. Git for Windows와 **Git LFS**를 설치한다. 명령줄을 쓰면 `git lfs install`을 한 번 실행한다(GitHub Desktop은 자동).
2. 원하는 브랜치를 Pull한다(`Network` 또는 `main`). **Unity가 여는 폴더와 Pull한 폴더가 같은지 확인한다.**
3. Unity Hub에서 6000.3.11f1로 연다. 패키지 복원과 컴파일을 기다린다.
4. Steam 클라이언트를 실행하고 로그인한다.
5. 메뉴 `ChessFight > Scenes > Intro (online flow)` 또는 `Lobby (online)`를 열고 Play한다.
   - `King Rush (offline playtest)`와 `Ragdoll Test (offline)`는 Steam 없이 바로 시험된다.

## 3. Unity 메뉴 (`Scripts/Editor/NetworkSetup.cs`)

| 메뉴 | 동작 |
|---|---|
| `ChessFight/Setup/Install dependencies` | Steamworks.NET을 UPM Client API로 설치(Input System은 설치하지 않음) |
| `ChessFight/Setup/Report input backend` | 현재 입력 설정과 백엔드를 Console에 출력 |
| `ChessFight/Development/Setup/Get speech files` | 말을 말풍선의 글자로 바꾸는 파일 넷(260 MB, git에 없음)을 받는다(R1193, §4). 빌드를 뽑는 PC에서 한 번만 |
| `ChessFight/Scenes/…` | Intro, Lobby, King Rush, Ragdoll Test 열기 |
| `ChessFight/Development/Network/Build Windows development test` | **File › Build Profiles에 켜 둔 장면 전체**(`EditorBuildSettings`)로 x64 개발 빌드 → `Builds/NetworkTest/ChessFight.exe` |
| `ChessFight/Development/Network/Build Windows release test` | 같은 장면으로 개발 빌드가 아닌 x64 빌드 → `Builds/ReleaseTest/ChessFight.exe`. **다른 사람에게 보낼 때는 이것**(§4). 창 없이: Unity `-batchmode -quit -projectPath <폴더> -executeMethod ChessFight.Editor.NetworkSetup.BuildRelease -logFile <로그>` |

`InputSettingsGuard`(`[InitializeOnLoad]`)는 uGUI가 없는 동안 Active Input Handling을 Old로 되돌린다. 되돌렸다면 **Unity를 완전히 재시작**해야 적용된다.

## 4. 빌드 배포

- 다른 사람에게는 release test 빌드의 **폴더 전체**(`Builds/ReleaseTest`)에서 `ChessFighter_BurstDebugInformation_DoNotShip` 폴더만 빼고 보낸다(exe만으로는 실행되지 않는다). 개발 빌드(`Builds/NetworkTest`)는 `ChessFight_Data/boot.config`에 빌드한 PC의 내부망 주소가 들어가므로 자기 PC에서만 쓴다. `Builds/`는 git 대상이 아니다.
- **말풍선 글자 파일(R1193): 빌드를 뽑는 PC에서 한 번만** 메뉴 `ChessFight > Development > Setup > Get speech files`를 누른다(또는 `Tools\Get-SpeechFiles.ps1`, 260 MB). 그 뒤로 그 PC에서 만드는 빌드에는 저절로 들어간다. 안 받고 뽑으면 끝날 때 Console이 경고하고, 게임은 그대로 되지만 말풍선에 점 세 개만 뜬다. 이미 뽑은 빌드에는 `Tools\Get-SpeechFiles.ps1 -Build <exe가 있는 폴더>`. `ChessFight_Data/StreamingAssets/SpeechLicenses.txt`(출처와 라이선스)는 빌드에서 지우지 않는다.
- **장면 목록은 하나다(R1159):** 빌드 메뉴가 따로 갖고 있던 목록에 튜토리얼과 연습장이 빠져 있어서, 이 메뉴로 만든 빌드에는 둘 다 없었다(로비의 연습장 버튼이 눌리지 않는다). 지금은 Build Profiles의 목록을 그대로 쓴다.
- Unity의 **File › Build Profiles**로 다른 폴더에 뽑아도 된다. R523부터 빌드 후처리 `SteamAppIdBuildStep`이 `steam_appid.txt`(480)를 exe 옆에 복사한다(R523 전에는 위 메뉴만 복사해서, Build Profiles 빌드는 Steam이 켜져 있어도 연결하지 못했다 — [PITFALLS 72](PITFALLS.md)). 파일이 없는 R523 전 빌드는 exe 옆에 루트의 `steam_appid.txt`를 넣으면 된다.
- 빌드가 Steam에 연결하지 못하면 Player.log(`%USERPROFILE%\AppData\LocalLow\DefaultCompany\ChessFighter\Player.log`)에서 `[ChessFight] Steam 초기화 실패` 줄(Steam이 준 이유)을 본다.
- 테스터에게 새 빌드를 줄 때마다 **Player Settings › Version을 올린다.** 로비의 `build` 값이 달라져 옛 빌드가 "게임 버전이 다릅니다" 안내를 받는다.
- 개발 빌드는 build 값에 `-dev`가, 팀에 남는 보통 빌드(시험 스위치 둘이 모두 켜진 빌드, R1197)는 `-test`가 붙는다. 꼬리표가 다른 빌드끼리는 만나지 않는다. 심사 · 출시 빌드에는 꼬리표가 없다.

- **빌드 시간(R981):** 셰이더 · 그래픽 설정이 바뀐 뒤의 첫 빌드는 셰이더 변형을 새로 컴파일해서 오래 걸린다(그 뒤로는 `Library/ShaderCache`로 몇 분). 오래 걸리면 `Library/LastBuild.buildreport`의 단계별 시간과 빌드 로그의 `After scriptable stripping` 줄을 본다 — 11.30 빌드가 3시간 넘게 걸린 까닭은 라이트맵 모드 '전부 유지'였다([PITFALLS 128](PITFALLS.md)). 첫 빌드는 취소하지 말고 끝까지 두는 편이 낫다(다음이 빨라짐). 시험용 빌드는 Mono로 충분하다(IL2CPP는 C++ 컴파일만큼 더 걸린다).

## 5. Git 설정 (한 번만)

```text
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
```

`.gitattributes`에 Unity YAML 병합 드라이버와 LFS(`.fbx .png .psd .wav` 등)가 지정되어 있다.

## 6. 두 PC 테스트 준비

- **서로 다른 Steam 계정**의 두 PC. 같은 계정으로 Editor와 exe를 띄운 것은 두 사용자 검증이 아니다.
- 두 PC 모두 **같은 커밋**(프로토콜 v2 이상)이어야 서로 찾는다.
- 절차는 [Network/README](../Network/README.md) '가장 빠른 2인 테스트'.
