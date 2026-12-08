using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The tailors' long bench down the east wall of the royal wardrobe (R967; R1027: the shears first - design v0.2 7):
    // the servants' door and its balcony (CP0), whose open north edge the shears' rings rest against - beat 1 - the
    // tailor's shears, which are the way from the balcony to the cutting table: two arms (WardrobeMovers turning about the
    // screw by ShearAngle), each a blade north of the screw and a shank and a finger ring south of it, and the fixed boss
    // over the screw between them - the cutting table (CP1) - (beat 2, the pearl necklaces from the table to the board, is
    // the Pearls partial) - beat 3 - the ironing board with its south rest (CP2), two irons (WardrobeMovers by IronXAt /
    // IronZAt, each with a shell and a WardrobeSteam) and two hanger bars, one to dive under and one to hop over - and the
    // silk slide: the pressed silk running off the board's end, turning west and down to the lower landing (CP3), too steep
    // to walk and slippery, with three button bumpers and a lip on its outer edge.
    public static partial class RoyalWardrobeBuilder
    {
        // ------------------------------------------------------------------ the doorway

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

        // ------------------------------------------------------------------ the shears and the cutting table

        // The shank's top lies ShankUnder under the ring's, which it reaches into, and the boss reaches BossUnder under the
        // arms: no two tops lie in one plane.
        const float ShankUnder = .01f, BossUnder = .1f, ScrewPost = 1.6f;

        static void Shears(CourseBuilder b)
        {
            float ground = F(R.Ground), thick = F(R.BladeThick), px = F(R.PivotX), pz = F(R.PivotZ), proud = F(R.BossProud), pit = F(R.WellFloor);
            // The boss over the screw: the one part of the shears that never moves, and where a pawn waits for them to shut.
            // Its post goes down to the well's floor (a picture: what the pair stands on).
            Round(b, Names.Boss, px, pz, F(R.BossRadius), ground + proud, thick + proud + BossUnder);
            b.Cylinder("RW shears screw post", V(px, pit, pz), ScrewPost, ground - thick - BossUnder - pit, Grey, false);
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                int sd = side;   // copied: the lambda keeps its own
                // An arm, named by the side its blade lies on: the Rules' outlines are the east arm's, the west arm's
                // are their mirror in x, and it turns the other way.
                var arm = Root(b, Names.Blade(sd), V(px, ground, pz));
                arm.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.AngleAxis(sd * F(R.ShearAngle(t)), Vector3.up));
                Walkable(Prism(arm, Names.BladeBody, ArmOutline(R.BladeOutlineX, R.BladeOutlineZ, sd), -thick, 0f, Grey, Solid.NoClimb));
                Walkable(Prism(arm, Names.ShankBody, ArmOutline(R.ShankOutlineX, R.ShankOutlineZ, sd), -thick, -ShankUnder, Grey, Solid.NoClimb));
                // The finger ring: RingSegments parts between its outer line and its hole, each sharing its two ends with
                // its neighbours - no slot between them, and the hole is a hole.
                for (int k = 0; k < R.RingSegments; k++)
                {
                    double d0 = 360.0 * k / R.RingSegments, d1 = 360.0 * (k + 1) / R.RingSegments;
                    var part = new[] { RingCorner(d0, true, sd), RingCorner(d1, true, sd), RingCorner(d1, false, sd), RingCorner(d0, false, sd) };
                    Walkable(Prism(arm, Names.RingBody, part, -thick, 0f, Grey, Solid.NoClimb));
                }
            }
            // The lamps, seen from both floors: two on the balcony beside its open mouth, two on the table's near edge.
            // A tailor stands by each of the balcony's (the two who work the pair).
            float front = F(R.BalconyZ1) - .5f, beside = ShearsMouth + .35f, far = F(R.TableZ0) + .4f;
            foreach (var at in new[] { V(px - beside, ground, front), V(px + beside, ground, front), V(px - 3.2f, ground, far), V(px + 3.2f, ground, far) })
            {
                var post = Root(b, "RW shears lamp post", at);
                Part(post, "RW shears lamp post", V(0f, .8f, 0f), V(.16f, 1.6f, .16f), Solid.None);
                Lamp(post, "Cue shears", V(0f, 1.85f, 0f), .45f, t => R.ShearCueAt(t));
            }
            Figure(b.parent, "RW tailor W", V(px - beside - 1.1f, ground, front - .2f));
            Figure(b.parent, "RW tailor E", V(px + beside + 1.1f, ground, front - .2f));
        }

        // The (x, z) corners the Rules give for the arm whose blade lies east, as the arm on `side` has them.
        static Vector2[] ArmOutline(double[] x, double[] z, int side)
        {
            var outline = new Vector2[x.Length];
            for (int i = 0; i < outline.Length; i++) outline[i] = new Vector2(side * F(x[i]), F(z[i]));
            return outline;
        }

        static Vector2 RingCorner(double degrees, bool outer, int side) => new Vector2(side * F(R.RingX(degrees, outer)), F(R.RingZ(degrees, outer)));

        static void Table(CourseBuilder b) => Slab(b, Names.Table, F(R.TableX0), F(R.TableX1), F(R.TableZ0), F(R.TableZ1), F(R.Ground));

        // ------------------------------------------------------------------ the ironing board

        static void Board(CourseBuilder b)
        {
            float ground = F(R.Ground), tx = F(R.TableX);
            Slab(b, Names.BoardRest, tx - F(R.ShoulderHalf), tx + F(R.ShoulderHalf), F(R.BoardZ0), F(R.ShoulderZ1), ground);
            Slab(b, Names.Board, tx - F(R.BoardHalf), tx + F(R.BoardHalf), F(R.ShoulderZ1), F(R.BoardZ1), ground);
        }

        // Clear of the board, so a sole never lies in the board's plane.
        const float IronLift = .03f;

        static void Irons(CourseBuilder b)
        {
            float ground = F(R.Ground), wide = F(R.IronWide), longZ = F(R.IronLong), tall = F(R.IronTall);
            for (int i = 0; i < R.IronX.Length; i++)
            {
                int n = i;   // copied: the lambdas keep their own
                var iron = Root(b, Names.Iron(n), V(F(R.IronX[n]), ground, F(R.IronZ0)));
                iron.gameObject.AddComponent<WardrobeMover>().Configure(t => V(F(R.IronXAt(n, t) - R.IronX[n]), 0f, F(R.IronZAt(n, t) - R.IronZ0)));
                SeeThrough(Part(iron, Names.IronBody, V(0f, tall * .5f + IronLift, 0f), V(wide, tall, longZ), Solid.NoClimb));
                Part(iron, "RW iron handle", V(0f, tall + .5f, 0f), V(.3f, .25f, longZ * .6f), Solid.None);
                Part(iron, "RW iron handle post", V(0f, tall + .22f, longZ * .25f), V(.25f, .45f, .25f), Solid.None);
                Part(iron, "RW iron handle post", V(0f, tall + .22f, -longZ * .25f), V(.25f, .45f, .25f), Solid.None);
                Figure(iron, "RW ironing maid", V(0f, 0f, -longZ * .5f - .7f));
                // A sliding iron throws along its way and up.
                var impact = YardKit.Shell(iron, Names.Hit(Names.Iron(n)), V(0f, tall * .5f, 0f), V(wide + .2f, tall, longZ + .5f), F(R.IronHitAlong));
                impact.knockdownSpeed = 3f;
                impact.minSpeed = 1f;
                impact.knockdownSeconds = .9f;
                impact.speedScale = .5f;
                impact.maxPush = F(R.IronHitAlong);
                impact.lift = F(R.IronHitUp);
                impact.alongShare = 1f;
                impact.replaceSpeed = true;
                impact.cooldown = .6f;
                // The steam: a ring shown while it puffs, and the push (WardrobeSteam) from the iron's middle.
                var ring = new GameObject("Cue steam ring " + (n + 1));
                ring.transform.SetParent(iron, false);
                YardKit.Ring(ring.transform, "Cue steam", V(0f, .5f, 0f), Vector3.up, F(R.SteamRadius) - .15f, .3f, .6f, 28, RoyalVaultLook.CueRed, Solid.None);
                var steam = new GameObject("RW iron steam " + (n + 1));
                steam.transform.SetParent(iron, false);
                steam.transform.localPosition = V(0f, tall * .5f, 0f);
                steam.AddComponent<WardrobeSteam>().Configure(n, ring);
                Lamp(iron, "Cue iron lid " + (n + 1), V(0f, tall + .85f, 0f), .45f, t => R.IronCueAt(n, t));
            }
        }

        static void Bars(CourseBuilder b)
        {
            float ground = F(R.Ground), tx = F(R.TableX), half = F(R.BoardHalf), thick = F(R.BarThick) * .5f, post = .25f;
            float dive = F(R.BarDiveZ), under = ground + F(R.BarDiveClear), over = under + F(R.BarDiveTall), hop = F(R.BarHopZ);
            Block(b, "RW hanger bar (dive under)", tx - half - post, tx + half + post, under, over, dive - thick, dive + thick);
            Block(b, "RW hanger bar post W", tx - half - post, tx - half, ground - SlabDeep, under, dive - thick, dive + thick);
            Block(b, "RW hanger bar post E", tx + half, tx + half + post, ground - SlabDeep, under, dive - thick, dive + thick);
            Block(b, "RW hanger bar (hop over)", tx - half, tx + half, ground, ground + F(R.BarHopTop), hop - thick, hop + thick);
        }

        // ------------------------------------------------------------------ the silk slide and the lower landing

        const float SlideThick = .4f, LipThick = .3f;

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
            // Each part is a wedge whose four top corners lie on the silk itself (the Rules' SlideTop: the fall, and the
            // bank that eases in and out), so it shares its whole edge with the next part, with the board's end and with the
            // landing: no step to catch a sliding pawn and no slot between parts. (Boxes cannot: on a banked turn their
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

            // The lower landing, railed on its south and north sides and beside the slide's mouth; its west side is open
            // (the robes pass over it).
            float low = F(R.LowY), x0 = F(R.LowX0), x1 = F(R.LowX1), z0 = F(R.LowZ0), z1 = F(R.LowZ1), rail = F(R.RailThick);
            float mouth0 = F(R.SlideCZ + R.SlideRadius - R.SlideWide / 2) - .2f, mouth1 = F(R.SlideCZ + R.SlideRadius + R.SlideWide / 2) + .5f;
            Slab(b, Names.LowLanding, x0, x1, z0, z1, low);
            Rail(b, "RW rail lower landing S", x0 + 2.6f, x1 + rail, z0 - rail, z0, low);
            Rail(b, "RW rail lower landing N", x0 + 2.6f, x1 + rail, z1, z1 + rail, low);
            Rail(b, "RW rail lower landing E-S", x1, x1 + rail, z0, mouth0, low);
            if (mouth1 < z1) Rail(b, "RW rail lower landing E-N", x1, x1 + rail, mouth1, z1, low);
        }

        // A point of the silk at plan angle `degrees` (0 the board's end, 90 the landing) and `radius` from the slide's centre.
        static Vector3 SlidePoint(double degrees, double radius) => SlidePoint(degrees, radius, radius);

        // The same in plan, at the height the silk has `heightRadius` from the centre (the lip's outer corners stand as high
        // as its inner ones).
        static Vector3 SlidePoint(double degrees, double radius, double heightRadius) =>
            V(F(R.SlideX(degrees, radius)), F(R.SlideTop(degrees, heightRadius)), F(R.SlideZ(degrees, radius)));
    }
}
