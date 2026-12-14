using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's course 3, the tailor's shears (R1060, the user's plan of 12-13; R1102 opens them less, with longer
    // handles: RoyalWardrobeRules.Shears.cs): the
    // landing both lanes of chests come out on, its north edge open at a mouth; two pairs of shears end to end over the drop,
    // the first with its finger loops at the landing and its blades north, the second the other way about with its loops at
    // the cutting table (the table itself is the rails' floor 0: the Robes partial builds it).
    //
    // A pair is two arms (WardrobeMovers turning about the screw by ShearAngle, one each way), each a blade on one side of
    // the screw and a shank and a finger loop on the other, and the fixed boss over the screw between them, on a post that
    // stands on the hall's floor. The arms are floors (nobody climbs them) and carry whoever stands on them (every Obstacle
    // is an IMovingSurface). The loops' eyes are holes.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string Table = "RW cutting table", BladeBody = "RW shears blade", ShankBody = "RW shears shank", LoopBody = "RW shears loop";
            // A pair's arm, named by the side its blade lies on in the pair's own frame (R right, L left): a WardrobeMover root.
            public static string ShearArm(int shear, int side) => "RW shears " + (shear + 1) + " arm " + (side < 0 ? "L" : "R");
            public static string Boss(int shear) => "RW shears boss " + (shear + 1);
        }

        // The shank's top lies ShankUnder under the loop's, which it reaches into, and the boss reaches BossUnder under the
        // arms: no two tops lie in one plane.
        const float ShankUnder = .01f, BossUnder = .1f, ScrewPost = 1.3f;

        // ------------------------------------------------------------------ the landing

        // Where both lanes end: railed but where the lanes come onto it and at its north edge's mouth, where the first pair's
        // loops come to it.
        static void Landing(CourseBuilder b)
        {
            float half = F(R.LandHalf), y = F(R.ChestY), z0 = F(R.LandZ0), z1 = F(R.LandZ1), rail = F(R.RailThick), lane0 = F(R.LaneX - R.ChestHalf),
                  mouth = F(R.LandMouth);
            FloorNC(b, Names.Landing, -half, half, F(R.Ground) - SlabDeep, y, z0, z1);
            Rail(b, Names.Landing + " rail W", -half, -half + rail, z0, z1, y);
            Rail(b, Names.Landing + " rail E", half - rail, half, z0, z1, y);
            Rail(b, Names.Landing + " rail S", -lane0, lane0, z0, z0 + rail, y);   // between the two lanes
            Rail(b, Names.Landing + " rail NW", -half, -mouth, z1 - rail, z1, y);
            Rail(b, Names.Landing + " rail NE", mouth, half, z1 - rail, z1, y);
        }

        // ------------------------------------------------------------------ the two pairs

        static void Shears(CourseBuilder b)
        {
            float y = F(R.ShearY), thick = F(R.BladeThick), px = F(R.ShearX), proud = F(R.BossProud), ground = F(R.Ground);
            for (int i = 0; i < R.ShearCount; i++)
            {
                int n = i;   // copied: the lambdas keep their own
                float pz = F(R.ShearZ[n]);
                // The boss over the screw: the one part of a pair that never moves, and where a pawn waits. Its post stands on
                // the hall's floor (a picture: what the pair lies on).
                Round(b, Names.Boss(n), px, pz, F(R.BossRadius), y + proud, thick + proud + BossUnder);
                b.Cylinder("RW shears screw post", V(px, ground, pz), ScrewPost, y - thick - BossUnder - ground, Grey, false);
                foreach (int side in new[] { -1, 1 })
                {
                    int sd = side;
                    // An arm in the pair's own frame: the Rules' outlines are the right arm's, the left arm's are their
                    // mirror in x, and it turns the other way. A pair that faces south is the same pair, turned round.
                    var arm = Root(b, Names.ShearArm(n, sd), V(px, y, pz), R.ShearFace[n] > 0 ? 0f : 180f);
                    arm.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.AngleAxis(sd * F(R.ShearAngle(n, t)), Vector3.up));
                    Walkable(Prism(arm, Names.BladeBody, ArmOutline(R.BladeOutlineX, R.BladeOutlineZ, sd), -thick, 0f, Grey, Solid.NoClimb));
                    Walkable(Prism(arm, Names.ShankBody, ArmOutline(R.ShankOutlineX, R.ShankOutlineZ, sd), -thick, -ShankUnder, Grey, Solid.NoClimb));
                    // The finger loop: LoopSegments parts between its outer line and its eye, each sharing its two ends with
                    // its neighbours - no slot between them, and the eye is a hole.
                    for (int k = 0; k < R.LoopSegments; k++)
                    {
                        double d0 = 360.0 * k / R.LoopSegments, d1 = 360.0 * (k + 1) / R.LoopSegments;
                        var part = new[] { LoopCorner(d0, true, sd), LoopCorner(d1, true, sd), LoopCorner(d1, false, sd), LoopCorner(d0, false, sd) };
                        Walkable(Prism(arm, Names.LoopBody, part, -thick, 0f, Grey, Solid.NoClimb));
                    }
                }
                // On the screw: the lamp that tells when the two pairs' points meet.
                var screw = Root(b, "RW shears screw " + (n + 1), V(px, y + proud, pz));
                Part(screw, "RW shears screw head", V(0f, .12f, 0f), V(.5f, .24f, .5f), Solid.None);
                Part(screw, "RW shears screw lamp post", V(0f, 1f, 0f), V(.12f, 1.6f, .12f), Solid.None);
                Lamp(screw, "Cue shears points " + (n + 1), V(0f, 1.95f, 0f), .5f, t => R.ShearTipCue(t));
            }
            // The lamps by the two floors: whether a pair's loops are near enough to step or jump onto (off) them.
            float land = F(R.LandZ1) - .5f, mouth = F(R.LandMouth) - .4f, table = F(R.TableZ0) + .5f, wide = F(R.TableMouth) - .4f;
            foreach (int s in new[] { -1, 1 })
            {
                HandleLamp(b, 0, V(px + s * mouth, y, land));
                HandleLamp(b, 1, V(px + s * wide, y, table));
            }
        }

        static void HandleLamp(CourseBuilder b, int shear, Vector3 at)
        {
            var post = Root(b, "RW shears lamp post " + (shear + 1), at);
            Part(post, "RW shears lamp post", V(0f, .8f, 0f), V(.16f, 1.6f, .16f), Solid.None);
            Lamp(post, "Cue shears loops " + (shear + 1), V(0f, 1.85f, 0f), .45f, t => R.ShearHandleCue(shear, t));
        }

        // The (x, z) corners the Rules give for the right arm, as the arm on `side` has them.
        static Vector2[] ArmOutline(double[] x, double[] z, int side)
        {
            var outline = new Vector2[x.Length];
            for (int i = 0; i < outline.Length; i++) outline[i] = new Vector2(side * F(x[i]), F(z[i]));
            return outline;
        }

        static Vector2 LoopCorner(double degrees, bool outer, int side) => new Vector2(side * F(R.LoopX(degrees, outer)), F(R.LoopZ(degrees, outer)));
    }
}
