# 1-6 왕실 얼음 연못 에셋 시트 (R1120 제작 3단계, 2026-12-21)

## 사용자가 고른 것
- 회색 상자 확인 뒤 컨셉 **D 파스텔 겨울 과자 장터**("D")를 골랐다. 정밀 컨셉 9장은 `../RoyalIcePondConcept/Exact/`에 있다.
- 모델링 방식은 **Blender 직접**("블렌더에서 할게")이다.
- 둑 바깥 꾸미기는 **A 노점**에 크리스마스를 얹은 안이다. 사용자 말: "A에 크리스 마스 느낌을 주고 싶어 뒤에 있는 성은 없어도 돼". 두 장 가운데 **A3 클래식**을 골랐다("A3 클래식", `../RoyalIcePondConcept/Surround/IPS_A3_classic_christmas.png`).

## 시트의 형식과 쓰임
- 형식은 시계탑 · 주방 · 동물원과 같다.
  - 흰 바탕에 부품이 한 줄로 서고, 모두 같은 3/4 시점이다.
  - 글자 · 숫자 · 깃발 · 화살표 표지 · 사람 · 기물 · 동물 · 불꽃 · 켜진 등 · 빛나는 유리 · 흔들리는 천 · 꽃은 넣지 않았다.
  - 빛 · 천 · 물 튐 · 눈 내림은 Unity 코드가 넣는다.
- 시트는 Blender로 직접 지을 때 견주는 기준이다(시트 칸 | 렌더). 사람 · 동물이 없으므로 **Tripo는 쓰지 않는다** — 시트별 Tripo 권장 면 수도 적지 않는다.

## 만든 방법
- 프롬프트는 `AssetRefs/PROMPT_<시트>.md`, 기록은 `codex_log_<시트>.txt`에 있다.
- 첨부한 그림:
  - 모든 시트: `ref1_chosen_D_pastel.png`(고른 D).
  - A01 ~ A09: 그 자리의 정밀 컨셉 `ref2_IPX_*.png`.
  - A10 · A11: `ref2_IPS_A3_classic_christmas.png`.
- 다시 뽑으려면 `AssetRefs/_jobs.txt`(시트 이름 | 첨부 그림)를 쓴다. 프롬프트를 만든 스크립트는 세션 scratchpad의 `mksheets.py`다.
- Codex `exec -s workspace-write`로 12장을 동시에 돌렸고, 12-21 03:05에 모두 나왔다.

## 시트 목록

| 시트 | 자리 | 든 것 (왼쪽부터) |
|---|---|---|
| [IP_A01_bank_walls_gate](AssetRefs/IP_A01_bank_walls_gate.png) | 둑 · 입구 마당 | 둑 고리벽 칸(약간 휨, 눈 갓) · 금 공 기둥 · 낮은 흉벽 · 마당 문 아치 · 모서리 기둥 · 돌계단 |
| [IP_A02_ice_house_vault](AssetRefs/IP_A02_ice_house_vault.png) | 빙고 | 돌 갈비 · 짚 거적 · 끝벽(해치 · 계단) · 눈 둔덕 · 물통 테와 얼음 덩어리 · 얼음 덩어리 하나 |
| [IP_A03_bridge_pavilion](AssetRefs/IP_A03_bridge_pavilion.png) | 다리 · 섬 | 아치 다리 칸(난간 없음) · 교각 · 정자 받침 · 정자 격자 벽 · 원뿔 지붕(풍향계) · 지붕 눈 쓰는 수레와 고리 레일 |
| [IP_A04_sled_hill_chutes](AssetRefs/IP_A04_sled_hill_chutes.png) | 썰매 언덕 | 언덕 판(난간 · 오르막) · 미끄럼판 · 받침 · 긴 미끄럼 칸 · 끝 착지 · 줄무늬 장대 |
| [IP_A05_slide_tower](AssetRefs/IP_A05_slide_tower.png) | 미끄럼 탑 | 뼈대 칸 · 잡는 격자 · 꼭대기 판 · 지붕 · 미끄럼 시작 · 계단 |
| [IP_A06_ice_saws](AssetRefs/IP_A06_ice_saws.png) | 얼음 톱 | 톱 레일 · 톱 수레 · 톱날 · 잘린 얼음 띠 · 레일 끝 막이 · 얼음 가루 더미 |
| [IP_A07_carousel_windmill](AssetRefs/IP_A07_carousel_windmill.png) | 회전 틀 · 풍차 | 회전 틀 축 · 팔(손잡이) · 굴대와 톱니 상자 · 풍차 몸통 · 풍차 지붕 · 날개 |
| [IP_A08_glaze_carts_rails](AssetRefs/IP_A08_glaze_carts_rails.png) | 광택 다리 | 물 뿌리는 수레 · 모래 수레 · 다리 레일 · 물레바퀴 · 레일 막이 · 모래 상자 |
| [IP_A09_floes_pines_jetty](AssetRefs/IP_A09_floes_pines_jetty.png) | 뜬판 · 둘레 | 얼음 뜬판 둘 · 선착장 판 · 작은 · 큰 전나무 · 눈 바위 |
| [IP_A10_christmas_stalls](AssetRefs/IP_A10_christmas_stalls.png) | 둑 바깥 장터 | 초록 줄무늬 노점 · 크랜베리 줄무늬 노점 · 진저브레드 가게 · 코코아 수레 · 지팡이 사탕 기둥 · 화환 가로등 |
| [IP_A11_christmas_props](AssetRefs/IP_A11_christmas_props.png) | 둑 바깥 장터 | 크리스마스 트리 · 눈사람 · 선물 썰매 · 선물 더미 · 화환 벤치 · 화환 울타리 |
| [IP_T1_material_swatches](AssetRefs/IP_T1_material_swatches.png) | 재질 | 분홍 크림 석회암 · 금 · 꿀색 나무 · 연못 얼음 · 연못 물 · 눈 · 짚 거적 · 분홍 줄무늬 나무 · 무쇠 · 눈 덮인 지붕널 · 크랜베리 나무 · 전나무 잎 |

