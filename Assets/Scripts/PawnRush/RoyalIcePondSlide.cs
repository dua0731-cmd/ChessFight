using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush
{
    // ⑥ The ice house's roof (빙고 지붕의 눈사태, the royal ice pond's last way before the tower, R1120 12-22). The user: "마지막 건초
    // 떨어지는 장애물 빼주고 산사태 느낌이나게 입자로 진행해줘" - the straw mats over the hatches are gone; the snow of the drift behind
    // the roof comes down over it into the pond in two lanes by turns (RoyalIcePondTimes.Slide*: a function of the obstacle
    // clock, nothing sent). Whoever stands in the moving snow is taken along with it over the edge into the water (the
    // pond's own 1.5 s back to checkpoint 7), only on the PC that simulates the characters. What is drawn
    // (RoyalIcePondSlide) is the same band. This object sits at the pond's middle on the ice.
    public sealed class RoofAvalanche : MonoBehaviour
    {
        public const float Push = 4.5f, Lift = 1.3f, Down = .8f, Hold = 26f, Deep = .95f;

        readonly Dictionary<ICharacterDriver, float> caughtAt = new Dictionary<ICharacterDriver, float>();
        readonly List<Rigidbody> bodies = new List<Rigidbody>();

        public int Caught { get; private set; }

        public static float Floor(float r) =>
            T.VaultY + Mathf.Max(0f, r - T.StripR1) * Mathf.Tan(RoyalIcePondBuilder.DriftDeg * Mathf.Deg2Rad);

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            for (int lane = 0; lane < T.SlideS0.Length; lane++)
            {
                float u = T.SlideSince(now, lane);
                if (u >= T.SlideOver) continue;
                float a = T.VaultA0 + T.Deg((T.SlideS0[lane] + T.SlideS1[lane]) * .5f);
                var centre = transform.TransformPoint(T.Dir(a) * 48.5f + Vector3.up * (T.VaultY + 1.6f));
                var half = new Vector3((T.SlideS1[lane] - T.SlideS0[lane]) * .5f + .8f, 2.4f, 6.2f);
                foreach (var driver in IcePondReach.Drivers(centre, half, transform.rotation * Quaternion.LookRotation(T.Dir(a), Vector3.up)))
                {
                    var feet = transform.InverseTransformPoint(IcePondReach.Feet(driver));
                    float r = new Vector2(feet.x, feet.z).magnitude;
                    float s = T.SlideS(feet + new Vector3(T.C.x, 0f, T.C.y));
                    if (!T.SlideOverIt(u, lane, s, r)) continue;
                    float floor = Floor(r);
                    if (feet.y < floor - .6f || feet.y > floor + Deep) continue;
                    var down = transform.TransformDirection(new Vector3(-feet.x, 0f, -feet.z) / Mathf.Max(r, .1f));
                    if (!caughtAt.TryGetValue(driver, out float at) || Time.time - at > 3f)
                    {
                        var hits = IcePondReach.Hits(driver);
                        if (hits == null) continue;
                        caughtAt[driver] = Time.time;
                        hits.ApplyHit(down * Push + Vector3.up * Lift, Down, 0f, true);
                        Caught++;
                        CourseHitSound.Hit(driver as Component, RoyalIcePondSound.HitSlide, transform.TransformPoint(feet + Vector3.up * .6f), 1f);   // 12-27: heard on every PC
                    }
                    // carried: its bodies come up to the snow's own speed
                    (driver as Component)?.GetComponentsInChildren(bodies);
                    float goes = T.SlideGoes(u) * .85f;
                    foreach (var body in bodies)
                    {
                        if (body.isKinematic) continue;
                        float has = Vector3.Dot(body.linearVelocity, down);
                        if (has < goes) body.linearVelocity += down * Mathf.Min(goes - has, Hold * Time.fixedDeltaTime);
                    }
                }
            }
        }
    }

    public sealed partial class RoyalIcePondDressing
    {
        // R1120 12-22: the snow on the ice house's roof and its avalanche, after the models
        static readonly Action<RoyalIcePondDressing> RoofSnow = d =>
        {
            var slide = d.Frame.GetComponentInChildren<RoofAvalanche>(true);
            if (slide != null) RoyalIcePondSlide.Make(d, slide.transform);
        };
    }

    // The avalanche's pictures: the snow lying on the drift and the roof as a field on the graphics card (IP_Slide.compute
    // "Surface", drawn by IP_SlideCover.shader with the curtain that falls over the edge), Count grains, lumps and powder
    // that come off it ("Slide", drawn by the pavilion snow's IP_Snow.shader), the log wedge, a rumble of the camera near
    // it. 12-26 ("연출은 거의 그대로 두고 프레임 드랍 막아줘"): only the living grains are drawn, by a list the graphics card makes
    // (an indirect draw a camera, Before), the falling curtain only while something falls, the noise of both read from a tile. All of it is worked out from the obstacle clock; the solved pond takes the fall (RoyalIcePondWater.SlideSplash).
    [DisallowMultipleComponent]
    public sealed class RoyalIcePondSlide : MonoBehaviour
    {
        public const int Count = 180_000;
        public const float FarAway = 130f, LongestFrame = 1f / 20f;
        const int Stride = 48, FieldW = 336, FieldH = 224, Cols = 280, RowsR = 190, FallCols = 200, FallRows = 48, GrainSide = 512;
        const float S0 = -.45f, S1 = 18.25f, R0 = 43f, R1 = 55.7f;
        const float FallFrom = 1.2f;       // s after a lane let go: nothing of it is over the roof's edge before
        const string Folder = "RoyalIcePond/Fx/";
        public static bool On = true;
        public static bool RunUnseen;      // the checks: run whether or not a camera sees it
        public static bool GrainsOff;      // the checks: what drawing them takes

        ComputeShader cs;
        ComputeBuffer flakes, bits, starts, alive;
        GraphicsBuffer corners, args;
        RenderTexture field, grain;
        Material snow, dots;
        Mesh coverMesh, fallMesh, wedgeMesh;
        MeshRenderer cover, falling;
        Bounds all;
        bool far;
        int kSurface, kSlide, kSum, kPack, kGrain;
        uint frame;

        public static RoyalIcePondSlide Make(RoyalIcePondDressing dressing, Transform at)
        {
            // the boards under it all: snow, whatever this machine can draw over them
            var library = Resources.Load<Material>("RoyalIcePond/Materials/IP_Snow");
            foreach (var r in at.parent.GetComponentsInChildren<Renderer>(true))
                if (library != null && r.name.StartsWith("IP ice house roof boards", StringComparison.Ordinal)) r.sharedMaterial = library;
            if (!On || !SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var compute = Resources.Load<ComputeShader>(Folder + "IP_Slide");
            var lying = Resources.Load<Shader>(Folder + "IP_SlideCover");
            var spots = Resources.Load<Shader>(Folder + "IP_Snow");
            if (compute == null || lying == null || spots == null || !lying.isSupported || !spots.isSupported ||
                !compute.HasKernel("Surface") || !compute.IsSupported(compute.FindKernel("Surface")) ||
                !SystemInfo.supportsIndirectArgumentsBuffer ||
                new[] { "Slide", "Sum", "Pack", "Grain" }.Any(k => !compute.HasKernel(k) || !compute.IsSupported(compute.FindKernel(k))))
            {
                Debug.LogWarning("[왕실 얼음 연못 눈사태] Resources/" + Folder + " 셰이더가 없거나 안 됨: 눈사태가 보이지 않음");
                return null;
            }
            var go = new GameObject("IP roof avalanche snow");
            go.transform.SetParent(at, false);
            var s = go.AddComponent<RoyalIcePondSlide>();
            s.Init(compute, lying, spots, library);
            s.Wedge(at.parent);
            Debug.Log("[왕실 얼음 연못 눈사태] 입자 " + Count.ToString("N0") + "개 · 눈 표면 " + FieldW + "×" + FieldH);
            return s;
        }

        void Init(ComputeShader compute, Shader lying, Shader spots, Material library)
        {
            cs = Instantiate(compute);
            kSurface = cs.FindKernel("Surface");
            kSlide = cs.FindKernel("Slide");
            kSum = cs.FindKernel("Sum");
            kPack = cs.FindKernel("Pack");
            kGrain = cs.FindKernel("Grain");
            field = new RenderTexture(FieldW, FieldH, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "IP avalanche field", enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            field.Create();
            flakes = new ComputeBuffer(Count, Stride);
            flakes.SetData(new float[Count * Stride / 4]);
            const int groups = (Count + 255) / 256;
            bits = new ComputeBuffer(groups * 8, 4);
            starts = new ComputeBuffer(groups, 4);
            alive = new ComputeBuffer(Count, 4);
            args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 5, 4);
            args.SetData(new uint[5]);
            corners = new GraphicsBuffer(GraphicsBuffer.Target.Index, Count * 6, 4);
            var idx = new int[Count * 6];
            for (int p = 0, k = 0; p < Count; p++)
            {
                int a = p * 4;
                idx[k++] = a; idx[k++] = a + 2; idx[k++] = a + 1;
                idx[k++] = a + 1; idx[k++] = a + 2; idx[k++] = a + 3;
            }
            corners.SetData(idx);
            grain = new RenderTexture(GrainSide, GrainSide, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "IP avalanche noise", enableRandomWrite = true, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat,
            };
            Grain();
            snow = new Material(lying) { name = "IP avalanche snow" };
            if (library != null)
            {
                foreach (var map in new[] { "_BaseMap", "_BumpMap" })
                {
                    snow.SetTexture(map, library.GetTexture(map));
                    snow.SetTextureScale(map, library.GetTextureScale(map));
                }
                snow.SetColor("_BaseColor", library.GetColor("_BaseColor"));
            }
            snow.SetTexture("_FieldNow", field);
            snow.SetTexture("_Grain", grain);
            dots = new Material(spots) { name = "IP avalanche grains", renderQueue = (int)RenderQueue.Transparent + 23 };
            dots.EnableKeyword("IP_PACKED");
            dots.SetBuffer("_Flakes", flakes);
            dots.SetBuffer("_Alive", alive);
            dots.SetTexture("_Grain", grain);
            dots.SetTexture("_FieldNow", field);
            dots.SetFloat("_Puff", .24f);
            dots.SetFloat("_PuffGrow", 3.2f);
            var mid = T.Dir(T.VaultMid);
            all = new Bounds(mid * 44f + Vector3.up * 5.4f, new Vector3(34f, 13.5f, 34f));
            coverMesh = CoverMesh(all);
            fallMesh = FallMesh(all);
            cover = Child("IP avalanche snow", coverMesh, snow, ShadowCastingMode.On);
            falling = Child("IP avalanche snow falling", fallMesh, snow, ShadowCastingMode.On);
            Drive();
            Run(1f / 60f);
        }

        // the noise's tile (again if the graphics card lost it)
        void Grain()
        {
            grain.Create();
            cs.SetTexture(kGrain, "_GrainOut", grain, 0);
            cs.Dispatch(kGrain, GrainSide / 8, GrainSide / 8, 1);
            grain.GenerateMips();
        }

        MeshRenderer Child(string label, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            return r;
        }

        static void Sheet(List<int> t, int at, int across, int up)
        {
            for (int j = 0; j + 1 < up; j++)
                for (int i = 0; i + 1 < across; i++)
                {
                    int p = at + j * across + i, q = p + across;
                    t.Add(p); t.Add(p + 1); t.Add(q);
                    t.Add(q); t.Add(p + 1); t.Add(q + 1);
                }
        }

        static Mesh Made(string label, List<Vector3> v, List<int> t, Bounds all)
        {
            var m = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v);
            m.SetTriangles(t, 0, false);
            m.bounds = all;
            m.UploadMeshData(true);
            return m;
        }

        // x: metres along the roof, z: metres from the pond's middle; y 0 the snow, -1 its skirt (1 - 2 the fall past the edge)
        static Mesh CoverMesh(Bounds all)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            int w = Cols + 2, h = RowsR + 2;
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    bool rim = i == 0 || j == 0 || i == w - 1 || j == h - 1;
                    float x = Mathf.Lerp(S0, S1, Mathf.Clamp(i - 1, 0, Cols - 1) / (Cols - 1f)), z = Mathf.Lerp(R0, R1, Mathf.Clamp(j - 1, 0, RowsR - 1) / (RowsR - 1f));
                    v.Add(new Vector3(x, rim ? -1f : 0f, z));
                }
            Sheet(t, 0, w, h);
            return Made("IP avalanche snow", v, t, all);
        }

        static Mesh FallMesh(Bounds all)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int lane = 0; lane < T.SlideS0.Length; lane++)
            {
                int at = v.Count, across = FallCols / 2;
                for (int j = 0; j < FallRows; j++)
                    for (int i = 0; i < across; i++)
                        v.Add(new Vector3(Mathf.Lerp(T.SlideS0[lane] - .2f, T.SlideS1[lane] + .2f, i / (across - 1f)), 1f + j / (FallRows - 1f), R0));
                Sheet(t, at, across, FallRows);
            }
            return Made("IP avalanche snow falling", v, t, all);
        }

        // The wedge that parts the snow: upright logs along the grey pieces, their tops cut to points, a rail behind them.
        void Wedge(Transform iceHouse)
        {
            var wood = Resources.Load<Material>("RoyalIcePond/Materials/IP_Wood");
            var parts = new List<CombineInstance>();
            var log = Log();
            var rng = new System.Random(1120);
            float R() => (float)rng.NextDouble();
            foreach (var r in iceHouse.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name != "IP avalanche wedge") continue;
                r.enabled = wood == null;
                var b = r.transform;
                Vector3 size = b.localScale;
                Vector3 a0 = transform.InverseTransformPoint(b.TransformPoint(new Vector3(0f, .5f, -.5f))), a1 = transform.InverseTransformPoint(b.TransformPoint(new Vector3(0f, .5f, .5f)));
                int n = Mathf.Max(2, Mathf.RoundToInt(size.z / .27f));
                for (int k = 0; k < n; k++)
                {
                    var top = Vector3.Lerp(a0, a1, (k + .5f) / n);
                    float high = 1.75f + .22f * R(), thick = .27f + .035f * R();
                    parts.Add(new CombineInstance
                    {
                        mesh = log,
                        transform = Matrix4x4.TRS(top + Vector3.down * (high - .12f - .16f * R()), Quaternion.Euler(3f * (R() - .5f), 360f * R(), 3f * (R() - .5f)), new Vector3(thick, high, thick)),
                    });
                }
                parts.Add(new CombineInstance
                {
                    mesh = log,
                    transform = Matrix4x4.TRS(a0 + Vector3.down * .42f, Quaternion.FromToRotation(Vector3.up, a1 - a0), new Vector3(.17f, Vector3.Distance(a0, a1), .17f)),
                });
            }
            if (parts.Count > 0 && wood != null)
            {
                wedgeMesh = new Mesh { name = "IP avalanche wedge logs" };
                wedgeMesh.CombineMeshes(parts.ToArray(), true, true);
                Child("IP avalanche wedge logs", wedgeMesh, wood, ShadowCastingMode.On);
            }
            Destroy(log);
        }

        // A log one metre through and one high, standing on 0, its top a blunt point.
        static Mesh Log()
        {
            const int sides = 12;
            var rings = new[] { new Vector2(.5f, 0f), new Vector2(.5f, .80f), new Vector2(.44f, .84f), new Vector2(.10f, .985f), new Vector2(0f, 1f) };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j < rings.Length; j++)
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * 2f * Mathf.PI / sides;
                    v.Add(new Vector3(Mathf.Cos(a) * rings[j].x, rings[j].y, Mathf.Sin(a) * rings[j].x));
                    uv.Add(new Vector2(i / (float)sides * .85f, rings[j].y * 1.8f));
                }
            for (int j = 0; j + 1 < rings.Length; j++)
                for (int i = 0; i < sides; i++)
                {
                    int p = j * (sides + 1) + i, q = p + sides + 1;
                    t.Add(p); t.Add(q); t.Add(p + 1);
                    t.Add(p + 1); t.Add(q); t.Add(q + 1);
                }
            var m = new Mesh { name = "log" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        // the clock into the shaders
        void Drive()
        {
            double now = ObstacleClock.Now;
            var u = new Vector4(T.SlideSince(now, 0), T.SlideSince(now, 1), (float)T.Mod(now, T.SlideCycle * 100.0), 1f);
            var lane = new Vector4(T.SlideS0[0], T.SlideS1[0], T.SlideS0[1], T.SlideS1[1]);
            var run = new Vector4(T.SlidePull, T.SlideSpeed, T.SlideToe0, T.SlideTail0);
            var more = new Vector4(T.SlideLag, T.BankRun, T.VaultA0 * Mathf.Deg2Rad, T.SlideCycle);
            snow.SetVector("_SlideU", u); snow.SetVector("_SlideLane", lane); snow.SetVector("_SlideRun", run); snow.SetVector("_SlideMore", more);
            dots.SetVector("_SlideU", u); dots.SetVector("_SlideLane", lane); dots.SetVector("_SlideRun", run); dots.SetVector("_SlideMore", more);
            cs.SetVector("_SlideU", u); cs.SetVector("_SlideLane", lane); cs.SetVector("_SlideRun", run); cs.SetVector("_SlideMore", more);
        }

        void Run(float dt)
        {
            cs.SetInts("_FieldSize", FieldW, FieldH);
            cs.SetTexture(kSurface, "_Field", field);
            cs.Dispatch(kSurface, (FieldW + 7) / 8, (FieldH + 7) / 8, 1);
            cs.SetInt("_Count", Count);
            cs.SetInt("_Frame", (int)(frame++ & 0xFFFFFF));
            cs.SetFloat("_FrameDt", dt);
            cs.SetTexture(kSlide, "_FieldNow", field);
            const int groups = (Count + 255) / 256;
            cs.SetBuffer(kSlide, "_Flakes", flakes);
            cs.SetBuffer(kSlide, "_Bits", bits);
            cs.SetBuffer(kSlide, "_Starts", starts);
            cs.Dispatch(kSlide, groups, 1, 1);
            cs.SetBuffer(kSum, "_Starts", starts);
            cs.SetBuffer(kSum, "_Args", args);
            cs.Dispatch(kSum, 1, 1, 1);
            cs.SetBuffer(kPack, "_Bits", bits);
            cs.SetBuffer(kPack, "_Starts", starts);
            cs.SetBuffer(kPack, "_Alive", alive);
            cs.Dispatch(kPack, groups, 1, 1);
        }

        void LateUpdate()
        {
            Drive();
            double now = ObstacleClock.Now;
            // the curtain: from the toe's lobes passing the edge until the last of it is in the water
            bool falls = false;
            for (int lane = 0; lane < T.SlideS0.Length; lane++) { float u = T.SlideSince(now, lane); falls |= u > FallFrom && u < T.SlideOver + T.SlideFall; }
            if (falling.enabled != falls) falling.enabled = falls;
            if (!grain.IsCreated()) Grain();
            float dt = Mathf.Min(Time.deltaTime, LongestFrame);
            if (dt <= 0f) return;
            if (!RunUnseen)
            {
                if (!cover.isVisible) return;
                var eye = Camera.main;
                far = eye != null && (eye.transform.position - transform.TransformPoint(T.Dir(T.VaultMid) * 47f)).sqrMagnitude > FarAway * FarAway;
            }
            Run(dt);
        }

        // ------------------------------------------------------------------ the rumble

        // How hard the ground shakes for lane i's snow (0 - 1): a tremble as it cracks, the slide, the fall into the pond.
        public static float Rumble(double now, int lane)
        {
            float u = T.SlideSince(now, lane), left = T.SlideCycle - u;
            if (left < T.SlideWarn) { float w = 1f - left / T.SlideWarn; return .22f * w * w; }
            return u < 3.6f ? Mathf.Lerp(.22f, 1f, T.Ease(u / .5f)) * (1f - T.Ease((u - 2.2f) / 1.4f)) : 0f;
        }

        // the living grains, for this camera's picture
        void Grains(Camera cam)
        {
            if (dots == null || far || GrainsOff || cam.cameraType == CameraType.Preview || (cam.cullingMask & 1 << gameObject.layer) == 0) return;
            var to = transform.localToWorldMatrix;
            dots.SetMatrix("_SlideAt", to);
            Graphics.RenderPrimitivesIndexedIndirect(new RenderParams(dots)
            {
                camera = cam, layer = gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
                worldBounds = GeometryUtility.CalculateBounds(new[] { all.min, all.max, new Vector3(all.min.x, all.min.y, all.max.z), new Vector3(all.max.x, all.max.y, all.min.z) }, to),
            }, MeshTopology.Triangles, corners, args);
        }

        const float ShakeMost = .055f, ShakeReach = 30f;
        Camera moved;
        Vector3 offset;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Before;
            RenderPipelineManager.endCameraRendering += After;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            RenderPipelineManager.endCameraRendering -= After;
        }

        // The game camera, only while it draws (put back after): its own follow never sees it. 화면 흔들림 scales it.
        void Before(ScriptableRenderContext context, Camera cam)
        {
            Grains(cam);
            if (cam.cameraType != CameraType.Game || cam != Camera.main) return;
            double now = ObstacleClock.Now;
            float most = 0f;
            for (int lane = 0; lane < T.SlideS0.Length; lane++)
            {
                float a = T.VaultA0 + T.Deg((T.SlideS0[lane] + T.SlideS1[lane]) * .5f);
                float near = 1f - Mathf.Clamp01(Vector3.Distance(cam.transform.position, transform.TransformPoint(T.Dir(a) * 47f + Vector3.up * T.VaultY)) / ShakeReach);
                most = Mathf.Max(most, near * near * Rumble(now, lane));
            }
            most *= ShakeMost * GameSettings.ShakeScale;
            if (most < .0005f) return;
            float t = Time.time * 22f;
            offset = cam.transform.rotation * (new Vector3(Mathf.PerlinNoise(t, .3f) - .5f, Mathf.PerlinNoise(.7f, t) - .5f, 0f) * (2f * most));
            cam.transform.position += offset;
            moved = cam;
        }

        void After(ScriptableRenderContext context, Camera cam)
        {
            if (moved == null || cam != moved) return;
            cam.transform.position -= offset;
            moved = null;
        }

        // ------------------------------------------------------------------ the checks

        public struct Numbers { public int grains, lumps, powder, afloat, onRoof, inBand; public float deepest, toe, tail; }

        // What there is now, and how much of the moving snow lies inside the band that carries pawns off (lane `lane`).
        public Numbers Measure(int lane)
        {
            var n = new Numbers { toe = float.MaxValue, tail = float.MinValue };
            float u = T.SlideSince(ObstacleClock.Now, lane);
            var data = new float[Count * Stride / 4];
            flakes.GetData(data);
            for (int i = 0; i < data.Length; i += Stride / 4)
            {
                if (data[i + 3] >= data[i + 7]) continue;
                float kind = data[i + 10];
                if (data[i + 11] > 1.5f) { n.afloat++; continue; }
                if (kind > 2.5f) n.lumps++; else if (kind > 1.5f) n.powder++; else n.grains++;
            }
            var was = RenderTexture.active;
            RenderTexture.active = field;
            var read = new Texture2D(FieldW, FieldH, TextureFormat.RGBAHalf, false, true);
            read.ReadPixels(new Rect(0f, 0f, FieldW, FieldH), 0, 0);
            RenderTexture.active = was;
            var px = read.GetPixels();
            Destroy(read);
            for (int j = 0; j < FieldH; j++)
                for (int i = 0; i < FieldW; i++)
                {
                    float s = Mathf.Lerp(S0, S1, i / (FieldW - 1f)), r = Mathf.Lerp(R0, R1, j / (FieldH - 1f));
                    if (s < T.SlideS0[lane] || s > T.SlideS1[lane]) continue;
                    var c = px[j * FieldW + i];
                    if (c.b < .3f || c.r < .25f) continue;
                    n.deepest = Mathf.Max(n.deepest, c.r);
                    n.onRoof++;
                    if (T.SlideOverIt(u, lane, s, r)) n.inBand++;
                    n.toe = Mathf.Min(n.toe, r); n.tail = Mathf.Max(n.tail, r);
                }
            return n;
        }

        // How many grains the graphics card is told to draw: all that live, no more.
        public int Drawn()
        {
            var a = new uint[5];
            args.GetData(a);
            return (int)(a[0] / 6);
        }

        // GPU milliseconds a frame of the compute shader (the checks): 20 runs, waited for.
        public float Profile()
        {
            var one = new float[12];
            flakes.GetData(one, 0, 0, 12);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) Run(1f / 1000f);
            flakes.GetData(one, 0, 0, 12);
            return (float)clock.Elapsed.TotalMilliseconds / 20f;
        }

        void OnDestroy()
        {
            flakes?.Release(); bits?.Release(); starts?.Release(); alive?.Release(); corners?.Release(); args?.Release();
            if (field != null) field.Release();
            if (grain != null) grain.Release();
            foreach (Object o in new Object[] { cs, field, grain, snow, dots, coverMesh, fallMesh, wedgeMesh }) if (o != null) Destroy(o);
        }
    }
}
