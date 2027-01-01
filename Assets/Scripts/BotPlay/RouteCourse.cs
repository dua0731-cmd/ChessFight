using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using On = ChessFight.BotPlay.RouteBook.On;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using Do = ChessFight.BotPlay.RouteBook.Do;

namespace ChessFight.BotPlay
{
    // A course's prepared ways in this match (R1152): its moving parts found by their names, and the one question every bot
    // asks - can this piece be gone along if it starts then? A piece was gone along once, at that match's clock; here the
    // parts stand elsewhere. The parts are functions of the clock, so the piece is looked at at the time asked: is the
    // platform it jumps to where the jump can reach it, and does nothing meet the body on the way. An answer holds for every
    // bot (kept by piece and tenth of a second).
    public sealed partial class RouteCourse
    {
        public const float Tick = .1f;                 // starts are asked for at these steps
        const int Kept = 384;                          // steps of answers a piece keeps (38 s: as long as a bot waits, RoutePilot.LongStill)
        const float Late = .14f;                       // and once more this much later: nobody is on time to the frame

        public readonly RouteBook Book;
        public readonly int Section;
        public readonly Vector3 Origin;
        readonly BotWorld world;
        readonly BotEyes eyes;
        readonly BotEyes.Mover[] parts;
        readonly List<WayDanger> dangers = new List<WayDanger>();
        readonly Ask[] asks;
        readonly Dictionary<long, List<Spot>> grid = new Dictionary<long, List<Spot>>();   // the still floor people stood on
        readonly Dictionary<BotEyes.Mover, List<Spot>> aboard = new Dictionary<BotEyes.Mover, List<Spot>>();   // and the parts that move
        public int Missing;                            // pieces with a part that is not there

        public struct Spot { public int Clip, Row; }

        // What a piece needs looked at.
        sealed class Ask
        {
            public bool Ready, Out, Glazed;            // (Out: a part of it is not in this match; Glazed: its squares are looked up)
            public float Into = -1f;                   // the speed it is come into with (-1: not looked at), and whether there is
            public bool Room, Deck;                    // floor behind it to run up from instead (Deck: looked at on a part that moves)
            public readonly List<BotEyes.Mover> Near = new List<BotEyes.Mover>();
            public readonly List<WayDanger> Threats = new List<WayDanger>();
            public List<(Square q, int row)> Glass;    // the guessing squares it treads on, and its last look there
            public List<Ride> Rides;                   // the ropes it swings on (RouteCourse.Ropes.cs)
            public List<Turn> Turns;                   // the wheels that carry it over (RouteCourse.Wheels.cs)
            public Dictionary<int, int> Same;          // its parts that look the same a part of a turn on: how many times in one (RouteCourse.Cogs.cs)
            public bool Plain;                         // nothing ever comes near it and it rides nothing: any time will do
            public double FreshAt = double.NegativeInfinity;   // when something over it last showed its warning
            public bool Tips;                          // a part near it answers to who is on it (the gallery's seesaw):
            public double TipsAt = double.NegativeInfinity;   // what was found is good for a moment only, since then
            public long[] When;
            public byte[] Is;
            public string[] Why;                       // (-botRouteWhy)
            public byte[] Needs;                       // its dives: 0 not looked at, 1 needed, 2 the floor goes on, 3 a jump alone gets there
            public byte[] Level;                       // its leaps: 0 not looked at, 1 over something, 2 the floor goes on under them
            public Vector3[] Down;                     // (3: where that jump comes down, the hips)
            public int[] Atop;                         // the look it got on top of a training knight at, for its looks on one
            public List<BotEyes.Mover> Knights;        // the ones near it, and what was known of them as its answers were found
            public int Knew;
            public bool Gripped;                       // Grip is looked up
            public Grip Grip;                          // the first wall it goes up by the hands (RouteCourse.Walls.cs)
        }

        // The frame's room for looking, in looks at one place (about 1.5 us each), for each sixtieth of a second that it is long: the
        // same in a simulated run and a real one, and on a slow PC and a quick one. (Counted by the frame alone, a host at 17 frames a
        // second left its bots under a third of their thoughts: in the user's match of 12-25 eight of nine stood at the start line for 6
        // to 8 s after the go.) Three times that in the first moments of a race, when all of them look for their way at once.
        public static int FrameLooks = 900;
        const float SlowestFrame = 6f, HurryFor = 2.5f, HurryBy = 3f;
        static float hurryTill = -1f;
        public static float FrameShare => Mathf.Clamp(Time.deltaTime * 60f, 1f, SlowestFrame) * (Time.time < hurryTill ? HurryBy : 1f);
        public static void Started() => hurryTill = Time.time + HurryFor;
        static int roomFrame = -1, room;
        public static long Looks;                      // (all of them, for the bench)

        public static bool Room()
        {
            if (roomFrame != Time.frameCount) { roomFrame = Time.frameCount; room = (int)(FrameLooks * FrameShare); }
            return room > 0;
        }

        static void Spend(int n)
        {
            Room();
            room -= n;
            Looks += n;
        }

        // -botRouteWhy: what kept the last piece asked for from going, for the lines of searches that found no way (route_none).
        public static readonly bool Explain = Array.IndexOf(BotPlayConfig.Args, "-botRouteWhy") >= 0;
        public string Why = "";

        float goalLow = float.MaxValue;               // the lowest height a piece ends at the exit at

        // Past the exit's line, and up where the exit is: a hall's lower floor may go on under it.
        public bool AtGoal(Vector3 hips, float before = 1f) => hips.z - Origin.z >= Book.ExitZ - before && (goalLow > 9000f || hips.y - Origin.y > goalLow - 1.5f);

        // Where across the exit the people went over it nearest to here (world x).
        public float OutAt(Vector3 hips)
        {
            float x = hips.x, least = float.MaxValue;
            foreach (var c in Book.Clips)
            {
                if (!c.Goal) continue;
                float at = c.R[c.R.Length - 1].P.x + Origin.x, d = Mathf.Abs(at - hips.x);
                if (d < least) { least = d; x = at; }
            }
            return x;
        }

        public RouteCourse(BotWorld world, PawnRushRound round, int section, RouteBook book, List<WayDanger> all)
        {
            this.world = world;
            eyes = world.Eyes;
            Section = section;
            Book = book;
            Origin = round.Sections[section].transform.position;
            var byName = new Dictionary<string, BotEyes.Mover>();
            var mine = new List<BotEyes.Mover>();
            eyes.InSection(section, mine);
            foreach (var m in mine) byName[eyes.PathOf(m) + "|" + m.Type] = m;
            parts = new BotEyes.Mover[book.Parts.Length];
            int lost = 0;
            string first = "";
            for (int i = 0; i < parts.Length; i++)
                if (!byName.TryGetValue(book.Parts[i] + "|" + book.Types[i], out parts[i])) { lost++; if (first.Length == 0) first = book.Parts[i]; }
            foreach (var d in all) if (d.Section == section) dangers.Add(d);
            FindGlass(round.Sections[section]);
            FindRopes(round.Sections[section]);
            FindWheels(round.Sections[section]);
            FindCars(round.Sections[section]);
            FindGates(round.Sections[section]);
            FindRollers(round.Sections[section]);
            FindBeads(round.Sections[section]);
            FindFlaps(round.Sections[section]);
            FindArches(round.Sections[section]);
            FindTowers(round.Sections[section]);
            FindLadders(round.Sections[section]);
            FindRobes(round.Sections[section]);
            Chargers = Mounts.Find(round.Sections[section]);
            Waiters = Trays.Find(round.Sections[section]);
            Stacks = Rows.Find(round.Sections[section]);
            Crossing = Boats.Find(round.Sections[section]);
            Dance = Waltz.Find(round.Sections[section]);
            Choc = Tiers.Find(round.Sections[section]);
            Winders = Drums.Find(round.Sections[section]);
            Sluices = Locks.Find(round.Sections[section], Origin);
            Files = Shelves.Find(round.Sections[section]);
            Portrait = Turnstile.Find(round.Sections[section]);
            Lanes = Frames.Find(round.Sections[section]);
            Watched = Keepers.Find(round.Sections[section], Origin, book.Stand);
            Store = PictureStore.Find(round.Sections[section], Origin, book.Stand);
            Bowl = Planets.Find(round.Sections[section]);
            Orrery = Globe.Find(round.Sections[section]);
            Train = Gears.Find(round.Sections[section], dangers);
            Lid = round.Sections[section].GetComponentInChildren<TelescopeCover>();
            Dipper = Handle.Find(round.Sections[section], dangers);
            Lights = Crowns.Find(round.Sections[section]);
            Hay = Bales.Find(round.Sections[section]);
            Domes = Dishes.Find(round.Sections[section]);
            Skate = Carousel.Find(round.Sections[section], Origin);
            Pans = Floes.Find(round.Sections[section], Origin);
            Roos = Pouches.Find(round.Sections[section], Origin);
            Table = Palms.Find(round.Sections[section], Origin);
            Stills = Steam.Find(round.Sections[section]);
            Beams = Gems.Find(round.Sections[section], Origin);
            FindPassages(round.Sections[section]);
            Storm = SiegeLadders.Find(round.Sections[section], Origin, book.Stand);
            FindTack(round.Sections[section]);
            FindFloors(round.Sections[section]);
            asks = new Ask[book.Clips.Length];
            for (int i = 0; i < asks.Length; i++) asks[i] = new Ask();
            foreach (var c in book.Clips) if (c.Goal) goalLow = Mathf.Min(goalLow, c.R[c.R.Length - 1].P.y);
            foreach (var c in book.Clips)
            {
                foreach (var x in c.R) if (x.Kind == On.Mover && (x.Part < 0 || parts[x.Part] == null || !parts[x.Part].Exact)) { asks[c.Index].Out = true; break; }
                if (!asks[c.Index].Out && (Thrown(c) || Bowl != null && Planets.Back(c, book.Stand))) asks[c.Index].Out = true;
                if (!asks[c.Index].Out) FindRides(c);
                if (asks[c.Index].Out) { Missing++; continue; }
                for (int r = 0; r < c.R.Length - 1; r += 4)
                {
                    if (c.R[r].Kind == On.Mover)
                    {
                        if (!aboard.TryGetValue(parts[c.R[r].Part], out var on)) aboard[parts[c.R[r].Part]] = on = new List<Spot>();
                        on.Add(new Spot { Clip = c.Index, Row = r });
                        continue;
                    }
                    if (c.R[r].Kind != On.Ground || c.R[r].Clear < 3f) continue;
                    // (got on to from a stand: with the run its next jump needs - none at a wheel, which is stood before)
                    if (RunTo(c, r, out float fast) < RunNeed(fast) && (r > 4 || c.Speed0 > 1.2f) && !NextTurn(c, r)) continue;
                    long key = Cell(c.R[r].P.x, c.R[r].P.z);
                    if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<Spot>();
                    list.Add(new Spot { Clip = c.Index, Row = r });
                }
            }
            FindCogs();
            toGo = new float[book.Clips.Length];
            more = new float[book.Clips.Length];
            for (int i = 0; i < more.Length; i++) more[i] = book.Clips[i].More;
            Reckon();
            Debug.Log($"[BotPlay] prepared ways: {book.Key}, {book.Clips.Length} pieces ({Missing} left out{(rides.Count > 0 ? $", {rides.Count} rides on {ropes.Count} ropes" : "")}{(turns > 0 ? $", {turns} on {wheels.Count} wheels" : "")}{(gates.Count > 0 ? $", {gates.Count} gates" : "")}{(Cogs > 0 ? $", {Cogs} more ways over gears" : "")}), {parts.Length} moving parts ({lost} not found{(lost > 0 ? ": " + first + " ..." : "")}), {dangers.Count} dangers");
        }

