using System;
using System.Collections.Generic;
using System.Diagnostics;
using ChessFight.RagdollLab;
using UnityEngine;
using Hop = ChessFight.BotPlay.WayMap.Hop;
using Deck = ChessFight.BotPlay.WayMap.Deck;

namespace ChessFight.BotPlay
{
    // One smart bot on the way planner (-botWay, Tools/BotPlay/PLANNER_SPEC.md). On the floor it follows its plan (WayMap.Search):
    // where to be when, waits included; on a platform it looks up the next change in the timetable. A change - onto a platform,
    // off one, over a gap - is one thing whatever it leaves and wherever it goes (Leap): stand ready behind the take-off, run at
    // it in time, jump from its edge, steer in the air to where the landing spot will be, stop there, look again.
    public sealed partial class WayPilot
    {
        // One change under way. Take and Land are in their platform's own frame (the floor's: the world).
        public sealed class Leap
        {
            public Deck From, To;
            public Vector3 Take, Land;
            public int NodeA = -1, NodeB = -1, Link = -1;
            public short FromId = -1, ToId = -1;
            public byte How, Hand;   // Hand: by the hands (WayMap.HandRide, HandPush), 0 not
            public WayMap.RopeWay Rope;   // by a swinging rope
            public bool Leaps;            // a climb taken by a jump across a gap
            public bool Spring;           // a throw by a spring as it fires (stood on it till then)
            public bool Timed, Drop, Over, Running, Jumped, Dive, Dove, Throw, Climb, Must;   // Must: no giving it up (off a sinking deck)
            public double At, JumpedAt, Since, LandAt;      // when it means to leave the ground, when it did
            public float Air = .69f, Need, Noise;
            public Vector3 Carry, TookOff;
            public string Why = "";

            public Vector3 TakeAt(double t) => From != null ? From.At(Take, t) : Take;
            public Vector3 LandingAt(double t) => To != null ? To.At(Land, t) : Land;
        }

        readonly BotWorld world;
        readonly BotPersona persona;
        readonly int seedOf;
        readonly BotEyes eyes;
        readonly WayWorld way;
        readonly string name;
        readonly int team;
        readonly System.Random rng;
        readonly Func<Hop, long, float> price;
        public readonly float Reaction, Noise;

        WayMap map;
        int section = -1;
        readonly WayPlan plan = new WayPlan();
        double nextPlan, lastGround, settleUntil, blockedSince = -1, jumpReady, planMsAt;
        Leap leap;
        // where it stands
        Deck deck;
        int cell = -1, node = -1, lastNode = -1;
        Vector3 local, feet, hips, vel;
        Deck lastDeck;
        Vector3 restLocal;
        bool resting, sprinting = true, exhausted;
        float sprintStop = .35f, sprintBack = .8f;   // (its own, below)
        float fidgetRate, waitLeft;                  // (its own, below)
        double fidgetNext = -1;
        public int Fidgets;
        float stamina, top, stand;
        double now;

        public WayMap Map => map;
        public Deck OnDeck => deck;
        public int OnCell => cell;
        public Vector3 OnLocal => local;
        public Leap Going => leap;
        public bool Lost { get; private set; }
        public string LostWhy = "";
        public string Intent = "다음 구간으로";
        public int Plans, Leaps, Lands, Misses, Cancels, Boards, Dives, LostSteps;
        public double PlanMs;
        public float WaitSeconds;
        string lastKind = "";
        double nextLine;

        // Waiting for a platform or riding one: the runner's safety net holds its clock for it.
        public bool Queued => !Lost && (routed && prepared.Waiting || deck != null || (leap != null && leap.Timed && leap.To != null) || (plan.Ok && plan.Boards) || RopeQueued || HandQueued);   // (HandQueued: WayPilot.Robes.cs)

        // Look first (12-18 evening; JY's 15:20 game, a normal one: he stood 38 % of his stair hall and 30 % of his
        // observatory, the bots 4 and 7 %): the first time it comes to a jump, a ride or a rope of its way it stops short and
        // looks at it a moment - its persona's FirstLook (novice 2.5 s, average 1.5, good 0.8) x0.5-1.2 - then plans from
        // where it stands. Not where anything comes over it. -botWayNoLook: straight on.
        public static readonly bool NoLook = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoLook") >= 0;
        readonly float firstLook;
        readonly HashSet<long> looked = new HashSet<long>();
        double lookUntil = -1;
        Vector3 lookAt;
        public int Looks;
        public float LookSeconds;
        // Look again (12-19, mr1-4_b00: the three skill groups' section times were within 5 % of each other, novices faster
        // than average in 7 of 16 rooms; the people's goal is 15 % apart): at a jump, a ride or a rope it has looked at
        // before it stops again with its persona's LookAgain (novice .55, average .3, good .05; careful x1.3, rusher x.7),
        // doubled on the first one after a fall or a miss, for FirstLook x 0.5 - 1.2. One roll an approach, from a stream
        // of its own. -botWayNoRelook: off.
        public static readonly bool NoRelook = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoRelook") >= 0;
        readonly float lookAgain;
        readonly System.Random relookRng;
        bool shaken;
        long rolledKey;
        double rolledAt = -100;
        public int Relooks, ShakenLooks;
        public float RelookSeconds;
        // Its window margin (12-19 round 2): the persona's WindowMargin in steps added to the planner's Late (WayMap.LateAdd), one
        // step less once it has stood waiting longer than its Patience (people take a riskier window when tired of waiting).
        // -botWayNoMargin: off.
        public static readonly bool NoMargin = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoMargin") >= 0;
        readonly int lateAdd;
        readonly float patience;
        float waitRun;
        public int HurriedPlans, MarginPlans;
        // Fumbles (12-19 round 3, mr5: section times by skill 1399 / 1419 / 1389 s, falls 6.3 / 6.2 / 7.0 a bot - novice /
        // average / good; the window margin and the second looks moved neither): a timed go now and then goes badly wrong,
        // by the persona's Fumble (people's fumble line where -botPeople is on: new .25, practised .01) - late by 0.25 - 0.6 s
        // seven times in ten, else early by 0.15 - 0.3 s. Its own stream. -botWayNoFumble: off.
        public static readonly bool NoFumble = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoFumble") >= 0;
        readonly float fumble;
        readonly System.Random fumbleRng;
        public int Fumbles, TimedGoes;
        // Sprint spells (12-19 round 4, mr7: section times by skill 1541 / 1502 / 1502 s, novices fumbling 27 of 99 timed goes
        // with no more falls): on open floor it holds the sprint key in spells of 2 - 6 s, each one on with its persona's
        // SprintUse (novice .35, average .7, good 1); never in a leap's run-up, a ride or a deck. People sprint 19 - 24 % of a
        // run, the bots 33 - 41 %. -botWayNoSpells: off.
        public static readonly bool NoSpells = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoSpells") >= 0;
        readonly float sprintUse;
        readonly System.Random spellRng;
        bool spellOn = true;
        double spellUntil;
        public float SpellOffSeconds;
        // How hurried it is, 0 - 1 (PawnRushBotRunner.Mind.cs: frustration after falls, or catching up from last): a window one
        // step tighter over 0.5, and more fumbled timed goes. 0 without -botMind.
        public float MindHurry;
        // The pace the mind walks it at on open floor (PawnRushBotRunner.Mind.cs), so the plan's times are its own: r21-mr29 (the
        // mind without its body) 36 rescues against r21-mr26's 53 - a bot slowed under a plan made at full speed came late to
        // every timed window. 1 without -botMind.
        public float MindPace = 1f;
        public bool Waiting { get; private set; }
        int LateNow()
        {
            if (NoMargin) return 0;
            int add = lateAdd;
            if (waitRun > patience) { add--; HurriedPlans++; }
            // (the mind, -botMind: hurried by frustration, it takes a window one step tighter)
            if (MindHurry > .5f) { add--; HurriedPlans++; }
            if (add != 0) MarginPlans++;
            return add;
        }

        public WayPilot(BotWorld world, string name, int team, BotPersona p, int seed)
        {
            firstLook = p.FirstLook;
            lookAgain = NoRelook ? 0f : Mathf.Clamp01(p.LookAgain);
            relookRng = new System.Random(unchecked(seed * 2971 + 401));
            lateAdd = Mathf.Clamp((int)Math.Round(p.WindowMargin / WayMap.Dt, MidpointRounding.AwayFromZero), -2, 3);
            patience = Mathf.Max(.5f, p.Patience);
            fumbleRng = new System.Random(unchecked(seed * 4447 + 911));
            sprintUse = NoSpells ? 1f : Mathf.Clamp01(p.SprintUse <= 0f ? 1f : p.SprintUse);
            spellRng = new System.Random(unchecked(seed * 6007 + 271));
            this.world = world;
            this.name = name;
            this.team = team;
            persona = p;
            seedOf = seed;
            eyes = world.Eyes;
            way = world.Way;
            rng = new System.Random(unchecked(seed * 6131 + 77));
            float reaction = p.Reaction, noise = p.TimingNoise, fum = p.Fumble;
            var people = world.People;
            if (people != null)
            {
                float s = people.Skill(people.Start(p.Skill));
                reaction = people.Generic("reaction", s, reaction);
                noise = people.Generic("timing_noise", s, noise);
                fum = people.Generic("fumble", s, fum);
            }
            fumble = NoFumble ? 0f : Mathf.Clamp(fum, 0f, .3f);
            Reaction = Mathf.Clamp(reaction, .18f, .35f);
            Noise = Mathf.Clamp(noise, .03f, .2f);
            // its liking of the ground: how much it cares (0.4 - 1.3 more for a stretch it does not like) and how wide its lanes
            // are (3 - 8 m), its own from its seed. (12-18, seed 96441, the mean distance between two bots' paths in the stair
            // hall: none 0.84 m, 0.2 - 0.65: 0.97 m, three times that: 2.65 m but stuck 42 for 27)
            var tr = new System.Random(unchecked(seed * 7919 + 13));
            tasteSeed = tr.Next();
            tasteW = NoTaste ? 0f : (.4f + .9f * (float)tr.NextDouble()) * TasteScale;
            tasteCell = 3f + 5f * (float)tr.NextDouble();
            // its sprint rhythm: it lets go of the key at 10 - 40 % of its breath and takes it again 10 - 60 % higher (people in
            // JY's garden recording: 15 % and 25 %, gait_fit.txt; every way bot had 35 % and 80 %, all in step with each other)
            if (!NoRhythm)
            {
                sprintStop = .1f + .3f * (float)tr.NextDouble();
                sprintBack = Mathf.Min(.95f, sprintStop + .1f + .5f * (float)tr.NextDouble());
            }
            // and how restless it is in a wait: 3 in 10 stand still, the others jump on the spot 0.1 - 0.6 times a second (a way
            // bot waits about a tenth of a match, way_wait_s 63 s of 594, r1000 12-18)
            double still = tr.NextDouble(), rate = tr.NextDouble();
            fidgetRate = NoFidget || still < .3 ? 0f : .1f + .5f * (float)rate;
            price = Price;
            way.Pilots.Add(this);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public int Team => team;

        // ------------------------------------------------------------------ for the person layer (SmartBot.WaySocial)
        // (on prepared ways the pieces' pilot answers all of it: RoutePilot.Free.cs)

        // Where it stands, kept up while the person layer has the body (no plan made).
        public void Track(RagdollPawn pawn, double T)
        {
            if (routed && pawn != null && pawn.Hips != null) { prepared.Track(pawn, T); return; }
            if (map == null || pawn == null || pawn.Hips == null) return;
            now = T;
            hips = pawn.Hips.position;
            vel = pawn.Hips.linearVelocity;
            stand = pawn.standHeight;
            feet = hips - Vector3.up * stand;
            if (pawn.Grounded) { Locate(T); lastGround = T; }
        }

        // Its way is calm: on the map's floor, not jumping, riding, holding or roped, nothing timed in its plan, and nothing
        // coming over where it stands for 2 s.
        // (quiet false: the floor alone, no look at the dangers - the runner's mind, R1128)
        public bool Calm(double T, bool quiet = true)
        {
            if (routed) return prepared.AtEase(T, quiet);
            if (Lost || map == null || node < 0 || node >= map.N || deck != null || leap != null || holding || ropeOn != null || leapRunning || resting) return false;
            if (plan.Ok && plan.Boards) return false;
            return map.Edge[node] >= 1f && (!quiet || map.QuietAt(node, T, 1.5));
        }

        // In the middle of something its way times or holds: a deck, a leap, a hold, a rope, a rest, a boarding planned.
        // (why it is busy, for the travel dive's counters: 1 off the map, 2 on a deck, 3 a leap or its run-up, 4 holding or
        // on a rope, 5 resting, 6 going to a timed boarding; 0 not busy)
        public int BusyWhy => routed ? prepared.Tied(prepared.Now) : Lost || map == null || node < 0 ? 1 : deck != null ? 2 : leap != null || leapRunning ? 3
            : holding || ropeOn != null ? 4 : resting ? 5 : plan.Ok && plan.Boards ? 6 : 0;
        public bool Busy => routed ? prepared.Tied(prepared.Now) != 0 : Lost || map == null || node < 0 || deck != null || leap != null || holding || ropeOn != null || leapRunning
            || resting || (plan.Ok && plan.Boards);

        // Which way its plan goes from here: to the first walked node of it 3 m or more away (false: none, or a jump first).
        public bool Ahead(out Vector3 dir)
        {
            if (routed) return prepared.Ahead(out dir);
            dir = Vector3.zero;
            if (!plan.Ok || map == null || plan.Path.Count < 2) return false;
            for (int i = 1; i < plan.Path.Count; i++)
            {
                if (plan.Path[i].Via != WayPlan.Walked) return false;
                var q = Flat(map.P[plan.Path[i].Node] - feet);
                if (q.sqrMagnitude >= 9f) { dir = q.normalized; return true; }
            }
            return false;
        }

        // The floor from a to b: the map's, open and calm all along (every 0.8 m).
        public bool OpenLine(Vector3 a, Vector3 b, double T)
        {
            if (routed) return prepared.OpenLine(a, b, T);
            if (map == null) return false;
            var d = Flat(b - a);
            int steps = Mathf.Clamp(Mathf.CeilToInt(d.magnitude / .8f), 1, 14);
            float y = feet.y;
            for (int i = 1; i <= steps; i++)
            {
                var p = a + d * (i / (float)steps);
                p.y = y;
                int n = map.NodeNear(p, .8f, 1.0f);
                if (n < 0 || map.Shut[n] || map.Edge[n] < .8f || !map.QuietAt(n, T, 1.5)) return false;
            }
            return true;
        }
        // A short look along dir from a: the floor under it and every 0.8 m to len - the map's, 0.6 m off its edges, clear of
        // anything timed for the next t seconds (a chase under way, SmartBot.WaySocial.cs: a person chasing someone runs on
        // through a busy floor and waits a moment for a gap; the whole line's OpenLine ended 12 of fv1000's 19 paybacks).
        public bool ShortClear(Vector3 a, Vector3 dir, float len, double T, double t = .6)
        {
            if (routed) return prepared.ShortClear(a, dir, len, T, t);
            if (map == null) return false;
            float y = feet.y;
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / .8f));
            for (int i = 0; i <= steps; i++)
            {
                var p = a + dir * (len * i / steps);
                p.y = y;
                int n = map.NodeNear(p, .8f, 1.0f);
                if (n < 0 || map.Shut[n] || map.Edge[n] < .6f || !map.QuietAt(n, T, t)) return false;
            }
            return true;
        }

