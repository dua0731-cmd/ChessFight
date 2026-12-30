using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush
{
    // R1121 12-21 · the royal menagerie's water: the crocodiles' pond, its waterfall and the pool it falls into. The user,
    // two pictures (the pool's edge meeting the paddock's fence): "물 표현은 목포수 그에따른 바닥 물 상호작용 물반사 등등
    // 계산하여 물그래픽이 압도하는 현상이 있으면 좋겠어 수학을 적극적으로 사용하여 내가 만족 할 수 있을 만큼 만들어봐",
    // then "입자 30~40만개 도 활용 할 수 있으면 해". The pool was sunk a step under the pit's floor first (the builder's
    // NorthPool, rm_z4_pond.py's basin), so the fence never meets the water.
    //
    // The numbers come from the shapes themselves:
    //  - The waterfall is a free overfall over the pond's lip (rm_z4_pond.py: its top at PoolWater - 0.47, its inner face at
    //    TierR0 - 0.035): the pond 0.47 m over it pours q = C H^1.5 = 0.55 m^2/s a metre of lip (a broad-crested weir,
    //    C = (2/3)^1.5 sqrt g), its depth at the brink 0.715 of the critical depth (q^2/g)^(1/3) (Rouse), so it leaves at
    //    2.45 m/s, falls 8.2 m in 1.26 s and strikes the pool at 12.8 m/s, 3.1 m out from the wall - 8 m^3/s over 15 m.
    //  - Each body's surface is iWave (RM_Water.compute) with a kernel fitted here (Kernel) to the dispersion relation of
    //    water that deep, on a grid of 8 cm (the pool) and 10 cm (the pond).
    //  - The currents are potential flow (Current) from where the water comes in to where it goes out: the plunge to the
    //    pool's two overflow grates, the pond's back to its brink (speeding up over the last metre to the brink's speed).
    //  - The rocks behind the waterfall and out through it (RM_Z4_FallRocks): the water dropped over their own mesh parcel by
    //    parcel as the level loads, and the fall, its landing, the spray and the pool's walls follow (RoyalMenagerieWaterCourse).
    //  - 345,000 particles: spray where the sheet strikes the pool and the rocks, drops torn from the lower sheet, foam flecks
    //    on both bodies, mist on the waterfall's wind (RM_WaterParticles.shader).
    //  - The wind: gusts racing over both bodies (RM_Gusts) push the waves (RM_Water.compute WindPush) and ruffle the
    //    surface's fine ripples, the water between them nearly glassy.
    //  - Caustics on the floors (the refraction map's Jacobian), sunlight thrown back onto the walls (the reflection's),
    //    the wet band, reflections marched through the depth buffer (RM_PoolWater.shader, RM_WaterShimmer.shader).
    //
    // A picture only: the builder's triggers and colliders decide everything (WaterZone, the kill volumes, the splash
    // slabs); nothing is sent - each machine solves its own. The crocodiles' wakes follow the crocodiles, which already move
    // on the shared clock. It solves only while seen and near; a machine without compute shaders keeps the builder's
    // pictures (RoyalMenagerieDressing.Water.cs).
    [DisallowMultipleComponent]
    public sealed partial class RoyalMenagerieWater : MonoBehaviour
    {
        public const int SprayCount = 210_000, DropCount = 70_000, FleckCount = 64_000, MistCount = 1_000;
        public const int ParticleCount = SprayCount + DropCount + FleckCount + MistCount + CrocDrops;     // 357,288
        public const int ParticleStride = 48;                                                   // RM_Particle
        public const float PoolCell = .08f, PondCell = .1f, MeshStep = .16f, FlowCell = .4f;
        public const int KernelReach = 6;                                                       // RM_Water.compute HALO
        public const float StepSeconds = 1f / 60f, WarmSeconds = 8f, FarAway = 95f;
        public static bool On = true;
        const string Folder = "RoyalMenagerie/Water/";
        const int MostSteps = 3, MostMovers = 72, MostKicks = 4, Tile = 16;

        // ---- the waterfall (see the header)
        public const float LipTop = T.PoolWater - .47f, BrinkR = T.TierR0 - .035f;
        public const float FallB0 = T.PoolB0 + .15f, FallB1 = T.PoolB1 - .15f, BrinkDown = .3f;
        public static readonly float Head = T.PoolWater - LipTop;
        public static readonly float Discharge = .5443f * Mathf.Sqrt(9.81f) * Mathf.Pow(Head, 1.5f);   // (2/3)^1.5 sqrt g H^1.5
        public static readonly float BrinkDepth = .715f * Mathf.Pow(Discharge * Discharge / 9.81f, 1f / 3f);
        public static readonly float BrinkSpeed = Discharge / BrinkDepth;
        public static readonly float SheetTop = LipTop + BrinkDepth;
        public static readonly float PoolLevel = B.WaterfallY, PoolFloor = B.NorthPoolFloor;
        public const float PondLevel = T.PoolWater, PondFloor = T.PoolFloor;
        public static readonly float FallTime = (-BrinkDown + Mathf.Sqrt(BrinkDown * BrinkDown + 2f * 9.81f * (SheetTop - B.WaterfallY))) / 9.81f;
        public static readonly float PlungeR = BrinkR - BrinkSpeed * FallTime;
        public static readonly float ImpactSpeed = new Vector2(BrinkSpeed, BrinkDown + 9.81f * FallTime).magnitude;
        public static readonly float FallWidth = (FallB1 - FallB0) * Mathf.Deg2Rad * BrinkR;
        // the falling body: as thick as its water at the brink, a metre of torn water and air at the pool (12-22, the user
        // "얇아 보여서 마음에 안들어"; one sheet until then), and how it grows between the two (RM_Waterfall.shader _Body)
        internal static readonly Vector4 Slab = new Vector4(BrinkDepth, .95f, 1.25f, .9f);
        // the pool's overflow grates in its south wall (rm_z4_pond.py GRATES_X, GRATE_W)
        static readonly float[] GratesX = { -22f, 24f };
        const float GrateHalf = .8f;

        public bool AlwaysRun;           // solve whether or not a camera sees it
        public static bool RunUnseen;    // the same for every one made (the Play validation, set before the section loads)
        public bool Ready { get; private set; }
        public float SimulatedSeconds { get; private set; }

        sealed class Body
        {
            public string label;
            public float x0, z0, cell, level, floorY, depth, wind, foamLife, churnStep;
            public int nx, nz;
            public bool[] water;
            public Texture2D info, flow;
            public RenderTexture stateA, stateB, foamA, foamB, caustic;
            public ComputeBuffer impulse;
            public readonly Vector4[] taps = new Vector4[128];
            public int tapCount;
            public float maxSymbol, longWaveDepth, fitError;
            public readonly Vector4[] moverStart = new Vector4[MostMovers], moverEnd = new Vector4[MostMovers];
            public readonly Vector4[] movers = new Vector4[MostMovers];
            public int moverCount;
            public readonly Vector4[] kicks = new Vector4[MostKicks], noKicks = new Vector4[MostKicks];
            public int kickCount;
            public Material surface;
            public Mesh mesh;
            public MeshRenderer renderer;
            public Vector4 Grid => new Vector4(x0, z0, cell, 1f / cell);
            public Vector4 Size => new Vector4(nx * cell, nz * cell, nx, nz);
            public Vector2 UV(float x, float z) => new Vector2((x - x0) / (nx * cell), (z - z0) / (nz * cell));
        }

        ComputeShader cs;
        int kClear, kWaves, kFoam, kCaustics, kParticles, kCloud;
        Body pool, pond;
        ComputeBuffer particles;
        Material fallMaterial, cloudMaterial, dotsMaterial, shimmerMaterial;
        Mesh fallMesh, cloudMesh, dotsMesh, shimmerMesh;
        MeshRenderer fallRenderer, cloudRenderer, dotsRenderer, shimmerRenderer;
        RenderTexture billows;
        RoyalMenagerieWaterCourse course;
        Transform[] crocs = Array.Empty<Transform>();
        float waterTime, accum, sunCheckedAt = -10f;
        uint frame;
        bool seeding;
        Vector4 sunOS = new Vector4(.3f, .9f, .3f, 1f), sunShift;
        Vector4 burst;
        public int Bursts { get; private set; }            // pawns that fell in, and how strong their splashes were together (the online check)
        public float BurstStrength { get; private set; }
        float burstBody;
        readonly Collider[] hits = new Collider[256];
        readonly HashSet<int> counted = new HashSet<int>();
        Light sunLight;
        Vector4 pendingSplash;
        bool splashPending;
        readonly Dictionary<int, Vector2> lastAt = new Dictionary<int, Vector2>();      // where each mover's dent is in the water
        readonly Dictionary<int, Vector2> lastTrue = new Dictionary<int, Vector2>();    // where each mover itself was
        readonly Dictionary<int, Vector2> seenNow = new Dictionary<int, Vector2>();
        float moverReal, moverWater;     // this frame: the seconds gone by, the seconds of water it will step
        readonly HashSet<int> wasIn = new HashSet<int>();
        Predicate<int> goneFromWater;
        readonly List<(Vector3 lo, Vector3 hi, Matrix4x4 toLocal)> rocks = new List<(Vector3, Vector3, Matrix4x4)>();

        // ------------------------------------------------------------------ making it

        public static RoyalMenagerieWater Make(Transform content)
        {
            if (!On || content == null) return null;
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.Log("[왕실 동물원 물] 계산 셰이더를 못 쓰는 기기: 회색 상자 물 그림 그대로");
                return null;
            }
            var cs = Resources.Load<ComputeShader>(Folder + "RM_Water");
            var surface = Resources.Load<Shader>(Folder + "RM_PoolWater");
            var fall = Resources.Load<Shader>(Folder + "RM_Waterfall");
            var cloud = Resources.Load<Shader>(Folder + "RM_SprayCloud");
            var dots = Resources.Load<Shader>(Folder + "RM_WaterParticles");
            var shimmer = Resources.Load<Shader>(Folder + "RM_WaterShimmer");
            var falling = Resources.Load<Texture2D>(Folder + "RM_FallWater");
            if (cs == null || surface == null || fall == null || cloud == null || dots == null || shimmer == null || falling == null
                || !surface.isSupported || !fall.isSupported || !cloud.isSupported || !dots.isSupported || !shimmer.isSupported)
            {
                Debug.LogWarning("[왕실 동물원 물] Resources/" + Folder + " 셰이더가 없거나 안 됨: 회색 상자 물 그림 그대로");
                return null;
            }
            var go = new GameObject("RM water (model)");
            go.transform.SetParent(content, false);
            var w = go.AddComponent<RoyalMenagerieWater>();
            var started = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                w.Init(content, cs, surface, fall, falling, cloud, dots, shimmer);
                w.Warm(WarmSeconds);
            }
            catch (Exception e)
            {
                Debug.LogException(e, content);
                Destroy(go);
                return null;
            }
            Debug.Log("[왕실 동물원 물] 폭포 q " + Discharge.ToString("0.00") + " m²/s × " + FallWidth.ToString("0.0") + " m · 떨어지는 시간 "
                      + FallTime.ToString("0.00") + " s · 닿는 속도 " + ImpactSpeed.ToString("0.0") + " m/s (반지름 " + PlungeR.ToString("0.00")
                      + ") · 물결 격자 " + w.pool.nx + "×" + w.pool.nz + " + " + w.pond.nx + "×" + w.pond.nz + " · 커널 " + w.pool.tapCount
                      + "탭 (맞춤 오차 " + (w.pool.fitError * 100f).ToString("0.0") + "%, 긴 물결 깊이 " + w.pool.longWaveDepth.ToString("0.00")
                      + " m) · 폭포 돌 " + (w.course.Found ? "물의 " + (w.course.StruckShare * 100f).ToString("0") + "%가 맞음, 부딪힌 자리 " + w.course.StrikeCount
                      + "곳 (" + w.course.Milliseconds.ToString("0") + " ms)" : "없음") + " · 입자 " + ParticleCount / 10000 + "만 " + (ParticleCount % 10000) / 1000 + "천 개 · " + WarmSeconds + "초 미리 돌림 ("
                      + started.ElapsedMilliseconds + " ms)");
            return w;
        }

        void Init(Transform content, ComputeShader shader, Shader surface, Shader fall, Texture2D falling, Shader cloud, Shader dots, Shader shimmer)
        {
            cs = shader;
            kClear = cs.FindKernel("ClearBody");
            kWaves = cs.FindKernel("Waves");
            kFoam = cs.FindKernel("Foam");
            kCaustics = cs.FindKernel("Caustics");
            kParticles = cs.FindKernel("Particles");
            kCloud = cs.FindKernel("CloudNoise");
            FindRocks(content);
            course = new RoyalMenagerieWaterCourse(content);
            var found = new List<Transform>();
            foreach (var c in content.GetComponentsInChildren<BridgeCrocodile>(true)) found.Add(c.transform);
            crocs = found.ToArray();
            FindWaders(content);

            pool = MakePool();
            pond = MakePond();
            foreach (var body in new[] { pool, pond })
            {
                body.surface = new Material(surface) { name = body.label };
                body.surface.SetVector("_Grid", body.Grid);
                body.surface.SetVector("_Size", body.Size);
                body.surface.SetVector("_Level", new Vector4(body.level, body.floorY, 0f, 0f));
                body.surface.SetTexture("_Info", body.info);
                body.surface.SetTexture("_Flow", body.flow);
                body.surface.SetTexture("_Caustic", body.caustic);
                body.renderer = Child(body.label, body.mesh, body.surface, false);
                Clear(body);
            }
            pond.surface.SetFloat("_CausticStrength", .7f);

            particles = new ComputeBuffer(ParticleCount, ParticleStride);
            particles.SetData(new float[ParticleCount * ParticleStride / 4]);     // all dead: each is born where its kind is

            fallMaterial = new Material(fall) { name = "RM waterfall" };
            fallMaterial.SetVector("_Fall", new Vector4(BrinkR, SheetTop, BrinkSpeed, BrinkDown));
            fallMaterial.SetVector("_Fall2", new Vector4(FallB0, FallB1, FallTime, Discharge));
            fallMaterial.SetVector("_Body", Slab);
            fallMaterial.SetTexture("_Water", falling);
            fallMaterial.SetTexture("_Course", course.Course);
            fallMaterial.SetTexture("_Struck", course.Struck);

            fallMaterial.SetVector("_CourseSpan", RoyalMenagerieWaterCourse.Span);

            fallMesh = BodyMesh();
            fallRenderer = Child("RM waterfall", fallMesh, fallMaterial, true);

            cloudMaterial = new Material(cloud) { name = "RM waterfall's spray cloud" };
            MakeCloud();
            cloudMaterial.SetTexture("_Land", course.Land);
            cloudMaterial.SetVector("_CourseSpan", RoyalMenagerieWaterCourse.Span);
            cloudRenderer = Child("RM waterfall's spray cloud", cloudMesh, cloudMaterial, false);

            dotsMaterial = new Material(dots) { name = "RM water's spray, drops, foam and mist" };
            dotsMaterial.SetBuffer("_Particles", particles);
            dotsMaterial.SetVector("_Counts", Counts);
            dotsMesh = DotsMesh();
            dotsRenderer = Child("RM water's spray, drops, foam and mist", dotsMesh, dotsMaterial, false);

            shimmerMaterial = new Material(shimmer) { name = "RM pool's walls: wet band and shimmer" };
            shimmerMaterial.SetVector("_Grid", pool.Grid);
            shimmerMaterial.SetVector("_Size", pool.Size);
            shimmerMaterial.SetVector("_Level", new Vector4(pool.level, pool.floorY, 0f, 0f));
            shimmerMaterial.SetTexture("_Info", pool.info);
            shimmerMesh = ShimmerMesh();
            shimmerRenderer = Child("RM pool's walls: wet band and shimmer", shimmerMesh, shimmerMaterial, false);

            UpdateSun();
            PushTextures();
            PushTime();
            Ready = true;
        }

        static Vector4 Counts => new Vector4(SprayCount, SprayCount + DropCount, SprayCount + DropCount + FleckCount, ParticleCount - CrocDrops);

        MeshRenderer Child(string label, Mesh mesh, Material material, bool shadows)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
            return r;
        }

        // ------------------------------------------------------------------ the two bodies

        // the pool's outline: south of it the board's frame (PoolFaceZ), round it the bank's rail (west), the tiers' faces
        // (north) and the ha-ha's rail (east), the bank's end wall between the first two; the two rocks standing in it
        bool InPool(float x, float z, float margin)
        {
            if (z < B.PoolFaceZ + margin) return false;
            float dz = z - T.CZ, r = Mathf.Sqrt(x * x + dz * dz), b = Mathf.Atan2(x, dz) * Mathf.Rad2Deg;
            float R = b < B.BankEndB - 360f ? B.PoolFaceWest : b < T.HahaB0 ? B.PoolFaceNorth : B.PoolFaceEast;
            if (r > R - margin) return false;
            if (b < B.BankEndB - 360f && Mathf.Abs(b - (B.BankEndB - 360f)) * Mathf.Deg2Rad * r < margin) return false;
            foreach (var (lo, hi, toLocal) in rocks)
            {
                var p = toLocal.MultiplyPoint3x4(new Vector3(x, (PoolLevel + PoolFloor) * .5f, z));
                if (p.x > lo.x - margin && p.x < hi.x + margin && p.z > lo.z - margin && p.z < hi.z + margin) return false;
            }
            return true;
        }

        // and clear of the rocks behind the waterfall, where they stand in its surface
        bool InPoolWater(float x, float z, float margin)
        {
            if (!InPool(x, z, margin)) return false;
            float dz = z - T.CZ;
            return Mathf.Sqrt(x * x + dz * dz) < course.RockAtWater(Mathf.Atan2(x, dz) * Mathf.Rad2Deg) - margin;
        }

        // the pond: the tier's sector between the beach's and the north tier's ends, its kerbs along them (from 0.4 m behind
        // the lip), out to the cage's bars; the lip spans it whole
        static bool InPond(float x, float z, float margin)
        {
            float dz = z - T.CZ, r = Mathf.Sqrt(x * x + dz * dz), b = Mathf.Atan2(x, dz) * Mathf.Rad2Deg;
            if (r < BrinkR + margin || r > T.TierR1 - margin) return false;
            float kerb = r > T.TierR0 + .4f ? .35f : 0f, inset = margin / (r * Mathf.Deg2Rad);
            return b > T.PoolB0 + kerb + inset && b < T.PoolB1 - kerb - inset;
        }

        void FindRocks(Transform content)
        {
            rocks.Clear();
            var list = new List<Transform>();
            Collect(content, "RM waterfall pool's rocks", list);
            var toContent = content.worldToLocalMatrix;
            foreach (var t in list)
            {
                // a picture: the unit cube scaled to its size; read in its own frame
                var toLocal = t.worldToLocalMatrix * toContent.inverse;
                rocks.Add((new Vector3(-.5f, -.5f, -.5f), new Vector3(.5f, .5f, .5f), toLocal));
            }
        }

        static void Collect(Transform t, string name, List<Transform> into)
        {
            if (t.name == name) into.Add(t);
            for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), name, into);
        }


        Body MakePool()
        {
            var b = new Body
            {
                label = "RM waterfall pool's water", cell = PoolCell, level = PoolLevel, floorY = PoolFloor, wind = .00025f,
                foamLife = 26f, churnStep = .006f        // 21.6 m/s^2 (offline, 12-21: the plunge 3.5 cm rms); the wind's
                // .00025 m a step in a gust: 0.9 cm rms, slopes 0.07 (offline, wind.py)
            };
            b.depth = b.level - b.floorY;
            float x0 = B.PoolRimX(-1) - .12f, x1 = B.PoolRimX(1) + .12f, z1 = T.CZ + B.PoolFaceNorth + .12f;
            b.x0 = x0;
            b.z0 = B.PoolFaceZ - .04f;
            b.nx = Mathf.CeilToInt((x1 - x0) / b.cell);
            b.nz = Mathf.CeilToInt((z1 - b.z0) / b.cell);
            float boilR = PlungeR - 1.4f;
            Fill(b, (x, z) => InPoolWater(x, z, 0f), (x, z, r, bear) =>
            {
                // where the water lands: along the free fall's foot, and where the rocks throw it (RoyalMenagerieWaterCourse)
                var lands = course.LandAt(bear);
                float share = Mathf.Min(lands.x, 1.25f), dr = r - (PlungeR - lands.y);
                // white water out to about 2.5 m in front of the plunge - about twice the pool's depth, where the plume's
                // bubbles surface (1.2 m until 12-21 night: from the path a thin line)
                // (and back under the falling body, a metre thick since 12-22)
                float churn = share * Mathf.Exp(-(dr * dr) / (dr > 0f ? 1.1f : 5f));
                // the boil: the bubbles' plume lifts the water over it (its rise ~1.3 m/s: v^2 / 2g ~ 9 cm; 4.5 cm until 12-21 night)
                float boil = r - (boilR - lands.y);
                float offset = .09f * share * Mathf.Exp(-(boil * boil) / 1.4f);
                float wall = InPoolWater(x, z, .3f) ? 0f : .4f;
                return new Vector4(1f, .15f + 2f * churn + wall, offset, churn);
            });
            float Q = Discharge * FallWidth;
            b.flow = Current(b, (x, z) => InPoolWater(x, z, 0f), (x, z, r, bear) =>
            {
                var lands = course.LandAt(bear);
                float src = Mathf.Abs(r - (PlungeR - lands.y)) < .9f && lands.x > .1f ? lands.x : 0f;
                float sink = 0f;
                foreach (float gx in GratesX)
                    if (new Vector2(x - gx, z - (B.PoolFaceZ + .25f)).sqrMagnitude < 1.2f * 1.2f) sink = 1f;
                return new Vector2(src, sink);
            }, Q, .9f, 0f, 900);
            b.mesh = GridMesh(b, (x, z) => InPool(x, z, -.3f), "RM waterfall pool's water");
            Grids(b);
            return b;
        }

        Body MakePond()
        {
            var b = new Body
            {
                label = "RM crocodiles' pond's water", cell = PondCell, level = PondLevel, floorY = PondFloor, wind = .0002f,
                foamLife = 18f, churnStep = .004f
            };
            b.depth = b.level - b.floorY;
            float x0 = T.P(T.PoolB0, T.TierR1).x - .2f, x1 = T.P(T.PoolB1, T.TierR1).x + .2f;
            float z0 = T.P(T.PoolB1, BrinkR).z - .2f, z1 = T.CZ + T.TierR1 + .2f;
            b.x0 = x0;
            b.z0 = z0;
            b.nx = Mathf.CeilToInt((x1 - x0) / b.cell);
            b.nz = Mathf.CeilToInt((z1 - z0) / b.cell);
            float drop = SheetTop - PondLevel;
            Fill(b, (x, z) => InPond(x, z, 0f), (x, z, r, bear) =>
            {
                float d = r - BrinkR;
                float back = T.TierR1 - r;
                // the spring's upwelling along the back wall: gentle (0.3 until 12-21 night - offline, pond.py: the most of the
                // pond's 2 cm rms, 3.6 cm along that wall; at 0.08 the pond is about 1.1 cm: the crocodiles', the wind's)
                float churn = .08f * Mathf.Exp(-(back * back) / .6f);
                return new Vector4(1f, .15f + 2f * Mathf.Exp(-d / .5f), drop * Mathf.Exp(-d / .45f), churn);
            });
            float Q = Discharge * FallWidth;
            b.flow = Current(b, (x, z) => InPond(x, z, 0f), (x, z, r, bear) =>
                new Vector2(r > T.TierR1 - 1.2f ? 1f : 0f, r < BrinkR + .6f ? 1f : 0f), Q, BrinkSpeed, 1f, 700);
            b.mesh = SectorMesh(b, "RM crocodiles' pond's water");
            Grids(b);
            return b;
        }

        // the info texture: water or wall, damping, the still surface's offset, churn
        static void Fill(Body b, Func<float, float, bool> inside, Func<float, float, float, float, Vector4> at)
        {
            var data = new float[b.nx * b.nz * 4];
            b.water = new bool[b.nx * b.nz];
            for (int j = 0; j < b.nz; j++)
                for (int i = 0; i < b.nx; i++)
                {
                    float x = b.x0 + (i + .5f) * b.cell, z = b.z0 + (j + .5f) * b.cell;
                    int k = j * b.nx + i;
                    if (!inside(x, z)) continue;
                    float dz = z - T.CZ;
                    var v = at(x, z, Mathf.Sqrt(x * x + dz * dz), Mathf.Atan2(x, dz) * Mathf.Rad2Deg);
                    b.water[k] = true;
                    data[k * 4] = v.x; data[k * 4 + 1] = v.y; data[k * 4 + 2] = v.z; data[k * 4 + 3] = v.w;
                }
            // the still surface's shape carried two cells out over the walls (that alone: to the solver, the foam and the
            // caustics they stay walls). The surface's edge vertices blend the cells round them, and a wall's 0 tore the
            // pond's edge where it is drawn down 25 cm to the brink: a jagged ridge along the lip (12-22)
            for (int j = 0; j < b.nz; j++)
                for (int i = 0; i < b.nx; i++)
                {
                    int k = j * b.nx + i;
                    if (b.water[k]) continue;
                    bool near = false;
                    for (int dj = -2; dj <= 2 && !near; dj++)
                        for (int di = -2; di <= 2 && !near; di++)
                        {
                            int ii = i + di, jj = j + dj;
                            near = ii >= 0 && jj >= 0 && ii < b.nx && jj < b.nz && b.water[jj * b.nx + ii];
                        }
                    if (!near) continue;
                    float x = b.x0 + (i + .5f) * b.cell, z = b.z0 + (j + .5f) * b.cell, dz = z - T.CZ;
                    data[k * 4 + 2] = at(x, z, Mathf.Sqrt(x * x + dz * dz), Mathf.Atan2(x, dz) * Mathf.Rad2Deg).z;
                }
            b.info = new Texture2D(b.nx, b.nz, TextureFormat.RGBAFloat, false, true)
            {
                name = b.label + " (info)", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            b.info.SetPixelData(data, 0);
            b.info.Apply(false, true);
        }

        void Grids(Body b)
        {
            b.stateA = Grid(b, RenderTextureFormat.RGFloat, " (waves A)");
            b.stateB = Grid(b, RenderTextureFormat.RGFloat, " (waves B)");
            b.foamA = Grid(b, RenderTextureFormat.RFloat, " (foam A)");
            b.foamB = Grid(b, RenderTextureFormat.RFloat, " (foam B)");
            b.caustic = Grid(b, RenderTextureFormat.RFloat, " (caustics)");
            b.impulse = new ComputeBuffer(b.nx * b.nz, 4);
            b.impulse.SetData(new int[b.nx * b.nz]);
            b.tapCount = Kernel(b.cell, b.depth, b.taps, out b.maxSymbol, out b.longWaveDepth, out b.fitError);
            if (9.81f * b.maxSymbol * StepSeconds * StepSeconds > 3.2f)
                Debug.LogWarning("[왕실 동물원 물] " + b.label + ": 물결 한 걸음이 안정 한계를 넘음 (" + b.maxSymbol + ")");
        }

        static RenderTexture Grid(Body b, RenderTextureFormat format, string label)
        {
            var t = new RenderTexture(b.nx, b.nz, 0, format, RenderTextureReadWrite.Linear)
            {
                name = b.label + label, enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                useMipMap = false, autoGenerateMips = false
            };
            t.Create();
            return t;
        }

        void Clear(Body b)
        {
            cs.SetInts("_N", b.nx, b.nz);
            foreach (var (s, f) in new[] { (b.stateA, b.foamA), (b.stateB, b.foamB) })
            {
                cs.SetTexture(kClear, "_StateOut", s);
                cs.SetTexture(kClear, "_FoamOut", f);
                cs.SetTexture(kClear, "_CausticOut", b.caustic);
                cs.Dispatch(kClear, (b.nx + 7) / 8, (b.nz + 7) / 8, 1);
            }
        }

        // ------------------------------------------------------------------ the kernel

        // iWave's vertical derivative for a grid of `cell` over water `depth` deep: the weights of the taps within KernelReach
        // cells whose discrete symbol  sum_j K_j cos(k . x_j)  best matches the dispersion relation
        //   G(k) = k tanh(k d) (1 + sigma k^2 / (rho g)),   so that  w^2 = g G(k),
        // by least squares relative to G over all the grid's wavenumbers (an eighth of the Brillouin zone - the grid's
        // symmetries give the rest) and, more densely, the long waves, these weighted 0.3 (the waves the eye reads are
        // 0.2 - 1.5 m long), with sum_j K_j = 0 (a level surface feels no force). Fitted offline first (12-21): a cell of
        // 8 cm over 1.2 m: waves 0.17 - 1.4 m long within 5 % of their true speed and alike every way, 2 m ones 16 % slow,
        // the longest as over 0.25 m of water (the kernel reaches 0.48 m). A first fit over part of the zone left its
        // corners free: they went far below 0, and lifting them made every wave 5.6 m/s and the step unstable.
        // Should any wavenumber still dip below 0, lifted by the least multiple of the 5-point Laplacian that keeps it at
        // or over 0. Out: the largest symbol (the step's stability: g G dt^2 < 4), the depth the longest waves feel, the
        // rms relative error of the speeds of waves 0.2 - 1.5 m long.
        public static int Kernel(float cell, float depth, Vector4[] taps, out float maxSymbol, out float longWaveDepth, out float fitError)
        {
            var classes = new List<List<Vector2Int>>();
            int reach2 = KernelReach * KernelReach;
            for (int a = 1; a <= KernelReach; a++)
                for (int c = 0; c <= a; c++)
                {
                    if (a * a + c * c > reach2) continue;
                    var set = new HashSet<Vector2Int>();
                    foreach (int sa in new[] { 1, -1 })
                        foreach (int sc in new[] { 1, -1 })
                        {
                            set.Add(new Vector2Int(sa * a, sc * c));
                            set.Add(new Vector2Int(sc * c, sa * a));
                        }
                    classes.Add(new List<Vector2Int>(set));
                }
            int n = classes.Count;
            var A = new double[n, n];
            var rhs = new double[n];
            var basis = new double[n];
            void Sample(double kx, double kz)       // radians a cell
            {
                double k = Math.Sqrt(kx * kx + kz * kz) / cell;
                if (k <= .2) return;
                for (int c = 0; c < n; c++)
                {
                    double s = 0;
                    foreach (var o in classes[c]) s += Math.Cos(kx * o.x + kz * o.y) - 1.0;
                    basis[c] = s;
                }
                double target = Symbol(k, depth);
                double w = (k < 3 ? .3 : 1) / (target + .05), w2 = w * w;
                for (int i = 0; i < n; i++)
                {
                    rhs[i] += w2 * basis[i] * target;
                    for (int j = 0; j < n; j++) A[i, j] += w2 * basis[i] * basis[j];
                }
            }
            const int zone = 48;
            for (int i = 0; i <= zone; i++)
                for (int j = 0; j <= i; j++)
                    Sample(Math.PI * i / zone, Math.PI * j / zone);
            for (int ai = 0; ai < 3; ai++)
            {
                double ang = ai * Math.PI / 8.0;
                for (int ki = 0; ki < 40; ki++)
                {
                    double k = .25 + 2.75 * ki / 39.0;
                    Sample(k * Math.Cos(ang) * cell, k * Math.Sin(ang) * cell);
                }
            }
            double trace = 0;
            for (int i = 0; i < n; i++) trace += A[i, i];
            for (int i = 0; i < n; i++) A[i, i] += 1e-9 * trace / n;
            var K = Solve(A, rhs);

            // the taps, the centre's weight balancing the rest
            int count = 0;
            double centre = 0;
            for (int c = 0; c < n; c++)
                foreach (var o in classes[c])
                {
                    if (count >= taps.Length - 1) throw new InvalidOperationException("the kernel has more taps than RM_Water.compute holds");
                    taps[count++] = new Vector4(o.x, o.y, (float)K[c], 0f);
                    centre -= K[c];
                }
            int centreAt = count;
            taps[count++] = new Vector4(0f, 0f, (float)centre, 0f);

            // lift any dip below 0 with the Laplacian (4 - 2 cos kx - 2 cos kz) in the same units
            const int grid = 80;
            double lift = 0;
            for (int i = 0; i <= grid; i++)
                for (int j = 0; j <= i; j++)
                {
                    double kx = Math.PI * i / grid, kz = Math.PI * j / grid;
                    double s = Symbolic(taps, count, kx, kz), lap = 4 - 2 * Math.Cos(kx) - 2 * Math.Cos(kz);
                    if (s < -1e-9 && lap > 1e-6) lift = Math.Max(lift, -s / lap);
                }
            if (lift > 0)
            {
                taps[centreAt].z += (float)(4 * lift);
                for (int t = 0; t < count; t++)
                {
                    var o = taps[t];
                    if (Mathf.Abs(o.x) + Mathf.Abs(o.y) == 1) taps[t].z -= (float)lift;
                }
            }

            maxSymbol = 0f;
            for (int i = 0; i <= grid; i++)
                for (int j = 0; j <= i; j++)
                    maxSymbol = Mathf.Max(maxSymbol, (float)Symbolic(taps, count, Math.PI * i / grid, Math.PI * j / grid));
            double second = 0;
            for (int t = 0; t < count; t++) second += taps[t].z * (taps[t].x * cell) * (taps[t].x * cell);
            longWaveDepth = (float)(-.5 * second);
            double err = 0;
            int m = 0;
            for (int li = 0; li < 24; li++)
            {
                double L = .2 + 1.3 * li / 23.0, k = 2 * Math.PI / L;
                if (k * cell > .9 * Math.PI) continue;
                for (int ai = 0; ai < 3; ai++)
                {
                    double ang = ai * Math.PI / 8.0;
                    double got = Symbolic(taps, count, k * Math.Cos(ang) * cell, k * Math.Sin(ang) * cell);
                    double e = Math.Sqrt(Math.Max(got, 0) / Symbol(k, depth)) - 1;      // the speed goes as the symbol's root
                    err += e * e;
                    m++;
                }
            }
            fitError = (float)Math.Sqrt(err / Math.Max(m, 1));
            return count;
        }

        static double Symbol(double k, double d) => k * Math.Tanh(k * d) * (1 + 7.42e-6 * k * k);   // sigma / (rho g) = 0.0728 / 9810 m^2

        // the kernel's symbol at a wavenumber in radians a cell
        static double Symbolic(Vector4[] taps, int count, double kx, double kz)
        {
            double s = 0;
            for (int t = 0; t < count; t++) s += taps[t].z * Math.Cos(kx * taps[t].x + kz * taps[t].y);
            return s;
        }

        // Gaussian elimination with partial pivoting (the normal equations: a score of unknowns)
        static double[] Solve(double[,] a, double[] b)
        {
            int n = b.Length;
            var m = (double[,])a.Clone();
            var x = (double[])b.Clone();
            for (int c = 0; c < n; c++)
            {
                int p = c;
                for (int r = c + 1; r < n; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r;
                if (p != c)
                {
                    for (int k = 0; k < n; k++) (m[c, k], m[p, k]) = (m[p, k], m[c, k]);
                    (x[c], x[p]) = (x[p], x[c]);
                }
                double d = m[c, c];
                if (Math.Abs(d) < 1e-300) continue;
                for (int r = c + 1; r < n; r++)
                {
                    double f = m[r, c] / d;
                    if (f == 0) continue;
                    for (int k = c; k < n; k++) m[r, k] -= f * m[c, k];
                    x[r] -= f * x[c];
                }
            }
            for (int r = n - 1; r >= 0; r--)
            {
                double s = x[r];
                for (int k = r + 1; k < n; k++) s -= m[r, k] * x[k];
                x[r] = Math.Abs(m[r, r]) < 1e-300 ? 0 : s / m[r, r];
            }
            return x;
        }

        // ------------------------------------------------------------------ the current

        // Potential flow on a coarse grid over the body's rectangle: div(depth u) = sources - sinks, u = grad(phi) / depth, no
        // flow through the walls (phi's normal derivative 0: a wall's neighbour simply left out), by successive
        // over-relaxation. sourceSink(x, z, r, b) weighs each cell as a source (x) and a sink (y); `total` m^3/s runs from
        // the one to the other. Then sped up toward a brink (`brink` 1: the pond's last metre to the brink's speed) and
        // capped at `cap` m/s. Returns the RG float texture the foam, the flecks and the surface read.
        Texture2D Current(Body b, Func<float, float, bool> inside, Func<float, float, float, float, Vector2> sourceSink, float total,
                          float cap, float brink, int iterations)
        {
            float w = b.nx * b.cell, d = b.nz * b.cell;
            int nx = Mathf.Max(4, Mathf.RoundToInt(w / FlowCell)), nz = Mathf.Max(4, Mathf.RoundToInt(d / FlowCell));
            float cx = w / nx, cz = d / nz, h = (cx + cz) * .5f;
            var wet = new bool[nx * nz];
            var S = new double[nx * nz];
            double sources = 0, sinks = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = b.x0 + (i + .5f) * cx, z = b.z0 + (j + .5f) * cz;
                    int k = j * nx + i;
                    if (!inside(x, z)) continue;
                    wet[k] = true;
                    float dz = z - T.CZ;
                    var ss = sourceSink(x, z, Mathf.Sqrt(x * x + dz * dz), Mathf.Atan2(x, dz) * Mathf.Rad2Deg);
                    S[k] = ss.x - ss.y;
                    sources += ss.x;
                    sinks += ss.y;
                }
            // each source cell gives total / sources, each sink takes total / sinks (m^3/s), over a cell's area
            for (int k = 0; k < S.Length; k++)
            {
                if (!wet[k] || S[k] == 0) continue;
                S[k] = S[k] > 0 ? S[k] * total / Math.Max(sources, 1e-9) : S[k] * total / Math.Max(sinks, 1e-9);
                S[k] /= h * h;
            }
            var phi = new double[nx * nz];
            double omega = 2.0 / (1.0 + Math.Sin(Math.PI / Math.Max(nx, nz)));
            for (int it = 0; it < iterations; it++)
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int k = j * nx + i;
                        if (!wet[k]) continue;
                        double sum = 0;
                        int c = 0;
                        if (i > 0 && wet[k - 1]) { sum += phi[k - 1]; c++; }
                        if (i < nx - 1 && wet[k + 1]) { sum += phi[k + 1]; c++; }
                        if (j > 0 && wet[k - nx]) { sum += phi[k - nx]; c++; }
                        if (j < nz - 1 && wet[k + nx]) { sum += phi[k + nx]; c++; }
                        if (c == 0) continue;
                        double next = (sum - S[k] * h * h) / c;
                        phi[k] += omega * (next - phi[k]);
                    }
            var data = new float[nx * nz * 2];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    if (!wet[k]) continue;
                    double e = i < nx - 1 && wet[k + 1] ? phi[k + 1] : phi[k], ww = i > 0 && wet[k - 1] ? phi[k - 1] : phi[k];
                    double nn = j < nz - 1 && wet[k + nx] ? phi[k + nx] : phi[k], s = j > 0 && wet[k - nx] ? phi[k - nx] : phi[k];
                    var u = new Vector2((float)((e - ww) / (2 * cx)), (float)((nn - s) / (2 * cz))) / b.depth;
                    if (brink > 0f)
                    {
                        float x = b.x0 + (i + .5f) * cx, z = b.z0 + (j + .5f) * cz, dz = z - T.CZ;
                        float r = Mathf.Sqrt(x * x + dz * dz);
                        u *= 1f + 7f * Mathf.Exp(-(r - BrinkR) / .6f);
                    }
                    if (u.magnitude > cap) u = u.normalized * cap;
                    data[k * 2] = u.x;
                    data[k * 2 + 1] = u.y;
                }
            var tex = new Texture2D(nx, nz, TextureFormat.RGFloat, false, true)
            {
                name = b.label + " (current)", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixelData(data, 0);
            tex.Apply(false, true);
            return tex;
        }

        // ------------------------------------------------------------------ meshes

        // the pool's surface: a grid of MeshStep over its rectangle, the quads near the water only (they reach under the walls)
        static Mesh GridMesh(Body b, Func<float, float, bool> near, string label)
        {
            float w = b.nx * b.cell, d = b.nz * b.cell;
            int nu = Mathf.CeilToInt(w / MeshStep) + 1, nv = Mathf.CeilToInt(d / MeshStep) + 1;
            float su = w / (nu - 1), sv = d / (nv - 1);
            var v = new Vector3[nu * nv];
            var uv = new Vector2[nu * nv];
            var keep = new bool[nu * nv];
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    float x = b.x0 + i * su, z = b.z0 + j * sv;
                    v[j * nu + i] = new Vector3(x, b.level, z);
                    uv[j * nu + i] = new Vector2(i / (float)(nu - 1), j / (float)(nv - 1));
                    keep[j * nu + i] = near(x, z);
                }
            var tris = new List<int>();
            for (int j = 0; j < nv - 1; j++)
                for (int i = 0; i < nu - 1; i++)
                {
                    int a = j * nu + i, bb = a + 1, c = a + nu, dd = c + 1;
                    if (!(keep[a] || keep[bb] || keep[c] || keep[dd])) continue;
                    tris.Add(a); tris.Add(c); tris.Add(bb);
                    tris.Add(bb); tris.Add(c); tris.Add(dd);
                }
            var m = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            m.vertices = v;
            m.uv = uv;
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.bounds = new Bounds(new Vector3(b.x0 + w * .5f, b.level, b.z0 + d * .5f), new Vector3(w + 1f, 2f, d + 1f));
            return m;
        }

        // the pond's surface: a grid in bearing and radius over its sector (from the brink to the bars)
        static Mesh SectorMesh(Body b, string label)
        {
            float arc = (T.PoolB1 - T.PoolB0) * Mathf.Deg2Rad * (T.TierR0 + T.TierR1) * .5f;
            int nb = Mathf.CeilToInt(arc / MeshStep) + 1, nr = Mathf.CeilToInt((T.TierR1 - BrinkR) / MeshStep) + 1;
            var v = new Vector3[nb * nr];
            var uv = new Vector2[nb * nr];
            for (int j = 0; j < nr; j++)
                for (int i = 0; i < nb; i++)
                {
                    float bear = Mathf.Lerp(T.PoolB0, T.PoolB1, i / (float)(nb - 1)), r = Mathf.Lerp(BrinkR, T.TierR1, j / (float)(nr - 1));
                    var p = T.P(bear, r, b.level);
                    v[j * nb + i] = p;
                    uv[j * nb + i] = b.UV(p.x, p.z);
                }
            var tris = new int[(nb - 1) * (nr - 1) * 6];
            int t = 0;
            for (int j = 0; j < nr - 1; j++)
                for (int i = 0; i < nb - 1; i++)
                {
                    int a = j * nb + i, bb = a + 1, c = a + nb, dd = c + 1;
                    // bearing grows clockwise seen from above, radius outward: wound to face up
                    tris[t++] = a; tris[t++] = bb; tris[t++] = c;
                    tris[t++] = bb; tris[t++] = dd; tris[t++] = c;
                }
            var m = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            m.vertices = v;
            m.uv = uv;
            m.triangles = tris;
            m.RecalculateNormals();
            if (m.normals.Length > 0 && m.normals[0].y < 0f)
            {
                for (int k = 0; k < tris.Length; k += 3) (tris[k + 1], tris[k + 2]) = (tris[k + 2], tris[k + 1]);
                m.triangles = tris;
                m.RecalculateNormals();
            }
            m.RecalculateBounds();
            var bounds = m.bounds;
            bounds.Expand(new Vector3(1f, 1.5f, 1f));
            m.bounds = bounds;
            return m;
        }

        // the waterfall's body (12-22; until then one sheet, 160 x 72: the user "얇아 보여서 마음에 안들어"): a closed tube of
        // water - its front, its round ends, its back - and a core sheet inside it, seen where the front opens. Every row is
        // one moment of the fall, spaced evenly along its path; uv = (0..1 along the brink, seconds since the brink), uv2 =
        // (the angle round the tube: 0 its front, +-90 deg its ends, +-180 its back; 0 the tube, 1 the core). Where they stand
        // the shader works out (RM_Waterfall.shader, WaterVertex). It goes on 0.6 m under the pool's surface (hidden by it:
        // the plunge's water).
        static Mesh BodyMesh()
        {
            const int front = 200, cap = 10, back = 36, core = 100, rows = 96;
            float end = FallTime + .6f / ImpactSpeed;
            // the path's length by the fall's time, to space the rows evenly along it
            const int samples = 512;
            var length = new float[samples + 1];
            for (int s = 1; s <= samples; s++)
            {
                float t = end * (s - .5f) / samples;
                length[s] = length[s - 1] + new Vector2(BrinkSpeed, BrinkDown + 9.81f * t).magnitude * end / samples;
            }
            var taus = new float[rows];
            for (int r = 0, s = 0; r < rows; r++)
            {
                float want = length[samples] * r / (rows - 1);
                while (s < samples && length[s + 1] < want) s++;
                float f = s < samples ? Mathf.InverseLerp(length[s], length[s + 1], want) : 1f;
                taus[r] = end * (s + f) / samples;
            }
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var ring = new List<Vector2>();
            var tris = new List<int>();
            void Strip(int cols, Func<int, Vector3> at)           // at: along the brink 0..1, the angle, 0 tube / 1 core
            {
                int first = v.Count;
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        var a = at(c);
                        float t = taus[r];
                        v.Add(T.P(Mathf.Lerp(FallB0, FallB1, a.x), BrinkR - BrinkSpeed * t, SheetTop - BrinkDown * t - 4.905f * t * t));
                        uv.Add(new Vector2(a.x, t));
                        ring.Add(new Vector2(a.y, a.z));
                    }
                for (int r = 0; r < rows - 1; r++)
                    for (int c = 0; c < cols - 1; c++)
                    {
                        int a = first + r * cols + c, b = a + 1, d = a + cols, e = d + 1;
                        tris.Add(a); tris.Add(d); tris.Add(b);
                        tris.Add(b); tris.Add(d); tris.Add(e);
                    }
            }
            // the nearest to the pit first (what it hides is then not shaded)
            Strip(front, c => new Vector3(c / (front - 1f), 0f, 0f));
            Strip(cap, c => new Vector3(0f, -Mathf.PI * (1f - c / (cap - 1f)), 0f));
            Strip(cap, c => new Vector3(1f, Mathf.PI * c / (cap - 1f), 0f));
            Strip(core, c => new Vector3(c / (core - 1f), 0f, 1f));
            Strip(back / 2, c => new Vector3(1f - .5f * c / (back / 2 - 1f), Mathf.PI, 0f));
            Strip(back / 2, c => new Vector3(.5f - .5f * c / (back / 2 - 1f), -Mathf.PI, 0f));
            var m = new Mesh { name = "RM waterfall", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetUVs(1, ring);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            var bounds = m.bounds;
            bounds.Expand(2.6f);                // the body's thickness, its ropes and lumps
            m.bounds = bounds;
            return m;
        }

        // the spray cloud's box round the fall's foot (its size: RM_SprayCloud.shader _Size and the arc's own depth) and the
        // volume of billows it is made of
        void MakeCloud()
        {
            const float below = .25f, height = 3.6f, past = 1.7f, front = 4.6f, behind = 2.6f;
            float mid = (FallB0 + FallB1) * .5f * Mathf.Deg2Rad, half = (FallB1 - FallB0) * .5f * Mathf.Deg2Rad;
            float sin = Mathf.Sin(mid), cos = Mathf.Cos(mid);
            // along the chord; out from the foot: the arc's ends lie its sagitta nearer the pit's middle than its middle does
            float wide = PlungeR * Mathf.Sin(half) + past;
            float r0 = PlungeR * Mathf.Cos(half) - front, r1 = PlungeR + behind;
            var size = new Vector3(wide, (height + below) * .5f, (r1 - r0) * .5f);
            float r = (r0 + r1) * .5f;
            var at = new Vector3(r * sin, PoolLevel + (height - below) * .5f, T.CZ + r * cos);
            cloudMaterial.SetVector("_BoxAt", new Vector4(at.x, at.y, at.z, sin));
            cloudMaterial.SetVector("_BoxHalf", new Vector4(size.x, size.y, size.z, cos));
            cloudMaterial.SetVector("_Foot", new Vector4(PlungeR, PoolLevel, FallB0 * Mathf.Deg2Rad * PlungeR, FallB1 * Mathf.Deg2Rad * PlungeR));
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) != 0 ? size.x : -size.x, y = (i & 2) != 0 ? size.y : -size.y, z = (i & 4) != 0 ? size.z : -size.z;
                v[i] = at + new Vector3(x * cos + z * sin, y, z * cos - x * sin);
            }
            cloudMesh = new Mesh { name = "RM waterfall's spray cloud" };
            cloudMesh.vertices = v;
            cloudMesh.triangles = new[]
            {
                0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5
            };
            cloudMesh.RecalculateBounds();

            billows = new RenderTexture(64, 64, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear)
            {
                name = "RM billows", dimension = TextureDimension.Tex3D, volumeDepth = 64, enableRandomWrite = true,
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, useMipMap = true, autoGenerateMips = false
            };
            billows.Create();
            cs.SetTexture(kCloud, "_CloudOut", billows);
            cs.Dispatch(kCloud, 16, 16, 16);
            billows.GenerateMips();
            cloudMaterial.SetTexture("_Billows", billows);
        }

        // ParticleCount quads with no positions of their own: the shader reads particle (vertex / 4) from the buffer
        static Mesh DotsMesh()
        {
            int verts = ParticleCount * 4;
            var m = new Mesh { name = "RM water's particles", indexFormat = IndexFormat.UInt32 };
            m.SetVertexBufferParams(verts, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float16, 4));
            var idx = new int[ParticleCount * 6];
            for (int p = 0, k = 0; p < ParticleCount; p++)
            {
                int a = p * 4;
                idx[k++] = a; idx[k++] = a + 2; idx[k++] = a + 1;
                idx[k++] = a + 1; idx[k++] = a + 2; idx[k++] = a + 3;
            }
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            m.SetIndexBufferParams(idx.Length, IndexFormat.UInt32);
            m.SetIndexBufferData(idx, 0, 0, idx.Length, quiet);
            var bounds = new Bounds(new Vector3(1f, 4f, 89f), new Vector3(66f, 14f, 42f));
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Length) { firstVertex = 0, vertexCount = verts, bounds = bounds }, quiet);
            m.bounds = bounds;
            return m;
        }

        // the strip 2 cm in front of the pool's walls (and the tiers' faces over its north, to 4.4 m): uv.x how soaked the
        // waterfall's spray keeps it
        Mesh ShimmerMesh()
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            const float off = .02f;
            float low = PoolLevel - .15f;
            void Strip(IList<Vector3> line, IList<Vector3> normals, float y0, float y1, Func<Vector3, float> soak)
            {
                int start = v.Count;
                for (int i = 0; i < line.Count; i++)
                {
                    var p = line[i] + normals[i] * off;
                    float s = soak(line[i]);
                    v.Add(new Vector3(p.x, y0, p.z)); n.Add(normals[i]); uv.Add(new Vector2(s, 0f));
                    v.Add(new Vector3(p.x, y1, p.z)); n.Add(normals[i]); uv.Add(new Vector2(s, 1f));
                }
                for (int i = 0; i < line.Count - 1; i++)
                {
                    int a = start + i * 2;
                    tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                    tris.Add(a + 2); tris.Add(a + 1); tris.Add(a + 3);
                }
            }
            float Soak(Vector3 p)
            {
                float b = T.Bearing(p), mid = (FallB0 + FallB1) * .5f, half = (FallB1 - FallB0) * .5f;
                float beyond = Mathf.Max(0f, Mathf.Abs(b - mid) - half);
                return Mathf.Exp(-(beyond * beyond) / 30f);
            }
            void Arc(float r, float b0, float b1, float y0, float y1, Func<Vector3, float> soak)
            {
                int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(b1 - b0) * Mathf.Deg2Rad * r / .25f));
                var line = new List<Vector3>();
                var normals = new List<Vector3>();
                for (int i = 0; i <= steps; i++)
                {
                    float b = Mathf.Lerp(b0, b1, i / (float)steps);
                    line.Add(T.P(b, r));
                    normals.Add(-T.P(b, 1f) + new Vector3(0f, 0f, T.CZ));    // toward the cage's middle
                }
                Strip(line, normals, y0, y1, soak);
            }
            float west = B.BankEndB - 360f;
            float swB = T.Bearing(new Vector3(B.PoolRimX(-1), 0f, B.PoolFaceZ)), seB = T.Bearing(new Vector3(B.PoolRimX(1), 0f, B.PoolFaceZ));
            // the board's frame (south), its face toward the north
            {
                int steps = Mathf.CeilToInt((B.PoolRimX(1) - B.PoolRimX(-1)) / .25f);
                var line = new List<Vector3>();
                var normals = new List<Vector3>();
                for (int i = 0; i <= steps; i++)
                {
                    line.Add(new Vector3(Mathf.Lerp(B.PoolRimX(1), B.PoolRimX(-1), i / (float)steps), 0f, B.PoolFaceZ));   // east to west: faces north
                    normals.Add(Vector3.forward);
                }
                Strip(line, normals, low, 0f, _ => 0f);
            }
            Arc(B.PoolFaceWest, swB, west, low, 0f, _ => 0f);
            // the bank's end wall, facing the bearings past it
            {
                var line = new List<Vector3> { T.P(west, B.PoolFaceWest), T.P(west, B.PoolFaceNorth) };
                var face = T.P(west + 90f, 1f) - new Vector3(0f, 0f, T.CZ);
                Strip(line, new List<Vector3> { face, face }, low, 0f, _ => 0f);
            }
            Arc(B.PoolFaceNorth, west, T.HahaB0, low, 0f, Soak);
            Arc(T.TierR0 - .035f, west, T.HahaB0, 0f, T.L1, Soak);
            Arc(B.PoolFaceEast, T.HahaB0, seB, low, 0f, _ => 0f);
            var m = new Mesh { name = "RM pool's walls: wet band and shimmer", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ running it

        void Update()
        {
            if (!Ready) return;
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            if (dt <= 0f) return;
            waterTime += dt;
            if (waterTime > 7200f) waterTime -= 7200f;
            PushTime();
            bool always = AlwaysRun || RunUnseen, near = always || Near();
            dotsRenderer.enabled = cloudRenderer.enabled = near;
            if (!near) return;
            if (!always && !pool.renderer.isVisible && !pond.renderer.isVisible && !fallRenderer.isVisible && !dotsRenderer.isVisible) return;
            if (Time.time - sunCheckedAt > 2f) UpdateSun();
            Movers(Time.deltaTime, StepsFor(dt) * StepSeconds);
            Simulate(dt, true);
        }

        // how many steps Simulate will take for `seconds` more (the same sum)
        int StepsFor(float seconds) => Mathf.Min(MostSteps, Mathf.FloorToInt((accum + seconds) / StepSeconds));

        bool Near()
        {
            var eye = Camera.main;
            if (eye == null) return true;
            var mid = transform.TransformPoint(new Vector3(1f, 2f, 86f));
            return (eye.transform.position - mid).sqrMagnitude < FarAway * FarAway;
        }

        void PushTime()
        {
            pool.surface.SetFloat("_WaterTime", waterTime);
            pond.surface.SetFloat("_WaterTime", waterTime);
            fallMaterial.SetFloat("_WaterTime", waterTime);
            cloudMaterial.SetFloat("_WaterTime", waterTime);
            shimmerMaterial.SetFloat("_WaterTime", waterTime);
        }

        void PushTextures()
        {
            foreach (var b in new[] { pool, pond })
            {
                b.surface.SetTexture("_State", b.stateA);
                b.surface.SetTexture("_Foam", b.foamA);
            }
            shimmerMaterial.SetTexture("_State", pool.stateA);
        }

        // the sun: toward it in the water's frame; the refracted sunbeam's slant and how far it shifts a metre down (looked
        // for again every 2 s; the validation calls it after lighting its scene)
        public void UpdateSun()
        {
            sunCheckedAt = Time.time;
            var sun = RenderSettings.sun;
            if (sun == null || !sun.isActiveAndEnabled)
            {
                if (sunLight == null || !sunLight.isActiveAndEnabled)
                {
                    sunLight = null;
                    foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional && l.isActiveAndEnabled) { sunLight = l; break; }
                }
                sun = sunLight;
            }
            var L = sun != null ? transform.InverseTransformDirection(-sun.transform.forward).normalized : new Vector3(.3f, .9f, .3f).normalized;
            if (L.y < .05f) L = new Vector3(L.x, .05f, L.z).normalized;
            // Snell: the beam going down (-L) into water of index 1.333
            const float eta = 1f / 1.333f;
            var d = -L;
            float c = L.y, k = 1f - eta * eta * (1f - c * c);
            var t = eta * d + (eta * c - Mathf.Sqrt(Mathf.Max(k, 0f))) * Vector3.up;
            float down = Mathf.Max(-t.y, .05f);
            sunOS = new Vector4(L.x, L.y, L.z, 1f / down);
            sunShift = new Vector4(t.x / down, t.z / down, 0f, 1f / down);
            pool.surface.SetVector("_SunShift", sunShift);
            pond.surface.SetVector("_SunShift", sunShift);
        }

        // what moves through the water: the crocodiles swimming (their wakes), anyone in either body (a dent that travels
        // with them; a splash of spray as they go in)
        void Movers(float realSeconds, float waterSeconds)
        {
            moverReal = realSeconds;
            moverWater = waterSeconds;
            pool.moverCount = 0;
            pond.moverCount = 0;
            seenNow.Clear();
            // a crocodile's weight on the pond: its head's small sharp dent 1.2 m ahead of its root (the wake comes from it)
            // and its body's broad one, less as it rises out for a bite or dives under it; eased in over the water's first
            // two seconds (offline, pond2.py, 16 s: the four swimming, the pond 0.9 cm rms, 10 - 14 cm by a head)
            float easeIn = Mathf.SmoothStep(0f, 1f, SimulatedSeconds / 2f);
            foreach (var c in crocs)
            {
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                var p = transform.InverseTransformPoint(c.position);
                float inWater = easeIn * Mathf.Clamp01(1f - Mathf.Abs(p.y - T.CrocFloat) / .45f);
                if (inWater <= 0f || !InPond(p.x, p.z, 0f)) continue;
                var ahead = transform.InverseTransformDirection(c.forward);
                ahead.y = 0f;
                ahead = ahead.sqrMagnitude > 1e-6f ? ahead.normalized : Vector3.forward;
                int id = c.GetInstanceID();
                AddMover(pond, id, p, .7f, -.06f * inWater);
                AddMover(pond, ~id, p + ahead * 1.2f, .25f, -.1f * inWater);
            }
            Wade(realSeconds);
            Scan(pool, new Vector3(1.05f, PoolLevel, 81f), new Vector3(31f, .7f, 10f), false);
            if (splashPending)
            {
                splashPending = false;
                AddKick(burstBody > .5f ? pond : pool, pendingSplash.x, pendingSplash.z, .45f, -.025f * pendingSplash.w);
            }
            Scan(pond, new Vector3(7.3f, PondLevel, 98f), new Vector3(11.5f, .7f, 10.5f), true);
            // gone from the water since the last frame
            goneFromWater ??= id => !seenNow.ContainsKey(id);
            wasIn.RemoveWhere(goneFromWater);
            foreach (var kv in seenNow) lastAt[kv.Key] = kv.Value;
            if (lastAt.Count > 64) { lastAt.Clear(); lastTrue.Clear(); }
        }

        void Scan(Body body, Vector3 centre, Vector3 half, bool isPond)
        {
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            counted.Clear();
            for (int i = 0; i < n; i++)
            {
                var col = hits[i];
                if (col == null || col.attachedRigidbody == null && !(col is CharacterController)) continue;
                var driver = col.GetComponentInParent<ICharacterDriver>();
                if (!(driver is Component comp) || comp == null) continue;
                int id = comp.GetInstanceID();
                if (!counted.Add(id)) continue;
                var bounds = col.bounds;
                var low = transform.InverseTransformPoint(bounds.center - new Vector3(0f, bounds.extents.y, 0f));
                var at = transform.InverseTransformPoint(comp.transform.position);
                if (low.y > body.level + .15f) continue;
                if (isPond ? !InPond(at.x, at.z, 0f) : !InPool(at.x, at.z, 0f)) continue;
                float r = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), .3f, .6f);
                AddMover(body, id, new Vector3(at.x, body.level, at.z), r, -.1f);      // its weight: a 10 cm dent round it
                if (wasIn.Add(id))
                {
                    var rb = col.attachedRigidbody;
                    if (!MaySplash(id)) continue;
                    // (a client's pawns are drawn, not simulated: how fast one falls in is measured, 12-26)
                    float down = rb != null && !rb.isKinematic ? -rb.linearVelocity.y : -IcePondSpeeds.Of(driver).y;
                    if (rb == null || rb.isKinematic && down <= 0f) down = 6f;
                    Bursts++;
                    burst = new Vector4(at.x, body.level, at.z, Mathf.Clamp(down / 6f, .55f, 1.5f));
                    BurstStrength += burst.w;
                    burstBody = isPond ? 1f : 0f;
                    AddKick(body, at.x, at.z, Mathf.Max(r, .45f), -.025f * burst.w);
                }
            }
        }

        // A body's dent goes through the water at the body's own speed in the water's time. A slow frame steps less water
        // than the time gone by (at most three steps, 1/20 s): dragging the dent the whole way through those steps would swim
        // it two, five times faster than the body goes, past the long waves' 1.5 m/s. So there it falls behind and catches
        // up after, a little quicker than the body; two metres behind it jumps.
        void AddMover(Body body, int id, Vector3 p, float radius, float depth)
        {
            var now = new Vector2(p.x, p.z);
            bool known = lastAt.TryGetValue(id, out var before);
            bool fresh = !known || (before - now).sqrMagnitude > 4f;
            var at = now;
            if (!fresh && moverReal > 0f && lastTrue.TryGetValue(id, out var wasTrue))
            {
                float reach = Mathf.Max((now - wasTrue).magnitude / moverReal * 1.3f, .5f) * moverWater;
                var to = now - before;
                if (to.sqrMagnitude > reach * reach) at = before + to.normalized * reach;
            }
            lastTrue[id] = now;
            seenNow[id] = at;
            if (body.moverCount >= MostMovers) return;
            int m = body.moverCount++;
            body.moverStart[m] = new Vector4(fresh ? at.x : before.x, fresh ? at.y : before.y, radius, depth);
            body.moverEnd[m] = new Vector4(at.x, at.y, radius, depth);
        }

        // a body striking the water: a push down by its momentum, once - what a pawn of about 60 kg falling in at 6 m/s
        // gives the water under it (a Gaussian about 0.4 m across, the water 0.4 m down moving with it): about 0.03 m a step.
        // No narrower than 0.45 m: a narrower one rings the grid's shortest waves, the floor's light in sparkling dots
        void AddKick(Body body, float x, float z, float radius, float push)
        {
            if (body.kickCount >= MostKicks) return;
            body.kicks[body.kickCount++] = new Vector4(x, z, radius, push);
        }

        // `seconds` of water: the waves in fixed steps (a slow frame slows the water rather than break it), the foam, the
        // caustics and the particles once
        void Simulate(float seconds, bool withParticles)
        {
            accum += seconds;
            int steps = 0;
            while (accum >= StepSeconds && steps < MostSteps) { accum -= StepSeconds; steps++; }
            if (steps == MostSteps) accum = 0f;
            for (int s = 0; s < steps; s++)
            {
                WaveStep(pool, s, steps);
                WaveStep(pond, s, steps);
            }
            SimulatedSeconds += steps * StepSeconds;
            foreach (var b in new[] { pool, pond })
            {
                Foam(b, seconds);
                // R1232: the light on a body's floor is worked out from its waves of this very frame, so it rests while the body
                // is out of view and is right again in the first frame that shows it (the waves and the foam go on)
                if (AlwaysRun || RunUnseen || SeenNow.Is(b.renderer)) Caustics(b);
            }
            PushTextures();
            if (withParticles) Particles(seconds);
            burst = Vector4.zero;
            frame++;
        }

        void SetBody(Body b)
        {
            cs.SetInts("_N", b.nx, b.nz);
            cs.SetVector("_Grid", b.Grid);
            cs.SetVector("_Body", new Vector4(b.level, b.floorY, 9.81f * StepSeconds * StepSeconds, b.churnStep));
            cs.SetFloat("_Wind", b.wind);
        }

        void WaveStep(Body b, int s, int steps)
        {
            SetBody(b);
            cs.SetVector("_Step", new Vector4(StepSeconds, waterTime, frame, b.foamLife));
            cs.SetVectorArray("_Taps", b.taps);
            cs.SetInt("_TapCount", b.tapCount);
            for (int m = 0; m < b.moverCount; m++)
            {
                var e = b.moverEnd[m];
                var now = Vector4.Lerp(b.moverStart[m], e, (s + 1f) / steps);
                b.movers[m] = new Vector4(now.x, now.y, e.z, now.w);
            }
            cs.SetVectorArray("_Movers", b.movers);
            cs.SetInt("_MoverCount", b.moverCount);
            // a strike pushes once, in the first step after it (kept until a frame steps the water)
            cs.SetVectorArray("_Kicks", s == 0 ? b.kicks : b.noKicks);
            cs.SetInt("_KickCount", s == 0 ? b.kickCount : 0);
            cs.SetTexture(kWaves, "_StateIn", b.stateA);
            cs.SetTexture(kWaves, "_StateOut", b.stateB);
            cs.SetTexture(kWaves, "_Info", b.info);
            cs.SetBuffer(kWaves, "_Impulse", b.impulse);
            cs.Dispatch(kWaves, (b.nx + Tile - 1) / Tile, (b.nz + Tile - 1) / Tile, 1);
            (b.stateA, b.stateB) = (b.stateB, b.stateA);
            if (s == 0) b.kickCount = 0;
        }

        void Foam(Body b, float dt)
        {
            SetBody(b);
            SetStirs(b == pond);
            cs.SetVector("_Step", new Vector4(dt, waterTime, frame, b.foamLife));
            cs.SetTexture(kFoam, "_Info", b.info);
            cs.SetTexture(kFoam, "_Flow", b.flow);
            cs.SetTexture(kFoam, "_FoamIn", b.foamA);
            cs.SetTexture(kFoam, "_FoamOut", b.foamB);
            cs.Dispatch(kFoam, (b.nx + 7) / 8, (b.nz + 7) / 8, 1);
            (b.foamA, b.foamB) = (b.foamB, b.foamA);
        }

        void Caustics(Body b)
        {
            SetBody(b);
            cs.SetVector("_Step", new Vector4(StepSeconds, waterTime, frame, b.foamLife));
            cs.SetVector("_Sun", sunOS);
            cs.SetTexture(kCaustics, "_StateIn", b.stateA);
            cs.SetTexture(kCaustics, "_Info", b.info);
            cs.SetTexture(kCaustics, "_CausticOut", b.caustic);
            cs.Dispatch(kCaustics, (b.nx + 7) / 8, (b.nz + 7) / 8, 1);
        }

        void Particles(float dt)
        {
            cs.SetVector("_Counts", Counts);
            SetStirs(true);
            SetJets();
            cs.SetVector("_Fall", new Vector4(BrinkR, SheetTop, BrinkSpeed, BrinkDown));
            cs.SetVector("_Fall2", new Vector4(FallB0, FallB1, FallTime, Discharge));
            cs.SetVector("_Plunge", new Vector4(PlungeR, 1f, 3.4f, 4f));
            cs.SetVector("_Slab", Slab);
            cs.SetVector("_PoolGrid", pool.Grid);
            cs.SetVector("_PondGrid", pond.Grid);
            cs.SetInts("_Sizes", pool.nx, pool.nz, pond.nx, pond.nz);
            cs.SetVector("_Levels", new Vector4(pool.level, pond.level, pool.floorY, pond.floorY));
            cs.SetVector("_Grates", new Vector4(GratesX[0], GratesX[1], B.PoolFaceZ, GrateHalf));
            cs.SetVector("_PondSpan", new Vector4(T.PoolB0, T.PoolB1, BrinkR, T.TierR1));
            cs.SetVector("_Burst", burst);
            cs.SetFloat("_BurstBody", burstBody);
            cs.SetVector("_Clock", new Vector4(dt, waterTime, frame, 0f));
            cs.SetFloat("_Coping", B.PoolCopingTop);
            cs.SetFloat("_NorthFace", B.PoolFaceNorth);
            cs.SetFloat("_Seeding", seeding ? 1f : 0f);
            cs.SetVector("_RockSpan", RoyalMenagerieWaterCourse.RockSpan);
            cs.SetVector("_CourseSpan", RoyalMenagerieWaterCourse.Span);
            cs.SetInt("_StrikeCount", course.StrikeCount);
            cs.SetTexture(kParticles, "_Rocks", course.Rocks);
            cs.SetTexture(kParticles, "_Course", course.Course);
            cs.SetTexture(kParticles, "_Land", course.Land);
            cs.SetBuffer(kParticles, "_Strikes", course.Strikes);
            cs.SetTexture(kParticles, "_PoolState", pool.stateA);
            cs.SetTexture(kParticles, "_PondState", pond.stateA);
            cs.SetTexture(kParticles, "_PoolInfo", pool.info);
            cs.SetTexture(kParticles, "_PondInfo", pond.info);
            cs.SetTexture(kParticles, "_PoolFlow", pool.flow);
            cs.SetTexture(kParticles, "_PondFlow", pond.flow);
            cs.SetBuffer(kParticles, "_PoolImpulse", pool.impulse);
            cs.SetBuffer(kParticles, "_PondImpulse", pond.impulse);
            cs.SetBuffer(kParticles, "_Particles", particles);
            cs.Dispatch(kParticles, (ParticleCount + 255) / 256, 1, 1);
        }

        // run the water `seconds` now (a frame every 1/30 s; the flecks strewn at the first), as the level loads
        public void Warm(float seconds)
        {
            if (!Ready) return;
            const float frameStep = 1f / 30f;
            seeding = true;
            for (float t = 0f; t < seconds; t += frameStep)
            {
                waterTime += frameStep;
                Simulate(frameStep, true);
                seeding = false;
            }
            PushTime();
        }

        // ------------------------------------------------------------------ for the validation

        public struct Numbers
        {
            public int spray, drops, flecks, mist;
            public float highestSpray, waveRms, waveMax, foamMean, pondWaveRms;
            public int poolTaps, pondTaps;
            public float poolFit, pondFit, poolLongDepth, pondLongDepth, poolMaxSymbol;
            public string profile;
        }

        public Numbers Measure()
        {
            var r = new Numbers();
            if (!Ready) return r;
            var data = new float[ParticleCount * ParticleStride / 4];
            particles.GetData(data);
            r.highestSpray = float.NegativeInfinity;
            for (int i = 0; i < ParticleCount; i++)
            {
                int o = i * 12;
                if (data[o + 3] >= data[o + 7]) continue;          // age >= life
                if (i < SprayCount) { r.spray++; r.highestSpray = Mathf.Max(r.highestSpray, data[o + 1]); }
                else if (i < SprayCount + DropCount) r.drops++;
                else if (i < SprayCount + DropCount + FleckCount) r.flecks++;
                else if (i < ParticleCount - CrocDrops) r.mist++;
            }
            (r.waveRms, r.waveMax) = Waves(pool);
            (r.pondWaveRms, _) = Waves(pond);
            var foam = AsyncGPUReadback.Request(pool.foamA);
            foam.WaitForCompletion();
            if (!foam.hasError)
            {
                var f = foam.GetData<float>();
                double sum = 0;
                int n = 0;
                for (int k = 0; k < f.Length; k++) if (pool.water[k]) { sum += f[k]; n++; }
                r.foamMean = n > 0 ? (float)(sum / n) : 0f;
            }
            r.poolTaps = pool.tapCount; r.pondTaps = pond.tapCount;
            r.poolFit = pool.fitError; r.pondFit = pond.fitError;
            r.poolLongDepth = pool.longWaveDepth; r.pondLongDepth = pond.longWaveDepth;
            r.poolMaxSymbol = pool.maxSymbol;
            r.profile = Profile();
            return r;
        }

        // The pool along the fall's middle bearing, from 4 m in front of where the sheet strikes to the wall: the churn, the
        // foam and the wave (cm) as the GPU holds them (12-21 night: the boil did not show in front of the sheet)
        string Profile()
        {
            var info = AsyncGPUReadback.Request(pool.info);
            var foam = AsyncGPUReadback.Request(pool.foamA);
            var state = AsyncGPUReadback.Request(pool.stateA);
            info.WaitForCompletion();
            foam.WaitForCompletion();
            state.WaitForCompletion();
            if (info.hasError || foam.hasError || state.hasError) return " (no readback)";
            var fi = info.GetData<float>();
            var ff = foam.GetData<float>();
            var fs = state.GetData<float>();
            float a = (FallB0 + FallB1) * .5f * Mathf.Deg2Rad;
            var sb = new System.Text.StringBuilder();
            for (float rr = PlungeR - 4f; rr < B.PoolFaceNorth; rr += .5f)
            {
                float x = rr * Mathf.Sin(a), z = T.CZ + rr * Mathf.Cos(a);
                int i = Mathf.FloorToInt((x - pool.x0) / pool.cell), j = Mathf.FloorToInt((z - pool.z0) / pool.cell);
                if (i < 0 || j < 0 || i >= pool.nx || j >= pool.nz) continue;
                int k = j * pool.nx + i;
                if (k * 4 + 3 >= fi.Length || k >= ff.Length || k * 2 >= fs.Length) continue;
                sb.Append(" r").Append(rr.ToString("F1")).Append(' ').Append(fi[k * 4 + 3].ToString("F2")).Append('/')
                  .Append(ff[k].ToString("F2")).Append('/').Append((fs[k * 2] * 100f).ToString("F1"));
            }
            return sb.ToString();
        }

        static (float rms, float max) Waves(Body b)
        {
            var req = AsyncGPUReadback.Request(b.stateA);
            req.WaitForCompletion();
            if (req.hasError) return (0f, 0f);
            var d = req.GetData<float>();
            double sum = 0;
            float max = 0f;
            int n = 0;
            for (int k = 0; k < b.water.Length && k * 2 < d.Length; k++)
            {
                if (!b.water[k]) continue;
                float h = d[k * 2];
                sum += h * h;
                max = Mathf.Max(max, Mathf.Abs(h));
                n++;
            }
            return (n > 0 ? (float)Math.Sqrt(sum / n) : 0f, max);
        }

        // `frames` frames of 1/60 s solved now and waited for: the water's own cost (ms a frame, the drawing not counted), and
        // how the validation lets a splash play out between two pictures
        public float TimeFrames(int frames)
        {
            if (!Ready || frames <= 0) return 0f;
            AsyncGPUReadback.Request(particles, ParticleStride, 0).WaitForCompletion();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < frames; i++)
            {
                waterTime += 1f / 60f;
                PushTime();
                Movers(1f / 60f, StepsFor(1f / 60f) * StepSeconds);
                Simulate(1f / 60f, true);
            }
            AsyncGPUReadback.Request(particles, ParticleStride, 0).WaitForCompletion();
            return (float)watch.Elapsed.TotalMilliseconds / frames;
        }

        // a splash as if someone fell in at `at` (the validation's picture of one)
        public void Splash(Vector3 at, float strength)
        {
            var p = transform.InverseTransformPoint(at);
            bool isPond = InPond(p.x, p.z, 0f);
            var body = isPond ? pond : pool;
            burst = new Vector4(p.x, body.level, p.z, strength);
            burstBody = isPond ? 1f : 0f;
            pendingSplash = new Vector4(p.x, body.level, p.z, strength);
            splashPending = true;
            lastAt.Remove(-7);
        }

        void OnDestroy()
        {
            Ready = false;
            particles?.Release();
            foreach (var b in new[] { pool, pond })
            {
                if (b == null) continue;
                b.impulse?.Release();
                foreach (var t in new[] { b.stateA, b.stateB, b.foamA, b.foamB, b.caustic })
                    if (t != null) { t.Release(); Gone(t); }
                Gone(b.info);
                Gone(b.flow);
                Gone(b.surface);
                Gone(b.mesh);
            }
            if (billows != null) { billows.Release(); Gone(billows); }
            course?.Release();
            Gone(fallMaterial);
            Gone(cloudMaterial);
            Gone(dotsMaterial);
            Gone(shimmerMaterial);
            Gone(fallMesh);
            Gone(cloudMesh);
            Gone(dotsMesh);
            Gone(shimmerMesh);
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
