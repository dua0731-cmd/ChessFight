using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.PawnRush
{
    /// <summary>
    /// JY-gfx (2026-11-24): each indoor map's own light. JY: "3코스도 각 맵들마다 컨셉이 아에 다른데 획일화되잖아", with
    /// twenty pictures of interiors lit by their architecture: chandeliers and sconces, lanterns along a nave, uplight on
    /// columns, skylights and leaded windows throwing their pattern on stone (그래픽-재구축\조명\참고_JY). So every map has
    /// a concept of its own (Maps), from what the map is: a look (GameCourses: how much of the morning's sky light
    /// gets in, its grade and shafts; the sun and the sky stay the scene's, one time of day) and a rig built from its own parts:
    ///   lid       a shadow-only roof over the roofless hall: the sun gets in only through its windows and skylights, as
    ///             patterned pools and beams (the shafts only draw where the sun is blocked), and the lamps can show;
    ///   glass     the windows' panes stop casting shadows, so the light comes through them;
    ///   fixtures  the map's own sconces, chandeliers and work lamps (MiniGameFixtures) stronger and reaching further;
    ///   lamps     a light where a lamp glows that has none of its own;
    ///   uplights  warm light washing up the columns from their feet;
    ///   goal      the way out lit from above and before it;
    ///   stage     one great pool from high over the hall's middle;
    ///   heart     a warm light at the map's heart (a bed, a hearth).
    /// GfxSections hands each course 2 and 3 section in (Dress). The rig's numbers are read every frame (GfxMapRig), so
    /// the picture tool can try others. Off with the upgrade.
    /// </summary>
    public static class GfxMapLights
    {
        public sealed class Rig
        {
            public bool Lid = true, ClearGlass = true;
            public float FixtureBoost = 1f, FixtureReach = 1f;
            public bool BallroomReflection;
            public float LampIntensity = 2f;
            public Color LampColor = new Color(1f, .8f, .58f);
            public float UplightIntensity;
            public Color UplightColor = new Color(1f, .78f, .52f);
            public int UplightMax = 16;
            public float GoalIntensity = 3f;
            public Color GoalColor = new Color(1f, .86f, .62f);
            public float StageIntensity;
            public Color StageColor = new Color(1f, .93f, .8f);
            public float StageAngle = 70f;
            public string HeartWord = "";
            public float HeartIntensity, HeartRange = 10f;
            public Color HeartColor = new Color(1f, .6f, .32f);
            /// <summary>The floors polished at least this smooth, so they hold the lamps and windows (0 leaves them).</summary>
            public float FloorGloss;
            /// <summary>A floor to change: the material named FloorFrom (its name without " (Gfx)") becomes FloorTo (a
            /// material in Resources/PawnRushMiniGames/Materials, the swatch family's; empty keeps it), times FloorTint.</summary>
            public string FloorFrom = "", FloorTo = "";
            public Color FloorTint = Color.white;
            /// <summary>Each layer of the map's light plan times this (and all of it times PlanScale): tunable as a whole.</summary>
            public float PlanScale = 1f, DaylightScale = 1f, GeneralScale = 1f, WashScale = 1f, UplightScale = 1f, DecorativeScale = 1f, AccentScale = 1f, BounceScale = 1f;
            /// <summary>Every planned light's colour times this (a whole plan made cooler or warmer at once).</summary>
            public Color PlanTint = Color.white;
            /// <summary>A section that lights itself (Map.OwnLook): the component of its own light, by type name, and fields of
            /// it set while the upgrade is on ("field=value;field=r|g|b"; put back when it is off), and its lights to put out
            /// (names, comma-separated).</summary>
            public string OwnType = "", OwnSet = "", OwnLightsOff = "";
            /// <summary>Shadows back on for every part whose own light code turned them off (glass, glows and effects
            /// aside), so the walls and the dome block light again (and the bake sees them).</summary>
            public bool ShadowsOn;
            /// <summary>A part that glows (its name's start): its material copied with this emission (times GlowIntensity, the
            /// base map as the emission map) and baked as a light, e.g. a starry dome as the room's sky.</summary>
            public string GlowPart = "";
            public Color GlowColor = Color.white;
            public float GlowIntensity;
            /// <summary>The glow's own emission map (a Resources path), e.g. only the stars of a night sky; empty: the base map.</summary>
            public string GlowMap = "";
            /// <summary>A moon where the section's moonlight comes from (its own light's dome point and MoonDirection, else
            /// the scene's directional light): a disc MoonSize metres across (GfxMoon), MoonDistance metres out from that
            /// point (below 0: inside a dome that is itself the night sky, as the observatory's; JY: "맵에 달과 거기서부터
            /// 빛이 새어나와서 맵에 빛줄기가 비춰지도록").</summary>
            public bool Moon;
            public float MoonDistance = 160f, MoonSize = 26f, MoonIntensity = 5f;
            public Color MoonColor = new Color(.86f, .92f, 1f);
        }

        /// <summary>
        /// One line of a map's light plan, its lighting design (JY 11-24: "조명 설계부터 다시 하고 라이팅 구현해"): a light at a
        /// place in the section's frame (x right, y up, z along the way), a row of them, or one at each part of a name, with
        /// the layer it belongs to.
        /// </summary>
        public sealed class Fixture
        {
            /// <summary>daylight, general, wash, uplight, decorative, accent or bounce (each has a scale on the rig).</summary>
            public string Layer = "general";
            /// <summary>What it is for, in words (the design's reason).</summary>
            public string Note = "";
            public LightType Type = LightType.Point;
            /// <summary>Where; with Count over 1, a row of Count lights from At to To (both ends included).</summary>
            public Vector3 At, To;
            public int Count = 1;
            /// <summary>Or one light at each enabled part whose name starts with this, at Anchor ("centre", "top", "bottom")
            /// of its box plus Offset (its x toward the hall's middle when Inward), at most Max, none closer than Spacing.</summary>
            public string Each = "";
            public string Anchor = "centre";
            public Vector3 Offset;
            public bool Inward;
            /// <summary>Offset and Aim turned to the hall's middle seen from above: x toward it, y up, z along the wall (a lamp
            /// in front of each statue round a rotunda, aimed back at it).</summary>
            public bool Radial;
            public int Max = 64;
            public float Spacing;
            /// <summary>A spot's way in the section's frame (its x toward the middle when Inward).</summary>
            public Vector3 Aim = Vector3.down;
            public float Intensity = 1f, Range = 10f, Angle = 60f, Inner = 40f;
            public Color Color = Color.white;
            public bool Shadows;
            public bool Window; // Project an arch onto receivers using a soft spot cookie.
            /// <summary>Above 0: a spot's beam seen in the haze (a soft cone to where its light lands, GfxBeam), this bright.</summary>
            public float Beam;
            /// <summary>The share of its light that bounces in the bake (1 as real; lower keeps the light on what it is aimed
            /// at, for drama).</summary>
            public float Bounce = 1f;
        }

        public sealed class Map
        {
            /// <summary>In the section's name.</summary>
            public string Key;
            /// <summary>The map's light in words.</summary>
            public string Concept;
            public GameCourses.Look Look;
            public Rig Rig;
            /// <summary>The map's lighting design, light by light (built with the rig, read every frame).</summary>
            public List<Fixture> Plan = new List<Fixture>();
            /// <summary>The section lights its own sky, sun and ambient (the team's code: the Royal Library, the night
            /// Observatory): no look of the course's over it, only the rig (its plan) and its baked light.</summary>
            public bool OwnLook;
            /// <summary>With OwnLook: the look's grade over the section's own all the same (a night of our own over theirs).</summary>
            public bool OwnGrade;
        }

        // ------------------------------------------------------------------ the maps

        static GameCourses.Look L(string name) => new GameCourses.Look { Name = name };

        /// <summary>Course 2's grey stand-ins and unknown maps: a plain bright interior.</summary>
        public static readonly Map Course2Default = new Map
        {
            Key = "", Concept = "a plain bright interior",
            Look = new GameCourses.Look
            {
                Name = "Course 2", Indoor = .85f, Bounce = .7f,
            },
            Rig = new Rig(),
        };

        /// <summary>Course 3's grey stand-ins and unknown maps: a plain darker interior.</summary>
        public static readonly Map Course3Default = new Map
        {
            Key = "", Concept = "a plain darker interior",
            Look = new GameCourses.Look
            {
                Name = "Course 3", Indoor = .45f, Bounce = .6f, Exposure = .1f, Contrast = 26f, Saturation = 14f, BloomIntensity = .9f, BloomThreshold = .85f, Vignette = .2f,
                ShaftIntensity = 2f, ShaftDensity = .05f,
            },
            Rig = new Rig { LampIntensity = 3f },
        };

        public static readonly List<Map> Maps = new List<Map>
        {
            // Closed hall. Its windows, hearths and chandelier drive the interior.
            new Map
            {
                Key = "GrandBanquetHall",
                Concept = "Candlelit ballroom, rose pilasters, a gold chandelier canopy and light through the high windows",
                Look = BanquetLight(),
                Plan = BanquetPlan(),
                Rig = new Rig
                {
                    LampIntensity = 1.25f, FixtureBoost = 1.06f, BallroomReflection = true,
                    WashScale = 1.46f, UplightScale = .98f, DaylightScale = 1.31f
                },
            },
            // R1186 (12-23, the user: "맵이 조명의 영향을 받지 않고 모든 구간이 어둡지 않게 잘 보이도록 해"): the royal chapel's own
            // materials read no light (ChapelLook), so nothing here may darken the picture either: no lid, no shafts, no
            // darkened edges, a low contrast; the pawns, who are lit, get the whole of the sky's light, evened out.
            new Map
            {
                Key = "3-6_RoyalChapel",
                Concept = "a feast-day morning that comes from the chapel's own walls and windows, no lamp",
                Look = new GameCourses.Look
                {
                    Name = "Royal chapel", Indoor = 1.15f, Bounce = .8f, Exposure = -.2f, Contrast = 6f, Saturation = 6f, BloomIntensity = .35f, BloomThreshold = 1.15f, Vignette = 0f,
                    ShaftIntensity = 0f, ShaftDensity = 0f,
                },
                Rig = new Rig { Lid = false, ClearGlass = false, LampIntensity = 0f, UplightIntensity = 0f, GoalIntensity = 0f },
            },
            // ---- course 2: the castle's entrance, light but grand
            new Map
            {
                Key = "2-1_GrandStairHall",
                Concept = "The grand entrance of light: a vaulted stair hall that climbs into the gold-lattice rotunda under the one morning sun. The key is the sun through the skylights of the nave (R1177: its ceiling casts no shadow) and the dome's lattice, which casts real lattice patterns on the upper flight, the central landing and the dais. The race camera faces into the sun, so everything it sees face-on is in shade: the east wall, the drum walls and the gate. Hidden neutral daylight washes lift those surfaces until the walls read as bright as the floor, and two uplights make the north lattice glow cream-gold against the sky. Warmth stays in the team's candles, lanterns and chandelier, with their reach halved so the cream walls stay cream. The queen statue crowns the first flight. The gate between its two lanterns crowns the climb and is lit from high behind the player, and beyond it the sunlit runout ends at a lit exit portal.",
                Look = GrandStairHallPicture.On ? GrandStairHallPicture.Look() : StairHallDay(),
                // JY (2026-12-27): the picture's lamps and washes are in its baked light; the plan lights only light the old look.
                Rig = GrandStairHallPicture.On ? new Rig { Lid = false, LampIntensity = 0f, UplightIntensity = 0f, GoalIntensity = 0f, StageIntensity = 0f, HeartIntensity = 0f, PlanScale = 0f } : new Rig { AccentScale = .18f, WashScale = .36f, UplightScale = .52f, UplightColor = new Color(1f, .9f, .78f), Lid = false, FixtureBoost = 1.2f, FixtureReach = .5f, LampIntensity = 0f, UplightIntensity = 0f, UplightMax = 16, GoalIntensity = 0f, ClearGlass = true, StageIntensity = 0f, HeartIntensity = 0f, FloorGloss = 0f },
            },
            new Map
            {
                Key = "MG_B_RepairWing",
                Concept = "the royal workshop: daylight pouring in from above as through a skylight, sawdust haze, warm work-lamp pools over the benches and the pit, warm light washing up the columns, walnut planks underfoot instead of the dark slate",
                Look = new GameCourses.Look
                {
                    Name = "Repair wing", Gamma = .12f, Lift = .001f, Indoor = .85f, Bounce = .7f, Exposure = .1f, Contrast = 28f, Saturation = 16f, ShaftIntensity = 1.6f, ShaftDensity = .045f,
                },
                Rig = new Rig { FloorTo = "PR_Mid_WalnutFloor", FloorFrom = "PR_Mid_SlateFloor", FloorGloss = .75f, UplightMax = 20, UplightIntensity = 4f, Lid = false, FixtureBoost = 3f, FixtureReach = 1.6f, LampIntensity = 4f, GoalIntensity = 2.5f },
            },
            new Map
            {
                Key = "MG_E_RoyalLibrary",
                Concept = "the bright reading room: cream daylight from above between the bookshelf towers, warm reading lamps and sconces, warm light up the columns, a polished herringbone parquet holding the lamps",
                Look = new GameCourses.Look
                {
                    Name = "Reading room", Gamma = .12f, Lift = .001f, Indoor = .85f, Bounce = .7f, Exposure = .1f, Contrast = 26f, Saturation = 18f, ShaftIntensity = 1.8f, ShaftDensity = .05f,
                },
                Rig = new Rig { FloorTo = "PR_Mid_Parquet", FloorFrom = "PR_Mid_SlateFloor", FloorGloss = .75f, UplightMax = 20, UplightIntensity = 4f, Lid = false, FixtureBoost = 3f, FixtureReach = 1.6f, LampIntensity = 4f, GoalIntensity = 2.5f },
            },
            new Map
            {
                Key = "MG_F_ClockworkBallroom",
                Concept = "the glamour ballroom: the chandeliers are the stars, great warm pools on the dance floor and sparkle, gold columns lit from below, cool daylight from above, polished cream marble doubling the lamps",
                Look = new GameCourses.Look
                {
                    Name = "Ballroom", Gamma = .09f, Lift = .001f, Indoor = .85f, Bounce = .7f, Exposure = .1f, Contrast = 24f, Saturation = 20f, BloomIntensity = .95f, BloomThreshold = .8f, ShaftIntensity = 1.2f,
                },
                Rig = new Rig { FloorTo = "PR_Mid_BallroomMarble", FloorFrom = "PR_Mid_SlateFloor", FloorGloss = .85f, Lid = false, FixtureBoost = 4f, FixtureReach = 1.6f, LampIntensity = 4f, UplightIntensity = 4f, UplightMax = 20, GoalIntensity = 3f },
            },
            new Map
            {
                Key = "MG_J_PalaceLaundry",
                Concept = "The palace bathhouse in the morning. It is a white-tiled washhall under a flat timber ceiling, with two storeys of arcaded windows down both long walls. The morning sun comes in only through the east windows. It lays long diagonal stripes across the east pool and slants as shafts through the steam. On the west side, the sky through each arcade window pools on the water in front of it. Each of the seven iron wheel-chandeliers carries a near-daylight room light down onto the tubs below it; the warmth stays in their candles. Hidden daylight washes, hung in mid-air, make the cream walls, the linen on the lines, the balconies and the upper window piers glow evenly. A brass lantern on every arcade pier keeps a small warm halo. The two team gates in the far wall are the brightest framed planes, each under one shadow-casting pool of light. Beyond them, a lit tunnel opens into the rear gallery, whose exit door is the last bright point.",
                Look = new GameCourses.Look
                {
                    Name = "Laundry", Indoor = .7f, Bounce = .3f, BounceTint = new Color(.97f, 1f, .99f), Exposure = .05f, Contrast = 22f, Saturation = 16f, BloomIntensity = .5f, BloomThreshold = 1.3f, Vignette = .12f, ShaftIntensity = 1.5f, ShaftDensity = .04f,
                },
                Rig = new Rig { FloorTo = "PR_Mid_WhiteTile", FloorFrom = "PR_Mid_SlateFloor", FloorGloss = .75f, UplightMax = 20, UplightIntensity = 0f, Lid = false, FixtureBoost = 3f, FixtureReach = .6f, LampIntensity = 0f, GoalIntensity = 0f, ClearGlass = true, StageIntensity = 0f, HeartIntensity = 0f },
            },
            // ---- course 3: the castle's heart, solemn and grand, each hall its own
            new Map
            {
                Key = "MG_G_RoyalProcession",
                Concept = "Morning procession in a skylit loggia. The two ribbed skylights bring cool-white daylight down both racing lanes and the velvet aisle. That light rises in two steps toward the far wall. The open side arcades frame the sky between washed cream columns, and the column shafts are uplit so the colonnade glows against the sky. The fixed sun slants through the rib grids onto the entrance steps. At the end, the two team gates (the goals) are the brightest planes, beside the centre portal one step lower. Through the gates, an open-topped court in daylight, with four warm lanterns, leads to the exit arch, which the two inner lanterns frame.",
                Look = new GameCourses.Look
                {
                    Name = "Procession nave", Indoor = .6f, Bounce = .5f, BounceTint = new Color(.97f, .96f, .95f), Exposure = .1f, Contrast = 24f, Saturation = 15f, BloomIntensity = .45f, BloomThreshold = 1.3f, Vignette = .14f, ShaftIntensity = 1.5f, ShaftDensity = .035f,
                },
                Rig = new Rig { LampIntensity = 0f, UplightIntensity = 0f, UplightColor = new Color(1f, .75f, .45f), UplightMax = 16, GoalIntensity = 0f, Lid = true, ClearGlass = true, FixtureBoost = 1f, FixtureReach = 1f, StageIntensity = 0f, HeartIntensity = 0f, FloorGloss = .65f },
            },
            new Map
            {
                Key = "MG_H_KingsChessHall",
                Concept = "the king's game: the board as a stage under one great pool of light, long window grids across it, the hall's edges falling away into shade",
                Look = new GameCourses.Look
                {
                    Name = "King's chess hall", Gamma = .075f, Lift = .001f, Indoor = .4f, Bounce = .6f, Exposure = .1f, Contrast = 28f, Saturation = 16f, BloomIntensity = .9f, BloomThreshold = .85f, Vignette = .22f,
                    ShaftIntensity = 2.2f, ShaftDensity = .05f,
                },
                Rig = new Rig { LampIntensity = 5f, UplightIntensity = 4f, UplightMax = 10, GoalIntensity = 4f, StageIntensity = 8f },
            },
            new Map
            {
                Key = "MG_I_KingsBedchamber",
                Concept = "the royal bedchamber: an intimate room in deep plum and red, the canopy bed glowing warm at its heart, soft daylight through the curtained windows, the lasers bright in the dim",
                Look = new GameCourses.Look
                {
                    Name = "Bedchamber", Gamma = .10f, Lift = .001f, Indoor = .4f, Bounce = .6f, Exposure = .1f, Contrast = 28f, Saturation = 18f, BloomIntensity = 1f, BloomThreshold = .8f, Vignette = .25f,
                    ShaftIntensity = 1.6f, ShaftDensity = .045f,
                },
                Rig = new Rig { LampIntensity = 5f, GoalIntensity = 3f, HeartWord = "bed", HeartIntensity = 5f, HeartRange = 10f },
            },
            new Map
            {
                Key = "WarRoom",
                Plan = new List<Fixture>
                {
                    // The west wall has six splayed windows, 6.4 m apart. Light the bridge in
                    // intervals instead of using a single overhead beam down its whole length.
                    new Fixture { Layer = "daylight", Note = "West lancets", Type = LightType.Spot,
                        At = new Vector3(-13.7f, 9.9f, -16), To = new Vector3(-13.7f, 9.9f, 9.6f), Count = 3,
                        Aim = new Vector3(13.7f, -10, 1.06f), Angle = 46, Inner = 30, Range = 26,
                        Intensity = 358, Window = true, Shadows = true, Color = new Color(.64f, .8f, 1) },
                    new Fixture { Layer = "daylight", Note = "East lancets", Type = LightType.Spot,
                        At = new Vector3(13.7f, 9, -9.6f), To = new Vector3(13.7f, 9, 3.2f), Count = 2,
                        Aim = new Vector3(-14, -9.4f, 1.5f), Angle = 63, Inner = 35, Range = 28,
                        Intensity = 123, Color = new Color(.64f, .78f, 1) },
                    new Fixture { Layer = "bounce", Note = "Cool vault", At = new Vector3(0, 10, -9),
                        To = new Vector3(0, 10, 9), Count = 2, Color = new Color(.63f, .77f, 1), Range = 16, Intensity = 17 },
                    new Fixture { Layer = "bounce", Note = "Light off the entrance arch", Type = LightType.Spot,
                        At = new Vector3(6.2f, 9.2f, -18.5f), Aim = new Vector3(-6, -9, 3.5f),
                        Angle = 70, Inner = 37, Range = 19, Intensity = 73, Shadows = true, Color = new Color(.62f, .79f, 1) },
                    // The angled window reveals face the ribbed vault. The cool return light
                    // separates the stonework above the amber lanterns from the recesses.
                    new Fixture { Layer = "wash", Note = "West ribs", Type = LightType.Spot,
                        At = new Vector3(-12, 10.2f, -16), To = new Vector3(-12, 10.2f, 16), Count = 4,
                        Aim = new Vector3(4.6f, 4.7f, 2), Angle = 94, Inner = 39, Range = 14,
                        Intensity = 67, Color = new Color(.38f, .56f, 1) },
                    new Fixture { Layer = "wash", Note = "East ribs", Type = LightType.Spot,
                        At = new Vector3(12, 10.2f, -16), To = new Vector3(12, 10.2f, 16), Count = 4,
                        Aim = new Vector3(-4.6f, 4.7f, 2), Angle = 94, Inner = 39, Range = 14,
                        Intensity = 67, Color = new Color(.38f, .56f, 1) },
                    new Fixture { Layer = "uplight", Note = "Council pilasters", Type = LightType.Spot,
                        At = new Vector3(-8, 2.2f, 20.1f), To = new Vector3(8, 2.2f, 20.1f), Count = 2,
                        Aim = new Vector3(0, 5.2f, 4), Angle = 67, Inner = 20, Range = 12,
                        Intensity = 35, Color = new Color(1, .585f, .27f) },
                    new Fixture { Layer = "accent", Note = "Council seal", Type = LightType.Spot,
                        At = new Vector3(4, 10.4f, 16.6f), Aim = new Vector3(-4, -5.8f, 7.5f),
                        Angle = 58, Inner = 32, Range = 18, Intensity = 152, Color = new Color(1, .76f, .45f) },
                    new Fixture { Layer = "accent", Note = "Final landing", Type = LightType.Spot,
                        At = new Vector3(-4.6f, 8.5f, 21), Aim = new Vector3(4, -7.7f, -4.5f),
                        Angle = 65, Inner = 32, Range = 17, Intensity = 86, Shadows = true, Color = new Color(1, .85f, .62f) },
                },
                Concept = "the war council before the end: a dark Gothic hall, lanterns marching along the bridge, cool light high through the lancets, the final golden door blazing",
                Look = new GameCourses.Look
                {
                    Name = "War room", Gamma = .11f, Lift = .0007f, Indoor = .12f, SunInside = 0f, Bounce = .6f, Exposure = .1f, Contrast = 28f, Saturation = 16f, BloomIntensity = 1f, BloomThreshold = .8f, Vignette = .24f,
                    ShaftIntensity = 2.4f, ShaftDensity = .06f,
                },
                Rig = new Rig { FixtureBoost = .82f, FixtureReach = 1f, LampIntensity = 2f, GoalIntensity = 5f },
            },
            new Map
            {
                Key = "3-2_RoyalObservatory", OwnLook = true, OwnGrade = true,
                Concept = "the night observatory (JY's own concept, 11-24): the runners' path lit from above like a stage under the night, the galleries round it as dark as a real night except where their lamps glow, and the starry dome itself the room's sky, its blue light falling over the whole hall",
                Look = new GameCourses.Look
                {
                    Name = "Royal observatory", Indoor = 1f, Bounce = 0f, BounceTint = new Color(1f, 1f, 1f), Exposure = .15f, Contrast = 30f, Saturation = 14f, BloomIntensity = 1.1f, BloomThreshold = .75f, Vignette = .24f, ShaftIntensity = .45f, ShaftDensity = .012f, ShaftTint = new Color(.75f, .85f, 1f), Temperature = -18f, Tint = 6f, Gamma = .09f, Lift = .0022f, BloomScatter = .78f, ShadowsTone = new Color(.86f, .9f, 1.12f), HighlightsTone = new Color(1.03f, 1f, .96f), BloomTint = new Color(.78f, .86f, 1f),
                },
                Rig = new Rig { Lid = false, ClearGlass = true, FixtureBoost = 1f, FixtureReach = .7f, LampIntensity = 0f, UplightIntensity = 0f, GoalIntensity = 0f, StageIntensity = 0f, HeartIntensity = 0f, FloorGloss = 0f, AccentScale = .32f, OwnType = "RoyalObservatoryLighting", OwnSet = "moonIntensity=1.8;warmFill=0;ambientSky=.025|.03|.08;ambientEquator=.012|.015|.035;ambientGround=.006|.006|.015;hazeStart=30;hazeEnd=320;hazeColor=.01|.015|.04;shaftStrength=.08", OwnLightsOff = "Warm fill", ShadowsOn = true, GlowPart = "RoHall dome sky", GlowColor = new Color(1f, 1f, 1f), GlowIntensity = 2f, GlowMap = "Gfx/Glow/RO_DomeSky_Glow", Moon = true, MoonDistance = -2f, MoonSize = 9f, MoonIntensity = 2.5f, MoonColor = new Color(.86f, .92f, 1f) },
            },
        };

        // The chandelier row, the upper order of windows and the lower ring of candles
        // are independent light sources. All positions are in the hall's local frame.
        static List<Fixture> BanquetPlan()
        {
            var result = new List<Fixture>();
            var honey = new Color(1, .754f, .466f);
            var rose = new Color(1, .414f, .482f);
            var iris = new Color(.39f, .55f, 1);
            var pearl = new Color(.64f, .775f, 1);
            var silk = new Color(1, .81f, .60f);

            Fixture Spot(string layer, string note, Vector3 at, Vector3 aim, Color color,
                         float power, float range, float cone, float inner, bool shade = false, bool window = false)
            {
                var spot = new Fixture { Layer = layer, Note = note, Type = LightType.Spot, At = at, Aim = aim,
                    Color = color, Intensity = power, Range = range, Angle = cone, Inner = inner,
                    Shadows = shade, Window = window };
                result.Add(spot);
                return spot;
            }

            void Row(Fixture f, int count, float endZ)
            {
                f.To = new Vector3(f.At.x, f.At.y, endZ);
                f.Count = count;
            }

            // Amber candlelight on the walnut and brass below the gallery. One pool per
            // real wall fixture, including the end walls, never one per mesh LOD.
            result.Add(new Fixture { Layer = "decorative", Note = "Sconce flames", Each = "BH hall wall sconce",
                Anchor = "top", Radial = true, Offset = new Vector3(.88f, .34f, 0), Spacing = 2.6f, Max = 28,
                Color = new Color(1, .58f, .235f), Range = 9.5f, Intensity = 8.3f });
            foreach (int s in new [] { -1, 1 })
            {
                // Light the shafts between windows from the foot of the upper order.
                Row(Spot("uplight", "Rose pilasters", new Vector3(s * 25.6f, 16.7f, 11.14f),
                    new Vector3(s * 5.2f, 7.8f, 0), rose, 139, 20, 68, 24), 6, 60.86f);
                // Cool skylight returning into the outer ceiling coffers.
                Row(Spot("wash", "Cove over the windows", new Vector3(s * 22, 24.5f, 11),
                    new Vector3(s * 3, 8, 0), iris, 187, 23, 122, 63), 3, 61);
                Spot("uplight", "High table return", new Vector3(s * 17, 16, 65.5f),
                    new Vector3(s * 3.5f, 8, 6), iris, 242, 22, 90, 44);
                Spot("uplight", "Organ return", new Vector3(s * 17, 21, 6),
                    new Vector3(s * 2, 5, -6), rose, 119, 17, 86, 40);
            }
            // Overlapping, soft returns at the perimeter. The outer row grazes the
            // walls behind the columns. Its partner faces into the room, where the
            // undersides of the gallery and the backs of the dancers face away
            // from the chandelier keys. No extra shadow maps or cookie textures.
            foreach (int side in new [] { -1, 1 })
            {
                Row(Spot("bounce", "Lower gallery wall", new Vector3(18 * side, 14.6f, 9),
                    new Vector3(12 * side, -8, 0), new Color(1, .872f, .735f),
                    226, 26, 106, 58), 4, 63);
                Row(Spot("bounce", "Arcade daylight", new Vector3(23 * side, 17, 10),
                    new Vector3(-17 * side, -11, 0), new Color(.83f, .898f, 1),
                    269, 33, 112, 63), 4, 62);
                Row(Spot("wash", "High gallery vault", new Vector3(11.5f * side, 17.6f, 12),
                    new Vector3(3 * side, 13, 0), new Color(1, .914f, .79f),
                    145, 27, 121, 73), 3, 60);
                Spot("bounce", "Musicians loft return", new Vector3(10 * side, 17.5f, 16),
                    new Vector3(0, -3, -14), silk, 226, 29, 117, 59);
                Spot("bounce", "Balcony underside", new Vector3(11 * side, 8.2f, 49),
                    new Vector3(0, 3, 16), new Color(1, .89f, .755f), 184, 27, 113, 62);
            }
            // Return from the chandeliers onto the ceiling, and the much broader light
            // below. Leave the ride signals and candle animation entirely to the game.
            Row(Spot("wash", "Chandelier crowns", new Vector3(0, 24, 13), Vector3.up,
                honey, 154, 23, 124, 73), 3, 59);
            Spot("general", "First chandelier", new Vector3(0, 17.5f, 14), new Vector3(0, -18, 4),
                silk, 301, 27, 96, 48);
            Spot("general", "Waltz shadows", new Vector3(3.5f, 16.6f, 34.3f), new Vector3(-6, -16, 3),
                silk, 556, 29, 105, 59, true);
            Spot("bounce", "Gilt return over the dancers", new Vector3(-15, 13, 48), new Vector3(12, -6, -13),
                new Color(1, .655f, .44f), 265, 30, 94, 45);
            Spot("daylight", "Blue rim on the dancers", new Vector3(19, 20, 27), new Vector3(-14, -12, 10),
                pearl, 448, 34, 79, 47);
            Spot("wash", "Balcony arch", new Vector3(0, 18.2f, 61), new Vector3(0, 4, 10),
                honey, 171, 20, 85, 40);
            Spot("wash", "Entry arch", new Vector3(17, 18.8f, 10), new Vector3(0, -5, -10),
                honey, 220, 22, 78, 41);
            Spot("bounce", "Table end", new Vector3(19.6f, 16, 47), new Vector3(.5f, -12, -6),
                silk, 198, 21, 76, 42, true);
            Spot("accent", "Gilt rim of the crown", new Vector3(9, 23, 31),
                new Vector3(-9, -4, 5), honey, 266, 19, 58, 29);
            Spot("accent", "Back of the crown", new Vector3(-9, 21, 42),
                new Vector3(9, -2, -6), iris, 326, 19, 62, 28);

            // Tall windows, feathered on the receiver. Occluders such as the dancers
            // and the serving tray can cross these pools in real time.
            Spot("daylight", "Servery", new Vector3(17, 21.5f, 1.6f), new Vector3(4, -19, 7),
                new Color(1, .845f, .73f), 613, 34, 57, 41, true, true);
            Spot("daylight", "Long table", new Vector3(30, 23, 36), new Vector3(-10, -18, -2),
                pearl, 504, 34, 77, 53, false, true);
            Spot("daylight", "Window above the lift", new Vector3(30, 22, 55.9f), new Vector3(-12, -14, -4),
                pearl, 221, 30, 70, 43);
            Spot("daylight", "West loft", new Vector3(-30, 27, 16), new Vector3(16, -6.4f, -11),
                new Color(.83f, .89f, 1), 540, 34, 44, 34, true, true);
            Spot("general", "High table", new Vector3(-6, 21.3f, 49.5f), new Vector3(5, -10, 8),
                new Color(1, .88f, .74f), 250, 25, 66, 39, true);
            // The head table is set back on a raised dais. Graze both returns evenly
            // from the window sides, leaving the middle clear for the high table key.
            foreach (int s in new [] { -1, 1 })
                Spot("wash", "High table side wall", new Vector3(22.5f * s, 15.5f, 48.8f),
                    new Vector3(-8 * s, -3, 10), new Color(.64f, .75f, 1), 134, 23, 90, 42);
            // Theatre cross-light from both sides of the orchestra and over the fountain.
            Spot("accent", "Orchestra velvet", new Vector3(-17, 20, 30), new Vector3(-10, -9, 11),
                new Color(1, .33f, .45f), 389, 29, 67, 36);
            Spot("accent", "Orchestra edge", new Vector3(-25, 20, 50), new Vector3(2, -11, -10),
                iris, 454, 25, 72, 37);
            Spot("general", "Orchestra key", new Vector3(-15, 23, 42), new Vector3(-8, -14, -4),
                silk, 372, 27, 57, 31, true);
            Spot("accent", "Chocolate fountain", new Vector3(-21.4f, 18.5f, 18), new Vector3(-6, -9, -7),
                silk, 197, 25, 82, 50);
            Spot("accent", "Exit gallery", new Vector3(-6, 26, 63), new Vector3(6, -10, 5),
                silk, 152, 21, 74, 48);
            result.Add(new Fixture { Layer = "bounce", Note = "Servery hearth", At = new Vector3(27.2f, 5.5f, 5.2f),
                Range = 10, Intensity = 9, Color = honey });
            result.Add(new Fixture { Layer = "bounce", Note = "Loft panelling", At = new Vector3(-8, 23.4f, 2.5f),
                Range = 12, Intensity = 9, Color = honey });
            return result;
        }

        /// <summary>The stair hall's light without JY's picture. The hall over the great stair (SectionCourtLight) always goes by
        /// it: the picture's own numbers only fit the picture.</summary>
        internal static GameCourses.Look StairHallDay() => new GameCourses.Look
        {
            Name = "Grand stair hall", Indoor = .36f, SunInside = .74f, Bounce = .5f, BounceTint = new Color(1f, .95f, .92f), Exposure = 0f, Contrast = 22f, Saturation = 15f, BloomIntensity = .5f, BloomThreshold = 1.4f, Vignette = .12f, ShaftIntensity = 1.3f, ShaftDensity = .025f,
        };

        static GameCourses.Look BanquetLight()
        {
            var look = Course2Default.Look.Copy("Grand banquet hall");
            look.SunInside = 0f;
            look.Indoor = 1.12f;
            // Direct sun must still reach the open-air game in front of either doorway.
            look.BlendMetres = SectionCorridor.Length;
            return look;
        }


        public static Map For(string sectionName, int course)
        {
            foreach (var m in Maps) if (sectionName.Contains(m.Key)) return m;
            return course == 2 ? Course2Default : Course3Default;
        }

        /// <summary>Whether the section has a map of its own (not a course's default).</summary>
        public static bool Has(string sectionName)
        {
            foreach (var m in Maps) if (sectionName.Contains(m.Key)) return true;
            return false;
        }

        // ------------------------------------------------------------------ dressing a section

        /// <summary>A course 2 or 3 section: its look in place (unless it lights itself) and its rig built.</summary>
        public static void Dress(PawnRushSection section, int course)
        {
            if (section == null || section.GetComponent<GfxMapRig>() != null) return;
            var map = For(section.name, course);
            var frame = section.transform;
            // The cloth renderer reserves space for the whole cloth animation. Its bounds
            // extend through both adjacent minigames. Use the walls for the light volume,
            // shadow lid, sconce directions and reflection probe in every assembled round.
            Bounds box;
            if (section.TryGetComponent<GrandBanquetHallSection>(out _)) box = GfxMapRig.Ballroom;
            else if (GrandStairHallPicture.On && section.TryGetComponent<GrandStairHall>(out _)) box = GrandStairHallPicture.Lit;
            else if (!Box(frame, out box)) return;
            // A section that lights itself keeps its own light; only the look's shafts go over it (and its grade, OwnGrade).
            GameCourses.Add(frame, box, map.Look, !map.OwnLook, !map.OwnLook || map.OwnGrade);
            var rig = section.gameObject.AddComponent<GfxMapRig>();
            rig.Build(map, box, section);
        }

        /// <summary>The section's drawn parts as a box in its own frame (anything bigger than a hall, a backdrop, left out).</summary>
        public static bool Box(Transform frame, out Bounds box)
        {
            box = new Bounds();
            bool any = false;
            System.Text.StringBuilder strays = null;
            int strayCount = 0;
            foreach (var r in frame.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var b = r.bounds;
                if (b.size.x > 300f || b.size.z > 300f) continue;
                // R1118 (the 12-18 build test: every PC ran out of memory dressing the royal kitchen, GfxMapRig.Lid): a part
                // with no finite box, or parked far from its section, made the section's box kilometres wide - and its lid
                // tiles past what memory holds. Such a part is not the hall's; the log names the first few, so the next
                // test says which part it was (the kitchen's was not found in the code).
                if (!Finite(b.center) || !Finite(b.size) || !(b.size.x <= 300f && b.size.z <= 300f)
                    || frame.InverseTransformPoint(b.center).sqrMagnitude > FarFromFrame * FarFromFrame)
                {
                    if (++strayCount <= 3) (strays ??= new System.Text.StringBuilder()).Append(strayCount > 1 ? " · " : "")
                        .Append(Path(r.transform, frame)).Append(" (가운데 ").Append(b.center).Append(", 크기 ").Append(b.size).Append(')');
                    continue;
                }
                for (int i = 0; i < 8; i++)
                {
                    var corner = frame.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                    if (!any) { box = new Bounds(corner, Vector3.zero); any = true; }
                    else box.Encapsulate(corner);
                }
            }
            if (strays != null)
                Debug.LogWarning($"[JY-gfx] {frame.name}: 구간 상자에서 뺀 부품 {strayCount}개(값이 없거나 구간에서 {FarFromFrame:0} m 넘게 떨어짐) - {strays}");
            return any;
        }

        // "Parent/Child/Part" under `top`, for the log.
        static string Path(Transform t, Transform top)
        {
            string path = t.name;
            for (var p = t.parent; p != null && p != top; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        /// <summary>R1118: metres from a section's frame past which a drawn part is not counted in its box (the longest
        /// section is about 250 m).</summary>
        const float FarFromFrame = 600f;

        static bool Finite(Vector3 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
                                         && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }

    /// <summary>
    /// JY-gfx: one section's light rig (GfxMapLights): the lights it made, the fixtures it strengthens, its lid and the
    /// glass it lets light through, kept in step with its map's numbers every frame and with the upgrade's switch.
    /// </summary>
    public sealed class GfxMapRig : MonoBehaviour
    {
        enum Kind { Lamp, Uplight, Goal, Stage, Heart }

        sealed class Fixture
        {
            public Light light;
            public float intensity, range;
            public FlameFlicker flicker;
        }

        GfxMapLights.Map map;
        readonly List<(Light light, Kind kind)> ours = new List<(Light, Kind)>();
        // The floors' materials and their own smoothness (put back when the upgrade is off).
        readonly Dictionary<Material, float> floors = new Dictionary<Material, float>();
        // The floor slots FloorFrom names (renderer, slot, the material the map put there) and what is on them now.
        readonly List<(Renderer renderer, int slot, Material original)> floorSlots = new List<(Renderer, int, Material)>();
        string floorKey = "", floorFrom = "";
        Material floorMade;
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        readonly List<Fixture> fixtures = new List<Fixture>();
        readonly List<(Renderer renderer, ShadowCastingMode mode)> glass = new List<(Renderer, ShadowCastingMode)>();
        Renderer lid;
        // The map's light plan as built: each light with the plan line it came from.
        readonly List<(Light light, GfxMapLights.Fixture line)> planned = new List<(Light, GfxMapLights.Fixture)>();
        readonly List<(Renderer beam, Light light)> beams = new List<(Renderer, Light)>();
        // A section that lights itself (Rig.OwnType): its own light's component, its fields as they were, its lights put out;
        // the parts whose shadows come back (Rig.ShadowsOn); the glowing part's materials (Rig.GlowPart). Each set once
        // when the upgrade comes on and put back when it goes off.
        MonoBehaviour own;
        readonly Dictionary<System.Reflection.FieldInfo, object> ownWas = new Dictionary<System.Reflection.FieldInfo, object>();
        readonly List<Light> ownOff = new List<Light>();
        readonly List<Renderer> shadowsBack = new List<Renderer>();
        readonly List<(Renderer renderer, Material[] was, Material[] glow)> glows = new List<(Renderer, Material[], Material[])>();
        bool ownOn;
        string ownSet = "";
        Renderer moon;
        /// <summary>The moon (Rig.Moon), where its light comes in and the way it goes (for the picture tool's view of it).</summary>
        public bool HasMoon => moon != null;
        public Vector3 MoonThrough { get; private set; }
        public Vector3 MoonWay { get; private set; }

        /// <summary>What the rig built and changed, in a line (the picture tool's notes).</summary>
        public string Notes()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string s = $"{ours.Count} lights of its own, {planned.Count} plan lights, {beams.Count} beams, {fixtures.Count} fixtures";
            if (own != null) s += $"; own light {own.GetType().Name} ({ownWas.Count} fields set, {ownOff.Count} lights out)";
            if (shadowsBack.Count > 0) s += $"; shadows back on {shadowsBack.Count} parts";
            if (glows.Count > 0) s += $"; {glows.Count} parts glowing";
            if (moon != null)
                s += string.Format(inv, "; moon at {0} ({1}), {2:0.0} m wide, through {3}, way {4}", moon.transform.position, moon.enabled ? "on" : "off",
                    moon.transform.lossyScale.x, MoonThrough, MoonWay);
            else if (map != null && map.Rig.Moon) s += "; moon wanted but not made";
            return s;
        }

        public string Concept => map != null ? map.Concept : "";

        public void Build(GfxMapLights.Map map, Bounds box, PawnRushSection section)
        {
            this.map = map;
            var frame = transform;
            var renderers = GetComponentsInChildren<MeshRenderer>(true);

            // The map's own lights, before ours.
            foreach (var l in GetComponentsInChildren<Light>(true))
            {
                if (l.name.EndsWith("(JY-gfx)") || l.type == LightType.Directional) continue;
                fixtures.Add(new Fixture { light = l, intensity = l.intensity, range = l.range, flicker = l.GetComponent<FlameFlicker>() });
            }

            // The floors: flat things whose material says floor, slate, checker, marble, paving or tile.
            foreach (var r in renderers)
            {
                if (!r.enabled || r.bounds.size.y > 1.2f || r.bounds.size.x * r.bounds.size.z < 4f) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty(SmoothnessId) || floors.ContainsKey(m)) continue;
                    var n = m.name.ToLowerInvariant();
                    if (n.Contains("floor") || n.Contains("slate") || n.Contains("checker") || n.Contains("marble") || n.Contains("paving") || n.Contains("tile"))
                        floors[m] = m.GetFloat(SmoothnessId);
                }
            }

            // Glass lets the sun through.
            foreach (var r in renderers)
            {
                var m = r.sharedMaterial;
                bool isGlass = r.name.ToLowerInvariant().Contains("glass") || (m != null && (m.name.StartsWith("Window") || m.name.ToLowerInvariant().Contains("glass")));
                if (isGlass && r.shadowCastingMode != ShadowCastingMode.Off) glass.Add((r, r.shadowCastingMode));
            }

            // The lid: shadow-only tiles over the hall at its walls' top, none over the skylights. R1118: only for a map that
            // shows one (the royal kitchen, Lid false, ran out of memory building a lid it never shows - 12-18 build test).
            lid = map.Rig.Lid ? Lid(box, renderers) : null;

            // Lamps that glow and have no light: one light per 1.5 m cell, at most 24.
            var cells = new Dictionary<Vector3Int, (Vector3 sum, int count)>();
            foreach (var r in renderers)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                bool glows = false;
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent >= .5f) { glows = true; break; }
                if (!glows) continue;
                var b = r.bounds;
                if (b.size.magnitude > 4f) continue;
                bool lit = false;
                foreach (var f in fixtures) if (f.light != null && Vector3.Distance(f.light.transform.position, b.center) < 1.5f) { lit = true; break; }
                if (lit) continue;
                var key = Vector3Int.FloorToInt(b.center / 1.5f);
                cells.TryGetValue(key, out var c);
                cells[key] = (c.sum + b.center, c.count + 1);
            }
            foreach (var c in cells.Values)
            {
                if (Count(Kind.Lamp) >= 24) break;
                Add(Kind.Lamp, LightType.Point, c.sum / c.count, Quaternion.identity, 6f, 0f);
            }

            // Uplights at the columns' feet, spread along the hall.
            var columns = new List<Bounds>();
            foreach (var r in renderers)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var n = r.name.ToLowerInvariant();
                if (!(n.Contains("column") || n.Contains("pillar") || n.Contains("pilaster"))) continue;
                var b = r.bounds;
                if (b.size.y < 4f || b.size.x > 3f || b.size.z > 3f) continue;
                columns.Add(b);
            }
            int up = Mathf.Min(map.Rig.UplightMax, columns.Count);
            if (up > 0)
            {
                columns.Sort((a, b) => frame.InverseTransformPoint(a.center).z.CompareTo(frame.InverseTransformPoint(b.center).z));
                var middle = frame.TransformPoint(box.center);
                for (int i = 0; i < up; i++)
                {
                    var b = columns[Mathf.Min(columns.Count - 1, Mathf.RoundToInt((i + .5f) * columns.Count / up - .5f))];
                    var toMiddle = middle - b.center;
                    toMiddle.y = 0f;
                    toMiddle = toMiddle.sqrMagnitude > 1e-4f ? toMiddle.normalized : -frame.forward;
                    var foot = new Vector3(b.center.x, b.min.y + .35f, b.center.z) + toMiddle * (Mathf.Max(b.extents.x, b.extents.z) + .5f);
                    var aim = Quaternion.LookRotation((Vector3.up * 4f - toMiddle).normalized, -toMiddle);
                    Add(Kind.Uplight, LightType.Spot, foot, aim, b.size.y + 2f, 48f);
                }
            }

            // The goal: the way out, lit from above and before it.
            if (section != null)
            {
                var exit = section.ExitWorld.position;
                var from = exit + frame.up * 7f - frame.forward * 7f;
                Add(Kind.Goal, LightType.Spot, from, Quaternion.LookRotation((exit + frame.up * 2.5f - from).normalized), 22f, 55f);
            }

            // The stage: one great pool from high over the hall's middle.
            {
                var middle = frame.TransformPoint(new Vector3(box.center.x, box.max.y - 1f, box.center.z));
                Add(Kind.Stage, LightType.Spot, middle, Quaternion.LookRotation(-frame.up, frame.forward), box.size.y + 6f, map.Rig.StageAngle);
            }

            // The heart: the biggest thing named for it.
            if (!string.IsNullOrEmpty(map.Rig.HeartWord))
            {
                Renderer heart = null;
                foreach (var r in renderers)
                    if (r.enabled && r.name.ToLowerInvariant().Contains(map.Rig.HeartWord) && (heart == null || r.bounds.size.sqrMagnitude > heart.bounds.size.sqrMagnitude)) heart = r;
                if (heart != null) Add(Kind.Heart, LightType.Point, heart.bounds.center + Vector3.up * 1f, Quaternion.identity, map.Rig.HeartRange, 0f);
            }

            // A section that lights itself: what of its own light the map changes.
            Own();

            // The map's light plan, line by line.
            Plan(box);
