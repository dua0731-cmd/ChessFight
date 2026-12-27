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
        // R1120 12-21: the pond's open water, solved (RoyalIcePondWater), on the builder's frame, after the models
        static readonly Action<RoyalIcePondDressing> PondWater = d =>
        {
            var frame = d.transform.Find(RoyalIcePondBuilder.FrameName) ?? d.transform;
            RoyalIcePondWater.Make(frame);
        };
    }

    // R1120 12-21 · the royal ice pond's open water. The user: "이제 물을 표현을 할건데 수학적으로 계산해서 사용을 할거야 예
    // 천수 방정식 입자 25만개 등이런 수학적계산을 사용해서 이 맵이랑 가장 잘 어울리는 물 표현을 만들어". The knight stables'
    // chute water (KnightStablesFlume, R1072 12-17: "천수방정식과 입자 25만개") made into a cold, deep, still pond with things
    // moving in it (the files beside each other in Resources/RoyalIcePond/Water):
    //  - IP_PondSWE.compute solves the shallow water equations over the pond (352 x 352 cells of 25 cm over 88 m, the ice
    //    band, the jetty, the island and the bank wall as reflecting walls): the paddle wheels under the pavilion drive the
    //    floes' two rings the opposite ways round (the shear between them sheds eddies), every floe presses its draft into
    //    the surface and drags the water under it along (deeper on the side it tips to: tipping sends out waves), a closed saw
    //    strip's slab presses its own (as it tips under, the water gulps in over it and rings out), a pawn that falls in
    //    makes a crater and white water that ring out across the pond and back off the ice; the wind's stress. It carries
    //    slush (shed by the ice edges - most on the windward side - by the cut strips and the grinding floes; thickened where
    //    the currents converge, melting slowly) and white water, and moves 250,000 particles: slush grains riding the
    //    current and the wind, piling against the ice edges; bubbles; spray.
    //  - IP_PondWater.shader draws the solved surface (cold water's absorption along the path through it, refraction,
    //    fresnel sky, glint, wind ripples in gusts carried by the current and killed by slush, slush and white water).
    //  - IP_PondParticles.shader draws the particles from their buffer, one quad each.
    // It replaces the grey box's flat "IP pond water" picture (its renderer is turned off; the water's kill volume, pools and
    // splash are the builder's and stay). A picture only: no collider, no force on anyone, nothing on the network - each
    // machine solves its own; the floes and strips it reads move on ObstacleClock. A machine without compute shaders (a server
    // in batch mode) keeps the flat picture. Warm() runs it WarmSeconds as the section loads so the currents are going.
    // 12-21, the user: "지금 기포가 엄청 떨리는데 이유 찾고 수정 후 파도가 칠 때 같이 상호작용 하게 해" and "여기 빙판 발판 물과
    // 상호작용만 좀 더". The shaking had two causes: every grain and bubble took a fresh random step each frame (about 7 and
    // 11 mm: the eddies under the grid's size) - now a smooth swirl that changes slowly; and they were drawn on the solved
    // surface while the sheet draws flat triangles between its vertices 0.5 m apart, so in a wave's trough they went under it
    // and blinked - now on the sheet as drawn. They ride the waves (heaved, tipped, swung; carried on), what floats shoulders
    // them aside (they pile at a floe's bow), a floe under way breaks white water along its leading side, and each floe's
    // model rides the water under it (FloesRide - the floe itself and its collider stay on the clock). Batch runs log how
    // much the drawn grains shake (Shake).
    [DisallowMultipleComponent]
    public sealed class RoyalIcePondWater : MonoBehaviour
    {
        public const int Cells = 352, ParticleCount = 250_000, SlushParticles = 150_000, BubbleParticles = 50_000, ParticleStride = 48;
        public const float Size = 88f, Depth = 1.4f, Half = 44f;   // = IP_PondCommon.hlsl's IP_HALF, IP_DEPTH
        public const float SheetStep = .5f;                         // the drawn grid's spacing (= IP_PondCommon.hlsl's IP_SHEET_STEP)
        // How far (cells) the drawn sheet runs on under walls, where the solver keeps still water: 12-21 the ice band's broken
        // edges stand up to 0.5 m in from its collider and its boxes beside the lane poke 0.66 m into the moat - with one
        // cell the pond's floor showed through there.
        const int SheetReach = 3;
        public const float FloeDraft = .36f, SlabDraft = .55f;     // ice floats 0.9 under: 0.4 m floes, 0.6 m band slabs
        public const float PaddleBand = 1.4f, PaddleRate = .25f;    // the rings' bands' half width (m), how hard they are driven (1/s)
        public const float WaterFollows = .5f;                      // the paddles drive the water at half the floes' speed (12-21: at
                                                                    // their full speed the shear between the rings raised 10 cm eddies)
        public const float Damp = .06f;                             // 1/s: waves die over half a minute
        public const float WarmSeconds = 8f, WarmFrame = 1f / 20f, WarmParticles = 5f;
        public const float FloeSoft = .35f, SlabSoft = .3f, PawnSoft = .25f;   // how soft their edges press the surface (m)
        public static readonly Vector2 WindFrom = new Vector2(-.8f, .6f);   // the wind blows from the north west (towards x+, z-)
        public const float WindSpeed = 3.5f;                       // m/s over the pond
        public static bool On = true;
        const string Folder = "RoyalIcePond/Water/", MoatWater = "PawnRushMiniGames/Early/R502/PR_Early_MoatWater";
        const float MaxSpeed = 2f, Courant = .4f, FarAway = 160f, LongestFrame = 1f / 20f;
        const float JumpDistance = .3f;     // a floe that moves this far in one frame jumped (they go 0.8 m/s)
        const int MostSubsteps = 8, Obstacles = 82;

        ComputeShader cs;
        RenderTexture qa, qb, sa, sb, push, pushWas, gen, edges;
        Texture2D mask;
        byte[] wetCells;                   // the mask (1 byte a cell), kept for the drawn sheet
        ComputeBuffer particles, stats, reseatBy;   // reseatBy: what a reseat would add to the water, given back evenly
        Material water, dots;
        Mesh sheetMesh, dotsMesh;
        MeshRenderer sheet, dotsRenderer;
        int kClear, kEdges, kPaint, kStep, kSlush, kParticles, kStats, kReseat, kReseatSum, kProbe;
        float dx, dtMax, simTime;
        uint frame;
        Transform pond;                    // the builder's frame
        readonly Vector4[] obA = new Vector4[Obstacles], obB = new Vector4[Obstacles], obC = new Vector4[Obstacles], obD = new Vector4[Obstacles];
        int obCount;
        PondFloe[] floes = Array.Empty<PondFloe>();
        IceSawStrip[] strips = Array.Empty<IceSawStrip>();
        readonly Dictionary<PondFloe, Vector3> floeWas = new Dictionary<PondFloe, Vector3>();
        readonly Dictionary<IceSawStrip, float> stripWas = new Dictionary<IceSawStrip, float>();
        readonly Dictionary<int, float> pawnIn = new Dictionary<int, float>();      // a pawn's root -> when it fell in
        readonly Dictionary<int, Bounds> pawnsNow = new Dictionary<int, Bounds>();
        readonly Dictionary<int, Vector3> pawnVel = new Dictionary<int, Vector3>();
        readonly Collider[] hits = new Collider[64];
        readonly Collider[] wide = new Collider[512];    // the whole pond: its ice, piers and floes too

        public bool Ready { get; private set; }
        // 12-22: what the saws' broken ice (RoyalIcePondSaws) floats on - the solved surface over its bed, what presses on it
        public Texture State => qa;
        public Texture Push => push;
        public static bool RunUnseen;      // the checks: run whether or not a camera sees it
        EaveSnow sweep;
        // white water along a floe's leading side at 0.8 m/s (1/s). 12-22, the user: "빙판이 움직일 때 주변에 흰색 기포가
        // 있는데 이걸 약간만 해주고 흰색 기포 그래픽을 더 좋게 해" - 0.45 kept the white water round every floe going by at
        // some 0.6, which threw spray and bubbles all the time: now a few loose bubbles along the bow (IP_PondWater's
        // Froth, and at the waterline of what floats) and no spray.
        public const float FloeBow = .16f, FloeSlush = .004f;
        int[] floeSlot = Array.Empty<int>();   // a floe (in floes) -> its place in what floats this frame (-1: none)
        int floesAdded;
        ComputeBuffer probe;                   // what Probe reads under the floes (null: no readback on this machine)
        readonly Vector4[] probeGot = new Vector4[Obstacles];
        float probeAt = -10f, lookForRiders;
        bool probing;
        Rider[] riders;                        // null until the floes' models are found
        float volumeAtStart, nextLog;
        bool jumped, stale;                 // something floating jumped this frame / the water was not run last frame
        double clockWas = double.NaN;
        public int Reseats { get; private set; }
        public int InWater { get; private set; }    // pawns the water feels now
        public float SimulatedSeconds { get; private set; }
        public int WetCells { get; private set; }

        public static RoyalIcePondWater Make(Transform frame)
        {
            if (!On) return null;
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.Log("[왕실 얼음 연못 물] 계산 셰이더를 못 쓰는 기기: 회색 상자 물 그대로");
                return null;
            }
            var compute = Resources.Load<ComputeShader>(Folder + "IP_PondSWE");
            var surface = Resources.Load<Shader>(Folder + "IP_PondWater");
            var spots = Resources.Load<Shader>(Folder + "IP_PondParticles");
            if (compute == null || surface == null || spots == null || !surface.isSupported || !spots.isSupported)
            {
                Debug.LogWarning("[왕실 얼음 연못 물] Resources/" + Folder + " 셰이더가 없거나 안 됨: 회색 상자 물 그대로");
                return null;
            }
            // a kernel that did not compile would run the water from garbage (12-21: Clear lost its numthreads - 140 cm waves)
            foreach (var kernel in new[] { "Clear", "Edges", "Paint", "Step", "Slush", "Particles", "Stats", "Reseat", "ReseatSum", "Probe" })
                if (!compute.HasKernel(kernel) || !compute.IsSupported(compute.FindKernel(kernel)))
                {
                    Debug.LogWarning("[왕실 얼음 연못 물] 계산 셰이더의 " + kernel + "이(가) 컴파일되지 않음: 회색 상자 물 그대로");
                    return null;
                }
            var go = new GameObject("IP pond water (solved)");
            go.transform.SetParent(frame, false);
            go.transform.localPosition = new Vector3(T.C.x - Half, T.WaterY, T.C.y - Half);
            go.transform.localRotation = Quaternion.identity;
            var w = go.AddComponent<RoyalIcePondWater>();
            var started = System.Diagnostics.Stopwatch.StartNew();
            w.pond = frame;
            w.Init(compute, surface, spots);
            long maskMs = started.ElapsedMilliseconds;
            w.Warm(WarmSeconds);
            // the grey box's flat water picture
            foreach (var r in frame.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "IP pond water") r.enabled = false;
            var n = w.Measure();
            string cost = Application.isEditor || Debug.isDebugBuild ? w.Profile() : "";
            Debug.Log("[왕실 얼음 연못 물] 천수방정식 " + Cells + "×" + Cells + "칸(물 " + w.WetCells + "칸) · 입자 " + ParticleCount / 10000
                      + "만 개 · " + WarmSeconds + "초 미리 돌림 (" + started.ElapsedMilliseconds + " ms, 벽 찾기 " + maskMs + " ms) — 얼음 조각 "
                      + w.floes.Length + " · 톱 띠 " + w.strips.Length + ", 부피 변화 " + (n.volume - w.volumeAtStart).ToString("0.000")
                      + " m³(보존), " + w.Waves(n) + ", 살얼음 알갱이 "
                      + n.grains + " · 거품 " + n.bubbles + " · 물보라 " + n.spray + cost);
            return w;
        }

        void Init(ComputeShader shader, Shader surface, Shader spots)
        {
            cs = shader;
            dx = Size / Cells;
            dtMax = Courant * dx / (Mathf.Sqrt(9.81f * Depth) + MaxSpeed);
            kClear = cs.FindKernel("Clear");
            kEdges = cs.FindKernel("Edges");
            kPaint = cs.FindKernel("Paint");
            kStep = cs.FindKernel("Step");
            kSlush = cs.FindKernel("Slush");
            kParticles = cs.FindKernel("Particles");
            kStats = cs.FindKernel("Stats");
            kReseat = cs.FindKernel("Reseat");
            kReseatSum = cs.FindKernel("ReseatSum");
            kProbe = cs.FindKernel("Probe");
            qa = Grid(RenderTextureFormat.ARGBFloat, "IP pond water A");
            qb = Grid(RenderTextureFormat.ARGBFloat, "IP pond water B");
            sa = Grid(RenderTextureFormat.RGFloat, "IP pond slush A");
            sb = Grid(RenderTextureFormat.RGFloat, "IP pond slush B");
            push = Grid(RenderTextureFormat.ARGBFloat, "IP pond what floats");
            pushWas = Grid(RenderTextureFormat.ARGBFloat, "IP pond what floated");
            gen = Grid(RenderTextureFormat.ARGBHalf, "IP pond what is made");
            edges = Grid(RenderTextureFormat.ARGBHalf, "IP pond the ice's edges");
            mask = Walls();
            particles = new ComputeBuffer(ParticleCount, ParticleStride);
            particles.SetData(new float[ParticleCount * ParticleStride / 4]);   // all dead: born where the slush is
            stats = new ComputeBuffer(3, 16);
            reseatBy = new ComputeBuffer(1, 16);
            floes = pond.GetComponentsInChildren<PondFloe>(true);
            floeSlot = new int[floes.Length];
            if (SystemInfo.supportsAsyncGPUReadback && floes.Length > 0) probe = new ComputeBuffer(Obstacles, 16);
            strips = pond.GetComponentsInChildren<IceSawStrip>(true);
            sweep = pond.GetComponentInChildren<EaveSnow>(true);
            if (sweep != null)
            {
                var found = new List<Transform>();
                foreach (var p in sweep.Paddles) if (p != null) found.Add(p);
                wheels = found.ToArray();
            }

            cs.SetInt("_N", Cells);
            cs.SetInt("_EmitCount", 0);
            cs.SetVectorArray("_EmA", emA);
            cs.SetVectorArray("_EmB", emB);
            cs.SetVectorArray("_EmC", emC);
            cs.SetVectorArray("_EmD", emD);
            cs.SetFloat("_Dx", dx);
            cs.SetFloat("_Damp", Damp);
            // the wind's stress (rho_air C_d U^2 / rho_water) and the grains' windage (3 % of the wind)
            var windTo = -WindFrom.normalized;
            float tau = 1.3f * 1.3e-3f * WindSpeed * WindSpeed / 1000f;
            cs.SetVector("_Wind", new Vector4(windTo.x * tau, windTo.y * tau, windTo.x * WindSpeed * .03f, windTo.y * WindSpeed * .03f));
            cs.SetVector("_Rings", new Vector4(T.RingR[0], T.RingV[0] * WaterFollows, T.RingR[1], T.RingV[1] * WaterFollows));
            cs.SetVector("_RingSpec", new Vector4(Half, Half, PaddleBand, PaddleRate));
            cs.SetInt("_ParticleCount", ParticleCount);
            cs.SetInt("_SlushCount", SlushParticles);
            cs.SetInt("_BubbleEnd", SlushParticles + BubbleParticles);
            cs.SetInt("_ObstacleCount", 0);
            cs.SetVectorArray("_ObA", obA);
            cs.SetVectorArray("_ObB", obB);
            cs.SetVectorArray("_ObC", obC);
            cs.SetVectorArray("_ObD", obD);
            foreach (var k in new[] { kClear, kEdges, kPaint, kStep, kSlush, kParticles, kStats, kReseat, kReseatSum })
                cs.SetTexture(k, "_Mask", mask);
            cs.SetTexture(kEdges, "_EdgeOut", edges);
            cs.Dispatch(kEdges, Groups(Cells), Groups(Cells), 1);
            cs.SetTexture(kSlush, "_Edge", edges);
            // the water at rest under what floats now (no wave from the floes appearing)
            FindFloating(0f);
            Paint();
            foreach (var (q, s) in new[] { (qa, sa), (qb, sb) })
            {
                cs.SetTexture(kClear, "_Qrw", q);
                cs.SetTexture(kClear, "_SlushOut", s);
                cs.SetTexture(kClear, "_Push", push);
                cs.SetTexture(kClear, "_Edge", edges);
                cs.Dispatch(kClear, Groups(Cells), Groups(Cells), 1);
            }

            Ready = true;
            volumeAtStart = Measure().volume;
            Ready = false;

            water = new Material(surface) { name = "IP pond water (solved)" };
            var moat = Resources.Load<Material>(MoatWater);
            if (moat != null) water.SetTexture("_WaveMap", moat.GetTexture("_WaveMap"));
            water.SetVector("_PondSize", new Vector4(Size, Cells, Depth, 0f));
            water.SetVector("_WindDir", new Vector4(windTo.x, windTo.y, WindSpeed, 0f));
            water.SetTexture("_State", qa);
            water.SetTexture("_Slush", sa);
            water.SetTexture("_Push", push);
            water.SetTexture("_Mask", mask);
            dots = new Material(spots) { name = "IP pond slush, bubbles and spray" };
            dots.SetFloat("_SlushCount", SlushParticles);
            dots.SetFloat("_BubbleEnd", SlushParticles + BubbleParticles);
            dots.SetBuffer("_Particles", particles);
            sheetMesh = SheetMesh();
#if UNITY_EDITOR
            if (Application.isBatchMode) DumpMask();
#endif
            dotsMesh = DotsMesh();
            sheet = Child("IP pond water sheet", sheetMesh, water);
            dotsRenderer = Child("IP pond slush and spray", dotsMesh, dots);
            lookForRiders = Time.time + RideAfter;
            Ready = true;
        }

        static int Groups(int cells) => (cells + 7) / 8;

