using System;
using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The royal menagerie's own light (R1121, 2026-12-27; the user: "동물원 전용 조명 세팅해줘"), after the concept
    // RM_A2_playful_feeding_day: feeding day at noon, everything clean, light and a little pastel - the shade a pale rosy lilac
    // off the blush paving instead of the sky's hard blue (black on the walnut squares), colours cheerful but not burning.
    //   sun        the scene's own (KeepSun: one time of day on every map). The birdcage's shadow lies over the whole zoo, soft
    //              as the sun's disc makes it (Fx/RM_CageSun.shader, its cookie): before, the bars threw hard dark lines, and
    //              only up to the 40 m that shadows are drawn in. The cage's own models stop casting meanwhile
    //   sky light  the scene's sky, brighter, most of its blue turned to the paving's blush, and a warm light back up off the
    //              sunlit floor (animals' bellies, the undersides of the tiers and the pavilion's roof)
    //   haze       thin and far, the sky's pale blue
    //   grade      ZoneGrade over the game's: softer contrast, calmer colours; never darker than the game's own
    //              ("너무 어두워졌어"), the bloom's threshold over the sunlit marble ("눈뽕")
    // One weight, the camera's place against the cage (ZoneLight), fades all of it. Pictures only: no collider, rule, clock or
    // network change, no lamp and no glow that could pass for a signal (the way's gold chevrons stay the only gold light).
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Action<RoyalMenagerieDressing> OwnLighting = d =>
        {
            if (RoyalMenagerieLighting.Enabled) d.gameObject.AddComponent<RoyalMenagerieLighting>();
        };
    }

    public sealed class RoyalMenagerieLighting : MonoBehaviour
    {
        public static bool Enabled = true;
        /// <summary>The editor's pictures hold the weight (0 - 1); below 0 the camera's place decides.</summary>
        public static float Hold = -1f;

        [Header("Sky light (the scene's sky)")]
        [Range(0f, 4f)] public float sky = 2.4f;
        [Range(0f, 1f)] public float bounce = .8f;
        public Color bounceTint = new Color(1.08f, .97f, 1.04f);
        public Color floorLight = new Color(.2f, .15f, .12f);       // back up off the sunlit floor

        [Header("The cage's shadow")]
        [Range(0f, 1f)] public float cage = .8f;
        public float cageSoft = 1f;
        [Range(0f, 1f)] public float uprights = .8f;
        public Color cageShade = new Color(.12f, .08f, .1f);

        [Header("Haze")]
        public Color hazeColour = new Color(.8f, .9f, .98f);
        public float hazeStart = 60f, hazeEnd = 900f;

        [Header("Grade (more or less than the game's own; Refresh after a change)")]
        public float exposure = .2f;
        public float contrast = -32f, saturation = -18f, temperature = 3f, tint = 2f;
        public Vector4 shadowTone = new Vector4(1.02f, 1f, 1.01f, .01f), highlightTone = new Vector4(1f, 1f, 1f, 0f);
        public float bloomThreshold = 1.2f, bloomIntensity = .28f, bloomScatter = .65f;

        const float BlendMetres = 24f, CrownTop = T.CageTop + 3f;
        const int Width = 2048, Height = 1536;
        static readonly Bounds Area = new Bounds(new Vector3(0f, 16f, T.CZ), new Vector3(T.CageR * 2f, 42f, T.CageR * 2f));

        Transform frame, rig;
        ZoneLight zone;
        ZoneGrade grade;
        Material painter;
        RenderTexture mask;
        readonly List<Renderer> bars = new List<Renderer>();
        readonly List<ShadowCastingMode> threw = new List<ShadowCastingMode>();
        bool barsStill;
        // the picture as it was drawn last
        Quaternion laidSun;
        Matrix4x4 laidZoo;
        float laidWeight = -1f;
        Vector2 size, offset;
        // the sun and what its cookie's size was
        Light held;
        Vector2 heldSize, heldOffset;

        public bool Built { get; private set; }
        public float Weight => zone != null ? zone.Weight : 0f;
        public bool OnTheSun => held != null && mask != null && held.cookie == mask;
        public int Bars => bars.Count;

        IEnumerator Start()
        {
            // the dressing's other steps first (the far halves, the z-fight copies), at most a few seconds
            var dressing = GetComponent<RoyalMenagerieDressing>();
            float until = Time.realtimeSinceStartup + 8f;
            while (dressing != null && !dressing.ZFixDone && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            frame = transform.Find(RoyalMenagerieBuilder.FrameName) ?? transform;
            rig = new GameObject("RM zoo light").transform;
            rig.SetParent(frame, false);
            var paint = Resources.Load<Shader>("RoyalMenagerie/Fx/RM_CageSun");
            if (paint == null || !paint.isSupported) Debug.LogWarning("[왕실 동물원 조명] 새장 그림자 셰이더를 쓸 수 없어 살 그림자는 전처럼 그립니다.");
            else painter = new Material(paint) { name = "RM cage sun", hideFlags = HideFlags.DontSave };
            foreach (var pivot in transform.GetComponentsInChildren<Transform>(true))
            {
                if (pivot.name != "RM_Z6_Cage (model)") continue;
                foreach (var r in pivot.GetComponentsInChildren<Renderer>(true)) { bars.Add(r); threw.Add(r.shadowCastingMode); }
            }
            Refresh();
            zone = ZoneLight.Add("Royal menagerie");
            Look();
            Built = true;
            Debug.Log("[왕실 동물원 조명] 연분홍 그늘 · 바닥에서 되비치는 빛 · 부드러운 새장 그림자" + (painter != null ? "(살 모델 " + bars.Count + "칸은 그림자를 쉼)" : " 없음"));
        }

        /// <summary>The grade and the cage's shadow made again from the numbers above (for trying others while playing).</summary>
        public void Refresh()
        {
            float w = grade != null ? grade.Weight : 0f;
            if (grade != null) Destroy(grade.gameObject);
            var host = new GameObject("RM zoo grade");
            host.transform.SetParent(rig, false);
            grade = ZoneGrade.Add(host, "RM zoo grade", Grade());
            grade.Weight = w;
            laidWeight = -1f;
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
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = new Color(1f, .98f, .95f),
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
            zone.AmbientNeutral = bounce;
            zone.AmbientTint = bounceTint;
            zone.Bounced = FromBelow(floorLight);
            zone.Fog = true;
            zone.FogColor = hazeColour;
            zone.FogStart = hazeStart;
            zone.FogEnd = hazeEnd;
        }

        // Light from below: all of `colour` on a face turned down, half on an upright one, none on the floor itself.
        static SphericalHarmonicsL2 FromBelow(Color colour)
        {
            var sh = new SphericalHarmonicsL2();
            sh.Clear();
            for (int rgb = 0; rgb < 3; rgb++)
            {
                sh[rgb, 0] = colour[rgb] * .5f;
                sh[rgb, 1] = colour[rgb] * -.5f;
            }
            return sh;
        }

        // ------------------------------------------------------------------ the cage's shadow

        void Lay(Light light, float w)
        {
            var turn = light.transform.rotation;
            var zoo = frame.localToWorldMatrix;
            if (mask != null && mask.IsCreated() && Mathf.Abs(w - laidWeight) < .004f && (w < 1f || laidWeight >= 1f) && Quaternion.Angle(turn, laidSun) < .02f && zoo == laidZoo) return;
            if (mask == null)
            {
                mask = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "RM cage's shadow", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 4, hideFlags = HideFlags.DontSave,
                };
                mask.Create();
            }
            Vector3 lo = new Vector3(-T.CageR, -2f, T.CZ - T.CageR), hi = new Vector3(T.CageR, CrownTop, T.CZ + T.CageR);
            Vector2 min = Vector2.one * float.MaxValue, max = -min;
            var toSun = light.transform.worldToLocalMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector2 at = toSun.MultiplyPoint3x4(frame.TransformPoint(new Vector3((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z)));
                min = Vector2.Min(min, at);
                max = Vector2.Max(max, at);
            }
            size = max - min + Vector2.one * 3f;             // plain sun round it: past the picture its rim goes on
            offset = (min + max) * .5f;
            Vector3 Local(Vector3 way) => frame.InverseTransformVector(light.transform.TransformVector(way));
            painter.SetVector("_At", frame.InverseTransformPoint(light.transform.TransformPoint(offset)));
            painter.SetVector("_Right", Local(Vector3.right * (size.x * .5f)));
            painter.SetVector("_Up", Local(Vector3.up * (size.y * .5f)));
            painter.SetVector("_Way", Local(Vector3.forward).normalized);
            painter.SetVector("_Cage", new Vector4(T.CZ, T.CageR, T.CageWall, T.CageTop));
            painter.SetVector("_Look", new Vector4(cage * w, T.L1, cageSoft, uprights));
            painter.SetVector("_Shade", cageShade);
            var before = RenderTexture.active;
            Graphics.SetRenderTarget(mask);
            painter.SetPass(0);
            Graphics.DrawProceduralNow(MeshTopology.Triangles, 3);
            RenderTexture.active = before;                   // (its small sizes are made as it is let go)
            laidSun = turn;
            laidZoo = zoo;
            laidWeight = w;
        }

        void Hang(float w)
        {
#if CF_URP
            var light = ZoneLight.Sun != null ? ZoneLight.Sun : RenderSettings.sun;
            // (another place's picture on the sun - the jewel workshop's - is left alone)
            bool mine = light != null && light.type == LightType.Directional && (light.cookie == null || light.cookie == mask);
            if (w <= .001f || painter == null || !mine) { Unhang(); return; }
            if (held != null && held != light) Unhang();
            Lay(light, w);
            var data = light.GetUniversalAdditionalLightData();
            if (held == null) { held = light; heldSize = data.lightCookieSize; heldOffset = data.lightCookieOffset; }
            data.lightCookieSize = size;
            data.lightCookieOffset = offset;
            light.cookie = mask;
            Rest(true);
#endif
        }

        void Unhang()
        {
#if CF_URP
            // (a place that noted this picture as the sun's own may have put it back since)
            var sun = held != null ? held : RenderSettings.sun;
            if (sun != null && mask != null && sun.cookie == mask)
            {
                sun.cookie = null;
                if (held != null)
                {
                    var data = held.GetUniversalAdditionalLightData();
                    data.lightCookieSize = heldSize;
                    data.lightCookieOffset = heldOffset;
                }
            }
#endif
            held = null;
            Rest(false);
        }

        // The cage's models throw no shadow of their own while their picture hangs on the sun.
        void Rest(bool still)
        {
            if (still == barsStill) return;
            barsStill = still;
            for (int i = 0; i < bars.Count; i++)
                if (bars[i] != null) bars[i].shadowCastingMode = still ? ShadowCastingMode.Off : threw[i];
        }

        // ------------------------------------------------------------------ every frame

        void LateUpdate()
        {
            if (!Built || zone == null) return;
            if (Application.isEditor) Look();                // (tuned while playing)
            float w;
            if (Hold >= 0f) zone.Weight = w = Mathf.Clamp01(Hold);
            else w = zone.Ease(ZoneLight.Inside(frame, Area, BlendMetres));
            grade.Weight = w;
            Hang(w);
        }

        void OnDisable()
        {
            if (grade != null) grade.Weight = 0f;
            if (zone != null) zone.Weight = 0f;
            Unhang();
        }

        void OnDestroy()
        {
            Unhang();
            zone?.Remove();
            if (mask != null) { mask.Release(); Destroy(mask); }
            if (painter != null) Destroy(painter);
        }
    }
}
