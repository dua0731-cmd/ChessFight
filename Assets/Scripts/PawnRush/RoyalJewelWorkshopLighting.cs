using System;
using System.Collections;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.PawnRush
{
    // The royal jewel workshop's own light (R1123, 2026-12-25; the user: "세공실 전용 조명 넣어줘"), after concept A and JWX_01 - 04:
    // a bright midday sun through the glass roof and the east windows, its gold lattice laid in light on the ivory walls and
    // the marble, the shade pale and warm, everything clean and precious.
    //   sun        the scene's own (KeepSun: one time of day on every map), let in only where the glass is: a picture of the
    //              roof's and windows' lattice seen along its way (Light/JewelSunMask.shader) hung on it as its cookie. The
    //              hall is 64 x 137 m and a shadow is drawn only 40 m far: before this the lid shut the near part to the sun
    //              and all past 40 m stood in full sun, a round edge that went along with the camera
    //   sky light  the scene's sky, brighter and turned to the ivory walls' bounce
    //   air        the beams in it, thin (Light/JewelAir.shader); not with low graphics
    //   grade      ZoneGrade over the game's; never darker than the game's own ("너무 어두워졌어"), the bloom's threshold over
    //              the sunlit marble ("눈뽕")
    // One weight, the camera's place against the hall (ZoneLight), fades all of it in and out. Pictures only: no collider,
    // rule, clock or network change, and no glow that could pass for a signal.
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> OwnLighting = d =>
        {
            if (RoyalJewelWorkshopLighting.Enabled) d.gameObject.AddComponent<RoyalJewelWorkshopLighting>().Set(d.Frame);
        };
    }

    public sealed class RoyalJewelWorkshopLighting : MonoBehaviour
    {
        public static bool Enabled = true;
        /// <summary>The editor's pictures hold the weight (0 - 1); below 0 the camera's place decides.</summary>
        public static float Hold = -1f;

        [Header("Sky light (the scene's sky)")]
        [Range(0f, 3f)] public float sky = 2.15f;
        [Range(0f, 1f)] public float bounce = .85f;
        public Color bounceTint = new Color(1f, 1.03f, .9f);

        [Header("Sun through the glass (Refresh after a change)")]
        [Range(0f, 1.5f)] public float sun = 1f;
        public float softness = .15f, bend = .06f;
        [Range(0f, 1f)] public float spectra = .55f;
        public Color glass = new Color(.94f, 1f, .9f);      // the stone is a little pink: the light through the glass makes it ivory

        [Header("Air")]
        public float airThick = .0016f;
        public Color airColour = new Color(1f, .96f, .88f);

        [Header("Haze")]
        public Color hazeColour = new Color(.95f, .92f, .88f);
        public float hazeStart = 60f, hazeEnd = 900f;

        [Header("Grade (more or less than the game's own; Refresh after a change)")]
        public float exposure = .15f;
        public float contrast = -10f, saturation = -4f, temperature = 3f, tint = 0f;
        public Vector4 shadowTone = new Vector4(1f, .99f, 1.01f, .02f), highlightTone = new Vector4(1f, 1f, 1f, 0f);
        public float bloomThreshold = 1.2f, bloomIntensity = .3f, bloomScatter = .65f;

        const string MapKey = "2-8_RoyalJewelWorkshop", Folder = "RoyalJewelWorkshopFx/Light/";
        const float BlendMetres = 10f;
        const int Width = 3072, Height = 1536;
        static readonly Bounds Area = new Bounds(new Vector3(0f, (B.Ceiling - 9f) * .5f, B.HallZ1 * .5f), new Vector3(B.HallX1 - B.HallX0, B.Ceiling + 9f, B.HallZ1));
        static readonly int SunTexId = Shader.PropertyToID("_JWSunTex"), SunMatrixId = Shader.PropertyToID("_JWSunMatrix"), SunOnId = Shader.PropertyToID("_JWSunOn");

        static RoyalJewelWorkshopLighting holder;       // whose picture hangs on the sun

        Transform frame, rig;
        ZoneLight zone;
        ZoneGrade grade;
        Material painter, airMaterial;
        MeshRenderer air;
        RenderTexture mask, fade;
        int tier;
        // the picture: laid for this way of the sun and this stand of the hall
        Quaternion laidSun;
        Matrix4x4 laidHall;
        bool laid;
        Vector2 size, offset;
        // the sun as it was
        Light held;
        Texture heldCookie;
        Vector2 heldSize, heldOffset;

        public bool Built { get; private set; }
        public float Weight => zone != null ? zone.Weight : 0f;
        public RenderTexture Mask => mask;
        public bool OnTheSun => held != null && held.cookie != null;

        /// <summary>The hall lights itself: course 2's plain interior (its look, its lid against the sun) steps aside.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OwnMap()
        {
            Shader.SetGlobalFloat(SunOnId, 0f);
            holder = null;
            if (!Enabled) return;
            foreach (var m in GfxMapLights.Maps) if (m.Key == MapKey) return;
            var look = GfxMapLights.Course2Default.Look.Copy("Royal jewel workshop");
            look.ShaftIntensity = 0f;
            GfxMapLights.Maps.Add(new GfxMapLights.Map
            {
                Key = MapKey, OwnLook = true, OwnGrade = false,
                Concept = "the royal jewel workshop's own light (RoyalJewelWorkshopLighting): the scene's sun through the glass roof's and the windows' lattice, an ivory bounce",
                Look = look,
                Rig = new GfxMapLights.Rig { Lid = false },
            });
        }

        public void Set(Transform hall) => frame = hall;

        IEnumerator Start()
        {
            var dressing = GetComponent<RoyalJewelWorkshopDressing>();
            float until = Time.realtimeSinceStartup + 8f;
            while (dressing != null && !dressing.ZFixDone && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            var paint = Resources.Load<Shader>(Folder + "JewelSunMask");
            if (paint == null || !paint.isSupported) Debug.LogWarning("[왕실 세공실 조명] 창살 햇빛 셰이더를 쓸 수 없어 해가 그대로 듭니다.");
            else painter = new Material(paint) { name = "JW sun mask", hideFlags = HideFlags.DontSave };
            rig = new GameObject("JW hall light").transform;
            rig.SetParent(frame, false);
            Air();
            Refresh();
            zone = ZoneLight.Add("Royal jewel workshop");
            Look();
            GameSettings.Changed -= UpdateTier;
            GameSettings.Changed += UpdateTier;
            UpdateTier();
            Built = true;
            Debug.Log("[왕실 세공실 조명] 유리 지붕 · 동쪽 창 창살 햇빛" + (painter != null ? "" : " 없음") + " · 상아빛 반사광 · 공기 속 빛줄기" + (air != null ? "(낮음 품질은 끔)" : " 없음"));
        }

        /// <summary>The grade and the sun's picture made again from the numbers above (for trying others while playing).</summary>
        public void Refresh()
        {
            float w = grade != null ? grade.Weight : 0f;
            if (grade != null) Destroy(grade.gameObject);
            var host = new GameObject("JW hall grade");
            host.transform.SetParent(rig, false);
            grade = ZoneGrade.Add(host, "JW hall grade", Grade());
            grade.Weight = w;
            laid = false;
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
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = new Color(1f, .98f, .94f),
                vignette = 0f, vignetteSmoothness = .4f,
            };
        }

        void Look()
        {
            zone.KeepSun = true;
            zone.TurnSun = false;
            zone.SunScale = sun;
            zone.SoftShadows = true;
            zone.AmbientScale = sky;
            zone.AmbientNeutral = bounce;
            zone.AmbientTint = bounceTint;
            zone.Fog = true;
            zone.FogColor = hazeColour;
            zone.FogStart = hazeStart;
            zone.FogEnd = hazeEnd;
        }

        void Air()
        {
            var shader = Resources.Load<Shader>(Folder + "JewelAir");
            if (shader == null || !shader.isSupported || painter == null) return;
            airMaterial = new Material(shader) { name = "JW hall air", hideFlags = HideFlags.DontSave };
            // (not CreatePrimitive: its collider would stand in the whole hall till the frame's end)
            var box = new GameObject("JW hall air", typeof(MeshFilter), typeof(MeshRenderer));
            box.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            box.transform.SetParent(rig, false);
            box.transform.localPosition = new Vector3(0f, (B.VatFloor + B.Ceiling) * .5f, B.HallZ1 * .5f);
            box.transform.localScale = new Vector3(B.HallX1 - B.HallX0 - .1f, B.Ceiling - B.VatFloor, B.HallZ1 - .1f);
            air = box.GetComponent<MeshRenderer>();
            air.sharedMaterial = airMaterial;
            air.shadowCastingMode = ShadowCastingMode.Off;
            air.receiveShadows = false;
            air.lightProbeUsage = LightProbeUsage.Off;
            air.reflectionProbeUsage = ReflectionProbeUsage.Off;
            air.enabled = false;
        }

        // ------------------------------------------------------------------ the sun's picture

        static RenderTexture Picture(string name, int width, int height)
        {
            var t = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = name, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 4, hideFlags = HideFlags.DontSave,
            };
            t.Create();
            return t;
        }

        static void Let(ref RenderTexture t)
        {
            if (t == null) return;
            t.Release();
            Destroy(t);
            t = null;
        }

        // The hall's box seen along the sun: how big the picture is and where its middle lies, then every ray of it drawn.
        void Lay(Light light)
        {
            var turn = light.transform.rotation;
            var hall = frame.localToWorldMatrix;
            if (laid && mask != null && mask.IsCreated() && Quaternion.Angle(turn, laidSun) < .02f && hall == laidHall) return;
            if (mask == null) mask = Picture("JW sun through the glass", Width, Height);
            Vector3 lo = new Vector3(B.HallX0 - B.Wall, B.VatFloor - 6f, -B.Wall), hi = new Vector3(B.HallX1 + B.Wall, B.Ceiling + 1f, B.HallZ1 + B.Wall);
            Vector2 min = Vector2.one * float.MaxValue, max = -min;
            var toSun = light.transform.worldToLocalMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector2 at = toSun.MultiplyPoint3x4(frame.TransformPoint(new Vector3((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z)));
                min = Vector2.Min(min, at);
                max = Vector2.Max(max, at);
            }
            size = max - min + Vector2.one * 2f;             // a metre of plain sun round it: past the picture its rim goes on
            offset = (min + max) * .5f;
            Vector3 Local(Vector3 way) => frame.InverseTransformVector(light.transform.TransformVector(way));
            painter.SetVector("_At", frame.InverseTransformPoint(light.transform.TransformPoint(offset)));
            painter.SetVector("_Right", Local(Vector3.right * (size.x * .5f)));
            painter.SetVector("_Up", Local(Vector3.up * (size.y * .5f)));
            painter.SetVector("_Way", Local(Vector3.forward).normalized);
            painter.SetVector("_Lo", lo);
            painter.SetVector("_Hi", hi);
            painter.SetVector("_Sky", new Vector4(B.SkyX0, B.SkyX1, B.SkyZ0, B.SkyZ1));
            // (jw_map.py: the skylight's 4 x 8 panes of 3 x 3; sixteen windows, 5.2 m wide, sill 23.75, spring 30.45)
            painter.SetVector("_Panes", new Vector4(4f, 8f, 3f, B.Ceiling + .2f));
            painter.SetVector("_Window", new Vector4(2.6f, 23.75f, 30.45f, 16f));
            painter.SetVector("_Look", new Vector4(softness, bend, spectra, 0f));
            painter.SetVector("_Glass", glass);
            Draw(mask, 0);
            laidSun = turn;
            laidHall = hall;
            laid = true;
        }

        void Draw(RenderTexture into, int pass)
        {
            var before = RenderTexture.active;
            Graphics.SetRenderTarget(into);
            painter.SetPass(pass);
            Graphics.DrawProceduralNow(MeshTopology.Triangles, 3);
            RenderTexture.active = before;                   // (its small sizes are made as it is let go)
        }

        void Hang(float w)
        {
            var light = ZoneLight.Sun != null ? ZoneLight.Sun : RenderSettings.sun;
            bool mine = holder == null || holder == this || holder.Weight < w;
            if (w <= .001f || painter == null || light == null || light.type != LightType.Directional || !mine)
            {
                Unhang();
                return;
            }
            if (holder != null && holder != this) holder.Unhang();
            if (held != null && held != light) Unhang();
            Lay(light);
            RenderTexture seen = mask;
            if (w < .999f)
            {
                if (fade == null) fade = Picture("JW sun fading in", Width / 2, Height / 2);
                painter.SetTexture("_Mask", mask);
                painter.SetFloat("_Weight", w);
                Draw(fade, 1);
                seen = fade;
            }
            else Let(ref fade);
            holder = this;
#if CF_URP
            var data = light.GetUniversalAdditionalLightData();
            if (held == null) { held = light; heldCookie = light.cookie; heldSize = data.lightCookieSize; heldOffset = data.lightCookieOffset; }
            data.lightCookieSize = size;
            data.lightCookieOffset = offset;
            light.cookie = seen;
#endif
            var uv = Matrix4x4.identity;
            uv.m00 = 1f / size.x;
            uv.m11 = 1f / size.y;
            uv.m03 = .5f - offset.x / size.x;
            uv.m13 = .5f - offset.y / size.y;
            Shader.SetGlobalTexture(SunTexId, seen);
            Shader.SetGlobalMatrix(SunMatrixId, uv * light.transform.worldToLocalMatrix);
            Shader.SetGlobalFloat(SunOnId, 1f);
        }

        void Unhang()
        {
            if (held != null)
            {
#if CF_URP
                held.cookie = heldCookie;
                var data = held.GetUniversalAdditionalLightData();
                data.lightCookieSize = heldSize;
                data.lightCookieOffset = heldOffset;
#endif
            }
            held = null;
            heldCookie = null;
            if (holder != this) return;
            holder = null;
            Shader.SetGlobalFloat(SunOnId, 0f);
            Let(ref fade);
            Let(ref mask);
            laid = false;
        }

        // ------------------------------------------------------------------ every frame

        // 0 low (the "Mobile" quality level or the 낮음 preset), 1 medium, 2 high; a custom preset by its shadow step.
        void UpdateTier()
        {
            int q = QualitySettings.GetQualityLevel();
            var names = QualitySettings.names;
            if (q >= 0 && q < names.Length && names[q].Contains("Mobile")) { tier = 0; return; }
            int preset = GameSettings.Preset, shadow = GameSettings.Shadow;
            tier = preset <= 2 ? Mathf.Max(0, preset) : shadow >= 3 ? 2 : shadow >= 2 ? 1 : 0;
        }

        void LateUpdate()
        {
            if (!Built || zone == null) return;
            Look();
            float w;
            if (Hold >= 0f) zone.Weight = w = Mathf.Clamp01(Hold);
            else w = zone.Ease(ZoneLight.Inside(frame, Area, BlendMetres));
            grade.Weight = w;
            Hang(w);
            if (air == null) return;
            bool beams = tier > 0 && w > .01f && holder == this;
            if (air.enabled != beams) air.enabled = beams;
            if (!beams) return;
            airMaterial.SetFloat("_Thick", airThick * w * w);
            airMaterial.SetColor("_Air", airColour);
        }

        void OnEnable()
        {
            if (!Built) return;
            GameSettings.Changed -= UpdateTier;
            GameSettings.Changed += UpdateTier;
            UpdateTier();
        }

        void OnDisable()
        {
            GameSettings.Changed -= UpdateTier;
            if (grade != null) grade.Weight = 0f;
            if (zone != null) zone.Weight = 0f;
            if (air != null) air.enabled = false;
            Unhang();
        }

        void OnDestroy()
        {
            GameSettings.Changed -= UpdateTier;
            Unhang();
            zone?.Remove();
            Let(ref fade);
            Let(ref mask);
            if (painter != null) Destroy(painter);
            if (airMaterial != null) Destroy(airMaterial);
        }
    }
}
