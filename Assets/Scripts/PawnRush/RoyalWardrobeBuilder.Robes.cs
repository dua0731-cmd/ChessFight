using System;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's robe rails (R1057, the user's plan of 12-11; two of them with the ironing board between from
    // R1062, the user's plan of 12-14; RoyalWardrobeRules.Robes.cs): the cutting table beyond the shears, a round rail of
    // turning robes up to the ironing board (Irons.cs), a second rail from the board's nose up to the last platform, and the
    // gate there. Beside each rail a giant maid either side perfumes the robes (Perfume.cs).
    //
    // A rail is a round bar that climbs as it turns (RoyalWardrobeRules.Hem); its eight hangers ride it, each a
    // WardrobeMover, and so does the robe under each hanger - a second mover, put away while its hanger is empty this
    // round (the round's seed). A robe on its padded hanger is a block a metre thick and is the wardrobe's one thing to
    // climb but its ladders: "Climb robe r-k", a solid nobody sees with no NoClimbSurface on it - on all four faces, so a
    // pawn goes round its edges (RagdollPawn's corners) from the face that looks out from the rail to the one that looks
    // in, where the perfume does not find it. Whoever hangs on it is carried (every Obstacle is an IMovingSurface;
    // RagdollPawn.RideWall). Its top is a board nobody climbs (the hanger's shoulders): in this game a wall with nothing to
    // stand on at its top drops whoever climbs past it, so a robe has a top to climb onto and ride.
    //
    // What is seen of a robe (pictures) is a robe: on the first rail an ermine-edged cape, on the second a ball gown, each
    // with its hanger's shoulders and hook. Under the rails there is nothing but the catch volumes.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string Landing = "RW landing", Gate = "RW gate", LastPlatform = "RW last platform";
            // The rails' floors: 0 the cutting table, 1 the ironing board, RailCount the last platform.
            public static string Rest(int floor) => floor == 0 ? Table : floor < R.RailCount ? IronBoard : LastPlatform;
            // The tongue of `floor` under the rail before it (up: whoever rode up steps off here) or after it.
            public static string Tongue(int floor, bool up) => Rest(floor) + " tongue " + (up ? "S" : "N");
            // A rail's hanger k (0..RobeCount - 1) and the robe under it: their WardrobeMover roots.
            public static string Hanger(int rail, int k) => "RW hanger " + (rail + 1) + "-" + (k + 1);
            public static string Robe(int rail, int k) => "RW robe " + (rail + 1) + "-" + (k + 1);
            // The robe's cloth: the one climbable solid.
            public static string ClimbRobe(int rail, int k) => "Climb robe " + (rail + 1) + "-" + (k + 1);
            // The board on a robe's top (a floor), under the robe's root, and what is seen of the robe.
            public const string Shelf = "RW hanger shelf", RobeLook = "RW robe look";
            public static string RailFrame(int rail) => "RW robe rail " + (rail + 1);
            public static string RailHub(int rail) => "RW robe rail " + (rail + 1) + " hub";
        }

        const float RailBar = .18f, HubWide = 1.1f;
        const int RailSegments = 36;
        // Where an empty hanger's robe waits: far under the hall.
        static readonly Vector3 Stowed = new Vector3(0f, -60f, 0f);

        static void Rails(CourseBuilder b, WardrobeRound round)
        {
            Rest(b, 0);
            IroningBoard(b);
            Rest(b, R.RailCount);
            for (int rail = 0; rail < R.RailCount; rail++)
            {
                RailFrame(b, rail);
                Robes(b, round, rail);
                Perfume(b, round, rail);
            }
            Gate(b);
        }

        // ------------------------------------------------------------------ the cutting table and the last platform

        // Floor 0 the cutting table, floor RailCount the last platform (the ironing board between them is Irons.cs's): a
        // block that stands on the hall's floor, railed but where the ways come onto it, with a tongue in under its rail.
        // The table's south edge is open TableMouth either side of the middle line, where the second pair of shears' loops
        // come to it, and railed beyond (R1102: open from side to side before - with the pairs opening less, a loop swung out
        // must lie to the side of the way, not before it).
        static void Rest(CourseBuilder b, int floor)
        {
            string name = Names.Rest(floor);
            float half = F(R.RestWide(floor)), y = F(R.RestY(floor)), z0 = F(R.RestZ0(floor)), z1 = F(R.RestZ1(floor)), rail = F(R.RailThick);
            bool last = floor == R.RailCount;
            FloorNC(b, name, -half, half, F(R.Ground) - SlabDeep, y, z0, z1);
            Rail(b, name + " rail W", -half, -half + rail, z0, z1, y);
            Rail(b, name + " rail E", half - rail, half, z0, z1, y);
            if (floor == 0)
            {
                float mouth = F(R.TableMouth);
                Rail(b, name + " rail SW", -half, -mouth, z0, z0 + rail, y);
                Rail(b, name + " rail SE", mouth, half, z0, z0 + rail, y);
            }
            if (floor > 0) Tongue(b, floor, true, half);
            if (!last) Tongue(b, floor, false, half);
        }

        // A floor's tongue under the rail before it (up) or after it, and the rails either side of where it leaves the
        // floor's edge (`half`: how far that edge reaches either side).
        static void Tongue(CourseBuilder b, int floor, bool up, float half)
        {
            string name = Names.Rest(floor);
            float tongue = F(R.TongueHalf), y = F(R.RestY(floor)), rail = F(R.RailThick);
            if (up)
            {
                float z0 = F(R.RestZ0(floor));
                Rail(b, name + " rail SW", -half, -tongue, z0, z0 + rail, y);
                Rail(b, name + " rail SE", tongue, half, z0, z0 + rail, y);
                Slab(b, Names.Tongue(floor, true), -tongue, tongue, F(R.RailZ(floor - 1) + R.TongueHigh), z0, y);
                return;
            }
            float z1 = F(R.RestZ1(floor));
            Rail(b, name + " rail NW", -half, -tongue, z1 - rail, z1, y);
            Rail(b, name + " rail NE", tongue, half, z1 - rail, z1, y);
            Slab(b, Names.Tongue(floor, false), -tongue, tongue, z1, F(R.RailZ(floor) - R.TongueLow), y);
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
            float wide = F(R.RobeWide), tall = F(R.RobeTall), thick = F(R.RobeThick), rise = F(R.RailRise), cap = F(R.CapThick);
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
                // rail's middle. The cloth is climbed on every face; the board on its top is the floor a climber comes up onto.
                var robe = Root(b, Names.Robe(r, n), middle);
                var mover = robe.gameObject.AddComponent<WardrobeMover>();
                mover.Configure(t => R.RobeEmpty(r, n, seed()) ? Stowed : RobeAt(r, n, t), t => RobeTurn(r, n, t));
                mover.FollowSeed(seed);
                var cloth = YardKit.Box(robe, Names.ClimbRobe(r, n), V(0f, (tall - cap) * .5f, 0f), V(wide, tall - cap, thick), Grey, Solid.Solid);
                cloth.GetComponent<MeshRenderer>().enabled = false;
                SeeThrough(cloth);
                SeeThrough(Walkable(Part(robe, Names.Shelf, V(0f, tall - cap * .5f, 0f), V(wide, cap, thick), Solid.NoClimb)));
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
            float half = F(R.RobeThick) * .5f;
            if (rail == 0) Cape(look, half);
            else Gown(look, half);
            return look;
        }

        static Vector2 P(float x, float y) => new Vector2(x, y);

        // A coronation cape on its padded hanger, `half` thick either side of its middle: narrow at the shoulders, wide to
        // the hem, open down the front (the face that looks out from the rail) and edged with ermine there; folds down its
        // back.
        static void Cape(Transform look, float half)
        {
            float body = half - .06f;
            Cloth(look, "RW cape", new[] { P(-.34f, 3.08f), P(.34f, 3.08f), P(.62f, 2.82f), P(.8f, 1.7f), P(.8f, 0f), P(-.8f, 0f), P(-.8f, 1.7f), P(-.62f, 2.82f) }, -body, body);
            foreach (int s in Sides)
            {
                // Its folds, front and back.
                foreach (int face in Sides)
                {
                    Part(look, "RW cape fold", V(s * .36f, 1.4f, face * body), V(.1f, 2.4f, .1f), Solid.None);
                    Part(look, "RW cape fold", V(s * .6f, 1.2f, face * body), V(.1f, 2f, .1f), Solid.None);
                }
                // The ermine down the front opening.
                Part(look, "RW cape ermine", V(s * .13f, 1.42f, body + .03f), V(.18f, 2.5f, .14f), Solid.None);
                // The collar's ends.
                YardKit.Box(look, "RW cape collar end", V(s * .36f, 2.62f, body + .03f), V(.28f, .7f, .16f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * 16f));
            }
            Part(look, "RW cape back fold", V(0f, 1.3f, -body), V(.12f, 2.6f, .1f), Solid.None);
            Part(look, "RW cape collar", V(0f, 2.9f, 0f), V(1.16f, .36f, half * 2f + .04f), Solid.None);
            Part(look, "RW cape hem", V(0f, .18f, 0f), V(1.66f, .36f, half * 2f + .06f), Solid.None);
            YardKit.Ball(look, "RW cape clasp", V(0f, 2.64f, body + .08f), .24f, Grey, Solid.None);
        }

        // A ball gown: a waist, a bell of a skirt with its flounces, puff sleeves, a bow in front and one behind.
        static void Gown(Transform look, float half)
        {
            float body = half - .06f;
            Cloth(look, "RW gown skirt", new[] { P(-.3f, 1.82f), P(.3f, 1.82f), P(.58f, 1.35f), P(.74f, .8f), P(.8f, 0f), P(-.8f, 0f), P(-.74f, .8f), P(-.58f, 1.35f) }, -body, body);
            Cloth(look, "RW gown bodice", new[] { P(-.28f, 1.75f), P(.28f, 1.75f), P(.46f, 2.5f), P(.36f, 3.08f), P(-.36f, 3.08f), P(-.46f, 2.5f) }, -body + .06f, body - .06f);
            Part(look, "RW gown sash", V(0f, 1.8f, 0f), V(.66f, .16f, half * 2f + .04f), Solid.None);
            for (int i = 0; i < 3; i++) Part(look, "RW gown flounce", V(0f, .1f + .5f * i, 0f), V(1.64f - .12f * i, .14f, half * 2f + .06f), Solid.None);
            foreach (int s in Sides)
            {
                YardKit.Ball(look, "RW gown puff", V(s * .58f, 2.7f, 0f), .52f, Grey, Solid.None);
                foreach (int face in Sides)
                {
                    YardKit.Box(look, "RW gown bow", V(s * .24f, 1.9f, face * (body + .04f)), V(.4f, .24f, .1f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * 24f));
                    for (int i = 0; i < 2; i++)
                        YardKit.Box(look, "RW gown pleat", V(s * (.18f + .26f * i), .85f, face * body), V(.07f, 1.7f, .1f), Grey, Solid.None, Quaternion.Euler(0f, 0f, s * (4f + 8f * i)));
                }
            }
            foreach (int face in Sides) YardKit.Ball(look, "RW gown bow knot", V(0f, 1.88f, face * (body + .06f)), .18f, Grey, Solid.None);
        }
    }
}