#if UNITY_EDITOR
        // Batch runs (the pictures, the checks) leave the mask as a picture, north up: water blue, walls black, walls the
        // drawn sheet runs over green - Logs/ip_water_mask.png.
        void DumpMask()
        {
            var img = new Texture2D(Cells, Cells, TextureFormat.RGBA32, false);
            var px = new Color32[Cells * Cells];
            int n = Mathf.RoundToInt(Size / SheetStep);
            for (int j = 0; j < Cells; j++)
                for (int i = 0; i < Cells; i++)
                {
                    int qi = Mathf.Min(n - 1, (int)((i + .5f) * dx / SheetStep)), qj = Mathf.Min(n - 1, (int)((j + .5f) * dx / SheetStep));
                    px[j * Cells + i] = wetCells[j * Cells + i] > 127 ? new Color32(40, 90, 170, 255)
                        : SheetNear((qi + .5f) * SheetStep, (qj + .5f) * SheetStep) ? new Color32(60, 190, 90, 255) : new Color32(0, 0, 0, 255);
                }
            img.SetPixels32(px);
            var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/ip_water_mask.png"));
            System.IO.File.WriteAllBytes(path, img.EncodeToPNG());
            Object.DestroyImmediate(img);
        }
#endif

        RenderTexture Grid(RenderTextureFormat format, string label)
        {
            var t = new RenderTexture(Cells, Cells, 0, format, RenderTextureReadWrite.Linear)
            {
                name = label, enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                useMipMap = false, autoGenerateMips = false
            };
            t.Create();
            return t;
        }

        // Which cells are water: inside the bank wall's inner face and not where something standing still (the ice band, the
        // jetty, the island's lattice, the bank wall, piers) crosses the water's level. What moves on the clock (floes, the saw
        // strips' slabs, the carousel) is no wall: the solver feels those as pressure (Obstacles).
        // The brash floating off the ice band's natural edges (no colliders; ip_saws.py writes their waterlines to
        // Resources/RoyalIcePond/brash.txt: frame x, z, half sizes, the long axis): walls too, so the water and its slush
        // go round them. Returns how many wet cells they took.
        int Brash(byte[] px)
        {
            var file = Resources.Load<TextAsset>("RoyalIcePond/brash");
            if (file == null) return 0;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            int taken = 0;
            foreach (var raw in file.text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var v = line.Split(' ');
                if (v.Length < 6) continue;
                float bx = float.Parse(v[0], inv), bz = float.Parse(v[1], inv), rx = float.Parse(v[2], inv) * .9f,
                      rz = float.Parse(v[3], inv) * .9f, ax = float.Parse(v[4], inv), az = float.Parse(v[5], inv);
                float reach = Mathf.Max(rx, rz);
                int i0 = Mathf.Max(0, Mathf.FloorToInt((bx - reach - (T.C.x - Half)) / dx)), i1 = Mathf.Min(Cells - 1, Mathf.CeilToInt((bx + reach - (T.C.x - Half)) / dx));
                int j0 = Mathf.Max(0, Mathf.FloorToInt((bz - reach - (T.C.y - Half)) / dx)), j1 = Mathf.Min(Cells - 1, Mathf.CeilToInt((bz + reach - (T.C.y - Half)) / dx));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float x = T.C.x - Half + (i + .5f) * dx - bx, z = T.C.y - Half + (j + .5f) * dx - bz;
                        float u = (x * ax + z * az) / rx, w = (-x * az + z * ax) / rz;
                        if (u * u + w * w > 1f || px[j * Cells + i] == 0) continue;
                        px[j * Cells + i] = 0;
                        taken++;
                    }
            }
            return taken;
        }

        Texture2D Walls()
        {
            Physics.SyncTransforms();
            var tex = new Texture2D(Cells, Cells, TextureFormat.R8, false, true)
            {
                name = "IP pond water mask", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            var px = new byte[Cells * Cells];
            var half = new Vector3(dx * .5f, .04f, dx * .5f) * .98f;
            var rot = pond.rotation;
            float rIn = T.RBank - .3f;
            int wet = 0;
            for (int j = 0; j < Cells; j++)
                for (int i = 0; i < Cells; i++)
                {
                    float x = T.C.x - Half + (i + .5f) * dx, z = T.C.y - Half + (j + .5f) * dx;
                    if (new Vector2(x - T.C.x, z - T.C.y).sqrMagnitude > rIn * rIn) continue;
                    var at = pond.TransformPoint(new Vector3(x, T.WaterY, z));
                    int n = Physics.OverlapBoxNonAlloc(at, half, hits, rot, ~0, QueryTriggerInteraction.Ignore);
                    bool solid = false;
                    for (int k = 0; k < n && !solid; k++)
                    {
                        var c = hits[k];
                        if (c == null || c.GetComponentInParent<RampartMover>() != null) continue;
                        if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;   // anyone in it
                        if (c.GetComponentInParent<ICharacterDriver>() != null) continue;                // ... on a client too (a puppet: kinematic)
                        solid = true;
                    }
                    if (solid) continue;
                    px[j * Cells + i] = 255;
                    wet++;
                }
            wet -= Brash(px);
            WetCells = wet;
            wetCells = px;
            tex.SetPixelData(px, 0);
            tex.Apply(false, true);
            return tex;
        }

        MeshRenderer Child(string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
            return r;
        }

        // a quad of the drawn sheet centred at (x, z) (the grid's metres) is drawn when water is within SheetReach cells
        bool SheetNear(float x, float z)
        {
            int ci = Mathf.FloorToInt(x / dx), cj = Mathf.FloorToInt(z / dx);
            int i0 = Mathf.Clamp(ci - SheetReach, 0, Cells - 1), i1 = Mathf.Clamp(ci + SheetReach, 0, Cells - 1);
            int j0 = Mathf.Clamp(cj - SheetReach, 0, Cells - 1), j1 = Mathf.Clamp(cj + SheetReach, 0, Cells - 1);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    if (wetCells[j * Cells + i] > 127) return true;
            return false;
        }

        // the grid the surface is drawn on: a vertex every SheetStep, only where a quad is near water; the shader lifts it
        Mesh SheetMesh()
        {
            int n = Mathf.RoundToInt(Size / SheetStep);
            var v = new Vector3[(n + 1) * (n + 1)];
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                    v[i * (n + 1) + j] = new Vector3(i * SheetStep, 0f, j * SheetStep);
            var t = new List<int>(n * n * 6);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (!SheetNear((i + .5f) * SheetStep, (j + .5f) * SheetStep)) continue;
                    int a = i * (n + 1) + j, b = a + 1, c = a + n + 1, d = c + 1;   // b along z, c along x
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(c); t.Add(b); t.Add(d);
                }
            var m = new Mesh { name = "IP pond water sheet", indexFormat = IndexFormat.UInt32 };
            m.vertices = v;
            m.SetTriangles(t, 0, false);
            m.bounds = new Bounds(new Vector3(Half, 0f, Half), new Vector3(Size, 3f, Size));
            return m;
        }

        // ParticleCount quads with no positions of their own: the shader reads particle (vertex / 4) from the buffer
        Mesh DotsMesh()
        {
            int verts = ParticleCount * 4;
            var m = new Mesh { name = "IP pond particles", indexFormat = IndexFormat.UInt32 };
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
            var bounds = new Bounds(new Vector3(Half, 1f, Half), new Vector3(Size, 6f, Size));
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Length) { firstVertex = 0, vertexCount = verts, bounds = bounds }, quiet);
            m.bounds = bounds;
            return m;
        }

        // ------------------------------------------------------------------ what floats on it

        // the pond's frame (x, z) -> the grid's metres
        static Vector2 Grid(Vector3 local) => new Vector2(local.x - (T.C.x - Half), local.z - (T.C.y - Half));

        // `bow`: white water along its leading side as it goes (1/s; 12-21, the floes)
        void Add(Vector2 mid, Vector2 along, float halfAlong, float halfAcross, float head, float drag, Vector2 vel, Vector2 headSlope,
                 float foam, float slush, float soft, float bow = 0f)
        {
            if (obCount >= Obstacles) return;
            obA[obCount] = new Vector4(mid.x, mid.y, halfAlong, halfAcross);
            obB[obCount] = new Vector4(along.x, along.y, head, drag);
            obC[obCount] = new Vector4(vel.x, vel.y, headSlope.x, headSlope.y);
            obD[obCount] = new Vector4(foam, slush, soft, bow);
            obCount++;
        }

        void FindFloating(float frameDt)
        {
            obCount = 0;
            double now = ObstacleClock.Now;
            // the clock set (the pictures, a late join's sync) or the water not run while out of sight: what floats jumped
            if (frameDt > 0f && (stale || !double.IsNaN(clockWas) && Math.Abs(now - clockWas - frameDt) > .25)) jumped = true;
            clockWas = now;
            stale = false;
            float inv = frameDt > 1e-4f ? 1f / frameDt : 0f;
            // the floes first (Probe reads the first floesAdded of what floats)
            for (int fi = 0; fi < floes.Length; fi++)
            {
                var f = floes[fi];
                floeSlot[fi] = -1;
                if (f == null || obCount >= Obstacles) continue;
                floeSlot[fi] = obCount;
                var t = f.transform;
                var local = pond.InverseTransformPoint(t.position);
                var mid = Grid(local);
                var fwd = pond.InverseTransformDirection(t.forward);
                var along = new Vector2(fwd.x, fwd.z);
                if (along.sqrMagnitude < 1e-6f) along = Vector2.up;
                along.Normalize();
                var across = new Vector2(-along.y, along.x);
                bool had = floeWas.TryGetValue(f, out var was);
                var vel = had ? (Vector2)(Grid(local) - Grid(was)) * inv : Vector2.zero;
                floeWas[f] = local;
                if (had && frameDt > 0f && (local - was).sqrMagnitude > JumpDistance * JumpDistance) { jumped = true; vel = Vector2.zero; }
                // tipped: the bottom's plane deeper on the side it leans to (the head's slope along, across)
                var up = pond.InverseTransformDirection(t.up);
                var g = new Vector2(up.x, up.z) / Mathf.Max(up.y, .3f);
                float tip = Mathf.Abs(f.Tilt) / T.TiltMax;
                // 12-22: sitting down under a pawn it presses the water out by as much; a landing rings out and breaks white round it
                float landed = Mathf.Clamp01(1f - (Time.time - f.LastLanding) / .35f);
                Add(mid, along, T.Floe * .5f, T.Floe * .5f, FloeDraft + f.Dip * 3f + .10f * landed, 1f, vel, new Vector2(Vector2.Dot(g, along), Vector2.Dot(g, across)),
                    .25f * tip + .02f * Mathf.Clamp01(vel.magnitude - .3f) + 1.5f * landed + .6f * Mathf.Clamp01(Mathf.Abs(f.DipSpeed) - .08f), FloeSlush + .05f * landed,
                    FloeSoft, FloeBow * Mathf.Clamp01(vel.magnitude / .8f));
            }
            floesAdded = obCount;
            foreach (var s in strips)
            {
                if (s == null) continue;
                float open = s.Open(now);
                float was = stripWas.TryGetValue(s, out var w) ? w : open;
                stripWas[s] = open;
                if (frameDt > 0f && Mathf.Abs(open - was) > .35f) { jumped = true; was = open; }
                float a = T.Rails[s.Rail] * Mathf.Deg2Rad;
                var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var mid = Grid(T.RailPoint(s.Rail, s.Along));
                float moving = Mathf.Abs(open - was) * inv;
                // shut: its slab floats with its draft; tipping under, the water closes over it (no head) - and it breaks up. Its
                // white water is held down (less than 0) over what the steep sides make by themselves: the open water shows dark.
                Add(mid, radial, .5f, T.Strip * .5f, SlabDraft * (1f - open), 1f - open, Vector2.zero, Vector2.zero,
                    -.85f * Mathf.Clamp01(open * 3f) + .1f * Mathf.Clamp01(moving), open > was ? .03f : open < was ? -1.6f : .004f * open, SlabSoft);   // the slab coming up freezes its slush in
            }
            Wheels(now);
            SawChurn(now);
            SnowSplash(now);
            SlideSplash(now);
            GlazeSplash(now);
            Pawns(inv);
        }

        // ------------------------------------------------------------------ the paddle wheels in the water

        // 12-22, the user: "물레방아가 물이랑 상호작용임 안됨". The two wheels under the pavilion (EaveSnow turns them on the
        // clock, PaddleTurn degrees a second; their axles 0.2 m over the still water, so a paddle's outer 0.25 m goes in)
        // now work the water they turn in:
        //  - the solver: where the paddles are in, the water is pressed (a little, and a slap each time one goes in: the
        //    rings it sends out) and driven along with the paddles at the bottom (the wake running off round the
        //    pavilion), with white water churned there (WheelChurn, a burst as each paddle slaps in);
        //  - the particles: drops off each paddle for a second after it comes up out of the water (most at first), and a
        //    few thrown up as one slaps in (emitters for IP_PondSWE's spray);
        //  - the drawn water: rings where the drops fall back and where the paddles go in (IP_PondWater's _Drips).
        // All of it from the wheels' pose on the clock, the same on every machine; a picture (nothing pushes anyone).
        public const float WheelPress = .015f, WheelSlap = .045f, WheelChurn = .2f, WheelSlapFoam = 1f, WheelDrag = .7f;
        public const float DripRate = 130f, DripFor = .45f, DripLast = 1.5f, SlapDrops = 260f, SlapFor = .16f, DripSize = .0065f;
        const int Emitters = 16, DripZones = 4;

        Transform[] wheels = Array.Empty<Transform>();
        readonly Vector4[] emA = new Vector4[Emitters], emB = new Vector4[Emitters], emC = new Vector4[Emitters], emD = new Vector4[Emitters];
        readonly Vector4[] drips = new Vector4[DripZones];
        int emCount, dripCount;

        void Wheels(double now)
        {
            emCount = 0;
            dripCount = 0;
            if (wheels.Length == 0) return;
            float spinDeg = (float)T.Mod(now * EaveSnow.PaddleTurn, 360.0);
            float omega = EaveSnow.PaddleTurn * Mathf.Deg2Rad;
            float reach = EaveSnow.PaddleReach;
            foreach (var w in wheels)
            {
                if (w == null) continue;
                // the wheel as EaveSnow poses it now (its axle's frame, turned about z), in the water's frame
                var axleFrame = w.parent != null ? w.parent.rotation : w.rotation;
                var spin = axleFrame * Quaternion.Euler(0f, 0f, spinDeg);
                Vector3 hub = transform.InverseTransformPoint(w.position);
                Vector3 axle = transform.InverseTransformDirection(spin * Vector3.forward).normalized;
                float hubOver = hub.y;                                   // the axle over the still water (m)
                if (hubOver >= reach) continue;                          // out of the water altogether
                float inAt = Mathf.Acos(Mathf.Clamp(hubOver / reach, -1f, 1f)) * Mathf.Rad2Deg;   // from straight down
                // the bottom paddle's way (the wake's) and the chord the paddles sweep in the water
                var bottomWay = Vector3.Cross(axle, Vector3.down);
                var way = new Vector2(bottomWay.x, bottomWay.z);
                if (way.sqrMagnitude < 1e-6f) continue;
                way.Normalize();
                float chord = Mathf.Sqrt(Mathf.Max(reach * reach - hubOver * hubOver, 0f));
                float slaps = 0f, dripsNow = 0f;
                Vector3 dripMid = Vector3.zero;
                for (int k = 0; k < EaveSnow.PaddleCount; k++)
                {
                    float a = k * 360f / EaveSnow.PaddleCount * Mathf.Deg2Rad;
                    Vector3 dir = transform.InverseTransformDirection(spin * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f)).normalized;
                    Vector3 moving = Vector3.Cross(axle, dir);          // the way its blade goes (the wheel turns + about z)
                    float fromDown = Vector3.Angle(dir, Vector3.down);
                    bool rising = moving.y > 0f;
                    if (!rising && fromDown <= inAt)
                    {
                        // in, going down to the bottom: the slap as it went in, fading
                        float since = (inAt - fromDown) / EaveSnow.PaddleTurn;
                        slaps += Mathf.Exp(-since / .2f);
                        if (since < SlapFor && emCount < Emitters)
                        {
                            // thrown up off its face as it slaps in, where it meets the water
                            Vector3 entry = hub + dir * (hubOver / Mathf.Max(-dir.y, .2f));
                            Emit(entry + Vector3.up * .01f, entry + dir * .08f + Vector3.up * .01f,
                                 SlapDrops * (1f - since / SlapFor), .5f, Vector3.up * 1.2f - moving * .3f, EaveSnow.PaddleWidth * .5f,
                                 axle, DripSize * 1.3f);
                        }
                    }
                    else if (rising && fromDown > inAt)
                    {
                        // out and coming up: the water running off it, most at first
                        float since = (fromDown - inAt) / EaveSnow.PaddleTurn;
                        if (since > DripLast) continue;
                        float rate = DripRate * Mathf.Exp(-since / DripFor);
                        Vector3 root = hub + dir * (EaveSnow.PaddleRoot + .1f), tip = hub + dir * reach;
                        Emit(root, tip, rate, .05f, moving * omega * reach * .7f, EaveSnow.PaddleWidth * .5f, axle, DripSize);
                        dripsNow += rate;
                        dripMid += (root + tip) * .5f * rate;
                    }
                }
                // the water: pressed where the paddles are in, a slap as each goes in; driven along at the bottom; churned
                var mid = new Vector2(hub.x, hub.z);
                float bottomSpeed = omega * (reach + hubOver) * .5f;   // the immersed part's middle
                Add(mid, way, chord, EaveSnow.PaddleWidth * .5f, WheelPress + WheelSlap * Mathf.Min(slaps, 1.5f), WheelDrag,
                    way * bottomSpeed, Vector2.zero, WheelChurn + WheelSlapFoam * Mathf.Min(slaps, 1f), .002f, .2f);
                // where its drops fall back (the rings), and where the paddles go in
                if (dripsNow > 1f && dripCount < DripZones)
                {
                    var c = dripMid / dripsNow;
                    drips[dripCount++] = new Vector4(c.x, c.z, .24f, Mathf.Clamp01(dripsNow / DripRate));
                }
                if (dripCount < DripZones)
                {
                    var c = new Vector2(hub.x, hub.z) - way * chord;
                    drips[dripCount++] = new Vector4(c.x, c.y, .16f, .25f + .75f * Mathf.Clamp01(slaps));
                }
            }
        }

        void Emit(Vector3 from, Vector3 to, float rate, float scatter, Vector3 velocity, float halfWidth, Vector3 across, float size)
        {
            if (emCount >= Emitters || rate <= 0f) return;
            emA[emCount] = new Vector4(from.x, from.y, from.z, rate);
            emB[emCount] = new Vector4(to.x, to.y, to.z, scatter);
            emC[emCount] = new Vector4(velocity.x, velocity.y, velocity.z, halfWidth);
            emD[emCount] = new Vector4(across.x, across.y, across.z, size);
            emCount++;
        }

        // 12-22, the user: "빙판 갈려나가는 연출 그에 따른 물과 상호작용". Behind a cart under way the water it has just opened boils: the
        // blade's wash thrown back along the cut, heaving under the broken panes.
        void SawChurn(double now)
        {
            for (int i = 0; i < T.Rails.Length; i++)
            {
                float cut = T.SawCutting(now, i);
                if (cut <= 0f) continue;
                float s = T.SawAt(now, i), way = T.SawAt(now + .05, i) >= s ? 1f : -1f;
                var dir3 = T.Dir(T.Rails[i]);
                var dir = new Vector2(dir3.x, dir3.z);
                for (int k = 0; k < 2; k++)
                {
                    float at = s - way * (1.35f + 1.5f * k);
                    if (at < .3f || at > T.RailLen - .3f) continue;
                    float beat = (float)Math.Sin(T.Mod(now * (2.7 + k), 1.0) * 2.0 * Math.PI);
                    Add(Grid(T.RailPoint(i, at)), dir, .55f, .6f, cut * (.05f + .09f * beat) / (1 + k), .5f * cut, -dir * (way * .9f), Vector2.zero,
                        (k == 0 ? .28f : .08f) * cut, .02f * cut, .35f);
                }
            }
        }

        // The snow the sweep cart pushes over the pavilion's eave (EaveSnow, RoyalIcePondSnow) comes down in the moat.
        void SnowSplash(double now)
        {
            if (sweep == null) return;
            float mid = T.SnowAngle(now) + T.SnowSpan * .5f;
            var out3 = T.Dir(mid);
            var along = new Vector2(-out3.z, out3.x);
            Add(Grid(T.P(T.RPav + .95f, mid)), along, T.SnowSpan * .5f * Mathf.Deg2Rad * (T.RPav + .95f), .45f, .035f, 0f, Vector2.zero, Vector2.zero, .7f, .02f, .4f);
        }

        // What runs and is thrown off the glazed bridge's two sides comes down beside it: water first, then the ice.
        void GlazeSplash(double now)
        {
            double u = T.Mod(now, T.GlazeCycle);
            float down = Mathf.Sqrt(2f * (T.GlazeY0 + 1f - T.WaterY) / 9.81f);
            foreach (var (from, speed, hard, foam) in new[] { (0f, T.SheetV, .05f, 1.6f), (T.GlazeHold + .5f, T.SandV, .13f, 2.6f) })
            {
                float d = (float)(u - from - down) * speed;
                if (d < 0f || d > T.GlazeLen) continue;
                var way = T.Dir(T.BridgeA);
                foreach (float s in new[] { -1f, 1f })
                {
                    var at = T.P(T.GlazeR1 - d, T.BridgeA) + new Vector3(way.z, 0f, -way.x) * (s * (T.BridgeW * .5f + 1.2f));
                    Add(Grid(at), new Vector2(way.x, way.z), .9f, .6f, hard, .3f, Vector2.zero, Vector2.zero, foam, hard * .3f, .6f);
                }
            }
        }

        static Vector2 Turned(Vector2 v, int k) { float r = k * 1.9f, c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        // The ice house's avalanche (RoyalIcePondSlide) coming down in the pond, SlideFall after it went over the roof's edge:
        // a heave driven out towards the middle, white water, slush that melts before the next one.
        void SlideSplash(double now)
        {
            for (int lane = 0; lane < T.SlideS0.Length; lane++)
            {
                float u = T.SlideSince(now, lane);
                float a = T.VaultA0 + T.Deg((T.SlideS0[lane] + T.SlideS1[lane]) * .5f);
                var in3 = -T.Dir(a);
                var way = new Vector2(in3.x, in3.z);
                float wide = (T.SlideS1[lane] - T.SlideS0[lane]) * .5f, x = (u - 2.35f) / 1.25f;
                if (x > 0f && x < 1f)
                {
                    float hard = Mathf.Sin(x * Mathf.PI), beat = .8f + .2f * (float)Math.Sin(T.Mod(now * 3.1, 1.0) * 2.0 * Math.PI);
                    Add(Grid(T.P(Mathf.Lerp(37f, 34f, x), a)), way, 1.9f, wide * .85f, .30f * hard * beat, .35f * hard, way * (2f * hard), Vector2.zero, 3f * hard, .30f * hard, .7f);
                    // white in patches all round it, each boiling up in its own time
                    for (int k = 0; k < 9; k++)
                    {
                        float q = (float)T.Mod(k * .618 + lane * .37, 1.0), own = Mathf.Sin(Mathf.Clamp01(x * 1.5f - q * .5f) * Mathf.PI);
                        if (own <= .02f) continue;
                        float size = .55f + .75f * (float)T.Mod(k * .414, 1.0);
                        Add(Grid(T.P(36.4f - 5.6f * (float)T.Mod(k * .755 + .1, 1.0), a + T.Deg((k / 8f * 2f - 1f) * (wide + .3f)))), Turned(way, k), size * 1.5f, size,
                            0f, .2f * own, Vector2.zero, Vector2.zero, 3f * own, .05f * own, 1.1f);
                    }
                }
                else if (u > 4.4f)
                    Add(Grid(T.P(33f, a)), way, 6f, wide + 2f, 0f, 0f, Vector2.zero, Vector2.zero, 0f, -.35f, 1f);
            }
        }

        // anyone in the water: a crater as they fall in (deeper the faster), white water, then floating there until the
        // water's kill volume takes them back
        void Pawns(float inv)
        {
            pawnsNow.Clear();
            var centre = pond.TransformPoint(new Vector3(T.C.x, T.WaterY, T.C.y));
            var halfBox = new Vector3(T.RBank, .8f, T.RBank);
            int n = Physics.OverlapBoxNonAlloc(centre, halfBox, wide, pond.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = wide[i];
                if (c == null) continue;
                var body = c.attachedRigidbody;
                bool controller = c is CharacterController;
                if (body == null && !controller) continue;
                if (c.GetComponentInParent<RampartMover>() != null) continue;
                // a pawn drawn from the host's poses (a client) or climbing is kinematic: whoever it is, not what machine
                bool held = body != null && body.isKinematic;
                var puppet = held && IcePondSpeeds.On ? c.GetComponentInParent<ICharacterDriver>() : null;
                if (held && puppet == null) continue;
                int id = (body != null ? body.transform.root : c.transform.root).GetInstanceID();
                var b = c.bounds;
                if (pawnsNow.TryGetValue(id, out var had)) { had.Encapsulate(b); pawnsNow[id] = had; }
                else
                {
                    pawnsNow[id] = b;
                    if (held) pawnVel[id] = IcePondSpeeds.Of(puppet);
                    else if (body != null) pawnVel[id] = body.linearVelocity;
                    else if (controller) pawnVel[id] = ((CharacterController)c).velocity;
                }
            }
            float water = centre.y;
            float time = Time.time;
            InWater = 0;
            foreach (var kv in pawnsNow)
            {
                var b = kv.Value;
                float under = water - b.min.y;
                if (under <= 0f || b.min.y < water - 3f) continue;
                InWater++;
                var local = pond.InverseTransformPoint(b.center);
                var mid = Grid(local);
                int gi = Mathf.FloorToInt(mid.x / dx), gj = Mathf.FloorToInt(mid.y / dx);
                if (gi < 0 || gj < 0 || gi >= Cells || gj >= Cells) continue;
                if (!pawnIn.TryGetValue(kv.Key, out float fellAt)) pawnIn[kv.Key] = fellAt = time;
                float since = time - fellAt;
                var v = pawnVel.TryGetValue(kv.Key, out var vv) ? vv : Vector3.zero;
                var vl = pond.InverseTransformDirection(v);
                float r = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), .2f, .55f);
                float impact = Mathf.Clamp01(-vl.y / 7f) + .35f;
                float crater = since < .25f ? impact * .55f * (1f - since / .25f) : 0f;
                float head = Mathf.Min(under, .6f) * .55f + crater;
                Add(mid, Vector2.right, r, r, head, .6f, new Vector2(vl.x, vl.z) * .5f, Vector2.zero,
                    since < .5f ? 3f * impact : .05f, since < .5f ? .2f : 0f, PawnSoft);
                if (obCount >= Obstacles) break;
            }
            // whoever left the water: forget them (the next fall is a new splash)
            if (pawnIn.Count > 0)
            {
                var gone = new List<int>();
                foreach (var id in pawnIn.Keys) if (!pawnsNow.ContainsKey(id)) gone.Add(id);
                foreach (var id in gone) { pawnIn.Remove(id); pawnVel.Remove(id); }
            }
        }

        // ------------------------------------------------------------------ running it

        void Update()
        {
            if (!Ready || Time.deltaTime <= 0f) return;
            if (!Seen()) { stale = true; return; }
            float step = Mathf.Min(Time.deltaTime, LongestFrame);
            FindFloating(step);
            Simulate(step, true);
#if UNITY_EDITOR
            if (Application.isBatchMode) Shake(step);
#endif
            if (Application.isBatchMode && Time.time >= nextLog)
            {
                nextLog = Time.time + 1f;
                var n = Measure();
                Debug.Log("[왕실 얼음 연못 물] Play " + Time.time.ToString("0.0") + "초: " + Waves(n) + ", 알갱이 " + n.grains + " · 거품 " + n.bubbles + " · 물보라 " + n.spray);
            }
        }

        bool Seen()
        {
            if (RunUnseen) return true;
            if (!sheet.isVisible && !dotsRenderer.isVisible) return false;
            var eye = Camera.main;
            if (eye == null) return true;
            var mid = transform.TransformPoint(new Vector3(Half, 0f, Half));
            return (eye.transform.position - mid).sqrMagnitude < (FarAway + Half) * (FarAway + Half);
        }

        // `seconds` of water in substeps the Courant number allows (a slow frame slows the water rather than break it)
        void Simulate(float seconds, bool withParticles)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(seconds / dtMax), 1, MostSubsteps);
            float dt = Mathf.Min(seconds / n, dtMax);
            int g = Groups(Cells);
            if (jumped)
            {
                Graphics.CopyTexture(push, pushWas);
                Paint();
                cs.SetTexture(kReseatSum, "_State", qa);
                cs.SetTexture(kReseatSum, "_PushWas", pushWas);
                cs.SetTexture(kReseatSum, "_Push", push);
                cs.SetBuffer(kReseatSum, "_StatsOut", reseatBy);
                cs.Dispatch(kReseatSum, 1, 1, 1);
                cs.SetBuffer(kReseat, "_ReseatBy", reseatBy);
                cs.SetTexture(kReseat, "_PushWas", pushWas);
                cs.SetTexture(kReseat, "_Push", push);
                cs.SetTexture(kReseat, "_Qrw", qa);
                cs.Dispatch(kReseat, g, g, 1);
                jumped = false;
                Reseats++;
            }
            else Paint();
            cs.SetFloat("_Dt", dt);
            cs.SetTexture(kStep, "_Push", push);
            for (int i = 0; i < n; i++)
            {
                cs.SetFloat("_SimTime", simTime);
                cs.SetFloat("_Mix", 0f);                         // Q1 = Q + dt L(Q)
                cs.SetTexture(kStep, "_Qin", qa);
                cs.SetTexture(kStep, "_Qrw", qb);
                cs.Dispatch(kStep, g, g, 1);
                cs.SetFloat("_Mix", .5f);                        // Q = (Q + Q1 + dt L(Q1)) / 2
                cs.SetTexture(kStep, "_Qin", qb);
                cs.SetTexture(kStep, "_Qrw", qa);
                cs.Dispatch(kStep, g, g, 1);
                simTime += dt;
                if (simTime > 3600f) simTime -= 3600f;
            }
            float frameDt = dt * n;
            SimulatedSeconds += frameDt;
            cs.SetFloat("_FrameDt", frameDt);
            cs.SetTexture(kSlush, "_State", qa);
            cs.SetTexture(kSlush, "_Push", push);
            cs.SetTexture(kSlush, "_GenIn", gen);
            cs.SetTexture(kSlush, "_SlushIn", sa);
            cs.SetTexture(kSlush, "_SlushOut", sb);
            cs.Dispatch(kSlush, g, g, 1);
            (sa, sb) = (sb, sa);
            water.SetTexture("_Slush", sa);
            water.SetVectorArray("_Drips", drips);
            water.SetFloat("_DripCount", dripCount);
            if (!withParticles) return;
            cs.SetInt("_EmitCount", emCount);
            if (emCount > 0)
            {
                cs.SetVectorArray("_EmA", emA);
                cs.SetVectorArray("_EmB", emB);
                cs.SetVectorArray("_EmC", emC);
                cs.SetVectorArray("_EmD", emD);
            }
            cs.SetInt("_Frame", (int)frame++);
            cs.SetTexture(kParticles, "_State", qa);
            cs.SetTexture(kParticles, "_SlushTex", sa);
            cs.SetTexture(kParticles, "_Push", push);
            cs.SetBuffer(kParticles, "_Particles", particles);
            cs.Dispatch(kParticles, (ParticleCount + 255) / 256, 1, 1);
            if (probe != null && !probing && floesAdded > 0) ProbeFloes();
        }

        // what floats, as fields over the grid (the head, the drag, what it makes)
        void Paint()
        {
            int g = Groups(Cells);
            cs.SetInt("_ObstacleCount", obCount);
            cs.SetVectorArray("_ObA", obA);
            cs.SetVectorArray("_ObB", obB);
            cs.SetVectorArray("_ObC", obC);
            cs.SetVectorArray("_ObD", obD);
            cs.SetTexture(kPaint, "_PushOut", push);
            cs.SetTexture(kPaint, "_Gen", gen);
            cs.Dispatch(kPaint, g, g, 1);
        }

        // run the water `seconds` now (a frame every WarmFrame; the particles the last WarmParticles), as the level loads:
        // the paddles' currents are going and the slush has its grains
        public void Warm(float seconds)
        {
            if (!Ready) return;
            for (float t = 0f; t < seconds; t += WarmFrame)
            {
                FindFloating(WarmFrame);
                Simulate(WarmFrame, t > seconds - WarmParticles);
            }
        }

        // what each kernel costs on this machine's GPU (the log, in the editor and development builds): 20 runs each, waited for
        public string Profile()
        {
            if (!Ready) return "";
            var sync = new Vector4[3];
            var clock = new System.Diagnostics.Stopwatch();
            int g = Groups(Cells), gp = (ParticleCount + 255) / 256;
            float Time(Action run)
            {
                stats.GetData(sync);
                clock.Restart();
                for (int i = 0; i < 20; i++) run();
                stats.GetData(sync);
                return (float)clock.Elapsed.TotalMilliseconds / 20f;
            }
            float paint = Time(() => cs.Dispatch(kPaint, g, g, 1));
            cs.SetFloat("_Mix", 0f);
            cs.SetTexture(kStep, "_Qin", qa);
            cs.SetTexture(kStep, "_Qrw", qb);
            float step = Time(() => cs.Dispatch(kStep, g, g, 1));
            float slush = Time(() => cs.Dispatch(kSlush, g, g, 1));
            float dotsCost = Time(() => cs.Dispatch(kParticles, gp, 1, 1));
            int perFrame = Mathf.Clamp(Mathf.CeilToInt((1f / 60f) / dtMax), 1, MostSubsteps);
            float frame = paint + 2 * perFrame * step + slush + dotsCost;
            return " — GPU 한 프레임(60 fps, " + perFrame + "단계) 약 " + frame.ToString("0.00") + " ms: 채우기 " + paint.ToString("0.00")
                   + " · 풀기 " + step.ToString("0.00") + "×" + 2 * perFrame + " · 살얼음 " + slush.ToString("0.00") + " · 입자 " + dotsCost.ToString("0.00");
        }

        public struct Numbers
        {
            public float volume, speed, slush, highest, nextToFloats, fastest;
            public Vector2 at;                                   // where the highest is, from the pond's middle (m)
            public int grains, bubbles, spray;
        }

        string Waves(Numbers n) => "가장 높은 물결 " + (n.highest * 100f).ToString("0.0") + " cm(얼음 조각 · 톱 띠 둘레 " + (n.nextToFloats * 100f).ToString("0.0")
                                   + " cm), 평균 흐름 " + (n.speed * 100f).ToString("0.0") + " cm/s(가장 빠른 곳 " + (n.fastest * 100f).ToString("0") + " cm/s), 가장 높은 곳 (" + n.at.x.ToString("0.0") + ", " + n.at.y.ToString("0.0") + ")";

        // the water now (the log): the volume over the still level (0 in a closed pond: the scheme keeps it), the mean
        // speed and slush over the open water, the highest wave away from what floats, the live particles of each kind
        public Numbers Measure()
        {
            var r = new Numbers();
            if (!Ready) return r;
            cs.SetTexture(kStats, "_State", qa);
            cs.SetTexture(kStats, "_SlushTex", sa);
            cs.SetTexture(kStats, "_Push", push);
            cs.SetBuffer(kStats, "_Particles", particles);
            cs.SetBuffer(kStats, "_StatsOut", stats);
            cs.Dispatch(kStats, 1, 1, 1);
            var v = new Vector4[3];
            stats.GetData(v);
            float wet = Mathf.Max(v[0].y, 1f);
            r.volume = v[0].x;
            r.speed = v[0].z / wet;
            r.slush = v[0].w / wet;
            r.highest = v[1].x;
            r.grains = Mathf.RoundToInt(v[1].y);
            r.bubbles = Mathf.RoundToInt(v[1].z);
            r.spray = Mathf.RoundToInt(v[1].w);
            r.nextToFloats = v[2].x;
            r.fastest = v[2].y;
            int cell = (int)(v[2].z % 131072f);
            r.at = new Vector2((cell % Cells + .5f) * dx - Half, (cell / Cells + .5f) * dx - Half);
            return r;
        }

        // ------------------------------------------------------------------ the floes' models on the waves

        // 12-21, the user: "여기 빙판 발판 물과 상호작용만 좀 더". Each floe's model rides the water under it - not the floe or
        // its collider: the clock still moves and tips those, the same on every machine - heaved by the surface seen under it
        // and tipped with its slope (Probe, read back a frame or two late), as a 0.4 m floe would: bobbing in RidePeriod, half
        // damped, at most RideHeave and RideTilt, RideWithSomeone of that with someone standing on it (their feet stay on it).
        // A picture of this machine's water. It starts RideAfter seconds in, once the dressing's far halves are attached (they
        // are fixed to the near ones as they stand then).
        public const float RideHeave = .02f, RideTilt = 1.5f, RideWithSomeone = .35f, RidePeriod = 1.2f, RideDamping = .45f, RideAfter = 1.5f;

        sealed class Rider
        {
            public PondFloe floe;
            public int index;                  // in floes
            public Transform pivot;            // "<fbx> (model)": the floe's slab's scale undone, so it turns true
            public Transform[] parts;          // what hangs on it (the model, and anything else)
            public Vector3[] basePos;
            public Quaternion[] baseRot;
            public float heave, heaveV;        // m
            public Vector2 tilt, tiltV;        // the slope along and across it the model is tipped to (m/m)
        }

        void ProbeFloes()
        {
            cs.SetInt("_ProbeCount", floesAdded);
            cs.SetTexture(kProbe, "_State", qa);
            cs.SetTexture(kProbe, "_Push", push);
            cs.SetBuffer(kProbe, "_ProbeOut", probe);
            cs.Dispatch(kProbe, 1, 1, 1);
            probing = true;
            AsyncGPUReadback.Request(probe, got =>
            {
                probing = false;
                if (this == null || got.hasError) return;
                var data = got.GetData<Vector4>();
                for (int i = 0; i < data.Length && i < probeGot.Length; i++) probeGot[i] = data[i];
                probeAt = Time.time;
            });
        }

        // the floes' models as the dressing hung them on "IP floe ice" (with the grey box there are none: nothing rides)
        void FindRiders()
        {
            lookForRiders = Time.time + 2f;
            var dressing = GetComponentInParent<RoyalIcePondDressing>();
            if (dressing != null && !dressing.ZFixDone) return;
            var list = new List<Rider>();
            for (int i = 0; i < floes.Length; i++)
            {
                var host = floes[i] != null ? floes[i].transform.Find("IP floe ice") : null;
                if (host == null) continue;
                foreach (Transform pivot in host)
                {
                    if (!pivot.name.EndsWith(" (model)", StringComparison.Ordinal) || pivot.childCount == 0) continue;
                    var r = new Rider { floe = floes[i], index = i, pivot = pivot, parts = new Transform[pivot.childCount] };
                    r.basePos = new Vector3[r.parts.Length];
                    r.baseRot = new Quaternion[r.parts.Length];
                    for (int k = 0; k < r.parts.Length; k++)
                    {
                        r.parts[k] = pivot.GetChild(k);
                        r.basePos[k] = r.parts[k].localPosition;
                        r.baseRot[k] = r.parts[k].localRotation;
                    }
                    list.Add(r);
                }
            }
            if (list.Count > 0) riders = list.ToArray();
        }

        void LateUpdate()
        {
            if (!Ready || probe == null) return;
            if (riders == null)
            {
                if (Time.time < lookForRiders) return;
                FindRiders();
                if (riders == null) return;
            }
            float dt = Mathf.Min(Time.deltaTime, LongestFrame);
            if (dt <= 0f) return;
            bool fresh = Time.time - probeAt < .5f;
            float tipMost = Mathf.Tan(RideTilt * Mathf.Deg2Rad);
            var up = pond.up;
            foreach (var r in riders)
            {
                if (r.floe == null || r.pivot == null) continue;
                int slot = floeSlot[r.index];
                var g = fresh && slot >= 0 && slot < probeGot.Length ? probeGot[slot] : Vector4.zero;
                float share = r.floe.Standing > 0 ? RideWithSomeone : 1f;
                Spring(ref r.heave, ref r.heaveV, Mathf.Clamp(g.x, -RideHeave, RideHeave) * share, dt);
                Spring(ref r.tilt.x, ref r.tiltV.x, Mathf.Clamp(g.y, -tipMost, tipMost) * share, dt);
                Spring(ref r.tilt.y, ref r.tiltV.y, Mathf.Clamp(g.z, -tipMost, tipMost) * share, dt);
                // the water's plane under it in the pond's frame (the slopes along and across it, as Probe read them)
                var fwd = pond.InverseTransformDirection(r.floe.transform.forward);
                var along = new Vector2(fwd.x, fwd.z);
                if (along.sqrMagnitude < 1e-6f) along = Vector2.up;
                along.Normalize();
                var across = new Vector2(-along.y, along.x);
                var slope = along * r.tilt.x + across * r.tilt.y;
                var tip = Quaternion.FromToRotation(up, pond.TransformDirection(new Vector3(-slope.x, 1f, -slope.y).normalized));
                for (int k = 0; k < r.parts.Length; k++)
                {
                    var part = r.parts[k];
                    if (part == null) continue;
                    // about where it hangs (the slab's middle), from where the floe has it now
                    part.SetPositionAndRotation(r.pivot.TransformPoint(r.basePos[k]) + up * r.heave, tip * (r.pivot.rotation * r.baseRot[k]));
                }
            }
        }

        // a floe's bob: a damped spring (RidePeriod, RideDamping) towards the water's
        static void Spring(ref float x, ref float v, float want, float dt)
        {
            const float w = 2f * Mathf.PI / RidePeriod;
            v += (w * w * (want - x) - 2f * RideDamping * w * v) * dt;
            x += v * dt;
        }

