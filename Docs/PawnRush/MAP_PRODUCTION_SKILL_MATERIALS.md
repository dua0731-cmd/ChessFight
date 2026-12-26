# 새 맵 제작 스킬 재료 — 모델링 · 연출 · 효과 (2026-12-18 정리)

이 문서는 **스킬 자체가 아니라 스킬을 만들 재료**다. 폰 러쉬 새 맵을 회색 상자 다음 단계(모델링 → 연출 → 효과 · 조명 → 사운드)까지 만들어 온 기록을 한곳에 모았다. 레벨 디자인(구조 · 장치 · 회색 상자)은 이미 스킬 `.claude/skills/pawn-rush-section-design`이 맡고 있어 여기서는 다루지 않는다.

모은 곳: 맵마다의 `PLAN.md` · 구역 `NOTES.md` · `RESULTS.md`, 각 맵 `*Dressing*.cs` · `*Fx.cs` · `*Lighting*.cs` 머리 주석, `HANDOFF.md` §0의 R1072 · R1080 · R1083 · R1097 · R1098 · R1118, `PITFALLS.md`, 앞선 맵(천문대 · 대연회장 · 마차뜰 · 금고실 · 대계단)의 계획서와 사운드 문서, 그리고 사용자께서 여러 채팅에서 정해 주신 작업 규칙(자동 메모리).

> 확인 상태: 아래 대부분은 **사용자 Unity 확인 전**이다. 사용자가 직접 본 것은 따로 표시했다.
>
> **스킬 범위(사용자 12-18 "사운드는 스킬에 넣지 말고")**: 스킬은 모델링 · 연출 · 효과 · 조명까지만 다룬다. 6절의 사운드는 스킬에 옮기지 않고, 앞선 맵 사운드 문서를 가리키는 참고로만 남겼다.

---

## 0. 한눈에 보기

| 맵 | 제작 R | 모델링 방식 | 삼각형(LOD0 → LOD1) | 연출 | 효과 · 조명 | 사운드 | 사용자가 본 것 |
|---|---|---|---|---|---|---|---|
| 1-4 나이트 마구간 | R1072 | 로컬 3D 키트(TRELLIS · Pixal) + Blender 규칙 · 직접 | 구역 1: 154만 → 112만(경량화) | 일꾼(회랑 리그 재사용) · 말 27뼈 클립 5 · 깃발 천 · 금빛 갈매기 데칼 2 m | 실사 예고 · 먼지 · 불티 · GPU 짚 10만 가닥 · 맵 조명 셰이더 | **없음**(기획만) | Unity 스크린샷으로 고칠 것만 알려 주심 |
| 1-3 깃발 연무뜰 | R1080 | TRELLIS 사람 · 북 · 궤 + Blender 돌 · 건물 | 훈련병 8,091 → 2,426 → 808(LOD 3단) | 훈련병 189 · 게양병 · 교관 · 북잡이 · 줄 IK 게양 · 데칼 5 m | 실사 예고 · 모래 · 칼 반짝임 · `FDY_YardLit` | **없음** | 12-12 일부(훈련병 · 벽 · z-fighting) |
| 2-6 초상화 회랑 | R1083 | Blender 키트 정밀(부품마다 "확정") + 사람 · 액자만 Tripo | 393만 → 297만, LOD1 109만 | 기물 일꾼 6몸 21뼈 · 시계 함수로만 움직임 · 그림 찢김 · 데칼 2 m | 예고 테두리 빛(공용 `WarnLook`) · 먼지 · G9 조명 · 25 fps 목표 | **없음**(요청 없음) | 12-12 문 · 액자, 12-13 조명 · 예고 화면 |
| 2-5 왕궁 주방 | R1097 | Blender 키트 정밀(3세션) + 요리사만 Tripo | 171만 → 146만, LOD1 78.5만 | 요리사 11(역할 7) · 클립을 장치 시계로 샘플 · 데칼 | 볼륨 불 · 국물 · 김 · 칼 반짝임 · 선광원 조명 | **없음**(할 일로만) | 12-14 Play 사진으로 고칠 것 |
| 2-2 왕실 시계탑 | R1098 | Blender 키트 정밀(4세션), AI 3D 없음 | 172만 → 170만, LOD1 83만 | 데칼 5 m · 움직이는 장치 모델 · 용수철 종 망치 | 장치 순간 효과(금빛 · 예고 없음) · 광선 행진 빛줄기 | **없음**(계획만) | **12-14 모델 자리 · 40 fps 이상** |
| 3-3 국왕 집무실 | (새 R 받을 것) | 아직 — 컨셉 E · 구도 6장만 | 0 | — | — | — | — |

공통 사실 셋:
- **새 맵 다섯 곳 모두 사운드 파일이 한 개도 없다**(`Assets/Resources/<맵>`에 wav · ogg 0개, 코드에 AudioSource 없음). 사운드는 앞선 맵(대연회장 · 천문대 · 정원 · 금고실)의 방식이 재료다.
- 모델 FBX: 마구간 95 · 연무뜰 46 · 회랑 142 · 주방 70 · 시계탑 67.
- 커밋: 12-18 작업(R1118 온라인 고침 포함)은 아직 커밋 안 됨.

---

## 1. 공통 제작 순서 (실제로 반복된 단계)

1. **회색 상자가 기준.** 크기 · 자리 · 판정 · 주기는 빌더 코드(`<맵>Builder*.cs`, `<맵>Times`)가 정하고, 문서와 다르면 코드를 따른다. 그래픽 작업은 빌더를 고치지 않는다 — 모델이 회색 상자를 **덮고**(렌더러만 끔, 콜라이더 그대로) 움직이는 장치에는 자식으로 붙는다. 판정과 10 cm 넘게 어긋나면 PLAN에 적는다.
2. **블록아웃을 Blender로.** Play에서 지어진 계층을 JSON으로 덤프(`PortraitGalleryBlockoutDump` → `pg_blockout.json`, 대연회장 `BanquetBlockoutDump`) → `*_blockout.py`가 `.blend`로 다시 세운다. 컨셉 그림을 코스 옆에 세워 둔다.
3. **컨셉 그림(Codex).** 사용자가 "성격이 다른 컨셉아트 N장"을 청하면 서로 다른 성격의 안(주방 A~D, 시계탑 A~E, 집무실 E)을 뽑고 사용자가 하나를 고른다. 회색 상자 사진(`Run-<맵>.ps1 -Shots`)을 덩어리 참고로 붙여 덧칠한 정밀 컨셉도 만든다(마구간 KSX, 연무뜰 Exact 13장, 회랑 C1~C9).
   - 레벨 디자인이 안 끝났으면 컨셉은 가볍게 — Codex 한 번, 그림만(사용자 11-22 "컨셉아트만 주라고 토큰 다 달잖아").
