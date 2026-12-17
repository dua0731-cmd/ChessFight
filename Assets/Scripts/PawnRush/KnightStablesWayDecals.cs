using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    // The knight stables' way on the floor as flowing gold chevrons (R1072, 12-13; the user: "바닥에 안내 표시 대연회장 처럼
    // 데칼로 넣어"). The portrait gallery's way (PortraitGalleryWayDecals: the banquet hall's T_Turn_Chevron in soft gold, laid
    // with the gallery's URP decal material PG Glow Decal, flowing the way on and pulsing a little; neither hall's code is
    // touched): one system for the whole course, since the way runs through all three zones.
    //  - The builder's pale yellow bar arrows ("KS arrow", KnightStablesBuilder.TheWay: a ">" of two bars every 4 m) stop
    //    drawing (renderers only); each straight row of them becomes a run the chevrons flow along.
    //  - The stretches TheWay leaves bare get runs of their own so the way does not break: the hay bale stair (the two piles
    //    and the landing between), the loft walkway over the hatches, the ramp down, the forge stair up, the ridge catwalk
    //    past the chimney. Not the knights' leap over the ditch, the tack wall or the gatehouse bridge's rows: carried,
    //    climbed, ridden (the bridge's lanes are where the knights stand: a chevron there would paint their legs; the
    //    arrows' rows lead in and out of it).
    //  - Projected straight down (a riser or a wall lets the chevron go: the material's angle fade), so a chevron lies on
    //    the straw, the sand or the planks, steps over a bale and paints the 3D straws over the aisle floor too.
    //  - Sparse and still (the user, 12-13: "길 안내 데칼이 너무 잦아" - at 2 m they lay in rows): one chevron every Spacing,
    //    the first always Lead in from the run's start, so every turn, fork, stair foot and ramp top (each a run's start)
    //    has one and a run shorter than Spacing still keeps one. They no longer slide: a soft brightness wave runs over
    //    them in the way's direction (WaveSpeed m/s, one crest every WaveLength m), so the way still reads as flowing.
    // Each culled past DrawDistance; pictures only (Time), nothing of the course changes.
    public sealed class KnightStablesWayDecals : MonoBehaviour
    {
        public static float Spacing = 5f;   // m between chevrons (static, not const: the 3 m / 5 m comparison pictures)
        const float Lead = 1f, Tail = .5f, WaveSpeed = 3f, WaveLength = 10f, Low = .4f;
        const float Size = 1.05f, DrawDistance = 28f, Depth = 1.2f;
        public static bool Enabled = true;   // off: the builder's bar arrows stay (a switch for before / after pictures)
        // a deeper gold than the gallery's (1, .62, .12) and a little bigger: the stables' pale sand, flagstones and straw
        // took the gallery's chevron too faintly (12-13 pictures)
        static readonly Color Gold = new Color(1f, .5f, .04f);

        sealed class Run { public Vector3 from, dir; public float length; public readonly List<Component> marks = new List<Component>(); public readonly List<float> at = new List<float>(); }

        readonly List<Run> runs = new List<Run>();

        // Called by KnightStablesDressing.DressNow (Edit mode too: the validation's pictures), once the models are laid.
        public static void Make(Transform content)
        {
            if (!Enabled || content == null || content.GetComponent<KnightStablesWayDecals>() != null) return;
            content.gameObject.AddComponent<KnightStablesWayDecals>().Lay();
        }

        void Lay()
        {
#if CF_URP
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[나이트 마구간 길 안내] 데칼 재질 또는 갈매기표가 없습니다");
                return;
            }
            var material = new Material(source) { name = "KS way chevron" };
            material.SetTexture("Base_Map", Golden(chevron));

            // the builder's arrows: two bars each, in order; a straight row of them along one direction is one run
            Transform way = null;
            var bars = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "KS the way") way = t;
                else if (t.name == "KS arrow") bars.Add(t);
            }
            var arrows = new List<(Vector3 at, Vector3 dir)>();
            for (int i = 0; i + 1 < bars.Count; i += 2)
            {
                Vector3 dir = Vector3.ProjectOnPlane(bars[i].forward + bars[i + 1].forward, Vector3.up).normalized;
                Vector3 mid = (bars[i].position + bars[i + 1].position) * .5f + dir * .45f * Mathf.Cos(40f * Mathf.Deg2Rad);
                arrows.Add((mid, dir));
            }
            int hidden = 0;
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
                AddRun(first.at - first.dir * 1.5f, last.at + last.dir * 2f, material, Depth);
                start = i;
            }

            // the bare stretches, in the section's frame (TheWay's group sits in it), on the floor one walks
            var frame = way != null && way.parent != null ? way.parent : transform;
            void Bare(float x0, float y0, float z0, float x1, float y1, float z1) =>
                AddRun(frame.TransformPoint(new Vector3(x0, y0 + .03f, z0)), frame.TransformPoint(new Vector3(x1, y1 + .03f, z1)), material, Depth);
            const float X = -35f, H = KnightStablesTimes.BaleH, D = KnightStablesTimes.BaleD;
            float landing = KnightStablesBuilder.LandingY, loft = KnightStablesBuilder.LoftY;
            // ① the hay bale stair: up to the first pile, its steps (a line through the treads' middles), the landing,
            //    the second pile, the loft's landing, the walkway over the hatches to the hay door's turn
            Bare(X, 0f, 12.5f, X, 0f, KnightStablesBuilder.Pile1Z);
            Bare(X, H, KnightStablesBuilder.Pile1Z + D * .5f, X, landing, KnightStablesBuilder.LandingZ0 - D * .5f);
            Bare(X, landing, KnightStablesBuilder.LandingZ0, X, landing, KnightStablesBuilder.Pile2Z);
            Bare(X, landing + H, KnightStablesBuilder.Pile2Z + D * .5f, X, loft, KnightStablesBuilder.LoftZ0 - D * .5f);
            Bare(X, loft, KnightStablesBuilder.LoftZ0, X, loft, KnightStablesBuilder.StackZ0);
            Bare(X, loft, 34.5f, X, loft, 64.5f);
            // ①→② the ramp down from the loft's hay door to the yard
            Bare(KnightStablesBuilder.RampTopX, loft, KnightStablesBuilder.LoftZ1, KnightStablesBuilder.RampFootX, 0f, KnightStablesBuilder.LoftZ1);
            // ② the forge stair up to the roof landing, then the ridge catwalk past the chimney to the tack wall
            float sx = (KnightStablesBuilder.StairX0 + KnightStablesBuilder.StairX1) * .5f, roof = KnightStablesBuilder.RoofY;
            Bare(sx, 0f, KnightStablesBuilder.StairZ0 - .5f, sx, 0f, KnightStablesBuilder.StairZ0);
            Bare(sx, 0f, KnightStablesBuilder.StairZ0, sx, roof, KnightStablesBuilder.StairZ1);
            Bare(35f, roof, 50.5f, 35f, roof, KnightStablesBuilder.CatZ1 - .5f);
            Tick(Time.time);
            int n = 0;
            foreach (var r in runs) n += r.marks.Count;
            Debug.Log("[나이트 마구간 길 안내] 데칼 갈매기표 " + runs.Count + "구간 · " + n + "개 (노란 막대 화살표 " + arrows.Count + "개 · 조각 " + hidden + "개 가림)");
