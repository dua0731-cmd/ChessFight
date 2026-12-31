using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>The numbers of R1259's two shapes (rough: dy tries them first).</summary>
    public static class GiantFeel
    {
        // 엔드게임: the buff dy played on 12-31 as it was ("내가 플레이했던 버전과 같은 적당한 버프"): times its own speed from the first step and at its
        // full run, s of running until then, how quickly it takes up speed, how hard it jumps, what is left of a push and of the stamina it costs
        public const float EndFrom = 1.06f, EndTo = 1.4f, EndBuild = 1.6f, EndAccel = 0.8f, EndJump = 1.1f, EndPush = 0.45f, EndStamina = 0.45f;
        // 7랭크의 폰: how many times its own speed it runs is the rule's word (LateHelp.Pace); this is how it gets there and what it does on
        // the way
        public const float SeventhFrom = 1.6f;                       // times its own speed from the first step...
        public const float SeventhBuild = 1.1f;                      // ...and s of running until the whole of it
        public const float SeventhBurst = 4.5f;                      // m/s it is thrown forward with as it begins
        public const float SeventhAccel = 0.62f, SeventhStop = 0.5f; // times its pace: it steers and stops the harder, the faster it is
        public const float SeventhJump = 1.1f;
        public const float SeventhPush = 0.45f, SeventhPushRunning = 0.12f;   // what is left of a push: standing, at a run
        public const float SeventhShrug = 0.3f, SeventhShrugEvery = 0.4f;     // of its run it loses by what would have floored it
        public const float RamFrom = 4.6f, RamWide = 0.8f, RamHigh = 1.2f;    // m/s, m aside, m up or down: whoever is in its way
        public const float RamDown = 0.9f;                           // s an enemy lies
        // its rush along the way of the course (RagdollPawn.SeventhRush.cs): m/s², m/s aside, m to each side of the way, m from the way it can
        // get onto it from, m/s up of a hop
        public const float RushAccel = 24f, RushStop = 34f, RushAside = 5f, RushWide = 1.6f, RushNear = 15f, RushHigh = 6f, RushIn = 9f, RushHop = 4.8f;
        // how fast it is seen to go (m/s): the screen's wind begins, is all there
        public const float WindFrom = 4f, WindFull = 9.5f;
        // 승격을 거부한 폰: a pawn is about 1 m tall, so its scale is its height in metres
        public const float Grow = 1.15f, Hold = 2.5f, End = 0.6f, EndScale = 1.7f;
        public const float SturdyOver = 2.4f;    // nothing takes it down or pushes it while it is bigger than this
        public const float JumpUp = 0.24f, JumpAir = 1.05f, JumpHigh = 0.4f;
        public const float DiveUp = 0.34f, DiveAir = 0.62f, DiveSlide = 0.4f, DiveLie = 0.35f, DiveRise = 0.7f, DiveFar = 0.62f, DiveHigh = 0.2f;
        public const float GrabDown = 0.42f, GrabUp = 0.45f, GrabMost = 7f, ThrowUp = 0.3f, ThrowOut = 0.35f;
        public const int HandHolds = 2;          // enemies a hand

        /// <summary>0 at its own size, 1 at 13 times: how strong it is now.</summary>
        public static float Might(float scale) => Mathf.Clamp01((scale - 1f) / 12f);
        /// <summary>What a metre of the small body's leap is on the giant (its whole scale would leap through the roof).</summary>
        public static float Lift(float scale) => Mathf.Max(1f, 0.38f * scale);
    }

    /// <summary>
    /// R1259 (dy, 2026-12-30; 폰 러쉬 추가판): the pawn on the 7th rank and the pawn that refused its promotion (LateHelp).
    ///
    /// The giant is this same small body, carried (Fly) by a slow, heavy walk of its own and posed for it (GiantPose); every PC draws
    /// it many times bigger from its feet (GiantPawnBody), so the pose that goes over the wire anyway is all the others need. What it
    /// does to the others is worked out here, on the PC that simulates, in the giant's own size: enemies are thrown, flattened and
    /// carried off, team mates only stood aside. Every PC learns of it by one moment (SkillFxKind.GiantPawn, count 0) and counts
    /// its seconds itself, so a new host carries on.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>What a GiantPawn moment is (its count).</summary>
        public const int GiantBegins = 0, GiantStomps = 1, GiantLeaps = 2, GiantLands = 3, GiantDives = 4, GiantSlams = 5, GiantReaches = 6, GiantTakes = 7,
                         GiantThrows = 8, GiantEnds = 9, GiantBreaks = 20, GiantHits = 21, SeventhThuds = 30;

        static float GSoft(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        // ---- every PC
        bool giantOn;
        int lateHelp;   // LateHelp.NoHelp, EndGame, SeventhRank
        float giantBegan, giantFor, giantPeak;
        PieceKind giantWas = PieceKind.Pawn;

        public bool SeventhNow => lateHelp == LateHelp.SeventhRank && !GiantNow;
        /// <summary>엔드게임: a little of everything until it is in the throne room.</summary>
        public bool EndGameNow => lateHelp == LateHelp.EndGame && !GiantNow;
        public bool GiantNow => giantOn && Time.time - giantBegan < giantFor;
        public float GiantAge => Time.time - giantBegan;
        public float GiantLeft => Mathf.Max(0f, giantFor - GiantAge);
        public float GiantFor => giantFor;
        public float GiantPeak => giantPeak;
        /// <summary>Too big for anything to take down, push or carry.</summary>
        public bool GiantSturdy => GiantNow && GiantScale > GiantFeel.SturdyOver;

        /// <summary>The top of the giant that is drawn (its name floats over it); null: it is its own size.</summary>
        public Vector3? GiantTop
        {
            get
            {
                var g = GiantNow ? GiantPawnBody.Of(this) : null;
                return g != null ? g.Feet + Vector3.up * (0.98f * g.Scale) : (Vector3?)null;
            }
        }

        /// <summary>How many times its size it is now: up in a breath, a moment at its full height, then shrinking all the while.</summary>
        public float GiantScale
        {
            get
            {
                if (!GiantNow) return 1f;
                float t = GiantAge;
                if (t < GiantFeel.Grow)
                {
                    // Three swells, each bigger.
                    float k = t / GiantFeel.Grow;
                    float s = k < 0.3f ? 0.22f * GSoft(k / 0.3f) : k < 0.6f ? 0.22f + 0.28f * GSoft((k - 0.3f) / 0.3f) : 0.5f + 0.5f * GSoft((k - 0.6f) / 0.4f);
                    return Mathf.Lerp(1f, giantPeak, s);
                }
                float last = giantFor - GiantFeel.End, from = GiantFeel.Grow + Mathf.Min(GiantFeel.Hold, 0.2f * giantFor);
                if (t > last) return Mathf.Lerp(GiantFeel.EndScale, 1f, (t - last) / GiantFeel.End);
                float g = Mathf.Clamp01((t - from) / Mathf.Max(0.1f, last - from));
                return Mathf.Lerp(giantPeak, GiantFeel.EndScale, Mathf.Pow(g, 1.1f));
            }
        }

        // ---- the PC that simulates it
        enum GiantAct : byte { Walk, Jump, Dive, Grab, Throw }
        struct GiantHeld { public RagdollPawn who; public int hand; public Vector3 aside; }

        bool giantSet, giantJumpKey, giantDiveKey, giantGrabKey, giantGrabWas, giantLanded, giantCaught;
        Vector3 giantAt, giantVel, giantFace, giantMove, giantFrom, giantTo;
        float giantFloor, giantGait, giantActFor, giantLift, giantTurn, giantDip, giantSpeedN, giantWait, giantWeigh;
        int giantFoot;
        GiantAct giantAct;
        readonly List<GiantHeld> giantHeld = new List<GiantHeld>();
        readonly Dictionary<RagdollPawn, float> giantHitAt = new Dictionary<RagdollPawn, float>();
        float seventhRun, latePace = 1f, seventhShrugAt = -10f;

        // ---------------------------------------------------------------- the meeting point (LateHelp)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void HookLateHelp()
        {
            LateHelp.Help = (driver, help) => (driver as RagdollDriver)?.Pawn?.GiveLateHelp(help);
            LateHelp.Pace = (driver, pace) => { if (driver is RagdollDriver r && r.Pawn != null) r.Pawn.latePace = Mathf.Clamp(pace, 1f, 5f); };
            LateHelp.Giant = (driver, peak, seconds) => (driver as RagdollDriver)?.Pawn?.GiveGiant(peak, seconds);
            LateHelp.Fetch = (driver, at, rotation) => driver is RagdollDriver r && r.Pawn != null && r.Pawn.FetchToHall(at, rotation);
            LateHelp.HelpOf = driver => driver is RagdollDriver r && r.Pawn != null && !r.Pawn.GiantNow ? r.Pawn.lateHelp : LateHelp.NoHelp;
            LateHelp.IsGiant = driver => driver is RagdollDriver r && r.Pawn != null && r.Pawn.GiantNow;
            SkillFx -= HearLateHelp;
            SkillFx += HearLateHelp;
        }

        /// <summary>This help from now on (the PC that simulates it; every PC hears).</summary>
        public void GiveLateHelp(int help)
        {
            if (NetworkPuppet || bodies == null || bodies.Length == 0 || lateHelp == help) return;
            if (help == LateHelp.SeventhRank)
            {
                // Off it goes at once, with all its strength.
                stamina = P.climbStaminaMax;
                Exhausted = false;
                Vector3 go = Flat(input.move);
                if (go.sqrMagnitude > 0.04f && State == PawnState.Active && !Climbing && !Floating && !BeingHeld)
                {
                    go = go.normalized * GiantFeel.SeventhBurst;
                    AddVelocity(go);
                    anchorVel += go;
                }
            }
            Fx(SkillFxKind.SeventhRank, this, FeetPoint, FlatDir(facing), help == LateHelp.SeventhRank ? SeventhComes : help == LateHelp.EndGame ? EndGameComes : SeventhGoes);
        }

        /// <summary>What a SeventhRank moment is (its count): the help is over, the 7th rank comes, whoever has it is fetched to the throne room
        /// (the moment's place is where it was), 엔드게임 comes.</summary>
        public const int SeventhGoes = 0, SeventhComes = 1, SeventhFetched = 2, EndGameComes = 3;

        /// <summary>Put at the throne room's door, <paramref name="ground"/> on its floor (the PC that simulates it; every PC sees where it went
        /// from). False: something carries it now.</summary>
        public bool FetchToHall(Vector3 ground, Quaternion rotation)
        {
            if (NetworkPuppet || bodies == null || bodies.Length == 0 || OuterFlying) return false;
            Fx(SkillFxKind.SeventhRank, this, FeetPoint, FlatDir(facing), SeventhFetched);
            Teleport(ground + Vector3.up * (standHeight + 0.02f), rotation * Vector3.forward);
            return true;
        }

        /// <summary>A giant from now on, <paramref name="peak"/> times its size at its biggest, for so many seconds (the PC that simulates it; every PC hears).</summary>
        public void GiveGiant(float peak, float seconds)
        {
            if (NetworkPuppet || bodies == null || bodies.Length == 0 || GiantNow) return;
            Fx(SkillFxKind.GiantPawn, this, FeetPoint, FlatDir(facing), GiantBegins, Mathf.Max(1.5f, peak), new Vector3(Mathf.Max(4f, seconds), (int)piece, 0f));
        }

        // Every PC, the one that simulates it too: the moment sets the state.
        static void HearLateHelp(SkillFxEvent e)
        {
            if (e.kind == SkillFxKind.GiantPawn && e.count == GiantBreaks) LateHelp.BreakAt(e.at, e.dir.normalized * (4f + 0.75f * e.size));   // (the wire tells the way only)
            var p = e.by;
            if (p == null) return;
            if (e.kind == SkillFxKind.SeventhRank)
            {
                if (e.count == SeventhFetched) return;
                p.lateHelp = e.count == SeventhComes ? LateHelp.SeventhRank : e.count == EndGameComes ? LateHelp.EndGame : LateHelp.NoHelp;
                p.seventhRun = e.count == SeventhComes ? 0.4f : 0f;
            }
            else if (e.kind == SkillFxKind.GiantPawn && e.count == GiantBegins)
            {
                p.lateHelp = LateHelp.NoHelp;
                p.giantOn = true;
                p.giantSet = false;
                p.giantPeak = e.size;
                p.giantFor = e.normal.x;
                p.giantWas = (PieceKind)Mathf.RoundToInt(e.normal.y);
                p.giantBegan = Time.time - e.late;
                GiantPawnBody.Begin(p);
                if (!p.NetworkPuppet && p.piece != PieceKind.Pawn) p.SetPiece(PieceKind.Pawn);   // (the course's state tells the others' screens)
            }
        }

        // ---------------------------------------------------------------- the 7th rank

        /// <summary>Its run: heavier and faster the longer it runs (RagdollPawn.KitSkills.cs, SkillMoveScale).</summary>
        float SeventhMoveScale => SeventhNow ? Mathf.Lerp(Mathf.Min(GiantFeel.SeventhFrom, latePace), latePace, seventhRun)
                                : EndGameNow ? Mathf.Lerp(GiantFeel.EndFrom, GiantFeel.EndTo, seventhRun) : 1f;
        float SeventhAccelScale => SeventhNow ? Mathf.Max(1f, (Flat(input.move).sqrMagnitude > 0.04f ? GiantFeel.SeventhAccel : GiantFeel.SeventhStop) * latePace)
                                 : EndGameNow ? GiantFeel.EndAccel : 1f;
        float SeventhJumpScale => SeventhNow ? GiantFeel.SeventhJump : EndGameNow ? GiantFeel.EndJump : 1f;
        float SeventhPushScale => GiantSturdy ? 0f : SeventhNow ? Mathf.Lerp(GiantFeel.SeventhPush, GiantFeel.SeventhPushRunning, seventhRun) : EndGameNow ? GiantFeel.EndPush : 1f;
        float SeventhStaminaScale => GiantNow || SeventhNow ? 0f : EndGameNow ? GiantFeel.EndStamina : 1f;

        /// <summary>At a full run on the 7th rank: nothing in its way stops it.</summary>
        bool SeventhPloughs => SeventhNow && (rushing || seventhRun > 0.5f && !Floating);

        void SeventhStep(float dt)
        {
            SeventhPassed();
            if (!SeventhNow) RushEnds();
            if (!SeventhNow && !EndGameNow) { seventhRun = 0f; return; }
            RushStep(dt);
            bool running = rushing ? rushSpeed > 3f && Flat(rushMove).sqrMagnitude > 0.04f
                                   : State == PawnState.Active && Flat(input.move).sqrMagnitude > 0.04f && HorizontalSpeed > 2.5f && !Climbing;
            seventhRun = Mathf.MoveTowards(seventhRun, running ? 1f : 0f, dt / (!running ? 0.7f : SeventhNow ? GiantFeel.SeventhBuild : GiantFeel.EndBuild));
            SeventhRam();
        }

        // Whom it goes through now, and until when at most: the two do not touch meanwhile.
        readonly Dictionary<RagdollPawn, float> seventhThrough = new Dictionary<RagdollPawn, float>();
        static readonly List<RagdollPawn> seventhClear = new List<RagdollPawn>();

        void SeventhPassed()
        {
            if (seventhThrough.Count == 0) return;
            seventhClear.Clear();
            foreach (var pair in seventhThrough)
                if (pair.Key == null || pair.Key.bodies == null || pair.Key.bodies[0] == null || Time.time > pair.Value
                    || Flat(pair.Key.bodies[0].position - bodies[0].position).sqrMagnitude > 1.7f) seventhClear.Add(pair.Key);
            foreach (var o in seventhClear)
            {
                seventhThrough.Remove(o);
                if (o != null) IgnorePiece(o, false);
            }
        }

        /// <summary>Whoever is in its way as it ploughs on: an enemy is thrown aside, a team mate let through. A little ahead of the bodies
        /// touching, so that nobody stops it.</summary>
        void SeventhRam()
        {
            if (!SeventhPloughs) return;
            Vector3 going = Flat(ComVelocity());
            float speed = going.magnitude;
            if (speed < GiantFeel.RamFrom) return;
            going /= speed;
            foreach (var o in All)
            {
                if (o == null || o == this || o.NetworkPuppet || o.bodies == null || o.bodies.Length == 0 || o.bodies[0] == null || o.SkillUntargetable
                    || o.holder == this || holder == o || seventhThrough.ContainsKey(o)) continue;
                Vector3 d = o.bodies[0].position - bodies[0].position;
                if (Mathf.Abs(d.y) > GiantFeel.RamHigh) continue;
                d = Flat(d);
                float ahead = Vector3.Dot(d, going);
                if (ahead < -0.2f || ahead > 0.7f + 0.09f * speed) continue;
                Vector3 off = d - going * ahead;
                if (off.sqrMagnitude > GiantFeel.RamWide * GiantFeel.RamWide) continue;
                IgnorePiece(o, true);
                seventhThrough[o] = Time.time + 1.5f;
                if (!Teams.AreEnemies(team, o.team) || o.SeventhPloughs) continue;
                Vector3 aside = off.sqrMagnitude > 0.01f ? off.normalized : Vector3.Cross(Vector3.up, going) * (Random.value < 0.5f ? 1f : -1f);
                GiantSend(o, going * (0.6f * speed) + aside * 3.2f + Vector3.up * 3.8f, GiantFeel.RamDown, "7랭크의 폰에게 치임");
                Fx(SkillFxKind.GiantPawn, this, o.Chest, going, SeventhThuds, speed);
            }
        }

        /// <summary>What would floor any other (an obstacle, a wall, a fall, a tackle) only costs it some of its run while it ploughs on
        /// (Knockdown).</summary>
        bool SeventhShrugs()
        {
            if (!SeventhPloughs && !(SeventhNow && Time.time - seventhShrugAt < 0.6f)) return false;
            if (Time.time - seventhShrugAt < GiantFeel.SeventhShrugEvery) return true;
            seventhShrugAt = Time.time;
            seventhRun = Mathf.Max(0.3f, seventhRun - GiantFeel.SeventhShrug);
            Fx(SkillFxKind.GiantPawn, this, Chest, FlatDir(facing), SeventhThuds, Mathf.Max(4f, HorizontalSpeed));
            return true;
        }

        // ---------------------------------------------------------------- how fast it is seen to go (every PC)

        float seenSpeed;
        Vector3 seenAt;
        int seenFrame = -10;

        /// <summary>m/s over the floor, from where it was a frame ago (one that comes over the wire too), smoothed. Asked every frame.</summary>
        public float SeenSpeed
        {
            get
            {
                if (seenFrame == Time.frameCount || bodies == null || bodies.Length == 0 || bodies[0] == null) return seenSpeed;
                Vector3 at = Flat(bodies[0].transform.position);
                float dt = Time.deltaTime, now = dt > 1e-5f ? (at - seenAt).magnitude / dt : seenSpeed;
                if (seenFrame < Time.frameCount - 3) seenSpeed = HorizontalSpeed;
                else if (now < 40f) seenSpeed = Mathf.Lerp(seenSpeed, now, 1f - Mathf.Exp(-9f * dt));
                seenAt = at;
                seenFrame = Time.frameCount;
                return seenSpeed;
            }
        }

        /// <summary>How hard the wind blows round it (0..1): on the 7th rank by its speed, a breath of it in 엔드게임.</summary>
        public float LateWind => SeventhNow ? Mathf.InverseLerp(GiantFeel.WindFrom, GiantFeel.WindFull, SeenSpeed)
                               : EndGameNow ? 0.34f * Mathf.InverseLerp(3f, 4.9f, SeenSpeed) : 0f;

        /// <summary>Its own camera (OrbitCamera.StandBack: degrees wider, metres back, metres higher): the faster, the wider, nearer and lower
        /// down, so the floor and the walls tear past. Less wide in a place that widens the view itself (the library's hall), or the piece is
        /// a dot in it.</summary>
        Vector3 LateStandBack
        {
            get
            {
                if (lateHelp == LateHelp.NoHelp || GiantNow || LateWind <= 0f) return Vector3.zero;
                var wide = ChessFight.Game.OrbitCamera.Widen;
                float place = wide != null ? Mathf.Max(0f, wide(FeetPoint).x) : 0f;
                return new Vector3(Mathf.Max(8f, 26f - 1.5f * place), -2.6f, -0.2f) * LateWind;
            }
        }

        // ---------------------------------------------------------------- the giant's keys

        /// <summary>Before the run (PreSkills): the keys are the giant's own; the small body it is drawn from does none of its own.</summary>
        void GiantKeys()
        {
            if (!GiantNow) return;
            // (the held keys are given back every physics step: GiveHeldKeys)
            giantMove = Vector3.ClampMagnitude(Flat(input.move), 1f);
            giantGrabKey = input.grab;
            giantJumpKey |= input.jump;
            giantDiveKey |= input.shove;
            input.move = Vector3.zero;
            input.jump = input.sprint = input.shove = input.shoveHeld = input.grab = false;
            input.ability = input.ability2 = input.ability3 = false;
            skillPressed = skillConfirm = skillCancel = false;
            for (int i = 0; i < slotKeys.Length; i++) slotKeys[i] = false;
        }

        // ---------------------------------------------------------------- its step

        /// <summary>Every physics step of a giant (UpdateSkills). True: nothing else of the skills runs.</summary>
        bool GiantStep(float dt)
        {
            if (!giantOn) return false;
            RushEnds();
            if (!GiantNow) { GiantOver(); return false; }
            float s = GiantScale, might = GiantFeel.Might(s);
            if (!giantSet)
            {
                giantSet = true;
                giantAct = GiantAct.Walk;
                giantActFor = giantLift = giantTurn = giantDip = giantWait = giantGait = giantWeigh = 0f;
                giantJumpKey = giantDiveKey = false;
                giantGrabWas = giantGrabKey;
                giantFace = FlatDir(facing);
                giantVel = Vector3.ClampMagnitude(Flat(bodies[0].linearVelocity), 8f);
                giantAt = bodies[0].position;
                giantFloor = groundFound ? groundY : giantAt.y - standHeight;
                giantHitAt.Clear();
                giantHeld.Clear();
            }
            else if (Flat(bodies[0].position - giantAt).sqrMagnitude > 16f)
            {
                // Put somewhere else (a respawn): it goes on from there, empty-handed.
                GiantDropAll(Vector3.down);
                giantAt = bodies[0].position;
                giantFloor = giantAt.y - standHeight;
                giantVel = Vector3.zero;
                GiantIdle(0.2f);
            }
            if (State == PawnState.Ragdoll) StandUp();   // (it came in flat out)

            // Its feet find the ground of its own size: wide feet, so a gap narrower than it is stridden over, and a stair rises under it.
            float floor = GiantGround(giantAt, giantFloor, s);
            giantFloor = Mathf.MoveTowards(giantFloor, floor, (3f + 0.8f * s) * dt);

            giantActFor += dt;
            giantWait -= dt;
            Vector3 aimed = giantMove;
            float top = 5.6f + 0.23f * s;
            bool grabNow = giantGrabKey && !giantGrabWas;
            giantGrabWas = giantGrabKey;
            float bow = 0f, dip = 0f;
            bool steer = true;

            switch (giantAct)
            {
                case GiantAct.Walk:
                    if (GiantAge < GiantFeel.Grow * 0.8f) top *= 0.45f;   // (it swells first)
                    else if (giantDiveKey && giantWait <= 0f) GiantDiveStart(s);
                    else if (giantJumpKey && giantWait <= 0f) { giantAct = GiantAct.Jump; giantActFor = 0f; giantLanded = false; Fx(SkillFxKind.GiantPawn, this, GiantFeet, giantFace, GiantLeaps, s); }
                    else if (grabNow && giantWait <= 0f) { giantAct = GiantAct.Grab; giantActFor = 0f; giantCaught = false; Fx(SkillFxKind.GiantPawn, this, GiantFeet, giantFace, GiantReaches, s); }
                    break;

                case GiantAct.Jump:
                {
                    float t = giantActFor - GiantFeel.JumpUp;
                    if (t < 0f) { dip = 0.07f * Mathf.Sin(Mathf.PI * 0.5f * giantActFor / GiantFeel.JumpUp); bow = 12f; top *= 0.6f; break; }
                    float k = t / GiantFeel.JumpAir;
                    if (k < 1f)
                    {
                        giantLift = 4f * k * (1f - k) * GiantFeel.JumpHigh * s;
                        bow = Mathf.Lerp(-8f, 14f, k);
                        break;
                    }
                    if (!giantLanded)
                    {
                        giantLanded = true;
                        giantLift = 0f;
                        GiantShock(GiantFeet, 0.2f * s, 0.85f * s, 5f + 8f * might, 5f + 6f * might, 0.35f * s, "거인이 뛰어내림");
                        Fx(SkillFxKind.GiantPawn, this, GiantFeet, giantFace, GiantLands, s);
                    }
                    float d = t - GiantFeel.JumpAir;
                    dip = 0.09f * Mathf.Clamp01(1f - d / 0.45f);
                    bow = 16f * Mathf.Clamp01(1f - d / 0.45f);
                    top *= 0.4f;
                    if (d > 0.45f) GiantIdle(0.05f);
                    break;
                }

                case GiantAct.Dive:
                    steer = false;
                    GiantDiveStep(s, might, dt, ref bow, ref dip);
                    break;

                case GiantAct.Grab:
                {
                    float t = giantActFor;
                    if (t < GiantFeel.GrabDown)
                    {
                        float k = GSoft(t / GiantFeel.GrabDown);
                        bow = 52f * k;
                        dip = 0.05f * k;
                        top *= 0.35f;
                    }
                    else
                    {
                        if (!giantCaught)
                        {
                            giantCaught = true;
                            GiantCatch(s, might);
                        }
                        float k = GSoft((t - GiantFeel.GrabDown) / GiantFeel.GrabUp);
                        bow = Mathf.Lerp(52f, 4f, k);
                        dip = 0.05f * (1f - k);
                        top *= Mathf.Lerp(0.35f, 0.9f, k);
                        if (k >= 1f)
                        {
                            if (giantHeld.Count == 0) GiantIdle(0.1f);
                            else if (giantDiveKey) { giantAct = GiantAct.Throw; giantActFor = 0f; giantLanded = false; }
                            else if (!giantGrabKey || t > GiantFeel.GrabMost || s < 3f) { GiantDropAll(giantVel + Vector3.down); GiantIdle(0.15f); }
                        }
                    }
                    break;
                }

                case GiantAct.Throw:
                {
                    float t = giantActFor;
                    top *= 0.5f;
                    if (t < GiantFeel.ThrowUp) bow = -16f * GSoft(t / GiantFeel.ThrowUp);
                    else
                    {
                        if (!giantLanded)
                        {
                            giantLanded = true;
                            GiantDropAll(giantFace * (15f + 10f * might) + Vector3.up * (7f + 6f * might));
                            Fx(SkillFxKind.GiantPawn, this, GiantPoint(bodies[(int)BodyId.HandR].position), giantFace, GiantThrows, s);
                        }
                        float k = Mathf.Clamp01((t - GiantFeel.ThrowUp) / GiantFeel.ThrowOut);
                        bow = Mathf.Lerp(30f, 0f, GSoft(k));
                        if (k >= 1f) GiantIdle(0.1f);
                    }
                    break;
                }
            }
            giantJumpKey = giantDiveKey = false;

            // The walk: slow to start, slow to stop, slow to turn; it goes the way it faces.
            if (steer)
            {
                float speed = giantVel.magnitude;
                if (aimed.sqrMagnitude > 0.01f)
                    giantFace = FlatDir(Vector3.RotateTowards(giantFace, aimed.normalized, Mathf.Lerp(430f, 165f, might) * Mathf.Deg2Rad * dt, 0f));
                float want = aimed.magnitude * top * Mathf.Clamp01(0.25f + Vector3.Dot(giantFace, aimed.sqrMagnitude > 0.01f ? aimed.normalized : giantFace));
                float gain = want > speed ? Mathf.Lerp(26f, 11f, might) : Mathf.Lerp(30f, 15f, might);
                if (giantAct == GiantAct.Jump && giantLift > 0f) gain *= 0.35f;
                speed = Mathf.MoveTowards(speed, want, gain * dt);
                giantVel = giantFace * speed;
            }
            giantAt = GiantThrough(giantAt, giantAt + giantVel * dt, s, ref giantVel);

            // Its steps: as long as its legs, a thud each.
            float going = giantVel.magnitude, stride = Mathf.Max(0.55f, 0.34f * s);
            giantSpeedN = Mathf.Lerp(giantSpeedN, Mathf.Clamp01(going / Mathf.Max(1f, 5.6f + 0.23f * s)), 1f - Mathf.Exp(-8f * dt));
            bool walking = giantLift <= 0.01f && giantAct != GiantAct.Dive;
            if (walking && going > 0.4f)
            {
                giantGait += going / stride * Mathf.PI * dt;
                int foot = Mathf.FloorToInt((giantGait + Mathf.PI * 0.5f) / Mathf.PI);
                if (foot != giantFoot)
                {
                    giantFoot = foot;
                    Vector3 right = Vector3.Cross(Vector3.up, giantFace);
                    Vector3 at = GiantFeet + giantFace * (0.17f * s) + right * ((foot & 1) != 0 ? -0.1f : 0.1f) * s;
                    if (s > 2f) GiantShock(at, 0.13f * s, 0.42f * s, 2f + 2f * might, 3.2f + 2.6f * might, 0.12f * s, "거인 발");
                    Fx(SkillFxKind.GiantPawn, this, at, giantFace, GiantStomps, s);
                }
            }

            // The body it is drawn from.
            float swing = Mathf.Sin(giantGait);
            float sink = walking ? 0.055f * giantSpeedN * swing * swing : 0f;
            giantDip = Mathf.Lerp(giantDip, dip + sink, 1f - Mathf.Exp(-22f * dt));
            giantTurn = Mathf.Lerp(giantTurn, bow, 1f - Mathf.Exp(-(giantAct == GiantAct.Dive ? 30f : 14f) * dt));
            facing = giantFace;
            FaceHoldRate = 0f;
            Vector3 hips = new Vector3(giantAt.x, giantFloor + standHeight - giantDip + giantLift / GiantFeel.Lift(s), giantAt.z);
            Fly(hips, giantVel, giantTurn, Vector3.Cross(Vector3.up, giantFace), 22f);

            GiantBody(s, might, dt);
            GiantBreak(s);
            GiantCarry(dt);
            for (int k = 0; k < slotCd.Length; k++) slotCd[k] -= dt;
            return true;
        }

        void GiantIdle(float wait)
        {
            giantAct = GiantAct.Walk;
            giantActFor = 0f;
            giantWait = wait;
            giantLift = 0f;
        }

        /// <summary>Its feet, on the ground it stands on.</summary>
        Vector3 GiantFeet => new Vector3(giantAt.x, giantFloor, giantAt.z);

        /// <summary>Where a point of the small body is on the giant (this PC simulates it).</summary>
        Vector3 GiantPoint(Vector3 p)
        {
            float s = GiantScale, lift = giantLift / GiantFeel.Lift(s);
            Vector3 g = new Vector3(bodies[0].position.x, giantFloor, bodies[0].position.z), rel = p - g;
            rel.y -= lift;
            return g + rel * s + Vector3.up * giantLift;
        }

        /// <summary>Back to its own size: what it holds falls, it is the piece it was, and it runs on.</summary>
        void GiantOver()
        {
            giantOn = false;
            if (!giantSet) return;
            giantSet = false;
            GiantDropAll(Vector3.zero);
            EndFlight(giantVel);
            if (!NetworkPuppet)
            {
                if (giantWas != piece && ChessPieces.IsValid((int)giantWas)) { SetPiece(giantWas); if (PawnRushSkills != null) ResetSkill(); }
                Fx(SkillFxKind.GiantPawn, this, FeetPoint, FlatDir(facing), GiantEnds, 1f);
            }
        }

        // ---------------------------------------------------------------- the dive

        void GiantDiveStart(float s)
        {
            giantAct = GiantAct.Dive;
            giantActFor = 0f;
            giantLanded = false;
            if (giantMove.sqrMagnitude > 0.04f) giantFace = FlatDir(Vector3.RotateTowards(giantFace, giantMove.normalized, 60f * Mathf.Deg2Rad, 0f));
            Fx(SkillFxKind.GiantPawn, this, GiantFeet, giantFace, GiantDives, s);
        }

        /// <summary>It leans back, throws itself forward its own length and comes down flat on whoever is there.</summary>
        void GiantDiveStep(float s, float might, float dt, ref float bow, ref float dip)
        {
            float t = giantActFor;
            float far = GiantFeel.DiveFar * s;
            if (t < GiantFeel.DiveUp)
            {
                float k = GSoft(t / GiantFeel.DiveUp);
                bow = -18f * k;
                dip = 0.06f * k;
                giantVel = Vector3.MoveTowards(giantVel, giantFace * 1.5f, 30f * dt);
                return;
            }
            t -= GiantFeel.DiveUp;
            if (t < GiantFeel.DiveAir)
            {
                float k = t / GiantFeel.DiveAir;
                giantVel = giantFace * (far / GiantFeel.DiveAir);
                giantLift = 4f * k * (1f - k) * GiantFeel.DiveHigh * s;
                bow = Mathf.Lerp(-18f, 86f, Mathf.Clamp01(k * 1.15f) * Mathf.Clamp01(k * 1.15f));
                dip = Mathf.Lerp(0.06f, 0.13f, k);
                return;
            }
            t -= GiantFeel.DiveAir;
            giantLift = 0f;
            bow = 86f;
            dip = 0.13f;
            if (!giantLanded)
            {
                giantLanded = true;
                GiantSlam(s, might);
                Fx(SkillFxKind.GiantPawn, this, GiantFeet + giantFace * (0.4f * s), giantFace, GiantSlams, s);
            }
            if (t < GiantFeel.DiveSlide) { giantVel = giantFace * (0.7f * s * Mathf.Pow(1f - t / GiantFeel.DiveSlide, 2f)); return; }
            giantVel = Vector3.zero;
            t -= GiantFeel.DiveSlide + GiantFeel.DiveLie;
            if (t < 0f) return;
            float up = GSoft(t / GiantFeel.DiveRise);
            bow = Mathf.Lerp(86f, 0f, up);
            dip = Mathf.Lerp(0.13f, 0f, up);
            if (t >= GiantFeel.DiveRise) GiantIdle(0.1f);
        }

        /// <summary>Flat under its body, thrown all round it.</summary>
        void GiantSlam(float s, float might)
        {
            Vector3 g = GiantFeet, right = Vector3.Cross(Vector3.up, giantFace);
            foreach (var o in All)
            {
                if (!GiantReach(o)) continue;
                Vector3 d = o.bodies[0].position - g;
                if (d.y < -0.35f * s - 1f || d.y > 0.45f * s + 1f) continue;
                float along = Vector3.Dot(d, giantFace), across = Vector3.Dot(d, right);
                bool under = along > -0.3f * s && along < 0.85f * s && Mathf.Abs(across) < 0.27f * s + 0.3f;
                if (!Teams.AreEnemies(team, o.team))
                {
                    if (under) o.AddVelocity(right * (Mathf.Sign(across) * 5f) + Vector3.up * 2f);
                    continue;
                }
                if (under)
                {
                    giantHitAt[o] = Time.time;
                    if (!o.GiveCc(Cc4.Flat, 1.8f, this)) o.Knockdown("거인에게 깔림", 1.8f);
                    Fx(SkillFxKind.GiantPawn, o, o.Chest, Vector3.down, GiantHits, 2f);
                    continue;
                }
                Vector3 from = g + giantFace * Mathf.Clamp(along, -0.3f * s, 0.8f * s);
                Vector3 away = Flat(o.bodies[0].position - from);
                float gap = away.magnitude;
                if (gap > 1.15f * s) continue;
                float k = 1f - 0.45f * gap / (1.15f * s);
                GiantSend(o, FlatDir(away, giantFace) * ((9f + 12f * might) * k) + Vector3.up * ((6f + 7f * might) * k), 1.6f, "거인이 덮침");
            }
        }

        // ---------------------------------------------------------------- the hands

        /// <summary>It sweeps both hands along the floor before it: the nearest are taken, the rest swept aside.</summary>
        void GiantCatch(float s, float might)
        {
            Vector3 middle = GiantFeet + giantFace * (0.42f * s), right = Vector3.Cross(Vector3.up, giantFace);
            float reach = 0.36f * s + 0.6f;
            var near = new List<RagdollPawn>();
            foreach (var o in All)
            {
                if (!GiantReach(o) || !Teams.AreEnemies(team, o.team)) continue;
                Vector3 d = o.bodies[0].position - middle;
                if (d.y < -0.3f * s - 1.2f || d.y > 0.55f * s + 1f || Flat(d).magnitude > reach) continue;
                near.Add(o);
            }
            near.Sort((a, b) => Flat(a.bodies[0].position - middle).sqrMagnitude.CompareTo(Flat(b.bodies[0].position - middle).sqrMagnitude));
            int left = 0, righty = 0;
            foreach (var o in near)
            {
                bool toLeft = Vector3.Dot(o.bodies[0].position - middle, right) < 0f;
                if (toLeft ? left >= GiantFeel.HandHolds : righty >= GiantFeel.HandHolds) toLeft = !toLeft;
                int count = toLeft ? left : righty;
                if (count >= GiantFeel.HandHolds)
                {
                    Vector3 away = FlatDir(o.bodies[0].position - GiantFeet, giantFace);
                    GiantSend(o, away * (7f + 7f * might) + Vector3.up * (5f + 4f * might), 1.2f, "거인 손에 치임");
                    continue;
                }
                if (toLeft) left++; else righty++;
                o.LetGo(0.5f);
                o.ReleaseHolders(0.5f);
                IgnorePiece(o, true);
                giantHeld.Add(new GiantHeld { who = o, hand = toLeft ? 0 : 1, aside = right * (count == 0 ? -0.3f : 0.3f) });
                Fx(SkillFxKind.GiantPawn, o, o.Chest, giantFace, GiantTakes, s);
            }
        }

        /// <summary>The ones in its hands hang from them, limp, wherever they go.</summary>
        void GiantCarry(float dt)
        {
            if (giantHeld.Count == 0) return;
            float s = GiantScale;
            for (int i = giantHeld.Count - 1; i >= 0; i--)
            {
                var h = giantHeld[i];
                var o = h.who;
                if (o == null || o.NetworkPuppet || o.SkillUntargetable || o.Floating)
                {
                    if (o != null) IgnorePiece(o, false);
                    giantHeld.RemoveAt(i);
                    continue;
                }
                o.Knockdown("거인 손에 잡힘", 0.8f);
                Vector3 hand = GiantPoint(bodies[h.hand == 0 ? (int)BodyId.HandL : (int)BodyId.HandR].position);
                hand += giantFace * (0.05f * s) + Vector3.down * (0.13f * s) + h.aside;   // (under the glove, where everybody sees them kick)
                var chest = o.bodies[(int)BodyId.Chest];
                Vector3 v = Vector3.ClampMagnitude((hand - chest.position) * (0.4f / dt), 42f);
                foreach (var rb in o.bodies)
                    if (!rb.isKinematic) rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, v, rb == chest ? 1f : 0.35f);
            }
        }

        void GiantDropAll(Vector3 v)
        {
            foreach (var h in giantHeld)
            {
                var o = h.who;
                if (o == null) continue;
                IgnorePiece(o, false);
                if (v.sqrMagnitude > 36f) GiantSend(o, v + h.aside * 3f, 1.6f, "거인이 던짐");
                else { o.Knockdown("거인이 놓음", 0.8f); foreach (var rb in o.bodies) if (!rb.isKinematic) rb.linearVelocity = v; }
            }
            giantHeld.Clear();
        }

        // ---------------------------------------------------------------- whom it meets

        /// <summary>One it can do something to: not itself, not in its hands, not guarded, not another giant.</summary>
        bool GiantReach(RagdollPawn o)
        {
            if (o == null || o == this || o.NetworkPuppet || o.bodies == null || o.bodies.Length == 0 || o.bodies[0] == null || o.SkillUntargetable) return false;
            foreach (var h in giantHeld) if (h.who == o) return false;
            return true;
        }

        bool GiantStruckLately(RagdollPawn o, float seconds) => giantHitAt.TryGetValue(o, out var at) && Time.time - at < seconds;

        /// <summary>Down and off it goes.</summary>
        void GiantSend(RagdollPawn o, Vector3 v, float down, string cause)
        {
            giantHitAt[o] = Time.time;
            o.EndFlight();
            o.Knockdown(cause, down);
            o.Launch(v * Mathf.Sqrt(Mathf.Clamp(o.PushScale, 0.5f, 2f)));
            Fx(SkillFxKind.GiantPawn, o, o.Chest, v.normalized, GiantHits, 1f);
        }

        /// <summary>A foot, or both, on the floor: flat under it, up in the air round it.</summary>
        void GiantShock(Vector3 at, float flat, float round, float out_, float up, float high, string cause)
        {
            foreach (var o in All)
            {
                if (!GiantReach(o) || !Teams.AreEnemies(team, o.team)) continue;
                Vector3 d = o.bodies[0].position - at;
                if (d.y < -0.4f - high || d.y > 0.8f + high) continue;
                float gap = Flat(d).magnitude;
                if (gap < flat + 0.25f && d.y < 1.8f && o.State != PawnState.Ragdoll)
                {
                    if (GiantStruckLately(o, 0.9f)) continue;
                    giantHitAt[o] = Time.time;
                    if (!o.GiveCc(Cc4.Flat, 1.3f, this)) o.Knockdown(cause, 1.2f);
                    Fx(SkillFxKind.GiantPawn, o, o.Chest, Vector3.down, GiantHits, 2f);
                }
                else if (gap < round && o.Grounded && !GiantStruckLately(o, 0.9f))
                    GiantSend(o, FlatDir(d, giantFace) * out_ + Vector3.up * (up * (1f - 0.4f * gap / round)), 0.7f, cause);
            }
        }

        /// <summary>Whoever is in the way of its legs and body, at any height up to its head: enemies fly, its own are stood aside.</summary>
        void GiantBody(float s, float might, float dt)
        {
            if (s < 1.6f) return;
            Vector3 g = GiantFeet + Vector3.up * giantLift;
            float round = 0.17f * s + 0.35f, going = giantVel.magnitude;
            bool diving = giantAct == GiantAct.Dive && giantActFor > GiantFeel.DiveUp;
            foreach (var o in All)
            {
                if (!GiantReach(o)) continue;
                Vector3 d = o.bodies[0].position - g;
                if (d.y < -1f || d.y > 0.95f * s) continue;
                Vector3 flat = Flat(d);
                // Along its body while it dives, straight up otherwise.
                float along = diving ? Mathf.Clamp(Vector3.Dot(flat, giantFace), -0.2f * s, 0.65f * s) : 0f;
                Vector3 off = flat - giantFace * along;
                if (off.magnitude > round) continue;
                Vector3 away = FlatDir(off, Vector3.Cross(Vector3.up, giantFace));
                if (!Teams.AreEnemies(team, o.team))
                {
                    float out_ = Vector3.Dot(Flat(o.bodies[0].linearVelocity), away);
                    if (out_ < 3.5f) o.AddVelocity(away * (3.5f - out_));
                    continue;
                }
                if (GiantStruckLately(o, 0.55f)) continue;
                Vector3 v = away * (6f + 8f * might) + giantFace * (0.8f * going) + Vector3.up * (4.5f + 6.5f * might);
                GiantSend(o, v, 1.3f, "거인에게 치임");
            }
        }

        // ---------------------------------------------------------------- the hall round it

        /// <summary>What its body meets of the hall breaks: the word goes to every PC, each breaks its own.</summary>
        void GiantBreak(float s)
        {
            if (s < 3f) return;
            Vector3 g = GiantFeet;
            bool diving = giantAct == GiantAct.Dive && giantActFor > GiantFeel.DiveUp;
            foreach (var b in LateHelp.Breakables)
            {
                if (b == null || b.Broken || b.Low > g.y + 0.97f * s + giantLift || b.High < g.y) continue;
                Vector3 d = Flat(b.Foot - g);
                float along = diving ? Mathf.Clamp(Vector3.Dot(d, giantFace), -0.2f * s, 0.8f * s) : Mathf.Clamp(Vector3.Dot(d, giantFace), 0f, 0.1f * s);
                Vector3 off = d - giantFace * along;
                if (off.magnitude > b.Thick + 0.24f * s) continue;
                Vector3 push = (FlatDir(d, giantFace) * (3f + 0.35f * s) + giantVel * 0.6f).normalized;
                Fx(SkillFxKind.GiantPawn, null, b.Foot, push, GiantBreaks, s);
                break;   // (the list may change; the next step takes the next)
            }
        }

        static readonly RaycastHit[] giantHits = new RaycastHit[24];

        /// <summary>Solid to a giant: not a piece, not what it breaks.</summary>
        static bool GiantSolid(Collider c) => c != null && !c.isTrigger && !ColliderOwner.ContainsKey(c) && !(c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)
                                              && !LateHelp.IsBreakable(c);

        /// <summary>
        /// The ground of a giant <paramref name="s"/> times a pawn's size over <paramref name="at"/>: the course's, widened by its feet - a
        /// height field dilated by a cone - so it goes over a gap narrower than itself with a small sag and up a stair before its shin
        /// is at it. The same on every PC. Nothing under it: <paramref name="feet"/>.
        /// </summary>
        public static float GiantGround(Vector3 at, float feet, float s)
        {
            float reach = 0.4f * s, from = feet + Mathf.Clamp(0.42f * s, 0.5f, 6.5f), best = float.NegativeInfinity;
            int rings = s > 5f ? 4 : 3;
            for (int ring = 0; ring < rings; ring++)
            {
                float r = reach * ring / (rings - 1);
                int n = ring == 0 ? 1 : 4 + 3 * ring;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 0.5f * ring) * Mathf.PI * 2f / n;
                    var o = new Vector3(at.x + r * Mathf.Cos(a), from, at.z + r * Mathf.Sin(a));
                    int hits = Physics.RaycastNonAlloc(o, Vector3.down, giantHits, from - feet + 3.2f, ~0, QueryTriggerInteraction.Ignore);
                    float y = float.NegativeInfinity;
                    for (int k = 0; k < hits; k++)
                        if (giantHits[k].point.y > y && giantHits[k].normal.y > 0.35f && GiantSolid(giantHits[k].collider)) y = giantHits[k].point.y;
                    y -= 0.5f * r;
                    if (y > best) best = y;
                }
            }
            return float.IsNegativeInfinity(best) ? feet : best;
        }

        /// <summary>Its way from <paramref name="a"/> to <paramref name="b"/>: along the hall's walls, not through them.</summary>
        Vector3 GiantThrough(Vector3 a, Vector3 b, float s, ref Vector3 v)
        {
            float round = 0.15f * s;
            var hall = LateHelp.Hall;
            if (hall != null && s > 2f)
            {
                Vector3 l = hall.InverseTransformPoint(b);
                var box = LateHelp.HallBox;
                float x = Mathf.Clamp(l.x, box.min.x + round + 0.3f, box.max.x - round - 0.3f), z = Mathf.Min(l.z, box.max.z - round - 0.3f);
                if (GiantAge > 1.5f) z = Mathf.Max(z, Mathf.Min(box.min.z + round, l.z + 0.3f));
                b = hall.TransformPoint(new Vector3(x, l.y, z));
            }
            Vector3 go = Flat(b - a);
            float far = go.magnitude;
            if (far < 1e-4f) return b;
            Vector3 dir = go / far, o = new Vector3(a.x, giantFloor + Mathf.Max(0.5f, 0.45f * s), a.z);
            int n = Physics.SphereCastNonAlloc(o - dir * 0.3f, round, dir, giantHits, far + 0.35f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = giantHits[i];
                if (h.distance <= 0f || !GiantSolid(h.collider)) continue;
                Vector3 normal = Flat(h.normal);
                if (normal.sqrMagnitude < 0.05f) continue;
                normal.Normalize();
                float into = Vector3.Dot(go, normal);
                if (into >= 0f) continue;
                go -= normal * into;
                float vin = Vector3.Dot(v, normal);
                if (vin < 0f && giantAct == GiantAct.Dive) v -= normal * vin;
            }
            Vector3 r = a + go;
            r.y = b.y;
            return r;
        }

        // ---------------------------------------------------------------- how it holds itself

        /// <summary>The giant's own pose, over every other (Pose): heavy steps from side to side, arms that swing like clubs, the
        /// dive's reach, the hands along the floor and what they hold.</summary>
        void GiantPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head,
                       ref Quaternion thighL, ref Quaternion thighR, ref Quaternion footL, ref Quaternion footR)
        {
            if (seventhRun > 0.01f && State == PawnState.Active)
            {
                // The 7th rank ploughs on: head down, chest far forward, the more the longer it runs.
                chest = Quaternion.Slerp(chest, chest * Quaternion.Euler(30f, 0f, 0f), seventhRun);
                head = Quaternion.Slerp(head, head * Quaternion.Euler(-14f, 0f, 0f), seventhRun);
            }
            RushPose(ref armL, ref armR, ref chest, ref head, ref thighL, ref thighR, ref footL, ref footR);
            if (!GiantNow || !giantSet || State == PawnState.Ragdoll) return;
            float n = giantSpeedN, sin = Mathf.Sin(giantGait), t = giantActFor, breath = Mathf.Sin(Time.time * 2.1f);
            Quaternion Arm(bool left, Vector3 to)
            {
                if (left) to.x = -to.x;
                return Quaternion.FromToRotation(left ? Vector3.left : Vector3.right, to.normalized);
            }
            float a = 40f * n;
            thighL = Quaternion.Euler(-a * sin, 0f, 0f);
            thighR = Quaternion.Euler(a * sin, 0f, 0f);
            footL = Quaternion.Euler(0.7f * a * sin, 0f, 0f);
            footR = Quaternion.Euler(-0.7f * a * sin, 0f, 0f);
            // The left leg forward (sin > 0): the weight goes onto it, the right shoulder comes forward.
            chest = Quaternion.Euler(6f + 7f * n + 1.5f * breath, -13f * n * sin, 7f * n * Mathf.Cos(giantGait));
            head = Quaternion.Euler(-4f - 5f * n, 9f * n * sin, -4f * n * Mathf.Cos(giantGait));
            float fore = 0.75f * n * sin;
            armL = Arm(true, new Vector3(0.62f, -0.75f, -fore + 0.12f));
            armR = Arm(false, new Vector3(0.62f, -0.75f, fore + 0.12f));

            switch (giantAct)
            {
                case GiantAct.Walk:
                    if (GiantAge < GiantFeel.Grow + 0.35f)
                    {
                        // The roar as it swells: chest out, arms flung wide.
                        float k = Mathf.Clamp01(GiantAge / 0.35f) * Mathf.Clamp01((GiantFeel.Grow + 0.35f - GiantAge) / 0.35f);
                        chest = Quaternion.Slerp(chest, Quaternion.Euler(-20f, 0f, 0f), k);
                        head = Quaternion.Slerp(head, Quaternion.Euler(-24f, 0f, 5f * Mathf.Sin(Time.time * 40f)), k);
                        armL = Quaternion.Slerp(armL, Arm(true, new Vector3(0.9f, 0.35f, 0.25f)), k);
                        armR = Quaternion.Slerp(armR, Arm(false, new Vector3(0.9f, 0.35f, 0.25f)), k);
                    }
                    break;
                case GiantAct.Jump:
                {
                    float up = Mathf.Clamp01(giantLift / Mathf.Max(0.1f, 0.12f * GiantScale));
                    thighL = Quaternion.Slerp(thighL, Quaternion.Euler(-34f, 0f, -8f), up);
                    thighR = Quaternion.Slerp(thighR, Quaternion.Euler(-10f, 0f, 8f), up);
                    armL = Quaternion.Slerp(armL, Arm(true, new Vector3(0.8f, 0.6f, 0.1f)), up);
                    armR = Quaternion.Slerp(armR, Arm(false, new Vector3(0.8f, 0.6f, 0.1f)), up);
                    break;
                }
                case GiantAct.Dive:
                {
                    float fly = Mathf.Clamp01((t - 0.1f) / 0.3f);
                    float back = Mathf.Clamp01((t - GiantFeel.DiveUp - GiantFeel.DiveAir - GiantFeel.DiveSlide - GiantFeel.DiveLie) / GiantFeel.DiveRise);
                    fly *= 1f - back;
                    // Arms out ahead of its head (up along its body once it lies on the air).
                    armL = Quaternion.Slerp(armL, Arm(true, new Vector3(0.3f, 1f, 0.12f)), fly);
                    armR = Quaternion.Slerp(armR, Arm(false, new Vector3(0.3f, 1f, 0.12f)), fly);
                    chest = Quaternion.Slerp(chest, Quaternion.Euler(-8f, 0f, 0f), fly);
                    head = Quaternion.Slerp(head, Quaternion.Euler(-30f, 0f, 0f), fly);
                    float kick = 14f * Mathf.Sin(Time.time * 16f) * fly;
                    thighL = Quaternion.Slerp(thighL, Quaternion.Euler(12f + kick, 0f, -8f), fly);
                    thighR = Quaternion.Slerp(thighR, Quaternion.Euler(12f - kick, 0f, 8f), fly);
                    break;
                }
                case GiantAct.Grab:
                {
                    float down = GSoft(t / GiantFeel.GrabDown), k = GSoft((t - GiantFeel.GrabDown) / GiantFeel.GrabUp);
                    float reach = down * (1f - k);
                    chest = Quaternion.Slerp(chest, Quaternion.Euler(38f, 0f, 0f), reach);
                    // Wide first, together along the floor.
                    Vector3 sweep = new Vector3(Mathf.Lerp(0.9f, 0.18f, down), -0.35f, 0.9f), hold = new Vector3(0.62f, -0.5f, 0.66f);
                    armL = Quaternion.Slerp(armL, Arm(true, Vector3.Lerp(sweep, hold, k)), Mathf.Max(down, k));
                    armR = Quaternion.Slerp(armR, Arm(false, Vector3.Lerp(sweep, hold, k)), Mathf.Max(down, k));
                    if (k > 0f && giantHeld.Count > 0)
                    {
                        // Shaking what it has.
                        chest *= Quaternion.Euler(0f, 9f * k * Mathf.Sin(Time.time * 7f), 0f);
                    }
                    break;
                }
                case GiantAct.Throw:
                {
                    float up = GSoft(t / GiantFeel.ThrowUp), k = Mathf.Clamp01((t - GiantFeel.ThrowUp) / GiantFeel.ThrowOut);
                    Vector3 high = new Vector3(0.4f, 1f, -0.15f), out_ = new Vector3(0.25f, -0.25f, 1f);
                    Vector3 to = k > 0f ? Vector3.Slerp(high, out_, Mathf.Clamp01(k * 3f)) : Vector3.Slerp(new Vector3(0.62f, -0.5f, 0.66f), high, up);
                    armL = Arm(true, to);
                    armR = Arm(false, to);
                    break;
                }
            }
        }
    }
}
