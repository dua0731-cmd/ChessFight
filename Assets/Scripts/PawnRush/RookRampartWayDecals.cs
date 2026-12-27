using System.Collections.Generic;
using UnityEngine;
using B = ChessFight.PawnRush.RookRampartBuilder;

namespace ChessFight.PawnRush
{
    // The rook rampart's way on the floor as gold chevron decals, one every 5 m (R1153; the map skill's rule for every finished
    // map, the user 12-18: "바닥은 5m 데칼로 안내"). As the clock tower has it (RoyalClockTowerWayDecals, not touched): the banquet
    // hall's T_Turn_Chevron painted gold on the portrait gallery's URP decal material PG Glow Decal.
    //  - The chevrons flow along the lines, 5 m apart, as on every map (WayDecalFlow; the user 12-22: "기준을 동물원 길 안내
    //    데칼처럼 흐르는 데칼로 맞추고 간격 5m로 모든 맵 맞춰" - before that they stood still under a brightness wave).
    //  - The builder's carpets and gold bar arrows ("RR the way", RookRampartBuilder.TheWay) stop drawing.
    //  - The lines are TheWay's own, floor by floor. Ladders, the siege tower, the cranes and the banner are climbed or ridden,
    //    the trapdoors and the drill square have no one right way over them: no chevron there.
    // Pictures only: nothing of the course changes, and it is the only gold in the map's staging.
    public sealed class RookRampartWayDecals : MonoBehaviour
    {
        public static bool Enabled = true;    // off: the builder's carpets and arrows stay
        const float Size = 1.25f, DrawDistance = 34f, Lift = .03f;
        // Half the stables' gold and a little redder: these floors lie in the full sun, whose light on top of the decal's own glow
        // clipped red and green alike, and the chevrons came out lemon yellow (Unity photos 12-25).
        static readonly Color Gold = new Color(.5f, .215f, .012f);

        WayDecalFlow flow;
        Material material;
        Texture2D picture;

        public int Count => flow != null ? flow.Marks : 0;

        public static void AddTo(GameObject content)
        {
#if CF_URP
            if (Enabled && content.GetComponent<RookRampartWayDecals>() == null) content.AddComponent<RookRampartWayDecals>().Lay();
#endif
        }

        // The way in the section's frame, each line walked in order.
        public static List<Vector3[]> Lines()
        {
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            float mound = B.Face1 - B.MoundDepth, walk = B.Face1 + 6f, siege = B.SiegeX[0] + 2.5f, banner = (B.BannerZ0 + B.BannerZ1) * .5f;
            return new List<Vector3[]>
            {
                // over the glacis to the bank, up its ramp to the ladders
                new[] { P(0f, 0f, 1.5f), P(-8f, 0f, mound - 6f), P(-16f, 0f, mound - 5.5f) },
                new[] { P(-16f, B.Mound, mound + .8f), P(-16f, B.Mound, B.LadderFootZ - 1.6f) },
                // along the outer wall to the trapdoors, and from them to the siege tower's back
                new[] { P(-16f, B.W1, B.Face1 + 4f), P(B.GateX0 - 1f, B.W1, walk) },
                new[] { P(B.GateX1 + 1f, B.W1, walk), P(siege, B.W1, walk), P(siege, B.W1, B.Face1 + B.WallT - .8f) },
                // off the siege tower's bridge into the drill square, and out of it to the crane
                new[] { P(siege, B.W2, B.Wall2Face(B.SiegeX[0]) + 6f), P(B.TowerX1 + .3f, B.W2, B.EntryZ) },
                new[] { P(B.TowerX0 - .3f, B.W2, B.ExitZ), P(B.RookCraneX + 5f, B.W2, B.Wall2Inner(B.RookCraneX) - 3.5f) },
                // along the inner wall to the banner; over the gatehouse's roof and the bridge to the keep
                new[] { P(B.RookCraneX + 1.5f, B.W3, B.Wall3Face(B.RookCraneX) + 6f), P(B.GateHX0 - 3.5f, B.W3, banner) },
                new[] { P(B.GateHX0 + 2f, B.GateY, banner), P(0f, B.GateY, B.GateHZ1 - 6f), P(0f, B.GateY, B.KeepZ - .5f) },
            };
        }

        void Lay()
        {
#if CF_URP
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[룩 성벽길 길 안내] 데칼 재질 또는 갈매기표가 없습니다");
                return;
            }
            picture = Golden(chevron);
            material = new Material(source) { name = "RR way chevron" };
            material.SetTexture("Base_Map", picture);
            int hidden = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                var way = transform.GetChild(i);
                if (way.name != "RR the way") continue;
                foreach (var r in way.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = true; hidden++; }
            }
            flow = new WayDecalFlow(transform, material, "RR way chevron (decal)", Size, DrawDistance);
            foreach (var line in Lines()) flow.Add(System.Array.ConvertAll(line, p => p + Vector3.up * Lift));
            flow.Tick(Time.time);
            Debug.Log("[룩 성벽길 길 안내] 데칼 갈매기표 " + flow.Marks + "개 · " + WayDecalFlow.Spacing + " m 간격으로 흐름 (회색 상자의 카펫 · 화살표 조각 " + hidden + "개 가림)");
#endif
        }

        void Update() => flow?.Tick(Time.time);

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (picture != null) Destroy(picture);
        }

        // The chevron (not readable on the CPU) copied through the GPU and painted gold: its shape is its alpha times its
        // brightness, so the decal glows gold where the chevron is and nowhere else (the stables').
        static Texture2D Golden(Texture2D chevron)
        {
            int w = chevron.width, h = chevron.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(chevron, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "RR way chevron (gold)", wrapMode = TextureWrapMode.Clamp };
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
