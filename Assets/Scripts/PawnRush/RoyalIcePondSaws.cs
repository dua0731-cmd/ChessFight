using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalIcePondDressing
    {
        // R1120 12-22: the ice the saws grind away, on the builder's frame, after the models
        static readonly Action<RoyalIcePondDressing> SawIce = d => RoyalIcePondSaws.Make(d, d.Frame);
    }

    // R1120 12-22 - the ice saws at work. The user: "빙판 갈려나가는 연출 그에 따른 물과 상호작용". Pictures only: the carts, the
    // strips' colliders and their times are the builder's and RoyalIcePondTimes', and everything here is worked out from the
    // same obstacle clock (so it is the same on every PC and nothing is sent):
    //  - each strip is one mesh of panes that fit together into the slab (Panes), drawn by IP_SawStrip.shader in place of the
    //    strip's models: cut, parted along the cut, split along the grain ("톱니의 경우 그 결을 따라 쪼개져야 하고 그에따른 부가적인
    //    빙판 잔여물이 나올 수 있도록": long panes, the way the blade goes), ground down and melted, then frozen over again;
    //  - LumpsPerSaw lumps a strip in the same mesh: thrown off by the break, they lie on the ice beside it or float;
    //  - ChipsPerSaw particles a saw (IP_SawChips.compute / .shader): chips and frost off the teeth, water and bits of ice where
    //    the strip breaks.
    // The solved pond (RoyalIcePondWater) feels the same moments: the breaking strips make white water and slush, and the
    // panes ride its surface. Without compute shaders the strips keep their models.
    [DisallowMultipleComponent]
    public sealed class RoyalIcePondSaws : MonoBehaviour
    {
        public const int ChipsPerSaw = 16_384, LumpsPerSaw = 900;

        /// <summary>1 where the ice at a point of the pond's frame is whole, down to 0 over a strip that lies open: the way's
        /// chevrons (RoyalIcePondWayDecals) go out there, not onto the broken panes.</summary>
        public static float Whole(Vector3 at)
        {
            double now = ObstacleClock.Now;
            for (int i = 0; i < T.Rails.Length; i++)
            {
                var foot = T.RailPoint(i, 0f);
                var dir = T.RailPoint(i, 1f) - foot;
                var d = at - foot;
                float along = d.x * dir.x + d.z * dir.z, across = Mathf.Abs(d.x * dir.z - d.z * dir.x);
                if (along < 0f || along > T.RailLen || across > T.Strip * .5f + .5f) continue;
                return 1f - T.StripOpen(now, i, along);
            }
            return 1f;
        }
        const int Stride = 48;
        const float Far = 110f, BladeAhead = .75f;
        const string Folder = "RoyalIcePond/Fx/";
        public static bool On = true;
        public static bool RunUnseen;      // the checks: run whether or not a camera sees it

        sealed class Saw
        {
            public int rail;
            public Transform at;
            public ComputeBuffer chips;
            public Material dots, ice;
            public Mesh panes;
            public MeshRenderer strip, spray;
        }

        readonly List<Saw> saws = new List<Saw>();
        ComputeShader cs;
        Mesh quads;
        int kernel;
        uint frame;
        RoyalIcePondWater water;
        Transform pond;

        public static RoyalIcePondSaws Make(RoyalIcePondDressing dressing, Transform frame)
        {
            if (!On || !SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var compute = Resources.Load<ComputeShader>(Folder + "IP_SawChips");
            var ice = Resources.Load<Shader>(Folder + "IP_SawStrip");
            var spots = Resources.Load<Shader>(Folder + "IP_SawChips");
            if (compute == null || ice == null || spots == null || !ice.isSupported || !spots.isSupported ||
                !compute.HasKernel("Chips") || !compute.IsSupported(compute.FindKernel("Chips")))
            {
                Debug.LogWarning("[왕실 얼음 연못 톱] Resources/" + Folder + " 셰이더가 없거나 안 됨: 얼음 띠 모델 그대로");
                return null;
            }
            var go = new GameObject("IP ice saws (ground ice)");
            go.transform.SetParent(frame, false);
            var s = go.AddComponent<RoyalIcePondSaws>();
            s.pond = frame;
            s.Init(dressing, compute, ice, spots);
            return s;
        }

        void Init(RoyalIcePondDressing dressing, ComputeShader compute, Shader ice, Shader spots)
        {
            cs = Instantiate(compute);
            kernel = cs.FindKernel("Chips");
            quads = Quads(ChipsPerSaw, new Bounds(new Vector3(0f, 1f, T.RailLen * .5f), new Vector3(9f, 5f, T.RailLen + 8f)), "IP saw chips");
            var library = Resources.Load<Material>("RoyalIcePond/Materials/IP_Ice");
            int panes = 0;
            for (int i = 0; i < T.Rails.Length; i++)
            {
                var w = new Saw { rail = i };
                w.at = new GameObject("IP saw " + (i + 1) + " ice").transform;
                w.at.SetParent(transform, false);
                w.at.localPosition = T.RailPoint(i, 0f);
                w.at.localRotation = Quaternion.LookRotation(T.Dir(T.Rails[i]), Vector3.up);
                w.panes = Panes(1120 + i, out int n);
                panes += n;
                w.ice = new Material(ice) { name = "IP saw strip ice" };
                if (library != null)
                {
                    foreach (var map in new[] { "_BaseMap", "_BumpMap" })
                    {
                        w.ice.SetTexture(map, library.GetTexture(map));
                        w.ice.SetTextureScale(map, library.GetTextureScale(map));
                        w.ice.SetTextureOffset(map, library.GetTextureOffset(map));
                    }
                    w.ice.SetColor("_BaseColor", library.GetColor("_BaseColor"));
                    w.ice.SetFloat("_Smooth", library.GetFloat("_Smoothness"));
                }
                w.dots = new Material(spots) { name = "IP saw chips" };
                w.chips = new ComputeBuffer(ChipsPerSaw, Stride);
                w.chips.SetData(new float[ChipsPerSaw * Stride / 4]);
                w.dots.SetBuffer("_Chips", w.chips);
                w.strip = Child(w.at, "IP saw strip panes", w.panes, w.ice, ShadowCastingMode.On);
                w.spray = Child(w.at, "IP saw chips", quads, w.dots, ShadowCastingMode.Off);
                saws.Add(w);
            }
            // the strips' own pictures: the panes stand for them
            foreach (var strip in dressing.FindAll("IP saw strip ice"))
                foreach (var r in strip.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var w in saws) Drive(w);
            Debug.Log("[왕실 얼음 연못 톱] 얼음 조각 " + panes + "개 · 튀는 덩어리 " + LumpsPerSaw * saws.Count + "개 · 얼음 가루 " + (ChipsPerSaw * saws.Count).ToString("N0") + "개");
        }

        static MeshRenderer Child(Transform parent, string label, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            return r;
        }

        // `count` quads with no positions of their own: the shader reads particle (vertex / 4) from its buffer
        public static Mesh Quads(int count, Bounds bounds, string label)
        {
            var m = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            m.SetVertexBufferParams(count * 4, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float16, 4));
            var idx = new int[count * 6];
            for (int p = 0, k = 0; p < count; p++)
            {
                int a = p * 4;
                idx[k++] = a; idx[k++] = a + 2; idx[k++] = a + 1;
                idx[k++] = a + 1; idx[k++] = a + 2; idx[k++] = a + 3;
            }
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            m.SetIndexBufferParams(idx.Length, IndexFormat.UInt32);
            m.SetIndexBufferData(idx, 0, 0, idx.Length, quiet);
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Length) { firstVertex = 0, vertexCount = count * 4, bounds = bounds }, quiet);
            m.bounds = bounds;
            return m;
        }

        // The slab in panes, long the way the blade goes: scattered points four across each side of the cut line, closer
        // together near it, each pane what is nearest its point with the length counted Grain times shorter. Then the lumps.
        static Mesh Panes(int seed, out int count)
        {
            const float w = T.Strip * .5f - .02f, along = .78f, Grain = 3.4f;
            float[] at = { .075f, .235f, .47f, .79f }, loose = { .03f, .05f, .08f, .09f };
            var rand = new System.Random(seed);
            float R() => (float)rand.NextDouble();
            int rows = Mathf.RoundToInt(T.RailLen / along);
            float dz = T.RailLen / rows;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tan = new List<Vector4>();
            var uv = new List<Vector2>(); var pane = new List<Vector4>(); var fling = new List<Vector4>(); var tri = new List<int>();
            count = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                var pts = new Vector2[4, rows];
                for (int c = 0; c < 4; c++)
                    for (int k = 0; k < rows; k++)
                        pts[c, k] = new Vector2(side * (at[c] + loose[c] * (2f * R() - 1f)), dz * (k + (c % 2 == 0 ? .3f : .7f) + .7f * (R() - .5f)) / Grain);
                for (int c = 0; c < 4; c++)
                    for (int k = 0; k < rows; k++)
                    {
                        var me = pts[c, k];
                        float x0 = side < 0 ? -w : 0f, x1 = side < 0 ? 0f : w;
                        var poly = new List<Vector2> { new Vector2(x0, 0f), new Vector2(x1, 0f), new Vector2(x1, T.RailLen / Grain), new Vector2(x0, T.RailLen / Grain) };
                        for (int c2 = 0; c2 < 4; c2++)
                            for (int k2 = Mathf.Max(0, k - 3); k2 <= Mathf.Min(rows - 1, k + 3); k2++)
                                if (c2 != c || k2 != k) poly = Nearer(poly, me, pts[c2, k2]);
                        if (poly.Count < 3) continue;
                        for (int q = 0; q < poly.Count; q++) poly[q] = new Vector2(poly[q].x, poly[q].y * Grain);
                        AddPane(poly, 0f, T.IceThick, R(), Vector4.zero, v, n, tan, uv, pane, fling, tri);
                        count++;
                    }
            }
            for (int k = 0; k < LumpsPerSaw; k++)
            {
                // most from the cut itself, the rest from the splits beside it; bigger ones fewer and slower
                float side = k % 2 == 0 ? -1f : 1f, x = side * (R() < .55f ? .10f * R() : .9f * R()), size = .016f + .066f * Mathf.Pow(R(), 2.6f);
                var mid = new Vector2(x, Mathf.Lerp(.15f, T.RailLen - .15f, R()));
                var poly = new List<Vector2>();
                int corners = 4 + (int)(R() * 2.99f);
                float turn = R() * 6.28f, longer = 1.2f + 1.3f * R();
                for (int q = 0; q < corners; q++)
                {
                    float a = turn + (q + .5f * R()) * 2f * Mathf.PI / corners, far = size * (.7f + .5f * R());
                    poly.Add(mid + new Vector2(Mathf.Cos(a) * far, Mathf.Sin(a) * far * longer));
                }
                float slow = Mathf.Lerp(1f, .62f, size / .082f), thick = size * (.7f + .8f * R());
                // two in five far enough to land on the ice beside the strip and lie there
                float over = R() < .4f ? 2.1f + 2.3f * R() : .25f + 1.6f * R() * R();
                var v0 = new Vector4(side * over * Mathf.Lerp(1f, slow, .5f), (1.5f + 2.5f * R()) * slow, (R() - .5f) * 2.4f * slow, 1f);
                AddPane(poly, -.05f + thick * .5f, thick, R(), v0, v, n, tan, uv, pane, fling, tri);
            }
            var m = new Mesh { name = "IP saw strip panes", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetTangents(tan); m.SetUVs(0, uv); m.SetUVs(1, pane); m.SetUVs(2, fling); m.SetTriangles(tri, 0, false);
            m.bounds = new Bounds(new Vector3(0f, -.5f, T.RailLen * .5f), new Vector3(6f, 3.4f, T.RailLen + 3f));
            m.UploadMeshData(true);
            return m;
        }

        // the part of `poly` nearer `a` than `b`
        static List<Vector2> Nearer(List<Vector2> poly, Vector2 a, Vector2 b)
        {
            var mid = (a + b) * .5f; var d = b - a;
            var kept = new List<Vector2>(poly.Count + 1);
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
                float fp = Vector2.Dot(p - mid, d), fq = Vector2.Dot(q - mid, d);
                if (fp <= 0f) kept.Add(p);
                if (fp <= 0f != fq <= 0f) kept.Add(Vector2.Lerp(p, q, fp / (fp - fq)));
            }
            return kept;
        }

        // a prism: its top at `top`, `thick` deep
        static void AddPane(List<Vector2> poly, float top, float thick, float seed, Vector4 thrown, List<Vector3> v, List<Vector3> n, List<Vector4> tan, List<Vector2> uv, List<Vector4> pane, List<Vector4> fling, List<int> tri)
        {
            float low = top - thick;
            var mid = Vector2.zero;
            foreach (var p in poly) mid += p;
            mid /= poly.Count;
            int Put(Vector3 p, Vector3 normal, Vector4 t, Vector2 at, float inside)
            {
                v.Add(p); n.Add(normal); tan.Add(t); uv.Add(at); pane.Add(new Vector4(mid.x, mid.y, seed, inside)); fling.Add(thrown);
                return v.Count - 1;
            }
            foreach (bool upper in new[] { true, false })
            {
                float y = upper ? top : low;
                var up = upper ? Vector3.up : Vector3.down;
                var t = new Vector4(1f, 0f, 0f, upper ? 1f : -1f);
                int c = Put(new Vector3(mid.x, y, mid.y), up, t, mid, 1f), first = v.Count;
                foreach (var p in poly) Put(new Vector3(p.x, y, p.y), up, t, p, 0f);
                for (int i = 0; i < poly.Count; i++)
                {
                    int a = first + i, b = first + (i + 1) % poly.Count;   // the polygon runs from +x to +z: clockwise seen from below
                    tri.Add(c); tri.Add(upper ? b : a); tri.Add(upper ? a : b);
                }
            }
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Count], e = q - p;
                float len = e.magnitude;
                if (len < 1e-4f) continue;
                e /= len;
                var normal = new Vector3(e.y, 0f, -e.x);
                var t = new Vector4(e.x, 0f, e.y, 1f);
                int a = Put(new Vector3(p.x, top, p.y), normal, t, new Vector2(0f, 0f), .5f), b = Put(new Vector3(q.x, top, q.y), normal, t, new Vector2(len, 0f), .5f);
                int c = Put(new Vector3(p.x, low, p.y), normal, t, new Vector2(0f, -thick), .5f), d = Put(new Vector3(q.x, low, q.y), normal, t, new Vector2(len, -thick), .5f);
                tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(d); tri.Add(c);
            }
        }

        // the saw's clock into its materials and the compute shader; returns the cart's velocity along the rail
        float Drive(Saw w)
        {
            double now = ObstacleClock.Now;
            float run = T.RailLen / T.SawV, u = (float)T.Mod(now - T.SawShift[w.rail], T.SawCycle);
            bool goingOut = u < T.SawPause + run;
            float cut = T.SawCutting(now, w.rail), way = goingOut ? 1f : -1f;
            var r0 = new Vector4(u, T.SawPause, run, T.SawCycle);
            var r1 = new Vector4(T.SawV, T.RailLen, T.OpenDelay, T.SawOpen);
            var r2 = new Vector4(T.SawAt(now, w.rail), way, cut, BladeAhead);
            w.ice.SetVector("_Rail0", r0); w.ice.SetVector("_Rail1", r1); w.ice.SetVector("_Rail2", r2);
            cs.SetVector("_Rail0", r0); cs.SetVector("_Rail1", r1); cs.SetVector("_Rail2", r2);
            if (water == null) water = pond.GetComponentInChildren<RoyalIcePondWater>();
            bool wet = water != null && water.Ready;
            w.ice.SetFloat("_HasWater", wet ? 1f : 0f);
            if (wet)
            {
                var start = T.RailPoint(w.rail, 0f);
                var dir = T.Dir(T.Rails[w.rail]);
                w.ice.SetTexture("_State", water.State);
                w.ice.SetTexture("_Push", water.Push);
                w.ice.SetVector("_Grid", new Vector4(start.x - (T.C.x - RoyalIcePondWater.Half), start.z - (T.C.y - RoyalIcePondWater.Half), dir.x, dir.z));
            }
            return way * T.SawV * (cut > 0f ? 1f : 0f);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            var eye = Camera.main;
            foreach (var w in saws)
            {
                float v = Drive(w);
                if (dt <= 0f) continue;
                if (!RunUnseen)
                {
                    if (!w.spray.isVisible) continue;
                    if (eye != null && (eye.transform.position - w.at.position).sqrMagnitude > Far * Far) continue;
                }
                cs.SetInt("_Count", ChipsPerSaw);
                cs.SetInt("_Frame", (int)(frame++ & 0xFFFFFF));
                cs.SetFloat("_FrameDt", dt);
                cs.SetFloat("_CartV", v);
                cs.SetBuffer(kernel, "_Chips", w.chips);
                cs.Dispatch(kernel, (ChipsPerSaw + 255) / 256, 1, 1);
            }
        }

        // how many are in the air, lying, floating now (the checks)
        public string Count()
        {
            int air = 0, lie = 0, afloat = 0;
            var data = new float[ChipsPerSaw * Stride / 4];
            foreach (var w in saws)
            {
                w.chips.GetData(data);
                for (int i = 0; i < data.Length; i += Stride / 4)
                    if (data[i + 3] < data[i + 7]) { if (data[i + 11] > 1.5f) afloat++; else if (data[i + 11] > .5f) lie++; else air++; }
            }
            return "chips in the air " + air + ", lying " + lie + ", floating " + afloat;
        }

        void OnDestroy()
        {
            foreach (var w in saws)
            {
                w.chips?.Release();
                foreach (Object o in new Object[] { w.dots, w.ice, w.panes }) if (o != null) Destroy(o);
            }
            if (quads != null) Destroy(quads);
            if (cs != null) Destroy(cs);
        }
    }
}
