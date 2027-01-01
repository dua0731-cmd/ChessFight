using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// K-궁 킹 워크 (JY-skill-lab, 2026-11-22, Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6.6): in the endgame the king is a fighting
    /// piece - Short–Timman 1991, the king walking up the board to mate. For 12 s (×1.5 18, ×2 24):
    ///
    ///   the walk       the king is drawn 1.5x his size and walks 1.8x as fast; nothing floors him; an enemy in his way
    ///                  is shoved aside.
    ///   the carpet     a red carpet 100 m long behind him: at the key straight back from where he stands (on the floors
    ///                  it meets), then the way he walks; it keeps its 100 m. Every PC lays the same one from the cast's
    ///                  moment and the king's walk (KwCarpetPoint).
    ///   the train      a teammate on the carpet is pulled along it to the king (40 m/s) and walks in his train, 2.5 m
    ///                  apart, at his speed; knocked over or pushed off its place (3 m), it leaves the train.
    ///   the majority   the king and three in his train (four of six): he grows again (1.8x) and walks 2.2x as fast.
    ///   the crown      the left click: 0.4 s of warning (a fan on the floor ahead), then a shock wave through the 30 m
    ///                  fan ahead (70°): enemies in it thrown 15 m and floored 2 s; 1 s between, three (×1.5 four, ×2 six).
    ///   the end        his time out: his size back, the train set down, and the judgement (enemies hit and teammates
    ///                  brought both count).
    ///
    /// planNote: the waves left (low four bits), the train (KwTrainShift, 0..7), KwGrown. Not seen in Unity yet.
    /// </summary>
    public partial class RagdollPawn
    {
        public const byte KwWavesMask = 15, KwTrainShift = 4, KwTrainMask = 7, KwGrown = 128;

        bool kwOn, kwGrown, kwWinding;
        float kwScale = 1f, kwShoveAt, kwWaveT, kwWaveGap;
        int kwBrought;
        Vector3 kwWaveDir;
        readonly List<Vector3> kwCarpet = new List<Vector3>();
        readonly List<RagdollPawn> kwTrain = new List<RagdollPawn>();
        readonly Dictionary<RagdollPawn, float> kwPulling = new Dictionary<RagdollPawn, float>();
        static readonly List<RagdollPawn> kwScratch = new List<RagdollPawn>();

        /// <summary>The king's walk's speed on the run now (SkillMoveScale).</summary>
        float KingWalkScale => kwOn && planPhase == PlanPhase.Active ? kwScale : 1f;

        /// <summary>
        /// The carpet at the key (any PC the same): from <paramref name="feet"/> straight back against <paramref name="way"/>,
        /// a point every 2 m on the floor it meets, up to <paramref name="length"/> m; a wall or a drop of over 3 m ends it.
        /// </summary>
        public static void KwLayCarpet(Vector3 feet, Vector3 way, float length, List<Vector3> into)
        {
            into.Clear();
            into.Add(feet);
            Vector3 back = -FlatDir(way), last = feet;
            for (float d = 2f; d <= length; d += 2f)
            {
                Vector3 p = feet + back * d;
                var floor = DriveFloor(new Vector3(p.x, last.y, p.z), 3f, 3f);
                if (!floor.HasValue) break;
                if (GdWall(last + Vector3.up * 0.8f, FlatDir(floor.Value - last), Flat(floor.Value - last).magnitude, out _)) break;
                into.Add(floor.Value);
                last = floor.Value;
            }
        }

        /// <summary>The king's new floor point at the carpet's front (once he is 0.5 m on), the tail kept to the length.</summary>
        public static void KwExtendCarpet(List<Vector3> carpet, Vector3 kingFeet, float length)
        {
            if (carpet.Count == 0 || Flat(kingFeet - carpet[0]).magnitude >= 0.5f) carpet.Insert(0, kingFeet);
            float run = 0f;
            for (int i = 1; i < carpet.Count; i++)
            {
                run += Vector3.Distance(carpet[i - 1], carpet[i]);
                if (run <= length) continue;
                carpet.RemoveRange(i + 1 < carpet.Count ? i + 1 : carpet.Count, Mathf.Max(0, carpet.Count - (i + 1)));
                break;
            }
        }

        /// <summary>The point <paramref name="along"/> m back along the carpet from the king, and whether it is that long.</summary>
        public static Vector3 KwCarpetPoint(List<Vector3> carpet, float along)
        {
            if (carpet.Count == 0) return Vector3.zero;
            float run = 0f;
            for (int i = 1; i < carpet.Count; i++)
            {
                float len = Vector3.Distance(carpet[i - 1], carpet[i]);
                if (along <= run + len) return Vector3.Lerp(carpet[i - 1], carpet[i], len > 1e-4f ? (along - run) / len : 0f);
                run += len;
            }
            return carpet[carpet.Count - 1];
        }

        /// <summary>How far back along the carpet <paramref name="p"/> stands, if it stands on it (within its half width).</summary>
        public static bool KwOnCarpet(List<Vector3> carpet, Vector3 p, float halfWidth, out float along)
        {
            along = 0f;
            float run = 0f, best = float.MaxValue;
            bool on = false;
            for (int i = 1; i < carpet.Count; i++)
            {
                Vector3 a = carpet[i - 1], b = carpet[i], ab = Flat(b - a);
                float len = ab.magnitude;
                if (len < 1e-4f) continue;
                float t = Mathf.Clamp(Vector3.Dot(Flat(p - a), ab / len), 0f, len);
                Vector3 near = Vector3.Lerp(a, b, t / len);
                float off = Flat(p - near).magnitude;
                if (off <= halfWidth && Mathf.Abs(p.y - near.y) <= 1.6f && off < best)
                {
                    best = off;
                    along = run + t;
                    on = true;
                }
                run += len;
            }
            return on;
        }

        void UpdateKingWalk(PawnRushSkillParams s, bool press, float dt)
        {
            KwHurlStep(dt);
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill(true)) break;
                    BeginDrive(s, PawnRushSkillIds.KingWalk, s.kwSeconds, s.kwWaves, "킹 워크 — 이동 키로 행진, 좌클릭 = 왕관 충격파");
                    kwOn = true;
                    kwGrown = kwWinding = false;
                    kwScale = s.kwSpeed;
                    kwShoveAt = 0f;
                    kwWaveGap = 0f;
                    kwBrought = 0;
                    kwTrain.Clear();
                    kwPulling.Clear();
                    kwLeft.Clear();
                    KwLayCarpet(FeetPoint, planDir, s.kwCarpet, kwCarpet);
                    KwNote();
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    getUpGuardLeft = Mathf.Max(getUpGuardLeft, 0.25f);   // nothing floors him
                    planDir = FlatDir(facing);
                    KwExtendCarpet(kwCarpet, FeetPoint, s.kwCarpet);
                    KwShoveAhead(s, dt);
                    KwTrainStep(s, dt);
                    KwWaveStep(s, dt);
                    if (DriveLeft <= 0f && !kwWinding)
                    {
                        KwRelease();
                        FinishDrive(s, kwBrought);
                        break;
                    }
                    KwNote();
                    break;
                case PlanPhase.Recovery:
                    UpdateDriveRecovery(s, dt);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        void KwNote()
        {
            planNote = (byte)(Mathf.Clamp(driveUses, 0, 15) | (Mathf.Clamp(kwTrain.Count, 0, KwTrainMask) << KwTrainShift) | (kwGrown ? KwGrown : 0));
        }

        /// <summary>An enemy in his way is shoved aside (every 0.2 s).</summary>
        void KwShoveAhead(PawnRushSkillParams s, float dt)
        {
            if ((kwShoveAt -= dt) > 0f) return;
            kwShoveAt = 0.2f;
            Vector3 me = bodies[0].position, fwd = planDir, right = new Vector3(fwd.z, 0f, -fwd.x);
            float keep = s.kwKeep * (kwGrown ? s.kwGrowBig : s.kwGrow);
            foreach (var p in All)
            {
                if (!UltFoe(p)) continue;
                Vector3 d = Flat(p.bodies[0].position - me);
                if (d.magnitude > keep || Vector3.Dot(d, fwd) < -0.5f) continue;
                float side = Vector3.Dot(d, right) >= 0f ? 1f : -1f;
                p.Kick(FlatDir(right * side + fwd * 0.3f), Mathf.Max(0.5f, keep + 0.6f - d.magnitude), 0.15f, false);
                if (s.kwShoveJolt > 0f) KwJolt(p, FlatDir(right * side + fwd * 0.3f), s.kwShoveJolt);
                Fx(SkillFxKind.PawnHit, p, p.bodies[0].position, right * side, 0);
            }
        }

        /// <summary>The carpet's riders pulled to the king, his train carried behind him.</summary>
        void KwTrainStep(PawnRushSkillParams s, float dt)
        {
            // Who steps on the carpet now.
            foreach (var p in All)
            {
                // (Not one carried by something else already, or in a skill of its own.)
                if (p == null || p == this || !IsAllyOf(p) || p.State != PawnState.Active || p.Floating || p.OuterFlying || p.SkillRunning) continue;
                if (kwTrain.Contains(p) || kwPulling.ContainsKey(p)) continue;
                if (s.kwFreeRide && (kwLeft.TryGetValue(p, out float back) && planTime < back || KwOwnWay(s, p))) continue;
                if (!KwOnCarpet(kwCarpet, p.FeetPoint, s.kwHalfWidth, out float along) || along < s.kwGap * 0.5f) continue;
                kwPulling[p] = along;
                Fx(SkillFxKind.DriveState, p, p.FeetPoint, planDir, 1, along);
                Log($"킹 워크: {p.DisplayName} 카펫에 — 행렬로");
            }
            // Pulled along it.
            kwScratch.Clear();
            kwScratch.AddRange(kwPulling.Keys);
            foreach (var p in kwScratch)
            {
                if (p == null || p.State != PawnState.Active)
                {
                    kwPulling.Remove(p);
                    continue;
                }
                if (s.kwFreeRide && KwStepsOff(s, p, KwCarpetPoint(kwCarpet, kwPulling[p])))
                {
                    kwPulling.Remove(p);
                    continue;
                }
                float slot = s.kwGap * (kwTrain.Count + 1), along = Mathf.MoveTowards(kwPulling[p], slot, s.kwPullSpeed * dt);
                kwPulling[p] = along;
                KwCarry(p, along, dt);
                // (Sword Fight: one who stepped on ahead of its place goes back to it first - taken in at once, it was over kwFallOff from
                // the third place and fell out of the train on the very step it joined; 2027-01-01.)
                if (along > slot + 0.01f || s.kwFreeRide && along < slot - 0.01f) continue;
                kwPulling.Remove(p);
                kwTrain.Add(p);
                kwBrought = Mathf.Max(kwBrought, kwTrain.Count);
                Fx(SkillFxKind.DriveState, p, p.FeetPoint, planDir, 2, kwTrain.Count);
                if (!kwGrown && kwTrain.Count >= s.kwMajority)
                {
                    kwGrown = true;
                    kwScale = s.kwSpeedBig;
                    Fx(SkillFxKind.DriveState, null, FeetPoint, planDir, 3, kwTrain.Count + 1);
                    Log($"킹 워크: 과반! 킹과 행렬 {kwTrain.Count + 1}명 — 더 커지고 {s.kwSpeedBig:0.#}배");
                }
            }
            // The train: each at its place behind him; knocked over or pushed off it, out of the train.
            for (int i = kwTrain.Count - 1; i >= 0; i--)
            {
                var p = kwTrain[i];
                Vector3 place = KwCarpetPoint(kwCarpet, s.kwGap * (i + 1));
                bool off = p == null || p.State != PawnState.Active || Flat(p.FeetPoint - place).magnitude > s.kwFallOff;
                if (off)
                {
                    if (p != null)
                    {
                        // (Sword Fight: let go at the king's pace, not at the speed it was hauled along at; one floored by a blow
                        // left the ride already, KwFallOff - what carries it now is not this king's to end.)
                        if (!s.kwFreeRide) p.EndFlight();
                        else if (p.KwRiding) p.KwFallOff();
                        Fx(SkillFxKind.DriveState, p, p.FeetPoint, planDir, 4, 0f);
                        Log($"킹 워크: {p.DisplayName} 행렬에서 떨어짐");
                    }
                    kwTrain.RemoveAt(i);
                    if (s.kwFreeRide && p != null) kwLeft[p] = planTime + KwAway;
                    continue;
                }
                if (s.kwFreeRide && KwStepsOff(s, p, place))
                {
                    Fx(SkillFxKind.DriveState, p, p.FeetPoint, planDir, 4, 0f);
                    kwTrain.RemoveAt(i);
                    continue;
                }
                KwCarry(p, s.kwGap * (i + 1), dt);
            }
        }

        // R1028 ⑰ (2027-01-01, kwFreeRide - Sword Fight's alone; the user: the procession on): a rider rides as long as it likes.

        /// <summary>Those who left the train, and until when (planTime) the carpet leaves them be.</summary>
        readonly Dictionary<RagdollPawn, float> kwLeft = new Dictionary<RagdollPawn, float>();
        const float KwAway = 1.5f;

        /// <summary>Busy with something of its own: a skill of Sword Fight's, a dash.</summary>
        static bool KwOwnWay(PawnRushSkillParams s, RagdollPawn p) => p.OuterDashing || SwordFightSkills.BusyPawn(p);

        /// <summary>A rider let go this step: its jump key (it hops off with the king's speed), a skill of its own, or its place
        /// about to leave the board (it is set down where it is).</summary>
        bool KwStepsOff(PawnRushSkillParams s, RagdollPawn p, Vector3 place)
        {
            bool hop = p.sinceJumpPress < 0.05f, own = KwOwnWay(s, p);
            bool over = QdZoned(s) && (UltRoom(s, place) < 0.35f || place.y < s.qdZoneY - 0.5f);
            if (!hop && !own && !over) return false;
            p.EndFlight(over && !hop ? Vector3.zero : Flat(bodies[0].linearVelocity) + Vector3.up * (hop ? 5.5f : 0f));
            kwLeft[p] = planTime + KwAway;
            Log($"킹 워크: {p.DisplayName} 행렬에서 내림 ({(hop ? "점프" : own ? "스킬" : "판 끝")})");
            return true;
        }

        // 2027-01-01 (Sword Fight): a rider is hauled along at up to 12 m/s and more (kwPullSpeed, and its place to catch up with).
        // Floored on the way by a bump against another body it kept that speed and slid off the board - a teammate of the
        // king's lost to his own procession. So a rider is placed, not thrown, as the knight in its leap (OnPartCollision: no
        // bump floors it), and a blow that does floor it first puts it at the king's walking pace, then throws it.
        int kwRideStep = -10;     // the step a king's procession last carried this piece
        Vector3 kwRidePace;
        bool KwRiding => flight && StepCount - kwRideStep <= 1;

        /// <summary>Out of the ride, at the king's pace (Knockdown, before the blow's own push).</summary>
        void KwFallOff()
        {
            if (!KwRiding) return;
            kwRideStep = -10;
            EndFlight(kwRidePace);
        }

        void KwCarry(RagdollPawn p, float along, float dt)
        {
            if (PawnRushSkills != null && PawnRushSkills.kwFreeRide)
            {
                p.kwRideStep = StepCount;
                p.kwRidePace = Flat(bodies[0].linearVelocity);
            }
            Vector3 at = p.bodies[0].position, to = KwCarpetPoint(kwCarpet, along) + Vector3.up * p.standHeight;
            p.Fly(to, (to - at) / Mathf.Max(1e-4f, dt) * 0.5f + Flat(bodies[0].linearVelocity), 0f, default, 16f);
            // (kwFreeRide, Sword Fight: no guard - a blow that floors a rider breaks it out of the train.)
            if (PawnRushSkills == null || !PawnRushSkills.kwFreeRide) p.getUpGuardLeft = Mathf.Max(p.getUpGuardLeft, 0.25f);
            p.grabImmune = Mathf.Max(p.grabImmune, 0.25f);
        }

        void KwWaveStep(PawnRushSkillParams s, float dt)
        {
            kwWaveGap -= dt;
            if (kwWinding)
            {
                kwWaveT += dt;
                if (kwWaveT >= s.kwWarn) KwWave(s);
                return;
            }
            if (kwWaveGap > 0f || driveUses <= 0 || !TakeClick()) return;
            kwWinding = true;
            kwWaveT = 0f;
            kwWaveDir = AimFlat();
            Fx(SkillFxKind.DriveWarn, null, FeetPoint, kwWaveDir, 1, s.kwWaveReach);
        }

        void KwWave(PawnRushSkillParams s)
        {
            kwWinding = false;
            kwWaveGap = s.kwWaveGap;
            driveUses--;
            Vector3 me = FeetPoint;
            int n = 0;
            foreach (var e in UltTargets(s))
            {
                if (!DriveFoe(e)) continue;
                Vector3 d = Flat(e.FeetPoint - me);
                if (d.magnitude > s.kwWaveReach || d.magnitude < 0.3f || Vector3.Angle(kwWaveDir, d) > s.kwWaveHalf || Mathf.Abs(e.FeetPoint.y - me.y) > 4f) continue;
                driveHit.Add(e);
                n++;
                Vector3 away = d.normalized;
                // JY-sword-rework (ultOffEdge, Sword Fight only): off the board too - Pawn Rush keeps its piece where it stood.
                var to = DriveFloor(e.FeetPoint + away * s.kwThrow, 4f, 12f) ?? (s.ultOffEdge ? e.FeetPoint + away * s.kwThrow : e.FeetPoint);
                to = UltThrowTo(s, e, to, s.kwLimpTop > 0f ? 1.07f : 0f);   // (Sword Fight's limit, RagdollPawn.UltLimit.cs; KwFlightAt's pace at its end)
                Fx(SkillFxKind.UltStrike, e, e.bodies[0].position, away, driveHit.Count, 0f);
                if (s.kwLimpTop > 0f) KwHurl(e, to, 0.7f, s.kwKnock, s.kwLimpTop, away);   // R1028 ② 다듬기 7 (Sword Fight)
                else e.UltThrow(to, 0.7f, 4f, s.kwKnock, this);
                e.LastSkillHit = $"킹 워크: 왕관 충격파에 {s.kwThrow:0} m";
            }
            Fx(SkillFxKind.DriveLine, null, me, kwWaveDir, driveUses, s.kwWaveReach, me + kwWaveDir * s.kwWaveReach);
            FeelHit(null, me, kwWaveDir, FeelUltimate, Mathf.Max(1, n), false);
            Log($"킹 워크: 왕관 충격파 — 적 {n}명 (남은 {driveUses}번)");
        }

        // ---------------------------------------------------------------- R1028 ② 다듬기 7: thrown and shoved as bodies are

        // 사용자 12-08: "충격파나 가까이 갔을 때 입히는 피해를 입힐 때 상대 날아가는 게 ai 스러워". The carried throw (UltThrow)
        // flew its piece upright, balanced, on a 4 m arc at six times gravity, and went limp only on landing; the shove slid it
        // upright. In Sword Fight (kwLimpTop, kwShoveJolt) the piece goes limp at the blow and is flown there loose - its hips
        // steered softly along a low arc to the same spot in the same 0.7 s (where it can fall off the board as before), the
        // rest of it flailing, the whole body set tumbling head over heels away from the blow - then lands with what speed it
        // has and lies kwKnock s as before (the count starts on the floor, as the carried throw's did on landing). A shoved
        // piece is still pushed as far, its upper body thrown the push's way and pulled back by its own drives.

        sealed class KwFlight
        {
            public RagdollPawn p;
            public Vector3 from, to;
            public float t, time, top;
        }

        readonly List<KwFlight> kwHurled = new List<KwFlight>();

        /// <summary>The wave's throw in Sword Fight: <paramref name="e"/> knocked down for <paramref name="knock"/> s now and
        /// flown limp to <paramref name="floor"/> over <paramref name="seconds"/>, its hips' arc <paramref name="top"/> m over
        /// the higher end. Where it cannot go down (a guard, the water, the king's call) the carried throw as before.</summary>
        void KwHurl(RagdollPawn e, Vector3 floor, float seconds, float knock, float top, Vector3 away)
        {
            if (e == null || e.NetworkPuppet || e.Floating) return;
            if (UltSpared(e)) return;   // R1049 (ultSparesUlts, Sword Fight only): not one driving its own ultimate
            // R1049 (ultHitsDowned, Sword Fight only): one already knocked down is thrown too (UltDownOk) - from where it lies,
            // to the same spot in the same time, its lying starting again at knock s.
            if (e.State != PawnState.Active && !UltDownOk(e)) return;
            bool lying = e.State == PawnState.Ragdoll && !e.Diving;
            if (e.SkillRunning) e.ClearSkills();
            e.Knockdown(PawnRushSkillBook.Name(activeSkill), knock);
            if (e.State != PawnState.Ragdoll)
            {
                e.UltThrow(floor, seconds, 4f, knock, this);
                return;
            }
            if (lying) e.UltLieAgain(knock);   // (R1049: Knockdown did so already unless knock is 0)
            if (e.IsEnemyOf(this)) e.GaugeKnocked(this);
            Vector3 from = e.bodies[0].position;
            var h = new KwFlight { p = e, from = from, to = floor + Vector3.up * 0.35f, time = Mathf.Max(0.3f, seconds) };
            h.top = Mathf.Max(from.y, h.to.y) + Mathf.Max(0.2f, top);
            // Head over heels away from the blow: the whole body set turning about its flat cross axis, most of a turn
            // in the air (Unity caps a body's spin at its maxAngularVelocity).
            Vector3 spin = Vector3.Cross(Vector3.up, FlatDir(away)) * (Mathf.PI * 2f * 0.85f / h.time);
            foreach (var rb in e.bodies)
            {
                if (rb == null || rb.isKinematic) continue;
                rb.angularVelocity = spin;
                rb.linearVelocity += Vector3.Cross(spin, rb.position - from);
            }
            kwHurled.Add(h);
            KwFly(h, Time.fixedDeltaTime);
        }

        /// <summary>Every step of the walk (and after it, while its plan still runs): the thrown flown on; at the end, or
        /// once it is not lying limp any more, let go with the speed it has.</summary>
        void KwHurlStep(float dt)
        {
            for (int i = kwHurled.Count - 1; i >= 0; i--)
            {
                var h = kwHurled[i];
                var e = h.p;
                h.t += dt;
                if (e == null || e.State != PawnState.Ragdoll || e.Floating || h.t >= h.time)
                {
                    if (e != null) e.EndFlight();
                    kwHurled.RemoveAt(i);
                    continue;
                }
                KwFly(h, dt);
            }
        }

        void KwFly(KwFlight h, float dt)
        {
            Vector3 now = KwFlightAt(h, h.t), next = KwFlightAt(h, h.t + dt);
            // A soft pull (10/s, the carry's 18): the hips follow the arc, everything else hangs and swings from them.
            h.p.Fly(next, (next - now) / Mathf.Max(1e-4f, dt), 0f, default, 10f);
        }

        /// <summary>Where the thrown hips are <paramref name="t"/> s into the flight: out fastest at first (a blow, the air
        /// slowing it), up and down as a thrown thing falls.</summary>
        static Vector3 KwFlightAt(KwFlight h, float t)
        {
            float u = Mathf.Clamp01(t / h.time), along = u + 0.25f * u * (1f - u);
            Vector3 p = Vector3.Lerp(h.from, h.to, along);
            float arc = h.top - (h.from.y + h.to.y) * 0.5f;
            p.y = Mathf.Lerp(h.from.y, h.to.y, u) + arc * 4f * u * (1f - u);
            return p;
        }

        /// <summary>The shove's jolt: the upper body thrown along <paramref name="dir"/> (and a little up), the chest and head
        /// tipped away; the pose's drives bring it back. Standing pieces only.</summary>
        static void KwJolt(RagdollPawn p, Vector3 dir, float k)
        {
            if (p == null || p.NetworkPuppet || p.State != PawnState.Active || k <= 0f) return;
            Vector3 tip = Vector3.Cross(Vector3.up, dir) * (k * 1.6f);
            foreach (var id in KwJolted)
            {
                var rb = p.bodies[(int)id];
                if (rb == null || rb.isKinematic) continue;
                float w = id == BodyId.Chest ? 0.8f : id == BodyId.Head ? 1.1f : 1.4f;
                rb.linearVelocity += (dir + Vector3.up * 0.25f) * (k * w);
                if (id == BodyId.Chest || id == BodyId.Head) rb.angularVelocity += tip;
            }
        }

        static readonly BodyId[] KwJolted = { BodyId.Chest, BodyId.Head, BodyId.ArmL, BodyId.HandL, BodyId.ArmR, BodyId.HandR };

        /// <summary>The train set down at the end (on its feet, moving on with the king's speed).</summary>
        void KwRelease()
        {
            foreach (var p in kwTrain) if (p != null) p.EndFlight(Flat(bodies[0].linearVelocity));
            bool free = PawnRushSkills != null && PawnRushSkills.kwFreeRide;
            foreach (var p in kwPulling.Keys)
                if (p != null)
                {
                    if (free) p.KwFallOff();   // (Sword Fight: still being hauled to its place as he ends - at his pace too)
                    else p.EndFlight();
                }
            kwTrain.Clear();
            kwPulling.Clear();
            kwOn = false;
        }

        void ClearKingWalk()
        {
            if (!kwOn) return;
            KwRelease();
        }
    }
}
