using System;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A look at chosen places (diagnostics only): WAY_SPOTS="x,y,z;x,y,z" in world metres. For the floor node nearest each:
    // its seconds to the end, its edge, the platforms that are boarded from or got off to there, and its links.
    public sealed partial class WayMap
    {
        public static Vector3[] SpotsAsked()
        {
            string s = BuildKind.Store ? null : Environment.GetEnvironmentVariable("WAY_SPOTS");
            if (string.IsNullOrEmpty(s)) return Array.Empty<Vector3>();
            var parts = s.Split(';');
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var p in parts)
            {
                var c = p.Split(',');
                if (c.Length != 3) continue;
                if (float.TryParse(c[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) &&
                    float.TryParse(c[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y) &&
                    float.TryParse(c[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z))
                    list.Add(new Vector3(x, y, z));
            }
            return list.ToArray();
        }

        // The node WAY_SPOTS' first place is at, before the map is built (its boarding gates are counted).
        public void DebugFirstSpot()
        {
            var spots = SpotsAsked();
            if (spots.Length > 0) DebugNode = NodeNear(spots[0], 1.2f, 1.5f);
        }

        public string SpotText(Vector3 p)
        {
            var t = new StringBuilder();
            t.Append("at(").Append(p.x.ToString("0.#")).Append(',').Append(p.y.ToString("0.#")).Append(',').Append(p.z.ToString("0.#")).Append(')');
            int n = NodeNear(p, 1.2f, 1.5f);
            if (n < 0) return t.Append(" no node").ToString();
            if (n == DebugNode)
                t.Append(" gates[tries,near,land_ok,reach,air,speed,best,open]=").Append(string.Join(",", Why))
                 .Append(" min(over_reach,|dy|,speed)=").Append(WhyMin[0].ToString("0.##")).Append(',').Append(WhyMin[1].ToString("0.##")).Append(',').Append(WhyMin[2].ToString("0.##"));
            t.Append(" n").Append(n).Append('(').Append(P[n].x.ToString("0.##")).Append(',').Append(P[n].y.ToString("0.##")).Append(',')
             .Append(P[n].z.ToString("0.##")).Append(Shut[n] ? " shut" : "").Append(" e").Append(Edge[n].ToString("0.##"))
             .Append(" region").Append(Region[n]).Append(" v").Append(V[n] >= Reached ? "-" : V[n].ToString("0.#")).Append(')');
            if (portOf != null && portOf[n] >= 0 && portMean != null)
            {
                t.Append(" port_mean=").Append(portMean[portOf[n]] >= Reached ? "-" : portMean[portOf[n]].ToString("0.#"));
                // its hops in the window: how many, how many lead on, the best, the first and last step that leads on
                int hn = 0, good = 0;
                long first = -1, lastK = -1;
                float bestGo = Far;
                string firstDeck = "";
                for (long k = KNow; k < KTop; k++)
                {
                    int r = (int)(k & (K - 1));
                    for (int i = 0; i < hopN[r]; i++)
                    {
                        var x = hops[r][i];
                        if (x.From >= 0 || x.A != n) continue;
                        hn++;
                        float go;
                        if (x.To < 0) go = V[x.B] + .1f;
                        else
                        {
                            var b = Decks[x.To];
                            int s = b.CellSpot[x.B];
                            long ka = k + Mathf.CeilToInt((x.Air + Settle) / Dt);
                            go = ka < KTop ? b.Value(s, ka) : b.End[s];
                            if (firstDeck == "") firstDeck = b.M.Name + " cell" + x.B + " comp" + b.Comp[x.B] + " ka-k=" + (ka - k) + " air=" + x.Air.ToString("0.##");
                        }
                        if (go >= Reached) continue;
                        good++;
                        bestGo = Mathf.Min(bestGo, go);
                        if (first < 0) first = k - KNow;
                        lastK = k - KNow;
                    }
                }
                t.Append(" hops=").Append(hn).Append(" leading=").Append(good).Append(" best=").Append(bestGo < Reached ? bestGo.ToString("0") : "-")
                 .Append(" steps ").Append(first).Append("..").Append(lastK).Append(" of ").Append(KTop - KNow).Append(" solved_to ").Append(KSolved - KNow)
                 .Append(" first: ").Append(firstDeck);
            }
            // the best of its neighbourhood (within 2 m, the same height)
            float best = Reached;
            int bn = -1;
            for (int i = 0; i < N; i++)
                if (!Shut[i] && Mathf.Abs(P[i].y - P[n].y) < .5f && Flat(P[i] - P[n]).sqrMagnitude < 4f && V[i] < best) { best = V[i]; bn = i; }
            t.Append(" near_best ").Append(bn >= 0 ? $"{V[bn]:0.#}@({P[bn].x:0.#},{P[bn].z:0.#})" : "-");
            if (Decks != null)
                foreach (var d in Decks)
                {
                    bool b = d.Boards.Contains(n), l = d.Leaves.Contains(n);
                    int nb = 0, nl = 0;
                    foreach (int q in d.Boards) if (Flat(P[q] - P[n]).sqrMagnitude < 4f && Mathf.Abs(P[q].y - P[n].y) < .5f) nb++;
                    foreach (int q in d.Leaves) if (Flat(P[q] - P[n]).sqrMagnitude < 4f && Mathf.Abs(P[q].y - P[n].y) < .5f) nl++;
                    if (b || l || nb > 0 || nl > 0)
                    {
                        t.Append(" deck ").Append(d.M.Name).Append(d.Dead ? "(dead)" : "").Append(b ? " board" : "").Append(l ? " leave" : "")
                         .Append(" boards2m=").Append(nb).Append(" leaves2m=").Append(nl);
                        if (shownDecks.Add(d.Id)) t.Append(" [").Append(DeckText(d)).Append(']');
                    }
                }
            if (linkFrom != null)
                for (int l = linkFrom[n]; l >= 0; l = linkFromNext[l])
                    t.Append(" >").Append(((How)LHow[l]).ToString()).Append(':').Append(P[LB[l]].y.ToString("0.#")).Append('/')
                     .Append(P[LB[l]].z.ToString("0.#")).Append(V[LB[l]] >= Reached ? "-" : "+");
            return t.ToString();
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        readonly System.Collections.Generic.HashSet<int> shownDecks = new System.Collections.Generic.HashSet<int>();

        // A platform's pieces: spots in each and how many of them reach the end; its climbs piece to piece; its height.
        string DeckText(Deck d)
        {
            var t = new StringBuilder();
            t.Append("comps=").Append(d.Comps).Append(" spots=").Append(d.NS).Append(" ups=").Append(d.Ups.Count).Append(" pieces:");
            var live = new int[Mathf.Max(1, d.Comps)];
            var all = new int[Mathf.Max(1, d.Comps)];
            var hy = new float[Mathf.Max(1, d.Comps)];
            for (int s = 0; s < d.NS; s++)
            {
                int c = d.Comp[d.SpotCell[s]];
                if (c < 0 || c >= all.Length) continue;
                all[c]++;
                hy[c] = d.H[d.SpotCell[s]];
                if (d.End != null && s < d.End.Length && d.End[s] < Reached) live[c]++;
            }
            for (int c = 0; c < all.Length; c++) t.Append(' ').Append(c).Append(":h").Append(hy[c].ToString("0.#")).Append('/').Append(live[c]).Append('/').Append(all[c]);
            t.Append(" boards=").Append(d.Boards.Count).Append(" lands=").Append(d.Lands.Length).Append(" takes=").Append(d.Takes.Length)
             .Append(" floor: tries=").Append(d.FloorTries).Append(" lands_ok=").Append(d.LandsOk).Append(" takes_ok=").Append(d.TakesOk)
             .Append(" near=").Append(d.FloorNear).Append(" steps=").Append(d.FloorSteps).Append(" jumps=").Append(d.FloorJumps).Append(" shut=").Append(d.FloorShut)
             .Append(" radius=").Append(d.Radius.ToString("0.#"));
            // where it is boarded from (x/y/z, rounded)
            t.Append(" board_at:");
            foreach (int q in d.Boards) t.Append(' ').Append(P[q].x.ToString("0.#")).Append('/').Append(P[q].y.ToString("0.#")).Append('/').Append(P[q].z.ToString("0.#"));
            // the landing cells: steps of the window with a way on from there, of all; the best
            t.Append(" land_cells:");
            for (int j = 0; j < d.Lands.Length; j++)
            {
                int s = d.CellSpot[d.Lands[j]], with = 0, stand = 0, steps = 0;
                float best = Far;
                for (long k = KNow; k < KSolved; k++)
                {
                    steps++;
                    if (d.Stands(s, k)) stand++;
                    float v = d.Value(s, k);
                    if (v < Reached) { with++; best = Mathf.Min(best, v); }
                }
                t.Append(' ').Append(d.Comp[d.Lands[j]]).Append(':').Append(with).Append('/').Append(stand).Append('/').Append(steps)
                 .Append('~').Append(best < Reached ? best.ToString("0") : "-");
            }
            return t.ToString();
        }
    }
}
