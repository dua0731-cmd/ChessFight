using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;

namespace ChessFight.BotPlay
{
    // The heavy gates a course's prepared ways go through (R1152; PushGate: the carriage yard's last gate, the war room's great
    // door): shut till somebody holds a leaf and walks it open. The records went through while they were opened or after; in a
    // match the first one there has to do it (RoutePilot.Gates.cs).
    public sealed partial class RouteCourse
    {
        readonly List<WayMap.Hand> gates = new List<WayMap.Hand>();

        void FindGates(PawnRushSection section)
        {
            foreach (var g in section.GetComponentsInChildren<PushGate>(true))
            {
                if (!g.isActiveAndEnabled) continue;
                var x = WayMap.GateOf(g);
                bool through = false;
                foreach (var c in Book.Clips)
                {
                    for (int r = 1; r < c.R.Length && !through; r++) through = Side(x, c, r - 1, out _) < 0f && Side(x, c, r, out bool inside) >= 0f && inside;
                    if (through) break;
                }
                if (through) gates.Add(x);
            }
        }

        float Side(WayMap.Hand x, Clip c, int r, out bool inside)
        {
            var q = Quaternion.Inverse(x.Frame) * (Origin + c.R[r].P - x.Origin);
            inside = Mathf.Abs(q.x) < x.Half && q.y > -.5f && q.y < 2.5f;
            return q.z;
        }

        // The gate that somebody at these feet is in front of or in the middle of, and that is not wide open yet.
        public WayMap.Hand GateBy(Vector3 feet)
        {
            foreach (var x in gates)
            {
                if (x.Gate == null || GateWide(x)) continue;
                var q = Quaternion.Inverse(x.Frame) * (feet - x.Origin);
                // (less than it is let go at: the leaves reach further back the wider they swing)
                if (q.z > -2.6f && q.z < GateDeep(x) - .5f && Mathf.Abs(q.x) < x.Half + .5f && Mathf.Abs(q.y) < 1.2f) return x;
            }
            return null;
        }

        // How far behind its opening the leaves reach as they stand (m).
        public static float GateDeep(WayMap.Hand x) => x.Half * Mathf.Sin(Mathf.Min(90f, x.Gate.Swing) * Mathf.Deg2Rad) + .4f;

        // Two can go through side by side: nobody need push any more.
        public static bool GateWide(WayMap.Hand x) => x.Gate.IsOpen || x.Gate.Swing >= Mathf.Min(x.OpenAngle - 1f, x.Open + 28f);
    }
}
