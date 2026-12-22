# 왕실 동물원 동물 애니메이션 · 장치 — 다른 PC에서 이어 하기 (R1121, 2026-12-22)

이 문서 하나로 다른 PC의 새 세션이 바로 이어 갈 수 있게 썼다. 순서: 저장소 `HANDOFF.md` → 이 문서 → [PLAN.md](PLAN.md) 17절 → 맡은 동물의 `animals/<동물>/NOTES.md` 마지막 절.

**모든 것이 '사용자 Unity 확인 전'이다.** 자동 검사와 사진은 확인이 아니다.

## 1. 한눈에

| 동물 | 상태 | 다음 할 일 |
|---|---|---|
| 호랑이 | 끝남 | 사용자가 Unity에서 보기 |
| 게 | 끝남 | 사용자가 Unity에서 보기(집게 팔을 살짝 드는 모습) |
| 기린 | 끝남 | 사용자가 Unity에서 보기 |
| 캥거루 | 끝남 | 사용자가 Unity에서 보기 |
| 악어 | **하던 중** — 입이 닿을 때만 물고, 물린 폰을 입에 매달아 물로 끌고 들어감. 보통 판은 통과, 온라인 시계 판과 달리는 폰 판에서 P37 실패 | 꼬리 튐 · 온라인 옆 미끄러짐 고치기, 달리는 사람을 몸 가운데로 물게(6절) |
| 코끼리 | **거의 끝** — 코가 닿을 때만 잡힘, 달리는 폰 판까지 통과 | 가운데 · 가장자리 폰 판 다시 돌리기, 여유 만들기(6절) |
| 오랑우탄 | **보류 — 건드리지 않는다**(사용자 결정, 손바닥 거리) | 사용자가 정할 때까지 그대로 |

## 2. 사용자가 원하는 것 (말 그대로)

녹화 두 개를 보고(12-22):

> "수정사항 1. 호랑이 애니메이션이 부자연스러워 지금 내려올 때 속도를 약간만 빠르게 해서 속도감을 높여주고 올라갈 때는 너무 느려 그리고 지금 정해진 경로를 따라서 이동으로 하는데 어느정도 정해진 경로로 움직이돼 꼭 지정된 경로로만 갈 필요는 없어 다 너무 일정하게 일정 경로로만 움직이니까 부자연스러워 또한 먹잇감을 잡을 때 발 디딤 없이 슉 가버리니 부자연스러워 차라리 90도 회전을 넣지 말고 먹잇감에 다가가면 속도를 약간 감속하면서 먹잇감을 잡는 입으로 잡는 듯 하게 그리고 2. 코끼리랑 악어는 타겟을 표작한 뒤 그에따른 움직임 떄문에 부자연스러워 보여 코끼리는 계속 자연스럽게 움직이다가 타겟을 포작하면 자연스럽게 타겟쪽으로 가게 그리고 끝난 후도 자연스럽게 악어도 마찬가지로 지금 애니메이션이 덜 된 부분이 중간중간 있어 동영상을 보고 중간에 튀는 부분 전부 자연스럽게 다듬어 프레임별로 3. 게 판정이 실제 기물에 안집혔는데 판정이 돼 실제로 집게 손으로 꼬집고 던져야지 판정이 너무 좋아 프레임별로 손 집게가 기물을 잡는 지 사실적으로 묘사 해"

그 앞의 말: "장치 판정 변경하고 남은 점 보안"(장치 · 판정을 바꿔도 된다), "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적을 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서 돌릴거야".

여기서 나온 기준 셋:

1. **그림의 집게 · 입 · 코가 실제로 몸에 닿을 때만 잡힌다.** 못 닿으면 빈 동작이 나온다.
2. **어느 프레임에서도 튀지 않는다.** 돌기 · 멈추기 · 다시 돌아가기까지 이어진다.
3. **똑같이 되풀이하지 않는다.** 정해진 길을 따르되 달릴 때마다 조금씩 다르다.

정해진 것: 동물의 시간 · 초 · m는 AI가 정한다. 카메라 뚫림 검사(`Run-CameraClip`)는 사용자가 멀미가 나서 하지 않는다. 채팅 · 문서는 한국어, 코드 · 코드 주석 · 커밋 메시지는 영어.

## 3. 다른 PC 준비

