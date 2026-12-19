using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Floors a fall off an edge lands on that no walk or drop leads to (a drop deeper than DropMax, under the 8 m of the
    // character's own respawn): the drill yard's safety nets 3.5 m under the crossbar bridge, with their ladders back up.
    // Unknown, a bot thrown into one was off the map (s2 12-19: the south net had no node; four bots stood there 20 - 40 s
    // "off_map", then walked off it into the crew lanes 7 m down and were rescued). Found from every rim a cell out, flooded
    // like the rest; no link leads down to them (Over keeps to DropMax), only the ways back up (a ladder's climb) lead out.
    public sealed partial class WayMap
    {
        const float CatchMax = 5f;

        IEnumerable<int> CatchSteps(Queue<int> queue)
        {
            int found = 0, rims = 0, until = N;
            for (int i = 0; i < until; i++)
            {
                if (Rim[i] == 0 || Shut[i]) continue;   // (every rim node: a ladder's gap in a rail is two of them)
                if ((++rims & 31) == 0) yield return FloorSlot;
                float y = P[i].y;
                int ix = Ix(P[i].x), iz = Iz(P[i].z);
                for (int d = 0; d < 8; d += 2)
                {
                    if ((Rim[i] & (1 << d)) == 0) continue;
                    for (int c = 1; c <= 2; c++)
                    {
                        int jx = ix + DX[d] * c, jz = iz + DZ[d] * c;
                        if (jx < 0 || jz < 0 || jx >= w || jz >= h || !allow[jz * w + jx]) break;
                        if (!eyes.SolidFloor(Cx(jx), Cz(jz), y + .9f, y - CatchMax, out float fy, out float flat, out var by)) continue;
                        if (fy > y - DropMax - .05f || flat < .6f) continue;   // (nearer floor: the flood's own)
                        if (Find(jx, jz, fy, .3f) >= 0) break;
                        if (N >= MaxNodes) yield break;
                        queue.Enqueue(Add(jx, jz, fy, by));
                        found++;
                        break;
                    }
                }
            }
            if (found > 0) BuildText += $" catch={found}";
            foreach (int slot in SpreadSteps(queue)) yield return slot;
        }
    }
}
