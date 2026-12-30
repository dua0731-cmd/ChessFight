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
        /// <summary>The crouch before the leap (s); the leap: how far ahead (two squares, m), how long (s), how high the body
        /// goes over the higher of its two ends (m). How much it hangs at the top: 2 a thrown ball's arc, more a longer hang.</summary>
        public static float LeapCrouch = 0.07f, LeapReach = 2f * Square, LeapSeconds = 0.82f, LeapHigh = 1.6f, LeapHang = 2.3f;
        /// <summary>The mark of the second press: how far from the landing (one square, m), from when the key stomps (s after the
        /// take-off).</summary>
        public static float StompStep = Square, StompFrom = 0.12f;
        /// <summary>Heights (the user, 12-30: everyone may stand at another one): the leap and the mark go onto what stands this
        /// high over the floor before it and onto a floor this low under it (m; a slope or stairs they follow as far as they go);
        /// lower than MarkEdge under the landing the mark only goes where an enemy is. At its top the leap is LeapOver over the
        /// highest floor the mark may take (m).</summary>
        public static float MarkAbove = 2.6f, MarkBelow = 9f, MarkEdge = 2.5f, LeapOver = 0.9f;
        /// <summary>An enemy counts as in the stomp, the fork or the kick up to this much higher and this much lower (m).</summary>
        public static float HitHigh = 2.6f, HitLow = 2.2f;
        /// <summary>The stomp's way down: its speed (m/s) and the shortest and longest it takes (s; longer far down).</summary>
        public static float StompSpeed = 13f, StompMin = 0.2f, StompMax = 0.36f;
        /// <summary>The nearest enemy this near the mark goes flat (m); the others this near that one are tied (m), so long (s).</summary>
        public static float StompRadius = 1.1f, ForkRange = 2.8f, ForkBind = 1.5f;
        /// <summary>After a hit: on the flat one a moment (s), then a hop off it (up and across, m/s), the key ready again so long (s).</summary>
        public static float HitPause = 0.1f, HopUp = 3.6f, HopAcross = 1.8f, ChainSeconds = 1.8f;
        /// <summary>A stomp on nobody: it stumbles so long (s). F's own cooldown (s), from its end.</summary>
        public static float MissStumble = 0.4f, Cooldown = 8f;

        // ---------------- E, 고삐 풀린 망아지
        /// <summary>Up on its hind legs first (s); then so long (s), a hit never bringing the time left over that, nor the whole of
        /// it over <see cref="RageWhole"/> (s).</summary>
        public static float RageRear = 0.45f, RageSeconds = 15f, RageWhole = 30f;
        /// <summary>Meanwhile: the run, the jump's speed, what stamina costs (times).</summary>
        public static float RageRun = 1.25f, RageJump = 1.2f, RageStamina = 0.25f;
        /// <summary>Seconds a success brings: an enemy pressed flat, one flat already, each one tied beside it, one kicked, one
        /// floored by a dive, one jumped over (once a jump).</summary>
        public static float GainStomp = 2f, GainAgain = 0.5f, GainFork = 1f, GainKick = 1f, GainTackle = 1f, GainOver = 0.5f;
        /// <summary>The back kick on the right click: its bob (s), its reach (m) and fan (degrees) behind, how far and how high it
        /// throws (m), the wait after it (s).</summary>
        public static float KickBobTime = 0.12f, KickReach = 2f, KickCone = 100f, KickThrow = 1.6f, KickThrowUp = 0.6f, KickWait = 1.4f;
        /// <summary>The last seconds everyone sees coming (s); the legs give (s); flat out (s); the skill's cooldown from then (s).</summary>
        public static float LastSeconds = 3f, WobbleSeconds = 0.7f, SpentSeconds = 5f, RageCooldown = 30f;
        /// <summary>Flat out it can only wriggle: a push along the move keys (m/s), each so long (s); pushes take it farther (times).</summary>
        public static float CrawlPush = 0.8f, CrawlEvery = 0.6f, SpentPush = 1.25f;
    }

    /// <summary>
    /// The knight's F and E made anew (R1253, thread of 2026-12-30; the user's words are in Docs/Project/REQUIREMENTS.md). Host
    /// side; every PC draws them from one kind of moment (SkillFxKind.KnightRush, PawnRushSkillFx.KnightRush.cs).
    ///
    ///   껑충 콱!            the key: a leap two squares ahead, along the move keys (none: the aim), over heads and whatever is
    ///   (KnightLeap, F)    lower than it goes; the landing is settled at the take-off. In the air a horseshoe lies on the floor
    ///                      one square from that landing, on the side the move keys (and so the camera) say: ahead, a diagonal,
    ///                      a side; pulled back, under the landing itself. The key again: it swoops onto the mark in a bend.
    ///                      The nearest enemy there goes flat (납작이), the others near that one are tied (the fork), it hops
    ///                      off and the key is ready again for a moment. Nobody there: a stumble. Not pressed: it just lands.
    ///   고삐 풀린 망아지      for a while it hardly tires, runs faster, jumps higher and F has no cooldown; the right click kicks
    ///   (KnightRage, E)    behind it (in place of the grab). Each hit or prank brings a little more time. When the time is up it
    ///                      staggers and drops flat out: no key but a wriggle, and an enemy who has it by a leg drags it
    ///                      wherever he likes. A fall meanwhile stops nothing: the time runs on.
    ///
    /// The leap runs on the plan skills' phases (RagdollPawn.SkillPlans.cs), so one skill at a time and its slot's cooldown are
    /// theirs. The other is a state of its own once it has begun, as the leap has to run under it. Not seen in Unity yet.
    /// </summary>
    public partial class RagdollPawn
    {
        // The moments (SkillFxKind.KnightRush's count).
        public const int KrCrouch = 0, KrLeapOff = 1, KrMarkOn = 2, KrMarkOff = 3, KrDive = 4, KrHit = 5, KrFork = 6, KrTied = 7, KrMiss = 8,
                         KrLand = 9, KrHopOff = 10, KrBonk = 11, KrRear = 20, KrFree = 21, KrGained = 22, KrBob = 23, KrKicked = 24, KrSoon = 25,
                         KrWobble = 26, KrDrop = 27, KrWriggle = 28, KrOver = 29;

        // ---------------------------------------------------------------- F: the leap and the stomp

        const byte KrUpNote = 1, KrDiveNote = 2, KrHitNote = 4, KrFallNote = 8;

        Vector3 krFrom, krGoal, krLand;      // the hips at the take-off and over the landing; the landing on the floor
        bool krLandFloor, krPassing, krEarly;
        float krT, krFor = 0.82f, krFloorY, krPeak, krTurn = 0.5f, krRest;   // (its time in the air; the hips at the top of the leap, and when: 0..1)
        Vector3 krMark, krMarkTold, krDiveFrom, krDiveVel, krDiveAt;
        bool krMarkOk;
        float krMarkAt, krDiveT, krDiveFor, krDiveTop;
        // Off a flat enemy: in the hop (the leap may start in the air then), and how long the key stays ready.
        bool krHop;
        float krHopT, krChainLeft;
        int krChainSlot;

        /// <summary>In the air with its second press still to come (any PC; PawnRushSkillPrompts).</summary>
        public bool KrCanStomp => PlanSkill == PawnRushSkillIds.KnightLeap && planPhase == PlanPhase.Active && planNote == KrUpNote;
        /// <summary>In the leap or the swoop (the host's): it goes over the others, a bump with one is no fall.</summary>
        bool KrFlying => planPhase == PlanPhase.Active && activeSkill == PawnRushSkillIds.KnightLeap && (planNote & (KrUpNote | KrDiveNote)) != 0;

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
                    planDir = MoveOrAim();
                    planPoint = FeetPoint;
                    planPhase = PlanPhase.Windup;
                    if (krHop && !Grounded)
                    {
                        KrTakeOff(s);
                        break;
                    }
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrCrouch, KnightRushFeel.LeapCrouch);
                    break;
                case PlanPhase.Windup:
                    planTime += dt;
                    krEarly |= press;
                    if (planTime < KnightRushFeel.LeapCrouch) break;
                    planDir = MoveOrAim();
                    KrTakeOff(s);
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    if ((planNote & KrDiveNote) != 0) KrDiveStep(s, dt);
                    else if ((planNote & KrFallNote) != 0)
                    {
                        // Past a landing with no floor under it: it falls as anyone does.
                        if (Grounded || Climbing || rope != null || planTime > 5f) KrTouchDown(s, 0f);
                    }
                    else KrLeapStep(s, press, dt);
                    break;
                case PlanPhase.Recovery:
                    planTime += dt;
                    if (planTime < krRest) break;
                    if ((planNote & KrHitNote) != 0) KrHopAway(s);
                    else KrDone(s);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        /// <summary>Off the floor: the landing two squares ahead is settled now, on the floor as it goes there - up a slope or
        /// stairs, onto a block, off a ledge - and short of whatever stands higher than it goes.</summary>
        void KrTakeOff(PawnRushSkillParams s)
        {
            krHop = false;
            krFrom = bodies[0].position;
            krFloorY = SolidRay(krFrom, Vector3.down, 3f, out var under) ? under.point.y : FeetPoint.y;
            krWay[0] = new KrSpot { floor = true, at = new Vector3(krFrom.x, krFloorY, krFrom.z), normal = 1f };
            for (int i = KrWalk(krWay, planDir, KnightRushFeel.LeapReach, KrLeapParts); ; i--)
            {
                krLandFloor = krWay[i].floor && krWay[i].normal >= 0.5f;
                krLand = krWay[i].at;
                krGoal = krLand + Vector3.up * standHeight;
                KrTop(i);
                if (i <= 1 || KrWayClear()) break;
            }
            planPoint = krLand;
            krT = 0f;
            planTime = 0f;
            planPhase = PlanPhase.Active;
            planNote = KrUpNote;
            krMarkOk = false;
            krMarkAt = -1f;
            Face(planDir);
            KrPass(true);
            SkillDetail = Loc.T("공중에서 한 번 더 누르면 표시한 곳을 밟습니다");
            Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrLeapOff, krFor, krLand);
        }

        /// <summary>How high it goes over the floor found as far as <paramref name="parts"/>, and how long it takes: over the
        /// higher of its two ends, enough over any floor the mark may take from there - and under a roof only as high as there is
        /// room.</summary>
        void KrTop(int parts)
        {
            float ends = Mathf.Max(krFrom.y, krGoal.y);
            krPeak = ends + KnightRushFeel.LeapHigh;
            for (int turn = -90; turn <= 90; turn += 45)
                if (KrMarkFor(krLand, planDir, Quaternion.AngleAxis(turn, Vector3.up) * planDir, out var mark))
                    krPeak = Mathf.Max(krPeak, mark.y + standHeight + KnightRushFeel.LeapOver);
            for (int i = 0; i <= parts; i++)
                if (SolidRay(krWay[i].at + Vector3.up * 0.3f, Vector3.up, krPeak - krWay[i].at.y + 1f, out var roof))
                    krPeak = Mathf.Min(krPeak, roof.point.y - 1.3f);
            krPeak = Mathf.Max(krPeak, ends + 0.25f);
            // As a thrown thing's: the higher, the longer, each half by itself.
            float half = KnightRushFeel.LeapSeconds * 0.5f, usual = KnightRushFeel.LeapHigh;
            float up = half * Mathf.Sqrt(Mathf.Max(1f, (krPeak - krFrom.y) / usual)), down = half * Mathf.Sqrt(Mathf.Max(1f, (krPeak - krGoal.y) / usual));
            krFor = up + down;
            krTurn = up / krFor;
        }

        /// <summary>Where the leap has the hips at <paramref name="u"/> (0..1): straight across, up quickly, a hang at the top.</summary>
        Vector3 KrArc(float u)
        {
            Vector3 at = Vector3.Lerp(krFrom, krGoal, u);
            float away = u < krTurn ? 1f - u / krTurn : (u - krTurn) / (1f - krTurn);
            at.y = krPeak - (krPeak - (u < krTurn ? krFrom.y : krGoal.y)) * Mathf.Pow(Mathf.Clamp01(away), KnightRushFeel.LeapHang);
            return at;
        }

        /// <summary>Nothing upright stands in the leap's way (its hips' and its head's).</summary>
        bool KrWayClear()
        {
            Vector3 was = KrArc(0.08f);
            for (int i = 2; i <= 9; i++)
            {
                Vector3 at = KrArc(i / 10f), way = at - was;
                float d = way.magnitude;
                for (int h = 0; h < 2; h++)
                    if (SolidRay(was + Vector3.up * (h * 0.75f), way / d, d + 0.35f, out var hit) && Mathf.Abs(hit.normal.y) < 0.5f) return false;
                was = at;
            }
            return true;
        }

        // ---------------- the floor on its way, whatever height it is at

        const int KrLeapParts = 10, KrMarkParts = 5;
        const float KrStride = 1.1f;   // as high as it walks up in one part, or passes under or over without thinking of it (m)

        struct KrSpot
        {
            public bool floor;
            public Vector3 at;
            public float normal, crest;   // the floor's normal, up; the highest it has to go over on the way there
        }
        static readonly KrSpot[] krWay = new KrSpot[KrLeapParts + 1], krStep = new KrSpot[KrMarkParts + 1];

        /// <summary>The floor along a way from <paramref name="on"/>[0], <paramref name="parts"/> equal parts of
        /// <paramref name="far"/>: as one would walk it - up a step, a slope, stairs, under an arch, off a ledge - and where there
        /// is no way on, on top of what stands there, unless that is too high. How many parts there are before such a wall.</summary>
        int KrWalk(KrSpot[] on, Vector3 way, float far, int parts)
        {
            Vector3 start = on[0].at, was = start;
            float part = far / parts, highest = start.y + KnightRushFeel.MarkAbove, lowest = start.y - KnightRushFeel.MarkBelow;
            float crest = start.y;
            for (int i = 1; i <= parts; i++)
            {
                Vector3 at = start + way * (part * i);
                at.y = was.y;
                float room = SolidRay(was + Vector3.up * 0.3f, Vector3.up, KnightRushFeel.MarkAbove + 1f, out var roof) ? roof.point.y - 0.05f : float.MaxValue;
                bool open = false, floor = false;
                RaycastHit hit = default, face = default;
                for (int k = 0; k < 2 && !open; k++)
                {
                    float y = k == 0 ? Mathf.Min(was.y + KrStride, room) : highest + 0.05f;
                    if (k == 1 && (y > room || y <= was.y + KrStride)) break;
                    Vector3 from = new Vector3(was.x, y, was.z);
                    if (SolidRay(from, way, part + 0.05f, out var ahead))
                    {
                        face = ahead;
                        continue;
                    }
                    open = true;
                    floor = SolidRay(from + way * part, Vector3.down, y - lowest, out hit);
                    // (Over something, not onto it: as high as that is.)
                    if (k == 1 && !(floor && hit.point.y > was.y + KrStride))
                        crest = Mathf.Max(crest, SolidRay(new Vector3(face.point.x, y, face.point.z) + way * 0.06f, Vector3.down, y - was.y, out var top) ? top.point.y : y);
                }
                if (!open) return i - 1;
                if (floor)
                {
                    at = hit.point;
                    crest = Mathf.Max(crest, at.y);
                }
                on[i] = new KrSpot { floor = floor, at = at, normal = floor ? hit.normal.y : 0f, crest = crest };
                was = at;
            }
            return parts;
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

        void KrLeapStep(PawnRushSkillParams s, bool press, float dt)
        {
            krT += dt;
            float T = krFor, u = Mathf.Clamp01(krT / T), over = krTurn + 0.05f;
            krEarly |= press;
            KrAim(s);
            if (krEarly && krT >= KnightRushFeel.StompFrom)
            {
                krEarly = false;
                if (krMarkOk)
                {
                    KrSwoop(s);
                    return;
                }
                Fx(SkillFxKind.SkillFail, null, FeetPoint, planDir, (int)piece);   // (no floor there: the leap goes on)
            }
            // Over the top the others are there again: it comes down on whoever is under it.
            if (u >= over) KrPass(false);
            Vector3 hips = bodies[0].position;
            if (KrWallAhead(planDir))
            {
                KrBump(s);
                return;
            }
            // Down on something sooner than reckoned (a step, a slope, a head).
            if (u > over && krLandFloor && SolidRay(hips, Vector3.down, standHeight + 0.06f, out _))
            {
                KrTouchDown(s, Flat(krGoal - krFrom).magnitude / T);
                return;
            }
            if (u >= 1f)
            {
                if (krLandFloor) KrTouchDown(s, Flat(krGoal - krFrom).magnitude / T);
                else
                {
                    // No floor there: on it falls, as fast as it came.
                    Vector3 end = (KrArc(1f) - KrArc(0.96f)) / (0.04f * T);
                    EndFlight(end);
                    KrHideMark();
                    planNote = KrFallNote;
                    planTime = 0f;
                }
                return;
            }
            float nose = Mathf.Lerp(-26f, 22f, Mathf.SmoothStep(0f, 1f, u));
            Fly(KrArc(Mathf.Clamp01((krT + dt) / T)), Vector3.zero, nose, default, 1f / Mathf.Max(0.001f, dt));
        }

        // ---------------- the mark

        /// <summary>One square from the landing, on the side the keys say, against the leap's own way: none or ahead - straight on;
        /// up to square across - there; pulled back - the landing itself. (The keys go by the camera, so turning it swings the
        /// mark round.) Any PC: the player's own screen reckons it from its own keys.</summary>
        public static Vector3 KrStep(Vector3 leap, Vector3 keys)
        {
            leap = FlatDir(leap);
            keys.y = 0f;
            if (keys.sqrMagnitude < 0.04f) return leap * KnightRushFeel.StompStep;
            float a = Vector3.SignedAngle(leap, keys, Vector3.up);
            if (Mathf.Abs(a) > 115f) return Vector3.zero;
            return Quaternion.AngleAxis(Mathf.Clamp(a, -90f, 90f), Vector3.up) * leap * KnightRushFeel.StompStep;
        }

        /// <summary>The mark for these keys, on a floor one can stand on, at whatever height it goes on there: brought back toward
        /// the landing where there is a wall, a drop or a rook's wall in the way; false when there is no such floor at all.</summary>
        public bool KrMarkFor(Vector3 land, Vector3 leap, Vector3 keys, out Vector3 spot)
        {
            spot = land;
            var s = PawnRushSkills;
            if (s == null) return false;
            Vector3 step = KrStep(leap, keys);
            float far = step.magnitude;
            if (far > 0.01f)
            {
                Vector3 way = step / far;
                krStep[0] = new KrSpot { at = land };
                for (int i = KrWalk(krStep, way, far, KrMarkParts); i > 0; i--)
                {
                    var p = krStep[i];
                    if (!p.floor || p.normal < s.jyFloorNormal || p.crest > Mathf.Max(land.y, p.at.y) + KrStride || OnWall4(p.at) || JyDeadly(p.at)) continue;
                    // Far down only onto somebody (else it stays on the ledge); not right before a wall.
                    if (p.at.y < land.y - KnightRushFeel.MarkEdge && (i < KrMarkParts || !KrFoeAt(p.at))) continue;
                    if (SolidRay(p.at + Vector3.up * 0.7f, way, 0.45f, out var wall) && Mathf.Abs(wall.normal.y) < 0.5f) continue;
                    spot = p.at;
                    return true;
                }
            }
            if (!SolidRay(land + Vector3.up * 0.5f, Vector3.down, 1f, out var under) || under.normal.y < s.jyFloorNormal || OnWall4(under.point) || JyDeadly(under.point)) return false;
            spot = under.point;
            return true;
        }

        /// <summary>An enemy stands within the stomp's reach of that spot.</summary>
        bool KrFoeAt(Vector3 at)
        {
            foreach (var o in All)
                if (UltFoe(o) && Flat(o.bodies[0].position - at).magnitude <= KnightRushFeel.StompRadius && KrLevel(o, at.y)) return true;
            return false;
        }

        /// <summary>Its feet are near enough that height, over it or under it.</summary>
        static bool KrLevel(RagdollPawn o, float y)
        {
            float over = o.FeetPoint.y - y;
            return over <= KnightRushFeel.HitHigh && over >= -KnightRushFeel.HitLow;
        }

        void KrAim(PawnRushSkillParams s)
        {
            bool ok = KrMarkFor(krLand, planDir, skillMoveRaw, out var spot);
            if (ok != krMarkOk || (ok && (spot - krMarkTold).sqrMagnitude > 0.06f && Time.time >= krMarkAt + 0.06f))
            {
                krMarkAt = Time.time;
                krMarkTold = spot;
                Fx(SkillFxKind.KnightRush, null, ok ? spot : FeetPoint, planDir, ok ? KrMarkOn : KrMarkOff, KnightRushFeel.StompRadius, krLand);
            }
            krMarkOk = ok;
            if (ok) krMark = spot;
        }

        void KrHideMark()
        {
            if (krMarkOk) Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrMarkOff);
            krMarkOk = false;
        }

        // ---------------- the second press

        void KrSwoop(PawnRushSkillParams s)
        {
            planNote = KrDiveNote;
            planTarget = null;
            float T = krFor, u = Mathf.Clamp01(krT / T);
            krDiveFrom = bodies[0].position;
            krDiveVel = (KrArc(Mathf.Min(1f, u + 0.02f)) - KrArc(Mathf.Max(0f, u - 0.02f))) / (0.04f * T);
            krDiveAt = krMark;
            planPoint = krMark;
            krDiveT = 0f;
            Vector3 there = krMark + Vector3.up * standHeight - krDiveFrom;
            // Under an arch or a gallery it keeps as low as that asks.
            krDiveTop = float.MaxValue;
            for (int i = 1; i <= 4; i++)
                if (SolidRay(krDiveFrom + there * (i * 0.25f), Vector3.up, 3f, out var roof)) krDiveTop = Mathf.Min(krDiveTop, roof.point.y - 1.15f);
            krDiveFor = Mathf.Clamp(there.magnitude / KnightRushFeel.StompSpeed, KnightRushFeel.StompMin, KnightRushFeel.StompMax + 0.035f * Mathf.Max(0f, Mathf.Abs(there.y) - 2f));
            KrPass(true);
            SkillDetail = Loc.T("밟기!");
            Fx(SkillFxKind.KnightRush, null, krDiveFrom, FlatDir(krMark - krDiveFrom, planDir), KrDive, krDiveFor, krMark);
        }

        /// <summary>The swoop: off the leap's own way in a bend, down onto the mark from above - onto the head of the one there.</summary>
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
                float r = KnightRushFeel.StompRadius;
                if (victim != null && (!InSight4(victim) || (bodies[0].position - goal).sqrMagnitude > r * r)) victim = null;
                KrStomp(s, victim);
                return;
            }
            // (A wall just behind the mark is not in its way.)
            Vector3 left = Flat(goal - bodies[0].position);
            if (KrWallAhead(FlatDir(left, planDir), Mathf.Min(0.42f, left.magnitude + 0.05f)))
            {
                KrBump(s);
                return;
            }
            float next = Mathf.Clamp01((krDiveT + dt) / Mathf.Max(0.05f, krDiveFor));
            next = Mathf.Lerp(next, next * next, 0.45f);   // (faster and faster)
            Vector3 b = krDiveFrom + Vector3.ClampMagnitude(krDiveVel, 7f) * (krDiveFor * 0.45f) + Vector3.up * 0.2f, c = goal + Vector3.up * 1f;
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
            float best = KnightRushFeel.StompRadius;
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
            KrStop();
            planTime = 0f;
            planPhase = PlanPhase.Recovery;
            bool flatBefore = e != null && e.CurrentCc == Cc4.Flat;
            if (e == null || !e.GiveCc(Cc4.Flat, s.flatSeconds, this))
            {
                planNote = 0;
                krRest = KnightRushFeel.MissStumble;
                SkillDetail = Loc.T(e == null ? "밟은 적이 없습니다" : "밟기가 통하지 않습니다");
                Fx(SkillFxKind.KnightRush, e, krDiveAt, dir, KrMiss, krRest);
                return;
            }
            planNote = KrHitNote;
            krRest = KnightRushFeel.HitPause;
            e.HoldFlatTop();   // (a floor under the hooves in this very step)
            var head = e.bodies[(int)BodyId.Head];
            var cap = head.GetComponent<Collider>();
            Vector3 hitAt = new Vector3(head.position.x, cap != null ? cap.bounds.max.y : head.position.y + 0.12f, head.position.z);
            Fx(SkillFxKind.KnightRush, e, hitAt, dir, KrHit);
            FeelHit(e, hitAt, dir, FeelHard);
            SkillDetail = Loc.F("{0} 납작!", e.DisplayName);
            // The fork: the others near it, their ankles shackled.
            Vector3 ground = e.FeetPoint;
            int tied = 0;
            foreach (var o in All)
            {
                if (o == e || !UltFoe(o)) continue;
                if (Flat(o.bodies[0].position - ground).magnitude > KnightRushFeel.ForkRange || !KrLevel(o, ground.y) || !InSightBody4(o)) continue;
                if (!o.GiveCc(Cc4.BoundRoot, KnightRushFeel.ForkBind, this, o.bodies[0].position)) continue;
                tied++;
                Fx(SkillFxKind.KnightRush, o, o.FeetPoint, FlatDir(o.bodies[0].position - ground), KrTied, KnightRushFeel.ForkBind);
            }
            if (tied > 0) Fx(SkillFxKind.KnightRush, null, ground, dir, KrFork, KnightRushFeel.ForkRange, new Vector3(tied, 0f, 0f));
            KrGain((flatBefore ? KnightRushFeel.GainAgain : KnightRushFeel.GainStomp) + tied * KnightRushFeel.GainFork, e);
        }

        /// <summary>Off the flat one again, the way the keys say; the key is ready for another leap.</summary>
        void KrHopAway(PawnRushSkillParams s)
        {
            Vector3 way = Flat(skillMoveRaw);
            way = way.sqrMagnitude > 0.04f ? way.normalized : planDir;
            int slot = cdSlot;
            EndPlanSkill();
            KeepSkillLandingSafe(1f);
            Launch(way * KnightRushFeel.HopAcross + Vector3.up * KnightRushFeel.HopUp);
            Face(way);
            krHop = true;
            krHopT = 0f;
            krChainSlot = slot;
            krChainLeft = KnightRushFeel.ChainSeconds;
            Fx(SkillFxKind.KnightRush, null, FeetPoint, way, KrHopOff, KnightRushFeel.ChainSeconds);
        }

        // ---------------- how it comes to the floor

        void KrTouchDown(PawnRushSkillParams s, float speed)
        {
            Vector3 keys = Flat(skillMoveRaw), run = Vector3.zero;
            if (speed > 0f)
            {
                // On at a run if the keys say so, else it stops in a step.
                float along = keys.sqrMagnitude > 0.04f ? Mathf.Max(0f, Vector3.Dot(keys.normalized, planDir)) : 0f;
                run = planDir * Mathf.Min(speed, Mathf.Lerp(0.8f, TopSpeed, along));
            }
            if (flight) EndFlight(run);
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
            EndPlanSkill();
            if (!RageNow) StartCooldown(SetFourCooldown(PawnRushSkillIds.KnightLeap, s));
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
        int krRageSlot;
        bool krKickKey, krGrabWas, krWarned;
        readonly HashSet<RagdollPawn> krOverSeen = new HashSet<RagdollPawn>();

        /// <summary>The reins are off (the host's).</summary>
        bool RageNow => krStage == KrStage.On;
        /// <summary>Its strength is gone: staggering, or flat out (the host's).</summary>
        bool KrSpent4 => krStage == KrStage.Wobble || krStage == KrStage.Spent;
        float KrMoveScale => krStage == KrStage.On ? KnightRushFeel.RageRun : krStage == KrStage.Wobble ? 0.35f : 1f;
        float KrJumpScale => krStage == KrStage.On ? KnightRushFeel.RageJump : 1f;
        float KrPushScale => krStage == KrStage.Spent ? KnightRushFeel.SpentPush : 1f;
        float KrStaminaCost => krStage == KrStage.On ? KnightRushFeel.RageStamina : 1f;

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
                    krStageT = krOnFor = krKickWait = 0f;
                    krKickT = -1f;
                    krKickKey = krWarned = false;
                    krLeft = KnightRushFeel.RageSeconds;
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
            if (krPassing && !leaping) KrPass(false);   // (cut short in the air: a hit, the water)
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
                    for (int k = 0; k < slotCd.Length; k++)
                        if (slotCd[k] > 0f && PawnRushSkillIds.BaseOf(SlotSkill(k)) == PawnRushSkillIds.KnightLeap) slotCd[k] = 0f;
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
                    if (krStageT < KnightRushFeel.WobbleSeconds) break;
                    krStage = KrStage.Spent;
                    krStageT = krCrawl = 0f;
                    KrEmpty();
                    Knockdown("기력 소진", KnightRushFeel.SpentSeconds);
                    if (State == PawnState.Active) GoLimp(false);   // (a guard on it caught the fall: this one is its own)
                    KrCooldown(krRageSlot, PawnRushSkillIds.KnightRage, s);
                    Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrDrop, KnightRushFeel.SpentSeconds);
                    break;
                case KrStage.Spent:
                    KrEmpty();
                    // (Helped up by a teammate, or stood up by the game: over.)
                    if (State != PawnState.Ragdoll)
                    {
                        KrRageOver(s);
                        break;
                    }
                    if (krStageT >= KnightRushFeel.SpentSeconds)
                    {
                        StandUp();
                        KrRageOver(s);
                        break;
                    }
                    knockdownHold = Mathf.Max(knockdownHold, KnightRushFeel.SpentSeconds);
                    knockdownLying = 0f;
                    KrWriggleStep(dt);
                    break;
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
            krStage = KrStage.None;
            krKickT = -1f;
            if (early && s != null) KrCooldown(krRageSlot, PawnRushSkillIds.KnightRage, s);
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
            bodies[(int)BodyId.Hips].linearVelocity += Vector3.up * 1.2f;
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
                // Its body goes where the leap takes it; the move keys only point (skillMoveRaw).
                bool falling = planPhase == PlanPhase.Active && (planNote & KrFallNote) != 0;
                input.jump = input.shove = input.shoveHeld = false;
                if (!falling)
                {
                    if (planPhase != PlanPhase.Windup) input.move = Vector3.zero;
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
            if (krPassing) KrPass(false);
            krMarkOk = krHop = krEarly = false;
            krChainLeft = 0f;
            krKickT = -1f;
            if (krStage != KrStage.None && !NetworkPuppet) Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrOver);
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

        /// <summary>The move keys of the player at this PC on its own piece, which the host runs (the links, with ViewAim): the
        /// leap's mark follows them at once instead of a round trip later.</summary>
        public void ViewMove(Vector3 move) => viewMove = move;
        Vector3 viewMove;
        /// <summary>The move keys as this PC knows them.</summary>
        public Vector3 KrKeys => NetworkPuppet ? viewMove : skillMoveRaw;

        /// <summary>The reins are off (any PC); how long is left (s) and how much of the most it can hold (0..1). (Its end may
        /// never be told - the host changed - so its time runs out by itself; a leap under way outlasts it a little.)</summary>
        public bool RageSeen => krSeen.stage == 1 && Time.time < krSeen.until + 2.5f;
        public float RageLeft => krSeen.stage == 1 ? Mathf.Max(0f, krSeen.until - Time.time) : 0f;
        public float RageShare => Mathf.Clamp01(RageLeft / Mathf.Max(1f, KnightRushFeel.RageSeconds));
        /// <summary>Its strength gone (any PC): staggering or flat out, and how long still.</summary>
        public bool SpentSeen => krSeen.stage >= 2 && Time.time < krSeen.until + 1f;
        public bool SpentDown => krSeen.stage == 3 && Time.time < krSeen.until + 1f;
        public float SpentLeft => krSeen.stage == 3 ? Mathf.Max(0f, krSeen.until - Time.time) : 0f;
        /// <summary>The seconds last won and how long ago (any PC; the screen's "+2").</summary>
        public float RageGain => krSeen.gain;
        public float RageGainAgo => krSeen.gainAt > 0f ? Time.time - krSeen.gainAt : 99f;
        /// <summary>Its horseshoe is on the floor, or it is on the way down to it (any PC), and where. (No longer than a leap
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
            switch (e.count)
            {
                case KrMarkOn:
                    p.krMarkSeenUntil = Time.time + KnightRushFeel.LeapSeconds + 1.2f;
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
