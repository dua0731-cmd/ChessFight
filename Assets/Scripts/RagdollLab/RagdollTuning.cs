using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>Marks a float field as adjustable from the lab's debug panel.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TunableAttribute : Attribute
    {
        public readonly string Group;
        public readonly string Label;

        public TunableAttribute(string group, string label)
        {
            Group = group;
            Label = label;
        }
    }

    /// <summary>
    /// Every feel parameter of the ragdoll lab. The first four groups use the names and
    /// starting values from kingrush-ragdoll-prototype-spec.md; the rest are lab helpers.
    /// </summary>
    [Serializable]
    public class RagdollParams
    {
        public const string GroupStiffness = "강성";
        public const string GroupDynamic = "동적 강성";
        public const string GroupDown = "다운 / 기상";
        public const string GroupMove = "이동";
        public const string GroupAssist = "보조 (명세 외)";
        public const string GroupPose = "퍼펫 포즈 (명세 외)";
        public const string GroupWeight = "발과 무게감 (명세 외)";
        public const string GroupAction = "버둥대기 / 등반 (명세 외)";
        public const string GroupSprint = "전력질주 · 스테미나 (명세 외)";
        public const string GroupDive = "다이빙 태클 (좌클릭, 명세 외)";
        public const string GroupHook = "갈고리 (E 꺼내기 · 좌클릭 꾹, M5)";
        public const string GroupPieces = "기물 능력 (E, M12)";

        [Tunable(GroupStiffness, "골반 앵커 hipAnchorStrength")] [Range(0f, 20000f)] public float hipAnchorStrength = 3000f;
        [Tunable(GroupStiffness, "하체 lowerBodySpring")] [Range(0f, 10000f)] public float lowerBodySpring = 2000f;
        [Tunable(GroupStiffness, "상체 upperBodySpring")] [Range(0f, 10000f)] public float upperBodySpring = 400f;
        [Tunable(GroupStiffness, "팔 armSpring")] [Range(0f, 5000f)] public float armSpring = 80f;
        [Tunable(GroupStiffness, "댐퍼 비율 damperRatio")] [Range(0.02f, 0.5f)] public float damperRatio = 0.1f;

        [Tunable(GroupDynamic, "접촉 시 배율")] [Range(0f, 1f)] public float contactStiffnessMultiplier = 0.35f;
        [Tunable(GroupDynamic, "잡는 중 배율")] [Range(0f, 1f)] public float grabStiffnessMultiplier = 0.5f;
        [Tunable(GroupDynamic, "경사 배율")] [Range(0f, 1f)] public float slopeStiffnessMultiplier = 0.6f;
        [Tunable(GroupDynamic, "배율 보간 속도")] [Range(0.5f, 30f)] public float stiffnessLerpSpeed = 8f;

        [Tunable(GroupDown, "넉다운 충격 (m/s)")] [Range(1f, 30f)] public float knockdownImpulseThreshold = 8f;
        [Tunable(GroupDown, "기상 대기 getUpDelay (초)")] [Range(0f, 5f)] public float getUpDelay = 1.2f;
        [Tunable(GroupDown, "기상 보간 (초)")] [Range(0.05f, 2f)] public float getUpBlendTime = 0.35f;
        [Tunable(GroupDown, "기상 시 속도 유지")] [Range(0f, 1f)] public float momentumRetention = 0.7f;

        // The everyday run. Holding sprint blends toward sprintSpeed (and the sprint gait) while
        // stamina lasts; every "speed" below that is a fraction of top speed means the current one.
        [Tunable(GroupMove, "달리기 속도 (m/s)")] [Range(0f, 15f)] public float moveSpeed = 5f;
        [Tunable(GroupMove, "전력질주 속도 (m/s, Shift)")] [Range(0f, 15f)] public float sprintSpeed = 9.6f;
        [Tunable(GroupMove, "가속")] [Range(0f, 100f)] public float acceleration = 30f;
        [Tunable(GroupMove, "방향 전환")] [Range(0f, 40f)] public float turnResponsiveness = 12f;
        [Tunable(GroupMove, "점프 (m/s)")] [Range(0f, 15f)] public float jumpImpulse = 6f;
        [Tunable(GroupMove, "공중 제어")] [Range(0f, 1f)] public float airControl = 0.25f;
        // Thrown by a launch pad (M7) the pawn flies the pad's arc and may steer only this fast off it.
        // 0: a pad is a fixed path, like the knight's L-jump, and every throw comes to rest within 0.3 m
        // of the pad's spot. At 0.15 holding W carried it 0.5 m past (autotest, 09-27).
        [Tunable(GroupMove, "도약대 공중 조종 (m/s, 0 = 정해진 궤적)")] [Range(0f, 5.5f)] public float launchSteer = 0f;

        [Tunable(GroupAssist, "동적 배율의 하체 적용 비율")] [Range(0f, 1f)] public float lowerBodyDynamicShare = 0.6f;
        [Tunable(GroupAssist, "골반 직립 토크")] [Range(0f, 5000f)] public float balanceStrength = 1200f;
        [Tunable(GroupAssist, "골반 직립 감쇠")] [Range(0f, 500f)] public float balanceDamper = 90f;
        [Tunable(GroupAssist, "몸 방향 토크")] [Range(0f, 3000f)] public float yawStrength = 350f;
        [Tunable(GroupAssist, "과속 감쇠 (m/s²)")] [Range(0f, 40f)] public float overspeedDecay = 4f;
        [Tunable(GroupAssist, "래그돌 마찰")] [Range(0f, 1f)] public float ragdollFriction = 0.1f;
        [Tunable(GroupAssist, "발 마찰 (서 있을 때)")] [Range(0f, 1.5f)] public float footFrictionIdle = 0.6f;
        [Tunable(GroupAssist, "발 마찰 (이동·밀치기·피격 중)")] [Range(0f, 1.5f)] public float footFrictionMoving = 0.1f;
        [Tunable(GroupAssist, "달릴 때 골반 들기 (m, 전력질주는 따로)")] [Range(0f, 0.1f)] public float runLift = 0.03f;
        [Tunable(GroupAssist, "피격 배율")] [Range(0f, 1f)] public float hitStiffnessMultiplier = 0.3f;
        [Tunable(GroupAssist, "피격 회복 (초)")] [Range(0f, 3f)] public float hitRecoveryTime = 1f;
        [Tunable(GroupAssist, "피격 판정 충격 (m/s)")] [Range(0.5f, 15f)] public float hitImpactThreshold = 3f;
        // Running into another pawn: both bounce apart by this share of the speed they met at, so a
        // bump reads as a bump instead of two bodies grinding. Pushing someone by walking into them
        // still works - the run builds up again at once.
        [Tunable(GroupAssist, "부딪힘 튕김 (만난 속도 배)")] [Range(0f, 1f)] public float bumpBounce = 0.2f;
        [Tunable(GroupAssist, "부딪힘 튕김 최대 (m/s)")] [Range(0f, 4f)] public float bumpBounceMax = 1.5f;
        [Tunable(GroupAssist, "접촉 유지 (초)")] [Range(0f, 1f)] public float contactLinger = 0.15f;
        [Tunable(GroupAssist, "경사 기준 (도)")] [Range(0f, 60f)] public float slopeAngleThreshold = 20f;
        [Tunable(GroupAssist, "잡기 반경 (m)")] [Range(0.05f, 0.6f)] public float grabRadius = 0.25f;
        [Tunable(GroupAssist, "잡기 접촉 거리 (m)")] [Range(0f, 0.2f)] public float grabContactDistance = 0.05f;
        [Tunable(GroupAssist, "잡기 breakForce")] [Range(200f, 30000f)] public float grabBreakForce = 6000f;
        // Split from grabBreakForce so escape difficulty can be tuned without changing how a
        // hand holds a ledge - the same number was doing both jobs.
        // Only a safety valve now (a throw off a cliff, a pile of pawns): escaping is the struggle
        // meter's job, and a grip that snapped at random made one click enough to get free.
        [Tunable(GroupAssist, "상대를 잡는 힘 breakForce")] [Range(200f, 20000f)] public float pawnGrabBreakForce = 20000f;
        // R1155 (12-26): the one held turns about the place where the hand is on it; how hard the hand holds it as it was turned.
        [Tunable(GroupAssist, "붙잡은 손이 상대 몸을 돌지 않게 쥐는 힘 (N·m/rad, 0=손에 매달려 돈다)")] [Range(0f, 600f)] public float gripTwist = 15f;
        [Tunable(GroupAssist, "손 안에서 돌 때의 뻑뻑함 (N·m·s/rad)")] [Range(0f, 60f)] public float gripTwistDamp = 6f;
        [Tunable(GroupAssist, "붙잡은 자리의 단단함 (N/m, 작을수록 늘어난다)")] [Range(2000f, 200000f)] public float gripStiff = 40000f;
        // What a hold does (R1155, dy 12-26 17:47: RagdollPawn.GrabHold.cs). The one that holds is the stronger of the two; what the one held does
        // against it makes it slower.
        [Tunable(GroupAssist, "붙잡은 쪽이 끄는 힘 (혼자 걸을 때의 몇 배)")] [Range(0.2f, 3f)] public float holdPull = 0.9f;
        [Tunable(GroupAssist, "붙잡은 쪽이 달리며 끌면 (걸을 때의 몇 배)")] [Range(1f, 3f)] public float holdSprintPull = 1.4f;
        [Tunable(GroupAssist, "잡힌 쪽이 버티는 힘 (혼자 걸을 때의 몇 배, 붙잡은 쪽보다 작게)")] [Range(0f, 3f)] public float heldPull = 0.45f;
        [Tunable(GroupAssist, "잡힌 쪽이 달리며 버티면 (걸을 때의 몇 배)")] [Range(1f, 3f)] public float heldSprintPull = 1.5f;
        [Tunable(GroupAssist, "잡힌 쪽이 좌클릭으로 버둥거리는 동안 버티는 힘 (배)")] [Range(1f, 3f)] public float heldThrash = 1.25f;
        [Tunable(GroupAssist, "가만히 버둥거릴 때 발로 버티는 정도 (/초, 작을수록 세게 버틴다)")] [Range(1f, 60f)] public float heldDigIn = 8f;
        [Tunable(GroupAssist, "붙잡은 쪽도 잡힌 쪽도 몸을 꼿꼿이 버티는 정도 (혼자 설 때의 몇 배)")] [Range(1f, 10f)] public float holdFirm = 4f;
        [Tunable(GroupAssist, "붙잡은 쪽이 몸을 뒤로 젖혀 끄는 각도 (도)")] [Range(0f, 40f)] public float holdBrace = 16f;
        [Tunable(GroupAssist, "붙잡은 쪽이 가만히 서서 버티는 정도 (/초, 작을수록 세게 버틴다)")] [Range(1f, 60f)] public float holdDragFollow = 9f;
        [Tunable(GroupAssist, "붙잡은 쪽이 점프하면 앞으로 치고 나가는 속도 (m/s, 서 있을 때; 빠를수록 적다)")] [Range(0f, 4f)] public float holdLeapPush = 2.6f;
        [Tunable(GroupAssist, "그 점프에 딸려 뜬 상대가 발을 딛지 못하는 시간 (초)")] [Range(0f, 1f)] public float holdHopTime = 0.3f;
        [Tunable(GroupAssist, "잡힌 쪽이 점프하면 앞으로 치고 나가는 속도 (m/s, 서 있을 때; 빠를수록 적다)")] [Range(0f, 4f)] public float heldLeapPush = 0.7f;
        [Tunable(GroupAssist, "그 점프에 붙잡은 쪽이 발을 헛디디는 시간 (초)")] [Range(0f, 1f)] public float heldHopTime = 0.3f;
        // The one held stands with its weight over its feet and has so much to hold itself up with. What turns it over is the pull at the hand, the
        // more the higher up on it the hand is, and its own legs running out from under it. Let go of while it is over, it falls as it is.
        [Tunable(GroupAssist, "잡힌 쪽이 가만히 버티고 서는 힘 (N·m, 당기는 힘이 넘으면 기운다)")] [Range(0f, 2000f)] public float heldBalance = 150f;
        [Tunable(GroupAssist, "걸음을 옮기며 중심을 잡는 힘 (N·m)")] [Range(0f, 2000f)] public float heldStepBalance = 300f;
        [Tunable(GroupAssist, "제 발이 바닥을 미는 힘이 몸을 돌리는 몫 (1 = 바닥 높이에서 민다)")] [Range(0f, 1f)] public float heldLegPush = 0.15f;
        [Tunable(GroupAssist, "잡힌 쪽이 당기는 반대쪽으로 몸을 기울여 버티는 각도 (도)")] [Range(0f, 40f)] public float heldBrace = 14f;
        [Tunable(GroupAssist, "가만히 끌려갈 때 이보다 빠르면 발이 못 따라가 앞으로 넘어간다 (m/s)")] [Range(0f, 5f)] public float heldIdleSpeed = 2.2f;
        [Tunable(GroupAssist, "반대로 버틸 때 이보다 빨리 끌리면 발이 미끄러진다 (m/s)")] [Range(0f, 5f)] public float heldDigSpeed = 1.6f;
        [Tunable(GroupAssist, "잡힌 쪽이 이만큼 기울면 넘어진 것 (도)")] [Range(20f, 90f)] public float heldFallTilt = 50f;
        [Tunable(GroupAssist, "넘어진 채 가만히 있으면 이보다 느리게 끌릴 때 일어선다 (m/s)")] [Range(0f, 3f)] public float heldRiseSpeed = 0.8f;
        [Tunable(GroupAssist, "그러기까지 (초)")] [Range(0f, 3f)] public float heldRiseAfter = 0.4f;
        [Tunable(GroupAssist, "못 따라가는 발이 바닥에 끌리는 마찰")] [Range(0f, 1.5f)] public float heldFootFriction = 0.35f;
        [Tunable(GroupAssist, "넘어진 채 끌려갈 때 바닥에 끌리는 마찰 (클수록 무겁다)")] [Range(0f, 3f)] public float heldFloorFriction = 1.3f;
        [Tunable(GroupAssist, "잡힌 채 전력질주: 풀려난 뒤 달아날 스테미나로 남기는 몫 (초)")] [Range(0f, 8f)] public float heldReserve = 2f;
        // What a hold takes of the stamina of the one that holds (R1155, dy 12-28 03:40: "적을 붙잡고 있는 동안 천천히 스태미나가 소모되고 적의 저항이
        // 심하면 심할수록 그 소모도 좀 더 많이 되는 거지. 0이 되면 적이 풀리되"). At 0 its hands open, and it takes hold of nobody until it is back at
        // sprintResume. A full bar of 8 s: 6 s of one that does nothing. Shared among all that hold the same one, but for the first.
        [Tunable(GroupAssist, "적을 붙잡고 있는 동안 드는 스테미나 (/초, 0=붙잡기에 스테미나가 들지 않음)")] [Range(0f, 8f)] public float holdDrain = 1.33f;
        [Tunable(GroupAssist, "붙잡힌 쪽이 반대로 걸으면 더 드는 스테미나 (/초, 달리면 그만큼 더)")] [Range(0f, 4f)] public float holdDrainPull = 0.5f;
        [Tunable(GroupAssist, "붙잡힌 쪽이 뛰어오를 때마다 더 드는 스테미나 (초)")] [Range(0f, 2f)] public float holdDrainLeap = 0.3f;
        [Tunable(GroupAssist, "붙잡힌 쪽이 버둥대는 반발력에 더 드는 스테미나 (초, 1000 N·s마다)")] [Range(0f, 8f)] public float holdDrainThrow = 1.7f;
        // dy, 12-28 14:05, after playing it: "상대방이 저항할 때 붙잡은 쪽이 스태미너 소모되는 게 너무 심해. 너무 빠르고". So only this much of the three
        // above counts: 1 is as it was that morning, 0 and holding out costs the captor no more than doing nothing. A full bar against one that runs
        // and leaps the other way: about 3 s before, about 4.5 s now. The one place to make it dearer or cheaper.
        [Tunable(GroupAssist, "붙잡힌 쪽이 저항할 때 더 드는 스테미나의 세기 (위 셋에 곱함, 1=12-28 아침, 0=가만히 있을 때와 같음)")] [Range(0f, 2f)] public float holdDrainResist = 0.4f;
        [Tunable(GroupAssist, "잡은 팔 강성 배율")] [Range(1f, 20f)] public float grabArmMultiplier = 6f;
        [Tunable(GroupAssist, "뻗는 팔 강성 배율")] [Range(1f, 20f)] public float reachArmMultiplier = 3f;
        [Tunable(GroupAssist, "밀치기 팔 배율")] [Range(1f, 20f)] public float shoveArmMultiplier = 5f;
        [Tunable(GroupAssist, "밀치기 시간 (초)")] [Range(0.05f, 1f)] public float shoveDuration = 0.2f;
        [Tunable(GroupAssist, "밀치기 몸 기울기 (도)")] [Range(0f, 45f)] public float shoveLean = 22f;
        [Tunable(GroupAssist, "밀치기 내딛기 (m)")] [Range(0f, 1f)] public float shoveLunge = 0.6f;
        [Tunable(GroupAssist, "잡기 몸 기울기 (도)")] [Range(0f, 45f)] public float grabLean = 14f;
        [Tunable(GroupAssist, "매달려 점프 배율")] [Range(0f, 2f)] public float pullUpFactor = 1f;
        [Tunable(GroupAssist, "앵커 최대 거리 (m)")] [Range(0.1f, 2f)] public float anchorLeash = 0.6f;
        // Pressing into a wall and getting nowhere, the anchor may only lead this far (a full leash
        // pinned the body into the wall, and it sprang back off a ledge when the key came up).
        [Tunable(GroupAssist, "벽에 막혔을 때 앵커 거리 (m)")] [Range(0.05f, 0.6f)] public float anchorBlockedLeash = 0.15f;
        [Tunable(GroupAssist, "정지 시 앵커 따라오기")] [Range(0f, 20f)] public float anchorIdleFollow = 6f;
        [Tunable(GroupAssist, "중력 배율")] [Range(0.5f, 3f)] public float gravityScale = 1f;

        [Tunable(GroupPose, "보폭 (m/주기)")] [Range(0.2f, 3f)] public float strideLength = 0.9f;
        // The shipped run commands 140 (the hip limit caps what actually comes out at ~95), so the
        // slider has to reach past it or touching it once would clamp the default away.
        // Capped at 60 in RagdollPawn: that is as far as the hip joint turns (see HipSwingLimit).
        [Tunable(GroupPose, "다리 스윙 (도, 최대 60)")] [Range(0f, 60f)] public float legSwing = 35f;
        [Tunable(GroupPose, "팔 스윙 (도)")] [Range(0f, 90f)] public float armSwing = 35f;
        [Tunable(GroupPose, "팔 내림 (도)")] [Range(-30f, 80f)] public float armRestDown = 20f;
        [Tunable(GroupPose, "상체 기울기 (도)")] [Range(0f, 40f)] public float chestLean = 10f;
        [Tunable(GroupPose, "골반 기울기 (도)")] [Range(0f, 30f)] public float runLean = 6f;
        // The run's own touches (the sprint has none of them): arms hang lower instead of flapping out
        // at the sides, and the shoulders turn against the hips with each step, the way a person's do.
        [Tunable(GroupPose, "달릴 때 팔 내림 (도)")] [Range(-30f, 80f)] public float runArmDown = 20f;
        [Tunable(GroupPose, "달리기 상체 비틀기 (도)")] [Range(0f, 20f)] public float runTwist;
        // A little extra forward pitch as each foot takes the weight, then the body rises off it:
        // reads as pushing off the ground rather than being slid along.
        [Tunable(GroupPose, "달리기 딛을 때 앞으로 숙임 (도)")] [Range(0f, 15f)] public float runDrive;
        // The foot on the back swing is kicked out to the side, so it shows beside the skirt - the
        // legs are otherwise hidden under it from behind. Deliberate and inside the hip's 35 degree
        // sideways range, unlike the old sprint where the same flick came from ramming the joint.
        [Tunable(GroupPose, "달리기 뒤로 찬 발 바깥으로 (도)")] [Range(0f, 25f)] public float runSplay;

        // Everything below defaults to "off", so the feel only changes when it is dialled up.
        [Tunable(GroupWeight, "발 고정 (0=미끄러짐)")] [Range(0f, 1f)] public float stepLock;
        [Tunable(GroupWeight, "걸음당 추진 (0=일정)")] [Range(0f, 1f)] public float stanceThrust;
        [Tunable(GroupWeight, "걸음 들썩임 (m)")] [Range(0f, 0.12f)] public float stepBob;
        // A walking body is highest as the legs pass each other and lowest when they are spread. A
        // one-piece leg swung out by an angle is reach * (1 - cos angle) shorter vertically (7.5 cm
        // at 60 degrees), so unless the hips come down with it the feet leave the floor at every
        // stride - which is what made the first run float. 1 rides exactly on the legs.
        [Tunable(GroupWeight, "달리기: 다리 벌어진 만큼 골반 내림 (1=다리 길이대로)")] [Range(0f, 1.5f)] public float runLegDrop;
        [Tunable(GroupWeight, "걸음 좌우 기울기 (도)")] [Range(0f, 20f)] public float stepRoll;
        // Leaning into the acceleration (see RagdollPawn.LeanIntoAcceleration): 1 balances the push
        // exactly, and turnLean / sprintTurnLean cap the angle.
        [Tunable(GroupWeight, "가속·회전 방향으로 쏠림 (1=힘과 균형)")] [Range(0f, 1.5f)] public float accelLean;
        [Tunable(GroupWeight, "가속·회전 쏠림 최대 (도)")] [Range(0f, 30f)] public float turnLean;
        [Tunable(GroupWeight, "착지 주저앉기 (m)")] [Range(0f, 0.2f)] public float landingDip;
        [Tunable(GroupWeight, "정지 감속 (m/s²)")] [Range(1f, 100f)] public float stopDeceleration = 30f;
        [Tunable(GroupWeight, "전속력 회전 속도 (도/초)")] [Range(60f, 1080f)] public float turnRateTopSpeed = 1080f;
        [Tunable(GroupWeight, "보폭 (발 고정용, m)")] [Range(0.05f, 0.6f)] public float stepLength = 0.22f;
        [Tunable(GroupWeight, "두 발 모아 도약 (0=교대걸음)")] [Range(0f, 1f)] public float boundGait;
        [Tunable(GroupWeight, "관절 속도 예측 (0=꺼짐)")] [Range(0f, 1.5f)] public float driveFeedForward;
        [Tunable(GroupWeight, "걸음 주기 고정 (회/초, 0=보폭기준)")] [Range(0f, 5f)] public float hopCadence;
        [Tunable(GroupWeight, "다리 전용 댐퍼비 (0=전체값 사용)")] [Range(0f, 0.2f)] public float legDamperRatio;
        [Tunable(GroupWeight, "허벅지 무게 (kg, 0=원래값)")] [Range(0f, 6f)] public float thighMass;
        [Tunable(GroupWeight, "발 무게 (kg, 0=원래값)")] [Range(0f, 5f)] public float footMass;
        [Tunable(GroupWeight, "역방향 제동 거리 (m, 0=앵커 거리와 동일)")] [Range(0f, 0.6f)] public float anchorBrakeLeash;
        // The body hangs on its anchor by a spring. 0.25 is about critical for this 50 kg pawn:
        // it follows the path without swinging past it and back after every change of direction.
        [Tunable(GroupWeight, "앵커 감쇠비 (0=전체값, 0.25≈흔들림 없음)")] [Range(0f, 0.6f)] public float anchorDamperRatio;
        // Not a feel knob: without it a hard direction change lets the anchor spring launch the pawn
        // at 143% of its run speed. On by default because that is a bug, not a mechanic.
        [Tunable(GroupWeight, "최고 속도 상한 (달리기 배수, 0=무제한)")] [Range(0f, 2f)] public float overspeedClamp = 1.1f;

        // Escaping a grab is a meter, not a physics accident: the clicks fill it, it drains when they stop, and full =
        // free. The grip itself no longer breaks from a thrash (pawnGrabBreakForce is only a safety valve). Two ways to
        // fill it (R1155, dy 12-24), told apart by struggleByForce:
        //   1  by repulsion: the impulse each click really puts on the body (struggleShake with its bonuses, N s) adds up
        //      until it is more than the hands holding it can bear (struggleGripForce for one captor).
        //   0  by count: every click fills 1 / struggleTaps, times the bonuses, however hard the body is thrown (R1155).
        [Tunable(GroupAction, "버둥 탈출 방식 (1=반발력 누적, 0=연타 수)")] [Range(0f, 1f)] public float struggleByForce = 1f;
        [Tunable(GroupAction, "반발력: 한 명이 버티는 힘 (N·s)")] [Range(200f, 6000f)] public float struggleGripForce = 1200f;
        [Tunable(GroupAction, "반발력: 클릭 한 번 최대 (N·s)")] [Range(20f, 400f)] public float struggleThrowMost = 140f;
        [Tunable(GroupAction, "반발력: 다시 웅크리는 시간 (초, 0=끔)")] [Range(0f, 0.5f)] public float struggleWindUp = 0.15f;
        [Tunable(GroupAction, "반발력: 한 명에게서 가장 빨리 풀리는 시간 (초)")] [Range(0.5f, 8f)] public float struggleFastest = 2f;
        [Tunable(GroupAction, "반발력: 여럿에게서 풀릴 때 튕겨 나가는 속도 상한 (m/s)")] [Range(0f, 8f)] public float struggleEscapePushMax = 5f;
        [Tunable(GroupAction, "연타 수: 버둥 탈출 연타 수 (가만히)")] [Range(2f, 60f)] public float struggleTaps = 24f;
        // R1155: each further piece holding the same pawn makes a click worth less: 1 + struggleCrowd per extra captor, up to the cap.
        [Tunable(GroupAction, "여럿이 잡을 때 한 명마다 더 어려움 (배 추가)")] [Range(0f, 2f)] public float struggleCrowd = 0.5f;
        [Tunable(GroupAction, "여럿이 잡을 때 어려움 상한 (배)")] [Range(1f, 5f)] public float struggleCrowdMax = 2.5f;
        [Tunable(GroupAction, "버둥 게이지 감소 (1/초)")] [Range(0f, 2f)] public float struggleDecay = 0.3f;
        [Tunable(GroupAction, "버둥 게이지 유지 (초)")] [Range(0f, 1.5f)] public float struggleGrace = 0.4f;
        [Tunable(GroupAction, "탈출 뒤 다시 안 잡히는 시간 (초)")] [Range(0f, 3f)] public float struggleFreeTime = 1f;
        [Tunable(GroupAction, "탈출할 때 튕겨 나가는 속도 (m/s)")] [Range(0f, 6f)] public float struggleEscapePush = 3.5f;
        // R1006: only the first hand counts. A pawn held by someone never takes hold of that someone back; two
        // grabs this close together are a clash instead - both hands bounce off and both reel apart.
        [Tunable(GroupAction, "맞잡기 판정 시간 (초, 이 안에 서로 잡으면 둘 다 튕김)")] [Range(0f, 0.5f)] public float grabClashWindow = 0.15f;
        [Tunable(GroupAction, "맞잡기 튕겨 나가는 속도 (m/s)")] [Range(0f, 6f)] public float grabClashPush = 2.5f;
        [Tunable(GroupAction, "맞잡기 뒤 다시 잡기 대기 (초)")] [Range(0f, 2f)] public float grabClashCooldown = 0.5f;
        [Tunable(GroupAction, "버둥 1회 지속 (초)")] [Range(0.05f, 0.8f)] public float struggleBurst = 0.22f;
        [Tunable(GroupAction, "연타 보너스 상한 (흔들림과 반발력 배)")] [Range(1f, 4f)] public float struggleRushBonus = 1.5f;
        [Tunable(GroupAction, "반대로 당기며 연타 (배)")] [Range(1f, 3f)] public float struggleAwayBonus = 1.25f;
        [Tunable(GroupAction, "점프하며 연타 (배)")] [Range(1f, 3f)] public float struggleJumpBonus = 1.15f;
        // 0 since 12-28 (R1155, dy): struggling takes nothing of one's own stamina, so that there is some left to run away with, and being out of breath
        // does not weaken it. Above 0 a click costs that much and is worth half with none left.
        [Tunable(GroupAction, "버둥 1회 스테미나 (초, 0=들지 않음)")] [Range(0f, 2f)] public float struggleStamina = 0f;
        [Tunable(GroupAction, "버둥 팔 진폭 (도)")] [Range(0f, 160f)] public float struggleSwing = 95f;
        [Tunable(GroupAction, "버둥 몸부림 흔들림 (N·s, 반발력의 바탕)")] [Range(0f, 120f)] public float struggleShake = 35f;
        [Tunable(GroupAction, "버둥 중 팔 강성 배율")] [Range(1f, 20f)] public float struggleArmMultiplier = 8f;
        // The climb moves the body itself (RagdollPawn.UpdateClimb): up at climbSpeed (slower while
        // a hand is in the air, faster once it lands), down and sideways at their own speeds.
        [Tunable(GroupAction, "오르는 속도 (m/s)")] [Range(0.2f, 4f)] public float climbSpeed = 1.2f;
        [Tunable(GroupAction, "내려가는 속도 (m/s)")] [Range(0.2f, 4f)] public float climbDownSpeed = 1.6f;
        [Tunable(GroupAction, "옆으로 가는 속도 (m/s)")] [Range(0.2f, 4f)] public float climbSideSpeed = 0.9f;
        // One pool for everything that costs effort: climbing, sprinting, thrashing and diving.
        // The name stays climbStaminaMax so saved JSON and the asset keep loading.
        [Tunable(GroupAction, "스테미나 최대 (초, 등반·질주·버둥·슬라이딩 공용)")] [Range(1f, 30f)] public float climbStaminaMax = 8f;
        // Drain and recovery are in stamina-seconds per second, so the numbers read directly: moving
        // at 1.0 the 8 s bar lasts 8 s of climbing (09-27: was 0.35 hanging + 0.9 moving = 6.4 s).
        // Hanging still costs nothing (the planner: "멈추면 소모되지 않게").
        [Tunable(GroupAction, "매달리기 소모 (/초, 0 = 멈추면 안 줆)")] [Range(0f, 1f)] public float climbDrainHold = 0f;
        [Tunable(GroupAction, "오르기 소모 (/초)")] [Range(0f, 2f)] public float climbDrainMove = 1f;
        // Jump on the wall: a lunge up it for a chunk of stamina, still hanging on - the fast way up.
        [Tunable(GroupAction, "벽 점프 스테미나 (초)")] [Range(0f, 4f)] public float climbLungeStamina = 1.2f;
        [Tunable(GroupAction, "벽 점프 높이 (m)")] [Range(0.2f, 3f)] public float climbLungeHeight = 1f;
        [Tunable(GroupAction, "벽 점프 시간 (초)")] [Range(0.1f, 1f)] public float climbLungeTime = 0.3f;
        [Tunable(GroupAction, "벽 점프 다시 하기까지 (초)")] [Range(0f, 2f)] public float climbLungeCooldown = 0.4f;
        // Ropes, chains and swings (M6): the right button takes hold of one this close to where the hands
        // would be; W/S climb it at climbSpeed (climbDrainMove while moving), A/D turn round it, Space jumps
        // off with the rope's speed and this much up.
        [Tunable(GroupAction, "밧줄: 잡는 거리 (m)")] [Range(0.2f, 1.5f)] public float ropeReach = 0.7f;
        [Tunable(GroupAction, "밧줄: A/D로 도는 속도 (°/초)")] [Range(0f, 360f)] public float ropeTurnRate = 150f;
        [Tunable(GroupAction, "밧줄: 점프로 놓을 때 위로 (m/s)")] [Range(0f, 8f)] public float ropeJumpUp = 3.5f;
        [Tunable(GroupAction, "스테미나 회복 (/초)")] [Range(0.05f, 4f)] public float climbRecover = 2f;
        // Short arms, so short quick pats, one hand after the other, rather than long reaches.
        [Tunable(GroupAction, "손 바꿔 짚는 속도 (회/초)")] [Range(0.3f, 12f)] public float climbCadence = 8f;
        // Reaching with one arm lifts that shoulder and drops the other, and the head leans away
        // from the reach. Without these the pawn is a rigid post with arms bolted to it.
        [Tunable(GroupAction, "뻗는 쪽 어깨 올림 (도)")] [Range(0f, 45f)] public float climbShoulderLift = 21f;
        [Tunable(GroupAction, "머리 반대쪽 기울임 (도)")] [Range(0f, 45f)] public float climbHeadTilt = 22f;
        [Tunable(GroupAction, "등반 가능 경사 (도, 수평 기준)")] [Range(30f, 89f)] public float climbGripAngle = 55f;
        // How long climbing over the lip onto the top takes (up past the edge, then in over it).
        [Tunable(GroupAction, "꼭대기로 올라서기 (초)")] [Range(0.1f, 1.2f)] public float climbTopOut = 0.45f;
        // The arms are 0.19 m from shoulder to palm and the head (a 0.195 m ball) sticks out further
        // than that, so the body hugs the face as closely as the head allows and the hands pat the
        // wall beside the chin, hand over hand, instead of reaching over the head. A reaching hand
        // plants climbHandStep above the shoulder, climbHandSpread out beyond it.
        [Tunable(GroupAction, "벽과 몸 사이 거리 (m)")] [Range(0.18f, 0.45f)] public float climbHug = 0.23f;
        [Tunable(GroupAction, "어깨 위로 짚는 높이 (m)")] [Range(0f, 0.7f)] public float climbHandStep = 0.12f;
        [Tunable(GroupAction, "손 좌우 벌림 (m)")] [Range(0f, 0.5f)] public float climbHandSpread = 0.06f;
        // How far a palm may be from its shoulder on the wall. The arm is drawn out to meet the
        // hand (RagdollVisualSync): 0.19 is its own length, 0.24 a barely visible stretch. The old
        // 0.7 (3.6 times the arm) is what looked grotesque.
        [Tunable(GroupAction, "팔이 늘어나는 최대 길이 (m)")] [Range(0.15f, 1f)] public float climbArmReach = 0.24f;
        // Between one hand letting go and the other catching, the pawn sags a little and then
        // jerks back up. Pure comedy, but it is also what a real climber does.
        [Tunable(GroupAction, "손 바꿀 때 쳐짐 (m)")] [Range(0f, 0.2f)] public float climbSag = 0.035f;
        [Tunable(GroupAction, "손 뻗을 때 오버슛")] [Range(0f, 1f)] public float climbOvershoot = 0.35f;

        // The sprint is the approved big run; these are its gait numbers. The run uses the ones in
        // the pose and weight groups (legSwing, armSwing, runLean, hopCadence), and the pawn blends
        // between the two sets, so each can be tuned without touching the other.
        [Tunable(GroupSprint, "전력질주 걸음 주기 (회/초)")] [Range(0f, 5f)] public float sprintCadence = 3.5f;
        [Tunable(GroupSprint, "전력질주 다리 스윙 (도, 최대 60)")] [Range(0f, 60f)] public float sprintLegSwing = 60f;
        [Tunable(GroupSprint, "전력질주 팔 스윙 (도)")] [Range(0f, 90f)] public float sprintArmSwing = 76f;
        [Tunable(GroupSprint, "전력질주 골반 기울기 (도)")] [Range(0f, 30f)] public float sprintLean = 12f;
        [Tunable(GroupSprint, "전력질주 골반 들기 (m)")] [Range(0f, 0.1f)] public float sprintLift = 0.05f;
        [Tunable(GroupSprint, "전력질주 걸음 들썩임 (m)")] [Range(0f, 0.12f)] public float sprintBob = 0.07f;
        [Tunable(GroupSprint, "전력질주 걸음 좌우 기울기 (도)")] [Range(0f, 20f)] public float sprintRoll = 6f;
        [Tunable(GroupSprint, "전력질주 가속·회전 쏠림 최대 (도)")] [Range(0f, 30f)] public float sprintTurnLean = 15f;
        [Tunable(GroupSprint, "전력질주 상체 앞 숙임 (도)")] [Range(0f, 40f)] public float sprintChestLean = 16f;
        [Tunable(GroupSprint, "전력질주 딛을 때 앞으로 숙임 (도)")] [Range(0f, 15f)] public float sprintDrive = 7f;
        [Tunable(GroupSprint, "전력질주 뒤로 찬 발 바깥으로 (도)")] [Range(0f, 25f)] public float sprintSplay = 22f;
        [Tunable(GroupSprint, "달리기↔전력질주 전환 (/초)")] [Range(0.5f, 20f)] public float sprintBlendSpeed = 4f;
        // Stamina-seconds per second, like the climb: 1.0 empties the 8 s pool in 8 s of sprinting.
        [Tunable(GroupSprint, "전력질주 스테미나 소모 (/초)")] [Range(0f, 3f)] public float sprintDrain = 1f;
        // Running dry leaves the pawn winded: no sprint and no new climb until the pool is back to
        // this fraction. Without it the bar flickers at zero and sprint stutters on and off.
        [Tunable(GroupSprint, "지친 뒤 다시 쓸 수 있는 스테미나 (0~1)")] [Range(0f, 1f)] public float sprintResume = 0.3f;
        [Tunable(GroupSprint, "스테미나 회복 시작 대기 (초)")] [Range(0f, 3f)] public float staminaRecoverDelay = 0.8f;
        // Not a feel knob: the fix for pawns hopping on their own. While standing on something and not
        // jumping, the body may not leave the ground faster than this. 1.2 m/s is a 7 cm bump.
        [Tunable(GroupSprint, "저절로 튀어오름 방지 (m/s, 0=끔)")] [Range(0f, 5f)] public float launchClamp = 1.2f;

        // The left click is a dive: the pawn throws itself forward head first with both arms
        // reaching out to shove, lands on its chest and slides, limp everywhere but the arms until
        // it gets up. (It used to be a feet-first slide that caught its skirt and flipped.)
        [Tunable(GroupDive, "앞으로 가속 (m/s)")] [Range(0f, 8f)] public float diveBoost = 3f;
        [Tunable(GroupDive, "위로 뜨기 (m/s)")] [Range(0f, 6f)] public float diveLift = 1.2f;
        [Tunable(GroupDive, "최고 속도 (m/s)")] [Range(3f, 20f)] public float diveMaxSpeed = 10f;
        // Head forward, feet back: the upper body gets this much more forward speed per metre above
        // the hips and the legs this much less per metre below them, so it tips onto its front.
        [Tunable(GroupDive, "앞으로 엎어지는 회전 (rad/s)")] [Range(0f, 15f)] public float diveTip = 5f;
        [Tunable(GroupDive, "옆으로 기우는 회전 (rad/s)")] [Range(0f, 8f)] public float diveSideTip;
        // The arms stay out in front, reaching to shove, while everything else is limp.
        [Tunable(GroupDive, "팔 뻗는 힘 (팔 강성 배)")] [Range(0f, 10f)] public float diveArmStiffness = 5f;
        // Rolling about the direction of travel, taken out per second while diving (so it slides on
        // its front instead of rolling over on its round head).
        [Tunable(GroupDive, "옆으로 구르기 억제 (1/초)")] [Range(0f, 30f)] public float diveRollDamping = 10f;
        [Tunable(GroupDive, "평지에서 마찰 (높을수록 짧게)")] [Range(0f, 1f)] public float diveFriction = 0.35f;
        // Downhill the slide gets slippery and keeps going for as long as it is fast, which is what
        // makes throwing yourself down a hill quicker than running it.
        [Tunable(GroupDive, "내리막에서 마찰")] [Range(0f, 1f)] public float diveSlopeFriction = 0.08f;
        [Tunable(GroupDive, "최소 시간 (초)")] [Range(0.1f, 2f)] public float diveMinTime = 0.7f;
        [Tunable(GroupDive, "평지 최대 시간 (초)")] [Range(0.3f, 4f)] public float diveMaxTime = 1.5f;
        [Tunable(GroupDive, "이 속도 밑으로 느려지면 일어남 (m/s)")] [Range(0f, 6f)] public float diveGetUpSpeed = 1f;
        // And it has to have lain on the floor this long first, so it never stands up in mid-flop.
        [Tunable(GroupDive, "엎드려 있는 최소 시간 (초)")] [Range(0f, 1.5f)] public float diveLieTime = 0.35f;
        [Tunable(GroupDive, "재사용 대기 (초)")] [Range(0f, 2f)] public float diveCooldown = 0.35f;
        [Tunable(GroupDive, "스테미나 소모 (초)")] [Range(0f, 3f)] public float diveStamina = 0.6f;
        // Lower than knockdownImpulseThreshold on purpose: a tackle should floor someone that an
        // ordinary bump would not.
        [Tunable(GroupDive, "태클 넉다운 속도 (m/s)")] [Range(0.5f, 15f)] public float diveTackleImpact = 3f;
        [Tunable(GroupDive, "태클 추가 밀기 (m/s)")] [Range(0f, 8f)] public float diveTacklePush = 2.5f;
        // How long the tackled pawn stays down once it has landed (0 = the usual getUpDelay).
        [Tunable(GroupDive, "태클 맞은 상대 누워 있기 (초)")] [Range(0f, 4f)] public float diveTackleHold = 1.2f;

        // The pawn's grappling hook (Queen of the Hill M5, the pawn's two-square first move). E takes it
        // out; holding the left button swings it round overhead like a sling while a gauge fills, and
        // letting go throws it along the aim, further the fuller the gauge. It sticks in whatever it
        // hits and reels the pawn up the rope.
        [Tunable(GroupHook, "게이지가 다 차는 시간 (초)")] [Range(0.2f, 3f)] public float hookChargeTime = 1.2f;
        [Tunable(GroupHook, "가장 약하게 던질 때 속도 (m/s)")] [Range(2f, 30f)] public float hookSpeedMin = 8f;
        [Tunable(GroupHook, "가득 채워 던질 때 속도 (m/s)")] [Range(5f, 50f)] public float hookSpeedMax = 22f;
        // Thrown this much above the aim, so aiming straight at a spot arcs onto it rather than under it.
        [Tunable(GroupHook, "조준보다 위로 던지는 각도 (도)")] [Range(0f, 30f)] public float hookLoft = 8f;
        [Tunable(GroupHook, "갈고리 중력 (m/s²)")] [Range(0f, 30f)] public float hookGravity = 9.81f;
        [Tunable(GroupHook, "안 박히면 빗나감 처리까지 (초)")] [Range(0.5f, 6f)] public float hookMaxFlight = 2.5f;
        [Tunable(GroupHook, "빗나간 뒤 다시 던지기까지 (초)")] [Range(0f, 3f)] public float hookRetryDelay = 1f;
        [Tunable(GroupHook, "끌려가는 속도 (m/s)")] [Range(1f, 20f)] public float hookPullSpeed = 6f;
        [Tunable(GroupHook, "끌려가는 속도까지 걸리는 시간 (초)")] [Range(0f, 1.5f)] public float hookPullRamp = 0.25f;
        [Tunable(GroupHook, "돌리는 동안 걷는 속도 (배)")] [Range(0f, 1f)] public float hookChargeMoveScale = 0.6f;
        // En passant: cutting an enemy's hook out of the wall while it is still reeling in (or has just
        // arrived) drops that enemy.
        [Tunable(GroupHook, "앙파상: 갈고리까지 거리 (m)")] [Range(0.5f, 5f)] public float enPassantRadius = 2f;
        [Tunable(GroupHook, "앙파상: F 누르고 있기 (초)")] [Range(0.05f, 2f)] public float enPassantHold = 0.4f;
        [Tunable(GroupHook, "앙파상: 도착 뒤 떼어 낼 수 있는 시간 (초)")] [Range(0f, 3f)] public float enPassantWindow = 1f;

        // Knight (DESIGN 6.2): the L-jump "up two, over one", on the launch pads' fixed arc, and the stomp.
        [Tunable(GroupPieces, "나이트 L자 도약: 위로 (m)")] [Range(1f, 12f)] public float knightJumpUp = 6f;
        [Tunable(GroupPieces, "나이트 L자 도약: 앞으로 (m)")] [Range(0f, 8f)] public float knightJumpForward = 3f;
        [Tunable(GroupPieces, "나이트 L자 도약: 착지점 위로 더 (m)")] [Range(0.2f, 3f)] public float knightJumpClearance = 1.2f;
        [Tunable(GroupPieces, "나이트 L자 도약: 쿨 (초)")] [Range(0f, 15f)] public float knightJumpCooldown = 5f;
        [Tunable(GroupPieces, "나이트 밟기: 머리에서 옆으로 (m)")] [Range(0.1f, 1f)] public float stompReach = 0.45f;
        [Tunable(GroupPieces, "나이트 밟기: 찌그러짐 (초)")] [Range(0f, 3f)] public float stompSquash = 1.2f;
        [Tunable(GroupPieces, "나이트 밟기: 뒤에 면역 (초)")] [Range(0f, 3f)] public float stompImmunity = 1f;
        [Tunable(GroupPieces, "나이트 밟기: 튕겨 오르기 (m/s)")] [Range(0f, 8f)] public float stompBounce = 4f;
    }

    [CreateAssetMenu(menuName = "ChessFight/Ragdoll Tuning", fileName = "RagdollTuning")]
    public class RagdollTuning : ScriptableObject
    {
        public RagdollParams values = new RagdollParams();

        public string ToJson() => JsonUtility.ToJson(values, true);

        public void LoadJson(string json) => JsonUtility.FromJsonOverwrite(json, values);

        public void ResetToSpec() => LoadJson(JsonUtility.ToJson(new RagdollParams()));

        public static IEnumerable<(FieldInfo field, TunableAttribute tag, RangeAttribute range)> Fields()
        {
            foreach (var field in typeof(RagdollParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var tag = field.GetCustomAttribute<TunableAttribute>();
                var range = field.GetCustomAttribute<RangeAttribute>();
                if (tag != null && range != null && field.FieldType == typeof(float))
                    yield return (field, tag, range);
            }
        }
    }
}