#if CF_URP
            if (section != null && section.TryGetComponent<GrandBanquetHallSection>(out _)) PrepareHallShadows(renderers);
#endif
            LateUpdate();
        }

        static string Plain(string name) => name.EndsWith(" (Gfx)") ? name.Substring(0, name.Length - 6) : name;

        // A world box as a box in the section's frame.
        Bounds Local(Bounds b)
        {
            var l = new Bounds(transform.InverseTransformPoint(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                l.Encapsulate(transform.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)));
            return l;
        }

        // Every line of the map's plan as lights: one at At, a row from At to To, or one at each part of a name.
        void Plan(Bounds box)
        {
            var frame = transform;
            var parts = GetComponentsInChildren<Renderer>(true);
            foreach (var line in GfxMapPlans.For(map.Key) ?? map.Plan)
            {
                var points = new List<(Vector3 at, float side, Vector3 toward)>();
                if (!string.IsNullOrEmpty(line.Each))
                {
                    foreach (var r in parts)
                    {
                        if (!r.enabled || !r.gameObject.activeInHierarchy || !r.name.StartsWith(line.Each, System.StringComparison.Ordinal)) continue;
                        var b = Local(r.bounds);
                        var p = line.Anchor == "top" ? new Vector3(b.center.x, b.max.y, b.center.z)
                              : line.Anchor == "bottom" ? new Vector3(b.center.x, b.min.y, b.center.z) : b.center;
                        // +1: the hall's middle is to the right of the part (its x larger).
                        float side = p.x < box.center.x ? 1f : -1f;
                        var toward = Toward(p, box);
                        p += Turn(line.Offset, line, side, toward);
                        bool near = false;
                        if (line.Spacing > 0f)
                            foreach (var q in points)
                                if (Vector3.Distance(q.at, p) < line.Spacing) { near = true; break; }
                        if (near) continue;
                        points.Add((p, side, toward));
                        if (points.Count >= line.Max) break;
                    }
                }
                else if (line.Count > 1)
                    for (int i = 0; i < line.Count; i++)
                    {
                        var p = Vector3.Lerp(line.At, line.To, i / (line.Count - 1f));
                        points.Add((p, p.x < box.center.x ? 1f : -1f, Toward(p, box)));
                    }
                else points.Add((line.At, line.At.x < box.center.x ? 1f : -1f, Toward(line.At, box)));
                foreach (var (at, side, toward) in points)
                {
                    var aim = Turn(line.Aim, line, side, toward);
                    var way = frame.TransformDirection(aim.sqrMagnitude > 1e-6f ? aim.normalized : Vector3.down);
                    var up = Mathf.Abs(Vector3.Dot(way, frame.up)) > .95f ? frame.forward : frame.up;
                    var go = new GameObject("Plan " + line.Layer + " light (JY-gfx)");
                    go.transform.SetParent(frame, false);
                    go.transform.SetPositionAndRotation(frame.TransformPoint(at), Quaternion.LookRotation(way, up));
                    var l = go.AddComponent<Light>();
                    l.type = line.Type;
                    l.range = line.Range;
                    if (line.Type == LightType.Spot)
                    {
                        l.spotAngle = line.Angle;
                        l.innerSpotAngle = Mathf.Min(line.Inner, line.Angle);
                    }
                    l.shadows = line.Shadows ? LightShadows.Soft : LightShadows.None;
                    if (line.Window && line.Type == LightType.Spot) l.cookie = Window();
                    l.color = line.Color;
                    l.bounceIntensity = line.Bounce;
                    l.intensity = 0f;
                    planned.Add((l, line));
                    if (line.Type == LightType.Spot && line.Beam > 0f)
                    {
                        var beam = Beam(go.transform, line, l);
                        if (beam != null) beams.Add((beam, l));
                    }
                }
            }
        }

        // A broad, defocused pair of arched lights in the spot cookie. The light itself
        // illuminates the receiving materials. Moving occluders still use the URP shadow map.
        Texture2D tracery;

        Texture2D Window()
        {
            if (tracery != null) return tracery;
            const int n = 128;
            tracery = new Texture2D(n, n, TextureFormat.RGBA32, false, true)
            {
                name = "High windows", hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[n * n];
            for (int row = 0; row < n; ++row)
            {
                float y = (row + .5f) * (2f / n) - 1f;
                for (int col = 0; col < n; ++col)
                {
                    float x = Mathf.Abs((col + .5f) * (2f / n) - 1f);
                    float dx = Mathf.Abs(x - .253f);
                    float dy = Mathf.Max(0, y - .41f);
                    float rim = Mathf.Min(y + .80f, .218f - Mathf.Sqrt(dx * dx + dy * dy * .45f));
                    float panes = Mathf.SmoothStep(0, 1, .5f + rim / .17f);
                    float rail = Mathf.SmoothStep(.28f, 1, (Mathf.Abs(y + .19f) - .01f) / .10f);
                    float haze = Mathf.Clamp01(1f - x*x - y*y);
                    byte value = (byte)(255f * (.14f * haze + .86f * panes * rail));
                    pixels[row * n + col] = new Color32(value, value, value, value);
                }
            }
            tracery.SetPixels32(pixels);
            tracery.Apply(false, true);
            return tracery;
        }

        static Shader beamShader;

        // A spot's beam in the haze: a soft cone from the light to where it lands (the first thing in its way), drawn added.
        Renderer Beam(Transform light, GfxMapLights.Fixture line, Light l)
        {
            if (beamShader == null) beamShader = Shader.Find("ChessFight/Gfx Beam");
            if (beamShader == null) return null;
            float length = l.range * .85f;
            if (Physics.Raycast(light.position, light.forward, out var hit, l.range, ~0, QueryTriggerInteraction.Ignore)) length = Mathf.Max(.5f, hit.distance);
            float radius = length * Mathf.Tan(l.spotAngle * .5f * Mathf.Deg2Rad) * .8f;
            const int N = 24;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                var round = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var normal = (round * length - Vector3.forward * radius).normalized;
                vertices.Add(round * .06f);
                normals.Add(normal);
                uv.Add(new Vector2(i / (float)N, 0f));
                vertices.Add(round * radius + Vector3.forward * length);
                normals.Add(normal);
                uv.Add(new Vector2(i / (float)N, 1f));
            }
            for (int i = 0; i < N; i++)
            {
                int a0 = i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                triangles.Add(a0); triangles.Add(b0); triangles.Add(a1);
                triangles.Add(a1); triangles.Add(b0); triangles.Add(b1);
            }
            var mesh = new Mesh { name = "Beam (JY-gfx)", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("Beam (JY-gfx)");
            go.transform.SetParent(light, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var m = new Material(beamShader) { name = "Beam (JY-gfx)", hideFlags = HideFlags.DontSave };
            m.SetColor("_Color", line.Color);
            m.SetFloat("_Strength", line.Beam);
            r.sharedMaterial = m;
            r.enabled = false;
            return r;
        }

        // What of a section's own light the map changes: found once (Build).
        void Own()
        {
            var rig = map.Rig;
            if (!string.IsNullOrEmpty(rig.OwnType))
                foreach (var mb in GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && mb.GetType().Name == rig.OwnType) { own = mb; break; }
            if (!string.IsNullOrEmpty(rig.OwnLightsOff))
            {
                var names = new HashSet<string>(rig.OwnLightsOff.Split(','));
                foreach (var l in GetComponentsInChildren<Light>(true))
                    if (names.Contains(l.name.Trim())) ownOff.Add(l);
            }
            if (rig.ShadowsOn)
                foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.shadowCastingMode != ShadowCastingMode.Off || r.name.EndsWith("(JY-gfx)")) continue;
                    var n = r.name.ToLowerInvariant();
                    if (n.Contains("glass") || n.Contains("glow") || n.Contains("shaft") || n.Contains("beam") || n.Contains("halo") || n.Contains("fx")) continue;
                    bool clear = false;
                    foreach (var m in r.sharedMaterials)
                        if (m != null && (m.renderQueue >= 2450 || (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent >= .5f))) { clear = true; break; }
                    if (!clear) shadowsBack.Add(r);
                }
            if (!string.IsNullOrEmpty(rig.GlowPart) && rig.GlowIntensity > 0f)
                foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.name.StartsWith(rig.GlowPart, System.StringComparison.Ordinal)) continue;
                    var was = r.sharedMaterials;
                    var glow = new Material[was.Length];
                    for (int i = 0; i < was.Length; i++)
                    {
                        if (was[i] == null) continue;
                        var m = new Material(was[i]) { name = was[i].name + " (glow)", hideFlags = HideFlags.DontSave };
                        m.EnableKeyword("_EMISSION");
                        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", rig.GlowColor * rig.GlowIntensity);
                        var glowMap = string.IsNullOrEmpty(rig.GlowMap) ? null : Resources.Load<Texture2D>(rig.GlowMap);
                        if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", glowMap != null ? glowMap : m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null);
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                        glow[i] = m;
                    }
                    glows.Add((r, was, glow));
                }
            if (rig.Moon) moon = Moon();
        }

        static Shader moonShader;

        // The moon: where its light comes in (the section's own light's slit, MoonDirection; else the scene's directional
        // light through the section's middle), MoonDistance further out, facing in.
        Renderer Moon()
        {
            var rig = map.Rig;
            if (moonShader == null) moonShader = Shader.Find("ChessFight/Gfx Moon");
            if (moonShader == null) return null;
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            Vector3 way = Vector3.zero, through = Vector3.zero;
            bool found = false;
            if (own != null)
            {
                var type = own.GetType();
                var wayOf = type.GetMethod("MoonDirection", Any);
                var dome = type.GetMethod("DomePoint", Any);
                var heading = type.GetField("moonHeading", Any);
                var elevation = type.GetField("moonElevation", Any);
                if (wayOf != null && dome != null && heading != null && elevation != null)
                {
                    way = (Vector3)wayOf.Invoke(own, null);
                    var local = (Vector3)dome.Invoke(null, new object[] { (float)heading.GetValue(own), (float)elevation.GetValue(own) });
                    through = own.transform.TransformPoint(local);
                    found = true;
                }
            }
            if (!found)
            {
                var sun = RenderSettings.sun;
                if (sun == null) return null;
                way = sun.transform.forward;
                through = GetComponentInChildren<Renderer>() != null ? transform.position : transform.position;
            }
            way = way.normalized;
            MoonThrough = through;
            MoonWay = way;
            var mesh = new Mesh { name = "Moon (JY-gfx)", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(new List<Vector3> { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f), new Vector3(.5f, .5f, 0f), new Vector3(-.5f, .5f, 0f) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Moon (JY-gfx)");
            go.transform.SetParent(transform, true);
            go.transform.SetPositionAndRotation(through - way * rig.MoonDistance, Quaternion.LookRotation(way));
            // The disc's radius is 0.24 of the quad's half-width (GfxMoon _Disc): a quad MoonSize / 0.24 wide makes the
            // disc MoonSize across, with room for the halo.
            go.transform.localScale = Vector3.one * (rig.MoonSize / .24f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var m = new Material(moonShader) { name = "Moon (JY-gfx)", hideFlags = HideFlags.DontSave };
            m.SetColor("_Color", rig.MoonColor * rig.MoonIntensity);
            r.sharedMaterial = m;
            r.enabled = false;
            return r;
        }

        // The section's own light as the map wants it while the upgrade is on, and back as it was when it is off: its fields
        // set again whenever the map's OwnSet changes (the picture tool trying others; "field=value" items split by ';' or
        // '&'), the glow and the moon kept in step with the rig's numbers.
        void OwnOn(bool on)
        {
            var rig = map.Rig;
            // Its lights stay out while on (its code may set them again when its weight moves).
            if (on) foreach (var l in ownOff) if (l != null) l.intensity = 0f;
            string set = on && own != null ? rig.OwnSet ?? "" : "";
            if (set != ownSet)
            {
                foreach (var kv in ownWas) kv.Key.SetValue(own, kv.Value);
                ownWas.Clear();
                ownSet = set;
                foreach (var item in set.Split(';', '&'))
                {
                    int eq = item.IndexOf('=');
                    if (eq <= 0) continue;
                    var f = own.GetType().GetField(item.Substring(0, eq).Trim());
                    if (f == null) continue;
                    var value = Parse(item.Substring(eq + 1).Trim(), f.FieldType);
                    if (value == null) continue;
                    if (!ownWas.ContainsKey(f)) ownWas[f] = f.GetValue(own);
                    f.SetValue(own, value);
                }
            }
            if (on)
            {
                var emission = rig.GlowColor * rig.GlowIntensity;
                foreach (var (_, _, glow) in glows)
                    foreach (var m in glow) if (m != null && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
                if (moon != null && moon.sharedMaterial != null) moon.sharedMaterial.SetColor("_Color", rig.MoonColor * rig.MoonIntensity);
            }
            if (on == ownOn) return;
            ownOn = on;
            foreach (var r in shadowsBack) if (r != null) r.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (var (r, was, glow) in glows) if (r != null) r.sharedMaterials = on ? glow : was;
            if (moon != null) moon.enabled = on;
        }

        static object Parse(string text, System.Type type)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var parts = text.Split('|');
            float P(int i) => float.Parse(parts[i], System.Globalization.NumberStyles.Float, inv);
            if (type == typeof(float)) return P(0);
            if (type == typeof(int)) return Mathf.RoundToInt(P(0));
            if (type == typeof(bool)) return text == "1" || text == "true";
            if (type == typeof(string)) return text;
            if (type == typeof(Color)) return new Color(P(0), P(1), P(2), parts.Length > 3 ? P(3) : 1f);
            if (type == typeof(Vector3)) return new Vector3(P(0), P(1), P(2));
            return null;
        }

        // The level way from a point to the hall's middle (the section's box centre).
        static Vector3 Toward(Vector3 p, Bounds box)
        {
            var d = box.center - p;
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }

        // A plan line's offset or aim as meant: when Radial, x toward the middle, y up, z along the wall; when Inward, its x
        // toward the middle; else as written.
        static Vector3 Turn(Vector3 v, GfxMapLights.Fixture line, float side, Vector3 toward)
        {
            if (line.Radial) return toward * v.x + Vector3.up * v.y + Vector3.Cross(Vector3.up, toward) * v.z;
            if (line.Inward) v.x *= side;
            return v;
        }

        static float Scale(GfxMapLights.Rig rig, string layer)
        {
            float s;
            switch (layer)
            {
                case "daylight": s = rig.DaylightScale; break;
                case "general": s = rig.GeneralScale; break;
                case "wash": s = rig.WashScale; break;
                case "uplight": s = rig.UplightScale; break;
                case "decorative": s = rig.DecorativeScale; break;
                case "accent": s = rig.AccentScale; break;
                case "bounce": s = rig.BounceScale; break;
                default: s = 1f; break;
            }
            return s * rig.PlanScale;
        }

        // The floor FloorFrom names as the rig wants it now: the FloorTo material (dressed as the upgrade dresses it)
        // or the map's own, times FloorTint (a copy for this section), or the map's own back when the upgrade is off.
        void Floors(bool on)
        {
            var rig = map.Rig;
            // FloorFrom changed (or first): the earlier floor back, then the slots of the one named now, wherever this
            // section lays it.
            if ((rig.FloorFrom ?? "") != floorFrom)
            {
                foreach (var (r, slot, original) in floorSlots)
                {
                    if (r == null) continue;
                    var back = r.sharedMaterials;
                    if (slot < back.Length) back[slot] = original;
                    r.sharedMaterials = back;
                }
                floorSlots.Clear();
                floorFrom = rig.FloorFrom ?? "";
                floorKey = "";
                if (floorFrom.Length > 0)
                    foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                            if (mats[i] != null && Plain(mats[i].name) == floorFrom) floorSlots.Add((r, i, mats[i]));
                    }
            }
            string key = on ? rig.FloorTo + "|" + rig.FloorTint : "";
            if (key == floorKey || floorSlots.Count == 0) return;
            floorKey = key;
            if (floorMade != null) Destroy(floorMade);
            floorMade = null;
            Material want = null;
            if (on)
            {
                var source = floorSlots[0].original;
                if (!string.IsNullOrEmpty(rig.FloorTo))
                {
                    var to = Resources.Load<Material>("PawnRushMiniGames/Materials/" + rig.FloorTo);
                    if (to != null) source = GameSurfaces.Dressed(to);
                }
                want = source;
                if (rig.FloorTint != Color.white && source.HasProperty("_BaseColor"))
                {
                    floorMade = new Material(source) { name = source.name + " (" + map.Look.Name + ")", hideFlags = HideFlags.DontSave };
                    var c = source.GetColor("_BaseColor");
                    floorMade.SetColor("_BaseColor", new Color(c.r * rig.FloorTint.r, c.g * rig.FloorTint.g, c.b * rig.FloorTint.b, c.a));
                    want = floorMade;
                }
            }
            foreach (var (r, slot, original) in floorSlots)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (slot >= mats.Length) continue;
                mats[slot] = on ? want : original;
                r.sharedMaterials = mats;
            }
        }

        int Count(Kind kind)
        {
            int n = 0;
            foreach (var o in ours) if (o.kind == kind) n++;
            return n;
        }

        void Add(Kind kind, LightType type, Vector3 at, Quaternion way, float range, float angle)
        {
            var go = new GameObject(kind + " light (JY-gfx)");
            go.transform.SetParent(transform, true);
            go.transform.SetPositionAndRotation(at, way);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.range = range;
            if (type == LightType.Spot)
            {
                l.spotAngle = angle;
                l.innerSpotAngle = angle * .6f;
            }
            l.shadows = LightShadows.None;
            l.intensity = 0f;
            ours.Add((l, kind));
        }

        Renderer Lid(Bounds box, MeshRenderer[] renderers)
        {
            // The walls' top: the highest wall part of the shell (ENV_SideWall), else the box's top.
            float top = float.NegativeInfinity;
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                var t = r.transform;
                bool wall = false;
                for (var p = t; p != null && p != transform; p = p.parent)
                    if (p.name.StartsWith("ENV_SideWall")) { wall = true; break; }
                if (!wall) continue;
                top = Mathf.Max(top, transform.InverseTransformPoint(r.bounds.max).y);
            }
            if (float.IsNegativeInfinity(top)) top = box.max.y;
            // Skylights stay open.
            var holes = new List<Rect>();
            foreach (var r in renderers)
            {
                if (!r.name.StartsWith("Skylight glazing")) continue;
                var b = r.bounds;
                var a = transform.InverseTransformPoint(b.min);
                var c = transform.InverseTransformPoint(b.max);
                holes.Add(Rect.MinMaxRect(Mathf.Min(a.x, c.x) - .2f, Mathf.Min(a.z, c.z) - .2f, Mathf.Max(a.x, c.x) + .2f, Mathf.Max(a.z, c.z) + .2f));
            }
            const float Tile = 2f;
            // R1118: counted in whole tiles, at most a square kilometre's (a float stepped 2 m at a time from far out never
            // reached the end: every PC ran out of memory here dressing the royal kitchen in the 12-18 build test).
            float x0 = box.min.x - 1f, z0 = box.min.z - 1f;
            double across = (double)box.max.x + 1f - x0, along = (double)box.max.z + 1f - z0;
            if (!(across > 0d && along > 0d && across < 1000d && along < 1000d))
            {
                Debug.LogWarning($"[JY-gfx] {name}: 해 가림 뚜껑 안 만듦 - 구간 상자가 {across:0} × {along:0} m");
                return null;
            }
            int columns = Mathf.CeilToInt((float)(across / Tile)), rows = Mathf.CeilToInt((float)(along / Tile));
            var vertices = new List<Vector3>(Mathf.Min(columns * rows, 65536) * 8);
            var triangles = new List<int>(Mathf.Min(columns * rows, 65536) * 36);
            for (int i = 0; i < columns; i++)
                for (int k = 0; k < rows; k++)
                {
                    float x = x0 + i * Tile, z = z0 + k * Tile;
                    var centre = new Vector2(x + Tile * .5f, z + Tile * .5f);
                    bool open = false;
                    foreach (var h in holes) if (h.Contains(centre)) { open = true; break; }
                    if (open) continue;
                    Slab(vertices, triangles, new Vector3(x, top + .1f, z), new Vector3(x + Tile, top + .5f, z + Tile));
                }
            if (vertices.Count == 0) return null;
            var mesh = new Mesh { name = "Sun lid (JY-gfx)", hideFlags = HideFlags.DontSave };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateNormals();
            var go = new GameObject("Sun lid (JY-gfx)");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null) mr.sharedMaterial = new Material(lit) { name = "Sun lid (JY-gfx)", hideFlags = HideFlags.DontSave };
            mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            mr.receiveShadows = false;
            return mr;
        }

        static void Slab(List<Vector3> v, List<int> t, Vector3 a, Vector3 b)
        {
            int i = v.Count;
            v.Add(new Vector3(a.x, a.y, a.z)); v.Add(new Vector3(b.x, a.y, a.z)); v.Add(new Vector3(b.x, a.y, b.z)); v.Add(new Vector3(a.x, a.y, b.z));
            v.Add(new Vector3(a.x, b.y, a.z)); v.Add(new Vector3(b.x, b.y, a.z)); v.Add(new Vector3(b.x, b.y, b.z)); v.Add(new Vector3(a.x, b.y, b.z));
            int[] f = { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 };
            foreach (var k in f) t.Add(i + k);
        }

        // The camera's travelling probes can miss the opposite wall in this 64 x 72 m room.
        // Capture the hall once on entering. Grow its box only when all six faces and
        // their roughness levels are ready, so the gold never samples an empty cube.
        internal static readonly Bounds Ballroom = HallBounds();

        static Bounds HallBounds()
        {
            var area = new Bounds();
            area.SetMinMax(
                new Vector3(GrandBanquetHallBuilder.HallX0, 0f, GrandBanquetHallSection.Entry.z),
                new Vector3(GrandBanquetHallBuilder.HallX1, GrandBanquetHallBuilder.Ceiling, GrandBanquetHallBuilder.HallZ1));
            return area;
        }

        ReflectionProbe hallProbe;
        int hallRender = -1;
        bool hallReady;

