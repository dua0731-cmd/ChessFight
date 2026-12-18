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
    //    (renderers only). The decals follow the same lines (FlagDrillYardBuilder.WayLines), one run a leg of a line, so a
    //    ramp's leg is its own run and every turn, ramp foot and ramp top has a chevron Lead in from it.
    //  - One chevron every Spacing (5 m), the first Lead in, while Tail is left before the leg's end; a leg shorter than that
    //    keeps one. They stay where they are; a soft brightness wave runs over them the way's way (WaveSpeed m/s, a crest
    //    every WaveLength m), never below Low.
    //  - In the mast forest a chevron that would fall on a halyard's line (where the rope lies and the crew stand) moves on
    //    past it: gold paint on the rope and the hoisters' boots is not wanted.
    //  - The halyards' "low third" (where a taut rope is jumped: the builder's gold strip "FDY halyard low third") becomes a
    //    soft gold band decal on the stone, its two long edges brighter, the same gold: floor guidance like the chevrons.
    // Projected straight down (a riser or a wall lets it go: the material's angle fade); each culled past DrawDistance.
    // Pictures only, from Time: nothing of the course changes.
    public sealed class FlagDrillYardWayDecals : MonoBehaviour
    {
        public const float Spacing = 5f;   // m between chevrons (the knight stables' and the kitchen's 5 m)
        const float Lead = 1f, Tail = .5f, WaveSpeed = 3f, WaveLength = 10f, Low = .4f;
        const float Size = 1.05f, DrawDistance = 30f, Depth = 1.2f, RopeClear = .9f;
        const float BandDepth = .3f, BandLevel = .8f;
        public static bool Enabled = true;   // off: the builder's bar arrows and strips stay (a switch for before / after pictures)
        // the knight stables' gold: the gallery's paler gold went faint on the pale parade sand and the flagstones
        static readonly Color Gold = new Color(1f, .5f, .04f);

        sealed class Run { public Vector3 from, dir; public float length; public readonly List<Component> marks = new List<Component>(); public readonly List<float> at = new List<float>(); }

        readonly List<Run> runs = new List<Run>();
        readonly List<Component> bands = new List<Component>();

        public int Chevrons { get { int n = 0; foreach (var r in runs) n += r.marks.Count; return n; } }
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
            foreach (var points in B.WayLines())
                for (int i = 1; i < points.Length; i++)
                    AddRun(frame, frame.TransformPoint(points[i - 1] + new Vector3(0f, .03f, 0f)),
                           frame.TransformPoint(points[i] + new Vector3(0f, .03f, 0f)), material);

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
                p.pivot = Vector3.zero;
                p.size = new Vector3(t.lossyScale.x, t.lossyScale.z, BandDepth);
                p.drawDistance = DrawDistance;
                p.fadeScale = .85f;
                p.startAngleFade = 45f;
                p.endAngleFade = 70f;
                p.fadeFactor = BandLevel;
                bands.Add(p);
            }

            Tick(Time.time);
            Debug.Log("[깃발 연무뜰 길 안내] 데칼 갈매기표 " + runs.Count + "구간 · " + Chevrons + "개 · 낮은 3분의 1 띠 " + bands.Count
                      + "개 (노란 막대 화살표 조각 " + hidden + "개 가림)");
#endif
        }

        void AddRun(Transform frame, Vector3 from, Vector3 to, Material material)
        {
#if CF_URP
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < .8f) return;
            var run = new Run { from = from, dir = d / length, length = length };
            float first = Mathf.Min(Lead, length * .5f);
            int count = 1 + Mathf.Max(0, Mathf.FloorToInt((length - Tail - first) / Spacing));
            for (int i = 0; i < count; i++)
            {
                float s = OffTheRopes(frame, run, first + i * Spacing);
                if (s > length - .2f) continue;
                run.at.Add(s);
                var go = new GameObject("FDY way chevron (decal)");
                go.transform.SetParent(transform, true);
                var p = go.AddComponent<DecalProjector>();
                p.material = material;
                p.pivot = Vector3.zero;
                p.size = new Vector3(Size, Size, Depth);
                p.drawDistance = DrawDistance;
                p.fadeScale = .85f;
                p.startAngleFade = 45f;
                p.endAngleFade = 70f;
                run.marks.Add(p);
            }
            if (run.marks.Count > 0) runs.Add(run);
#endif
        }

        // `s` along the run, moved on past any halyard's line it would fall on (in the mast forest, on its floor).
        static float OffTheRopes(Transform frame, Run run, float s)
        {
            float along = Mathf.Abs(Vector3.Dot(frame.InverseTransformDirection(run.dir), Vector3.forward));
            for (int pass = 0; pass < 3; pass++)
            {
                Vector3 p = frame.InverseTransformPoint(run.from + run.dir * s);
                if (p.y > .5f || Mathf.Abs(p.x) > B.ForestX || p.z < B.ForestZ0 || p.z > B.ForestZ1) return s;
                float moved = 0f;
                foreach (float z in B.MastZ)
                {
                    float dz = Mathf.Abs(p.z - z);
                    if (dz >= RopeClear) continue;
                    // on past the line, the way it runs (northward here)
                    float ahead = Mathf.Sign(Vector3.Dot(frame.InverseTransformDirection(run.dir), Vector3.forward)) * (p.z - z) >= 0f
                                  ? RopeClear - dz : RopeClear + dz;
                    moved = (ahead + .1f) / Mathf.Max(along, .2f);
                    break;
                }
                if (moved <= 0f) return s;
                s += moved;
            }
            return s;
        }

        void Update() => Tick(Time.time);

        void Tick(float time)
        {
#if CF_URP
            foreach (var run in runs)
            {
                // projected straight down, the chevron's point (+y) along the way
                Vector3 flat = Vector3.ProjectOnPlane(run.dir, Vector3.up);
                var turn = Quaternion.LookRotation(Vector3.down, flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward);
                for (int i = 0; i < run.marks.Count; i++)
                {
                    float s = run.at[i];
                    var p = (DecalProjector)run.marks[i];
                    p.transform.SetPositionAndRotation(run.from + run.dir * s, turn);
                    float wave = .5f + .5f * Mathf.Cos(2f * Mathf.PI * (time * WaveSpeed - s) / WaveLength);
                    p.fadeFactor = Low + (1f - Low) * wave * wave;
                }
            }
#endif
        }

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
