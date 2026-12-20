namespace ChessFight.BotPlay
{
    // A rope's way taken up as soon as the bot is at its take node (R11, whole matches mr15_b00/b01 12-19). The banquet's
    // climb-backs: 10 of the hall's 28 no_progress rescues and 4 of its 13 fall_loop ones were bots that had come off the
    // lamplighters' loft at a rope lane into the screens passage below it (onto the screens' cap or the passage floor, which
    // do not send a pawn back to its checkpoint as the dance floor does), walked the hall again from the table - 85 - 100 s -
    // and were moved on by the safety net as they came back up. 35 falls off the loft in 8 matches, every one at the two rope
    // takes (x +-2.6, the loft's edge), 29 of them by bots not yet in the rope step: a plan waits for a rope's take moment on
    // its take node, the edge itself, and the rope step (its queue, WayPilot.RopeTurns.cs; a long wait waited out back from
    // the spot, WayPilot.RopeBack.cs) took over only 1.2 s before the take. 389 bot-seconds were stood at the loft's rim for
    // 87 takes, five to eight bots round a lane, and they were knocked over there or pressed off it. Now the rope step takes
    // over where the link would start (within 1.3 m of the take node, the plan there) however far off the take is: the turn
    // is queued for at once, out of the lane, and a long wait is waited back from the edge. The same at every take (the candle
    // beams, the great chandelier's rim). Logs way_rope what=early (wait_s: to the planned take; from_spot: to the take node).
    // -botWayNoRopeEarly: as before.
    public sealed partial class WayPilot
    {
        public static readonly bool NoRopeEarly = System.Array.IndexOf(BotPlayConfig.Args, "-botWayNoRopeEarly") >= 0;
        public int RopeEarlyStarts;

        // The plan's next link is a rope still to be had and its take more than the usual 1.2 s off: start it now.
        bool RopeEarly(int l, float d, float wait)
        {
            if (NoRopeEarly || map == null || l < 0 || l >= map.L || (WayMap.How)map.LHow[l] != WayMap.How.Rope) return false;
            var w = map.RopeOf(l);
            if (w == null || w.Rope == null || w.Off) return false;
            RopeEarlyStarts++;
            world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "early").F("wait_s", wait, "0.##")
                 .F("from_spot", d, "0.##").V("pos", feet).End();
            return true;
        }
    }
}