1. 저장소를 받아 `seoungtest` 브랜치로 바꾸고 Git LFS를 받는다(`git lfs pull`). 이 작업이 커밋 · 푸시돼 있어야 보인다(7절).
2. Unity **6000.3.11f1**, Blender **5.2**(`C:/Program Files/Blender Foundation/Blender 5.2/`). 경로가 다르면 `Tools/Run-RoyalMenagerie.ps1`의 `-UnityEditor`, 스크립트 첫머리의 실행 줄을 바꾼다.
3. **동물 원본 묶음**을 옮긴다: `RM_animals_sources_2026-12-22.zip`(이 폴더에 있고 git에는 안 올라감). 이 폴더(`ArtSource/PawnRush/RoyalMenagerieModels/`)에 그대로 푼다. 리그 `.blend` · `_rig.fbx` · 텍스처 · 동작 원본 · 사용자 Tripo 모델이 들어 있다.
   - 없어도 되는 일: C# 고치기, Unity 검사, 이미 구운 클립(`Assets/Resources/RoyalMenagerie/Animals/RM_A_*.fbx`) 쓰기.
   - 있어야 하는 일: 클립을 다시 굽기(`rm_bake_*_clips.py`, `rm_crab_grip.py`, `rm_anim_*`).
4. 검사용 Unity 사본은 첫 실행 때 스스로 만들어진다(기본 `C:\유니티\ChessFight_TestCopy`, Library까지 복사해 수십 GB). 다른 자리는 `-Copy <경로>`. 한 사본은 한 번에 한 검사만 돈다(뒤에 온 것은 기다린다).

## 4. 검사 돌리는 법

PowerShell, 저장소 폴더에서:

| 무엇 | 명령 | 결과 |
|---|---|---|
| 편집 모드 | `./Tools/Run-RoyalMenagerie.ps1` | 사본 `Logs/RoyalMenagerieValidation/menagerie.txt` |
| Play | `./Tools/Run-RoyalMenagerie.ps1 -Play` | `play.txt` + 사진 `rm_play_*.png` |
| 온라인 시계 | `./Tools/Run-RoyalMenagerie.ps1 -Play -Online` | `play_online.txt` |

한 번에 4 ~ 5분. 사진과 결과는 다음 실행이 덮어쓴다 — 볼 것은 먼저 따로 복사한다.

앞에 환경 변수를 켜면(끝나면 지운다):

| 변수 | 하는 일 |
|---|---|
| `RM_CRAB_HZ=120` | 물리를 게임과 같은 120 Hz로(기본 검사는 50 Hz). 폰이 0.02 ~ 0.04 m 높아져 잡는 장치의 결과가 달라진다 |
| `RM_CROC_REALPAWN=1` · `=run` | 악어 앞에 진짜 폰을 세움 · 달리게 함(`animals/crocodile/check/play_run.ps1 -Real 1` · `-Real run`이 대신 켜 줌) |
| `RM_ELE_REALPAWN=1` + `RM_ELE_REALMODE=centre` · `edge` · `run` | 코끼리 고리 가운데 · 가장자리에 세움 · 달리게 함(`animals/elephant/rm_elephant_real_pawn_runs.sh`가 대신 켜 줌) |

검사 이름: P33 · P16 · P16b · P16c · P16d · P17 게, P34 캥거루, P35 오랑우탄, P36 호랑이, P37 · P37b · P22 · P2 악어, P38 · P38b 코끼리, P39 · P39a · P39b 기린, P40 전체(2초 넘게 다 멈춘 동물 없음, 초당 40 m 넘게 움직인 뼈 없음), P8 오류 0. **기준을 늦춰서 통과시키지 않는다.**

## 5. 코드 지도

| 파일 (`Assets/Scripts/PawnRush/`) | 하는 일 |
|---|---|
| `RoyalMenagerieTimes.cs` | 모든 시각 · 거리 · 빠르기와 순수 함수(장치 시계 → 자리) |
| `RoyalMenagerieMovers.cs` | 장치와 판정: `BeachCrab` · `HuntingElephant` · `BridgeCrocodile` · 호랑이 · 캥거루 |
| `RoyalMenagerieCrabGrip.cs` · `CrabGripTable.cs` | 게 집게가 집는 점(표는 `animals/crab/rm_crab_grip.py`가 씀, 손으로 고치지 않는다), 폰의 목 자리 `CrabGrip.Neck` |
| `RoyalMenagerieDressing.<동물>.cs` | 모델 자세: 장치 시계로 클립을 샘플하고 발 · 코 · 목을 맞춤 |
| `../PawnRushEditor/RoyalMenagerieValidation.cs` | 위 검사 전부. 진짜 폰 세우기: `CrabRealPlace` · `CrabRunPut`(달리기) · `CrocRealPlace` · `RealPawnPlace` |

