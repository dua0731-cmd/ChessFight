using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using C = ChessFight.RagdollLab.QueenChainTuning;
using M = ChessFight.RagdollLab.QueenBladeFx;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252, the fourth plan of the queen's combo (dy 2026-12-31, QueenChainTuning in QueenMoves.cs) as the host runs it: her path, whom each
    /// blow takes and where it throws them. Whoever is struck is off at once, the way the force goes; one or many, on the floor or in the air,
    /// up to <see cref="C.Over"/> above and <see cref="C.Low"/> below. Nobody is held: how long one lies is luck, in the air he can paddle, and who
    /// is beyond a blow's edge as it lands is out of it; and in a wind-up or a pause whoever runs into her, takes hold of her or pushes her with a
    /// skill has stopped her. Every PC draws it from the moments (PawnRushSkillFx.QueenChain.cs).
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>planNote in the first blow: the lane is laid.</summary>
        const int QcLaidNote = QbHeavyNote;

        /// <summary>When the key was last asked for a next blow (qbClock); the hit stop still to go; how far she goes.</summary>
        float qcAsked = -9f, qcHold, qcFar;
        /// <summary>How fast she herself has moved just now.</summary>
        float qcSwift;
        /// <summary>A foot or an arm of hers that knocks against a stair or a wall as she turns about where she stands is no fall (OnPartCollision).</summary>
        bool QueenChainSteady => QueenChainTuning.On && QueenBladeBumpProof && qcSwift < 3.5f;
        /// <summary>So far before her stands a wall, as far as the board goes.</summary>
        float qcRoom;
        /// <summary>The board: its middle, the way up from it, its turn (z: her way); the middle of what she can come to of it (no wall before it).</summary>
        Vector3 qcMid, qcIn, qcUp = Vector3.up;
        Quaternion qcTurn = Quaternion.identity;
        /// <summary>Those the blow under way has; it has come together; they have been let go again.</summary>
        readonly List<RagdollPawn> qcTaken = new List<RagdollPawn>();
        bool qcMet, qcLoose;
        /// <summary>The hop back before the second: from there.</summary>
        Vector3 qcHopFrom;
        bool qcHops;
        /// <summary>Those she stood in as she could be touched again (a heap at her feet), and how long at most they pass through one another.</summary>
        readonly List<(RagdollPawn who, float left)> qcThrough = new List<(RagdollPawn, float)>();
        /// <summary>Those this combo has struck, and how much speed each has paddled up in the flight he is on.</summary>
        readonly Dictionary<RagdollPawn, float> qcHad = new Dictionary<RagdollPawn, float>();
        /// <summary>So long an enemy's hand has had her.</summary>
        float qcGripped;
        /// <summary>The crown as something solid, on the PC that runs the skills alone.</summary>
        GameObject qcWalls;
        static readonly HashSet<Collider> QcWallSides = new HashSet<Collider>();
        /// <summary>Only the crown's side, which not every PC has: no floor for what is drawn.</summary>
        internal static bool QcIsWall(Collider c) => QcWallSides.Count > 0 && QcWallSides.Contains(c);

        /// <summary>Degrees wider, metres further back and higher (CameraStandBack): near while she gathers strength, far enough to see all of what it does.</summary>
        Vector3 QcStandBack
        {
            get
            {
                bool wind = planPhase == PlanPhase.Windup;
                switch (QueenBladeStep)
                {
                    case 1: return wind ? planTime < C.Locks - 0.1f ? new Vector3(-10f, -2.2f, -0.1f) : new Vector3(-2f, -0.6f, 0.2f) : new Vector3(3f, -0.2f, 0.4f);
                    case 2: return wind ? new Vector3(-2f, -0.8f, 0.4f) : new Vector3(6f, 1.3f, 1.2f);
                    case 3: return new Vector3(6f, 1.3f, 1.3f);
                    case 4: return wind ? new Vector3(9f, 1.8f, 0.6f) : new Vector3(6f, 1.0f, 1.3f);
                    case 5: return wind ? planTime < C.Beats[4] ? new Vector3(4f, 0.4f, 1.0f) : new Vector3(-1f, -0.9f, 0.5f) : new Vector3(14f, 3.8f, 2.0f);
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
                QcBegin(1);
                return;
            }
            if (HoldBreaks4)
            {
                // Flat or bound, nobody does this (R1034, skill priority §4-6).
                QbOver(s);
                return;
            }
            qbClock += dt;
            if (press) qcAsked = qbClock;
            if (QcUpset(s, dt)) return;
            QcPaddles(dt);
            qcSwift = Mathf.Max(qcSwift - 20f * dt, bodies[0].linearVelocity.magnitude);
            // A hit stop: her time stands still, here as on every screen.
            float held = Mathf.Min(qcHold, dt);
            qcHold -= held;
            dt -= held;
            planTime += dt;
            int step = planNote & QbStepMask;
            bool rests = planPhase == PlanPhase.Recovery, walks = rests && step < C.Steps && planTime > C.WalkFrom;
            if (!walks) HoldStill(0.05f);
            // (Only while she strikes: in the pause and in the next wind-up a tackle has her.)
            if (planPhase == PlanPhase.Active || rests && planTime < C.SureFor) skillGrace = Mathf.Max(skillGrace, 0.08f);
            switch (step)
            {
                case 1: QcGambit(dt); break;
                case 2: QcBrilliant(); break;
                case 3: QcDouble(); break;
                case 4: QcPin(); break;
                default: QcMate(); break;
            }
            if (planPhase != PlanPhase.Recovery) return;
            if (step >= C.Steps)
            {
                if (planTime >= C.LastRest) QbOver(s);
                return;
            }
            // Struck or not, the next one may follow for a while; or she walks away from it.
            if (planTime >= C.LinkFrom[step - 1])
            {
                planNote |= QbReadyNote;
                if (qbClock - qcAsked < C.AskEarly && CanGoOnQb())
                {
                    QcBegin(step + 1);
                    return;
                }
            }
            if (planTime >= C.LinkUntil || walks && Flat(skillMoveRaw).sqrMagnitude > 0.2f) QbOver(s);
        }

        void QcBegin(int step)
        {
            planNote = (byte)step;
            planPhase = PlanPhase.Windup;
            planTime = 0f;
            qcHold = qcGripped = 0f;
            qcAsked = -9f;
            if (step == 1) qcHad.Clear();
            qcMet = qcLoose = qcHops = false;
            qbDue.Clear();
            qbPassed.Clear();
            qcTaken.Clear();
            QbGhost(false);
            SkillDetail = C.Names[step - 1];
            if (step < 3)
            {
                qbFeet = FeetPoint;
                planDir = AimFlat();
            }
            switch (step)
            {
                case 1:
                    planPoint = qbFeet;
                    QcTell(1, 0, qbFeet, C.Wind[0]);
                    break;
                case 2:
                    QcMakeRoom();
                    QcLayBoard();
                    // Where they fly together and where she comes down: the middle of the board, or as far that way as there is floor and no wall.
                    qcFar = Mathf.Max(0.3f, QcMarch(qbFeet, planDir, Mathf.Min(C.Ahead, qcRoom - 0.5f), 1.6f, 3.5f, true));
                    qcIn = QcOnPlane(qbFeet + planDir * qcFar);
                    planPoint = qcMid;
                    QcTell(2, 0, qcMid, C.Wind[1], qcUp);
                    break;
                case 3:
                    QcTell(3, 0, qcMid, C.Wind[2], qcUp);
                    break;
                default:
                    planPoint = qcIn;
                    QcTell(step, 0, planPoint, C.Wind[step - 1], qcUp);
                    break;
            }
            facing = planDir;
        }

        // ---------------------------------------------------------------- what stops her

        /// <summary>She gathers strength or gets her breath back: whoever gets at her now has stopped her (dy 2026-12-31 13:48, "적의 방해를받아 캔슬당할
        /// 위험이 더 크도록").</summary>
        bool QcOpen => QueenChainTuning.On && QueenBladeStep > 0 && State == PawnState.Active && !qcHops
            && (planPhase == PlanPhase.Windup || planPhase == PlanPhase.Recovery && planTime >= C.SureFor);

        /// <summary>Besides a tackle and a skill: an enemy who runs into her has her over; one who takes hold of her makes her drop it all.</summary>
        bool QcUpset(PawnRushSkillParams s, float dt)
        {
            if (!QcOpen) return false;
            qcGripped = BeingHeld && holder != null && IsEnemyOf(holder) ? qcGripped + dt : 0f;
            if (qcGripped > C.GripBreaks)
            {
                QbGhost(false);
                QbTell(M.Over, holder, FeetPoint, FlatDir(facing), M.Dropped);
                EndPlanSkill();
                StartCooldown(SetFourCooldown(PawnRushSkillIds.QueenBlade, s));
                return true;
            }
            foreach (var o in All)
            {
                if (o == null || o == this || o.bodies == null || o.State != PawnState.Active || o.Climbing || !IsEnemyOf(o)) continue;
                Vector3 to = bodies[0].position - o.bodies[0].position, flat = Flat(to);
                float near = flat.magnitude;
                if (near > C.UpsetNear || near < 0.05f || Mathf.Abs(to.y) > 0.9f) continue;
                if (Vector3.Dot(Flat(o.bodies[0].linearVelocity), flat / near) < C.UpsetSpeed) continue;
                KnockCause(o, null);
                Knockdown("달려와 부딪힘");
                AddVelocity(flat / near * 2.6f + Vector3.up * 1.8f);
                return true;
            }
            return false;
        }

        /// <summary>Whoever flies from a blow of hers kicks and paddles: his own keys bring him a little aside, off the board's edge or out from
        /// under the crown, if he is lucky.</summary>
        void QcPaddles(float dt)
        {
            if (qcHad.Count == 0) return;
            foreach (var o in All)
            {
                if (o == null || !qcHad.TryGetValue(o, out float had) || o.State != PawnState.Ragdoll || o.bodies == null) continue;
                Vector3 way = Flat(o.givenMove);
                if (had >= C.PaddleMost || way.sqrMagnitude < 0.04f || SolidRay(o.bodies[0].position, Vector3.down, 0.55f, out _)) continue;
                float more = Mathf.Min(C.Paddle * dt, C.PaddleMost - had);
                qcHad[o] = had + more;
                o.AddVelocity(way.normalized * more);
            }
        }

        // ---------------------------------------------------------------- what all five share

        bool QcAtHeight(RagdollPawn o, Vector3 floor)
        {
            float y = o.bodies[0].position.y - floor.y;
            return y > -C.Low && y < C.Over;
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

        /// <summary>Struck: the rules every skill's hit goes by, then all of him off exactly at <paramref name="v"/>. False: it did not take him (a
        /// guard, a giant).</summary>
        bool QcHit(RagdollPawn o, Vector3 v, Vector3 spin, int step)
        {
            if (o.CurrentCc == Cc4.Frozen) o.EndCc(true);
            // (Up again out of this very combo he is not safe by having got up: he must be out of the way.)
            if (qcHad.ContainsKey(o)) o.getUpGuardLeft = 0f;
            float lies = C.Lies(step);
            string said = SkillHit(o, v, true, C.Names[step - 1], false, lies);
            if (said == "대상 아님" || said == "멈춤" || said == "거인") return false;
            planNote |= QbWonNote;
            QbTell(M.Chain + step * 10 + 3, o, o.bodies[(int)BodyId.Chest].position, v.sqrMagnitude > 1e-4f ? v.normalized : planDir, v.magnitude);
            if (!skillHitFloored) return false;
            qcHad[o] = 0f;
            QbFling(o, v, spin, lies);
            return true;
        }

        /// <summary>He hangs where he is for this step (a hit stop, never longer).</summary>
        static void QcStill(RagdollPawn o)
        {
            foreach (var rb in o.bodies)
            {
                if (rb.isKinematic) continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>The throw that has him at <paramref name="to"/> after <paramref name="time"/> seconds (a limp body falls faster than it rises).</summary>
        Vector3 QcThrow(Vector3 from, Vector3 to, float time)
        {
            QbPull(out float rising, out float falling);
            float want = to.y - from.y, low = -25f, high = 40f;
            for (int i = 0; i < 22; i++)
            {
                float v = (low + high) * 0.5f, up = Mathf.Max(0f, v / rising), y;
                if (time <= up) y = v * time - 0.5f * rising * time * time;
                else if (v > 0f) y = v * v / (2f * rising) - 0.5f * falling * (time - up) * (time - up);
                else y = v * time - 0.5f * falling * time * time;
                if (y < want) low = v;
                else high = v;
            }
            return Flat(to - from) / Mathf.Max(0.05f, time) + Vector3.up * low;
        }

        static Vector3 QcTumble(float most) => new Vector3(Random.Range(-1f, 1f), Random.Range(-0.4f, 0.4f), Random.Range(-1f, 1f)).normalized * most;

        /// <summary>From her place or from the middle of the board there is no wall before him.</summary>
        bool QcReaches(RagdollPawn o) => QcSees(qcIn, o) || QcSees(qbFeet, o);

        /// <summary>She can be touched again: whoever lies where she stands she must not be thrown up by.</summary>
        void QcPassThrough()
        {
            foreach (var o in All)
            {
                if (o == null || o == this || o.bodies == null || !IsEnemyOf(o)) continue;
                Vector3 off = o.bodies[0].position - bodies[0].position;
                if (Flat(off).magnitude > 1.1f || Mathf.Abs(off.y) > 1.4f || qcThrough.Exists(x => x.who == o)) continue;
                IgnorePiece(o, true);
                qcThrough.Add((o, 4f));
            }
        }

        /// <summary>Each step: those are solid to one another again as soon as they are apart; the crown is gone when she is at it no more.</summary>
        void QcApart(float dt)
        {
            if (qcWalls != null && (QueenBladeStep < 4 || State != PawnState.Active)) QcDropWalls();
            for (int i = qcThrough.Count - 1; i >= 0; i--)
            {
                var (o, left) = qcThrough[i];
                left -= dt;
                if (o != null && o.bodies != null && o.bodies[0] != null)
                {
                    Vector3 off = o.bodies[0].position - bodies[0].position;
                    if (left > 0f && Flat(off).magnitude < 1.1f && Mathf.Abs(off.y) < 1.4f)
                    {
                        qcThrough[i] = (o, left);
                        continue;
                    }
                    IgnorePiece(o, false);
                }
                qcThrough.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- 1 Queen's Gambit: dragged along into a heap

        void QcGambit(float dt)
        {
            Vector3 right = Vector3.Cross(Vector3.up, planDir);
            if (planPhase == PlanPhase.Windup)
            {
                if ((planNote & QcLaidNote) == 0)
                {
                    // She turns with her player's look until the point stops dead on them.
                    planDir = facing = Vector3.RotateTowards(planDir, AimFlat(), 10f * dt, 0f).normalized;
                    if (planTime < C.Locks) return;
                    planNote |= QcLaidNote;
                    planPoint = qbFeet = FeetPoint;
                    qcFar = QcMarch(qbFeet, planDir, C.DashFar, 0.45f, 1.7f, true);
                    QcTell(1, 5, qbFeet, C.Wind[0] - planTime, new Vector3(qcFar, 0f, 0f));
                }
                facing = planDir;
                if (planTime < C.Wind[0]) return;
                qbFeet = FeetPoint;
                qbHips = bodies[0].position.y - qbFeet.y;
                QbStance();
                qcFar = QcMarch(qbFeet, planDir, C.DashFar, 0.45f, 1.7f, true);
                QbLayTrack(Mathf.Max(0.05f, qcFar));
                planPoint = qbFeet;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbGhost(true);
                QcTell(1, 1, qbFeet, C.DashTime, new Vector3(qcFar, 0f, 0f));
                return;
            }
            facing = planDir;
            float t = planPhase == PlanPhase.Active ? planTime : C.DashTime + planTime, along = qcFar * C.DashAt(t);
            if (t < C.DashEnd + 0.05f) QbCarryTo(QbOnTrack(along, 0f));
            else QbGhost(false);
            if (planPhase == PlanPhase.Active)
            {
                foreach (var o in All)
                {
                    if (!QbFoe(o) || qbPassed.Contains(o)) continue;
                    Vector3 off = o.bodies[0].position - qbFeet;
                    float l = Vector3.Dot(off, planDir), c = Vector3.Dot(off, right);
                    if (l < -1.2f || l > along + C.DashFront || Mathf.Abs(c) > C.DashHalf) continue;
                    Vector3 beside = QbOnTrack(Mathf.Clamp(l, 0f, qcFar), 0f) - Vector3.up * qbHips;
                    if (!QcAtHeight(o, beside) || !QcSees(beside, o)) continue;
                    // (The first one stops her for a blink; then she has them all.)
                    if (qbPassed.Count == 0) qcHold = C.HoldDash;
                    qbPassed.Add(o);
                    if (QcHit(o, Vector3.up * 0.5f, Vector3.zero, 1)) qbDue.Add((o, planTime));
                }
            }
            // Off with them ahead of her, tumbling: all into the same heap, just beyond where she stops.
            float room = qbDue.Count > 0 ? QcMarch(qbFeet, planDir, qcFar + C.HeapTo + 0.3f, 1.2f, 6f, false) - 0.3f : 0f;
            for (int i = qbDue.Count - 1; i >= 0; i--)
            {
                var (o, at) = qbDue[i];
                if (planPhase == PlanPhase.Active && planTime <= at) continue;
                qbDue.RemoveAt(i);
                if (!QbFoe(o)) continue;
                float far = Mathf.Min(qcFar + Random.Range(C.HeapFrom, C.HeapTo), Mathf.Max(room, 0.6f));
                Vector3 to = qbFeet + planDir * far + right * Random.Range(-0.9f, 0.9f) - o.bodies[0].position;
                // (Up a stair with her: over its edges first.)
                float rise = QcRise(o, far);
                if (rise > 0.25f) QcMove(o, Vector3.zero, Quaternion.identity, Vector3.up * 0.4f);
                QbFling(o, Flat(to) / C.HeapAir + Vector3.up * (Random.Range(2.4f, 3.6f) + rise / C.HeapAir + (rise > 0.25f ? 1.4f : 0f)), right * 11f + planDir * Random.Range(-5f, 5f) + Vector3.up * Random.Range(-3f, 3f), C.Lies(1));
            }
            if (planPhase != PlanPhase.Active || planTime < C.DashTime) return;
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
        }

        /// <summary>So much higher than the floor under him is the floor at the heap (up a stair with her, or down one).</summary>
        float QcRise(RagdollPawn o, float far)
        {
            Vector3 there = qbFeet + planDir * far, here = o.bodies[0].position;
            there.y = QbOnTrack(qcFar, 0f).y + 2.4f;
            return SolidRay(there, Vector3.down, 5.5f, out var to) && SolidRay(here + Vector3.up * 0.3f, Vector3.down, 4f, out var from) ? Mathf.Clamp(to.point.y - from.point.y, -2.5f, 3.5f) : 0f;
        }

        /// <summary>How far one comes that way, up over whatever is no higher than <paramref name="climb"/> (a stair, a ledge), down as much as
        /// <paramref name="drop"/> at once: 0.4 m before a wall, or to where the floor ends (<paramref name="floors"/>).</summary>
        float QcMarch(Vector3 feet, Vector3 dir, float most, float climb, float drop, bool floors)
        {
            const float Pace = 0.3f, Body = 0.4f;
            float y = feet.y;
            for (float l = 0f; l < most; l += Pace)
            {
                Vector3 at = feet + dir * l;
                at.y = y + climb + 0.12f;
                if (SolidRay(at, dir, Pace + Body, out var wall) && wall.normal.y < 0.6f) return Mathf.Clamp(l + wall.distance - Body, 0f, most);
                at += dir * Pace;
                if (SolidRay(at, Vector3.down, climb + 0.12f + drop, out var floor)) y = floor.point.y;
                else if (floors) return Mathf.Max(0f, l - 0.2f);
            }
            return most;
        }

        // ---------------------------------------------------------------- the board

        /// <summary>A wall close before her (a ledge is none): she goes back as far as the board wants, if she can.</summary>
        void QcMakeRoom()
        {
            const float Whole = C.Ahead + C.Half;
            qcRoom = QcMarch(qbFeet, planDir, Whole, 1.6f, 6f, false);
            if (qcRoom < Whole) qcRoom += 0.4f;
            if (Whole - qcRoom < 0.5f) return;
            float back = QcMarch(qbFeet, -planDir, Mathf.Min(Whole - qcRoom, C.BackMost), 0.45f, 1.7f, true);
            if (back < 0.5f) return;
            Vector3 to = qbFeet - planDir * back;
            if (!SolidRay(to + Vector3.up * 1.2f, Vector3.down, 3.4f, out var floor)) return;
            to.y = floor.point.y;
            qbHips = bodies[0].position.y - qbFeet.y;
            QbStance();
            qcHopFrom = qbFeet;
            qcRoom += back;
            qbFeet = to;
            qcHops = true;
            QbGhost(true);
        }

        /// <summary>The board lies on the floor before her, level or as that slopes (a stair: on its edges).</summary>
        void QcLayBoard()
        {
            Vector3 right = Vector3.Cross(Vector3.up, planDir), mid = qbFeet + planDir * C.Ahead;
            var row = new float[5];
            var on = new List<Vector3>();   // (x to her right, z before the middle, the floor's height there)
            for (int i = 0; i < 5; i++) row[i] = qbFeet.y;
            for (int z = -2; z <= 2; z++)
                for (int x = -2; x <= 2; x++)
                {
                    Vector3 at = mid + planDir * (z * 1.65f) + right * (x * 1.65f);
                    at.y = row[x + 2] + 1.5f;
                    if (!SolidRay(at, Vector3.down, 3.2f, out var floor) || floor.normal.y < 0.55f) continue;
                    row[x + 2] = floor.point.y;
                    on.Add(new Vector3(x * 1.65f, floor.point.y, z * 1.65f));
                }
            float a = qbFeet.y, b = 0f, c = 0f;
            if (on.Count >= 7)
            {
                // The plane that fits best: y = a + b x + c z (least squares).
                double n = on.Count, sx = 0, sz = 0, sy = 0, sxx = 0, szz = 0, sxz = 0, sxy = 0, szy = 0;
                foreach (var p in on) { sx += p.x; sz += p.z; sy += p.y; sxx += p.x * p.x; szz += p.z * p.z; sxz += p.x * p.z; sxy += p.x * p.y; szy += p.z * p.y; }
                double cxx = sxx - sx * sx / n, czz = szz - sz * sz / n, cxz = sxz - sx * sz / n, cxy = sxy - sx * sy / n, czy = szy - sz * sy / n, det = cxx * czz - cxz * cxz;
                if (det > 1e-3)
                {
                    b = Mathf.Clamp((float)((cxy * czz - czy * cxz) / det), -0.55f, 0.55f);
                    c = Mathf.Clamp((float)((czy * cxx - cxy * cxz) / det), -0.55f, 0.55f);
                }
                a = (float)((sy - b * sx - c * sz) / n);
                float over = 0f;
                foreach (var p in on) over = Mathf.Max(over, p.y - (a + b * p.x + c * p.z));
                a += Mathf.Min(over, 0.3f);
            }
            qcMid = new Vector3(mid.x, a, mid.z);
            qcUp = Vector3.Cross(planDir + Vector3.up * c, right + Vector3.up * b).normalized;
            qcTurn = C.BoardTurn(planDir, qcUp);
        }

        Vector3 QcOnPlane(Vector3 at)
        {
            Vector3 off = Flat(at - qcMid);
            at.y = qcMid.y - (qcUp.x * off.x + qcUp.z * off.z) / Mathf.Max(0.3f, qcUp.y);
            return at;
        }

        /// <summary>Where that is on the board: x to her right, y off it, z away from her, from its middle.</summary>
        Vector3 QcOnBoard(Vector3 at) => Quaternion.Inverse(qcTurn) * (at - qcMid);

        /// <summary>Over the board, so far to its sides, along it, and nearer to her than its near edge (past her he is out of it).</summary>
        bool QcOver(RagdollPawn o, float low, float wide, float far, float near)
        {
            Vector3 p = QcOnBoard(o.bodies[0].position);
            return Mathf.Abs(p.x) < wide && p.z < far && p.z > -near && p.y > -low && p.y < C.Over && QcReaches(o);
        }

        void QcTakeAll(int step, float low, float wide, float far, float near)
        {
            qcTaken.Clear();
            foreach (var o in All)
                if (QbFoe(o) && QcOver(o, low, wide, far, near) && QcHit(o, qcUp * 0.5f, Vector3.zero, step)) qcTaken.Add(o);
        }

        /// <summary>All of him moved as one, so that no joint is torn.</summary>
        static void QcMove(RagdollPawn o, Vector3 about, Quaternion turn, Vector3 shift)
        {
            foreach (var rb in o.bodies)
            {
                if (rb.isKinematic) continue;
                rb.position = about + turn * (rb.position - about) + shift;
                rb.rotation = turn * rb.rotation;
            }
        }

        // ---------------------------------------------------------------- 2 Brilliant!!: the board thrown over her shoulder

        void QcBrilliant()
        {
            if (planPhase == PlanPhase.Windup)
            {
                if (qcHops)
                {
                    float u = C.BackAt(planTime, out float high);
                    QbCarryTo(Vector3.Lerp(qcHopFrom, qbFeet, u) + Vector3.up * (high + qbHips));
                    if (planTime > C.BackTime + 0.02f)
                    {
                        qcHops = false;
                        QbGhost(false);
                    }
                }
                if (planTime < C.Wind[1]) return;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                qcHold = C.HoldHeave;
                facing = -planDir;
                QcTell(2, 1, qcMid, C.CarryTime, qcUp);
                QcTakeAll(2, C.Low, C.Half + C.Beside, C.Half + C.Beside, C.Half + 0.4f);
                return;
            }
            facing = -planDir;
            if (planPhase != PlanPhase.Active) return;
            // Up with the floor they stand on: it turns about its far edge.
            float slope = Mathf.Tan(C.Lift(planTime) * Mathf.Deg2Rad);
            foreach (var o in qcTaken)
            {
                if (o == null) continue;
                float need = 0f;
                foreach (var rb in o.bodies)
                {
                    Vector3 p = QcOnBoard(rb.position);
                    if (p.y > -0.6f && Mathf.Abs(p.x) < C.Half + 0.3f && Mathf.Abs(p.z) < C.Half + 0.3f) need = Mathf.Max(need, (C.Half - p.z) * slope + 0.18f - p.y);
                }
                if (need > 0f) QcMove(o, Vector3.zero, Quaternion.identity, qcUp * need);
                if (qcHold > 0f) QcStill(o);
            }
            if (planTime < C.CarryTime) return;
            // Each up from where he stood: who was near the edge comes down near it, or beyond.
            float mid = Vector3.Dot(qcIn - qcMid, planDir);
            foreach (var o in qcTaken)
            {
                if (o == null || !QbFoe(o)) continue;
                Vector3 b = QcOnBoard(o.bodies[0].position);
                float side = Mathf.Clamp(b.x * 0.85f + Random.Range(-1.1f, 1.1f), -3.3f, 3.3f), along = Mathf.Clamp((b.z - mid) * 0.6f + Random.Range(-0.9f, 0.9f), -2.2f, 2.2f);
                Vector3 to = qcIn + qcTurn * new Vector3(side, 0f, Mathf.Min(along, QcBeyond)) + Vector3.up * (C.AirHigh + Random.Range(-0.45f, 0.75f));
                qcHad[o] = 0f;
                QbFling(o, QcThrow(o.bodies[0].position, to, C.AirTime), QcTumble(7f), C.Lies(2));
            }
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
        }

        // ---------------------------------------------------------------- 3 Double Check: the board shut on them

        void QcDouble()
        {
            facing = -planDir;
            if (planPhase == PlanPhase.Windup)
            {
                // Its halves rise like wings, and with them whoever is on it: who is quick is off it still.
                float slope = Mathf.Tan(C.Wing(planTime - C.WingsFrom) * Mathf.Deg2Rad);
                foreach (var o in All)
                {
                    if (!QbFoe(o) || !QcOver(o, 1f, C.Half + C.Beside, C.Half + C.Beside, C.Half + C.Beside)) continue;
                    float need = 0f;
                    foreach (var rb in o.bodies)
                    {
                        Vector3 p = QcOnBoard(rb.position);
                        if (p.y > -0.6f && Mathf.Abs(p.x) < C.Half * 0.92f && Mathf.Abs(p.z) < C.Half) need = Mathf.Max(need, Mathf.Abs(p.x) * slope + 0.12f - p.y);
                    }
                    if (need <= 0f) continue;
                    QcMove(o, Vector3.zero, Quaternion.identity, qcUp * need);
                    foreach (var rb in o.bodies)
                        if (!rb.isKinematic && rb.linearVelocity.y < 0f) rb.linearVelocity = Flat(rb.linearVelocity);
                }
                if (planTime < C.Wind[2]) return;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QcTell(3, 1, qcMid, C.Snap, qcUp);
                QcTakeAll(3, C.Low, C.ClapWide, C.ClapLong, C.ClapLong);
                return;
            }
            if (planPhase == PlanPhase.Active)
            {
                foreach (var o in qcTaken) if (o != null) QcPress(o, C.Shut(planTime + 0.02f));
                if (planTime < C.Snap) return;
                if (!qcMet)
                {
                    qcMet = true;
                    qcHold = C.HoldClap;
                    return;
                }
                if (planTime < C.Snap + 0.02f) return;
                // Out at the top like a piece of soap, all of them.
                foreach (var o in qcTaken)
                {
                    if (o == null || !QbFoe(o)) continue;
                    qcHad[o] = 0f;
                    QbFling(o, Vector3.up * Random.Range(5.4f, 6.8f), Vector3.zero, C.Lies(3));
                }
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                return;
            }
            if (qcLoose || planTime < 0.20f) return;
            // (The halves fall open: now they may go to the sides.)
            qcLoose = true;
            float first = Random.Range(0f, 360f);
            for (int i = 0; i < qcTaken.Count; i++)
            {
                var o = qcTaken[i];
                if (o == null || !QbFoe(o)) continue;
                // Down again all round, some nearer to the middle, some further off.
                Vector3 ring = Quaternion.Euler(0f, first + 360f * i / qcTaken.Count + Random.Range(-14f, 14f), 0f) * planDir * Random.Range(0.9f, 2.25f);
                float ahead = Vector3.Dot(ring, planDir);
                if (ahead > QcBeyond) ring -= (ahead + Mathf.Max(ahead, 0.4f)) * planDir;   // (a wall there: on this side of it)
                QbFling(o, QcThrow(o.bodies[0].position, qcIn + ring + Vector3.up * 0.35f, Random.Range(0.78f, 0.95f)), QcTumble(8f), C.Lies(3));
            }
        }

        /// <summary>So far beyond the middle they can fly before a wall is there.</summary>
        float QcBeyond => qcRoom - qcFar - 0.5f;

        /// <summary>He is swept between the halves, laid along the board as they close on him.</summary>
        void QcPress(RagdollPawn o, float angle)
        {
            Vector3 hips = o.bodies[0].position, h = QcOnBoard(hips);
            if (angle < 4f || h.y > C.Half + 0.5f) return;
            Vector3 way = Vector3.zero;
            foreach (var rb in o.bodies)
            {
                Vector3 off = rb.position - hips;
                if (off.sqrMagnitude > way.sqrMagnitude) way = off;
            }
            // His length from side to side goes: up and along is where there is room.
            Quaternion turn = Quaternion.identity;
            Vector3 side = qcTurn * Vector3.right, upright = Vector3.ProjectOnPlane(way, side);
            if (upright.sqrMagnitude < 0.02f) upright = qcUp;
            if (way.sqrMagnitude > 0.01f) turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(way, upright), Mathf.InverseLerp(25f, 80f, angle));
            float room = Mathf.Max(0f, Mathf.Max(0f, h.y) / Mathf.Tan(angle * Mathf.Deg2Rad) + 0.16f * Mathf.Sin(angle * Mathf.Deg2Rad) - 0.27f);
            Vector3 shift = side * (Mathf.Clamp(h.x, -room, room) - h.x);
            QcMove(o, hips, turn, shift);
            float low = 0f;
            foreach (var rb in o.bodies)
            {
                low = Mathf.Max(low, 0.12f - QcOnBoard(rb.position).y);
                if (rb.isKinematic) continue;
                rb.linearVelocity = qcHold > 0f ? Vector3.zero : Vector3.ProjectOnPlane(rb.linearVelocity, side);
                rb.angularVelocity = Vector3.zero;
            }
            if (low > 0f) QcMove(o, Vector3.zero, Quaternion.identity, qcUp * Mathf.Min(low, 0.4f));
        }

        // ---------------------------------------------------------------- 4 Absolute Pin: a crown out of the sky, round all of them

        void QcPin()
        {
            facing = planDir;
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < C.Wind[3]) return;
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QcTell(4, 1, planPoint, C.CrownFall, qcUp);
                return;
            }
            if (planPhase == PlanPhase.Active)
            {
                if (planTime < C.CrownFall) return;
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                qcHold = C.HoldCrown;
                QcTell(4, 2, planPoint, C.CrownRound, qcUp);
                qcTaken.Clear();
                foreach (var o in All)
                {
                    if (!QbFoe(o) || !QcAtHeight(o, planPoint)) continue;
                    Vector3 off = Flat(o.bodies[0].position - planPoint);
                    float far = off.magnitude;
                    if (far > C.CrownRound + 0.5f || !QcReaches(o)) continue;
                    // Right under its rim: to the one side of it or to the other.
                    float to = far < C.CrownRound + 0.05f ? Mathf.Min(far, C.CrownRound - 0.62f) : C.CrownRound + 0.66f;
                    if (Mathf.Abs(to - far) > 0.01f) QcMove(o, Vector3.zero, Quaternion.identity, off / far * (to - far));
                    qcTaken.Add(o);
                }
                QcRaiseWalls();
            }
            if (qcHold > 0f)
            {
                foreach (var o in qcTaken) if (o != null && o.State == PawnState.Ragdoll) QcStill(o);
                return;
            }
            if (!qcLoose)
            {
                // The floor jumps under them; whom its rim has knocked aside is out of it.
                qcLoose = true;
                foreach (var o in qcTaken)
                {
                    if (o == null || !QbFoe(o)) continue;
                    Vector3 off = Flat(o.bodies[0].position - planPoint);
                    float far = off.magnitude;
                    Vector3 way = far > 0.05f ? off / far : planDir;
                    bool inside = far < C.CrownRound;
                    QcHit(o, inside ? Vector3.up * Random.Range(3.6f, 5.0f) - way * (0.5f * far) + QcTumble(0.9f) : way * 1.6f + Vector3.up * 3.4f, QcTumble(inside ? 6f : 10f), 4);
                }
                return;
            }
            if (qcMet || planTime < 0.30f) return;
            // (It rocks on its rim and is still: a last little hop for those who lie in it.)
            qcMet = true;
            foreach (var o in qcTaken)
            {
                if (o == null || !QbFoe(o) || o.State != PawnState.Ragdoll) continue;
                Vector3 off = Flat(o.bodies[0].position - planPoint);
                if (off.magnitude < C.CrownRound && QcOnBoard(o.bodies[0].position).y < 0.8f) o.AddVelocity(Vector3.up * Random.Range(1.6f, 2.4f));
            }
        }

        /// <summary>Its side stands in everybody's way but hers and her side's: high where its points are, between them low enough for a jump.</summary>
        void QcRaiseWalls()
        {
            const int N = 16;
            QcDropWalls();
            qcWalls = new GameObject("Queen's crown");
            qcWalls.transform.SetPositionAndRotation(planPoint, qcTurn);
            float wide = 2f * C.CrownRound * Mathf.Tan(Mathf.PI / N) + 0.06f;
            for (int i = 0; i < N; i++)
            {
                float high = (i & 1) == 0 ? C.CrownPoint : C.CrownLow;
                Quaternion turn = Quaternion.Euler(0f, 360f * i / N, 0f);
                var side = new GameObject("Side").transform;
                side.SetParent(qcWalls.transform, false);
                side.localRotation = turn;
                side.localPosition = turn * Vector3.forward * C.CrownRound + Vector3.up * (high * 0.5f - 0.2f);
                var box = side.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(wide, high + 0.4f, 0.24f);
                side.gameObject.AddComponent<CameraSeeThrough>();
                QcWallSides.Add(box);
                foreach (var o in All)
                    if (o != null && o.ownColliders != null && !IsEnemyOf(o))
                        foreach (var c in o.ownColliders) if (c != null) Physics.IgnoreCollision(c, box, true);
            }
            Destroy(qcWalls, 12f);
        }

        void QcDropWalls()
        {
            if (qcWalls != null)
            {
                qcWalls.SetActive(false);
                Destroy(qcWalls);
            }
            qcWalls = null;
            QcWallSides.RemoveWhere(c => c == null || !c.gameObject.activeInHierarchy);
        }

        // ---------------------------------------------------------------- 5 Checkmate: everything off from the middle, eight ways

        void QcMate()
        {
            facing = planDir;
            if (planPhase == PlanPhase.Windup)
            {
                if (planTime < C.Wind[4]) return;
                qbHips = bodies[0].position.y - FeetPoint.y;
                QbStance();
                planPhase = PlanPhase.Active;
                planTime = 0f;
                QbGhost(true);
                QcTell(5, 1, planPoint, C.LeapTime, qcUp);
                // As she stamps off, everything in the crown jumps: they are in the air as she comes.
                foreach (var o in All)
                {
                    if (!QbFoe(o)) continue;
                    Vector3 off = Flat(o.bodies[0].position - planPoint);
                    float up = QcOnBoard(o.bodies[0].position).y;
                    if (off.magnitude > C.CrownRound || up < -0.5f || up > 1.8f) continue;
                    QcHit(o, QcThrow(o.bodies[0].position, planPoint + off * 0.75f + Vector3.up * Random.Range(1.5f, 2.4f), C.LeapTime), QcTumble(7f), 5);
                }
                return;
            }
            if (planPhase == PlanPhase.Active)
            {
                C.LeapAt(planTime, qcFar, out float ahead, out float high);
                Vector3 at = qbFeet + planDir * ahead;
                at.y = Mathf.Lerp(qbFeet.y, planPoint.y, Mathf.Clamp01(ahead / qcFar)) + high + qbHips;
                QbCarryTo(at);
                if (planTime < C.LeapTime) return;
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                qcHold = C.HoldStrike;
                QcDropWalls();
                QcTell(5, 2, planPoint, C.MateRound, qcUp);
                qcTaken.Clear();
                foreach (var o in All)
                    if (QbFoe(o) && Flat(o.bodies[0].position - planPoint).magnitude < C.MateRound && QcAtHeight(o, planPoint) && QcSees(planPoint, o)) qcTaken.Add(o);
            }
            if (planTime < QueenMoves.MateUp + 0.03f)
            {
                // She ends beside the sword she has planted.
                float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(QueenMoves.MateLow, QueenMoves.MateUp, planTime));
                Vector3 at = planPoint + planDir * Mathf.Lerp(-0.26f, 0f, u) + Vector3.Cross(Vector3.up, planDir) * (QueenMoves.EndsBeside * u);
                QbCarryTo(at + Vector3.up * qbHips);
            }
            else QbGhost(false);
            if (qcLoose) return;
            if (qcHold > 0f)
            {
                foreach (var o in qcTaken) if (o != null && o.State == PawnState.Ragdoll) QcStill(o);
                return;
            }
            qcLoose = true;
            // The ways are shared out: each goes the one of the eight that is nearest to where he is and still free (and no wall close by in it).
            var free = new List<int>();
            bool lone = qcTaken.Count == 1;
            var ways = new List<int>();
            for (int k = 0; k < 8; k++)
                if (!SolidRay(planPoint + Vector3.up, Quaternion.Euler(0f, k * 45f, 0f) * planDir, 2.6f, out _)) ways.Add(k);
            if (ways.Count == 0) for (int k = 0; k < 8; k++) ways.Add(k);
            foreach (var o in qcTaken)
            {
                if (o == null || !QbFoe(o)) continue;
                if (free.Count == 0) free.AddRange(ways);
                Vector3 off = Flat(o.bodies[0].position - planPoint);
                float yaw = Vector3.SignedAngle(planDir, off.sqrMagnitude > 0.01f ? off : planDir, Vector3.up);
                int best = 0;
                for (int i = 1; i < free.Count; i++)
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, free[i] * 45f)) < Mathf.Abs(Mathf.DeltaAngle(yaw, free[best] * 45f))) best = i;
                Vector3 way = Quaternion.Euler(0f, free[best] * 45f, 0f) * planDir;
                free.RemoveAt(best);
                // All its force as far as the crown stood; at the ends of the carpets hardly more than a push.
                float near = 1f - Mathf.Clamp01((off.magnitude - C.CrownRound) / (C.MateRound - C.CrownRound));
                Vector3 v = way * (Mathf.Lerp(4f, lone ? 14f : Random.Range(11.5f, 14.5f), near)) + Vector3.up * Mathf.Lerp(3.6f, lone ? 10.5f : Random.Range(7.5f, 10.5f), near);
                QcHit(o, v, QbAnyTurn(way, 16f), 5);
            }
        }
    }
}
