# 왕실 예배당 — 구간별 컨셉 아트 프롬프트 (R1186, 2026-12-21, 제안 단계)

[제안서](../../../Docs/PawnRush/PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md)의 구조 A와 여섯 비트를 구간마다 한 장의 컨셉 아트로 만들기 위한 프롬프트다. 아직 회색 상자가 없어(사용자 선택 대기) 장치의 모양 · 크기 · 박자는 제안서의 '그린 길' 그대로 적었다(크기는 폰 키 1 m를 단위로). 구조 · 장치를 바꾸시면 이 프롬프트도 바꾼다.

## 쓰는 법

- 그림마다 **폰** 참고 이미지를 붙인다: 사용자 PC의 `ArtSource/PawnRush/RoyalWardrobe/Concept_2026-12-11_ChestLanes/ref2_pawns_in_game.png`(저장소에는 없음).
- **화풍** 참고는 아직 없다 — 0번(전체)을 먼저 만들어 마음에 드는 한 장을 고르고, 1 ~ 6번에 화풍 참고로 붙인다. 옷방 화풍 그림은 샹들리에 · 금빛 커튼이 끌려 들어오니 붙이지 않는다.
- 구도까지 맞추려면 컨셉 그림(`Docs/PawnRush/Mockups/R1186_RoyalChapel_Concept.svg`)의 해당 칸을 잘라 셋째 참고로 붙인다 — 이미지에서 구도를 따르는 생성기에서. 선만 있는 그림이라 색 · 재질은 글이 우선이다.
- 아래 '바로 붙여 넣는 프롬프트'를 그대로 붙인다. 각 프롬프트 = STYLE + PLAYERS + SCENE + AVOID. 공통 셋은 모든 장이 같은 글자라 여러 장이 한 곳처럼 보인다. 고칠 때는 맨 아래 '공통 블록'을 고치고 모든 장에 같게 넣는다.
- 16:9 가로. 결과가 '확인할 것'을 어기면 어긴 줄을 프롬프트 맨 앞에 적어 다시 만든다.
- 한 장이 약 4,200 ~ 4,700자다. 글자 수 제한이 있는 생성기라면 STYLE의 향로 문장('A huge brass censer …')과 PLAYERS의 마지막 문장(크기)을 먼저 뺀다.
- 색 · 빛은 윗궁 아트 기준([PAWN_RUSH_ART_PHASES](../../../Docs/PawnRush/PAWN_RUSH_ART_PHASES.md) '3단계 · 윗궁')을 따랐다: 천창 빛기둥 · 짙은 남색 그림자 · **샹들리에 없음** · 크림 대리석 바닥에 보라 러너 · 장식은 무광 황동 · 밝은 금은 잡거나 밟는 곳(음전의 금빛 디딤 등)에만. 제안서의 '국왕의 길의 붉은 카펫'은 이 기준대로 **보라 러너**로 그렸다.
- **종교 표현:** 실제 종교의 인물 · 성화 · 십자가는 넣지 않고 체스 왕국의 것(왕관 · 햇살 · 별 · 킹 조각상)으로 바꿨다 — 모든 캐릭터가 폰이라는 규칙(사람 없음)과 맞추고, 여러 나라에 나가는 게임이라 실제 종교 상징을 장애물에 쓰지 않으려고. 다르게 하시려면 STYLE의 'honours the chess kingdom's crown' 문장과 AVOID의 두 줄을 고친다.
- 길 늘리기(제안서 '골라 주실 것' 3)를 고르시면 0번의 'six blocks of walnut pews' → seven, 0 · 5번의 'five tall steps' → six로 바꾼다.
- 그림 안에 다른 게임의 이름 · 캐릭터 · 모습을 넣지 않는다(프롬프트에도 없다).

| # | 구간 | 파일 이름 |
|---|---|---|
| 0 | 전체 — 남쪽 문에서 국왕석까지 한눈에 | `00_overview.png` |
| 1 | ① 회중석 넘기 — 헌금 장대 수레 | `01_pews.png` |
| 2 | ② 제단 기계 — 내려가는 제단화와 처마로 오르는 빠른 길 | `02_altar_machine.png` |
| 3 | ③ 계단방과 귀족 회랑 — 난간 없는 칸 | `03_gallery.png` |
| 4 | ④ 풀무 다락 — 함께 쓰는 풀무와 바람 빼기 레버 | `04_bellows_loft.png` |
| 5 | ⑤ 연주대 — 장난 음전 (따라붙는 구간) | `05_organ_console.png` |
| 6 | ⑥ 국왕석과 국왕의 통로 — 끝 | `06_royal_box.png` |

## 0. 전체 — 남쪽 문에서 국왕석까지 한눈에

