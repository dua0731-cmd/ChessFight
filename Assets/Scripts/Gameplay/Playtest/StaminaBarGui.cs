using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // The stamina gauge at the bottom middle of the screen. Every piece has the same bar; only the chess symbol on its
    // left changes, showing the piece the player is now (♟♞♝♜♛♚). No numbers and no ticks: cream from 60 %, amber to
    // 25 %, red and blinking below. The offline playtest draws it for its own pawn (PlaytestSpawner); a match draws the
    // same one for this PC's pawn (MatchStaminaBar, R514), where the playtest is switched off; the tutorial too.
    // R1185 (dy 12-28, "비스듬한 호두나무"): a leaning bar with a dark rim and a thin cut every eighth, the piece's own icon in
    // front of it (HudGlass.ChessIcon, the name tags' drawing). Laid out on the canvas's 1280 x 720 and scaled by the
    // screen's height. (R1010's rounded bar with Windows' chess symbol before it.)
    public static class StaminaBarGui
    {
        // Sizes on the 720 px canvas.
        const float IconWidth = 20f, IconHeight = 25.4f, BarWidth = 235f, BarHeight = 12f, Gap = 8f, FromBottom = 25f, Cuts = 8f;

        static readonly Color Cream = new Color(255 / 255f, 240 / 255f, 208 / 255f);
        static readonly Color Amber = new Color(255 / 255f, 184 / 255f, 48 / 255f);
        static readonly Color Red = new Color(236 / 255f, 74 / 255f, 52 / 255f);

        /// <summary>Draws the gauge from OnGUI. <paramref name="stamina"/> is 0..1; <paramref name="label"/> is kept for the
        /// callers. <paramref name="team"/> 1: the black pieces' icon.</summary>
        public static void Draw(float stamina, GUIStyle label, PieceKind piece = PieceKind.Pawn, int team = 0)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            stamina = Mathf.Clamp01(stamina);
            float s = HudGlass.Scale;
            HudRows.Up("stamina", HudRows.Stamina, (FromBottom + (BarHeight - IconHeight) * .5f) * s, IconHeight * s);   // R1174: nothing over it
            float all = (IconWidth + Gap + BarWidth) * s, x = (Screen.width - all) * .5f;
            var bar = new Rect(x + (IconWidth + Gap) * s, Screen.height - (FromBottom + BarHeight) * s, BarWidth * s, BarHeight * s);
            var color = stamina >= .6f ? Cream : stamina >= .25f ? Amber : Red;
            // Below a quarter the fill and the icon blink (0.35 s on, 0.35 s dimmed).
            bool dim = stamina < .25f && Mathf.Repeat(Time.unscaledTime, .7f) >= .35f;
            if (dim) color.a = .4f;
            HudGlass.Gauge(bar, stamina, color, s, bar.width / Cuts);
            HudGlass.Piece(new Rect(x, bar.center.y - IconHeight * .5f * s, IconWidth * s, IconHeight * s), piece, team, s, dim ? .5f : 1f);
        }
    }
}
