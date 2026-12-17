# 폰 러쉬 새 맵 다섯 — 재질 읽는 법 (쉬운 길 · 새 조각을 만들 사람에게)

R1060 · 2026-12-14. 사용자: "다른 기획자가 이 맵들에서 쉬운길 코스를 기획하고 모델링 할 때 재질을 자동으로 읽을 수 있도록 메모해줘".

**12-17 최신화** — 사용자: "쉬운 길 기획자가 맵 벽 재질이랑 다른 재질을 써야 해서 … 깃발 연무뜰 작업 이라던가 벽 재질이 그때랑 달라졌어 조사 하고 쉬운 길 기획자가 기획을 할 때 자동으로 읽히게 최신화를 해줘". 12-14 뒤로 **마구간 · 연무뜰의 벽은 재질 한 장이 아니라 코드가 그 위에 쌓는 돌**이 됐다(3-1절). 쉬운 길 판에 맞출 재질은 3-2절, 12-14 뒤에 바뀐 것만 모은 표는 6절. 이 문서는 `pawn-rush-section-design` 스킬(쉬운 길 기획)과 `HANDOFF.md` 6절이 새 맵 다섯의 쉬운 길에서 먼저 읽게 가리킨다.

이 다섯 맵(1-4 나이트 마구간 · 1-3 깃발 연무뜰 · 2-2 왕실 초상화 회랑 · 2-2 왕실 시계탑 · 2-5 왕궁 주방)에 **쉬운 길(낙오자 구제 코스)**이나 새 조각을 더할 때, 그 맵과 같은 재질을 손으로 맞추지 않고 바로 읽어 쓰는 법이다. 레벨 디자인 순서 자체는 `pawn-rush-section-design` 스킬과 각 맵 설계서(R1060)를 따른다 — 회색 상자(판정)를 먼저, 모델은 겉만.

## 1. 한 줄 요약

| 하고 싶은 것 | 이렇게 |
|---|---|
| 재질 목록 · 값 보기 | `Docs/PawnRush/NEW_MAP_MATERIALS.json` (맵마다 재질 파일 · 텍스처 · 타일 크기 · 색 · 매끄러움 · 금속 · 투명/잘라내기 · 모델 칸 이름, 12-17부터 `walls`(벽을 무엇이 어떻게 입히나) · `borrows`(다른 맵에서 빌린 재질) · `runtime_textures`(코드가 이름으로 읽는 그림) · `code_shaders`(효과 셰이더 — 재질로 빌리지 말 것) · `world_tiled`(PR_WorldTiled 벽 손잡이)) |
| 새 회색 상자 벽이 맵 벽처럼 보이게 | 3-1절 — 마구간은 `KnightStablesBuilder.Stone()`, 연무뜰은 `Look.NoClimb` 0.6 m 이상 상자로 지으면 Play에서 코드가 같은 돌을 쌓는다 |
| 쉬운 길 판(바닥 · 테두리 · 난간 · 깔개 · 금)을 그 맵에 맞게 | 3-2절 표에서 고른 재질 → `ReliefWay.Look.cs`의 `LookOf`에 그 맵 구간의 `case` |
| 목록 다시 만들기 (재질이 바뀐 뒤) | `python Tools/PawnRush/new_map_materials.py` — Assets 안 git에 있는 것만 읽어서 어느 PC에서나 돔 |
| Blender에서 같은 재질로 모델링 | `blender -b my.blend --python Tools/PawnRush/map_materials_blender.py -- clock_tower --save my.blend` (맵 id: `clock_tower` · `kitchen` · `portrait_gallery` · `knight_stables` · `flag_drill_yard`) |
| Unity에서 그 재질이 입혀지게 | 시계탑 · 주방 · 회랑: FBX 안 재질 이름을 `CT \| stone` · `RK \| …` · `PG \| …`로 두면 Play에서 맵의 입히기 코드가 라이브러리 재질로 바꿈 (아래 3절) |

