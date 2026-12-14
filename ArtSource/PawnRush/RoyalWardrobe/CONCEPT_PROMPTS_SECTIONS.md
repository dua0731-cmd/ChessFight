# 왕실 옷방 — 구간별 컨셉 아트 프롬프트 (2026-12-15, R1102 배치)

지금 지은 왕실 옷방(R1102)의 구간마다 컨셉 아트를 만들기 위한 프롬프트다. 그래픽 패스(색 · 재질 · 빛)의 참고 그림을 얻으려는 것이고, 장치의 모양 · 크기 · 박자는 지금 지은 회색 상자 그대로 적었다(크기는 폰 키 1 m를 단위로).

## 쓰는 법

- 그림마다 참고 이미지 둘을 붙인다: **화풍** `ArtSource/PawnRush/RoyalWardrobe/Concept_2026-12-10/00_overview_s11.png`(옷방 — 금빛 · 크림 · 남색 · 체크 대리석 · 샹들리에) · **폰** `ArtSource/PawnRush/RoyalWardrobe/Concept_2026-12-11_ChestLanes/ref2_pawns_in_game.png`.
- 구도까지 맞추고 싶으면 구간마다 적은 **회색 상자 사진**(사본 Unity의 자동 사진, `Docs/PawnRush/Checks/…`)을 셋째 참고로 붙인다 — 이미지에서 구도를 따르는 생성기에서. 12-13 사진은 R1101 · R1102 전 배치라 상자 사이(모자 상자 · 지팡이)와 가위 크기가 다르다 — 글이 우선이다.
- 아래 '바로 붙여 넣는 프롬프트'를 그대로 붙인다. 각 프롬프트 = STYLE + PLAYERS + SCENE + AVOID. 공통 셋은 모든 장이 같은 글자라 여러 장이 한 곳처럼 보인다. 고칠 때는 맨 아래 '공통 블록'을 고치고 모든 장에 같게 넣는다.
- 16:9 가로. 결과가 '확인할 것'을 어기면 어긴 줄을 프롬프트 맨 앞에 적어 다시 만든다.
- 색 · 재질은 사용자의 옷방 컨셉(금빛 · 크림 · 남색 · 분홍 비단)과 후반 구간 재질 이름(크림 · 남색 대리석, 호두 · 단풍나무, 남색 문, 담비 털)에서 골랐다. 12-11 상자 길 프롬프트의 '사암 고딕 홀 · 횃불 · 깃발'은 지금 지은 홀(옷장 3단 · 회랑 · 알코브 · 샹들리에)과 달라 쓰지 않았다.
- 그림 안에 다른 게임의 이름 · 캐릭터 · 모습을 넣지 않는다(프롬프트에도 없다).

| # | 구간 | 파일 이름 |
|---|---|---|
| 0 | 전체 — 문간에서 성문까지 한눈에 | `00_overview.png` |
| 1 | ① 옷장 속으로 — 세 층의 옷장 | `01_wardrobes.png` |
| 2 | 갈림길 — 꼭대기 회랑에서 두 길 | `02_fork.png` |
| 3 | ② 왼쪽 1 — 반지 상자 | `03_left_ring_chest.png` |
| 4 | ② 두 길 — 모자 상자 발판 | `04_hat_boxes.png` |
| 5 | ② 왼쪽 2 — 지팡이 상자 | `05_left_staff_chest.png` |
| 6 | ② 두 길 — 굴러가는 왕홀 다리 | `06_scepter_bridge.png` |
| 7 | ② 왼쪽 3 — 왕관 상자 | `07_left_crown_chest.png` |
| 8 | ② 오른쪽 1 — 티아라 상자 | `08_right_tiara_chest.png` |
| 9 | ② 오른쪽 2 — 귀걸이 상자 | `09_right_earring_chest.png` |
| 10 | ② 오른쪽 3 — 큰 상자 | `10_right_great_trunk.png` |
| 11 | ③ 재단 가위 두 자루 (R1102) | `11_shears.png` |
| 12 | ④ 예복 걸이 1 — 대관식 망토와 향수병을 든 메이드 | `12_robe_rail_1.png` |
| 13 | ⑤ 다림판 — 드레스와 다리미 셋 | `13_ironing_board.png` |
| 14 | ⑥ 예복 걸이 2와 성문 — 끝 | `14_robe_rail_2_and_gate.png` |

