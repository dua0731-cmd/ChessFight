# 왕실 금고실 코스 그래픽: 정밀 모델링 작업 환경과 구역 계획 (seoungtest R959, 2026-11-30)

사용자: "왕의 금고실 승테스트 브랜치에서 정밀 모델링 작업 환경 만들어" → "main에 있는 금고실 코스 승테스트에 넣어줘".
이 문서는 **작업 환경과 계획만** 담는다. 아직 아무 구역도 모델링하지 않았다. 방식은 대연회장([그 계획](../BanquetHall/PLAN.md)) · 왕실 천문대와 같다 — 구역별 작업, 부품 하나씩 사용자 확인.

- **작업 브랜치:** seoungtest. main의 금고실 커밋 넷(R927 v5 · R928 v6 · R929 금화 다리 · R958 경비병)만 골라 넣었다(cherry-pick). main 전체를 합치지 않은 까닭: main R852가 seoungtest 장면 · 도구를 지웠고, 감정 표현 · 연습장 등 금고실과 상관없는 커밋 26개가 같이 들어온다. 금고실 코드(`RoyalVault*` · `Vault*` · `RoyalVaultRules*` · 두 프리팹 · 검사 · 봇 · `Run-RoyalVault.ps1`)는 main과 글자 하나 다르지 않다.
- **Unity:** 열면 코스 프리팹 시험 장면(`Assets/Scenes/PawnRush_Courses.unity`)이 뜨고, Play하면 금고실(`Late_3-3_RoyalVault`)이 바로 나온다 — `Assets/Scripts/PawnRushEditor/SeoungTestVaultOnly.cs`. 끄기: ChessFight > Pawn Rush > Royal Vault Only (seoungtest). 다른 코스는 숫자 키. 대연회장용 `SeoungTestBanquetOnly.cs`는 이걸로 바꾸며 지웠다(대연회장은 R851에 main으로 옮겨짐). **이 파일은 main에 옮길 때 지운다.**
- **기준은 코드:** `Assets/Scripts/PawnRush/RoyalVaultBuilder.cs`와 partial 10개(Play 때 회색 상자를 짓는다 — 프리팹은 빈 뿌리), 숫자는 전부 Core `RoyalVaultRules.cs` · `.Guards.cs`. 움직임은 `VaultMover` · `Spinner` · `VaultScales` · `VaultScalePan` · `VaultGuards` · `VaultWindJet` · `VaultDrawerPunch` · `RollingSpawner`. 설계 이유는 [금고실 문서](../../../Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT.md) · [명세 v6](../../../Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v6.md). 문서와 다르면 코드를 따른다.
- **목표 그림:** [R959 컨셉 아트 3장](../../../Docs/PawnRush/ConceptArt/R959_RoyalVault/README.md)(사용자가 이 요청에 붙인 것). 앞선 [재구성 컨셉 1장](../../../Docs/PawnRush/ConceptArt/RoyalVaultRework/vault_concept.webp)은 배치 참고.

## 0. 들어 있는 것 (작업 환경)

| 무엇 | 파일 | 하는 일 |
|---|---|---|
| 블록아웃 덤프 | `Assets/Scripts/PawnRushEditor/RoyalVaultBlockoutDump.cs` | 편집 모드에서 금고실을 한 번 지어(저장 안 함) 모든 물체의 자세 · 모양 · 재질 색 · 콜라이더 · 컴포넌트와 구간 상자(beats)를 `rv_blockout.json`으로. 빌더 · 규칙 파일이 덤프보다 새로우면 컴파일 뒤 저절로, 아니면 ChessFight > Pawn Rush > Royal Vault > Dump Blockout For Blender |
| Blender 블록아웃 | `rv_blockout.py` → `rv_blockout.blend` | 덤프를 Blender에 그대로 세움. 구간마다 컬렉션 13개(`RV 00 0 앞뜰` ~ `RV 12 6 7랭크 아치`), `RV Shell`, `RV Cues`, `RV Labels`, `RV Course markers`(숨김), `RV Concept art`(그림 3장, 코스 서쪽 40 m). 이름 = Unity 이름(`unity_path` 속성에 전체 경로) |
| 시험 사진 | `stills/rv_v0_entry_eye.png` | 입구에서 폰 눈높이(4.5 m)로 본 블록아웃 |
| 컨셉 아트 | `Docs/PawnRush/ConceptArt/R959_RoyalVault/` | 그림 3장과 읽은 것 |

