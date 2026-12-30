using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using C = ChessFight.RagdollLab.QueenChainTuning;
using M = ChessFight.RagdollLab.QueenBladeFx;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252, the third plan of the queen's combo (dy 2026-12-31 06:24 KST, "1안 에버그린"; the names 06:26, "그래 좋다. 이걸로 만들어봐"): its numbers, for
    /// the host's rules (below) and every PC's picture (PawnRushSkillFx.QueenChain.cs). A LIGHT PROTOTYPE of the whole skill (dy 06:12:
    /// "가벼운 프로토타입으로 끝까지"): no effects yet, only marks that show where it strikes and how hard.
    /// Of the dark one before it dy said (06:12): "너무 느려 … 당하는 적들도 억지로 묶어두는 느낌이잖아. 물리적으로 설득력이 없는데". So: a short wind-up anyone sees,
    /// the blow in an instant, and whoever is struck is off that very moment, the way the force goes. Nobody is ever held.
    /// The order is that of three famous games (Evergreen 1852, Ed. Lasker 1912, Réti 1910): in, the queen thrown at them, both ways at
    /// once, mate. Metres, seconds; a piece is about 1 m tall.
    /// </summary>
    public static class QueenChainTuning
    {
        /// <summary>false: the five dark blows before it (RagdollPawn.QueenBlade.cs), to compare.</summary>
        public static bool On = true;
        public const int Steps = 4;
        /// <summary>The names as they are called and written (to be changed here alone; the voices: Resources/QueenBladeSfx/QcName1..4).</summary>
        public static readonly string[] Names = { "Queen's Gambit", "Brilliant!!", "Double Check", "Checkmate" };

        /// <summary>The wind-ups: knocked over in one, that was all.</summary>
        public static readonly float[] Wind = { 0.45f, 0.32f, 0.38f, 0.80f };
        /// <summary>After a blow: from when on the key plays the next (asked for sooner, it comes then); until when; how long she stands there if
        /// nothing follows.</summary>
        public static readonly float[] LinkFrom = { 0.30f, 0.34f, 0.42f }, LinkUntil = { 2.0f, 2.0f, 2.0f }, Rest = { 0.55f, 0.60f, 0.60f, 0.95f };
        public const float AskEarly = 0.7f;
        /// <summary>How long whoever it struck stays down, at least.</summary>
        public static readonly float[] Lies = { 1.7f, 1.7f, 2.1f, 2.0f };
        /// <summary>How far below and above the blow's own floor it reaches.</summary>
        public static float Low = 3.2f, Over = 5.5f;

        // 1 Queen's Gambit: straight through them; aside.
        public static float DashFar = 7.0f, DashTime = 0.15f, DashHalf = 3.2f, DashFront = 1.3f;
        // 2 Brilliant!!: up, and down into the thick of them with all of her; up.
        /// <summary>From the leap until she is down; its first part up, its last part down; the place stays for the last bit.</summary>
        public static float LeapAir = 0.62f, LeapUp = 0.24f, LeapDown = 0.11f, LeapLock = 0.16f, LeapHigh = 4.0f, LeapFar = 5f, LeapSteer = 8f;
        public static float SlamRound = 7.0f;
        /// <summary>How fast a blow into the floor runs out through it (m/s).</summary>
        public static float Wave = 38f;
        // 3 Double Check: a queen from either side at once; inward.
        /// <summary>The middle, so far before her; how far to each side of it whoever stands there is taken along, how deep before and behind it.</summary>
        public static float MeetAhead = 3.2f, MeetSide = 8.5f, MeetDeep = 5.2f;
        /// <summary>The two of her: how many times her size, how far off they start and where they stop, the points of their swords so far before
        /// them; how long they take. Whoever a point reaches is off with it, and all of them are in the middle as the two meet.</summary>
        public static float MeetBig = 2.3f, MeetFrom = 9.6f, MeetStop = 2.1f, MeetTip = 3.1f, MeetTime = 0.28f, MeetAt = 0.31f;
        // 4 Checkmate: the sword, as big as the hall, down on the heap; every way.
        public static float MateDrop = 0.10f, MateRound = 8.5f, MateLong = 8.6f;
        /// <summary>How many times its size the sword is in the fourth.</summary>
        public static float MateSword = 6.6f;
        /// <summary>How big she is as she comes down in the second.</summary>
        public static float SlamBig = 2.7f;
    }

    public partial class RagdollPawn
    {
        /// <summary>When the key was last asked for a next blow (qbClock).</summary>
        float qcAsked = -9f;
        /// <summary>Where the last blow struck: the landing, the heap.</summary>
        Vector3 qcSpot;
        /// <summary>Those on their way into each other.</summary>
        readonly List<RagdollPawn> qcMeet = new List<RagdollPawn>();

        /// <summary>Degrees wider, metres further back and higher (CameraStandBack): near enough to feel it, far enough to see where they go.</summary>
        Vector3 QcStandBack
        {
            get
            {
                switch (QueenBladeStep)
                {
                    case 1: return planPhase == PlanPhase.Windup ? new Vector3(-4f, -1.2f, 0f) : new Vector3(4f, 0.5f, 0.3f);
                    case 2: return planPhase == PlanPhase.Windup ? new Vector3(2f, 0.4f, 0.4f) : new Vector3(5f, 1.2f, 1.1f);
                    case 3: return new Vector3(6f, 1.0f, 0.9f);
                    case 4: return new Vector3(8f, 1.3f, 1.2f);
                    default: return Vector3.zero;
                }
            }
        }

        void QcTell(int step, int part, Vector3 at, float size = 0f, Vector3 normal = default) => QbTell(M.Chain + step * 10 + part, null, at, planDir, size, normal);

        void UpdateQueenChain(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase == PlanPhase.None)
            {
                QbGhost(false);
                if (!press || !CanStartSkill()) return;
                SkillUses++;
                QbForget();
                qcMeet.Clear();
                QcBegin(1);
                return;
            }
            if (HoldBreaks4)
            {
                // Flat or bound, nobody does this (R1034, skill priority §4-6).
                QbOver(s);
                return;
            }
            planTime += dt;
            qbClock += dt;
            if (press) qcAsked = qbClock;
            int step = planNote & QbStepMask;
            facing = planDir;
            // (Not while she is up there: SetInput would keep the keys that push the landing from her.)
            if (step != 2 || planPhase != PlanPhase.Active) HoldStill(0.05f);
            if (planPhase != PlanPhase.Windup) skillGrace = Mathf.Max(skillGrace, 0.2f);
            switch (step)
            {
                case 1: QcGambit(); break;
                case 2: QcBrilliant(dt); break;
                case 3: QcDouble(); break;
                default: QcMate(); break;
            }
            if (planPhase != PlanPhase.Recovery) return;
            bool goes = step < C.Steps && (planNote & QbWonNote) != 0;
            if (goes && planTime >= C.LinkFrom[step - 1])
            {
                planNote |= QbReadyNote;
                if (qbClock - qcAsked < C.AskEarly && CanGoOnQb())
                {
                    QcBegin(step + 1);
                    return;
                }
            }
            if (planTime >= (goes ? C.LinkUntil[step - 1] : C.Rest[step - 1])) QbOver(s);
        }

        void QcBegin(int step)
        {
            planNote = (byte)step;
            planPhase = PlanPhase.Windup;
            planTime = 0f;
            qbBeat = 0;
            qcAsked = -9f;
            qbDue.Clear();
            qbPassed.Clear();
            qcMeet.Clear();
            QbGhost(false);
            qbFeet = FeetPoint;
            planDir = AimFlat();
            switch (step)
            {
                case 1: planPoint = qbFeet; break;
                case 2: planPoint = QcFloorAt(QcThick(C.LeapFar)); break;
                case 3: planPoint = QcFloorAt(planDir * C.MeetAhead); break;
                default:
                    // At the heap, if she looks about that way.
                    Vector3 heap = Flat(qcSpot - qbFeet);
                    bool there = heap.magnitude > 0.8f && heap.magnitude < 6.5f && Vector3.Angle(heap, planDir) < 80f;
                    if (there) planDir = heap.normalized;
                    planPoint = QcFloorAt(there ? heap : planDir * C.MeetAhead);
                    break;
            }
            facing = planDir;
            SkillDetail = C.Names[step - 1];
            QcTell(step, 0, planPoint, C.Wind[step - 1]);
        }

        /// <summary>The middle of all enemies near enough, from her feet, at most <paramref name="most"/> metres off; nobody there: before her.</summary>
        Vector3 QcThick(float most)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var o in All)
            {
                if (!QbFoe(o)) continue;
                Vector3 off = o.bodies[0].position - qbFeet;
                if (Mathf.Abs(off.y) > 4.5f || Flat(off).magnitude > most + 3.5f) continue;
                sum += Flat(off);
                n++;
            }
            return n > 0 ? Vector3.ClampMagnitude(sum / n, most) : planDir * 2.5f;
        }

        /// <summary>The floor so far from her feet, or as far that way as it goes on, up to a wall or a drop.</summary>
        Vector3 QcFloorAt(Vector3 to)
        {
            float l = to.magnitude;
            if (l < 0.05f) return qbFeet;
            Vector3 way = to / l, at = qbFeet + way * Mathf.Min(l, QbClear(way, l));
            return SolidRay(at + Vector3.up * 1.7f, Vector3.down, 4.6f, out var floor) ? floor.point : at;
        }

        /// <summary>No wall between that place (from low, from higher) and him.</summary>
        bool QcSees(Vector3 floor, RagdollPawn o)
        {
            Vector3 to = o.bodies[(int)BodyId.Chest].position;
            for (float high = 0.8f; high < 3.4f; high += 1.2f)
            {
                Vector3 from = floor + Vector3.up * high;
                if (!SolidRay(from, (to - from).normalized, Mathf.Max(0f, (to - from).magnitude - 0.35f), out _)) return true;
            }
            return false;
        }

        bool QcAtHeight(RagdollPawn o, Vector3 floor)
        {
            float y = o.bodies[0].position.y - floor.y;
            return y > -C.Low && y < C.Over;
        }

        /// <summary>Struck: the rules every skill's hit goes by, then all of him off exactly at <paramref name="v"/>.</summary>
        bool QcHit(RagdollPawn o, Vector3 v, Vector3 spin, int step)
        {
            if (o.CurrentCc == Cc4.Frozen) o.EndCc(true);
            string said = SkillHit(o, v, true, C.Names[step - 1], false, C.Lies[step - 1]);
            if (said == "대상 아님" || said == "멈춤" || said == "거인") return false;
            planNote |= QbWonNote;
            QbTell(M.Chain + step * 10 + 3, o, o.bodies[(int)BodyId.Chest].position, v.normalized, v.magnitude);
            if (!skillHitFloored) return false;
            QbFling(o, v, spin, C.Lies[step - 1]);
            return true;
        }

        void QcMissed(bool any)
        {
            if (!any) QbTell(M.Miss, null, FeetPoint, planDir, 1f);
        }

        // ---------------------------------------------------------------- 1 Queen's Gambit: aside

        void QcGambit()
        {
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < C.Wind[0]) return;
                qbFeet = FeetPoint;
                qbHips = bodies[0].position.y - qbFeet.y;
                QbStance();
                QbLayTrack(QbClear(planDir, C.DashFar));
                planPoint = qbFeet;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbGhost(true);
                QcTell(1, 1, qbFeet, C.DashTime, new Vector3(qbLong, 0f, 0f));
                return;
            }
            if (planPhase == PlanPhase.Recovery)
            {
                if (planTime > 0.1f) QbGhost(false);
                else QbCarryTo(QbOnTrack(qbLong, 0f));
                return;
            }
            float u = Mathf.Clamp01(planTime / C.DashTime), along = qbLong * u;
            QbCarryTo(QbOnTrack(along, 0f));
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            foreach (var o in All)
            {
                if (!QbFoe(o) || qbPassed.Contains(o)) continue;
                Vector3 off = o.bodies[0].position - qbFeet;
                float l = Vector3.Dot(off, planDir), c = Vector3.Dot(off, right);
                if (l < -1.2f || l > along + C.DashFront || Mathf.Abs(c) > C.DashHalf) continue;
                Vector3 beside = QbOnTrack(Mathf.Clamp(l, 0f, qbLong), 0f) - Vector3.up * qbHips;
                if (!QcAtHeight(o, beside) || !QcSees(beside, o)) continue;
                qbPassed.Add(o);
                // Right before her: rammed on ahead; beside her: swept out by the wave she drives.
                float near = 1f - Mathf.Clamp01((Mathf.Abs(c) - 0.35f) / (C.DashHalf - 0.35f)), side = Mathf.Abs(c) > 0.15f ? Mathf.Sign(c) : (qbPassed.Count & 1) == 0 ? 1f : -1f;
                Vector3 way = right * (side * Mathf.Lerp(1f, 0.75f, near)) + planDir * Mathf.Lerp(0.25f, 0.8f, near);
                QcHit(o, QbArc(way, Mathf.Lerp(1.9f, 4.0f, near) * Random.Range(0.9f, 1.15f), Mathf.Lerp(1.3f, 2.3f, near) * Random.Range(0.85f, 1.2f)), QbAnyTurn(way, 19f), 1);
            }
            if (u < 1f) return;
            QcMissed(qbPassed.Count > 0);
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
        }

        // ---------------------------------------------------------------- 2 Brilliant!!: up

        void QcBrilliant(float dt)
        {
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < C.Wind[1]) return;
                qbFeet = FeetPoint;
                qbHips = bodies[0].position.y - qbFeet.y;
                QbStance();
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbGhost(true);
                QcTell(2, 1, qbFeet, C.LeapAir);
                return;
            }
            if (planPhase == PlanPhase.Active)
            {
                float t = planTime, fall = C.LeapAir - C.LeapDown;
                if (t < C.LeapAir - C.LeapLock) QcSteer(dt);
                float high = t < C.LeapUp ? Mathf.Sin(t / C.LeapUp * Mathf.PI * 0.5f) : t < fall ? 1f : 1f - Mathf.Pow(Mathf.Clamp01((t - fall) / C.LeapDown), 1.4f);
                Vector3 at = Vector3.Lerp(qbFeet, planPoint, Mathf.SmoothStep(0f, 1f, t / fall));
                QbCarryTo(at + Vector3.up * (qbHips + C.LeapHigh * high));
                if (t < C.LeapAir) return;
                qbFeet = qcSpot = planPoint;
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                QcTell(2, 2, qbFeet, C.SlamRound);
                foreach (var o in All)
                {
                    float r = o != null ? Flat(o.bodies[0].position - qbFeet).magnitude : 99f;
                    if (r < C.SlamRound && QbFoe(o) && QcAtHeight(o, qbFeet) && QcSees(qbFeet, o)) qbDue.Add((o, r / C.Wave));
                }
                QcMissed(qbDue.Count > 0);
            }
            if (planTime < 0.12f) QbCarryTo(planPoint + Vector3.up * qbHips);
            else QbGhost(false);
            for (int i = qbDue.Count - 1; i >= 0; i--)
            {
                var (o, at) = qbDue[i];
                if (planTime < at) continue;
                qbDue.RemoveAt(i);
                if (!QbFoe(o)) continue;
                // The floor kicks them up: the nearer, the higher.
                Vector3 way = Flat(o.bodies[0].position - qbFeet);
                float near = 1f - Mathf.Clamp01(way.magnitude / C.SlamRound);
                if (way.sqrMagnitude < 0.04f) way = Quaternion.Euler(0f, 70f * i, 0f) * planDir;
                QcHit(o, QbArc(way, Mathf.Lerp(0.7f, 1.7f, near) * Random.Range(0.8f, 1.2f), Mathf.Lerp(2.0f, 4.4f, near) * Random.Range(0.85f, 1.15f)), QbAnyTurn(way, 13f), 2);
            }
        }

        /// <summary>The landing goes where her keys push it, over the floor, not through a wall nor over a drop.</summary>
        void QcSteer(float dt)
        {
            Vector3 keys = Vector3.ClampMagnitude(Flat(skillMoveRaw), 1f);
            if (keys.sqrMagnitude < 0.01f) return;
            Vector3 to = planPoint + keys * (C.LeapSteer * dt), off = Flat(to - qbFeet);
            if (off.magnitude > C.LeapFar) to = new Vector3(qbFeet.x, to.y, qbFeet.z) + off.normalized * C.LeapFar;
            Vector3 step = Flat(to - planPoint);
            if (step.sqrMagnitude < 1e-8f || SolidRay(planPoint + Vector3.up * 1.35f, step.normalized, step.magnitude + 0.5f, out _)) return;
            if (!SolidRay(to + Vector3.up * 1.3f, Vector3.down, 3.2f, out var floor) || floor.normal.y < 0.6f) return;
            planPoint = floor.point;
        }

        // ---------------------------------------------------------------- 3 Double Check: inward

        void QcDouble()
        {
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < C.Wind[2]) return;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                qcSpot = planPoint;
                float[] high = new float[2];
                int[] many = new int[2];
                foreach (var o in All)
                {
                    if (!QbFoe(o) || !QcAtHeight(o, planPoint) || !QcSees(planPoint, o)) continue;
                    Vector3 off = o.bodies[0].position - planPoint;
                    float c = Mathf.Abs(Vector3.Dot(off, right)), l = Vector3.Dot(off, planDir);
                    if (c > C.MeetSide || Mathf.Abs(l) > C.MeetDeep) continue;
                    qbDue.Add((o, C.MeetTime * Mathf.Clamp((C.MeetFrom - C.MeetTip - c) / (C.MeetFrom - C.MeetStop), 0f, 0.8f)));
                    int side = Vector3.Dot(off, right) < 0f ? 0 : 1;
                    high[side] += off.y;
                    many[side]++;
                }
                // (How high they come in: at the height of those they are after.)
                QcTell(3, 1, planPoint, C.MeetTime, new Vector3(High(0), 0f, High(1)));
                QcMissed(qbDue.Count > 0);
                return;
                float High(int side) => many[side] > 0 ? Mathf.Clamp(high[side] / many[side] - 0.6f * C.MeetBig, 0f, 3.5f) : 0f;
            }
            if (planPhase == PlanPhase.Active)
            {
                QbPull(out float rising, out float falling);
                for (int i = qbDue.Count - 1; i >= 0; i--)
                {
                    var (o, at) = qbDue[i];
                    if (planTime < at) continue;
                    qbDue.RemoveAt(i);
                    if (!QbFoe(o)) continue;
                    // Swept along into the middle, all of them there at the same moment.
                    Vector3 hips = o.bodies[0].position, to = planPoint + Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * 0.5f + Vector3.up * Random.Range(1.2f, 2.0f), off = to - hips;
                    float air = Mathf.Max(0.12f, C.MeetAt - planTime), g = off.y > 0f ? rising : falling;
                    Vector3 v = Vector3.ClampMagnitude(Flat(off) / air, 30f) + Vector3.up * Mathf.Clamp(off.y / air + 0.5f * g * air, -14f, 12f);
                    if (QcHit(o, v, QbAnyTurn(off, 15f), 3)) qcMeet.Add(o);
                }
                if (planTime < C.MeetAt) return;
                // Head on into each other: what they brought from both sides is spent, and they drop in a heap.
                int met = 0;
                foreach (var o in qcMeet)
                {
                    if (o == null || o.State != PawnState.Ragdoll || o.NetworkPuppet || Flat(o.bodies[0].position - planPoint).magnitude > 2.4f) continue;
                    met++;
                    Vector3 v = Vector3.ClampMagnitude(Flat(o.bodies[0].linearVelocity) * -0.05f, 0.8f) + Vector3.up * Random.Range(1.6f, 3.0f);
                    QbFling(o, v, Random.insideUnitSphere * 9f, C.Lies[2]);
                }
                qcMeet.Clear();
                QcTell(3, 4, planPoint, met);
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
            }
        }

        // ---------------------------------------------------------------- 4 Checkmate: every way

        void QcMate()
        {
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < C.Wind[3]) return;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QcTell(4, 1, planPoint, C.MateDrop);
                return;
            }
            if (planPhase == PlanPhase.Active)
            {
                if (planTime < C.MateDrop) return;
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                QcTell(4, 2, planPoint, C.MateRound);
                foreach (var o in All)
                {
                    float r = o != null ? Flat(o.bodies[0].position - planPoint).magnitude : 99f;
                    if (r < C.MateRound && QbFoe(o) && QcAtHeight(o, planPoint) && QcSees(planPoint, o)) qbDue.Add((o, r / C.Wave));
                }
                QcMissed(qbDue.Count > 0);
            }
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            for (int i = qbDue.Count - 1; i >= 0; i--)
            {
                var (o, at) = qbDue[i];
                if (planTime < at) continue;
                qbDue.RemoveAt(i);
                if (!QbFoe(o)) continue;
                // Out from where it struck; those of the heap, who all lie in one place, share the ways out among them.
                Vector3 way = Flat(o.bodies[0].position - planPoint);
                float near = 1f - Mathf.Clamp01(way.magnitude / C.MateRound);
                Vector3 fan = Quaternion.Euler(0f, 137.5f * i + Random.Range(-20f, 20f), 0f) * right;
                way = Vector3.Slerp(FlatDir(way.sqrMagnitude > 0.01f ? way : fan), fan, Mathf.Clamp01(near * 1.6f - 0.7f));
                // (Not back over her: past her.)
                if (Vector3.Dot(way, planDir) < -0.75f) way = (way + right * Mathf.Sign(Vector3.Dot(way, right) + 0.001f) * 0.9f).normalized;
                QcHit(o, QbArc(way, Mathf.Lerp(5f, 12f, near) * Random.Range(0.85f, 1.15f), Mathf.Lerp(1.8f, 4.6f, near) * Random.Range(0.8f, 1.2f)), QbAnyTurn(way, 22f), 4);
            }
        }
    }
}