        // Room for a travel dive (12-19 round 6, mr9: the stair hall's curving stair had 22 falls a match, 11 of them 2.5 - 5 s
        // after the bot's own dive, against 14 and 7 in mr8 with longer dive gaps). Round 7 (mr10: 1.6 m off every edge cut the
        // dives to 3 - 4.3 a minute, people 8 - 12.5): along dir and 1 m past the slide, every 0.8 m, the map's floor within
        // 0.35 m of the height it stands at (no dives down a stair or a slope: the ragdoll tumbles on), and 1 m to either side
        // of it either more floor or a lower floor at most 1.5 m down; only a big drop (or none mapped) that close refuses.
        // -botWayNoDiveRoom: ShortClear alone.
        public static readonly bool NoDiveRoom = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoDiveRoom") >= 0;
        public int DiveRoomDrop, DiveRoomSlope;
        public bool DiveRoom(Vector3 a, Vector3 dir, float len)
        {
            if (NoDiveRoom) return true;
            if (routed) return prepared.DiveRoom(a, dir, len, prepared.Now);
            if (map == null || node < 0) return false;
            float y = feet.y, all = len + 1f;
            var side = Vector3.Cross(Vector3.up, dir).normalized;
            int steps = Mathf.Max(1, Mathf.CeilToInt(all / .8f));
            for (int i = 0; i <= steps; i++)
            {
                var p = a + dir * (all * i / steps);
                p.y = y;
                if (i > 0)
                {
                    int n = map.NodeNear(p, .8f, 1.0f);
                    if (n < 0 || map.Shut[n] || Mathf.Abs(map.P[n].y - y) > .35f) { DiveRoomSlope++; return false; }
                    if (map.Edge[n] >= 1.0f) continue;
                }
                else if (map.Edge[node] >= 1.0f) continue;
                if (BigDrop(p + side, y) || BigDrop(p - side, y) || BigDrop(p + dir, y)) { DiveRoomDrop++; return false; }
            }
            return true;
        }

        // No floor at q near height y, and no lower floor within 1.5 m under it.
        bool BigDrop(Vector3 q, float y)
        {
            q.y = y;
            if (map.NodeNear(q, .6f, .45f) >= 0) return false;
            q.y = y - .8f;
            return map.NodeNear(q, .6f, .75f) < 0;
        }

        // Standing in a queue (12-19 round 7, the social layer's scuffles there): on the map's floor 0.8 m or more off its edge,
        // nothing held, ridden or roped, and either its plan waits there or its timed leap is still 1.5 s or more off.
        public bool QueueIdle(double T)
        {
            if (routed) return prepared.QueueIdle(T);
            if (Lost || map == null || node < 0 || node >= map.N || deck != null || holding || ropeOn != null || leapRunning) return false;
            if (map.Edge[node] < .8f) return false;
            if (leap != null) return leap.Timed && !leap.Running && !leap.Jumped && leap.From == null && leap.At - T > 1.5;
            return Waiting || resting;
        }

        // Why it is not Calm (12-19 round 9, mr12: half of every bot's social thinks stopped at Calm): 1 off the map, 2 a deck,
        // 3 a leap or its run-up, 4 holding or roped, 5 resting, 6 going to a boarding, 7 under 1 m from an edge, 8 something
        // coming within 1.5 s; 0 calm.
        public int CalmWhy(double T) => routed ? prepared.CalmWhy(T) : Lost || map == null || node < 0 || node >= map.N ? 1 : deck != null ? 2 : leap != null || leapRunning ? 3
            : holding || ropeOn != null ? 4 : resting ? 5 : plan.Ok && plan.Boards ? 6 : map.Edge[node] < 1f ? 7 : !map.QuietAt(node, T, 1.5) ? 8 : 0;

        // Room for a scuffle where it is not Calm: a queue (QueueIdle), or its own floor 0.6 m or more off the edge with nothing
        // planned to jump, ride or board and nothing coming within 1 s - where a person still shoves or grabs whoever is beside it.
        public bool SocialOk(double T)
        {
            if (routed) return prepared.SocialOk(T);
            if (QueueIdle(T)) return true;
            if (Lost || map == null || node < 0 || node >= map.N || deck != null || leap != null || leapRunning || holding || ropeOn != null) return false;
            if (plan.Ok && plan.Boards) return false;
            return map.Edge[node] >= .6f && map.QuietAt(node, T, 1.0);
        }

        // Metres from where it stands to its floor's edge (99: not known).
        // Standing and waiting on the plan's own time (resting where it is, a deck coming, a timed leap more than a second off):
        // the moments a person shifts and looks round (PawnRushBotRunner.Human.cs, round 19).
        public bool HasLeap => leap != null || routed && prepared.Busy;

        public bool WaitsOnPlan => routed ? prepared.WaitsOnPlan : !Lost && map != null && node >= 0 && deck == null && !holding && ropeOn == null && !leapRunning
            && (leap == null ? resting || (plan.Ok && plan.Boards) : leap.Timed && !leap.Jumped && !leap.Running && leap.At - now > 1.0);

        public float EdgeHere => routed ? prepared.EdgeHere : map != null && node >= 0 && node < map.N ? map.Edge[node] : 99f;

        // Seconds from where it stands to its section's end by its map (V), or -1 not known.
        public float ToEnd(int section) => routed ? (this.section == section ? prepared.ToEnd : -1f) : map != null && map.Section == section && node >= 0 && node < map.N && map.V[node] < WayMap.Reached ? map.V[node] : -1f;

        // ------------------------------------------------------------------ its own way (route taste)

        public static readonly bool NoTaste = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoTaste") >= 0;
        public static readonly bool NoRhythm = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoRhythm") >= 0;
        public static readonly bool NoFidget = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoFidget") >= 0;
        public static readonly bool Reserve = System.Array.IndexOf(BotPlayConfig.Args, "-botWayReserve") >= 0;
        static readonly float TasteScale = ArgFloat("-botWayTaste", 1f);     // (a test: the liking's weight times this)

        static float ArgFloat(string name, float or)
        {
            var args = BotPlayConfig.Args;
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : or;
        }
        readonly int tasteSeed;
        readonly float tasteW, tasteCell;
        float[] taste, tasteRest;
        WayMap tasteOf;

        // Its liking of each node of the map: smooth value noise over the ground, 0 - tasteW (made once a map, ~70 000 nodes
        // in a few ms). R1149: in a real match 8 192 nodes a plan - 100 000 were 12 - 20 ms of one frame for every bot that came
        // to a new map; what is not done yet it has no liking of.
        int tasteDone;
        float[] TasteFor(WayMap m)
        {
            if (tasteW <= 0f || m == null) return null;
            if (tasteOf != m || taste == null)
            {
                taste = new float[m.N];
                tasteRest = new float[m.N];
                tasteDone = 0;
                tasteOf = m;
            }
            if (tasteDone >= m.N) return taste;
            float[] t = taste, r = tasteRest;
            int from = tasteDone;
            tasteDone = WayWorld.BuildBudgetMs > 0 ? Mathf.Min(m.N, from + 8192) : m.N;
            float inv = 1f / tasteCell;
            for (int n = from; n < tasteDone; n++)
            {
                var p = m.P[n];
                // (none within a metre of an edge, all of it 3 m in: open floor only - with it everywhere the stair hall had
                // 50 falls for 21 and 10 bots stuck for 3, p1000 12-18; a rest is priced by it before that cut, WayMap.TasteRest)
                r[n] = tasteW * Noise2(p.x * inv, p.z * inv, tasteSeed);
                t[n] = r[n] * Mathf.Clamp01((m.Edge[n] - 1f) * .5f);
            }
            return t;
        }

        // The other pawns within 15 m, for the search's Crowd: 0.3 a second more for a rest at one's feet, none 1.6 m off.
        // A test for now (-botWayCrowd): the carriage yard, seed 7651, 150 s - the yard's bots within 1.5 m of another 41 %
        // of the time for 51 % without, but 11 bots stuck for 6 (five came to the waterwheel together; it has three spots).
        public static readonly bool NoCrowd = System.Array.IndexOf(BotPlayConfig.Args, "-botWayCrowd") < 0;
        float[] crowd;
        WayMap crowdOf;
        readonly List<int> crowdMarked = new List<int>();

