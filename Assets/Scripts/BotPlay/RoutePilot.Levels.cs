using ChessFight.RagdollLab;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using Do = ChessFight.BotPlay.RouteBook.Do;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // What tells somebody new to the game from somebody good at it on the way itself. Slow people hold the sprint key as much as the
    // quick ones (42 % of their time on foot, all three thirds of 69 runs, 12-25): what they do more is to stand and look before a
    // leap (24 % of their time against 20, of a run twice as long), run themselves out of breath, dive less (11 a minute against 15)
    // and jump too late. So a bot of a lower level does the same: its breath and its dives in RoutePilot.Hops.cs, the rest here.
    // Till 12-25 the three levels came in within a tenth of each other, whatever the room had picked.
    public sealed partial class RoutePilot
    {
        const int MuseFrom = 24, MuseTill = 11;       // looks before a leap between which it stops: far enough for its run again
        const double FumbleGap = 40.0;                // s after a leap gone wrong like that before the next
        float museOften, museFor, fumbles;            // how often, and for how long about (s); how often a leap comes too late
        int musedAt = -1, fumbledAt = -1;             // the leap it has made up its mind about
        bool musing, fumbling;
        double fumbledTill;

        void LevelOf(BotPersona p)
        {
            bool novice = p.Skill == "novice", good = p.Skill == "good";
            museOften = good ? 0f : novice ? .6f : .22f;
            museFor = novice ? 1f : .55f;
            fumbles = good ? 0f : Mathf.Clamp(p.Fumble, 0f, .12f);
        }

        // Before a leap over something: a moment's halt to look at it. True: it stands.
        bool Muses(ref PawnInput input, double T)
        {
            if (museOften <= 0f || act >= clip.Acts.Length || !ground || clip.R[row].Kind != On.Ground) return false;
            var a = clip.Acts[act];
            int left = a.Row - row, key = clip.Index * 64 + act;
            if (left < MuseTill || left > MuseFrom || key == musedAt || a.What != Do.Jump && a.What != Do.Dive || course.Needless(clip, act)) return false;
            musedAt = key;
            if (rng.NextDouble() >= museOften) return false;
            float secs = museFor * (.4f + 1.2f * (float)rng.NextDouble());
            if (course.ClearSpot(clip, hips, T, secs + .2f) < secs || !course.Plain(clip) && !course.Still(clip, row, t0 + secs, 40)) return false;
            haltTill = T + secs;
            t0 += secs;
            musing = true;
            Later();
            return true;
        }

        // Its jump comes too late this time: off the edge without one.
        bool Fumbles(in RouteBook.Act a, double T)
        {
            if (fumbles <= 0f || a.Climbs || a.Hung || a.What != Do.Jump) return false;
            int key = clip.Index * 64 + act;
            if (key != fumbledAt)
            {
                fumbledAt = key;
                fumbling = T > fumbledTill && rng.NextDouble() < fumbles && !course.Needless(clip, act);
                if (fumbling) { fumbledTill = T + FumbleGap; world.Line("route_fumble")?.S("bot", name).I("piece", clip.Index).I("row", a.Row).V("pos", hips - course.Origin).End(); }
            }
            return fumbling;
        }
    }
}
