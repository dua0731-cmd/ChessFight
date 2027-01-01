using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The Pawn Rush piece skills' numbers (Docs/Skills/DESIGN.md). They are the previz v0.1 values, kept as
    /// they are (decision D2, 2026-10-07): the only change is that a step, a charge or a leap never makes the
    /// piece slower than it was already going. One copy lives on the skill test bed, so they can be changed in
    /// the Inspector while playing. R153 (기획서 v0.3, 10-16): the pawn's homing second step, the rook's chain pull,
    /// the bishop's guarded trap and the knight's fork leap; the king is out of Pawn Rush (its numbers stay for its code).
    /// </summary>
    [Serializable]
    public class PawnRushSkillParams
    {
        [Header("공통")]
        [Tooltip("시험용: 0보다 크면 모든 기물의 쿨타임을 이 값(초)으로 바꾼다. 0이면 아래 기획 쿨타임을 쓴다")]
        public float testCooldown = 2f;
        [Tooltip("넘어졌다 일어난 뒤 이 시간 동안 스킬에 넘어지지 않고 휘청만 (초). R153 기획서 v0.3: 1.1 → 1.0")]
        public float getUpGuard = 1.0f;
        [Tooltip("기상 보호 중 넘어짐이 낮아진 휘청 (초)")]
        public float guardStagger = 0.3f;
        [Tooltip("부활 직후 스킬 대상이 되지 않는 시간 (초, 기획서 v0.3 §2.5)")]
        public float respawnGuard = 2f;

        [Header("폰 — 첫 두 걸음 (유도형, R153)")]
        [Tooltip("한 걸음 거리 (m). R129 1.5 → 1.1, R153 기획서 v0.3에서 다시 1.5 (승규 님 10-16)")]
        public float pawnStepDistance = 1.5f;
        public float pawnStepSpeed = 7.5f;
        [Tooltip("첫 걸음이 끝나고 두 번째를 받는 시간 (초): 이보다 빨리 누르면 이때 나간다")]
        public float pawnLinkMin = 0.1f;
        public float pawnLinkMax = 0.8f;
        public float pawnCooldown = 5f;
        public float pawnCooldownOneStep = 3.5f;
        [Tooltip("두 번째 걸음의 대상: 조준 방향 좌우 이 각도 안 (도), 이 거리 안 (m)의 넘어진 팀원 또는 서 있는 적")]
        public float pawnSeekAngle = 60f;
        public float pawnSeekRange = 3f;
        [Tooltip("두 번째 걸음: 대상 쪽으로 최대 이만큼 (m), 닿으면 멈춤")]
        public float pawnSeekStep = 1.5f;
        [Tooltip("이 각도까지는 곧게 = 밀치기, 대각 각도까지는 넘어뜨리기 (상대 몸의 앞뒤 선 기준, 도). R641 승규 님 11-14 \"상대가 살짝 더 넘어지게\": 20 → 14")]
        public float pawnFrontAngle = 14f;
        public float pawnDiagonalAngle = 80f;
        [Tooltip("곧게 맞은 상대를 미는 속도 (m/s, 약 0.6 m 밀림). R641에도 그대로")]
        public float pawnFrontPush = 3.5f;
        [Tooltip("대각으로 넘어뜨릴 때 미는 속도 · 위로 띄우는 속도 (m/s). R641: 3.5 · 1.5 → 4.5 · 2.2 (더 크게 쓰러짐)")]
        public float pawnKnockPush = 4.5f;
        public float pawnKnockLift = 2.2f;
        public float pawnHitRadius = 0.5f;
        [Tooltip("R819 온라인 판정 (사용자 \"뛰고 계속 움직이니까 스킬이 안 걸릴 때도 있어\"): 두 번째 걸음 대상의 골반이 내 골반보다 이만큼 위까지 (m, 점프 중인 적 · 예전 1.2 위아래 같음), 걸음 앞이 적의 몸(골반 ~ 머리)에 땅 위로 이 거리 안이면 맞음 (m), 적 골반이 내 골반보다 이만큼 위까지 (m, 점프로 가슴 높이 구를 넘던 적)")]
        public float pawnSeekUp = 1.4f;
        public float pawnHitBody = 0.7f;
        public float pawnHitUp = 1.1f;
        [Tooltip("부축: 일어난 팀원의 기상 보호 (R153: 1.6 → 1.5, 속도 버프는 지움), 폰 쿨 감소")]
        public float helpGuard = 1.5f;
        public float helpCooldownCut = 1.5f;

        [Header("나이트 — 꺾어 도약 (R153, R666 전 이름 포크 도약)")]
        public float knightWindup = 0.15f;
        [Tooltip("최고 높이 (m). R646: 1.6 → 2.1 (먼 도약 1.3초가 이 높이 아래로 들어가게: g·t²/8 ≈ 2.07 m)")]
        public float knightHeight = 2.1f;
        [Tooltip("대상: 조준 방향 좌우 이 각도 안 (도), 땅 위 거리 이 사이 (m), 높이 차 이 안 (m), 가려지지 않은 서 있는 적. R646 승규 님 11-14 \"나이트는 1.5~9m로\": 5 → 9 m")]
        public float knightTargetAngle = 60f;
        public float knightTargetMin = 1.5f;
        public float knightTargetMax = 9f;
        public float knightTargetHeight = 2f;
        [Tooltip("체공: 가까울 때와 멀 때 (초). R646: 먼 쪽 1.14 → 1.3 (9 m를 약 6.9 m/s로)")]
        public float knightFlightNear = 0.8f;
        public float knightFlightFar = 1.3f;
        [Tooltip("체공 중 대상의 지금 위치로 착지점을 옮기는 최대 빠르기 (m/s). R646 승규 님 \"상대가 점프나 빠르게 움직여 버리면 무용지물\": 3 → 10 (전력질주 9.6 m/s · 점프도 따라잡음)")]
        public float knightCorrection = 10f;
        [Tooltip("머리 찍기 가로 판정 (m). 잡힌 대상은 여기에 knightLockReach를 더함")]
        public float knightStompReach = 0.45f;
        [Tooltip("R646: 잡힌 대상에게만 더하는 가로 판정 (m, 0.25 → 0.45), 머리 꼭대기 아래 · 위 여유 (m, 0.45 · 0.5 → 0.7 · 0.8): 점프 중 · 착지 순간에도 맞게")]
        public float knightLockReach = 0.45f;
        public float knightLockBelow = 0.7f;
        public float knightLockAbove = 0.8f;
        [Tooltip("R646 승규 님 \"상대가 점프를 해도 맞을 수 있게\": 잡힌 대상의 머리가 나이트 골반에서 이 거리 안에 닿으면 맞음 (m, 점프로 올라와 부딪힌 때), 머리를 못 찍고 착지했어도 대상이 이 가로 거리 안이면 맞음 (m)")]
        public float knightLockContact = 0.8f;
        public float knightLandCatch = 1.0f;
        [Tooltip("R646 승규 님 \"해롱해롱을 좀 더 길게 … 넘어지면 안되고 일어나 있어야 돼\": 머리 찍힌 상대는 넘어지지 않고 선 채로 조작 없이 휘청이는 시간 (초). 예전엔 넘어짐(누워 0.6초 + 일어나기)")]
        public float knightStompDaze = 2.0f;
        [Tooltip("머리 찍은 뒤 위로 튀는 속도와 옆으로 비키는 속도 (m/s)")]
        public float knightStompBounce = 4f;
        public float knightStompHop = 0.3f;
        [Tooltip("포크: 착지 반경 안의 다른 적이 휘청 (m, 초). 빗나가면 없음")]
        public float knightLandRadius = 1.5f;
        public float knightLandStagger = 0.4f;
        public float knightLandRecovery = 0.35f;
        public float knightCooldown = 7f;

        [Header("비숍 — 예전 X자 덫 (bishopRope를 끌 때, R153)")]
        [Tooltip("최대 거리 (m). v0.1은 9 m(6칸), R74 근거리로 4.5 m(3칸)")]
        public float bishopRange = 4.5f;
        public float bishopLineLength = 4.2f;
        public float bishopHeight = 0.25f;
        [Tooltip("최대 사거리까지 날아가는 시간 (초), 가까우면 그만큼 짧다")]
        public float bishopFlight = 0.3f;
        public float bishopArm = 0.5f;
        public float bishopActive = 6f;
        public int bishopTrips = 2;
        [Tooltip("줄에 걸린 적은 그 자리에 묶여 서 있다 (초). R138 1.6초 → R151 1.0초 (승규 님 10-16) → 10-25 \"묶음을 0.6초 늘려줘\" 1.6초 → \"2초로 늘려줘\" 2.0초 → \"3초로 해줘\" 3.0초")]
        public float bishopBind = 3.0f;
        public float bishopCooldown = 8f;
        [Tooltip("이보다 가파른 바닥에는 깔리지 않는다 (도)")]
        public float bishopMaxSlope = 30f;
        [Tooltip("유지 거리: 비숍이 덫 가운데에서 이보다 멀어지면 줄이 풀려 사라진다 (m). 이 거리를 넘으면 실이 팽팽해지며 깜빡인다 (m)")]
        public float bishopLeash = 6f;
        public float bishopLeashWarn = 5f;

        [Header("비숍 — 교차 밧줄 = X자 밧줄 걸기 (10-26, R666 이름)")]
        [Tooltip("10-26 승규 님: \"소드파이트에서 비숍이 구원의 손 할 때 밧줄 그걸로 비숍 손에서 x 자로 상대 배에다가 걸고 wasd나 마우스 휠로 밧줄 탄력을 늘렸다 줄였다\". 켜면 X자 밧줄 걸기, 끄면 예전 X자 덫")]
        public bool bishopRope = true;
        [Tooltip("밧줄이 닿는 거리 (m), 날아가는 빠르기 (m/s), 조준 도움: 조준 방향 좌우 이 각도 안 (도)의 적에게")]
        public float bishopRopeRange = 7f;
        public float bishopRopeSpeed = 16f;
        public float bishopRopeAssist = 12f;
        [Tooltip("R819 온라인 판정: 던질 때 노린 적은 밧줄 끝이 그 몸(골반 ~ 머리)에 이 거리 안으로 지나가도 걸림 (m; 그 전에는 굵기 0.16 m 구가 몸에 닿아야 했음)")]
        public float bishopRopeCatch = 0.4f;
        [Tooltip("걸고 있을 수 있는 시간 (초). 그동안 비숍은 WASD로 걸어 다니며 끌고 다닌다 (질주 X). R965(사용자 \"2/3 정도로\"): 6 → 4초")]
        public float bishopRopeHold = 4f;
        [Tooltip("밧줄 길이 범위 (m): 휠로 이보다 짧게(팽팽하게) 감거나 길게(느슨하게) 풀 수 없다. 1~6 m → 10-26 승규 님 \"상한선과 하안선 범위가 넓어 많이 좁혀야 돼\" 1.5~3.5 m")]
        public float bishopRopeMin = 1.5f;
        public float bishopRopeMax = 3.5f;
        [Tooltip("10-26 승규 님 \"마우스 휠을 올리면 올릴 수록 느슨해지고 내리면 내릴 수록 줄이 팽팽해져\": 휠 한 칸에 길이가 변하는 만큼 (m, 위 = 길게; 0.4 → 0.25), 길이가 따라가는 빠르기 (m/s)")]
        public float bishopRopeWheel = 0.25f;
        public float bishopRopeReel = 4f;
        [Tooltip("걸리는 순간 밧줄 길이를 상대까지 거리보다 이만큼 짧게 잡는다 (m): 걸자마자 조금 팽팽하게 (10-26 \"조금 더 팽팽하게\")")]
        public float bishopRopeTighten = 0.5f;
        [Tooltip("탄력: 밧줄이 1 m 늘어날 때마다 상대가 끌려오는 빠르기 (m/s), 그 최대 (m/s). 4 → 10-26 \"조금 더 팽팽하게\" 6")]
        public float bishopRopeStiffness = 6f;
        public float bishopRopePull = 6f;
        [Tooltip("비숍도 이 비율만큼 상대 쪽으로 끌려간다 (끌고 걸으면 그만큼 느려진다). R965(사용자 \"단순 다이빙이나 달리기 정도로는 비숍이 힘에서 밀리면 안 돼\"): 0.3 → 0, 그 대신 아래 '움찔'")]
        public float bishopRopeBrace = 0f;
        [Tooltip("휠로 감아서 만들 수 있는 늘어남 (m): 상대가 버티면 이보다 더 감아 들일 수 없다 (끊어짐보다 작게)")]
        public float bishopRopeHaul = 1.5f;
        [Tooltip("밧줄 그림이 가장 붉게 당겨 보이는 늘어남 (m). R965 전에는 이만큼 늘어나면 끊어졌다 - 이제는 끊어지지 않고 아래 한계에서 비숍이 딸려간다")]
        public float bishopRopeBreak = 3f;
        // R965 (the user 2026-11-30: "줄이 처음 걸린 순간의 길이를 기준으로 일정 수준 이상으로 길어지게 힘이 가해지더라도 스킬을
        // 발동시킨 비숍이 같이 딸려가야 해 … 다만 단순 다이빙(좌클릭)이나 달리기 정도로는 비숍이 힘에서 밀리면 안 돼. 폰의 첫
        // 두걸음 스킬에서 정도만 아주 살짝 움찔하는 정도"): the rope no longer snaps.
        [Tooltip("R965 한계: 걸린 순간의 길이(휠로 더 풀었으면 그 길이)보다 이만큼 (m) 더 늘어나면 밧줄이 더는 늘어나지 않는다 - 달리기 · 다이빙은 여기서 막히고, 낙하 · 날아감은 비숍을 끌고 간다")]
        public float bishopRopeGive = 1.5f;
        [Tooltip("R965 딸려감: 상대가 이 빠르기 (m/s) 넘게 멀어지면 (진자에 맞아 날아감 등; 다이빙 최고 8 m/s보다 크게) 비숍이 같이 끌려간다. 넘어진 상대는 이 빠르기의 절반부터. 발 밑이 없이 비숍 손보다 아래로 떨어지면 빠르기와 상관없이 끌려간다")]
        public float bishopRopeTowSpeed = 10f;
        [Tooltip("R965 딸려감: 비숍을 끄는 빠르기가 이보다 크면 (m/s) 비숍이 바닥에서 떠서 날아간다 (더 작으면 서서 끌려간다)")]
        public float bishopRopeTowLift = 4f;
        [Tooltip("R965 움찔: 한계에서 달리기 · 다이빙이 밧줄을 당길 때 비숍이 상대 쪽으로 받는 작은 흔들림 (m/s, 폰 첫 두걸음의 밀림 3.5보다 작게), 다시 움찔하기까지 (초)")]
        public float bishopRopeFlinch = 1.2f, bishopRopeFlinchEvery = 0.45f;
        [Tooltip("R965 안전: 한계보다 이만큼 (m) 넘게 멀어지면 (되살아나 순간이동 등) 밧줄이 끊긴다")]
        public float bishopRopeCut = 8f;
        [Tooltip("R966 떨어짐: 공중의 상대 허리 아래 이만큼 (m) 안에 바닥이 없으면 (낭떠러지 위) 떨어지는 중 - 밧줄이 붙잡지 않고 비숍을 끌고 간다")]
        public float bishopRopeDrop = 2.5f;
        [Tooltip("팽팽할 때 놓으면 늘어난 1 m마다 이 빠르기로 비숍 쪽으로 튕겨 온다 (m/s), 그 최대 (m/s)")]
        public float bishopRopeFling = 3f;
        public float bishopRopeFlingMax = 7f;

        // R1250 (the user 2026-12-30: "비숍 … 밧줄 … 그대로 남기되 좀 더 다채롭게 활용할 수 있도록 … 자유롭게 사용할 수 있는 밧줄"): the
        // rope is a thing of its own now (SkillRope): it bends round pillars, winds round legs, trips others, is swung, yanked and tied.
        [Header("비숍 — 교차 밧줄: 진짜 밧줄 (R1250, 폰 러쉬 추가판에서만)")]
        [Tooltip("적을 걸고 있을 수 있는 시간 (초). 할 수 있는 일이 많아 원래 밧줄(4초)보다 길다")]
        public float ropeHold = 6f;
        [Tooltip("던지기: 팔을 크게 한 바퀴 천천히 돌리는 시간 (초), 그다음 휘릭 앞으로 채는 시간 (초). 좌클릭을 누르고 있으면 계속 천천히 돌리며 조준하고, 떼면 던진다. 한 바퀴 더 도는 시간 (초)")]
        public float ropeSwing = 0.8f;
        public float ropeFlick = 0.1f, ropeSwingAgain = 0.75f;
        [Tooltip("F를 이보다 오래 누르면 (초) 내 쪽 끝을 묶고, 짧게 누르면 낚아챈다")]
        public float ropeKeyHold = 0.3f;
        [Tooltip("낚아채기: 몸을 숙여 줄을 잡는 시간, 내 발 앞까지 날아오는 높이 (m), 넘어져 있는 시간 (초), 기둥에 꺾여 있으면 그 기둥 쪽으로 날아가는 빠르기 (m/s)")]
        public float ropeYankPre = 0.16f;
        public float ropeYankHigh = 0.7f, ropeYankHold = 1.1f, ropeYankWall = 8f;
        [Tooltip("패대기: 줄을 고쳐 잡는 시간, 머리 위로 넘겨 바닥에 메치는 시간, 다음 동작까지 (초)")]
        public float ropeSlamPre = 0.12f;
        public float ropeSlamSwing = 0.52f, ropeSlamRest = 0.2f;
        [Tooltip("패대기: 떨어지는 자리의 거리 범위 (m), 넘어져 있는 시간 (초), 한 번 걸고 칠 수 있는 횟수, 휘둘린 몸에 맞는 거리 · 바닥에 메칠 때 둘레의 거리 (m)")]
        public float ropeSlamNear = 1.5f;
        public float ropeSlamFar = 2.4f, ropeSlamHold = 1.1f;
        public int ropeSlams = 3;
        public float ropeSlamBody = 0.85f, ropeSlamRound = 1.1f;
        [Tooltip("칭칭 감기: 몇 바퀴면 묶여 쓰러지는지, 그때까지 느려지는 정도 (1 = 그대로), 쓰러진 뒤 다리가 묶여 깡충거리는 시간 (초)")]
        public float ropeWindTurns = 2f;
        public float ropeWindSlow = 0.45f, ropeWindBound = 3.5f;
        [Tooltip("걸려 넘어지기: 줄에 이 빠르기 (m/s) 넘게 부딪히면 넘어짐, 넘어져 있는 시간 (초), 묶어 둔 줄은 몇 명까지")]
        public float ropeTripSpeed = 0.9f;
        public float ropeTripHold = 0.8f;
        public int ropeTrips = 3;
        [Tooltip("묶기: 걸리는 시간 (초), 벽 · 기둥 · 다른 적을 찾는 거리 (m)")]
        public float ropeTieTime = 0.26f;
        public float ropeTieReach = 1.6f;
        [Tooltip("묶어 둔 줄이 남아 있는 시간 (초): 적을 어딘가에 묶어 둔 목줄, 적 둘을 서로 묶은 줄, 지형 사이의 줄 장애물")]
        public float ropeLeash = 5f;
        public float ropePair = 6f, ropeObstacle = 12f;
        [Tooltip("지형에 건 줄을 손에 들고 있을 수 있는 시간 (초; 지나면 그 자리에 저절로 묶인다)와 길이 (m)")]
        public float ropeAnchorHold = 6f;
        public float ropeLong = 8f;
        [Tooltip("영대: 밧줄 대신 주교가 목에 두르는 긴 천으로 보이고, 고무줄처럼 늘어났다 당겨 온다 (사용자 2027-01-01 \"이걸로 갈게\"). 끄면 지금까지의 밧줄")]
        public bool ropeStole = true;
        [Tooltip("영대의 탄성: 적이 이만큼 (m) 늘어날 때까지 발꿈치로 버티다가, 1 m 늘어난 만큼의 힘 (m/s²)으로 튕겨 온다. 저항 (1/s), 느슨해진 뒤 미끄러지다 멈추는 정도 (m/s²), 가장 빠른 속도 (m/s), 튕길 때 살짝 뜨는 속도 (m/s)")]
        public float stoleHeels = 1.25f;
        public float stoleSpring = 17f, stoleDrag = 1.2f, stoleSlide = 11f, stoleMost = 9f, stoleHop = 3f;
        [Tooltip("영대: 이만큼 늘어나면 더는 안 늘어남 (m), 1 m 늘어날 때 비숍의 걸음이 느려지는 정도 (m/s), 힘세지기로 커진 룩은 몇 배 더 버티는지")]
        public float stoleGive = 2.6f;
        [Tooltip("영대 패대기 (사용자 2027-01-01 \"휘리릭 하면서 왼쪽으로 패대기 치고 오른쪽으로 패대기 치고 그대로 벽에 박기도 하고\"): 휘두르는 시간 = 앞의 초 + 한 바퀴에 뒤의 초, 메치고 다음으로 넘어가기까지 (초), 한 번 감고 칠 수 있는 횟수")]
        public float stoleSlamTime = 0.2f;
        public float stoleSlamTurn = 0.52f, stoleBeat = 0.08f;
        public int stoleSlams = 4;
        [Tooltip("영대 패대기: 그쪽으로 이 거리 (m) 안에 벽이 있으면 바닥 대신 벽에 박는다, 벽에 붙어 있는 시간 (초)")]
        public float stoleSlamWall = 3.1f;
        public float stoleStick = 0.6f;
        [Tooltip("영대가 날아가는 속도 (m/s): 천이라 밧줄보다 느리다")]
        public float stoleThrow = 12f;
        /// <summary>How fast what the bishop throws flies: the stole (폰 러쉬 추가판 only) or the rope.</summary>
        public float CordSpeed => ropeStole && ChessFight.Network.PawnRushPlus.On ? stoleThrow : bishopRopeSpeed;
        public float stoleBrace = 0.5f, stoleHeavy = 1.45f;
        [Tooltip("높이가 2 m 넘게 다른 적은 화면 한가운데에서 위아래로 이 각도 (도) 안에 보일 때 겨눈다 (그 안쪽 높이는 옆 방향만 본다)")]
        public float ropeLook = 32f;

        [Header("룩 — 직선 사슬 견인 (R153)")]
        [Tooltip("사슬이 닿는 거리 (m), 위아래 조준 한계 (도). 기획서 6 m → 10-22 승규 님 \"룩 사거리가 좀 많이 짧은 거 같아 많이 늘려줘\" 12 m → \"8m로 줄여줘\" 8 m → R646 11-14 \"사슬 거리를 10.5로\" 10.5 m (빠르기는 그대로)")]
        public float rookChainRange = 10.5f;
        public float rookChainPitch = 45f;
        [Tooltip("조준 도움 (10-22 승규 님 \"마우스를 좀 많이 내려야 걸려\"): 조준 방향 좌우 이 각도 안 (도)에 걸 수 있는 기물이 있으면 사슬이 그 가슴으로. 없으면 카메라 기본 각도(내려다보는 각도, 도)일 때 수평으로 나감")]
        public float rookAimAssist = 10f;
        public float rookAimNeutralPitch = 14f;
        [Tooltip("좌클릭 뒤 팔 휘두르기 (초), 사슬 빠르기 (m/s), 빗나가면 되감기 (초)")]
        public float rookSwing = 0.1f;
        public float rookChainSpeed = 32f;   // 24 → 32 with the longer reach (8 m in 0.25 s; R646 kept: 10.5 m in 0.33 s)
        public float rookRewind = 0.2f;
        [Tooltip("사슬 끝이 사람에게 걸리는 굵기 (m)")]
        public float rookChainRadius = 0.2f;   // (the pieces' chests are only 0.32 m up)
        [Tooltip("R819 온라인 판정: 조준 도움으로 노린 기물(던질 때 정해짐)은 사슬 끝이 그 몸(골반 ~ 머리)에 이 거리 안으로 지나가도 걸림 (m). 날아가는 동안 그 기물 쪽으로 초당 이 각도까지 휨 (도/초, 앞쪽 이 각도 안에 있을 때만), 조준 · 던질 때 그 기물이 가는 쪽으로 이만큼까지 앞을 겨눔 (m, 도착 시간 × 땅 위 속도)")]
        public float rookChainCatch = 0.45f;
        public float rookChainTurn = 75f;
        public float rookChainTurnCone = 35f;
        public float rookChainLead = 3f;
        [Tooltip("적: 이 시간 동안 룩 앞 이 거리까지, 바닥에서 이만큼 뜬 낮은 길로 (초, m). 놓이면 휘청")]
        public float rookPullTime = 0.35f;
        public float rookPullFront = 1.5f;
        public float rookPullHover = 0.3f;
        public float rookPullStagger = 0.3f;
        [Tooltip("이 무게 이상(퀸 2)은 끌려오는 시간이 이 배로 늘어남 (도착 지점은 같음)")]
        public float rookHeavyWeight = 2f;
        public float rookHeavySlow = 1.3f;
        [Tooltip("팀원: 사슬 손잡이가 떠 있는 시간 (초) — 그 안에 우클릭으로 잡기. 잡으면 이 시간 동안 룩 옆 이 거리까지, 최고 이 높이의 포물선 (초, m)")]
        public float rookAllyWindow = 2f;
        public float rookAllyPull = 0.5f;
        public float rookAllyBeside = 1f;
        public float rookAllyArc = 0.6f;
        [Tooltip("시험 더미가 사슬 손잡이를 스스로 잡는 데 걸리는 시간 (초)")]
        public float rookAllyDummyGrab = 0.6f;
        [Tooltip("쿨타임 (초), 팀원이 안 잡아 되감겼을 때 (초)")]
        public float rookCooldown = 8f;
        public float rookUngrabbedCooldown = 4f;
        [Tooltip("퀸 오브 더 힐 룩이 이 기계를 빌려 쓰는 예고 시간 (초): 폰 러쉬 룩은 쓰지 않음")]
        public float rookLock = 0.3f;

        [Header("퀸 — 팔방 밀치기")]
        public float queenWindup = 0.35f;
        public float queenRadius = 3f;
        [Tooltip("세게 밀리는 안쪽 원 (m). R646 3차 승규 님 11-14 \"세게 밀리는 범위를 살짝 높여주고\": 1.5 → 1.8")]
        public float queenInner = 1.8f;
        [Tooltip("미는 속도: 안쪽 원 · 바깥 (m/s). R646 승규 님 11-14 \"범위 · 높이는 그대로, 미는 힘은 더 세게\": 6.5 · 3.8 → 8.5 · 5.0")]
        public float queenInnerPush = 8.5f;
        public float queenOuterPush = 5.0f;
        [Tooltip("위아래로 이만큼 안에 있어야 맞는다 (m)")]
        public float queenHeight = 1.5f;
        public float queenRecovery = 0.45f;
        public float queenCooldown = 8f;

        [Header("킹 — 왕의 부름 (R146)")]
        [Tooltip("목록에서 고를 수 있는 팀원 수 (최대 2)")]
        public int kingCallMax = 2;
        [Tooltip("불린 팀원이 자기 F로 대답할 시간 (초)")]
        public float kingCallWindow = 3f;
        [Tooltip("대답하면 그 자리에서 떠오르는 시간 (초)")]
        public float kingCallLift = 0.15f;
        [Tooltip("킹 뒤 칸까지 오는 시간 (초): 사인 곡선, 가운데가 가장 빠름")]
        public float kingCallDash = 0.6f;
        [Tooltip("오는 동안 바닥에서 뜨는 높이 (m)")]
        public float kingCallHover = 0.12f;
        [Tooltip("도착 칸: 킹 뒤로 이만큼 (m), 두 명이면 서로 이만큼 떨어진 두 칸 (m). 한 칸 1.5 m")]
        public float kingCallBehind = 1.5f;
        public float kingCallSpread = 1.5f;
        [Tooltip("시험 더미가 스스로 대답하는 데 걸리는 시간 (초)")]
        public float kingCallDummyAnswer = 0.8f;
        [Tooltip("쿨타임 (초): 아직 안 정함, 시험용 2초")]
        public float kingCooldown = 2f;

        // ---------------------------------------------------------------- Pawn Rush 2.0 skill plans (JY-skill-lab, 2026-11-19)

        [Header("스킬 구성 (개발자 폰러쉬 스킬트리, K)")]
        [Tooltip("기물마다 칸에 들어 있는 스킬과 스킬 방식 (1 = 칸 하나 · 2 = 하나가 강해짐 · 3 = 칸 셋). 스킬트리(K)에서 바꾼다")]
        public PawnRushLoadout loadout = PawnRushLoadout.Preset(0);
        [Tooltip("2안(하나가 강해짐) 시험: 단계 1 · 2 · 3에서 쿨타임에 곱하는 값, 스킬이 미는 힘에 곱하는 값. 임시 값이다 (스킬마다 고유한 강화는 아직 없다)")]
        public float[] stageCooldown = { 1f, 0.75f, 0.55f };
        public float[] stagePower = { 1f, 1.25f, 1.5f };

        [Header("퀸 오브 더 힐에서 옮긴 스킬 (승규 님 R89~R156의 수치 그대로)")]
        [Tooltip("이 여섯 스킬에 넘어지면 이 시간 동안 누워 있음 (초). 0이면 래그돌 기본")]
        public float hillDownHold = 1f;

        [Header("옮긴 스킬 — 근접 호위 (킹)")]
        [Tooltip("준비 동작 (초)")]
        public float wardWindup = 0.45f;
        [Tooltip("이 반경(m) 안의 팀원이 호위를 받는다. 호위 받는 팀원이 준 사람에게서 이 반경 안에 서 있으면 준 사람이 맞을 것을 대신 받는다")]
        public float wardRadius = 2.5f;
        [Tooltip("위아래로 이만큼 안이면 받는다 (m)")]
        public float wardHeight = 2f;
        [Tooltip("호위 시간 (초)")]
        public float wardTime = 2.9f;
        [Tooltip("호위 중 밀림 배율")]
        public float wardPush = 0.25f;
        [Tooltip("호위 중 넘어질 일이 대신 이만큼 휘청 (초)")]
        public float wardStagger = 0.2f;
        public float wardRecovery = 0.45f;
        public float wardCooldown = 9f;

        [Header("옮긴 스킬 — 팔방 검격 (퀸)")]
        [Tooltip("좌클릭 뒤 베기까지 (초)")]
        public float slashWindup = 0.45f;
        [Tooltip("검격 길이 (m) = 4칸")]
        public float slashLength = 6f;
        public float slashWidth = 1.2f;
        [Tooltip("검기가 끝까지 가는 시간 (초)")]
        public float slashTravel = 0.2f;
        public float slashPush = 5f;
        public float slashLift = 1.5f;
        [Tooltip("검기가 지나가는 바닥보다 이만큼 높은 곳(점프 중인 적)까지 맞는다 (m)")]
        public float slashHeight = 1.2f;
        [Tooltip("검기가 지나가는 바닥보다 이만큼 낮게 선 적까지 맞는다 (m)")]
        public float slashDrop = 0.45f;
        [Tooltip("검기가 타고 오르는 턱의 높이 (m). 이보다 높은 면에서 막힌다. 낭떠러지는 얼마든 따라 내려간다")]
        public float slashClimb = 1.05f;
        public float slashRecovery = 0.6f;
        public float slashCooldown = 6f;

        [Header("옮긴 스킬 — 캐슬링 교대 (룩, 1-나 캐슬링과 같은 코드 · 수치만 다름)")]
        public float swapRange = 9f;
        [Tooltip("조준선에서 이 각도 안의 팀원을 고른다 (도)")]
        public float swapCone = 35f;
        [Tooltip("팀원이 받을 때까지 기다리는 시간 (초). 넘으면 취소, 쿨타임 없음")]
        public float swapWait = 3f;
        public float swapDummyAnswer = 0.4f;
        [Tooltip("두 기물이 날아가 자리를 바꾸는 시간 (초)")]
        public float swapTime = 0.55f;
        public float swapArc = 0.9f;
        public float swapCooldown = 12f;

        [Header("옮긴 스킬 — 교차 공중 포격 (비숍)")]
        [Tooltip("떠오르는 높이 (발이 바닥에서, m)")]
        public float volleyHover = 1.3f;
        public float volleyRise = 0.25f;
        [Tooltip("첫 발을 쏘기 전까지 떠 있는 시간 (초). 다 되면 쏘지 않고 내려옴. 첫 발을 쏜 뒤에는 시간 제한 없음")]
        public float volleyHoverTime = 3f;
        [Tooltip("떠 있는 동안 이동 키로 미끄러지는 속도 (m/s)")]
        public float volleyDrift = 0.7f;
        public float volleyDriftEase = 0.9f;
        [Tooltip("한 번 떠올라 쏠 수 있는 견제탄 수 (1~3)")]
        public int volleyShots = 2;
        public float volleyRange = 9f;
        [Tooltip("견제탄이 날아가는 시간 (초)")]
        public float volleyFlight = 0.65f;
        [Tooltip("X자 파동 한쪽 팔 길이 (m)와 폭 (m)")]
        public float volleyArm = 1.6f;
        public float volleyArmWidth = 0.6f;
        [Tooltip("가운데(조준점)에서 이 반경 안은 맞는다 (m)")]
        public float volleyCenter = 0.75f;
        public float volleyPush = 6.5f;
        public float volleyLift = 2.8f;
        public float volleyCooldown = 9f;

        [Header("옮긴 스킬 — 도약 압착 (나이트)")]
        public float pressRange = 6f;
        [Tooltip("지금 바닥보다 이만큼 높은 곳까지만 뛰어오른다 (m)")]
        public float pressMaxRise = 1.05f;
        [Tooltip("호의 높이 (m)와 호를 나는 중력 배율 (클수록 짧고 굵게)")]
        public float pressArc = 1.6f;
        public float pressGravity = 1.6f;
        public float pressWindup = 0.3f;
        [Tooltip("착지 원 반경 (m)")]
        public float pressRadius = 1.3f;
        [Tooltip("조준점에서 이 거리(m) 안에 적이 있으면 그 적의 머리 위로 자동 조준")]
        public float pressSnap = 1.05f;
        [Tooltip("납작해지는 시간 (초)")]
        public float pressFlatten = 0.7f;
        [Tooltip("납작해진 적이 바깥으로 미끄러지는 속도 (m/s)와 시간 (초)")]
        public float pressSlide = 2.6f;
        public float pressSlideTime = 0.35f;
        public float pressRecovery = 0.3f;
        public float pressCooldown = 7f;

        [Header("옮긴 스킬 — 비집고 돌파 (폰)")]
        public float squeezeCrouch = 0.08f;
        public float squeezeDistance = 1.8f;
        public float squeezeSpeed = 8f;
        public float squeezeRise = 0.22f;
        [Tooltip("지나가며 부딪힌 기물을 옆으로 비키게 미는 속도 (m/s)")]
        public float squeezeNudge = 1.4f;
        public float squeezeCooldown = 5f;

        [Header("1-나 폰 — 앙파상 (지나치는 놈 발 걸기)")]
        [Tooltip("적이 이 거리 안을 스쳐 지나가면 (m), 서로 지나치는 빠르기가 이 이상일 때 (m/s) 걸 수 있다")]
        public float passRange = 2f;
        public float passSpeed = 1.2f;
        [Tooltip("지나친 뒤 걸 수 있는 시간 (초)")]
        public float passWindow = 1f;
        [Tooltip("뛰어드는 최대 거리 (m)와 빠르기 (m/s), 닿았다고 보는 거리 (m)")]
        public float passLunge = 3.5f;
        public float passLungeSpeed = 10f;
        public float passReach = 0.75f;
        [Tooltip("걸린 적: 달리던 쪽으로 적어도 이 빠르기로 미끄러진다 (m/s), 위로 뜨는 빠르기 (m/s)")]
        public float passTripSpeed = 4.5f;
        public float passTripLift = 1.6f;
        public float passCooldown = 4f;

        [Header("1-나 나이트 — 포크 (두 갈래 차기)")]
        public float forkWindup = 0.2f;
        [Tooltip("도약: 앞으로 이만큼 (m, 2칸), 체공 (초), 최고 높이 (m)")]
        public float forkLeap = 3f;
        public float forkFlight = 0.55f;
        public float forkHeight = 1.2f;
        [Tooltip("두 자리: 착지점에서 진행 방향 좌우 이 각도 (도)로 이만큼 앞 (m), 자리 반경 (m)")]
        public float forkAngle = 50f;
        public float forkAhead = 1.6f;
        public float forkRadius = 1.1f;
        [Tooltip("둘을 한꺼번에 맞혔을 때: 바깥으로 미는 빠르기 · 위로 (m/s), 넘어뜨림. 한 자리만 맞혔을 때: 밀기만 (m/s)")]
        public float forkPush = 6.5f;
        public float forkLift = 2.2f;
        public float forkSinglePush = 3.5f;
        public float forkRecovery = 0.35f;
        public float forkCooldown = 16f;   // the kits' second version, N-중 (the skill pool's N-중1 had 20, plan 1-나 7)

        [Header("1-나 비숍 — 핀 (꿰어 묶기)")]
        [Tooltip("빛줄이 닿는 거리 (m, 6칸), 굵기 (m), 조준 도움 각도 (도)")]
        public float pinRange = 9f;
        public float pinRadius = 0.3f;
        public float pinAssist = 10f;
        [Tooltip("처음 맞은 적 뒤로 이 거리 안 (m)의 다른 적이나 벽 · 기둥에 꽂히면 묶인다")]
        public float pinBehind = 4f;
        [Tooltip("묶는 줄 길이 (m), 묶인 시간 (초)")]
        public float pinRest = 2f;
        public float pinSeconds = 5f;
        [Tooltip("줄이 1 m 늘어날 때마다 끌려가는 빠르기 (m/s), 그 최대 (m/s), 이만큼 넘게 늘어나면 끊어짐 (m)")]
        public float pinStiffness = 6f;
        public float pinPull = 6f;
        public float pinBreak = 3.5f;
        [Tooltip("뒤에 아무것도 없을 때 맞은 적이 휘청이는 시간 (초)")]
        public float pinMissStagger = 0.5f;
        public float pinRecovery = 0.3f;
        public float pinCooldown = 16f;   // the skill pool's B-중1 (was 8)

        [Header("1-나 룩 — 캐슬링 (자리 바꾸기)")]
        [Tooltip("팀원까지 거리 (m, 8칸), 조준 도움 각도 (도)")]
        public float castleRange = 12f;
        public float castleAssist = 15f;
        [Tooltip("팀원이 자기 스킬 키로 받을 시간 (초), 시험 더미가 스스로 받는 데 걸리는 시간 (초)")]
        public float castleWindow = 2f;
        public float castleDummyAnswer = 0.6f;
        [Tooltip("자리 바꾸는 비행 시간 (초), 호의 높이 (m), 서로 비켜 가는 옆 너비 (m)")]
        public float castleFlight = 0.6f;
        public float castleArc = 1.5f;
        public float castleSide = 0.6f;
        [Tooltip("변형 시험: 적과도 바꾼다 (동의 없음). 예고 (초) 동안 둘 사이에 선이 보이고, 끝에 적이 공중이거나 가려지면 실패")]
        public bool castleEnemies = false;
        public float castleEnemyWindup = 0.8f;
        public float castleEnemyStagger = 0.4f;
        public float castleCooldown = 12f;
        [Tooltip("팀원이 안 받았을 때 쿨타임 (초)")]
        public float castleRefusedCooldown = 4f;

        [Header("1-나 퀸 — 체크!")]
        [Tooltip("적까지 거리 (m, 8칸. 후보 문서 Q-기1: 9 → 12), 조준 도움 각도 (도)")]
        public float checkRange = 12f;
        public float checkAssist = 20f;
        [Tooltip("칸의 반경 (m): 체크 순간 적이 서 있던 자리. 이 시간 (초) 안에 벗어나지 않으면 맞는다")]
        public float checkSquare = 1.5f;
        public float checkSeconds = 1.5f;
        [Tooltip("맞으면: 퀸 반대쪽으로 미는 빠르기 · 위로 (m/s), 넘어뜨림")]
        public float checkPush = 7.5f;
        public float checkLift = 2.5f;
        [Tooltip("막기: 퀸과 그 적 사이, 줄에서 이 거리 안 (m)에 선 적 팀 기물이 대신 맞는다")]
        public float checkBlock = 0.6f;
        public float checkRecovery = 0.3f;
        public float checkCooldown = 8f;
        [Tooltip("후보 문서 Q-기1: 확정하는 순간 퀸이 적 쪽으로 미끄러지는 거리 (m), 시간 (초)")]
        public float checkLunge = 1.5f, checkLungeTime = 0.25f;
        [Tooltip("후보 문서 Q-기1: 칸이 터질 때 멈칫 (초), 퀸이 튕겨 물러나는 거리 (m)")]
        public float checkStop = 0.08f, checkBounce = 0.6f;
        [Tooltip("후보 문서 Q-기1: 적이 칸을 비켜 나가면 이 시간 (초) 안에 쿨 없이 한 번 더 걸 수 있다 (체크를 잇는다, 한 번만)")]
        public float checkAgainWindow = 2f;

        [Header("기획서 A 묶음 폰 — 터치 무브 · 자두브 (P5)")]
        [Tooltip("손을 내밀기까지 (초), 손이 닿는 거리 (m), 조준에서 좌우 각도 (도)")]
        public float touchWindup = 0.25f;
        public float touchReach = 1.5f;
        public float touchCone = 55f;
        [Tooltip("맞은 적이 멈출 수 없는 시간 (초)")]
        public float touchSeconds = 2f;
        [Tooltip("자두브: 건드린 팀원이 바로 선 뒤 스킬에 안 넘어지는 시간 (초, 기상 보호)")]
        public float touchGuard = 1f;
        public float touchRecovery = 0.25f;
        [Tooltip("쿨타임 (초), 아무도 못 건드렸을 때 쿨타임 (초)")]
        public float touchCooldown = 6f;
        public float touchMissCooldown = 2.5f;

        [Header("나이트 — 뒷발차기 (3판의 초급, 11-24 KITS 6.13; 처음은 기획서 A 묶음 N4의 손 저림 판)")]
        [Tooltip("엉덩이 들썩 예고 (초); 나이트가 향한 쪽의 뒤로 닿는 거리 (m) · 부채꼴 (°, 전체)")]
        public float kickWindup = 0.2f, kickReach = 2.5f, kickCone = 90f;
        [Tooltip("맞은 적이 뒤로 날아가는 거리 (m) · 꽈당 (초)")]
        public float kickThrow = 3f, kickKnockHold = 0.6f;
        [Tooltip("나이트가 반동으로 앞으로 더 튀는 거리 (m, 맞히든 못 맞히든; 낭떠러지 앞에서 멈춤) · 튀어 오르는 빠르기 (m/s); 들썩일 때 엉덩이가 뜨는 빠르기 (m/s) · 찰 때 두 발이 뒤로 뻗는 빠르기 (m/s)")]
        public float kickBounce = 2f, kickHop = 2.5f, kickBob = 1.6f, kickLegs = 7f;
        [Tooltip("찬 뒤 (초, 내려서기까지 더 기다림); 쿨 (초)")]
        public float kickRecovery = 0.3f, kickCooldown = 5f;
        [Tooltip("옛 판의 손 저림 (초): 지금의 뒷발차기는 쓰지 않는다 (손 저림 상태와 그 표시는 남아 있다)")]
        public float kickNumb = 3f;

        [Header("기획서 A 묶음 비숍 — 반대색 비숍 (B1)")]
        public float ghostWindup = 0.15f;
        [Tooltip("적의 몸과 스킬이 통과하는 시간 (초)")]
        public float ghostSeconds = 3f;
        [Tooltip("풀릴 때 이 거리 (m) 안에 겹쳐 있던 적과 서로 튕기는 빠르기 (m/s)")]
        public float ghostPopRadius = 0.7f;
        public float ghostPop = 4f;
        public float ghostRecovery = 0.1f;
        public float ghostCooldown = 12f;

        [Header("기획서 A 묶음 룩 — 뒤에서 밀기 (R1)")]
        [Tooltip("바로 앞 기물까지 거리 (m), 조준에서 좌우 각도 (도)")]
        public float pushReach = 1.8f;
        public float pushCone = 50f;
        [Tooltip("받치는 예고 (초). 이 사이에 점프하거나 멀어지면 빠진다")]
        public float pushWindup = 0.5f;
        [Tooltip("쏘는 거리 (m, 여덟 걸음쯤), 그 거리를 나는 시간 (초), 호의 높이 (m)")]
        public float pushDistance = 6f;
        public float pushFlight = 0.55f;
        public float pushArc = 0.5f;
        [Tooltip("날아가는 길에 있던 적을 옆으로 미는 빠르기 (m/s)")]
        public float pushBump = 4f;
        [Tooltip("켜면 벽 앞에서 멈추지 않고 끝까지 쏜다 (벽에 부딪힌다). 틈 앞에서는 늘 멈춘다")]
        public bool pushIntoWalls = false;
        public float pushRecovery = 0.3f;
        [Tooltip("쿨타임 (초), 아무도 못 쐈을 때 쿨타임 (초)")]
        public float pushCooldown = 9f;
        public float pushMissCooldown = 3f;

        [Header("기획서 A 묶음 퀸 — 두 마리 토끼 (Q4)")]
        [Tooltip("두 적까지 거리 (m), 조준에서 좌우 각도 (도), 두 선이 보이는 예고 (초)")]
        public float hareRange = 8f;
        public float hareCone = 40f;
        public float hareWindup = 0.45f;
        [Tooltip("고무줄 길이 (m), 묶인 시간 (초)")]
        public float hareRest = 3f;
        public float hareSeconds = 4f;
        [Tooltip("줄이 1 m 늘어날 때마다 끌려가는 빠르기 (m/s), 그 최대 (m/s)")]
        public float hareStiffness = 7f;
        public float harePull = 7f;
        [Tooltip("줄이 이만큼 (m) 넘게 늘어나면 튕겨 서로에게 날아간다: 빠르기 (m/s), 휘청 (초), 다음 튕김까지 (초)")]
        public float hareSnap = 1f;
        public float hareSnapPush = 5f;
        public float hareSnapStagger = 0.4f;
        public float hareSnapEvery = 1.2f;
        public float hareRecovery = 0.3f;
        [Tooltip("쿨타임 (초), 둘을 못 묶었을 때 쿨타임 (초)")]
        public float hareCooldown = 9f;
        public float hareMissCooldown = 3f;

        // The kits by piece, the basic row (Docs/Skills/PAWN_RUSH_SKILL_KITS.md §6; RagdollPawn.KitSkills.cs).
        [Header("기물별 한 벌 · 기본기 — 나이트 ㄱ자 도약 (10-07 첫 모양의 수치)")]
        [Tooltip("뒷발로 서는 준비 (초). 공중에서 쓰면 준비 없이 바로 뛴다")]
        public float leapWindup = 0.15f;
        [Tooltip("도약 높이 (m), 거리 (m)")]
        public float leapHeight = 1.6f;
        public float leapDistance = 4.5f;
        [Tooltip("래그돌이 공중에서 잃는 만큼 보태는 값: 위로, 앞으로 (10-07에 잰 값)")]
        public float leapLift = 1.03f;
        public float leapCarry = 1.07f;
        [Tooltip("공중에서 한 번 더 누르기: 뜬 뒤 이만큼 (초) 지나야 됨, 꺾을 수 있는 최대 각도 (도), 새로 차고 나가는 빠르기 (m/s), 다시 뜨는 빠르기 (m/s)")]
        public float leapTurnAfter = 0.2f;
        public float leapTurnMax = 90f;
        public float leapTurnSpeed = 6.2f;
        public float leapTurnLift = 4f;
        [Tooltip("머리 밟기: 발이 머리에서 이만큼 (m) 안, 밟힌 적 휘청 (초), 다시 튀어 오르는 빠르기 (m/s)")]
        public float leapStompReach = 0.45f;
        public float leapStompStagger = 0.4f;
        public float leapStompBounce = 4f;
        [Tooltip("이만큼 (초) 지나도 못 내려오면 (낭떠러지로 뜀) 스킬은 끝난다")]
        public float leapLongest = 3f;
        [Tooltip("착지 후딜 (초), 쿨타임 (초)")]
        public float leapRecovery = 0.35f;
        public float leapCooldown = 6f;   // the kits' second version, N-초 (was 7)
        [Tooltip("후보 문서 N-기1: 머리를 밟을 때 멈칫 (초)")]
        public float leapStompStop = 0.08f;
        [Tooltip("후보 문서 N-기1: 착지 구르기 - 내려오다 땅에 닿기 이만큼 (초) 전부터, 닿은 뒤 이만큼 (초)까지 점프를 누르면 후딜 없이 구른다")]
        public float leapRollEarly = 0.15f, leapRollLate = 0.12f;
        [Tooltip("착지 구르기 거리 (m), 빠르기 (m/s). 앞에 바닥이 없으면 그만큼 짧게")]
        public float leapRollDistance = 2f, leapRollSpeed = 7f;
        [Tooltip("후보 문서 N-기1: 착지할 곳 아래 이 깊이 (m) 안에 바닥이 없으면 '블런더'")]
        public float leapBlunderDepth = 6f;

        [Header("기물별 한 벌 · 기본기 — 비숍 피앙케토")]
        [Tooltip("자리를 잡자마자의 사거리 (m), 다 겨눴을 때의 사거리 (m), 다 겨누는 데 걸리는 시간 (초)")]
        public float fianNear = 8f;
        public float fianFar = 25f;
        public float fianCharge = 1f;
        [Tooltip("이만큼 (초) 넘게 안 쏘면 자리에서 일어난다 (쿨타임 없음)")]
        public float fianHold = 5f;
        [Tooltip("조준 보정: 위에서 본 각도 (도), 그 적이 위아래로 이만큼 (m) 안이면 줄이 그 적에게 곧게 간다 (계단 위아래). 줄의 굵기 (m: 허리가 줄에서 이만큼 안이면 맞음)")]
        public float fianAssist = 6f;
        public float fianTall = 8f;
        public float fianRadius = 0.5f;
        [Tooltip("켜면 팀원도 줄을 막는다 (체스의 비숍은 자기 편 말에 막힌다)")]
        public bool fianAlliesBlock = true;
        [Tooltip("맞은 적의 달리기 빠르기 (배, 전력질주도 안 됨), 그 시간 (초)")]
        public float fianSlow = 0.6f;
        public float fianSlowSeconds = 2f;
        [Tooltip("쏜 뒤 후딜 (초), 쿨타임 (초)")]
        public float fianRecovery = 0.25f;
        public float fianCooldown = 6f;

        [Header("기물별 한 벌 · 기본기 — 킹 왕의 한 걸음")]
        [Tooltip("준비 (초), 걸음 빠르기 (m/s), 거리 (m, 한 칸), 후딜 (초)")]
        public float stepWindup = 0.05f;
        public float stepSpeed = 7.5f;
        public float stepDistance = 1.5f;
        public float stepRecovery = 0.15f;
        [Tooltip("쿨타임 (초), 공중에서 쓰면 더해지는 쿨 (초), 잡힌 손을 뿌리치거나 넘어진 채 쓰면 더해지는 쿨 (초)")]
        public float stepCooldown = 4f;
        public float stepAirExtra = 1f;
        public float stepDownExtra = 1.5f;
        [Tooltip("넘어진 채 쓰기: 넘어지고 이만큼 (초) 뒤부터, 일어난 뒤 기상 보호 (초)")]
        public float stepDownAfter = 0.35f;
        public float stepGuard = 1.1f;
        [Tooltip("뿌리친 손이 다시 잡기까지 (초)")]
        public float stepShakeOff = 0.8f;
        [Tooltip("후보 문서 K-기1: 디딜 때 '쿵' 멈칫 (초); 걸음이 적에 닿으면 그 적을 미는 거리 (m, 킹은 그 자리에 섬)")]
        public float stepStompStop = 0.05f, stepShove = 3f;
        [Tooltip("후보 문서 K-기1: 걸음이 끝나고 이 시간 (초) 안의 점프 · 다이빙은 걸음 쪽으로 이만큼 (m/s) 더 나감")]
        public float stepChainWindow = 0.3f, stepChainBoost = 3f;
        [Tooltip("후보 문서 K-기1: 넘어진 채 쓰면 이동 키 쪽으로 굴러 일어나는 빠르기 (m/s)")]
        public float stepRollSpeed = 3.5f;

        [Header("기물별 한 벌 · 기본기 — 룩 캐슬링의 덤 (킹과 룩이 바꿀 때)")]
        [Tooltip("킹과 룩이 자리를 바꾸면 내려앉은 뒤 둘 다 이만큼 (초) 넘어지지 않는다 (기상 보호와 같은 효과)")]
        public float castleRoyalGuard = 2f;

        [Header("손맛 공통 장치 (후보 문서 1.3의 2 · 4 · 6 · 8번, 11-20. 5번 맞히면 쿨 돌려받기는 뺐다)")]
        [Tooltip("끄면 아래 장치가 모두 꺼진다 (켜고 끄며 비교). 스킬 시험 창의 '손맛 장치' 버튼과 같다")]
        public bool feel = true;
        [Tooltip("멈칫 (초): 약한 CC (밀침 · 휘청 · 발 무거움) · 하드 CC (넘어뜨림) · 궁극기. 맞힌 기물과 맞은 기물의 화면에서만")]
        public float feelStopWeak = 0.06f, feelStopHard = 0.10f, feelStopUltimate = 0.15f;
        [Tooltip("싼 기물이 비싼 적을 맞히면 값 차이 1점마다 더 멈칫 (초; 폰 1 · 나이트 3 · 비숍 3 · 룩 5 · 퀸 9, 킹은 뺌), 멈칫의 상한 (초)")]
        public float feelStopPerValue = 0.01f, feelStopMax = 0.20f;
        [Tooltip("한 번에 여럿을 맞히면 하나 더마다 더 멈칫 (초, 셋까지)")]
        public float feelStopPerExtra = 0.02f;
        [Tooltip("이 시간 안에 또 맞히면 멈칫이 절반 (초)")]
        public float feelStopRepeat = 0.3f;
        [Tooltip("반동: 쏘는 스킬(피앙케토 · 체크!)이 쏜 기물을 뒤로 미는 거리 (m)")]
        public float feelKickShot = 0.4f;
        [Tooltip("반동: 몸으로 맞힌 폰이 되튀는 거리 (m). 나이트는 원래 머리를 밟고 위로 튄다")]
        public float feelKickBounce = 0.5f;
        [Tooltip("반동: 적에게 가던 몸 스킬(폰의 두 번째 걸음)이 헛치면 가던 쪽으로 더 쏠리는 거리 (m)")]
        public float feelKickMiss = 1f;
        [Tooltip("반동이 걸리는 시간 (초, 처음이 빠르고 점점 멎는다), 가장자리 몇 m 앞에서 멈추는지")]
        public float feelKickTime = 0.15f, feelKickEdge = 0.3f;
        [Tooltip("미리 누르기: 쿨이 끝나기 이만큼 안에, 또는 휘청이는 중에 누른 키는 쓸 수 있게 되는 첫 순간에 나간다 (초)")]
        public float feelBuffer = 0.4f;
        [Tooltip("미리 누르기: 넘어져 있거나 일어나는 중에 누른 키를 기다려 주는 시간 (초)")]
        public float feelBufferDown = 2f;

        [Header("후보 문서 1안 · 폰 첫 두 걸음 (꺾기, P-기1)")]
        [Tooltip("첫 걸음 뒤 둘째 걸음을 받는 시간 (초), 이동 키로 꺾는 최대 각도 (도), 한 걸음만 쓰면 쿨 (초). 거리 · 빠르기 · 밀기는 위의 폰 첫 두 걸음 수치")]
        public float steerLinkMax = 0.5f, steerTurn = 45f, steerOneStepCooldown = 3f;

        [Header("후보 문서 1안 · 비숍 긴 대각선 저격 (B-중7)")]
        [Tooltip("줄 길이: 모으기 전 (m), 다 모으면 (m), 다 모으는 시간 (초)")]
        public float snipeNear = 10f, snipeFar = 30f, snipeCharge = 1f;
        [Tooltip("이만큼 (초) 안 쏘면 스스로 일어남 (모으는 중이면 쏨)")]
        public float snipeHold = 5f;
        [Tooltip("조준 도움 각도 (도, 위에서 봄), 위아래로 노릴 수 있는 높이 (m), 줄의 반지름 (m)")]
        public float snipeAssist = 6f, snipeTall = 8f, snipeRadius = 0.45f;
        [Tooltip("멀수록 세다: 이 거리 (m) 안은 휘청, 이 거리 (m)까지는 넘어짐, 그 너머는 넘어지며 날아감")]
        public float snipeStaggerUpTo = 12f, snipeKnockUpTo = 22f;
        [Tooltip("휘청 (초); 넘어뜨릴 때 미는 빠르기 · 위로 (m/s); 멀리서 날릴 때 미는 빠르기 · 위로 (m/s, 약 2 m)")]
        public float snipeStagger = 0.4f, snipePush = 4.5f, snipeLift = 1.5f, snipeFlyPush = 7f, snipeFlyLift = 3.5f;
        [Tooltip("쏜 반동: 비숍이 뒤로 미끄러지는 거리 (m), 시간 (초), 그 뒤 엉덩방아 (초, 못 움직임). 중급기라 가장자리에서 안 멈춘다")]
        public float snipeRecoil = 2f, snipeRecoilTime = 0.3f, snipeSit = 0.4f;
        [Tooltip("모은 지 이만큼 (초)부터 표적 발밑에 빛점이 보인다 (표적에게 알림)")]
        public float snipeWarnAfter = 0.6f;
        public float snipeCooldown = 18f;
        [Tooltip("팀원이 줄을 막는다")]
        public bool snipeAlliesBlock = true;

        [Header("후보 문서 1안 · 룩 뒤에서 잡기 (R-중2, 사슬 견인의 고침. 사거리 · 조준 · 휘청은 위의 룩 수치)")]
        [Tooltip("끌어오는 빠르기 (m/s, 멀수록 오래 걸림), 끌려온 적이 내려서는 거리 (m, 룩 앞. 가까워서 우클릭으로 바로 붙잡힘)")]
        public float behindPullSpeed = 12f, behindFront = 0.9f;
        [Tooltip("룩이 끌려갈 때: 무거운 적 앞 몇 m에서, 벽 · 턱 몇 m 앞에서 멈추는지")]
        public float behindHeavyGap = 0.9f, behindWallGap = 0.5f;
        [Tooltip("걸린 뒤 좌클릭을 누르고 있으면 감는 빠르기 배수 (기획은 마우스 휠인데 휠은 네트워크로 안 가서)")]
        public float behindReel = 1.8f;
        [Tooltip("끌려가는 적이 이만큼 좌클릭하면 사슬을 털어낸다 (절반만 끌려옴)")]
        public int behindShake = 3;
        public float behindCooldown = 16f;

        [Header("후보 문서 1안 · 킹 왕의 부름 (K-중1, 지금 왕의 부름의 고침. 목록 · 대답 시간 · 오는 길은 위의 킹 수치)")]
        [Tooltip("불린 팀원이 내려서는 자리: 킹 앞 이 거리 (m, 킹이 부를 때 보던 쪽). 좌우 간격은 kingCallSpread")]
        public float summonFront = 1.5f;
        [Tooltip("부를 때 나팔 반동으로 킹이 물러나는 거리 (m)")]
        public float summonRecoil = 0.5f;
        [Tooltip("팀원이 내려서는 순간 둘레 이 반경 (m)의 적이 밀리는 빠르기 (m/s, 넘어지지 않음)")]
        public float summonPushRadius = 2f, summonShove = 4f;
        [Tooltip("내려선 뒤 이 시간 (초) 안에 키를 한 번 더 누르면 킹과 내려선 팀원이 함께 이만큼 (m) 밀고 나감, 걸리는 시간 (초)")]
        public float summonPushWindow = 0.6f, summonPushDistance = 3f, summonPushTime = 0.45f;
        public float summonCooldown = 20f;

        [Header("후보 문서 3안 기본기 · 비숍 옆구리 사격 (B-기6)")]
        [Tooltip("빛줄기 길이 (m), 조준 도움 (도), 위아래 (m), 반지름 (m); 키를 누르고 나가기까지 (초)")]
        public float flankRange = 12f, flankAssist = 5f, flankTall = 3f, flankRadius = 0.4f, flankWindup = 0.15f;
        [Tooltip("맞은 적이 줄 방향으로 밀리는 거리 (m), 시간 (초); 비숍이 뒤로 밀리는 거리 (m, 가장자리에서 안 멈춤)")]
        public float flankPush = 2f, flankPushTime = 0.25f, flankRecoil = 0.4f;   // the kits' second version, B-초 (recoil was 1)
        [Tooltip("블런더: 이 빠르기 (m/s) 넘게 달리던 적을 그 달리는 쪽 이 각도 (도) 안으로 밀면 앞으로 밀어 준 것")]
        public float flankBlunderSpeed = 2f, flankBlunderAngle = 35f;
        [Tooltip("쏜 줄이 보이는 시간 (초), 쿨 (초)")]
        public float flankShow = 0.25f, flankCooldown = 6f;   // the kits' second version (was 7)

        [Header("후보 문서 3안 기본기 · 룩 넘어오는 캐슬링 (R-기2)")]
        [Tooltip("팀원을 찾는 거리 (m), 앞쪽 각도 (도), 팀원 너머 내려서는 거리 (m)")]
        public float overRange = 6f, overAngle = 75f, overBeyond = 1.5f;
        [Tooltip("웅크림 (초), 나는 빠르기 (m/s), 포물선 높이 (m)")]
        public float overCrouch = 0.15f, overSpeed = 9f, overArc = 1.3f;
        [Tooltip("내려선 둘레 이 반경 (m)의 적이 밀리는 빠르기 (m/s); 내려서는 순간 키를 누르면 이 반경 (m)까지 1.5배로")]
        public float overRadius = 2f, overShove = 4f, overBigRadius = 3f;
        [Tooltip("내려서는 순간의 창: 땅에 닿기 이만큼 (초) 전부터, 닿은 뒤 이만큼 (초)까지")]
        public float overPressEarly = 0.15f, overPressLate = 0.15f;
        [Tooltip("넘어간 팀원이 넘어질 일이 휘청이 되는 시간 (초), 후딜 (초), 쿨 (초)")]
        public float overGuard = 1.5f, overRecovery = 0.2f, overCooldown = 10f;

        [Header("후보 문서 3안 기본기 · 퀸 스콜라 찌르기 (Q-기2)")]
        [Tooltip("옆걸음: 거리 (m), 시간 (초), 조준에서 벌어지는 각도 (도, 비스듬히 앞옆); 첫 키부터 찌르기 키를 받는 시간 (초)")]
        public float scholarSide = 2.5f, scholarSideTime = 0.25f, scholarSideAngle = 60f, scholarWindow = 0.6f;
        [Tooltip("찌르기: 거리 (m), 빠르기 (m/s), 닿는 반지름 (m)")]
        public float scholarReach = 5f, scholarSpeed = 14f, scholarRadius = 0.5f;
        [Tooltip("적이 퀸을 마주 본다고 치는 각도 (도): 그러면 밀리기만 하고 퀸이 튕겨 휘청 (초), 튕기는 거리 (m), 미는 빠르기 (m/s)")]
        public float scholarFacing = 60f, scholarBlockedStagger = 0.6f, scholarBounce = 0.8f, scholarShove = 3f;
        [Tooltip("등 · 옆을 찔린 적: 앞으로 밀리는 거리 (m), 휘청 (초). 서 있었고 (이 빠르기 m/s 아래) 이 거리 (m) 안에 그 적의 팀원이 없으면 넘어짐 (미는 빠르기 · 위로 m/s)")]
        public float scholarPush = 3f, scholarStagger = 0.5f, scholarStillSpeed = 1.5f, scholarMateGap = 4f, scholarKnockPush = 5f, scholarKnockLift = 2f;
        [Tooltip("후딜 (초), 쿨 (초), 옆걸음만 쓴 쿨 (초)")]
        public float scholarRecovery = 0.25f, scholarCooldown = 9f, scholarStepCooldown = 4f;

        [Header("후보 문서 3안 중급기 · 폰 쫓아내기 (P-중4)")]
        [Tooltip("좌클릭 모으기: 이 시간 (초) 아래는 가장 짧게, 이 시간 (초)이면 가장 길게 찌르는 거리 (m), 쥔 채 이만큼 (초) 넘으면 저절로 찌름")]
        public float chaseChargeMin = 0.2f, chaseChargeMax = 0.8f, chaseNear = 3f, chaseFar = 5f, chaseHold = 2f;
        [Tooltip("찌르며 돌진하는 빠르기 (m/s), 창끝이 닿는 반지름 (m)")]
        public float chaseSpeed = 12f, chaseRadius = 0.5f;
        [Tooltip("맞은 적은 자기 값만큼 (m: 폰 1, 나이트 · 비숍 3, 킹 4, 룩 5, 퀸 9) 날아가고, 이 거리 (m)가 상한")]
        public float chaseMaxThrow = 6f;
        [Tooltip("이 값 이상의 적 (룩 · 퀸)은 넘어지며 날아간다: 미는 빠르기 · 위로 (m/s). 그 아래는 밀리기만")]
        public int chaseKnockValue = 5;
        public float chaseKnockPush = 8f, chaseKnockLift = 3.5f;
        [Tooltip("맞히면 폰이 반동으로 튕기는 거리 (m); 헛치면 앞으로 엎어지며 쏠리는 빠르기 (m/s)")]
        public float chaseBounce = 0.5f, chaseMissLurch = 2.5f;   // the kits' second version, P-중 (bounce was 0.8)
        [Tooltip("후딜 (초), 쿨 (초)")]
        public float chaseRecovery = 0.25f, chaseCooldown = 15f;

        [Header("후보 문서 3안 중급기 · 나이트 포크 (N-중1, 1-나 포크의 고침)")]
        [Tooltip("내릴 곳을 겨누는 거리 (m), 그 높이 차 (m), 나는 빠르기 (m/s, 멀수록 오래); 내려선 곳 이 반경 (m) 안의 적을 양발로 찬다")]
        public float forkAimRange = 9f, forkAimRise = 1.5f, forkLeapSpeed = 11f, forkKickRadius = 1.6f;
        [Tooltip("내리꽂는 순간 좌클릭: 땅에 닿기 이만큼 (초) 전부터, 날리는 거리 배수")]
        public float forkClickEarly = 0.15f, forkClickBoost = 1.5f;
        [Tooltip("둘 이상 맞히면 멈칫 (초)과 공중으로 다시 튀는 빠르기 (m/s); 한 명만이면 나이트가 기우뚱 (초); 헛치면 주저앉음 (초)")]
        public float forkDoubleStop = 0.1f, forkDoubleBounce = 5f, forkSingleWobble = 0.5f, forkMissSit = 0.6f;

        [Header("후보 문서 3안 중급기 · 비숍 핀 (B-중1, 1-나 핀의 고침)")]
        [Tooltip("좌클릭 모으기: 줄 길이 (m) 처음 · 다 모으면, 다 모으는 시간 (초); 쏜 반동 (m, 가장자리에서 안 멈춤)")]
        public float pinNear = 10f, pinFar = 18f, pinCharge = 0.6f, pinRecoil = 1f;
        [Tooltip("뒤 4 m 안에 그 적의 팀원: 이 시간 (초) 안에 꿰인 적이 이만큼 (m) 넘게 움직이면 뒤의 팀원이 넘어지며 날아감 (미는 빠르기 · 위로 m/s)")]
        public float pinThreatSeconds = 3f, pinThreatMove = 0.8f, pinThreatPush = 6f, pinThreatLift = 2.5f;
        [Tooltip("뒤에 벽 · 기둥: 거기에 꿰이는 시간 (초). 뒤가 비면: 발이 무거운 시간 (초)")]
        public float pinPostSeconds = 3f, pinSlowSeconds = 2f;
        [Tooltip("꿴 뒤 이 시간 (초) 안에 키를 한 번 더 누르면 줄을 타고 미끄러져 다가감 (최대 m, 적 앞 몇 m에서 멈춤)")]
        public float pinZipWindow = 3f, pinZipMax = 6f, pinZipGap = 0.8f;

        [Header("후보 문서 3안 중급기 · 퀸 연속 체크 (Q-중5)")]
        [Tooltip("첫 체크의 사거리 (m), 조준 도움 (도); 따라붙은 뒤 다음 체크가 닿는 거리 (m)")]
        public float seriesRange = 10f, seriesAssist = 20f, seriesFollowRange = 5f;
        [Tooltip("빨간 칸: 폭 (m), 길이 (m, 퀸 쪽으로 길쭉), 적에서 칸의 먼 끝까지 (m, 가장 가까운 출구)")]
        public float seriesWidth = 2f, seriesLength = 3.5f, seriesExit = 0.5f;
        [Tooltip("칸이 터지기까지 (초): 첫째 · 둘째 · 셋째")]
        public float seriesFuse1 = 0.9f, seriesFuse2 = 0.7f, seriesFuse3 = 0.5f;
        [Tooltip("비켜 나간 뒤 다음 체크 키를 받는 시간 (초); 퀸이 빈 칸으로 미끄러지는 빠르기 (m/s), 그 최대 거리 (m)")]
        public float seriesLink = 1f, seriesSlideSpeed = 12f, seriesSlideMax = 8f;
        [Tooltip("맞으면: 미는 빠르기 · 위로 (m/s, 넘어뜨림); 셋째가 맞으면 멈칫 (초)")]
        public float seriesPush = 7.5f, seriesLift = 2.5f, seriesFinalStop = 0.15f;
        [Tooltip("후딜 (초), 쿨 (초)")]
        public float seriesRecovery = 0.3f, seriesCooldown = 24f;   // the kits' second version, Q-중: the queen's 1.5x (was 18)

        [Header("후보 문서 2안 · 룩 뒷줄 한 수 (R-기5)")]
        [Tooltip("옆 · 뒤로 곧게 미끄러지는 거리 (m), 시간 (초, 처음이 빠르고 점점 멎음; 가장자리에서 안 멈춤); 닿은 적을 미는 거리 (m)")]
        public float rankSlide = 3.5f, rankSlideTime = 0.35f, rankShove = 3f;
        [Tooltip("후딜 (초), 쿨 (초)")]
        public float rankRecovery = 0.15f, rankCooldown = 6f;

        [Header("후보 문서 2안 · 룩 직선 돌파 (R-중1)")]
        [Tooltip("좌클릭 모으기: 바닥 줄 길이 (m) 처음 · 다 모으면, 다 모으는 시간 (초), 쥔 채 이만큼 (초) 넘으면 저절로 출발")]
        public float fileNear = 4f, fileFar = 9f, fileCharge = 1f, fileHold = 3f;
        [Tooltip("돌진 빠르기 (m/s), 부딪는 반지름 (m), 넘어뜨리는 적 수; 한 명 칠 때마다 더 나가는 거리 (m), 멈칫 (초)")]
        public float fileSpeed = 12f, fileRadius = 0.6f;
        public int fileMaxHits = 3;
        public float fileExtra = 1f, fileStop = 0.06f;
        [Tooltip("튕겨 넘어뜨림: 옆으로 · 앞으로 · 위로 미는 빠르기 (m/s); 벽에 박으면 룩 휘청 (초)")]
        public float fileSideways = 5f, fileForward = 2.5f, fileLift = 2f, fileWallStagger = 0.6f;
        public float fileCooldown = 16f;

        [Header("후보 문서 2안 · 킹 런 (K-중7)")]
        [Tooltip("걸음 수, 전체 시간 (초), 걸음 빠르기 (m/s); 박자: 앞 걸음 시작에서 이만큼 (초) 뒤가 딱 맞음, 이 차이 (초) 안이면 긴 걸음, 이 차이 (초) 안이면 보통")]
        public int runSteps = 5;
        public float runTime = 2.5f, runSpeed = 9f, runBeat = 0.45f, runBeatTight = 0.1f, runBeatLoose = 0.25f;
        [Tooltip("걸음 길이 (m): 박자 맞춤 · 보통 · 어긋남")]
        public float runLong = 2.2f, runStep = 1.8f, runShort = 1.4f;
        [Tooltip("다섯 걸음 뒤 숨 고르기 (초), 쿨 (초)")]
        public float runBreath = 0.5f, runCooldown = 18f;

        [Header("후보 문서 3안 궁극기 · 게이지 (X-판5의 시간 부분)")]
        [Tooltip("궁극기 게이지가 다 차는 시간 (초): 구성을 바꾸면 비어서 시작하고, 쓰면 다시 처음부터 (시험용 쿨이 켜져 있으면 그 값)")]
        public float ultGauge = 180f;

        [Header("후보 문서 3안 궁극기 · 폰 승격 (P-궁1)")]
        [Tooltip("마지막 한 칸: 앞으로 내딛는 거리 (m), 시간 (초); 끝줄에 닿는 순간 둘레 이 반경 (m)의 적을 미는 빠르기 (m/s), 멈칫 (초)")]
        public float promoteStep = 3f, promoteStepTime = 0.3f, promoteShoveRadius = 3f, promoteShove = 5f, promoteStop = 0.15f;
        [Tooltip("퀸으로 있는 시간 (초), 끝나면 원래 기물로")]
        public float promoteSeconds = 15f;

        [Header("후보 문서 3안 궁극기 · 나이트 스머더드 메이트 (N-궁1)")]
        [Tooltip("조건: 이 거리 (m) 안의 적 하나 둘레 이 반경 (m)에 그 적의 팀원이 둘 이상")]
        public float smotherRange = 18f, smotherCluster = 2.5f;
        [Tooltip("솟아 떨어지는 시간 (초), 높이 (m); 떨어지며 이동 키로 쫓는 거리 (m), 빠르기 (m/s)")]
        public float smotherFlight = 1.3f, smotherHeight = 6f, smotherChase = 3f, smotherChaseSpeed = 5f;
        [Tooltip("가운데 적에게서 이 거리 (m) 안에 떨어지면: 가운데 납작 (초), 둘레 팀원들은 날아감 (미는 빠르기 · 위로 m/s), 나이트는 다시 튐 (m/s)")]
        public float smotherHit = 1.8f, smotherSquash = 2.5f, smotherPush = 7f, smotherLift = 3f, smotherBounce = 7f;   // the kits' second version: squash 2.5 (was 3)
        [Tooltip("닿기 직전 좌클릭: 땅에 닿기 이만큼 (초) 전부터, 납작 더하기 (초), 멈칫 (초)")]
        public float smotherClickEarly = 0.15f, smotherClickBonus = 0.5f, smotherClickStop = 0.15f;   // the kits' second version: +0.5 (was +1)
        public float smotherRecovery = 0.3f;

        [Header("후보 문서 3안 궁극기 · 비숍 긴 대각선 (B-궁1, 검토 칸의 체스 안: 줄이 남아 꿴다)")]
        [Tooltip("줄 길이 (m, 벽에서 멈춤, 사람은 뚫음), 터지기까지 (초), 줄이 남는 시간 (초), 줄의 반지름 (m), 꿰인 적이 발이 박히는 시간 (초), 비숍 반동 (m)")]
        public float diagRange = 60f, diagWarn = 1.5f, diagSeconds = 8f, diagRadius = 0.6f, diagNail = 1.5f, diagRecoil = 1f;   // the kits' second version: nailed 1.5 s (was 2.5)

        [Header("후보 문서 3안 궁극기 · 룩 활발한 룩 (R-궁6, 전차)")]
        [Tooltip("전차인 시간 (초), 빠르기 (m/s), S로 한 번 멈추는 시간 (초), 벽에 박으면 휘청 (초)")]
        public float chariotSeconds = 10f, chariotSpeed = 6f, chariotStop = 1f, chariotWallStagger = 1f;
        [Tooltip("부딪힌 적: 닿는 반지름 (m), 옆으로 · 앞으로 · 위로 튕기는 빠르기 (m/s)")]
        public float chariotRadius = 0.6f, chariotSideways = 5f, chariotForward = 3f, chariotLift = 2f;

        [Header("후보 문서 3안 궁극기 · 퀸 퀸 희생 (Q-궁1)")]
        [Tooltip("떨어질 곳을 찍는 거리 (m), 그 높이 차 (m); 날아가는 시간 (초), 높이 (m); 나는 동안 이동 키로 옮기는 거리 (m), 빠르기 (m/s)")]
        public float sacRange = 12f, sacRise = 3f, sacFlight = 1.2f, sacHeight = 3f, sacChase = 3f, sacChaseSpeed = 5f;
        [Tooltip("터지는 반경 (m), 미는 빠르기 · 위로 (m/s), 멈칫 (초); 잡혀 돌아가기 전 결과를 보여 주는 시간 (초)")]
        public float sacRadius = 9f, sacPush = 9f, sacLift = 4f, sacStop = 0.15f, sacShow = 0.8f;
        [Tooltip("이만큼 이상 날리면 '탁월한 수 !!'")]
        public int sacBrilliant = 4;

        [Header("후보 문서 3안 궁극기 · 킹 행진 (K-궁1)")]
        [Tooltip("행진 시간 (초); 넘어지지 않는 팀원의 반경 (m); 적이 못 들어오는 반경 (m)")]
        public float marchSeconds = 10f, marchGuard = 4f, marchKeep = 2f;
        [Tooltip("걷는 빠르기 배수: 둘레 팀원 없음 · 한 명 · 둘 이상")]
        public float marchAlone = 1.5f, marchOne = 1.5f, marchMany = 1.5f;   // the kits' second version: 1.5 always (was 1.3, 1.5, 1.7)
        [Tooltip("행진 걸음 (키 다시): 앞 이 거리 (m)의 적을 이만큼 (m) 밀어냄")]
        public float marchStepReach = 2.5f, marchStepShove = 2f;

        // ---- The kits' second version (Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6, "기물별 한 벌 2판"; RagdollPawn.KitTwo.cs).
        // The skills it shares with the plans above keep their numbers there, changed to this version's where it says so.

        [Header("기물별 한 벌 2판 · 몸이 바뀌는 상태 (가볍게 · 무겁게)")]
        [Tooltip("나이트에게 머리를 밟힌 적이 가벼운 시간 (초); 그동안 맞는 밀림과 날림의 배수")]
        public float lightSeconds = 3f, lightPush = 2f;
        [Tooltip("룩의 사슬에 끌려온 적이 무거운 시간 (초); 그동안 점프 높이의 배수")]
        public float heavySeconds = 2f, heavyJump = 0.6f;
        [Tooltip("머리 위에 튀는 글자 (+5, 체크 탈출)가 보이는 시간 (초)")]
        public float popSeconds = 1.2f;

        [Header("기물별 한 벌 2판 · 궁극기 팀 게이지 (체계 7.3 · 7.5, 11-21 팀 하나로)")]
        [Tooltip("켜면 궁극 칸(Q)의 스킬은 쿨 대신 팀 게이지로 나간다: 맵의 왕관, 시간, 팀원이 적의 스킬에 넘어짐으로 찬다 (끄면 3안의 3분 쿨). 시험용 쿨이 켜져 있으면 늘 가득")]
        public bool realGauge = true;
        [Tooltip("시간: 1초에 차는 양 (0.001 = 0.1%), 지는 팀 (넷째 주자가 뒤진 팀)의 배수")]
        public float gaugeTime = 0.001f, gaugeLosing = 2f;
        [Tooltip("팀원 누구든 왕관 하나를 주우면 차는 양, 주운 왕관이 다시 생기는 시간 (초), 왕관을 줍는 거리 (m)")]
        public float gaugeCrown = 0.04f, crownRespawn = 30f, crownReach = 0.9f;
        [Tooltip("팀원이 적의 스킬에 넘어지거나 납작해질 때마다 차는 양; 한 사람이 이 시간 (초) 안에 이만큼까지")]
        public float gaugeKnock = 0.015f, gaugeKnockWindow = 10f, gaugeKnockCap = 0.06f;
        [Tooltip("예고 중에 넘어져 끊긴 궁극기가 남기는 게이지")]
        public float gaugeCutKeep = 0.5f;
        [Tooltip("상급기 후보가 된 2판 처음의 궁극기 여섯 (와 전차)을 궁극 칸 밖에 넣었을 때의 쿨 (초)")]
        public float highUltCooldown = 60f;

        [Header("기물별 한 벌 2판 · 궁극기 (KITS 6장의 궁극 칸)")]
        [Tooltip("예고 (초): 승격 · 킹 행진 · 7번째 줄 (모두에게 알림)")]
        public float ultWarn = 1f;
        [Tooltip("스머더드 메이트: 둘레 이 반경 (m)의 적이 날아감")]
        public float smotherRound = 4f;
        [Tooltip("긴 대각선: 한 사람이 꿰이는 횟수")]
        public int diagNailMax = 2;
        [Tooltip("킹 행진: 행진 걸음 사이 (초)")]
        public float marchStepEvery = 0.9f;
        [Tooltip("7번째 줄: 벽 높이 · 두께 (m), 길 폭 (m, 옆 벽에서 멈춤), 룩 앞 거리 (m), 시간 (초), 가장 멀리 (m)")]
        public float rankHeight = 2.5f, rankThick = 0.5f, rankWidth = 8f, rankGap = 1.1f, rankSeconds = 8f, rankMax = 20f;
        [Tooltip("7번째 줄: 벽 앞의 적을 벽보다 이만큼 (m/s) 빠르게 밂; 좌클릭 모아 치기: 다 모으는 시간 (초), 튀어 나가는 거리 (m)")]
        public float rankPushOver = 1.5f, rankCharge = 0.6f, rankJump = 3f;

        [Header("세트 1안-a · 2안-a (KITS 6.9): 같은 스킬의 세트 수치와 새 셋")]
        [Tooltip("첫 두 걸음 (중급): 비스듬히 맞히면 넘어짐 (초), 쿨 (초, 한 걸음만이면 그만큼 비율로)")]
        public float stepMidKnock = 2f, stepMidCooldown = 8f;
        [Tooltip("긴 대각선 저격 (중급): 가장 멀리 (m), 쿨 (초)")]
        public float snipeMidFar = 20f, snipeMidCooldown = 12f;
        [Tooltip("성벽 돌진 (중급): 벽이 서 있는 시간 (초), 쿨 (초)")]
        public float wallMidSeconds = 3f, wallMidCooldown = 14f;
        [Tooltip("연속 체크 (1안-a · 2안-a), 왕의 부름 (1안-a)의 쿨 (초)")]
        public float seriesQuickCooldown = 12f, summonQuickCooldown = 16f;
        [Tooltip("도약 포크: 쿨 (초), 내린 자리에서 찰 적을 찾는 거리 (m)")]
        public float leapForkCooldown = 10f, leapForkReach = 2.2f;
        [Tooltip("통과한 폰: 둘째 걸음의 질주 거리 (m) · 빠르기 (m/s), 막은 적을 옆으로 미는 거리 (m)")]
        public float passedRun = 6f, passedSpeed = 10f, passedShove = 1.5f;
        [Tooltip("데리고 걷기: 같이 옮겨 오는 팀원을 찾는 거리 (m), 넘어지지 않는 시간 (초), 몇 명")]
        public float escortReach = 4f, escortGuard = 1f;
        public int escortCount = 2;

        [Header("궁극기 · 팀을 역전시키는 한 수 (11-21, 체계 7.4: ×1 값 → ×2 값, ×0.5는 ×1의 절반)")]
        [Tooltip("예고 (초): 모든 화면에 알림, 쓰는 사람이 넘어지면 끊기고 게이지 절반")]
        public float teamUltWarn = 2f;
        [Tooltip("앙파상 !!: 되돌리는 시간 창 (초) ×1 · ×2; 끌어오는 적의 수; 날아 돌아오는 빠르기 (m/s); 엎어지는 시간 (초)")]
        public float passantWindow1 = 20f, passantWindow2 = 40f;
        public int passantMax = 4;
        public float passantSpeed = 18f, passantKnock = 1.5f;
        [Header("궁극기 · 함께 쓰는 시전과 나이트 두 가지 (11-21, RagdollPawn.KnightUlts.cs, PawnRushSkillFx.Ult.cs)")]
        [Tooltip("패밀리 포크: 공중 시간 (초), 높이 (m), 처음 겨누는 거리 (m), 이동 키로 착지 칸을 옮기는 빠르기 (m/s), 뛴 자리에서 가장 멀리 (m), 박자 창: 내려오기 전 (초)")]
        public float famAir = 1.6f, famHigh = 9f, famAim = 24f, famSteer = 9f, famFar = 30f, famBeat = 0.22f;
        [Tooltip("패밀리 포크: 나이트 칸 한 칸 (m), 칸에 선 적을 잡는 반경 (m)과 박자를 맞추면 더 (m); 깔린 반경 (m)과 넘어짐 (초); 흔들리는 반경 (m)")]
        public float famSquare = 2.2f, famCatch = 1.5f, famCatchBeat = 0.6f, famStomp = 1.8f, famStompKnock = 1.5f, famSway = 7f;
        [Tooltip("패밀리 포크: 포크된 적을 뒤로 보내는 거리 (m, 박자를 맞추면 +5), 엎어짐 (초), 날아가는 시간 (초)과 높이 (m)")]
        public float famBack = 20f, famKnock = 2f, famThrowTime = 1.6f, famThrowTop = 9f;
        [Tooltip("나이트 투어: 밟는 수 ×1 · ×2; 다음 머리까지 (m); 한 번 건너뛰는 시간 (초); 납작 (초); 그 뒤 미끄러지는 거리 (m); 첫 머리를 겨눌 수 있는 거리 (m); 마지막 도약: 적 선두 앞 (m), 가장 멀리 (m), 적이 없을 때 (m)")]
        public float ultTourHops1 = 6f, ultTourHops2 = 8f, ultTourReach = 12f, ultTourHop = 0.42f, ultTourSquash = 2.5f, ultTourSlide = 4f,
                     ultTourStart = 22f, ultTourFinal = 10f, ultTourFinalMax = 30f, ultTourEmpty = 18f;
        [Tooltip("나이트 투어: 머리 위에서 다음을 고르는 시간 (초); 박자 창 (내려선 뒤 초 ~ 초); 박자를 맞추면 다음 머리가 더 납작 (초)")]
        public float ultTourWait = 0.8f, ultTourBeat0 = 0.3f, ultTourBeat1 = 0.55f, ultTourBeatSquash = 1f;
        [Header("궁극기 여섯 · 10~12초 동안 직접 몬다 (11-22, KITS 6.1~6.6, RagdollPawn.DriveUlts.cs)")]
        [Tooltip("3안-b세트: 퀸의 연속 체크 쿨 (초), 여덟 줄 쿨 (초): 3안-a의 1.5배를 푼 값")]
        public float seriesBCooldown = 16f, eightBCooldown = 40f;
        [Tooltip("판정: 이 궁극기에 맞은 적이 상대 팀의 이만큼이면 !! · ! · ★, 그 아래 하나라도 ?!, 없으면 ??")]
        public float driveBrilliant = 0.84f, driveGreat = 0.6f, driveBest = 0.3f;
        [Tooltip("나이트메어: 시간 (초, ×1.5 15초 · ×2 20초); 도약 거리 처음 · 한 번 밟은 뒤 · 두 번 넘게 이은 뒤 (m); 빨간 표식에 붙는 거리 (m); 착지점 위 하늘이 막혔는지 보는 높이 (m)")]
        public float nmSeconds = 10f, nmRange0 = 40f, nmRange1 = 60f, nmRange2 = 80f, nmSnap = 4f, nmSky = 25f;
        [Tooltip("나이트메어: 공중 시간 = 이만큼 + 100 m에 이만큼 (초); 높이 = 이만큼 + m마다 (m); 공중에서 이동 키로 고치는 빠르기 (m/s), 가장 멀리 (m); 표적을 따라가는 빠르기 (m/s), 내리기 전 고정 (초)")]
        public float nmAir = 0.85f, nmAirPer100 = 0.6f, nmHigh = 7f, nmHighPer = 0.14f, nmSteer = 7f, nmSteerMax = 7f, nmHome = 14f, nmLock = 0.5f;
        [Tooltip("나이트메어: 밟히는 반경 (m, 둘 넘게면 포크); 납작 (초); 그 뒤 튕겨 나가는 거리 (m); 밟은 머리 위에 서 있는 가장 긴 시간 (초)")]
        public float nmStomp = 3f, nmSquash = 2f, nmBounce = 15f, nmRide = 1.2f;
        [Tooltip("나이트메어 (R1038 ② 다듬기 2, 소드 파이트 — 0이면 폰 러쉬 그대로): 보는 방향에서 이 각도 안의 적에게도 붙음 (°); 붙은 적의 달리기를 앞질러 착지점을 잡는 가장 먼 거리 (m); 고정 뒤 붙은 적은 밟히는 반경보다 이만큼 더 나가야 빠져나감 (m)")]
        public float nmAssist = 0f, nmLead = 0f, nmCatch = 0f;
        [Tooltip("나이트메어 (R1038 ② 다듬기 2, 소드 파이트): 적에게 붙은 도약은 이동 키로 착지점이 안 옮겨짐 (달리며 누르고 있던 키에 놓치지 않게)")]
        public bool nmHoldOn;
        [Tooltip("롱 다이애거널: 시간 (초); 발 수 (×1.5 넷, ×2 여섯); 모으는 시간 (초); 줄 길이 (m); 줄 반폭 (m)과 꺾일 때마다 더 (m); 위아래로 닿는 높이 (m)")]
        public float gdSeconds = 10f;
        public int gdShots = 3;
        public float gdCharge = 0.5f, gdLength = 300f, gdWidth = 1f, gdWiden = 0.5f, gdUpDown = 2.5f;
        [Tooltip("롱 다이애거널: 꿰인 적이 줄을 따라 끌려오는 거리 (m), 비숍 앞에 남기는 거리 (m), 끌려오는 시간 (초)과 높이 (m), 넘어짐 (초); 쏠 때 비숍이 밀리는 거리 (m)")]
        public float gdPull = 25f, gdKeep = 2.5f, gdPullTime = 0.7f, gdPullTop = 1.5f, gdKnock = 2f, gdRecoil = 0.6f;
        [Tooltip("승격: 질주 (초), 빠르기 (m/s), 꺾는 빠르기 (°/s), 앞길의 적을 튕기는 거리 (m)와 그 적과의 거리 (m); 퀸으로 뛰는 시간 (초), 앞으로 (m), 높이 (m)")]
        public float prRun = 3f, prSpeed = 25f, prTurn = 150f, prShove = 5f, prShoveReach = 1.8f, prLeap = 0.55f, prLeapAhead = 6f, prLeapTop = 4f;
        [Tooltip("승격: 내려선 둘레 (m), 날리는 거리 (m), 넘어짐 (초); 퀸의 시간 (초, ×1.5 13.5 · ×2 18), 돌진 수 (×1.5 여섯, ×2 여덟), 예고 (초), 거리 (m), 걸리는 시간 (초), 사이 (초)")]
        public float prLand = 10f, prLandThrow = 12f, prLandKnock = 1f, prQueen = 9f;
        public int prDashes = 4;
        public float prWarn = 0.3f, prDash = 30f, prDashTime = 0.4f, prDashGap = 0.6f;
        [Tooltip("승격: 돌진이 닿는 반폭 (m), 날리는 거리 (m), 넘어짐 (초); 하나 맞힐 때마다 커지는 몫, 가장 크게; 퀸의 키 (m)")]
        public float prRadius = 2.2f, prDashThrow = 20f, prDashKnock = 2f, prGrow = 0.1f, prGrowMax = 1.5f, prTall = 6f;
        [Tooltip("룩앤롤: 시간 (초); 돌기둥 반지름 (m)과 길이 (m, 구르는 쪽을 가로질러); 빠르기 처음 · 가장 빠르게 · 가장 느리게 (m/s), 곧게 갈 때 다 붙는 시간 (초); 꺾는 빠르기 느릴 때 · 빠를 때 (°/s), 1°마다 잃는 빠르기 (m/s)")]
        public float rrSeconds = 10f, rrRadius = 1.5f, rrLength = 4.5f, rrSpeed0 = 15f, rrSpeed1 = 40f, rrSpeedMin = 10f, rrRamp = 3f, rrTurnSlow = 140f, rrTurnFast = 70f, rrTurnCost = 0.12f;
        [Tooltip("룩앤롤: 점프로 튀어 오르는 빠르기 (m/s), 떨어지는 빠르기 (m/s²); 적을 날리는 거리 (m), 넘어짐 (초); 스트라이크: 이 시간 (초) 안에 이만큼; 올라탄 우리 편을 앞으로 (m); 부순 바리케이드가 다시 서는 시간 (초)")]
        public float rrJumpUp = 14f, rrGravity = 28f, rrThrow = 25f, rrKnock = 2f, rrStrikeWindow = 0.6f, rrLift = 15f, rrRegrow = 4f;
        public int rrStrike = 4;
        [Tooltip("여왕 강림: 시간 (초); 내리꽂기 수 (×1.5 넷, ×2 여섯); 나는 높이 (m), 빠르기 (m/s), 가속 (m/s²), 높이를 맞추는 빠르기 (m/s); 솟는 시간 (초); 찍을 수 있는 거리 (m)")]
        public float qdSeconds = 10f;
        public int qdDives = 3;
        public float qdHigh = 20f, qdSpeed = 30f, qdAccel = 60f, qdClimb = 12f, qdRiseTime = 0.8f, qdReach = 60f;
        [Tooltip("여왕 강림: 내리꽂는 시간 = 그림자 (초); 둘레 (m)와 희생의 둘레 (m); 날리는 거리 (m), 넘어짐 (초); 끝에 내려서는 시간 (초); 희생 뒤 잡히기까지 (초)")]
        public float qdDiveTime = 1f, qdRadius = 8f, qdSacRadius = 16f, qdThrow = 25f, qdKnock = 2.5f, qdDownTime = 0.8f, qdTakenShow = 0.8f;
        /// <summary>R1030 ② (Sword Fight only, 0 = off as in Pawn Rush): her flight with weight - the brake when the keys let
        /// go (m/s², 0: qdAccel), the lean into her way and her speeding up (°), the hover's sway up and down (m), the rise's
        /// kick past her height before she settles (share of the rise).</summary>
        [Tooltip("여왕 강림(소드 파이트 전용, 0 = 끔): 키를 놓았을 때 서는 감속 (m/s², 0이면 가속과 같음); 나는 쪽으로 몸을 기울이는 각 (°); 떠 있을 때 위아래로 흔들리는 폭 (m); 솟을 때 높이를 넘었다 가라앉는 몫")]
        public float qdBrake, qdLean, qdBob, qdRiseKick;
        /// <summary>R1030 ② 다듬기 2 (Sword Fight only; a zone of width 0 = none, as in Pawn Rush): how long she stays down on
        /// the floor after a dive before she rises (s); where she may fly - the board (its flat rect, set every frame by the
        /// match or the skill bed) grown by a margin to fly round it, its corners rounded; off the board she keeps the board's
        /// height (qdZoneY), and a dive always comes down on the board.</summary>
        [Tooltip("여왕 강림(소드 파이트 전용): 내리꽂은 뒤 바닥에 머무는 시간 (초); 날 수 있는 구역 = 판 (경기가 매 프레임 넣음) + 둘레 여유 (m), 모서리 둥글기 (m); 판 밖에서는 판 높이로 남")]
        public float qdLandHold;
        public Rect qdZone;
        public float qdZoneY, qdZoneMargin, qdZoneRound;
        /// <summary>R1038 ② 다듬기 3 (사용자 12-09: "지금 여기서도 그려져서 경로가 꼬여 다른 기물들 궁극기도 여기 위에는 하지
        /// 않게 해"): the squares of Sword Fight's four rook statues (b2, g2, b7, g7), which no ultimate comes down on - the statue
        /// itself, in the middle of each (RagdollPawn.QdAtStatue). Set every frame by the match with qdZone; none in Pawn Rush.</summary>
        [System.NonSerialized] public Rect[] qdKeepOff;
        [Tooltip("킹 워크: 시간 (초); 충격파 수 (×1.5 넷, ×2 여섯); 빠르기 배율 처음 · 과반 뒤; 그려지는 크기 처음 · 과반 뒤; 카펫 길이 (m), 반폭 (m); 행렬의 사이 (m), 카펫으로 끌려오는 빠르기 (m/s), 제자리에서 이만큼 (m) 밀리면 떨어짐; 과반이 되는 행렬 수 (킹 빼고)")]
        public float kwSeconds = 12f;
        public int kwWaves = 3;
        public float kwSpeed = 1.8f, kwSpeedBig = 2.2f, kwGrow = 1.5f, kwGrowBig = 1.8f, kwCarpet = 100f, kwHalfWidth = 1.6f, kwGap = 2.5f, kwPullSpeed = 40f, kwFallOff = 3f;
        public int kwMajority = 3;
        [Tooltip("킹 워크: 앞길의 적을 비키게 하는 거리 (m, 크기만큼 더); 충격파의 예고 (초), 거리 (m), 반각 (°), 사이 (초), 날리는 거리 (m), 넘어짐 (초)")]
        public float kwKeep = 2f, kwWarn = 0.4f, kwWaveReach = 30f, kwWaveHalf = 35f, kwWaveGap = 1f, kwThrow = 15f, kwKnock = 2f;
        /// <summary>R1028 ② 다듬기 7 (Sword Fight only, 0 = off as in Pawn Rush; 사용자 "충격파나 가까이 갔을 때 입히는 피해를
        /// 입힐 때 상대 날아가는 게 ai 스러워"): whoever the wave throws flies limp, tumbling head over heels, its hips on an
        /// arc this high (m) over the higher end, landing where and when the carried throw would; whoever he shoves aside
        /// is jolted - the upper body thrown that way (m/s) and the drives bringing it back - besides the push itself.</summary>
        [Tooltip("킹 워크(소드 파이트 전용, 0 = 끔): 충격파에 맞은 상대가 힘이 빠진 채 굴러 날아가는 포물선 높이 (m); 앞길에서 밀린 상대의 윗몸이 젖혀지는 세기 (m/s)")]
        public float kwLimpTop, kwShoveJolt;
        /// <summary>2027-01-01 (R1028 ⑰, Sword Fight only; the user: the procession of teammates on): a rider is free - it steps
        /// off with its jump key (and is not pulled in again for a moment) or by starting a skill, is set down before its
        /// place would leave the board, and has no guard: a blow that floors it breaks it out of the train. Off (Pawn Rush): a
        /// rider rides to the end and nothing floors it.</summary>
        [Tooltip("킹 워크(소드 파이트 전용): 행렬에 탄 우리 편이 점프로 내릴 수 있고, 스킬을 쓰면 내리고, 맞으면 떨어지고, 판 밖으로는 끌려가지 않음. 폰 러시는 끔")]
        public bool kwFreeRide;
        /// <summary>R1033 성검 소환 (the bishop's in Sword Fight, RagdollPawn.HolyDescent.cs; Pawn Rush's test scene runs it on
        /// these, with no board): the stages' times, how he floats, how the chains hold, how the blow throws.</summary>
        [Tooltip("성검 소환: 떠오르는 시간 (초), 높이 (m); 사슬이 묶는 시간 (초), 묶일 때 들리는 높이 (m); 가운데로 끌려오는 시간 (초), 끌려올 때 뜨는 높이 (m), 칸 위에 붙잡혀 뜬 높이 (m); 성검이 내려오는 시간 (초, 끝의 내리꽂기 포함), 내리꽂기 (초); 꽂힌 뒤 (초), 내려서는 시간 (초)")]
        public float hdRise = 1f, hdLift = 2.4f, hdChain = 0.45f, hdCatchLift = 0.5f, hdDrag = 2.6f, hdDragArc = 0.6f, hdHoldUp = 0.15f,
                     hdDescend = 3.2f, hdPlunge = 0.22f, hdAfter = 3f, hdDown = 0.6f;   // (R1033 ② 다듬기 5: drag 1 → 2.6, after 0.9 → 3)
        [Tooltip("성검 소환: 날아가는 시간 (초), 포물선 높이 (m); 판 끝을 넘어 이만큼 (m, 판이 없으면 가운데에서); 넘어짐 (초); 판이 없을 때 가운데 = 앞 이만큼 (m), 묶는 거리 (m)")]
        public float hdThrowTime = 0.8f, hdThrowTop = 2.5f, hdPast = 20f, hdKnock = 2f, hdAhead = 8f, hdReach = 30f;
        /// <summary>2027-01-01 (R1033 ⑧, Sword Fight only; 0 = off: the chains take everyone on the board, as in Pawn Rush's test
        /// scene): the chains can be dodged. hdHole s before they go out a hole of ink opens under each enemy, where its run
        /// would have brought it by then (hdHoleLead of the way, at most hdHoleFar m), and stays there; only those within
        /// hdHoleR m of one are bound - whoever stands still or runs on straight is, whoever turns away or stops is not. With
        /// nobody bound no sword comes. hdShort: how far from the middle those come down whom the blow may not send off the
        /// board (ultOutShare), m.</summary>
        [Tooltip("성검 소환(소드 파이트 전용, 0 = 끔): 사슬이 나오기 이만큼 (초) 전에 적 발밑에 구멍이 열림; 구멍 반지름 (m); 달리던 쪽으로 앞서 열리는 몫, 가장 멀리 (m); 판 안에 떨어지는 적이 가운데에서 이만큼 (m)")]
        public float hdHole, hdHoleR, hdHoleLead = 1f, hdHoleFar = 4f, hdShort;
        /// <summary>JY-sword-rework (2026-12-06, Sword Fight's RushUlt): the bishop's, the rook's, the queen's and the king's
        /// throws land where they are thrown even with no floor there - off the board, the fall Sword Fight scores. Off (Pawn
        /// Rush): a throw with no floor at its end leaves its piece where it stood, as always.</summary>
        [Tooltip("소드 파이트 전용: 던질 곳에 바닥이 없어도 그곳으로 던짐 (판 밖으로 떨어뜨리기). 폰 러시는 끔")]
        public bool ultOffEdge;
        /// <summary>R1049 (Sword Fight only: its RushParams alone set it; Docs/Skills/SWORD_FIGHT_SKILL_PRIORITY_v0.1.md §4-2,
        /// D2 "궁극기끼리 서로 안 통함"): a piece driving its own ultimate - from its key to the end of the 0.6 s after its
        /// judgement (RagdollPawn.DriveUltRunning) - is no target of another's: not aimed at, shoved, bound, thrown or
        /// counted (RagdollPawn.UltSpared). Nothing is recorded for it, so an ultimate still running may take it once its
        /// own is over. Off (Pawn Rush): hit and cut, as always.</summary>
        [Tooltip("소드 파이트 전용: 궁극기를 쓰는 중인 기물은 다른 궁극기에 맞지 않음 (궁극기끼리 안 통함). 폰 러시는 끔")]
        public bool ultSparesUlts;
        /// <summary>R1049 (Sword Fight only; the same document §4-2, D4 "누운 적: 모든 궁극기가 맞힌다"): the king's wave, the
        /// rook's roll, the queen's dive and sacrifice and the knight's stomp take a piece that is knocked down too - one
        /// on the board that no other skill holds or flies, as the bishop's chains always did (RagdollPawn.UltDownOk) -
        /// thrown as far as a standing one, as a body from where it lies, and down as long from there. Off (Pawn Rush):
        /// standing pieces only, as always.</summary>
        [Tooltip("소드 파이트 전용: 킹 충격파 · 룩 구르기 · 퀸 내리꽂기/희생 · 나이트 밟기가 넘어져 있는 적도 맞힘. 폰 러시는 끔")]
        public bool ultHitsDowned;
        /// <summary>R1049 (Sword Fight only; the same document §3-1 U4, §4-2): a piece driving its ultimate is not floored by
        /// a hard bump with another piece's body - the walking king, the rolling rook and the hovering bishop too, and the
        /// queen and the knight outside their flights, each for its whole drive (RagdollPawn.UltBumpProof; it is still
        /// jostled, and the other piece's side of the bump is as it was). A fall - no floor under it, a floor or a wall it
        /// hits - is untouched. Off (Pawn Rush): as always.</summary>
        [Tooltip("소드 파이트 전용: 궁극기를 쓰는 중에는 몸끼리 세게 부딪혀도 넘어지지 않음 (바닥이 없어 떨어지는 것은 그대로). 폰 러시는 끔")]
        public bool ultNoBump;
        /// <summary>2027-01-01 (R1033 and every driven ultimate; the user: "궁극기 밸런스도 맞춰줘 … 특히 비숍은 너무 사기야 다
        /// 죽이잖아 아무리 궁극기여도 다 죽이면 안돼"; Sword Fight only: its RushParams alone set it): the most of the other team one
        /// ultimate may send off the board, as a share of that team (rounded up, at least one: 0.5 is two of four, two of
        /// three, one of two). Whoever it strikes after that is thrown and floored all the same but comes down on the board
        /// (RagdollPawn.UltLimit.cs). 0 (Pawn Rush): no limit.</summary>
        [Tooltip("소드 파이트 전용: 궁극기 한 번이 판 밖으로 보낼 수 있는 상대 팀의 몫 (0.5 = 넷 중 둘). 그 뒤로 맞은 적은 날아가되 판 안에 떨어짐. 0 = 제한 없음 (폰 러시)")]
        public float ultOutShare;
        /// <summary>R1030 체크메이트 일섬 (2027-01-01; the queen's in Sword Fight, RagdollPawn.CheckmateCut.cs; its board numbers are
        /// Sword Fight's, SwordFightMatch.RushParams).</summary>
        [Tooltip("체크메이트 일섬: 몸을 낮추는 시간 (초); 베는 횟수 (3까지); 세 번 겨누는 시간을 모두 합친 것 (좌클릭해야 베고, 다 쓰면 더 베지 않고 칼을 거둠), 예고, 베며 지나가는 시간 (초); 벨 길의 길이, 폭의 반 (m); 베인 적이 휘청이는 시간 (초); 칼을 거두기 전 정적 (초)")]
        public float cmStart = 0.9f;
        public int cmCuts = 3;
        public float cmAim = 9f, cmWarn = 0.3f, cmDash = 0.15f, cmLength = 8.75f, cmHalf = 1.25f, cmStagger = 0.25f, cmStill = 0.4f;
        [Tooltip("체크메이트 일섬: 칼자국이 하나, 둘, 셋인 적이 날아가는 거리 (m); 넘어짐 (초)")]
        public float cmThrow1 = 8.75f, cmThrow2 = 11.25f, cmThrow3 = 13.75f, cmKnock = 1.4f;
        [Tooltip("그리스 선물: 끌어오는 수 ×1 · ×2; 빛이 한 사람에게 가는 시간 (초); 끌려와 해롱 (초); 끌려오는 시간 (초); 비숍이 잡히기까지 (초)")]
        public float giftCount1 = 1f, giftCount2 = 3f, giftPer = 0.4f, giftDaze = 2f, giftFlight = 1.2f, giftTaken = 1.2f;
        [Tooltip("7번째 줄: 상대 1등 앞 거리 (m); 높이 · 두께 · 길 폭 (m); 서 있는 시간 ×1 · ×2 (초); 벽 앞의 적을 뒤로 미는 빠르기 (m/s)")]
        public float teamWallAhead = 5f, teamWallHeight = 3f, teamWallThick = 0.6f, teamWallWidth = 16f, teamWallStand1 = 4f, teamWallStand2 = 12f, teamWallBack = 1f;
        [Tooltip("퀸 희생: 둘레 ×1 · ×2 (m); 날리는 빠르기 · 위로 (m/s, 10 m쯤); 넘어짐 (초); 떨어지는 높이 (m)")]
        public float dropRadius1 = 10f, dropRadius2 = 20f, dropPush = 11f, dropLift = 5f, dropHold = 2.5f, dropHeight = 0.3f;
        [Tooltip("총동원: 불러오는 팀원 ×1 · ×2; 모인 팀이 넘어지지 않는 시간 (초); 모인 자리 둘레 밀기 (m); 1등 곁 거리 (m)")]
        public float callCount1 = 2f, callCount2 = 4f, callGuard = 5f, callShove = 3f, callSide = 1.5f;
        [Header("궁극기 연출 · !! 탁월한 수 (11-22, PawnRushSkillFx.Impact.cs)")]
        [Tooltip("시전자 화면에서 그 기물의 한 수(승격 · 포크 · 꼬챙이 · 7번째 줄 · 퀸 희생)를 슬로우로 보여 준다: 1 켬, 0이면 시전과 판정의 슬로우만")]
        public float ultSigSlow = 1f;
        [Header("지원 칸 · 선두만 G (11-22, KITS 6.1~6.5의 지원 줄 · 6.10, RagdollPawn.Support.cs)")]
        [Tooltip("구간의 길이 (m, 코스가 구간을 안 알려 줄 때: 시험 씬은 10 m); 꼴찌가 받는 시간 (초); 데려오는 거리 (m, 선두를 넘지 않음)")]
        public float supSection = 100f, supAnswer = 5f, supReach = 150f;
        [Tooltip("성공: 둘이 빨라지는 시간 (초)과 배율; 곁 (m)이면 함께 튀어 나가는 거리 (m); 팀 궁극 게이지 (몫)")]
        public float supBoost = 4f, supBoostScale = 1.4f, supNear = 4f, supDash = 12f, supGauge = 0.15f;
        [Tooltip("나이트 말 보내기: 휘파람 (초); 빈 말이 가는 빠르기 · 타고 오는 빠르기 (m/s); 점프로 뛰어넘는 거리 (m) · 높이 (m) · 시간 (초); F를 놓아도 버티는 시간 (초)")]
        public float supWhistle = 1f, supHorseGo = 60f, supHorseRide = 30f, supHorseJump = 10f, supHorseJumpTop = 4f, supHorseJumpTime = 0.45f, supGripGrace = 0.3f;
        [Tooltip("룩 도개교: 펼쳐지는 시간 (초); 바닥이 움직이는 빠르기 (m/s); 폭 (m); 선두가 밀려 떨어지는 거리 (m)")]
        public float supBridgeOpen = 1f, supBridgeSpeed = 35f, supBridgeWidth = 3f, supHoldSlip = 2.5f;
        [Tooltip("퀸 퀸의 줄: 꼴찌 위 높이 (m); 쏘는 시간 (초); 도르래까지 오르는 시간 (초); 미끄러지는 빠르기 (m/s); 줄을 끊는 거리 (m)")]
        public float supRopeHigh = 15f, supRopeShoot = 0.35f, supRopeLift = 0.45f, supRopeSpeed = 45f, supCutReach = 1.2f;
        [Tooltip("비숍 주교관 드론: 날아가는 빠르기 · 모는 빠르기 (m/s); 모는 시간 (초); 매달린 깊이 (m); 바닥 위 높이 가장 낮게 · 높게 (m); 선두 곁 (m)")]
        public float supDroneGo = 60f, supDroneDrive = 30f, supDroneTime = 6f, supDroneHang = 2.2f, supDroneLow = 1.5f, supDroneHigh = 25f, supDroneDrop = 6f;
        [Tooltip("폰 폰 사슬: 폰 사이 (m); 가장 많이; 솟는 시간 (초); 한 번 던지는 시간 (초) · 높이 (m); 좌우로 엇갈림 (m)")]
        public float supChainGap = 10f, supChainRise = 0.6f, supChainHop = 0.3f, supChainTop = 2.5f, supChainZig = 2f;
        public int supChainMax = 15;

        [Header("3판 (11-23, KITS 6.12: 사용자가 짠 스킬, 궁극 없음; RagdollPawn.SetThree.cs) · 모두 첫 시험값 · 11-24 6.13: 기물마다 등급이 다른 둘 (등급은 수치일 뿐)")]
        [Tooltip("초급의 밀림 (첫 두 걸음 · 뒷발차기 · 돌멩이 · 성수병)이 낭떠러지 앞에서 멈추는 거리 (m, 체계 문서의 안전 규칙); 한 번에 이만큼 (m) 넘게 꺼지면 낭떠러지; 맞고 이만큼 (초) 지나 다시 제 발로 서면 지킴이 끝남")]
        public float edgeGap = 0.3f, edgeDrop = 1f, edgeHold = 0.5f;
        [Tooltip("옛 첫 두 걸음의 밀림에도 위의 낭떠러지 지킴이를 건다 (스킬 연구의 안전 규칙). 보통 폰 러쉬는 main처럼 끈다 (PawnRushCourseSkills.SkillTest)")]
        public bool basicEdgeSafe = true;
        [Tooltip("폰 앙파상: 볼라스 거리 (m) · 빠르기 (m/s) · 굵기 (m); 끄는 시간 (초) · 적이 끌려오는 빠르기 (m/s); 폰이 반동으로 더 나가는 빠르기 (m/s) · 그동안의 빠르기 배율")]
        public float bolasRange = 12f, bolasSpeed = 25f, bolasRadius = 0.35f, bolasPull = 1f, bolasPullSpeed = 8f, bolasRecoil = 4f, bolasRecoilScale = 1.5f;
        [Tooltip("폰 앙파상: 뒷목 치기가 열리는 거리 (m) · 시간 (초); 기절 (초); 감길 때 비틀 (초); 놓치면 둘이 휘청 (초); 쿨 (초)")]
        public float bolasChopReach = 1.5f, bolasChopWindow = 0.5f, bolasStun = 1f, bolasTrip = 0.3f, bolasBump = 0.4f, bolasCooldown = 10f;
        [Tooltip("나이트 하이점프: 높이 (m); 공중 조종 (보통의 몫); 표시 거리 (m, 아래 둘레); 내리꽂는 시간 (초); 머리 딛고 튀는 높이 (m); 표적 없으면 내려오는 빠르기 (m/s)")]
        public float hopHeight = 3f, hopSteer = 0.15f, hopMarkReach = 10f, hopDiveTime = 0.3f, hopBounce = 1f, hopDropSpeed = 14f;
        [Tooltip("나이트 내려찍기: 밟힌 적이 엎어져 있는 시간 (초); 착지 뒤 (초); 쿨 (초)")]
        public float hopKnockHold = 1.5f, hopRecovery = 0.25f, hopCooldown = 9f;
        [Tooltip("비숍 성검 소환: 적 곁 대각선 거리 (m) · 높이 (m, 바닥 위); 날기까지 (초); 빠르기 (m/s); 쉬는 시간 (초); 맞으면 속박 (초); 닿는 거리 (m); 쿨 (초)")]
        public float swordSide = 5f, swordHigh = 1f, swordFuse = 1.5f, swordSpeed = 30f, swordRest = 0.4f, swordBind = 1f, swordReach = 0.7f, swordCooldown = 35f;
        [Tooltip("비숍 성검 소환: 몇 번")]
        public int swordRounds = 3;
        [Tooltip("비숍 돌멩이 (3판의 초급 후보): 떠오르는 높이 (m) · 떠 있는 시간 (초); 돌 지름 (m) · 빠르기 (m/s) · 거리 (m) · 떨어짐 (m/s²); 맞으면 튕겨 나가는 거리 (m) · 넘어짐 (초); 쿨 (초)")]
        public float stoneRise = 1.5f, stoneHover = 0.6f, stoneSize = 1.2f, stoneSpeed = 10f, stoneRange = 20f, stoneDrop = 1.5f, stonePush = 3f, stoneKnockHold = 1f, stoneCooldown = 6f;
        [Tooltip("비숍 성수병 (3판의 초급 후보): 깨지는 거리 (m) · 나는 시간 (초); 웅덩이 지름 (m) · 남는 시간 (초); 미끄러져 넘어짐 (초) · 미끄러져 나가는 거리 (m); 쿨 (초)")]
        public float waterRange = 8f, waterFlight = 0.5f, waterSize = 3f, waterSeconds = 4f, waterKnockHold = 1f, waterSlide = 3f, waterCooldown = 6f;
        [Tooltip("룩 룩앤롤 (3판의 상급): 구르는 시간 (초); 빠르기 처음 · 끝 (m/s); 꺾임 (°/초); 기둥 반지름 · 길이 (m); 핀 거리 (m) · 넘어짐 (초); 벽 어질 (초); 쿨 (초)")]
        public float rollSeconds = 2.5f, rollSpeed0 = 8f, rollSpeed1 = 18f, rollTurn = 30f, rollRadius = 0.9f, rollLength = 2.6f, rollThrow = 10f, rollKnock = 2f, rollDizzy = 0.5f, rollCooldown = 30f;
        [Tooltip("룩 룩앤롤 (3판의 상급): 일어서는 쿵 둘레 (m) · 미는 거리 (m) · 넘어짐 (초); 스트라이크 몇 명")]
        public float rollSlamRadius = 4f, rollSlamPush = 3f, rollSlamHold = 1f;
        public int rollStrike = 3;
        [Tooltip("룩 탑 가두기: 땅이 갈라지는 빠르기 (m/s) · 거리 (m) · 폭 (m); 갇힘 (초); 탑 지름 (m); 굴러 나와 넘어짐 (초) · 굴러 나가는 거리 (m); 쿨 (초)")]
        public float crackSpeed = 25f, crackRange = 20f, crackWidth = 1f, towerSeconds = 1.5f, towerWide = 1.6f, towerKnockHold = 1f, towerRollOut = 1.5f, towerCooldown = 14f;
        [Tooltip("퀸 여왕의 위상 (3판의 상급): 별 반지름 (m); 밝아지기까지 (초); 튕겨 내는 거리 (m) · 넘어짐 (초); 뒤 (초); 쿨 (초)")]
        public float starRadius = 8f, starFuse = 0.5f, starPush = 8f, starKnockHold = 2f, starRecovery = 0.25f, starCooldown = 30f;
        [Tooltip("퀸 연속 체크 (3판): 첫 표적 거리 (m) · 앞 반각 (°); 다음 표적 거리 (m); 표시 (초) · 날아드는 시간 (초); 다음을 기다리는 시간 (초); 날리는 거리 (m) · 셋째 (m); 넘어짐 (초); 쿨 (초, 마지막 체크 뒤)")]
        public float ccFirst = 12f, ccCone = 60f, ccNext = 8f, ccMark = 0.25f, ccFly = 0.25f, ccWait = 1f, ccPush = 4f, ccLast = 6f, ccKnockHold = 1.5f, ccCooldown = 14f;
        [Tooltip("퀸 연속 체크 (3판): 몇 번까지")]
        public int ccMax = 3;

        [Header("기물별 한 벌 2판 · 폰 첫 두 걸음의 앙파상 (P-초)")]
        [Tooltip("돌진 스킬로 이 거리 (m) 안을 지나친 적의 발밑에 고리가 이만큼 (초) 뜬다")]
        public float stepPassRange = 2f, stepPassWindow = 0.4f;
        [Tooltip("비스듬히 맞힌 걸음과 앙파상이 넘어뜨리는 시간 (초)")]
        public float stepKnockHold = 1.2f;

        [Header("기물별 한 벌 2판 · 폰 쫓아내기 (P-중)")]
        [Tooltip("룩 · 퀸이 넘어져 있는 시간 (초)")]
        public float chaseKnockHold = 2f;

        [Header("기물별 한 벌 2판 · 나이트 포크 (N-중): 내린 점 앞 좌우 두 자리 (ㄱ자)")]
        [Tooltip("내린 점에서 앞으로 (m), 옆으로 (m): 두 자리가 ㄱ자로 2.5 m쯤 떨어진다; 한 자리의 반경 (m)")]
        public float forkSpotAhead = 2.25f, forkSpotSide = 1.1f, forkSpotRadius = 1.1f;
        [Tooltip("둘이 다 맞으면 넘어져 있는 시간 (초)")]
        public float forkKnockHold = 2f;

        [Header("기물별 한 벌 2판 · 비숍 옆구리 사격 (B-초)")]
        [Tooltip("맞은 적의 발이 무거운 시간 (초)과 빠르기 배수")]
        public float flankSlowSeconds = 1.5f, flankSlow = 0.7f;

        [Header("기물별 한 벌 2판 · 비숍 긴 대각선 저격 (B-상, 상급 수치)")]
        [Tooltip("넘어짐 (초): 12~22 m, 22 m 너머 (날아감). 두 저격이 같이 쓴다")]
        public float snipeKnockHold = 2f, snipeFlyHold = 2.5f;
        [Tooltip("상급 저격의 쿨 (초)")]
        public float snipeHighCooldown = 40f;

        [Header("기물별 한 벌 2판 · 룩 뒤에서 잡기 (R-중): 휠로 감기")]
        [Tooltip("휠 한 칸이 빨리 감는 시간 (초)")]
        public float behindWheelHold = 0.3f;

        [Header("기물별 한 벌 2판 · 퀸 연속 체크 (Q-중)")]
        [Tooltip("못 비킨 적이 넘어져 있는 시간 (초)")]
        public float seriesKnockHold = 2f;

        [Header("기물별 한 벌 2판 · 킹 왕의 한 걸음 (K-초): 한 칸 잡기")]
        [Tooltip("적의 곁 이 거리 (m) 안에 그 팀원이 서 있으면 받쳐진 말: 밀리지 않는다")]
        public float stepDefended = 1.5f;

        [Header("기물별 한 벌 2판 · 퀸 여왕의 활주 (Q-초)")]
        [Tooltip("미끄러지는 빠르기 (m/s)와 가장 먼 거리 (m); 닿은 적을 미는 거리 (m); 멈춘 뒤 (초); 쿨 (초)")]
        public float glideSpeed = 7f, glideMax = 7f, glideShove = 1.5f, glideRecovery = 0.15f, glideCooldown = 9f;

        [Header("기물별 한 벌 2판 · 퀸 여덟 줄 (Q-상, R 키)")]
        [Tooltip("줄 길이 (m), 줄 굵기 (m), 터지기까지 (초), 돌릴 수 있는 각 (°), 돌리는 빠르기 (°/초)")]
        public float eightLength = 7f, eightRadius = 0.5f, eightFuse = 0.5f, eightTurn = 22.5f, eightTurnSpeed = 90f;
        [Tooltip("맞은 적을 줄 따라 미는 빠르기 · 위로 (m/s), 넘어짐 (초), 여럿 맞히면 멈칫 (초)")]
        public float eightPush = 7f, eightLift = 3f, eightHold = 2.5f, eightStop = 0.15f;
        [Tooltip("이만큼 이상 맞히면 멈칫")]
        public int eightMany = 3;
        [Tooltip("찍은 뒤 (초); 쿨 (초)")]
        public float eightRecovery = 0.3f, eightCooldown = 60f;

        [Header("기물별 한 벌 2판 · 룩 성벽 돌진 (R-상)")]
        [Tooltip("달리는 거리 (m) · 빠르기 (m/s); 출발 전 바닥 줄 예고 (초)")]
        public float wallRun = 9f, wallSpeed = 10f, wallWarn = 0.4f;
        [Tooltip("성벽 높이 · 두께 (m), 서 있는 시간 (초), 솟는 시간 (초)")]
        public float wallHeight = 1.2f, wallThick = 0.45f, wallSeconds = 5f, wallRise = 0.2f;
        [Tooltip("달리는 몸에 부딪힌 적을 옆으로 미는 거리 (m); 멈춘 뒤 (초); 쿨 (초)")]
        public float wallShove = 2f, wallRecovery = 0.3f, wallCooldown = 40f;

        // ---------------------------------------------------------------- the set 4판 (ROUND1, 11-26: every number a
        // first try of the planning session's, to change after the user has played it)

        [Header("4판 · 공통: 등급의 쿨 (초급 · 중급 · 상급, 초)")]
        public float s4Basic = 6f, s4Mid = 12f, s4High = 30f;
        [Header("4판 · 날리기 세 가지: 살짝 · 뻥 · 쾅 (가는 거리 m, 높이 m)")]
        public float s4LightDist = 2f, s4LightUp = 0.5f, s4BangDist = 5f, s4BangUp = 2f, s4BoomDist = 8f, s4BoomUp = 3.5f;

        [Header("4판 · 방해(CC) 일곱 가지")]
        [Tooltip("헤롱헤롱: 흔들리는 각 (°), 한 번 오가는 시간 (초), 밀리는 거리 배")]
        public float ccDizzyAngle = 35f, ccDizzyPeriod = 1.2f, ccDizzyPush = 1.5f;
        [Tooltip("지침: 점프 높이 배")]
        public float ccTiredJump = 0.6f;
        [Tooltip("무거움: 이동 · 점프 · 밀림 배")]
        public float ccHeavyMove = 0.6f, ccHeavyJump = 0.5f, ccHeavyPush = 0.5f;
        [Tooltip("묶임 (깡충형): 한 번에 가는 거리 (m), 한 번마다 (초)")]
        public float ccHopDist = 1.2f, ccHopEvery = 0.5f;
        [Tooltip("미끌미끌: 빨라지기 · 멈추기 · 꺾기가 듣는 몫")]
        public float ccSlipAccel = 0.2f;
        [Tooltip("쪼꼬미: 보이는 크기, 이동 · 점프 · 밀림 배")]
        public float ccTinyScale = 0.5f, ccTinyMove = 0.7f, ccTinyJump = 0.6f, ccTinyPush = 2f;

        // Submission tuning for the base match only. Keep the fun variant's own timing and CC tuning.
        public const float BaseTinyMove = 0.4f, BaseTinyJump = 0.5f, BaseTinySeconds = 6f, DiagonalFlop = 1.5f;   // (R1155, 12-24: were 0.5, 0.5, 5 s and 1 s)
        public float ShoutSeconds => ChessFight.Network.PawnRushFunTest.On ? shoutTiny : BaseTinySeconds;

        [Header("4판 · 폰 앙파상! (초급)")]
        [Tooltip("발을 내미는 시간 (초), 옆으로 닿는 거리 (m), 양쪽 부채꼴 (°), 콰당! (초)")]
        public float tripWindow = 0.6f, tripReach = 2f, tripCone = 60f, tripFlop = 1.5f;
        [Header("4판 · 폰 벽돌 (초급)")]
        [Tooltip("겨누는 거리 (m), 머리 위 높이 (m), 떨어지기까지 (초), 떨어지는 시간 (초), 맞는 반지름 (m), 헤롱헤롱 (초)")]
        public float brickRange = 12f, brickHigh = 3f, brickDelay = 0.6f, brickFall = 0.3f, brickHit = 0.8f, brickDizzy = 2f;
        [Header("4판 · 폰 구덩이 (초급)")]
        [Tooltip("폰 뒤로 (m), 지름 (m), 남는 시간 (초), 묶임 (초), 빠져나올 때 튀는 빠르기 (m/s)")]
        public float pitBack = 1.1f, pitSize = 1.2f, pitSeconds = 6f, pitHold = 1.5f, pitPop = 4f;

        [Header("4판 · 나이트 포크! (중급)")]
        [Tooltip("겨눈 적을 찾는 거리 (m, 9장: 그 적의 머리 위로만), 높이 (m), 내려앉은 자리에서 찾는 거리 (m), 둘이면 헤롱헤롱 (초), 하나면 (초)")]
        public float forkRange = 3f, forkHigh = 2.5f, forkReach = 2f, forkDizzyTwo = 3f, forkDizzyOne = 2f;
        [Header("4판 · 나이트 뒷발차기 (초급)")]
        [Tooltip("맞은 적에게 더하는 헤롱헤롱 (초)")]
        public float kick4Dizzy = 2f;
        // R965 (the team's meeting: "뒷발차기 - 대쉬거리 좀 더 짧게, 뒤에 날라가는 정도도 더 약화"): its own spring ahead (the
        // 3판 kick's kickBounce is 2 m) and its own throw (it was the set's bang, 5 m and 2 m up).
        [Tooltip("나이트가 앞으로 튀는 거리 (m) · 맞은 적이 뒤로 날아가는 거리 (m) · 높이 (m) (R965: 2 → 1 m, 5 → 2.5 m, 2 → 0.8 m)")]
        public float kick4Bounce = 1f, kick4Throw = 2.5f, kick4ThrowUp = 0.8f;

        [Header("4판 · 비숍 성수병 (초급)")]
        // R965 (the team's meeting: "성수병 - 지속시간 늘리고 설치기 느낌으로 지침 효과"): the puddle stays 10 s (4) as a trap
        // laid on the floor, and what steps in is 지침 (Tired), not 미끌미끌 - once for each enemy and puddle.
        // R1023 (the user's 12-07 playtest: "성수병 너프 … 지속시간 짧게, 쿨타임을 좀 더 길게, 1개씩만"): 10 → 5 s, shorter than its
        // 10 s cooldown (PawnRushSkillTiming.HolyWaterSeconds), so one bishop has one puddle down at a time.
        [Tooltip("던지는 거리 (m), 웅덩이 지름 (m), 남는 시간 (초, R965: 4 → 10, R1023: 10 → 5), 미끌미끌 (초, R965부터 안 씀), 날아가는 시간 (초), 밟은 적의 지침 (초)")]
        public float water4Range = 15f, water4Size = 3f, water4Seconds = 5f, water4Slip = 3f, water4Flight = 0.7f, water4Tired = 3f;
        [Header("4판 · 비숍 설교 (초급)")]
        [Tooltip("겨누는 거리 (m), 지침 (초)")]
        public float sermonRange = 20f, sermonTired = 3f;

        [Header("4판 · 룩 직진! (중급)")]
        [Tooltip("고개 숙임 (초), 달리는 거리 (m, 9장: 12에서 6, 낭떠러지 앞에서 멈춤) · 빠르기 (m/s), 닿는 거리 (m), 벽에 박으면 헤롱헤롱 (초)")]
        public float charge4Bow = 0.3f, charge4Dist = 6f, charge4Speed = 10f, charge4Reach = 1.1f, charge4WallDizzy = 1.5f;
        [Header("4판 · 룩 돌 얹기 (초급)")]
        [Tooltip("겨누는 거리 (앞쪽, m), 무거움 (초)")]
        public float capRange = 4f, capHeavy = 3f;

        [Header("4판 · 퀸 왕관 헌납 (초급)")]
        [Tooltip("던지는 거리 (m), 날아가는 시간 (초), 맞는 반지름 (m), 무거움 (초)")]
        public float crownRange = 12f, crownFlight = 0.8f, crownHit = 0.9f, crownHeavy = 3f;
        [Header("4판 · 퀸 무엄하다! (상급)")]
        [Tooltip("숨 들이쉬기 (초), 거리 (m), 부채꼴 (°), 쪼꼬미 (초)")]
        public float shoutBreath = 0.4f, shoutRange = 8f, shoutCone = 90f, shoutTiny = 4f;
        [Tooltip("R1034 우선순위: 퀸과 엉덩이 높이 차가 이보다 크면 (다른 층 · 높이 뛴 적) 안 걸림 (m)")]
        public float shoutHigh = 2.5f;

        // ---------------------------------------------------------------- the set 4판's bundle 나 (11-26)

        [Header("4판 나 · 폰 독 든 폰 (초급)")]
        [Tooltip("남는 시간 (초), 걸리는 거리 (m), 지침 (초)")]
        public float poisonSeconds = 8f, poisonReach = 1f, poisonTired = 3f;
        [Header("4판 나 · 폰 폰 폭풍 (중급)")]
        [Tooltip("꼬마 폰 수, 빠르기 (m/s), 가는 거리 (m), 가는 시간 (초), 옆 간격 (m), 닿는 거리 (m), 묶임 깡충형 (초)")]
        public int stormCount = 3;
        public float stormSpeed = 4.5f, stormRange = 15f, stormTime = 6f, stormGap = 0.6f, stormReach = 0.6f, stormBound = 3f;

        [Header("4판 나 · 나이트 엉덩방아 (초급)")]
        [Tooltip("뒤에서 찾는 거리 (m, 9장: 적이 없으면 안 나감), (쓰지 않음: 예전의 뒤로 뛰는 거리), 높이 (m), 내려앉은 자리에서 닿는 거리 (m), 콰당! (초)")]
        public float slamBack = 6f, slamHop = 4f, slamHigh = 1.5f, slamReach = 1.5f, slamFlop = 1.5f;
        [Header("4판 나 · 나이트 히힝! (초급)")]
        [Tooltip("겨누는 거리 (앞쪽, m), 등 뒤로 도는 시간 (초), 놀라 뛰는 높이 (m), 헤롱헤롱 (초)")]
        public float neighRange = 5f, neighTime = 0.3f, neighJump = 1f, neighDizzy = 2f;

        [Header("4판 나 · 비숍 먹구름 (초급)")]
        [Tooltip("겨누는 거리 (m), 비가 오기까지 (초), 미끌미끌 (초)")]
        public float cloudRange = 20f, cloudDelay = 0.5f, cloudSlip = 3f;
        [Header("4판 나 · 비숍 향로 (초급)")]
        [Tooltip("연기를 남기는 시간 (초), 연기 폭 (m), 연기 하나가 남는 시간 (초), 지침 (초)")]
        public float censerSeconds = 4f, censerWidth = 2f, censerLinger = 3f, censerTired = 3f;
        [Header("4판 나 · 비숍 종 씌우기 (중급)")]
        [Tooltip("겨누는 거리 (m), 머리 위 높이 (m), 떨어지기까지 (초), 떨어지는 시간 (초), 지름 (m), 헤롱헤롱 (초)")]
        public float bellRange = 18f, bellHigh = 6f, bellDelay = 0.8f, bellFall = 0.45f, bellSize = 1.5f, bellDizzy = 3f;
        [Header("4판 나 · 비숍 퇴장! (중급)")]
        [Tooltip("지팡이가 뻗는 거리 (m) · 시간 (초), 넘기는 곳 (비숍 뒤, m), 넘기는 높이 (m), 비숍이 앞으로 튀는 거리 (m)")]
        public float crookRange = 10f, crookTime = 0.3f, crookBack = 3f, crookHigh = 1.5f, crookHop = 3f;

        [Header("4판 나 · 룩 성벽! (초급)")]
        [Tooltip("등 뒤 거리 (m), 폭 (m), 높이 (m), 두께 (m), 서 있는 시간 (초), 부딪혀 넘어지는 빠르기 (m/s)")]
        public float rampartBack = 1.5f, rampartWide = 4f, rampartTall = 2f, rampartThick = 0.5f, rampartSeconds = 4f, rampartBump = 3f;
        [Header("4판 나 · 룩 수평 룩 (초급)")]
        [Tooltip("미끄러지는 거리 (m, 9장: 5에서 3, 바닥이 끊기면 멈춤), 시간 (초), 닿는 거리 (m)")]
        public float slideDist = 3f, slideTime = 0.4f, slideReach = 1.1f;
        [Header("4판 나 · 룩 잔디깎이 (중급)")]
        [Tooltip("시간 (초), 닿는 거리 (m), 위로 날리는 높이 (m) · 거리 (m). 9장: 빨라지지 않는다")]
        public float mowerSeconds = 3f, mowerReach = 1f, mowerUp = 3.5f, mowerDist = 2.5f;

        [Header("4판 나 · 퀸 스콜라 메이트 (초급)")]
        [Tooltip("겨누는 거리 (앞쪽, m), 달려가는 시간 (초), 고개를 숙여 피하는 부채꼴 (좌우 °)")]
        public float scholarRange = 6f, scholarTime = 0.4f, scholarDuck = 60f;
        [Header("4판 나 · 퀸 영구 체크 (중급)")]
        [Tooltip("겨누는 거리 (앞쪽, m), 따라다니는 시간 (초), 때리는 사이 (초), 때리는 수, 벌어지면 끝 (m), 헤롱헤롱 (초)")]
        public float check4Range = 8f, check4Seconds = 3f, check4Every = 0.6f, check4Break = 3f, check4Dizzy = 3f;
        public int check4Hits = 5;
        [Header("4판 나 · 퀸 퀸 희생!! (상급)")]
        [Tooltip("반짝이는 시간 (초), 날리는 거리 (둘레, m), 흩어져 있는 시간 (초)")]
        public float sac4Glow = 0.5f, sac4Range = 6f, sac4Scatter = 1.5f;

        // ---------------------------------------------------------------- the set 4판's bundle 다 (11-26)

        [Header("4판 다 · 폰 승격 5초 전 (중급)")]
        [Tooltip("버텨야 하는 시간 (초), 승격하면 날리는 거리 (둘레, m), 금빛인 시간 (초)")]
        public float promoSeconds = 5f, promoRange = 5f, promoGold = 3f;
        [Header("4판 다 · 나이트 땅속 헤엄 (중급)")]
        [Tooltip("헤엄치는 시간 (최대, 초), 빠르기 (m/s), 솟을 때 날리는 거리 (m), 위로 날리는 높이 (m), 나이트가 솟구치는 높이 (m, 9장: 거기서 들어간 구멍으로 돌아옴)")]
        public float burrowSeconds = 3f, burrowSpeed = 6f, burrowReach = 1.5f, burrowUp = 3.5f, burrowPop = 1.2f;
        [Header("4판 다 · 비숍 핀! (중급)")]
        [Tooltip("던지는 거리 (m), 빠르기 (m/s), 맞는 거리 (m), 묶임 (초), 고무줄 길이 (m)")]
        public float pin4Range = 15f, pinSpeed = 20f, pinReach = 0.6f, pin4Seconds = 3f, pinLeash = 2f;
        [Header("4판 다 · 룩 더 루우욱! (상급)")]
        [Tooltip("겨누는 거리 (m), 웅크림 (초), 날아가는 시간 (초), 떨어진 자리에서 닿는 거리 (m), 콰당! (초), 거꾸로 박혀 버둥 (초)")]
        public float diveRange = 20f, diveCrouch = 0.4f, diveFlight = 1.2f, diveReach = 4f, diveFlop = 2f, diveStuck = 1.5f;
        [Header("4판 다 · 룩 넘어간다~! (상급)")]
        [Tooltip("자라는 시간 (초), 탑 키 (m), 쓰러지는 시간 (초), 쓰러진 줄의 폭 (m), 콰당! (초), 쓰러져 누워 있는 시간 (초, 9장: 다리가 아니다 - 그림뿐, 밑동에서 일어남)")]
        public float timberGrow = 1f, timberTall = 8f, timberFall = 0.5f, timberWide = 2f, timberFlop = 2f, timberBridge = 1f;
        [Tooltip("R1034 우선순위: 탑 밑동과 높이 차가 이보다 크면 (다른 층) 안 맞음 (m)")]
        public float timberHigh = 2f;
        [Header("4판 다 · 룩 돼지 (상급)")]
        [Tooltip("성문을 벌리는 시간 (초), 빨아들이는 거리 (m), 부채꼴 (°), 끄는 빠르기 (m/s), 삼키는 수, 뱉기까지 (삼키고, 초)")]
        public float pigSeconds = 2f, pigRange = 8f, pigCone = 60f, pigPull = 5f, pigHold = 2f;
        public int pigMouthful = 3;
        [Header("4판 다 · 룩 룩 리프트 (중급)")]
        [Tooltip("탑 지름 (m), 높이 (m), 솟는 시간 (초), 서 있는 시간 (초)")]
        public float liftWide = 3f, liftTall = 4f, liftRise = 0.5f, liftSeconds = 3f;
        [Tooltip("9장: 룩이 비켜서는 거리 (m, 탑 밖), 탑이 솟기까지 (초, 룩이 비키는 동안), 꼭대기 둘레 성가퀴의 높이 (m, 누구도 옆으로 못 나감)")]
        public float liftStep = 2.3f, liftDelay = 0.45f, liftWall = 2.2f;
        [Header("4판 다 · 퀸 행차 (상급)")]
        [Tooltip("카펫 폭 (m), 구르는 빠르기 (m/s), 길이 (m), 남는 시간 (초), 말려 밀리는 거리 (m), 말려 있는 시간 (초). 9장: 퀸은 빨라지지 않는다")]
        public float carpetWide = 3f, carpetSpeed = 12f, carpetLength = 20f, carpetSeconds = 5f, carpetPush = 3f, carpetRoll = 1.5f;
        [Header("4판 다 · 퀸 착석! (상급)")]
        [Tooltip("겨누는 거리 (m), 그림자 지름 (m), 사라졌다 떨어지기까지 (초), 떨어지는 높이 (m), 내려앉고 못 움직이는 시간 (초)")]
        public float throneRange = 25f, throneSize = 5f, throneDelay = 1f, throneHigh = 4f, throneSit = 0.5f;

        [Header("4판 1차의 이동 규칙 (9장, 11-26 밤; RagdollPawn.SetFourFix.cs): 돌아오기 · 낭떠러지 앞 멈춤")]
        [Tooltip("돌아오기 (땅속 헤엄 · 더 루우욱! · 착석!): 고무줄이 팽팽해지는 시간 (초), 날아오는 시간 (초), 날아오는 길의 높이 (m), 줄 쪽으로 끌리는 빠르기 (m/s)")]
        public float retBand = 0.2f, retFly = 0.4f, retArc = 1.2f, retLean = 1.2f;
        [Tooltip("낭떠러지 앞 멈춤 (직진! · 수평 룩): 버둥대는 시간 (초), 이만큼 (m) 넘게 꺼지면 낭떠러지")]
        public float teeterTime = 0.4f, teeterDrop = 1f;
        [Header("4판 다 · 퀸 퀸스 갬빗 (상급)")]
        [Tooltip("겨누는 거리 (m), 둘레 지름 (m), 첫째가 떨어지기까지 (초), 사이 (초), 떨어지는 시간 (초), 말 하나의 지름 (m), 매달린 높이 (m)")]
        public float gambitRange = 25f, gambitSize = 10f, gambitDelay = 1f, gambitEvery = 0.3f, gambitFall = 0.35f, gambitPiece = 2f, gambitHigh = 6f;

        // ---------------------------------------------------------------- the user's own ten (JY, USER_SKILLS 4장, 11-26)

        [Header("JY · 새 상태 납작이 · 멈춤")]
        [Tooltip("납작이: 길이 (초, 안 눌러도 풀림), 그려지는 높이 (몫), 폭 (몫), 걷기 (몫), 점프 높이 (몫)")]
        public float flatSeconds = 8f, flatHigh = 0.25f, flatWide = 1.5f, flatMove = 0.7f, flatJump = 0.3f;
        [Tooltip("납작이를 푸는 점프 키 누름 수")]
        public int flatPresses = 5;
        [Header("JY · 폰 첫 두걸음+대각선 공격 (초급)")]
        [Tooltip("두 걸음 거리 (m), 시간 (초), 웅크림 (초), 둘째 키를 받는 시간 (초), 대각선 안쪽 · 바깥쪽 각도 (°), 대각선 거리 (m), 박치기까지 (초)")]
        public float jyStepDist = 3f, jyStepTime = 0.35f, jyStepCrouch = 0.1f, jyDiagWindow = 1f, jyDiagInner = 25f, jyDiagOuter = 65f, jyDiagReach = 2.5f, jyDiagLunge = 0.18f;
        [Header("JY · 폰 앙파상-밧줄 (중급)")]
        [Tooltip("가장 짧게 · 길게 던지는 거리 (m), 다 돌리기까지 (초), 매듭이 걸리는 거리 (m), 끌려오는 빠르기 (m/s), 폰이 당겨지는 더함 (m/s), 당기는 시간 (초), 뒷목을 치는 거리 (m), 콰당! (초)")]
        public float jyRopeShort = 1.4f, jyRopeLong = 3.4f, jyRopeSpin = 1f, jyRopeCatch = 1.3f, jyRopePull = 8f, jyRopeLunge = 4f, jyRopeTime = 1f, jyRopeChop = 1.2f, jyRopeFlop = 1.5f;
        // (2026-11-27, the user: "스킬 거리를 3분의 1로 줄이고, 맞는 판정 영역은 더 크게": 4-10 m was the reach, 0.7 m the
        // catch; the catch is the pieces' alone - the knot meets the floor and the walls as a small ball, jyRopeKnot.)
        [Tooltip("밧줄 매듭이 바닥 · 벽에 닿는 크기 (m, 반지름)")]
        public float jyRopeKnot = 0.25f;
        [Header("JY · 나이트 점프&밟기 (중급)")]
        [Tooltip("준비 (초), 솟는 높이 (m), 무늬 거리 (m), 뛴 자리보다 높은 적 빼기 (m), 내리꽂기 (초), 머리 딛고 튀기 (m), 포크 둘레 (m), 포크 묶임 (초)")]
        public float jyJumpPrep = 0.15f, jyJumpHigh = 3f, jyMarkRange = 6f, jyMarkAbove = 1f, jyDiveTime = 0.3f, jyStompBounce = 1f, jyForkRange = 3f, jyForkBind = 1.5f;
        [Tooltip("점프&밟기 (R965 논타겟): 바닥 표시가 뜨는 가장 깊은 곳 (뛴 자리 아래 m) · 걸을 수 있는 바닥의 기울기 (면 법선의 위쪽 성분) · 밟는 자리에서 납작이가 되는 둘레 (m)")]
        public float jyMarkBelow = 4f, jyFloorNormal = 0.7f, jyStompRadius = 1.5f;
        [Header("JY · 비숍 성검 던지기 (중급)")]
        [Tooltip("소환 (초), 거리 (m), 빠르기 (m/s), 맞는 거리 (m), 십자가 높이 · 가로대 (m), 묶임 (초), 길 막는 시간 (초)")]
        public float jySwordSummon = 0.25f, jySwordRange = 15f, jySwordSpeed = 22f, jySwordCatch = 0.9f, jyCrossHigh = 3f, jyCrossWide = 3f, jyCrossBind = 5f, jyCrossSeconds = 5f;
        // (2026-11-27: held and aimed, out on a diagonal and curving in; the bind 5 s, "그 중앙에 5초동안 꽁꽁 묶이며".)
        [Tooltip("성검: 휘는 정도 (평평한 거리의 몫), 좌우를 바꾸는 마우스 회전 (°), 맞은 적을 미는 빠르기 (m/s), 맞고 십자가까지 (초), 십자가 수")]
        public float jySwordBend = 0.6f, jySwordSideTurn = 3f, jySwordPush = 3.5f, jySwordBindDelay = 0.35f;
        public int jyCrossCount = 4;
        [Header("JY · 비숍 케틀 궁 (상급)")]
        [Tooltip("조준 예고 (초), 탄환 빠르기 (m/s), 맞는 거리 (m)")]
        public float jyBowAim = 1f, jyBowSpeed = 40f, jyBowCatch = 0.7f;
        [Header("JY · 비숍 핀! (중급)")]
        [Tooltip("준비 (초), 길이 (m), 폭 (m), 멈춤 (초)")]
        public float jyBeamPrep = 0.15f, jyBeamRange = 25f, jyBeamWide = 0.4f, jyBeamFreeze = 2f;
        [Tooltip("한 줄에서 맞는 적 수")]
        public int jyBeamHits = 2;
        [Header("JY · 룩 거대화 (상급)")]
        [Tooltip("준비 (초), 크기 (배), 커지기 (초), 길이 (초)")]
        public float jyGiantPrep = 0.5f, jyGiantScale = 4f, jyGiantGrow = 0.5f, jyGiantSeconds = 8f;
        [Header("JY · 룩 힘세지기 (상급)")]
        [Tooltip("거대화가 끝나 바람 빠진 풍선처럼 쓴 자리로 날아 돌아오는 시간 (초, 연출 견주기 3.1)")]
        public float jyGiantDeflate = 0.8f;
        [Tooltip("준비 (초), 길이 (초), 크기 (배), 밀리는 거리 (몫), 빠르기 (몫), 집는 거리 (m), 던지는 거리 (m), 던지는 높이 (m), 빠져나오기 (초)")]
        public float jyStrongPrep = 0.3f, jyStrongSeconds = 15f, jyStrongScale = 1.5f, jyStrongPush = 0.3f, jyStrongMove = 0.9f, jyStrongReach = 2f, jyStrongThrow = 4f, jyStrongThrowHigh = 1.5f, jyStrongEscape = 3f;
        [Header("JY · 룩 벨코즈 q 성벽 (중급) · 성벽 짓기 (상급)")]
        [Tooltip("벽 높이 (m), 두께 (m) · T자: 준비 (초), 뻗는 빠르기 (m/s), 곧은 길이 (m), 양쪽 날개 (m), 서 있는 시간 (초)")]
        public float jyWallHigh = 2f, jyWallThick = 0.6f, jyTWallPrep = 0.15f, jyTWallSpeed = 26f, jyTWallLength = 10f, jyTWallWing = 8f, jyTWallSeconds = 5f;
        // (2026-11-27, the user: "좌/우로 뻗어나가는 거리가 너무 짧음. 더 길게하고, 벽의 크기도 더 크고 속도를 조금 더 빠르게":
        // the wings were 4 m, the speed 20 m/s, the wall 2 m high and 0.6 m thick like the clone's.)
        [Tooltip("벨코즈 q 성벽: 높이 (m), 두께 (m) · 솟을 때 닿은 적을 튕기는 빠르기 (m/s), 위로 (m/s)")]
        public float jyTWallHigh = 3f, jyTWallThick = 0.9f, jyWallBounce = 5.5f, jyWallBounceUp = 2.5f;
        // (R1138: the length is the clone's way, over a drop too - no wall there. It was the wall's.)
        [Tooltip("성벽 짓기: 분신 빠르기 (m/s), 분신이 가는 길이 (m), 꺾기 쿨 (초), 다 지은 뒤 서 있는 시간 (초)")]
        public float jyBuildSpeed = 10f, jyBuildLength = 24f, jyBuildTurnCool = 0.5f, jyBuildSeconds = 5f;
        [Tooltip("성벽 짓기: 꺾는 횟수")]
        public int jyBuildTurns = 5;   // (2026-11-27: "벽 꺾는건 1번 더 가능해야함", four before)

        [Header("비숍 기도와 그 결과물 27개 (R1251)")]
        public PrayerNumbers pray = new PrayerNumbers();
    }
}