예배당 전체를 남쪽 벽을 걷어 낸 인형의 집처럼. 길의 차례와 높이(바닥의 회중석 → 동쪽 제단 → 북쪽 귀족 회랑 9 m → 서쪽 대오르간의 풀무 다락 · 연주대 → 국왕석 18 m)가 한 장에 보이게.

구도 참고: 컨셉 그림의 배치도와 단면(위 두 칸) — `Docs/PawnRush/Mockups/R1186_RoyalChapel_Concept.svg`

### 바로 붙여 넣는 프롬프트 (`00_overview.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game: THE ROYAL CHAPEL of a chess kingdom's palace, a tall two-storey palace chapel on the morning of the king's feast-day mass. The chapel is about a hundred and fifteen pawns long, thirty-four pawns wide and twenty-five pawns high, and is built to the pawns' own scale - only the great organ is gigantic. On the ground floor, rows of walnut pews all face the west end; at the east end a raised altar platform stands before a tall gilded altarpiece; along the north side runs an upper gallery for the nobles, nine pawns above the floor, behind a row of smooth marble piers with balustrades between them; the whole west wall is a gigantic pipe organ rising from the gallery to the vault, with the king's royal box set into its centre. The chapel honours the chess kingdom's crown: its art shows gilded crowns, sunbursts, stars and carved chess-king statues. Palette and materials, upper-palace style: cream marble walls and piers, lower grey-beige marble bases, a cream marble floor with a deep purple velvet runner down the king's aisle, royal navy-blue doors and organ-case panels, deep purple velvet drapes, cream cloth, ermine trim on the royal box, polished walnut pews and woodwork, decorative trim in matte brass; bright gold only on the things players grab or step on. Light: tall clerestory windows and a long skylight send shafts of warm daylight down through a light haze high under the vault; deep navy shadows; candles on the altar; no chandeliers. A huge brass censer swings slowly on a long chain high above the nave as decoration, far above the players. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different - shoving, grabbing, climbing, tumbling - so the picture explains how the obstacle is played and how the players fight over it. Sizes below are counted in pawns: a pew back reaches a pawn's head, the gallery is nine pawns up, the royal box eighteen.

SCENE - OVERVIEW OF THE WHOLE COURSE: a high cutaway view from the south, as if the chapel's south wall had been lifted away like a dollhouse wall, looking north into the whole chapel. On the left (west) the gigantic organ fills the wall from the gallery to the vault, silver pipes in navy-and-brass towers, the royal box glowing at its centre under a purple canopy crowned with gold; on the right (east) the raised altar platform and the tall gilded altarpiece. On the floor, six blocks of walnut pews facing west, split by wide cross-aisles; through the middle runs the king's aisle, a purple-carpeted lane walled with low purple-velvet panels, where two clockwork collection carts roll on brass rails. Behind the altarpiece a square stair room climbs to the upper floor. Along the far (north) wall the nobles' gallery, nine pawns up, runs back west behind marble piers, with three gaps in its balustrade. At its west end, the bellows loft: three huge wedge-shaped leather bellows that swell into ramps toward the organ console, which climbs in five tall steps to the royal box. Behind the organ, the king's corridor leads north to the exit. The way reads as one loop: east along the floor, up behind the altar, west along the gallery, up the organ to the king's seat. Tiny pawns race at every stage - swarming over the pews, crowding before the altarpiece, running along the gallery, stomping the bellows, hanging from knobs on the console.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns; no human figures in paintings, windows or statues - the artworks show crowns, sunbursts, stars, clouds and chess-king statues. No crosses or other real-world religious symbols. No chandeliers. Nothing floats without a visible support: every moving part rests, hangs, rolls, slides or turns on a visible post, pin, chain, rail, hinge or groove. Keep the play path clear and readable; no fisheye distortion; no blur, heavy fog or darkness hiding the play area.
```

### 확인할 것

- 남쪽 문 → 회중석 → 제단 → 회랑 → 오르간 → 국왕석의 차례가 한 장에 보인다
- 회랑(9)과 국왕석(18)이 바닥보다 확실히 높고, 국왕석이 가장 높다
- 가운데 국왕의 길(보라 러너와 낮은 벨벳 벽) 위의 수레 둘
- 샹들리에가 없고 빛은 창과 천창에서 온다

## 1. ① 회중석 넘기 — 헌금 장대 수레

회중석 서른 줄(다섯 줄씩 여섯 블록)이 서쪽을 향해 있어, 동쪽으로 달리는 폰에게는 앉는 판(0.45)이 먼저, 등받이(0.95)가 다음이다. 가운데 국왕의 길의 수레가 줄마다 장대를 밀어 넣는다(머리 높이) — 무릎 자리에 낮게 있으면 머리 위로 지나가고, 판 위에 있으면 쓸린다.

구도 참고: 컨셉 그림 장면 칸 ① — `Docs/PawnRush/Mockups/R1186_RoyalChapel_Concept.svg`

### 바로 붙여 넣는 프롬프트 (`01_pews.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game: THE ROYAL CHAPEL of a chess kingdom's palace, a tall two-storey palace chapel on the morning of the king's feast-day mass. The chapel is about a hundred and fifteen pawns long, thirty-four pawns wide and twenty-five pawns high, and is built to the pawns' own scale - only the great organ is gigantic. On the ground floor, rows of walnut pews all face the west end; at the east end a raised altar platform stands before a tall gilded altarpiece; along the north side runs an upper gallery for the nobles, nine pawns above the floor, behind a row of smooth marble piers with balustrades between them; the whole west wall is a gigantic pipe organ rising from the gallery to the vault, with the king's royal box set into its centre. The chapel honours the chess kingdom's crown: its art shows gilded crowns, sunbursts, stars and carved chess-king statues. Palette and materials, upper-palace style: cream marble walls and piers, lower grey-beige marble bases, a cream marble floor with a deep purple velvet runner down the king's aisle, royal navy-blue doors and organ-case panels, deep purple velvet drapes, cream cloth, ermine trim on the royal box, polished walnut pews and woodwork, decorative trim in matte brass; bright gold only on the things players grab or step on. Light: tall clerestory windows and a long skylight send shafts of warm daylight down through a light haze high under the vault; deep navy shadows; candles on the altar; no chandeliers. A huge brass censer swings slowly on a long chain high above the nave as decoration, far above the players. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different - shoving, grabbing, climbing, tumbling - so the picture explains how the obstacle is played and how the players fight over it. Sizes below are counted in pawns: a pew back reaches a pawn's head, the gallery is nine pawns up, the royal box eighteen.

