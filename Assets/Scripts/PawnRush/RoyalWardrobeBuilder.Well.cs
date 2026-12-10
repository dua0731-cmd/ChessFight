using System;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The north part of the royal wardrobe (R968; R1055: the user's revision of 12-10 - the slide and the dress meet, then the
    // rotating robe rails, then the gate): the merge floor (CP4), course 4 the robe rails with the hat-box island (CP5) under
    // their hand-over, the west landing (CP6) and the gate.
    //
    // The merge floor runs on under both rails - no pit: whoever falls off a robe lands on it and tries again from rail 1.
    // The island and the west landing stand on it, their sides never climbed: the robes are the only way up.
    //
    // A rail is a round bar that climbs as it turns (RoyalWardrobeRules.Hem); its eight hangers ride it, each a
    // WardrobeMover, and so does the robe under each hanger - a second mover, put away while its hanger is empty this
    // round (the round's seed). A robe hangs flat along its rail and is the wardrobe's one thing to climb: "Climb robe
    // r-k", a solid with no NoClimbSurface on it or above it - on its outer face only (the face that looks out from the
    // rail's middle; the inner one wears an unclimbable lining). Whoever hangs on it is carried (every Obstacle is an
    // IMovingSurface; RagdollPawn.RideWall). Its top carries on inward as the hanger's shelf: in this game a wall with
    // nothing to stand on at its top drops whoever climbs past it, so a robe has a top to climb onto and ride.
    //
    // There is no kick off a wall either (a jump on a wall is a lunge up it), so the hand-over between the rails is one of:
    // a hop from shelf to shelf where the rails meet (0.7 m between the two robes' faces, both going south); a jump off
    // the shelf with the grab held, onto the other robe's face; or letting go over the island and catching a robe from its
    // top.
    //
    // The brushes and the covers are WardrobeBrush boxes: whoever has a part inside lets go. The low brush stands at rail
    // 1's north point and takes the lowest Brush1Band of every robe; the travelling brush at rail 2's south point is a tall
    // head on a mover (Brush2Bottom) - down, it leaves only the shelf free, up, the foot of the robe; a cover on each rail's
    // way home takes robe and shelf. Their rollers, plates and columns are pictures - a pawn on a robe is kinematic and
    // passes through solids anyway. Each rail's hub stands on the floor (a solid: walkers go round it).
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            // A rail's hanger k (0..RobeCount - 1) and the robe under it: their WardrobeMover roots.
            public static string Hanger(int rail, int k) => "RW hanger " + rail + "-" + (k + 1);
            public static string Robe(int rail, int k) => "RW robe " + rail + "-" + (k + 1);
            // The robe's cloth: the one climbable solid.
            public static string ClimbRobe(int rail, int k) => "Climb robe " + rail + "-" + (k + 1);
            // A robe's inner face (unclimbable) and the hanger's shelf on its top (a floor), under the robe's root.
            public const string RobeLining = "RW robe lining", Shelf = "RW hanger shelf";
            public static string Brush(int rail) => "RW brush " + rail;
            public static string Cover(int rail) => "RW robe cover " + rail;
            public static string RailHub(int rail) => "RW robe rail " + rail + " hub";
        }

        const float RailBar = .18f, HubWide = 1.1f, ColumnWide = .3f, RollerThick = .5f, RollerGap = .12f, CoverPlate = .12f, LiningThick = .04f;
        const int RailSegments = 36;
        // Where an empty hanger's robe waits: far under the hall, under the catch volume.
        static readonly Vector3 Stowed = new Vector3(0f, -60f, 0f);

        static void Well(CourseBuilder b, WardrobeRound round)
        {
            float ground = F(R.Ground), foot = ground - SlabDeep;
            // The merge floor: the whole north part, under the rails.
            Slab(b, Names.MergeFloor, F(R.HallWestX), F(R.NorthX1), F(R.NorthZ0), F(R.HallZ1), ground);
            FloorNC(b, Names.Island, F(R.MidX0), F(R.MidX1), foot, F(R.MidY), F(R.MidZ0), F(R.MidZ1));
            FloorNC(b, Names.WestLanding, F(R.WestX0), F(R.WestX1), foot, F(R.WestY), F(R.WestZ0), F(R.WestZ1));
            FloorNC(b, Names.WestTongue, F(R.WestX1), F(R.WestTongueX1), foot, F(R.WestY), F(R.WestTongueZ0), F(R.WestTongueZ1));
            for (int rail = 1; rail <= 2; rail++)
            {
                RailFrame(b, rail);
                Robes(b, round, rail);
                Brush(b, rail);
                Cover(b, rail);
            }
            Gate(b);
        }

        // The gate in the north wall at the west landing's north end (the wall is the Shell's): a lamp over it, and the
        // way on.
        static void Gate(CourseBuilder b)
        {
            float gx = F(R.GateX), sill = F(R.ExitY), z = F(R.GateZ) - F(R.WallThick), tall = F(R.GateTall), half = F(R.GateWide) * .5f;
            var gate = Root(b, Names.Gate, V(gx, sill, z));
            Part(gate, "RW gate frame W", V(-half - .15f, tall * .5f, -.15f), V(.3f, tall, .3f), Solid.None);
            Part(gate, "RW gate frame E", V(half + .15f, tall * .5f, -.15f), V(.3f, tall, .3f), Solid.None);
            Lamp(gate, "Cue gate", V(0f, tall - .6f, -.4f), .6f, t => R.Cue.Go);
        }

        // ------------------------------------------------------------------ the rails and what rides them

        // Where a rail's bar runs at plan angle `degrees`: RailRise over the robes' tops.
        static Vector3 RailBarAt(int rail, double degrees) =>
            V(F(R.RailPointX(rail, degrees)), F(R.Hem(rail, degrees) + R.RobeTall + R.RailRise), F(R.RailPointZ(degrees)));

        // The bar and four spokes (pictures), and its hub standing on the floor.
        static void RailFrame(CourseBuilder b, int rail)
        {
            string name = "RW robe rail " + rail;
            var frame = Root(b, name, Vector3.zero);
            float top = float.MinValue;
            for (int i = 0; i < RailSegments; i++)
            {
                Vector3 p0 = RailBarAt(rail, 360.0 * i / RailSegments), p1 = RailBarAt(rail, 360.0 * (i + 1) / RailSegments), d = p1 - p0;
                top = Mathf.Max(top, p0.y);
                YardKit.Box(frame, name + " bar", (p0 + p1) * .5f, V(RailBar, RailBar, d.magnitude + RailBar * .5f), Grey, Solid.None,
                            Quaternion.LookRotation(d.normalized, Vector3.up));
            }
            float cx = F(R.RailX(rail)), cz = F(R.RailZ), foot = F(R.Ground);
            YardKit.Cylinder(b.parent, Names.RailHub(rail), V(cx, (foot + top + 1f) * .5f, cz), Vector3.up, HubWide, top + 1f - foot, Grey, Solid.NoClimb);
            for (int s = 0; s < 4; s++)
            {
                Vector3 rim = RailBarAt(rail, 45.0 + 90.0 * s), hub = V(cx, rim.y, cz), d = rim - hub;
                YardKit.Box(frame, name + " spoke", (rim + hub) * .5f, V(RailBar, RailBar, d.magnitude), Grey, Solid.None, Quaternion.LookRotation(d.normalized, Vector3.up));
            }
        }

        // Where robe k of a rail hangs at `t`, from the rail's middle at the section's floor height: the middle of its hem.
        static Vector3 RobeAt(int rail, int k, double t)
        {
            double a = R.RobeAngle(rail, k, t), rad = a * Math.PI / 180.0;
            return V(F(R.RailRadius * Math.Cos(rad)), F(R.Hem(rail, a)), F(R.RailRadius * Math.Sin(rad)));
        }

        // Flat along the rail: its +z looks out from the rail's middle.
        static Quaternion RobeTurn(int rail, int k, double t) => Quaternion.Euler(0f, 90f - F(R.RobeAngle(rail, k, t)), 0f);

        static void Robes(CourseBuilder b, WardrobeRound round, int rail)
        {
            Func<int> seed = () => round.Seed;
            float wide = F(R.RobeWide), tall = F(R.RobeTall), thick = F(R.RobeThick), rise = F(R.RailRise), shelf = F(R.ShelfIn), shelfThick = F(R.ShelfThick);
            var middle = V(F(R.RailX(rail)), 0f, F(R.RailZ));
            for (int k = 0; k < R.RobeCount; k++)
            {
                int r = rail, n = k;   // copied: the lambdas keep their own
                // The hanger (pictures): a hook down from the rail's bar and its trolley on the bar. Always there.
                var hanger = Root(b, Names.Hanger(r, n), middle);
                hanger.gameObject.AddComponent<WardrobeMover>().Configure(t => RobeAt(r, n, t), t => RobeTurn(r, n, t));
                Part(hanger, "RW hanger hook", V(0f, tall + rise * .5f, 0f), V(.1f, rise, .1f), Solid.None);
                Part(hanger, "RW hanger trolley", V(0f, tall + rise - .16f, 0f), V(.5f, .14f, .3f), Solid.None);

                // The robe: gone (put away far below) while its hanger is empty this round. The root's +z looks out from the
                // rail's middle: the cloth's outer face is climbed, the inner one is lined, and the top carries on inward as
                // the shelf (its top level with the cloth's).
                var robe = Root(b, Names.Robe(r, n), middle);
                var mover = robe.gameObject.AddComponent<WardrobeMover>();
                mover.Configure(t => R.RobeEmpty(r, n, seed()) ? Stowed : RobeAt(r, n, t), t => RobeTurn(r, n, t));
                mover.FollowSeed(seed);
                SeeThrough(YardKit.Box(robe, Names.ClimbRobe(r, n), V(0f, tall * .5f, 0f), V(wide, tall, thick), Grey, Solid.Solid));
                Part(robe, Names.RobeLining, V(0f, (tall - shelfThick) * .5f, -thick * .5f - LiningThick * .5f), V(wide, tall - shelfThick, LiningThick), Solid.NoClimb);
                Walkable(Part(robe, Names.Shelf, V(0f, tall - shelfThick * .5f, -thick * .5f - shelf * .5f), V(wide, shelfThick, shelf), Solid.NoClimb));
            }
        }

        // ------------------------------------------------------------------ the brushes and the covers

        // A root on a rail's line at plan angle `degrees`, at the hem's height there, its +z looking out from the rail.
        static Transform OnRail(CourseBuilder b, string name, int rail, double degrees) =>
            Root(b, name, V(F(R.RailPointX(rail, degrees)), F(R.Hem(rail, degrees)), F(R.RailPointZ(degrees))), 90f - F(degrees));

        // The box a brush or a cover is judged in (WardrobeBrush reads it): `along` the rail, `tall` up from the root, and
        // BrushReach either side of the rail's line.
        static void BrushBox(Transform root, int rail, bool cover, float along, float y0, float y1)
        {
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = V(0f, (y0 + y1) * .5f, 0f);
            box.size = V(along, y1 - y0, F(R.BrushReach) * 2f);
            root.gameObject.AddComponent<WardrobeBrush>().Configure(rail, cover, Vector3.forward);
        }

        // Two columns standing on the floor, a little along the rail from `root`: one `outer` out from the robes' line, one
        // `inner` in from it.
        static void Columns(CourseBuilder b, Transform root, string name, float along, float outer, float inner, float top)
        {
            float foot = F(R.Ground);
            var frame = Root(b, name, V(root.localPosition.x, 0f, root.localPosition.z), root.localEulerAngles.y);
            YardKit.Cylinder(frame, name + " post", V(along, (foot + top) * .5f, outer), Vector3.up, ColumnWide, top - foot, Grey, Solid.None);
            YardKit.Cylinder(frame, name + " post", V(along, (foot + top) * .5f, -inner), Vector3.up, ColumnWide, top - foot, Grey, Solid.None);
        }

        static void Brush(CourseBuilder b, int rail)
        {
            double a = R.BrushAngle(rail);
            float band = F(R.BrushBand(rail)), wide = F(R.BrushWide), outer = F(R.RobeThick) * .5f + RollerGap + RollerThick * .5f;
            // The head: a roller either side of the robes' line, as tall as the band. Rail 2's rides up and down the robe and
            // reaches the shelves, so its inner roller stands clear of them.
            float inner = outer + (rail == 2 ? F(R.ShelfIn) : 0f);
            var head = OnRail(b, Names.Brush(rail), rail, a);
            if (rail == 2) head.gameObject.AddComponent<WardrobeMover>().Configure(t => V(0f, F(R.Brush2Bottom(t)), 0f));
            Part(head, "RW brush roller", V(0f, band * .5f, outer), V(wide, band, RollerThick), Solid.None);
            Part(head, "RW brush roller", V(0f, band * .5f, -inner), V(wide, band, RollerThick), Solid.None);
            BrushBox(head, rail, false, wide, 0f, band);
            // The columns reach as high as the head ever does (rail 2's: its travel and its own height over the hem).
            float reach = rail == 2 ? F(R.Brush2Travel) + band : F(R.RobeTall);
            Columns(b, head, Names.Brush(rail) + " columns", wide * .5f + ColumnWide, outer, inner, head.localPosition.y + reach + .4f);
        }

        static void Cover(CourseBuilder b, int rail)
        {
            // Robe and shelf pass between two plates (the inner one stands clear of the shelf); whoever hangs on the robe or
            // stands on its shelf is taken off.
            float tall = F(R.RobeTall), along = F(R.ScraperLong), over = F(R.ShelfSweep), outer = F(R.RobeThick) * .5f + RollerGap + CoverPlate * .5f, inner = outer + F(R.ShelfIn);
            var cover = OnRail(b, Names.Cover(rail), rail, R.ScraperAngle(rail));
            Part(cover, "RW robe cover plate", V(0f, (tall + over) * .5f, outer), V(along, tall + over + 1f, CoverPlate), Solid.None);
            Part(cover, "RW robe cover plate", V(0f, (tall + over) * .5f, -inner), V(along, tall + over + 1f, CoverPlate), Solid.None);
            BrushBox(cover, rail, true, along, -.6f, tall + over);
            Columns(b, cover, Names.Cover(rail) + " columns", along * .5f + ColumnWide, outer + ColumnWide, inner + ColumnWide, cover.localPosition.y + tall + over + .5f);
        }
    }
}