        float[] CrowdFor(WayMap m)
        {
            if (NoCrowd || m == null) return null;
            if (crowdOf != m || crowd == null || crowd.Length != m.N) { crowd = new float[m.N]; crowdOf = m; crowdMarked.Clear(); }
            foreach (var other in world.Bots)
            {
                if (other == null || other.Name == name || other.Pawn == null || !other.Pawn.isActiveAndEnabled || other.Pawn.Hips == null) continue;
                var at = other.Pawn.Hips.position - Vector3.up * other.Pawn.standHeight;
                if ((at - feet).sqrMagnitude > 225f) continue;
                m.MarkCrowd(crowd, crowdMarked, at, 1.6f, .3f);
            }
            return crowdMarked.Count > 0 ? crowd : null;
        }

        void CrowdClear()
        {
            if (crowd == null) return;
            foreach (int n in crowdMarked) crowd[n] = 0f;
            crowdMarked.Clear();
        }

        static float Noise2(float x, float z, int seed)
        {
            int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z);
            float fx = x - x0, fz = z - z0;
            fx = fx * fx * (3f - 2f * fx);
            fz = fz * fz * (3f - 2f * fz);
            float a = Hash01(x0, z0, seed), b = Hash01(x0 + 1, z0, seed), c = Hash01(x0, z0 + 1, seed), d = Hash01(x0 + 1, z0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }

        static float Hash01(int x, int z, int seed)
        {
            uint h = unchecked((uint)(x * 374761393 + z * 668265263 + seed * 982451653));
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }

        // The person layer had the body and gives it back: on by the same piece if it can.
        public void Rejoin(double T, string why)
        {
            if (routed) prepared.Rejoin();
            else Reset(why);
        }

        // Knocked down, back from a fall: what it was doing is over.
        public void Reset(string why)
        {
            prepared?.Reset(why);
            if (why == "down" && map != null) Hit();
            if (leap != null && leap.Jumped && (why == "fall" || why == "respawn")) Missed("fell");
            if (why == "fall" || why == "respawn") shaken = true;
            leap = null;
            lookUntil = -1;
            HandsReset();
            holding = false;
            ropeOn = null;
            leapRunning = false;
            plan.Ok = false;
            nextPlan = 0;
            resting = false;
            blockedSince = -1;
            deck = null;
            node = -1;
        }

        // ------------------------------------------------------------------ every step

        public PawnInput Step(RagdollPawn pawn, int section, double T, float dt, out bool dived, out bool jumped)
        {
            var input = new PawnInput();
            if (Routed(pawn, section, T, dt, ref input, out dived, out jumped)) return input;   // (WayPilot.Route.cs)
            input = Steps(pawn, section, T, dt, out dived, out jumped);
            QuietCheck(pawn, T, input);   // (WayPilot.Back.cs)
            // (what it asked for over the ground: whatever moves it faster than that pushes it)
            asked = Flat(input.move) * (input.sprint ? WayMap.SprintTop : WayMap.RunTop);
            if (map != null && deck == null && node >= 0) asked += map.FlowAt(node);
            return input;
        }

        Vector3 asked;

        PawnInput Steps(RagdollPawn pawn, int section, double T, float dt, out bool dived, out bool jumped)
        {
            dived = jumped = false;
            Lost = false;
            now = T;
            var input = new PawnInput();
            var m = way.MapOf(section, team);
            if (m != map || section != this.section)
            {
                // (a change under way is finished on the map it was made on)
                if (leap == null || !leap.Jumped || m == null)
                {
                    // R1149: where it stands is a number of the old map's, a deck one of its own. On the ground it is looked up again
                    // below at once; in the air it stayed, and past the new map's last one it threw in Calm - that bot, and one of
                    // the other team's that only looked at it (SmartBot.WsFair), stood still for the rest of the match. (Real time
                    // only: a map takes another's place in the middle of a section there. Simulated runs are left as they were.)
                    if (m != null && WayWorld.BuildBudgetMs > 0)
                    {
                        node = lastNode = cell = -1;
                        deck = lastDeck = null;
                        holding = leapRunning = false;   // (a run-up or a rope of the leap that ends here: they stood till its next fall)
                        ropeOn = null;
                    }
                    map = m;
                    backClimbBad.Clear();   // (node numbers are the map's - WayPilot.Back.cs)
                    this.section = section;
                    leap = null;
                    plan.Ok = false;
                    nextPlan = 0;
                    resting = false;
                }
            }
            if (map == null) return GiveUp("no_map");
            hips = pawn.Hips.position;
            vel = pawn.Hips.linearVelocity;
            stand = pawn.standHeight;
            feet = hips - Vector3.up * stand;
            Idle(T);
            stamina = pawn.Stamina;
            exhausted = pawn.Exhausted;
            top = Mathf.Max(.1f, pawn.TopSpeed);
            // (-botWayReserve: with a leap or a jump in its plan within 6 s it keeps a third of its breath for the run-up. Off:
            // the banquet's waltz had 17 - 59 falls with it and 29 - 68 without, one run each, and four garden runs 65 falls
            // and 12 moved on with it, 51 and 7 without, 12-18)
            float stop = sprintStop, back = sprintBack;
            if (Reserve && stop < .35f && LeapSoon(T, 6f)) { stop = .35f; back = Mathf.Max(back, .5f); }
            if (sprintUse < 1f && T >= spellUntil)
            {
                spellOn = spellRng.NextDouble() < sprintUse;
                spellUntil = T + 2.0 + 4.0 * spellRng.NextDouble();
            }
            bool spellOff = !spellOn && leap == null && !leapRunning && deck == null && !holding && ropeOn == null;
            if (spellOff) { if (sprinting) { sprinting = false; nextPlan = 0; } SpellOffSeconds += Time.deltaTime; }
            else if (sprinting && stamina < stop) sprinting = false;
            else if (!sprinting && stamina > back) sprinting = true;
            bool ground = pawn.Grounded;

            if (pawn.Launched && (leap == null || !leap.Throw || !leap.Jumped)) Thrown(T);
            // (off 12-19: s8 hung 1 of 146 braces - WayPilot.Bell.cs kept for a later try) if (Bell(ref input, pawn, T)) return input;
            if (leap != null && leap.Climb && (leap.Jumped || pawn.Climbing || pawn.ToppingOut) && Climb(ref input, pawn, T)) return input;
            if (leap != null && leap.Hand != 0 && Hands(ref input, pawn, T)) return input;
            if (leap != null && leap.Rope != null && Ropes(ref input, pawn, T)) return input;
            if (leap != null && leap.Jumped)
            {
                if (!ground || T < leap.JumpedAt + .22)
                {
                    Air(ref input, pawn, T, ref dived);
                    return input;
                }
                Locate(T);
                Landed(T);
            }
            if (ground) { Locate(T); lastGround = T; }
            else if (T < backUntil && (pawn.Climbing || pawn.ToppingOut) && Back(ref input, pawn, T)) return input;   // (up a wall back to the way)
            else if (T - lastGround > .12)
            {
                Falling(ref input, T);
                return input;
            }
            if (leap == null && deck == null && ground && ArchHold(ref input, T)) return input;   // (WayPilot.Arches)
            if (deck == null && node < 0)
            {
                // off the map it knows: to the nearest of it, if there is any near; else somebody else steers
                int n = map.NodeNear(feet, 1.6f, 1.2f);
                if (n < 0) return GiveUp("off_map");
                GoTo(ref input, map.P[n], WayMap.RunTop, false);
                return input;
            }
            if (leap == null && deck == null && map.V[node] <= .35f) { Lost = true; LostWhy = "goal"; return input; }   // (the section's end: on along the route)
            if (Back(ref input, pawn, T)) return input;   // (WayPilot.Back.cs)
            if (leap != null && Before(ref input, pawn, T, ref jumped)) return input;
            if (leap == null && deck == null && Swept(ref input, pawn, T)) { jumped = true; return input; }
            if (T < settleUntil && deck != null)
            {
                GoTo(ref input, DeckWay(deck.At(restLocal, T), T), WayMap.RunTop, false);
                input.aim = input.move;
                return input;
            }
            if ((T >= nextPlan || (!plan.Ok && deck == null && T >= nextPlan - .1)) && (WayWorld.PlanRoom() || !plan.Ok && WayWorld.ForceRoom()))
            {
                nextPlan = T + .2 + .05 * rng.NextDouble();
                var watch = Stopwatch.StartNew();
                if (deck != null) PlanDeck(T);
                else PlanFloor(T);
                // (a search cut at its 20 ms that left it resting at the safest place: the next in 0.6 s, not 0.2. In the carriage
                // yard the bots waiting at the hoist's foot asked again and again, a third of the searches cut: 35 - 66 % of the
                // searching there, and frames of 30 ms and more; JY's games of 12-18 ran at 45 fps there. -botWayCutReplan: 0.2 s)
                if (deck == null && plan.Ok && plan.Rests && plan.Why.StartsWith("time", System.StringComparison.Ordinal) && !CutReplan) nextPlan = T + .6 + .1 * rng.NextDouble();
                PlanMs += watch.Elapsed.TotalMilliseconds;
                Plans++;
                if (Lost) return input;
                if (leap != null && Before(ref input, pawn, T, ref jumped)) return input;
            }
            if (deck != null)
            {
                Intent = "올라타서 기다리기";
                WaitSeconds += dt;
                if (resting) GoTo(ref input, DeckWay(deck.At(restLocal, T), T), WayMap.RunTop, false);
                return input;
            }
            Follow(ref input, pawn, T, dt, ref jumped);
            return input;
        }

        // (way_cost: how far the searches went)
        void NoteSearch(long from)
        {
            WayMap.Searches++;
            WayMap.SearchTicks += Stopwatch.GetTimestamp() - from;
            double searchMs = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
            WayWorld.PlanSpent(searchMs);
            if (searchMs > WayMap.SearchWorstMs) { WayMap.SearchWorstMs = searchMs; WayMap.SearchWorstSec = map.Section; }
            if (searchMs > 25.0) WayMap.SearchOver25++;
            WayMap.SearchExpanded += map.Expanded;
            WayMap.SearchStates += map.States;
            if (map.States > WayMap.SearchMaxStates) WayMap.SearchMaxStates = map.States;
            if (plan.Why == "states") WayMap.SearchFull++;
        }

        PawnInput GiveUp(string why)
        {
            Lost = true;
            LostSteps++;
            if (why != LostWhy || now >= nextLine)
            {
                nextLine = now + 5.0;
                LostWhy = why;
                world.Line("way_lost")?.S("bot", name).I("sec", section).S("why", why).V("pos", feet).End();
            }
            return default;
        }

        // ------------------------------------------------------------------ where it is

        void Locate(double T)
        {
            deck = null;
            cell = node = -1;
            if (eyes.StandsOn(hips, stand + .7f, out float y, out var mover, out _))
            {
                var at = new Vector3(hips.x, y, hips.z);
                var d = map.DeckOf(mover);
                if (d != null && OnTo(d, at, T)) return;
                if (mover == null)
                {
                    node = map.NodeNear(at, .5f, .35f);
                    if (node >= 0) { lastNode = node; lastDeck = null; return; }
                }
            }
            // (the hips over a drop, a foot still on the edge)
            if (lastDeck != null && OnTo(lastDeck, feet, T)) return;
            node = map.NodeNear(feet, .75f, .45f);
            if (node >= 0) { lastNode = node; lastDeck = null; return; }
            foreach (var d in map.Decks) if (!d.Dead && d != lastDeck && OnTo(d, feet, T)) return;
        }

        bool OnTo(Deck d, Vector3 at, double T)
        {
            local = d.ToLocal(at, T);
            int c = d.CellAt(local, .5f);
            if (c < 0)
            {
                float best = .75f * .75f;
                foreach (int t in d.Takes)
                {
                    float q = (d.Local(t) - local).sqrMagnitude;
                    if (q < best) { best = q; c = t; }
                }
                if (c < 0) return false;
            }
            deck = d;
            cell = c;
            lastDeck = d;
            return true;
        }

