using System;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Act 2 of the royal wardrobe, the Queen's music box (R968, design v0.2 7 beat 5): a round box MusicRadius about
    // (MusicX, MusicZ), entered by its south gate from the key bridge and left by its north gate to the north landing.
    //
    //   the rim        a wall from the box's floor to RimTall over the way, all round but the two gates (22 pieces)
    //   the sills      a fixed plank from each gate in to the drum
    //   the comb       eleven teeth on the west half, each a WardrobeMover that pitches up about its root when the drum's
    //                  pin passes (RoyalWardrobeRules.ToothLift); a WardrobePluck on each throws whoever stands on it, a
    //                  note light at its tip glows before
    //   the pin drum   a fixed round body in the middle; its four pins (pictures, by the round's song) and the winding key
    //                  on its top turn by the clock
    //   the dancers    three, on the rim's rail (a picture), turning against the pawns; a skirt is a solid that sweeps the
    //                  outer part of the comb and its hit shell pushes inward, toward the drum
    //   the barrel     the spring barrel in the east half (nobody walks there: the rest of that half is the open box)
    // Under the comb the box is MusicPit deep; a kill volume lies in it.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string ToothBody = "RW comb tooth body", DancerSkirt = "RW dancer skirt", Drum = "RW pin drum", Barrel = "RW spring barrel";
            // Tooth k (0 by the south gate .. TeethCount - 1 by the north gate), pin p of the drum, dancer d: WardrobeMover roots.
            public static string Tooth(int k) => "RW comb tooth " + (k + 1);
            public static string DrumPin(int p) => "RW drum pin " + (p + 1);
            public static string Dancer(int d) => "RW dancer " + (d + 1);
            public static string Sill(bool north) => "RW music box sill " + (north ? "N" : "S");
        }

        const int RimSectors = 24;
        const float PinLong = .7f, NoteLamp = .3f, SkirtTall = .55f, SkirtInset = .1f;

        static void MusicBox(CourseBuilder b, WardrobeRound round)
        {
            Func<int> seed = () => round.Seed;
            float cx = F(R.MusicX), cz = F(R.MusicZ), ground = F(R.Ground), pit = ground - F(R.MusicPit), root = F(R.ToothRoot), tip = F(R.ToothTip);
            float thick = F(R.ToothThick), pitch = F(R.ToothPitch), outer = F(R.MusicRadius);

            // The rim. Its inner face is a flat piece a sector, standing just where the teeth are rooted.
            float inner = root / Mathf.Cos(pitch * .5f * Mathf.Deg2Rad);
            for (int i = 0; i < RimSectors; i++)
            {
                if (i == 0 || i == RimSectors / 2) continue;   // the south gate and the north gate
                Prism(b.parent, "RW music box rim", Sector(cx, cz, -90.0 - pitch * i, pitch, inner, outer), pit, ground + F(R.RimTall), Grey, Solid.NoClimb);
            }

            // The box's floor far under the comb (a picture, in the darker grey) and the kill volume over it.
            YardKit.Cylinder(b.parent, "RW music box floor", V(cx, pit - .1f, cz), Vector3.up, inner * 2f, .2f, Deep, Solid.None);
            b.Trigger<KillVolume>("RW kill volume (music box)", V(cx - root, pit + .3f, cz - root), V(cx + root, ground - 1.5f, cz + root));

            // The spring barrel, and the rail the dancers ride.
            float barrelTop = ground + F(R.BarrelTall);
            YardKit.Cylinder(b.parent, Names.Barrel, V(F(R.BarrelX), (pit + barrelTop) * .5f, cz), Vector3.up, F(R.BarrelRadius) * 2f, barrelTop - pit, Grey, Solid.NoClimb);
            YardKit.Ring(b.parent, "RW dancers' rail", V(cx, ground - thick - .2f, cz), Vector3.up, F(R.DancerRadius), .25f, .15f, 36, Grey, Solid.None);

            // The gates' sills: fixed planks from the gate in to the drum.
            float sillWide0 = F(R.ToothWidth(R.MusicRadius)), sillWide1 = F(R.ToothWidth(R.ToothTip)), sillLong = outer - tip;
            foreach (bool north in new[] { false, true })
            {
                double mid = north ? -270.0 : -90.0, rad = mid * Math.PI / 180.0;
                var sill = Root(b, Names.Sill(north), V(cx + outer * F(Math.Cos(rad)), ground, cz + outer * F(Math.Sin(rad))), -90f - F(mid));
                Walkable(Prism(sill, Names.Sill(north) + " plank", Plank(sillWide0, sillWide1, sillLong), -thick, 0f, Grey, Solid.NoClimb));
            }

            // The pin drum: a fixed round body; the key on its top and its pins turn by the clock.
            float drumTop = ground + F(R.DrumTall), drumRadius = F(R.DrumRadius);
            YardKit.Cylinder(b.parent, Names.Drum, V(cx, (pit + drumTop) * .5f, cz), Vector3.up, drumRadius * 2f, drumTop - pit, Grey, Solid.NoClimb);
            var key = Root(b, "RW winding key", V(cx, drumTop, cz));
            key.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.Euler(0f, -F(360.0 * (t / R.DrumTurn % 1.0)), 0f));
            Part(key, "RW winding key stem", V(0f, .35f, 0f), V(.3f, .7f, .3f), Solid.None);
            Part(key, "RW winding key wing", V(0f, .95f, 0f), V(1.8f, .6f, .15f), Solid.None);
            for (int p = 0; p < R.Songs[0].Length; p++)
            {
                int n = p;   // copied: the lambdas keep their own
                var pin = Root(b, Names.DrumPin(n), V(cx, ground + .12f, cz));
                var turning = pin.gameObject.AddComponent<WardrobeMover>();
                turning.Configure(t => Around(drumRadius + PinLong * .5f - .1f, R.DrumPinAngle(R.Song(seed()), n, t)),
                                  t => Quaternion.Euler(0f, 90f - F(R.DrumPinAngle(R.Song(seed()), n, t)), 0f));
                turning.FollowSeed(seed);
                Part(pin, "RW drum pin body", Vector3.zero, V(.22f, .22f, PinLong), Solid.None);
            }

            // The comb.
            float length = root - tip, w0 = F(R.ToothWidth(R.ToothRoot)), w1 = F(R.ToothWidth(R.ToothTip)), up = F(R.ToothPitchUp);
            for (int k = 0; k < R.TeethCount; k++)
            {
                int n = k;   // copied
                double mid = R.ToothAngle(n), rad = mid * Math.PI / 180.0;
                // The root stands on the tooth's root line and looks in along the tooth: +z to the drum, the top at y = 0.
                var tooth = Root(b, Names.Tooth(n), V(cx + root * F(Math.Cos(rad)), ground, cz + root * F(Math.Sin(rad))), -90f - F(mid));
                var mover = tooth.gameObject.AddComponent<WardrobeMover>();
                mover.Configure(null, t => Quaternion.Euler(-up * F(R.ToothLift(R.Song(seed()), n, t)), 0f, 0f));
                mover.FollowSeed(seed);
                Walkable(Prism(tooth, Names.ToothBody, Plank(w0, w1, length), -thick, 0f, Grey, Solid.NoClimb));
                Lamp(tooth, "Cue note " + (n + 1), V(0f, NoteLamp * .5f + .02f, length - .3f), NoteLamp, t => R.ToothCueAt(R.Song(seed()), n, t));
                tooth.gameObject.AddComponent<WardrobePluck>().Configure(n, round, length, w0, w1);
            }

            // The dancers.
            float skirt = F(R.DancerSkirt), ride = F(R.DancerRadius);
            for (int d = 0; d < R.DancerCount; d++)
            {
                int n = d;   // copied
                // The root's +z looks at the drum: the way its skirt pushes.
                var dancer = Root(b, Names.Dancer(n), V(cx, ground, cz));
                dancer.gameObject.AddComponent<WardrobeMover>().Configure(t => Around(ride, R.DancerAngle(n, t)),
                                                                          t => Quaternion.Euler(0f, -90f - F(R.DancerAngle(n, t)), 0f));
                SeeThrough(YardKit.Cylinder(dancer, Names.DancerSkirt, V(0f, SkirtTall * .5f + .04f, 0f), Vector3.up, (skirt - SkirtInset) * 2f, SkirtTall, Grey, Solid.NoClimb));
                YardKit.Cylinder(dancer, "RW dancer body", V(0f, SkirtTall + .55f, 0f), Vector3.up, .6f, 1.1f, Grey, Solid.None);
                YardKit.Ball(dancer, "RW dancer head", V(0f, SkirtTall + 1.38f, 0f), .55f, Grey, Solid.None);
                Part(dancer, "RW dancer arms", V(0f, SkirtTall + .95f, 0f), V(1.7f, .14f, .14f), Solid.None);
                var impact = YardKit.Shell(dancer, Names.Hit(Names.Dancer(n)), V(0f, SkirtTall * .5f + .2f, 0f), V(skirt * 2f, SkirtTall + .6f, skirt * 2f), F(R.SkirtPush));
                impact.body = YardImpact.Body.Ball;
                impact.lane = dancer;
                impact.knockdownSpeed = 99f;
                impact.minSpeed = .4f;
                impact.speedScale = 0f;
                impact.maxPush = F(R.SkirtPush);
                impact.lift = 0f;
                impact.alongShare = 1f;
                impact.cooldown = .6f;
            }
        }

        // A point `radius` from a middle at plan angle `degrees`, level: a mover's offset from its root at that middle.
        static Vector3 Around(float radius, double degrees)
        {
            double rad = degrees * Math.PI / 180.0;
            return V(radius * F(Math.Cos(rad)), 0f, radius * F(Math.Sin(rad)));
        }

        // The outline of a piece of a ring about (cx, cz): `wide` degrees about plan angle `mid`, from radius r0 to r1.
        static Vector2[] Sector(float cx, float cz, double mid, double wide, float r0, float r1)
        {
            double a0 = (mid - wide * .5) * Math.PI / 180.0, a1 = (mid + wide * .5) * Math.PI / 180.0;
            return new[]
            {
                new Vector2(cx + r0 * F(Math.Cos(a0)), cz + r0 * F(Math.Sin(a0))), new Vector2(cx + r1 * F(Math.Cos(a0)), cz + r1 * F(Math.Sin(a0))),
                new Vector2(cx + r1 * F(Math.Cos(a1)), cz + r1 * F(Math.Sin(a1))), new Vector2(cx + r0 * F(Math.Cos(a1)), cz + r0 * F(Math.Sin(a1))),
            };
        }

        // The outline of a plank that narrows along its root's +z: `wide0` across at z = 0, `wide1` at z = `length`.
        static Vector2[] Plank(float wide0, float wide1, float length) => new[]
        {
            new Vector2(-wide0 * .5f, 0f), new Vector2(wide0 * .5f, 0f), new Vector2(wide1 * .5f, length), new Vector2(-wide1 * .5f, length),
        };
    }
}