        public const float Accel = 11f;                // m/s2 a pawn gets up to its run by

        // Metres on its feet from a look to the next jump or dive of the piece (99: none), and how fast that is left at.
        public static float RunTo(Clip c, int r, out float fast)
        {
            fast = 0f;
            foreach (var a in c.Acts)
            {
                if (a.Row < r) continue;
                float m = 0f;
                for (int j = r + 1; j <= a.Row && j < c.R.Length; j++) { var d = c.R[j].P - c.R[j - 1].P; d.y = 0f; m += d.magnitude; }
                int b = Mathf.Max(0, a.Row - 3);
                if (a.Row > b)
                {
                    var d = c.R[a.Row].Kind == On.Mover && c.R[b].Kind == On.Mover ? c.R[a.Row].L - c.R[b].L : c.R[a.Row].P - c.R[b].P;
                    d.y = 0f;
                    fast = d.magnitude / ((a.Row - b) * RouteBook.Step);
                }
                return m;
            }
            return 99f;
        }

        public static float RunNeed(float fast) => fast < 1f ? 0f : fast * fast / (2f * Accel) + .2f;

        // The speed a piece has to be come into with, m/s along its first way: what its own first metres do not give for its
        // first jump (0: it can be begun from a stand). Pieces cut out of a run over the garden's stones begin so.
        public float Into(Clip c)
        {
            var a = asks[c.Index];
            if (a.Into >= 0f) return a.Into;
            if (a.Turns != null && a.Turns[0].Act == 0) { a.Room = true; return a.Into = 0f; }   // (at a wheel it is stood before)
            a.Into = Into(c, 0);
            a.Room = a.Into <= 0f;
            if (a.Room || c.R[0].Kind != On.Ground) return a.Into;
            // (or from further back, where there is floor for it - RoutePilot.RunUp)
            var at = Origin + c.R[0].P;
            var dir = Starts(c);
            float need = Mathf.Clamp(RunNeed(a.Into), .5f, 1.4f);
            a.Room = dir != Vector3.zero && Walk(at, at - dir * need) && Broad(at - dir * need);
            return a.Into;
        }

        // The same for a look further on.
        public static float Into(Clip c, int r)
        {
            float have = RunTo(c, r, out float fast), v2 = fast * fast - 2f * Accel * Mathf.Max(0f, have - .1f);
            return v2 > 1f ? Mathf.Sqrt(v2) : 0f;
        }

        // Is there floor to run up from? (On a part that moves its own, asked for as it stands at `now`: it goes nowhere without that.)
        public bool RunRoom(Clip c, double now)
        {
            float into = Into(c);
            var a = asks[c.Index];
            if (a.Room || c.R[0].Kind != On.Mover || a.Deck) return a.Room;
            a.Deck = true;
            return a.Room = RunBack(c, 0, now, Starts(c), into) > 0f;
        }

        // How far back from a look on a part that moves its floor goes, up to what a run to that speed takes, m (0: under .4).
        public float RunBack(Clip c, int r, double t, Vector3 dir, float fast)
        {
            var at = Place(c, r, t);
            if (dir != Vector3.zero) for (float back = Mathf.Clamp(RunNeed(fast), .5f, 1.4f); back >= .4f; back -= .2f) if (Decked(at, at - dir * back)) return back;
            return 0f;
        }

        // The way a piece begins (flat, one long; zero: standing).
        public static Vector3 Starts(Clip c)
        {
            for (int j = 2; j < Mathf.Min(c.R.Length, 16); j += 2)
            {
                var d = Flow(c, 0, j);
                if (d.magnitude > .12f) return d.normalized;
            }
            return Vector3.zero;
        }

        // The speed the person ended a piece with (flat, over what it stood on).
        public static Vector3 Ends(Clip c)
        {
            int b = c.R.Length - 1, a = Mathf.Max(0, b - 3);
            return a == b ? Vector3.zero : Flow(c, a, b) / ((b - a) * RouteBook.Step);
        }

        static Vector3 Flow(Clip c, int a, int b)
        {
            var d = c.R[a].Kind == On.Mover && c.R[b].Kind == On.Mover && c.R[a].Part == c.R[b].Part ? c.R[b].L - c.R[a].L : c.R[b].P - c.R[a].P;
            d.y = 0f;
            return d;
        }

        static long Cell(float x, float z) => ((long)Mathf.FloorToInt(x) << 32) ^ (uint)Mathf.FloorToInt(z);

        public BotEyes.Mover Part(int i) => i >= 0 ? parts[i] : null;
        public bool Out(Clip c) => asks[c.Index].Out;
        public bool Plain(Clip c) => Ready(c).Plain;
        // A piece up a wall whose holds come and go by the clock: it is climbed at the piece's own time (RoutePilot.OnTheClock).
        public bool ByTheClock(Clip c)
        {
            foreach (var d in Ready(c).Threats) if (d is TackDanger) return true;
            return false;
        }
        public List<BotEyes.Mover> Near(Clip c) => Ready(c).Near;

        // Where the hips are at a look that stands: on a part, where the part is at that time.
        public Vector3 Place(Clip c, int r, double t)
        {
            if (c.R[r].Kind != On.Mover) return Origin + c.R[r].P;
            var p = PartAt(c, r, t, t);
            return p.position + p.rotation * Local(c, r, p);
        }

        // The part a look is on at the time `when`, if that look falls on t. For all but the training knights the clock alone says
        // where it is; one of those goes by when the piece got on top of it.
        Pose PartAt(Clip c, int r, double t, double when)
        {
            var part = parts[c.R[r].Part];
            if (part.Knight == null) return eyes.PoseAt(part, when, out _);
            int on = Atop(c)[r];
            return eyes.KnightAt(part, when, on < 0 ? double.NaN : t - (r - on) * RouteBook.Step);
        }

        int[] Atop(Clip c)
        {
            var a = asks[c.Index];
            if (a.Atop != null) return a.Atop;
            a.Atop = new int[c.R.Length];
            int part = -1, on = -1, last = -99;
            for (int i = 0; i < c.R.Length; i++)
            {
                a.Atop[i] = -1;
                if (c.R[i].Kind != On.Mover || parts[c.R[i].Part].Knight == null) continue;
                if (c.R[i].Part != part || i - last > 20) { part = c.R[i].Part; on = -1; }
                last = i;
                if (on < 0 && BotEyes.Atop(c.R[i].L - Vector3.up * Book.Stand)) on = i;
                a.Atop[i] = on;
            }
            return a.Atop;
        }

        // The same, a step aside of it in the part's directions.
        public Vector3 Place(Clip c, int r, double t, Vector3 aside)
        {
            if (c.R[r].Kind != On.Mover) return Origin + c.R[r].P + aside;
            var p = PartAt(c, r, t, t);
            return p.position + p.rotation * (Local(c, r, p) + aside);
        }

        // Where the hips are at any look, the piece's first at t0. Between two supports the record's own flight, drawn over to
        // where the two are now.
        public Vector3 At(Clip c, int r, double t0)
        {
            int h = c.HopAt[r];
            if (h < 0) return Place(c, r, t0 + r * RouteBook.Step);
            var hop = c.Hops[h];
            if (!hop.Moving) return Origin + c.R[r].P;
            var a = Place(c, hop.A, t0 + hop.A * RouteBook.Step) - Origin - c.R[hop.A].P;
            var b = Place(c, hop.B, t0 + hop.B * RouteBook.Step) - Origin - c.R[hop.B].P;
            return Origin + c.R[r].P + Vector3.Lerp(a, b, (r - hop.A) / (float)(hop.B - hop.A));
        }

        // The wall a leap of the piece goes up by the hands: where the hips were as the hands took it, and the way into it (flat,
        // one long) - on a part that moves (the banquet's waiters) as that part stands at t.
        public void Wall(Clip c, in RouteBook.Act a, double t0, double t, out Vector3 at, out Vector3 into)
        {
            int land = Mathf.Min(a.Land, c.R.Length - 1);
            var w = c.R[a.Wall];
            at = At(c, a.Wall, t0);
            var keys = new Vector3(w.Mx, 0f, w.Mz);
            if (keys.sqrMagnitude < .04f) keys = new Vector3(Mathf.Sin(w.Aim * Mathf.Deg2Rad), 0f, Mathf.Cos(w.Aim * Mathf.Deg2Rad));
            if (c.R[land].Kind == On.Mover)
            {
                var part = parts[c.R[land].Part];
                var was = eyes.PoseAt(part, t0 + a.Wall * RouteBook.Step, out _);
                var l = Quaternion.Inverse(was.rotation) * (at - was.position);
                var p = eyes.PoseAt(part, t, out _);
                at = p.position + p.rotation * l;
                into = p.rotation * (c.R[land].L - l);
                keys = p.rotation * (Quaternion.Inverse(was.rotation) * keys);
            }
            else into = c.R[land].Stands ? Origin + c.R[land].P - at : keys;
            into.y = 0f;
            if (into.magnitude < .2f) { into = keys; into.y = 0f; }
            into = into.sqrMagnitude > 1e-6f ? into.normalized : Vector3.forward;
        }

        // The rolls of a stair (RollingSpawner): where each one is at any time is written down beforehand, and its danger knows it
        // (RollDanger). Its body, watched and guessed at, would lie on past the grate it sinks into and in the lane it came down
        // last: the vault's ramp was shut to its bots 16 s longer than it is (12-24). The balls on their chains the same: they swing
        // by the clock (PendulumDanger), but guessed at from watching they were now here and now there, and the stair hall's bots
        // called off what they had chosen just as they set out (15 of 72 s of one match, 12-25).
        readonly Dictionary<BotEyes.Mover, bool> rolls = new Dictionary<BotEyes.Mover, bool>();

