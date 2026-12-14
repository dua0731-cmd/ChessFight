# 폰 러쉬 새 맵 다섯 — 재질 읽는 법 (쉬운 길 · 새 조각을 만들 사람에게)

R1060 · 2026-12-14. 사용자: "다른 기획자가 이 맵들에서 쉬운길 코스를 기획하고 모델링 할 때 재질을 자동으로 읽을 수 있도록 메모해줘".

이 다섯 맵(1-4 나이트 마구간 · 1-3 깃발 연무뜰 · 2-2 왕실 초상화 회랑 · 2-2 왕실 시계탑 · 2-5 왕궁 주방)에 **쉬운 길(낙오자 구제 코스)**이나 새 조각을 더할 때, 그 맵과 같은 재질을 손으로 맞추지 않고 바로 읽어 쓰는 법이다. 레벨 디자인 순서 자체는 `pawn-rush-section-design` 스킬과 각 맵 설계서(R1060)를 따른다 — 회색 상자(판정)를 먼저, 모델은 겉만.

## 1. 한 줄 요약

| 하고 싶은 것 | 이렇게 |
|---|---|
| 재질 목록 · 값 보기 | `Docs/PawnRush/NEW_MAP_MATERIALS.json` (맵마다 재질 파일 · 텍스처 · 타일 크기 · 색 · 매끄러움 · 금속 · 투명/잘라내기 · 모델 칸 이름) |
| 목록 다시 만들기 (재질이 바뀐 뒤) | `python Tools/PawnRush/new_map_materials.py` — Assets 안 git에 있는 것만 읽어서 어느 PC에서나 돔 |
| Blender에서 같은 재질로 모델링 | `blender -b my.blend --python Tools/PawnRush/map_materials_blender.py -- clock_tower --save my.blend` (맵 id: `clock_tower` · `kitchen` · `portrait_gallery` · `knight_stables` · `flag_drill_yard`) |
| Unity에서 그 재질이 입혀지게 | 시계탑 · 주방 · 회랑: FBX 안 재질 이름을 `CT \| stone` · `RK \| …` · `PG \| …`로 두면 Play에서 맵의 입히기 코드가 라이브러리 재질로 바꿈 (아래 3절) |

이 PC의 `python`은 Store 껍데기라 아무것도 안 돈다 — Blender에 든 python으로: `"C:/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe" -I Tools/PawnRush/new_map_materials.py`.

## 2. 맵별 재질 (자동 표)

아래 표는 `new_map_materials.py`가 매번 다시 쓴다. 손으로 고치지 말 것.

