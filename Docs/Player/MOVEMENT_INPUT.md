# 플레이어 입력과 이동

사용자 요구(R2): 캐릭터 이동은 **Unity 6 권장 Input System**으로. 다만 클릭 문제(R8) 때문에 **지금 실제로 쓰는 입력은 레거시 Input Manager**다. 구조는 Input System으로 바로 바꿀 수 있게 되어 있다.

## 1. 입력 경로

```text
키보드·마우스·패드
   │
   ▼
IMoveInputSource.Read() → MoveIntent { Move(Vector2), Jump(누른 순간), Shove(누른 순간), Grab(누르는 동안) }
   │   ├─ LegacyMoveInputSource     ← 현재 사용 (Active Input Handling = Old)
   │   └─ InputSystemMoveSource     ← 패키지 있음 + 백엔드 켜짐일 때만 (Scripts/Input, 자기 등록)
   │
   ├─ 온라인(경기): NetworkRuntime → MovementGate 확인 → SteamMotion.Update(x, z, jump)
   │                (로비는 메뉴라 MovementGate가 항상 false, 2026-09-25 R19)
   │                     → 호스트 판정 PawnMotor (평면, Shove/Grab 무시)
   └─ 오프라인(KingRush·RagdollTest 직접 Play): PlaytestSpawner → CharacterCommand(월드 좌표)
                         → ICharacterDriver.SetCommand → PlaytestCharacter 또는 래그돌
```

| 입력 | 키 | 패드 |
|---|---|---|
| Move | WASD, 방향키(Input System) | 왼쪽 스틱 |
| Jump | Space | A |
| Shove(밀치기) | 마우스 왼쪽 | RT |
| Grab(잡기) | 마우스 오른쪽 누르고 있기 | LT |
| Emote(감정표현, R967 · R1135) | Ctrl+1 ~ Ctrl+5(숫자 줄 · 숫자판), **상점에서 그 기물의 칸에 놓은 것이 나온다**(빈칸이면 아무것도 안 나옴) — `EmoteKeys` → `MoveIntent.Emote` → `CharacterCommand.Emote` → `PawnInput.emote`. 채팅 · 메뉴 · 마우스를 쓰는 창이 떠 있으면 안 읽음. Ctrl을 누른 동안 숫자 키를 쓰는 다른 것은 반응하지 않는다. Unity 에디터 Play 중에는 `PlayModeEmoteKeys`가 창 메뉴의 Ctrl+숫자보다 먼저 받아 넘김 ([EMOTES §5.1](../Project/EMOTES.md)) | 십자 ↑의 휠 |
| 스프레이 · 연습장 탈것(R1135) | G(장착한 스프레이를 발밑에), B(연습장에서 고른 탈것 타기 · 내리기). 설정 → 조작에서 바꾼다(`GameKey.Spray` · `YardRide`) | 십자 ←, B |
| 눈(R1159 ②) | 잡기 키(우클릭)를 연습장의 눈 위에서: 한 번 누르면 눈덩이를 뭉치고, 떼지 않으면 큰 덩어리를 만들어 굴리고, 뭉친 뒤 다시 누르고 있으면 돌을 숨긴다. 던지기는 밀치기 키를 누르고 있다가(조준) 떼기. 누르는 순간에 잡기인지 눈인지 정한다(`YardSnow.TakesRight` → `YardSeat.Snow`). 12-24의 Q 키(`GameKey.Snow`)는 없앰 | 없음 |
| 기타 | Esc(경기 나가기), R(체크포인트로), Backspace(처음부터), F8(지연 시뮬, 개발), 아무 키(인트로) | §1-1 |

기타 키는 `LegacyKeys.Down/AnyDown`으로 읽는다(레거시가 꺼져 있어도 예외를 삼킨다).

**입력기(IME, R530):** 게임 중에는 한국어 입력기를 끈다(`ImeGuard`, `Input.imeCompositionMode = Off`). 채팅 · 이름 · 방 번호 입력칸(`ImeGuard.Watch`)에 키보드가 있을 때만 켠다. 입력기가 켜져 있으면 Windows 한국어 입력기의 "Shift+Space = 한/영 전환" 설정이 질주 중 점프(Shift+Space)의 Space를 가져갔다(PITFALLS 77). 새 텍스트 입력칸은 `ImeGuard.Watch`에 등록한다.

