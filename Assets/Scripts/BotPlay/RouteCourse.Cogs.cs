using System;
using System.Collections.Generic;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // Floor that turns and looks the same again one tooth further (R1152): the observatory's four gears. A record ties its places
    // to the very teeth a person stood on, and two gears come round to the same two only every 64 s: not one bot in a match got
    // over them on the pieces (12-24). All four turn a tooth in the same time, so any tooth will do that is where the record's
    // was then: a look on a gear is meant on whichever comes nearest to its own place in the world.
    public sealed partial class RouteCourse
    {
        const float CogLink = 1.1f;                   // m between one piece's end on a gear and the next one's start there

        void FindCogs()
        {
            var teeth = new int[parts.Length];
            var inner = new float[parts.Length];
            bool any = false;
            for (int i = 0; i < parts.Length; i++)
            {
                var top = parts[i]?.Root;
                if (top == null) continue;
                for (int k = 0; k < top.childCount; k++)
                {
                    var t = top.GetChild(k);
                    if (!t.name.StartsWith("Tooth ", StringComparison.Ordinal)) continue;
                    teeth[i]++;
                    var rim = t.GetComponentInChildren<MeshCollider>(true);
                    if (rim != null && rim.sharedMesh != null) inner[i] = rim.sharedMesh.bounds.min.z;
                }
                if (teeth[i] < 6 || inner[i] <= 0f) teeth[i] = 0;
                any |= teeth[i] > 0;
            }
            if (!any) return;
            foreach (var c in Book.Clips)
            {
                var a = asks[c.Index];
                if (a.Out) continue;
                foreach (var x in c.R)
                {
                    if (x.Kind != On.Mover || teeth[x.Part] == 0) continue;
                    if (a.Same == null) a.Same = new Dictionary<int, int>();
                    // (in from the rim are its hub and four spokes: there a quarter turn is what looks the same)
                    int n = x.L.x * x.L.x + x.L.z * x.L.z > inner[x.Part] * inner[x.Part] ? teeth[x.Part] : teeth[x.Part] % 4 == 0 ? 4 : 1;
                    if (!a.Same.TryGetValue(x.Part, out int had) || n < had) a.Same[x.Part] = n;
                }
            }
            if (Book.Cogged) return;
            Book.Cogged = true;
            // (two records on one gear were joined only where they were on the same tooth)
            foreach (var c in Book.Clips)
            {
                var e = c.R[c.R.Length - 1];
                if (c.Goal || e.Kind != On.Mover || teeth[e.Part] == 0) continue;
                var next = new List<int>(c.Next);
                var link = new List<float>(c.Link);
                foreach (var o in Book.Clips)
                {
                    var s = o.R[0];
                    if (o == c || s.Kind != On.Mover || s.Part != e.Part || next.Contains(o.Index)) continue;
                    var d = s.P - e.P;
                    float far = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                    if (far > CogLink || Mathf.Abs(d.y) > .3f) continue;
                    next.Add(o.Index);
                    link.Add(Mathf.Max(0f, far - .3f) / 3.5f);
                }
                if (next.Count == c.Next.Length) continue;
                Cogs += next.Count - c.Next.Length;
                c.Next = next.ToArray();
                c.Link = link.ToArray();
            }
        }

        public int Cogs { get; private set; }

        // A look's place on its part: the record's own, or on a gear the same one on the tooth nearest to where that was.
        Vector3 Local(Clip c, int r, in Pose p)
        {
            var l = c.R[r].L;
            var same = asks[c.Index].Same;
            if (same == null || !same.TryGetValue(c.R[r].Part, out int n) || n < 2) return l;
            var rec = Quaternion.Inverse(p.rotation) * (Origin + c.R[r].P - p.position);
            float turn = Mathf.DeltaAngle(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, Mathf.Atan2(rec.x, rec.z) * Mathf.Rad2Deg), pitch = 360f / n;
            return Quaternion.Euler(0f, Mathf.Round(turn / pitch) * pitch, 0f) * l;
        }

        // The speed of what a look stands on, flat (one tooth all the while).
        public Vector3 Carries(Clip c, int r, double t)
        {
            if (c.R[r].Kind != On.Mover) return Vector3.zero;
            var part = parts[c.R[r].Part];
            var p = eyes.PoseAt(part, t, out _);
            var q = eyes.PoseAt(part, t + .05, out _);
            var l = Local(c, r, p);
            var d = q.position + q.rotation * l - p.position - p.rotation * l;
            d.y = 0f;
            return d / .05f;
        }

        // Two pieces on one gear go on from each other where their places in the world meet, whatever the teeth.
        bool SameCog(Clip from, Clip to, out bool meet)
        {
            var e = from.R[from.R.Length - 1];
            var s = to.R[0];
            meet = false;
            if (e.Kind != On.Mover || s.Kind != On.Mover || e.Part != s.Part || asks[from.Index].Same == null || !asks[from.Index].Same.ContainsKey(e.Part)) return false;
            var d = s.P - e.P;
            meet = d.x * d.x + d.z * d.z < 1.4f * 1.4f;
            return true;
        }
    }
}