        bool Rolls(BotEyes.Mover m)
        {
            if (m.Exact) return false;
            if (!rolls.TryGetValue(m, out bool known))
                rolls[m] = known = m.Root != null && (m.Root.GetComponentInParent<RollingSpawner>(true) != null && dangers.Exists(d => d is RollDanger)
                    || dangers.Exists(d => d is PendulumDanger && d.Root != null && m.Root.IsChildOf(d.Root)));
            return known;
        }

        Ask Ready(Clip c)
        {
            var a = asks[c.Index];
            if (a.Ready) return a;
            a.Ready = true;
            if (a.Out) return a;
            bool rides = false;
            var box = new Bounds();
            bool any = false;
            void Take(Vector3 p) { if (any) box.Encapsulate(p); else { box = new Bounds(p, Vector3.zero); any = true; } }
            foreach (var x in c.R)
            {
                if (x.Kind == On.Mover) { rides = true; Take(parts[x.Part].Swept.min); Take(parts[x.Part].Swept.max); }
                else Take(Origin + x.P);
            }
            box.Expand(new Vector3(1.6f, 1.6f, 1.6f));
            foreach (var m in eyes.Movers)
            {
                if (m.Section != Section || m.Dead || !m.HasSwept || m.Shapes.Length == 0 || !m.Swept.Intersects(box)) continue;
                if (a.Turns != null && a.Turns.Exists(x => m.Body != null && m.Body.transform == x.Wheel.Body)) continue;   // (held, not run into)
                if (Skate != null && m.Obs == Skate.Frame) continue;               // (hung from, not run into: over everybody's head on foot)
                // (floor side by side: when one of them strikes, and how far, is known exactly, WayBlink. As a mover as fast as its
                // lift it met whoever ran up to its edge, at every moment)
                if (m.Obs is BeamBoard) continue;
                if (LetsBy(m)) continue;                                           // (pushed open: RoutePilot.Gates.cs; or opens by itself)
                if (roundTops.Contains(m)) continue;                               // (it is where it was for the record, however it turns)
                if (Rolls(m)) continue;
                // (near one of its looks, not only its box; a piece on a part: the box will do)
                bool near = rides;
                for (int r = 0; r < c.R.Length && !near; r += 2) near = m.Swept.SqrDistance(Origin + c.R[r].P - Vector3.up * (Book.Stand - .5f)) < .8f * .8f;
                if (!near) continue;
                a.Near.Add(m);
                a.Tips |= m.Tips;
                if (m.Knight != null) (a.Knights ?? (a.Knights = new List<BotEyes.Mover>())).Add(m);
            }
            foreach (var d in dangers)
            {
                if (!d.RouteBox.Intersects(box)) continue;
                bool near = rides;
                for (int r = 0; r < c.R.Length && !near; r += 2) near = d.RouteBox.SqrDistance(Origin + c.R[r].P) < 1.2f * 1.2f;
                if (near) a.Threats.Add(d);
            }
            a.Plain = !rides && a.Near.Count == 0 && a.Threats.Count == 0 && a.Rides == null;
            GlassOf(c);
            if (!a.Plain) { a.When = new long[Kept]; a.Is = new byte[Kept]; for (int i = 0; i < Kept; i++) a.When[i] = long.MinValue; }
            return a;
        }

        const double TipsFor = .7;                     // s an answer holds beside a part that answers to who is on it

        // Can the piece be gone along with its first look at t0 (to the tenth of a second)?
        public bool Open(Clip c, double t0)
        {
            var a = Ready(c);
            if (a.Out || a.Glass != null && Gives(a, 0) || a.Rides != null && !Swings(a, 0, t0, .13)) { if (Explain) Why = "square or rope"; return false; }
            if (a.Plain) return true;
            bool anew = a.Tips && !(ObstacleClock.Now - a.TipsAt < TipsFor && ObstacleClock.Now >= a.TipsAt);
            if (anew) a.TipsAt = ObstacleClock.Now;
            if (a.Knights != null)
            {
                int know = 0;
                foreach (var m in a.Knights) know += eyes.Stir(m);
                anew |= know != a.Knew;
                a.Knew = know;
            }
            if (anew) for (int j = 0; j < Kept; j++) a.When[j] = long.MinValue;
            long k = (long)Math.Round(t0 / Tick);
            int i = (int)((k % Kept + Kept) % Kept);
            if (a.When[i] == k) { if (Explain) Why = a.Why[i]; return a.Is[i] == 1; }
            bool yes = Look(c, a, 0, k * (double)Tick) && Look(c, a, 0, k * (double)Tick + Late, late: true);
            a.When[i] = k;
            a.Is[i] = (byte)(yes ? 1 : 0);
            if (Explain) (a.Why ?? (a.Why = new string[Kept]))[i] = Why;
            return yes;
        }

        // The rest of it from look `from` on, `most` looks at the most (a bot under way that is off its time).
        public bool Still(Clip c, int from, double t0, int most = 1000)
        {
            var a = Ready(c);
            return !a.Out && (a.Glass == null || !Gives(a, from)) && (a.Rides == null || Swings(a, from, t0, .3)) && (a.Plain || Look(c, a, from, t0, most, true) && Look(c, a, from, t0 + .08, most, true));
        }

        // Is the next support where the jump of the record comes down? (under way: as far off as steering in the air makes good.
        // A bot 0.08 s late was sent back at the edge for 0.36 m on a tray 3 m wide, 29 of 30 times at the banquet's waiters,
        // 12-24; a start is still chosen where it fits closely)
        public bool Fits(Clip c, in RouteBook.Hop h, double t0, bool underWay = false)
        {
            if (!h.Moving || Along(c, h, t0)) return true;
            var rec = c.R[h.B].P - c.R[h.A].P;
            var d = Place(c, h.B, t0 + h.B * RouteBook.Step) - Place(c, h.A, t0 + h.A * RouteBook.Step) - rec;
            float up = d.y;
            // (what tips with whoever is on it never stands as it did for the record: can that step be taken, up or down?)
            if (Tips(c, h.A) || Tips(c, h.B))
            {
                float rise = rec.y + up;
                return rise > -1.7f && rise < (h.Jumps ? .8f : .3f) && new Vector2(d.x, d.z).magnitude < .8f;
            }
            d.y = 0f;
            rec.y = 0f;
            if (!h.Jumps) return d.magnitude < .28f && Mathf.Abs(up) < .22f;
            float len = rec.magnitude;
            if (up > .2f || up < -1.2f) return false;
            if (underWay && d.magnitude < .9f && (rec + d).magnitude < Mathf.Max(len + .3f, 3.2f * (h.B - h.A) * RouteBook.Step - .15f)) return true;
            if (len < .6f) return d.magnitude < .45f;
            var dir = rec / len;
            float on = Vector3.Dot(d, dir), side = (d - dir * on).magnitude;
            return on < .3f && on > -Mathf.Min(1f, len * .45f) && side < Mathf.Min(.7f, len * .3f);
        }

        bool Tips(Clip c, int r) => c.R[r].Kind == On.Mover && parts[c.R[r].Part].Tips;

        // Thrown on to a part that moves the person slid along on it and got up there: is its top under the body from the moment it
        // comes down? By the place it gets up at alone, bots threw themselves at the wardrobe's shears while the arm was still a
        // metre away (11 of a match's 88 falls, 12-24). Asked with a ray where the part stands just now.
        bool Slides(Clip c, in RouteBook.Hop h, double t0, bool underWay)
        {
            var m = parts[c.R[h.B].Part];
            // (the gallery's boards lie end to end, a slide goes over two of them: which of them are there at that time is
            // asked look by look, Threat. Asked for the one alone it gets up on, no dive over their gap was ever open, 12-24)
            if (m.Root == null || m.Obs is BeamBoard) return true;
            var way = c.R[h.B].P - c.R[h.Slide].P;
            var side = Vector3.Cross(Vector3.up, new Vector3(way.x, 0f, way.z).normalized) * .2f;
            for (int r = h.Slide; r < h.B; r += 3)
            {
                var p = eyes.PoseAt(m, t0 + r * RouteBook.Step, out _);
                var at = Quaternion.Inverse(p.rotation) * (At(c, r, t0) - p.position);
                for (int k = -1; k <= 1; k++)
                {
                    if (underWay && k != 0) continue;
                    Spend(1);
                    var q = m.Root.position + m.Root.rotation * (at + Quaternion.Inverse(p.rotation) * (side * k)) + Vector3.up * .3f;
                    if (!eyes.StandsOn(q, Book.Stand + .8f, out _, out var on, out _) || on != m) return false;
                }
            }
            return true;
        }

        bool Look(Clip c, Ask a, int from, double t0, int most = 1000, bool underWay = false, bool late = false)
        {
            int looks = 0;
            foreach (var h in c.Hops)
            {
                if (h.B <= from) continue;
                if (h.B > from + most) break;
                looks++;
                if (!Fits(c, h, t0, underWay)) { Spend(looks); if (Explain) Why = "lands off " + h.B; return false; }
                if (h.Slide > from && !Slides(c, h, t0, underWay)) { Spend(looks); if (Explain) Why = "nothing under it " + h.Slide; return false; }
            }
            if (c.HeldBy != null)
                foreach (var x in c.Acts)
                    if (x.Climbs && x.Held > 0 && x.Wall > from && x.Wall < from + most && !Holds(c, x, t0, late ? 3f : underWay ? 2.4f : .8f)) { Spend(looks); if (Explain) Why = "no hold " + x.Wall; return false; }
            int end = Mathf.Min(c.R.Length, from + most);
            bool tops = a.Same != null;
            float over = 0f;
            for (int r = from + (from & 1); r < end; r += 2)
            {
                looks++;
                var kind = c.R[r].Kind;
                double t = t0 + r * RouteBook.Step;
                if (tops && Outrun(c, r, t, ref over)) { Spend(looks); if (Explain) Why = "turns away " + r; return false; }
                var feet = At(c, r, t0) - Vector3.up * Book.Stand;
                bool low = kind == On.Dive || kind == On.Up;
                var on = kind == On.Mover ? parts[c.R[r].Part] : c.HeldBy != null && c.HeldBy[r] > 0 ? parts[c.HeldBy[r] - 1] : null;
                var m = a.Near.Count > 0 ? eyes.Meets(a.Near, feet, t, BotEyes.RouteRadius, low ? BotEyes.DiveHeight : BotEyes.BodyHeight, on) : null;
                if (m != null && !Harmless(c, r, m, t0)) { Spend(looks); if (Explain) Why = "meets " + m.Name + " " + r; return false; }
                if (a.Threats.Count > 0 && Threat(a, c, r, feet, t)) { Spend(looks); if (Explain) Why = "threat " + threatOf + " " + r; return false; }
            }
            Spend(looks);
            return true;
        }

