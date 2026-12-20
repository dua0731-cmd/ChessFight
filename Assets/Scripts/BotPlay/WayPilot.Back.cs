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
        public static readonly bool NoBackClimb = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoBackClimb") >= 0;
        public int BackClimbs;
        public static readonly bool NoBack = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoBack") >= 0;
        const float BackFar = 6f, BackUp = .5f, BackSecs = 3f;

        Vector3 backTo;
        double backUntil;
        readonly List<int> backNear = new List<int>();

        // Walking back to the way, if it is: true and the input set.
        bool Back(ref PawnInput input, RagdollPawn pawn, double T)
        {
            if (T >= backUntil) return false;
            if (deck != null || leap != null || (node >= 0 && map.V[node] < WayMap.Reached)) { backUntil = 0; return false; }
            Intent = "길로 돌아가기";
            var q = Flat(backTo - feet);
            float up = backTo.y - feet.y;
            if (up > BackUp)
            {
                // (round 21c, r21-mr26: the banquet's (12, 9, 304) - the floor that leads on 1 m off and 2.4 m up, no edge up
                // in the map: a person climbs it) into the wall with the hands on, up it, a hop now and then, over the top
                var dir = q.sqrMagnitude > 1e-4f ? q.normalized : Flat(pawn.Facing).normalized;
                input.move = dir;
                input.aim = dir;
                input.grab = true;
                input.sprint = false;
                if (pawn.Climbing && up > 1.2f && T >= backLunge) { input.jump = true; backLunge = T + .8; }
                if (pawn.ToppingOut) input.move = dir * .3f;
                return true;
            }
            GoTo(ref input, backTo, WayMap.RunTop, false);
            if (up > .25f && q.magnitude < 1.2f) input.jump = true;
            return true;
        }

        double backLunge;
        // (tops climbed for again and again without getting there: not tried again - -botWayBackClimbRetry: as before)
        public static readonly bool NoBackClimbForget = System.Array.IndexOf(BotPlayConfig.Args, "-botWayBackClimbRetry") >= 0;
        readonly HashSet<int> backClimbBad = new HashSet<int>();
        int backClimbLast = -1, backClimbTries;
        double backClimbAt = -99;
        const float BackClimbUp = 2.8f, BackClimbFar = 2.5f;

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
                if (nq < nearQ && !(backClimbBad.Contains(n) && !NoBackClimbForget)) { nearQ = nq; near = n; }
                if (p.y - feet.y > BackUp || feet.y - p.y > 4f) continue;
                float ex = p.x - feet.x, ez = p.z - feet.z;
                if (ex * ex + ez * ez <= far2) backNear.Add(n);
            }
            if (backNear.Count == 0)
            {
                // none within a step up: a wall to climb, if the floor that leads on is close above (-botWayNoBackClimb: not)
                if (!NoBackClimb && near >= 0)
                {
                    var to = map.P[near];
                    float up = to.y - feet.y, d = Flat(to - feet).magnitude;
                    if (up > BackUp && up <= BackClimbUp && d <= BackClimbFar)
                    {
                        // (the same top tried again within 20 s: the climb before did not get there - r25-mr43, the banquet's
                        // (14, 9, 304): way_back how=climb to a node 0.4 m off and 2.2 m up every 5 s for 20 s and more, then a
                        // no_progress rescue. The third try in 20 s puts that top out of reach for this bot: the next nearest, or none.)
                        if (backClimbLast == near && T - backClimbAt < 20.0) backClimbTries++; else backClimbTries = 1;
                        backClimbLast = near;
                        backClimbAt = T;
                        if (backClimbTries >= 3 && !NoBackClimbForget) backClimbBad.Add(near);
                        backTo = to;
                        backUntil = T + BackSecs + 2f;
                        BackClimbs++;
                        world.Line("way_back")?.S("bot", name).I("sec", section).S("how", "climb").V("pos", feet).V("to", to).F("d", d, "0.#").F("up", up, "0.##").End();
                        return true;
                    }
                }
                BackNone(near, "none_near");
                return false;
            }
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

        // (r24-mr38: at the garden's boats bots stood 40 s and more after a scuffle with no way line at all - what is the
        // pilot doing? Every 10 s that the feet have moved under a metre, one line of its state: way_quiet)
        Vector3 quietFrom;
        double quietAt = -1;

        void QuietCheck(RagdollPawn pawn, double T, PawnInput input)
        {
            if (quietAt < 0 || Flat(feet - quietFrom).magnitude > 1f) { quietAt = T; quietFrom = feet; return; }
            if (T - quietAt < 10.0) return;
            quietAt = T;
            quietFrom = feet;
            world.Line("way_quiet")?.S("bot", name).I("sec", section).S("why", Lost ? "lost_" + LostWhy : deck != null ? "deck" : leap != null ? "leap_" + leap.Why
                    : holding ? "holding" : ropeOn != null ? "rope" : resting ? "resting" : !plan.Ok ? "no_plan" : plan.Boards ? "boards" : "walking")
                .S("plan", plan.Why).F("v", node >= 0 && map != null && node < map.N ? map.V[node] : -1f, "0.#").F("mv", Flat(input.move).magnitude, "0.##")
                .S("state", pawn.State.ToString()).B("ground", pawn.Grounded).S("intent", Intent).V("pos", feet).End();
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