4. **에셋 시트(Codex).** 부품 시트 A01~Ann + 재질 견본 T1. 형식: 흰 바탕 한 줄, 같은 3/4 시점, 글자 · 숫자 · 깃발 · 화살표 · 팀색 · 불꽃 · 빛나는 유리 · 흔들리는 천 · 꽃 없음. 시트마다 "Tripo 권장 면 수: 시트 전체 약 N"과 이유를 적는다(손질 목표의 3~5배: 벽 5모듈 약 4만, 소품 5~6개 약 3만, 장치 · 큰 건물 5만+).
   - 실행: `codex exec -s workspace-write < PROMPT.md > codex_log.txt`(codex-cli 0.177은 `--full-auto` 없음). 내장 도구는 1254×1254 정사각 또는 1536×1024. "1024로 저장"이라 쓰면 저장 안 하고 멈춘다. 참조 그림은 한 번에 5장까지. 실제 보낸 글은 `full_*.md`, 기록은 `codex_log_*.txt`.
   - 틀: `Docs/PawnRush/ConceptArt/R503_RepairWing/AssetRefs/PROMPT.md`, 공통 머리말 `*Assets/AssetRefs/_common.md`.
5. **재사용 먼저.** 다른 맵 · 채팅이 만든 모델 · 재질은 그대로 쓴다(마구간 통 · 궤짝 · 벽등 → 주방 · 시계탑, 회랑 사다리 · 연무뜰 그물 → 시계탑, 회랑 일꾼 리그 → 마구간). **단 벽 · 창 · 천장은 그 방 컨셉을 따라 새로 만든다**(11-08 세 방이 똑같아 보인 일). 대연회장 기물 인형(`bh_figures`)은 다시 쓰지 않는다(12-11).
6. **재질부터 굽기.** "재질부터 똑같이 구워" → 시트 T1 칸을 잘라 이음매 없는 타일로(아래 3-3절). 재질만 먼저 Unity에 넣어 보기도 한다(주방).
7. **모델링** — 두 갈래(3-1절). 부품 하나씩: 시트 칸 자르기 → 스크립트로 짓기 → 구운 재질로 3/4 렌더 → **시트 칸 | 렌더 비교 사진** → 사용자 "확정" → 다음 부품.
8. **경량화 → LOD1 → Unity 내보내기 · 걸기.** "모델 외관이 변하지 않을 정도만" — 같은 자리 전 · 후 사진으로 판단.
9. **z-fighting(겹친 면) 고치기** → 맵 전용 **조명**(마지막에) → **연출 · 효과 · 길 안내 데칼** → **온라인 확인**(F12 온라인 시계) → **사운드**.
10. **검사 · 사진**: 공용 사본 `C:\유니티\ChessFight_TestCopy`에서 `Tools/Run-<맵>.ps1`(잠금 하나 — 여러 세션은 차례로). "확인됨"은 사용자가 본 뒤에만.

### 세션 나누기
- **메인(공통 기반) 세션 하나**가 키트 · 재질 라이브러리 · 경량화 도구 · 내보내기 · Dressing 기본 틀 · 시험 한 점을 먼저 만들고, **구역 세션 3개**(시계탑은 ct-shell Z1 / ct-lower Z2 / ct-upper Z3, 주방 rk-west / rk-mid / rk-north, 회랑 pg-floor / pg-air / pg-top + 나중에 pg-shell)가 동시에 돈다.
- 공통 파일(키트 · 재질 칸 · Dressing 기본)은 기반 세션만 고치고, 다른 세션은 메시지로 부탁한다. 구역 세션은 자기 partial(`<맵>Dressing.<구역>.cs`)만 고친다. 벽 공통 모듈(`rk_walls.py`, `ct_walls.py`)은 한 세션이 먼저 만들고 나머지는 불러 쓴다. 모서리 소유도 정한다.
- 무거운 Blender 작업은 사용자 최근 말을 따른다("세션 1개씩" ↔ "한번에 돌려", 12-14 최신 = 한번에).
- 회랑은 G0 시험 한 점(궤짝 + 나르는 액자)을 사용자가 Unity Play로 "이 정도" 확인한 뒤 본 작업에 들어갔다 — 좋은 관문.

---

## 2. 사용자 확인 관문 (멈추고 묻는 곳)

| 관문 | 무엇을 보여 드리나 | 실제 예 |
|---|---|---|
| 컨셉 고르기 | 성격이 다른 안 3~5장 | 주방 "C로 해서 모든 에셋 시트 가져와", 시계탑 A 정오 축제, 집무실 E 진홍 대관식 황혼 |
| 모델링 방식 | Blender 직접 / Tripo · AI 3D / 절차(JY) | 회랑 "jy 절차적이 아닌 내가 하는 방식", 연무뜰 "간단한 건 블렌더 복잡한건 3d로" |
| 부품마다 | 시트 칸 \| 렌더 비교 | 회랑 부품마다 "확정", 시계탑 벽 연구 "(나)로 진행" |
| Unity에 넣기 전 | 삼각형 수 · LOD 계획 | 주방 "넣기 전에 … 삼각형 수 알려주고 … LOD 적용 해" |
| Unity 넣은 뒤 | 사용자가 직접 Play | 시계탑 "확인 했고 평균적으로 40fps 이상" |
| 연출 · 효과 | Play 사진 · 짧은 영상 | 주방 요리사 4/10에서 시작 → "10점이면 보고" |

"10점이면 보고"(12-15 주방 요리사): 채점표(외형 · 이음매 / 변형 / 움직임 · 닿음 / 장치와 맞음 / 기술)로 스스로 점수 → 고침 → 새 사진으로 다시 점수, 10/10일 때만 보고. 중간엔 짧은 한국어 진행 줄만.

---

## 3. 모델링

### 3-1. 두 갈래 — 무엇을 어떻게 만드나

| | 갈래 A: AI 3D + 규칙 (마구간 · 연무뜰) | 갈래 B: Blender 키트 정밀 (회랑 · 주방 · 시계탑) |
|---|---|---|
| 출발 | 팀원 JY의 절차적 맵 순서(`Docs/절차적맵/CLAUDE_인수인계.md` 2-4 · 3-1절) | 대연회장 `bh_kit` 방식을 이어받음 |
| 3D 만들기 | 로컬 3D 키트(`C:\local3d`, TRELLIS.2 · Pixal3D, RTX 2070 8 GB, `--res 1024`, 한 장 약 30분, 결과 약 8천 삼각형) — **이 PC(Iris Xe)에서는 못 돌림**, 다른 PC에서 | 부품마다 헤드리스 Blender 스크립트 `<접두>_z<n>_<부품>.py -- stills / -- export` |
| 반복 · 넓은 면 | 규칙 스크립트 `Rules/Zn/zn_rules.py` — 치수는 C# 상수를 실행 때마다 읽음, 자리표 1,052곳이 모델로 바뀜 | 공용 벽 모듈 · 인스턴스 · 메시 공유 |
| 사람 · 동물 | AI 3D 또는 사용자 Tripo | 사용자 Tripo만(사람은 Blender로 만들지 않음 — 12-13 "너가 블렌더에서 한 건 넣지마") |
| 장점 · 단점 | 빠르지만 돌 · 건물이 망가짐(문루 · 군기실은 Blender로 다시), 얇은 것이 얇음 | 시트와 가장 닮지만 오래 걸림 |

