using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Q-궁 여왕 강림 (JY-skill-lab, 2026-11-22, Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6.5): the queen goes anywhere on the
    /// board, and her sacrifice is the brilliant move itself. For 10 s:
    ///
    ///   the flight    she rises 20 m over the course (0.8 s) and flies at 30 m/s where the move keys take her (the
    ///                 camera's way is the keys' way), 20 m over whatever floor is under her (under a ceiling, below it).
    ///   a dive        the left click on a floor point the camera looks at (within 60 m, open sky over it): her shadow
    ///                 there for 1 s while she comes down on it; every enemy within 8 m is thrown 25 m and floored 2.5 s;
    ///                 then she rises again. Three (×1.5 four, ×2 six).
    ///   the sacrifice the right click instead, for her last dive or any before: 16 m round, and the queen is taken (the
    ///                 course sends her to her checkpoint; where there is none she is floored) - the ultimate ends there.
    ///   the end       her time out without it: she comes down where she is, and the judgement.
    ///
    /// planNote: the dives left (low four bits), the stage (QdStageShift: QdFly, QdDive, QdRise, QdDown), QdSacrifice.
    /// planPoint the dive's point. Not seen in Unity yet.
    ///
    /// R1030 ② (Sword Fight's numbers only, SwordFightMatch.RushParams; 사용자 12-08: "궁극기 날 때 조작이 ai 같은 특유의
    /// 느낌"): her flight with weight - she speeds up over about half a second, glides to a stop when the keys let go
    /// (qdBrake), leans into her way and into her swoop (qdLean, through the flight's turn), sways slowly as she hovers
    /// (qdBob) and kicks a little past her height as she rises (qdRiseKick). With them 0 (Pawn Rush) nothing changes.
    /// 다듬기 2 (사용자: "찍을 때 바닥에 떨어져야 하는데 안그렇고 날고 있을 때 판을 떠나면 조작이 이상해져 판 주위로 돌 수 있게
    /// 구역을 세팅해주고 조작을 약간 더 무겁게"): heavier numbers; down on the floor 0.45 s after each dive (qdLandHold); a zone
    /// (qdZone, the board, set every frame by the match / the skill bed) - she flies over the board and a ring round it with
    /// rounded corners, sliding along its edge, at the board's height off it, and every dive (and her coming down at the
    /// end) lands on the board (QdZoneAim).
    /// </summary>
    public partial class RagdollPawn
    {
        public const byte QdDivesMask = 15, QdStageShift = 4, QdSacrifice = 64;
        public const int QdFly = 0, QdDive = 1, QdRise = 2, QdDown = 3;

        int qdStage;
        float qdT;
        bool qdSac, qdTaken, qdFlying;
        Vector3 qdVel, qdFrom;
        Vector3 qdLeanNow;   // R1030 ②: her lean (its way flat, its size in °), eased toward what her flight asks
        float qdHold;        // R1030 ② 다듬기 2: how much longer she stays down on the floor after a dive

        void UpdateQueenDescent(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill(true)) break;
                    BeginDrive(s, PawnRushSkillIds.QueenDescent, s.qdSeconds, s.qdDives, "여왕 강림 — 이동 키로 날기, 좌클릭 내리꽂기, 우클릭 = 퀸 희생");
                    DropHook();
                    DropRope();
                    EndClimbPose();
                    LetGo(0.3f);
                    qdStage = QdRise;
                    qdT = 0f;
                    qdSac = qdTaken = false;
                    qdFlying = true;
                    qdVel = Vector3.zero;
                    qdLeanNow = Vector3.zero;
                    qdHold = 0f;
                    qdFrom = bodies[0].position;
                    QdNote();
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    qdT += dt;
                    grabImmune = Mathf.Max(grabImmune, 0.25f);
                    switch (qdStage)
                    {
                        case QdRise: QdFlyStep(s, dt, true); break;
                        case QdFly: QdFlyStep(s, dt, false); break;
                        case QdDive: QdDiveStep(s, dt); break;
                        default: QdDownStep(s, dt); break;
                    }
                    QdNote();
                    break;
                case PlanPhase.Recovery:
                    if (!qdTaken)
                    {
                        UpdateDriveRecovery(s, dt);
                        break;
                    }
                    // The sacrifice: the blast seen, then she is taken.
                    planTime += dt;
                    if (planTime < s.qdTakenShow) break;
                    Fx(SkillFxKind.UltEnd, null, FeetPoint, planDir, 0);
                    EndTeamUlt(s);
                    if (SkillSendBack != null) SkillSendBack(this);
                    else Knockdown("여왕 강림 (퀸 희생: 퀸이 잡힘)");
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        void QdNote()
        {
            planNote = (byte)(Mathf.Clamp(driveUses, 0, 15) | (Mathf.Clamp(qdStage, 0, 3) << QdStageShift) | (qdSac ? QdSacrifice : 0));
        }

        /// <summary>The height she flies at over a point: 20 m over its floor, below a ceiling over it. R1030 ② 다듬기 2 (Sword
        /// Fight's zone): off the board, or over a floor below it, the board's height.</summary>
        float QdCruise(PawnRushSkillParams s, Vector3 at)
        {
            var floor = DriveFloor(at, 4f, 80f);
            float baseY = floor.HasValue ? floor.Value.y : at.y - s.qdHigh;
            if (QdZoned(s) && (!floor.HasValue || floor.Value.y < s.qdZoneY - 1f)) baseY = s.qdZoneY;
            float want = baseY + s.qdHigh;
            foreach (var h in Physics.RaycastAll(at, Vector3.up, Mathf.Max(0f, want - at.y) + 3f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<RagdollPawn>() == null) want = Mathf.Min(want, h.point.y - 2.5f);
            return want;
        }

        /// <summary>R1030 ② 다듬기 2: Sword Fight gives her a zone (qdZone: the board); Pawn Rush none.</summary>
        static bool QdZoned(PawnRushSkillParams s) => s != null && s.qdZone.width > 0f && s.qdZone.height > 0f;

        /// <summary>R1030 ② 다듬기 2 (사용자: "날고 있을 때 판을 떠나면 조작이 이상해져 판 주위로 돌 수 있게 구역을 세팅"):
        /// <paramref name="p"/> kept inside her zone - the board grown by qdZoneMargin, its corners rounded by qdZoneRound so
        /// she glides round them - and the part of her speed that would take her out of it taken off, so she slides along
        /// its edge and can fly round the board.</summary>
        Vector3 QdKeepInZone(PawnRushSkillParams s, Vector3 p)
        {
            if (!QdZoned(s)) return p;
            Rect z = s.qdZone;
            float m = Mathf.Max(0f, s.qdZoneMargin);
            float round = Mathf.Clamp(s.qdZoneRound, 0.01f, Mathf.Min(z.width, z.height) * 0.5f + m);
            Vector3 inner = new Vector3(Mathf.Clamp(p.x, z.xMin - m + round, z.xMax + m - round), p.y,
                Mathf.Clamp(p.z, z.yMin - m + round, z.yMax + m - round));
            Vector3 d = Flat(p - inner);
            float far = d.magnitude;
            if (far <= round) return p;
            Vector3 n = d / far;
            float outward = Vector3.Dot(qdVel, n);
            if (outward > 0f) qdVel -= n * outward;
            Vector3 kept = inner + n * round;
            kept.y = p.y;
            return kept;
        }

        /// <summary>A rook statue's foot (SF_Prop_Rook, 1.45 m across whatever the board's size), and the room a piece needs beside
        /// it (m).</summary>
        public const float QdStatueFoot = 0.73f, QdStatueRoom = 0.27f;

        /// <summary>Whether <paramref name="p"/> is within <paramref name="room"/> m of a rook statue's round foot (<paramref name="to"/>
        /// its middle from there, flat). What keeps the ultimates off a statue goes by this and not by its whole square, whose
        /// corners and sides are open floor (the user 2027-01-01: "퀸 이런데는 왜 못가 직선 경로가 열려 있는데", and for the other
        /// pieces "마찬가지면 룩 석상만큼 고쳐"). Never in Pawn Rush.</summary>
        public static bool QdAtStatue(PawnRushSkillParams s, Vector3 p, float room, out Vector3 to)
        {
            to = default;
            if (s == null || s.qdKeepOff == null) return false;
            float near = QdStatueFoot + room;
            foreach (var r in s.qdKeepOff)
            {
                to = new Vector3(r.center.x - p.x, 0f, r.center.y - p.z);
                if (to.sqrMagnitude < near * near) return true;
            }
            return false;
        }

        /// <summary>R1030 ② 다듬기 2: where a dive comes down in Sword Fight - on the board: a point off it (looking past its
        /// edge, or at the ground below) moved onto its nearest edge (0.3 m in), at the floor there or the board's height.
        /// Pawn Rush's point as it is. The flight (the host) and her aim (her screen) both use it.</summary>
        public static Vector3 QdZoneAim(PawnRushSkillParams s, Vector3 p)
        {
            if (!QdZoned(s)) return p;
            Rect z = s.qdZone;
            const float inset = 0.3f;
            var q = new Vector3(Mathf.Clamp(p.x, z.xMin + inset, z.xMax - inset), p.y, Mathf.Clamp(p.z, z.yMin + inset, z.yMax - inset));
            // R1038 ② 다듬기 3: off a rook statue no ultimate comes down on - straight out from it, to just beside its foot.
            if (QdAtStatue(s, q, QdStatueRoom, out Vector3 statue))
            {
                Vector3 mid = q + statue, off = statue.sqrMagnitude > 1e-4f ? -statue.normalized
                    : Flat(new Vector3(z.center.x, 0f, z.center.y) - mid).normalized;
                mid += off * (QdStatueFoot + QdStatueRoom);
                q.x = mid.x;
                q.z = mid.z;
            }
            if (Flat(q - p).sqrMagnitude > 1e-6f || p.y < s.qdZoneY - 1f)
            {
                var f = DriveFloor(q, 3f, 6f);
                q.y = f.HasValue && f.Value.y >= s.qdZoneY - 1f ? f.Value.y : s.qdZoneY;
            }
            return q;
        }

        /// <summary>R1030 ② (Sword Fight, qdLean): ease her lean toward <paramref name="want"/> (flat, its size in °) and hand
        /// it to the flight as a turn about the flat axis across it (the top of her body toward its way); none in Pawn Rush.</summary>
        void QdLean(PawnRushSkillParams s, Vector3 want, float dt, out float turn, out Vector3 axis)
        {
            turn = 0f;
            axis = default;
            if (s.qdLean <= 0f) return;
            want = Flat(want);
            if (want.magnitude > s.qdLean * 1.8f) want = want.normalized * s.qdLean * 1.8f;
            qdLeanNow = Vector3.Lerp(qdLeanNow, want, 1f - Mathf.Exp(-6f * dt));
            float size = qdLeanNow.magnitude;
            if (size < 0.5f) return;
            turn = size;
            axis = Vector3.Cross(Vector3.up, qdLeanNow / size);
        }

        /// <summary>The rise's height share at <paramref name="t"/> (0..1): Pawn Rush's smooth lift, or (qdRiseKick, Sword
        /// Fight) a launch - fast off the floor, a little past her height, settling onto it at the end.</summary>
        static float QdRiseCurve(PawnRushSkillParams s, float t)
        {
            t = Mathf.Clamp01(t);
            if (s.qdRiseKick <= 0f) return Smooth01(t);
            float launch = 1f - (1f - t) * (1f - t) * (1f - t);
            return launch + s.qdRiseKick * Mathf.Sin(Mathf.PI * t) * t;
        }

        void QdFlyStep(PawnRushSkillParams s, float dt, bool rising)
        {
            if (rising && qdHold > 0f)
            {
                // R1030 ② 다듬기 2 (사용자: "찍을 때 바닥에 떨어져야 하는데 안그렇고"; Sword Fight, qdLandHold): down on the
                // floor for a moment after a dive, upright, before she rises (she used to rise the very step she landed).
                qdHold -= dt;
                qdT = 0f;
                QdLean(s, Vector3.zero, dt, out float stand, out Vector3 standAxis);
                Fly(qdFrom, Vector3.zero, stand, standAxis, 20f);
                TakeClick();
                TakeRight();
                return;
            }
            Vector3 at = bodies[0].position, keys = Flat(skillMoveRaw);
            Vector3 wantVel = (keys.sqrMagnitude > 1f ? keys.normalized : keys) * s.qdSpeed;
            Vector3 wasVel = qdVel;
            // R1030 ② (Sword Fight, qdBrake): letting go of the keys she glides to a stop rather than stopping dead.
            float rate = keys.sqrMagnitude < 0.01f && s.qdBrake > 0f ? s.qdBrake : s.qdAccel;
            qdVel = Vector3.MoveTowards(qdVel, wantVel, rate * dt);
            Vector3 move = qdVel * dt;
            if (move.sqrMagnitude > 1e-6f && GdWall(at, move.normalized, move.magnitude + 0.8f, out var wall) && wall.normal.y < 0.6f)
            {
                Vector3 n = Flat(wall.normal);
                if (n.sqrMagnitude > 1e-4f) qdVel = Vector3.ProjectOnPlane(qdVel, n.normalized);
                move = qdVel * dt;
            }
            // R1030 ② 다듬기 2 (Sword Fight): kept inside her zone round the board, sliding along its edge.
            Vector3 next = QdKeepInZone(s, at + move);
            if (qdVel.sqrMagnitude > 1f) planDir = FlatDir(qdVel);
            float cruise = QdCruise(s, next);
            // R1030 ② (Sword Fight, qdBob): a slow sway up and down while she hovers (1.7 s a sway).
            if (!rising && s.qdBob > 0f) cruise += s.qdBob * Mathf.Sin(planTime * (2f * Mathf.PI / 1.7f));
            float y = rising ? Mathf.LerpUnclamped(qdFrom.y, cruise, QdRiseCurve(s, qdT / s.qdRiseTime)) : Mathf.MoveTowards(at.y, cruise, s.qdClimb * dt);
            next.y = y;
            // R1030 ② (Sword Fight, qdLean): she leans into her way as she goes, more while she speeds up or turns.
            Vector3 accel = (qdVel - wasVel) / Mathf.Max(1e-4f, dt);
            QdLean(s, (qdVel / Mathf.Max(1f, s.qdSpeed) + accel / Mathf.Max(1f, s.qdAccel) * 0.6f) * s.qdLean, dt, out float turn, out Vector3 axis);
            Fly(next, (next - at) / Mathf.Max(1e-4f, dt), turn, axis, 18f);
            if (rising)
            {
                if (qdT >= s.qdRiseTime)
                {
                    qdStage = QdFly;
                    qdT = 0f;
                }
                TakeClick();
                TakeRight();
                return;
            }
            if (DriveLeft <= 0f)
            {
                QdToDown(s);
                return;
            }
            bool click = TakeClick(), sacrifice = TakeRight();
            if ((!click && !sacrifice) || driveUses <= 0) return;
            // R1030 ② 다듬기 2 (Sword Fight): a dive always comes down on the board.
            Vector3 point = QdZoneAim(s, DriveAimPoint(this, AimDir(), s.qdReach, out _));
            if (!SkyOver(point, Mathf.Max(4f, at.y - point.y - 3f)))
            {
                Fx(SkillFxKind.SkillFail, null, point, planDir, (int)PieceKind.Queen);
                Log("여왕 강림: 지붕 밑에는 못 내리꽂음");
                return;
            }
            qdSac = sacrifice;
            qdStage = QdDive;
            qdT = 0f;
            qdFrom = at;
            planPoint = point;
            planDir = FlatDir(point - at);
            driveUses--;
            Fx(SkillFxKind.DriveWarn, null, point, planDir, qdSac ? 2 : 1, qdSac ? s.qdSacRadius : s.qdRadius);
            Log(qdSac ? "여왕 강림: 퀸 희생!" : $"여왕 강림: 내리꽂기 (남은 {driveUses}번)");
        }

        void QdDiveStep(PawnRushSkillParams s, float dt)
        {
            TakeClick();
            TakeRight();
            Vector3 at = bodies[0].position, to = planPoint + Vector3.up * standHeight;
            float u = Mathf.Clamp01((qdT + dt) / s.qdDiveTime);
            // A swoop: over the point first, then straight down on it, faster and faster.
            Vector3 over = new Vector3(to.x, Mathf.Max(qdFrom.y, to.y + 6f), to.z);
            float flat = Smooth01(Mathf.Clamp01(u / 0.6f)), down = u * u * u;
            Vector3 next = Vector3.Lerp(Vector3.Lerp(qdFrom, over, flat), to, down);
            if (qdT + dt < s.qdDiveTime)
            {
                // R1030 ② (Sword Fight, qdLean): she leans hard into the swoop and straightens, feet first, as she comes down.
                Vector3 swoop = (next - at) / Mathf.Max(1e-4f, dt);
                QdLean(s, Flat(swoop) / Mathf.Max(1f, s.qdSpeed) * s.qdLean * (1f - u * u), dt, out float turn, out Vector3 axis);
                Fly(next, swoop, turn, axis, 20f);
                return;
            }
            // The impact.
            Fly(to, (to - at) / Mathf.Max(1e-4f, dt), 0f, default, 20f);
            float radius = qdSac ? s.qdSacRadius : s.qdRadius;
            Vector3 c = planPoint;
            int n = 0;
            foreach (var e in UltTargets(s))
            {
                // (R1049, Sword Fight only - DriveFoe: the dive and the sacrifice leave one driving its own ultimate alone, and
                // take one that is knocked down too.)
                if (!DriveFoe(e)) continue;
                Vector3 d = Flat(e.FeetPoint - c);
                if (d.magnitude > radius || Mathf.Abs(e.FeetPoint.y - c.y) > 4f) continue;
                driveHit.Add(e);
                n++;
                Vector3 away = d.sqrMagnitude > 0.04f ? d.normalized : planDir;
                // JY-sword-rework (ultOffEdge, Sword Fight only): off the board too - Pawn Rush keeps its piece where it stood.
                var floor = DriveFloor(e.FeetPoint + away * s.qdThrow, 5f, 15f) ?? (s.ultOffEdge ? e.FeetPoint + away * s.qdThrow : e.FeetPoint);
                floor = UltThrowTo(s, e, floor);   // (Sword Fight's limit, RagdollPawn.UltLimit.cs)
                Fx(SkillFxKind.UltStrike, e, e.bodies[0].position, away, driveHit.Count, qdSac ? 1f : 0f);
                // (R1049, ultHitsDowned: one that was down already is thrown there as a body, not carried upright - UltThrow.)
                e.UltThrow(floor, 0.75f, 7f, s.qdKnock, this);
                e.LastSkillHit = qdSac ? $"여왕 강림: 퀸 희생에 {s.qdThrow:0} m" : $"여왕 강림: 내리꽂기에 {s.qdThrow:0} m";
            }
            Fx(SkillFxKind.DriveLand, null, c, planDir, n, radius);
            FeelHit(null, c, planDir, FeelUltimate, Mathf.Max(1, n), false);
            Log($"여왕 강림: {(qdSac ? "퀸 희생" : "내리꽂기")} 둘레 {radius:0} m 적 {n}명");
            if (qdSac)
            {
                EndFlight(Vector3.zero);
                qdFlying = false;
                qdTaken = true;
                FinishDrive(s);
                return;
            }
            qdStage = QdRise;
            qdT = 0f;
            qdFrom = to;
            qdVel = Vector3.zero;
            qdHold = Mathf.Max(0f, s.qdLandHold);   // R1030 ② 다듬기 2: down on the floor a moment first (Sword Fight)
        }

        void QdToDown(PawnRushSkillParams s)
        {
            qdStage = QdDown;
            qdT = 0f;
            qdFrom = bodies[0].position;
            planPoint = DriveFloor(qdFrom, 2f, 80f) ?? qdFrom - Vector3.up * 20f;
            // R1030 ② 다듬기 2 (Sword Fight): her time out over the ring round the board, she comes down on its edge.
            planPoint = QdZoneAim(s, planPoint);
        }

        void QdDownStep(PawnRushSkillParams s, float dt)
        {
            TakeClick();
            TakeRight();
            Vector3 at = bodies[0].position, to = planPoint + Vector3.up * standHeight;
            float u = Mathf.Clamp01((qdT + dt) / s.qdDownTime);
            Vector3 next = Vector3.Lerp(qdFrom, to, Smooth01(u));
            if (u < 1f)
            {
                QdLean(s, Vector3.zero, dt, out float turn, out Vector3 axis);   // R1030 ②: upright again as she comes down
                Fly(next, (next - at) / Mathf.Max(1e-4f, dt), turn, axis, 18f);
                return;
            }
            EndFlight(Vector3.zero);
            KeepSkillLandingSafe();
            qdFlying = false;
            Fx(SkillFxKind.DriveState, null, planPoint, planDir, QdDown, 0f);
            FinishDrive(s);
        }

        static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        void ClearQueenDescent()
        {
            if (!qdFlying) return;
            qdFlying = false;
            EndFlight();
        }
    }
}