## 0. 전체 — 문간에서 성문까지 한눈에

홀 전체를 문간 위에서 성문 쪽으로. 구간 차례와 높이(옷장 → 상자 두 길 → 가위 → 예복 걸이 · 다림판 → 가장 높은 성문)가 한 장에 보이게.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13_hall/01_from_the_doorway.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_lanes/21_room_alone_long_view.png`

### 바로 붙여 넣는 프롬프트 (`00_overview.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - OVERVIEW OF THE WHOLE COURSE: a high view from above the entrance door at the south end, looking north along the whole hall to the gate at the far end. Nearest: three stepped storeys of giant wardrobes across the hall's full width, rising like a staircase of furniture. On top of them a gallery where the course splits into two parallel lanes of giant open jewelry chests on tall stone pedestals, separated by a wide drop with no bridge. Both lanes end on a stone landing; next, two pairs of giant tailor's shears lie point to point in a line, opening and closing over a drop, to a walnut cutting table. There the hall widens into a broader robe chamber: a huge tilted circular rail turning slowly, hung with royal capes, a giant maid pawn on each side holding a perfume bottle; then a giant ironing board on legs with a gown spread over it and three giant irons sliding across; then a second, higher robe rail hung with ball gowns, again between giant maids. At the very end, the highest point: a last platform before the gate, framed by drawn curtains and crowned by a big gold crown. Tiny pawns race at every stage.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 문간에서 성문까지 구간 차례가 한 장에 다 보인다
- 길이 뒤로 갈수록 높아지고, 성문이 가장 높다
- 두 상자 길 사이에 다리가 없다
- 넓어진 예복 방 양옆에 거대한 메이드 폰

## 1. ① 옷장 속으로 — 세 층의 옷장

층마다 옷장 4 · 3 · 2개, 진짜만 지붕 문이 열린다(가짜는 모자 상자 더미가 밀어냄). 층 사이는 사다리로만, 회랑 앞쪽에는 선반 수레.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-10/02_terraces_from_the_doorway.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13_hall/12_wardrobe_bay_close.png`

### 바로 붙여 넣는 프롬프트 (`01_wardrobes.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - SECTION 1: INTO THE WARDROBES. A three-quarter view from just inside the entrance, looking up at a giant staircase of furniture filling the hall's width: three storeys of tall carved wardrobes, four on the bottom storey, three on the middle, two on the top. Each storey's wardrobe roofs form the next storey's gallery walkway, about two and a half pawns higher - too high to jump or reach. Each wardrobe is about four pawns wide, its open front hung with a curtain of robes; inside, a wooden ladder leads up to a hinged door in its roof. Only some wardrobes are true: in a true one the roof door swings open under a green gem lamp and the pawn climbs out onto the gallery above; in a false one a red lamp flashes and a heap of hat boxes bursts out from the back, shoving everyone inside out onto the gallery. A wheeled shelf trolley stacked with folded linen rolls back and forth along the front edge of each gallery. FROZEN MOMENT: a white pawn slips through a curtain of robes into a bottom wardrobe; beside it a false wardrobe spews a tumbling avalanche of hat boxes and two grey pawns sprawl on the gallery; on the middle storey a roof door stands open in green light and a pawn's head pokes out; on the top storey two pawns follow; a trolley rolls toward a waiting pawn. Above, the top gallery where the chest lanes begin.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 옷장이 4 · 3 · 2개로 층마다 줄어든다
- 옷장 안의 사다리와 지붕 문(초록)
- 가짜 옷장에서 모자 상자 더미가 쏟아진다(빨강)
- 회랑 앞쪽의 선반 수레

## 2. 갈림길 — 꼭대기 회랑에서 두 길

