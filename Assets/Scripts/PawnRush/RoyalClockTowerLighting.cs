using System.Collections;
using ChessFight.Game;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;

namespace ChessFight.PawnRush
{
    // R1098 (2026-12-17, the user: "컨셉 아트 조명을 기준으로 맵 전용 조명 셰이더 ... 게임 수학을 적용해서"): the royal clock
    // tower's own light and screen finish, the portrait gallery's way (PortraitGalleryLighting): made in code in Play, added by
    // RoyalClockTowerDressing once the models hang (.Lighting.cs). Never in the models: the light, the air, the glints.
    // The look is concept A, noon festival (Docs/PawnRush/ConceptArt/RoyalClockTowerConcept/PROMPT_CT_A_noon_festival.md;
    // the picture itself is on the PC that made it): a clear noon, warm cream stone and honey wood, polished brass that
    // gleams, sunlight pouring in, clean and festive; design v0.2 "분위기": the bell loft dark and high, its light through
    // the south window's louvres.
    //   sun        the scene's own (JY-gfx KeepSun: one time of day everywhere); only its share and shadows are the place's
    //   inside     (the tower below the top's floor) less of the sky's light, warmed by the cream stone and honey wood it
    //              bounced off, a faint warm dust haze, a warm grade whose bloom catches the brass
    //   outside    (the clock yard, the open bell-cote on top, the dial, the bridge) the sky's own light a little warmer, the
    //              festival grade: bright and clean
    //   shafts     the louvred window's and the door's daylight in the air (.Shafts.cs, ChessFight/Clock Tower Light)
    //   glint      the pendulum's brass lens catching the bright doorway (.Glint.cs)
    // The hand-over (R734, DECISIONS P62): two ZoneLights, inside and outside, each eased by ZoneLight.Ease; together they
    // weigh the section's own weight W (24 m out from its box, as every place), and the inside one takes k of it, k by how
    // far the camera is into the tower's walls (a few metres' fade, then the same ~2 s ease). So the light never jumps at the
    // door or at the louvres' top, and a neighbour's light meets W exactly as it meets every other place's. Both weights
    // change as the camera moves, so the mixer applies the looks again (in a player it re-applies only on a weight change).
    // Pictures only: no collider, rule, clock or network change.
    public sealed partial class RoyalClockTowerLighting : MonoBehaviour
    {
        public static bool Enabled = true;

        [Header("Inside the tower (below the top's floor)")]
        [Tooltip("How much of the scene's sky light gets in (JY-gfx Indoor; course 2's plain interior: .85)")]
        [Range(0f, 2f)] public float indoor = 1.1f;
        [Tooltip("How much of it bounced off the room first (0 the sky's own colour, 1 all the room's)")]
        [Range(0f, 1f)] public float bounce = .55f;
        public Color bounceTint = new Color(1f, .88f, .72f);          // cream stone and honey wood
        [Range(0f, 1f)] public float sunInside = 1f;
        public bool haze = true;
        public Color hazeColor = new Color(.86f, .76f, .6f);           // warm dust
        public float hazeStart = 18f, hazeEnd = 240f;

        [Header("Outside (yard, bell-cote, dial, bridge)")]
        [Range(0f, 2f)] public float outdoor = 1.05f;
        [Range(0f, 1f)] public float outdoorBounce = .15f;
        public Color outdoorTint = new Color(1f, .96f, .9f);

        // The grades' exposure and saturation are over the day halls' lift (GameCourses.ExposureLift, SaturationLift) and their
        // vignettes times GameCourses.VignetteScale (0 by JY's rollback), as course 2's interior's were.
        [Header("Grade inside (over the game's own)")]
        public float exposureIn = .12f;
        [Range(-100f, 100f)] public float contrastIn = 14f, saturationIn = 10f, temperatureIn = 8f;
        public float bloomThresholdIn = .95f, bloomIntensityIn = .6f;
        [Range(0f, 1f)] public float bloomScatterIn = .7f, vignetteIn = .18f;

        [Header("Grade outside")]
        public float exposureOut = .05f;
        [Range(-100f, 100f)] public float contrastOut = 10f, saturationOut = 14f, temperatureOut = 3f;
        public float bloomThresholdOut = 1.05f, bloomIntensityOut = .4f;
        [Range(0f, 1f)] public float bloomScatterOut = .6f, vignetteOut = .1f;

