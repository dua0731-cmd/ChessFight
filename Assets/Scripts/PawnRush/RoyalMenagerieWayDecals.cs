using System;
using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Action<RoyalMenagerieDressing> MenagerieWayDecals = d =>
        {
            // on the builder's frame: Way()'s points are in its coordinates
            var frame = d.transform.Find(RoyalMenagerieBuilder.FrameName) ?? d.transform;
            if (RoyalMenagerieWayDecals.Active) frame.gameObject.AddComponent<RoyalMenagerieWayDecals>().Lay(d);
        };
    }

    // The menagerie's way on the floor as gold chevron decals flowing along it, about one every 5 m (R1121, 2026-12-21, the
    // user: "길 안내 데칼 부터 하고 흐르는 방향으로 길안내 데칼 넣어 왕실 얼음 연못처럼"; the skill's guide - "바닥은 5m
    // 데칼로 안내"). The ice pond's RoyalIcePondWayDecals copied (that file is not touched): the banquet hall's T_Turn_Chevron
    // painted gold on the portrait gallery's URP decal material PG Glow Decal.
    //  - The builder's gold bar arrows ("RM arrow", RoyalMenagerieBuilder.TheWay) stop drawing (renderers only). The red
    //    carpets and the signs stay.
    //  - The lines are Way()'s own legs on one level: the forecourt and the tigers' lane, across the board between the
    //    elephants to the net's foot, the saddle, the east tier to the kangaroos, the north-east tier to the giraffes, the
    //    beach and the C bridge, the observatory. The net, the kangaroos' throw, the giraffes' backs and necks and the chess
    //    table's steps are climbed, thrown or ridden: no chevron there (as the builder's carpets).
    //  - The chevrons flow along each line the way on (Speed m/s), about one every Spacing, each pointing the way its stretch
    //    goes; they come in at a line's start and go out at its end, pulsing a little (the ice pond's, the portrait
    //    gallery's). Projected straight down, culled past DrawDistance. Pictures only: nothing of the course changes. The
    //    only gold guide on the floor (the skill: gold only in these decals).
    public sealed class RoyalMenagerieWayDecals : MonoBehaviour
    {
        public static float Spacing = 5f;   // m between chevrons along the way
        const float Speed = .9f, Ends = .6f;   // m/s along the way, m to come in / go out at a line's ends
        const float Size = 1.05f, DrawDistance = 28f, Depth = 1.2f, Lift = .03f;
        public static bool Enabled = true;   // off: the builder's bar arrows stay (a switch for before / after pictures)
#if CF_URP
        public static bool Active => Enabled;
#else
        public static bool Active => false;
#endif
        // the ice pond's gold (the stables' and the clock tower's deeper one): the pale marble takes it well
        static readonly Color Gold = new Color(1f, .5f, .04f);

        sealed class Run { public Vector3[] line; public float length; public readonly List<Component> marks = new List<Component>(); }

        readonly List<Run> runs = new List<Run>();

        public int Lines => runs.Count;
        public int Marks { get { int n = 0; foreach (var r in runs) n += r.marks.Count; return n; } }
        public int HiddenArrows { get; private set; }

        // The way's walked legs, each run a list of points (x, y, z) walked in order: Way() split where it climbs, is thrown,
        // rides or changes level, and the giraffes' backs left out (only the walk up to them).
        public static List<Vector3[]> WalkedLines()
        {
            var way = B.Way();
            var lines = new List<Vector3[]>();
            var run = new List<Vector3>();
            void Close()
            {
                if (run.Count >= 2) lines.Add(run.ToArray());
                run = new List<Vector3>();
            }
            for (int i = 0; i + 1 < way.Count; i++)
            {
                Vector3 a = way[i].at, c = way[i + 1].at;
                string beat = way[i].beat;
                bool first = i == 0 || way[i - 1].beat != beat;
                bool walked = Mathf.Abs(a.y - c.y) <= .01f && !(beat == B.BeatNecks && !first) && beat != B.BeatHands;
                if (!walked)
                {
                    Close();
                    continue;
                }
                if (run.Count == 0) run.Add(a);
                run.Add(c);
            }
            Close();
            return lines;
        }

        public void Lay(RoyalMenagerieDressing dressing)
        {
#if CF_URP
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[왕실 동물원 길 안내] 데칼 재질 또는 갈매기표가 없습니다");
                return;
            }
            var material = new Material(source) { name = "RM way chevron" };
            material.SetTexture("Base_Map", Golden(chevron));

            int hidden = 0;
            foreach (var piece in dressing.FindAll("RM arrow"))
                foreach (var r in piece.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = true; hidden++; }
            HiddenArrows = hidden;

            foreach (var line in WalkedLines()) LayLine(line, material);
            Tick(Time.time);
            Debug.Log("[왕실 동물원 길 안내] 데칼 갈매기표 " + runs.Count + "구간 · " + Marks + "개 · " + Spacing + " m 간격으로 흐름 (금빛 막대 화살표 " + hidden + "개 가림)");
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
                var go = new GameObject("RM way chevron (decal)");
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
                    // projected straight down, the chevron's point (+y) along the way, in this object's frame (the builder's
                    // frame under the built Content: it may be moved as a whole)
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
        // brightness, so the decal's emission is gold where the chevron is and nothing elsewhere (the ice pond's).
        static Texture2D Golden(Texture2D chevron)
        {
            int w = chevron.width, h = chevron.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(chevron, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "RM way chevron (gold)", wrapMode = TextureWrapMode.Clamp };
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