SCENE - SECTION 1: OVER THE PEWS. A low three-quarter view from a cross-aisle near the west end of the pews, looking east toward the altar. Rows of walnut pews all face the camera's side (west): each has a seat half a pawn high and a backrest just under one pawn high, the rows about one pawn apart, five rows to a block, a wide cross-aisle between blocks. Running east, a pawn first hops up onto a seat, then over the backrest behind it, and drops into the narrow leg-room of the next row - or leaps from seat to seat. Along the pews' north end runs the king's aisle, a lane walled with low purple-velvet panels over a purple runner; in it a polished walnut clockwork cart with brass wheels rolls on a brass rail, and from its side a long telescoping brass pole slides out along one pew row at a pawn's head height, a deep purple velvet collection bag with a little brass bell swinging at its tip; a gem lamp on the cart glows red as the pole thrusts. Pawns crouched low in the leg-room are safe beneath it; pawns up on the seats get swept. FROZEN MOMENT: a grey pawn shoves a white pawn up onto a seat just as the pole sweeps that row, and the white pawn tumbles over the backrest with the bell jingling; two pawns duck in the leg-room as the bag passes over their heads; a white pawn leaps seat to seat in the next row; a crowd pushes through the cross-aisle. Far ahead, the raised altar platform and the tall gilded altarpiece.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns; no human figures in paintings, windows or statues - the artworks show crowns, sunbursts, stars, clouds and chess-king statues. No crosses or other real-world religious symbols. No chandeliers. Nothing floats without a visible support: every moving part rests, hangs, rolls, slides or turns on a visible post, pin, chain, rail, hinge or groove. Keep the play path clear and readable; no fisheye distortion; no blur, heavy fog or darkness hiding the play area.
```

### 확인할 것

- 회중석이 카메라 쪽(서쪽)을 보고 있다 — 동쪽으로 가면 앉는 판이 먼저
- 등받이가 폰 머리 높이, 의자 크기가 폰에 맞다(거대하지 않다)
- 수레가 보라 벨벳 벽 안의 레일 위에 있고, 장대 끝에 종 달린 헌금 주머니
- 판 위의 폰은 쓸리고 무릎 자리의 폰은 무사하다

## 2. ② 제단 기계 — 내려가는 제단화와 처마로 오르는 빠른 길

그림(4 × 8)이 단 밑 틈으로 3초 만에 내려가 문이 되고, 4초 열렸다가 3초 만에 올라온다(18초마다). 문턱(그림 머리)에 남은 폰은 올라가는 그림에 실려 9.2 m 처마로 — 처마를 걸어 회랑으로 가는 빠른 길.

구도 참고: 컨셉 그림 장면 칸 ② · ③ — `Docs/PawnRush/Mockups/R1186_RoyalChapel_Concept.svg`

### 바로 붙여 넣는 프롬프트 (`02_altar_machine.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game: THE ROYAL CHAPEL of a chess kingdom's palace, a tall two-storey palace chapel on the morning of the king's feast-day mass. The chapel is about a hundred and fifteen pawns long, thirty-four pawns wide and twenty-five pawns high, and is built to the pawns' own scale - only the great organ is gigantic. On the ground floor, rows of walnut pews all face the west end; at the east end a raised altar platform stands before a tall gilded altarpiece; along the north side runs an upper gallery for the nobles, nine pawns above the floor, behind a row of smooth marble piers with balustrades between them; the whole west wall is a gigantic pipe organ rising from the gallery to the vault, with the king's royal box set into its centre. The chapel honours the chess kingdom's crown: its art shows gilded crowns, sunbursts, stars and carved chess-king statues. Palette and materials, upper-palace style: cream marble walls and piers, lower grey-beige marble bases, a cream marble floor with a deep purple velvet runner down the king's aisle, royal navy-blue doors and organ-case panels, deep purple velvet drapes, cream cloth, ermine trim on the royal box, polished walnut pews and woodwork, decorative trim in matte brass; bright gold only on the things players grab or step on. Light: tall clerestory windows and a long skylight send shafts of warm daylight down through a light haze high under the vault; deep navy shadows; candles on the altar; no chandeliers. A huge brass censer swings slowly on a long chain high above the nave as decoration, far above the players. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different - shoving, grabbing, climbing, tumbling - so the picture explains how the obstacle is played and how the players fight over it. Sizes below are counted in pawns: a pew back reaches a pawn's head, the gallery is nine pawns up, the royal box eighteen.

