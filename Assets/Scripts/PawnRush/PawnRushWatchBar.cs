using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// R1160 (user 12-24, "3-B" of the drafts): a spectator's row at the bottom - every player in the match as a small cell with
    /// its piece now and its side's colour, white's first, the watched one opened in cream with its name, the A and D keys at
    /// the ends. The match link (SteamPawnRushLink) keeps the list and changes the player; this only draws. R1185: a leaning
    /// ebony plate, the watched one's cell ivory in an amber frame.
    /// </summary>
    public static class PawnRushWatchBar
    {
        public struct Seat
        {
            public string Name;
            public PieceKind Piece;
            public int Team;
        }

        const float Top = 660f, Tall = 45f, Cell = 34f, CellTall = 35f, Gap = 4f, IconWide = 17f, IconTall = 22f, Key = 20f, Side = 40f, Divider = 12f, OpenLeast = 120f, OpenMost = 210f, Pad = 14f;

        /// <summary>Draws from OnGUI. <paramref name="at"/> is the watched player's place in <paramref name="seats"/> (white's
        /// seats, then black's).</summary>
        public static void Draw(IReadOnlyList<Seat> seats, int at)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || at < 0 || at >= seats.Count) return;
            float s = HudGlass.Scale;
            string now = Loc.T(seats[at].Team == Teams.Black ? "흑팀 관전 중" : "백팀 관전 중");
            string name = string.IsNullOrEmpty(seats[at].Name) ? Loc.T("플레이어") : seats[at].Name;
            float words = Mathf.Max(HudGlass.Width(now, HudGlass.Body, 9.4f * s, true), HudGlass.Width(name, HudGlass.Body, 13f * s, true)) / s;
            float open = Mathf.Clamp(12f + IconWide + 8f + words + 13f, OpenLeast, OpenMost);
            bool both = false;
            for (int i = 1; i < seats.Count; i++) both |= seats[i].Team != seats[i - 1].Team;
            float inside = 2f * Side + (seats.Count - 1) * (Cell + Gap) + open + (both ? Divider : 0f), wide = inside + 2f * Pad;
            if (wide * s > Screen.width - 16f) s = (Screen.width - 16f) / wide;

            float bottom = Screen.height - (720f - Top - Tall) * s;
            var box = new Rect((Screen.width - wide * s) * .5f, bottom - Tall * s, wide * s, Tall * s);
            HudRows.Up("watch", HudRows.Watch, Screen.height - box.yMax, box.height);   // R1174: the notices stand over it
            HudGlass.Dusk(box, 8f * s, 4f * s, .45f);
            HudGlass.Plate(box, HudGlass.Wood.Ebony, s);
            float x = box.x + Pad * s, mid = box.center.y;
            HudGlass.KeyCap(new Rect(x, mid - Key * .5f * s, Key * s, Key * s), GamePad.Showing ? GamePad.NameOf(GamePad.LB) : "A", s, GamePad.Showing ? 8.6f : 10.6f);
            HudGlass.Image(new Rect(x + 26f * s, mid - 5.5f * s, 7f * s, 11f * s), HudGlass.Arrow(false, 11f * s), 1f, 1f, 0f, ScaleMode.StretchToFill);
            x += Side * s;
            for (int i = 0; i < seats.Count; i++)
            {
                if (i > 0)
                {
                    x += Gap * s;
                    if (seats[i].Team != seats[i - 1].Team)
                    {
                        HudGlass.Slant(new Rect(x + 3.5f * s, mid - 12f * s, Mathf.Max(1f, 1.4f * s), 24f * s), HudGlass.Lean, HudGlass.Alpha(HudGlass.Cream, .55f));
                        x += Divider * s;
                    }
                }
                bool on = i == at;
                int side = seats[i].Team == Teams.Black ? 1 : 0;
                var cell = new Rect(x, mid - CellTall * .5f * s, (on ? open : Cell) * s, CellTall * s);
                if (on) HudGlass.Framed(cell, HudGlass.Wood.Ivory, HudGlass.Amber, 1.6f * s, s, 2f * s);
                else HudGlass.Slant(cell, HudGlass.Lean, HudGlass.Square(side));
                float ix = on ? cell.x + 12f * s : cell.center.x - IconWide * .5f * s;
                HudGlass.Piece(new Rect(ix, mid - IconTall * .5f * s, IconWide * s, IconTall * s), seats[i].Piece, side, s);
                if (on)
                {
                    float tx = ix + (IconWide + 8f) * s, room = cell.xMax - 11f * s - tx;
                    HudGlass.Text(new Rect(tx, cell.y + 3f * s, room, 12f * s), HudGlass.Fit(now, room, 9.4f * s), HudGlass.Body, 9.4f * s, HudGlass.InkSoft, TextAnchor.MiddleLeft, true);
                    HudGlass.Text(new Rect(tx, cell.y + 14f * s, room, 17f * s), HudGlass.Fit(name, room, 13f * s), HudGlass.Body, 13f * s, HudGlass.Ink, TextAnchor.MiddleLeft, true);
                }
                x += cell.width;
            }
            HudGlass.Image(new Rect(x + 7f * s, mid - 5.5f * s, 7f * s, 11f * s), HudGlass.Arrow(true, 11f * s), 1f, 1f, 0f, ScaleMode.StretchToFill);
            HudGlass.KeyCap(new Rect(x + 20f * s, mid - Key * .5f * s, Key * s, Key * s), GamePad.Showing ? GamePad.NameOf(GamePad.RB) : "D", s, GamePad.Showing ? 8.6f : 10.6f);
        }
    }
}
