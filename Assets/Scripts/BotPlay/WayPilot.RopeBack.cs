using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A long wait for a rope is waited out back from the take spot (R7, whole matches mr5_b00/b01 12-19). The take spot is
    // where the rope's end comes at the end of its swing, so it lies at the edge: the great chandelier's north rim, 0.1 - 0.4 m
    // from its drop, the next ropes' hoops passing 0.3 m beyond it and 0.55 m over it. In whole matches the whole field reached
    // the chandeliers together, and the bot whose turn it was walked onto the spot and stood there the whole beat (5 s, 10 s
    // once the section's relief holds the swings), turning on it (turn_here), putting the take off a swing (next), with the
    // queue pressed round it. 189 of the banquet's falls were off that rim at the two ropes' spots (35 fall_loop rescues in
    // the section). Now, with more than BackWait s to go, the bot stands BackBy behind the spot on the line it will walk in
    // by (the stage the approach uses) and comes up the line onto the spot for the take only (WayPilot.Ropes.cs: a lined
    // walk of 0.9 m takes about 1.3 s). Logs way_rope what=back once a take (wait_s, from_spot).
    // R8 (mr7 12-19): at the candle beams the rope before lands its riders 0.5 m behind the spot, on that very stage (the
    // second beam: a turn took 10 s at the median, with 59 put-offs in 52 turns waited back). The place to wait is now the
    // best of the stage and four places half a metre to one side of the line (0.6 or 0.9 m back): clear of the ropes'
    // landings (WayMap.RopeLandings.cs), of others and of the drop. From one to the side the bot comes in 0.6 s earlier.
    public sealed partial class WayPilot
    {
        const double BackWait = 2.4, BackWaitSide = 3.0;
        const float BackBy = .9f;
        bool backLogged;
        Vector3 backPlace;
        bool backSide, backOk;
        double backAt = -99;
        Leap backFor;

        // The place to wait back at for this take (worked out again each second): false when there is none.
        bool RopeBackPlace(Leap l, Vector3 face, double T)
        {
            if (backFor == l && T >= backAt && T - backAt < 1.0) return backOk;
            backFor = l;
            backAt = T;
            backOk = false;
            var side = Vector3.Cross(Vector3.up, face).normalized;
            float most = float.NegativeInfinity;
            for (int i = 0; i < 5; i++)
            {
                float across = i == 0 ? 0f : ((i & 1) == 0 ? .9f : -.9f), back = i == 0 ? BackBy : i < 3 ? .6f : BackBy;
                var p = l.Take - face * back + side * across;
                int n = map.NodeNear(p, .3f, .5f);
                if (n < 0 || map.Shut[n] || map.Edge[n] < .3f) continue;
                var at = map.P[n];
                float score = map.RopeLandingClear(at, 1.2f) * 2f + Mathf.Min(map.Edge[n], 1f) - .8f * Crowd(at, .55f) - (i == 0 ? 0f : .3f)
                              + 2f * Mathf.Min(map.RopeSweepClear(n), 1f);   // (R10: out of the riders' way - WayMap.RopeLandings.cs)
                if (score <= most) continue;
                most = score;
                backPlace = at;
                backSide = i != 0;
                backOk = true;
            }
            return backOk;
        }

        bool RopeHoldBack(ref PawnInput input, Leap l, WayMap.RopeWay w, Vector3 face, float d, double wait, double T)
        {
            if (wait < BackWait || w.Cycle <= 1f) return false;
            if (!RopeBackPlace(l, face, T)) return false;
            if (backSide && wait < BackWaitSide) return false;
            // (already further back than the stage, on the line or off it: the approach's own way in from there)
            if (Vector3.Dot(Flat(l.Take - feet), face) > BackBy + .3f || d > BackBy + 1f) return false;
            Intent = "밧줄 기다리기 (뒤에서)";
            if (!backLogged)
            {
                backLogged = true;
                world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "back").F("wait_s", (float)wait, "0.##")
                     .F("from_spot", d, "0.##").B("side", backSide).F("land_m", map.RopeLandingClear(backPlace, 1.2f), "0.##").V("pos", feet).End();
            }
            GoTo(ref input, backPlace, 1.2f, false);
            input.aim = face;
            input.grab = false;
            input.jump = false;
            // (a deliberate wait: the approach's 24 s for getting onto the spot starts over from 12 s before now at most)
            if (T - l.Since > 12.0) l.Since = T - 12.0;
            return true;
        }
    }
}