        // From a part back onto the same one: a body takes the speed of what it stood on along through the air, and hands move with
        // what they hold (RagdollPawn.carryVel, climbSurfaceVel). Only what the part does other than go on as it went puts such a
        // leap off, and nothing a climb - measured in the world, the ladders inside the rampart's siege towers were open only
        // while a tower stood, and bots knocked off them rode to and fro below for minutes (12-24).
        bool Along(Clip c, in RouteBook.Hop h, double t0)
        {
            if (c.R[h.A].Kind != On.Mover || c.R[h.B].Kind != On.Mover || c.R[h.A].Part != c.R[h.B].Part) return false;
            for (int j = h.A + 1; j < h.B; j++) if (c.R[j].Kind == On.Climb) return true;
            float secs = (h.B - h.A) * RouteBook.Step;
            if (secs > 1.2f) return false;
            double t = t0 + h.A * RouteBook.Step;
            var p = PartAt(c, h.A, t, t);
            var q = PartAt(c, h.A, t, t + secs);
            var l = Local(c, h.A, p);
            var off = q.position + q.rotation * l - p.position - p.rotation * l;
            float up = off.y;
            off = new Vector3(off.x, 0f, off.z) - Carries(c, h.A, t) * secs;
            return off.magnitude < .3f && Mathf.Abs(up) < .25f;
        }

        // The part that touched the person at that moment too, and did nothing: what is stepped over, leant on, landed on.
        const float ComesDown = .25f;                  // m that a part lands on them rather than they on it