두 상자 길의 출발점. 왼쪽 '박자 길'(반지), 오른쪽 '부대끼는 길'(티아라) — 사이는 건널 수 없다.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13_hall/02_from_the_fork.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/04_the_fork_both_lanes.png`

### 바로 붙여 넣는 프롬프트 (`02_fork.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - THE FORK: a view from the top gallery behind the runners, looking north. From here two lanes of giant open treasure chests start, each chest on its own tall stone pedestal about seven pawns above the marble floor: the LEFT lane, the rhythm lane, begins with a chest of flipping gold rings; the RIGHT lane, the jostling lane, begins with a chest of sliding tiaras. The chests are dark oiled walnut with gilded straps and corner plates, lined with deep crimson velvet, their lids thrown back toward the hall walls. Between the two lanes a wide drop with no bridge: once chosen, a lane is yours. At the head of each lane stands a gilded signpost topped with a little sculpture of its first jewel - a ring on the left, a tiara on the right. FROZEN MOMENT: a crowd of pawns pours onto the gallery; some hesitate between the signposts, a white pawn sprints left, two grey pawns jostle right. Far ahead, past the lanes: the landing, the open shears, the turning robe rails and the crowned gate high at the end.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 두 길이 나란히 시작하고 사이는 깊은 낭떠러지
- 길마다 첫 보석(반지 · 티아라)을 얹은 표지판
- 상자는 받침 위, 바닥은 저 아래

## 3. ② 왼쪽 1 — 반지 상자

진주 줄 울타리가 지그재그로 길을 막고, 구멍마다 동전처럼 뒤집히며 도는 금반지. 구멍이 나를 보기 직전에 뛴다(점프 / 점프 + 다이빙). 빠르기는 신호(초록 · 깜빡 · 빨강).

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/07_ring_chest_from_above.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/08_first_ring.png`

### 바로 붙여 넣는 프롬프트 (`03_left_ring_chest.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - LEFT LANE, CHEST 1: THE RING CHEST. A high three-quarter view from the chest's near end, looking along it. The chest is about seventeen pawns long and six wide inside, its walls about one pawn high, its lid thrown back toward the hall wall. Four gates cross it, each a fence of giant strung pearls more than twice a pawn's height, reaching from one side wall; at the other end of each fence is a single opening, so the way zigzags left, right, left, right. Each opening is filled by a giant gold ring about two and a half pawns tall, held by two gold pins at its sides and flipping over and over around them like a tossed coin, so its hole faces the runner only for a moment; the floor under each ring is cut away, so the only way through is to jump - or jump and dive - through the hole just before it faces you. The ring's gem lamp shows its speed: green slow, blinking medium, red fast. A pawn touched by the band is knocked back. FROZEN MOMENT: a white pawn flies mid-dive through a ring's hole; a grey pawn bounces back off a band and tumbles; two pawns crouch before the next ring, timing its turn; one runs the zigzag toward the third gate. Beyond the far end, round hat boxes stand in a line over the drop.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 울타리 구멍이 왼쪽 · 오른쪽 번갈아(지그재그)
- 반지가 양옆 핀에 매달려 동전처럼 뒤집힌다(옆으로 눕지 않음)
- 반지 구멍으로 뛰어드는 폰
- 반지의 신호 보석

## 4. ② 두 길 — 모자 상자 발판

첫째와 둘째 상자 사이의 낭떠러지를 둥근 모자 상자 넷이 잇는다. 뚜껑 지름 1.6 · 사이 1.5 m — 달리기 점프로 하나씩.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_lanes/46_hat_boxes_west.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_lanes/47_hat_boxes_east_from_the_side.png`

### 바로 붙여 넣는 프롬프트 (`04_hat_boxes.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - BOTH LANES: THE HAT-BOX STEPPING STONES. A side three-quarter view across both lanes. Between the first and second chest of each lane, a drop about fourteen pawns long is crossed by four giant round hat boxes in a row on slender pillars rising from the floor far below, their lids level with the chest floors. Each lid is about one and a half pawns across, with a gap of one and a half pawns to the next - too far to step, just right for a running jump. The boxes are striped and quilted in cream, navy and blush pink, wrapped in satin ribbon with a big bow on the lane's outer side; only the lids are for standing. FROZEN MOMENT: in the near lane a line of pawns hops lid to lid - one in mid-air, one landing and windmilling its arms at a lid's edge, one grey pawn who jumped short falling toward the floor far below; in the far lane, across the wide drop, pawns cross their own hat boxes toward a chest where a long jeweled staff turns, while the near lane's next chest holds a spinning earring tree.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 모자 상자 넷이 한 줄, 사이가 벌어져 있다(걸어서 못 건넘)
- 리본과 나비 매듭은 길 바깥쪽
- 뚜껑에서 뚜껑으로 뛰는 폰 · 모자란 점프로 떨어지는 폰
- 건너편 길에도 같은 발판

