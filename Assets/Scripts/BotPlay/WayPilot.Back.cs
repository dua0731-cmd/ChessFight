using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Back onto the way (round 18). A bot standing where the map knows no way on to the end (V at or over Reached: a table
    // top, a ledge the map has no edge down from) used to give up ("no_way") and stand there until the 60 s rescue: in r15-mr23
    // the banquet's table end at (12, 5, 240) held bots for 45 s and more. A person there just walks or hops off onto the floor
    // they can see. So: the nearest node within BackFar m on the flat that does lead on (V under Reached), no more than BackUp
    // m above the feet, with floor of the map (any node, within 3 m up or down) under each half metre of the straight line to
    // it - no walking off over a pit. Walked to for up to BackSecs at a run (a hop if it is a step up), then planned as ever.
    // Logged as way_back (to, d, up). -botWayNoBack: give up as before.
    public sealed partial class WayPilot
    {
        public static readonly bool NoBack = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoBack") >= 0;
        const float BackFar = 6f, BackUp = .5f, BackSecs = 3f;

        Vector3 backTo;
        double backUntil;
        readonly List<int> backNear = new List<int>();

        // Walking back to the way, if it is: true and the input set.
        bool Back(ref PawnInput input, double T)
        {
            if (T >= backUntil) return false;
            if (deck != null || leap != null || (node >= 0 && map.V[node] < WayMap.Reached)) { backUntil = 0; return false; }
            Intent = "길로 돌아가기";
            GoTo(ref input, backTo, WayMap.RunTop, false);
            var q = Flat(backTo - feet);
            if (backTo.y - feet.y > .25f && q.magnitude < 1.2f) input.jump = true;
            return true;
        }

        // On "no_way": find a way back. True: walking back (not lost).
        bool FindBack(double T)
        {
            if (NoBack || map == null) return false;
            backNear.Clear();
            float far2 = BackFar * BackFar;
            // (for the log when none fits: the nearest node that leads on at any height, and how far)
            int near = -1;
            float nearQ = float.MaxValue;
            for (int n = 0; n < map.N; n++)
            {
                if (map.Shut[n] || map.V[n] >= WayMap.Reached) continue;
                var p = map.P[n];
                float nq = (p - feet).sqrMagnitude;
                if (nq < nearQ) { nearQ = nq; near = n; }
                if (p.y - feet.y > BackUp || feet.y - p.y > 4f) continue;
                float ex = p.x - feet.x, ez = p.z - feet.z;
                if (ex * ex + ez * ez <= far2) backNear.Add(n);
            }
            if (backNear.Count == 0) { BackNone(near, "none_near"); return false; }
            backNear.Sort((a, b) => Flat(map.P[a] - feet).sqrMagnitude.CompareTo(Flat(map.P[b] - feet).sqrMagnitude));
            int tries = 0;
            foreach (int n in backNear)
            {
                if (++tries > 10) break;
                var to = map.P[n];
                var q = Flat(to - feet);
                float d = q.magnitude;
                bool floor = true;
                for (float s = .5f; s < d; s += .5f)
                {
                    var at = feet + q / d * s;
                    if (map.NodeNear(at, .9f, 3f) < 0) { floor = false; break; }
                }
                if (!floor) continue;
                backTo = to;
                backUntil = T + BackSecs;
                world.Line("way_back")?.S("bot", name).I("sec", section).V("pos", feet).V("to", to).F("d", d, "0.#").F("up", to.y - feet.y, "0.##").End();
                return true;
            }
            BackNone(near, "no_floor");
            return false;
        }

        double backNoneAt;

        void BackNone(int near, string why)
        {
            if (now < backNoneAt) return;
            backNoneAt = now + 10.0;
            var to = near >= 0 ? map.P[near] : feet;
            world.Line("way_back_none")?.S("bot", name).I("sec", section).S("why", why).V("pos", feet).V("near", to)
                .F("d", Flat(to - feet).magnitude, "0.#").F("up", to.y - feet.y, "0.##").End();
        }
    }
}