다시 만들기: Unity가 덤프를 새로 쓴 뒤
```
"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python ArtSource/PawnRush/RoyalVaultModels/rv_blockout.py
```
열린 Blender에서는 `exec(open(r"<이 폴더>\rv_blockout.py", encoding="utf-8").read())` — `RV Blockout` 컬렉션만 다시 짓는다. 축: Blender (x, y, z) = Unity (x, z, y), 진행 방향 Blender +Y, 미터. `RV roof`(지붕 판)는 뷰포트에서만 숨김.

## 1. 구역

구역 경계는 빌더 partial 그대로다(구간 상자 이름은 HUD 것).

| 구역 | 빌더 | 구간 상자 | 만들 것 | 그림 |
|---|---|---|---|---|
| **V0 공통 기반** | 전체 | — | 재질 라이브러리(짙은 초록 금고 철판 · 금 테/금박 · 크림 대리석 · 남색 벽판 · 보라 벨벳 깃발(금 왕관 · 룩) · 금화 · 금괴 · 보석 유리 셋(루비 · 에메랄드 · 다이아) · 짙은 호두나무 · 붉은 카펫), `rv_kit.py`(`bh_kit.py`를 본뜸: 둥근 베벨 · 미터 UV · 재질 칸 · FBX 내보내기 · `frame()`), 공통 부품(금화 한 닢 · 금 몰딩 · 금 손잡이 · 사슬 고리), `RoyalVaultDressing.cs` 기본 틀 + 빌더 `Build` 끝 한 줄, **시험 한 점**(금화 더미 한 줄)을 사용자가 Unity Play로 "이 정도" 확인 | 1 |
| **V1 앞뜰 · 금화 더미 · 보석 진자** | `Coins` | 0 앞뜰, 1 금화 더미와 보석, 쉼터 | 입구 문틀 · 상인방, 금화 더미 두 줄(맨 뒤 세 줄은 피스톤 — 윗면은 움직이는 판에), 보석 진자 셋(루비 · 에메랄드 · 다이아 + 금 사슬 · 축), 쉼터 판 | 1 |
| **V2 경비병** | `Guards` | 1 금화 더미와 보석 | 벽 선반 여섯 · 폰 모양 경비병(흰 · 검은 몸, 붉은 목도리, 총). 레이저 · 번쩍임 · "!"는 지금 코드 그대로(그림만 입힘) | 1 |
| **V3 금화 다리 · 망치** | `Bridge` | 2 금화 다리와 망치 | 회전하는 큰 금화 셋(왕관 문양 윗면 · 톱니 테), 이음매 위 금 망치 둘(머리 · 자루 · 받침 축), 오르기 앞 착지 판 | 1 위쪽 |
| **V4 서랍장 벽** | `Climb` | 3 서랍장 벽 | 금고 블록 앞 초록 서랍장 면(5 × 7칸, 금 테 · 금 손잡이 — 칸마다 움직이는 서랍, `Climb drawer` 앞면은 오를 수 있는 면이라 모양이 잡을 데처럼 보여야 함) | 2 |
| **V5 지붕: 서랍 · 바람** | `Roof` | 3 서랍과 바람 | 지붕 앞마당, 양쪽 서랍장과 튀어나오는 서랍 셋, 금 통풍구 둘(바람은 코드 연출) | 2 |
| **V6 테라스 · 거대한 저울** | `Terrace` | 저울 앞, 4 거대한 저울 | 테라스, 저울 기둥 · 들보 · 금 사슬, 저울 접시 넷(무늬 새긴 금 접시), 아래 낭떠러지와 보물 더미 | 2 |
| **V7 조폐소 · 금화 비탈길** | `Mint` | 조폐소 마루, 5 금화 비탈길 | 조폐소 마루 · 방, 보라 카펫 계단 비탈, 굴러오는 큰 금화(왕관 새김), 금괴 · 보물상자 장식 | 3 |
| **V8 금고문 · 함정판 · 7 아치** | `Finale` | 5 원형 금고문, 5 체스 함정판, 6 7랭크 아치 | 발코니, 문 벽과 원형 금고문(초록 · 금 바퀴 · 숫자판 "3"), 체스 함정판(초록 · 흰 대리석 칸, 무너지는 칸은 카드처럼), 출구 길, "7" 아치(보라 커튼) | 3 |
| **V9 홀 셸 · 깊은 금고** | `Shell`, `DeepVault` | (상자 밖) | 남색 · 초록 벽판, 금 아치와 기둥, 깃발, 샹들리에, 아래층 보물 더미 · 상자, 난간과 금 등 | 1, 2, 3 |
| **V10 조명 · 연출** | Unity 코드 | — | 샹들리에 · 창빛 줄기, 금 반짝임, 후처리(블룸 · 색 보정), 반사 프로브, 카메라가 금고실 안일 때만 켜기 | 1, 2, 3 |

