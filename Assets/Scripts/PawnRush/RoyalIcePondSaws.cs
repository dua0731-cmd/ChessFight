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
    //  - each strip is one mesh (RoyalIcePondSaws.Halves.cs) drawn by IP_SawStrip.shader in place of the strip's models: cut,
    //    split in two along the cut, the halves tipping down into the water, cracks run out over them; then they come up and
    //    freeze together again, the weld and the cracks left as marks (12-25, the user: "반으로 쪼개져서 그 잔여 금간 표시 처럼
    //    나와야 하는데 지금은 막 쪼개져"; from 12-22 it broke into 152 long panes);
    //  - LumpsPerSaw small lumps a strip in the same mesh: thrown off the cut, they lie on the ice beside it or float;
    //  - ChipsPerSaw particles a saw (IP_SawChips.compute / .shader): chips and frost off the teeth, water and bits of ice where
    //    the strip breaks.
    // The solved pond (RoyalIcePondWater) feels the same moments: the opening strips make white water and slush, and the
    // lumps ride its surface. Without compute shaders the strips keep their models.
    [DisallowMultipleComponent]
    public sealed partial class RoyalIcePondSaws : MonoBehaviour
    {
        public const int ChipsPerSaw = 16_384, LumpsPerSaw = 220;

        /// <summary>1 where the ice at a point of the pond's frame is whole, down to 0 over a strip that lies open: the way's
        /// chevrons (RoyalIcePondWayDecals) go out there, not onto the open halves.</summary>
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
            public Mesh halves;
            public Texture2D cracks;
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
            for (int i = 0; i < T.Rails.Length; i++)
            {
                var w = new Saw { rail = i };
                w.at = new GameObject("IP saw " + (i + 1) + " ice").transform;
                w.at.SetParent(transform, false);
                w.at.localPosition = T.RailPoint(i, 0f);
                w.at.localRotation = Quaternion.LookRotation(T.Dir(T.Rails[i]), Vector3.up);
                w.halves = Halves(1120 + i, out w.cracks);
                w.ice = new Material(ice) { name = "IP saw strip ice" };
                w.ice.SetTexture("_Cracks", w.cracks);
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
                w.strip = Child(w.at, "IP saw strip halves", w.halves, w.ice, ShadowCastingMode.On);
                w.spray = Child(w.at, "IP saw chips", quads, w.dots, ShadowCastingMode.Off);
                saws.Add(w);
            }
            // the strips' own pictures: the halves stand for them
            foreach (var strip in dressing.FindAll("IP saw strip ice"))
                foreach (var r in strip.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var w in saws) Drive(w);
            Debug.Log("[왕실 얼음 연못 톱] 두 쪽으로 갈라지는 얼음 띠 " + saws.Count + "개 · 튀는 덩어리 " + LumpsPerSaw * saws.Count + "개 · 얼음 가루 " + (ChipsPerSaw * saws.Count).ToString("N0") + "개");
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
                foreach (Object o in new Object[] { w.dots, w.ice, w.halves, w.cracks }) if (o != null) Destroy(o);
            }
            if (quads != null) Destroy(quads);
            if (cs != null) Destroy(cs);
        }
    }
}
