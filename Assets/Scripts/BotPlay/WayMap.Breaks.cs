using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A map with no way across: every break along its route, not only the last (route_way shows where the way begins; what
    // stops it before that stayed unseen until the last break was fixed). Going back from the end: the route's first metre
    // with a way is a break; the floor beside the route just before it (FindPartial's band) is given the way's seconds and
    // more, the field is relaxed from there, and the next break is looked for - till the route's start has a way. V and Via
    // are put back afterwards; nothing else of the map changes (the links looked at stay looked at). Logged once a map
    // (way_breaks: metres, place and what the map has there).
    public sealed partial class WayMap
    {
        public string BreaksText(int most = 12)
        {
            if (route == null || route.Count < 2 || V == null || N == 0) return "no_route";
            float length = RouteLength();
            var keepV = (float[])V.Clone();
            var keepVia = (int[])Via.Clone();
            var t = new StringBuilder();
            try
            {
                float top = 0f;
                for (int i = 0; i < N; i++) if (V[i] < Reached && V[i] > top) top = V[i];
                float at = top;
                for (int k = 0; k < most; k++)
                {
                    int s0 = NodeNear(At(0f), 2f, 2f);
                    if (s0 >= 0 && V[s0] < Reached) { t.Append(" start_ok"); break; }
                    float plus = -1f;
                    for (float m = .5f; m <= length; m += .5f)
                    {
                        int n = NodeNear(At(m), 2.5f, 1.6f);
                        if (n >= 0 && V[n] < Reached) { plus = m; break; }
                    }
                    if (plus < 0f) { t.Append(" none_on_route"); break; }
                    var p = At(plus);
                    t.Append(t.Length > 0 ? " | " : "").Append(Mathf.RoundToInt(plus)).Append("m(").Append(p.x.ToString("0.#")).Append(',')
                     .Append(p.y.ToString("0.#")).Append(',').Append(p.z.ToString("0.#")).Append(") ").Append(BreakNote(At(Mathf.Max(0f, plus - 1.5f))));
                    at += 60f;
                    float found = -1f;
                    for (float m = plus - .5f; m >= Mathf.Max(0f, plus - 20f) && found < 0f; m -= .5f)
                        if (BreakBand(m, -1f, null)) found = m;
                    if (found < 0f) { t.Append(" !no_floor_before"); break; }
                    var from = new List<int>();
                    for (float m = Mathf.Max(0f, found - 2.5f); m <= found + 1e-3f; m += .5f) BreakBand(m, at, from);
                    if (from.Count == 0) { t.Append(" !no_seeds"); break; }
                    Relax(from);
                }
            }
            catch (Exception e) { t.Append(" !").Append(e.GetType().Name); }
            finally
            {
                Array.Copy(keepV, V, Math.Min(keepV.Length, V.Length));
                Array.Copy(keepVia, Via, Math.Min(keepVia.Length, Via.Length));
            }
            return t.ToString();
        }

        // FindPartial's Band without its goals list: floor with no way beside the route at `metres`.
        bool BreakBand(float metres, float at, List<int> into)
        {
            var p = At(metres);
            int cx = Ix(p.x), cz = Iz(p.z), r = Mathf.CeilToInt(2.5f / S);
            bool any = false;
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int ix = cx + dx, iz = cz + dz;
                    if (ix < 0 || iz < 0 || ix >= w || iz >= h) continue;
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                    {
                        if (Shut[n] || V[n] < Reached) continue;
                        float ex = P[n].x - p.x, ez = P[n].z - p.z, dy = P[n].y - p.y;
                        if (ex * ex + ez * ez > 6.25f || dy > 1.2f || dy < -4f) continue;
                        if (at < 0f) return true;
                        V[n] = at;
                        into.Add(n);
                        any = true;
                    }
                }
            return any;
        }

        // What the map has within 2.5 m of a place just before a break: its nodes (shut ones), their heights, and the links out
        // of them by kind - how many, how many lead to the way, how many are blocked (LinkClear).
        string BreakNote(Vector3 p)
        {
            int cx = Ix(p.x), cz = Iz(p.z), r = Mathf.CeilToInt(2.5f / S), nodes = 0, shut = 0;
            float lo = float.MaxValue, hi = float.MinValue;
            var counts = new int[(int)How.Rope + 1, 3];
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int ix = cx + dx, iz = cz + dz;
                    if (ix < 0 || iz < 0 || ix >= w || iz >= h) continue;
                    for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                    {
                        if (Mathf.Abs(P[n].y - p.y) > 4f) continue;
                        nodes++;
                        if (Shut[n]) { shut++; continue; }
                        lo = Mathf.Min(lo, P[n].y);
                        hi = Mathf.Max(hi, P[n].y);
                        if (linkFrom == null) continue;
                        for (int l = linkFrom[n]; l >= 0; l = linkFromNext[l])
                        {
                            int how = LHow[l];
                            if (how >= counts.GetLength(0)) continue;
                            counts[how, 0]++;
                            if (V[LB[l]] < Reached) counts[how, 1]++;
                            if (LState[l] == 2) counts[how, 2]++;
                        }
                    }
                }
            var t = new StringBuilder();
            t.Append("nodes=").Append(nodes).Append(" shut=").Append(shut);
            if (nodes > shut) t.Append(" y=").Append(lo.ToString("0.#")).Append("..").Append(hi.ToString("0.#"));
            for (int k = 0; k < counts.GetLength(0); k++)
                if (counts[k, 0] > 0)
                    t.Append(' ').Append(((How)k).ToString()).Append('=').Append(counts[k, 0]).Append("/way").Append(counts[k, 1]).Append("/x").Append(counts[k, 2]);
            return t.ToString();
        }
    }
}
