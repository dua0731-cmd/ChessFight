using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Up a wall by the hands (PLANNER_SPEC.md "Climbing"): the pawn's own climb - a face that is no NoClimbSurface and no
    // GrabOnlySurface, steep enough to hold, straight up from the floor beside it to a floor at its top, as far as a full
    // stamina takes it. On the course's own walls it is one more static way; on a platform (a stack of plates on a tray) a
    // change from one piece of it to another.
    public sealed partial class WayMap
    {
        public const float ClimbPace = 1.15f, ClimbMost = 7.6f, ClimbLeast = .7f;
        const float ClimbBodyUp = .5f, LeanStep = .08f;
        static readonly RaycastHit[] climbHits = new RaycastHit[24];
        public const byte HopClimb = 3;

        // Seconds to climb `rise` metres: reaching for it, up it, over the lip.
        public static float ClimbSeconds(float rise) => .25f + Mathf.Max(0f, rise - .35f) / ClimbPace + .5f;

        // The first solid thing along a ray a pawn could meet: 0 nothing, 1 a face to climb, 2 anything else.
        int Face(Vector3 from, Vector3 dir, float length, HashSet<int> only, out RaycastHit hit)
        {
            hit = default;
            int n = Physics.RaycastNonAlloc(new Ray(from, dir), climbHits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            int kind = 0;
            for (int i = 0; i < n; i++)
            {
                var h = climbHits[i];
                if (h.collider == null || h.distance >= best) continue;
                if (only != null ? !only.Contains(h.collider.GetInstanceID()) : !eyes.CourseSolid(h.collider)) continue;
                best = h.distance;
                hit = h;
                bool holds = !NoClimbSurface.Blocks(h.collider) && !GrabOnlySurface.Marks(h.collider) && Mathf.Abs(h.normal.y) <= .57f;
                kind = holds ? 1 : 2;
            }
            return kind;
        }

        // From the floor spot `feet`, looking along `dir` (level), with `up` up: the wall there can be climbed to its top, which
        // is `rise` higher and whose floor is at `top`. `wall`: from the spot to the face.
        bool WallUp(Vector3 feet, Vector3 dir, Vector3 up, HashSet<int> only, out float rise, out Vector3 top, out Vector3 into, out float wall)
        {
            rise = wall = 0f;
            top = into = Vector3.zero;
            if (Face(feet + up * ClimbBodyUp, dir, .8f, only, out var hit) != 1) return false;
            into = -(hit.normal - up * Vector3.Dot(hit.normal, up));
            if (into.sqrMagnitude < .25f) return false;
            into.Normalize();
            if (Vector3.Dot(into, dir) < .9f) return false;
            wall = hit.distance * Vector3.Dot(into, dir);
            // R1127 (the portrait gallery's stair ladder, whose climbing face leans as its model does): a face that leans
            // away is followed up - `far`, how far it is at this height - as long as it goes back no more than LeanStep
            // from one look to the next (0.2 m higher: some 20 degrees). A face set back by a ledge is not: as before, it
            // must be within 0.4 m of where it was last met.
            float far = wall;
            for (float y = ClimbBodyUp + .2f; y <= ClimbMost; y += .2f)
            {
                int kind = Face(feet + up * y, into, far + .4f, only, out var h);
                if (kind == 1)
                {
                    if (h.distance > far && h.distance - far <= LeanStep) far = h.distance;
                    continue;
                }
                if (kind == 2) return false;
                // the face has ended here: the floor over it, 0.4 m in from the lip
                var over = feet + up * (y + .25f) + into * (far + .42f);
                int k = Physics.RaycastNonAlloc(new Ray(over, -up), climbHits, 1.1f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                for (int i = 0; i < k; i++)
                {
                    var q = climbHits[i];
                    if (q.collider == null || q.distance >= best) continue;
                    if (only != null ? !only.Contains(q.collider.GetInstanceID()) : !eyes.CourseSolid(q.collider)) continue;
                    best = q.distance;
                    top = q.point;
                    if (Vector3.Dot(q.normal, up) < .6f) best = -1f;
                }
                if (best == float.MaxValue || best < 0f) return false;
                rise = Vector3.Dot(top - feet, up);
                return rise >= ClimbLeast && rise <= ClimbMost;
            }
            return false;
        }

        // Across a gap to a wall and up it (the banquet loft's ladder from the fountain's top tier): a sprint jump at it with
        // the button held - the hands take a climbable face in the air once the chest is within half a metre of it.
        public const float LeapLeast = .5f, LeapMost = 2.2f;
        readonly HashSet<int> leapClimbs = new HashSet<int>();
        public bool LeapClimb(int l) => leapClimbs.Contains(l);

        IEnumerable<int> LeapSteps()
        {
            int made = 0, done = 0;
            for (int i = 0; i < N; i++)
            {
                if (Shut[i] || Rim[i] == 0) continue;
                if ((++done & 15) == 0) yield return FloorSlot;
                for (int d = 0; d < 8; d++)
                {
                    if ((Rim[i] >> d & 1) == 0) continue;
                    var dir = new Vector3(DX[d], 0f, DZ[d]).normalized;
                    if (Face(P[i] + Vector3.up * ClimbBodyUp, dir, LeapMost + .4f, null, out var hit) != 1) continue;
                    if (hit.distance < LeapLeast) continue;
                    // (as if stood 0.4 m short of the face in the air: from there the wall is climbed to its top)
                    var air = P[i] + dir * (hit.distance - .4f);
                    if (!WallUp(air, dir, Vector3.up, null, out float rise, out var top, out _, out _)) continue;
                    int b = NodeNear(top, .4f, .3f);
                    if (b < 0 || b == i || P[b].y < P[i].y + .5f) continue;
                    float secs = .45f + ClimbSeconds(rise);
                    int l = AddLink(i, b, How.Climb, secs, 0f, secs + 1.5f + Mathf.Max(0f, rise - 4f) * .5f);
                    leapClimbs.Add(l);
                    made++;
                }
            }
            if (made > 0) BuildText += $" leapclimbs={made}";
        }

        IEnumerable<int> WallSteps()
        {
            int made = 0, done = 0;
            for (int i = 0, n = N; i < n; i++)
            {
                // (every other spot along a wall is enough)
                if (Shut[i] || Side[i] > .3f || ((Ix(P[i].x) + Iz(P[i].z)) & 1) != 0) continue;
                if ((++done & 15) == 0) yield return FloorSlot;
                for (int d = 0; d < 8; d += 2)
                {
                    int j = Nb[i * 8 + d];
                    if ((Lip[i] >> d & 1) == 0 && (j < 0 || !Shut[j])) continue;
                    var dir = new Vector3(DX[d], 0f, DZ[d]);
                    if (!WallUp(P[i], dir, Vector3.up, null, out float rise, out var top, out _, out _)) continue;
                    int b = NodeNear(top, .4f, .3f);
                    if (b < 0 || b == i) continue;
                    float secs = ClimbSeconds(rise);
                    // (the higher the more of the stamina it takes: a third more for what is near its end)
                    AddLink(i, b, How.Climb, secs, 0f, secs + .5f + Mathf.Max(0f, rise - 4f) * .5f);
                    made++;
                }
            }
            if (made > 0) BuildText += $" climbs={made}";
            foreach (int slot in LeapSteps()) yield return slot;
        }

        // ------------------------------------------------------------------ on a platform

        // One way up from a piece of a deck's floor to a higher piece of it.
        public struct Up
        {
            public int A, B;
            public float Air;
        }

        void DeckClimbs(Deck d, List<Collider> cols, Pose pose)
        {
            if (d.Comps < 2) return;
            var only = new HashSet<int>();
            foreach (var c in cols) only.Add(c.GetInstanceID());
            var up = pose.rotation * d.Up;
            var best = new Dictionary<long, Up>();
            for (int c = 0; c < d.H.Length; c++)
            {
                if (d.Comp[c] < 0) continue;
                var feet = pose.position + pose.rotation * d.Local(c);
                for (int k = 0; k < 8; k++)
                {
                    var dir = pose.rotation * (d.A * DX[k] + d.B * DZ[k]).normalized;
                    if (!WallUp(feet, dir, up, only, out float rise, out var top, out _, out _)) continue;
                    int b = d.CellAt(Quaternion.Inverse(pose.rotation) * (top - pose.position), .4f);
                    if (b < 0 || d.Comp[b] == d.Comp[c]) continue;
                    // (one from every side: the eight ways round, every metre or so)
                    var at = d.Local(c);
                    long key = ((long)d.Comp[c] << 40) ^ ((long)d.Comp[b] << 32) ^ ((long)(Mathf.RoundToInt(Vector3.Dot(at, d.A)) & 0xFFF) << 12) ^ (long)(Mathf.RoundToInt(Vector3.Dot(at, d.B)) & 0xFFF);
                    if (!best.ContainsKey(key)) best[key] = new Up { A = c, B = b, Air = ClimbSeconds(rise) };
                }
            }
            d.Ups.AddRange(best.Values);
        }

        // The climbs of a deck at step k: it stays level and the two places stay fit all the way up.
        void StepClimbs(Deck d, long k, int r)
        {
            for (int i = 0; i < d.Ups.Count; i++)
            {
                var u = d.Ups[i];
                if (!d.Stands(d.CellSpot[u.A], k)) continue;
                Put(r, d.Id, d.Id, new Best { A = u.A, B = u.B, How = HopClimb, Air = u.Air, Speed = 0f });
            }
        }
    }
}
