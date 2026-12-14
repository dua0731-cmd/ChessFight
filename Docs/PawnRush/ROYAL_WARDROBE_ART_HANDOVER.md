# 왕실 옷방 — 그래픽 작업 인계 (R1103, 2026-12-15)

왕실 옷방(`Late_3-4_RoyalWardrobe`)의 **회색 상자 완성본**이 main에 들어왔다(R1103 병합). 이 문서는 이어서 그래픽(모델 · 재질 · 빛 · 효과 · 소리)을 입힐 작업자를 위한 것이다. **사용자가 Unity에서 직접 달려 본 적은 아직 없다** — 숫자는 자동 검사와 봇으로만 맞췄다.

## 1. 여는 법
- Unity: `ChessFight → Pawn Rush → Open Course Prefab Test` → Play → **`-` 키**(후반 칸의 둘째 초안). 또는 `Assets/Prefabs/PawnRushMaps/RoyalWardrobe.prefab`을 우클릭 → ChessFight → Test In Pawn Rush Map Test.
- 판에는 아직 없다(`Assets/Settings/PawnRushSections.asset`의 후반 칸 `drafts`). 입구 (0, 0, 0) · 출구 (0, 16.8, 187.0).
- 맵은 Play 때 코드가 짓는다(프리팹은 루트 하나): `Assets/Scripts/PawnRush/RoyalWardrobeBuilder*.cs`.

## 2. 구간 차례 (지금 배치)
문간 → ① 옷장 속으로(3층 4 · 3 · 2) → 갈림길 → ② 장신구 상자 두 길 — 왼쪽: 반지 → 모자 상자 발판 → 지팡이 상자 → 굴러가는 왕홀 → 왕관 / 오른쪽: 티아라 → 모자 상자 발판 → 귀걸이 → 왕홀 → 큰 상자 → 승강장 → ③ 재단 가위 두 자루 → 재단대 → ④ 예복 걸이 1(망토 · 향수병 메이드 둘) → ⑤ 다림판(드레스 · 다리미 셋) → ⑥ 예복 걸이 2(드레스 · 메이드 둘) → 성문.
홀의 벽 · 천장 · 바닥 장식(옷장 3단 · 회랑 · 알코브 · 창 · 샹들리에 15 · 재단사 물건 · 거대한 메이드 넷)은 이미 **충돌 없는 회색 그림**으로 있다(`RoyalWardrobeBuilder.Hall*.cs`, `RW hall` 아래).

## 3. 그래픽을 입히는 길 (금고실 · 마구간과 같게)
- 금고실은 `RoyalVaultBuilder`의 한 줄(`content.AddComponent<RoyalVaultDressing>()`, Play 때만)로 꾸밈을 얹었다. 옷방도 같은 자리를 두면 된다: `RoyalWardrobeSection` 또는 빌더의 끝에 `RoyalWardrobeDressing`을 붙이고, 모델은 `Assets/Resources/RoyalWardrobe/…`.
- **충돌 · 판정은 회색 상자가 계속 맡는다.** 모델은 그 위에 얹고, 모델이 덮는 회색 조각만 그리지 않는다(마구간 R1090의 방식). 움직이는 장치(반지 · 지팡이 · 왕홀 · 왕관 · 티아라 · 귀걸이 · 큰 상자 · 가위 · 예복 · 다리미 · 향수병)는 그 조각을 따라 움직이게 붙인다.
- **신호 보석(초록 · 깜빡 · 빨강)** 은 장치마다 있다 — 색을 입혀도 읽혀야 한다.

## 4. 건드리면 안 되는 것 (바꾸면 검사부터)
- 숫자의 한 곳: `Assets/Scripts/Core/RoyalWardrobeRules*.cs`(`.Chests` · `.Shears` · `.Robes` · `.Irons` · `.Perfume` · `.Hall` · `.Route`). Core 시험(`Tools/Test-NetworkCore.ps1`)이 이 숫자로 건널 수 있는지를 잰다.
- **벽 장식과 코스 사이 간격**: 상자 뚜껑이 벽에서 0.5 m까지 온다 → 그 옆 장식은 0.35 m까지만 나온다(`RoyalWardrobeRules.Hall.cs`, Edit E10 · Play P12).
- 재단 가위: 날과 다른 팔의 손잡이가 겹쳐 보이면 안 된다(사용자가 가장 중요하다고 함) — 모델도 회색 상자의 윤곽 안에(설계서 §35).
- 검사: `Assets/Scripts/PawnRushEditor/RoyalWardrobeValidation.cs`(Edit E1 ~ E12 · Play), 홀 사진 `RoyalWardrobeHallShots.cs`, 봇 `RoyalWardrobeBotTest.cs`. 배치 실행은 `Tools/Run-RoyalWardrobe.ps1`(프로젝트를 사본으로 복사해 검사 — 사본에 따로 하던 작업이 있으면 덮어쓴다).

## 5. 참고
- 설계서: [PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md](PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md) — 지금 배치는 §28 + §29(§35) + §31 + §33 + §34, 홀은 §30.
- **구간별 컨셉 아트 프롬프트 15장:** [CONCEPT_PROMPTS_SECTIONS.md](../../ArtSource/PawnRush/RoyalWardrobe/CONCEPT_PROMPTS_SECTIONS.md)(화풍 · 폰 참고 그림은 사용자 PC의 `Concept_2026-12-10/00_overview_s11.png` · `Concept_2026-12-11_ChestLanes/ref2_pawns_in_game.png` — git에 없다, 사용자에게 받는다).
- 회색 상자 사진 · 검사 보고서: `Docs/PawnRush/Checks/RoyalWardrobe_*`.
- 사용자가 아직 볼 것: `Docs/Network/VALIDATION.md`의 왕실 옷방 표들(R1057 ~ R1102).
