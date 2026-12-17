using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using M = ChessFight.PawnRush.WaterSplashModel;

namespace ChessFight.PawnRush
{
    // R1072 12-17 · every splash of every map as GPU particles (the user: "모든 맵에서 물에 떨어 졌을 때 물이 튀기는 방법을
    // 지금 구현된 방식 말고 입자로 하여 최적의 수치값을 찾아서 적용 시켜"). One buffer of Capacity particles used as a ring:
    // a splash's particles (WaterSplashModel.Build, its numbers calibrated by Tools/WaterSplash) are written in at the head
    // once, with their births ahead of them (a negative age: the curtain's later sheets, the fingers' drops, the jet at
    // the cavity's deep seal); WS_Splash.compute moves all of them every frame while any may live; one draw
    // (WS_SplashParticles.shader) shows them. A full ring overwrites the oldest (by then long gone: a splash is over in
    // about 3.5 s, the budget 3000 a splash).
    //
    // GardenSplashFx calls Emit for every splash (GardenSplashPool, WaterSplashAuto: every map's water) and keeps the
    // sound and the rings on the water. Where compute shaders or the shaders are missing, Emit returns false and
    // GardenSplashFx draws its old meshes. A picture only, every PC its own.
    public sealed class WaterSplashParticles : MonoBehaviour
    {
        public static bool On = true;
        public const int Capacity = 32768;
        const string Folder = "WaterSplash/";
        const float LongestLife = 4.5f;      // a splash's last particle is gone by then (the calibration: 99 % by 3.4 s)

        static WaterSplashParticles current;
        static bool failed;

        ComputeShader cs;
        int kStep;
        GraphicsBuffer particles;
        Material material;
        Mesh quads;
        int head;
        float liveUntil = -1f;
        Bounds area;
        readonly List<M.Particle> staging = new List<M.Particle>(4096);
        M.Particle[] upload = new M.Particle[4096];
        readonly System.Random rnd = new System.Random();
        readonly List<(Vector3 at, float until)> recent = new List<(Vector3, float)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            current = null;
            failed = false;
        }

        // A splash's particles at `at` (on the surface) for a piece going in at `velocity`; its biggest drops' landings
        // to `plips`. False: particles cannot be drawn here (the caller draws its own).
        public static bool Emit(Vector3 at, Vector3 velocity, List<M.Plip> plips)
        {
            if (!On || failed || !Application.isPlaying) return false;
            if (current == null && !Make()) return false;
            current.Add(at, velocity, plips);
            return true;
        }

        static bool Make()
        {
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                failed = true;
                Debug.Log("[물보라] 계산 셰이더를 못 쓰는 기기: 옛 물보라로");
                return false;
            }
            var cs = Resources.Load<ComputeShader>(Folder + "WS_Splash");
            var shader = Resources.Load<Shader>(Folder + "WS_SplashParticles");
            if (cs == null || shader == null || !shader.isSupported)
            {
                failed = true;
                Debug.LogWarning("[물보라] Resources/" + Folder + " 셰이더가 없거나 안 됨: 옛 물보라로");
                return false;
            }
            var go = new GameObject("Water splash particles");
            DontDestroyOnLoad(go);
            current = go.AddComponent<WaterSplashParticles>();
            current.Init(cs, shader);
            return true;
        }

        void Init(ComputeShader shader, Shader draw)
        {
            cs = shader;
            kStep = cs.FindKernel("Step");
            particles = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Capacity, M.Stride);
            particles.SetData(new M.Particle[Capacity]);   // all dead (age 0 >= life 0)
            cs.SetBuffer(kStep, "_Particles", particles);
            cs.SetInt("_Count", Capacity);
            material = new Material(draw) { name = "Water splash particles" };
            material.SetBuffer("_Particles", particles);
            quads = Quads(Capacity);
        }

        void Add(Vector3 at, Vector3 velocity, List<M.Plip> plips)
        {
            staging.Clear();
            M.Build(at, velocity, rnd, staging, plips);
            int n = Mathf.Min(staging.Count, Capacity);
            if (upload.Length < n) upload = new M.Particle[Mathf.NextPowerOfTwo(n)];
            staging.CopyTo(0, upload, 0, n);
            int first = Mathf.Min(n, Capacity - head);
            particles.SetData(upload, 0, head, first);
            if (n > first) particles.SetData(upload, first, 0, n - first);
            head = (head + n) % Capacity;
            float now = Time.time;
            liveUntil = Mathf.Max(liveUntil, now + LongestLife);
            recent.Add((at, now + LongestLife));
        }

        void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            if (now > liveUntil || dt <= 0f) return;
            cs.SetFloat("_Dt", Mathf.Min(dt, 1f / 20f));
            cs.Dispatch(kStep, (Capacity + 255) / 256, 1, 1);
            // what may hold particles: every live splash's place, 9 m round (the spray reaches about 7.4 m at 14 m/s)
            bool any = false;
            for (int i = recent.Count - 1; i >= 0; i--)
            {
                if (recent[i].until < now) { recent.RemoveAt(i); continue; }
                var b = new Bounds(recent[i].at + Vector3.up * 2f, new Vector3(18f, 8f, 18f));
                if (!any) { area = b; any = true; } else area.Encapsulate(b);
            }
            if (!any) return;
            var rp = new RenderParams(material)
            {
                worldBounds = area,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                layer = gameObject.layer,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
            };
            Graphics.RenderMesh(rp, quads, 0, Matrix4x4.identity);
        }

        // `count` quads with no positions of their own: the shader reads particle (vertex / 4)
        static Mesh Quads(int count)
        {
            int verts = count * 4;
            var m = new Mesh { name = "Water splash quads", indexFormat = IndexFormat.UInt32 };
            m.SetVertexBufferParams(verts, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float16, 4));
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
            var bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Length) { firstVertex = 0, vertexCount = verts, bounds = bounds }, quiet);
            m.bounds = bounds;
            return m;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            particles?.Release();
            particles = null;
            if (material != null) Destroy(material);
            if (quads != null) Destroy(quads);
        }
    }
}
