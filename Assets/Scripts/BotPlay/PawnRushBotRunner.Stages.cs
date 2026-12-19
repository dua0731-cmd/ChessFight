using System.Collections.Generic;

namespace ChessFight.BotPlay
{
    // -botWayPartial never worse than the route's rules (s5/s6 12-19, seed 5000: with it the war room went from 92% clean to
    // 0 and the royal library from 100% to 0 - both sections with no way across whose route rules and their helpers had
    // done well; the planner led the war room's bots down into the conveyor's well and up a wall they never got over, and
    // the library's into the typewriter's keys). On a map with no way across (a way only to its breaks) the planner keeps a
    // bot only while it gets on: once the seconds of its way have not come down by TrustGain for TrustSpan, the route's
    // rules have it for DistrustSpan - then the planner is tried again from where it stands. (The route helpers -
    // typewriter, chess board, conveyor - also come before the planner on such maps where they act: SmartBot.RouteHelp.cs.)
    public sealed partial class PawnRushBotRunner
    {
        const float TrustSpan = 30f, TrustGain = 2f, DistrustSpan = 30f;

        sealed class Trust
        {
            public int Section = -1;
            public float Best, BestAt, Until = -1f;
        }

        readonly Dictionary<Bot, Trust> trusts = new Dictionary<Bot, Trust>();

        // `route`: what RouteOnlyFor found; the route's rules instead while the planner has not been getting on.
        bool StageTrust(Bot b, int si, float v, bool route)
        {
            float now = RaceClock;
            if (!trusts.TryGetValue(b, out var t)) trusts[b] = t = new Trust();
            if (t.Section != si) { t.Section = si; t.Best = float.MaxValue; t.BestAt = now; t.Until = -1f; }
            if (t.Until >= 0f)
            {
                if (now < t.Until) return true;
                // (the route's rules have had it: the planner again, from here)
                t.Until = -1f;
                t.Best = float.MaxValue;
                t.BestAt = now;
                log.Line("way_trust", RaceClock).S("bot", b.Name).I("sec", si).S("what", "again").F("v", v < WayMap.Reached ? v : -1f, "0.#").End();
            }
            if (route || v >= WayMap.Reached) { t.BestAt = now; t.Best = float.MaxValue; return route; }
            // (waiting on a way by the hands - a robe that clears the puffs, a scepter's calm - is the planner's own wait, not
            // a planner that does not get on: mr15 12-19, 11 bots waiting for rail 2's robes were handed to the route's rules,
            // which walked them into the robes' sweep over the lower tongue, a fall every 4 s for 30 s)
            var wp = b.Smart != null ? b.Smart.WayPilotOf : null;
            if (wp != null && wp.InHands) { t.BestAt = now; return false; }
            if (v < t.Best - TrustGain || t.Best == float.MaxValue) { t.Best = v; t.BestAt = now; return false; }
            if (now - t.BestAt < TrustSpan) return false;
            t.Until = now + DistrustSpan;
            b.Smart?.WayReset("distrust");
            log.Line("way_trust", RaceClock).S("bot", b.Name).I("sec", si).S("what", "route").F("v", v, "0.#").F("best", t.Best, "0.#")
               .F("since", now - t.BestAt, "0.#").End();
            return true;
        }
    }
}
