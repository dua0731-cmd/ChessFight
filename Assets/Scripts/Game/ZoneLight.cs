using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChessFight.Game
{
    /// <summary>
    /// One place's light over the scene's (R734): the sun's colour, strength, shadow darkness and (if it says so) way,
    /// the ambient light and the haze, mixed with every other place's by one mixer each frame.
    /// </summary>
    /// <remarks>
    /// R734 (the user, 11-21: "마차뜰에서 도개교로 넘어갈 때 후처리 때문에 조명이 확 바껴 자연스럽게 이어지게 처리 해주고
    /// 나머지 모든 조합들 에서도 자연스럽게"). The carriage yard (PawnRush YardAtmosphere), the Royal Library and the Royal
    /// Observatory each noted the scene's light the first frame their weight went over 0, wrote their own over it and put
    /// the noted one back at 0. Three things made the change sudden:
    ///   - the round's ambient light is the sky's (spherical harmonics); each place switched it to a three-colour gradient
    ///     made from three samples of it, so the light jumped the moment a place came in and again as it went
    ///   - the fade was short (8 to 14 m from the place's box, mostly inside the 10 m corridor) and eased over only half
    ///     a second, so a running pawn crossed the whole change in a second or so
    ///   - two places fading at once would each have noted the other's light as "the scene's" and put it back wrongly
    /// Now every place hands its look and a weight to this class; the mixer notes the scene's light once, blends the
    /// scene's and every place's by their weights (the ambient light as spherical harmonics, so weight 0 is the scene's
    /// light exactly), and puts the scene's back when no place is left. Places ease their weight with Ease (a smooth
    /// follow over about two seconds) and fade it by the camera's distance from their box with Inside.
    /// Nothing is synced: every PC fades by its own camera. Pictures only.
    /// </remarks>
    public sealed class ZoneLight
    {
        // ------------------------------------------------------------------ the look (read by the mixer every frame)

        public string Name;
        /// <summary>Turn the scene's sun to SunRotation (else only its colour, strength and shadows change).</summary>
        public bool TurnSun;
        public Quaternion SunRotation = Quaternion.identity;
        public Color SunColor = Color.white;
        public float SunIntensity = 1f, ShadowStrength = 1f;
        /// <summary>Soft shadows on the sun while this place is in.</summary>
        public bool SoftShadows;
        /// <summary>In a scene with no directional light, make one (strength 0 outside the place).</summary>
        public bool BringSun;
        /// <summary>
        /// JY-gfx (2026-11-24): the scene's own sun for this place's share - its colour, strength, shadows and way - so
        /// the time of day never changes from place to place (JY: "1코스, 2코스, 3코스 다 시간은 그냥 아침이야. 맵을
        /// 진행할수록 해 위치가 변하는 기믹은 없어"). SunColor, SunIntensity, ShadowStrength and TurnSun are not read.
        /// </summary>
        public bool KeepSun;
        /// <summary>
        /// R1052: with KeepSun, the scene's sun's strength times this for this place's share (1: as it is). A walled hall
        /// with no roof that its lid shuts to the sun (GameCourses.Look.SunInside) puts it out: a shadow is drawn only up to
        /// the shadow distance, and past it the hall's floor stood in full sun.
        /// </summary>
        public float SunScale = 1f;
        /// <summary>
        /// R1221: how much of the sun this place's roofs and walls keep out, 0 .. 1. With the player's shadows off (낮음) nothing
        /// does: a room's floor and walls stood in full sun, twice as bright as in every other grade. The mixer takes that much
        /// of the sun away then, for this place's share. 1 a room, .5 a yard with sheds, 0 open ground.
        /// </summary>
        public float Roof;
        /// <summary>The ambient light as a sky / horizon / ground gradient.</summary>
        public Color Sky = Color.gray, Equator = Color.gray, Ground = Color.gray;
        /// <summary>
        /// JY-gfx: at 0 or more, the ambient light is the scene's own (its sky's, as the mixer noted it) times this,
        /// instead of the gradient: indoors only less of the same sky's light gets in ("실내라 스카이 조명이나 선 라이트
        /// 영향을 좀 덜받는거지"). AmbientNeutral makes it that much greyer (0 the sky's own colour, 1 grey: light that
        /// bounced off the walls before it reached anything).
        /// </summary>
        public float AmbientScale = -1f, AmbientNeutral;
        /// <summary>JY-gfx: the colour the bounced light takes from the room (its walls' and floors' own: warm for cream
        /// stone and wood); AmbientNeutral turns that much of the sky's light into grey times this.</summary>
        public Color AmbientTint = Color.white;
        /// <summary>JY-gfx: light the room itself gives back, on top of the ambient light above, as harmonics (null: none): a
        /// wide soft light from any side that costs nothing to draw. 1 in it is 1 on a surface facing it, whatever the scene's
        /// ambient intensity.</summary>
        public SphericalHarmonicsL2? Bounced;
        /// <summary>
        /// R1197, the grand stair hall alone (GameCourses.Look.RoomLight): its Bounced follows the camera from room to room and it
        /// holds the sun its own way. The mixer lays such a place again when its light has changed, not only when a weight has, and
        /// gives the sun its way back however the place leaves (its section taken away, a jump of the camera). Every other place is
        /// mixed exactly as before.
        /// </summary>
        public bool Follows;
        /// <summary>R1221: a place's light changed though its weight did not (another grade picked): the mixer lays all of it again once.</summary>
        public static bool Relay;
        /// <summary>A linear haze (off: the scene's fog stays).</summary>
        public bool Fog;
        public Color FogColor = Color.gray;
        public float FogStart = 100f, FogEnd = 500f;

        /// <summary>Seconds a place's weight takes to follow where the camera is (SmoothDamp's smooth time).</summary>
        public const float EaseSeconds = .7f;
        /// <summary>The linear fog a scene with none fades from ("none": past everything, PawnRushRound.FarFog's).</summary>
        public const float NoFogStart = 3000f, NoFogEnd = 6000f;
        internal const float Off = .0005f;
        /// <summary>JY-gfx: how often the mixer found the scene's ambient light changed under the mix and noted it again.</summary>
        public static int Renotes;

        internal float weight;
        float velocity;
        bool eased, removed;
        // The ambient gradient as spherical harmonics, made again when the colours change.
        SphericalHarmonicsL2 ambient;
        Color madeSky, madeEquator, madeGround;
        bool ambientMade;

        internal static readonly List<ZoneLight> zones = new List<ZoneLight>();
        internal static readonly HashSet<Light> owned = new HashSet<Light>();

        /// <summary>A new place. Its weight starts at 0 (nothing of the scene's is touched).</summary>
        public static ZoneLight Add(string name)
        {
            var zone = new ZoneLight { Name = name };
            zones.Add(zone);
            ZoneLightMixer.Ensure();
            return zone;
        }

        /// <summary>The place is gone (its owner destroyed): the mix goes on without it.</summary>
        public void Remove()
        {
            removed = true;
            weight = 0f;
            zones.Remove(this);
        }

        /// <summary>A light the place made (a fill): never taken for the scene's sun.</summary>
        public static void Own(Light light)
        {
            if (light != null) owned.Add(light);
        }

        /// <summary>0 = nothing of the place's, 1 = all of it.</summary>
        public float Weight
        {
            get => weight;
            set => weight = removed ? 0f : Mathf.Clamp01(value);
        }

        /// <summary>
        /// While true, places jump straight to where the camera is (no easing): the round's prewarm tour, which shows one
        /// frame at each spot behind the loading screen and must find each place's light whole there.
        /// </summary>
        public static bool Instant;

        /// <summary>R1217: how much of its light the place `frame` stands in may give now, 0 to 1 (PawnRush CourseVeil: only the
        /// camera's place in a round lights the scene). Null: all of it.</summary>
        public static System.Func<Transform, float> Gate;
        /// <summary>R1217: up to this frame the camera has just been cut to elsewhere (a respawn, another player watched): the
        /// places take their weight at once, so the light of where it was does not trail after it.</summary>
        public static int CutUntil = -1;

        /// <summary>
        /// Eases the weight toward `target` (a smooth follow over about EaseSeconds) and returns it. A negative target (no
        /// camera yet) holds it. The first real target is taken at once, so a place the round starts in is lit from the
        /// first frame.
        /// </summary>
        public float Ease(float target)
        {
            if (target < 0f) return weight;
            target = Mathf.Clamp01(target);
            if (!eased || Instant || Time.frameCount <= CutUntil)
            {
                eased = true;
                velocity = 0f;
                Weight = target;
                return weight;
            }
            // (a film steps the game by a fixed time a picture: OrbitCamera, BotRunFilm. In the game captureDeltaTime is 0.)
            float dt = Mathf.Min(Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime, .1f);
            float w = Mathf.SmoothDamp(weight, target, ref velocity, EaseSeconds, Mathf.Infinity, dt);
            if (Mathf.Abs(w - target) < .002f && Mathf.Abs(velocity) < .02f)
            {
                w = target;
                velocity = 0f;
            }
            Weight = w;
            return weight;
        }

        // ------------------------------------------------------------------ the camera and the place's box

        static Camera view;
        static float lookForView;

        /// <summary>The camera drawing to the screen (Camera.main, else the first game camera), looked for at most once a second.</summary>
        public static Camera View()
        {
            if (view != null && view.isActiveAndEnabled) return view;
            if (Time.unscaledTime < lookForView) return null;
            lookForView = Time.unscaledTime + 1f;
            view = Camera.main;
            if (view == null)
                foreach (var c in Camera.allCameras)
                    if (c.cameraType == CameraType.Game && c.targetTexture == null) { view = c; break; }
            return view;
        }

        /// <summary>
        /// How far in the camera is: 1 inside `area` (in `frame`'s space), 0 `blend` metres (frame units) out, a smooth
        /// step between; -1 with no camera (Ease then holds).
        /// </summary>
        public static float Inside(Transform frame, Bounds area, float blend)
        {
            var cam = View();
            if (cam == null || frame == null) return -1f;
            var p = frame.InverseTransformPoint(cam.transform.position);
            float d = Vector3.Distance(area.ClosestPoint(p), p);
            float inside = 1f - Mathf.SmoothStep(0f, 1f, d / Mathf.Max(.5f, blend));
            return inside > 0f && Gate != null ? inside * Gate(frame) : inside;
        }

        /// <summary>
        /// R1126 (2026-12-20, the user: "집무실을 고치니까 다른 맵(스크린샷은 초상화 회랑)이 조명이 어두워졌어"): puts an
        /// ambient probe that was read from RenderSettings.ambientProbe back so it reads the same again. In the sky mode
        /// Unity's getter gives the probe it was given times the ambient intensity as a linear factor (the round's sky is
        /// at .8: x .6, CabinetLightLeakCheck.ProbeRoundTripBatch), so a plain read-then-write took 40 % of the sky's light
        /// away each time - every place that noted the scene's light and put it back (the mixer at its last place out,
        /// a gradient made for a moment, a skill's dimming) left the scene darker, and the next map was lit from that.
        /// Written once, read back, and written again scaled by what was lost when the two differ.
        /// </summary>
        public static void PutBackAmbient(SphericalHarmonicsL2 probe)
        {
            float gain = WriteAndMeasure(probe);
            if (gain != 1f) RenderSettings.ambientProbe = probe * gain;
        }

        // The mixer also needs the inverse gain of a sky probe while the camera is
        // crossing a threshold. Measure it on the active renderer and quality setting.
        internal static float WriteAndMeasure(SphericalHarmonicsL2 probe)
        {
            RenderSettings.ambientProbe = probe;
            var got = RenderSettings.ambientProbe;
            float want = .2126f * probe[0, 0] + .7152f * probe[1, 0] + .0722f * probe[2, 0];
            float have = .2126f * got[0, 0] + .7152f * got[1, 0] + .0722f * got[2, 0];
            return want > 1e-6f && have > 1e-6f && Mathf.Abs(have / want - 1f) > 1e-4f ? want / have : 1f;
        }

        /// <summary>The scene's sun as the mixer drives it (null while no place is in).</summary>
        public static Light Sun => ZoneLightMixer.Sun;

        // ------------------------------------------------------------------ ambient as spherical harmonics

        static bool warnedSpread;

        /// <summary>
        /// A sky / horizon / ground gradient as exactly the ambient light Unity's own gradient mode gives it: the gradient
        /// is put into RenderSettings for a moment and the harmonics Unity makes of it read back (it makes them at once;
        /// ZoneLightCheck draws both and compares), then everything is put back. Should Unity not have made them (the probe
        /// unchanged), an own approximation (Spread) stands in.
        /// </summary>
        public static SphericalHarmonicsL2 Gradient(Color sky, Color equator, Color ground)
        {
            var mode = RenderSettings.ambientMode;
            Color sky0 = RenderSettings.ambientSkyColor, equator0 = RenderSettings.ambientEquatorColor,
                  ground0 = RenderSettings.ambientGroundColor, flat0 = RenderSettings.ambientLight;
            var probe0 = RenderSettings.ambientProbe;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            var made = RenderSettings.ambientProbe;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientSkyColor = sky0;
            RenderSettings.ambientEquatorColor = equator0;
            RenderSettings.ambientGroundColor = ground0;
            RenderSettings.ambientLight = flat0;
            PutBackAmbient(probe0);   // R1126: read with the intensity in, so put back as read
            bool sameColours = mode == AmbientMode.Trilight && sky0 == sky && equator0 == equator && ground0 == ground;
            if (made == probe0 && !sameColours)
            {
                if (!warnedSpread) Debug.LogWarning("[ChessFight] 구간 조명: Unity가 그라디언트 주변광을 바로 만들지 않아 근사값을 씁니다.");
                warnedSpread = true;
                return Spread(sky, equator, ground);
            }
            return made;
        }

        // Directions spread evenly over the sphere (a Fibonacci spiral), for Spread.
        static Vector3[] spread;
        static float unitScale;
        static bool calibrated;

        /// <summary>
        /// The stand-in: the gradient taken as the light coming from every direction (sky straight up, horizon level,
        /// ground straight down, blended by height), summed as many small directional lights and scaled so one colour all
        /// round gives exactly that colour. Softer than Unity's own (ZoneLightCheck reports both).
        /// </summary>
        public static SphericalHarmonicsL2 Spread(Color sky, Color equator, Color ground)
        {
            Calibrate();
            var sh = new SphericalHarmonicsL2();
            sh.Clear();
            foreach (var d in spread)
            {
                var c = d.y >= 0f ? Color.Lerp(equator, sky, d.y) : Color.Lerp(equator, ground, -d.y);
                sh.AddDirectionalLight(d, c, unitScale);
            }
            return sh;
        }

        static void Calibrate()
        {
            if (calibrated) return;
            calibrated = true;
            const int n = 384;
            spread = new Vector3[n];
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < n; i++)
            {
                float y = 1f - (i + .5f) * 2f / n, r = Mathf.Sqrt(1f - y * y), a = golden * i;
                spread[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            // AddDirectionalLight's own scale and which way it takes the direction are Unity's: measure them. One light
            // from straight up must light an upward surface more than a downward one (else the directions are flipped);
            // white from every direction must come out white.
            var one = new SphericalHarmonicsL2();
            one.Clear();
            one.AddDirectionalLight(Vector3.up, Color.white, 1f);
            var probe = new[] { Vector3.up, Vector3.down };
            var got = new Color[2];
            one.Evaluate(probe, got);
            if (got[0].r < got[1].r)
                for (int i = 0; i < n; i++) spread[i] = -spread[i];
            var all = new SphericalHarmonicsL2();
            all.Clear();
            foreach (var d in spread) all.AddDirectionalLight(d, Color.white, 1f);
            all.Evaluate(probe, got);
            float level = (got[0].r + got[1].r) * .5f;
            unitScale = level > 1e-6f ? 1f / level : 1f;
        }

        internal SphericalHarmonicsL2 AmbientSH()
        {
            if (!ambientMade || Sky != madeSky || Equator != madeEquator || Ground != madeGround)
            {
                ambient = Gradient(Sky, Equator, Ground);
                madeSky = Sky;
                madeEquator = Equator;
                madeGround = Ground;
                ambientMade = true;
            }
            return ambient;
        }

    }
}
