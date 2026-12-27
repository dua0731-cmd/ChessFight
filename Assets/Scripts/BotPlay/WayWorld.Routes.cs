using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The match's courses with prepared ways (R1152, RouteBook): made once, at the race's start where the maps would have been.
    // No map is made of them, so nothing of the planner's runs there - till a bot needs it (HelpMap).
    public sealed partial class WayWorld
    {
        readonly Dictionary<int, RouteCourse> routes = new Dictionary<int, RouteCourse>();

        public RouteCourse RoutesOf(int section)
        {
            if (section < 0 || section >= round.Sections.Count) return null;
            if (routes.TryGetValue(section, out var c)) return c;
            var s = round.Sections[section];
            var book = s != null && world.Eyes != null ? RouteBook.For(s.Id) : null;
            if (book != null)
            {
                try
                {
                    if (dangers == null) dangers = WayDangers.Build(round, world);
                    c = new RouteCourse(world, round, section, book, dangers);
                }
                catch (Exception e)
                {
                    c = null;
                    Debug.LogError("[BotPlay] prepared ways of " + s.Id + ": " + e);
                }
            }
            routes[section] = c;
            return c;
        }

        // Where a course ends (world z).
        public float ExitZ(int section)
        {
            var s = section >= 0 && section < round.Sections.Count ? round.Sections[section] : null;
            return s != null ? s.ExitWorld.position.z : float.MaxValue;
        }

        // The planner's map after all, for a bot that the pieces do not get on: down where nobody of the records ever was, or
        // failing at one place again and again (WayPilot.Routed). Made like any other, a little a frame; null till it is there.
        readonly HashSet<int> helped = new HashSet<int>();
        const double HelpBuildMs = 3.0;

        public WayMap HelpMap(int section, int team)
        {
            if (helped.Add(section)) world.Line("route_help_map")?.I("sec", section).I("team", team).End();
            return MapOf(section, team, true);
        }

        void WatchRoutes(double now)
        {
            int broken = -1;
            foreach (var kv in routes)
            {
                try { kv.Value?.Watch(now); }
                catch (Exception e)
                {
                    broken = kv.Key;
                    Debug.LogError("[BotPlay] prepared ways of section " + (kv.Key + 1) + ": " + e);
                }
            }
            if (broken >= 0)
            {
                // (left there it would stop every bot in every frame: the planner has the course from here on)
                MapsAhead(broken);
                routes[broken] = null;
                return;
            }
            // (a course with a hole in its pieces, RouteCourse.Holes.cs: the planner may have to get the bots over it)
            int holed = -1;
            foreach (var kv in routes)
                if (kv.Value != null && kv.Value.Holed && !helped.Contains(kv.Key)) { holed = kv.Key; break; }
            if (holed >= 0) MapsAhead(holed);
        }

        // Both teams' maps of a course, made a little a frame.
        void MapsAhead(int section)
        {
            prebuilding = true;
            for (int team = 0; team < 2; team++)
                if (!maps.ContainsKey(section * 2 + team)) HelpMap(section, team);
            prebuilding = false;
            helped.Add(section);
        }
    }
}
