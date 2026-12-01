using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The tailors' long bench down the east wall of the royal wardrobe (R967, design v0.2 7): the cutting table (CP3),
    // beat 2 - the great shears whose two blades are the bridge (WardrobeMovers turning about the screw by ShearAngle) and
    // the two pincushions with their tacking pins (WardrobeMovers rising by PinUp, each with a shell that throws upward) -
    // beat 3 - the ironing board with its south rest (CP4), two irons (WardrobeMovers by IronXAt / IronZAt, each with a
    // shell and a WardrobeSteam) and two hanger bars, one to dive under and one to hop over - and the silk slide: the
    // pressed silk running off the board's end, turning west and down to the lower landing (CP5), too steep to walk and
    // slippery, with three button bumpers and a lip on its outer edge.
    public static partial class RoyalWardrobeBuilder
    {
        static void Tailor(CourseBuilder b, WardrobeRound round)
        {
            Table(b);
            Shears(b, round);
            Cushions(b, round);
            Board(b);
            Irons(b);
            Bars(b);
        }

        // ------------------------------------------------------------------ the cutting table and the shears

        static void Table(CourseBuilder b)
        {
            float ground = F(R.Ground);
            var outline = new[]
            {
                new Vector2(F(R.TableX0), F(R.TableChamferZ)), new Vector2(F(R.TableChamferX), F(R.TableZ0)), new Vector2(F(R.TableX1), F(R.TableZ0)),
                new Vector2(F(R.TableX1), F(R.TableZ1)), new Vector2(F(R.TableX0), F(R.TableZ1)),
            };
            Walkable(Prism(b.parent, Names.Table, outline, ground - SlabDeep, ground, Grey, Solid.NoClimb));
            // The boss the screw stands in: 2 cm under the table and the blades, so no two tops lie in one plane.
            Round(b, Names.Boss, F(R.PivotX), F(R.PivotZ), F(R.BossRadius), ground - .02f, SlabDeep);
        }

        static void Shears(CourseBuilder b, WardrobeRound round)
        {
            float ground = F(R.Ground), length = F(R.BladeLength), seam = F(R.BladeSeam / 2), wide = F(R.BladeRoot), tip = F(R.BladeTip);
            float thick = F(R.BladeThick), px = F(R.PivotX), pz = F(R.PivotZ);
            System.Func<int> seed = () => round.Seed;
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                int sd = side;   // copied: the lambda keeps its own
                var blade = Root(b, Names.Blade(sd), V(px, ground, pz));
                var mover = blade.gameObject.AddComponent<WardrobeMover>();
                mover.Configure(null, t => Quaternion.AngleAxis(sd * F(R.ShearAngle(t, seed())), Vector3.up));
                mover.FollowSeed(seed);
                var outline = new[] { new Vector2(sd * seam, 0f), new Vector2(sd * wide, 0f), new Vector2(sd * tip, length), new Vector2(sd * seam, length) };
                Walkable(Prism(blade, Names.BladeBody, outline, -thick, 0f, Grey, Solid.NoClimb));
                // The handle's ring behind the screw and the tailor who works it (pictures).
                YardKit.Ring(b.parent, "RW shears handle " + (sd < 0 ? "W" : "E"), V(px + sd * 1.5f, ground + .2f, pz - 3.4f), Vector3.up, 1.15f, .3f, .3f, 20, Grey, Solid.None);
                Figure(b.parent, "RW tailor " + (sd < 0 ? "W" : "E"), V(px + sd * 3.4f, ground, pz - 3.4f));
            }
            // The screw's lamp, seen from the table and from the blades' points.
            float rest = F(R.BoardZ0) + .5f, out1 = F(R.BossRadius) + .5f;
            foreach (var at in new[] { V(px - out1, ground, pz), V(px + out1, ground, pz), V(px - 3.6f, ground, rest), V(px + 3.6f, ground, rest) })
            {
                var post = Root(b, "RW shears lamp post", at);
                Part(post, "RW shears lamp post", V(0f, .8f, 0f), V(.16f, 1.6f, .16f), Solid.None);
                Lamp(post, "Cue shears", V(0f, 1.85f, 0f), .45f, t => R.ShearCueAt(t, seed()));
            }
        }

        // The pincushions either side of the blades' points, and their pins.
        const float CushionDeep = 1.6f, PinSunk = .2f, BeadDiameter = .6f, PinNudge = .6f, PinShellTop = .2f, PinShellTall = .8f;

        static void Cushions(CourseBuilder b, WardrobeRound round)
        {
            float top = F(R.Ground + R.CushionTop), body = F(R.PinTall) + PinSunk, thick = F(R.PinThick);
            System.Func<int> seed = () => round.Seed;
            foreach (int side in new[] { R.SideWest, R.SideEast })
            {
                Round(b, Names.Cushion(side), F(R.CushionX(side)), F(R.CushionZ), F(R.CushionRadius), top, CushionDeep);
                for (int pin = 0; pin < R.PinCount; pin++)
                {
                    int sd = side, p = pin;   // copied: the lambdas keep their own
                    // At rest the pin's head is level with the cushion's top; up, it stands PinTall out of it.
                    var root = Root(b, Names.Pin(sd, p), V(F(R.PinX(sd, p)), top - body * .5f, F(R.PinZ(p))));
                    var mover = root.gameObject.AddComponent<WardrobeMover>();
                    mover.Configure(t => V(0f, F(R.PinTall * R.PinUp(sd, p, t, seed())), 0f));
                    mover.FollowSeed(seed);
                    YardKit.Cylinder(root, Names.PinBody, Vector3.zero, Vector3.up, thick, body, Grey, Solid.NoClimb);
                    Lamp(root, "Cue pin " + (sd < 0 ? "W" : "E") + (p + 1), V(0f, body * .5f + BeadDiameter * .35f, 0f), BeadDiameter, t => R.PinCueAt(sd, p, t, seed()));
                    // A pin coming up throws whoever stands over it straight up: the throw is the shell's lift (a
                    // YardImpact's push itself is always flat - here only a nudge off the pin's middle), and it staggers
                    // without knocking down. The shell's top lies under a standing pawn's hips (0.256 m over its soles):
                    // a YardImpact hits through the face of its box that the hips are nearest, and only if that face comes
                    // at them - with the hips inside the box that face was its underside, and the pin hit nobody.
                    var impact = YardKit.Shell(root, Names.Hit(Names.Pin(sd, p)), V(0f, body * .5f + PinShellTop - PinShellTall * .5f, 0f), V(.9f, PinShellTall, .9f), PinNudge);
                    impact.knockdownSpeed = 99f;
                    impact.minSpeed = 1f;
                    impact.speedScale = 0f;
                    impact.maxPush = PinNudge;
                    impact.lift = F(R.PinLaunch);
                    impact.alongShare = 1f;
                    impact.replaceSpeed = true;
                    impact.cooldown = .8f;
                }
            }
        }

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
