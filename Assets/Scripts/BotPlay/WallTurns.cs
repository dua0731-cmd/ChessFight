using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Whose turn it is to take hold of a wall, for all bots of a match (R1156). In the step a body takes hold its hands fly to
    // their holds, and whoever stands near is hit by them hard enough to go down, the climber as well and everybody packed
    // round them: with somebody nearer than 0.8 m 198 of 271 climbs ended like that at once, within 1.2 m 34 of 97, farther off
    // 2 of 322 (the rampart, the kitchen, the clock tower and the wardrobe, 12-24). A quarter of a second later the same
    // nearness did nothing. So they stand in line: the one nearest to its hold has the turn and takes hold while nobody is
    // near, the others wait behind till then.
    public sealed class WallTurns
    {
        public const float Room = 1.2f;               // m a body that takes hold has to itself
        const float Below = 1.2f, Above = 1.3f;       // m up and down that count
        const float Soon = .3f;                       // s from being told to go to the hold
        const double Keep = .3;                       // s a place in the line is kept without being asked for again
        const double Ahead = 1.3;                     // s before its moment that the others are out of the way of one that goes by the clock
        const float Nearer = .4f;                     // m nearer to the wall that takes the turn from another

        sealed class Wait { public object Who; public Vector3 At, Into; public float Off; public double Since, Till, When; public bool Turn; }
        readonly List<Wait> line = new List<Wait>();

        static bool Reaches(Vector3 q, float room) => q.y > -Below && q.y < Above && q.x * q.x + q.z * q.z < room * room;

        Wait Mine(object who, Vector3 at, Vector3 into, double T)
        {
            Wait mine = null;
            for (int i = line.Count - 1; i >= 0; i--)
            {
                var w = line[i];
                if (T > w.Till || w.Till > T + 10.0) line.RemoveAt(i);
                else if (w.Who == who) mine = w;
            }
            if (mine != null && !Reaches(mine.At - at, Room)) { line.Remove(mine); mine = null; }
            if (mine == null) line.Add(mine = new Wait { Who = who, Since = T });
            mine.At = at;
            mine.Into = into;
            mine.Till = T + Keep;
            return mine;
        }

        /// <summary>The same where the wall goes by the clock (a robe that comes past, a ladder that is pushed off every twelve
        /// seconds): it takes hold at a moment that is known, so those before it are the ones whose moment is sooner.</summary>
        public int Book(object who, Vector3 at, Vector3 into, double when, double T)
        {
            var mine = Mine(who, at, into, T);
            mine.When = when;
            mine.Off = 0f;
            int before = 0;
            foreach (var w in line)
            {
                if (w == mine || !Reaches(w.At - at, Room + .05f)) continue;
                if (w.When <= 0.0 ? w.Turn : w.When < when - .02 || w.When <= when + .02 && w.Since < mine.Since) before++;
            }
            mine.Turn = before == 0 && when - T < Ahead;
            return before;
        }

        /// <summary>It means to take hold of a wall now, with its hips at a place, `off` metres from there (asked in every step
        /// till it hangs on). How many are before it: 0 - its turn.</summary>
        public int Ask(object who, Vector3 at, Vector3 into, float off, double T)
        {
            var mine = Mine(who, at, into, T);
            mine.When = 0.0;
            mine.Off = off;
            // (its turn stays with it unless somebody has got clearly nearer to the wall: they are in its way there and cannot get
            // out past the others, so they go first)
            int before = 0;
            foreach (var w in line)
            {
                if (w == mine || !Reaches(w.At - at, Room + .05f)) continue;
                if (w.When > 0.0) { if (w.Turn) before++; continue; }
                if (mine.Turn ? w.Off < off - Nearer : w.Turn && off > w.Off - Nearer || w.Off < off - .05f || w.Off <= off + .05f && w.Since < mine.Since) before++;
            }
            mine.Turn = before == 0;
            return before;
        }

        /// <summary>How many stand in line for a hold.</summary>
        public int Line(Vector3 at, object who, double T)
        {
            int n = 0;
            foreach (var w in line) if (w.Who != who && T <= w.Till && Reaches(w.At - at, Room)) n++;
            return n;
        }

        /// <summary>Is somebody else about to take hold so near to a place that whoever stands there goes down with them?</summary>
        public bool Near(Vector3 place, object who, double T, out Vector3 at, out Vector3 into)
        {
            foreach (var w in line)
            {
                if (!w.Turn || w.Who == who || T > w.Till || w.Till > T + 10.0 || !Reaches(place - w.At, Room + .05f)) continue;
                at = w.At;
                into = w.Into;
                return true;
            }
            at = into = default;
            return false;
        }

        /// <summary>Nobody there, bot or person, on their feet or not - now, and as the hands come to it.</summary>
        public static bool Free(Vector3 at, RagdollPawn me)
        {
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p == me || p.Hips == null) continue;
                var q = p.Hips.position - at;
                if (Reaches(q, Room)) return false;
                var v = p.Hips.linearVelocity * Soon;
                v.y = 0f;
                if (Reaches(q + v, Room - .15f)) return false;
            }
            return true;
        }

        /// <summary>(-botRouteWhy: who is in the way at a place.)</summary>
        public static string Who(Vector3 at, RagdollPawn me, Vector3 origin)
        {
            var s = "";
            foreach (var p in RagdollPawn.All)
                if (p != null && p != me && p.Hips != null && Reaches(p.Hips.position - at, Room)) s += p.name + " " + p.State + " " + (p.Hips.position - origin).ToString("0.0") + "; ";
            return s;
        }
    }
}