        bool Harmless(Clip c, int r, BotEyes.Mover m, double t0)
        {
            // (landed on: thrown at it, a body lies along the way and meets its edge up to .4 s before it is down. Not one that is
            // still on its own way down there: fourteen times in two matches bots jumped in under the carriage yard's log raft as its
            // crane set it down, 12-26)
            if (c.HopAt[r] >= 0)
            {
                int b = c.Hops[c.HopAt[r]].B;
                if (b - r <= 8 && c.R[b].Kind == On.Mover && parts[c.R[b].Part] == m)
                    return eyes.PoseAt(m, t0 + r * RouteBook.Step, out _).position.y - eyes.PoseAt(m, t0 + b * RouteBook.Step, out _).position.y < ComesDown;
            }
            for (int j = Mathf.Max(0, r - 3); j <= r + 3 && j < c.R.Length; j++)
            {
                if (c.R[j].Hit >= 0 && parts[c.R[j].Hit] == m) return true;
                if (c.R[j].Kind == On.Mover && parts[c.R[j].Part] == m) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ what has no collider to run into (WayDanger)

        sealed class SpotMarks : IRouteMarks
        {
            public Vector3 Feet;
            public bool High, Hit;                     // (High: in a jump, over what a jump clears)
            public bool Air { get; set; }              // (off the floor at all)
            public bool Hands { get; set; }            // (on a wall)
            public bool Mild { get; set; }             // (what only shoves is nothing)
            public int Marks;                          // the volumes looked at since somebody set it to 0
            const float Body = .3f;
            public void Disc(Vector3 centre, float radius, float up, float down, bool low, float inner = 0f)
            {
                Marks++;
                if (Hit || (low && High) || Feet.y < centre.y - down || Feet.y > centre.y + up) return;
                float x = Feet.x - centre.x, z = Feet.z - centre.z, d = Mathf.Sqrt(x * x + z * z);
                Hit = d < radius + Body && (inner <= 0f || d > inner - Body);
            }
            public void Box(Vector3 centre, Quaternion rotation, Vector3 half, bool low)
            {
                Marks++;
                if (Hit || (low && High)) return;
                var l = Quaternion.Inverse(rotation) * (Feet + Vector3.up * .5f - centre);
                Hit = Mathf.Abs(l.x) < half.x + Body && Mathf.Abs(l.y) < half.y + .45f && Mathf.Abs(l.z) < half.z + Body;
            }
            public void Ball(Vector3 centre, float radius, bool low)
            {
                Marks++;
                if (Hit || (low && High)) return;
                float y = Mathf.Clamp(centre.y, Feet.y + .2f, Feet.y + .9f);
                Hit = (new Vector3(Feet.x, y, Feet.z) - centre).magnitude < radius + Body;
            }
            public void Where(Bounds area, Func<Vector3, bool> hit, bool low)
            {
                Marks++;
                if (Hit || (low && High) || !area.Contains(Feet)) return;
                Hit = hit(Feet);
            }
        }

        readonly SpotMarks spot = new SpotMarks();

        // (half: s either side of t that count - a meteor lands in one step, and a look every fifth of a second went past it)
        bool Threat(Ask a, Clip c, int r, Vector3 feet, double t, double half = .06)
        {
            int h = c.HopAt[r];
            bool air = c.R[r].Kind == On.Air || c.R[r].Kind == On.Dive && !(h >= 0 && c.Hops[h].Slide > 0 && r >= c.Hops[h].Slide + 2);
            return Threat(a.Threats, h >= 0 && feet.y - Mathf.Min(c.R[c.Hops[h].A].P.y, c.R[c.Hops[h].B].P.y) - Origin.y + Book.Stand > .6f, feet, t, air, c.R[r].Kind == On.Climb, half);
        }

        bool Threat(List<WayDanger> list, bool high, Vector3 feet, double t, bool air = false, bool hands = false, double half = .06)
        {
            spot.Feet = feet;
            spot.Hit = false;
            spot.High = high;
            spot.Air = air;
            spot.Hands = hands;
            foreach (var d in list)
            {
                if (d.RouteBox.SqrDistance(feet) > .5f) continue;
                try
                {
                    d.MarkRoute(spot, t, half);
                    if (!spot.Hit && d.KnownUntil >= t - half) d.MarkKnown(spot, t, half);
                }
                catch (Exception e) { Broken(d, e); return false; }
                if (spot.Hit) { if (Explain) threatOf = d.Type + " " + d.Name; return true; }
            }
            return false;
        }

        string threatOf = "";

        double brokenAt = double.NegativeInfinity;
        void Broken(WayDanger d, Exception e)
        {
            double now = ObstacleClock.Now;
            if (now < brokenAt + 5.0) return;
            brokenAt = now;
            Debug.LogWarning("[BotPlay] prepared ways: " + d.Type + " " + d.Name + ": " + e.GetType().Name + ": " + e.Message);
        }

        // ------------------------------------------------------------------ the guessing squares (GuessBridge)

        // Rows of two that look alike, one of which gives way: which one is not known till somebody has stood on one or
        // fallen through the other (as WayMap.WatchGlass; nobody looks it up). The kitchen's roasts are the same, two on a
        // rack: a swung one hangs pale side up, a crossed good one shines (LooseRoasts; 48 throws at one of them, 12-24).
        sealed class Square
        {
            public Collider Box;
            public Bounds Over;
            public Square Other;
            public int State;                          // 0 not known, 1 holds, 2 gives way
            public LooseRoasts Roasts;
            public int Gap, Lane;
            public bool SeenLoose => Roasts.Swung(Gap, Lane) || Roasts.Crossed(Gap, 1 - Lane);
            public WardrobeDoors Doors;                // (a wardrobe on the terraces: RouteCourse.Closets.cs)
            public BuckingKnights Saddles;             // (a knight on the stables' bridge: RouteCourse.Saddles.cs)
            public TubeWorks Tubes;                    // (a mouth of the cabinet's tubes: RouteCourse.Tubes.cs)
            public GameObject Leaf, Torn;              // (a portrait of the gallery's rooms, what it shows once it is known: RouteCourse.Portraits.cs)
            public int Room, Storey;
            public bool Known => Doors != null || Saddles != null || Tubes != null || Leaf != null;   // the device itself tells, not who stands where
        }
        readonly List<Square> glass = new List<Square>();
        readonly Dictionary<SmartBot, (Square on, double since)> standing = new Dictionary<SmartBot, (Square, double)>();

        void FindGlass(PawnRushSection section)
        {
            Square Of(GameObject o)
            {
                var box = o != null ? o.GetComponent<Collider>() : null;
                if (box == null) return null;
                var b = box.bounds;
                return new Square { Box = box, Over = new Bounds(new Vector3(b.center.x, b.max.y + .6f, b.center.z), new Vector3(b.size.x + .1f, 1.4f, b.size.z + .1f)) };
            }
            foreach (var bridge in section.GetComponentsInChildren<GuessBridge>(true))
                for (int row = 0; row < bridge.Rows; row++)
                {
                    Square a = Of(bridge.LeftAt(row)), b = Of(bridge.RightAt(row));
                    if (a == null || b == null) continue;
                    a.Other = b;
                    b.Other = a;
                    glass.Add(a);
                    glass.Add(b);
                }
            FindClosets(section);
            FindSaddles(section);
            FindTubes(section);
            FindPortraits(section);
            foreach (var roasts in section.GetComponentsInChildren<LooseRoasts>(true))
            {
                var meat = WayDangers.Read<Collider[]>(roasts, "meat");
                for (int gap = 0; gap < roasts.Gaps && gap * 2 + 1 < meat.Length; gap++)
                {
                    Square a = meat[gap * 2] != null ? Of(meat[gap * 2].gameObject) : null, b = meat[gap * 2 + 1] != null ? Of(meat[gap * 2 + 1].gameObject) : null;
                    if (a == null || b == null) continue;
                    a.Other = b;
                    b.Other = a;
                    a.Roasts = b.Roasts = roasts;
                    a.Gap = b.Gap = gap;
                    b.Lane = 1;
                    glass.Add(a);
                    glass.Add(b);
                }
            }
        }

        List<(Square q, int row)> GlassOf(Clip c)
        {
            var a = asks[c.Index];
            if (a.Glazed || glass.Count == 0) return a.Glass;
            a.Glazed = true;
            var mouth = MouthOf(c, out int into);
            if (mouth != null) a.Glass = new List<(Square, int)> { (mouth, into) };
            foreach (var q in glass)
                for (int r = q.Tubes != null ? -1 : c.R.Length - 1; r >= 0; r--)
                    if ((c.R[r].Kind == On.Ground || q.Known) && q.Over.Contains(Origin + c.R[r].P))
                    {
                        if (a.Glass == null) a.Glass = new List<(Square, int)>();
                        a.Glass.Add((q, r));
                        break;
                    }
            return a.Glass;
        }

        static bool Gives(Ask a, int from)
        {
            foreach (var (q, row) in a.Glass) if (row >= from && q.State == 2) return true;
            return false;
        }

        // One of the squares it has yet to tread on from there is known to give way.
        public bool GivesWay(Clip c, int from) => glass.Count > 0 && GlassOf(c) != null && Gives(asks[c.Index], from);

        // Squares it treads on that nobody knows yet: the seconds they may cost it.
        public float Guesses(Clip c)
        {
            var on = GlassOf(c);
            float s = 0f;
            if (on != null) foreach (var (q, _) in on) if (q.State == 0) s += q.Doors != null || q.Tubes != null ? 3f : 1.5f;
            return s;
        }

        void Tell(Square q, int state)
        {
            if (q.State == state) return;
            q.State = state;
            stale = true;
            world.Line("route_glass")?.I("sec", Section).I("square", glass.IndexOf(q)).S("is", state == 1 ? "holds" : "gives").End();
        }

        void WatchGlass(double now)
        {
            if (glass.Count == 0) return;
            WatchClosets();
            WatchSaddles();
            WatchTubes();
            WatchPortraits();
            foreach (var q in glass) if (q.State != 2 && !q.Known && (q.Roasts != null ? q.SeenLoose : !q.Box.enabled)) { Tell(q, 2); Tell(q.Other, 1); }
            foreach (var b in world.Bots)
            {
                if (b.Pawn == null || b.Pawn.Hips == null) continue;
                Square on = null;
                if (b.Pawn.Grounded) foreach (var q in glass) if (!q.Known && q.Box.enabled && q.Over.Contains(b.Pawn.Hips.position)) { on = q; break; }
                if (on == null) { standing.Remove(b); continue; }
                if (!standing.TryGetValue(b, out var s) || s.on != on) { standing[b] = (on, now); continue; }
                if (on.State == 0 && on.Roasts == null && now - s.since > .3) { Tell(on, 1); Tell(on.Other, 2); }
            }
        }

        double nextFresh = double.NegativeInfinity;

        // When something over the piece last showed that it is coming down.
        public double FreshAt(Clip c) => asks[c.Index].FreshAt;

        // Every 0.1 s: what has just shown its warning. The answers of the pieces under it are asked again.
        public void Watch(double now)
        {
            Sift();
            if (now < nextFresh && now > nextFresh - 1.0) return;
            nextFresh = now + .1;
            WatchGlass(now);
            WatchRopes(now);
            if (stale && (now > reckoned + 2.0 || now < reckoned)) { reckoned = now; Reckon(); }
            foreach (var d in dangers)
            {
                int n;
                try { n = d.Fresh(now); }
                catch (Exception e) { Broken(d, e); continue; }
                if (n <= 0) continue;
                foreach (var a in asks)
                    if (a.Ready && a.Threats.Contains(d)) { a.FreshAt = now; for (int i = 0; i < Kept; i++) a.When[i] = long.MinValue; }
            }
        }

        // ------------------------------------------------------------------ how far it still is, and which pieces go wrong

        // The book's own numbers are for the course as it was in the records. Here: only the pieces this match has (a part left
        // out, a square known to give way), and each as dear as the bots have found it - in the runs before (the book's More)
        // and in this match, all of them together: a jump that three bots missed is not tried by the other nine as well.
        const float Swap = .6f;                        // s for each step from one support to the next (as build_routes.py)
        const float None = 9999f;
        readonly float[] toGo, more;
        bool stale;
        double reckoned = double.NegativeInfinity;

        // Seconds from a piece's end to the course's end by the best chain from there.
        public float ToGo(Clip c) => toGo[c.Index];
        // Seconds a piece costs over what it takes.
        public float More(Clip c) => more[c.Index];

        // How a try at a piece went: 0 well, else the seconds that were lost by it.
        public void Went(Clip c, float cost)
        {
            float was = more[c.Index], least = c.More;
            float is_ = cost <= 0f ? least + (was - least) * .65f : Mathf.Min(least + 9f, was + cost);
            more[c.Index] = is_;
            if (Mathf.Abs(is_ - was) > .3f) stale = true;
        }

        float Whole(Clip c)
        {
            float s = c.Seconds + more[c.Index];
            foreach (var h in c.Hops) if (h.Moving) s += Swap;
            return s + Guesses(c);
        }

        List<(int from, float link)>[] into;           // the pieces that go on into a piece
        readonly List<(float s, int c)> heap = new List<(float, int)>();

        void Push(float s, int c)
        {
            heap.Add((s, c));
            int i = heap.Count - 1;
            while (i > 0 && heap[(i - 1) / 2].s > heap[i].s) { (heap[i], heap[(i - 1) / 2]) = (heap[(i - 1) / 2], heap[i]); i = (i - 1) / 2; }
        }

        (float s, int c) Pop()
        {
            var top = heap[0];
            heap[0] = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            for (int i = 0; ;)
            {
                int a = 2 * i + 1, m = i;
                if (a < heap.Count && heap[a].s < heap[m].s) m = a;
                if (a + 1 < heap.Count && heap[a + 1].s < heap[m].s) m = a + 1;
                if (m == i) return top;
                (heap[i], heap[m]) = (heap[m], heap[i]);
                i = m;
            }
        }

        // From the pieces that reach the end back over whoever goes on into them.
        void Reckon()
        {
            stale = false;
            var all = Book.Clips;
            if (into == null)
            {
                into = new List<(int, float)>[all.Length];
                foreach (var c in all)
                    for (int i = 0; i < c.Next.Length; i++) (into[c.Next[i]] = into[c.Next[i]] ?? new List<(int, float)>()).Add((c.Index, c.Link[i]));
            }
            Reckon(0f);
            if (Enters()) return;
            // No chain of pieces gets through as this match is (the stair hall's glass, 12-24: 68 of its 128 patterns had none,
            // and all twelve bots lost their way wherever they were the moment the sixth square was known). The pieces up to
            // the hole still count: whatever is shut is reckoned as if it could be gone at Hole seconds more, but nobody takes
            // it - there the live ways get the bot over, and it joins the pieces again behind.
            Reckon(Hole);
            if (!Enters()) Span();                     // (no pieces at all somewhere: RouteCourse.Holes.cs)
            for (int i = 0; i < all.Length; i++) if (Shut(all[i])) toGo[i] = None;
            if (!holed) { holed = true; world.Line("route_hole")?.I("sec", Section).S("shut", Explain ? ShutOnes() : "").End(); }
        }

        // (-botRouteWhy) The pieces that are shut in this match, and what shuts them.
        string ShutOnes()
        {
            var by = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
            foreach (var c in Book.Clips)
            {
                if (!Shut(c)) continue;
                string why = !Out(c) ? ShutRide(c) ? "its rope falls" : "square" : "no hold";
                foreach (var x in c.R)
                    if (x.Kind == On.Mover && (x.Part < 0 || parts[x.Part] == null || !parts[x.Part].Exact)) { why = x.Part < 0 ? "no part" : (parts[x.Part] == null ? "not here: " : "not by the clock: ") + Book.Parts[x.Part]; break; }
                if (!by.TryGetValue(why, out var l)) by[why] = l = new List<int>();
                l.Add(c.Index);
            }
            var o = new System.Text.StringBuilder();
            foreach (var (why, l) in by) o.Append(why).Append(' ').Append(string.Join(",", l)).Append("; ");
            return o.ToString();
        }

        const float Hole = 20f;
        bool holed;
        List<int> entry;                               // the pieces that set off where the course begins

        bool Shut(Clip c) => Out(c) || GlassOf(c) != null && Gives(asks[c.Index], 0) || ShutRide(c);

        // Is there a chain from the course's beginning to its end?
        bool Enters()
        {
            if (entry == null)
            {
                entry = new List<int>();
                float z = float.MaxValue;
                foreach (var c in Book.Clips) z = Mathf.Min(z, c.R[0].P.z);
                foreach (var c in Book.Clips) if (c.R[0].P.z < z + 5f) entry.Add(c.Index);
            }
            foreach (int i in entry) if (toGo[i] < None) return true;
            return false;
        }

        // over: s more for a piece that is shut (0: it is not counted at all).
        void Reckon(float over)
        {
            var all = Book.Clips;
            for (int i = 0; i < toGo.Length; i++) toGo[i] = None;
            PassedAnew();
            heap.Clear();
            float Cost(Clip c) => Whole(c) + (over > 0f && Shut(c) ? over : 0f);
            foreach (var c in all) if (c.Goal && (over > 0f || !Shut(c))) { toGo[c.Index] = 0f; Push(Cost(c), c.Index); }
            while (heap.Count > 0)
            {
                var (s, i) = Pop();
                if (s > Cost(all[i]) + toGo[i] + .001f || into[i] == null) continue;
                foreach (var (from, link) in into[i])
                {
                    var e = all[from];
                    if (e.Goal || s + link >= toGo[from] || over <= 0f && Shut(e) || walks.TryGetValue(((long)from << 32) | (uint)i, out bool can) && !can) continue;
                    toGo[from] = s + link;
                    Push(toGo[from] + Cost(e), from);
                }
            }
        }

        // ------------------------------------------------------------------ dives nobody needs

        // People throw themselves down on the run, for fun and for a little speed. Twelve bots doing it at the same places
        // floor each other over and over (the first trial, 12-23: half of the garden's knock-downs), and up again a bot has
        // lost its time. Over floor that goes on it runs instead; where a jump alone gets over the gap it only jumps.
        public bool RunsOn(Clip c, int act) => Needs(c, act) == 2;
        public bool JumpsOver(Clip c, int act, out Vector3 down) { bool yes = Needs(c, act) == 3; down = yes ? Ready(c).Down[act] : default; return yes; }

        int Needs(Clip c, int act)
        {
            var a = Ready(c);
            if (a.Needs == null) { a.Needs = new byte[c.Acts.Length]; a.Down = new Vector3[c.Acts.Length]; }
            if (a.Needs[act] == 0) a.Needs[act] = (byte)WhatFor(c, act, out a.Down[act]);
            return a.Needs[act];
        }

        // Does the floor go on all the way under a leap of it, so that anybody can as well run there? (up or down a stair or a ramp as
        // well: people throw themselves on up the grand staircase, a metre higher each time, and with .4 m at the most a bot there
        // that was late for its piece had no time of its own to go by, 12-25)
        const float LevelRise = .4f, LevelSlope = .32f;   // m, and m a metre

        public bool Level(Clip c, int act)
        {
            var a = Ready(c);
            if (a.Level == null) a.Level = new byte[c.Acts.Length];
            if (a.Level[act] == 0)
            {
                var x = c.Acts[act];
                bool over = act > 0 && x.What == Do.AirDive && c.Acts[act - 1].Land == x.Land;   // (thrown on from up there: as the jump is)
                bool level = over ? Level(c, act - 1)
                    : (x.What == Do.Jump || x.What == Do.Dive) && !x.Climbs && !x.Hung && x.Land < c.R.Length && c.R[x.Row].Kind == On.Ground && c.R[x.Land].Kind == On.Ground
                      && RideAfter(c, x.Row) == null && Mathf.Abs(c.R[x.Land].P.y - c.R[x.Row].P.y) < LevelRise + LevelSlope * Flat(c.R[x.Land].P - c.R[x.Row].P).magnitude && Walk(Origin + c.R[x.Row].P, Origin + c.R[x.Land].P);
                a.Level[act] = (byte)(level ? 2 : 1);
            }
            return a.Level[act] == 2;
        }

        // What it takes to turn about between the end of one piece and the start of another, s.
        public static float Turning(Clip from, Clip to)
        {
            if (from.R[from.R.Length - 1].Kind != On.Ground || to.R[0].Kind != On.Ground) return 0f;
            var end = Ends(from);
            float v = end.magnitude;
            return v < 1f ? 0f : .3f * (1f - Vector3.Dot(end / v, Starts(to))) * Mathf.Min(1.2f, v / 3f);
        }

        int WhatFor(Clip c, int i, out Vector3 down)
        {
            down = default;
            var x = c.Acts[i];
            if (x.Land >= c.R.Length || c.R[x.Land].Kind != On.Ground) return 1;
            var to = Origin + c.R[x.Land].P;
            if (x.What == Do.Dive) return c.R[x.Row].Kind == On.Ground && Walk(Origin + c.R[x.Row].P, to) ? 2 : 1;
            if (x.What != Do.AirDive || i == 0 || Fenced(Origin + c.R[x.Row].P, to)) return 1;
            var j = c.Acts[i - 1];
            if (j.What != Do.Jump || c.R[j.Row].Kind != On.Ground || j.Land != x.Land) return 1;
            var from = Origin + c.R[j.Row].P;
            var d = to - from;
            float up = d.y;
            d.y = 0f;
            float len = d.magnitude;
            if (len < .5f || up > .5f) return 1;
            var dir = d / len;
            // how far a jump at a sprint carries, and where the last gap on the way ends
            float reach = Mathf.Max(0f, WayMap.AirTime(up, WayMap.Kick)) * 3.3f - .1f, gap = 0f;
            for (float m = .3f; m < len; m += .2f)
            {
                var q = from + dir * m - Vector3.up * Book.Stand;
                Spend(1);
                bool floor = eyes.StaticFloor(q, out float y) && (Mathf.Abs(y - q.y) < .35f || Mathf.Abs(y - q.y - up) < .35f);
                if (!floor) gap = m + .2f;
            }
            float at = Mathf.Min(len, Mathf.Max(gap + .5f, Mathf.Min(reach, len) - .1f));
            if (gap > 0f && gap + .35f > reach) return 1;
            down = from + dir * at + Vector3.up * up;
            return at > len - .6f || Walk(down, to) ? 3 : 1;
        }

        // Nothing comes over the straight way between two places of still floor (hips) for whoever sets off at t.
        // (`land`: the look it runs to - the part it stands on there is no harm)
        public bool RunClear(Clip c, Vector3 from, Vector3 to, double t, float speed, int land = -1)
        {
            if (Fenced(from, to)) return false;
            var a = Ready(c);
            if (a.Near.Count == 0 && a.Threats.Count == 0) return true;
            var on = land >= 0 && c.R[land].Kind == On.Mover ? parts[c.R[land].Part] : null;
            var d = to - from;
            float len = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            for (float s = 0f; s * speed < len; s += .1f)
            {
                Spend(1);
                var feet = from + d * (s * speed / len) - Vector3.up * Book.Stand;
                if (eyes.Meets(a.Near, feet, t + s, BotEyes.RouteRadius, BotEyes.BodyHeight, on) != null || Threat(a, c, 0, feet, t + s)) return false;
            }
            return true;
        }

        // The part a look is on stands where it is for the next `secs`.
        public bool Stays(Clip c, int r, double t, float secs)
        {
            var l = Local(c, r, PartAt(c, r, t, t));
            Vector3 At(double when) { var p = PartAt(c, r, t, when); return p.position + p.rotation * l; }
            var at = At(t);
            for (float s = secs / 3f; s < secs + .01f; s += secs / 3f) if ((At(t + s) - at).sqrMagnitude > .12f * .12f) return false;
            return true;
        }

        // Is there floor all the straight way between two places (hips) as everything stands now, still floor or moving?
        public bool Decked(Vector3 from, Vector3 to)
        {
            var d = to - from;
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(d.x * d.x + d.z * d.z) / .35f));
            for (int i = 1; i <= n; i++)
            {
                var q = from + d * (i / (float)n);
                Spend(1);
                if (!eyes.StandsOn(q + Vector3.up * .2f, Book.Stand + .7f, out float y, out _, out _) || Mathf.Abs(y - (q.y - Book.Stand)) > .35f) return false;
            }
            return true;
        }

