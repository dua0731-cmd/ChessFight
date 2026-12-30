using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The numbers of the knight's two skills of R1253 (RagdollPawn.KnightRush.cs), by hand: starting numbers of Claude's, none
    /// confirmed by the user. A square is 2 m (Pawn Rush's board).
    /// </summary>
    public static class KnightRushFeel
    {
        public const float Square = 2f;

        // ---------------- F, 껑충 콱!
        /// <summary>The crouch before the jump (s); the jump, straight up: how high its hips go (m), how long that takes (s), how
        /// long it hangs up there (s) and how much it sinks meanwhile (m); then it falls as anyone does.</summary>
        public static float LeapCrouch = 0.09f, LeapHigh = 3.2f, LeapRise = 0.36f, LeapHang = 0.8f, LeapSink = 0.35f;
        /// <summary>The mark of the second press goes where the camera looks: how far from under it at most (m), from when the key
        /// stomps (s after the take-off). How far, by how far down one looks: as an eye this high would see it (m), looking so much
        /// lower (degrees) - so what one looked at on the floor before the jump stays marked in the air.</summary>
        public static float MarkReach = 5f, StompFrom = 0.14f, MarkEye = 1.66f, MarkTilt = 12f;
        /// <summary>In the air its own player's camera looks down so much more (degrees; the aim does not change by it).</summary>
        public static float ViewTilt = 20f;
        /// <summary>Heights (the user, 12-30: everyone may stand at another one): the mark goes onto what stands this high over the
        /// floor it jumped from, and onto a floor this low under it (m); lower than MarkEdge only where an enemy is.</summary>
        public static float MarkAbove = 2.6f, MarkBelow = 9f, MarkEdge = 2.5f;
        /// <summary>An enemy counts as in the stomp, its shock or the kick up to this much higher and this much lower (m).</summary>
        public static float HitHigh = 2.6f, HitLow = 2.2f;
        /// <summary>The stomp's way down: its speed (m/s) and the shortest and longest it takes (s; longer far down). The nearest
        /// enemy this near the mark goes flat (m).</summary>
        public static float StompSpeed = 14f, StompMin = 0.2f, StompMax = 0.38f, StompRadius = 1f;
        /// <summary>A stomp on a head sends a shock over the floor: how far (m), how fast (m/s), how long it stiffens whom it
        /// reaches (s; the user: "되게 짧은 시간"), how it lifts them off their feet (m/s).</summary>
        public static float ShockReach = 3.2f, ShockSpeed = 13f, ShockStiff = 0.5f, ShockHop = 1.9f;
        /// <summary>After a hit: on the flat one a moment (s), then a hop off it (up and across, m/s), the key ready again so long (s).</summary>
        public static float HitPause = 0.09f, HopUp = 3.6f, HopAcross = 1.8f, HopBack = 1.7f, HopAside = 42f, ChainSeconds = 1.8f;
        /// <summary>A stomp on nobody: its hooves slip away and it lies there so long (s). F's own cooldown (s), and what of it a
        /// jump without a stomp costs (times).</summary>
        public static float SlipSeconds = 1.3f, Cooldown = 8f, FeintCooldown = 0.5f;

        // ---------------- E, 고삐 풀린 망아지
        /// <summary>Up on its hind legs first (s); then so long (s), a hit never bringing the time left over that, nor the whole of
        /// it over <see cref="RageWhole"/> (s).</summary>
        public static float RageRear = 0.45f, RageSeconds = 15f, RageWhole = 30f;
        /// <summary>Meanwhile: the run, the jump's speed, what stamina costs (times).</summary>
        public static float RageRun = 1.25f, RageJump = 1.2f, RageStamina = 0.25f;
        /// <summary>F meanwhile (the user: "더 난사가 가능하고 맞추기도 더 쉬워진다"): off a head it goes straight up again, ready for the
        /// next; quicker and longer up there, the mark goes farther and is drawn to an enemy this near it (m), a little ahead of his
        /// run (s); a wider stomp, quicker down. Only a miss costs: the slip, and so long until F is back (s).</summary>
        public static float RageLeapHigh = 2.9f, RageRise = 0.27f, RageHang = 1.1f, RageReach = 6.5f, RagePull = 1.9f, RageLead = 0.22f,
                            RageRadius = 1.5f, RageStompSpeed = 17f, RageStompMin = 0.17f, RageMissWait = 2.2f;
        /// <summary>Seconds a success brings: an enemy pressed flat, one flat already, each one the shock stiffens (three at most),
        /// one kicked, one floored by a dive, one jumped over (once a jump).</summary>
        public static float GainStomp = 2f, GainAgain = 0.5f, GainShock = 0.5f, GainKick = 1f, GainTackle = 1f, GainOver = 0.5f;
        /// <summary>The back kick on the right click: its bob (s), its reach (m) and fan (degrees) behind, how far and how high it
        /// throws (m), the wait after it (s).</summary>
        public static float KickBobTime = 0.12f, KickReach = 2f, KickCone = 100f, KickThrow = 1.6f, KickThrowUp = 0.6f, KickWait = 1.4f;
        /// <summary>The last seconds everyone sees coming (s); the legs give (s); flat out (s); the skill's cooldown from then (s).</summary>
        public static float LastSeconds = 3f, WobbleSeconds = 0.7f, SpentSeconds = 5f, RageCooldown = 30f;
        /// <summary>Flat out it can only wriggle: a push along the move keys (m/s), each so long (s); pushes take it farther (times).</summary>
        public static float CrawlPush = 0.75f, CrawlEvery = 0.95f, SpentPush = 1.25f, SpentWeight = 9f, ReelTurn = 330f;
    }

    /// <summary>
    /// The knight's F and E made anew (R1253, thread of 2026-12-30; the user's words are in Docs/Project/REQUIREMENTS.md). Host
    /// side; every PC draws them from one kind of moment (SkillFxKind.KnightRush, PawnRushSkillFx.KnightRush.cs).
    ///
    ///   껑충 콱!            the key: straight up, high, on the spot. Up there a horseshoe lies on the floor where the camera
    ///   (KnightLeap, F)    looks, at whatever height the floor is there; the key again: it slams down onto it. On an enemy's
    ///                      head: he goes flat (납작이) and a shock runs over the floor, stiffening whoever it reaches for a
    ///                      moment; it hops off and the key is ready again for a while. On nobody: its hooves slip and it lies
    ///                      there. Not pressed again: it comes down on its feet where it was.
    ///   고삐 풀린 망아지      for a while it hardly tires, runs faster, jumps higher, and F becomes a string of stomps: off a head
    ///   (KnightRage, E)    it goes straight up again by itself, the mark is drawn to the enemies, only a miss breaks it; the
    ///                      right click kicks behind it (in place of the grab). Each hit or prank brings a little more time.
    ///                      When the time is up it staggers and drops flat out: no key but a wriggle, and an enemy who has it
    ///                      by a leg drags it wherever he likes. A fall meanwhile stops nothing: the time runs on.
    ///
    /// The leap runs on the plan skills' phases (RagdollPawn.SkillPlans.cs), so one skill at a time and its slot's cooldown are
    /// theirs. The other is a state of its own once it has begun, as the leap has to run under it. Not seen in Unity yet.
    /// </summary>
    public partial class RagdollPawn
    {
        // The moments (SkillFxKind.KnightRush's count).
        public const int KrCrouch = 0, KrLeapOff = 1, KrMarkOn = 2, KrMarkOff = 3, KrDive = 4, KrHit = 5, KrShock = 6, KrStiff = 7, KrMiss = 8,
                         KrLand = 9, KrHopOff = 10, KrBonk = 11, KrRear = 20, KrFree = 21, KrGained = 22, KrBob = 23, KrKicked = 24, KrSoon = 25,
                         KrWobble = 26, KrDrop = 27, KrWriggle = 28, KrOver = 29;

        // ---------------------------------------------------------------- F: the jump and the stomp

        const byte KrUpNote = 1, KrDiveNote = 2, KrHitNote = 4, KrFallNote = 8;

        Vector3 krFrom, krDrift;             // its hips at the take-off; the way the floor there was moving
        bool krPassing, krEarly, krFeint;
        float krT, krFloorY, krPeak, krRise = 0.36f, krHang = 0.8f, krSink = 0.35f, krRest;
        Vector3 krMark, krMarkTold, krDiveFrom, krDiveVel, krDiveAt;
        bool krMarkOk;
        float krMarkAt, krDiveT, krDiveFor, krDiveTop;
        // Off a flat enemy: in the hop (the jump may start in the air then), and how long the key stays ready.
        bool krHop;
        float krHopT, krChainLeft;
        int krChainSlot;
        // The shock on its way over the floor: whom it reaches, and when (s from now).
        readonly List<(RagdollPawn who, float wait, Vector3 way)> krShocked = new List<(RagdollPawn, float, Vector3)>();
        float krMissWait;

        /// <summary>In the air with its second press still to come (any PC; PawnRushSkillPrompts).</summary>
        public bool KrCanStomp => PlanSkill == PawnRushSkillIds.KnightLeap && planPhase == PlanPhase.Active && (planNote & KrUpNote) != 0;
        /// <summary>Up in the jump, the stomp or on the flat one's head (any PC): its player's camera looks down on it all.</summary>
        public bool KrAloft => PlanSkill == PawnRushSkillIds.KnightLeap && (planPhase == PlanPhase.Active && planNote != KrFallNote || planPhase == PlanPhase.Recovery && (planNote & KrHitNote) != 0);
        /// <summary>In the jump or the stomp (the host's): it goes past the others, a bump with one is no fall.</summary>
        bool KrFlying => KhHopping || KgGallops || planPhase == PlanPhase.Active && activeSkill == PawnRushSkillIds.KnightLeap && (planNote & (KrUpNote | KrDiveNote)) != 0 && (planNote & KrFallNote) == 0;
        /// <summary>How near the mark the stomp gets one (any PC, m): wider with the reins off.</summary>
        public float KrRadius => RageNow || RageSeen ? KnightRushFeel.RageRadius : KnightRushFeel.StompRadius;

        void UpdateKnightLeap(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill(krHop)) break;   // (from the floor, or in the hop off a flat enemy)
                    SkillUses++;
                    krChainLeft = 0f;
                    krEarly = false;
                    planTarget = null;
                    planNote = 0;
                    planTime = 0f;
                    planDir = FlatDir(AimRay());
                    planPoint = FeetPoint;
                    planPhase = PlanPhase.Windup;
                    if (krHop && !Grounded)
                    {
                        KrTakeOff(s);
                        break;
                    }
                    HaltDash();
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrCrouch, KnightRushFeel.LeapCrouch);
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    krEarly |= press;
                    HoldStill(0.05f);
                    if (planTime >= KnightRushFeel.LeapCrouch) KrTakeOff(s);
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    if ((planNote & KrDiveNote) != 0) KrDiveStep(s, dt);
                    else if ((planNote & KrUpNote) != 0) KrLeapStep(s, press, dt);
                    else if (Grounded || Climbing || rope != null || planTime > 5f) KrTouchDown(s);   // (off a wall it bumped into)
                    break;
                case PlanPhase.Recovery:
                    planTime += dt;
                    krEarly |= press;
                    if (planTime < krRest) break;
                    if ((planNote & KrHitNote) == 0) KrDone(s);
                    else if (RageNow && krLeft > 0f) KrTakeOff(s);   // (the reins off: up again at once, the next press stomps again)
                    else KrHopAway(s);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        /// <summary>Straight up off the floor (or off a head): as high as it goes, or as there is room under a roof.</summary>
        void KrTakeOff(PawnRushSkillParams s)
        {
            bool raging = RageNow;
            krFrom = bodies[0].position;
            krDrift = Grounded && !krHop ? carryVel : Vector3.zero;
            krHop = false;
            krFloorY = SolidRay(krFrom, Vector3.down, 8f, out var under) ? under.point.y : FeetPoint.y;
            float usual = raging ? KnightRushFeel.RageLeapHigh : KnightRushFeel.LeapHigh;
            krPeak = Mathf.Max(krFloorY + standHeight + usual, krFrom.y + 0.5f);
            for (int i = 0; i < 5; i++)
            {
                Vector3 off = i == 0 ? Vector3.zero : Quaternion.AngleAxis(i * 90f, Vector3.up) * Vector3.forward * 0.3f;
                if (SolidRay(krFrom + off + Vector3.up * 0.2f, Vector3.up, krPeak - krFrom.y + 1.2f, out var roof)) krPeak = Mathf.Min(krPeak, roof.point.y - 1.25f);
            }
            krPeak = Mathf.Max(krPeak, krFrom.y + 0.2f);
            float part = Mathf.Clamp((krPeak - krFrom.y) / usual, 0.1f, 1.3f);
            krRise = (raging ? KnightRushFeel.RageRise : KnightRushFeel.LeapRise) * Mathf.Sqrt(part);
            krHang = raging ? KnightRushFeel.RageHang : KnightRushFeel.LeapHang;
            krSink = KnightRushFeel.LeapSink * Mathf.Min(1f, part);
            krT = 0f;
            krFeint = true;
            planTarget = null;
            planTime = 0f;
            planPhase = PlanPhase.Active;
            planNote = KrUpNote;
            krMarkOk = false;
            krMarkAt = -1f;
            KrPass(true);
            SkillDetail = Loc.T("떠 있는 동안 한 번 더 누르면 표시한 곳을 밟습니다");
            float fall = Mathf.Sqrt(2f * Mathf.Max(0.1f, krPeak - krSink - krFloorY - standHeight) / Gravity4);
            Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(AimRay()), KrLeapOff, krRise + krHang + fall, new Vector3(krPeak, krFloorY, krRise));
        }

        /// <summary>Where the jump has its hips <paramref name="t"/> seconds after the take-off: up quickly, then a hang.</summary>
        Vector3 KrUpAt(float t)
        {
            Vector3 at = krFrom + krDrift * t;
            at.y = t < krRise ? krPeak - (krPeak - krFrom.y) * Mathf.Pow(1f - t / krRise, 2.2f)
                              : krPeak - krSink * Mathf.Pow((t - krRise) / krHang, 2f);
            return at;
        }

        void KrLeapStep(PawnRushSkillParams s, bool press, float dt)
        {
            krT += dt;
            krEarly |= press;
            bool falling = (planNote & KrFallNote) != 0;
            KrAim(falling);
            if (krEarly && krT >= KnightRushFeel.StompFrom)
            {
                krEarly = false;
                if (krMarkOk)
                {
                    KrSwoop(s);
                    return;
                }
                Fx(SkillFxKind.SkillFail, null, FeetPoint, planDir, (int)piece);   // (no floor there: the jump goes on)
            }
            if (falling)
            {
                // Not pressed again: down where it was, on its feet.
                if (Grounded || Climbing || rope != null || planTime > 6f) KrTouchDown(s);
                return;
            }
            if (krT + dt >= krRise + krHang || (krT > 0.15f && (bodies[0].position - KrUpAt(krT)).sqrMagnitude > 1f))
            {
                // Over: from here it falls as anyone does. (Or something holds it back.)
                EndFlight(krDrift + Vector3.down * (2f * krSink / krHang));
                launched = false;
                carryVel = anchorVel = krDrift;
                KeepSkillLandingSafe(2f);
                KrPass(false);
                planNote |= KrFallNote;
                planTime = 0f;
                return;
            }
            float up = Mathf.Clamp01(krT / krRise), hang = Mathf.Clamp01((krT - krRise) / krHang);
            Fly(KrUpAt(krT + dt), Vector3.zero, krT < krRise ? Mathf.Lerp(-24f, 4f, up) : Mathf.Lerp(4f, 16f, hang), default, 1f / Mathf.Max(0.001f, dt));
        }

        // ---------------- the mark

        /// <summary>Where the stomp would go for this <paramref name="aim"/> (the camera's way), from hips over that place that
        /// go, or went, as high as <paramref name="top"/>: as far that way as one looks down on the floor, there on whatever a
        /// body can stand on; short of a wall it cannot get over, and of a hole. With the reins off an enemy near there draws it
        /// to him. False: no floor at all. Any PC: the player's own screen reckons its own.</summary>
        public bool KrMarkFor(Vector3 hips, float top, float floorY, Vector3 aim, bool raging, out Vector3 spot)
        {
            spot = default;
            var s = PawnRushSkills;
            if (s == null) return false;
            Vector3 way = Flat(aim);
            float level = way.magnitude, reach = raging ? KnightRushFeel.RageReach : KnightRushFeel.MarkReach;
            way = level > 0.02f ? way / level : FlatDir(facing);
            float down = Mathf.Atan2(-aim.y, Mathf.Max(0.001f, level)) * Mathf.Rad2Deg + KnightRushFeel.MarkTilt;
            float far = down > 5f ? Mathf.Min(reach, KnightRushFeel.MarkEye / Mathf.Tan(Mathf.Min(down, 89f) * Mathf.Deg2Rad)) : reach;
            Vector3 eye = new Vector3(hips.x, top, hips.z), want = way * far;
            if (raging && KrDrawn(eye, want, reach, floorY, out var him) && KrFloorToward(eye, him, floorY, s, out spot)) return true;
            return KrFloorToward(eye, want, floorY, s, out spot);
        }

        /// <summary>The enemy the mark is drawn to with the reins off: the nearest to where one looks, one not flat yet before one
        /// who is, a little ahead of where he runs.</summary>
        bool KrDrawn(Vector3 eye, Vector3 want, float reach, float floorY, out Vector3 to)
        {
            to = want;
            float best = KnightRushFeel.RagePull;
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.SkillUntargetable || o.Floating) continue;
                Vector3 there = Flat(o.bodies[0].position + o.bodies[0].linearVelocity * KnightRushFeel.RageLead - eye);
                float off = (there - want).magnitude + (o.CurrentCc == Cc4.Flat ? 0.8f : 0f), feet = o.FeetPoint.y;
                if (off > best || there.magnitude > reach + 0.6f || feet > floorY + KnightRushFeel.MarkAbove + 0.6f || feet < floorY - KnightRushFeel.MarkBelow) continue;
                best = off;
                to = there;
            }
            return best < KnightRushFeel.RagePull;
        }

        /// <summary>The floor <paramref name="want"/> away from under it, or as near to there as there is one.</summary>
        bool KrFloorToward(Vector3 eye, Vector3 want, float floorY, PawnRushSkillParams s, out Vector3 spot)
        {
            float far = want.magnitude;
            Vector3 way = far > 0.01f ? want / far : FlatDir(facing);
            if (far > 0.01f && SolidRay(eye, way, far + 0.5f, out var wall)) far = Mathf.Min(far, Mathf.Max(0f, wall.distance - 0.5f));
            for (int i = 0; i < 40; i++)
            {
                if (KrFloorAt(eye, way, far, floorY, s, out spot)) return true;
                if (far <= 0f) break;
                far = Mathf.Max(0f, far - 0.2f);
            }
            spot = default;
            return false;
        }

        /// <summary>The floor there: of several over one another the highest it can get to, or the one an enemy stands on.</summary>
        bool KrFloorAt(Vector3 eye, Vector3 way, float far, float floorY, PawnRushSkillParams s, out Vector3 spot)
        {
            spot = default;
            bool any = false;
            Vector3 from = eye + way * far;
            float lowest = floorY - KnightRushFeel.MarkBelow;
            for (int i = 0; i < 4; i++)
            {
                if (from.y <= lowest || !SolidRay(from, Vector3.down, from.y - lowest, out var hit)) break;
                Vector3 p = hit.point;
                from.y = p.y - 0.05f;   // (the next one under it)
                if (hit.normal.y < s.jyFloorNormal || p.y > floorY + KnightRushFeel.MarkAbove || OnWall4(p) || JyDeadly(p)) continue;
                bool foe = KrFoeAt(p);
                if (!foe && (any || p.y < floorY - KnightRushFeel.MarkEdge)) continue;
                // Room to stand in, no wall right ahead, and nothing between the jump's top and there.
                if (SolidRay(p + Vector3.up * 0.1f, Vector3.up, 0.95f, out _)) continue;
                if (SolidRay(p + Vector3.up * 0.7f, way, 0.42f, out var wall) && Mathf.Abs(wall.normal.y) < 0.5f) continue;
                Vector3 chest = p + Vector3.up * 0.6f - eye;
                if (SolidRay(eye, chest.normalized, chest.magnitude, out _)) continue;
                spot = p;
                any = true;
                if (foe) break;
            }
            return any;
        }

        /// <summary>How the floor lies round that spot (any PC, for the mark's look): a slope's or a flight of stairs' tilt, and how
        /// far a flat thing laid there has to be lifted so that no step's edge comes through it.</summary>
        public Vector3 KrFloorUp(Vector3 at, out float lift)
        {
            lift = 0f;
            float Tilt(Vector3 way) => Off(way * 0.6f, out float a) && Off(way * -0.6f, out float b) ? (a - b) / 1.2f : 0f;
            bool Off(Vector3 by, out float high)
            {
                high = SolidRay(at + by + Vector3.up * 0.9f, Vector3.down, 1.8f, out var hit) ? hit.point.y - at.y : 9f;
                return Mathf.Abs(high) < 0.75f;
            }
            Vector3 up = new Vector3(-Tilt(Vector3.right), 1f, -Tilt(Vector3.forward)), down = Flat(up);
            if (down.sqrMagnitude < 0.0025f) return Vector3.up;
            float slope = down.magnitude;
            for (int i = -3; i <= 3; i++)
                if (i != 0 && Off(down / slope * (i * 0.13f), out float high)) lift = Mathf.Max(lift, high + slope * i * 0.13f);
            return up.normalized;
        }

        /// <summary>An enemy stands within the stomp's reach of that spot.</summary>
        bool KrFoeAt(Vector3 at)
        {
            float r = KrRadius;
            foreach (var o in All)
                if (UltFoe(o) && Flat(o.bodies[0].position - at).magnitude <= r && Mathf.Abs(o.FeetPoint.y - at.y) < 1.2f) return true;
            return false;
        }

        /// <summary>Its feet are near enough that height, over it or under it.</summary>
        static bool KrLevel(RagdollPawn o, float y)
        {
            float over = o.FeetPoint.y - y;
            return over <= KnightRushFeel.HitHigh && over >= -KnightRushFeel.HitLow;
        }

        void KrAim(bool falling)
        {
            Vector3 hips = bodies[0].position;
            bool ok = KrMarkFor(hips, falling ? Mathf.Max(hips.y, krFloorY + standHeight + 0.4f) : krPeak, krFloorY, AimRay(), RageNow, out var spot);
            if (ok != krMarkOk || (ok && (spot - krMarkTold).sqrMagnitude > 0.05f && Time.time >= krMarkAt + 0.08f))
            {
                krMarkAt = Time.time;
                krMarkTold = spot;
                Fx(SkillFxKind.KnightRush, null, ok ? spot : FeetPoint, FlatDir(AimRay()), ok ? KrMarkOn : KrMarkOff, KrRadius, new Vector3(krPeak, krFloorY, 0f));
            }
            krMarkOk = ok;
            if (!ok) return;
            krMark = spot;
            Vector3 way = Flat(spot - hips);
            if (way.sqrMagnitude < 0.09f) return;
            planDir = way.normalized;
            Face(planDir);
        }

        void KrHideMark()
        {
            if (krMarkOk) Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrMarkOff);
            krMarkOk = false;
        }

        // ---------------- the second press

        void KrSwoop(PawnRushSkillParams s)
        {
            bool raging = RageNow;
            krDiveFrom = bodies[0].position;
            krDiveVel = (planNote & KrFallNote) != 0 ? Vector3.zero : (KrUpAt(krT + 0.02f) - KrUpAt(krT)) / 0.02f;
            planNote = KrDiveNote;
            planTarget = null;
            krFeint = false;
            krDiveAt = krMark;
            planPoint = krMark;
            krDiveT = 0f;
            Vector3 there = krMark + Vector3.up * standHeight - krDiveFrom;
            // Under an arch or a gallery it keeps as low as that asks.
            krDiveTop = float.MaxValue;
            for (int i = 1; i <= 4; i++)
                if (SolidRay(krDiveFrom + there * (i * 0.25f), Vector3.up, 3f, out var roof)) krDiveTop = Mathf.Min(krDiveTop, roof.point.y - 1.15f);
            krDiveFor = Mathf.Clamp(there.magnitude / (raging ? KnightRushFeel.RageStompSpeed : KnightRushFeel.StompSpeed),
                raging ? KnightRushFeel.RageStompMin : KnightRushFeel.StompMin, KnightRushFeel.StompMax + 0.035f * Mathf.Max(0f, Mathf.Abs(there.y) - 3f));
            KrPass(true);
            SkillDetail = Loc.T("밟기!");
            Fx(SkillFxKind.KnightRush, null, krDiveFrom, FlatDir(krMark - krDiveFrom, planDir), KrDive, krDiveFor, krMark);
        }

        /// <summary>The slam: on up a little if it was still rising, then down onto the mark from above - onto the head of the one
        /// there.</summary>
        void KrDiveStep(PawnRushSkillParams s, float dt)
        {
            krDiveT += dt;
            float u = Mathf.Clamp01(krDiveT / Mathf.Max(0.05f, krDiveFor));
            var victim = KrUnder(krDiveAt);
            Vector3 goal = krDiveAt + Vector3.up * standHeight;
            if (victim != null)
            {
                var head = victim.bodies[(int)BodyId.Head];
                var cap = head.GetComponent<Collider>();
                float top = cap != null ? cap.bounds.max.y : head.position.y + 0.12f;
                goal = new Vector3(head.position.x, top + standHeight + 0.035f, head.position.z);
            }
            if (u >= 1f)
            {
                // Something solid held it up on the way: nobody on the far side of it is hit.
                float r = KrRadius;
                if (victim != null && (!InSight4(victim) || (bodies[0].position - goal).sqrMagnitude > r * r)) victim = null;
                KrStomp(s, victim);
                return;
            }
            // (A wall just behind the mark is not in its way.)
            Vector3 left = Flat(goal - bodies[0].position);
            if (left.sqrMagnitude > 0.04f && KrWallAhead(FlatDir(left, planDir), Mathf.Min(0.42f, left.magnitude + 0.05f)))
            {
                KrBump(s);
                return;
            }
            float next = Mathf.Clamp01((krDiveT + dt) / Mathf.Max(0.05f, krDiveFor));
            next = Mathf.Lerp(next, next * next, 0.45f);   // (faster and faster)
            Vector3 b = krDiveFrom + Vector3.ClampMagnitude(krDiveVel, 6f) * (krDiveFor * 0.4f) + Flat(goal - krDiveFrom) * 0.4f + Vector3.up * 0.15f, c = goal + Vector3.up * 1.1f;
            float under = Mathf.Max(goal.y, krDiveTop);
            if (under < b.y) b.y = Mathf.Lerp(krDiveFrom.y, under, 0.6f);
            c.y = Mathf.Min(c.y, under);
            float v = 1f - next;
            Vector3 at = krDiveFrom * (v * v * v) + b * (3f * v * v * next) + c * (3f * v * next * next) + goal * (next * next * next);
            Fly(at, Vector3.zero, 26f * Mathf.Sin(Mathf.PI * u), default, 1f / Mathf.Max(0.001f, dt));
            Vector3 way = Flat(goal - krDiveFrom);
            if (way.sqrMagnitude > 0.05f) Face(way);
        }

        /// <summary>The enemy the hooves would meet at <paramref name="at"/>: the nearest within the stomp's radius, in sight.</summary>
        RagdollPawn KrUnder(Vector3 at)
        {
            RagdollPawn e = null;
            float best = KrRadius;
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.SkillUntargetable || o.Floating) continue;
                float dist = Flat(o.bodies[0].position - at).magnitude;
                if (dist > best || !KrLevel(o, at.y) || !InSight4(o)) continue;
                best = dist;
                e = o;
            }
            return e;
        }

        void KrStomp(PawnRushSkillParams s, RagdollPawn e)
        {
            Vector3 dir = FlatDir(krDiveAt - krDiveFrom, planDir);
            if (e == null)
            {
                KrSlip(s, dir);
                return;
            }
            KrStop();
            planTime = 0f;
            planPhase = PlanPhase.Recovery;
            planNote = KrHitNote;
            krRest = KnightRushFeel.HitPause;
            krEarly = false;
            bool flatBefore = e.CurrentCc == Cc4.Flat;
            var head = e.bodies[(int)BodyId.Head];
            var cap = head.GetComponent<Collider>();
            Vector3 hitAt = new Vector3(head.position.x, cap != null ? cap.bounds.max.y : head.position.y + 0.12f, head.position.z);
            if (!e.GiveCc(Cc4.Flat, s.flatSeconds, this))
            {
                // (Something on him keeps it off: it bounces off his head, no more.)
                SkillDetail = Loc.T("밟기가 통하지 않습니다");
                Fx(SkillFxKind.KnightRush, null, FeetPoint, dir, KrLand);
                return;
            }
            e.HoldFlatTop();   // (a floor under the hooves in this very step)
            Fx(SkillFxKind.KnightRush, e, hitAt, dir, KrHit);
            FeelHit(e, hitAt, dir, FeelHard);
            SkillDetail = Loc.F("{0} 납작!", e.DisplayName);
            // The shock: over the floor all round, it reaches the nearer ones first.
            Vector3 ground = e.FeetPoint;
            int reached = 0;
            foreach (var o in All)
            {
                if (o == e || !UltFoe(o) || o.SkillUntargetable || o.Floating) continue;
                Vector3 way = Flat(o.bodies[0].position - ground);
                float far = way.magnitude;
                if (far > KnightRushFeel.ShockReach || !KrLevel(o, ground.y) || !InSightBody4(o)) continue;
                krShocked.Add((o, far / KnightRushFeel.ShockSpeed, FlatDir(way, dir)));
                reached++;
            }
            Fx(SkillFxKind.KnightRush, null, ground, dir, KrShock, KnightRushFeel.ShockReach, new Vector3(reached, KnightRushFeel.ShockSpeed, 0f));
            KrGain((flatBefore ? KnightRushFeel.GainAgain : KnightRushFeel.GainStomp) + Mathf.Min(3, reached) * KnightRushFeel.GainShock, e);
        }

        /// <summary>The shock reaches them: each is lifted off his feet a hand's breadth and stands stiff for a moment.</summary>
        void StepKrShock(float dt)
        {
            for (int i = krShocked.Count - 1; i >= 0; i--)
            {
                var (who, wait, way) = krShocked[i];
                wait -= dt;
                if (wait > 0f)
                {
                    krShocked[i] = (who, wait, way);
                    continue;
                }
                krShocked.RemoveAt(i);
                if (who == null || !UltFoe(who) || !who.Stagger(KnightRushFeel.ShockStiff)) continue;
                if (who.Grounded) who.AddVelocity(Vector3.up * KnightRushFeel.ShockHop - Flat(who.bodies[0].linearVelocity) * 0.8f);
                Fx(SkillFxKind.KnightRush, who, who.FeetPoint, way, KrStiff, KnightRushFeel.ShockStiff);
            }
        }

        /// <summary>Nobody under it: the hooves shoot away from under it, it sits down hard on its back and lies there.</summary>
        void KrSlip(PawnRushSkillParams s, Vector3 dir)
        {
            KrStop();
            SkillDetail = Loc.T("미끄덩! 밟은 적이 없습니다");
            krMissWait = KnightRushFeel.RageMissWait;
            Fx(SkillFxKind.KnightRush, null, krDiveAt, dir, KrMiss, KnightRushFeel.SlipSeconds);
            KrDone(s);
            skillLandSafe = 0f;
            Knockdown("착지 실패", KnightRushFeel.SlipSeconds);
            if (State == PawnState.Active) GoLimp(false);
            KrTopple(dir * 2.3f + Vector3.up * 2.5f, -10f, dir);
        }

        /// <summary>The whole limp body thrown at once, turning over as one piece: forward onto its face or (minus) backward onto
        /// its back (rad/s).</summary>
        void KrTopple(Vector3 speed, float over, Vector3 dir)
        {
            Vector3 spin = Vector3.Cross(Vector3.up, dir) * over, at = bodies[0].position;
            foreach (var rb in bodies)
            {
                if (rb.isKinematic) continue;
                rb.linearVelocity = speed + Vector3.Cross(spin, rb.position - at);
                rb.angularVelocity = spin;
            }
        }

        /// <summary>Off the flat one again, the way the keys say; the key is ready for another jump.</summary>
        void KrHopAway(PawnRushSkillParams s)
        {
            // Where the keys point; none held: back and to one side off the head it came down on, still facing it - so what it did
            // lies before it and beside it, not behind its own back.
            Vector3 way = Flat(skillMoveRaw), over = planDir;
            bool keys = way.sqrMagnitude > 0.04f;
            way = keys ? way.normalized : Quaternion.AngleAxis(KnightRushFeel.HopAside, Vector3.up) * -over;
            int slot = cdSlot;
            EndPlanSkill();
            KeepSkillLandingSafe(1f);
            Launch(way * (keys ? KnightRushFeel.HopAcross : KnightRushFeel.HopBack) + Vector3.up * KnightRushFeel.HopUp);
            Face(keys ? way : over);
            krHop = true;
            krHopT = 0f;
            krChainSlot = slot;
            krChainLeft = KnightRushFeel.ChainSeconds;
            Fx(SkillFxKind.KnightRush, null, FeetPoint, way, KrHopOff, KnightRushFeel.ChainSeconds);
        }

        // ---------------- how it comes to the floor

        void KrTouchDown(PawnRushSkillParams s)
        {
            if (flight) EndFlight(Vector3.zero);
            KeepSkillLandingSafe();
            KrPass(false);
            KrHideMark();
            planNote = 0;
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
            krRest = 0.06f;
            Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrLand);
        }

        /// <summary>Something upright right before the chest or the head, <paramref name="way"/> ahead.</summary>
        bool KrWallAhead(Vector3 way, float reach = 0.42f)
        {
            for (int h = 0; h < 2; h++)
                if (SolidRay(bodies[0].position + Vector3.up * (0.1f + h * 0.7f), way, reach, out var hit)
                    && Mathf.Abs(hit.normal.y) < 0.5f && Vector3.Dot(hit.normal, way) < -0.3f) return true;
            return false;
        }

        /// <summary>Into a wall after all: it slides down it (its hands are free: held, the grab catches hold there).</summary>
        void KrBump(PawnRushSkillParams s)
        {
            Vector3 way = planDir, at = bodies[(int)BodyId.Head].position + way * 0.3f;
            KrStop();
            AddVelocity(-way * 0.8f);
            planNote = KrFallNote;
            planTime = 0f;
            SkillDetail = Loc.T("쿵!");
            Fx(SkillFxKind.KnightRush, null, at, way, KrBonk);
        }

        /// <summary>The flight over, still in the air or on a head: no speed left on it, the others there again, no mark.</summary>
        void KrStop()
        {
            EndFlight(Vector3.zero);
            launched = false;
            carryVel = anchorVel = Vector3.zero;
            skillAirSteer = 0f;
            KeepSkillLandingSafe();
            KrPass(false);
            KrHideMark();
        }

        void KrDone(PawnRushSkillParams s)
        {
            bool feint = krFeint;
            EndPlanSkill();
            if (!RageNow || !feint) StartCooldown(SetFourCooldown(PawnRushSkillIds.KnightLeap, s) * (feint ? KnightRushFeel.FeintCooldown : 1f));
        }

        /// <summary>Through every other piece, and back. A flat one stays passed through: its box is what the others stand on.</summary>
        void KrPass(bool on)
        {
            if (krPassing == on) return;
            krPassing = on;
            foreach (var o in All)
                if (o != null && o != this && o.flatTop == null && flatTop == null) IgnorePiece(o, on);
        }

        // ---------------------------------------------------------------- E: the rage and what comes after it

        enum KrStage : byte { None, On, Wobble, Spent }
        KrStage krStage;
        float krLeft, krOnFor, krStageT, krKickT = -1f, krKickWait, krCrawl;
        Vector3 krSideUp = Vector3.left;   // (which of its sides is up while it lies there)
        int krRageSlot;
        bool krKickKey, krGrabWas, krWarned;
        readonly HashSet<RagdollPawn> krOverSeen = new HashSet<RagdollPawn>();

        /// <summary>The reins are off (the host's).</summary>
        bool RageNow => krStage == KrStage.On;
        /// <summary>Its strength is gone: staggering, or flat out (the host's).</summary>
        bool KrSpent4 => krStage == KrStage.Wobble || krStage == KrStage.Spent;
        float KrMoveScale => krStage == KrStage.On ? KnightRushFeel.RageRun : krStage == KrStage.Wobble ? 0.35f : KgMoveScale;
        float KrJumpScale => krStage == KrStage.On ? KnightRushFeel.RageJump : KgGallops ? KnightRideFeel.Jump : 1f;
        float KrPushScale => krStage == KrStage.Spent ? KnightRushFeel.SpentPush : 1f;
        float KrStaminaCost => krStage == KrStage.On ? KnightRushFeel.RageStamina : KgGallops ? 0f : 1f;
        // (The staggering and the lying there are the second pair's end too, shorter: RagdollPawn.KnightRide.cs.)
        int krSpentId = PawnRushSkillIds.KnightRage;
        float krSpentFor = 5f;

        void UpdateKnightRage(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || krStage != KrStage.None || !CanStartSkill()) break;
                    SkillUses++;
                    planTarget = null;
                    planNote = 0;
                    planTime = 0f;
                    planDir = FlatDir(facing);
                    planPhase = PlanPhase.Windup;
                    SkillDetail = Loc.T("고삐 풀린 망아지");
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrRear, KnightRushFeel.RageRear);
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    if (State == PawnState.Active) HoldStill(0.05f);
                    if (planTime < KnightRushFeel.RageRear) break;
                    krRageSlot = cdSlot;
                    EndPlanSkill();
                    krStage = KrStage.On;
                    krStageT = krOnFor = krKickWait = krMissWait = 0f;
                    krKickT = -1f;
                    krKickKey = krWarned = false;
                    krLeft = KnightRushFeel.RageSeconds;
                    krSpentId = PawnRushSkillIds.KnightRage;
                    krSpentFor = KnightRushFeel.SpentSeconds;
                    krOverSeen.Clear();
                    krChainLeft = 0f;
                    stamina = P.climbStaminaMax;
                    Exhausted = false;
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrFree, krLeft);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        /// <summary>A success brings time (only while it is on): never more left than it began with, nor longer in all than the
        /// whole.</summary>
        void KrGain(float seconds, RagdollPawn on)
        {
            if (krStage != KrStage.On || seconds <= 0f) return;
            float left = Mathf.Max(0f, krLeft);
            float got = Mathf.Min(seconds, Mathf.Min(KnightRushFeel.RageSeconds - left, KnightRushFeel.RageWhole - krOnFor - left));
            krLeft = left + Mathf.Max(0f, got);
            if (krLeft > KnightRushFeel.LastSeconds) krWarned = false;
            Fx(SkillFxKind.KnightRush, on, bodies[(int)BodyId.Head].position + Vector3.up * 0.4f, Vector3.up, KrGained, krLeft, new Vector3(seconds, 0f, 0f));
        }

        /// <summary>Its dive floored <paramref name="other"/> (OnPartCollision).</summary>
        void KrTackled(RagdollPawn other)
        {
            if (RageNow && IsEnemyOf(other)) KrGain(KnightRushFeel.GainTackle, other);
        }

        /// <summary>Every step, the host's (UpdateSetFourStates).</summary>
        void StepKnightRush(PawnRushSkillParams s, float dt)
        {
            bool leaping = PlanSkill == PawnRushSkillIds.KnightLeap;
            StepKnightRide(s, dt);
            if (krShocked.Count > 0) StepKrShock(dt);
            if (krPassing && !leaping && !KhHopping) KrPass(false);   // (cut short in the air: a hit, the water)
            if (krMarkOk && !leaping) KrHideMark();
            if (krHop)
            {
                krHopT += dt;
                if ((krHopT > 0.2f && Grounded) || State != PawnState.Active || Floating || Climbing || krHopT > 3f) krHop = false;
            }
            if (krChainLeft > 0f && !leaping)
            {
                krChainLeft -= dt;
                if (krChainLeft <= 0f || State == PawnState.Ragdoll || Floating)
                {
                    krChainLeft = 0f;
                    if (!RageNow) KrCooldown(krChainSlot, PawnRushSkillIds.KnightLeap, s);
                }
            }
            if (krStage == KrStage.None) return;
            krStageT += dt;
            if (Floating || skillGuardLeft > 0f || PawnRushSkills == null)
            {
                KrRageOver(s);   // (the water or a respawn: over, and it need not lie down there)
                return;
            }
            switch (krStage)
            {
                case KrStage.On:
                    krOnFor += dt;
                    krLeft -= dt;
                    // F is ready as long as it hits: only after a miss a short wait.
                    krMissWait = Mathf.Max(0f, krMissWait - dt);
                    for (int k = 0; k < slotCd.Length; k++)
                        if (slotCd[k] > krMissWait && PawnRushSkillIds.BaseOf(SlotSkill(k)) == PawnRushSkillIds.KnightLeap) slotCd[k] = krMissWait;
                    KrOverHeads();
                    KrKickStep(s, dt);
                    if (!krWarned && krLeft <= KnightRushFeel.LastSeconds)
                    {
                        krWarned = true;
                        Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrSoon, Mathf.Max(0f, krLeft));
                    }
                    if (krLeft > 0f || leaping) break;   // (a leap under way is let finish: a hit in it still saves it)
                    krStage = KrStage.Wobble;
                    krStageT = 0f;
                    krKickT = -1f;
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrWobble, KnightRushFeel.WobbleSeconds);
                    if (State == PawnState.Ragdoll) krStageT = KnightRushFeel.WobbleSeconds;   // (down already)
                    break;
                case KrStage.Wobble:
                    if (krStageT < KnightRushFeel.WobbleSeconds)
                    {
                        // Round it reels on its last legs until it looks back at its own player, who is to see that face.
                        FaceHold = -FlatDir(AimRay());
                        FaceHoldRate = KnightRushFeel.ReelTurn;
                        break;
                    }
                    FaceHoldRate = 0f;
                    krStage = KrStage.Spent;
                    krStageT = krCrawl = 0f;
                    KrEmpty();
                    bool stood = State == PawnState.Active;
                    Knockdown("기력 소진", krSpentFor);
                    if (State == PawnState.Active) GoLimp(false);   // (a guard on it caught the fall: this one is its own)
                    // Over onto its side like a felled tree: so its worn-out face is seen, from behind it too.
                    Vector3 side = Vector3.Cross(Vector3.up, FlatDir(facing));
                    if (stood) KrTopple(side * 0.5f + Vector3.up * 1.7f, 7f, side);
                    KrCooldown(krRageSlot, krSpentId, s);
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrDrop, krSpentFor);
                    break;
                case KrStage.Spent:
                    KrEmpty();
                    // (Helped up by a teammate, or stood up by the game: over.)
                    if (State != PawnState.Ragdoll)
                    {
                        KrRageOver(s);
                        break;
                    }
                    if (krStageT >= krSpentFor)
                    {
                        StandUp();
                        KrRageOver(s);
                        break;
                    }
                    knockdownHold = Mathf.Max(knockdownHold, krSpentFor);
                    knockdownLying = 0f;
                    KrLieStep();
                    KrWriggleStep(dt);
                    break;
            }
        }

        /// <summary>Lies as a worn-out horse does, on its side with the cheek on the floor (rolled over, its face was under it);
        /// heavy as a sack: it drops hard and does not bounce (nothing of the weight while somebody drags it off).</summary>
        void KrLieStep()
        {
            if (krStageT < 0.1f) krSideUp = Vector3.Dot(bodies[0].rotation * Vector3.left, Vector3.up) > -0.2f ? Vector3.left : Vector3.right;
            float hold = 70f * Mathf.Clamp01(krStageT / 0.4f);
            for (int i = 0; i < bodies.Length; i++)
            {
                var rb = bodies[i];
                if (rb.isKinematic) continue;
                if (!BeingHeld) rb.AddForce(Vector3.down * KnightRushFeel.SpentWeight, ForceMode.Acceleration);
                if (i != (int)BodyId.Hips && i != (int)BodyId.Chest && i != (int)BodyId.Head) continue;
                rb.AddTorque(Vector3.Cross(rb.rotation * krSideUp, Vector3.up) * hold - rb.angularVelocity * (hold * 0.12f), ForceMode.Acceleration);
            }
        }

        void KrEmpty()
        {
            stamina = 0f;
            staminaIdle = 0f;
            Exhausted = true;
        }

        void KrRageOver(PawnRushSkillParams s)
        {
            bool early = krStage == KrStage.On || krStage == KrStage.Wobble;
            if (krStage == KrStage.Wobble) FaceHoldRate = 0f;
            krStage = KrStage.None;
            krKickT = -1f;
            if (early && s != null) KrCooldown(krRageSlot, krSpentId, s);
            Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrOver);
        }

        void KrCooldown(int slot, int id, PawnRushSkillParams s)
        {
            int was = cdSlot;
            cdSlot = Mathf.Clamp(slot, 0, slotCd.Length - 1);
            if (PawnRushSkillIds.BaseOf(SlotSkill(cdSlot)) == id) StartCooldown(SetFourCooldown(id, s));   // (the slot may have been changed meanwhile)
            cdSlot = was;
        }

        /// <summary>Flat out: along the move keys a feeble wriggle now and then, nothing more.</summary>
        void KrWriggleStep(float dt)
        {
            krCrawl -= dt;
            Vector3 keys = Flat(skillMoveRaw);
            if (krCrawl > 0f || keys.sqrMagnitude < 0.04f || !groundFound || bodies[0].position.y - groundY > standHeight + 0.15f) return;
            krCrawl = KnightRushFeel.CrawlEvery;
            Vector3 push = keys.normalized * KnightRushFeel.CrawlPush;
            foreach (var rb in bodies)
                if (!rb.isKinematic) rb.linearVelocity += push;
            bodies[(int)BodyId.Hips].linearVelocity += Vector3.up * 0.5f;
            Fx(SkillFxKind.KnightRush, null, FeetPoint, keys.normalized, KrWriggle);
        }

        /// <summary>Over an enemy's head in the air: once each a jump.</summary>
        void KrOverHeads()
        {
            if (Grounded || State != PawnState.Active || Climbing)
            {
                if (Grounded) krOverSeen.Clear();
                return;
            }
            Vector3 me = bodies[0].position;
            foreach (var o in All)
            {
                if (!UltFoe(o) || krOverSeen.Contains(o)) continue;
                Vector3 head = o.bodies[(int)BodyId.Head].position;
                if (Flat(head - me).magnitude > 0.6f || me.y < head.y + 0.1f || me.y > head.y + 3f || o.CurrentCc == Cc4.Flat) continue;
                krOverSeen.Add(o);
                KrGain(KnightRushFeel.GainOver, o);
            }
        }

        // ---------------- the back kick on the right click

        void KrKickStep(PawnRushSkillParams s, float dt)
        {
            krKickWait -= dt;
            bool able = State == PawnState.Active && planPhase == PlanPhase.None && !Climbing && rope == null && !CcBlocksStart4 && !Staggered;
            if (krKickT >= 0f)
            {
                if (!able)
                {
                    krKickT = -1f;
                    return;
                }
                krKickT += dt;
                if (krKickT < KnightRushFeel.KickBobTime) return;
                krKickT = -1f;
                krKickWait = KnightRushFeel.KickWait;
                KrKick(s);
                return;
            }
            bool asked = krKickKey;
            krKickKey = false;
            if (!asked || !able || krKickWait > 0f) return;
            krKickT = 0f;
            KickBob(s);
            Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrBob, KnightRushFeel.KickBobTime);
        }

        /// <summary>Both hind legs out behind: whoever stands there (or holds it from there) goes over.</summary>
        void KrKick(PawnRushSkillParams s)
        {
            Vector3 me = bodies[0].position, ahead = FlatDir(facing), back = -ahead;
            int n = 0;
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.NetworkPuppet) continue;
                Vector3 to = o.bodies[0].position - me, flat = Flat(to);
                float d = flat.magnitude;
                if (!KrLevel(o, FeetPoint.y) || d > KnightRushFeel.KickReach + 0.3f) continue;
                if (d > 0.05f && Vector3.Angle(back, flat) > KnightRushFeel.KickCone * 0.5f) continue;
                if (!InSightBody4(o)) continue;
                Vector3 away = d > 0.05f ? flat / d : back;
                bool stood = o.State != PawnState.Ragdoll;
                string result = SkillHit(o, ThrowArc(away, KnightRushFeel.KickThrow, KnightRushFeel.KickThrowUp), true, "뒷발차기");
                n++;
                Fx(SkillFxKind.PawnHit, o, SkillContact(o), away, 1);
                FeelHit(o, SkillContact(o), away, FeelHard);
                Log($"뒷발차기 → {o.DisplayName}: {result}");
                if (skillHitFloored && stood) KrGain(KnightRushFeel.GainKick, o);
            }
            if (Grounded && !BeingHeld) AddVelocity(ahead * 1.4f + Vector3.up * 1.6f);
            bodies[(int)BodyId.FootL].linearVelocity += back * s.kickLegs + Vector3.up * 1.5f;
            bodies[(int)BodyId.FootR].linearVelocity += back * s.kickLegs + Vector3.up * 1.5f;
            Fx(SkillFxKind.KnightRush, null, FeetPoint, ahead, KrKicked, n);
        }

        // ---------------------------------------------------------------- keys

        /// <summary>Before the run (SetFourKeys, first): what the two let the keys do.</summary>
        void KnightRushKeys()
        {
            KnightRideKeys();
            if (krStage == KrStage.On)
            {
                // The right click kicks behind (it grabs nothing meanwhile).
                if (input.grab && !krGrabWas) krKickKey = true;
                krGrabWas = input.grab;
                input.grab = false;
            }
            else krGrabWas = input.grab;
            if (KrSpent4)
            {
                skillPressed = skillConfirm = skillCancel = false;
                for (int k = 0; k < slotKeys.Length; k++) slotKeys[k] = false;
                input.jump = input.sprint = input.shove = input.shoveHeld = input.grab = false;
            }
            if (planPhase == PlanPhase.None) return;
            if (activeSkill == PawnRushSkillIds.KnightLeap)
            {
                // Straight up it goes, whatever the move keys say; they steer again once it falls.
                input.jump = input.shove = input.shoveHeld = false;
                if (planPhase != PlanPhase.Active || (planNote & KrFallNote) == 0)
                {
                    input.move = Vector3.zero;
                    input.grab = false;
                }
            }
            else if (activeSkill == PawnRushSkillIds.KnightRage)
            {
                input.move = Vector3.zero;
                input.jump = input.shove = input.shoveHeld = input.grab = false;
            }
        }

        /// <summary>Everything the two leave running when the skills are cleared (a piece switch, a respawn's reset).</summary>
        void ClearKnightRush()
        {
            ClearKnightRide();
            if (krPassing) KrPass(false);
            krMarkOk = krHop = krEarly = false;
            krShocked.Clear();
            krChainLeft = 0f;
            krKickT = -1f;
            if (krStage != KrStage.None && !NetworkPuppet) Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrOver);
            if (krStage == KrStage.Wobble) FaceHoldRate = 0f;
            krStage = KrStage.None;
            krSeen = default;
            krMarkSeenUntil = -1f;
        }

        // ---------------------------------------------------------------- what every PC knows of it (from the moments)

        struct KrSight
        {
            public int stage;             // 0 none, 1 on, 2 staggering, 3 flat out
            public float until, from;     // Time.time its time runs out, and when the stage began
            public float gain, gainAt;    // the last seconds won, and when
            public float chainUntil;
        }
        KrSight krSeen;

        /// <summary>The reins are off (any PC); how long is left (s) and how much of the most it can hold (0..1). (Its end may
        /// never be told - the host changed - so its time runs out by itself; a leap under way outlasts it a little.)</summary>
        public bool RageSeen => krSeen.stage == 1 && Time.time < krSeen.until + 2.5f;
        public float RageLeft => krSeen.stage == 1 ? Mathf.Max(0f, krSeen.until - Time.time) : 0f;
        public float RageShare => Mathf.Clamp01(RageLeft / Mathf.Max(1f, KnightRushFeel.RageSeconds));
        /// <summary>Its strength gone (any PC): staggering or flat out, and how long still.</summary>
        public bool SpentSeen => krSeen.stage >= 2 && Time.time < krSeen.until + 1f;
        public bool SpentDown => krSeen.stage == 3 && Time.time < krSeen.until + 1f;
        public float SpentLeft => krSeen.stage == 3 ? Mathf.Max(0f, krSeen.until - Time.time) : 0f;
        public float SpentShare => Mathf.Clamp01(SpentLeft / Mathf.Max(0.1f, krSeen.until - krSeen.from));
        /// <summary>The seconds last won and how long ago (any PC; the screen's "+2").</summary>
        public float RageGain => krSeen.gain;
        public float RageGainAgo => krSeen.gainAt > 0f ? Time.time - krSeen.gainAt : 99f;
        /// <summary>Its horseshoe is on the floor, or it is on the way down to it (any PC), and where. (No longer than a jump
        /// takes, should its end never be told.)</summary>
        public bool KrMarkShown => Time.time < krMarkSeenUntil;
        public Vector3 KrMarkSpot { get; private set; }
        float krMarkSeenUntil = -1f;

        /// <summary>This PC is the host from now on (AdoptSkillNet): what it saw of the rage goes on as its own - the time left,
        /// and lying there empty too. (A leap under way ends as every skill does.)</summary>
        void KrAdopt(KrSight was)
        {
            float left = was.until - Time.time;
            int slot = Loadout != null ? Loadout.SlotOf(piece, PawnRushSkillIds.KnightRage, ShapeStage) : -1;
            if (was.stage == 0 || left < -1f) return;
            if (slot < 0)
            {
                Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrOver);
                return;
            }
            krSeen = was;
            krRageSlot = slot;
            krOnFor = Mathf.Max(0f, Time.time - was.from);
            krLeft = Mathf.Max(0.05f, left);
            krKickWait = 0f;
            krWarned = left <= KnightRushFeel.LastSeconds;
            krStage = was.stage == 1 ? KrStage.On : KrStage.Wobble;
            krStageT = 0f;
            if (was.stage != 3) return;
            krStage = KrStage.Spent;
            krStageT = Mathf.Max(0f, KnightRushFeel.SpentSeconds - left);
            krCrawl = 0f;
            Knockdown("기력 소진", KnightRushFeel.SpentSeconds);
            if (State == PawnState.Active) GoLimp(false);
        }

        /// <summary>A moment of the two, on every PC (Fx, RaiseSkillFx): the state its screens go by.</summary>
        static void KrSee(in SkillFxEvent e)
        {
            var p = e.by;
            if (p == null) return;
            if (e.count >= KhOff)
            {
                KgSee(e);
                return;
            }
            switch (e.count)
            {
                case KrMarkOn:
                    p.krMarkSeenUntil = Time.time + KnightRushFeel.LeapRise + KnightRushFeel.RageHang + 1.5f;
                    p.KrMarkSpot = e.at;
                    break;
                case KrDive:
                    p.krMarkSeenUntil = Time.time + e.size + 0.2f;
                    p.KrMarkSpot = e.normal;
                    break;
                case KrMarkOff:
                case KrHit:
                case KrMiss:
                case KrLand:
                case KrBonk:
                    p.krMarkSeenUntil = -1f;
                    break;
                case KrFree:
                    p.krSeen = new KrSight { stage = 1, from = Time.time, until = Time.time + e.size };
                    break;
                case KrGained:
                    p.krSeen.stage = 1;
                    p.krSeen.until = Time.time + e.size;
                    p.krSeen.gain = e.normal.x;
                    p.krSeen.gainAt = Time.time;
                    break;
                case KrSoon:
                    p.krSeen.stage = 1;
                    p.krSeen.until = Time.time + e.size;
                    break;
                case KrWobble:
                    p.krSeen = new KrSight { stage = 2, from = Time.time, until = Time.time + e.size };
                    break;
                case KrDrop:
                    p.krSeen = new KrSight { stage = 3, from = Time.time, until = Time.time + e.size };
                    break;
                case KrOver:
                    p.krSeen = default;
                    break;
            }
        }
    }
}