## 5. ② 왼쪽 2 — 지팡이 상자

가운데가 바닥 없는 구덩이. 왕비의 지팡이가 그 위에서 천천히 돌며 긴 두 벽의 안쪽을 쓴다 — 벽 안쪽에 매달려 옆으로 타야만 지난다. 벽 양 끝은 안전.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_lanes/48_staff_chest_from_above.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_lanes/49_staff_chest_from_the_tray.png`

### 바로 붙여 넣는 프롬프트 (`05_left_staff_chest.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - LEFT LANE, CHEST 2: THE STAFF CHEST. A high three-quarter view from above the chest's near end. A long chest, nine pawns long, whose middle has no floor: a dark, bottomless pit about four and a half pawns long. At the near end a low velvet tray, one pawn below the chest floor; at the far end a ledge. Over the pit a queen's jeweled staff lies flat on a gold post in the pit's centre and turns slowly like a great turnstile, one turn in about eighteen seconds; its two heads - a gold orb topped by a cross, and a pointed crowned jewel - sweep along the inside faces of the chest's two long walls. Those walls are panelled velvet inside, and the only way across is to cling to a wall's inner face and shuffle sideways along it above the pit; the wall tops are sharp gilded ridges no one can stand on. At the wall ends, over the tray and the ledge, the heads never reach: there one can hang and wait. A pawn swept by a head loses its grip and drops into the pit. FROZEN MOMENT: two pawns hang on the left wall shuffling the same way the staff turns; on the right wall a grey pawn is struck by the crowned head and falls away into the dark; a white pawn waits clinging at a wall's end over the tray; one climbs out onto the far ledge, where a giant gold scepter starts.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 가운데 구덩이(바닥 없음) 위에서 지팡이가 수평으로 돈다
- 폰들이 긴 벽 안쪽에 매달려 옆으로 간다(벽 위에 서지 않음)
- 지팡이 머리 둘(십자가 구슬 · 관 쓴 보석)
- 벽 끝에서 기다리는 폰

## 6. ② 두 길 — 굴러가는 왕홀 다리

상자에서 다음 상자로 걸친 왕홀이 통나무처럼 앞뒤로 구른다. 방향을 바꾸기 전에 양 끝 보석이 깜빡인다. 왼쪽은 왕관 상자로, 오른쪽은 큰 상자 현관으로.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_lanes/50_east_scepter.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/09_scepter.png`

### 바로 붙여 넣는 프롬프트 (`06_scepter_bridge.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - BOTH LANES: THE ROLLING SCEPTER BRIDGE. A side three-quarter view of one scepter spanning the drop. A giant gold royal scepter, its round shaft about one and a half pawns thick, lies across a drop about nine pawns wide, from the far end of one chest into the next, where its jeweled orb, two pawns across, rests in a gold cradle; a geared gold cradle holds its near end. The scepter rolls on its own long axis like a log, back and forth, now slow, now fast, carrying anyone on top sideways; just before it reverses, the gems at both ends flash. Pawns run along the top leaning against the roll. FROZEN MOMENT: three pawns run along the shaft, leaning; the end gems flash; a grey pawn's feet are carried off the side and it slips with flailing arms toward the floor far below; a white pawn waits at the near end watching the gems. In this lane the scepter leads into a chest with a hanging crown; in the other lane, across the wide drop, an identical scepter leads to a porch before a huge iron-banded trunk.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 왕홀이 낭떠러지 위에 걸쳐 있고 양 끝이 받침에 놓였다(떠 있지 않음)
- 폰들이 굴림을 거슬러 기운 채 달린다
- 양 끝 보석이 깜빡인다
- 옆으로 미끄러져 떨어지는 폰

## 7. ② 왼쪽 3 — 왕관 상자