나누는 기준(JY 3-1절): 하나뿐인 조각 같은 것 → AI 3D / 반복되고 치수가 맞아야 하는 것 → 조각은 AI, 놓는 것은 규칙 / 넓고 평평한 면 → 형태는 규칙, 표면은 이어지는 텍스처 / 플레이에 닿는 장치 → 판정 그대로 두고 겉만 씌움.

새 맵 판단 기준(12-16 집무실, 사용자): **"기물이 나오지 않게 한다 … 기물이 있으면 모델링이 더 힘들어지니"** — 장치는 보이는 기계(톱니 · 캠 · 레일 · 체인 · 윈치)가 일하게 설계한다.

### 3-2. 키트 계보와 내용 (갈래 B)
`bh_kit`(대연회장) → `pg_kit`(회랑) → `rk_kit`(주방) → `ct_kit`(시계탑). 들어 있는 것: `lathe · prism · sweep · bevel · join`, 미터 UV `surface_uvs`(U = 긴 축 = 나뭇결), `still_setup`, `neutral_light`(흰 스튜디오 — 필수), `sheet()` · `crop()` · `compare()` · `tris()`, `at()`(Unity (x,y,z) → Blender (x,z,y)), `export(컬렉션, 모델, 구역, pivot)`.

부품 하나의 순서(시계탑 PLAN):
1. 시트 칸을 잘라 `stills/z<n>/ref/`에.
2. `ct_z<n>_<부품>.py`로 짓고 `.blend` 저장.
3. `preview_materials`로 구운 재질 입혀 3/4 렌더.
4. 시트 칸 | 렌더 비교 → **실루엣 → 비례 → 큰 디테일 → 베벨 → 색** 순서로 고침.
5. 회색 상자 참고(`ct_z<n>_ref.py`)와 겹쳐 보기.
6. `RESULTS.md`에 한 줄(삼각형 수, 판정과 다른 곳, 시트와 아직 다른 곳).
끝낼 때 `final/`에 시트 | 최종, 건축은 세 쪽(A01 | 컨셉 | 최종), 컨셉과 같은 방향의 단면 사진.

### 3-3. 재질 · 텍스처
- **칸 이름 고정**: `PG | stone`, `RK | brick`(39칸), `CT | stone`(17칸) 식. `<접두>_unity_materials.py`가 URP Lit `.mat` · 텍스처 · 칸 표(`<맵>Dressing.Slots.cs`)를 **자동으로** 쓴다 — 손으로 고치지 않는다. GUID는 경로로 고정.
- 폴더 방식(마구간 · 연무뜰): 모델 폴더마다 `*_BaseColor/_Normal/_MetallicSmoothness`로 Lit 하나.
- **굽는 법**(`ct_textures.py`, `pg_textures.py`, `rk_textures.py`): T1 칸을 직접 잘라 Moisan periodic split으로 이음매 제거 → 타일. 방식 다섯: tile · exact(금속 띠 유지) · mosaic(돌 · 슬레이트를 줄눈에서 잘라 다시 쌓기) · net(구멍) · rope. 줄눈이 깨지는 벽돌 · 돌 · 판석은 직접 그렸다(주방 5종).
- 넓은 바닥 · 벽: 월드 좌표 재질(`ChessFight/WorldTiled`, 마구간 `PR_CreamAshlar`, 바닥 한 장 4 m). 새 맵 공용 재질 목록은 `NEW_MAP_MATERIALS.md/.json`(+ `Tools/PawnRush/new_map_materials.py`, Blender 쪽 `map_materials_blender.py -- <map_id>`).
- **벽 돌의 기준 = 컨셉 개요 패널의 바랜 석회암**(12-17 "난 이런 돌 같은 시트 같은 느낌을 원해"). Codex 시트의 매끈한 돌이 아니다. 채도까지 잰다. 마구간 벽은 12-16에 "왕의 시계탑에 있는 벽으로 교체" → 지금은 `CT_Stone`을 코드가 쌓는다.
- 베이스 컬러에 그림자 · 빛을 그리지 않는다. 색 규칙(ART_PHASES §3): 기능 금 `#E2B23C`는 잡거나 밟는 곳만, 장식 금은 무광 황동 `#9C8354`, 빨강 `#E0483B`는 경고만. 회색 상자 색의 뜻(주황 = 잡는 면, 슬레이트 = 못 잡는 면, 보라 = 움직임, 초록 = 쉼, 빨강 = 경고)을 모델이 지킨다.

### 3-4. 벽 · 지붕 요령
- 공용 벽 모듈 하나에서 탑 · 문루 · 다리 머리가 다 나오게(같은 돌로 보이게). 돌 하나하나 둥근 상자, 줄눈 1.8 cm, 띠 · 처마 앞모서리만 0.2~0.3 m 둥글림. 두께는 바깥으로만, 판정 벽 0.5 m는 그대로.
- 벽 모듈은 이어져야 한다(11-07 "벽은 특히 이어지는 느낌이어야 돼 지금 뛰엄뛰엄 있잖아") — 살짝 겹치고 남는 높이도 같은 재질로 채움.
- 슬레이트 지붕은 한 장씩, 아랫면이 없으면 밑에서 구멍(뒷면 컬링). 박공널 · 처마널 필요.
- 방 안쪽 면만 있으면 밖에서 안이 비친다 → 바깥 면을 더함(주방: 30%로 줄여 뒤집고 1 cm 밖).
- "얇은 건 두툼하게"(12-13 마구간).

### 3-5. 경량화 · LOD
- 원칙: **같은 자리 전 · 후 사진에서 차이가 보이기 직전까지만**, 값은 부품 스크립트에 남김. 판정 사진은 빽빽한 칸을 찍는다(빈 곳을 찍어 통과한 일 — 시계탑 PLAN 5).
- 도구: `ct_lighten.py` · `rk_lighten.py`(`tune/auto/many 3/lite/lodshot`), `pg_lighten`(평면 3~6° 합치기, 재질 · UV · sharp 경계에서 멈추고 원래 법선 옮김), `pg_top_lighten`(평면 1° → 15 cm 안 조각 collapse), 마구간 `z1_lite.py`(120면 이상만, 건초는 0.65까지).
- 결과: 회랑 −24.5%, 주방 −14.6%, 시계탑 −0.9%(둥근 돌은 줄이면 보여 되돌림) → **무게는 LOD1로 던다**.
- LOD1: 1,500 삼각형 넘는 물체를 반으로 → `LOD/<모델>_LOD1.fbx`(이름 · 칸 같음, GUID 고정, Unity Mesh LOD 끔). Unity `<맵>Dressing.Lod.cs`(+ 회랑 `.Cull.cs`: 화면 높이 약 1.9% 아래면 안 그림). 시계탑은 배율 1에서 20 m, 화면 높이 0.03 아래 작은 부품 61개 안 그림. 마구간 `ks_lod.py`: 0.5로 줄이고 0.25 m 미만 조각 빼기, 삼각형 × 자리 수 ≥ 12,000만, LOD1이 80% 넘게 남으면 안 만듦.
- 사람: 연무뜰 훈련병 189명이 150만 → LOD 3단(15% · 5% · 0.6% 화면 높이, `FlagDrillYardModelImport.cs`).
- 큰 메시는 10~24 m 칸으로 나눠야 Unity LOD가 먹는다(정원 · 마차뜰 `split_cells`).
- 성능 목표: 사용자 PC 40 fps 이상(시계탑 실측), 이 PC(Iris Xe) 25 fps 이상(회랑 "이 pc로 프레임 25이상"). 회랑은 모델 3,668개 그림자를 끄고 덮인 회색 상자 654개가 그림자만 그려 21.8~35.6 ms → 12.0~25.6 ms.

