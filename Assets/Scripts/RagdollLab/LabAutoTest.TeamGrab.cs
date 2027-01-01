using System.Collections;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R664 (승규 님 11-15: two pawns of one team stuck together with the grip ring on one): in Pawn Rush a hand never
    /// takes hold of a teammate (PawnHand, RagdollPawn.PawnRushTeammate). The same reach as GrabDrag, three ways:
    ///   Pawn Rush, same team       no grip, never held, and the HUD finds no hand on either
    ///   Pawn Rush, other team      caught as before
    ///   not Pawn Rush, same team   caught as before (other modes keep their rules)
    /// Run alone: RagdollLab.exe -batchmode -nographics -ragdollAutoTest r.txt -ragdollOnly TeamGrab
    /// </summary>
    public partial class LabAutoTest
    {
        IEnumerator TeamGrab()
        {
            yield return TeamGrabCase("폰 러쉬 같은 팀은 안 잡힘", rush: true, Teams.White, Teams.White, expectCaught: false);
            yield return TeamGrabCase("폰 러쉬 상대 팀은 잡힘", rush: true, Teams.White, Teams.Black, expectCaught: true);
            yield return TeamGrabCase("폰 러쉬 밖 같은 팀은 전처럼 잡힘", rush: false, Teams.White, Teams.White, expectCaught: true);
        }

        IEnumerator TeamGrabCase(string name, bool rush, int teamA, int teamB, bool expectCaught)
        {
            var a = rush ? SpawnRush(new Vector3(-8f, 0f, 3f), Vector3.forward, "grabber")
                         : Spawn(new Vector3(-8f, 0f, 3f), Vector3.forward, "grabber");
            var b = rush ? SpawnRush(new Vector3(-8f, 0f, 3.75f), Vector3.back, "held")
                         : Spawn(new Vector3(-8f, 0f, 3.75f), Vector3.back, "held");
            a.Team = teamA;
            b.Team = teamB;
            yield return Sim(0.8f);
            Drive(a, Vector3.forward * 0.25f, grab: true);
            float held = 0f;
            bool holdingPawn = false, hudHeld = false;
            yield return Sim(2f, () =>
            {
                if (b.BeingHeld) held += Dt;
                holdingPawn |= a.HoldingPawn(out _);
                hudHeld |= b.HeldGrip(out _);
            });
            bool caught = held > 0.2f && holdingPawn;
            bool clean = !expectCaught ? held == 0f && !holdingPawn && !hudHeld : caught;
            Report(name, clean,
                $"잡힌 시간 {held:F2} s, 잡는 손이 폰에 {holdingPawn}, 잡힘 표시 {hudHeld}, 손 L:{a.handL.IsHolding} R:{a.handR.IsHolding} (팀 {Teams.Name(teamA)}/{Teams.Name(teamB)}, 폰 러쉬 {rush})");
            Drive(a, Vector3.zero);
            yield return Clear();
        }

        /// <summary>
        /// R1235 (user 12-30: "팀원은 다이빙으로 안 넘어지게 하는게 나을듯(트롤방지)"): in Pawn Rush a dive into a teammate floors neither;
        /// into the other team it floors as before.
        /// Run alone: RagdollLab.exe -batchmode -nographics -ragdollAutoTest r.txt -ragdollOnly TeamDive
        /// </summary>
        IEnumerator TeamDive()
        {
            foreach (bool mate in new[] { true, false })
            {
                var a = SpawnRush(new Vector3(-12f, 0f, 3f), Vector3.right, "diver");
                var b = SpawnRush(new Vector3(-9.6f, 0f, 3f), Vector3.left, "target");
                a.Team = Teams.White;
                b.Team = mate ? Teams.White : Teams.Black;
                yield return Sim(1f);
                Drive(a, Vector3.right);
                yield return Sim(0.45f);
                Drive(a, Vector3.right, shove: true);
                bool dove = false;
                float nearest = float.MaxValue;
                yield return Sim(2.5f, () =>
                {
                    Drive(a, Vector3.right);
                    dove |= a.Diving;
                    nearest = Mathf.Min(nearest, Flat(a.Hips.position - b.Hips.position).magnitude);
                });
                Report(mate ? "폰 러쉬 같은 팀은 다이빙에 안 넘어짐" : "폰 러쉬 상대 팀은 다이빙에 넘어짐",
                    dove && nearest < 1.2f && (b.Knockdowns > 0) != mate && a.Knockdowns == 0,
                    $"다이빙 {dove}, 가장 가까이 {nearest:F2} m, 맞은 쪽 넘어짐 {b.Knockdowns} ({b.LastKnockdownCause}), 다이빙한 쪽 넘어짐 {a.Knockdowns}, 태클 {a.Tackles}");
                Drive(a, Vector3.zero);
                yield return Clear();
            }
        }

        /// <summary>
        /// R1006 (사용자 12-04 "먼저 잡은 사람만"): a grab is one way. Two Pawn Rush pawns of opposite teams, face to face:
        ///   first grab wins      A takes hold of B; 0.6 s later B reaches for A too - B never holds A, A keeps B
        ///   both at once         both reach from the start - they clash (both bounce), and at no step do both hold each other
        ///   the other hand late  A holds B with one hand and its other one closes later, while B reaches for A: A was first and keeps B
        /// Run alone: RagdollLab.exe -batchmode -nographics -ragdollAutoTest r.txt -ragdollOnly GrabFirst
        /// </summary>
        IEnumerator GrabFirst()
        {
            {
                var a = SpawnRush(new Vector3(-8f, 0f, 3f), Vector3.forward, "first");
                var b = SpawnRush(new Vector3(-8f, 0f, 3.75f), Vector3.back, "late");
                a.Team = Teams.White;
                b.Team = Teams.Black;
                yield return Sim(0.8f);
                Drive(a, Vector3.forward * 0.25f, grab: true);
                yield return Sim(0.6f);
                bool aHeldB = a.GripAgeOn(b) >= 0f;
                Drive(b, Vector3.back * 0.25f, grab: true);
                bool bEverHeldA = false, mutual = false;
                float aKept = 0f;
                yield return Sim(2f, () =>
                {
                    bool ab = a.GripAgeOn(b) >= 0f, ba = b.GripAgeOn(a) >= 0f;
                    bEverHeldA |= ba;
                    mutual |= ab && ba;
                    if (ab) aKept += Dt;
                });
                Report("먼저 잡은 쪽만 잡음", aHeldB && !bEverHeldA && !mutual && aKept > 1.8f && b.GrabClashes == 0,
                    $"A가 먼저 잡음 {aHeldB}, B가 A를 잡은 적 {bEverHeldA}, 서로 잡음 {mutual}, A가 쥔 시간 {aKept:F2}/2 s, 맞잡기 {b.GrabClashes}");
                Drive(a, Vector3.zero);
                Drive(b, Vector3.zero);
                yield return Clear();
            }
            {
                var a = SpawnRush(new Vector3(-8f, 0f, 3f), Vector3.forward, "left");
                var b = SpawnRush(new Vector3(-8f, 0f, 3.75f), Vector3.back, "right");
                a.Team = Teams.White;
                b.Team = Teams.Black;
                yield return Sim(0.8f);
                Drive(a, Vector3.forward * 0.25f, grab: true);
                Drive(b, Vector3.back * 0.25f, grab: true);
                bool mutual = false;
                float t = 0f, firstAB = -1f, firstBA = -1f, firstClash = -1f, reachA = -1f, reachB = -1f;
                yield return Sim(2f, () =>
                {
                    t += Dt;
                    bool ab = a.GripAgeOn(b) >= 0f, ba = b.GripAgeOn(a) >= 0f;
                    mutual |= ab && ba;
                    if (ab && firstAB < 0f) firstAB = t;
                    if (ba && firstBA < 0f) firstBA = t;
                    if (a.GrabClashes > 0 && firstClash < 0f) firstClash = t;
                    if (reachA < 0f && (a.handL.HasReach || a.handR.HasReach)) reachA = t;
                    if (reachB < 0f && (b.handL.HasReach || b.handR.HasReach)) reachB = t;
                });
                int clashes = a.GrabClashes;
                Report("동시에 잡으면 둘 다 튕김", clashes > 0 && b.GrabClashes == clashes && !mutual,
                    $"맞잡기 A {a.GrabClashes} · B {b.GrabClashes} (첫 {firstClash:F2} s), 서로 잡음 {mutual}, 처음 잡음 A→B {firstAB:F2} · B→A {firstBA:F2} s, 손 뻗음 A {reachA:F2} · B {reachB:F2} s");
                Drive(a, Vector3.zero);
                Drive(b, Vector3.zero);
                yield return Clear();
            }
            {
                var a = SpawnRush(new Vector3(-8f, 0f, 3f), Vector3.forward, "first");
                var b = SpawnRush(new Vector3(-8f, 0f, 3.75f), Vector3.back, "late");
                a.Team = Teams.White;
                b.Team = Teams.Black;
                yield return Sim(0.8f);
                Drive(a, Vector3.forward * 0.25f, grab: true);
                yield return Sim(0.6f);
                bool aHeldB = a.GripAgeOn(b) >= 0f, open = false;
                Drive(b, Vector3.back * 0.25f, grab: true);
                int closed = 0, step = 0;
                float aKept = 0f;
                yield return Sim(2f, () =>
                {
                    if (a.GripAgeOn(b) >= 0f) aKept += Dt;
                    // One hand lets go and closes again a moment later: the other one has had hold for longer than grabClashWindow by then.
                    if (step++ % 60 == 0 && a.handL.IsHolding && a.handR.IsHolding)
                    {
                        (a.handL.Pivots ? a.handR : a.handL).Release(0.25f);
                        open = true;
                    }
                    else if (open && a.handL.IsHolding && a.handR.IsHolding)
                    {
                        closed++;
                        open = false;
                    }
                });
                Report("한 손이 늦게 닿아도 먼저 잡은 쪽이 놓치지 않음", aHeldB && closed >= 2 && b.GrabClashes == 0 && aKept > 1.9f,
                    $"A가 먼저 잡음 {aHeldB}, 늦게 닿은 손 {closed}번, 맞잡기 {b.GrabClashes}, A가 쥔 시간 {aKept:F2}/2 s");
                Drive(a, Vector3.zero);
                Drive(b, Vector3.zero);
                yield return Clear();
            }
        }
    }
}