#if UNITY_EDITOR
        // Batch runs (the checks, the pictures): how much the drawn grains and bubbles shake - over three frames running, the
        // change of the velocity they are drawn with, as a 60 fps frame's second difference (mm). 12-21: the fresh random
        // step every frame shook them about 12.5 and 20.5 mm like that (2.5 sqrt(D / 60), D 0.0015 and 0.004 m^2/s).
        int shakeRead = -1, shakeFrame;            // frames read (-1 not yet, 3 done), the last one's number
        readonly float[][] shakeBuf = new float[3][];
        readonly float[] shakeDt = new float[3];

        void Shake(float frameDt)
        {
            if (shakeRead >= 3 || shakeRead < 0 && Time.time < 3f) return;
            if (shakeRead > 0 && Time.frameCount != shakeFrame + 1) shakeRead = 0;    // a frame not run: again
            if (shakeRead < 0) shakeRead = 0;
            if (shakeBuf[shakeRead] == null) shakeBuf[shakeRead] = new float[ParticleCount * ParticleStride / 4];
            particles.GetData(shakeBuf[shakeRead]);
            shakeDt[shakeRead] = frameDt;
            shakeFrame = Time.frameCount;
            if (++shakeRead < 3) return;
            Debug.Log("[왕실 얼음 연못 물] 떨림(그린 자리, 세 프레임의 2차 차분을 60 fps로): 살얼음 알갱이 " + ShakeOf(0, SlushParticles)
                      + " · 거품 " + ShakeOf(SlushParticles, SlushParticles + BubbleParticles)
                      + " — 예전처럼 프레임마다 무작위 걸음이면 약 12.5 mm · 20.5 mm (프레임 " + (shakeDt[1] * 1000f).ToString("0") + " · "
                      + (shakeDt[2] * 1000f).ToString("0") + " ms)");
            for (int k = 0; k < 3; k++) shakeBuf[k] = null;
        }

        string ShakeOf(int from, int to)
        {
            const int F = ParticleStride / 4;
            float dt1 = Mathf.Max(shakeDt[1], 1e-4f), dt2 = Mathf.Max(shakeDt[2], 1e-4f);
            double sum = 0;
            int n = 0;
            var all = new List<float>();
            for (int i = from; i < to; i++)
            {
                int o = i * F;
                bool same = true;
                for (int k = 0; k < 3 && same; k++) same = shakeBuf[k][o + 3] < shakeBuf[k][o + 7] && shakeBuf[k][o + 7] == shakeBuf[0][o + 7];
                if (!same) continue;
                Vector3 Drawn(int k) => new Vector3(shakeBuf[k][o] + shakeBuf[k][o + 4], shakeBuf[k][o + 1] + shakeBuf[k][o + 5],
                                                    shakeBuf[k][o + 2] + shakeBuf[k][o + 6]);
                var v1 = (Drawn(1) - Drawn(0)) / dt1;
                var v2 = (Drawn(2) - Drawn(1)) / dt2;
                float mm = (v2 - v1).magnitude / ((dt1 + dt2) * .5f) / 3600f * 1000f;
                sum += mm;
                n++;
                all.Add(mm);
            }
            if (n == 0) return "없음";
            all.Sort();
            return (sum / n).ToString("0.00") + " mm(99 % " + all[Mathf.Min(n - 1, (int)(n * .99f))].ToString("0.0") + " mm, " + n + "개)";
        }
#endif

        void OnDestroy()
        {
            Ready = false;
            if (probing) AsyncGPUReadback.WaitAllRequests();
            probe?.Release();
            probe = null;
            particles?.Release();
            stats?.Release();
            reseatBy?.Release();
            foreach (var t in new[] { qa, qb, sa, sb, push, pushWas, gen, edges })
                if (t != null) { t.Release(); Gone(t); }
            Gone(mask);
            Gone(water);
            Gone(dots);
            Gone(sheetMesh);
            Gone(dotsMesh);
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
