using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // R1072 (2026-12-17; the user: the four new maps without a light of their own each get "a lighting shader from the
    // concept art's lighting, with game math"): the knight stables' own light and screen finish, the portrait gallery's and
    // the observatory's way - made in code in Play, added by KnightStablesDressing once the models hang.
    //
    // What the concept art lights the stables with (KnightStablesConcept and KnightStablesExact PROMPT · NOTES, the team's
    // style sheet's "04 마굿간"; the pictures themselves are on the PC that made them): "clear neutral daylight, soft
    // shadows, clean blue sky" - one sun high in a blue sky, the morning of the day the knights ride out (the design's
    // 분위기) - and "soft warm grey-brown shade": what is out of the sun is lit by sand, straw and cream stone, warm and
    // never black; "no fog, no light shafts, not dark, no yellow or sepia cast". The warm sources are few and small: the
    // forge's hearth (the yard door, "안의 불빛은 코드"), the gate lanterns and the vents (already KnightStablesFx's real
    // lights) and, from the FX plan, the stall light coming up through an open hay hatch.
    //   sun        the scene's own (JY-gfx KeepSun: one time of day across the course), soft shadows
    //   ambient    a little more of the scene's sky than the plain course has (bright and cheerful, "not dark"), a third of
    //              it bounced first off the warm sand and stone (ZoneLight AmbientNeutral · AmbientTint)
    //   no haze    the concept's "no fog": the scene's fog stays as it is
    //   grade      ZoneGrade: neutral daylight (temperature +2 at most, no sepia), a little more colour and contrast, shade
    //              lifted a touch warm-brown, a soft bloom only the hearth and the lanterns reach, a faint vignette
    //   volumes    KnightStables/Lighting/KS_StableLight.shader (its header has the math): floor bounce under the stall
    //              barn's roofs, under the west wing's loft and in the loft; the forge hearth's glow spilling under its yard
    //              door (flickering +-8 %, the FX plan's 화덕 빛); a light up through each hay hatch while its lid hangs open
    //              (KnightStablesTimes.Hatch - the hatch's own clock, read only)
    // The scene-wide parts and every volume are the stables' only while the camera is in or near them (ZoneLight, R734:
    // weight 1 in the stables' box, 0 at 24 m out, eased over about two seconds), so the corridor joins to the section before
    // and the one after change their light smoothly. Pictures only: no judgment, nothing online.
    // Budget (min spec, the FX plan's 빛 row): no new real-time light, no new shadow; 8 boxes, one depth read a pixel.
    public sealed class KnightStablesLighting : MonoBehaviour
    {
        public static bool Enabled = true;
        public const string ShaderPath = "KnightStables/Lighting/KS_StableLight";

        [Header("Sun (the scene's own)")]
        [Range(0f, 1f)] public float sunScale = 1f;
        public bool softShadows = true;

        [Header("Ambient (no haze: the concept's \"no fog\")")]
        [Tooltip("How much of the scene's sky light (1 as the scene has it)")]
        [Range(0f, 2f)] public float sky = 1.1f;
        [Tooltip("How much of it bounced off the sand, straw and stone first (0 the sky's own colour)")]
        [Range(0f, 1f)] public float bounce = .32f;
        public Color bounceTint = new Color(1f, .93f, .84f);

        [Header("Floor bounce under the roofs (the shader's bounce volumes)")]
        public Color floorColour = new Color(1f, .85f, .64f);      // sunlit sand and straw
        [Range(0f, 1.5f)] public float barnBounce = .45f, wingBounce = .4f, loftBounce = .3f;
        [Tooltip("Height (m) over the floor at which its bounce falls to 1/e")]
        public float bounceHeight = 3f;

        [Header("Warm sources (the shader's lamp volumes)")]
        public Color hearthColour = new Color(1f, .52f, .2f);
        [Range(0f, 6f)] public float hearth = 2.6f;
        [Range(0f, .3f)] public float hearthFlicker = .08f;        // the FX plan: ±8 %
        public Color hatchColour = new Color(1f, .9f, .74f);
        [Range(0f, 6f)] public float hatch = 2.2f;
        [Tooltip("Of a hatch's light while its lid creaks (a crack of light before it opens)")]
        [Range(0f, 1f)] public float creakShare = .25f;

        [Header("Grade (over the game's own)")]
        public float exposure = 0f;
        [Range(-100f, 100f)] public float contrast = 8f, saturation = 10f, temperature = 2f;
        public Vector4 shadowTint = new Vector4(1.03f, 1f, .95f, 0f);
        public float bloomThreshold = 1.1f, bloomIntensity = .3f;
        [Range(0f, 1f)] public float bloomScatter = .6f, vignette = .1f;

        public const float BlendMetres = 24f;
        // The stables in the section frame (KnightStablesBuilder): the forecourt (z -2) to the yard's north end (z 112),
        // the west wing's outer wall to the east wing's, the ditch's bed (-2.5) to the gatehouse towers' tops.
        public static readonly Bounds Area = new Bounds(new Vector3(0f, 8f, 55f), new Vector3(84f, 24f, 118f));
        // Where the forge's yard door is (Z2 NOTES: the A05 doorway on the wall's x 30 face, z 62; its two leaves shut):
        // the hearth's light spills from under it.
        public static readonly Vector3 HearthDoor = new Vector3(B.EastX0 - .1f, .35f, 62f);
        public const float HearthReach = 3.2f, HatchReach = 3.2f, LampEdge = .2f;
        // A hatch's light eases to its lid's state over this (s): the lid swings in about a tenth of a second.
        public const float HatchEase = .1f;

        sealed class Volume
        {
            public Material material;
            public MeshRenderer renderer;
            public float strength, level, seed;
            public int hatch = -1;          // the hay hatch it shines up through (-1: none)
            public bool flicker;
        }

        readonly List<Volume> volumes = new List<Volume>();
        readonly List<Object> made = new List<Object>();
        Transform frame, rig;
        ZoneGrade grade;
        ZoneLight zone;
        bool built;

        /// <summary>Volumes made (the Play check).</summary>
        public int Volumes => volumes.Count;
        /// <summary>Volumes drawn this frame.</summary>
        public int Lit { get; private set; }
        /// <summary>The stables' share of the scene's light now (0 .. 1).</summary>
        public float Weight => zone != null ? zone.Weight : 0f;
        public bool Built => built;

        public static void AddTo(GameObject content)
        {
            if (!Enabled || !Application.isPlaying) return;   // Edit mode (the validation's pictures): the scene's light
            if (content.GetComponent<KnightStablesLighting>() == null) content.AddComponent<KnightStablesLighting>();
        }

        IEnumerator Start()
        {
            yield return null;   // the dressing's other after-dress steps (the LODs, the effects) finish this frame
            frame = transform;   // the content: the section frame (KnightStablesFx's)
            rig = new GameObject("Stables light").transform;
            rig.SetParent(transform, false);
            var shader = Resources.Load<Shader>(ShaderPath);
            if (shader != null && shader.isSupported) MakeVolumes(shader);
            else Debug.LogWarning("[나이트 마구간 조명] 조명 셰이더 " + ShaderPath + (shader == null ? " 없음" : " 이 그래픽에서 안 됨") + ": 볼륨 없이 해 · 주변광 · 색 보정만");
            grade = ZoneGrade.Add(rig.gameObject, "Knight stables grade", new ZoneGrade.Look
            {
                exposure = exposure, contrast = contrast, saturation = saturation, temperature = temperature, tint = 0f, filter = Color.white,
                shadows = shadowTint, highlights = new Vector4(1f, 1f, 1f, 0f),
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = new Color(1f, .9f, .78f),
                vignette = vignette, vignetteSmoothness = .45f,
            });
            grade.Weight = 0f;
            zone = ZoneLight.Add("Knight stables");
            Look();
            built = true;
            Debug.Log("[나이트 마구간 조명] 아침 햇빛(장면 그대로) · 따뜻한 주변광 · 색 보정 · 조명 볼륨 " + volumes.Count
                      + "개(지붕 밑 바닥 반사 3 · 화덕 1 · 건초 구멍 " + T.HatchZ.Length + ") — 카메라가 마구간 안일 때만");
        }

        // ------------------------------------------------------------------ the volumes

        void MakeVolumes(Shader shader)
        {
            // Floor bounce: the box spans the roofed space, a metre past its walls (the sides fade over 1.5 m).
            Bounce(shader, "Stall barn bounce", new Vector3(B.BarX0 - 1f, -.5f, B.BarZ0 - 1f), new Vector3(B.AisleEndX + 1f, B.BarEave + .5f, B.BarZ1 + 1f), 0f, barnBounce);
            Bounce(shader, "West wing bounce", new Vector3(B.WestX0 - 1f, -.5f, B.WingZ0), new Vector3(B.WestX1 + 1f, B.LoftY, B.WingZ1 + 1f), 0f, wingBounce);
            Bounce(shader, "Loft bounce", new Vector3(B.WestX0 - 1f, B.LoftY - .2f, B.LoftZ0 - 1f), new Vector3(B.WestX1 + 1f, B.WingRidge + .3f, B.LoftZ1 + 1f), B.LoftY, loftBounce);
            // The hearth under the forge's yard door, flickering.
            var v = Lamp(shader, "Forge hearth glow", HearthDoor, HearthReach, hearthColour, hearth);
            if (v != null) { v.flicker = true; v.seed = 3.7f; }
            // Up through each hay hatch (the light of the stall below), from just under the loft's floor.
            float mid = (B.WalkX0 + B.WalkX1) * .5f;
            for (int i = 0; i < T.HatchZ.Length; i++)
            {
                v = Lamp(shader, "Hay hatch light " + (i + 1), new Vector3(mid, B.LoftY - .45f, T.HatchZ[i]), HatchReach, hatchColour, hatch);
                if (v != null) v.hatch = i;
            }
        }

        void Bounce(Shader shader, string name, Vector3 lo, Vector3 hi, float groundY, float strength)
        {
            var v = Box(shader, name, (lo + hi) * .5f, hi - lo, floorColour, strength, true);
            v.material.SetFloat("_GroundY", frame.TransformPoint(new Vector3(0f, groundY, 0f)).y);
            v.material.SetFloat("_Height", bounceHeight);
            v.material.SetFloat("_Edge", 1.5f);
        }

        Volume Lamp(Shader shader, string name, Vector3 at, float reach, Color colour, float strength)
        {
            var v = Box(shader, name, at, Vector3.one * (2f * reach + 2f * LampEdge), colour, strength, false);
            v.material.SetVector("_LightPos", frame.TransformPoint(at));
            v.material.SetFloat("_Radius", reach);
            v.material.SetFloat("_Edge", LampEdge);
            return v;
        }

        Volume Box(Shader shader, string name, Vector3 centre, Vector3 size, Color colour, float strength, bool bounceKind)
        {
            var mat = new Material(shader) { name = name };
            mat.SetColor("_Color", colour);
            mat.SetFloat("_Intensity", 0f);
            if (bounceKind) mat.EnableKeyword("_KS_BOUNCE");
            made.Add(mat);
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(rig, false);
            box.transform.localPosition = centre;
            box.transform.localScale = size;
            var r = box.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            var v = new Volume { material = mat, renderer = r, strength = strength };
            volumes.Add(v);
            return v;
        }

        // ------------------------------------------------------------------ every frame

        void Look()
        {
            zone.KeepSun = true;      // JY-gfx: the scene's own sun - its way, colour and strength - one time of day
            zone.TurnSun = false;
            zone.SunScale = sunScale;
            zone.SoftShadows = softShadows;
            zone.AmbientScale = sky;
            zone.Roof = .5f;   // R1221: stalls under a roof and a yard in the sun
            zone.AmbientNeutral = bounce;
            zone.AmbientTint = bounceTint;
            zone.Fog = false;         // the concept: "no fog"
        }

        void LateUpdate()
        {
            if (!built || zone == null) return;
            Look();
            float w = zone.Ease(SectionCourtLight.Inside(frame, Area, BlendMetres));
            if (grade != null) grade.Weight = w;
            Drive(w, ObstacleClock.Now, Time.time, Mathf.Min(Time.unscaledDeltaTime, .1f));
        }

        // Each volume's strength: the zone's weight x its own (x the hearth's flicker, x the hatch's lid).
        void Drive(float w, double clock, float time, float dt)
        {
            int lit = 0;
            foreach (var v in volumes)
            {
                float k = 1f;
                if (v.hatch >= 0)
                {
                    float target = HatchTarget(T.Hatch(v.hatch, clock, out _), creakShare);
                    v.level = Approach(v.level, target, dt, HatchEase);
                    k = v.level;
                }
                if (v.flicker) k *= Flicker(v.seed, time, hearthFlicker);
                float s = v.strength * k * w;
                bool on = s > .002f;
                if (on) v.material.SetFloat("_Intensity", s);
                if (v.renderer.enabled != on) v.renderer.enabled = on;
                if (on) lit++;
            }
            Lit = lit;
        }

        void OnDisable()
        {
            if (grade != null) grade.Weight = 0f;
            if (zone != null) zone.Weight = 0f;
            foreach (var v in volumes) if (v.renderer != null) v.renderer.enabled = false;
            Lit = 0;
        }

        void OnDestroy()
        {
            zone?.Remove();
            foreach (var o in made)
                if (o != null) Destroy(o);
        }

        // ------------------------------------------------------------------ the math (the shader's twins, for the checks)

        /// <summary>
        /// The windowed inverse square the shader lights a lamp's surfaces with (Karis 2013): 1/(d^2 + 1) near the
        /// light, the window saturate(1 - (d/r)^4)^2 taking it to exactly 0 at the reach r.
        /// </summary>
        public static float Falloff(float d, float r)
        {
            float x = d * d / (r * r);
            float win = Mathf.Clamp01(1f - x * x);
            return win * win / (d * d + 1f);
        }

        /// <summary>Wrapped Lambert: (N.L + w) / (1 + w), 0 .. 1 (w 0: Lambert).</summary>
        public static float Wrapped(float nl, float wrap) => Mathf.Clamp01((nl + wrap) / (1f + wrap));

        /// <summary>Schlick's Fresnel for a dielectric (F0 0.04) at the half-angle cosine `vh`.</summary>
        public static float Schlick(float vh) => .04f + .96f * Mathf.Pow(1f - Mathf.Clamp01(vh), 5f);

        /// <summary>
        /// The floor's bounce on a face with normal height `ny` (N.y) at `h` metres over it: the view factor of an
        /// infinite plane below, (1 - N.y) / 2, thinned as exp(-h / H).
        /// </summary>
        public static float FloorBounce(float ny, float h, float height) => .5f * (1f - ny) * Mathf.Exp(-Mathf.Max(h, 0f) / Mathf.Max(height, 1e-3f));

        /// <summary>
        /// The hearth's flicker: 1 + a times two octaves of Perlin noise (2/3 slow, 1/3 quick), so never past 1 +- a and
        /// never a hard step (Mathf.PerlinNoise is smooth); `seed` picks the lamp's own path.
        /// </summary>
        public static float Flicker(float seed, float time, float amount)
        {
            float slow = Mathf.PerlinNoise(seed, time * 1.3f) * 2f - 1f;
            float quick = Mathf.PerlinNoise(seed + 7.1f, time * 3.7f) * 2f - 1f;
            return 1f + amount * Mathf.Clamp(.65f * slow + .35f * quick, -1f, 1f);
        }

        /// <summary>A hatch's light for its lid's state (KnightStablesTimes.Hatch): shut 0, creaking `creak`, open 1.</summary>
        public static float HatchTarget(int state, float creak) => state >= 2 ? 1f : state == 1 ? creak : 0f;

        /// <summary>An exponential approach to `target` with time constant `tau` - frame rate independent.</summary>
        public static float Approach(float level, float target, float dt, float tau) => target + (level - target) * Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f));
    }
}