이 PC의 `python`은 Store 껍데기라 아무것도 안 돈다 — Blender에 든 python으로: `"C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I Tools/PawnRush/new_map_materials.py`.

## 2. 맵별 재질 (자동 표)

아래 표는 `new_map_materials.py`가 매번 다시 쓴다. 손으로 고치지 말 것.

<!-- AUTO: new_map_materials.py -->
| 맵 | 재질 수 | 이름 규칙 (FBX 재질 이름 → Unity 재질) | 벽 | 재질 (칸 → 파일) |
|---|---:|---|---|---|
| 2-2 왕실 시계탑 (R1098) | 17 | `CT \| <칸>` → `Resources/RoyalClockTower/Materials/<파일>` | 모델로 덮음 (회색 상자 벽은 그대로 회색) | brass → CT_Brass, bronze → CT_Bronze, enamel → CT_Enamel, glass → CT_Glass, gold → CT_Gold, ink → CT_Ink, iron → CT_Iron, ivory → CT_Ivory, lens → CT_Lens, mortar → CT_Mortar, net → CT_Net, rope → CT_Rope, sand → CT_Sand, slate → CT_Slate, stone → CT_Stone, walnut → CT_Walnut, wood → CT_Wood |
| 2-5 왕궁 주방 (R1097) | 43 | `RK \| <칸>` → `Resources/RoyalKitchen/Materials/<파일>` | 모델로 덮음 (회색 상자 벽은 그대로 회색) | apron → RK_Apron, blade → RK_Blade, brass → RK_Brass, brick → RK_Brick, (칸 없음) → RK_Cook_Bishop, (칸 없음) → RK_Cook_King, (칸 없음) → RK_Cook_Knight, (칸 없음) → RK_Cook_Rook, copper → RK_Copper, ebony → RK_Ebony, flagstone → RK_Flagstone, food → RK_Food, glaze → RK_Glaze, gold → RK_Gold, iron → RK_Iron, ivory → RK_Ivory, k2 cabbage → RK_K2_Cabbage, k2 cabbage leaf → RK_K2_CabbageLeaf, k2 cabbage outer → RK_K2_CabbageOuter, k2 cane → RK_K2_Cane, k2 crust → RK_K2_Crust, k2 flour → RK_K2_Flour, k2 garlic → RK_K2_Garlic, k2 ham cut → RK_K2_HamCut, k2 ham skin → RK_K2_HamSkin, k2 herb leaf → RK_K2_HerbLeaf, k2 lavender → RK_K2_Lavender, k2 leek → RK_K2_Leek, k2 leek cut → RK_K2_LeekCut, k2 leek skin → RK_K2_LeekSkin, k2 leek white → RK_K2_LeekWhite, k2 onion → RK_K2_Onion, k2 soup → RK_K2_Soup, k2 wicker → RK_K2_Wicker, leather → RK_Leather, leek → RK_Leek, oak → RK_Oak, plaster → RK_Plaster, roast → RK_Roast, soot → RK_Soot, stone → RK_Stone, twine → RK_Twine, wetstone → RK_WetStone |
| 2-2 왕실 초상화 회랑 (R1083) | 28 | `PG \| <칸>` → `Resources/PortraitGallery/Materials/<파일>` | 모델로 덮음 (회색 상자 벽은 그대로 회색) | brass → PG_Brass, canvas → PG_Canvas, carpet → PG_Carpet, cloth → PG_Cloth, crate_iron → PG_CrateIron, crate_wood → PG_CrateWood, ebony → PG_Ebony, fabric → PG_Fabric, floor → PG_Floor, floor_border → PG_FloorBorder, glass → PG_Glass, gold → PG_Gold, iron → PG_Iron, ivory → PG_Ivory, mesh → PG_Mesh, paint → PG_Paint, people → PG_People, people_dark → PG_PeopleDark, people_rook → PG_PeopleRook, plaster → PG_Plaster, sandstone → PG_Sandstone, shavings → PG_Shavings, steel → PG_Steel, stone → PG_Stone, wall → PG_Wall, wall_cloth → PG_WallCloth, walnut → PG_Walnut, wood → PG_Wood |
| 1-4 나이트 마구간 (R1072) | 10 | 칸 없음 — 모델마다 자기 텍스처, 바닥 · 벽은 이름으로 `Resources.Load<Material>` | 코드가 돌을 쌓음 — `Stone()`(PR_CreamAshlar) 상자에 KS_CastleStone · KS_CastleMortar | `PR_CreamAshlar`, `PR_KS_Floor_AisleSand`, `PR_KS_Floor_AisleStraw`, `PR_KS_Floor_LoftPlanks`, `PR_KS_Floor_YardPaving`, `PR_KS_Floor_Z3GateFlags`, `PR_KS_Floor_Z3StepSlab`, `PR_KS_Floor_Z3TowerWalk`, `KnightStables/Materials/KS_CastleMortar`, `KnightStables/Materials/KS_CastleStone` |
| 1-3 깃발 연무뜰 (R1080) | 2 | 칸 없음 — 모델마다 자기 텍스처, 바닥 · 벽은 이름으로 `Resources.Load<Material>` | 코드가 입힘 — NoClimb 상자(0.6 m 이상)에 FDY_Wall + 판석 윗면 + 갓돌 · 모서리돌 | `FlagDrillYard/FDY_Wall`, `FlagDrillYard/Z3/FDY_Z3_Sand` |
<!-- /AUTO -->

