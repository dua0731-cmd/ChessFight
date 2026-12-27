using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Round a hole in the part it stands on (R1152): the wardrobe's shears have finger loops with an eye in each, 0.8 m of iron round a
    // hole a metre wide. A bot that had come down on the far side of one was sent to a place straight across the hole again and again,
    // and stood there for 90 s (12-24).
    public sealed partial class RouteCourse
    {
        const float RoundCell = .25f;                 // m
        const int RoundHalf = 14;                     // cells each way from the middle between the two places
        readonly Dictionary<int, bool> roundOn = new Dictionary<int, bool>();
        readonly Dictionary<int, float> roundCost = new Dictionary<int, float>();
        readonly Dictionary<int, int> roundFrom = new Dictionary<int, int>();
        readonly List<int> roundOpen = new List<int>();

        // The way over the part that both places (hips) are on, as it stands now: its steps in the part's own frame, the place itself
        // the last. False: it is not on such a part, or there is no way.
        public bool RoundWay(Vector3 from, Vector3 to, double t, List<Vector3> way, out BotEyes.Mover on, out float len)
        {
            way.Clear();
            len = 0f;
            Spend(2);
            if (!eyes.StandsOn(from + Vector3.up * .2f, Book.Stand + .7f, out _, out on, out _) || on == null) return false;
            var part = on;
            var mid = (from + to) * .5f;
            float y = from.y - Book.Stand;
            Vector3 At(int k) => new Vector3(mid.x + (k / 64 - 32) * RoundCell, from.y, mid.z + (k % 64 - 32) * RoundCell);
            bool Iron(Vector3 q)
            {
                Spend(1);
                return eyes.StandsOn(q + Vector3.up * .2f, Book.Stand + .7f, out float h, out var m, out _) && m == part && Mathf.Abs(h - y) < .35f;
            }
            bool On(int k)
            {
                int i = k / 64 - 32, j = k % 64 - 32;
                if (Mathf.Abs(i) > RoundHalf || Mathf.Abs(j) > RoundHalf) return false;
                if (!roundOn.TryGetValue(k, out bool yes)) roundOn[k] = yes = Iron(At(k));
                return yes;
            }
            int Of(Vector3 p) => (Mathf.RoundToInt((p.x - mid.x) / RoundCell) + 32) * 64 + Mathf.RoundToInt((p.z - mid.z) / RoundCell) + 32;
            roundOn.Clear();
            roundCost.Clear();
            roundFrom.Clear();
            roundOpen.Clear();
            int a = Of(from), b = Of(to);
            if (Mathf.Abs(b / 64 - 32) > RoundHalf || Mathf.Abs(b % 64 - 32) > RoundHalf) return false;
            roundOn[a] = roundOn[b] = true;           // (it stands there, and somebody stood there)
            roundCost[a] = 0f;
            roundOpen.Add(a);
            while (roundOpen.Count > 0)
            {
                int best = 0;
                float f = float.MaxValue;
                for (int n = 0; n < roundOpen.Count; n++)
                {
                    float g = roundCost[roundOpen[n]] + Flat(At(roundOpen[n]) - At(b)).magnitude;
                    if (g < f) { f = g; best = n; }
                }
                int k = roundOpen[best];
                roundOpen.RemoveAt(best);
                if (k == b) break;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        if (i == 0 && j == 0) continue;
                        int o = k + i * 64 + j;
                        if (!On(o) || i != 0 && j != 0 && (!On(k + i * 64) || !On(k + j))) continue;
                        // (in the middle of what there is rather than along its edge)
                        int edge = (On(o + 64) ? 0 : 1) + (On(o - 64) ? 0 : 1) + (On(o + 1) ? 0 : 1) + (On(o - 1) ? 0 : 1);
                        float cost = roundCost[k] + RoundCell * (i != 0 && j != 0 ? 1.414f : 1f) * (1f + .6f * edge);
                        if (roundCost.TryGetValue(o, out float had) && had <= cost) continue;
                        if (!roundOpen.Contains(o)) roundOpen.Add(o);
                        roundCost[o] = cost;
                        roundFrom[o] = k;
                    }
            }
            if (!roundFrom.ContainsKey(b)) return false;
            var p = eyes.PoseAt(part, t, out _);
            var back = Quaternion.Inverse(p.rotation);
            way.Add(back * (to - p.position));
            var last = to;
            for (int k = roundFrom[b]; k != a; k = roundFrom[k])
            {
                var q = At(k);
                len += Flat(q - last).magnitude;
                last = q;
                way.Add(back * (q - p.position));
            }
            len += Flat(from - last).magnitude;
            way.Reverse();
            return true;
        }

        // A place in a part's frame, and back, as the part stands at t.
        public Vector3 OnPart(BotEyes.Mover part, Vector3 local, double t)
        {
            var p = eyes.PoseAt(part, t, out _);
            return p.position + p.rotation * local;
        }

        public Vector3 InPart(BotEyes.Mover part, Vector3 at, double t)
        {
            var p = eyes.PoseAt(part, t, out _);
            return Quaternion.Inverse(p.rotation) * (at - p.position);
        }
    }
}
