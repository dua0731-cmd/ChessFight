using System.Text;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // Stage 2b's shared frame (RigWork/ai-bot-test/human_ref/STAGE2B_SPEC.md 2.1, 2.2; 2b-2): the -botHuman flags, the
    // motor's own random stream, the switch-off rules every people-like movement item obeys, and the measuring that
    // changes nothing (bot_run, bot_reset, bot_backoff, the mv line, the smart_summary counters). With every flag off a
    // bot plays exactly as the build that closed 2a: nothing here draws from rng or changes a command.
    public sealed partial class SmartBot
    {
        public enum MotorKind { Exact, Bounded, Free }

        public BotHuman H;                         // which Stage 2b items are on (set by the runner after construction)
        readonly System.Random mrng;               // per-frame draws of the 2b items (taps, drift, lateness, chains)
        public readonly float MotorLane0, MotorCam0;   // mrng's first two draws, logged in bot_info (M1's spread check)
        float stepDt = .02f;                       // Step's dt (Hands reads it)
        MotorKind lastMotor;
        double barJumpAt = -99;                    // a plaza bar jump was pressed at

        // The camera's yaw in the garden frame (deg). Until 2b-4 it simply follows the move direction (the body's facing
        // when standing).
        float camYaw;

        // smart_summary counters (each later item counts its own)
        public int Looks, Taps, Stutters, Follows, HopChains, GangCalls, GangJoins, Runs;
        public float LateSeconds, SwivelSeconds;
        float openMoving, openSprint;
        public float SprintShare => openMoving > 0f ? openSprint / openMoving : 0f;

        // the committed run that bot_go announced and bot_run has not logged yet
        string runPending;
        double runGoAt;

        // the standing-swivel window (T9): body yaw at its start
        double swivelFrom = -1;
        float swivelYaw;

        // ------------------------------------------------------------------ switch-off rules (2.2)

        // The bot's own state: while this holds no item adds anything (no lane offset, tap, pace step, idle box, motor,
        // lateness change or social start). The planners keep exact control from the go decision to the landing.
        bool Locked()
        {
            if (hop != null && (hop.Committed || hop.Running || hop.Jumped)) return true;
            if (LandingOn != null) return true;
            if (drumPhase >= 2) return true;
            if (gateGoing >= 0 || robotGoing >= 0) return true;
            if (T - barJumpAt < .9) return true;
            if (carriedBy != null) return true;
            if (Pawn == null || !Pawn.Grounded || Pawn.BeingHeld) return true;
            if (act != Act.Drag && Pawn.HoldingPawn(out _)) return true;
            return false;
        }

        // A bot as a target (skeptic correction M2): only a maneuver makes it untouchable. A downed or held pawn is not
        // grounded and stays a valid target (the toy after a tackle, a gang holder's grab); the items that pick targets
        // add their own band tests (a gate's z band, a robot band, a geyser's need).
        // (air false: a plain jump or stumble in the air does not count; the per-frame end of an act uses that, M3)
        public bool Maneuvering(bool air = true)
        {
            if (hop != null && (hop.Committed || hop.Running || hop.Jumped)) return true;
            if (LandingOn != null) return true;
            if (drumPhase >= 2) return true;
            if (gateGoing >= 0 || robotGoing >= 0) return true;
            if (T - barJumpAt < .9) return true;
            if (carriedBy != null) return true;
            return air && Pawn != null && !Pawn.Grounded && Pawn.State == PawnState.Active;
        }

        // ------------------------------------------------------------------ the runner's section line

        // A new section reached: the social clock that SocialHold reads starts again (it expires outside the garden too).
        public void NoteSection(int idx)
        {
            socialSinceStage = 0f;
        }

        // ------------------------------------------------------------------ committed runs (bot_run, bot_reset, bot_backoff)

        void NoteGo(string k)
        {
            runPending = k;
            runGoAt = T;
        }

        // The first frame of the committed run (past the go's hold): delay since bot_go, the offset from the hold line
        // across the run, the speed.
        void RunStart(float lat)
        {
            if (runPending == null) return;
            Runs++;
            world.Line("bot_run")?.S("bot", Name).S("at", runPending).F("delay_s", (float)(T - runGoAt), "0.###")
                 .F("lat", lat, "0.##").F("v", Flat(vL).magnitude, "0.##").End();
            lastRunKey = runPending;   // (read by 2b-8's followers)
            lastRunAt = T;
            lastRunPos = pL;
            runPending = null;
        }

        void NoteBackOff(string k, bool follow = false)
        {
            lastBackKey = k;   // (read by 2b-8's followers)
            lastBackAt = T;
            var l = world.Line("bot_backoff")?.S("bot", Name).S("at", k).B("ran", runPending == null);
            if (follow) l = l?.B("follow", true);
            l?.End();
            runPending = null;
        }

        // A plan dropped (a fall, a respawn or rescue, a knock-down, a lost hop). Logged only when a go had not run yet:
        // bot_run = bot_go - bot_backoff - bot_reset (before_run).
        void NoteReset(string why)
        {
            if (runPending == null) return;
            // (a knock-down keeps a drum run-up and a hop already in the air)
            if (why == "down" && (runPending.StartsWith("drum") || (hop != null && hop.Jumped))) return;
            world.Line("bot_reset")?.S("bot", Name).S("at", runPending).S("why", why).F("after_s", (float)(T - runGoAt), "0.##").End();
            runPending = null;
        }

        // ------------------------------------------------------------------ 2b-3: the start (flag start)

        bool startSet, startOffSet;
        float startOff;                            // the spawn's lateral offset from the route's line (garden x, m)
        float startDiveAt = -1f;                   // race clock of the one forward dive-hop off the line, or -1
        float StartAt => P.StartReact + P.LateStart;

        // Until its reaction is over the bot stands (Sense still runs, and Think's clock with it, so the start scuffle
        // comes after the delay). The start dive is decided here, from mrng.
        bool StartWait(float clock)
        {
            if (!H.Start) return false;
            if (!startSet)
            {
                startSet = true;
                bool dive = P.Play >= 1.2f && mrng.NextDouble() < .5;
                float after = .3f + .7f * (float)mrng.NextDouble();
                startDiveAt = dive ? StartAt + after : -1f;
            }
            return clock < StartAt;
        }

        // For 12 s after its start the Plaza goal keeps the spawn's offset from the route's line and lets it go over 3 s,
        // so the twelve do not all cut to the centre line. Faded out over 2.5 m outside the tall bar's ring + 2 m
        // (skeptic correction S5) and off while a bar jump is planned.
        Vector3 StartAhead(Vector3 ahead, float clock)
        {
            if (!H.Start) return ahead;
            if (!startOffSet)
            {
                startOffSet = true;
                startOff = Mathf.Clamp(pL.x - ahead.x, -2.5f, 2.5f);
                world.Line("bot_start")?.S("bot", Name).F("at", StartAt, "0.###").F("off", startOff, "0.##")
                     .F("dive_at", startDiveAt, "0.##").End();
            }
            if (H.Lane) return ahead;   // (flag lane: startOff seeds the lane offset instead, LaneAhead)
            float t = clock - StartAt;
            if (t < 0f || t > 12f || T - barJumpAt < .9 || Mathf.Abs(startOff) < .01f) return ahead;
            float k = Mathf.Exp(-t / 3f);
            foreach (var bar in g.Bars)
                if (bar.Tall) k *= Mathf.Clamp01((Flat(pL - bar.Pivot).magnitude - (bar.Reach + .9f + 2f)) / 2.5f);
            return ahead + Vector3.right * (startOff * k);
        }

        // The playful ones' forward dive-hop off the line, U(.3, 1.0) s after their start: DiveHop's tests and the
        // teammate corridor (skeptic correction M6). Given up .8 s after its time.
        bool StartDive(out PawnInput input)
        {
            input = default;
            if (!H.Start || startDiveAt < 0f || clock < startDiveAt) return false;
            if (clock > startDiveAt + .8f || Stage != GardenStage.Plaza) { startDiveAt = -1f; return false; }
            var v = Flat(vL);
            if (v.magnitude < 2.3f || !Pawn.Grounded || T < diveCooldown || Pawn.Exhausted || Pawn.Grabbing || Locked() || !HopGround())
                return false;
            var dir = v.normalized;
            if (!SlideOk(dir) || !Solid(pL + dir * 3.4f, feetY) || OpponentNear(1.2f) || !DiveLaneClear(dir, 3.4f, null)) return false;
            var w = g.WDir(dir);
            w.y = 0f;
            input.move = w.normalized;
            input.sprint = true;
            input.shove = true;
            ownDive = true;
            tapUp = true;
            divedAt = T;
            diveAt = null;
            diveCooldown = T + 1.2;
            SocHops++;
            startDiveAt = -1f;
            Intent = "출발 다이빙";
            world.Line("soc_divehop")?.S("bot", Name).S("stage", Stage.ToString()).F("stamina", Pawn.Stamina, "0.##").S("why", "start").End();
            return true;
        }

        // No pawn but the target within .7 m of the slide's line, now or with .6 s of its motion (M6).
        bool DiveLaneClear(Vector3 dir, float len, SmartBot target)
        {
            foreach (var o in world.Bots)
            {
                if (o == this || o == target || o.Pawn == null) continue;
                for (int k = 0; k < 2; k++)
                {
                    var rel = Flat(o.Local + (k == 1 ? Flat(o.LocalVel) * .6f : Vector3.zero) - pL);
                    float along = Vector3.Dot(rel, dir);
                    if (along < -.3f || along > len + .5f) continue;
                    if ((rel - dir * along).magnitude < .7f) return false;
                }
            }
            return true;
        }

        // ------------------------------------------------------------------ 2b-10: dive-hop chains (flag hops)

        // People hop in bursts: a hunter or a joker on its own dive-hops three to seven times in a row along the plaza, the
        // canal and the landings and then runs for a while; a racer hardly does (STAGE2B_SPEC.md 2b-10). A novice or a
        // bystander hops one at a time as before (DiveHop's own gap). Every draw here is mrng's.
        int chainLeft;                             // dives left in the chain that is running (0: none)
        double chainNext = -1;                     // when its next dive, or the next chain, may come

        // Why a chain's dive did not go in a frame DiveHop was asked: seconds by stage and cause, smart_summary's hop_no.
        // (2b-10 second look, 12-14: what keeps a hunter from hopping is counted, not guessed.)
        //  off      between two chains                  rhythm   the gap inside a chain, the dive's own cooldown
        //  wait     it stands and waits                 opp      an opponent within 2.5 m
        //  respawn  the 5 s after a respawn             ground   HopGround says no (a bar within 8 m, the quay's edge,
        //                                                        a maneuver, a stage with no hops)
        //  slow     under 2.3 m/s, in the air, spent    breath   stamina under .35 (not hunters and jokers)
        //  edge     the slide would leave the floor     lane     a pawn on the slide's line
        //  hazard   HopSlide says no (a geyser, a waiting bot, toward the drums)
        //  hold     the slide would end within 2 m of the next spot it waits at      facing   (flag keys)
        enum HopNo { Off, Rhythm, Wait, Opponent, Respawn, Ground, Slow, Breath, Edge, Lane, Hazard, Hold, Facing, Count }
        static readonly string[] HopNoNames = { "off", "rhythm", "wait", "opp", "respawn", "ground", "slow", "breath", "edge", "lane", "hazard", "hold", "facing" };
        float[,] hopNo;
        HopNo chainWhy = HopNo.Off;                // what chainNext is waiting for

        void HopNote(HopNo why)
        {
            if (hopNo == null) hopNo = new float[(int)GardenStage.Exit + 1, (int)HopNo.Count];
            hopNo[(int)Stage, (int)why] += stepDt;
        }

        // "Plaza:off=3.2,ground=12.1;Canal:hazard=9.4" (seconds; causes under .05 s left out).
        string HopNoText()
        {
            if (hopNo == null) return "";
            var sb = new StringBuilder();
            for (int s = 0; s < hopNo.GetLength(0); s++)
            {
                bool any = false;
                for (int k = 0; k < (int)HopNo.Count; k++)
                {
                    if (hopNo[s, k] < .05f) continue;
                    if (!any) sb.Append(sb.Length > 0 ? ";" : "").Append(((GardenStage)s).ToString()).Append(':');
                    else sb.Append(',');
                    sb.Append(HopNoNames[k]).Append('=').Append(BotPlayLog.Num(Mathf.Round(hopNo[s, k] * 10f) / 10f));
                    any = true;
                }
            }
            return sb.ToString();
        }

        BotPlayLog HopsSummary(BotPlayLog l) => l?.S("hop_no", HopNoText());

        // 3 hunters and jokers, 2 returners and answerers, 1 racers, 0 hops as before.
        int ChainKind => P.Social == "hunter" || P.Social == "joker" ? 3 : P.Social == "returner" || P.Social == "answerer" ? 2
            : P.Social == "racer" ? 1 : 0;

        double ChainOff()
        {
            switch (ChainKind)
            {
                case 3: return 6.0 + 14.0 * mrng.NextDouble();
                case 2: return 15.0 + 25.0 * mrng.NextDouble();
                default: return 30.0 + 30.0 * mrng.NextDouble();
            }
        }

        int ChainLength()
        {
            switch (ChainKind)
            {
                case 3: return 3 + mrng.Next(5);   // 3-7
                case 2: return 2 + mrng.Next(3);   // 2-4
                default: return 1 + mrng.Next(2);  // 1-2
            }
        }

        // Whether a dive of a chain may come now, and if not, why. A chain runs only with no wait and no opponent within
        // 2.5 m (DiveHop is reached with no act); none starts in the 5 s after a respawn. A chain that could not go on for
        // 6 s (no ground, no speed, no breath) is over. (The spec said 4 m and 4 s: in a 12-bot garden that let hunters
        // start about one chain a run, s2c_hops16; fix of 2b-10. The spec's "none starts within 10 m of a hold spot" took
        // the quay and the landings away whole - Quay hops 124 -> 7; what that rule is for, a slide that ends among the
        // waiting, is now asked of every dive: DiveHop's HoldWithin(5.4 m), the slide's 3.4 m and 2 m. 12-14.)
        bool ChainDue(out HopNo why)
        {
            why = chainLeft > 0 && chainWhy == HopNo.Off ? HopNo.Rhythm : chainWhy;
            if (chainNext < 0) { chainNext = T + ChainOff() * mrng.NextDouble(); return false; }
            if (T < chainNext) return false;
            bool wait = waitKey != null, opp = !wait && OpponentNear(2.5f);
            why = wait ? HopNo.Wait : opp ? HopNo.Opponent : HopNo.Off;
            if (chainLeft > 0)
            {
                if (wait || opp || T - chainNext > 6.0) { ChainOver(); return false; }
                return true;
            }
            if (wait || opp) { ChainHold(why, .5); return false; }
            if (T - respawnedAt < 5.0) { why = HopNo.Respawn; ChainHold(why, .5); return false; }
            return true;
        }

        // The chain's next try comes in `s` seconds; `why` is what it waits for (the counters).
        void ChainHold(HopNo why, double s)
        {
            chainNext = T + s;
            chainWhy = why;
        }

        void ChainOver()
        {
            chainLeft = 0;
            chainNext = T + ChainOff();
            chainWhy = HopNo.Off;
        }

        // A dive of the chain went off: the chain's first one sets its length. Returns how many are left.
        int ChainDived()
        {
            if (chainLeft <= 0) { chainLeft = ChainLength(); HopChains++; }
            chainLeft--;
            if (chainLeft > 0) chainNext = T + .9 + .7 * mrng.NextDouble();
            else chainNext = T + ChainOff();
            chainWhy = chainLeft > 0 ? HopNo.Rhythm : HopNo.Off;
            return chainLeft;
        }

        // The next spot the planners will have it stand and wait at is within r: the drums' first ready spot from the ramp
        // and the west landing, the first sluice gate from the east landing, the boat spots along the quay. (A geyser's wait
        // line is HopSlide's own test; the plaza's bars are HopGround's.)
        bool HoldWithin(float r)
        {
            switch (Stage)
            {
                case GardenStage.Ramp:
                case GardenStage.WestLanding: return Flat(pL - new Vector3(-26.5f, 0f, 2.5f)).magnitude < r;
                case GardenStage.EastLanding: return true;
                case GardenStage.Quay:
                    return Flat(pL - new Vector3(Mathf.Clamp(pL.x, -8f, 8f), 0f, GardenModel.QuayEdgeZ - 1.2f)).magnitude < r;
                default: return false;
            }
        }

        // Water (or a drop) within r of where it stands, eight ways round.
        bool WaterWithin(float r)
        {
            for (int k = 0; k < 8; k++)
                if (!Solid(pL + Quaternion.AngleAxis(k * 45f, Vector3.up) * Vector3.forward * r, feetY)) return true;
            return false;
        }

        // What the slide's line needs on the ground the flag adds (HopGround has passed).
        //  canal    no geyser within 4.5 m of the line is up, or warns, at any time of the next 1.6 s
        //  landing  no waiting bot within 2 m of the line; on the west landing the slide ends on it and does not point at
        //           the drums (a dive toward them ended on their edge with no drum under it, s2_a_v2)
        bool HopSlide(Vector3 dir)
        {
            var end = pL + dir * 3.4f;
            switch (Stage)
            {
                case GardenStage.Canal:
                    foreach (var gy in g.Geysers)
                    {
                        if (SegmentDistance(Flat(pL), Flat(end), Flat(gy.Pos)) > 4.5f) continue;
                        for (int k = 0; k <= 8; k++) if (gy.Up(T + k * .2, .45f)) return false;
                    }
                    return true;
                case GardenStage.WestLanding:
                case GardenStage.EastLanding:
                    if (Stage == GardenStage.WestLanding && (dir.x > .5f || g.StageAt(end) != GardenStage.WestLanding)) return false;
                    if (Stage == GardenStage.EastLanding && g.StageAt(end) != GardenStage.EastLanding) return false;
                    foreach (var o in world.Bots)
                    {
                        if (o == this || o.Pawn == null || o.waitKey == null) continue;
                        if (SegmentDistance(Flat(pL), Flat(end), Flat(o.Local)) < 2f) return false;
                    }
                    return true;
                default: return true;
            }
        }

        // ------------------------------------------------------------------ 2b-6: lanes, spacing and route habits (flag lane)

        // The runner's route frame at the bot's own spot (world): the route point, its tangent and the metres along it.
        // Set each frame before Step while flag lane is on and the bot walks a lane stage.
        Vector3 routeHereW, routeTanW;
        float routeAlong = -1f;
        double routeFrameT = -1;

        public void RouteFrame(Vector3 here, Vector3 tangent, float along)
        {
            routeHereW = here;
            routeTanW = tangent;
            routeAlong = along;
            routeFrameT = GardenModel.Now;
        }

        public static bool LaneStage(GardenStage s) =>
            s == GardenStage.Plaza || s == GardenStage.Canal || s == GardenStage.Ramp || s == GardenStage.GateYard;

        GardenStage laneStage = GardenStage.None;
        bool laneHabitSet, laneUsed, laneReseed;
        float laneHabit, laneDrift, laneTarget, laneApplied, laneStartRelax = -1f, spaceSide, buddyGap, buddySide;
        double spaceUntil = -1, buddyUntil = -1;
        SmartBot buddy;
        int buddyStyle;                            // 1 side by side, 2 trailing
        float laneCap = -1f;                       // a buddy's speed cap this frame (m/s), or -1
        Vector3 laneGoal;                          // the goal LaneAhead gave this frame
        string laneIntent;
        readonly System.Collections.Generic.Dictionary<int, Vector2> freeCache = new System.Collections.Generic.Dictionary<int, Vector2>();
        public int LaneShifts, Buddies;

        // The walk goal on the Plaza, the Canal, the Ramp and the GateYard: the route's lookahead point moved across the
        // route by the bot's lane. The offset is its habit (scaled by the free half-width, at most 1.6 m: skeptic
        // correction M13) + a slow Ornstein-Uhlenbeck drift + the start's offset relaxing into the lane + a spacing shift,
        // or a buddy's line; clamped to the free half-widths. All of it is measured at the bot's own spot on the route and
        // carried along the route's normal (S10). Nothing while Locked; frozen through a geyser step-out or wait.
        Vector3 LaneAhead(Vector3 ahead, GardenStage stage, float clock)
        {
            laneCap = -1f;
            laneIntent = null;
            laneUsed = false;
            if (!H.Lane) return ahead;
            float dt = stepDt > 0f && stepDt <= .5f ? stepDt : .02f;
            Vector3 here, t;
            bool frame = routeFrameT == T;
            if (frame) { here = g.L(routeHereW); t = Flat(g.LDir(routeTanW)); }
            else { here = pL; t = Flat(ahead - pL); }
            if (t.sqrMagnitude < 1e-4f) return ahead;
            t.Normalize();
            var n = new Vector3(t.z, 0f, -t.x);    // the route's right
            if (stage != laneStage) { LaneEnter(stage, t, n); laneReseed = true; }
            if (Locked()) { laneApplied = 0f; laneReseed = true; return ahead; }
            var free = HalfFree(here, n, frame);
            // (on a new stage and after a Locked spell the lane starts from where the bot is: no pull to the route's line)
            if (laneReseed) { laneReseed = false; laneApplied = Mathf.Clamp(Vector3.Dot(Flat(pL - here), n), -free.x, free.y); }
            bool frozen = waitKey == "geyser" || Intent == "분수 피하기";
            if (!frozen)
            {
                float tau = Mathf.Max(1f, P.DriftTau);
                laneDrift += -laneDrift * dt / tau + .4f * Mathf.Sqrt(2f * dt / tau) * BotPersona.Gauss(mrng, 1f);
                float own = laneHabit * Mathf.Min(laneHabit >= 0f ? free.y : free.x, 1.6f) + laneDrift;
                if (buddy != null && (T > buddyUntil || buddy.Pawn == null || buddy.Pawn.State != PawnState.Active || buddy.Stage != stage
                    || Flat(buddy.Local - pL).magnitude > 6f)) buddy = null;
                if (buddy != null)
                {
                    // Side by side at its gap, or on its line behind it; never faster than it once level or close behind.
                    float bl = Vector3.Dot(Flat(buddy.Local - here), n);
                    own = buddyStyle == 1 ? bl + buddySide * buddyGap : bl;
                    float gap = Vector3.Dot(Flat(buddy.Local - pL), t);
                    float bv = Flat(buddy.LocalVel).magnitude;
                    if (buddyStyle == 2 && gap < buddyGap) laneCap = Mathf.Max(1f, bv * (gap < buddyGap - .5f ? .8f : 1f));
                    if (buddyStyle == 1 && gap < -.3f) laneCap = Mathf.Max(1f, bv * .9f);
                    laneIntent = buddyStyle == 1 ? "나란히 걷기" : "뒤따라 걷기";
                }
                if (T >= spaceUntil) LaneSpace(t, n, free);
                float target = own + (T < spaceUntil ? spaceSide * .8f : 0f);
                if (T < spaceUntil && laneIntent == null) laneIntent = "옆으로 비켜 걷기";
                if (stage == GardenStage.Plaza && H.Start && startOffSet)
                {
                    // The spawn's offset (2b-3) seeds the lane and relaxes into it over U(6, 10) s.
                    if (laneStartRelax < 0f) laneStartRelax = 6f + 4f * (float)mrng.NextDouble();
                    float ts = clock - StartAt;
                    if (ts < laneStartRelax)
                        target = Mathf.Lerp(Vector3.Dot(Vector3.right * startOff, n), target, Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, ts) / laneStartRelax));
                }
                laneTarget = Mathf.Clamp(target, -free.x, free.y);
                float want = laneTarget * LaneFade(stage, ahead + n * laneTarget, here, n);
                float rate = Mathf.Abs(want) < Mathf.Abs(laneApplied) ? 2.5f : 1.2f;
                laneApplied = Mathf.MoveTowards(laneApplied, want, rate * dt);
            }
            laneApplied = Mathf.Clamp(laneApplied, -free.x, free.y);
            laneUsed = true;
            laneGoal = ahead + n * laneApplied;
            return laneGoal;
        }

        // A new lane stage: the habit is redrawn with p .5 (the first keeps the persona's), and a teammate within 4 m ahead
        // on a similar heading may become a buddy for U(4, 12) s: side by side at .7-1.0 m (p .4), trailing 1.5-3 m
        // behind (p .35) or its own line (p .25). Every draw is made either way, so the stream never depends on who is near.
        void LaneEnter(GardenStage stage, Vector3 t, Vector3 n)
        {
            laneStage = stage;
            if (!laneHabitSet) { laneHabitSet = true; laneHabit = P.LaneHabit; }
            else if (mrng.NextDouble() < .5) laneHabit = Mathf.Clamp(BotPersona.Gauss(mrng, .45f), -.85f, .85f);
            double style = mrng.NextDouble();
            float dur = 4f + 8f * (float)mrng.NextDouble();
            float side = .7f + .3f * (float)mrng.NextDouble();
            float trail = 1.5f + 1.5f * (float)mrng.NextDouble();
            buddy = null;
            SmartBot mate = null;
            float best = 4f;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team != Team || o.Pawn == null || o.Pawn.State != PawnState.Active) continue;
                var rel = Flat(o.Local - pL);
                float d = rel.magnitude;
                if (d >= best || Vector3.Dot(rel, t) <= 0f) continue;
                var ov = Flat(o.LocalVel);
                if (ov.magnitude < .8f || Vector3.Angle(ov, t) > 30f) continue;
                mate = o;
                best = d;
            }
            int s = mate == null ? 0 : style < .4 ? 1 : style < .75 ? 2 : 0;
            world.Line("bot_lane")?.S("bot", Name).S("stage", stage.ToString()).F("habit", laneHabit, "0.##")
                 .S("mate", mate != null ? mate.Name : "-").S("style", s == 1 ? "side" : s == 2 ? "trail" : mate != null ? "own" : "-").End();
            if (s == 0) return;
            buddy = mate;
            buddyStyle = s;
            buddyUntil = T + dur;
            buddyGap = s == 1 ? side : trail;
            float lat = Vector3.Dot(Flat(pL - mate.Local), n);
            buddySide = Mathf.Abs(lat) > .1f ? Mathf.Sign(lat) : (laneHabit >= 0f ? 1f : -1f);
            Buddies++;
            world.Line("bot_buddy")?.S("bot", Name).S("mate", mate.Name).S("style", s == 1 ? "side" : "trail").F("s", dur, "0.#")
                 .F("gap", buddyGap, "0.##").S("stage", stage.ToString()).End();
        }

        // Another bot within 1.2 m ahead, .6 m to the side and heading within 30 degrees of the route: shift .8 m to the
        // freer side for U(2, 4) s (passing instead of running nose to tail).
        void LaneSpace(Vector3 t, Vector3 n, Vector2 free)
        {
            spaceSide = 0f;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null || o.Pawn.State != PawnState.Active) continue;
                var rel = Flat(o.Local - pL);
                float along = Vector3.Dot(rel, t), side = Vector3.Dot(rel, n);
                if (along <= 0f || along > 1.2f || Mathf.Abs(side) > .6f || Mathf.Abs(o.Local.y - pL.y) > .8f) continue;
                var ov = Flat(o.LocalVel);
                if (ov.magnitude < .5f || Vector3.Angle(ov, t) > 30f) continue;
                float s = Mathf.Abs(side) > .15f ? -Mathf.Sign(side) : (free.y >= free.x ? 1f : -1f);
                if ((s > 0f ? free.y - laneTarget : free.x + laneTarget) < .8f) s = -s;
                spaceSide = s;
                spaceUntil = T + 2.0 + 2.0 * mrng.NextDouble();
                LaneShifts++;
                return;
            }
        }

        // The fades: x clamp01((d_hold - 3) / 3) before a hold (a geyser on the offset's side that is up or comes up within
        // .8 s and whose line the laned walk crosses; the ramp's top before the drums' first spot; the exit line), and over
        // 2.5 m outside the tall bar's ring + 2 m (skeptic correction S5: no hard switch next to a rotating bar). A geyser on
        // the other side of the route does not fade it: the jets stand 1.5 m off the walk's middle, on alternate sides.
        float LaneFade(GardenStage stage, Vector3 goal, Vector3 here, Vector3 n)
        {
            float k = 1f;
            if (stage == GardenStage.Plaza)
                foreach (var bar in g.Bars)
                    if (bar.Tall) k *= Mathf.Clamp01((Flat(pL - bar.Pivot).magnitude - (bar.Reach + .9f + 2f)) / 2.5f);
            if (stage == GardenStage.Canal || stage == GardenStage.Ramp)
            {
                foreach (var gy in g.Geysers)
                {
                    float need = gy.Radius + .45f;
                    if (!gy.Up(T, .45f) && !gy.Up(T + .8, .45f)) continue;
                    if (Vector3.Dot(Flat(gy.Pos - here), n) * laneTarget <= 0f) continue;
                    if (SegmentDistance(Flat(pL), Flat(goal), Flat(gy.Pos)) >= need) continue;
                    float d = Flat(pL - gy.Pos).magnitude - need - .3f;
                    k = Mathf.Min(k, Mathf.Clamp01((d - 3f) / 3f));
                }
                if (stage == GardenStage.Ramp) k = Mathf.Min(k, Mathf.Clamp01((-1f - pL.z - 3f) / 3f));
            }
            if (stage == GardenStage.GateYard) k = Mathf.Min(k, Mathf.Clamp01((GardenModel.ExitZ - pL.z) / 3f));
            return k;
        }

        // The free half-widths at the route point (x left, y right): probes every .5 m out to 4.5 m, each needing floor
        // within .35 m of the route point's floor, inside a .4 m-high ray from the route point that hits no static collider
        // (rails, kerbs); the last good probe minus 1.0 m (Guard probes .5 m ahead). Moving things are left out (skeptic
        // correction S5), so the per-metre cache of the route holds for the whole match.
        Vector2 HalfFree(Vector3 here, Vector3 n, bool frame)
        {
            int key = frame && routeAlong >= 0f ? Mathf.RoundToInt(routeAlong) : int.MinValue;
            if (key != int.MinValue && freeCache.TryGetValue(key, out var hit)) return hit;
            var r = new Vector2(FreeSide(here, -n), FreeSide(here, n));
            if (key != int.MinValue) freeCache[key] = r;
            return r;
        }

        float FreeSide(Vector3 here, Vector3 side)
        {
            var w = g.W(here);
            if (!g.StaticFloor(w, 2f, 3f, out float y0)) return 0f;
            var ws = g.WDir(side);
            ws.y = 0f;
            if (ws.sqrMagnitude < 1e-6f) return 0f;
            ws.Normalize();
            var at = new Vector3(w.x, y0, w.z);
            float wall = g.StaticHit(at + Vector3.up * .4f, ws, 4.5f);
            float good = 0f;
            for (float s = .5f; s <= 4.51f; s += .5f)
            {
                if (s > wall) break;
                if (!g.StaticFloor(at + ws * s, .6f, 1.0f, out float y) || Mathf.Abs(y - y0) > .35f) break;
                good = s;
            }
            return Mathf.Max(0f, good - 1f);
        }

        // A buddy's speed cap and the lane's overlay label, when the stage kept the laned walk goal.
        void LaneSpeed(ref Cmd c)
        {
            if (!H.Lane || !laneUsed || c.Dir.sqrMagnitude > .001f || c.Jump || (c.Goal - laneGoal).sqrMagnitude > 1e-6f) return;
            if (laneIntent != null) c.Intent = laneIntent;
            if (laneCap < 0f || c.Speed <= laneCap) return;
            c.Speed = laneCap;
            if (laneCap < RunSpeed) c.Sprint = false;
        }

        // Every dive's line (skeptic correction M6): flag gang keeps teammates .9 m off it; flag lane (buddies walk inside a
        // slide's length) keeps every pawn but the target .7 m off it, with .6 s of their motion.
        bool DiveOk(Vector3 dir, SmartBot target) => (!H.Gang || LineClear(dir)) && (!H.Lane || DiveLaneClear(dir, 3.4f, target));

        // The plaza's way on (its north opening; Plaza's canal-entry point), the far goal the tall bar is rounded toward.
        static readonly Vector3 PlazaExit = new Vector3(-3.4f, 0f, -17.2f);

        // The tall bar's side (flag lane): the persona's RoundBias, unless that way round to the plaza's way on is over
        // 2.5 m longer than the other (then the shorter way, as today). Each way is two tangents and the arc between.
        int RoundPick(int shorter, Vector3 pivot, float keep)
        {
            if (!H.Lane || P.RoundBias == 0) return shorter;
            float a = RoundLen(P.RoundBias, pivot, keep), b = RoundLen(-P.RoundBias, pivot, keep);
            return a - b > 2.5f ? -P.RoundBias : P.RoundBias;
        }

        float RoundLen(int s, Vector3 pivot, float keep)
        {
            var c = Flat(pivot);
            var r1 = Flat(pL) - c;
            var r2 = Flat(PlazaExit) - c;
            float d1 = Mathf.Max(r1.magnitude, keep), d2 = Mathf.Max(r2.magnitude, keep);
            float th = Mathf.Repeat(s * Vector3.SignedAngle(r1, r2, Vector3.up), 360f) * Mathf.Deg2Rad;
            float a1 = Mathf.Acos(keep / d1), a2 = Mathf.Acos(keep / d2);
            return Mathf.Sqrt(d1 * d1 - keep * keep) + Mathf.Sqrt(d2 * d2 - keep * keep) + Mathf.Max(0f, th - a1 - a2) * keep;
        }

        // Flag lane, the tall bar: the bar stands between the bot and the plaza's way on (so a habit side is rounded even
        // where the route already passes it on the other side), and the bot's own clearance outside the ring (0-.7 m).
        bool RoundAhead(Vector3 pivot, float keep) =>
            H.Lane && P.RoundBias != 0 && SegmentDistance(Flat(pL), Flat(PlazaExit), Flat(pivot)) < keep;

        float RoundClear => H.Lane ? .8f * Mathf.Abs(laneHabit) : 0f;

        // ------------------------------------------------------------------ 2b-4: camera looks and taps (flag look)

        bool camSet;
        int tapPhase;                              // 0 none, 1 asked for, 2 out, 3 standing on the new spot, 4 back
        Vector3 tapDir, tapFrom, tapShift, faceTapDir;
        double tapEnd, tapBackAt, tapReadyAt, faceTapUntil = -1, faceTapReady;
        string tapKey;

        // The camera starts at the spawn facing (flag look: + N(0, 12) degrees).
        void CamInit()
        {
            if (camSet) return;
            camSet = true;
            var face = Flat(g.LDir(Pawn.Facing));
            float body = face.sqrMagnitude > 1e-6f ? Yaw(face) : 0f;
            camYaw = Mathf.Repeat(body + (H.Look ? BotPersona.Gauss(mrng, 12f) : 0f), 360f);
        }

        // A look began (Look, while waiting): logged, and past 60 degrees off the body it may ask for a tap.
        void LookStart(Vector3 face)
        {
            Looks++;
            float ang = Vector3.Angle(face, lookDir);
            string no = ang > 60f ? AskTap(Flat(lookDir).normalized) : "angle";
            world.Line("bot_look")?.S("bot", Name).S("at", waitKey).I("ang", Mathf.RoundToInt(ang)).B("tap", no == null)
                 .S("no", no).End();
        }

        // null when a tap was asked for, else why not (busy, cool, roll, or TapOk's reason)
        string AskTap(Vector3 dir)
        {
            if (tapPhase != 0) return "busy";
            if (T < tapReadyAt) return "cool";
            if (mrng.NextDouble() >= .35) return "roll";
            string why = TapNo(dir);
            if (why != null) return why;
            tapPhase = 1;
            tapDir = dir;
            tapKey = waitKey;
            return null;
        }

        // Where a tap may go (skeptic correction M5): never while Locked, on the boats, at a geyser, the drums, on stamina
        // or with a boat hop planned (those holds are the planners' exact spots); never toward the obstacle the bot waits
        // for (a gate's band, a robot's sweep); on the quay (no boat planned yet) not straight at the edge; the end and
        // .6 m round it on solid ground. Null when it may, else why not.
        string TapNo(Vector3 dir)
        {
            if (Locked() || hop != null || Stage == GardenStage.Boats) return "state";
            if (!TapWait(waitKey)) return "key";
            var fwd = Flat(g.L(RouteTarget) - pL);
            if (fwd.sqrMagnitude > .01f && Vector3.Dot(dir, fwd.normalized) > (waitKey == "boat:quay" ? .7f : 0f)) return "ahead";
            var end = pL + dir * .35f;
            if (!Solid(end, feetY) || !Solid(end + dir * .6f, feetY)) return "edge";
            for (int k = 0; k < 4; k++)
                if (!Solid(end + Quaternion.AngleAxis(k * 90f, Vector3.up) * Vector3.forward * .6f, feetY)) return "edge";
            return null;
        }

        bool TapOk(Vector3 dir) => TapNo(dir) == null;

        static bool TapWait(string k) =>
            k != null && (k == "boat:quay" || k.StartsWith("gate") || k.StartsWith("robot") || k == "drums_first");

        // A tap is a Cmd made before Hands, so Guard and the Cmd's Feed apply (M5): a full move toward the camera for
        // U(.08, .15) s; the hold spot moves with it; U(.5, 2) s later a tap back. Anything else the planner wants (a go,
        // another wait, a hop plan) ends it.
        Cmd Tapped(Cmd c)
        {
            if (tapPhase == 0) return c;
            bool hold = c.Dir.sqrMagnitude < .001f && !c.Jump && !c.NoGuard && waitKey != null && waitKey == tapKey;
            if (!H.Look || !hold || Locked() || hop != null || Stage == GardenStage.Boats) { tapPhase = 0; return c; }
            if (tapPhase == 1)
            {
                if (!TapOk(tapDir)) { tapPhase = 0; return c; }
                tapPhase = 2;
                tapFrom = pL;
                tapShift = Vector3.zero;
                tapEnd = T + .08 + .07 * mrng.NextDouble();
                tapReadyAt = T + P.TapCool / (.5f + P.Play);
                Taps++;
            }
            if (tapPhase == 2)
            {
                if (T < tapEnd) return TapCmd(tapDir, c, "고개 돌리며 한 발 딛기");
                tapPhase = 3;
                tapBackAt = T + .5 + 1.5 * mrng.NextDouble();
            }
            if (tapPhase == 3)
            {
                // (the spot is where the step settles, in its first .4 s)
                if (T < tapEnd + .4) tapShift = Vector3.ClampMagnitude(Flat(pL - tapFrom), .6f);
                if (T < tapBackAt)
                {
                    c.Goal += tapShift;
                    return c;
                }
                tapPhase = 4;
                tapEnd = T + .08 + .07 * mrng.NextDouble();
            }
            var back = Flat(c.Goal - pL);
            if (T < tapEnd && back.sqrMagnitude > .0025f) return TapCmd(back.normalized, c, "제자리로 한 발 돌아가기");
            tapPhase = 0;
            return c;
        }

        Cmd TapCmd(Vector3 dir, Cmd from, string intent) =>
            new Cmd { Dir = dir, Speed = RunSpeed, Feed = from.Feed, Precise = true, Motor = from.Motor, Intent = intent };

        // Toy, Camp and the close Hunt: a standing bot no longer swivels to face its target; past 50 degrees off it, it
        // taps toward it for U(.08, .12) s (Guard still last). Moving, it turns as before. Flag off: Hands, then FaceTo.
        PawnInput HandsFacing(Cmd c, Vector3 dir, float rate)
        {
            if (!H.Look)
            {
                var i0 = Hands(c);
                FaceTo(dir, rate);
                return i0;
            }
            if (T < faceTapUntil) return Hands(TapCmd(faceTapDir, c, c.Intent));
            if (Flat(vL).magnitude >= .3f)
            {
                var i1 = Hands(c);
                FaceTo(dir, rate);
                return i1;
            }
            var face = Flat(g.LDir(Pawn.Facing));
            var to = Flat(dir);
            if (face.sqrMagnitude > 1e-6f && to.sqrMagnitude > 1e-4f && Vector3.Angle(face, to) > 50f && T >= faceTapReady && !Locked()
                && Stage != GardenStage.Boats && Solid(pL + to.normalized * .6f, feetY))
            {
                faceTapDir = to.normalized;
                faceTapUntil = T + .08 + .04 * mrng.NextDouble();
                faceTapReady = faceTapUntil + .8;
                world.Line("bot_facetap")?.S("bot", Name).S("act", act.ToString()).I("ang", Mathf.RoundToInt(Vector3.Angle(face, to))).End();
                return Hands(TapCmd(faceTapDir, c, c.Intent));
            }
            return Hands(c);
        }

        // A standing bot keeps its body still through the small corrections of a hold: the pawn would turn to every
        // few-centimetre move, a swivel no person makes. A real start (over half the stick), a jump, a dive, a grab, an
        // act that sets its own facing, or a Locked state turn as before.
        void BodyHold(PawnInput input)
        {
            if (!H.Look || Pawn.FaceHoldRate > 0f || tapPhase == 2 || tapPhase == 4 || T < faceTapUntil) return;
            if (input.jump || input.shove || input.grab || input.move.sqrMagnitude > .25f || Flat(vL).magnitude >= .3f) return;
            if (Pawn.State != PawnState.Active || act == Act.Drag || act == Act.Emote || Locked()) return;
            var f = Pawn.Facing;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) return;
            Pawn.FaceHold = f.normalized;
            Pawn.FaceHoldRate = 1f;
        }

        // ------------------------------------------------------------------ measuring (every frame; changes nothing)

        void MotorWatch(GardenStage stage)
        {
            float dt = stepDt > 0f && stepDt <= .5f ? stepDt : .02f;
            var face = Flat(g.LDir(Pawn.Facing));
            float body = face.sqrMagnitude > 1e-6f ? Yaw(face) : camYaw;
            var mv = Flat(LastMove);
            float follow = mv.sqrMagnitude > .0025f ? Yaw(mv) : body;
            if (H.Keys) CamKeys(dt, follow);            // (flag keys: the mouse - SmartBot.Keys.cs)
            else if (!H.Look) camYaw = follow;
            else if (T < lookUntil && lookDir.sqrMagnitude > .01f)
            {
                // a look (2b-4): toward lookDir at the bot's CamRate, easing out over the last few degrees
                float err = Mathf.DeltaAngle(camYaw, Yaw(lookDir));
                float turn = Mathf.Min(P.CamRate * dt, Mathf.Abs(err) * (1f - Mathf.Exp(-dt / .07f)));
                camYaw = Mathf.Repeat(camYaw + Mathf.Sign(err) * turn, 360f);
            }
            else camYaw = Mathf.Repeat(camYaw + Mathf.DeltaAngle(camYaw, follow) * (1f - Mathf.Exp(-dt / Mathf.Max(.05f, P.PursuitTau))), 360f);
            float speed = Flat(vL).magnitude;
            bool up = Pawn.State == PawnState.Active && Pawn.Grounded;
            // sprint share on open ground (T14)
            if (up && speed > 1f && (stage == GardenStage.Plaza || stage == GardenStage.Canal || stage == GardenStage.Ramp
                || stage == GardenStage.GateYard))
            {
                openMoving += dt;
                if (speed > 3f) openSprint += dt;
            }
            // standing swivels (T9): more than 45 degrees of body turn in half a second below .3 m/s, outside an emote,
            // a drag, a throw and the headbutt's setup
            bool excused = act == Act.Drag || act == Act.Emote || T < throwUntil + .3 || T - buttPressAt < 1.0 || Intent == "스킬: 박치기";
            if (!up || speed >= .3f || excused) { swivelFrom = -1; return; }
            if (swivelFrom < 0) { swivelFrom = T; swivelYaw = body; return; }
            if (T - swivelFrom < .5) return;
            if (Mathf.Abs(Mathf.DeltaAngle(swivelYaw, body)) > 45f) SwivelSeconds += (float)(T - swivelFrom);
            swivelFrom = T;
            swivelYaw = body;
        }

        static float Yaw(Vector3 v)
        {
            float a = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            return a < 0f ? a + 360f : a;
        }

        // One bot's entry of the mv line: [x, z, bodyYaw, moveYaw or -1, camYaw, speed, motor, grounded, act].
        public void MoveRow(StringBuilder sb)
        {
            float body = -1f, speed = 0f;
            bool grounded = false;
            if (Pawn != null && g != null)
            {
                var face = Flat(g.LDir(Pawn.Facing));
                body = face.sqrMagnitude > 1e-6f ? Yaw(face) : -1f;
                speed = Flat(vL).magnitude;
                grounded = Pawn.Grounded;
            }
            var mv = Flat(LastMove);
            sb.Append('[').Append(BotPlayLog.Num(pL.x)).Append(',').Append(BotPlayLog.Num(pL.z)).Append(',')
              .Append(Mathf.RoundToInt(body)).Append(',').Append(mv.sqrMagnitude > .0025f ? Mathf.RoundToInt(Yaw(mv)) : -1).Append(',')
              .Append(Mathf.RoundToInt(camYaw)).Append(',').Append(BotPlayLog.Num(speed)).Append(',').Append((int)lastMotor).Append(',')
              .Append(grounded ? 1 : 0).Append(',').Append((int)act).Append(']');
        }

        public BotPlayLog MotorSummary(BotPlayLog l)
        {
            l = MotorFields(l);
            if (H.Hops) l = HopsSummary(l);
            return H.Keys ? KeysSummary(l) : l;
        }

        BotPlayLog MotorFields(BotPlayLog l) =>
            l?.I("looks", Looks).I("taps", Taps).F("swivel_s", SwivelSeconds, "0.#").I("stutters", Stutters)
             .F("late_s", LateSeconds, "0.##").I("follows", Follows).F("sprint_share", SprintShare, "0.###")
             .I("hop_chains", HopChains).I("gang_calls", GangCalls).I("gang_joins", GangJoins).I("runs", Runs)
             .I("lane_shifts", LaneShifts).I("buddies", Buddies).I("paces", Paces).I("spaced", Spaced).I("shifts", Shifts);
    }
}
