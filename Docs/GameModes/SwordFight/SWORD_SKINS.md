# 소드 파이트 칼 스킨 (R1133)

2026-12-22 · `seoungtest` · 사용자 화면 확인 전

칼 스킨은 **모양만** 바꾼다. 공격 범위(`BladeLength`) · 시간 · 판정은 기본 칼 그대로다(규칙 잠금 R1025).

## 지금 상태

- Unity에 들어간 스킨: **세트 1 · 세트 2 · 세트 3(조선 나전칠기)**, 다섯 자루씩 열다섯 자루(폰은 소드 파이트에 없음).
- 보이는 곳: **스킬 시험 씬에서만, 에디터에서만.** 실제 경기 · 로비 · 빌드에는 나오지 않는다(사용자 12-17 "인 게임은 적용 시키지 말고 스킬 아레나에서만", "에디터 전용으로").
- 사용자가 원본 모델을 보고 "충분해 유니티에 넣어"(세트 3), "잠깐 칼 완료된 최종본 스킬 아레나에 넣어"(세트 1 · 2)라고 했다(12-22). Unity 화면은 아직 사용자가 보지 않았다.

## 보는 법

1. 메뉴 `ChessFight → Sword Fight → Open Skill Test` → Play.
2. `1` ~ `5`로 기물을 고른다. 처음에는 세트 1을 들고 있다.
3. `Y`(또는 왼쪽 창의 "칼 스킨" 버튼)로 기본 칼 → 세트 1 → 세트 2 → 세트 3을 차례로 바꾼다.

## 열다섯 자루

| 기물 | 무늬 | 파일 이름 | 손 위치 값 |
|---|---|---|---|
| **세트 1** | | | |
| 킹 | 옥새 | `KingSkin_JadeSeal` | 0.1715 |
| 퀸 | 별자리 | `QueenSkin_Constellation` | 0.2021 |
| 룩 | 서리 성채 | `RookSkin_FrostCitadel` | 0.2530 |
| 비숍 | 스테인드글라스 | `BishopSkin_StainedGlass` | 0.1200 |
| 나이트 | 번개 | `KnightSkin_ForkedLightning` | 0.1859 |
| **세트 2** | | | |
| 킹 | 백사자 | `KingSkin_WhiteLion` | 0.1579 |
| 퀸 | 모르포 나비 날개 | `QueenSkin_MorphoWing` | 0.1693 |
| 룩 | 청화백자 성채 | `RookSkin_PorcelainCitadel` | 0.1650 |
| 비숍 | 자수정 주교관 | `BishopSkin_AmethystMitre` | 0.0862 |
| 나이트 | 천마의 날개 | `KnightSkin_PegasusWing` | 0.1520 |
| **세트 3 · 조선 나전칠기** | | | |
| 킹 | 일월오봉 | `KingSkin_SunMoonPeaks` | 0.1424 |
| 퀸 | 봉황과 모란 | `QueenSkin_PhoenixPeony` | 0.0788 |
| 룩 | 해태와 성문 | `RookSkin_HaetaeGate` | 0.1264 |
| 비숍 | 학과 구름 | `BishopSkin_CraneCloud` | 0.1256 |
| 나이트 | 천리마 | `KnightSkin_Cheollima` | 0.1318 |

- 자리: `Assets/Art/SwordFightSkins/<이름>.fbx` · `_Albedo.png` · `_MetalSmooth.png` · `_Normal.png` · `.mat`. 한 자루가 5만 삼각형(기본 칼 6만 안팎), 텍스처 2048 세 장.
- 손 위치 값은 손에서 모델의 가장 낮은 점까지의 거리다. 스킨은 칼끝과 손 자리를 기본 칼에 맞췄고 폼멜 길이만 달라서, 칼마다 값이 다르다.

## 코드

