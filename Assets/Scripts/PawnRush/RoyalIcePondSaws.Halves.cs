using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-25 - the strip a saw cuts goes in two. The user: "톱니 구간이 반으로 쪼개져서 그 잔여 금간 표시 처럼 나와야 하는데 지금은
    // 막 쪼개져" (the 152 panes a strip of 12-22 are gone), and of its first version, whose long plates bent as they followed the
    // cart: "반으로 갈려지지만 빙판이 물렁해 보여". Now nothing bends. The mesh IP_SawStrip.shader moves, and the cracks it draws:
    //  - Halves: the slab in two halves either side of the blade's cut, each of T.StripSegments blocks of thick ice, one over
    //    each metre of collider: a block goes when its collider does and moves as one rigid piece. Neighbours share one broken
    //    face (jagged along the top, stepped down through the ice), so shut they are one slab and open they still read as one
    //    half with cracks across it; their top edges chip off as they part (fling);
    //  - Picture: the cracks run out from the cut (the blocks' joints, branches, hairlines): how near the nearest one is, how
    //    far from the cut along it (it runs out that way), how wide it is.
    public sealed partial class RoyalIcePondSaws
    {
        const int CrackW = 256, CrackH = 1920;      // 128 to a metre
        const float CrackReach = .10f, Half = T.Strip * .5f - .02f;
        static readonly float[] Across = { 0f, .08f, .19f, .33f, .48f, .63f, .81f, Half };
        static readonly float[] Down = { 0f, -.16f, -.37f, -T.IceThick };       // a broken face's steps
        const int Rows = 7;                         // a block's top along the cut

        struct Crack { public Vector2 a, b; public float bornA, bornB, wide; }

        // where two blocks of a half meet: z by [step down, place across], and how deep each block's top edge chips there
        sealed class Joint { public readonly float[,] z = new float[Down.Length, Across.Length]; public readonly float[][] chip = { new float[Across.Length], new float[Across.Length] }; }

        sealed class Ice
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector4> tan = new List<Vector4>(), pane = new List<Vector4>(), fling = new List<Vector4>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> tri = new List<int>();

            public void Tri(int a, int b, int c)
            {
                bool turned = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a]) < 0f;
                tri.Add(a); tri.Add(turned ? c : b); tri.Add(turned ? b : c);
            }

            public void Grid(int first, int w, int h)
            {
                for (int j = 0; j + 1 < h; j++)
                    for (int i = 0; i + 1 < w; i++)
                    {
                        int a = first + j * w + i;
                        Tri(a, a + 1, a + w); Tri(a + 1, a + w + 1, a + w);
                    }
            }
        }

        static Mesh Halves(int seed, out Texture2D cracks)
        {
            var rand = new System.Random(seed);
            float R() => (float)rand.NextDouble();
            var ice = new Ice();
            var lines = new List<Crack>();
            float each = T.RailLen / T.StripSegments;
            for (int side = -1; side <= 1; side += 2)
            {
                var joints = new Joint[T.StripSegments + 1];
                for (int k = 0; k <= T.StripSegments; k++)
                {
                    var j = joints[k] = new Joint();
                    bool end = k == 0 || k == T.StripSegments;
                    // across the half at a slant with a kink in it, the two halves' not opposite each other
                    float at = each * k + (end ? 0f : (side < 0 ? .10f : -.08f) + (R() - .5f) * .14f), slant = (R() < .5f ? -1f : 1f) * (.10f + .22f * R());
                    float kink = .25f + .5f * R(), bent = (R() - .5f) * .5f;
                    for (int d = 0; d < Down.Length; d++)
                    {
                        float step = d == 0 || end ? 0f : (R() - .5f) * .10f;
                        for (int c = 0; c < Across.Length; c++)
                            j.z[d, c] = end ? at : d == 0 ? at + slant * (Across[c] - .5f) + bent * Mathf.Max(0f, Across[c] - kink) + (R() - .5f) * .075f
                                                          : j.z[0, c] + step + (R() - .5f) * .05f;
                    }
                    foreach (var chip in j.chip)
                        for (int c = 0; c < Across.Length; c++) { float q = R(); chip[c] = end ? .004f : .012f + .055f * q * q * q; }
                    if (end) continue;
                    float wide = R() < .4f ? 1f : .55f;
                    for (int c = 0; c + 1 < Across.Length; c++)
                        lines.Add(new Crack { a = new Vector2(side * Across[c], j.z[0, c]), b = new Vector2(side * Across[c + 1], j.z[0, c + 1]), bornA = Across[c], bornB = Across[c + 1], wide = wide });
                    // and what runs off a joint
                    if (R() < .7f)
                    {
                        int c = 1 + (int)(R() * (Across.Length - 2.01f));
                        Run(lines, R, new Vector2(side * Across[c], j.z[0, c]), (R() < .5f ? 1f : -1f) * (55f + 45f * R()) * Mathf.Deg2Rad, side, .2f + .5f * R(), .5f, Across[c], 1);
                    }
                }
                for (int k = 0; k < T.StripSegments; k++) Block(ice, side, (k + .5f) * each, joints[k], joints[k + 1], R);
                // the cracks out of the cut itself: many short, a few across most of the half
                for (float z = .25f + .3f * R(); z < T.RailLen - .2f; z += .24f + .42f * R())
                {
                    float far = R();
                    Run(lines, R, new Vector2(side * .004f, z), (R() - .5f) * 100f * Mathf.Deg2Rad, side, .10f + .75f * far * far, .30f + .35f * far, 0f, far > .45f ? 2 : 1);
                }
            }
            for (int k = 0; k < LumpsPerSaw; k++) Lump(ice, R, k % 2 == 0 ? -1f : 1f);

            var m = new Mesh { name = "IP saw strip halves", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(ice.v); m.SetNormals(ice.n); m.SetTangents(ice.tan); m.SetUVs(0, ice.uv); m.SetUVs(1, ice.pane); m.SetUVs(2, ice.fling); m.SetTriangles(ice.tri, 0, false);
            m.bounds = new Bounds(new Vector3(0f, -.5f, T.RailLen * .5f), new Vector3(6f, 3.4f, T.RailLen + 3f));
            m.UploadMeshData(true);
            cracks = Picture(lines);
            return m;
        }

        // One block of a half, between the joints `a` and `b`; `mid`: its collider's place on the rail, the one time all of it goes by.
        static void Block(Ice ice, int side, float mid, Joint a, Joint b, Func<float> R)
        {
            int last = Across.Length - 1, deep = Down.Length - 1;
            float seed = R();
            // `kind`: 1 the top (and the bottom), 2 the sawn face, 0 a broken one, 3 a chipped edge. `part`: what comes off there as
            // the blocks part - in from the cut (or the rail), in from the joint, down
            void Put(Vector3 p, Vector3 normal, Vector3 along, Vector2 at, float kind, Vector3 part)
            {
                ice.v.Add(p); ice.n.Add(normal); ice.uv.Add(at);
                ice.tan.Add(new Vector4(along.x, along.y, along.z, normal.y < -.5f ? -1f : 1f));
                ice.pane.Add(new Vector4(side * Half * .5f, mid, seed, kind));
                ice.fling.Add(new Vector4(side * part.x, part.y, part.z, 0f));
            }
            float ZTop(int r, int c) => Mathf.Lerp(a.z[0, c], b.z[0, c], r / (Rows - 1f));
            // the cut's edge, chewed by the teeth; the saw's own width gone off the sawn face
            const float kerf = .007f, rail = .010f;
            var chewed = new float[Rows]; var drop = new float[Rows];
            for (int r = 0; r < Rows; r++) { float k = R(); chewed[r] = kerf + .010f + .045f * k * k * k; drop[r] = .008f + .035f * R() * R(); }
            drop[0] = a.chip[0][0]; drop[Rows - 1] = b.chip[1][0];
            float PullX(int r, int c) => c == 0 ? chewed[r] : c == last ? -rail : 0f;
            Vector3 Top(int r, int c) => new Vector3(PullX(r, c), r == 0 ? a.chip[0][c] * .9f : r == Rows - 1 ? -b.chip[1][c] * .9f : 0f, 0f);

            int first = ice.v.Count;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c <= last; c++)
                    Put(new Vector3(side * Across[c], 0f, ZTop(r, c)), Vector3.up, Vector3.right, new Vector2(side * Across[c], ZTop(r, c)), 1f, Top(r, c));
            ice.Grid(first, last + 1, Rows);
            first = ice.v.Count;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c <= last; c++)
                {
                    float z = (r == 0 ? a : b).z[deep, c];
                    Put(new Vector3(side * Across[c], Down[deep], z), Vector3.down, Vector3.right, new Vector2(side * Across[c], z), 1f, new Vector3(c == 0 ? kerf : 0f, 0f, 0f));
                }
            ice.Grid(first, last + 1, 2);

            // a flat quad p q / s t, its normal from where its corners stand once the edges have come off
            void Quad(Vector3 p, Vector3 q, Vector3 s, Vector3 t, Vector3 pp, Vector3 pq, Vector3 ps, Vector3 pt, Vector3 outwards, float kind, Vector2 up, Vector2 uq, Vector2 us, Vector2 ut)
            {
                Vector3 At(Vector3 v, Vector3 part) => v + new Vector3(side * part.x, -part.z, part.y);
                Vector3 P = At(p, pp), Q = At(q, pq), S = At(s, ps), U = At(t, pt);
                var normal = (Vector3.Cross(Q - P, S - P) + Vector3.Cross(U - Q, S - Q)).normalized;
                if (Vector3.Dot(normal, outwards) < 0f) normal = -normal;
                var along = (Q - P - normal * Vector3.Dot(Q - P, normal)).normalized;
                int f = ice.v.Count;
                Put(p, normal, along, up, kind, pp); Put(q, normal, along, uq, kind, pq); Put(s, normal, along, us, kind, ps); Put(t, normal, along, ut, kind, pt);
                // (the chipped edge has no width while whole: wound by hand from where it will stand)
                bool turned = Vector3.Dot(Vector3.Cross(Q - P, S - P) + Vector3.Cross(U - Q, S - Q), normal) < 0f;
                foreach (int i in turned ? new[] { 0, 2, 1, 1, 2, 3 } : new[] { 0, 1, 2, 1, 3, 2 }) ice.tri.Add(f + i);
            }

            // the broken faces at its two joints, and their chipped edges
            for (int e = 0; e < 2; e++)
            {
                var j = e == 0 ? a : b;
                var chip = j.chip[e];
                int r = e == 0 ? 0 : Rows - 1;
                var outwards = new Vector3(0f, 0f, e == 0 ? -1f : 1f);
                Vector3 On(int d, int c) => new Vector3(side * Across[c], Down[d], j.z[d, c]);
                Vector3 Edge(int c) => new Vector3(c == 0 ? kerf : c == last ? -rail * .5f : 0f, 0f, chip[c]);
                Vector3 Side(int c) => new Vector3(c == 0 ? kerf : 0f, 0f, 0f);
                for (int c = 0; c < last; c++)
                {
                    Vector2 U(int d, int k) => new Vector2(Across[k] + mid * 3.7f, Down[d]);
                    Quad(On(0, c), On(0, c + 1), On(0, c), On(0, c + 1), Top(r, c), Top(r, c + 1), Edge(c), Edge(c + 1), outwards + Vector3.up, 3f, U(0, c), U(0, c + 1), U(0, c), U(0, c + 1));
                    for (int d = 0; d < deep; d++)
                        Quad(On(d, c), On(d, c + 1), On(d + 1, c), On(d + 1, c + 1), d == 0 ? Edge(c) : Side(c), d == 0 ? Edge(c + 1) : Side(c + 1), Side(c), Side(c + 1), outwards, 0f, U(d, c), U(d, c + 1), U(d + 1, c), U(d + 1, c + 1));
                }
            }
            // the sawn face with its chewed edge, and the outer one along the rail
            for (int r = 0; r + 1 < Rows; r++)
            {
                Vector3 C(int d, int q) => new Vector3(0f, Down[d], Mathf.Lerp(a.z[d, 0], b.z[d, 0], q / (Rows - 1f)));
                Vector3 Bit(int q) => new Vector3(kerf, 0f, drop[q]);
                Vector2 W(int d, int q) => new Vector2(C(d, q).z, Down[d]);
                var inwards = new Vector3(-side, 0f, 0f);
                var flat = new Vector3(kerf, 0f, 0f);
                Quad(C(0, r), C(0, r + 1), C(0, r), C(0, r + 1), Top(r, 0), Top(r + 1, 0), Bit(r), Bit(r + 1), inwards + Vector3.up, 3f, W(0, r), W(0, r + 1), W(0, r), W(0, r + 1));
                for (int d = 0; d < deep; d++)
                    Quad(C(d, r), C(d, r + 1), C(d + 1, r), C(d + 1, r + 1), d == 0 ? Bit(r) : flat, d == 0 ? Bit(r + 1) : flat, flat, flat, inwards, 2f, W(d, r), W(d, r + 1), W(d + 1, r), W(d + 1, r + 1));
            }
            Vector3 O(int d, Joint j) => new Vector3(side * Half, Down[d], j.z[d, last]);
            for (int d = 0; d < deep; d++)
                Quad(O(d, a), O(d, b), O(d + 1, a), O(d + 1, b), new Vector3(d == 0 ? -rail : 0f, 0f, 0f), new Vector3(d == 0 ? -rail : 0f, 0f, 0f), Vector3.zero, Vector3.zero, new Vector3(side, 0f, 0f), 0f,
                     new Vector2(O(d, a).z, Down[d]), new Vector2(O(d, b).z, Down[d]), new Vector2(O(d + 1, a).z, Down[d + 1]), new Vector2(O(d + 1, b).z, Down[d + 1]));
        }

        // What is left over of the cut: small lumps, most from the cut's edge, one in four far enough to lie on the ice.
        static void Lump(Ice ice, Func<float> R, float side)
        {
            float x = side * (.01f + .12f * R() * R()), size = .010f + .040f * Mathf.Pow(R(), 3f);
            var mid = new Vector2(x, Mathf.Lerp(.15f, T.RailLen - .15f, R()));
            var poly = new List<Vector2>();
            int corners = 4 + (int)(R() * 2.99f);
            float turn = R() * 6.28f, longer = 1.2f + 1.3f * R();
            for (int q = 0; q < corners; q++)
            {
                float a = turn + (q + .5f * R()) * 2f * Mathf.PI / corners, far = size * (.7f + .5f * R());
                poly.Add(mid + new Vector2(Mathf.Cos(a) * far, Mathf.Sin(a) * far * longer));
            }
            float slow = Mathf.Lerp(1f, .62f, size / .05f), thick = size * (.7f + .8f * R());
            float over = R() < .25f ? 2.1f + 1.6f * R() : .2f + 1.1f * R() * R();
            var thrown = new Vector4(side * over * Mathf.Lerp(1f, slow, .5f), (1.2f + 1.8f * R()) * slow, (R() - .5f) * 1.6f * slow, 1f);
            Prism(ice, poly, -.05f + thick * .5f, thick, R(), thrown);
        }

        // a prism: its top at `top`, `thick` deep (12-22)
        static void Prism(Ice ice, List<Vector2> poly, float top, float thick, float seed, Vector4 thrown)
        {
            float low = top - thick;
            var mid = Vector2.zero;
            foreach (var p in poly) mid += p;
            mid /= poly.Count;
            int Put(Vector3 p, Vector3 normal, Vector4 t, Vector2 at, float inside)
            {
                ice.v.Add(p); ice.n.Add(normal); ice.tan.Add(t); ice.uv.Add(at); ice.pane.Add(new Vector4(mid.x, mid.y, seed, inside)); ice.fling.Add(thrown);
                return ice.v.Count - 1;
            }
            for (int h = 0; h < 2; h++)
            {
                float y = h == 0 ? top : low;
                var up = h == 0 ? Vector3.up : Vector3.down;
                var t = new Vector4(1f, 0f, 0f, h == 0 ? 1f : -1f);
                int c = Put(new Vector3(mid.x, y, mid.y), up, t, mid, 1f), first = ice.v.Count;
                foreach (var p in poly) Put(new Vector3(p.x, y, p.y), up, t, p, 0f);
                for (int i = 0; i < poly.Count; i++) ice.Tri(c, first + i, first + (i + 1) % poly.Count);
            }
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Count], e = q - p;
                float len = e.magnitude;
                if (len < 1e-4f) continue;
                e /= len;
                var normal = new Vector3(e.y, 0f, -e.x);
                var t = new Vector4(e.x, 0f, e.y, 1f);
                int first = Put(new Vector3(p.x, top, p.y), normal, t, new Vector2(0f, 0f), .5f);
                Put(new Vector3(q.x, top, q.y), normal, t, new Vector2(len, 0f), .5f);
                Put(new Vector3(p.x, low, p.y), normal, t, new Vector2(0f, -thick), .5f);
                Put(new Vector3(q.x, low, q.y), normal, t, new Vector2(len, -thick), .5f);
                ice.Grid(first, 2, 2);
            }
        }

        // A crack from `at` on: `dir` off straight out from the cut (0), wandering, narrowing, forking `forks` times deep.
        static void Run(List<Crack> lines, Func<float> R, Vector2 at, float dir, int side, float length, float wide, float born, int forks)
        {
            float gone = 0f, bend = (R() - .5f) * .5f;
            while (gone < length)
            {
                float step = .05f + .09f * R();
                dir += bend * .35f + (R() - .5f) * .95f;
                var to = at + new Vector2(side * Mathf.Cos(dir), Mathf.Sin(dir)) * step;
                if (to.x * side < .003f || to.x * side > Half || to.y < .02f || to.y > T.RailLen - .02f) return;
                float k = 1f - .75f * gone / length;
                lines.Add(new Crack { a = at, b = to, bornA = born + gone, bornB = born + gone + step, wide = wide * k });
                gone += step; at = to;
                if (forks > 0 && R() < .34f)
                    Run(lines, R, at, dir + (R() < .5f ? -1f : 1f) * (.55f + .5f * R()), side, (length - gone) * (.35f + .4f * R()), wide * k * .7f, born + gone, forks - 1);
            }
        }

        // r how near the nearest crack is (1 on it, 0 CrackReach off), g how far along from the cut it starts there (0 - 2 m),
        // b how wide it is
        static Texture2D Picture(List<Crack> lines)
        {
            const float per = CrackH / T.RailLen, reach = CrackReach * per;
            var near = new float[CrackW * CrackH];
            var px = new Color32[CrackW * CrackH];
            foreach (var l in lines)
            {
                Vector2 a = new Vector2(l.a.x * per + CrackW * .5f, l.a.y * per), b = new Vector2(l.b.x * per + CrackW * .5f, l.b.y * per), d = b - a;
                float len2 = Mathf.Max(d.sqrMagnitude, 1e-6f);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - reach)), x1 = Mathf.Min(CrackW - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + reach));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - reach)), y1 = Mathf.Min(CrackH - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + reach));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float ex = x + .5f - a.x, ey = y + .5f - a.y, k = Mathf.Clamp01((ex * d.x + ey * d.y) / len2);
                        ex -= d.x * k; ey -= d.y * k;
                        float close = 1f - Mathf.Sqrt(ex * ex + ey * ey) / reach, counts = close * (.8f + .2f * l.wide);      // a wide one counts as nearer than a hairline beside it
                        int i = y * CrackW + x;
                        if (close <= 0f || counts <= near[i]) continue;
                        near[i] = counts;
                        px[i] = new Color32((byte)(close * 255f), (byte)(Mathf.Clamp01(Mathf.Lerp(l.bornA, l.bornB, k) * .5f) * 255f), (byte)(Mathf.Clamp01(l.wide) * 255f), 255);
                    }
            }
            var t = new Texture2D(CrackW, CrackH, TextureFormat.RGBA32, true, true) { name = "IP saw strip cracks", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
