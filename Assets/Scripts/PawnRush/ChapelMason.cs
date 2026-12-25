using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The Royal Chapel's mason (R1186 v4): builds a zone's pictures - columns, pointed arches, vaults, windows, drapes, gilding -
    // into one mesh a material, so a room's whole dressing costs a draw call per material. Nothing it makes has a collider.
    //   Points are the section's (or a frame's of its own: At). A wall's things are drawn on its surface: `o` a point on it, `right`
    //   along it, `out` into the room, up is up; the metres of a surface go into its uv (the glass and the stars read them).
    public sealed class ChapelMason
    {
        sealed class Pile
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
        }

        readonly Dictionary<Material, Pile> piles = new Dictionary<Material, Pile>();
        readonly Transform parent;
        readonly string name;
        public Matrix4x4 At = Matrix4x4.identity;

        public ChapelMason(Transform parent, string name)
        {
            this.parent = parent;
            this.name = name;
        }

        Pile On(Material m)
        {
            if (!piles.TryGetValue(m, out var p)) piles[m] = p = new Pile();
            return p;
        }

        int Add(Pile p, Vector3 v, Vector3 n, Vector2 u)
        {
            p.V.Add(At.MultiplyPoint3x4(v));
            p.N.Add(At.MultiplyVector(n).normalized);
            p.U.Add(u);
            return p.V.Count - 1;
        }

        // Every pile as a mesh on an object of its own.
        public void Raise()
        {
            foreach (var pair in piles)
            {
                var pile = pair.Value;
                var mesh = new Mesh { name = name + " " + pair.Key.name };
                if (pile.V.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(pile.V);
                mesh.SetNormals(pile.N);
                mesh.SetUVs(0, pile.U);
                mesh.SetTriangles(pile.T, 0);
                mesh.RecalculateBounds();
                var go = new GameObject(name + " " + pair.Key.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = pair.Key;
            }
        }

        // ------------------------------------------------------------------ the pieces

        // A flat face, its corners the way the clock goes seen from outside.
        public void Face(Material m, params Vector3[] c)
        {
            var p = On(m);
            var n = Vector3.Cross(c[1] - c[0], c[2] - c[0]).normalized;
            var right = (c[c.Length - 1] - c[0]).normalized;
            var up = Vector3.Cross(n, right);
            int first = p.V.Count;
            foreach (var v in c) Add(p, v, n, new Vector2(Vector3.Dot(v - c[0], right), Vector3.Dot(v - c[0], -up)));
            for (int i = 1; i + 1 < c.Length; i++) { p.T.Add(first); p.T.Add(first + i); p.T.Add(first + i + 1); }
        }

        public void Box(Material m, Vector3 a, Vector3 b) => Box(m, (a + b) * .5f, b - a, Quaternion.identity);

        public void Box(Material m, Vector3 mid, Vector3 size, Quaternion turn)
        {
            Vector3 x = turn * new Vector3(Mathf.Abs(size.x) * .5f, 0f, 0f), y = turn * new Vector3(0f, Mathf.Abs(size.y) * .5f, 0f), z = turn * new Vector3(0f, 0f, Mathf.Abs(size.z) * .5f);
            void Side(Vector3 o, Vector3 r, Vector3 u) => Face(m, mid + o - r - u, mid + o - r + u, mid + o + r + u, mid + o + r - u);
            Side(-z, x, y); Side(z, -x, y); Side(x, z, y); Side(-x, -z, y); Side(y, x, z); Side(-y, x, -z);
        }

        // A round thing turned about `axis` from `foot`: its profile (radius, along), smooth but where two points lie together.
        public void Lathe(Material m, Vector3 foot, Vector3 axis, int sides, params Vector2[] profile)
        {
            var p = On(m);
            axis.Normalize();
            var x = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized;
            var z = Vector3.Cross(x, axis);
            float along = 0f;
            for (int k = 0; k + 1 < profile.Length; k++)
            {
                Vector2 a = profile[k], b = profile[k + 1], d = b - a;
                if (d.sqrMagnitude < 1e-8f) continue;
                Vector2 Normal(int i)
                {
                    // Between two pieces that meet softly their common normal, else this piece's own.
                    Vector2 own = new Vector2(d.y, -d.x).normalized;
                    int other = i == k ? k - 1 : k + 1;
                    if (other < 0 || other + 1 >= profile.Length) return own;
                    var e = profile[other + 1] - profile[other];
                    if (e.sqrMagnitude < 1e-8f) return own;
                    var theirs = new Vector2(e.y, -e.x).normalized;
                    return Vector2.Dot(own, theirs) > .55f ? (own + theirs).normalized : own;
                }
                Vector2 na = Normal(k), nb = Normal(k + 1);
                int first = p.V.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float r = i * 2f * Mathf.PI / sides;
                    var way = x * Mathf.Cos(r) + z * Mathf.Sin(r);
                    Add(p, foot + way * a.x + axis * a.y, way * na.x + axis * na.y, new Vector2(r * a.x, along));
                    Add(p, foot + way * b.x + axis * b.y, way * nb.x + axis * nb.y, new Vector2(r * b.x, along + d.magnitude));
                }
                along += d.magnitude;
                for (int i = 0; i < sides; i++)
                {
                    int q = first + i * 2;
                    p.T.Add(q); p.T.Add(q + 1); p.T.Add(q + 3);
                    p.T.Add(q); p.T.Add(q + 3); p.T.Add(q + 2);
                }
            }
        }

        public void Ball(Material m, Vector3 at, float r, int sides = 12)
        {
            var profile = new Vector2[9];
            for (int i = 0; i < 9; i++) { float a = Mathf.PI * (i / 8f - .5f); profile[i] = new Vector2(Mathf.Max(0f, r * Mathf.Cos(a)), r * Mathf.Sin(a)); }
            Lathe(m, at, Vector3.up, sides, profile);
        }

        public void Rod(Material m, Vector3 a, Vector3 b, float r, int sides = 8) =>
            Lathe(m, a, b - a, sides, new Vector2(0f, 0f), new Vector2(r, 0f), new Vector2(r, 0f), new Vector2(r, (b - a).magnitude), new Vector2(r, (b - a).magnitude), new Vector2(0f, (b - a).magnitude));

        // A round bar along a line of points.
        public void Tube(Material m, IList<Vector3> line, float r, int sides = 6, bool closed = false)
        {
            var p = On(m);
            int n = line.Count, rings = closed ? n + 1 : n, first = p.V.Count;
            var side = Vector3.zero;
            float along = 0f;
            for (int i = 0; i < rings; i++)
            {
                var at = line[i % n];
                var way = closed ? line[(i + 1) % n] - line[(i + n - 1) % n] : line[Mathf.Min(i + 1, n - 1)] - line[Mathf.Max(i - 1, 0)];
                way.Normalize();
                if (side == Vector3.zero) side = Vector3.Cross(way, Mathf.Abs(way.y) > .9f ? Vector3.right : Vector3.up);
                side = (side - way * Vector3.Dot(side, way)).normalized;
                var up = Vector3.Cross(way, side);
                if (i > 0) along += (at - line[(i - 1) % n]).magnitude;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * 2f * Mathf.PI / sides;
                    var o = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    Add(p, at + o * r, o, new Vector2(a * r, along));
                }
            }
            for (int i = 0; i + 1 < rings; i++)
                for (int k = 0; k < sides; k++)
                {
                    int q = first + i * (sides + 1) + k, u = q + sides + 1;
                    p.T.Add(q); p.T.Add(q + 1); p.T.Add(u + 1);
                    p.T.Add(q); p.T.Add(u + 1); p.T.Add(u);
                }
        }

        // ------------------------------------------------------------------ the pointed arch

        const float Point = 1.1f, Round = (1f + Point * Point) * .5f;   // two arcs that meet Point half-spans up

        // How high a pointed arch stands, 0 .. 1, t (-1 .. 1) across its span.
        public static float Arch(float t)
        {
            t = Mathf.Clamp01(Mathf.Abs(t));
            return Mathf.Sqrt(Mathf.Max(0f, Round * Round - (t + Round - 1f) * (t + Round - 1f))) / Point;
        }

        // The outline of an opening on a wall (x across, y up from its sill): up its left side, over its pointed head, down its right.
        public static List<Vector2> Opening(float half, float spring, float rise, int steps = 8)
        {
            var line = new List<Vector2> { new Vector2(-half, 0f) };
            for (int i = -steps; i <= steps; i++)
            {
                // Closer together towards the feet, where the arc is steepest.
                float t = Mathf.Sin(i * Mathf.PI * .5f / steps);
                line.Add(new Vector2(half * t, spring + rise * Arch(t)));
            }
            line.Add(new Vector2(half, 0f));
            return line;
        }

        // A sheet filling an opening, `off` out of the wall; its uv in metres from the middle of its sill.
        public void Fill(Material m, Vector3 o, Vector3 right, Vector3 outward, IList<Vector2> line, float off)
        {
            var p = On(m);
            int first = p.V.Count;
            float low = float.MaxValue, high = float.MinValue, x = 0f;
            foreach (var q in line) { low = Mathf.Min(low, q.y); high = Mathf.Max(high, q.y); x += q.x / line.Count; }
            var mid = new Vector2(x, Mathf.Lerp(low, high, .45f));
            Vector3 Put(Vector2 q) => o + right * q.x + Vector3.up * q.y + outward * off;
            Add(p, Put(mid), outward, mid);
            foreach (var q in line) Add(p, Put(q), outward, q);
            bool turned = Vector3.Dot(Vector3.Cross(Vector3.up, right), outward) > 0f;   // which way the outline runs seen from the room
            for (int i = 0; i < line.Count; i++)
            {
                int a = first + 1 + i, b = first + 1 + (i + 1) % line.Count;
                p.T.Add(first); p.T.Add(turned ? a : b); p.T.Add(turned ? b : a);
            }
        }

        // A moulding along a line on a wall, from the line outward by `wide` and out of the wall by `deep`: its front, both its sides.
        public void Moulding(Material m, Vector3 o, Vector3 right, Vector3 outward, IList<Vector2> line, float wide, float deep, bool closed = false, float back = 0f)
        {
            var p = On(m);
            int n = line.Count, segs = closed ? n : n - 1;
            Vector2 Normal(int i)
            {
                Vector2 before = closed ? line[(i + n - 1) % n] : line[Mathf.Max(i - 1, 0)], after = closed ? line[(i + 1) % n] : line[Mathf.Min(i + 1, n - 1)], at = line[i % n];
                Vector2 a = (at - before).normalized, b = (after - at).normalized;
                if (a == Vector2.zero) a = b;
                if (b == Vector2.zero) b = a;
                Vector2 na = new Vector2(-a.y, a.x), nb = new Vector2(-b.y, b.x), sum = na + nb;
                if (sum.sqrMagnitude < 1e-4f) return na;
                sum.Normalize();
                return sum / Mathf.Max(.5f, Vector2.Dot(sum, na));
            }
            Vector3 Put(Vector2 q, float off) => o + right * q.x + Vector3.up * q.y + outward * off;
            bool turned = Vector3.Dot(Vector3.Cross(Vector3.up, right), outward) > 0f;
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if (turned) Face(m, a, b, c, d);
                else Face(m, d, c, b, a);
            }
            for (int i = 0; i < segs; i++)
            {
                int j = (i + 1) % n;
                Vector2 a = line[i], b = line[j], c = b + Normal(j) * wide, d = a + Normal(i) * wide;
                Quad(Put(d, deep), Put(c, deep), Put(b, deep), Put(a, deep));
                Quad(Put(a, deep), Put(b, deep), Put(b, back), Put(a, back));
                Quad(Put(c, deep), Put(d, deep), Put(d, back), Put(c, back));
            }
        }

        // ------------------------------------------------------------------ the chapel's parts

        public static List<Vector2> Circle(Vector2 mid, float r, int steps = 28)
        {
            var line = new List<Vector2>();
            for (int i = 0; i < steps; i++) line.Add(mid + r * new Vector2(Mathf.Sin(i * 2f * Mathf.PI / steps), Mathf.Cos(i * 2f * Mathf.PI / steps)));
            return line;
        }

        // A window of `lights` lancets under one great pointed arch, a round light over them: `glass` a light (by its width and
        // height; sky, if one looks out), marble tracery, a gold line round it, a sill. `o` the middle of its sill on the wall.
        public void Window(Vector3 o, Vector3 right, Vector3 outward, float half, float tall, int lights, System.Func<float, float, Material> glass)
        {
            float rise = Mathf.Min(half * 1.35f, tall * .45f), spring = tall - rise;
            var outline = Opening(half, spring, rise);
            var stone = ChapelLook.Marble;
            Moulding(stone, o, right, outward, outline, .34f, .26f);
            Moulding(ChapelLook.Gold, o, right, outward, Opening(half + .34f, spring, rise + .34f), .07f, .16f);
            Box(stone, o - Vector3.up * .16f + outward * .2f, Abs(right) * (half * 2f + 1.1f) + Vector3.up * .3f + Abs(outward) * .5f, Quaternion.identity);
            float wide = 2f * half / lights, bar = .11f;
            var whole = glass(wide, tall);
            bool clear = whole == ChapelLook.Sky;
            if (clear || lights == 1) Fill(whole, o, right, outward, outline, .02f);
            if (lights == 1) return;
            // The lancets: their heads end under the round light.
            float eye = Mathf.Min(half * .42f, rise * .5f), head = wide * .62f, foot = spring - head * .35f;
            var eyeAt = new Vector2(0f, spring + rise * .46f);
            if (!clear) Fill(glass(half * 2f, tall), o, right, outward, outline, .01f);
            for (int i = 0; i < lights; i++)
            {
                float x = (i - (lights - 1) * .5f) * wide, up = foot - (lights > 2 && Mathf.Abs(i - (lights - 1) * .5f) > .9f ? wide * .3f : 0f);
                var light = Opening(wide * .5f - bar, up, head);
                var at = o + right * x;
                if (!clear) Fill(whole, at, right, outward, light, .03f);
                Moulding(stone, at, right, outward, light, bar, .15f);
            }
            var round = Circle(eyeAt, eye);
            if (!clear) Fill(glass(eye * 2f, eye * 2f), o + Vector3.up * (eyeAt.y - eye), right, outward, Circle(new Vector2(0f, eye), eye), .03f);
            Moulding(stone, o, right, outward, round, .13f, .16f, true);
            if (clear)
                for (int k = 0; k < 6; k++)
                {
                    // Six cusps in a clear eye.
                    float a = k * Mathf.PI / 3f;
                    Moulding(stone, o, right, outward, Circle(eyeAt + eye * .55f * new Vector2(Mathf.Sin(a), Mathf.Cos(a)), eye * .36f, 12), .06f, .1f, true);
                }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // A cluster of shafts standing against a wall (its middle on the wall's face): plinth, rings, a gilded capital at its top.
        public void Pier(Vector3 foot, float top, float r, Vector3 outward)
        {
            var stone = ChapelLook.Marble;
            var gold = ChapelLook.Gold;
            var side = Vector3.Cross(Vector3.up, outward);
            void Shaft(Vector3 at, float w)
            {
                float tall = top - at.y;
                Lathe(stone, at, Vector3.up, 12, new Vector2(w * 1.5f, 0f), new Vector2(w * 1.5f, .5f), new Vector2(w * 1.5f, .5f), new Vector2(w * 1.15f, .72f), new Vector2(w * 1.3f, .84f), new Vector2(w, 1f),
                      new Vector2(w, 1f), new Vector2(w, tall - 1f), new Vector2(w, tall - 1f), new Vector2(w * 1.05f, tall - .9f));
                Lathe(gold, at + Vector3.up * (tall - .9f), Vector3.up, 12, new Vector2(w * 1.18f, 0f), new Vector2(w * 1.18f, .1f), new Vector2(w * 1.02f, .14f), new Vector2(w * 1.1f, .4f), new Vector2(w * 1.75f, .78f), new Vector2(w * 1.75f, .78f), new Vector2(w * 1.75f, .9f), new Vector2(0f, .9f));
                float band = at.y + tall * .5f;
                Lathe(gold, new Vector3(at.x, band, at.z), Vector3.up, 12, new Vector2(w, 0f), new Vector2(w * 1.25f, .06f), new Vector2(w * 1.25f, .16f), new Vector2(w, .22f));
            }
            Shaft(foot + outward * r * .3f, r);
            Shaft(foot + side * r * 1.25f, r * .55f);
            Shaft(foot - side * r * 1.25f, r * .55f);
        }

        // The point of a cross vault over a bay (half a by b round `mid`, whose y is the spring): s, t -1 .. 1.
        static Vector3 Web(Vector3 mid, float a, float b, float rise, float s, float t) => mid + new Vector3(a * s, rise * Mathf.Max(Arch(s), Arch(t)), b * t);

        // A cross vault: its four webs strewn with stars, gilded ribs along its edges and groins, a star boss at its crown.
        public void Vault(Vector3 mid, float a, float b, float rise, float rib = .17f)
        {
            const int along = 20, across = 5;
            for (int side = 0; side < 4; side++)
            {
                // A web lies between two groins; along it the arch, across it straight out to the bay's edge.
                bool acrossX = side < 2;
                float sign = (side & 1) == 0 ? 1f : -1f;
                Sheet(ChapelLook.Vault, along, across, (u, v) =>
                {
                    float t = Mathf.Sin((u - .5f) * Mathf.PI), far = sign * Mathf.Lerp(Mathf.Abs(t), 1f, v);
                    float near = Mathf.Clamp(t, -.97f, .97f), slope = (Arch(Mathf.Abs(near) + .01f) - Arch(Mathf.Abs(near) - .01f)) / .02f * Mathf.Sign(near) * rise;
                    var at = acrossX ? Web(mid, a, b, rise, far, t) : Web(mid, a, b, rise, t, far);
                    return (at, acrossX ? new Vector3(0f, -1f, slope / b) : new Vector3(slope / a, -1f, 0f), acrossX ? new Vector2(at.x, Mathf.Asin(t) * b) : new Vector2(at.z + 40f, Mathf.Asin(t) * a));
                });
            }
            List<Vector3> Rib(System.Func<float, Vector3> at)
            {
                var line = new List<Vector3>();
                for (int i = -12; i <= 12; i++) line.Add(at(Mathf.Sin(i * Mathf.PI * .5f / 12)) - Vector3.up * rib * .4f);
                return line;
            }
            foreach (float g in new[] { -1f, 1f })
            {
                float turn = g;
                Tube(ChapelLook.Gold, Rib(t => Web(mid, a, b, rise, t, t * turn)), rib);
                Tube(ChapelLook.Marble, Rib(t => Web(mid, a, b, rise, turn, t)), rib * 1.5f);
                Tube(ChapelLook.Marble, Rib(t => Web(mid, a, b, rise, t, turn)), rib * 1.5f);
            }
            Boss(mid + Vector3.up * (rise - rib), rib * 5f);
        }

        // A dome over a room of `sides` walls, `inn` from its middle to each, the first wall's middle at yaw 0: a web a wall, gilded
        // ribs from its corners to a ring round `open` left clear at the crown.
        public void Dome(Vector3 mid, float inn, float rise, int sides, float open, float rib = .2f)
        {
            float half = Mathf.PI / sides, wide = inn * Mathf.Tan(half), from = open / inn;
            for (int i = 0; i < sides; i++)
            {
                float yaw = i * 2f * half;
                Vector3 way = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)), side = new Vector3(way.z, 0f, -way.x);
                int n = i;
                Sheet(ChapelLook.Vault, 8, 14, (u, v) =>
                {
                    float s = Mathf.Lerp(from, 1f, Mathf.Sin(v * Mathf.PI * .5f)), near = Mathf.Min(s, .97f), slope = (Arch(near + .01f) - Arch(near - .01f)) / .02f * rise / inn;
                    return (mid + way * (inn * s) + side * (wide * s * (u * 2f - 1f)) + Vector3.up * rise * Arch(s), way * slope - Vector3.up, new Vector2(wide * s * (u * 2f - 1f) + n * 31f, v * (inn + rise) * .8f));
                });
                var line = new List<Vector3>();
                var corner = new Vector3(Mathf.Sin(yaw + half), 0f, Mathf.Cos(yaw + half)) * (inn / Mathf.Cos(half));
                for (int k = 0; k <= 16; k++)
                {
                    float s = Mathf.Lerp(from, 1f, Mathf.Sin(k / 16f * Mathf.PI * .5f));
                    line.Add(mid + corner * s + Vector3.up * (rise * Arch(s) - rib * .4f));
                }
                Tube(ChapelLook.Gold, line, rib);
            }
            float crown = mid.y + rise * Arch(from);
            var ring = new List<Vector3>();
            for (int i = 0; i < sides; i++)
            {
                float yaw = (i + .5f) * 2f * half;
                ring.Add(new Vector3(mid.x, crown, mid.z) + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * (open / Mathf.Cos(half)));
            }
            Tube(ChapelLook.Gold, ring, rib * 1.5f, 8, true);
        }

        // A curved sheet drawn over (u, v) in 0 .. 1: each point's place, the way it faces and its uv.
        public void Sheet(Material m, int nu, int nv, System.Func<float, float, (Vector3 at, Vector3 way, Vector2 uv)> point)
        {
            var p = On(m);
            int first = p.V.Count;
            for (int i = 0; i <= nu; i++)
                for (int k = 0; k <= nv; k++)
                {
                    var q = point(i / (float)nu, k / (float)nv);
                    Add(p, q.at, q.way.normalized, q.uv);
                }
            for (int i = 0; i < nu; i++)
                for (int k = 0; k < nv; k++)
                {
                    int q = first + i * (nv + 1) + k, u = q + nv + 1;
                    var face = Vector3.Cross(p.V[q + 1] - p.V[q], p.V[u + 1] - p.V[q]) + Vector3.Cross(p.V[u + 1] - p.V[q], p.V[u] - p.V[q]);
                    bool right = Vector3.Dot(face, p.N[q] + p.N[u + 1]) >= 0f;
                    p.T.Add(q); p.T.Add(right ? q + 1 : u + 1); p.T.Add(right ? u + 1 : q + 1);
                    p.T.Add(q); p.T.Add(right ? u + 1 : u); p.T.Add(right ? u : u + 1);
                }
        }

        // A gilded star hanging face down at a crown.
        public void Boss(Vector3 at, float r)
        {
            Lathe(ChapelLook.Gold, at + Vector3.up * .1f, Vector3.down, 16, new Vector2(r * .62f, 0f), new Vector2(r * .62f, .12f), new Vector2(r * .3f, .34f), new Vector2(0f, .4f));
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector3 way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), side = new Vector3(way.z, 0f, -way.x);
                Face(ChapelLook.Gold, at + way * r * .5f + side * r * .2f, at + way * r * 1.35f, at + way * r * .5f - side * r * .2f);
            }
        }

        // A crown seen from the front, `r` half its width, its band's foot at `at`: a band, five points with balls, purple within.
        public void Crown(Vector3 at, float r)
        {
            var gold = ChapelLook.Gold;
            Lathe(ChapelLook.VelvetDeep, at + Vector3.up * r * .2f, Vector3.up, 16, new Vector2(r * .9f, 0f), new Vector2(r * .95f, r * .4f), new Vector2(r * .6f, r * .8f), new Vector2(0f, r * .95f));
            Lathe(gold, at, Vector3.up, 20, new Vector2(r * .92f, 0f), new Vector2(r * 1.04f, 0f), new Vector2(r * 1.04f, 0f), new Vector2(r * 1.06f, r * .32f), new Vector2(r * 1.06f, r * .32f), new Vector2(r * .94f, r * .32f));
            for (int k = 0; k < 8; k++)
            {
                float a = (k + .5f) * Mathf.PI / 4f;
                Vector3 way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), side = new Vector3(way.z, 0f, -way.x);
                Vector3 b0 = at + way * r * 1.02f + Vector3.up * r * .3f, tip = at + way * r * 1.16f + Vector3.up * r * .98f;
                Face(gold, b0 + side * r * .36f, tip, b0 - side * r * .36f);
                Face(gold, b0 - side * r * .36f, tip, b0 + side * r * .36f);
                Ball(gold, tip, r * .13f, 8);
            }
        }

        // A sun on a wall: a disc and its rays, long and short by turns, from r0 to r1.
        public void Glory(Vector3 at, Vector3 right, Vector3 outward, float r0, float r1, int rays, float from = 0f, float to = 360f)
        {
            var gold = ChapelLook.Gold;
            bool turned = Vector3.Dot(Vector3.Cross(Vector3.up, right), outward) > 0f;
            for (int i = 0; i < rays; i++)
            {
                float a = (from + (to - from) * (i + .5f) / rays) * Mathf.Deg2Rad, far = i % 2 == 0 ? r1 : Mathf.Lerp(r0, r1, .68f), w = (to - from) * Mathf.Deg2Rad / rays * .36f;
                Vector3 Put(float angle, float r, float off) => at + right * (Mathf.Sin(angle) * r) + Vector3.up * (Mathf.Cos(angle) * r) + outward * off;
                Vector3 b0 = Put(a - w, r0, .05f), b1 = Put(a + w, r0, .05f), ridge = Put(a, r0, .22f), tip = Put(a, far, .06f);
                if (turned) { Face(gold, b0, tip, ridge); Face(gold, ridge, tip, b1); }
                else { Face(gold, ridge, tip, b0); Face(gold, b1, tip, ridge); }
            }
        }

        // Cloth hung in folds from `a` to `b` (their heights its top), down to `foot`, `out` from the wall; its middle drawn in to
        // one side at two thirds down if `tied`.
        public void Drape(Material m, Vector3 a, Vector3 b, float foot, Vector3 outward, float fold = .12f, float tied = 0f)
        {
            var p = On(m);
            var way = b - a;
            float wide = way.magnitude;
            way /= wide;
            int nx = Mathf.Max(8, Mathf.CeilToInt(wide / .11f)), ny = 9, first = p.V.Count;
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float u = i / (float)nx, v = j / (float)ny, y = Mathf.Lerp(a.y, foot, v), k = u * wide / .42f * 2f * Mathf.PI, x = u * wide;
                    if (tied != 0f)
                    {
                        // Gathered at the tie, falling free below it.
                        float g = v < .66f ? Mathf.SmoothStep(0f, 1f, v / .66f) : 1f - .35f * (v - .66f) / .34f, to = tied > 0f ? wide * .94f : wide * .06f;
                        x = Mathf.Lerp(x, Mathf.Lerp(to, x, .22f), g);
                    }
                    Add(p, a + way * x + outward * (fold + fold * Mathf.Sin(k)) + Vector3.up * (y - a.y), (outward * 1f - way * Mathf.Cos(k) * .9f).normalized, new Vector2(x, y));
                }
            bool turned = Vector3.Dot(Vector3.Cross(Vector3.up, way), outward) > 0f;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int q = first + j * (nx + 1) + i, u = q + nx + 1;
                    if (turned) { p.T.Add(q); p.T.Add(q + 1); p.T.Add(u + 1); p.T.Add(q); p.T.Add(u + 1); p.T.Add(u); }
                    else { p.T.Add(q); p.T.Add(u + 1); p.T.Add(q + 1); p.T.Add(q); p.T.Add(u); p.T.Add(u + 1); }
                }
        }

        // A tall candlestick, `tall` to its candle's foot, a candle on it, a little flame.
        public void Candlestick(Vector3 foot, float tall, float r)
        {
            Lathe(ChapelLook.Gold, foot, Vector3.up, 14, new Vector2(r, 0f), new Vector2(r, .12f * tall / 3f), new Vector2(r * .45f, .2f * tall / 3f), new Vector2(r * .24f, .5f * tall / 3f), new Vector2(r * .42f, tall * .3f), new Vector2(r * .2f, tall * .36f),
                  new Vector2(r * .2f, tall * .62f), new Vector2(r * .4f, tall * .67f), new Vector2(r * .2f, tall * .73f), new Vector2(r * .24f, tall * .94f), new Vector2(r * .8f, tall * .98f), new Vector2(r * .8f, tall), new Vector2(0f, tall));
            float c = r * 1.6f;
            Lathe(ChapelLook.Candle, foot + Vector3.up * tall, Vector3.up, 10, new Vector2(r * .3f, 0f), new Vector2(r * .3f, c), new Vector2(0f, c + .03f));
            Lathe(ChapelLook.Coals, foot + Vector3.up * (tall + c + .03f), Vector3.up, 8, new Vector2(0f, 0f), new Vector2(r * .16f, r * .24f), new Vector2(r * .1f, r * .5f), new Vector2(0f, r * .8f));
        }

        // An organ pipe standing on `foot`: a cone, the body, a dark mouth on its front, a gilded lip.
        public void OrganPipe(Vector3 foot, float tall, float r, Vector3 outward)
        {
            Lathe(ChapelLook.Tin, foot, Vector3.up, 12, new Vector2(r * .25f, 0f), new Vector2(r, r * 3f), new Vector2(r, tall), new Vector2(r, tall), new Vector2(0f, tall));
            var right = Vector3.Cross(Vector3.up, outward);
            var mouth = new List<Vector2> { new Vector2(-r * .55f, 0f), new Vector2(-r * .55f, r * .9f), new Vector2(0f, r * 1.8f), new Vector2(r * .55f, r * .9f), new Vector2(r * .55f, 0f) };
            Fill(ChapelLook.Gold, foot + Vector3.up * r * 3.1f, right, outward, mouth, r * .93f);
            Lathe(ChapelLook.Gold, foot + Vector3.up * (tall - r * 1.2f), Vector3.up, 12, new Vector2(r * 1.03f, 0f), new Vector2(r * 1.03f, r * .5f));
        }
    }
}
