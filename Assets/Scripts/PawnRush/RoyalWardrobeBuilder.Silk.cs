using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The doorway and beat 2 of the royal wardrobe (R967; R1027: one straight span - design v0.2 7 "문간" and "② 펼쳐지는
    // 비단 길"): the servants' door and its balcony (CP0), whose open north edge the shears' rings rest against; and, from
    // the cutting table straight north to the ironing board, one span of two silk runners. A runner is RunnerTiles tiles
    // (WardrobeMover: lying where the silk covers them, stowed far below where it does not - RunnerTileLaid) and its bolt
    // (a WardrobeMover riding the silk's front edge - RunnerRollAt - and growing from RollBare to RollDiameter as it winds
    // the silk back), with one YardImpact shell that shoves whoever the moving bolt meets along its way: back to the table
    // on the push lane, on to the board on the pull lane. A crank with its lamp (RunnerCueAt) and a stock keeper stand at
    // each bolt's home end, and a second lamp repeats the cue at the lane's other end: the lane is too long to read one
    // lamp from its far end.
    public static partial class RoyalWardrobeBuilder
    {
        // CrankOut: how far beside its lane a crank stands. CrankBack: how far from the lane's end, onto the floor there.
        const float TileThick = .3f, BoltOver = .5f, CrankOut = .9f, CrankBack = .8f;
        static readonly Vector3 Stowed = new Vector3(0f, -40f, 0f);

        static void Doorway(CourseBuilder b)
        {
            float ground = F(R.Ground), ex = F(R.EntryX), door = F(R.DoorwayHalf), z1 = F(R.DoorwayZ1), half = F(R.BalconyHalf), front = F(R.BalconyZ1);
            float rail = F(R.RailThick), south = F(R.SouthWallZ1);
            Slab(b, Names.Doorway, ex - door, ex + door, 0f, z1, ground);
            Slab(b, Names.Balcony, ex - half, ex + half, z1, front, ground);
            Rail(b, "RW rail doorway W", ex - door - rail, ex - door, south, z1 - rail, ground);
            Rail(b, "RW rail doorway E", ex + door, ex + door + rail, south, z1 - rail, ground);
            Rail(b, "RW rail balcony S-W", ex - half - rail, ex - door, z1 - rail, z1, ground);
            Rail(b, "RW rail balcony S-E", ex + door, ex + half + rail, z1 - rail, z1, ground);
            Rail(b, "RW rail balcony W", ex - half - rail, ex - half, z1, front, ground);
            Rail(b, "RW rail balcony E", ex + half, ex + half + rail, z1, front, ground);
            // The front is open where the shears' two rings rest against it, railed beside them.
            float mouth = ShearsMouth;
            Rail(b, "RW rail balcony N-W", ex - half - rail, ex - mouth, front, front + rail, ground);
            Rail(b, "RW rail balcony N-E", ex + mouth, ex + half + rail, front, front + rail, ground);
        }

        // Half the open mouth of the balcony's north edge: the two shut rings and a pawn's width beside them.
        static float ShearsMouth => F(R.RingAside + R.RingHalfWide) + .9f;

        static void Silk(CourseBuilder b, WardrobeRound round)
        {
            for (int span = 0; span < R.SpanCount; span++)
            {
                Runner(b, round, span, R.SideWest);
                Runner(b, round, span, R.SideEast);
            }
        }

        // One runner: its tiles from the near end on, its bolt, the crank at the bolt's home and the repeater lamp at the
        // other end.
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

            // The crank at the bolt's home end, on the floor there beside the lane: a post with the lamp and the keeper who
            // turns it. At the lane's other end a post with a second lamp that shows the same cue.
            bool push = R.RunnerPush(s, sd);
            Vector3 outward = V(sd * way.z, 0f, -sd * way.x) * (wide * .5f + CrankOut);
            Vector3 home = from + way * (push ? -CrankBack : length + CrankBack), away = from + way * (push ? length + CrankBack : -CrankBack);
            var crank = Root(b, "RW crank " + Names.Runner(s, sd), home + outward, yaw);
            Part(crank, "RW crank post", V(sd * -.35f, .6f, 0f), V(.16f, 1.2f, .16f), Solid.None);
            Part(crank, "RW crank handle", V(sd * -.35f, 1.05f, .25f), V(.1f, .1f, .5f), Solid.None);
            Figure(crank, "RW stock keeper", V(sd * .2f, 0f, 0f));
            Lamp(crank, Names.Crank(s, sd), V(sd * -.35f, 1.45f, 0f), .4f, t => R.RunnerCueAt(s, sd, t, seed()));
            var repeat = Root(b, "RW crank repeater " + Names.Runner(s, sd), away + outward, yaw);
            Part(repeat, "RW crank repeater post", V(sd * -.35f, .6f, 0f), V(.16f, 1.2f, .16f), Solid.None);
            Lamp(repeat, Names.Crank(s, sd) + " (far)", V(sd * -.35f, 1.45f, 0f), .4f, t => R.RunnerCueAt(s, sd, t, seed()));
        }

        // A bolt's radius at a clock time: thick when the silk is wound on it, down to its bare core when all is laid.
        static float BoltRadius(int span, int side, double t, int seed) =>
            F((R.RollBare + (R.RollDiameter - R.RollBare) * (1 - R.RunnerLaid(span, side, t, seed))) / 2);
    }
}
