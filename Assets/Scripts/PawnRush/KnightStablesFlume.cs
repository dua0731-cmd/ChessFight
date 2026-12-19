using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.KnightStablesBuilder;

namespace ChessFight.PawnRush
{
    // R1072 12-17 · the water running down the knight stables' loft ramp. The user, a picture of the blue deck: "파란색
    // 미끄럼틀을 모델로 교체 해주고 여기는 물을 흘려 보낼 거야 천수방정식과 입자 25만개를 해서 흘려 보내는 물 표현을
    // 사실적으로 묘사해". The deck is a wooden flume now (Z1_B09c_ramp_flume, b09_ramp.py); this object lies on it.
    //
    // What it is (the files beside each other in Resources/KnightStables/Water):
    //  - KS_FlumeSWE.compute solves the shallow water equations on the deck (640 x 96 cells of 3 cm over its 20.1 x 2.97 m,
    //    in its own inclined frame, Kurganov-Petrova central-upwind, Heun's stages, Manning's bed friction): the water
    //    wells up out of a slot near the top (Inflow, a little unsteady), runs down the 19 deg slope supercritical and
    //    breaks into roll waves by itself, and falls through a grate near the foot. It carries a foam amount and moves
    //    250,000 particles (ParticleCount: foam flecks where it breaks, small bubbles over the whole sheet, spray).
    //  - KS_FlumeWater.shader draws the solved surface (refraction, wet boards, caustics, fresnel sky, glints, foam).
    //  - KS_FlumeParticles.shader draws the particles from their buffer, one quad each.
    // Feet and hooves standing in it brake the water inside their circle (Obstacles): bow waves, wakes, spray.
    //
    // It is a picture only: no collider, no force on anyone, nothing on the network, each machine solves its own water
    // (the course's obstacles stay pure functions of ObstacleClock). It solves only while seen and near (FarAway);
    // a machine without compute shaders (a server in batch mode) gets none. KnightStablesDressing makes it after the
    // models; Warm() runs it WarmSeconds first so the sheet has reached the foot when anyone sees it.
    [DisallowMultipleComponent]
    public sealed class KnightStablesFlume : MonoBehaviour
    {
        public const int ParticleCount = 250_000, FoamParticles = 100_000, BubbleParticles = 100_000, ParticleStride = 48;   // the rest spray
        public const int CellsAlong = 640, CellsAcross = 96;
        // Keep these equal to the model (b09_ramp.py: SLOT, GRATE, the foot rails) and KS_FlumeCommon.hlsl.
        public const float Width = 2.97f, WallInset = .015f, SlotS0 = 1.55f, SlotS1 = 1.67f, GrateFromFoot0 = 1.9f, GrateFromFoot1 = 1.1f;
        public const float Inflow = .1f;          // m^3/s, 100 L/s: about 1.4 cm deep at 2.5 m/s down the deck (Froude ~7)
        public const float Manning = .013f;       // planed boards
        public const float InletSpeed = .4f;      // m/s down the slope, as it wells out of the slot
        public const float GrateOpen = .33f;      // discharge coefficient 0.6 x the gaps' share 0.55
        public const float WarmSeconds = 12f;
        public static bool On = true;
        const string Folder = "KnightStables/Water/", MoatWater = "PawnRushMiniGames/Early/R502/PR_Early_MoatWater";
        const float MaxSpeed = 6.5f, Courant = .4f, FarAway = 80f, LongestFrame = 1f / 20f;
        const int MostSubsteps = 24, Obstacles = 8;

        ComputeShader cs;
        RenderTexture qa, qb, fa, fb;
        ComputeBuffer particles, stats;
        Material water, dots;
        Mesh sheetMesh, dotsMesh;
        MeshRenderer sheet, dotsRenderer;
        int kClear, kStep, kFoam, kParticles, kStats;
        float length, slopeSin, slopeCos, dx, dy, dtMax, simTime;
        uint frame;
        readonly Vector4[] feet = new Vector4[Obstacles];
        int feetCount;
        readonly Collider[] hits = new Collider[32];

        public bool Ready { get; private set; }
        // For its sound (KnightStablesSound, R1072 12-19): the feet standing in it as last found (only while it is solved,
        // FeetFoundAt), a point on the deck by the chute's own frame (s down the slope, across from the south rail).
        public int FeetCount => feetCount;
        public float FeetFoundAt { get; private set; } = float.NegativeInfinity;
        public Vector3 Foot(int i) => transform.TransformPoint(new Vector3(feet[i].x, .05f, feet[i].y));
        public Vector3 OnDeck(float s, float across) => transform.TransformPoint(new Vector3(s, .05f, across));
        public Vector3 ToDeck(Vector3 world) => transform.InverseTransformPoint(world);
        public float Length => length;
        public float SimulatedSeconds { get; private set; }