#endif
        }

        void AddRun(Vector3 from, Vector3 to, Material material, float depth)
        {
#if CF_URP
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < .8f) return;
            var run = new Run { from = from, dir = d / length, length = length };
            // the first Lead in (half the run if it is short), then every Spacing while Tail is left before the end
            float first = Mathf.Min(Lead, length * .5f);
            int count = 1 + Mathf.Max(0, Mathf.FloorToInt((length - Tail - first) / Spacing));
            for (int i = 0; i < count; i++)
            {
                run.at.Add(first + i * Spacing);
                var go = new GameObject("KS way chevron (decal)");
                go.transform.SetParent(transform, true);
                var p = go.AddComponent<DecalProjector>();
                p.material = material;
                p.pivot = Vector3.zero;
                p.size = new Vector3(Size, Size, depth);
                p.drawDistance = DrawDistance;
                p.fadeScale = .85f;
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
                // projected straight down, the chevron's point (+y) along the way; up a stair each tread takes its part
                Vector3 flat = Vector3.ProjectOnPlane(run.dir, Vector3.up);
                var turn = Quaternion.LookRotation(Vector3.down, flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward);
                for (int i = 0; i < n; i++)
                {
                    float s = run.at[i];
                    var p = (DecalProjector)run.marks[i];
                    p.transform.SetPositionAndRotation(run.from + run.dir * s, turn);
                    // the wave: a crest passes each chevron in the way's direction; never below Low, so none goes out
                    float wave = .5f + .5f * Mathf.Cos(2f * Mathf.PI * (time * WaveSpeed - s) / WaveLength);
                    p.fadeFactor = Low + (1f - Low) * wave * wave;
                }
            }
#endif
        }

        // The chevron (not readable on the CPU) copied through the GPU and painted gold: its shape is its alpha times its
        // brightness, so the decal's emission is gold where the chevron is and nothing elsewhere (PortraitGalleryWayDecals').
        static Texture2D Golden(Texture2D chevron)
        {
            int w = chevron.width, h = chevron.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(chevron, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "KS way chevron (gold)", wrapMode = TextureWrapMode.Clamp };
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