## 1-1. 판정은 그대로

- 걷는 면 · 콜라이더 · 움직이는 피벗(피스톤 윗면 · 보석 · 금화 다리 · 망치 · 서랍 · 저울 접시 · 굴림 · 금고문 · 함정 칸 · 경비병 조준)은 크기 · 위치를 바꾸지 않고 **그림만** 입힌다. 회색 상자 렌더러만 끄고 콜라이더는 남긴다. 콜라이더는 상자만(마차뜰 규칙).
- 신호(`Cue …` — 빨강 · 초록 · 금 테두리 · 등 · 숫자판, 레이저)와 표지(`Label …`)는 모델이 절대 가리지 않는다.
- 모델이 판정보다 튀어나와 발을 걸면 안 된다 — 특히 금화 더미 윗면 테, 금화 다리 테, 서랍 앞면 손잡이, 저울 접시 테, 함정 칸 모서리. ~10 cm 넘게 어긋나면 고치거나 보고한다.
- 오를 수 없는 면(NoClimb)은 잡을 데처럼 보이지 않게, 오를 수 있는 서랍장 면(`Climb …`)만 손잡이가 뚜렷하게.
- 판정을 바꿔야 하면 빌더는 그대로 두고 그 구역의 Dressing partial이 입힐 때 바꾸고, 이 문서 3절에 적는다.

## 1-2. 먼저 정할 것 (사용자)

1. **세션 수와 분담.** 기본안은 대연회장처럼 둘: **rv-path(길과 장치)** V0 → V1 → V2 → V3 → V4 → V5, **rv-hall(뒤 절반과 셸)** V6 → V7 → V8 → V9. V10은 모두 들어온 뒤.
2. **모델 시트(Codex)를 먼저 뽑을지.** 대연회장 R836처럼 부품별 시트를 뽑으면 부품마다 비교 사진의 기준이 생긴다. 지금 그림 3장으로 바로 V0에 들어가도 된다.
3. **경비병 · 사람 모양**을 Blender 스크립트로 만들지(대연회장 결정), Tripo를 쓸지.

## 2. 순서

```
1단계(혼자)   V0 공통 기반 ── 금화 더미 한 줄을 사용자가 Unity Play에서 "이 정도" 확인
                   │
2단계(동시)   V1 ~ V5 (rv-path)          V6 ~ V9 (rv-hall)
                   │
3단계         V10 조명 · 연출
```

