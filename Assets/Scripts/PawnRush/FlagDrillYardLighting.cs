using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1080 (12-17, the user: the four new maps get their own light from their concept art, "게임 수학" applied): the flag drill
    // yard's light, made in code in Play and added by FlagDrillYardDressing once the models are on (.Lighting.cs). What the
    // concept sheets show (FD_C1 overview, FD_C2 the forest from the bridge, FD_C3 the reviewing stand, EP_1 v2): a clear late
    // morning; the sun high (about 55 degrees) behind the left shoulder, warm and strong; a deep blue sky with a few white
    // cumulus; short, soft-edged shadows that stay light and warm-grey because the sand and the cream limestone throw the sun
    // back up; brass finials and gold trims that catch it; the hills beyond the walls stepped back into pale blue air;
    // saturated, cheerful colour, a toy diorama. How it is made (the vault's, the gallery's and the observatory's way):
    //   sun        the scene's own (JY-gfx KeepSun: one time of day on every map), soft shadows while the yard is in
    //   sky light  all of the scene's sky (outdoors) with a little of it turned to the cream stone's warm bounce
    //   haze       the scene's linear haze a little bluer and nearer, so the hills over the walls step back
    //   grade      ZoneGrade: a touch warmer, more saturated and contrasty, a soft bloom on the brass, a light vignette
    //   surfaces   the yard's own shader (Resources/FlagDrillYard/Shaders/FDY_YardLit.shader, its math written there):
    //              wrapped Lambert sun, the floor's bounce by its view factor, normalised Blinn-Phong under Schlick, the
    //              sky's reflection, cloud shadows drifting with the flags' wind, exponential height haze with Rayleigh and
    //              Henyey-Greenstein in-scatter. Every URP Lit and ChessFight/WorldTiled material on the yard's renderers is
    //              swapped for a twin on it (made once per material, in memory; the assets are never touched).
    // Every part fades with one weight, the camera's place against the yard's box (ZoneLight.Inside, 24 m, eased about two
    // seconds; ZoneLight.Instant on the round's prewarm tour), so the neighbouring corridors and rooms meet it with no jump
    // (R734, R1052). The shader's extras are each times that weight: at 0 the yard's surfaces are plain Lambert + Blinn-Phong
    // under the scene's light. Low quality (the "Mobile" level or the 낮음 preset) drops the clouds and the height haze.
    // Pictures only: no collider, no physics, nothing synced (every PC fades by its own camera). Course 1 (Early_) is not
    // dressed by GfxMapLights, so GfxSections needs no entry for it.
    public sealed class FlagDrillYardLighting : MonoBehaviour
    {
        public static bool Enabled = true;
        public const string ShaderPath = "FlagDrillYard/Shaders/FDY_YardLit";

        [Header("Sun (the scene's own)")]
        [Range(0f, 1.5f)] public float sunScale = 1f;
        public bool softShadows = true;

        [Header("Sky light (the scene's sky)")]
        [Tooltip("How much of the scene's sky light (outdoors: all of it)")]
        [Range(0f, 2f)] public float sky = 1.05f;
        [Tooltip("How much of it comes off the cream stone and sand first (0 the sky's own colour)")]
        [Range(0f, 1f)] public float stoneBounce = .18f;
        public Color stoneTint = new Color(1f, .93f, .82f);

        [Header("Linear haze (the scene's, mixed)")]
        public bool haze = true;
        public Color hazeColor = new Color(.76f, .84f, .94f);   // the concept's pale blue air over the hills
        public float hazeStart = 150f, hazeEnd = 1400f;

        [Header("Yard shader: sun and bounce")]
        [Tooltip("Wrapped Lambert: how far past the terminator the sun creeps (0 plain Lambert)")]
        [Range(0f, .6f)] public float wrap = .3f;
        [Tooltip("The floor's albedo (sand and limestone, sRGB)")]
        public Color floorAlbedo = new Color(.80f, .70f, .52f);
        [Tooltip("The share of the floor in sun that throws its light up (the view factor does the rest)")]
        [Range(0f, 1f)] public float floorBounce = .5f;

        [Header("Yard shader: cloud shadows")]
        public bool clouds = true;
        public float cloudHeight = 150f;          // metres over the floor
        public float cloudSize = 80f;             // metres, one noise cell
        [Range(0f, 1f)] public float cloudCover = .28f;
        [Range(0f, 1f)] public float cloudDark = .32f;
        [Range(.01f, .4f)] public float cloudSoft = .12f;
        [Tooltip("Metres a second at the flags' full wind (FlagDrillYardWind.Strength 1)")]
        public float cloudSpeed = 9f;

        [Header("Yard shader: height haze")]
        public bool heightHaze = true;
        public float hazeDensity = .0011f;        // a, per metre at the floor
        public float hazeFalloff = .035f;         // b, per metre of height
        [Range(0f, .95f)] public float hazeSunG = .62f;
        public Color hazeSky = new Color(.66f, .78f, .94f);      // sRGB
        public Color hazeSunGlow = new Color(1f, .86f, .64f);    // sRGB, times the strength below
        [Range(0f, .3f)] public float hazeSunStrength = .05f;

        [Header("Grade (over the game's own)")]
        public float exposure = .05f;
        [Range(-100f, 100f)] public float contrast = 8f, saturation = 10f, temperature = 5f;
        public float bloomThreshold = 1.1f, bloomIntensity = .3f;
        [Range(0f, 1f)] public float bloomScatter = .6f, vignette = .1f;

        [Header("Surfaces")]
        [Tooltip("Swap the yard's URP Lit and WorldTiled materials for twins on its own shader (off: the URP look)")]
        public bool yardShader = true;

        const float BlendMetres = 24f;
        // The yard in the section frame: the barracks gate (z 0) and its wings (x +-50) to the exit (z 136), the floor to the
        // king's flagpole (12 + 24 m).
        public static readonly Bounds Area = new Bounds(new Vector3(0f, 18f, 68f), new Vector3(104f, 44f, 144f));

        static readonly int LightId = Shader.PropertyToID("_FDY_Light"), GroundId = Shader.PropertyToID("_FDY_Ground"),
            CloudId = Shader.PropertyToID("_FDY_Cloud"), WindId = Shader.PropertyToID("_FDY_Wind"),
            HazeId = Shader.PropertyToID("_FDY_Haze"), HazeSkyId = Shader.PropertyToID("_FDY_HazeSky"),
            HazeSunId = Shader.PropertyToID("_FDY_HazeSun");

        Transform frame;
        ZoneLight zone;
        ZoneGrade grade;
        bool built;
        Vector2 drift;   // the cloud deck's drift, metres (integrated, so a change of wind never jumps)
        int tier = -1;

        // What the swap did (FlagDrillYardPlayCheck reads these).
        public readonly Dictionary<Material, Material> Twins = new Dictionary<Material, Material>();
        public int TwinnedRenderers { get; private set; }
        public bool ShaderReady { get; private set; }
        public bool Built => built;
        public float Weight => zone != null ? zone.Weight : 0f;
        public static Shader YardShader => Resources.Load<Shader>(ShaderPath);

        public static void AddTo(GameObject content)
        {
            if (Enabled && Application.isPlaying && content.GetComponent<FlagDrillYardLighting>() == null)
                content.AddComponent<FlagDrillYardLighting>();
        }

        IEnumerator Start()
        {
            // The dressing's other steps first: the flag cloths, the stones and the z-fight copies (which make renderers of
            // their own) - at most a few seconds; then two frames more.
            var dressing = GetComponent<FlagDrillYardDressing>();
            float until = Time.realtimeSinceStartup + 6f;
            while (dressing != null && !dressing.ZFixDone && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            yield return null;
            var section = GetComponentInParent<PawnRushSection>();
            frame = section != null ? section.transform : transform;
            var rig = new GameObject("Flag drill yard light").transform;
            rig.SetParent(transform, false);
            string twinNote = yardShader ? SwapMaterials() : " · 연무뜰 셰이더 끔";
            grade = ZoneGrade.Add(rig.gameObject, "Flag drill yard grade", new ZoneGrade.Look
            {
                exposure = exposure, contrast = contrast, saturation = saturation, temperature = temperature, tint = 0f, filter = Color.white,
                shadows = new Vector4(1f, 1f, 1.02f, 0f), highlights = new Vector4(1.02f, 1f, .97f, 0f),
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = new Color(1f, .95f, .85f),
                vignette = vignette, vignetteSmoothness = .45f,
            });
            grade.Weight = 0f;
            zone = ZoneLight.Add("Flag drill yard");
            Look();
            GameSettings.Changed -= UpdateTier;
            GameSettings.Changed += UpdateTier;
            UpdateTier();
            built = true;
            Debug.Log("[깃발 연무뜰 조명] 장면의 해 · 하늘빛 · 엷은 푸른 안개 · 색 보정" + twinNote + " — 카메라가 연무뜰 가까이일 때만(24 m)");
        }

        // ------------------------------------------------------------------ the swap

        string SwapMaterials()
        {
            var shader = YardShader;
            ShaderReady = shader != null && shader.isSupported;
            if (!ShaderReady)
            {
                Debug.LogWarning("[깃발 연무뜰 조명] 연무뜰 셰이더를 쓸 수 없어 URP 재질 그대로 둡니다: " + ShaderPath);
                return " · 연무뜰 셰이더 없음";
            }
            int kept = 0;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (!Twins.TryGetValue(m, out var twin)) Twins[m] = twin = Twin(m, shader);
                    if (twin == null) { kept++; continue; }
                    mats[i] = twin;
                    changed = true;
                }
                if (!changed) continue;
                r.sharedMaterials = mats;
                TwinnedRenderers++;
            }
            int fields = SwapFields(shader);
            int made = 0;
            foreach (var t in Twins.Values) if (t != null) made++;
            return " · 연무뜰 셰이더: 재질 " + made + "개 · 렌더러 " + TwinnedRenderers + "개(그대로 둔 칸 " + kept + "개) · 장치가 쥔 재질 " + fields + "개";
        }

        // The devices that set a renderer's material themselves every frame (the halyards' rope and flags turning to their
        // warning colour and back, the sabre arches' blades steel or gold, the haulers' rope) hold the originals in their own
        // fields and would put the URP look back on the next frame: their Material and Material[] fields are pointed at the
        // twins too. Instance fields of the yard's own components only - never a static cache (it outlives the round, and
        // the twins die with it) - and an array is replaced by a new one, never changed in place (it may be shared).
        int SwapFields(Shader shader)
        {
            const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            int n = 0;
            foreach (var b in GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (b == null || b == this || b.GetType().Namespace != typeof(FlagDrillYardLighting).Namespace) continue;
                for (var type = b.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                    foreach (var f in type.GetFields(Own))
                    {
                        if (f.FieldType == typeof(Material))
                        {
                            var twin = TwinOf(f.GetValue(b) as Material, shader);
                            if (twin == null) continue;
                            f.SetValue(b, twin);
                            n++;
                        }
                        else if (f.FieldType == typeof(Material[]) && f.GetValue(b) is Material[] list)
                        {
                            Material[] copy = null;
                            for (int i = 0; i < list.Length; i++)
                            {
                                var twin = TwinOf(list[i], shader);
                                if (twin == null) continue;
                                copy = copy ?? (Material[])list.Clone();
                                copy[i] = twin;
                                n++;
                            }
                            if (copy != null) f.SetValue(b, copy);
                        }
                    }
            }
            return n;
        }

        Material TwinOf(Material m, Shader shader)
        {
            if (m == null) return null;
            if (!Twins.TryGetValue(m, out var twin)) Twins[m] = twin = Twin(m, shader);
            return twin;
        }

        // The material's twin on the yard's shader, or null to keep it (see-through, cut-out, any other shader).
        public static Material Twin(Material m, Shader shader)
        {
            if (m == null || m.shader == null || shader == null) return null;
            string name = m.shader.name;
            if (name == "Universal Render Pipeline/Lit")
            {
                if (Get(m, "_Surface", 0f) > .5f || Get(m, "_AlphaClip", 0f) > .5f || Get(m, "_WorkflowMode", 1f) < .5f) return null;
                var t = new Material(shader) { name = m.name + " (yard light)", hideFlags = HideFlags.DontSave };
                CopyTexture(m, "_BaseMap", t, "_BaseMap", true);
                if (m.HasProperty("_BaseColor")) t.SetColor("_BaseColor", m.GetColor("_BaseColor"));
                if (m.IsKeywordEnabled("_NORMALMAP") && m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null)
                {
                    t.SetTexture("_BumpMap", m.GetTexture("_BumpMap"));
                    t.SetFloat("_BumpScale", Get(m, "_BumpScale", 1f));
                }
                bool metalMap = m.IsKeywordEnabled("_METALLICSPECGLOSSMAP") && m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null;
                if (metalMap) t.SetTexture("_MetallicGlossMap", m.GetTexture("_MetallicGlossMap"));
                t.SetFloat("_UseMetalMap", metalMap ? 1f : 0f);
                t.SetFloat("_Metallic", Get(m, "_Metallic", 0f));
                t.SetFloat("_Smoothness", Get(m, "_Smoothness", .5f));
                if (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor"))
                {
                    t.SetColor("_EmissionColor", m.GetColor("_EmissionColor"));
                    if (m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap") != null) t.SetTexture("_EmissionMap", m.GetTexture("_EmissionMap"));
                }
                else t.SetColor("_EmissionColor", Color.black);
                t.SetFloat("_Cull", Get(m, "_Cull", 2f));
                Keep(m, t);
                return t;
            }
            if (name == "ChessFight/WorldTiled")
            {
                var t = new Material(shader) { name = m.name + " (yard light)", hideFlags = HideFlags.DontSave };
                t.EnableKeyword("_FDY_WORLD");
                CopyTexture(m, "_BaseMap", t, "_BaseMap", false);
                CopyTexture(m, "_NormalMap", t, "_BumpMap", false);
                CopyTexture(m, "_TopMap", t, "_TopMap", false);
                CopyTexture(m, "_TopNormalMap", t, "_TopNormalMap", false);
                if (m.HasProperty("_Tint")) t.SetColor("_BaseColor", m.GetColor("_Tint"));
                t.SetFloat("_BumpScale", Get(m, "_NormalStrength", 1f));
                t.SetFloat("_Smoothness", Get(m, "_Glossiness", .15f));
                t.SetFloat("_Metallic", Get(m, "_Metallic", 0f));
                foreach (var p in new[] { "_HeightAO", "_Parallax", "_RowShift", "_Patches", "_UseTop" }) t.SetFloat(p, Get(m, p, 0f));
                if (m.HasProperty("_TileSize")) t.SetVector("_TileSize", m.GetVector("_TileSize"));
                if (m.HasProperty("_TopTileSize")) t.SetVector("_TopTileSize", m.GetVector("_TopTileSize"));
                t.SetFloat("_UseMetalMap", 0f);
                t.SetColor("_EmissionColor", Color.black);
                t.SetFloat("_Cull", 2f);
                Keep(m, t);
                return t;
            }
            return null;
        }

        static float Get(Material m, string property, float otherwise) => m.HasProperty(property) ? m.GetFloat(property) : otherwise;

        static void CopyTexture(Material from, string fromName, Material to, string toName, bool withScale)
        {
            if (!from.HasProperty(fromName)) return;
            var tex = from.GetTexture(fromName);
            if (tex != null) to.SetTexture(toName, tex);
            if (withScale)
            {
                to.SetTextureScale(toName, from.GetTextureScale(fromName));
                to.SetTextureOffset(toName, from.GetTextureOffset(fromName));
            }
        }

        // The draw order and the instancing of the one it stands for.
        static void Keep(Material from, Material to)
        {
            if (from.renderQueue < 2450) to.renderQueue = from.renderQueue;   // opaque only (a cut-out never comes here)
            to.enableInstancing = from.enableInstancing;
        }

        // ------------------------------------------------------------------ quality

        // 0 low (the "Mobile" quality level or the 낮음 preset), 1 medium, 2 high; a custom preset by its shadow step
        // (YardAtmosphere's rule).
        static int SettingsTier()
        {
            int q = QualitySettings.GetQualityLevel();
            var names = QualitySettings.names;
            if (q >= 0 && q < names.Length && names[q].Contains("Mobile")) return 0;
            int preset = GameSettings.Preset;
            if (preset <= 2) return Mathf.Max(0, preset);
            int shadow = GameSettings.Shadow;
            return shadow >= 3 ? 2 : shadow >= 2 ? 1 : 0;
        }

        void UpdateTier() => tier = SettingsTier();

        // ------------------------------------------------------------------ every frame

        void Look()
        {
            zone.KeepSun = true;      // JY-gfx: the scene's own sun, its way, colour and strength
            zone.TurnSun = false;
            zone.SunScale = sunScale;
            zone.SoftShadows = softShadows;
            zone.AmbientScale = sky;
            zone.AmbientNeutral = stoneBounce;
            zone.AmbientTint = stoneTint;
            zone.Fog = haze;
            zone.FogColor = hazeColor;
            zone.FogStart = hazeStart;
            zone.FogEnd = hazeEnd;
        }

        void LateUpdate()
        {
            if (!built || zone == null) return;
            Look();
            float w = zone.Ease(SectionCourtLight.Inside(frame, Area, BlendMetres));
            grade.Weight = w;
            // The deck drifts with the flags' wind whatever the weight (so it is where it should be when the yard comes in).
            var wind = FlagDrillYardWind.Direction;
            var level = new Vector2(wind.x, wind.z);
            if (level.sqrMagnitude > 1e-6f) drift += level.normalized * (cloudSpeed * Mathf.Clamp01(FlagDrillYardWind.Strength) * Time.deltaTime);
            Globals(w);
        }

        // The yard shader's globals (each one's meaning is written beside it in FDY_YardLit.shader).
        void Globals(float w)
        {
            bool full = tier != 0;
            var ground = floorAlbedo.linear;
            float floorY = frame != null ? frame.position.y : transform.position.y;
            Shader.SetGlobalVector(LightId, new Vector4(w, wrap, floorBounce, 0f));
            Shader.SetGlobalVector(GroundId, new Vector4(ground.r, ground.g, ground.b, floorY));
            Shader.SetGlobalVector(CloudId, new Vector4(cloudHeight, 1f / Mathf.Max(1f, cloudSize), cloudCover, clouds && full ? cloudDark : 0f));
            Shader.SetGlobalVector(WindId, new Vector4(drift.x, drift.y, cloudSoft, 0f));
            Shader.SetGlobalVector(HazeId, new Vector4(hazeDensity, hazeFalloff, hazeSunG, heightHaze && full ? 1f : 0f));
            var skyColour = hazeSky.linear;
            var glow = hazeSunGlow.linear * hazeSunStrength;
            Shader.SetGlobalVector(HazeSkyId, new Vector4(skyColour.r, skyColour.g, skyColour.b, 0f));
            Shader.SetGlobalVector(HazeSunId, new Vector4(glow.r, glow.g, glow.b, 0f));
        }

        void OnEnable()
        {
            if (!built) return;
            GameSettings.Changed -= UpdateTier;
            GameSettings.Changed += UpdateTier;
            UpdateTier();
        }

        void OnDisable()
        {
            GameSettings.Changed -= UpdateTier;
            if (grade != null) grade.Weight = 0f;
            if (zone != null) zone.Weight = 0f;
            if (built) Globals(0f);
        }

        void OnDestroy()
        {
            GameSettings.Changed -= UpdateTier;
            zone?.Remove();
            Shader.SetGlobalVector(LightId, Vector4.zero);
            foreach (var t in Twins.Values) if (t != null) Destroy(t);
        }
    }
}
