#if CF_URP
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChessFight.PawnRush.Editor
{
    // GfxShots' keys for what a map's own look is made of, to take one thing from a map or give it to another and compare (JY
    // 2026-12-25, the rook rampart open on the screen: "이거 그래픽이 갑자기 왜 이렇게 좋아졌어?"):
    //   rook=0     the rook rampart without its own light (RookRampartLight): lit as an outdoor map that has none
    //   rook=1     that light on another map. For one without a light of its own: two share the place (ZoneLight)
    //   fill=1     only its lamp, without shadows and from where the runner comes, at this strength; on the rampart its own (0: off)
    //   gloss=.13  every surface that is no metal at this smoothness
    //   bump=0     the normal maps at this strength (0: none)
    //   paint=0    no pictures on the surfaces, their average colour instead
    //   yard=1     the practice yard's sky, sunlight and grade on this map: the scene PracticeYard as the game lights it, with
    //              TutorialSunset over its own day and TutorialClearAir. The sun keeps its way
    // The section wears copies of its materials for these pictures and gets its own back (Done): nothing of the project changes.
    internal static class GfxTrials
    {
        const float Metal = .3f;   // a surface over this keeps its gloss

        static readonly Dictionary<Renderer, Material[]> own = new Dictionary<Renderer, Material[]>();
        static readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        static readonly Dictionary<Texture, Color> averages = new Dictionary<Texture, Color>();
        static RookRampartLight light;   // the section's own, or the one given to it
        static bool given;
        static float strength;
        static Light lamp;
        static YardLight yard;

        /// <summary>One look's keys on this section (or whole scene: a root of it that holds the lamp, and every root); a key not
        /// given leaves the place as the game made it.</summary>
        public static void Set(GameObject section, Dictionary<string, string> look, params GameObject[] everything)
        {
            bool atYard = (Number(look, "yard") ?? 0f) > .5f;
            Rook(section, atYard ? 0f : Number(look, "rook"));
            Fill(section, Number(look, "fill"));
            if (yard != null || atYard)
            {
                if (yard == null) yard = new GameObject("The practice yard's light (GfxTrials)").AddComponent<YardLight>();
                yard.Show(atYard);
            }
            Undress();
            float? gloss = Number(look, "gloss"), bump = Number(look, "bump"), paint = Number(look, "paint");
            if (gloss == null && bump == null && paint == null) return;
            foreach (var r in (everything.Length > 0 ? everything : new[] { section }).SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)))
            {
                // A grey box under its model draws nothing, and another material on it means a warning: the models would go and the
                // boxes come back (KnightStablesDressing.Follow).
                if (!r.enabled || r.forceRenderingOff || !r.TryGetComponent<MeshFilter>(out var mesh) || mesh.sharedMesh == null) continue;
                if (!own.TryGetValue(r, out var was)) own[r] = was = r.sharedMaterials;
                var worn = new Material[was.Length];
                for (int i = 0; i < was.Length; i++) worn[i] = Copy(was[i], gloss, bump, paint);
                r.sharedMaterials = worn;
            }
        }

        /// <summary>The section as it was, before it goes.</summary>
        public static void Done()
        {
            Undress();
            own.Clear();
            foreach (var copy in copies.Values)
                if (copy != null) Object.Destroy(copy);
            copies.Clear();
            if (light != null)
            {
                light.strength = strength;
                light.enabled = !given;
            }
            light = null;
            given = false;
            if (lamp != null) Object.Destroy(lamp.gameObject);
            lamp = null;
            if (yard != null)
            {
                yard.Show(false);
                Object.Destroy(yard.gameObject);
            }
            yard = null;
        }

        static float? Number(Dictionary<string, string> look, string key) =>
            look.TryGetValue(key, out var text) && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : (float?)null;

        // ------------------------------------------------------------------ the surfaces

        static void Undress()
        {
            foreach (var pair in own)
                if (pair.Key != null) pair.Key.sharedMaterials = pair.Value;
        }

        static Material Copy(Material m, float? gloss, float? bump, float? paint)
        {
            // Water, flames, decals and the like have no such numbers and stay as they are.
            if (m == null || !m.HasProperty("_Smoothness") || !m.HasProperty("_BaseMap") || !m.HasProperty("_BaseColor")) return m;
            if (copies.TryGetValue(m, out var copy) && copy != null) copy.CopyPropertiesFromMaterial(m);
            else copies[m] = copy = new Material(m) { name = m.name + " (trial)" };
            // With a picture of its metal and gloss a surface keeps that picture (gold inlaid in a floor stays gold), its gloss times this.
            if (gloss is float g && (m.IsKeywordEnabled("_METALLICSPECGLOSSMAP") || !m.HasProperty("_Metallic") || m.GetFloat("_Metallic") < Metal))
                copy.SetFloat("_Smoothness", g);
            if (bump is float b && m.HasProperty("_BumpScale"))
            {
                copy.SetFloat("_BumpScale", b);
                if (b <= 0f) copy.DisableKeyword("_NORMALMAP");
            }
            var picture = m.GetTexture("_BaseMap");
            if (paint is float p && p <= 0f && picture != null)
            {
                copy.SetTexture("_BaseMap", null);
                copy.SetColor("_BaseColor", m.GetColor("_BaseColor") * Average(picture));
            }
            return copy;
        }

        static Color Average(Texture picture)
        {
            if (averages.TryGetValue(picture, out var colour)) return colour;
            const int n = 16;
            var small = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(picture, small);
            var before = RenderTexture.active;
            RenderTexture.active = small;
            var read = new Texture2D(n, n, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0f, 0f, n, n), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            var sum = Vector4.zero;
            foreach (var c in read.GetPixels()) sum += (Vector4)c;
            Object.Destroy(read);
            sum /= n * n;
            return averages[picture] = new Color(sum.x, sum.y, sum.z, 1f);
        }

        // ------------------------------------------------------------------ the light

        static void Rook(GameObject section, float? on)
        {
            if (light == null)
            {
                light = section.GetComponentInChildren<RookRampartLight>(true);
                given = false;
                if (light == null && on > .5f)
                {
                    light = section.AddComponent<RookRampartLight>();
                    given = true;
                }
                if (light != null) strength = light.strength;
            }
            if (light != null) light.enabled = on != null ? on > .5f : !given;
        }

        static void Fill(GameObject section, float? now)
        {
            if (light != null && !given) light.strength = now ?? strength;
            if (light != null || (now ?? 0f) <= 0f)
            {
                if (lamp != null) lamp.enabled = false;
                return;
            }
            if (lamp == null)
            {
                // The rampart's own numbers (read off a light of its kind that never starts), in this section's frame: every
                // section runs along its z, as the rampart does.
                var numbers = new GameObject("Rampart fill's numbers").AddComponent<RookRampartLight>();
                numbers.enabled = false;
                lamp = new GameObject("Fill (GfxTrials)").AddComponent<Light>();
                lamp.transform.SetParent(section.transform, false);
                lamp.transform.localRotation = Quaternion.LookRotation(-numbers.from.normalized);
                lamp.type = LightType.Directional;
                lamp.shadows = LightShadows.None;
                lamp.color = numbers.fill.gamma;
                ZoneLight.Own(lamp);   // never taken for the round's sun
                Object.Destroy(numbers.gameObject);
            }
            lamp.intensity = now.Value;
            lamp.enabled = true;
        }

        // The practice yard's light, every frame: the places' mixer (ZoneLightMixer) puts the round's back in the first one.
        sealed class YardLight : MonoBehaviour
        {
            const string Sky = "Assets/Art/Tutorial/Materials/TU_Sky.mat", SunsetSky = "TutorialSky/TU_SkyCloudsSunset";

            // The sunset's numbers, read from it (this assembly does not see RagdollLab).
            static T Sunset<T>(string name) =>
                (T)System.Type.GetType("ChessFight.RagdollLab.TutorialSunset, ChessFight.RagdollLab", true).GetField(name, BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue();

            static Color Colour(string name)
            {
                int rgb = Sunset<int>(name);
                return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
            }

            Color sunLight, above, around, below, haze;
            float sunPower;
            Material sky, sky0;
            Light sun;
            Color sunColour0;
            float sunStrength0, ambient0, fogStart0, fogEnd0;
            AmbientMode mode0;
            Color fogColour0;
            Volume air;
            bool on;

            public void Show(bool now)
            {
                if (now == on) return;
                on = now;
                if (now)
                {
                    sky0 = RenderSettings.skybox;
                    mode0 = RenderSettings.ambientMode;
                    ambient0 = RenderSettings.ambientIntensity;
                    fogStart0 = RenderSettings.fogStartDistance;
                    fogEnd0 = RenderSettings.fogEndDistance;
                    fogColour0 = RenderSettings.fogColor;
                    sun = RenderSettings.sun != null ? RenderSettings.sun : ZoneLight.Sun != null ? ZoneLight.Sun
                        : FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional && l.isActiveAndEnabled).OrderByDescending(l => l.intensity).FirstOrDefault();
                    if (sun != null)
                    {
                        sunColour0 = sun.color;
                        sunStrength0 = sun.intensity;
                    }
                    if (sky == null)
                    {
                        sky = new Material(AssetDatabase.LoadAssetAtPath<Material>(Sky)) { name = "The yard's sky (trial)" };
                        sky.SetTexture("_MainTex", Resources.Load<Texture>(SunsetSky));
                        sunLight = Colour("SunColor");
                        sunPower = Sunset<float>("SunIntensity");
                        above = Colour("AmbientSky");
                        around = Colour("AmbientEquator");
                        below = Colour("AmbientGround");
                        haze = Colour("HazeColor");
                    }
                    if (air == null) air = Air();
                    air.enabled = true;
                    Shine();
                    DynamicGI.UpdateEnvironment();   // the sky in what shines
                    return;
                }
                air.enabled = false;
                GameGrade.Enable(true);
                RenderSettings.skybox = sky0;
                RenderSettings.ambientMode = mode0;
                RenderSettings.ambientIntensity = ambient0;
                RenderSettings.fogStartDistance = fogStart0;
                RenderSettings.fogEndDistance = fogEnd0;
                RenderSettings.fogColor = fogColour0;
                if (sun != null)
                {
                    sun.color = sunColour0;
                    sun.intensity = sunStrength0;
                }
                DynamicGI.UpdateEnvironment();
            }

            void LateUpdate()
            {
                if (on) Shine();
            }

            void Shine()
            {
                if (GameGrade.On) GameGrade.Enable(false);   // (every look of GfxShots turns it on again)
                RenderSettings.skybox = sky;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.ambientSkyColor = above;
                RenderSettings.ambientEquatorColor = around;
                RenderSettings.ambientGroundColor = below;
                RenderSettings.fogColor = haze;
                RenderSettings.fogStartDistance = 900f;
                RenderSettings.fogEndDistance = 6000f;
                if (sun == null) return;
                sun.color = sunLight;
                sun.intensity = sunPower;
            }

            // TutorialClearAir's volume over GameLook's grade (its ACES tonemapper).
            static Volume Air()
            {
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "The yard's clear air (trial)";
                var colour = profile.Add<ColorAdjustments>(false);
                colour.postExposure.Override(.12f);
                colour.contrast.Override(30f);
                colour.saturation.Override(30f);
                var bloom = profile.Add<Bloom>(false);
                bloom.intensity.Override(.1f);
                bloom.threshold.Override(1.35f);
                bloom.scatter.Override(.45f);
                profile.Add<Vignette>(false).intensity.Override(0f);
                var volume = new GameObject("The yard's clear air (GfxTrials)").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 30f;
                volume.sharedProfile = profile;
                return volume;
            }
        }
    }
}
#endif
