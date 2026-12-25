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
            if (rebuilt.Contains(key) || !maps.TryGetValue(key, out var map) || map == null || map.Building || RoutesOf(section) != null) return;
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
            if (BuildBudgetMs > 0 && !RebuildNow) { RebuildLater(section, team, map); return; }   // R1128: real time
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

        // R1128 (user 12-21: the bots' lag on a real match's host): in real time the new map is made a piece at a time (first
        // in the builds' queue) while the bots go on with the old one, which it replaces once it is made and on the clock
        // (RunJob → SwapIn). Made in its place, the section a team was entering - its first bot asked for it, MapOf - had it
        // finished at once: 434 ms at 대계단 현관홀 (12-21, 3v3 at 172 s; 451 ms in a 6v6), and 왕실 금고실's map is 5.3 s of work.
        // The same when the other team is in that section on the same map.
        // -botWayRebuildNow: made again at once, as before R1128 (to compare)
        static readonly bool RebuildNow = System.Array.IndexOf(BotPlayConfig.Args, "-botWayRebuildNow") >= 0;

        void RebuildLater(int section, int team, WayMap old)
        {
            int key = section * 2 + team, other = section * 2 + 1 - team;
            bool shared = maps.TryGetValue(other, out var theirs) && theirs == old;
            if (shared) rebuilt.Add(other);
            // (made by MapOf as a later build, its key out of the way for that; the old map back in its keys at once)
            maps.Remove(key);
            if (shared) maps.Remove(other);
            int was = reached[team], queued = jobs.Count;
            WayMap made = null;
            rebuilding = true;
            try { made = MapOf(section, team, true); }
            finally
            {
                rebuilding = false;
                reached[team] = was;
                maps[key] = old;
                if (shared) maps[other] = old;
            }
            if (made == null || made == old || jobs.Count != queued + 1 || jobs[jobs.Count - 1].Map != made) return;
            var job = jobs[jobs.Count - 1];
            job.Old = old;
            jobs.RemoveAt(jobs.Count - 1);
            // (R1149: the nearest section's first. RebuildNext asks for the one a bot is in and then for the next, and each put
            // before the last had the bot's own wait for the next one's: 5 s of work, a minute and more of a busy host's frames)
            int at = 0;
            while (at < jobs.Count && jobs[at].Old != null && jobs[at].Section <= section) at++;
            jobs.Insert(at, job);
        }

        // The map made again takes the old one's place in every key that held it (both teams' where it was shared).
        void SwapIn(BuildJob job)
        {
            var old = job.Old;
            job.Old = null;
            bool swapped = false;
            for (int k = 0; k < round.Sections.Count * 2; k++)
                if (maps.TryGetValue(k, out var m) && m == old) { maps[k] = job.Map; swapped = true; }
            if (!swapped) return;   // (its old map dropped meanwhile: the new one is not used either)
            late.Remove(old);
            if (used.Remove(old)) used[job.Map] = ObstacleClock.Now;
            moversAtBuild.Remove(old);
            builtAt.Remove(old);
            world.Line("way_swap")?.I("sec", job.Section).I("team", job.Team).F("build_s", (float)(ObstacleClock.Now - job.Began), "0.#").End();
        }
    }
}
