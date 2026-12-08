using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Act 2 of the royal wardrobe, the pearl necklaces (R968; R1027: straight north, with pendulums and cushions - design
    // v0.2 7 beat 6): the clasp landing north of the music box (CP6), and three ways from it to the wardrobe terraces.
    //   the strings    two strings of pearls. The pearls flow along their strings in clusters - the west string's toward
    //                  the pawn, the east string's the pawn's way - and both strings sway. Every pearl is a WardrobeMover
    //                  (RoyalWardrobeRules.PearlAlong / PearlX / PearlZ / PearlTop): a ball with its top cut flat to stand
    //                  on, on its string while its middle is between NeckOn and NeckOff, put away far below for the rest of
    //                  its loop (the maids at the clasps thread them on and take them off). The bare string between
    //                  clusters is a picture (WardrobeString): nobody stands on it.
    //   the pendulums  two over each string, hung from beams across the hall: a bob on a chain (a WardrobeMover turning
    //                  about its pivot by PendulumAngle, with one YardImpact shell) that sweeps across the pearls and, at
    //                  the inner end of its swing, through the cushions' way.
    //   the cushions   three bouncing cushions on the middle line between the strings (WardrobeCushion: whoever lands is
    //                  thrown on to the next one, or straight up if it does not steer). The fast way, and the risky one.
    // The west string and the cushions end on the clasp rest, a step under the lowest gallery; the east string at that
    // gallery's own front edge.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string PearlBody = "RW pearl body", ClaspRest = "RW clasp rest", ClaspTongue = "RW clasp rest tongue",
                                CushionBody = "RW cushion body", BobBody = "RW pendulum bob";
            // Pearl `pearl` of cluster `cluster` of a string (0 the west, 1 the east): its WardrobeMover root.
            public static string Pearl(int neck, int cluster, int pearl) => "RW pearl " + (neck == 0 ? "W" : "E") + (cluster + 1) + "-" + (pearl + 1);
            // Cushion i (0 the first): its root, in the middle of its top.
            public static string Cushion(int i) => "RW cushion " + (i + 1);
            // Pendulum i of a string (0 the west, 1 the east): its WardrobeMover root, on its pivot.
            public static string Pendulum(int neck, int i) => "RW pendulum " + (neck == 0 ? "W" : "E") + (i + 1);
        }

        const int PearlSides = 16;
        const float StringWide = .1f;

        static void Pearls(CourseBuilder b)
        {
            float ground = F(R.Ground), rest = F(R.ClaspRestTop), rail = F(R.RailThick);
            float rx0 = F(R.ClaspRestX0), rx1 = F(R.ClaspRestX1), rz0 = F(R.ClaspRestZ0), rz1 = F(R.ClaspRestZ1), tz0 = F(R.ClaspTongueZ0);
            Slab(b, Names.ClaspLanding, F(R.ClaspX0), F(R.ClaspX1), F(R.ClaspZ0), F(R.ClaspZ1), ground);
            Slab(b, Names.ClaspRest, rx0, rx1, rz0, rz1, rest);
            Slab(b, Names.ClaspTongue, rx0, F(R.ClaspTongueX1), tz0, rz0, rest);
            // Railed on its far and west sides: a pawn thrown off the last cushion lands here at speed.
            Rail(b, "RW rail clasp rest N", rx0 - rail, rx1, rz1, rz1 + rail, rest);
            Rail(b, "RW rail clasp rest W", rx0 - rail, rx0, tz0, rz1, rest);
            // Who threads the pearls on and takes them off: a maid by each string's near end, one at the far end.
            float maidZ = F(R.ClaspZ1) - .6f;
            Figure(b.parent, "RW pearl maid S-W", V(F(R.NeckPointX(0, R.NeckMean(0, 0))) - 1.6f, ground, maidZ));
            Figure(b.parent, "RW pearl maid S-E", V(F(R.NeckPointX(0, R.NeckMean(1, 0))) + 1.2f, ground, maidZ));
            Figure(b.parent, "RW pearl maid N", V(rx0 + .6f, rest, rz1 - .6f));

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

        const float ChainWide = .12f, BeamDeep = .6f, BeamHalf = 1.1f;

        // Two over each string. A pendulum's root is its pivot, turned the way the strings run: it swings across them,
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
                // The beam both of a pair hang from, from wardrobe tower to wardrobe tower (a picture).
                Picture(b, "RW pendulum beam " + (i + 1), V(F(R.HallX0 + R.TowerDeep), beam - .05f, middle - BeamHalf), V(F(R.HallX1 - R.TowerDeep), beam + BeamDeep, middle + BeamHalf));
            }
        }

        // ------------------------------------------------------------------ the cushions

        const float TasselDiameter = .32f, CushionPost = .5f;

        // Three on the middle line, each a step higher: a square pad on a post (the post a picture), a tassel at each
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
                // Where it throws a pawn that steers on: a hop along the root's own +z and a step up - the next cushion's
                // top (RoyalWardrobeRules.CushionNextAlong), or past the last one the clasp rest.
                root.gameObject.AddComponent<WardrobeCushion>().Configure(i, side, V(0f, F(R.CushionRise), F(R.CushionHop)));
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
