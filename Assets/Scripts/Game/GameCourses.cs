using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using UnityEngine.SceneManagement;

namespace ChessFight.Game
{
    /// <summary>
    /// JY-gfx (2026-11-24): the light of Pawn Rush's indoor maps, one place per section, each with a look of its own.
    /// JY: courses 2 and 3 are indoors and need light that fits each space ("2코스는 ... 멋진 성 안으로 들어갓다는 느김",
    /// "3코스는 엄중하고, 압도적이거나 웅장하고, 게임의 결말같은"), and then: "3코스도 각 맵들마다 컨셉이 아에 다른데
    /// 획일화되잖아" - so every map brings its own look (the PawnRush side, GfxMapLights, picks it by the map's name and
    /// builds its fixtures; this class carries the scene-wide part):
    /// One time of day everywhere (JY, later the same day: "1코스, 2코스, 3코스 다 시간은 그냥 아침이야. 맵을 진행할수록
    /// 해 위치가 변하는 기믹은 없어. 다 똑같은 시간대인데 2코스,3코스는 실내라 스카이 조명이나 선 라이트 영향을 좀
    /// 덜받는거지"): the sun, the sky and the haze stay the scene's morning; a place only lets less of the sky's light in.
    /// JY then: a map's time of day follows its concept ("각 맵마다 컨셉이 다르고, 그 맵에 어울리는 시간대로 달라질 수
    /// 있는데 아직은 아침 말고 다른 컨셉으로 가야하는게 천문대 말곤 없는거로 가자"): every map here is morning; the Royal
    /// Observatory, night, lights itself (RoyalObservatoryLighting). A map given another time later brings its own sun.
    ///   place   the team's zone light mixer (ZoneLight): the scene's own sun kept exactly, the scene's own ambient light
    ///           (the sky's) times the look's Indoor share and a little greyer (bounced off the walls), faded in over the
    ///           corridor as the camera comes in;
    ///   volume  the look's grade and light shafts, a global volume of the place's own, weighted the same way.
    /// Off with the upgrade (GameGfx).
    /// </summary>
    public static class GameCourses
    {
        public sealed class Look
        {
            public string Name;
            /// <summary>The share of the sky's light that gets in: the scene's own ambient light times this (the walls,
            /// the ceilings and the rig's lid keep the rest out). The sun is the scene's, never changed.</summary>
            public float Indoor = .5f;
            /// <summary>How much of that light has bounced off the room before it reaches anything: 0 the sky's own blue,
            /// 1 all of it the room's colour (BounceTint times its brightness).</summary>
            public float Bounce = .5f;
            /// <summary>The room's colour in its bounced light (its walls' and floors': warm for cream stone and wood, white
            /// for grey); kept near white (JY: shade, haze and grade never turn yellow).</summary>
            public Color BounceTint = Color.white;
            /// <summary>The grade: neutral by rule in a day hall (no warm or night cast; only light sources are warm).</summary>
            public float Exposure, Contrast = 24f, Saturation = 18f, BloomIntensity = .7f, BloomThreshold = .9f, Vignette = .15f;
            public float ShaftIntensity = 1.2f, ShaftDensity = .03f;
            public Color ShaftTint = new Color(1f, .98f, .95f);
            /// <summary>For a map whose concept is another time (the night observatory): white balance, the shadows' and
            /// highlights' tones (white: untouched; ShadowsLift raises the shadows), the bloom's spread (below 0: untouched)
            /// and tint (white: untouched).</summary>
            public float Temperature, Tint, ShadowsLift, BloomScatter = -1f;
            // Give darker rooms some midtone separation without raising lamp peaks.
            public float Lift, Gamma;
            public Color ShadowsTone = Color.white, HighlightsTone = Color.white, BloomTint = Color.white;
            /// <summary>
            /// R1052 (the user after the 12-09 build test: "특히 대연회장 같은 경우는 그 맵 안에서도 조명이 확 바뀌니까 어색했어"):
            /// the share of the sun's light that gets into the section while the camera is in it (1: the scene's sun as it
            /// is). A walled hall with no roof is shut to the sun by its rig's lid (GfxMapRig), but a shadow is drawn only up
            /// to the shadow distance (40 m since the 12-05 rollback, Docs/Environment/GRAPHICS_ROLLBACK.md): in the grand
            /// banquet hall (64 x 72 m, walls 34 m high, no window open) everything past 40 m from the camera stood in full
            /// sun and the near part in the lid's shade, and the line moved with the camera. 0 puts the sun out in there -
            /// what the lid already did within the shadow distance - faded in and out with the look.
            /// </summary>
            public float SunInside = 1f;
            /// <summary>R1221: ZoneLight.Roof: with the player's shadows off the sun stays out of a room.</summary>
            public float Roof = 1f;
            /// <summary>Light the room's own walls and floor give back, over the sky's share (Indoor): from which side (in the
            /// section's frame, toward where it comes from), in what colour, how strong on a surface facing it (times
            /// SideScale). It goes into the ambient light, so it costs nothing to draw, however big the hall.</summary>
            public (Vector3 from, Color color, float strength)[] Sides;
            public float SideScale = 1f;
            /// <summary>JY (2026-12-27): the numbers here are the place's whole grade, none of the game's under them (its white
            /// balance and split tones out too): for a place whose own surfaces already carry the picture's film curve.</summary>
            public bool Whole;
            /// <summary>With Whole: the light the room gives a resident where the camera is (the section's frame), as
            /// harmonics, instead of a share of the sky's.</summary>
            public System.Func<Vector3, SphericalHarmonicsL2> RoomLight;
            /// <summary>With Whole: the way the sun shines in there (the section's frame), as its baked light has it, its colour
            /// and strength on whoever moves (zero: the scene's own way).</summary>
            public Vector3 SunWay;
            public Color SunColour = Color.white;
            public float SunStrength = 1f;
            /// <summary>Optional local transition width. Zero uses the shared Blend.</summary>
            public float BlendMetres;

