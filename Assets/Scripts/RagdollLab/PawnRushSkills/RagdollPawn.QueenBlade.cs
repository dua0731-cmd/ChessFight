using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.RagdollLab.QueenBladeTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30): the queen's greatsword, 연속 체크 - one key, five steps. Each is ONE heavy blow with a breath of its own ("쾅! 쾅!
    /// 쾅! 쾅! 쾅!!!!"): a wind-up anyone sees coming, the blow, a pause with it; and no two look alike, yet each takes over what the one
    /// before it has made ("동작 하나하나가 완전히 다르고 액션도 다른 형태인데 연계가 되면서 멋있게"): heaped up, struck off, kept in the air, knocked together,
    /// flattened. No whirls, no crescents, no sword dragged behind ("몬스터 헌터 느낌으로 가지 말자"). A step that strikes somebody opens the next
    /// (the same key within <see cref="QueenBladeTuning.Window"/>); one that strikes nobody, or a tackle that floors her in a wind-up or a
    /// pause, ends it, and the cooldown runs.
    ///   1 오픈 파일       the sword across before her like a bulldozer's blade: whoever is in the way ends in one heap.
    ///   2 캡처           the heap struck off like a ball, high up.
    ///   3 퍼페추얼 체크    a leap in under them and the floor struck: they bounce, and bounce, and cannot come down.
    ///   4 퀸 희생         she throws her sword up into the sky and goes after them herself, crown first: knocked together into one ball
    ///                    in the air. Her hands are empty: the moment to tackle her.
    ///   5 체크메이트       the sword comes down as large as a tower, stands, and is tipped over onto the ball like a king laid down.
    /// The host runs it all. Every PC draws it from the skill's state (planNote: the step, <see cref="QbReadyNote"/> and the rest;
    /// planPoint, planDir) and the QueenBlade moments (<see cref="QueenBladeFx"/>), PawnRushSkillFx.QueenBlade*.cs.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>planNote: the step (1..5); the next one may be played now; it hit somebody; the sword stands up as the tower.</summary>
        const int QbStepMask = 7, QbReadyNote = 8, QbWonNote = 32, QbTowerNote = 64;

        /// <summary>The combo's step under way (0: none), for any PC.</summary>
        public int QueenBladeStep => PlanSkill == PawnRushSkillIds.QueenBlade ? planNote & QbStepMask : 0;
        /// <summary>The skill key plays the next step now.</summary>
        public bool QueenBladeReady => QueenBladeStep > 0 && planPhase == PlanPhase.Recovery && (planNote & QbReadyNote) != 0;
        public bool QueenBladeTower => QueenBladeStep == 5 && (planNote & QbTowerNote) != 0;
        /// <summary>Her own camera stands back for the tower (OrbitCamera.StandBack: degrees wider, metres further back, metres higher), so
        /// that she sees all of it.</summary>
        public Vector3 CameraStandBack => QueenBladeTower ? new Vector3(10f, 4f, 1.4f) : Vector3.zero;

        /// <summary>A bump with another body does not floor her at it: those she threw up come down on her head (OnPartCollision). A tackle
        /// does.</summary>
        bool QueenBladeBumpProof => activeSkill == PawnRushSkillIds.QueenBlade && planPhase != PlanPhase.None;

        /// <summary>One the third step keeps bouncing: how often still, and since when it is in the air.</summary>
        sealed class QbBall { public RagdollPawn who; public int left; public float since; }
        /// <summary>One held in the heap before the blade, or in the ball in the air: its place there, and since when.</summary>
        sealed class QbHeld { public RagdollPawn who; public int spot; public float age; }

        readonly List<QbBall> qbBalls = new List<QbBall>();
        readonly List<QbHeld> qbHeld = new List<QbHeld>();
        readonly List<RagdollPawn> qbRoute = new List<RagdollPawn>();
        readonly HashSet<RagdollPawn> qbStruck = new HashSet<RagdollPawn>();
        bool qbNext;
        int qbChecks, qbRam;
        float qbHips, qbReach, qbRamAt, qbRamTime, qbLean;
        Vector3 qbFrom, qbHeap, qbHeapDir, qbBall;

        void QbForget()
        {
            qbBalls.Clear();
            qbHeld.Clear();
            qbRoute.Clear();
            qbStruck.Clear();
            qbNext = false;
            qbChecks = 0;
            qbLean = 0f;
        }

        // ---- those she holds: the heap, the ball

        /// <summary>All of them let go, at <paramref name="v"/>.</summary>
        void QbDropAll(Vector3 v, float lies)
        {
            foreach (var c in qbHeld)
            {
                if (c.who == null || c.who.State != PawnState.Ragdoll) continue;
                c.who.EndFlight(v + Random.insideUnitSphere * 0.5f);
                c.who.Knockdown("퀸 대검", lies);
            }
            qbHeld.Clear();
        }

        void QbHold(RagdollPawn o)
        {
            foreach (var c in qbHeld)
                if (c.who == o) return;
            int spot = 0;
            for (bool taken = true; taken; )
            {
                taken = false;
                foreach (var c in qbHeld)
                    if (c.spot == spot) taken = true;
                if (taken) spot++;
            }
            qbHeld.Add(new QbHeld { who = o, spot = spot });
        }

        static void QbTumble(RagdollPawn o, Vector3 spin, float rate, float dt)
        {
            foreach (var rb in o.bodies)
                if (rb != null && !rb.isKinematic) rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, spin, 1f - Mathf.Exp(-rate * dt));
        }

        /// <summary>Each in its place: round <paramref name="at"/>, <paramref name="dir"/> ahead. <paramref name="speed"/>: the heap on its way (0:
        /// it lies there, legs kicking). <paramref name="ball"/>: in the air, slowly turning.</summary>
        void QbKeep(Vector3 at, Vector3 dir, float speed, bool ball, float dt)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            bool goes = speed > 0.1f;
            for (int i = qbHeld.Count - 1; i >= 0; i--)
            {
                var c = qbHeld[i];
                if (c.who == null || c.who.State != PawnState.Ragdoll || c.who.Floating || c.who.NetworkPuppet)
                {
                    qbHeld.RemoveAt(i);
                    continue;
                }
                c.age += dt;
                Vector3 spot = ball ? Quaternion.Euler(0f, Time.fixedTime * 70f, 0f) * T.BallSpot(c.spot) : T.HeapSpot(c.spot);
                float hop = goes ? 0.13f * Mathf.Abs(Mathf.Sin(planTime * 13f + c.spot * 2.1f)) : ball ? 0.08f * Mathf.Sin(Time.fixedTime * 5f + c.spot) : 0f;
                Vector3 to = ball ? at + spot + Vector3.up * hop : at + right * spot.x + Vector3.up * (spot.y + hop) + dir * spot.z;
                if (ball && qbLean > 12f)
                {
                    // The tower comes down on them: along under the blade, one beside the other, lower and lower.
                    float l = Mathf.Clamp(T.SacBack - T.MateAhead + 0.3f + (i - (qbHeld.Count - 1) * 0.5f) * 0.85f, 0.8f, T.MateLong - 0.4f);
                    Vector3 row = planPoint + planDir * l + right * (i % 2 == 0 ? 0.28f : -0.28f);
                    row.y = to.y;
                    to = Vector3.Lerp(to, row, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12f, 55f, qbLean)));
                    l = Mathf.Max(0.1f, Vector3.Dot(to - planPoint, planDir));
                    to.y = Mathf.Min(to.y, planPoint.y + Mathf.Max(0.3f, l / Mathf.Tan(qbLean * Mathf.Deg2Rad) - 0.5f));
                }
                c.who.Knockdown("퀸 대검", 0.4f);
                c.who.Fly(to, dir * speed, 0f, default, Mathf.Lerp(5f, goes ? 13f : 9f, Mathf.Clamp01(c.age / 0.25f)));
                if (goes) QbTumble(c.who, right * (9f + 2f * (c.spot % 3)), 5f, dt);
                else QbTumble(c.who, dir * (3.5f * Mathf.Sin(Time.fixedTime * 9f + c.spot * 1.7f)) + (ball ? Vector3.up * 1.2f : Vector3.zero), 4f, dt);
            }
        }

        /// <summary>One the sword can take: any enemy in play, on its feet, down or in the air (UltFoe: only standing ones).</summary>
        bool QbFoe(RagdollPawn o) =>
            o != null && o != this && IsEnemyOf(o) && !o.NetworkPuppet && !o.SkillUntargetable && !o.Floating && !UltSpared(o);

        void QbTell(int what, RagdollPawn target, Vector3 at, Vector3 dir, float size = 0f, Vector3 normal = default) =>
            Fx(SkillFxKind.QueenBlade, target, at, dir, what, size, normal);

        /// <summary>The blade on <paramref name="o"/>: the rules every skill's hit goes by (SkillHit), then - floored by it, or down
        /// already - its whole body off at <paramref name="v"/>, tumbling at <paramref name="spin"/> (rad/s), lying
        /// <paramref name="lies"/> seconds where it lands. "체크!" either way. False: it did not go (a guard, a giant).</summary>
        bool QbHit(RagdollPawn o, Vector3 v, Vector3 spin, float lies, string cause, int what)
        {
            string said = SkillHit(o, v, true, cause, false, lies);
            if (said == "대상 아님" || said == "멈춤" || said == "거인") return false;
            planNote |= QbWonNote;
            qbChecks++;
            Vector3 at = o.bodies[(int)BodyId.Chest].position;
            QbTell(what, o, at, v.sqrMagnitude > 1e-4f ? v.normalized : FlatDir(facing), v.magnitude, new Vector3(qbChecks, 0f, 0f));
            if (!skillHitFloored) return false;
            // (As SkillHit throws: by its weight and its hindrance, a hindrance's longer throw no farther than 12 m.)
            QbFling(o, o.CapAmplified4(v * o.PushScale, v * (o.PushScale / Mathf.Max(0.01f, o.CcPushScale))), spin, lies);
            return true;
        }

        /// <summary>The whole body set flying, turning over as it goes.</summary>
        static void QbFling(RagdollPawn o, Vector3 v, Vector3 spin, float lies)
        {
            if (o.flight) o.EndFlight();
            o.Knockdown("퀸 대검", lies);   // (down already: its lying is counted anew)
            Vector3 c = o.bodies[0].position;
            foreach (var rb in o.bodies)
            {
                if (rb.isKinematic) continue;
                rb.linearVelocity = v + Vector3.Cross(spin, rb.position - c);
                rb.angularVelocity = spin;
            }
        }

        /// <summary>How hard a limp body is pulled down on its way up and on its way down (PawnRushGravity).</summary>
        void QbPull(out float rising, out float falling)
        {
            var q = PawnRushPhysics;
            rising = Mathf.Max(0.01f, -Physics.gravity.y) * (q != null ? Mathf.Max(1f, q.gravityScale) : 1f);
            falling = rising * (q != null ? Mathf.Max(1f, q.fallGravity) : 1f);
        }

        /// <summary>The throw that tops out <paramref name="high"/> metres up and comes down <paramref name="dist"/> metres off (ThrowArc goes by
        /// plain gravity, and so falls short of both).</summary>
        Vector3 QbArc(Vector3 way, float dist, float high) => QbArc(way, dist, high, out _);

        Vector3 QbArc(Vector3 way, float dist, float high, out float air)
        {
            QbPull(out float rising, out float falling);
            high = Mathf.Max(0.05f, high);
            float up = Mathf.Sqrt(2f * rising * high);
            air = up / rising + Mathf.Sqrt(2f * high / falling);
            return FlatDir(way) * (dist / air) + Vector3.up * up;
        }

        static Vector3 QbAnyTurn(Vector3 way, float most)
        {
            // Head over heels along the way it goes, off the axis a little: no two alike.
            Vector3 axis = Vector3.Cross(Vector3.up, FlatDir(way));
            return (axis + Random.insideUnitSphere * 0.55f).normalized * (most * Random.Range(0.75f, 1.15f)) * (Random.value < 0.5f ? 1f : -1f);
        }

        void QbTurnToAim(float rate, float dt) => facing = FlatDir(Vector3.RotateTowards(FlatDir(facing), AimFlat(), rate * Mathf.Deg2Rad * dt, 0f));

        // ---------------------------------------------------------------- the five steps

        void UpdateQueenBlade(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                SkillUses++;
                QbForget();
                QbBegin(1);
                return;
            }
            if (HoldBreaks4)
            {
                // Flat or bound, nobody swings a greatsword (R1034, skill priority §4-6).
                QbOver(s);
                return;
            }
            planTime += dt;
            QbBounce(dt);
            int step = planNote & QbStepMask;
            // What the last step made waits for the next: the heap where it was pushed to, the ball in the air before her.
            if (step == 1 && planPhase == PlanPhase.Recovery || step == 2 && planPhase == PlanPhase.Windup) QbKeep(qbHeap, qbHeapDir, 0f, false, dt);
            else if (step == 4 || step == 5 && planPhase != PlanPhase.Recovery) QbKeep(qbBall, FlatDir(facing), 0f, true, dt);
            if (press) qbNext = true;   // (pressed early: it goes as soon as it may)
            switch (planNote & QbStepMask)
            {
                case 1: QbOpenFile(dt); break;
                case 2: QbCapture(); break;
                case 3: QbPerpetual(dt); break;
                case 4: QbSacrifice(dt); break;
                default: QbCheckmate(s, dt); return;
            }
            if (planPhase == PlanPhase.Recovery) QbWait(s);
        }

        static readonly string[] QbNames = { "", "오픈 파일", "캡처", "퍼페추얼 체크", "퀸 희생", "체크메이트" };

        void QbBegin(int step)
        {
            planNote = (byte)(step | (step == 5 ? QbTowerNote : 0));
            planPhase = PlanPhase.Windup;
            planTime = 0f;
            qbNext = false;
            qbStruck.Clear();
            SkillDetail = $"연속 체크 {step}/5: {QbNames[step]}";
            Vector3 feet = FeetPoint;
            planPoint = feet;
            planDir = step == 1 ? AimFlat() : FlatDir(facing);
            if (step == 5) planPoint = QbMateFoot();
            int what = step == 1 ? QueenBladeFx.FileWind : step == 2 ? QueenBladeFx.CapWind : step == 3 ? QueenBladeFx.DrumWind : step == 4 ? QueenBladeFx.SacWind : QueenBladeFx.MateRaise;
            QbTell(what, null, feet, planDir, step == 1 ? T.FileWind : step == 2 ? T.CapWind : step == 3 ? T.DrumWind : step == 4 ? T.SacWind : T.RaiseTime);
        }

        /// <summary>A step is over: did it strike somebody, the key plays the next; else she stands there a moment, and that was it.</summary>
        void QbAfter()
        {
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
            bool won = (planNote & QbWonNote) != 0;
            if (won) planNote |= QbReadyNote;
            else QbTell(QueenBladeFx.Miss, null, FeetPoint, FlatDir(facing), planNote & QbStepMask);
            SkillDetail = won ? $"연속 체크: 한 번 더 누르면 {QbNames[Mathf.Min(5, (planNote & QbStepMask) + 1)]}!" : "연속 체크 끊김 (아무도 안 맞음)";
        }

        void QbWait(PawnRushSkillParams s)
        {
            // The weight of it: she stands there with it a moment, whatever is pressed.
            if (planTime < T.Hold) HoldStill(0.05f);
            int step = planNote & QbStepMask;
            if ((step == 3 || step == 4) && planTime < 0.4f) QbPlanted();
            if ((planNote & QbReadyNote) != 0)
            {
                if (qbNext && planTime >= T.Hold)
                {
                    QbBegin((planNote & QbStepMask) + 1);
                    return;
                }
                if (planTime < T.Window) return;
            }
            else
            {
                float stuck = (planNote & QbStepMask) == 4 ? T.SacMissed : T.Missed;
                if (planTime < stuck)
                {
                    HoldStill(0.05f);
                    return;
                }
            }
            QbOver(s);
        }

        void QbOver(PawnRushSkillParams s)
        {
            QbTell(QueenBladeFx.Over, null, FeetPoint, FlatDir(facing), planNote & QbStepMask);
            QbDropAll(Vector3.zero, 0.3f);
            EndPlanSkill();
            StartCooldown(SetFourCooldown(PawnRushSkillIds.QueenBlade, s));
        }

        /// <summary>How far the floor goes on from her feet that way, up to a wall or a drop.</summary>
        float QbClear(Vector3 dir, float most)
        {
            Vector3 feet = FeetPoint;
            if (SolidRay(feet + Vector3.up * 0.6f, dir, most, out var wall)) most = Mathf.Max(0f, wall.distance - 0.3f);
            for (float l = 0.8f; l < most; l += 0.6f)
                if (!SolidRay(feet + dir * l + Vector3.up * 0.8f, Vector3.down, 2.2f, out _)) return l - 0.5f;
            return most;
        }

        Vector3 QbFloor(Vector3 at, float deep = 2f)
        {
            if (SolidRay(at + Vector3.up * 1f, Vector3.down, 1f + deep, out var floor)) at.y = floor.point.y;
            return at;
        }

        // ---- 1 오픈 파일: all in the way into one heap

        void QbOpenFile(float dt)
        {
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                QbTurnToAim(T.WindTurn, dt);
                planDir = FlatDir(facing);
                if (planTime < T.FileWind) return;
                qbFrom = bodies[0].position;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                skillDir = planDir;
                StartDash(T.FileStart, T.FileDist / T.FileSpeed);
                QbTell(QueenBladeFx.FileGo, null, FeetPoint, planDir, T.FileDist / T.FileSpeed);
                return;
            }
            if (planPhase != PlanPhase.Active) return;
            skillDir = planDir;
            dashBase = Mathf.Lerp(T.FileStart, T.FileSpeed, Mathf.Clamp01(planTime / 0.12f));
            float gone = Vector3.Dot(Flat(bodies[0].position - qbFrom), planDir);
            bool edge = EdgeAhead4(planDir, 0.75f);
            // The heap is between her and the wall.
            bool wall = SolidRay(Chest, planDir, 0.75f + (qbHeld.Count > 0 ? 0.75f : 0f), out var face) && Vector3.Dot(face.normal, -planDir) > 0.5f;
            if (edge || wall || gone >= T.FileDist || planTime > T.FileDist / T.FileSpeed + 0.5f)
            {
                HaltDash();
                qbHeapDir = planDir;
                qbHeap = QbHeapFloor(bodies[0].position + planDir * (T.HeapAhead + (wall ? -0.1f : 0.15f)));
                // An edge: she stops on the brink, they do not.
                if (edge) QbDropAll(planDir * 6f + Vector3.up * 2.6f, 0.4f);
                QbTell(QueenBladeFx.FileEnd, null, FeetPoint + planDir * T.HeapAhead, planDir, qbHeld.Count);
                QbAfter();
                return;
            }
            DriveDash(dt);
            skillGrace = Mathf.Max(skillGrace, 0.12f);
            Vector3 me = bodies[0].position, right = Vector3.Cross(Vector3.up, planDir);
            foreach (var o in All)
            {
                if (!QbFoe(o) || qbStruck.Contains(o)) continue;
                Vector3 off = o.bodies[0].position - me;
                float along = Vector3.Dot(off, planDir), across = Vector3.Dot(off, right);
                if (along < -0.1f || along > T.FileAhead + (qbHeld.Count > 0 ? 0.5f : 0f) || Mathf.Abs(across) > T.FileHalf || off.y < -T.FileLow || off.y > T.FileOver || !InSight4(o)) continue;
                qbStruck.Add(o);
                if (QbHit(o, planDir * (dashBase * 0.9f) + Vector3.up * 1.8f, right * 9f, 1f, "오픈 파일", QueenBladeFx.FileHit)) QbHold(o);
            }
            QbKeep(QbHeapFloor(me + planDir * T.HeapAhead), planDir, dashBase, false, dt);
        }

        Vector3 QbHeapFloor(Vector3 at)
        {
            at.y = SolidRay(at + Vector3.up * 0.45f, Vector3.down, 1.8f, out var under) ? under.point.y : FeetPoint.y;
            return at;
        }

        // ---- 2 캡처: the heap struck off

        void QbCapture()
        {
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                QbTurnToAim(T.WindTurn, Time.fixedDeltaTime);
                if (planTime < T.CapWind) return;
                planDir = FlatDir(facing);
                planPhase = PlanPhase.Active;
                planTime = 0f;
                planPoint = FeetPoint;
                QbTell(QueenBladeFx.CapSwing, null, planPoint, planDir, T.CapTime);
                qbHeld.Clear();
                foreach (var o in All)
                {
                    if (!QbFoe(o)) continue;
                    Vector3 off = o.bodies[0].position - planPoint;
                    float d = Flat(off).magnitude;
                    if (d > T.CapReach || (d > 0.4f && Vector3.Angle(planDir, Flat(off)) > T.CapCone) || off.y < -T.CapLow || off.y > T.CapOver) continue;
                    // As one lump, up more than away; each turning its own way.
                    Vector3 way = Quaternion.Euler(0f, Random.Range(-16f, 16f), 0f) * planDir;
                    QbHit(o, QbArc(way, T.CapOut * Random.Range(0.75f, 1.2f), T.CapHigh * Random.Range(0.82f, 1.12f)), QbAnyTurn(way, 20f), 2.6f, "캡처", QueenBladeFx.CapHit);
                }
                return;
            }
            if (planPhase != PlanPhase.Active) return;
            HoldStill(0.05f);
            skillGrace = Mathf.Max(skillGrace, 0.12f);
            if (planTime >= T.CapTime) QbAfter();
        }

        // ---- 3 퍼페추얼 체크: in under them, the floor struck

        void QbPerpetual(float dt)
        {
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                QbTurnToAim(T.WindTurn, dt);
                if (planTime < T.DrumWind) return;
                planDir = FlatDir(facing);
                qbFrom = bodies[0].position;
                qbHips = qbFrom.y - FeetPoint.y;
                // Where most of them are: those lying or flying about count double.
                Vector3 best = qbFrom + planDir * T.DrumEmpty;
                float most = 0f;
                foreach (var o in All)
                {
                    if (!QbFoe(o)) continue;
                    Vector3 off = Flat(o.bodies[0].position - qbFrom);
                    if (off.magnitude > T.DrumFar || (off.magnitude > 1.5f && Vector3.Angle(planDir, off) > 100f)) continue;
                    float n = o.State == PawnState.Ragdoll ? 2f : 1f;
                    foreach (var q in All)
                        if (q != o && QbFoe(q) && Flat(q.bodies[0].position - o.bodies[0].position).magnitude < T.DrumReach * 0.7f) n += q.State == PawnState.Ragdoll ? 2f : 1f;
                    if (n > most) { most = n; best = o.bodies[0].position; }
                }
                Vector3 go = Flat(best - qbFrom);
                if (go.sqrMagnitude > 0.04f) planDir = go.normalized;
                planPoint = QbFloor(FeetPoint + planDir * QbClear(planDir, Mathf.Min(T.DrumFar, Mathf.Max(0f, go.magnitude - 0.7f))));
                facing = planDir;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                qbReach = Mathf.Lerp(0.42f, 0.56f, Flat(planPoint - qbFrom).magnitude / T.DrumFar);
                QbTell(QueenBladeFx.DrumLeap, null, planPoint, planDir, qbReach);
            }
            if (planPhase != PlanPhase.Active) return;
            skillGrace = Mathf.Max(skillGrace, 0.25f);
            facing = planDir;
            Vector3 end = planPoint + Vector3.up * qbHips;
            if (QbCarried(qbFrom, end, planTime / qbReach, T.DrumLeap, qbReach)) return;
            QbCarryTo(end);
            EndFlight(Vector3.zero);
            QbTell(QueenBladeFx.DrumSlam, null, planPoint + planDir * 1.2f, planDir, T.DrumReach);
            qbBalls.Clear();
            foreach (var o in All)
            {
                if (!QbFoe(o)) continue;
                Vector3 off = o.bodies[0].position - planPoint;
                if (Flat(off).magnitude > T.DrumReach || off.y < -T.DrumLow || off.y > T.DrumOver) continue;
                if (QbHit(o, QbHop(o), QbAnyTurn(Random.insideUnitSphere, 7f), 0.6f, "퍼페추얼 체크", QueenBladeFx.Boing))
                    qbBalls.Add(new QbBall { who = o, left = T.DrumTimes - 1 });
            }
            QbAfter();
        }

        /// <summary>One bounce: straight up, a little towards where she struck.</summary>
        Vector3 QbHop(RagdollPawn o)
        {
            Vector3 in_ = Flat(planPoint + planDir * 0.8f - o.bodies[0].position);
            return QbArc(in_ + Random.insideUnitSphere * 0.6f, Mathf.Min(0.7f, in_.magnitude * 0.3f), T.DrumHigh * Random.Range(0.82f, 1.18f));
        }

        /// <summary>All of her moved at once, as she is (the plunge is faster than her bodies may fly).</summary>
        void QbCarryTo(Vector3 hips)
        {
            Vector3 off = hips - bodies[0].position;
            if (off.sqrMagnitude > 100f) return;
            foreach (var b in bodies)
                if (b != null) b.position += off;
        }

        /// <summary>Come down on somebody, she stands where she came down: his body does not throw her up again.</summary>
        void QbPlanted()
        {
            Vector3 want = planPoint + Vector3.up * qbHips;
            if ((bodies[0].position - want).sqrMagnitude < 0.01f) return;
            QbCarryTo(want);
            foreach (var b in bodies)
                if (b != null && !b.isKinematic) b.linearVelocity = Vector3.zero;
        }

        /// <summary>Her whole body carried from one place to another in an arc, as a hand moves a piece: true while it goes.</summary>
        bool QbCarried(Vector3 from, Vector3 to, float u, float high, float seconds)
        {
            if (u >= 1f) return false;
            float k = Mathf.SmoothStep(0f, 1f, u), next = Mathf.Min(1f, u + Time.fixedDeltaTime / seconds), kn = Mathf.SmoothStep(0f, 1f, next);
            Vector3 At(float a, float b) => Vector3.Lerp(from, to, a) + Vector3.up * (high * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(b, 0.8f))), 0.8f));
            Vector3 now = At(k, u);
            Fly(now, (At(kn, next) - now) / Time.fixedDeltaTime, 0f, default, 24f);
            return true;
        }

        void QbBounce(float dt)
        {
            for (int i = qbBalls.Count - 1; i >= 0; i--)
            {
                var b = qbBalls[i];
                if (b.who == null || b.who.State != PawnState.Ragdoll || b.who.Floating || b.who.NetworkPuppet || b.left <= 0)
                {
                    qbBalls.RemoveAt(i);
                    continue;
                }
                b.since += dt;
                var hips = b.who.bodies[0];
                if (b.since < 0.3f || hips.linearVelocity.y > 0.5f || !SolidRay(hips.position + Vector3.up * 0.1f, Vector3.down, 0.62f, out var floor)) continue;
                b.left--;
                b.since = 0f;
                QbFling(b.who, QbHop(b.who), QbAnyTurn(Random.insideUnitSphere, 9f), 0.5f);
                QbTell(QueenBladeFx.Boing, b.who, floor.point, Vector3.up, 0f, new Vector3(0f, T.DrumTimes - 1 - b.left, 0f));
            }
        }

        // ---- 4 퀸 희생: her sword into the sky, and she after them

        void QbSacrifice(float dt)
        {
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                QbTurnToAim(T.WindTurn, dt);
                float toss = T.SacWind - T.SacToss;
                if (planTime >= toss && planTime - dt < toss) QbTell(QueenBladeFx.SacToss, null, FeetPoint, FlatDir(facing), T.SacToss);
                if (planTime < T.SacWind) return;
                planDir = FlatDir(facing);
                qbFrom = bodies[0].position;
                qbHips = qbFrom.y - FeetPoint.y;
                // From one to the next, always the nearest: the ones in the air first.
                qbRoute.Clear();
                Vector3 at = qbFrom, sum = Vector3.zero;
                for (int k = 0; k < T.SacMost; k++)
                {
                    RagdollPawn best = null;
                    float least = 1e9f;
                    foreach (var o in All)
                    {
                        if (!QbFoe(o) || qbRoute.Contains(o)) continue;
                        if (Flat(o.bodies[0].position - qbFrom).magnitude > T.SacReach || Mathf.Abs(o.bodies[0].position.y - qbFrom.y) > T.SacOver || !QbSees(o)) continue;
                        float d = (o.bodies[0].position - at).magnitude + (o.State == PawnState.Ragdoll ? 0f : 3f);
                        if (d < least) { least = d; best = o; }
                    }
                    if (best == null) break;
                    qbRoute.Add(best);
                    at = best.bodies[0].position;
                    sum += at;
                }
                planPoint = FeetPoint;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                qbRam = 0;
                if (qbRoute.Count == 0)
                {
                    // Nobody there: she goes flat on her face.
                    QbTell(QueenBladeFx.SacEnd, null, FeetPoint, planDir, 0f);
                    QbAfter();
                    return;
                }
                qbBall = QbFloor(sum / qbRoute.Count, 9f) + Vector3.up * T.SacHigh;
                QbNextRam();
            }
            if (planPhase != PlanPhase.Active) return;
            skillGrace = Mathf.Max(skillGrace, 0.25f);
            float t = planTime - qbRamAt;
            Vector3 aim = qbRam < qbRoute.Count ? (qbRoute[qbRam] != null ? qbRoute[qbRam].bodies[0].position : qbBall) : planPoint + Vector3.up * qbHips;
            if (t < qbRamTime)
            {
                Vector3 way = aim - qbFrom, now = Vector3.Lerp(qbFrom, aim, t / qbRamTime);
                if (qbRam < qbRoute.Count) now -= way.normalized * (0.35f * t / qbRamTime);
                else now += Vector3.up * (0.7f * Mathf.Sin(Mathf.PI * t / qbRamTime));
                if (qbRam < qbRoute.Count && Flat(way).sqrMagnitude > 0.04f) facing = FlatDir(way);
                Fly(now, way / qbRamTime, 0f, default, 26f);
                return;
            }
            if (qbRam >= qbRoute.Count)
            {
                // Down on her feet before the ball of them, facing it.
                QbCarryTo(aim);
                EndFlight(Vector3.zero);
                facing = planDir;
                qbLean = 0f;
                QbTell(QueenBladeFx.SacEnd, null, planPoint, planDir, qbHeld.Count);
                QbAfter();
                return;
            }
            var hit = qbRoute[qbRam];
            if (t - qbRamTime < dt * 1.01f && hit != null)
            {
                Vector3 way = qbBall - hit.bodies[0].position;
                for (int i = qbBalls.Count - 1; i >= 0; i--)
                    if (qbBalls[i].who == hit) qbBalls.RemoveAt(i);
                if (QbHit(hit, way.normalized * 7f + Vector3.up * 2f, QbAnyTurn(way, 16f), 1f, "퀸 희생", QueenBladeFx.SacHit)) QbHold(hit);
            }
            if (t < qbRamTime + T.SacRest)
            {
                Fly(bodies[0].position, Vector3.zero, 0f, default, 10f);
                return;
            }
            qbRam++;
            QbNextRam();
        }

        /// <summary>Nothing solid between: from where she stands, or from the height she rises to (one on a ledge above her).</summary>
        bool QbSees(RagdollPawn o)
        {
            if (InSightBody4(o)) return true;
            Vector3 eye = qbFrom + Vector3.up * T.SacHigh, way = o.bodies[(int)BodyId.Chest].position - eye;
            return !SolidRay(eye, way.normalized, Mathf.Max(0.01f, way.magnitude - 0.35f), out _);
        }

        /// <summary>Off to the next of them; after the last, down before the ball.</summary>
        void QbNextRam()
        {
            qbFrom = bodies[0].position;
            qbRamAt = planTime;
            if (qbRam < qbRoute.Count && qbRoute[qbRam] != null)
            {
                Vector3 way = qbRoute[qbRam].bodies[0].position - qbFrom;
                qbRamTime = Mathf.Clamp(way.magnitude / 18f, 0.12f, T.SacDash + 0.05f);
                QbTell(QueenBladeFx.SacRam, null, qbFrom, way, qbRamTime, new Vector3(qbRam, 0f, 0f));
                return;
            }
            // Where she started from, as far as the ball leaves room for the tower's foot.
            Vector3 away = Flat(planPoint - qbBall);
            if (away.sqrMagnitude < 0.1f) away = -planDir;
            planDir = -away.normalized;
            Vector3 under = QbFloor(qbBall, 9f);
            Vector3 back = under - planDir * QbClearFrom(under, -planDir, T.SacBack);
            planPoint = QbFloor(back);
            qbRamTime = T.SacDown;
            qbRam = qbRoute.Count;
        }

        /// <summary>As <see cref="QbClear"/>, from any place on the floor.</summary>
        float QbClearFrom(Vector3 floor, Vector3 dir, float most)
        {
            if (SolidRay(floor + Vector3.up * 0.6f, dir, most, out var wall)) most = Mathf.Max(0f, wall.distance - 0.3f);
            for (float l = 0.6f; l < most; l += 0.5f)
                if (!SolidRay(floor + dir * l + Vector3.up * 0.8f, Vector3.down, 2.2f, out _)) return l - 0.5f;
            return most;
        }

        // ---- 5 체크메이트

        void QbCheckmate(PawnRushSkillParams s, float dt)
        {
            HoldStill(0.05f);
            if (planPhase != PlanPhase.Recovery)
            {
                qbLean = planPhase == PlanPhase.Active ? T.MateTilt(planTime / T.FallTime) : 0f;
                qbBall = Vector3.Lerp(qbBall, QbFloor(FeetPoint + FlatDir(facing) * T.SacBack) + Vector3.up * T.SacHigh, 1f - Mathf.Exp(-8f * dt));
            }
            switch (planPhase)
            {
                case PlanPhase.Windup:
                    QbTurnToAim(T.RaiseTurn, dt);
                    planDir = FlatDir(facing);
                    planPoint = QbMateFoot();
                    if (planTime < T.RaiseTime) break;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    QbTell(QueenBladeFx.MateFall, null, planPoint, planDir, T.FallTime, new Vector3(T.MateLong, T.MateHalf, 0f));
                    break;
                case PlanPhase.Active:
                    facing = planDir;
                    if (planTime < T.FallTime) break;
                    QbMateDown(s);
                    break;
                case PlanPhase.Recovery:
                    if (planTime < T.MateRest) break;
                    QbOver(s);
                    break;
            }
        }

        Vector3 QbMateFoot()
        {
            Vector3 at = FeetPoint + planDir * T.MateAhead;
            if (SolidRay(at + Vector3.up * 0.6f, Vector3.down, 1.6f, out var floor)) at.y = floor.point.y;
            return at;
        }

        void QbMateDown(PawnRushSkillParams s)
        {
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            int n = 0;
            qbStruck.Clear();
            QbDropAll(Vector3.zero, 0.3f);
            foreach (var o in All)
            {
                if (!QbFoe(o)) continue;
                Vector3 off = o.bodies[0].position - planPoint;
                float along = Vector3.Dot(off, planDir), across = Vector3.Dot(off, right);
                if (along < -0.2f || along > T.MateLong + T.MateShock || Mathf.Abs(across) > T.MateHalf + T.MateShock || off.y < -T.MateHigh) continue;
                float side = across >= 0f ? 1f : -1f;
                // It comes down through all the air before it: whoever is up there, on a ledge or in a jump, is under it as well.
                bool under = Mathf.Abs(across) <= T.MateHalf + 0.15f && new Vector2(along, Mathf.Max(0f, off.y - 0.3f)).magnitude <= T.MateLong + 0.2f;
                if (!under && off.y > T.MateHigh) continue;
                if (under)
                {
                    // Right under it: flat as paper.
                    if (o.State == PawnState.Ragdoll) o.StandUp();
                    if (o.GiveCc(Cc4.Flat, T.MateFlat, this, null, PawnRushSkillIds.QueenBlade))
                    {
                        n++;
                        qbChecks++;
                        planNote |= QbWonNote;
                        PawnRushBlame.NoteSkillHit(this, o, "체크메이트");
                        QbTell(QueenBladeFx.MateHit, o, o.bodies[(int)BodyId.Chest].position, planDir, 0f, new Vector3(qbChecks, 0f, 0f));
                        continue;
                    }
                }
                // Beside it: the floor's jolt throws them up and out.
                float near = 1f - Mathf.Clamp01((Mathf.Abs(across) - T.MateHalf) / T.MateShock);
                Vector3 way = (right * side + planDir * Random.Range(-0.35f, 0.35f)).normalized;
                if (QbHit(o, QbArc(way, Mathf.Lerp(1.8f, 4f, near), Mathf.Lerp(0.9f, 2.5f, near)), QbAnyTurn(way, 14f), 0.45f, "체크메이트 (충격)", QueenBladeFx.MateShock)) n++;
            }
            QbTell(QueenBladeFx.MateDown, null, planPoint, planDir, n, new Vector3(T.MateLong, T.MateHalf, 0f));
            SkillDetail = n > 0 ? $"체크메이트! {n}명" : "체크메이트!";
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
        }

        // ---------------------------------------------------------------- the keys

        /// <summary>What the combo leaves of her keys (SetFourKeys): between two blows she may walk about; no dive, no jump, no grab
        /// throughout.</summary>
        void QueenBladeKeys()
        {
            if (activeSkill != PawnRushSkillIds.QueenBlade) return;
            input.jump = false;
            input.shove = false;
            input.shoveHeld = false;
            input.grab = false;
            if (planPhase == PlanPhase.Recovery && QueenBladeStep != 5 && planTime >= T.Hold && (planNote & QbReadyNote) != 0) return;
            input.sprint = false;
            input.move = Vector3.zero;
        }
    }
}
