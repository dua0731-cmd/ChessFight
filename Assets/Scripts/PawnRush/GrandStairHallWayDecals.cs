using System.Collections.Generic;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    // The way round the central landing's wall on its floor (R1177): the other maps' gold chevrons (T_Turn_Chevron on the
    // portrait gallery's decal material, as RoyalClockTowerWayDecals lays them), from the stair's head round the wall's west
    // end to the spiral's foot, with the same soft wave of brightness running the way on. Pictures only.
    public sealed class GrandStairHallWayDecals : MonoBehaviour
    {
        const float Spacing = 2.6f, Size = 1.25f, Depth = 1.2f, DrawDistance = 34f, WaveSpeed = 3f, WaveLength = 10f, Low = .4f;

        readonly List<(Component decal, float s)> marks = new List<(Component, float)>();

        public static void Lay(Transform parent)
        {
#if CF_URP
            var source = Resources.Load<Material>("PortraitGallery/Fx/PG Glow Decal");
            var chevron = Resources.Load<Texture2D>("PawnRushMiniGames/Fx/T_Turn_Chevron");
            if (source == null || chevron == null)
            {
                Debug.LogWarning("[대계단 홀] 길 안내 데칼 재질 또는 갈매기표가 없습니다");
                return;
            }
            var material = new Material(source) { name = "Hall way chevron" };
            material.SetTexture("Base_Map", RoyalClockTowerWayDecals.Golden(chevron));
            var go = new GameObject("Landing way chevrons");
            go.transform.SetParent(parent, false);
            go.AddComponent<GrandStairHallWayDecals>().Along(GrandStairHallBuilder.LandingWay, material);
#endif
        }

#if CF_URP
        void Along(Vector3[] way, Material material)
        {
            float next = .8f, walked = 0f;
            for (int i = 1; i < way.Length; i++)
            {
                Vector3 leg = way[i] - way[i - 1];
                float length = leg.magnitude;
                for (; next <= walked + length; next += Spacing)
                {
                    var mark = new GameObject("Hall way chevron (decal)");
                    mark.transform.SetParent(transform, false);
                    mark.transform.localPosition = way[i - 1] + leg * ((next - walked) / length) + Vector3.up * .03f;
                    mark.transform.localRotation = Quaternion.LookRotation(Vector3.down, leg.normalized);
                    var p = mark.AddComponent<DecalProjector>();
                    p.material = material;
                    p.pivot = Vector3.zero;
                    p.size = new Vector3(Size, Size, Depth);
                    p.drawDistance = DrawDistance;
                    p.fadeScale = .85f;
                    p.startAngleFade = 45f;
                    p.endAngleFade = 70f;
                    marks.Add((p, next));
                }
                walked += length;
            }
        }

        void Update()
        {
            foreach (var (decal, s) in marks)
            {
                if (decal == null) continue;
                float w = .5f + .5f * Mathf.Cos(2f * Mathf.PI * (Time.time * WaveSpeed - s) / WaveLength);
                ((DecalProjector)decal).fadeFactor = Low + (1f - Low) * w * w;
            }
        }
#endif
    }
}