<!-- AUTO: new_map_materials.py -->
| 맵 | 재질 수 | 이름 규칙 (FBX 재질 이름 → Unity 재질) | 재질 (칸 → 파일) |
|---|---:|---|---|
| 2-2 왕실 시계탑 (R1098) | 16 | `CT \| <칸>` → `Resources/RoyalClockTower/Materials/<파일>` | brass → CT_Brass, bronze → CT_Bronze, enamel → CT_Enamel, glass → CT_Glass, gold → CT_Gold, ink → CT_Ink, iron → CT_Iron, ivory → CT_Ivory, lens → CT_Lens, net → CT_Net, rope → CT_Rope, sand → CT_Sand, slate → CT_Slate, stone → CT_Stone, walnut → CT_Walnut, wood → CT_Wood |
| 2-5 왕궁 주방 (R1097) | 39 | `RK \| <칸>` → `Resources/RoyalKitchen/Materials/<파일>` | apron → RK_Apron, blade → RK_Blade, brass → RK_Brass, brick → RK_Brick, copper → RK_Copper, ebony → RK_Ebony, flagstone → RK_Flagstone, food → RK_Food, glaze → RK_Glaze, gold → RK_Gold, iron → RK_Iron, ivory → RK_Ivory, k2 cabbage → RK_K2_Cabbage, k2 cabbage leaf → RK_K2_CabbageLeaf, k2 cabbage outer → RK_K2_CabbageOuter, k2 cane → RK_K2_Cane, k2 crust → RK_K2_Crust, k2 flour → RK_K2_Flour, k2 garlic → RK_K2_Garlic, k2 ham cut → RK_K2_HamCut, k2 ham skin → RK_K2_HamSkin, k2 herb leaf → RK_K2_HerbLeaf, k2 lavender → RK_K2_Lavender, k2 leek → RK_K2_Leek, k2 leek cut → RK_K2_LeekCut, k2 leek skin → RK_K2_LeekSkin, k2 leek white → RK_K2_LeekWhite, k2 onion → RK_K2_Onion, k2 soup → RK_K2_Soup, k2 wicker → RK_K2_Wicker, leather → RK_Leather, leek → RK_Leek, oak → RK_Oak, plaster → RK_Plaster, roast → RK_Roast, soot → RK_Soot, stone → RK_Stone, twine → RK_Twine, wetstone → RK_WetStone |
| 2-2 왕실 초상화 회랑 (R1083) | 28 | `PG \| <칸>` → `Resources/PortraitGallery/Materials/<파일>` | brass → PG_Brass, canvas → PG_Canvas, carpet → PG_Carpet, cloth → PG_Cloth, crate_iron → PG_CrateIron, crate_wood → PG_CrateWood, ebony → PG_Ebony, fabric → PG_Fabric, floor → PG_Floor, floor_border → PG_FloorBorder, glass → PG_Glass, gold → PG_Gold, iron → PG_Iron, ivory → PG_Ivory, mesh → PG_Mesh, paint → PG_Paint, people → PG_People, people_dark → PG_PeopleDark, people_rook → PG_PeopleRook, plaster → PG_Plaster, sandstone → PG_Sandstone, shavings → PG_Shavings, steel → PG_Steel, stone → PG_Stone, wall → PG_Wall, wall_cloth → PG_WallCloth, walnut → PG_Walnut, wood → PG_Wood |
| 1-4 나이트 마구간 (R1072) | 7 | 칸 없음 — 모델마다 자기 텍스처, 바닥 · 벽은 이름으로 `Resources.Load<Material>` | `PR_KS_Floor_AisleSand`, `PR_KS_Floor_AisleStraw`, `PR_KS_Floor_LoftPlanks`, `PR_KS_Floor_YardPaving`, `PR_KS_Floor_Z3GateFlags`, `PR_KS_Floor_Z3StepSlab`, `PR_KS_Floor_Z3TowerWalk` |
| 1-3 깃발 연무뜰 (R1080) | 2 | 칸 없음 — 모델마다 자기 텍스처, 바닥 · 벽은 이름으로 `Resources.Load<Material>` | `FlagDrillYard/FDY_Wall`, `FlagDrillYard/Z3/FDY_Z3_Sand` |
<!-- /AUTO -->

## 3. 맵마다 Unity가 재질을 고르는 방식

**칸(slot) 방식 — 시계탑 `CT` · 주방 `RK` · 회랑 `PG`**

- 모델 FBX 안 재질 이름이 `<접두어> | <칸>`이면(`CT | stone`, `CT_stone`, `CT _ stone`도 됨), Play에서 `RoyalClockTowerDressing` · `RoyalKitchenDressing` · `PortraitGalleryDressing`의 `Library()`가 칸 표(`Slots`)를 보고 `Resources/<맵>/Materials/<파일>`로 바꾼다. 칸 표에 없는 이름은 FBX 재질 그대로 남는다.
- 칸 표: 시계탑 `RoyalClockTowerDressing.Slots.cs`, 주방 `RoyalKitchenDressing.Slots.cs`, 회랑 `PortraitGalleryDressing.cs`의 `Slots`.
- 텍스처는 **미터 UV**(UV 1칸 = 1 m)에 그려져 있고, 반복 크기는 재질의 타일 값(JSON `tiling`)이 정한다. 새 모델도 미터 UV로 펴면(회랑 `pg_kit.surface_uvs`와 같은 방식) 맵의 기존 조각과 결 크기가 맞는다. `map_materials_blender.py`가 만든 Blender 재질도 같은 타일을 쓰므로 Blender에서 보이는 결 크기가 Unity와 같다.
- 새 칸(새 재질)이 필요하면: `Resources/<맵>/Materials/`에 `.mat`을 더하고 칸 표에 한 줄. 칸 표 파일은 원래 각 맵의 `*_unity_materials.py`가 쓰지만, 그 스크립트는 git 밖 원본 텍스처(`ArtSource/…/textures/library`)가 있는 PC에서만 돈다 — 다른 PC에서는 손으로 한 줄 더하고 그 맵 `PLAN.md`에 적어 둘 것.