## 3. 맵마다 Unity가 재질을 고르는 방식

**칸(slot) 방식 — 시계탑 `CT` · 주방 `RK` · 회랑 `PG`**

- 모델 FBX 안 재질 이름이 `<접두어> | <칸>`이면(`CT | stone`, `CT_stone`, `CT _ stone`도 됨), Play에서 `RoyalClockTowerDressing` · `RoyalKitchenDressing` · `PortraitGalleryDressing`의 `Library()`가 칸 표(`Slots`)를 보고 `Resources/<맵>/Materials/<파일>`로 바꾼다. 칸 표에 없는 이름은 FBX 재질 그대로 남는다.
- 칸 표: 시계탑 `RoyalClockTowerDressing.Slots.cs`, 주방 `RoyalKitchenDressing.Slots.cs`, 회랑 `PortraitGalleryDressing.cs`의 `Slots`.
- 텍스처는 **미터 UV**(UV 1칸 = 1 m)에 그려져 있고, 반복 크기는 재질의 타일 값(JSON `tiling`)이 정한다. 새 모델도 미터 UV로 펴면(회랑 `pg_kit.surface_uvs`와 같은 방식) 맵의 기존 조각과 결 크기가 맞는다. `map_materials_blender.py`가 만든 Blender 재질도 같은 타일을 쓰므로 Blender에서 보이는 결 크기가 Unity와 같다.
- 새 칸(새 재질)이 필요하면: `Resources/<맵>/Materials/`에 `.mat`을 더하고 칸 표에 한 줄. 칸 표 파일은 원래 각 맵의 `*_unity_materials.py`가 쓰지만, 그 스크립트는 git 밖 원본 텍스처(`ArtSource/…/textures/library`)가 있는 PC에서만 돈다 — 다른 PC에서는 손으로 한 줄 더하고 그 맵 `PLAN.md`에 적어 둘 것.

**모델 폴더 방식 — 마구간 · 연무뜰**

