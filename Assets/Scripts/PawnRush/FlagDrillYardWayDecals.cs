using System;
using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using B = ChessFight.PawnRush.FlagDrillYardBuilder;

namespace ChessFight.PawnRush
{
    public sealed partial class FlagDrillYardDressing
    {
        static readonly Action<FlagDrillYardDressing> WayDecals = d => FlagDrillYardWayDecals.Make(d.transform);
    }

    // The flag drill yard's way on the floor as gold chevron decals (R1080 12-18; the user: "깃발 연무뜰 연출 효과를 한다
    // 바닥안내는 대연회장 같이 5m 데칼로 나머지 연출은 실사에 가깝게 진행해"). The knight stables' way as it is
    // (KnightStablesWayDecals: the banquet hall's T_Turn_Chevron in gold, laid with the portrait gallery's URP decal material
    // PG Glow Decal; neither of their files is touched):
    //  - The builder's gold bar arrows ("FDY arrow", FlagDrillYardBuilder.TheWay: a ">" of two bars every 4 m) stop drawing
    //    (renderers only). The decals follow the same lines (FlagDrillYardBuilder.WayLines).
    //  - The chevrons flow along the lines, 5 m apart, as on every map (WayDecalFlow; the user 12-22: "기준을 동물원 길 안내
    //    데칼처럼 흐르는 데칼로 맞추고 간격 5m로 모든 맵 맞춰" - before that they stood still under a brightness wave).
    //  - In the mast forest a chevron goes out before a halyard's line and comes in again past it: gold paint on the rope
    //    and the hoisters' boots is not wanted.
    //  - The halyards' "low third" (where a taut rope is jumped: the builder's gold strip "FDY halyard low third") becomes a
    //    soft gold band decal on the stone, its two long edges brighter, the same gold: floor guidance like the chevrons.
    // Projected straight down (a riser or a wall lets it go: the material's angle fade); each culled past DrawDistance.
    // Pictures only, from Time: nothing of the course changes.
    public sealed class FlagDrillYardWayDecals : MonoBehaviour
    {
        const float Size = 1.05f, DrawDistance = 30f, RopeClear = .9f;
        const float BandLevel = .8f;
        public static bool Enabled = true;   // off: the builder's bar arrows and strips stay (a switch for before / after pictures)
        // the knight stables' gold: the gallery's paler gold went faint on the pale parade sand and the flagstones
        static readonly Color Gold = new Color(1f, .5f, .04f);

        WayDecalFlow flow;
        readonly List<Component> bands = new List<Component>();

        public int Chevrons => flow != null ? flow.Marks : 0;
        public int Bands => bands.Count;

        // Called by the dressing (Edit mode too: the validation's dressed pictures), once.
        public static void Make(Transform content)
        {
            if (!Enabled || content == null || content.GetComponent<FlagDrillYardWayDecals>() != null) return;
            content.gameObject.AddComponent<FlagDrillYardWayDecals>().Lay();
        }

        void Lay()
        {
#if CF_URP
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[깃발 연무뜰 길 안내] 데칼 재질 또는 갈매기표가 없습니다");
                return;
            }
            var material = new Material(source) { name = "FDY way chevron" };
            material.SetTexture("Base_Map", Golden(chevron));

            Transform way = null;
            var hide = new List<Transform>();
            var thirds = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "FDY the way") way = t;
                else if (t.name == "FDY arrow") hide.Add(t);
                else if (t.name.StartsWith("FDY halyard low third", StringComparison.Ordinal)) thirds.Add(t);
            }
            int hidden = 0;
            foreach (var b in hide)
                foreach (var r in b.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = true; hidden++; }

            // the lines are in the section's frame (TheWay's group sits in it), on the floor one walks
            var frame = way != null && way.parent != null ? way.parent : transform;
            flow = new WayDecalFlow(frame, material, "FDY way chevron (decal)", Size, DrawDistance);
            flow.Shown = OffTheRopes;
            foreach (var points in B.WayLines()) flow.Add(Array.ConvertAll(points, p => p + Vector3.up * .03f), .1f);   // ramps, no stairs

            // the halyards' low thirds: a band each, along its strip (a unit cube scaled to the strip: YardKit.Box)
            var bandMaterial = new Material(source) { name = "FDY halyard low third (decal)" };
            bandMaterial.SetTexture("Base_Map", Band());
            foreach (var t in thirds)
            {
                var r = t.GetComponent<Renderer>();
                if (r == null) continue;
                r.forceRenderingOff = true;
                var go = new GameObject("FDY halyard low third (decal)");
                go.transform.SetParent(transform, true);
                // the strip's x along the rope, its z across: the decal's x and y the same, projected down its -y
                go.transform.SetPositionAndRotation(t.position, Quaternion.LookRotation(-t.up, t.forward));
                var p = go.AddComponent<DecalProjector>();
                p.material = bandMaterial;
                WayDecalBox.Fit(p, new Vector2(t.lossyScale.x, t.lossyScale.z), Vector3.forward);   // level
                p.drawDistance = DrawDistance;
                p.fadeScale = .85f;
                p.fadeFactor = BandLevel;
                bands.Add(p);
            }

            flow.Tick(Time.time);
            Debug.Log("[깃발 연무뜰 길 안내] 데칼 갈매기표 " + flow.Lines + "구간 · " + Chevrons + "개 · 낮은 3분의 1 띠 " + bands.Count
                      + "개 (노란 막대 화살표 조각 " + hidden + "개 가림)");
#endif
        }

        // In the mast forest, on its floor: none of a chevron over a halyard's line (where the rope lies and the crew stand).
        static float OffTheRopes(Vector3 p)
        {
            if (p.y > .5f || Mathf.Abs(p.x) > B.ForestX || p.z < B.ForestZ0 || p.z > B.ForestZ1) return 1f;
            float near = float.MaxValue;
            foreach (float z in B.MastZ) near = Mathf.Min(near, Mathf.Abs(p.z - z));
            return Mathf.Clamp01((near - RopeClear + .3f) / .3f);
        }

        void Update() => flow?.Tick(Time.time);

        // The chevron (not readable on the CPU) copied through the GPU and painted gold: its shape is its alpha times its
        // brightness (KnightStablesWayDecals').
        static Texture2D Golden(Texture2D chevron)
        {
            int w = chevron.width, h = chevron.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(chevron, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "FDY way chevron (gold)", wrapMode = TextureWrapMode.Clamp };
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float shape = c.a / 255f * Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f;
                px[i] = new Color(Gold.r, Gold.g, Gold.b, shape);
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // The low third's band (u along the rope, v across it): a faint gold fill, two brighter lines along its long edges,
        // its ends and edges soft.
        static Texture2D band;
        static Texture2D Band()
        {
            if (band != null) return band;
            const int W = 128, H = 32;
            band = new Texture2D(W, H, TextureFormat.RGBA32, true, true) { name = "FDY low third band", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, v = (y + .5f) / H;
                    float ends = Mathf.Clamp01(Mathf.Min(u, 1f - u) / .08f);
                    float across = Mathf.Abs(v - .5f) * 2f;                    // 0 middle .. 1 edge
                    float line = Mathf.Exp(-Mathf.Pow((across - .78f) / .09f, 2f));
                    float fill = .28f * Mathf.Clamp01((1f - across) / .25f);
                    float a = Mathf.Clamp01(line + fill) * ends * ends * (3f - 2f * ends);
                    px[y * W + x] = new Color(Gold.r, Gold.g, Gold.b, a);
                }
            band.SetPixels(px);
            band.Apply(true, true);
            return band;
        }
    }
}
