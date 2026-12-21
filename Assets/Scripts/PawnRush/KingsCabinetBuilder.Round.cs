using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // The King's cabinet's round parts (structure B, R1126): the fan-shaped sorting hall and the half-moon gallery are ring
    // sectors, built of wedges (convex prisms, each its own collider), with walls and railings of short straight boxes laid
    // tangent to the ring. Angles are degrees about a centre (cx, cz): x = cx + r cos a, z = cz + r sin a (0 east, 90 north).
    public static partial class KingsCabinetBuilder
    {
        // A ring's wedges and wall boxes span this many degrees each.
        public const float ArcStep = 10f;

        public static Vector2 Polar(float cx, float cz, float r, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(cx + r * Mathf.Cos(a), cz + r * Mathf.Sin(a));
        }

        static Vector3 Corner(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // One triangle, wound so that it faces away from `inside`.
        static void Face(List<Vector3> points, List<int> triangles, Vector3 inside, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f)
            {
                var swap = b;
                b = c;
                c = swap;
            }
            int at = points.Count;
            points.Add(a);
            points.Add(b);
            points.Add(c);
            triangles.Add(at);
            triangles.Add(at + 1);
            triangles.Add(at + 2);
        }

        // A convex prism: `outline` are the (x, z) corners of a convex polygon in `parent`'s frame, standing from y0 to y1.
        // Every face is flat; when solid the collider is the same convex mesh.
        static GameObject Prism(Transform parent, string name, Vector2[] outline, float y0, float y1, Material material, YardKit.Solid solid)
        {
            int n = outline.Length;
            var points = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 inside = Vector3.zero;
            foreach (var p in outline) inside += Corner(p, (y0 + y1) * .5f);
            inside /= n;
            for (int i = 1; i < n - 1; i++)
            {
                Face(points, triangles, inside, Corner(outline[0], y1), Corner(outline[i], y1), Corner(outline[i + 1], y1));
                Face(points, triangles, inside, Corner(outline[0], y0), Corner(outline[i], y0), Corner(outline[i + 1], y0));
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = outline[i], c = outline[(i + 1) % n];
                Face(points, triangles, inside, Corner(a, y0), Corner(c, y0), Corner(c, y1));
                Face(points, triangles, inside, Corner(a, y0), Corner(c, y1), Corner(a, y1));
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (solid == YardKit.Solid.None) return go;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            if (solid == YardKit.Solid.NoClimb) go.AddComponent<NoClimbSurface>();
            else if (solid == YardKit.Solid.GrabOnly) go.AddComponent<GrabOnlySurface>();
            return go;
        }

        // The outline of one wedge of a ring from a0 to a1. Its inner corners are on rIn; its outer corners are far enough
        // out that the outer edge's middle is on rOut (where the tangent wall boxes' faces are).
        static Vector2[] WedgeOutline(float cx, float cz, float rIn, float rOut, float a0, float a1)
        {
            float outer = rOut / Mathf.Cos((a1 - a0) * .5f * Mathf.Deg2Rad);
            return new[] { Polar(cx, cz, rIn, a0), Polar(cx, cz, outer, a0), Polar(cx, cz, outer, a1), Polar(cx, cz, rIn, a1) };
        }

        // A ring sector's floor from angle a0 to a1 (a1 > a0), standing from y0 to y1: slate sides nobody holds, a grey (or
        // `top`) top that is walked on - Mass, round.
        static void RingFloor(CourseBuilder b, string name, float cx, float cz, float rIn, float rOut, float a0, float a1, float y0, float y1, Material top = null)
        {
            var at = b.Group(name);
            int n = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / ArcStep));
            for (int i = 0; i < n; i++)
            {
                float f0 = a0 + (a1 - a0) * i / n, f1 = a0 + (a1 - a0) * (i + 1) / n;
                var outline = WedgeOutline(cx, cz, rIn, rOut, f0, f1);
                Prism(at, name + " " + (i + 1), outline, y0, y1, Look.NoClimb, YardKit.Solid.NoClimb).AddComponent<CourseFloor>();
                Prism(at, name + " " + (i + 1) + " top", outline, y1 - .01f, y1 + .005f, top != null ? top : Look.Floor, YardKit.Solid.None);
            }
        }

        // A wall (or a railing) round a ring from a0 to a1, nobody holds it: straight boxes `thick` deep whose inner faces
        // touch the radius r at their middles, y0 .. y1.
        static void ArcWall(CourseBuilder b, string name, float cx, float cz, float r, float thick, float a0, float a1, float y0, float y1)
        {
            var at = b.Group(name);
            int n = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / ArcStep));
            float step = (a1 - a0) / n, length = 2f * (r + thick) * Mathf.Tan(step * .5f * Mathf.Deg2Rad) + .02f;
            for (int i = 0; i < n; i++)
            {
                float mid = a0 + step * (i + .5f);
                Vector2 c = Polar(cx, cz, r + thick * .5f, mid);
                // The box's z is the ring's radius there (yaw 90 - a turns +z to (cos a, sin a)), its x along the ring.
                YardKit.Box(at, name + " " + (i + 1), V(c.x, (y0 + y1) * .5f, c.y), V(length, y1 - y0, thick), Look.NoClimb, YardKit.Solid.NoClimb,
                            Quaternion.Euler(0f, 90f - mid, 0f));
            }
        }

        // A straight railing one sees through (R1126: what is past a railing is the way on): the block nobody holds or
        // passes is kept and not drawn, and a balustrade is drawn in its place - a plinth, a cap and balusters.
        const float BalusterPlinth = .14f, BalusterCap = .1f, BalusterWide = .09f, BalusterPitch = .6f;

        static GameObject OpenRail(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var rail = Block(b, name, x0, x1, y0, y1, z0, z1);
            rail.GetComponent<Renderer>().enabled = false;
            var at = b.Group(name + " (balustrade)");
            float plinth = y0 + BalusterPlinth, cap = y1 - BalusterCap;
            PictureSpan(at, name + " plinth", V(x0, y0, z0), V(x1, plinth, z1), Look.NoClimb);
            PictureSpan(at, name + " cap", V(x0, cap, z0), V(x1, y1, z1), Look.NoClimb);
            bool alongX = x1 - x0 >= z1 - z0;
            float from = alongX ? x0 : z0, run = alongX ? x1 - x0 : z1 - z0, across = alongX ? (z0 + z1) * .5f : (x0 + x1) * .5f;
            int bays = Mathf.Max(1, Mathf.RoundToInt(run / BalusterPitch));
            for (int i = 0; i <= bays; i++)
            {
                float p = Mathf.Clamp(from + run * i / bays, from + BalusterWide * .5f, from + run - BalusterWide * .5f);
                Vector3 mid = alongX ? V(p, (plinth + cap) * .5f, across) : V(across, (plinth + cap) * .5f, p);
                Picture(at, name + " baluster", mid, V(BalusterWide, cap - plinth, BalusterWide), Look.NoClimb);
            }
            return rail;
        }
    }
}
