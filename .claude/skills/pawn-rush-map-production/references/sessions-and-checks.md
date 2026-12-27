# 세션 나누기 · 검사 도구 · 기록

## 1. 세션 나누기
- **메인(공통 기반) 세션 하나**가 먼저: 키트 · 재질 라이브러리 · 경량화 도구 · 내보내기 · Dressing 기본 틀 · 시험 한 점.
- 그다음 **구역 세션 3개 안팎**이 동시에(사용자 12-14 "구역 세션 3개 나눠서 처음부터 끝까지"): 시계탑 ct-shell Z1 / ct-lower Z2 / ct-upper Z3, 주방 rk-west / rk-mid / rk-north, 회랑 pg-floor / pg-air / pg-top + 나중에 pg-shell.
- 공통 파일(키트 · 재질 칸 · Dressing 기본)은 기반 세션만 고치고, 다른 세션은 메시지로 부탁한다. 구역 세션은 자기 partial(`<맵>Dressing.<구역>.cs`)과 자기 스크립트만. 벽 공통 모듈은 한 세션이 먼저 만들고 나머지는 불러 쓴다(주방은 rk-west가 `rk_walls.py`). 구역 경계의 모서리는 누가 가지는지 정해 둔다.
- 세션마다 줄 브리프: 맡은 구역과 부품 목록, 읽을 파일(PLAN · 시트 · 이 스킬), 고쳐도 되는 파일, 관문(부품마다 확정), 끝의 모양(`RESULTS.md` · `final/`).
- 무거운 Blender를 여러 세션이 동시에 돌리면 느려진다 — 사용자 최근 말을 따른다("세션 1개씩 하자 느려진다" ↔ "한번에 돌려", 12-14 최신 = 한번에).
- 세션들이 git 색인 하나를 나눠 쓴다: 한 트랙을 커밋할 때는 따로 `GIT_INDEX_FILE`을 쓰고 자기 덩어리만 담는다. HANDOFF의 R 번호 · 기록은 다른 세션이 동시에 고친다 — 쓰기 직전에 다시 읽는다.

## 2. 공용 사본 Unity
- 모든 `Tools/Run-*.ps1`은 `C:\유니티\ChessFight_TestCopy`(공용 사본)에서 돈다. 잠금 하나 — 여러 세션은 잠금을 기다린다. 남이 켠 Unity · Play를 끄거나 강제 컴파일하지 않는다.
- Unity MCP를 쓸 때는 먼저 isPlaying을 본다(사용자의 Play를 멈춘 일이 있다).
- Play 했는지는 `Temp/__Backupscenes`가 아니라 Editor.log 표시로 판단한다.
- 같은 맵을 여러 세션(물 · 동물 리깅)이 번갈아 돌리면, 한 세션의 Play가 사본을 맞출 때 다른 세션이 쓰다 만 C# 파일까지 옮겨져 그 Play가 컴파일 오류로 직전 스크립트를 돌린다(동물원 12-22, Tigers.cs). 새 C# 파일은 다 쓴 뒤 한 번에 제자리에 두고, 결과의 실패 줄이 내 검사인지(검사 번호 · `play.txt` 첫 줄의 시각) 먼저 본다.

## 3. `Run-*.ps1` 스위치 (12-18)
| 맵 | 스위치 |
|---|---|
| 나이트 마구간 | `Run-KnightStables.ps1 -Dressed / -Play / -NoLod / -ZFight / -ZFix` |
| 깃발 연무뜰 | `Run-FlagDrillYard.ps1 -Dressed / -Play / -Shots / -ZFight / -ZFix / -NoFix` |
| 초상화 회랑 | `Run-PortraitGallery.ps1 -Dump / -Play / -Shots [-Pick …] / -Lit / -Perf / -NoLod / -ZFight / -ZFix / -Camera` |
| 왕궁 주방 | `Run-RoyalKitchen.ps1 -Play / -Shots [-Pick k1] [-Grey] / -NoLod / -ZFight / -ZFix` |
| 왕실 시계탑 | `Run-RoyalClockTower.ps1 -Play / -Shots [-Pick z1,ct_04] [-Grey] [-NoLod] / -LightWalk / -ZFight / -ZFix` |
| 국왕 집무실 | `Run-KingsCabinet.ps1 [-Play]` |
| 왕실 얼음 연못 | `Run-RoyalIcePond.ps1 -Play / -Shots [-Pick ip_e02] [-Grey] [-NoLod] [-ZFight] [-ZFix]` (12-21) |
| 왕실 세공실 | `Run-RoyalJewelWorkshop.ps1 -Play / -Shots [-Pick jw_start] [-Grey] [-NoLod] [-Fps] [-ZFight] [-ZFix]` (12-22, `-Fps`는 진행 길을 날며 1080p 프레임 시간. `-ZFight`는 겹친 면 목록에 더해 화면마다 실제로 떨리는 점을 세고 `flicker_*.png`로 남긴다) |

