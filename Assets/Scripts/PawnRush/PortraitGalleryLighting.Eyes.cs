using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // G9 ④ (pg-floor 2026-12-13): the keepers' portraits' eyes cast light. Each of the five eyes gets two point lights
    // without shadows - one before the portrait on the gallery's side, one before its two holes on the servants' stair -
    // that follow the same clock as the glowing eyes (PortraitGalleryTimes.Eye: 0 dark, 1 the warning, 2 the beams lit):
    // amber while the eyes warn, red while the beams are lit, eased over a tenth of a second. Picture only: the judging
    // (EyeHoles, its timing and its boxes) is untouched. Out with the rest of the gallery's light outside it.
    public sealed partial class PortraitGalleryLighting
    {
        [Header("Eyes (G9 ④)")]
        public Color eyeWarnColor = new Color(1f, .58f, .2f);
        public Color eyeLitColor = new Color(1f, .12f, .07f);
        public float eyeWarnIntensity = .8f, eyeLitIntensity = 2.5f;
        public float eyeRangeGallery = 2.5f, eyeRangeStair = 3f;
        [Tooltip("How far before the portrait / the holes the light sits (m)")]
        public float eyeOut = .3f;

        readonly List<(Light light, int eye)> eyeLights = new List<(Light, int)>();
        readonly List<float> eyeLevel = new List<float>();

        string Eyes()
        {
            var portrait = new List<Transform>();
            var holes = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "PG portrait eye") portrait.Add(t);
                else if (t.name == "PG eye hole") holes.Add(t);
            }
            int n = Mathf.Min(portrait.Count, holes.Count) / 2;
            for (int i = 0; i < n; i++)
            {
                // The portrait faces the gallery (-x of the section), the holes face the stair (+x).
                Vector3 p = (portrait[2 * i].position + portrait[2 * i + 1].position) * .5f - frame.right * eyeOut;
                Vector3 h = (holes[2 * i].position + holes[2 * i + 1].position) * .5f + frame.right * eyeOut;
                eyeLights.Add((EyeLight("Keeper's portrait eyes light " + (i + 1), p, eyeRangeGallery), i));
                eyeLevel.Add(0f);
                eyeLights.Add((EyeLight("Eye holes light " + (i + 1), h, eyeRangeStair), i));
                eyeLevel.Add(0f);
            }
            return n > 0 ? " · 눈빛 " + n + "쌍" : "";
        }

        Light EyeLight(string name, Vector3 at, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.range = range;
            l.intensity = 0f;
            l.bounceIntensity = 0f;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;
            return l;
        }

        // Level 0 dark .. 1 warning .. 2 lit, eased; the colour slides from amber to red with it.
        void EyeGlow(float weight)
        {
            double now = ObstacleClock.Now;
            float step = Time.deltaTime * 10f;
            for (int k = 0; k < eyeLights.Count; k++)
            {
                var (l, eye) = eyeLights[k];
                if (l == null) continue;
                float want = weight > .001f ? PortraitGalleryTimes.Eye(eye, now) : 0f;
                float level = eyeLevel[k] = Mathf.MoveTowards(eyeLevel[k], want, Mathf.Max(step, 1e-4f) * 2f);
                bool on = level > .01f && weight > .001f;
                if (l.enabled != on) l.enabled = on;
                if (!on) continue;
                float lit = Mathf.Clamp01(level - 1f);
                l.color = Color.Lerp(eyeWarnColor, eyeLitColor, lit);
                l.intensity = (level <= 1f ? eyeWarnIntensity * level : Mathf.Lerp(eyeWarnIntensity, eyeLitIntensity, lit)) * weight;
            }
        }
    }
}
