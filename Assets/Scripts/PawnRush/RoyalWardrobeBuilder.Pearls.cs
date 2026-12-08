using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Beat 2 of the royal wardrobe, the pearl necklace way (R968; R1027: pendulums and cushions; R1028: right after the
    // shears - the user's revision): three ways from the cutting table's north edge to the ironing board's south rest.
    //   the strings    two strings of pearls. The pearls flow along their strings in clusters - the west string's toward
    //                  the pawn, the east string's the pawn's way - and both strings sway. Every pearl is a WardrobeMover
    //                  (RoyalWardrobeRules.PearlAlong / PearlX / PearlZ / PearlTop): a ball with its top cut flat to stand
    //                  on, on its string while its middle is between NeckOn and NeckOff, put away far below for the rest of
    //                  its loop (the maids at the clasps thread them on and take them off). The bare string between
    //                  clusters is a picture (WardrobeString): nobody stands on it.
    //   the pendulums  three over each string, a pair to a beam hung from the roof: a bob on a chain (a WardrobeMover turning
    //                  about its pivot by PendulumAngle, with one YardImpact shell) that sweeps across the pearls and, at
    //                  the inner end of its swing, through the cushions' way.
    //   the cushions   three bouncing cushions on the middle line between the strings (WardrobeCushion: whoever lands is
    //                  thrown on to the next one - off the last one onto the board's rest - or straight up if it does not
    //                  steer). The fast way, and the risky one.
    // Both strings are clasped to the table's edge and to the rest's (a post at each end: pictures).
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string PearlBody = "RW pearl body", CushionBody = "RW cushion body", BobBody = "RW pendulum bob";
            // Pearl `pearl` of cluster `cluster` of a string (0 the west, 1 the east): its WardrobeMover root.
            public static string Pearl(int neck, int cluster, int pearl) => "RW pearl " + (neck == 0 ? "W" : "E") + (cluster + 1) + "-" + (pearl + 1);
            // Cushion i (0 the first): its root, in the middle of its top.
            public static string Cushion(int i) => "RW cushion " + (i + 1);
            // Pendulum i of a string (0 the west, 1 the east): its WardrobeMover root, on its pivot.
            public static string Pendulum(int neck, int i) => "RW pendulum " + (neck == 0 ? "W" : "E") + (i + 1);
        }

        const int PearlSides = 16;
        const float StringWide = .1f, ClaspPost = .24f, ClaspTall = 1.1f, ClaspIn = .2f, MaidAside = .95f, MaidIn = .6f;
        // Where a pearl waits while it is off its string: far below the well's floor.
        static readonly Vector3 Stowed = new Vector3(0f, -40f, 0f);

        static void Pearls(CourseBuilder b)
        {
            float ground = F(R.Ground), length = F(R.NeckLength);
            // Who threads the pearls on and takes them off: a maid beside each string's end, and the post the string is
            // clasped to (pictures, just inside the floor's edge: the way onto the pearls stays open).
            for (int neck = 0; neck < 2; neck++)
            {
                string side = neck == 0 ? "W" : "E";
                float outward = neck == 0 ? -1f : 1f;
                foreach (bool far in new[] { false, true })
                {
                    float along = far ? length : 0f, inward = far ? 1f : -1f;
                    float x = F(R.NeckPointX(along, R.NeckMean(neck, along))), z = F(R.NeckPointZ(along, R.NeckMean(neck, along)));
                    string end = (far ? "N-" : "S-") + side;
                    Picture(b, "RW pearl clasp " + end, V(x - ClaspPost * .5f, ground, z + inward * ClaspIn - ClaspPost * .5f),
                            V(x + ClaspPost * .5f, ground + ClaspTall, z + inward * ClaspIn + ClaspPost * .5f));
                    Figure(b.parent, "RW pearl maid " + end, V(x + outward * MaidAside, ground, z + inward * MaidIn));
                }
            }

            var mesh = PearlMesh(F(R.PearlDiameter) * .5f, F(R.PearlFlat) * .5f);
            for (int neck = 0; neck < 2; neck++)
            {
                for (int cluster = 0; cluster < R.ClusterCount; cluster++)
                    for (int pearl = 0; pearl < R.ClusterPearls[neck]; pearl++)
                    {
                        int s = neck, c = cluster, p = pearl;   // copied: the lambdas keep their own
                        // Placed spread along its string (where it stands before it wakes); awake, where the clock says.
                        var placed = PearlRest(s, c, p);
                        var root = Root(b, Names.Pearl(s, c, p), placed);
                        root.gameObject.AddComponent<WardrobeMover>().Configure(t => PearlAt(s, c, p, t) - placed, null, (t0, t1) => PearlCut(s, c, p, t0, t1));
                        Walkable(Hull(root, Names.PearlBody, mesh, Grey, Solid.NoClimb));
                    }
                var line = Root(b, "RW pearl string " + (neck == 0 ? "W" : "E"), Vector3.zero).gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = Grey;
                line.startWidth = line.endWidth = StringWide;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.gameObject.AddComponent<WardrobeString>().Configure(neck);
            }
            Pendulums(b);
            Cushions(b);
        }

        // ------------------------------------------------------------------ the pendulums

        // A pair's beam reaches BeamReach either side of the middle line (the pivots hang about 5 m from it).
        const float ChainWide = .12f, BeamDeep = .6f, BeamHalf = 1.1f, BeamReach = 7.5f, BeamRod = .3f, BeamRodIn = 1f;

        // Three over each string. A pendulum's root is its pivot, turned the way the strings run: it swings across them,
        // about that way's own line, and a positive turn about +z carries what hangs under the pivot east - toward the
        // middle line for the west string's, away from it for the east string's (the Rules count toward the middle as
        // positive on both).
        static void Pendulums(CourseBuilder b)
        {
            float chain = F(R.PendulumChain), disc = F(R.PendulumDisc), thick = F(R.PendulumThick), yaw = F(R.NeckYaw);
            for (int i = 0; i < R.PendulumCount; i++)
            {
                float beam = float.MaxValue, middle = 0f;
                for (int neck = 0; neck < 2; neck++)
                {
                    int s = neck, n = i;   // copied: the lambda keeps its own
                    var pivot = V(F(R.PendulumPivotX(s, n)), F(R.PendulumPivotY(s, n)), F(R.PendulumPivotZ(s, n)));
                    beam = Mathf.Min(beam, pivot.y);
                    middle += pivot.z * .5f;
                    var root = Root(b, Names.Pendulum(s, n), pivot, yaw);
                    root.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.AngleAxis((s == 0 ? 1 : -1) * F(R.PendulumAngle(n, t)), Vector3.forward));
                    Part(root, "RW pendulum chain", V(0f, -(chain - disc * .5f) * .5f, 0f), V(ChainWide, chain - disc * .5f, ChainWide), Solid.None);
                    // The bob: a disc facing along the strings, so its rim is what comes at a pawn.
                    SeeThrough(YardKit.Cylinder(root, Names.BobBody, V(0f, -chain, 0f), Vector3.forward, disc, thick, Grey, Solid.NoClimb));
                    // A swinging bob throws along its way and up, and knocks down.
                    var impact = YardKit.Shell(root, Names.Hit(Names.Pendulum(s, n)), V(0f, -chain, 0f), V(disc + .2f, disc + .2f, thick + .5f), F(R.PendulumHit));
                    impact.knockdownSpeed = 3f;
                    impact.minSpeed = 1f;
                    impact.knockdownSeconds = .8f;
                    impact.speedScale = 0f;
                    impact.maxPush = F(R.PendulumHit);
                    impact.lift = F(R.PendulumLift);
                    impact.alongShare = 1f;
                    impact.replaceSpeed = true;
                    impact.cooldown = .6f;
                }
                // The beam both of a pair hang from, over the two strings, and the two rods it hangs by from the roof
                // (pictures).
                float west = F(R.NeckFromX) - BeamReach, east = F(R.NeckFromX) + BeamReach;
                Picture(b, "RW pendulum beam " + (i + 1), V(west, beam - .05f, middle - BeamHalf), V(east, beam + BeamDeep, middle + BeamHalf));
                foreach (float x in new[] { west + BeamRodIn, east - BeamRodIn })
                    Picture(b, "RW pendulum beam rod " + (i + 1) + (x < F(R.NeckFromX) ? " W" : " E"), V(x - BeamRod * .5f, beam + BeamDeep, middle - BeamRod * .5f),
                            V(x + BeamRod * .5f, F(R.ShellTop), middle + BeamRod * .5f));
            }
        }

        // ------------------------------------------------------------------ the cushions

        const float TasselDiameter = .32f, CushionPost = .5f;

        // Three on the middle line, their tops level: a square pad on a post (the post a picture), a tassel at each
        // corner, and its WardrobeCushion, which throws whoever lands on it. The root is the middle of the pad's top,
        // turned the way the strings run.
        static void Cushions(CourseBuilder b)
        {
            float side = F(R.CushionSide), thick = F(R.CushionThick), pit = F(R.WellFloor), yaw = F(R.NeckYaw);
            for (int i = 0; i < R.CushionCount; i++)
            {
                var at = V(F(R.CushionX(i)), F(R.CushionTop(i)), F(R.CushionZ(i)));
                var root = Root(b, Names.Cushion(i), at, yaw);
                Walkable(Part(root, Names.CushionBody, V(0f, -thick * .5f, 0f), V(side, thick, side), Solid.NoClimb));
                foreach (float x in new[] { -.5f, .5f })
                    foreach (float z in new[] { -.5f, .5f })
                        YardKit.Ball(root, "RW cushion tassel", V(x * side, -thick * .5f, z * side), TasselDiameter, Grey, Solid.None);
                b.Cylinder("RW cushion post", V(at.x, pit, at.z), CushionPost, at.y - thick - pit, Grey, false);
                // Where it throws a pawn that steers on: a hop along the root's own +z, onto the next stop's top - the
                // next cushion's (RoyalWardrobeRules.CushionNextAlong / CushionNextTop), or past the last one the
                // board's rest, which lies lower.
                root.gameObject.AddComponent<WardrobeCushion>().Configure(i, side, V(0f, F(R.CushionNextTop(i) - R.CushionTop(i)), F(R.CushionHop)));
            }
        }

        // ------------------------------------------------------------------ the pearls

        // Where a pearl's flat top is at `t` (the section's frame), or far below while it is off its string.
        static Vector3 PearlAt(int neck, int cluster, int pearl, double t)
        {
            double along = R.PearlAlong(neck, cluster, pearl, t);
            if (!R.PearlOn(neck, along)) return V(F(R.NeckFromX), Stowed.y, F(R.NeckFromZ));
            return V(F(R.PearlX(neck, along, t)), F(R.PearlTop(along)), F(R.PearlZ(neck, along, t)));
        }

        // Where a pearl is placed before it wakes: its turn of the loop at clock 0, spread over the part of the string the
        // pearls ride.
        static Vector3 PearlRest(int neck, int cluster, int pearl)
        {
            double along = R.NeckOn[neck] + (R.NeckOff[neck] - R.NeckOn[neck]) * R.PearlAlong(neck, cluster, pearl, 0) / R.NeckLoop(neck);
            return V(F(R.PearlX(neck, along, 0)), F(R.PearlTop(along)), F(R.PearlZ(neck, along, 0)));
        }

        // Threaded on, taken off, or gone round its loop between two clock times: a cut, not a motion.
        static bool PearlCut(int neck, int cluster, int pearl, double from, double to)
        {
            double a0 = R.PearlAlong(neck, cluster, pearl, from), a1 = R.PearlAlong(neck, cluster, pearl, to);
            return R.PearlOn(neck, a0) != R.PearlOn(neck, a1) || Math.Abs(a1 - a0) > 1.0;
        }

        // A ball of `radius` whose top is cut flat, `flat` in radius: the flat lies in the mesh's y = 0, the ball hangs
        // under it. Convex (its own collider), every face flat.
        static Mesh PearlMesh(float radius, float flat)
        {
            float rise = Mathf.Sqrt(radius * radius - flat * flat);
            var middle = new Vector3(0f, -rise, 0f);
            // Rings from the flat's rim down to the foot: polar angles from the rim's own to 180 degrees.
            float first = Mathf.Acos(rise / radius) * Mathf.Rad2Deg;
            var polar = new List<float> { first };
            for (float a = 60f; a < 170f; a += 25f)
                if (a > first + 10f) polar.Add(a);
            var points = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 At(float polarDegrees, int side)
            {
                float p = polarDegrees * Mathf.Deg2Rad, a = side * 2f * Mathf.PI / PearlSides;
                return middle + new Vector3(radius * Mathf.Sin(p) * Mathf.Cos(a), radius * Mathf.Cos(p), radius * Mathf.Sin(p) * Mathf.Sin(a));
            }
            Vector3 foot = middle + Vector3.down * radius;
            for (int side = 0; side < PearlSides; side++)
            {
                int next = (side + 1) % PearlSides;
                Face(points, triangles, middle, Vector3.zero, At(first, side), At(first, next));
                for (int ring = 0; ring + 1 < polar.Count; ring++)
                {
                    Vector3 a = At(polar[ring], side), c = At(polar[ring], next), d = At(polar[ring + 1], next), e = At(polar[ring + 1], side);
                    Face(points, triangles, middle, a, c, d);
                    Face(points, triangles, middle, a, d, e);
                }
                Face(points, triangles, middle, At(polar[polar.Count - 1], side), At(polar[polar.Count - 1], next), foot);
            }
            var mesh = new Mesh { name = "RW pearl" };
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
