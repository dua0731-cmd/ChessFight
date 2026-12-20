using System;
using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // One smart bot's pilot on the eyes (Tools/BotPlay/EYES_SPEC.md "EyesPilot", step 1, 2026-12-17; only with -botEyes).
    //
    // Every step it steers like the route bot - at a point 2.5-4 m on along its route, with a slow wobble, sprinting while
    // its stamina lasts - and carries out its plan. Every 0.1 s it plans again: it walks its route ahead in the eyes (up to
    // 14 m, or its lookahead in seconds at a sprint), in 0.05 s steps, on the floors the eyes report at those times, with a
    // standing pawn's capsule checked against every mover: a floor that ends is jumped (or jumped and dived at the top of the
    // jump) when the jump lands; a mover low enough to clear is hopped 0.15-0.25 s before it comes; anything else that
    // touches the capsule fails the walk. A walk is good when it comes to a safe stop past what it crossed (1 m past the
    // last danger, floor under it, nothing touching it for 1.5 s) or to the end of what it looks at. It tries going now,
    // then walking up to the last safe spot before the first danger, then waiting where it stands for 0.2-6 s (the smallest
    // wait that works, where the spot stays safe until the go + 0.5 s), then backing off up to 6 m to a safe spot; with
    // nothing it goes on by the route bot's rules (eyes_stuck).
    //
    // The person: a new plan takes effect after its reaction (0.18-0.35 s); a go after a wait is off by a normal spread
    // (0.05-0.2 s) and an early one can be hit; its capsule is 0.1-0.4 m wider (people_fit's generic keys under -botPeople,
    // else the persona's). A go it has started is kept unless a hit comes within 0.6 s and it can back off.
    public sealed class EyesPilot
    {
        // Hold: nothing works yet but the spot stays safe - it stands and keeps looking (up to HoldMax, then Stuck).
        public enum Kind { None, Go, Approach, Wait, Retreat, Stuck, Hold }
        public enum Act { None, Jump, Hop, Dive }

        // the game's own jump and dive (RoyalVaultRules, from PawnRushPhysicsParams)
        static readonly float Up = (float)RoyalVaultRules.JumpUpSpeed;
        static readonly float GRise = (float)RoyalVaultRules.RiseGravity, GFall = (float)RoyalVaultRules.FallGravity;
        public static readonly float Apex = (float)(RoyalVaultRules.JumpUpSpeed / RoyalVaultRules.RiseGravity);
        static readonly float DiveBoost = (float)RoyalVaultRules.DiveBoost, DiveLift = (float)(RoyalVaultRules.DiveLift / 4.0);
        static readonly float DiveMax = (float)RoyalVaultRules.DiveMaxSpeed;
        static readonly float LeapRise = (float)RoyalVaultRules.JumpApex - .1f;
        // (Accel: the pawn's own is 22, but its hips lag the anchor - from a stand they make 3.2 m/s in 0.2 s, r7_f2 recordings)
        public const float Run = 2.5f, Sprint = 3.6f, Accel = 18f;
        public const float Radius = .35f, Height = 1.8f, Lift = .15f;
        const float StepUp = .35f, DropDown = .6f, Spacing = .25f, ProbeMax = 14f, NearRadius = 20f;
        const double Dt = .05, ReplanEvery = .1, StandSeconds = 1.5, MaxDelay = 6.0, AfterGo = .5, DiveDown = .9, CommitHit = .6;
        const float PastDanger = 1f, ApproachMin = .5f, RetreatMax = 6f;
        const double HoldMax = 20.0, NoHoldAfter = 5.0;
        const float JumpCooldown = 1.1f, BlockedSpeed = .6f, BlockedSeconds = .5f;
        static readonly double[] Delays = MakeDelays();
        static readonly double[] HopLeads = { .2, .15, .25 };
        static readonly double[] RiseLeads = { 0.0, .1, .2, .3 };
        // m over the feet a hop keeps them above for 0.3 s (the jump's own curve): a mover lower than this is hopped
        public static readonly float HopClear = HopClearance(.3f);

        sealed class Plan
        {
            public Kind Kind = Kind.None;
            public double GoAt;
            public Vector3 Spot;
            public string Cause = "";
            public float Gap, FirstRise;
            public Act First;
            public Vector3 FirstAt;
            public double FirstT;
            public float FirstV;           // a leap over a gap: the speed over the ground it took off at in the eyes
            public bool Crossed, Boards;
            public Plan Copy() => (Plan)MemberwiseClone();
        }

        struct St
        {
            public Vector3 P;              // feet
            public float Vy, Vh;
            public bool Air, Dove, WantDive;
            public double T, AirT0, DownUntil;
            public float TakeoffY;
            public Vector3 AirDir;
            public Vector3 Vc;             // in the air: the speed of what it jumped off (the pawn keeps it, RagdollPawn carryVel)
            public BotEyes.Mover Ground;
            public int Idx;
        }

        struct Outcome
        {
            public bool Ok;
            public double FailT;
            public string Cause, What;
            public Act First;
            public Vector3 FirstAt;
            public double FirstT;
            public float Gap, Rise, FirstV;
            public bool Crossed, Boards;
        }

        readonly BotEyes eyes;
        readonly BotWorld world;
        readonly string name;
        readonly System.Random rng;
        public readonly float Reaction, Noise, Margin, Look;
        public readonly string PersonFrom;
        readonly float carrot, wobblePhase;
        readonly int carrotSteps;
        readonly List<BotEyes.Mover> near = new List<BotEyes.Mover>();
        readonly List<Vector3> dense = new List<Vector3>();
        float[] floors = new float[128];
        List<Vector3> route;
        float along;
        Vector3 target;
        float rad = Radius, vmax = Run, probeLen = ProbeMax;
        Plan active = new Plan(), pending;
        double pendingAt, nextPlan, goNoise, nextSearch, quietUntil, nextStuckLog, nextEdgeLog, holdSince = -1, noHoldUntil;
        // the last own jump, for its eyes_land line
        bool landPending;
        Vector3 jumpFeet;
        float jumpOwnV, jumpPlanV, jumpPlanGap, ownSpeed;
        bool sprinting;
        double jumpAt = -9, diveAt = -1, lastJump = -9;
        float blockedFor;
        Vector3 airDir = Vector3.forward;
        string jumpWhy = "";
        readonly St[] hist = new St[8];
        int histN, histHead;

        public int Plans, Goes, Waits, Approaches, Retreats, Stucks, Holds, Jumps, Dives, Hops, Reactive, EdgeStops, Commits, Leaps, Lands, LandFalls;
        public float WaitSeconds;
        public string Intent = "다음 구간으로";
        public bool RouteRules => active.Kind == Kind.Stuck;
        public int Section = -1;

        public EyesPilot(BotWorld world, string name, BotPersona p, int seed)
        {
            this.world = world;
            eyes = world.Eyes;
            this.name = name;
            // its own stream: nothing the flags-off play draws changes
            rng = new System.Random(unchecked(seed * 7349 + 101));
            float reaction = p.Reaction, noise = p.TimingNoise, margin = p.Margin, look = p.Lookahead;
            PersonFrom = "persona";
            var people = world.People;
            if (people != null)
            {
                float s = people.Skill(people.Start(p.Skill));
                reaction = people.Generic("reaction", s, reaction);
                noise = people.Generic("timing_noise", s, noise);
                margin = people.Generic("margin", s, margin);
                look = people.Generic("lookahead", s, look);
                PersonFrom = "people_" + people.Mode;
            }
            Reaction = Mathf.Clamp(reaction, .18f, .35f);
            Noise = Mathf.Clamp(noise, .05f, .2f);
            Margin = Mathf.Clamp(margin, .1f, .4f);
            Look = Mathf.Clamp(look, 2f, 4f);
            carrot = 2.5f + 1.5f * (float)rng.NextDouble();
            carrotSteps = Mathf.RoundToInt(carrot / Spacing);
            wobblePhase = (float)rng.NextDouble() * 100f;
        }

        static double[] MakeDelays()
        {
            var list = new List<double>();
            for (int i = 0; i <= 10; i++) list.Add(i * .2);
            for (int i = 1; i <= 8; i++) list.Add(2.0 + i * .5);
            return list.ToArray();
        }

        static float HopClearance(float window)
        {
            float apexH = Up * Up / (2f * GRise), lo = 0f, hi = apexH;
            for (int i = 0; i < 40; i++)
            {
                float h = (lo + hi) * .5f;
                float s1 = (Up - Mathf.Sqrt(Mathf.Max(0f, Up * Up - 2f * GRise * h))) / GRise;
                float s2 = Apex + Mathf.Sqrt(2f * Mathf.Max(0f, apexH - h) / GFall);
                if (s2 - s1 > window) lo = h;
                else hi = h;
            }
            return lo;
        }

        // The reach numbers the plans use (logged once a match in eyes_info).
        public static string ReachText() =>
            $"jump_reach_run={RoyalVaultRules.JumpReach(0, Run):0.##} jump_reach_sprint={RoyalVaultRules.JumpReach(0, Sprint):0.##} " +
            $"dive_reach_sprint_apex={RoyalVaultRules.JumpDiveReach(0, Sprint, Apex):0.##} dive_reach_sprint_0.2={RoyalVaultRules.JumpDiveReach(0, Sprint):0.##} " +
            $"jump_reach_sprint_up0.5={RoyalVaultRules.JumpReach(.5, Sprint):0.##} apex_s={Apex:0.###} apex_m={RoyalVaultRules.JumpApex:0.###} hop_clear={HopClear:0.##}";

        public static string KindName(Kind k) => k.ToString().ToLowerInvariant();

        public void Reset(string why)
        {
            if (landPending)
            {
                landPending = false;
                LandFalls++;
                world.Line("eyes_land")?.S("bot", name).I("sec", Section).S("why", jumpWhy).S("on", why).F("plan_gap", jumpPlanGap, "0.##")
                     .F("plan_v", jumpPlanV, "0.##").F("own_v", jumpOwnV, "0.##").V("from", jumpFeet).End();
            }
            active = new Plan();
            pending = null;
            diveAt = -1;
            histN = 0;
            blockedFor = 0f;
            nextPlan = 0;
            quietUntil = 0;
        }

        // ------------------------------------------------------------------ every step

        // route / along: the runner's route for the bot now and its metres along it; target: the runner's own target (where
        // to head past the route's end).
        public PawnInput Step(RagdollPawn pawn, List<Vector3> route, float along, Vector3 target, int section, double T, float clock,
                              float dt, out bool dived, out bool jumped)
        {
            dived = jumped = false;
            this.route = route;
            this.along = along;
            this.target = target;
            Section = section;
            var input = new PawnInput();
            Vector3 hips = pawn.Hips.position;
            Vector3 v = pawn.Hips.linearVelocity;
            float speed = new Vector2(v.x, v.z).magnitude;
            Vector3 feet = hips - Vector3.up * pawn.standHeight;
            BotEyes.Mover ground = null;
            if (pawn.Grounded && eyes.FloorAt(near, feet, T, out float fy, out var fm) && Mathf.Abs(fy - feet.y) < .35f)
            {
                feet.y = fy;
                ground = fm;
            }
            {
                var own = Flat(v);
                if (ground != null) own -= GroundVel(ground, feet, T);
                ownSpeed = own.magnitude;
            }
            float stamina = pawn.Stamina;
            if (sprinting && stamina < .25f) sprinting = false;
            else if (!sprinting && stamina > .6f) sprinting = true;
            Vector3 dir = Heading(hips, clock);

            // in the air after its own jump: on along the jump's line, the dive on time
            if (T - jumpAt < 2.0 && (!pawn.Grounded || T - jumpAt < .25))
            {
                input.move = airDir;
                input.aim = airDir.sqrMagnitude > .01f ? airDir : dir;
                input.sprint = sprinting && airDir.sqrMagnitude > .01f;
                if (diveAt > 0 && T >= diveAt && !pawn.Grounded)
                {
                    input.shove = true;
                    diveAt = -1;
                    dived = true;
                    Dives++;
                    world.Line("eyes_dive")?.S("bot", name).I("sec", Section).S("why", jumpWhy).F("after_s", (float)(T - jumpAt), "0.###")
                         .V("pos", hips).End();
                }
                return input;
            }
            diveAt = -1;
            if (landPending && pawn.Grounded)
            {
                landPending = false;
                Lands++;
                world.Line("eyes_land")?.S("bot", name).I("sec", Section).S("why", jumpWhy).S("on", ground != null ? ground.Type : "static")
                     .F("plan_gap", jumpPlanGap, "0.##").F("dist", Flat(feet - jumpFeet).magnitude, "0.##").F("dy", feet.y - jumpFeet.y, "0.##")
                     .F("air_s", (float)(T - jumpAt), "0.##").F("plan_v", jumpPlanV, "0.##").F("own_v", jumpOwnV, "0.##").V("from", jumpFeet)
                     .V("pos", feet).End();
            }
            // the reflex hop: a low sweeper about to reach it (in about 0.2 s) is hopped, whatever the plan - waiting, a hop
            // where it stands; on the move, one along its way
            if (pawn.Grounded && pawn.State == PawnState.Active && T - lastJump > .6 && LowSweeperComing(feet, v, ground, T))
            {
                var hopDir = speed > .5f ? Flat(v).normalized : Vector3.zero;
                Jump(ref input, hopDir, T, feet, false, "hop_reflex");
                input.move = hopDir;
                input.aim = dir;
                input.sprint = sprinting && speed > .5f;
                jumped = true;
                return input;
            }
            if (T >= nextPlan && pawn.Grounded)
            {
                nextPlan = T + ReplanEvery;
                Replan(T, feet, ground, speed);
            }
            Adopt(T, feet);
            if (active.Kind == Kind.Wait && T >= active.GoAt + goNoise)
            {
                // the wait is over: go (the plan's own details, the latest look's)
                var was = active.Kind;
                active = active.Copy();
                active.Kind = Kind.Go;
                OnAdopt(T, feet, was, "wait_over");
            }

            switch (active.Kind)
            {
                case Kind.None:
                    input.aim = dir;
                    Intent = "다음 구간으로";
                    break;
                case Kind.Wait:
                case Kind.Hold:
                    input.aim = dir;
                    Intent = "장애물 기다리기";
                    WaitSeconds += dt;
                    if (ground == null && Flat(active.Spot - feet).magnitude > .5f)
                    {
                        var back = Flat(active.Spot - feet).normalized;
                        input.move = back;
                        input.aim = back;
                    }
                    break;
                case Kind.Approach:
                case Kind.Retreat:
                {
                    bool retreat = active.Kind == Kind.Retreat;
                    Intent = retreat ? "물러서기" : "장애물 기다리기";
                    var to = Flat(active.Spot - feet);
                    float d = to.magnitude;
                    if (d < .35f)
                    {
                        input.aim = dir;
                        WaitSeconds += dt;
                        break;
                    }
                    var w = to / d;
                    input.move = w;
                    input.aim = w;
                    input.sprint = sprinting && !retreat && d > 2f;
                    if (!pawn.Grounded) break;
                    if (EdgeAhead(feet, w, T, speed)) { Stop(ref input, T, feet, "approach"); break; }
                    ReactiveJump(ref input, pawn, feet, w, T, dt, speed, ref jumped);
                    break;
                }
                case Kind.Stuck:
                    Intent = "다음 구간으로";
                    break;
                default:
                    GoStep(ref input, pawn, feet, ground, dir, T, dt, speed, ref jumped);
                    break;
            }
            return input;
        }

        void GoStep(ref PawnInput input, RagdollPawn pawn, Vector3 feet, BotEyes.Mover ground, Vector3 dir, double T, float dt, float speed, ref bool jumped)
        {
            input.move = dir;
            input.aim = dir;
            input.sprint = sprinting;
            Intent = active.First == Act.Dive ? "다이브로 건너기"
                   : active.First == Act.Jump || active.First == Act.Hop ? "뛰어넘기"
                   : active.Boards || ground != null ? "올라타기"
                   : active.Crossed ? "건너기" : "다음 구간으로";
            if (!pawn.Grounded || pawn.State != PawnState.Active) return;
            if (active.First == Act.Hop && T >= active.FirstT - .02 && T - lastJump > .5)
            {
                Jump(ref input, dir, T, feet, false, "hop");
                jumped = true;
                return;
            }
            bool leap = (active.First == Act.Jump || active.First == Act.Dive) && Flat(active.FirstAt - feet).magnitude < 1.2f;
            // (a leap over a gap is taken at the speed the eyes took it at, or not: running on, or a look at the edge itself)
            var ownV = Flat(pawn.Hips.linearVelocity);
            if (ground != null) ownV -= GroundVel(ground, feet, T);
            float along = Vector3.Dot(ownV, dir);
            bool fast = along >= active.FirstV - .35f;
            if (EdgeAhead(feet, dir, T, speed))
            {
                if (leap && fast)
                {
                    Jump(ref input, dir, T, feet, active.First == Act.Dive, "gap");
                    jumped = true;
                    return;
                }
                if (EdgeLeap(feet, ground, dir, T, along, out bool dive))
                {
                    Jump(ref input, dir, T, feet, dive, "edge");
                    jumped = true;
                    return;
                }
                Stop(ref input, T, feet, "go");
                return;
            }
            if (leap && fast && Vector3.Dot(Flat(active.FirstAt - feet), dir) <= .15f && T - lastJump > .5)
            {
                Jump(ref input, dir, T, feet, active.First == Act.Dive, "rise");
                jumped = true;
                return;
            }
            ReactiveJump(ref input, pawn, feet, dir, T, dt, speed, ref jumped);
        }

        // No floor where it would be next: it stands (a jump it cannot make is not tried) and looks again at once.
        void Stop(ref PawnInput input, double T, Vector3 feet, string during)
        {
            input.move = Vector3.zero;
            input.sprint = false;
            EdgeStops++;
            nextPlan = Math.Min(nextPlan, T);
            if (T < nextEdgeLog) return;
            nextEdgeLog = T + 3.0;
            world.Line("eyes_edge")?.S("bot", name).I("sec", Section).S("during", during).V("pos", feet).End();
        }

        void Jump(ref PawnInput input, Vector3 dir, double T, Vector3 feet, bool dive, string why)
        {
            input.jump = true;
            jumpAt = lastJump = T;
            airDir = dir;
            diveAt = dive ? T + Apex : -1;
            jumpWhy = why;
            blockedFor = 0f;
            Jumps++;
            landPending = true;
            jumpFeet = feet;
            jumpOwnV = ownSpeed;
            jumpPlanV = why == "gap" || why == "rise" ? active.FirstV : 0f;
            jumpPlanGap = why == "gap" ? active.Gap : 0f;
            if (why == "hop" || why == "hop_reflex") Hops++;
            if (why == "gap" || why == "rise") Leaps++;
            float rise = why == "gap" || why == "rise" ? active.FirstRise : 0f;
            world.Line("eyes_jump")?.S("bot", name).I("sec", Section).S("why", why).B("dive", dive).F("gap", why == "gap" ? active.Gap : 0f, "0.##")
                 .F("rise", rise, "0.##").F("reach", (float)RoyalVaultRules.JumpReach(rise, vmax), "0.##")
                 .F("dive_reach", (float)RoyalVaultRules.JumpDiveReach(rise, vmax, Apex), "0.##").F("v", vmax, "0.#")
                 .F("own_v", ownSpeed, "0.##").F("plan_v", jumpPlanV, "0.##").S("cause", active.Cause).V("pos", feet).End();
        }

        // The route bot's own jumps: blocked half a second, a lip in front with room over it, the route climbing.
        void ReactiveJump(ref PawnInput input, RagdollPawn pawn, Vector3 feet, Vector3 dir, double T, float dt, float speed, ref bool jumped)
        {
            blockedFor = speed < BlockedSpeed ? blockedFor + dt : 0f;
            if (T - lastJump < JumpCooldown) return;
            string why = null;
            if (blockedFor > BlockedSeconds) why = "blocked";
            else if (SolidHit(feet + Vector3.up * .2f, dir, 1.1f) && !SolidHit(feet + Vector3.up * 1.2f, dir, 1.1f)) why = "ledge";
            else
            {
                var c = PointAt(along + carrot);
                if (c.y - feet.y > 1.2f + pawn.standHeight && Flat(c - feet).magnitude < 3f) why = "climb";
            }
            if (why == null) return;
            Jump(ref input, dir, T, feet, false, why);
            jumped = true;
            Reactive++;
        }

        static readonly RaycastHit[] rayHits = new RaycastHit[8];
        static readonly double[] ReflexLeads = { .2, .15 };

        // The course's own lip in front (a mover's side is the plans' business, not a reflex's).
        bool SolidHit(Vector3 from, Vector3 dir, float length)
        {
            int n = Physics.RaycastNonAlloc(from, dir, rayHits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = rayHits[i].collider;
                if (c != null && !eyes.IsMover(c) && c.GetComponentInParent<RagdollPawn>() == null) return true;
            }
            return false;
        }

        // A mover low enough to hop that meets the capsule about 0.2 s from now: one coming to where it stands, or one across
        // where its speed takes it that is higher than a step (a lower top is walked onto).
        bool LowSweeperComing(Vector3 feet, Vector3 v, BotEyes.Mover ground, double T)
        {
            var flat = Flat(v);
            foreach (double k in ReflexLeads)
            {
                var hit = eyes.Overlap(near, feet, T + k, Radius + .1f, Height, Lift, ground, out float top);
                if (hit != null && top - feet.y <= HopClear && top - feet.y > .05f) return true;
                if (flat.sqrMagnitude < .25f) continue;
                hit = eyes.Overlap(near, feet + flat * (float)k, T + k, Radius + .1f, Height, Lift, ground, out top);
                if (hit != null && top - feet.y <= HopClear && top - feet.y > StepUp) return true;
            }
            return false;
        }

        // No floor a body's half and this frame's step ahead.
        bool EdgeAhead(Vector3 feet, Vector3 dir, double T, float speed)
        {
            if (speed < .3f) return false;
            var p = feet + dir * (.35f + speed * .05f);
            return !eyes.FloorAt(near, p, T + .1, out _, out _);
        }

        // At an edge the plan did not jump: a jump (or a jump and a dive) from here at the speed it has, landing somewhere that
        // stays safe for a second.
        bool EdgeLeap(Vector3 feet, BotEyes.Mover ground, Vector3 dir, double T, float v, out bool dive)
        {
            dive = false;
            var s = new St { P = feet, T = T, Vh = Mathf.Max(0f, v), Ground = ground };
            var o = new Outcome();
            if (!Leap(ref s, dir, ref o)) return false;
            if (StandUntil(s, 1.0) < s.T + 1.0 - 1e-6) return false;
            dive = o.First == Act.Dive;
            return true;
        }

        // Some floor within a plain jump ahead.
        bool CanLeap(Vector3 feet, Vector3 dir, double T)
        {
            float reach = (float)RoyalVaultRules.JumpReach(0, vmax);
            for (float k = .8f; k <= reach + 1e-3f; k += .2f)
            {
                var p = feet + dir * k;
                if (eyes.FloorAt(near, p, T + k / vmax, out float y, out _) && y >= feet.y - 2.5f && y <= feet.y + .6f) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the route

        Vector3 Heading(Vector3 hips, float clock)
        {
            var c = PointAt(along + carrot);
            var flat = Flat(c - hips);
            var d = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward;
            float wobble = Mathf.Sin((clock + wobblePhase) * .35f * Mathf.PI * 2f) * 6f;
            return Quaternion.Euler(0f, wobble, 0f) * d;
        }

        // The route at `metres` (before its start: back along its first leg; past its end: on toward the runner's target).
        Vector3 PointAt(float metres)
        {
            if (route == null || route.Count == 0) return target;
            if (route.Count == 1) return route[0];
            if (metres <= 0f)
            {
                var back = Flat(route[0] - route[1]);
                return route[0] + (back.sqrMagnitude > 1e-6f ? back.normalized : Vector3.zero) * -metres;
            }
            float walked = 0f;
            for (int i = 1; i < route.Count; i++)
            {
                float len = Vector3.Distance(route[i - 1], route[i]);
                if (walked + len >= metres && len > 1e-4f) return Vector3.Lerp(route[i - 1], route[i], (metres - walked) / len);
                walked += len;
            }
            var end = route[route.Count - 1];
            var on = Flat(target - end);
            if (on.sqrMagnitude < .01f) on = Flat(end - route[route.Count - 2]);
            return end + (on.sqrMagnitude > 1e-6f ? on.normalized : Vector3.zero) * (metres - walked);
        }

        void BuildDense()
        {
            dense.Clear();
            float need = probeLen + carrot + 1f;
            for (float m = 0f; m <= need + 1e-3f; m += Spacing) dense.Add(PointAt(along + m));
        }

        int NearestDense(Vector3 p, int from)
        {
            int lo = from < 0 ? 0 : Mathf.Max(0, from - 4), hi = from < 0 ? dense.Count - 1 : Mathf.Min(dense.Count - 1, from + 12);
            int best = lo;
            float bd = float.MaxValue;
            for (int i = lo; i <= hi; i++)
            {
                float dx = dense[i].x - p.x, dz = dense[i].z - p.z, d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        Vector3 SimDir(in St s)
        {
            int ci = Mathf.Min(dense.Count - 1, s.Idx + carrotSteps);
            var d = Flat(dense[ci] - s.P);
            if (d.sqrMagnitude < 1e-4f) d = Flat(dense[dense.Count - 1] - dense[0]);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        // ------------------------------------------------------------------ planning

        void Replan(double now, Vector3 feet, BotEyes.Mover ground, float speed)
        {
            eyes.Near(feet, NearRadius, near);
            rad = Radius + Margin;
            vmax = sprinting ? Sprint : Run;
            probeLen = Mathf.Min(ProbeMax, Look * Sprint);
            BuildDense();
            var start = new St { P = feet, T = now, Vh = speed, Ground = ground };
            bool moving = active.Kind == Kind.Go || active.Kind == Kind.Stuck || active.Kind == Kind.None
                          || ((active.Kind == Kind.Approach || active.Kind == Kind.Retreat) && speed > 1f);
            double dGo = moving ? 0.0 : Reaction;
            var go = SimFrom(start, dGo);
            if (go.Ok && (dGo <= 0.0 || StandUntil(start, dGo) >= now + dGo))
            {
                Propose(FromOutcome(Kind.Go, go), now, feet);
                return;
            }
            // a go under way is kept unless a mover's hit comes within 0.6 s (and it can back off: below); a floor that ends
            // where it cannot be jumped is not run at
            if (active.Kind == Kind.Go && go.FailT - now >= CommitHit && !StaticCause(go.Cause))
            {
                var keep = FromOutcome(Kind.Go, go);
                keep.Cause = go.Cause;
                Refresh(active, keep);
                pending = null;
                Commits++;
                return;
            }
            // up to the last safe spot before what is ahead
            if (Approach(feet, now, out var spot, out float ahead, out string what) && ahead >= ApproachMin)
            {
                Propose(new Plan { Kind = Kind.Approach, Spot = spot, Cause = go.Cause ?? what }, now, feet);
                return;
            }
            if ((active.Kind == Kind.Stuck || active.Kind == Kind.Hold) && now < quietUntil) return;   // (a fruitless search is not repeated for 0.5 s)
            double until = StandUntil(start, MaxDelay + AfterGo + Reaction);
            // the wait under way first: still good, it stands (an earlier go is looked for every 0.5 s)
            var w = active.Kind == Kind.Wait ? active : pending != null && pending.Kind == Kind.Wait ? pending : null;
            if (w != null)
            {
                double d = w.GoAt - now;
                if (d >= 0.0 && now + d + AfterGo <= until)
                {
                    var o = SimFrom(start, d);
                    if (o.Ok)
                    {
                        var p = FromOutcome(Kind.Wait, o);
                        p.GoAt = w.GoAt;
                        p.Spot = w.Spot;
                        p.Cause = go.Cause ?? w.Cause;
                        Propose(p, now, feet);
                        if (now < nextSearch) return;
                    }
                }
            }
            nextSearch = now + .5;
            foreach (double d in Delays)
            {
                if (d < Reaction - 1e-6) continue;
                if (now + d + AfterGo > until) break;
                var o = SimFrom(start, d);
                if (!o.Ok) continue;
                var p = FromOutcome(Kind.Wait, o);
                p.GoAt = now + d;
                p.Spot = feet;
                p.Cause = go.Cause ?? o.What;
                Propose(p, now, feet);
                return;
            }
            if (w != null && active == w && w.GoAt >= now) return;   // (its own wait still stands)
            // the spot will not stay safe, or nothing works within 6 s: back off to a safe spot behind
            if (until < now + MaxDelay + AfterGo && Retreat(feet, ground, out var back))
            {
                Propose(new Plan { Kind = Kind.Retreat, Spot = back, Cause = go.Cause ?? "spot" }, now, feet);
                return;
            }
            // nothing: where it stands is safe a while - it stands and keeps looking (up to 20 s); else on by the route bot's rules
            quietUntil = now + .5;
            bool hold = until >= now + StandSeconds && now >= noHoldUntil && (holdSince < 0 || now - holdSince < HoldMax);
            if (!hold && holdSince >= 0 && now - holdSince >= HoldMax) noHoldUntil = now + NoHoldAfter;
            Propose(new Plan { Kind = hold ? Kind.Hold : Kind.Stuck, Cause = go.Cause ?? "none", Spot = feet }, now, feet);
            if (now < nextStuckLog) return;
            nextStuckLog = now + 5.0;
            world.Line("eyes_stuck")?.S("bot", name).I("sec", Section).S("cause", go.Cause).S("then", hold ? "hold" : "route")
                 .F("fail_in", (float)(go.FailT - now), "0.##").F("spot_safe", (float)Math.Min(99.0, until - now), "0.##")
                 .F("along", along, "0.#").V("pos", feet).End();
        }

        // A failure of the floor itself (no landing, a side, water, a fall), not of a mover's timing.
        static bool StaticCause(string cause) =>
            cause == "gap" || cause == "side" || cause == "water" || cause == "fall" || cause == "air";

        static Plan FromOutcome(Kind k, in Outcome o) => new Plan
        {
            Kind = k, First = o.First, FirstAt = o.FirstAt, FirstT = o.FirstT, FirstRise = o.Rise, Gap = o.Gap, FirstV = o.FirstV,
            Crossed = o.Crossed, Boards = o.Boards, Cause = o.What ?? "",
        };

        void Propose(Plan p, double now, Vector3 feet)
        {
            if (active.Kind == Kind.None)
            {
                // (the first plan after a start or a respawn: the start's own reaction has been waited already)
                active = p;
                pending = null;
                OnAdopt(now, feet, Kind.None, "first");
                return;
            }
            if (Same(p, active)) { Refresh(active, p); pending = null; return; }
            if (pending != null && Same(p, pending)) { Refresh(pending, p); return; }
            pending = p;
            pendingAt = now + Reaction;
        }

        static bool Same(Plan a, Plan b)
        {
            if (a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case Kind.Wait: return Math.Abs(a.GoAt - b.GoAt) <= .3;
                case Kind.Approach:
                case Kind.Retreat: return (a.Spot - b.Spot).sqrMagnitude <= 1f;
                case Kind.Hold: return true;
                default: return true;
            }
        }

        // The details follow every look; a wait keeps its go time.
        static void Refresh(Plan into, Plan from)
        {
            into.First = from.First;
            into.FirstAt = from.FirstAt;
            into.FirstT = from.FirstT;
            into.FirstRise = from.FirstRise;
            into.FirstV = from.FirstV;
            into.Gap = from.Gap;
            into.Crossed = from.Crossed;
            into.Boards = from.Boards;
            if (!string.IsNullOrEmpty(from.Cause)) into.Cause = from.Cause;
            if (into.Kind == Kind.Approach || into.Kind == Kind.Retreat) into.Spot = from.Spot;
        }

        void Adopt(double now, Vector3 feet)
        {
            if (pending == null || now < pendingAt) return;
            var was = active.Kind;
            active = pending;
            pending = null;
            OnAdopt(now, feet, was, "react");
        }

        void OnAdopt(double now, Vector3 feet, Kind was, string how)
        {
            Plans++;
            switch (active.Kind)
            {
                case Kind.Go: Goes++; break;
                case Kind.Wait: Waits++; goNoise = BotPersona.Gauss(rng, Noise); break;
                case Kind.Approach: Approaches++; break;
                case Kind.Retreat: Retreats++; break;
                case Kind.Stuck: Stucks++; break;
                case Kind.Hold: Holds++; break;
            }
            if (active.Kind == Kind.Hold) { if (was != Kind.Hold) holdSince = now; }
            else if (active.Kind != Kind.Stuck) holdSince = -1;
            world.Line("eyes_plan")?.S("bot", name).I("sec", Section).S("kind", KindName(active.Kind)).S("from", KindName(was)).S("how", how)
                 .F("d", active.Kind == Kind.Wait ? (float)(active.GoAt - now) : 0f, "0.##").S("cause", active.Cause)
                 .F("gap", active.Gap, "0.##").S("act", active.First.ToString().ToLowerInvariant()).B("crosses", active.Crossed)
                 .B("boards", active.Boards).F("noise", active.Kind == Kind.Wait ? (float)goNoise : 0f, "0.###").V("pos", feet).End();
        }

        // The last safe spot before the first thing ahead (a gap, a mover's top, where a mover goes): half a metre short.
        bool Approach(Vector3 feet, double now, out Vector3 spot, out float ahead, out string what)
        {
            spot = feet;
            ahead = 0f;
            what = null;
            float y = feet.y;
            int first = -1;
            if (floors.Length < dense.Count) floors = new float[dense.Count * 2];
            for (int i = 0; i < dense.Count && i * Spacing <= probeLen; i++)
            {
                var q = new Vector3(dense[i].x, y, dense[i].z);
                if (!eyes.FloorAt(near, q, now, out float fy, out var fm)) { first = i; what = "gap"; break; }
                if (fm != null) { first = i; what = fm.Type; break; }
                if (fy <= y + LeapRise) y = fy;
                floors[i] = y;
                q.y = y;
                if (eyes.InZone(near, q, rad, Height, null, out var zm)) { first = i; what = zm.Type; break; }
            }
            if (first < 0) return false;
            int at = first - (what == "gap" ? 4 : 2);   // (a metre short of a gap: room to run at it, out of the crowd's push)
            if (at < 0) return false;
            spot = new Vector3(dense[at].x, floors[at], dense[at].z);
            ahead = at * Spacing;
            return true;
        }

        // A safe spot behind on the route (the course's own floor, outside where any mover goes), up to 6 m back, walked to
        // on the course's floor: not from a mover (a step back off a boat is a step into the water).
        bool Retreat(Vector3 feet, BotEyes.Mover ground, out Vector3 back)
        {
            back = feet;
            if (ground != null) return false;
            float y = feet.y;
            for (float b = .25f; b <= RetreatMax + 1e-3f; b += .25f)
            {
                var q = PointAt(along - b);
                q.y = y;
                if (!eyes.StaticFloor(q, out float fy) || fy > y + LeapRise || fy < y - DropDown) return false;
                y = fy;
                q.y = fy;
                if (b < .5f - 1e-3f || eyes.InZone(near, q, rad, Height, null, out _)) continue;
                back = q;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the walk in the eyes

        Outcome SimFrom(St start, double d)
        {
            var s = start;
            if (d > 0.0)
            {
                s.T = start.T + d;
                s.Vh = 0f;
                if (start.Ground != null) s.P = eyes.Carry(start.Ground, start.P, start.T, s.T);
            }
            return Sim(s);
        }

        // The first moment from s.T on at which standing at s.P (carried by its mover) is not safe, up to `horizon`. A low
        // sweeper is hopped where it stands (the reflex hop) and is no danger; a ride into water is.
        double StandUntil(St s, double horizon)
        {
            for (double k = 0.0; k <= horizon + 1e-6; k += .1)
            {
                double t = s.T + k;
                Vector3 p = s.Ground != null ? eyes.Carry(s.Ground, s.P, s.T, t) : s.P;
                if (s.Ground != null && (eyes.Hazard(p) || !eyes.FloorAt(near, p, t, out float fy, out _) || Mathf.Abs(fy - p.y) > .3f))
                    return t;
                if (eyes.Overlap(near, p, t, rad, Height, Lift, s.Ground, out float top) != null)
                {
                    if (top - p.y <= HopClear) { k += .6; continue; }
                    return t;
                }
            }
            return double.PositiveInfinity;
        }

        // How fast the mover carries a point (horizontal).
        Vector3 GroundVel(BotEyes.Mover m, Vector3 p, double t)
        {
            var v = (eyes.Carry(m, p, t, t + Dt) - p) / (float)Dt;
            v.y = 0f;
            return v;
        }

        static Outcome Fail(ref Outcome o, double t, string cause)
        {
            o.Ok = false;
            o.FailT = t;
            o.Cause = cause;
            return o;
        }

        static void Note(ref Outcome o, string what)
        {
            if (o.What == null) o.What = what;
        }

        void Remember(in St s)
        {
            hist[histHead] = s;
            histHead = (histHead + 1) % hist.Length;
            if (histN < hist.Length) histN++;
        }

        bool Recall(double t, out St s)
        {
            for (int i = 0; i < histN; i++)
            {
                var h = hist[(histHead - 1 - i + hist.Length * 2) % hist.Length];
                if (Math.Abs(h.T - t) < Dt * .5) { s = h; return true; }
            }
            s = default;
            return false;
        }

        Outcome Sim(St s)
        {
            var o = new Outcome();
            s.Air = s.Dove = s.WantDive = false;
            s.DownUntil = 0.0;
            s.Idx = NearestDense(s.P, -1);
            int lastEvent = -1;
            if (s.Ground != null) { lastEvent = s.Idx; o.Boards = true; Note(ref o, s.Ground.Type); }
            if (eyes.InZone(near, s.P, rad, Height, s.Ground, out var z0)) { lastEvent = s.Idx; o.Crossed = true; Note(ref o, z0.Type); }
            histN = 0;
            double t0 = s.T;
            int end = Mathf.Min(dense.Count - 1, Mathf.CeilToInt(probeLen / Spacing));
            for (int guard = 0; guard < 400; guard++)
            {
                if (s.T - t0 > 7.0) break;
                var before = s.Ground;
                Vector3 dir = SimDir(s);
                if (s.T < s.DownUntil) s.T += Dt;   // lying after its dive, getting up
                else
                {
                    var mem = s;
                    mem.AirDir = dir;
                    Remember(mem);
                    float vh = Mathf.Min(vmax, s.Vh + Accel * (float)Dt);
                    Vector3 next = s.Ground != null ? eyes.Carry(s.Ground, s.P, s.T, s.T + Dt) : s.P;
                    next += dir * (vh * (float)Dt);
                    s.Vh = vh;
                    // the floor a body's half past the next step: none, a gap to jump (or to jump and dive); higher than a
                    // step and within a jump, a jump up (from here or up to 0.3 s before)
                    bool ahead = eyes.FloorAt(near, next + dir * .3f, s.T + Dt, out float ay, out var am);
                    if (!ahead)
                    {
                        if (!Leap(ref s, dir, ref o)) return Fail(ref o, s.T, "gap");
                        Note(ref o, "gap");
                        lastEvent = s.Idx = NearestDense(s.P, s.Idx);
                        histN = 0;
                    }
                    else if (ay > s.P.y + StepUp && ay <= s.P.y + LeapRise && JumpEarly(ref s, ref o, RiseLeads, s.T, Act.Jump, dir))
                    {
                        Note(ref o, am != null ? am.Type : "rise");
                        lastEvent = s.Idx = NearestDense(s.P, s.Idx);
                        histN = 0;
                    }
                    else
                    {
                        var from = s;
                        s.P = next;
                        s.T += Dt;
                        if (eyes.FloorAt(near, s.P, s.T, out float hy, out var hm) && hy >= s.P.y - DropDown)
                        {
                            // a step, or a mover's top level enough to walk on; a static lip up to a jump's rise is the
                            // steering's ledge jump; a mover's side higher than a step stops the walk
                            if (hy <= s.P.y + StepUp || (hm == null && hy <= s.P.y + LeapRise)) { s.P.y = hy; s.Ground = hm; }
                            else if (hm != null && hm != s.Ground) return Fail(ref o, s.T, hm.Type);
                        }
                        else
                        {
                            // off a ledge (or the floor went from under it): down onto whatever is below
                            s.Air = true;
                            s.Vy = 0f;
                            s.TakeoffY = s.P.y;
                            s.AirT0 = s.T;
                            s.AirDir = dir;
                            s.Vc = from.Ground != null ? GroundVel(from.Ground, from.P, from.T) : Vector3.zero;
                            s.Ground = null;
                            if (!Fly(ref s, out string why)) return Fail(ref o, s.T, why);
                            histN = 0;
                        }
                        if (eyes.Hazard(s.P)) return Fail(ref o, s.T, "water");
                    }
                }
                s.Idx = NearestDense(s.P, s.Idx);
                var hit = eyes.Overlap(near, s.P, s.T, rad, Height, Lift, s.Ground, out float top);
                if (hit != null)
                {
                    if (s.T >= s.DownUntil && top - s.P.y <= HopClear && JumpEarly(ref s, ref o, HopLeads, s.T, Act.Hop, dir))
                    {
                        Note(ref o, hit.Type);
                        o.Crossed = true;
                        lastEvent = s.Idx = NearestDense(s.P, s.Idx);
                        histN = 0;
                        continue;
                    }
                    return Fail(ref o, s.T, hit.Type);
                }
                bool zone = eyes.InZone(near, s.P, rad, Height, s.Ground, out var zm);
                if (zone) { o.Crossed = true; Note(ref o, zm.Type); lastEvent = s.Idx; }
                if (s.Ground != null && s.Ground != before) { o.Boards = true; Note(ref o, s.Ground.Type); lastEvent = s.Idx; }
                if (lastEvent >= 0 && !zone && s.T >= s.DownUntil && (s.Idx - lastEvent) * Spacing >= PastDanger
                    && StandUntil(s, StandSeconds) >= s.T + StandSeconds - 1e-6)
                    break;
                if (s.Idx >= end) break;
            }
            o.Ok = true;
            return o;
        }

        // A jump from s (and, if a plain one does not land, a jump with a dive at its top): true when it lands clear.
        bool Leap(ref St s, Vector3 dir, ref Outcome o)
        {
            for (int dive = 0; dive < 2; dive++)
            {
                var j = s;
                j.Air = true;
                j.Vy = Up;
                j.TakeoffY = s.P.y;
                j.AirT0 = s.T;
                j.AirDir = dir;
                j.WantDive = dive == 1;
                j.Dove = false;
                j.Vc = s.Ground != null ? GroundVel(s.Ground, s.P, s.T) : Vector3.zero;
                j.Ground = null;
                j.Vh = Mathf.Max(s.Vh, .5f);
                if (!Fly(ref j, out _)) continue;
                if (o.First == Act.None)
                {
                    o.First = dive == 1 ? Act.Dive : Act.Jump;
                    o.FirstAt = s.P;
                    o.FirstT = s.T;
                    o.FirstV = s.Vh;
                    o.Rise = j.P.y - s.P.y;
                    o.Gap = Flat(j.P - s.P).magnitude;
                }
                s = j;
                return true;
            }
            return false;
        }

        // A jump `lead` s before `at`, from where the walk was then (0: from s itself, along dir) - a hop 0.2 (0.15, 0.25) s
        // before a low sweeper comes, a jump up a rise from here or up to 0.3 s before: the first that clears and lands
        // clear becomes s.
        bool JumpEarly(ref St s, ref Outcome o, double[] leads, double at, Act kind, Vector3 dir)
        {
            foreach (double lead in leads)
            {
                St h;
                if (lead <= 0.0) { h = s; h.AirDir = dir; }
                else if (!Recall(at - lead, out h)) continue;
                var j = h;
                j.Air = true;
                j.Vy = Up;
                j.TakeoffY = h.P.y;
                j.AirT0 = h.T;
                j.WantDive = false;
                j.Dove = false;
                j.Vc = h.Ground != null ? GroundVel(h.Ground, h.P, h.T) : Vector3.zero;
                j.Ground = null;
                if (!Fly(ref j, out _)) continue;
                if (eyes.Overlap(near, j.P, j.T, rad, Height, Lift, j.Ground, out _) != null) continue;
                if (o.First == Act.None)
                {
                    o.First = kind;
                    o.FirstAt = h.P;
                    o.FirstT = h.T;
                    o.Rise = j.P.y - h.P.y;
                }
                s = j;
                return true;
            }
            return false;
        }

        // s in the air until it lands: the game's jump curve (rising and falling pulls apart), the dive's push and lift at
        // the top when wanted; false when it meets a mover, comes down against a side, or falls more than 3.5 m.
        bool Fly(ref St s, out string why)
        {
            why = null;
            for (int k = 0; k < 60; k++)
            {
                float dt = (float)Dt;
                if (s.WantDive && !s.Dove && s.T - s.AirT0 >= Apex - 1e-4)
                {
                    s.Vh = Mathf.Max(s.Vh, Mathf.Min(s.Vh + DiveBoost, DiveMax));
                    s.Vy += DiveLift;
                    s.Dove = true;
                }
                // (in the air the pawn steers a quarter as hard: a slow jump picks up some speed, a sprint's loses a little)
                else if (!s.Dove && s.AirDir.sqrMagnitude > .01f)
                {
                    float aim = vmax - .2f;
                    s.Vh = Mathf.MoveTowards(s.Vh, aim, (s.Vh < aim ? 3f : 1.5f) * dt);
                }
                float y = s.P.y, vy = s.Vy;
                if (vy > 0f)
                {
                    float up = vy / GRise;
                    if (up >= dt) { y += vy * dt - .5f * GRise * dt * dt; vy -= GRise * dt; }
                    else
                    {
                        y += vy * up - .5f * GRise * up * up;
                        float rest = dt - up;
                        y -= .5f * GFall * rest * rest;
                        vy = -GFall * rest;
                    }
                }
                else { y += vy * dt - .5f * GFall * dt * dt; vy -= GFall * dt; }
                Vector3 next = s.P + (s.AirDir * s.Vh + s.Vc) * dt;
                next.y = y;
                s.T += Dt;
                if (eyes.FloorAt(near, next, s.T, out float fy, out var fm))
                {
                    if (fy > y + .3f) { why = fm != null ? fm.Type : "side"; return false; }
                    // (down on it with some floor behind the feet: a landing on the very lip slips back off)
                    if (vy <= 0f && y <= fy && Landing(next, s.AirDir, s.T, fy))
                    {
                        next.y = fy;
                        if (eyes.Hazard(next)) { why = "water"; return false; }
                        s.P = next;
                        s.Vy = 0f;
                        s.Vc = Vector3.zero;
                        s.Air = false;
                        s.Ground = fm;
                        if (s.Dove) { s.DownUntil = s.T + DiveDown; s.Vh = 0f; }
                        return true;
                    }
                }
                s.P = next;
                s.Vy = vy;
                if (y < s.TakeoffY - BotEyes.FloorDepth) { why = "fall"; return false; }
                var hit = eyes.Overlap(near, s.P, s.T, rad, Height, Lift, null, out _);
                if (hit != null) { why = hit.Type; return false; }
            }
            why = "air";
            return false;
        }

        bool Landing(Vector3 at, Vector3 dir, double t, float fy)
        {
            if (dir.sqrMagnitude < .01f) return true;
            var back = new Vector3(at.x, fy, at.z) - dir * .15f;
            return eyes.FloorAt(near, back, t, out float by, out _) && Mathf.Abs(by - fy) < .3f;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // eyes_summary: the pilot's counts this match.
        public void Summary(BotPlayLog line)
        {
            line?.S("person", PersonFrom).F("reaction", Reaction, "0.###").F("noise", Noise, "0.###").F("margin", Margin, "0.###")
                .F("look", Look, "0.##").F("carrot", carrot, "0.##").I("plans", Plans).I("goes", Goes).I("waits", Waits)
                .I("approaches", Approaches).I("retreats", Retreats).I("stucks", Stucks).I("holds", Holds).I("commits", Commits).I("jumps", Jumps)
                .I("leaps", Leaps).I("hops", Hops).I("dives", Dives).I("reactive", Reactive).I("edge_stops", EdgeStops)
                .I("lands", Lands).I("land_falls", LandFalls).F("wait_s", WaitSeconds, "0.#");
        }
    }
}
