# 경량화 · LOD · 내보내기 · Unity 걸기

## 1. 경량화
- 원칙: **같은 자리 전 · 후 사진에서 차이가 보이기 직전까지만**, 그 값을 부품 스크립트에 남긴다(12-13 "모델 외관이 변하지 않을 정도만 경량화"). 판정 사진은 빽빽한 칸을 찍는다 — 빈 곳을 찍어 통과한 일이 있다(시계탑 PLAN 5).
- 도구:
  - `ct_lighten.py` · `rk_lighten.py`(`tune / auto / many 3 / lite / lodshot`).
  - `pg_lighten`: 평면 3 ~ 6° 합치기, 재질 · UV · sharp 경계에서 멈추고 원래 법선을 옮김. `pg_top_lighten`: 평면 1° → 15 cm 안 조각 collapse.
  - 마구간 `z1_lite.py`: 120면 이상만, 건초는 0.65까지.
- 결과: 회랑 −24.5%, 주방 −14.6%, 시계탑 −0.9%(둥근 돌은 줄이면 보여서 되돌림). **무게는 LOD로 던다.**
- 함정: 낱개 조각에 Decimate를 걸면 구멍(PITFALLS §33). 숨긴 LOD 사본의 `matrix_world`는 단위 행렬이라 최대 120 m 어긋남 → 보이게 한 뒤 `view_layer.update()`(주방).

## 2. LOD
- LOD1: 1,500 삼각형 넘는 물체를 반으로 → `LOD/<모델>_LOD1.fbx`(이름 · 재질 칸 같음, GUID 고정, Unity Mesh LOD는 끔).
- Unity 쪽: `<맵>Dressing.Lod.cs`(+ 회랑 `.Cull.cs`: 화면 높이 약 1.9% 아래면 안 그림). 시계탑은 배율 1에서 20 m, 화면 높이 0.03 아래 작은 부품 61개 안 그림.
- 마구간 `ks_lod.py`: 0.5로 줄이고 0.25 m 미만 조각 빼기, 삼각형 × 자리 수 ≥ 1억 2천만일 때만, LOD1이 80% 넘게 남으면 만들지 않음.
- 사람 무리: 연무뜰 훈련병 189명이 150만 → LOD 3단(화면 높이 15% · 5% · 0.6%, `FlagDrillYardModelImport.cs`).
- 큰 메시는 10 ~ 24 m 칸으로 나눠야 Unity LOD가 먹는다(정원 · 마차뜰 `split_cells`). 가까운 모델과 먼 모델을 **같은 칸 경계로 잘라** 나누거나(동물원 `rm_export.py`), 나눈 칸에서 먼 모델을 만든다(얼음 연못 `ip_lod.py`) — 면 가운데로 따로 나누면 큰 바닥 면이 빠져 틈이 난다(동물원 못 바닥, 12-22).

## 3. 넣기 전에 보고 (관문)
Unity에 넣기 전에 사용자에게: 부품 · 구역별 삼각형 수(경량화 전 → 후 → LOD1), LOD 계획, 예상 무게. 주방 "넣기 전에 … 삼각형 수 알려주고 … LOD 적용 해", 시계탑 "경량화 LOD … 끝나면 보고하고 유니티에 조립해 느려지지 않게". 숫자는 207만처럼 한국어로.

## 4. 내보내기
- `export(컬렉션, 모델, 구역, pivot)`: pivot 없음 = 구역 틀(Content에 건다). 움직이는 장치는 그 물체의 틀로 낸다. 원점 기준으로 만든 부품에 frame 이름을 또 주면 허공에 뜬다(회랑 PLAN 5-6).
- Blender → Unity FBX가 반 바퀴 돌아 들어오는 일(PITFALLS §24): 자리 행렬에 R을 곱한다.
- 리깅 FBX가 +Z를 보고 들어와 사람이 거꾸로 서는 일(연무뜰 Z1 NOTES 9.1).
- Blender FBX import가 fps를 24로 덮어써 클립이 1.25배 길어진다 → import 뒤 fps를 다시 설정하고, 영상을 보이기 전에 초를 확인.
- 갈래 A: `ks_unity_export.py --zone Zn` → FBX + 자리 `ks_dressing.json`.
- 임포트 설정은 에디터 `PawnRushEditor/<맵>ModelImport.cs`.

## 5. Unity에 걸기 (덮기)
- `<맵>Dressing.cs`의 `Hang{zone, model, on, under, covers, blank, warn}`, 구역마다 partial `<맵>Dressing.<구역>.cs`의 `static Hang[]`. 구역 세션은 자기 partial만 고친다.
- 덮인 회색 상자는 렌더러만 끄고 콜라이더 유지. 사람 자리 · 화살표 · 남의 구역 상자는 덮지 않는다.
- 장치가 스스로 렌더러를 켜고 끄면 덮기가 풀린다(PITFALLS §154) → `blank`(메시를 비움).
- 모델 겉 상자로 덮임을 판단하면 옆 구조물까지 지운다(§155) → 실제 겉면 표본으로.
- 크기가 바뀌는 상자(추 밧줄)에 건 모델은 걸 때 크기를 1로.
- Unity가 `.Z2.cs` 같은 이름을 끝내 컴파일하지 않은 일(§156) → `.Z2Lower.cs`처럼 바꾼다.
- 사용자가 연 Unity가 파일을 쓰는 중에 다시 컴파일한다 → 서로 기대는 파일은 빨리 이어서 쓰고 Editor.log의 `error CS`를 본다. Unity를 연 채 LFS를 받으면 meta GUID가 바뀐다(§34, 바닥이 하얘진 일).

## 6. 성능
- 목표: 사용자 PC 평균 40 fps 이상(시계탑 실측, 사용자가 본 것), 이 PC(Iris Xe) 25 fps 이상(회랑 "이 pc로 프레임 25이상").
- 회랑: 모델 3,668개 그림자를 끄고, 덮인 회색 상자 654개가 그림자만 그리게 → 21.8 ~ 35.6 ms → 12.0 ~ 25.6 ms. 그림자를 회색 상자에 맡기는 것이 가장 큰 덜기였다.
- 측정: `Run-PortraitGallery.ps1 -Perf`(`PortraitGalleryPerf`), `-NoLod`로 비교. 사본 숫자는 가늠일 뿐, 사용자 PC 숫자가 기준.
- 효과 하나의 비용(동물원 물, 12-21 ~ 12-22): 사본 GPU는 다른 Unity · Blender와 나눠 써 한 쌍만 재면 20 ms씩 흔들린다 → 효과를 켠 프레임과 끈 프레임을 번갈아 다섯 쌍 재어 가운데 값, 그 차를 '효과의 몫'으로 본다. 항목별은 그 부분만 끄고 잰 차라 서로 겹친다(안개는 입자 안에 들어 있어 따로 더하면 두 번 셈). `RoyalMenagerieValidation`의 물 프레임 줄이 본보기.
- 공통 기준: `Docs/PawnRush/COURSE_OPTIMIZATION_2026-11-13.md`, `PAWN_RUSH_MINIGAME_MODELING.md` §7 · §8 · §10.
