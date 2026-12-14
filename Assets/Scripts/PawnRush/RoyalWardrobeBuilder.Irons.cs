using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's ironing board (R1062; the user, 12-14: the floor between the two robe rails, wider, "다리미 질을
    // 하는 코스"; RoyalWardrobeRules.Irons.cs): the rails' floor 1, a giant ironing board on its crossed legs with a dress
    // laid on it.
    //   the board      a slab from the first rail's upper tongue to its nose, where the second rail's lower tongue starts;
    //                  its long sides are open (an iron throws people off them), its south edge is railed but at the tongue.
    //                  CP4 on its south strip, CP5 on its nose.
    //   the wrinkles   RidgeRows ridges across the dress, each cut in RidgeCols cells: a cell is a low block to hop (a solid
    //                  you can stand on), pressed flat while an iron passes over it and a while after (a WardrobeMover by
    //                  RidgeTop). A cell no iron ever passes stands as it is.
    //   the irons      three, each a WardrobeMover (IronXAt / IronZAt / IronYaw) with a YardImpact shell that throws and
    //                  knocks down: a shuttle across the south of the dress, one round an oval in its middle, and a quicker
    //                  shuttle across its north.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string IronBoard = "RW ironing board", IronNose = "RW ironing board nose", RidgeBody = "RW ridge body", IronBody = "RW iron body";
            // Row `row` (0 the southmost) and cell `col` (0 the westmost) of the dress's wrinkles: its root.
            public static string Ridge(int row, int col) => "RW ridge " + (row + 1) + "-" + (col + 1);
            public static string Iron(int i) => "RW iron " + (i + 1);
        }

        const float RidgeGap = .03f, SeamTall = .02f, SeamWide = .25f;
        // Clear of the dress, so a sole never lies in its plane.
        const float IronLift = .03f;
        // An iron coming at a pawn at least this fast (m/s) hits it, and knocks it down.
        const float IronHitSpeed = .8f;

        static void IroningBoard(CourseBuilder b)
        {
            float half = F(R.BoardHalf), y = F(R.BoardY), foot = y - F(R.BoardThick), z0 = F(R.BoardZ0), nose = F(R.NoseZ0), z1 = F(R.BoardZ1), tip = F(R.NoseHalf);
            FloorNC(b, Names.IronBoard, -half, half, foot, y, z0, nose);
            var noseFloor = Prism(b.parent, Names.IronNose, new[] { new Vector2(-half, nose), new Vector2(half, nose), new Vector2(tip, z1), new Vector2(-tip, z1) }, foot, y, b.kit.floorChecker,
                                  Solid.NoClimb);
            Walkable(noseFloor);
            Tongue(b, 1, true, half);
            Tongue(b, 1, false, tip);
            // What it stands on (pictures: nobody gets under the board): two pairs of crossed legs and the bar between them.
            float ground = F(R.Ground), legTall = foot - ground;
            foreach (float z in new[] { z0 + 5f, nose - 2f })
            {
                foreach (int s in Sides)
                    YardKit.Box(b.parent, "RW ironing board leg", V(0f, ground + legTall * .5f, z + s * .35f), V(.5f, Mathf.Sqrt(legTall * legTall + 144f), .5f), Grey, Solid.None,
                                Quaternion.Euler(0f, 0f, s * Mathf.Atan2(12f, legTall) * Mathf.Rad2Deg));
                Picture(b, "RW ironing board foot", V(-6.6f, ground, z - .8f), V(-5.4f, ground + .3f, z + .8f));
                Picture(b, "RW ironing board foot", V(5.4f, ground, z - .8f), V(6.6f, ground + .3f, z + .8f));
            }
            Picture(b, "RW ironing board bar", V(-.2f, ground + legTall * .5f - .2f, z0 + 5f), V(.2f, ground + legTall * .5f + .2f, nose - 2f));
            // Its padded cover's edge, under the floor's rim (a picture).
            Picture(b, "RW ironing board cover", V(-half - .12f, foot + .1f, z0 - .12f), V(half + .12f, y - .25f, nose));

            // The dress drawn on the board (pictures): its neckline at the nose, its waist, its hem at the south end and
            // its side seams.
            float field0 = F(R.FieldZ0), waist = nose - 5.5f;
            Seam(b, "RW dress neckline", -2.4f, 2.4f, nose + 1.6f);
            Seam(b, "RW dress shoulder", -half + 2f, half - 2f, nose - .7f);
            Seam(b, "RW dress waist", -half + 3.6f, half - 3.6f, waist);
            Seam(b, "RW dress hem", -half + .8f, half - .8f, field0 - .8f);
            foreach (int s in Sides)
            {
                Seam(b, "RW dress side seam", s * (half - 3.6f) - SeamWide * .5f, s * (half - 3.6f) + SeamWide * .5f, waist, nose - .7f);
                YardKit.Box(b.parent, "RW dress side seam", V(s * (half - 2.2f), y + SeamTall * .5f, (field0 - .8f + waist) * .5f), V(SeamWide, SeamTall, Mathf.Sqrt(7.84f + (waist - field0 + .8f) * (waist - field0 + .8f))),
                            Grey, Solid.None, Quaternion.Euler(0f, -s * Mathf.Atan2(2.8f, waist - field0 + .8f) * Mathf.Rad2Deg, 0f))
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Ridges(b);
            Irons(b);
        }

        // A line drawn on the dress from x0 to x1 at z (or the length of z0..z1).
        static void Seam(CourseBuilder b, string name, float x0, float x1, float z) =>
            Shadowless(Picture(b, name, V(x0, F(R.BoardY), z - SeamWide * .5f), V(x1, F(R.BoardY) + SeamTall, z + SeamWide * .5f)));

        static void Seam(CourseBuilder b, string name, float x0, float x1, float z0, float z1) =>
            Shadowless(Picture(b, name, V(x0, F(R.BoardY), z0), V(x1, F(R.BoardY) + SeamTall, z1)));

        // ------------------------------------------------------------------ the wrinkles

        static void Ridges(CourseBuilder b)
        {
            float y = F(R.BoardY), tall = F(R.RidgeTall), cell = F(R.RidgeCell) - RidgeGap, thick = F(R.RidgeThick);
            for (int row = 0; row < R.RidgeRows; row++)
                for (int col = 0; col < R.RidgeCols; col++)
                {
                    int r = row, c = col;   // copied: the lambda keeps its own
                    var root = Root(b, Names.Ridge(r, c), V(F(R.RidgeX(c)), y, F(R.RidgeZ(r))));
                    Walkable(Part(root, Names.RidgeBody, V(0f, tall * .5f, 0f), V(cell, tall, thick), Solid.NoClimb));
                    // Pressed flat it sinks just under the dress (its top RidgeTop).
                    if (R.RidgePasses(r, c) > 0)
                        root.gameObject.AddComponent<WardrobeMover>().Configure(t => V(0f, F(R.RidgeTop(r, c, t) - R.BoardY - R.RidgeTall), 0f));
                }
        }

        // ------------------------------------------------------------------ the irons

        static void Irons(CourseBuilder b)
        {
            float y = F(R.BoardY), wide = F(R.IronWide), longZ = F(R.IronLong), tall = F(R.IronTall);
            for (int i = 0; i < R.IronCount; i++)
            {
                int n = i;   // copied: the lambdas keep their own
                // Placed where it stands at clock 0, facing the way it goes then; awake, where the clock says. A WardrobeMover's
                // offset is in the frame it was placed in - turned by yaw0 - so the board's offset is turned back by yaw0 first
                // (R1055: without that every iron that does not face 0 degrees ran its path turned by its first facing).
                float x0 = F(R.IronXAt(n, 0)), z0 = F(R.IronZAt(n, 0)), yaw0 = F(R.IronYaw(n, 0));
                var back = Quaternion.Inverse(Quaternion.Euler(0f, yaw0, 0f));
                var iron = Root(b, Names.Iron(n), V(x0, y, z0), yaw0);
                iron.gameObject.AddComponent<WardrobeMover>().Configure(t => back * V(F(R.IronXAt(n, t)) - x0, 0f, F(R.IronZAt(n, t)) - z0),
                                                                        t => Quaternion.AngleAxis(F(R.IronYaw(n, t)) - yaw0, Vector3.up));
                SeeThrough(Part(iron, Names.IronBody, V(0f, tall * .5f + IronLift, 0f), V(wide, tall, longZ), Solid.NoClimb));
                // Its nose: the sole comes to a point at its front (a picture over the box's front end), and at its back
                // too on a shuttle, which goes back as it came.
                Part(iron, "RW iron nose", V(0f, tall * .5f + IronLift, longZ * .5f + .25f), V(wide * .55f, tall * .8f, .5f), Solid.None);
                if (n != R.IronOval) Part(iron, "RW iron nose", V(0f, tall * .5f + IronLift, -longZ * .5f - .25f), V(wide * .55f, tall * .8f, .5f), Solid.None);
                Part(iron, "RW iron sole", V(0f, .12f + IronLift, 0f), V(wide + .16f, .24f, longZ + .16f), Solid.None);
                Part(iron, "RW iron handle", V(0f, tall + .62f, 0f), V(.34f, .3f, longZ * .62f), Solid.None);
                Part(iron, "RW iron handle post", V(0f, tall + .28f, longZ * .25f), V(.28f, .56f, .28f), Solid.None);
                Part(iron, "RW iron handle post", V(0f, tall + .28f, -longZ * .25f), V(.28f, .56f, .28f), Solid.None);
                // A moving iron throws along its way and up, and knocks down: whatever its speed, so no hit of it only
                // staggers. Its shell reaches past the nose either way (a shuttle goes back as it came).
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
                Lamp(iron, "Cue iron " + (n + 1), V(0f, tall + 1.15f, 0f), .5f, t => R.IronCueAt(n, t));
            }
        }
    }
}
