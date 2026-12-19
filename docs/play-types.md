# Play types and the intent layer (bots as people)

JY's correction of 12-20 (in `docs/bot-status.md`): the look of a person is not a list of touches (harassing, running
away) laid on a path follower. Each bot is a person: at every moment it wants one thing, because of who it is, how it
feels and what it sees, and that shows in its body. Each person also plays differently. This page is the design; the
code is `Assets/Scripts/BotPlay/PawnRushBotRunner.Mind.cs` (Pawn Rush) behind `-botMind`, measured before it is made the
default. Skills stay out (JY: not finished), but each type has a place for them.

## 플레이 유형 (JY가 읽고 고칠 목록)

폰 러쉬. 한 판에 여러 유형이 섞이고, 같은 유형도 실력(초보/보통/고수)과 버릇이 다르다. 판 중에 기분에 따라 바뀔 수 있다.

| 유형 | 왜 하나 | 움직임 | 남에게 | 넘어지면 | 나중에 스킬 |
|---|---|---|---|---|---|
| 승부사 | 1등 하려고 | 빠른 길, 달리기 많음, 앞사람을 봄 | 막을 때만 밀침 | 화나서 서두르다 또 실수 | 빨라지는 스킬 |
| 훼방꾼 | 혼란이 재밌어서 | 사람 많은 곳으로, 낭떠러지 근처에서 기다림 | 잡고 던지고 밀침, 등수 신경 안 씀 | 신경 안 씀 | 방해 스킬 |
| 안전주의자 | 안 떨어지려고 | 느림, 틈을 기다림, 남 근처 낭떠러지 피함 | 거의 안 건드림, 잘 피함 | 더 조심 | 방어 스킬 |
| 뉴비 | 처음이라 | 처음 보는 장애물 앞에서 멈춰서 봄, 남 따라 함 | 피함 | 두 번째엔 나아짐 | - |
| 장난꾸러기 | 놀려고 | 두리번, 엉뚱한 길, 제자리 뛰기 | 가끔 장난 | 웃고 넘김 | 웃긴 스킬 |
| 다혈질 | 평소엔 보통 | 보통 | 당하면 그 사람만 쫓아감 | 복수 | 공격 스킬 |
| 따라쟁이 | 혼자 하기 싫어서 | 한 사람이나 무리를 따라감 | 같이 있는 사람 따라 함 | 따라가던 사람을 다시 찾음 | 같이 쓰는 스킬 |

판 전체 기분: 계속 넘어지면 짜증(서두르다 실수, 너무 뒤처지면 이기기 포기하고 장난), 깔끔하게 지나가면 자신감,
1등일 땐 조심, 꼴찌면 따라잡기.

소드파이트 (`-botSwordTypes`, SwordBrain.TypeMoves):

| 유형 | 하는 짓 |
|---|---|
| 돌격형 | 물러나지 않고 바로 들어가 벤다, 쉬지 않음 |
| 받아치기형 | 사거리 끝에서 옆걸음하며 상대가 휘두르길 기다렸다가, 헛치면 바로 들어감 (2~3초 지나면 스스로 들어감) |
| 치고 빠지기형 | 한 번 베고 바로 빠졌다가 다시 들어옴, 주위를 돎 |
| 기회주의자 | 멀쩡한 상대는 4~5m 밖에서 돌며 기다림, 다쳤거나 쓰러졌거나 아군이 붙어 있으면 들어감 |
| 팀 플레이어 | 혼자면 가까운 아군 쪽으로 돌아감, 몰리면 물러남 |
| 생존형 | 상대가 많이 남았을 땐 거리를 둠, 몇 안 남거나 상대가 약해지면 싸움 |
| 과시형 | 가까이서 빙빙 돌다가 들어감, 모아 베기 많음, 쓰러진 상대 위를 맴돎 |

다쳤을 때 물러나기는 돌격형·과시형만 빼고 모두 한다.

## The intent layer (Pawn Rush, `-botMind`)

- **Type.** Each bot gets one of the seven at spawn, from its persona (a careful bot is mostly a safe player or a
  follower, a rusher a winner or a hothead, a troublemaker a troll or a goof; a novice is a newcomer half the time) and
  the seed, so a lobby mixes them. Logged once: `mind_type`.
- **Mood.** Frustration rises with each fall (more if a foe put it down) and fades over a minute; confidence rises with a
  section crossed without a fall and drops with a fall.
- **Intent.** One at a time, held for seconds, picked again on an event (a fall, a foe putting it down, being passed,
  taking the lead, falling last, a new section) or when it runs out. Logged as `mind` (type, intent, why, mood, place):
  - race (go, sprint, look ahead at the leader), catch_up (last: sprint, take risks), keep_lead (first: steadier),
  - payback (a foe who put it down: the hothead always, others by frustration) - it hunts that one,
  - mess (the troll: social acts many times as often, ledges, eyes on the nearest opponent),
  - careful (the safe player: slower, flees early), watch (the newcomer and the safe player at a wait on the plan: still,
    looking at what it waits for), follow (the follower: eyes on and pace of one bot ahead), fool (the goof: looks round,
    hops, slow lulls), play_around (frustrated and far behind: gives up on winning and messes about for a while).
- **Body.** The intent sets the pace on open floor, sprint, the gaze (the aim turns toward what it is looking at, up to
  60 degrees off its walk, so you can see what it wants), how often it flees, and the social layer's odds and its victim
  (`SmartBot.MindSocial`, `MindVictim`). The way planner and the pilot stay its hands and feet; nothing changes their
  timing on a jump, a deck or a rope.
- **Skills (later).** `MindType.SkillWish` names what each type would pick; unused now.
- **Measures** (people_gates.py, "Play types"): by type, intents a minute and their share of time, shoves, flights,
  time near a foe, still seconds without a reason, falls; JY's test is whether the types are apart in the numbers and by
  eye. A/B against the same seed with the flag off.
