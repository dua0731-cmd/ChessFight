using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.RagdollLab.QueenBladeTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30, "지금 나온 스킬들은 다 엄청 마음에 들어. 바로 진행하자"): the queen's greatsword, 연속 체크 - one key, five
    /// steps. A step that strikes somebody opens the next (the same key within <see cref="QueenBladeTuning.Window"/>); one that strikes
    /// nobody, or a tackle that floors her while she winds up, stands about or runs, ends it, and the cooldown runs. Every
    /// touch of the blade is a "체크!" everybody hears, the last a "체크메이트!".
    ///   1 오픈 파일       dragging the sword over the floor she charges in a straight line; the broad blade shoves whoever it
    ///                    meets along before it, in a heap.
    ///   2 캡처           the heap scooped up on the blade and tossed off the board, the way the camera looks.
    ///   3 퍼페추얼 체크    the sword's own weight whirls her round: she cannot stop, and barely steers. Whoever it touches is
    ///                    knocked off like a pinball - the ones still falling as well.
    ///   4 퀸 희생         her only sword thrown flat with the whirl's swing: it sweeps them up, and sticks in the floor with them hung
    ///                    on it like washing. She stands there with bare hands.
    ///   5 체크메이트       she runs to it, stands it up as big as a tower, and it topples like a king laid down: 콰앙.
    /// "멋있기도 하면서 적들이 막 쓸려나가는 게 웃기기도 해야 해" (dy): she is the fright, they are the joke - nothing here is a pose of
    /// theirs, it is their ragdolls thrown, rolled, bounced and hung by the physics.
    /// The host runs it all. Every PC draws it from the skill's state (planNote: the step, <see cref="QbReadyNote"/> and the rest;
    /// planPoint, planDir) and the QueenBlade moments (<see cref="QueenBladeFx"/>), PawnRushSkillFx.QueenBlade*.cs.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>planNote: the step (1..5); the next one may be played now; the sword is out of her hands; it hit somebody;
        /// the sword stands up as the tower (step 5, after the run).</summary>
        const int QbStepMask = 7, QbReadyNote = 8, QbBareNote = 16, QbWonNote = 32, QbTowerNote = 64;

        /// <summary>The combo's step under way (0: none), for any PC.</summary>
        public int QueenBladeStep => PlanSkill == PawnRushSkillIds.QueenBlade ? planNote & QbStepMask : 0;
        /// <summary>The skill key plays the next step now.</summary>
        public bool QueenBladeReady => QueenBladeStep > 0 && planPhase == PlanPhase.Recovery && (planNote & QbReadyNote) != 0;
        /// <summary>The sword is not in her hands (thrown, standing over there).</summary>
        public bool QueenBladeBare => QueenBladeStep > 0 && (planNote & QbBareNote) != 0;
        public bool QueenBladeTower => QueenBladeStep == 5 && (planNote & QbTowerNote) != 0;
        /// <summary>Her own camera stands back (OrbitCamera.StandBack: degrees wider, metres further back, metres higher) while she whirls, and
        /// farther for the tower, so that she sees all of it.</summary>
        public Vector3 CameraStandBack => QueenBladeTower ? new Vector3(10f, 4f, 1.4f) : QueenBladeStep == 3 && planPhase != PlanPhase.Recovery ? new Vector3(4f, 1.2f, 0.2f) : Vector3.zero;

        /// <summary>A bump with another body does not floor her at it: those she threw up come down on her head, those hung on her sword swing
        /// in her way (OnPartCollision). A tackle does.</summary>
        bool QueenBladeBumpProof => activeSkill == PawnRushSkillIds.QueenBlade && planPhase != PlanPhase.None;

        /// <summary>One the sword carries: in the heap before it, or hung on it.</summary>
        sealed class QbCarried { public RagdollPawn who; public int spot; public float age; }

        readonly List<QbCarried> qbCarried = new List<QbCarried>();
        readonly HashSet<RagdollPawn> qbStruck = new HashSet<RagdollPawn>();
        readonly Dictionary<RagdollPawn, float> qbAgain = new Dictionary<RagdollPawn, float>();
        readonly Dictionary<RagdollPawn, int> qbBounced = new Dictionary<RagdollPawn, int>();
        bool qbNext, qbDone;
        int qbChecks;
        float qbYaw, qbWas, qbFlown, qbBlocked;
        Vector3 qbSword, qbHeld;

        void QbForget()
        {
            qbCarried.Clear();
            qbStruck.Clear();
            qbAgain.Clear();
            qbBounced.Clear();
            qbNext = qbDone = false;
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

        /// <summary>Kept rolling: the limp body turned towards <paramref name="spin"/> (rad/s) by <paramref name="rate"/> a second, the
        /// limbs swinging as they like.</summary>
        static void QbTumble(RagdollPawn o, Vector3 spin, float rate, float dt)
        {
            Vector3 change = (spin - o.bodies[(int)BodyId.Chest].angularVelocity) * (1f - Mathf.Exp(-rate * dt));
            Vector3 c = o.bodies[0].position;
            foreach (var rb in o.bodies)
            {
                if (rb.isKinematic) continue;
                rb.angularVelocity += change;
                rb.linearVelocity += Vector3.Cross(change, rb.position - c);
            }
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
            if (press && !QueenBladeReady) qbNext = true;   // (pressed early: it goes as soon as it may)
            switch (planNote & QbStepMask)
            {
                case 1: QbOpenFile(s, press, dt); break;
                case 2: QbCapture(s, press, dt); break;
                case 3: QbPerpetual(s, press, dt); break;
                case 4: QbSacrifice(s, press, dt); break;
                default: QbCheckmate(s, dt); break;
            }
        }

        static readonly string[] QbNames = { "", "오픈 파일", "캡처", "퍼페추얼 체크", "퀸 희생", "체크메이트" };

        void QbBegin(int step)
        {
            planNote = (byte)(step | (step == 5 ? QbBareNote : 0));
            planPhase = PlanPhase.Windup;
            planTime = 0f;
            qbNext = qbDone = false;
            qbBlocked = 0f;
            qbStruck.Clear();
            SkillDetail = $"연속 체크 {step}/5: {QbNames[step]}";
            Vector3 feet = FeetPoint;
            switch (step)
            {
                case 1:
                    planPoint = feet;
                    planDir = AimFlat();
                    QbTell(QueenBladeFx.FileWind, null, feet, planDir, T.FileWind);
                    break;
                case 2:
                    planPoint = feet;
                    QbTell(QueenBladeFx.ScoopWind, null, feet, FlatDir(facing), T.ScoopWind);
                    break;
                case 3:
                    qbAgain.Clear();
                    qbBounced.Clear();
                    QbTell(QueenBladeFx.SpinWind, null, feet, FlatDir(facing), T.SpinWind);
                    break;
                case 4:
                    QbTell(QueenBladeFx.ThrowWind, null, feet, FlatDir(facing), T.ThrowWind);
                    break;
                default:
                    planDir = FlatDir(planPoint - bodies[0].position);
                    QbTell(QueenBladeFx.MateRun, null, planPoint, planDir, T.RunMost);
                    break;
            }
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

        void QbWait(PawnRushSkillParams s, bool press, float window)
        {
            if ((planNote & QbReadyNote) != 0)
            {
                if ((press || qbNext) && planTime >= T.Link)
                {
                    QbBegin((planNote & QbStepMask) + 1);
                    return;
                }
                if (planTime < window) return;
            }
            else if (planTime < T.Missed) return;
            QbOver(s);
        }

        void QbOver(PawnRushSkillParams s)
        {
            QbTell(QueenBladeFx.Over, null, FeetPoint, FlatDir(facing), planNote & QbStepMask);
            QbDropAll(Vector3.zero, 0.3f);
            EndPlanSkill();
            StartCooldown(SetFourCooldown(PawnRushSkillIds.QueenBlade, s));
        }

        /// <summary>Whoever the sword carries is let go, at <paramref name="v"/> (its own speed on top of none).</summary>
        void QbDropAll(Vector3 v, float lies)
        {
            foreach (var c in qbCarried)
            {
                if (c.who == null || c.who.State != PawnState.Ragdoll) continue;
                c.who.EndFlight(v + Random.insideUnitSphere * 0.5f);
                c.who.Knockdown("퀸 대검", lies);
            }
            qbCarried.Clear();
        }

        /// <summary>One more is carried by the sword, in the next free place.</summary>
        void QbCarry(RagdollPawn o)
        {
            foreach (var c in qbCarried)
                if (c.who == o) return;
            int spot = 0;
            for (bool taken = true; taken; )
            {
                taken = false;
                foreach (var c in qbCarried)
                    if (c.spot == spot) taken = true;
                if (taken) spot++;
            }
            qbCarried.Add(new QbCarried { who = o, spot = spot });
        }

        /// <summary>Out of the sword's hands: gone, back on its feet, flown off by something else.</summary>
        static bool QbLost(QbCarried c) => c.who == null || c.who.State != PawnState.Ragdoll || c.who.Floating || c.who.NetworkPuppet;

        // ---- 1 오픈 파일

        void QbOpenFile(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.Windup:
                    // The sword dragged round behind her: whoever stands there can still knock her over.
                    HoldStill(0.05f);
                    QbTurnToAim(T.WindTurn, dt);
                    planDir = FlatDir(facing);
                    if (planTime < T.FileWind) break;
                    planPoint = bodies[0].position;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    skillDir = planDir;
                    StartDash(T.FileStart, T.FileDist / T.FileSpeed);
                    QbTell(QueenBladeFx.FileGo, null, FeetPoint, planDir, T.FileDist / T.FileSpeed);
                    break;
                case PlanPhase.Active:
                {
                    skillDir = planDir;
                    dashBase = Mathf.Lerp(T.FileStart, T.FileSpeed, Mathf.Clamp01(planTime / 0.18f));
                    float gone = Vector3.Dot(Flat(bodies[0].position - planPoint), planDir);
                    bool edge = EdgeAhead4(planDir, 0.75f);
                    // The heap is between her and the wall.
                    bool wall = SolidRay(Chest, planDir, 0.75f + (qbCarried.Count > 0 ? 0.75f : 0f), out var face) && Vector3.Dot(face.normal, -planDir) > 0.5f;
                    if (edge || wall || gone >= T.FileDist || planTime > T.FileDist / T.FileSpeed + 0.7f)
                    {
                        int why = edge ? 2 : wall ? 1 : 0;
                        HaltDash();
                        // They lie there in a pile before her for a moment. An edge: she stops on the brink, they do not.
                        qbSword = QbHeapFloor(bodies[0].position + planDir * (T.HeapAhead + (wall ? -0.1f : 0.15f)));
                        if (edge) QbDropAll(planDir * 8f + Vector3.up * 2.6f, 0.4f);
                        QbTell(QueenBladeFx.FileEnd, null, wall ? face.point : FeetPoint + planDir * T.HeapAhead, planDir, qbStruck.Count, new Vector3(why, 0f, 0f));
                        QbAfter();
                        break;
                    }
                    DriveDash(dt);
                    skillGrace = Mathf.Max(skillGrace, 0.12f);
                    QbPlough(dt);
                    break;
                }
                case PlanPhase.Recovery:
                    if (planTime < T.HeapLies) QbHeap(qbSword, planDir, 0f, dt);
                    else QbDropAll(Vector3.zero, 0.15f);
                    QbWait(s, press, T.Window);
                    break;
            }
        }

        void QbPlough(float dt)
        {
            Vector3 me = bodies[0].position, right = Vector3.Cross(Vector3.up, planDir);
            foreach (var o in All)
            {
                if (!QbFoe(o) || qbStruck.Contains(o)) continue;
                Vector3 off = o.bodies[0].position - me;
                float along = Vector3.Dot(off, planDir), across = Vector3.Dot(off, right);
                if (along < -0.1f || along > T.FileAhead + (qbCarried.Count > 0 ? 0.5f : 0f) || Mathf.Abs(across) > T.FileHalf || Mathf.Abs(off.y) > 1.1f || !InSight4(o)) continue;
                qbStruck.Add(o);
                if (QbHit(o, planDir * (dashBase * 0.9f) + Vector3.up * 1.8f, right * 9f, T.HeapLies, "오픈 파일", QueenBladeFx.FileHit)) QbCarry(o);
            }
            QbHeap(QbHeapFloor(me + planDir * T.HeapAhead), planDir, dashBase, dt);
        }

        Vector3 QbHeapFloor(Vector3 at)
        {
            at.y = SolidRay(at + Vector3.up * 0.45f, Vector3.down, 1.8f, out var under) ? under.point.y : FeetPoint.y;
            return at;
        }

        /// <summary>The heap: each in its place before the blade, rolling along while it goes; a pile of kicking legs once it
        /// stands (<paramref name="speed"/> 0).</summary>
        void QbHeap(Vector3 floor, Vector3 dir, float speed, float dt)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            bool goes = speed > 0.1f;
            for (int i = qbCarried.Count - 1; i >= 0; i--)
            {
                var c = qbCarried[i];
                if (QbLost(c))
                {
                    qbCarried.RemoveAt(i);
                    continue;
                }
                c.age += dt;
                Vector3 spot = T.HeapSpot(c.spot);
                float hop = goes ? 0.13f * Mathf.Abs(Mathf.Sin(planTime * 13f + c.spot * 2.1f)) : 0f;
                Vector3 to = floor + right * spot.x + Vector3.up * (spot.y + hop) + dir * spot.z;
                c.who.Knockdown("퀸 대검", 0.3f);
                c.who.Fly(to, dir * speed, 0f, default, goes ? Mathf.Lerp(5f, 13f, Mathf.Clamp01(c.age / 0.25f)) : 8f);
                if (goes) QbTumble(c.who, right * (9f + 2f * (c.spot % 3)), 5f, dt);
                else QbTumble(c.who, dir * (3.5f * Mathf.Sin(planTime * 9f + c.spot * 1.7f)), 4f, dt);
            }
        }

        // ---- 2 캡처

        void QbCapture(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.Windup:
                    HoldStill(0.05f);
                    QbTurnToAim(T.WindTurn * 1.6f, dt);
                    QbHeap(qbSword, planDir, 0f, dt);
                    if (planTime < T.ScoopWind) break;
                    planDir = FlatDir(facing);
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    QbTell(QueenBladeFx.Scoop, null, FeetPoint, planDir, T.ScoopTime);
                    break;
                case PlanPhase.Active:
                    HoldStill(0.05f);
                    skillGrace = Mathf.Max(skillGrace, 0.12f);
                    if (!qbDone) QbHeap(qbSword, planDir, 0f, dt);
                    if (!qbDone && planTime >= T.ScoopAt)
                    {
                        qbDone = true;
                        Vector3 me = bodies[0].position;
                        foreach (var o in All)
                        {
                            if (!QbFoe(o)) continue;
                            Vector3 off = o.bodies[0].position - me;
                            float d = Flat(off).magnitude;
                            if (d > T.ScoopReach || Mathf.Abs(off.y) > 1.6f || (d > 0.4f && Vector3.Angle(planDir, Flat(off)) > T.ScoopHalfAngle) || !InSightBody4(o)) continue;
                            // Off the board, each on its own way.
                            Vector3 way = Quaternion.Euler(0f, Random.Range(-13f, 13f), 0f) * planDir;
                            QbHit(o, QbArc(way, T.ScoopDist * Random.Range(0.8f, 1.15f), T.ScoopHigh * Random.Range(0.8f, 1.15f)), QbAnyTurn(way, 13f), 0.45f, "캡처", QueenBladeFx.ScoopHit);
                        }
                        qbCarried.Clear();
                    }
                    if (planTime < T.ScoopTime) break;
                    QbAfter();
                    break;
                case PlanPhase.Recovery:
                    QbWait(s, press, T.Window);
                    break;
            }
        }

        // ---- 3 퍼페추얼 체크

        void QbPerpetual(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.Windup:
                    HoldStill(0.05f);
                    QbTurnToAim(T.WindTurn, dt);
                    if (planTime < T.SpinWind) break;
                    planDir = FlatDir(facing);
                    qbYaw = T.Yaw(planDir) + 175f;   // (it swings in from her right)
                    qbWas = 0f;
                    planPoint = new Vector3(qbYaw, 0f, 0f);
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    HaltDash();
                    QbTell(QueenBladeFx.SpinGo, null, FeetPoint, planDir, T.SpinTime, new Vector3(qbYaw, 0f, 0f));
                    break;
                case PlanPhase.Active:
                {
                    skillGrace = Mathf.Max(skillGrace, 0.12f);
                    float turned = T.SpinAngle(planTime), swept = turned - qbWas;
                    qbWas = turned;
                    Vector3 blade = T.Way(qbYaw + turned), after = Vector3.Cross(Vector3.up, blade);
                    // The keys only bend her way; a wall or the brink turns it round.
                    Vector3 want = Flat(skillMoveRaw);
                    if (want.sqrMagnitude > 0.04f) planDir = FlatDir(Vector3.RotateTowards(planDir, want.normalized, T.SpinTurn * Mathf.Deg2Rad * dt, 0f));
                    QbSpinTurnBack();
                    facing = planDir;
                    DriveVelocity4(planDir * T.SpinSpeed + blade * T.SpinSwing, dt);
                    Vector3 me = Chest;
                    foreach (var o in All)
                    {
                        if (!QbFoe(o) || (qbAgain.TryGetValue(o, out float until) && Time.time < until)) continue;
                        Vector3 off = o.bodies[(int)BodyId.Chest].position - me;
                        float d = Flat(off).magnitude;
                        if (d > T.SpinReach + 0.2f || off.y < -0.9f || off.y > T.SpinHigh) continue;
                        // Has the blade gone over it since the last step? (Half its body either side.)
                        float half = Mathf.Atan2(0.3f, Mathf.Max(0.35f, d)) * Mathf.Rad2Deg;
                        float behind = Mathf.Repeat(qbYaw + turned - T.Yaw(off) + half, 360f);
                        if (behind > swept + half * 2f || !InSightBody4(o)) continue;
                        qbAgain[o] = Time.time + T.SpinAgain;
                        if (!qbBounced.TryGetValue(o, out int times)) times = Random.Range(0, 2);   // (one more or one less)
                        qbBounced[o] = times + 1;
                        Vector3 from = d > 0.05f ? Flat(off) / d : blade;
                        // Off the flat of it like a pinball: up, and on round her to where the blade comes by again; the last one goes for good.
                        bool home = times >= T.SpinBounces;
                        Vector3 way = (after * 0.8f + from * 0.6f).normalized, v;
                        if (home) v = QbArc(way, T.HomeDist * Random.Range(0.85f, 1.2f), T.HomeHigh * Random.Range(0.85f, 1.2f));
                        else
                        {
                            v = QbArc(way, 1f, T.BounceHigh * Random.Range(0.8f, 1.35f), out float air);
                            Vector3 there = planDir * (T.SpinSpeed * air) + T.Way(T.Yaw(from) + Random.Range(T.BounceOn, T.BounceOnMost)) * Random.Range(T.BounceNear, T.BounceFar);
                            v = Vector3.ClampMagnitude((there - Flat(off)) / air, T.BounceMost) + Vector3.up * v.y;
                        }
                        QbHit(o, v, QbAnyTurn(way, home ? 20f : 15f), 0.4f, "퍼페추얼 체크", QueenBladeFx.SpinHit);
                        if (home) qbAgain[o] = Time.time + 5f;
                    }
                    if (planTime < T.SpinTime) break;
                    HaltDash();
                    QbTell(QueenBladeFx.SpinEnd, null, FeetPoint, blade, qbYaw + turned);
                    QbAfter();
                    break;
                }
                case PlanPhase.Recovery:
                    QbWait(s, press, T.Window);
                    break;
            }
        }

        /// <summary>A wall or a drop ahead: off it like a spinning top.</summary>
        void QbSpinTurnBack()
        {
            if (planTime < qbBlocked) return;
            skillDir = planDir;
            bool wall = WallAhead(0.45f, out var hit);
            if (!wall && !EdgeAhead4(planDir, 0.8f)) return;
            if (wall)
            {
                Vector3 n = Flat(hit.normal);
                if (n.sqrMagnitude > 0.01f) planDir = FlatDir(Vector3.Reflect(planDir, n.normalized));
            }
            else
            {
                for (int k = 0; k < 6; k++)
                {
                    float turn = 60f * (k / 2 + 1) * (k % 2 == 0 ? 1f : -1f);
                    Vector3 way = Quaternion.Euler(0f, turn, 0f) * planDir;
                    if (EdgeAhead4(way, 1.1f) && k < 5) continue;
                    planDir = way;
                    break;
                }
            }
            qbBlocked = planTime + 0.12f;
            QbTell(QueenBladeFx.SpinWall, null, wall ? hit.point : FeetPoint, planDir);
        }

        // ---- 4 퀸 희생

        void QbSacrifice(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.Windup:
                    HoldStill(0.05f);
                    QbTurnToAim(T.WindTurn * 1.5f, dt);
                    if (planTime < T.ThrowWind) break;
                    planDir = FlatDir(facing);
                    qbCarried.Clear();
                    qbFlown = 0f;
                    qbYaw = T.Yaw(planDir) + 90f;
                    qbSword = FeetPoint + planDir * 0.7f;
                    planPoint = qbSword;
                    planNote |= QbBareNote;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    QbTell(QueenBladeFx.Throw, null, qbSword, planDir, T.FlySpeed, new Vector3(qbYaw, 0f, 0f));
                    break;
                case PlanPhase.Active:
                {
                    HoldStill(0.05f);
                    float step = T.FlySpeed * dt;
                    Vector3 mid = qbSword + Vector3.up * T.FlyHigh;
                    bool end = qbFlown >= T.FlyDist;
                    if (SolidRay(mid, planDir, step + 0.45f, out _)) end = true;
                    Vector3 next = qbSword + planDir * step;
                    if (!end)
                    {
                        // Along the floor, up and down with it; no floor there: it stays on this side.
                        if (SolidRay(next + Vector3.up * 0.8f, Vector3.down, 2.6f, out var floor)) next.y = floor.point.y;
                        else end = true;
                    }
                    if (!end)
                    {
                        qbSword = next;
                        qbFlown += step;
                    }
                    planPoint = qbSword;
                    mid = qbSword + Vector3.up * T.FlyHigh;
                    foreach (var o in All)
                    {
                        if (!QbFoe(o) || qbStruck.Contains(o)) continue;
                        Vector3 off = o.bodies[0].position - mid;
                        if (Flat(off).magnitude > T.FlyCatch || Mathf.Abs(off.y) > 1.1f) continue;
                        qbStruck.Add(o);
                        if (QbHit(o, planDir * 7f + Vector3.up * 2f, QbAnyTurn(planDir, 8f), 0.4f, "퀸 희생", QueenBladeFx.Catch)) QbCarry(o);
                    }
                    QbHang(false, dt);
                    if (!end) break;
                    QbStick();
                    QbAfter();
                    break;
                }
                case PlanPhase.Recovery:
                    if (planTime < T.HangTime) QbHang(true, dt);
                    else if (qbCarried.Count > 0)
                    {
                        QbTell(QueenBladeFx.Drop, null, planPoint, planDir);
                        QbDropAll(Vector3.up * 0.5f, 0.3f);
                    }
                    QbWait(s, press, T.WindowMate);
                    break;
            }
        }

        /// <summary>Into the floor: 쿵. Whoever stands right there hops.</summary>
        void QbStick()
        {
            QbTell(QueenBladeFx.Stuck, null, planPoint, planDir, qbCarried.Count);
            foreach (var o in All)
            {
                if (!QbFoe(o) || qbStruck.Contains(o)) continue;
                Vector3 off = o.bodies[0].position - planPoint;
                if (Flat(off).magnitude > T.StuckBlow || Mathf.Abs(off.y) > 1.2f) continue;
                Vector3 way = Flat(off).sqrMagnitude > 0.01f ? FlatDir(off) : planDir;
                QbHit(o, QbArc(way, 2f, 1.1f), QbAnyTurn(way, 9f), 0.4f, "퀸 희생 (쿵)", QueenBladeFx.Blow);
            }
        }

        /// <summary>The ones on the sword: carried round and round with it, then hung over its guard.</summary>
        void QbHang(bool stuck, float dt)
        {
            for (int i = qbCarried.Count - 1; i >= 0; i--)
            {
                var c = qbCarried[i];
                if (QbLost(c))
                {
                    qbCarried.RemoveAt(i);
                    continue;
                }
                c.age += dt;
                Vector3 spot = T.HangSpot(c.spot), at, v;
                if (stuck)
                {
                    QbStuckSword(planPoint, planDir, out var grip, out var turn);
                    at = grip + turn * spot;
                    v = Vector3.zero;
                }
                else
                {
                    // Flat in the air: the blade lies in the flight's plane, its flat up.
                    float yaw = qbYaw + T.FlyAngle(planTime);
                    Vector3 along = T.Way(yaw), across = Vector3.Cross(Vector3.up, along);
                    Vector3 arm = along * (spot.z - 0.55f) + across * spot.x;
                    at = qbSword + Vector3.up * (T.FlyHigh + 0.2f) + arm;
                    v = planDir * T.FlySpeed + Vector3.Cross(Vector3.up, arm) * (T.FlyRate * Mathf.Deg2Rad) * 0.85f;
                }
                c.who.Knockdown("퀸 대검", 0.3f);
                c.who.Fly(at, v, 0f, default, stuck ? 12f : Mathf.Lerp(8f, 18f, Mathf.Clamp01(c.age / 0.2f)));
                if (stuck && c.age < 5f) QbTumble(c.who, Vector3.zero, 2.2f, dt);
            }
        }

        /// <summary>The sword standing in the floor at <paramref name="at"/>, thrown along <paramref name="dir"/>: the middle of its grip, and
        /// its turn (z: grip to tip, x: along the guard, across the way it came). Leaning back towards where it came from.</summary>
        public static void QbStuckSword(Vector3 at, Vector3 dir, out Vector3 grip, out Quaternion turn)
        {
            dir = FlatDir(dir);
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Vector3 along = Quaternion.AngleAxis(-T.StuckLean, right) * Vector3.down;   // (the tip a little ahead of the grip)
            if (Vector3.Dot(along, dir) < 0f) along = Quaternion.AngleAxis(T.StuckLean, right) * Vector3.down;
            turn = Quaternion.LookRotation(along, dir);
            grip = at + along * T.StuckDeep - along * T.Tip;
        }

        // ---- 5 체크메이트

        void QbCheckmate(PawnRushSkillParams s, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.Windup when (planNote & QbTowerNote) == 0:
                {
                    // With bare hands to her sword: anyone may tackle her now.
                    QbHang(true, dt);
                    Vector3 to = Flat(planPoint - bodies[0].position);
                    float left = to.magnitude;
                    if (left <= T.RunReach)
                    {
                        HaltDash();
                        QbRaise();
                        break;
                    }
                    planDir = to / left;
                    skillDir = planDir;
                    bool stopped = WallAhead(0.35f, out _) || EdgeAhead4(planDir, 0.6f);
                    qbBlocked = stopped ? qbBlocked + dt : 0f;
                    if (qbBlocked > 0.3f || planTime > T.RunMost)
                    {
                        HaltDash();
                        QbOver(s);   // (she cannot get to it)
                        break;
                    }
                    if (stopped)
                    {
                        HaltDash();
                        break;
                    }
                    dashBase = Mathf.Min(T.RunSpeed, 3f + 4f * left);   // (slower at the end: into the washing, not through it)
                    DriveDash(dt);
                    break;
                }
                case PlanPhase.Windup:
                    HoldStill(0.05f);
                    QbTurnToAim(T.RaiseTurn, dt);
                    planDir = FlatDir(facing);
                    planPoint = QbMateFoot();
                    if (planTime < T.RaiseTime) break;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    QbTell(QueenBladeFx.MateFall, null, planPoint, planDir, T.FallTime, new Vector3(T.MateLong, T.MateHalf, 0f));
                    break;
                case PlanPhase.Active:
                    HoldStill(0.05f);
                    facing = planDir;
                    if (planTime < T.FallTime) break;
                    QbMateDown(s);
                    break;
                case PlanPhase.Recovery:
                    HoldStill(0.05f);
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

        /// <summary>She has it: out of the floor, and up it grows. The washing drops off round her feet, under what is coming.</summary>
        void QbRaise()
        {
            planNote = (byte)((planNote | QbTowerNote) & ~QbBareNote);
            planTime = 0f;
            Vector3 was = planPoint;
            foreach (var c in qbCarried)
            {
                if (QbLost(c)) continue;
                Vector3 way = FlatDir(Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * AimFlat());
                QbFling(c.who, way * Random.Range(2.2f, 4f) + Vector3.up * 2.6f, QbAnyTurn(way, 9f), 0.25f);
            }
            qbCarried.Clear();
            planPoint = QbMateFoot();
            QbTell(QueenBladeFx.MateRaise, null, was, FlatDir(facing), T.RaiseTime);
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

        /// <summary>What the combo leaves of her keys (SetFourKeys): between the steps she walks about; no dive, no jump, no grab
        /// throughout.</summary>
        void QueenBladeKeys()
        {
            if (activeSkill != PawnRushSkillIds.QueenBlade) return;
            input.jump = false;
            input.shove = false;
            input.shoveHeld = false;
            input.grab = false;
            if (planPhase == PlanPhase.Recovery && QueenBladeStep != 5) return;
            input.sprint = false;
            input.move = planPhase == PlanPhase.Active && (QueenBladeStep == 1 || QueenBladeStep == 3) ? planDir
                : QueenBladeStep == 5 && planPhase == PlanPhase.Windup && !QueenBladeTower ? planDir : Vector3.zero;
        }
    }
}