#if CF_URP
        // The ceiling mask and high front wall can cast a 35 m shadow back into
        // the preceding outdoor game. Keep these surfaces on the hall lights,
        // outside the directional sun's layer. Pieces keep their own layer (bit 1).
        const uint HallLayer = 1u << 2;
        List<Renderer> hallShell;
        List<UniversalAdditionalLightData> hallLights;
        bool hallLayersOn;

        void PrepareHallShadows(MeshRenderer[] parts)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) || !urp.useRenderingLayers) return;
            hallShell = new List<Renderer>();
            hallLights = new List<UniversalAdditionalLightData>();
            if (lid != null && lid.renderingLayerMask == 1u) hallShell.Add(lid);
            // At the round's morning elevation the shadow travels about one metre
            // towards the entrance for each metre of height. Only isolate the shell
            // whose projected footprint reaches beyond the 10 m entry corridor.
            var sun = RenderSettings.sun;
            var toSun = sun != null ? transform.InverseTransformDirection(-sun.transform.forward) : Vector3.one;
            float reach = toSun.y > .1f ? Mathf.Max(0f, toSun.z / toSun.y) : 1f;
            foreach (var r in parts)
            {
                if (r.renderingLayerMask != 1u || r.shadowCastingMode == ShadowCastingMode.Off) continue;
                var b = Local(r.bounds);
                if (b.min.z - b.max.y * reach < Ballroom.min.z - SectionCorridor.Length) hallShell.Add(r);
            }
            foreach (var lamp in GetComponentsInChildren<Light>(true))
            {
                if (lamp.type == LightType.Directional || lamp.renderingLayerMask != 1) continue;
                var data = lamp.GetUniversalAdditionalLightData();
                if (!data.customShadowLayers && (uint)data.renderingLayers == 1u) hallLights.Add(data);
            }
        }

        void HallShadows(bool on)
        {
            if (hallShell == null || on == hallLayersOn) return;
            hallLayersOn = on;
            foreach (var r in hallShell)
                if (r != null) r.renderingLayerMask = on ? HallLayer : 1u;
            foreach (var l in hallLights)
                if (l != null) l.renderingLayers = on ? (1u | HallLayer) : 1u;
        }