- 칸 표가 없다. 모델마다 자기 폴더(`Resources/KnightStables/Models/<구역>/<모델>/`, `Resources/FlagDrillYard/Models/<구역>/<모델>/`)에 든 텍스처 묶음(`*_BaseColor` · `*_Normal` · `*_MetallicSmoothness`)을 입히기 코드가 URP Lit 재질 하나로 만든다. 마구간은 그림이 여럿인 손 모델이면 재질 이름과 같은 그림을 칸마다 씀. JSON의 `model_texture_sets`가 폴더별 그림 목록.
- 바닥 · 벽은 이름으로 읽는 재질 파일: 마구간 `Assets/Art/PawnRushMap/Resources/PR_KS_Floor_*`(빌더 `KnightStablesBuilder.FloorPic("YardPaving")` 등), 연무뜰 `FlagDrillYard/FDY_Wall` · `FlagDrillYard/Z3/FDY_Z3_Sand`. 벽은 12-17 지금 이 재질 위에 코드가 돌을 더 쌓는다 — 3-1절. 이 바닥들은 `PR_WorldTiled` 셰이더라 **UV와 상관없이 월드 미터로 반복**된다(JSON `world_tile_m`, 예: 마당 판석 3 × 3 m) — 쉬운 길 바닥은 회색 상자에 이 재질만 주면 이어진다. 연무뜰도 마구간 바닥 둘(`PR_KS_Floor_YardPaving` · `PR_KS_Floor_LoftPlanks`)을 빌려 쓴다.

### 3-1. 벽 — 12-17 지금

**1-4 나이트 마구간 — 시계탑 돌을 코드가 하나하나 쌓는다** (`KnightStablesDressing.Walls.cs`, 12-16 ~ 12-17)

- 12-14에는 벽 = `PR_CreamAshlar` 한 장(월드 타일 그림)이었다. 지금은 모델을 깐 뒤에도 그려지는 회색 상자 돌 조각(재질 `PR_CreamAshlar`: 벽 · 날개 · 탑 · 문루 몸통 · 흉벽 · 다리 기둥)마다 돌 블록을 쌓는다 — 0.62 m 켜, 돌 너비 0.62 ~ 1.0 m, 모서리를 깎아 둥글게, 면에서 5 cm까지 나오고 윗면 위로는 안 올라간다. 문루의 둥근 탑(서 있는 원기둥)은 둥근 돌 켜.
- 돌 = `KnightStables/Materials/KS_CastleStone`(시계탑 `CT_Stone`의 마구간 복사본: 밝은 크림, 제 그림을 약한 빛으로 더해 그늘에서도 크림, 그림은 `KS_CastleStone_Albedo · _Normal`). 줄눈 = 상자 자체가 `KS_CastleMortar`(밝은 모래색)로 바뀐다. 3.5 m 이상 벽은 밑돌 켜 · 갓돌 켜 · 그 아래 얇은 금 띠(`RoyalClockTower/Materials/CT_Gold`). 좁은 윗면은 판돌, 넓은 윗면은 제 바닥 그대로.
- 흉벽 머리(`Z1_A14_merlon`)와 출구 아치(`Z3_A11_exit_arch`)는 키트 모델을 빼고 그 회색 상자에 같은 돌을 쌓는다.
- **쉬운 길에 새 벽**: `KnightStablesBuilder.Stone(b, name, x0, x1, y0, y1, z0, z1)`로 지으면 저절로 같은 돌. 축에 맞춘 상자만 — 돌려 놓거나 기운 상자는 예전의 평평한 `PR_CreamAshlar` 그림으로 남는다. 움직이는 조각(`IStablesPicture` 아래)과 모델에 덮인 상자에는 안 쌓는다(돌 메시가 입히기 뿌리에 붙어 따라가지 않으므로).
- 모델의 돌: `z1_simple_stone` 그림을 쓰는 모델 재질은 Play에서 성벽 색으로 맞춰진다(`StoneTone`, 12-17 — 성벽 재질의 색 × 두 그림의 비, 같은 빛). 새 모델도 그 그림을 쓰면 따로 맞출 것 없다.
- 끄기(그림 견주기용): `KnightStablesDressing.CastleWalls = false` → 12-14의 평평한 벽.

