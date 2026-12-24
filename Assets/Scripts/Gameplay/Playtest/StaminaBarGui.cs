using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // The stamina gauge at the bottom middle of the screen. Every piece has the same bar; only the chess symbol on its
    // left changes, showing the piece the player is now (♟♞♝♜♛♚). No numbers and no ticks: cream from 60 %, amber to
    // 25 %, red and blinking below. The offline playtest draws it for its own pawn (PlaytestSpawner); a match draws the
    // same one for this PC's pawn (MatchStaminaBar, R514), where the playtest is switched off; the tutorial too.
    // R1010 (user 12-05 with a picture, on the Pawn Rush HUD canvas "A안 3차": "기력은 이걸로 하자"): the navy boxes with
    // cream brackets (11-11, mockup "C · 꺾쇠 모서리") gave way to the picture's look - the symbol white with a dark edge,
    // then one long rounded bar: a dark border, a dark track, the fill rounded inside it. Laid out on the canvas's
    // 1280 x 720 (symbol 18 x 24, bar 226 x 12, 8 apart, 30 px over the bottom) and scaled by the screen's height.
    public static class StaminaBarGui
    {
        // Sizes on the 720 px canvas.
        const float SymbolWidth = 18f, SymbolHeight = 24f, BarWidth = 226f, BarHeight = 12f, Gap = 8f, Border = 2f, FromBottom = 30f;

        static readonly Color Cream = new Color(246 / 255f, 233 / 255f, 204 / 255f);
        static readonly Color Amber = new Color(242 / 255f, 169 / 255f, 59 / 255f);
        static readonly Color Red = new Color(224 / 255f, 65 / 255f, 47 / 255f);
        static readonly Color Symbol = new Color(248 / 255f, 244 / 255f, 236 / 255f);
        static readonly Color Rim = new Color(22 / 255f, 18 / 255f, 14 / 255f, .92f);
        static readonly Color Track = new Color(34 / 255f, 29 / 255f, 24 / 255f, .85f);

        static Font symbols;
        static bool symbolsTried;
        static GUIStyle glyphStyle, fallbackStyle;

        /// <summary>Draws the gauge from OnGUI. <paramref name="stamina"/> is 0..1; <paramref name="label"/> gives the
        /// Korean font for a PC without a chess symbol font.</summary>
        public static void Draw(float stamina, GUIStyle label, PieceKind piece = PieceKind.Pawn)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            stamina = Mathf.Clamp01(stamina);
            float s = HudGlass.Scale;
            HudRows.Up("stamina", HudRows.Stamina, (FromBottom + (BarHeight - SymbolHeight) * .5f) * s, SymbolHeight * s);   // R1174: nothing over it
            float symbolWidth = SymbolWidth * s, width = BarWidth * s, height = BarHeight * s, gap = Gap * s;
            float x = (Screen.width - (symbolWidth + gap + width)) * .5f;
            var bar = new Rect(x + symbolWidth + gap, Screen.height - FromBottom * s - height, width, height);
            var symbolRect = new Rect(x, bar.center.y - SymbolHeight * s * .5f, symbolWidth, SymbolHeight * s);

            var color = stamina >= .6f ? Cream : stamina >= .25f ? Amber : Red;
            // Below a quarter the fill and the symbol blink (0.35 s on, 0.35 s dimmed).
            if (stamina < .25f && Mathf.Repeat(Time.unscaledTime, .7f) >= .35f) color.a = .4f;

            var old = GUI.color;
            float radius = height * .5f, border = Mathf.Max(1f, Border * s);
            // a soft shadow under it, the track, the dark border, the rounded fill inside
            HudGlass.Round(new Rect(bar.x, bar.y + s, bar.width, bar.height), new Color(0f, 0f, 0f, .3f), radius);
            HudGlass.Round(bar, Track, radius);
            var inner = new Rect(bar.x + border, bar.y + border, bar.width - 2f * border, bar.height - 2f * border);
            if (stamina > 0f) HudGlass.Round(new Rect(inner.x, inner.y, inner.width * stamina, inner.height), color, inner.height * .5f);
            HudGlass.Round(bar, Rim, radius, border);
            GUI.color = old;
            Glyph(symbolRect, piece, label, stamina < .25f ? color : Symbol, s);
        }

        // The piece's chess symbol from Windows' symbol font, white with a dark edge; its Korean name where no such font
        // is found.
        static void Glyph(Rect r, PieceKind piece, GUIStyle label, Color color, float s)
        {
            string symbol = SymbolOf(piece);
            if (!symbolsTried)
            {
                symbolsTried = true;
                try { symbols = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Symbol", "Arial Unicode MS", "DejaVu Sans" }, 64); }
                catch (System.Exception) { symbols = null; }
            }
            bool has = symbols != null && symbols.HasCharacter(symbol[0]);
            var style = has ? GlyphStyle() : FallbackStyle(label);
            style.fontSize = Mathf.RoundToInt((has ? 20f : 11f) * s);
            string text = has ? symbol : Name(piece);
            // The symbol sits a little low in its line; lift it to the bar's middle.
            var place = has ? new Rect(r.x, r.y - 1f * s, r.width, r.height) : r;
            var old = GUI.color;
            // the dark edge all round, and a drop under it
            float e = Mathf.Max(1f, .9f * s);
            style.normal.textColor = Color.white;
            GUI.color = new Color(0f, 0f, 0f, .9f * color.a);
            GUI.Label(new Rect(place.x, place.y + 1.5f * s, place.width, place.height), text, style);
            GUI.Label(new Rect(place.x - e, place.y, place.width, place.height), text, style);
            GUI.Label(new Rect(place.x + e, place.y, place.width, place.height), text, style);
            GUI.Label(new Rect(place.x, place.y - e, place.width, place.height), text, style);
            GUI.Label(new Rect(place.x, place.y + e, place.width, place.height), text, style);
            GUI.color = color;
            GUI.Label(place, text, style);
            GUI.color = old;
        }

        static GUIStyle GlyphStyle()
        {
            if (glyphStyle == null)
                glyphStyle = new GUIStyle { font = symbols, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            return glyphStyle;
        }

        static GUIStyle FallbackStyle(GUIStyle label)
        {
            if (fallbackStyle == null)
                fallbackStyle = new GUIStyle(label ?? GUIStyle.none) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = false, clipping = TextClipping.Overflow };
            return fallbackStyle;
        }

        static string SymbolOf(PieceKind piece)
        {
            switch (piece)
            {
                case PieceKind.King: return "♚";
                case PieceKind.Queen: return "♛";
                case PieceKind.Rook: return "♜";
                case PieceKind.Bishop: return "♝";
                case PieceKind.Knight: return "♞";
                default: return "♟";
            }
        }

        static string Name(PieceKind piece)
        {
            switch (piece)
            {
                case PieceKind.King: return Loc.T("킹");
                case PieceKind.Queen: return Loc.T("퀸");
                case PieceKind.Rook: return Loc.T("룩");
                case PieceKind.Bishop: return Loc.T("비숍");
                case PieceKind.Knight: return Loc.T("나이트");
                default: return Loc.T("폰");
            }
        }
    }
}
