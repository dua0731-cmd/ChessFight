using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // The stables' bridge (BuckingKnights) on the prepared ways (R1152): five rows of two knights, and in each row one of them
    // throws back whoever gets on it - which one is another every match. A guess like a glass square: not known till somebody has
    // been over one of the two. Then everybody sees it, the thrower rearing or the calm one with its head down.
    public sealed partial class RouteCourse
    {
        /// The bridge as the pilots go over it by its own measures (RoutePilot.Saddles.cs).
        public sealed class Stalls
        {
            public BuckingKnights Knights;
            // Who tries a knight nobody knows yet, by row * 2 + lane, and since when.
            public readonly RoutePilot[] Tries = new RoutePilot[T.RowsX.Length * 2];
            public readonly double[] TriedAt = new double[T.RowsX.Length * 2];

            // The lane one can cross a row in (-1: nobody knows).
            public int Calm(int row) => Knights.Upset(row) || Knights.Proven(row) ? Knights.CalmLane(row) : -1;
        }

        public Stalls Bridge { get; private set; }     // (null: this course has none)

        void FindSaddles(PawnRushSection section)
        {
            foreach (var knights in section.GetComponentsInChildren<BuckingKnights>(true))
            {
                Bridge = new Stalls { Knights = knights };
                float top = WayDangers.Read<float>(knights, "deckY") + WayDangers.Read<float>(knights, "floorH") + WayDangers.Read<float>(knights, "plinthTop");
                for (int row = 0; row < T.RowsX.Length; row++)
                {
                    Square a = null;
                    for (int lane = 0; lane < 2; lane++)
                    {
                        knights.BackX(row, out float x0, out float x1);
                        BuckingKnights.WalkZ(lane, out float z0, out float z1);
                        var q = new Square { Saddles = knights, Room = row, Lane = lane };
                        q.Over = WayDangers.BoxOf(knights.transform, new Vector3(x0, top - .3f, z0), new Vector3(x1, top + 1.6f, z1));
                        glass.Add(q);
                        if (a != null) { a.Other = q; q.Other = a; }
                        a = q;
                    }
                }
            }
        }

        void WatchSaddles()
        {
            foreach (var q in glass)
                if (q.Saddles != null && q.State == 0 && (q.Saddles.Upset(q.Room) || q.Saddles.Proven(q.Room)))
                    Tell(q, q.Saddles.CalmLane(q.Room) == q.Lane ? 1 : 2);
        }
    }
}