**1-3 깃발 연무뜰 — 시트의 돌 그림 + 판석 윗면 + 갓돌 · 모서리돌** (`FlagDrillYardDressing.cs` `Walls`, `FlagDrillYardStones.cs`, 12-15 ~ 12-17)

- 재질 파일은 그대로 `FlagDrillYard/FDY_Wall`(월드 타일 8.351 × 2 m)이지만 그림을 시트의 돌로 새로 그렸다(`Assets/Art/PawnRushMap/Textures/FDY_Wall_Albedo · _Normal`). `PR_WorldTiled` 셰이더에 손잡이가 늘었다: `_RowShift 1`(타일 줄마다 옆으로 밀어 반복을 숨김) · `_Parallax 0.028`(m) · `_HeightAO 0.65`(노멀 그림 알파의 높이로 줄눈을 깊게) · `_Patches 0.6`(몇 m 단위 얼룩). 모두 0이면 예전 모양이라 이 셰이더를 쓰는 다른 재질(마구간 바닥 등)은 그대로다.
- 윗면: Play에서 재질 복사본에 `_UseTop 1` → 윗면만 따로 `FlagDrillYard/FDY_WallTop_Albedo · _Normal`(1.6 m 판석, `_TopTileSize` 6.4 m).
- 갓돌 · 모서리돌: 열린 윗모서리를 따라 둥근 갓돌(윗면 위 0.22 m, 면 아래로 0.45 m, 밖으로 0.12 m, 길이 약 1.2 m), 열린 모서리를 따라 모서리돌(1 m 켜, 벽 그림의 줄눈과 맞춤). 그림은 돌 아틀라스 `FlagDrillYard/FDY_Stone_Albedo`(4 × 2). 바로 위나 바로 바깥에 다른 회색 상자가 있는 자리는 안 깐다 — 벽이 다른 상자로 이어지는 곳은 평평한 면.
- 어느 상자에: 모델 밖의 켜진 `Cube`, 재질 `M_ClockNoClimb`(`RoyalClockTowerLook.NoClimb` = 빌더의 `Look.NoClimb`), 높이 0.6 m 이상. 원기둥 · 경사 · 0.6 m 미만은 슬레이트 그대로, 기운 상자는 그림만(갓돌 없음). 콜라이더 · 크기 · NoClimb은 빌더 그대로.
- **쉬운 길 주의**(코드에서 읽은 것 — 게임에서 확인한 것은 아니다): 갓돌 · 모서리돌 메시는 상자가 아니라 입히기 뿌리에 붙는다. 그래서 움직이는 상자를 따라가지 않고, 입히기가 돌 때 이미 있는 상자라면 꺼져(비활성) 있어도 깔린다. 쉬운 길이 열릴 때 나타나거나 움직이는 조각은 `Look.NoClimb` 0.6 m 이상 상자로 짓지 말고 3-2절의 재질을 직접 준다.

**2-2 시계탑 · 2-5 주방 · 2-2 초상화 회랑 — 방식은 12-14 그대로**

- 벽은 키트 모델로 덮는다. 회색 상자 벽에 코드가 입히는 것은 없다 — 쉬운 길의 벽도 모델(`Hang.covers`)이나 칸 재질로.
- 늘어난 재질만 있다: 시계탑 칸 `mortar → CT_Mortar`, 주방 `RK_Cook_Bishop · King · Knight · Rook`(요리사 몸 — 사람 전용이라 칸이 없다, 판에 쓰지 말 것).

### 3-2. 쉬운 길 판에 맞출 재질 (12-17 있는 것)

