using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// The graphics part of the settings (R1221; dy 12-28: the grades could not be told apart and there was too little to
    /// set): the parts a player can set, what each of the four grades gives every one of them (<see cref="Parts"/>), and
    /// where they go. A grade changes all of them at once; a part changed on its own makes it "사용자 지정". Only the grade
    /// is saved until a part is changed, so a table changed here reaches everybody who picked a grade.
    /// The brightness and the colours are the same in every grade: a part takes work away, never light.
    /// </summary>
    public static partial class GameSettings
    {
        /// <summary>The grades in the window's order.</summary>
        public const int Low = 0, Medium = 1, High = 2, Ultra = 3, Custom = 4;
        public static readonly string[] Presets = { "낮음", "중간", "높음", "울트라", "사용자 지정" };

        /// <summary>One part of the picture: its saved id, its steps as the window names them, and its step in 낮음, 중간, 높음, 울트라.</summary>
        public sealed class GraphicsPart
        {
            public readonly string Id;
            public readonly string[] Steps;
            public readonly int[] Of;
            public GraphicsPart(string id, string[] steps, params int[] of) { Id = id; Steps = steps; Of = of; }

            /// <summary>The step in use: the player's own, else the grade's.</summary>
            public int Step => Mathf.Clamp(Picked(Id) ? Int(Id, 0) : Of[Base], 0, Steps.Length - 1);
        }

        public static readonly string[] OffOn = { "끔", "켬" };
        // The numbers of "shadow", "aa", "detail", "ssao" and "bloom" are the ones players already have saved: new steps go on at the end.
        public static readonly GraphicsPart
            Shadows = new GraphicsPart("shadow", new[] { "끔", "낮음", "중간", "높음", "울트라" }, 0, 2, 3, 4),
            Occlusion = new GraphicsPart("ssao", OffOn, 0, 0, 1, 1),
            Lights = new GraphicsPart("light", new[] { "낮음", "중간", "높음" }, 0, 1, 2, 2),
            Reflections = new GraphicsPart("reflect", new[] { "낮음", "중간", "높음", "울트라" }, 0, 1, 2, 3),
            Waters = new GraphicsPart("water", new[] { "낮음", "중간", "높음" }, 0, 1, 2, 2),
            Fx = new GraphicsPart("fx", new[] { "낮음", "중간", "높음" }, 0, 1, 2, 2),
            Glow = new GraphicsPart("bloom", OffOn, 1, 1, 1, 1),
            Textures = new GraphicsPart("texture", new[] { "낮음", "중간", "높음" }, 0, 1, 2, 2),
            Detail = new GraphicsPart("detail", new[] { "낮음", "중간", "높음", "울트라" }, 0, 1, 2, 3),
            Antialias = new GraphicsPart("aa", new[] { "끔", "2x", "4x", "8x" }, 0, 0, 2, 2),
            // FSR where the picture is drawn smaller than the screen. It takes a weak PC a sixth of its frame (3.7 of 21 ms on a
            // built-in chip at 1080p), so 낮음 is brought up plainly, as it was before R1221.
            Upscale = new GraphicsPart("upscale", OffOn, 0, 1, 1, 1);
        public static readonly GraphicsPart[] Parts = { Upscale, Shadows, Occlusion, Lights, Reflections, Waters, Fx, Glow, Textures, Detail, Antialias };

        // Whether the player picked it. (Has also says yes once a fallback was read.)
        static bool Picked(string id) => PlayerPrefs.HasKey(Prefix + id);

        // The saved grade: 0 낮음, 1 중간, 2 높음, 3 사용자 지정 (saved so before there was a 울트라), 4 울트라; -1 none picked.
        static int Saved_ => Picked("preset") ? Mathf.Clamp(Int("preset", 1), 0, 4) : -1;

        // The grade a part without a step of its own takes it from. One set by hand before R1221 has no steps for the new
        // parts: they follow its shadows, as the maps that take their own tier did.
        static int Base
        {
            get
            {
                int saved = Saved_;
                if (saved == 4) return Ultra;
                if (saved != 3) return saved < 0 ? Medium : saved;
                int shadow = Picked("shadow") ? Int("shadow", 2) : 2;
                return shadow >= 4 ? Ultra : shadow >= 3 ? High : shadow >= 2 ? Medium : Low;
            }
        }

        /// <summary>The grade on screen, for the window: the one all the parts agree with, else 사용자 지정.</summary>
        public static int PresetShown
        {
            get
            {
                for (int i = 0; i < 4; i++)
                {
                    int grade = (Base + i) % 4;
                    bool all = Mathf.Abs(RenderScale - ScaleOf(grade)) < .01f;
                    foreach (var part in Parts) all &= part.Step == part.Of[grade];
                    if (all) return grade;
                }
                return Custom;
            }
        }

        /// <summary>A grade picked: every part takes its step from it (사용자 지정: they stay as they are).</summary>
        public static void SetPreset(int preset)
        {
            preset = Mathf.Clamp(preset, Low, Custom);
            if (preset == Custom) Settle();
            else
            {
                foreach (var part in Parts) Drop(part.Id);
                Drop("renderscale");
            }
            SetInt("preset", preset == Custom ? 3 : preset == Ultra ? 4 : preset);
            ApplyGraphics();
        }

        /// <summary>One part set on its own: the others keep the step they have.</summary>
        public static void SetGraphic(string id, int value)
        {
            Settle();
            SetInt(id, value);
            ApplyGraphics();
        }

        // Every part's step as it is now, written down: the grade is the player's own from here.
        static void Settle()
        {
            foreach (var part in Parts) Put(part.Id, part.Step);
            Put("renderscale", RenderScale);
            Put("preset", 3f);
        }

        static void Put(string id, float value)
        {
            cache[id] = value;
            PlayerPrefs.SetFloat(Prefix + id, value);
        }

        static void Drop(string id)
        {
            cache.Remove(id);
            PlayerPrefs.DeleteKey(Prefix + id);
        }

        /// <summary>The page's "기본값 복원": nothing picked, 중간 with the project's own shadows.</summary>
        public static void ResetGraphics()
        {
            foreach (var part in Parts) Drop(part.Id);
            Drop("renderscale");
            Drop("preset");
            int levels = QualitySettings.names.Length;
            if (levels > 0) QualitySettings.SetQualityLevel(levels - 1, true);
            PipelineSettings.RestoreOwn();
            PipelineSettings.RestoreRenderScale();
            ApplyGraphics();
            Saved();
        }

        // ---------- what the maps read ----------

        /// <summary>The maps' own lamps, fills and beams: 0 low, 1 medium, 2 high (the light is as bright in every one).</summary>
        public static int LightTier => Lights.Step;
        /// <summary>Water: the grid of its waves and how many are reckoned. 0 low, 1 medium, 2 high.</summary>
        public static int WaterTier => Waters.Step;
        /// <summary>Dust, chips and splashes: 0 low, 1 medium, 2 high.</summary>
        public static int EffectTier => Fx.Step;
        /// <summary>Polished floors and the reflection probes: 0 the room's round picture only, 1, 2, 3 at the frame's full size.</summary>
        public static int ReflectionTier => Reflections.Step;
        public static bool Bloom => Glow.Step > 0;
        public static bool AmbientOcclusion => Occlusion.Step > 0;

        // For a place that still asks for the grade itself (0 .. 2, 3 a player's own, told by its shadows).
        public static int Preset { get { int saved = Saved_; return saved == 4 ? High : saved < 0 ? High : saved; } }
        public static int Shadow => Mathf.Min(Shadows.Step, 3);

        // ---------- render resolution (R792) ----------
        // The share of the screen's pixels the 3D picture is drawn at: under 100 % brought up (Upscale: with FSR), over it brought
        // down again, which smooths every edge and keeps far things still. The menus and the HUD stay the screen's own.

        public const float MinRenderScale = .5f, MaxRenderScale = 1.5f;
        // What 울트라 draws at the most: a 4K picture's pixels (a 1440p screen's 150 %).
        const float UltraPixels = 3840f * 2160f;

        static float ScaleOf(int grade)
        {
            if (grade == Low) return .8f;
            if (grade != Ultra) return 1f;
            float pixels = Mathf.Max(1f, (float)Screen.width * Screen.height);
            return Mathf.Clamp(Mathf.Floor(Mathf.Sqrt(UltraPixels / pixels) * 20f + .01f) / 20f, 1f, MaxRenderScale);
        }

        public static float RenderScale => Picked("renderscale") ? Mathf.Clamp(Float("renderscale", 1f), MinRenderScale, MaxRenderScale) : ScaleOf(Base);

        public static void SetRenderScale(float scale)
        {
            Settle();
            SetFloat("renderscale", Mathf.Clamp(scale, MinRenderScale, MaxRenderScale));
            ApplyGraphics();
        }

        // ---------- where it goes ----------

        static readonly float[] LodBias = { .6f, 1.6f, 2f, 4f };
        static float scaleLaid = -1f;

        static bool Anything
        {
            get
            {
                if (Picked("preset") || Picked("renderscale")) return true;
                foreach (var part in Parts) if (Picked(part.Id)) return true;
                return false;
            }
        }

        static void ApplyGraphics()
        {
            // Before R1221 a grade saved its shadows, samples and detail beside itself: they are the grade's own now.
            int saved = Saved_;
            if (saved >= 0 && saved != 3) foreach (var part in new[] { Shadows, Antialias, Detail }) if (Picked(part.Id)) Drop(part.Id);
            PipelineSettings.SetAmbientOcclusion(AmbientOcclusion);
            // Nothing picked: the project's own shadows, samples and detail stay.
            if (Anything)
            {
                int levels = QualitySettings.names.Length;
                if (levels > 0 && QualitySettings.GetQualityLevel() != levels - 1) QualitySettings.SetQualityLevel(levels - 1, true);
                PipelineSettings.SetShadows(Shadows.Step);
                PipelineSettings.SetMsaa(new[] { 1, 2, 4, 8 }[Antialias.Step]);
                QualitySettings.lodBias = LodBias[Detail.Step];
                PipelineSettings.SetTextures(Textures.Step);
                PipelineSettings.SetRenderScale(scaleLaid = RenderScale, Upscale.Step > 0);
                // A quality level carries its own vsync; keep the player's.
                if (Has("vsync")) QualitySettings.vSyncCount = Bool("vsync", true) ? 1 : 0;
            }
            ZoneLight.Relay = true;   // a room without shadows is lit another way (ZoneLight.Roof)
            GraphicsVersion++;
        }

        /// <summary>Goes up whenever the graphics were applied again.</summary>
        public static int GraphicsVersion { get; private set; }

        /// <summary>The window has another size: 울트라 draws another share of it (ScreenOverlay asks now and then).</summary>
        public static void FollowScreen()
        {
            if (!Picked("renderscale") && Saved_ == 4 && Mathf.Abs(RenderScale - scaleLaid) > .01f) ApplyGraphics();
        }
    }
}
