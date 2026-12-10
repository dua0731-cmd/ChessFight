using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Course 3 of the royal wardrobe, the ironing floor (R1055: the user's revision of 12-10 - whoever falls from the pearls
    // or the shears lands on a giant dress with irons pressing its wrinkles): the low road, under the pearl ways.
    //   the dress      spread on the hall's floor from the terraces' north face to the merge (CP3 in its middle), drawn on
    //                  the floor (pictures); its north end is walled DressWallTall high but for its west part, the one way off
    //                  it onto the merge floor, which comes out west of where the slide comes down.
    //   the wrinkles   RidgeRows ridges across it, each cut in RidgeCols cells: a cell is a low block to hop (a solid you can
    //                  stand on), pressed flat while an iron passes over it and a while after (a WardrobeMover by RidgeTop).
    //                  A cell no iron ever passes stands as it is.
    //   the irons      four, each a WardrobeMover (IronXAt / IronZAt / IronYaw) with a YardImpact shell that throws and knocks
    //                  down: a shuttle across the south part, one on a figure eight, one round an oval, and a shuttle that
    //                  guards the way off. The two shuttles puff steam when they stop (WardrobeSteam).
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string RidgeBody = "RW ridge body";
            // Row `row` (0 the southmost) and cell `col` (0 the westmost) of the dress's wrinkles: its root.
            public static string Ridge(int row, int col) => "RW ridge " + (row + 1) + "-" + (col + 1);
        }

        const float RidgeGap = .03f, SeamTall = .02f, SeamWide = .25f;
        // Clear of the dress, so a sole never lies in its plane.
        const float IronLift = .03f;
        // An iron coming at a pawn at least this fast (m/s) hits it, and knocks it down.
        const float IronHitSpeed = .8f;

        static void Dress(CourseBuilder b)
        {
            float x0 = F(R.DressX0), x1 = F(R.DressX1), z0 = F(R.DressZ0), z1 = F(R.DressZ1), ground = F(R.Ground);
            Slab(b, Names.Dress, x0, x1, z0, z1, ground);
            // Its north end, walled but for the way off in the west (the hall's own wall goes on east of the north part).
            Block(b, "RW dress wall N", F(R.DressExitX1), F(R.NorthX1), ground - SlabDeep, ground + F(R.DressWallTall), z1 - F(R.WallThick), z1);
            // The dress drawn on the floor (pictures): its neckline, its waist and its hem.
            Seam(b, "RW dress neckline", -4.5f, 4.5f, z0 + 1.6f);
            Seam(b, "RW dress waist", -8f, 8f, z0 + 13f);
            Seam(b, "RW dress hem", x0 + .8f, x1 - .8f, z1 - 1.6f);
            for (int side = -1; side <= 1; side += 2)
                Seam(b, "RW dress side seam", side * 8f - SeamWide * .5f, side * 8f + SeamWide * .5f, z0 + 13f, z1 - 1.6f);
            Ridges(b);
            Irons(b);
        }

        // A line drawn on the dress from x0 to x1 at z (or the length of z0..z1).
        static void Seam(CourseBuilder b, string name, float x0, float x1, float z)
        {
            var seam = Picture(b, name, V(x0, F(R.Ground), z - SeamWide * .5f), V(x1, F(R.Ground) + SeamTall, z + SeamWide * .5f));
            Shadowless(seam);
        }

        static void Seam(CourseBuilder b, string name, float x0, float x1, float z0, float z1)
        {
            var seam = Picture(b, name, V(x0, F(R.Ground), z0), V(x1, F(R.Ground) + SeamTall, z1));
            Shadowless(seam);
        }

        // ------------------------------------------------------------------ the wrinkles

        static void Ridges(CourseBuilder b)
        {
            float ground = F(R.Ground), tall = F(R.RidgeTall), cell = F(R.RidgeCell) - RidgeGap, thick = F(R.RidgeThick);
            for (int row = 0; row < R.RidgeRows; row++)
                for (int col = 0; col < R.RidgeCols; col++)
                {
                    int r = row, c = col;   // copied: the lambda keeps its own
                    var root = Root(b, Names.Ridge(r, c), V(F(R.RidgeX(c)), ground, F(R.RidgeZ(r))));
                    Walkable(Part(root, Names.RidgeBody, V(0f, tall * .5f, 0f), V(cell, tall, thick), Solid.NoClimb));
                    // Pressed flat it sinks just under the dress (its top RidgeTop).
                    if (R.RidgePasses(r, c) > 0)
                        root.gameObject.AddComponent<WardrobeMover>().Configure(t => V(0f, F(R.RidgeTop(r, c, t) - R.Ground - R.RidgeTall), 0f));
                }
        }

        // ------------------------------------------------------------------ the irons

        static void Irons(CourseBuilder b)
        {
            float ground = F(R.Ground), wide = F(R.IronWide), longZ = F(R.IronLong), tall = F(R.IronTall);
            for (int i = 0; i < R.IronCount; i++)
            {
                int n = i;   // copied: the lambdas keep their own
                // Placed where it stands at clock 0, facing the way it goes then; awake, where the clock says. A WardrobeMover's
                // offset is in the frame it was placed in - turned by yaw0 - so the dress's offset is turned back by yaw0 first
                // (R1055: without that every iron but the guard, which faces 0 degrees, ran its path turned by its first facing).
                float x0 = F(R.IronXAt(n, 0)), z0 = F(R.IronZAt(n, 0)), yaw0 = F(R.IronYaw(n, 0));
                var back = Quaternion.Inverse(Quaternion.Euler(0f, yaw0, 0f));
                var iron = Root(b, Names.Iron(n), V(x0, ground, z0), yaw0);
                iron.gameObject.AddComponent<WardrobeMover>().Configure(t => back * V(F(R.IronXAt(n, t)) - x0, 0f, F(R.IronZAt(n, t)) - z0),
                                                                        t => Quaternion.AngleAxis(F(R.IronYaw(n, t)) - yaw0, Vector3.up));
                SeeThrough(Part(iron, Names.IronBody, V(0f, tall * .5f + IronLift, 0f), V(wide, tall, longZ), Solid.NoClimb));
                // Its nose: the sole comes to a point at its front (a picture over the box's front end).
                Part(iron, "RW iron nose", V(0f, tall * .5f + IronLift, longZ * .5f + .25f), V(wide * .55f, tall * .8f, .5f), Solid.None);
                Part(iron, "RW iron handle", V(0f, tall + .5f, 0f), V(.3f, .25f, longZ * .6f), Solid.None);
                Part(iron, "RW iron handle post", V(0f, tall + .22f, longZ * .25f), V(.25f, .45f, .25f), Solid.None);
                Part(iron, "RW iron handle post", V(0f, tall + .22f, -longZ * .25f), V(.25f, .45f, .25f), Solid.None);
                Figure(iron, "RW ironing maid", V(0f, 0f, -longZ * .5f - .7f));
                // A moving iron throws along its way and up, and knocks down: whatever its speed (the oval's slowest is
                // 0.92 m/s), so no hit of it only staggers. Its shell reaches past the nose either way (a shuttle goes back
                // as it came).
                var impact = YardKit.Shell(iron, Names.Hit(Names.Iron(n)), V(0f, tall * .5f, 0f), V(wide + .2f, tall, longZ + 1.3f), F(R.IronHitAlong));
                impact.knockdownSpeed = IronHitSpeed;
                impact.minSpeed = IronHitSpeed;
                impact.knockdownSeconds = .9f;
                impact.speedScale = .5f;
                impact.maxPush = F(R.IronHitAlong);
                impact.lift = F(R.IronHitUp);
                impact.alongShare = 1f;
                impact.replaceSpeed = true;
                impact.cooldown = .6f;
                Lamp(iron, "Cue iron lid " + (n + 1), V(0f, tall + .85f, 0f), .45f, t => R.IronCueAt(n, t));
                // A shuttle puffs steam when it stops: a ring shown while it puffs, and the push (WardrobeSteam) from its middle.
                if (R.IronSlide[n] <= 0) continue;
                var ring = new GameObject("Cue steam ring " + (n + 1));
                ring.transform.SetParent(iron, false);
                YardKit.Ring(ring.transform, "Cue steam", V(0f, .5f, 0f), Vector3.up, F(R.SteamRadius) - .15f, .3f, .6f, 28, RoyalVaultLook.CueRed, Solid.None);
                var steam = new GameObject("RW iron steam " + (n + 1));
                steam.transform.SetParent(iron, false);
                steam.transform.localPosition = V(0f, tall * .5f, 0f);
                steam.AddComponent<WardrobeSteam>().Configure(n, ring);
            }
        }
    }
}
