# 승규님께: 새 게임 모드 세 개 (2026-12-06, JY 요청)

JY: "메인에 병합하고 실제 게임에 넣는건 승규님이 하실꺼야. 기존 게임모드는 그대로 놔두고 게임모드 목록에서 이 3개를 추가하는거야"

## 브랜치 (모두 GitHub에 올림, 모두 main `ddd4af96`(R1012) 위, 지금 main보다 1커밋 뒤)

| 새 모드 | 브랜치 · 커밋 | 모드 목록에 들어가는 방법 |
|---|---|---|
| **폰 러쉬 개선판** | `JY-pawnrush-fun-test` (`5794df71` + 이 문서 커밋) | **아직 따로 된 모드가 아니에요.** 스위치 하나예요 (아래) |
| **소드파이트 개선판** (다듬은 판, Retouch) | `JY-sword-rework-next` `968c1f7a` | 이미 따로 된 모드예요: 모드 키 `swordfight_retouch` |
| **소드파이트 리워크판** (확장판, Expansion) | 같은 브랜치 | 이미 따로 된 모드예요: 모드 키 `swordfight_expansion` |

> **R1025 (2026-12-08) 뒤로 소드파이트 두 판은 로비에 없어요.** 사용자가 기본 · 다듬은 판 · 확장판에서 한 줄씩 골라 하나의 소드 파이트(`SwordVariant.Final`, 확정판)로 확정했고, 이 결정은 HANDOFF §4 절대 규칙 16으로 잠겨 있어요 — 사용자 본인 말 없이는 바꾸지 않아요. 자세한 것: `Docs/GameModes/SwordFight/REWORK_2026-12.md` 맨 위.

- 기존 소드파이트(`swordfight`, 기본)는 그대로예요. 로비에서 소드 파이트 카드를 고르면 기본 / 다듬은 판 / 확장판이 나와요. 자세한 것: `Docs/GameModes/SwordFight/REWORK_2026-12.md` (소드 브랜치 안).
- `JY-sword-rework` `2a7af4ec`도 같이 올렸어요. JY가 12-06 아침에 한 판 해 본 판이에요. `-next`는 그 위에 "5킬마다 박스 → 아이템 → 궁극기 한 번"(폰 러쉬 궁극기로 대신)을 더한 것이고, 빌드·시험은 통과했지만 아무도 안 해 봤어요. 넣을 것은 `-next`를 권해요.
- `RigWork/swordfight-rework/ult-build/` (git 밖): 성검 소환 궁극기 제작은 코드 지도만 만들고 멈췄어요. 넣을 것 없어요.

## 폰 러쉬 개선판을 따로 된 모드로 만드는 법

> **2026-12-07 R1018 (main, 승규 쪽에서 함):** 아래대로 했어요. 모드 키 `pawnrush_fun`("폰 러쉬 · 개선판", 폰 러쉬 카드 안에서 기본 / 개선판), `DefaultOn = false`, 방 데이터 `funTest`는 방 모드가 개선판일 때만 1, 순위 안 셈. 프로토콜은 두 브랜치를 합친 **v72** 하나(R1017). 자세한 것은 HANDOFF R1017 · R1018.

- 스위치: `Assets/Scripts/Core/PawnRushFunTest.cs`의 `PawnRushFunTest.On`. **이 브랜치에서는 `DefaultOn = true`라서, 그대로 합치면 기존 폰 러쉬가 바뀌어요.**
- 기존 모드를 그대로 두려면: `DefaultOn = false`로 바꾸고, 모드 목록에 새 항목(예: 키 `pawnrush_fun`, 이름 "폰 러쉬 개선판")을 만들어 그 항목을 고른 판에서만 `On = true`로 켜 주세요.
- 온라인: 지금은 방장 스위치를 방 데이터 `funTest`(`SteamSession.RoomFunTest`)로 보내고, `SteamPawnRushLink.Attach`에서 모두 맞춰요(`OnDestroy`에서 되돌림). 이것을 고른 모드에서 정하게 바꾸면 돼요.
- 끄면 main과 똑같아요. 단 main에 있던 버그 하나(게이지 치트가 꺼진 구성에서 손님이 구성 패킷을 버림, `RagdollNetProtocol.cs` 마스크 `~0x3F` → `~0x7F`)는 고친 채로 남아요.
- 무엇이 바뀌었는지: `Docs/PawnRush/FunTest1/GUIDE_ko.md` (팀 안내). 유니티에서 먼저 볼 17가지: `Docs/PawnRush/FunTest1/MERGE_REPORT_ko.md` 8절. 두 문서 모두 "푸시 안 함"이라고 써 있는데, 12-06에 올렸어요.

## 합칠 때 조심할 것

- 프로토콜이 둘 다 바뀌었어요: 폰 러쉬 `v71`, 소드 `v70.sfrework3`(`SteamSession.cs`). 합친 빌드에는 번호 하나(예: v72)로 맞춰 주세요.
- 두 브랜치 다 유니티에서 사람이 제대로 확인한 적은 거의 없어요(소드는 JY 한 판, 폰 러쉬 개선판은 0판). 자동 시험·컴파일·봇 판은 통과했어요.
- 시험할 때 게임 소리는 첫 프레임부터 꺼 주세요(JY 요청).