### 3-6. 내보내기와 Unity 걸기
- `export(…, pivot)`: pivot 없음 = 구역 틀(Content에 건다). 움직이는 장치는 그 물체의 틀로 낸다. 원점 기준으로 만든 부품에 frame 이름을 또 주면 허공에 뜬다(회랑 PLAN 5-6).
- 걸기: `<맵>Dressing.cs`의 `Hang{zone, model, on, under, covers, blank, warn}`, 구역마다 partial의 `static Hang[]`. 덮은 회색 상자는 렌더러만 끄고 콜라이더 유지. 사람 자리 · 화살표 · 남의 구역 상자는 덮지 않는다. 장치가 스스로 렌더러를 켜고 끄면 `blank`(메시를 비움)를 쓴다.
- 크기가 바뀌는 상자(추 밧줄)에 건 모델은 걸 때 크기를 1로.
- 마구간식: `ks_unity_export.py --zone Zn` → FBX + 자리 `ks_dressing.json`.
- 이름 · 폴더: `ArtSource/PawnRush/<맵>Models/` 스크립트, `Assets/Resources/<맵>/Models/<구역>/` + `LOD/`. 마구간은 `Z<구역>_A<nn>`(AI) · `B<nn>`(Blender) · `R<nn>`(규칙).

---

## 4. 연출

