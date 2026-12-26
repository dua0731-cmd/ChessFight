using System;
using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1120 12-25 (the user: "이 맵에 어울리는 전용 분위기 조명도 만들어줘"): the ice pond's own light, made in code in Play once the
    // models hang (RoyalIcePondDressing.Lighting.cs adds it), after concept D, the pastel winter fair, and IPX_01 - 09: a clear
    // bright morning; the pond's shadows not grey but lilac, because the snow and the blush stone throw the sky back into
    // them; the fir wood beyond the market stepped back into pale air; soft contrast, clean pastels; and the festival's
    // own lights, warm against all that cold. The flag drill yard's way (FlagDrillYardLighting):
    //   sun        the scene's own (JY-gfx KeepSun: one morning on every map)
    //   sky light  a sixth more than the scene's sky gives (`sky` 1.95 is written into the sky mode, which multiplies it by the
    //              game's ambient intensity .8 in linear, x .6), about half of it turned to the snow's and stone's lilac bounce
    //   haze       near and thin, pale lavender
    //   grade      ZoneGrade over the game's (GameGrade, its numbers and a little more or less): softer contrast, the snow a
    //              cool lavender white as in the concept (the first try's warm grade made it beige and the sky grey). Never
    //              darker than the game's own (12-18: "너무 어두워졌어"; RoyalIcePondEffectsCheck measures it), and the
    //              bloom's threshold over the sunlit snow (12-23: "눈뽕")
    //   lights     the market's lamps and gingerbread windows lit; fairy lights (RoyalIcePondLighting.Festoons.cs): a garland
    //              of them round the pond from lamp to candy cane, under the stalls' eaves, round the trees, the pavilion's
    //              and the slide tower's eaves, over the sleds' gate; the skating yard's lantern ring; point lights there
    // One weight, the camera's place against the pond's box (24 m, eased; ZoneLight), fades the first four and the point
    // lights; the bulbs just hang there lit. Low quality: no point lights. Pictures only: no collider, nothing synced.
    // No signal is made here: the way's gold chevrons stay the only gold on the floor, and no bulb is red.
    public sealed partial class RoyalIcePondLighting : MonoBehaviour
    {
        public static bool Enabled = true;
        /// <summary>The editor's pictures hold the weight (0 - 1); below 0 the camera's place decides.</summary>
        public static float Hold = -1f;

        [Header("Sky light (the scene's sky)")]
        [Range(0f, 3f)] public float sky = 1.95f;
        [Range(0f, 1f)] public float snowBounce = .45f;
        public Color snowTint = new Color(1.06f, .92f, 1.2f);

        [Header("Haze")]
        public Color hazeColor = new Color(.86f, .86f, .97f);
        public float hazeStart = 45f, hazeEnd = 700f;

        [Header("Grade (more or less than the game's own; Refresh after a change)")]
        public float exposure = .15f;
        [Range(-100f, 100f)] public float contrast = -11f, saturation = -1f, temperature = -5f, tint = 4f;
        public Vector4 shadowTone = new Vector4(1f, 1f, 1f, 0f), highlightTone = new Vector4(1f, 1f, 1f, 0f);
        public float bloomThreshold = 1.15f, bloomIntensity = .32f;
        [Range(0f, 1f)] public float bloomScatter = .68f;

        [Header("Lamps, fairy lights")]
        public float lampStrength = 1f, bulbStrength = 2f;

        const float BlendMetres = 24f, LampReach = 48f, LampFade = 14f;
        // The pond in the builder's frame (the ice at y 0): the corridor's end (z 0) to the exit (z 132), bank to bank.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 13f, 66f), new Vector3(112f, 38f, 134f));
        static readonly Color LampColour = new Color(1f, .84f, .64f);

        sealed class Lamp
        {
            public Light light;
            public float strength, seed;
            public int tier;
        }

        Transform frame, rig;
        ZoneLight zone;
        ZoneGrade grade;
        Material glow;
        readonly List<Lamp> lamps = new List<Lamp>();
        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        int tier;

        public bool Built { get; private set; }
        public float Weight => zone != null ? zone.Weight : 0f;
        public int LampCount => lamps.Count;
        public int PanesLit { get; private set; }

        public static void AddTo(RoyalIcePondDressing dressing)
        {
            if (Enabled && Application.isPlaying && dressing.GetComponent<RoyalIcePondLighting>() == null)
                dressing.gameObject.AddComponent<RoyalIcePondLighting>();
        }

        IEnumerator Start()
        {
            // the dressing's other steps first (the market, the far halves, the z-fight copies), at most a few seconds
            var dressing = GetComponent<RoyalIcePondDressing>();
            float until = Time.realtimeSinceStartup + 8f;
            while (dressing != null && !dressing.ZFixDone && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            frame = dressing != null ? dressing.PondFrame : transform;
            rig = new GameObject("Ice pond light").transform;
            rig.SetParent(frame, false);
            Refresh();
            zone = ZoneLight.Add("Royal ice pond");
            Look();
            var shader = Resources.Load<Shader>("RoyalIcePond/Fx/IP_Glow");
            if (shader == null || !shader.isSupported) Debug.LogWarning("[왕실 얼음 연못 조명] 전구 셰이더를 쓸 수 없어 불은 켜지 않습니다.");
            else if (dressing != null)
            {
                LightPanes(dressing, shader);
                Hang(dressing, shader);
                Refresh();
            }
            GameSettings.Changed -= UpdateTier;
            GameSettings.Changed += UpdateTier;
            UpdateTier();
            Built = true;
            Debug.Log("[왕실 얼음 연못 조명] 연보라 그늘 · 옅은 안개 · 파스텔 색 보정, 유리 " + PanesLit + "곳 켬 · 꼬마전구 " + Bulbs.ToString("N0") + "알(삼각형 "
                      + BulbTriangles.ToString("N0") + ") · 점광 " + lamps.Count + "개(카메라 " + LampReach + " m 안만, 낮음 품질은 끔)");
        }

        /// <summary>The grade and the bulbs made again from the numbers above (for trying others while playing).</summary>
        public void Refresh()
        {
            float w = grade != null ? grade.Weight : 0f;
            if (grade != null) Destroy(grade.gameObject);
            var host = new GameObject("Ice pond grade");
            host.transform.SetParent(rig, false);
            grade = ZoneGrade.Add(host, "Ice pond grade", Grade());
            grade.Weight = w;
            if (glow != null) glow.SetFloat("_Gain", bulbStrength);
        }

        ZoneGrade.Look Grade()
        {
#if CF_URP
            float e = GameGrade.Exposure, c = GameGrade.Contrast, s = GameGrade.Saturation, w = GameGrade.Temperature, m = GameGrade.Tint;
#else
            float e = 0f, c = 0f, s = 0f, w = 0f, m = 0f;
#endif
            return new ZoneGrade.Look
            {
                exposure = e + exposure, contrast = c + contrast, saturation = s + saturation, temperature = w + temperature, tint = m + tint,
                filter = Color.white,
                shadows = shadowTone, highlights = highlightTone,
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = new Color(1f, .95f, .95f),
                vignette = 0f, vignetteSmoothness = .4f,
            };
        }

        void Look()
        {
            zone.KeepSun = true;
            zone.TurnSun = false;
            zone.SunScale = 1f;
            zone.SoftShadows = true;
            zone.AmbientScale = sky;
            zone.AmbientNeutral = snowBounce;
            zone.AmbientTint = snowTint;
            zone.Fog = true;
            zone.FogColor = hazeColor;
            zone.FogStart = hazeStart;
            zone.FogEnd = hazeEnd;
        }

        // ------------------------------------------------------------------ the market's own glass

        void LightPanes(RoyalIcePondDressing dressing, Shader shader)
        {
            var lampGlass = Pane(shader, "IP lamp glass (lit)", new Color(1f, .73f, .42f), 2.6f);
            var window = Pane(shader, "IP gingerbread window (lit)", new Color(1f, .74f, .46f), 1.8f);
            foreach (var pivot in dressing.Market)
            {
                if (pivot == null) continue;
                // the lamp's only "snow" is its frosted panes, the gingerbread shop's only "ice" its windows
                if (Is(pivot, "lamp")) Swap(pivot, "IP_Snow", lampGlass);
                else if (Is(pivot, "gingerbread")) Swap(pivot, "IP_Ice", window);
            }
        }

        static bool Is(Transform pivot, string part) => pivot.name.StartsWith("ip_z4_" + part, StringComparison.Ordinal);

        Material Pane(Shader shader, string name, Color colour, float strength)
        {
            var m = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            var c = colour.linear * strength;
            c.a = 1f;
            m.SetColor("_Glow", c);
            made.Add(m);
            return m;
        }

        void Swap(Transform pivot, string slot, Material lit)
        {
            foreach (var r in pivot.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.StartsWith(slot, StringComparison.Ordinal)) { mats[i] = lit; changed = true; }
                if (!changed) continue;
                r.sharedMaterials = mats;
                PanesLit++;
            }
        }

        // ------------------------------------------------------------------ point lights

        void AddLamp(string name, Vector3 at, float strength, float range, int atTier)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(rig, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = LampColour;
            l.range = range;
            l.shadows = LightShadows.None;
            l.intensity = 0f;
            l.enabled = false;
            ZoneLight.Own(l);
            lamps.Add(new Lamp { light = l, strength = strength, tier = atTier, seed = lamps.Count * 1.7f });
        }

        void Lamps(float w)
        {
            var view = ZoneLight.View();
            foreach (var lamp in lamps)
            {
                if (lamp.light == null) continue;
                float near = Hold >= 0f ? 1f : view == null ? 0f
                    : Mathf.Clamp01((LampReach - Vector3.Distance(lamp.light.transform.position, view.transform.position)) / LampFade);
                float k = tier >= lamp.tier ? near * w * lampStrength * lamp.strength : 0f;
                bool on = k > .01f;
                if (lamp.light.enabled != on) lamp.light.enabled = on;
                if (on) lamp.light.intensity = k * (.95f + .05f * Mathf.Sin(Time.time * .9f + lamp.seed));
            }
        }

        // ------------------------------------------------------------------ every frame

        // 0 low (the "Mobile" quality level or the 낮음 preset), 1 medium, 2 high; a custom preset by its shadow step
        // (YardAtmosphere's rule).
        void UpdateTier()
        {
            int q = QualitySettings.GetQualityLevel();
            var names = QualitySettings.names;
            if (q >= 0 && q < names.Length && names[q].Contains("Mobile")) { tier = 0; return; }
            int preset = GameSettings.Preset, shadow = GameSettings.Shadow;
            tier = preset <= 2 ? Mathf.Max(0, preset) : shadow >= 3 ? 2 : shadow >= 2 ? 1 : 0;
        }

        void LateUpdate()
        {
            if (!Built || zone == null) return;
            Look();
            float w;
            if (Hold >= 0f) zone.Weight = w = Mathf.Clamp01(Hold);
            else w = zone.Ease(ZoneLight.Inside(frame, Area, BlendMetres));
            grade.Weight = w;
            Lamps(w);
        }

        void OnEnable()
        {
            if (!Built) return;
            GameSettings.Changed -= UpdateTier;
            GameSettings.Changed += UpdateTier;
            UpdateTier();
        }

        void OnDisable()
        {
            GameSettings.Changed -= UpdateTier;
            if (grade != null) grade.Weight = 0f;
            if (zone != null) zone.Weight = 0f;
            foreach (var lamp in lamps) if (lamp.light != null) lamp.light.enabled = false;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= UpdateTier;
            zone?.Remove();
            foreach (var o in made) if (o != null) Destroy(o);
        }
    }
}
