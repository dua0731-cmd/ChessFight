using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using Names = ChessFight.PawnRush.RoyalWardrobeBuilder.Names;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.BotPlay
{
    // The wardrobe's two robe rails on the prepared ways (R1152): eight robes on a round bar, two seconds apart, up past a maid
    // who perfumes whoever hangs on the outside of one or stands on it. A person's piece fits one robe and one puff; behind a
    // robe the scent finds nobody, and hanging still costs no breath, so every robe will do (RoutePilot.Robes.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Racks
        {
            public readonly RouteLine[] Lines = new RouteLine[R.RailCount];   // who waits before a rail, the first one at its place
            public readonly Transform[,] Robes = new Transform[R.RailCount, R.RobeCount];
            public float Floor;                        // the course's own height (world y)

            // Does that hanger carry its robe this round?
            public bool Hangs(int rail, int k) => Robes[rail, k] != null && Robes[rail, k].position.y > Floor - 20f;

            public static float Middle(int rail) => (float)R.RailZ(rail);

            // Degrees from there on to the robe's middle, the way they turn (+: it is past).
            public static float Past(int rail, int k, float degrees, double T) => Mathf.DeltaAngle(degrees, (float)R.RobeAngle(rail, k, T));

            // The robe whose middle is nearest to there.
            public int Nearest(int rail, float degrees, double T)
            {
                int best = -1;
                float least = 999f;
                for (int k = 0; k < R.RobeCount; k++)
                {
                    if (!Hangs(rail, k)) continue;
                    float d = Mathf.Abs(Past(rail, k, degrees, T));
                    if (d < least) { least = d; best = k; }
                }
                return best;
            }
        }

        public Racks Robes { get; private set; }       // (null: this course has none, or they go otherwise than it is known here)

        void FindRobes(PawnRushSection section)
        {
            var racks = new Racks { Floor = Origin.y };
            var by = new Dictionary<string, WardrobeMover>();
            foreach (var m in section.GetComponentsInChildren<WardrobeMover>(true)) by[m.name] = m;
            for (int rail = 0; rail < R.RailCount; rail++)
            {
                racks.Lines[rail] = new RouteLine(0);
                for (int k = 0; k < R.RobeCount; k++)
                {
                    if (!by.TryGetValue(Names.Hanger(rail, k), out var hanger) || !by.TryGetValue(Names.Robe(rail, k), out var robe)) return;
                    hanger.PoseAt(3.7, out var at, out _);
                    at -= Origin;
                    if (Mathf.Abs(Mathf.DeltaAngle((float)R.RailDegrees(rail, at.x, at.z), (float)R.RobeAngle(rail, k, 3.7))) > 1f) return;
                    racks.Robes[rail, k] = robe.transform;
                }
            }
            Robes = racks;
        }
    }
}
