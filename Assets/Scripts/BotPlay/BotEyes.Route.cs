using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What the prepared routes (RoutePilot, R1152) ask the eyes: what a body stands on at a time, whether a moving part meets
    // it, how long a spot stays clear.
    public sealed partial class BotEyes
    {
        // The body a route is checked with: a little slimmer than the pawn's skirt, so that a way a person took is not shut
        // by the width of a finger; lying (a dive) it is low.
        public const float RouteRadius = .27f, RouteLift = .12f, DiveHeight = .6f;

        public enum Ground { None, Still, Mover }

        // What feet at `feet` stand on at time t: the solid top nearest their height, within `within` of it. Of the course
        // itself, or a mover's (`on`).
        public Ground Under(List<Mover> near, Vector3 feet, double t, float within, out Mover on, out float y)
        {
            on = null;
            y = 0f;
            var got = Ground.None;
            float best = within;
            if (SolidFloor(feet.x, feet.z, feet.y + within, feet.y - within, out float s, out _, out _))
            {
                got = Ground.Still;
                y = s;
                best = Mathf.Abs(s - feet.y);
            }
            for (int i = 0; i < near.Count; i++)
            {
                var m = near[i];
                var sw = m.Swept;
                if (feet.x < sw.min.x - .3f || feet.x > sw.max.x + .3f || feet.z < sw.min.z - .3f || feet.z > sw.max.z + .3f
                    || sw.max.y < feet.y - within || sw.min.y > feet.y + within) continue;
                var pose = PoseAt(m, t, out float unc);
                if (unc > .3f) continue;
                for (int k = 0; k < m.Shapes.Length; k++)
                {
                    if (!TopAt(m.Shapes[k], pose, feet.x, feet.z, .12f, out float top)) continue;
                    float d = Mathf.Abs(top - feet.y);
                    // (a mover's top as near as the floor's: the mover - it lies on it)
                    if (d > best + (got == Ground.Still ? .03f : 0f)) continue;
                    best = d;
                    y = top;
                    on = m;
                    got = Ground.Mover;
                }
            }
            return got;
        }

        // The war room's carriage (LibraryShuttleDriver): where it is at any time is known, so it is stood on and jumped to as
        // the other platforms are. Only with prepared ways on (RouteBook.Rides): the way planner's maps stay as they were.
        void Shuttles(HashSet<int> taken)
        {
            foreach (var d in round.GetComponentsInChildren<LibraryShuttleDriver>(true))
            {
                if (d == null || d.Carriage == null || !d.CarriageAt(0.0, out _)) continue;
                var body = d.Carriage.GetComponentInParent<Rigidbody>(true);
                var m = NewMover(Kind.Shuttle, d.Carriage, body, null, "LibraryShuttle");
                m.Shuttle = d;
                if (m.Shapes.Length == 0) continue;
                // (its deck, "Conveyor collision", is a body of its own that rides it)
                foreach (var rb in d.Carriage.GetComponentsInChildren<Rigidbody>(true)) taken.Add(rb.GetInstanceID());
                if (body != null) taken.Add(body.GetInstanceID());
                Activate(m);
            }
        }

        // The boxes the movers of a section keep to from one time to another (the annotator: a whole visit's).
        public void Widen(int section, double from, double to)
        {
            foreach (var m in Movers)
                if (m.Section == section && m.Exact && m.Present && m.Shapes.Length > 0)
                    for (double t = from; t <= to; t += .25) Grow(m, Exact(m, t));
        }

        // The first mover that meets a body with its feet at `feet` at time t (`skip`: what it stands on).
        public Mover Meets(List<Mover> near, Vector3 feet, double t, float r, float height, Mover skip) =>
            Overlap(near, feet, t, r, height, RouteLift, skip, out _);

        // Seconds from t until a mover first meets a body standing at `feet`, looked at every 0.1 s up to `look`.
        public float ClearFor(List<Mover> near, Vector3 feet, double t, float look, float r)
        {
            bool any = false;
            for (int i = 0; i < near.Count && !any; i++)
            {
                var sw = near[i].Swept;
                any = !(feet.x + r + .5f < sw.min.x || feet.x - r - .5f > sw.max.x || feet.z + r + .5f < sw.min.z || feet.z - r - .5f > sw.max.z
                        || feet.y + BodyHeight < sw.min.y || feet.y + RouteLift > sw.max.y);
            }
            if (!any) return look;
            for (float s = 0f; s < look; s += .1f) if (Meets(near, feet, t + s, r, BodyHeight, null) != null) return s;
            return look;
        }

        // A mover's place in its section, the same in every match: names from the section's root down, each with its number
        // among its siblings of that name.
        public string PathOf(Mover m)
        {
            if (m.Section < 0 || m.Section >= round.Sections.Count || m.Root == null) return m.Name;
            var top = round.Sections[m.Section].transform;
            var s = "";
            for (var t = m.Root; t != null && t != top; t = t.parent)
            {
                int n = 0;
                if (t.parent != null)
                    for (int i = 0; i < t.GetSiblingIndex(); i++) if (t.parent.GetChild(i).name == t.name) n++;
                s = "/" + t.name + (n > 0 ? "#" + n : "") + s;
            }
            return s.Length > 0 ? s.Substring(1) : m.Name;
        }
    }
}