- **V0이 먼저인 이유:** 금 · 초록 철판 · 금화를 모든 구역이 같이 쓴다. 따로 만들면 금색 · 베벨 · 이름이 제각각이 된다.
- **확인 순서 — 부품 하나씩:** 부품 하나 → Blender 사진(컨셉과 나란히) 사용자 확인 → 다음 부품 → 조립 사진 → FBX → 사용자 Unity Play 확인.

재질 칸 이름(모든 세션 공통, `rv_kit.slot()`): `vault_green`(금고 철판) · `gold` · `gold_coin` · `marble` · `wall_navy` · `velvet_purple` · `carpet_red` · `walnut` · `ruby` · `emerald` · `diamond` · `piece_white` · `piece_black`.

## 3. 파일 규칙

| 무엇 | 주인 | 다른 세션 |
|---|---|---|
| `RoyalVaultBuilder*.cs` · `RoyalVaultRules*.cs` · `Vault*.cs` · 두 프리팹 | **V0만**(`Build` 끝 입히기 한 줄). 그 뒤 아무도 안 고침 — 판정 · 장치 수치는 그래픽 작업에서 바꾸지 않는다. 고치면 main의 검사 · 봇 결과가 무효가 된다 | 이름으로 찾아 입힘(`RoyalVaultBuilder.Names`). 빌더가 바뀌어야 하면 사용자에게 먼저 |
| `rv_kit.py`, 공통 부품, 재질 라이브러리(`textures/`, `Assets/Resources/RoyalVault/Materials/`) | V0 | 읽기만 |
| `RoyalVaultDressing.cs`(기본) | V0 | 자기 partial만: `.Coins.cs`(V1) · `.Guards.cs`(V2) · `.Bridge.cs`(V3) · `.Climb.cs`(V4) · `.Roof.cs`(V5) · `.Terrace.cs`(V6) · `.Mint.cs`(V7) · `.Finale.cs`(V8) · `.Hall.cs`(V9) · `.Lighting.cs`(V10) |
| Blender 파일 | 구역마다 `rv_v<번호>_<구역>.blend` + `rv_v<번호>_<구역>_model.py`, 사진 `stills/v<번호>/` | `rv_blockout.blend`는 덮어쓰기만(`rv_blockout.py`로), 손으로 고치지 않음 |
| FBX · 텍스처 | `Assets/Resources/RoyalVault/Models/<구역>/` · `Assets/Art/RoyalVault/<구역>/` | |
| HANDOFF · REQUIREMENTS | 각자 맨 위에 자기 항목 한 줄 | |

- Unity가 Play 중이면 Assets에 쓰지 않는다.
- 커밋 · 푸시는 사용자가 말할 때만.
- 사용자가 Blender 사진 · Unity Play로 보기 전에는 "확인됨"이라 적지 않는다.
- main에 옮길 때: `SeoungTestVaultOnly.cs`를 지운다. 금고실 코드는 main과 같으니 모델 · Dressing · 재질만 옮긴다.

## 4. 세션 시작 문장

각 세션은 `C:\Users\Makebot2\Documents\GitHub\ChessFight`(브랜치 seoungtest)에서 연다.

> **V0:** `ArtSource/PawnRush/RoyalVaultModels/PLAN.md`의 V0 공통 기반을 해 줘. 재질 라이브러리 · rv_kit.py · 공통 부품 · RoyalVaultDressing 기본 틀과 빌더 한 줄 · 금화 더미 한 줄 시험(Unity 조명까지). 3절 파일 규칙 지키고, 다른 구역은 손대지 마.

> **V1 ~ V10:** `ArtSource/PawnRush/RoyalVaultModels/PLAN.md`의 V<번호> <구역 이름>을 해 줘. V0 결과를 쓰고, 3절 표에서 내 구역 파일만 만들어. 부품 하나씩 Blender 사진으로 나한테 확인받아. 그림은 1절 표의 것.
