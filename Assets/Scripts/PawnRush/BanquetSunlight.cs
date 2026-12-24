using ChessFight.Game;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    /// <summary>
    /// The morning sun inside the grand banquet hall (BanquetMorning): the hall's one key light. The scene's own sun is out
    /// in there: its shadows end 40 m from the camera and past them the shut hall would stand in full sun
    /// (GameCourses.Look.SunInside). So the hall has a second one, along the very same way:
    ///   a cookie   worked out from the hall's own numbers says where the sun gets in: each arched window's panes with their
    ///              glazing bars, a soft glow round them, and everywhere else a share of it (the bright sky about the sun). It
    ///              has the colours too: golden in the panes, nearly white in the share, or every white floor in the shade goes
    ///              yellow (a blue share is no better: it lies on dark polished wood as a purple sheen). Past the shadow
    ///              distance the pools are still where they belong, for they do not come from shadows;
    ///   shadows    of the furniture, the figures and the pieces, near the camera as outdoors, so nothing stands on air. The
    ///              walls and the ceiling cast none: the cookie has already said what gets through them;
    ///   layers     only what is the hall's own takes it, so the games before and after never see it.
    /// It comes up as the scene's sun goes down in the corridor (the same distance, the same easing), and its shadows once
    /// that is out: a frame has one main light, and only the main light draws shadows this far.
    /// No shafts in the air: JY turned them off everywhere (Docs/Environment/GRAPHICS_ROLLBACK.md).
    /// The window numbers are bh_b7_hall_model.window_bay's and bh_b7_hall_assembly's.
    /// </summary>
    [DefaultExecutionOrder(10001)]   // after ZoneLightMixer: it goes by what the scene's sun is this frame
    sealed class BanquetSunlight : MonoBehaviour
    {
        /// <summary>Rendering layers: what casts this sun's shadows, and what it lights (besides the pieces).</summary>
        public const uint Casts = 1u << 3, Takes = 1u << 4;

        const float GlassX = 32.55f, GlassZ = 72.55f, Foot = 20.3f, Spring = 27.1f, HalfWide = 1.75f;
        const float Size = 104f;            // metres across the cookie: all of the hall seen along the sun's way
        const int Texels = 1024;
        const float Shade = .9f;            // how dark its shadows are
        static readonly Vector3 Middle = new Vector3(0f, 15f, 36f), Morning = new Vector3(-.5f, -.6f, -.62f);
        // In linear light, in the cookie (the light itself is white): the sun in the panes, and the bright sky about it.
        static readonly Vector3 Sunlit = new Vector3(1f, .845f, .625f), Skylit = new Vector3(.95f, .92f, .86f);
        // A piece takes no more of it than this (the scene's sun gives 1.65): in the panes a black pawn went as pale as a white one.
        const float PieceMost = 2.1f;
        // The windows its rays come down inside the hall through: the east wall's five northern ones, the north wall's four.
        static readonly float[] EastZ = { 26.06f, 36f, 45.94f, 55.89f, 65.83f }, NorthX = { -25.72f, -15.58f, 15.58f, 25.72f };
        // The glazing: one upright bar in the middle, two across.
        static readonly float[] Transoms = { 22.37f, 26.63f };

        Bounds hall;
        Renderer lid;
        Light sun, putOut;
        BanquetWayArrows arrows;
        Texture2D cookie;
        Vector3 way;
        float sky = -1f, dark;
        // Not one of the mixer's: only the same easing over the same metres as the hall's look.
        readonly ZoneLight fade = new ZoneLight();
        // The pieces' shader (CFCharacter) looks the windows up itself.
        static readonly int SunId = Shader.PropertyToID("_BanquetSun"), SunMatrixId = Shader.PropertyToID("_BanquetSunMatrix"),
            SunCookieId = Shader.PropertyToID("_BanquetSunCookie"), SunMostId = Shader.PropertyToID("_BanquetSunMost");

        /// <summary>Made with the hall, the windows' picture too (share: as Drive's): nothing is worked out on the way in.</summary>
        public void Build(Bounds hall, Renderer lid, float share)
        {
            this.hall = hall;
            this.lid = lid;
            // The scene's own sun where it is the morning this hall was made for (from the east, the north and above).
            var scene = RenderSettings.sun;
            way = scene != null ? transform.InverseTransformDirection(scene.transform.forward).normalized : Morning.normalized;
            if (Vector3.Dot(way, Morning.normalized) < .97f) way = Morning.normalized;

            var go = new GameObject("Morning sun through the windows (JY-gfx)");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Middle;
            go.transform.localRotation = Quaternion.LookRotation(way, Vector3.up);
            sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Color.white;
            sun.intensity = 0f;
            sun.shadows = LightShadows.None;
            sun.enabled = false;
            ZoneLight.Own(sun);
            MakeCookie(this.share = Mathf.Clamp01(share));
#if CF_URP
            var data = sun.GetUniversalAdditionalLightData();
            data.lightCookieSize = new Vector2(Size, Size);
            data.renderingLayers = Takes | PipelineSettings.PiecesLayer;
            data.customShadowLayers = true;
            data.shadowRenderingLayers = Casts | PipelineSettings.PiecesLayer;
#endif
        }

        // The hall's parts as this sun sees them, each time it comes on (the hall may have been dressed after its light was
        // built): every one takes its light, and all but the shell - the walls, their windows, pilasters and hearths, the
        // ceiling, the floor, the rig's lid - cast its shadows.
        void Mark()
        {
            arrows = GetComponentInChildren<BanquetWayArrows>(true);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                bool shell = r == lid;
                for (var t = r.transform; t != null && t != transform && !shell; t = t.parent)
                    shell = t.name.StartsWith("bh_hall_", System.StringComparison.Ordinal) || t.name.StartsWith("BH hall ", System.StringComparison.Ordinal);
                r.renderingLayerMask |= shell ? Takes : Takes | Casts;
            }
        }

        // How far a point of a window's plane is inside its arch (metres; below 0 outside).
        static float Inside(float across, float y)
        {
            across = Mathf.Abs(across);
            return y > Spring ? HalfWide - Mathf.Sqrt(across * across + (y - Spring) * (y - Spring)) : Mathf.Min(HalfWide - across, y - Foot);
        }

        // What of the sun comes through at a point of a window's plane: the panes, their edges as soft as the sun is wide
        // from down there, the bars a little wider than they are so they are seen from the far side of the hall.
        static float Panes(float across, float y)
        {
            float inside = Inside(across, y);
            float light = Mathf.SmoothStep(0f, 1f, .5f + inside / .26f);
            float bar = Mathf.Abs(across);
            foreach (float t in Transoms) bar = Mathf.Min(bar, Mathf.Abs(y - t));
            light *= Mathf.Lerp(.3f, 1f, Mathf.SmoothStep(0f, 1f, (bar - .04f) / .14f));
            float out_ = Mathf.Max(0f, -inside);
            return Mathf.Max(light, .1f * Mathf.Exp(-out_ * out_ / 1.4f));
        }

        // The sun over the square it comes from, seen along its way: all of it through the panes, `sky` of it everywhere else.
        void MakeCookie(float sky)
        {
            this.sky = sky;
            const int n = Texels;
            var through = new float[n * n];
            Vector3 right = sun.transform.localRotation * Vector3.right, up = sun.transform.localRotation * Vector3.up;

            void Window(Vector3 foot, Vector3 along, Vector3 face)
            {
                // The texels its arch and its glow can touch.
                int c0 = n, c1 = -1, r0 = n, r1 = -1;
                foreach (float x in new[] { -HalfWide - 3f, HalfWide + 3f })
                    foreach (float y in new[] { Foot - 3f, Spring + HalfWide + 3f })
                    {
                        var p = foot + along * x + Vector3.up * y - Middle;
                        int c = Mathf.FloorToInt((Vector3.Dot(p, right) / Size + .5f) * n), r = Mathf.FloorToInt((Vector3.Dot(p, up) / Size + .5f) * n);
                        c0 = Mathf.Min(c0, c); c1 = Mathf.Max(c1, c); r0 = Mathf.Min(r0, r); r1 = Mathf.Max(r1, r);
                    }
                for (int r = Mathf.Max(0, r0); r <= Mathf.Min(n - 1, r1); r++)
                    for (int c = Mathf.Max(0, c0); c <= Mathf.Min(n - 1, c1); c++)
                    {
                        var from = Middle + right * (((c + .5f) / n - .5f) * Size) + up * (((r + .5f) / n - .5f) * Size);
                        var at = from + way * (Vector3.Dot(foot - from, face) / Vector3.Dot(way, face));
                        float light = Panes(Vector3.Dot(at - foot, along), at.y);
                        // Only what comes down inside the south wall, not on it.
                        light *= Mathf.SmoothStep(0f, 1f, at.z + way.z * (-at.y / way.y) - .3f);
                        through[r * n + c] = Mathf.Max(through[r * n + c], light);
                    }
            }
            foreach (float z in EastZ) Window(new Vector3(GlassX, 0f, z), Vector3.forward, Vector3.right);
            foreach (float x in NorthX) Window(new Vector3(x, 0f, GlassZ), Vector3.right, Vector3.forward);

            // Kept in gamma (an sRGB texture): the share is dark, and in linear steps its colour and the glow round the panes show.
            Color32 Texel(float light, float rim)
            {
                var v = (Skylit * (sky * (1f - light)) + Sunlit * light) * rim;
                return new Color(Mathf.LinearToGammaSpace(v.x), Mathf.LinearToGammaSpace(v.y), Mathf.LinearToGammaSpace(v.z), 1f);
            }
            var pixels = new Color32[n * n];
            var shade = Texel(0f, 1f);
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    // Nothing at the rim: the texture is held there, past the square there must be no sun.
                    float rim = Mathf.Clamp01(Mathf.Min(Mathf.Min(r, c), n - 1 - Mathf.Max(r, c)) / 16f), light = through[r * n + c];
                    pixels[r * n + c] = rim >= 1f && light < .0005f ? shade : Texel(light, rim);
                }
            if (cookie == null)
                cookie = new Texture2D(n, n, TextureFormat.RGBA32, false, false)
                {
                    name = "Banquet windows", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                };
            cookie.SetPixels32(pixels);
            cookie.Apply(false, !Application.isEditor);   // (the Editor's pictures try other numbers)
            sun.cookie = cookie;
        }

        bool on;
        float strength, share;

        /// <summary>Every frame, by the rig: the sun's strength (as the scene's sun's) and the share of it outside the pools.</summary>
        public void Drive(bool on, float strength, float share)
        {
            this.on = on;
            this.strength = strength;
            this.share = Mathf.Clamp01(share);
        }

        void LateUpdate()
        {
            if (sun == null) return;
            if (on && strength > 0f && share != sky) MakeCookie(share);
            float w = on ? fade.Ease(ZoneLight.Inside(transform, hall, SectionCorridor.Length)) : fade.Ease(0f);
            sun.intensity = strength * w;
            if (sun.intensity > .001f && !sun.enabled) Mark();
            sun.enabled = sun.intensity > .001f;
            // On a floor this bright the way's gold chevrons are read only laid over it.
            if (arrows != null) arrows.Lay(sun.enabled);

            // Out all the way, the scene's sun leaves the frame's lights (or it would still be the main one, at no strength);
            // it is back the moment it has any.
            var scene = ZoneLight.Sun;
            bool alone = sun.enabled && w > .99f && scene != null && scene != sun && scene.intensity <= .001f;
            Hide(alone ? scene : null);
            dark = ZoneLight.Instant ? (alone ? Shade : 0f) : Mathf.MoveTowards(dark, alone ? Shade : 0f, Time.unscaledDeltaTime * 1.5f);
            sun.shadows = dark > 0f ? LightShadows.Soft : LightShadows.None;
            sun.shadowStrength = dark;
            Settled = w > .99f && (dark >= Shade || strength <= 0f);
            if (sun.enabled) Tell(alone ? 2f : 1f);
            else if (told) Forget();
        }

        bool told;

        void Tell(float part)
        {
            told = true;
            var at = sun.transform;
            Vector4 to = -at.forward;
            to.w = part;
            Shader.SetGlobalVector(SunId, to);
            Shader.SetGlobalMatrix(SunMatrixId, Matrix4x4.TRS(new Vector3(.5f, .5f, 0f), Quaternion.identity, new Vector3(1f / Size, 1f / Size, 1f)) * at.worldToLocalMatrix);
            Shader.SetGlobalTexture(SunCookieId, cookie);
            Shader.SetGlobalFloat(SunMostId, PieceMost / Mathf.Max(sun.intensity, PieceMost));
        }

        void Forget()
        {
            told = false;
            Shader.SetGlobalVector(SunId, Vector4.zero);
        }

        /// <summary>The camera is in and the light has come all the way up (or there is none to come).</summary>
        public bool Settled { get; private set; }

        void Hide(Light scene)
        {
            if (scene == putOut) return;
            if (putOut != null) putOut.enabled = true;
            putOut = scene;
            if (putOut != null) putOut.enabled = false;
        }

        void OnDisable()
        {
            Hide(null);
            if (told) Forget();
        }

        void OnDestroy()
        {
            if (cookie != null) Destroy(cookie);
        }
    }
}
