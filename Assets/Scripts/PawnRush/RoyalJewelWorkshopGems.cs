using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> AfterGems = d =>
        {
            if (RoyalJewelWorkshopGems.Enabled) d.gameObject.AddComponent<RoyalJewelWorkshopGems>().Set(d);
        };
    }

    // The royal jewel workshop's light in its jewels (R1123, 2026-12-22; the user: "빛이 보석에 투영되는 반사 프로트콜 및 투과 되는
    // 연출도 디테일하게 잡아"). The three jewels the lights start from and the two prisms keep their models' own cut: their facets
    // are read from the mesh and given to JewelGem.shader as planes, which follows light through them (mirrored, bent by colour,
    // tinted, mirrored inside). What gets out is counted by JewelPhotons.compute, some photons a frame for the jewel whose turn
    // it is, and laid on the floor, the walls and the players round it by JewelCast.shader; the source wanders by a finger's
    // width, so the patches live. 12-25: so do the two stones in the ceiling the prisms' lights come in by (the user: "빛이 천장에
    // 있을 때 디테일"), lit from over them. The mirrors show the lights (JewelMirror.shader). A picture only: whom a light carries and
    // where to is untouched, and nothing goes over the network. Without compute shaders only the thrown patches are left out.
    [DefaultExecutionOrder(1210)]
    public sealed class RoyalJewelWorkshopGems : MonoBehaviour
    {
        public static bool Enabled = true;
        public const int MapSize = 256, Photons = 131072, MostFacets = 128;
        public const float Near = 26f, WellNear = 36f, WellFade = 9f, CastReach = 5f, Shell = 1.3f, Blend = .1f;
        const string Folder = "RoyalJewelWorkshopFx/Gems/", MirrorSlot = "JW_Mirror";
        static readonly string[] GemSlots = { "JW_Amethyst", "JW_Emerald", "JW_RoseGem", "JW_Prism", "JW_Sunstone" };

        sealed class Gem
        {
            public string name;
            public bool prism, well;                        // well: in the ceiling, over a prism
            public Vector3 centre;                          // the frame's
            public readonly List<Vector4> facets = new List<Vector4>();
            public readonly List<Vector3> inner = new List<Vector3>();     // the ways of the light from its heart (unit)
            public MeshRenderer shown, cast;
            public Material look, lay;
            public Mesh mesh;
            public RenderTexture map;
            public Vector4 absorb, ior;
            public float strength;
        }

        readonly List<Gem> gems = new List<Gem>();
        readonly List<Mesh> stripped = new List<Mesh>();
        RoyalJewelWorkshopDressing dressing;
        Transform frame;
        ComputeShader photons;
        ComputeBuffer counts;
        uint[] zero;
        Material mirror, silver;
        int kTrace, kResolve, turn, mirrorsLeft = 6;
        uint tick;

        public int Jewels => gems.FindAll(g => !g.well).Count;
        public int Wells => gems.FindAll(g => g.well).Count;
        public int Mirrors { get; private set; }
        public int MostPlanes { get; private set; }
        public bool Ready { get; private set; }

        public void Set(RoyalJewelWorkshopDressing d)
        {
            dressing = d;
            frame = d.transform.Find(B.FrameName) ?? d.transform;
            StartCoroutine(Build());
        }

        IEnumerator Build()
        {
            // the far halves and the lifted copies come some frames later; a jewel is cut out of all of them at once
            for (int i = 0; i < 240 && !dressing.ZFixDone; i++) yield return null;
            yield return null;
            Shader look = Resources.Load<Shader>(Folder + "JewelGem"), lay = Resources.Load<Shader>(Folder + "JewelCast"), glass = Resources.Load<Shader>(Folder + "JewelMirror");
            if (look == null || !look.isSupported) { Debug.LogWarning("[왕실 세공실 보석] JewelGem 셰이더가 없거나 안 됨: 모델 재질 그대로"); yield break; }
            Find();
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cube = box.GetComponent<MeshFilter>().sharedMesh;
            Destroy(box);
            photons = SystemInfo.supportsComputeShaders ? Resources.Load<ComputeShader>(Folder + "JewelPhotons") : null;
            if (photons != null && lay != null && lay.isSupported && photons.HasKernel("Trace") && photons.IsSupported(photons.FindKernel("Trace")))
            {
                photons = Instantiate(photons);
                kTrace = photons.FindKernel("Trace");
                kResolve = photons.FindKernel("Resolve");
                counts = new ComputeBuffer(MapSize * MapSize * 3, 4);
                zero = new uint[MapSize * MapSize * 3];
            }
            else photons = null;
            foreach (var g in gems)
            {
                Cut(g);
                if (g.mesh == null) continue;
                Show(g, look, lay, cube);
                if (photons != null) for (int i = 0; i < 12; i++) Shine(g, i == 0 ? 1f : 1f / (i + 1));
                yield return null;
            }
            gems.RemoveAll(g => g.mesh == null);
            if (glass != null && glass.isSupported)
            {
                mirror = new Material(glass) { name = "JW mirror (shows the lights)" };
                silver = Resources.Load<Material>("RoyalJewelWorkshop/Materials/" + MirrorSlot);
                Polish();
            }
            Ready = true;
            Debug.Log("[왕실 세공실 보석] 보석 " + gems.Count + " · 깎임면 최대 " + MostPlanes + " · 거울 " + Mirrors + (photons != null ? " · 비추는 빛알 " + Photons : " · 비추기 없음"));
        }

        // Where the lights start (a jewel) or fall (a prism), and the ways they leave it.
        void Find()
        {
            foreach (var line in dressing.GetComponentsInChildren<LightLine>(true))
            {
                bool onto = line.name.StartsWith("JW light (onto", StringComparison.Ordinal);
                bool bent = line.transform.parent.Find("JW light (to the mirror)") != null;
                bool start = line.name == (bent ? "JW light (to the mirror)" : "JW light (to the frame)");
                if (!onto && !start) continue;
                Vector3 at = Local(line, onto ? line.To : line.From);
                if (gems.Exists(g => (g.centre - at).sqrMagnitude < .25f)) continue;
                gems.Add(new Gem { name = (onto ? "prism " : "jewel ") + (gems.Count + 1), prism = onto, centre = at });
            }
            foreach (var line in dressing.GetComponentsInChildren<LightLine>(true))
            {
                Vector3 at = Local(line, line.From);
                if (!line.name.StartsWith("JW light (onto", StringComparison.Ordinal) || line.name.Contains("beyond") || gems.Exists(g => (g.centre - at).sqrMagnitude < .25f)) continue;
                var well = new Gem { name = "ceiling stone " + (gems.FindAll(g => g.well).Count + 1), well = true, centre = at };
                Way(well, Vector3.up);
                gems.Add(well);
            }
            foreach (var line in dressing.GetComponentsInChildren<LightLine>(true))
            {
                Vector3 a = Local(line, line.From), b = Local(line, line.To);
                foreach (var g in gems)
                {
                    if ((a - g.centre).sqrMagnitude < .0025f) Way(g, b - a);
                    else if ((b - g.centre).sqrMagnitude < .0025f) Way(g, a - b);
                }
            }
        }

        static void Way(Gem g, Vector3 d)
        {
            if (d.sqrMagnitude < 1e-4f || g.inner.Count >= 5) return;
            d.Normalize();
            if (!g.inner.Exists(w => Vector3.Dot(w, d) > .999f)) g.inner.Add(d);
        }

        Vector3 Local(LightLine line, Vector3 p) => frame.InverseTransformPoint(line.transform.parent.TransformPoint(p));

        // Takes the jewel out of the models (each distance's) and reads its cut from the finest.
        void Cut(Gem g)
        {
            Vector3 middle = frame.TransformPoint(g.centre);
            var best = new List<Vector3>();
            foreach (var r in dressing.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                if (!Array.Exists(mats, IsGem) || r.bounds.SqrDistance(middle) > .25f) continue;
                var f = r.GetComponent<MeshFilter>();
                var mesh = f != null ? f.sharedMesh : null;
                if (mesh == null || !mesh.isReadable) continue;
                var v = mesh.vertices;
                Mesh copy = null;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    if (!IsGem(mats[s]) || mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                    var t = mesh.GetTriangles(s);
                    var keep = new List<int>();
                    var mine = new List<Vector3>();
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = At(r, v[t[i]], g), b = At(r, v[t[i + 1]], g), c = At(r, v[t[i + 2]], g);
                        if (Of(a, g) && Of(b, g) && Of(c, g)) { mine.Add(a); mine.Add(b); mine.Add(c); }
                        else { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                    }
                    if (mine.Count == 0) continue;
                    if (mine.Count > best.Count) best = mine;
                    if (copy == null) { copy = Instantiate(mesh); copy.name = mesh.name + " (its jewel apart)"; stripped.Add(copy); }
                    copy.SetTriangles(keep, s, false);
                }
                if (copy != null) f.sharedMesh = copy;
            }
            if (best.Count < 12) return;
            var normals = new List<Vector3>();
            for (int i = 0; i < best.Count; i += 3)
            {
                Vector3 n = Vector3.Cross(best[i + 1] - best[i], best[i + 2] - best[i]);
                if (n.magnitude < 1e-7f) { normals.Add(Vector3.up); normals.Add(Vector3.up); normals.Add(Vector3.up); continue; }
                n.Normalize();
                float d = Vector3.Dot(n, (best[i] + best[i + 1] + best[i + 2]) / 3f);
                if (d < 0f) { n = -n; d = -d; (best[i + 1], best[i + 2]) = (best[i + 2], best[i + 1]); }
                int same = g.facets.FindIndex(p => Vector3.Dot(p, n) > .9992f && Mathf.Abs(p.w - d) < .003f);
                if (same < 0) { g.facets.Add(new Vector4(n.x, n.y, n.z, d)); same = g.facets.Count - 1; }
                n = g.facets[same];
                normals.Add(n); normals.Add(n); normals.Add(n);
            }
            if (g.facets.Count > MostFacets) { Debug.LogWarning("[왕실 세공실 보석] 깎임면이 너무 많음: " + g.name + " " + g.facets.Count); g.facets.RemoveRange(MostFacets, g.facets.Count - MostFacets); }
            MostPlanes = Mathf.Max(MostPlanes, g.facets.Count);
            var index = new int[best.Count];
            for (int i = 0; i < index.Length; i++) index[i] = i;
            g.mesh = new Mesh { name = "JW " + g.name + " (its own cut)" };
            g.mesh.SetVertices(best);
            g.mesh.SetNormals(normals);
            g.mesh.SetTriangles(index, 0);
        }

        // A jewel sits round its light; a prism stands taller, its light in its lower half. The strips of light in the floor's
        // grooves (the prism's slot too) lie further down.
        static bool Of(Vector3 p, Gem g) => p.x * p.x + p.z * p.z < .81f && p.y > -.9f && p.y < (g.prism ? 1.4f : .9f);

        static bool IsGem(Material m) => m != null && Array.Exists(GemSlots, s => m.name.StartsWith(s, StringComparison.Ordinal));
        Vector3 At(Renderer r, Vector3 v, Gem g) => frame.InverseTransformPoint(r.transform.TransformPoint(v)) - g.centre;

        void Show(Gem g, Shader look, Shader lay, Mesh cube)
        {
            var at = new GameObject("JW " + g.name + " (light goes through it)").transform;
            at.SetParent(frame, false);
            at.localPosition = g.centre;
            at.gameObject.AddComponent<MeshFilter>().sharedMesh = g.mesh;
            g.look = new Material(look) { name = "JW " + g.name };
            // amethyst, emerald, rose by where they stand (the first, second and third light); the prisms clear
            int kind = g.well ? 4 : g.prism ? 3 : g.centre.z < 45f ? 0 : g.centre.z < 80f ? 1 : 2;
            g.look.SetColor("_Tint", new[] { new Color(.55f, .2f, .85f), new Color(.12f, .75f, .38f), new Color(.95f, .38f, .52f), new Color(.86f, .93f, 1f), new Color(1f, .95f, .84f) }[kind]);
            g.absorb = new[] { new Vector4(2f, 5.2f, .45f), new Vector4(7f, .7f, 3.4f), new Vector4(.2f, 4.2f, 2.6f), new Vector4(.10f, .05f, .03f), new Vector4(.02f, .05f, .14f) }[kind];
            g.ior = g.prism ? new Vector4(1.55f, 1.60f, 1.67f) : new Vector4(1.72f, 1.77f, 1.85f);
            g.look.SetVector("_Absorb", g.absorb);
            g.look.SetVector("_Ior", g.ior);
            g.look.SetFloat("_Floor", g.well ? (g.centre.z < 120f ? B.PolishY : B.ShelfY) : g.centre.y - RoyalJewelWorkshopTimes.JewelUp);
            var planes = new Vector4[MostFacets];
            g.facets.CopyTo(planes);
            g.look.SetVectorArray("_Facets", planes);
            g.look.SetFloat("_FacetCount", g.facets.Count);
            g.look.SetFloat("_Bounces", Light ? 3f : 6f);
            Vector4[] a = new Vector4[5], b = new Vector4[5];
            for (int i = 0; i < g.inner.Count; i++) b[i] = g.inner[i] * 1.2f;
            g.look.SetVectorArray("_InnerA", a);
            g.look.SetVectorArray("_InnerB", b);
            g.look.SetFloat("_InnerCount", g.inner.Count);
            g.shown = at.gameObject.AddComponent<MeshRenderer>();
            g.shown.sharedMaterial = g.look;
            g.shown.shadowCastingMode = ShadowCastingMode.Off;      // it lets the light through
            if (photons == null) return;
            g.map = new RenderTexture(MapSize, MapSize, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "JW " + g.name + " thrown light", enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            g.map.Create();
            g.lay = new Material(lay) { name = "JW " + g.name + " thrown light" };
            g.lay.SetTexture("_Map", g.map);
            g.lay.SetFloat("_Reach", CastReach);
            g.lay.SetFloat("_Strength", g.strength = g.well ? 9f : g.prism ? 1.5f : kind == 2 ? 6.5f : 11f);
            g.lay.SetFloat("_Cut", g.prism ? 4f : 1.15f);
            var over = new GameObject("JW " + g.name + "'s thrown light");
            over.transform.SetParent(at, false);
            over.AddComponent<MeshFilter>().sharedMesh = cube;
            g.cast = over.AddComponent<MeshRenderer>();
            g.cast.sharedMaterial = g.lay;
            g.cast.shadowCastingMode = ShadowCastingMode.Off;
            g.cast.localBounds = new Bounds(Vector3.zero, Vector3.one * (2f * CastReach));
        }

        // A small graphics chip (a laptop's own): half the bounces, a quarter of the photons.
        static bool Light => SystemInfo.graphicsMemorySize < 3000 || SystemInfo.graphicsDeviceVendorID == 0x8086;
        static int Count => Light ? Photons / 4 : Photons;

        // Some more of the light it lets out.
        void Shine(Gem g, float blend)
        {
            float t = Time.time;
            counts.SetData(zero);
            photons.SetInt("_Size", MapSize);
            photons.SetInt("_Photons", Count);
            photons.SetInt("_FacetCount", g.facets.Count);
            photons.SetInt("_Frame", (int)(tick++ & 0xffffff));
            photons.SetVectorArray("_Facets", Planes(g));
            photons.SetVector("_Absorb", g.absorb);
            // colours spread further than in the look: the patches fall from a lamp far smaller than a real one's
            float mid = g.ior.y, spread = g.prism ? 2.2f : 2f;
            photons.SetVector("_Ior", new Vector4(mid + (g.ior.x - mid) * spread, mid, mid + (g.ior.z - mid) * spread));
            var sway = new Vector3(Mathf.Sin(t * .53f) + .5f * Mathf.Sin(t * 1.31f), Mathf.Sin(t * .41f + 1f), Mathf.Cos(t * .47f) + .5f * Mathf.Sin(t * 1.13f + 2f)) * .012f;
            photons.SetVector("_Source", new Vector4(sway.x, sway.y, sway.z, g.well ? .62f : g.prism ? .16f : .022f));
            photons.SetVector("_Fall", g.prism || g.well ? new Vector4(0f, -1f, 0f, 1f) : Vector4.zero);
            photons.SetVector("_Stand", g.well ? new Vector4(9f, 0f) : g.prism ? new Vector4(.66f, .5f) : new Vector4(.33f, .33f));
            photons.SetFloat("_Shell", Shell);
            photons.SetFloat("_Blend", blend);
            photons.SetBuffer(kTrace, "_Counts", counts);
            photons.Dispatch(kTrace, Count / 256, 1, 1);
            photons.SetBuffer(kResolve, "_CountsIn", counts);
            photons.SetTexture(kResolve, "_Map", g.map);
            photons.Dispatch(kResolve, MapSize / 8, MapSize / 8, 1);
        }

        readonly Vector4[] planesNow = new Vector4[MostFacets];
        Vector4[] Planes(Gem g)
        {
            Array.Clear(planesNow, 0, MostFacets);
            g.facets.CopyTo(planesNow);
            return planesNow;
        }

        // The models' mirror slots show the lights; the far halves are painted some frames later, so a few times.
        void Polish()
        {
            if (silver == null) return;
            foreach (var r in dressing.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++) if (mats[i] == silver) { mats[i] = mirror; any = true; Mirrors++; }
                if (any) r.sharedMaterials = mats;
            }
        }

        void LateUpdate()
        {
            Shader.SetGlobalMatrix("_JWToHall", frame.worldToLocalMatrix);
            Shader.SetGlobalVector("_JWHallLo", new Vector4(B.HallX0, B.VatFloor, 0f));
            Shader.SetGlobalVector("_JWHallHi", new Vector4(B.HallX1, B.Ceiling, B.HallZ1));
            Shader.SetGlobalVector("_JWOpen", new Vector4(B.SkyX0, B.SkyX1, B.SkyZ0, B.SkyZ1));
            if (!Ready) return;
            if (mirror != null && mirrorsLeft > 0 && Time.frameCount % 10 == 0) { mirrorsLeft--; Polish(); }
            if (photons == null || Time.deltaTime <= 0f) return;
            var eye = Camera.main;
            Gem next = null;
            for (int i = 0; i < gems.Count; i++)
            {
                var g = gems[(turn + i) % gems.Count];
                float away = eye == null ? 0f : (frame.InverseTransformPoint(eye.transform.position) - g.centre).magnitude;
                bool near = away < (g.well ? WellNear : Near);
                if (g.well && near) g.lay.SetFloat("_Strength", g.strength * Mathf.Clamp01((WellNear - away) / WellFade));      // seen from the floor far under it: no sudden end
                g.cast.enabled = near;
                if (near && next == null && g.cast.isVisible) next = g;
            }
            if (next == null) return;
            turn = gems.IndexOf(next) + 1;
            Shine(next, Blend);
        }

        // What a frame of it costs this GPU (ms, waited for).
        public float Cost(int runs = 60)
        {
            if (photons == null || gems.Count == 0) return 0f;
            var one = new uint[1];
            counts.GetData(one, 0, 0, 1);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < runs; i++) Shine(gems[i % gems.Count], Blend);
            counts.GetData(one, 0, 0, 1);
            return (float)clock.Elapsed.TotalMilliseconds / runs;
        }

        void OnDestroy()
        {
            counts?.Release();
            foreach (var g in gems)
            {
                if (g.map != null) { g.map.Release(); Destroy(g.map); }
                Destroy(g.look); Destroy(g.lay); Destroy(g.mesh);
            }
            foreach (var m in stripped) Destroy(m);
            Destroy(mirror);
            if (photons != null) Destroy(photons);
        }
    }
}
