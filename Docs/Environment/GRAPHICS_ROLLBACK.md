# 그래픽 롤백 (JY, 2026-12-02 ~)

11-24에 합친 그래픽 업그레이드(JY-gfx, `6cfffda4`)가 사실적이고 웅장해서 가볍고 웃긴 느낌을 깼고, 프레임도 떨어졌다. JY가 항목마다 골랐다: **아예 삭제 / 설정창에서 조절 / 남김 / 다시 맞춤 / 보류**.

- 브랜치: `JY-gfx-rollback-12.4-restore` (main `3cc16195` 위). 처음에는 `JY-gfx-rollback`(main `9971d1c6`에서)으로 만들었다.
- **12-04, R1005:** 승규님이 JY 대신 main에서 패치 전체를 임시로 롤백했다(`3cc16195`). 팀은 JY가 고른 롤백을 쓰기로 해서, 이 브랜치는 그 위에서 R1005가 지운 코드 · 셰이더 · 설정을 되돌리고(HANDOFF 등의 기록은 그대로) 아래 1단계를 얹는다. 그래서 하늘 · 안개 · 구운 간접광 코드 · 홀 조명이 다시 들어온다.
- 왕실 금고(R963 ~)는 판에서 이 브랜치의 색보정(Neutral 톤매핑)을 받아 시험 장면(ACES)과 조금 다르게 보일 수 있다. R1005를 한 이유이므로 합칠 때 같이 본다.
- **1단계(이 브랜치)**: 끄고, 값을 바꾼다. 코드는 남아 있어 한 줄로 되돌릴 수 있다.
- **2단계**: JY가 유니티에서 확인한 뒤, 끈 것의 코드와 텍스처(약 42 MB)를 지운다.

## 1단계에서 바뀐 것

| 항목 | 지금 | 어디 | 되돌리려면 |
|---|---|---|---|
| 빛줄기 | **끔** | `GameShafts.On` | `true` |
| 재질 잔무늬 · 요철 (Gfx Lit) | **끔**, 텍스처도 읽지 않음 | `GameSurfaces.On` | `true` |
| 잔디, 바닥 풀 · 자갈 | **끔** | `GameGrass.On`, `GfxGround.On` | `true` |
| 서재 색보정 | **끔** | `RoyalLibraryLighting.grading` (승규 님 파일) | `true` |
| MSAA · 그림자 | 업그레이드 전으로: MSAA 끔, 그림자 40 m, 캐스케이드 2 | `PC_RPAsset.asset`, `QualitySettings.asset`(PC `antiAliasing` 4 → 0) | 설정창에서 고르거나 자산 값 |
| 주변 그림자(SSAO) | **설정창 새 항목, 기본 끔** | `GameSettings.AmbientOcclusion` | 설정창 |
| 색보정 | 더 밝게(−.15 → .3), 채도 18 → 30, 블룸 .45 → .25, 비네트 끔 | `GameGrade` | 숫자 |
| 홀 색보정 | 비네트 끔, 밝기 +.3, 채도 +6 (밤 천문대는 그대로) | `GameCourses.VignetteScale` · `ExposureLift` · `SaturationLift` | 1, 0, 0 |
| 말 색 | 밝은 크림(매끈함 · 광택은 그대로) | `GameCharacters.Desaturate` · `Tint` | .5, (.9 .83 .75) |
| 반사 프로브 | 26 m마다 → 60 m마다, 해상도 256 → 128, 로딩 순회 중에는 안 그림 | `GameProbes` | 숫자 |
| 마차뜰 색보정 | 노란 기 · 비네트 없앰 | `RoyalCarriageYard.Lighting.cs` (승규 님 파일) | 숫자(주석에 옛 값) |
| 서재 조명 | 늦은 오후 → 아침 빛 | `RoyalLibraryLighting.cs` (승규 님 파일) | 숫자(주석에 옛 값) |

그대로 둔 것: 하늘, 안개, 구운 간접광, 팀 색보정(`GameLook`), 마차뜰 조명, 천문대 밤, HDR 그레이딩.

## 승규 님께 (팀 파일이 바뀐 곳)