SCENE - SECTION 2: THE ALTAR MACHINE. A three-quarter view from the last pews, looking up at the east end. A wide raised altar platform about one pawn high and three pawns deep spans the chapel, reached by low steps; behind it rises a towering gilded altarpiece about nine pawns high, smooth and impossible to climb, with paired marble columns, a crowned pediment and matte-brass ornament. In its centre a painting four pawns wide and eight pawns tall, in a heavy gold frame, shows a crowned chess king in a golden sky. It is a baroque stage machine: every few seconds the whole painting sinks straight down into a slot in the platform, opening a tall arched doorway in the altarpiece, through which glows a golden sunburst around a gilded chess-king statue and the foot of a stair beyond; then the painting rises again and shuts it. Brass chains and counterweights run in grooves beside the frame; gem lamps on the frame's corners glow green while the doorway is open and red while it closes. FROZEN MOMENT: the painting has just sunk, its top edge lying level with the platform as a narrow threshold; the crowd of pawns that waited on the platform surges through the open doorway; at the platform's front edge a grey pawn shoves a white pawn backwards down the steps; two pawns stand on the painting's top edge as it starts to rise again, about to be lifted to the altarpiece's cornice nine pawns up; along that cornice, a ledge one pawn wide leads north to the end of the nobles' gallery, where a pawn who rode up earlier is balancing its way across.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns; no human figures in paintings, windows or statues - the artworks show crowns, sunbursts, stars, clouds and chess-king statues. No crosses or other real-world religious symbols. No chandeliers. Nothing floats without a visible support: every moving part rests, hangs, rolls, slides or turns on a visible post, pin, chain, rail, hinge or groove. Keep the play path clear and readable; no fisheye distortion; no blur, heavy fog or darkness hiding the play area.
```

### 확인할 것

- 제단화가 단 밑으로 내려가 생긴 문과 그 안의 햇살 · 킹 조각상
- 그림 옆의 쇠사슬 · 평형추(움직임의 받침이 보인다)
- 그림 머리에 선 폰이 처마로 실려 오르고, 처마가 회랑으로 이어진다
- 장식벽(금박)은 매끈해 잡을 데가 없어 보인다

## 3. ③ 계단방과 귀족 회랑 — 난간 없는 칸

제단 뒤 계단방(네모 계단)으로 9 m에 올라 북쪽 귀족 회랑(폭 8)을 서쪽으로. 기둥 사이 6 m마다 난간, 난간이 빠진 칸 셋(폭 4) — 떨어뜨리는 자리. 장치는 없다.

구도 참고: 컨셉 그림 장면 칸 ④ — `Docs/PawnRush/Mockups/R1186_RoyalChapel_Concept.svg`

### 바로 붙여 넣는 프롬프트 (`03_gallery.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game: THE ROYAL CHAPEL of a chess kingdom's palace, a tall two-storey palace chapel on the morning of the king's feast-day mass. The chapel is about a hundred and fifteen pawns long, thirty-four pawns wide and twenty-five pawns high, and is built to the pawns' own scale - only the great organ is gigantic. On the ground floor, rows of walnut pews all face the west end; at the east end a raised altar platform stands before a tall gilded altarpiece; along the north side runs an upper gallery for the nobles, nine pawns above the floor, behind a row of smooth marble piers with balustrades between them; the whole west wall is a gigantic pipe organ rising from the gallery to the vault, with the king's royal box set into its centre. The chapel honours the chess kingdom's crown: its art shows gilded crowns, sunbursts, stars and carved chess-king statues. Palette and materials, upper-palace style: cream marble walls and piers, lower grey-beige marble bases, a cream marble floor with a deep purple velvet runner down the king's aisle, royal navy-blue doors and organ-case panels, deep purple velvet drapes, cream cloth, ermine trim on the royal box, polished walnut pews and woodwork, decorative trim in matte brass; bright gold only on the things players grab or step on. Light: tall clerestory windows and a long skylight send shafts of warm daylight down through a light haze high under the vault; deep navy shadows; candles on the altar; no chandeliers. A huge brass censer swings slowly on a long chain high above the nave as decoration, far above the players. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different - shoving, grabbing, climbing, tumbling - so the picture explains how the obstacle is played and how the players fight over it. Sizes below are counted in pawns: a pew back reaches a pawn's head, the gallery is nine pawns up, the royal box eighteen.

