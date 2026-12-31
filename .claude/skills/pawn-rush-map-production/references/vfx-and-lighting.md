# 효과(VFX) · 조명 · 온라인에서만 깨지는 것

## 1. 예고(경고)
- 처음엔 공용 `PortraitGalleryWarnLook`(결은 두고 붉은 주황 물들임 + 노멀 6 mm 테두리 빛, 맥박 초당 1.1 → 6회, 바닥은 데칼 패치)을 마구간 · 주방이 재사용했다.
- **12-18부터 사용자는 실사 예고를 원한다.** 그 물건이 실제로 보일 몸짓으로 미리 알린다:
  - 마구간 "예고를 다른 실사로": 말 콧김, 해치 덜컹 + 틈에서 먼지. 붉은 예고는 끔(`LungeBands` · `RedHatchWarnings` · `RedEarsOnHorse` = false).
  - 연무뜰: 줄이 들리고 먼지, 삼베 줄이 팽팽해짐.
  - 주방 "칼 예고를 금 빛이 아닌 다른 연출로": 강철 반짝임 `KitchenGlint` + 착지 그림자 `KitchenShade`.
  - 시계탑 "바닥 안내 금빛을 제외하고 다른 곳에 예고 라는지 금빛 효과는 넣지마".
- 사람(요리사 등)에게는 경고 빛을 입히지 않는다(12-16 "기물이 빛나는데 빛나게 하지마").
- 예고는 판정 시각보다 먼저, 같은 장치 시계에서 읽는다. 예고 길이는 레벨 디자인 숫자(설계서)를 따른다.

## 2. 입자 · 셰이더 효과
- 장치가 **움직이는 순간에만**, 장치 시계를 읽어 낸다. 그림만 — 판정 · 패킷 없음, 입자는 PC마다.
- 순간은 늘 세어 둔다 — 카메라가 돌아왔을 때 밀린 효과가 한꺼번에 터지지 않게.
- 카메라가 가까울 때만 돈다(시계탑 85 m, 꽃잎 55 m; 대연회장 `BanquetShowKit.Watched` 홀 + 18 m).
- `Amount` 하나로 양 전체를 조절하고, **낮게 시작한다**(회랑 먼지 "과하게 나와 약간만" → 최대 160알, α .16).
- 재질: 먼지 `KS_HoofDust`(Simple Lit, 128 px 노이즈 아틀라스), 그 외 `PG Dust`(Unlit, 연기 8장 아틀라스).
- 맵별 예:
  - 마구간: GPU 짚 약 10만 가닥(`KnightStablesStraw` + `KS_StrawBed.shader`, 앉으면 눌림), 굴뚝 불티(진짜 입자 + 몸 판정), 건초 더미 입자.
  - 주방: `KitchenFire.shader`(상자 레이마치 볼륨 불 — 사용자 "작은 것들을 이어 붙여서 … 불 그래픽을 더 좋게"), `KitchenSoup.shader`("실제 국물 같은 효과"), 김 · 물 · 기름.
  - 시계탑: 째깍 먼지 · 진자 모래 · 기름 방울(광선으로 바닥을 찾아 떨어지는 시간만큼 살고 튐) · 차가운 흰 소리 고리(빛나지 않음).
  - 물보라 GPU 입자는 모든 맵 공용.
  - 동물원(R1121, 12-21 "물그래픽이 압도하는 현상이 있으면 좋겠어 수학을 적극적으로 사용하여" · "입자 ３０～４０만개"): `RoyalMenagerieWater` + `RM_Water.compute` — 물결 방정식(iWave, 분산 관계에 맞춘 커널), 둑 넘침 수리학으로 폭포 모양 · 두께, Beer–Lambert 물빛, 입자 34만 6천. 무엇을 왜 그렇게 셌는지는 `ArtSource/PawnRush/RoyalMenagerieModels/PLAN.md` 16절. 12-22부터 폭포는 두께 있는 몸통 + 부피 안개(`RM_SprayCloud.shader`)이고, 맵을 열 때 돌 메시 위로 물을 떨어뜨려 물길을 낸다(`RoyalMenagerieWaterCourse.cs`, 16-6절 — 돌을 옮기면 물이 따라간다).
- 결: "약간의 실사 같은 느낌을 추구하면서 게임적인 요소도 섞어줘"(주방), 먼지 · 예고 "실사에 가깝게"(12-18).
- 예산: 한 화면 입자 250 ~ 400알 이하, Iris Xe 25 fps 이상.
- 블룸 기준(`Docs/VFX/README.md` §6): GameLook Threshold 1.2 · Intensity 0.3 · ACES · 노출 +0.6 고정. HDR 사다리: 몸통 ≤ 1.2, 은은한 빛 1.5 ~ 3, 뜨거운 심 4 ~ 8, 0.1초 섬광 10 ~ 20.
- 이름으로 찾는 셰이더는 `Resources/VfxShaderKeep.asset`에 넣는다(안 넣으면 빌드에서 사라짐).
- 코드가 `SetTexture`로 넣는 텍스처(계산 셰이더의 격자 등)도 셰이더 Properties에 `[HideInInspector][NoScaleOffset]`로 선언한다. 안 하면 같은 셰이더를 쓰는 다른 재질의 텍스처로 그려지는 시점이 생긴다(SRP Batcher, 동물원 물 12-22 — `references/pitfalls.md`).
- 모델에 굽지 않는 것: 불 · 빛 · 불티 · 연기 · 먼지 · 물 튐 · 흔들리는 천 · 빛나는 유리. 모델은 빈 컵 · 등 몸통 · 굳은 주름까지.
- 코드: `<맵>Fx.cs`(맵 효과 한곳), 공용 `PortraitGalleryDust.cs`, 기준 `Docs/Skills/EFFECTS.md`.

