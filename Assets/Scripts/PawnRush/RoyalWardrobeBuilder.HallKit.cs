using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's hall kit (R1061): how the hall's dressing (RoyalWardrobeBuilder.Hall.cs) is modelled. A Sculpt
    // gathers one picture's mesh from plain shapes - boxes, prisms, turned shapes, tubes, sheets of cloth, arches - laid in
    // a frame that is pushed and popped, so a part is written once and stood wherever it goes; in the grey box's two greys
    // (the neutral one, and the deep one for the back of an opening). Every face is wound by its own normals: a shape may
    // be turned or mirrored in a frame and is still seen from its outside. Nothing here makes a collider - the dressing is
    // pictures only - and no two faces are laid in one plane looking the same way.
    public static partial class RoyalWardrobeBuilder
    {
        // The meshes of the hall's parts, made once: a part that stands in many places is one mesh.
        static readonly Dictionary<string, Mesh> hallMeshes = new Dictionary<string, Mesh>();

        static Mesh HallMesh(string key, Action<Sculpt> make)
        {
            if (hallMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var sculpt = new Sculpt();
            make(sculpt);
            mesh = sculpt.Bake("RW hall " + key);
            hallMeshes[key] = mesh;
            return mesh;
        }

        // A part's name with the sizes that tell it from the same part in another size.
        static string Key(string what, params float[] sizes)
        {
            foreach (float size in sizes) what += " " + size.ToString("0.###", CultureInfo.InvariantCulture);
            return what;
        }

        // A smooth line through `line`'s points, `per` steps a stretch (Catmull-Rom).
        static List<Vector3> Curve(IList<Vector3> line, int per)
        {
            var path = new List<Vector3>();
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector3 p0 = line[Mathf.Max(i - 1, 0)], p1 = line[i], p2 = line[i + 1], p3 = line[Mathf.Min(i + 2, line.Count - 1)];
                for (int k = 0; k < per; k++)
                {
                    float t = k / (float)per, t2 = t * t, t3 = t2 * t;
                    path.Add(.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                }
            }
            path.Add(line[line.Count - 1]);
            return path;
        }

        sealed class Sculpt
        {
            readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            readonly List<int> grey = new List<int>(), deep = new List<int>();
            readonly Stack<Matrix4x4> held = new Stack<Matrix4x4>();
            Matrix4x4 frame = Matrix4x4.identity, slope = Matrix4x4.identity;
            bool dark;

            // ------------------------------------------------------------------ the frame

            public void Push(Matrix4x4 local)
            {
                held.Push(frame);
                frame = frame * local;
                slope = frame.inverse.transpose;
            }

            public void Push(Vector3 at) => Push(Matrix4x4.Translate(at));
            public void Push(Vector3 at, Quaternion turn) => Push(Matrix4x4.TRS(at, turn, Vector3.one));
            public void Push(Vector3 at, Quaternion turn, Vector3 scale) => Push(Matrix4x4.TRS(at, turn, scale));

            // A frame seen from the side: its x is the frame's z (out from the wall), its z the frame's -x.
            public void PushSide() => Push(Matrix4x4.Rotate(Quaternion.Euler(0f, -90f, 0f)));

            public void Pop()
            {
                frame = held.Pop();
                slope = frame.inverse.transpose;
            }

            // What follows is in the deep grey (or in the neutral one again).
            public void Dark(bool on) => dark = on;

            // ------------------------------------------------------------------ points and faces

            int Point(Vector3 p, Vector3 n)
            {
                points.Add(frame.MultiplyPoint3x4(p));
                Vector3 turned = slope.MultiplyVector(n);
                normals.Add(turned.sqrMagnitude > 1e-12f ? turned.normalized : Vector3.up);
                return points.Count - 1;
            }

            // A triangle of three points already there, wound to be seen from the side their normals look to.
            void Tri(int a, int b, int c)
            {
                Vector3 across = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                if (across.sqrMagnitude < 1e-14f) return;
                var faces = dark ? deep : grey;
                faces.Add(a);
                if (Vector3.Dot(across, normals[a] + normals[b] + normals[c]) >= 0f)
                {
                    faces.Add(b);
                    faces.Add(c);
                }
                else
                {
                    faces.Add(c);
                    faces.Add(b);
                }
            }

            void Cell(int a, int b, int c, int d)
            {
                Tri(a, b, c);
                Tri(a, c, d);
            }

            // A flat face: its corners in order round it, seen from where `n` looks.
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) => Cell(Point(a, n), Point(b, n), Point(c, n), Point(d, n));

            public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 n) => Tri(Point(a, n), Point(b, n), Point(c, n));

            // ------------------------------------------------------------------ boxes and prisms

            public void Box(Vector3 a, Vector3 c)
            {
                Vector3 lo = Vector3.Min(a, c), hi = Vector3.Max(a, c);
                Quad(V(lo.x, lo.y, lo.z), V(lo.x, hi.y, lo.z), V(hi.x, hi.y, lo.z), V(hi.x, lo.y, lo.z), Vector3.back);
                Quad(V(lo.x, lo.y, hi.z), V(hi.x, lo.y, hi.z), V(hi.x, hi.y, hi.z), V(lo.x, hi.y, hi.z), Vector3.forward);
                Quad(V(lo.x, lo.y, lo.z), V(lo.x, lo.y, hi.z), V(lo.x, hi.y, hi.z), V(lo.x, hi.y, lo.z), Vector3.left);
                Quad(V(hi.x, lo.y, lo.z), V(hi.x, hi.y, lo.z), V(hi.x, hi.y, hi.z), V(hi.x, lo.y, hi.z), Vector3.right);
                Quad(V(lo.x, hi.y, lo.z), V(lo.x, hi.y, hi.z), V(hi.x, hi.y, hi.z), V(hi.x, hi.y, lo.z), Vector3.up);
                Quad(V(lo.x, lo.y, lo.z), V(hi.x, lo.y, lo.z), V(hi.x, lo.y, hi.z), V(lo.x, lo.y, hi.z), Vector3.down);
            }

            // A box by its middle and size, turned.
            public void Block(Vector3 center, Vector3 size, Quaternion turn)
            {
                Push(center, turn);
                Box(-size * .5f, size * .5f);
                Pop();
            }

            // A prism: `outline` its corners in the frame's xy plane (any simple outline, either way round), from z0 to z1.
            public void Prism(IList<Vector2> outline, float z0, float z1)
            {
                int n = outline.Count;
                float area = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = outline[i], q = outline[(i + 1) % n];
                    area += p.x * q.y - q.x * p.y;
                }
                bool counter = area > 0f;
                float lo = Mathf.Min(z0, z1), hi = Mathf.Max(z0, z1);
                var ears = Ears(outline, counter);
                for (int i = 0; i + 2 < ears.Count; i += 3)
                {
                    Vector2 a = outline[ears[i]], b = outline[ears[i + 1]], c = outline[ears[i + 2]];
                    Flat(V(a.x, a.y, lo), V(b.x, b.y, lo), V(c.x, c.y, lo), Vector3.back);
                    Flat(V(a.x, a.y, hi), V(b.x, b.y, hi), V(c.x, c.y, hi), Vector3.forward);
                }
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = outline[i], q = outline[(i + 1) % n], e = q - p;
                    if (e.sqrMagnitude < 1e-12f) continue;
                    Vector3 outward = counter ? V(e.y, -e.x, 0f) : V(-e.y, e.x, 0f);
                    Quad(V(p.x, p.y, lo), V(q.x, q.y, lo), V(q.x, q.y, hi), V(p.x, p.y, hi), outward.normalized);
                }
            }

            // An outline cut into triangles (ear clipping): three corner numbers a triangle.
            static List<int> Ears(IList<Vector2> outline, bool counter)
            {
                var left = new List<int>();
                for (int i = 0; i < outline.Count; i++) left.Add(i);
                var found = new List<int>();
                int guard = 0;
                while (left.Count > 3 && guard++ < 4096)
                {
                    bool cut = false;
                    for (int i = 0; i < left.Count && !cut; i++)
                    {
                        int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                        float turn = Across(outline[b] - outline[a], outline[c] - outline[b]);
                        if (Mathf.Abs(turn) <= 1e-9f)
                        {
                            // A corner on a straight line: nothing to cut off.
                            left.RemoveAt(i);
                            cut = true;
                            break;
                        }
                        if (counter ? turn < 0f : turn > 0f) continue;   // the outline turns the other way here: not an ear
                        bool holds = false;
                        for (int k = 0; k < left.Count && !holds; k++)
                        {
                            int p = left[k];
                            if (p == a || p == b || p == c) continue;
                            holds = Within(outline[p], outline[a], outline[b], outline[c]);
                        }
                        if (holds) continue;
                        found.Add(a);
                        found.Add(b);
                        found.Add(c);
                        left.RemoveAt(i);
                        cut = true;
                    }
                    if (!cut) break;
                }
                if (left.Count == 3) found.AddRange(left);
                return found;
            }

            static float Across(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

            static bool Within(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                float d0 = Across(b - a, p - a), d1 = Across(c - b, p - b), d2 = Across(a - c, p - c);
                bool negative = d0 < 0f || d1 < 0f || d2 < 0f, positive = d0 > 0f || d1 > 0f || d2 > 0f;
                return !(negative && positive);
            }

            // ------------------------------------------------------------------ turned shapes

            // A shape turned round the frame's y axis: `profile` (radius, height) runs up its outside (the outside lies to the
            // right of the way it runs: up a wall, in over a top, down an inner wall); a point written twice is a hard edge.
            // `from` .. `to`: the part of the turn that is made, in degrees from the frame's x toward its z.
            public void Lathe(IList<Vector2> profile, int sides, float from = 0f, float to = 360f)
            {
                int n = profile.Count;
                var rows = new int[n][];
                for (int j = 0; j < n; j++)
                {
                    bool sharpBefore = j > 0 && (profile[j] - profile[j - 1]).sqrMagnitude < 1e-10f;
                    bool sharpAfter = j < n - 1 && (profile[j + 1] - profile[j]).sqrMagnitude < 1e-10f;
                    Vector2 before = j > 0 && !sharpBefore ? profile[j - 1] : profile[j];
                    Vector2 after = j < n - 1 && !sharpAfter ? profile[j + 1] : profile[j];
                    Vector2 along = after - before;
                    if (along.sqrMagnitude < 1e-12f) along = Vector2.up;
                    Vector2 outward = new Vector2(along.y, -along.x).normalized;
                    rows[j] = new int[sides + 1];
                    for (int i = 0; i <= sides; i++)
                    {
                        float a = (from + (to - from) * i / sides) * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                        rows[j][i] = Point(V(c * profile[j].x, profile[j].y, s * profile[j].x), V(c * outward.x, outward.y, s * outward.x));
                    }
                }
                for (int j = 0; j < n - 1; j++)
                {
                    if ((profile[j + 1] - profile[j]).sqrMagnitude < 1e-10f) continue;
                    for (int i = 0; i < sides; i++) Cell(rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]);
                }
            }

            // A ball, or one flattened: `radii` along the frame's axes.
            public void Ball(Vector3 center, Vector3 radii, int sides, int rings)
            {
                var profile = new Vector2[rings + 1];
                for (int i = 0; i <= rings; i++)
                {
                    float a = Mathf.PI * i / rings;
                    profile[i] = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                }
                Push(center, Quaternion.identity, radii);
                Lathe(profile, sides);
                Pop();
            }

            // A round bar along `path`; `taper` (0 at its start .. 1 at its end) scales its radius.
            public void Tube(IList<Vector3> path, float radius, int sides, Func<float, float> taper = null)
            {
                int n = path.Count;
                if (n < 2) return;
                var rows = new int[n][];
                Vector3 side = Vector3.zero;
                for (int j = 0; j < n; j++)
                {
                    Vector3 along = ((j < n - 1 ? path[j + 1] : path[j]) - (j > 0 ? path[j - 1] : path[j])).normalized;
                    if (j > 0) side -= along * Vector3.Dot(side, along);   // carried along the path
                    if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(along, Mathf.Abs(along.y) < .9f ? Vector3.up : Vector3.right);
                    side.Normalize();
                    Vector3 other = Vector3.Cross(along, side);
                    float r = radius * (taper != null ? taper(j / (float)(n - 1)) : 1f);
                    rows[j] = new int[sides + 1];
                    for (int i = 0; i <= sides; i++)
                    {
                        float a = Mathf.PI * 2f * i / sides;
                        Vector3 outward = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                        rows[j][i] = Point(path[j] + outward * r, outward);
                    }
                }
                for (int j = 0; j < n - 1; j++)
                    for (int i = 0; i < sides; i++) Cell(rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]);
            }

            public void Rod(Vector3 a, Vector3 c, float radius, int sides) => Tube(new[] { a, c }, radius, sides);

            // ------------------------------------------------------------------ cloth

            // A sheet: `at(u, v)` (0..1 each) its points, `across` by `down` cells, seen from where `facing` looks (a sheet that
            // nowhere turns its back to it: a curtain, a swag, a vault).
            public void Sheet(int across, int down, Func<float, float, Vector3> at, Vector3 facing)
            {
                var p = new Vector3[across + 1, down + 1];
                for (int i = 0; i <= across; i++)
                    for (int j = 0; j <= down; j++) p[i, j] = at(i / (float)across, j / (float)down);
                var index = new int[across + 1, down + 1];
                for (int i = 0; i <= across; i++)
                    for (int j = 0; j <= down; j++)
                    {
                        Vector3 du = p[Mathf.Min(i + 1, across), j] - p[Mathf.Max(i - 1, 0), j], dv = p[i, Mathf.Min(j + 1, down)] - p[i, Mathf.Max(j - 1, 0)];
                        Vector3 n = Vector3.Cross(du, dv);
                        if (n.sqrMagnitude < 1e-14f) n = facing;
                        n.Normalize();
                        if (Vector3.Dot(n, facing) < 0f) n = -n;
                        index[i, j] = Point(p[i, j], n);
                    }
                for (int i = 0; i < across; i++)
                    for (int j = 0; j < down; j++) Cell(index[i, j], index[i + 1, j], index[i + 1, j + 1], index[i, j + 1]);
            }

            // A sheet closed round the frame's y axis (at(0, v) is at(1, v)), seen from outside: a skirt.
            public void Skirt(int around, int up, Func<float, float, Vector3> at)
            {
                var p = new Vector3[around + 1, up + 1];
                for (int i = 0; i <= around; i++)
                    for (int j = 0; j <= up; j++) p[i, j] = at(i / (float)around, j / (float)up);
                var index = new int[around + 1, up + 1];
                for (int i = 0; i <= around; i++)
                    for (int j = 0; j <= up; j++)
                    {
                        Vector3 du = p[i < around ? i + 1 : 1, j] - p[i > 0 ? i - 1 : around - 1, j], dv = p[i, Mathf.Min(j + 1, up)] - p[i, Mathf.Max(j - 1, 0)];
                        Vector3 away = V(p[i, j].x, 0f, p[i, j].z), n = Vector3.Cross(du, dv);
                        if (n.sqrMagnitude < 1e-14f) n = away.sqrMagnitude > 1e-12f ? away : Vector3.up;
                        n.Normalize();
                        if (Vector3.Dot(n, away) < 0f) n = -n;
                        index[i, j] = Point(p[i, j], n);
                    }
                for (int i = 0; i < around; i++)
                    for (int j = 0; j < up; j++) Cell(index[i, j], index[i + 1, j], index[i + 1, j + 1], index[i, j + 1]);
            }

            // ------------------------------------------------------------------ arches

            // A band round (cx, cy) in the frame's xy plane: from radius r0 to r1, from angle a0 to a1 (degrees from x toward
            // y), z0 to z1. A whole turn has no ends; r0 0 is a disc.
            public void Arc(float cx, float cy, float r0, float r1, float a0, float a1, float z0, float z1, int steps)
            {
                float lo = Mathf.Min(z0, z1), hi = Mathf.Max(z0, z1);
                var middle = V(cx, cy, 0f);
                for (int i = 0; i < steps; i++)
                {
                    float b0 = Mathf.Lerp(a0, a1, i / (float)steps) * Mathf.Deg2Rad, b1 = Mathf.Lerp(a0, a1, (i + 1) / (float)steps) * Mathf.Deg2Rad;
                    Vector3 d0 = V(Mathf.Cos(b0), Mathf.Sin(b0), 0f), d1 = V(Mathf.Cos(b1), Mathf.Sin(b1), 0f);
                    Vector3 i0 = middle + d0 * r0, o0 = middle + d0 * r1, i1 = middle + d1 * r0, o1 = middle + d1 * r1, front = V(0f, 0f, hi), rear = V(0f, 0f, lo);
                    Quad(i0 + front, o0 + front, o1 + front, i1 + front, Vector3.forward);
                    Quad(i0 + rear, o0 + rear, o1 + rear, i1 + rear, Vector3.back);
                    Cell(Point(o0 + rear, d0), Point(o0 + front, d0), Point(o1 + front, d1), Point(o1 + rear, d1));
                    if (r0 > 1e-4f) Cell(Point(i0 + rear, -d0), Point(i0 + front, -d0), Point(i1 + front, -d1), Point(i1 + rear, -d1));
                }
                if (Mathf.Abs(a1 - a0) > 359.9f) return;
                foreach (float angle in new[] { a0, a1 })
                {
                    float b = angle * Mathf.Deg2Rad;
                    Vector3 d = V(Mathf.Cos(b), Mathf.Sin(b), 0f), n = V(-d.y, d.x, 0f) * (angle == a0 ? -Mathf.Sign(a1 - a0) : Mathf.Sign(a1 - a0));
                    Quad(middle + d * r0 + V(0f, 0f, lo), middle + d * r1 + V(0f, 0f, lo), middle + d * r1 + V(0f, 0f, hi), middle + d * r0 + V(0f, 0f, hi), n);
                }
            }

            // A wall's skin x0..x1, y0..y1, z0..z1 with an opening in it: `half` either side of cx from `sill` up to `spring`
            // and a half-round over that. Its face, the opening's reveals and its sill; the skin's own edges are other
            // parts' to cover.
            public void ArchWall(float x0, float x1, float y0, float y1, float cx, float half, float sill, float spring, float z0, float z1, int steps)
            {
                Quad(V(x0, y0, z1), V(cx - half, y0, z1), V(cx - half, y1, z1), V(x0, y1, z1), Vector3.forward);
                Quad(V(cx + half, y0, z1), V(x1, y0, z1), V(x1, y1, z1), V(cx + half, y1, z1), Vector3.forward);
                bool raised = sill > y0 + 1e-4f;
                if (raised)
                {
                    Quad(V(cx - half, y0, z1), V(cx + half, y0, z1), V(cx + half, sill, z1), V(cx - half, sill, z1), Vector3.forward);
                    Quad(V(cx - half, sill, z0), V(cx + half, sill, z0), V(cx + half, sill, z1), V(cx - half, sill, z1), Vector3.up);
                }
                for (int i = 0; i < steps; i++)
                {
                    float a0 = Mathf.PI * i / steps, a1 = Mathf.PI * (i + 1) / steps;
                    Vector3 d0 = V(Mathf.Cos(a0), Mathf.Sin(a0), 0f), d1 = V(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                    Vector3 p0 = V(cx, spring, z1) + d0 * half, p1 = V(cx, spring, z1) + d1 * half;
                    Quad(p0, p1, V(p1.x, y1, z1), V(p0.x, y1, z1), Vector3.forward);
                    Cell(Point(V(p0.x, p0.y, z0), -d0), Point(p0, -d0), Point(p1, -d1), Point(V(p1.x, p1.y, z0), -d1));
                }
                Quad(V(cx - half, sill, z0), V(cx - half, sill, z1), V(cx - half, spring, z1), V(cx - half, spring, z0), Vector3.right);
                Quad(V(cx + half, sill, z0), V(cx + half, sill, z1), V(cx + half, spring, z1), V(cx + half, spring, z0), Vector3.left);
            }

            // ------------------------------------------------------------------ the mesh

            public Mesh Bake(string name)
            {
                var mesh = new Mesh { name = name };
                if (points.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(grey, 0);
                mesh.SetTriangles(deep, 1);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
