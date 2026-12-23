using UnityEngine;

namespace ChessFight.PawnRush
{
    public sealed partial class CourseFinish
    {
        // Broad, shadowless pools aimed at the underside of the platforms or the face of a gate.
        // The existing skies, direct light, grade, water shaders and signals keep their own settings.
        readonly System.Collections.Generic.List<Light> bounce = new();
        YardAtmosphere yardAir;

        void Reflected(string label, Vector3 at, Vector3 aim, Color tint, float strength, float range, float cone)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.LookRotation(aim.normalized, Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = range;
            light.spotAngle = cone;
            light.innerSpotAngle = cone * .47f;
            light.shadows = LightShadows.None;
            light.bounceIntensity = 0;
            light.color = tint;
            light.intensity = strength;
            bounce.Add(light);
        }

        void LateUpdate()
        {
            if (bounce.Count == 0) return;
            bool on = ChessFight.Game.GameGfx.Upgrade && (!yardAir || (yardAir.Tier > 0 && yardAir.Weight > .02f));
            foreach (var light in bounce) if (light && light.enabled != on) light.enabled = on;
        }

        void PoolLight()
        {
            // One fan of reflected light per pair of bobbing platforms. Its origin is just
            // above the middle pool, below the paving. The disks move through the bounce.
            for (int i = 0; i < RoyalWaterGardenBuilder.PlatformCount; i += 2)
            {
                var top = RoyalWaterGardenBuilder.PlatformTop(i);
                var at = new Vector3(top.x - 5.5f, RoyalWaterGardenBuilder.MiddleWaterY + .2f, top.z + 2.1f);
                Reflected("Pool bounce", at, top - at - Vector3.up * .6f,
                    new Color(.52f, .92f, 1f), 6.2f, 12f, 105f);
            }
        }

        void YardLight()
        {
            yardAir = root.GetComponentInChildren<YardAtmosphere>(true);
            // Warm reflected paving at the waterwheel's timber and bronze bearings.
            // Avoid the moving red/green hoist lamps and the racing lanes.
            Reflected("Canal wheel wood", new Vector3(2.1f, .35f, 59), new Vector3(-.14f, .6f, 1),
                new Color(1f, .84f, .65f), 13f, 13f, 106f);
            Reflected("Waterfall bounce", new Vector3(-3, .3f, 132.3f), new Vector3(.55f, .55f, 1),
                new Color(.73f, .91f, 1f), 7.5f, 11f, 102f);
            Reflected("Gate court bounce", new Vector3(2, 9.8f, 149), new Vector3(-.3f, .28f, 1),
                new Color(1f, .87f, .68f), 23f, 15f, 108f);
        }

        void Garden()
        {
            if (!root.name.Contains("1-1_RoyalWaterGarden") ||
                !root.Find("Content/Concept dressing/GardenPlaza")) return;

            // Each concentric row of quads has its own vertex count and phase.
            // Keep the mortar below the paving (y = 0) and the entry tiles (-.004).
            PoolLight();
            var mortar = Mat("GC_grout");
            if (!mortar) return;
            Disc(mortar, 0f, -.035f, -35f, 16.96f);
            Box(mortar, 0f, -.095f, -55.85f, 11.96f, .10f, 10.24f);
        }

        void Yard()
        {
            if (!root.name.Contains("1-2_RoyalCarriageYard")) return;
            var built = root.Find("Built");
            if (!built) return;
            YardLight();
            var stone = Mat("RCY_Shade") ?? Mat("RCY_Stone");
            if (!stone) return;

            // Back the bevel joints inside the three court walls and two yard walls.
            // Leave the gate leaves and every opening clear.
            if (built.Find("RcyEntrance (model)"))
            {
                Box(stone, 0f, 2.5f, -16.5f, 25.90f, 4.90f, .90f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(stone, side * 12.5f, 2.5f, -8.5f, .90f, 4.90f, 16.90f);
                    Box(stone, side * 22.5f, 2.5f, 26f, .90f, 4.90f, 47.90f);
                }
            }

            // FBX coordinates already include the -24 m shift of the gameplay frame.
            // Hide the bright cascade through the pier joints, below the bearing caps.
            if (built.Find("RcySorting (model)"))
            {
                Box(stone, -2.5f, 1.695f, 137f, .94f, 4.49f, 1.34f);
                Box(stone,  2.5f, 1.695f, 137f, .94f, 4.49f, 1.34f);
            }
            if (built.Find("RcyPlatform (model)"))
                Box(stone, 0f, .405f, 143.30f, 51.90f, 1.77f, .40f);
        }
    }
}
