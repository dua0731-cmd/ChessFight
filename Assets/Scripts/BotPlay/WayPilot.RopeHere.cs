using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A rope taken from where the pawn already stands (WayPilot.Ropes.cs). Up to here a pawn near its take spot but turned
    // away walked round to a stage 0.9 m behind the spot and came back up the line; where that walk could not be made
    // (a narrow beam or rim, someone behind, a blocked step) it stood or circled within 0.3 m of the spot, the beat put
    // off each swing (s3 banquet hall i0: 87 put-offs, most at 0.23 - 0.34 m and 120 - 130 degrees off; W1 21 s at the
    // great chandelier's rim, W3 rescued at the first candle beam). A pawn turns to where it walks, so a step of a few
    // centimetres the rope's way turns it on the spot (RagdollPawn: the facing follows any move over 5 %). Where the rope
    // comes into the hands' sure reach from right here about the planned moment, held about as far down as planned, the
    // pawn turns there and waits.
    public sealed partial class WayPilot
    {
        // Sure reach for a take from here (the planner's own is 0.58 m); a hold this far off the planned one at most;
        // turned this little, it waits (the wait itself takes up to 100 degrees).
        const float HereReach = .55f, HereHold = .5f, HereTurned = 60f;
        // The smallest walk that turns a pawn (RagdollPawn moves over |0.05|).
        const float HereStep = .08f;

        double hereAt = -99, hereFor = double.NaN;
        bool hereOk, hereLogged;

        // The rope comes within sure reach of the hands - the hips where they are, turned its way - between 0.4 s before
        // the planned moment and 0.5 s after it, held near where planned; and nobody else stands nearer the spot.
        bool RopeHere(Leap l, WayMap.RopeWay w, RagdollPawn pawn, Vector3 face, float d, double T)
        {
            if (d > .7f || pawn.Hips == null || w.Rope == null) return false;
            if (T >= hereAt && T - hereAt < .2 && hereFor == l.At) return hereOk;
            hereAt = T;
            hereFor = l.At;
            hereOk = false;
            if (AheadUnqueued(l.Take, .3f, d)) return false;
            var hands = pawn.Hips.position + Vector3.up * WayMap.RopeHang + face * WayMap.RopeBack;
            for (double t = l.At - .4; t <= l.At + .5; t += .05)
            {
                float near = w.Rope.Distance(hands, t, out float s);
                if (s < WayMap.RopeTopGap || near >= HereReach || Mathf.Abs(s - w.S) > HereHold) continue;
                hereOk = true;
                break;
            }
            return hereOk;
        }

        // Turned the rope's way on the spot: a step of a few centimetres its way. The beat put off only where too little is
        // left to turn in.
        bool RopeTurnHere(ref PawnInput input, Leap l, WayMap.RopeWay w, Vector3 face, float d, float off, ref double wait, double T)
        {
            Intent = "밧줄 앞에서 돌아서기";
            if (!hereLogged)
            {
                hereLogged = true;
                world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "turn_here").F("facing_off", off, "0.#").F("from_spot", d, "0.##")
                     .F("wait_s", (float)wait, "0.##").V("pos", feet).End();
            }
            if (wait < .35 && w.Cycle > 1f)
            {
                l.At += w.Cycle;
                wait += w.Cycle;
                RopeWaits++;
                world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "next").F("facing_off", off, "0.#").F("from_spot", d, "0.##")
                     .B("here", true).V("pos", feet).End();
            }
            input.move = face * HereStep;
            input.aim = face;
            input.jump = false;
            input.grab = false;
            if (T - l.Since > 24.0) { Cancel("no_spot"); return false; }
            return true;
        }
    }
}
