using System;
using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalClockTowerDressing
    {
        static readonly Action<RoyalClockTowerDressing> ClockWayDecals = d =>
        {
            if (RoyalClockTowerWayDecals.Active) d.gameObject.AddComponent<RoyalClockTowerWayDecals>().Lay(d);
        };
    }

    // The clock tower's way on the floor as gold chevron decals, one every 5 m (R1098 12-18; the user: "왕의 시계탑 좀 연출
    // vfx 효과를 진행한다 바닥은 5m 데칼로 안내"). The knight stables' and the kitchen's way (KnightStablesWayDecals,
    // RoyalKitchenWayDecals: the banquet hall's T_Turn_Chevron painted gold, laid with the portrait gallery's URP decal
    // material PG Glow Decal; neither file is touched).
    //  - The builder's gold bar arrows ("CT arrow" under "CT the way", RoyalClockTowerBuilder.TheWay: a ">" of two bars
    //    every 4 m) stop drawing (renderers only).
    //  - The way is laid as polylines in the section's frame: TheWay's lines on each floor, plus the four stairs TheWay
    //    leaves bare (the three 1 : 3 flights and the west wall stair up to the bell frame), so the chevrons go up them.
    //    The ladders, the louvres, the drums' backs and the dial's numerals are climbed or ridden: no chevron there.
    //  - The chevrons flow along the lines, 5 m apart, as on every map (WayDecalFlow; the user 12-22: "기준을 동물원 길 안내
    //    데칼처럼 흐르는 데칼로 맞추고 간격 5m로 모든 맵 맞춰" - before that they stood still under a brightness wave).
    //  - Projected straight down (a riser or a wall lets the chevron go: the material's angle fade), culled past
    //    DrawDistance. Pictures only: nothing of the course changes. The only gold in the tower's staging (the user,
    //    12-18: "바닥 안내 금빛을 제외하고 다른 곳에 예고 라는지 금빛 효과는 넣지마").
    public sealed class RoyalClockTowerWayDecals : MonoBehaviour
    {
        const float Size = 1.05f, DrawDistance = 28f, Lift = .03f;
        public static bool Enabled = true;   // off: the builder's bar arrows stay (a switch for before / after pictures)
#if CF_URP
        public static bool Active => Enabled;
#else
        public static bool Active => false;
#endif
        // the stables' deeper gold: the tower's pale stone floors and planks take the gallery's lighter one faintly
        static readonly Color Gold = new Color(1f, .5f, .04f);

        WayDecalFlow flow;

        // The way in the section's frame: each line a list of points (x, y, z) walked in order.
        public static List<Vector3[]> Lines()
        {
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            float bz = B.FrameZ0 + B.BeamW * .5f, bx = B.FrameX0 + B.BeamW * .5f, lx = (B.X0 + B.LoftStairX1) * .5f;
            float z1 = (B.Z0 + B.Flight1Z1) * .5f, z2 = (B.Flight2Z0 + B.Flight2Z1) * .5f, z3 = (B.Z0 + B.P0Z1) * .5f;
            float cx = B.CausewayX;
            return new List<Vector3[]>
            {
                // 0 the clock yard, through the door, onto the east causeway's head
                new[] { P(0f, 0f, 1.5f), P(0f, 0f, 8f), P(4f, 0f, 17f), P(4f, 0f, 19.5f), P(cx, 0f, 22f), P(cx, 0f, B.PitZ0 + 3f) },
                // 1 round the weight wall's north end, and off the west causeway to the stair's foot
                new[] { P(cx, 0f, B.PitZ1), P(cx, 0f, 50.5f), P(-cx, 0f, 50.5f), P(-cx, 0f, B.PitZ1 - 3f) },
                new[] { P(-cx, 0f, B.PitZ0), P(-5f, 0f, 23f), P(-15f, 0f, 23f), P(-15f, 0f, z1), P(B.FlightFootX, 0f, z1) },
                // the stair: flight 1 up east, landing A, flight 2 back west, the machine room's landing, flight 3 east
                new[] { P(B.FlightFootX, 0f, z1), P(B.LandingAX0, B.LandingAY, z1) },
                new[] { P(-2.7f, B.LandingAY, 19f), P(-.9f, B.LandingAY, 19.3f), P(-.9f, B.LandingAY, z2), P(B.LandingAX0, B.LandingAY, z2) },
                new[] { P(B.LandingAX0, B.LandingAY, z2), P(B.FlightFootX, B.MachineY, z2) },
                new[] { P(-14.1f, B.MachineY, z2), P(-15.6f, B.MachineY, 20.8f), P(-15.6f, B.MachineY, z3), P(B.FlightFootX, B.MachineY, z3) },
                new[] { P(B.FlightFootX, B.MachineY, z3), P(B.P0X0, B.DeckY, z3) },
                // 2 onto the first drum; off the last one along the north platform to the ladders
                new[] { P(B.P0X0, B.DeckY, z3), P(T.DrumX, B.DeckY, 18.6f), P(T.DrumX, B.DeckY, B.P0Z1) },
                new[] { P(T.DrumX, B.DeckY, B.P1Z0), P(T.DrumX, B.DeckY, 52.7f), P(B.StoreX1 + .3f, B.DeckY, 52.7f) },
                // the oil store's roof to the west wall stair, and up it to the bell frame
                new[] { P(B.StoreX1 - .4f, B.LoftY, 52.7f), P(-13f, B.LoftY, 53.3f), P(-14.7f, B.LoftY, 53.6f) },
                new[] { P(lx, B.LoftY, B.LoftStairFootZ - .3f), P(lx, B.BeamY, B.LoftStairHeadZ) },
                // 3 the bell frame's beams: the west beam south, the south beam east, the tie beam to the louvres' bracket
                new[] { P(-15.3f, B.BeamY, 38.9f), P(-15.3f, B.BeamY, 38.1f), P(bx, B.BeamY, 38.1f), P(bx, B.BeamY, 35f) },
                new[] { P(bx, B.BeamY, 25.5f), P(bx, B.BeamY, bz), P(-10f, B.BeamY, bz) },
                new[] { P(4f, B.BeamY, bz), P(6f, B.BeamY, bz), P(6f, B.BeamY, 18.6f) },
                // 4 the top's south walk to the hammers, and the north walk out over XII
                new[] { P(6f, B.TopY, 19.2f), P(6f, B.TopY, 20.8f), P(0f, B.TopY, 21.5f), P(0f, B.TopY, B.WalkZ1) },
                new[] { P(0f, B.TopY, B.NorthWalkZ0), P(0f, B.TopY, B.Z1 + B.Wall) },
                // 6 the porch, the gate tower and the bridge to the exit
                new[] { P(-3.4f, B.BridgeY, B.LedgeZ1), P(-3.4f, B.BridgeY, 59f), P(-.2f, B.BridgeY, 62f), P(-.2f, B.BridgeY, B.ExitZ - 1f) },
            };
        }

        public void Lay(RoyalClockTowerDressing dressing)
        {
#if CF_URP
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[왕실 시계탑 길 안내] 데칼 재질 또는 갈매기표가 없습니다");
                return;
            }
            var material = new Material(source) { name = "CT way chevron" };
            material.SetTexture("Base_Map", Golden(chevron));

            int hidden = 0;
            foreach (var way in dressing.FindAll("CT the way"))
                foreach (var r in way.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = true; hidden++; }

            flow = new WayDecalFlow(transform, material, "CT way chevron (decal)", Size, DrawDistance);
            // the floors' lines and the stairs between them run on as one
            foreach (var line in WayDecalFlow.Joined(Lines())) flow.Add(Array.ConvertAll(line, p => p + Vector3.up * Lift));
            flow.Tick(Time.time);
            Debug.Log("[왕실 시계탑 길 안내] 데칼 갈매기표 " + flow.Lines + "구간 · " + flow.Marks + "개 · " + WayDecalFlow.Spacing + " m 간격으로 흐름 (금빛 막대 화살표 조각 " + hidden + "개 가림)");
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
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "CT way chevron (gold)", wrapMode = TextureWrapMode.Clamp };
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
