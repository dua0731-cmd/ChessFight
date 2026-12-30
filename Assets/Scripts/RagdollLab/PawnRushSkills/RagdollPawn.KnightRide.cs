using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The numbers of the knight's F and E planned anew on 2026-12-31 (RagdollPawn.KnightRide.cs), by hand: starting numbers of
    /// Claude's, none confirmed by the user.
    /// </summary>
    public static class KnightRideFeel
    {
        // ---------------- F, 콩콩 밟기
        /// <summary>The three hops: how high its feet go (m), and from how far off a head draws it (m).</summary>
        public static readonly float[] HopHigh = { 1.6f, 1.9f, 3f }, HopReach = { 3.2f, 3.5f, 4.8f };
        /// <summary>How hard it falls back (m/s2), its speed over the floor by the keys and when drawn to a head (m/s), how fast that
        /// speed turns (m/s2).</summary>
        public static float HopFall = 27f, HopRun = 4.4f, HopPull = 6.8f, HopSteer = 30f;
        /// <summary>A head is drawn to within so many degrees of where the keys (or, none held, the camera) point, and no longer
        /// followed in the last moment before the hooves are down (s): whoever steps aside then is missed.</summary>
        public static float HopCone = 65f, HopCommit = 0.13f;
        /// <summary>How near a head has to be to be trodden on (m); the last hop's stomp flattens all so near (m).</summary>
        public static float StompRadius = 0.85f, LastRadius = 1.6f;
        /// <summary>It stays on a head, and on the floor, so long between two hops (s).</summary>
        public static float HitPause = 0.08f, LandPause = 0.035f, HopCooldown = 8f;

        // ---------------- E, 태우고 달리기
        /// <summary>Up on its hind legs first (s); then so long on all fours (s), so fast (m/s; each rider takes off a part), its
        /// jumps higher (times).</summary>
        public static float Rear = 0.45f, Seconds = 8f, Speed = 6.8f, RiderSlow = 0.06f, Jump = 1.2f;
        /// <summary>Whom it runs into: so far before it, aside, over or under it (m), at such a speed at least (m/s). A team mate
        /// gets on by holding the grab key, from so near (m).</summary>
        public static int Seats = 3;
        public static float TakeAhead = 1.15f, TakeAside = 0.8f, TakeLevel = 1.15f, TakeSpeed = 2.2f, TakeAlly = 1.7f;
        /// <summary>Tossed up onto its back: how long that takes (s) and how high over the way there (m).</summary>
        public static float UpSeconds = 0.42f, UpHigh = 0.75f;
        /// <summary>The seats: ahead of its hips and over them (m), the third one on the other two.</summary>
        public static readonly Vector2[] SeatAt = { new Vector2(0.32f, 0.5f), new Vector2(-0.14f, 0.48f), new Vector2(0.08f, 0.94f) };
        /// <summary>A rider's own move keys pull the horse his way (parts of a full key); so many presses of the jump key and he is
        /// off.</summary>
        public static float Tug = 0.2f;
        public static int OffPresses = 5;
        /// <summary>The dead stop: everybody on it flies on ahead at the speed it had, at least so fast, and so much up (m/s).</summary>
        public static float ThrowLeast = 5.5f, ThrowUp = 4.4f, StopSeconds = 0.45f;
        /// <summary>Run to the very end of its time it drops, worn out, for so long (s).</summary>
        public static float SpentSeconds = 3f, RideCooldown = 25f;
        /// <summary>Its player's camera meanwhile: farther back (times) and wider (degrees).</summary>
        public static float CameraBack = 1.2f, CameraWide = 11f;
    }

    /// <summary>
    /// The knight's F and E planned anew (the user, 2026-12-31 06:15 KST: the first pair of R1253 was "뭔가 애매한데 ... 너무 불편하고,
    /// 이 스케일도 써봤는데 뭔지 모르겠어. 이것도 그냥 너가 알아서 다시 짜봐"; a light prototype through to its end before any effect). The first
    /// pair (RagdollPawn.KnightRush.cs) stays in the skill tree.
    ///
    ///   콩콩 밟기         one press: it bounces three times by itself, higher each time; the move keys steer it all the while, and a
    ///   (KnightHops, F)  head near the way draws it. Whoever it lands on goes flat (납작이) and is its next springboard; the third
    ///                    comes down hard and flattens all round it.
    ///   태우고 달리기      down on all fours and off at a gallop, twice as fast as anyone. Whoever it runs into is tossed up onto its
    ///   (KnightRide, E)  back, three at most, and goes where it goes (a team mate gets on with the grab key). The key again, or the
    ///                    left button: a dead stop, and all of them fly on ahead. Run to the end of its time it stops by itself and
    ///                    drops, worn out. Riders pull the horse their way with their own move keys, and jump off after five
    ///                    presses. Knocked over it loses them all.
    ///
    /// Host side; every PC draws both from SkillFxKind.KnightRush's moments (PawnRushSkillFx.KnightRide.cs). Not seen in Unity yet.
    /// </summary>
    public partial class RagdollPawn
    {
        // The moments (SkillFxKind.KnightRush's count, after the first pair's).
        public const int KhOff = 40, KhLand = 41, KhBoom = 42, KgRear = 50, KgGo = 51, KgOn = 52, KgOff = 53, KgStop = 54, KgEnd = 55, KgPress = 56;

        // ---------------------------------------------------------------- F: three hops

        Vector3 khVel, khDrift;
        float khVy, khPause, khLastY, khFloorAt;
        int khHop, khStuck;
        RagdollPawn khAt;
        readonly HashSet<RagdollPawn> khHit = new HashSet<RagdollPawn>();

        /// <summary>In its hops (any PC).</summary>
        public bool KhHopping => PlanSkill == PawnRushSkillIds.KnightHops && planPhase == PlanPhase.Active;

        void UpdateKnightHops(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) break;
                    SkillUses++;
                    planTarget = null;
                    planTime = 0f;
                    planDir = MoveOrAim();
                    planPoint = FeetPoint;
                    planPhase = PlanPhase.Active;
                    khHit.Clear();
                    khDrift = Grounded ? carryVel : Vector3.zero;
                    khVel = Vector3.ClampMagnitude(Flat(bodies[0].linearVelocity) - khDrift, KnightRideFeel.HopRun);
                    KrPass(true);
                    KhSpring(0);
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    KhStep(s, dt);
                    break;
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime < 0.1f) break;
                    EndPlanSkill();
                    StartCooldown(SetFourCooldown(PawnRushSkillIds.KnightHops, s));
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        static float KhTop(RagdollPawn o)
        {
            var head = o.bodies[(int)BodyId.Head];
            var cap = head.GetComponent<Collider>();
            return cap != null ? cap.bounds.max.y : head.position.y + 0.12f;
        }

        /// <summary>Off the floor or off a head: hop number <paramref name="n"/>, higher if the one it goes for stands higher.</summary>
        void KhSpring(int n)
        {
            khHop = n;
            planNote = (byte)n;
            khPause = 0f;
            khStuck = 0;
            Vector3 hips = bodies[0].position;
            khLastY = hips.y;
            khAt = KhNext(hips, n, 0f, true, out float high);
            float peak = hips.y + high;
            for (int i = 0; i < 5; i++)
            {
                Vector3 off = i == 0 ? Vector3.zero : Quaternion.AngleAxis(i * 90f, Vector3.up) * Vector3.forward * 0.3f;
                if (SolidRay(hips + off + Vector3.up * 0.2f, Vector3.up, high + 1.2f, out var roof)) peak = Mathf.Min(peak, roof.point.y - 1.25f);
            }
            peak = Mathf.Max(peak, hips.y + 0.2f);
            khVy = Mathf.Sqrt(2f * KnightRideFeel.HopFall * (peak - hips.y));
            khFloorAt = SolidRay(hips, Vector3.down, 8f, out var under) ? under.point.y : FeetPoint.y;
            float air = (khVy + Mathf.Sqrt(khVy * khVy + 2f * KnightRideFeel.HopFall * Mathf.Max(0f, hips.y - standHeight - khFloorAt))) / KnightRideFeel.HopFall;
            Fx(SkillFxKind.KnightRush, khAt, FeetPoint, planDir, KhOff, air, new Vector3(n, peak, khVy / KnightRideFeel.HopFall));
        }

        /// <summary>The head it goes for: before it as the keys (or the camera) point, near enough for this hop, not trodden on yet.</summary>
        RagdollPawn KhNext(Vector3 hips, int n, float vy, bool springing, out float high)
        {
            high = KnightRideFeel.HopHigh[n];
            RagdollPawn best = null;
            Vector3 wish = MoveOrAim();
            float feet = hips.y - standHeight, bestScore = float.MaxValue;
            foreach (var o in All)
            {
                if (!UltFoe(o) || khHit.Contains(o) || o.CurrentCc == Cc4.Flat) continue;
                Vector3 to = Flat(o.bodies[0].position - hips);
                float far = to.magnitude, top = KhTop(o), up = KnightRideFeel.HopHigh[n];
                if (far > 0.7f && Vector3.Angle(to, wish) > KnightRideFeel.HopCone) continue;
                float v = vy;
                if (springing)
                {
                    up = Mathf.Max(up, top - feet + 0.45f);
                    if (up > KnightRideFeel.HopHigh[2] + 0.3f) continue;
                    v = Mathf.Sqrt(2f * KnightRideFeel.HopFall * up);
                }
                float t = KhFallTime(feet, v, top);
                if (t < 0f || top < feet - 7f || far > Mathf.Min(KnightRideFeel.HopReach[n] + 0.25f * Mathf.Max(0f, feet - top), KnightRideFeel.HopPull * t * 0.95f)) continue;
                if (!InSight4(o)) continue;
                float score = far + Vector3.Angle(to, wish) / 45f - (o == khAt ? 0.5f : 0f);
                if (score >= bestScore) continue;
                bestScore = score;
                best = o;
                high = up;
            }
            return best;
        }

        /// <summary>Seconds until feet at <paramref name="feet"/>, going up at <paramref name="v"/>, come down to <paramref name="top"/>; -1: they never get there.</summary>
        static float KhFallTime(float feet, float v, float top)
        {
            float g = KnightRideFeel.HopFall, in4 = v * v + 2f * g * (feet - top);
            return in4 < 0f ? -1f : (v + Mathf.Sqrt(in4)) / g;
        }

        void KhStep(PawnRushSkillParams s, float dt)
        {
            Vector3 hips = bodies[0].position;
            float gain = 1f / Mathf.Max(0.001f, dt);
            if (khPause > 0f)
            {
                khPause -= dt;
                Fly(hips, Vector3.zero, 0f, default, gain);
                if (khPause <= 0f) KhSpring(khHop + 1);
                return;
            }
            khVy = Mathf.Max(-17f, khVy - KnightRideFeel.HopFall * dt);
            // (Something over it holds it down: from here it falls.)
            khStuck = khVy > 1.5f && hips.y - khLastY < khVy * dt * 0.2f && planTime > 0.05f ? khStuck + 1 : 0;
            if (khStuck >= 4) khVy = 0f;
            khLastY = hips.y;
            float feet = hips.y - standHeight;
            if (khVy < 0f)
            {
                var e = KhUnder(hips, feet);
                if (e != null)
                {
                    KhStomp(s, e);
                    return;
                }
                if (KhFloor(hips, standHeight - khVy * dt + 0.03f, out float y))
                {
                    KhTouch(s, y);
                    return;
                }
            }
            if (planTime > 9f || Floating || Climbing || rope != null)
            {
                KhOver(s, Vector3.zero);
                return;
            }
            float t = khAt != null ? KhFallTime(feet, khVy, KhTop(khAt)) : -1f;
            if (t < 0f || t > KnightRideFeel.HopCommit)
            {
                khAt = KhNext(hips, khHop, khVy, false, out _);
                t = khAt != null ? KhFallTime(feet, khVy, KhTop(khAt)) : -1f;
                Vector3 want;
                if (khAt != null && t > 0f)
                {
                    Vector3 there = khAt.bodies[0].position + Flat(khAt.bodies[0].linearVelocity) * (Mathf.Min(t, 0.4f) * 0.75f);
                    want = Vector3.ClampMagnitude(Flat(there - hips) / Mathf.Max(0.06f, t), KnightRideFeel.HopPull);
                }
                else
                {
                    Vector3 keys = Flat(skillMoveRaw);
                    want = keys.sqrMagnitude > 0.04f ? Vector3.ClampMagnitude(keys, 1f) * KnightRideFeel.HopRun : Vector3.zero;
                }
                khVel = Vector3.MoveTowards(khVel, want, KnightRideFeel.HopSteer * dt);
            }
            float run = khVel.magnitude;
            if (run > 0.2f && KrWallAhead(khVel / run, 0.36f + run * dt)) khVel = Vector3.zero;
            if (run > 0.6f)
            {
                planDir = khVel / run;
                Face(planDir);
            }
            Fly(hips + (khVel + khDrift + Vector3.up * khVy) * dt, Vector3.zero, Mathf.Clamp(-khVy * 1.6f, -12f, 14f), default, gain);
        }

        bool KhFloor(Vector3 hips, float down, out float y)
        {
            y = 0f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 off = i == 0 ? Vector3.zero : Quaternion.AngleAxis(i * 90f, Vector3.up) * Vector3.forward * 0.16f;
                if (!SolidRay(hips + off, Vector3.down, down, out var hit) || hit.normal.y < 0.4f) continue;
                y = hit.point.y;
                return true;
            }
            return false;
        }

        /// <summary>The enemy whose head its hooves have come down to.</summary>
        RagdollPawn KhUnder(Vector3 hips, float feet)
        {
            RagdollPawn e = null;
            float best = KnightRideFeel.StompRadius;
            foreach (var o in All)
            {
                if (!UltFoe(o) || khHit.Contains(o) || o.CurrentCc == Cc4.Flat) continue;
                float dist = Flat(o.bodies[0].position - hips).magnitude, top = KhTop(o);
                if (dist > best || feet > top + 0.08f || feet < top - 0.8f || !InSight4(o)) continue;
                best = dist;
                e = o;
            }
            return e;
        }

        bool KhFlatten(PawnRushSkillParams s, RagdollPawn e)
        {
            khHit.Add(e);
            Vector3 hitAt = new Vector3(e.bodies[(int)BodyId.Head].position.x, KhTop(e), e.bodies[(int)BodyId.Head].position.z);
            if (!e.GiveCc(Cc4.Flat, s.flatSeconds, this)) return false;
            e.HoldFlatTop();
            Fx(SkillFxKind.KnightRush, e, hitAt, planDir, KrHit);
            FeelHit(e, hitAt, planDir, FeelHard);
            SkillDetail = Loc.F("{0} 납작!", e.DisplayName);
            return true;
        }

        void KhStomp(PawnRushSkillParams s, RagdollPawn e)
        {
            KhFlatten(s, e);
            if (khHop >= 2)
            {
                KhBang(s, e.FeetPoint);
                // Off the flat one again, the way the keys say.
                KhOver(s, MoveOrAim() * 2.2f + Vector3.up * 3.4f);
                return;
            }
            khVel *= 0.4f;
            khPause = KnightRideFeel.HitPause;
            Fly(bodies[0].position, Vector3.zero, 0f, default, 60f);
        }

        void KhTouch(PawnRushSkillParams s, float floor)
        {
            Vector3 at = new Vector3(bodies[0].position.x, floor, bodies[0].position.z);
            if (khHop >= 2)
            {
                KhBang(s, at);
                KhOver(s, Vector3.zero);
                return;
            }
            Fx(SkillFxKind.KnightRush, null, at, planDir, KhLand, khHop);
            khPause = KnightRideFeel.LandPause;
            Fly(at + Vector3.up * standHeight, Vector3.zero, 0f, default, 60f);
        }

        /// <summary>The third comes down hard: whoever stands near goes flat too.</summary>
        void KhBang(PawnRushSkillParams s, Vector3 floor)
        {
            Fx(SkillFxKind.KnightRush, null, floor, planDir, KhBoom, KnightRideFeel.LastRadius);
            foreach (var o in All)
            {
                if (!UltFoe(o) || khHit.Contains(o) || o.CurrentCc == Cc4.Flat) continue;
                if (Flat(o.bodies[0].position - floor).magnitude > KnightRideFeel.LastRadius || Mathf.Abs(o.FeetPoint.y - floor.y) > 0.9f || !InSight4(o)) continue;
                KhFlatten(s, o);
            }
        }

        void KhOver(PawnRushSkillParams s, Vector3 off)
        {
            KrStop();
            if (off != Vector3.zero)
            {
                KeepSkillLandingSafe(1f);
                Launch(off);
                Face(Flat(off));
            }
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
        }

        // ---------------------------------------------------------------- E: the gallop and who is on its back

        sealed class KgRider
        {
            public RagdollPawn who;
            public int seat;
            public float t, astray;
            public Vector3 from;
            public bool ally;
        }

        readonly List<KgRider> kgRiders = new List<KgRider>();
        readonly List<(RagdollPawn who, float t)> kgLeaving = new List<(RagdollPawn, float)>();   // just off: passed through until clear
        readonly List<(RagdollPawn a, RagdollPawn b, float until)> kgApart = new List<(RagdollPawn, RagdollPawn, float)>();   // (and through one another)
        readonly Dictionary<RagdollPawn, float> kgHad = new Dictionary<RagdollPawn, float>();
        float kgLeft, kgGait, kgFast;
        bool kgTired, kgStopKey;
        // On whose back this piece is (every PC, by the moments), on which seat, and how many times it has pressed to get off.
        RagdollPawn kgOn;
        int kgPresses;
        float kgFrom, kgUntil;

        /// <summary>On all fours at a gallop (any PC).</summary>
        public bool KgGallops => PlanSkill == PawnRushSkillIds.KnightRide && planPhase == PlanPhase.Active;
        /// <summary>The knight that carries this piece on its back (any PC), or null.</summary>
        public RagdollPawn KgCarrier => kgOn != null && kgOn.KgGallops ? kgOn : null;
        public int KgSeat { get; private set; }
        public int KgPresses => kgPresses;
        /// <summary>How many it carries (any PC).</summary>
        public int KgCarries
        {
            get
            {
                int n = 0;
                if (KgGallops)
                    foreach (var o in All)
                        if (o != null && o.kgOn == this) n++;
                return n;
            }
        }
        /// <summary>The time left of the gallop (any PC): seconds and the part of the whole.</summary>
        public float KgLeft => KgGallops ? Mathf.Max(0f, kgUntil - Time.time) : 0f;
        public float KgShare => Mathf.Clamp01(KgLeft / Mathf.Max(0.1f, KnightRideFeel.Seconds));

        float KgMoveScale => KgGallops
            ? KnightRideFeel.Speed * (1f - KnightRideFeel.RiderSlow * kgRiders.Count) / Mathf.Max(0.1f, Mathf.Lerp(P.moveSpeed, SprintTop(P), sprintBlend)) : 1f;

        void UpdateKnightRide(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || krStage != KrStage.None || !CanStartSkill()) break;
                    SkillUses++;
                    planTarget = null;
                    planNote = 0;
                    planTime = 0f;
                    planDir = AimFlat();
                    planPhase = PlanPhase.Windup;
                    Face(planDir);
                    SkillDetail = Loc.T("태우고 달리기");
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KgRear, KnightRideFeel.Rear);
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    if (State == PawnState.Active) HoldStill(0.05f);
                    if (planTime < KnightRideFeel.Rear) break;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    kgLeft = KnightRideFeel.Seconds;
                    kgGait = kgFast = 0f;
                    kgTired = kgStopKey = false;
                    kgRiders.Clear();
                    kgHad.Clear();
                    stamina = P.climbStaminaMax;
                    Exhausted = false;
                    SkillDetail = Loc.T("부딪힌 적은 등에 실립니다. 한 번 더 누르면 급정거해서 날립니다");
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KgGo, kgLeft);
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    kgLeft -= dt;
                    kgStopKey |= press;
                    KgStep(s, dt);
                    break;
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (State == PawnState.Active) HoldStill(0.05f);
                    if (planTime < KnightRideFeel.StopSeconds) break;
                    int slot = cdSlot;
                    bool tired = kgTired;
                    EndPlanSkill();
                    if (!tired || State != PawnState.Active)
                    {
                        StartCooldown(SetFourCooldown(PawnRushSkillIds.KnightRide, s));
                        break;
                    }
                    // It ran itself out: the first pair's staggering and lying there, shorter.
                    krRageSlot = slot;
                    krSpentId = PawnRushSkillIds.KnightRide;
                    krSpentFor = KnightRideFeel.SpentSeconds;
                    krStage = KrStage.Wobble;
                    krStageT = 0f;
                    krKickT = -1f;
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrWobble, KnightRushFeel.WobbleSeconds);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        void KgStep(PawnRushSkillParams s, float dt)
        {
            if (State != PawnState.Active || Floating || flight || Frozen4 || HoldBreaks4)
            {
                // Off its feet or in somebody's hands: they all come off. (Its time runs on: up again it gallops on.)
                KgSpill(s);
                kgFast = 0f;
                if (kgLeft <= 0f) KgHalt(s, false);
                return;
            }
            stamina = P.climbStaminaMax;
            Vector3 f = FlatDir(facing), me = bodies[0].position, vel = Flat(bodies[0].linearVelocity);
            float speed = Vector3.Dot(vel, f);
            kgGait += dt * Mathf.Lerp(1.4f, 2.7f, Mathf.InverseLerp(0.5f, KnightRideFeel.Speed, speed));
            // A dead stop against something solid is a stop too.
            bool crashed = kgFast > 4.6f && speed < 1.4f && KrWallAhead(f, 0.75f);
            float thrown = Mathf.Max(kgFast, speed);
            kgFast = Mathf.Max(speed, kgFast - 26f * dt);
            if (kgStopKey || kgLeft <= 0f || (crashed && kgRiders.Count > 0))
            {
                KgThrowAll(s, f, thrown);
                KgHalt(s, !kgStopKey && kgLeft <= 0f);
                return;
            }
            KgOverStep(f, speed);
            // Whom it runs into.
            if (kgRiders.Count < KnightRideFeel.Seats)
                foreach (var o in All)
                {
                    if (o == null || o == this || kgRiders.Count >= KnightRideFeel.Seats) continue;
                    if (kgHad.TryGetValue(o, out float was) && Time.time - was < 1f) continue;
                    if (o.State != PawnState.Active || o.Floating || o.SkillUntargetable || o.Frozen4 || o.JyGiantNow || o.GiantNow || o.LiftedBy4 != null || o.CurrentCc == Cc4.Flat) continue;
                    bool ally = IsAllyOf(o);
                    if (!ally && !UltFoe(o)) continue;
                    Vector3 to = o.bodies[0].position - me;
                    float ahead = Vector3.Dot(Flat(to), f), aside = Mathf.Abs(Vector3.Dot(Flat(to), Vector3.Cross(Vector3.up, f)));
                    if (Mathf.Abs(to.y) > KnightRideFeel.TakeLevel) continue;
                    if (ally ? !o.givenGrab || Flat(to).magnitude > KnightRideFeel.TakeAlly
                             : speed < KnightRideFeel.TakeSpeed || ahead < -0.25f || ahead > KnightRideFeel.TakeAhead || aside > KnightRideFeel.TakeAside) continue;
                    if (!InSight4(o)) continue;
                    KgTake(o, ally, f);
                }
            for (int i = kgRiders.Count - 1; i >= 0; i--) KgCarry(s, kgRiders[i], f, vel, dt);
        }

        /// <summary>A low step on its way it takes in its stride (at this speed it would stick at every one).</summary>
        void KgOverStep(Vector3 f, float speed)
        {
            if (!Grounded || airTimer > 0f || Climbing || Vector3.Dot(Flat(input.move), f) < 0.4f) return;
            Vector3 feet = FeetPoint;
            float look = 0.42f + 0.07f * Mathf.Max(0f, speed);
            if (!SolidRay(feet + Vector3.up * 0.12f, f, look, out var edge) || edge.normal.y > 0.5f) return;
            if (SolidRay(feet + Vector3.up * 0.72f, f, look + 0.25f, out _)) return;
            if (!SolidRay(new Vector3(edge.point.x, feet.y + 0.74f, edge.point.z) + f * 0.14f, Vector3.down, 0.7f, out var top)) return;
            float high = top.point.y - feet.y;
            if (high < 0.07f || high > 0.62f) return;
            float up = Mathf.Sqrt(2f * Gravity4 * (high + 0.14f));
            foreach (var rb in bodies)
            {
                if (rb.isKinematic) continue;
                Vector3 v = rb.linearVelocity;
                v.y = Mathf.Max(v.y, up);
                rb.linearVelocity = v;
            }
            airTimer = 0.12f;
            freeFlight = Mathf.Max(freeFlight, 0.2f);
            coyote = 0f;
            Grounded = false;
        }

        void KgTake(RagdollPawn o, bool ally, Vector3 f)
        {
            int seat = 0;
            while (kgRiders.Exists(r => r.seat == seat)) seat++;
            o.LiftedFree4();
            o.LetGo(0.3f);
            KgTouch(o, false);
            foreach (var r in kgRiders) o.IgnorePiece(r.who, true);
            kgRiders.Add(new KgRider { who = o, seat = seat, from = o.bodies[0].position - bodies[0].position, ally = ally });
            o.kgPresses = 0;
            if (!ally)
            {
                o.LastSkillHit = Loc.T("태우고 달리기: 등에 실림");
                FeelHit(o, o.Chest, f, FeelHard);
            }
            Fx(SkillFxKind.KnightRush, o, o.Chest, f, KgOn, seat, new Vector3(ally ? 1f : 0f, 0f, 0f));
        }

        void KgTouch(RagdollPawn o, bool touch)
        {
            for (int i = kgLeaving.Count - 1; i >= 0; i--)
                if (kgLeaving[i].who == o) kgLeaving.RemoveAt(i);
            IgnorePiece(o, !touch);
        }

        void KgCarry(PawnRushSkillParams s, KgRider r, Vector3 f, Vector3 vel, float dt)
        {
            var o = r.who;
            if (o == null || o.State != PawnState.Active || o.Floating || o.Frozen4 || o.SkillUntargetable || (r.t > 0f && !o.flight))
            {
                KgLose(r, null);
                return;
            }
            r.t += dt;
            Vector2 seat = KnightRideFeel.SeatAt[r.seat];
            float beat = Mathf.Sin((kgGait - 0.12f * r.seat) * Mathf.PI * 2f), stride = Mathf.Clamp01(vel.magnitude / 3f);
            Vector3 at = bodies[0].position + f * seat.x + Vector3.up * (seat.y + 0.08f * beat * stride), goal = at + vel * dt;
            float u = Mathf.Clamp01(r.t / KnightRideFeel.UpSeconds);
            if (u < 1f) goal = Vector3.Lerp(bodies[0].position + r.from, at, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (KnightRideFeel.UpHigh * 4f * u * (1f - u)) + vel * dt;
            // Something on the way scrapes him off.
            r.astray = u >= 1f && (o.bodies[0].position - at).sqrMagnitude > 0.85f ? r.astray + dt : 0f;
            if (r.astray > 0.12f)
            {
                KgLose(r, vel * 0.3f + Vector3.up * 1.5f);
                return;
            }
            if (o.kgPresses >= (r.ally ? 1 : KnightRideFeel.OffPresses) && u >= 1f)
            {
                // Off to one side, on his feet.
                Vector3 side = Vector3.Cross(Vector3.up, f) * (r.seat == 1 ? -1f : 1f);
                KgLose(r, side * 2.6f + vel * 0.5f + Vector3.up * 3.2f, true);
                return;
            }
            o.Fly(goal, vel, 7f * beat * stride, default, 1f / Mathf.Max(0.001f, dt * 1.6f));
            o.Face(r.ally ? f : -f);   // (an enemy sits as he was tossed there: looking back at where he was)
        }

        /// <summary>One comes off: dropped (null), or sent <paramref name="v"/> - on his feet, or as he falls.</summary>
        void KgLose(KgRider r, Vector3? v, bool jumps = false)
        {
            kgRiders.Remove(r);
            var o = r.who;
            if (o == null) return;
            foreach (var other in kgRiders) kgApart.Add((o, other.who, Time.time + 0.7f));
            kgHad[o] = Time.time;
            kgLeaving.Add((o, 0f));
            o.EndFlight(v ?? Flat(bodies[0].linearVelocity) * 0.5f);
            if (jumps || r.ally)
            {
                if (v.HasValue && o.State == PawnState.Active) o.Launch(v.Value);
                o.KeepSkillLandingSafe(3f);
            }
            else if (v.HasValue && o.State == PawnState.Active) SkillHit(o, v.Value, true, Loc.T("태우고 달리기 (떨어짐)"));
            Fx(SkillFxKind.KnightRush, o, o.Chest, FlatDir(facing), KgOff, jumps ? 1f : 0f);
        }

        /// <summary>It is over with the gallop while they are on it: they fall where they are.</summary>
        void KgSpill(PawnRushSkillParams s)
        {
            Vector3 vel = Flat(bodies[0].linearVelocity);
            for (int i = kgRiders.Count - 1; i >= 0; i--)
            {
                Vector3 side = Quaternion.AngleAxis(kgRiders[i].seat * 120f + 40f, Vector3.up) * FlatDir(facing);
                KgLose(kgRiders[i], s != null ? vel * 0.6f + side * 1.8f + Vector3.up * 2.2f : (Vector3?)null);
            }
        }

        /// <summary>The dead stop: the horse stands, those on it do not.</summary>
        void KgThrowAll(PawnRushSkillParams s, Vector3 f, float speed)
        {
            Vector3 aim = AimFlat();
            if (Vector3.Angle(aim, f) < 50f) f = aim;   // (where its player looks, if that is about ahead)
            float fast = Mathf.Max(KnightRideFeel.ThrowLeast, speed);
            for (int i = kgRiders.Count - 1; i >= 0; i--)
            {
                var r = kgRiders[i];
                var o = r.who;
                kgRiders.RemoveAt(i);
                if (o == null) continue;
                foreach (var other in kgRiders) kgApart.Add((o, other.who, Time.time + 0.7f));
                kgHad[o] = Time.time;
                kgLeaving.Add((o, 0f));
                // (0 to the left, 2 to the right, each head over heels his own way: not off in a tidy stack)
                Vector3 side = Vector3.Cross(Vector3.up, f);
                Vector3 v = Quaternion.AngleAxis((r.seat - 1) * 11f, Vector3.up) * f * (fast * (1f - 0.1f * r.seat)) + Vector3.up * (KnightRideFeel.ThrowUp + 0.4f * r.seat);
                o.EndFlight(v);
                if (r.ally)
                {
                    o.Launch(v);
                    o.KeepSkillLandingSafe(4f);
                }
                else
                {
                    SkillHit(o, v, true, Loc.T("태우고 달리기 (급정거)"));
                    if (skillHitFloored)
                    {
                        o.Launch(o.CcThrow4(v));
                        KgSpin(o, r.seat == 0 ? side * 10f + f * 2f : r.seat == 1 ? side * -8f + f * 4f : side * 13f);
                    }
                    FeelHit(o, o.Chest, f, FeelHard);
                }
                Fx(SkillFxKind.KnightRush, o, o.Chest, f, KgOff, 2f);
            }
        }

        /// <summary>What it ran against does not move itself: a wall, a slope, a step.</summary>
        static bool KgStandsStill(Collision c) =>
            (c.rigidbody == null || c.rigidbody.linearVelocity.sqrMagnitude < 1f) && c.collider.GetComponentInParent<RagdollHazard>() == null;

        /// <summary>The whole body turning about its middle, <paramref name="w"/> (rad/s).</summary>
        static void KgSpin(RagdollPawn o, Vector3 w)
        {
            Vector3 c = Vector3.zero;
            float mass = 0f;
            foreach (var rb in o.bodies)
            {
                c += rb.worldCenterOfMass * rb.mass;
                mass += rb.mass;
            }
            c /= Mathf.Max(0.01f, mass);   // (about the middle of all of it: a turn must not slow the flight)
            foreach (var rb in o.bodies)
            {
                if (rb.isKinematic) continue;
                rb.angularVelocity = w;
                rb.linearVelocity += Vector3.Cross(w, rb.worldCenterOfMass - c);
            }
        }

        void KgHalt(PawnRushSkillParams s, bool tired)
        {
            Vector3 vel = Flat(bodies[0].linearVelocity);
            if (State == PawnState.Active) AddVelocity(vel * -0.85f);
            kgTired = tired;
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
            Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KgStop, KnightRideFeel.StopSeconds, new Vector3(vel.magnitude, tired ? 1f : 0f, 0f));
        }

        /// <summary>Every step, the host's (StepKnightRush): whoever is still on a horse that gallops no more, and those just off it.</summary>
        void StepKnightRide(PawnRushSkillParams s, float dt)
        {
            if (kgRiders.Count > 0 && !KgGallops) KgSpill(s);
            for (int i = kgApart.Count - 1; i >= 0; i--)
            {
                // (never while one is still in the other: that would throw them back)
                var (a, b, until) = kgApart[i];
                if (Time.time < until || (Time.time < until + 2f && a != null && b != null && (a.bodies[0].position - b.bodies[0].position).sqrMagnitude < 1f)) continue;
                if (a != null) a.IgnorePiece(b, false);
                kgApart.RemoveAt(i);
            }
            for (int i = kgLeaving.Count - 1; i >= 0; i--)
            {
                var (who, t) = kgLeaving[i];
                t += dt;
                kgLeaving[i] = (who, t);
                if (who != null && t < 3f && (t < 0.15f || (who.bodies[0].position - bodies[0].position).magnitude < 1.3f)) continue;
                kgLeaving.RemoveAt(i);
                if (who != null) IgnorePiece(who, false);
            }
        }

        // ---------------------------------------------------------------- keys

        /// <summary>Before the run (KnightRushKeys): what the two let the keys do, and what a rider's own do.</summary>
        void KnightRideKeys()
        {
            if (kgOn != null && !NetworkPuppet)
            {
                if (KgCarrier == null) kgOn = null;
                else
                {
                    if (input.jump)
                    {
                        kgPresses++;
                        Fx(SkillFxKind.KnightRush, this, Chest, FlatDir(facing), KgPress, kgPresses);
                    }
                    skillPressed = skillConfirm = skillCancel = false;
                    for (int k = 0; k < slotKeys.Length; k++) slotKeys[k] = false;
                    input.jump = input.sprint = input.shove = input.shoveHeld = input.grab = false;
                }
            }
            if (planPhase == PlanPhase.None) return;
            if (activeSkill == PawnRushSkillIds.KnightHops)
            {
                // (The hops steer by the raw keys themselves.)
                input.jump = input.shove = input.shoveHeld = input.grab = false;
                input.move = Vector3.zero;
            }
            else if (activeSkill == PawnRushSkillIds.KnightRide)
            {
                if (planPhase == PlanPhase.Active) kgStopKey |= input.shove;
                input.shove = input.shoveHeld = input.grab = false;
                if (planPhase != PlanPhase.Active)
                {
                    input.move = Vector3.zero;
                    input.jump = false;
                }
                else if (kgRiders.Count > 0 && Flat(input.move).sqrMagnitude > 0.04f)
                {
                    // Everybody on its back pulls it his own way.
                    Vector3 pull = input.move;
                    foreach (var r in kgRiders)
                        if (r.who != null) pull += Vector3.ClampMagnitude(Flat(r.who.givenMove), 1f) * KnightRideFeel.Tug;
                    input.move = Vector3.ClampMagnitude(pull, 1f);
                }
            }
        }

        void ClearKnightRide()
        {
            if (!NetworkPuppet)
            {
                KgSpill(null);
                foreach (var (who, _) in kgLeaving)
                    if (who != null) IgnorePiece(who, false);
                foreach (var (a, b, _) in kgApart)
                    if (a != null) a.IgnorePiece(b, false);
                kgApart.Clear();
                if (kgOn != null && kgOn.kgRiders.Exists(r => r.who == this)) kgOn.KgLose(kgOn.kgRiders.Find(r => r.who == this), null);
            }
            kgLeaving.Clear();
            khHit.Clear();
            khAt = null;
            kgOn = null;
        }

        /// <summary>A moment of the two, on every PC (KrSee).</summary>
        static void KgSee(in SkillFxEvent e)
        {
            var p = e.by;
            switch (e.count)
            {
                case KgGo:
                    p.kgFrom = Time.time;
                    p.kgUntil = Time.time + e.size;
                    break;
                case KgOn:
                    if (e.target == null) break;
                    e.target.kgOn = p;
                    e.target.KgSeat = Mathf.RoundToInt(e.size);
                    e.target.kgPresses = 0;
                    break;
                case KgOff:
                    if (e.target != null && e.target.kgOn == p) e.target.kgOn = null;
                    break;
                case KgPress:
                    p.kgPresses = Mathf.RoundToInt(e.size);
                    break;
                case KgStop:
                    foreach (var o in All)
                        if (o != null && o.kgOn == p) o.kgOn = null;
                    break;
            }
        }
    }
}
