using System;
using System.Collections.Generic;
using UnityEngine;
using Act = ChessFight.BotPlay.RouteBook.Act;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // Walls the hands go up (R1152). One that is a moving part itself - the rampart's siege ladders, pushed off their wall every
    // twelve seconds - is nothing to run into (Look skips it), and it has to be there: asked for its floor and its threats
    // alone, a climb up a ladder that lay on the grass looked free. And any wall takes one at a time (Crowd here, by the clock,
    // when a way is looked for; WallTurns as the hands take it).
    public sealed partial class RouteCourse
    {
        const float BotClimb = 1f;                     // m/s a bot gets up a wall by, its jumps up it counted in
        const float Lean = .25f;                       // m into the wall from where the hips were
        const float Steady = 20f;                      // degrees a part may turn as the hands take it
        readonly List<BotEyes.Mover> wallPart = new List<BotEyes.Mover> { null };

        // Where the hands take the first wall of a piece, and at which look: in a moving part's frame, else in the course's
        // (null: it goes up none).
        sealed class Grip { public BotEyes.Mover Part; public Vector3 At; public int Row; }
        const double GripApart = 1.6;                  // s from one that goes up a wall to the next
        const float GripWide = 1f, GripHigh = 1.2f;    // m between two that go up side by side; m up from which a wall counts

        Grip GripOf(Clip c)
        {
            var a = asks[c.Index];
            if (a.Gripped) return a.Grip;
            a.Gripped = true;
            foreach (var x in c.Acts)
            {
                if (!x.Climbs) continue;
                if (x.Held <= 0)
                {
                    if (c.R[x.Top].P.y - c.R[x.Wall].P.y < GripHigh) continue;
                    a.Grip = new Grip { At = c.R[x.Wall].P, Row = x.Wall };
                    break;
                }
                var part = parts[x.Held - 1];
                if (part == null) break;
                // (carried by the part it stands on just before: there; else where the course has it)
                int r = x.Wall;
                while (r > 0 && c.R[r].Kind != On.Mover) r--;
                bool rides = c.R[r].Kind == On.Mover && parts[c.R[r].Part] == part;
                a.Grip = new Grip { Part = part, At = rides ? c.R[r].L : c.R[x.Wall].P, Row = x.Wall };
                break;
            }
            return a.Grip;
        }

        public bool GoesUp(Clip c) => GripOf(c) != null;

        // Seconds the line at the wall it begins at will take (WallTurns).
        const float TurnTakes = 1.4f;

        public float LineAt(Clip c, object who, double T)
        {
            var g = GripOf(c);
            return g == null || g.Part != null || g.Row > 40 ? 0f : TurnTakes * world.Walls.Line(Origin + g.At, who, T);
        }

        static bool SameWall(Grip a, Grip b)
        {
            if (a == null || b == null || a.Part != b.Part) return false;
            var d = a.At - b.At;
            return d.x * d.x + d.z * d.z < GripWide * GripWide && Mathf.Abs(d.y) < 2.5f;
        }

        // Is the wall of a leap where the person had it, from when the hands take it till a bot is up it? `off`: how far a part
        // that carried the person along may be from its way then, m.
        bool Holds(Clip c, in Act x, double t0, float off)
        {
            var part = parts[x.Held - 1];
            if (part == null || !part.Exact) return part != null;
            double from = t0 + x.Wall * RouteBook.Step;
            if (x.Hung) return Astray(c, x, part, t0) <= off;
            int land = Mathf.Min(x.Land, c.R.Length - 1);
            if (c.R[land].Kind == On.Mover) return true;   // (up onto something that moves: where that is, Fits has asked)
            // (what turns about as the hands take it flings the body off)
            Spend(2);
            if (Quaternion.Angle(eyes.PoseAt(part, from - .05, out _).rotation, eyes.PoseAt(part, from + .2, out _).rotation) > Steady) return false;
            Wall(c, x, t0, from, out _, out var into);
            float rise = c.R[x.Top].P.y - c.R[x.Wall].P.y, secs = (x.Top - x.Wall) * RouteBook.Step;
            // (one that carried the person along as it went: at the person's own time)
            if ((eyes.PoseAt(part, from, out _).position - eyes.PoseAt(part, from + secs, out _).position).sqrMagnitude < .04f) secs = Mathf.Max(secs, rise / BotClimb + .4f);
            wallPart[0] = part;
            // (the hands take it at arm's length and pull the body in; over the lip there is nothing to lean on any more)
            int near = Mathf.Min(x.Wall + 4, x.Top);
            float lip = c.R[land].P.y - .35f;
            for (float s = 0f; s <= secs; s += .25f)
            {
                int r = x.Wall + Mathf.RoundToInt((x.Top - x.Wall) * s / Mathf.Max(.1f, secs));
                if (r > near && c.R[r].P.y > lip) break;
                Spend(1);
                var at = c.R[Mathf.Max(r, near)].P;
                at.y = c.R[r].P.y;
                if (eyes.Meets(wallPart, Origin + at - Vector3.up * Book.Stand + into * Lean, from + s, BotEyes.RouteRadius, BotEyes.BodyHeight, null) == null) return false;
            }
            return true;
        }

        // The person let go of the keys and hung there, carried along (the rampart's knight crane): the place they had on the part
        // comes out the same at every look if the part goes its way then as it did in the record. How far from that it is, m.
        float Astray(Clip c, in Act x, BotEyes.Mover part, double t0)
        {
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            bool any = false;
            for (int r = x.Wall; r <= x.Top; r += 3)
            {
                if (Mathf.Abs(c.R[r].Mx) + Mathf.Abs(c.R[r].Mz) >= .2f) continue;
                Spend(1);
                var p = eyes.PoseAt(part, t0 + r * RouteBook.Step, out _);
                var l = Quaternion.Inverse(p.rotation) * (Origin + c.R[r].P - p.position);
                if (!any) { lo = hi = l; any = true; }
                lo = Vector3.Min(lo, l);
                hi = Vector3.Max(hi, l);
            }
            return any ? (hi - lo).magnitude : float.MaxValue;
        }
    }
}
