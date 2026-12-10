# 프로젝트 용량 정리 기록 (R961)

2026-11-30 · R961 · `main`에서 진행. 정리 직전 커밋은 `3f06ec13`이다.

사용자 요청: "프로젝트 파일 용량이 14.6GB로 너무 커져서 한 번 정리하려고 해. 현재 게임 진행에 있어 실제로 사용하고 있는 리소스들, 테스트를 위한 리소스 정도만 남기고 폐기된 파일, 비효율적인 파일들 등 전부 삭제 및 수정해줘."
범위는 사용자가 네 가지로 정했다: ArtSource는 **최신 원본만 남김**, 받은 원재료는 **모델 원본만 삭제**(소리 원본은 남김), Docs는 **컨셉아트는 줄여서 남김**(지난 검사 캡처 · 흐름 영상 삭제), 폴더 안의 옛 작업 사본은 삭제(로컬 LFS 캐시는 남김).

파일 · 메뉴 · 브랜치 정리는 [R497 정리 안내](PROJECT_CLEANUP_R497.md)가 따로 다룬다. 이 문서는 용량만 다룬다.

## 1. 결과

| 곳 | 정리 전 | 정리 후 | 줄어든 양 |
|---|---|---|---|
| `ArtSource/` | 11.44 GB | 2.93 GB | 8.51 GB (2,350개) |
| `Docs/` | 0.89 GB | 0.70 GB | 0.19 GB |
| `Assets/` | 2.35 GB | 2.29 GB | 0.06 GB |
| 저장소 내용 합계 | 약 14.7 GB | 약 5.9 GB | 약 8.8 GB |
| 폴더 안의 옛 작업 사본 `.worktrees/api-bridge-main` | 8.8 GB | 없음 | 8.8 GB (저장소 밖) |

게임이 읽는 것(씬 · Resources · 코드가 닿는 자산)은 옛 정원 모델 하나 말고는 건드리지 않았다.

## 2. 지운 것

| 묶음 | 개수 · 크기 | 고른 기준 |
|---|---|---|
| 옛 버전 `.blend` | 70개 · 3.81 GB | 같은 파일의 뒤 번호가 있는 것. 대계단 `grand_stair_hall_v2` ~ `v46C`(v47C 남김), 정원 `RoyalWaterGarden_v10` ~ `v32`(v33 남김), `GardenConcept/*Sample_vN`의 앞 번호, `C_Drawbridge_v1` |
| 렌더 · 미리보기 사진 | 1,590개 · 2.11 GB | `stills/` · `previews/` · `Renders/` · `renders_v*/` 폴더, `render_*` · `preview_*` · `*_sheet` · `*_compare` 같은 이름, 정원 `review_v*` — Blender가 다시 그릴 수 있는 결과물 |
| Assets와 똑같은 복사본 | 546개 · 0.90 GB | LFS 해시가 `Assets/`의 파일과 같은 사진 · 모델 · 소리(내보낸 결과가 ArtSource에도 남은 것) |
| AI 모델 원본 | 131개 · 1.66 GB | `MiniGames/*/Source`의 FBX와 그 텍스처, `GrandStairHall/source`, `CarriageYardModels/source` · `source_ai3d`, `statues_raw`, `tripo_raw`, `Garden/source_glb`, `GardenConcept/source`, `Tutorial/Source`, `BanquetHall/tripo` — 손질한 결과가 `.blend`와 게임에 있다 |
| 철회된 내보내기 | 13개 · 0.03 GB | `GrandStairHall/unity_r298_withdrawn/` |
| 지난 검사 캡처 | 23폴더 151개 · 98 MB | `Docs/**/Checks/` 가운데 마지막 커밋이 11-23보다 앞선 폴더 |
| 흐름 영상 | 4개 · 91 MB | `ConceptArt/R788` · `R789` · `R814` · `R815`의 mp4 |
| 컨셉아트 PNG → JPEG | 19장 · 48 MB → 5 MB | 스크립트가 읽지 않는 폴더의 것만(§3) |
| 옛 정원 모델 | 3개 · 58.7 MB | `Assets/Resources/PawnRushGarden/`의 FBX 둘과 동작 JSON. 코드 · 씬 · 프리팹 어디서도 읽지 않는데 Resources라 빌드에 들어가던 것 |

## 3. 남긴 것과 까닭