### 1-1. 엑스박스 컨트롤러 (R1233, 메뉴는 R1237, 2026-12-30, 연결만 사용자 확인)

`Game/GamePad.cs`가 매 프레임 가장 먼저(`GamePadDriver`, 실행 순서 -20000) XInput을 읽고, `GameSettings.Held/Pressed/Move/Sprint/LookX/LookY`에 답을 보탠다. 그래서 폰 러쉬, 소드 파이트, 연습장, 튜토리얼은 패드를 따로 모른다. 프로젝트의 입력 설정(Active Input Handling = Old, `InputManager.asset`)과 네트워크 패킷은 그대로다.

| 버튼 | 경기 중 | 커서가 있는 화면(로비, Esc 메뉴, 승진 카드, 경기 명단) |
|---|---|---|
| 왼쪽 스틱 | 이동(기울인 만큼), 누르면(L3) 멈출 때까지 질주 | 기울인 쪽의 버튼으로 옮겨 감. 설정 값 위에서는 좌우로 값을 바꿈 |
| 오른쪽 스틱 | 카메라, 누르면(R3) 채팅 | 스크롤, 도감과 상점의 기물 돌리기, 로비에서 누르면(R3) 채팅 |
| A | 점프 | 고른 버튼 누르기. 글자 칸이면 화면 키보드 |
| B | 끼었을 때 되돌아가기(길게), 연습장 탈것 | 뒤로(Esc). 매칭 중에는 길게 누르면 매칭 취소 |
| X, Y | 기물 스킬, 두 번째 스킬 | 화면 키보드에서 지우기, 띄어쓰기 |
| RT, LT | 다이빙과 칼 베기, 잡기와 세 번째 스킬(소드 파이트). 비숍이 적에게 밧줄을 걸고 있는 동안만 **LT 왼쪽, RT 오른쪽** 패대기(R1250) | 설정의 다음, 이전 쪽. 상점 크게 보기의 확대, 축소 |
| LB, RB | 질주(누르는 동안), 소드 파이트 궁극기. 관전 중에는 이전, 다음 사람 | 로비와 설정의 이전, 다음 탭 |
| 십자 ↑ ← → ↓ | 감정표현 휠, 스프레이, 누르고 말하기, 메롱(연습장에서는 출발점으로) | 왼쪽 스틱과 같음 |
| View, Menu | 경기 명단, Esc 메뉴 | 경기 명단, Esc |