- **모든 움직임은 장치 시계(`ObstacleClock`)의 함수**로만 — 그래야 모든 PC가 같은 것을 본다. 사람은 `Person()` + `Drive = t => …`, 걷기는 걸은 미터에 맞춰 발이 안 미끄러지게. 주방은 클립을 재생하지 않고 장치 시계로 **샘플**해 칼잡이 칼이 장치 칼과 같이 내려온다. 새 온라인 바이트는 만들지 않고 이미 동기되는 상태만 따른다.
- **리깅**: 연무뜰 `Rig/fdy_rig.py`(뼈 21, 30 fps, Legacy, 제자리 동작만 — 옮기고 도는 건 C#)가 공용 코어. 회랑 `pg_rig.py`, 주방 요리사(Tripo 3만 → 8천, 새 UV에 4K 베이크, 뼈는 메시 단면을 재서 맞추고 bone heat), 마구간 말 `ks_r1072_horse_rig.py`(27뼈, 클립 back · hold · idle · lunge · snort, 히트박스 json을 뼈에 붙여 판정이 피부를 따름).
  - 주먹이 가슴에 붙은 모델은 팔을 들면 살이 찢어지듯 늘어남 → `islands` 옵션 · 소매 다시 만들기. 팔이 몸에서 떨어진 A 자세 그림(`RK_cook_<piece>_Apose.png`)으로 Tripo를 받는 게 낫다.
  - 소품은 손 뼈에(`SabreHands`), 줄은 두 뼈 IK로 번갈아 쥐고 깃발은 당긴 줄 길이만큼만 오름(사용자 "너무 정신없이 잡아당겨" → 초당 1.1 m).
- **길 안내 데칼**: 빌더의 금빛 화살표는 그리기만 끄고, 대연회장 `T_Turn_Chevron` 금빛 갈매기를 URP DecalProjector로(회랑 · 마구간 2 m, 연무뜰 · 시계탑 **5 m** — 12-18 사용자 "바닥은 5m 데칼로 안내"). 꺾은선을 따라 재고 첫 표는 1 m 안, 계단은 따라가고 사다리 · 오르는 곳은 없음, 밝기 물결만 흐름, 28 m 밖은 안 그림. 정답이 새는 곳(마구간 ⑥번 말 줄)에는 넣지 않는다. asmdef에 URP 참조와 `CF_URP`.
- **깃발 · 천**: 코드로 흔든다(마구간 `Cloth.cs`, 연무뜰 `FlagDrillYardFlags.cs` 12×6칸 양면, 바람은 `FlagDrillYardWind` 한곳). 그림은 Codex.
- **장치에 붙은 모델의 연출**: 시계탑 용수철 종 망치(째깍마다 0.9초에 16° 당김 → 두 칸 뒤 0.22초에 쳐 39°, 두 번 작게 튐, 종은 1.2° 밀렸다 떨림 — 사용자 "뚝뚝 끊기면서 쳐 자연스럽게 팡"), 주방 통이 띠와 함께 돎 · 롤러 메시를 롤러별로 잘라 돌림, 회랑 틀린 그림이 0.24초 부풀었다 찢긴 모델로 바뀌며 조각 20 · 섬유 · 먼지.
- 카메라 흔들림은 쓰지 않음(마구간 권장안).

---

## 5. 효과(VFX) · 조명

### 5-1. 예고(경고)
- 처음엔 공용 `PortraitGalleryWarnLook`(결은 두고 붉은 주황 물들임 + 노멀 6 mm 테두리 빛, 맥박 초당 1.1 → 6회, 바닥은 데칼 패치)을 마구간 · 주방이 재사용.
- **12-18부터 사용자는 실사 예고를 원함**: 마구간 "예고를 다른 실사로"(콧김 · 해치 덜컹 · 틈 먼지, `LungeBands` · `RedHatchWarnings` · `RedEarsOnHorse` = false), 연무뜰(줄이 들리고 먼지 · 삼베 줄이 팽팽), 주방 "칼 예고를 금 빛이 아닌 다른 연출로"(강철 반짝임 `KitchenGlint` + 착지 그림자 `KitchenShade`), **시계탑 "바닥 안내 금빛을 제외하고 다른 곳에 예고 라는지 금빛 효과는 넣지마"**.
- 요리사 같은 사람에게는 경고 빛을 입히지 않는다(12-16 "기물이 빛나는데 빛나게 하지마").

### 5-2. 입자 · 셰이더 효과
- 장치가 **움직이는 순간에만**, 장치 시계를 읽어 낸다(그림만, 판정 · 패킷 없음, 입자는 PC마다). 순간은 늘 세어 두어 카메라가 돌아와도 밀린 효과가 한꺼번에 안 터진다. 카메라가 가까울 때만(시계탑 85 m, 꽃잎 55 m; 대연회장 `BanquetShowKit.Watched` 홀 + 18 m). `Amount` 하나로 양 전체 조절.
- 재질: 먼지 `KS_HoofDust`(Simple Lit, 128 px 노이즈 아틀라스), 그 외 `PG Dust`(Unlit, 연기 8장 아틀라스). 회랑 먼지는 "과하게 나와 약간만" → 최대 160, α .16.
- 맵별: 마구간 GPU 짚 약 10만 가닥(`KnightStablesStraw` + `KS_StrawBed.shader`, 앉으면 눌림) · 굴뚝 불티(진짜 입자 + 몸 판정) · 건초 더미 입자; 주방 `KitchenFire.shader`(상자 레이마치 볼륨 불 — "작은 것들을 이어 붙여서 … 불 그래픽을 더 좋게") · `KitchenSoup.shader`("실제 국물 같은 효과") · 김 · 물 · 기름; 시계탑 째깍 먼지 · 진자 모래 · 기름 방울(광선으로 바닥 찾아 떨어지는 시간만큼 살고 튐) · 차가운 흰 소리 고리(빛나지 않음); 물보라 GPU 입자는 모든 맵 공용.
- 사용자 방향: "약간의 실사 같은 느낌을 추구하면서 게임적인 요소도 섞어줘"(주방), 먼지 · 예고 "실사에 가깝게"(12-18).
- 성능 예산: 한 화면 입자 250~400알 이하, Iris Xe 25 fps 이상.
- 블룸 기준(VFX README §6): GameLook Threshold 1.2 · Intensity 0.3 · ACES · 노출 +0.6 고정. HDR 사다리: 몸통 ≤1.2, 은은한 빛 1.5~3, 뜨거운 심 4~8, 0.1초 섬광 10~20. 이름으로 찾는 셰이더는 `Resources/VfxShaderKeep.asset`에(빌드에서 사라짐).
- 모델에 넣지 않는 것: **불 · 빛 · 불티 · 연기 · 먼지 · 물 튐 · 흔들리는 천 · 빛나는 유리**. 모델은 빈 컵 · 등 몸통 · 굳은 주름까지, 나머지는 Unity 코드(11-07 "초나 이런 건 못해 … 실제로 불빛이 안나잖아 따로 입혀야 돼 코드로").

### 5-3. 맵 조명 (12-17, 맵마다 세션 하나 — 사용자 "컨셉 아트 조명 … 게임수학 적용")
- 셰이더: 마구간 `KS_StableLight.shader`(깊이 읽어 덧그리는 볼륨 8개 — 볏짚 되쏨 · 화덕 · 해치 빛), 연무뜰 `FDY_YardLit.shader`(wrapped Lambert · 구름 그림자 · 높이 안개, 낮음 품질에서 끔), 주방 `KitchenLit.shader`(URP Lit 쌍둥이 재질로 셰이더만 바꿈, 화덕 · 도랑은 선광원 역제곱 적분 atan, 창 32개, 구리 GGX, 해 끔, 연기 안개), 시계탑 `ClockTowerLight.shader`(빛줄기 광선 행진 · 덧살 그림자 · Beer–Lambert · Henyey–Greenstein, 렌즈 GGX + Smith + Schlick).
- 구역 빛: 공용 `ZoneLight` + `ZoneLightMixer` + `ZoneGrade`(카메라와 구역 상자 거리로 24 m 섞기), `GfxMapLights.Maps`에 자기 항목 → 2코스 기본 실내광이 비켜 섬. 회랑 G9: 등불 점광 #FFC27A · 4 m · 깜빡임, 눈빛 호박색 → 빨강(눈 시계), 반사 프로브 셋.
- **조명은 마지막**에(재질 색이 조명에 끌려가므로). 단 시험 한 점에서 색온도 · 빛 방향은 먼저.
- 12-18 "너무 어두워졌어" → 맵 색 보정에 `GameCourses.ExposureLift` · `SaturationLift`, 비네트 `VignetteScale`. 사진 도구는 후처리 없이 찍어 밝기를 못 잼.
- 조명 장치가 깜빡임을 멈추는 일 → `RoyalKitchenFx`가 LateUpdate마다 빛 세기를 다시 넣음.

### 5-4. 온라인에서만 깨지는 것 (R1118, 12-18 빌드 시험)
- 온라인 장치 시계 = 유닉스 초(약 18억) → `(float)시각` · `long × float`이면 분침 · 드럼 · 말 · 훈련 블록이 멈췄다 튐(PITFALLS 158, 다섯 맵 모두). double로 계산 → 한 주기로 감고 → float. **싱글에서 확인: 코스 프리팹 시험 F12 온라인 시계**.
- 로딩 · 대결 소개 화면이 남긴 주변광 프로브 → 판이 어두움(157).
- 카메라 울렁임: 다른 폰 · 한 프레임 스침 · GPU 메시가 카메라 벽이 됨(159) → `CameraShells` · `OrbitCamera.LooksThrough`.
- 8 m 낙하 규칙은 `FallDistanceRespawn.Cover`로 등록한 구간에서만(지금 시계탑만, 사용자 "시계탑만 두기").

---

## 6. 사운드 — 스킬에 넣지 않음 (사용자 12-18)

새 맵 다섯 곳엔 소리가 아직 없다. 사운드는 이 스킬의 범위 밖이며, 할 때는 앞선 맵 문서를 따로 본다: `Docs/PawnRush/PAWN_RUSH_AUDIO.md`(§0 크기 기준) · `PAWN_RUSH_BANQUET_HALL_SFX.md` · `PAWN_RUSH_OBSERVATORY_SFX.md` · `Docs/Skills/SOUND.md`(R845 유료 요금제) · `ArtSource/PawnRush/BanquetHall/Sound/`(bake · page). 사용자 규칙 둘만 적어 둔다: 소리는 ElevenLabs(코드 합성 금지, 11-29), 사용자가 하나씩 귀로 고른다(11-17).

---

## 7. 사용자 말 모음 (작업 규칙이 된 것, 날짜순)

| 날짜 | 말 | 규칙 |
|---|---|---|
| 11-07 | "에셋 필요하면 똑같이 지피티한테 뭉쳐 있는 사진 요청하면 돼" | 에셋은 Codex 묶음 시트 |
| 11-07 | "사진 줄 때 적정 폴리곤 수도 대략 묶어서 보내" | 시트마다 Tripo 권장 면 수 |
| 11-07 | "각각 맞춰서 폴리곤 수 높여야 할 거 낮춰야 할 거 구분해서 해" | 부품별 늘리기 · 줄이기 · 그대로 표 |
| 11-07 | "초나 이런 건 못해 … 코드로", "천도 마찬가지로 흐느적 거리는게 없잖아" | 빛 · 불 · 흔들리는 천은 코드 |
| 11-07 | "구조물 변경해도 돼", "벽은 특히 이어지는 느낌이어야 돼" | 입구 · 출구 크기만 지키면 껍데기 바꿔도 됨 |
| 11-08 | "다른 채팅에서 썼던 애셋들 … 겹치면 코덱스에 신청 안하고 써도 돼" | 재사용 먼저 |
| 11-08 | "컨셉 아트에 있는 벽 구조물이 다른데 왜 구조물이 다 같아?" | 벽 · 창 · 천장은 그 방 컨셉 |
| 11-17 | "사운드 알아서 채우지 말고 하나하나 할거야" | 소리는 사용자가 하나씩 |
| 11-22 | "코덱스에서 컨셉아트만 주라고 토큰 다 달잖아" | 미완 레벨의 컨셉은 가볍게 |
| 11-29 | 코드 합성 소리는 AI 같다 | 소리는 ElevenLabs |
| 12-11 | "jy 절차적이 아닌 내가 하는 방식", "대연회장 때 기물 다시 재사용 하지마" | 회랑은 Blender 키트 · 사람 새로 |
| 12-11 | "말 같은 경우는 실제 말을 사용 할거야 그러나 L자 전투말 광장 구간은 시트 처럼" | |
| 12-12 | "이정도 퀄리티가 나와야 해"(벽), "빠른 길로 픽셀 3D는 하지 말고" | |
| 12-13 | "특히 얇은 건 두툼하게", "재질과 텍스쳐를 시트랑 같게 사실적으로", "모델 외관이 변하지 않을 정도만 경량화", "너가 블렌더에서 한 건 넣지마"(사람), "아니 기물 모델 말고 구조적 모델링 할 거" | |
| 12-13 | "간단한 건 블렌더 복잡한건 3d로"(연무뜰), "아주 정밀하게 … 특히 벽 모델링을 컨셉시트랑 계속 비교 … 유니티에는 나중에"(주방) | |
| 12-14 | "구역 세션 3개 나눠서 처음부터 끝까지", "유니티에 넣지 말고 블렌더에서 조립 후" → "경량화 LOD … 끝나면 보고하고 유니티에 조립해 느려지지 않게" | |
| 12-14 | "확인 했고 평균적으로 40fps 이상"(시계탑) | 사용자가 본 것 |
| 12-15 | "완벽해 질때까지 평가 후 점수를 내리고 그 점수가 10점을 채울 시 나한테 보고해" | 10점 채점 고리 |
| 12-16 | "z-fighting 있는 곳 많아서 없게 고쳐", "기물이 빛나는데 빛나게 하지마", "기물이 나오지 않게 한다"(집무실) | |
| 12-17 | "난 이런 돌 같은 시트 같은 느낌을 원해", "갓돌도 해주고 아직 안닮았는데?" | 벽 기준 = 컨셉 패널 |
| 12-18 | "바닥은 5m 데칼로 안내 나머지는 알아서", "금빛 효과는 넣지마", "예고를 다른 실사로", "먼지 그래픽을 실사로", "실제로 줄을 잡아 당길 때 올라갈 수 있게", "너무 어두워졌어" | 실사 예고 · 금빛은 데칼만 |

"내가 담당"은 "손으로 하겠다"가 아니라 "여기(Claude 세션)서 하라"는 뜻일 수 있다(11-19 천문대) — 빼기 전에 묻는다.

---

## 8. 함정 (PITFALLS 번호 · 한 줄)

| 번호 | 내용 |
|---|---|
| §24 | Blender → Unity FBX가 반 바퀴 돌아 들어옴(자리 행렬에 R 곱함) |
| §30 · §38 | 면 하나 · 안쪽 면이 뒷면 컬링으로 사라짐 |
| §33 · §41 · §42 | 낱개 조각 Decimate 구멍 / Tripo 줄이면 큰 삼각형이 옆 재질 색 먹음 / Tripo 빈 속 틈 |
| §34 | Unity를 연 채 LFS 받으면 meta GUID 바뀜(재질이 텍스처를 잃고 바닥이 하얘진 일) |
| §39 · 모델링 지침 §10 | z-fighting — 덧대는 장식 1 cm 띄움, FBX끼리 만나면 경계에서 끝내거나 1 cm 엇갈림, `check_coplanar.py` |
| §103 | FBX 오브젝트 이름이 파일 이름과 같으면 두 번 걸림 |
| §105 | 코드로 꼭짓점 늘릴 때 속성 하나라도 빠지면 하얗게 날아감 |
| §153 | 생물 모델 뼈 이름 · 무게 |
| §154 | 장치가 렌더러를 켜고 끄면 '덮기'가 풀림 → `blank` |
| §155 | 모델 겉 상자로 덮임을 판단하면 옆 구조물까지 지움 → 실제 겉면 표본 |
| §156 | Unity가 `.Z2.cs`를 끝내 컴파일 안 함 → `.Z2Lower.cs`로 |
| §157 | 로딩 · 대결 화면이 남긴 주변광 프로브 → 판이 어두움 |
| §158 | 온라인 float 시각 → 장치가 멈췄다 튐(다섯 맵 모두) |
| §159 | 온라인 카메라 울렁임 |
| §160 | 깊이로 만든 표면 방향을 ddx/ddy로 → 점선 띠, 이웃 4점으로 |
| §161 | 구간 상자가 몇 km → float 반복이 안 끝나 OOM(주방) |
| §162 | 8 m 낙하 규칙이 없었음 → `FallDistanceRespawn.Cover` |
| §163 | `zfix.txt`만 커밋되고 굽는 도구는 stash에 |
| 메모리 | Blender FBX import가 fps를 24로 덮어써 클립이 1.25배 길어짐 → import 뒤 fps 설정, 영상 초 확인 |
| 메모리 | 리깅 FBX가 +Z를 보고 들어와 사람이 거꾸로 섬(연무뜰 Z1 NOTES 9.1) |
| 주방 | 숨긴 LOD 사본의 `matrix_world`가 단위 행렬 → 최대 120 m 어긋남, 보이게 한 뒤 `view_layer.update()` |
| 메모리 | 공용 사본 Unity 잠금 — 여러 세션은 잠금 기다리기, 남의 Unity 끄지 않기 |
| 메모리 | 사용자가 연 Unity가 파일 쓰는 중에 다시 컴파일 → 서로 기대는 파일은 빨리 쓰고 Editor.log `error CS` 확인 |

---

## 9. 검사 · 사진 도구

- 맵별 사본 실행: `Tools/Run-KnightStables.ps1 -Dressed/-Play/-ZFix/-ZFight`, `Run-FlagDrillYard.ps1 -Dressed/-Shots/-ZFix`, `Run-PortraitGallery.ps1 -Dump/-Play/-Shots/-Lit/-Perf/-Pick`, `Run-RoyalKitchen.ps1 -Shots/-Grey/-NoLod`, `Run-RoyalClockTower.ps1 -Play/-Shots [-Pick z1,ct_04] [-Grey] [-NoLod]/-LightWalk`, `Run-KingsCabinet.ps1 [-Play]`.
- Play 사진: `RoyalClockTowerPlayShots`(27자리 + 종 망치 7장), `PortraitGalleryPlayShots`, `PortraitGalleryPerf`. 사진 도구는 시계를 멈춰 찍어 **입자가 안 찍힌다** — 효과는 Play에서만 확인.
- 겹친 면: `Tools/Run-CoplanarScan.ps1 [-Bake]`, 맵별 `*ZFight.cs`(→ `zfix.txt`), Blender `GardenConcept/check_coplanar.py`, 마차뜰 `CarriageYardModels/qa/`.
- 조명: `Run-ZoneLightCheck.ps1`, 시계탑 `-LightWalk`.
- 컴파일 · 테스트: `Tools/Test-NetworkCore.ps1`, `Test-NetworkCompile.ps1`, Linux `Tools/run-tests-linux.sh --compile`.

---

## 10. 파일 지도 (스킬 references가 가리킬 곳)

- **계획 · 진행 표**: `ArtSource/PawnRush/RoyalClockTowerModels/PLAN.md`(가장 완성된 본보기, 7절 남은 일) · `RoyalKitchenModels/PLAN.md` · `PortraitGalleryModels/PLAN.md` · `KingsCabinetModels/PLAN.md` · 앞선 맵 `RoyalObservatory/PLAN.md` · `BanquetHall/PLAN.md` · `Docs/PawnRush/RCY_MODELS.md`
- **구역 기록**: `Docs/PawnRush/ConceptArt/KnightStablesAssets/{Z1_gate_stalls_loft,Z2_ring_forge,Z3_tack_bridge_gate}/NOTES.md` · `FxPlan/README.md` · `FlagDrillYardAssets/{DECISIONS.md,Z1_parade_forest,Z2_tower_gallery_bridge,Z3_band_stand_terrace}/NOTES.md` · `RoyalKitchenModels/stills/k1~k3/RESULTS.md` · `RoyalClockTowerModels/stills/z1~z3/RESULTS.md`
- **프롬프트 틀**: `ConceptArt/<맵>Assets/AssetRefs/_common.md`, `<맵>Concept/_common.md`, `R503_RepairWing/AssetRefs/PROMPT.md`, `R836_BanquetHallAssets/README.md`
- **Blender 키트 · 도구**: `ct_kit.py` · `ct_walls.py` · `ct_textures.py` · `ct_lighten.py` · `ct_unity_materials.py` · `ct_z1_export.py`(주방 `rk_*`, 회랑 `pg_*` 같은 짝), 마구간 `KnightStables/Rules/{ks_unity_export,ks_lod,wall_texture}.py`, 연무뜰 `FlagDrillYard/Rig/{fdy_rig,fdy_clips_z1~z3}.py`
- **Unity 코드**: `Assets/Scripts/PawnRush/<맵>Dressing*.cs`(`.Lod` `.Slots` `.Z*` `.ZFix` `.Warn`) · `<맵>Fx.cs` · `<맵>Lighting*.cs` · `<맵>WayDecals.cs` · `<맵>People*.cs` · `PortraitGalleryWarnLook.cs` · `PortraitGalleryDust.cs` · 에디터 `PawnRushEditor/<맵>ModelImport.cs` · `<맵>PlayShots.cs`
- **공통 기준**: `Docs/PawnRush/PAWN_RUSH_ART_PHASES.md` · `PAWN_RUSH_MINIGAME_MODELING.md`(§7 · §8 · §10) · `NEW_MAP_MATERIALS.md` · `COURSE_OPTIMIZATION_2026-11-13.md` · `Docs/VFX/README.md` · `Docs/Skills/EFFECTS.md` · `Docs/PawnRush/PAWN_RUSH_AUDIO.md` · `Docs/Skills/SOUND.md`(R845) · `Docs/절차적맵/CLAUDE_인수인계.md`

---

## 11. 스킬로 만들기 전에 메울 빈 곳

1. ~~**stash에만 있는 도구**~~ → **12-18에 작업 폴더로 꺼냄(13절)**. 원래 기록: **stash에만 있는 도구**(GitHub Desktop `stash@{0}`, seoungtest): `rk_k3_tripo_cooks.py`(요리사 리깅) · `rk_k3_cook_roles.py` · `pg_fdy_rig.py` · `KnightStablesZFight.cs` · `FlagDrillYardZFight.cs` · `PortraitGalleryZFight.cs` · `RoyalClockTowerZFight.cs`(겹친 면 굽는 도구) 등. 스킬이 가리키려면 작업 트리로 꺼내야 한다 — 사용자 허락 필요. 마구간 말 리그 원본도 stash에만 있고 고친 내용은 `ks_r1072_horse_rig_1218.patch`.
2. **그림이 이 PC에 없음**: 시계탑 컨셉 A · 시트 PNG(프롬프트 · 로그만 있음), 회랑 Exact(요청문만). 스킬의 본보기 그림은 다른 PC나 사용자에게서 받아야 한다.
3. **문서에 없는 작업**: 주방 12-15 ~ 17(요리사 · VFX · z-fix · 롤러 · 데칼), 시계탑 12-16 고침, 마구간 12-16 · 17은 HANDOFF · PLAN에 항목이 없고 코드 주석 · 커밋 메시지에만 있다.
4. **`Docs/Environment/AI_WORKFLOW.md`에 Codex 그림 · Tripo · 로컬 3D 키트 · ElevenLabs 절차가 없다** — 지금은 자동 메모리에만 흩어져 있다. 스킬이 그 자리를 맡는다.
5. `.claude/skills/references/*.md`(polycount-budgets 등)는 외부 Blender 스킬 팩의 일반 AAA 숫자라 **이 프로젝트 숫자와 다르다**(이름 `SM_` vs `PR_`, LOD 100/50/25/10% vs 이 프로젝트 LOD1 반쪽). 스킬에서는 이 문서의 숫자를 쓴다.
6. main에 없는 참고 문서: `PAWN_RUSH_ROYAL_VAULT_FX.md`, `Checks/R725_RoyalObservatoryModels/VFX_PERF.md`(seoungtest에만 있는 것으로 보임), 금고실 `Sound/bake.py`.
7. 사운드는 스킬 범위 밖(사용자 12-18) — 6절.
8. **사용자 확인이 거의 없다** — 시계탑 모델 자리 · fps만 확인됨. 스킬의 '좋은 예'로 무엇을 삼을지는 사용자께서 정해 주셔야 한다.

---

## 12. 스킬 구성 제안 (참고)

> **12-18 만듦**: `.claude/skills/pawn-rush-map-production/`(SKILL.md + references 8개 + 시험 문제 3개). 사운드는 넣지 않았다. 아래는 만들기 전의 제안이다.

레벨 디자인 스킬과 같은 꼴로:

```text
.claude/skills/pawn-rush-map-production/
├─ SKILL.md                 언제 쓰나 · 단계와 관문(2절) · 사용자 규칙 요약(7절) · 자가 검수표
└─ references/
   ├─ concept-and-sheets.md  컨셉 · 에셋 시트 · Codex 실행 · 프롬프트 틀(1 · 3-3절)
   ├─ modeling.md            두 갈래 · 키트 · 부품 순서 · 벽 · 재질(3-1 ~ 3-4절)
   ├─ lighten-lod-export.md  경량화 · LOD · 내보내기 · 걸기 · 성능 숫자(3-5 · 3-6절)
   ├─ staging.md             리깅 · 시계 함수 연출 · 데칼 · 천(4절)
   ├─ vfx-and-lighting.md    예고 · 입자 · 맵 조명 · 온라인 함정(5절)
   ├─ sessions.md            세션 나누기 · 공용 사본 · 커밋 범위
   ├─ pitfalls.md            8절 표
   └─ exemplars.md           맵별 요약 표(0절) · 파일 지도(10절)
```

자가 검수표 초안: ① 판정 · 콜라이더 그대로인가 ② 시트 칸 | 렌더 비교 사진이 있나 ③ 빛 · 불 · 천을 모델에 굽지 않았나 ④ 벽은 그 맵 컨셉 패널의 돌인가 ⑤ 경량화 전 · 후 사진이 같은가 ⑥ LOD1 · 화면 높이 컷이 있나 ⑦ 움직임이 장치 시계의 함수인가(온라인 F12로 확인) ⑧ 금빛은 길 안내 데칼에만 있나 ⑨ z-fighting 표를 다시 구웠나 ⑩ 사용자 PC 40 fps · 이 PC 25 fps ⑪ "확인됨"은 사용자가 본 것만인가.

---

## 13. stash에서 꺼낸 도구 (12-18, 사용자 "stash 도구 먼저")

GitHub Desktop `stash@{0}`(seoungtest, 12-17 19:13)에만 있던 새 맵 제작 도구를 main 작업 폴더로 꺼냈다. **git 색인은 건드리지 않았고 커밋하지 않았다. stash는 지우지 않고 그대로 둠.** 칼 스킨(`ArtSource/SwordFight/Skins/Set2` · `Assets/Art/SwordFightSkins`)과 공용 문서(HANDOFF · REQUIREMENTS · VALIDATION · HISTORY · PITFALLS)의 stash 쪽 변경은 꺼내지 않았다.

- **없던 파일 57개 — 그대로 꺼냄.**
  - 겹친 면 굽는 도구: `Assets/Scripts/PawnRushEditor/{PortraitGallery,RoyalClockTower,RoyalKitchen}ZFight.cs`(+ .meta). 마구간 · 연무뜰 것은 이미 있었다.
  - 카메라 뚫림 조사: `PawnRushCameraClip.cs` · `PortraitGalleryCameraScan.cs`(+ .meta), `Tools/Run-CameraClip.ps1`(12-16 "벽이랑 기물이 가까울 때 카메라가 뚫리는 것 조사").
  - 리깅 · 사람: `RoyalKitchenModels/rk_k3_tripo_cooks.py` · `rk_k3_cook_roles.py` · `rk_k3_cook_testbed.py`, `PortraitGalleryModels/pg_fdy_rig.py`, `KnightStables/Rules/horses/ks_r1072_horse_rig.py` + `stills/{calm,saddled}_rig.json`, `FlagDrillYard/APose/*`(A 자세 Tripo 사람 맞추기 9개).
  - 재질 · 모델: `FlagDrillYard/Rules/{wall_relief,wall_from_swatch,arcade_sheet_stone,people_cloth}.py`, `Models/Z1/_build/mast_sheet.py`, `KnightStables/Rules/{castle_stone_clean.py, Z1/r1095/b16_straw_wisps.py, recolor_hay_1216.py}`, `PortraitGalleryModels/pg_g0_outside · g2_reveals · g3_hand_brush · g3_work_canvas · g4_jambs · g5_hook_pole.py`, `RoyalKitchenModels/rk_k1_cook_devices · k2_range_south_end · k3_roast_cut_side.py`.
  - 기록: `ConceptArt/FlagDrillYardAssets/{APose,WallStone}/` 프롬프트 · 로그 · NOTES, `RoyalKitchenAssets/TripoCooks/` 프롬프트 · 로그, 시계탑 `stills/zfix1216/*.txt`.
- **옛 판이던 파일 53개 — stash의 새 판으로 바꿈**(작업 폴더 내용 = stash의 바탕이라 잃는 것 없음): `ct_kit.py` · `ct_walls.py` · `ct_z2_*.py` · `ct_z3_bell.py` · `rk_kit.py` · `rk_k2_range.py` · `rk_k3_*.py` · `pg_rig.py` · `pg_air_clips.py` · `fdy_clips_z1/z3.py` · `fdy_clip_util.py` · `wall_from_sheet.py` · 연무뜰 · 마구간 규칙 · 리그 json, 에디터 `PortraitGalleryPlayShots` · `RoyalKitchenPlayShots` · `RoyalKitchenValidation`, `Tools/Run-{PortraitGallery,RoyalClockTower,RoyalKitchen}.ps1`(이제 `-ZFight` · `-ZFix`; 회랑은 `-Camera`도), 회랑 · 주방 PLAN, 설계서 셋.
- **양쪽이 따로 바뀐 8개.**
  - 3-way로 합침(양쪽 다 살림): 시계탑 `PLAN.md`, `RoyalClockTowerPlayShots.cs`, 마구간 `FxPlan/README.md`, `PAWN_RUSH_SECTIONS.md`, `Docs/PawnRush/README.md`(줄 하나씩 둘 다), 연무뜰 `Z1_parade_forest/NOTES.md`(stash의 15 ~ 17절과 '12. 발코니'를 먼저, 작업 폴더의 12-18 절은 **18절**로 번호를 바꿔 뒤에).
  - **합치지 않음**: `KnightStablesValidation.cs`(작업 폴더가 12-18 새 판; stash의 12-17 말 · 불티 · 물 검사 `Effects` · `Horses` · `Plain` · `FlumeWater`와 코드가 다섯 곳에서 엇갈림 — stash에 남아 있음), `BanquetHall/bh_blockout.json`(만들어지는 데이터).
- 확인: `Tools/Test-NetworkCompile.ps1` 전 어셈블리 PASS(새 오류 없음, `*ZFight.cs`의 `InstanceIDToObject` 사용 중지 경고만). Unity에서 돌려 본 것은 아니다.
- 주의: 나중에 seoungtest에서 이 stash를 pop하면 이미 꺼낸 파일들 때문에 "would be overwritten"으로 멈출 수 있다 — 그땐 꺼낸 파일이 stash와 같은지 보고 지운 뒤 pop.