using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The tailor's shears, the clasp platform and the slide (R967; R1055: the user's revision of 12-10).
    //   the shears     float in the air between the two pearl ways, held by nothing (the user: "그냥 가위가 공중에 떠있는
    //                  상태로 만들어줘. 다른 거에 매달려고 하지 마"): two arms, WardrobeMovers turning about the screw by
    //                  ShearAngle, each a blade north of the screw, the cross piece through it, a shank and a finger ring south
    //                  of it. Open, a blade's tip and a ring each stand a jump from the ways (RoyalWardrobeRules.ShearGap) and
    //                  never touch a pearl; shut, they lie out of reach. Whoever rides an arm across is carried to the other
    //                  way. Lamps on the hall's side walls show when they stand open.
    //   the clasp      the platform both pearl ways end on (CP2), on a beam across the hall from wall to wall; railed but
    //                  where the ways come in and where the slide leaves.
    //   the slide      the pressed silk from the middle of the platform's north edge, turning west and down to the merge
    //                  floor: too steep to walk and slippery, with three button bumpers and a lip on its outer edge, on two
    //                  posts.
    public static partial class RoyalWardrobeBuilder
    {
        // ------------------------------------------------------------------ the floating shears

        // The shank's top lies ShankUnder under the ring's, which it reaches into: no two tops lie in one plane.
        const float ShankUnder = .01f, WallLampOut = .45f, WallLampUp = 2.4f;

        static void Shears(CourseBuilder b)
        {
            float thick = F(R.BladeThick), px = F(R.PivotX), pz = F(R.PivotZ);
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                int sd = side;   // copied: the lambda keeps its own
                // An arm, named by the side its blade lies on: the Rules' outlines are the east arm's, the west arm's are
                // their mirror in x, and it turns the other way. The west arm lies ShearStack under the east one, so where
                // they cross no two tops lie in one plane.
                float top = F(R.ShearTop) - (sd == R.SideWest ? F(R.ShearStack) : 0f);
                var arm = Root(b, Names.Blade(sd), V(px, top, pz));
                arm.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.AngleAxis(sd * F(R.ShearAngle(t)), Vector3.up));
                Walkable(Prism(arm, Names.BladeBody, ArmOutline(R.BladeOutlineX, R.BladeOutlineZ, sd), -thick, 0f, Grey, Solid.NoClimb));
                Walkable(Prism(arm, Names.CrossBody, ArmOutline(R.CrossOutlineX, R.CrossOutlineZ, sd), -thick, 0f, Grey, Solid.NoClimb));
                Walkable(Prism(arm, Names.ShankBody, ArmOutline(R.ShankOutlineX, R.ShankOutlineZ, sd), -thick, -ShankUnder, Grey, Solid.NoClimb));
                // The finger ring: RingSegments parts between its outer line and its hole, each sharing its two ends with its
                // neighbours - no slot between them, and the hole is a hole.
                for (int k = 0; k < R.RingSegments; k++)
                {
                    double d0 = 360.0 * k / R.RingSegments, d1 = 360.0 * (k + 1) / R.RingSegments;
                    var part = new[] { RingCorner(d0, true, sd), RingCorner(d1, true, sd), RingCorner(d1, false, sd), RingCorner(d0, false, sd) };
                    Walkable(Prism(arm, Names.RingBody, part, -thick, 0f, Grey, Solid.NoClimb));
                }
            }
            // The screw's head (a picture on the east arm's top).
            YardKit.Cylinder(b.parent, "RW shears screw", V(px, F(R.ShearTop) + .06f, pz), Vector3.up, .7f, .12f, Grey, Solid.None);
            // The lamps, on both side walls over the ways: where the rings cross, at the screw and where the tips cross.
            float wall = F(R.HallHalf), y = F(R.WayY) + WallLampUp;
            foreach (float z in new[] { F(R.RingCrossZ), pz, F(R.TipCrossZ) })
                foreach (float x in new[] { -wall + WallLampOut, wall - WallLampOut })
                {
                    var post = Root(b, "RW shears lamp bracket", V(x, y, z));
                    Part(post, "RW shears lamp bracket", V(x < 0f ? -WallLampOut * .5f : WallLampOut * .5f, 0f, 0f), V(WallLampOut, .12f, .12f), Solid.None);
                    Lamp(post, "Cue shears", Vector3.zero, .5f, t => R.ShearCueAt(t));
                }
        }

        // The (x, z) corners the Rules give for the arm whose blade lies east, as the arm on `side` has them.
        static Vector2[] ArmOutline(double[] x, double[] z, int side)
        {
            var outline = new Vector2[x.Length];
            for (int i = 0; i < outline.Length; i++) outline[i] = new Vector2(side * F(x[i]), F(z[i]));
            return outline;
        }

        static Vector2 RingCorner(double degrees, bool outer, int side) => new Vector2(side * F(R.RingX(degrees, outer)), F(R.RingZ(degrees, outer)));

        // ------------------------------------------------------------------ the clasp platform

        const float BeamUnder = .7f, BeamHalfDeep = .8f, ClaspRailIn = .3f;

        static void Clasp(CourseBuilder b)
        {
            float half = F(R.ClaspHalf), z0 = F(R.ClaspZ0), z1 = F(R.ClaspZ1), y = F(R.ClaspY), rail = F(R.RailThick), wall = F(R.HallHalf);
            Slab(b, Names.Clasp, -half, half, z0, z1, y);
            // What it lies on: a beam across the hall from wall to wall (a picture under it).
            float mid = (z0 + z1) * .5f;
            Picture(b, "RW clasp beam", V(-wall, y - SlabDeep - BeamUnder, mid - BeamHalfDeep), V(wall, y - SlabDeep, mid + BeamHalfDeep));
            // Railed at both ends; along its north edge but for the slide's mouth (its inner edge to the lip's outer one);
            // along its south edge between the two ways, so the shears' tips are no way onto it.
            float mouth0 = F(R.SlideX(0, R.SlideRadius - R.SlideWide / 2)), mouth1 = F(R.SlideX(0, R.SlideRadius + R.SlideWide / 2)) + LipThick;
            float inner = F(R.WayEdge) - ClaspRailIn;
            Rail(b, "RW rail clasp W", -half - rail, -half, z0, z1 + rail, y);
            Rail(b, "RW rail clasp E", half, half + rail, z0, z1 + rail, y);
            Rail(b, "RW rail clasp N-W", -half, mouth0, z1, z1 + rail, y);
            Rail(b, "RW rail clasp N-E", mouth1, half, z1, z1 + rail, y);
            Rail(b, "RW rail clasp S", -inner, inner, z0, z0 + rail, y);
        }

        // ------------------------------------------------------------------ the silk slide

        const float SlideThick = .4f, LipThick = .3f, SlidePost = .6f;
        static readonly double[] SlidePostAngle = { 30, 60 };

        static void Slide(CourseBuilder b)
        {
            int count = R.SlideSegments;
            float lip = F(R.SlideLip);
            double inner = R.SlideRadius - R.SlideWide / 2, outer = R.SlideRadius + R.SlideWide / 2;
            var silk = new PhysicsMaterial("RW pressed silk")
            {
                dynamicFriction = .02f,
                staticFriction = .02f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f
            };
            // Each part is a wedge whose four top corners lie on the silk itself (the Rules' SlideTop: the fall, and the bank
            // that eases in and out), so it shares its whole edge with the next part, with the platform's edge and with the
            // merge floor: no step to catch a sliding pawn and no slot between parts. (Boxes cannot: on a banked turn their
            // inner ends overlap into saw teeth and their outer ends gape.)
            for (int k = 0; k < count; k++)
            {
                double a0 = 90.0 * k / count, a1 = 90.0 * (k + 1) / count;
                var part = Wedge(b.parent, Names.SlidePart, SlidePoint(a0, inner), SlidePoint(a0, outer), SlidePoint(a1, outer), SlidePoint(a1, inner), SlideThick, Grey,
                                 Solid.NoClimb);
                Walkable(part, true);
                part.GetComponent<Collider>().sharedMaterial = silk;
                // The lip stands on the outer edge, its top level across.
                Vector3 up = Vector3.up * lip;
                Wedge(b.parent, "RW silk slide lip", SlidePoint(a0, outer) + up, SlidePoint(a0, outer + LipThick, outer) + up, SlidePoint(a1, outer + LipThick, outer) + up,
                      SlidePoint(a1, outer) + up, lip + SlideThick, Grey, Solid.NoClimb);
            }
            // The button bumpers stand on the silk, sunk a little so the bank leaves no slit under them.
            float tall = F(R.ButtonTall);
            for (int i = 0; i < R.ButtonRadius.Length; i++)
            {
                Vector3 at = SlidePoint(R.ButtonAngle[i], R.ButtonRadius[i]);
                at.y += tall * .5f - .15f;
                YardKit.Cylinder(b.parent, "RW button bumper " + (i + 1), at, Vector3.up, F(R.ButtonDiameter), tall, Grey, Solid.NoClimb);
            }
            // What it stands on: two posts from the merge floor to its middle line.
            float ground = F(R.Ground);
            foreach (double a in SlidePostAngle)
            {
                Vector3 at = SlidePoint(a, R.SlideRadius);
                float top = at.y - SlideThick;
                YardKit.Cylinder(b.parent, "RW silk slide post", V(at.x, (ground + top) * .5f, at.z), Vector3.up, SlidePost, top - ground, Grey, Solid.NoClimb);
            }
        }

        // A point of the silk at plan angle `degrees` (0 the platform's edge, 90 the merge floor) and `radius` from the slide's
        // centre.
        static Vector3 SlidePoint(double degrees, double radius) => SlidePoint(degrees, radius, radius);

        // The same in plan, at the height the silk has `heightRadius` from the centre (the lip's outer corners stand as high
        // as its inner ones).
        static Vector3 SlidePoint(double degrees, double radius, double heightRadius) =>
            V(F(R.SlideX(degrees, radius)), F(R.SlideTop(degrees, heightRadius)), F(R.SlideZ(degrees, radius)));
    }
}
