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
        // R1120 12-22: the pavilion's snow and its plough, on the eave sweep, after the models
        static readonly Action<RoyalIcePondDressing> PavilionSnow = d =>
        {
            var sweep = d.Frame.GetComponentInChildren<EaveSnow>(true);
            if (sweep != null) RoyalIcePondSnow.Make(sweep.transform);
        };
    }

    // R1120 12-22 - the snow over the pavilion and the cart that clears it. The user: "눈 입자 10만개~20만개가 위에서 계속 나와
    // 눈을 치운다". Pictures only (EaveSnow keeps the knock and its times; nothing is sent):
    //  - Count grains on the graphics card (IP_Snow.compute / .shader): Falling come down from above without a stop, the rest
    //    are what the plough rolls before it, throws out along its blade and over the eave behind the cart, and its powder;
    //  - the snow lying on the roof (IP_SnowCover.shader): how deep is a function of the place and the cart's angle on the
    //    obstacle clock (IP_SnowCommon.hlsl), so what is cleared is the same on every PC, offline and online.
    // The roof's heights are Resources/RoyalIcePond/Fx/ip_roof_height (baked from the pavilion's model: ip_roof_height.py).
    // The grey curtain "IP falling snow" goes; without compute shaders it stays.
    [DisallowMultipleComponent]
    public sealed class RoyalIcePondSnow : MonoBehaviour
    {
        public const int Count = 200_000, Falling = 120_000;
        public const float FullDepth = .11f, LongestFrame = 1f / 20f, FarAway = 120f;
        public static readonly Vector2 Wind = new Vector2(.45f, -.3f);     // the pond's north-westerly, sheltered (m/s)
        const int Stride = 48, MapSide = 320, Around = 720;
        const float MapHalf = 6.4f, Eave = 5.33f;
        const string Folder = "RoyalIcePond/Fx/";
        public static bool On = true;
        public static bool RunUnseen;      // the checks: run whether or not a camera sees it

        ComputeShader cs;
        ComputeBuffer flakes;
        Texture2D roof;
        Material dots, cover;
        Mesh dotsMesh, coverMesh;
        MeshRenderer dotsRenderer, coverRenderer;
        int kernel;
        uint frame;

        public static RoyalIcePondSnow Make(Transform sweep)
        {
            if (!On || !SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var compute = Resources.Load<ComputeShader>(Folder + "IP_Snow");
            var spots = Resources.Load<Shader>(Folder + "IP_Snow");
            var lying = Resources.Load<Shader>(Folder + "IP_SnowCover");
            var heights = Resources.Load<TextAsset>(Folder + "ip_roof_height");
            if (compute == null || spots == null || lying == null || heights == null || !spots.isSupported || !lying.isSupported ||
                !compute.HasKernel("Snow") || !compute.IsSupported(compute.FindKernel("Snow")) || heights.bytes.Length < MapSide * MapSide * 2)
            {
                Debug.LogWarning("[왕실 얼음 연못 눈] Resources/" + Folder + " 셰이더나 지붕 높이표가 없거나 안 됨: 회색 상자 눈 그대로");
                return null;
            }
            var go = new GameObject("IP pavilion snow");
            go.transform.SetParent(sweep, false);
            var s = go.AddComponent<RoyalIcePondSnow>();
            s.Init(compute, spots, lying, heights.bytes);
            foreach (var r in sweep.GetComponentsInChildren<Renderer>(true))
                if (r.name == "IP falling snow") r.enabled = false;
            Debug.Log("[왕실 얼음 연못 눈] 눈 입자 " + Count.ToString("N0") + "개(내리는 눈 " + Falling.ToString("N0") + " · 밀려나는 눈 " + (Count - Falling).ToString("N0") + ")");
            return s;
        }

        void Init(ComputeShader compute, Shader spots, Shader lying, byte[] heights)
        {
            cs = Instantiate(compute);
            kernel = cs.FindKernel("Snow");
            roof = Roof(heights);
            flakes = new ComputeBuffer(Count, Stride);
            flakes.SetData(new float[Count * Stride / 4]);          // life 0: the falling ones start all the way down
            dots = new Material(spots) { name = "IP pavilion snow" };
            dots.SetBuffer("_Flakes", flakes);
            cover = new Material(lying) { name = "IP pavilion snow cover" };
            var library = Resources.Load<Material>("RoyalIcePond/Materials/IP_Snow");
            if (library != null)
            {
                foreach (var map in new[] { "_BaseMap", "_BumpMap" })
                {
                    cover.SetTexture(map, library.GetTexture(map));
                    cover.SetTextureScale(map, library.GetTextureScale(map));
                }
                cover.SetColor("_BaseColor", library.GetColor("_BaseColor"));
            }
            cover.SetTexture("_Roof", roof);
            var all = new Bounds(new Vector3(0f, 5.6f, 0f), new Vector3(15f, 12.6f, 15f));
            dotsMesh = RoyalIcePondSaws.Quads(Count, all, "IP pavilion snow");
            coverMesh = CoverMesh();
            coverRenderer = Child("IP pavilion snow cover", coverMesh, cover, ShadowCastingMode.On);
            dotsRenderer = Child("IP pavilion snow grains", dotsMesh, dots, ShadowCastingMode.Off);
            Drive();
            Run(1f / 60f);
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

        // The baked heights (4 cm cells, 0 - 8 m in 16 bits, 0 no roof), smoothed over the shingles, and where there is a roof.
        // Beyond the eave the cone goes on, so nothing is pulled down at the edge.
        static Texture2D Roof(byte[] raw)
        {
            const int n = MapSide;
            var h = new float[n * n]; var on = new float[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int k = j * n + i;
                    float v = (raw[k * 2] | raw[k * 2 + 1] << 8) / 65535f * 8f;
                    float x = (i + .5f) / n * 2f * MapHalf - MapHalf, z = (j + .5f) / n * 2f * MapHalf - MapHalf;
                    on[k] = v > .5f ? 1f : 0f;
                    h[k] = v > .5f ? v : T.PavRoofY(Mathf.Sqrt(x * x + z * z)) + .05f;
                }
            var was = new float[n * n];
            for (int pass = 0; pass < 4; pass++)
            {
                (h, was) = (was, h);
                bool across = pass % 2 == 0;
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        float sum = 0f; int c = 0;
                        for (int d = -3; d <= 3; d++)
                        {
                            int a = across ? i + d : i, b = across ? j : j + d;
                            if (a < 0 || b < 0 || a >= n || b >= n) continue;
                            sum += was[b * n + a]; c++;
                        }
                        h[j * n + i] = sum / c;
                    }
            }
            var px = new Vector2[n * n];
            for (int k = 0; k < px.Length; k++) px[k] = new Vector2(h[k], on[k]);
            var t = new Texture2D(n, n, TextureFormat.RGFloat, false, true) { name = "IP pavilion roof heights", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            t.SetPixelData(px, 0);
            t.Apply(false, true);
            return t;
        }

        // Rings about the finial, finer in the plough's lane, and a skirt under the last one.
        static Mesh CoverMesh()
        {
            var radii = new List<float>();
            for (float r = .35f; r < 3f; r += .12f) radii.Add(r);
            for (float r = 3f; r < Eave - .02f; r += .055f) radii.Add(r);
            radii.Add(Eave);
            int rings = radii.Count + 1, side = Around + 1;
            var v = new Vector3[rings * side];
            var t = new int[(rings - 1) * Around * 6];
            for (int k = 0; k < rings; k++)
                for (int a = 0; a < side; a++)
                {
                    float r = radii[Mathf.Min(k, radii.Count - 1)], ang = a % Around * 2f * Mathf.PI / Around;
                    v[k * side + a] = new Vector3(Mathf.Cos(ang) * r, k == radii.Count ? -1f : 0f, Mathf.Sin(ang) * r);
                }
            int at = 0;
            for (int k = 0; k + 1 < rings; k++)
                for (int a = 0; a < Around; a++)
                {
                    int p = k * side + a, q = p + side;            // q further out; a the way x turns to z: seen from above
                    t[at++] = p; t[at++] = p + 1; t[at++] = q;
                    t[at++] = q; t[at++] = p + 1; t[at++] = q + 1;
                }
            var m = new Mesh { name = "IP pavilion snow cover", indexFormat = IndexFormat.UInt32, vertices = v };
            m.SetTriangles(t, 0, false);
            m.bounds = new Bounds(new Vector3(0f, 4f, 0f), new Vector3(2f * Eave + .4f, 3.4f, 2f * Eave + .4f));
            m.UploadMeshData(true);
            return m;
        }

        // the clock into the shaders
        void Drive()
        {
            double now = ObstacleClock.Now;
            var sweep = new Vector4(T.SnowAngle(now) * Mathf.Deg2Rad, 2f * Mathf.PI / T.SnowTurn, T.SnowTurn, T.SnowR);
            // (a clock of its own round: the noise it moves must not see the online clock's size)
            var fall = new Vector4(FullDepth, Wind.x, Wind.y, (float)T.Mod(now, T.SnowTurn * 100.0));
            cover.SetVector("_Sweep", sweep); cover.SetVector("_Fall", fall);
            cs.SetVector("_Sweep", sweep); cs.SetVector("_Fall", fall);
        }

        void Run(float dt)
        {
            cs.SetInt("_Count", Count);
            cs.SetInt("_Falling", Falling);
            cs.SetInt("_Frame", (int)(frame++ & 0xFFFFFF));
            cs.SetFloat("_FrameDt", dt);
            cs.SetTexture(kernel, "_Roof", roof);
            cs.SetBuffer(kernel, "_Flakes", flakes);
            cs.Dispatch(kernel, (Count + 255) / 256, 1, 1);
        }

        void LateUpdate()
        {
            Drive();
            float dt = Mathf.Min(Time.deltaTime, LongestFrame);
            if (dt <= 0f) return;
            if (!RunUnseen)
            {
                if (!dotsRenderer.isVisible && !coverRenderer.isVisible) return;
                var eye = Camera.main;
                bool far = eye != null && (eye.transform.position - transform.position).sqrMagnitude > FarAway * FarAway;
                if (dotsRenderer.enabled == far) dotsRenderer.enabled = !far;
                if (far) return;
            }
            Run(dt);
        }

        public struct Numbers { public int falling, lying, ploughed, powder, overEave, inTime; }

        // The grains now (the checks): alive of each kind; of the ploughed ones falling past the eave (climbing height), how
        // many are where EaveSnow knocks climbers off at this moment.
        public Numbers Measure()
        {
            var n = new Numbers();
            var data = new float[Count * Stride / 4];
            flakes.GetData(data);
            double now = ObstacleClock.Now;
            for (int i = 0; i < data.Length; i += Stride / 4)
            {
                if (data[i + 3] >= data[i + 7]) continue;
                float kind = data[i + 10];
                if (kind < .5f) { if (data[i + 11] > .5f) n.lying++; else n.falling++; continue; }
                if (kind > 1.5f) { n.powder++; continue; }
                n.ploughed++;
                float x = data[i], y = data[i + 1], z = data[i + 2], r = Mathf.Sqrt(x * x + z * z);
                if (r < 5.2f || y < .3f || y > 2.8f) continue;
                n.overEave++;
                if (T.SnowFalling(now, (float)T.Mod(Mathf.Atan2(z, x) * Mathf.Rad2Deg, 360.0))) n.inTime++;
            }
            return n;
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
            flakes?.Release();
            foreach (Object o in new Object[] { cs, roof, dots, cover, dotsMesh, coverMesh }) if (o != null) Destroy(o);
        }
    }
}