- `PC_RPAsset.asset`의 MSAA · 그림자와 SSAO는 **모든 씬**(소드 파이트 · 로비 · 연습장)에 걸린다. 소드 파이트도 MSAA 없이(SMAA는 그대로), 그림자 40 m, SSAO 없이 나온다.
- 11-24 뒤에 만든 곳(튜토리얼의 노을 · 왕실 금고 등)은 그림자 120 m · MSAA 4x에서 맞춘 것이라 한번 봐야 한다. 그림자를 60 m로 올리면 약한 PC에서 프레임당 약 1.8 ms가 든다.
- (R1052, 12-10) 그림자 40 m는 **그림자 거리보다 넓은 지붕 없는 홀**에서 티가 난다: 대연회장(64 × 72 m, 벽 34 m)은 그림자 전용 뚜껑(`GfxMapLights.Lid`)으로 해를 가리는데, 카메라에서 40 m 너머 바닥엔 그림자가 안 그려져 해가 그대로 들었다 — 사용자 "특히 대연회장 같은 경우는 그 맵 안에서도 조명이 확 바뀌니까 어색했어". 그림자 거리는 그대로 두고 그 홀 안에서만 해 세기를 0으로 했다(`GfxMapLights.Maps`의 `GrandBanquetHall` 항목 — 코스 2 기본 실내를 베끼고 `Look.SunInside = 0` → `ZoneLight.SunScale`, [PITFALLS §135](PITFALLS.md)). 같은 짜임의 넓은 홀이 생기면 같은 값을 준다. 함께 코스 2 · 3 구간 조명이 섞이는 거리를 12 → 24 m로(`GameCourses.Blend`, R734의 다른 곳들과 같게).
- 설정창(`GameSettings` · `SettingsWindow` · `PipelineSettings`): 고르기 전에는 **실제로 쓰는 값**을 보여 준다. 전에는 "높음 · 4x"로 보였지만 실제로는 아무것도 적용되지 않았다. 프리셋 **중간**의 값이 새 기본값과 같게 바뀌었다(그림자 중간 · MSAA 끔 · 디테일 높음). 자세한 것은 [UI.md](../Architecture/UI.md)의 "JY 12-02".
- 마차뜰 빛 · 물 · 효과의 단계(`SettingsTier`)는 건드리지 않았다(고르기 전에는 높음).
- 마차뜰 색보정 숫자는 **필드 이름을 바꿔서** 넣었다(`gradeExposure` …). 프리팹에는 값이 안 적혀 있지만, 유니티가 예전에 임포트해 둔 프리팹이 옛 기본값을 들고 있어서 기본값만 바꾸면 적용되지 않았다.
- `PC_Renderer.asset`의 SSAO는 **켠 채로 둬야 한다**. 자산에서 끄면 빌드가 그 셰이더 변형을 빼 버려 설정창에서 켤 수 없다.

## 잰 것 (2026-12-02)

내장 그래픽(AMD, 약한 PC 흉내) 1920 × 1080, 네 곳(물의 정원 · 마차뜰 · 대계단 · 무도회장) 평균, 에디터.

| | 한 프레임 |
|---|---|
| 지금 main | 104.7 ms (빌드 기준 약 92) |
| 이 브랜치 | **45.3 ms** |
| 이 브랜치 + MSAA 4x | 57.9 ms |
| 이 브랜치 + 그림자 60 m | 47.2 ms |

RTX 4080에서는 한 항목의 차이가 잡히지 않는다. 실제 판에서는 빌드 시험으로 다시 봐야 한다([BUILD_TEST_2026-12-01](../Network/BUILD_TEST_2026-12-01.md) §12). 같은 문서의 "마차뜰 첫 0.26초 멈춤"도 그때 함께 본다.

## 2단계에서 지울 때 조심할 것

- `GfxLightShafts`를 지우면 `Settings/DefaultVolumeProfile.asset`의 항목도 같이 지운다(안 지우면 빌드가 시작할 때 스크립트 없음 오류).
- 표면 무늬는 `CFSurface.hlsl`을 쓰는 셰이더(PR_* 여섯, `CoursePattern`, `CFLit`)에도 걸려 있다.
- `GfxMapLights`의 바닥 바꾸기가 `GameSurfaces.Dressed`를 부른다(끄면 받은 재질을 그대로 돌려줌).
- `GfxShots`(사진 · 시간 재기 도구)의 키 `surf` `macro` `lit` `relief` `grass` `ground` `shaft`.
- 엔딩 E 왕좌 계단 홀(`ThroneHallSection`, 브랜치 JY-ending-throne-hall)은 `Resources/Gfx/Sets`의 `limestone` `brass` `canvas`(각 `_mask` `_normal`, 여섯 장)를 직접 불러 쓴다(JY 12-06: 롤백한 것 중 일부는 이 맵에서는 써도 된다). 지우면 오류는 없고 그 홀의 돌 · 금 · 천이 민무늬가 된다. 이 여섯 장은 남긴다.

## 아직 안 한 것

- 홀 조명 수 줄이기(대연회장은 R1170에서 함, 브랜치 `claude/project-thread-8ltvj4`에 보관), 구운 간접광 데이터(1.1 GB) 줄이기: 아직 커밋 안 된 조명 작업과 함께. 서재의 아침 빛도 거기서 다시 맞춘다.
- 해 방향, 텍스처 잔무늬: 보류.
- 반사 프로브를 미리 구워 두는 것: 홀 조명과 함께. (대연회장은 R1170에서 로딩 화면이 지나갈 때 한 번 찍어 둔다)
