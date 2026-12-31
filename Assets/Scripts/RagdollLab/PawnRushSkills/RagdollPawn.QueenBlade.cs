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
    /// The five:
    ///   1 오픈 파일   down the file before her, through all of them, in one straight line. They stand there as they were. Silence. Then the
    ///                whole file goes off.
    ///   2 캡처        the sword raised, slowly, and stuck into the floor. Silence. Then every black square of the board before her shoots up
    ///                and whoever is on it hangs in the air; the squares sink again, and only then he falls.
    ///   3 퍼페추얼 체크 at the key she is in the thick of them; image after image of her steps out, eight, one each way a queen may go; all
    ///                go at once. Silence. Then a star goes off. (Where a knight would stand, nobody is hit.)
    ///   4 퀸 희생     crouched, and gone upward; a shadow on the floor that her keys push about, and that grows; down on it.
    ///   5 체크메이트   every sound gone; her sword grows up to the sky, leans, and falls across the board. Whoever is under it stands there stiff
    ///                as a piece of the set. Silence. Then the board splits along it and throws the others off to both sides; and those are
    ///                tipped over, one after another, as one lays down one's king.
    /// One that hit somebody opens the next for a while (QueenBladeReady): the skill key again.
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
        public bool QueenBladeTower => !QueenChainTuning.On && QueenBladeStep == 5 && (planNote & QbTowerNote) != 0;
        /// <summary>Her own camera stands back (OrbitCamera.StandBack: degrees wider, metres further back, metres higher), so that she sees
        /// the board, and what goes off behind her; nearer while she gathers strength for the quick one.</summary>
        public Vector3 CameraStandBack => QueenBladeStep == 0 ? LateStandBack /* R1259 */ : QueenChainTuning.On ? QcStandBack : QueenBladeStep == 2 ? (planPhase == PlanPhase.Windup ? new Vector3(3f, 1.2f, 1f) : new Vector3(9f, 3f, 1.3f))
            : QueenBladeStep == 3 ? new Vector3(9f, 3.4f, 1.9f) : QueenBladeStep == 4 ? new Vector3(8f, 3f, 2.2f) : QueenBladeStep == 5 ? new Vector3(13f, 4.2f, 1.6f) : planPhase == PlanPhase.Windup
            ? (planNote & QbHeavyNote) != 0 ? new Vector3(0f, 0f, 0.3f) : new Vector3(-5f, -1.9f, -0.1f) : new Vector3(6f, 2.3f, 0.9f);

        /// <summary>A bump with another body does not floor her at it: those she threw up come down on her head (OnPartCollision). A tackle
        /// does.</summary>
        /// <summary>While she is up there her camera stays with her shadow (CameraFollowOverride).</summary>
        Vector3? QueenBladeEye => !QueenChainTuning.On && QueenBladeStep == 4 && planPhase == PlanPhase.Active ? planPoint + Vector3.up * 0.7f : (Vector3?)null;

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
        /// <summary>Runs while she is at it, over all steps (planTime begins anew with each phase).</summary>
        float qbClock;
        /// <summary>One held up in the air: until when, how high over his floor, where, how he turns.</summary>
        struct QbHung { public RagdollPawn who; public float born, until, y; public Vector3 home, spin; }
        readonly List<QbHung> qbHung = new List<QbHung>();
        bool qbGhost;
        float qbHips, qbLong;
        Vector3[] qbAt;
        Quaternion[] qbTurn;
        Vector3 qbFeet;

        void QbForget()
        {
            qbPassed.Clear();
            qbDue.Clear();
            qbHung.Clear();
            qbMated.Clear();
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
            if (!on && QueenChainTuning.On) QcPassThrough();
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
            if (QueenChainTuning.On)
            {
                UpdateQueenChain(s, press, dt);
                return;
            }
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
            qbClock += dt;
            if (press && QueenBladeReady && CanGoOnQb())
            {
                QbNext();
                return;
            }
            switch (planNote & QbStepMask)
            {
                case 2: QbCapture(s); break;
                case 3: QbCheck(s); break;
                case 4: QbFall(s, dt); break;
                case 5: QbMate(s); break;
                default: QbOpenFile(s); break;
            }
            QbHang(dt);
            QbStands();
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

        /// <summary>Her way from where she stands, <paramref name="far"/> metres along the floor.</summary>
        void QbLayTrack(float far)
        {
            qbLong = far;
            for (int i = 0; i < qbTrack.Length; i++)
            {
                float last = i > 0 ? qbTrack[i - 1] : qbFeet.y;
                Vector3 at = qbFeet + planDir * (qbLong * i / (qbTrack.Length - 1f));
                at.y = last + 0.9f;
                qbTrack[i] = SolidRay(at, Vector3.down, 3f, out var floor) ? floor.point.y : last;
            }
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
                QbLayTrack(QbClear(planDir, T.OpenFar));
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
                QbRests(s, T.OpenRest);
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
                // (Down beside the file, on the board still: the next blow is to find them there.)
                Vector3 way = right * (side * Mathf.Max(0.6f, T.OpenOut * Random.Range(0.7f, 1.1f) - Mathf.Abs(c))) + planDir * Random.Range(-0.5f, 0.35f);
                // (Out of the petals they roll more than they fly.)
                float high = T.OpenHigh * Random.Range(0.8f, 1.2f) * (qbShow == T.LookPetals ? 0.45f : 1f);
                QbHit(o, QbArc(way, way.magnitude, high), QbAnyTurn(way, qbShow == T.LookPetals ? 19f : 15f), T.LinkLies[0], "오픈 파일", M.OpenHit);
            }
        }

        // ---------------------------------------------------------------- from one to the next

        /// <summary>After a blow: one that hit somebody opens the next for a while; otherwise that was all.</summary>
        void QbRests(PawnRushSkillParams s, float rest)
        {
            int step = planNote & QbStepMask;
            bool goes = step < T.Steps && (planNote & QbWonNote) != 0;
            if (goes && planTime >= T.LinkFrom[step - 1]) planNote |= QbReadyNote;
            if (planTime >= (goes ? T.LinkUntil[step - 1] : rest)) QbOver(s);
        }

        bool CanGoOnQb() => State == PawnState.Active && !Floating;

        void QbNext()
        {
            int step = (planNote & QbStepMask) + 1;
            planNote = (byte)step;
            planPhase = PlanPhase.Windup;
            planTime = 0f;
            qbDue.Clear();
            qbPassed.Clear();
            qbBeat = 0;
            QbGhost(false);
            planPoint = qbFeet = FeetPoint;
            planDir = AimFlat();
            facing = planDir;
            if (step == 3) { QbCheckBegin(); return; }
            qbHung.Clear();
            if (step == 4)
            {
                SkillDetail = "퀸 희생: 그림자를 이동 키로";
                QbTell(M.FallWind, null, planPoint, planDir, T.FallWind, new Vector3(0f, 0f, qbShow));
                return;
            }
            if (step == 5)
            {
                SkillDetail = "체크메이트: 앞으로 쭉";
                QbTell(M.MateWind, null, planPoint, planDir, T.MateWind, new Vector3(0f, 0f, qbShow));
                return;
            }
            SkillDetail = "캡처: 앞의 체스판 전부";
            QbTell(M.TakeWind, null, planPoint, planDir, T.TakeWind, new Vector3(0f, 0f, qbShow));
        }

        // ---------------------------------------------------------------- 2 캡처

        /// <summary>On the board before her, at any height a piece can stand or jump to, no wall between.</summary>
        bool QbOnBoard(RagdollPawn o)
        {
            Vector3 off = o.bodies[0].position - (qbFeet + Vector3.up * 0.45f), right = Vector3.Cross(Vector3.up, planDir);
            float l = Vector3.Dot(off, planDir) / T.Square, c = Vector3.Dot(off, right) / T.Square;
            if (l < -0.6f || l > T.RanksAhead + 0.6f || c < -T.FilesLeft - 0.6f || c > T.FilesRight + 0.6f || off.y < -T.OpenLow || off.y > T.OpenOver) return false;
            Vector3 to = o.bodies[(int)BodyId.Chest].position;
            for (float high = 1.1f; high < 3.2f; high += 1.4f)
            {
                Vector3 from = qbFeet + Vector3.up * high;
                if (!SolidRay(from, (to - from).normalized, Mathf.Max(0f, (to - from).magnitude - 0.35f), out _)) return true;
            }
            return false;
        }

        void QbCapture(PawnRushSkillParams s)
        {
            facing = planDir;
            HoldStill(0.05f);
            Vector3 look = new Vector3(0f, 0f, qbShow);
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < T.TakeWind) return;
                qbFeet = FeetPoint;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbTell(M.TakeStab, null, qbFeet, planDir, T.TakeHush, look);
                return;
            }
            skillGrace = Mathf.Max(skillGrace, 0.2f);
            if (planPhase == PlanPhase.Active)
            {
                if (planTime < T.TakeHush) return;
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                QbTell(M.TakeRise, null, qbFeet, planDir, T.TakeAir, look);
                foreach (var o in All)
                    if (QbFoe(o) && QbOnBoard(o))
                        qbDue.Add((o, Mathf.Max(0f, Vector3.Dot(o.bodies[0].position - qbFeet, planDir)) / T.Square * T.TakeRun));
                if (qbDue.Count == 0) QbTell(M.Miss, null, FeetPoint, planDir, 1f);
            }
            for (int i = qbDue.Count - 1; i >= 0; i--)
            {
                var (o, at) = qbDue[i];
                if (planTime < at) continue;
                qbDue.RemoveAt(i);
                if (!QbFoe(o)) continue;
                if (o.CurrentCc == Cc4.Frozen) o.EndCc(true);
                Vector3 home = o.bodies[0].position, spin = QbAnyTurn(Random.insideUnitSphere, 2.6f);
                float floor = SolidRay(home + Vector3.up * 0.2f, Vector3.down, 6f, out var hit) ? hit.point.y : qbFeet.y;
                if (!QbHit(o, Vector3.up * 9.5f, spin * 2.5f, T.TakeAir + 2.2f, "캡처", M.TakeHit)) continue;
                // (Those beside each other are not to hang in one another.)
                home += Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * 0.35f;
                qbHung.Add(new QbHung { who = o, born = qbClock, until = qbClock + T.TakeAir - planTime + 0.05f * qbHung.Count, y = floor + T.TakeHigh * Random.Range(0.88f, 1.15f), home = home, spin = spin });
            }
            QbRests(s, T.TakeRest);
        }

        // ---------------------------------------------------------------- 3 퍼페추얼 체크

        /// <summary>At the key: into the thick of them, where nobody stands; those who hang there go on hanging.</summary>
        void QbCheckBegin()
        {
            SkillDetail = "퍼페추얼 체크: 여덟 방향 전부";
            qbHips = bodies[0].position.y - qbFeet.y;
            QbStance();
            float most = QbClear(planDir, T.CheckFar), far = most;
            for (float l = most; l > 0.4f; l -= 0.2f)
            {
                far = l;
                bool free = true;
                foreach (var o in All)
                {
                    if (o == null || o == this) continue;
                    Vector3 off = o.bodies[0].position - (qbFeet + planDir * l + Vector3.up * qbHips);
                    if (Mathf.Abs(off.y) < 1.3f && Flat(off).magnitude < 0.8f) { free = false; break; }
                }
                if (free) break;
                far = 0f;
            }
            QbLayTrack(far);
            planPoint = QbOnTrack(far, 0f) - Vector3.up * qbHips;
            float hang = T.CheckWind + T.CheckGo + T.CheckHush;
            for (int i = 0; i < qbHung.Count; i++)
            {
                var x = qbHung[i];
                if (x.who == null || x.who.State != PawnState.Ragdoll) continue;
                x.until = qbClock + hang + 0.4f;
                qbHung[i] = x;
                x.who.Knockdown("퀸 대검", hang + 2.2f);
            }
            QbGhost(far > 0.05f);
            QbTell(M.CheckWind, null, planPoint, planDir, T.CheckWind, new Vector3(far, 0f, qbShow));
        }

        /// <summary>On one of the eight lines from her square, at any height a piece can stand, jump or hang, no wall between.</summary>
        bool QbInStar(RagdollPawn o)
        {
            Vector3 off = o.bodies[0].position - (qbFeet + Vector3.up * 0.45f), right = Vector3.Cross(Vector3.up, planDir);
            float l = Mathf.Abs(Vector3.Dot(off, planDir)) / T.Square, c = Mathf.Abs(Vector3.Dot(off, right)) / T.Square, far = Mathf.Max(l, c);
            if (far > T.Star + 0.6f || off.y < -T.OpenLow || off.y > T.OpenOver) return false;
            if (far > T.StarNear && Mathf.Min(Mathf.Min(l, c), Mathf.Abs(l - c) * 0.707f) > T.StarHalf) return false;
            return QbSees(o, 0.8f);
        }

        bool QbHangs(RagdollPawn o)
        {
            foreach (var x in qbHung)
                if (x.who == o) return true;
            return false;
        }

        void QbCheck(PawnRushSkillParams s)
        {
            facing = planDir;
            HoldStill(0.05f);
            Vector3 look = new Vector3(0f, 0f, qbShow);
            if (planPhase == PlanPhase.Windup)
            {
                if (qbGhost)
                {
                    QbCarryTo(QbOnTrack(qbLong * Mathf.Clamp01(planTime / T.CheckMove), 0f));
                    if (planTime > T.CheckMove + 0.05f) QbGhost(false);
                }
                if (planTime < T.CheckWind) return;
                planPoint = qbFeet = FeetPoint;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbTell(M.CheckGo, null, qbFeet, planDir, T.CheckGo, look);
                foreach (var o in All)
                {
                    if (!QbFoe(o) || !QbInStar(o) && !QbHangs(o)) continue;
                    qbPassed.Add(o);
                    if (!QbHangs(o)) o.GiveCc(Cc4.Frozen, T.CheckGo + T.CheckHush + 0.35f, this, null, PawnRushSkillIds.QueenBlade);
                    QbTell(M.CheckCut, o, o.bodies[(int)BodyId.Chest].position, FlatDir(o.bodies[0].position - qbFeet));
                }
                return;
            }
            skillGrace = Mathf.Max(skillGrace, 0.2f);
            if (planPhase == PlanPhase.Active)
            {
                if (qbBeat == 0 && planTime >= T.CheckGo)
                {
                    qbBeat = 1;
                    QbTell(M.CheckStop, null, qbFeet, planDir, T.CheckHush, look);
                }
                if (planTime < T.CheckGo + T.CheckHush) return;
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                QbTell(M.CheckBurst, null, qbFeet, planDir, 0f, look);
                foreach (var o in All)
                    if (QbFoe(o) && (qbPassed.Contains(o) || QbInStar(o)))
                        qbDue.Add((o, Flat(o.bodies[0].position - qbFeet).magnitude / T.Square * T.StarRun));
                qbPassed.Clear();
                if (qbDue.Count == 0) QbTell(M.Miss, null, FeetPoint, planDir, 1f);
            }
            for (int i = qbDue.Count - 1; i >= 0; i--)
            {
                var (o, at) = qbDue[i];
                if (planTime < at) continue;
                qbDue.RemoveAt(i);
                for (int k = qbHung.Count - 1; k >= 0; k--)
                    if (qbHung[k].who == o) qbHung.RemoveAt(k);
                if (!QbFoe(o)) continue;
                if (o.CurrentCc == Cc4.Frozen) o.EndCc(true);
                Vector3 way = Flat(o.bodies[0].position - qbFeet);
                if (way.sqrMagnitude < 0.04f) way = Quaternion.Euler(0f, 45f * i, 0f) * planDir;
                // (Out, but on the board still: the next blow is to find them there.)
                float dist = Mathf.Clamp(T.StarOut * Random.Range(0.8f, 1.2f) - 0.35f * way.magnitude, 0.9f, 3f);
                QbHit(o, QbArc(way, dist, T.StarHigh * Random.Range(0.85f, 1.2f)), QbAnyTurn(way, 17f), T.LinkLies[2], "퍼페추얼 체크", M.CheckHit);
            }
            QbRests(s, T.CheckRest);
        }

        // ---------------------------------------------------------------- 4 퀸 희생

        /// <summary>Where she left the floor: the shadow goes no farther than FallFar from it.</summary>
        Vector3 qbFrom;

        void QbFall(PawnRushSkillParams s, float dt)
        {
            facing = planDir;
            // (Not while she is up there: SetInput would keep the keys that push the shadow from her.)
            if (planPhase != PlanPhase.Active) HoldStill(0.05f);
            Vector3 look = new Vector3(0f, 0f, qbShow);
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < T.FallWind) return;
                planPoint = qbFeet = qbFrom = FeetPoint;
                qbHips = bodies[0].position.y - qbFeet.y;
                QbStance();
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbGhost(true);
                QbTell(M.FallUp, null, qbFeet, planDir, T.FallAir, look);
                return;
            }
            skillGrace = Mathf.Max(skillGrace, 0.25f);
            if (planPhase == PlanPhase.Active)
            {
                float left = T.FallAir - planTime, up = planTime < T.FallUp ? Mathf.Pow(planTime / T.FallUp, 1.6f) : Mathf.Clamp01(left / T.FallDrop);
                if (planTime > T.FallUp && left > T.FallLock) QbSteer(dt);
                QbCarryTo(planPoint + Vector3.up * (qbHips + T.FallFrom * up));
                if (left > 0f) return;
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                qbFeet = planPoint;
                QbTell(M.FallDown, null, qbFeet, planDir, T.FallRound, look);
                foreach (var o in All)
                    if (QbFoe(o) && QbUnder(o)) qbDue.Add((o, Flat(o.bodies[0].position - qbFeet).magnitude / 26f));
                if (qbDue.Count == 0) QbTell(M.Miss, null, qbFeet, planDir, 1f);
            }
            if (planTime < 0.12f) QbCarryTo(planPoint + Vector3.up * qbHips);
            else QbGhost(false);
            for (int i = qbDue.Count - 1; i >= 0; i--)
            {
                var (o, at) = qbDue[i];
                if (planTime < at) continue;
                qbDue.RemoveAt(i);
                if (!QbFoe(o)) continue;
                if (o.CurrentCc == Cc4.Frozen) o.EndCc(true);
                Vector3 way = Flat(o.bodies[0].position - qbFeet);
                float near = 1f - Mathf.Clamp01(way.magnitude / T.FallRound);
                if (way.sqrMagnitude < 0.04f) way = Quaternion.Euler(0f, 70f * i, 0f) * planDir;
                // (The nearer, the higher; all of them down round her again.)
                QbHit(o, QbArc(way, T.FallOut * Random.Range(0.85f, 1.15f) * (0.7f + 0.5f * near), T.FallHigh * Mathf.Lerp(0.6f, 1.35f, near)), QbAnyTurn(way, 16f), T.LinkLies[3], "퀸 희생", M.FallHit);
            }
            QbRests(s, T.FallRest);
        }

        /// <summary>The shadow goes where her keys push it, over the floor, not through a wall nor over a drop.</summary>
        void QbSteer(float dt)
        {
            Vector3 keys = Vector3.ClampMagnitude(Flat(skillMoveRaw), 1f);
            if (keys.sqrMagnitude < 0.01f) return;
            Vector3 to = planPoint + keys * (T.FallSpeed * dt), off = Flat(to - qbFrom);
            if (off.magnitude > T.FallFar) to = new Vector3(qbFrom.x, to.y, qbFrom.z) + off.normalized * T.FallFar;
            Vector3 step = Flat(to - planPoint);
            if (step.sqrMagnitude < 1e-8f || SolidRay(planPoint + Vector3.up * 1.35f, step.normalized, step.magnitude + 0.5f, out _)) return;
            if (!SolidRay(to + Vector3.up * 1.3f, Vector3.down, 3.2f, out var floor) || floor.normal.y < 0.6f) return;
            planPoint = floor.point;
        }

        /// <summary>Round where she comes down, at any height a piece can stand or jump to, no wall between.</summary>
        bool QbUnder(RagdollPawn o)
        {
            Vector3 off = o.bodies[0].position - (qbFeet + Vector3.up * 0.45f);
            if (off.y < -T.OpenLow || off.y > T.OpenOver || Flat(off).magnitude > T.FallRound) return false;
            return QbSees(o, 1.1f);
        }

        /// <summary>From over her feet (low, higher, higher still) no wall is before him.</summary>
        bool QbSees(RagdollPawn o, float low)
        {
            Vector3 to = o.bodies[(int)BodyId.Chest].position;
            for (float high = low; high < 3.2f; high += 1.2f)
            {
                Vector3 from = qbFeet + Vector3.up * high;
                if (!SolidRay(from, (to - from).normalized, Mathf.Max(0f, (to - from).magnitude - 0.35f), out _)) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- 5 체크메이트

        /// <summary>Before her as far as the sword reaches, at most <paramref name="half"/> metres to its side: however high, it comes from the sky.</summary>
        bool QbUnderSword(RagdollPawn o, float half)
        {
            Vector3 off = o.bodies[0].position - (qbFeet + Vector3.up * 0.45f), right = Vector3.Cross(Vector3.up, planDir);
            float l = Vector3.Dot(off, planDir), c = Mathf.Abs(Vector3.Dot(off, right));
            return l > 0.1f && l < T.MateFar + 0.3f && c < half && off.y > -T.OpenLow && off.y < T.MateOver && QbSees(o, 0.9f);
        }

        void QbMate(PawnRushSkillParams s)
        {
            facing = planDir;
            HoldStill(0.05f);
            Vector3 look = new Vector3(0f, 0f, qbShow);
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < T.MateWind) return;
                planPoint = qbFeet = FeetPoint;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbTell(M.MateDrop, null, qbFeet, planDir, T.MateDrop, look);
                return;
            }
            skillGrace = Mathf.Max(skillGrace, 0.25f);
            if (planPhase == PlanPhase.Active)
            {
                if (qbBeat == 0 && planTime >= T.MateDrop)
                {
                    qbBeat = 1;
                    QbTell(M.MateLand, null, qbFeet, planDir, T.MateHush, look);
                    foreach (var o in All)
                    {
                        if (!QbFoe(o) || !QbUnderSword(o, T.MateHalf)) continue;
                        if (o.CurrentCc == Cc4.Frozen) o.EndCc(true);
                        if (QbHit(o, Vector3.up * 0.1f, Vector3.zero, T.MateHush + T.MateTip + T.MateTipping + T.MateTipGap * qbMated.Count + T.MateLies, "체크메이트", M.MateCut)) QbStandUp(o);
                        qbPassed.Add(o);
                    }
                    // (The nearest goes first.)
                    qbMated.Sort((x, y) => x.along.CompareTo(y.along));
                }
                if (planTime < T.MateDrop + T.MateHush) return;
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                QbTell(M.MateSplit, null, qbFeet, planDir, 0f, look);
                for (int i = 0; i < qbMated.Count; i++)
                {
                    qbMated[i].split = qbClock;
                    qbMated[i].tipAt = T.MateTip + T.MateTipGap * i;
                }
                foreach (var o in All)
                    if (QbFoe(o) && !qbPassed.Contains(o) && QbUnderSword(o, T.MateWide) && o.bodies[0].position.y - qbFeet.y < T.OpenOver)
                        qbDue.Add((o, Mathf.Max(0f, Vector3.Dot(o.bodies[0].position - qbFeet, planDir)) / 45f));
                if (qbDue.Count == 0 && qbPassed.Count == 0) QbTell(M.Miss, null, FeetPoint, planDir, 1f);
            }
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            for (int i = qbDue.Count - 1; i >= 0; i--)
            {
                var (o, at) = qbDue[i];
                if (planTime < at) continue;
                qbDue.RemoveAt(i);
                if (!QbFoe(o)) continue;
                if (o.CurrentCc == Cc4.Frozen) o.EndCc(true);
                float c = Vector3.Dot(o.bodies[0].position - qbFeet, right);
                Vector3 way = right * (Mathf.Abs(c) > 0.2f ? Mathf.Sign(c) : (i & 1) == 0 ? 1f : -1f) + planDir * Random.Range(-0.2f, 0.3f);
                QbHit(o, QbArc(way, T.MateOut * Random.Range(0.85f, 1.25f), T.MateHigh * Random.Range(0.85f, 1.25f)), QbAnyTurn(way, 14f), 2.2f, "체크메이트", M.MateHit);
            }
            QbRests(s, T.MateRest);
        }

        /// <summary>One who is mated: upright on the board, stiff, with it when it heaves, then over like a king laid down.</summary>
        sealed class QbMated
        {
            public RagdollPawn who;
            public float born, split = -1f, tipAt, along, side, off;
            public bool down;
            public Vector3 foot;
            public Quaternion turn;
            public Vector3[] from;
            public Quaternion[] was;
        }
        readonly List<QbMated> qbMated = new List<QbMated>();

        void QbStandUp(RagdollPawn o)
        {
            Vector3 hips = o.bodies[0].position, right = Vector3.Cross(Vector3.up, planDir), off = hips - qbFeet;
            float c = Vector3.Dot(off, right);
            var x = new QbMated { who = o, born = qbClock, along = Vector3.Dot(off, planDir), off = Mathf.Abs(c), side = Mathf.Abs(c) > 0.1f ? Mathf.Sign(c) : (qbMated.Count & 1) == 0 ? 1f : -1f };
            x.foot = SolidRay(hips + Vector3.up * 0.3f, Vector3.down, 9f, out var floor) ? floor.point : new Vector3(hips.x, qbFeet.y, hips.z);
            x.turn = Quaternion.LookRotation(-planDir);   // (face to face with her)
            x.from = new Vector3[o.bodies.Length];
            x.was = new Quaternion[o.bodies.Length];
            for (int i = 0; i < o.bodies.Length; i++)
            {
                if (o.bodies[i] == null) continue;
                x.from[i] = o.bodies[i].position;
                x.was[i] = o.bodies[i].rotation;
            }
            qbMated.Add(x);
        }

        /// <summary>Each step: they stand, ride the board, go over, and lie there as they fell, rocking on their round side until they are
        /// still. (Let go limp as he hit the floor, the body threw itself back up on its feet within 0.3 s.)</summary>
        void QbStands()
        {
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            for (int n = qbMated.Count - 1; n >= 0; n--)
            {
                var x = qbMated[n];
                var o = x.who;
                if (o == null || o.State != PawnState.Ragdoll || o.NetworkPuppet) { qbMated.RemoveAt(n); continue; }
                float t = qbClock - x.born, k = Mathf.Clamp01(t / T.MateStand), lift = 0f, lean = 0f, over = 0f, lain = 0f;
                k = 1f - (1f - k) * (1f - k);
                if (x.split >= 0f)
                {
                    float w = qbClock - x.split;
                    lean = T.MateTilt(w - Mathf.Max(0f, x.along) / T.Square * T.MateRun);
                    lift = Mathf.Max(0f, (T.MateFiles + 0.5f) * T.Square - x.off) * Mathf.Sin(lean * Mathf.Deg2Rad);
                    over = Mathf.Clamp01((w - x.tipAt) / T.MateTipping);
                    lain = Mathf.Max(0f, w - x.tipAt - T.MateTipping);
                }
                // (Struck by somebody else as he lies there: he goes with that.)
                if (x.down && o.bodies[0].linearVelocity.sqrMagnitude > 9f) { qbMated.RemoveAt(n); continue; }
                Vector3 away = right * x.side, foot = x.foot + Vector3.up * lift;
                const float Base = 0.27f;   // (over the edge of its foot, as wide as the body is there: any nearer and it lies in the floor)
                float knock = 7f * Mathf.Exp(-7f * lain) * Mathf.Abs(Mathf.Sin(13f * lain)), rock = 34f * x.side * Mathf.Exp(-1.5f * lain) * Mathf.Sin(6.5f * lain);
                Quaternion tip = Quaternion.AngleAxis(lean + (86f - knock - lean) * Mathf.Pow(over, 2.3f), Vector3.Cross(Vector3.up, away));
                Vector3 edge = foot + away * Base, axis = tip * Vector3.up;
                Quaternion roll = Quaternion.AngleAxis(rock, axis);
                Vector3 mid = edge + tip * (foot - edge) + Vector3.Cross(axis, Vector3.up) * (rock * Mathf.Deg2Rad * Base);
                for (int i = 0; i < o.bodies.Length; i++)
                {
                    var rb = o.bodies[i];
                    if (rb == null || rb.isKinematic) continue;
                    Vector3 at = mid + roll * (tip * (Vector3.up * o.standHeight + x.turn * o.bindPos[i]));
                    Quaternion turn = roll * tip * (x.turn * o.bindRot[i]);
                    rb.position = k < 1f ? Vector3.Lerp(x.from[i], at, k) : at;
                    rb.rotation = k < 1f ? Quaternion.Slerp(x.was[i], turn, k) : turn;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                if (over < 1f || x.down) continue;
                x.down = true;   // (until he gets up: State)
                QbTell(M.MateDown, o, o.bodies[0].position, away);
            }
        }

        // ---------------------------------------------------------------- those who hang in the air

        /// <summary>Held up in the air, limp and slowly turning, as if there were no weight in him.</summary>
        void QbHang(float dt)
        {
            if (qbHung.Count == 0) return;
            QbPull(out float rising, out float falling);
            float k = 1f - Mathf.Exp(-6.5f * dt);
            for (int i = qbHung.Count - 1; i >= 0; i--)
            {
                var x = qbHung[i];
                if (x.who == null || x.who.State != PawnState.Ragdoll || x.who.NetworkPuppet || qbClock > x.until) { qbHung.RemoveAt(i); continue; }
                Vector3 c = x.who.bodies[0].position, off = Vector3.ProjectOnPlane(x.home - c, Vector3.up);
                float t = qbClock - x.born, want = x.y + 0.13f * Mathf.Sin(t * 2.6f + i * 1.7f);
                Vector3 v = Vector3.ClampMagnitude(off * 1.6f, 1.2f) + Vector3.up * Mathf.Clamp((want - c.y) * 5f, -2f, 10f);
                foreach (var rb in x.who.bodies)
                {
                    if (rb == null || rb.isKinematic) continue;
                    rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, v + Vector3.Cross(x.spin, rb.position - c), k) + Vector3.up * ((rb.linearVelocity.y > 0f ? rising : falling) * dt);
                    rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, x.spin, k * 0.6f);
                }
            }
        }
    }
}
