using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The footprints in the practice yard, as this screen draws them (R1159 ③, YardSnow.Steps.cs; user 12-25: "눈을 걷는 거나 발자국이
    /// 나는 거나"). A cell of the snow's sheet is as wide as a whole foot, so there a step only leaves a soft dent (YardSnowSheet);
    /// the print in it is a small shape of its own: a blue hollow as large as the sole, a rough rim thrown up round it, lit as the
    /// snow it lies in, and ahead of the toes of whoever ran the place where they left the snow, dragging. One that comes out of
    /// the snow leaves white ones on the floor for a while: what it carried on its soles.
    ///   All of them are one mesh, one draw call. There is room for so many, and the newest takes the oldest's place; only a print
    ///   that is new, and a few of the others in turn, are worked out again: the snow falls into them, and the sheet they lie on
    ///   rises and sinks.
    /// </summary>
    sealed class YardSnowPrints
    {
        public const int Most = 420;
        /// <summary>How long a white one is there (s), and at the end melts.</summary>
        const float WhiteLasts = 16f, WhiteMelts = 5f;
        /// <summary>The rim's height, how far outside the hollow it stands and runs out, and how far within it the hollow is flat (m);
        /// how much larger than the sole the hollow is, and the white one it leaves on the floor.</summary>
        const float Rim = 0.017f, RimOut = 0.011f, SkirtOut = 0.05f, FloorIn = 0.014f, Wider = 1.12f, Squeezed = 1.15f;
        /// <summary>So much over the sheet, and one over the other where two overlap (m).</summary>
        const float Over = 0.004f, EachOver = 0.0005f;
        /// <summary>How often the older ones are looked at (s), and how many of them each time.</summary>
        const float Every = 0.07f;
        const int AtOnce = 28, Layers = 12;

        const int Round = 14, Rings = 4, Each = Round * Rings + 1, Corners = Round * (6 * (Rings - 1) + 3);
        const MeshUpdateFlags Quietly = MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        [StructLayout(LayoutKind.Sequential)]
        struct Point { public Vector3 at, normal; public Vector2 look; }

        struct Print
        {
            public bool there, white;
            public Vector3 at;             // the middle of the sole; its height only for a white one
            public Vector2 way;            // to the toes (x, z)
            public float wide, far;        // half of the sole
            public float born, much;       // much: how deep it went in, or how much of it there is (white), 0 .. 1
            public float drag;             // how far ahead of the sole the toes left the snow (m)
            public int seed;
        }

        readonly Print[] prints = new Print[Most];
        readonly Point[] points = new Point[Most * Each];
        readonly Mesh mesh;
        readonly MeshRenderer draw;
        readonly Func<float, float, float> top;
        readonly Func<float, float, Vector3> light;
        static readonly Vector2[] round = Circle();
        int next, serial, turn;
        float lookAt;

        public Mesh Mesh => mesh;
        /// <summary>How many there are now, and how many were made in all (for the check).</summary>
        public int Count { get; private set; }
        public int Whites { get; private set; }
        public int Made { get; private set; }
        public int WhitesMade { get; private set; }

        /// <param name="top">How high the snow lies over the floor at a point (x, z) now, as it is drawn.</param>
        /// <param name="light">Which way it faces there, as it is lit.</param>
        public YardSnowPrints(Transform parent, Material look, Func<float, float, float> top, Func<float, float, Vector3> light)
        {
            this.top = top;
            this.light = light;
            mesh = new Mesh { name = "Yard footprints" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(points.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
                                       new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            var corners = new ushort[Most * Corners];
            int c = 0;
            for (int p = 0; p < Most; p++)
            {
                int first = p * Each;
                for (int r = 0; r < Rings - 1; r++)
                    for (int i = 0; i < Round; i++)
                    {
                        int a = first + r * Round + i, b = first + r * Round + (i + 1) % Round, d = a + Round, e = b + Round;
                        corners[c++] = (ushort)a; corners[c++] = (ushort)b; corners[c++] = (ushort)e;
                        corners[c++] = (ushort)a; corners[c++] = (ushort)e; corners[c++] = (ushort)d;
                    }
                for (int i = 0; i < Round; i++)
                {
                    corners[c++] = (ushort)(first + (Rings - 1) * Round + i);
                    corners[c++] = (ushort)(first + (Rings - 1) * Round + (i + 1) % Round);
                    corners[c++] = (ushort)(first + Rings * Round);
                }
            }
            mesh.SetIndexBufferParams(corners.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(corners, 0, 0, corners.Length, Quietly);
            mesh.subMeshCount = 1;
            // One box for all there will ever be: nothing is measured again.
            var box = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(120f, 6f, 120f));
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, corners.Length) { bounds = box, vertexCount = points.Length }, Quietly);
            mesh.bounds = box;
            mesh.SetVertexBufferData(points, 0, 0, points.Length, 0, Quietly);
            draw = ChessFight.Game.LastSceneArt.Part(parent, "Footprints", mesh, look, Vector3.zero, null, null, false).GetComponent<MeshRenderer>();
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.enabled = false;
        }

        // The sole's outline, clockwise from above: rounder at the toes than at the heel.
        static Vector2[] Circle()
        {
            var all = new Vector2[Round];
            for (int i = 0; i < Round; i++)
            {
                float a = 2f * Mathf.PI * i / Round, toe = Mathf.Cos(a);
                all[i] = new Vector2(Mathf.Sin(a) * (1f + 0.12f * toe), toe);
            }
            return all;
        }

        /// <summary>A foot has come down in the snow: the middle of its sole, which way its toes point, half its width and half its
        /// length (m), how deep it went (0 .. 1), and how far the toes drag as it leaves (m).</summary>
        public void Add(Vector3 at, Vector3 way, float wide, float far, float deep, float now, float drag = 0f)
        {
            // Whoever steps into a print has made it over.
            Smudge(at, Mathf.Min(wide, far) * 0.9f, now, true);
            Put(new Print { at = at, way = Way(way), wide = wide * Wider, far = far * Wider, much = deep, born = now, drag = drag });
            Made++;
        }

        /// <summary>A sole with snow on it comes down on the floor.</summary>
        public void AddWhite(Vector3 at, Vector3 way, float wide, float far, float much, float now)
        {
            Put(new Print { white = true, at = at, way = Way(way), wide = wide * Squeezed, far = far * Squeezed, much = much, born = now });
            WhitesMade++;
        }

        static Vector2 Way(Vector3 way)
        {
            var flat = new Vector2(way.x, way.z);
            return flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector2.up;
        }

        void Put(Print print)
        {
            print.there = true;
            print.seed = ++serial;
            Gone(next);
            prints[next] = print;
            Count++;
            if (print.white) Whites++;
            Shape(next, print.born);
            Send(next, 1);
            next = (next + 1) % Most;
            if (!draw.enabled) draw.enabled = true;
        }

        void Gone(int n)
        {
            if (!prints[n].there) return;
            prints[n].there = false;
            Count--;
            if (prints[n].white) Whites--;
        }

        /// <summary>Something has gone over this place, or lies there (a body, a big ball): no print is left within this of it (m).
        /// Those that lie round it follow the snow at once.</summary>
        public void Smudge(Vector3 at, float radius, float now, bool step = false)
        {
            if (Count == 0) return;
            float near = radius + 0.3f;
            for (int n = 0; n < Most; n++)
            {
                if (!prints[n].there || (step && prints[n].white)) continue;
                float x = prints[n].at.x - at.x, z = prints[n].at.z - at.z, off = x * x + z * z;
                if (off > near * near) continue;
                if (off < radius * radius) Gone(n);
                Shape(n, now);
                Send(n, 1);
            }
        }

        /// <summary>All of them away, without a trace.</summary>
        public void Clear()
        {
            for (int n = 0; n < Most; n++) { Gone(n); Shape(n, 0f); }
            Send(0, Most);
            draw.enabled = false;
        }

        /// <summary>For the check: how far from the snow's top, as it is drawn, the flat of any hollow lies (m).</summary>
        public float Off()
        {
            float most = 0f;
            for (int n = 0; n < Most; n++)
            {
                if (!prints[n].there || prints[n].white) continue;
                for (int i = 3 * Round; i < Each; i++)
                {
                    var at = points[n * Each + i].at;
                    most = Mathf.Max(most, Mathf.Abs(at.y - top(at.x, at.z)));
                }
            }
            return most;
        }

        /// <summary>Every frame: some of them in their turn.</summary>
        public void Step(float now)
        {
            if (!draw.enabled || now < lookAt) return;
            lookAt = now + Every;
            if (Count == 0) { draw.enabled = false; return; }
            int from = turn, to = Mathf.Min(Most, turn + AtOnce);
            for (int n = from; n < to; n++)
            {
                if (prints[n].there && now - prints[n].born > (prints[n].white ? WhiteLasts : YardSnowSheet.FillsIn)) Gone(n);
                Shape(n, now);
            }
            Send(from, to - from);
            turn = to >= Most ? 0 : to;
        }

        void Send(int first, int many) => mesh.SetVertexBufferData(points, first * Each, first * Each, many * Each, 0, Quietly);

        void Shape(int n, float now)
        {
            int first = n * Each;
            ref var p = ref prints[n];
            if (!p.there)
            {
                if (points[first].at.y < -50f) return;
                for (int i = 0; i < Each; i++) points[first + i].at = new Vector3(0f, -100f, 0f);
                return;
            }
            float over = Over + EachOver * (p.seed % Layers), age = Mathf.Max(0f, now - p.born);
            if (p.white) White(ref p, first, over, age); else Hollow(ref p, first, over, age);
        }

        // The rim, and the hollow within it: from outside in, its foot (lit as the snow round it: no edge shows), its crest, its
        // inner side and the edge of the flat of it.
        void Hollow(ref Print p, int first, float over, float age)
        {
            float left = Mathf.Clamp01(1f - age / YardSnowSheet.FillsIn), rim = Rim * (0.55f + 0.45f * p.much) * Mathf.Sqrt(left), shade = Mathf.Lerp(0.55f, 1f, p.much) * Mathf.SmoothStep(0f, 1f, left * 1.6f);
            float grain = (p.seed * 0.37f) % 1f, own = p.seed % 199;
            for (int i = 0; i < Round; i++)
            {
                Vector2 o = round[i], outward = new Vector2(o.x / Mathf.Max(0.01f, p.wide), o.y / Mathf.Max(0.01f, p.far)).normalized;
                float a = Mathf.PerlinNoise(o.x * 1.3f + own * 0.71f + 20f, o.y * 1.3f + 7f), b = Mathf.PerlinNoise(o.x * 2.6f + own * 1.37f + 40f, o.y * 2.6f + 17f);
                // Highest where it was pushed: ahead of the toes, and behind the heel.
                float uneven = 0.5f + 0.6f * a + 0.5f * b, high = Mathf.Clamp(0.3f + (o.y > 0f ? 0.5f : -0.3f) * o.y + 1.3f * (b - 0.45f) + 0.5f * (a - 0.5f), 0.08f, 1.3f);
                float drag = o.y > 0f ? p.drag * o.y * o.y * o.y : 0f;
                Ring(ref p, first + i, o, outward, SkirtOut * uneven * (0.8f + 0.5f * high), drag * 1.1f, -0.002f, 0f, 0f, grain);
                Ring(ref p, first + Round + i, o, outward, RimOut * uneven, drag, over + rim * high, shade * 0.08f, 0.22f, grain);
                Ring(ref p, first + 2 * Round + i, o, outward, -0.004f, drag * 0.85f, over + rim * high * 0.35f, shade * (drag < 0.01f ? 0.62f : 0.5f), -1.3f, grain);
                Ring(ref p, first + 3 * Round + i, o, outward, -FloorIn, 0f, over * 0.8f, shade, -0.3f, grain);
            }
            Ring(ref p, first + Rings * Round, Vector2.zero, Vector2.zero, 0f, 0f, over * 0.8f, shade * 0.9f, 0f, grain);
        }

        // A thin cake of snow, thickest in its middle, that melts from its edge.
        void White(ref Print p, int first, float over, float age)
        {
            float left = Mathf.Clamp01((WhiteLasts - age) / WhiteMelts), size = p.much * Mathf.Sqrt(left), thick = 0.011f * p.much * Mathf.Lerp(0.3f, 1f, left);
            float grain = (p.seed * 0.37f) % 1f, own = p.seed % 199, ragged = 0.5f + 0.5f * (1f - size);
            Vector2 half = new Vector2(p.wide, p.far);
            for (int i = 0; i < Round; i++)
            {
                Vector2 o = round[i];
                float torn = 0.35f + 0.7f * Mathf.PerlinNoise(o.x * 2.1f + own * 0.53f, o.y * 2.1f + 3f) + 0.55f * Mathf.PerlinNoise(o.x * 4.2f + own * 1.9f + 60f, o.y * 4.2f + 33f);
                float uneven = Mathf.Clamp(Mathf.Lerp(1f, torn, ragged), 0.25f, 1.2f);
                for (int r = 0; r < Rings; r++)
                {
                    float share = (r == 0 ? 1f : r == 1 ? 0.9f : r == 2 ? 0.62f : 0.3f) * (left > 0f ? 0.35f + 0.65f * size : 0f) * uneven;
                    Vector2 flat = Turned(p.way, new Vector2(o.x * half.x, o.y * half.y) * share), lean = Turned(p.way, o) * (r == 0 ? 0.9f : 0.3f);
                    ref var q = ref points[first + r * Round + i];
                    q.at = new Vector3(p.at.x + flat.x, p.at.y + (r == 0 ? 0.0005f : over * 0.5f + thick * (r == 1 ? 0.7f : 1f)), p.at.z + flat.y);
                    q.normal = new Vector3(lean.x, 1f, lean.y).normalized;
                    q.look = new Vector2(0f, grain + 0.4f * share);
                }
            }
            ref var mid = ref points[first + Rings * Round];
            mid.at = new Vector3(p.at.x, p.at.y + over * 0.5f + thick, p.at.z);
            mid.normal = Vector3.up;
            mid.look = new Vector2(0f, grain);
        }

        // A point of a print in the snow: on the hollow's outline, so far outside it and so far on ahead, so high over the snow
        // there; and how far out of the snow's own slope it leans, outwards.
        void Ring(ref Print p, int k, Vector2 o, Vector2 outward, float off, float ahead, float over, float tone, float lean, float grain)
        {
            Vector2 local = new Vector2(o.x * p.wide, o.y * p.far + ahead) + outward * off, flat = Turned(p.way, local), side = Turned(p.way, outward) * lean;
            float x = p.at.x + flat.x, z = p.at.z + flat.y;
            Vector3 lit = light(x, z);
            ref var q = ref points[k];
            q.at = new Vector3(x, top(x, z) + over, z);
            q.normal = new Vector3(lit.x + side.x, lit.y, lit.z + side.y).normalized;
            q.look = new Vector2(0.02f + 0.96f * tone, grain + (local.x + local.y) * 2f);
        }

        // From the sole's own frame (x to its right, y to its toes) onto the map.
        static Vector2 Turned(Vector2 way, Vector2 local) => new Vector2(way.y * local.x + way.x * local.y, -way.x * local.x + way.y * local.y);

        /// <summary>From the snow's white (left) to the blue of a hollow in it (right), a little grainy.</summary>
        public static Texture2D Tones()
        {
            const int n = 64;
            var white = new Color(0.965f, 0.965f, 0.965f);
            var hollow = new Color(0.56f, 0.64f, 0.8f);
            var px = new Color32[n * n];
            var dice = new System.Random(3);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) px[y * n + x] = Color.Lerp(white, hollow, x / (n - 1f)) * (0.97f + 0.04f * (float)dice.NextDouble());
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Yard footprint", wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }
    }
}
