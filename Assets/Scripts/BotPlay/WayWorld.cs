using System;
using System.Collections.Generic;
using System.Diagnostics;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What the way planner keeps for a whole match (-botWay, Tools/BotPlay/PLANNER_SPEC.md): a map for each section the bots
    // come to (made when the first one does), the dangers, and who rides or is about to land on which platform.
    public sealed partial class WayWorld
    {
        readonly BotWorld world;
        readonly PawnRushRound round;
        readonly Func<int, int, List<Vector3>> routeOf;                 // the runner's route of a section for a team
        readonly Dictionary<int, WayMap> maps = new Dictionary<int, WayMap>();
        readonly Dictionary<WayMap, double> used = new Dictionary<WayMap, double>();
        List<WayDanger> dangers;
        /// <summary>Every danger of the round's sections (found when they are first asked for).</summary>
        public List<WayDanger> Dangers => dangers ?? (dangers = WayDangers.Build(round, world));
        public readonly List<WayPilot> Pilots = new List<WayPilot>();
        public int Only = -1;                                            // a pilot's one section (no map of the next ones); -1: all
        double tickMs;
        int ticks;

        public WayWorld(BotWorld world, PawnRushRound round, Func<int, int, List<Vector3>> routeOf)
        {
            this.world = world;
            this.round = round;
            this.routeOf = routeOf;
            // (R1149: what is kept for every map was the last match's too - the room for kept marks filled match after match till
            // nothing new was kept, and the last round's things stayed held. In a real match only: a run of several offline goes on
            // as it was measured)
            if (!ObstacleClock.Shared) return;
            WayMap.KeptCodes = 0;
            WayMap.CostBook.Clear();
            WayPilot.ForgetClaims();
        }

        static bool SameRoute(List<Vector3> a, List<Vector3> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if ((a[i] - b[i]).sqrMagnitude > .25f) return false;
            return true;
        }

        // The section's map for a team (one for both when their routes are the same); null: it could not be made.
        public WayMap MapOf(int section, int team) => MapOf(section, team, false);

        // The furthest section a team has come to: what the maps ahead are made again and warmed by.
        void Reach(int section, int team)
        {
            if (prebuilding || team < 0 || team > 1 || section <= reached[team]) return;
            int was = reached[team];
            reached[team] = section;
            RebuildNext(was, section, team);   // (WayWorld.Rebuild.cs)
        }

        WayMap MapOf(int section, int team, bool later)
        {
            if (section < 0 || section >= round.Sections.Count || (Only >= 0 && section != Only)) return null;
            int key = section * 2 + team;
            Reach(section, team);
            if (RoutesOf(section) != null && !helped.Contains(section)) return null;   // (prepared ways: no map - WayWorld.Routes.cs)
            if (maps.TryGetValue(key, out var map))
            {
                if (map != null)
                {
                    // (R1149, real time: one still being made - made again as the team came to its section, Rebuild - is hurried, not
                    // finished in this frame: the bot walks the route till it is done, as one that finds it Unready)
                    if (map.Building && !prebuilding && BuildBudgetMs > 0) { map.Wanted = true; return null; }
                    // (a map still being made, or brought up to the clock, is finished now: a bot needs it)
                    if (map.Building) FinishBuild(map);
                    if (!prebuilding && Late(map, ObstacleClock.Now)) return null;
                    if (map.Warming) map.Warm(ObstacleClock.Now, 1e9);
                    used[map] = ObstacleClock.Now;
                }
                return map;
            }
            var mine = routeOf(section, team);
            var theirs = routeOf(section, 1 - team);
            if (SameRoute(mine, theirs) && maps.TryGetValue(section * 2 + 1 - team, out map)) { maps[key] = map; return map; }
            var watch = Stopwatch.StartNew();
            double now = ObstacleClock.Now;
            map = null;
            try
            {
                if (dangers == null) dangers = WayDangers.Build(round, world);
                var seeds = new List<Vector3>();
                foreach (var cp in round.Sections[section].GetComponentsInChildren<CourseCheckpoint>(true))
                    if (cp != null && (cp.Shared || cp.Team == team))
                        for (int i = 0; i < cp.SpotCount; i++) seeds.Add(cp.SpotWorld(i));
                // (real time, later: the floor too a piece at a time - the floors were the go's last 0.8 s, rtd 12-18)
                map = WayMap.Later(world, world.Eyes, section, mine, theirs, seeds, false, out var floor);
                var job = new BuildJob { Map = map, It = Steps(map, floor).GetEnumerator(), Section = section, Team = team, Start = mine[0], Began = now };
                if (later && BuildBudgetMs > 0)
                {
                    map.Building = true;
                    jobs.Add(job);
                }
                else
                {
                    long f0 = WayMap.Spent[WayMap.FloorSlot];
                    WayMap.RunBuild(job.It, 0.0);
                    job.FloorMs = (WayMap.Spent[WayMap.FloorSlot] - f0) * 1000.0 / Stopwatch.Frequency;
                    job.Ms = watch.Elapsed.TotalMilliseconds - job.FloorMs;
                    Built(job);
                    used[map] = now;
                }
            }
            catch (Exception e)
            {
                map = null;
                world.Fault("the way map of section " + (section + 1), e);
                world.Line("way_error")?.S("what", "map").I("sec", section).S("msg", e.GetType().Name + ": " + e.Message)
                     .S("at", e.StackTrace != null && e.StackTrace.Length > 400 ? e.StackTrace.Substring(0, 400) : e.StackTrace).End();
            }
            maps[key] = map;
            return map;
        }

        // Real time: the maps of the sections after the first made a piece at a time while the race runs, BuildBudgetMs a frame,
        // in the sections' order (12-18: all of them at the go stopped JY's second game for 9.2 s, 왕실 금고실's alone 4.2).
        // One a bot asks for first is finished there and then. 0: each made at once (simulated runs).
        public static double BuildBudgetMs;
        sealed class BuildJob
        {
            public WayMap Map;
            public IEnumerator<int> It;
            public int Section, Team, Seeds;
            public Vector3 Start;
            public double FloorMs, Ms, Began, DoneAt;
            public bool Done, Back;      // (Back: a back map - its floor is all of it)
            public WayMap Old;           // R1128: a map made again in real time - the one it takes the place of when done (Rebuild.cs)
            public double CatchMs;       // R1128: its catch-up to the clock after the build (way_caught)
            public int CatchCalls;
        }

        // A map's pieces: its floor, then its timetable, dangers and field from the moment the floor is done (less to catch up).
        IEnumerable<int> Steps(WayMap map, IEnumerable<int> floor)
        {
            foreach (int slot in floor) yield return slot;
            foreach (int slot in map.BuildSteps(ObstacleClock.Now, dangers)) yield return slot;
        }
        readonly List<BuildJob> jobs = new List<BuildJob>();
        double buildMs;
        public int BuiltLater;

        // A map's build done: its way from the route's start, and its line.
        void Built(BuildJob job)
        {
            var map = job.Map;
            int at = map.NodeNear(job.Start, 2f, 2f);
            // (-botWayPartial: the way the break's goals give is no way across - the route's rules still take the bots over the
            // break, RouteOnlyFor; vp4/vp5 had it as a way, and nobody let the route have them at the vault's face, 12-19)
            map.NoWay = at < 0 || map.V[at] >= WayMap.Reached || map.PartialAt >= 0f;
            int reach = 0;
            for (int i = 0; i < map.N; i++) if (map.V[i] < WayMap.Reached) reach++;
            NoteBuilt(map, job.Section);   // (WayWorld.Rebuild.cs)
            world.Line("way_map")?.I("sec", job.Section).I("team", job.Team).S("built", map.BuildText).I("with_way", reach).I("dangers", Count(job.Section))
                 .F("from_start_s", at >= 0 ? Mathf.Min(map.V[at], 9999f) : -1f, "0.#").F("floor_ms", (float)job.FloorMs, "0")
                 .F("ms", (float)(job.FloorMs + job.Ms), "0").F("build_s", (float)(ObstacleClock.Now - job.Began), "0.#")
                 .S("spent_s", WayMap.SpentText()).S("route_way", map.RealRoute ?? map.RouteText()).S("floor_parts", map.FloorTimes).End();
            // (-botWayPartial: a map with no way across leads as far as its way goes - WayMap.FindPartial, in its build)
            if (map.PartialNote != null && (map.NoWay || map.PartialAt >= 0f))
            {
                // (the route's way with the break's goals in; its probes are the real field's, already taken)
                int probes = map.Probes.Count;
                string withGoals = map.PartialAt >= 0f ? map.RouteText() : "";
                if (map.Probes.Count > probes) map.Probes.RemoveRange(probes, map.Probes.Count - probes);
                world.Line("way_partial")?.I("sec", job.Section).I("team", job.Team).S("what", map.PartialNote)
                     .F("at_s", map.PartialAt, "0.#").F("from_m", map.PartialFrom, "0.#").S("route_way", withGoals).End();
            }
            foreach (var probe in map.Probes) world.Line("way_probe")?.I("sec", job.Section).I("team", job.Team).S("what", probe).End();
            // (every break of a map with no way across, WayMap.Breaks.cs)
            if (map.NoWay && !job.Back && !map.ToRoute) world.Line("way_breaks")?.I("sec", job.Section).I("team", job.Team).S("breaks", map.BreaksText()).End();
            foreach (var spot in WayMap.SpotsAsked()) world.Line("way_spot")?.I("sec", job.Section).I("team", job.Team).S("what", map.SpotText(spot)).End();
            // (real time: its back map a piece at a time from now, before a bot falls there - made when the first did, it
            // stopped the race 150 - 340 ms, rtd 12-18)
            if (map.NoWay && BuildBudgetMs > 0 && !backs.ContainsKey(job.Section * 2 + job.Team) && RoutesOf(job.Section) == null) MakeBack(job.Section, job.Team, true, true);
        }

        // A map whose build is still going: all the rest of it now (its first tick brings it on to the clock).
        void FinishBuild(WayMap map)
        {
            for (int i = 0; i < jobs.Count; i++)
            {
                if (jobs[i].Map != map) continue;
                var job = jobs[i];
                jobs.RemoveAt(i);
                RunJob(job, 0.0);
                break;
            }
            map.Building = false;
        }

        // Some of a build (budgetMs; 0: the rest); true once it is done. (A map with no way gets its back map when a bot first
        // needs it, SmartBot.WayBack: made here it stopped the race 176 ms, rtb_new 12-18; at the go it was in the stop there.)
        bool RunJob(BuildJob job, double budgetMs)
        {
            long t0 = Stopwatch.GetTimestamp();
            if (job.Done)
            {
                // (a map a bot waits for: on to the clock before it is handed over)
                bool caught;
                // (R1149: more of it once it has been at it for 10 s, as BringUp - for one that no bot waits for, twice at most)
                double more = Math.Max(1.0, (ObstacleClock.Now - job.DoneAt) / 10.0);
                if (!job.Map.Wanted) more = Math.Min(2.0, more);
                try { caught = job.Map.CatchUp(ObstacleClock.Now, budgetMs > 0 ? budgetMs * more : 1e9); }
                catch (Exception e)
                {
                    caught = true;
                    world.Line("way_error")?.S("what", "catch_up").I("sec", job.Section).S("msg", e.GetType().Name + ": " + e.Message).End();
                }
                double cms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                buildMs += cms;
                PlanSpent(cms);
                job.CatchMs += cms;
                job.CatchCalls++;
                if (!caught) return false;
                world.Line("way_caught")?.I("sec", job.Section).I("team", job.Team).F("ms", (float)job.CatchMs, "0").I("calls", job.CatchCalls)
                     .I("again", job.Old != null ? 1 : 0).F("build_s", (float)(ObstacleClock.Now - job.Began), "0.#").End();
                job.Map.Building = false;
                if (job.Old != null) SwapIn(job);   // R1128 (WayWorld.Rebuild.cs)
                return true;
            }
            bool done;
            long f0 = WayMap.Spent[WayMap.FloorSlot];
            try { done = WayMap.RunBuild(job.It, budgetMs); }
            catch (Exception e)
            {
                done = true;
                job.Map.NoWay = true;
                job.Map.Building = false;
                if (!job.Map.Floored) Drop(job.Map);
                world.Fault("the way map of section " + (job.Section + 1), e);
                world.Line("way_error")?.S("what", job.Back ? "back" : "build").I("sec", job.Section).S("msg", e.GetType().Name + ": " + e.Message)
                     .S("at", e.StackTrace != null && e.StackTrace.Length > 400 ? e.StackTrace.Substring(0, 400) : e.StackTrace).End();
                job.Ms += (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                return true;
            }
            double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            double fms = (WayMap.Spent[WayMap.FloorSlot] - f0) * 1000.0 / Stopwatch.Frequency;
            job.FloorMs += fms;
            job.Ms += ms - fms;
            buildMs += ms;
            PlanSpent(ms);
            if (!done) return false;
            if (job.Back)
            {
                BackBuilt(job);
                job.Map.Building = false;
                return true;
            }
            BuiltLater++;
            Built(job);
            job.Done = true;
            job.DoneAt = ObstacleClock.Now;
            // (CatchUp next; a map made again too, R1128. R1149: not one with no way at all - it is never ticked, and to bring one on
            // to the clock can take a slow PC 10 s of its frames)
            bool idle = job.Map.NoWay && job.Map.PartialAt < 0f && !TickNoWay;
            if ((job.Map.Wanted || job.Old != null) && budgetMs > 0 && !idle) return false;
            job.Map.Building = false;
            if (job.Old != null) SwapIn(job);
            return true;
        }

        // R1149, real time: a map that is behind the clock as a bot comes to it - still being made ready (Warm: the team ran faster
        // than it), or left alone since it was made - was brought up to it in that one frame, 4.1 s for 왕실 금고실's whole window
        // (JY's PC, 12-21). It is brought up over the frames now, before any build (Builds), and the route's rules have the bots
        // till it is there, as with one still being made (Unready). A map with no way across is not ticked: never late.
        readonly Dictionary<WayMap, double> late = new Dictionary<WayMap, double>();   // (since when)

        bool Late(WayMap map, double now, int steps = 15)
        {
            if (BuildBudgetMs <= 0 || (map.NoWay && map.PartialAt < 0f && !TickNoWay)) return false;
            if (late.ContainsKey(map)) return true;
            // (one whose timetable is all there but not yet the dangers' marks on it, 128 steps of them, is late too)
            if (!map.Short(now, steps) && !map.Warming) return false;
            map.Unwarm();
            late[map] = now;
            return true;
        }

        // The one that has waited longest, WantedBuildMs of it - and more once it has waited 10 s, so that it gets there on a PC
        // that needs that much a frame only to keep up with the clock. True when there was one.
        bool BringUp()
        {
            if (late.Count == 0) return false;
            WayMap map = null;
            foreach (var kv in late) if (map == null || kv.Value < late[map]) map = kv.Key;
            double now = ObstacleClock.Now;
            long s0 = Stopwatch.GetTimestamp();
            bool there;
            try { there = map.CatchUp(now, WantedBuildMs * Math.Max(1.0, (now - late[map]) / 10.0)); }
            catch (Exception e)
            {
                there = true;
                world.Line("way_error")?.S("what", "bring_up").I("sec", map.Section).S("msg", e.GetType().Name + ": " + e.Message).End();
            }
            double ms = (Stopwatch.GetTimestamp() - s0) * 1000.0 / Stopwatch.Frequency;
            buildMs += ms;
            PlanSpent(ms);
            if (ms > 20.0) NoteSpike("way_late sec " + map.Section + " " + ms.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms");
            if (!there) return true;
            world.Line("way_late")?.I("sec", map.Section).F("s", (float)(now - late[map]), "0.#").End();
            late.Remove(map);
            used[map] = now;
            return true;
        }

        // Once a frame, after the bots have stepped: the next build's pieces, in what the frame's way budget has left (BuildBudgetMs
        // at most; a piece can be 5 ms, a step's hops in 왕실 금고실). A frame whose searches have had it all gives none, but one
        // in 8 gives a piece anyway: in rtb_new (12-18) the builds took 170 ms a second of the carriage yard's busiest seconds,
        // and its frame rate fell from 40 to 31 - 37. A map a bot waits for (Unready) goes first, WantedBuildMs a frame.
        int buildSkips;

        public void Builds()
        {
            if (BringUp()) return;
            if (jobs.Count == 0) return;
            var job = jobs[0];
            foreach (var j in jobs) if (j.Map.Wanted) { job = j; break; }
            double room = BuildBudgetMs;
            if (job.Map.Wanted) room = RoutesOf(job.Section) != null ? Math.Min(HelpBuildMs, WantedBuildMs) : WantedBuildMs;
            // (R1149: one made again, with only the clock left to catch up with, has 3 ms of every frame. In what the frame left over it
            // made fewer steps than the clock, under 35 frames a second in 왕실 금고실, and never got there - nor did any map behind it
            // begin)
            else if (job.Done) room = Math.Min(3.0, WantedBuildMs);
            else if (PlanBudgetMs > 0)
            {
                if (budgetFrame != Time.frameCount) { budgetFrame = Time.frameCount; budgetSpent = 0; }
                room = Math.Min(BuildBudgetMs, PlanBudgetMs - budgetSpent);
                if (room < 1.0)
                {
                    if (++buildSkips < 8) return;
                    room = .5;
                }
            }
            buildSkips = 0;
            // (R1128: a call over 20 ms - a piece far over its room - logged, and named in the host's slow-frame line)
            string what = job.Done ? "catch_up" : job.Back ? "back" : "build";
            bool again = job.Old != null, wanted = job.Map.Wanted;
            long s0 = Stopwatch.GetTimestamp();
            Array.Copy(WayMap.Spent, spentBefore, spentBefore.Length);
            bool done = RunJob(job, room);
            double ms = (Stopwatch.GetTimestamp() - s0) * 1000.0 / Stopwatch.Frequency;
            if (ms > 20.0 && buildSpikes < 200)
            {
                buildSpikes++;
                string parts = SpentParts();
                world.Line("way_build_spike")?.I("sec", job.Section).I("team", job.Team).S("what", what).F("ms", (float)ms, "0")
                     .F("room", (float)room, "0.#").I("wanted", wanted ? 1 : 0).I("again", again ? 1 : 0).S("parts", parts).End();
                NoteSpike("way_build sec " + job.Section + " " + what + (again ? " (made again)" : wanted ? " (wanted)" : "") + " "
                          + ms.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms" + (parts.Length > 0 ? " (" + parts + ")" : ""));
            }
            if (done) jobs.Remove(job);
        }
        int buildSpikes;

        // Real time: the first section's map is made a piece at a time too (WantedBuildMs a frame), and the bots walk its route
        // until it is done (Unready; the runner's RouteOnly): its 2 s at the go stopped every match there (12-18). 8 ms a
        // frame: about 4 s. -botWayFirstAtOnce: made at the go, as before.
        public static double WantedBuildMs = 8.0;
        public static readonly bool FirstAtOnce = Array.IndexOf(BotPlayConfig.Args, "-botWayFirstAtOnce") >= 0;

        // The section's map is still being made: the bot walks the route meanwhile, and the build is hurried.
        public bool Unready(int section, int team)
        {
            if (RoutesOf(section) != null) return false;   // (its prepared ways have them meanwhile)
            if (!maps.TryGetValue(section * 2 + team, out var map) || map == null) return false;
            if (!map.Building) return late.ContainsKey(map);
            map.Wanted = true;
            return true;
        }

        // The section's map for the team knows no way from its start to its end (the royal library: its books, stamps,
        // typewriter door and giant chess are not seen by the eyes yet). The runner walks such a section by the route's rules.
        public bool NoWay(int section, int team)
        {
            if (RoutesOf(section) != null) return false;
            // (a map made already is read without counting as used, so the next section's map is not ticked early)
            if (!maps.TryGetValue(section * 2 + team, out var map)) map = MapOf(section, team);
            // (R1149, real time: not known yet - the route's rules meanwhile, as Unready)
            else if (map != null && map.Building && !prebuilding && BuildBudgetMs > 0) { map.Wanted = true; return true; }
            else if (map != null && map.Building) FinishBuild(map);
            return map != null && map.NoWay;
        }

        // A route-walked section's map of the way back to its route (SmartBot.WayBack): every beat box of the section mapped,
        // not only the 14 m band round the route (the war room's return stairs stand 16 - 22 m off its route), and its
        // seconds to the route's own floor, not to its end. Static: never ticked. Only where the section's map has no way.
        readonly Dictionary<int, WayMap> backs = new Dictionary<int, WayMap>();

        public WayMap BackOf(int section, int team)
        {
            if (section < 0 || section >= round.Sections.Count || (Only >= 0 && section != Only)) return null;
            int key = section * 2 + team;
            if (!backs.TryGetValue(key, out var back))
            {
                // (R1216: a team's game room is always walked by the route's rules and has no way back map - MakeBack gives none. But
                // NoWay was asked first, and made the room's whole way map at once to answer: 115 - 160 ms in one frame when a
                // team's first bot fell there, bench 12-28, then ticked for 5 s, and nobody ever read it)
                if (round.Sections[section] == null || round.Sections[section].GetComponent<MiniGameSection>() != null)
                {
                    Reach(section, team);
                    backs[key] = null;
                    return null;
                }
                if (maps.TryGetValue(key, out var made) && made != null && made.Building) return null;   // (not yet known: Unready)
                back = MakeBack(section, team, NoWay(section, team), true);
            }
            // (R1149, real time: one still being made is hurried, and the route's rules have the bot meanwhile - finished here it
            // stopped a race for 1.3 s)
            if (back != null && back.Building && BuildBudgetMs > 0) { back.Wanted = true; return null; }
            // (one still being made: the rest now - a bot fell there before it was done)
            if (back != null && back.Building) FinishBuild(back);
            return back;
        }

        // Real time (later): a map with no way gets its back map a piece at a time as soon as that is known (Built), before a
        // bot falls there; else at once.
        WayMap MakeBack(int section, int team, bool noWay, bool later)
        {
            int key = section * 2 + team;
            var s = round.Sections[section];
            WayMap back = null;
            if (s == null || s.GetComponent<MiniGameSection>() != null || !noWay) { backs[key] = null; return null; }
            var mine = routeOf(section, team);
            var theirs = routeOf(section, 1 - team);
            if (SameRoute(mine, theirs) && backs.TryGetValue(section * 2 + 1 - team, out back)) { backs[key] = back; return back; }
            var watch = Stopwatch.StartNew();
            try
            {
                var seeds = new List<Vector3>();
                foreach (var cp in s.GetComponentsInChildren<CourseCheckpoint>(true))
                    if (cp != null && (cp.Shared || cp.Team == team))
                        for (int i = 0; i < cp.SpotCount; i++) seeds.Add(cp.SpotWorld(i));
                // (a seed every 6 m of every beat box, every 3 m up it: the floors there are flooded from it, and the band
                // round it holds all the box)
                foreach (var beat in s.Beats)
                    for (float y = beat.min.y + 1f; y < beat.max.y + 1f; y += 3f)
                        for (float z = beat.min.z; z < beat.max.z + 3f; z += 6f)
                            for (float x = beat.min.x; x < beat.max.x + 3f; x += 6f)
                                seeds.Add(s.transform.TransformPoint(new Vector3(Mathf.Min(x, beat.max.x), y, Mathf.Min(z, beat.max.z))));
                back = WayMap.Later(world, world.Eyes, section, mine, theirs, seeds, true, out var floor);
                var job = new BuildJob { Map = back, It = floor.GetEnumerator(), Section = section, Team = team, Began = ObstacleClock.Now, Back = true, Seeds = seeds.Count };
                if (later && BuildBudgetMs > 0)
                {
                    back.Building = true;
                    jobs.Add(job);
                }
                else
                {
                    WayMap.RunBuild(job.It, 0.0);
                    job.Ms = watch.Elapsed.TotalMilliseconds;
                    BackBuilt(job);
                }
            }
            catch (Exception e)
            {
                back = null;
                world.Fault("the way back of section " + (section + 1), e);
                world.Line("way_error")?.S("what", "back").I("sec", section).S("msg", e.GetType().Name + ": " + e.Message)
                     .S("at", e.StackTrace != null && e.StackTrace.Length > 400 ? e.StackTrace.Substring(0, 400) : e.StackTrace).End();
            }
            backs[key] = back;
            return back;
        }

        void BackBuilt(BuildJob job)
        {
            var back = job.Map;
            int reach = 0;
            for (int i = 0; i < back.N; i++) if (back.V[i] < WayMap.Reached) reach++;
            world.Line("way_back_map")?.I("sec", job.Section).I("team", job.Team).S("built", back.BuildText).I("nodes", back.N).I("with_way", reach)
                 .I("goals", back.Goals.Count).I("seeds", job.Seeds).F("ms", (float)(job.FloorMs + job.Ms), "0")
                 .F("build_s", (float)(ObstacleClock.Now - job.Began), "0.#").S("floor_parts", back.FloorTimes).End();
        }

        // A map whose floor failed is no map (as when it failed at once).
        void Drop(WayMap map)
        {
            foreach (var k in new List<int>(maps.Keys)) if (maps[k] == map) maps[k] = null;
            foreach (var k in new List<int>(backs.Keys)) if (backs[k] == map) backs[k] = null;
        }

        int Count(int section)
        {
            int n = 0;
            foreach (var d in dangers) if (d.Section == section) n++;
            return n;
        }

        // -botWayPrebuild (on in real time): every section's maps for both teams, made at the race start. A map takes 1 - 4.5 s,
        // which in real time would stop the game when the first bot comes to its section; here it stops the start instead.
        // The maps then wait unused (no Tick) until a bot asks for one.
        public void Prebuild()
        {
            var watch = Stopwatch.StartNew();
            int made = 0, failed = 0;
            first = -1;
            prebuilding = true;
            for (int section = 0; section < round.Sections.Count; section++)
            {
                if (round.Sections[section] == null || round.Sections[section].GetComponent<MiniGameSection>() != null) continue;
                // (the first section's maps now - the bots start in it -, the others' floors now and the rest a piece at a time)
                if (first < 0) first = section;
                for (int team = 0; team < 2; team++)
                {
                    var map = MapOf(section, team, section != first || !FirstAtOnce);
                    if (map == null) { failed++; continue; }
                    made++;
                    if (!map.Building && map.NoWay) BackOf(section, team);
                }
            }
            prebuilding = false;
            used.Clear();
            world.Line("way_prebuild")?.I("sections", round.Sections.Count).I("maps", made).I("none", failed).I("later", jobs.Count)
                 .F("ms", (float)watch.Elapsed.TotalMilliseconds, "0").End();
        }

        // Real time: the way's work of one frame stops at PlanBudgetMs (the maps' tick and the searches; a bot whose plan is
        // due waits a frame or two, one without a plan never). Simulated runs: no budget.
        public static double PlanBudgetMs;
        static int budgetFrame = -1;
        static double budgetSpent;

        public static bool PlanRoom()
        {
            if (PlanBudgetMs <= 0) return true;
            if (budgetFrame != Time.frameCount) { budgetFrame = Time.frameCount; budgetSpent = 0; }
            return budgetSpent < PlanBudgetMs;
        }

        // A bot with no plan at all plans past the budget, one a frame: at the start all eight have none, and eight searches
        // in one frame stopped it for 85 ms (rt3, 12-18).
        static int forceFrame = -1;

        public static bool ForceRoom()
        {
            if (PlanBudgetMs <= 0) return true;
            if (forceFrame == Time.frameCount) return false;
            forceFrame = Time.frameCount;
            return true;
        }

        public static void PlanSpent(double ms)
        {
            if (PlanBudgetMs <= 0) return;
            if (budgetFrame != Time.frameCount) { budgetFrame = Time.frameCount; budgetSpent = 0; }
            budgetSpent += ms;
        }

        // R1149: once a frame before a real match's go: the maps the bots start on are made first (Unready: Wanted), then ticked as
        // if they were used, so that none is behind the clock at the first step.
        public void Ready()
        {
            if (first < 0) return;
            for (int team = 0; team < 2; team++)
                if (!Unready(first, team)) MapOf(first, team);
            Tick();
        }
        int first = -1;      // the first section with a map (Prebuild)

        // Once a frame, before the bots step: the maps anyone has used in the last seconds go on with the clock.
        public double TickGap;                                           // real time: at least this long between two ticks
        // -botWayTickNoWay: maps with no way across warmed and ticked as before 12-18 21:10 (to compare)
        public static readonly bool TickNoWay = Array.IndexOf(BotPlayConfig.Args, "-botWayTickNoWay") >= 0;
        // -botWayPartial (a test): a map with no way across leads as far as its way goes (WayMap.FindPartial)
        public static readonly bool Partial = Array.IndexOf(BotPlayConfig.Args, "-botWayPartial") >= 0;

        // -botWayPartial: the seconds at the node under `feet` on the section's map (Far: none) and the map's break (-1: no
        // partial way there, or its map is not made yet).
        // (`from`: the route's metre where its way goes on past the break; `along`: the metres along the route at `feet`)
        public float PartialValue(int section, int team, Vector3 feet, out float at, out float from, out float along)
        {
            at = from = along = -1f;
            if (!Partial || !maps.TryGetValue(section * 2 + team, out var map) || map == null || map.Building || map.PartialAt < 0f
                || late.ContainsKey(map)) return WayMap.Far;   // (R1149: behind the clock - the route's rules till it is there)
            at = map.PartialAt;
            from = map.PartialFrom;
            along = map.AlongOf(feet);
            int n = map.NodeNear(feet, 1.6f, 1.2f);
            if (n < 0) return WayMap.Far;
            // (a bot on its way, walked by the route's rules or not: the map is kept up with the clock, ready for the planner)
            if (map.V[n] < WayMap.Reached)
            {
                if (Late(map, ObstacleClock.Now, 5)) { at = from = along = -1f; return WayMap.Far; }
                used[map] = ObstacleClock.Now;
            }
            map.StageOf(map.V[n], ref at, ref from);   // (the break its way ends at: WayMap.Stages.cs)
            return map.V[n];
        }
        int spikes;

        // Real time: the next section's map of each team made ready a little at a time (WayMap.Warm), WarmBudgetMs a tick.
        public static double WarmBudgetMs;
        readonly int[] reached = { -1, -1 };      // the furthest section each team has asked a map of
        bool prebuilding;
        public int WarmedMaps;

        // The next map is made ready once the team's first bot is this many seconds from its section's end (or the team is in
        // a section without a map: a mini-game): ready from the start, sec 2's map was ticked for 150 s first (rt3, 12-18).
        const float WarmWithin = 25f;

        bool NearEnd(int team, int section)
        {
            if (RoutesOf(section) == null && (!maps.TryGetValue(section * 2 + team, out var here) || here == null || here.NoWay)) return true;
            foreach (var p in Pilots)
            {
                if (p.Team != team) continue;
                float left = p.ToEnd(section);
                if (left >= 0f && left < WarmWithin) return true;
            }
            return false;
        }

        public static int Rewarmed;   // (R1128: maps warmed again after they fell behind the clock - the host's cost line)

        void Warm(double now)
        {
            for (int team = 0; team < 2; team++)
            {
                if (reached[team] < 0 || !NearEnd(team, reached[team])) continue;
                for (int section = reached[team] + 1; section < round.Sections.Count; section++)
                {
                    if (!maps.TryGetValue(section * 2 + team, out var next) || next == null) continue;   // (a mini-game, none made)
                    if (next.Building) break;                                                              // (Builds is on it)
                    // (a map with no way across is route-walked: nobody plans on it, so it is neither warmed nor ticked. JY's
                    // second game of 12-18: 왕실 금고실's was marked used here for 7.5 minutes while two bots stood within 25 s of
                    // 대연회장's end, and its decks' solve took 30-42 ms each second of it)
                    if (next.NoWay && next.PartialAt < 0f && !TickNoWay) continue;   // (-botWayPartial: one with a way to its break is planned on)
                    // (R1128: one warmed long ago and then left - its team fell back from the section's end, no tick for 38 s or
                    // more - has a window behind the clock, and its next tick would fill it all again at once: 4.1 s for 왕실
                    // 금고실 in a 6v6 bench, 12-21. Warmed again a little at a time, from where its window stands)
                    if (next.Warmed && next.Behind(now))
                    {
                        next.Unwarm();
                        Rewarmed++;
                        world.Line("way_rewarm")?.I("sec", section).I("team", team).End();
                    }
                    if (next.Warmed) { used[next] = now; break; }
                    try
                    {
                        if (next.Warm(now, WarmBudgetMs))
                        {
                            used[next] = now;
                            WarmedMaps++;
                            world.Line("way_warm")?.I("sec", section).I("team", team).End();
                        }
                    }
                    catch (Exception e)
                    {
                        if (now >= errorAt)
                        {
                            errorAt = now + 5.0;
                            world.Line("way_error")?.S("what", "warm").I("sec", section).S("msg", e.GetType().Name + ": " + e.Message).End();
                        }
                    }
                    break;
                }
            }
        }
        readonly long[] spentBefore = new long[WayMap.Spent.Length];
        double lastTick = double.NegativeInfinity;

        public void Tick()
        {
            double now = ObstacleClock.Now;
            if (TickGap > 0 && now - lastTick < TickGap) return;
            lastTick = now;
            var watch = Stopwatch.StartNew();
            WatchRoutes(now);
            foreach (var kv in used)
            {
                if (now - kv.Value > 5.0 || (kv.Key.NoWay && kv.Key.PartialAt < 0f && !TickNoWay)) continue;
                // (R1149, real time: used again after it was left alone - a bot back near the way to a break, PartialValue; the next
                // section's as its team comes to the end once more, Warm - it is brought up over the frames, not in this tick: 1.5 s
                // in one frame for 왕실 금고실's, bench 12-23)
                if (Late(kv.Key, now)) continue;
                long s0 = Stopwatch.GetTimestamp();
                Array.Copy(WayMap.Spent, spentBefore, spentBefore.Length);
                try
                {
                    kv.Key.Tick(now);
                    // (way_spike: a map's tick over 25 ms - a section entered after its map stood still, a fresh batch)
                    double ms = (Stopwatch.GetTimestamp() - s0) * 1000.0 / Stopwatch.Frequency;
                    if (ms > 25.0 && spikes < 200)
                    {
                        spikes++;
                        string parts = SpentParts();
                        world.Line("way_spike")?.I("sec", kv.Key.Section).F("ms", (float)ms, "0").S("parts", parts).End();
                        // (R1128: the host's slow-frame line says it too - a hosted world writes no log)
                        NoteSpike("way_spike sec " + kv.Key.Section + " " + ms.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                                  + " ms" + (parts.Length > 0 ? " (" + parts + ")" : ""));
                    }
                }
                catch (Exception e)
                {
                    if (now < errorAt) continue;
                    errorAt = now + 5.0;
                    world.Fault("the way map of section " + (kv.Key.Section + 1), e);
                    world.Line("way_error")?.S("what", "tick").I("sec", kv.Key.Section).S("msg", e.GetType().Name + ": " + e.Message)
                         .S("at", e.StackTrace != null && e.StackTrace.Length > 400 ? e.StackTrace.Substring(0, 400) : e.StackTrace).End();
                }
            }
            if (WarmBudgetMs > 0) Warm(now);
            tickMs += watch.Elapsed.TotalMilliseconds;
            PlanSpent(watch.Elapsed.TotalMilliseconds);
            ticks++;
        }

        double errorAt;

        // R1128: the last map tick over 25 ms (its section, its milliseconds, its parts) and the frame it was in, for the
        // host's slow-frame lines (HostBotCost.SlowNote; PawnRushBotRunner.HostedUpdate).
        public static string SpikeNote;
        public static int SpikeFrame = -1;

        static void NoteSpike(string note)
        {
            int frame = UnityEngine.Time.frameCount;
            SpikeNote = SpikeFrame == frame && SpikeNote != null ? SpikeNote + "; " + note : note;
            SpikeFrame = frame;
        }

        // The pieces' parts since spentBefore was taken, 1 ms and over ("floor=12 hops=30").
        string SpentParts()
        {
            string parts = "";
            for (int i = 0; i < spentBefore.Length; i++)
            {
                double p = (WayMap.Spent[i] - spentBefore[i]) * 1000.0 / Stopwatch.Frequency;
                if (p >= 1.0) parts += (parts.Length > 0 ? " " : "") + WayMap.SpentName(i) + "=" + p.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            }
            return parts;
        }

        // The milliseconds spent so far on the maps' ticks and on the pilots' plans (frame_stats' way_parts).
        public double TickMs => tickMs;
        public double BuildMs => buildMs;
        public double PlanMs
        {
            get
            {
                double p = 0;
                foreach (var x in Pilots) p += x.PlanMs;
                return p;
            }
        }

        // The milliseconds spent so far on the maps' ticks and the pilots' plans (frame_stats).
        public double SpentMs
        {
            get
            {
                double p = tickMs + buildMs;
                foreach (var x in Pilots) p += x.PlanMs;
                return p;
            }
        }

        public void Finish()
        {
            double plan = 0;
            int plans = 0;
            foreach (var p in Pilots) { plan += p.PlanMs; plans += p.Plans; }
            world.Line("way_end")?.I("maps", used.Count).F("tick_ms", (float)(tickMs / Math.Max(1, ticks)), "0.###").I("ticks", ticks)
                 .I("built_later", BuiltLater).F("build_ms", (float)buildMs, "0")
                 .F("max_piece_ms", (float)(WayMap.MaxPieceTicks * 1000.0 / Stopwatch.Frequency), "0.#")
                 .S("max_piece", WayMap.MaxPieceSlot >= 0 ? WayMap.SpentName(WayMap.MaxPieceSlot) : "-")
                 .F("plan_ms", (float)(plan / Math.Max(1, plans)), "0.###").I("plans", plans).S("spent_s", WayMap.SpentText()).End();
            // The dearest movers and dangers to mark, and how far the searches went.
            var rows = new List<KeyValuePair<(object, int), long[]>>(WayMap.CostBook);
            rows.Sort((a, b) => b.Value[0].CompareTo(a.Value[0]));
            var text = new System.Text.StringBuilder();
            double ms = 1000.0 / Stopwatch.Frequency;
            for (int i = 0; i < rows.Count && i < 14; i++)
            {
                var (what, how) = rows[i].Key;
                string name = what is BotEyes.Mover m ? "mover " + m.Type + "/" + m.Name : what is WayDanger d ? "danger " + d.Type + "/" + d.Name : "?";
                text.Append(how == 0 ? "fill " : how == 1 ? "fresh " : how == 3 ? "fresh_decks " : "loose ").Append(name).Append(' ')
                    .Append((rows[i].Value[0] * ms).ToString("0")).Append("ms/").Append(rows[i].Value[1]).Append("; ");
            }
            world.Line("way_cost")?.S("marks", text.ToString()).I("searches", (int)WayMap.Searches)
                 .F("search_ms", (float)(WayMap.SearchTicks * ms / Math.Max(1, WayMap.Searches)), "0.###")
                 .F("expanded", (float)WayMap.SearchExpanded / Math.Max(1, WayMap.Searches), "0").F("states", (float)WayMap.SearchStates / Math.Max(1, WayMap.Searches), "0")
                 .I("max_states", WayMap.SearchMaxStates).I("full", (int)WayMap.SearchFull)
                 .F("expand_ms", (float)(WayMap.SearchExpandTicks * ms / Math.Max(1, WayMap.Searches)), "0.###")
                 .F("board_ms", (float)(WayMap.SearchBoardTicks * ms / Math.Max(1, WayMap.Searches)), "0.###")
                 .I("marks_reused", (int)WayMap.MarksReused).I("marks_laid", (int)WayMap.MarksLaid).I("kept_codes", (int)WayMap.KeptCodes)
                 .F("arrive_ms", (float)(WayMap.SearchArriveTicks * 1000.0 / Stopwatch.Frequency / Math.Max(1, WayMap.Searches)), "0.000")
                 .F("over_ms", (float)(WayMap.SearchOverTicks * 1000.0 / Stopwatch.Frequency / Math.Max(1, WayMap.Searches)), "0.000")
                 .F("link_ms", (float)(WayMap.SearchLinkTicks * 1000.0 / Stopwatch.Frequency / Math.Max(1, WayMap.Searches)), "0.000")
                 .I("over_calls", (int)(WayMap.SearchOverCalls / Math.Max(1, WayMap.Searches))).I("add_states", (int)(WayMap.SearchAddStates / Math.Max(1, WayMap.Searches)))
                 .I("flight_calls", (int)(WayMap.FlightCalls / Math.Max(1, WayMap.Searches)))
                 .F("flight_ms", (float)(WayMap.FlightTicks * 1000.0 / Stopwatch.Frequency / Math.Max(1, WayMap.Searches)), "0.000")
                 .I("meet_poses", (int)(BotEyes.MeetPoses / Math.Max(1, WayMap.Searches)))
                 .I("search_cuts", (int)WayMap.SearchCuts).I("search_aheads", (int)WayMap.SearchAheads).F("search_worst_ms", (float)WayMap.SearchWorstMs, "0").I("search_worst_sec", WayMap.SearchWorstSec).I("searches_over25", (int)WayMap.SearchOver25)
                 .F("flight_kept", WayMap.FlightCalls > 0 ? (float)WayMap.FlightKept / WayMap.FlightCalls : 0f, "0.000")
                 .F("flight_miss_ms", (float)(WayMap.FlightMissTicks * 1000.0 / Stopwatch.Frequency / Math.Max(1, WayMap.Searches)), "0.000")
                 .I("watch_calls", (int)(WayMap.FlightWatchCalls / Math.Max(1, WayMap.Searches)))
                 .F("watch_ms", (float)(WayMap.FlightWatchTicks * 1000.0 / Stopwatch.Frequency / Math.Max(1, WayMap.Searches)), "0.000")
                 .S("flight_verify", WayMap.Verify ? $"{WayMap.FlightDiffer}/{WayMap.FlightVerified}" : "off")
                 .S("verify", WayMap.Verify ? $"keep {WayMap.VerifyKeepBad}/{WayMap.VerifyKeepChecked} deck {WayMap.VerifyDeckBad}/{WayMap.VerifyDeckChecked} "
                                              + $"clear {WayMap.VerifyClearBad}/{WayMap.VerifyClearChecked} touch {WayMap.VerifyTouchBad}/{WayMap.VerifyTouchChecked}" : "off").End();
        }
    }
}
