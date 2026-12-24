using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// The grand banquet hall's lighting design: a ball on the morning of the race. The place is a chess palace's hall with
    /// a feast and a waltz in full swing, and the whole game is one clear morning, so the light is the morning itself: the
    /// scene's own sun comes through the high arched windows (BanquetSunlight) and lies in window-shaped pools on the long
    /// table, the dance floor and the high table's dais; the sky fills the room from the same windows, stronger from the
    /// sun's side; the light those surfaces give back keeps the cream stone, the walnut vault and the pieces' faces bright.
    /// Fire is warm only where something burns: the sconces, the hearths, the candles. The great chandelier crowns the
    /// dance floor, and the royal balcony's arch - the way out - is the brightest framed plane of the north wall.
    /// Bright and light on its feet, as JY wants the game (Docs/Environment/GRAPHICS_ROLLBACK.md): no shafts in the air, no
    /// dark corners, no yellow cast, the grade's colour as strong as outdoors.
    /// Every line is in the hall's frame (x east, y up, z the way in to the way out). Ranges are cut so that nothing
    /// measurable reaches past the 10 m corridors at either end.
    /// </summary>
    static class BanquetMorning
    {
        public const string Concept = "A ball on a clear morning: the one morning sun through the high east and north windows in arched pools over the table, the dance floor and the dais, the sky's soft light from both clerestories, candle warmth only round the flames, the great chandelier over the waltz and the royal balcony bright at the end";

        // The sky through the glass, the daylight given back by cream stone, a chandelier's pool, a flame.
        static readonly Color Sky = new Color(.9f, .95f, 1f), Day = new Color(1f, .975f, .94f), Crown = new Color(1f, .93f, .82f), Flame = new Color(1f, .72f, .43f);

        public static GameCourses.Look Look()
        {
            var look = GfxMapLights.Course2Default.Look.Copy("Grand banquet hall");
            look.SunInside = 0f;                             // past the shadow distance the scene's sun would light the shut hall
            look.BlendMetres = SectionCorridor.Length;       // the open-air game before either doorway keeps its own sun
            look.Indoor = .7f;
            look.Bounce = .75f;
            look.Contrast = 22f;
            look.Saturation = 20f;                           // with the halls' lift: the outdoors' own colour strength
            look.BloomIntensity = .35f;
            look.BloomThreshold = 1.1f;
            return look;
        }

        public static GfxMapLights.Rig Rig() => new GfxMapLights.Rig
        {
            LampIntensity = 0f, GoalIntensity = 0f, BallroomReflection = true, MorningSun = 2.3f,
        };

        public static List<GfxMapLights.Fixture> Plan()
        {
            var plan = new List<GfxMapLights.Fixture>();

            void Point(string layer, string note, Vector3 at, Vector3 to, int count, float range, float intensity, Color color) =>
                plan.Add(new GfxMapLights.Fixture { Layer = layer, Note = note, At = at, To = to, Count = count, Range = range, Intensity = intensity, Color = color });

            void Spot(string layer, string note, Vector3 at, Vector3 to, int count, Vector3 aim, float angle, float inner, float range, float intensity, Color color) =>
                plan.Add(new GfxMapLights.Fixture { Layer = layer, Note = note, Type = LightType.Spot, At = at, To = to, Count = count,
                    Aim = aim, Angle = angle, Inner = inner, Range = range, Intensity = intensity, Color = color });

            // The sky, from the windows themselves. The sun's side is the stronger one, so shapes keep a lit and a shaded side.
            Spot("daylight", "Sky through the east windows", V(30.5f, 25.5f, 17f), V(30.5f, 25.5f, 61f), 3, V(-1f, -.7f, 0f), 140f, 80f, 46f, 440f, Sky);
            Spot("daylight", "Sky through the west windows", V(-30.5f, 25.5f, 17f), V(-30.5f, 25.5f, 61f), 3, V(1f, -.7f, 0f), 140f, 80f, 44f, 270f, Sky);

            // What the sunlit floor and the cream walls give back: the vault, the window piers and the banners.
            Point("bounce", "Daylight off the floor and the walls, east", V(15f, 22f, 13f), V(15f, 22f, 59f), 3, 33f, 150f, Day);
            Point("bounce", "Daylight off the floor and the walls, west", V(-15f, 22f, 13f), V(-15f, 22f, 59f), 3, 33f, 150f, Day);
            Spot("wash", "Lower panelling, east", V(19f, 11f, 14f), V(19f, 11f, 60f), 3, V(1f, -.15f, 0f), 150f, 80f, 25f, 150f, Day);
            Spot("wash", "Lower panelling, west", V(-18f, 12f, 14f), V(-18f, 12f, 60f), 3, V(-1f, -.15f, 0f), 150f, 80f, 25f, 120f, Day);

            // The heroes: the waltz under the great chandelier, the high table, the way out. And the first steps in.
            Spot("general", "Great chandelier over the dance floor", V(0f, 16.2f, 36.4f), default, 1, V(0f, -1f, 0f), 150f, 60f, 30f, 330f, Crown);
            Spot("general", "High table", V(0f, 25f, 49f), default, 1, V(0f, -1f, .7f), 95f, 45f, 30f, 260f, Day);
            Spot("general", "The doorway's floor", V(0f, 15.5f, 13f), default, 1, V(0f, -1f, -.35f), 130f, 60f, 28f, 260f, Day);
            Spot("accent", "The royal balcony's arch, the way out", V(0f, 27.5f, 57f), default, 1, V(0f, -.55f, 1f), 56f, 30f, 26f, 560f, Day);

            // One small warm glow in front of every sconce's flame.
            plan.Add(new GfxMapLights.Fixture { Layer = "decorative", Note = "Sconce flames", Each = "BH hall wall sconce", Anchor = "top",
                Radial = true, Offset = V(1.1f, .2f, 0f), Spacing = 2.6f, Max = 28, Range = 7.5f, Intensity = 3f, Color = Flame });
            return plan;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    }
}