지킬 것:

- 움직임은 모두 `ObstacleClock` 시각의 함수(double로 계산해 한 주기로 감은 뒤 float, PITFALLS 158). 달릴 때마다 다른 모습은 (동물 번호, 몇 번째 주기)의 해시로 낸다. 그래야 모든 PC가 같은 것을 보고 온라인 바이트가 안 는다.
- 폰을 잡아 옮길 때는 `IMachineCarry`(`Carry` → `Drop`)를 `ObstacleClock.Authority`인 PC에서만 부른다.
- FBX를 바꿀 때 `.meta`는 그대로 둔다.
- 폭포 · 물(`RoyalMenagerieWater*.cs`, `Dressing.Z4Pond.cs`, `Resources/RoyalMenagerie/Water/`)은 다른 세션의 일이다.

## 6. 남은 일

순서대로:

1. **악어 P37 — 꼬리가 한 프레임 튐.** 악어 1 `tail_08`, 시계 0.51초, 뼈 회전 2,988°/s(기준 1,500), 뼈 빠르기 26 m/s. 달리는 폰 판(`RM_CROC_REALPAWN=run`)에서만 세 번 똑같이 나왔다. 시작하자마자 쫓다가 0.08초 만에 그만둔 직후다. 의심: `RoyalMenagerieDressing.Crocodiles.cs`의 `LateUpdate`가 섞는 도중에 또 바뀌면 앞 섞임의 나머지를 한 프레임에 버린다(코드만 읽은 추정, 확인 안 함).
2. **악어가 온라인 시계에서 옆으로 미끄러진다.** `-Play -Online`에서 P37 어깨 옆 미끄러짐 0.98 m/s(기준 0.3, 악어 1 · Track, 시계 1797907563.18), 악어 3은 0.747. 같은 코드의 보통 판은 0.052라 통과한다. 원인은 아직 안 봤다. 먼저 볼 것: 온라인 시계 때문인지(큰 시각을 float로 바꾸는 곳, PITFALLS 158) 그 판에서만 나온 사냥 길 때문인지 — 온라인 판을 두 번 더 돌려 되풀이되는지부터.
3. **악어가 달리는 폰을 몸 앞쪽에서 문다.** 가슴과 무는 점이 0.311 m(기준 0.35 안). 사진에서 턱 끝이 몸 앞쪽에 닿을 뿐이다. 서 있는 폰은 0.011 m · 0.001 m로 잘 문다. 일어서는 때(`CrocAimEarly` · `CrocLead`)를 시뮬(`animals/crocodile/check/bridge_sim.py`) → 진짜 폰 순으로 맞춘다.
4. **악어 지금 코드로 서 있는 폰 판을 다시 돌린다.** 보통 판은 11:50에 통과했다.
5. **코끼리 가운데 · 가장자리 폰 판을 다시 돌린다.** 마지막 두 손질 뒤로는 달리는 폰 판만 돌렸다(ALL PASS). 명령은 `animals/elephant/NOTES.md` 마지막 절.
6. **코끼리 P38 여유 만들기.** 코가 고리에 모자란 거리 0.047 m(기준 0.05), 코 늘림 ×1.20(기준 1.21). 판마다 흔들려 다음에 넘을 수 있다. 먼저 해 볼 것: 코가 모자랄 때 머리를 몇 도 숙이기(그림만).
7. **편집 · Play · 온라인 검사를 모두 통과시키고, 사진을 직접 본 뒤 사용자에게 Unity로 보여 준다.**

악어와 코끼리의 원인 · 해 본 것 · 만질 함수는 각 `NOTES.md` 맨 끝 '이어서 할 사람에게 (12-22)' 절에 더 자세히 있다.

**이번에 사진에서 본 다른 것(고치지 않음):** 바닥 길 안내 금빛 화살표(URP 데칼, `RoyalMenagerieWayDecals.cs`)가 그 위에 선 폰과 악어 몸에도 비친다. 바닥에만 그리려면 렌더링 레이어로 나눠야 한다. 같은 데칼을 쓰는 다른 맵도 볼 것.

**마지막 검사 (12-22, 멈춘 코드 그대로, 사본 Unity)**

| 검사 | 결과 |
|---|---|
| 편집 모드 11:45 | 122개 모두 통과 |
| Play 11:50(보통 판, 50 Hz) | 모두 통과(ALL PASS), 오류 0 |
| Play 온라인 시계 11:48 | **실패 1** — P37 악어 어깨 옆 미끄러짐 0.98 m/s(기준 0.3), 악어 1이 Track일 때. 악어 3도 0.747 |
| Play 달리는 진짜 폰 120 Hz 11:30(악어 작업자) | **실패 1** — P37 꼬리 튐(위 1번) |

