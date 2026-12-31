using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The numbers of the knight's two skills of R1253 (RagdollPawn.KnightRush.cs, RagdollPawn.KnightDance.cs), by hand: starting
    /// numbers of Claude's, none confirmed by the user but the seconds of the dance and of what comes after it. F is weak and low
    /// since dy 2026-12-31 13:46 ("그냥 f스킬만 쓸때도 너무 사기인거 같고, 저렇게 높이 움직이도록 할 필요는 없었어").
    /// </summary>
    public static class KnightRushFeel
    {
        // ---------------- F, 뜀틀 콱!
        /// <summary>Whom it can vault over: an enemy so near (m: two steps), so far off the way it looks or faces (degrees; right beside
        /// it the wider one), his feet so much higher and so much lower than its own (m), his head no higher than that (m).</summary>
        public static float VaultReach = 2.3f, VaultCone = 50f, VaultBeside = 1.1f, VaultBesideCone = 100f, VaultUp = 1.2f, VaultDown = 1.6f, VaultTall = 2.4f;
        /// <summary>The run-up to him (m/s), how long it takes at least and at most (s), how much it gathers speed (1 = none); the hands
        /// on his head (s), its hips so far over and behind the head as they touch it (m), so far down with it as it is pressed into him
        /// (m, and how much of his height that is); he staggers so long (s).</summary>
        public static float VaultSpeed = 10.5f, VaultMin = 0.14f, VaultMax = 0.3f, VaultGather = 1.35f, VaultPlant = 0.13f, VaultOver = 0.3f, VaultBack = 0.36f, VaultDip = 0.3f, VaultPress = 0.28f, VaultStagger = 0.4f;
        /// <summary>Off his head: its hips so high over standing on his floor (m: twice his height), how long that takes (s), how long it
        /// hangs up there (s) and sinks meanwhile (m); then it falls as anyone does, past him and not onto his head (m/s). The move keys
        /// carry it (m/s, m/s²).</summary>
        public static float LeapHigh = 1.95f, LeapRise = 0.34f, LeapHang = 0.2f, LeapSink = 0.1f, LeapSteer = 3.4f, LeapTurn = 20f, LeapOn = 1.8f, LeapPast = 2.4f;
        /// <summary>The key again, from so long after the take-off (s): down onto the nearest enemy this near under it (m), where the
        /// move keys point rather (m), who stands no more than this over or under the floor it vaulted from (m).</summary>
        public static float StompFrom = 0.12f, StompReach = 1.8f, StompKeys = 0.6f, StompAbove = 1.1f, StompBelow = 7f;
        /// <summary>In the air its own player's camera looks down so much more (degrees; the aim does not change by it) and stands so much
        /// farther back (times): whoever is under it is in the picture.</summary>
        public static float ViewTilt = 9f, ViewBack = 1.06f;
        /// <summary>An enemy counts as in the stomp, its shock or the kick up to this much higher and this much lower (m).</summary>
        public static float HitHigh = 1.6f, HitLow = 1.6f;
        /// <summary>The way down: its speed (m/s) and the shortest and longest it takes (s; longer far down). It goes after him as he
        /// moves (m/s: faster than a run, slower than a dive), and who is this near where it comes down goes flat (m).</summary>
        public static float StompSpeed = 12f, StompMin = 0.18f, StompMax = 0.36f, StompTrack = 4.5f, StompRadius = 0.85f;
        /// <summary>He lies flat so long at most (s; the jump key five times: sooner).</summary>
        public static float FlatSeconds = 4f;
        /// <summary>A stomp on a head sends a shock over the floor: how far (m), how fast (m/s), how long it stiffens whom it
        /// reaches (s; the user: "되게 짧은 시간"), how it lifts them off their feet (m/s).</summary>
        public static float ShockReach = 2f, ShockSpeed = 11f, ShockStiff = 0.35f, ShockHop = 1.4f;
        /// <summary>After a hit: on the flat one a moment (s), then a hop off it (up and across, m/s).</summary>
        public static float HitPause = 0.09f, HopUp = 3.2f, HopAcross = 1.8f, HopBack = 1.7f, HopAside = 42f;
        /// <summary>F's own cooldown (s), and what of it a vault without a stomp costs (times).</summary>
        public static float Cooldown = 10f, FeintCooldown = 0.6f;

        // ---------------- E, 나이트댄스: nearly caught, and gone again
        /// <summary>Up on its hind legs first (s); then so long (s, the user's), a hit never bringing the time left over that, nor the
        /// whole of it over <see cref="RageWhole"/> (s).</summary>
        public static float RageRear = 0.4f, RageSeconds = 15f, RageWhole = 25f;
        /// <summary>Meanwhile: the run, the jump's speed, what stamina costs (times); its camera stands so much farther back (times).</summary>
        public static float RageRun = 1.3f, RageJump = 1.18f, RageStamina = 0.25f, RageCamera = 1.06f;
        /// <summary>Its feet: how hard it starts, stops dead with no key held, and turns right round (m/s²; anyone else's body does about
        /// 20). In the air: how hard it turns with the keys and how hard it stops without one (m/s²; anyone else about 9 and 10). With
        /// another piece against it only so much of that (times); how much faster its body faces round at speed (times).</summary>
        public static float NimbleGo = 46f, NimbleStop = 52f, NimbleTurn = 58f, NimbleAir = 40f, NimbleAirStop = 6f, NimbleTouch = 0.35f, NimbleFace = 4f;

        /// <summary>F meanwhile, a hop off a head, no cooldown: an enemy's head so near from the floor and from the air (m), within so many
        /// degrees of the keys (on any side when he is nearer than <see cref="HopBeside"/>, m), no higher over its feet and no deeper under
        /// them than that (m: from the floor; from the air). A press waits so long for one to come near (s); a press for nobody costs so
        /// long (s).</summary>
        public static float HopReach = 2.6f, HopAirReach = 2.1f, HopCone = 70f, HopBeside = 1f, HopUpTo = 2.2f, HopDownTo = 1.2f, HopAirUpTo = 1.15f, HopAirDownTo = 3f, HopKeep = 0.12f, HopMiss = 0.3f;
        /// <summary>The way to it (m/s, s at least and at most); on it, hands or hooves (s), so far down with it (m), its hooves over the
        /// head's middle within this he is trodden (m).</summary>
        public static float HopSpeed = 11f, HopMin = 0.1f, HopMax = 0.26f, HopPlant = 0.075f, HopTread = 0.075f, HopDip = 0.27f;
        /// <summary>Off it: up off its hands and off its hooves (m/s), along the keys and with none held (m/s). For so long the keys do not
        /// take that back (s), and it slips past everyone's bodies (s). The next one so long after it (s), never the same head sooner than
        /// that (s).</summary>
        public static float HopRise = 4.7f, HopTreadRise = 5f, HopOn = 4.6f, HopStill = 1.8f, HopCarry = 0.1f, HopThrough = 0.3f, HopAgain = 0.1f, HopSame = 0.6f;
        /// <summary>Whose head its hands were on staggers so long (s); trodden by its hooves he is flat so long (s; no shock).</summary>
        public static float HopStagger = 0.45f, HopFlat = 1.6f;
        /// <summary>The heads of one flurry count on as long as no more than this lies between two (s).</summary>
        public static float ChainKeep = 1.6f;

        /// <summary>The left click meanwhile: off a wall. One so near (m, on whichever side), in the air or right before it on the floor; its
        /// hind legs on it (s), out from it and up (m/s), so far aside with the keys (degrees). The same wall once, so many in all, until
        /// the floor or a head is under it again.</summary>
        public static float WallReach = 0.95f, WallPlant = 0.09f, WallOut = 5.2f, WallUp = 5.4f, WallAside = 55f, WallCarry = 0.2f, WallKeep = 0.14f;
        public static int WallMost = 3;

        /// <summary>Seconds a success brings: an enemy trodden, one kicked, one whose lunge has only just missed it.</summary>
        public static float GainStomp = 1.5f, GainHop = 1f, GainKick = 1f, GainDodge = 1f;
        /// <summary>A narrow escape: he dived or reached for it from so near (m) and pointing so near at it (degrees), and so long after
        /// that (s) it is still free; the same one again only after a while (s).</summary>
        public static float DodgeNear = 1.7f, DodgeCone = 50f, DodgeWait = 0.42f, DodgeAgain = 2.5f;
        /// <summary>The back kick on the right click: its bob (s), its reach (m) and fan (degrees) behind, how far and how high it
        /// throws (m), the wait after it (s).</summary>
        public static float KickBobTime = 0.1f, KickReach = 1.9f, KickCone = 100f, KickThrow = 1.6f, KickThrowUp = 0.6f, KickWait = 1.1f;
        /// <summary>The last seconds everyone sees coming (s); the legs give (s); flat out (s); the skill's cooldown from then (s).</summary>
        public static float LastSeconds = 3f, WobbleSeconds = 0.7f, SpentSeconds = 5f, RageCooldown = 30f;
        /// <summary>Flat out it can only wriggle: a push along the move keys (m/s), each so long (s); pushes take it farther (times).</summary>
        public static float CrawlPush = 0.75f, CrawlEvery = 0.95f, SpentPush = 1.25f, SpentWeight = 9f, ReelTurn = 330f;
    }

    /// <summary>
    /// The knight's F and E, the first two of R1253 brought to life. F as dy asked on 2026-12-31 10:47 ("더 쉽고 초보자들도 쓸수있지만
    /// 적이 앞에있어야 뜀뜰처럼 짚고 높게 도약할수 있고 다시 f키를 누르면 밟을 수 있는걸로"), weaker and lower since 13:46; E on dy's words of
    /// 13:46 ("이동속도, 점프력, 스테미나 양 등이 버프되고, 거기에 더해 f스킬을 쿨타임이나 발동조건을 대폭 완화시켜 실력이 좋은 유저는 적들
    /// 위를 막 폴짝폴짝 … 좌클릭 우클릭도 공중 벽차기랑 뒷발차기 … 급제동이나 급가속, 공중 방향전환 등도 더 좋게 … 적들한테 붙잡힐듯
    /// 말듯 피하면서 농락하는 … 공중을 날라다니는 컨셉은 아니야"). A light prototype. Host side; every PC draws them from one kind of
    /// moment (SkillFxKind.KnightRush, PawnRushSkillFx.KnightRush.cs and KnightDance.cs).
    ///
    ///   뜀틀 콱!         an enemy two steps before it: both hands on his head, legs apart, and off it, twice his height up; he
    ///   (KnightLeap, F)  staggers under it. The key again: down onto the one right under it by itself, no aiming - he goes flat
    ///                    (납작이) and a small shock runs over the floor. Not pressed: it comes down on its feet. Nobody before it: the
    ///                    key does nothing and costs nothing.
    ///   나이트댄스        for a while it runs faster, jumps higher, hardly tires, starts, stops and turns in an instant, on the floor
    ///   (KnightRage, E)  and in the air (RagdollPawn.KnightDance.cs). F has no cooldown and asks little: any head near it, from the
    ///                    floor or in the air, and it hops off that one - on to the next if its player is quick. The left click kicks it
    ///                    off a wall, the right click kicks behind it. Each hit, and each lunge that only just misses it, brings a
    ///                    little more time. When the time is up it staggers and drops flat out: no key but a wriggle, and an enemy who
    ///                    has it by a leg drags it wherever he likes. A fall meanwhile stops nothing: the time runs on.
    ///
    /// Both of F's run on the plan skills' phases (RagdollPawn.SkillPlans.cs), so one skill at a time and the slot's cooldown are
    /// theirs. The dance is a state of its own once it has begun. Not seen in Unity yet.
    /// </summary>
    public partial class RagdollPawn
    {
        // The moments (SkillFxKind.KnightRush's count).
        public const int KrLeapOff = 1, KrMarkOn = 2, KrMarkOff = 3, KrDive = 4, KrHit = 5, KrShock = 6, KrStiff = 7, KrThud = 8,
                         KrLand = 9, KrHopOff = 10, KrBonk = 11, KrRear = 20, KrFree = 21, KrGained = 22, KrBob = 23, KrKicked = 24, KrSoon = 25,
                         KrWobble = 26, KrDrop = 27, KrWriggle = 28, KrOver = 29, KvRun = 30, KvPlant = 31;

        // ---------------------------------------------------------------- F: the vault and the stomp

        const byte KrUpNote = 1, KrDiveNote = 2, KrHitNote = 4, KrFallNote = 8, KvRunNote = 16, KvPlantNote = 32, KdNote = 64;

        Vector3 krVel, krDrift, krPast;      // how it is carried up there; the way the floor he stood on was moving; past him, at the end
        bool krPassing, krEarly, krFeint, krOver;
        float krT, krFromY, krFloorY, krPeak, krRise = 0.42f, krHang = 0.7f, krSink = 0.4f, krRest;
        RagdollPawn krOver4, krPrey, krPreyTold;   // whom it vaulted over; whom the next press would get, and whom the screens were told
        Vector3 krDiveFrom, krDiveVel, krDiveAt;
        float krDiveT, krDiveFor, krDiveTop;
        // The shock on its way over the floor: whom it reaches, and when (s from now).
        readonly List<(RagdollPawn who, float wait, Vector3 way)> krShocked = new List<(RagdollPawn, float, Vector3)>();

        /// <summary>In the air with its second press still to come (any PC; PawnRushSkillPrompts).</summary>
        public bool KrCanStomp => PlanSkill == PawnRushSkillIds.KnightLeap && planPhase == PlanPhase.Active && (planNote & KrUpNote) != 0 && (planNote & KdNote) == 0;
        /// <summary>Up in the vault, the stomp or on the flat one's head (any PC): its player's camera looks down on it all.</summary>
        public bool KrAloft => PlanSkill == PawnRushSkillIds.KnightLeap && (planNote & KdNote) == 0
            && (planPhase == PlanPhase.Active && planNote != KrFallNote || planPhase == PlanPhase.Recovery && (planNote & KrHitNote) != 0);
        /// <summary>In the vault, the stomp, a hop or just off one (the host's): it goes past the others, a bump with one is no fall.</summary>
        bool KrFlying => krPassing && (kdThrough > 0f || planPhase != PlanPhase.None && activeSkill == PawnRushSkillIds.KnightLeap);

        void UpdateKnightLeap(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase == PlanPhase.None)
            {
                if (RageNow) KdRest(press, dt);
                else if (press && CanStartSkill(true)) KvStart();
                return;
            }
            if ((planNote & KdNote) != 0)
            {
                KdRun(press, dt);
                return;
            }
            planTime += dt;
            switch (planPhase)
            {
                case PlanPhase.Windup:
                    krEarly |= press;
                    KvRunStep(dt);
                    break;
                case PlanPhase.Active:
                    if ((planNote & KrDiveNote) != 0) KrDiveStep(s, dt);
                    else if ((planNote & KrUpNote) != 0) KrLeapStep(press, dt);
                    else if (Grounded || Climbing || rope != null || planTime > 5f) KrTouchDown();   // (off a wall it bumped into, or off nobody after all)
                    break;
                case PlanPhase.Recovery:
                    if (planTime < krRest) break;
                    if ((planNote & KrHitNote) != 0) KrHopAway(s);
                    else KrDone(s);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        /// <summary>The top of its head (m).</summary>
        static float KrTopOf(RagdollPawn o)
        {
            var head = o.bodies[(int)BodyId.Head];
            var cap = head.GetComponent<Collider>();
            return cap != null ? cap.bounds.max.y : head.position.y + 0.12f;
        }

        /// <summary>The enemy before it whom F would vault over, looking along <paramref name="look"/>, or null (any PC: its own player's
        /// screen marks him).</summary>
        public RagdollPawn KvAhead(Vector3 look)
        {
            RagdollPawn best = null;
            float bestScore = float.MaxValue;
            Vector3 hips = bodies[0].position, face = FlatDir(facing), at = FeetPoint;
            look = FlatDir(look, face);
            foreach (var o in All)
            {
                if (!UltFoe(o) || o.CurrentCc == Cc4.Flat) continue;
                Vector3 to = Flat(o.bodies[0].position - hips);
                float far = to.magnitude, over = o.FeetPoint.y - at.y;
                if (far > KnightRushFeel.VaultReach || over > KnightRushFeel.VaultUp || over < -KnightRushFeel.VaultDown) continue;
                float off = far > 0.05f ? Mathf.Min(Vector3.Angle(to, look), Vector3.Angle(to, face)) : 0f;
                if (off > (far < KnightRushFeel.VaultBeside ? KnightRushFeel.VaultBesideCone : KnightRushFeel.VaultCone)) continue;
                float score = far + off / 30f;
                if (score >= bestScore || KrTopOf(o) - at.y > KnightRushFeel.VaultTall || !KrWayTo(hips, KvHands(o, FlatDir(to, face)), out _)) continue;
                bestScore = score;
                best = o;
            }
            return best;
        }

        /// <summary>Where its hips are with both hands on his head, coming along <paramref name="way"/>: behind it and a little over it.</summary>
        static Vector3 KvHands(RagdollPawn e, Vector3 way)
        {
            Vector3 head = e.bodies[(int)BodyId.Head].position;
            return new Vector3(head.x, KrTopOf(e) + KnightRushFeel.VaultOver, head.z) - way * KnightRushFeel.VaultBack;
        }

        /// <summary>Whether it gets from here to a spot at his head: straight, or else up and <paramref name="over"/> what lies between -
        /// the edge he stands on, the one it stands on, a low wall. A wall higher than both, or a roof, is in the way.</summary>
        bool KrWayTo(Vector3 from, Vector3 goal, out bool over)
        {
            Vector3 feet = Vector3.down * 0.38f;
            over = !Free(from, goal) || !Free(from + feet, goal + feet);
            if (!over) return true;
            float high = Mathf.Max(from.y, goal.y) + 0.45f;
            Vector3 a = new Vector3(from.x, high, from.z), b = new Vector3(goal.x, high, goal.z);
            return Free(from, a) && Free(a, b) && Free(b, goal);
            bool Free(Vector3 p, Vector3 q) => (q - p).sqrMagnitude < 0.0025f || !SolidRay(p, (q - p).normalized, (q - p).magnitude, out _);
        }

        /// <summary>The bow from one spot to another at <paramref name="u"/> (0..1) of the way; <paramref name="over"/> an edge it goes up
        /// first and far enough out.</summary>
        static Vector3 KrBow(Vector3 from, Vector3 b, Vector3 c, Vector3 goal, bool over, float u)
        {
            if (over)
            {
                Vector3 flat = Flat(goal - from), way = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.zero;
                float high = Mathf.Max(from.y, goal.y) + 0.9f, down = Mathf.Max(0f, from.y - goal.y);
                b = from + flat * (down > 0.3f ? 0.45f : 0.1f);
                b.y = high;
                c = goal - way * Mathf.Min(down > 0.3f ? 0.3f : 0.6f, flat.magnitude * 0.3f) + Vector3.up * (0.45f + 0.5f * down);
            }
            float v = 1f - u;
            return from * (v * v * v) + b * (3f * v * v * u) + c * (3f * v * u * u) + goal * (u * u * u);
        }

        void KvStart()
        {
            var e = KvAhead(AimFlat());
            if (e == null)
            {
                SkipNoTarget4("뜀틀 콱!");
                SkillDetail = Loc.T("앞에 적이 있어야 짚고 뜁니다");
                return;
            }
            SkillUses++;
            krEarly = false;
            krFeint = true;
            krPrey = krPreyTold = null;
            planTarget = e;
            planTime = 0f;
            planPoint = FeetPoint;
            planPhase = PlanPhase.Windup;
            planNote = KvRunNote;
            krDiveFrom = bodies[0].position;
            krDiveVel = Vector3.ClampMagnitude(bodies[0].linearVelocity, 5f);
            planDir = FlatDir(e.bodies[0].position - krDiveFrom, AimFlat());
            Vector3 hands = KvHands(e, planDir);
            KrWayTo(krDiveFrom, hands, out krOver);
            krDiveFor = Mathf.Clamp(((hands - krDiveFrom).magnitude + (krOver ? 1f : 0f)) / KnightRushFeel.VaultSpeed, KnightRushFeel.VaultMin, KnightRushFeel.VaultMax);
            KrPass(true);
            Face(planDir);
            SkillDetail = Loc.F("{0} 짚고 뛰기!", e.DisplayName);
            Fx(SkillFxKind.KnightRush, e, FeetPoint, planDir, KvRun, krDiveFor);
        }

        /// <summary>The run-up to him, a leap at the end of it, then the moment both hands are on his head.</summary>
        void KvRunStep(float dt)
        {
            var e = planTarget;
            Vector3 hips = bodies[0].position;
            float gain = 1f / Mathf.Max(0.001f, dt);
            if (e == null || !UltFoe(e))
            {
                KvLost();
                return;
            }
            if ((planNote & KvPlantNote) != 0)
            {
                // (Over him with the hands still on it, the legs going past him on both sides.)
                float over = Mathf.Clamp01(planTime / KnightRushFeel.VaultPlant);
                Fly(KvHands(e, planDir) + planDir * (KnightRushFeel.VaultBack * 0.8f * over) + Vector3.down * (KnightRushFeel.VaultDip * KvDip(over)), Vector3.zero, 0f, default, gain);
                if (planTime >= KnightRushFeel.VaultPlant) KrTakeOff(e);
                return;
            }
            Vector3 way = Flat(e.bodies[0].position - krDiveFrom);
            if (way.sqrMagnitude > 0.09f) planDir = way.normalized;   // (he moves on meanwhile)
            Face(planDir);
            Vector3 goal = KvHands(e, planDir), left = Flat(goal - hips);
            if (planTime >= krDiveFor)
            {
                // (Something solid held it up on the way.)
                if ((hips - goal).sqrMagnitude > 1.2f)
                {
                    KvLost();
                    return;
                }
                planNote = KvPlantNote;
                planTime = 0f;
                e.Stagger(KnightRushFeel.VaultStagger);
                if (e.Grounded) e.AddVelocity(planDir * 0.7f - Flat(e.bodies[0].linearVelocity) * 0.7f);
                Vector3 top = e.bodies[(int)BodyId.Head].position;
                top.y = KrTopOf(e);
                Fx(SkillFxKind.KnightRush, e, top, planDir, KvPlant, KnightRushFeel.VaultPlant);
                Fly(goal, Vector3.zero, 0f, default, gain);
                return;
            }
            if (!krOver && left.sqrMagnitude > 0.04f && KrWallAhead(FlatDir(left, planDir), Mathf.Min(0.42f, left.magnitude + 0.05f)))
            {
                KrBump();
                return;
            }
            // Low over the floor and faster and faster, then up at him, the hands coming down on his head.
            float u = Mathf.Pow(Mathf.Clamp01((planTime + dt) / krDiveFor), KnightRushFeel.VaultGather);
            Vector3 b = krDiveFrom + Flat(goal - krDiveFrom) * 0.45f + Vector3.up * (0.1f + 0.35f * Mathf.Max(0f, krDiveVel.y * 0.1f)),
                    c = goal - planDir * Mathf.Min(0.85f, Flat(goal - krDiveFrom).magnitude * 0.35f) + Vector3.up * 0.22f;
            b.y = Mathf.Max(b.y, Mathf.Lerp(krDiveFrom.y, goal.y, 0.15f));
            Fly(KrBow(krDiveFrom, b, c, goal, krOver, u), Vector3.zero, 0f, default, gain);
        }

        /// <summary>How deep his head is pressed <paramref name="u"/> (0..1) of the time its hands are on it: down at once, then a moment
        /// at the bottom like a spring (its own way down and the look of him go by this).</summary>
        public static float KvDip(float u) => 1f - Mathf.Pow(1f - Mathf.Clamp01(u / 0.62f), 2f);

        /// <summary>Nobody to put its hands on after all: it comes down where it is.</summary>
        void KvLost()
        {
            KrStop();
            AddVelocity(planDir * 1.5f);
            planPhase = PlanPhase.Active;
            planNote = KrFallNote;
            planTime = 0f;
        }

        /// <summary>Off his head, high up: as high as it goes, or as there is room under a roof.</summary>
        void KrTakeOff(RagdollPawn over)
        {
            Vector3 from = bodies[0].position;
            krFromY = from.y;
            krOver4 = over;
            krDrift = over.Grounded ? over.carryVel : Vector3.zero;
            krFloorY = over.FeetPoint.y;
            krPeak = Mathf.Max(krFloorY + standHeight + KnightRushFeel.LeapHigh, from.y + 0.4f);
            for (int i = 0; i < 5; i++)
            {
                Vector3 off = i == 0 ? Vector3.zero : Quaternion.AngleAxis(i * 90f, Vector3.up) * Vector3.forward * 0.3f;
                if (SolidRay(from + off + Vector3.up * 0.2f, Vector3.up, krPeak - from.y + 1.2f, out var roof)) krPeak = Mathf.Min(krPeak, roof.point.y - 1.25f);
            }
            krPeak = Mathf.Max(krPeak, from.y + 0.2f);
            float part = Mathf.Clamp((krPeak - from.y) / (KnightRushFeel.LeapHigh - 0.8f), 0.1f, 1.3f);
            krRise = KnightRushFeel.LeapRise * Mathf.Sqrt(part);
            krHang = KnightRushFeel.LeapHang;
            krSink = KnightRushFeel.LeapSink * Mathf.Min(1f, part);
            krVel = planDir * KnightRushFeel.LeapOn;
            krT = 0f;
            planTarget = null;
            planTime = 0f;
            planPhase = PlanPhase.Active;
            planNote = KrUpNote;
            SkillDetail = Loc.T("한 번 더 누르면 밟습니다");
            float fall = Mathf.Sqrt(2f * Mathf.Max(0.1f, krPeak - krSink - krFloorY - standHeight) / Gravity4);
            Fx(SkillFxKind.KnightRush, over, FeetPoint, planDir, KrLeapOff, krRise + krHang + fall, new Vector3(krPeak, krFloorY, krRise));
        }

        /// <summary>How high its hips are <paramref name="t"/> seconds after the take-off: up quickly, then a hang.</summary>
        float KrHighAt(float t) => t < krRise ? krPeak - (krPeak - krFromY) * Mathf.Pow(1f - t / krRise, 2.2f)
                                              : krPeak - krSink * Mathf.Pow((t - krRise) / krHang, 2f);

        void KrLeapStep(bool press, float dt)
        {
            krT += dt;
            krEarly |= press;
            bool falling = (planNote & KrFallNote) != 0;
            KrSeek();
            if (krEarly && krT >= KnightRushFeel.StompFrom)
            {
                krEarly = false;
                if (KrSwoop()) return;
            }
            if (falling)
            {
                // Not pressed again: down on its feet, past the one under it.
                if (Grounded || Climbing || rope != null || planTime > 6f) KrTouchDown();
                else if (krOver4 != null && Flat(skillMoveRaw).sqrMagnitude < 0.04f && bodies[0].position.y > KrTopOf(krOver4)
                         && Flat(krOver4.bodies[0].position - bodies[0].position).magnitude < 1.15f)
                    AddVelocity(krPast * Mathf.Max(0f, KnightRushFeel.LeapPast - Vector3.Dot(bodies[0].linearVelocity, krPast)));
                return;
            }
            Vector3 hips = bodies[0].position;
            if (krT + dt >= krRise + krHang || (krT > 0.15f && Mathf.Abs(hips.y - KrHighAt(krT)) > 1f))
            {
                // Over: from here it falls as anyone does. (Or something holds it down.)
                Vector3 on = krVel * 0.5f;
                krPast = KrPastHim(hips);
                if (Flat(skillMoveRaw).sqrMagnitude < 0.04f && krOver4 != null && Flat(krOver4.bodies[0].position - hips).magnitude < 1.2f)
                    on = krPast * KnightRushFeel.LeapPast;
                EndFlight(krDrift + on + Vector3.down * (2f * krSink / krHang));
                launched = false;
                carryVel = krDrift;
                anchorVel = krDrift + on;
                KeepSkillLandingSafe(2f);
                KrPass(false);
                planNote |= KrFallNote;
                planTime = 0f;
                return;
            }
            // The move keys carry it; none held, it stays over the one it vaulted.
            Vector3 keys = Flat(skillMoveRaw), want = Vector3.zero;
            if (keys.sqrMagnitude > 0.04f) want = Vector3.ClampMagnitude(keys, 1f) * KnightRushFeel.LeapSteer;
            else if (krOver4 != null && UltFoe(krOver4)) want = Vector3.ClampMagnitude(Flat(krOver4.bodies[0].position - hips) * 3f, 3.6f);
            krVel = KrSlide(Vector3.MoveTowards(krVel, want, KnightRushFeel.LeapTurn * dt), dt);
            if (krVel.magnitude > 1.5f && keys.sqrMagnitude > 0.04f)
            {
                planDir = krVel.normalized;
                Face(planDir);
            }
            Vector3 at = hips + (krVel + krDrift) * dt;
            at.y = KrHighAt(krT + dt);
            Fly(at, Vector3.zero, 0f, default, 1f / Mathf.Max(0.001f, dt));
        }

        /// <summary>The way down past the one under it: on over him, or beside him, or back, where no wall is and a floor is under it.</summary>
        Vector3 KrPastHim(Vector3 hips)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector3 way = Quaternion.AngleAxis(i == 0 ? 0f : (i % 2 == 0 ? -1f : 1f) * (i < 3 ? 80f : 145f), Vector3.up) * planDir;
                if (!SolidRay(hips, way, 1.6f, out _) && SolidRay(hips + way * 1.25f, Vector3.down, hips.y - krFloorY + 1.5f, out _)) return way;
            }
            return planDir;
        }

        /// <summary>Along a wall instead of into it.</summary>
        Vector3 KrSlide(Vector3 v, float dt)
        {
            float run = v.magnitude;
            if (run < 0.2f || !KrWallAhead(v / run, 0.36f + run * dt, out Vector3 wall)) return v;
            Vector3 n = FlatDir(wall, -v);
            v -= n * Mathf.Min(0f, Vector3.Dot(v, n));
            run = v.magnitude;
            return run > 0.2f && KrWallAhead(v / run, 0.36f + run * dt, out _) ? Vector3.zero : v;   // (a corner)
        }

        // ---------------- whom the second press gets

        /// <summary>The enemy the next press would get: the nearest under it, sooner the way the keys point, whatever height he stands at.</summary>
        void KrSeek()
        {
            Vector3 hips = bodies[0].position, under = hips + Vector3.ClampMagnitude(Flat(skillMoveRaw), 1f) * KnightRushFeel.StompKeys;
            RagdollPawn best = null;
            float bestScore = float.MaxValue, feet = hips.y - standHeight;
            foreach (var o in All)
            {
                if (!UltFoe(o)) continue;
                float over = o.FeetPoint.y - krFloorY, far = Flat(o.bodies[0].position - hips).magnitude;
                if (far > KnightRushFeel.StompReach || over > KnightRushFeel.StompAbove || over < -KnightRushFeel.StompBelow || KrTopOf(o) > feet + 0.35f) continue;
                float score = Flat(o.bodies[0].position - under).magnitude + (o.CurrentCc == Cc4.Flat ? 1.5f : 0f) - (o == krPrey ? 0.5f : 0f);
                if (score >= bestScore || !InSight4(o)) continue;
                bestScore = score;
                best = o;
            }
            krPrey = best;
            if (best == krPreyTold) return;
            krPreyTold = best;
            Fx(SkillFxKind.KnightRush, best, best != null ? best.FeetPoint : FeetPoint, planDir, best != null ? KrMarkOn : KrMarkOff, KnightRushFeel.StompRadius);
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

        /// <summary>Its feet are near enough that height, over it or under it.</summary>
        static bool KrLevel(RagdollPawn o, float y)
        {
            float over = o.FeetPoint.y - y;
            return over <= KnightRushFeel.HitHigh && over >= -KnightRushFeel.HitLow;
        }

        void KrHideMark()
        {
            krPrey = null;
            if (krPreyTold == null) return;
            krPreyTold = null;
            Fx(SkillFxKind.KnightRush, null, FeetPoint, planDir, KrMarkOff);
        }

        // ---------------- the second press

        /// <summary>Down: onto the one under the mark, or with nobody there straight onto the floor. False: no floor there either.</summary>
        bool KrSwoop()
        {
            Vector3 hips = bodies[0].position;
            if (krPrey != null) krDiveAt = krPrey.FeetPoint;
            else if (SolidRay(hips, Vector3.down, 12f, out var floor) && floor.normal.y > 0.5f && !JyDeadly(floor.point)) krDiveAt = floor.point;
            else
            {
                Fx(SkillFxKind.SkillFail, null, FeetPoint, planDir, (int)piece);   // (the jump goes on)
                return false;
            }
            krDiveFrom = hips;
            krDiveVel = krVel;
            krDiveVel.y = (planNote & KrFallNote) != 0 ? 0f : (KrHighAt(krT + 0.02f) - KrHighAt(krT)) / 0.02f;
            planNote = KrDiveNote;
            krFeint = krPrey == null;
            planPoint = krDiveAt;
            krDiveT = 0f;
            Vector3 there = krDiveAt + Vector3.up * standHeight - krDiveFrom;
            // Under an arch or a gallery it keeps as low as that asks.
            krDiveTop = float.MaxValue;
            for (int i = 1; i <= 4; i++)
                if (SolidRay(krDiveFrom + there * (i * 0.25f), Vector3.up, 3f, out var roof)) krDiveTop = Mathf.Min(krDiveTop, roof.point.y - 1.15f);
            krDiveFor = Mathf.Clamp(there.magnitude / KnightRushFeel.StompSpeed, KnightRushFeel.StompMin, KnightRushFeel.StompMax + 0.035f * Mathf.Max(0f, Mathf.Abs(there.y) - 3f));
            KrPass(true);
            SkillDetail = Loc.T("밟기!");
            Fx(SkillFxKind.KnightRush, krPrey, krDiveFrom, FlatDir(krDiveAt - krDiveFrom, planDir), KrDive, krDiveFor, krDiveAt);
            return true;
        }

        /// <summary>The slam: on up a little if it was still rising, then down from above onto the head of the one there, after him as he
        /// moves.</summary>
        void KrDiveStep(PawnRushSkillParams s, float dt)
        {
            krDiveT += dt;
            float u = Mathf.Clamp01(krDiveT / Mathf.Max(0.05f, krDiveFor));
            if (krPrey != null && UltFoe(krPrey)) krDiveAt = Vector3.MoveTowards(krDiveAt, krPrey.FeetPoint, KnightRushFeel.StompTrack * dt);
            var victim = KrUnder(krDiveAt);
            Vector3 goal = krDiveAt + Vector3.up * standHeight;
            if (victim != null)
            {
                Vector3 head = victim.bodies[(int)BodyId.Head].position;
                goal = new Vector3(head.x, KrTopOf(victim) + standHeight + 0.035f, head.z);
            }
            if (u >= 1f)
            {
                // Something solid held it up on the way: nobody on the far side of it is hit.
                const float r = 1.1f;
                if (victim != null && (!InSight4(victim) || (bodies[0].position - goal).sqrMagnitude > r * r)) victim = null;
                KrStomp(s, victim);
                return;
            }
            // (A wall just behind him is not in its way.)
            Vector3 left = Flat(goal - bodies[0].position);
            if (left.sqrMagnitude > 0.04f && KrWallAhead(FlatDir(left, planDir), Mathf.Min(0.42f, left.magnitude + 0.05f)))
            {
                KrBump();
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
            if (way.sqrMagnitude > 0.05f)
            {
                planDir = way.normalized;
                Face(way);
            }
        }

        /// <summary>The enemy the hooves would meet at <paramref name="at"/>: the nearest within the stomp's radius, in sight.</summary>
        RagdollPawn KrUnder(Vector3 at)
        {
            RagdollPawn e = null;
            float best = KnightRushFeel.StompRadius;
            foreach (var o in All)
            {
                if (!UltFoe(o)) continue;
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
            if (e == null)
            {
                // Nobody there (any more): it lands hard, no more.
                planNote = 0;
                krRest = 0.18f;
                krFeint = true;
                Fx(SkillFxKind.KnightRush, null, krDiveAt, dir, KrThud);
                return;
            }
            planNote = KrHitNote;
            krRest = KnightRushFeel.HitPause;
            krFeint = false;
            KrFlatten(s, e, dir);
        }

        /// <summary>Pressed flat under its hooves, and the shock over the floor all round: it reaches the nearer ones first.</summary>
        bool KrFlatten(PawnRushSkillParams s, RagdollPawn e, Vector3 dir)
        {
            bool flatBefore = e.CurrentCc == Cc4.Flat;
            Vector3 hitAt = e.bodies[(int)BodyId.Head].position;
            hitAt.y = KrTopOf(e);
            if (!e.GiveCc(Cc4.Flat, Mathf.Min(KnightRushFeel.FlatSeconds, s.flatSeconds), this))
            {
                // (Something on him keeps it off: it bounces off his head, no more.)
                SkillDetail = Loc.T("밟기가 통하지 않습니다");
                Fx(SkillFxKind.KnightRush, null, FeetPoint, dir, KrLand);
                return false;
            }
            e.HoldFlatTop();   // (a floor under the hooves in this very step)
            Fx(SkillFxKind.KnightRush, e, hitAt, dir, KrHit);
            FeelHit(e, hitAt, dir, FeelHard);
            SkillDetail = Loc.F("{0} 납작!", e.DisplayName);
            Vector3 ground = e.FeetPoint;
            int reached = 0;
            foreach (var o in All)
            {
                if (o == e || !UltFoe(o) || o.CurrentCc == Cc4.Flat) continue;
                Vector3 way = Flat(o.bodies[0].position - ground);
                float far = way.magnitude;
                if (far > KnightRushFeel.ShockReach || !KrLevel(o, ground.y) || !InSightBody4(o)) continue;
                krShocked.Add((o, far / KnightRushFeel.ShockSpeed, FlatDir(way, dir)));
                reached++;
            }
            Fx(SkillFxKind.KnightRush, null, ground, dir, KrShock, KnightRushFeel.ShockReach, new Vector3(reached, KnightRushFeel.ShockSpeed, 0f));
            if (!flatBefore) KrGain(KnightRushFeel.GainStomp, e);
            return true;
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

        /// <summary>Off the flat one again, the way the keys say.</summary>
        void KrHopAway(PawnRushSkillParams s)
        {
            // Where the keys point; none held: back and to one side off the head it came down on, still facing it - so what it did
            // lies before it and beside it, not behind its own back.
            Vector3 way = Flat(skillMoveRaw), over = planDir;
            bool keys = way.sqrMagnitude > 0.04f;
            way = keys ? way.normalized : KrHopWay(-over);
            KrDone(s);
            KeepSkillLandingSafe(1f);
            Launch(way * (keys ? KnightRushFeel.HopAcross : KnightRushFeel.HopBack) + Vector3.up * KnightRushFeel.HopUp);
            Face(keys ? way : over);
            Fx(SkillFxKind.KnightRush, null, FeetPoint, way, KrHopOff);
        }

        /// <summary>No key held: back and to one side, or wherever no wall is and a floor is under it: it does not throw itself off the
        /// ledge it has just come up to.</summary>
        Vector3 KrHopWay(Vector3 back)
        {
            Vector3 hips = bodies[0].position;
            for (int i = 0; i < 6; i++)
            {
                Vector3 way = Quaternion.AngleAxis((i % 2 == 0 ? 1f : -1f) * (i < 2 ? KnightRushFeel.HopAside : i < 4 ? 95f : 150f), Vector3.up) * back;
                if (!SolidRay(hips, way, 1.4f, out _) && SolidRay(hips + way * 1.5f, Vector3.down, standHeight + 1f, out _)) return way;
            }
            return Quaternion.AngleAxis(KnightRushFeel.HopAside, Vector3.up) * back;
        }

        // ---------------- how it comes to the floor

        void KrTouchDown()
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

        /// <summary>Something upright right before the chest or the head, <paramref name="way"/> ahead, and which way it looks.</summary>
        bool KrWallAhead(Vector3 way, float reach, out Vector3 normal)
        {
            normal = -way;
            for (int h = 0; h < 2; h++)
                if (SolidRay(bodies[0].position + Vector3.up * (0.1f + h * 0.7f), way, reach, out var hit)
                    && Mathf.Abs(hit.normal.y) < 0.5f && Vector3.Dot(hit.normal, way) < -0.3f)
                {
                    normal = hit.normal;
                    return true;
                }
            return false;
        }

        bool KrWallAhead(Vector3 way, float reach) => KrWallAhead(way, reach, out _);

        /// <summary>Into a wall after all: it slides down it.</summary>
        void KrBump()
        {
            Vector3 way = planDir, at = bodies[(int)BodyId.Head].position + way * 0.3f;
            KrStop();
            AddVelocity(-way * 0.8f);
            planPhase = PlanPhase.Active;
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
            StartCooldown(SetFourCooldown(PawnRushSkillIds.KnightLeap, s) * (feint ? KnightRushFeel.FeintCooldown : 1f));
        }

        /// <summary>Through every other piece, and back. A flat one stays passed through: its box is what the others stand on.</summary>
        void KrPass(bool on)
        {
            if (krPassing == on) return;
            krPassing = on;
            foreach (var o in All)
                if (o != null && o != this && o.flatTop == null && flatTop == null) IgnorePiece(o, on);
        }

        // ---------------------------------------------------------------- E: the dance and what comes after it

        enum KrStage : byte { None, On, Wobble, Spent }
        KrStage krStage;
        float krLeft, krOnFor, krStageT, krKickT = -1f, krKickWait, krCrawl;
        Vector3 krSideUp = Vector3.left;   // (which of its sides is up while it lies there)
        int krRageSlot;
        bool krKickKey, krGrabWas, krWarned;

        /// <summary>It dances (the host's).</summary>
        bool RageNow => krStage == KrStage.On;
        /// <summary>Its strength is gone: staggering, or flat out (the host's).</summary>
        bool KrSpent4 => krStage == KrStage.Wobble || krStage == KrStage.Spent;
        float KrMoveScale => krStage == KrStage.On ? KnightRushFeel.RageRun : krStage == KrStage.Wobble ? 0.35f : 1f;
        /// <summary>How much faster it turns round at speed (Locomotion): in the dance it does not run backward for a moment first.</summary>
        float KrFaceScale => krStage == KrStage.On ? KnightRushFeel.NimbleFace : 1f;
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
                    SkillDetail = Loc.T("나이트댄스");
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
                    KdClear();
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

        /// <summary>Every step, the host's (UpdateSetFourStates).</summary>
        void StepKnightRush(PawnRushSkillParams s, float dt)
        {
            bool leaping = PlanSkill == PawnRushSkillIds.KnightLeap;
            if (krShocked.Count > 0) StepKrShock(dt);
            KdThroughStep(dt);
            if (krPassing && !leaping && kdThrough <= 0f) KrPass(false);   // (a hop's moment past the others is over; or cut short: a hit, the water)
            if (krPreyTold != null && !leaping) KrHideMark();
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
                    // F is a hop now, always ready (and the vault too once the dance is over).
                    for (int k = 0; k < slotCd.Length; k++)
                        if (slotCd[k] > 0f && PawnRushSkillIds.BaseOf(SlotSkill(k)) == PawnRushSkillIds.KnightLeap) slotCd[k] = 0f;
                    KdStep(dt);
                    KrKickStep(s, dt);
                    if (!krWarned && krLeft <= KnightRushFeel.LastSeconds)
                    {
                        krWarned = true;
                        Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrSoon, Mathf.Max(0f, krLeft));
                    }
                    if (krLeft > 0f || leaping) break;   // (a hop under way is let finish: the head it treads still saves it)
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
                    Knockdown("기력 소진", KnightRushFeel.SpentSeconds);
                    if (State == PawnState.Active) GoLimp(false);   // (a guard on it caught the fall: this one is its own)
                    // Over onto its side like a felled tree: so its worn-out face is seen, from behind it too.
                    Vector3 side = Vector3.Cross(Vector3.up, FlatDir(facing));
                    if (stood) KrTopple(side * 0.5f + Vector3.up * 1.7f, 7f, side);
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
            bodies[(int)BodyId.Hips].linearVelocity += Vector3.up * 0.5f;
            Fx(SkillFxKind.KnightRush, null, FeetPoint, keys.normalized, KrWriggle);
        }

        // ---------------- the back kick on the right click

        /// <summary>An enemy the back kick would reach stands behind it (any PC: its own player's screen shows the click).</summary>
        public bool KrBehind
        {
            get
            {
                Vector3 back = -FlatDir(facing);
                foreach (var o in All)
                {
                    if (!UltFoe(o) || o.CurrentCc == Cc4.Flat || !KrLevel(o, FeetPoint.y)) continue;
                    Vector3 to = Flat(o.bodies[0].position - bodies[0].position);
                    if (to.magnitude <= KnightRushFeel.KickReach && Vector3.Angle(back, to) <= KnightRushFeel.KickCone * 0.5f) return true;
                }
                return false;
            }
        }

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
            else if (n > 0 && !BeingHeld) AddVelocity(ahead * 1.8f + Vector3.up * Mathf.Max(0f, 2.2f - bodies[0].linearVelocity.y));   // (in the air it pushes itself off him)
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
                // The right click kicks behind it, the left one off a wall: it neither grabs nor dives meanwhile (held by somebody, the left
                // click still struggles as everyone's does).
                if (input.grab && !krGrabWas) krKickKey = true;
                krGrabWas = input.grab;
                input.grab = false;
                if (!BeingHeld)
                {
                    kdWallKey |= input.shove;
                    input.shove = input.shoveHeld = false;
                }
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
                // (The skill itself carries it, by the raw move keys; the run has them again once it falls.)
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
            if (krPassing) KrPass(false);
            krEarly = false;
            krPrey = krPreyTold = krOver4 = null;
            krShocked.Clear();
            krKickT = -1f;
            KdClear();
            if (krStage != KrStage.None && !NetworkPuppet) Fx(SkillFxKind.KnightRush, null, FeetPoint, FlatDir(facing), KrOver);
            if (krStage == KrStage.Wobble) FaceHoldRate = 0f;
            krStage = KrStage.None;
            krSeen = default;
            krMarkSeenUntil = -1f;
            kdSeen = 0;
        }

        // ---------------------------------------------------------------- what every PC knows of it (from the moments)

        struct KrSight
        {
            public int stage;             // 0 none, 1 on, 2 staggering, 3 flat out
            public float until, from;     // Time.time its time runs out, and when the stage began
            public float gain, gainAt;    // the last seconds won, and when
        }
        KrSight krSeen;

        /// <summary>It dances (any PC); how long is left (s) and how much of the most it can hold (0..1). (Its end may never be told -
        /// the host changed - so its time runs out by itself; a step under way outlasts it a little.)</summary>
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
        /// <summary>Whom its horseshoe lies under, or whom it comes down on (any PC): null, nobody. (No longer than a vault takes,
        /// should its end never be told.)</summary>
        public RagdollPawn KrMarked => Time.time < krMarkSeenUntil ? krMarkSeen : null;
        RagdollPawn krMarkSeen;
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
                    p.krMarkSeenUntil = Time.time + KnightRushFeel.LeapRise + KnightRushFeel.LeapHang + 1.5f;
                    p.krMarkSeen = e.target;
                    break;
                case KrDive:
                    p.krMarkSeenUntil = Time.time + e.size + 0.2f;
                    p.krMarkSeen = e.target;
                    break;
                case KrMarkOff:
                case KrHit:
                case KrThud:
                case KrLand:
                case KrBonk:
                    p.krMarkSeenUntil = -1f;
                    break;
                case KdVault:
                case KdOnto:
                    p.kdSeen = Mathf.RoundToInt(e.normal.y);
                    p.kdSeenAt = Time.time;
                    break;
                case KrFree:
                    p.kdSeen = 0;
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
