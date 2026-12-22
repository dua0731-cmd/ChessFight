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
        const float Size = 1.05f, DrawDistance = 28f, Lift = .03f;
        public static bool Enabled = true;   // off: the builder's bar arrows stay (a switch for before / after pictures)
#if CF_URP
        public static bool Active => Enabled;
#else
        public static bool Active => false;
#endif
        // the stables' deeper gold (the clock tower's): the pond's pale flags and the ice take the lighter one faintly
        static readonly Color Gold = new Color(1f, .5f, .04f);

        WayDecalFlow flow;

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

            flow = new WayDecalFlow(transform, material, "IP way chevron (decal)", Size, DrawDistance) { Shown = p => RoyalIcePondSaws.Whole(p) };   // out over a sawn strip while it lies open
            foreach (var line in Lines()) flow.Add(Array.ConvertAll(line, p => p + Vector3.up * Lift));
            flow.Tick(Time.time);
            Debug.Log("[왕실 얼음 연못 길 안내] 데칼 갈매기표 " + flow.Lines + "구간 · " + flow.Marks + "개 · " + WayDecalFlow.Spacing + " m 간격으로 흐름 (금빛 막대 화살표 · 빨간 카펫 조각 " + hidden + "개 가림)");
#endif
        }

        void Update() => flow?.Tick(Time.time);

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
