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
    ///              It is cool, just enough that the cream marble and the cloths read white in the shade: what is warm is the
    ///              sun in the panes and the flames, never the whole picture. And it costs nothing to draw;
    ///   the flames warm only where something burns, small and few: the first screen by the doorway, the orchestra, the
    ///              dessert buffet, the great chandelier's pool on the waltz and its glow on the vault, the sconces;
    ///   the goal   the royal balcony's arch, the brightest upright thing in the hall.
    /// Floors stay under white, so the gold arrows of the way read on them; only the sun's panes go up to it. For the same
    /// reason the marble is honed a little (GfxMapLights.Rig.FloorHone): polished, it burns white at the players' feet. The gold
    /// is polished as it was made and mirrors the hall itself (BallroomReflection); its colour is a paler, truer gold than the
    /// texture's (GoldTint), which between walnut walls came out as orange. The dance floor's dark squares are a browner walnut
    /// (FloorTint), for the windows lie on them as a blue sheen.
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
            look.Indoor = .4f;
            look.Bounce = .8f;
            look.BounceTint = new Color(.88f, 1f, 1.25f);    // the hall's stone is cream already: lit by white light it goes yellow
            look.Sides = new[]
            {
                (new Vector3(.35f, 1f, .3f), new Color(.69f, .87f, 1.11f), .05f),  // the sky in the windows of the sun's side
                (new Vector3(0f, .1f, -1f), new Color(.9f, .98f, 1.09f), .22f),    // the south wall and its loft, in the shade
                (new Vector3(-1f, .1f, 0f), new Color(.94f, .98f, 1.03f), .16f),   // the west wall, opposite the sun
                (new Vector3(1f, .1f, .2f), new Color(.98f, .97f, .96f), .16f),    // the sunlit table and the wall behind it
                (new Vector3(0f, -1f, 0f), new Color(.98f, .96f, .95f), .18f),     // the marble floor
            };
            // A look's grade is mixed into the outdoors' (GameGrade.CourseColour). These come out at exposure +.45, contrast 32 and
            // saturation 18: close to outdoors' own, so the gold has depth and the hall is no paler than the maps beside it.
            look.Exposure = .214f;
            look.Contrast = 40.5f;
            look.Saturation = 0f;
            look.BloomIntensity = .35f;
            look.BloomThreshold = 1.1f;
            return look;
        }

        // The sun well over the outdoors' own: the eye has opened to a hall, so what the windows let in is dazzling there.
        public static GfxMapLights.Rig Rig() => new GfxMapLights.Rig
        {
            LampIntensity = 0f, GoalIntensity = 0f, BallroomReflection = true, MorningSun = GameSky.SunIntensity * 2.9f, MorningSky = .067f,
            FloorHone = .8f, GoldTint = new Color(1.6f, 2.1f, 6.5f),
            FloorFrom = "BH_FloorDark", FloorTint = new Color(1.045f, 1.146f, .7f),
        };

        public static List<GfxMapLights.Fixture> Plan()
        {
            var plan = new List<GfxMapLights.Fixture>();

            void Spot(string layer, string note, Vector3 at, Vector3 to, int count, Vector3 aim, float angle, float inner, float range, float intensity, Color color) =>
                plan.Add(new GfxMapLights.Fixture { Layer = layer, Note = note, Type = LightType.Spot, At = at, To = to, Count = count,
                    Aim = aim, Angle = angle, Inner = inner, Range = range, Intensity = intensity, Color = color });

            // The first look: the doorway's daylight, and candlelight down the walnut screen the players walk up to. It hangs
            // inside the doorway, clear of the corridor's gate frame whatever its height (its lintel stands at y 4.5 to 8.4,
            // z -.9 to .1, by the corridor's style): from the corridor's side it burned a white disc onto the low one.
            Spot("daylight", "Morning through the doorway", V(0f, 5.8f, .6f), default, 1, V(0f, -.9f, 1f), 140f, 60f, 16f, 8f, Day);
            Spot("wash", "The first screen", V(-3f, 6.8f, 3.2f), V(11f, 6.8f, 3.2f), 4, V(0f, -1f, .7f), 104f, 40f, 8.5f, 26f, Candle);

            // The feast: the waltz under the great chandelier and its glow on the vault, the orchestra, the king's table.
            Spot("general", "Great chandelier over the waltz", V(0f, 16f, GrandBanquetHallBuilder.GreatZ), default, 1, V(0f, -1f, 0f), 130f, 50f, 30f, 150f, Crown);
            Spot("uplight", "Great chandelier on the vault", V(0f, 24.5f, GrandBanquetHallBuilder.GreatZ), default, 1, V(0f, 1f, 0f), 150f, 60f, 22f, 60f, Day);
            Spot("general", "Orchestra", V(-15f, 22f, 39f), default, 1, V(-.6f, -1f, 0f), 80f, 40f, 26f, 300f, Candle);
            // The gallery before the king's table lies in the table's own shade all morning: its candles light the floor there
            // (and only the foot of its white cloth, or that would be the brightest thing on the way).
            foreach (float x in new[] { -21f, 9f })
                Spot("general", "King's candles over the gallery", V(x, 17f, 58.9f), V(x + 12f, 17f, 58.9f), 3, V(0f, -1f, 0f), 76f, 40f, 12f, 9f, Day);

            // The chocolate: dark, and shown by the shine on its sides: a low key from where the players come, an edge from behind.
            Spot("accent", "Chocolate key", V(-19.5f, 13f, 18.5f), default, 1, V(-8.2f, -2.2f, -9.3f), 60f, 30f, 24f, 50f, Day);
            Spot("accent", "Chocolate edge", V(-31.2f, 18.6f, 3.6f), default, 1, V(3.5f, -6.6f, 5.6f), 70f, 30f, 14f, 75f, Day);

            // Where the sun lies on the white cloth, the cloth lights the guests and the silver from below.
            Spot("bounce", "Sun given back by the long table", V(15.8f, 4.55f, 25f), V(15.8f, 4.55f, 45f), 3, V(0f, 1f, 0f), 150f, 60f, 9f, 2.5f, Day);

            // The way out: level at the arch, so none of it glares from the balcony's floor.
            Spot("accent", "The royal balcony's arch, the way out", V(0f, 27.5f, 57f), default, 1, V(0f, -.17f, 1f), 56f, 36f, 26f, 200f, Day);

            // One small warm glow in front of a sconce's flame.
            plan.Add(new GfxMapLights.Fixture { Layer = "decorative", Note = "Sconce flames", Each = "BH hall wall sconce", Anchor = "top",
                Radial = true, Offset = V(1.1f, .2f, 0f), Spacing = 2.6f, Max = 28, Range = 7.5f, Intensity = 3f, Color = Flame });
            return plan;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    }
}
