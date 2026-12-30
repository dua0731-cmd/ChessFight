using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;
using Act = ChessFight.BotPlay.RouteBook.Act;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using Do = ChessFight.BotPlay.RouteBook.Do;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // One bot on a course's prepared ways (R1152): it goes along a short piece of how a person went - the same line, jumps and
    // dives, each when it is at that place itself - and picks the next one meanwhile: of the pieces that go on from there the
    // one that gets it to the end soonest, its own liking added, started when the moving parts let it through (RouteCourse.
    // Open), waiting where one can stand till then. Pushed off its line or back from a fall it goes to the nearest piece it
    // can walk to. Nothing is worked out about the course itself: what costs a host its frames was that.
    public sealed partial class RoutePilot
    {
        const float Step = RouteBook.Step;
        const int Own = 260;                          // looks a bot may have asked in a sixtieth of a second (RouteCourse.FrameShare)
        const float WaitStill = 14f, WaitMoving = 6f; // s it will wait for a start: on still floor, on a moving part
        const float LongStill = 36f, LongMoving = 34f;   // and when nothing goes on sooner (the rampart's siege towers come every 32 s)
        bool patient;                                 // (it looks that far now)

        readonly BotWorld world;
        readonly string name, skill;
        readonly System.Random rng;
        readonly int seed;
        readonly float mean;                          // 0..1: how much it likes to knock others about
        readonly float liking;                        // s a piece may seem longer or shorter to it than it is

        RouteCourse course;
        Clip clip;                                    // the piece it is on (null: none)
        double t0;                                    // when the piece's first look is, on the obstacles' clock
        int row, act;                                 // the look it is at, the next thing the body does
        bool going;                                   // (false: still on its way to the piece's first place, or waiting there)
        bool leaping, dove;
        int leapAct;
        double leapAt, plannedT0;                     // (plannedT0: t0 as it was before the leap set it by its own moment)
        float leapRow;                                // the look the piece was at then
        RouteCourse.Ride ride;                        // the rope it is about to take or hangs on
        bool hanging;
        double offAt;
        float leapSpeed;                              // (for the log)
        Vector3 carry;
        double slipped;
        Clip stood;                                   // the piece whose end it stands at
        Vector3 startFrom;                            // where it waits for a piece it needs a run-up for
        float startRun;                               // s of that run (0: none, it waits at the first place itself)
        float startBack;                              // on a part that moves: m behind that place, which goes with it
        bool wound;                                   // it has put this start off once to get its run
        double diveAt = -1, lastDrive = -1, asideSince = -1, rowSince;
        int rowWas = -1, cameFrom = -1, wentRow;
        double tookAt, wentAt;                        // (for the log: when it had the piece, when it set off along it)
        bool hopped;
        readonly Dictionary<int, float> bad = new Dictionary<int, float>();   // s a piece costs it more: it went wrong there
        const double NothingIn = 25.0;                // s
        readonly Dictionary<int, (int N, double At)> nothing = new Dictionary<int, (int, double)>();   // how often it was let go of before it began, and when last
        int stroll = -1;                              // the look it runs straight to (a dive it leaves out, or came down short of)
        float strollLeft;
        double strollAt;
        Clip berthOf;                                 // whose end the place it waits at belongs to
        Vector3 berth;                                // (on a part that moves: from the end's own place, in the part's directions)
        double berthClear, berthLook;                 // till when nothing comes over it; when it is looked at again
        bool Berthed => berthOf != null && berthOf == stood;
        double heldFrom = -1, tiredFrom = -1;         // since when it lets somebody out of the way of a dive first, gets its breath back
        double lateFrom = -1;                         // since when it has been late at the piece's first place
        float nearest, balked;                        // m, the nearest it has been to the first place of this piece; s on its way there since then
        double balkLook, stepAt;
        bool headed;                                  // it is on its way there, and no longer by the end of the piece before

        struct Leg { public Clip C; public int From; public double T0, After; }   // (After: when the one before it was to end)
        readonly List<Leg> legs = new List<Leg>();

        Vector3 hips, vel;
        bool ground, exhausted;
        float breath;                                 // part of a full one
        double now, lastGround = -1, nextLine, idleSince = -1;

        public bool Lost { get => lost && !leaning; private set => lost = value; }
        bool lost;
        bool leaning;                                 // lost, but it works itself free this step: nobody else steers
        public string LostWhy = "", Intent = "다음 구간으로";
        public bool Waiting { get; private set; }
        public bool Busy => clip != null && (going || leaping);
        // Not the time for a skill: in the air or about to leave the floor, on something that moves, waiting for its moment.
        public bool Careful
        {
            get
            {
                if (Engaged) return !loose;
                if (clip == null) return stood != null || gate != null || (Homing ? HomeBusy : !Lost);
                if (!going || leaping || bounding || clip.R[row].Kind != On.Ground) return true;
                return act < clip.Acts.Length && clip.Acts[act].Row - row < 32 || clip.R.Length - 1 - row < 12;
            }
        }
        public int Pieces, Leaps, Dives, Misses, Drops, Joins, Slips, Closed, Plans, Fails;
        public float WaitSeconds, LostSeconds, Settled;   // (Settled: s of waiting on moving parts put off to the floor before)

        public RoutePilot(BotWorld world, string name, BotPersona p, int seed)
        {
            this.world = world;
            this.name = name;
            this.seed = seed;
            skill = p.Skill;
            mean = p.Aggression;
            rng = new System.Random(unchecked(seed * 5479 + 31));
            liking = .5f + .8f * (float)rng.NextDouble();
            HopsOf(p);
            LevelOf(p);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public void Reset(string why)
        {
            if (why == "down" && RouteCourse.Explain && course != null && me != null && me.Hips != null)
                world.Line("route_struck")?.S("bot", name).S("by", course.Striker(me.Hips.position, now)).S("doing", bounding ? "hop" : Intent).S("plan", clip != null ? course.Planned(clip, row, t0) : "").I("piece", clip != null ? clip.Index : -1).I("row", row).I("of", clip != null ? clip.R.Length : 0)
                     .B("going", going).F("late", clip != null ? (float)(now - t0 - row * Step) : 0f, "0.##").V("pos", me.Hips.position - course.Origin).End();
            if (why == "fall") TellFell();
            if (why == "down") struckAt = now;
            if (clip != null) Drop(why);
            stood = null;
            gate = null;
            Disengage();
            legs.Clear();
            searching = false;
            nextThink = 0;
            if (why != "down") HomeReset();
            if (why == "respawn" || why == "fall" || why == "section") nowaySince = -1;   // (elsewhere now; whatever else it was, it is still there)
        }

        // Another course: its pieces have numbers of their own, so nothing kept by the last one's goes along (12-24: a bot
        // stepping aside in the observatory by a piece of the stair hall it had come from asked past the end of the list).
        void NewCourse(RouteCourse c)
        {
            Disengage();
            course = c;
            clip = about = berthOf = null;
            ride = null;
            going = leaping = dove = hanging = scaling = false;
            HopReset();
            OwnReset();
            TurnReset();
            bad.Clear();
            nothing.Clear();
            spots.Clear();
            dodgeTill = -1;
            cameFrom = -1;
            Reset("section");
        }

        void Drop(string why)
        {
            Drops++;
            if (clip != null && course != null)
            {
                // (fallen on the way to its start or waiting for it: that is what the piece costs from here, too)
                float cost = going || leaping || why == "fall" || why == "respawn" || why == "no_start" ? Cost(why) : 0f, most = 8f;
                // (come to nothing before it had begun, and again, and again: what is free once is no way on the third time. One went
                // round between three pieces before the kitchen's boards for as long as the match lasted, 12-25)
                // (what a device takes it from on the way is no fault of the piece - but a fifth time over it is a round as well)
                if (cost <= 0f && !going && why != "social" && why != "section" && why != "open")
                {
                    int n = nothing.TryGetValue(clip.Index, out var was) && now - was.At < NothingIn ? was.N + 1 : 1, free = why == "device" ? 4 : 2;
                    nothing[clip.Index] = (n, now);
                    if (n > free) { cost = 3f * (n - free); most = 24f; }
                }
                // (it says it goes on from a thing that moves, and here it stands on the floor beside it: the piece before did not
                // bring it on to it)
                if (why == "ashore" && cameFrom >= 0 && cameFrom != clip.Index)
                {
                    bad.TryGetValue(cameFrom, out float a);
                    bad[cameFrom] = Mathf.Min(24f, a + 4f);
                }
                if (cost > 0f)
                {
                    bad.TryGetValue(clip.Index, out float b);
                    bad[clip.Index] = Mathf.Max(b, Mathf.Min(most, b + cost));
                    course.Went(clip, cost);
                    if (!going && !leaping && stood != null) course.Went(stood, cost * .5f);
                }
            }
            else if (stood != null && course != null && (why == "fall" || why == "respawn")) course.Went(stood, Cost(why));
            world.Line("route_drop")?.S("bot", name).S("why", why).I("piece", clip != null ? clip.Index : -1).I("from", cameFrom).I("row", row).I("of", clip != null ? clip.R.Length : 0)
                 .B("going", going).B("leaping", leaping).F("late", clip != null ? (float)(now - t0) - row * Step : 0f, "0.##").S("because", RouteCourse.Explain && (why == "late_start" || why == "closed") ? course.Why + (why == "late_start" ? "; own " + ownNo : "") : "").V("pos", hips - course.Origin).End();
            cameFrom = -1;
            droppedAt = now;
            droppedFor = why;
            if (clip != null && !going && course != null) course.Stays(this);
            clip = null;
            stood = null;
            leaping = dove = going = false;
            HopReset();
            OwnReset();
            stroll = -1;
            heldFrom = -1;
            ride = null;
            hanging = false;
            TurnReset();
            scaling = false;
            restSince = -1;
            legs.Clear();
            searching = patient = false;
            looksRound = 0;
            deadEnd = false;
            nextThink = now + .05 + .1 * rng.NextDouble();
        }

        // What a piece let go of is worth, s: a fall costs a run back, a shove is hardly the piece's fault.
        static float Cost(string why)
        {
            switch (why)
            {
                case "fall": case "respawn": case "fell": case "missed": case "long_fall": return 2.5f;
                case "off_line": case "slow": case "no_rope": return 1.5f;
                case "blocked": case "no_start": return 1f;
                case "aside": case "down": return .3f;
                case "closed": return .2f;
                default: return 0f;
            }
        }

        // ------------------------------------------------------------------ every step

        public PawnInput Drive(RagdollPawn pawn, RouteCourse c, double T, float dt, out bool dived, out bool jumped)
        {
            dived = jumped = leaning = flung = Flees = false;
            var input = new PawnInput();
            Waiting = biding = loose = false;
            now = T;
            me = pawn;
            if (c != course) { NewCourse(c); leastLeft = float.MaxValue; leastAt = T; leastDrops = Drops; back = false; if (RouteCourse.Wide && name == "W1") c.AllFaces(T); }
            hips = pawn.Hips.position;
            vel = pawn.Hips.linearVelocity;
            ground = pawn.Grounded;
            SeeCarry(pawn);
            exhausted = pawn.Exhausted;
            breath = pawn.Stamina;
            double gap = lastDrive < 0 ? 0 : T - lastDrive;
            lastDrive = T;
            // (after a dive or a knock nobody asked here for a while: it is only just up, not in the air since then)
            if (ground || gap > .12) { lastGround = T; Foot(); }
            if (gap > .3) { asideSince = -1; rowSince = T; idleSince = -1; stoodAt = T; }
            if (gap > 3.0) nowaySince = -1;
            if (gap > 5.0) leastAt = System.Math.Min(T, leastAt + gap);   // (the typewriter or the chess board had it: not stuck here)
            idly = false;
            if (Out(ref input, T)) return input;
            if (sprintUse < 1f) Spell(T);
            if (gap > .3 && clip != null && going && !leaping && !bounding && !Engaged && !hanging && !turning) rejoin = true;
            if (ledAt >= 0 && T - ledAt > .05) { ledAt = -1; rejoin = true; }
            if (rejoin && ground) Rejoined(T);
            // (what it was going to tread on or go through has given way since, under it or under another: not into that. One of the
            // gallery's bots went through the same torn canvas 22 times, 12-25)
            if (clip != null && ground && !leaping && !bounding && !hanging && !Engaged && course.GivesWay(clip, going ? row : 0)) { Closed++; Drop("gives"); }
            if (clip != null || stood != null) riding = false;
            if (clip != null || stood != null) { if (home != null) HomeOver(T); nowaySince = -1; }
            if (beyond >= 0f && (clip != null || !Homing && (hips - brinkAt).sqrMagnitude > BrinkOff * BrinkOff)) beyond = -1f;
            if (Swept(ref input, pawn, T, ref dived, ref jumped)) return input;
            if (gate == null && !Engaged)
            {
                long t0 = HostBotCost.Now;
                Think(T);
                HostBotCost.Inside("route_think", t0);
                Mark(T);
            }
            if (Door(ref input, pawn, T)) return input;
            if (Abacus(ref input, T, ref jumped) || Flaps(ref input, pawn, T, ref jumped) || Ladders(ref input, pawn, T, ref jumped) || Carriers(ref input, pawn, T, ref jumped) || Cabins(ref input, T)
                || Mounts(ref input, pawn, T, ref jumped) || Ridge(ref input, pawn, T) || Straps(ref input, pawn, T) || Arches(ref input, T) || Towers(ref input, pawn, T) || Stalls(ref input, pawn, T, ref jumped) || Robes(ref input, pawn, T)
                || OnTrays(ref input, pawn, T, ref dived, ref jumped) || OnWaltz(ref input, T, ref dived, ref jumped)
                || OnRows(ref input, T, gap, ref dived, ref jumped) || OnBoats(ref input, T, ref jumped) || OnLocks(ref input, T, gap, ref dived, ref jumped)
                || OnShelves(ref input, T, gap, ref dived, ref jumped) || OnFloor(ref input, pawn, T, gap, ref dived, ref jumped) || OnGlobe(ref input, T, gap, ref dived, ref jumped) || OnGears(ref input, T) || OnCover(ref input, T)
                || OnSiege(ref input, pawn, T, ref jumped) || OnFace(ref input, pawn, T, ref jumped) || OnCrowns(ref input, pawn, T, ref jumped)
                || OnBales(ref input, pawn, T, ref jumped) || OnDishes(ref input, T, ref dived, ref jumped) || OnCarousel(ref input, pawn, T, ref jumped) || OnFloes(ref input, pawn, T, ref jumped)
                || OnPouches(ref input, pawn, T, ref jumped) || OnPalms(ref input, pawn, T) || OnLights(ref input, pawn, T)
                || OnSteam(ref input, pawn, T, ref dived, ref jumped) || OnStones(ref input, T, dt, ref jumped) || OnKeys(ref input, T, ref jumped) || OnWaves(ref input, T)
                || OnDoors(ref input, T) || OnVotives(ref input, T) || OnTiers(ref input, pawn, T, ref jumped)
                || OnDrums(ref input, pawn, T, ref jumped) || OnTurnstile(ref input, pawn, T) || OnFrames(ref input, pawn, T, ref dived, ref jumped)
                || OnKeepers(ref input, pawn, T, ref jumped) || OnStore(ref input, pawn, T, ref jumped)
                || OnHandle(ref input, T, gap, ref dived, ref jumped) || OnPlanets(ref input, T, ref jumped)) return input;
            if (bounding && clip == null && !Homing && !hopOpen) HopReset();
            if (bounding && Hopping(ref input, T, gap, ref dived, ref jumped)) return input;
            if (owning && OwnGo(ref input, T, ref dived, ref jumped)) return input;
            if (clip == null)
            {
                long t0 = HostBotCost.Now;
                Stand(ref input, T, dt, ref dived, ref jumped);
                HostBotCost.Inside("route_stand", t0);
                return input;
            }
            idleSince = -1;
            Lost = false;
            if (!going) Approach(ref input, T, dt, ref dived, ref jumped);
            if (clip != null && going) Follow(ref input, pawn, T, gap, ref dived, ref jumped);
            return input;
        }

        // At the exit, or its last piece done: on over it, where the people went who came this way. (Steered from there by the eyes
        // one turned round and round on the vault's last step for 160 s, and three others for 14 to 21 s, 12-24.)
        const double OutFor = 6.0;
        double outFrom = -1, outSeen;

        bool Out(ref PawnInput input, double T)
        {
            bool on = outFrom >= 0 && T - outSeen < .5;
            if (leaping || !on && !ground || !course.AtGoal(hips, on ? 4f : 1f)) { outFrom = -1; return false; }
            if (!on) outFrom = T;
            outSeen = T;
            clip = null;
            stood = null;
            gate = null;
            legs.Clear();
            searching = false;
            LostWhy = "goal";
            Lost = T - outFrom > OutFor;               // (no further that way: somebody else has it)
            if (Lost) return true;
            Intent = "출구로 나가기";
            var to = Flat(new Vector3(course.OutAt(hips) - hips.x, 0f, 3f));
            Move(ref input, to.normalized * 3.6f, true);
            return true;
        }

        // ------------------------------------------------------------------ does it get on?

        const double StuckFor = 25.0, StuckLong = 70.0;   // s without getting further: with some tries gone wrong, without any
        const double StuckCarried = 110.0;            // and on a part that moves
        const double StuckLate = 100.0, LostLate = 20.0;  // the same where the help is the last resort; with no piece near
        const int StuckDrops = 3;
        float leastLeft = float.MaxValue;             // the least it had left to the end so far, by the book's own seconds
        double leastAt;
        int leastDrops;
        bool back;                                    // helped, and on its way along no piece since

        // Seconds it has left to the end by the book, from where it is on a piece now (-1: on none).
        public float Left => clip != null ? going ? clip.ToGo + (clip.R.Length - 1 - row) * Step : -1f : stood != null ? stood.ToGo : -1f;

        void Mark(double T)
        {
            float left = Left;
            if (left < 0f || left > leastLeft - 1f) return;
            leastLeft = left;
            leastAt = T;
            leastDrops = Drops;
            back = false;
        }

        // Somebody else should have it a while: no piece near, or one place too many times (`under`: the seconds it should
        // have left when it takes to the pieces again). `late`: only one that has got nowhere for a very long while.
        public bool Stuck(double T, bool late, out string why, out float under)
        {
            why = null;
            under = float.MaxValue;
            if (clip != null && (leaping || bounding || hanging || turning) || gate != null || Engaged || Lost && LostWhy == "goal") return false;
            if (clip == null && Lost && LostWhy == "hole") { why = "hole"; under = beyond; return true; }
            if (clip == null && Lost && LostWhy == "no_piece" && idleSince >= 0 && T - idleSince > (late ? LostLate : 1.7)) { why = "no_piece"; return true; }
            // (one that got going nowhere since it was helped has no least to be measured by: it was never helped again, 12-24.
            // On a part that moves nobody's map leads anywhere: a good while longer there)
            bool carried = clip == null && (stood != null ? stood.R[stood.R.Length - 1].Kind == On.Mover : riding);
            double since = T - leastAt - (late ? StuckLate - StuckFor : 0.0);
            if ((leastLeft < 9000f || back) && (!carried && since > StuckFor && Drops - leastDrops >= StuckDrops || since > (carried ? StuckCarried : StuckLong)))
            {
                why = "stuck";
                if (leastLeft < 9000f) under = leastLeft - 3f;
            }
            return why != null;
        }

        // Back from being helped: from here on it has its tries again.
        public void Helped(double T)
        {
            Reset("helped");
            leastLeft = float.MaxValue;
            leastAt = T;
            leastDrops = Drops;
            back = true;
            Lost = false;                             // (found again, or lost again and said so)
        }

        // Nobody has moved it for a while and it waits for nothing (wedged between things, or on a place no piece and no map
        // knows): a step and a hop to one side after another, as anyone would try.
        const double HeldFor = 10.0, HeldTurn = 1.5;
        Vector3 heldAt;
        double heldSince = -1;
        bool biding;                                  // it waits by the end of the piece before for its next one's time
        public int Wriggles;

        // Caught between things with nothing underfoot (a hatch's edge in a siege tower, two of the kitchen's roasts: 155 and 91 s
        // of a match, 12-24): no step and no hop does anything there, and on a part that moves it is even carried about. Leaning
        // to one side after another, and a dive every other time.
        const double HungFor = 1.5, HungTurn = 1.1;
        double hungSince = -1;
        public int Hungs;

        bool Hung(ref PawnInput input, double T, ref bool dived)
        {
            if (ground || T - lastGround < .6 || Mathf.Abs(vel.y) > 1.5f || leaping && going && T - (t0 + row * Step) < 1.0 || bounding || hanging || turning || scaling || gate != null || Engaged) { hungSince = -1; return false; }
            if (hungSince < 0) hungSince = T;
            double over = T - hungSince - HungFor;
            if (over < 0.0) return false;
            int k = (int)(over / HungTurn);
            bool first = over - k * HungTurn < .1;
            if (k == 0 && first && now > nextLine)
            {
                Hungs++;
                nextLine = T + 4.0;
                world.Line("route_hung")?.S("bot", name).S("intent", Intent).I("piece", clip != null ? clip.Index : -1).V("pos", hips - course.Origin).End();
            }
            float turn = (seed % 360 + k * 137.5f) * Mathf.Deg2Rad;
            Intent = "빠져나오기";
            leaning = true;
            input = new PawnInput { move = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) };
            input.aim = input.move;
            if (first && k % 2 == 1) { input.shove = true; dived = true; }
            return true;
        }

        // -botRouteWhy: what one is at that gets no further for a while, or stays in one place.
        double toldAt, staysSince;
        Vector3 staysAt;

        public void Tell(double T, in PawnInput input)
        {
            if (!RouteCourse.Explain) return;
            Spend(T);
            if ((hips - staysAt).sqrMagnitude > 1f) { staysAt = hips; staysSince = T; }
            if ((Engaged || T - leastAt < 6.0) && T - staysSince < 4.0 || T < toldAt) return;
            toldAt = T + 2.0;
            world.Line("route_idle")?.S("bot", name).S("intent", Intent).I("piece", clip != null ? clip.Index : -1).I("row", row).B("going", going).I("stood", stood != null ? stood.Index : -1)
                 .I("legs", legs.Count).B("goal", clip != null && clip.Goal).B("lost", Lost).S("why", LostWhy).F("due", clip != null ? (float)(t0 + row * Step - T) : 0f, "0.##").F("since", (float)(T - leastAt), "0.#").F("stays", (float)(T - staysSince), "0.#").F("sta", breath, "0.##")
                 .V("pos", hips - course.Origin).V("move", input.move).End();
        }

        public void Wriggle(ref PawnInput input, double T, ref bool dived, ref bool jumped)
        {
            if (Hung(ref input, T, ref dived)) return;
            if (heldSince < 0 || Waiting || biding || leaping || bounding || hanging || turning || scaling || gate != null || Engaged && Waiting || Lost && LostWhy == "goal" || (hips - heldAt).sqrMagnitude > .5f)
            {
                heldAt = hips;
                heldSince = T;
                return;
            }
            double over = T - heldSince - HeldFor;
            if (over < 0.0) return;
            int k = (int)(over / HeldTurn);
            bool first = over - k * HeldTurn < .1;
            if (k == 0 && first && now > nextLine)
            {
                Wriggles++;
                nextLine = T + 4.0;
                world.Line("route_held")?.S("bot", name).S("intent", Intent).B("ground", ground).B("lost", Lost).I("piece", clip != null ? clip.Index : -1).B("going", going)
                     .I("near", spots.Count).V("pos", hips - course.Origin).End();
            }
            float turn = (seed % 360 + k * 137.5f) * Mathf.Deg2Rad;
            Intent = "빠져나오기";
            leaning = true;
            input = new PawnInput { move = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) };
            input.aim = input.move;
            if (first && ground) { input.jump = true; jumped = true; }
        }

        // Nothing to go along yet: still, or back on the place it means to go on from.
        void Stand(ref PawnInput input, double T, float dt, ref bool dived, ref bool jumped)
        {
            if (idleSince < 0) idleSince = T;
            Intent = "길 고르기";
            if (stood != null && course.HoleAfter(stood)) AtBrink(stood, T);
            else if (stood == null && beyond < 0f && course.Holed && ground && !searching && T >= brinkLook)
            {
                brinkLook = T + .3;
                var bank = course.BankAt(hips, T);
                if (bank != null) AtBrink(bank, T);
            }
            if (stood == null && HopReady(T, out float v) && HopOpen(ref input, v, T, ref dived, ref jumped)) return;
            if (stood != null)
            {
                Waiting = true;
                Lost = false;
                WaitSeconds += dt;
                if ((!Berthed || Overcast(T)) && T - idleSince > .4) FindBerth(T, 6f);
                if (Dodge(ref input, stood, T, Bide(T), 9f)) { dived |= flung; return; }
                WaitBy(ref input, Bide(T), T, 3f);
                // (nothing goes on from here at any time: whatever is near instead)
                if (deadEnd || T - idleSince > (patient ? 12.0 : 7.0))
                {
                    course.Went(stood, deadEnd ? 6f : 2f);
                    stood = null;
                    searching = patient = false;
                    if (deadEnd) looksRound = 1;
                    deadEnd = false;
                    nextThink = 0;
                }
                return;
            }
            if (Dodge(ref input, about, T)) { dived |= flung; return; }
            // (on a part that moves: what goes on from it opens in its time)
            if (riding && ground && T - idleSince < RideFor) { Waiting = true; WaitSeconds += dt; Lost = false; Intent = "때 기다리기"; return; }
            if (Homing && Homeward(ref input, T, ref dived, ref jumped)) { Lost = false; return; }
            // (no piece near that it can get to: round to where there is one; and if there is no way, somebody else steers - the eyes
            // along the route - till there is one)
            if (T - idleSince < .7 || searching)
            {
                if (ground && world.Walls.Near(hips, this, T, out _, out _)) GoTo(ref input, StandBack(hips, T), 2.5f);
                return;
            }
            // (at a quay: what it goes on by comes back in its time, and the eyes know no better than to jump where it will be)
            if (ground && T - idleSince < QuayFor && Quay()) { Waiting = true; WaitSeconds += dt; Lost = false; Intent = "때 기다리기"; return; }
            if (Homeward(ref input, T, ref dived, ref jumped)) { Lost = false; return; }
            if (!Lost) world.Line("route_lost")?.S("bot", name).V("pos", hips - course.Origin).I("near", spots.Count).End();
            Lost = true;
            LostWhy = beyond >= 0f ? "hole" : "no_piece";
            LostSeconds += dt;
        }

        const double QuayFor = 20.0;                  // s it waits where a part that moves is boarded though no way is found

        // Is one of the pieces near it one that gets on to a part that moves?
        bool Quay()
        {
            foreach (var s in spots.Values)
            {
                var c = course.Book.Clips[s.Clip];
                if (c.R[0].Kind == On.Ground && c.R[c.R.Length - 1].Kind == On.Mover && Mathf.Abs(course.Place(c, 0, now).y - hips.y) < .6f && course.ToGo(c) < 9000f) return true;
            }
            return false;
        }

        // Where it stands by after a piece: a place of its own near the piece's end, else that end.
        Vector3 WaitAt(double T) => !Berthed || stood.R[stood.R.Length - 1].Kind == On.Mover ? course.Place(stood, stood.R.Length - 1, T, Berthed ? berth : Vector3.zero) : berth;

        Vector3 Bide(double T) => stood.R[stood.R.Length - 1].Kind == On.Mover ? WaitAt(T) : Spaced(WaitAt(T));

        void FindBerth(double T, float secs)
        {
            berthOf = stood;
            berthLook = T + 1.0;
            if (stood.R[stood.R.Length - 1].Kind == On.Mover) { berth = course.BerthOn(stood, T, seed, Me, hips); return; }
            course.Berth(stood, T, secs, seed, Me, hips, out berth, out float s);
            berthClear = T + s;
        }

        // Its place was clear only so long, and it waits still.
        bool Overcast(double T) => Berthed && stood.R[stood.R.Length - 1].Kind != On.Mover && T > berthClear - 1.0 && T >= berthLook;

        SmartBot Me
        {
            get
            {
                foreach (var b in world.Bots) if (b.Name == name) return b;
                return null;
            }
        }

        const double LateMost = 6.0;                  // s after its time that it still tries to get to a piece's first place

        // To the piece's first place, and there till it is time. One that starts at a run and leaves the ground soon after:
        // its run-up first, from as far back as there is floor.
        void Approach(ref PawnInput input, double T, float dt, ref bool dived, ref bool jumped)
        {
            if (startRun <= 0f && HopReady(T, out float v) && HopOpen(ref input, v, T, ref dived, ref jumped)) return;
            double start = t0 + row * Step;
            var at = course.Place(clip, row, T);
            var to = Flat(at - hips);
            float d = to.magnitude, left = (float)(start - T);
            bool plain = course.Plain(clip);
            // (what moves there is on its way so that this piece goes only in a while, or no more: sooner in a time of its own?)
            if (!plain && ground && d < 9f && (left > .5f || left < -.15f) && OwnTake(T, left < -.15f)) { OwnGo(ref input, T, ref dived, ref jumped); return; }
            // (nothing moves near it: on to it as it runs, at whichever place of it is soonest)
            if (plain && ground && startRun <= 0f && WallAhead(WallSoon) < 0 && breath >= clip.Need - .03f)
            {
                Shorten(T);
                at = course.Place(clip, row, T);
                d = Flat(at - hips).magnitude;
                left = d < .9f ? 0f : d / CutPace;
                t0 = T + left - row * Step;
                Later();
            }
            else if (!plain && ground && startRun <= 0f && left > .05f && left < 6f && Shorten(T))
            {
                at = course.Place(clip, row, T);
                d = Flat(at - hips).magnitude;
                left = (float)(t0 + row * Step - T);
            }
            // (a wall at its start: into line; at any time where nothing moves, if it has the breath)
            int up = ground && d < 4f && (!plain || left < 1.5f || breath >= clip.Need - .03f) ? WallAhead(WallSoon) : -1;
            if (up >= 0 && (plain ? Lines(ref input, up, at, d, left, T, dt) : left > .02f && Keeps(ref input, up, at, d, left, T, dt))) return;
            if (up < 0 && plain && ground && d < 4f && left >= 1.5f && Rested(ref input, at, T, dt)) return;
            left = (float)(t0 + row * Step - T);
            if (d > .7f && ground && clip.R[row].Kind == On.Mover && Ashore(at, T))
            {
                if (left > -1.5f && GoRound(ref input, at, T)) { Intent = "구멍 돌아가기"; return; }
                if (left < .3f) { Closed++; Drop("ashore"); return; }
                Intent = "때 기다리기";
                Waiting = true;
                WaitSeconds += dt;
                if (stood != null) GoTo(ref input, Bide(T), 2.5f);
                return;
            }
            if (left <= .02f)
            {
                if (d < .5f || d < .9f && course.Plain(clip))
                {
                    if (course.Plain(clip) && (heldFrom < 0 || T - heldFrom < 1.5) && SomebodyUnder())
                    {
                        // (it is going to throw itself at whoever stands over there)
                        if (heldFrom < 0) heldFrom = T;
                        t0 = T + .1 - row * Step;
                        Waiting = true;
                        Intent = "앞사람 비키기 기다리기";
                        GoTo(ref input, at, 2.5f);
                        return;
                    }
                    // (what has shown itself since it was chosen)
                    if (!course.Plain(clip) && left > -.15f && !course.Still(clip, row, t0, 100)) { if (OwnTake(T, true)) return; Closed++; Drop("late_start"); return; }
                    // (and no breath to be up its wall before whatever comes along there: at a later time)
                    if (!course.Plain(clip) && row <= 4 && breath < clip.Fast - .05f) { Closed++; Drop("out_of_breath"); return; }
                    // (out of breath for a jump that takes a sprint: a moment more)
                    if (exhausted && course.Plain(clip) && (tiredFrom < 0 || T - tiredFrom < 3.0) && NeedsBreath(T))
                    {
                        if (tiredFrom < 0) tiredFrom = T;
                        t0 = T + .1 - row * Step;
                        Waiting = true;
                        Intent = "숨 고르기";
                        return;
                    }
                    tiredFrom = queueFrom = -1;
                    if (Winds(T)) return;
                    going = true;
                    slipped = 0;
                    if (course.GoesUp(clip)) course.Gone(clip, t0, this);
                    act = ActAfter(row);
                    rowSince = wentAt = T;
                    return;
                }
                if (left < -.15f)
                {
                    // (not for ever: one that had come down beside what its piece starts on pushed at it for four minutes, 12-24)
                    if (lateFrom < 0) lateFrom = T;
                    else if (T - lateFrom > LateMost) { Drop("no_start"); return; }
                    // (late: when it will be there)
                    // (and not before what it is out of the way of just now is over: it went in under it and out again, five times a
                    // second, before the gallery's revolving door, 12-25)
                    left = d / 2.8f + Mathf.Max(0f, (float)(dodgeTill - T));
                    t0 = T + left - row * Step;
                    if (!course.Still(clip, row, t0)) { if (OwnTake(T, true)) return; Closed++; Drop("late_start"); return; }
                    Later();
                }
            }
            Intent = d > .6f ? "길로 가기" : "때 기다리기";
            if (left > .35f && d < 1.6f) { Waiting = true; WaitSeconds += dt; }
            if ((left > .12f || T < dodgeTill && d > .5f) && Dodge(ref input, stood ?? clip, T, at, Mathf.Max(left, .12f))) { dived |= flung; return; }
            if (plain && Balked(ref input, at, d, T, ref jumped)) return;
            if (startRun > 0f && left > startRun + .04f)
            {
                if (startBack > 0f) startFrom = at - Way(clip, row) * startBack;
                WaitBy(ref input, startFrom, T, left - startRun, 2.5f, .35f);
                if (Flat(startFrom - hips).magnitude < .5f) input.aim = Way(clip, row);
                return;
            }
            // (a while yet, at a place that will do: it stands, and looks where it is going)
            bool solid = clip.R[row].Kind == On.Ground, soon = left < d / 3f + .25f;
            if (solid && !soon && Idles(ref input, at, T, left)) { input.aim = d > .5f ? Flat(at - hips).normalized : Way(clip, row); return; }
            // (at a run, not at a crawl: it stands till that takes it there in time)
            if (solid && left < .7f && left > d / 2.3f + .15f && d < 1.6f && Steady(T)) { input.aim = d > .3f ? Flat(at - hips).normalized : Way(clip, row); return; }
            if (left < .7f)
            {
                // there just when it is time, at the speed it goes on with
                float look = Sees(T) * Step;
                var next = left < look ? Between(clip, row + (look - left) / Step, T) : at;
                Move(ref input, Vector3.ClampMagnitude(Flat(next - hips) / Mathf.Max(look, left), 3.8f), true);
                return;
            }
            // (a long wait: by the end of the piece before, at a place that is known to stay clear)
            // (and once it is on its way to the piece it does not go back there for a few tenths)
            if (stood != null && left > d / 2.2f + (headed ? 1.7f : .9f))
            {
                headed = false;
                if ((!Berthed || Overcast(T)) && left > 1.8f) FindBerth(T, Mathf.Min(left, 8f));
                biding = left < LongStill + 6f;
                WaitBy(ref input, Bide(T), T, left);
                if (idling) input.aim = Flat(at - hips).normalized;
                return;
            }
            headed = true;
            if (solid && left > d / 4f && HopOver(ref input, row, T, ref dived, ref jumped)) return;
            GoTo(ref input, !solid || left < 1f ? at : Spaced(at), 3.4f);
        }

        // It does not get any nearer to where a piece starts on which nothing moves: up over it with a jump, as people do, then
        // another way. (such a one is always "just ahead" however long it takes: two of twelve pushed at the side of the clock tower's
        // greased ramp, .4 m high, for more than two minutes, 12-25. The time it goes there is added up, whatever comes between: in
        // the King's cabinet one walked up on to a roller that took it back off its feet every 1.3 s, for the rest of the match)
        const float BalkMost = 3.5f;

        bool Balked(ref PawnInput input, Vector3 at, float d, double T, ref bool jumped)
        {
            float dt = Mathf.Min(.05f, (float)(T - balkLook));   // (not the time it has stood waiting or dodged something)
            balkLook = T;
            if (d < nearest - .15f || d < .5f) { nearest = Mathf.Min(nearest, d); balked = 0f; return false; }
            if (!ground) return false;
            balked += dt;
            if (balked > BalkMost) { Drop("no_start"); return true; }
            if (balked < .5f || T < stepAt || d > 3f) return false;
            stepAt = T + .9;
            input.jump = jumped = true;
            Move(ref input, Flat(at - hips).normalized * 3f, true);
            return true;
        }

        // The piece starts on a part that has gone off without it, or is not here yet: nobody walks over the edge after that.
        // (15 of 31 falls behind the rampart's siege towers in one match, 12-24)
        double shoreLook;
        bool shore;

        bool Ashore(Vector3 at, double T)
        {
            if (T >= shoreLook)
            {
                shoreLook = T + .12;
                shore = course.Gap(hips, at) > .55f;
            }
            return shore;
        }

        float Needs(Clip c) => course.Plain(c) ? c.Need : c.Fast;

        bool NeedsBreath(double T)
        {
            int a = ActAfter(row);
            return a < clip.Acts.Length && clip.Acts[a].What == Do.Jump && clip.Acts[a].Row - row < 50 && clip.Acts[a].Land < clip.R.Length && Wanted(clip.Acts[a], T) > 2.7f;
        }

        // Is somebody where the piece's next dive goes (one it cannot do without, within three seconds)?
        bool SomebodyUnder()
        {
            for (int i = ActAfter(row); i < clip.Acts.Length; i++)
            {
                var a = clip.Acts[i];
                if (a.Row - row > 60) return false;
                if (a.What != Do.Dive && a.What != Do.AirDive || a.Land >= clip.R.Length || course.RunsOn(clip, i) || course.JumpsOver(clip, i, out _)) continue;
                var from = course.At(clip, a.Row, t0);
                var d = Flat(course.At(clip, Mathf.Min(a.Down, clip.R.Length - 1), t0) - from);
                float len = d.magnitude;
                if (len < .3f) continue;
                foreach (var o in world.Bots)
                {
                    if (o.Pawn == null || o.Pawn.Hips == null) continue;
                    var q = o.Pawn.Hips.position - from;
                    if (Mathf.Abs(q.y) > 1.2f || Flat(o.Pawn.Hips.position - hips).magnitude < .1f) continue;
                    q.y = 0f;
                    float on = Vector3.Dot(q, d) / len;
                    if (on > .3f && on < len + .6f && (q - d * (on / len)).magnitude < .75f) return true;
                }
                return false;
            }
            return false;
        }

        // A dive nobody needs (RouteCourse.RunsOn, JumpsOver) is still the quickest way over open floor: seven metres in 1.7 s, three at
        // a run (twelve bots that never did took 35 s for the library's last hall, the planner's 27, 12-24). As the person did it, then,
        // when it has the breath and nobody is so near that it floors him, or that he runs over it as it lies there.
        // (Of the other side's, somebody it would go for anyway is no reason not to, SmartBot.Prey.cs.)
        const float SailBreath = .16f, SailSide = .8f, SailBehind = .6f;
        bool sails;

        bool Sails(int i, double T)
        {
            // (along a piece with its time as well: the dive is what was looked at for it. Till then bots walked every one of those,
            // into the garden's wind for one - 34 s along the hedge where people take 12 and dive five times, 12-24)
            if (hopNeeds > 0f && (exhausted || breath < SailBreath)) return false;
            var d = Flat(course.At(clip, Mathf.Min(clip.Acts[i].Land, clip.R.Length - 1), t0) - hips);
            float len = d.magnitude;
            if (len < 1f) return false;
            d /= len;
            var self = Me;
            foreach (var b in world.Bots)
            {
                var o = b.Pawn;
                if (o == null || o == me || o.Hips == null || self != null && b.Team != self.Team && o.State == PawnState.Active && self.Dares(b)) continue;
                var q = o.Hips.position - hips;
                if (Mathf.Abs(q.y) > 1.6f) continue;
                q.y = 0f;
                float on = Vector3.Dot(q, d);
                if (on < 0f && on >= -SailBehind && (q - d * on).sqrMagnitude < SailSide * SailSide) return false;
                if (RunsOver(hips, d, len, ground, o)) return false;
            }
            return true;
        }

        const float RunUpTime = 1.1f;                 // s from the end of the way before to a start that needs a run-up

        // Is that speed (over what it stands on) enough for a piece that begins at a run?
        bool RunsInto(Clip c, Vector3 with)
        {
            float into = course.Into(c);
            return into <= 1f || Vector3.Dot(with, RouteCourse.Starts(c)) >= into - .8f;
        }

        // Where a piece that starts at a run is waited for (Approach).
        void RunUp()
        {
            startRun = startBack = 0f;
            var on = clip.R[row].Kind;
            if (on != On.Ground && on != On.Mover) return;
            float v = Pace(clip, Mathf.Min(row + 2, clip.R.Length - 1)), have = RouteCourse.RunTo(clip, row, out float fast);
            if (v < 1.2f || have > RouteCourse.RunNeed(fast)) return;
            if (on == On.Mover)
            {
                startBack = course.RunBack(clip, row, now, Way(clip, row), v);
                if (startBack > 0f) startRun = startBack / Mathf.Max(1.5f, v) + v / (2f * RouteCourse.Accel);
                return;
            }
            float need = Mathf.Clamp(RouteCourse.RunNeed(v), .5f, 1.4f);
            var at = course.Place(clip, row, now);
            var dir = Way(clip, row);
            for (float back = need; back >= .4f; back -= .2f)
            {
                var q = at - dir * back;
                if (!course.Walk(at, q) || course.ClearSpot(clip, q, now, 3f) < 3f) continue;
                startFrom = q;
                startRun = back / Mathf.Max(1.5f, v) + v / (2f * RouteCourse.Accel);
                return;
            }
        }

        // Come to a start that takes a run without one, or from ahead of it: a moment later, from as far back as its floor goes.
        // (On the garden's floating stones they leapt as they came, with their back to the water: 151 leaps in 48 matches, and one
        // in four of those fell, 12-25.)
        const float NoRun = 2f;                       // m/s short of what the start takes: more than the air makes up for

        bool Winds(double T)
        {
            if (wound || !ground) return false;
            float into = RouteCourse.Into(clip, row);
            if (into <= 1f || Vector3.Dot(Flat(vel) - Carry(row, T), Way(clip, row)) >= into - NoRun) return false;
            wound = true;
            RunUp();
            double was = t0;
            t0 = T + RunUpTime - row * Step;
            if (startRun <= 0f || !course.Still(clip, row, t0)) { t0 = was; startRun = 0f; return false; }
            Later();
            return true;
        }

        int ActAfter(int r)
        {
            int a = 0;
            while (a < clip.Acts.Length && clip.Acts[a].Row < r) a++;
            return a;
        }

        // ------------------------------------------------------------------ along the piece

        void Follow(ref PawnInput input, RagdollPawn pawn, double T, double gap, ref bool dived, ref bool jumped)
        {
            Intent = "사람이 간 길로 가기";
            if ((hanging || course.Rides(clip)) && Hang(ref input, pawn, T, ref dived, ref jumped)) return;
            if (course.Turns(clip) && !leaping && Wheel(ref input, pawn, T, ref dived, ref jumped)) return;
            if (clip == null) return;
            if (leaping)
            {
                if (Air(ref input, pawn, T, gap, ref dived, ref jumped)) return;
                if (clip == null) return;
            }
            if (stroll >= 0)
            {
                if (Stroll(ref input, T, ref dived, ref jumped)) return;
                if (clip == null) return;
            }
            if (Lingers(ref input, pawn, T) || clip == null) return;
            var acts = clip.Acts;
            int last = clip.R.Length - 1;
            if (!ground && T - lastGround > .1)
            {
                // off its feet: where the person left them too, else it was pushed or fell
                if (act < acts.Length && acts[act].What != Do.AirDive && acts[act].Row - row <= 7) { Leave(act, lastGround); Air(ref input, pawn, T, 0, ref dived, ref jumped); return; }
                Intent = "떨어지는 중";
                Move(ref input, Vector3.ClampMagnitude(Flat(course.Place(clip, row, T) - hips) / .3f, 3.4f), true);
                if (T - lastGround > 1.2) Drop("fell");
                return;
            }
            float by = (float)((T - t0) / Step);
            Match(T, by);
            // off its line (shoved, carried): from where it is now, not straight back over whatever lies between
            float off = Flat(course.Place(clip, row, T) - hips).magnitude;
            if (off < .8f) asideSince = -1;
            else if (asideSince < 0) asideSince = T;
            else if (off > 1.5f || T - asideSince > .35) { asideSince = -1; Drop("aside"); return; }
            // it does not get on: over it with a jump, then another way
            if (row != rowWas || by < row + 1f) { rowWas = row; rowSince = T; hopped = false; }
            else if (T - rowSince > 1.5) { Drop("blocked"); return; }
            else if (T - rowSince > .6 && !hopped && ground && course.Plain(clip)) { hopped = true; input.jump = true; jumped = true; }
            // something has just shown that it comes down on the way: a moment's halt before it
            if (T < haltTill)
            {
                Intent = musing ? "뛰기 전에 살펴보기" : "피하기";
                Flees = !musing;
                rowSince = T;
                WaitBy(ref input, course.Place(clip, row, T), T, (float)(haltTill - T));
                return;
            }
            musing = false;
            if (Muses(ref input, T)) { WaitBy(ref input, course.Place(clip, row, T), T, (float)(haltTill - T)); return; }
            if (course.FreshAt(clip) > freshSeen) { freshSeen = course.FreshAt(clip); if (Halt(T)) { WaitBy(ref input, course.Place(clip, row, T), T, (float)(haltTill - T)); return; } }
            bool plain = course.Plain(clip);
            if (act < acts.Length && acts[act].Row - row <= 8 && Across(acts[act], T))
            {
                // (it slid or was pushed off the edge before its leap and stands where that would have come down: bots went back to
                // the edge above them till they were given up, and came round again by the same way, for two minutes, 12-24)
                row = acts[act].Land;
                act = ActAfter(row);
                rowWas = -1;
                if (plain) t0 = T - row * Step;
                by = (float)((T - t0) / Step);
                Later();
            }
            // (it says so before it takes hold of a wall: the others stand back)
            if (!plain) { int wall = WallAhead(30); if (wall >= 0) Books(wall, T, out _, out _); }
            // behind its time: the piece is that much later, if that still goes
            if (by > row + (plain ? 6.5f : 3.5f))
            {
                double slip = (by - row - (plain ? 4f : 1.5f)) * Step;
                t0 += slip;
                slipped += slip;
                by -= (float)(slip / Step);
                if (slipped > .09) { slipped = 0; Slips++; if (!Goes(T)) return; Later(); }
            }
            else if (by < row - 4f && plain) { t0 = T - row * Step; by = row; Later(); }
            if (HopNow(ref input, T, ref dived, ref jumped)) return;
            if (act < acts.Length)
            {
                var a = acts[act];
                if (row >= a.Row - 1 && a.What != Do.Jump && a.What != Do.Dive && !a.Climbs && by > a.Land + 3 && a.Land <= last
                    && Flat(course.Place(clip, a.Land, T) - hips).magnitude < 1.2f)
                {
                    // (a step the person came off and this one did not)
                    row = a.Land;
                    act = ActAfter(row);
                }
                else if (a.What == Do.Thrown)
                {
                    // (a device takes it from here, the cabinet's tubes: on into it till it does)
                    if (row >= a.Row - 2)
                    {
                        Move(ref input, Flat(course.At(clip, Mathf.Min(a.Down + 3, a.Land - 1), T) - hips).normalized * 3.3f, true);
                        return;
                    }
                }
                else if (a.What == Do.Climb)
                {
                    if (row >= a.Row - 3 && (plain || by >= a.Row - 1.5f) && pawn.Grounded && Flat(course.Place(clip, a.Row, T) - hips).magnitude < .7f)
                    {
                        if (Rests(ref input, pawn, act, T) || Awaits(ref input, act, T)) return;
                        Leave(act, T);
                        Air(ref input, pawn, T, 0, ref dived, ref jumped);
                        return;
                    }
                }
                else if (row >= a.Row - 9 && (a.What == Do.Jump || a.What == Do.Dive))
                {
                    var p = course.Place(clip, a.Row, T);
                    var dir = Way(clip, a.Row);
                    var q = Flat(hips - p);
                    float on = Vector3.Dot(q, dir), side = (q - dir * on).magnitude;
                    float fast = Mathf.Max(0f, Vector3.Dot(Flat(vel) - Carry(row, T), dir));
                    bool time = plain || by >= a.Row - (a.Hung ? .5f : 1.5f);
                    if (a.Climbs && a.What == Do.Jump && ((on < -.25f || fast < 1.2f) && Rests(ref input, pawn, act, T) || on > -1.2f && Awaits(ref input, act, T))) return;
                    if (on > -.9f && (a.What == Do.Dive && course.RunsOn(clip, act) && !Sails(act, T) || Boards(a, T)) && StrollTo(a.Land, T))
                    {
                        Stroll(ref input, T, ref dived, ref jumped);
                        return;
                    }
                    // (a jump is taken till .12 s after the last step: one that has just run off its edge jumps all the same)
                    if (on >= -Mathf.Max(.05f, fast * .025f) && time && (pawn.Grounded || a.What == Do.Jump && T - lastGround < .09))
                    {
                        if (side > .9f || on > 1.3f) { Drop("off_line"); return; }
                        // (a gap a sprint is needed for, and it has hardly any speed: not into the water, another go at it. With
                        // three metres a second less than it takes a leap comes short more often than not, so not on the third
                        // time either: 38 falls of 151, 12-25)
                        float lacks = a.Land <= last && a.What == Do.Jump && !ForRope(a) ? Wanted(a, T) - fast : 0f;
                        if (lacks > 1.9f && slowTries < (lacks > 2.9f && !course.Needless(clip, act) ? 6 : 2)
                            && (clip.R[row].Kind == On.Mover || course.ClearSpot(clip, hips, T, 1.5f) >= 1.5f)) { slowTries++; Drop("slow"); return; }
                        slowTries = 0;
                        if (Fumbles(a, T)) { Move(ref input, dir * 3.6f, true); return; }
                        Leave(act, T);
                        if (a.What == Do.Jump)
                        {
                            input.jump = true;
                            jumped = true;
                            Leaps++;
                            Move(ref input, dir * 3.6f, true);
                        }
                        else Throw(ref input, a, ref dived);
                        return;
                    }
                }
            }
            if (row >= last || row >= last - 2 && by >= last - 1)
            {
                Done(T);
                if (clip == null) { Stand(ref input, T, 0f, ref dived, ref jumped); return; }
                if (!going) Approach(ref input, T, 0f, ref dived, ref jumped);
                if (clip == null || !going || bounding) return;
                by = (float)((T - t0) / Step);
            }
            int further = plain ? Ahead(T, .25f, CutBend) : -1;
            if (further > 0 && StrollTo(further, T)) { Stroll(ref input, T, ref dived, ref jumped); return; }
            bool follows = Follows(T);
            float look = follows ? 0f : Sees(T);
            var want = follows ? Along(T) : Vector3.ClampMagnitude(Toward(by + look, look * Step, T), 7f);
            if (!follows && !plain && row - by > look) want = Early(want, (row - by) * Step, T);
            var pure = want;
            if (plain) want = Apart(want);
            var apart = want;
            if (act >= acts.Length || acts[act].Row - row > 10) want = Eased(want, Carry(row, T));
            if (RouteCourse.Explain)
                steers = $"{(follows ? "along" : plain ? "plain" : "timed")} {by - row:0.0} act {(act < acts.Length ? acts[act].Row - row : 99)}{((apart - pure).magnitude > .8f ? " apart" : "")}{((want - apart).magnitude > .8f ? " eased" : "")}";
            Move(ref input, want, (clip.R[row].Keys & RouteBook.Sprint) != 0 || want.magnitude > 2.9f);
        }

        // Ahead of its piece's time by so much: it lets that come up with it there, where nothing else comes meanwhile. (It went back
        // for it: two steps back and on again, 12-25.)
        double earlyLook;
        bool earlyStays;

        Vector3 Early(Vector3 want, float secs, double T)
        {
            var way = Way(clip, row);
            float back = Vector3.Dot(want, way);
            if (back >= 0f) return want;
            if (T >= earlyLook || T < earlyLook - 1.0)
            {
                earlyLook = T + .1;
                earlyStays = course.ClearSpot(clip, StopsAt, T, secs) >= secs - .01f;
            }
            return earlyStays ? want - way * back : want;
        }

        // It stands where a step or a leap of the piece comes down, and no longer where that sets off.
        bool Across(in Act a, double T)
        {
            if (!ground || a.Climbs || a.Hung || a.What == Do.Thrown || a.Land >= clip.R.Length || clip.R[a.Land].Kind != On.Ground && clip.R[a.Land].Kind != On.Mover) return false;
            var to = course.Place(clip, a.Land, T);
            if (Mathf.Abs(to.y - hips.y) > .3f || Flat(to - hips).magnitude > .6f) return false;
            var from = course.Place(clip, a.Row, T);
            return Mathf.Abs(from.y - hips.y) > .3f || Flat(from - hips).magnitude > .6f;
        }

        string steers = "";                           // how it was steered along its piece last, for the log (Whereabouts)
        const float Slid = 1.8f;                      // m off its line that a dive may end and it goes on from there
        int slowTries;
        double haltTill = -1, freshSeen = double.NegativeInfinity;
        public int Halts;

        // The piece put off by as much as lets what is coming down there come down first - where it can stand that long.
        bool Halt(double T)
        {
            if (!ground || clip.R[row].Kind != On.Ground || course.Still(clip, row, t0, 30)) return false;
            if (act < clip.Acts.Length)
            {
                // (too near the edge to stop)
                float left = Flat(course.Place(clip, clip.Acts[act].Row, T) - hips).magnitude, v = Flat(vel).magnitude;
                if (left < v * v / 16f + .45f) return false;
            }
            for (float wait = .3f; wait < 1.7f; wait += .2f)
            {
                if (course.ClearSpot(clip, hips, T, wait + .1f) < wait) return false;
                if (!course.Still(clip, row, t0 + wait, 40)) continue;
                haltTill = T + wait;
                t0 += wait;
                Halts++;
                Later();
                return true;
            }
            return false;
        }

        // A jump whose flight is a ride on a rope: where it lands says nothing of the speed it takes - the person hopped a metre
        // to the rope (17 bots let go before the banquet's last one, 12-24).
        bool ForRope(in Act a)
        {
            var r = course.RideAfter(clip, a.Row);
            return r != null && r.On <= a.Land;
        }

        // The own speed a jump of the piece has to leave the floor at.
        float Wanted(in Act a, double T)
        {
            // (at a wall the hands take: slow will do, it is pressed into it)
            if (a.Climbs) return Mathf.Min(3.6f, (Flat(course.At(clip, a.Wall, t0) - course.Place(clip, a.Row, T)) / Mathf.Max(.2f, (a.Wall - a.Row) * Step) - Carry(a.Row, T)).magnitude) - .8f;
            var d = course.At(clip, a.Land, t0) - course.Place(clip, a.Row, T);
            float air = WayMap.AirTime(Mathf.Min(d.y, .7f), WayMap.Kick);
            return Mathf.Min(3.6f, (Flat(d) / Mathf.Max(.3f, air) - Carry(a.Row, T)).magnitude);
        }

        // ------------------------------------------------------------------ over the floor to a look further on

        // A leap or a dive on to a part that moves which stands there just now, floor to floor: it walks on. Bots threw themselves
        // on to the siege tower at its dock one after another, and floored whoever waited at its ladder (13 of 33 downs, 12-24).
        bool Boards(in RouteBook.Act a, double T)
        {
            if (a.Climbs || a.Land >= clip.R.Length || clip.R[a.Land].Kind != On.Mover || !course.Stays(clip, a.Land, T, 1.5f)) return false;
            return course.Decked(hips, course.Place(clip, a.Land, T));
        }

        bool StrollTo(int to, double T)
        {
            if (to >= clip.R.Length || clip.R[to].Kind != On.Ground && clip.R[to].Kind != On.Mover) return false;
            var at = course.Place(clip, to, T);
            float d = Flat(at - hips).magnitude, speed = exhausted ? 2.4f : 3.3f;
            double t1 = T + d / speed - to * Step;
            // (what comes next has its own time: there no sooner than the person, and so still under way when that starts - stopped
            // and waiting at the edge of the wardrobe's shears for a leap that takes a run, 12-24)
            if (legs.Count > 0 && !course.AnyTime(clip, legs[0].C)) t1 = Math.Max(t1, t0);
            // (what the rest of the piece meets at that time, and the way over there)
            if (!course.Plain(clip) && (!course.RunClear(clip, hips, at, T, speed, to) || !course.Still(clip, to, t1, 100))) return false;
            stroll = to;
            strollLeft = d;
            strollAt = T;
            bool later = Math.Abs(t1 - t0) > .1;
            t0 = t1;
            slipped = 0;
            if (later) Later();
            return true;
        }

        // (false: there)
        bool Stroll(ref PawnInput input, double T, ref bool dived, ref bool jumped)
        {
            var q = Flat(course.Place(clip, stroll, T) - hips);
            float d = q.magnitude;
            // (or past it, by a dive that went further)
            if (d < .5f || d < Slid && ground && Vector3.Dot(q, Flat(vel)) < -.3f * d)
            {
                row = stroll;
                stroll = -1;
                act = ActAfter(row);
                rowWas = -1;
                rowSince = T;
                asideSince = -1;
                t0 = T - row * Step;
                Later();
                return false;
            }
            if (!ground && T - lastGround > .8) { Drop("fell"); return true; }
            if (d < strollLeft - .06f) { strollLeft = d; strollAt = T; }
            else if (T - strollAt > 1.3) { Drop("blocked"); return true; }
            if (clip.R[stroll].Kind == On.Ground && HopOver(ref input, stroll, T, ref dived, ref jumped)) return true;
            float left = (float)(t0 + stroll * Step - T);
            Move(ref input, Apart(q / d * Mathf.Clamp(d / Mathf.Max(.1f, left), 2.2f, 3.6f)), true);
            return true;
        }

        // The speed of what a look stands on.
        Vector3 Carry(int r, double T) => course.Carries(clip, r, T);

        // The own speed (over what it stands on) that has it where the piece is `j` looks in, `secs` from now.
        Vector3 Toward(float j, float secs, double T)
        {
            var at = Lead(j, T, out bool same);
            return Flat(at - hips) / secs - (same ? Vector3.zero : Carry(row, T));
        }

        // A little aside from whoever is in the way, never off the floor.
        Vector3 Apart(Vector3 want)
        {
            float speed = want.magnitude;
            if (speed < .5f || clip != null && clip.R[row].Kind != On.Ground) return want;
            var dir = want / speed;
            var side = Vector3.Cross(Vector3.up, dir);
            float push = 0f;
            foreach (var o in world.Bots)
            {
                if (o.Pawn == null || o.Pawn.Hips == null) continue;
                var at = o.Pawn.Hips.position;
                var q = Flat(at - hips);
                float d = q.magnitude;
                if (d < .05f || d > 1.1f || Mathf.Abs(at.y - hips.y) > .8f) continue;
                float ahead = Vector3.Dot(q, dir) / d;
                if (ahead < .3f) continue;
                push -= Mathf.Sign(Vector3.Dot(q, side) + ((seed & 1) == 0 ? .01f : -.01f)) * (1.15f - d) * ahead;
            }
            if (push == 0f) return want;
            var got = (dir + side * push).normalized;
            var feet = hips - Vector3.up * course.Book.Stand;
            return world.Eyes.StaticFloor(feet + got * .45f, out _) && world.Eyes.StaticFloor(feet + got * .8f, out _) ? got * speed : want;
        }

        // Not into somebody at full tilt: hands and feet swing at twice the run's speed, so two that meet like that go down both,
        // and whoever stands by them with them (six at a time at the foot of the kitchen's wall, 12-24). `carry`: the speed of
        // what it stands on.
        Vector3 Eased(Vector3 want, Vector3 carry)
        {
            foreach (var o in world.Bots)
            {
                if (o.Pawn == null || o.Pawn.Hips == null) continue;
                var at = o.Pawn.Hips.position;
                var q = Flat(at - hips);
                float d = q.magnitude;
                if (d < .05f || d > 1.3f || Mathf.Abs(at.y - hips.y) > .9f) continue;
                q /= d;
                float closing = Vector3.Dot(want + carry - Flat(o.Pawn.Hips.linearVelocity), q), most = .8f + 2.4f * Mathf.Max(0f, d - .6f);
                if (closing > most) want -= q * (closing - most);
            }
            return want;
        }

        // Where the piece is `j` looks in: past the next leap on along the way it leaves by, past its end on into the next piece.
        // (same: it stands on what it stands on now - its place there now; else where that is at its own time)
        Vector3 Lead(float j, double T, out bool same)
        {
            int last = clip.R.Length - 1;
            int stop = act < clip.Acts.Length ? Mathf.Min(last, clip.Acts[act].Row) : last;
            var on = clip.R[row];
            var x = clip.R[Mathf.Clamp(Mathf.FloorToInt(j), 0, stop)];
            same = x.Kind == on.Kind && x.Part == on.Part;
            double when = same ? T : T + 3 * Step;
            if (j <= stop) return Between(clip, j, when);
            var end = course.Place(clip, stop, when);
            // (stands at the edge till the rope is there)
            if (stop < last && ride != null && !hanging && clip.Acts[act].What == Do.Off && ride.On >= stop && ride.On < clip.Acts[act].Land) return end;
            if (stop < last || clip.Goal) return end + Way(clip, stop) * (Mathf.Max(2f, Pace(clip, stop)) * (j - stop) * Step);
            if (legs.Count > 0 && legs[0].From == 0)
            {
                // over into the next piece, by its own time
                double at = t0 + j * Step, ends = t0 + last * Step, starts = course.AnyTime(clip, legs[0].C) ? ends + clip.LinkTo(legs[0].C) : legs[0].T0;
                var c = legs[0].C;
                if (starts - ends > .7) return end;
                if (at >= starts) return Between(c, Mathf.Min((float)((at - starts) / Step), c.Acts.Length > 0 ? c.Acts[0].Row : c.R.Length - 1), when);
                return Vector3.Lerp(end, course.Place(c, 0, when), (float)((at - ends) / Math.Max(.01, starts - ends)));
            }
            return end;
        }

        Vector3 Between(Clip c, float j, double T)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(j), 0, c.R.Length - 1), k = Mathf.Min(i + 1, c.R.Length - 1);
            if (i == k || !c.R[i].Stands || !c.R[k].Stands) return course.Place(c, i, T);
            return Vector3.Lerp(course.Place(c, i, T), course.Place(c, k, T), j - i);
        }

        // The way the record goes at a look (flat, one long), and how fast over what it stands on.
        Vector3 Way(Clip c, int r)
        {
            int a = Mathf.Max(0, r - 2), b = Mathf.Min(c.R.Length - 1, r + 3);
            var d = Flat(course.At(c, b, now - a * Step) - course.At(c, a, now - a * Step));
            for (int more = 4; d.magnitude < .12f && more < 24; more += 4)
            {
                b = Mathf.Min(c.R.Length - 1, r + more);
                d = Flat(course.At(c, b, now - a * Step) - course.At(c, a, now - a * Step));
            }
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }

        static float Pace(Clip c, int r)
        {
            int a = Mathf.Max(0, r - 3);
            if (a == r) return c.Speed0;
            var d = c.R[r].Kind == On.Mover && c.R[a].Kind == On.Mover ? c.R[r].L - c.R[a].L : c.R[r].P - c.R[a].P;
            return Flat(d).magnitude / ((r - a) * Step);
        }

        void Match(double T, float by)
        {
            int stop = act < clip.Acts.Length ? clip.Acts[act].Row : clip.R.Length - 1;
            int to = Mathf.Min(row + 12, stop), best = row;
            float least = float.MaxValue;
            for (int j = row; j <= to; j++)
            {
                if (!clip.R[j].Stands) continue;
                float d = Flat(course.Place(clip, j, T) - hips).sqrMagnitude;
                if (d >= least - 1e-4f) continue;
                least = d;
                best = j;
            }
            row = best;
            // (where the person all but stood, the clock says how far along it is)
            while (row < to && row + 1 <= by && Flat(clip.R[row + 1].P - clip.R[row].P).sqrMagnitude < .0036f) row++;
        }

        // Still open from here on at its time now?
        bool Goes(double T)
        {
            if (course.Still(clip, row, t0, 100)) return true;
            // (not on something that moves: it is carried off; there it goes on and takes its chance)
            if (clip.R[row].Kind != On.Ground || course.ClearAt(clip, row, T, 1f) < 1f) return true;
            // (nor so near the edge that it cannot stop: let go of there, bots slid off the banquet's trays, 12-23)
            if (act < clip.Acts.Length)
            {
                float left = Flat(course.Place(clip, clip.Acts[act].Row, T) - hips).magnitude, v = Flat(vel).magnitude;
                if (left < v * v / 16f + .45f) return true;
            }
            if (OwnTake(T, true)) return false;
            Closed++;
            Drop("closed");
            return false;
        }

        // Its own piece ends later than the next one starts now: the next one is chosen again.
        void Later()
        {
            double end = t0 + (clip.R.Length - 1) * Step;
            bool any = legs.Count > 0 && (course.AnyTime(clip, legs[0].C) || OwnOnto(legs[0].C));
            if (legs.Count > 0 && (any ? legs.Count > 1 && legs[1].T0 < end + legs[0].C.Seconds - .05 : legs[0].T0 < end - .08)) legs.Clear();
            if (legs.Count > 0 && any && legs[0].T0 < end) { var l = legs[0]; l.T0 = end; legs[0] = l; }
            if (searching && rootClip == clip && Math.Abs(rootAt - end) > .1) searching = false;
        }

        void Done(double T)
        {
            Pieces++;
            world.Line("route_piece")?.S("bot", name).I("piece", clip.Index).I("from", cameFrom).B("plain", course.Plain(clip)).F("run", startRun, "0.#").B("wound", wound)
                 .F("wait", (float)Math.Max(0.0, wentAt - tookAt), "0.##")
                 .F("took", (float)(T - wentAt), "0.##").F("secs", (clip.R.Length - 1 - wentRow) * Step, "0.##").V("pos", hips - course.Origin).End();
            cameFrom = clip.Index;
            stood = clip;
            var was = clip;
            clip = null;
            going = false;
            if (bad.Count > 0) bad.Remove(was.Index);
            course.Went(was, 0f);
            if (was.Goal) { stood = null; legs.Clear(); outFrom = outSeen = T; return; }
            if (legs.Count == 0) return;
            var l = legs[0];
            legs.RemoveAt(0);
            if (course.AnyTime(was, l.C)) l.T0 = T + was.LinkTo(l.C) + (l.From > 0 || RunsInto(l.C, Flat(vel)) || !course.RunRoom(l.C, T) ? 0f : RunUpTime);
            else if (T > l.T0 + .1)
            {
                // (late for it: now, if now goes too)
                if (!OwnOnto(l.C) && !course.Still(l.C, 0, T, 100) || !course.WayClear(was, l.C, T, T + was.LinkTo(l.C))) { legs.Clear(); Closed++; return; }
                l.T0 = T;
            }
            // (somebody else has taken that start since it was planned: another one now, not when it comes and he is before it)
            else if (l.T0 - T > .6 && !course.Plain(l.C) && course.Crowd(l.C, l.T0, this) > 0f) { legs.Clear(); return; }
            // (here sooner than was reckoned: does it go sooner, too?)
            else if (l.After - T > AheadBy && l.From == 0 && !course.Plain(l.C))
            {
                int looks = 0;
                for (double t = Math.Ceiling((T + was.LinkTo(l.C)) / RouteCourse.Tick) * RouteCourse.Tick; t < l.T0 - .3 && looks < 25 && RouteCourse.Room(); t += RouteCourse.Tick, looks++)
                {
                    if (!course.Open(l.C, t) || !course.WayClear(was, l.C, T, t) || course.Crowd(l.C, t, this) > 0f) continue;
                    l.T0 = t;
                    break;
                }
            }
            if (legs.Count > 0 && !course.Plain(legs[0].C) && legs[0].T0 < l.T0 + l.C.Seconds - .08) legs.Clear();
            Take(l, T);
        }

        void Take(Leg l, double T)
        {
            patient = false;
            looksRound = 0;
            deadEnd = false;
            clip = about = l.C;
            t0 = l.T0;
            row = wentRow = l.From;
            act = ActAfter(row);
            tookAt = stood != null && idleSince > 0 ? idleSince : T;
            wentAt = T;
            leaping = dove = hopped = false;
            OwnReset();
            stroll = -1;
            heldFrom = -1;
            lateFrom = queueFrom = roomFrom = -1;
            nearest = 99f;
            balked = 0f;
            ride = null;
            hanging = false;
            TurnReset();
            scaling = false;
            restSince = -1;
            slipped = 0;
            rowWas = -1;
            rowSince = T;
            asideSince = -1;
            startRun = startBack = 0f;
            wound = false;
            headed = false;
            cutLook = 0;
            heads = 0;
            haltTill = -1;
            freshSeen = double.NegativeInfinity;
            if (berthOf != stood) berthOf = null;
            going = T >= t0 + row * Step - .02 && Flat(course.Place(clip, row, T) - hips).magnitude < 1.1f;
            if (!going && t0 + row * Step - T > .5) RunUp();
            course.Gone(clip, t0, this);
            TellTake(l, T);
        }

        // ------------------------------------------------------------------ off its feet

        void Leave(int a, double T)
        {
            TellLeap(a, T);
            leaping = true;
            dove = false;
            leapAct = a;
            leapAt = T;
            leapRow = clip.Acts[a].Row + .5f;
            act = a + 1;
            plannedT0 = t0;
            if (clip.Acts[a].Climbs)
            {
                StartScale(T);
                while (act < clip.Acts.Length && clip.Acts[act].What == Do.AirDive && clip.Acts[act].Row < clip.Acts[a].Land) act++;
            }
            row = clip.Acts[a].Row;
            sails = act < clip.Acts.Length && clip.Acts[act].What == Do.AirDive && Sails(act, T);
            leapSpeed = Flat(vel).magnitude;
            carry = Carry(row, T);
            double was = t0;
            t0 = T - (row + .5) * Step;
            if (Math.Abs(t0 - was) > .1) Later();
        }

        // What it was about when its feet were last on a floor, for a line about each fall.
        string footDoing = "";
        Vector3 footAt, footVel;
        double struckAt = double.NegativeInfinity;
        int footPiece = -1, footRow;

        void Foot()
        {
            footDoing = me != null && me.Diving ? "dive" : Intent;
            footAt = hips;
            footVel = vel;
            footPiece = clip != null ? clip.Index : -1;
            footRow = row;
        }

        void TellFell()
        {
            if (course == null) return;
            var line = world.Line("route_fell");
            if (line == null) return;
            var self = Me;
            line.S("bot", name).S("doing", footDoing).F("since", (float)(now - lastGround), "0.##").F("struck", (float)Math.Min(99.0, now - struckAt), "0.##").F("hop", (float)Math.Min(99.0, now - boundAt), "0.##")
                .S("social", self != null ? self.About : "").I("piece", footPiece).I("row", footRow).F("v", Flat(footVel).magnitude, "0.#").V("foot", footAt - course.Origin).V("pos", hips - course.Origin).End();
        }

        // (what it leaves the floor with, for what a leap that comes down well is made of: Tools/BotBench/evolve.py keeps these)
        void TellLeap(int i, double T)
        {
            var line = world.Line("route_leap");
            if (line == null) return;
            var a = clip.Acts[i];
            var from = course.Place(clip, a.Row, T);
            var dir = Way(clip, a.Row);
            var q = Flat(hips - from);
            var own = Flat(vel) - Carry(row, T);
            float on = Vector3.Dot(q, dir), along = Vector3.Dot(own, dir);
            int land = Mathf.Min(a.Land, clip.R.Length - 1), next = i + 1;
            var to = course.At(clip, land, t0);
            bool air = next < clip.Acts.Length && clip.Acts[next].What == Do.AirDive && clip.Acts[next].Row <= a.Land;
            line.S("bot", name).I("piece", clip.Index).I("act", i).S("what", a.What.ToString()).B("climbs", a.Climbs).B("hung", a.Hung).B("rope", ForRope(a)).B("air", air).B("over", air && course.JumpsOver(clip, next, out _))
                .B("flown", course.Flown(clip, i)).B("needless", course.Needless(clip, i)).B("plain", course.Plain(clip)).S("off", clip.R[row].Kind.ToString()).S("onto", clip.R[land].Kind.ToString()).B("end", a.Land >= clip.R.Length)
                .F("need", a.Land < clip.R.Length ? Wanted(a, T) : -1f, "0.##").F("along", along, "0.##").F("aside", (own - dir * along).magnitude, "0.##").F("on", on, "0.##").F("side", (q - dir * on).magnitude, "0.##")
                .F("up", hips.y - from.y, "0.##").F("far", Flat(to - hips).magnitude, "0.##").F("rise", to.y - hips.y, "0.##").F("late", (float)(T - t0 - a.Row * Step), "0.##").B("tired", exhausted).F("breath", breath, "0.##")
                .I("slow", slowTries).V("pos", hips - course.Origin).End();
        }

        // Throws itself down at where the person's slide ended (from its own place).
        void Throw(ref PawnInput input, in Act a, ref bool dived)
        {
            var rec = Flat(clip.R[a.Down].P - clip.R[Mathf.Min(a.Row, a.Down)].P);
            var to = Flat(course.At(clip, a.Down, t0) - hips);
            var dir = rec.sqrMagnitude > .04f ? rec.normalized : Way(clip, a.Row);
            if (to.magnitude > .8f)
            {
                float turn = Mathf.Clamp(Vector3.SignedAngle(dir, to, Vector3.up), -40f, 40f);
                dir = Quaternion.AngleAxis(turn, Vector3.up) * dir;
            }
            input.move = dir;
            input.aim = dir;
            input.shove = true;
            input.sprint = false;
            dived = true;
            if (!dove) { Dives++; diveAt = now; }
            dove = true;
        }

        // In the air (true), or down again and on along the piece (false).
        bool Air(ref PawnInput input, RagdollPawn pawn, double T, double gap, ref bool dived, ref bool jumped)
        {
            if (scaling) return Scale(ref input, pawn, T, ref jumped);
            var a = clip.Acts[leapAct];
            if (a.What == Do.Thrown && pawn.OuterFlying)
            {
                // (carried along: nothing to steer; let go, it comes down where the person did - or somewhere else)
                Intent = "관 타고 가기";
                Waiting = true;
                leapAt = lastGround = T;
                leapRow = Mathf.Max(a.Down, a.Land - 4);
                t0 = T - leapRow * Step;
                return true;
            }
            float r = leapRow + (float)((T - leapAt) / Step);
            if (dove)
            {
                // (thrown, it is limp till it is up again and nobody asks here; still asked: it did not take - again)
                if (gap < .12 && T - diveAt < .4) { Throw(ref input, a, ref dived); return true; }
                Landed(T);
                return false;
            }
            if (ground && T - leapAt > .24)
            {
                if (!OnSomebody(pawn) || T - leapAt > 2.0)
                {
                    Landed(T);
                    return false;
                }
                // (on somebody's head: that is no floor - on from there with another jump)
                if (heads < 3 && !a.Climbs && a.What != Do.Dive && leapRow < a.Row + 1f)
                {
                    heads++;
                    Leave(leapAct, T);
                    r = leapRow;
                    input.jump = true;
                    jumped = true;
                }
            }
            if (T - leapAt > 3.5) { Misses++; Drop("long_fall"); return true; }
            if (ground && T - leapAt > .1 && a.What == Do.Jump && leapRow < a.Row + 1f) { input.jump = true; jumped = true; }   // (it did not take: again)
            Intent = "뛰어서 건너기";
            Vector3 want;
            if (sails && r >= clip.Acts[act].Row - .7f && !Sails(act, T)) sails = false;    // (somebody has got in its way)
            if (!sails && HopOut(ref input, a, T, ref dived)) return true;
            if (!sails && act < clip.Acts.Length && clip.Acts[act].What == Do.AirDive && clip.Acts[act].Row <= a.Land && course.JumpsOver(clip, act, out var down))
            {
                // (the person threw itself on from up there; a jump gets over as well)
                float rem = Mathf.Max(.1f, WayMap.AirTime(Mathf.Min(.7f, down.y - course.Place(clip, a.Row, t0).y), WayMap.Kick) - (float)(T - leapAt));
                want = Flat(down - hips) / rem;
            }
            else if (act < clip.Acts.Length && clip.Acts[act].What == Do.AirDive && clip.Acts[act].Row <= a.Land)
            {
                var d = clip.Acts[act];
                if (r >= d.Row - .7f)
                {
                    Throw(ref input, d, ref dived);
                    leapAct = act;
                    act++;
                    return true;
                }
                int i = Mathf.Clamp(Mathf.CeilToInt(r), 1, clip.R.Length - 2);
                want = Flat(course.At(clip, i + 1, t0) - course.At(clip, i - 1, t0)) / (2f * Step) + Flat(course.At(clip, i, t0) - hips) * 2.5f;
            }
            else if (ride != null && !hanging && ride.On > leapRow && ride.On < a.Land)
            {
                // (to where the hands take the rope, as it comes there)
                float rem = Mathf.Max(.1f, (float)(RouteCourse.TakeAt(ride, t0 + ride.On * Step) - T));
                want = Flat(course.At(clip, ride.On, t0) - hips) / rem;
            }
            else
            {
                int land = Mathf.Min(a.Land, clip.R.Length - 1);
                float rem = Mathf.Max(.08f, (land - r) * Step);
                want = Flat(course.At(clip, land, t0) - hips) / rem;
            }
            var own = want - carry;
            var cur = Flat(vel) - carry;
            var ask = own + (own - cur) * .7f;
            Move(ref input, ask, ask.magnitude > 2.4f);
            if (own.sqrMagnitude > .04f) input.aim = own.normalized;
            return true;
        }

        static readonly RaycastHit[] below = new RaycastHit[12];
        int heads;                                    // jumps on off somebody's head on this piece

        // What is under its feet is a body, not the floor.
        bool OnSomebody(RagdollPawn pawn)
        {
            int n = Physics.SphereCastNonAlloc(hips, .16f, Vector3.down, below, course.Book.Stand + .2f, ~0, QueryTriggerInteraction.Ignore);
            float floor = float.MaxValue, body = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var who = below[i].collider.GetComponentInParent<RagdollPawn>();
                if (who == pawn) continue;
                if (who != null) body = Mathf.Min(body, below[i].distance);
                else floor = Mathf.Min(floor, below[i].distance);
            }
            return body < floor;
        }

        // On its feet again: at the look of the record nearest to where it came down.
        void Landed(double T)
        {
            var a = clip.Acts[leapAct];
            if (dove) boundNext = Math.Max(boundNext, T + .3 * hopMean * rng.NextDouble());
            leaping = dove = false;
            int from = Mathf.Min(a.Land, clip.R.Length - 1), next = ActAfter(from);
            int to = Mathf.Min(from + 24, next < clip.Acts.Length ? clip.Acts[next].Row : clip.R.Length - 1), best = -1;
            float least = float.MaxValue;
            for (int j = from; j <= to; j++)
            {
                if (!clip.R[j].Stands) continue;
                var q = course.Place(clip, j, T) - hips;
                float d = Flat(q).magnitude + Mathf.Max(0f, Mathf.Abs(q.y) - .25f) * 3f + (j - from) * .01f;
                if (d < least) { least = d; best = j; }
            }
            bool dive = a.What == Do.Dive || a.What == Do.AirDive || next > leapAct + 1 && clip.Acts[leapAct + 1].What == Do.AirDive;
            // (it slid further than the person did, or to one side: on from there, and into the next piece if this one is over. It
            // ran back to where the person had come to lie, turned about and set off again, after every third dive, 12-25)
            if (dive && (ground || T - lastGround < .15) && (best < 0 || least > .35f) && clip.R[from].Kind == On.Ground)
            {
                int was = row, wasAct = act;
                row = from;
                act = next;
                rowSince = T;
                slipped = 0;
                if (Refind(T, from, Slid, 5f)) return;
                row = was;
                act = wasAct;
            }
            if (dive && (ground || T - lastGround < .15) && (best < 0 || least > .9f) && clip.R[from].Kind == On.Ground)
            {
                // (short of where the person slid to, or a dive left out - they slid six metres and more on the garden's lawn:
                // on over there on its feet)
                var there = course.Place(clip, from, T);
                bool over = leapAct + 1 < clip.Acts.Length && clip.Acts[leapAct + 1].What == Do.AirDive && course.JumpsOver(clip, leapAct + 1, out _);
                if (Mathf.Abs(there.y - hips.y) < 1f && Flat(there - hips).magnitude < (over ? 14f : 5f) && course.Walk(hips, there))
                {
                    // (the leap is done with: a rope it swung on was looked for again from its first look, and missed, 12-24)
                    int was = row;
                    row = from;
                    act = next;
                    if (StrollTo(from, T)) return;
                    row = was;
                    // (something comes over the way there just now: no fault of the piece's)
                    Drop("late_start");
                    return;
                }
            }
            if (best < 0 || least > 1.7f)
            {
                Misses++;
                world.Line("route_miss")?.S("bot", name).I("piece", clip.Index).I("row", a.Row).S("what", a.What.ToString()).F("off", least, "0.##").F("v", leapSpeed, "0.#").B("tired", exhausted)
                     .V("pos", hips - course.Origin).V("meant", course.Place(clip, from, T) - course.Origin).End();
                Drop("missed");
                return;
            }
            row = best;
            act = ActAfter(row);
            double t1 = T - row * Step;
            if (Math.Abs(t1 - t0) < .08) return;
            t0 = t1;
            slipped = 0;
            rowSince = T;
            if (course.Plain(clip) || Goes(T)) { if (clip != null) Later(); }
        }

        // ------------------------------------------------------------------ on a rope

        // Is the piece's rope the one the hands would take now (RagdollPawn.TryTakeRope: the nearest)? The rope before the
        // banquet's last one swings as far as there, and eight of 45 took that and were carried back (12-24). mine: how far
        // the hands are from it.
        bool Ours(RagdollPawn pawn, double T, out float mine)
        {
            var hands = hips + Vector3.up * WayMap.RopeHang + Flat(pawn.Facing).normalized * WayMap.RopeBack;
            mine = ride.Rope.Distance(hands, T, out _);
            foreach (var o in RopeLine.All)
                if (o != null && o != ride.Rope && o.isActiveAndEnabled && o.Distance(hands, T, out _) < mine) return false;
            return true;
        }

        // The button held as the rope comes, hanging still from it (a key would climb it), off it at the look the person let
        // go at; from there a flight like any other. True: nothing else steers now.
        bool Hang(ref PawnInput input, RagdollPawn pawn, double T, ref bool dived, ref bool jumped)
        {
            // (off a rope the look goes back to the leap's own till it lands: not that same rope again)
            if (!hanging && (ride == null || ride.Off <= row)) ride = course.RideAfter(clip, leaping ? Mathf.Max(row, (int)leapRow) : row);
            if (ride == null) return false;
            if (pawn.OnRope)
            {
                if (!hanging)
                {
                    hanging = true;
                    leaping = false;
                    double take = RouteCourse.TakeAt(ride, T);
                    offAt = take + (ride.Off - ride.On) * Step;
                    if (offAt < T + .25) offAt += ride.Cycle;
                    world.Line("route_rope")?.S("bot", name).S("what", "take").I("piece", clip.Index).B("planned", pawn.HeldRope == ride.Rope).F("late", (float)(T - take), "0.##")
                         .F("s", pawn.RopeDown, "0.##").F("s_plan", ride.S, "0.##").V("pos", hips - course.Origin).End();
                }
                t0 = offAt - ride.Off * Step;
                row = Mathf.Clamp(Mathf.FloorToInt((float)((T - t0) / Step)), ride.On, ride.Off - 1);
                rowWas = -1;
                rowSince = T;
                asideSince = -1;
                carry = Flat(pawn.HeldRope.PointVelocity(pawn.RopeDown + WayMap.RopeHang, T));
                Intent = "밧줄 타기";
                input.move = Vector3.zero;
                input.aim = Way(clip, ride.On);
                input.grab = T < offAt || ride.Jump;
                // (up or down to where the person's hands were: half a metre lower the flight off it ends short)
                float low = pawn.RopeDown - ride.S;
                if (T < offAt - .1 && pawn.HeldRope == ride.Rope && (low > .12f && pawn.Stamina > .15f || low < -.25f)) input.move = input.aim * Mathf.Sign(low);
                if (T >= offAt && ride.Jump) { input.jump = true; jumped = true; }
                return true;
            }
            if (hanging)
            {
                int a = 0;
                while (a + 1 < clip.Acts.Length && clip.Acts[a + 1].Row < ride.Off && clip.Acts[a + 1].What != Do.AirDive) a++;
                hanging = false;
                leaping = true;
                sails = false;
                dove = false;
                leapAct = a;
                leapAt = T;
                leapRow = ride.Off;
                row = clip.Acts[a].Row;
                act = Mathf.Max(a + 1, ActAfter(ride.Off));
                t0 = T - ride.Off * Step;
                world.Line("route_rope")?.S("bot", name).S("what", "off").I("piece", clip.Index).F("early", (float)(offAt - T), "0.##").V("vel", vel).V("pos", hips - course.Origin).End();
                ride = null;
                Later();
                return Air(ref input, pawn, T, 0, ref dived, ref jumped);
            }
            double until = RouteCourse.TakeAt(ride, t0 + ride.On * Step) - T;
            if (until < -.5)
            {
                Misses++;
                world.Line("route_rope")?.S("bot", name).S("what", "miss").I("piece", clip.Index).F("off", Flat(course.At(clip, ride.On, t0) - hips).magnitude, "0.##").V("pos", hips - course.Origin).End();
                Drop("no_rope");
                return true;
            }
            // (in the air it is taken whenever it comes by: .7 s ahead of the beat it passed 0.12 m from the hands and was let go
            // by, all eight times on one of the banquet's, 12-24 - it hangs that much longer then)
            input.grab = !pawn.Grabbing && Ours(pawn, T, out float near) && (until < .3 || leaping && near < .7f);
            return false;
        }

        // ------------------------------------------------------------------ the body

        // An own speed over what it stands on (m/s, the world's directions).
        void Move(ref PawnInput input, Vector3 own, bool sprint)
        {
            own.y = 0f;
            float s = own.magnitude;
            if (sparing ? breath > spareTill : breath < spareAt) sparing = !sparing;
            input.sprint = sprint && s > WayMap.RunTop + .1f && !exhausted && !idly && !(sparing && Spares());
            float top = input.sprint ? WayMap.SprintTop : WayMap.RunTop;
            input.move = s > .05f ? own / Mathf.Max(top, s) : Vector3.zero;
            if (s > .05f) input.aim = own / s;
        }

        // People run till their breath is nearly gone, get some of it back at a run and go on by dives meanwhile (RoutePilot.Hops.cs);
        // whoever is new to it runs himself out of it, and then cannot sprint at all till a third is back. Bots held the key from the
        // start till nothing was left and spent 18 to 25 % of their time on foot out of breath, people 5 to 10 (12-25); before that,
        // on plain ground, they went without it from half their breath on and looked as if they did not know the key (the user, 12-25:
        // "길을 갈 땐 달리기를 안 쓰는 것 같아"). Never in the last steps before a leap.
        const int SpareRows = 12;
        float spareAt, spareTill;                     // its breath from which it spares it, and till when
        bool sparing;

        bool Spares() => clip != null && ground && !leaping && !hanging && !Engaged && (owning ? ownDo == OwnDo.On : course.Plain(clip) && clip.R[row].Kind == On.Ground
            && (act >= clip.Acts.Length || clip.Acts[act].Row - row >= SpareRows));

        // Nobody waits pressed against somebody else: bodies packed at a wall's foot are thrown about by the physics itself (110 of
        // the 234 knock-downs of a match in the kitchen, 26 at the foot of the rampart's ladders, all of them standing still,
        // 12-24). Whoever is nearer to a place has it, the next one stands an arm's length off.
        const float Elbow = .95f;

        Vector3 Spaced(Vector3 want)
        {
            var me = Me;
            want = StandBack(want, now);
            if (Flat(hips - want).magnitude > 2.5f) return want;
            for (int pass = 0; pass < 2; pass++)
            {
                float mine = Flat(hips - want).magnitude, by = Elbow;
                Vector3 at = default;
                foreach (var b in world.Bots)
                {
                    if (b == me || b.Pawn == null || b.Pawn.Hips == null) continue;
                    var q = b.Pawn.Hips.position - want;
                    if (Mathf.Abs(q.y) > 1.2f) continue;
                    float d = Mathf.Sqrt(q.x * q.x + q.z * q.z);
                    if (d >= by || d > mine - .05f) continue;
                    by = d;
                    at = b.Pawn.Hips.position;
                }
                if (by >= Elbow) return want;
                var away = Flat(hips - at);
                if (away.sqrMagnitude < .01f) away = new Vector3(Mathf.Sin(seed), 0f, Mathf.Cos(seed));
                at += away.normalized * Elbow;
                at.y = want.y;
                if (!course.Broad(at)) return want;
                want = at;
            }
            return want;
        }

        // ------------------------------------------------------------------ what next

        // (Extra: what the pieces so far cost over their time; Breath: what is left of it at the end)
        struct Node { public Clip C; public int From, Up, Deep; public double T0; public float F, Extra, Breath; public bool Done, No; }
        struct Cand { public Clip C; public int From; public float Link; }
        // How a piece was looked at in this search already: its starts from..to, the first that goes (NaN: none).
        struct Seen { public double From, To, At; }
        readonly List<Node> nodes = new List<Node>();
        readonly List<Cand> cands = new List<Cand>();
        readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();
        readonly Dictionary<int, RouteCourse.Spot> spots = new Dictionary<int, RouteCourse.Spot>();
        bool searching;
        Clip rootClip;                                // from this piece's end (null: from where it stands)
        double rootAt, searchFrom, nextThink, tryAt, tryTo, tryFrom, holdTo;
        float rootGo;                                 // s left to go where the search starts
        int open, cand;                               // the node being gone on from (-1: the next best is taken), its candidate
        readonly List<Leg> plan = new List<Leg>();    // the way that was found, while its waits are looked at (Settle)
        int settling = -1;                            // the leg looked at now (-1: no way is found yet)
        double settleAt;                              // the start of it that is asked next (NaN: none yet)
        float rootHold;                               // s it can stand where the search starts
        float rootBreath;                             // the breath it has there
        int halt;                                     // the best place to stop at that does not stay clear for long (-1: none)
        float haltF;
        int haltNodes;
        float tryExtra;                               // what the candidate costs over its time (Expand)
        bool tryTimed;                                // something moves over the steps to it

        void Think(double T)
        {
            if (!searching)
            {
                if (T < nextThink) return;
                if (clip != null)
                {
                    if (legs.Count > 0 && !Ahead(T) || clip.Goal || leaping && !dove && clip.R.Length - 1 - row > 40) return;
                    From(clip, t0 + (clip.R.Length - 1) * Step, T);
                }
                else if (stood != null) From(stood, T + .03, T);
                else if (!ground || !Ride(T) && !JoinNear(T))
                {
                    if (ground && T > farLook) farLook = T + 1.5;
                    nextThink = T + .4;
                    return;
                }
            }
            long spent = RouteCourse.Looks, own = (long)(Own * RouteCourse.FrameShare);
            for (int i = 0; i < 2000 && searching && RouteCourse.Room() && RouteCourse.Looks - spent < own; i++)
                if (settling >= 0) Settle(T); else Expand(T);
            if (searching && T - searchFrom > 4.0)
            {
                if (plan.Count == 0 && halt >= 0) Found(halt, T);
                else if (plan.Count == 0 && Partly(out int far)) Found(far, T);
                if (searching) { if (plan.Count > 0) End(T); else Failed(T); }
            }
        }

        // It is further along than was reckoned when what comes next was chosen, and would stand there till that begins: it is
        // chosen anew. (A bot that was a second and a half quicker by its dives waited that second and a half at the next thing that
        // moves, 12-25: 15 to 19 s a match.)
        const float AheadBy = .35f, AheadWait = .5f;  // s that it is ahead by, and would wait
        const double AheadLook = .7;
        double aheadLook;

        bool Ahead(double T)
        {
            if (T < aheadLook || !going) return false;
            aheadLook = T + .15;
            double end = t0 + (clip.R.Length - 1) * Step;
            var c = clip;
            foreach (var l in legs)
            {
                if (l.From != 0) return false;
                double start = end + c.LinkTo(l.C);
                if (!course.AnyTime(c, l.C))
                {
                    if (l.After - end < AheadBy || l.T0 - start < AheadWait) return false;
                    aheadLook = T + AheadLook;
                    return true;
                }
                end = start + l.C.Seconds;
                c = l.C;
            }
            return false;
        }

        void From(Clip c, double end, double T)
        {
            Begin(T);
            rootClip = c;
            rootAt = end;
            rootGo = course.ToGo(c);
            // (the rest of the piece it is on is run at a sprint; standing it gets breath back)
            rootBreath = clip != null ? Mathf.Max(0f, breath - c.Effort * Mathf.Clamp01((float)(end - T) / Mathf.Max(.1f, c.Seconds))) : breath;
            nodes.Add(new Node { C = c, From = 0, T0 = end - (c.R.Length - 1) * Step, Up = -1, Breath = rootBreath });
        }

        void Begin(double T)
        {
            Plans++;
            searching = true;
            searchFrom = T;
            whys?.Clear();
            rootClip = null;
            rootGo = 0f;
            nodes.Clear();
            cands.Clear();
            seen.Clear();
            plan.Clear();
            settling = -1;
            open = -1;
            cand = 0;
            tryAt = double.NaN;
            halt = -1;
            rootBreath = breath;
        }

        // -botRouteWhy: what kept how many starts of which piece from going in this search.
        // (and from when to when, in seconds from then on)
        readonly Dictionary<string, (int N, float From, float To)> whys = RouteCourse.Explain ? new Dictionary<string, (int, float, float)>() : null;

        void Barred(Clip c, string why)
        {
            string key = c.Index + " " + why;
            float at = double.IsNaN(tryAt) ? 0f : (float)(tryAt - searchFrom);
            if (whys.TryGetValue(key, out var w)) whys[key] = (w.N + 1, Mathf.Min(w.From, at), Mathf.Max(w.To, at));
            else whys[key] = (1, at, at);
        }

        // The chain that came furthest, each piece with the second it would have set off at.
        string Furthest()
        {
            int k = -1;
            for (int i = rootClip != null ? 1 : 0; i < nodes.Count; i++) if (k < 0 || course.ToGo(nodes[i].C) < course.ToGo(nodes[k].C)) k = i;
            var s = "";
            for (int i = k; i >= 0 && !(i == 0 && rootClip != null); i = nodes[i].Up) s = nodes[i].C.Index + "@" + (nodes[i].T0 - searchFrom).ToString("0.#") + (s.Length > 0 ? " " : "") + s;
            return s;
        }

        string Whys()
        {
            var l = new List<KeyValuePair<string, (int N, float From, float To)>>(whys);
            l.Sort((a, b) => b.Value.N.CompareTo(a.Value.N));
            var s = "";
            for (int i = 0; i < l.Count && i < 16; i++) s += (i > 0 ? "; " : "") + l[i].Key + " x" + l[i].Value.N + " " + l[i].Value.From.ToString("0.#") + ".." + l[i].Value.To.ToString("0.#");
            return s;
        }

        double farLook;                               // when it looks further off for a piece to join again

        // On a part that moves, and pieces go on from where it is on it: those first. Nobody walks to the others from there, and
        // the way on opens with the part's own time - bots knocked over on the rampart's siege towers looked at the walk beside
        // the dock, as high as the tower's floor, found no way to it, and stood there 90 s led by nobody (12-24).
        const double RideFor = 45.0;                  // s it stays on such a part though nothing goes on
        bool riding;
        double ashore = -1;                           // till when it looks at the still floor round it all the same

        bool Ride(double T)
        {
            course.Aboard(hips, T, 1.6f, spots);
            if (spots.Count == 0) course.Aboard(hips, T, 4f, spots);
            riding = spots.Count > 0;
            return riding && T >= ashore && Join(T, 0f);
        }

        // How far round it looks for one to get on to: a stride or two first; where nothing there leads on, as far as a search sees
        // ahead, further. (Beside the carriage yard's cranes a bot stood 42 s before the one piece near it, on to a pallet that never
        // hung there as that person had it; eight metres off the others went up the stacks, 12-25.)
        static readonly float[] JoinReach = { 3f, 8f, 20f };
        int looksRound, joinedAt;
        bool deadEnd;                                 // nothing goes on from the piece it stands at the end of, as far as it sees ahead

        bool JoinNear(double T)
        {
            for (int i = 0; i < JoinReach.Length; i++)
            {
                int k = (looksRound + i) % JoinReach.Length;
                if (k == 2 && T <= farLook || !Join(T, JoinReach[k])) continue;
                joinedAt = k;
                return true;
            }
            return false;
        }

        // The pieces that can be got on to from where it stands (reach 0: those Ride found).
        bool Join(double T, float reach)
        {
            bool aboard = reach <= 0f;
            if (!aboard) course.Round(hips, reach, spots);
            if (spots.Count == 0) return false;
            var order = new List<(float f, Cand c)>();
            foreach (var s in spots.Values)
            {
                var c = course.Book.Clips[s.Clip];
                float d = Flat(course.Place(c, s.Row, T) - hips).magnitude, left = (c.R.Length - 1 - s.Row) * Step + course.ToGo(c);
                if (left < 9000f && (beyond < 0f || left < beyond)) order.Add((d / 2.6f + left + Like(c), new Cand { C = c, From = s.Row, Link = d / 2.6f + .1f }));
            }
            if (order.Count == 0) return false;
            order.Sort((a, b) => a.f.CompareTo(b.f));
            // (thrown back to where no piece is near: the first few it can walk to over there)
            int most = reach > 10f ? 8 : 30;
            Begin(T);
            rootAt = T;
            rootGo = float.MaxValue;
            int asked = 0, rounds = 0;
            for (int pass = 0; pass < 2 && cands.Count == 0; pass++)
                foreach (var o in order)
                {
                    if (cands.Count >= 10 || ++asked > (pass + 1) * most) break;
                    var at = course.Place(o.c.C, o.c.From, T);
                    float d = Flat(at - hips).magnitude;
                    var c = o.c;
                    if (aboard && d > .7f && course.Gap(hips, at) > .55f)
                    {
                        // (across a hole in it: only by the way round)
                        if (++rounds > 3) continue;
                        c.Link = RoundTakes(at, T);
                        if (c.Link < 0f) continue;
                    }
                    // (one with something over the way there only when there is no other: standing here is no better)
                    else if (d > (aboard ? 1.6f : .5f) && (!(aboard || riding ? course.Decked(hips, at) : course.Walk(hips, at)) || !aboard && pass == 0 && !course.WayClear(hips, at, T))) continue;
                    cands.Add(c);
                    rootGo = Mathf.Min(rootGo, (o.c.C.R.Length - 1 - o.c.From) * Step + course.ToGo(o.c.C));
                }
            if (cands.Count == 0) { searching = false; return false; }
            Joins++;
            open = -2;                                // (the candidates are these, not a piece's next ones)
            holdTo = T + 8.0;
            return true;
        }

        // Its liking of a piece: the same every time, so two bots at one place do not go one way.
        float Like(Clip c)
        {
            bad.TryGetValue(c.Index, out float went);
            unchecked
            {
                uint h = (uint)(seed * 73856093) ^ (uint)(c.Index * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xffff) / 65535f * liking + went * .5f + course.More(c) + course.Guesses(c);
            }
        }

        const float BreathBack = .25f;                // part of a full breath it gets back a second, standing or at a run

        // One step of the search: the best way so far is ended or gone on from, or one start of one piece is asked for.
        void Expand(double T)
        {
            if (open == -1)
            {
                int best = -1;
                for (int i = 0; i < nodes.Count; i++) if (!nodes[i].Done && (best < 0 || nodes[i].F < nodes[best].F)) best = i;
                if (best < 0) { if (halt >= 0) Found(halt, T); else if ((nodes.Count > Most || Aboard) && Partly(out best)) Found(best, T); else Failed(T); return; }
                var n = nodes[best];
                if (halt >= 0 && (n.F >= haltF || nodes.Count > haltNodes + HaltMore || T - searchFrom > 1.5)) { Found(halt, T); return; }
                n.Done = true;
                nodes[best] = n;
                int last = n.C.R.Length - 1;
                double end = n.T0 + last * Step;
                bool root = best == 0 && rootClip != null;
                bool still = n.C.R[last].Kind == On.Ground;
                // A place to stop at is an end only if it is further on: pieces that only change places on one landing are
                // quicker than any boat, and bots went round on them for ever instead of waiting for it (12-23).
                if (!root && n.C.Goal) { Found(best, T); return; }
                if (!root && still && course.ToGo(n.C) <= rootGo - Mathf.Min(1.2f, rootGo * .6f))
                {
                    // One where something comes by soon is an end only if nothing better is near in time: bots went from place to
                    // place on the clock tower's beams till the bell rang, and there they were (12-24).
                    float calm = course.ClearAt(n.C, last, end, Calm);
                    if (calm >= Calm - .01f) { Found(best, T); return; }
                    if (calm >= 1.5f && (halt < 0 || n.F + Risk * (1f - calm / Calm) < haltF))
                    {
                        if (halt < 0) haltNodes = nodes.Count;
                        halt = best;
                        haltF = n.F + Risk * (1f - calm / Calm);
                    }
                }
                if (n.Deep >= 9 || nodes.Count > Most) return;
                cands.Clear();
                for (int i = 0; i < n.C.Next.Length; i++) cands.Add(new Cand { C = course.Book.Clips[n.C.Next[i]], Link = n.C.Link[i] });
                open = best;
                cand = 0;
                tryAt = double.NaN;
                float most = still ? patient ? LongStill : WaitStill : patient ? LongMoving : WaitMoving;
                float hold = course.ClearAt(n.C, last, end, most);
                if (root && still && hold < most - .5f && stood == n.C)
                {
                    // (something comes over this place: it waits a step aside, where nothing does)
                    if (!Berthed || berthClear < end + 3.0) { course.Berth(n.C, end, most, seed, Me, hips, out berth, out float s); berthOf = n.C; berthClear = end + s; }
                    hold = Mathf.Max(hold, (float)(berthClear - end));
                }
                holdTo = end + Mathf.Max(.1f, hold - .2f);
                if (root) rootHold = (float)(holdTo - end);
                return;
            }
            if (cand >= cands.Count) { open = -1; if (nodes.Count == 0) Failed(T); return; }
            var c = cands[cand];
            if (double.IsNaN(tryAt))
            {
                if (course.Out(c.C) || course.ToGo(c.C) > 9000f || open >= 0 && !course.Over(nodes[open].C, c.C)) { if (whys != null) Barred(c.C, "no floor to it"); cand++; return; }
                double from = open >= 0 ? nodes[open].T0 + (nodes[open].C.R.Length - 1) * Step : rootAt;
                float link = c.Link;
                tryExtra = 0f;
                tryTimed = c.From == 0 && open >= 0 && course.Crossed(nodes[open].C, c.C);
                if (c.From == 0 && open >= 0 && !(open == 0 && rootClip == stood && clip == null)) tryExtra = RouteCourse.Turning(nodes[open].C, c.C);
                if (c.From == 0)
                {
                    // (come into at a run: with the speed it has at the end of the way before, or a run-up of its own)
                    bool stands = open < 0 || open == 0 && rootClip != null && rootClip == stood && clip == null;
                    var with = stands ? Vector3.zero : RouteCourse.Ends(nodes[open].C);
                    if (!RunsInto(c.C, with))
                    {
                        if (course.RunRoom(c.C, T)) link += RunUpTime;
                        // (its first jump comes short, half the time - from a stand on a star's petal every time, 12-24)
                        else tryExtra += 2f + 2f * Mathf.Max(0f, course.Into(c.C) - 1.2f - Mathf.Max(0f, Vector3.Dot(with, RouteCourse.Starts(c.C))));
                    }
                }
                else if (c.C.R[c.From].Kind == On.Mover)
                {
                    // (got on to in the middle of it, where it stands: the same. On still floor such looks are none to get on to)
                    float into = RouteCourse.Into(c.C, c.From);
                    var way = into > 1f ? Way(c.C, c.From) : Vector3.zero;
                    if (into > 1f && Vector3.Dot(Flat(vel) - course.Carries(c.C, c.From, T), way) < into - .8f)
                    {
                        if (course.RunBack(c.C, c.From, T, way, into) > 0f) link += RunUpTime;
                        else tryExtra += 2f + 2f * (into - 1f);
                    }
                }
                // (not before it has the breath for the wall it goes up: 0.8 s till it comes back, then a quarter of it a second)
                float have = open >= 0 ? nodes[open].Breath : rootBreath;
                float need = Needs(c.C);
                if (need > have + .03f && c.From == 0) link = Mathf.Max(link, .8f + (need - have) / BreathBack);
                tryAt = Math.Max(from + link, T + .02);
                if (tryTimed || !course.Plain(c.C)) tryAt = Math.Ceiling(tryAt / RouteCourse.Tick - .3) * RouteCourse.Tick;
                tryTo = Math.Max(holdTo, tryAt);
                if (open < 0) { float wait = patient ? LongMoving : course.GoesUp(c.C) ? 14f : 8f; tryTo = tryAt + Mathf.Max(.1f, course.ClearAt(c.C, c.From, tryAt, wait) - .2f); }
                // (what crosses the steps there is another matter from every piece before; that it went, and when, is not. Asked
                // again each time, pieces over one landing opened each other round and round till the search was full, 12-24)
                if (c.From == 0 && seen.TryGetValue(c.C.Index, out var was) && (!tryTimed || !double.IsNaN(was.At)))
                {
                    // gone along from another way already: again only for an earlier start, or one further on than was asked
                    bool goesThere = !double.IsNaN(was.At);
                    if (goesThere && (was.At <= tryAt + .05 || tryAt >= was.From - .05)) { cand++; tryAt = double.NaN; return; }
                    if (goesThere) tryTo = Math.Min(tryTo, was.From - .05);
                    else if (tryAt >= was.From - .05) tryAt = Math.Max(tryAt, was.To + RouteCourse.Tick);
                    if (tryAt > tryTo) { cand++; tryAt = double.NaN; return; }
                }
                tryFrom = tryAt;
            }
            double t = tryAt - c.From * Step;
            bool goes = c.From == 0 ? course.Open(c.C, t) : course.Still(c.C, c.From, t);
            if (whys != null && !goes) Barred(c.C, course.Why);
            // (nor does it wait for a moment on plain level floor: there it goes in a time of its own)
            float late = 0f;
            if (!goes && tryAt - tryFrom > OwnWait - .01 && OwnOnto(c.C, c.From)) { goes = true; late = OwnWait; }
            if (goes && tryTimed)
            {
                goes = course.WayClear(nodes[open].C, c.C, nodes[open].T0 + (nodes[open].C.R.Length - 1) * Step, tryAt);
                if (whys != null && !goes) Barred(c.C, "something over the steps to it");
            }
            float crowd = goes ? course.Crowd(c.C, t, this) : 0f;
            if (whys != null && crowd > 0f) Barred(c.C, "another bot");
            if (goes && (crowd <= 0f || course.Plain(c.C) && !course.GoesUp(c.C)))
            {
                int deep = open >= 0 ? nodes[open].Deep + 1 : 1;
                float extra = (open >= 0 ? nodes[open].Extra : 0f) + Like(c.C) + crowd * 2f + tryExtra + late;
                if (tryAt - T < 5.0) extra += course.LineAt(c.C, this, T);
                float rest = (float)(tryAt - (open >= 0 ? nodes[open].T0 + (nodes[open].C.R.Length - 1) * Step : T)) - .8f;
                nodes.Add(new Node
                {
                    C = c.C, From = c.From, T0 = t, Up = open, Deep = deep, Extra = extra,
                    Breath = Mathf.Clamp01(Mathf.Min(1f, (open >= 0 ? nodes[open].Breath : rootBreath) + Mathf.Max(0f, rest) * BreathBack) - c.C.Effort),
                    F = (float)(tryAt - rootAt) + (c.C.R.Length - 1 - c.From) * Step + course.ToGo(c.C) + extra,
                });
                Asked(c, tryAt, tryAt);
                return;
            }
            tryAt += RouteCourse.Tick;
            if (tryAt > tryTo) Asked(c, tryTo, double.NaN);
        }

        const int Most = 160;                         // ways looked at in one search
        const float Calm = 6f, Risk = 11f;            // s a place to stop at should stay clear; s it costs if it does not at all
        const int HaltMore = 60;                      // ways more that are looked at once there is one to stop at

        // It is on a part that moves (where the search starts).
        bool Aboard => rootClip != null ? rootClip.R[rootClip.R.Length - 1].Kind == On.Mover : riding;

        // The search is full and none gets as far as it should: the best of them that gets on at all and ends where it can stand
        // (for one on a part that moves, further on on such a part: up the siege tower's ladders, whenever its bridge comes down;
        // for one that waits for such a part, on it at its next call. The quay of those towers has eighty ways from one place of
        // it to another, and with them the search was full before it had gone a step on from the tower's floor, 12-24)
        bool Partly(out int best)
        {
            best = -1;
            for (int tries = 0; tries < 12; tries++)
            {
                int k = -1;
                for (int i = rootClip != null ? 1 : 0; i < nodes.Count; i++)
                {
                    var kind = nodes[i].C.R[nodes[i].C.R.Length - 1].Kind;
                    if (!nodes[i].No && (kind == On.Ground || kind == On.Mover) && course.ToGo(nodes[i].C) < rootGo - .3f
                        && (k < 0 || course.ToGo(nodes[i].C) < course.ToGo(nodes[k].C))) k = i;
                }
                if (k < 0) return false;
                var n = nodes[k];
                int last = n.C.R.Length - 1;
                if (course.ClearAt(n.C, last, n.T0 + last * Step, 1.5f) >= 1.5f) { best = k; return true; }
                n.No = true;
                nodes[k] = n;
            }
            return false;
        }

        // One candidate is done with: starts up to `to` asked, `at` goes.
        void Asked(in Cand c, double to, double at)
        {
            if (c.From == 0 && (!tryTimed || !double.IsNaN(at)))
            {
                bool had = seen.TryGetValue(c.C.Index, out var was);
                if (!had || !double.IsNaN(at)) was = new Seen { From = had ? Math.Min(was.From, tryFrom) : tryFrom, To = to, At = at };
                else { was.From = Math.Min(was.From, tryFrom); was.To = Math.Max(was.To, to); }
                seen[c.C.Index] = was;
            }
            cand++;
            tryAt = double.NaN;
        }

        void Failed(double T)
        {
            searching = false;
            Fails++;
            if (clip != null && legs.Count > 0) return;   // (nothing sooner than what it goes on by already)
            nextThink = T + .3 + .2 * rng.NextDouble();
            if (stood != null && rootClip == stood && !patient && course.ToGo(stood) < 9000f) { patient = true; nextThink = T + .05; }
            // (not one start of what follows this piece is to be had in all the time it sees ahead: no use to stand at its end, and
            // whoever comes after need not go there. A person had got on to the carriage yard's pallet by the edge of a foot; two bots
            // a match ran to where that one had started and stood there for 7 to 40 s, 12-25)
            else if (stood != null && rootClip == stood && nodes.Count <= 1 && !deadEnd)
            {
                deadEnd = true;
                foreach (var c in cands) course.Went(c.C, 9f);
                world.Line("route_dead")?.S("bot", name).I("piece", stood.Index).I("of", cands.Count).V("pos", hips - course.Origin).S("whys", whys != null ? Whys() : "").End();
            }
            // (thrown off its piece on something that carries it to and fro: five bots rode the rampart's siege towers for minutes,
            // the way out of them open only when a tower docks, further off than a bot looks at first, 12-24)
            else if (stood == null && rootClip == null && clip == null && !patient) { patient = true; nextThink = T + .05; }
            else if (rootClip == null && riding) ashore = T + 1.0;
            else if (rootClip == null && clip == null) looksRound = (joinedAt + 1) % JoinReach.Length;
            // (no way on from here at all in this match: whatever is near)
            if (stood != null && rootClip == stood && course.ToGo(stood) > 9000f && !stood.Goal) stood = null;
            if (T < nextLine) return;
            nextLine = T + 4.0;
            world.Line("route_none")?.S("bot", name).I("from", rootClip != null ? rootClip.Index : -1).I("nodes", nodes.Count).I("near", spots.Count)
                 .F("secs", (float)(T - searchFrom), "0.##").V("pos", hips - course.Origin).S("far", whys != null ? Furthest() : "").S("whys", whys != null ? Whys() : "").End();
        }

        void Found(int win, double T)
        {
            plan.Clear();
            for (int i = win; i >= 0 && !(i == 0 && rootClip != null); i = nodes[i].Up)
                plan.Insert(0, new Leg { C = nodes[i].C, From = nodes[i].From, T0 = nodes[i].T0, After = nodes[i].Up >= 0 ? nodes[nodes[i].Up].T0 + (nodes[nodes[i].Up].C.R.Length - 1) * Step : searchFrom });
            settling = plan.Count - 2;
            settleAt = double.NaN;
            if (settling < 0) End(T);
        }

        // The search has every piece start as early as it can and wait where it ends. A wait on a part that moves is better had
        // on the still floor before it: twelve bots on one ring of the observatory pushed each other off it (12-23). From the
        // last leg back, each that ends on such a part starts as late as the next one lets it. One start is asked a call.
        void Settle(double T)
        {
            var l = plan[settling];
            int last = l.C.R.Length - 1;
            double was = l.T0 + l.From * Step;
            if (double.IsNaN(settleAt))
            {
                double most = plan[settling + 1].T0 - l.C.LinkTo(plan[settling + 1].C) - .25 - last * Step;
                bool ground = l.C.R[l.From].Kind == On.Ground;
                if (l.C.R[last].Kind != On.Mover || settling == 0 && (rootClip == null || !ground)) most = l.T0;
                else if (settling == 0) most = Math.Min(most, rootAt + rootHold);
                else if (ground && most > l.T0 + .05)
                {
                    var before = plan[settling - 1];
                    double end = before.T0 + (before.C.R.Length - 1) * Step;
                    most = Math.Min(most, end + course.ClearAt(before.C, before.C.R.Length - 1, end, WaitStill) - .2);
                }
                settleAt = Math.Floor(most / RouteCourse.Tick) * RouteCourse.Tick;
            }
            if (settleAt > l.T0 + .05)
            {
                if (!course.Open(l.C, settleAt) || course.Crowd(l.C, settleAt, this) > 0f) { settleAt -= RouteCourse.Tick; return; }
                l.T0 = settleAt;
                plan[settling] = l;
                Settled += (float)(l.T0 + l.From * Step - was);
            }
            settleAt = double.NaN;
            if (--settling < 0) End(T);
        }

        void End(double T)
        {
            searching = false;
            settling = -1;
            legs.Clear();
            legs.AddRange(plan);
            plan.Clear();
            if (legs.Count == 0) return;
            if (clip != null) return;
            var l = legs[0];
            legs.RemoveAt(0);
            Take(l, T);
        }

        // Seconds to the section's end by the pieces (-1: on none).
        public float ToEnd => clip != null ? course.ToGo(clip) + (clip.R.Length - 1 - row) * Step : stood != null ? course.ToGo(stood) : -1f;

        public void Summary(BotPlayLog line) =>
            line.I("rt_pieces", Pieces).I("rt_leaps", Leaps).I("rt_dives", Dives).I("rt_misses", Misses).I("rt_drops", Drops).I("rt_joins", Joins)
                .I("rt_dodges", Dodges).I("rt_halts", Halts).I("rt_walls", Walls).I("rt_walls_up", WallsDone).I("rt_doors", Doors).I("rt_slips", Slips).I("rt_wriggles", Wriggles).I("rt_closed", Closed).I("rt_plans", Plans).I("rt_fails", Fails).F("rt_wait_s", WaitSeconds, "0.#").F("rt_lost_s", LostSeconds, "0.#").F("rt_settled_s", Settled, "0.#");
    }
}
