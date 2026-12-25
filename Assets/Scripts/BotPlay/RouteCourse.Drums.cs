using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using Clock = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.BotPlay
{
    // The clock tower's winding drums on the prepared ways (R1152; WindingDrum): three wooden drums lying along the way, bodies that
    // never move whose tops run sideways, 1.8 m/s to the east for 4 s, and stand for 2. No piece knows of it - to the rays that is a
    // floor that stands still - so whoever went over one as somebody had at another moment of its clock, or with a dive, went off
    // its east side: 51 of the 122 crossings of a match (17 of people's 50, 12-25). So a bot runs against it by the drum's own clock
    // (RoutePilot.Drums.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Drums
        {
            public const int Count = Clock.Drums;
            const float Level = .45f;                     // m off the height of a rest's floor that feet on it can be

            public static Drums Find(PawnRushSection section) =>
                section.GetComponentsInChildren<WindingDrum>(false).Length == Count ? new Drums() : null;

            // The floors that stand still: the south platform (0), the bearing blocks between the drums, the north platform (Count).
            public static float From(int k) => k == 0 ? B.Z0 : k < Count ? Clock.BearingStart(k - 1) : B.P1Z0;
            public static float To(int k) => k == 0 ? B.P0Z1 : k < Count ? Clock.BearingStart(k - 1) + Clock.Bearing : B.Z1;
            // Where one comes down on it from the drum before.
            public static float Middle(int k) => k < Count ? From(k) + Clock.Bearing * .5f : From(k) + .55f;

            public static int Rest(Vector3 p, float feet)
            {
                if (Mathf.Abs(feet - B.DeckY) > Level) return -1;
                if (p.z < To(0) + .15f) return p.z > From(0) && p.x > B.P0X0 - .9f && p.x < B.P0X1 + .1f ? 0 : -1;
                if (p.z > From(Count) - .2f) return p.z < To(Count) && p.x > B.P1X0 && p.x < B.P1X1 + .1f ? Count : -1;
                for (int k = 1; k < Count; k++)
                    if (p.z > From(k) - .3f && p.z < To(k) + .3f) return Mathf.Abs(p.x - Clock.DrumX) < B.BearingHalf + .3f ? k : -1;
                return -1;
            }

            public static float Start(int i) => Clock.DrumStart(i);
            public static float End(int i) => Clock.DrumStart(i) + Clock.DrumL;

            // The drum those feet are on the back of (-1: none).
            public static int On(Vector3 p, float feet)
            {
                if (Mathf.Abs(p.x - Clock.DrumX) > Clock.DrumD * .5f || feet < Clock.DrumY + .4f || feet > B.DeckY + Level) return -1;
                for (int i = 0; i < Count; i++) if (p.z > Start(i) - .35f && p.z < End(i) + .35f) return i;
                return -1;
            }
        }

        public Drums Winders { get; private set; }    // (null: this course has none)
    }
}
