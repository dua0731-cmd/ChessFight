using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1178: the moving pictures of a section's court (SectionCourtKit.Piece: axis, step, swing) - the clock tower's hall of
    // wheels. They keep the tower's own time (RoyalClockTowerTimes): with every tick the whole clockwork goes on one step and
    // then stands still, and a pendulum passes the middle on every tick. A function of the clock all devices share, in
    // double until the last step (PITFALLS 158: a match's clock is 1.8 billion seconds), so nothing is sent.
    public sealed class SectionCourtWorks : MonoBehaviour
    {
        struct Work
        {
            public Transform part;
            public Quaternion rest;
            public Vector3 axis;
            public float step, swing;
        }

        readonly List<Work> works = new List<Work>();

        public int Count => works.Count;

        // `part` turns about its own middle: `axis` in the court's frame, `step` degrees on a tick, `swing` degrees to a side.
        public void Add(Transform part, Vector3 axis, float step, float swing)
        {
            works.Add(new Work { part = part, rest = part.localRotation, axis = axis.normalized, step = step, swing = swing });
            Turn(ObstacleClock.Now);
        }

        void Update() => Turn(ObstacleClock.Now);

        void Turn(double time)
        {
            foreach (var work in works)
                if (work.part != null) work.part.localRotation = Quaternion.AngleAxis(Angle(time, work.step, work.swing), work.axis) * work.rest;
        }

        public static float Angle(double time, float step, float swing)
        {
            double turned = step * (RoyalClockTowerTimes.TickOf(time) - 1 + (double)RoyalClockTowerTimes.Ease(RoyalClockTowerTimes.InTick(time) / RoyalClockTowerTimes.Step));
            float angle = (float)RoyalClockTowerTimes.Mod(turned, 360.0);
            return swing == 0f ? angle : angle + swing * RoyalClockTowerTimes.PendulumAngle(time) / RoyalClockTowerTimes.Swing;
        }
    }
}
