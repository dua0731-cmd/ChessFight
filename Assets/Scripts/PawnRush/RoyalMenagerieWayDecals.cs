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
        const float Size = 1.05f, DrawDistance = 28f, Lift = .03f;
        public static bool Enabled = true;   // off: the builder's bar arrows stay (a switch for before / after pictures)
#if CF_URP
        public static bool Active => Enabled;
#else
        public static bool Active => false;
#endif
        // the ice pond's gold (the stables' and the clock tower's deeper one): the pale marble takes it well
        static readonly Color Gold = new Color(1f, .5f, .04f);

        WayDecalFlow flow;

        public int Lines => flow != null ? flow.Lines : 0;
        public int Marks => flow != null ? flow.Marks : 0;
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

        // 12-26: the carpets bend round their corners now (rm_z6_cage.py rounded(): the arc touching both stretches Round m, or
        // half a stretch, from the corner), so the chevrons on them take the same bends.
        const float Round = 3f, StepDeg = 2.5f;

        public static Vector3[] Rounded(Vector3[] line)
        {
            var o = new List<Vector3> { line[0] };
            for (int i = 1; i + 1 < line.Length; i++)
            {
                Vector3 c = line[i], a = line[i - 1] - c, b = line[i + 1] - c;
                float t = Mathf.Min(Round, Mathf.Min(a.magnitude, b.magnitude) * .5f);
                a.Normalize();
                b.Normalize();
                float turn = Mathf.PI - Vector3.Angle(a, b) * Mathf.Deg2Rad;
                if (turn < .01f || turn > 3f) { o.Add(c); continue; }
                float r = t / Mathf.Tan(turn * .5f);
                Vector3 mid = c + (a + b).normalized * (r / Mathf.Cos(turn * .5f));
                int steps = Mathf.Max(2, Mathf.CeilToInt(turn * Mathf.Rad2Deg / StepDeg));
                for (int n = 0; n <= steps; n++)
                    o.Add(mid + Vector3.SlerpUnclamped(c + a * t - mid, c + b * t - mid, (float)n / steps));
            }
            o.Add(line[line.Length - 1]);
            return o.ToArray();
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

            flow = new WayDecalFlow(transform, material, "RM way chevron (decal)", Size, DrawDistance);
            foreach (var line in WalkedLines()) flow.Add(Array.ConvertAll(Rounded(line), p => p + Vector3.up * Lift));
            flow.Tick(Time.time);
            Debug.Log("[왕실 동물원 길 안내] 데칼 갈매기표 " + Lines + "구간 · " + Marks + "개 · " + WayDecalFlow.Spacing + " m 간격으로 흐름 (금빛 막대 화살표 " + hidden + "개 가림)");
#endif
        }

        void Update() => flow?.Tick(Time.time);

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
