using System;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's course 4 (R1057, the user's plan of 12-11; RoyalWardrobeRules.Robes.cs): the cutting table beyond
    // the shears (R1060 - before that the rails began at the landing), then three times a round rail of turning robes and a
    // rest platform a storey up, and the gate on the last platform.
    //
    // A rail is a round bar that climbs as it turns (RoyalWardrobeRules.Hem); its eight hangers ride it, each a
    // WardrobeMover, and so does the robe under each hanger - a second mover, put away while its hanger is empty this
    // round (the round's seed). A robe hangs flat along its rail and is the wardrobe's one thing to climb but its ladders:
    // "Climb robe r-k", a solid nobody sees with no NoClimbSurface on it or above it - on its outer face only (the face that
    // looks out from the rail's middle; the inner one wears an unclimbable lining). Whoever hangs on it is carried (every
    // Obstacle is an IMovingSurface; RagdollPawn.RideWall). Its top carries on inward as the hanger's shelf: in this game a
    // wall with nothing to stand on at its top drops whoever climbs past it, so a robe has a top to climb onto and ride.
    //
    // What is seen of a robe (pictures) is a robe: on the first rail an ermine-edged cape, on the second a ball gown, on the
    // third a dress uniform, each with its hanger's shoulders and hook. Under the rails there is nothing but the catch
    // volumes.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string Landing = "RW landing", Gate = "RW gate";
            public static string Rest(int floor) => floor == 0 ? Table : "RW rest platform " + floor;
            // The tongue of `floor` under the rail before it (up: whoever rode up steps off here) or after it.
            public static string Tongue(int floor, bool up) => Rest(floor) + " tongue " + (up ? "S" : "N");
            // A rail's hanger k (0..RobeCount - 1) and the robe under it: their WardrobeMover roots.
            public static string Hanger(int rail, int k) => "RW hanger " + (rail + 1) + "-" + (k + 1);
            public static string Robe(int rail, int k) => "RW robe " + (rail + 1) + "-" + (k + 1);
            // The robe's cloth: the one climbable solid.
            public static string ClimbRobe(int rail, int k) => "Climb robe " + (rail + 1) + "-" + (k + 1);
            // A robe's inner face (unclimbable) and the hanger's shelf on its top (a floor), under the robe's root.
            public const string RobeLining = "RW robe lining", Shelf = "RW hanger shelf", RobeLook = "RW robe look";
            public static string RailFrame(int rail) => "RW robe rail " + (rail + 1);
            public static string RailHub(int rail) => "RW robe rail " + (rail + 1) + " hub";
        }

        const float RailBar = .18f, HubWide = 1.1f, LiningThick = .04f;
        const int RailSegments = 36;
        // Where an empty hanger's robe waits: far under the hall.
        static readonly Vector3 Stowed = new Vector3(0f, -60f, 0f);

        static void Rails(CourseBuilder b, WardrobeRound round)
        {
            for (int floor = 0; floor <= R.RailCount; floor++) Rest(b, floor);
            for (int rail = 0; rail < R.RailCount; rail++)
            {
                RailFrame(b, rail);
                Robes(b, round, rail);
            }
            Gate(b);
        }

        // ------------------------------------------------------------------ the landing and the rest platforms

        // Floor 0 the cutting table, 1..RailCount the rest platforms: a block that stands on the hall's floor, railed but where
        // the ways come onto it, with a tongue in under the rail on either side. The table's south edge is open from side to
        // side: the second pair of shears' loops come to it wherever they are near enough.
        static void Rest(CourseBuilder b, int floor)
        {
            string name = Names.Rest(floor);
            float half = F(R.RestWide(floor)), y = F(R.RestY(floor)), z0 = F(R.RestZ0(floor)), z1 = F(R.RestZ1(floor)), rail = F(R.RailThick), tongue = F(R.TongueHalf);
            bool last = floor == R.RailCount;
            FloorNC(b, name, -half, half, F(R.Ground) - SlabDeep, y, z0, z1);
            Rail(b, name + " rail W", -half, -half + rail, z0, z1, y);
            Rail(b, name + " rail E", half - rail, half, z0, z1, y);
            if (floor > 0)
            {
                Rail(b, name + " rail SW", -half, -tongue, z0, z0 + rail, y);
                Rail(b, name + " rail SE", tongue, half, z0, z0 + rail, y);
                Slab(b, Names.Tongue(floor, true), -tongue, tongue, F(R.RailZ(floor - 1) + R.TongueIn), z0, y);
            }
            if (last) return;
            Rail(b, name + " rail NW", -half, -tongue, z1 - rail, z1, y);
            Rail(b, name + " rail NE", tongue, half, z1 - rail, z1, y);
            Slab(b, Names.Tongue(floor, false), -tongue, tongue, z1, F(R.RailZ(floor) - R.TongueIn), y);
        }

        // The gate in the north wall at the last platform's end (the wall is the Shell's): a lamp over it, and the way on.
        static void Gate(CourseBuilder b)
        {
            float gx = F(R.GateX), sill = F(R.ExitY), z = F(R.HallZ1) - F(R.WallThick), tall = F(R.GateTall), half = F(R.GateWide) * .5f;
            var gate = Root(b, Names.Gate, V(gx, sill, z));
            Part(gate, "RW gate frame W", V(-half - .15f, tall * .5f, -.15f), V(.3f, tall, .3f), Solid.None);
            Part(gate, "RW gate frame E", V(half + .15f, tall * .5f, -.15f), V(.3f, tall, .3f), Solid.None);
            Lamp(gate, "Cue gate", V(0f, tall - .6f, -.4f), .6f, t => R.Cue.Go);
        }

        // ------------------------------------------------------------------ the rails

        // Where a rail's bar runs `degrees` from its south point: RailRise over the robes' tops.
        static Vector3 RailBarAt(int rail, double degrees) =>
            V(F(R.RailPointX(rail, degrees)), F(R.Hem(rail, degrees) + R.RobeTall + R.RailRise), F(R.RailPointZ(rail, degrees)));

        // The bar and four spokes (pictures), and its hub standing on the hall's floor.
        static void RailFrame(CourseBuilder b, int rail)
        {
            string name = Names.RailFrame(rail);
            var frame = Root(b, name, Vector3.zero);
            float top = float.MinValue;
            for (int i = 0; i < RailSegments; i++)
            {
                Vector3 p0 = RailBarAt(rail, 360.0 * i / RailSegments), p1 = RailBarAt(rail, 360.0 * (i + 1) / RailSegments), d = p1 - p0;
                top = Mathf.Max(top, p0.y);
                YardKit.Box(frame, name + " bar", (p0 + p1) * .5f, V(RailBar, RailBar, d.magnitude + RailBar * .5f), Grey, Solid.None,
                            Quaternion.LookRotation(d.normalized, Vector3.up));
            }
            float cz = F(R.RailZ(rail)), foot = F(R.Ground);
            YardKit.Cylinder(b.parent, Names.RailHub(rail), V(0f, (foot + top + 1f) * .5f, cz), Vector3.up, HubWide, top + 1f - foot, Grey, Solid.NoClimb);
            for (int s = 0; s < 4; s++)
            {
                Vector3 rim = RailBarAt(rail, 45.0 + 90.0 * s), hub = V(0f, rim.y, cz), d = rim - hub;
                YardKit.Box(frame, name + " spoke", (rim + hub) * .5f, V(RailBar, RailBar, d.magnitude), Grey, Solid.None, Quaternion.LookRotation(d.normalized, Vector3.up));
            }
        }

        // Where robe k of a rail hangs at `t`, from the rail's middle at the section's floor height: the middle of its hem.
        static Vector3 RobeAt(int rail, int k, double t)
        {
            double a = R.RobeAngle(rail, k, t);
            return V(F(R.RailPointX(rail, a)), F(R.Hem(rail, a)), F(R.RailPointZ(rail, a) - R.RailZ(rail)));
        }

        // Flat along the rail: its +z looks out from the rail's middle.
        static Quaternion RobeTurn(int rail, int k, double t) => Quaternion.Euler(0f, F(R.RailYaw(rail, R.RobeAngle(rail, k, t))), 0f);

        static void Robes(CourseBuilder b, WardrobeRound round, int rail)
        {
            Func<int> seed = () => round.Seed;
            float wide = F(R.RobeWide), tall = F(R.RobeTall), thick = F(R.RobeThick), rise = F(R.RailRise), shelf = F(R.ShelfIn), shelfThick = F(R.ShelfThick);
            var middle = V(0f, 0f, F(R.RailZ(rail)));
            Transform look = null;
            for (int k = 0; k < R.RobeCount; k++)
            {
                int r = rail, n = k;   // copied: the lambdas keep their own
                // The hanger (pictures): its trolley on the bar, its hook and its shoulders. Always there.
                var hanger = Root(b, Names.Hanger(r, n), middle);
                hanger.gameObject.AddComponent<WardrobeMover>().Configure(t => RobeAt(r, n, t), t => RobeTurn(r, n, t));
                Part(hanger, "RW hanger trolley", V(0f, tall + rise - .16f, 0f), V(.5f, .14f, .3f), Solid.None);
                Part(hanger, "RW hanger hook", V(0f, tall + .2f + (rise - .2f) * .5f, 0f), V(.1f, rise - .2f, .1f), Solid.None);
                foreach (int s in Sides)
                    YardKit.Box(hanger, "RW hanger shoulder", V(s * .36f, tall + .08f, 0f), V(.8f, .12f, .14f), Grey, Solid.None, Quaternion.Euler(0f, 0f, -s * 18f));

                // The robe: gone (put away far below) while its hanger is empty this round. The root's +z looks out from the
                // rail's middle: the cloth's outer face is climbed, the inner one is lined, and the top carries on inward as
                // the shelf (its top level with the cloth's).
                var robe = Root(b, Names.Robe(r, n), middle);
                var mover = robe.gameObject.AddComponent<WardrobeMover>();
                mover.Configure(t => R.RobeEmpty(r, n, seed()) ? Stowed : RobeAt(r, n, t), t => RobeTurn(r, n, t));
                mover.FollowSeed(seed);
                var cloth = YardKit.Box(robe, Names.ClimbRobe(r, n), V(0f, tall * .5f, 0f), V(wide, tall, thick), Grey, Solid.Solid);
                cloth.GetComponent<MeshRenderer>().enabled = false;
                SeeThrough(cloth);
                var lining = Part(robe, Names.RobeLining, V(0f, (tall - shelfThick) * .5f, -thick * .5f - LiningThick * .5f), V(wide, tall - shelfThick, LiningThick), Solid.NoClimb);
                lining.GetComponent<MeshRenderer>().enabled = false;
                SeeThrough(lining);
                SeeThrough(Walkable(Part(robe, Names.Shelf, V(0f, tall - shelfThick * .5f, -thick * .5f - shelf * .5f), V(wide * .9f, shelfThick, shelf), Solid.NoClimb)));
                // What is seen of it: made once a rail, the others are its copies (one mesh for all).
                if (look == null) look = RobeLook(robe, rail);
                else Object.Instantiate(look.gameObject, robe, false).name = Names.RobeLook;
            }
        }

        // ------------------------------------------------------------------ what a robe looks like (pictures)

        static Transform RobeLook(Transform robe, int rail)
        {
            var look = new GameObject(Names.RobeLook).transform;
            look.SetParent(robe, false);
            if (rail == 0) Cape(look);
            else if (rail == 1) Gown(look);
            else Uniform(look);
            return look;
        }

        static Vector2 P(float x, float y) => new Vector2(x, y);

        // A coronation cape: narrow at the shoulders, wide to the hem, open down the front, edged with ermine.
        static void Cape(Transform look)
        {
            Cloth(look, "RW cape", new[] { P(-.34f, 3.12f), P(.34f, 3.12f), P(.62f, 2.82f), P(.8f, 1.7f), P(.8f, 0f), P(-.8f, 0f), P(-.8f, 1.7f), P(-.62f, 2.82f) }, -.12f, .12f);
            // Its folds.
            foreach (int s in Sides)
            {
                Part(look, "RW cape fold", V(s * .36f, 1.4f, .12f), V(.1f, 2.4f, .08f), Solid.None);
                Part(look, "RW cape fold", V(s * .6f, 1.2f, .12f), V(.1f, 2f, .08f), Solid.None);
                // The ermine down the front opening.
                Part(look, "RW cape ermine", V(s * .13f, 1.42f, .16f), V(.18f, 2.5f, .16f), Solid.None);
                // The collar's ends.
                YardKit.Box(look, "RW cape collar end", V(s * .36f, 2.62f, .16f), V(.28f, .7f, .24f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * 16f));
            }
            YardKit.Cylinder(look, "RW cape collar", V(0f, 2.94f, .06f), Vector3.right, .46f, 1.24f, Grey, Solid.None);
            Part(look, "RW cape hem", V(0f, .18f, 0f), V(1.7f, .36f, .38f), Solid.None);
            YardKit.Ball(look, "RW cape clasp", V(0f, 2.64f, .28f), .24f, Grey, Solid.None);
        }

        // A ball gown: a waist, a bell of a skirt with its flounces, puff sleeves, a bow.
        static void Gown(Transform look)
        {
            Cloth(look, "RW gown skirt", new[] { P(-.3f, 1.82f), P(.3f, 1.82f), P(.58f, 1.35f), P(.74f, .8f), P(.8f, 0f), P(-.8f, 0f), P(-.74f, .8f), P(-.58f, 1.35f) }, -.14f, .14f);
            Cloth(look, "RW gown bodice", new[] { P(-.28f, 1.75f), P(.28f, 1.75f), P(.46f, 2.5f), P(.36f, 2.98f), P(-.36f, 2.98f), P(-.46f, 2.5f) }, -.12f, .12f);
            Part(look, "RW gown sash", V(0f, 1.8f, 0f), V(.66f, .16f, .34f), Solid.None);
            for (int i = 0; i < 3; i++) Part(look, "RW gown flounce", V(0f, .1f + .5f * i, 0f), V(1.66f - .12f * i, .14f, .4f), Solid.None);
            foreach (int s in Sides)
            {
                YardKit.Ball(look, "RW gown puff", V(s * .6f, 2.7f, 0f), .56f, Grey, Solid.None);
                YardKit.Box(look, "RW gown sleeve", V(s * .72f, 2.1f, 0f), V(.2f, .9f, .22f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * 8f));
                YardKit.Box(look, "RW gown bow", V(s * .24f, 1.9f, .22f), V(.4f, .24f, .1f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * 24f));
                for (int i = 0; i < 2; i++)
                    YardKit.Box(look, "RW gown pleat", V(s * (.18f + .26f * i), .85f, .13f), V(.07f, 1.7f, .1f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * (4f + 8f * i)));
            }
            YardKit.Ball(look, "RW gown bow knot", V(0f, 1.88f, .24f), .18f, Grey, Solid.None);
        }

        // A dress uniform: a coat buttoned in two rows, a sash, a belt, epaulettes, sleeves, and the tails parted.
        static void Uniform(Transform look)
        {
            Cloth(look, "RW uniform coat", new[] { P(-.44f, 1.3f), P(.44f, 1.3f), P(.52f, 2.6f), P(.42f, 3.0f), P(-.42f, 3.0f), P(-.52f, 2.6f) }, -.13f, .13f);
            foreach (int s in Sides)
            {
                Cloth(look, "RW uniform tail", new[] { P(s * .05f, 1.4f), P(s * .46f, 1.4f), P(s * .72f, 0f), P(s * .16f, 0f) }, -.12f, .12f);
                YardKit.Box(look, "RW uniform sleeve", V(s * .67f, 2.02f, 0f), V(.25f, 1.65f, .28f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * 5f));
                YardKit.Box(look, "RW uniform cuff", V(s * .74f, 1.26f, 0f), V(.32f, .26f, .34f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * 5f));
                Part(look, "RW uniform epaulette", V(s * .6f, 2.95f, 0f), V(.42f, .12f, .44f), Solid.None);
                for (int i = 0; i < 4; i++)
                {
                    YardKit.Ball(look, "RW uniform button", V(s * .16f, 1.6f + .3f * i, .16f), .12f, Grey, Solid.None);
                    Part(look, "RW uniform fringe", V(s * (.46f + .1f * i), 2.82f, .18f), V(.06f, .18f, .06f), Solid.None);
                }
            }
            Part(look, "RW uniform collar", V(0f, 3.04f, .02f), V(.5f, .2f, .34f), Solid.None);
            Part(look, "RW uniform belt", V(0f, 1.38f, 0f), V(.94f, .16f, .36f), Solid.None);
            YardKit.Box(look, "RW uniform sash", V(0f, 2.15f, 0f), V(.18f, 1.75f, .32f), Grey, Solid.None, Quaternion.Euler(0f, 0f, 28f));
            YardKit.Ball(look, "RW uniform medal", V(.32f, 2.4f, .18f), .2f, Grey, Solid.None);
        }
    }
}
