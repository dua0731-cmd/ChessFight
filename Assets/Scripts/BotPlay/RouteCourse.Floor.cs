using System.Collections.Generic;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using Do = ChessFight.BotPlay.RouteBook.Do;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // What a course knows of any place in it, not by a piece of its book (12-24): how far its floor goes on, where it drops off,
    // and whether anything comes over it. Asked by whoever leaves its line to go at somebody (RoutePilot.Free.cs,
    // SmartBot.Prey.cs) and by the jump-dives over open floor (RoutePilot.Hops.cs).
    public sealed partial class RouteCourse
    {
        // What moves over a block of the course, two metres a side, and what strikes there.
        sealed class Area { public readonly List<BotEyes.Mover> Near = new List<BotEyes.Mover>(); public readonly List<WayDanger> Threats = new List<WayDanger>(); }
        readonly Dictionary<long, Area> areas = new Dictionary<long, Area>();
        const float Block = 2f;

        static long Key(Vector3 p, float across, float up) =>
            ((long)(Mathf.FloorToInt(p.x / across) & 0x1FFFFF) << 42) | ((long)(Mathf.FloorToInt(p.z / across) & 0x1FFFFF) << 21) | (long)(Mathf.FloorToInt(p.y / up) & 0x1FFFFF);

        Area AreaAt(Vector3 at)
        {
            long key = Key(at, Block, Block);
            if (areas.TryGetValue(key, out var a)) return a;
            areas[key] = a = new Area();
            var mid = new Vector3(Mathf.Floor(at.x / Block) + .5f, Mathf.Floor(at.y / Block) + .5f, Mathf.Floor(at.z / Block) + .5f) * Block;
            var box = new Bounds(mid, Vector3.one * (Block + 2f));
            foreach (var m in eyes.Movers)
            {
                if (m.Section != Section || m.Dead || !m.HasSwept || m.Shapes.Length == 0 || !m.Swept.Intersects(box)) continue;
                if (m.Obs is ChessFight.PawnRush.BeamBoard || m.Type == "PushGate" || roundTops.Contains(m) || Rolls(m)) continue;   // (as in Ready)
                a.Near.Add(m);
            }
            foreach (var d in dangers) if (d.RouteBox.Intersects(box)) a.Threats.Add(d);
            return a;
        }

        bool Struck(Vector3 feet, double t, float r)
        {
            var a = AreaAt(feet + Vector3.up * Book.Stand);
            if (a.Near.Count == 0 && a.Threats.Count == 0) return false;
            Spend(1);
            return eyes.Meets(a.Near, feet, t, r, BotEyes.BodyHeight, t < letTill ? let : null) != null || Threat(a.Threats, false, feet, t);
        }

        // (a part whose touch does not count till then: whoever throws himself off it still has it at him)
        BotEyes.Mover let;
        double letTill = double.NegativeInfinity;

        // Is it a part that takes a body along there, at `vel`? Which, which way it goes at that place, and which way is out of
        // its round (across its way, if it does not turn).
        public bool TakesAlong(Vector3 hips, Vector3 vel, double t, out BotEyes.Mover part, out Vector3 go, out Vector3 outward)
        {
            go = outward = Vector3.zero;
            part = null;
            var a = AreaAt(hips);
            if (a.Near.Count == 0) return false;
            Spend(1);
            part = eyes.Meets(a.Near, hips - Vector3.up * Book.Stand, t, .6f, BotEyes.BodyHeight, null);
            if (part == null) return false;
            const float Dt = .1f;
            Pose p = eyes.PoseAt(part, t, out _), q = eyes.PoseAt(part, t + Dt, out _);
            var was = Quaternion.Inverse(p.rotation) * (hips - p.position);
            go = (q.position + q.rotation * was - hips) / Dt;
            go.y = 0f;
            vel.y = 0f;
            float fast = go.magnitude;
            if (fast < 2f || Vector3.Dot(go, vel) < .4f * fast * vel.magnitude) return false;
            var turn = q.rotation * Quaternion.Inverse(p.rotation);
            turn.ToAngleAxis(out float angle, out var axis);
            if (angle > 180f) angle -= 360f;
            float w = angle * Mathf.Deg2Rad / Dt * axis.y;
            go /= fast;
            // (a body on a wheel goes round the middle at w times its distance: out is away from there)
            outward = Mathf.Abs(w) > .1f ? -Vector3.Cross(Vector3.up, go) * Mathf.Sign(w) : Vector3.Cross(Vector3.up, go);
            return true;
        }

        // Thrown off a part that has it: as Flies, only that the part itself does not count at first.
        public bool FliesOff(Vector3 hips, Vector3 way, float v, float up, double t, BotEyes.Mover part, out Vector3 end)
        {
            let = part;
            letTill = t + .3;
            bool yes = Flies(hips, way, v, up, t, .35f, false, out end, out _, out _);
            let = null;
            letTill = double.NegativeInfinity;
            return yes;
        }

        // (-botRouteWhy: what may have put a body down there)
        public string Striker(Vector3 hips, double t)
        {
            var feet = hips - Vector3.up * Book.Stand;
            var a = AreaAt(hips);
            foreach (float s in new[] { 0f, -.1f, -.2f, .1f })
                foreach (float up in new[] { 0f, -.5f, .5f })
                {
                    var m = eyes.Meets(a.Near, feet + Vector3.up * up, t + s, .5f, BotEyes.BodyHeight, null);
                    if (m != null) return "part " + m.Type + " " + m.Name;
                    threatOf = "";
                    if (Threat(a.Threats, false, feet + Vector3.up * up, t + s)) return "danger " + threatOf;
                }
            return "? near: " + a.Near.Count + " parts, " + a.Threats.Count + " dangers" + (a.Threats.Count > 0 ? ", " + a.Threats[0].Type : "");
        }

        // (...and whether the piece it was on was to be clear there, as it was timed: "clear", else what is in its way)
        public string Planned(Clip c, int row, double t0)
        {
            var a = Ready(c);
            if (a.Plain) return "any time";
            return Look(c, a, Mathf.Max(0, row - 12), t0, 18, true) ? "clear" : Why;
        }

        // Seconds from t on, `most` at the most, that nothing comes over a place of the floor (hips).
        public float Quiet(Vector3 hips, double t, float most)
        {
            if (Fenced(hips, hips)) return 0f;
            var a = AreaAt(hips);
            if (a.Near.Count == 0 && a.Threats.Count == 0) return most;
            var feet = hips - Vector3.up * Book.Stand;
            for (float s = 0f; s < most; s += .15f) if (Struck(feet, t + s, .33f)) return s;
            return most;
        }

        // Where the floor round a place ends with a drop behind it: how far off (BrinkMost: nowhere near) and which way. A wall
        // or a rail is no brink, nor a step down of half a metre.
        public struct Brink { public float At; public Vector3 Way; }
        public const float BrinkMost = 2.4f;
        const float BrinkDrop = .8f;
        readonly Dictionary<long, Brink> brinks = new Dictionary<long, Brink>();

        public Brink BrinkAt(Vector3 hips)
        {
            long key = Key(hips, .4f, .5f);
            if (brinks.TryGetValue(key, out var b)) return b;
            b = new Brink { At = BrinkMost };
            float feet = hips.y - Book.Stand;
            for (int k = 0; k < 8; k++)
            {
                var way = Quaternion.AngleAxis(k * 45f, Vector3.up) * Vector3.forward;
                float y = feet;
                for (float m = .3f; m < b.At; m += .3f)
                {
                    var q = new Vector3(hips.x, y, hips.z) + way * m;
                    Spend(1);
                    if (eyes.StaticFloor(q, out float f) && f > y - BrinkDrop)
                    {
                        if (f > y + .5f) break;            // (a rail, a wall's top)
                        y = f;
                        continue;
                    }
                    if (!Walled(new Vector3(hips.x, y + Book.Stand, hips.z), way, m + .15f)) b = new Brink { At = Mathf.Max(.1f, m - .15f), Way = way };
                    break;
                }
            }
            if (brinks.Count > 40000) brinks.Clear();
            brinks[key] = b;
            return b;
        }

        // What a body would stand on there at this moment, the things that move as well as the still floor: from `up` over those feet to
        // `down` under them. BrinkAt knows the still floor only; a boat's side, a tray's rim, a drawer that is out it does not.
        static readonly RaycastHit[] under = new RaycastHit[16];
        bool FloorNow(Vector3 feet, float up, float down, out float y)
        {
            Spend(1);
            y = float.NegativeInfinity;
            int hits = Physics.RaycastNonAlloc(feet + Vector3.up * up, Vector3.down, under, up + down, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (under[i].normal.y > .5f && under[i].point.y > y && under[i].collider.GetComponentInParent<ChessFight.RagdollLab.RagdollPawn>() == null) y = under[i].point.y;
            return y > float.NegativeInfinity;
        }

        // The nearest edge as things stand now, within `most`: sixteen looks round, and the middle of those that see it equally near.
        public Brink EdgeNow(Vector3 hips, float most)
        {
            var b = new Brink { At = BrinkMost };
            var sum = Vector3.zero;
            for (int k = 0; k < 16; k++)
            {
                var way = Quaternion.AngleAxis(k * 22.5f, Vector3.up) * Vector3.forward;
                float y = hips.y - Book.Stand;
                for (float m = .2f; m <= most && m - .1f < b.At + .05f; m += .2f)
                {
                    if (FloorNow(new Vector3(hips.x, y, hips.z) + way * m, .55f, BrinkDrop, out float f))
                    {
                        if (f > y + .5f) break;                // (a rail, a wall's top)
                        y = f;
                        continue;
                    }
                    if (Walled(new Vector3(hips.x, y + Book.Stand, hips.z), way, m + .15f)) break;
                    if (m - .1f < b.At - .05f) sum = Vector3.zero;
                    sum += way;
                    b.At = m - .1f;
                    break;
                }
            }
            if (b.At < BrinkMost) b.Way = sum.sqrMagnitude > .01f ? sum.normalized : Vector3.forward;
            return b;
        }

        // How far it is that way to where the floor ends now (a drop of BrinkDrop at least), to a few centimetres; false: no such drop
        // within `most`, or something stands before it.
        public bool Rim(Vector3 hips, Vector3 way, float most, out float at)
        {
            at = most;
            float feet = hips.y - Book.Stand, y = feet, on = 0f;
            for (float m = .25f; m <= most; m += .25f)
            {
                if (FloorNow(new Vector3(hips.x, y, hips.z) + way * m, .55f, BrinkDrop, out float f))
                {
                    if (f > y + .5f) return false;
                    y = f;
                    on = m;
                    continue;
                }
                float off = m;
                for (int i = 0; i < 3; i++)
                {
                    float mid = (on + off) * .5f;
                    if (FloorNow(new Vector3(hips.x, y, hips.z) + way * mid, .55f, BrinkDrop, out f)) on = mid; else off = mid;
                }
                if (Walled(new Vector3(hips.x, y + Book.Stand, hips.z), way, m + .15f)) return false;
                at = (on + off) * .5f;
                return true;
            }
            return false;
        }

        // Something of the course itself stands in the way from a place, at a body's height.
        bool Walled(Vector3 hips, Vector3 way, float len)
        {
            Spend(1);
            int hits = Physics.RaycastNonAlloc(hips + Vector3.up * .2f, way, between, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++) if (Solid(between[i])) return true;
            return false;
        }

        static bool Solid(in RaycastHit hit) => hit.rigidbody == null && hit.collider.GetComponentInParent<ChessFight.RagdollLab.RagdollPawn>() == null;

        // A straight lane from a place on, gone along at `speed` from t on: floor all the way, nowhere more than `level` over or
        // under where it begins, `aside` metres of it (or a wall) on either hand, nothing solid in it and nothing coming over.
        public string LaneWhy = "";

        public bool Lane(Vector3 hips, Vector3 way, float len, double t, float speed, float aside, float level)
        {
            LaneWhy = "fence";
            if (Fenced(hips, hips + way * len)) return false;
            var side = Vector3.Cross(Vector3.up, way);
            float y0 = hips.y - Book.Stand, y = y0;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / .4f));
            for (int i = 1; i <= n; i++)
            {
                float m = len * i / n;
                var q = new Vector3(hips.x, y, hips.z) + way * m;
                Spend(1);
                LaneWhy = "floor";
                if (!eyes.StaticFloor(q, out float f) || Mathf.Abs(f - y) > (level > .5f ? .42f : .3f) || Mathf.Abs(f - y0) > level) return false;
                y = q.y = f;
                for (int s = -1; s <= 1 && aside > 0f; s += 2)
                {
                    var p = q + side * (aside * s);
                    Spend(1);
                    if (eyes.StaticFloor(p, out float g) && g > f - .6f) continue;
                    LaneWhy = "side";
                    if (!Walled(q + Vector3.up * Book.Stand, side * s, aside + .1f)) return false;
                }
                LaneWhy = "danger";
                if (Struck(q, t + m / speed, BotEyes.RouteRadius)) return false;
            }
            LaneWhy = "wall";
            // (stairs: along them)
            var low = new Vector3(hips.x, y0 + .5f, hips.z);
            var on = way * len + Vector3.up * (y - y0);
            float far = on.magnitude;
            Spend(2);
            int hits = Physics.CapsuleCastNonAlloc(low, low + Vector3.up * .4f, .2f, on / far, between, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++) if (Solid(between[i])) return false;
            return true;
        }

        // From one place of the floor to another on foot, setting off at t: floor all the way with room beside it, and nothing
        // coming over while it goes and `after` seconds on.
        public bool Clear(Vector3 from, Vector3 to, double t, float speed, float after)
        {
            if (!Walk(from, to)) return false;
            var d = to - from;
            float len = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / .6f));
            for (int i = 0; i <= n; i++)
            {
                var q = from + d * (i / (float)n) - Vector3.up * Book.Stand;
                double at = t + len * i / n / speed;
                if (Struck(q, at, .33f) || after > .1f && Struck(q, at + after * .5f, .33f) || after > .1f && Struck(q, at + after, .33f)) return false;
            }
            return true;
        }

        // A jump or a dive of a piece that nothing asks for: the floor goes on under it all the way to where it comes down, and
        // nothing moves there. People make them for the speed, and for the fun of it.
        readonly Dictionary<long, bool> needless = new Dictionary<long, bool>();

        public bool Needless(Clip c, int act)
        {
            long key = ((long)c.Index << 16) | (uint)act;
            if (needless.TryGetValue(key, out bool yes)) return yes;
            var x = c.Acts[act];
            int from = act;
            if (x.What == Do.AirDive) while (from > 0 && c.Acts[from].What == Do.AirDive) from--;
            var a = c.Acts[from];
            yes = Plain(c) && (a.What == Do.Jump || a.What == Do.Dive) && !a.Climbs && !a.Hung && !x.Climbs && !x.Hung && x.Land < c.R.Length && a.Row < x.Land
                  && c.R[a.Row].Kind == On.Ground && c.R[x.Land].Kind == On.Ground && Walk(Origin + c.R[a.Row].P, Origin + c.R[x.Land].P);
            needless[key] = yes;
            return yes;
        }

        // A leap of a piece that a body thrown flat may go over all the same, if the flight is looked at (Flies): off the course's own
        // floor and down on it again, with no wall, rope or part that moves in it.
        public bool Flown(Clip c, int act)
        {
            var a = c.Acts[act];
            if (a.Climbs || a.Hung || a.What == Do.Climb || a.What == Do.Thrown || a.Land >= c.R.Length || c.R[a.Land].Kind != On.Ground) return false;
            int from = a.Row;
            while (from > 0 && !c.R[from].Stands) from--;
            if (c.R[from].Kind != On.Ground) return false;
            var r = RideAfter(c, a.Row);
            return r == null || r.On > a.Land;
        }

        // Thrown flat from there at t, `v` m/s along `way` and `up` m/s upwards: where it will be on its feet again (the hips) and
        // after how long, and whether it went over a gap or down from an edge. False: it runs into something, or does not come down
        // on floor with room beside it and clear of the edge. (off the bots' own dives of 12-24: they lie .2 over the floor, slide
        // .27 s' worth of the speed they were thrown at, and are up .42 s after they came down)
        const float FlyStep = .05f, Lies = .2f, SlideOf = .27f, UpAfter = .42f, EdgeRoom = .7f;

        public bool Flies(Vector3 hips, Vector3 way, float v, float up, double t, float aside, bool gaps, out Vector3 end, out float secs, out bool crossed)
        {
            end = hips;
            secs = 0f;
            crossed = false;
            var p = hips;
            var from = hips;
            float feet = hips.y - Book.Stand, flown = 0f, fall = up, under = 0f, begun = 0f;   // (begun: how far on the floor began that is under it now)
            bool any = false;
            for (int i = 1; ; i++)
            {
                LaneWhy = "falls";
                if (i > 36 || p.y < hips.y - 3f) return false;
                fall -= (fall > 0f ? WayMap.GR : WayMap.GF) * FlyStep;
                p += way * (v * FlyStep) + Vector3.up * (fall * FlyStep);
                flown += v * FlyStep;
                secs += FlyStep;
                Spend(1);
                bool floor = eyes.StaticFloor(new Vector3(p.x, feet, p.z), out float f);
                if (!floor) { any = false; crossed = true; }
                else
                {
                    if (i > 1 && (!any || Mathf.Abs(f - under) > .45f)) { begun = flown; if (any && f < under - .6f) crossed = true; }
                    any = true;
                    under = f;
                }
                bool down = floor && fall < 0f && p.y - Lies <= f;
                if (i % 3 == 0 || down)
                {
                    var d = p - from;
                    float len = d.magnitude;
                    Spend(2);
                    int hits = Physics.SphereCastNonAlloc(from + Vector3.up * .06f, .2f, d / len, between, len + .25f, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < hits; k++)
                    {
                        if (!Solid(between[k]) || between[k].normal.y >= .6f && (down || between[k].distance >= len - .1f)) continue;
                        // (a stair's edge: that is where it comes down. The edge of a gap's far side only with the body over it: thrown from
                        // the floor at a ledge half a metre up it hung below that and fell, 27 of 90, one bot seventeen times, 12-25)
                        var h = between[k].point;
                        if (fall < 0f && eyes.StaticFloor(new Vector3(h.x, feet, h.z) + way * .2f, out float g) && g > h.y - .05f && g < h.y + .3f && (any ? Mathf.Abs(g - under) < .5f : p.y - Lies > g - .12f)) { down = true; f = g; continue; }
                        LaneWhy = "wall";
                        return false;
                    }
                    LaneWhy = "danger";
                    if (Struck(p - Vector3.up * .3f, t + secs, BotEyes.RouteRadius)) return false;
                    from = p;
                }
                if (!down) continue;
                p.y = f + Book.Stand;
                break;
            }
            LaneWhy = "gap";
            if (crossed && !gaps) return false;
            LaneWhy = "edge";
            if (crossed && flown - begun < EdgeRoom) return false;
            float slide = v * SlideOf;
            if (!Lane(p, way, slide + .5f, t + secs, Mathf.Max(2f, v * .55f), aside, 1.4f)) return false;
            end = p + way * slide;
            if (eyes.StaticFloor(end - Vector3.up * Book.Stand, out float y)) end.y = y + Book.Stand;
            secs += UpAfter;
            LaneWhy = "danger";
            return Quiet(end, t + secs - .2, .7f) > .5f;
        }

        // The floor under a place, as hips over it (false: none within reach).
        public bool Under(Vector3 hips, out Vector3 at)
        {
            at = hips;
            if (!eyes.StaticFloor(hips - Vector3.up * Book.Stand, out float y)) return false;
            at.y = y + Book.Stand;
            return true;
        }
    }
}
