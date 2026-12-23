using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What the way planner (Tools/BotPlay/PLANNER_SPEC.md) asks the eyes: the course's own floor at an exact spot, what a pawn
    // stands on, a mover's own colliders, whether a body in the air meets a mover.
    public sealed partial class BotEyes
    {
        // The pawn's body: 1.02 m tall, its skirt 0.3 m round the hips.
        public const float BodyHeight = 1.02f;

        // The first solid top of the course under (x, z) from `top` down to `bottom` (pawns, triggers and movers passed), its
        // normal's y and its collider. False: none, or water or a kill volume is met first.
        public bool SolidFloor(float x, float z, float top, float bottom, out float y, out float flat, out Collider by)
        {
            y = flat = 0f;
            by = null;
            int n = Physics.RaycastNonAlloc(new Vector3(x, top, z), Vector3.down, hits, top - bottom, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            byte kind = 0;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= best || h.collider == null) continue;
                int id = h.collider.GetInstanceID();
                if (byCollider.ContainsKey(id)) continue;
                byte k = KindOf(h.collider, id);
                if (k == 1 || k == 3) continue;
                best = h.distance;
                kind = k;
                y = h.point.y;
                flat = h.normal.y;
                by = h.collider;
            }
            return best < float.MaxValue && kind == 0;
        }

        // What a pawn stands on: the first solid under its hips (a mover's: `on`).
        public bool StandsOn(Vector3 hips, float depth, out float y, out Mover on, out Collider by)
        {
            y = 0f;
            on = null;
            by = null;
            int n = Physics.RaycastNonAlloc(hips, Vector3.down, hits, depth, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= best || h.collider == null) continue;
                int id = h.collider.GetInstanceID();
                byCollider.TryGetValue(id, out var m);
                if (m == null && KindOf(h.collider, id) != 0) continue;
                best = h.distance;
                y = h.point.y;
                on = m;
                by = h.collider;
            }
            return best < float.MaxValue;
        }

        // No room for a standing body on the course's own solids, at the exact spot (Roomless keeps 0.2 m cells).
        public bool RoomlessAt(Vector3 feet)
        {
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (RoomLift + RoomRadius), feet + Vector3.up * (RoomHeight - RoomRadius), RoomRadius,
                                                   roomHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = roomHits[i];
                if (c == null) continue;
                int id = c.GetInstanceID();
                if (byCollider.ContainsKey(id) || KindOf(c, id) != 0) continue;
                return true;
            }
            return false;
        }

        // Something solid of the course itself (no mover, no pawn, no trigger).
        public bool CourseSolid(Collider c)
        {
            int id = c.GetInstanceID();
            return !byCollider.ContainsKey(id) && KindOf(c, id) == 0;
        }

        // A mover's solid colliders (as ReadShapes takes them).
        public void CollidersOf(Mover m, List<Collider> into)
        {
            into.Clear();
            if (m.Single != null) { into.Add(m.Single); return; }
            if (m.Root == null) return;
            foreach (var c in m.Root.GetComponentsInChildren<Collider>(true))
                if (c != null && !c.isTrigger && c.GetComponentInParent<Rigidbody>(true) == m.Body) into.Add(c);
        }

        // The mover's pose at t, not through the cache (the timetable looks 50 s ahead, the cache holds 25).
        public Pose PoseFar(Mover m, double t, out float unc)
        {
            unc = 0f;
            if (m.Exact && ObstacleClock.Now >= m.UntrustedUntil) return Exact(m, t);
            return Watched(m, t, out unc, out _);
        }

        // Where its root is in the physics scene now (what a ray hits).
        public static Pose PhysicsPose(Mover m) =>
            m.Body != null ? new Pose(m.Body.position, m.Body.rotation) : new Pose(m.Root.position, m.Root.rotation);

        // A body with its feet at `feet` (looked at from `lift` over them up) touches a mover other than the two it goes between.
        public static long MeetPoses;

        // The body (a..b, radius rad) is beyond every shape of the mover: further from its root than the furthest of them
        // reaches (a shape's centre is |C| from the root in any pose), with 1 cm to spare - so none of Touch's own bounding
        // spheres would let it through. One test for a crate's six (lag_c9, 12-18: a flight's poses cost 0.4 us each, nearly
        // all of it the shapes of crates far off).
        static bool Beyond(Mover m, Pose pose, Vector3 a, Vector3 b, float rad)
        {
            if (m.BoundOf != m.Shapes)
            {
                float far = 0f;
                for (int k = 0; k < m.Shapes.Length; k++) far = Mathf.Max(far, m.Shapes[k].C.magnitude + m.Shapes[k].Bound);
                m.ShapeReach = far;
                m.BoundOf = m.Shapes;
            }
            float reach = m.ShapeReach + rad + .01f;
            return (OnSegment(a, b, pose.position) - pose.position).sqrMagnitude > reach * reach;
        }

        // MeetsMover for many feet near one place at one time (WayMap.StepSpots: every spot of a deck at a step): a mover's pose and its
        // shapes worked out once, not once for each of them, and what none of them is in reach of left out at once. The same answers
        // (R1149: 왕실 금고실's 98 movers were posed 1,900 times a step, 6 of the 14 ms a step of its map takes a slow PC).
        struct Close
        {
            public Vector3 Min, Max;       // the box the mover keeps to
            public float Wide;             // how much further out it can still touch
            public int From, To;           // its shapes, in closeShapes
        }

        Close[] close = new Close[32];
        Prepared[] closeShapes = new Prepared[64];
        int closeN;
        float closeLift;

        // Every feet asked about next (MeetsClose) is within `reach` of `at`.
        public void CloseTo(List<Mover> near, Vector3 at, float reach, double t, float r, float lift, Mover skip)
        {
            closeN = 0;
            closeLift = lift;
            int shapes = 0;
            for (int i = 0; i < near.Count; i++)
            {
                var m = near[i];
                if (m == skip) continue;
                float rr = r + Mathf.Min(.3f, m.MaxSpeed * .025f), wide = rr + reach;
                Vector3 min = m.Swept.min, max = m.Swept.max;
                if (at.x < min.x - wide || at.x > max.x + wide || at.z < min.z - wide || at.z > max.z + wide
                    || at.y + BodyHeight < min.y - wide || at.y > max.y + wide) continue;
                var pose = PoseFar(m, t, out float unc);
                MeetPoses++;
                float rad = rr + Mathf.Min(unc, .5f), mid = (lift + BodyHeight) * .5f;
                Vector3 a = at + Vector3.up * Mathf.Min(lift + rad, mid), b = at + Vector3.up * Mathf.Max(BodyHeight - rad, mid);
                if (Beyond(m, pose, a, b, rad + reach)) continue;
                int from = shapes;
                for (int k = 0; k < m.Shapes.Length; k++)
                {
                    var p = Prepare(m.Shapes[k], pose, rad);
                    float far = p.Reach + reach;
                    if ((OnSegment(a, b, p.C) - p.C).sqrMagnitude > far * far) continue;
                    if (shapes == closeShapes.Length) Array.Resize(ref closeShapes, shapes * 2);
                    closeShapes[shapes++] = p;
                }
                if (shapes == from) continue;
                if (closeN == close.Length) Array.Resize(ref close, closeN * 2);
                close[closeN++] = new Close { Min = min, Max = max, Wide = rr, From = from, To = shapes };
            }
        }

        public bool MeetsClose(Vector3 feet)
        {
            for (int i = 0; i < closeN; i++)
            {
                ref var c = ref close[i];
                if (feet.x < c.Min.x - c.Wide || feet.x > c.Max.x + c.Wide || feet.z < c.Min.z - c.Wide || feet.z > c.Max.z + c.Wide
                    || feet.y + BodyHeight < c.Min.y - c.Wide || feet.y > c.Max.y + c.Wide) continue;
                for (int k = c.From; k < c.To; k++)
                    if (Touches(closeShapes[k], feet, closeLift)) return true;
            }
            return false;
        }

        // MeetsMover with each mover's pose at the eyes' 0.05 s step nearest t, from the pose cache (Cached): the flights
        // WayMap keeps against the exact movers are asked on those steps, and the cache holds them for every flight and bot.
        public bool MeetsMoverStep(List<Mover> near, Vector3 feet, double t, float r, float lift)
        {
            long q = (long)Math.Round(t / Quantum);
            for (int i = 0; i < near.Count; i++)
            {
                var m = near[i];
                float rr = r + Mathf.Min(.3f, m.MaxSpeed * .025f);
                var sw = m.Swept;
                if (feet.x < sw.min.x - rr || feet.x > sw.max.x + rr || feet.z < sw.min.z - rr || feet.z > sw.max.z + rr
                    || feet.y + BodyHeight < sw.min.y - rr || feet.y > sw.max.y + rr) continue;
                var pose = Cached(m, q, out float unc);
                MeetPoses++;
                float rad = rr + Mathf.Min(unc, .5f);
                float mid = (lift + BodyHeight) * .5f;
                Vector3 a = feet + Vector3.up * Mathf.Min(lift + rad, mid), b = feet + Vector3.up * Mathf.Max(BodyHeight - rad, mid);
                if (Beyond(m, pose, a, b, rad)) continue;
                for (int k = 0; k < m.Shapes.Length; k++)
                    if (Touch(m.Shapes[k], pose, a, b, rad)) return true;
            }
            return false;
        }

        public bool MeetsMover(List<Mover> near, Vector3 feet, double t, float r, float lift, Mover skipA, Mover skipB)
        {
            for (int i = 0; i < near.Count; i++)
            {
                var m = near[i];
                if (m == skipA || m == skipB) continue;
                float rr = r + Mathf.Min(.3f, m.MaxSpeed * .025f);
                var sw = m.Swept;
                if (feet.x < sw.min.x - rr || feet.x > sw.max.x + rr || feet.z < sw.min.z - rr || feet.z > sw.max.z + rr
                    || feet.y + BodyHeight < sw.min.y - rr || feet.y > sw.max.y + rr) continue;
                var pose = PoseFar(m, t, out float unc);
                MeetPoses++;
                float rad = rr + Mathf.Min(unc, .5f);
                float mid = (lift + BodyHeight) * .5f;
                Vector3 a = feet + Vector3.up * Mathf.Min(lift + rad, mid), b = feet + Vector3.up * Mathf.Max(BodyHeight - rad, mid);
                if (Beyond(m, pose, a, b, rad)) continue;
                for (int k = 0; k < m.Shapes.Length; k++)
                    if (Touch(m.Shapes[k], pose, a, b, rad)) return true;
            }
            return false;
        }

        // Touches for many feet against one shape in one pose (WayMap.MarkShape): the shape's centre, its inverse turn and its
        // top worked out once; and for a box two answers known before the slow search along the body (SegBoxDistSq's 27 box
        // distances): a body whose segment, boxed and widened by r, misses the box does not touch it, and one with an end
        // within r of it does. The same answers as Touches (lag_c2, 12-18: a roaming carriage's leg took 0.4 s to lay).
        public struct Prepared
        {
            public Shape S;
            public Vector3 C;
            public Quaternion Inv;
            public float R, Reach, Top;
        }

        public static Prepared Prepare(in Shape s, Pose pose, float r) => new Prepared
        {
            S = s, C = pose.position + pose.rotation * s.C, Inv = Quaternion.Inverse(pose.rotation * s.R), R = r, Reach = s.Bound + r,
            Top = Top(s, pose)
        };

        public static bool Touches(in Prepared p, Vector3 feet, float lift)
        {
            float r = p.R, mid = (lift + BodyHeight) * .5f;
            Vector3 a = feet + Vector3.up * Mathf.Min(lift + r, mid), b = feet + Vector3.up * Mathf.Max(BodyHeight - r, mid);
            Vector3 near = OnSegment(a, b, p.C);
            if ((near - p.C).sqrMagnitude > p.Reach * p.Reach) return false;
            Vector3 la = p.Inv * (a - p.C), lb = p.Inv * (b - p.C);
            switch (p.S.Type)
            {
                case 0:
                {
                    Vector3 h = p.S.H;
                    float m = r + 1e-4f;   // (a hair over r: no float rounding can make it differ from SegBoxDistSq)
                    if (Mathf.Min(la.x, lb.x) > h.x + m || Mathf.Max(la.x, lb.x) < -h.x - m
                        || Mathf.Min(la.y, lb.y) > h.y + m || Mathf.Max(la.y, lb.y) < -h.y - m
                        || Mathf.Min(la.z, lb.z) > h.z + m || Mathf.Max(la.z, lb.z) < -h.z - m) return false;
                    float rr = r * r;
                    if (BoxDistSq(la, h) <= rr || BoxDistSq(lb, h) <= rr) return true;
                    return SegBoxDistSq(la, lb, h) <= rr;
                }
                case 1:
                {
                    float rr = r + p.S.H.x;
                    return OnSegment(la, lb, Vector3.zero).sqrMagnitude <= rr * rr;
                }
                case 3: return SegCylDistSq(la, lb, p.S.H.x, p.S.H.y) <= r * r;
                default:
                {
                    float rr = r + p.S.H.x;
                    return SegSegDistSq(la, lb, new Vector3(0f, -p.S.H.y, 0f), new Vector3(0f, p.S.H.y, 0f)) <= rr * rr;
                }
            }
        }

        // A standing body at `feet` (from `lift` over them up) touches this shape of a mover in this pose, and that shape's top.
        public static bool Touches(in Shape s, Pose pose, Vector3 feet, float r, float lift, out float top)
        {
            top = 0f;
            float mid = (lift + BodyHeight) * .5f;
            Vector3 a = feet + Vector3.up * Mathf.Min(lift + r, mid), b = feet + Vector3.up * Mathf.Max(BodyHeight - r, mid);
            if (!Touch(s, pose, a, b, r)) return false;
            top = Top(s, pose);
            return true;
        }

        // A shape's box in the world, in this pose.
        public static Bounds ShapeBox(in Shape s, Pose pose)
        {
            var turned = s;
            turned.C = Vector3.zero;
            turned.R = pose.rotation * s.R;
            LocalBox(turned, out var lo, out var hi);
            return new Bounds(pose.position + pose.rotation * s.C, hi - lo);
        }

        // The movers of a section that can be stood on or run into.
        public void InSection(int section, List<Mover> into)
        {
            into.Clear();
            foreach (var m in Movers)
                if (m.Section == section && !m.Dead && m.Shapes.Length > 0 && m.Root != null) into.Add(m);
        }
    }
}
