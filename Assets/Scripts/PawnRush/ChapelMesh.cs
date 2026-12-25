using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // Meshes for the Royal Chapel's shapes that are neither boxes nor cylinders (R1131 v3): a convex slab on the plan whose top
    // may lean (the stair's wedges, the font's rim, the galleries' corners), a flat piece of a ring (the rose window's
    // shutters, the wax round a dish), a star-shaped sheet (the water), flat ribbons (the whirl's marks) and a sheet pierced by
    // round sockets (v5: the chute of the votive candles). On the plan a point is (x, z). Every face has its own corners, so the
    // edges read hard.
    static class ChapelMesh
    {
        sealed class Faces
        {
            readonly List<Vector3> corners = new List<Vector3>();
            readonly List<int> triangles = new List<int>();

            // A flat face, its corners the way the clock goes seen from outside.
            public void Add(params Vector3[] face)
            {
                int first = corners.Count;
                corners.AddRange(face);
                for (int i = 1; i + 1 < face.Length; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + i);
                    triangles.Add(first + i + 1);
                }
            }

            public Mesh Make(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(corners);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // A convex plan from its foot at y0 up to `top` over each corner (one value: flat). Four corners whose tops lie in no
        // one plane fold along the higher diagonal, as the convex collider made from the mesh does.
        public static Mesh Prism(string name, Vector2[] plan, float y0, params float[] top)
        {
            int n = plan.Length;
            float area = 0f;
            for (int i = 0; i < n; i++) area += plan[i].x * plan[(i + 1) % n].y - plan[(i + 1) % n].x * plan[i].y;
            var foot = new Vector3[n];
            var head = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                int k = area > 0f ? n - 1 - i : i;   // the way the clock goes, from above
                foot[i] = new Vector3(plan[k].x, y0, plan[k].y);
                head[i] = new Vector3(plan[k].x, top.Length == 1 ? top[0] : top[k], plan[k].y);
            }
            var faces = new Faces();
            if (n == 4 && !OtherWay(head))
            {
                faces.Add(head[0], head[1], head[2]);
                faces.Add(head[0], head[2], head[3]);
            }
            else if (n == 4)
            {
                faces.Add(head[1], head[2], head[3]);
                faces.Add(head[1], head[3], head[0]);
            }
            else faces.Add(head);
            var under = (Vector3[])foot.Clone();
            System.Array.Reverse(under);
            faces.Add(under);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                faces.Add(foot[i], foot[j], head[j], head[i]);
            }
            return faces.Make(name);
        }

        // Whether the diagonal 1-3 passes over 0-2 where they cross on the plan.
        static bool OtherWay(Vector3[] q)
        {
            Vector2 a = new Vector2(q[0].x, q[0].z), b = new Vector2(q[2].x, q[2].z) - a, c = new Vector2(q[1].x, q[1].z), d = new Vector2(q[3].x, q[3].z) - c;
            float cross = b.x * d.y - b.y * d.x;
            if (Mathf.Abs(cross) < 1e-6f) return false;
            var e = c - a;
            float t = (e.x * d.y - e.y * d.x) / cross, s = (e.x * b.y - e.y * b.x) / cross;
            return Mathf.Lerp(q[1].y, q[3].y, s) > Mathf.Lerp(q[0].y, q[2].y, t) + 1e-5f;
        }

        // A piece of a ring lying on the plan: rIn to rOut, from degree a0 to a1 (from +z towards +x), y0 to y1 tall.
        public static Mesh Sector(string name, float rIn, float rOut, float a0, float a1, float y0, float y1)
        {
            var faces = new Faces();
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 7.5f - .01f));
            bool whole = a1 - a0 > 359.9f;
            Vector3 At(float r, int i, float y)
            {
                float a = (a0 + (a1 - a0) * i / n) * Mathf.Deg2Rad;
                return new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a));
            }
            for (int i = 0; i < n; i++)
            {
                faces.Add(At(rIn, i, y1), At(rOut, i, y1), At(rOut, i + 1, y1), At(rIn, i + 1, y1));
                faces.Add(At(rIn, i + 1, y0), At(rOut, i + 1, y0), At(rOut, i, y0), At(rIn, i, y0));
                faces.Add(At(rOut, i, y0), At(rOut, i + 1, y0), At(rOut, i + 1, y1), At(rOut, i, y1));
                if (rIn > 1e-3f) faces.Add(At(rIn, i + 1, y0), At(rIn, i, y0), At(rIn, i, y1), At(rIn, i + 1, y1));
            }
            if (!whole)
            {
                faces.Add(At(rIn, 0, y0), At(rOut, 0, y0), At(rOut, 0, y1), At(rIn, 0, y1));
                faces.Add(At(rOut, n, y0), At(rIn, n, y0), At(rIn, n, y1), At(rOut, n, y1));
            }
            return faces.Make(name);
        }

        // A level sheet at y 0, `half` either side and `run` long from z 0, with round sockets `r` at `holes`: submesh 0 the
        // sheet, submesh 1 the sockets' sides and feet `deep` down. One sheet on a grid of `step` whose corners every
        // neighbour shares, a square of some steps either way round each socket (they stand on the grid's crossings, no two
        // squares overlapping): a body sliding over it meets no seam. Not convex.
        public static Mesh Pierced(string name, float half, float run, float step, IList<Vector2> holes, float r, float deep)
        {
            const int sides = 32;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            List<int> top = new List<int>(), inside = new List<int>();
            int nx = Mathf.RoundToInt(2f * half / step), nz = Mathf.CeilToInt(run / step - 1e-4f);
            for (int k = 0; k <= nz; k++)
                for (int i = 0; i <= nx; i++)
                {
                    points.Add(new Vector3(-half + i * step, 0f, Mathf.Min(run, k * step)));
                    normals.Add(Vector3.up);
                }
            int At(int i, int k) => k * (nx + 1) + i;
            void Up(int a, int b, int c)
            {
                bool turned = Vector3.Cross(points[b] - points[a], points[c] - points[a]).y < 0f;
                top.Add(a);
                top.Add(turned ? c : b);
                top.Add(turned ? b : c);
            }
            var taken = new bool[nx, nz];
            int s = Mathf.CeilToInt((r + .1f) / step);
            foreach (var hole in holes)
            {
                int ci = Mathf.RoundToInt((hole.x + half) / step), ck = Mathf.RoundToInt(hole.y / step);
                for (int i = ci - s; i < ci + s; i++)
                    for (int k = ck - s; k < ck + s; k++) taken[i, k] = true;
                // The square's corners, round from +x towards +z, and the socket's rim the same way.
                var outer = new List<int>();
                for (int k = 0; k < s; k++) outer.Add(At(ci + s, ck + k));
                for (int i = s; i > -s; i--) outer.Add(At(ci + i, ck + s));
                for (int k = s; k > -s; k--) outer.Add(At(ci - s, ck + k));
                for (int i = -s; i < s; i++) outer.Add(At(ci + i, ck - s));
                for (int k = -s; k < 0; k++) outer.Add(At(ci + s, ck + k));
                var middle = new Vector3(hole.x, 0f, hole.y);
                int rim = points.Count;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * 2f * Mathf.PI / sides;
                    points.Add(middle + new Vector3(r * Mathf.Cos(a), 0f, r * Mathf.Sin(a)));
                    normals.Add(Vector3.up);
                }
                float Turn(int v)
                {
                    var d = points[v] - middle;
                    float a = Mathf.Atan2(d.z, d.x);
                    return a < -1e-4f ? a + 2f * Mathf.PI : a;
                }
                int p = 0, q = 0, n = outer.Count;
                while (p < n || q < sides)
                {
                    float next = p + 1 >= n ? 2f * Mathf.PI : Turn(outer[p + 1]), rimNext = (q + 1) * 2f * Mathf.PI / sides;
                    if (q >= sides || p < n && next <= rimNext)
                    {
                        Up(outer[p % n], outer[(p + 1) % n], rim + q % sides);
                        p++;
                    }
                    else
                    {
                        Up(rim + q % sides, outer[p % n], rim + (q + 1) % sides);
                        q++;
                    }
                }
                // Its sides, facing its middle, and its foot.
                int wall = points.Count;
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * 2f * Mathf.PI / sides;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    points.Add(middle + way * r);
                    points.Add(middle + way * r - Vector3.up * deep);
                    normals.Add(-way);
                    normals.Add(-way);
                }
                for (int j = 0; j < sides; j++)
                {
                    int a = wall + 2 * j;
                    foreach (var t in new[] { new[] { a, a + 2, a + 3 }, new[] { a, a + 3, a + 1 } })
                    {
                        bool turned = Vector3.Dot(Vector3.Cross(points[t[1]] - points[t[0]], points[t[2]] - points[t[0]]), normals[a]) < 0f;
                        inside.Add(t[0]);
                        inside.Add(turned ? t[2] : t[1]);
                        inside.Add(turned ? t[1] : t[2]);
                    }
                }
                int foot = points.Count;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * 2f * Mathf.PI / sides;
                    points.Add(middle + new Vector3(r * Mathf.Cos(a), -deep, r * Mathf.Sin(a)));
                    normals.Add(Vector3.up);
                }
                for (int j = 1; j + 1 < sides; j++)
                {
                    inside.Add(foot);
                    inside.Add(foot + j + 1);
                    inside.Add(foot + j);
                }
            }
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    if (taken[i, k]) continue;
                    Up(At(i, k), At(i, k + 1), At(i + 1, k + 1));
                    Up(At(i, k), At(i + 1, k + 1), At(i + 1, k));
                }
            var mesh = new Mesh { name = name, subMeshCount = 2 };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, points.ConvertAll(v => new Vector2(v.x, v.z)));
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(inside, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A flat frame round a wide by deep top, `bar` wide, from y0 to y1.
        public static Mesh Frame(string name, float wide, float deep, float bar, float y0, float y1)
        {
            var faces = new Faces();
            Vector3 C(int i, bool inner, float y)
            {
                float x = wide * .5f - (inner ? bar : 0f), z = deep * .5f - (inner ? bar : 0f);
                return new Vector3(i == 0 || i == 1 ? -x : x, y, i == 0 || i == 3 ? -z : z);
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                faces.Add(C(i, false, y1), C(j, false, y1), C(j, true, y1), C(i, true, y1));
                faces.Add(C(j, false, y0), C(j, false, y1), C(i, false, y1), C(i, false, y0));
                faces.Add(C(i, true, y0), C(i, true, y1), C(j, true, y1), C(j, true, y0));
            }
            return faces.Make(name);
        }

        // A sheet seen from above whose whole outline (the way the clock goes) is in sight of `middle`.
        public static Mesh Sheet(string name, Vector2 middle, IList<Vector2> outline, float y)
        {
            var faces = new Faces();
            for (int i = 0; i < outline.Count; i++)
            {
                var p = outline[i];
                var q = outline[(i + 1) % outline.Count];
                faces.Add(new Vector3(middle.x, y, middle.y), new Vector3(p.x, y, p.y), new Vector3(q.x, y, q.y));
            }
            return faces.Make(name);
        }

        // Flat ribbons `wide` across along each line, seen from above.
        public static Mesh Ribbons(string name, IList<Vector2[]> lines, float wide, float y)
        {
            var faces = new Faces();
            foreach (var line in lines)
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    Vector2 p = line[i], q = line[i + 1], along = (q - p).normalized, right = new Vector2(along.y, -along.x) * (wide * .5f);
                    Vector3 Up(Vector2 v) => new Vector3(v.x, y, v.y);
                    faces.Add(Up(p - right), Up(q - right), Up(q + right), Up(p + right));
                }
            return faces.Make(name);
        }

        // A wall of falling water for ChapelLook.Flood: round a line `half` off it on either side from z0 (a round end) out to z1, from y1
        // down to y0 and there out over the pool. Its uv are metres, those down it drawn out, so that it falls some 3.5 m a second;
        // white at the lip, at the edge and most of all at the foot.
        public static Mesh Curtain(string name, float half, float z0, float z1, float y1, float y0)
        {
            const int cap = 8, rows = 11, skirt = 2;
            const float step = .3f, drawn = .27f, spread = .62f;
            // (`along` runs on round the end without a leap: one between two neighbours would squeeze metres of the picture into a hand's breadth)
            var line = new List<(Vector2 at, Vector2 way, float along)>();
            int bays = Mathf.CeilToInt((z1 - z0) / step);
            for (int i = 0; i <= bays; i++) line.Add((new Vector2(half, Mathf.Lerp(z1, z0, i / (float)bays)), Vector2.right, Mathf.Lerp(z1, z0, i / (float)bays)));
            for (int i = 1; i < cap; i++)
            {
                float a = Mathf.PI * i / cap;
                line.Add((new Vector2(half * Mathf.Cos(a), z0 - half * Mathf.Sin(a)), new Vector2(Mathf.Cos(a), -Mathf.Sin(a)), z0 - half * a));
            }
            for (int i = 0; i <= bays; i++) line.Add((new Vector2(-half, Mathf.Lerp(z0, z1, i / (float)bays)), Vector2.left, z0 - half * Mathf.PI - (z1 - z0) * i / bays));
            var at = new List<Vector3>();
            var facing = new List<Vector3>();
            var uv = new List<Vector3>();
            var tone = new List<Color32>();
            var faces = new List<int>();
            for (int i = 0; i < line.Count; i++)
            {
                var (foot, way, along) = line[i];
                float ripple = Mathf.Sin(along * 5.3f) * .6f + Mathf.Sin(along * 11.7f + 1.3f) * .4f, end = Mathf.Clamp01(1f - (foot.y - z0) / .8f);
                for (int k = 0; k < rows + skirt; k++)
                {
                    float f = Mathf.Min(1f, k / (rows - 1f)), off = Mathf.Lerp(-.05f, .07f, f) + .035f * ripple * f, down = Mathf.Lerp(y1, y0, f);
                    int past = k - (rows - 1);          // on the pool's face
                    if (past > 0) off += spread * past / skirt * (1f + .3f * ripple);
                    var p = foot + way * off;
                    at.Add(new Vector3(p.x, past > 0 ? y0 : down, p.y));
                    var bent = way + new Vector2(-way.y, way.x) * (.35f * Mathf.Cos(along * 5.3f));
                    facing.Add(past > 0 ? Vector3.up : new Vector3(bent.x, .15f + .5f * f * f, bent.y).normalized);
                    uv.Add(new Vector3(along, (down - (past > 0 ? spread * past / skirt : 0f)) * drawn, 1f));
                    float foam = past > 0 ? past == skirt ? 0f : .85f : .34f + .28f * end + .5f * Mathf.Pow(f, 5f) + .3f * Mathf.Pow(1f - f, 6f);
                    tone.Add(new Color32((byte)(255f * Mathf.Clamp01(foam)), 255, 255, (byte)(255f * (1f - (past > 0 ? .9f : .35f + .3f * (1f - f))))));
                }
            }
            int high = rows + skirt;
            for (int i = 0; i + 1 < line.Count; i++)
                for (int k = 0; k + 1 < high; k++)
                {
                    int q = i * high + k, u = q + high;
                    faces.Add(q); faces.Add(q + 1); faces.Add(u + 1); faces.Add(q); faces.Add(u + 1); faces.Add(u);
                }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(at);
            mesh.SetNormals(facing);
            mesh.SetUVs(0, uv);
            mesh.SetColors(tone);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A lotus round a dish of radius r (the user's golden lotus candle dishes): petals out from its rim and up, drawn from
        // both sides.
        public static Mesh Lotus(string name, float r, int petals, float reach, float rise)
        {
            var faces = new Faces();
            for (int i = 0; i < petals; i++)
            {
                float a = 360f / petals * i, w = 360f / petals * .46f;
                Vector3 At(float deg, float far, float up)
                {
                    float rad = deg * Mathf.Deg2Rad;
                    return new Vector3(far * Mathf.Sin(rad), up, far * Mathf.Cos(rad));
                }
                Vector3 p = At(a - w, r, 0f), q = At(a - w * .55f, r + reach * .6f, rise * .55f), tip = At(a, r + reach, rise),
                        s = At(a + w * .55f, r + reach * .6f, rise * .55f), t = At(a + w, r, 0f);
                faces.Add(p, q, tip, s, t);
                faces.Add(t, s, tip, q, p);
            }
            return faces.Make(name);
        }
    }
}