## 3. 맵 조명 — 마지막에
- 재질 색이 조명에 끌려가므로 조명은 모델 · 재질 뒤에 한다. 단 시험 한 점에서 색온도 · 빛 방향은 먼저 정한다.
- 12-17 맵마다 세션 하나로, 사용자 "컨셉 아트 조명 … 게임수학 적용":
  - 마구간 `KS_StableLight.shader`: 깊이를 읽어 덧그리는 볼륨 8개(볏짚 되쏨 · 화덕 · 해치 빛).
  - 연무뜰 `FDY_YardLit.shader`: wrapped Lambert · 구름 그림자 · 높이 안개, 낮음 품질에서 끔.
  - 주방 `KitchenLit.shader`: URP Lit 쌍둥이 재질로 셰이더만 바꿈, 화덕 · 도랑은 선광원(역제곱 적분 atan), 창 32개, 구리 GGX, 해 끔, 연기 안개.
  - 시계탑 `ClockTowerLight.shader`: 빛줄기 광선 행진 · 덧살 그림자 · Beer–Lambert · Henyey–Greenstein, 렌즈 GGX + Smith + Schlick.
- 구역 빛: 공용 `ZoneLight` + `ZoneLightMixer` + `ZoneGrade`(카메라와 구역 상자 거리로 24 m 섞기). `GfxMapLights.Maps`에 자기 항목을 넣으면 2코스 기본 실내광이 비켜 선다. 회랑 G9: 등불 점광 #FFC27A · 4 m · 깜빡임, 눈빛 호박색 → 빨강(눈 시계), 반사 프로브 셋.
- 12-18 "너무 어두워졌어" → 맵 색 보정에 `GameCourses.ExposureLift` · `SaturationLift`, 비네트 `VignetteScale`. 사진 도구는 후처리 없이 찍어서 밝기를 못 잰다 — 어둠은 Play에서 본다.
- 깜빡임이 멈추는 일 → `RoyalKitchenFx`가 LateUpdate마다 빛 세기를 다시 넣는다.
- 깊이로 만든 표면 방향을 ddx/ddy로 구하면 점선 띠가 생긴다(PITFALLS §160) → 이웃 네 점으로.
- 조명 점검: `Tools/Run-ZoneLightCheck.ps1`, 시계탑 `Run-RoyalClockTower.ps1 -LightWalk`.
- 야외 맵의 큰 구조물 그림자(동물원 새장, 12-27): 그림자 거리 40 m 밖은 비므로 식으로 그린 한 장을 해의 쿠키로 건다(`RoyalMenagerieLighting.cs`). 손으로 쓴 셰이더에는 `_LIGHT_COOKIES`가 있어야 받는다. 갑자기 어두워지면 값보다 쿠키 셰이더 오류를 먼저 본다.
- 연금술실(12-30): 색으로 상태를 말하는 장치(증기 원의 쇠색 · 금색 테) 위에는 색 있는 등을 달지 않는다 — 초록 등 하나가 금색 테를 연두로 바꿨다. 등은 벽에서 6 m 넘게 떼야 뜨거운 점이 안 생긴다. 햇살 공기는 큰 홀에서 금방 화면을 바래게 하니 아주 옅게 시작한다(80 m 홀에서 0.0022는 뿌옇고 0.0006이 맞았다). 밝기는 같은 자리 전 · 후 사진의 평균으로 견주고, 맵에 들어설 때와 낮음 품질은 `AL_ONLY=light`처럼 따로 찍는다(`RoyalAlchemyLabLighting.cs`).
- 코드: `<맵>Lighting*.cs`.

## 4. 온라인에서만 깨지는 것 (R1118, 12-18 빌드 시험)
- **float 시각**(PITFALLS §158, 다섯 맵 모두): 온라인 장치 시계 = 유닉스 초(약 18억). `(float)시각`이나 `long × float`이면 분침 · 드럼 · 말 · 훈련 블록이 2 ~ 3분 멈췄다 튄다. double로 계산 → 한 주기로 감고 → float. 싱글에서 재현: **코스 프리팹 시험의 F12 온라인 시계**.
- 로딩 · 대결 소개 화면이 남긴 주변광 프로브 → 판이 어두움(§157).
- 카메라 울렁임: 다른 폰 · 한 프레임 스침 · GPU 메시가 카메라 벽이 됨(§159) → `CameraShells` · `OrbitCamera.LooksThrough`. 카메라가 벽 · 기물을 뚫는 곳은 `Tools/Run-CameraClip.ps1`로 조사(`references/sessions-and-checks.md`).
- 구간 상자가 몇 km가 되면 float 반복이 안 끝나 메모리가 넘친다(§161, 주방).
- 8 m 낙하 규칙은 `FallDistanceRespawn.Cover`로 등록한 구간에서만(지금 시계탑만, 사용자 "시계탑만 두기", §162).
