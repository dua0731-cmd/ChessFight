using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What the bots ask the eyes (EYES_SPEC.md "Queries"): which movers are near, whether a standing pawn's capsule touches
    // one at a time, the floor under a point at a time, whether a point lies where a mover ever goes, and where a point on a
    // mover is carried. The course's own floor comes from a downward ray (cached on a 0.2 m grid) that passes pawns, triggers
    // and every mover's colliders; a water zone or a kill volume met first is no floor.
    public sealed partial class BotEyes
    {
        public const float FloorUp = 1f, FloorDepth = 3.5f;
        const float Cell = .2f, Band = .25f;

        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly Dictionary<long, float> floorCache = new Dictionary<long, float>();
        readonly Dictionary<int, byte> colliderKind = new Dictionary<int, byte>();   // 0 solid, 1 pawn, 2 water/kill, 3 other trigger

        // The movers whose swept box is within `radius` of a point (on, present, with a shape).
        public void Near(Vector3 at, float radius, List<Mover> into)
        {
            into.Clear();
            float r2 = radius * radius;
            foreach (var m in Movers)
                if (!m.Dead && m.Present && m.HasSwept && m.Shapes.Length > 0 && m.Swept.SqrDistance(at) <= r2) into.Add(m);
        }

        // The first mover of `near` (not `skip`) that a standing pawn's capsule touches at time t - feet at `feet`, radius r
        // (its margin in), from feet + lift to feet + height - and that mover's highest point there.
        public Mover Overlap(List<Mover> near, Vector3 feet, double t, float r, float height, float lift, Mover skip, out float top)
        {
            top = 0f;
            double now = ObstacleClock.Now;
            for (int i = 0; i < near.Count; i++)
            {
                var m = near[i];
                if (m == skip) continue;
                // (between two 0.05 s looks its fastest point moves this far: half of it on the radius)
                float rr = r + Mathf.Min(.5f, m.MaxSpeed * .025f);
                bool sure = m.Exact && now >= m.UntrustedUntil;
                float pad = rr + (sure ? 0f : 3f);
                var sw = m.Swept;
                if (feet.x < sw.min.x - pad || feet.x > sw.max.x + pad || feet.z < sw.min.z - pad || feet.z > sw.max.z + pad
                    || feet.y + height < sw.min.y - pad || feet.y + lift > sw.max.y + pad) continue;
                var pose = PoseAt(m, t, out float unc);
                float rad = rr + unc;
                float mid = (lift + height) * .5f;
                Vector3 a = feet + Vector3.up * Mathf.Min(lift + rad, mid), b = feet + Vector3.up * Mathf.Max(height - rad, mid);
                bool hit = false;
                float best = float.MinValue;
                for (int k = 0; k < m.Shapes.Length; k++)
                {
                    if (!Touch(m.Shapes[k], pose, a, b, rad)) continue;
                    hit = true;
                    best = Mathf.Max(best, Top(m.Shapes[k], pose));
                }
                if (hit) { top = best; return m; }
            }
            return null;
        }

        // The highest floor under p (p at feet height) at time t, from p.y + 1 down to p.y - 3.5: the course's own, or a
        // mover's top (`on`: that mover, else null). A watched mover is stood on only where it is known to 0.3 m.
        public bool FloorAt(List<Mover> near, Vector3 p, double t, out float y, out Mover on)
        {
            on = null;
            bool found = StaticFloor(p, out y);
            float lo = p.y - FloorDepth, hi = p.y + FloorUp;
            for (int i = 0; i < near.Count; i++)
            {
                var m = near[i];
                var sw = m.Swept;
                if (p.x < sw.min.x - .3f || p.x > sw.max.x + .3f || p.z < sw.min.z - .3f || p.z > sw.max.z + .3f || sw.max.y < lo || sw.min.y > hi)
                    continue;
                var pose = PoseAt(m, t, out float unc);
                if (unc > .3f) continue;
                for (int k = 0; k < m.Shapes.Length; k++)
                {
                    if (!TopAt(m.Shapes[k], pose, p.x, p.z, .1f, out float top) || top < lo || top > hi) continue;
                    if (!found || top > y) { y = top; on = m; found = true; }
                }
            }
            return found;
        }

        // The course's own floor under p (pawns, triggers and movers passed; water or a kill volume first: none).
        public bool StaticFloor(Vector3 p, out float y)
        {
            int ix = Mathf.FloorToInt(p.x / Cell), iz = Mathf.FloorToInt(p.z / Cell), iy = Mathf.FloorToInt((p.y + FloorUp) / Band);
            long key = ((long)(ix & 0x1FFFFF) << 42) | ((long)(iz & 0x1FFFFF) << 21) | (long)(iy & 0x1FFFFF);
            if (!floorCache.TryGetValue(key, out y))
            {
                var from = new Vector3((ix + .5f) * Cell, (iy + 1) * Band, (iz + .5f) * Cell);
                y = Cast(from, Band + FloorUp + FloorDepth, iy * Band);
                if (floorCache.Count > 500000) floorCache.Clear();
                floorCache[key] = y;
            }
            if (float.IsNaN(y)) return false;
            return y >= p.y - FloorDepth && y <= p.y + FloorUp;
        }

        // The first solid top going down that lies at or under `top` (iy * Band: at most FloorUp over any point of the band;
        // a beam or a table top over that is passed), or NaN: none, or water or a kill volume met first.
        float Cast(Vector3 from, float depth, float top)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, depth, ~0, QueryTriggerInteraction.Collide);
            for (int i = 1; i < n; i++)
            {
                var h = hits[i];
                int j = i - 1;
                while (j >= 0 && hits[j].distance > h.distance) { hits[j + 1] = hits[j]; j--; }
                hits[j + 1] = h;
            }
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null) continue;
                int id = c.GetInstanceID();
                if (byCollider.ContainsKey(id)) continue;
                byte k = KindOf(c, id);
                if (k == 1 || k == 3 || hits[i].point.y > top) continue;
                if (k == 2) return float.NaN;
                return hits[i].point.y;
            }
            return float.NaN;
        }

        // No room there for a standing pawn's body (a wall, a prop, a low beam): the course's own solids only - pawns, triggers
        // and movers are passed - looked at once for each 0.2 m cell and height.
        public const float RoomRadius = .24f, RoomHeight = 1.02f, RoomLift = .4f;
        readonly Collider[] roomHits = new Collider[32];
        readonly Dictionary<long, bool> roomCache = new Dictionary<long, bool>();

        public bool Roomless(Vector3 feet)
        {
            int ix = Mathf.FloorToInt(feet.x / Cell), iz = Mathf.FloorToInt(feet.z / Cell), iy = Mathf.FloorToInt(feet.y / .2f);
            long key = ((long)(ix & 0x1FFFFF) << 42) | ((long)(iz & 0x1FFFFF) << 21) | (long)(iy & 0x1FFFFF);
            if (roomCache.TryGetValue(key, out bool shut)) return shut;
            var at = new Vector3((ix + .5f) * Cell, feet.y, (iz + .5f) * Cell);
            int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * (RoomLift + RoomRadius), at + Vector3.up * (RoomHeight - RoomRadius), RoomRadius,
                                                   roomHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = roomHits[i];
                if (c == null) continue;
                int id = c.GetInstanceID();
                if (byCollider.ContainsKey(id) || KindOf(c, id) != 0) continue;
                shut = true;
                break;
            }
            if (roomCache.Count > 500000) roomCache.Clear();
            roomCache[key] = shut;
            return shut;
        }

        byte KindOf(Collider c, int id)
        {
            if (colliderKind.TryGetValue(id, out byte k)) return k;
            if (c.GetComponentInParent<RagdollPawn>() != null || c.GetComponentInParent<CourseEagleBird>() != null) k = 1;
            else if (c.isTrigger) k = (byte)(c.GetComponent<WaterZone>() != null || c.GetComponent<KillVolume>() != null ? 2 : 3);
            else k = 0;
            colliderKind[id] = k;
            return k;
        }

        // Inside where some mover of `near` (not `skip`) ever goes (its swept box, padded by r; one wholly under the
        // feet does not count): the danger zone.
        public bool InZone(List<Mover> near, Vector3 feet, float r, float height, Mover skip, out Mover by)
        {
            by = null;
            for (int i = 0; i < near.Count; i++)
            {
                var m = near[i];
                if (m == skip) continue;
                var sw = m.Swept;
                if (feet.x + r < sw.min.x || feet.x - r > sw.max.x || feet.z + r < sw.min.z || feet.z - r > sw.max.z
                    || feet.y + height < sw.min.y || feet.y + .15f > sw.max.y) continue;
                by = m;
                return true;
            }
            return false;
        }

        // One of the movers' own colliders (the steering's lip probe leaves them to the plans).
        public bool IsMover(Collider c) => c != null && byCollider.ContainsKey(c.GetInstanceID());

        // Feet in water or a kill volume (where a ride ends: a boat sinking at its tunnel).
        public bool Hazard(Vector3 feet)
        {
            var p = feet + Vector3.up * .1f;
            for (int i = 0; i < hazards.Count; i++) if (hazards[i].Contains(p)) return true;
            return false;
        }

        // Where a point on the mover at t0 is at t1.
        public Vector3 Carry(Mover m, Vector3 p, double t0, double t1)
        {
            var a = PoseAt(m, t0, out _);
            var b = PoseAt(m, t1, out _);
            return b.position + b.rotation * (Quaternion.Inverse(a.rotation) * (p - a.position));
        }

        // ------------------------------------------------------------------ shapes

        static bool Touch(in Shape s, Pose pose, Vector3 a, Vector3 b, float r)
        {
            Vector3 c = pose.position + pose.rotation * s.C;
            Vector3 near = OnSegment(a, b, c);
            float reach = s.Bound + r;
            if ((near - c).sqrMagnitude > reach * reach) return false;
            var inv = Quaternion.Inverse(pose.rotation * s.R);
            Vector3 la = inv * (a - c), lb = inv * (b - c);
            switch (s.Type)
            {
                case 0:
                {
                    // (R1149: the two answers known before the slow search along the body, as in Touches of a prepared shape,
                    // BotEyes.Way.cs: the same ones)
                    Vector3 h = s.H;
                    float m = r + 1e-4f;
                    if (Mathf.Min(la.x, lb.x) > h.x + m || Mathf.Max(la.x, lb.x) < -h.x - m
                        || Mathf.Min(la.y, lb.y) > h.y + m || Mathf.Max(la.y, lb.y) < -h.y - m
                        || Mathf.Min(la.z, lb.z) > h.z + m || Mathf.Max(la.z, lb.z) < -h.z - m) return false;
                    float rr = r * r;
                    if (BoxDistSq(la, h) <= rr || BoxDistSq(lb, h) <= rr) return true;
                    return SegBoxDistSq(la, lb, h) <= rr;
                }
                case 1:
                {
                    float rr = r + s.H.x;
                    return OnSegment(la, lb, Vector3.zero).sqrMagnitude <= rr * rr;
                }
                case 3: return SegCylDistSq(la, lb, s.H.x, s.H.y) <= r * r;
                default:
                {
                    float rr = r + s.H.x;
                    return SegSegDistSq(la, lb, new Vector3(0f, -s.H.y, 0f), new Vector3(0f, s.H.y, 0f)) <= rr * rr;
                }
            }
        }

        // The shape's highest point (world).
        static float Top(in Shape s, Pose pose)
        {
            Vector3 c = pose.position + pose.rotation * s.C;
            var q = pose.rotation * s.R;
            if (s.Type == 1) return c.y + s.H.x;
            if (s.Type == 2) return c.y + Mathf.Abs((q * Vector3.up).y) * s.H.y + s.H.x;
            if (s.Type == 3)
            {
                float ay = (q * Vector3.up).y;
                return c.y + Mathf.Abs(ay) * s.H.y + s.H.x * Mathf.Sqrt(Mathf.Max(0f, 1f - ay * ay));
            }
            return c.y + AbsRotate(q, s.H).y;
        }

        // The top of the shape on the vertical line through (x, z), widened by `slack` across.
        static bool TopAt(in Shape s, Pose pose, float x, float z, float slack, out float y)
        {
            y = 0f;
            Vector3 c = pose.position + pose.rotation * s.C;
            float dx = x - c.x, dz = z - c.z, d2 = dx * dx + dz * dz, reach = s.Bound + slack;
            if (d2 > reach * reach) return false;
            if (s.Type == 1)
            {
                float r = s.H.x + slack;
                if (d2 > r * r) return false;
                y = c.y + Mathf.Sqrt(Mathf.Max(0f, s.H.x * s.H.x - d2));
                return true;
            }
            var q = pose.rotation * s.R;
            if (s.Type == 3)
            {
                // an upright cylinder (a platform, a drum): its flat top over its disc; a tipped one as the capsule round it
                var ax = q * Vector3.up;
                if (Mathf.Abs(ax.y) > .98f)
                {
                    float r = s.H.x + slack;
                    if (d2 > r * r) return false;
                    y = c.y + Mathf.Abs(ax.y) * s.H.y;
                    return true;
                }
                return CapsuleTop(c, ax, s.H.y, s.H.x, x, z, slack, out y);
            }
            if (s.Type == 2) return CapsuleTop(c, q * Vector3.up, s.H.y, s.H.x, x, z, slack, out y);
            // a box: the vertical line in its own frame, through its slabs (the slack only on its level-ish axes)
            var inv = Quaternion.Inverse(q);
            Vector3 o = inv * new Vector3(dx, 0f, dz), d = inv * Vector3.up;
            float t0 = float.NegativeInfinity, t1 = float.PositiveInfinity;
            for (int k = 0; k < 3; k++)
            {
                float dk = d[k], ok = o[k], h = s.H[k] + (Mathf.Abs(dk) < .7f ? slack : 0f);
                if (Mathf.Abs(dk) < 1e-6f)
                {
                    if (Mathf.Abs(ok) > h) return false;
                    continue;
                }
                float ta = (-h - ok) / dk, tb = (h - ok) / dk;
                if (ta > tb) { float tmp = ta; ta = tb; tb = tmp; }
                if (ta > t0) t0 = ta;
                if (tb < t1) t1 = tb;
                if (t0 > t1) return false;
            }
            y = c.y + t1;
            return true;
        }

        // A capsule's top on the vertical line through (x, z): of all the balls along its segment the one that stands highest
        // there. (Till 12-24 five of them were looked at: along a shaft as long as the wardrobe's scepter there was floor for a
        // step and then none for the next.)
        static bool CapsuleTop(Vector3 c, Vector3 ax, float half, float r, float x, float z, float slack, out float y)
        {
            float ex = c.x - x, ez = c.z - z, a = ax.x * ax.x + ax.z * ax.z, s = ax.y >= 0f ? half : -half;
            if (a > 1e-6f)
            {
                float s0 = -(ax.x * ex + ax.z * ez) / a, px = ex + ax.x * s0, pz = ez + ax.z * s0, d2 = px * px + pz * pz;
                s = Mathf.Clamp(s0 + (d2 < r * r ? ax.y * Mathf.Sqrt((r * r - d2) / a) : 0f), -half, half);
            }
            float qx = ex + ax.x * s, qz = ez + ax.z * s, e2 = qx * qx + qz * qz;
            y = c.y + ax.y * s + Mathf.Sqrt(Mathf.Max(0f, r * r - e2));
            return e2 <= (r + slack) * (r + slack);
        }

        static float CylDistSq(Vector3 p, float r, float h)
        {
            float dr = Mathf.Max(0f, Mathf.Sqrt(p.x * p.x + p.z * p.z) - r), dy = Mathf.Max(0f, Mathf.Abs(p.y) - h);
            return dr * dr + dy * dy;
        }

        // A segment to a centred upright cylinder (its own frame): convex as the box's, the same search.
        static float SegCylDistSq(Vector3 a, Vector3 b, float r, float h)
        {
            Vector3 d = b - a;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 12; i++)
            {
                float m1 = lo + (hi - lo) / 3f, m2 = hi - (hi - lo) / 3f;
                if (CylDistSq(a + d * m1, r, h) < CylDistSq(a + d * m2, r, h)) hi = m2;
                else lo = m1;
            }
            return Mathf.Min(CylDistSq(a + d * ((lo + hi) * .5f), r, h), Mathf.Min(CylDistSq(a, r, h), CylDistSq(b, r, h)));
        }

        static Vector3 OnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 1e-10f) return a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
        }

        static float BoxDistSq(Vector3 p, Vector3 h)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(p.x) - h.x), dy = Mathf.Max(0f, Mathf.Abs(p.y) - h.y), dz = Mathf.Max(0f, Mathf.Abs(p.z) - h.z);
            return dx * dx + dy * dy + dz * dz;
        }

        // A segment to a centred box: the distance to a convex set along a line is convex, so a ternary search finds it.
        static float SegBoxDistSq(Vector3 a, Vector3 b, Vector3 h)
        {
            Vector3 d = b - a;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 12; i++)
            {
                float m1 = lo + (hi - lo) / 3f, m2 = hi - (hi - lo) / 3f;
                if (BoxDistSq(a + d * m1, h) < BoxDistSq(a + d * m2, h)) hi = m2;
                else lo = m1;
            }
            return Mathf.Min(BoxDistSq(a + d * ((lo + hi) * .5f), h), Mathf.Min(BoxDistSq(a, h), BoxDistSq(b, h)));
        }

        static float SegSegDistSq(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-8f && e <= 1e-8f) return r.sqrMagnitude;
            if (a <= 1e-8f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-8f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return (p1 + d1 * s - (p2 + d2 * t)).sqrMagnitude;
        }
    }
}