상자 폭을 다 채운 왕관이 사슬로 들렸다(3초) 쿵 떨어진다(2.5초). 들렸을 때 밑으로 지나고, 늦으면 안에 갇힌다. 돌아갈 길 없음.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/10_crown_up.png`

### 바로 붙여 넣는 프롬프트 (`07_left_crown_chest.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - LEFT LANE, CHEST 3: THE CROWN CHEST. A high three-quarter view from where the runners step off the scepter's orb into the chest. In the middle of the chest hangs a colossal royal crown almost six pawns across - as wide as the inside of the chest, so the way goes under it, never around it - and over one and a half pawns tall. It hangs from heavy gold chains running up to a gilded pulley on an iron crane arm fixed to the chest's raised lid. On a beat the chains haul it up about two pawns, it hangs three seconds, then it drops with a thud and sits. Its band and arches studded with rubies and pearls work like the bars of a cage: whoever is under it when it lands is shoved aside or trapped inside until the next lift. A gem lamp shows green while it hangs, blinks just before it drops, red while it sits. FROZEN MOMENT: the crown has just dropped in a puff of velvet dust; two pawns are trapped inside, faces pressed between the arches; a white pawn who made it dives out from under the far rim; two pawns wait at the near edge watching the chains tighten. Past the far end, a stone landing where both lanes meet.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 왕관이 상자 폭을 다 채운다(옆으로 돌아갈 길 없음)
- 사슬 · 도르래 · 뚜껑에 붙은 쇠 팔이 보인다
- 왕관 안에 갇힌 폰
- 신호 보석

## 8. ② 오른쪽 1 — 티아라 상자

티아라 넷이 허들처럼 서서 저마다 다른 박자로 좌우로 미끄러진다. 낮은 양 끝은 뛰어넘고, 열린 옆 틈으로 지나간다. 길이 좁아 서로 부대낀다.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/11_tiara_chest.png`

### 바로 붙여 넣는 프롬프트 (`08_right_tiara_chest.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - RIGHT LANE, CHEST 1: THE TIARA CHEST. A high three-quarter view from the chest's near end, looking along it. The chest is about fourteen pawns long and six wide inside, its walls about one pawn high, its lid thrown back toward the hall wall. Across it stand four giant diamond tiaras like hurdles, each four pawns wide - most of the chest's width. Each tiara's band is low at its two ends, half a pawn high and easy to jump, rising to shoulders over a pawn tall and a jeweled peak more than two pawns tall in the middle, impossible to jump. Each tiara's base rides a gold sled in a straight groove across the floor and slides from side to side, each at its own beat, so the gap between its end and the chest wall opens and closes on one side, then the other. The lane is narrow: pawns get in each other's way. FROZEN MOMENT: pawns bunch at the low end of the nearest tiara and leap it; a grey pawn mistimed and bounces off the tall peak; a sliding end shoves a white pawn back; one pawn squeezes through a gap beside the second tiara; further on, pawns wait for the third tiara's low end to slide in front of them. Beyond the far end, round hat boxes stand in a line over the drop.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 티아라 양 끝은 낮고(뛰어넘음) 가운데는 높다
- 바닥의 홈과 금 썰매(좌우로 미끄러지는 길)
- 넘는 폰 · 부딪힌 폰 · 옆 틈으로 빠지는 폰
- 좁은 길에서 서로 부대낌

## 9. ② 오른쪽 2 — 귀걸이 상자