        public static KnightStablesFlume Make(Transform content)
        {
            if (!On) return null;
            if (!SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.Log("[나이트 마구간 물] 계산 셰이더를 못 쓰는 기기: 내리막 물 없이");
                return null;
            }
            var cs = Resources.Load<ComputeShader>(Folder + "KS_FlumeSWE");
            var surface = Resources.Load<Shader>(Folder + "KS_FlumeWater");
            var spots = Resources.Load<Shader>(Folder + "KS_FlumeParticles");
            if (cs == null || surface == null || spots == null || !surface.isSupported || !spots.isSupported)
            {
                Debug.LogWarning("[나이트 마구간 물] Resources/" + Folder + " 셰이더가 없거나 안 됨: 내리막 물 없이");
                return null;
            }
            var go = new GameObject("KS loft ramp water");
            go.transform.SetParent(content, false);
            var down = new Vector3(B.RampFootX - B.RampTopX, -B.LoftY, 0f);
            float length = down.magnitude;
            down /= length;
            var up = new Vector3(-down.y, down.x, 0f);
            // the chute's frame: x down the slope, y out of the deck, z across from the south foot rail's inner face
            go.transform.localPosition = new Vector3(B.RampTopX, B.LoftY, B.DoorZ0 + WallInset);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.forward, up);
            var flume = go.AddComponent<KnightStablesFlume>();
            flume.Init(cs, surface, spots, length, -down.y, down.x);
            var started = System.Diagnostics.Stopwatch.StartNew();
            flume.Warm(WarmSeconds);
            // R1072 12-19 (the user, a picture of it: "물 사운드 넣어줘 ... 그 사운드가 자연스럽게 나게"): where the water runs, the
            // deck is a wet floor - a pawn's steps on it are water parting (PawnRushStepSfx), only where this water is drawn.
            foreach (var c in content.GetComponentsInChildren<Collider>(true))
                if (c.name == "KS loft ramp" && c.GetComponent<ChessFight.Gameplay.WetFloor>() == null)
                    c.gameObject.AddComponent<ChessFight.Gameplay.WetFloor>();
            Debug.Log("[나이트 마구간 물] 천수방정식 " + CellsAlong + "×" + CellsAcross + "칸 · 입자 " + ParticleCount / 10000 + "만 개 · "
                      + WarmSeconds + "초 미리 흘림 (" + started.ElapsedMilliseconds + " ms)");
            return flume;
        }

        void Init(ComputeShader shader, Shader surface, Shader spots, float chute, float sin, float cos)
        {
            cs = shader;
            length = chute;
            slopeSin = sin;
            slopeCos = cos;
            dx = length / CellsAlong;
            dy = Width / CellsAcross;
            dtMax = Courant * Mathf.Min(dx, dy) / MaxSpeed;
            kClear = cs.FindKernel("Clear");
            kStep = cs.FindKernel("Step");
            kFoam = cs.FindKernel("Foam");
            kParticles = cs.FindKernel("Particles");
            kStats = cs.FindKernel("Stats");
            qa = Grid(RenderTextureFormat.ARGBFloat, "KS flume water A");
            qb = Grid(RenderTextureFormat.ARGBFloat, "KS flume water B");
            fa = Grid(RenderTextureFormat.RGFloat, "KS flume foam A");
            fb = Grid(RenderTextureFormat.RGFloat, "KS flume foam B");
            particles = new ComputeBuffer(ParticleCount, ParticleStride);
            particles.SetData(new float[ParticleCount * ParticleStride / 4]);   // all dead: born where the foam is
            stats = new ComputeBuffer(3, 16);

            cs.SetInt("_NX", CellsAlong);
            cs.SetInt("_NY", CellsAcross);
            cs.SetVector("_Grid", new Vector4(dx, dy, length, Width));
            cs.SetVector("_Gravity", new Vector4(9.81f * slopeSin, 9.81f * slopeCos, Manning, 0f));
            cs.SetFloat("_Inflow", Inflow);
            cs.SetVector("_Slot", new Vector4(SlotS0, SlotS1, InletSpeed, 0f));
            cs.SetVector("_Grate", new Vector4(length - GrateFromFoot0, length - GrateFromFoot1, GrateOpen, 0f));
            cs.SetVector("_SecY", new Vector4(B.LoftY, -slopeSin, slopeCos, 0f));
            cs.SetInt("_ParticleCount", ParticleCount);
            cs.SetInt("_FoamCount", FoamParticles);
            cs.SetInt("_BubbleEnd", FoamParticles + BubbleParticles);
            cs.SetVectorArray("_Obstacles", feet);
            cs.SetInt("_ObstacleCount", 0);
            foreach (var (q, f) in new[] { (qa, fa), (qb, fb) })
            {
                cs.SetTexture(kClear, "_Qrw", q);
                cs.SetTexture(kClear, "_FoamOut", f);
                cs.Dispatch(kClear, Groups(CellsAlong), Groups(CellsAcross), 1);
            }

            water = new Material(surface) { name = "KS loft ramp water" };
            var moat = Resources.Load<Material>(MoatWater);
            if (moat != null)
            {
                water.SetTexture("_WaveMap", moat.GetTexture("_WaveMap"));
                water.SetTexture("_CausticMap", moat.GetTexture("_CausticMap"));
            }
            water.SetVector("_FlumeSize", new Vector4(length, Width, CellsAlong, CellsAcross));
            water.SetTexture("_State", qa);
            water.SetTexture("_Foam", fa);
            dots = new Material(spots) { name = "KS loft ramp foam and spray" };
            dots.SetFloat("_FoamCount", FoamParticles);
            dots.SetFloat("_BubbleEnd", FoamParticles + BubbleParticles);
            dots.SetBuffer("_Particles", particles);
            sheetMesh = SheetMesh();
            dotsMesh = DotsMesh();
            sheet = Child("KS loft ramp water sheet", sheetMesh, water);
            dotsRenderer = Child("KS loft ramp foam and spray", dotsMesh, dots);
            Ready = true;
        }

