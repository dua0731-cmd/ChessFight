using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Floors that come and go (WayBlink: a device switches their colliders on and off on a law - the portrait gallery's
    // skylight louvers and frame-beam boards, the clock tower's chime levers). The flood only sees the ones switched on at the
    // moment the map is made, so a walk made of them had no way across (the louvers: decks=6 dead=6, NO WAY, 12-19 s2). Every
    // piece is floor here, always; when it is gone is the danger's (BlinkDanger marks its footprint), so the plan waits for a
    // louver band and walks with it, or stands back from a board about to be lifted. And over one piece, from the piece (or
    // floor) before it to the one after, a jump (the boards' gap, 1.5 m: "the running jump's"), as a person sees it: those
    // links are no gap in the static floor, so the edges' jumps never make them.
    public sealed partial class WayMap
    {
        HashSet<int> blinkIds;      // the pieces' collider ids (null: none in this map)
        int blinkJumps;

        // After the flood: nodes over every piece's top that the flood did not find, the floor round them taken again.
        IEnumerable<int> BlinkSteps(Queue<int> queue)
        {
            var added = new List<int>();
            foreach (var c in WayBlink.Floors())
            {
                if (!(c is BoxCollider box)) continue;
                var tr = c.transform;
                var up = tr.up;
                if (up.y < .97f) continue;
                var ls = tr.lossyScale;
                Vector3 half = Vector3.Scale(box.size * .5f, new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                Vector3 centre = tr.TransformPoint(box.center), ax = tr.right, az = tr.forward;
                Vector3 top = centre + up * half.y;
                float ex = Mathf.Abs(ax.x) * half.x + Mathf.Abs(az.x) * half.z, ez = Mathf.Abs(ax.z) * half.x + Mathf.Abs(az.z) * half.z;
                int x0 = Ix(top.x - ex), x1 = Ix(top.x + ex), z0 = Iz(top.z - ez), z1 = Iz(top.z + ez);
                if (x1 < 0 || z1 < 0 || x0 >= w || z0 >= h) continue;
                bool mine = false;
                for (int iz = Mathf.Max(0, z0); iz <= Mathf.Min(h - 1, z1); iz++)
                    for (int ix = Mathf.Max(0, x0); ix <= Mathf.Min(w - 1, x1); ix++)
                    {
                        if (!allow[iz * w + ix]) continue;
                        var d = new Vector3(Cx(ix) - top.x, 0f, Cz(iz) - top.z);
                        float u = Vector3.Dot(d, ax), v = Vector3.Dot(d, az);
                        if (Mathf.Abs(u) > half.x || Mathf.Abs(v) > half.z) continue;
                        mine = true;
                        float y = (top + ax * u + az * v).y;
                        if (Find(ix, iz, y, .1f) >= 0 || N >= MaxNodes) continue;
                        added.Add(Add(ix, iz, y, c));
                    }
                if (mine) (blinkIds ?? (blinkIds = new HashSet<int>())).Add(c.GetInstanceID());
            }
            if (added.Count == 0) yield break;
            // the nodes beside them that saw no floor there: their rims and neighbours afresh
            var mark = new HashSet<int>(added);
            var again = new List<int>();
            foreach (int n in added)
            {
                int ix = Ix(P[n].x), iz = Iz(P[n].z);
                for (int d = 0; d < 8; d++)
                {
                    int jx = ix + DX[d], jz = iz + DZ[d];
                    if (jx < 0 || jz < 0 || jx >= w || jz >= h) continue;
                    for (int j = head[jz * w + jx]; j >= 0; j = next[j])
                        if (!mark.Contains(j) && Mathf.Abs(P[j].y - P[n].y) < StepUp * 1.3f + .05f) { mark.Add(j); again.Add(j); }
                }
            }
            foreach (int j in again)
            {
                Rim[j] = Lip[j] = 0;
                for (int d = 0; d < 8; d++) Nb[j * 8 + d] = -1;
                queue.Enqueue(j);
            }
            foreach (int n in added) queue.Enqueue(n);
            foreach (int slot in SpreadSteps(queue)) yield return slot;
            BuildText += $" blink={added.Count}";
        }

        bool OnBlink(int n) => blinkIds != null && On[n] != null && blinkIds.Contains(On[n].GetInstanceID());

        // Over one piece: from a node at a piece's edge (on another piece or on floor), along each of the 8 ways, across that
        // piece and onto the first floor of anything else, 1 - 2.3 m on, at about the same height.
        void BlinkLinks()
        {
            if (blinkIds == null) return;
            int made = 0;
            for (int a = 0; a < N; a++)
            {
                if (Shut[a] || On[a] == null) continue;
                // (it stands on a piece, or one is next to it)
                bool near = OnBlink(a);
                for (int d = 0; d < 8 && !near; d++) { int b = Nb[a * 8 + d]; near = b >= 0 && OnBlink(b); }
                if (!near) continue;
                int own = On[a].GetInstanceID();
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * Mathf.PI / 4f;
                    var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    int over = 0, crossed = 0, land = 0, landN = -1, deep = 0;
                    float y = P[a].y;
                    for (int c = 1; c <= 11; c++)
                    {
                        var q = P[a] + dir * (c * S);
                        int n = Find(Ix(q.x), Iz(q.z), y, StepUp * 1.3f);
                        if (n < 0 || Shut[n] || On[n] == null) break;
                        int id = On[n].GetInstanceID();
                        y = P[n].y;
                        if (over == 0)
                        {
                            if (id == own) { if (c >= 2) break; continue; }
                            if (!blinkIds.Contains(id)) break;
                            over = id;
                            crossed = 1;
                            continue;
                        }
                        if (land == 0)
                        {
                            if (id == over) { crossed++; continue; }
                            if (c * S < 1f || crossed < 2) break;
                            land = id;
                        }
                        // (0.5 m into the floor beyond, not its first 0.25: a jump comes down 0.2 - 0.5 m off - 12-19 s10, 7 bots
                        // short of the board beyond a gap on the frame beam, 14 m down to the hall floor)
                        if (id == land) { landN = n; if (++deep < 3 && c < 11) continue; }
                        if (landN < 0 || deep < 2) break;
                        n = landN;
                        float dy = P[n].y - P[a].y;
                        if (Reach(a, n, dy, out var how, out float air, out float need, out float extra) && (how == How.Jump || how == How.Sprint || how == How.Up))
                        {
                            if (Edge[n] < .4f) extra += (.4f - Edge[n]) * 3f;
                            AddLink(a, n, how, air, need, air + extra);
                            made++;
                        }
                        break;
                    }
                }
            }
            blinkJumps = made;
            if (made > 0) BuildText += $" blink_jumps={made}";
        }
    }
}
