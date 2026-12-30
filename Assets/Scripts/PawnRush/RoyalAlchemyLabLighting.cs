using System;
using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using B = ChessFight.PawnRush.RoyalAlchemyLabBuilder;

namespace ChessFight.PawnRush
{
    // The royal alchemy lab's own light (R1122, 2026-12-30; the user: "연금술실 전용 조명 세팅해"), after concept C "lead into gold": a
    // dark stone ring open to the sky, lit by what is being made in it - white-hot silver in the west, gold in the east,
    // emerald in the north, the receiving flask and the way out the brightest and warmest of all.
    //   sun        the scene's own (KeepSun: one time of day on every map), over the wall's rim only: a picture of the hall seen
    //              along its way (Light/AlchemySunMask.shader) hung on it as its cookie. The ring is 80 m across and a shadow is
    //              drawn only 40 m far: before, the sun shone through the wall past that, along a line that went with the camera
    //   sky light  the scene's sky, brighter, most of its blue turned to the stone's grey
    //   lamps      point lights without shadows where the lab glows (Lamps): the two athanors, the neck over the top deck, the flask,
    //              the exit, the quarters' walls. The models have the floor's light from AlchemyZone.hlsl; these reach the pawns too.
    //              They breathe with the melt (AlchemyBreath's 6.4 s of the device clock); the smallest are left out with low graphics
    //   air        the sun's slant in the smoke, thin (Light/AlchemyAir.shader); not with low graphics
    //   grade      ZoneGrade over the game's; never darker than the plain light it had ("너무 어두워졌어")
    // One weight, the camera's place against the hall (ZoneLight), fades all of it in and out. Pictures only: no collider, rule,
    // clock or network change, and nothing flashes or turns red, so no lamp can pass for a device's signal.
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Action<RoyalAlchemyLabDressing> OwnLighting = d =>
        {
            if (RoyalAlchemyLabLighting.Enabled) d.gameObject.AddComponent<RoyalAlchemyLabLighting>().Set(d.Frame);
        };
    }

    public sealed class RoyalAlchemyLabLighting : MonoBehaviour, IAlchemyPicture
    {
        public static bool Enabled = true;
        /// <summary>The editor's pictures hold the weight (0 - 1); below 0 the camera's place decides.</summary>
        public static float Hold = -1f;
        /// <summary>... and the settings' light step (0 low - 2 high); below 0 the player's own.</summary>
        public static int HoldTier = -1;

        [Header("Sky light (the scene's sky)")]
        [Range(0f, 4f)] public float sky = 1.9f;
        [Range(0f, 1f)] public float bounce = .7f;
        public Color bounceTint = new Color(1f, .97f, .95f);

        [Header("Sun over the wall (Refresh after a change)")]
        [Range(0f, 1.5f)] public float sun = .8f;
        public float rimSoft = .45f, postSoft = .22f;

        [Header("Lamps, and the floor's own light on the models")]
        [Range(0f, 3f)] public float lamps = 1f;
        [Range(0f, 3f)] public float quarters = 1.2f;

        [Header("Air")]
        public float airThick = .0006f;
        public Color airColour = new Color(1f, .93f, .80f);

        [Header("Grade (more or less than the game's own; Refresh after a change)")]
        public float exposure = .1f;
        public float contrast = -4f, saturation = 2f, temperature = 3f, tint = 0f;
        public Vector4 shadowTone = new Vector4(.98f, .99f, 1.04f, .01f), highlightTone = new Vector4(1.03f, 1f, .96f, 0f);
        public float bloomThreshold = 1.1f, bloomIntensity = .4f, bloomScatter = .68f;

        const string MapKey = "2-7_RoyalAlchemyLab", Folder = "RoyalAlchemyLab/Light/";
        const float BlendMetres = 12f;
        const double Breath = 6.4;                       // s, the melt's (AlchemyBreath)
        const int Size = 2048;
        static readonly Bounds Area = new Bounds(new Vector3(B.HallC.x, (B.Cellar + B.Ceiling) * .5f, B.HallC.y), new Vector3(2f * B.HallR, B.Ceiling - B.Cellar, 2f * B.HallR));

        struct Lamp
        {
            public Vector3 at;
            public Color colour;
            public float power, reach;                   // on a surface that faces it 1 m away; m
            public bool small;                           // not with low graphics
        }

        static readonly Color Silver = new Color(.80f, .90f, 1f), Gold = new Color(1f, .66f, .28f), Green = new Color(.30f, 1f, .62f), Dawn = new Color(1f, .82f, .55f);

        // The frame's metres. One inside a flue, the neck or the flask lights what stands round it and never the thing itself.
        // The walls' own hang 6 m or more off the wall (nearer, it got a hot spot), the green ones under the decks: a steam
        // circle's rim tells its state by its colour (iron, gold), so nothing may tint it from above.
        static readonly Lamp[] Lamps =
        {
            new Lamp { at = new Vector3(B.WestT.x, B.L1 + 6.2f, B.WestT.y), colour = Silver, power = 75f, reach = 26f },
            new Lamp { at = new Vector3(B.EastT.x, B.L3 + 6.2f, B.EastT.y), colour = Dawn, power = 40f, reach = 26f },
            new Lamp { at = new Vector3(B.StillC.x, B.L4 + 4.2f, B.StillC.y), colour = Dawn, power = 36f, reach = 20f },
            new Lamp { at = B.FlaskC + new Vector3(0f, 1.5f, 0f), colour = Gold, power = 75f, reach = 24f },
            new Lamp { at = new Vector3(0f, B.L4 + 4.6f, B.ExitZ - 1.6f), colour = Dawn, power = 34f, reach = 20f },
            new Lamp { at = new Vector3(0f, 5.4f, 1.2f), colour = Silver, power = 12f, reach = 14f },
            new Lamp { at = new Vector3(-26f, 9f, 27f), colour = Silver, power = 60f, reach = 24f, small = true },
            new Lamp { at = new Vector3(26f, 9f, 27f), colour = Gold, power = 60f, reach = 24f, small = true },
            new Lamp { at = new Vector3(-20f, .5f, 66f), colour = Green, power = 60f, reach = 24f, small = true },
            new Lamp { at = new Vector3(20f, .5f, 66f), colour = Green, power = 60f, reach = 24f, small = true },
        };

        // What stands in the sun: x, z, radius, foot, top (the grey box's own cylinders).
        static readonly (Vector2 at, float radius, float foot, float top)[] Posts =
        {
            (B.StillC, B.CauldronR, B.Cellar, 1.6f),
            (B.StillC, B.NeckR, B.Cellar, B.HeadTop),
            (B.StillC, B.HeadR, B.NeckTop, B.HeadTop),
            (B.WestT, B.TowerR, B.Cellar, B.L1),
            (B.WestT, B.FlueR, B.Cellar, B.L1 + B.FlueH),
            (B.EastT, B.TowerR, B.Cellar, B.L3),
            (B.EastT, B.FlueR, B.Cellar, B.L3 + B.FlueH),
            (B.TankC, B.TankR, B.Cellar, B.L4),
        };

        static RoyalAlchemyLabLighting holder;           // whose picture hangs on the sun

        readonly List<Light> made = new List<Light>();
        Transform frame, rig;
        ZoneLight zone;
        ZoneGrade grade;
        Material painter, airMaterial;
        MeshRenderer air;
        RenderTexture mask, fade;
        int tier;
        float breath = 1f;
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
        public IReadOnlyList<Light> Made => made;
        public bool OnTheSun => held != null && mask != null && held.cookie != null;

        /// <summary>The hall lights itself: course 2's plain interior steps aside.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OwnMap()
        {
            holder = null;
            if (!Enabled || !RoyalAlchemyLabDressing.Enabled || GfxMapLights.Has(MapKey)) return;
            var look = GfxMapLights.Course2Default.Look.Copy("Royal alchemy lab");
            look.ShaftIntensity = 0f;
            GfxMapLights.Maps.Add(new GfxMapLights.Map
            {
                Key = MapKey, OwnLook = true, OwnGrade = false,
                Concept = "the royal alchemy lab's own light (RoyalAlchemyLabLighting): the scene's sun over the ring wall, lamps of silver, gold and emerald where the lab glows",
                Look = look,
                Rig = new GfxMapLights.Rig { Lid = false, ClearGlass = false, LampIntensity = 0f, GoalIntensity = 0f },
            });
        }

        public void Set(Transform hall) => frame = hall;

        IEnumerator Start()
        {
            yield return null;
            var paint = Resources.Load<Shader>(Folder + "AlchemySunMask");
            if (paint == null || !paint.isSupported) Debug.LogWarning("[왕실 연금술실 조명] 벽 그림자 셰이더를 쓸 수 없어 해가 그대로 듭니다.");
            else painter = new Material(paint) { name = "AL sun mask", hideFlags = HideFlags.DontSave };
            rig = new GameObject("AL hall light").transform;
            rig.SetParent(frame, false);
            foreach (var l in Lamps) made.Add(Hung(l));
            Air();
            Refresh();
            zone = ZoneLight.Add("Royal alchemy lab");
            Look();
            GameSettings.Changed -= UpdateTier;
            GameSettings.Changed += UpdateTier;
            UpdateTier();
            Built = true;
            Debug.Log("[왕실 연금술실 조명] 벽 너머로 드는 해" + (painter != null ? "" : " 없음") + ", 은 · 금 · 에메랄드 등 " + made.Count + "개, 연기 속 햇살" + (air != null ? "(낮음 품질은 끔)" : " 없음"));
        }

        Light Hung(Lamp l)
        {
            var light = new GameObject("AL lamp").AddComponent<Light>();
            light.transform.SetParent(rig, false);
            light.transform.localPosition = l.at;
            light.type = LightType.Point;
            light.color = l.colour;
            light.range = l.reach;
            light.shadows = LightShadows.None;
            light.bounceIntensity = 0f;
            light.enabled = false;
            ZoneLight.Own(light);
            return light;
        }

        /// <summary>The grade and the sun's picture made again from the numbers above (for trying others while playing).</summary>
        public void Refresh()
        {
            float w = grade != null ? grade.Weight : 0f;
            if (grade != null) Destroy(grade.gameObject);
            var host = new GameObject("AL hall grade");
            host.transform.SetParent(rig, false);
            grade = ZoneGrade.Add(host, "AL hall grade", Grade());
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
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = new Color(1f, .97f, .92f),
                vignette = 0f, vignetteSmoothness = .4f,
            };
        }

        void Look()
        {
            zone.KeepSun = true;
            zone.TurnSun = false;
            zone.SunScale = sun;
            zone.SoftShadows = true;
            zone.Roof = .5f;                             // open above, but most of it in the wall's shade
            zone.AmbientScale = sky;
            zone.AmbientNeutral = bounce;
            zone.AmbientTint = bounceTint;
        }

        void Air()
        {
            var shader = Resources.Load<Shader>(Folder + "AlchemyAir");
            if (shader == null || !shader.isSupported || painter == null) return;
            airMaterial = new Material(shader) { name = "AL hall air", hideFlags = HideFlags.DontSave };
            var box = new GameObject("AL hall air", typeof(MeshFilter), typeof(MeshRenderer));
            box.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            box.transform.SetParent(rig, false);
            box.transform.localPosition = Area.center;
            box.transform.localScale = Area.size;
            air = box.GetComponent<MeshRenderer>();
            air.sharedMaterial = airMaterial;
            air.shadowCastingMode = ShadowCastingMode.Off;
            air.receiveShadows = false;
            air.lightProbeUsage = LightProbeUsage.Off;
            air.reflectionProbeUsage = ReflectionProbeUsage.Off;
            air.enabled = false;
        }

        // ------------------------------------------------------------------ the sun's picture

        static RenderTexture Picture(string name, int side)
        {
            var t = new RenderTexture(side, side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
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
            if (mask == null) mask = Picture("AL sun over the wall", Size);
            float r = B.HallR + B.HallWall;
            Vector2 min = Vector2.one * float.MaxValue, max = -min;
            for (int i = 0; i < 8; i++)
            {
                Vector2 at = light.transform.InverseTransformPoint(frame.TransformPoint(new Vector3(
                    B.HallC.x + ((i & 1) == 0 ? -r : r), (i & 2) == 0 ? B.Cellar - 1f : B.Ceiling + 1f, B.HallC.y + ((i & 4) == 0 ? -r : r))));
                min = Vector2.Min(min, at);
                max = Vector2.Max(max, at);
            }
            size = max - min + Vector2.one * 2f;         // a metre of plain sun round it: past the picture its rim goes on
            offset = (min + max) * .5f;
            Vector3 Local(Vector3 way) => frame.InverseTransformVector(light.transform.TransformVector(way));
            painter.SetVector("_At", frame.InverseTransformPoint(light.transform.TransformPoint(offset)));
            painter.SetVector("_Right", Local(Vector3.right * (size.x * .5f)));
            painter.SetVector("_Up", Local(Vector3.up * (size.y * .5f)));
            painter.SetVector("_Way", Local(Vector3.forward).normalized);
            painter.SetVector("_Hall", new Vector4(B.HallC.x, B.HallC.y, B.HallR, B.Ceiling));
            painter.SetVector("_Look", new Vector4(rimSoft, postSoft, B.HallWall, Posts.Length));
            var posts = new Vector4[8];
            var ends = new Vector4[8];
            for (int i = 0; i < Posts.Length; i++)
            {
                posts[i] = new Vector4(Posts[i].at.x, Posts[i].at.y, Posts[i].radius, 0f);
                ends[i] = new Vector4(Posts[i].foot, Posts[i].top, 0f, 0f);
            }
            painter.SetVectorArray("_Posts", posts);
            painter.SetVectorArray("_Ends", ends);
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
            RenderTexture.active = before;               // (its small sizes are made as it is let go)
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
                if (fade == null) fade = Picture("AL sun fading in", Size / 2);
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
            Let(ref fade);
            Let(ref mask);
            laid = false;
        }

        // ------------------------------------------------------------------ every frame

        // 0 low, 1 medium, 2 high (the settings' own line for lights).
        void UpdateTier() => tier = HoldTier >= 0 ? HoldTier : GameSettings.LightTier;

        public void PosePicture(double time)
        {
            breath = 1f + .07f * Mathf.Sin((float)(RoyalAlchemyLabTimes.Mod(time, Breath) / Breath) * 2f * Mathf.PI);
            if (Built) Glow(Weight);
        }

        void Glow(float w)
        {
            for (int i = 0; i < made.Count; i++)
            {
                bool on = w > .01f && lamps > 0f && (tier > 0 || !Lamps[i].small);
                if (made[i].enabled != on) made[i].enabled = on;
                if (on) made[i].intensity = Lamps[i].power * lamps * breath * w;
            }
            // what the small lamps gave the walls the floor's light gives then
            AlchemyQuarters.Strength = Mathf.Lerp(1f, quarters * (tier > 0 ? 1f : 1.2f), w);
        }

        void LateUpdate()
        {
            if (!Built || zone == null) return;
            if (HoldTier >= 0) tier = HoldTier;
            Look();
            float w;
            if (Hold >= 0f) zone.Weight = w = Mathf.Clamp01(Hold);
            else w = zone.Ease(ZoneLight.Inside(frame, Area, BlendMetres));
            grade.Weight = w;
            Hang(w);
            PosePicture(ObstacleClock.Now);
            if (air == null) return;
            bool slant = tier > 0 && w > .01f && holder == this;
            if (air.enabled != slant) air.enabled = slant;
            if (!slant) return;
            // the picture's axes in the world
            var toSun = held != null ? held.transform.worldToLocalMatrix : Matrix4x4.identity;
            Vector4 u = toSun.GetRow(0) / size.x, v = toSun.GetRow(1) / size.y;
            u.w += .5f - offset.x / size.x;
            v.w += .5f - offset.y / size.y;
            airMaterial.SetTexture("_Sun", mask);
            airMaterial.SetVector("_SunU", u);
            airMaterial.SetVector("_SunV", v);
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
            foreach (var l in made) if (l != null) l.enabled = false;
            AlchemyQuarters.Strength = 1f;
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
