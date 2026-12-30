using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.RagdollLab.QueenBladeTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30): the queen's greatsword, 연속 체크 - one key, five steps, each of them ONE blow: "한 방 엄청 묵직하고
    /// 강한 스킬들을 쾅! 쾅! 쾅! 쾅! 쾅!!!! 하고 쓰는거야". She lifts it, 쾅, and stands there: no running cuts, no whirls, no crescents
    /// ("몬스터 헌터 느낌으로 가지 말자"). She moves as a chess piece is moved, the board jumps, and they fly by their own physics.
    /// A step that strikes somebody opens the next (the same key within <see cref="QueenBladeTuning.Window"/>); one that strikes nobody,
    /// or a tackle that floors her while she lifts it or stands there, ends it, and the cooldown runs.
    ///   1 오픈 파일       from where she stands, down on the floor before her: the whole file of squares jumps up, and whoever stands on
    ///                    it is thrown out to both sides.
    ///   2 캡처           picked up and put down, 쾅, on the square an enemy stands on: that one is off the board, as a taken piece.
    ///   3 퍼페추얼 체크    the flat of the blade on the floor, once. She stands still; they bounce, and bounce, and bounce.
    ///   4 퀸 희생         herself, up high and down with the sword under her. A miss leaves her stuck there for a while.
    ///   5 체크메이트       the sword as big as a tower, tipped over slowly like a king laid down: the largest of them all.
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

        readonly List<QbBall> qbBalls = new List<QbBall>();
        readonly HashSet<RagdollPawn> qbStruck = new HashSet<RagdollPawn>();
        bool qbNext;
        int qbChecks;
        float qbReach, qbHips;
        Vector3 qbFrom;

        void QbForget()
        {
            qbBalls.Clear();
            qbStruck.Clear();
            qbNext = false;
            qbChecks = 0;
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
            if (press) qbNext = true;   // (pressed early: it goes as soon as it may)
            switch (planNote & QbStepMask)
            {
                case 1: QbOpenFile(dt); break;
                case 2: QbCapture(dt); break;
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
            int what = step == 1 ? QueenBladeFx.FileWind : step == 2 ? QueenBladeFx.CapWind : step == 3 ? QueenBladeFx.DrumWind : step == 4 ? QueenBladeFx.LeapWind : QueenBladeFx.MateRaise;
            QbTell(what, null, feet, planDir, step == 1 ? T.FileWind : step == 2 ? T.CapWind : step == 3 ? T.DrumWind : step == 4 ? T.LeapWind : T.RaiseTime);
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
            if ((step == 2 || step == 4) && planTime < 0.4f) QbPlanted();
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
                float stuck = (planNote & QbStepMask) == 4 ? T.LeapMissed : T.Missed;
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

        Vector3 QbFloor(Vector3 at)
        {
            if (SolidRay(at + Vector3.up * 1f, Vector3.down, 3f, out var floor)) at.y = floor.point.y;
            return at;
        }

        // ---- 1 오픈 파일: the file of squares

        void QbOpenFile(float dt)
        {
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                QbTurnToAim(T.WindTurn, dt);
                planDir = FlatDir(facing);
                if (planTime < T.FileWind) return;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                planPoint = FeetPoint;
                qbReach = QbClear(planDir, T.FileLong);
                QbTell(QueenBladeFx.FileSlam, null, planPoint, planDir, qbReach);
            }
            if (planPhase != PlanPhase.Active) return;
            HoldStill(0.05f);
            skillGrace = Mathf.Max(skillGrace, 0.12f);
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            float front = Mathf.Min(qbReach, 1f + planTime * T.FileSpeed);
            foreach (var o in All)
            {
                if (!QbFoe(o) || qbStruck.Contains(o)) continue;
                Vector3 off = o.bodies[0].position - planPoint;
                float along = Vector3.Dot(off, planDir), across = Vector3.Dot(off, right);
                if (along < -0.2f || along > front + 0.4f || Mathf.Abs(across) > T.FileHalf || off.y < -1f || off.y > 2f) continue;
                qbStruck.Add(o);
                // Out to its own side; the file lies open.
                float side = Mathf.Abs(across) < 0.2f ? (Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(across);
                Vector3 way = (right * side + planDir * Random.Range(0.05f, 0.4f)).normalized;
                QbHit(o, QbArc(way, T.FileOut * Random.Range(0.85f, 1.2f), T.FileHigh * Random.Range(0.8f, 1.2f)), QbAnyTurn(way, 12f), 0.6f, "오픈 파일", QueenBladeFx.FileHit);
            }
            if (planTime >= T.FileTime) QbAfter();
        }

        // ---- 2 캡처: put down on their square

        void QbCapture(float dt)
        {
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                QbTurnToAim(T.WindTurn * 1.5f, dt);
                if (planTime < T.CapWind) return;
                planDir = FlatDir(facing);
                qbFrom = bodies[0].position;
                qbHips = qbFrom.y - FeetPoint.y;
                // The one most nearly where she looks; nobody: a few steps ahead.
                RagdollPawn best = null;
                float least = 1e9f;
                foreach (var o in All)
                {
                    if (!QbFoe(o)) continue;
                    Vector3 off = Flat(o.bodies[0].position - qbFrom);
                    float d = off.magnitude, turn = d > 0.3f ? Vector3.Angle(planDir, off) : 0f;
                    if (d > T.CapReach || turn > T.CapCone || o.bodies[0].position.y - qbFrom.y > 3f || o.bodies[0].position.y - qbFrom.y < -2f || !InSightBody4(o)) continue;
                    float cost = d + turn * 0.09f;
                    if (cost < least) { least = cost; best = o; }
                }
                Vector3 to = best != null ? best.bodies[0].position + Flat(best.bodies[0].linearVelocity) * (T.CapAir * 0.6f) : qbFrom + planDir * T.CapEmpty;
                Vector3 go = Flat(to - qbFrom);
                if (go.sqrMagnitude > 0.04f) planDir = go.normalized;
                planPoint = QbFloor(FeetPoint + planDir * QbClear(planDir, Mathf.Min(T.CapReach, go.magnitude)));
                facing = planDir;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbTell(QueenBladeFx.CapGo, best, planPoint, planDir, T.CapAir);
            }
            if (planPhase != PlanPhase.Active) return;
            skillGrace = Mathf.Max(skillGrace, 0.25f);
            facing = planDir;
            Vector3 end = planPoint + Vector3.up * qbHips;
            if (QbCarried(qbFrom, end, planTime / T.CapAir, T.CapHigh, T.CapAir)) return;
            QbCarry(end);
            EndFlight(Vector3.zero);
            int n = 0;
            foreach (var o in All)
            {
                if (!QbFoe(o)) continue;
                Vector3 off = o.bodies[0].position - planPoint;
                float d = Flat(off).magnitude;
                if (d > T.CapJolt || off.y < -1f || off.y > 2f) continue;
                n++;
                if (d <= T.CapTake)
                {
                    // Taken: off the board with it.
                    Vector3 away = Quaternion.Euler(0f, Random.Range(-22f, 22f), 0f) * planDir;
                    QbHit(o, QbArc(away, T.CapOut * Random.Range(0.9f, 1.1f), T.CapOutHigh * Random.Range(0.9f, 1.15f)), QbAnyTurn(away, 20f), 0.6f, "캡처", QueenBladeFx.CapHit);
                    continue;
                }
                Vector3 way = FlatDir(off);
                QbHit(o, QbArc(way, 1.8f, 1.1f), QbAnyTurn(way, 8f), 0.4f, "캡처 (쿵)", QueenBladeFx.CapHit);
            }
            QbTell(QueenBladeFx.CapLand, null, planPoint, planDir, n);
            QbAfter();
        }

        /// <summary>All of her moved at once, as she is (the plunge is faster than her bodies may fly).</summary>
        void QbCarry(Vector3 hips)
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
            QbCarry(want);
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

        // ---- 3 퍼페추얼 체크: the floor struck like a drum

        void QbPerpetual(float dt)
        {
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                QbTurnToAim(T.WindTurn, dt);
                if (planTime < T.DrumWind) return;
                planDir = FlatDir(facing);
                planPoint = FeetPoint;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbTell(QueenBladeFx.DrumSlam, null, planPoint + planDir * 1.2f, planDir, T.DrumReach);
                qbBalls.Clear();
                foreach (var o in All)
                {
                    if (!QbFoe(o)) continue;
                    Vector3 off = o.bodies[0].position - planPoint;
                    float d = Flat(off).magnitude;
                    if (d > T.DrumReach || off.y < -1.2f || off.y > 3f) continue;
                    if (QbHit(o, QbHop(o, 0), QbAnyTurn(Random.insideUnitSphere, 7f), 0.5f, "퍼페추얼 체크", QueenBladeFx.Boing))
                        qbBalls.Add(new QbBall { who = o, left = T.DrumTimes - 1 });
                }
            }
            if (planPhase != PlanPhase.Active) return;
            HoldStill(0.05f);
            skillGrace = Mathf.Max(skillGrace, 0.12f);
            if (planTime >= 0.15f) QbAfter();
        }

        /// <summary>One bounce: straight up, a little lower each time, never far from where it is.</summary>
        Vector3 QbHop(RagdollPawn o, int n)
        {
            Vector3 way = Random.insideUnitSphere;
            return QbArc(way, Random.Range(0.1f, 0.8f), T.DrumHigh * Mathf.Pow(0.82f, n) * Random.Range(0.85f, 1.15f));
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
                QbFling(b.who, QbHop(b.who, T.DrumTimes - 1 - b.left), QbAnyTurn(Random.insideUnitSphere, 9f), 0.5f);
                QbTell(QueenBladeFx.Boing, b.who, floor.point, Vector3.up, 0f, new Vector3(0f, T.DrumTimes - 1 - b.left, 0f));
            }
        }

        // ---- 4 퀸 희생: herself, from above

        void QbSacrifice(float dt)
        {
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                QbTurnToAim(T.WindTurn * 1.5f, dt);
                if (planTime < T.LeapWind) return;
                planDir = FlatDir(facing);
                qbFrom = bodies[0].position;
                qbHips = qbFrom.y - FeetPoint.y;
                // Down on the thick of them, the way she looks; nobody: ahead.
                Vector3 best = qbFrom + planDir * T.LeapEmpty;
                float most = 0f;
                foreach (var o in All)
                {
                    if (!QbFoe(o)) continue;
                    Vector3 off = Flat(o.bodies[0].position - qbFrom);
                    if (off.magnitude > T.LeapFar || (off.magnitude > 1.2f && Vector3.Angle(planDir, off) > T.LeapCone)) continue;
                    float n = 1f;
                    foreach (var p in All)
                        if (p != o && QbFoe(p) && Flat(p.bodies[0].position - o.bodies[0].position).magnitude < T.LeapReach * 0.8f) n += 1f;
                    if (n > most) { most = n; best = o.bodies[0].position; }
                }
                Vector3 go = Flat(best - qbFrom);
                if (go.sqrMagnitude > 0.04f) planDir = go.normalized;
                planPoint = QbFloor(FeetPoint + planDir * QbClear(planDir, Mathf.Min(T.LeapFar, go.magnitude)));
                facing = planDir;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                qbNext = false;
                QbTell(QueenBladeFx.LeapUp, null, planPoint, planDir, T.LeapUpTime + T.LeapHang);
            }
            if (planPhase != PlanPhase.Active) return;
            skillGrace = Mathf.Max(skillGrace, 0.25f);
            facing = planDir;
            Vector3 down = planPoint + Vector3.up * qbHips, top = down + Vector3.up * T.LeapHigh;
            if (planTime < T.LeapUpTime + T.LeapHang)
            {
                Vector3 At(float t)
                {
                    float u = 1f - Mathf.Clamp01(t / T.LeapUpTime), e = 1f - u * u * u;
                    return new Vector3(Mathf.Lerp(qbFrom.x, top.x, e), Mathf.Lerp(qbFrom.y, top.y, e), Mathf.Lerp(qbFrom.z, top.z, e));
                }
                Vector3 now = At(planTime);
                Fly(now, (At(planTime + dt) - now) / dt, 0f, default, 22f);
                return;
            }
            float fell = planTime - T.LeapUpTime - T.LeapHang;
            if (fell - dt < 0f) QbTell(QueenBladeFx.LeapDown, null, planPoint, planDir, T.LeapDrop);
            if (fell < T.LeapDrop)
            {
                float k = fell / T.LeapDrop, kn = Mathf.Min(1f, (fell + dt) / T.LeapDrop);
                Vector3 now = Vector3.Lerp(top, down, k * k);
                QbCarry(now);
                Fly(now, (Vector3.Lerp(top, down, kn * kn) - now) / dt, 0f, default, 30f);
                return;
            }
            QbCarry(down);
            EndFlight(Vector3.zero);
            int hit = 0;
            foreach (var o in All)
            {
                if (!QbFoe(o)) continue;
                Vector3 off = o.bodies[0].position - planPoint;
                float d = Flat(off).magnitude;
                if (d > T.LeapReach || off.y < -1f || off.y > 3.2f) continue;
                hit++;
                float near = 1f - d / T.LeapReach;
                Vector3 way = d > 0.15f ? FlatDir(off) : FlatDir(Random.insideUnitSphere);
                QbHit(o, QbArc(way, Mathf.Lerp(3f, 6f, near), Mathf.Lerp(1.6f, 3.4f, near)), QbAnyTurn(way, 16f), 0.6f, "퀸 희생", QueenBladeFx.LeapHit);
            }
            QbTell(QueenBladeFx.LeapLand, null, planPoint, planDir, hit);
            QbAfter();
        }

        // ---- 5 체크메이트

        void QbCheckmate(PawnRushSkillParams s, float dt)
        {
            HoldStill(0.05f);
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
            foreach (var o in All)
            {
                if (!QbFoe(o)) continue;
                Vector3 off = o.bodies[0].position - planPoint;
                float along = Vector3.Dot(off, planDir), across = Vector3.Dot(off, right);
                if (along < -0.2f || along > T.MateLong + T.MateShock || Mathf.Abs(across) > T.MateHalf + T.MateShock || off.y < -T.MateHigh || off.y > T.MateHigh) continue;
                float side = across >= 0f ? 1f : -1f;
                bool under = along <= T.MateLong + 0.2f && Mathf.Abs(across) <= T.MateHalf + 0.15f;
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
