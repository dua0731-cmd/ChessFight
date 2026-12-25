using System;
using System.Collections.Generic;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // The steps from the end of one piece to the start of the next (R1152). The pieces themselves are looked at in time; the
    // walk between two was only asked for its floor, and bots walked into the carriage yard's cargo stacks, whose gap is
    // elsewhere every three seconds (12-24).
    public sealed partial class RouteCourse
    {
        sealed class Cross
        {
            public readonly List<BotEyes.Mover> Near = new List<BotEyes.Mover>();
            public readonly List<WayDanger> Threats = new List<WayDanger>();
        }
        readonly Dictionary<long, Cross> crosses = new Dictionary<long, Cross>();
        const float WalkSpeed = 3f;

        // What moves over the straight way between two places (hips); null: nothing ever does.
        Cross CrossOf(Vector3 a, Vector3 b)
        {
            Cross x = null;
            var box = new Bounds(a - Vector3.up * (Book.Stand - .5f), Vector3.zero);
            box.Encapsulate(b - Vector3.up * (Book.Stand - .5f));
            box.Expand(new Vector3(.8f, 1.1f, .8f));
            bool By(Bounds o, float far)
            {
                if (!o.Intersects(box)) return false;
                for (int i = 0; i <= 8; i++) if (o.SqrDistance(Vector3.Lerp(a, b, i / 8f) - Vector3.up * (Book.Stand - .5f)) < far * far) return true;
                return false;
            }
            foreach (var m in eyes.Movers)
            {
                if (m.Section != Section || m.Dead || !m.HasSwept || m.Shapes.Length == 0 || m.Type == "PushGate" || !By(m.Swept, .8f) || Rolls(m)) continue;
                if (x == null) x = new Cross();
                x.Near.Add(m);
            }
            foreach (var d in dangers)
            {
                if (!By(d.RouteBox, 1f)) continue;
                if (x == null) x = new Cross();
                x.Threats.Add(d);
            }
            return x;
        }

        Cross CrossOf(Clip from, Clip to)
        {
            int last = from.R.Length - 1;
            if (from.R[last].Kind != On.Ground || to.R[0].Kind != On.Ground) return null;
            var d = to.R[0].P - from.R[last].P;
            if (d.x * d.x + d.z * d.z < .5f * .5f) return null;
            long key = ((long)from.Index << 32) | (uint)to.Index;
            if (!crosses.TryGetValue(key, out var x)) crosses[key] = x = CrossOf(Origin + from.R[last].P, Origin + to.R[0].P);
            return x;
        }

        public bool Crossed(Clip from, Clip to) => CrossOf(from, to) != null;

        // A piece that can be gone on to from that one at any time: nothing comes near it, nor over the way there, and it goes up
        // no wall, where bots take turns.
        public bool AnyTime(Clip from, Clip to) => Plain(to) && !GoesUp(to) && !Crossed(from, to);

        // Off the end of a piece no sooner than `end`, and on to the start of the next for `start`, as RoutePilot.Approach
        // walks it (a moment early, then standing there): does nothing meet it?
        public bool WayClear(Clip from, Clip to, double end, double start)
        {
            var x = CrossOf(from, to);
            if (x == null) return true;
            var a = Origin + from.R[from.R.Length - 1].P;
            var b = Origin + to.R[0].P;
            float len = Vector3.Distance(a, b);
            return Clears(x, a, b, len, Math.Max(end, start - len / 2.2 - .9), start);
        }

        // The same at once, from where somebody stands.
        public bool WayClear(Vector3 from, Vector3 to, double now)
        {
            var x = CrossOf(from, to);
            float len = Vector3.Distance(from, to);
            return x == null || Clears(x, from, to, len, now, now + len / WalkSpeed + .2);
        }

        // (what meets it where it stands, or where it goes as it gets there, is floor that moves - the observatory's petals and
        // rings, on which no two pieces were joined any more, 12-24 - or what it is right to walk away from)
        readonly List<BotEyes.Mover> over = new List<BotEyes.Mover>();

        void Floors(Vector3 hips, double t)
        {
            var feet = hips - Vector3.up * Book.Stand;
            for (int i = 0; i < 4 && over.Count > 0; i++)
            {
                var m = eyes.Meets(over, feet, t, BotEyes.RouteRadius, BotEyes.BodyHeight, null);
                if (m == null) return;
                over.Remove(m);
            }
        }

        bool Clears(Cross x, Vector3 a, Vector3 b, float len, double go, double till)
        {
            over.Clear();
            over.AddRange(x.Near);
            Floors(a, go);
            Floors(b, till);
            for (double t = go; t < till + .05; t += Tick)
            {
                Spend(1);
                var feet = Vector3.Lerp(a, b, (float)(t - go) * WalkSpeed / Mathf.Max(.1f, len)) - Vector3.up * Book.Stand;
                if (over.Count > 0 && eyes.Meets(over, feet, t, BotEyes.RouteRadius, BotEyes.BodyHeight, null) != null || x.Threats.Count > 0 && Threat(x.Threats, false, feet, t)) return false;
            }
            return true;
        }
    }
}