        // How far there is no floor at a stretch, m, on the straight way between two places (hips) as everything stands now.
        public float Gap(Vector3 from, Vector3 to)
        {
            var d = to - from;
            float len = Mathf.Sqrt(d.x * d.x + d.z * d.z), open = 0f, most = 0f;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / .25f));
            for (int i = 1; i <= n; i++)
            {
                var q = from + d * (i / (float)n);
                Spend(1);
                bool on = eyes.StandsOn(q + Vector3.up * .2f, Book.Stand + .7f, out float y, out _, out _) && Mathf.Abs(y - (q.y - Book.Stand)) < .4f;
                open = on ? 0f : open + len / n;
                most = Mathf.Max(most, open);
            }
            return most;
        }

        // ------------------------------------------------------------------ standing and waiting

        // A place to wait at near a piece's end: off that very spot (twelve of them wait at one landing), with floor all round
        // it, nobody on it, and clear for as long as can be had - `secs` is enough. False: the end's own place is the best.
        public bool Berth(Clip c, double t, float secs, int seed, SmartBot who, Vector3 hips, out Vector3 at, out float clear)
        {
            var mid = Origin + c.R[c.R.Length - 1].P;
            at = mid;
            clear = ClearAt(c, c.R.Length - 1, t, secs);
            float best = clear * 2f - Taken(mid, who, hips), own = best;
            for (int k = 0; k < 16; k++)
            {
                float turn = (seed * 47 + k * 140) % 360 * Mathf.Deg2Rad, far = .75f + .45f * (k % 4);
                var q = mid + new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * far;
                float score = secs * 2f - Taken(q, who, hips) - far * .3f;
                if (score <= best + .2f || !Broad(q) || !Walk(mid, q)) continue;
                float s = ClearSpot(c, q, t, secs);
                score -= (secs - s) * 2f;
                if (score <= best + .2f) continue;
                best = score;
                at = q;
                clear = s;
            }
            return best > own;
        }

        // The same on a part that moves: a step aside of where the piece ends if somebody has that place, with the part's own
        // top all round it. In the part's directions.
        public Vector3 BerthOn(Clip c, double t, int seed, SmartBot who, Vector3 hips)
        {
            int last = c.R.Length - 1;
            var part = parts[c.R[last].Part];
            var pose = eyes.PoseAt(part, t, out _);
            var mid = pose.position + pose.rotation * Local(c, last, pose);
            float best = -Taken(mid, who, hips);
            var at = Vector3.zero;
            if (best > -.3f) return at;
            for (int k = 0; k < 8; k++)
            {
                float turn = (seed * 47 + k * 140) % 360 * Mathf.Deg2Rad, far = .6f + .35f * (k % 3);
                var q = mid + new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * far;
                float score = -Taken(q, who, hips) - far * .3f;
                if (score <= best + .2f) continue;
                bool on = true;
                for (int i = 0; i < 5 && on; i++)
                {
                    var f = q + new Vector3(i == 1 ? .4f : i == 2 ? -.4f : 0f, .2f, i == 3 ? .4f : i == 4 ? -.4f : 0f);
                    Spend(1);
                    on = eyes.StandsOn(f, Book.Stand + .7f, out float y, out var m, out _) && m == part && Mathf.Abs(y - (mid.y - Book.Stand)) < .3f;
                }
                if (!on) continue;
                best = score;
                at = Quaternion.Inverse(pose.rotation) * (q - mid);
            }
            return at;
        }

        // The nearest place round one (hips) that is clear when a sprint is there and for a second and a half on, the way over
        // there too. (mild: only out of what floors one)
        public bool Aside(Clip c, Vector3 hips, Vector3 vel, double t, SmartBot who, out Vector3 at, out bool mild)
        {
            mild = false;
            if (Nearest(c, hips, vel, t, who, out at)) return true;
            // (nowhere: out of the middle of it at least. A chandelier shoves whoever is within 4.5 m and floors them within 2.5: from
            // under one no place was far enough, and bots stood and took it, four at a time; 17 of a match's 23 blows there, 12-25)
            spot.Mild = true;
            mild = Nearest(c, hips, vel, t, who, out at);
            spot.Mild = false;
            return mild;
        }

        static readonly float[] AsideFar = { .7f, 1.3f, 2.2f, 3.2f, 4.3f };

        bool Nearest(Clip c, Vector3 hips, Vector3 vel, double t, SmartBot who, out Vector3 at)
        {
            var a = Ready(c);
            at = hips;
            float best = float.MaxValue;
            for (int k = 0; k < 40; k++)
            {
                float far = AsideFar[k / 8], turn = (k * 45f + (k / 8 == 2 ? 22.5f : 0f)) * Mathf.Deg2Rad;
                if (far - 1.05f >= best) break;
                var q = hips + new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * far;
                // (on the way it runs already rather than back: looked for ten times a second, it went to one side and the other by turns)
                float score = far + Taken(q, who, hips) * .3f - Mathf.Clamp(vel.x * Mathf.Sin(turn) + vel.z * Mathf.Cos(turn), -3f, 3f) * .35f;
                if (score >= best || !Broad(q) || !Walk(hips, q)) continue;
                bool clear = true;
                for (float s = .1f; s < far / 3f + 1.5f && clear; s += .15f)
                {
                    Spend(1);
                    var feet = Vector3.Lerp(hips, q, s * 3f / far) - Vector3.up * Book.Stand;
                    clear = eyes.Meets(a.Near, feet, t + s, .33f, BotEyes.BodyHeight, null) == null && !Threat(a, c, 0, feet, t + s, .08);
                }
                if (!clear) continue;
                best = score;
                at = q;
            }
            return best < float.MaxValue;
        }

        // Floor under a place and a step out on every side of it, or a wall there: nothing to step off.
        public bool Broad(Vector3 hips)
        {
            var f = hips - Vector3.up * Book.Stand;
            for (int i = 0; i < 5; i++)
            {
                var way = new Vector3(i == 1 ? 1f : i == 2 ? -1f : 0f, 0f, i == 3 ? 1f : i == 4 ? -1f : 0f);
                Spend(1);
                if (eyes.StaticFloor(f + way * .4f, out float y) && Mathf.Abs(y - f.y) <= .3f) continue;
                if (i == 0 || !Physics.Raycast(hips + Vector3.up * .15f, way, out var hit, .55f, ~0, QueryTriggerInteraction.Ignore) || hit.rigidbody != null) return false;
            }
            return true;
        }

        // A ledge will do to stand on, if not to step about on.
        public bool Foothold(Vector3 hips)
        {
            var f = hips - Vector3.up * Book.Stand;
            for (int i = 0; i < 5; i++)
            {
                Spend(1);
                if (!eyes.StaticFloor(f + new Vector3(i == 1 ? .2f : i == 2 ? -.2f : 0f, 0f, i == 3 ? .2f : i == 4 ? -.2f : 0f), out float y) || Mathf.Abs(y - f.y) > .2f) return false;
            }
            return true;
        }

        // How much somebody else is in a place already (up to 3 a pawn).
        float Taken(Vector3 at, SmartBot who, Vector3 hips)
        {
            float sum = 0f;
            foreach (var b in world.Bots)
            {
                if (b == who || b.Pawn == null || b.Pawn.Hips == null) continue;
                var q = b.Pawn.Hips.position - at;
                if (Mathf.Abs(q.y) > 1f || (b.Pawn.Hips.position - hips).sqrMagnitude < .01f) continue;
                sum += 3f * Mathf.Clamp01(1.4f - Mathf.Sqrt(q.x * q.x + q.z * q.z));
            }
            return sum;
        }

        // Seconds the spot of a look stays clear from t on (`most` at the most): the longest wait there.
        public float ClearAt(Clip c, int r, double t, float most)
        {
            var a = Ready(c);
            if (a.Out) return 0f;
            if (a.Near.Count == 0 && a.Threats.Count == 0) return most;
            var on = c.R[r].Kind == On.Mover ? parts[c.R[r].Part] : null;
            var up = on != null ? Quaternion.Inverse(eyes.PoseAt(on, t, out _).rotation) * Vector3.up : Vector3.up;
            for (float s = 0f; s < most; s += .2f)
            {
                Spend(1);
                // (a part that rolls or tips takes the spot from under the feet: the observatory's planets)
                if (on != null && s > 0f && (eyes.PoseAt(on, t + s, out _).rotation * up).y < .955f) return s;
                // (nor stands anybody where a round top carries off faster than a run)
                if (on != null && OnRound(c, r) && Carries(c, r, t + s).sqrMagnitude > 2.4f * 2.4f) return s;
                var feet = Place(c, r, t + s) - Vector3.up * Book.Stand;
                if (eyes.Meets(a.Near, feet, t + s, .33f, BotEyes.BodyHeight, on) != null || Threat(a, c, r, feet, t + s)) return s;
            }
            return most;
        }

        // The same for any spot near the piece (hips).
        public float ClearSpot(Clip c, Vector3 at, double t, float most, bool mild = false)
        {
            if (mild)
            {
                spot.Mild = true;
                float s = ClearSpot(c, at, t, most);
                spot.Mild = false;
                return s;
            }
            var a = Ready(c);
            if (a.Out || Fenced(at, at)) return 0f;
            if (a.Near.Count == 0 && a.Threats.Count == 0) return most;
            var on = CarriedBy(a, at, t, out var seat);
            for (float s = 0f; s < most; s += .2f)
            {
                Spend(1);
                var feet = (on == null ? at : Carried(on, seat, t + s)) - Vector3.up * Book.Stand;
                var m = Strikes(a, feet, t + s, on);
                if (m == null && !Threat(a, c, 0, feet, t + s, .1)) continue;
                if (Explain) Why = m != null ? m.Name : threatOf;
                return s;
            }
            return most;
        }

        // What moves and carries a body that stands at `at`, and where on it that is: it goes along with that and is not met by it.
        // (Bots waiting on the sorting yard's pallet saw the pallet itself coming at their feet as it was about to rise, stepped off
        // it and stood below, at every second ride, 12-25.)
        BotEyes.Mover CarriedBy(Ask a, Vector3 at, double t, out Vector3 seat)
        {
            seat = default;
            if (a.Near.Count == 0) return null;
            Spend(1);
            if (!eyes.StandsOn(at + Vector3.up * .1f, Book.Stand + .5f, out _, out var on, out _) || on == null || !on.Exact || on.Knight != null) return null;
            var p = eyes.PoseAt(on, t, out _);
            seat = Quaternion.Inverse(p.rotation) * (at - p.position);
            return on;
        }

        // What moving thing strikes somebody who stands there then: not one that is no higher than a step and only goes up or down,
        // or stands still (a dress's wrinkles on the ironing board come up under one: bots walked out of their way and back again for
        // ten seconds, 12-25).
        const float StepUp = .55f;

        BotEyes.Mover Strikes(Ask a, Vector3 feet, double t, BotEyes.Mover on)
        {
            var m = eyes.Overlap(a.Near, feet, t, .33f, BotEyes.BodyHeight, BotEyes.RouteLift, on, out float top);
            if (m == null || !m.Exact || top > feet.y + StepUp) return m;
            var p = eyes.PoseAt(m, t, out _);
            var q = eyes.PoseAt(m, t + .05, out _);
            var v = (q.position + q.rotation * (Quaternion.Inverse(p.rotation) * (feet - p.position)) - feet) / .05f;
            return v.x * v.x + v.z * v.z > .4f ? m : eyes.Overlap(a.Near, feet, t, .33f, BotEyes.BodyHeight, StepUp, on, out _);
        }

        Vector3 Carried(BotEyes.Mover on, Vector3 seat, double t)
        {
            var p = eyes.PoseAt(on, t, out _);
            return p.position + p.rotation * seat;
        }

        // The same for somebody who walks there from `from` and stands there then: s till something meets him.
        public float ClearGoing(Clip c, Vector3 from, Vector3 to, double t, float most, float speed)
        {
            var a = Ready(c);
            if (a.Out || a.Near.Count == 0 && a.Threats.Count == 0) return most;
            float len = Vector3.Distance(from, to);
            var on = CarriedBy(a, from, t, out var seat);
            Vector3 seatTo = seat;
            bool stays = on != null && (len < .05f || CarriedBy(a, to, t, out seatTo) == on);
            for (float s = 0f; s < most; s += .15f)
            {
                Spend(1);
                float gone = len < .05f ? 1f : s * speed / len;
                var feet = (stays ? Carried(on, Vector3.Lerp(seat, seatTo, gone), t + s) : Vector3.Lerp(from, to, gone)) - Vector3.up * Book.Stand;
                var m = Strikes(a, feet, t + s, on);
                if (m == null && !Threat(a, c, 0, feet, t + s, .08)) continue;
                if (Explain) Why = m != null ? m.Name : threatOf;
                return s;
            }
            return most;
        }

        // The way out of it for a dive, where no walk is soon enough: it is out of the way of what floors one by the time that comes,
        // and comes down on floor.
        public bool FlingAside(Clip c, Vector3 hips, Vector3 own, double t, out Vector3 dir)
        {
            var a = Ready(c);
            dir = Vector3.zero;
            float best = float.MinValue;
            spot.Mild = true;
            for (int k = 0; k < 16; k++)
            {
                float turn = k * 22.5f * Mathf.Deg2Rad;
                var way = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                float v = Mathf.Max(0f, Vector3.Dot(own, way)), far = .64f * (v + 3f);
                if (v <= best || !Broad(hips + way * far) || !Broad(hips + way * (far + .6f)) || !Walk(hips, hips + way * far)) continue;
                bool clear = true;
                for (float s = .1f; s < 1.7f && clear; s += .15f)
                {
                    Spend(1);
                    var feet = hips + way * Mathf.Min(far, (v + 3f) * s) - Vector3.up * Book.Stand;
                    clear = eyes.Meets(a.Near, feet, t + s, .33f, .6f, null) == null && !Threat(a, c, 0, feet, t + s, .08);
                }
                if (!clear) continue;
                best = v;
                dir = way;
            }
            spot.Mild = false;
            return dir != Vector3.zero;
        }

        // The places of the still floor people stood on round a point (hips), nearest first by the piece.
        public void Round(Vector3 hips, float reach, Dictionary<int, Spot> into)
        {
            into.Clear();
            var p = hips - Origin;
            int n = Mathf.CeilToInt(reach);
            int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.z);
            for (int ix = cx - n; ix <= cx + n; ix++)
                for (int iz = cz - n; iz <= cz + n; iz++)
                {
                    if (!grid.TryGetValue(((long)ix << 32) ^ (uint)iz, out var list)) continue;
                    foreach (var s in list)
                    {
                        var q = Book.Clips[s.Clip].R[s.Row].P - p;
                        if (Mathf.Abs(q.y) > .6f || q.x * q.x + q.z * q.z > reach * reach) continue;
                        // (of one piece the place that leaves the least to do: near, and far along)
                        if (into.TryGetValue(s.Clip, out var had))
                        {
                            var w = Book.Clips[s.Clip].R[had.Row].P - p;
                            float a = Mathf.Sqrt(q.x * q.x + q.z * q.z) / 3f - s.Row * RouteBook.Step, b = Mathf.Sqrt(w.x * w.x + w.z * w.z) / 3f - had.Row * RouteBook.Step;
                            if (b <= a) continue;
                        }
                        into[s.Clip] = s;
                    }
                }
        }

        // The same on the part that moves it stands on.
        public void Aboard(Vector3 hips, double t, float reach, Dictionary<int, Spot> into)
        {
            into.Clear();
            if (!eyes.StandsOn(hips, Book.Stand + .5f, out _, out var on, out _) || on == null || !aboard.TryGetValue(on, out var list)) return;
            var p = eyes.PoseAt(on, t, out _);
            var l = Quaternion.Inverse(p.rotation) * (hips - p.position);
            // (on a training knight: the look that is as far along its ride as this one is along its own)
            float along = on.Knight != null ? Mathf.Max(0f, (float)(t - eyes.WentAt(on)) + PawnRush.KnightStablesTimes.KnMount) : -1f;
            foreach (var s in list)
            {
                var c = Book.Clips[s.Clip];
                var q = Local(c, s.Row, p) - l;
                if (Mathf.Abs(q.y) > .6f || q.x * q.x + q.z * q.z > reach * reach) continue;
                if (along >= 0f)
                {
                    int up = Atop(c)[s.Row];
                    float off = up < 0 ? 99f : Mathf.Abs((s.Row - up) * RouteBook.Step - (along < PawnRush.KnightStablesTimes.KnRide ? along : 0f));
                    if (off > .3f) continue;
                }
                if (into.TryGetValue(s.Clip, out var had) && (Local(c, had.Row, p) - l).magnitude <= q.magnitude) continue;
                into[s.Clip] = s;
            }
        }

        // Is there floor all the way over from a piece's end to the start of the next? The records' half-metre squares took the
        // gaps between the stair hall's glass squares for floor, and bots walked into them (12-23).
        readonly Dictionary<long, bool> walks = new Dictionary<long, bool>();

        public bool Over(Clip from, Clip to)
        {
            int last = from.R.Length - 1;
            if (SameCog(from, to, out bool meet)) return meet;
            if (from.R[last].Kind != On.Ground || to.R[0].Kind != On.Ground) return true;
            var d = to.R[0].P - from.R[last].P;
            if (d.x * d.x + d.z * d.z < .5f * .5f) return true;
            long key = ((long)from.Index << 32) | (uint)to.Index;
            if (!walks.TryGetValue(key, out bool yes)) walks[key] = yes = Walk(Origin + from.R[last].P, Origin + to.R[0].P);
            return yes;
        }

        // All of the walks between pieces looked at once, a few a frame from the brains' making on (some seconds before the go).
        int sifted;

        void Sift()
        {
            if (sifted >= Book.Clips.Length) return;
            for (int n = 0; n < 100 && sifted < Book.Clips.Length; sifted++)
            {
                var c = Book.Clips[sifted];
                if (Out(c)) continue;
                foreach (int to in c.Next) if (!Over(c, Book.Clips[to])) stale = true;
                n += c.Next.Length;
            }
            if (sifted >= Book.Clips.Length)
            {
                int no = 0;
                foreach (var yes in walks.Values) if (!yes) no++;
                world.Line("route_walks")?.I("sec", Section).I("asked", walks.Count).I("no_floor", no).End();
                if (Explain) WriteBarred();
            }
        }

        // -botRouteWhy: the links between pieces that have no floor under them, by the two places (course cm), for the maker of the
        // file: Tools/BotRoutes/build_routes.py --barred. It knows the floor by half-metre squares people trod on, and with
        // hundreds of the bots' own ways at one place all sixteen links of a piece could be such (the clock tower's hall, 12-24).
        void WriteBarred()
        {
            var o = BotPlayConfig.Current.Out;
            if (string.IsNullOrEmpty(o)) return;
            var text = new System.Text.StringBuilder();
            foreach (var kv in walks)
            {
                if (kv.Value) continue;
                var a = Book.Clips[(int)(kv.Key >> 32)];
                Vector3 p = a.R[a.R.Length - 1].P * 100f, q = Book.Clips[(int)(kv.Key & 0xffffffffL)].R[0].P * 100f;
                foreach (float v in new[] { p.x, p.y, p.z, q.x, q.y, q.z }) text.Append(Mathf.RoundToInt(v)).Append(' ');
                text.Append('\n');
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(o, Book.Key + ".barred.txt"), text.ToString());
        }

        // Floor all along between two places at about one height, and nothing solid in between.
        public bool Walk(Vector3 fromHips, Vector3 toHips)
        {
            var a = fromHips - Vector3.up * Book.Stand;
            var d = toHips - fromHips;
            float len = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            int n = Mathf.CeilToInt(len / .35f);
            float y = a.y;
            for (int i = 1; i < n; i++)
            {
                var q = a + d * (i / (float)n);
                q.y = y;
                Spend(1);
                bool floor = eyes.StaticFloor(q, out float f);
                if (!floor || f > y + .32f || f < y - .5f)
                {
                    if (Explain) NoWay = floor ? $"step {f - y:0.00} after {len * i / n:0.0} m" : $"no floor after {len * i / n:0.0} m";
                    return false;
                }
                y = f;
            }
            if (toHips.y - Book.Stand > y + .8f || Fenced(fromHips, toHips)) { NoWay = "up there or fenced"; return false; }   // (up there: nobody walks onto it from here)
            if (len < .6f) return true;
            // (whoever stands in between is no wall, and may hide one: bots in line at the kitchen's wall made for places behind the
            // corridor's side, 12-24)
            var dir = new Vector3(d.x, 0f, d.z) / len;
            int hits = Physics.SphereCastNonAlloc(a + Vector3.up * .75f, .2f, dir, between, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (between[i].rigidbody == null && between[i].collider.GetComponentInParent<ChessFight.RagdollLab.RagdollPawn>() == null)
                {
                    if (Explain) NoWay = between[i].collider.name;
                    return false;
                }
            return true;
        }

        public string NoWay = "";                      // (what stood in the way last, for the log)

        static readonly RaycastHit[] between = new RaycastHit[32];

        // ------------------------------------------------------------------ who goes when

        struct Go { public int Clip; public double At; public object Who; public Ride Ride; public double Take; public Grip Grip; }
        readonly List<Go> goes = new List<Go>();

        // (What is over is told by the clock, not by the new start: whoever said he goes in eight seconds had wiped out what the others
        // had said of the next four, and three bots jumped for one chandelier in the same swing, 12-25.)
        public void Gone(Clip c, double at, object who)
        {
            double now = ObstacleClock.Now;
            goes.RemoveAll(g => g.Who == who && g.At > at - 1.0 || g.At < now - (g.Grip != null ? 12.0 : 4.0) && g.Take < now - 3.0 || g.At > now + 60.0);
            var ride = RideAfter(c, 0);
            goes.Add(new Go { Clip = c.Index, At = at, Who = who, Ride = ride, Take = ride != null ? TakeAt(ride, at + ride.On * RouteBook.Step) : 0.0, Grip = GripOf(c) });
        }

        // It does not go after all.
        public void Stays(object who)
        {
            double now = ObstacleClock.Now;
            goes.RemoveAll(g => g.Who == who && g.At > now - .1);
        }

        // Would two of them be in one place on the same moving part, or the one where the other waits at its end? The tip of the
        // wardrobe's shears has room for one: two came along it half a metre apart, and the second went over the edge (12-24).
        const float Room2 = .8f * .8f;
        const double Lingers = .7;                    // s one still stands at its piece's end on the part

        bool Meets(Clip a, double atA, Clip b, double atB)
        {
            if (Plain(a) || Plain(b)) return false;
            double from = Math.Max(atA, atB), to = Math.Min(atA + a.Seconds, atB + b.Seconds + Lingers);
            for (double t = from; t <= to; t += .1)
            {
                var x = a.R[Mathf.Min(a.R.Length - 1, (int)((t - atA) / RouteBook.Step))];
                var y = b.R[Mathf.Min(b.R.Length - 1, (int)((t - atB) / RouteBook.Step))];
                if (x.Kind != On.Mover || y.Kind != On.Mover || x.Part != y.Part) continue;
                var q = x.L - y.L;
                if (q.x * q.x + q.z * q.z < Room2 && Mathf.Abs(q.y) < 1f && !Roomy(a, x)) return true;
            }
            return false;
        }

        // Is there footing on three sides of a place on a moving part, three quarters of a metre off? Then there is room for more than
        // one beside each other. (One at a time on each of the waltz's couples, bots stood 36 and 67 s of a match at the quay
        // where they pass, for 18 and 23 before there was a rule, and 2 of 12 got through the hall, 12-24.)
        readonly Dictionary<long, bool> roomy = new Dictionary<long, bool>();

        bool Roomy(Clip c, in RouteBook.Row x)
        {
            var part = parts[x.Part];
            if (part == null) return false;
            long key = ((long)x.Part << 40) | ((long)(Mathf.RoundToInt(x.L.x * 2f) & 0x3FF) << 20) | ((long)(Mathf.RoundToInt(x.L.y) & 0x3FF) << 10) | (long)(Mathf.RoundToInt(x.L.z * 2f) & 0x3FF);
            if (roomy.TryGetValue(key, out bool yes)) return yes;
            var pose = eyes.PoseAt(part, ObstacleClock.Now, out _);
            var mid = pose.position + pose.rotation * x.L;
            int sides = 0;
            for (int i = 0; i < 4; i++)
            {
                var way = Quaternion.AngleAxis(45f + i * 90f, Vector3.up) * Vector3.forward * .75f;
                Spend(1);
                if (eyes.StandsOn(mid + way + Vector3.up * .2f, Book.Stand + .7f, out float y, out var m, out _) && m == part && Mathf.Abs(y - (mid.y - Book.Stand)) < .35f) sides++;
            }
            return roomy[key] = sides >= 3;
        }

        // Seconds a start is put off by another bot's on the same piece at about the same time.
        public float Crowd(Clip c, double at, object who)
        {
            float worst = 0f;
            foreach (var g in goes)
            {
                if (g.Who == who) continue;
                if (g.Clip == c.Index) worst = Mathf.Max(worst, .5f - Mathf.Abs((float)(g.At - at)));
                if (worst <= 0f && Meets(c, at, Book.Clips[g.Clip], g.At)) worst = .5f;
            }
            // (a rope takes one at a time)
            var ride = RideAfter(c, 0);
            if (ride != null)
            {
                double take = TakeAt(ride, at + ride.On * RouteBook.Step);
                foreach (var g in goes) if (g.Who != who && g.Ride != null && g.Ride.Rope == ride.Rope && Math.Abs(g.Take - take) < .6 * ride.Cycle) worst = Mathf.Max(worst, 1f);
            }
            // (and so does a wall: the next one when the one before is a body's length up it)
            var grip = GripOf(c);
            if (grip != null)
                foreach (var g in goes)
                    if (g.Who != who && SameWall(g.Grip, grip) && Math.Abs(g.At + g.Grip.Row * RouteBook.Step - at - grip.Row * RouteBook.Step) < GripApart) worst = Mathf.Max(worst, 1f);
            return worst;
        }
    }
}
