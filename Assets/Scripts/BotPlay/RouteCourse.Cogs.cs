using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;
using Wardrobe = ChessFight.PawnRush.RoyalWardrobeBuilder.Names;

namespace ChessFight.BotPlay
{
    // Floor that turns and looks the same again one tooth further (R1152): the observatory's four gears. A record ties its places
    // to the very teeth a person stood on, and two gears come round to the same two only every 64 s: not one bot in a match got
    // over them on the pieces (12-24). All four turn a tooth in the same time, so any tooth will do that is where the record's
    // was then: a look on a gear is meant on whichever comes nearest to its own place in the world.
    // A round top is the same at any angle (the vault's three coins): there a look is meant at its own place in the world. And so
    // is a round shaft that lies on its side and rolls where it lies (the wardrobe's scepters): it carries whoever walks along
    // it sideways, and that is all it does.
    public sealed partial class RouteCourse
    {
        const float CogLink = 1.1f;                   // m between one piece's end on a gear and the next one's start there
        const int AnyAngle = -1, AnyRoll = -2;        // (for the number of teeth: a round top, a rolling shaft)
        readonly HashSet<BotEyes.Mover> roundTops = new HashSet<BotEyes.Mover>();

        // Does it only turn, flat, and is it round? (The vault's coins stop and turn on by a hash of the clock: tied to the metal
        // itself, one start in eight had the next coin where the record's jump came down, and bots stood 16 s before them, 12-24.)
        static bool RoundTop(BotEyes.Mover m)
        {
            if (!(m.Obs is VaultMover v) || v.Travel.sqrMagnitude > 1e-6f || Mathf.Abs(v.Axis.y) < .999f) return false;
            foreach (var c in m.Root.GetComponentsInChildren<Collider>(true))
            {
                var b = c.bounds;
                float r = b.extents.x;
                if (c.isTrigger || r < 1.5f || Mathf.Abs(b.extents.z - r) > .03f * r || Flat(b.center - m.Root.position).magnitude > .03f * r) continue;
                bool all = true;
                for (int k = 0; k < 16 && all; k++)
                {
                    var way = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward * r;
                    var top = new Vector3(b.center.x, b.max.y + .5f, b.center.z);
                    all = c.Raycast(new Ray(top + way * .94f, Vector3.down), out _, .8f) && !c.Raycast(new Ray(top + way * 1.06f, Vector3.down), out _, .8f);
                }
                if (all) return true;
            }
            return false;
        }

        static bool Shaft(BotEyes.Mover m) => m.Obs is WardrobeMover && (m.Root.name == Wardrobe.Scepter(0) || m.Root.name == Wardrobe.Scepter(1));

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void FindCogs()
        {
            var teeth = new int[parts.Length];
            var inner = new float[parts.Length];
            bool any = false;
            for (int i = 0; i < parts.Length; i++)
            {
                var top = parts[i]?.Root;
                if (top == null) continue;
                if (RoundTop(parts[i]) || Shaft(parts[i])) { teeth[i] = Shaft(parts[i]) ? AnyRoll : AnyAngle; any = true; roundTops.Add(parts[i]); continue; }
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
                    int n = teeth[x.Part] < 0 || x.L.x * x.L.x + x.L.z * x.L.z > inner[x.Part] * inner[x.Part] ? teeth[x.Part] : teeth[x.Part] % 4 == 0 ? 4 : 1;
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
            if (same == null || !same.TryGetValue(c.R[r].Part, out int n) || n == 0 || n == 1) return l;
            var rec = Quaternion.Inverse(p.rotation) * (Origin + c.R[r].P - p.position);
            if (n == AnyRoll) return rec;
            if (n == AnyAngle) return new Vector3(rec.x, l.y, rec.z);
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
            // (a pose that is cut to another between the two moves nobody on it: the vault's coins, VaultMover.JumpsBetween)
            if (d.sqrMagnitude > .5f * .5f)
            {
                q = eyes.PoseAt(part, t - .05, out _);
                d = p.position + p.rotation * l - q.position - q.rotation * l;
                d.y = 0f;
                if (d.sqrMagnitude > .5f * .5f) return Vector3.zero;
            }
            return d / .05f;
        }

        bool OnRound(Clip c, int r)
        {
            var same = asks[c.Index].Same;
            return same != null && c.R[r].Kind == On.Mover && same.TryGetValue(c.R[r].Part, out int n) && n < 0;
        }

        // The record's way over a round top while that turns otherwise than it did then: can a body still run it? (`over`: metres
        // it is short by so far, on that top)
        const float RunMost = 3.7f, ShortMost = .25f;

        bool Outrun(Clip c, int r, double t, ref float over)
        {
            if (!OnRound(c, r)) { over = 0f; return false; }
            int a = Mathf.Max(0, r - 1), b = Mathf.Min(c.R.Length - 1, r + 1);
            if (b == a || c.R[a].Kind != On.Mover || c.R[b].Kind != On.Mover || c.R[a].Part != c.R[b].Part) return false;
            var own = Flat(c.R[b].P - c.R[a].P) / ((b - a) * RouteBook.Step) - Carries(c, r, t);
            over = Mathf.Max(0f, over + (own.magnitude - RunMost) * 2f * RouteBook.Step);
            return over > ShortMost;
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