결과 원문: `Docs/PawnRush/Checks/R1121_RoyalMenagerie/`. 12:01(폭포와 합친 상태) Play 49개 · 12:02 편집 모드 122개도 모두 통과했다. 온라인 시계 판은 폭포를 합친 뒤 다시 안 돌렸다.

**사용자가 정할 것**

1. **호랑이가 제자리에서 도는 0.6초 동안 닿으면 밀려 넘어지는 판정** — 청하지 않았는데 더해졌다. 둘지 뺄지.
2. **코끼리의 어려움** — 빨간 고리에 늘 반응하는 사람도 이제 21 %는 잡힌다(전에는 0 %). 코가 닿는 사람만 잡게 하면서 빨간 시간을 0.6 → 0.45초로 줄였기 때문이다. 6명이 건널 때 잡히는 비율은 28.6 %.
3. **코끼리 구간에서 먼저 간 사람이 덜 잃는다** — 첫 사람 1.09초, 마지막 2.03초. 고칠 길 셋이 설계서 코끼리 절 '남은 점 — 선두가 덜 잃는다'에 있다.
4. **악어가 전보다 덜 덤빈다** — 물속에서 헤엄쳐 와야 해서다. 심심하면 악어 수를 늘린다.
5. **게는 뛰어서 피하기가 쉬워졌다** — 목을 집어야 잡히기 때문이다.
6. **오랑우탄 손바닥 거리** — 보류 중.

숫자는 모두 시뮬레이션이다. 사람이 달려 본 값이 아니다.

**알고 두는 것**: 기린 목 판 폭 1.4 m는 그대로라 가장자리에 서면 떠 보일 수 있고, 목 끝에서 모래톱으로 1.3 m 뛰어내린다. 호랑이 이웃 둘이 같이 돌면 꼬리가 0.19 m까지 가까워진다(드묾). 게는 전력 질주 · 비스듬히 꺾는 폰 · 넘어진 폰으로 안 해 봤다.

## 7. 저장소 상태

- 브랜치 `seoungtest`, 바탕 커밋 `ed28e6212`(GitHub과 같음). 12-22 낮에 사용자 말로 동물과 폭포를 묶어 한 번에 커밋했다. 확인: 다른 PC에서 `git log -1 -- ArtSource/PawnRush/RoyalMenagerieModels/ANIMALS_HANDOFF.md`에 커밋이 나오면 올라간 것이다.
- 동물 작업에 필요한 것은 동물원 파일 전부다. 나눠 올리면 컴파일이 깨진다(같은 파일에 폭포 세션의 물 코드가 섞여 있음):
  - `Assets/Scripts/PawnRush/RoyalMenagerie*.cs`, `Assets/Scripts/PawnRushEditor/RoyalMenagerie*.cs`(검사 코드 · 처음 올라감), `Assets/Resources/RoyalMenagerie/`
  - `Tools/Run-RoyalMenagerie.ps1`(처음 올라감)
  - `ArtSource/PawnRush/RoyalMenagerie/` · `RoyalMenagerieModels/`의 스크립트 · json · 메모(약 5 MB, 그림 · blend · fbx는 빠짐)
  - `Docs/PawnRush/PAWN_RUSH_ROYAL_MENAGERIE_*.md` · `Mockups/R1121_*.svg`, `HANDOFF.md` · `Docs/Project/*` · `Docs/Network/VALIDATION.md`의 R1121 부분
- git에 안 올라가는 것(이 PC에만): 동물 원본 묶음 `RM_animals_sources_2026-12-22.zip`(146.5 MB, 82개 파일, 이 폴더). 검사 사진과 옛 판 백업은 묶지 않았다.
- 같은 작업 트리에 다른 맵(얼음 연못 · 연금술실 · 세공실)의 커밋 안 한 일이 함께 있었다. 섞어 올리지 않는다.

## 8. 새 세션에 붙여 넣을 말

```
HANDOFF.md를 읽고, seoungtest 브랜치에서 ArtSource/PawnRush/RoyalMenagerieModels/ANIMALS_HANDOFF.md를 읽은 뒤
6절 '남은 일'부터 이어서 해. 오랑우탄은 건드리지 말고, 카메라 뚫림 검사는 하지 마. 커밋 · 푸시는 내가 말할 때만 해.
```