쉬운 길 판은 `Assets/Scripts/PawnRush/ReliefWay.Look.cs`의 `LookOf(sectionId)`가 맵마다 칸 다섯(`Deck` 바닥 · `Trim` 테두리 · `Rail` 난간 · `Runner` 깔개 · `Gold` 금)에 재질을 준다. 새 맵 다섯은 아직 `case`가 없어 `default`(상아색 덱 + 금 난간, R783)로 깔린다. 그 맵 구간의 `case`를 더하고 아래 키를 `Loaded("<키>", 예비 재질)`로 준다. ReliefWay 조각은 UV가 미터인 상자라 칸 재질(타일 값)도 `PR_WorldTiled` 재질도 결 크기가 맵과 맞는다. 어느 칸에 무엇을 쓸지는 기획안에서 사용자가 고른다 — 아래는 고를 거리다.

| 맵 | 돌 · 벽 · 바닥 | 나무 | 금속 · 금 | 천 · 그 밖 |
|---|---|---|---|---|
| 1-4 나이트 마구간 | `KnightStables/Materials/KS_CastleStone` · `KS_CastleMortar`, 바닥 `PR_KS_Floor_YardPaving` · `PR_KS_Floor_Z3GateFlags` · `PR_KS_Floor_Z3StepSlab` · `PR_KS_Floor_Z3TowerWalk` | `PR_KS_Floor_LoftPlanks` | `RoyalClockTower/Materials/CT_Gold`(성벽 금 띠와 같은 것, 빌림) | 짚 `PR_KS_Floor_AisleStraw` · 모래 `PR_KS_Floor_AisleSand` |
| 1-3 깃발 연무뜰 | `FlagDrillYard/FDY_Wall`(윗면 판석까지 원하면 `Walls`처럼 복사본에 `_UseTop`), 바닥 `PR_KS_Floor_YardPaving`(빌림) | `PR_KS_Floor_LoftPlanks`(빌림) | 맵 재질 없음 — 모델 그림뿐. 빌린다면 `CT_Gold` · `CT_Iron` | 모래 `FlagDrillYard/Z3/FDY_Z3_Sand` |
| 2-2 왕실 시계탑 | `RoyalClockTower/Materials/` `CT_Stone` · `CT_Mortar` · `CT_Slate` · `CT_Sand` | `CT_Wood` · `CT_Walnut` | `CT_Gold` · `CT_Brass` · `CT_Bronze` · `CT_Iron` | `CT_Rope` · `CT_Net` · `CT_Enamel` |
| 2-5 왕궁 주방 | `RoyalKitchen/Materials/` `RK_Flagstone` · `RK_Stone` · `RK_Brick` · `RK_Plaster` · `RK_WetStone` | `RK_Oak` · `RK_Ebony` | `RK_Gold` · `RK_Brass` · `RK_Copper` · `RK_Iron` | `RK_Leather` · `RK_Apron` · `RK_Twine` |
| 2-2 왕실 초상화 회랑 | `PortraitGallery/Materials/` `PG_Floor` · `PG_FloorBorder` · `PG_Stone` · `PG_Sandstone` · `PG_Wall` · `PG_Plaster` | `PG_Wood` · `PG_Walnut` · `PG_Ebony` | `PG_Gold` · `PG_Brass` · `PG_Iron` · `PG_Steel` | `PG_Carpet` · `PG_WallCloth` · `PG_Fabric` · `PG_Cloth` |

## 4. 새 모델을 맵에 거는 곳

- FBX는 `Assets/Resources/<맵>/Models/<구역>/`에 둔다(LOD1은 시계탑 · 주방 · 회랑이 같은 폴더의 `<모델>_LOD1`, 마구간은 `<모델>/LOD/`).
- 시계탑 · 주방 · 회랑은 입히기 클래스의 부분 파일에 `static Hang[]` 필드를 하나 더하면 `AllHangs()`가 리플렉션으로 찾는다(`Hang { zone, model, covers = 덮을 회색 상자 이름들, warn = 경고 색을 따를 조각 }`). 쉬운 길 몫은 새 부분 파일(예: `RoyalClockTowerDressing.EasyWay.cs`)로 두면 구역 세션 파일과 안 부딪친다. 새 `.cs`가 Unity 컴파일 목록에 끝내 안 들어간 일이 있었음 — `Docs/Environment/PITFALLS.md` 141.
- 마구간은 `ks_dressing.json` 줄, 연무뜰은 `FlagDrillYardDressing.Z1 ~ Z3.cs` 표.
- 덮인 회색 상자는 **그리기만 꺼지고 콜라이더 · 판정은 그대로**다. 길의 판정을 바꾸는 것은 빌더(회색 상자) 몫.

