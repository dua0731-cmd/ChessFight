using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The emotes' effects: small flat-colour meshes (stars, dust, tears, confetti, tiles, cracks) on
    /// ChessFight/EmoteFx, moved from their age alone, so a capture at a given time always looks the same.
    /// No colliders, no shadows: decoration only (EMOTE_SCRIPTS rule).
    /// </summary>
    public sealed class PawnEmoteFx : IDisposable
    {
        public enum Shape { Star, Spark, Ring, Quad, Disc, Ball, Cube, Note, Bang, Heart }

        public sealed class Bit
        {
            public Transform t;
            public Renderer[] renderers;
            public float born, life, size0, size1, drag, gravity, spin, roll, fadeFrom = 0.6f, popIn = 0.08f;
            public Vector3 from, velocity, stretch = Vector3.one;
            public Quaternion facing = Quaternion.identity;
            public bool billboard, alongVelocity, additive;
            public float floor = float.NegativeInfinity;
            public Color color = Color.white;
            /// <summary>Extra motion: (bit, age) moves or reshapes it after the default motion.</summary>
            public Action<Bit, float> update;
        }

        readonly List<Bit> bits = new List<Bit>();
        readonly Transform holder;
        readonly System.Random random;
        Material alpha, glow;
        MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Rim = Shader.PropertyToID("_Rim");
        static readonly Dictionary<Shape, Mesh> meshes = new Dictionary<Shape, Mesh>();

        public float FlashScale = 1f;
        public int Count => bits.Count;

        public PawnEmoteFx(Transform parent, int seed)
        {
            holder = new GameObject("Emote effects").transform;
            holder.SetParent(parent, false);
            random = new System.Random(seed);
            var shader = Resources.Load<Shader>("Emotes/CFEmoteFx");
            if (shader == null) shader = Shader.Find("ChessFight/EmoteFx");
            if (shader == null)
            {
                Debug.LogError("[Emote] ChessFight/EmoteFx shader is missing (Assets/Resources/Emotes)");
                return;
            }
            alpha = new Material(shader) { name = "EmoteFx alpha" };
            alpha.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            alpha.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glow = new Material(shader) { name = "EmoteFx glow" };
            glow.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glow.SetFloat("_DstBlend", (float)BlendMode.One);
            block = new MaterialPropertyBlock();
        }

        public float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
        public Vector3 OnCircle()
        {
            float a = Range(0f, Mathf.PI * 2f);
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        public Bit Spawn(Shape shape, float now, Vector3 at, Color color, float life, float size, bool additive = false)
        {
            var go = new GameObject("fx " + shape);
            go.transform.SetParent(holder, false);
            var bit = new Bit
            {
                t = go.transform, born = now, life = life, size0 = size, size1 = size, from = at, color = color,
                additive = additive, billboard = shape != Shape.Ring && shape != Shape.Disc && shape != Shape.Ball && shape != Shape.Cube,
            };
            if (shape == Shape.Note)
            {
                Part(go.transform, Shape.Disc, new Vector3(-0.12f, -0.35f, 0f), new Vector3(0.45f, 1f, 0.32f), Quaternion.Euler(-90f, 0f, 0f));
                Part(go.transform, Shape.Quad, new Vector3(0.08f, 0f, 0f), new Vector3(0.08f, 0.75f, 1f), Quaternion.identity);
                Part(go.transform, Shape.Quad, new Vector3(0.24f, 0.3f, 0f), new Vector3(0.32f, 0.12f, 1f), Quaternion.Euler(0f, 0f, -25f));
            }
            else if (shape == Shape.Bang)
            {
                Part(go.transform, Shape.Quad, new Vector3(0f, 0.18f, 0f), new Vector3(0.18f, 0.62f, 1f), Quaternion.identity);
                Part(go.transform, Shape.Disc, new Vector3(0f, -0.32f, 0f), new Vector3(0.2f, 1f, 0.2f), Quaternion.Euler(-90f, 0f, 0f));
            }
            else Part(go.transform, shape, Vector3.zero, Vector3.one, Quaternion.identity);
            bit.renderers = go.GetComponentsInChildren<Renderer>();
            foreach (var r in bit.renderers) r.sharedMaterial = additive ? glow : alpha;
            if (shape == Shape.Ball || shape == Shape.Cube) foreach (var r in bit.renderers) SetRim(r, 1f);
            bits.Add(bit);
            Apply(bit, 0f, null);
            return bit;
        }

        void SetRim(Renderer r, float rim)
        {
            r.GetPropertyBlock(block);
            block.SetFloat(Rim, rim);
            r.SetPropertyBlock(block);
        }

        static void Part(Transform parent, Shape shape, Vector3 at, Vector3 scale, Quaternion turn)
        {
            var go = new GameObject(shape.ToString());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            go.transform.localRotation = turn;
            go.AddComponent<MeshFilter>().sharedMesh = MeshOf(shape);
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Tick(float now, Camera camera)
        {
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                Bit bit = bits[i];
                float age = now - bit.born;
                if (age > bit.life)
                {
                    Destroy(bit.t.gameObject);
                    bits.RemoveAt(i);
                    continue;
                }
                Apply(bit, Mathf.Max(0f, age), camera);
            }
        }

        void Apply(Bit b, float age, Camera camera)
        {
            float k = b.life > 0f ? Mathf.Clamp01(age / b.life) : 1f;
            float travel = b.drag > 0f ? (1f - Mathf.Exp(-b.drag * age)) / b.drag : age;
            Vector3 at = b.from + b.velocity * travel + Vector3.down * (0.5f * b.gravity * age * age);
            if (at.y < b.floor) at.y = b.floor;
            b.t.position = at;
            float pop = b.popIn > 0f ? Mathf.Clamp01(age / b.popIn) : 1f;
            pop = pop < 1f ? pop * (2.2f - 1.2f * pop) : 1f;      // a touch past full size, then settle
            float size = Mathf.Lerp(b.size0, b.size1, k) * pop;
            b.t.localScale = b.stretch * Mathf.Max(0f, size);
            if (b.billboard && camera != null)
                b.t.rotation = camera.transform.rotation * Quaternion.Euler(0f, 0f, b.roll + b.spin * age);
            else if (b.alongVelocity)
            {
                Vector3 v = b.velocity + Vector3.down * (b.gravity * age);
                if (v.sqrMagnitude > 1e-4f) b.t.rotation = Quaternion.FromToRotation(Vector3.up, v.normalized);
            }
            else b.t.rotation = b.facing * Quaternion.Euler(0f, b.spin * age, 0f);
            b.update?.Invoke(b, age);
            float fade = k <= b.fadeFrom ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (k - b.fadeFrom) / Mathf.Max(1e-3f, 1f - b.fadeFrom));
            Color c = b.color;
            c.a *= fade * (b.additive ? FlashScale : 1f);
            Paint(b, c);
        }

        public void Paint(Bit b, Color c)
        {
            foreach (var r in b.renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColor, c);
                r.SetPropertyBlock(block);
            }
        }

        public void Clear()
        {
            foreach (var b in bits)
                if (b.t != null) Destroy(b.t.gameObject);
            bits.Clear();
        }

        public void Dispose()
        {
            Clear();
            if (holder != null) Destroy(holder.gameObject);
            if (alpha != null) Destroy(alpha);
            if (glow != null) Destroy(glow);
        }

        static void Destroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        // ------------------------------------------------------------------ meshes (unit size, cached)

        static Mesh MeshOf(Shape shape)
        {
            if (meshes.TryGetValue(shape, out var m) && m != null) return m;
            m = shape switch
            {
                Shape.Star => Star(5, 0.45f),
                Shape.Spark => Star(4, 0.2f),
                Shape.Ring => Flat(40, 0.36f, 0.5f),
                Shape.Disc => Flat(32, 0f, 0.5f),
                Shape.Quad => QuadMesh(),
                Shape.Ball => Primitive(PrimitiveType.Sphere),
                Shape.Cube => Primitive(PrimitiveType.Cube),
                Shape.Heart => HeartMesh(),
                _ => QuadMesh(),
            };
            meshes[shape] = m;
            return m;
        }

        static Mesh Primitive(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return mesh;
        }

        static Mesh Build(List<Vector3> v, List<int> t, Vector3 normal)
        {
            var mesh = new Mesh { name = "EmoteFx shape", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            var n = new List<Vector3>(v.Count);
            for (int i = 0; i < v.Count; i++) n.Add(normal);
            mesh.SetNormals(n);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Star(int points, float inner)
        {
            var v = new List<Vector3> { Vector3.zero };
            var t = new List<int>();
            for (int i = 0; i < points * 2; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / points;
                float r = i % 2 == 0 ? 0.5f : 0.5f * inner;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
            for (int i = 0; i < points * 2; i++)
            {
                t.Add(0);
                t.Add(1 + (i + 1) % (points * 2));
                t.Add(1 + i);
            }
            return Build(v, t, Vector3.back);
        }

        static Mesh Flat(int sides, float inner, float outer)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * inner);
                v.Add(d * outer);
            }
            for (int i = 0; i < sides; i++)
            {
                int b = i * 2;
                t.Add(b); t.Add(b + 2); t.Add(b + 1);
                t.Add(b + 1); t.Add(b + 2); t.Add(b + 3);
            }
            return Build(v, t, Vector3.up);
        }

        static Mesh QuadMesh() => Build(
            new List<Vector3> { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
            new List<int> { 0, 2, 1, 1, 2, 3 }, Vector3.back);

        static Mesh HeartMesh()
        {
            var v = new List<Vector3> { Vector3.zero };
            var t = new List<int>();
            const int n = 32;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float x = 16f * Mathf.Pow(Mathf.Sin(a), 3f);
                float y = 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a);
                v.Add(new Vector3(x, y, 0f) / 34f);
            }
            for (int i = 0; i < n; i++) { t.Add(0); t.Add(1 + (i + 1) % n); t.Add(1 + i); }
            return Build(v, t, Vector3.back);
        }
    }
}