새 맵은 시계탑 스크립트를 본떠 `Run-<맵>.ps1`을 만든다. 스위치가 바뀌면 이 표를 고친다.

## 4. 검사
- **Edit 검사 · Play 검사**: `Run-<맵>.ps1`(덮기 · 콜라이더 · 판정이 그대로인지). 에디터 `<맵>Validation.cs`.
- **사진**: `<맵>PlayShots.cs`(시계탑 27자리 + 종 망치 7장, 회랑 `PortraitGalleryPlayShots`). 사진 도구는 시계를 멈춰 찍어 **입자가 안 찍히고 후처리도 없다** — 효과 · 밝기는 Play에서 확인.
- **z-fighting**(12-16 "z-fighting 있는 곳 많아서 없게 고쳐"): 맵별 에디터 `<맵>ZFight.cs`로 겹친 면을 찾아 `zfix.txt`(→ `<맵>Dressing.ZFix.cs`가 읽음)를 굽는다. `-ZFight`로 찾고 `-ZFix`로 굽는다. **모델이 바뀌면 다시 굽는다.** 공용 `Tools/Run-CoplanarScan.ps1 [-Bake]`, Blender `GardenConcept/check_coplanar.py`, 마차뜰 `CarriageYardModels/qa/`. 모델 쪽 예방: 덧대는 장식은 1 cm 띄우고, FBX끼리 만나면 경계에서 끝내거나 1 cm 엇갈림(PITFALLS §39, 모델링 지침 §10). 굽는 도구는 커밋하지 않고 `zfix.txt`만 커밋된 일이 있다(§163) — 도구도 같이 둔다.
- **카메라 뚫림**: `Tools/Run-CameraClip.ps1`(+ `PawnRushCameraClip.cs`, 회랑 `PortraitGalleryCameraScan.cs`) — 벽 · 기물이 가까울 때 카메라가 뚫고 보이는 곳 조사(12-16). 사용자 "기물이 움직이면 멀리 있는 구조물이 사라져" · "밖에서 봤을 때 안에 보이는 것도 고쳐"는 가림 · 컷 거리와 바깥 면 문제다.
- **조명**: `Run-ZoneLightCheck.ps1`, 시계탑 `-LightWalk`.
- **온라인**: 코스 프리팹 시험 F12 온라인 시계.
- **컴파일 · 테스트**: `Tools/Test-NetworkCore.ps1`, `Tools/Test-NetworkCompile.ps1 -SteamRuntimeSources <steamworks Runtime 경로>`, Linux `Tools/run-tests-linux.sh --compile`.

## 5. 기록
- 맵마다 `ArtSource/PawnRush/<맵>Models/PLAN.md`(단계 · 남은 일 · 판정과 다른 곳 · 결정 대기), 구역마다 `stills/z<n>/RESULTS.md` 또는 `ConceptArt/<맵>Assets/<구역>/NOTES.md`(사용자 말을 따옴표로, 날짜와 함께).
- HANDOFF는 그 맵의 제작 R 아래에 날짜를 붙여 적는다(새 R을 받지 않는다). 함정은 `Docs/Environment/PITFALLS.md`에 번호를 받아.
- '확인됨'은 사용자가 Unity · Steam에서 본 것만. 사진 · 검사 통과는 "사용자 Unity 확인 전"으로 적는다.
- 커밋 · 푸시는 사용자가 청할 때만, 청한 범위만(이 채팅의 일 / "전부" / "…빼고 전부"). 그림 · `.blend` · Assets 밖 LFS는 보통 빼는 쪽이었다 — 묻는다.