- **메뉴는 버튼에서 버튼으로 옮겨 다닌다**(R1237, `Game/PadFocus.cs`, 사용자 "마우스 포인터로 움직이는게 아니라 컨트롤러로 다 움직여야 해"). 고른 버튼은 **그 버튼 자체가 은은하게 밝아진다**(`PadRing`). 빛은 글자 **아래**에 깔린다: 글자까지 덮으면 꺼진 버튼처럼 보인다. 나무판 버튼은 `WalnutPlate.Kindle`이, 설정의 값은 줄 전체가(`Rowed`), IMGUI 버튼은 판과 글자 사이에서 `PadRing.Glow(이름)`을 물어 스스로 칠한다(사용자 "금색 테두리 안해도 돼고 그냥 버튼 위에 표시만 하면 되잖아 그리고 A B표시도 안해도 돼"). 테두리와 A, B 표시는 다시 넣지 않는다. 탭 양 끝의 LB, RB, LT, RT 표시도 없앴다("LB RB 이런식으로 표시 안해줘도 돼"). 커서는 보이지 않는다.
  - **새 UI Toolkit 화면은 할 일이 없다.** 보이고, 켜져 있고, 가려지지 않은 `Button`과 `TextField`를 모든 패널에서 마우스와 같은 방법(`Pick`)으로 찾아, 기울인 쪽에서 가장 가까운 것으로 간다. 밖에서 알 수 없는 것만 말한다: 버튼이 아닌데 눌리는 것 `Mark`, A로 잡아 좌우로 바꾸는 값 `Adjust`, 스크롤되는 창 `Scroller`, LB와 RB로 넘기는 탭 `Tabs`(LT와 RT는 `triggers`), 글자 칸 `Text`, 처음 고를 것 `First`, 지금 이것으로 `To`.
  - **IMGUI 화면은 그릴 때마다 `PadFocus.Offer(이름, 자리)`를 불러야 한다**(Esc 메뉴, 승진 카드, 소드 파이트 기물 고르기와 결과). 하나라도 있으면 그 아래 UI Toolkit 화면은 고를 수 없다.
  - **진짜 커서는 옮기지도 누르지도 않는다**(사용자 "마우스가 같이 따라가면서 패드랑 같이 움직였어"; 처음에는 보이지 않는 커서를 고른 것 위로 옮겼고, 숨김이 풀리면 그대로 보였다). 커서는 제자리에 숨어 있고, 누름은 화면의 종류마다 따로 간다:
    - UI Toolkit: 고른 것 위에 마우스가 있는 것과 같은 이벤트를 `PadFocus`가 그 패널에 보낸다(올림, 누름, 뗌). 화면은 할 일이 없다.
    - IMGUI: `Offer`와 함께 `PadFocus.Took(이름)`이 참이면 눌린 것이다. 마우스가 올라왔는지는 `PadFocus.Under(이름, 마우스가 올라왔나)`로 묻는다.
    - 마우스를 직접 읽는 화면(시작 화면, 이름): `PadFocus.Took(요소)`, 눌린 동안은 `Holds(요소)`.
    - 매 프레임 커서를 보이게 하는 곳은 `&& !PadFocus.Active`를 붙인다. 아니면 깜빡인다.
  - **설정 값은 A로 잡은 뒤에만 좌우로 바뀐다**(사용자 "L을 왼쪽으로 가고 싶어도 안가 이런 조절 하는 건 a를 누른 후 조절을 할 수 있게 해"). 잡기 전에는 버튼처럼 스틱이 지나간다. 잡으면 줄이 더 밝아지고 막대의 손잡이가 커진다(`PadFocus.InHand` 클래스, `Walnut.uss`). A나 B로 놓고(그 B는 창을 닫지 않는다), 위아래로 가면 놓으면서 옮겨 간다. 값은 바꾸는 즉시 저장된다.
  - **B를 길게 눌러 매칭 취소**(사용자 "B키로 꾹 눌르면 되게 해"): 매칭 취소 버튼을 누를 수 있는 화면이 매 프레임 `GamePad.HeldToCancel(out 얼마나)`를 부른다. 0.8초를 채우면 한 번 참이고, 그동안 버튼이 왼쪽부터 차오른다(`WalnutPlate.Fill`, IMGUI는 `Touch.Fill`). 이것을 부르는 화면에서는 짧은 B(뒤로)가 누를 때가 아니라 **뗄 때** 나간다. 위에 카드나 창이 떠 있으면 부르지 않으므로, B로 창을 닫고 계속 누르고 있어도 취소되지 않는다.
  - 메뉴가 열린 뒤 0.22초 동안은 A를 받지 않는다(점프하던 A가 막 뜬 승진 카드를 고르지 않게).
