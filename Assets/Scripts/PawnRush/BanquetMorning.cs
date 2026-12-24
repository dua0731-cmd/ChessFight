using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// The grand banquet hall's lighting design: a ball on the morning of the race. The place is a chess palace's hall with
    /// a feast and a waltz in full swing, and the whole game is one clear morning, so the light is that morning:
    ///   the key    the one morning sun (BanquetSunlight), through the high arched windows of the east and the north wall in
    ///              panes of light on the long table, the floor beside the waltz, the high table's dais and the west wall, and
    ///              a share of it everywhere, so every pawn, chair and candlestick stands in a shadow of its own;
    ///   the fill   what the cream walls and the marble floor give back (Look.Sides), as part of the ambient light: from the
    ///              south wall above all, for the way runs into the sun and the players see everything from its shaded side.
    ///              A little warmer from the floor and the stone, a little cooler from the sky, and nothing to draw;
    ///   the flames warm only where something burns, small and few: the first screen by the doorway, the orchestra, the
    ///              dessert buffet, the great chandelier's pool on the waltz and its glow on the vault, the sconces;
    ///   the goal   the royal balcony's arch, the brightest upright thing in the hall.
    /// Floors stay under white, so the gold arrows of the way read on them; only the sun's panes go up to it.
    /// Bright and light on its feet, as JY wants the game (Docs/Environment/GRAPHICS_ROLLBACK.md): no shafts in the air, no
    /// dark corners, no yellow cast, the grade's colour as strong as outdoors.
    /// Every line is in the hall's frame (x east, y up, z the way in to the way out). Ranges are cut so that nothing
    /// measurable reaches past the 10 m corridors at either end.
    /// </summary>
    static class BanquetMorning
    {
        public const string Concept = "A ball on a clear morning: the one morning sun through the high east and north windows in arched panes over the table, the floor and the dais, with real shadows; the light the cream walls and the floor give back; candle warmth only round the flames, the great chandelier over the waltz and the royal balcony bright at the end";

        // Daylight, a chandelier's pool, candlelight on wood, a flame.
        static readonly Color Day = new Color(1f, .975f, .94f), Crown = new Color(1f, .9f, .74f), Candle = new Color(1f, .84f, .62f), Flame = new Color(1f, .72f, .43f);

        public static GameCourses.Look Look()
        {
            var look = GfxMapLights.Course2Default.Look.Copy("Grand banquet hall");
            look.SunInside = 0f;                             // the hall has its own (BanquetSunlight)
            look.BlendMetres = SectionCorridor.Length;       // the open-air game before either doorway keeps the scene's
            look.Indoor = .7f;
            look.Bounce = .75f;
            look.Sides = new[]
            {
                (new Vector3(.35f, 1f, .3f), new Color(.95f, .98f, 1f), .16f),     // the sky in the windows of the sun's side
                (new Vector3(0f, .15f, -1f), new Color(1f, .97f, .92f), .30f),     // the south wall and its loft
                (new Vector3(-1f, .1f, 0f), new Color(1f, .96f, .9f), .22f),       // the west wall, opposite the sun
                (new Vector3(0f, -1f, 0f), new Color(1f, .94f, .86f), .22f),       // the marble floor
            };
            look.Contrast = 22f;
            look.Saturation = 20f;                           // with the halls' lift: the outdoors' own colour strength
            look.BloomIntensity = .35f;
            look.BloomThreshold = 1.1f;
            return look;
        }

        public static GfxMapLights.Rig Rig() => new GfxMapLights.Rig
        {
            LampIntensity = 0f, GoalIntensity = 0f, BallroomReflection = true, MorningSun = GameSky.SunIntensity, MorningSky = .27f,
        };

        public static List<GfxMapLights.Fixture> Plan()
        {
            var plan = new List<GfxMapLights.Fixture>();

            void Spot(string layer, string note, Vector3 at, Vector3 to, int count, Vector3 aim, float angle, float inner, float range, float intensity, Color color) =>
                plan.Add(new GfxMapLights.Fixture { Layer = layer, Note = note, Type = LightType.Spot, At = at, To = to, Count = count,
                    Aim = aim, Angle = angle, Inner = inner, Range = range, Intensity = intensity, Color = color });

            // The first look: the doorway's daylight, and candlelight down the walnut screen the players walk up to.
            Spot("daylight", "Morning through the doorway", V(0f, 5f, -1.5f), default, 1, V(0f, -.35f, 1f), 130f, 60f, 16f, 22f, Day);
            Spot("wash", "The first screen", V(-3f, 6.6f, 3.4f), V(11f, 6.6f, 3.4f), 4, V(0f, -1f, .6f), 120f, 50f, 8f, 26f, Candle);

            // The feast's own light: the waltz under the great chandelier and its glow on the vault, the orchestra, the desserts.
            Spot("general", "Great chandelier over the waltz", V(0f, 16.2f, 36.4f), default, 1, V(0f, -1f, 0f), 150f, 60f, 30f, 80f, Crown);
            Spot("uplight", "Great chandelier on the vault", V(0f, 24.5f, 36.4f), default, 1, V(0f, 1f, 0f), 150f, 60f, 22f, 75f, Crown);
            Spot("general", "Orchestra", V(-15f, 22f, 39f), default, 1, V(-.6f, -1f, 0f), 80f, 40f, 26f, 260f, Candle);
            Spot("general", "Dessert buffet", V(-17f, 19f, 13f), default, 1, V(-.7f, -1f, -.25f), 80f, 40f, 24f, 90f, Candle);

            // The way out.
            Spot("accent", "The royal balcony's arch, the way out", V(0f, 27.5f, 57f), default, 1, V(0f, -.55f, 1f), 56f, 30f, 26f, 260f, Day);

            // One small warm glow in front of a sconce's flame.
            plan.Add(new GfxMapLights.Fixture { Layer = "decorative", Note = "Sconce flames", Each = "BH hall wall sconce", Anchor = "top",
                Radial = true, Offset = V(1.1f, .2f, 0f), Spacing = 2.6f, Max = 28, Range = 7.5f, Intensity = 3f, Color = Flame });
            return plan;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    }
}
