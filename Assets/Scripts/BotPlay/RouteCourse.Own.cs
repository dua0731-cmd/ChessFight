using System.Collections.Generic;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // What a bot asks that goes along a person's line in a time of its own (RoutePilot.Own.cs).
    public sealed partial class RouteCourse
    {
        const int OwnBefore = 5;                       // looks before a leap over a gap at which the piece's own pace has it back

        // The look up to which a piece lies on still floor that goes on under every leap of it, from that one on (-1: not there).
        public int LevelTill(Clip c, int from)
        {
            var a = Ready(c);
            if (a.Out || a.Glass != null || a.Rides != null || a.Turns != null || c.R[from].Kind != On.Ground) return -1;
            int act = 0, till = -1;
            while (act < c.Acts.Length && c.Acts[act].Row < from) act++;
            for (int r = from; r < c.R.Length; r++)
            {
                if (act < c.Acts.Length && r >= c.Acts[act].Row)
                {
                    if (!Level(c, act)) return Mathf.Max(from, c.Acts[act].Row - OwnBefore);
                    r = c.Acts[act].Land;
                    if (r >= c.R.Length) return till;
                    while (act < c.Acts.Length && c.Acts[act].Row < r) act++;
                }
                if (c.R[r].Kind == On.Ground) till = r;
                else if (c.R[r].Kind != On.Up) return till;
            }
            return till;
        }

        readonly Dictionary<int, int> levelFrom = new Dictionary<int, int>();

        // ...and does it to its very end?
        public bool LevelAll(Clip c, int from)
        {
            if (levelFrom.TryGetValue(c.Index, out int since)) return from >= since;
            since = int.MaxValue;
            for (int r = 0; r < c.R.Length && since == int.MaxValue; r++) if (c.R[r].Kind == On.Ground && LevelTill(c, r) >= c.R.Length - 1) since = r;
            levelFrom[c.Index] = since;
            return from >= since;
        }

        // The half-metre squares a bot weaves over (RoutePilot.Weave.cs): the one under those hips, the hips over one, and whether
        // one walks on to it from a floor at that height.
        public void SquareOf(Vector3 hips, out int ix, out int iz) => TileKey(hips - Vector3.up * Book.Stand, out ix, out iz);
        public Vector3 SquareAt(int ix, int iz, float feet) => new Vector3(Origin.x + ix * Tile, feet + Book.Stand, Origin.z + iz * Tile);
        public bool SquareOn(int ix, int iz, float from, out float feet) =>
            Trodden(ix, iz, from, out feet) && feet - from <= TileStep && from - feet <= TileStep * 1.6f && (glass.Count == 0 || !Vanished(new Vector3(Origin.x + ix * Tile, feet, Origin.z + iz * Tile)));

        // Does something that moves have a body there then? (hips over the floor; `up`: m its feet are off it, in a jump)
        public bool Met(Vector3 hips, float up, double t, float r)
        {
            var a = AreaAt(hips);
            if (a.Near.Count == 0 && a.Threats.Count == 0) return false;
            Spend(1);
            var feet = hips + Vector3.up * (up - Book.Stand);
            return eyes.Meets(a.Near, feet, t, r, BotEyes.BodyHeight, null) != null || Threat(a.Threats, up > .6f, feet, t, up > .05f);
        }
    }
}