        // P62: every place fades over 24 m from its box.
        const float BlendMetres = 24f;
        // How deep into the walls the inside look is whole: from 1 m outside the walls (the camera trails the pawn through
        // the door) to 4 m in; up and down: from 0.5 m over the top's floor to 1 m under it (the louvres' top-out).
        const float InsideFrom = -1f, InsideTo = 4f, AboveFrom = .5f, AboveTo = -1f;

        // The section in its frame: the clock yard (z 0) to the bridge's end (74), wall to wall, the sand to the roofs.
        static readonly Bounds Area = new Bounds(new Vector3(0f, 14.25f, 37f), new Vector3(B.X1 - B.X0 + 2f * B.Wall, B.RoofTop - B.Deep, B.ExitZ));
        // The tower's inside: within the walls, below the top's floor.
        static readonly Rect Floorplan = Rect.MinMaxRect(B.X0, B.Z0, B.X1, B.Z1);

        Transform frame, rig;
        ZoneLight inside, outside;
        ZoneGrade gradeIn, gradeOut;
        bool built;

        /// <summary>The section's own weight W and the inside's share k this frame (the walk check reads them).</summary>
        public float Weight { get; private set; }
        public float InsideShare { get; private set; }

        /// <summary>
        /// The tower lights itself: an entry of its own in GfxMapLights.Maps (OwnLook) so GfxMapLights.Dress no longer puts
        /// course 2's plain look (its own ZoneLight and grade) over this one - two places in one box split the mixer and the
        /// volumes half and half. The rig stays course 2's default (the same Rig() as before: its lid, lamps and goal
        /// light), and the look's shafts are off because the tower draws its own. Registered from here, not in the shared
        /// list, so no other map's file changes; once per run (statics may outlive Play with the domain reload off).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OwnMap()
        {
            if (!Enabled) return;
            foreach (var m in GfxMapLights.Maps) if (m.Key == MapKey) return;
            var look = GfxMapLights.Course2Default.Look.Copy("Royal clock tower");
            look.ShaftIntensity = 0f;
            GfxMapLights.Maps.Add(new GfxMapLights.Map
            {
                Key = MapKey, OwnLook = true, OwnGrade = false,
                Concept = "the royal clock tower's own light (RoyalClockTowerLighting): the scene's sun, a warm bounce inside, the louvres' and the door's shafts, the lens glint",
                Look = look,
                Rig = new GfxMapLights.Rig(),
            });
        }

        const string MapKey = "2-2_RoyalClockTower";

        public static void AddTo(GameObject content)
        {
            if (Enabled && content.GetComponent<RoyalClockTowerLighting>() == null) content.AddComponent<RoyalClockTowerLighting>();
        }

        IEnumerator Start()
        {
            // A frame: the dressing's other after-dress steps (the LODs, the z-fixes) are in place first.
            yield return null;
            frame = transform;   // Content: the builder's frame (x east, y up, z north, the entry at the origin)
            rig = new GameObject("Clock tower light").transform;
            rig.SetParent(transform, false);
            // (12-18, the user: "왕실 시계탑이 너무 어두워졌어") A noon day map keeps JY's day-hall rollback (2026-12-02), as the
            // course 2 interior it replaced did (GameCourses.Profile): +.3 EV and +6 saturation over the look's own, no darkened
            // edges (VignetteScale 0). Without them the tower stood .18 - .25 EV under its old light with a vignette, the
            // kitchen's 12-17 "좀 어두워졌어" again.
            gradeIn = ZoneGrade.Add(rig.gameObject, "Royal clock tower grade (inside)", new ZoneGrade.Look
            {
                exposure = exposureIn + GameCourses.ExposureLift, contrast = contrastIn, saturation = saturationIn + GameCourses.SaturationLift,
                temperature = temperatureIn, tint = 0f, filter = Color.white,
                shadows = new Vector4(1f, .98f, .95f, 0f), highlights = new Vector4(1f, .98f, .93f, 0f),
                bloomThreshold = bloomThresholdIn, bloomIntensity = bloomIntensityIn, bloomScatter = bloomScatterIn, bloomTint = new Color(1f, .9f, .7f),
                vignette = vignetteIn * GameCourses.VignetteScale, vignetteSmoothness = .45f,
            });
            gradeOut = ZoneGrade.Add(rig.gameObject, "Royal clock tower grade (outside)", new ZoneGrade.Look
            {
                exposure = exposureOut + GameCourses.ExposureLift, contrast = contrastOut, saturation = saturationOut + GameCourses.SaturationLift,
                temperature = temperatureOut, tint = 0f, filter = Color.white,
                shadows = new Vector4(1f, 1f, 1f, 0f), highlights = new Vector4(1f, 1f, 1f, 0f),
                bloomThreshold = bloomThresholdOut, bloomIntensity = bloomIntensityOut, bloomScatter = bloomScatterOut, bloomTint = Color.white,
                vignette = vignetteOut * GameCourses.VignetteScale, vignetteSmoothness = .4f,
            });
            gradeIn.Weight = 0f;
            gradeOut.Weight = 0f;
            inside = ZoneLight.Add("Royal clock tower (inside)");
            outside = ZoneLight.Add("Royal clock tower (outside)");
            Looks();
            string shafts = Shafts();
            string glint = Glint();
            built = true;
            Debug.Log("[왕실 시계탑 조명] 해(장면 것) · 탑 안 따뜻한 주변광 · 먼지 안개 · 안 · 밖 색 보정" + shafts + glint + " — 카메라가 시계탑에 있을 때만");
        }