            public Look Copy(string name)
            {
                var c = (Look)MemberwiseClone();
                c.Name = name;
                return c;
            }
        }

        public static bool On = true;
        /// <summary>The day halls' vignettes times this (a section that lights itself, the night observatory, keeps its
        /// own). JY's rollback (2026-12-02): no darkened edges in a day hall; 1 is as the looks were made.</summary>
        public static float VignetteScale = 0f;
        /// <summary>The day halls' exposure and saturation over their looks' (JY's rollback: the outdoors' grade went up by
        /// .45 and 12, and a hall must not read as a dim room next to it).</summary>
        public static float ExposureLift = .3f, SaturationLift = 6f;
        /// <summary>Metres out of a section's box over which its look fades (then eased over about a second). R1052: 12 -> 24,
        /// the distance R734's places fade over (the library, the observatory, the vault; the user, 11-21: "나머지 모든
        /// 조합들 에서도 자연스럽게", and after the 12-09 build test: "폰 러쉬 조명 후처리가 자연스럽게 이어지지 않았어").</summary>
        public static float Blend = 24f;
        const int Priority = 25;

        sealed class Place
        {
            public Transform frame;
            public Bounds area;
            public Look look;
            public ZoneLight zone;
            // For a place with its own lighting, use the same easing without adding
            // another light to the shared mixer.
            public ZoneLight gradeFade;
#if CF_URP
            public Volume volume;
            public VolumeProfile profile;
#endif
            public bool shaftsOnly;
        }

        static readonly List<Place> places = new List<Place>();

        /// <summary>The look the camera is most inside now, and how far (0 to 1).</summary>
        public static string Current { get; private set; } = "";
        public static float Weight { get; private set; }

        /// <summary>How far in the camera is, 0 to 1, in the place that has this frame (0: there is none).</summary>
        public static float WeightOf(Transform frame)
        {
            foreach (var p in places) if (p.frame == frame) return p.zone != null ? p.zone.Weight : 0f;
            return 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            places.Clear();
            var go = new GameObject("Gfx courses (JY-gfx)") { hideFlags = HideFlags.HideInHierarchy | HideFlags.NotEditable };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Watch>();
        }

