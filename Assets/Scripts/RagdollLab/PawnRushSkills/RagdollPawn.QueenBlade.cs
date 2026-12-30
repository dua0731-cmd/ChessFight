using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using M = ChessFight.RagdollLab.QueenBladeFx;
using T = ChessFight.RagdollLab.QueenBladeTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30): the queen's combo, planned anew at 20:26 KST ("적진을 휩쓰는 강력기"): a board of light spreads from under her feet and
    /// everyone on it is her prey. She swings nothing: she is there in an instant, stops, and what she passed blows up. A wind-up anyone
    /// sees coming (knocked over in it, the light goes out and it was for nothing), a blow, a pause.
    /// Made so far, the first of five, for dy to look at in two looks (QueenBladeTuning.OpenStyle):
    ///   1 오픈 파일   down the file before her, through all of them, in one straight line. They stand there as they were. Silence. Then the
    ///                whole file goes off.
    /// The host runs it all. Every PC draws it from the QueenBlade moments (<see cref="QueenBladeFx"/>), PawnRushSkillFx.QueenBlade*.cs.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>planNote: the step (1..5); the next one may be played now; the heavy look; it hit somebody; (the last step's tower).</summary>
        const int QbStepMask = 7, QbReadyNote = 8, QbHeavyNote = 16, QbWonNote = 32, QbTowerNote = 64;

        /// <summary>The combo's step under way (0: none), for any PC.</summary>
        public int QueenBladeStep => PlanSkill == PawnRushSkillIds.QueenBlade ? planNote & QbStepMask : 0;
        /// <summary>The skill key plays the next step now. (No next step is made yet.)</summary>
        public bool QueenBladeReady => QueenBladeStep > 0 && planPhase == PlanPhase.Recovery && (planNote & QbReadyNote) != 0;
        public bool QueenBladeTower => QueenBladeStep == 5 && (planNote & QbTowerNote) != 0;
        /// <summary>Her own camera stands back (OrbitCamera.StandBack: degrees wider, metres further back, metres higher), so that she sees
        /// the board, and what goes off behind her; nearer while she gathers strength for the quick one.</summary>
        public Vector3 CameraStandBack => QueenBladeStep == 0 ? Vector3.zero : planPhase == PlanPhase.Windup
            ? (planNote & QbHeavyNote) != 0 ? new Vector3(0f, 0f, 0.3f) : new Vector3(-5f, -1.9f, -0.1f) : new Vector3(6f, 2.3f, 0.9f);

        /// <summary>A bump with another body does not floor her at it: those she threw up come down on her head (OnPartCollision). A tackle
        /// does.</summary>
        bool QueenBladeBumpProof => activeSkill == PawnRushSkillIds.QueenBlade && planPhase != PlanPhase.None;

        /// <summary>Those she passed, and when.</summary>
        readonly List<RagdollPawn> qbPassed = new List<RagdollPawn>();
        readonly float[] qbTrack = new float[9];
        /// <summary>What the blow is at: on her way, the silence, gone off.</summary>
        int qbBeat;
        /// <summary>What it is clothed in this time (OpenLook).</summary>
        int qbShow;
        /// <summary>Those it is about to throw, and when it comes to each.</summary>
        readonly List<(RagdollPawn who, float at)> qbDue = new List<(RagdollPawn, float)>();
        bool qbGhost;
        float qbHips, qbLong;
        Vector3[] qbAt;
        Quaternion[] qbTurn;
        Vector3 qbFeet;

        void QbForget()
        {
            qbPassed.Clear();
            qbDue.Clear();
            qbBeat = 0;
            QbGhost(false);
        }

        /// <summary>Nothing touches her, and she passes through everybody (never left on: she would fall through the floor).</summary>
        void QbGhost(bool on)
        {
            if (on == qbGhost || bodies == null) return;
            qbGhost = on;
            foreach (var b in bodies)
                if (b != null) b.detectCollisions = !on;
        }

        /// <summary>One it can take: any enemy in play, on its feet, down or in the air (UltFoe: only standing ones).</summary>
        bool QbFoe(RagdollPawn o) =>
            o != null && o != this && IsEnemyOf(o) && !o.NetworkPuppet && !o.SkillUntargetable && !o.Floating && !UltSpared(o);

        void QbTell(int what, RagdollPawn target, Vector3 at, Vector3 dir, float size = 0f, Vector3 normal = default) =>
            Fx(SkillFxKind.QueenBlade, target, at, dir, what, size, normal);

        /// <summary>Struck: the rules every skill's hit goes by (SkillHit), then - floored by it, or down already - its whole body off at
        /// <paramref name="v"/>, tumbling at <paramref name="spin"/> (rad/s), lying <paramref name="lies"/> seconds where it lands.
        /// False: it did not go (a guard, a giant).</summary>
        bool QbHit(RagdollPawn o, Vector3 v, Vector3 spin, float lies, string cause, int what)
        {
            string said = SkillHit(o, v, true, cause, false, lies);
            if (said == "대상 아님" || said == "멈춤" || said == "거인") return false;
            planNote |= QbWonNote;
            Vector3 at = o.bodies[(int)BodyId.Chest].position;
            QbTell(what, o, at, v.sqrMagnitude > 1e-4f ? v.normalized : FlatDir(facing), v.magnitude);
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
        Vector3 QbArc(Vector3 way, float dist, float high)
        {
            QbPull(out float rising, out float falling);
            high = Mathf.Max(0.05f, high);
            float up = Mathf.Sqrt(2f * rising * high), air = up / rising + Mathf.Sqrt(2f * high / falling);
            return FlatDir(way) * (dist / air) + Vector3.up * up;
        }

        static Vector3 QbAnyTurn(Vector3 way, float most)
        {
            // Head over heels along the way it goes, off the axis a little: no two alike.
            Vector3 axis = Vector3.Cross(Vector3.up, FlatDir(way));
            return (axis + Random.insideUnitSphere * 0.55f).normalized * (most * Random.Range(0.75f, 1.15f)) * (Random.value < 0.5f ? 1f : -1f);
        }

        /// <summary>How far the floor goes on from her feet that way, up to a wall or a drop.</summary>
        float QbClear(Vector3 dir, float most)
        {
            Vector3 feet = FeetPoint;
            if (SolidRay(feet + Vector3.up * 0.6f, dir, most + 0.4f, out var wall)) most = Mathf.Max(0f, Mathf.Min(most, wall.distance - 0.4f));
            for (float l = 0.8f; l < most; l += 0.6f)
                if (!SolidRay(feet + dir * l + Vector3.up * 0.8f, Vector3.down, 2.4f, out _)) return l - 0.6f;
            return most;
        }

        /// <summary>How she stands now, for <see cref="QbCarryTo"/>.</summary>
        void QbStance()
        {
            if (qbAt == null || qbAt.Length != bodies.Length)
            {
                qbAt = new Vector3[bodies.Length];
                qbTurn = new Quaternion[bodies.Length];
            }
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] == null) continue;
                qbAt[i] = bodies[i].position - bodies[0].position;
                qbTurn[i] = bodies[i].rotation;
            }
        }

        /// <summary>All of her put there as she stood (<see cref="QbStance"/>), as a hand moves a piece: she neither trails behind nor bends.</summary>
        void QbCarryTo(Vector3 hips)
        {
            if ((hips - bodies[0].position).sqrMagnitude > 100f) return;
            for (int i = 0; i < bodies.Length; i++)
            {
                var b = bodies[i];
                if (b == null) continue;
                b.position = hips + qbAt[i];
                b.rotation = qbTurn[i];
                if (b.isKinematic) continue;
                b.linearVelocity = Vector3.zero;
                b.angularVelocity = Vector3.zero;
            }
        }

        // ---------------------------------------------------------------- the step

        void UpdateQueenBlade(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase == PlanPhase.None)
            {
                QbGhost(false);
                if (!press || !CanStartSkill()) return;
                SkillUses++;
                QbForget();
                QbBegin(T.OpenStyle < 0 ? (SkillUses & 1) == 0 : T.OpenStyle == 1);
                return;
            }
            if (HoldBreaks4)
            {
                // Flat or bound, nobody does this (R1034, skill priority §4-6).
                QbOver(s);
                return;
            }
            planTime += dt;
            QbOpenFile(s);
        }

        /// <summary>None of her keys while she is at it (SetFourKeys).</summary>
        void QueenBladeKeys()
        {
            if (activeSkill != PawnRushSkillIds.QueenBlade || planPhase == PlanPhase.None) return;
            input.jump = false;
            input.shove = false;
            input.shoveHeld = false;
            input.grab = false;
            input.sprint = false;
            input.move = Vector3.zero;
        }

        void QbBegin(bool heavy)
        {
            planNote = (byte)(1 | (heavy ? QbHeavyNote : 0));
            qbShow = T.OpenLook >= 0 ? T.OpenLook : T.LookSoft + (SkillUses - 1) % 4;
            planPhase = PlanPhase.Windup;
            planTime = 0f;
            SkillDetail = "오픈 파일: 앞의 세 줄";
            // The board is laid the way she aims at the key, and lies: they see where it will go.
            planPoint = qbFeet = FeetPoint;
            planDir = AimFlat();
            facing = planDir;
            QbTell(M.OpenWind, null, planPoint, planDir, T.OpenWind[heavy ? 1 : 0], new Vector3(0f, heavy ? 1f : 0f, qbShow));
        }

        void QbOver(PawnRushSkillParams s)
        {
            QbGhost(false);
            QbTell(M.Over, null, FeetPoint, FlatDir(facing), planNote & QbStepMask);
            EndPlanSkill();
            StartCooldown(SetFourCooldown(PawnRushSkillIds.QueenBlade, s));
        }

        /// <summary>Where her hips are <paramref name="along"/> metres down the file, over the floor there.</summary>
        Vector3 QbOnTrack(float along, float over)
        {
            float u = Mathf.Clamp01(along / Mathf.Max(0.01f, qbLong)) * (qbTrack.Length - 1);
            int i = Mathf.Min((int)u, qbTrack.Length - 2);
            Vector3 at = qbFeet + planDir * along;
            at.y = Mathf.Lerp(qbTrack[i], qbTrack[i + 1], u - i) + qbHips + over;
            return at;
        }

        /// <summary>In the file, up to <paramref name="along"/> metres down it: at any height a piece can stand or jump to, no wall between.</summary>
        bool QbInFile(RagdollPawn o, float along)
        {
            Vector3 off = o.bodies[0].position - (qbFeet + Vector3.up * qbHips), right = Vector3.Cross(Vector3.up, planDir);
            float l = Vector3.Dot(off, planDir), c = Vector3.Dot(off, right);
            if (l < -0.35f || l > along || Mathf.Abs(c) > T.OpenHalf || off.y < -T.OpenLow || off.y > T.OpenOver) return false;
            Vector3 from = QbOnTrack(Mathf.Clamp(l, 0f, qbLong), 0.35f), to = o.bodies[(int)BodyId.Chest].position;
            return !SolidRay(from, (to - from).normalized, Mathf.Max(0f, (to - from).magnitude - 0.35f), out _) || !SolidRay(from, Vector3.up, Mathf.Max(0f, to.y - from.y), out _);
        }

        void QbOpenFile(PawnRushSkillParams s)
        {
            bool heavy = (planNote & QbHeavyNote) != 0;
            int look = heavy ? 1 : 0;
            facing = planDir;
            if (planPhase == PlanPhase.Windup)
            {
                HoldStill(0.05f);
                if (planTime < T.OpenWind[look]) return;
                qbFeet = FeetPoint;
                qbHips = bodies[0].position.y - qbFeet.y;
                QbStance();
                qbLong = QbClear(planDir, T.OpenFar);
                for (int i = 0; i < qbTrack.Length; i++)
                {
                    float last = i > 0 ? qbTrack[i - 1] : qbFeet.y;
                    Vector3 at = qbFeet + planDir * (qbLong * i / (qbTrack.Length - 1f));
                    at.y = last + 0.9f;
                    qbTrack[i] = SolidRay(at, Vector3.down, 3f, out var floor) ? floor.point.y : last;
                }
                planPoint = qbFeet;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                qbBeat = 0;
                qbPassed.Clear();
                QbGhost(true);
                QbTell(M.OpenGo, null, qbFeet, planDir, T.OpenPass[look], new Vector3(qbLong, look, qbShow));
                return;
            }
            skillGrace = Mathf.Max(skillGrace, 0.2f);
            if (planPhase == PlanPhase.Recovery)
            {
                HoldStill(0.05f);
                QbGoesOff();
                if (planTime > 0.12f) QbGhost(false);   // (whoever stood on her square has gone)
                else QbCarryTo(QbOnTrack(qbLong, 0f));
                if (planTime >= T.OpenRest) QbOver(s);
                return;
            }
            if (qbBeat == 0)
            {
                float u = planTime / T.OpenPass[look], along = qbLong * T.Pass(heavy, u);
                QbCarryTo(QbOnTrack(along, heavy ? T.OpenFloat * Mathf.Clamp01(Mathf.Min(u / 0.2f, 1f)) : 0f));
                foreach (var o in All)
                {
                    if (!QbFoe(o) || qbPassed.Contains(o) || !QbInFile(o, along + T.OpenFront)) continue;
                    qbPassed.Add(o);
                    Vector3 at = o.bodies[(int)BodyId.Chest].position;
                    if (heavy)
                    {
                        // Bowled over by it: up and forward, a little to its side.
                        Vector3 right = Vector3.Cross(Vector3.up, planDir);
                        float c = Vector3.Dot(o.bodies[0].position - qbFeet, right);
                        Vector3 way = planDir * 1.2f + right * Mathf.Clamp(c * 0.9f, -1f, 1f);
                        QbHit(o, QbArc(way, 1.5f, Random.Range(1.3f, 2.1f)), QbAnyTurn(way, 11f), 1.6f, "오픈 파일", M.OpenCut);
                    }
                    else
                    {
                        // Passed through: he stands as he was, and does not know it yet.
                        o.GiveCc(Cc4.Frozen, T.OpenPass[0] + T.OpenHush[0] + T.OpenRun[qbShow] + 0.3f, this, null, PawnRushSkillIds.QueenBlade);
                        QbTell(M.OpenCut, o, at, planDir, along);
                    }
                }
                if (u < 1f) return;
                qbBeat = 1;
                planTime = 0f;
                // The heavy one's hang in the air where they are.
                if (heavy)
                    foreach (var o in qbPassed)
                        if (o != null) o.GiveCc(Cc4.Frozen, T.OpenHush[1] + 0.3f, this, null, PawnRushSkillIds.QueenBlade);
                QbTell(M.OpenStop, null, qbFeet + planDir * qbLong, planDir, T.OpenHush[look], new Vector3(qbLong, look, qbShow));
            }
            float t = planTime;
            QbCarryTo(QbOnTrack(qbLong, heavy ? T.OpenFloat * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.12f) / 0.3f)) : 0f));
            if (t < T.OpenHush[look]) return;
            QbBurst(look);
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
        }

        /// <summary>The file goes off: whoever is in it - passed, or come in since - will be thrown up out of it as it comes to him.</summary>
        void QbBurst(int look)
        {
            QbTell(M.OpenBurst, null, qbFeet, planDir, T.OpenRun[qbShow], new Vector3(qbLong, look, qbShow));
            qbDue.Clear();
            foreach (var o in All)
            {
                if (!QbFoe(o) || !QbInFile(o, qbLong + T.OpenFront) && !qbPassed.Contains(o)) continue;
                float u = Mathf.Clamp01(Vector3.Dot(o.bodies[0].position - qbFeet, planDir) / Mathf.Max(0.1f, qbLong));
                qbDue.Add((o, (qbShow == T.LookCarpet ? 1f - u : u) * T.OpenRun[qbShow]));
            }
            if (qbDue.Count == 0) QbTell(M.Miss, null, FeetPoint, planDir, 1f);
            qbPassed.Clear();
        }

        /// <summary>...each to his side of it, turning over.</summary>
        void QbGoesOff()
        {
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            for (int i = qbDue.Count - 1; i >= 0; i--)
            {
                var (o, at) = qbDue[i];
                if (planTime < at) continue;
                qbDue.RemoveAt(i);
                if (!QbFoe(o)) continue;
                if (o.CurrentCc == Cc4.Frozen) o.EndCc(true);
                float c = Vector3.Dot(o.bodies[0].position - qbFeet, right);
                float side = Mathf.Abs(c) > 0.25f ? Mathf.Sign(c) : (i & 1) == 0 ? 1f : -1f;
                Vector3 way = right * side + planDir * Random.Range(-0.45f, 0.3f);
                // (Out of the petals they roll more than they fly.)
                float high = T.OpenHigh * Random.Range(0.8f, 1.2f) * (qbShow == T.LookPetals ? 0.45f : 1f);
                QbHit(o, QbArc(way, T.OpenOut * Random.Range(0.75f, 1.2f), high), QbAnyTurn(way, qbShow == T.LookPetals ? 19f : 15f), 2.4f, "오픈 파일", M.OpenHit);
            }
        }
    }
}
