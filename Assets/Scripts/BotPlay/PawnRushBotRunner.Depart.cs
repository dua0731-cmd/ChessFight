using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // -botDepart (a test): a team leaves its mini-game's station one by one, not all in the frame its game is done. Each bot
    // stays on its spot a moment of its own first - most 0.3 - 1.5 s, now and then 3 s - as people look up, see the gate
    // open and go. Left in one frame, a team walked the route out in a line: 84 - 91 % of the moving bots' time within
    // 1.5 m of another in the first 10 s after 정문 쇠살문 누각's stand-in, 96 % after (rtj_1234, rtj_4242, 12-19); people's
    // rounds are 12 - 15 % in all.
    public sealed partial class PawnRushBotRunner
    {
        public static readonly bool Depart = System.Array.IndexOf(BotPlayConfig.Args, "-botDepart") >= 0;

        readonly Dictionary<MissionStation, float> doneAt = new Dictionary<MissionStation, float>();

        // A bot's moment on its spot after its team's game is done (its own, by the section: not the same bot first each time).
        float DepartDelay(Bot b, int si)
        {
            uint h = (uint)(b.Index * 7919 + si * 104729 + seed * 31 + 17);
            h ^= h >> 13;
            h *= 2654435761u;
            float u = ((h >> 8) & 65535) / 65535f;
            return .3f + 1.2f * u + (u > .85f ? 1.6f * (u - .85f) / .15f : 0f);
        }

        // In Navigate: true while the bot still waits on its spot (target and wait set).
        bool DepartHold(Bot b, MissionStation station, int si, Vector3 hips, float clock, out Vector3 target)
        {
            target = hips;
            if (!Depart || station == null || station.Game == null || !station.Game.Completed || b.DepartedFrom == station) return false;
            if (!doneAt.TryGetValue(station, out float done)) doneAt[station] = done = clock;
            float delay = DepartDelay(b, si);
            if (!InStation(station, hips) || clock >= done + delay)
            {
                b.DepartedFrom = station;
                if (InStation(station, hips))
                    log.Line("depart", clock).S("bot", b.Name).I("team", b.Team).I("idx", si).F("after", clock - done, "0.##").End();
                return false;
            }
            target = StationSpot(station, b);
            return true;
        }
    }
}