- **최신 `.blend` 212개(1.76 GB)와 스크립트 · 문서 전부.** 맵을 고칠 때 여는 파일이다.
- **남긴 `.blend`가 읽는 파일 150개(0.49 GB).** 212개를 Blender로 열어 `bpy.utils.blend_paths`로 바깥 파일을 뽑았다. 옛 버전(`BoatsSample_v1.blend`)이나 Assets와 같은 복사본이어도 여기에 들면 남겼다. `Docs/PawnRush/ConceptArt`의 PNG 15장도 여기에 든다.
- **소리 원본 783개(0.19 GB)** — `Sfx/raw`, `Music/raw`, `Sound/raw`. 굽는 스크립트(`bake_*.py`)가 다시 읽는다. Mixamo 애니메이션 원본과 참고 사진도 남겼다.
- **게임 쪽 도구가 읽는 것** — `bh_blockout.json`, `ro_blockout.json`, `ArtSource/PawnRush/Endgame/`(`EndgameModelImport`), `ArtSource/SkillSfxRegen2026/`(`Tools/Sfx/Regen2026`).
- **컨셉아트 251장은 PNG 그대로(422 MB).** 아트 스크립트가 `ConceptArt/<요청>/AssetRefs` 같은 폴더를 변수로 잡아 색 견본 · 텍스처 · 비교 사진의 입력으로 읽는다(`bh_textures.py`, `ro_textures.py`, `rl_textures.py`, `r5xx_material_swatches.py` …). 손실 압축으로 바꾸면 다시 구운 텍스처가 달라지므로, 코드가 폴더 이름이나 파일 이름을 한 번이라도 적은 것은 바꾸지 않았다.
- **최근 1주 검사 캡처(17폴더 236개 · 102 MB)와 트레일러 영상(102 MB).**
- **Assets의 나머지.** 씬에도 Resources에도 닿지 않는 것은 91개 15 MB뿐이고(기물 리그 FBX 등), 편집기 코드가 경로를 조립해 읽을 수 있어 두었다. Resources 안에서 이름이 코드에 없는 124 MB는 `_mask` · `_normal` · `_MS` 같은 접미사를 붙여 읽는 텍스처다.

## 4. 함께 바꾼 것

- **모델 가져오기 설정 틀을 옮김.** 내보내기 스크립트 14개(`bh_kit.py`, `ro_kit.py`, `rl_kit.py`, `export_rcy.py`, `cr13_common.py`, `mg_export.py`, `c_install.py`, `d_install.py`, `promotion_pad_v2.py`, `rl_giant_model.py`, `export_concept.py`, `export_plaza_v2 ~ v4.py`)가 새 FBX의 `.meta`를 만들 때 옛 정원 모델의 `.meta`를 틀로 읽고 있었다. 같은 내용을 `ArtSource/Common/ModelImportTemplate.fbx.meta`에 두고 스크립트의 경로만 바꿨다.
- **문서 링크 41곳**을 `.png`에서 `.jpg`로 고쳤다(18개 문서).
- 지워진 사진 · 영상을 가리키는 **옛 기록의 링크는 그대로 두었다**(HISTORY · VALIDATION · 보관 문서 · 스크립트 주석 · 생성 로그). 그 시점의 기록이라 고치지 않는다. 필요하면 §5로 꺼낸다.

## 5. 되살리는 방법

지운 파일은 모두 git 기록에 있다.

```
git checkout 3f06ec13 -- "ArtSource/PawnRush/Garden/RoyalWaterGarden_v32.blend"
git diff --name-status 3f06ec13 HEAD -- ArtSource Docs Assets     # 지운 것의 전체 목록
```

LFS 파일의 실제 내용은 이 PC의 `.git/lfs`에 남아 있어 내려받지 않고 바로 꺼내진다. `git lfs prune`을 하면 GitHub LFS에서 다시 받아야 하고, 이 저장소는 LFS 용량 한도에 걸린 적이 있으니(11-27) 정리 결과에 빠진 것이 없다고 확인한 뒤에 한다.

## 6. 하지 않은 것

| 항목 | 크기 | 까닭 |
|---|---|---|
| Assets 텍스처 63장의 원본 줄이기 | 약 208 MB | 원본이 가져오기 최대 크기보다 크다(4096 → 2048이 15장, 1024 → 512가 44장). 줄여도 게임 그림은 같지만 원본 해상도를 잃는다. **사용자 결정 대기** |
| 음악 WAV 8곡 | 63.5 MB | 48 kHz 스테레오 무손실 원본. 손실 압축 파일로 바꾸면 Unity가 한 번 더 압축해 음질이 깎인다 |
| 로컬 LFS 캐시(`.git/lfs`, 14 GB) | — | §5의 안전망. 사용자 결정으로 남김 |
| `RigWork/`(27.5 MB), `.claude/skills`(0.3 MB) | — | 작다. 묻지 않은 범위 |

## 7. 다음에 정리할 때

1. ArtSource 파일을 지우기 전에 남길 `.blend`를 Blender로 열어 읽는 파일을 뽑는다(`bpy.utils.blend_paths(absolute=True, packed=False, local=False)`). 파일 이름 검색으로는 링크된 `.blend`와 텍스처가 안 잡힌다.
2. `Docs/**/ConceptArt`는 문서용 사진이 아니라 **아트 스크립트의 입력**이기도 하다. 형식을 바꾸거나 지우기 전에 코드가 그 폴더 이름을 적는지 본다([PITFALLS 125](../Environment/PITFALLS.md)).
3. `Assets/` 안의 파일은 씬 · 프리팹 · Resources뿐 아니라 **저장소 밖 도구(ArtSource의 스크립트)가 경로로 읽는지**도 찾는다. 옛 정원 모델의 `.meta`가 그랬다.
4. 검사 캡처(`Docs/**/Checks/`)는 사용자가 본 뒤 한 주가 지나면 지워도 된다. 렌더 사진은 ArtSource에 쌓지 말고 필요한 것만 Docs에 둔다.
