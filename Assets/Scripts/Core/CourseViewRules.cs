using System;

namespace ChessFight.Network
{
    /// <summary>
    /// R1212: what of a round is seen and lit from where, as plain numbers (CourseVeil puts them to the scene). A round's
    /// places - an obstacle section with the mini-game in its court - are far apart in the story and joined by corridors.
    /// Along a corridor: 0 its mouth at the place before, Length its mouth at the place after.
    /// </summary>
    public static class CourseViewRules
    {
        /// <summary>The light goes over from one place to the next between these metres of the corridor (its length 10).</summary>
        public const float From = -2f, To = 12f;

        /// <summary>Each section's place: sections with no corridor between them are one place. joined[i]: a corridor stands
        /// between section i and i + 1.</summary>
        public static int[] Places(int sections, Func<int, bool> joined)
        {
            var place = new int[sections];
            for (int i = 1; i < sections; i++) place[i] = place[i - 1] + (joined(i - 1) ? 1 : 0);
            return place;
        }

        /// <summary>How much of the light is the next place's, `along` metres into the corridor: 0 to 1, soft at both ends.</summary>
        public static float Share(float along)
        {
            float t = (along - From) / (To - From);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        /// <summary>Does the straight line from an eye before the near mouth (along &lt; near) to a point past it go in through the
        /// mouth (half its half width, floor to top)? The numbers are in the corridor's frame, `along` counted the way one looks.</summary>
        public static bool ThroughMouth(float ex, float ey, float eAlong, float px, float py, float pAlong, float near, float half, float top)
        {
            if (eAlong >= near || pAlong <= near) return false;
            float t = (near - eAlong) / (pAlong - eAlong);
            float x = ex + (px - ex) * t, y = ey + (py - ey) * t;
            return x >= -half && x <= half && y >= -.1f && y <= top;
        }

        /// <summary>A lamp's range while it may not reach past a mouth `clear` metres from it (share 0), all of it at share 1.</summary>
        public static float Reach(float range, float clear, float share)
        {
            float held = Math.Min(range, Math.Max(clear, .1f));
            return held + (range - held) * share;
        }
    }
}