## 5. 재질로 하지 않는 것

- **경고 · 색 규칙은 재질이 아니다.** 경고 빨강(시계탑 `RoyalClockTowerLook.Comb` 등), 보라 나이트 받침 같은 색 규칙 조각은 회색 상자 쪽 칠로 남기고, 모델은 그 칠을 따른다(`Hang.warn`).
- 불빛 · 불꽃 · 빛나는 유리 · 흔들리는 천은 모델에 굽지 않는다 — Unity 코드가 더한다. 사람은 Tripo(사용자)에서 온다.
- 효과 셰이더(JSON `code_shaders`)는 재질이 아니다: 마구간 다락 물도랑의 물 · 입자(`KnightStables/Water/KS_FlumeWater` · `KS_FlumeParticles`, 12-17), 주방 불 · 반짝임 · 그늘 · 수프(`RoyalKitchenFx/*.shader`). 코드가 계산 결과를 넣어 그리는 것이라 판에 빌려 쓰면 아무것도 안 나오거나 깨진다.
- 원본 텍스처 라이브러리(`ArtSource/PawnRush/*/textures/library`)와 .blend는 git에 없다(R1098, 12-14). 각 맵의 Blender 키트(`ct_kit.preview_materials` 등)는 그 폴더가 있는 PC에서만 그림을 입힌다 — 다른 PC에서는 `map_materials_blender.py`가 Assets의 텍스처로 같은 재질을 만든다.

## 6. 12-14 뒤에 바뀐 것 (12-17 조사)

`git diff 32c7af82 757cfac1`(R1060 문서를 만든 커밋 → 12-17 게임 파일 커밋)의 재질 · 셰이더 · 맵 그림을 맵별로.

| 맵 | 바뀐 것 | 코드 |
|---|---|---|
| 1-4 나이트 마구간 (R1072) | 벽이 시계탑 돌로(재질 `KS_CastleStone` · `KS_CastleMortar`, 그림 `KS_CastleStone_Albedo · _Normal` 새로, 금 띠 `CT_Gold` 빌림), 모델 돌 그림 `z1_simple_stone`의 색을 성벽에 맞춤, 다락 경사로 물도랑의 물 셰이더 둘(효과) | `KnightStablesDressing.Walls.cs` · `KnightStablesFlume.cs` |
| 1-3 깃발 연무뜰 (R1080) | `FDY_Wall` 그림을 시트의 돌로 새로, `PR_WorldTiled`에 `_RowShift` · `_Parallax` · `_HeightAO` · `_Patches` · `_UseTop` 손잡이, 윗면 판석 `FDY_WallTop_Albedo · _Normal`, 갓돌 · 모서리돌 아틀라스 `FDY_Stone_Albedo`, 모델 그림 여럿(사람 포함) | `FlagDrillYardDressing.cs` · `FlagDrillYardStones.cs` |
| 2-2 왕실 시계탑 (R1098) | 칸 `mortar → CT_Mortar` 더함 | `RoyalClockTowerDressing.Slots.cs` |
| 2-5 왕궁 주방 (R1097) | `RK_Cook_*` 넷(요리사, 칸 없음) · 그 그림, `RK_Roast_Albedo` 다시 그림, 효과 셰이더 넷(`RoyalKitchenFx`) | — |
| 2-2 왕실 초상화 회랑 (R1083) | 재질 파일은 그대로(모델 그림 몇 장만) | — |
