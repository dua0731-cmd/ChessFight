using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalIcePondBuilder;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush
{
    // R1120 12-26 - the shallow snow on the sled hill's chute. The user: "미끄럼 계단 눈 입자로 얕게 표현해줘". Pictures only: the chute's
    // collider, its slip and its times are the builder's, nothing is sent (each PC keeps its own tracks).
    //  - the cover (IP_ChuteSnow.shader): 2 - 4 cm over the boards, banked up along the striped sides, worn through to the wood here
    //    and there. How deep is a small map kept here: whoever slides or walks ploughs a groove (RoyalIcePondWorks.Feet calls
    //    Press; what is taken out of the groove is heaped at its edges), and it snows shut again in about ten seconds;
    //  - the grains (IP_ChuteSnowGrains.shader): crumbs lying on it, some trickling down, a little powder creeping over it - all
    //    from their numbers and the clock, no buffers. Drawn only near the camera.
    // RoyalIcePondWorks makes it and drives it.
    [DisallowMultipleComponent]
    public sealed class RoyalIcePondChuteSnow : MonoBehaviour
    {
        public const int Grains = 24000, Trickling = 4000, Veils = 70;
        public const float Near = 40f, Mend = .0036f;                 // m from the camera; m of snow back a second
        const int Nx = 48, Nz = 240;
        const float Groove = .27f, Bank = .17f, Highest = .095f, Round = 600f;
        const string Folder = "RoyalIcePond/Fx/";
        public static bool On = true;

        readonly float[] full = new float[Nx * Nz], deep = new float[Nx * Nz];
        Texture2D map;
        Material cover, grains;
        Mesh coverMesh, grainsMesh;
        MeshRenderer grainsDrawn;
        float length, railEnd;
        bool restless;

        public static float Length => (T.ChuteFoot - T.Gate).magnitude;

        public static RoyalIcePondChuteSnow Make(Transform frame)
        {
            if (!On || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || SystemInfo.graphicsShaderLevel < 45) return null;
            var lying = Resources.Load<Shader>(Folder + "IP_ChuteSnow");
            var spots = Resources.Load<Shader>(Folder + "IP_ChuteSnowGrains");
            if (lying == null || spots == null || !lying.isSupported || !spots.isSupported)
            {
                Debug.LogWarning("[왕실 얼음 연못 눈] 활강로 눈 셰이더가 없거나 안 됨: 나무 판 그대로");
                return null;
            }
            Vector3 way = (T.ChuteFoot - T.Gate).normalized, side = new Vector3(way.z, 0f, -way.x).normalized;
            var go = new GameObject("IP chute's snow");
            go.transform.SetParent(frame, false);
            go.transform.localPosition = T.Gate;
            go.transform.localRotation = Quaternion.LookRotation(way, Vector3.Cross(way, side));
            var s = go.AddComponent<RoyalIcePondChuteSnow>();
            s.Init(lying, spots);
            return s;
        }

        void Init(Shader lying, Shader spots)
        {
            length = Length;
            railEnd = length * (B.ChuteRailZ1 - T.Gate.z) / (T.ChuteFoot.z - T.Gate.z);
            for (int j = 0; j < Nz; j++)
                for (int i = 0; i < Nx; i++)
                    deep[j * Nx + i] = full[j * Nx + i] = Full(X(i), Z(j));
            map = new Texture2D(Nx, Nz, TextureFormat.RFloat, false, true) { name = "IP chute's snow", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Upload();
            cover = new Material(lying) { name = "IP chute's snow" };
            var library = Resources.Load<Material>("RoyalIcePond/Materials/IP_Snow");
            if (library != null)
            {
                foreach (var m in new[] { "_BaseMap", "_BumpMap" })
                {
                    cover.SetTexture(m, library.GetTexture(m));
                    cover.SetTextureScale(m, library.GetTextureScale(m));
                }
                cover.SetColor("_BaseColor", library.GetColor("_BaseColor"));
            }
            grains = new Material(spots) { name = "IP chute's snow grains" };
            var chute = new Vector4(B.ChuteHalf, length, 2f * B.ChuteHalf / Nx, length / Nz);
            foreach (var m in new[] { cover, grains }) { m.SetTexture("_Deep", map); m.SetVector("_Chute", chute); }
            var bounds = new Bounds(new Vector3(0f, .1f, length * .5f), new Vector3(2f * B.ChuteHalf + .2f, .7f, length + .4f));
            coverMesh = Sheet(64, 320, bounds);
            grainsMesh = RoyalIcePondSaws.Quads(Grains, bounds, "IP chute's snow grains");
            Child("IP chute's snow cover", coverMesh, cover);
            grainsDrawn = Child("IP chute's snow grains", grainsMesh, grains);
            Tick(0f, true);
        }

        float X(int i) => ((i + .5f) / Nx * 2f - 1f) * B.ChuteHalf;
        float Z(int j) => (j + .5f) / Nz * length;

        // How deep it lies untouched (m; under 0: the boards show). Drawn out down the chute, as sliding snow lies.
        float Full(float x, float z)
        {
            float n = Mathf.Clamp01((Mathf.PerlinNoise(x * 1.7f + 11.3f, z * .62f + 3.1f) * .7f + Mathf.PerlinNoise(x * 4.3f + 40f, z * 1.9f + 7f) * .3f - .24f) * 1.95f);
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 1.46f, Mathf.Abs(x)));
            float d = -.004f + .048f * n + .050f * edge * (.55f + .9f * Mathf.PerlinNoise(z * 1.3f, x > 0f ? 9f : 23f));
            // past the end of the striped sides nothing holds it: it thins out to the chute's edges
            float open = Mathf.InverseLerp(railEnd - .7f, railEnd - .1f, z);
            if (open > 0f) d = Mathf.Lerp(d, Mathf.Lerp(-.02f, -.007f + .050f * n, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.48f, 1.05f, Mathf.Abs(x)))), open);
            float ends = Mathf.SmoothStep(0f, 1f, z / .3f) * Mathf.SmoothStep(0f, 1f, (length - z) / .22f);
            return Mathf.Lerp(-.02f, d, ends);
        }

        MeshRenderer Child(string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            return r;
        }

        Mesh Sheet(int nx, int nz, Bounds bounds)
        {
            var v = new Vector3[(nx + 1) * (nz + 1)];
            var t = new int[nx * nz * 6];
            for (int j = 0, k = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++) v[k++] = new Vector3((i / (float)nx * 2f - 1f) * (B.ChuteHalf + .01f), 0f, j / (float)nz * length);
            for (int j = 0, k = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, c = a + nx + 1;
                    t[k++] = a; t[k++] = c; t[k++] = a + 1;
                    t[k++] = a + 1; t[k++] = c; t[k++] = c + 1;
                }
            var m = new Mesh { name = "IP chute's snow cover", indexFormat = IndexFormat.UInt32, vertices = v };
            m.SetTriangles(t, 0, false);
            m.bounds = bounds;
            m.UploadMeshData(true);
            return m;
        }

        void Upload()
        {
            map.SetPixelData(deep, 0);
            map.Apply(false, false);
        }

        // Every frame, from the works: the snow comes back, the grains' clock goes on.
        public void Tick(float dt, bool near)
        {
            if (grainsDrawn.enabled != near) grainsDrawn.enabled = near;
            if (near) grains.SetVector("_Run", new Vector4((float)T.Mod(Time.timeAsDouble, Round), Round, Veils, Trickling));
            if (!restless || dt <= 0f) return;
            bool still = true;
            float step = Mend * dt;
            for (int k = 0; k < deep.Length; k++)
            {
                float d = full[k] - deep[k];
                if (d == 0f) continue;
                still = false;
                deep[k] = Mathf.Abs(d) <= step ? full[k] : deep[k] + (d > 0f ? step : -step);
            }
            restless = !still;
            Upload();
        }

        // Is a place (world) within `metres` of the chute?
        public bool Within(Vector3 world, float metres)
        {
            var p = transform.InverseTransformPoint(world);
            p.z -= Mathf.Clamp(p.z, 0f, length);
            return p.sqrMagnitude < metres * metres;
        }

        // Someone's feet (or belly) went from `was` to `now` on the chute (world).
        public void Press(Vector3 was, Vector3 now)
        {
            Vector3 a = transform.InverseTransformPoint(was), b = transform.InverseTransformPoint(now);
            float far = Vector3.Distance(a, b);
            if (far > 1.5f) { a = b; far = 0f; }
            int n = Mathf.Max(1, Mathf.CeilToInt(far / .1f));
            for (int i = 1; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                Plough(p.x, p.z);
            }
        }

        // A groove at (x, z); what comes out of it goes to its edges.
        void Plough(float x, float z)
        {
            float cx = 2f * B.ChuteHalf / Nx, cz = length / Nz, reach = Groove + Bank;
            int i0 = Mathf.Max(0, Mathf.FloorToInt((x - reach + B.ChuteHalf) / cx)), i1 = Mathf.Min(Nx - 1, Mathf.CeilToInt((x + reach + B.ChuteHalf) / cx));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((z - reach) / cz)), j1 = Mathf.Min(Nz - 1, Mathf.CeilToInt((z + reach) / cz));
            float taken = 0f, room = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        int k = j * Nx + i;
                        float dx = X(i) - x, dz = Z(j) - z, r = Mathf.Sqrt(dx * dx + dz * dz);
                        // the heap goes to the sides, not in front of the runner
                        float edge = r <= Groove || r >= reach ? 0f : Mathf.Sin((r - Groove) / Bank * Mathf.PI) * Mathf.Abs(dx) / r;
                        if (pass == 0)
                        {
                            room += edge;
                            if (r >= Groove) continue;
                            // streaks of crust stay on the boards, more at the groove's rim
                            float left = -.013f + .017f * Mathf.PerlinNoise(X(i) * 9f, Z(j) * 1.4f) + .012f * (r / Groove) * (r / Groove);
                            if (deep[k] <= left) continue;
                            taken += deep[k] - left;
                            deep[k] = left;
                        }
                        else if (edge > 0f && room > 0f && deep[k] < Highest) deep[k] = Mathf.Min(Highest, deep[k] + taken * .8f * edge / room);
                    }
            if (taken > 0f) restless = true;
        }

        // The checks: how deep the snow lies at a place of the pond's frame (m), and the mean over the chute.
        public float DeepAt(Vector3 inFrame)
        {
            var p = transform.InverseTransformPoint(transform.parent.TransformPoint(inFrame));
            int i = Mathf.Clamp(Mathf.FloorToInt((p.x / B.ChuteHalf + 1f) * .5f * Nx), 0, Nx - 1), j = Mathf.Clamp(Mathf.FloorToInt(p.z / length * Nz), 0, Nz - 1);
            return deep[j * Nx + i];
        }

        public (float mean, float most, float bare) Lies()
        {
            float sum = 0f, most = 0f; int bare = 0;
            foreach (float d in deep) { sum += Mathf.Max(0f, d); most = Mathf.Max(most, d); if (d <= 0f) bare++; }
            return (sum / deep.Length, most, bare / (float)deep.Length);
        }

        void OnDestroy()
        {
            foreach (Object o in new Object[] { map, cover, grains, coverMesh, grainsMesh }) if (o != null) Destroy(o);
        }
    }
}
