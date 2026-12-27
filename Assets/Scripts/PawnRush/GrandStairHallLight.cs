using UnityEngine;

namespace ChessFight.PawnRush
{
    // JY (2026-12-28: "대계단은 약간 실내가 좀 더 화사하고 아예 파란 건 아니어도 햇살을 자연광의 그런 톤이 있잖아. 그래서 그런 화사하고 하얀 느낌?
    // 광활한 느낌? 밝은 느낌이 잘 살았으면 좋겠어"): how the grand stair hall's baked light is lit.
    //
    // Nothing is baked anew. The light pictures hold the sun apart from all the rest (the sky, the lamps, every bounce), so each of the two may
    // have another strength and colour; so may the haze, and a grade may lie over it all. The hall's own shaders take the numbers from here
    // (Look3Light.hlsl), and whoever runs through the hall and whatever moves in it stands in the same light (GrandStairHallPicture).
    public static class GrandStairHallLight
    {
        /// <summary>What the baked sun, and the baked rest (the shade), are multiplied by, linear.</summary>
        public static Color Sun = new Color(1.22f, 1.22f, 1.19f), Shade = new Color(1.25f, 1.28f, 1.30f);
        /// <summary>The corridor to the exit has a window at every step and a pale floor: from .x to .y metres along the hall this much (.z) of what the
        /// sun is more than it was baked goes away (over 1: the sun is less than that there), or its floor and the way marks on it burn out.</summary>
        public static Vector3 Calm = new Vector3(126f, 146f, 1.6f);
        /// <summary>How far the shade is evened out: 0 as it was baked, with its dim walls and corners; 1 the same everywhere.</summary>
        public static float Even = .36f;
        /// <summary>How much of the colour in the shade is taken out (0..1): the red carpets and the warm stone throw theirs on everything white.</summary>
        public static float Plain = .55f;
        /// <summary>The haze: its thickness per metre and its colour, over the materials' own (.0014; .93 .96 1).</summary>
        public static float HazeMore = .0004f;
        public static Color HazeColour = new Color(.07f, .06f, .02f);
        /// <summary>The hall's own grade, on its stone as on whoever runs there (Look3Ends).</summary>
        public static float Contrast = 10f, Saturation = 11f;
        public static float Bloom = .27f, BloomFrom = 1.35f, BloomWidth = -1f;
        /// <summary>The residents' own soft light from behind the race camera, times this.</summary>
        public static float Fill = 1.3f;

        /// <summary>What the room gives back as a whole (its reflections, the light on the residents): a third of it is sunlit stone.</summary>
        public static Color Rooms => Color.Lerp(Shade, Sun, 1f / 3f);
        /// <summary>How many times brighter than it was baked, all in all.</summary>
        public static float Gain { get { var c = Rooms; return c.r * .2126f + c.g * .7152f + c.b * .0722f; } }

        /// <summary>The sun on the residents: its colour as a light wants it, and (a) its strength as a share of the baked one.</summary>
        public static Color Residents
        {
            get
            {
                if (Sun == Color.white) return new Color(1f, .93f, .84f, 1f);           // as it was with the picture
                Color c = new Color(Sun.r, Sun.g * .93f, Sun.b * .84f);
                float most = Mathf.Max(c.maxColorComponent, .001f);
                return new Color(Mathf.LinearToGammaSpace(c.r / most), Mathf.LinearToGammaSpace(c.g / most), Mathf.LinearToGammaSpace(c.b / most), most);
            }
        }

        static readonly int SunId = Shader.PropertyToID("_Look3SunMore"), ShadeId = Shader.PropertyToID("_Look3ShadeMore"),
                            RoomId = Shader.PropertyToID("_Look3RoomMore"), AirId = Shader.PropertyToID("_Look3Air"),
                            CalmId = Shader.PropertyToID("_Look3Calm");

        /// <summary>Tells the hall's shaders.</summary>
        public static void Tell()
        {
            Shader.SetGlobalVector(SunId, Less(Sun, Plain));
            Shader.SetGlobalVector(ShadeId, Less(Shade, Even));
            Shader.SetGlobalVector(RoomId, Less(Rooms, 0f));
            Shader.SetGlobalVector(AirId, new Vector4(HazeColour.r, HazeColour.g, HazeColour.b, HazeMore));
            Shader.SetGlobalVector(CalmId, new Vector4(Calm.x, 1f / Mathf.Max(Calm.y - Calm.x, .01f), Calm.z, 0f));
        }

        static Vector4 Less(Color c, float w) => new Vector4(c.r - 1f, c.g - 1f, c.b - 1f, w);
    }
}
