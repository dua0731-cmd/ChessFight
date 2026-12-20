using ChessFight.PawnRush;
using UnityEngine;
using CT = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.BotPlay
{
    // The clock tower's north dial (⑤): the numeral ledges XII - V step down the dial's west half, each 2 m wide, the next
    // 2.5 - 3.4 m under it and half under it. The common drop search found no way off III onto IV, whose free strip is
    // only 0.9 m wide beside III's own underside (12-19 s13: way_map "0m(0,7,253)- 304m(-6,18,308)+", the way began at
    // IV; III is a checkpoint, so bots fell off it on the bare route, came back to it and fell again - fall_loop, and 3
    // of the 4 who did not finish ended there). Drops from each ledge's end toward the next onto the next's free part,
    // a few across the ledge; the minute hand's sweep is HandDanger's.
    public sealed partial class WayMap
    {
        string dialNote = "";

        void DialDrops()
        {
            int made = 0;
            foreach (var hand in Object.FindObjectsByType<MinuteHand>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                float z0, z1, half;
                try
                {
                    z0 = WayDangers.Read<float>(hand, "ledgeZ0");
                    z1 = WayDangers.Read<float>(hand, "ledgeZ1");
                    half = WayDangers.Read<float>(hand, "ledgeHalf");
                }
                catch (System.Exception) { continue; }
                var frame = hand.transform;
                var toLocal = frame.worldToLocalMatrix;
                // (every node on each ledge: 12-19 s14, the first try - fixed spots - made 6 drops, none off III, the way still
                // began at IV)
                var on = new System.Collections.Generic.List<int>[CT.Ledges];
                for (int k = 0; k < CT.Ledges; k++) on[k] = new System.Collections.Generic.List<int>();
                for (int n = 0; n < N; n++)
                {
                    if (Shut[n]) continue;
                    var q = toLocal.MultiplyPoint3x4(P[n]);
                    if (q.z < z0 - .1f || q.z > z1 + .1f) continue;
                    for (int k = 0; k < CT.Ledges; k++)
                    {
                        Vector2 a = CT.Numeral(k);
                        if (Mathf.Abs(q.x - a.x) <= half + .05f && Mathf.Abs(q.y - a.y) < .35f) { on[k].Add(n); break; }
                    }
                }
                var note = new System.Text.StringBuilder();
                for (int k = 0; k + 1 < CT.Ledges; k++)
                {
                    Vector2 a = CT.Numeral(k);
                    int pair = 0;
                    foreach (int from in on[k])
                    {
                        // (from its end toward the next: the last 0.6 m of it)
                        var qa = toLocal.MultiplyPoint3x4(P[from]);
                        Vector2 b = CT.Numeral(k + 1);
                        float dir = Mathf.Sign(b.x - a.x);
                        if ((qa.x - a.x) * dir < half - .6f) continue;
                        // (onto the middle of the next one's part clear of this one's underside)
                        float lo = Mathf.Max(b.x - half, dir > 0f ? a.x + half : -999f), hi = Mathf.Min(b.x + half, dir < 0f ? a.x - half : 999f);
                        if (hi - lo < .4f) continue;
                        float mid = (lo + hi) * .5f;
                        int best = -1;
                        float bd = .6f;
                        foreach (int to in on[k + 1])
                        {
                            var qb = toLocal.MultiplyPoint3x4(P[to]);
                            if (Mathf.Abs(qb.z - qa.z) > .3f) continue;
                            float d = Mathf.Abs(qb.x - mid);
                            if (d < bd) { bd = d; best = to; }
                        }
                        if (best < 0) continue;
                        float dy = P[best].y - P[from].y;
                        if (dy > -1f || !Reach(from, best, dy, out var how, out float air, out float need, out float extra) || how != How.Drop) continue;
                        // (cleared here: LinkClear's straight fall from the take-off goes through this ledge's own 0.6 m, as a
                        // walk off its end does not - 12-19 s14, 6 drops made, III still had no way)
                        int l = AddLink(from, best, how, air, need, air + extra + .3f);
                        LState[l] = 1;
                        made++;
                        pair++;
                    }
                    note.Append(k).Append('>').Append(k + 1).Append(':').Append(pair).Append('/').Append(on[k].Count).Append('/').Append(on[k + 1].Count).Append(' ');
                }
                dialNote = note.ToString().Trim();
            }
            BuildText += $" dial_drops={made}({dialNote})";
        }
    }
}