        // ------------------------------------------------------------------ what a change costs this bot

        float Price(Hop x, long k)
        {
            float c = 0f;
            double at = k * (double)WayMap.Dt, land = at + x.Air;
            if (x.To >= 0)
            {
                var to = map.Decks[x.To];
                int piece = to.Comp[x.B], n = 0;
                foreach (var o in way.Pilots)
                {
                    if (o == this || o.map != map) continue;
                    if (o.deck == to)
                    {
                        if (to.Comp[o.cell] == piece && (o.leap == null || !o.leap.Timed || o.leap.At > land)) n++;
                    }
                    else if (o.leap != null && o.leap.To == to && o.leap.LandAt < land + .4 && o.leap.LandAt > now - 1.0
                             && to.Comp[Mathf.Max(0, to.CellAt(o.leap.Land))] == piece) n++;
                }
                // (a full one costs much but is no wall: better crowded than going down with a deck that sinks)
                int holds = WayMap.Holds(to, x.B);
                c += n * .3f + (n >= holds ? 1.5f + (n - holds) * 1.2f : 0f);
                c += DeckLoopPrice(to);   // (WayPilot.DeckLoop.cs)
            }
            if (x.From < 0)
                foreach (var o in way.Pilots)
                    if (o != this && o.leap != null && o.leap.From == null && o.leap.Timed && Math.Abs(o.leap.At - at) < .8
                        && Flat(o.leap.Take - map.P[x.A]).sqrMagnitude < .64f) c += .8f;
            if (x.Speed > 2.4f && (exhausted || stamina < .12f) && at - now < 1.5) c += 2.5f;
            return c;
        }

        // ------------------------------------------------------------------ on the floor

        void PlanFloor(double T)
        {
            // (a little under its top: it turns, it meets others, and a plan that runs it flat out leaves it late)
            float speed = (sprinting && !exhausted ? 3.3f : 2.35f) * Mathf.Clamp(MindPace, .6f, 1f);
            long sw0 = Stopwatch.GetTimestamp();
            map.Taste = TasteFor(map);
            map.TasteRest = tasteRest;
            map.Crowd = CrowdFor(map);
            bool searched;
            KeepPlanSave();   // (WayPilot.KeepPlan.cs)
            map.LateAdd = LateNow();
            try { searched = map.Search(node, T, speed, 4f, price, plan); }
            finally { map.Taste = null; map.TasteRest = null; map.Crowd = null; map.LateAdd = 0; CrowdClear(); }
            if (searched) KeepPlanOnCut(T);
            NoteSearch(sw0);
            if (!searched)
            {
                if (plan.Why == "no_way") { if (!FindBack(T)) GiveUp("no_way"); return; }
                Note("none", plan.Why);
                return;
            }
            Note(plan.Boards ? "board" : plan.Rests ? "rest" : "walk", plan.Boards ? map.Decks[plan.Board.To].M.Name : plan.Why);
        }

        void Note(string kind, string what)
        {
            string key = kind + what;
            if (key == lastKind) return;
            lastKind = key;
            world.Line("way_plan")?.S("bot", name).I("sec", section).S("kind", kind).S("what", what).F("cost", plan.Cost, "0.#")
                 .F("in_s", plan.Boards ? (float)(plan.BoardAt * (double)WayMap.Dt - now) : 0f, "0.#").I("steps", plan.Path.Count).V("pos", feet).End();
        }

        // Along the plan: the spot it should be at a third of a second on, no further than where it has to wait or leave the floor.
        // Its own line (12-18, JY on build_play1: "their routes are not different"; in his 14:41 game the bots were within
        // 1.5 m of another 34 % of the time): every bot ran the planner's one best line, one behind the other. On wide open
        // floor, with nothing timed round it and the floor not left for 3 m more, it keeps to a side of that line of its own -
        // a lean it has all match and a slow wander on it, as a person drifts - where the floor there is wide, safe and
        // hardly slower (0.35 s at most). Off unless -botWayOwnLine: on two full courses (wl / wn 5005, 8008, 12-18) it took
        // the bots within 1.5 m of another while running from 45 % to 41 % and 54 % to 47 %, but in line behind another
        // hardly at all (24 -> 23 %, 17 -> 17 %), and falls went up in the stair hall (29 -> 36) and the banquet (68 -> 90).
        public static readonly bool NoOwnLine = System.Array.IndexOf(BotPlayConfig.Args, "-botWayOwnLine") < 0;
        public static readonly bool CutReplan = System.Array.IndexOf(BotPlayConfig.Args, "-botWayCutReplan") >= 0;
        float lineLean = float.NaN, linePhaseA, linePhaseB, linePeriodA, linePeriodB;
        public int OwnLineFrames, LineFrames;

        Vector3 OwnLine(Vector3 target, int to, double T)
        {
            LineFrames++;
            if (NoOwnLine || node < 0 || map.Edge[node] < 1.4f) return target;
            if (float.IsNaN(lineLean))
            {
                lineLean = (float)(rng.NextDouble() * 2.0 - 1.0) * .8f;
                linePhaseA = (float)(rng.NextDouble() * 6.283);
                linePhaseB = (float)(rng.NextDouble() * 6.283);
                linePeriodA = 9f + (float)rng.NextDouble() * 6f;
                linePeriodB = 17f + (float)rng.NextDouble() * 8f;
            }
            // (on the floor 3 m more, nothing timed about it)
            float ahead = 0f;
            for (int i = to + 1; i < plan.Path.Count && ahead < 3f; i++)
            {
                if (plan.Path[i].Via != WayPlan.Walked) return target;
                ahead += (map.P[plan.Path[i].Node] - map.P[plan.Path[i - 1].Node]).magnitude;
            }
            if (ahead < 3f || !map.QuietAt(node, T, 2.0)) return target;
            float off = lineLean + .45f * (float)Math.Sin(T * 6.283 / linePeriodA + linePhaseA)
                                 + .3f * (float)Math.Sin(T * 6.283 / linePeriodB + linePhaseB);
            float room = Mathf.Min(1.4f, map.Edge[node] - 1f);
            off = Mathf.Clamp(off, -room, room);
            if (Mathf.Abs(off) < .15f) return target;
            int tn = plan.Path[to].Node;
            int nx = to + 1 < plan.Path.Count ? plan.Path[to + 1].Node : -1;
            var pd = nx >= 0 ? Flat(map.P[nx] - map.P[tn]) : Flat(target - feet);
            if (pd.sqrMagnitude < 1e-4f) pd = Flat(target - feet);
            if (pd.sqrMagnitude < 1e-4f) return target;
            var side = Vector3.Cross(Vector3.up, pd.normalized);
            int n = map.NodeNear(target + side * off, .35f, .5f);
            if (n < 0 || map.Shut[n] || map.Edge[n] < .9f || map.V[n] > map.V[tn] + .35f || !OpenLine(feet, map.P[n], T)) return target;
            OwnLineFrames++;
            return map.P[n];
        }

        bool LookFirst(ref PawnInput input, RagdollPawn pawn, Vector3 to, Vector3 from, float d, double T, ref bool jumped)
        {
            if (NoLook || firstLook <= 0f) return false;
            if (lookUntil > 0 && T >= lookUntil)
            {
                // (the look is over: plan again from here and now)
                lookUntil = -1;
                plan.Ok = false;
                nextPlan = 0;
                return false;
            }
            if (lookUntil < 0)
            {
                if (d > 2.6f || d < .3f || node < 0) return false;
                long key = ((long)map.Section << 40) ^ ((long)Mathf.RoundToInt(from.x / 2.5f) * 73856093L) ^ ((long)Mathf.RoundToInt(from.z / 2.5f) * 19349663L);
                if (looked.Contains(key))
                {
                    // (seen before: one roll an approach to look again)
                    if (lookAgain <= 0f || (key == rolledKey && T - rolledAt < 8.0) || !map.QuietAt(node, T, 2.5)) return false;
                    rolledKey = key;
                    rolledAt = T;
                    bool wasShaken = shaken;
                    shaken = false;
                    if (relookRng.NextDouble() >= Mathf.Min(.95f, wasShaken ? 2f * lookAgain : lookAgain)) return false;
                    float again = firstLook * (.5f + .7f * (float)relookRng.NextDouble());
                    lookUntil = T + again;
                    lookAt = to;
                    Relooks++;
                    if (wasShaken) ShakenLooks++;
                    RelookSeconds += again;
                }
                else
                {
                    if (!map.QuietAt(node, T, 2.5)) return false;
                    looked.Add(key);
                    float secs = firstLook * (.5f + .7f * (float)rng.NextDouble());
                    lookUntil = T + secs;
                    lookAt = to;
                    Looks++;
                    LookSeconds += secs;
                    shaken = false;
                }
            }
            Steer(ref input, Vector3.zero);
            var face = Flat(lookAt - feet);
            if (face.sqrMagnitude > .01f) input.aim = face.normalized;
            Reflex(ref input, pawn, T, ref jumped);
            Intent = "살펴보기";
            return true;
        }

        static readonly bool RestartLinks = Array.IndexOf(BotPlayConfig.Args, "-botWayRestartLinks") >= 0;
        public int LinkRestartsHeld;

        void Follow(ref PawnInput input, RagdollPawn pawn, double T, float dt, ref bool jumped)
        {
            if (!plan.Ok || plan.Path.Count == 0) { Intent = "기다리기"; return; }
            float tau = (float)(T - plan.T0);
            const float lead = .34f;
            int at = 0, to = 0;
            bool waits = false;
            float run = 0f;
            for (int i = 1; i < plan.Path.Count; i++)
            {
                var s = plan.Path[i];
                if (s.Via != WayPlan.Walked)
                {
                    // the floor is left here
                    var from = map.P[plan.Path[i - 1].Node];
                    float d = Flat(from - feet).magnitude;
                    if (s.Via != WayPlan.Over && LookFirst(ref input, pawn, map.P[s.Node], from, d, T, ref jumped)) return;
                    // (R26: never over a change still under way. When its step lets the frame go - a rope's wait with the feet off
                    // the ground for a moment, r25-mr43 - the plan used to start the same link again: a new leap each frame, way_rope
                    // what=early ten times a second at the banquet's rim (the same link, not yet left), the turn's queue and its 24 s give-up begun anew each
                    // time, and fall_loop / no_progress rescues there. -botWayRestartLinks: as before.)
                    if (leap != null && leap.Link >= 0 && leap.Link == s.Via && !leap.Jumped && !RestartLinks) { LinkRestartsHeld++; break; }
                    if (s.Via == WayPlan.Over) { if (tau >= s.Left - .5f && d < 1.2f) { StartOver(plan.Path[i - 1].Node, s, T); if (Before(ref input, pawn, T, ref jumped)) return; } }
                    // (a rope's way at once, however far off its take: its queue and its wait back from the edge - WayPilot.RopeEarly.cs)
                    else if (d < 1.3f && (tau >= s.Left - 1.2f || RopeEarly(s.Via, d, s.Left - tau))) { StartLink(s.Via, plan.T0 + s.Left, T); if (Before(ref input, pawn, T, ref jumped)) return; }
                    break;
                }
                if (s.Left - plan.Path[i - 1].At > .06f && s.Left > tau + .03f) { waits = true; waitLeft = s.Left - tau; break; }
                if (s.At > tau + lead && i > 1) break;
                run += (map.P[s.Node] - map.P[plan.Path[i - 1].Node]).magnitude;
                to = i;
                if (s.At <= tau) at = i;
            }
            if (plan.Boards && to == plan.Path.Count - 1)
            {
                var port = map.P[plan.Last.Node];
                if (Flat(port - feet).magnitude < 1.6f)
                {
                    StartBoard(plan.Board, plan.BoardAt, T);
                    if (leap != null && Before(ref input, pawn, T, ref jumped)) return;
                }
            }
            bool end = to == plan.Path.Count - 1 || waits;
            var target = end ? map.P[plan.Path[to].Node] : OwnLine(map.P[plan.Path[to].Node], to, T);
            var q = Flat(target - feet);
            float dist = q.magnitude;
            Intent = waits ? "장애물 기다리기" : plan.Boards ? "발판 타러 가기" : "다음 구간으로";
            Waiting = waits;
            if (waits && dist < .4f) { WaitSeconds += dt; waitRun += dt; }
            else if (!waits) waitRun = 0f;
            // (where its plan waits on the floor, not before a boarding: 21 - 27 jumps a match when it had to stand within 0.1 m
            // of the spot and 1 m from an edge, u1000 / u11500 12-18; 71 with the rests too, where it waits for a deck, and
            // the garden's west landing had 8 falls for 0 - 2, v11500)
            bool idle = dist < .4f && waits && !plan.Boards;
            if (end && dist < .1f)
            {
                Steer(ref input, Vector3.zero);
                if (input.move == Vector3.zero) Face(ref input, pawn);
                Reflex(ref input, pawn, T, ref jumped);
                if (idle && !jumped) Fidget(ref input, pawn, T, ref jumped);
                return;
            }
            float speed = end ? Mathf.Min(plan.Speed, Mathf.Sqrt(2f * 9f * dist)) : Mathf.Max(dist / lead, plan.Speed * .9f);
            speed = Mathf.Min(speed, plan.Speed + .2f);
            var dir = dist > 1e-3f ? q / dist : Vector3.zero;
            dir = Apart(dir, speed);
            Steer(ref input, dir * speed);
            Blocked(ref input, pawn, T, dist, ref jumped);
            Reflex(ref input, pawn, T, ref jumped);
            if (idle && !jumped) Fidget(ref input, pawn, T, ref jumped);
        }

