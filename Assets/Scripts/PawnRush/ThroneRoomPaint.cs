using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The simple shapes ThroneRoomSection's halls are made of - boxes, square stairs, round columns, chequered floors - drawn
    // in hall E's own materials (ThroneHallSection.Look), one mesh a material. Hall E's models carry their soft light in their
    // vertices (th_bake.py: a channel each for the sun's bounce, the great window's glow, the skylight, the side windows' sky
    // and the lamps, ThroneHallBaked.shader); these fill the same channels by rule (Lit): what hall E's floor, columns and
    // stair carry as far from the window and turned the same way, going out down the drop. Pictures only, no collider.
    sealed class ThroneRoomPaint
    {
        public enum Kind { Stone, Light, Dark, Cloth, Gold, Blue }

        /// <summary>The faces of a box; for a floor its open edges.</summary>
        public const int W = 1, E = 2, S = 4, N = 8, Up = 16, Down = 32, Round = W | E | S | N, All = Round | Up | Down;

        public static readonly Color Cream = new Color(.93f, .89f, .82f), Pale = new Color(.90f, .85f, .76f), Brown = new Color(.62f, .50f, .40f),
                                     Step = new Color(.90f, .86f, .79f), Riser = new Color(.80f, .75f, .68f), Block = new Color(.83f, .78f, .70f),
                                     Abyss = new Color(.42f, .36f, .46f), Red = new Color(.66f, .15f, .165f), Brass = new Color(.83f, .73f, .55f),
                                     Sky = new Color(.20f, .42f, .86f), Rest = new Color(.72f, .64f, .56f);

        static readonly string[] Materials = { "MAT_Stone", "MAT_MarbleA", "MAT_MarbleB", "MAT_Carpet", "MAT_Gold", "MAT_WhitePiece" };

        sealed class Part
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Color32> Tones = new List<Color32>();
            public readonly List<Vector2> Zero = new List<Vector2>(), L1 = new List<Vector2>(), L2 = new List<Vector2>(), L3 = new List<Vector2>(), L4 = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
        }

        readonly Part[] parts = new Part[Materials.Length];
        readonly float far;     // the end wall with the great window

        public ThroneRoomPaint(float far) { this.far = far; }

        // ------------------------------------------------------------------ the light by rule

        void Add(Part part, Vector3 p, Vector3 n, Color tone, float shade)
        {
            float along = Mathf.Clamp01(p.z / far), deep = p.y < 0f ? Mathf.Exp(p.y / 2.4f) : 1f;
            var way = new Vector3(0f, 13f, far) - p;
            float d = Mathf.Max(way.magnitude, 5f), open = 110f / (d * d + 110f), facing = Mathf.Max(0f, Vector3.Dot(n, way) / d);
            float up = Mathf.Max(0f, n.y), under = Mathf.Max(0f, -n.y), toward = Mathf.Max(0f, n.z), away = Mathf.Max(0f, -n.z), side = Mathf.Abs(n.x);
            float glow = open * facing * (1f + .8f * toward) + .05f * (up + side) * (1f - .5f * along) + .012f;
            float top = Mathf.Lerp(.12f, .38f, along) * up + Mathf.Lerp(.16f, .62f, along) * toward + Mathf.Lerp(.03f, .09f, along) * away
                        + Mathf.Lerp(.07f, .32f, along) * side + .02f * under;
            float sky = Mathf.Lerp(.085f, .03f, along) * up + .045f * side + .03f * (toward + away);
            float lamp = .05f * (up + side) + .03f * (toward + away);
            float k = shade * deep, bounce = k * (.4f + .6f * up);
            part.Points.Add(p);
            part.Normals.Add(n);
            part.Tones.Add(new Color(tone.r, tone.g, tone.b, k));
            part.Zero.Add(Vector2.zero);
            part.L1.Add(new Vector2(.02f, .014f) * bounce);
            part.L2.Add(new Vector2(.007f * bounce, glow * k));
            part.L3.Add(new Vector2(top * k, sky * k));
            part.L4.Add(new Vector2(lamp * k, 1f));
        }

        // ------------------------------------------------------------------ shapes

        /// <summary>A flat four-cornered piece, its corners clockwise as seen from the front, cut into cells so that the light
        /// changes over it; sa .. sd: how open each corner is (a joint or an inner edge is darker).</summary>
        public void Quad(Kind kind, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tone, float cell = 2f, float sa = 1f, float sb = 1f, float sc = 1f, float sd = 1f)
        {
            var normal = Vector3.Cross(b - a, c - a).normalized;
            int nu = Cells(Mathf.Max((b - a).magnitude, (c - d).magnitude), cell), nv = Cells(Mathf.Max((d - a).magnitude, (c - b).magnitude), cell);
            var part = parts[(int)kind] ?? (parts[(int)kind] = new Part());
            int first = part.Points.Count;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv;
                    Add(part, Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v), normal, tone, Mathf.Lerp(Mathf.Lerp(sa, sb, u), Mathf.Lerp(sd, sc, u), v));
                }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int k = first + j * (nu + 1) + i;
                    part.Triangles.Add(k); part.Triangles.Add(k + 1); part.Triangles.Add(k + nu + 2);
                    part.Triangles.Add(k); part.Triangles.Add(k + nu + 2); part.Triangles.Add(k + nu + 1);
                }
        }

        static int Cells(float metres, float cell) => Mathf.Clamp(Mathf.CeilToInt(metres / cell - .01f), 1, 40);

        public void Flat(Kind kind, float x0, float x1, float z0, float z1, float y, Color tone, float cell = 2f) =>
            Quad(kind, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), tone, cell);

        /// <summary>A box's faces; low: how open its sides are at the bottom.</summary>
        public void Box(Kind kind, Vector3 min, Vector3 max, Color tone, int faces = All, float low = 1f, float cell = 2f)
        {
            float x0 = min.x, y0 = min.y, z0 = min.z, x1 = max.x, y1 = max.y, z1 = max.z;
            if ((faces & Up) != 0) Flat(kind, x0, x1, z0, z1, y1, tone, cell);
            if ((faces & Down) != 0) Quad(kind, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), tone, cell, low, low, low, low);
            if ((faces & S) != 0) Quad(kind, new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), tone, cell, low, 1f, 1f, low);
            if ((faces & N) != 0) Quad(kind, new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), tone, cell, low, 1f, 1f, low);
            if ((faces & W) != 0) Quad(kind, new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), tone, cell, low, 1f, 1f, low);
            if ((faces & E) != 0) Quad(kind, new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), tone, cell, low, 1f, 1f, low);
        }

        /// <summary>A chequered floor with a cream curb and a side `thick` deep along its open edges.</summary>
        public void Deck(float x0, float x1, float z0, float z1, float y, int open, float thick = 1f, float tile = 1f)
        {
            const float curb = .22f;
            float a0 = x0 + ((open & W) != 0 ? curb : 0f), a1 = x1 - ((open & E) != 0 ? curb : 0f);
            float c0 = z0 + ((open & S) != 0 ? curb : 0f), c1 = z1 - ((open & N) != 0 ? curb : 0f);
            int nx = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / tile)), nz = Mathf.Max(1, Mathf.RoundToInt((c1 - c0) / tile));
            float w = (a1 - a0) / nx, l = (c1 - c0) / nz;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    bool pale = (i + j) % 2 == 0;
                    Flat(pale ? Kind.Light : Kind.Dark, a0 + i * w, a0 + (i + 1) * w, c0 + j * l, c0 + (j + 1) * l, y, pale ? Pale : Brown);
                }
            if ((open & W) != 0) Flat(Kind.Light, x0, a0, z0, z1, y, Cream);
            if ((open & E) != 0) Flat(Kind.Light, a1, x1, z0, z1, y, Cream);
            if ((open & S) != 0) Flat(Kind.Light, a0, a1, z0, c0, y, Cream);
            if ((open & N) != 0) Flat(Kind.Light, a0, a1, c1, z1, y, Cream);
            if (thick > 0f) Box(Kind.Stone, new Vector3(x0, y - thick, z0), new Vector3(x1, y, z1), Block, (open & Round) | Down, .55f);
        }

        /// <summary>Red carpet with a brass edge; pieces laid over one another join.</summary>
        public void Carpet(float x0, float x1, float z0, float z1, float y)
        {
            Flat(Kind.Gold, x0 - .1f, x1 + .1f, z0, z1, y + .008f, Brass);
            Flat(Kind.Cloth, x0, x1, z0, z1, y + .016f, Red);
        }

        static readonly Vector3[] Out = { Vector3.back, Vector3.left, Vector3.forward, Vector3.right };

        // The side `s` of a square round `middle`: left and right as seen from outside.
        static void Corner(Vector3 middle, int s, float half, float y, out Vector3 left, out Vector3 right)
        {
            Vector3 o = Out[s], r = Vector3.Cross(o, Vector3.up);
            left = new Vector3(middle.x, y, middle.z) + (o - r) * half;
            right = new Vector3(middle.x, y, middle.z) + (o + r) * half;
        }

        /// <summary>A square band round `middle`, `outer` to `inner` from it, at y (inner: how open its inner edge is).</summary>
        public void Band(Kind kind, Vector3 middle, float outer, float inner, float y, Color tone, float shade = 1f, float cell = 2f)
        {
            for (int s = 0; s < 4; s++)
            {
                Corner(middle, s, outer, y, out var a, out var d);
                Corner(middle, s, inner, y, out var b, out var c);
                Quad(kind, a, b, c, d, tone, cell, 1f, shade, shade, 1f);
            }
        }

        /// <summary>The four faces of a square block `half` round `middle`.</summary>
        public void Faces(Kind kind, Vector3 middle, float half, float y0, float y1, Color tone, float low = 1f, float cell = 2f)
        {
            for (int s = 0; s < 4; s++)
            {
                Corner(middle, s, half, y0, out var a, out var d);
                Corner(middle, s, half, y1, out var b, out var c);
                Quad(kind, a, b, c, d, tone, cell, low, 1f, 1f, low);
            }
        }

        /// <summary>Square steps on all four sides, `half` from the lowest up, and the carpet up the way in.</summary>
        public void Steps(Vector3 middle, float[] half, float rise, float y0, float carpet)
        {
            for (int i = 0; i < half.Length; i++)
            {
                float y = y0 + i * rise, next = y + rise, inner = i + 1 < half.Length ? half[i + 1] : 0f;
                bool wide = half[i] - inner > 1f && inner > 0f;
                Faces(Kind.Stone, middle, half[i], y, next, Riser, .6f);
                if (inner > 0f) Band(Kind.Stone, middle, half[i], inner, next, wide ? Rest : Step, .6f, wide ? 1.4f : 2f);
                if (carpet <= 0f) continue;
                float z = middle.z - half[i];
                foreach (var (w, kind, tone, off) in new[] { (carpet * .5f + .1f, Kind.Gold, Brass, .008f), (carpet * .5f, Kind.Cloth, Red, .016f) })
                {
                    Quad(kind, new Vector3(-w, y, z - off), new Vector3(-w, next + off, z - off), new Vector3(w, next + off, z - off), new Vector3(w, y, z - off), tone, 2f, .6f, 1f, 1f, .6f);
                    if (inner > 0f) Flat(kind, -w, w, z - off, middle.z - inner - off, next + off, tone);
                }
            }
        }

        /// <summary>A round shaft or band; cap: its upper end shows.</summary>
        public void Cylinder(Kind kind, Vector3 foot, float radius, float height, Color tone, bool cap = false, float low = 1f, float high = 1f)
        {
            const int sides = 18;
            int rows = Cells(height, 3f);
            var part = parts[(int)kind] ?? (parts[(int)kind] = new Part());
            int first = part.Points.Count;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * 2f * Mathf.PI / sides, v = j / (float)rows;
                    var n = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    Add(part, foot + n * radius + Vector3.up * (height * v), n, tone, Mathf.Lerp(low, high, v));
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < sides; i++)
                {
                    int k = first + j * (sides + 1) + i, over = k + sides + 1;
                    part.Triangles.Add(k + 1); part.Triangles.Add(over + 1); part.Triangles.Add(over);
                    part.Triangles.Add(k + 1); part.Triangles.Add(over); part.Triangles.Add(k);
                }
            if (cap) Disc(kind, foot + Vector3.up * height, 0f, radius, tone);
        }

        /// <summary>A flat ring (or disc) facing up.</summary>
        public void Disc(Kind kind, Vector3 at, float inner, float outer, Color tone)
        {
            const int sides = 28;
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides, c = (i + 1) * 2f * Mathf.PI / sides;
                Vector3 p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), q = new Vector3(Mathf.Sin(c), 0f, Mathf.Cos(c));
                Quad(kind, at + p * outer, at + q * outer, at + q * inner, at + p * inner, tone);
            }
        }

        /// <summary>Cloth seen from both sides, its corners clockwise from the front.</summary>
        public void Sheet(Kind kind, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tone)
        {
            var back = Vector3.Cross(b - a, c - a).normalized * -.02f;
            Quad(kind, a, b, c, d, tone, 1.5f);
            Quad(kind, a + back, d + back, c + back, b + back, tone, 1.5f);
        }

        // ------------------------------------------------------------------ into the hall

        /// <summary>One mesh a material under `root`. baked: hall E's shader runs here (else its plain materials).</summary>
        public void Lay(Transform root, bool baked)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part == null) continue;
                var mesh = new Mesh { name = "Throne room " + (Kind)i };
                if (part.Points.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(part.Points);
                mesh.SetNormals(part.Normals);
                mesh.SetColors(part.Tones);
                mesh.SetUVs(0, part.Zero);
                mesh.SetUVs(1, part.L1);
                mesh.SetUVs(2, part.L2);
                mesh.SetUVs(3, part.L3);
                mesh.SetUVs(4, part.L4);
                mesh.SetTriangles(part.Triangles, 0);
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = ThroneHallSection.Look(Materials[i], baked);
                r.shadowCastingMode = (Kind)i <= Kind.Dark ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (baked) r.lightProbeUsage = LightProbeUsage.Off;
                go.AddComponent<OwnedMesh>().Mesh = mesh;
            }
        }

        // The mesh goes with the hall.
        sealed class OwnedMesh : MonoBehaviour
        {
            public Mesh Mesh;
            void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
        }
    }
}