귀걸이 나무가 느리게(방울이 기둥 가까이) 돌다 빠르게(테까지 휩씀) 돈다. 이 상자만 테가 낮아 맞으면 밖으로 떨어진다. 기둥 바로 옆은 안 닿는다.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/21_earrings_swung_out.png`

### 바로 붙여 넣는 프롬프트 (`09_right_earring_chest.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - RIGHT LANE, CHEST 2: THE EARRING CHEST. A high three-quarter view from the chest's entrance. A wide, nearly square chest - the only one whose walls are low, barely ankle-high. In its centre stands a golden jewelry stand like a small tree: a thick trunk on a round geared base, four arms at the top, and from each arm a gold chain hanging a giant pearl or ruby drop earring whose ball swings at pawn height. The tree spins slow, then fast, in turns: slow, the drops hang close to the trunk and pass gently, leaving a walkway on either side; fast, they swing far out and sweep the chest right to its low rim, flinging anyone they hit over the rim into the drop. Right beside the trunk the drops never reach. A gem lamp on the trunk shows green while slow, blinks before the speed-up, red while fast. FROZEN MOMENT: the tree is at full speed, drops flung wide, light motion blur on the drops only; a grey pawn struck by a ruby drop flies over the low rim; a crowd waits at the entrance for the slow-down; a daring white pawn hugs the trunk; another sprints along behind a passing drop. On the far side a rolling gold scepter leads on toward a huge iron-banded trunk.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 가운데 귀걸이 나무(굵은 기둥 · 톱니 받침 · 팔 넷)
- 테가 발목 높이로 낮다
- 빨리 돌 때 방울이 테까지 휩쓸고 맞은 폰이 밖으로
- 입구에서 느려지기를 기다리는 무리

## 10. ② 오른쪽 3 — 큰 상자

방만 한 상자. 칸막이 셋의 좁은 틈(폰 둘 폭)이 지그재그. 7초 열려 있다 쾅 닫혀 3초 흔들리고, 다시 열리면 안의 사람이 상자 안 다른 자리에 있다.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/15_trunk_open_from_above.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13/22_trunk_shut.png`

### 바로 붙여 넣는 프롬프트 (`10_right_great_trunk.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - RIGHT LANE, CHEST 3: THE GREAT TRUNK. A high three-quarter view from above the porch in front of it. A trunk as big as a room, about twelve pawns long, its walls over two pawns high, banded with iron and studded, with a gently arched lid hinged along its back edge. Inside, three cross walls divide it into four rooms; each wall has one narrow gap just wide enough for two pawns, alternating left, right, left, so the way through zigzags. The lid stays open about seven seconds while warning lamps start to blink, then it SLAMS shut, stays shut three seconds while the whole trunk shakes and rattles, then swings open again - and every pawn that was inside is now somewhere else inside it, shuffled into another room. A jam at a gap means getting shut in. FROZEN MOMENT: the lid is swinging down, its shadow over the rooms, warning lamps blinking red; pawns jam in the second gap, pushing and shoving; a white pawn sprints through the last gap toward the exit; a grey pawn at the entrance is shoved back out by the closing lid; small sparkles of light mark where pawns will reappear. Beyond the exit, the stone landing where both lanes meet.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 상자 안의 칸막이 셋과 좁은 틈(지그재그)
- 뒤 경첩에서 내려오는 뚜껑과 깜빡이는 경고 보석
- 틈에서 몰려 막힌 폰들
- 다시 나타날 자리의 반짝임

## 11. ③ 재단 가위 두 자루 (R1102)

승강장 → 첫 가위(손잡이가 승강장 쪽) → 날 끝에서 날 끝으로 → 둘째 가위(거꾸로) → 재단대. 엇박자로 벌어지고(팔마다 60°까지) 오므라든다. 입구는 가운데만 열림.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_shears/40_shears_first_wide_open_from_above.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_shears/41_shears_first_wide_open_from_the_landing.png`

### 바로 붙여 넣는 프롬프트 (`11_shears.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - SECTION 3: THE TAILOR'S SHEARS. A high three-quarter view from above the stone landing where both chest lanes end. Ahead, two pairs of giant steel-and-brass tailor's shears lie flat in a line over a deep drop, each pair about sixteen pawns long, turning on a fixed round brass screw-boss six pawns across that stands on a tall pillar. The first pair points its finger loops at the landing and its blades away; the second pair is reversed, its blade tips meeting the first pair's tips and its loops reaching for a polished walnut cutting table beyond. Each pair opens and closes like real shears, each arm up to sixty degrees, the two pairs slightly off the beat; blades and handles never overlap. The landing and the table are open only in a central mouth, railed beyond: shut, a pair's loops lie right at the mouth; wide open, they swing far out of reach. The way: onto a loop, up the handle to the boss, down a blade, a hop to the other pair's blade as the tips meet, to its boss, down its handle, and a jump to the table while the loops are near. A gem lamp at each mouth shows green, blinking or red. Far below: a tape measure, spools, a pincushion, buttons. FROZEN MOMENT: the first pair half open, two pawns ride its loops; one waits on the boss; a white pawn hops blade tip to blade tip; a grey pawn falls from a blade; on the second pair's loop a pawn leaps for the table.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 첫 가위는 손잡이가 승강장 쪽, 둘째 가위는 거꾸로 — 날 끝끼리 만난다
- 벌어져도 날과 손잡이가 겹치지 않는다
- 나사 판(둥근 판)은 기둥 위, 승강장 · 재단대는 가운데만 열려 있고 옆은 난간
- 가위 아래 바닥에 재단사의 물건