- **화면 키보드**(R1237, `Game/PadKeyboard.cs`): 채팅, 이름, 방 번호, 친구 채팅 칸에서 A. 한국어는 `Core/HangulKeys.cs`가 낱자를 합친다(Windows 입력기를 쓰지 않음). X 지우기, Y 띄어쓰기, LB 쌍자음과 대문자, RB 한글과 영어(러시아어판은 러시아어와 영어), Menu 완료나 보내기, B 닫기. 방 번호는 숫자만. 진짜 키보드나 마우스를 쓰면 닫힌다.
- **화면이 어느 쪽인지**는 커서가 잠겼는지로 안다(`InMenu`). 클릭을 기다리는 경기 화면은 `GameWaits()`를 불러 메뉴가 아니라고 말하고, 패드를 만지면 커서를 잠근다.
- **키보드와 패드는 누르는 즉시 서로 바뀐다**(`LastUsed`, 사용자 "키보드를 아무 키나 누르면 키보드로 전환 되고 패드로 누르면 바로 패드로 전환 될 수 있게 해"). 키보드의 아무 키, 마우스 움직임과 클릭은 키보드와 마우스로, 패드의 버튼이나 스틱은 패드로. 스틱을 기울인 채 키를 누르면 키보드로 바뀌고, 그 스틱을 놓았다 다시 기울이거나 패드 버튼을 눌러야 패드로 돌아온다(표시가 왔다 갔다 하지 않게).
- **화면의 키 표시**는 마지막에 쓴 것을 따른다(`Showing`). `GameSettings.KeyCap`과 `HudKeys`가 바꿔 주므로 새 안내는 키 이름을 글자로 쓰지 말고 `KeyCap`을 쓴다.
- **비숍 밧줄**이 휠을 가져가면(`TakeReel`) 십자 ↑ ↓가 휠이 되고 감정표현과 출발점은 쉰다. 적이 줄에 걸려 있는 동안은 방아쇠의 좌우가 바뀐다(R1250, `GamePad.TakeSides`, `OrbitCamera.SidesTaken`): 마우스는 왼쪽 버튼이 왼쪽 패대기인데, 평소의 짝(RT = 왼쪽 버튼)을 그대로 두면 오른쪽 방아쇠가 왼쪽으로 친다. 바뀌는 순간 누르고 있던 방아쇠는 뗄 때까지 무시한다.
- 메뉴에서 누른 버튼이 경기로 넘어가지 않게 뗄 때까지 무시한다(`heldBack`). 창이 뒤에 있으면 읽지 않는다. 에디터에서는 Game 창이 선택되어 있어야 읽으므로, 에디터가 앞에 있을 때 버튼을 누르면 Game 창을 선택한다(R1236, `WakeGameView`; 그 누름은 다른 일을 하지 않는다).
- 테스트 App ID 480에서는 Steam이 게임의 XInput을 가로채 "없음"이라고 답하므로, 빈 자리는 Windows의 `xinput1_4.dll` 사본으로 다시 읽는다(R1236, `XInputPad.PastSteam`). 진짜 App ID에서는 Steam이 넘겨주는 패드를 그대로 읽는다.
- Unity의 Input Manager도 패드의 A를 Submit으로 UI Toolkit에 준다. 그대로 두면 한 번에 두 버튼이 눌려, 패드를 쓰는 동안 `GuardFocus`가 막는다. 새 `UIDocument`를 `RuntimePanels.Create` 없이 만들면 직접 불러야 한다.
- 시험: 에디터에서 `XInputPad.Pretend`에 가짜 패드를 넣으면 진짜 커서를 건드리지 않고 버튼을 확인한다(`LobbyTabsCapture` 40번대와 메뉴의 43번대, `YardMenuCapture`의 p와 pr). 43번대는 화면마다 스틱으로 닿지 못하는 버튼이 있으면 오류로 적는다(`PadFocus.Reach`). 새 화면을 만들면 여기에 한 단계를 더한다.
- 설정은 설정 → 조작 → 컨트롤러(`pad`, `padsens`, `padinvert`, `paddead`; 커서 속도는 R1237에 없앰). 버튼은 바꿀 수 없다. 버튼 안내는 그다음 쪽 "컨트롤러 버튼"(R1235, `Game/PadPage.cs`)이라, 위 표를 바꾸면 `PadPage.Modes()`도 고친다.
- **아직 없음:** 진동, 버튼 바꾸기, 연습장의 개발자 창(F2 스킬 창 등)에서 고르기, 문장 속에 굳어 있는 "좌클릭", "WASD" 같은 말의 교체, Steam 상점의 컨트롤러 지원 표시.

## 2. 파일

