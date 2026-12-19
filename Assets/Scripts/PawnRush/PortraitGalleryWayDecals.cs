using System;
using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    public sealed partial class PortraitGalleryDressing
    {
        static readonly Action<PortraitGalleryDressing> WayDecals = d => d.gameObject.AddComponent<PortraitGalleryWayDecals>();
    }

    // The way on the floor as flowing gold chevrons (pg-shell 2026-12-13; the user: "바닥 길 안내 대연회장이랑 같이 데칼로 해",
    // PLAN.md 2 '예고 그래픽 · 바닥 길 안내 데칼'). The banquet hall's look (BanquetWayArrows: Resources/PawnRushMiniGames/Fx/
    // T_Turn_Chevron in soft gold, flowing the way on, each pulsing a little; that hall's code is not touched) but laid
    // with URP decals (PG Glow Decal, emissive), so a chevron lies on the stone's grain and goes over a step or a slope
    // instead of floating flat above it. The builder's gold bar arrows ("PG arrow", PortraitGalleryBuilder.TheWay: a
    // ">" of two bars every 4 m of each stretch) stop drawing (renderers only); each straight row of them becomes a run
    // the chevrons flow along, and the servants' stair (no arrows on it) gets its own run up the steps.
    // Few decals (one every 5 m of the way - 2 m until the user 12-19: "갈매기표도 5 m로"), each culled past
    // DrawDistance; pictures only, from Time.
    public sealed class PortraitGalleryWayDecals : MonoBehaviour
    {
        const float Spacing = 5f, Speed = .9f, Size = .8f, Ends = .6f, DrawDistance = 28f;   // m, m/s, m, m, m
        public static bool Enabled = true;   // off: the builder's bar arrows stay (a switch for before / after pictures)
        static readonly Color Gold = new Color(1f, .62f, .12f);

        sealed class Run { public Vector3 from, dir; public float length; public readonly List<Component> marks = new List<Component>(); }

        readonly List<Run> runs = new List<Run>();
        int hidden;

        void Start()
        {
#if CF_URP
            var dressing = GetComponent<PortraitGalleryDressing>();
            if (dressing == null || !Enabled) return;
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[초상화 회랑 길 안내] 데칼 재질 또는 갈매기표가 없습니다");
                return;
            }
            var material = new Material(source) { name = "PG way chevron" };
            material.SetTexture("Base_Map", Golden(chevron));

            // the builder's arrows: two bars each, in order; a straight row of them along one direction is one run
            var bars = dressing.FindAll("PG arrow");
            var arrows = new List<(Vector3 at, Vector3 dir)>();
            for (int i = 0; i + 1 < bars.Count; i += 2)
            {
                Vector3 dir = Vector3.ProjectOnPlane(bars[i].forward + bars[i + 1].forward, Vector3.up).normalized;
                Vector3 mid = (bars[i].position + bars[i + 1].position) * .5f + dir * .45f * Mathf.Cos(40f * Mathf.Deg2Rad);
                arrows.Add((mid, dir));
            }
            foreach (var b in bars)
                foreach (var r in b.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = true; hidden++; }
            int start = 0;
            for (int i = 1; i <= arrows.Count; i++)
            {
                bool same = i < arrows.Count && Vector3.Dot(arrows[i].dir, arrows[start].dir) > .995f &&
                            Vector3.Distance(arrows[i].at, arrows[i - 1].at) < 4.6f &&
                            Mathf.Abs(arrows[i].at.y - arrows[i - 1].at.y) < .2f;
                if (same) continue;
                var first = arrows[start];
                var last = arrows[i - 1];
                AddRun(first.at - first.dir * 1.5f, last.at + last.dir * 2f, material);
                start = i;
            }
            // the servants' stair, foot to head (no bar arrows on it): the decals take each step
            var way = dressing.FindAll("PG the way");
            var frame = way.Count > 0 && way[0].parent != null ? way[0].parent : transform;   // the section frame (TheWay's group sits in it)
            AddRun(frame.TransformPoint(new Vector3(12.5f, .03f, PortraitGalleryBuilder.StairZ0 - .3f)),
                   frame.TransformPoint(new Vector3(12.5f, PortraitGalleryBuilder.StairTop + .03f, PortraitGalleryBuilder.StairZ1 + .3f)), material);
            Tick(Time.time);
            int n = 0;
            foreach (var r in runs) n += r.marks.Count;
            Debug.Log("[초상화 회랑 길 안내] 데칼 갈매기표 " + runs.Count + "구간 · " + n + "개 (금 막대 화살표 " + arrows.Count + "개 가림)");
#endif
        }

        void AddRun(Vector3 from, Vector3 to, Material material)
        {
#if CF_URP
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < .8f) return;
            var run = new Run { from = from, dir = d / length, length = length };
            int count = Mathf.Max(1, Mathf.RoundToInt(length / Spacing));
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("PG way chevron (decal)");
                go.transform.SetParent(transform, true);
                var p = go.AddComponent<DecalProjector>();
                p.material = material;
                p.pivot = Vector3.zero;
                p.size = new Vector3(Size, Size, 1.2f);
                p.drawDistance = DrawDistance;
                p.fadeScale = .85f;
                // straight down; a face turned from it (a step's riser) lets the chevron go (the graph's angle fade)
                p.startAngleFade = 45f;
                p.endAngleFade = 70f;
                run.marks.Add(p);
            }
            runs.Add(run);
#endif
        }

        void Update() => Tick(Time.time);

        void Tick(float time)
        {
#if CF_URP
            foreach (var run in runs)
            {
                int n = run.marks.Count;
                float gap = run.length / n;
                // projected straight down, the chevron's point (+y) along the way; up the stair each tread takes its part
                Vector3 flat = Vector3.ProjectOnPlane(run.dir, Vector3.up);
                var turn = Quaternion.LookRotation(Vector3.down, flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward);
                for (int i = 0; i < n; i++)
                {
                    float s = Mathf.Repeat(i * gap + time * Speed, run.length);
                    var p = (DecalProjector)run.marks[i];
                    p.transform.SetPositionAndRotation(run.from + run.dir * s, turn);
                    // in at the run's start, out at its end, pulsing a little
                    float edge = Mathf.Clamp01(Mathf.Min(s, run.length - s) / Ends);
                    p.fadeFactor = edge * (.78f + .22f * Mathf.Sin(time * 3.2f + i * 1.7f));
                }
            }
#endif
        }

        // The chevron (not readable on the CPU) copied through the GPU and painted gold: its shape is its alpha times its
        // brightness, so the decal's emission (its colour) is gold where the chevron is and nothing elsewhere.
        static Texture2D Golden(Texture2D chevron)
        {
            int w = chevron.width, h = chevron.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(chevron, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "PG way chevron (gold)", wrapMode = TextureWrapMode.Clamp };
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
    }
}
