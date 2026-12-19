using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A prebuilt map made again, once, when a team's first bot comes to the section before it (-botWayPrebuild: every map is
    // made at the race's start, a piece at a time while it runs). In whole matches (mr2 12-19) the royal wardrobe's map,
    // made so, had no way over its lanes of chests (route_way "0m- 82m+"), where the same code's map made as the section began
    // had one ("0m+ 24m- 82m+"; s7) - so every match walked it by the route's rules, 57 falls a bot. Made again when:
    //   no_way   it knows no way from its start to its end (a way to its breaks only counts as none), or
    //   movers   the eyes know more moving parts in its section than when it was made (bodies first seen moving since).
    // Logged as way_rebuild (why, how long ago it was made, what it knew then); the new map's own way_map follows.
    public sealed partial class WayWorld
    {
        readonly Dictionary<WayMap, int> moversAtBuild = new Dictionary<WayMap, int>();
        readonly Dictionary<WayMap, double> builtAt = new Dictionary<WayMap, double>();
        readonly HashSet<int> rebuilt = new HashSet<int>();
        bool rebuilding;
        const double RebuildAge = 10.0;   // s since it was made before it is worth making again

        int MoversIn(int section)
        {
            int n = 0;
            foreach (var m in world.Eyes.Movers) if (m.Section == section) n++;
            return n;
        }

        // (Built: what the map was made with)
        void NoteBuilt(WayMap map, int section)
        {
            moversAtBuild[map] = MoversIn(section);
            builtAt[map] = ObstacleClock.Now;
        }

        // A team's furthest section went from `was` to `now`: the sections it skipped (a route-walked section's map is read by
        // NoWay, which does not count as reaching it - mr2: 왕궁 서고 before the wardrobe), the one it is in and the next race
        // section, each made again if it was prebuilt and is wanting.
        void RebuildNext(int was, int now, int team)
        {
            if (rebuilding) return;
            for (int section = Mathf.Max(0, was + 1); section < round.Sections.Count; section++)
            {
                var s = round.Sections[section];
                if (s == null) return;
                if (s.GetComponent<MiniGameSection>() != null) continue;   // (a mini-game has no map)
                Rebuild(section, team);
                if (section > now) return;
            }
        }

        void Rebuild(int section, int team)
        {
            int key = section * 2 + team;
            // (one still being made a piece at a time: left as it is)
            if (rebuilt.Contains(key) || !maps.TryGetValue(key, out var map) || map == null || map.Building) return;
            rebuilt.Add(key);
            if (!builtAt.TryGetValue(map, out double at)) return;
            int movers = MoversIn(section);
            moversAtBuild.TryGetValue(map, out int before);
            // (made moments ago - the first section's at the go -: the same map again; not counted, a later bot may yet)
            if (ObstacleClock.Now - at < RebuildAge) { rebuilt.Remove(key); return; }
            string why = map.NoWay ? "no_way" : movers > before ? "movers" : null;
            if (why == null) return;
            world.Line("way_rebuild")?.I("sec", section).I("team", team).S("why", why).F("age_s", (float)(ObstacleClock.Now - at), "0.#")
                 .I("movers_then", before).I("movers_now", movers).F("partial_at", map.PartialAt, "0.#").End();
            // (the other team's key holds the same map where their routes are one: made again for both)
            int other = section * 2 + 1 - team;
            if (maps.TryGetValue(other, out var theirs) && theirs == map) { maps.Remove(other); rebuilt.Add(other); }
            maps.Remove(key);
            used.Remove(map);
            // (the team is not in that section yet: its furthest stays where it is)
            int was = reached[team];
            rebuilding = true;
            try { MapOf(section, team, BuildBudgetMs > 0); }
            finally { rebuilding = false; reached[team] = was; }
        }
    }
}
