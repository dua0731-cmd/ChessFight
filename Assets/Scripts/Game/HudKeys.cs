using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// R1185: a race's controls as one row at the bottom middle, over the stamina bar, instead of a column that stood beside the skills
    /// for the whole match: it is there at the start and through the first course, then it goes. The keys are the settings' own.
    /// Sword Fight's few controls stand left of its tiles (SwordFightMatch.Glass.cs) with the same marks (Marks).
    /// </summary>
    public static class HudKeys
    {
        const float Tall = 33f, Foot = 62f, KeySize = 18f, Pad = 14f, Apart = 15f, FadeSeconds = .35f;
        /// <summary>Where nobody says how far the player has come (a course on its own, the yard): up for so long.</summary>
        const float AloneSeconds = 22f;

        static int saidFrame = -10, drawnFrame = -10;
        static bool said;
        static float shown, beganAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            saidFrame = drawnFrame = -10;
            said = false;
            shown = 0f;
        }

        /// <summary>Said every frame by who knows how far this player has come: whether the row is wanted.</summary>
        public static void Want(bool on)
        {
            said = on;
            saidFrame = Time.frameCount;
        }

        static readonly (GameKey key, string word)[] Race = { (GameKey.Jump, "점프"), (GameKey.Shove, "다이빙"), (GameKey.Grab, "잡기"), (GameKey.Sprint, "질주") };

        /// <summary>Pawn Rush's row, from OnGUI's repaint.</summary>
        public static void PawnRush(float s) => Row(Race, s);

        /// <summary>The marks of one control's keys side by side in the rect: a drawn mouse with its button lit (held: strokes over it) or
        /// key caps, as the settings bind them. Returns how wide they are; drawn only when <paramref name="show"/>.</summary>
        public static float Marks(GameKey[] keys, bool hold, Rect r, float s, bool show)
        {
            float x = 0f, cap = 17f * s;
            // (the controller, R1233: caps only, and one stick for the four ways)
            if (GamePad.Showing && keys.Length > 0 && keys[0] == GameKey.Forward)
            {
                float stick = Mathf.Max(cap, HudGlass.Width(GamePad.StickName, HudGlass.Body, 9.6f * s, true) + 9f * s);
                if (show) HudGlass.KeyCap(new Rect(r.x, r.center.y - cap * .5f, stick, cap), GamePad.StickName, s, 9.6f);
                return stick;
            }
            for (int i = 0; i < keys.Length; i++)
            {
                var code = Code(keys[i]);
                if (i > 0) x += 2f * s;
                if (code == KeyCode.Mouse0 || code == KeyCode.Mouse1)
                {
                    float w = 14f * s, body = w * 26f / 18f, tall = hold ? w * 34f / 18f : body;
                    if (show)
                        HudGlass.Image(new Rect(r.x + x, Mathf.Round(r.center.y + body * .5f - tall), w, tall),
                                       hold ? HudGlass.HoldMouse(code == KeyCode.Mouse1, tall) : HudGlass.Mouse(code == KeyCode.Mouse1, tall), 1f, 1f, 0f, ScaleMode.StretchToFill);
                    x += w;
                    continue;
                }
                string name = GameSettings.KeyCap(keys[i]);
                float wide = Mathf.Max(cap, HudGlass.Width(name, HudGlass.Body, 9.6f * s, true) + 9f * s);
                if (show) HudGlass.KeyCap(new Rect(r.x + x, r.center.y - cap * .5f, wide, cap), name, s, 9.6f);
                x += wide;
            }
            return x;
        }

        /// <summary>The mouse button this control is on: 1 the left, 2 the right, 0 none (a key, another button, the controller).</summary>
        public static int MouseButton(GameKey action)
        {
            var code = Code(action);
            return code == KeyCode.Mouse0 ? 1 : code == KeyCode.Mouse1 ? 2 : 0;
        }

        // The key bound, for whether a mouse is drawn for it: none while the controller's buttons are shown.
        static KeyCode Code(GameKey action)
        {
            if (GamePad.Showing) return KeyCode.None;
            var code = GameSettings.Key(action, 0);
            return code != KeyCode.None ? code : GameSettings.Key(action, 1);
        }

        // Laid out twice: once to know how wide it is, once to draw.
        static void Row((GameKey key, string word)[] items, float s)
        {
            float alpha = Alpha();
            if (alpha <= 0f) return;
            var was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, was.a * alpha);
            draw = false;
            at = 0f;
            All(items, s);
            float wide = at - Apart * s + 2f * Pad * s;
            y = HudRows.Up("keys", HudRows.Keys, Foot * s, Tall * s, wide);
            var r = new Rect((Screen.width - wide) * .5f, y, wide, Tall * s);
            HudGlass.Dusk(r, 7f * s, 3f * s, .4f);
            HudGlass.Plate(r, HudGlass.Wood.Ebony, s);
            draw = true;
            at = r.x + Pad * s;
            All(items, s);
            GUI.color = was;
        }

        static void All((GameKey key, string word)[] items, float s)
        {
            if (GamePad.Showing) Cap(GamePad.StickName, s, 6f);
            else
            {
                Cap(GameKey.Forward, s, 2f);
                Cap(GameKey.Left, s, 2f);
                Cap(GameKey.Back, s, 2f);
                Cap(GameKey.Right, s, 6f);
            }
            Word("이동", s);
            foreach (var (key, word) in items)
            {
                Cap(key, s, 6f);
                Word(word, s);
            }
        }

        static float Alpha()
        {
            int frame = Time.frameCount;
            if (frame > drawnFrame + 90) { beganAt = Time.unscaledTime; shown = 0f; }
            if (frame != drawnFrame)
            {
                bool on = saidFrame >= frame - 1 ? said : Time.unscaledTime - beganAt < AloneSeconds;
                shown = Mathf.MoveTowards(shown, on ? 1f : 0f, Mathf.Min(.1f, Time.unscaledDeltaTime) / FadeSeconds);
                drawnFrame = frame;
            }
            return shown;
        }

        static bool draw;
        static float at, y;

        static void Cap(GameKey action, float s, float after)
        {
            var code = Code(action);
            if (code == KeyCode.Mouse0 || code == KeyCode.Mouse1)
            {
                float w = 13f * s, tall = 18.8f * s;
                if (draw) HudGlass.Image(new Rect(at, y + (Tall * s - tall) * .5f, w, tall), HudGlass.Mouse(code == KeyCode.Mouse1, tall), 1f, 1f, 0f, ScaleMode.StretchToFill);
                at += w + after * s;
                return;
            }
            Cap(GameSettings.KeyCap(action), s, after);
        }

        static void Cap(string cap, float s, float after)
        {
            float h = KeySize * s, top = y + (Tall * s - h) * .5f;
            float wide = Mathf.Max(h, HudGlass.Width(cap, HudGlass.Body, 9.6f * s, true) + 10f * s);
            if (draw) HudGlass.KeyCap(new Rect(at, top, wide, h), cap, s, 9.6f);
            at += wide + after * s;
        }

        static void Word(string word, float s)
        {
            string text = Loc.T(word);
            float size = 10.8f * s, wide = HudGlass.Width(text, HudGlass.Body, size, true);
            if (draw) HudGlass.Text(new Rect(at, y, wide + 4f, Tall * s), text, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleLeft, true);
            at += wide + Apart * s;
        }
    }
}
