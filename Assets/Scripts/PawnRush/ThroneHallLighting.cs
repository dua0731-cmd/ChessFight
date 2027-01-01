using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The throne hall's light and screen finish in Play (ThroneHallSection adds it to its content). JY 2026-12-06, on
    // the first Unity pictures: "유니티는 훨씬 퀄리티가 떨어졌잖아. 애초에 라이팅도 내가 원하던 느낌이 아니고. 유니티 인게임
    // 상에서도 훨씬 퀄리티 좋도록 해주고 아예 배경은 밤이나 노을 질 무렵으로"; then with six pictures: the throne backlit by
    // its great window (the lead), the nave about as bright as a gilded palace room or a little darker, patterned window
    // light (gobo), "아예 어둡지 않지만 왕좌 부분이 확 눈에 띄일 정도로는 어두운, 조금 은은하게 빛나는 실내 느낌"; and the
    // grand things rolled back for the rest of the game allowed here ("이 맵은 그래도 장엄함과 압도하는 분위기는 꽤 있는게
    // 맞아서"). Made in code, the royal observatory's way (RoyalObservatoryLighting):
    //
    //   sun        the scene's directional light turned to a low sunset sun behind the throne, 30 degrees up and 3.5
    //              degrees off the hall's axis, as the hall's light was baked (th_bake.py): it comes in through the
    //              great window only and leaves the stair in the platform's shade under a backlit throne
    //   pattern    the window's tracery thrown down the nave on carpet, floor and columns: the hall's shader reads
    //              the window's mask (ThroneHallWindowMask.png) along the light, soft by the distance
    //   soft light baked into the hall's vertices, one channel a light group (ThroneHallBaked.shader); here each
    //              channel gets its colour: the sun's bounce, the window's glow, the skylight, the side windows' sky,
    //              the lamps. Nothing here costs a frame
    //   ambient    a trilight for what moves (pawns), cool, so only the light's sources are warm
    //   haze       thin linear fog (cool), and light in the air (ThroneHallShafts.shader: the light shafts JY rolled
    //              back for the game and allowed on this map): the great window's glow as a halo about its lower
    //              middle, and the sun's shafts down the nave
    //   sky        a sunset in the panes (ThroneHallSky.shader): the great window a blaze low behind the throne
    //              under orange and rose, the side windows and the skylight the dusk away from the sun, with the
    //              intro sunset's clouds; so the hall has its own time of day under the round's morning sky
    //   key        a shadowless warm spot on the throne from the nave: it reads as gold from the door, through the
    //              haze before it
    //   grade      ZoneGrade: a warmer, stronger bloom (the window's core), a light vignette, cool shadows and warm
    //              highlights
    //   probe      one box reflection probe for the hall (the floor's mirror, the gold), drawn once under this light
    //
    // The scene-wide parts (sun, ambient, haze, grade) are the hall's only while the camera is in it (weight 1 inside
    // its box, 0 blendMetres out, through Game ZoneLight's mixer); the baked light and the sky are the hall's own
    // surfaces and stay. Pictures only: no collider, rule, clock or network change.
    public sealed class ThroneHallLighting : MonoBehaviour
    {
        [Tooltip("The hall's own light (off: the scene's light as it was)")]
        public bool on = true;
        [Tooltip("Metres outside the hall over which its light fades out")]
        [Min(.5f)] public float blendMetres = 16f;

        [Header("Sun through the great window (the scene's directional light)")]
        public Color sunColor = new Color(1f, .8f, .58f);
        [Range(0f, 8f)] public float sunIntensity = 2.3f;
        [Range(0f, 1f)] public float shadowStrength = 1f;
        [Tooltip("The tracery's pattern from the window's mask (off: the window's plain shape from the shadow map)")]
        public bool pattern = true;
        [Tooltip("Half the pattern's blur at the window (m) and what it gains a metre of light path (the sun's disc: .005)")]
        public float patternSoft = .015f, patternSpread = .0035f;

        [Header("Baked light: each channel's colour x strength (linear)")]
        [ColorUsage(false, true)] public Color glow = new Color(1.15f, .86f, .5f);
        [ColorUsage(false, true)] public Color skylight = new Color(.24f, .3f, .52f);
        [ColorUsage(false, true)] public Color sideSky = new Color(.3f, .31f, .44f);
        [ColorUsage(false, true)] public Color lamps = new Color(.3f, .2f, .11f);
        [Tooltip("How much of the sun's bounce the hall takes (1: as baked)")]
        [Range(0f, 3f)] public float bounce = 1f;
        [Tooltip("The hall's surfaces' share of the ambient light below")]
        [Range(0f, 2f)] public float ambientShare = .42f;
        [Tooltip("The least light a surface gets (a joint the bake left black reads as a hole)")]
        [ColorUsage(false, true)] public Color minLight = new Color(.03f, .032f, .04f);

        [Header("Ambient (pawns, whatever moves) and haze")]
        public Color ambientSky = new Color(.56f, .58f, .72f);
        public Color ambientEquator = new Color(.47f, .47f, .54f);
        public Color ambientGround = new Color(.3f, .28f, .3f);
        public bool haze = true;
        public Color hazeColor = new Color(.36f, .38f, .48f);
        public float hazeStart = 25f, hazeEnd = 420f;

        [Header("Light in the air (the window's glow, the sun's shafts)")]
        public bool shafts = true;
        [Range(0f, 4f)] public float shaftStrength = 1f;
        [Tooltip("The window's glow in the haze: colour x density a metre (black: none)")]
        [ColorUsage(false, true)] public Color glowAir = new Color(.075f, .062f, .043f);
        [Tooltip("The glow's middle: metres over the sill and before the window; its radius; how much wider than tall its fall-off is")]
        public float glowHeight = 4.5f, glowBefore = 1f, glowRadius = 6f, glowSqueeze = .75f;
        [Tooltip("Clear air about the camera (m): the light in the air counts in full only from here on, so the far end glows and what a player stands before keeps its colour")]
        [Min(.01f)] public float airClear = 28f;
        [ColorUsage(false, true)] public Color shaftColor = new Color(1.35f, 1.06f, .7f);
        [Tooltip("The sun's shafts (0: none)")]
        public float shaftDensity = .005f;
        [Range(0f, .95f)] public float shaftForward = .3f;
        [Range(8, 64)] public int shaftSteps = 16;
        [Range(0f, 1f)] public float shaftDust = .5f;
        [Tooltip("Streaks along the light: the beam as shafts")]
        [Range(0f, 1f)] public float shaftStreaks = .6f;
        [Tooltip("Share of the light that came in low through the window (it lies over the stair and the throne)")]
        [Range(0f, 1f)] public float shaftLowShare = .4f;
        [Tooltip("How fast the beam thins with the distance from the window (per metre)")]
        public float shaftFade = .02f;
        [Tooltip("How fast the beam's edges and the tracery's bars blur with the distance from the window (metres per metre)")]
        public float shaftSpread = .012f;

        [Header("The sunset in the windows (linear, HDR: over about 2 a pane is white on screen)")]
        [Tooltip("The great window, up the pane: at the sill, between, at the apex")]
        [ColorUsage(false, true)] public Color windowLow = new Color(2.6f, 1.5f, .62f);
        [ColorUsage(false, true)] public Color windowMid = new Color(1.5f, .62f, .42f);
        [ColorUsage(false, true)] public Color windowHigh = new Color(.6f, .3f, .52f);
        [Tooltip("Where up the pane the middle colour stands (0 sill .. 1 apex)")]
        [Range(.05f, .95f)] public float windowStop = .5f;
        [Tooltip("The blaze low in the great window, behind the throne")]
        [ColorUsage(false, true)] public Color windowCore = new Color(7f, 5.6f, 3.6f);
        [Tooltip("The core: metres over the sill, its radius across and up")]
        public float coreHeight = 5f, coreAcross = 4.2f, coreUp = 5.5f;
        [Tooltip("The side windows, up the sky: at the horizon, between, overhead")]
        [ColorUsage(false, true)] public Color sideLow = new Color(.95f, .6f, .5f);
        [ColorUsage(false, true)] public Color sideMid = new Color(.5f, .42f, .62f);
        [ColorUsage(false, true)] public Color sideHigh = new Color(.26f, .3f, .56f);
        [Range(.05f, .95f)] public float sideStop = .35f;
        [ColorUsage(false, true)] public Color skylightTint = new Color(.4f, .42f, .8f);
        [Tooltip("How much of the sunset picture's clouds shows in the panes")]
        [Range(0f, 1.5f)] public float windowClouds = .6f, sideClouds = .5f;

        [Header("Throne key")]
        [Tooltip("A spot 22 m from the throne: 470 lights it about as a light of 1 would from 1 m")]
        [Range(0f, 3000f)] public float keyIntensity = 380f;
        public Color keyColor = new Color(1f, .84f, .62f);

        [Header("Grade (over the game's own)")]
        public float exposure = .2f;
        [Range(-100f, 100f)] public float contrast = 10f, saturation = 8f, temperature, tint;
        public Color filter = Color.white;
        public Vector4 shadowTint = new Vector4(.95f, .98f, 1.08f, 0f), highlightTint = new Vector4(1.05f, 1f, .93f, 0f);
        public float bloomThreshold = .95f, bloomIntensity = 1.1f;
        [Range(0f, 1f)] public float bloomScatter = .78f;
        public Color bloomTint = new Color(1f, .88f, .72f);
        [Range(0f, 1f)] public float vignette = .2f;

        [Header("Reflections")]
        public bool probe = true;

        // The sun as baked (th_bake.py --sun_elevation 30 --sun_azimuth 273.5): the way its light travels in the
        // section's frame (x across, y up, z toward the throne); the sky's picture is placed by the same angles
        // (degrees from the hall's axis toward its right, degrees up). A new angle needs a new bake.
        static readonly Vector3 SunTravel = new Vector3(.0529f, -.5f, -.8644f);
        const float SunAzimuth = -3.5f;
        // Where the sunset picture's sun stands for its clouds: lower than the light's sun (30 degrees up), so the
        // clouds are in the great window from the door.
        const float CloudElevation = 16f;
        // The great window (th_build.py end_wall, th_parts.py tracery; the art frame + ArtZ): its tracery's plane, its
        // sill and apex, and inside its 0.32 m frame band: half width, spring over the sill, arch radius; seven lights
        // of 1.6714 m between 0.22 m mullions, transoms 6.5 and 12 m over the sill.
        const float WindowZ = ThroneHallSection.ArtZ + 47.2f, Sill = 6.2f, Apex = 27.38f;
        static readonly Vector4 WindowShape = new Vector4(5.53f, 12.5f, 9.04f, 0f), WindowBars = new Vector4(1.6714f, .11f, 6.5f, 12f);
        // The window's mask (ThroneHallWindowMask.png, C:\cf-art\blender\hall\th_mask.py + th_mask_png.py from
        // TH_EndWall.fbx): the rectangle it covers on the tracery's plane, metres about the middle of the sill.
        static readonly Rect MaskRect = new Rect(-6.4f, -2.2f, 12.8f, 25.6f);
        // What stands in the window's beam (the shafts work it out, ThroneHallShafts.shader): the throne's back,
        // half its width, its top over its foot and how far its front stands before the window.
        const float ThroneBackHalf = 1.4f, ThroneBackTop = 6.2f, ThroneBackBefore = 1.2f;

        /// <summary>The hall under this light: hall E, or one that stands in hall E's walls with a throne and floors of its own
        /// (R1215, ThroneRoomSection).</summary>
        public struct Place
        {
            /// <summary>The walls and the great window drawn this much wider and longer than hall E's, about the entry.</summary>
            public float Across, Along;
            /// <summary>The middle of the throne's foot (the key light's aim).</summary>
            public Vector3 Throne;
            /// <summary>The throne stands before the great window and a platform as wide as hall E's under it: what they keep
            /// of the sun is worked out past the shadow map's reach too. Without: the shadow map's alone.</summary>
            public bool Backlit, Platform;
            /// <summary>How far down the light is the hall's (a hall with a drop: under it).</summary>
            public float Low;
        }

        public static readonly Place HallE = new Place
        {
            Across = 1f, Along = 1f, Backlit = true, Platform = true, Low = -4f,
            Throne = new Vector3(0f, ThroneHallSection.Top, ThroneHallSection.ArtZ + ThroneHallSection.ThroneZ),
        };
        Place place = HallE;

        float Window => WindowZ * place.Along;
        // The hall's box and a little of what is before its door.
        Bounds Area => new Bounds(new Vector3(0f, (32f + place.Low) * .5f, 25f * place.Along), new Vector3(26f * place.Across, 32f - place.Low, 54f * place.Along));

        static readonly int SunId = Shader.PropertyToID("_ThroneHallSun"), BounceId = Shader.PropertyToID("_ThroneHallBounce"),
                            GlowId = Shader.PropertyToID("_ThroneHallGlow"), TopId = Shader.PropertyToID("_ThroneHallTop"),
                            SkyId = Shader.PropertyToID("_ThroneHallSky"), LampId = Shader.PropertyToID("_ThroneHallLamp"),
                            AmbientId = Shader.PropertyToID("_ThroneHallAmbient"), IntensityId = Shader.PropertyToID("_Intensity"),
                            MinId = Shader.PropertyToID("_ThroneHallMin"), MaskId = Shader.PropertyToID("_ThroneHallMask"),
                            WinCentreId = Shader.PropertyToID("_ThroneHallWinCentre"), WinRightId = Shader.PropertyToID("_ThroneHallWinRight"),
                            WinUpId = Shader.PropertyToID("_ThroneHallWinUp"), WinNormalId = Shader.PropertyToID("_ThroneHallWinNormal"),
                            MaskRectId = Shader.PropertyToID("_ThroneHallMaskRect"), MaskInfoId = Shader.PropertyToID("_ThroneHallMaskInfo"),
                            PlatformId = Shader.PropertyToID("_ThroneHallPlatform"), ThroneId = Shader.PropertyToID("_ThroneHallThrone"),
                            InsideId = Shader.PropertyToID("_ThroneHallInside");
        static Texture2D mask;
        static bool maskLooked;

        readonly List<Object> made = new List<Object>();
        bool built, applied, dirty, probeNow, probeDrawn;
        float weight, lastApplied = -1f;
        Matrix4x4 frame;
        Transform rig;
        GameObject gradeHost;
        ZoneGrade grade;
        ZoneLight zone;
        Light key;
        Material shaftMaterial;
        Renderer shaftBox;
        Transform beam;
        ReflectionProbe hallProbe;
        float probeAt = float.MaxValue;

        public static ThroneHallLighting AddTo(GameObject content) => AddTo(content, HallE);

        public static ThroneHallLighting AddTo(GameObject content, Place place)
        {
            var light = content.GetComponent<ThroneHallLighting>();
            if (light == null) light = content.AddComponent<ThroneHallLighting>();
            light.place = place;
            // The baked light's colours from the first frame on (and outside Play, where nothing else of this runs).
            light.Push();
            return light;
        }

        IEnumerator Start()
        {
            if (!on) yield break;
            yield return null;   // the section is placed and switched on before its light looks at where it stands
            rig = new GameObject("Throne hall light").transform;
            rig.SetParent(transform, false);
            Key();
            if (shafts) Shafts();
            Grade();
            if (probe) Probe();
            probeAt = Time.time + 1.5f;
            zone = ZoneLight.Add("Throne hall");
            built = true;
            Look();
            Push();
            Debug.Log("[왕좌 계단 홀 조명] 노을 해(큰 창) · 구운 빛 5채널 · " + (mask != null ? "창살 무늬빛(마스크)" : "창살 무늬빛 없음(마스크 없음)")
                      + " · 주변광 · 안개" + (shaftBox != null ? " · 창 빛무리와 빛줄기" : "")
                      + " · 창밖 노을 하늘 · 왕좌 조명 · 색 보정" + (hallProbe != null ? " · 반사 프로브" : "")
                      + " — 카메라가 홀 안에 있을 때만");
        }

        /// <summary>A field was changed from outside (a picture tool): what is made from the fields is made again.</summary>
        public void Refresh()
        {
            dirty = true;
            probeNow = true;
            if (!built) Push();
        }

#if UNITY_EDITOR
        // A field changed in the Inspector while playing.
        void OnValidate()
        {
            dirty = true;
            if (built) probeAt = 0f;
        }
#endif

        Vector3 Travel() => transform.TransformDirection(SunTravel).normalized;

        // ------------------------------------------------------------------ the hall's light over the scene's

        void LateUpdate()
        {
            if (!built || zone == null) return;
            if (dirty)
            {
                Grade();
                lastApplied = -1f;
                Push();
            }
            else if (frame != transform.localToWorldMatrix) Push();
            Look();
            weight = zone.Ease(ZoneLight.Inside(transform, Area, blendMetres));
            if (weight <= .0005f) { if (applied) Restore(); return; }
            applied = true;
            if (Mathf.Abs(weight - lastApplied) > .0005f) Apply(weight);
            else Shader.SetGlobalFloat(SunId, weight);   // every frame: nothing else may leave it at 0 under this hall
            // The probe is drawn once, under the hall's own light, whole in one frame, and is not live before: an
            // undrawn realtime probe reflects black, and one drawn a face a frame can be kept half under another
            // light (RoyalVaultLighting, R1003). Behind the loading screen (RoundPrewarm's tour: ZoneLight.Instant)
            // at the first view inside; in play a moment after the camera is in; at once for a picture tool (Refresh).
            if (hallProbe != null && weight >= .999f && (probeNow || !probeDrawn && (ZoneLight.Instant || Time.time >= probeAt)))
            {
                probeNow = false;
                probeDrawn = true;
                hallProbe.enabled = true;
                hallProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                hallProbe.RenderProbe();
            }
        }

        // The hall's look as the mixer takes it (read every frame: the fields may be tuned while playing).
        void Look()
        {
            zone.TurnSun = true;
            zone.SunRotation = Quaternion.LookRotation(Travel());
            zone.SunColor = sunColor;
            zone.SunIntensity = sunIntensity;
            zone.ShadowStrength = shadowStrength;
            zone.SoftShadows = true;
            zone.Sky = ambientSky;
            zone.Equator = ambientEquator;
            zone.Ground = ambientGround;
            zone.Fog = haze;
            zone.FogColor = hazeColor;
            zone.FogStart = hazeStart;
            zone.FogEnd = hazeEnd;
        }

        // What does not follow the camera: the baked channels' colours (globals: the hall's shader reads them, one
        // throne hall a round), the sky's and the shafts' frame in the world, the key.
        void Push()
        {
            dirty = false;
            frame = transform.localToWorldMatrix;
            Shader.SetGlobalVector(BounceId, (Vector4)(sunColor.linear * (sunIntensity * bounce)));
            Shader.SetGlobalVector(GlowId, glow);
            Shader.SetGlobalVector(TopId, skylight);
            Shader.SetGlobalVector(SkyId, sideSky);
            Shader.SetGlobalVector(LampId, lamps);
            Shader.SetGlobalFloat(AmbientId, ambientShare);
            Shader.SetGlobalVector(MinId, minLight);
            if (!applied) Shader.SetGlobalFloat(SunId, 0f);

            // The great window in the world: the middle of its sill on the tracery's plane, and what stands in its
            // light: heights at that plane, over the sill, of the light that just clears the platform's edge and
            // the throne's back (the light climbs `rise` a metre back toward the window).
            var travel = Travel();
            Vector3 sill = transform.TransformPoint(new Vector3(0f, Sill, Window));
            float rise = SunTravel.y / SunTravel.z;
            float edge = Window - (ThroneHallSection.ArtZ + ThroneHallSection.StairTop);
            var platform = place.Platform ? new Vector4(ThroneHallSection.Top - Sill + edge * rise, ThroneHallSection.Top - Sill, 0f, 0f) : new Vector4(0f, -1000f, 0f, 0f);
            float wide = place.Across;
            if (!maskLooked)
            {
                maskLooked = true;
                mask = Resources.Load<Texture2D>(ThroneHallSection.ArtFolder + "ThroneHallWindowMask");
                if (mask == null) Debug.LogWarning("[왕좌 계단 홀 조명] 창 마스크(Resources/" + ThroneHallSection.ArtFolder + "ThroneHallWindowMask)가 없어 창살 무늬빛 없이 보여요");
            }
            bool masked = pattern && mask != null;
            if (mask != null) Shader.SetGlobalTexture(MaskId, mask);
            Shader.SetGlobalVector(WinCentreId, sill);
            Shader.SetGlobalVector(WinRightId, transform.right);
            Shader.SetGlobalVector(WinUpId, transform.up);
            Shader.SetGlobalVector(WinNormalId, -transform.forward);
            Shader.SetGlobalVector(MaskRectId, new Vector4(MaskRect.x * wide, MaskRect.y, 1f / (MaskRect.width * wide), 1f / MaskRect.height));
            Shader.SetGlobalVector(MaskInfoId, new Vector4(mask != null ? mask.width / (MaskRect.width * wide) : 0f, patternSoft, patternSpread, masked ? 1f : 0f));
            Shader.SetGlobalVector(PlatformId, platform);
            var throne = place.Backlit ? new Vector4(ThroneBackHalf, place.Throne.y + ThroneBackTop - Sill + ThroneBackBefore * rise, ThroneBackBefore, 0f) : new Vector4(-1000f, -1000f, 0f, 0f);
            Shader.SetGlobalVector(ThroneId, throne);
            // the hall's inside from the window's plane: to the door wall's inner face, wall to wall, up to the vault
            Shader.SetGlobalVector(InsideId, new Vector4(Window - ThroneHallSection.ArtZ * place.Along + .05f, (ThroneHallSection.Outer - .2f) * wide, ThroneHallSection.Height - Sill + .9f, 0f));

            var paneBase = new Vector4(sill.x, sill.y, sill.z, Apex - Sill);
            Sky(ThroneHallSection.EndSky, transform, windowLow, windowMid, windowHigh, windowStop, true, windowClouds, windowCore, paneBase,
                new Vector4(0f, coreHeight, Mathf.Max(coreAcross, .1f), Mathf.Max(coreUp, .1f)));
            Sky(ThroneHallSection.TopSky, transform, skylightTint, skylightTint, skylightTint, .5f, false, sideClouds, Color.black, paneBase, new Vector4(0f, 0f, 1f, 1f));
            Sky(ThroneHallSection.SideSky, transform, sideLow, sideMid, sideHigh, sideStop, false, sideClouds, Color.black, paneBase, new Vector4(0f, 0f, 1f, 1f));
            if (shaftMaterial != null)
            {
                shaftMaterial.SetVector("_HaloColor", glowAir);
                Vector3 middle = transform.TransformPoint(new Vector3(0f, Sill + glowHeight, Window - glowBefore));
                shaftMaterial.SetVector("_HaloAt", new Vector4(middle.x, middle.y, middle.z, Mathf.Max(glowRadius, .1f)));
                Vector3 up = transform.up;
                shaftMaterial.SetVector("_HaloUp", new Vector4(up.x, up.y, up.z, Mathf.Clamp(glowSqueeze, .05f, 4f)));
                shaftMaterial.SetVector("_SunColor", shaftColor);
                shaftMaterial.SetFloat("_Density", shaftDensity);
                shaftMaterial.SetFloat("_G", shaftForward);
                shaftMaterial.SetFloat("_Steps", shaftSteps);
                shaftMaterial.SetFloat("_Dust", shaftDust);
                shaftMaterial.SetFloat("_Streaks", shaftStreaks);
                shaftMaterial.SetFloat("_LowShare", shaftLowShare);
                shaftMaterial.SetFloat("_Fade", shaftFade);
                shaftMaterial.SetFloat("_Clear", airClear);
                shaftMaterial.SetVector("_WinCentre", sill);
                shaftMaterial.SetVector("_WinRight", transform.right);
                shaftMaterial.SetVector("_WinUp", transform.up);
                shaftMaterial.SetVector("_WinNormal", -transform.forward);
                shaftMaterial.SetVector("_SunDir", travel);
                // Drawn wider, the pointed arch keeps its height over the spring: its two arcs' radius follows.
                float half = WindowShape.x * wide, arch = 2f * WindowShape.z * WindowShape.x - WindowShape.x * WindowShape.x;
                shaftMaterial.SetVector("_WinShape", new Vector4(half, WindowShape.y, wide == 1f ? WindowShape.z : (arch + half * half) / (2f * half), shaftSpread));
                shaftMaterial.SetVector("_WinBars", new Vector4(WindowBars.x * wide, WindowBars.y, WindowBars.z, WindowBars.w));
                shaftMaterial.SetVector("_Platform", platform);
                shaftMaterial.SetVector("_Throne", throne);
                if (beam != null) shaftMaterial.SetMatrix("_BeamBox", beam.worldToLocalMatrix);
            }
            if (key != null)
            {
                key.color = keyColor;
                key.intensity = keyIntensity;
                key.enabled = keyIntensity > .01f;
            }
        }

        // A piece of sky (ThroneHallSky.shader): the hall's frame in the world, its three colours low to high (linear)
        // and where the middle one stands, up the pane itself or up the sky, the clouds' share, the pane's core.
        static void Sky(Material sky, Transform hall, Color low, Color mid, Color high, float stop, bool byPane, float clouds,
                        Color core, Vector4 paneBase, Vector4 coreAt)
        {
            if (sky == null) return;
            sky.SetVector("_SkyRight", hall.right);
            sky.SetVector("_SkyUp", hall.up);
            sky.SetVector("_SkyForward", hall.forward);
            sky.SetVector("_SunAngles", new Vector4(SunAzimuth, CloudElevation, 0f, 0f));
            sky.SetVector("_Low", low);
            sky.SetVector("_Mid", mid);
            sky.SetVector("_High", high);
            sky.SetVector("_Stops", new Vector4(stop, 45f, 0f, 0f));
            sky.SetFloat("_Pane", byPane ? 1f : 0f);
            sky.SetFloat("_Cloud", clouds);
            sky.SetVector("_Core", core);
            sky.SetVector("_PaneBase", paneBase);
            sky.SetVector("_CoreAt", coreAt);
        }

        // w 1 = the hall's sun, shafts and grade whole.
        void Apply(float w)
        {
            lastApplied = w;
            Shader.SetGlobalFloat(SunId, w);
            if (grade != null) grade.Weight = w;
            if (shaftBox != null)
            {
                float strength = shafts ? shaftStrength * w : 0f;
                shaftMaterial.SetFloat(IntensityId, strength);
                shaftBox.enabled = strength > .002f;
            }
        }

        void Restore()
        {
            applied = false;
            lastApplied = -1f;
            Shader.SetGlobalFloat(SunId, 0f);
            if (grade != null) grade.Weight = 0f;
            if (shaftBox != null) shaftBox.enabled = false;
        }

        void OnDisable()
        {
            if (applied) Restore();
            weight = 0f;
            if (zone != null) zone.Weight = 0f;
        }

        void OnDestroy()
        {
            zone?.Remove();
            foreach (var o in made)
                if (o != null) Destroy(o);
        }

        // ------------------------------------------------------------------ what the light is made of

        // The throne from the nave: its front is in its own shade under the window, this makes it read as gold.
        void Key()
        {
            key = new GameObject("Throne key").AddComponent<Light>();
            key.transform.SetParent(rig, false);
            var target = place.Throne + Vector3.up * 2.2f;
            var at = new Vector3(0f, target.y + 9.6f, target.z - 18.02f);
            key.transform.localPosition = at;
            key.transform.localRotation = Quaternion.LookRotation(target - at, Vector3.up);
            key.type = LightType.Spot;
            key.spotAngle = 30f;
            key.innerSpotAngle = 17f;
            key.range = 34f;
            key.shadows = LightShadows.None;
            key.renderMode = LightRenderMode.ForcePixel;
        }

        // The grade's numbers are a volume profile's: made again when a field changes.
        void Grade()
        {
            if (gradeHost != null) Destroy(gradeHost);
            gradeHost = new GameObject("Throne hall grade");
            gradeHost.transform.SetParent(rig, false);
            grade = ZoneGrade.Add(gradeHost, "Throne hall grade", new ZoneGrade.Look
            {
                exposure = exposure, contrast = contrast, saturation = saturation, temperature = temperature, tint = tint,
                filter = filter, shadows = shadowTint, highlights = highlightTint,
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter,
                bloomTint = bloomTint, vignette = vignette, vignetteSmoothness = .45f,
            });
            grade.Weight = applied ? weight : 0f;
        }

        // The light in the air is drawn on a box round the hall's inside (the window's glow is worked out along the
        // whole view ray in it); the sun's shafts are marched inside a second box round the beam from the window to
        // the door, the long side along the light (the vault's way, RoyalVaultLighting.Windows): an empty transform,
        // the shader gets its matrix.
        void Shafts()
        {
            var shader = Resources.Load<Shader>(ThroneHallSection.ArtFolder + "ThroneHallShafts");
            if (shader == null || !shader.isSupported) return;
            shaftMaterial = new Material(shader) { name = "Throne hall light in the air" };
            made.Add(shaftMaterial);
            var mesh = Box();
            made.Add(mesh);
            // From 7 m before the window's middle (its apex starts the beam that far up the light) to the floor at
            // the door, 58 m on; across: the window seen along the light, and a margin.
            float before = 7f, length = 58f * place.Along;
            var mid = new Vector3(0f, (Sill + Apex) * .5f, Window);
            beam = new GameObject("Sun beam (box)").transform;
            beam.SetParent(rig, false);
            beam.localPosition = mid + SunTravel.normalized * (length * .5f - before);
            beam.localRotation = Quaternion.LookRotation(SunTravel, Vector3.up);
            beam.localScale = new Vector3(12.6f * place.Across, 19.8f, length);
            // The hall's inside, door to glass, wall to wall, floor to vault.
            var go = new GameObject("Light in the air");
            go.transform.SetParent(rig, false);
            go.transform.localPosition = new Vector3(0f, ThroneHallSection.Height * .5f + .5f, (ThroneHallSection.ArtZ + 24f) * place.Along);
            go.transform.localScale = new Vector3(ThroneHallSection.Outer * 2f * place.Across, ThroneHallSection.Height + 1.5f, 49f * place.Along);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = shaftMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            shaftBox = r;
        }

        // A unit cube about its middle (the shader cuts the view ray to +-0.5), no collider.
        static Mesh Box()
        {
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) - .5f, ((i >> 1) & 1) - .5f, ((i >> 2) & 1) - .5f);
            var mesh = new Mesh { name = "Throne hall shaft box" };
            mesh.SetVertices(v);
            mesh.SetTriangles(new[]
            {
                0, 2, 3, 0, 3, 1,   4, 5, 7, 4, 7, 6,   0, 1, 5, 0, 5, 4,
                2, 6, 7, 2, 7, 3,   0, 4, 6, 0, 6, 2,   1, 3, 7, 1, 7, 5,
            }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // One probe for the whole hall, drawn from over the nave's middle. A probe's box stands along the world's axes
        // whatever way the course turns the hall: the hall's inside as the world sees it.
        void Probe()
        {
            var go = new GameObject("Hall probe");
            go.transform.SetParent(rig, false);
            go.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(0f, 7f, (ThroneHallSection.ArtZ + 20f) * place.Along)), Quaternion.identity);
            var half = new Vector3(ThroneHallSection.HalfWidth * place.Across, ThroneHallSection.Height * .5f, ThroneHallSection.Length * .5f * place.Along);
            var middle = new Vector3(0f, half.y, ThroneHallSection.ArtZ * place.Along + half.z);
            var box = new Bounds(transform.TransformPoint(middle), Vector3.zero);
            for (int i = 0; i < 8; i++)
                box.Encapsulate(transform.TransformPoint(middle + Vector3.Scale(half, new Vector3((i & 1) * 2 - 1, ((i >> 1) & 1) * 2 - 1, ((i >> 2) & 1) * 2 - 1))));
            hallProbe = go.AddComponent<ReflectionProbe>();
            hallProbe.enabled = false;   // until it is drawn (LateUpdate)
            hallProbe.mode = ReflectionProbeMode.Realtime;
            hallProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            hallProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            hallProbe.boxProjection = true;
            hallProbe.hdr = true;
            hallProbe.resolution = 256;
            hallProbe.importance = 3;   // over GameProbes' boxes that follow the camera
            hallProbe.blendDistance = 2f;
            hallProbe.nearClipPlane = .3f;
            hallProbe.farClipPlane = 120f;
            hallProbe.size = box.size;
            hallProbe.center = box.center - go.transform.position;
        }
    }
}