        // way_idle: a line every 8 s while it stays within 0.6 m of one spot (the garden's east lock: a bot stood there 40 - 60 s
        // in 9 of 21 garden runs, 12-18, and logged nothing)
        double idleFrom = -1, idleLine;
        Vector3 idleAt;
        public int IdleLines;
        void Idle(double T)
        {
            if (idleFrom < 0 || (feet - idleAt).sqrMagnitude > .36f) { idleFrom = T; idleAt = feet; return; }
            if (T - idleFrom < 8.0 || T < idleLine) return;
            idleLine = T + 8.0;
            IdleLines++;
            int last = plan.Ok && plan.Path.Count > 0 ? plan.Path[plan.Path.Count - 1].Node : -1;
            world.Line("way_idle")?.S("bot", name).I("sec", section).F("for_s", (float)(T - idleFrom), "0.#").V("pos", feet)
                 .I("node", node).F("v", node >= 0 ? map.V[node] : -1f, "0.##").I("region", node >= 0 ? map.Region[node] : -2)
                 .F("edge", node >= 0 ? map.Edge[node] : -1f, "0.##").B("lost", Lost).S("lost_why", LostWhy).B("plan", plan.Ok)
                 .B("rests", plan.Ok && plan.Rests).B("boards", plan.Ok && plan.Boards).S("why", plan.Why ?? "").I("steps", plan.Path.Count)
                 .F("last_m", last >= 0 ? Flat(map.P[last] - feet).magnitude : -1f, "0.##").F("last_v", last >= 0 ? map.V[last] : -1f, "0.##")
                 .B("deck", deck != null).S("leap", leap != null ? leap.Why : "").B("rope", ropeOn != null).B("resting", resting).S("intent", Intent).End();
        }

        // Whether its plan leaves the floor within secs.
        bool LeapSoon(double T, float secs)
        {
            if (!plan.Ok || plan.Path.Count < 2) return false;
            float until = (float)(T - plan.T0) + secs;
            for (int i = 1; i < plan.Path.Count; i++)
            {
                var s = plan.Path[i];
                if (s.Via != WayPlan.Walked) return s.Left <= until;
                if (s.At > until) return false;
            }
            return false;
        }

        // A jump on the spot now and then while it waits, as people do in a queue: with 1.5 s or more of the wait left, on
        // floor 0.7 m from any edge that nothing comes over for 1.2 s.
        void Fidget(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            if (fidgetRate <= 0f) return;
            if (fidgetNext < 0) { fidgetNext = T + FidgetGap(); return; }
            if (T < fidgetNext) return;
            if (waitLeft < 1.5f || !pawn.Grounded || node < 0 || map.Edge[node] < .7f || !map.QuietAt(node, T, 1.2)) return;
            fidgetNext = T + FidgetGap();
            input.jump = true;
            jumped = true;
            Fidgets++;
            Intent = "기다리며 점프";
        }

        double FidgetGap() => .5 - System.Math.Log(1.0 - rng.NextDouble() * .999) / fidgetRate;

        // Round the others: a little aside from whoever is in the way, never towards an edge.
        Vector3 Apart(Vector3 dir, float speed)
        {
            if (speed < .5f || node < 0 || map.Edge[node] < .6f) return dir;
            var push = Vector3.zero;
            foreach (var o in world.Bots)
            {
                if (o.Pawn == null || o.Pawn.Hips == null) continue;
                var q = Flat(o.Pawn.Hips.position - hips);
                float d = q.magnitude;
                if (d < .05f || d > .95f || Mathf.Abs(o.Pawn.Hips.position.y - hips.y) > .8f) continue;
                float ahead = Vector3.Dot(q / d, dir);
                if (ahead < .3f) continue;
                var side = Vector3.Cross(Vector3.up, dir);
                push -= side * (Mathf.Sign(Vector3.Dot(q, side) + (name.GetHashCode() % 2 == 0 ? .01f : -.01f)) * (1f - d) * ahead);
            }
            if (push == Vector3.zero) return dir;
            var got = (dir + push * .9f).normalized;
            int n = map.NodeNear(feet + got * .5f, .3f, .4f);
            return n >= 0 && map.Edge[n] > .4f ? got : dir;
        }

        // Pressed against something it should get past (a lip, a pawn): a jump. (Not by its speed, by how far it got: against
        // a 0.7 m step in the banquet a bot slid about along it at up to 2 m/s, so it was never still for 0.55 s, and stood
        // there 8 - 24 s, way_idle 12-18 m2002 / x2002)
        Vector3 blockedAt;
        void Blocked(ref PawnInput input, RagdollPawn pawn, double T, float dist, ref bool jumped)
        {
            bool pressing = dist > .35f && input.move.sqrMagnitude > .1f;
            if (!pressing) { blockedSince = -1; return; }
            if (blockedSince < 0 || Flat(feet - blockedAt).sqrMagnitude > .16f) { blockedSince = T; blockedAt = feet; return; }
            if (T - blockedSince < .7 || T < jumpReady) return;
            input.jump = true;
            jumped = true;
            jumpReady = T + 1.1;
            blockedSince = -1;
        }

