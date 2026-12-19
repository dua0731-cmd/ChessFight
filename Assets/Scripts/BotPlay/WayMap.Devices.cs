using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What a person knows of a section's still devices by looking at them (PLANNER_SPEC.md "Devices"): a jump pad throws whoever
    // steps on it to one place; of two glass squares side by side one gives way, and nobody knows which until somebody has
    // stood on one - then everybody does.
    public sealed partial class WayMap
    {
        // seconds more for coming down on a node nobody knows to hold; null: none
        float[] doubt;
        const float DoubtCost = 3.5f;

        sealed class Glass
        {
            public Collider Box;
            public readonly List<int> Nodes = new List<int>();
            public Glass Other;                 // the square beside it
            public int State;                   // 0 nobody knows, 1 it holds, 2 it gives way
            public Bounds Over;
        }

        readonly List<Glass> glass = new List<Glass>();
        readonly Dictionary<SmartBot, (Glass on, double since)> standing = new Dictionary<SmartBot, (Glass, double)>();
        bool[] thrown;                          // a node on a jump pad: it is left by the throw alone

        bool Throws(int n) => thrown != null && thrown[n];

        // The floor beside a pad: a hop from there towards it is thrown at once, over its rim (the way onto a pad that stands
        // higher than a step: the throw starts there, not from the middle a jump was meant for).
        readonly Dictionary<int, Vector3> padToward = new Dictionary<int, Vector3>();

        public bool PadToward(int n, out Vector3 toward) => padToward.TryGetValue(n, out toward);

        float LinkCost(int l) => LCost[l] + 2f * Mathf.Min(LFails[l], 8) + (doubt != null ? doubt[LB[l]] : 0f);

        // Nobody knows whether that node holds (a glass square not stood on yet).
        public bool Doubtful(int n) => doubt != null && n >= 0 && n < N && doubt[n] > 0f;

        // Before the links are put in order: the pads' throws.
        void PadLinks()
        {
            foreach (var pad in UnityEngine.Object.FindObjectsByType<ObstacleSurface>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (pad.kind != ObstacleSurfaceKind.JumpPad) continue;
                var box = pad.GetComponentInChildren<BoxCollider>();
                if (box == null) continue;
                var b = box.bounds;
                int x0 = Mathf.Max(0, Ix(b.min.x - .3f)), x1 = Mathf.Min(w - 1, Ix(b.max.x + .3f)), z0 = Mathf.Max(0, Iz(b.min.z - .3f)), z1 = Mathf.Min(h - 1, Iz(b.max.z + .3f));
                var v = pad.transform.TransformDirection(pad.launchVelocity);
                float g = Mathf.Max(.1f, -Physics.gravity.y);
                int made = 0;
                for (int iz = z0; iz <= z1; iz++)
                    for (int ix = x0; ix <= x1; ix++)
                        for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                        {
                            if (Shut[n] || P[n].y < b.max.y - .25f || P[n].y > b.max.y + .45f) continue;
                            // (it throws as soon as the body is over it: in the air from there)
                            if (thrown == null) thrown = new bool[N];
                            thrown[n] = true;
                            int to = ThrowTo(P[n], v, g, out float air);
                            if (to < 0) continue;
                            AddLink(n, to, How.Throw, air, 0f, air + .4f + (Edge[to] < .5f ? 1f : 0f));
                            made++;
                        }
                // The pad throws a body whose feet (LaunchFrom) are within 0.2 m under its top to 0.4 over it and that
                // touches the room over it: from the floor beside it, a hop's first tenth of a second. So the throw starts
                // a body's width from the rim, the feet some 0.4 m up - and the landing is that point's, not the middle's.
                int side = 0;
                x0 = Mathf.Max(0, Ix(b.min.x - .8f)); x1 = Mathf.Min(w - 1, Ix(b.max.x + .8f));
                z0 = Mathf.Max(0, Iz(b.min.z - .8f)); z1 = Mathf.Min(h - 1, Iz(b.max.z + .8f));
                for (int iz = z0; iz <= z1; iz++)
                    for (int ix = x0; ix <= x1; ix++)
                        for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                        {
                            if (Shut[n] || Throws(n) || P[n].y < b.max.y - .65f || P[n].y > b.max.y - .2f) continue;
                            var rim = new Vector3(Mathf.Clamp(P[n].x, b.min.x, b.max.x), P[n].y, Mathf.Clamp(P[n].z, b.min.z, b.max.z));
                            var d = rim - P[n];
                            float dist = d.magnitude;
                            if (dist < .05f || dist > .6f) continue;
                            var toward = d / dist;
                            var launch = P[n] + toward * Mathf.Max(0f, dist - .25f) + Vector3.up * .4f;
                            int to = ThrowTo(launch, v, g, out float air);
                            if (to < 0 || Edge[to] < .7f) continue;
                            AddLink(n, to, How.Throw, air + .1f, 0f, air + .6f + Mathf.Max(0f, 1.3f - Edge[to]) * 2f);
                            padToward[n] = toward;
                            side++;
                        }
                BuildText += $" pad:{made}/{side}";
            }
        }

        // Where a body thrown from a point comes down.
        public int ThrowTo(Vector3 from, Vector3 v, float g, out float air)
        {
            air = 0f;
            float last = from.y;
            for (float t = v.y > 1f ? .2f : 0f; t < 4f; t += .02f)
            {
                var p = from + v * t + Vector3.down * (.5f * g * t * t);
                if (v.y - g * t > 0f) { last = p.y; continue; }
                int ix = Ix(p.x), iz = Iz(p.z);
                if (ix < 0 || iz < 0 || ix >= w || iz >= h) return -1;
                for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                    if (!Shut[n] && P[n].y <= last + .05f && P[n].y >= p.y - .05f) { air = t; return n; }
                last = p.y;
            }
            return -1;
        }

        void FindGlass()
        {
            foreach (var bridge in UnityEngine.Object.FindObjectsByType<GuessBridge>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                for (int row = 0; row < bridge.Rows; row++)
                {
                    var a = Square(bridge.LeftAt(row));
                    var b = Square(bridge.RightAt(row));
                    if (a == null || b == null) continue;
                    a.Other = b;
                    b.Other = a;
                    glass.Add(a);
                    glass.Add(b);
                }
            if (glass.Count == 0) return;
            var of = new Dictionary<Collider, Glass>();
            foreach (var q in glass) of[q.Box] = q;
            doubt = new float[N];
            int on = 0;
            for (int n = 0; n < N; n++)
                if (On[n] != null && of.TryGetValue(On[n], out var q)) { q.Nodes.Add(n); doubt[n] = DoubtCost; on++; }
            BuildText += $" glass={glass.Count}/{on}";
        }

        static Glass Square(GameObject o)
        {
            var c = o != null ? o.GetComponent<Collider>() : null;
            if (c == null) return null;
            var b = c.bounds;
            return new Glass { Box = c, Over = new Bounds(new Vector3(b.center.x, b.max.y + .6f, b.center.z), new Vector3(b.size.x + .1f, 1.4f, b.size.z + .1f)) };
        }

        // Who stands where and what has broken: the squares' secret comes out for everyone.
        void WatchGlass(double now)
        {
            if (glass.Count == 0) return;
            foreach (var q in glass)
                if (q.State != 2 && !q.Box.enabled) { Tell(q, 2); Tell(q.Other, 1); }
            foreach (var b in world.Bots)
            {
                if (b.Pawn == null || b.Pawn.Hips == null) continue;
                Glass on = null;
                if (b.Pawn.Grounded)
                    foreach (var q in glass) if (q.Box.enabled && q.Over.Contains(b.Pawn.Hips.position)) { on = q; break; }
                if (on == null) { standing.Remove(b); continue; }
                if (!standing.TryGetValue(b, out var s) || s.on != on) { standing[b] = (on, now); continue; }
                if (on.State == 0 && now - s.since > .3) { Tell(on, 1); Tell(on.Other, 2); }
            }
        }

        // Each square: its nodes, how many of them are walled in, its links out (to which square; d the dais, b beyond) and how many of those are clear.
        string GlassLinks()
        {
            var of = new Dictionary<int, int>();
            for (int i = 0; i < glass.Count; i++) foreach (int n in glass[i].Nodes) of[n] = i;
            var t = new System.Text.StringBuilder();
            for (int i = 0; i < glass.Count; i++)
            {
                int shut = 0, outs = 0, clear = 0;
                var to = new SortedDictionary<string, int>();
                foreach (int n in glass[i].Nodes) if (Shut[n]) shut++;
                for (int l = 0; l < L; l++)
                {
                    if (!of.TryGetValue(LA[l], out int s) || s != i) continue;
                    outs++;
                    if (LinkClear(l)) clear++;
                    string k = of.TryGetValue(LB[l], out int u) ? u.ToString() : P[LB[l]].z < P[LA[l]].z ? "d" : "b";
                    to[k] = to.TryGetValue(k, out int c) ? c + 1 : 1;
                }
                t.Append(i).Append('[').Append(glass[i].Nodes.Count).Append('/').Append(shut).Append(' ').Append(clear).Append('/').Append(outs).Append(':');
                foreach (var kv in to) t.Append(kv.Key).Append('x').Append(kv.Value).Append(',');
                t.Append("] ");
            }
            return t.ToString();
        }

        // Each square's state and the least seconds to the end on it ("F": none), for the log.
        string GlassText()
        {
            if (glass.Count == 0) return "";
            var t = new System.Text.StringBuilder();
            foreach (var q in glass)
            {
                float best = Far;
                foreach (int n in q.Nodes) best = Mathf.Min(best, V[n]);
                t.Append(q.State).Append(':').Append(best < Reached ? best.ToString("0.#") : "F").Append(' ');
            }
            return t.ToString();
        }

        void Tell(Glass q, int state)
        {
            if (q.State == state) return;
            q.State = state;
            foreach (int n in q.Nodes)
            {
                doubt[n] = 0f;
                Shut[n] = state == 2;
            }
            refield = true;
            refieldAt = 0;
            world.Line("way_glass")?.I("sec", Section).I("square", glass.IndexOf(q)).S("is", state == 1 ? "holds" : "gives").End();
        }
    }
}
