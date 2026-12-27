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
| Jump | Space | 남쪽 버튼 |
| Shove(밀치기) | 마우스 왼쪽 | RB |
| Grab(잡기) | 마우스 오른쪽 누르고 있기 | LB |
| Emote(감정표현, R967 · R1135) | Ctrl+1 ~ Ctrl+5(숫자 줄 · 숫자판), **상점에서 그 기물의 칸에 놓은 것이 나온다**(빈칸이면 아무것도 안 나옴) — `EmoteKeys` → `MoveIntent.Emote` → `CharacterCommand.Emote` → `PawnInput.emote`. 채팅 · 메뉴 · 마우스를 쓰는 창이 떠 있으면 안 읽음. Ctrl을 누른 동안 숫자 키를 쓰는 다른 것은 반응하지 않는다. Unity 에디터 Play 중에는 `PlayModeEmoteKeys`가 창 메뉴의 Ctrl+숫자보다 먼저 받아 넘김 ([EMOTES §5.1](../Project/EMOTES.md)) | 없음 |
| 스프레이 · 연습장 탈것(R1135) | G(장착한 스프레이를 발밑에), B(연습장에서 고른 탈것 타기 · 내리기). 설정 → 조작에서 바꾼다(`GameKey.Spray` · `YardRide`) | 없음 |
| 눈(R1159 ②) | 잡기 키(우클릭)를 연습장의 눈 위에서: 한 번 누르면 눈덩이를 뭉치고, 떼지 않으면 큰 덩어리를 만들어 굴리고, 뭉친 뒤 다시 누르고 있으면 돌을 숨긴다. 던지기는 밀치기 키를 누르고 있다가(조준) 떼기. 누르는 순간에 잡기인지 눈인지 정한다(`YardSnow.TakesRight` → `YardSeat.Snow`). 12-24의 Q 키(`GameKey.Snow`)는 없앰 | 없음 |
| 기타 | Esc(경기 나가기), R(체크포인트로), Backspace(처음부터), F8(지연 시뮬, 개발), 아무 키(인트로) | — |

기타 키는 `LegacyKeys.Down/AnyDown`으로 읽는다(레거시가 꺼져 있어도 예외를 삼킨다).

**입력기(IME, R530):** 게임 중에는 한국어 입력기를 끈다(`ImeGuard`, `Input.imeCompositionMode = Off`). 채팅 · 이름 · 방 번호 입력칸(`ImeGuard.Watch`)에 키보드가 있을 때만 켠다. 입력기가 켜져 있으면 Windows 한국어 입력기의 "Shift+Space = 한/영 전환" 설정이 질주 중 점프(Shift+Space)의 Space를 가져갔다(PITFALLS 77). 새 텍스트 입력칸은 `ImeGuard.Watch`에 등록한다.

## 2. 파일

| 파일 | 역할 |
|---|---|
| `Game/MoveInputSource.cs` | `MoveIntent`, `IMoveInputSource`, `MoveInputSources`(등록·생성), `LegacyMoveInputSource`, `LegacyKeys` |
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
