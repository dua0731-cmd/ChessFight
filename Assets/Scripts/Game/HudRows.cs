using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// R1174 (user 12-25, with a photo of the mini-game's rule over the eagles' line: "연습장에서 기물 스테미나랑 안내 글, 튜토리얼
    /// 스테미나랑 안내글 겹치고 인게임에서 안내글이 겹치는 부분이 있어"): the notices drawn over a match by different scripts share
    /// two columns in the middle of the screen, one down from the top and one up from the bottom, and each asks here where to
    /// stand (<see cref="ScreenRows"/>). Alone, a notice stands where it always did; with others up it makes way by its order.
    /// Everything is in pixels. The orders below are the only place that says who stands before whom. Repaint only.
    /// </summary>
    public static class HudRows
    {
        // Down from the top.
        public const int Strip = 0, Rule = 10, Eagles = 20, Crown = 30, Held = 40, Stomp = 41, Frozen = 42, Aimed = 43, Ultimate = 44,
                         Revenge = 50, Fall = 60, Tease = 70, Prompt = 80, Waltz = 81, Chain = 82, Stuck = 90;
        // Up from the bottom.
        public const int Stamina = 0, Watch = 1, Keys = 5, Skill = 10, Lesson = 11, Way = 20, Gather = 30, TeaseKey = 40, Sword = 50;

        static readonly ScreenRows down = new ScreenRows(), up = new ScreenRows();
        static float listLeft, barLeft, barTall;
        static int listFrame = -10, barFrame = -10, marksFrame = -10;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            down.Clear();
            up.Clear();
            listFrame = barFrame = marksFrame = -10;
        }

        static float Gap => 8f * HudGlass.Scale;

        static bool Now(int frame) => frame <= Time.frameCount && frame >= Time.frameCount - 1;

        /// <summary>The y of a notice <paramref name="tall"/> px tall in the top column; alone it stands at <paramref name="alone"/>.
        /// The ones that stand in the middle of the screen move up when the bottom column comes up to them.</summary>
        public static float Down(string id, int order, float alone, float tall)
        {
            if (order >= Revenge) alone = Mathf.Min(alone, Screen.height - up.Reach(Time.frameCount) - Gap - tall);
            return down.Place(id, order, alone, tall, Gap, Time.frameCount);
        }

        /// <summary>The y of a notice in the bottom column; alone its foot is <paramref name="foot"/> px over the screen's bottom.
        /// One <paramref name="wide"/> enough to reach the skill slots on the right stands over them.</summary>
        public static float Up(string id, int order, float foot, float tall, float wide = 0f)
        {
            return Screen.height - up.Place(id, order, Foot(foot, wide), tall, Gap, Time.frameCount) - tall;
        }

        /// <summary>How far over the bottom a notice this wide stands alone: <paramref name="foot"/>, or over the skill slots
        /// where it would reach them (the practice yard's cards, which are not drawn here, ask this).</summary>
        public static float Foot(float foot, float wide) =>
            Now(barFrame) && (Screen.width + wide) * .5f > barLeft - Gap ? Mathf.Max(foot, barTall) : foot;

        /// <summary>The same, over whatever stands in the bottom column now.</summary>
        public static float Over(float foot, float wide) => Mathf.Max(Foot(foot, wide), up.Reach(Time.frameCount) + Gap);

        /// <summary>The live ranking's list is up on the right, from <paramref name="left"/> px on: the top notices keep off it.</summary>
        public static void ListAt(float left)
        {
            listLeft = left;
            listFrame = Time.frameCount;
        }

        /// <summary>The skill slots are up at the bottom right, from <paramref name="left"/> px on and <paramref name="tall"/> px high.</summary>
        public static void BarAt(float left, float tall)
        {
            barLeft = left;
            barTall = tall;
            barFrame = Time.frameCount;
        }

        /// <summary>A skill's keys stand either side of the piece (PawnRushSkillPrompts, said while they are drawn): the eagle's
        /// (CourseEaglePrompt, R1234) keep over them.</summary>
        public static void MarksAt() => marksFrame = Time.frameCount;
        public static bool MarksUp => Now(marksFrame);

        /// <summary>The widest a notice in the top column may be, in the middle of the screen.</summary>
        public static float TopRoom
        {
            get
            {
                float room = Screen.width - 16f;
                if (Now(listFrame)) room = Mathf.Min(room, 2f * (listLeft - Screen.width * .5f) - 2f * Gap);
                return Mathf.Max(200f * HudGlass.Scale, room);
            }
        }

        /// <summary>A notice's words for the room they have: one row, a little smaller if that is enough, else two rows or more.
        /// <paramref name="wide"/> is the widest row, in px.</summary>
        public static List<string> Words(string text, float room, ref float size, out float wide, bool bold = true)
        {
            float one = HudGlass.Width(text, HudGlass.Body, size, bold);
            if (one > room && one * .88f <= room)
            {
                // (a font size is whole: rounded down, so the row is never wider than the room)
                float smaller = Mathf.Max(1f, Mathf.Floor(size * room / one));
                if (HudGlass.Width(text, HudGlass.Body, smaller, bold) <= room) size = smaller;
            }
            var rows = HudGlass.Width(text, HudGlass.Body, size, bold) <= room ? new List<string> { text ?? "" } : HudGlass.Rows(text, room, size, bold);
            wide = 0f;
            foreach (var row in rows) wide = Mathf.Max(wide, HudGlass.Width(row, HudGlass.Body, size, bold));
            return rows;
        }

        const float RowTall = 1.4f;   // of the letters' size

        /// <summary>The height of a box for these rows: <paramref name="one"/> px for a single row.</summary>
        public static float Tall(List<string> rows, float size, float one) => one + Mathf.Max(0, rows.Count - 1) * size * RowTall;

        /// <summary>Rows of words in the middle of a box.</summary>
        public static void Draw(Rect r, List<string> rows, float size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = true)
        {
            float tall = size * RowTall, y = r.center.y - tall * rows.Count * .5f;
            foreach (var row in rows)
            {
                HudGlass.Text(new Rect(r.x, y, r.width, tall), row, HudGlass.Body, size, colour, anchor, bold);
                y += tall;
            }
        }
    }
}