SCENE - SECTION 3: THE STAIR ROOM AND THE NOBLES' GALLERY. A view from the east end of the nobles' gallery, nine pawns above the chapel floor, looking west along it. Behind the camera, a square stair room behind the altarpiece: a stone stair winding up around a square well with a brass balustrade, from which pawns spill onto the gallery. The gallery is eight pawns wide and runs the length of the chapel's north side; on its open side a row of smooth cream-marble piers every six pawns, with brass balustrades between them, through which you look down on the pews and the purple aisle far below; in three bays the balustrade is missing - an open gap four pawns wide over the drop. On the back wall, purple velvet drapes between tall windows and gilded crown reliefs; skylight shafts fall across the gallery floor. At the far west end, the giant organ and its bellows loft. FROZEN MOMENT: at an open bay a grey pawn shoves a white pawn over the edge, and the white pawn falls toward the pews nine pawns below; at the next gap two pawns wrestle on the brink, one grabbing the other to hold it back; a pack sprints along the gallery; a pawn climbs out of the stair well.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns; no human figures in paintings, windows or statues - the artworks show crowns, sunbursts, stars, clouds and chess-king statues. No crosses or other real-world religious symbols. No chandeliers. Nothing floats without a visible support: every moving part rests, hangs, rolls, slides or turns on a visible post, pin, chain, rail, hinge or groove. Keep the play path clear and readable; no fisheye distortion; no blur, heavy fog or darkness hiding the play area.
```

### 확인할 것

- 회랑이 바닥보다 9폰 높고, 기둥 사이로 아래 회중석이 보인다
- 난간이 빠진 칸(폭 4)과 그 가장자리의 밀치기
- 회랑 끝(서쪽)에 오르간과 풀무 다락이 보인다

## 4. ④ 풀무 다락 — 함께 쓰는 풀무와 바람 빼기 레버

쐐기 풀무 셋. 발판을 네 번 밟으면 부풀어 다리(첫째) · 오르막(둘째 1.8 m · 셋째 2.4 m)이 되고, 잠시 버틴 뒤 꺼진다. 남이 부풀린 풀무에 먼저 타는 무임승차, 큰 풀무 발치의 바람 빼기 레버에 다이빙해 위의 무리를 미끄러뜨리기.

구도 참고: 컨셉 그림 장면 칸 ⑤ · ⑥ — `Docs/PawnRush/Mockups/R1186_RoyalChapel_Concept.svg`

### 바로 붙여 넣는 프롬프트 (`04_bellows_loft.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game: THE ROYAL CHAPEL of a chess kingdom's palace, a tall two-storey palace chapel on the morning of the king's feast-day mass. The chapel is about a hundred and fifteen pawns long, thirty-four pawns wide and twenty-five pawns high, and is built to the pawns' own scale - only the great organ is gigantic. On the ground floor, rows of walnut pews all face the west end; at the east end a raised altar platform stands before a tall gilded altarpiece; along the north side runs an upper gallery for the nobles, nine pawns above the floor, behind a row of smooth marble piers with balustrades between them; the whole west wall is a gigantic pipe organ rising from the gallery to the vault, with the king's royal box set into its centre. The chapel honours the chess kingdom's crown: its art shows gilded crowns, sunbursts, stars and carved chess-king statues. Palette and materials, upper-palace style: cream marble walls and piers, lower grey-beige marble bases, a cream marble floor with a deep purple velvet runner down the king's aisle, royal navy-blue doors and organ-case panels, deep purple velvet drapes, cream cloth, ermine trim on the royal box, polished walnut pews and woodwork, decorative trim in matte brass; bright gold only on the things players grab or step on. Light: tall clerestory windows and a long skylight send shafts of warm daylight down through a light haze high under the vault; deep navy shadows; candles on the altar; no chandeliers. A huge brass censer swings slowly on a long chain high above the nave as decoration, far above the players. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different - shoving, grabbing, climbing, tumbling - so the picture explains how the obstacle is played and how the players fight over it. Sizes below are counted in pawns: a pew back reaches a pawn's head, the gallery is nine pawns up, the royal box eighteen.