#endif

        void OnDisable()
        {
#if CF_URP
            HallShadows(false);
#endif
            ReleaseReflection();
        }

        void ReleaseReflection()
        {
            if (hallProbe == null) return;
            hallProbe.enabled = false;
            hallReady = false;
            hallRender = -1;
        }

        void BallroomReflection(bool on)
        {
            if (!on || !map.Rig.BallroomReflection || !GameProbes.On || !QualitySettings.realtimeReflectionProbes)
            {
                if (hallProbe != null && hallProbe.enabled) ReleaseReflection();
                return;
            }
            if (hallProbe != null && hallProbe.enabled && hallRender >= 0)
            {
                if (hallReady || !hallProbe.IsFinishedRendering(hallRender)) return;
                Vector3 WorldSize(Vector3 v)
                {
                    var w = transform.TransformVector(v);
                    return new Vector3(Mathf.Abs(w.x), Mathf.Abs(w.y), Mathf.Abs(w.z));
                }
                var size = Ballroom.size;
                hallProbe.size = WorldSize(Vector3.right * size.x) + WorldSize(Vector3.up * size.y) + WorldSize(Vector3.forward * size.z);
                hallProbe.center = transform.TransformPoint(Ballroom.center) - hallProbe.transform.position;
                hallProbe.blendDistance = 1.25f;
                hallProbe.importance = 3;
                hallReady = true;
                return;
            }
            // During the loading tour the camera only stays in each section for one frame.
            if (ZoneLight.Instant || ZoneLight.Inside(transform, Ballroom, 2) < .99f) return;
            if (hallProbe == null)
            {
                var child = new GameObject("Banquet hall reflection");
                child.transform.SetParent(transform, false);
                child.transform.localPosition = new Vector3(0, 13.7f, 36);
                child.transform.rotation = Quaternion.identity;
                hallProbe = child.AddComponent<ReflectionProbe>();
                hallProbe.mode = ReflectionProbeMode.Realtime;
                hallProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                hallProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                hallProbe.boxProjection = true;
                hallProbe.resolution = 128;
                hallProbe.hdr = true;
                hallProbe.nearClipPlane = .5f;
                hallProbe.farClipPlane = 80;
            }
            hallProbe.blendDistance = 0;
            hallProbe.size = Vector3.one * .1f;
            hallProbe.importance = 0;
            hallReady = false;
            hallProbe.enabled = true;
            hallRender = hallProbe.RenderProbe();
        }

        // The section's baked indirect light (GfxBakedLight, where one was baked) given back with it.
        void OnDestroy()
        {
            GfxBaked.Set(transform, false);
            if (tracery != null) Destroy(tracery);
        }

        void LateUpdate()
        {
            if (map == null) return;
            bool on = GameCourses.On && GameGfx.Upgrade;
            // Its baked indirect light on with the upgrade (GfxBaked: a lightmap per section, where one was baked).
            GfxBaked.Set(transform, on);
            OwnOn(on);
            var rig = map.Rig;
            foreach (var (light, kind) in ours)
            {
                if (light == null) continue;
                switch (kind)
                {
                    case Kind.Lamp: light.intensity = on ? rig.LampIntensity : 0f; light.color = rig.LampColor; break;
                    case Kind.Uplight: light.intensity = on ? rig.UplightIntensity : 0f; light.color = rig.UplightColor; break;
                    case Kind.Goal: light.intensity = on ? rig.GoalIntensity : 0f; light.color = rig.GoalColor; break;
                    case Kind.Stage: light.intensity = on ? rig.StageIntensity : 0f; light.color = rig.StageColor; light.spotAngle = rig.StageAngle; break;
                    case Kind.Heart: light.intensity = on ? rig.HeartIntensity : 0f; light.color = rig.HeartColor; light.range = rig.HeartRange; break;
                }
                light.enabled = light.intensity > 0f;
            }
            foreach (var f in fixtures)
            {
                if (f.light == null) continue;
                f.light.range = f.range * (on ? rig.FixtureReach : 1f);
                // A flickering light has its strength set again every frame (FlameFlicker.Update): scale it after
                // (only while the flicker runs, or the scaling would pile up).
                if (f.flicker != null && f.flicker.isActiveAndEnabled) f.light.intensity *= on ? rig.FixtureBoost : 1f;
                else f.light.intensity = f.intensity * (on ? rig.FixtureBoost : 1f);
            }
            foreach (var (light, line) in planned)
            {
                if (light == null) continue;
                light.color = line.Color * rig.PlanTint;
                light.intensity = on ? line.Intensity * Scale(rig, line.Layer) : 0f;
                light.enabled = light.intensity > 0f;
            }
            foreach (var (beam, light) in beams)
                if (beam != null) beam.enabled = light != null && light.enabled;
            if (rig.BallroomReflection || hallProbe != null) BallroomReflection(on);
#if CF_URP
            HallShadows(on);
#endif
            if (lid != null) lid.enabled = on && rig.Lid;
            Floors(on);
            foreach (var kv in floors)
                if (kv.Key != null) kv.Key.SetFloat(SmoothnessId, on && rig.FloorGloss > 0f ? Mathf.Max(kv.Value, rig.FloorGloss) : kv.Value);
            foreach (var (r, mode) in glass)
                if (r != null) r.shadowCastingMode = on && rig.ClearGlass ? ShadowCastingMode.Off : mode;
        }
    }
}
