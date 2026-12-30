using System.Collections;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1131 (the user 12-21: "모든 맵에 독수리가 지나갈 경로를 짠 뒤에 구현해줘. 일종의 드론 촬영 코스 느낌"): the course
    // eagle's way through one obstacle section, worked out from the section as it is built - the same on every PC, so
    // nothing is sent. Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md has the rules and each map's way.
    //
    //   Stops      the places the way passes: over the section's entry, then over places on the walking course's line,
    //              then low over the exit (riders are let go there). Since 12-22 ("멈추지 않고 쭉") nothing is stopped at.
    //              Since 12-24 (the user: "지그재그인 코스의 경우엔 그냥 가운대로 가로질러도 돼. 그런데 원형으로 이동하게되는
    //              대계단이나 대연회장같은 코스는 그래도 대충이라도 돌아서 가면 좋겠어 ... 시야적으로 '아 저기가 길이구나'
    //              정도는 알 수 있는"): not over each checkpoint any more. The walking course (the section's ProgressPath,
    //              the team's; where it has none, the checkpoints) is smoothed over SpineSmooth m (Spine) - a zigzag's
    //              legs come to their middle, a ring (the grand stair hall's climb, the banquet hall's round) stays a ring
    //              - and every GoalEvery m along that line the way passes the most open place with room within GoalReach
    //              of it, high over the floor under it (FindGoal); a place with no room there is left out.
    //   Between    a search through a grid of cells over the section (StepCell) for the room the eagle needs - its
    //              body and a pawn hanging under it, a capsule Girth round from WingTop above its middle to HangDepth
    //              below - among what stands still (walls, floors, roofs: the game's colliders, and since 12-24 what the
    //              section draws, CourseEagleWalls - "콜라이더가 들어가있지 않은 벽들"), clear of what keeps moving after
    //              the relief by its swept bounds (MoverMargin), not far from the smoothed line (SpineTol). The cheapest
    //              way is the shortest, kept away from walls and out of narrow gaps (Comfort) and in a band of height
    //              over the floor below (Band) - a drone's shot down the course, not a scrape along it. Then the corners are pulled straight where the room allows and
    //              rounded; CourseEagleFlights flies it as one smooth curve (CourseEaglePath).
    //   Smashing   where a section names what may be broken (CourseEagleHints - the portrait gallery's partitions
    //              and portraits), and a drawn model standing free and small enough (CourseEagleWalls: "좁은 공간에서는
    //              벽을 부숴도 상관없어"), the search may go through it at a price, and the eagle breaks it on its first
    //              pass (CourseEagleFlights).
    public sealed class CourseEagleRoute
    {
        public struct Stop
        {
            public float s;            // metres along the way
            public Vector3 hover;      // the eagle's middle while it hovers there
            public string name;
            public bool drop;          // the exit: riders let go here
        }

        public sealed class Smash
        {
            public float s0, s1;       // where along the way it is broken through
            public Vector3 at;
            public readonly List<Collider> colliders = new List<Collider>();
            public readonly List<Renderer> renderers = new List<Renderer>();
        }

        public int Team = Teams.None;
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<Stop> Stops = new List<Stop>();
        public readonly List<Smash> Smashes = new List<Smash>();
        public readonly List<string> Notes = new List<string>();
        public float[] Along = new float[0];
        public float Length;
        public int Unplanned;          // legs the search could not find room for (flown straight over the top)
        public int Skipped;            // checkpoints flown past

        public void Measure()
        {
            Along = new float[Points.Count];
            for (int i = 1; i < Points.Count; i++) Along[i] = Along[i - 1] + Vector3.Distance(Points[i - 1], Points[i]);
            Length = Points.Count > 0 ? Along[Points.Count - 1] : 0f;
        }

        public float AlongTo(int point) => point >= 0 && point < Along.Length ? Along[point] : Length;

        public Vector3 At(float s, out Vector3 dir)
        {
            dir = Vector3.forward;
            int n = Points.Count;
            if (n == 0) return Vector3.zero;
            if (n == 1) return Points[0];
            if (s <= 0f) { dir = (Points[1] - Points[0]).normalized; return Points[0]; }
            if (s >= Length) { dir = (Points[n - 1] - Points[n - 2]).normalized; return Points[n - 1]; }
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (Along[mid] <= s) lo = mid; else hi = mid; }
            float span = Mathf.Max(1e-4f, Along[hi] - Along[lo]);
            Vector3 d = Points[hi] - Points[lo];
            dir = d.sqrMagnitude > 1e-8f ? d.normalized : dir;
            return Vector3.Lerp(Points[lo], Points[hi], (s - Along[lo]) / span);
        }
    }

    // What a section says about its eagle way (by section id).
    public static class CourseEagleHints
    {
        // Names (part of a collider's or a picture's object name or of a parent's, lower case) the eagle may break
        // through. Only the portrait gallery (the user 12-21: "중앙에 초상화를 뚫고 가는 코스의 경우엔 ... 벽 자체를 독수리가
        // 부숴버리는 느낌이면 더 재밌을 것 같아"): its partitions across the hall and the portraits in their doors.
        public static string[] Breakable(string sectionId) =>
            sectionId == PortraitGallerySection.Id ? new[] { "partition", "portrait", "canvas", "chute", "door leaf", "torn" } : null;

        // What breaking through costs the search, in metres of way (low in the gallery: it should rather break the
        // portraits than thread the narrow doors beside them).
        public static float BreakCost(string sectionId) => sectionId == PortraitGallerySection.Id ? 3f : 40f;

        // R1131 (7): what breaking a drawn model standing free costs (CourseEagleWalls; the user 12-24: "초상화 회랑처럼
        // 좁은 공간에서는 벽을 부숴도 상관없어") - in the gallery as its portraits, elsewhere enough that the way rather goes
        // round in the open and breaks only where it is narrow.
        public static float WallBreakCost(string sectionId) => sectionId == PortraitGallerySection.Id ? 3f : 14f;

        // R1131 PC check 3: sections that are one building, whose way must stay inside it (the gallery's flew round its
        // outside wall, the cabinet's round its round hall and back in through a wall): outside costs more there.
        public static bool Indoors(string sectionId) =>
            sectionId == PortraitGallerySection.Id || sectionId == KingsCabinetSection.Id;

        // R1131 PC checks 5-8: the library's giant chess goes on after the relief - a piece lands on another square as a
        // 10 m wide, 32 m tall box (GiantChessCourse.BuildPiece, Land), and the pawn hanging under the eagle was struck by
        // one ("WarRoomComplete/Pawn") every time. The pieces' names: the whole board they stand on (their boxes' union)
        // is kept clear of, as a moving thing.
        public static string[] MovingPieces(string sectionId) =>
            sectionId == RoyalLibrarySection.Id ? new[] { "King", "Queen", "Rook", "Bishop", "Knight", "Pawn" } : null;
    }

    public sealed class CourseEaglePlanner
    {
        // ------------------------------------------------------------------ the numbers

        /// <summary>The search grid's cell (m).</summary>
        public const float StepCell = 2f;
        /// <summary>The room the eagle needs: a capsule Girth round that reaches WingTop above its middle and HangDepth
        /// below it (the pawn hanging from its legs) - the whole reach, the end balls included (R1131 PC check 6: before,
        /// the balls' Girth came on top and the gallery's 5.5 m portrait rooms had no cell the search could use).</summary>
        public const float WingTop = 0.6f, HangDepth = 2.8f, Girth = 1.4f;   // R1131 PC checks: girth 0.8 went through door frames, the telescope; depth 1.85 let the swinging pawn strike the library's giant chess pawn; 12-22 the user: "플레이어 캐릭터가 잡혔을 때를 기준으로 크기를 고려해서 ... 여유롭게" (girth 1.0 -> 1.4: the pawn trails and swings out on turns)
        /// <summary>Its middle over the floor while it hovers at a stop (the legs' ends 1.83 m up - a pawn takes them
        /// standing, CourseEagleFlights.Talon).</summary>
        public const float HoverUp = 2.45f;
        /// <summary>(12-24, the user: "나한테 올 때 길찾기 ai를 넣어서 버그 없이 잘 오도록") The room an eagle flying alone needs
        /// under its middle (its legs), and how narrow it draws itself in, wings tucked, to come down over a pawn in a tight
        /// place (a balcony between columns) - the wings fold there (CourseEagleFlights.Narrow).</summary>
        public const float AloneDepth = 1.2f, TightGirth = .9f;
        /// <summary>The height band over the floor below that the way keeps to between stops (its middle, m).</summary>
        public const float BandLow = 5.5f, BandHigh = 12f;   // R1131 PC check: 4.5 swept the pawn through cooks and horses
        /// <summary>How far above the section's highest wall or roof the search may go, and round its sides.</summary>
        const float OverTop = 12f, Beside = 4f;
        /// <summary>How far round a moving thing (it keeps moving after the relief: wheels, cooks, scales) the way keeps
        /// (m, over the eagle's and the hanging pawn's room).</summary>
        const float MoverMargin = 1.2f;
        /// <summary>Room wanted over the eagle's wings, and what a cell with less costs (in cells' length).</summary>
        const float HeadRoom = 2f, Ceilinged = 1f;
        /// <summary>A stop closer than this to the one before it is left out.</summary>
        const float StopSpacing = 7f;
        /// <summary>(12-24) The walking course's line: cut every SpineStep m and smoothed over SpineSmooth m (the Gaussian's
        /// sigma along it - a zigzag 20 m a leg keeps a third of its swing, a ring 25 m round 90 % of its radius).</summary>
        const float SpineStep = 2f, SpineSmooth = 10f;
        /// <summary>A place on the line every GoalEvery m (the first GoalFirst m in, none in the last GoalLast), looked for
        /// within GoalReach of it, this high over the floor under it (the eagle's middle, m; the first with room).</summary>
        const float GoalEvery = 26f, GoalFirst = 14f, GoalLast = 10f, GoalReach = 7f;
        static readonly float[] GoalUp = { 7f, 6f, 8f, 5.5f, 9f, 10f, 4.5f };
        /// <summary>A cell farther than SpineTol (across; up and down SpineLoose more, round SpineLift over the line) from the
        /// smoothed line costs SpineCost more a metre of its distance (in cells' length): a ring is gone round, not cut.</summary>
        const float SpineTol = 8f, SpineLoose = 5f, SpineLift = 7f, SpineCost = .06f;
        /// <summary>(12-24) The drawn models (CourseEagleWalls): the carrying room reaches WallMargin farther into them; the
        /// low room over a standing pawn starts WallFloor higher (a rug, a floor's trim); a way that finds no room among them
        /// at all goes through them at WallThrough a cell (the last try).</summary>
        const float WallMargin = .25f, WallFloor = .45f, WallThrough = 30f;
        /// <summary>The search's limit per leg (cells taken from the queue).</summary>
        const int MaxPops = 600000;   // R1131 PC check: the library's 455 m way ran out at 60000; (12-24 diagnosis) its leg over the chess board at 250000 - found at 1.5 million

        readonly PawnRushSection section;
        readonly Transform frame;
        readonly string[] breakable;
        readonly float breakCost, wallBreakCost;
        readonly CourseEagleWalls walls;
        // the last try of a leg: the drawn models' solid ones passable at WallThrough
        bool wallsSoft;
        // (12-24) the smoothed walking line (every SpineStep m before smoothing), metres along it, and the part of it the
        // leg being searched is near (spineLo .. spineHi; -1: none) with its cells' cost
        readonly List<Vector3> spine = new List<Vector3>();
        readonly List<float> spineAlong = new List<float>();
        // (12-24 diagnosis) the floor the line's height is measured from at each of its points: what moves under the eagle's
        // band there, where there is room over it (MoverFloor), else the line's own height
        readonly List<float> spineBase = new List<float>();
        int spineLo = -1, spineHi = -1;
        readonly Dictionary<int, float> spineCost = new Dictionary<int, float>();
        int perFrame;
        int popLimit = MaxPops;
        int spent;

        Vector3 gridMin;
        int nx, ny, nz;
        // Per cell (12-24, PC check 13: the library's planning took 49 s, 8.8 million queries - each try of a leg asked every
        // cell's room again): what its room meets, asked once for all the tries - bit FSolid a solid collider (then nothing
        // else is asked), FBreak only breakable ones, FKill a kill box, FMoverWide / FMover / FBody what moves within
        // MoverMargin / within the room / the same of what moves without the clock, FWall / FWallBreak a solid / only
        // breakable drawn model (CourseEagleWalls). Room reads the try's answer out of it. Comfort and floor in their own maps.
        // (PC check 14) FTight, an eagle alone only: no room with its wings spread (Girth), room with them drawn in
        // (TightGirth) - taken at TightCost more a metre; what else is asked, asked for the wings drawn in.
        readonly Dictionary<int, ushort> facts = new Dictionary<int, ushort>();
        // the same for an eagle flying alone (AloneDepth under it: the fetch's searched ways), and whether a search is one
        readonly Dictionary<int, ushort> factsAlone = new Dictionary<int, ushort>();
        bool aloneRoom;
        // the room's girth for RoomAt (Girth; TightGirth while asked for a tight place over a pawn)
        float girthNow = Girth;
        const ushort FSolid = 1, FBreak = 2, FKill = 4, FMoverWide = 8, FMover = 16, FBody = 32, FWall = 64, FWallBreak = 128, FTight = 256;
        /// <summary>What a metre through a cell with room only for the wings drawn in costs more, to an eagle alone (its
        /// length is 1).</summary>
        const float TightCost = 1.5f;
        // whether the cell Room last read is one of those
        bool lastTight;
        // Whether a try of the search turned a cell down for what moves, for a drawn model: if not, the tries that leave
        // them out cannot find more (PC check 13: the library's tries that could not help).
        bool moverBlocked, wallBlocked;
        // R1131 PC check (12-21): a hanging pawn was knocked off by what keeps moving (the yard's water wheel, the
        // kitchen's cooks, the vault's scales, the cabinet's shelves): what moves is kept clear of, by its bounds now
        // (round it when it is small enough to turn in them), unless a leg finds no way round it.
        struct Mover { public Bounds box; public Vector3 centre; public float radius; public bool round, clocked, board; }
        readonly List<Mover> movers = new List<Mover>();
        // R1131 PC check 9: in the library's south hall the way went down between the tables, 12 m under the floor, and the
        // pawn hanging under the eagle came into the kill box under them and was put back on checkpoint 2 - the search read
        // triggers as nothing. A kill box (KillVolume: the course puts the pawn back) is solid to the eagle's room while it
        // carries (the whole HangDepth; not to the lower room it hovers in over a stop or a pawn - many sections lay low kill
        // boxes on the floor beside where pawns stand), KillMargin more round its sides (the pawn swings out) and KillUnder
        // under the room's foot, and its top counts as a floor for the height band.
        readonly List<Bounds> kills = new List<Bounds>();
        const float KillMargin = 1f, KillUnder = .4f;
        bool moversOn = true;
        float moverMargin = MoverMargin;
        bool bodiesOnly;
        // R1131 PC check 2: the gallery's way left by the side and flew round the outside wall. A section entered and left
        // under a roof keeps its way under one: a cell with open sky over it costs Outdoors more.
        bool indoors;
        const float Outdoors = 3f, OutdoorsHinted = 8f;
        bool hinted;
        readonly Dictionary<int, float> extra = new Dictionary<int, float>();
        readonly Dictionary<int, byte> kinds = new Dictionary<int, byte>();   // collider instance id -> 0 ignore, 1 solid, 2 breakable
        readonly Collider[] hits = new Collider[64];
        readonly RaycastHit[] rays = new RaycastHit[32];

        /// <summary>Physics queries made so far (for the check).</summary>
        public int Queries { get; private set; }

        /// <summary>R1149: and the longest it works in one frame (ms): whole rounds of the search ask nothing new, so the queries
        /// alone let it run on - 0.1 s frames as the relief was given, in the logs of 12-22.</summary>
        public const double SliceMs = 12;
        double sliceMs = SliceMs;
        readonly System.Diagnostics.Stopwatch slice = System.Diagnostics.Stopwatch.StartNew();

        // Its share of this frame is used up: give the frame back, and slice.Restart() in the next.
        bool FrameSpent()
        {
            if (perFrame <= 0 || (spent < perFrame && slice.Elapsed.TotalMilliseconds < sliceMs)) return false;
            spent = 0;
            return true;
        }

        /// <summary>perFrame: queries before the planning gives the frame back (0: all at once, the editor check). clock: the
        /// relief's moment (the shared clock) the moving things are swept from - the same on every PC however long its model
        /// walls took; walls: the section's drawn models (none: its colliders only). MakeReady before anything is asked of it.</summary>
        public CourseEaglePlanner(PawnRushSection section, int perFrame, double clock = double.NaN, CourseEagleWalls walls = null)
        {
            this.section = section;
            frame = section.transform;
            breakable = CourseEagleHints.Breakable(section.Id);
            breakCost = CourseEagleHints.BreakCost(section.Id);
            wallBreakCost = CourseEagleHints.WallBreakCost(section.Id);
            this.walls = walls != null && walls.Ready && walls.Count > 0 ? walls : null;
            this.perFrame = perFrame;
            this.clock = double.IsNaN(clock) ? ObstacleClock.Now : clock;
        }

        readonly double clock;

        /// <summary>What moves, the cells, the kill boxes, whether it is indoors: before the ways. R1232: over as many frames as
        /// it takes, as the planning (SliceMs) - it was all done in the constructor, in one frame: every PC of 12-29 stopped
        /// 0.09 - 0.14 s together as the menagerie's relief was given ("[끊김] ... 첫 낙오자 구제").</summary>
        public IEnumerator MakeReady()
        {
            slice.Restart();
            var sweep = Movers(clock);
            while (sweep.MoveNext()) yield return sweep.Current;
            if (FrameSpent()) { yield return null; slice.Restart(); }
            Bounds();
            if (FrameSpent()) { yield return null; slice.Restart(); }
            Kills();
            // Indoors: two thirds of the places it stops at (entry, checkpoints, exit) have a roof over them.
            int places = 2, roofed = 0;
            if (Roofed(section.EntryWorld.position + Vector3.up * 2f)) roofed++;
            if (Roofed(section.ExitWorld.position + Vector3.up * 2f)) roofed++;
            foreach (var cp in section.GetComponentsInChildren<CourseCheckpoint>(true))
            {
                places++;
                if (Roofed(cp.transform.position + Vector3.up * 2f)) roofed++;
            }
            hinted = CourseEagleHints.Indoors(section.Id);
            indoors = hinted || roofed * 3 >= places * 2;
        }

        // ------------------------------------------------------------------ the ways

        /// <summary>One way per team when the section has team checkpoints, else one for both.</summary>
        public IEnumerator PlanAll(List<CourseEagleRoute> into)
        {
            bool teams = false;
            foreach (var cp in section.GetComponentsInChildren<CourseCheckpoint>(true)) teams |= !cp.Shared;
            int[] which = teams ? new[] { Teams.White, Teams.Black } : new[] { Teams.None };
            foreach (int team in which)
            {
                var route = new CourseEagleRoute { Team = team };
                var plan = Plan(route);
                while (plan.MoveNext()) yield return plan.Current;
                into.Add(route);
            }
        }

        IEnumerator Plan(CourseEagleRoute route)
        {
            // The ends: over the entry, low over the exit (riders are let go there).
            var stops = new List<(Vector3 hover, string name, bool drop, float s)>();
            Pose entry = section.EntryWorld, exit = section.ExitWorld;
            if (!FindHover(entry.position, entry.rotation * Vector3.forward, 4f, out Vector3 first))
            {
                first = Floor(entry.position) + Vector3.up * HoverUp;
                route.Notes.Add("입구 위에 자리가 없어 입구 높이 그대로 둠");
            }
            Vector3 exitAhead = exit.rotation * Vector3.forward;
            // (12-24 diagnosis: the stables' exit arch is 3.9 m wide inside, the wings 4.2 m, the drop 0.2 m from it) where
            // the wings have room round it, up to 6 m back from the exit on the exit's floor; else 1.5 m back, as before.
            bool dropped = false;
            Vector3 drop = default;
            Vector3 exitFloor = Floor(exit.position + Vector3.up * .5f);
            foreach (float back in DropBack)
            {
                if (!FindHover(exit.position - exitAhead * back, exitAhead, 3f, out Vector3 h)) continue;
                if (Mathf.Abs(h.y - HoverUp - exitFloor.y) > .6f || !FlatTo(exitFloor, h - Vector3.up * HoverUp)) continue;
                bool wide = WingsFree(h);
                if (!dropped || wide) { drop = h; dropped = true; }
                if (wide) break;
            }
            if (!dropped)
            {
                drop = Floor(exit.position) + Vector3.up * HoverUp;
                route.Notes.Add("출구 위에 자리가 없어 출구 높이 그대로 둠");
            }
            else if (!WingsFree(drop)) route.Notes.Add("출구 앞 6 m 안에 날개를 펼 자리가 없음(날개를 접고 내려놓음)");
            // Between them (12-24): places near the walking course's smoothed line, every GoalEvery m.
            Spine(route, Floor(entry.position + Vector3.up * .5f), Floor(exit.position + Vector3.up * .5f));
            float length = SpineLength;
            stops.Add((first, "입구", false, 0f));
            for (float s = GoalFirst; s < length - GoalLast; s += GoalEvery)
            {
                if (FrameSpent()) { yield return null; slice.Restart(); }
                string name = $"길 {s:0} m";
                if (!FindGoal(s, out Vector3 goal))
                {
                    route.Skipped++;
                    route.Notes.Add($"{name}: 둘레 {GoalReach:0} m 안에 독수리와 매달린 폰이 들어갈 자리가 없어 건너뜀");
                    continue;
                }
                if (Vector3.Distance(goal, stops[stops.Count - 1].hover) < StopSpacing) { route.Skipped++; continue; }
                stops.Add((goal, name, false, s));
            }
            stops.Add((drop, "출구", true, length));

            // The legs between them. R1131 PC check 10: every slow place left (1.5 - 2 m/s in five sections) was within 5 m
            // of a checkpoint the way came to and went back from (124 - 175 degrees) - a switchback of the walking course. A
            // place the way turns back over by more than TurnBack is left out and the legs are searched again ("좁거나 …
            // 날기에 부적합하다고 판단되는 경로는 과감히 버리고"; since 12-24 the smoothed line seldom turns back at all).
            var stopPoint = new List<int>();
            int unplanned = route.Unplanned, notes = route.Notes.Count;
            // (PC check 13) A place on the line the way can come to or leave only through the drawn models or past what moves
            // - inside the observatory's glass globe, which the walking course goes through - is left out as well, and the legs
            // round it searched again (a leg searched once is kept for the next rounds: the same ends, the same way).
            var legs = new Dictionary<(Vector3, Vector3), (List<Vector3> points, int pass, List<string> notes, int unplanned, List<Vector3> through)>();
            var forced = new List<bool>();
            var through = new List<List<Vector3>>();
            // (PC check 13, second run: the library's exit could be reached only through drawn models, and so each place
            // before it was left out in turn, eleven of them - the way went 300 m straight to the exit.) A place is left out
            // for a forced leg only where the leg goes through within ForcedNear of it, and only if the legs without it are
            // not forced as well: else it is put back and kept.
            var kept = new HashSet<Vector3>();
            int putAt = -1;
            (Vector3 hover, string name, bool drop, float s) put = default;
            for (int round = 0; ; round++)
            {
                route.Unplanned = unplanned;
                if (route.Notes.Count > notes) route.Notes.RemoveRange(notes, route.Notes.Count - notes);
                route.Points.Clear();
                route.Points.Add(stops[0].hover);
                stopPoint.Clear();
                stopPoint.Add(0);
                forced.Clear();
                forced.Add(false);
                through.Clear();
                through.Add(null);
                for (int i = 1; i < stops.Count; i++)
                {
                    var key = (stops[i - 1].hover, stops[i].hover);
                    if (!legs.TryGetValue(key, out var found))
                    {
                        var leg = new List<Vector3>();
                        var scratch = new CourseEagleRoute { Team = route.Team };
                        var search = Leg(stops[i - 1].hover, stops[i].hover, leg, scratch, stops[i - 1].s, stops[i].s);
                        while (search.MoveNext()) yield return search.Current;
                        legs[key] = found = (leg, scratch.Unplanned > 0 ? 99 : lastPass, new List<string>(scratch.Notes), scratch.Unplanned, new List<Vector3>(lastForced));
                    }
                    route.Unplanned += found.unplanned;
                    route.Notes.AddRange(found.notes);
                    for (int k = 1; k < found.points.Count; k++) route.Points.Add(found.points[k]);
                    stopPoint.Add(route.Points.Count - 1);
                    forced.Add(found.pass >= ForcedPass);
                    through.Add(found.through);
                }
                route.Measure();
                // The place left out last round did not help (the leg that now goes past it is forced too): back in, kept.
                if (putAt > 0 && putAt < stops.Count && forced[putAt])
                {
                    stops.Insert(putAt, put);
                    kept.Add(put.hover);
                    route.Skipped--;
                    skippedNotes.RemoveAt(skippedNotes.Count - 1);
                    putAt = -1;
                    continue;   // (each place is put back once at most: the rounds end)
                }
                putAt = -1;
                if (round >= MaxRounds) break;
                int worst = -1;
                string why = null;
                for (int i = 1; i < stops.Count && worst < 0; i++)
                {
                    if (!forced[i]) continue;
                    // the place it comes to, or the one it leaves - whichever the leg goes through near (not the ends)
                    foreach (int place in new[] { i, i - 1 })
                    {
                        if (place <= 0 || place >= stops.Count - 1 || kept.Contains(stops[place].hover)) continue;
                        bool near = through[i] == null || through[i].Count == 0;
                        if (!near)
                            foreach (var q in through[i])
                                if ((q - stops[place].hover).sqrMagnitude < ForcedNear * ForcedNear) { near = true; break; }
                        if (!near) continue;
                        worst = place;
                        why = $"{stops[place].name}: 모델이나 움직이는 것을 지나야만 닿는 곳이라 건너뜀";
                        putAt = place;
                        put = stops[place];
                        break;
                    }
                }
                if (worst < 0)
                {
                    float worstTurn = TurnBack;
                    for (int i = 1; i < stops.Count - 1; i++)
                    {
                        float turn = TurnAt(route, stopPoint[i], TurnSpan);
                        if (turn > worstTurn) { worstTurn = turn; worst = i; }
                    }
                    if (worst >= 0) why = $"{stops[worst].name}: 지나가면 길이 {worstTurn:0}° 되돌아 나가 건너뜀";
                }
                if (worst < 0) break;
                route.Skipped++;
                skippedNotes.Add(why);
                stops.RemoveAt(worst);
            }
            route.Notes.AddRange(skippedNotes);
            skippedNotes.Clear();
            for (int i = 0; i < stops.Count; i++)
                route.Stops.Add(new CourseEagleRoute.Stop { s = route.AlongTo(stopPoint[i]), hover = stops[i].hover, name = stops[i].name, drop = stops[i].drop });
            moversOn = true; moverMargin = MoverMargin; bodiesOnly = false; wallsSoft = false;
            FindSmashes(route);
        }

        // ------------------------------------------------------------------ the walking course's line (12-24)

        float SpineLength => spineAlong.Count > 0 ? spineAlong[spineAlong.Count - 1] : 0f;

        // The section's walking course from the entry to the exit - its ProgressPath (the team's), from where it passes the
        // entry to where it passes the exit; where it has none or it does not come by them, the entry, the checkpoints (the
        // shared ones and the team's, in order) and the exit - cut every SpineStep m and smoothed along itself over
        // SpineSmooth m, less toward its ends (they stay where they are).
        void Spine(CourseEagleRoute route, Vector3 entryFloor, Vector3 exitFloor)
        {
            var raw = new List<Vector3>();
            string from = null;
            var path = section.GetComponentInChildren<ProgressPath>(true);
            if (path != null && path.Count >= 2)
            {
                var pts = path.World(route.Team == Teams.Black ? Teams.Black : Teams.White);
                float a = ProgressPath.Along(pts, entryFloor, out int legA), b = ProgressPath.Along(pts, exitFloor, out int legB);
                if (b - a > 3f * SpineStep && Vector3.Distance(PointAlong(pts, a), entryFloor) < 20f && Vector3.Distance(PointAlong(pts, b), exitFloor) < 20f)
                {
                    raw.Add(entryFloor);
                    for (int i = legA + 1; i <= legB && i < pts.Count; i++) raw.Add(pts[i]);
                    raw.Add(exitFloor);
                    from = "걷는 길";
                }
            }
            if (from == null)
            {
                raw.Add(entryFloor);
                var cps = new List<CourseCheckpoint>();
                foreach (var cp in section.GetComponentsInChildren<CourseCheckpoint>(true))
                    if (cp.Shared || cp.Team == route.Team) cps.Add(cp);
                cps.Sort((x, y) => x.Number != y.Number ? x.Number.CompareTo(y.Number) : x.Team.CompareTo(y.Team));
                foreach (var cp in cps) raw.Add(cp.SpotCount >= 4 ? (cp.SpotWorld(2) + cp.SpotWorld(3)) * .5f : cp.transform.position);
                raw.Add(exitFloor);
                from = "체크포인트 줄";
            }
            float walked = 0f;
            for (int i = 1; i < raw.Count; i++) walked += Vector3.Distance(raw[i - 1], raw[i]);
            var even = new List<Vector3>();
            Even(raw, SpineStep, even);
            Smooth(even, spine, SpineSmooth / SpineStep);
            spineAlong.Clear();
            for (int i = 0; i < spine.Count; i++) spineAlong.Add(i == 0 ? 0f : spineAlong[i - 1] + Vector3.Distance(spine[i - 1], spine[i]));
            spineBase.Clear();
            int over = 0;
            for (int i = 0; i < spine.Count; i++)
            {
                float b = MoverFloor(spine[i], spine[i].y);
                if (b > spine[i].y + .5f) over++;
                spineBase.Add(b);
            }
            if (over > 0) route.Notes.Add($"움직이는 것 위로 지나는 선 {over * SpineStep:0} m (그 위를 바닥으로 셈)");
            route.Notes.Add($"{from} {walked:0} m를 다듬은 선 {SpineLength:0} m 따라감");
        }

        static Vector3 PointAlong(List<Vector3> pts, float s)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                float len = Vector3.Distance(pts[i - 1], pts[i]);
                if (s <= len || i == pts.Count - 1) return Vector3.Lerp(pts[i - 1], pts[i], len > 1e-4f ? Mathf.Clamp01(s / len) : 0f);
                s -= len;
            }
            return pts.Count > 0 ? pts[0] : Vector3.zero;
        }

        // A line cut into even steps (its ends kept).
        static void Even(List<Vector3> line, float step, List<Vector3> into)
        {
            into.Clear();
            if (line.Count == 0) return;
            into.Add(line[0]);
            float carry = 0f;
            for (int i = 1; i < line.Count; i++)
            {
                Vector3 a = line[i - 1], b = line[i];
                float len = Vector3.Distance(a, b), at = step - carry;
                while (at < len) { into.Add(Vector3.Lerp(a, b, at / len)); at += step; }
                carry = len - (at - step);
            }
            if ((into[into.Count - 1] - line[line.Count - 1]).sqrMagnitude > .01f) into.Add(line[line.Count - 1]);
            else into[into.Count - 1] = line[line.Count - 1];
        }

        // Each point the weighted middle of its neighbours (a Gaussian `sigma` points wide, narrower toward the ends: no
        // wider than a fifth of the way to the nearer end).
        static void Smooth(List<Vector3> even, List<Vector3> into, float sigma)
        {
            into.Clear();
            int n = even.Count;
            for (int k = 0; k < n; k++)
            {
                float sk = Mathf.Min(sigma, Mathf.Min(k, n - 1 - k) / 2.5f);
                if (sk < .3f) { into.Add(even[k]); continue; }
                int w = Mathf.CeilToInt(sk * 3f);
                Vector3 sum = Vector3.zero;
                float weights = 0f;
                for (int j = Mathf.Max(0, k - w); j <= Mathf.Min(n - 1, k + w); j++)
                {
                    float x = (j - k) / sk, wt = Mathf.Exp(-.5f * x * x);
                    sum += even[j] * wt;
                    weights += wt;
                }
                into.Add(sum / weights);
            }
        }

        // The smoothed line at `s` metres along it, and its way there.
        Vector3 SpineAt(float s, out Vector3 dir)
        {
            dir = Vector3.forward;
            int n = spine.Count;
            if (n == 0) return section.EntryWorld.position;
            if (n == 1) return spine[0];
            int hi = SpineIndex(s);
            if (hi < 1) hi = 1;
            int lo = hi - 1;
            Vector3 d = spine[hi] - spine[lo];
            if (d.sqrMagnitude > 1e-8f) dir = d.normalized;
            float span = spineAlong[hi] - spineAlong[lo];
            return Vector3.Lerp(spine[lo], spine[hi], span > 1e-4f ? Mathf.Clamp01((s - spineAlong[lo]) / span) : 0f);
        }

        // The first point of the line at or past `s` metres (the last point for past its end).
        int SpineIndex(float s)
        {
            int lo = 0, hi = spineAlong.Count - 1;
            if (hi < 0) return -1;
            if (s >= spineAlong[hi]) return hi;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (spineAlong[mid] < s) lo = mid + 1; else hi = mid;
            }
            return lo;
        }

        // (12-24 diagnosis: the library's chess pieces keep moving over all of the 80 m board, up to 32 m - one box to the
        // planner - and the line, the places on it and the height band all measured from the board's floor, so the way
        // went under the giant table, through its drawn legs, rather than 6 m over the pieces with 20 m under the ceiling.)
        // The top of what moves in the column over q that reaches into the eagle's band over `floor` and has room for the
        // eagle over it (GoalUp[0] up): the floor to fly over there; else `floor`.
        // Only a board of moving pieces (CourseEagleHints.MovingPieces), what this was made for: every other thing that
        // moves - a hammer's, a pendulum's swept box - is to be passed round, not flown over as a floor (PC check 14: the
        // way rose with what moves where nothing called for it).
        float MoverFloor(Vector3 q, float floor)
        {
            float best = floor;
            foreach (var m in movers)
            {
                if (!m.board) continue;
                var b = m.box;
                if (q.x < b.min.x - Girth || q.x > b.max.x + Girth || q.z < b.min.z - Girth || q.z > b.max.z + Girth) continue;
                if (b.max.y <= best || b.min.y > floor + BandHigh + HangDepth || b.max.y - floor > 60f) continue;
                if (RoomAt(new Vector3(q.x, b.max.y + GoalUp[0], q.z)) != 0) continue;
                best = b.max.y;
            }
            return best;
        }

        // A place for the way to pass near the line at `s`: over the floor under it (GoalUp, the first height there with room
        // for the eagle and the pawn hanging under it), there or round it within GoalReach - the most open (nothing within
        // 2.6, 4.2, 6 m), then the nearest, then the height first tried.
        bool FindGoal(float s, out Vector3 goal)
        {
            Vector3 c = SpineAt(s, out Vector3 dir);
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            goal = c + Vector3.up * GoalUp[0];
            float best = float.MinValue;
            bool any = false;
            for (int ring = 0; ring <= 2; ring++)
            {
                float d = ring * GoalReach * .5f;
                for (int a = 0; a < (ring == 0 ? 1 : 8); a++)
                {
                    float ang = a * Mathf.PI / 4f;
                    Vector3 q = c + (dir * Mathf.Cos(ang) + side * Mathf.Sin(ang)) * d;
                    // the floor under it, no lower than 3 m under the line (not down a shaft or over a pit's bottom)
                    float floor = Mathf.Max(Floor(q + Vector3.up * 2f).y, c.y - 3f);
                    floor = MoverFloor(q, floor);   // (the library's chess pieces: over them)
                    for (int h = 0; h < GoalUp.Length; h++)
                    {
                        Vector3 p = new Vector3(q.x, floor + GoalUp[h], q.z);
                        if (RoomAt(p) != 0) continue;
                        int open = Solid(p, 2.6f) ? 0 : Solid(p, 4.2f) ? 1 : Solid(p, 6f) ? 2 : 3;
                        float score = open * 2f - d * .3f - h * .15f;
                        if (score > best) { best = score; goal = p; any = true; }
                        break;
                    }
                }
                if (any && best >= 6f) break;   // wide open on the line itself
            }
            return any && NearestFree(goal) >= 0;
        }

        // The part of the line a leg from `sFrom` to `sTo` metres along it is near (16 m past each end; none for a leg not
        // on it - the flights' own).
        void SpineWindow(float sFrom, float sTo)
        {
            spineCost.Clear();
            spineLo = spineHi = -1;
            if (sFrom < 0f || sTo < 0f || spine.Count < 2) return;
            spineLo = Mathf.Max(0, SpineIndex(Mathf.Min(sFrom, sTo) - 16f) - 1);
            spineHi = Mathf.Min(spine.Count - 1, SpineIndex(Mathf.Max(sFrom, sTo) + 16f));
        }

        // What being away from the line costs a cell over its length (SpineTol).
        float SpineExtra(int cell)
        {
            if (spineLo < 0) return 0f;
            if (spineCost.TryGetValue(cell, out float e)) return e;
            Vector3 p = Centre(cell);
            float best = float.MaxValue;
            for (int i = spineLo; i <= spineHi; i++)
            {
                Vector3 d = p - spine[i];
                float dy = Mathf.Max(0f, Mathf.Abs(p.y - spineBase[i] - SpineLift) - SpineLoose);
                float dd = d.x * d.x + d.z * d.z + dy * dy;
                if (dd < best) best = dd;
            }
            e = SpineCost * Mathf.Max(0f, Mathf.Sqrt(best) - SpineTol);
            spineCost[cell] = e;
            return e;
        }

        /// <summary>A place the way turns back over by more than this (degrees, over TurnSpan m each side) is left out.
        /// (PC check 11 at 95: every corner smooth, but checkpoints of plain corners went too - flights 60 % as long, the banquet
        /// hall's first half skipped - and the user asked for a tour along the walking course; the slow ones were 124 - 178.)</summary>
        const float TurnBack = 115f, TurnSpan = 6f;
        const int MaxRounds = 8;
        readonly List<string> skippedNotes = new List<string>();

        // How far the way turns at one of its points (degrees): between where it comes from `span` metres before and where
        // it goes `span` metres after.
        static float TurnAt(CourseEagleRoute route, int point, float span)
        {
            var pts = route.Points;
            if (point <= 0 || point >= pts.Count - 1) return 0f;
            float here = route.AlongTo(point);
            int a = point, b = point;
            while (a > 0 && here - route.AlongTo(a) < span) a--;
            while (b < pts.Count - 1 && route.AlongTo(b) - here < span) b++;
            Vector3 din = pts[point] - pts[a], dout = pts[b] - pts[point];
            if (din.sqrMagnitude < 1e-4f || dout.sqrMagnitude < 1e-4f) return 0f;
            return Vector3.Angle(din, dout);
        }

        // ------------------------------------------------------------------ one leg

        struct Node { public float g; public int parent; public bool shut; }

        /// <summary>A way for an eagle alone is a long way round over this many times the straight line and this much more (m).</summary>
        const float LongWay = 2f, LongWayOver = 12f;

        float WayLength(Dictionary<int, Node> nodes, int cell)
        {
            float length = 0f;
            for (int up = nodes[cell].parent; up >= 0; cell = up, up = nodes[cell].parent) length += Vector3.Distance(Centre(cell), Centre(up));
            return length;
        }

        // The try the last leg was found in (-1: none; Leg's passes).
        int lastPass = -1;
        const int ForcedPass = 3;
        /// <summary>How near a place on the way a forced leg has to go through for the place to be left out (m: the
        /// observatory's globe is 14 m round its middle).</summary>
        const float ForcedNear = 16f;

        // What a cell's room costs on top of its length: something to break, a drawn model to pass through (the last try).
        float RoomCost(byte r) => r == 2 ? breakCost : r == 3 ? wallBreakCost : r == 4 ? WallThrough : 0f;

        // sFrom, sTo: where the leg's ends are along the smoothed walking line (none: -1). alone: for an eagle flying alone
        // (AloneDepth under it; a tight place at its ends; only the comfort already known), its tries up to lastTry.
        IEnumerator Leg(Vector3 from, Vector3 to, List<Vector3> leg, CourseEagleRoute route, float sFrom = -1f, float sTo = -1f,
                        bool alone = false, int lastTry = 5)
        {
            leg.Clear();
            lastForced.Clear();
            SpineWindow(sFrom, sTo);
            int start = -1, goal = -1;
            var nodes = new Dictionary<int, Node>();
            var open = new Heap();
            bool found = false;
            int popped = 0;
            lastPass = -1;
            // The tries, each less careful: what keeps moving with its margin, without it, only what moves without the clock;
            // (12-24) the drawn models passable (at WallThrough a cell: what only looks wrong before what knocks a rider
            // off - PC check 13: the observatory's way went through its turning glass globe with the moving things left out,
            // and the pawn was caught on the glass); what moves left out; both.
            // A try is left out when the one before it turned no cell down for what it would leave out (PC check 13: the
            // library's 49 s went mostly to tries that could not find more).
            bool moverMatters = true, wallMatters = true, ran3 = false, ran4 = false;
            // R1200: an eagle alone, looking a second time, takes no way round far longer than the line to its pawn while one
            // past what moves may be short (the menagerie: 60 m round for 9 m, 7 s of flying); found nothing else, that one.
            bool again = alone && lastTry > 1;
            int roundabout = -1;
            float tooLong = Vector3.Distance(from, to) * LongWay + LongWayOver;
            for (int n = 0; n <= 6 && !found; n++)
            {
            int pass = n < 6 ? n : roundabout;
            if (pass < 0 || pass > lastTry) continue;
            if (n < 6)
            {
            if ((pass == 1 || pass == 2 || pass == 4 || pass == 5) && movers.Count == 0) continue;
            if ((pass == 3 || pass == 5) && walls == null) continue;
            if ((pass == 1 || pass == 2 || pass == 4) && !moverMatters) continue;
            if (pass == 3 && !wallMatters) continue;
            if (pass == 5 && (!ran3 || !ran4 || !moverMatters || !wallMatters)) continue;
            }
            ran3 |= pass == 3; ran4 |= pass == 4;
            moversOn = pass < 4;
            moverMargin = pass == 0 ? MoverMargin : 0f;
            bodiesOnly = pass == 2;   // R1131 PC check 3: the library's proximity doors (a body, no Obstacle) still count
            wallsSoft = pass == 3 || pass == 5;
            aloneRoom = alone;
            moverBlocked = wallBlocked = false;
            nodes.Clear();
            open = new Heap();
            start = NearestFree(from); goal = NearestFree(to);
            // R1200: an eagle alone that is itself in something's room (it came breaking its way, or stooped among bars) has a
            // clear line to no cell at all: it leaves by the nearest free one (56 of the menagerie's 138 places).
            if (start < 0 && again && Within(from)) start = NearestFree(from, true);
            popped = 0;
            if (start >= 0 && goal >= 0)
            {
                Vector3 goalAt = Centre(goal);
                nodes[start] = new Node { g = 0f, parent = -1 };
                open.Push(start, Vector3.Distance(Centre(start), goalAt) * 1.4f);
                int pops = 0;
                while (open.Count > 0 && pops < popLimit)
                {
                    int cell = open.Pop();
                    var node = nodes[cell];
                    if (node.shut) continue;
                    node.shut = true;
                    nodes[cell] = node;
                    pops++;
                    if (cell == goal) { found = true; break; }
                    Split(cell, out int ci, out int cj, out int ck);
                    Vector3 here = Centre(cell);
                    for (int dk = -1; dk <= 1; dk++)
                        for (int dj = -1; dj <= 1; dj++)
                            for (int di = -1; di <= 1; di++)
                            {
                                if (di == 0 && dj == 0 && dk == 0) continue;
                                int i = ci + di, j = cj + dj, k = ck + dk;
                                if (i < 0 || j < 0 || k < 0 || i >= nx || j >= ny || k >= nz) continue;
                                int next = Index(i, j, k);
                                if (nodes.TryGetValue(next, out var seen) && seen.shut) continue;
                                byte r = Room(next);
                                if (r == 1) continue;
                                Vector3 there = Centre(next);
                                // R1131 PC check 5: the cabinet's way still went round outside its hall at any cost: in a hinted
                                // indoor section the outside is shut, but for 12 m round the leg's ends (an entry in the yard).
                                if (!alone && hinted && Outside(next) && (there - from).sqrMagnitude > 144f && (there - to).sqrMagnitude > 144f) continue;
                                float step = Vector3.Distance(here, there);
                                float comfort = alone ? (extra.TryGetValue(next, out float known) ? known : 0f) : Extra(next);
                                if (lastTight) comfort += TightCost;
                                float cost = step * (1f + comfort + SpineExtra(next)) + RoomCost(r) + (dj != 0 ? step * .15f : 0f);
                                float g = node.g + cost;
                                if (nodes.TryGetValue(next, out seen) && seen.g <= g) continue;
                                nodes[next] = new Node { g = g, parent = cell };
                                open.Push(next, g + Vector3.Distance(there, goalAt) * 1.4f);
                            }
                    if (FrameSpent()) { yield return null; slice.Restart(); }
                }
                popped = pops;
            }
            if (found && again && n < 6 && WayLength(nodes, goal) > tooLong)
            {
                found = false;
                if (roundabout < 0) roundabout = pass;
            }
            if (found) lastPass = pass;
            else
            {
                bool cut = popped >= popLimit;
                if (moversOn) moverMatters = moverBlocked || cut;
                if (!wallsSoft) wallMatters = wallBlocked || cut;
            }
            if (found && pass == 1) route.Notes.Add($"{from:F0} → {to:F0}: 움직이는 장치의 여유 {MoverMargin} m 없이 지남");
            if (found && pass == 2) route.Notes.Add($"{from:F0} → {to:F0}: 시계로 움직이는 장치를 비켜 갈 길이 없어 장치 곁을 지남(문 같은 것은 비킴)");
            if (found && pass == 3) route.Notes.Add($"{from:F0} → {to:F0}: 그려진 모델 사이에 자리가 없어 모델을 지나감");
            if (found && pass >= 4) route.Notes.Add($"{from:F0} → {to:F0}: 움직이는 것을 비켜 갈 길이 없어 그 곁을 지남" + (pass == 5 ? "(모델도 지나감)" : ""));
            }
            if (!found)
            {
                moversOn = true; moverMargin = MoverMargin; bodiesOnly = false; wallsSoft = false; aloneRoom = false;
                // No room found: straight up, over and down (a pawn carried this way may be caught; it is let go then).
                route.Unplanned++;
                string why = start < 0 ? "출발 칸 없음" : goal < 0 ? "도착 칸 없음" : popped >= popLimit ? "탐색 한도 " + popLimit : "막힘(" + popped + "칸)";
                route.Notes.Add($"{from:F0} → {to:F0}: 길을 찾지 못해 위로 넘어감 ({why})");
                float top = frame.TransformPoint(gridMin + new Vector3(0f, (ny - 1) * StepCell, 0f)).y;
                leg.Add(from);
                leg.Add(new Vector3(from.x, top, from.z));
                leg.Add(new Vector3(to.x, top, to.z));
                leg.Add(to);
                yield break;
            }
            // The cells back from the goal.
            var cells = new List<int>();
            for (int c = goal; c >= 0; c = nodes[c].parent) cells.Add(c);
            cells.Reverse();
            var raw = new List<Vector3> { from };
            var breaks = new List<bool> { false };
            var tights = new List<bool> { false };   // (the ends: a step to the next point is taken unasked)
            foreach (int c in cells) { raw.Add(Centre(c)); breaks.Add(Room(c) >= 2); tights.Add(lastTight); }
            if (lastPass >= ForcedPass) route.Notes.Add($"{from:F0} → {to:F0} 지나간 곳: {Forced(cells)}");
            raw.Add(to);
            breaks.Add(false);
            tights.Add(false);
            // Pulled straight where the room allows (through what may be broken only where the search went through it).
            float depthOf = alone ? AloneDepth : HangDepth;
            aloneRoom = false;   // (the cells are known: the lines are asked of RoomAt, which reads depthOf)
            var pulled = new List<Vector3> { raw[0] };
            var pulledBreak = new List<bool> { false };
            int at = 0;
            while (at < raw.Count - 1)
            {
                if (FrameSpent()) { yield return null; slice.Restart(); }
                int far = at + 1;
                bool any = breaks[far];
                for (int j = raw.Count - 1; j > at + 1; j--)
                {
                    bool through = false, tightLine = false;
                    for (int q = at; q <= j; q++) { through |= breaks[q]; tightLine |= tights[q]; }
                    // (a line by cells with room only for the wings drawn in is asked for that room)
                    if (tightLine) girthNow = TightGirth;
                    bool clear = Clear(raw[at], raw[j], through, depthOf, depthOf);
                    girthNow = Girth;
                    if (clear) { far = j; any = through; break; }
                }
                pulled.Add(raw[far]);
                pulledBreak.Add(any);
                at = far;
            }
            // Rounded: each corner cut twice (Chaikin), where the cut stays clear.
            for (int pass = 0; pass < 2; pass++)
            {
                var round = new List<Vector3> { pulled[0] };
                var roundBreak = new List<bool> { false };
                for (int i = 1; i < pulled.Count - 1; i++)
                {
                    Vector3 a = Vector3.Lerp(pulled[i - 1], pulled[i], .75f), b = Vector3.Lerp(pulled[i], pulled[i + 1], .25f);
                    bool through = pulledBreak[i] || pulledBreak[i + 1];
                    if (Clear(round[round.Count - 1], a, through, depthOf, depthOf) && Clear(a, b, through, depthOf, depthOf))
                    {
                        round.Add(a); roundBreak.Add(pulledBreak[i]);
                        round.Add(b); roundBreak.Add(pulledBreak[i + 1]);
                    }
                    else { round.Add(pulled[i]); roundBreak.Add(pulledBreak[i]); }
                }
                round.Add(pulled[pulled.Count - 1]);
                roundBreak.Add(pulledBreak[pulledBreak.Count - 1]);
                pulled = round;
                pulledBreak = roundBreak;
            }
            leg.AddRange(pulled);
            moversOn = true; moverMargin = MoverMargin; bodiesOnly = false; wallsSoft = false; aloneRoom = false;
            spineLo = spineHi = -1;
        }

        // (PC check 13) Where a leg found in a last try had to go through what the careful tries keep clear of: its cells
        // that a try with what moves (no margin) and the drawn models solid turns down, into lastForced; said with the drawn
        // models met there by name (the most met first) and how many of those cells are by what moves.
        readonly List<Vector3> lastForced = new List<Vector3>();
        readonly List<Collider> shellsMet = new List<Collider>();

        string Forced(List<int> cells)
        {
            lastForced.Clear();
            bool wasOn = moversOn, wasBodies = bodiesOnly, wasSoft = wallsSoft;
            float wasMargin = moverMargin;
            moversOn = true; moverMargin = 0f; bodiesOnly = false; wallsSoft = false;
            var met = new Dictionary<string, (int n, Vector3 at)>();
            int byMovers = 0;
            foreach (int c in cells)
            {
                if (Room(c) != 1) continue;
                Vector3 p = Centre(c);
                lastForced.Add(p);
                ushort f = Facts(c);
                if ((f & FMover) != 0) byMovers++;
                if ((f & FWall) == 0 || walls == null) continue;
                Capsule(p, HangDepth, out Vector3 top, out Vector3 bottom);
                shellsMet.Clear();
                walls.SolidsInto(top, bottom, Girth + WallMargin, shellsMet);
                foreach (var shell in shellsMet)
                {
                    var r = walls.SourceOf(shell);
                    string name = r == null ? shell.name : r.transform.parent != null ? r.transform.parent.name + "/" + r.name : r.name;
                    met[name] = met.TryGetValue(name, out var had) ? (had.n + 1, had.at) : (1, shell.bounds.center);
                }
            }
            moversOn = wasOn; moverMargin = wasMargin; bodiesOnly = wasBodies; wallsSoft = wasSoft;
            var order = new List<KeyValuePair<string, (int n, Vector3 at)>>(met);
            order.Sort((a, b) => b.Value.n.CompareTo(a.Value.n));
            var said = new List<string>();
            for (int i = 0; i < order.Count && i < 5; i++) said.Add($"{order[i].Key} {order[i].Value.n}칸 {order[i].Value.at:F0}");
            if (order.Count > 5) said.Add($"그 밖 {order.Count - 5}개");
            if (byMovers > 0) said.Add($"움직이는 것 곁 {byMovers}칸");
            return $"{lastForced.Count}칸 ({lastForced.Count * StepCell:0} m 남짓) - " + (said.Count > 0 ? string.Join(", ", said) : "모델 이름 없음");
        }

        // A straight line has room all along it (every 0.6 m).
        bool Clear(Vector3 a, Vector3 b, bool mayBreak, float fromDepth = HangDepth, float toDepth = HangDepth)
        {
            float d = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(d / .6f));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                byte r = RoomAt(Vector3.Lerp(a, b, t), Mathf.Lerp(fromDepth, toDepth, t));
                if (r == 1 || r >= 2 && !mayBreak) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ stops

        // A place to hover over `spot` (on or just above a floor): the floor under it, HoverUp over it, with room for the
        // eagle and the pawn under it - there or within `reach` (a ring of tries, nearer first, a little higher last).
        // (R1131 PC check 5: the room asked at a stop reached below the floor - the capsule's end ball, Girth round, under
        // HangDepth - so every stop failed and most checkpoints were flown past. Over a floor a pawn stands on it, it does
        // not hang yet: the room reaches down to 0.15 m over the floor.)
        bool FindHover(Vector3 spot, Vector3 ahead, float reach, out Vector3 hover)
        {
            Vector3 floor = Floor(spot + Vector3.up * .5f);
            hover = floor + Vector3.up * HoverUp;
            if (RoomAt(hover, HoverUp - .15f) == 0) return true;
            Vector3 f = ahead; f.y = 0f;
            f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            Vector3 r = Vector3.Cross(Vector3.up, f);
            foreach (float lift in new[] { 0f, .5f })
                for (float d = 1f; d <= reach + .01f; d += 1f)
                    for (int a = 0; a < 8; a++)
                    {
                        float ang = a * Mathf.PI / 4f;
                        Vector3 p = spot + (f * Mathf.Cos(ang) + r * Mathf.Sin(ang)) * d;
                        Vector3 fl = Floor(p + Vector3.up * .5f);
                        if (Mathf.Abs(fl.y - floor.y) > 1.2f) continue;   // not another floor
                        Vector3 h = fl + Vector3.up * (HoverUp + lift);
                        if (RoomAt(h, HoverUp + lift - .15f) == 0) { hover = h; return true; }
                    }
            return false;
        }

        static readonly float[] DropBack = { 1.5f, 3f, 4.5f, 6f };
        /// <summary>The wings' half span with a little over (the check: 2.08 m in the carry).</summary>
        const float WingClear = 2.3f;

        // Room for the spread wings at p: nothing within WingClear level round it, nor 1.2 m over it (a beat).
        bool WingsFree(Vector3 p)
        {
            Vector3 at = p + Vector3.up * .2f;
            for (int a = 0; a < 8; a++)
                if (HitsWorld(at, Quaternion.Euler(0f, a * 45f, 0f) * frame.forward, WingClear)) return false;
            return !HitsWorld(at, Vector3.up, 1.2f);
        }

        bool HitsWorld(Vector3 p, Vector3 dir, float reach)
        {
            int n = Physics.RaycastNonAlloc(p, dir, rays, reach, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            for (int i = 0; i < n; i++)
                if (Kind(rays[i].collider) != 0) return true;
            return WallRay(p, dir, reach) >= 0f;
        }

        // The floor from a to b (both on it) goes on level, every metre (no gap, no step over 0.6 m, no kill box on it).
        bool FlatTo(Vector3 a, Vector3 b)
        {
            float d = Vector3.Distance(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z));
            int n = Mathf.Max(1, Mathf.CeilToInt(d));
            for (int i = 1; i < n; i++)
            {
                Vector3 q = Vector3.Lerp(a, b, i / (float)n);
                Vector3 f = Floor(q + Vector3.up * 1f);
                if (Mathf.Abs(f.y - q.y) > .6f) return false;
                foreach (var kb in kills)
                    if (f.x > kb.min.x && f.x < kb.max.x && f.z > kb.min.z && f.z < kb.max.z && f.y < kb.max.y + .3f && f.y > kb.min.y - .3f) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ for the flights (12-22: each eagle fetches its pawn)

        /// <summary>Room for the eagle with a pawn hanging under it.</summary>
        public bool Free(Vector3 p) => RoomAt(p) == 0;

        /// <summary>Room for the eagle over a pawn standing under it (down to 0.15 m over the floor).</summary>
        public bool FreeOver(Vector3 p, float overFloor) => RoomAt(p, Mathf.Max(.5f, overFloor - .15f)) == 0;

        /// <summary>The eagle with a pawn hanging can go straight from a to b (nothing broken on the way).</summary>
        public bool ClearLine(Vector3 a, Vector3 b) => Clear(a, b, false);

        /// <summary>As ClearLine, the room under it reaching depthA at a and depthB at b (low over a standing pawn).</summary>
        public bool ClearLine(Vector3 a, Vector3 b, float depthA, float depthB) => Clear(a, b, false, depthA, depthB);

        /// <summary>A hover over a spot (the floor under it, HoverUp over it) with room for the eagle over a standing pawn.</summary>
        public bool HoverOver(Vector3 spot, Vector3 ahead, float reach, out Vector3 hover) => FindHover(spot, ahead, reach, out hover);

        /// <summary>How far up from p to the first thing solid - one of the game's colliders or a drawn model - at most
        /// max (what moves, the pawns and the eagles not counted).</summary>
        public float UpTo(Vector3 p, float max)
        {
            float best = max;
            int n = Physics.RaycastNonAlloc(p, Vector3.up, rays, max, ~0, QueryTriggerInteraction.Ignore);
            Queries++;
            for (int i = 0; i < n; i++)
                if (rays[i].distance < best && Kind(rays[i].collider) != 0) best = rays[i].distance;
            float w = WallRay(p, Vector3.up, max);
            if (w >= 0f && w < best) best = w;
            return best;
        }

        public Vector3 FloorUnder(Vector3 p) => Floor(p);

        /// <summary>Within the cells the search may use.</summary>
        public bool InBounds(Vector3 world) => CellOf(world) >= 0;

        /// <summary>A way from a to b found now, in this frame (at most maxPops cells taken), or null.</summary>
        public List<Vector3> LegNow(Vector3 a, Vector3 b, int maxPops)
        {
            int keepFrame = perFrame, keepLimit = popLimit;
            perFrame = 0;
            popLimit = maxPops;
            var leg = new List<Vector3>();
            var scratch = new CourseEagleRoute();
            var work = Leg(a, b, leg, scratch);   // (no line: the flights' own legs)
            while (work.MoveNext()) { }
            perFrame = keepFrame;
            popLimit = keepLimit;
            return scratch.Unplanned > 0 ? null : leg;
        }

        /// <summary>Room for the eagle drawn in (TightGirth) over a pawn standing under it, overFloor over its floor.</summary>
        public bool FreeOverTight(Vector3 p, float overFloor)
        {
            girthNow = TightGirth;
            bool free = RoomAt(p, Mathf.Max(.5f, overFloor - .15f)) == 0;
            girthNow = Girth;
            return free;
        }

        /// <summary>A straight line with room for the eagle drawn in (TightGirth) all along it.</summary>
        public bool ClearLineTight(Vector3 a, Vector3 b, float depthA, float depthB)
        {
            girthNow = TightGirth;
            bool clear = Clear(a, b, false, depthA, depthB);
            girthNow = Girth;
            return clear;
        }

        /// <summary>(12-24, the user: "나한테 올 때 길찾기 ai를 넣어서 버그 없이 잘 오도록") A way for an eagle flying alone to
        /// a place over its pawn, searched a little at a time (Step) while it flies: the room of an eagle alone, its last
        /// metres to a pawn in a tight place drawn in, what moves kept clear of (with its margin, then without), never through
        /// a drawn model (throughModels: FetchSearch). Way: the points (from where it was asked to `To`), null while searching or if there is none.</summary>
        public sealed class Search
        {
            internal IEnumerator work;
            internal readonly List<Vector3> leg = new List<Vector3>();
            internal readonly CourseEagleRoute scratch = new CourseEagleRoute();
            internal bool started, on, bodies, soft, alone;
            internal float margin;
            public Vector3 From, To;
            public bool Done { get; internal set; }
            public int Steps { get; internal set; }
            public List<Vector3> Way => Done && scratch.Unplanned == 0 && leg.Count >= 2 ? leg : null;
            /// <summary>What the search said last (why it found nothing, or which try found it).</summary>
            public string Said => scratch.Notes.Count > 0 ? scratch.Notes[scratch.Notes.Count - 1] : "";
        }

        /// <summary>The cells a fetch's search may take.</summary>
        public const int FetchPops = 12000;   // (PC check 14: 6000 left a pawn on a lower floor, a balcony, unreached)

        /// <summary>throughModels: (12-25, after a search found nothing) the tries go on to one through the drawn models
        /// (at WallThrough a cell: round them where it can) - an eagle that comes through a carved eave is better than one
        /// that never comes. R1200 (the build test's logs, 12-26): and on to the two past what moves. An eagle that follows its
        /// pawn into a pit, or hovers over the ice pond's ring, is inside the box a device sweeps (40 s of a saw's rail, a
        /// crocodile's swim): with that box solid no cell near it was free, so the search had no place to begin ("출발 칸 없음",
        /// some 130 times a PC in the menagerie's match, 57 in the ice pond's) and it hung there, then came straight, breaking its way. It flies
        /// alone here: what moves can knock nobody off it.</summary>
        public Search FetchSearch(Vector3 from, Vector3 to, bool throughModels = false)
        {
            var s = new Search { From = from, To = to };
            s.work = Leg(from, to, s.leg, s.scratch, -1f, -1f, true, throughModels ? 5 : 1);
            return s;
        }

        /// <summary>The search on by about `queries` queries (and 2.5 ms at most); the planner's own state as it was after.</summary>
        public void Step(Search s, int queries)
        {
            if (s == null || s.Done) return;
            int keepFrame = perFrame, keepLimit = popLimit;
            double keepSlice = sliceMs;
            perFrame = Mathf.Max(1, queries);
            sliceMs = 2.5;
            popLimit = FetchPops;
            if (s.started) { moversOn = s.on; moverMargin = s.margin; bodiesOnly = s.bodies; wallsSoft = s.soft; aloneRoom = s.alone; }
            spent = 0;
            slice.Restart();
            bool more;
            try { more = s.work.MoveNext(); }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                more = false;
                s.scratch.Unplanned++;
            }
            s.started = true;
            s.Steps++;
            s.on = moversOn; s.margin = moverMargin; s.bodies = bodiesOnly; s.soft = wallsSoft; s.alone = aloneRoom;
            moversOn = true; moverMargin = MoverMargin; bodiesOnly = false; wallsSoft = false; aloneRoom = false; girthNow = Girth;
            perFrame = keepFrame; popLimit = keepLimit; sliceMs = keepSlice;
            if (!more) s.Done = true;
        }

        // (12-22, P1 of PC check 8: the eagle slowed to 1.3 - 2 m/s in eight sections where two legs met at a checkpoint at
        // an angle, or a leg turned sharply round a wall.) The way's corners eased out where the room allows: the way cut
        // into even steps, each step moved halfway toward its neighbours' middle, again and again, only where the eagle
        // and the pawn hanging under it still have room there and halfway to each neighbour (what is broken through, and
        // the ends, stay where they are).
        public IEnumerator Relax(IList<Vector3> points, List<Vector3> into, int rounds = 24, float step = 1.5f)
        {
            into.Clear();
            if (points.Count < 3) { into.AddRange(points); yield break; }
            into.Add(points[0]);
            float carry = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 a = points[i - 1], b = points[i];
                float len = Vector3.Distance(a, b), at = step - carry;
                while (at < len) { into.Add(Vector3.Lerp(a, b, at / len)); at += step; }
                carry = len - (at - step);
            }
            if ((into[into.Count - 1] - points[points.Count - 1]).sqrMagnitude > .01f) into.Add(points[points.Count - 1]);
            else into[into.Count - 1] = points[points.Count - 1];
            for (int r = 0; r < rounds; r++)
            {
                for (int i = 1; i < into.Count - 1; i++)
                {
                    Vector3 p = into[i], mid = (into[i - 1] + into[i + 1]) * .5f;
                    Vector3 cand = p + (mid - p) * .5f;
                    if ((cand - p).sqrMagnitude < 1e-4f) continue;
                    if (RoomAt(cand) == 0 && RoomAt((cand + into[i - 1]) * .5f) == 0 && RoomAt((cand + into[i + 1]) * .5f) == 0)
                        into[i] = cand;
                    if (FrameSpent()) { yield return null; slice.Restart(); }
                }
            }
        }

        // The floor under a point (what stands still; the point itself when nothing is under it within 30 m).
        Vector3 Floor(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p, Vector3.down, rays, 30f, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            float best = float.MaxValue;
            Vector3 at = p;
            for (int i = 0; i < n; i++)
            {
                if (Kind(rays[i].collider) == 0 || rays[i].distance >= best) continue;
                best = rays[i].distance;
                at = rays[i].point;
            }
            if (walls != null)
            {
                Queries++; spent++;
                float d = walls.Ray(p, Vector3.down, 30f, out Vector3 model);
                if (d >= 0f && d < best) at = model;
            }
            return at;
        }

        // ------------------------------------------------------------------ what is there

        // The kill boxes over the section's grid (its own and the course's under it), as world boxes (KillVolume reads its
        // box axis-aligned).
        void Kills()
        {
            kills.Clear();
            var lo = Vector3.positiveInfinity; var hi = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var corner = frame.TransformPoint(gridMin + Vector3.Scale(new Vector3(nx, ny, nz) * StepCell,
                                                                         new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1)));
                lo = Vector3.Min(lo, corner); hi = Vector3.Max(hi, corner);
            }
            var grid = new Bounds((lo + hi) * .5f, hi - lo);
            foreach (var kill in Object.FindObjectsByType<KillVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var c = kill.GetComponent<Collider>();
                if (c == null || !c.enabled || !kill.isActiveAndEnabled) continue;
                var b = c.bounds;
                if (b.Intersects(grid)) kills.Add(b);
            }
        }

        // Whether the eagle's room (its capsule's two ball centres, same x and z) comes within Girth + KillMargin of a kill box
        // sideways, Girth + KillUnder up and down.
        bool InKill(Vector3 top, Vector3 bottom)
        {
            float side = Girth + KillMargin, up = Girth + KillUnder;
            foreach (var b in kills)
            {
                if (top.x < b.min.x - side || top.x > b.max.x + side || top.z < b.min.z - side || top.z > b.max.z + side) continue;
                if (top.y + up > b.min.y && bottom.y - up < b.max.y) return true;
            }
            return false;
        }

        void Bounds()
        {
            bool any = false;
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            foreach (var c in section.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy || Kind(c) == 0) continue;
                var b = c.bounds;
                if (b.size.magnitude > 800f) continue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 l = frame.InverseTransformPoint(corner);
                    if (!any) { lo = hi = l; any = true; }
                    else { lo = Vector3.Min(lo, l); hi = Vector3.Max(hi, l); }
                }
            }
            // The stops are always inside.
            foreach (var p in new[] { section.EntryLocal.position, section.ExitLocal.position })
            {
                if (!any) { lo = hi = p; any = true; }
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
            }
            lo -= new Vector3(Beside, 2f, Beside);
            hi += new Vector3(Beside, OverTop, Beside);
            // A section that reaches far (a sky box, a far backdrop): only round its way.
            Vector3 size = hi - lo;
            if (size.x > 500f || size.z > 500f || size.y > 200f)
            {
                Vector3 a = section.EntryLocal.position, b = section.ExitLocal.position;
                Vector3 l2 = Vector3.Min(a, b) - new Vector3(60f, 10f, 60f), h2 = Vector3.Max(a, b) + new Vector3(60f, 50f, 60f);
                lo = Vector3.Max(lo, l2); hi = Vector3.Min(hi, h2);
            }
            gridMin = lo;
            nx = Mathf.Max(1, Mathf.CeilToInt((hi.x - lo.x) / StepCell));
            ny = Mathf.Max(1, Mathf.CeilToInt((hi.y - lo.y) / StepCell));
            nz = Mathf.Max(1, Mathf.CeilToInt((hi.z - lo.z) / StepCell));
        }

        int Index(int i, int j, int k) => i + nx * (j + ny * k);

        void Split(int cell, out int i, out int j, out int k)
        {
            i = cell % nx;
            int rest = cell / nx;
            j = rest % ny;
            k = rest / ny;
        }

        Vector3 Centre(int cell)
        {
            Split(cell, out int i, out int j, out int k);
            return frame.TransformPoint(gridMin + new Vector3((i + .5f) * StepCell, (j + .5f) * StepCell, (k + .5f) * StepCell));
        }

        int CellOf(Vector3 world)
        {
            Vector3 l = frame.InverseTransformPoint(world) - gridMin;
            int i = Mathf.FloorToInt(l.x / StepCell), j = Mathf.FloorToInt(l.y / StepCell), k = Mathf.FloorToInt(l.z / StepCell);
            if (i < 0 || j < 0 || k < 0 || i >= nx || j >= ny || k >= nz) return -1;
            return Index(i, j, k);
        }

        /// <summary>What a cell behind something solid counts farther (m) for an eagle leaving something's room.</summary>
        const float LeaveThrough = 8f;

        // An eagle alone at p, its wings drawn in, is in something's room itself.
        bool Within(Vector3 p)
        {
            girthNow = TightGirth;
            byte room = RoomAt(p, AloneDepth);
            girthNow = Girth;
            return room != 0;
        }

        // The free cell nearest a point (within three cells), -1 for none.
        // (12-25) For an eagle alone in a try through the drawn models, a cell among them too, on a line through them.
        // leaving: from inside something's room - no line to a cell is asked to be clear, one with nothing solid between comes
        // first.
        int NearestFree(Vector3 world, bool leaving = false)
        {
            int c = CellOf(world);
            if (c < 0) return -1;
            bool loose = aloneRoom && wallsSoft;
            Split(c, out int ci, out int cj, out int ck);
            int best = -1;
            float bestD = float.MaxValue;
            for (int r = 0; r <= 3 && (best < 0 || leaving); r++)
                for (int dk = -r; dk <= r; dk++)
                    for (int dj = -r; dj <= r; dj++)
                        for (int di = -r; di <= r; di++)
                        {
                            if (Mathf.Max(Mathf.Abs(di), Mathf.Max(Mathf.Abs(dj), Mathf.Abs(dk))) != r) continue;
                            int i = ci + di, j = cj + dj, k = ck + dk;
                            if (i < 0 || j < 0 || k < 0 || i >= nx || j >= ny || k >= nz) continue;
                            int n = Index(i, j, k);
                            byte room = Room(n);
                            if (room != 0 && !(loose && room != 1)) continue;
                            float d = Vector3.Distance(Centre(n), world);
                            if (d >= bestD) continue;
                            if (leaving)
                            {
                                if (d > .01f && HitsWorld(world, (Centre(n) - world) / d, d)) d += LeaveThrough;
                                if (d < bestD) { bestD = d; best = n; }
                                continue;
                            }
                            if (aloneRoom) girthNow = TightGirth;   // (a fetch's end: over a pawn in a tight place)
                            // (PC check 15: an eagle alone was asked for a carrying eagle's room at the cell, 2.8 m under it -
                            // by a pawn on a balcony, under eaves no cell near had it, and the search ended "도착 칸 없음"
                            // over and over: 72 times at the library's eaves)
                            bool clear = aloneRoom ? Clear(world, Centre(n), loose, AloneDepth, AloneDepth) : Clear(world, Centre(n), false, HoverUp - .15f);
                            girthNow = Girth;
                            if (clear) { bestD = d; best = n; }
                        }
            return best;
        }

        // The cell's room for this try (as RoomAt of its middle).
        byte Room(int cell)
        {
            ushort f = Facts(cell);
            lastTight = (f & FTight) != 0;
            if ((f & (FSolid | FKill)) != 0) return 1;
            bool mover = moversOn && (f & (moverMargin > 0f ? FMoverWide : bodiesOnly ? FBody : FMover)) != 0;
            if (mover) moverBlocked = true;
            if ((f & FWall) != 0 && !wallsSoft) wallBlocked = true;
            if (mover || (f & FWall) != 0 && !wallsSoft) return 1;
            if ((f & FWall) != 0) return 4;
            if ((f & FWallBreak) != 0) return 3;
            return (f & FBreak) != 0 ? (byte)2 : (byte)0;
        }

        ushort Facts(int cell)
        {
            var map = aloneRoom ? factsAlone : facts;
            if (map.TryGetValue(cell, out ushort f)) return f;
            Vector3 p = Centre(cell);
            float depth = aloneRoom ? AloneDepth : HangDepth;
            f = Overlap(p, depth, Girth);
            // (PC check 14: eagles coming for a pawn on a balcony, in a narrow aisle, under eaves did not reach it in 30 s -
            // the 2 m cells there left no room for the wings spread.) Alone, the wings may be drawn in, at a cost.
            bool tight = false;
            if (aloneRoom && f == FSolid)
            {
                f = Overlap(p, depth, TightGirth);
                tight = f != FSolid;
            }
            if (f != FSolid)
            {
                Capsule(p, depth, Girth, out Vector3 top, out Vector3 bottom);
                if (!aloneRoom && InKill(top, bottom)) f |= FKill;
                if (tight) girthNow = TightGirth;
                if (NearMover(p, depth, MoverMargin, false)) f |= FMoverWide;
                if (NearMover(p, depth, 0f, false)) f |= FMover;
                if (NearMover(p, depth, 0f, true)) f |= FBody;
                girthNow = Girth;
                if (walls != null)
                {
                    Queries++; spent++;
                    Vector3 lift = aloneRoom ? Vector3.up * WallFloor : Vector3.zero;
                    byte w = walls.Room(top + lift, bottom + lift, aloneRoom ? (tight ? TightGirth : Girth) : Girth + WallMargin, false);
                    if (w == 1 && aloneRoom && !tight)
                    {
                        Capsule(p, depth, TightGirth, out Vector3 tTop, out Vector3 tBottom);
                        Queries++; spent++;
                        w = walls.Room(tTop + lift, tBottom + lift, TightGirth, false);
                        tight = w != 1;
                    }
                    if (w == 1) f |= FWall;
                    else if (w != 0) f |= FWallBreak;
                }
                if (tight) f |= FTight;
            }
            map[cell] = f;
            return f;
        }

        // What a capsule (WingTop up, `depth` down, `girth` round) at p meets of the game's colliders: FSolid, FBreak or 0.
        ushort Overlap(Vector3 p, float depth, float girth)
        {
            Capsule(p, depth, girth, out Vector3 top, out Vector3 bottom);
            int n = Physics.OverlapCapsuleNonAlloc(top, bottom, girth, hits, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            ushort f = 0;
            for (int i = 0; i < n; i++)
            {
                byte k = Kind(hits[i]);
                if (k == 1) return FSolid;
                if (k == 2) f = FBreak;
            }
            return f;
        }

        // 0 free, 1 something solid, 2 only something that may be broken, 3 only a drawn model that may be broken
        // (CourseEagleWalls), 4 a drawn model (the last try, wallsSoft).
        byte RoomAt(Vector3 p) => RoomAt(p, HangDepth);

        // The capsule's two ball centres for a reach of WingTop up and `depth` down, Girth (or `girth`) round.
        static void Capsule(Vector3 p, float depth, out Vector3 top, out Vector3 bottom) => Capsule(p, depth, Girth, out top, out bottom);

        static void Capsule(Vector3 p, float depth, float girth, out Vector3 top, out Vector3 bottom)
        {
            float up = WingTop - girth, down = depth - girth;
            if (up < -down) up = -down;
            top = p + Vector3.up * up;
            bottom = p - Vector3.up * down;
        }

        byte RoomAt(Vector3 p, float depth)
        {
            Capsule(p, depth, girthNow, out Vector3 top, out Vector3 bottom);
            int n = Physics.OverlapCapsuleNonAlloc(top, bottom, girthNow, hits, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            byte worst = 0;
            for (int i = 0; i < n; i++)
            {
                byte k = Kind(hits[i]);
                if (k == 1) return 1;
                if (k == 2) worst = 2;
            }
            if (depth >= HangDepth - .01f && InKill(top, bottom)) return 1;
            if (moversOn && NearMover(p, depth, moverMargin, bodiesOnly)) return 1;
            if (walls != null)
            {
                byte w = WallRoom(top, bottom, depth);
                if (w == 1) return 1;
                if (w > worst) worst = w;
            }
            return worst;
        }

        // R1131 (7): the same room among the drawn models (CourseEagleWalls) - carrying, WallMargin wider; low over a standing
        // pawn, WallFloor higher (a model's floor, a rug lies a little over the grey box's).
        byte WallRoom(Vector3 top, Vector3 bottom, float depth)
        {
            Queries++; spent++;
            if (depth >= HangDepth - .01f) return walls.Room(top, bottom, girthNow + WallMargin, wallsSoft);
            Vector3 lift = Vector3.up * WallFloor;
            return walls.Room(top + lift, bottom + lift, girthNow, wallsSoft);
        }

        // Whether the eagle's room at p (the hanging pawn swinging a little lower, `depth` down) comes within `margin` of a
        // moving thing (bodies: only what moves without the clock).
        bool NearMover(Vector3 p, float depth, float margin, bool bodies)
        {
            Vector3 top = p + Vector3.up * WingTop, bottom = p - Vector3.up * Mathf.Min(depth, HangDepth);
            float reach = girthNow + margin;
            foreach (var m in movers)
            {
                if (bodies && m.clocked) continue;
                if (m.round)
                {
                    Vector3 c = m.centre;
                    float y = Mathf.Clamp(c.y, bottom.y, top.y);
                    if ((new Vector3(p.x, y, p.z) - c).sqrMagnitude < (m.radius + reach) * (m.radius + reach)) return true;
                }
                else
                {
                    var b = m.box;
                    b.Expand(reach * 2f);
                    if (p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z && top.y > b.min.y && bottom.y < b.max.y) return true;
                }
            }
            return false;
        }

        // What keeps moving in the section: colliders on a body or under an Obstacle (not characters, not the eagles), one
        // bounds for each such thing.
        IEnumerator Movers(double now)
        {
            var poses = new Dictionary<Obstacle, (Vector3 at, Quaternion turn)[]>();
            var groups = new Dictionary<int, Bounds>();
            var clocked = new HashSet<int>();
            foreach (var c in section.GetComponentsInChildren<Collider>(false))
            {
                if (FrameSpent()) { yield return null; slice.Restart(); }
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (c.GetComponentInParent<ICharacterDriver>() != null || c.GetComponentInParent<CourseEagleBird>() != null) continue;
                if (c.GetComponentInParent<ChessFight.ProtectKing.HeadquartersPrivacyDoor>() != null) continue;   // held open (CourseEagles.Begin)
                var obstacle = c.GetComponentInParent<Obstacle>();
                Component owner = obstacle;
                if (owner == null) owner = c.attachedRigidbody;
                if (owner == null) continue;
                // R1232: where it goes, once for all its colliders (each asked for all of it again, and an animal has many), and
                // over frames too: a roaming carriage works its way out as it is asked (51 ms, the carriage yard).
                (Vector3 at, Quaternion turn)[] way = null;
                if (obstacle != null && !poses.TryGetValue(obstacle, out way))
                {
                    way = new (Vector3 at, Quaternion turn)[SweepSamples + 1];
                    for (int s = 0; s <= SweepSamples && way != null; s++)
                    {
                        if (FrameSpent()) { yield return null; slice.Restart(); }
                        if (!Pose(obstacle, now, s, way)) way = null;
                    }
                    poses[obstacle] = way;
                    if (c == null) continue;
                }
                var b = c.bounds;
                if (b.size.magnitude > 400f) continue;
                // R1131 PC check 2: a pendulum's, a carried board's bounds now are far less than they sweep - an Obstacle
                // is a function of the clock, so its colliders' corners are carried through the next SweepSeconds.
                if (obstacle != null) { b = Swept(obstacle, b, way); clocked.Add(obstacle.GetInstanceID()); }
                int id = owner.GetInstanceID();
                if (groups.TryGetValue(id, out var had)) { had.Encapsulate(b); groups[id] = had; }
                else groups[id] = b;
            }
            foreach (var pair in groups)
            {
                var b = pair.Value;
                float radius = b.extents.magnitude;
                movers.Add(new Mover { box = b, centre = b.center, radius = radius, round = radius <= 8f, clocked = clocked.Contains(pair.Key) });
            }
            // A board whose pieces move (CourseEagleHints.MovingPieces): the box round all of them, up to their tops.
            var pieces = CourseEagleHints.MovingPieces(section.Id);
            if (pieces != null)
            {
                bool any = false;
                var board = new Bounds();
                foreach (var c in section.GetComponentsInChildren<Collider>(false))
                {
                    if (c == null || !c.enabled || c.isTrigger || c.attachedRigidbody != null) continue;
                    if (System.Array.IndexOf(pieces, c.gameObject.name) < 0 || c.bounds.size.y < 8f) continue;
                    if (!any) { board = c.bounds; any = true; }
                    else board.Encapsulate(c.bounds);
                }
                if (any) movers.Add(new Mover { box = board, centre = board.center, radius = board.extents.magnitude, round = false, clocked = false, board = true });
            }
        }

        const float SweepSeconds = 40f;
        const int SweepSamples = 160;

        // Sample s of where the obstacle is through the next SweepSeconds; false: it cannot say.
        static bool Pose(Obstacle obstacle, double clock, int s, (Vector3 at, Quaternion turn)[] poses)
        {
            try
            {
                obstacle.PoseAt(clock + SweepSeconds * s / SweepSamples, out Vector3 at, out Quaternion r);
                poses[s] = (at, r);
                return true;
            }
            catch (System.Exception) { return false; }
        }

        static Bounds Swept(Obstacle obstacle, Bounds now, (Vector3 at, Quaternion turn)[] poses)
        {
            if (poses == null) return now;
            var t = obstacle.transform;
            Vector3 here = t.position;
            Quaternion turn = t.rotation, back = Quaternion.Inverse(turn);
            var local = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = now.center + Vector3.Scale(now.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                local[i] = back * (corner - here);
            }
            var swept = now;
            foreach (var (at, r) in poses)
            {
                float far = (at - here).sqrMagnitude;
                if (float.IsNaN(far) || far > 250000f) continue;   // a far cut (a roaming plan)
                for (int i = 0; i < 8; i++) swept.Encapsulate(at + r * local[i]);
            }
            return swept;
        }

        bool Squeezed(Vector3 p)
        {
            Vector3 low = p - Vector3.up * 1.3f;
            foreach (var at in new[] { p, low })
            {
                if (Hits(at, Vector3.right, 3f) && Hits(at, Vector3.left, 3f)) return true;
                if (Hits(at, Vector3.forward, 3f) && Hits(at, Vector3.back, 3f)) return true;
            }
            return false;
        }

        bool Hits(Vector3 p, Vector3 dir, float reach)
        {
            dir = frame.TransformDirection(dir);
            int n = Physics.RaycastNonAlloc(p, dir, rays, reach, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            for (int i = 0; i < n; i++)
                if (Kind(rays[i].collider) != 0) return true;
            return WallRay(p, dir, reach) >= 0f;
        }

        // How far a line goes before a drawn model (-1: not within reach, or no models).
        float WallRay(Vector3 p, Vector3 dir, float reach)
        {
            if (walls == null) return -1f;
            Queries++; spent++;
            return walls.Ray(p, dir, reach);
        }

        // How much a cell's way costs over its length: near walls, and out of the height band over the floor.
        float Extra(int cell)
        {
            if (extra.TryGetValue(cell, out float e)) return e;
            Vector3 p = Centre(cell);
            e = 0f;
            // (12-24: nothing within 4.3 m - the reach of Squeezed's rays from p and 1.3 m under it - is no gap either: the
            // eight rays are not asked; PC check 13, the library's planning)
            bool close = true;
            if (Solid(p, 2.6f)) e += 2f;   // R1131 PC check: 1 / .35 still took the telescope's tube, wall-hugging climbs
            else if (Solid(p, 4.3f)) e += .6f;
            else
            {
                close = false;
                if (Solid(p, 6f)) e += .2f;   // 12-24 "여유롭게 공간을 확보해서": the open middle of a room before its sides
            }
            int n = Physics.RaycastNonAlloc(p, Vector3.down, rays, 40f, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            float below = WallRay(p, Vector3.down, 40f);
            for (int i = 0; i < n; i++)
                if (Kind(rays[i].collider) != 0 && (below < 0f || rays[i].distance < below)) below = rays[i].distance;
            foreach (var kb in kills)
                if (p.x > kb.min.x && p.x < kb.max.x && p.z > kb.min.z && p.z < kb.max.z && p.y > kb.max.y && (below < 0f || p.y - kb.max.y < below))
                    below = p.y - kb.max.y;
            // (12-24 diagnosis) and over what moves, its top (the library's chess pieces: the band over them)
            foreach (var m in movers)
            {
                if (!m.board) continue;   // (as MoverFloor)
                var mb = m.box;
                if (p.x > mb.min.x - Girth && p.x < mb.max.x + Girth && p.z > mb.min.z - Girth && p.z < mb.max.z + Girth && p.y > mb.max.y
                    && (below < 0f || p.y - mb.max.y < below))
                    below = p.y - mb.max.y;
            }
            if (below >= 0f) e += .08f * (Mathf.Max(0f, BandLow - below) + Mathf.Max(0f, below - BandHigh));
            // R1131 PC check 4: the cabinet's way threaded a gap between its hall wall's pieces and the pawn swinging
            // under it struck them four times: a cell between walls on both sides within 2.5 m (a gap, a doorway) costs more.
            if (close && Squeezed(p)) e += 3f;
            // R1131 PC check 11: the library's way ran 260 m under the table tops a hand over the floor, the banquet hall's
            // along under its ceiling - no drone shot. A cell with something solid within HeadRoom over the eagle's wings costs
            // Ceilinged more (in a low room every cell does, and nothing changes there).
            int over = Physics.RaycastNonAlloc(p, Vector3.up, rays, WingTop + HeadRoom, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            bool ceiling = WallRay(p, Vector3.up, WingTop + HeadRoom) >= 0f;
            for (int i = 0; i < over && !ceiling; i++) ceiling = Kind(rays[i].collider) != 0;
            if (ceiling) e += Ceilinged;
            if (indoors && (hinted ? Outside(cell) : !Roofed(p))) e += hinted ? OutdoorsHinted : Outdoors;
            extra[cell] = e;
            return e;
        }

        readonly Dictionary<int, bool> outside = new Dictionary<int, bool>();

        bool Outside(int cell)
        {
            if (outside.TryGetValue(cell, out bool o)) return o;
            Vector3 p = Centre(cell);
            // (PC check 6: the gallery's hall has no ceiling collider over its skylight - open sides alone say outside.)
            o = OpenSides(p) >= 3;
            outside[cell] = o;
            return o;
        }

        // Of eight level directions, how many meet nothing within 60 m (outside a building, along its outer wall: half).
        int OpenSides(Vector3 p)
        {
            int open = 0;
            for (int a = 0; a < 8; a++)
            {
                Vector3 dir = Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward;
                int n = Physics.RaycastNonAlloc(p, dir, rays, 60f, ~0, QueryTriggerInteraction.Ignore);
                Queries++; spent++;
                bool hit = false;
                for (int i = 0; i < n && !hit; i++) hit = Kind(rays[i].collider) != 0;
                if (!hit) hit = WallRay(p, dir, 60f) >= 0f;
                if (!hit) open++;
            }
            return open;
        }

        bool Roofed(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p, Vector3.up, rays, 80f, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            for (int i = 0; i < n; i++)
                if (Kind(rays[i].collider) != 0) return true;
            return WallRay(p, Vector3.up, 80f) >= 0f;
        }

        bool Solid(Vector3 p, float radius)
        {
            int n = Physics.OverlapSphereNonAlloc(p, radius, hits, ~0, QueryTriggerInteraction.Ignore);
            Queries++; spent++;
            for (int i = 0; i < n; i++)
                if (Kind(hits[i]) != 0) return true;
            if (walls == null) return false;
            Queries++; spent++;
            return walls.Near(p, radius);
        }

        // What a collider is to the eagle: 0 nothing (a trigger, a moving thing - it has a body or is a clock-driven
        // Obstacle -, a character, an eagle's own leg), 1 solid, 2 breakable.
        public byte Kind(Collider c)
        {
            if (c == null) return 0;
            int id = c.GetInstanceID();
            if (kinds.TryGetValue(id, out byte k)) return k;
            k = 1;
            if (!c.enabled || c.isTrigger || c.attachedRigidbody != null || c.GetComponentInParent<Obstacle>() != null ||
                c.GetComponentInParent<ICharacterDriver>() != null || c.GetComponentInParent<CourseEagleBird>() != null) k = 0;
            else if (Breakable(c.transform)) k = 2;
            kinds[id] = k;
            return k;
        }

        public bool Breakable(Transform t)
        {
            if (breakable == null) return false;
            // (PC check 6: "PG portrait box floor" matched "portrait" - what is stood on or holds the room up is never broken.)
            string own = t != null ? t.name.ToLowerInvariant() : "";
            foreach (string keep in new[] { "floor", "wall", "mass", "rail", "deck", "ledge", "ceiling" })
                if (own.Contains(keep)) return false;
            for (int up = 0; up < 4 && t != null && t != frame; up++, t = t.parent)
            {
                string name = t.name.ToLowerInvariant();
                foreach (var b in breakable)
                    if (name.Contains(b)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ breaking through

        // Along the finished way: what may be broken that it passes through, gathered into one smash per stretch, with the
        // pictures round it (by name, or thin small boards - a dressing's model of the same wall). Since 12-24 also the drawn
        // models standing free it passes through (CourseEagleWalls: their copies go with them, so a later look at the room
        // finds them gone); and the stretches where the last try went through a model that may not be broken, for the notes.
        void FindSmashes(CourseEagleRoute route)
        {
            if (route.Length <= 0f || breakable == null && walls == null) return;
            // R1131 PC check 4: the gallery's portrait rooms are 3.3 m deep, so one stretch took all four partitions at the
            // first one's moment. Each broken thing now has its own moment (where the eagle first reaches it); things
            // reached within 1 m of each other go together.
            var first = new Dictionary<Collider, float>();
            var last = new Dictionary<Collider, float>();
            var order = new List<Collider>();
            var shells = new List<Collider>();
            int through = 0;
            float throughM = 0f;
            bool inside = false;
            for (float s = 0f; s <= route.Length; s += .5f)
            {
                Vector3 p = route.At(s, out _);
                Capsule(p, HangDepth, out Vector3 top, out Vector3 bottom);
                if (breakable != null)
                {
                    int n = Physics.OverlapCapsuleNonAlloc(top, bottom, Girth + .3f, hits, ~0, QueryTriggerInteraction.Ignore);
                    Queries++;
                    for (int i = 0; i < n; i++)
                    {
                        if (Kind(hits[i]) != 2) continue;
                        if (!first.ContainsKey(hits[i])) { first[hits[i]] = s; order.Add(hits[i]); }
                        last[hits[i]] = s;
                    }
                }
                if (walls != null)
                {
                    shells.Clear();
                    if (walls.Breakables > 0) walls.Breaking(top, bottom, Girth + WallMargin + .3f, shells);
                    foreach (var c in shells)
                    {
                        if (!first.ContainsKey(c)) { first[c] = s; order.Add(c); }
                        last[c] = s;
                    }
                    bool now = walls.Solids(top, bottom, Girth) > 0;
                    Queries += 2;
                    if (now) { throughM += .5f; if (!inside) through++; }
                    inside = now;
                }
            }
            order.Sort((x, y) => first[x] != first[y] ? first[x].CompareTo(first[y]) : x.GetInstanceID().CompareTo(y.GetInstanceID()));
            CourseEagleRoute.Smash current = null;
            foreach (var c in order)
            {
                float s = first[c];
                if (current == null || s - current.s0 > 1f)
                {
                    current = new CourseEagleRoute.Smash { s0 = s, s1 = s, at = route.At(s, out _) };
                    route.Smashes.Add(current);
                }
                current.colliders.Add(c);
                current.s1 = Mathf.Max(current.s1, last[c]);
            }
            foreach (var smash in route.Smashes)
            {
                bool games = false;
                foreach (var c in smash.colliders)
                {
                    var model = walls != null ? walls.SourceOf(c) : null;
                    if (model != null) { if (!smash.renderers.Contains(model)) smash.renderers.Add(model); }
                    else games = true;
                }
                if (games)
                {
                    Vector3 a = route.At(smash.s0 - 1f, out _), b = route.At(smash.s1 + 1f, out _);
                    foreach (var r in section.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r is SkinnedMeshRenderer || r is ParticleSystemRenderer || r.GetComponentInParent<CourseEagleBird>() != null) continue;
                        if (smash.renderers.Contains(r)) continue;
                        var box = r.bounds;
                        Vector3 near = Closest(a, b, box.center);
                        box.Expand(Girth * 2f + .6f);
                        if (!box.Contains(near)) continue;
                        // (Not thin things in general: the skylight's glass went with the partitions under it.)
                        if (Breakable(r.transform) || InsideSmashed(r.bounds, smash.colliders)) smash.renderers.Add(r);
                    }
                }
                smash.at = route.At(smash.s0, out _);
            }
            route.Notes.Add($"부수고 지나가는 곳 {route.Smashes.Count}");
            if (through > 0) route.Notes.Add($"부술 수 없는 모델을 그대로 지나는 곳 {through} ({throughM:0.#} m)");
        }

        // R1131 PC check 3: the gallery's dressed partition (a model over the grey block, neither thin nor named) stood
        // after its collider was broken: a picture that is mostly (60 %) within what is broken goes with it.
        static bool InsideSmashed(Bounds picture, List<Collider> smashed)
        {
            float volume = picture.size.x * picture.size.y * picture.size.z;
            if (volume <= 1e-6f) return false;
            foreach (var c in smashed)
            {
                var box = c.bounds;
                box.Expand(.6f);
                Vector3 lo = Vector3.Max(box.min, picture.min), hi = Vector3.Min(box.max, picture.max);
                Vector3 d = Vector3.Max(Vector3.zero, hi - lo);
                if (d.x * d.y * d.z >= .6f * volume) return true;   // PC check 5: 80 % left partition 4's model standing
            }
            return false;
        }

        static Vector3 Closest(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 d = b - a;
            float t = d.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude) : 0f;
            return a + d * t;
        }

        // A binary heap of cells by cost; ties go to the lower cell number (the same on every PC).
        sealed class Heap
        {
            readonly List<(float f, int cell)> items = new List<(float, int)>();
            public int Count => items.Count;

            static bool Less((float f, int cell) a, (float f, int cell) b) => a.f < b.f || a.f == b.f && a.cell < b.cell;

            public void Push(int cell, float f)
            {
                items.Add((f, cell));
                int i = items.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (!Less(items[i], items[p])) break;
                    (items[i], items[p]) = (items[p], items[i]);
                    i = p;
                }
            }

            public int Pop()
            {
                int top = items[0].cell;
                int last = items.Count - 1;
                items[0] = items[last];
                items.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < items.Count && Less(items[l], items[m])) m = l;
                    if (r < items.Count && Less(items[r], items[m])) m = r;
                    if (m == i) break;
                    (items[i], items[m]) = (items[m], items[i]);
                    i = m;
                }
                return top;
            }
        }
    }
}