SCENE - SECTION 4: THE BELLOWS LOFT. A three-quarter view across the bellows loft at the west end of the nobles' gallery, under the organ. Three huge wedge-shaped organ bellows lie in a row along the path, each a hinged walnut board over pleated dark leather sides, hinged at the far end so the near end lifts, each with a wooden treadle beside it. Pawns stomp the treadle like old bellows-pumpers: with every stomp the top board swells higher, the organ pipes above breathe and a brass wind gauge climbs; when full, the board holds for a moment as a bridge or a ramp, then slowly sinks and the organ's sound dies. The FIRST bellows' top rises level across a pit two pawns deep and becomes a bridge; a ladder leads back up out of the pit. The SECOND tilts up into a gentle ramp to a ledge about two pawns higher. The THIRD and biggest tilts into a longer ramp up to the floor of the organ console, two and a half pawns higher; at its foot stands a big brass wind-dump lever with a red knob. A low brass balustrade runs along the loft's open side over the chapel. FROZEN MOMENT: a white pawn stomps the treadle of the big bellows while a grey pawn already runs up its swollen ramp, a free ride; another grey pawn dives at the dump lever - the bellows sighs flat and three pawns on its ramp slide back down in a tumble; at the pit a pawn climbs the ladder after the bridge sank; two pawns push each other off a treadle.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns; no human figures in paintings, windows or statues - the artworks show crowns, sunbursts, stars, clouds and chess-king statues. No crosses or other real-world religious symbols. No chandeliers. Nothing floats without a visible support: every moving part rests, hangs, rolls, slides or turns on a visible post, pin, chain, rail, hinge or groove. Keep the play path clear and readable; no fisheye distortion; no blur, heavy fog or darkness hiding the play area.
```

### 확인할 것

- 풀무 셋이 각각 다리 · 짧은 오르막 · 긴 오르막
- 발판을 밟는 폰과 그 오르막을 먼저 타는 다른 팀 폰
- 큰 풀무 발치의 레버와, 꺼지는 오르막에서 미끄러지는 무리
- 다락 앞쪽(신랑 쪽)은 낮은 난간

## 5. ⑤ 연주대 — 장난 음전 (따라붙는 구간)

연주대 다섯 단(단마다 1 · 깊이 2.5 · 폭 8)의 벽에 폰만 한 음전 손잡이가 둘씩. 매달리면 빠진다 — 참 음전은 금빛 디딤으로 남고, 장난 음전은 여우 꼬리가 튀어나와 매달린 폰을 발치로 쳐 낸다. 늘어진 꼬리(붉은 술)는 그 판 내내 남는다.

구도 참고: 컨셉 그림 장면 칸 ⑦ · ⑧ · ⑨ — `Docs/PawnRush/Mockups/R1186_RoyalChapel_Concept.svg`

### 바로 붙여 넣는 프롬프트 (`05_organ_console.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game: THE ROYAL CHAPEL of a chess kingdom's palace, a tall two-storey palace chapel on the morning of the king's feast-day mass. The chapel is about a hundred and fifteen pawns long, thirty-four pawns wide and twenty-five pawns high, and is built to the pawns' own scale - only the great organ is gigantic. On the ground floor, rows of walnut pews all face the west end; at the east end a raised altar platform stands before a tall gilded altarpiece; along the north side runs an upper gallery for the nobles, nine pawns above the floor, behind a row of smooth marble piers with balustrades between them; the whole west wall is a gigantic pipe organ rising from the gallery to the vault, with the king's royal box set into its centre. The chapel honours the chess kingdom's crown: its art shows gilded crowns, sunbursts, stars and carved chess-king statues. Palette and materials, upper-palace style: cream marble walls and piers, lower grey-beige marble bases, a cream marble floor with a deep purple velvet runner down the king's aisle, royal navy-blue doors and organ-case panels, deep purple velvet drapes, cream cloth, ermine trim on the royal box, polished walnut pews and woodwork, decorative trim in matte brass; bright gold only on the things players grab or step on. Light: tall clerestory windows and a long skylight send shafts of warm daylight down through a light haze high under the vault; deep navy shadows; candles on the altar; no chandeliers. A huge brass censer swings slowly on a long chain high above the nave as decoration, far above the players. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different - shoving, grabbing, climbing, tumbling - so the picture explains how the obstacle is played and how the players fight over it. Sizes below are counted in pawns: a pew back reaches a pawn's head, the gallery is nine pawns up, the royal box eighteen.

