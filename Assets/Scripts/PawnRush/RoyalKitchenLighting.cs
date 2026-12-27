using System;
using System.Collections;
using ChessFight.Game;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalKitchenBuilder;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalKitchenDressing
    {
        // R1097 kitchen light (12-17): the kitchen's own light, once the models hang (after every zone's dressing step).
        static readonly Action<RoyalKitchenDressing> AfterLight = d =>
        {
            if (RoyalKitchenLighting.Enabled && d.GetComponent<RoyalKitchenLighting>() == null) d.gameObject.AddComponent<RoyalKitchenLighting>();
        };
    }

    // R1097 kitchen light (2026-12-17): the royal kitchen's light - "주방 조명" of PLAN.md section 7 - made in code in Play,
    // the portrait gallery's way (PortraitGalleryLighting, G9). The kitchen is concept C, the old vaulted cellar
    // (Docs/PawnRush/ConceptArt/RoyalKitchenConcept/PROMPT_C_old_cellar.md): its light is the hearth's fire, the ash pit's
    // embers and the range's burners, and a little cool daylight from a few small high grated windows; earthy browns, iron
    // greys and warm ochre, cosy-rugged rather than grim. Three parts:
    //   models   every URP Lit material on the hung models (" (model)") gets a twin on ChessFight/Royal Kitchen Lit
    //            (Resources/RoyalKitchenFx/KitchenLit.shader; .Twins.cs), which lights them with the fire as lines of light,
    //            the windows as rows of light, a warm/cool hemisphere and smoke under the vault (the math is in the shader).
    //            The grey box, the warning watch and the FX keep their materials (the dressing compares the grey box's).
    //   fire     each frame the shader's lights follow RoyalKitchenFx's own fire (its breath, the roasts' flares, the pans'
    //            warnings: HearthGlow, PitGlow, PanGlow) in blackbody colour (Tanner Helland's fit; .Fires.cs); the FX's
    //            point lights take the same colour and, for the pawns and the grey box (still URP Lit), the strength and
    //            reach that match the line of fire the models see.
    //   place    ZoneLight "Royal kitchen" (no sun in a cellar; a dim warm bounce for the pawns; a smoky warm haze) and a
    //            ZoneGrade (a little contrast and warmth, the fire blooming, a vignette), eased by where the camera is over
    //            24 m - the neighbouring sections' looks hand over to it as they do to every place (R734, R1052).
    // Course 2's plain bright interior (GfxMapLights.Course2Default) no longer dresses the kitchen: a map of its own with
    // OwnLook is put in GfxMapLights.Maps at start (RegisterMap below) - in code here, not in GfxSections.OwnLight, which is
    // shared (tell JY before main; the gallery's way would be its key in that list).
    [DefaultExecutionOrder(1200)]   // after RoyalKitchenFx (1100): this frame's fire
    public sealed partial class RoyalKitchenLighting : MonoBehaviour
    {
        // Off: the models stay on URP Lit, under course 2's look (set before the kitchen is built).
        public static bool Enabled = true;

        public const string ShaderPath = "RoyalKitchenFx/KitchenLit";   // Resources, so a build keeps it
        public const string ShaderName = "ChessFight/Royal Kitchen Lit";
        const string SectionKey = "2-5_RoyalKitchen";

        [Header("Fire (per metre of fire, linear)")]
        public float hearthPerMetre = 7f;
        public float pitPerMetre = 3f, burnerPerMetre = 1.2f, panScale = 1f;
        [Range(0f, 1f)] public float fireWrap = .35f;
        public float calmKelvin = 1900f, flareKelvin = 2300f, pitKelvin = 1650f, burnerKelvin = 2100f;

        [Header("High windows")]
        public float windowPerMetre = 18f;
        public float windowKelvin = 9000f, windowReach = 70f, windowGlow = 1.6f;
        [Range(0f, 1f)] public float windowWrap = .2f;

        // 12-17, the user in Unity: "주방이 좀 어두워졌어" - darker than course 2's plain interior it had before. These colours
        // go to the shader as .linear, so .26 was .055 of light: with the place's light and grade over it (Run-RoyalKitchen
        // -Shots -rkGame) the room was 8 - 48 of 255 against 28 - 92 before the kitchen light. Now about as bright as before
        // away from the fire, the fire still the brightest and warmest thing.
        [Header("Hemisphere, exposure (colours as picked; the shader takes them linear)")]
        public Color vault = new Color(.62f, .58f, .54f);
        public Color floorBounce = new Color(.78f, .62f, .46f);
        public float exposure = 1.4f, specular = 1f;

        [Header("Smoke under the vault")]
        public Color smoke = new Color(.36f, .29f, .23f);   // a fire-lit warm grey (was .10: near black once linear)
        public float smokeDensity = .01f, smokeScale = 6f, smokeTop = 30f, smokeRay = 140f;

        [Header("The place (ZoneLight, for the pawns and the grey box)")]
        [Range(0f, 1f)] public float sunScale = 0f;
        [Range(0f, 1f)] public float flatSunScale = 1f;   // 12-20: the sun for the pieces' flat look (the upgrade off)
        // 12-20, the user: "gfx on 하면 기물이 엄청 검게 변하는데 이 문제도 고쳐" - the walls and floors are lit by this shader's own
        // fire, windows and hemisphere, the pieces only by URP's light: no sun down here and .85 of the sky's light left them
        // at about half another hall's (GfxShots: white pawn 102, black pawn 39 of 255 in the scullery). Raised so a piece (2.2 gave a white pawn 140 against the grand stair hall's 114; 1.8: 129, black 50 against 39)
        // reads as it does in the other halls; only what is still URP Lit (the pieces, the grey box, lit FX) sees it.
        public float ambientScale = 1.8f;   // was .85: course 2's indoor share (Course2Default.Indoor)
        [Range(0f, 1f)] public float ambientNeutral = .7f;
        public Color ambientTint = new Color(1f, .88f, .74f);
        public bool haze = true;
        public Color hazeColor = new Color(.45f, .37f, .29f);
        public float hazeStart = 70f, hazeEnd = 420f;
        public float pawnHearthScale = 8f, pawnHearthReach = 40f, pawnPitScale = 4f, pawnPitReach = 24f;

        [Header("Grade")]
        public float gradeExposure = .3f;   // EV, in the kitchen only
        [Range(-100f, 100f)] public float contrast = 6f;
        [Range(-100f, 100f)] public float saturation = 6f, temperature = 8f;
        public float bloomThreshold = .95f, bloomIntensity = .7f;
        [Range(0f, 1f)] public float bloomScatter = .65f, vignette = .12f;

        const float BlendMetres = 24f;
        // The kitchen in its own frame ("Kitchen (floor at section y -10)"): wall to wall (x -38 .. 52, z 0 .. 112), from the
        // ash pit's floor (-4) to the vault's top, a metre over.
        static readonly Bounds Area = new Bounds(new Vector3(7f, 5f, 56f), new Vector3(92f, 40f, 114f));

        Transform kitchen, rig;
        RoyalKitchenFx fx;
        ZoneGrade grade;
        ZoneLight zone;
        bool built;

        // ------------------------------------------------------------------ the kitchen's own map (no course look over it)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterMap()
        {
            foreach (var m in GfxMapLights.Maps) if (m.Key == SectionKey) return;
            GfxMapLights.Maps.Add(new GfxMapLights.Map
            {
                Key = SectionKey,
                Concept = "an old vaulted cellar kitchen: the hearth, the ash pit and the burners, a few small high grated windows (RoyalKitchenLighting)",
                // OwnLook: GameCourses adds only this look's shafts (none: no sun reaches a cellar) and no grade
                Look = new GameCourses.Look { Name = "Royal kitchen", ShaftIntensity = 0f },
                // no lid, no lamps of its own: the fire's lights are RoyalKitchenFx's, held at their strength by the FX itself
                Rig = new GfxMapLights.Rig
                {
                    Lid = false, ClearGlass = false, FixtureBoost = 1f, FixtureReach = 1f, LampIntensity = 0f, UplightIntensity = 0f,
                    GoalIntensity = 0f, StageIntensity = 0f, HeartIntensity = 0f, FloorGloss = 0f,
                },
                OwnLook = true,
                OwnGrade = false,
            });
        }

        // ------------------------------------------------------------------ made once

        IEnumerator Start()
        {
            // Two frames: every zone's after-dress step (and the far LODs of .Lod.cs, made then or a frame later) is done.
            yield return null;
            yield return null;
            kitchen = transform.Find(B.KitchenName) ?? transform;
            fx = GetComponent<RoyalKitchenFx>();
            rig = new GameObject("Kitchen light").transform;
            rig.SetParent(transform, false);
            string twinNote = Twins();
            string windowNote = Windows();
            grade = ZoneGrade.Add(rig.gameObject, "Royal kitchen grade", new ZoneGrade.Look
            {
                exposure = gradeExposure, contrast = contrast, saturation = saturation, temperature = temperature, tint = 0f, filter = Color.white,
                // the shadows a hair cool (the windows' daylight), the highlights a hair warm (the fire)
                shadows = new Vector4(.96f, .98f, 1.04f, 0f), highlights = new Vector4(1.04f, 1f, .95f, 0f),
                bloomThreshold = bloomThreshold, bloomIntensity = bloomIntensity, bloomScatter = bloomScatter, bloomTint = new Color(1f, .9f, .8f),
                vignette = vignette, vignetteSmoothness = .45f,
            });
            grade.Weight = 0f;
            zone = ZoneLight.Add("Royal kitchen");
            Look();
            built = true;
            Debug.Log("[왕궁 주방 조명] 화덕 · 잿불 구덩이 · 화구 = 선 광원, 팬 불 = 점 광원 (FX 불길 따라 흑체 색) · 높은 창 빛 · 반구 주변광 · 천장 연기"
                      + twinNote + windowNote + " · 장소 조명/색 보정은 카메라가 주방 안일 때만 (24 m 섞임)");
        }

        void Look()
        {
            zone.KeepSun = true;      // the scene's own sun (its way and colour) ...
            zone.TurnSun = false;
            // ... put out: no sun reaches a cellar's floor. 12-20: but with the upgrade off (the editor's ` switch) the pieces
            // wear the flat look (Look A), which is lit by the sun alone (its shade is the sun times a warm tint, the sky's light
            // held to .3): with no sun they drew pitch black (GfxShots gfx=0: white pawn 23 of 255). The models here never see
            // URP's sun (this shader), so only the pieces, the grey box and lit FX get it back.
            zone.SunScale = GameGfx.Upgrade ? sunScale : flatSunScale;
            zone.SoftShadows = false;
            zone.AmbientScale = ambientScale;
            zone.Roof = 1f;   // R1221
            zone.AmbientNeutral = ambientNeutral;
            zone.AmbientTint = ambientTint;
            zone.Fog = haze;
            zone.FogColor = hazeColor;
            zone.FogStart = hazeStart;
            zone.FogEnd = hazeEnd;
        }

        // ------------------------------------------------------------------ each frame

        void LateUpdate()
        {
            if (!built || zone == null) return;
            Look();
            float w = zone.Ease(ZoneLight.Inside(kitchen, Area, BlendMetres));
            grade.Weight = w <= .0005f ? 0f : w;
            Fires();
            Upload();
            Sweep(false);
        }

        void OnEnable()
        {
            if (built) Sweep(true);
        }

        void OnDisable()
        {
            if (grade != null) grade.Weight = 0f;
            if (zone != null) zone.Weight = 0f;
            Restore();
        }

        void OnDestroy()
        {
            zone?.Remove();
            Restore();
            DestroyTwins();
            DestroyWindows();
        }
    }
}