## 12. ④ 예복 걸이 1 — 대관식 망토와 향수병을 든 메이드

기울어진 둥근 걸이가 돌며 망토 여덟 벌을 실어 올린다. 바깥 면에 매달려 반 바퀴 — 양옆의 거대한 메이드 폰이 향수를 뿜으면 손을 놓친다. 망토 뒷면으로 돌아가면 안 맞는다.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-14_maids/30_maids_from_the_table.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-14_maids/play_49_maid_and_robes_from_the_side.png`

### 바로 붙여 넣는 프롬프트 (`12_robe_rail_1.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - SECTION 4: ROBE RAIL 1 AND THE PERFUME MAIDS. A three-quarter view from the cutting table, where the hall widens into a broader robe chamber. A huge circular clothes rail, twelve pawns across, turns slowly on a tall central column; it is tilted, so a robe rises as it swings round. Eight royal coronation capes hang from giant wooden hangers, each a thick block of velvet about three pawns tall, one and a half wide and one deep, trimmed with ermine and a gold clasp. Pawns jump from a low tongue of the table, grab a cape's outer face and cling while it carries them half a turn up to a platform almost five pawns higher, then let go. On each side of the rail stands a GIANT MAID PAWN sixteen pawns tall - the same pawn shape, in a dark dress, white apron, frilled cap and bow - holding up a cut-crystal perfume atomizer with a tasseled squeeze bulb; on a beat she squeezes and a shimmering cloud of scent puffs across the capes passing her; a pawn on a cape's outer face in the cloud loses its grip and falls. Shuffling round the cape's edge to its back face hides from the puff. A gem lamp on each bottle lights just before a puff. FROZEN MOMENT: a white pawn leaps from the tongue to catch a cape; two pawns ride capes upward; a puff bursts from a maid's bottle and knocks a grey pawn off; one pawn hides behind its cape; one steps off at the top onto a giant ironing board.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 걸이가 기울어 예복이 돌며 올라간다
- 두꺼운 망토의 바깥 면에 매달린 폰 · 뒷면에 숨은 폰
- 양옆 메이드 폰(머리띠 · 앞치마)이 향수병을 들고 뿜는다
- 향수에 맞아 떨어지는 폰

## 13. ⑤ 다림판 — 드레스와 다리미 셋

다림판 위에 드레스가 펼쳐져 있고 주름(무릎 높이)이 줄지어 섰다. 다리미 셋(좌우 · 타원 · 좌우)에 밀리면 열린 옆으로 떨어진다. 다리미 바로 뒤는 주름이 펴져 평평하다.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-14_gown/34_board_from_its_south_end.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-14_gown/43_gown_from_over_the_nose.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-14_maids/play_62_irons_at_work.png`

### 바로 붙여 넣는 프롬프트 (`13_ironing_board.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - SECTION 5: THE IRONING BOARD. A high three-quarter view from the board's near end. A giant ironing board on folding legs, about twenty-seven pawns long and eighteen wide, narrowing to a pointed nose at the far end, both long sides open over a drop. A royal gown is laid out over it: the bodice on the nose with buttons and a lace neckline, puffed sleeves spread to either side; the skirt covers the whole board and hangs down the open sides in folds, embroidered with a crown and edged with lace flounces. Six rows of fabric wrinkles stand up across the skirt like knee-high soft ridges to trip on or hop; behind an iron the wrinkles lie flat for a moment, then spring back up. Three giant flat irons, each about four pawns long, glide over it: the nearest slides side to side, the middle one circles an oval, the farthest slides side to side faster. Each iron has a gem lamp; whatever it hits is shoved toward an open side. FROZEN MOMENT: a pawn runs right behind the near iron on the flattened path; a grey pawn shoved by the middle iron slides off the board's edge; two pawns hop the wrinkles; a white pawn waits for the far iron to pass. Beyond the nose, the second robe rail and its maids.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 다리 달린 다림판, 북쪽 끝이 코처럼 좁다 · 긴 두 옆은 열림
- 몸판은 코 위, 치마는 판 전체와 옆으로 늘어짐
- 주름 줄과 다리미 뒤의 펴진 길
- 다리미 셋의 움직임이 다르다

