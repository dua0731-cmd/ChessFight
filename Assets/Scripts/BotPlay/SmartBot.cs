using System;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // A smart bot (AI bot pilot, 2026-12-05; RigWork/ai-bot-test/REPORT2_ko.md): it crosses the royal water garden
    // the way a player who knows the course does. It reads each obstacle's rhythm ahead (GardenModel), waits at a
    // safe spot for a window, then goes: the drums when the next one is low enough to reach, the sluice gates and the
    // robot arms when they stay open long enough to run through, the boats when one will be under it when it lands
    // (a jump inherits the boat's speed). On the way it knocks opponents over when that pays (off a drum, a deck or
    // the dyke into the water), dodges a dive coming at it, gets up and struggles.
    //
    // The human part: it acts a reaction time after it decides, its presses are off by a timing spread (and now
    // and then by a lot), its runs weave, it keeps a margin that grows where it has fallen before (BotMemory) and
    // shrinks the longer it waits (patience), it watches a new obstacle a moment before trying it, and its sprint
    // runs out. Who it is (BotPersona) sets all of these.
    //
    // Outside the garden, or once the garden's easy way is open, it is the stage 0 route bot.
    public sealed partial class SmartBot
    {
        const float HipHeight = .26f;
        const float RunSpeed = 2.5f, SprintSpeed = 3.6f;
        // m: the highest step up a sprint jump from 0.3 m inside a drum's edge makes (was .47: of the 17 drum falls in
        // batch b1 nobody pushed, 9 went at a rise of .33-.42)
        const float DrumJumpLimit = .43f;
        const float DrumRunUp = 1.1f, DrumRunUpTime = .38f, DrumFlight = .45f;
        const double DrumClear = 1.2;
        const float HopUz = 3.3f, HopFlight = .69f, HopEdge = .3f, HopRunUp = .85f, HopRunUpTime = .34f;
        const float GateClear = 1.25f;        // m of lift under a sluice gate a pawn runs through
        const float RobotBand = 1.75f;        // m either side of a robot's x its hand reaches
        const float DykeZ = 28f;

        public readonly string Name;
        public readonly int Team, Slot, Index;
        public BotPersona P;   // the persona; under -botPeople set each frame from experience (SmartBot.People.cs)
        public readonly BotMemory Memory;
        public RagdollPawn Pawn { get; private set; }

        // For the overlay and the log.
        public string Intent = "출발 준비";
        public GardenModel.Boat Riding { get; private set; }      // the boat it stands on (boats beat), for the others' crowd check
        public GardenModel.Boat LandingOn { get; private set; }   // the boat its committed jump lands on, when, where on the deck
        public double LandingAt { get; private set; }
        public float LandingRel { get; private set; }
        public Vector3 LastGoal, LastMove;    // garden frame, for the stuck log
        public GardenStage Stage = GardenStage.None;
        public bool Raider;
        public int Dives, Tackles, Knockoffs, Dodges, Jumps, Waits, Fails;
        public float WaitSeconds;
        public float GardenIn = -1f, GardenOut = -1f;
        public Vector3 Local;                 // where it is in the garden's frame (hips)
        public Vector3 LocalVel;
        public SmartBot TackledBy;
        public double TackledAt;

        readonly BotWorld world;
        readonly RouteBot route;
        readonly System.Random rng;
        readonly float wobblePhase;
        float lane;                            // (flag idle: drawn per key, SmartBot.Idle.cs)

        GardenModel g;
        double T;
        float clock;
        Vector3 pL, vL;
        float feetY;

        // obstacle in hand
        string key;                            // the obstacle being tried (for the memory)
        double keyAt;
        double waitFrom = -1;                  // waiting at an obstacle since
        // its patience clock: as waitFrom, but going on when one boat wait turns into another (the quay queue into a planned
        // hop and back): a careful novice that had fallen found a hop only once its patience eased the margin, the planned
        // hop's new wait put the margin back, and it lost the hop - 7.8 s cycles on the quay for 300 s (s2_a_v5 1000 W3)
        double patFrom = -1;
        string waitKey;
        double jitterUntil = -1, jitterFor = -999;   // a go put off a moment (Jitter), for another bot's go at that time
        double firstLookUntil = -1;
        string firstLookOf;

        // drums
        int drumOn = -9, drumPhase;            // phase 0 to the ready spot, 1 waiting, 2 running up, 3 in the air
        double drumGoAt, drumJumpedAt;
        Vector3 drumDir, drumTake, drumAim, drumReady, drumFrom;
        double drumRunTime = .38;
        float drumEarly;

        // sluice gates / robot arms: which one it is crossing (-1 none) and when it goes
        int gateGoing = -1, robotGoing = -1;
        double crossGoAt;

        // boats
        Hop hop;
        double nextPlan;
        // Hops back onto the quay since it reached the quay stage, and the last one's landing: a bot hopped onto boat 0 and
        // straight back three times in 9 s, then fell from a boat and needed the safety net (s2_a_v4b 2000 W6, 137-177 s).
        int backHops;
        double backAt = -99;
        // Queued at a boat on the quay: waiting its turn, which the safety net does not count as stuck.
        // Only while it really stands on the quay (hips at the quay's height): a bot low in the canal that the stage test
        // took for the quay held the net off for 40 s stretches (s2_a_v5b 3001 W3).
        public bool RobePickWait => wayPilot != null && wayPilot.RobeWaitingPick;
        public bool BoatQueued => wayPilot != null ? wayPilot.Queued
                                : waitKey != null && waitKey.StartsWith("boat:") && Stage == GardenStage.Quay && pL.y > GardenModel.Upper - .3f;

        // plaza bars
        int bestStage = -1, stageDives;
        SmartBot waryOf;
        bool waryOn;
        double waryNear = -9;
        GardenModel.SpinBar carriedBy;
        double carriedSince, carriedSeen = -9, carriedLogged = -99;
        int[] roundSide = new int[0];   // a bar each: 0 not chosen, +1 / -1 the side to round it on
        float barNoise;
        bool barSeen;

        // the body
        double jumpReadyAt;
        PawnState lastState = PawnState.Active;
        bool ownDive, tapUp;
        double divedAt, nextTap, diveCooldown, plainCooldown, dodgeUntil;
        readonly System.Collections.Generic.Dictionary<SmartBot, (int n, double since)> divesAt = new System.Collections.Generic.Dictionary<SmartBot, (int, double)>();
        Vector3 dodgeDir;
        SmartBot diveAt;
        int tapCount, lastDodgeFrom = -1;
        double lastDodgeStamp = -1;

        public SmartBot(BotWorld world, string name, int team, int slot, int index, BotPersona persona, BotMemory memory, int seed)
        {
            this.world = world;
            Name = name;
            Team = team;
            Slot = slot;
            Index = index;
            BotGenes.Settle(ref persona, name);
            P = persona;
            Memory = memory ?? new BotMemory(name);
            route = new RouteBot(seed);
            rng = new System.Random(seed * 7919 + 17);
            wobblePhase = (float)(rng.NextDouble() * Math.PI * 2);
            lane = (slot % 3 - 1) + (team == 0 ? -.2f : .2f);   // where it stands when it waits beside others
            // Stage 2b's per-frame draws come from a stream of their own, so rng's draws (and the flags-off build) stay
            // as in 2a; seeded through a hash (skeptic correction M1). Its first two draws are logged in bot_info.
            mrng = BotPersona.Hashed(seed, team, slot, 2u);
            MotorLane0 = (float)mrng.NextDouble();
            MotorCam0 = (float)mrng.NextDouble();
            eyesSeed = seed;   // (-botEyes: the pilot's own stream, SmartBot.Eyes.cs)
        }

        public int RouteJumps => route.Jumps;
        public Vector3 RouteTarget { get; private set; }   // the runner's latest route target (world)

        // ------------------------------------------------------------------ one frame

        public PawnInput Step(RagdollPawn pawn, Vector3 routeTarget, bool routeWait, float clock, float dt)
        {
            Pawn = pawn;
            RouteTarget = routeTarget;
            this.clock = clock;
            stepDt = dt;
            // -botEyes: every section by the eyes (SmartBot.Eyes.cs); the garden's own plans stay out
            if (world.Eyes != null) return EyesStep(pawn, routeTarget, routeWait, clock, dt);
            g = world.Garden;
            T = GardenModel.Now;
            // The person layer turns the body only in the frames it means to (a stare, a drag, a headbutt's angle).
            if (pawn != null) pawn.FaceHoldRate = 0f;
            if (g == null || pawn == null || pawn.Hips == null)
            {
                Stage = GardenStage.None;
                return route.Step(pawn, routeTarget, routeWait, clock, dt);
            }
            pL = g.L(pawn.Hips.position);
            vL = g.LDir(pawn.Hips.linearVelocity);
            feetY = pL.y - HipHeight;
            Local = pL;
            LocalVel = vL;
            CamInit();
            IdleInit();
            var stage = g.StageAt(pL);
            PeopleTune(stage);
            NoteStage(stage);
            Sense(dt);
            WatchBody(pawn);
            MotorWatch(stage);
            if (stage != GardenStage.Quay && stage != GardenStage.Boats) { Riding = null; LandingOn = null; backHops = 0; }
            if (stage != GardenStage.WestLanding) GaitDrumLeave();   // (-botGait: out of the drum queue)

            if (pawn.Diving && !gaitDivingSeen) gaitDiveStartT = T;   // (-botGait section 10: the dive's start, the last frame down)
            gaitDivingSeen = pawn.Diving;
            GaitUpDown(pawn.State == PawnState.Active);              // (-botGait section 11: knock-downs and get-ups)
            if (pawn.State != PawnState.Active)
            {
                gaitLastDownT = T;
                if (world.Gait != null && world.Gait["drum_fix"] > 0f) GaitDrumDown();   // (-botGait: a downed bot leaves the drum queue)
                return Down(pawn);
            }
            if (pawn.BeingHeld) return Struggle();
            if (stage == GardenStage.None || g.Relief)
            {
                if (act != Act.None) EndAct("left_garden");
                Intent = g.Relief && stage != GardenStage.None ? "쉬운 길로 건너기" : "다음 구간으로";
                return route.Step(pawn, routeTarget, routeWait, clock, dt);
            }
            if (stage == GardenStage.Plaza && StartWait(clock)) { Intent = "출발 신호에 반응하기"; return default; }
            GaitDue(stage);                                           // (-botGait: counts only)
            if (world.Gait != null && world.Gait["before_social"] > 0f && GaitDive(stage, out var gaitFirst)) return GaitGateGuard(gaitFirst);
            if (GaitTackleFirst(stage, out var tackleFirst)) return GaitGateGuard(tackleFirst);   // (-botGait tackle_first: a tackle before the social acts)
            if (Dodge(out var dodge)) return GaitGateGuard(dodge);
            if (StartDive(out var startDive)) return Skills(startDive);
            bool crossBlock = GaitCrossBlock();   // (-botGait build 21 cross_block: a pending crossing or go comes first)
            GaitBlockLog(crossBlock);
            if (!crossBlock && Social(out var social)) { BodyHold(social); return GaitGateGuard(Skills(social)); }
            if (!crossBlock && Dive(out var dive)) return GaitGateGuard(dive);
            if (GaitDive(stage, out var gaitDive)) return GaitGateGuard(gaitDive);   // (-botGait: travel dives, SmartBot.Gait.cs)

            Cmd c;
            var ahead = g.L(routeTarget);
            switch (stage)
            {
                case GardenStage.Plaza: c = Plaza(LaneAhead(StartAhead(ahead, clock), stage, clock)); break;
                case GardenStage.Canal:
                case GardenStage.Ramp: c = Canal(LaneAhead(ahead, stage, clock)); break;
                case GardenStage.WestLanding:
                case GardenStage.Drums: c = Drums(stage); break;
                case GardenStage.EastLanding:
                case GardenStage.Lock: c = Lock(); break;
                case GardenStage.Dyke: c = Dyke(); break;
                case GardenStage.Quay:
                case GardenStage.Boats: c = Boats(stage); break;
                default:
                    if (hop != null && hop.Jumped && Pawn.Grounded) Landed(4);
                    c = Walk(stage == GardenStage.GateYard ? LaneAhead(ahead, stage, clock) : ahead, stage != GardenStage.Exit, "출구로 달리기");
                    c.NoGuard = stage == GardenStage.Exit;
                    break;
            }
            HabitSprint(ref c, stage, clock);   // (flag sync)
            LaneSpeed(ref c);
            GaitSprint(ref c, stage);           // (-botGait)
            KeysKind(ref c, stage);             // (flag keys)
            var input = Hands(Tapped(c));
            BodyHold(input);
            return GaitGateGuard(Skills(Look(input)));
        }

        // ------------------------------------------------------------------ what the runner tells it

        public void OnFall(string cause)
        {
            SocialFall(cause);
            Fails++;
            if (key != null && T - keyAt < 8.0)
            {
                Memory.Fail(key, clock);
                world.Line("bot_fail")?.S("bot", Name).S("key", key).S("cause", cause).S("stage", Stage.ToString())
                     .F("caution", Memory.Caution(key), "0.##").End();
            }
            world.NoteFall(this, T);
            ResetPlans("fall");
            eyesPilot?.Reset("fall");
            wayPilot?.Reset("fall");
        }

        public void OnRespawn()
        {
            ResetPlans("respawn");
            SocialRespawn();
            eyesPilot?.Reset("respawn");
            wayPilot?.Reset("respawn");
        }

        /// <summary>R1156: every plan dropped where it stands (it is stuck, not put back: its social life goes on).</summary>
        public void Replan(string why)
        {
            ResetPlans(why);
            eyesPilot?.Reset(why);
            wayPilot?.Reset(why);
        }

        /// <summary>R1156: walked by the route's rules now, not the planner's (what the way pilot last held is old).</summary>
        public bool OnRoute => eyesRoute == null;

        void ResetPlans(string why)
        {
            NoteReset(why);
            drumPhase = 0;
            drumOn = -9;
            gateGoing = robotGoing = -1;
            hop = null;
            Riding = null;
            LandingOn = null;
            key = null;
            EndWait();
        }

        public void EndMatch()
        {
            EndWait();
            Memory.EndMatch();
        }

        // ------------------------------------------------------------------ stages

        void NoteStage(GardenStage stage)
        {
            if (stage == Stage) return;
            if (Stage == GardenStage.None && stage != GardenStage.None && GardenIn < 0f) GardenIn = clock;
            if (stage == GardenStage.Exit && GardenOut < 0f)
            {
                GardenOut = clock;
                if (act != Act.None) EndAct("garden_done");
                SocialCounts(world.Line("garden_done")?.S("bot", Name).I("team", Team).S("persona", P.ToString())
                     .F("seconds", GardenOut - Mathf.Max(0f, GardenIn), "0.#").I("fails", Fails).I("dives", Dives)
                     .I("tackles", Tackles).I("knockoffs", Knockoffs).I("waits", Waits).F("wait_s", WaitSeconds, "0.#"))?.End();
            }
            world.Line("bot_stage")?.S("bot", Name).S("from", Stage.ToString()).S("to", stage.ToString()).V("pos", pL).End();
            if ((int)stage > bestStage) { bestStage = (int)stage; stageDives = 0; socialSinceStage = 0f; SocialNewStage(); }
            Stage = stage;
            EndWait();
        }

        // Watching an obstacle it has not met before: a moment before the first try.
        bool FirstLook(string kind)
        {
            if (firstLookOf == kind) return T < firstLookUntil;
            if (Memory.Seen(kind)) return false;
            Memory.Try(kind);
            firstLookOf = kind;
            double u = rng.NextDouble();
            // (flag idle: a log-normal spread with the same mean and the bot's own factor, M15; rng's draw is kept)
            firstLookUntil = T + (H.Idle ? P.FirstLook * Mathf.Exp(BotPersona.Gauss(mrng, .35f) - .061f) * P.FirstLookBot
                                         : P.FirstLook * (.7 + .6 * u));
            return true;
        }

        void Wait(string what)
        {
            if (waitKey == what) return;
            bool boats = waitKey != null && waitKey.StartsWith("boat:") && what.StartsWith("boat:");
            double pat = patFrom;
            EndWait();
            waitKey = what;
            waitFrom = T;
            patFrom = boats ? pat : T;
        }

        void EndWait()
        {
            if (waitKey == null) return;
            float s = (float)(T - waitFrom);
            if (s > .3f)
            {
                Waits++;
                WaitSeconds += s;
                world.Line("bot_wait")?.S("bot", Name).S("at", waitKey).F("s", s, "0.##").End();
            }
            waitKey = null;
        }

        float Waited => waitKey != null ? (float)(T - patFrom) : 0f;

        // The margin it keeps here: its own, more where it fell before, less the longer it has waited.
        float Margin(string at)
        {
            if (world.People != null) return PeopleMargin();
            float m = P.Margin * (1f + Memory.Caution(at));
            float w = Waited;
            if (w > P.Patience * 2f) m *= .2f;
            else if (w > P.Patience) m *= .55f;
            return m;
        }

        double Delay(bool sync = true) => H.Sync && sync ? SyncDelay() : Math.Max(.12, P.Reaction + BotPersona.Gauss(rng, .04f));   // (flag sync: ex-Gaussian)

        // Off by the timing spread, and now and then by a lot.
        double Slip()
        {
            double s = BotPersona.Gauss(rng, P.TimingNoise);
            if (rng.NextDouble() < P.Fumble) s += (rng.NextDouble() < .5 ? -1 : 1) * (.22 + .2 * rng.NextDouble());
            return s;
        }

        void Try(string what)
        {
            key = what;
            keyAt = T;
            Memory.Try(what);
            world.Went(what, T, this);
        }

        // Another bot went at this obstacle in the last 0.3 s: it goes 0.1-0.4 s later, then reads it again (two bots went
        // at one obstacle within 0.1 s 253 times in s2_a_v3, reading the same rhythm in the same frame). Once a go. At the
        // lock's gates and the dyke's robots only: on the drums the one behind landed on the other's drum (11 of s2_a_v4's
        // 19 drum falls came 0.1-0.7 s after another bot's go there), and from the quay one held back a moment could miss
        // its boat (several go on one boat together).
        bool Jitter(string k)
        {
            if (T < jitterUntil) return true;
            double other = world.WentAt(k, this);
            if (T - other >= .3 || other == jitterFor) return false;
            jitterFor = other;
            jitterUntil = T + .1 + .3 * rng.NextDouble();
            return true;
        }

        void Passed(string what)
        {
            Memory.Pass(what);
            if (key == what) key = null;
        }

        // ---- beat 1: the plaza's spin bars

        Cmd Plaza(Vector3 ahead)
        {
            if (Carried(out var off)) return off;
            var c = Walk(ahead, Pawn.Stamina > .75f && Pawn.Stamina > P.SprintReserve + .3f, "광장 달리기");
            // The way on into the canal from west of the opening: straight at it runs into the kerb's corner and the canal's
            // south rail (x -7, z -18.5), a pocket bots stood in for 40-114 s (s1_b 2000 / 3000, s2_a_v2 2001). Through the
            // opening's middle first.
            if (ahead.z > -18.5f && pL.z < -18.4f && pL.x < -3.6f)
            {
                c.Goal = pL.z < -19.6f && pL.x < -4.8f ? new Vector3(-4.2f, pL.y, -19.9f) : new Vector3(-3.4f, pL.y, -17.2f);
                c.Intent = "수로 입구로 돌아가기";
            }
            GaitB2Plaza(ahead, ref c);   // (-botGait b2_lines: JY's entry into the canal)
            // The tall bar (three arms, a log at the chest) is not jumped: round it, on one side chosen once (a low bar near
            // its middle sweeps too slowly to jump: round that too).
            if (roundSide.Length != g.Bars.Count) roundSide = new int[g.Bars.Count];
            for (int i = 0; i < g.Bars.Count; i++)
            {
                var bar = g.Bars[i];
                var rel = Flat(pL - bar.Pivot);
                float d = rel.magnitude;
                float keep = bar.Tall ? bar.Reach + .9f : 1.7f;
                if (d > keep + 4f) { roundSide[i] = 0; continue; }
                var u = d > .01f ? rel / d : Vector3.right;
                bool crosses = SegmentDistance(Flat(pL), Flat(c.Goal), Flat(bar.Pivot)) < keep || (bar.Tall && RoundAhead(bar.Pivot, keep));
                if (d >= keep && !crosses) continue;
                if (roundSide[i] == 0)
                {
                    // The side whose way round is shorter to the goal.
                    var g1 = Flat(bar.Pivot) + Quaternion.AngleAxis(60f, Vector3.up) * u * keep;
                    var g2 = Flat(bar.Pivot) + Quaternion.AngleAxis(-60f, Vector3.up) * u * keep;
                    roundSide[i] = (Flat(c.Goal) - g1).sqrMagnitude <= (Flat(c.Goal) - g2).sqrMagnitude ? 1 : -1;
                    if (bar.Tall) roundSide[i] = RoundPick(roundSide[i], bar.Pivot, keep);   // (flag lane: its habit side)
                }
                Vector3 dir;
                if (d < keep)
                {
                    // Inside the ring: round and outwards.
                    var along = Quaternion.AngleAxis(roundSide[i] * 90f, Vector3.up) * u;
                    dir = (along + u * Mathf.Clamp01((keep - d) / 1.2f + .2f) * 1.5f).normalized;
                    c.Goal = pL + dir * 2.5f;
                }
                else
                {
                    // Outside: at the ring's tangent point, a little past it.
                    float keepOut = bar.Tall ? Mathf.Min(keep + RoundClear, d) : keep;   // (flag lane: its own clearance)
                    float a = Mathf.Acos(Mathf.Clamp(keepOut / d, -1f, 1f)) * Mathf.Rad2Deg;
                    var tp = Flat(bar.Pivot) + Quaternion.AngleAxis(roundSide[i] * a, Vector3.up) * u * keepOut;
                    var tangent = Quaternion.AngleAxis(roundSide[i] * 90f, Vector3.up) * (tp - Flat(bar.Pivot)).normalized;
                    var aim = tp + tangent * 1.2f;
                    c.Goal = new Vector3(aim.x, pL.y, aim.z);
                }
                c.Intent = bar.Tall ? "큰 회전 막대 돌아가기" : "막대 가운데 피하기";
            }
            // The low bars: jump as one comes, the log passing under the jump's top.
            if (Pawn.Grounded && T >= jumpReadyAt)
            {
                var v = Flat(vL);
                bool any = false;
                foreach (var bar in g.Bars)
                {
                    if (bar.Tall) continue;
                    if ((Flat(pL - bar.Pivot)).magnitude > bar.Reach + 3f) continue;
                    if (!bar.NextContact(pL, v, T, .7f, .36f, out float start, out float end)) continue;
                    any = true;
                    if (!barSeen) { barSeen = true; barNoise = (float)Slip(); Try("bar"); }
                    float length = end - start;
                    if (length > .42f)
                    {
                        // Too near its middle to clear: step back out of its way.
                        if (start < .6f) { c.Goal = pL + Flat(pL - bar.Pivot).normalized * 1.5f; c.Intent = "회전 막대 피하기"; }
                        continue;
                    }
                    float when = Mathf.Max(.08f, .34f - length * .5f + barNoise);
                    if (start <= when)
                    {
                        c.Jump = true;
                        c.Intent = "회전 막대 넘기";
                        barJumpAt = T;
                        world.Line("bot_jump")?.S("bot", Name).S("at", "bar").F("start", start, "0.###").F("len", length, "0.###").End();
                    }
                }
                if (!any && barSeen) { barSeen = false; Passed("bar"); }
            }
            return c;
        }

        // Pinned to a sweeping arm and carried round with it (a knock can put it there): run straight out, then jump,
        // then dive out - what a person does when a bar has them.
        bool Carried(out Cmd c)
        {
            c = default;
            if (Pawn.Grounded || T - carriedSeen < .3)
            {
                foreach (var bar in g.Bars)
                {
                    var rel = Flat(pL - bar.Pivot);
                    float d = rel.magnitude;
                    if (d < 1.2f || d > bar.Reach + .6f) continue;
                    var sweep = bar.SweepVelocity(pL, T);
                    if (sweep.magnitude < 1.5f || (Flat(vL) - sweep).magnitude > 1.2f) continue;
                    if (carriedBy != bar || T - carriedSeen > .3) carriedSince = T;
                    carriedBy = bar;
                    carriedSeen = T;
                    break;
                }
            }
            if (carriedBy == null || T - carriedSeen > .3) { carriedBy = null; return false; }
            double held = T - carriedSince;
            if (held < .4) return false;
            var out1 = Flat(pL - carriedBy.Pivot).normalized;
            c = new Cmd { Dir = out1, Speed = SprintSpeed, Sprint = true, NoGuard = true, Intent = "막대에서 빠져나오기" };
            if (held > .8) c.Jump = true;
            if (held > 1.8) c.Shove = true;
            if (T - carriedLogged > 5.0)
            {
                carriedLogged = T;
                world.Line("bot_carried")?.S("bot", Name).B("tall", carriedBy.Tall).F("d", Flat(pL - carriedBy.Pivot).magnitude, "0.##")
                     .F("speed", Flat(vL).magnitude, "0.##").End();
            }
            return true;
        }

        // ---- beat 2: the geyser canal and the ramp

        Cmd Canal(Vector3 ahead)
        {
            var c = Walk(ahead, false, "분수 길 걷기");
            c.Precise = true;
            GaitB2Canal(ref c);   // (-botGait b2_lines: the canal's mouth and the corner into the ramp)
            GaitGeyserLead(out float lead, out double ahead2);   // (-botGait C: the people-fit's margin; off .45 / .35)
            foreach (var gy in g.Geysers)
            {
                var rel = Flat(pL - gy.Pos);
                float d = rel.magnitude;
                float need = gy.Radius + .45f;
                if (d > need + 2.5f) continue;
                if (!gy.Up(T, lead) && !gy.Up(T + ahead2, lead)) continue;
                if (d < need + .3f)
                {
                    // Step out of its way, across the walk.
                    c.Goal = pL + (d > .01f ? rel / d : Vector3.forward) * 1.2f;
                    c.Speed = SprintSpeed;
                    c.Sprint = true;
                    c.Intent = "분수 피하기";
                }
                else if (SegmentDistance(Flat(pL), Flat(c.Goal), Flat(gy.Pos)) < need)
                {
                    c.Speed = 0f;
                    c.Goal = pL;
                    c.Intent = "분수 기다리기";
                    Wait("geyser");
                }
            }
            if (c.Speed > 0f && waitKey == "geyser" && !GeyserLag(ref c)) EndWait();
            return c;
        }

        // ---- beat 3: the bobbing drums (west landing -1, drums 0..7, east landing 8)

        Cmd Drums(GardenStage stage)
        {
            int on = stage == GardenStage.WestLanding ? -1 : g.DrumUnder(pL);
            // On a landing's lip (grounded on no drum just past the landing's edge, x -25.2 / 25.2): the drums' stage by its
            // middle, the landing under its feet. It stood still there ("물에 빠짐") until the safety net (s2_a_v1 2000 and
            // 3001, s2_a_v2 2000 and 3000): the west one is on the landing again, the east one steps up onto it.
            if (stage == GardenStage.Drums && on < 0 && Pawn.Grounded)
            {
                if (pL.x < -24.7f && Mathf.Abs(feetY - GardenModel.WestY) < .45f) stage = GardenStage.WestLanding;
                else if (pL.x > 24.7f && Mathf.Abs(feetY - GardenModel.Upper) < .45f)
                {
                    var up = Walk(new Vector3(26.4f, pL.y, Mathf.Clamp(pL.z, 1f, 9f)), false, "착지대로 올라서기");
                    up.Precise = true;
                    return up;
                }
            }
            bool standing = Pawn.Grounded && (stage == GardenStage.WestLanding || (on >= 0 && Mathf.Abs(feetY - g.Drums[on].Top(g, T)) < 1.2f));   // (R1173: at a leaning drum's edge, 0.83 m off its middle)
            if (drumPhase == 3)
            {
                // In the air: keep going at the landing spot.
                if (!(Pawn.Grounded && T - drumJumpedAt > .25)) return Air(drumAim, "드럼 점프");
                drumPhase = 0;
            }
            if (!standing)
            {
                if (on < 0 && stage == GardenStage.Drums) return new Cmd { Goal = pL, Intent = "물에 빠짐" };
                var hold = Walk(on >= 0 ? g.Drums[on].Centre : pL, false, "중심 잡기");
                hold.Precise = true;
                return hold;
            }
            if (on != drumOn)
            {
                if (drumOn >= -1 && on == drumOn + 1) Passed(DrumKey(on));
                drumOn = on;
                drumPhase = 0;
                Plan(on);
            }
            int next = on + 1;
            string k = DrumKey(next);
            float topHere = on < 0 ? GardenModel.WestY : g.Drums[on].Top(g, T);

            if (drumPhase <= 1)
            {
                // An opponent near while it waits at the landing's edge: the wary kind waits farther back.
                bool back = on < 0 && Wary();
                var ready = back ? drumReady - drumDir * 1.6f : drumReady;
                if (on < 0 && drumPhase == 0 && GaitDrumMeter(ready, out var meter)) return meter;   // (-botGait: the queue held back)
                if (Flat(ready - pL).magnitude > .35f && drumPhase == 0)
                {
                    var c0 = Walk(ready, false, back ? "물가에서 물러서기" : "점프 자리로");
                    c0.Precise = true;
                    c0.Stop = .1f;
                    return c0;
                }
                drumPhase = 1;
                var c = Hold(ready, back ? "물가에서 물러나 기다리기" : "드럼 높이 보기");
                if (FirstLook("drums")) { c.Intent = "처음 보는 드럼 살피기"; Wait("drums_first"); return c; }
                if (Pawn.Exhausted || Pawn.Stamina < .1f) { c.Intent = "숨 고르기"; Wait("stamina"); return c; }
                // (flag sync: the drums keep 2a's delay draw - drum:1 and drum:2 failures rose from 9 to 22 with the
                // ex-Gaussian one, s2b_sync)
                double delay = Delay(false);
                float runDist = Mathf.Max(DrumRunUp, Vector3.Dot(Flat(drumTake - pL), drumDir));
                double runTime = DrumRunUpTime + (runDist - DrumRunUp) / SprintSpeed;
                double take = T + delay + runTime;
                double land = take + DrumFlight;
                float topNext = next < 8 ? g.Drums[next].Top(g, land) : GardenModel.Upper;
                float topFrom = on < 0 ? GardenModel.WestY : g.Drums[on].Top(g, take);
                float rise = topNext - topFrom;
                float limit = DrumJumpLimit - P.HeightMargin - .08f * CautionAt(k);
                if (Waited > P.Patience) limit += .04f;
                if (rise > limit) { c.Intent = rise > .3f ? "다음 드럼이 낮아지길 기다리기" : "타이밍 재기"; Wait(k); return c; }
                if (Crowded(drumAim, 1.1f)) { c.Intent = "착지 자리가 비길 기다리기"; Wait(k); return c; }
                // (another bot went from here in the last 1.2 s: it lets that one land and clear first - 11 of s2_a_v5's 22
                // drum falls, 12 of them at drum 1, came just after another bot's go there; a random 0.1-0.4 s put-off made
                // the one behind land on the other's drum, s2_a_v4)
                // On the landing only while nobody stands close behind it: waiting with a queue at its back made crowds
                // tumble at the first drum (s2_a_v5b: west-landing knock-downs 91, was 28-38; 70 of them bumps in that
                // queue). On a drum always: with the drums let off too, 14 of s2_a_v6's 19 drum falls were at drums 2-8.
                if (T - world.WentAt(k, this) < GaitDrumClear(on) && (on >= 0 || GaitDrumSpace() || !QueueBehind(1.5f))) { c.Intent = "앞사람 착지 기다리기"; Wait(k); return c; }
                drumPhase = 2;
                drumFrom = Flat(pL) + Vector3.up * pL.y;
                drumRunTime = runTime;
                drumGoAt = T + delay + Slip() * .5;
                drumEarly = rng.NextDouble() < P.Fumble ? (rng.NextDouble() < .5 ? -.45f : .3f) : 0f;
                Try(k);
                EndWait();
                world.Line("bot_go")?.S("bot", Name).S("at", k).F("rise", rise, "0.##").F("limit", limit, "0.##").End();
                NoteGo(k);
                return c;
            }
            if (drumPhase == 2)
            {
                if (T < drumGoAt) return Hold(drumFrom, "점프 준비");
                RunStart(Vector3.Cross(drumDir, Flat(pL - drumFrom)).y);
                var c = new Cmd { Dir = drumDir, Speed = SprintSpeed, Sprint = true, NoGuard = true, Precise = true, Intent = "도움닫기" };
                float along = Vector3.Dot(Flat(pL - drumTake), drumDir);
                if (along >= -.12f + drumEarly || T > drumGoAt + drumRunTime + .35)
                {
                    if (along < -.12f + drumEarly && GaitDrumAbort(on, along, k)) return Hold(drumReady, "도움닫기 멈추기");   // (-botGait)
                    c.Jump = true;
                    drumPhase = 3;
                    drumJumpedAt = T;
                    drumAim = AimNoise(drumAim, pL);
                }
                return c;
            }
            return Hold(drumReady, "점프 준비");
        }

        static string DrumKey(int i) => i >= 8 ? "drum:east" : "drum:" + (i + 1);

        // Where it takes off from `on` (-1 the west landing) and lands on on + 1 (8 the east landing).
        void Plan(int on)
        {
            float side = (H.Idle ? LaneSlot : lane) * .45f;   // (flag idle: the drums keep the slot lanes, s2b_idle)
            Vector3 from, to;
            if (on < 0) { from = new Vector3(-25.2f, GardenModel.WestY, 2.5f + side); to = g.Drums[0].Centre; to.z += side; }
            else
            {
                from = g.Drums[on].Centre;
                to = on + 1 < 8 ? g.Drums[on + 1].Centre : new Vector3(25.2f + 1.6f, GardenModel.Upper, g.Drums[on].Centre.z + side);
            }
            drumDir = Flat(to - from).normalized;
            var perp = Vector3.Cross(Vector3.up, drumDir);
            if (on < 0)
            {
                drumTake = from - drumDir * .3f;
            }
            else
            {
                float s = on + 1 < 8 ? side : 0f;
                float r = GardenModel.DrumRadius;
                drumTake = from + drumDir * (Mathf.Sqrt(r * r - s * s) - .3f) + perp * s;
            }
            drumAim = on + 1 < 8 ? to - drumDir * (GardenModel.DrumRadius - 1.1f) + perp * (on < 0 ? 0f : side) : to;
            drumReady = drumTake - drumDir * DrumRunUp;
        }

        // An opponent close by while it waits at the water: the wary kind steps back from the edge. Decided once each
        // time one comes near, as a person notices or does not.
        bool Wary()
        {
            SmartBot near = null;
            foreach (var o in world.Bots)
            {
                if (o.Team == Team || o.Pawn == null || o.Pawn.State != PawnState.Active) continue;
                if (Flat(o.Local - pL).magnitude < 4.5f && Mathf.Abs(o.Local.y - pL.y) < .8f) { near = o; break; }
            }
            if (near == null)
            {
                if (T - waryNear > 2.0) waryOf = null;
                return waryOf != null && waryOn;
            }
            waryNear = T;
            if (near != waryOf) { waryOf = near; waryOn = rng.NextDouble() < P.Wary; }
            return waryOn;
        }

        // Another bot within radius at its back (not ahead along the drum line), at about its height.
        bool QueueBehind(float radius)
        {
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null) continue;
                Vector3 d = Flat(o.Local - pL);
                if (d.magnitude < radius && Vector3.Dot(d, drumDir) < .3f && Mathf.Abs(o.Local.y - pL.y) < 1.2f) return true;
            }
            return false;
        }

        bool Crowded(Vector3 at, float radius)
        {
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null) continue;
                if (Flat(o.Local - at).magnitude < radius && Mathf.Abs(o.Local.y - at.y) < 1.2f) return true;
            }
            return false;
        }

        // ---- beat 4: the east lock's sluice gates (the current pushes south at 1.5 m/s)

        Cmd Lock()
        {
            if (drumOn == 7) { Passed(DrumKey(8)); drumOn = 8; drumPhase = 0; }
            if (GaitClearing(out var clearing)) return Feed(clearing);   // (-botGait: out of a gate's swing after a give-up)
            GardenModel.Gate next = null;
            foreach (var gate in g.Gates) if (gate.Z > pL.z + .45f) { next = gate; break; }
            float x = 31f + lane * 1.4f;
            if (next == null)
            {
                if (gateGoing >= 0) Passed("gate:" + gateGoing);
                gateGoing = -1;
                var c0 = Walk(new Vector3(31f, GardenModel.Upper, 26f), false, "수문 통과");
                c0.Feed = InCurrent() ? new Vector3(0f, 0f, GardenModel.LockCurrent) : Vector3.zero;
                return c0;
            }
            string k = "gate:" + next.I;
            if (H.Idle) { IdleKey(k); x = 31f + lane * 1.4f; }   // (flag idle: this encounter's lane and hold distance)
            var hold = new Vector3(x, GardenModel.Upper, next.Z - GaitHoldBack(true, H.Idle ? idleBack : 1.7f));   // (-botGait cross_jump)
            if (gateGoing == next.I)
            {
                if (H.Idle && !float.IsNaN(goAcross)) { x = goAcross; hold.x = x; }   // (flag idle: the run keeps its x)
                // (flag sync, S7: the one it followed backs off here: it backs off too)
                if (FollowBackOff(k))
                {
                    NoteBackOff(k, true);
                    gateGoing = -1;
                    return Feed(Hold(hold, "앞사람 따라 물러서기"));
                }
                if (T < crossGoAt) return Feed(Hold(hold, "수문 열리길 기다리기"));
                RunStart(pL.x - hold.x);
                // Through: the gate closing on it before it is under: back off.
                float toPanel = next.Z - .6f - pL.z;
                if (toPanel > .1f && next.Lift(T + toPanel / 2f) < .9f && !GaitCrossing(k))
                {
                    NoteBackOff(k);
                    gateGoing = -1;
                    return Feed(Hold(hold, "수문이 닫혀 물러서기"));
                }
                var c = Walk(new Vector3(x, GardenModel.Upper, next.Z + 1.3f), true, "수문 달려서 통과");
                c.Speed = SprintSpeed;
                c.Precise = true;
                return Feed(c);
            }
            if (gateGoing >= 0 && gateGoing < next.I) { Passed("gate:" + gateGoing); gateGoing = -1; }
            if (GaitCrossLock(next, k, x, out var gaitCross)) return Feed(gaitCross);   // (-botGait: a crossing by a dive)
            if (pL.z < hold.z - .6f) return Feed(Walk(hold, false, "수문 앞으로"));
            var w = Feed(Hold(hold, "수문 열리길 기다리기"));
            if (H.Idle)
            {
                if (IdleTick()) idleFree = GateFree(next, Margin(k));
                w = IdleHold(w, Vector3.right, .6f, Vector3.zero, 0f);
            }
            if (FirstLook("gates")) { w.Intent = "처음 보는 수문 살피기"; Wait("gates_first"); return w; }
            if (Stuttering) { Wait(k); return Feed(StutterCmd(w)); }
            double delay = Delay();
            float speed = SprintSpeed - GardenModel.LockCurrent;
            float enter = Mathf.Max(0f, next.Z - .6f - pL.z), exit = next.Z + .65f - pL.z;
            double t0 = T + delay + .12 + enter / speed, t1 = T + delay + .12 + exit / speed;
            float m = Margin(k);
            for (double t = t0 - m; t <= t1 + m; t += .05)
                if (next.Lift(t) < GateClear)
                {
                    Wait(k);
                    // (flag idle: a near miss now and then starts it forward and stops it)
                    if (StutterReady(k) && pL.z < next.Z - 1.4f && GateOk(next, T + P.Reaction, Mathf.Max(0f, m - .3f))
                        && Stutter(k, Vector3.forward)) return Feed(StutterCmd(w));
                    return w;
                }
            if (IdleDefer() || Jitter(k)) { Wait(k); return w; }
            if (SyncHold(k, sh => GateOk(next, T + delay + sh, m), delay)) { Wait(k); return SyncWait(w, k); }   // (flag sync)
            gateGoing = next.I;
            if (H.Idle) goAcross = Mathf.Clamp(pL.x, x - .6f, x + .6f);
            crossGoAt = T + delay + Slip() * .6;
            Try(k);
            EndWait();
            SyncGo(world.Line("bot_go")?.S("bot", Name).S("at", k).F("margin", m, "0.##"))?.End();
            NoteGo(k);
            return w;
        }

        bool InCurrent() => pL.x > 26.8f && pL.x < 35.2f && pL.z > 9.8f && pL.z < 24.2f;

        Cmd Feed(Cmd c)
        {
            if (InCurrent()) c.Feed = new Vector3(0f, 0f, GardenModel.LockCurrent);
            return c;
        }

        // ---- beat 5: the robot dyke (going west)

        Cmd Dyke()
        {
            GardenModel.Robot next = null;
            foreach (var r in g.Robots) if (pL.x > r.X - RobotBand - .2f) { next = r; break; }
            float z = DykeZ + lane * .7f;
            if (next == null)
            {
                if (robotGoing >= 0) Passed("robot:" + robotGoing);
                robotGoing = -1;
                return Walk(new Vector3(6f, GardenModel.Upper, 29f), false, "선착장으로");
            }
            string k = "robot:" + next.I;
            // (-botGait dyke_wall: behind the dyke's north wall - x 10-35, z 30-30.5 - the line at z 28 lies through the wall;
            // round its west end first)
            if (GaitDykePocket(out var pocket)) return pocket;   // (-botGait dyke_wall 2: the pocket between pillars 2 and 3)
            if (world.Gait != null && world.Gait["dyke_wall"] > 0f && pL.z > 30.3f && pL.x > 10f)
                return Walk(new Vector3(9.6f, GardenModel.Upper, pL.z), false, "벽 뒤에서 돌아 나오기");
            if (H.Idle) { IdleKey(k); z = DykeZ + lane * .7f; }   // (flag idle: this encounter's lane and hold distance)
            float hx = next.X + RobotBand + GaitHoldBack(false, H.Idle ? idleBack : .95f);   // (-botGait cross_jump)
            var hold = new Vector3(hx, GardenModel.Upper, z);
            if (robotGoing == next.I)
            {
                if (H.Idle && !float.IsNaN(goAcross)) { z = goAcross; hold.z = z; }   // (flag idle: the run keeps its z)
                if (T < crossGoAt) return Hold(hold, "로봇 팔 기다리기");
                if (GaitArmRunStuck(next.I)) return Hold(hold, "로봇 팔 기다리기");
                RunStart(pL.z - hold.z);
                var c = Walk(new Vector3(next.X - RobotBand - .6f, GardenModel.Upper, z), true, "로봇 팔 밑 달리기");
                c.Speed = SprintSpeed;
                c.Precise = true;
                return c;
            }
            if (robotGoing >= 0 && robotGoing < next.I) { Passed("robot:" + robotGoing); robotGoing = -1; }
            bool inBand = pL.x < next.X + RobotBand + .1f;
            double delay = inBand ? 0 : Delay();
            float speed = 3.3f;
            float enter = Mathf.Max(0f, pL.x - (next.X + RobotBand)), exit = pL.x - (next.X - RobotBand);
            double t0 = T + delay + .12 + enter / speed, t1 = T + delay + .12 + exit / speed;
            float m = Margin(k);
            bool clear = true;
            for (double t = t0 - m; t <= t1 + m && clear; t += .05) clear = !next.Danger(t, 6f);
            if (inBand)
            {
                // Under it already: out the quicker way.
                var c = Walk(new Vector3(next.X - RobotBand - .6f, GardenModel.Upper, z), true, "로봇 팔 밑 빠져나가기");
                c.Speed = SprintSpeed;
                return c;
            }
            if (GaitCrossDyke(next, k, z, out var gaitCross)) return gaitCross;   // (-botGait: a crossing by a dive)
            if (pL.x > hx + .5f && !clear) return Walk(hold, false, "로봇 팔 앞으로");
            if (clear && !FirstLook("robots") && !IdleDefer() && !Jitter(k) && !SyncHold(k, sh => RobotOk(next, T + delay + sh, m), delay))
            {
                robotGoing = next.I;
                if (H.Idle) goAcross = Mathf.Clamp(pL.z, z - .6f, z + .6f);
                crossGoAt = T + delay + Slip() * .6;
                Try(k);
                EndWait();
                SyncGo(world.Line("bot_go")?.S("bot", Name).S("at", k).F("margin", m, "0.##"))?.End();
                NoteGo(k);
                return Hold(hold, "로봇 팔 기다리기");
            }
            Wait(firstLookOf == "robots" && T < firstLookUntil ? "robots_first" : k);
            var rw = SyncWait(Hold(hold, firstLookOf == "robots" && T < firstLookUntil ? "처음 보는 로봇 팔 살피기" : "로봇 팔 기다리기"), k);
            if (H.Idle)
            {
                if (IdleTick()) idleFree = RobotFree(next, m);
                rw = IdleHold(rw, Vector3.forward, .6f, Vector3.zero, 0f);
                if (Stuttering) return StutterCmd(rw);
                // (a near miss now and then starts it forward and stops it; the tap stays out of the band)
                if (!clear && StutterReady(k) && pL.x > next.X + RobotBand + 1.0f && RobotOk(next, T + P.Reaction, Mathf.Max(0f, m - .3f))
                    && Stutter(k, Vector3.left)) return StutterCmd(rw);
            }
            return rw;
        }

        // ---- beat 6: the boats (quay -1, lanes 0..3, the gate yard 4)

        sealed class Hop
        {
            public double Take, GoAt, JumpedAt, Land;
            public GardenModel.Boat From, To;
            public int FromLane, ToLane;
            public float DeckX, Ux, Dir, LandX, LandRel;
            public bool Committed, Running, Jumped;
            public string Key;
            public Outcome Then;
        }

        // Where a line of hops ends: 3 the gate yard, 2 still riding when the look-ahead ran out, 1 back on the quay,
        // 0 carried into a tunnel. Better = further, then sooner.
        struct Outcome
        {
            public int Kind;
            public double At;
            public bool Better(Outcome o) => Kind != o.Kind ? Kind > o.Kind : At < o.At;
            public override string ToString() => Kind == 3 ? "yard" : Kind == 2 ? "riding" : Kind == 1 ? "quay" : "tunnel";
        }

        int LaneHere(out GardenModel.Boat on)
        {
            on = null;
            if (pL.z < GardenModel.QuayEdgeZ + .1f) return -1;
            if (pL.z > GardenModel.YardZ - .1f) return 4;
            on = g.BoatUnder(pL, T, .3f);
            return on != null ? on.Lane : GardenModel.LaneOf(pL.z);
        }

        Cmd Boats(GardenStage stage)
        {
            var c = BoatsInner(stage, out var on);
            Riding = on;
            if (hop != null && hop.Committed && !hop.Jumped && hop.To != null) { LandingOn = hop.To; LandingAt = hop.Land; LandingRel = hop.LandRel; }
            else if (hop == null || !hop.Jumped) LandingOn = null;
            return c;
        }

        Cmd BoatsInner(GardenStage stage, out GardenModel.Boat on)
        {
            int here = LaneHere(out on);
            if (hop != null && hop.Jumped)
            {
                if (!(Pawn.Grounded && T - hop.JumpedAt > .25)) return HopAir();
                Landed(here);
            }
            if (on == null && here >= 0 && here < 4)
            {
                // Grounded on the quay's or the yard's lip (no deck under it, its feet at their height): back onto it, as on
                // the drums' landings.
                if (Pawn.Grounded && Mathf.Abs(feetY - GardenModel.Upper) < .4f)
                {
                    if (pL.z < GardenModel.QuayEdgeZ + .6f) return Walk(new Vector3(pL.x, pL.y, GardenModel.QuayEdgeZ - .8f), false, "부두로 올라서기");
                    if (pL.z > GardenModel.YardZ - .7f) return Walk(new Vector3(pL.x, pL.y, GardenModel.YardZ + .8f), false, "마당으로 올라서기");
                }
                // In the water between the decks or sliding off one: nothing to do but wait for the respawn.
                return new Cmd { Goal = pL, Intent = "물에 빠짐" };
            }
            if (hop != null && hop.Committed)
            {
                if (here != hop.FromLane || (hop.From != null && on != hop.From) || T > hop.Take + 1.2) { NoteReset("hop_lost"); hop = null; }
                else return HopRun();
            }
            if (T >= nextPlan || hop == null)
            {
                nextPlan = T + .2;
                hop = PlanBoats(here, on);
            }
            if (hop == null)
            {
                if (on != null)
                {
                    // No way on from this boat: to its back end (the tunnel comes a moment later) and, just before the
                    // tunnel, a jump for anything.
                    float x = on.XAt(T);
                    var back = new Vector3(x - Mathf.Sign(on.Vx) * 2.2f, pL.y, on.Z);
                    var c = Hold(back, "갈 배가 없어 뒤쪽으로");
                    if (TunnelTime(on, pL.x - x, T) - T < .9)
                    {
                        hop = Emergency(here, on, pL.x - x);
                        if (hop != null) { Commit(hop, true); return HopRun(); }
                        c.Intent = "터널 직전, 갈 곳이 없음";
                    }
                    Wait("boat:" + here);
                    return c;
                }
                // The quay: a spot where the next boats come from; teammates side by side.
                float from = 0f;
                foreach (var b in g.Boats) if (b.Lane == 0) { from = -Mathf.Sign(b.Vx); break; }
                bool wary = here < 0 && Wary();
                float spread = (Team * 6 + Slot - 5.5f) * .9f;   // twelve spots, a team on each side
                var spot = new Vector3(Mathf.Clamp(from * 3.5f + spread, -8f, 8f), GardenModel.Upper, GardenModel.QuayEdgeZ - (wary ? 2.8f : 1.2f));
                if (H.Idle) { IdleKey("boat:quay"); spot.x = Mathf.Clamp(spot.x + idleSide, -8f, 8f); spot.z -= idleBack; }
                Wait("boat:quay");
                var qc = Hold(spot, T - upAt < QuaySettle ? "일어나서 자세 잡기" : T - backAt < BackSettle ? "돌아와서 배 줄 다시 보기"
                    : wary ? "물가에서 물러나 배 기다리기" : "건너갈 배 순서 기다리기");
                if (H.Idle)
                {
                    if (IdleTick()) idleFree = P.Lookahead;   // (the plan just found nothing within its lookahead)
                    qc = IdleHold(qc, Vector3.right, .8f, Vector3.back, .6f);
                }
                return qc;
            }
            // A jump planned: be at its run-up spot; commit shortly before it.
            if (FirstLook("boats")) { Wait("boats_first"); return Hold(ReadySpot(hop), "처음 보는 배 살피기"); }
            if (hop.Take - T <= HopRunUpTime + BoatLead(hop))
            {
                Commit(hop, false);
                return HopRun();
            }
            Wait(hop.Key);
            var r = Hold(ReadySpot(hop), "배 타이밍 재기");
            return r;
        }

        void Landed(int here)
        {
            bool made = here == hop.ToLane;
            if (made && hop.ToLane < 0) { backHops++; backAt = T; }
            // (closing: how fast the two decks passed each other - since R1025 neighbouring lanes always run opposite
            // ways, 4-6 m/s; off: where on the deck it came down, metres from its middle along the lane)
            world.Line("bot_land")?.S("bot", Name).S("at", hop.Key).B("made", made).V("pos", pL)
                 .F("closing", Closing(hop), "0.#").F("off", made && hop.To != null ? pL.x - hop.To.XAt(T) : 0f, "0.##").End();
            if (made) Passed(hop.Key);
            hop = null;
        }

        void Commit(Hop h, bool emergency)
        {
            h.Committed = true;
            h.GoAt = h.Take - HopRunUpTime + Slip();
            Try(h.Key);
            EndWait();
            world.Line("bot_go")?.S("bot", Name).S("at", h.Key).F("in_s", (float)(h.Take - T), "0.##").F("ux", h.Ux, "0.##")
                 .B("emergency", emergency).S("then", h.Then.ToString())
                 .F("yard_in", h.Then.Kind == 3 ? (float)(h.Then.At - T) : -1f, "0.#")
                 // (the first-boat failures, 18 against s1_b's 8: is it a tired or a just-stood-up bot that goes?)
                 .F("stamina", Pawn.Stamina, "0.##").F("since_up", (float)System.Math.Min(999.0, T - upAt), "0.#")
                 .F("closing", Closing(h), "0.#").End();
            NoteGo(h.Key);
        }

        // The speed the deck it leaves and the deck it lands on pass each other at (the quay and the yard stand still).
        static float Closing(Hop h) => Mathf.Abs((h.To != null ? h.To.Vx : 0f) - (h.From != null ? h.From.Vx : 0f));

        // s after getting up before a jump from the quay: 8 of s2_a_v3's 11 first-boat failures jumped within 6 s of standing
        // up (median 3.8 s, against 13.3 s for the jumps that made it)
        const double QuaySettle = 2.5;
        // s after hopping back onto the quay before the next jump from it; after a back-hop it also looks down the whole line
        // (as a good player does), so it does not jump again into a line that only rides on and comes back
        const double BackSettle = 1.5;

        // The jump to make next, looking down the whole line of boats: from the quay only into a line that goes on
        // (how far it looks is its skill: a novice two hops, a good player all five); from a boat the line that gets
        // furthest - on, or back towards the quay - or none when every way ends in a tunnel.
        Hop PlanBoats(int here, GardenModel.Boat on)
        {
            if (here >= 4) return null;
            if (here < 0 && T - upAt < QuaySettle) return null;
            if (here < 0 && T - backAt < BackSettle) return null;
            float rel = on != null ? pL.x - on.XAt(T) : pL.x;
            float slack = PlanSlack(HopKey(here, here + 1));
            int depth = peopleDepth > 0 ? peopleDepth : P.Skill == "novice" ? 2 : P.Skill == "good" ? 5 : 3;
            if (backHops > 0) depth = 5;
            double t0 = T + Math.Max(HopRunUpTime + .05, P.Reaction + HopRunUpTime);
            double t1 = on != null ? Math.Min(TunnelTime(on, rel, T), T + P.Lookahead + 1.5) : T + P.Lookahead + 2.0;
            Hop best = null;
            foreach (var h in Hops(here, on, rel, T, here + 1, t0, t1, slack, .05, true))
            {
                h.Then = Chain(h.ToLane, h.To, h.LandRel, h.Land + .35, depth - 1, slack);
                if (best == null || h.Then.Better(best.Then)) best = h;
            }
            if (on != null && (best == null || best.Then.Kind < 2))
                foreach (var h in Hops(here, on, rel, T, here - 1, t0, t1, slack, .05, true))
                {
                    h.Then = Chain(h.ToLane, h.To, h.LandRel, h.Land + .35, depth - 1, slack);
                    if (best == null || h.Then.Better(best.Then)) best = h;
                }
            if (best == null) return null;
            if (on == null && best.Then.Kind < 2) return null;
            if (on != null && best.Then.Kind == 0) return null;
            return best;
        }

        // Just before the tunnel: the jump that comes out best, wide landings taken.
        Hop Emergency(int here, GardenModel.Boat on, float rel)
        {
            double t0 = T + HopRunUpTime + .05, t1 = T + 1.5;
            float wide = EmergencySlack(HopKey(here, here + 1));
            Hop best = null;
            foreach (int to in new[] { here + 1, here - 1 })
                foreach (var h in Hops(here, on, rel, T, to, t0, t1, wide, .05))
                {
                    h.Then = Chain(h.ToLane, h.To, h.LandRel, h.Land + .35, 2, wide);
                    if (best == null || h.Then.Better(best.Then)) best = h;
                }
            return best;
        }

        // Where the line of hops from a state (lane, its boat, where along the deck, a time) can end, `depth` hops on.
        Outcome Chain(int lane, GardenModel.Boat on, float rel, double t, int depth, float slack)
        {
            if (lane >= 4) return new Outcome { Kind = 3, At = t };
            if (lane < 0) return new Outcome { Kind = 1, At = t };
            double last = TunnelTime(on, rel, t);
            if (on == null || last <= t + HopRunUpTime) return new Outcome { Kind = 0, At = t };
            if (depth <= 0) return new Outcome { Kind = 2, At = t + (4 - lane) * 3.0 };
            var best = new Outcome { Kind = 0, At = last };
            foreach (var h in Hops(lane, on, rel, t, lane + 1, t + HopRunUpTime, Math.Min(last, t + 8.0), slack, .1))
            {
                var o = Chain(h.ToLane, h.To, h.LandRel, h.Land + .35, depth - 1, slack);
                if (o.Better(best)) best = o;
                if (best.Kind == 3) break;
            }
            return best;
        }

        // When someone standing `rel` along the boat's deck is carried under the tunnel's eave.
        static double TunnelTime(GardenModel.Boat on, float rel, double t)
        {
            if (on == null) return t + 30.0;
            float v = on.Vx;
            if (Mathf.Abs(v) < .01f) return t + 30.0;
            float x = on.XAt(t) + rel;
            double dt = (17.6f * Mathf.Sign(v) - x) / v;
            return dt <= 0 ? t : t + dt;
        }

        static string HopKey(int from, int to) => "boat:" + (from < 0 ? "quay" : from.ToString()) + ">" + (to >= 4 ? "yard" : to < 0 ? "quay" : to.ToString());

        // Each target's earliest good jump from a state (lane `fromLane`, -1 the quay; on boat `from` at `rel0` along its
        // deck, on the quay at x = rel0; at time `now`) to lane `toLane` (4 the gate yard, -1 the quay), taking off
        // between t0 and t1.
        System.Collections.Generic.List<Hop> Hops(int fromLane, GardenModel.Boat from, float rel0, double now, int toLane, double t0, double t1, float slack, double step, bool crowd = false)
        {
            var found = new System.Collections.Generic.List<Hop>(2);
            if (toLane >= 0 && toLane < 4)
            {
                foreach (var b in g.Boats)
                {
                    if (b.Lane != toLane) continue;
                    for (double tau = t0; tau <= t1; tau += step)
                    {
                        var h = TryHop(fromLane, from, rel0, now, toLane, b, tau, slack, crowd);
                        if (h != null) { found.Add(h); break; }
                    }
                }
            }
            else
                for (double tau = t0; tau <= t1; tau += step)
                {
                    var h = TryHop(fromLane, from, rel0, now, toLane, null, tau, slack);
                    if (h != null) { found.Add(h); break; }
                }
            return found;
        }

        // A take-off at tau, if it lands well: where on its deck (or the quay) to take off and how much sideways to run.
        // The jump keeps the boat's speed it leaves (RagdollPawn: in the air a pawn keeps what it jumped off's speed).
        Hop TryHop(int fromLane, GardenModel.Boat from, float rel0, double now, int toLane, GardenModel.Boat to, double tau, float slack, bool crowd = false)
        {
            float uxMax = Mathf.Sqrt(SprintSpeed * SprintSpeed - HopUz * HopUz);
            float walk = Mathf.Max(0f, (float)(tau - now) - HopRunUpTime) * RunSpeed;
            float lo, hi;
            if (from != null) { lo = -GardenModel.DeckHalfX + .7f; hi = -lo; }
            else if (fromLane < 0) { lo = -8.6f; hi = 8.6f; }
            else { lo = -12.5f; hi = 12.5f; }
            lo = Mathf.Max(lo, rel0 - walk);
            hi = Mathf.Min(hi, rel0 + walk);
            if (lo > hi) return null;
            float baseX = from != null ? from.XAt(tau) : 0f;
            float vFrom = from != null ? from.Vx : 0f;
            double land = tau + HopFlight;
            float rel, ux, landX;
            if (to != null)
            {
                float xc = to.XAt(land);
                if (Mathf.Abs(xc) > 15.5f) return null;
                float want = xc - baseX - vFrom * HopFlight;
                rel = Mathf.Clamp(want, lo, hi);
                ux = Mathf.Clamp((want - rel) / HopFlight, -uxMax, uxMax);
                landX = baseX + rel + (vFrom + ux) * HopFlight;
                if (Mathf.Abs(landX - xc) > GardenModel.DeckHalfX - 1.2f - slack || Mathf.Abs(landX) > 16.5f) return null;
                if (crowd)
                {
                    // Three on a deck is full; someone standing (or landing) where it would land: a metre along the
                    // deck instead, or not this boat.
                    if (Load(to, land, landX - xc, out bool near) >= 3) return null;
                    if (near)
                    {
                        bool moved = false;
                        foreach (float shift in new[] { 1.3f, -1.3f })
                        {
                            float w2 = want + shift;
                            float r2 = Mathf.Clamp(w2, lo, hi);
                            float u2 = Mathf.Clamp((w2 - r2) / HopFlight, -uxMax, uxMax);
                            float l2 = baseX + r2 + (vFrom + u2) * HopFlight;
                            if (Mathf.Abs(l2 - xc) > GardenModel.DeckHalfX - .7f - slack || Mathf.Abs(l2) > 16.5f) continue;
                            Load(to, land, l2 - xc, out bool near2);
                            if (near2) continue;
                            rel = r2; ux = u2; landX = l2; moved = true;
                            break;
                        }
                        if (!moved) return null;
                    }
                }
            }
            else
            {
                float span = toLane < 0 ? 8.8f : 12.8f;
                rel = Mathf.Clamp(rel0, lo, hi);
                float land0 = baseX + rel + vFrom * HopFlight;
                float target = Mathf.Clamp(land0, -span + .6f + slack, span - .6f - slack);
                ux = Mathf.Clamp((target - land0) / HopFlight, -uxMax, uxMax);
                landX = land0 + ux * HopFlight;
                if (Mathf.Abs(landX) > span - .3f) return null;
            }
            if (from != null && Mathf.Abs(baseX + rel) > 17.6f) return null;
            return new Hop
            {
                Take = tau, Land = land, From = from, To = to, FromLane = fromLane, ToLane = toLane, DeckX = rel, Ux = ux,
                Dir = toLane > fromLane ? 1f : -1f, LandX = landX, LandRel = to != null ? landX - to.XAt(land) : landX,
                Key = HopKey(fromLane, toLane),
            };
        }

        // How many others will be on boat `b` near time t (riding it now, or landing on it then), and whether one stands
        // or lands within a metre of `rel` along its deck.
        int Load(GardenModel.Boat b, double t, float rel, out bool near)
        {
            int n = 0;
            near = false;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null) continue;
                if (o.Riding == b)
                {
                    n++;
                    if (Mathf.Abs(o.Local.x - b.XAt(T) - rel) < 1.1f) near = true;
                }
                else if (o.LandingOn == b && Math.Abs(o.LandingAt - t) < 2.0)
                {
                    n++;
                    if (Mathf.Abs(o.LandingRel - rel) < 1.1f) near = true;
                }
            }
            return n;
        }

        // The run-up's start, its take-off spot and its direction, where they are now (they ride with the boat).
        void HopGeometry(Hop h, out Vector3 take, out Vector3 dir)
        {
            float baseX = h.From != null ? h.From.XAt(T) : 0f;
            float edge = h.FromLane < 0 ? GardenModel.QuayEdgeZ : h.FromLane >= 4 ? GardenModel.YardZ
                : GardenModel.LaneZ[h.FromLane] + h.Dir * GardenModel.DeckHalfZ;
            take = new Vector3(baseX + h.DeckX, pL.y, edge - h.Dir * HopEdge);
            dir = new Vector3(h.Ux, 0f, h.Dir * HopUz).normalized;
        }

        Vector3 ReadySpot(Hop h)
        {
            HopGeometry(h, out var take, out var dir);
            return take - dir * HopRunUp;
        }

        Cmd HopRun()
        {
            var h = hop;
            HopGeometry(h, out var take, out var dir);
            var ready = take - dir * HopRunUp;
            if (!h.Running)
            {
                if (T < h.GoAt)
                {
                    var c = Hold(ready, "배 점프 준비");
                    c.PreSprint = h.GoAt - T < .45;
                    return c;
                }
                h.Running = true;
                RunStart(Vector3.Cross(dir, Flat(pL - ready)).y);
            }
            var run = new Cmd { Dir = dir, Speed = new Vector2(h.Ux, HopUz).magnitude, Sprint = true, NoGuard = true, Precise = true, Intent = "배로 도움닫기" };
            bool atEdge = h.Dir > 0f ? pL.z >= take.z - .05f : pL.z <= take.z + .05f;
            if (atEdge || T > h.GoAt + HopRunUpTime + .3)
            {
                run.Jump = true;
                h.Jumped = true;
                h.JumpedAt = T;
                run.Intent = "배로 점프";
            }
            return run;
        }

        Cmd HopAir()
        {
            var h = hop;
            double land = h.JumpedAt + HopFlight;
            float vFrom = h.From != null ? h.From.Vx : 0f;
            float ux = h.Ux;
            if (h.To != null)
            {
                float left = (float)Math.Max(.1, land - T);
                float want = (h.To.XAt(land) - pL.x) / left - vFrom;
                ux = Mathf.Clamp(want, -1.6f, 1.6f);
            }
            var dir = new Vector3(ux, 0f, h.Dir * HopUz);
            return new Cmd { Dir = dir.normalized, Speed = Mathf.Min(SprintSpeed, dir.magnitude), Sprint = true, NoGuard = true, Precise = true, Intent = "배로 점프" };
        }

        // ------------------------------------------------------------------ people

        // Knock an opponent over when it pays: most when there is water behind it.
        bool Dive(out PawnInput input)
        {
            input = default;
            if (!Pawn.Grounded || T < diveCooldown || Pawn.Exhausted || Pawn.Stamina < .1f) return false;
            if ((hop != null && hop.Committed) || drumPhase >= 2 || gateGoing >= 0 || robotGoing >= 0) return false;
            if (GaitDrumNoDive()) return false;   // (-botGait drum_fix: a bot held in the drum queue dives at no one)
            // A few dives a stretch, then on with the race: a raider who only fights never gets through (seed 5000: 20
            // dives on the quay and the whole quay rescued).
            if (stageDives >= (Raider ? 4 : 2)) return false;
            // A knock-down on flat ground costs the diver about as much as the victim: only a raider bothers, now and then.
            // Water behind the victim is what makes a dive worth it (a respawn far back).
            float want = P.Aggression * (Raider ? 1.5f : 1f);
            if (want < .05f) return false;
            bool plainOk = Raider && T >= plainCooldown && clock > 5f;
            SmartBot best = null;
            float bestValue = 0f;
            bool bestWater = false;
            Vector3 bestDir = Vector3.zero;
            foreach (var o in world.Bots)
            {
                if (o.Team == Team || o.Pawn == null || o.Pawn.State != PawnState.Active) continue;
                // (flag gang: not at one a teammate is working, unless it is its gang's victim; never at one maneuvering)
                if (H.Gang && !MayAttack(o, "dive")) continue;
                var rel = Flat(o.Local - pL);
                float d = rel.magnitude;
                if (d < .5f || d > 3.3f || Mathf.Abs(o.Local.y - pL.y) > .6f) continue;
                float hit = d / 6f;
                var aim = Flat(o.Local + o.LocalVel * hit - pL);
                if (aim.sqrMagnitude < .01f) continue;
                var dir = aim.normalized;
                if (!DiveOk(dir, o)) continue;   // (flags gang and lane: its line clear, M6)
                if (GaitAimedNo(o, dir, 3.4f)) continue;   // (-botGait section 11: the gate, the pile, the queue at READY)
                // My dive must end on something, and its slide must not cross water.
                if (!g.Floor(g.W(pL + dir * 1.2f), 1.2f, 1.6f, out float midFloor) || midFloor < g.W(pL).y - HipHeight - 1.2f) continue;
                if (!g.Floor(g.W(pL + dir * 2.4f), 1.2f, 1.6f, out float myFloor) || myFloor < g.W(pL).y - HipHeight - 1.2f) continue;
                bool water = !g.Floor(g.W(o.Local + dir * 1.6f), 1.2f, 1.6f, out float there) || there < g.W(o.Local).y - HipHeight - 1.2f;
                if (!water && !plainOk) continue;
                // The same pawn twice in half a minute is enough.
                if (divesAt.TryGetValue(o, out var past) && T - past.since < 30.0 && past.n >= 2) continue;
                float payoff = water ? 1.9f : .38f;
                if (o.Stage == GardenStage.Lock) payoff += .25f;   // the current carries it back
                // What it risks itself: its slide runs on past the victim, and a drum is small and moving. The bolder
                // the bot, the less it counts that.
                float risk = 0f;
                if (!g.Floor(g.W(pL + dir * 3.4f), 1.2f, 1.6f, out float far) || far < g.W(pL).y - HipHeight - 1.2f) risk += .6f;
                if (g.DrumUnder(pL, 0f) >= 0) risk += .25f;
                // On a boat's narrow moving deck only with deck all the way (batch b2: divers went in with the victim).
                if (Riding != null) { if (risk > 0f) continue; risk += .3f; }
                float value = want * payoff - .42f - risk * 1.9f * (1f - .5f * P.Aggression);
                if (value > bestValue) { bestValue = value; best = o; bestDir = dir; bestWater = water; }
            }
            if (best == null || !world.Claim(this, best, T, T + 1.5)) return false;
            var w = g.WDir(bestDir);
            w.y = 0f;
            input.move = w.normalized;
            input.sprint = true;
            input.shove = true;
            ownDive = true;
            tapUp = rng.NextDouble() < P.GetUpEarly;
            divedAt = T;
            diveAt = best;
            best.gaitDivedOnT = T;   // (-botGait section 11 pile_any)
            diveCooldown = T + 2.5 + rng.NextDouble() * 2.0 * (1f - P.Aggression);
            if (!bestWater) plainCooldown = T + 7.0 + rng.NextDouble() * 6.0;
            divesAt[best] = divesAt.TryGetValue(best, out var had) && T - had.since < 30.0 ? (had.n + 1, had.since) : (1, T);
            Dives++;
            stageDives++;
            Intent = "상대 밀치기";
            world.Line("bot_dive")?.S("bot", Name).S("victim", best.Name).S("stage", Stage.ToString()).F("value", bestValue, "0.##").B("water", bestWater)
                 .F("d", Flat(best.Local - pL).magnitude, "0.##").B("busy", best.Maneuvering()).End();
            return true;
        }

        // An opponent diving at it: step aside (if it notices).
        bool Dodge(out PawnInput input)
        {
            input = default;
            if (T < dodgeUntil)
            {
                input.move = g.WDir(dodgeDir);
                input.sprint = true;
                Intent = "피하기";
                return true;
            }
            if (!Pawn.Grounded) return false;
            foreach (var o in world.Bots)
            {
                if (o.Team == Team || o.Pawn == null || !o.Pawn.Diving) continue;
                var rel = Flat(pL - o.Local);
                float d = rel.magnitude;
                var v = Flat(o.LocalVel);
                if (d > 3.2f || v.magnitude < 3.5f || Vector3.Dot(v.normalized, rel / Mathf.Max(d, .01f)) < .8f) continue;
                if (lastDodgeFrom == o.Index && T - lastDodgeStamp < 1.5) return false;
                lastDodgeFrom = o.Index;
                lastDodgeStamp = T;
                if (rng.NextDouble() >= P.Dodge) return false;
                var side = Vector3.Cross(Vector3.up, v.normalized);
                if (!g.Floor(g.W(pL + side * 1.2f), 1f, 1.5f, out _)) side = -side;
                dodgeDir = side;
                dodgeUntil = T + .45;
                Dodges++;
                world.Line("bot_dodge")?.S("bot", Name).S("from", o.Name).End();
                input.move = g.WDir(side);
                input.sprint = true;
                Intent = "피하기";
                return true;
            }
            return false;
        }

        static readonly bool NoLying = System.Array.IndexOf(BotPlayConfig.Args, "-botNoLying") >= 0;   // (no look for its way while it lies)

        // Knocked over or after its own dive: tap to get up early when it can.
        PawnInput Down(RagdollPawn pawn)
        {
            var input = default(PawnInput);
            Intent = ownDive ? "일어나기" : "넘어짐";
            if (wayPilot != null && !NoLying && (!ownDive || wayPilot.LooksLying)) wayPilot.Lies(pawn, T);
            // (only while it lies: a press on its last step of getting up is a jump on its first step up - R1152)
            if (ownDive && tapUp && pawn.State == PawnState.Ragdoll && T - divedAt > .18 && pawn.HorizontalSpeed < 3f && T >= nextTap)
            {
                input.jump = true;
                nextTap = T + .12;
            }
            return input;
        }

        // Held: a moment's surprise (0.6-1.8 s), then a click every 0.65-0.95 TapEvery with a jump every third one, pulling away
        // from the captor - or against the way it hauls when that is toward the water (TutorialBots.cs:133-146; the struggle
        // counts both as pulling, RagdollPawn.cs:1916-1921). R1155: the game's meter is 24 clicks now (x1.25 pulling, x1.15
        // jumping, was 9), so bots click at a person's mashing rate (5-7 a second; it was 1-1.5 TapEvery) or they would hang
        // on for 5-8 s. Worked out, not measured: free of a person ~3-4 s after the grab for a good bot, ~5-6 s a novice.
        PawnInput Struggle()
        {
            var input = default(PawnInput);
            Intent = "잡혀서 버둥대기";
            if (act != Act.None && act != Act.Drag) EndAct("held");
            if (heldSince < 0) { heldSince = T; heldDelay = .6 + 1.2 * rng.NextDouble(); }
            Vector3 away = captor != null ? Flat(pL - captor.Local) : -Flat(g.LDir(Pawn.Facing));
            away = away.sqrMagnitude > .0001f ? away.normalized : Vector3.forward;
            var pull = away;
            if (!Solid(pL + away * 1.1f, feetY))
            {
                // Away from the captor is the water: against its haul, else along the edge.
                var haul = captor != null ? Flat(captor.LocalVel) : Vector3.zero;
                var side = Vector3.Cross(Vector3.up, away);
                if (haul.sqrMagnitude > .25f && Solid(pL - haul.normalized * 1.1f, feetY)) pull = -haul.normalized;
                else if (Solid(pL + side * 1.1f, feetY)) pull = side;
                else if (Solid(pL - side * 1.1f, feetY)) pull = -side;
                else pull = -away;
            }
            var w = g.WDir(pull);
            w.y = 0f;
            input.move = w.normalized;
            if (T - heldSince < heldDelay) return input;
            if (T >= nextTap)
            {
                nextTap = T + P.TapEvery * (.65 + .3 * rng.NextDouble());
                tapCount++;
                input.shove = true;
                input.jump = tapCount % 3 == 0;
            }
            return input;
        }

        // Its body's changes: a dive that knocked someone over, a knock-down.
        void WatchBody(RagdollPawn pawn)
        {
            var state = pawn.State;
            if (diveAt != null && T - divedAt < .8 && diveAt.Pawn != null && diveAt.Pawn.State == PawnState.Ragdoll
                && Flat(diveAt.Local - pL).magnitude < 1.8f)
            {
                Tackles++;
                diveAt.TackledBy = this;
                diveAt.TackledAt = T;
                // (-botGait, round 4 1e: the round-3 credit rule gates this line only, not the tackle's effects)
                if (world.Gait == null || world.Gait["tackle_credit"] <= 0f || !GaitVictimDiving(diveAt))
                world.Line("bot_tackle")?.S("bot", Name).S("victim", diveAt.Name).S("stage", diveAt.Stage.ToString())
                     .B("busy", diveAt.Maneuvering()).End();
                Tackled(diveAt);
                diveAt = null;
            }
            if (diveAt != null && T - divedAt >= .8) diveAt = null;
            GaitWatchTackle();   // (-botGait: a travel dive that knocks someone over)
            GaitWatchDive(pawn);   // (-botGait: the game's own dive cooldown)
            if (state == PawnState.Ragdoll && lastState == PawnState.Active && !ownDive)
            {
                // Knocked down by an obstacle: the plaza's bars count as a failure there.
                if (Stage == GardenStage.Plaza && key == "bar") { Memory.Fail("bar", clock); Fails++; }
                world.Line("bot_down")?.S("bot", Name).S("stage", Stage.ToString()).S("key", key).End();
                gaitKnockedAt = T;   // (-botGait section 11 fix_pile)
                NoteReset("down");
                drumPhase = drumPhase == 3 ? 0 : drumPhase;
                if (hop != null && !hop.Jumped) hop = null;
                gateGoing = robotGoing = -1;
            }
            if (state == PawnState.Active && lastState != PawnState.Active) ownDive = false;
            lastState = state;
        }

        // ------------------------------------------------------------------ the hands

        struct Cmd
        {
            public Vector3 Goal;         // where to go (garden frame), when Dir is zero
            public Vector3 Dir;          // or which way to run
            public float Speed;          // m/s over what it stands on
            public float Stop;           // m from the goal that is close enough
            public Vector3 Feed;         // m/s added (against a current)
            public bool Sprint, PreSprint, Jump, Precise, NoGuard, Shove;
            public string Intent;
            public MotorKind Motor;      // Stage 2b-13: Exact (default: today's analog steering), Bounded or Free
            public bool Tight;           // Stage 2b-13: a tight spot where the keyboard motor keeps its hands off
        }

        Cmd Walk(Vector3 goal, bool sprint, string intent) =>
            new Cmd { Goal = goal, Speed = sprint ? SprintSpeed : RunSpeed, Sprint = sprint, Stop = .15f, Intent = intent };

        Cmd Hold(Vector3 at, string intent) => new Cmd { Goal = at, Speed = RunSpeed, Stop = .12f, Precise = true, Intent = intent };

        Cmd Air(Vector3 aim, string intent)
        {
            var rel = Flat(aim - pL);
            return new Cmd { Dir = rel.sqrMagnitude > .01f ? rel.normalized : Vector3.zero, Speed = SprintSpeed, Sprint = true, NoGuard = true, Precise = true, Intent = intent };
        }

        Vector3 AimNoise(Vector3 aim, Vector3 from)
        {
            float a = BotPersona.Gauss(rng, P.AimNoise);
            var rel = Flat(aim - from);
            return from + Quaternion.AngleAxis(a, Vector3.up) * rel + Vector3.up * (aim.y - from.y);
        }

        PawnInput Hands(Cmd c)
        {
            var input = default(PawnInput);
            float top = Mathf.Max(.1f, Pawn.TopSpeed);
            Vector3 want;
            float left = -1f;                   // (flag keys: metres to the goal's stop ring; -1 a run along a direction)
            if (c.Dir.sqrMagnitude > .001f) want = c.Dir.normalized * c.Speed;
            else
            {
                var rel = Flat(c.Goal - pL);
                float d = rel.magnitude;
                left = d - c.Stop;
                float speed = Mathf.Min(c.Speed, Mathf.Sqrt(2f * 9f * Mathf.Max(0f, d - c.Stop)));
                want = d > c.Stop ? rel / d * speed : Vector3.zero;
            }
            want += c.Feed;
            bool keys = H.Keys && KeysTake(c, want);   // (flag keys: the keyboard takes this frame - SmartBot.Keys.cs)
            if (!c.Precise && P.Wobble > 0f && !H.Lane && !keys && want.sqrMagnitude > .25f)   // (flag lane: no shared-period wobble)
                want = Quaternion.AngleAxis(P.Wobble * Mathf.Sin((float)(T * Math.PI * .7) + wobblePhase), Vector3.up) * want;
            var move = want / top;
            if (move.sqrMagnitude > 1f) move.Normalize();
            LastGoal = c.Dir.sqrMagnitude > .001f ? pL + c.Dir : c.Goal;
            if (move.sqrMagnitude < .0025f) move = Vector3.zero;
            if (keys) move = KeysMove(want, left);
            else if (H.Keys) KeysRest(move);
            if (!c.NoGuard && !c.Jump && move != Vector3.zero && Pawn.Grounded)
            {
                var guarded = Guard(move);
                if (keys && guarded != move) KeysGuarded();
                move = guarded;
            }
            LastMove = move;
            lastMotor = keys ? MotorKind.Free : c.Motor == MotorKind.Free ? MotorKind.Exact : c.Motor;
            var w = g.WDir(move);
            w.y = 0f;
            input.move = w;
            input.sprint = ((c.Sprint && want.magnitude > RunSpeed + .05f) || c.PreSprint) && Pawn.Stamina > .03f && !Pawn.Exhausted;
            if (c.Sprint && c.Speed >= SprintSpeed && move == Vector3.zero) input.sprint = false;
            if (c.Shove && Pawn.Grounded && Pawn.Stamina > .1f && !Pawn.Exhausted && T >= diveCooldown)
            {
                input.shove = true;
                input.sprint = true;
                ownDive = true;
                tapUp = rng.NextDouble() < P.GetUpEarly;
                divedAt = T;
                diveCooldown = T + 2.0;
            }
            if (c.Jump && T >= jumpReadyAt && Pawn.Grounded)
            {
                input.jump = true;
                jumpReadyAt = T + .45;
                Jumps++;
            }
            if (!string.IsNullOrEmpty(c.Intent)) Intent = c.Intent;
            return input;
        }

        // Do not walk off an edge it does not mean to jump from.
        Vector3 Guard(Vector3 move)
        {
            var dir = Flat(move).normalized;
            var probe = g.W(pL + dir * .5f);
            float floor = g.W(pL).y - HipHeight;
            if (g.Floor(probe, 1f, 1.5f, out float y) && y > floor - 1.3f) return move;
            var side = Vector3.Cross(Vector3.up, dir);
            var slide = side * Vector3.Dot(move, side);
            var probe2 = g.W(pL + (slide.sqrMagnitude > .0001f ? slide.normalized : side) * .5f);
            if (slide.sqrMagnitude > .01f && g.Floor(probe2, 1f, 1.5f, out float y2) && y2 > floor - 1.3f) return slide;
            return Vector3.zero;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return (a + ab * t - p).magnitude;
        }
    }
}