        static int Groups(int cells) => (cells + 7) / 8;

        RenderTexture Grid(RenderTextureFormat format, string label)
        {
            var t = new RenderTexture(CellsAlong, CellsAcross, 0, format, RenderTextureReadWrite.Linear)
            {
                name = label, enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                useMipMap = false, autoGenerateMips = false
            };
            t.Create();
            return t;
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

        // the grid the sheet is drawn on: a vertex at every cell corner, (s, 0, w); the shader lifts it
        Mesh SheetMesh()
        {
            int nu = CellsAlong + 1, nv = CellsAcross + 1;
            var v = new Vector3[nu * nv];
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                    v[i * nv + j] = new Vector3(i * dx, 0f, j * dy);
            var t = new int[CellsAlong * CellsAcross * 6];
            int k = 0;
            for (int i = 0; i < CellsAlong; i++)
                for (int j = 0; j < CellsAcross; j++)
                {
                    int a = i * nv + j, b = a + 1, c = a + nv, d = c + 1;   // b across, c along
                    t[k++] = a; t[k++] = b; t[k++] = c;
                    t[k++] = c; t[k++] = b; t[k++] = d;
                }
            var m = new Mesh { name = "KS loft ramp water sheet", indexFormat = IndexFormat.UInt32 };
            m.vertices = v;
            m.triangles = t;
            m.bounds = new Bounds(new Vector3(length * .5f, .5f, Width * .5f), new Vector3(length + 1f, 2f, Width + 1f));
            return m;
        }

        // ParticleCount quads with no positions of their own: the shader reads particle (vertex / 4) from the buffer
        Mesh DotsMesh()
        {
            int verts = ParticleCount * 4;
            var m = new Mesh { name = "KS loft ramp particles", indexFormat = IndexFormat.UInt32 };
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
            var bounds = new Bounds(new Vector3(length * .5f, 1f, Width * .5f), new Vector3(length + 6f, 6f, Width + 6f));
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, idx.Length) { firstVertex = 0, vertexCount = verts, bounds = bounds }, quiet);
            m.bounds = bounds;
            return m;
        }

        // ------------------------------------------------------------------ running it

        void Update()
        {
            if (!Ready || Time.deltaTime <= 0f || !Seen()) return;
            Feet();
            Simulate(Mathf.Min(Time.deltaTime, LongestFrame), true);
        }

        bool Seen()
        {
            if (!sheet.isVisible && !dotsRenderer.isVisible) return false;
            var eye = Camera.main;
            if (eye == null) return true;
            var mid = transform.TransformPoint(new Vector3(length * .5f, 0f, Width * .5f));
            return (eye.transform.position - mid).sqrMagnitude < (FarAway + length * .5f) * (FarAway + length * .5f);
        }

        // anyone standing on the deck: a rigid body or a character controller, its feet near the boards
        void Feet()
        {
            feetCount = 0;
            FeetFoundAt = Time.time;
            var t = transform;
            var centre = t.TransformPoint(new Vector3(length * .5f, .9f, Width * .5f));
            var half = new Vector3(length * .5f, .9f, Width * .5f + .1f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, hits, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n && feetCount < Obstacles; i++)
            {
                var c = hits[i];
                if (c == null || (c.attachedRigidbody == null && !(c is CharacterController))) continue;
                var b = c.bounds;
                var low = t.InverseTransformPoint(b.center - new Vector3(0f, b.extents.y, 0f));
                if (low.y > .25f) continue;                          // in the air over it
                var at = t.InverseTransformPoint(b.center);
                float r = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z), .1f, .35f);
                feet[feetCount++] = new Vector4(at.x, at.z, r, 0f);
            }
        }

        // `seconds` of water in substeps the Courant number allows (a slow frame slows the water rather than break it)
        void Simulate(float seconds, bool withParticles)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(seconds / dtMax), 1, MostSubsteps);
            float dt = Mathf.Min(seconds / n, dtMax);
            cs.SetFloat("_Dt", dt);
            cs.SetVectorArray("_Obstacles", feet);
            cs.SetInt("_ObstacleCount", feetCount);
            int gx = Groups(CellsAlong), gy = Groups(CellsAcross);
            for (int i = 0; i < n; i++)
            {
                cs.SetFloat("_SimTime", simTime);
                cs.SetFloat("_Mix", 0f);                         // Q1 = Q + dt L(Q)
                cs.SetTexture(kStep, "_Qin", qa);
                cs.SetTexture(kStep, "_Qrw", qb);
                cs.Dispatch(kStep, gx, gy, 1);
                cs.SetFloat("_Mix", .5f);                        // Q = (Q + Q1 + dt L(Q1)) / 2
                cs.SetTexture(kStep, "_Qin", qb);
                cs.SetTexture(kStep, "_Qrw", qa);
                cs.Dispatch(kStep, gx, gy, 1);
                simTime += dt;
                if (simTime > 3600f) simTime -= 3600f;           // the inlet's pulses repeat whole in an hour
            }
            float step = dt * n;
            SimulatedSeconds += step;
            cs.SetFloat("_FrameDt", step);
            cs.SetTexture(kFoam, "_State", qa);
            cs.SetTexture(kFoam, "_FoamIn", fa);
            cs.SetTexture(kFoam, "_FoamOut", fb);
            cs.Dispatch(kFoam, gx, gy, 1);
            (fa, fb) = (fb, fa);
            water.SetTexture("_Foam", fa);
            if (!withParticles) return;
            cs.SetInt("_Frame", (int)frame++);
            cs.SetTexture(kParticles, "_State", qa);
            cs.SetTexture(kParticles, "_Foam", fa);
            cs.SetBuffer(kParticles, "_Particles", particles);
            cs.Dispatch(kParticles, (ParticleCount + 255) / 256, 1, 1);
        }

        // run the water `seconds` now (a frame every 1/30 s; the particles the last 4 s), as the level loads
        public void Warm(float seconds)
        {
            if (!Ready) return;
            const float frameStep = 1f / 30f;
            for (float t = 0f; t < seconds; t += frameStep)
                Simulate(frameStep, t > seconds - 4f);
        }

        public struct Numbers
        {
            public float volume, depth, speed, froude, deepest, foam, wetShare;
            public int foamDots, bubbleDots, sprayDots;
        }

        // the sheet now (the validation's log): the mean depth and speed over the middle of the deck (s 8 - 16 m)
        public Numbers Measure()
        {
            var r = new Numbers();
            if (!Ready) return r;
            cs.SetTexture(kStats, "_State", qa);
            cs.SetTexture(kStats, "_Foam", fa);
            cs.SetBuffer(kStats, "_Particles", particles);
            cs.SetBuffer(kStats, "_StatsOut", stats);
            cs.Dispatch(kStats, 1, 1, 1);
            var v = new Vector4[3];
            stats.GetData(v);
            r.volume = v[0].x;
            float wet = Mathf.Max(v[0].y, 1f), cells = Mathf.Max(v[1].z, 1f);
            r.depth = v[0].z / wet;
            r.speed = v[0].w / wet;
            r.froude = r.speed / Mathf.Sqrt(9.81f * slopeCos * Mathf.Max(r.depth, 1e-5f));
            r.deepest = v[1].x;
            r.foam = v[1].y / cells;
            r.wetShare = v[0].y / cells;
            r.foamDots = Mathf.RoundToInt(v[2].x);
            r.sprayDots = Mathf.RoundToInt(v[2].y);
            r.bubbleDots = Mathf.RoundToInt(v[2].z);
            return r;
        }

        void OnDestroy()
        {
            Ready = false;
            particles?.Release();
            stats?.Release();
            foreach (var t in new[] { qa, qb, fa, fb })
                if (t != null) { t.Release(); Gone(t); }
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
