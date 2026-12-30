using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// R1185: a mini-game's card and the line it shrinks to, in the look "비스듬한 호두나무". Only drawing: MiniGameSection says what is
    /// on them (and the pictures' samples).
    /// </summary>
    public static class HudCards
    {
        /// <summary>One team's half of a mini-game's card: whose it is and where it stands.</summary>
        public struct Half
        {
            public bool Mine;
            public int Team;
            public string Name, Where;
            public Color Lane;      // the colour its side of the room is painted in
        }

        public struct Brief
        {
            public string Place, Title, How, More;
            public Half Left, Right;
            public float Time;      // 0..1 of its time that is left
        }

        public const float BriefWide = 427f;

        /// <summary>How tall the card is, in px; <paramref name="u"/> is its own scale (a narrow screen makes it smaller whole).</summary>
        public static float Tall(in Brief b, float u) => Draw(b, default, u, false);

        public static void Draw(in Brief b, Rect r, float u) => Draw(b, r, u, true);

        static float Draw(in Brief b, Rect r, float u, bool draw)
        {
            const float Tile = 56f, Text = 82f, HalfTall = 35f;
            float room = (BriefWide - Text - 16f) * u, size = 11.4f * u, small = 10.6f * u;
            var how = HudRows.Words(b.How, room, ref size, out _);
            var more = string.IsNullOrEmpty(b.More) ? null : HudRows.Words(b.More, room, ref small, out _);
            float words = 52f * u + how.Count * size * 1.36f + (more != null ? 2f * u + more.Count * small * 1.36f : 0f) + 9f * u;
            float block = Mathf.Max(80f * u, words), tall = block + (HalfTall + 11f) * u;
            if (!draw) return tall;

            HudGlass.Dusk(r, 12f * u, 6f * u, .5f, 0f);
            HudGlass.Board(r, u, HudGlass.Cream);
            var tile = new Rect(r.x + 14f * u, r.y + 13f * u, (Tile - 4f) * u, (Tile - 4f) * u);
            HudGlass.Plate(tile, HudGlass.Wood.Ivory, u, 3f * u);
            HudGlass.Sign(new Rect(tile.x + 9f * u, tile.y + 7.5f * u, tile.width - 18f * u, tile.height - 18f * u), HudGlass.Mark.Board, HudGlass.Ink);
            float x = r.x + Text * u, y = r.y + 10f * u;
            HudGlass.Text(new Rect(x, y, room, 14f * u), HudGlass.Fit(b.Place, room, 10f * u), HudGlass.Body, 10f * u, HudGlass.Amber, TextAnchor.MiddleLeft, true);
            var face = HudGlass.Display(b.Title);
            float title = 22.7f * u, wide = HudGlass.Width(b.Title, face, title);
            if (wide > room) title *= room / wide;
            HudGlass.Text(new Rect(x, y + 14f * u, room + 8f, 27f * u), b.Title, face, title, Color.white, TextAnchor.MiddleLeft);
            y += 42f * u;
            foreach (var row in how) y = Row(row, x, y, room, size, HudGlass.Ivory);
            if (more != null)
            {
                y += 2f * u;
                foreach (var row in more) y = Row(row, x, y, room, small, HudGlass.Soft);
            }
            float half = (BriefWide * u - 30f * u) * .5f;
            Side(b.Left, new Rect(r.x + 12f * u, r.y + block, half, HalfTall * u), u);
            Side(b.Right, new Rect(r.x + 18f * u + half, r.y + block, half, HalfTall * u), u);
            if (b.Time > 0f) HudGlass.Round(new Rect(r.x, r.yMax - 2.7f * u, r.width * Mathf.Clamp01(b.Time), 2.7f * u), HudGlass.Amber, 0f);
            return tall;
        }

        static float Row(string row, float x, float y, float room, float size, Color colour)
        {
            HudGlass.Text(new Rect(x, y, room + 8f, size * 1.36f), row, HudGlass.Body, size, colour, TextAnchor.MiddleLeft, true);
            return y + size * 1.36f;
        }

        static void Side(in Half h, Rect r, float u)
        {
            HudGlass.Plate(r, h.Mine ? HudGlass.Wood.Ivory : HudGlass.Wood.Walnut, u, 2.4f * u, h.Mine ? 1f : .8f);
            var whole = new Rect(r.x, Mathf.Round(r.y), r.width, Mathf.Round(r.yMax) - Mathf.Round(r.y));
            HudGlass.Slant(new Rect(whole.x, whole.y, 5f * u, whole.height), whole, HudGlass.Lean, h.Lane);
            float high = r.height - 2.4f * u, x = r.x + 17f * u;
            HudGlass.OnSquare(new Rect(x - 3f * u, r.y + 3f * u, 24f * u, high - 6f * u), PieceKind.Pawn, h.Team, u);
            x += 28f * u;
            float room = r.xMax - 12f * u - x;
            HudGlass.Text(new Rect(x, r.y + 3.5f * u, room, 14f * u), HudGlass.Fit(h.Name, room, 10.8f * u), HudGlass.Body, 10.8f * u, h.Mine ? HudGlass.Ink : HudGlass.Ivory, TextAnchor.MiddleLeft, true);
            float size = 9.6f * u, wide = HudGlass.Width(h.Where, HudGlass.Body, size, true);
            if (wide > room) size *= room / wide;
            HudGlass.Text(new Rect(x, r.y + 17f * u, room + 4f, 13f * u), h.Where, HudGlass.Body, size, h.Mine ? HudGlass.InkSoft : HudGlass.Soft, TextAnchor.MiddleLeft, true);
        }

        // ---------------------------------------------------------------- the line it shrinks to

        /// <summary>What there is to do in one line, and how far both teams have come (<c>Of</c> 0: this game has no count).</summary>
        public struct Task
        {
            public string Title, What;
            public int MyTeam, Ours, Theirs, Of;
        }

        const float MeterWide = 60f, MeterAll = 25f + MeterWide + 32f;

        public static Vector2 Size(in Task t, float s, float room) => Draw(t, default, s, room, false);

        public static void Draw(in Task t, Rect r, float s, float room) => Draw(t, r, s, room, true);

        static Vector2 Draw(in Task t, Rect r, float s, float room, bool draw)
        {
            float meters = t.Of > 0 ? 2f * MeterAll * s : 0f, left = 38f * s, end = 16f * s;
            var face = HudGlass.Display(t.Title);
            float title = 13.4f * s, titleWide = HudGlass.Width(t.Title, face, title) + 11f * s, size = 11.4f * s;
            float most = room - left - end - meters, one = HudGlass.Width(t.What, HudGlass.Body, size, true);
            bool two = titleWide + one > most;      // no room for all of it on one row: the game over what there is to do
            List<string> rows = null;
            float wide = titleWide + one, tall = 31f * s;
            if (two)
            {
                rows = HudRows.Words(t.What, Mathf.Max(120f * s, most), ref size, out one);
                wide = Mathf.Max(titleWide, one);
                tall = 24f * s + rows.Count * size * 1.36f;
            }
            if (!draw) return new Vector2(left + wide + meters + end, tall);

            HudGlass.Dusk(r, 7f * s, 3f * s, .4f);
            HudGlass.Board(r, s, HudGlass.Cream);
            float side = 21f * s;
            var tile = new Rect(r.x + 11f * s, r.center.y - side * .5f, side, side);
            HudGlass.Plate(tile, HudGlass.Wood.Ivory, s);
            HudGlass.Sign(new Rect(tile.x + 4f * s, tile.y + 4f * s, side - 8f * s, side - 8f * s), HudGlass.Mark.Board, HudGlass.Ink);
            float x = r.x + left + 4f * s;
            if (two)
            {
                HudGlass.Text(new Rect(x, r.y + 3f * s, titleWide + 4f, 18f * s), t.Title, face, title, HudGlass.Amber, TextAnchor.MiddleLeft);
                float y = r.y + 20f * s;
                foreach (var row in rows) y = Row(row, x, y, one, size, HudGlass.Ivory);
            }
            else
            {
                HudGlass.Text(new Rect(x, r.y, titleWide + 4f, r.height), t.Title, face, title, HudGlass.Amber, TextAnchor.MiddleLeft);
                HudGlass.Text(new Rect(x + titleWide, r.y, one + 6f, r.height), t.What, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleLeft, true);
            }
            if (t.Of > 0)
            {
                x = r.xMax - end - meters + 8f * s;
                Meter(x, r.center.y, t.MyTeam, t.Ours, t.Of, true, s);
                Meter(x + MeterAll * s, r.center.y, 1 - t.MyTeam, t.Theirs, t.Of, false, s);
            }
            return default;
        }

        static void Meter(float x, float y, int team, int done, int of, bool ours, float s)
        {
            HudGlass.OnSquare(new Rect(x - 2f * s, y - 9f * s, 18f * s, 18f * s), PieceKind.Pawn, team, s);
            HudGlass.Gauge(new Rect(x + 20f * s, y - 3.5f * s, MeterWide * s, 7f * s), done / (float)of, ours ? HudGlass.Amber : HudGlass.Hex(0xF0DDBB), s);
            HudGlass.Text(new Rect(x + (20f + MeterWide + 6f) * s, y - 9f * s, 26f * s, 18f * s), done.ToString(), HudGlass.Display(done.ToString()), 13f * s, ours ? HudGlass.Amber : HudGlass.Ivory, TextAnchor.MiddleLeft);
        }
    }
}
