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
    /// the ends. The match link (SteamPawnRushLink) keeps the list and changes the player; this only draws. In the match HUD's
    /// glass (HudGlass), over the place of the mini-game's goal strip's foot (644 of 720).
    /// </summary>
    public static class PawnRushWatchBar
    {
        public struct Seat
        {
            public string Name;
            public PieceKind Piece;
            public int Team;
        }

        const float Top = 648f, Tall = 56f, Cell = 42f, CellTall = 44f, Gap = 5f, Icon = 28f, Key = 26f, Side = 52f, Divider = 11f, OpenLeast = 150f, OpenMost = 230f, Pad = 12f;
        static readonly Color Cream = new Color32(249, 226, 178, 255), Ink = new Color32(54, 31, 17, 255), InkSoft = new Color32(98, 66, 38, 255);

        /// <summary>Draws from OnGUI. <paramref name="at"/> is the watched player's place in <paramref name="seats"/> (white's
        /// seats, then black's).</summary>
        public static void Draw(IReadOnlyList<Seat> seats, int at)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || at < 0 || at >= seats.Count) return;
            float s = HudGlass.Scale;
            string now = Loc.T(seats[at].Team == Teams.Black ? "흑팀 관전 중" : "백팀 관전 중");
            string name = string.IsNullOrEmpty(seats[at].Name) ? Loc.T("플레이어") : seats[at].Name;
            float words = Mathf.Max(HudGlass.Width(now, HudGlass.Body, 11f * s, true), HudGlass.Width(name, HudGlass.Body, 18f * s, true)) / s;
            float open = Mathf.Clamp(words + 2f + 10f + Icon + 9f + 12f, OpenLeast, OpenMost);
            bool both = false;
            for (int i = 1; i < seats.Count; i++) both |= seats[i].Team != seats[i - 1].Team;
            float inside = 2f * Side + (seats.Count - 1) * (Cell + Gap) + open + (both ? Divider : 0f), wide = inside + 2f * Pad;
            if (wide * s > Screen.width - 16f) s = (Screen.width - 16f) / wide;

            float bottom = Screen.height - (720f - Top - Tall) * s;
            var box = new Rect((Screen.width - wide * s) * .5f, bottom - Tall * s, wide * s, Tall * s);
            HudRows.Up("watch", HudRows.Watch, Screen.height - box.yMax, box.height);   // R1174: the notices stand over it
            HudGlass.Shadow(box, s);
            HudGlass.Box(box, s);
            float x = box.x + Pad * s, mid = box.center.y;
            HudGlass.KeyCap(new Rect(x, mid - Key * .5f * s, Key * s, Key * s), "A", s, 13f);
            HudGlass.Image(new Rect(x + 34f * s, mid - 7f * s, 9f * s, 14f * s), HudGlass.Arrow(false, 14f * s), 1f, 1f, 0f, ScaleMode.StretchToFill);
            x += Side * s;
            for (int i = 0; i < seats.Count; i++)
            {
                if (i > 0)
                {
                    x += Gap * s;
                    if (seats[i].Team != seats[i - 1].Team)
                    {
                        HudGlass.Round(new Rect(x + 2.5f * s, mid - 15f * s, Mathf.Max(1f, s), 30f * s), HudGlass.Alpha(HudGlass.Kick, .5f), 0f);
                        x += Divider * s;
                    }
                }
                bool on = i == at;
                var cell = new Rect(x, mid - CellTall * .5f * s, (on ? open : Cell) * s, CellTall * s);
                HudGlass.Round(cell, on ? Cream : HudGlass.Alpha(HudGlass.Ivory, .07f), 4f * s);
                HudGlass.Round(new Rect(cell.x, cell.yMax - 3f * s, cell.width, 3f * s), seats[i].Team == Teams.Black ? HudGlass.Theirs : HudGlass.Ours, 1.5f * s);
                HudGlass.Image(new Rect(cell.x + (on ? 10f : 7f) * s, cell.y + 6.5f * s, Icon * s, Icon * s), HudGlass.ChessIcon(seats[i].Piece, seats[i].Team == Teams.Black ? 1 : 0));
                if (on)
                {
                    float tx = cell.x + (10f + Icon + 9f) * s, room = cell.xMax - 10f * s - tx;
                    HudGlass.Text(new Rect(tx, cell.y + 3f * s, room, 14f * s), HudGlass.Fit(now, room, 11f * s), HudGlass.Body, 11f * s, InkSoft, TextAnchor.MiddleLeft, true);
                    HudGlass.Text(new Rect(tx, cell.y + 17f * s, room, 22f * s), HudGlass.Fit(name, room, 18f * s), HudGlass.Body, 18f * s, Ink, TextAnchor.MiddleLeft, true);
                }
                x += cell.width;
            }
            HudGlass.Image(new Rect(x + 9f * s, mid - 7f * s, 9f * s, 14f * s), HudGlass.Arrow(true, 14f * s), 1f, 1f, 0f, ScaleMode.StretchToFill);
            HudGlass.KeyCap(new Rect(x + 26f * s, mid - Key * .5f * s, Key * s, Key * s), "D", s, 13f);
        }
    }
}
