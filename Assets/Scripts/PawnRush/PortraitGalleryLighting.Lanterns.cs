using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // G9 ③ (pg-floor 2026-12-13): the five gallery keepers' lanterns. The model (pg_keepers) has no flame (lights are
    // code's); the grey lamp ball sits inside each lantern as its glow (Dressing.G2 moves it there). Here each gets a warm
    // point light without shadows and a slow flicker of its own, out with the rest of the gallery's light when the
    // camera leaves it. The keepers stand still, so the lights ride the lamp balls only to stay with them if they move.
    public sealed partial class PortraitGalleryLighting
    {
        [Header("Keepers' lanterns (G9 ③)")]
        public Color lanternColor = new Color(1f, .76f, .48f);   // #FFC27A
        public float lanternRange = 4f, lanternIntensity = 2f;
        [Range(0f, .2f)] public float lanternFlicker = .08f;

        readonly List<Light> lanterns = new List<Light>();

        string Lanterns()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "PG keeper's lamp") continue;
                var go = new GameObject("Keeper's lantern light " + (lanterns.Count + 1));
                go.transform.SetParent(t, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = lanternColor;
                l.range = lanternRange;
                l.intensity = 0f;
                l.bounceIntensity = 0f;
                l.renderMode = LightRenderMode.ForcePixel;
                l.enabled = false;
                lanterns.Add(l);
            }
            return lanterns.Count > 0 ? " · 회랑지기 등불 " + lanterns.Count + "개" : "";
        }

        // Each lantern its own flicker (two sines, from the clock: no allocation), times the gallery's weight.
        void Flicker(float weight)
        {
            float t = Time.time;
            for (int i = 0; i < lanterns.Count; i++)
            {
                var l = lanterns[i];
                if (l == null) continue;
                bool on = weight > .001f;
                if (l.enabled != on) l.enabled = on;
                if (!on) continue;
                float f = 1f + lanternFlicker * (.6f * Mathf.Sin(t * 9.1f + i * 2.3f) + .4f * Mathf.Sin(t * 23.7f + i * 5.1f));
                l.intensity = lanternIntensity * f * weight;
                l.color = lanternColor;
                l.range = lanternRange;
            }
        }
    }
}
