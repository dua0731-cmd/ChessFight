using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using Clock = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // The portrait gallery's workshop on the prepared ways (R1152; CarriedFrame): four rows of crates with a gap each, now in the
    // west, now in the east, and in the three lanes between them pairs of workers who carry an empty gilt frame east, one every six
    // seconds. A frame shuts the lane from side to side; whoever has to be past it goes through its hole, as people do, with a
    // jump over the bottom bar. By the pieces the bots waited for the very second at which somebody had once done that, a lane at a
    // time: 40 s each, where people take 12 (12-25). So they go by the frames' own clock (RoutePilot.Frames.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Frames
        {
            public const int Lanes = 3, Gates = 4;
            public const float Sill = .36f;               // m before a lane that one stands clear of the workers
            public const float Hole = 1.12f;              // m off the lane's middle that a body goes through the hole
            public const float Every = Clock.FrameSpeed * Clock.FrameEvery;   // m from one frame to the next

            public static Frames Find(PawnRushSection section) => section.GetComponentInChildren<CarriedFrame>(false) != null ? new Frames() : null;

            public static float LaneMid(int l) => (Clock.LaneZ0[l] + Clock.LaneZ1[l]) * .5f;
            public static float GateX(int r) => (B.GapX0[r] + B.GapX1[r]) * .5f;

            // The first row of crates that is not behind it yet (Gates: past them all), and the lane it is in (-1: in none).
            public static int Gate(Vector3 p)
            {
                int r = 0;
                while (r < Gates && p.z >= B.RowZ1[r] - Sill) r++;
                return r;
            }
            public static int Lane(Vector3 p)
            {
                for (int l = 0; l < Lanes; l++) if (p.z > Clock.LaneZ0[l] - Sill + .02f && p.z < Clock.LaneZ1[l] + .2f) return l;
                return -1;
            }

            // m along the lane from there to the frame ahead (way: 1 east, -1 west), and to the one behind; Every at the most, for a
            // new one comes out of the store door in the west when the last one is that far on.
            public static void Near(int l, float x, float way, double t, out float ahead, out float behind)
            {
                ahead = behind = 99f;
                for (int j = 0; j < Clock.FramesPerLane; j++)
                {
                    float off = (Clock.FrameX(l, j, t) - x) * way;
                    if (off >= 0f) ahead = Mathf.Min(ahead, off); else behind = Mathf.Min(behind, -off);
                }
            }
        }

        public Frames Lanes { get; private set; }     // (null: this course has none)
    }
}
