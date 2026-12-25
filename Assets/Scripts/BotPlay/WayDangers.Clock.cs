using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.BotPlay
{
    // MinuteHand (the clock tower's north dial): one numeral a tick, clockwise from XII - the ledge it lies on sweeps whoever
    // stands there off the dial from HandSweepAt into the tick to the tick's end ("바늘이 놓인 턱에 서지 말 것 · 바늘 뒤는
    // 안전"). Its own box and feet test (MinuteHand.FixedUpdate), in its frame. Not low: a jump's feet (0.87 m at most) are
    // not reliably over its 0.8 m.
    // (The tower's other parts: the pendulum is an exact Obstacle the eyes follow; the chime levers are floors that come and
    // go, WayDangers.Blink.cs; the bell's ring: BellDanger below.)
    public sealed class HandDanger : KindDanger
    {
        readonly Matrix4x4 toWorld, toLocal;
        readonly float z0, z1, halfX;
        readonly Bounds[] areas = new Bounds[T.Ledges];
        readonly Func<Vector3, bool>[] hits = new Func<Vector3, bool>[T.Ledges];

        public HandDanger(MinuteHand hand) : base(hand)
        {
            toWorld = hand.transform.localToWorldMatrix;
            toLocal = hand.transform.worldToLocalMatrix;
            z0 = WayDangers.Read<float>(hand, "ledgeZ0");
            z1 = WayDangers.Read<float>(hand, "ledgeZ1");
            halfX = WayDangers.Read<float>(hand, "ledgeHalf") + .1f;
            for (int k = 0; k < T.Ledges; k++)
            {
                Vector2 at = T.Numeral(k);
                areas[k] = WayDangers.BoxOf(hand.transform, new Vector3(at.x - halfX - .1f, at.y - .4f, z0 - .2f), new Vector3(at.x + halfX + .1f, at.y + .9f, z1 + .2f));
                float ax = at.x, ay = at.y;
                hits[k] = p =>
                {
                    var q = toLocal.MultiplyPoint3x4(p);
                    return Mathf.Abs(q.x - ax) <= halfX && q.z >= z0 - .1f && q.z <= z1 + .1f && q.y >= ay - .3f && q.y <= ay + .8f;
                };
                if (k == 0) Box = areas[k];
                else Box.Encapsulate(areas[k]);
            }
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            double a = t - half, b = t + half;
            for (long m = T.TickOf(a); m <= T.TickOf(b); m++)
            {
                double on = m * (double)T.Tick + T.HandSweepAt, off = (m + 1) * (double)T.Tick;
                if (off <= a || on > b) continue;
                int k = T.HandAt(m * (double)T.Tick + .01);
                if (k < 0 || k >= T.Ledges) continue;
                into.Where(areas[k], hits[k], false);
            }
        }
    }

    // BellRing: for RingShake after each strike, feet on a walked beam (over it 0.1 m to spare, 0.3 m under its top to 0.6
    // over) are shaken off across it. All 36 m of beams cannot be crossed in the 6.3 s between rings, so only the pieces a
    // shake throws down from are marked: the west beam's north and middle pieces (wall 1.4 m off, the pit under: 12-19
    // s12/s13, 46 and 64 of the shaken there fell, 1 of 4 on the others) and the tie beam's west piece (8 of 9 fell). The
    // way waits on the loft stair's head (off the beams) and crosses the 12 m to the south piece between two rings.
    // The prepared ways take them by the clock, so for those all seven are marked, but for the places the throw goes along a
    // beam or against a wall (the corners: that is where one waits for the ring to be over): 25-50 s a bot was lost here by
    // falls (12-24).
    public sealed class BellDanger : KindDanger
    {
        static readonly int[] Marked = { 0, 1, 5 };
        const double Before = .35, After = .2;
        readonly Matrix4x4 toLocal;
        readonly float top;
        readonly List<Bounds> areas = new List<Bounds>();
        readonly List<Func<Vector3, bool>> hits = new List<Func<Vector3, bool>>();
        readonly Matrix4x4 toWorld;
        readonly Vector4[] beams;
        readonly Bounds all;
        readonly Func<Vector3, bool> falls;
        readonly Dictionary<long, bool> known = new Dictionary<long, bool>();   // (by beam and 0.15 m square: does the throw end in the air?)

        public BellDanger(BellRing bell) : base(bell)
        {
            toLocal = bell.transform.worldToLocalMatrix;
            toWorld = bell.transform.localToWorldMatrix;
            beams = WayDangers.Read<Vector4[]>(bell, "beams");
            top = WayDangers.Read<float>(bell, "top");
            foreach (int k in Marked)
            {
                if (beams == null || k >= beams.Length) continue;
                Vector4 b = beams[k];
                var area = WayDangers.BoxOf(bell.transform, new Vector3(b.x - .3f, top - .5f, b.z - .3f), new Vector3(b.y + .3f, top + .8f, b.w + .3f));
                float x0 = b.x - .15f, x1 = b.y + .15f, z0 = b.z - .15f, z1 = b.w + .15f, y0 = top - .3f, y1 = top + .6f;
                areas.Add(area);
                hits.Add(p =>
                {
                    var q = toLocal.MultiplyPoint3x4(p);
                    return q.x >= x0 && q.x <= x1 && q.z >= z0 && q.z <= z1 && q.y >= y0 && q.y <= y1;
                });
                if (areas.Count == 1) Box = area;
                else Box.Encapsulate(area);
            }
            if (areas.Count == 0) throw new ArgumentException("no walked beams");
            for (int k = 0; k < beams.Length; k++)
            {
                Vector4 b = beams[k];
                var area = WayDangers.BoxOf(bell.transform, new Vector3(b.x - .3f, top - .5f, b.z - .3f), new Vector3(b.y + .3f, top + .8f, b.w + .3f));
                if (k == 0) all = area;
                else all.Encapsulate(area);
            }
            falls = ThrownOff;
        }

        public override Bounds RouteBox => all;

        // Would the ring throw a pawn whose feet are at p off the floor? (BellRing: the first beam that has them, across it to
        // the half they stand on)
        bool ThrownOff(Vector3 p)
        {
            var q = toLocal.MultiplyPoint3x4(p);
            if (q.y < top - .3f || q.y > top + .6f) return false;
            for (int k = 0; k < beams.Length; k++)
            {
                Vector4 b = beams[k];
                if (q.x < b.x - .15f || q.x > b.y + .15f || q.z < b.z - .15f || q.z > b.w + .15f) continue;
                bool alongZ = b.w - b.z > b.y - b.x;
                float lean = alongZ ? q.x - (b.x + b.y) * .5f : q.z - (b.z + b.w) * .5f;
                if (Mathf.Abs(lean) < .1f) return true;          // (either way)
                long key = ((long)k << 40) | ((long)(uint)(Mathf.FloorToInt(q.x / .15f) + 4096) << 16) | (uint)(Mathf.FloorToInt(q.z / .15f) + 4096);
                if (!known.TryGetValue(key, out bool off))
                    known[key] = off = !Firm(new Vector3(q.x, top, q.z), alongZ ? new Vector3(Mathf.Sign(lean), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(lean)));
                return off;
            }
            return false;
        }

        static readonly RaycastHit[] cast = new RaycastHit[16];
        const float Slide = 1.7f;                     // m a thrown pawn comes to rest within (3 m/s along, 1 m/s up)

        // Floor all the way the throw takes it, to where a wall stops it.
        bool Firm(Vector3 from, Vector3 way)
        {
            Vector3 dir = toWorld.MultiplyVector(way).normalized, feet = toWorld.MultiplyPoint3x4(from);
            float reach = Slide;
            int n = Physics.SphereCastNonAlloc(feet + Vector3.up * .55f, .22f, dir, cast, Slide, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Still(cast[i])) reach = Mathf.Min(reach, cast[i].distance);
            for (float s = 0f; ; s = Mathf.Min(reach, s + .2f))
            {
                n = Physics.RaycastNonAlloc(feet + dir * s + Vector3.up * .4f, Vector3.down, cast, .9f, ~0, QueryTriggerInteraction.Ignore);
                bool floor = false;
                for (int i = 0; i < n && !floor; i++) floor = Still(cast[i]);
                if (!floor) return false;
                if (s >= reach) return true;
            }
        }

        static bool Still(in RaycastHit h) => h.collider != null && h.rigidbody == null && h.collider.GetComponentInParent<ChessFight.RagdollLab.RagdollPawn>() == null;

        public override void MarkRoute(IWayMarks into, double t, double half)
        {
            if (!Off && Rings(t, half)) into.Where(all, falls, false);
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off || !Rings(t, half)) return;
            for (int i = 0; i < areas.Count; i++) into.Where(areas[i], hits[i], false);
        }

        // Does it shake at some moment of [t - half, t + half] (a moment before and after put to it)?
        static bool Rings(double t, double half)
        {
            double a = t - half, b = t + half, period = T.Tick * T.StrikeEvery;
            long k0 = (long)Math.Floor((a - After - T.RingShake - T.StrikeTime(0)) / period), k1 = (long)Math.Floor((b + Before - T.StrikeTime(0)) / period);
            for (long m = Math.Max(0, k0); m <= k1; m++)
            {
                // (R1149: StrikeTime counts in float - 128 s off in a real match's clock; from the first strike there)
                double strike = Math.Abs(t) < 1e6 ? T.StrikeTime(m) : T.StrikeTime(0) + m * period;
                double on = strike - Before, off = strike + T.RingShake + After;
                if (off > a && on <= b) return true;
            }
            return false;
        }
    }

    // TowerPendulum (the clock tower's pit): its lens, 3.6 m across, knocks whoever it meets the way it goes, once a sweep
    // (TowerPendulum.FixedUpdate: a box of BobR + 0.15 round the lens in its swing plane, BobT / 2 + 0.2 across it). The
    // map's own marks follow the lens as a solid at the feet; r13-s34: 30 of the pit's 61 falls came right after a way_hit
    // - the lens meets the body, 1.7 m of it, over the causeway the feet stand on. Marked here: a place whose pawn, feet
    // to head, the lens's hit box would meet at the moment, sampled through the moment.
    public sealed class TowerPendulumDanger : KindDanger
    {
        const float Body = 1.75f, BodyR = .35f;
        readonly Vector3 pivot, lensLocal;
        readonly Quaternion rest, toRest;
        readonly float phase, reach, across;

        public TowerPendulumDanger(TowerPendulum p) : base(p)
        {
            pivot = WayDangers.StartPositionOf(p);
            rest = WayDangers.StartRotationOf(p);
            toRest = Quaternion.Inverse(rest);
            phase = WayDangers.PhaseOf(p);
            var lens = WayDangers.Read<Transform>(p, "lens");
            // the lens's offset in the pivot's turning frame (the same at any angle)
            lensLocal = Quaternion.Inverse(p.transform.rotation) * (lens.position - p.transform.position);
            reach = T.BobR + .15f + BodyR;
            across = T.BobT * .5f + .2f + BodyR;
            Box = new Bounds(pivot, Vector3.zero);
            for (float a = -T.Swing; a <= T.Swing + .1f; a += 5f)
            {
                var c = pivot + rest * (Quaternion.AngleAxis(a, Vector3.forward) * lensLocal);
                Box.Encapsulate(new Bounds(c - Vector3.up * Body * .5f, new Vector3(reach * 2f + 1f, reach * 2f + Body + 1f, across * 2f + 1f)));
            }
        }

        Vector3 LensAt(double t) => pivot + rest * (Quaternion.AngleAxis(T.PendulumAngle(t + phase), Vector3.forward) * lensLocal);

        // feet at p: does the lens's box meet the body (a segment p .. p + Body up, BodyR thick) at time t?
        bool Meets(Vector3 p, Vector3 lens)
        {
            Vector3 q = toRest * (p - lens), up = toRest * Vector3.up;
            if (Mathf.Abs(q.z) > across + Mathf.Abs(up.z) * Body) return false;
            // the nearest point of the body's line, in the swing plane, to the lens's middle
            float s = Mathf.Clamp(-(q.x * up.x + q.y * up.y) / Mathf.Max(1e-4f, up.x * up.x + up.y * up.y), 0f, Body);
            float x = q.x + up.x * s, y = q.y + up.y * s;
            return x * x + y * y <= reach * reach;
        }

        public override void Mark(IWayMarks into, double t, double half)
        {
            if (Off) return;
            const int n = 4;
            var at = new Vector3[n];
            var area = new Bounds(LensAt(t), Vector3.zero);
            for (int k = 0; k < n; k++)
            {
                at[k] = LensAt(WayDangers.SampleAt(t, half, k, n));
                area.Encapsulate(new Bounds(at[k] - Vector3.up * Body * .5f, new Vector3(reach * 2f, reach * 2f + Body, across * 2f)));
            }
            into.Where(area, p =>
            {
                for (int k = 0; k < n; k++) if (Meets(p, at[k])) return true;
                return false;
            }, false);
        }
    }

    public static partial class WayDangers
    {
        static void BuildClock(PawnRushRound round, BotWorld world, List<WayDanger> into)
        {
            // (-botWayNoPendulumBody: the lens as the map's own marks have it, at the feet only)
            if (Array.IndexOf(BotPlayConfig.Args, "-botWayNoPendulumBody") < 0)
                Add<TowerPendulum>(round, world, into, c => new TowerPendulumDanger(c));
            Add<MinuteHand>(round, world, into, c => new HandDanger(c));
            Add<BellRing>(round, world, into, c => new BellDanger(c));   // (12-19: the ring on the west beam)
        }
    }
}
