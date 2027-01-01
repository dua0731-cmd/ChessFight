using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 체크메이트 일섬 (R1030, 2027-01-01; Sword Fight's queen only, in place of 여왕 강림, which Pawn Rush keeps; the user's plan
    /// "체크, 체크, 메이트로 세 번 나눠 베고, 칼을 거둘 때 한꺼번에 터져" and the table they said yes to:
    /// Docs/Skills/SWORD_FIGHT_QUEEN_CHECKMATE_v0.1.md). On the board, never in the air:
    ///
    ///   low        cmStart s: she sinks low, the sword drawn back. She does not walk until it is over: the cuts carry her.
    ///   the aim    she turns with the camera and waits for the left click: no cut ever goes by itself (the user 2027-01-01 "퀸은
    ///              자동으로 나가지 말고 직접 좌클릭으로 플레이어가 조준 할 수 있게만 해줘"). The three aims share cmAim s; once it is
    ///              spent she cuts no more and puts the sword back with the cuts made so far (nothing can stop her, so the night
    ///              must not last as long as she likes).
    ///   the groove cmWarn s: the way is locked and drawn on the board (DriveWarn). Whoever steps aside is out of it.
    ///   the cut    cmDash s: she is at its far end (DriveLine). Everyone on the way (cmHalf m to each side) has one more cut in
    ///              them (UltStrike, count how many, size 0) and sways cmStagger s; no body stops her or is pushed by hers.
    ///   three of them (or the aim's time spent), then
    ///   still      cmStill s: she puts the sword back.
    ///   the mate   everyone with a cut in them is thrown at once, the way they were cut last (UltStrike again, size 1), farther
    ///              for each cut (cmThrow1..3); DriveLand; the judgement.
    ///
    /// A cut is short of the board's edge (0.3 m) and of the rook statues. Whoever falls off with a cut in them comes back
    /// without it (DriveHitAgainAfterFall). At most half of the other team goes off the board (RagdollPawn.UltLimit.cs).
    /// planNote: the cuts made so far (the low two bits), the stage (CmStageShift); planPoint the groove's end, planDir its way.
    /// The moments' normal is the groove's end, a point.
    /// </summary>
    public partial class RagdollPawn
    {
        public const byte CmCutsMask = 3;
        public const int CmStageShift = 2, CmLow = 0, CmAim = 1, CmWarn = 2, CmDash = 3, CmStill = 4;

        int cmStage, cmCut;
        float cmT, cmAimLeft;   // cmAimLeft: what is left of the three aims' time
        bool cmOn;
        Vector3 cmFrom, cmTo;
        /// <summary>The cuts in each enemy, and the way of the last one.</summary>
        readonly Dictionary<RagdollPawn, (int cuts, Vector3 way)> cmMarks = new Dictionary<RagdollPawn, (int, Vector3)>();
        readonly HashSet<RagdollPawn> cmThis = new HashSet<RagdollPawn>();
        /// <summary>Pieces her body passes through: from a cut until she is clear of them.</summary>
        readonly List<RagdollPawn> cmThrough = new List<RagdollPawn>();

        /// <summary>The stage and the cuts made so far of a queen's 체크메이트 일섬 (every PC).</summary>
        public int CmStageNow => (planNote >> CmStageShift) & 7;
        public int CmCutsNow => planNote & CmCutsMask;

        /// <summary>She is held on her spot or carried along a cut now: no bump floors her (SkillShielded).</summary>
        bool CmPlaced => cmOn && planPhase == PlanPhase.Active;

        void UpdateCheckmateCut(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill(true)) break;
                    BeginDrive(s, PawnRushSkillIds.CheckmateCut, s.cmStart + s.cmAim + s.cmCuts * (s.cmWarn + s.cmDash) + s.cmStill, 0,
                               "체크메이트 일섬 — 겨눈 쪽으로 세 번 베기, 좌클릭 = 베기");
                    DropHook();
                    DropRope();
                    EndClimbPose();
                    LetGo(0.3f);
                    cmMarks.Clear();
                    cmThis.Clear();
                    cmCut = 0;
                    cmAimLeft = s.cmAim;
                    cmOn = true;
                    cmFrom = cmTo = QdZoneAim(s, DriveFloor(FeetPoint, 1f, 30f) ?? FeetPoint);
                    CmNext(CmLow);
                    CmNote();
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    cmT += dt;
                    grabImmune = Mathf.Max(grabImmune, 0.25f);
                    CmStep(s, dt);
                    CmApart(false);
                    CmNote();
                    break;
                case PlanPhase.Recovery:
                    UpdateDriveRecovery(s, dt);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        void CmNext(int stage)
        {
            cmStage = stage;
            cmT = 0f;
        }

        void CmNote() => planNote = (byte)(Mathf.Clamp(cmCut, 0, CmCutsMask) | (cmStage << CmStageShift));

        void CmStep(PawnRushSkillParams s, float dt)
        {
            TakeRight();
            TakeJump();
            switch (cmStage)
            {
                case CmLow:
                    TakeClick();
                    CmStand();
                    CmTurn();
                    if (cmT >= s.cmStart) CmNext(CmAim);
                    break;
                case CmAim:
                    CmStand();
                    CmTurn();
                    int more = Mathf.Clamp(s.cmCuts, 1, CmCutsMask) - cmCut;
                    if (!TakeClick())
                    {
                        cmAimLeft -= dt;
                        if (cmAimLeft > 0f) break;
                        // No click: no cut. The time of those not made is not waited for, and the one shown goes on by it.
                        planTime += more * (s.cmWarn + s.cmDash);
                        Log($"체크메이트 일섬: 겨누는 시간이 다 됨, {cmCut}번 벰");
                        CmNext(CmStill);
                        break;
                    }
                    if (more <= 1) planTime += Mathf.Max(0f, cmAimLeft);   // (the last one: nothing left to aim)
                    planDir = AimFlat();
                    Face(planDir);
                    cmTo = CmEnd(s, cmFrom, planDir);
                    planPoint = cmTo;
                    Fx(SkillFxKind.DriveWarn, null, cmFrom, planDir, cmCut, Flat(cmTo - cmFrom).magnitude, cmTo);
                    CmNext(CmWarn);
                    break;
                case CmWarn:
                    TakeClick();
                    CmStand();
                    Face(planDir);
                    if (cmT < s.cmWarn) break;
                    cmThis.Clear();
                    CmApart(true);
                    Fx(SkillFxKind.DriveLine, null, cmFrom, planDir, cmCut, Flat(cmTo - cmFrom).magnitude, cmTo);
                    CmNext(CmDash);
                    break;
                case CmDash:
                    TakeClick();   // (every cut has a click of its own, made while its way is shown)
                    CmDashStep(s, dt);
                    break;
                default:
                    TakeClick();
                    CmStand();
                    Face(planDir);
                    if (cmT >= s.cmStill) CmMate(s);
                    break;
            }
        }

        /// <summary>Held where she stands (she sinks to it first, from a jump).</summary>
        void CmStand() => Fly(cmFrom + Vector3.up * standHeight, Vector3.zero, 0f, default, 20f);

        void CmTurn()
        {
            planDir = AimFlat();
            Face(planDir);
        }

        void CmDashStep(PawnRushSkillParams s, float dt)
        {
            float k = Mathf.Clamp01((cmT + dt) / Mathf.Max(0.02f, s.cmDash));
            Vector3 up = Vector3.up * standHeight, next = Vector3.Lerp(cmFrom, cmTo, k) + up;
            float longs = Flat(cmTo - cmFrom).magnitude, front = longs * k + (k >= 1f ? CmPast : 0f);
            Vector3 side = new Vector3(planDir.z, 0f, -planDir.x);
            foreach (var e in All)
            {
                if (e == null || cmThis.Contains(e) || !(UltFoe(e) || UltDownOk(e))) continue;
                Vector3 p = e.bodies[0].position, d = p - cmFrom;
                float along = Vector3.Dot(d, planDir);
                if (along < -CmPast || along > front || Mathf.Abs(Vector3.Dot(d, side)) > s.cmHalf + CmBody) continue;
                if (Mathf.Abs(e.FeetPoint.y - cmFrom.y) > 1.6f) continue;   // (a knight leaping over)
                cmThis.Add(e);
                cmMarks.TryGetValue(e, out var had);
                int cuts = Mathf.Min(3, had.cuts + 1);
                cmMarks[e] = (cuts, planDir);
                driveHit.Add(e);
                e.Stagger(s.cmStagger);
                Fx(SkillFxKind.UltStrike, e, p, planDir, cuts, 0f);
                e.LastSkillHit = $"체크메이트 일섬: 칼자국 {cuts}개";
                FeelHit(e, p, planDir, FeelHard, cuts, true);
            }
            Fly(next, k < 1f ? (next - bodies[0].position) / Mathf.Max(1e-4f, dt) : Vector3.zero, 0f, default, 22f);
            Face(planDir);
            if (k < 1f) return;
            Log($"체크메이트 일섬: {cmCut + 1}번째 벰, {longs:0.0} m, 적 {cmThis.Count}명");
            cmFrom = cmTo;
            cmCut++;
            CmNext(cmCut >= Mathf.Clamp(s.cmCuts, 1, CmCutsMask) ? CmStill : CmAim);
        }

        /// <summary>The blade reaches this far past the groove's end and behind its start (m), and this much of a body beside it
        /// counts.</summary>
        const float CmPast = 0.6f, CmBody = 0.15f;

        /// <summary>The sword home: everyone cut goes at once.</summary>
        void CmMate(PawnRushSkillParams s)
        {
            int n = 0, most = 0;
            foreach (var e in UltTargets(s))
            {
                if (e == null || !cmMarks.TryGetValue(e, out var mark) || !(UltFoe(e) || UltDownOk(e))) continue;
                float far = mark.cuts >= 3 ? s.cmThrow3 : mark.cuts == 2 ? s.cmThrow2 : s.cmThrow1;
                Vector3 to = e.FeetPoint + mark.way * far;
                to = DriveFloor(to, 5f, 15f) ?? (s.ultOffEdge ? to : e.FeetPoint);
                to = UltThrowTo(s, e, to);   // (Sword Fight's limit, RagdollPawn.UltLimit.cs)
                n++;
                most = Mathf.Max(most, mark.cuts);
                Fx(SkillFxKind.UltStrike, e, e.bodies[0].position, mark.way, mark.cuts, 1f);
                e.UltThrow(to, 0.75f, 7f, s.cmKnock, this);
                e.LastSkillHit = $"체크메이트 일섬: 칼자국 {mark.cuts}개가 터져 {far:0.0} m";
            }
            cmMarks.Clear();
            Fx(SkillFxKind.DriveLand, null, cmFrom, planDir, n, most);
            FeelHit(null, cmFrom, planDir, FeelUltimate, Mathf.Max(1, n), false);
            Log($"체크메이트 일섬: 칼을 거둠, 적 {n}명");
            EndFlight(Vector3.zero);
            KeepSkillLandingSafe();
            FinishDrive(s);
        }

        /// <summary>Where a cut from <paramref name="from"/> ends: cmLength m on, or short of the board's edge, a rook statue, a wall
        /// or the last floor before a hole.</summary>
        internal static Vector3 CmEnd(PawnRushSkillParams s, Vector3 from, Vector3 dir)
        {
            float longs = s.cmLength, room = QdZoned(s) ? UltRoom(s, from) : 0f;
            if (GdWall(from + Vector3.up * 0.9f, dir, longs + 0.6f, out var wall)) longs = Mathf.Min(longs, Mathf.Max(0f, wall.distance - 0.6f));
            Vector3 best = from;
            for (float d = 0f; d < longs - 1e-3f;)
            {
                d = Mathf.Min(longs, d + 0.25f);
                Vector3 p = from + dir * d;
                if (QdZoned(s))
                {
                    float left = UltRoom(s, p);
                    if (left < 0.3f && left < room) break;
                    room = left;
                }
                if (CmByStatue(s, p, dir)) break;
                var floor = DriveFloor(p, 1.2f, 2f);
                if (floor.HasValue && Mathf.Abs(floor.Value.y - from.y) < 0.8f) best = floor.Value;
            }
            return best;
        }

        /// <summary>At a rook statue's round foot (QdAtStatue), and going to it: the rest of its square is open floor to a cut.</summary>
        static bool CmByStatue(PawnRushSkillParams s, Vector3 p, Vector3 dir) =>
            QdAtStatue(s, p, QdStatueRoom, out Vector3 to) && Vector3.Dot(dir, to) > 0f;

        /// <summary>Her body and the others': <paramref name="cut"/>, a cut begins and she passes through every one near; else those
        /// she is clear of again are solid to her once more.</summary>
        void CmApart(bool cut)
        {
            if (cut)
            {
                foreach (var p in All)
                    if (p != null && p != this && !p.NetworkPuppet && !cmThrough.Contains(p))
                    {
                        IgnorePiece(p, true);
                        cmThrough.Add(p);
                    }
                return;
            }
            if (cmStage == CmDash || cmThrough.Count == 0) return;
            for (int i = cmThrough.Count - 1; i >= 0; i--)
            {
                var p = cmThrough[i];
                if (p != null && Flat(p.bodies[0].position - bodies[0].position).magnitude < 1.15f && Mathf.Abs(p.bodies[0].position.y - bodies[0].position.y) < 2.4f) continue;
                if (p != null) IgnorePiece(p, false);
                cmThrough.RemoveAt(i);
            }
        }

        /// <summary><paramref name="e"/> came back from a fall: no cut in it any more (DriveHitAgainAfterFall).</summary>
        void CmForget(RagdollPawn e) => cmMarks.Remove(e);

        void ClearCheckmateCut()
        {
            cmMarks.Clear();
            foreach (var p in cmThrough) if (p != null) IgnorePiece(p, false);
            cmThrough.Clear();
            if (!cmOn) return;
            cmOn = false;
            EndFlight();
        }
    }
}