**모델 폴더 방식 — 마구간 · 연무뜰**

- 칸 표가 없다. 모델마다 자기 폴더(`Resources/KnightStables/Models/<구역>/<모델>/`, `Resources/FlagDrillYard/Models/<구역>/<모델>/`)에 든 텍스처 묶음(`*_BaseColor` · `*_Normal` · `*_MetallicSmoothness`)을 입히기 코드가 URP Lit 재질 하나로 만든다. 마구간은 그림이 여럿인 손 모델이면 재질 이름과 같은 그림을 칸마다 씀. JSON의 `model_texture_sets`가 폴더별 그림 목록.
- 바닥 · 벽은 이름으로 읽는 재질 파일: 마구간 `Assets/Art/PawnRushMap/Resources/PR_KS_Floor_*`(빌더 `KnightStablesBuilder.FloorPic("YardPaving")` 등), 연무뜰 `FlagDrillYard/FDY_Wall` · `FlagDrillYard/Z3/FDY_Z3_Sand`. 이 바닥들은 `PR_WorldTiled` 셰이더라 **UV와 상관없이 월드 미터로 반복**된다(JSON `world_tile_m`, 예: 마당 판석 3 × 3 m) — 쉬운 길 바닥은 회색 상자에 이 재질만 주면 이어진다. 연무뜰도 마구간 바닥 둘(`PR_KS_Floor_YardPaving` · `PR_KS_Floor_LoftPlanks`)을 빌려 쓴다.

## 4. 새 모델을 맵에 거는 곳

- FBX는 `Assets/Resources/<맵>/Models/<구역>/`에 둔다(LOD1은 시계탑 · 주방 · 회랑이 같은 폴더의 `<모델>_LOD1`, 마구간은 `<모델>/LOD/`).
- 시계탑 · 주방 · 회랑은 입히기 클래스의 부분 파일에 `static Hang[]` 필드를 하나 더하면 `AllHangs()`가 리플렉션으로 찾는다(`Hang { zone, model, covers = 덮을 회색 상자 이름들, warn = 경고 색을 따를 조각 }`). 쉬운 길 몫은 새 부분 파일(예: `RoyalClockTowerDressing.EasyWay.cs`)로 두면 구역 세션 파일과 안 부딪친다. 새 `.cs`가 Unity 컴파일 목록에 끝내 안 들어간 일이 있었음 — `Docs/Environment/PITFALLS.md` 141.
- 마구간은 `ks_dressing.json` 줄, 연무뜰은 `FlagDrillYardDressing.Z1 ~ Z3.cs` 표.
- 덮인 회색 상자는 **그리기만 꺼지고 콜라이더 · 판정은 그대로**다. 길의 판정을 바꾸는 것은 빌더(회색 상자) 몫.

## 5. 재질로 하지 않는 것

- **경고 · 색 규칙은 재질이 아니다.** 경고 빨강(시계탑 `RoyalClockTowerLook.Comb` 등), 보라 나이트 받침 같은 색 규칙 조각은 회색 상자 쪽 칠로 남기고, 모델은 그 칠을 따른다(`Hang.warn`).
- 불빛 · 불꽃 · 빛나는 유리 · 흔들리는 천은 모델에 굽지 않는다 — Unity 코드가 더한다. 사람은 Tripo(사용자)에서 온다.
- 원본 텍스처 라이브러리(`ArtSource/PawnRush/*/textures/library`)와 .blend는 git에 없다(R1098, 12-14). 각 맵의 Blender 키트(`ct_kit.preview_materials` 등)는 그 폴더가 있는 PC에서만 그림을 입힌다 — 다른 PC에서는 `map_materials_blender.py`가 Assets의 텍스처로 같은 재질을 만든다.
