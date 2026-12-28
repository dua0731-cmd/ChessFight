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
    public sealed partial class RoyalMenagerieDressing
    {
        // R1121 12-27: the crabs' beach of grains
        static readonly Action<RoyalMenagerieDressing> BeachSand = d =>
        {
            var frame = d.transform.Find(B.FrameName);
            if (frame == null || RoyalMenagerieSand.Make(frame) == null) return;
            Cover(frame, "RM crab footprints", d.Covered);      // the grey box's: real ones now
        };
    }

    // R1121 12-27 - the sand the crabs walk on. The user: "게는 걷는 바닥을 입자로 바꿔서 생동감을 표현해줘". Over the beach's model
    // (RM_Z4_Beach) lies a hand's breadth of sand (RM_Sand.shader) of grains (RM_SandGrains.shader: Grains quads about the
    // camera), which keeps what steps into it: each of the crabs' 32 feet leaves its print and throws up sand as it comes
    // down, and lets some fall as it is lifted; pawns do the same with their feet, and with their bodies when they are set
    // down, dive or lie (RoyalMenagerieSand.Tracks.cs). The ice pond's snow floor (RoyalIcePondSnow, R1120 12-26) for sand.
    // Pictures only: the floor's collider, the crabs' walk and what they catch are untouched, nothing is sent - each PC
    // presses its own prints from the feet it draws. The sand thins out to nothing at the beach's edges, round the bridge's
    // end and at the carpet, where the model shows.
    [DefaultExecutionOrder(1110)]          // after the crabs' feet are placed (CrabMotion), before nothing else
    [DisallowMultipleComponent]
    public sealed partial class RoyalMenagerieSand : MonoBehaviour
    {
        public const float HalfX = 4f, HalfZ = 9.2f, MiddleB = 24f, MiddleR = 45f;       // RM_SandCommon.hlsl's SAND_HALF
        public const int Grains = 56_000, Kicks = 128, Each = 48;
        public const float Lies = .062f, Least = .031f;       // its height over the judged floor; nothing is pressed deeper than Least
        const int BedX = 160, BedZ = 368, GrainSide = 1024;
        const float BedCell = 2f * HalfX / BedX, GrainTile = 1.6f, EyeHalf = 6.5f, Far = 34f;
        const string Folder = "RoyalMenagerie/Fx/";
        static readonly Color Honey = new Color(.86f, .66f, .40f);

        public static bool On = true;

        Material sand, grains, kick;
        Mesh sandMesh, grainMesh, kickMesh;
        MeshRenderer sandDrawn, grainDrawn, kickDrawn;
        Texture2D bed, grain;
        Camera main;
        Vector2[] bedAt;                   // the bed on this side: rest height, how far it can be pressed (m)

        public static RoyalMenagerieSand Make(Transform frame)
        {
            if (!On || !SystemInfo.supportsComputeShaders || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var top = Resources.Load<Shader>(Folder + "RM_Sand");
            var loose = Resources.Load<Shader>(Folder + "RM_SandGrains");
            var thrown = Resources.Load<Shader>(Folder + "RM_SandKick");
            if (top == null || loose == null || thrown == null || !top.isSupported || !loose.isSupported || !thrown.isSupported)
            {
                Debug.LogWarning("[왕실 동물원 모래] Resources/" + Folder + " 셰이더가 없거나 안 됨: 모델의 모래 그대로");
                return null;
            }
            var go = new GameObject("RM beach sand");
            go.transform.SetParent(frame, false);
            go.transform.localPosition = T.P(MiddleB, MiddleR, T.L2);
            go.transform.localRotation = Quaternion.Euler(0f, MiddleB, 0f);
            var s = go.AddComponent<RoyalMenagerieSand>();
            s.Init(frame, top, loose, thrown);
            return s;
        }

        void Init(Transform frame, Shader top, Shader loose, Shader thrown)
        {
            MakeBed(frame);
            grain = GrainMap();
            sand = new Material(top) { name = "RM beach sand" };
            var library = Resources.Load<Material>("RoyalMenagerie/Materials/RM_Sand");
            if (library != null)
            {
                foreach (var map in new[] { "_BaseMap", "_BumpMap" })
                {
                    sand.SetTexture(map, library.GetTexture(map));
                    sand.SetTextureScale(map, library.GetTextureScale(map));
                }
                sand.SetColor("_BaseColor", library.GetColor("_BaseColor"));
                sand.SetFloat("_Gloss", library.HasProperty("_Smoothness") ? library.GetFloat("_Smoothness") : .3f);
            }
            float a = MiddleB * Mathf.Deg2Rad;
            var at = transform.localPosition;
            sand.SetVector("_Turn", new Vector4(Mathf.Cos(a), Mathf.Sin(a), at.x, at.z));
            sand.SetTexture("_Grain", grain);
            sand.SetFloat("_GrainPerM", 1f / GrainTile);
            grains = new Material(loose) { name = "RM beach grains" };
            kick = new Material(thrown) { name = "RM beach thrown sand" };
            foreach (var m in new[] { grains, kick }) m.SetColor("_SandColor", Honey);
            foreach (var m in new[] { sand, grains, kick }) m.SetTexture("_Bed", bed);
            InitTracks();
            sandMesh = SandMesh();
            var all = new Bounds(new Vector3(0f, .5f, 0f), new Vector3(2f * HalfX, 2f, 2f * HalfZ));
            grainMesh = RoyalIcePondSaws.Quads(Grains, all, "RM beach grains");
            kickMesh = RoyalIcePondSaws.Quads(Kicks * Each, all, "RM beach thrown sand");
            sandDrawn = Child("RM beach sand top", sandMesh, sand, true);
            grainDrawn = Child("RM beach grains", grainMesh, grains, false);
            kickDrawn = Child("RM beach thrown sand", kickMesh, kick, false);
        }

        MeshRenderer Child(string label, Mesh mesh, Material material, bool shaded)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;       // (a hand's breadth over the model)
            r.receiveShadows = shaded;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
            return r;
        }

        // ------------------------------------------------------------------ the sand at rest

        // Low mounds, banked up at the rocks' feet, run out thin at the edges, at the bridge's deck and at the carpet.
        void MakeBed(Transform frame)
        {
            var carpets = new List<Transform>();
            foreach (var t in frame.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "RM carpet") continue;
                var p = transform.InverseTransformPoint(t.position);
                if (Mathf.Abs(p.y) < .5f && Mathf.Abs(p.x) < HalfX + 4f && Mathf.Abs(p.z) < HalfZ) carpets.Add(t);
            }
            Carpets = carpets.Count;
            bedAt = new Vector2[BedX * BedZ];
            Vector3 middle = transform.localPosition;
            var turn = transform.localRotation;
            for (int j = 0; j < BedZ; j++)
                for (int i = 0; i < BedX; i++)
                {
                    float x = (i + .5f) * BedCell - HalfX, z = (j + .5f) * BedCell - HalfZ;
                    Vector3 p = middle + turn * new Vector3(x, 0f, z);
                    float r = T.Radius(p), b = T.Bearing(p), round = r * Mathf.Deg2Rad;
                    // metres in from the nearest edge
                    float edge = Mathf.Min(Mathf.Min(r - (T.TierR0 + .3f), T.TierR1 - r), Mathf.Min((b - T.BeachB0) * round, (T.BeachB1 - b) * round));
                    var on = T.BridgeLocal(p);
                    if (on.x > -.6f && on.x < T.BridgeLen + .6f) edge = Mathf.Min(edge, Mathf.Abs(on.y) - T.BridgeW * .5f - .02f);
                    foreach (var c in carpets)
                    {
                        // (Strip: a box, its width across and its length along)
                        var q = c.InverseTransformPoint(transform.TransformPoint(new Vector3(x, 0f, z)));
                        var s = c.lossyScale;
                        edge = Mathf.Min(edge, Mathf.Max((Mathf.Abs(q.x) - .5f) * s.x, (Mathf.Abs(q.z) - .5f) * s.z) - .01f);
                    }
                    float rough = Mathf.PerlinNoise(x * 4.3f + 31f, z * 4.3f + 57f) - .5f;
                    float full = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge + rough * .10f) / .17f));
                    float mounds = (Mathf.PerlinNoise(x * .85f + 11f, z * .85f + 5f) - .5f) * .024f + (Mathf.PerlinNoise(x * 2.6f + 3f, z * 2.6f + 71f) - .5f) * .010f;
                    float across = (b - T.CrabB) * round, side = Mathf.Max(0f, Mathf.Max(across + 1.05f, -2.2f - across));        // off the dens' rocks behind the file
                    float rocks = new Vector2(side, Mathf.Max(0f, Mathf.Min(Mathf.Max(0f, r - T.RockIn), Mathf.Max(0f, T.RockOut - r)))).magnitude;
                    float h = (Lies + mounds + .035f * Mathf.Exp(-rocks * rocks / .09f)) * full;
                    bedAt[j * BedX + i] = new Vector2(h, Mathf.Max(0f, h - Least));
                }
            bed = new Texture2D(BedX, BedZ, TextureFormat.RGFloat, false, true) { name = "RM beach bed", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            bed.SetPixelData(bedAt, 0);
            bed.Apply(false, true);
        }

        public int Carpets { get; private set; }

        // The bed under a point of the beach's frame (x: rest height, y: how far it can be pressed); nothing off it.
        Vector2 BedAt(Vector3 p)
        {
            int i = Mathf.FloorToInt((p.x + HalfX) / BedCell), j = Mathf.FloorToInt((p.z + HalfZ) / BedCell);
            return i < 0 || j < 0 || i >= BedX || j >= BedZ ? Vector2.zero : bedAt[j * BedX + i];
        }

        // A grid over where there is sand, every bed cell and a quarter.
        Mesh SandMesh()
        {
            const int nx = 128, nz = 294;
            var v = new Vector3[(nx + 1) * (nz + 1)];
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                    v[j * (nx + 1) + i] = new Vector3(-HalfX + 2f * HalfX * i / nx, 0f, -HalfZ + 2f * HalfZ * j / nz);
            bool Some(int a)
            {
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (BedAt(v[a] + new Vector3(dx, 0f, dz) * BedCell).x > .004f) return true;
                return false;
            }
            var some = new bool[v.Length];
            for (int a = 0; a < v.Length; a++) some[a] = Some(a);
            var t = new List<int>(nx * nz * 6);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, c = a + nx + 1;
                    if (!(some[a] || some[a + 1] || some[c] || some[c + 1])) continue;
                    t.Add(a); t.Add(c); t.Add(a + 1);
                    t.Add(a + 1); t.Add(c); t.Add(c + 1);
                }
            var m = new Mesh { name = "RM beach sand", vertices = v };          // (38,055 corners: 16 bits do)
            m.SetTriangles(t, 0, false);
            m.bounds = new Bounds(new Vector3(0f, .05f, 0f), new Vector3(2f * HalfX, .3f, 2f * HalfZ));
            m.UploadMeshData(true);
            return m;
        }

        // What the sand is made of up close: loose round grains of many sizes side by side (r, g how a face leans, b how much
        // of one is there), scattered over a tile once as the map loads; its mips fade it out far off.
        static Texture2D GrainMap()
        {
            const int n = GrainSide;
            var top = new float[n * n];
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 128, 0, 255);
            uint s = 20261227;
            float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s >> 8) / 16777216f; }
            const float perM = n / GrainTile;
            for (int k = 0; k < 52_000; k++)
            {
                float x = Next() * n, y = Next() * n, u = Next();
                float r = (.0024f + .0042f * u * u * u) * perM, lift = Next() * .5f * r;
                int x0 = Mathf.FloorToInt(x - r), x1 = Mathf.CeilToInt(x + r), y0 = Mathf.FloorToInt(y - r), y1 = Mathf.CeilToInt(y + r);
                for (int j = y0; j <= y1; j++)
                    for (int i = x0; i <= x1; i++)
                    {
                        float dx = (i + .5f - x) / r, dy = (j + .5f - y) / r, d = dx * dx + dy * dy;
                        if (d >= 1f) continue;
                        float h = Mathf.Sqrt(1f - d), z = lift + h * r;
                        int at = (j & (n - 1)) * n + (i & (n - 1));
                        if (z <= top[at]) continue;
                        top[at] = z;
                        px[at] = new Color32((byte)(127.5f + 127f * dx), (byte)(127.5f + 127f * dy), (byte)(255f * h), 255);
                    }
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "RM beach grain", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat, anisoLevel = 2 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // ------------------------------------------------------------------ each frame

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (main == null || !main.isActiveAndEnabled) main = Camera.main;
            var eye = RoyalMenagerieFx.CheckEye != null ? RoyalMenagerieFx.CheckEye : main != null ? main.transform : null;
            if (eye == null) return;
            Vector3 at = transform.InverseTransformPoint(eye.position);
            bool near = at.sqrMagnitude < Far * Far;
            if (grainDrawn.enabled != near) grainDrawn.enabled = kickDrawn.enabled = near;
            if (!near) { away = true; return; }
            Vector3 ahead = transform.InverseTransformDirection(eye.forward);
            ahead.y = 0f;
            at += Vector3.ClampMagnitude(ahead, 1f) * (EyeHalf * .55f);
            grains.SetVector("_Eye", new Vector4(at.x, at.z, EyeHalf, 0f));
            if (dt > 0f) Feet(dt);
            kick.SetFloat("_Clock", Clock);
        }

        void OnDestroy()
        {
            if (tracks != null) tracks.Release();
            foreach (Object o in new Object[] { tread, tracks, bed, grain, sand, grains, kick, sandMesh, grainMesh, kickMesh }) if (o != null) Destroy(o);
        }
    }
}
