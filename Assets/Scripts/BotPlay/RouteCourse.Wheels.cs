using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // The carriage yard's water wheel on a course's prepared ways (R1152; VerticalWaterwheel): people take hold of a paddle as
    // it comes up and are carried over the top, five seconds in the air with a hand on it. The piece says where they jumped at
    // it and where they came down; the catch itself is the planner's own (WayMap.Hand: when a jump's palm meets a paddle).
    public sealed partial class RouteCourse
    {
        public sealed class Turn
        {
            public WayMap.Hand Wheel;
            public int Act, On, Off;                   // what the body leaves the floor with; the looks it holds on from and to
            public List<Vector3> Spots;                // where to jump at it from (the feet), side by side along the edge
        }

        readonly List<WayMap.Hand> wheels = new List<WayMap.Hand>();
        int turns;

        public Turn TurnAfter(Clip c, int from)
        {
            var list = asks[c.Index].Turns;
            if (list != null) foreach (var x in list) if (x.Off > from) return x;
            return null;
        }

        public bool Turns(Clip c) => asks[c.Index].Turns != null;

        // Is a wheel the next thing on the piece from that look on?
        bool NextTurn(Clip c, int r)
        {
            var turn = TurnAfter(c, r);
            return turn != null && c.Acts[turn.Act].Row >= r && (turn.Act == 0 || c.Acts[turn.Act - 1].Row < r);
        }

        void FindWheels(PawnRushSection section)
        {
            foreach (var w in section.GetComponentsInChildren<VerticalWaterwheel>(true))
            {
                var x = w.isActiveAndEnabled ? WayMap.WheelOf(w) : null;
                if (x != null) wheels.Add(x);
            }
        }

        // Is that stretch in the air a ride on a wheel?
        bool FindTurn(Clip c, RouteBook.Hop h)
        {
            if (wheels.Count == 0) return false;
            int on = -1, off = -1, n = 0;
            for (int j = h.A + 1; j < h.B; j++)
                if ((c.R[j].Keys & RouteBook.Hold) != 0) { if (on < 0) on = j; off = j; n++; }
            if (n < 16) return false;
            int act = -1;
            for (int i = 0; i < c.Acts.Length; i++) if (c.Acts[i].Row <= h.A && c.Acts[i].Land >= h.B) act = i;
            if (act < 0) return false;
            foreach (var x in wheels)
            {
                bool by = true;
                for (int j = on; j <= off && by; j += 4)
                {
                    var q = x.Local(Origin + c.R[j].P);
                    by = Mathf.Abs(q.x) < x.Width * .5f + .8f && new Vector2(q.y, q.z).magnitude < x.Grip + 2.4f;
                }
                if (!by) continue;
                var spots = SpotsAt(x, c.R[h.A].P.y + Origin.y - Book.Stand);
                if (spots.Count == 0) continue;
                var a = asks[c.Index];
                if (a.Turns == null) a.Turns = new List<Turn>();
                a.Turns.Add(new Turn { Wheel = x, Act = act, On = on, Off = off, Spots = spots });
                turns++;
                return true;
            }
            return false;
        }

        readonly Dictionary<long, List<Vector3>> spotsAt = new Dictionary<long, List<Vector3>>();

        // Along the edge in front of a wheel, a step back from it: where a jump's palm comes in the middle of the paddles' boards.
        List<Vector3> SpotsAt(WayMap.Hand x, float floor)
        {
            long key = wheels.IndexOf(x) * 4096L + Mathf.RoundToInt(floor * 4f);
            if (spotsAt.TryGetValue(key, out var list)) return list;
            spotsAt[key] = list = new List<Vector3>();
            float half = x.Width * .5f - .45f;
            for (float side = -half; side <= half + .01f; side += .55f)
            {
                float least = float.MaxValue;
                var at = Vector3.zero;
                // (a band 0.3 m deep at the pool's edge: any further on than this and the floor map's cell is the water)
                for (float u = -x.Grip - 1f; u < 0f; u += .04f)
                {
                    var p = x.World(side, u, 0f);
                    p.y = floor;
                    var on = x.World(side, u + .1f, 0f);
                    on.y = floor;
                    if (!eyes.StaticFloor(p, out float y) || Mathf.Abs(y - floor) > .3f || !eyes.StaticFloor(on, out float y1) || Mathf.Abs(y1 - floor) > .3f) continue;
                    p.y = y;
                    var q = x.Local(p);
                    if (!x.PalmMeets(q, out _, out float r)) continue;
                    float off = Mathf.Abs(r - x.Grip - .05f);
                    if (off < least) { least = off; at = p; }
                }
                if (least < float.MaxValue) list.Add(at);
            }
            return list;
        }

        // The one of its places nobody else stands on or by, near.
        public Vector3 SpotFor(Turn turn, SmartBot who, Vector3 hips)
        {
            float best = float.MaxValue;
            var at = turn.Spots[0];
            foreach (var s in turn.Spots)
            {
                var d = s - hips;
                d.y = 0f;
                float score = d.magnitude + Taken(s + Vector3.up * Book.Stand, who, hips) * 2f;
                if (score < best) { best = score; at = s; }
            }
            return at;
        }
    }
}