        /// <summary>A section with a look of its own: its frame, its box in that frame, the look (kept, so changing its
        /// numbers changes the section; call Refresh for the grade's).</summary>
        public static void Add(Transform frame, Bounds area, Look look) => Add(frame, area, look, true, true);

        /// <summary>light false: a section that lights itself (its own sun and ambient stay); grade false: only the look's
        /// light shafts over its own grade, true: the look's grade over it too.</summary>
        public static void Add(Transform frame, Bounds area, Look look, bool light, bool grade)
        {
            if (frame == null || look == null) return;
            foreach (var p in places) if (p.frame == frame) return;
            var place = new Place { frame = frame, area = area, look = look, zone = light ? ZoneLight.Add(look.Name + ": " + frame.name) : null };
#if CF_URP
            if (!light) place.gradeFade = new ZoneLight();
            var go = new GameObject(look.Name + " grade (JY-gfx)");
            go.transform.SetParent(frame, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = Priority;
            volume.weight = 0f;
            place.shaftsOnly = !grade;
            place.profile = Profile(look, grade, !light);
            volume.sharedProfile = place.profile;
            place.volume = volume;
#endif
            places.Add(place);
        }

#if CF_URP
        /// <summary>A look's grade and shafts over GameGrade's (only what a look changes); grade false: the shafts alone;
        /// ownLight: a section that lights itself keeps the look's numbers as they are.</summary>
        public static VolumeProfile Profile(Look look, bool grade = true, bool ownLight = false)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = look.Name;
            if (!grade)
            {
                var only = profile.Add<GfxLightShafts>(false);
                only.intensity.Override(look.ShaftIntensity);
                only.density.Override(look.ShaftDensity);
                only.tint.Override(look.ShaftTint);
                return profile;
            }
            if (look.Whole)
            {
                var whole = profile.Add<ColorAdjustments>(false);
                whole.postExposure.Override(look.Exposure);
                whole.contrast.Override(look.Contrast);
                whole.saturation.Override(look.Saturation);
                whole.colorFilter.Override(Color.white);
                whole.hueShift.Override(0f);
                var plain = profile.Add<WhiteBalance>(false);
                plain.temperature.Override(look.Temperature);
                plain.tint.Override(look.Tint);
                var even = profile.Add<SplitToning>(false);
                even.shadows.Override(Color.grey);
                even.highlights.Override(Color.grey);
                var glow = profile.Add<Bloom>(false);
                glow.intensity.Override(look.BloomIntensity);
                glow.threshold.Override(look.BloomThreshold);
                if (look.BloomScatter >= 0f) glow.scatter.Override(look.BloomScatter);
                profile.Add<Vignette>(false).intensity.Override(Mathf.Min(look.Vignette, GameGrade.CourseVignetteLimit));
                var beams = profile.Add<GfxLightShafts>(false);
                beams.intensity.Override(look.ShaftIntensity);
                beams.density.Override(look.ShaftDensity);
                beams.tint.Override(look.ShaftTint);
                return profile;
            }
            var adjust = profile.Add<ColorAdjustments>(false);
            GameGrade.CourseColour(adjust, look.Exposure + (ownLight ? 0f : ExposureLift),
                look.Contrast, look.Saturation + (ownLight ? 0f : SaturationLift));
            if (look.Gamma != 0f || look.Lift != 0f)
            {
                var range = profile.Add<LiftGammaGain>(false);
                range.lift.Override(new Vector4(1f, 1f, 1f, look.Lift));
                range.gamma.Override(new Vector4(1f, 1f, 1f, look.Gamma));
            }
            var bloom = profile.Add<Bloom>(false);
            bloom.intensity.Override(look.BloomIntensity);
            bloom.threshold.Override(look.BloomThreshold);
            if (look.BloomScatter >= 0f) bloom.scatter.Override(look.BloomScatter);
            if (look.BloomTint != Color.white) bloom.tint.Override(look.BloomTint);
            float vignette = look.Vignette * (ownLight ? 1f : VignetteScale);
            profile.Add<Vignette>(false).intensity.Override(Mathf.Min(vignette, GameGrade.CourseVignetteLimit));
            if (look.Temperature != 0f || look.Tint != 0f)
            {
                var balance = profile.Add<WhiteBalance>(false);
                balance.temperature.Override(look.Temperature);
                balance.tint.Override(look.Tint);
            }
            if (look.ShadowsTone != Color.white || look.HighlightsTone != Color.white || look.ShadowsLift != 0f)
            {
                var tones = profile.Add<ShadowsMidtonesHighlights>(false);
                tones.shadows.Override(new Vector4(look.ShadowsTone.r, look.ShadowsTone.g, look.ShadowsTone.b, look.ShadowsLift));
                tones.highlights.Override(new Vector4(look.HighlightsTone.r, look.HighlightsTone.g, look.HighlightsTone.b, 0f));
            }
            var shafts = profile.Add<GfxLightShafts>(false);
            shafts.intensity.Override(look.ShaftIntensity);
            shafts.density.Override(look.ShaftDensity);
            shafts.tint.Override(look.ShaftTint);
            return profile;
        }
#endif