## 그림과 판정이 다른 곳
크기 · 비례 · 판정은 회색 상자를 따른다(`RoyalIcePondBuilder*`, `RoyalIcePondTimes`).
- **보라색:** A03의 지붕 눈 쓰는 수레와 A07의 회전 틀 축에 회색 상자의 보라(움직임 표시)가 묻어 나왔다. 모델링 때 꿀색 나무 · 무쇠 · 금으로 칠한다(D 컨셉의 수레처럼).
- **풍향계:** A03의 풍향계 화살은 지붕 위의 물건이다. 길 안내가 아니다.
- **다리:** A03 다리 칸에는 아치가 하나뿐이다. 실제 다리는 폭 4 m에 난간이 없고, 섬(높이 3 m) → 꼭대기(5.2 m) → 둑(4.4 m)으로 이어지는 긴 다리다.
- **잡는 격자:** A05 격자 칸의 간격은 그림 그대로가 아니다. 회색 상자의 잡는 면을 따른다.
- **회전 틀 팔:** A07 팔은 길이 7 m이고, 손잡이는 높이 1.3 m다.
- **크랜베리:** A10 · A11 · T1의 크랜베리는 경고 빨강 `#E0483B`보다 짙고 차갑게 굽는다.
- **뜬판:** A09 뜬판은 1.6 m 네모, 두께 0.4 m다.

## 다시 쓸 것 (시트에 없음)
- **통:** 물 뿌리는 수레의 통은 마구간 `Z1_A08_barrel`을 후보로 둔다(재질만 꿀색으로).
- **길 안내:** 바닥 길 안내는 대연회장 `T_Turn_Chevron` 데칼을 쓴다.
- **물:** 연못 물은 `PR_Water` 또는 `PR_GardenClearWater` 셰이더를 후보로 둔다.
- **빌리지 않는 것:** 벽 · 지붕은 다른 맵에서 빌리지 않는다. 이 맵 시트대로 새로 짓는다.

## 상태
시트 12장이 나왔고, 사용자 확인을 기다린다. Unity에서는 아직 아무것도 확인하지 않았다(그림만 있다).

## 하늘의 산타 · 루돌프 · 썰매 (12-25)
사용자: "얼음 연못에 산타랑 루돌프 루돌프 썰매가 하늘에서 움직이면서 무지개 다리를 만들면서 그 연출을 하고 싶은데 코덱스에 애니메이션 리깅 편하게 할 수 있는 사진 3장 줘". 사용자 Tripo용으로 한 장에 하나씩. 그림만 있고, 3D · Unity는 아직 없다.

| 그림 | 자세 | Tripo 권장 면 수 |
|---|---|---|
| [IP_N01_santa](AssetRefs/IP_N01_santa.png) | 정면 A 자세, 짧은 윗옷, 빈손. 모자 방울은 머리에서 떨어져 따로 흔들 수 있다 | 약 30,000 |
| [IP_N02_rudolph](AssetRefs/IP_N02_rudolph.png) | 네 다리가 떨어져 선 자세, 몸에 붙은 띠와 고삐 걸 고리 | 약 30,000 |
| [IP_N03_sleigh](AssetRefs/IP_N03_sleigh.png) | 빈 좌석, 뒤 칸에 선물, 앞에 고삐 걸 고리 둘. A11의 썰매 모양을 따름 | 약 30,000 |

- 받은 모델은 산타 · 루돌프 14,000, 썰매 18,000으로 줄여 씀(먼 판 5,000 ~ 6,000).
- 그림에 넣지 않은 것(Unity에서 만든다): 고삐, 코의 빛, 무지개 다리, 반짝이.
- 산타 첫 그림(방울이 머리 뒤에 숨음)은 `AssetRefs/old_N/`에 두고 쓰지 않는다.