| 파일 | 역할 |
|---|---|
| `Game/MoveInputSource.cs` | `MoveIntent`, `IMoveInputSource`, `MoveInputSources`(등록·생성), `LegacyMoveInputSource`, `LegacyKeys` |
| `Game/PadFocus.cs` · `Game/PadRing.cs` | R1237 메뉴에서 고르기와 옮겨 가기, 고른 버튼을 밝히기(§1-1) |
| `Game/PadKeyboard.cs` · `Core/HangulKeys.cs` | R1237 화면 키보드와 한글 조합(§1-1) |
| `Game/GamePad.cs` · `Game/XInputPad.cs` | R1233 컨트롤러(§1-1). `XInputPad`는 XInput을 읽기만 하고 시험장 `LabGame`의 2P도 같이 쓴다(R1233에 `RagdollLab`에서 옮김) |
| `Game/EmoteKeys.cs` | R967 감정표현 키 Ctrl+1 ~ 5(`Pressed` · `CtrlHeld` · `Blocked` · 에디터의 `EditorPress`), 키 → 감정표현은 상점에서 놓은 대로(R1135, `CourtCloset.NativeKey`). 네트워크 · 봇 · 기록은 전처럼 Core `EmoteSlots`의 번호를 쓴다 |
| `Input/InputSystemMoveSource.cs` | `ChessFight.Game.Input` 어셈블리(`CHESSFIGHT_INPUTSYSTEM`). `ENABLE_INPUT_SYSTEM`이 없으면 null을 돌려 레거시로 넘긴다. Shove/Grab 액션은 없어도 동작 |
| `Resources/ChessFightControls.inputactions` | `Gameplay` 맵: Move, Jump, Shove, Grab |
| `Bootstrap/NetworkRuntime.cs` | 온라인 입력 소유, `MovementGate`(로비: 항상 정지 / 경기: 창 비활성이면 정지) |
| `Gameplay/Playtest/PlaytestSpawner.cs` | 오프라인 입력 → `CharacterCommand`. 카메라가 위아래로만 기울어 화면 위 = 월드 +Z |

## 3. Input System 백엔드로 되돌리는 방법 (지금은 하지 않는다)

1. `com.unity.ugui` 설치
2. 씬에 `EventSystem` + `InputSystemUIInputModule` 추가(또는 UI Toolkit 이벤트 경로 검증)
3. 그다음에 Active Input Handling을 Both로. `InputSettingsGuard`는 uGUI가 있으면 간섭하지 않는다
4. 클릭·번호 입력·친구 패널을 전부 다시 확인

순서를 바꾸면 HUD가 통째로 안 눌린다([PITFALLS #1](../Environment/PITFALLS.md)). 결정 [U2](../Project/DECISIONS.md).

## 4. 이동 모델 두 가지

| | 네트워크 `PawnMotor` | 오프라인 `PlaytestCharacter` |
|---|---|---|
| 어디서 | 현재 네트워크 경기(로비 대기실은 R19부터 이동 없음) | KingRush·RagdollTest 직접 Play |
| 방식 | 수식(평면, 충돌 없음), 호스트 권위 | CharacterController(**임시품**) |
| 동작 | 이동·점프 | 이동·점프·밀치기·잡기 흉내·장애물에 밀림 |
| 수치 | 속도 6, 점프 7, 중력 22 | 같은 값 + 밀치기·잡기·넉백 값(Inspector) |
| 문서 | [Network/MOTION](../Network/MOTION.md) | 이 문서, [KingRush](../PawnRush/README.md) |

최종 캐릭터는 **래그돌**이 두 곳을 모두 대체한다([RAGDOLL](RAGDOLL.md)). 네트워크 경기에서 래그돌을 쓰려면 권한 결정(호스트가 전부 시뮬레이션 vs 각자 시뮬레이션 + 호스트 검증)이 먼저다.

## 5. 표시

- 네트워크 캡슐: `PawnAvatar.prefab`. `PawnSpawner`가 팀 색 재질을 칠하고, 위치는 `1-exp(-18·dt)` Lerp, 방향은 이동 방향 Slerp. 보간 버퍼는 없다.
- 카메라: `CameraRig`. 자기 캐릭터가 생기기 전에는 위에서 내려다보고, 그 뒤 `1-exp(-6·dt)`로 따라간다.
- 체스 말 모델로 바꾸려면 `PawnAvatar.prefab`만 교체한다.