## 14. ⑥ 예복 걸이 2와 성문 — 끝

둘째 걸이는 반대로, 더 빨리 돈다(무도회 드레스 여섯 · 빈 옷걸이 둘). 메이드는 발판 위에서 더 자주 뿜는다. 마지막 발판 너머 왕관을 얹은 성문.

구도 참고(회색 상자): `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-14_maids/36_rail_2_and_its_maids.png` · `Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13_hall/08_gate.png`

### 바로 붙여 넣는 프롬프트 (`14_robe_rail_2_and_gate.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.

SCENE - SECTION 6 AND THE FINISH: ROBE RAIL 2 AND THE GATE. A low three-quarter view from the nose of the ironing board, looking up. A second tilted circular clothes rail, higher than the first, turns the other way and faster; it holds six royal ball gowns - puffed sleeves, ribbons, wide skirts in blush-pink and cream silk - and two empty hangers. Pawns grab a gown's outer face and ride it up to the last platform, high under the ceiling. Two giant maid pawns stand on velvet footstools either side with perfume atomizers, puffing more often than at the first rail. Beyond, the last platform leads to the gate in the far wall: a tall doorway between drawn crimson curtains tied with gold tassels, an oval mirror and a carved canopy above it, crowned by a big gold crown near the ceiling; on either side the king's robe and crown on a tall mannequin before a full-length mirror; a gem lamp over the door glows green. FROZEN MOMENT: a pawn rides a gown upward, hidden behind it from a scent cloud; a white pawn steps off onto the last platform and sprints for the gate; a grey pawn misses at an empty hanger and falls back toward the ironing board; two pawns already celebrate at the gate.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```

### 확인할 것

- 둘째 걸이의 드레스와 빈 옷걸이
- 발판 위의 메이드 둘
- 성문: 걷힌 커튼 · 타원 거울 · 덮개 위의 왕관, 양옆에 왕의 예복 마네킹
- 성문이 가장 높은 곳

## 공통 블록 (고칠 때)

### STYLE

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game, in the art direction of the attached royal dressing-room reference: THE ROYAL WARDROBE, one enormous indoor royal dressing room about thirty pawns wide and thirty pawns high. Its long walls are built-in wardrobes three tiers high - navy-lacquered panelled doors with gilded mouldings, open bays of hanging capes, gowns and uniforms, shelves of hat boxes and folded linen - under a balustraded gallery; above it, curtained arched alcoves with dressed mannequins alternate with tall arched windows; a coved cream ceiling with gilded ribs, round oculus windows and crystal-and-gold chandeliers. Palette and materials: cream and navy marble, polished walnut and maple, gilded trim, deep crimson and royal-blue velvet, ermine, cream and blush-pink silk. The race course is a path of giant royal objects raised high above a cream-and-navy marble checkerboard floor - a fall clearly ends the attempt; far below lie giant tailor's things: spools of thread, pincushions, buttons, tape measures, bolts of cloth. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination; warm golden chandelier light against cool blue window daylight; gentle light shafts; sparkle on jewels. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.
```

### PLAYERS

```
PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different, so the picture explains how the obstacle is played. Sizes below are counted in pawns; next to the pawns every royal object is gigantic.
```

### AVOID

```
AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns. No piles of gold coins. Nothing floats without a visible support: every moving part rests, hangs, rolls or turns on a visible post, pin, chain, rail or groove. Keep the play path clear and readable; no fisheye distortion; no blur, fog or darkness hiding the play area.
```
