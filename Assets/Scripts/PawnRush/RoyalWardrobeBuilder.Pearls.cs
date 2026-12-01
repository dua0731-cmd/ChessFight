using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Act 2 of the royal wardrobe, the pearl necklaces (R968, design v0.2 7 beat 6): the clasp landing north of the music
    // box (CP8), and two strings of pearls from it up to the wardrobe terraces. The pearls flow along their strings in
    // clusters - the west string's toward the pawn, the east string's the pawn's way - and both strings sway. Every pearl is
    // a WardrobeMover (RoyalWardrobeRules.PearlAlong / PearlX / PearlZ / PearlTop): a ball with its top cut flat to stand
    // on, on its string while its middle is between NeckOn and NeckOff, put away far below for the rest of its loop (the
    // maids at the clasps thread them on and take them off). The bare string between clusters is a picture
    // (WardrobeString): nobody stands on it. The west string ends on the clasp rest, a step under the lowest gallery.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string PearlBody = "RW pearl body", ClaspRest = "RW clasp rest";
            // Pearl `pearl` of cluster `cluster` of a string (0 the west, 1 the east): its WardrobeMover root.
            public static string Pearl(int neck, int cluster, int pearl) => "RW pearl " + (neck == 0 ? "W" : "E") + (cluster + 1) + "-" + (pearl + 1);
        }

        const int PearlSides = 16;
        const float StringWide = .1f;

        static void Pearls(CourseBuilder b)
        {
            float ground = F(R.Ground), half = F(R.TerraceHalf), rest = F(R.GalleryY(0) - R.ClaspRestDrop);
            Slab(b, Names.ClaspLanding, F(R.ClaspX0), F(R.ClaspX1), F(R.ClaspZ0), F(R.ClaspZ1), ground);
            Slab(b, Names.ClaspRest, -half - F(R.ClaspRestWide), -half, F(R.GalleryZ0(0)), F(R.GalleryZ1(0)), rest);
            // Who threads the pearls on and takes them off: a maid at either end.
            Figure(b.parent, "RW pearl maid S", V(F(R.NeckFromX) - 3.2f, ground, F(R.NeckFromZ) - .4f));
            Figure(b.parent, "RW pearl maid N", V(-half - F(R.ClaspRestWide) + .6f, rest, F(R.GalleryZ1(0)) - .6f));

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
        }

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