        /// <summary>The looks' numbers changed (the picture tool): every place's grade made again.</summary>
        public static void Refresh()
        {
#if CF_URP
            foreach (var p in places)
            {
                if (p.volume == null) continue;
                if (p.profile != null) Object.Destroy(p.profile);
                p.profile = Profile(p.look, !p.shaftsOnly, p.zone == null);
                p.volume.sharedProfile = p.profile;
            }
#endif
        }

        static void Follow()
        {
            bool wanted = On && GameGfx.Upgrade && GameGfx.InScope();
            float best = 0f;
            Look top = null;
            for (int i = places.Count - 1; i >= 0; i--)
            {
                var p = places[i];
                if (p.frame == null)
                {
                    p.zone?.Remove();
#if CF_URP
                    if (p.profile != null) Object.Destroy(p.profile);
#endif
                    places.RemoveAt(i);
                    continue;
                }
                var look = p.look;
                var z = p.zone;
                float metres = look.BlendMetres > 0f ? look.BlendMetres : Blend;
                float target = wanted ? ZoneLight.Inside(p.frame, p.area, metres) : 0f;
                if (z == null)
                {
#if CF_URP
                    // Keep the observatory grade in step with the moon during camera cuts.
                    if (p.volume != null) p.volume.weight = p.gradeFade.Ease(target);
#endif
                    continue;
                }
                // The scene's sun, sky and haze as they are (one time of day); less of the sky's light inside.
                z.KeepSun = true;
                z.TurnSun = false;
                z.SunScale = Mathf.Clamp01(look.SunInside);
                z.Roof = look.Whole ? 0f : look.Roof;
                if (look.Whole && look.SunWay != Vector3.zero)
                {
                    z.KeepSun = false;
                    z.TurnSun = true;
                    z.SunRotation = p.frame.rotation * Quaternion.LookRotation(look.SunWay);
                    z.SunColor = look.SunColour;
                    z.SunIntensity = look.SunStrength;
                    z.ShadowStrength = 1f;
                }
                z.AmbientScale = Mathf.Max(0f, look.Indoor);
                z.AmbientNeutral = look.Bounce;
                z.AmbientTint = look.BounceTint;
                z.Follows = look.RoomLight != null;
                var eye = look.RoomLight != null ? ZoneLight.View() : null;
                z.Bounced = eye != null ? look.RoomLight(p.frame.InverseTransformPoint(eye.transform.position)) : Bounced(p.frame, look);
                z.Fog = false;
                float w = z.Ease(target);
#if CF_URP
                if (p.volume != null) p.volume.weight = w;
#endif
                if (w > best) { best = w; top = look; }
            }
            Weight = best;
            Current = top != null ? top.Name : "";
        }

        static SphericalHarmonicsL2? Bounced(Transform frame, Look look)
        {
            if (look.Sides == null || look.SideScale <= 0f) return null;
            var sh = new SphericalHarmonicsL2();
            foreach (var (from, color, strength) in look.Sides)
                sh.AddDirectionalLight(frame.TransformDirection(from).normalized, color, strength * look.SideScale);
            return sh;
        }

        sealed class Watch : MonoBehaviour
        {
            void LateUpdate() => Follow();
        }
    }
}
