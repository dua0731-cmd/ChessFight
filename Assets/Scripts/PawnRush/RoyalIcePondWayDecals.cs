using System;
using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using B = ChessFight.PawnRush.RoyalIcePondBuilder;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalIcePondDressing
    {
        static readonly Action<RoyalIcePondDressing> PondWayDecals = d =>
        {
            // on the builder's frame (the ice at section y -4.4): TheWay's points are in its coordinates
            var frame = d.transform.Find(RoyalIcePondBuilder.FrameName) ?? d.transform;
            if (RoyalIcePondWayDecals.Active) frame.gameObject.AddComponent<RoyalIcePondWayDecals>().Lay(d);
        };
    }

    // The ice pond's way on the floor as gold chevron decals, one every 5 m (R1120 step 9, 2026-12-21, after the user's
    // "확정, 다음" on the entry yard's floor: zone 1's parts are all modelled; the skill's guide - "바닥은 5m 데칼로 안내").
    // The clock tower's way decals copied (the banquet hall's T_Turn_Chevron painted gold on the portrait gallery's URP
    // decal material PG Glow Decal; that file is not touched).
    //  - The builder's gold bar arrows ("IP arrow" under "IP the way", RoyalIcePondBuilder.TheWay) and the red carpet at the
    //    entry ("IP red carpet") stop drawing (renderers only); the skating yard's mast, its pennant and lantern ring under
    //    the same group stay.
    //  - The lines are TheWay's own: the entry yard up to the walk's foot, the band's run on the ice (r 24) either side of
    //    the skating yard, the east bank way past the ice house and the north yard to the tower's lattice. The chute, the
    //    carousel, the floes, the glazed bridge and the lattice are ridden or climbed: no chevron there (as the builder's).
    //  - The chevrons flow along each line the way on (Speed m/s, round its arcs), about one every Spacing, each pointing
    //    the way its stretch goes; they come in at a line's start and go out at its end, pulsing a little - the portrait
    //    gallery's (PortraitGalleryWayDecals; the user 12-21: "바닥 안내 데칼이 움직여야 해 왕실 초상화 회랑 처럼"; before
    //    that they stood still under a brightness wave).
    //  - Projected straight down, culled past DrawDistance. Pictures only: nothing of the course changes. The only gold
    //    guide on the floor (the skill: gold only in these decals).
    public sealed class RoyalIcePondWayDecals : MonoBehaviour
    {
        public static float Spacing = 5f;   // m between chevrons along the way
        const float Speed = .9f, Ends = .6f;   // m/s along the way, m to come in / go out at a line's ends (the gallery's)
        const float Size = 1.05f, DrawDistance = 28f, Depth = 1.2f, Lift = .03f;
        public static bool Enabled = true;   // off: the builder's bar arrows stay (a switch for before / after pictures)
#if CF_URP
        public static bool Active => Enabled;
#else
        public static bool Active => false;
#endif
        // the stables' deeper gold (the clock tower's): the pond's pale flags and the ice take the lighter one faintly
        static readonly Color Gold = new Color(1f, .5f, .04f);

        sealed class Run { public Vector3[] line; public float length; public readonly List<Component> marks = new List<Component>(); }

        readonly List<Run> runs = new List<Run>();

        // The way in the section's frame: TheWay's lines, each a list of points (x, y, z) walked in order.
        public static List<Vector3[]> Lines()
        {
            Vector3[] Arc(float r, float a0, float a1, float y, float step = 3f)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(a1 - a0) / step));
                var pts = new Vector3[n + 1];
                for (int i = 0; i <= n; i++) pts[i] = T.P(r, a0 + (a1 - a0) * i / n, y);
                return pts;
            }
            return new List<Vector3[]>
            {
                new[] { new Vector3(0f, T.BankY, .5f), new Vector3(0f, T.BankY, B.RampZ0 - .5f) },
                Arc(T.RRun, 255f, 200f, 0f),
                Arc(T.RRun, 148f, 100f, 0f),
                Arc(T.BankRun, T.BridgeA + 3f, T.VaultA0 - T.StairDeg * 1.4f, T.BankY),
                Arc(T.BankRun, T.VaultA1 + T.StairDeg + 1f, 66f, T.BankY),
                new[] { T.P(T.BankRun, 66f, T.BankY), new Vector3((T.LatticeX0 + T.LatticeX1) * .5f, T.BankY, T.TowerZ0 - 1.2f) },
            };
        }

        public void Lay(RoyalIcePondDressing dressing)
        {
#if CF_URP
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[왕실 얼음 연못 길 안내] 데칼 재질 또는 갈매기표가 없습니다");
                return;
            }
            var material = new Material(source) { name = "IP way chevron" };
            material.SetTexture("Base_Map", Golden(chevron));

            int hidden = 0;
            foreach (var name in new[] { "IP arrow", "IP red carpet" })
                foreach (var piece in dressing.FindAll(name))
                    foreach (var r in piece.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = true; hidden++; }

            foreach (var line in Lines()) LayLine(line, material);
            Tick(Time.time);
            int count = 0;
            foreach (var run in runs) count += run.marks.Count;
            Debug.Log("[왕실 얼음 연못 길 안내] 데칼 갈매기표 " + runs.Count + "구간 · " + count + "개 · " + Spacing + " m 간격으로 흐름 (금빛 막대 화살표 · 빨간 카펫 조각 " + hidden + "개 가림)");
