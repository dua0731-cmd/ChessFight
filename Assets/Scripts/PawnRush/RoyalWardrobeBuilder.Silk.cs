using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The doorway and beat 1 of the royal wardrobe (R967, design v0.2 7 "문간" and "① 펼쳐지는 비단 길"): the servants'
    // door and its balcony (CP0), two round bolt stands (CP1, CP2) and, between them and on to the cutting table, three
    // spans of two silk runners each. A runner is RunnerTiles tiles (WardrobeMover: lying where the silk covers them,
    // stowed far below where it does not - RunnerTileLaid) and its bolt (a WardrobeMover riding the silk's front edge -
    // RunnerRollAt - and growing from RollBare to RollDiameter as it winds the silk back), with one YardImpact shell that
    // shoves whoever the moving bolt meets along its way: back to the near stand on a push lane, on to the far one on a pull
    // lane. A crank with its lamp (RunnerCueAt) and a stock keeper stand at each bolt's home end.
    public static partial class RoyalWardrobeBuilder
    {
        const float TileThick = .3f, BoltOver = .5f, CrankOut = .9f;
        static readonly Vector3 Stowed = new Vector3(0f, -40f, 0f);

        static void Doorway(CourseBuilder b)
        {
            float ground = F(R.Ground), door = F(R.DoorwayHalf), z1 = F(R.DoorwayZ1), half = F(R.BalconyHalf), front = F(R.BalconyZ1);
            float rail = F(R.RailThick), south = F(R.SouthWallZ1);
            Slab(b, Names.Doorway, -door, door, 0f, z1, ground);
            Slab(b, Names.Balcony, -half, half, z1, front, ground);
            Rail(b, "RW rail doorway W", -door - rail, -door, south, z1 - rail, ground);
            Rail(b, "RW rail doorway E", door, door + rail, south, z1 - rail, ground);
            Rail(b, "RW rail balcony S-W", -half - rail, -door, z1 - rail, z1, ground);
            Rail(b, "RW rail balcony S-E", door, half + rail, z1 - rail, z1, ground);
            Rail(b, "RW rail balcony W", -half - rail, -half, z1, front, ground);
            Rail(b, "RW rail balcony E", half, half + rail, z1, front, ground);
            // The front is open where the first span's two runners leave, railed beside them.
            float mouth = F(R.RunnerOffset + R.RunnerWide / 2) + .9f;
            Rail(b, "RW rail balcony N-W", -half - rail, -mouth, front, front + rail, ground);
            Rail(b, "RW rail balcony N-E", mouth, half + rail, front, front + rail, ground);
        }

        static void Silk(CourseBuilder b, WardrobeRound round)
        {
            for (int i = 0; i < R.SpanCount - 1; i++)
                Round(b, Names.Stand(i), F(R.SilkNodeX[i + 1]), F(R.SilkNodeZ[i + 1]), F(R.IslandRadius), F(R.Ground), SlabDeep);
            for (int span = 0; span < R.SpanCount; span++)
            {
                Runner(b, round, span, R.SideWest);
                Runner(b, round, span, R.SideEast);
            }
        }

        // One runner: its tiles from the near end on, its bolt, and the crank at the bolt's home.
        static void Runner(CourseBuilder b, WardrobeRound round, int span, int side)
        {
            int s = span, sd = side;   // copied: the lambdas keep their own
            float yaw = F(R.SpanYaw(s)), length = F(R.SpanLength(s)), tile = length / R.RunnerTiles, wide = F(R.RunnerWide), ground = F(R.Ground);
            Vector3 from = V(F(R.LaneFromX(s, sd)), ground, F(R.LaneFromZ(s, sd))), way = V(F(R.SpanUx(s)), 0f, F(R.SpanUz(s)));
            System.Func<int> seed = () => round.Seed;

            for (int j = 0; j < R.RunnerTiles; j++)
            {
                int jj = j;
                var root = Root(b, Names.Tile(s, sd, jj), from + way * ((jj + .5f) * tile) + V(0f, -TileThick * .5f, 0f), yaw);
                var mover = root.gameObject.AddComponent<WardrobeMover>();
                mover.Configure(t => R.RunnerTileLaid(s, sd, jj, t, seed()) ? Vector3.zero : Stowed, null,
                                (t0, t1) => R.RunnerTileLaid(s, sd, jj, t0, seed()) != R.RunnerTileLaid(s, sd, jj, t1, seed()));
                mover.FollowSeed(seed);
                Walkable(Part(root, Names.SilkSlab, Vector3.zero, V(wide, TileThick, tile), Solid.NoClimb));
            }

            // The bolt: across the lane, its middle on the silk's front edge, a radius over the silk.
            float full = F(R.RollDiameter), across = wide + BoltOver;
            var bolt = Root(b, Names.Bolt(s, sd), from, yaw);
            var roll = bolt.gameObject.AddComponent<WardrobeMover>();
            roll.Configure(t => V(0f, BoltRadius(s, sd, t, seed()), F(R.RunnerRollAt(s, sd, t, seed()))), null, null,
                           t =>
                           {
                               float k = BoltRadius(s, sd, t, seed()) * 2f / F(R.RollDiameter);
                               return V(1f, k, k);
                           });
            roll.FollowSeed(seed);
            YardKit.Cylinder(bolt, Names.BoltBody, Vector3.zero, Vector3.right, full, across, Grey, Solid.NoClimb);
            // Whoever the moving bolt meets is knocked down and carried along its way (the silk is gone behind it).
            var impact = YardKit.Shell(bolt, Names.Hit(Names.Bolt(s, sd)), Vector3.zero, V(across, full + .2f, full + .4f), 5f);
            impact.knockdownSpeed = 3f;
            impact.minSpeed = 1f;
            impact.knockdownSeconds = 1f;
            impact.speedScale = .9f;
            impact.maxPush = 6.5f;
            impact.lift = 1.2f;
            impact.alongShare = 1f;
            impact.replaceSpeed = true;
            impact.cooldown = .5f;

            // The crank at the bolt's home end, outside the lane: a stand, a post with the lamp, the keeper who turns it.
            Vector3 home = from + way * (R.RunnerPush(s, sd) ? 0f : length), outward = V(sd * way.z, 0f, -sd * way.x);
            var crank = Root(b, "RW crank " + Names.Runner(s, sd), home + outward * (wide * .5f + CrankOut), yaw);
            Part(crank, "RW crank stand", V(0f, -.15f, 0f), V(1.2f, .3f, 1.2f), Solid.None);
            Part(crank, "RW crank post", V(sd * -.35f, .6f, 0f), V(.16f, 1.2f, .16f), Solid.None);
            Part(crank, "RW crank handle", V(sd * -.35f, 1.05f, .25f), V(.1f, .1f, .5f), Solid.None);
            Figure(crank, "RW stock keeper", V(sd * .2f, 0f, 0f));
            Lamp(crank, Names.Crank(s, sd), V(sd * -.35f, 1.45f, 0f), .4f, t => R.RunnerCueAt(s, sd, t, seed()));
        }

        // A bolt's radius at a clock time: thick when the silk is wound on it, down to its bare core when all is laid.
        static float BoltRadius(int span, int side, double t, int seed) =>
            F((R.RollBare + (R.RollDiameter - R.RollBare) * (1 - R.RunnerLaid(span, side, t, seed))) / 2);
    }
}
