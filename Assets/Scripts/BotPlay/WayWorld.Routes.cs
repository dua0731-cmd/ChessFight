using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The match's courses with prepared ways (R1152, RouteBook): made once, at the race's start where the maps would have been.
    // No map is made of them, so nothing of the planner's runs there.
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

        void WatchRoutes(double now)
        {
            foreach (var c in routes.Values) c?.Watch(now);
        }
    }
}