#endif
        }

        // One run of chevrons on a line: about one every Spacing, spread evenly; Tick moves them along it.
        void LayLine(Vector3[] line, Material material)
        {
#if CF_URP
            float length = 0f;
            for (int i = 1; i < line.Length; i++) length += Vector3.Distance(line[i - 1], line[i]);
            if (length < .8f) return;
            var run = new Run { line = line, length = length };
            int count = Mathf.Max(1, Mathf.RoundToInt(length / Spacing));
            for (int k = 0; k < count; k++)
            {
                var go = new GameObject("IP way chevron (decal)");
                go.transform.SetParent(transform, false);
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
            runs.Add(run);
#endif
        }

        // The point `s` metres along `line` and the direction of the stretch it lies on.
        static void At(Vector3[] line, float s, out Vector3 at, out Vector3 dir)
        {
            for (int i = 1; i < line.Length; i++)
            {
                Vector3 d = line[i] - line[i - 1];
                float l = d.magnitude;
                if (l < 1e-4f) continue;
                if (s <= l || i == line.Length - 1)
                {
                    dir = d / l;
                    at = line[i - 1] + dir * Mathf.Min(s, l);
                    return;
                }
                s -= l;
            }
            at = line[0];
            dir = Vector3.forward;
        }

        void Update() => Tick(Time.time);

        void Tick(float time)
        {
#if CF_URP
            foreach (var run in runs)
            {
                int n = run.marks.Count;
                float gap = run.length / n;
                for (int i = 0; i < n; i++)
                {
                    var p = (DecalProjector)run.marks[i];
                    if (p == null) continue;
                    float s = Mathf.Repeat(i * gap + time * Speed, run.length);
                    At(run.line, s, out Vector3 at, out Vector3 dir);
                    // projected straight down, the chevron's point (+y) along the way; the frame is this object's (the
                    // builder's frame under the built Content): it may be moved as a whole
                    Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
                    var turn = Quaternion.LookRotation(Vector3.down, flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward);
                    p.transform.SetPositionAndRotation(transform.TransformPoint(at + Vector3.up * Lift), transform.rotation * turn);
                    // in at the line's start, out at its end, pulsing a little
                    float edge = Mathf.Clamp01(Mathf.Min(s, run.length - s) / Ends);
                    p.fadeFactor = edge * (.78f + .22f * Mathf.Sin(time * 3.2f + i * 1.7f));
                }
            }
#endif
        }

        // The chevron (not readable on the CPU) copied through the GPU and painted gold: its shape is its alpha times its
        // brightness, so the decal's emission is gold where the chevron is and nothing elsewhere (the stables').
        static Texture2D Golden(Texture2D chevron)
        {
            int w = chevron.width, h = chevron.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(chevron, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "IP way chevron (gold)", wrapMode = TextureWrapMode.Clamp };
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