        // Pushed along by something faster than it runs (a bar behind it): up over it, and out the way it is going.
        bool Swept(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var v = Flat(vel) - map.FlowAt(node);
            if (T < jumpReady || pawn.Diving || v.magnitude < 4.4f || (Flat(vel) - asked).magnitude < 3f || !map.Sweeper(feet, 1.0f)) { sweptSince = T; return false; }
            if (T - sweptSince < .08) return false;
            int to = -1;
            float best = float.MinValue;
            long k = (long)Math.Floor((T + WayMap.FlightFlat) / WayMap.Dt);
            var mid = feet + v * .6f;
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI / 4f;
                int n = map.NodeNear(mid + (i < 8 ? new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .9f : Vector3.zero), .4f, .5f);
                if (n < 0 || map.Edge[n] < .4f) continue;
                float score = Mathf.Min(map.ClearFor(n, k), 5f) - Flat(map.P[n] - mid).magnitude * .5f;
                if (score > best) { best = score; to = n; }
            }
            if (to < 0) return false;
            leap = new Leap { Take = feet, Land = map.P[to], NodeA = node, NodeB = to, How = WayMap.HopJump, Over = true, At = T, Since = T, Why = "swept" };
            leap.Need = Flat(leap.Land - feet).magnitude / WayMap.FlightFlat;
            input.move = v.normalized;
            input.aim = input.move;
            input.jump = true;
            jumpReady = T + .6;
            TakeOff(T, Vector3.zero, leap.Need);
            return true;
        }

        double sweptSince, nextCheck, stuckLine;
        Leap queued;
        Vector3 queueAt;

        // How many other pawns stand within r of a spot.
        // Somebody else standing nearer `at` than `mine` metres, within r of it (who goes first to a spot for one; not those
        // going by on a rope or in the air - w_b16: each rider past a candle beam sent the one waiting there back).
        bool Ahead(Vector3 at, float r, float mine)
        {
            foreach (var o in world.Bots)
            {
                if (o.Pawn == null || o.Pawn.Hips == null || o.Pawn.OnRope || !o.Pawn.Grounded) continue;
                var h = o.Pawn.Hips.position;
                if ((h - hips).sqrMagnitude < .0025f || Mathf.Abs(h.y - stand - at.y) > .9f) continue;
                float q = Flat(h - at).magnitude;
                if (q < r && q < mine) return true;
            }
            return false;
        }

        int Crowd(Vector3 at, float r)
        {
            int n = 0;
            foreach (var o in world.Bots)
            {
                if (o.Pawn == null || o.Pawn.Hips == null) continue;
                var h = o.Pawn.Hips.position;
                if ((h - hips).sqrMagnitude < .0025f || Mathf.Abs(h.y - stand - at.y) > .9f) continue;
                if (Flat(h - at).sqrMagnitude < r * r) n++;
            }
            return n;
        }

        // Where to wait for a change while there is time: some way behind its take-off, on firm floor it walks to in a straight
        // line, where nobody else stands.
        Vector3 Queue(Leap l, Vector3 here, Vector3 dir, float back)
        {
            if (queued == l && Crowd(queueAt, .55f) == 0) return queueAt;
            var side = Vector3.Cross(Vector3.up, dir);
            float best = float.MaxValue;
            var pick = here - dir * back;
            int region = l.NodeA >= 0 ? map.Region[l.NodeA] : -1;
            for (int i = 0; i < 12; i++)
            {
                float b = back + 1.1f + (i / 3) * .8f, s = ((i % 3) - 1) * .9f;
                int n = map.NodeNear(here - dir * b + side * s, .3f, .5f);
                if (n < 0 || map.Edge[n] < .7f || map.V[n] >= WayMap.Reached || (region >= 0 && map.Region[n] != region) || !Line(here, map.P[n])) continue;
                float score = b * .3f + Mathf.Abs(s) * .25f + Crowd(map.P[n], .8f) * 3f;
                if (score < best) { best = score; pick = map.P[n]; }
            }
            queued = l;
            queueAt = pick;
            return pick;
        }

        // Floor all the way from a to b, none of it at an edge.
        bool Line(Vector3 a, Vector3 b)
        {
            float d = Flat(b - a).magnitude;
            for (float s = .4f; s < d; s += .4f)
            {
                int n = map.NodeNear(Vector3.Lerp(a, b, s / d), .3f, .5f);
                if (n < 0 || map.Edge[n] < .3f) return false;
            }
            return true;
        }

        // Something low about to reach where it stands (or is going): up.
        void Reflex(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            if (node < 0 || T < jumpReady || jumped) return;
            long k = (long)Math.Floor(T / WayMap.Dt);
            var on = Flat(vel);
            for (int i = 1; i <= 2; i++)
            {
                int n = on.sqrMagnitude > .25f ? map.NodeNear(feet + on * (i * .1f), .3f, .4f) : node;
                if (n < 0 || !map.Blocked(n, k + i) || map.HighAt(n, k + i) || map.HighAt(n, k + i + 1)) continue;
                if (map.Blocked(node, k)) return;   // (it is on it already)
                input.jump = true;
                jumped = true;
                jumpReady = T + .75;
                return;
            }
        }

        void Face(ref PawnInput input, RagdollPawn pawn) => input.aim = Flat(pawn.Facing);

        // An own speed over what it stands on (m/s, the world's directions).
        void Steer(ref PawnInput input, Vector3 own)
        {
            if (deck == null && node >= 0) own -= map.FlowAt(node);
            own.y = 0f;
            float s = own.magnitude;
            // (not on the last of its breath: that never comes back while it keeps sprinting on each bit of it)
            input.sprint = s > WayMap.RunTop + .1f && sprinting && !exhausted;
            float t = input.sprint ? WayMap.SprintTop : WayMap.RunTop;
            input.move = s > .05f ? own / Mathf.Max(t, s) : Vector3.zero;
            if (s > .05f) input.aim = own / s;
        }

        void GoTo(ref PawnInput input, Vector3 target, float speed, bool sprint)
        {
            var q = Flat(target - feet);
            float d = q.magnitude;
            if (d < .06f) { input.move = Vector3.zero; if (deck == null && map.FlowAt(node) != Vector3.zero) Steer(ref input, Vector3.zero); return; }
            Steer(ref input, q / d * Mathf.Min(speed, Mathf.Sqrt(2f * 9f * d)));
            if (!sprint) input.sprint = false;
        }

        // ------------------------------------------------------------------ changes: how they start

        void StartBoard(Hop x, long k, double T)
        {
            var to = map.Decks[x.To];
            leap = new Leap
            {
                To = to, Take = map.TakeAt(x.A), NodeA = x.A, Land = to.Local(x.B), How = x.How, Timed = true, At = k * (double)WayMap.Dt, Since = T,
                Air = x.Air, Need = x.Speed, FromId = -1, ToId = x.To, Why = "board",
            };
            Ready(T);
        }

        void StartLink(int l, double at, double T)
        {
            LinkRepeat(l, T);   // (WayPilot.LinkLoop.cs)
            var how = (WayMap.How)map.LHow[l];
            leap = new Leap
            {
                Take = map.TakeAt(map.LA[l]), Land = map.P[map.LB[l]], NodeA = map.LA[l], NodeB = map.LB[l], Link = l, How = WayMap.HopJump,
                Drop = how == WayMap.How.Drop, Dive = how == WayMap.How.Dive, Throw = how == WayMap.How.Throw, Climb = how == WayMap.How.Climb, Air = map.LAir[l],
                Hand = how == WayMap.How.Ride ? WayMap.HandRide : how == WayMap.How.Push ? WayMap.HandPush : (byte)0, Need = map.LNeed[l], At = at, Since = T,
                Rope = how == WayMap.How.Rope ? map.RopeOf(l) : null, Leaps = how == WayMap.How.Climb && map.LeapClimb(l), Spring = how == WayMap.How.Throw && map.OnBeat(l),
                // (timed only where something moving sets the moment)
                Timed = map.ClearFor(map.LB[l], (long)Math.Floor(T / WayMap.Dt)) < 12f || map.FlightTimed(l), Why = how.ToString().ToLowerInvariant(),
            };
            Ready(T);
        }

        // Thrown by a pad: the arc is the pad's, nothing to steer; where it comes down.
        void Thrown(double T)
        {
            int to = map.ThrowTo(feet, vel, Mathf.Max(.1f, -Physics.gravity.y), out float air);
            leap = new Leap
            {
                Throw = true, Take = feet, NodeA = node, NodeB = to, Land = to >= 0 ? map.P[to] : feet + Flat(vel) * 1.5f, How = WayMap.HopJump,
                At = T, Since = T, Why = "throw", Air = to >= 0 ? air : 1.5f,
            };
            TakeOff(T, Flat(vel), 0f);
        }

        void StartOver(int from, WayPlan.Step s, double T)
        {
            leap = new Leap
            {
                Take = map.P[from], Land = map.P[s.Node], NodeA = from, NodeB = s.Node, How = WayMap.HopJump, Over = true, Timed = true,
                At = plan.T0 + s.Left, Since = T, Why = "over",
            };
            leap.Need = Flat(leap.Land - leap.Take).magnitude / WayMap.FlightFlat;
            Ready(T);
        }

        void Ready(double T)
        {
            leap.Noise = leap.Timed ? Mathf.Clamp(BotPersona.Gauss(rng, Noise) * .5f, -.1f, .15f) : 0f;
            if (leap.Timed && (fumble > 0f || MindHurry > 0f))
            {
                TimedGoes++;
                // (a mistake from the mind: hurried, a timed go goes wrong more often - up to 0.15 more at full hurry)
                if (fumbleRng.NextDouble() < fumble + .15f * MindHurry)
                {
                    bool late = fumbleRng.NextDouble() < .7;
                    float by = late ? .25f + .35f * (float)fumbleRng.NextDouble() : -(.15f + .15f * (float)fumbleRng.NextDouble());
                    leap.Noise += by;
                    Fumbles++;
                    world.Line("way_fumble")?.S("bot", name).I("sec", section).S("why", leap.Why).F("by", by, "0.##").End();
                }
            }
            leap.LandAt = leap.At + leap.Air;
            if (leap.To != null && leap.How == WayMap.HopJump) Aim(leap.TakeAt(leap.At), leap.At);
            resting = false;
        }

        // The flight from p (feet) at t off something climbing at cy to the change's landing spot: its seconds and level speed.
        bool Flight(Vector3 p, double t, float cy, Deck to, Vector3 land, float kick, out float air, out Vector3 v)
        {
            v = Vector3.zero;
            float up = kick + cy;
            air = .69f;
            var q = to != null ? to.At(land, t + air) : land;
            for (int i = 0; i < 3; i++)
            {
                float a = WayMap.AirTime(q.y - p.y, up);
                if (a < .1f) return false;
                air = a;
                if (to == null) break;
                q = to.At(land, t + air);
            }
            v = Flat(q - p) / air;
            return true;
        }

        Vector3 CarryAt(Leap l, double t) => l.From != null ? l.From.Vel(l.Take, (long)Math.Floor(t / WayMap.Dt)) : map.FlowAt(l.NodeA);

        // The best spot to come down on of the platform it goes to, leaving p at t: the slowest jump, far enough in to stop, away
        // from whoever stands or will come down there.
        void Aim(Vector3 p, double t)
        {
            var l = leap;
            int c0 = l.To.CellAt(l.Land);
            if (c0 < 0) return;
            int piece = l.To.Comp[c0];
            var c = CarryAt(l, t);
            float best = float.MaxValue;
            Vector3 pick = l.Land;
            for (int j = 0; j < l.To.Lands.Length; j++)
            {
                int x = l.To.Lands[j];
                if (l.To.Comp[x] != piece || !Flight(p, t, c.y, l.To, l.To.LandP[j], WayMap.Kick, out float air, out var v)) continue;
                long k = (long)Math.Floor((t + air) / WayMap.Dt);
                if (!l.To.Stands(l.To.CellSpot[x], k)) continue;
                float need = Flat(v - c).magnitude;
                var rel = Flat(v - l.To.Vel(l.To.LandP[j], k));
                float score = need + (need > WayMap.JumpSpeed ? (need - WayMap.JumpSpeed) * 4f : 0f)
                            + Mathf.Max(0f, rel.sqrMagnitude / 58f + .15f - l.To.In[x]) * 1.5f;
                foreach (var o in way.Pilots)
                {
                    if (o == this || o.map != map) continue;
                    if (o.deck == l.To && (o.local - l.To.LandP[j]).sqrMagnitude < 1f) score += 1f;
                    else if (o.leap != null && o.leap.To == l.To && (o.leap.Land - l.To.LandP[j]).sqrMagnitude < 1f && Math.Abs(o.leap.LandAt - t - air) < 2.5) score += 1f;
                }
                if (score >= best) continue;
                best = score;
                pick = l.To.LandP[j];
                l.Need = need;
                l.Air = air;
            }
            l.Land = pick;
        }

        void Cancel(string why)
        {
            Cancels++;
            world.Line("way_cancel")?.S("bot", name).I("sec", section).S("why", why).S("leap", leap.Why).S("to", leap.To != null ? leap.To.M.Name : "floor")
                 .F("late", (float)(now - leap.At), "0.##").V("pos", feet).End();
            leap = null;
            plan.Ok = false;
            nextPlan = 0;
        }

        // ------------------------------------------------------------------ changes: up to the take-off

        static float RunSeconds(float metres, float speed)
        {
            float d1 = speed * speed / 40f;
            return (metres <= d1 ? Mathf.Sqrt(Mathf.Max(0f, metres) / 10f) : speed / 20f + (metres - d1) / speed) + .03f;
        }

        // The change's own floor is under that spot.
        bool Footing(Leap l, Vector3 at, double T) =>
            l.From != null ? l.From.CellAt(l.From.ToLocal(at, T)) >= 0 : map.NodeNear(at, .22f, .4f) >= 0;

        // False: there is no change under way any more (over, given up).
        bool Before(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var l = leap;
            if (l.Jumped) return false;
            // still on what it leaves from
            if (l.From != null ? deck != l.From : deck != null)
            {
                if (l.To != null && deck == l.To) { Arrived(T); return false; }
                // (off a platform onto the floor it was for, by a step before the leap: the waiter's stack top goes by level
                // with the table, w_b13 - there already)
                if (l.From != null && l.To == null && deck == null && node >= 0 && l.NodeB >= 0 && Flat(map.P[node] - map.P[l.NodeB]).magnitude < 1.6f
                    && Mathf.Abs(map.P[node].y - map.P[l.NodeB].y) < .5f) { Arrived(T); return false; }
                Cancel("ground");
                return false;
            }
            if (l.Climb) return Climb(ref input, pawn, T);
            if (l.Hand != 0) return Hands(ref input, pawn, T);
            if (l.Rope != null) return Ropes(ref input, pawn, T);
            if (l.How == WayMap.HopStep) return Across(ref input, T);
            if (l.Spring)
            {
                // (onto its head and still till it fires)
                Intent = "북 위에서 기다리기";
                if (T > l.At + .6) { Missed("no_throw"); Cancel("no_throw"); return false; }
                float d = Flat(l.Take - feet).magnitude;
                GoTo(ref input, l.Take, d > 1f ? WayMap.RunTop : 1f, false);
                if (d < .15f) input.move = Vector3.zero;
                WaitSeconds += Time.deltaTime;
                return true;
            }
            if (l.Throw)
            {
                // (onto the pad and wait: it throws whoever is on it; from the floor beside it, a hop towards it)
                Intent = "점프대 타러 가기";
                if (T - l.Since > 3.0) { Cancel("no_throw"); return false; }
                if (map.PadToward(l.NodeA, out var into) && Flat(l.Take - feet).magnitude < .3f && pawn.Grounded)
                {
                    if (T >= jumpReady)
                    {
                        input.move = into;
                        input.aim = into;
                        input.jump = true;
                        jumpReady = T + .6;
                    }
                    return true;
                }
                GoTo(ref input, l.Take, WayMap.RunTop, false);
                return true;
            }
            var here = l.TakeAt(T);
            double leave = l.Timed ? Math.Max(l.At, T) : T;
            var take = l.TakeAt(leave);
            var c = CarryAt(l, leave);
            if (!Flight(take, leave, c.y, l.To, l.Land, l.Drop ? 0f : WayMap.Kick, out float air, out var v))
            {
                if (l.Drop) { air = l.Air; v = Flat(l.Land - take) / Mathf.Max(.1f, air); }
                else { Cancel("no_flight"); return false; }
            }
            if (l.Dive) v = Flat(l.Land - take).normalized * 3.45f;
            var own = Flat(v - c);
            float need = own.magnitude;
            l.Need = need;
            l.Air = air;
            l.LandAt = leave + air;
            var dir = need > .25f ? own / need : Flat(l.LandingAt(leave + air) - take).normalized;
            float speed = l.Drop ? Mathf.Clamp(need, 1f, 3.4f) : need > 2.3f ? 3.45f : WayMap.RunTop;
            float back = l.Drop ? .2f : need > 2.6f ? .85f : need > 1.8f ? .6f : .35f;
            while (back > .16f && !Footing(l, here - dir * back, T)) back -= .12f;
            var q = Flat(here - feet);
            float along = Vector3.Dot(q, dir), aside = (q - dir * along).magnitude;
            if (!l.Running)
            {
                double go = l.Timed ? l.At - RunSeconds(back, speed) + l.Noise : T;
                var ready = here - dir * back;
                float off = Flat(ready - feet).magnitude;
                Intent = l.From != null ? "올라타서 기다리기" : l.To != null ? "발판 기다리기" : l.Over ? "뛰어넘기" : "건너뛰기 준비";
                if (T < go)
                {
                    if (l.Timed) WaitSeconds += Time.deltaTime;
                    // (riding something with a handhold: held on to till it is time for the edge)
                    if (l.From != null && HoldOn(ref input, pawn, T, go))
                    {
                        if (go - T > 1.2 && T >= nextPlan && WayWorld.PlanRoom()) Rethink(T);
                        return leap != null;
                    }
                    // (while there is time, out of the way: back from the edge and apart from whoever else waits there)
                    var wait = ready;
                    if (l.From == null && go - T > 1.3) { wait = Queue(l, here, dir, back); off = Flat(wait - feet).magnitude; }
                    else if (go - T > .6 && Crowd(ready, .5f) > 0) wait = ready - dir * .7f;
                    GoTo(ref input, l.From != null ? DeckWay(wait, T) : wait, go - T < .5 ? 3.4f : WayMap.RunTop, off > 1f);
                    if (off < .12f) input.aim = dir;
                    // (a better one may have come up while it waits)
                    if (go - T > .9 && T >= nextPlan && WayWorld.PlanRoom()) Rethink(T);
                    return leap != null;
                }
                if (l.Timed && T > l.At + .4) { Cancel("late"); return false; }
                // room enough behind the edge and on its line already: straight at it; else from the ready spot
                if (along >= back * .55f && aside <= .12f + along * .35f || off < .22f) l.Running = true;
                else
                {
                    if (T - l.Since > 4.0 && !l.Timed) { Cancel("not_ready"); return false; }
                    GoTo(ref input, ready, speed, off > 1f);
                    return true;
                }
            }
            Intent = l.To != null ? "발판으로 건너뛰기" : l.Over ? "뛰어넘기" : "건너뛰기";
            if (l.Timed && T > l.At + .6) { Cancel("late"); return false; }
            if (l.Drop)
            {
                Steer(ref input, dir * speed);
                if (along < -.6f) { Cancel("no_drop"); return false; }
                if (!pawn.Grounded || along < -.28f) TakeOff(T, c, 0f);
                return true;
            }
            float can = exhausted || stamina < .03f ? 2.6f : 3.52f;
            bool edge = along <= .03f || !Footing(l, feet + dir * .05f, T) && along < .5f;
            if (!edge && l.Timed && T > l.At + .12 && along < .35f) edge = true;
            if (!edge)
            {
                // (room still to stop: given up here if it will not reach from where and when it gets to the edge)
                double eta = T + RunSeconds(along, speed);
                if (!l.Dive && !l.Must && along > .3f && T >= nextCheck && (!l.Timed || eta > l.At + .15))
                {
                    nextCheck = T + .1;
                    var from2 = l.TakeAt(eta);
                    if (l.To != null) Aim(from2, eta);
                    if (Flight(from2, eta, c.y, l.To, l.Land, WayMap.Kick, out _, out var v2) && Flat(v2 - c).magnitude > can + .25f)
                    {
                        Cancel("too_far_early");
                        Steer(ref input, Vector3.zero);
                        return true;
                    }
                }
                Steer(ref input, (Flat(here - feet) + dir * .6f).normalized * speed);
                input.aim = dir;
                return true;
            }
            // from right here, right now
            if (l.To != null) Aim(feet, T);
            else if (l.Must) ReAimFloor(l, feet, c);
            if (!Flight(feet, T, c.y, l.To, l.Land, WayMap.Kick, out air, out v)) { Cancel("cannot"); Steer(ref input, Vector3.zero); return true; }
            own = Flat(v - c);
            need = own.magnitude;
            // (going at it fast already it cannot stop at the edge: better the jump than a step off)
            float toward = Vector3.Dot(Flat(vel) - Flat(c), need > .25f ? own / need : dir);
            if (!l.Dive && !l.Must && need > can && toward < Mathf.Min(need - .3f, 1.9f)) { Cancel("too_far"); Steer(ref input, Vector3.zero); return true; }
            if (T < jumpReady) { Steer(ref input, Vector3.zero); return true; }
            l.Need = need;
            l.Air = air;
            Steer(ref input, (need > .25f ? own / need : dir) * Mathf.Max(need, speed));
            if (need > 2.3f || l.Dive) input.sprint = !exhausted;
            input.jump = true;
            jumped = true;
            jumpReady = T + .45;
            TakeOff(T, c, need);
            return true;
        }

        void TakeOff(double T, Vector3 carry, float need)
        {
            var l = leap;
            l.Jumped = true;
            l.JumpedAt = T;
            l.LandAt = T + l.Air;
            l.Carry = Flat(carry);
            l.TookOff = feet;
            Leaps++;
            if (l.To != null && l.From == null) Boards++;
            world.Line("way_leap")?.S("bot", name).I("sec", section).S("why", l.Why).S("from", l.From != null ? l.From.M.Name : "floor")
                 .S("to", l.To != null ? l.To.M.Name : "floor").F("need", need, "0.##").F("air", l.Air, "0.##").F("off_s", l.Timed ? (float)(T - l.At) : 0f, "0.##")
                 .F("own", Flat(vel - carry).magnitude, "0.##").V("pos", feet).V("land", l.LandingAt(T + l.Air)).End();
        }

        // Side by side with it: a step across, when it is there.
        bool Across(ref PawnInput input, double T)
        {
            var l = leap;
            if (T < l.At - .1)
            {
                Intent = l.To != null ? "발판 기다리기" : "내릴 때 기다리기";
                WaitSeconds += Time.deltaTime;
                var wait = l.TakeAt(T);
                // (a little back from the edge while there is time)
                var away = Flat(wait - l.LandingAt(l.At)).normalized;
                if (l.At - T > .8 && Footing(l, wait + away * .4f, T)) wait += away * .4f;
                GoTo(ref input, wait, WayMap.RunTop, false);
                if (l.At - T > .9 && T >= nextPlan && WayWorld.PlanRoom()) Rethink(T);
                return leap != null;
            }
            Intent = "올라타기";
            if (l.To != null ? deck == l.To : l.From != null && deck == null && node >= 0) { Arrived(T); return false; }
            if (T > l.At + 1.3) { Cancel("step_late"); return false; }
            var at = l.LandingAt(T + .2);
            var q = Flat(at - feet);
            if (l.To == null && l.From == null && q.magnitude < .2f) { Arrived(T); return false; }
            if (q.magnitude > 1.4f) { Cancel("step_far"); return false; }
            // on past its edge
            var v = q / .2f + q.normalized * .8f - Flat(CarryAt(l, T));
            Steer(ref input, Vector3.ClampMagnitude(v, 3.3f));
            return true;
        }

        void Arrived(double T)
        {
            Lands++;
            world.Line("way_land")?.S("bot", name).I("sec", section).S("why", leap.Why).S("how", "step").B("ok", true)
                 .S("to", leap.To != null ? leap.To.M.Name : "floor").V("pos", feet).End();
            DeckLoopNote(leap, T);   // (WayPilot.DeckLoop.cs)
            Settle(T);
        }

        void Settle(double T)
        {
            leap = null;
            plan.Ok = false;
            nextPlan = T;
            if (deck == null) return;
            // in from the edge a little first
            restLocal = local;
            int c = cell;
            if (deck.In[c] < .35f)
            {
                float best = float.MaxValue;
                for (int j = 0; j < deck.Lands.Length; j++)
                {
                    if (deck.Comp[deck.Lands[j]] != deck.Comp[c]) continue;
                    float d = (deck.LandP[j] - local).sqrMagnitude;
                    if (d < best) { best = d; restLocal = deck.LandP[j]; }
                }
            }
            resting = true;
            settleUntil = T + .12;
        }

        // Whether something better has come up than the change it waits for.
        void Rethink(double T)
        {
            nextPlan = T + .4;
            var l = leap;
            if (l.From != null) { PlanDeck(T); return; }
            float mine = (float)(l.At - T) + WayMap.Settle;
            long sw1 = Stopwatch.GetTimestamp();
            map.Taste = TasteFor(map);
            map.TasteRest = tasteRest;
            map.Crowd = CrowdFor(map);
            bool found;
            map.LateAdd = LateNow();
            try { found = map.Search(node, T, 2.35f, 4f, price, plan); }
            finally { map.Taste = null; map.TasteRest = null; map.Crowd = null; map.LateAdd = 0; CrowdClear(); }
            NoteSearch(sw1);
            if (!found) return;
            if (plan.Boards && plan.Board.To == l.ToId && Math.Abs(plan.BoardAt * (double)WayMap.Dt - l.At) < .35) return;
            if (plan.Boards && plan.BoardAt * (double)WayMap.Dt > l.At - .8 && l.Why == "board" && StillGood(l)) { plan.Ok = true; return; }
            leap = null;
        }

        bool StillGood(Leap l)
        {
            if (l.To == null) return true;
            return l.NodeA < 0 || map.ClearFor(l.NodeA, (long)Math.Floor(now / WayMap.Dt)) > (float)(l.At - now);
        }

        // ------------------------------------------------------------------ changes: in the air and down

        void Air(ref PawnInput input, RagdollPawn pawn, double T, ref bool dived)
        {
            var l = leap;
            if (l.Throw) { Intent = "날아가는 중"; input.aim = l.Carry.sqrMagnitude > .01f ? l.Carry.normalized : Flat(pawn.Facing); return; }
            Intent = "공중에서 방향 잡기";
            var target = l.LandingAt(T + .1);
            float rem = .1f;
            for (int i = 0; i < 3; i++)
            {
                float drop = feet.y - target.y, vy = vel.y, r;
                if (vy > 0f) r = vy / WayMap.GR + Mathf.Sqrt(Mathf.Max(0f, 2f * (drop + vy * vy / (2f * WayMap.GR)) / WayMap.GF));
                else r = (vy + Mathf.Sqrt(Mathf.Max(0f, vy * vy + 2f * WayMap.GF * drop))) / WayMap.GF;
                rem = Mathf.Clamp(r, .05f, 1.5f);
                if (l.To == null) break;
                target = l.LandingAt(T + rem);
            }
            var v = Flat(target - feet) / rem;
            var own = v - l.Carry;
            var cur = Flat(vel) - l.Carry;
            // (the pawn turns its speed at 5.5 m/s² in the air: asked for a little more than it needs, it gets there in time)
            var ask = own + (own - cur) * .7f;
            float s = ask.magnitude;
            input.sprint = !exhausted && (l.Need > 2.2f || s > 2.4f);
            input.move = ask / Mathf.Max(input.sprint ? WayMap.SprintTop : WayMap.RunTop, s);
            input.aim = own.sqrMagnitude > .04f ? own.normalized : Flat(pawn.Facing);
            if (l.Dive && !l.Dove && T >= l.JumpedAt + WayMap.ApexTime - .02)
            {
                var dir = Flat(l.Land - l.TookOff).normalized;
                input.move = dir;
                input.aim = dir;
                input.shove = true;
                l.Dove = true;
                dived = true;
                Dives++;
            }
        }

        void Landed(double T)
        {
            var l = leap;
            bool ok = l.To != null ? deck == l.To : deck == null && node >= 0 && Flat(feet - l.Land).magnitude < 1.8f && Mathf.Abs(feet.y - l.Land.y) < .8f;
            Lands++;
            world.Line("way_land")?.S("bot", name).I("sec", section).S("why", l.Why).S("how", l.Dive ? "dive" : "jump").B("ok", ok)
                 .S("to", l.To != null ? l.To.M.Name : "floor").S("on", deck != null ? deck.M.Name : node >= 0 ? "floor" : "?")
                 .F("off_m", Flat(feet - l.LandingAt(T)).magnitude, "0.##").F("air", (float)(T - l.JumpedAt), "0.##").V("pos", feet).End();
            if (!ok) Missed("elsewhere");
            else if (l.Why == "ride_off") RidesDone++;
            else if (l.Why == "rope_off") RopesDone++;
            Settle(T);
        }

        void Missed(string how)
        {
            Misses++;
            shaken = true;
            var l = leap;
            if (l.Link >= 0) map.LinkFailed(l.Link);
            else if (!l.Over && !l.Throw) map.HopFailed(l.FromId, l.ToId);
            world.Line("way_miss")?.S("bot", name).I("sec", section).S("how", how).S("why", l.Why).S("from", l.From != null ? l.From.M.Name : "floor")
                 .S("to", l.To != null ? l.To.M.Name : "floor").F("need", l.Need, "0.##").V("from_at", l.TookOff).End();
        }

        // In the air without meaning to be (pushed, slipped): back towards where it stood.
        void Falling(ref PawnInput input, double T)
        {
            Intent = "떨어지는 중";
            leap = null;
            Vector3 to;
            if (lastDeck != null) to = lastDeck.At(lastDeck.Local(NearestLand(lastDeck, local)), T + .2);
            else if (lastNode >= 0) to = map.P[lastNode];
            else return;
            var v = Flat(to - feet) / .3f;
            if (lastDeck != null) v -= Flat(lastDeck.Vel(local, (long)Math.Floor(T / WayMap.Dt)));
            Steer(ref input, Vector3.ClampMagnitude(v, 3.4f));
        }

        static int NearestLand(Deck d, Vector3 at)
        {
            int best = d.Lands[0];
            float bd = float.MaxValue;
            for (int j = 0; j < d.Lands.Length; j++)
            {
                float q = (d.LandP[j] - at).sqrMagnitude;
                if (q < bd) { bd = q; best = d.Lands[j]; }
            }
            return best;
        }

        // ------------------------------------------------------------------ on a platform

        // The best next change off it: every one in the timetable from its piece in the next 18 s that it can walk to in time.
        void PlanDeck(double T)
        {
            long k0 = (long)Math.Floor(T / WayMap.Dt);
            int piece = deck.Comp[cell], spot = deck.CellSpot[cell];
            var old = leap;
            float best = WayMap.Far, keep = WayMap.Far;
            long at = -1;
            Hop pick = default;
            long end = Math.Min(k0 + 180, map.KSolved - 1), life = k0;
            int seen = 0, noWalk = 0, noGo = 0, noStand = 0;
            for (long k = k0 + 1; k <= end; k++)
            {
                float wait = (float)(k * (double)WayMap.Dt - T);
                if (wait >= best || !deck.Alive(piece, k)) break;
                life = k;
                int n = map.HopCount(k);
                for (int i = 0; i < n; i++)
                {
                    var x = map.HopAt(k, i);
                    if (x.From != deck.Id || deck.Comp[x.A] != piece) continue;
                    seen++;
                    float walk = DeckWalk(x.A) / WayMap.RunTop;
                    if (wait < walk + (x.How == WayMap.HopStep ? 0f : .25f)) { noWalk++; continue; }
                    float go;
                    if (x.To < 0) go = map.V[x.B] + .1f;
                    else
                    {
                        var b = map.Decks[x.To];
                        go = map.DeckGo(b, b.CellSpot[x.B], k + Mathf.CeilToInt((x.Air + WayMap.Settle) / WayMap.Dt));
                    }
                    if (go >= WayMap.Reached) { noGo++; continue; }
                    float total = wait + map.HopSeconds(x) + go;
                    if (total >= best + 1f) continue;
                    total += price(x, k);
                    if (old != null && old.FromId == x.From && old.ToId == x.To && Math.Abs(old.At - k * (double)WayMap.Dt) < .35) keep = Mathf.Min(keep, total);
                    if (total >= best) continue;
                    if (!StandsTill(x, k0, k)) { noStand++; continue; }
                    best = total;
                    pick = x;
                    at = k;
                }
            }
            if (old != null && keep < best + .8f) return;   // (what it waits for is still as good)
            leap = null;
            if (at < 0)
            {
                RestOnDeck(k0, spot, piece);
                float left = (life - k0) * WayMap.Dt;
                if (left < 6f && T >= stuckLine)
                {
                    stuckLine = T + 2.0;
                    world.Line("way_stuck")?.S("bot", name).I("sec", section).S("on", deck.M.Name).F("left_s", left, "0.#").I("seen", seen)
                         .I("no_walk", noWalk).I("no_go", noGo).I("no_stand", noStand).V("pos", feet).End();
                }
                if (left <= 3.5f) Bail(T);
                return;
            }
            var from = deck;
            leap = new Leap
            {
                From = from, Take = from.TakeOff(pick.A), How = pick.How, Timed = true, At = at * (double)WayMap.Dt, Since = T, Air = pick.Air, Need = pick.Speed,
                FromId = (short)from.Id, ToId = pick.To, Why = "ride", Climb = pick.How == WayMap.HopClimb,
            };
            if (pick.To >= 0) { leap.To = map.Decks[pick.To]; leap.Land = leap.To.Local(pick.B); }
            else { leap.NodeB = pick.B; leap.Land = map.P[pick.B]; }
            Ready(T);
        }

        // Its deck is about to go (into a tunnel, under the water) and no change is to be had: off it, to the nearest floor in reach.
        void Bail(double T)
        {
            int take = -1, to = -1;
            float best = float.MaxValue;
            foreach (int c in deck.Takes)
            {
                if (deck.Comp[c] != deck.Comp[cell]) continue;
                float walk = (deck.Local(c) - local).magnitude / WayMap.RunTop;
                var p = deck.At(deck.TakeOff(c), T + walk);
                int n = map.NodeNear(p + Flat(deck.Vel(deck.TakeOff(c), (long)Math.Floor(T / WayMap.Dt))) * .6f, 2.6f, 1.6f);
                if (n < 0 || map.V[n] >= WayMap.Reached) continue;
                float score = walk + Flat(map.P[n] - p).magnitude * .8f;
                if (score < best) { best = score; take = c; to = n; }
            }
            if (take < 0) return;
            leap = new Leap
            {
                From = deck, Take = deck.TakeOff(take), NodeB = to, Land = map.P[to], How = WayMap.HopJump, At = T, Since = T, Air = WayMap.FlightFlat,
                FromId = (short)deck.Id, ToId = -1, Why = "bail", Must = true,
            };
            resting = false;
            world.Line("way_bail")?.S("bot", name).I("sec", section).S("from", deck.M.Name).V("pos", feet).V("to", map.P[to]).End();
        }

        // Off a deck onto the floor in a hurry: the floor node its jump from here comes down on with the least own speed.
        void ReAimFloor(Leap l, Vector3 from, Vector3 carry)
        {
            int best = -1;
            float bd = float.MaxValue;
            var drift = Flat(carry) * WayMap.FlightFlat;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                for (float r = .8f; r <= 2.45f; r += .8f)
                {
                    int n = map.NodeNear(from + drift + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, .4f, 1.2f);
                    if (n < 0 || map.Edge[n] < .4f || map.V[n] >= WayMap.Reached) continue;
                    float score = Flat(map.P[n] - from - drift).magnitude / WayMap.FlightFlat + map.V[n] * .02f;
                    if (score < bd) { bd = score; best = n; }
                }
            }
            if (best >= 0) { l.NodeB = best; l.Land = map.P[best]; }
        }

        // Knocked down: what its map said about where it stood (were the dangers there seen?), for the log.
        void Hit()
        {
            int n = node >= 0 ? node : map.NodeNear(feet, .75f, .45f);
            if (n < 0) return;
            long k = (long)Math.Floor(now / WayMap.Dt);
            var marks = new System.Text.StringBuilder(16);
            for (long q = k; q <= k + 12; q++) marks.Append(map.HighAt(n, q) ? 'H' : map.Blocked(n, q) ? 'L' : '.');
            string step = "";
            if (plan.Ok)
                foreach (var s in plan.Path)
                    if (s.Node == n) { step = $"{s.At:0.##}/{s.Left:0.##}"; break; }
            world.Line("way_hit")?.S("bot", name).I("sec", section).S("marks", marks.ToString()).S("plan", !plan.Ok ? "none" : plan.Boards ? "board" : plan.Rests ? "rest" : "walk")
                 .F("plan_age", (float)(now - plan.T0), "0.##").S("at_node", step).S("leap", leap != null ? leap.Why : "").B("lost", Lost).B("on_deck", deck != null)
                 .F("sta", stamina, "0.##").V("pos", feet).End();
        }

        // Its own spot and the take-off stay fit to stand on until then (a ride into a tunnel is none).
        bool StandsTill(in Hop x, long k0, long k)
        {
            int s = deck.CellSpot[x.A];
            for (long q = Math.Max(k0, k - 6); q <= k; q += 2) if (!deck.Stands(s, q)) return false;
            return true;
        }

        // Nothing to change to yet: where on it the way on is shortest, or at least where one can stand the longest.
        void RestOnDeck(long k0, int spot, int piece)
        {
            float best = float.MaxValue;
            int pick = spot;
            for (int s = 0; s < deck.NS; s++)
            {
                if (deck.Comp[deck.SpotCell[s]] != piece) continue;
                float walk = DeckWalk(deck.SpotCell[s]) / WayMap.RunTop;
                long k = k0 + Mathf.CeilToInt(walk / WayMap.Dt);
                float go = map.DeckGo(deck, s, k);
                if (go >= WayMap.Reached)
                {
                    int j = 0;
                    while (j < 60 && deck.Stands(s, k + j)) j++;
                    go = 2000f - j;
                }
                go += walk + (deck.In[deck.SpotCell[s]] < .35f ? .5f : 0f);
                if (go < best) { best = go; pick = s; }
            }
            restLocal = deck.SpotP[pick];
            resting = true;
            Note("ride", deck.M.Name);
        }

        public void Summary(BotPlayLog line)
        {
            line?.I("way_plans", Plans).I("leaps", Leaps).I("lands", Lands).I("misses", Misses).I("cancels", Cancels).I("boards", Boards)
                .I("way_dives", Dives).I("climbs", Climbs).I("climbs_done", ClimbsDone)
                .I("own_line", OwnLineFrames).I("line_frames", LineFrames).I("looks", Looks).F("look_s", LookSeconds, "0.#").I("relooks", Relooks).I("relooks_shaken", ShakenLooks).F("relook_s", RelookSeconds, "0.#").I("late_add", lateAdd).I("margin_plans", MarginPlans).I("hurried_plans", HurriedPlans).I("dive_room_drop", DiveRoomDrop).I("dive_room_slope", DiveRoomSlope).I("timed_goes", TimedGoes).I("fumbles", Fumbles).F("sprint_use", sprintUse, "0.##").F("spell_off_s", SpellOffSeconds, "0").F("fumble", fumble, "0.###").I("rides", Rides).I("rides_done", RidesDone).I("pushes", Pushes).I("pushes_done", PushesDone).I("ropes", RopesTaken).I("ropes_done", RopesDone).I("rope_waits", RopeWaits).I("spot_moves", SpotMoves).I("holds", Holds).I("leap_climbs", LeapClimbs).I("rest_ticks", Rests).I("lost_steps", LostSteps).F("way_wait_s", WaitSeconds, "0.#").I("fidgets", Fidgets).I("rope_early", RopeEarlyStarts).I("link_restarts_held", LinkRestartsHeld);
            if (prepared == null || line == null) return;
            prepared.Summary(line);
            line.I("rt_helps", Helps).F("rt_help_s", HelpSeconds, "0.#");
        }
    }
}