        void Looks()
        {
            inside.KeepSun = true;   // JY-gfx: the scene's own sun, its way, colour and strength
            inside.TurnSun = false;
            inside.SunScale = sunInside;
            inside.SoftShadows = true;
            inside.AmbientScale = indoor;
            inside.Roof = 1f;   // R1221
            inside.AmbientNeutral = bounce;
            inside.AmbientTint = bounceTint;
            inside.Fog = haze;
            inside.FogColor = hazeColor;
            inside.FogStart = hazeStart;
            inside.FogEnd = hazeEnd;
            outside.Roof = 1f;   // the stairs outside climb in the tower's own shade
            outside.KeepSun = true;
            outside.TurnSun = false;
            outside.SunScale = 1f;
            outside.SoftShadows = true;
            outside.AmbientScale = outdoor;
            outside.AmbientNeutral = outdoorBounce;
            outside.AmbientTint = outdoorTint;
            outside.Fog = false;
        }

        /// <summary>
        /// How far into the tower the point is (section frame), 0 .. 1: by the walls, from InsideFrom (outside) to InsideTo
        /// (inside) metres of the signed distance to the nearest wall, a smoothstep; times the same by height under the top's
        /// floor. The top (open to the sky under its roofs), the yard, the dial and the bridge are outside.
        /// </summary>
        public static float InsideOf(Vector3 p)
        {
            float wall = Mathf.Min(Mathf.Min(p.x - Floorplan.xMin, Floorplan.xMax - p.x), Mathf.Min(p.z - Floorplan.yMin, Floorplan.yMax - p.z));
            float across = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(InsideFrom, InsideTo, wall));
            float under = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AboveFrom, AboveTo, p.y - B.TopY));
            return across * under;
        }

        void LateUpdate()
        {
            if (!built || inside == null) return;
            Looks();
            float w = ZoneLight.Inside(frame, Area, BlendMetres);
            var cam = ZoneLight.View();
            float k = cam != null ? InsideOf(frame.InverseTransformPoint(cam.transform.position)) : InsideShare;
            // No camera yet (-1): both hold.
            float wIn = inside.Ease(w < 0f ? -1f : w * k), wOut = outside.Ease(w < 0f ? -1f : w * (1f - k));
            if (w >= 0f) { Weight = w; InsideShare = k; }
            gradeIn.Weight = wIn;
            gradeOut.Weight = wOut;
            float shown = wIn + wOut;
            ShaftsTick(shown, cam);
            GlintTick(shown, cam);
        }

        void OnDisable()
        {
            if (gradeIn != null) gradeIn.Weight = 0f;
            if (gradeOut != null) gradeOut.Weight = 0f;
            if (inside != null) inside.Weight = 0f;
            if (outside != null) outside.Weight = 0f;
            ShaftsTick(0f, null);
            GlintTick(0f, null);
        }

        void OnDestroy()
        {
            DestroyShafts();
            DestroyGlint();
            inside?.Remove();
            outside?.Remove();
        }
    }
}
