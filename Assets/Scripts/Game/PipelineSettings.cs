using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.Game
{
    /// <summary>
    /// The graphics options that live on the render pipeline asset under URP (shadow distance and resolution, MSAA; the
    /// ambient occlusion on its renderers): QualitySettings.shadows / shadowDistance / antiAliasing do nothing there. <see cref="Writable"/> is the asset
    /// in use, to change: in a build the asset itself, in the Editor a copy for the play session, so the project's
    /// own asset is not changed on disk by a settings window or a scene (the copies are handed back when Play ends).
    /// Without the URP package (the Linux compile check) every call does nothing.
    /// </summary>
    public static class PipelineSettings
    {
        /// <summary>Shadows: 0 off, 1 low, 2 medium, 3 high, 4 ultra (the settings window's steps).</summary>
        public static void SetShadows(int step)
        {
#if CF_URP
            var urp = Writable();
            if (urp == null) return;
            step = Mathf.Clamp(step, 0, 4);
            urp.shadowDistance = new[] { 0f, 25f, 50f, 90f, 150f }[step];
            urp.mainLightShadowmapResolution = step <= 1 ? 1024 : step == 2 ? 2048 : 4096;   // (8192 for ultra until 12-28: too slow on dy's PC)
            // R1221: the farthest shadows in four pictures instead of two, the first 9 m deep, or those at the piece's feet would blur.
            urp.shadowCascadeCount = step == 4 ? 4 : step == 1 ? 1 : 2;
            urp.cascade4Split = new Vector3(.06f, .19f, .46f);
#endif
        }

        /// <summary>R1221: 0 half the size and each texture's own filtering, 1 the full size and 4 x along slanting surfaces,
        /// 2 the project's own (forced on, 9 x at the least).</summary>
        public static void SetTextures(int step)
        {
            QualitySettings.globalTextureMipmapLimit = step == 0 ? 1 : 0;
            QualitySettings.anisotropicFiltering = step == 0 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(step == 1 ? 4 : 9, 16);
        }

        /// <summary>Multisampling: 1, 2, 4 or 8 samples.</summary>
        public static void SetMsaa(int samples)
        {
#if CF_URP
            var urp = Writable();
            if (urp != null) urp.msaaSampleCount = samples;
#endif
        }

        // JY 2026-12-02 (the graphics rollback): the project's own quality as the game starts, before anything changes it -
        // what the settings window shows while the player has picked nothing, and what its 기본값 복원 goes back to.
        static float ownShadowDistance = -1f, ownLodBias = -1f;
        static int ownShadowResolution, ownSamples = 1, ownCascades = 2;

        /// <summary>Takes note of the project's own quality (GameSettings, before it applies what the player picked).</summary>
        public static void Remember()
        {
            ownLodBias = QualitySettings.lodBias;
            // The Editor keeps a LOD bias set in Play: handed back when Play ends, or the next Play would take it for the project's.
            Application.quitting -= HandBackLodBias;
            if (Application.isEditor) Application.quitting += HandBackLodBias;
#if CF_URP
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            ownShadowDistance = urp.shadowDistance;
            ownShadowResolution = urp.mainLightShadowmapResolution;
            ownSamples = urp.msaaSampleCount;
            ownCascades = urp.shadowCascadeCount;
#endif
        }

        static void HandBackLodBias() => QualitySettings.lodBias = ownLodBias;

        /// <summary>The project's own quality back (the settings' 기본값 복원).</summary>
        public static void RestoreOwn()
        {
            if (ownLodBias >= 0f) QualitySettings.lodBias = ownLodBias;
#if CF_URP
            if (ownShadowDistance < 0f) return;
            var urp = Writable();
            if (urp == null) return;
            urp.shadowDistance = ownShadowDistance;
            urp.mainLightShadowmapResolution = ownShadowResolution;
            urp.msaaSampleCount = ownSamples;
            urp.shadowCascadeCount = ownCascades;
            SetTextures(2);
#endif
        }

        /// <summary>
        /// JY 2026-12-02 (settings → 주변 그림자): the renderers' ambient occlusion on or off. The renderer assets keep it on - a
        /// build strips the shaders of a feature that is off in its asset, and then it could never be turned on - so the game
        /// turns it off as it starts. In the Editor the assets get their own state back when Play ends.
        /// </summary>
        public static void SetAmbientOcclusion(bool on)
        {
#if CF_URP
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            foreach (var data in urp.rendererDataList)
            {
                if (data == null) continue;
                foreach (var feature in data.rendererFeatures)
                {
                    if (!(feature is ScreenSpaceAmbientOcclusion) || feature.isActive == on) continue;
                    if (Application.isEditor && !occlusion.ContainsKey(feature))
                    {
                        if (occlusion.Count == 0) Application.quitting += HandBackOcclusion;
                        occlusion[feature] = feature.isActive;
                    }
                    feature.SetActive(on);
                }
            }
#endif
        }

#if CF_URP
        // The ambient occlusion features changed in this play session -> their state in the project (Editor only).
        static readonly Dictionary<ScriptableRendererFeature, bool> occlusion = new Dictionary<ScriptableRendererFeature, bool>();

        // Also raised when the Editor leaves Play mode.
        static void HandBackOcclusion()
        {
            Application.quitting -= HandBackOcclusion;
            foreach (var pair in occlusion)
                if (pair.Key != null) pair.Key.SetActive(pair.Value);
            occlusion.Clear();
        }
#endif

        /// <summary>R792 (settings → 렌더 해상도): the render scale of the asset in use (1 without URP).</summary>
        public static float RenderScale
        {
            get
            {
#if CF_URP
                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (urp != null) return urp.renderScale;
#endif
                return 1f;
            }
        }

#if CF_URP
        // Each asset's own render scale and upscaling filter (by the project asset's name, a play copy's too), taken
        // before the first change, for RestoreRenderScale.
        static readonly Dictionary<string, KeyValuePair<float, UpscalingFilterSelection>> scaleOriginals =
            new Dictionary<string, KeyValuePair<float, UpscalingFilterSelection>>();

        static string AssetKey(Object asset)
        {
            const string play = " (play)";
            string name = asset.name;
            return name.EndsWith(play) ? name.Substring(0, name.Length - play.Length) : name;
        }
#endif

        /// <summary>R792: draw the 3D picture at this share of the screen's pixels and bring it up with FSR (AMD FidelityFX
        /// Super Resolution 1, URP's own) below 100 %; R1221: over 100 % the bigger picture is brought down. The UI is drawn after, at the screen's own size.</summary>
        public static void SetRenderScale(float scale, bool fsr = true)
        {
#if CF_URP
            var urp = Writable();
            if (urp == null) return;
            string key = AssetKey(urp);
            if (!scaleOriginals.ContainsKey(key))
                scaleOriginals[key] = new KeyValuePair<float, UpscalingFilterSelection>(urp.renderScale, urp.upscalingFilter);
            scale = Mathf.Clamp(scale, .1f, 2f);
            urp.renderScale = scale;
            urp.upscalingFilter = scale < .999f && fsr ? UpscalingFilterSelection.FSR : scaleOriginals[key].Value;
#endif
        }

        /// <summary>R792: the asset in use back to its own render scale and filter (the settings' "기본값").</summary>
        public static void RestoreRenderScale()
        {
#if CF_URP
            var urp = Writable();
            if (urp == null || !scaleOriginals.TryGetValue(AssetKey(urp), out var own)) return;
            urp.renderScale = own.Key;
            urp.upscalingFilter = own.Value;
#endif
        }

        /// <summary>
        /// The intensity to give a point light of <paramref name="range"/> for it to light what is round it about as the
        /// Built-in pipeline lit it at <paramref name="intensity"/>: the Built-in light faded as 1 / (1 + 25 (d / range)^2),
        /// URP's fades as 1 / d^2 (much brighter close by, dimmer far off), so the two are matched a quarter of the range
        /// out (0.39 there).
        /// </summary>
        public static float PointIntensity(float intensity, float range)
        {
            if (GraphicsSettings.currentRenderPipeline == null) return intensity;
            float d = range * .25f;
            return intensity * .39f * d * d;
        }

        /// <summary>
        /// Light layers (R157): rendering layer 1, "Pieces", is the chess pieces' (every RagdollPawn marks its renderers
        /// with it). A light given only that layer lights the pieces and not the floor round them — the skills' glow
        /// lights, so a flash colours the pieces it reaches without a bright pool on the board. URP's rendering layers are
        /// on in the URP assets.
        /// </summary>
        public const uint PiecesLayer = 1u << 1;

        public static void MarkPiece(GameObject piece)
        {
            foreach (var r in piece.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= PiecesLayer;
        }

        public static void LightPiecesOnly(Light light) => light.renderingLayerMask = (int)PiecesLayer;

        /// <summary>How far shadows reach (m), or a negative number when there is no URP asset.</summary>
        public static float ShadowDistance
        {
            get
            {
#if CF_URP
                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (urp != null) return urp.shadowDistance;
#endif
                return QualitySettings.shadowDistance;
            }
            set
            {
#if CF_URP
                var urp = Writable();
                if (urp != null)
                {
                    urp.shadowDistance = value;
                    return;
                }
#endif
                QualitySettings.shadowDistance = value;
            }
        }

#if CF_URP
        // Quality level -> the project's asset it had, while a play-session copy stands in for it (Editor only).
        static readonly Dictionary<int, RenderPipelineAsset> replaced = new Dictionary<int, RenderPipelineAsset>();
        static readonly HashSet<RenderPipelineAsset> copies = new HashSet<RenderPipelineAsset>();

        public static UniversalRenderPipelineAsset Writable()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null || !Application.isEditor || copies.Contains(urp)) return urp;
            var copy = Object.Instantiate(urp);
            copy.name = urp.name + " (play)";
            copies.Add(copy);
            int level = QualitySettings.GetQualityLevel();
            if (!replaced.ContainsKey(level)) replaced[level] = QualitySettings.renderPipeline;
            if (replaced.Count == 1) Application.quitting += HandBack;
            QualitySettings.renderPipeline = copy;
            return copy;
        }

        // Also raised when the Editor leaves Play mode.
        static void HandBack()
        {
            Application.quitting -= HandBack;
            int current = QualitySettings.GetQualityLevel();
            foreach (var pair in replaced)
            {
                QualitySettings.SetQualityLevel(pair.Key, false);
                QualitySettings.renderPipeline = pair.Value;
            }
            QualitySettings.SetQualityLevel(current, false);
            replaced.Clear();
            foreach (var copy in copies)
                if (copy != null) Object.Destroy(copy);
            copies.Clear();
        }
#endif
    }
}
