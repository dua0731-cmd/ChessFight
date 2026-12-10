using System.Collections.Generic;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Course 2 of the royal wardrobe, the pearl necklace way (R968; R1028: right after the first course; R1055: the user's
    // revision of 12-10 - the pearls fixed, a landing shakes the pearl and the ones before and behind it, and whoever stands
    // on a shaking pearl stumbles): two ways from the top gallery's north edge to the clasp platform, one each side of the
    // middle line, and between them the floating shears (Tailor).
    //   the pearls     a way is two strings of pearls (strand 0 the inner, 1 the outer, StrandGap apart), each pearl a ball
    //                  whose top is cut flat to stand on, in runs (PearlRuns) with a jump (RunGap) between runs. A pearl is a
    //                  kinematic body on its string, at rest unless a shake runs through it (WardrobePearls: a landing sets
    //                  one off, and it dips and rolls the pearls it reaches). Its root is the ball's middle, on the string,
    //                  so it rolls about the string; its flat top lies PearlFlatRise over it, at WayY.
    //   the strings    a line through each string's pearls (WardrobeString), from the top gallery's face to the clasp
    //                  platform's (a picture: nobody stands on it).
    //   the pendulums  three over each way and only over the ways, each pair hung from a beam across the hall: a bob on a
    //                  chain (a WardrobeMover turning about its pivot by PendulumAngle, with one YardImpact shell) that
    //                  sweeps across the way's two strings.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string PearlWays = "RW pearl ways", PearlBody = "RW pearl body", BobBody = "RW pendulum bob";
            // Pearl `pearl` (0 the southmost) of string `strand` (0 the inner) of way `way` (0 the west): its root, a
            // kinematic body WardrobePearls moves.
            public static string Pearl(int way, int strand, int pearl) => "RW pearl " + Side(R.WaySide(way)) + strand + "-" + (pearl + 1);
            public static string PearlString(int way, int strand) => "RW pearl string " + Side(R.WaySide(way)) + strand;
            // Pendulum i (0 the southmost) over way `way`: its WardrobeMover root, on its pivot.
            public static string Pendulum(int way, int i) => "RW pendulum " + Side(R.WaySide(way)) + (i + 1);
        }

        const int PearlSides = 16;
        const float StringWide = .1f;

        static void Pearls(CourseBuilder b)
        {
            var mesh = PearlMesh(F(R.PearlDiameter) * .5f, F(R.PearlFlat) * .5f);
            int per = R.PearlsPerStrand;
            var bodies = new Rigidbody[4 * per];
            float rise = F(R.PearlFlatRise), middle = F(R.WayY) - rise;
            for (int way = 0; way < 2; way++)
                for (int strand = 0; strand < 2; strand++)
                {
                    float x = F(R.StrandX(way, strand));
                    var beads = new Transform[per];
                    for (int pearl = 0; pearl < per; pearl++)
                    {
                        var root = Root(b, Names.Pearl(way, strand, pearl), V(x, middle, F(R.PearlZs[pearl])));
                        var ball = Hull(root, Names.PearlBody, mesh, Grey, Solid.NoClimb);
                        ball.transform.localPosition = V(0f, rise, 0f);
                        Walkable(ball);
                        bodies[WardrobePearls.PearlIndex(way, strand, pearl)] = Kinematic(root);
                        beads[pearl] = root;
                    }
                    // The string runs through the pearls' middles, from the gallery's face to the platform's.
                    var line = Root(b, Names.PearlString(way, strand), Vector3.zero).gameObject.AddComponent<LineRenderer>();
                    line.sharedMaterial = Grey;
                    line.startWidth = line.endWidth = StringWide;
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.gameObject.AddComponent<WardrobeString>().Configure(beads, V(x, middle, F(R.NeckZ0)), V(x, middle, F(R.ClaspZ0)));
                }
            Root(b, Names.PearlWays, Vector3.zero).gameObject.AddComponent<WardrobePearls>().Configure(bodies);
            Pendulums(b);
        }

        // ------------------------------------------------------------------ the pendulums

        const float ChainWide = .12f, BeamDeep = .6f, BeamHalf = .5f;

        // A pendulum's root is its pivot. A positive turn about +z carries what hangs under the pivot east: toward the middle
        // line for the west way's, away from it for the east way's (the Rules count toward the middle as positive on both).
        static void Pendulums(CourseBuilder b)
        {
            float chain = F(R.PendulumChain), disc = F(R.PendulumDisc), thick = F(R.PendulumThick), wall = F(R.HallHalf);
            for (int i = 0; i < R.PendulumCount; i++)
            {
                for (int way = 0; way < 2; way++)
                {
                    int w = way, n = i;   // copied: the lambda keeps its own
                    var root = Root(b, Names.Pendulum(w, n), V(F(R.PendulumPivotX(w, n)), F(R.PendulumPivotY(n)), F(R.PendulumPivotZ(n))));
                    root.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.AngleAxis(-R.WaySide(w) * F(R.PendulumAngle(n, t)), Vector3.forward));
                    Part(root, "RW pendulum chain", V(0f, -(chain - disc * .5f) * .5f, 0f), V(ChainWide, chain - disc * .5f, ChainWide), Solid.None);
                    // The bob: a disc facing along the way, so its rim is what comes at a pawn.
                    SeeThrough(YardKit.Cylinder(root, Names.BobBody, V(0f, -chain, 0f), Vector3.forward, disc, thick, Grey, Solid.NoClimb));
                    // A swinging bob throws across the way and up, and knocks down.
                    var impact = YardKit.Shell(root, Names.Hit(Names.Pendulum(w, n)), V(0f, -chain, 0f), V(disc + .2f, disc + .2f, thick + .5f), F(R.PendulumHit));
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
                // The beam the pair hangs from, across the hall from wall to wall (a picture).
                float y = F(R.PendulumPivotY(i)), z = F(R.PendulumPivotZ(i));
                Picture(b, "RW pendulum beam " + (i + 1), V(-wall, y - .05f, z - BeamHalf), V(wall, y + BeamDeep, z + BeamHalf));
            }
        }

        // ------------------------------------------------------------------ the pearl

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
