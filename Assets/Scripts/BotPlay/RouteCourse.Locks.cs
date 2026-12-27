using System;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The water garden's lock on the prepared ways (R1152): eight metres wide, three sluice gates across it that rise and drop every
    // 4.5 s, each three quarters of a second before the one in front of it, and water that runs back over its floor. People go up to
    // a gate, stand there till it lifts and are under it at once, 10 s from end to end. The pieces fit one moment of three gates
    // each: a bot that came a little later than its piece, or was shoved, let go of it, went back to where another one begins and
    // waited for that one's moment - 17 s, the one stretch of the garden where bots were much slower than people (12-25). So they go
    // by the gates' own clock (RoutePilot.Locks.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Locks
        {
            readonly ObstacleMotion[] gates;          // along the way (+z)
            readonly float[] zs;
            public readonly float X0, X1, Y;          // its walls and its floor, from the course's place
            public readonly float Water;              // m/s its floor carries back
            public readonly float WaterTo;            // and as far as that z

            Locks(ObstacleMotion[] gates, Vector3 origin, float water, float waterTo)
            {
                this.gates = gates;
                Water = water;
                WaterTo = waterTo;
                zs = new float[gates.Length];
                for (int i = 0; i < gates.Length; i++) zs[i] = gates[i].Origin.z - origin.z;
                var at = gates[0].Origin - origin;
                float half = 4f;
                var panel = gates[0].GetComponentInChildren<BoxCollider>();
                if (panel != null) half = panel.size.x * Mathf.Abs(panel.transform.lossyScale.x) * .5f;
                X0 = at.x - half;
                X1 = at.x + half;
                Y = at.y;
            }

            public static Locks Find(PawnRushSection section, Vector3 origin)
            {
                var all = Array.FindAll(section.GetComponentsInChildren<ObstacleMotion>(false), m => m.kind == MotionKind.Gate);
                if (all.Length < 2) return null;
                Array.Sort(all, (a, b) => a.transform.position.z.CompareTo(b.transform.position.z));
                foreach (var m in all) if (Mathf.Abs(m.transform.position.x - all[0].transform.position.x) > .5f) return null;   // (not in one row)
                var water = section.GetComponentInChildren<WaterCurrent>();
                var box = water != null ? water.GetComponent<BoxCollider>() : null;
                float to = box != null ? water.transform.TransformPoint(box.center).z + box.size.z * Mathf.Abs(water.transform.lossyScale.z) * .5f - origin.z : float.NegativeInfinity;
                return new Locks(all, origin, water != null ? Mathf.Max(0f, -water.transform.TransformDirection(water.Flow).z) : 0f, to);
            }

            public int Count => gates.Length;
            public float Z(int i) => zs[i];

            // The gate that comes next for hips at that z (Count: past them all): one is behind once the body is out from under it.
            public int Next(float z, float past)
            {
                int i = 0;
                while (i < zs.Length && z > zs[i] + past) i++;
                return i;
            }

            // m from the floor to a gate's lower edge.
            public float Under(int i, double t)
            {
                var m = gates[i];
                float wave = (float)Math.Sin((t / Math.Max(.5f, m.period) + m.phase) % 1 * Math.PI * 2);
                return m.distance * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.35f, .35f, wave));
            }

            // Is it that far up all the time from `from` to `to`?
            public bool Up(int i, double from, double to, float need)
            {
                for (double t = from; t < to; t += .08) if (Under(i, t) < need) return false;
                return Under(i, to) >= need;
            }

            // s from t on till it is, for so long (99: not within two turns).
            public float Till(int i, double t, float secs, float need)
            {
                float turns = 2f * Mathf.Max(.5f, gates[i].period);
                for (float s = 0f; s < turns; s += .05f) if (Up(i, t + s, t + s + secs, need)) return s;
                return 99f;
            }
        }

        public Locks Sluices { get; private set; }    // (null: this course has none)
    }
}
