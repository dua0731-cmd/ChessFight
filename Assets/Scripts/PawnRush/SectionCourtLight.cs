using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1178: the light of the courts at the ends of the sections (SectionCourt). The mini-game in a court brings none of
    // its room's: a section that turned into another light at its own door would be two places again.
    //
    // An early court is outdoors, under the round's one morning. The sections that light themselves (the flag drill yard,
    // the stables) go on doing so to the end of their court (Inside).
    //
    // A middle court is a hall of its section's house with a roof of its own. It takes its section's look - the share of the
    // sky's light, the colour of the walls it bounced off, the grade - so nothing changes at the door, but no sun: the
    // roof keeps it out, and past the shadow distance (40 m) it would come through (GameCourses.Look.SunInside). What the
    // sun does for the section, a plan of a few lights under the ceiling does here (GfxMapLights.Fixture, as every hall of
    // the upgrade has): the day through the roof's windows on both teams' floors, with the shadow under a pawn that jumps;
    // the walls and the ceiling; and the king's gate brightest, because that is where one is going.
    public static class SectionCourtLight
    {
        public static bool Enabled = true;

        // The court in its own frame, for the light of the place: wall to wall, the section's exit to the way out.
        public static readonly Bounds Room = new Bounds(new Vector3(0f, 9f, 18f), new Vector3(46f, 22f, 38f));

        // How far a court's look reaches out of its door: the section's own light stands right behind it.
        const float Door = 10f;

        // ------------------------------------------------------------------------------- the sections that light themselves

        // The court that stands at the end of the section `part` belongs to (its frame), or null.
        public static Transform Beyond(Transform part)
        {
            var court = Enabled ? part.GetComponentInParent<SectionCourt>() : null;
            return court != null ? court.Frame : null;
        }

        // ZoneLight.Inside, with the section's court counted in once it stands: the light of the place goes on through it.
        public static float Inside(Transform frame, Bounds area, float blend)
        {
            float own = ZoneLight.Inside(frame, area, blend);
            if (own < 0f || own >= 1f) return own;
            var room = Beyond(frame);
            return room != null ? Mathf.Max(own, ZoneLight.Inside(room, Room, blend)) : own;
        }

        // ------------------------------------------------------------------------------- the middle courts

        // `court` stands (docked round a mini-game, or empty at the end of its section): its look and its lights, where the
        // graphics upgrade dresses the scene at all.
        public static void Dress(Transform court, string id)
        {
            if (!Enabled || !Application.isPlaying || court == null || court.GetComponent<GfxMapRig>() != null) return;
            if (!GameGfx.InScope(court.gameObject.scene)) return;
            var map = For(id);
            if (map == null)
            {
                Bounce(court);
                return;
            }
            GameCourses.Add(court, Room, map.Look);
            court.gameObject.AddComponent<GfxMapRig>().Build(map, Room, null);
        }

        // The morning sun stands behind the palace (GameSky.SunWay: every section runs towards it), so the front one is
        // walking up to is in its own shade. What lights it is the sunlit plaza before it, which the engine does not throw
        // back: two wide, shadowless lights from over the way in, as warm as pale paving.
        static void Bounce(Transform court)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                var go = new GameObject("Plaza bounce light");
                go.transform.SetParent(court, false);
                go.transform.localPosition = new Vector3(side * 8.5f, 9f, -2f);
                go.transform.localRotation = Quaternion.LookRotation(new Vector3(-side * .06f, .02f, 1f));
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.color = new Color(1f, .94f, .85f);
                light.intensity = 130f;
                light.range = 46f;
                light.spotAngle = 100f;
                light.innerSpotAngle = 60f;
                light.shadows = LightShadows.None;
            }
        }

        static readonly Dictionary<string, GfxMapLights.Map> maps = new Dictionary<string, GfxMapLights.Map>();

        // The court's light, or null: an early court, which has the day's.
        public static GfxMapLights.Map For(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (maps.TryGetValue(id, out var map)) return map;
            var look = Look(id);
            return maps[id] = look == null ? null : new GfxMapLights.Map
            {
                Key = "Court " + id,
                Concept = "the hall at the section's end, in the section's own light: day through its roof, warm lamps, the king's gate brightest",
                Look = look,
                Plan = Plan(id),
                // its own lamps as they were built, nothing guessed from its parts
                Rig = new GfxMapLights.Rig
                {
                    Lid = false, ClearGlass = false, LampIntensity = 0f, UplightIntensity = 0f, UplightMax = 0, GoalIntensity = 0f, StageIntensity = 0f,
                    HeartIntensity = 0f, FloorGloss = 0f,
                },
            };
        }

        static GameCourses.Look Look(string id)
        {
            GameCourses.Look look;
            switch (id)
            {
                case "C21_StairHall":
                    look = GfxMapLights.For("2-1_GrandStairHall", 2).Look.Copy("Hall over the great stair");
                    look.Indoor = 1f;         // the stair hall's own .36 has three quarters of the sun beside it
                    look.Bounce = .6f;
                    look.ShaftIntensity = 0f;
                    break;
                case "C24_Banquet":
                    look = GfxMapLights.For("2-4_GrandBanquetHall", 2).Look.Copy("King's parlour behind the banquet hall");
                    break;
                // The three that light themselves: the numbers of RoyalClockTowerLighting (inside), RoyalKitchenLighting
                // and PortraitGalleryLighting, less the lift GameCourses.Profile adds to every look (+.3 EV, +6 saturation).
                case "C22_ClockTower":
                    look = new GameCourses.Look
                    {
                        Name = "Works hall under the clock", Indoor = 1.1f, Bounce = .55f, BounceTint = new Color(1f, .88f, .72f),
                        Exposure = .12f, Contrast = 14f, Saturation = 10f, Temperature = 8f, Vignette = .18f,
                        BloomIntensity = .6f, BloomThreshold = .95f, BloomScatter = .7f, BloomTint = new Color(1f, .9f, .7f),
                        HighlightsTone = new Color(1f, .98f, .93f), ShadowsTone = new Color(1f, .98f, .95f), ShaftIntensity = 0f,
                    };
                    break;
                case "C25_Kitchen":
                    look = new GameCourses.Look
                    {
                        Name = "Servery behind the kitchen", Indoor = 1.8f, Bounce = .7f, BounceTint = new Color(1f, .88f, .74f),
                        Exposure = 0f, Contrast = 6f, Saturation = 0f, Temperature = 8f, Vignette = .12f,
                        BloomIntensity = .7f, BloomThreshold = .95f, BloomScatter = .65f, BloomTint = new Color(1f, .9f, .8f),
                        HighlightsTone = new Color(1.04f, 1f, .95f), ShadowsTone = new Color(.96f, .98f, 1.04f), ShaftIntensity = 0f,
                    };
                    break;
                case "C26_Gallery":
                    look = new GameCourses.Look
                    {
                        Name = "Great gallery", Indoor = 1.25f, Bounce = .5f, BounceTint = new Color(1f, .9f, .8f),
                        Exposure = -.2f, Contrast = 12f, Saturation = 6f, Temperature = 6f, Vignette = .16f,
                        BloomIntensity = .55f, BloomThreshold = 1f, BloomScatter = .65f, ShaftIntensity = 0f,
                    };
                    break;
                default: return null;
            }
            look.SunInside = 0f;
            look.BlendMetres = Door;
            return look;
        }

        // ------------------------------------------------------------------------------- the plans

        static readonly Color Day = new Color(.93f, .96f, 1f), Noon = new Color(1f, .97f, .92f), Candle = new Color(1f, .84f, .64f), Hearth = new Color(1f, .74f, .48f);

        static List<GfxMapLights.Fixture> Plan(string id)
        {
            switch (id)
            {
                //                                          x    under   day         the lamps' colour   the king's wall
                case "C21_StairHall": return Hall(11f, 12.8f, Day, 170f, Candle, 1.1f, 430f);
                case "C22_ClockTower": return Hall(11f, 13.6f, Noon, 170f, Candle, 1f, 200f);
                case "C24_Banquet": return Hall(11.1f, 13.4f, Day, 170f, Candle, 1.2f, 330f);
                case "C25_Kitchen": return Hall(15f, 12.4f, Noon, 135f, Hearth, 1.15f, 260f);
                case "C26_Gallery": return PictureLamps(Hall(10.5f, 13.4f, Day, 160f, Candle, .9f, 145f));
                default: return new List<GfxMapLights.Fixture>();
            }
        }

        // The way out of the gallery is its last five portrait walls, 2.5 m apart. They shut the sun out, and the court behind
        // the last of them came at a stroke, twice as bright (R1052: the light does not jump). A lamp over each wall's
        // portraits, a little brighter from wall to wall, takes one up to the court's light. Light only, no fixture, as on
        // the gallery's own stair.
        static List<GfxMapLights.Fixture> PictureLamps(List<GfxMapLights.Fixture> plan)
        {
            const float exit = 160f;      // the gallery's exit in its own frame: the court's z 0
            var strength = new[] { 3f, 6f, 9f, 13f, 20f };
            for (int i = 0; i < PortraitGalleryTimes.PartitionZ.Length; i++)
                plan.Add(new GfxMapLights.Fixture
                {
                    Layer = "wash", Note = "The gallery's portrait wall " + (i + 1), Type = LightType.Spot,
                    At = new Vector3(0f, 4.9f, PortraitGalleryTimes.PartitionZ[i] - exit - 1.9f), Aim = new Vector3(0f, -3.1f, 1.9f),
                    Color = Candle, Intensity = strength[Mathf.Min(i, strength.Length - 1)], Range = 10f, Angle = 135f, Inner = 80f,
                });
            return plan;
        }

        // The same few lights in every hall (they are all 44 x 24 m before the gate, the ceiling from 12 m up): `x`, `under`
        // where the two high lights hang, over the middle of each team's side; `wall` what the king's wall gets over all of
        // it, up to the ceiling: one walks towards it, it fills the picture, and nothing of the roof's light falls on it.
        static List<GfxMapLights.Fixture> Hall(float x, float under, Color day, float power, Color lamps, float warm, float wall)
        {
            var plan = new List<GfxMapLights.Fixture>();
            GfxMapLights.Fixture Spot(string layer, string note, Vector3 at, Vector3 aim, Color color, float strength, float range, float angle, float inner)
            {
                var line = new GfxMapLights.Fixture
                {
                    Layer = layer, Note = note, Type = LightType.Spot, At = at, Aim = aim, Color = color, Intensity = strength, Range = range, Angle = angle, Inner = inner,
                };
                plan.Add(line);
                return line;
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Spot("daylight", "The roof's light on a team's side, with the shadow under whoever jumps", new Vector3(side * x, under, 11.5f), Vector3.down, day, power, 24f, 128f, 62f).Shadows = true;
                Spot("wash", "The side wall and what stands along it", new Vector3(side * 9f, 9.5f, 11.5f), new Vector3(side * 13f, -3.5f, 0f), lamps, 105f * warm, 22f, 124f, 58f);
                Spot("accent", "A team's gate", new Vector3(side * 12f, 10.5f, 14f), new Vector3(0f, -7.6f, 10.6f), lamps, 120f * warm, 20f, 50f, 24f);
            }
            var rise = Spot("bounce", "Off the floor into the ceiling", new Vector3(0f, 3.4f, 5.5f), Vector3.up, day, 60f, 22f, 132f, 66f);
            rise.To = new Vector3(0f, 3.4f, 18f);
            rise.Count = 2;
            Spot("wash", "Back at the wall one came in by", new Vector3(0f, 9.5f, 12f), new Vector3(0f, -3f, -13f), lamps, 80f * warm, 22f, 126f, 60f);
            Spot("wash", "The king's wall from side to side, over the gates too", new Vector3(0f, 7.5f, 5f), new Vector3(0f, 3.4f, 20f), Noon, wall, 38f, 118f, 72f);
            Spot("accent", "The king's gate and the crown over it", new Vector3(0f, 9.8f, 11f), new Vector3(0f, -3.6f, 13.5f), lamps, 210f * warm, 24f, 62f, 28f);
            return plan;
        }
    }
}