SCENE - SECTION 5: THE ORGAN CONSOLE AND THE PRANK KNOBS. A low view from the foot of the organ console, looking up. The console is gigantic: it rises in five tall steps, each one pawn high, two and a half pawns deep and eight pawns wide, toward the royal box above; the step faces are polished walnut and navy panels, too smooth to climb, with banks of giant keys and the organ's silver pipes behind. From each step's face stick out two big round drawknobs, each about as big as a pawn's body, ivory-faced on a brass stem. A pawn hangs from a knob with both hands and its weight pulls the knob out: a TRUE knob slides out and locks as a bright gilded step, flush with the step above, which any pawn can then climb; a PRANK knob makes a bushy fur tail, like a fox's brush, spring out from the jamb on a brass spring arm and swat the hanging pawn off, flinging it down to the console's foot. Once sprung, a prank knob stays out with its tail hanging limp and a red tassel, a warning to everyone after. A low brass balustrade guards the console's open side over the chapel. FROZEN MOMENT: on the second step a tail springs out and swats a grey pawn, which flies backwards over the crowd below; on the first step a gilded step already shines where a true knob was found, and a queue of pawns shoves to climb it; on the third step two pawns stand off in front of the two knobs, each waiting for the other to try; one pawn holds a rival from behind so its teammate can test a knob; a limp tail with a red tassel hangs on the fourth step.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns; no human figures in paintings, windows or statues - the artworks show crowns, sunbursts, stars, clouds and chess-king statues. No crosses or other real-world religious symbols. No chandeliers. Nothing floats without a visible support: every moving part rests, hangs, rolls, slides or turns on a visible post, pin, chain, rail, hinge or groove. Keep the play path clear and readable; no fisheye distortion; no blur, heavy fog or darkness hiding the play area.
```

### 확인할 것

- 단마다 손잡이 둘, 겉모습이 같다
- 참 음전 = 금빛 디딤(윗단과 같은 높이), 장난 음전 = 스프링 팔의 털 꼬리
- 쳐 내진 폰이 발치의 무리 쪽으로 날아간다
- 늘어진 꼬리와 붉은 술이 흔적으로 남아 있다

## 6. ⑥ 국왕석과 국왕의 통로 — 끝

대오르간 한가운데의 국왕석(18.2 m, 앞쪽이 신랑으로 열림) → 국왕의 문(폭 2.4) → 오르간 뒤 국왕의 통로(폭 4)를 북쪽으로 → 출구. 장치 없음, 마지막 몸싸움.

구도 참고: 컨셉 그림 장면 칸 ⑩ — `Docs/PawnRush/Mockups/R1186_RoyalChapel_Concept.svg`

### 바로 붙여 넣는 프롬프트 (`06_royal_box.png`)

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game: THE ROYAL CHAPEL of a chess kingdom's palace, a tall two-storey palace chapel on the morning of the king's feast-day mass. The chapel is about a hundred and fifteen pawns long, thirty-four pawns wide and twenty-five pawns high, and is built to the pawns' own scale - only the great organ is gigantic. On the ground floor, rows of walnut pews all face the west end; at the east end a raised altar platform stands before a tall gilded altarpiece; along the north side runs an upper gallery for the nobles, nine pawns above the floor, behind a row of smooth marble piers with balustrades between them; the whole west wall is a gigantic pipe organ rising from the gallery to the vault, with the king's royal box set into its centre. The chapel honours the chess kingdom's crown: its art shows gilded crowns, sunbursts, stars and carved chess-king statues. Palette and materials, upper-palace style: cream marble walls and piers, lower grey-beige marble bases, a cream marble floor with a deep purple velvet runner down the king's aisle, royal navy-blue doors and organ-case panels, deep purple velvet drapes, cream cloth, ermine trim on the royal box, polished walnut pews and woodwork, decorative trim in matte brass; bright gold only on the things players grab or step on. Light: tall clerestory windows and a long skylight send shafts of warm daylight down through a light haze high under the vault; deep navy shadows; candles on the altar; no chandeliers. A huge brass censer swings slowly on a long chain high above the nave as decoration, far above the players. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.

PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different - shoving, grabbing, climbing, tumbling - so the picture explains how the obstacle is played and how the players fight over it. Sizes below are counted in pawns: a pew back reaches a pawn's head, the gallery is nine pawns up, the royal box eighteen.

SCENE - SECTION 6 AND THE FINISH: THE ROYAL BOX AND THE KING'S CORRIDOR. A three-quarter view from the top of the organ console, looking into the royal box at the centre of the giant organ, eighteen pawns above the chapel floor. The box is a deep balcony draped in purple velvet trimmed with ermine, under a canopy crowned by a large gold crown, with silver organ pipes rising on both sides like a forest; its front is open to the nave, and far below lie the pews, the purple aisle and the altar. At the back, a narrow royal navy door with brass studs, about two and a half pawns wide, opens into the king's corridor behind the organ: a lane four pawns wide lit by skylight shafts, running to a wide antechamber and the exit doorway, where a gem lamp glows green. FROZEN MOMENT: a white pawn and a grey pawn wrestle in the narrow door; another pawn is shoved off the open front of the box and falls toward the nave; behind them a pawn climbs up the last gilded step from the console; down the corridor a pawn sprints for the exit.

AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns; no human figures in paintings, windows or statues - the artworks show crowns, sunbursts, stars, clouds and chess-king statues. No crosses or other real-world religious symbols. No chandeliers. Nothing floats without a visible support: every moving part rests, hangs, rolls, slides or turns on a visible post, pin, chain, rail, hinge or groove. Keep the play path clear and readable; no fisheye distortion; no blur, heavy fog or darkness hiding the play area.
```

