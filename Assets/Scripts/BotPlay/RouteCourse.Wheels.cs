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
            public List<Berthing> Spots;                  // where to jump at it from, side by side along the edge
        }

        // One of them (the feet), and whose it is just now.
        public sealed class Berthing { public Vector3 At; public SmartBot Who; public double Until; }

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

        readonly Dictionary<long, List<Berthing>> spotsAt = new Dictionary<long, List<Berthing>>();

        // Along the edge in front of a wheel, a step back from it: where a jump's palm comes in the middle of the paddles' boards.
        List<Berthing> SpotsAt(WayMap.Hand x, float floor)
        {
            long key = wheels.IndexOf(x) * 4096L + Mathf.RoundToInt(floor * 4f);
            if (spotsAt.TryGetValue(key, out var list)) return list;
            spotsAt[key] = list = new List<Berthing>();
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
                if (least < float.MaxValue) list.Add(new Berthing { At = at });
            }
            return list;
        }

        // Its own place at the wheel, till it hangs on or has not asked for 1.5 s (true). Seven bots that all looked for the
        // emptiest one every half second pushed each other into the pool for a minute (12-24). All of them somebody's: where it
        // waits its turn, some steps behind them (false).
        public bool SpotFor(Turn turn, SmartBot who, Vector3 hips, double now, out Vector3 at)
        {
            Berthing mine = null;
            float best = float.MaxValue;
            foreach (var s in turn.Spots)
            {
                if (s.Who == who && s.Until > now) { mine = s; break; }
                bool free = true;
                foreach (var o in turn.Spots) free &= o.Who == null || o.Who == who || o.Until <= now || (o.At - s.At).sqrMagnitude > .95f * .95f;
                if (!free) continue;
                var d = s.At - hips;
                d.y = 0f;
                float score = d.magnitude + Taken(s.At + Vector3.up * Book.Stand, who, hips) * .5f;
                if (score < best) { best = score; mine = s; }
            }
            if (mine != null)
            {
                mine.Who = who;
                mine.Until = now + 1.5;
                at = mine.At;
                return true;
            }
            var back = turn.Wheel.Frame * Vector3.forward * -turn.Wheel.Sign;
            back.y = 0f;
            back.Normalize();
            at = turn.Spots[0].At + back * 1.7f;
            foreach (var s in turn.Spots)
                for (float far = 1.7f; far < 3.4f; far += .8f)
                {
                    var p = s.At + back * far;
                    if (!eyes.StaticFloor(p, out float y) || Mathf.Abs(y - s.At.y) > .3f) break;
                    var d = p - hips;
                    d.y = 0f;
                    float score = d.magnitude + Taken(p + Vector3.up * Book.Stand, who, hips) * 2f;
                    if (score < best) { best = score; at = p; }
                }
            return false;
        }

        // It hangs on: the next one's.
        public void LeaveSpot(Turn turn, SmartBot who)
        {
            foreach (var s in turn.Spots) if (s.Who == who) s.Who = null;
        }
    }
}