- `SwordFightPawn.cs`: `SkinSets` 표(세트 이름 · 기물별 파일 이름 · 손 위치 값), `SkinSet`(0 기본 칼, 1부터 세트), `UpdateSwordModel`이 모델과 재질을 바꾼다. 스킨은 팀과 상관없이 자기 색을 낸다. 파일이 없으면 기본 칼로 그린다.
- `SwordFightSkillBed.cs`: `swordSkin`(기본 1)과 `Y` 키. 씬을 나가면 `SkinSet`을 0으로 돌린다.
- 새 세트를 넣으려면 파일을 같은 폴더에 두고 `SkinSets`에 한 묶음을 더한다. `Y`와 버튼은 저절로 늘어난다.
- 확인 사진: `Tools/Run-SwordSkinShot.ps1`(사본에서 스킬 시험 씬을 돌려 기본 칼과 스킨을 나란히 찍고, 텍스처와 칼끝 · 손 자리가 기본 칼과 같은지 검사).

## 원본과 다시 만들기

세트 1은 [SET1_README](../../../ArtSource/SwordFight/Skins/SET1_README.md), 세트 2는 [Set2 README](../../../ArtSource/SwordFight/Skins/Set2/README.md)에 명령과 남은 흠이 있다. 아래는 세트 3이다.

`ArtSource/SwordFight/Skins/Set3/`(`Export/` · `*_game.blend` · `check/` · `work/`는 커밋하지 않음 — 아래 순서로 다시 만든다. [README](../../../ArtSource/SwordFight/Skins/Set3/README.md)).

1. `bash tools/go.sh <기물>`: 칠한 모델을 만든다(약 100만 면).
2. `bash tools/build.sh <기물>`: 5만 삼각형으로 줄이고 텍스처를 굽는다(`build_skin3.py`). 손 위치 값이 `KNOB`으로 나온다.
3. `tools/game_check.py`: 칠한 모델과 게임용 모델을 나란히 렌더한다(`<기물>/check/game.png`).
4. `tools/to_unity.py`(Blender로 실행): `Assets/Art/SwordFightSkins`로 옮긴다. 이미 있는 `.meta`와 `.mat`은 건드리지 않는다. 옮기면서 게임에 맞춰 두 가지를 바꾼다. 은은 거울 성질을 반으로 줄이고, 킹 · 비숍 손잡이는 손이 쥐는 자리만 가늘게 한다.

겪은 문제:

- **검은 옻칠이 회색으로 뜸.** Unity 기본 재질은 비금속을 모두 4%로 반사시키는데 옻칠은 0.2 ~ 0.8%다. 옻칠을 아주 어두운 금속으로 바꿔 구워서 맞췄다. 재질 종류를 바꾸지 않은 까닭은 스킬이 칼에 색을 입힐 때(`BladeTint` · 모아 베기) 은 부분도 함께 물들어야 하기 때문이다.
- **은이 어둡게 뜸.** 거울 같은 은이 시험 씬의 어두운 지평선을 그대로 비췄다. 금속 값을 반으로, 윤기를 0.60 이하로 낮춰 은 제 색이 보이게 했다.
- **장갑이 손잡이에 묻힘.** 킹과 비숍의 손잡이가 장갑만큼 굵었다. 손이 쥐는 자리만 킹 70%, 비숍 85% 굵기로 줄였다.
- **손잡이에 지붕 무늬가 찍힘.** 텍스처 좌표가 겹친 것이었다. 줄인 뒤 남은 사각형 면을 삼각형으로 나누고, 배치 전에 재질을 비우고, 겹친 면을 따로 떼어(`tools/uvpack.py`) 없앴다.
- **한 자루 굽는 데 10분 넘게 걸림.** 부품마다 광선을 따로 쏘기 때문이다. 원본 부품을 하나로 합치면 3 ~ 5분이다. 한 번에 하나씩 굽는다.

## 남은 일

- 사용자가 Unity에서 보고 정하기([VALIDATION R1133](../../Network/VALIDATION.md)).
- 정식 장착: 플레이어별 선택, PC 사이 공유, 빌드에 넣기. 아직 요청받지 않았다.