### 확인할 것

- 국왕석이 가장 높고, 앞쪽이 신랑으로 열려 아래가 내려다보인다
- 좁은 국왕의 문(남색)과 그 앞의 몸싸움
- 오르간 뒤의 통로와 끝의 출구

## 공통 블록 (고칠 때)

### STYLE

```
Stylized 3D game environment concept art for a cheerful party obstacle-race game: THE ROYAL CHAPEL of a chess kingdom's palace, a tall two-storey palace chapel on the morning of the king's feast-day mass. The chapel is about a hundred and fifteen pawns long, thirty-four pawns wide and twenty-five pawns high, and is built to the pawns' own scale - only the great organ is gigantic. On the ground floor, rows of walnut pews all face the west end; at the east end a raised altar platform stands before a tall gilded altarpiece; along the north side runs an upper gallery for the nobles, nine pawns above the floor, behind a row of smooth marble piers with balustrades between them; the whole west wall is a gigantic pipe organ rising from the gallery to the vault, with the king's royal box set into its centre. The chapel honours the chess kingdom's crown: its art shows gilded crowns, sunbursts, stars and carved chess-king statues. Palette and materials, upper-palace style: cream marble walls and piers, lower grey-beige marble bases, a cream marble floor with a deep purple velvet runner down the king's aisle, royal navy-blue doors and organ-case panels, deep purple velvet drapes, cream cloth, ermine trim on the royal box, polished walnut pews and woodwork, decorative trim in matte brass; bright gold only on the things players grab or step on. Light: tall clerestory windows and a long skylight send shafts of warm daylight down through a light haze high under the vault; deep navy shadows; candles on the altar; no chandeliers. A huge brass censer swings slowly on a long chain high above the nave as decoration, far above the players. Chunky, readable game shapes with soft rounded bevels and clean silhouettes; soft global illumination. Small glowing gem lamps on the moving devices show their timing (green safe, red danger). Wide 16:9 landscape, the whole play area in sharp focus.
```

### PLAYERS

```
PLAYERS: small chibi chess-pawn characters about 1 metre tall, exactly like the attached pawn reference: a round head with two big glossy black oval eyes and pink blush cheeks, a collar ring, a bell-shaped body, stubby arms ending in glossy black ball hands, round glossy black feet. One team is cream-white, the other dark slate grey. Show five to eight pawns, each doing something different - shoving, grabbing, climbing, tumbling - so the picture explains how the obstacle is played and how the players fight over it. Sizes below are counted in pawns: a pew back reaches a pawn's head, the gallery is nine pawns up, the royal box eighteen.
```

### AVOID

```
AVOID: no text, letters, numbers, logos, watermarks, UI, arrows or labels. No realistic humans or animals - the only characters are chess pawns; no human figures in paintings, windows or statues - the artworks show crowns, sunbursts, stars, clouds and chess-king statues. No crosses or other real-world religious symbols. No chandeliers. Nothing floats without a visible support: every moving part rests, hangs, rolls, slides or turns on a visible post, pin, chain, rail, hinge or groove. Keep the play path clear and readable; no fisheye distortion; no blur, heavy fog or darkness hiding the play area.
```
