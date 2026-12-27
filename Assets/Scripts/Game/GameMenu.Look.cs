using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Game
{
    // R1157: the Esc menu's look - the lobby's walnut panel and flat buttons (NetworkHud.uss .fb: the same colours, the same lift
    // under the pointer and the same press), laid out at 1280 x 720 as the lobby is.
    // Every length here is in those units and is multiplied out to whole pixels before it is drawn (no GUI.matrix): the letters are
    // made at the size they are seen, so they are as sharp at 1440p as at 720p.
    public sealed partial class GameMenu
    {
        const float MatchDim = .55f, YardDim = .5f;

        static Color C(byte r, byte g, byte b, float a = 1f) { Color c = new Color32(r, g, b, 255); c.a = a; return c; }
        static readonly Color White = C(255, 247, 234), Soft = C(214, 190, 150), Gold = C(209, 162, 74), GoldText = C(233, 188, 99),
            Walnut = C(43, 30, 21, .98f), Row = C(31, 23, 17), Edge = C(92, 69, 48), CreamPlate = C(249, 226, 178), CreamInk = C(54, 31, 17),
            WarnEdge = C(150, 72, 60), WarnText = C(255, 201, 190), LiveText = C(255, 180, 168), LiveDot = C(255, 107, 89);

        // A button's colours: at rest, under the pointer, held down; its edge at rest and under the pointer; its words; and off.
        sealed class Look
        {
            public Color Fill, Over, Down, Rim, RimOver, Ink, OffFill, OffRim, OffInk;
        }
        static readonly Look GoldLook = new Look
        {
            Fill = Gold, Over = C(223, 177, 88), Down = C(233, 188, 99), Rim = Gold, RimOver = C(240, 211, 149), Ink = C(44, 27, 14),
            OffFill = C(58, 46, 30, .96f), OffRim = C(104, 85, 54), OffInk = C(198, 176, 138)
        };
        static readonly Look WoodLook = new Look
        {
            Fill = C(64, 41, 24, .96f), Over = C(91, 60, 37, .96f), Down = C(107, 73, 46, .96f), Rim = C(154, 123, 84), RimOver = C(234, 223, 183), Ink = White,
            OffFill = C(48, 33, 22, .94f), OffRim = C(92, 74, 52), OffInk = C(150, 134, 112)
        };
        static readonly Look RedLook = new Look
        {
            Fill = C(106, 32, 26, .98f), Over = C(128, 44, 36, .98f), Down = C(142, 54, 45, .98f), Rim = C(140, 58, 48), RimOver = C(191, 120, 106), Ink = Color.white,
            OffFill = C(62, 30, 25, .96f), OffRim = C(78, 66, 54), OffInk = C(150, 134, 112)
        };

        // How far a button is into its hover and its press (0..1), carried from frame to frame.
        sealed class Touch { public float Over, Down; public bool Pointer; public int Frame = -1; }
        readonly Dictionary<string, Touch> pressed = new Dictionary<string, Touch>();
        const float TouchTime = .12f, ShowTime = .14f;

        // One unit in pixels, the panel's corner on the screen, and how far the menu has come up (0..1).
        float u = 1f, shown;
        Vector2 at;
        int shownFrame;
        GUIStyle letters;
        readonly Dictionary<(string text, int size, int wide), string[]> broken = new Dictionary<(string, int, int), string[]>();

        // ---------- shapes ----------

        Color Faded(Color c) { c.a *= shown; return c; }

        // A rectangle of the panel on the screen, its sides on whole pixels.
        Rect Place(float x, float y, float w, float h)
        {
            float left = Mathf.Round(at.x + x * u), top = Mathf.Round(at.y + y * u);
            return new Rect(left, top, Mathf.Round(at.x + (x + w) * u) - left, Mathf.Round(at.y + (y + h) * u) - top);
        }

        static bool Painting => Event.current.type == EventType.Repaint;

        void Fill(Rect r, Color colour, float radius) => Fill(r, colour, radius, radius);

        void Fill(Rect r, Color colour, float above, float below)
        {
            if (!Painting || colour.a <= 0f) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Faded(colour), Vector4.zero, new Vector4(above, above, below, below) * u);
        }

        void Rim(Rect r, Color colour, float radius, float wide = 1f)
        {
            if (!Painting || colour.a <= 0f) return;
            float k = radius * u, line = Mathf.Max(1f, Mathf.Round(wide * u));
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Faded(colour), new Vector4(line, line, line, line), new Vector4(k, k, k, k));
        }

        void Plate(Rect r, Color fill, Color edge, float radius, float line = 1f)
        {
            Fill(r, fill, radius);
            Rim(r, edge, radius, line);
        }

        // The panel: a soft shade falling under it, then the walnut.
        void Panel(float w, float h, Color edge)
        {
            var r = Place(0f, 0f, w, h);
            for (int i = 6; i >= 1; i--)
            {
                float out_ = i * 4f * u;
                Fill(new Rect(r.x - out_, r.y - out_ + 12f * u, r.width + out_ * 2f, r.height + out_ * 2f), new Color(0f, 0f, 0f, .07f), 6f + i * 4f);
            }
            Plate(r, Walnut, edge, 6f);
        }

        void Line(float x, float y, float w) => Fill(Place(x, y, w, 1f), Edge, 0f);

        // The whole screen darker, as much as `amount` looks in a picture editor (the project draws in linear space).
        void Shade(float amount)
        {
            if (!Painting) return;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                            new Color(0f, 0f, 0f, amount * shown), 0f, 0f);   // (IMGUI blends by the eye's scale, so no StageKit.Darkening)
        }

        // ---------- letters ----------

        // BoldAndItalic asks for a title: the title face, which is black and leans by itself (R1203).
        GUIStyle Letters(string text, float size, FontStyle face, TextAnchor anchor)
        {
            if (letters == null) letters = new GUIStyle { wordWrap = false, richText = false, clipping = TextClipping.Overflow };
            var title = face == FontStyle.BoldAndItalic ? RuntimePanels.DisplayFaceFor(text) : null;
            letters.font = title != null ? title : RuntimePanels.KoreanFont;
            letters.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * u));
            letters.fontStyle = title != null ? FontStyle.Normal : face;
            letters.alignment = anchor;
            return letters;
        }

        static readonly GUIContent measured = new GUIContent();

        float Wide(string text, float size, FontStyle face)
        {
            measured.text = text;
            return Letters(text, size, face, TextAnchor.MiddleLeft).CalcSize(measured).x / u;
        }

        // One line in a box; words too long for it (another language) are drawn smaller, down to 60%.
        void Say(string text, Rect r, float size, FontStyle face, Color colour, TextAnchor anchor)
        {
            if (!Painting || string.IsNullOrEmpty(text)) return;
            float wide = Wide(text, size, face) * u;
            if (wide > r.width && r.width > 1f) size *= Mathf.Max(.6f, r.width / wide);
            var style = Letters(text, size, face, anchor);
            style.normal.textColor = Faded(colour);
            style.Draw(r, text, false, false, false, false);
        }

        // Words broken between words into lines no wider than `wide` (Chinese, which has no spaces, between letters).
        string[] Lines(string text, float size, FontStyle face, float wide)
        {
            var key = (text ?? "", Mathf.RoundToInt(size * u * 10f), Mathf.RoundToInt(wide * u));
            if (broken.TryGetValue(key, out var known)) return known;
            if (broken.Count > 64) broken.Clear();
            var lines = new List<string>();
            string line = "";
            foreach (string word in (text ?? "").Split(' '))
            {
                string longer = line == "" ? word : line + " " + word;
                if (Wide(longer, size, face) <= wide) { line = longer; continue; }
                if (line != "") lines.Add(line);
                line = "";
                foreach (char c in word)
                {
                    if (line != "" && Wide(line + c, size, face) > wide) { lines.Add(line); line = ""; }
                    line += c;
                }
            }
            if (line != "") lines.Add(line);
            return broken[key] = lines.ToArray();
        }

        // ---------- presses ----------

        Touch TouchOf(string id, bool pointer, bool held)
        {
            if (!pressed.TryGetValue(id, out var t)) pressed[id] = t = new Touch();
            if (!Painting || t.Frame == Time.frameCount) return t;
            t.Frame = Time.frameCount;
            float step = Time.unscaledDeltaTime / TouchTime;
            if (pointer && !t.Pointer && GUIUtility.hotControl == 0) MenuSound.Play(MenuSound.Kind.Hover);
            t.Pointer = pointer;
            t.Over = Mathf.MoveTowards(t.Over, pointer ? 1f : 0f, step);
            t.Down = Mathf.MoveTowards(t.Down, held && pointer ? 1f : 0f, step * 1.6f);
            return t;
        }

        // A press on `r`: true on the frame it is let go over it. `touch` is how far its hover and press have come.
        bool Press(string id, Rect r, MenuSound.Kind sound, out Touch touch)
        {
            int control = GUIUtility.GetControlID(id.GetHashCode(), FocusType.Passive);
            var e = Event.current;
            bool pointer = r.Contains(e.mousePosition), hit = false;
            switch (e.GetTypeForControl(control))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && pointer && GUIUtility.hotControl == 0) { GUIUtility.hotControl = control; e.Use(); }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != control) break;
                    GUIUtility.hotControl = 0;
                    hit = pointer;
                    e.Use();
                    break;
            }
            touch = TouchOf(id, pointer, GUIUtility.hotControl == control);
            if (hit) MenuSound.Play(sound);
            return hit;
        }

        // The lobby's flat button: up two under the pointer, a little smaller and brighter while held.
        bool Button(string id, float x, float y, float w, float h, string text, Look look, float size, MenuSound.Kind sound = MenuSound.Kind.Click, bool on = true)
        {
            var r = Place(x, y, w, h);
            if (!on)
            {
                Plate(r, look.OffFill, look.OffRim, 6f);
                Say(text, Inside(r), size, FontStyle.Bold, look.OffInk, TextAnchor.MiddleCenter);
                return false;
            }
            bool hit = Press(id, r, sound, out var t);
            var face = Moved(r, t);
            Plate(face, Color.Lerp(Color.Lerp(look.Fill, look.Over, t.Over), look.Down, t.Down), Color.Lerp(look.Rim, look.RimOver, t.Over), 6f);
            Say(text, Inside(face), size, FontStyle.Bold, look.Ink, TextAnchor.MiddleCenter);
            return hit;
        }

        Rect Inside(Rect r) => new Rect(r.x + 12f * u, r.y, r.width - 24f * u, r.height);

        Rect Moved(Rect r, Touch t)
        {
            float up = 2f * u * t.Over * (1f - t.Down), less = .01f * t.Down;
            return new Rect(r.x + r.width * less, r.y - up + r.height * less, r.width * (1f - 2f * less), r.height * (1f - 2f * less));
        }

        // The round check of the user's sketch (R918): a gold ring, its heart filled when on.
        bool RoundCheck(string id, float x, float y, float w, string text, bool on)
        {
            const float h = 30f, ring = 20f;
            float words = Mathf.Min(w - ring - 10f, Wide(text, 15f, FontStyle.Bold));
            bool hit = Press(id, Place(x, y, ring + 10f + words, h), MenuSound.Kind.Toggle, out var t);
            var r = Place(x, y + (h - ring) * .5f, ring, ring);
            Plate(r, new Color(0f, 0f, 0f, .25f), Color.Lerp(on ? GoldText : Soft, White, t.Over * .6f), ring * .5f, 2f);
            if (on) Fill(Place(x + 5f, y + (h - ring) * .5f + 5f, 10f, 10f), GoldText, 5f);
            Say(text, Place(x + ring + 10f, y, w - ring - 10f, h), 15f, FontStyle.Bold, on ? White : Color.Lerp(Soft, White, t.Over), TextAnchor.MiddleLeft);
            return hit;
        }

        // A mode's tile: its crowned crest, lit as on the mode screen's card (the user 2026-12-24: "연습장 여기 이 로고로 가는 게 좋을 듯";
        // the lobby film's first frame before), over its name; the picked one cream with a gold edge.
        const float TileTall = 130f, TilePicture = 94f;
        static readonly Color CrestWall = C(44, 25, 14);   // the mode screen's card (.ms-card)

        bool ModeTile(string id, float x, float y, float w, string name, CrestPicture crest, bool on)
        {
            var r = Place(x, y, w, TileTall);
            Touch t = null;
            bool hit = Press(id, r, MenuSound.Kind.Toggle, out t);
            var face = on ? r : Moved(r, t);
            float line = Mathf.Max(1f, Mathf.Round((on ? 2f : 1f) * u)), foot = Mathf.Round(TilePicture * u);
            // The two halves side by side, not one over the other: the cream would show through the crest while the menu comes up.
            Fill(new Rect(face.x, face.y, face.width, foot), CrestWall, 4f, 0f);
            Fill(new Rect(face.x, face.y + foot, face.width, face.height - foot), on ? CreamPlate : Color.Lerp(Row, WoodLook.Fill, t.Over), 0f, 4f);
            var top = new Rect(face.x + line, face.y + line, face.width - line * 2f, foot - line);
            var picture = Painting ? crest.For(Mathf.RoundToInt(top.width), Mathf.RoundToInt(top.height), on, t.Over) : null;
            if (picture != null)
            {
                var was = GUI.color;
                GUI.color = Faded(Color.white);
                GUI.DrawTexture(top, picture, picture is RenderTexture ? ScaleMode.StretchToFill : ScaleMode.ScaleToFit, true);
                GUI.color = was;
            }
            Rim(face, on ? GoldText : Color.Lerp(Edge, WoodLook.RimOver, t.Over), 4f, on ? 2f : 1f);
            Say(name, new Rect(face.x + 8f * u, face.y + foot, face.width - 16f * u, face.height - foot), 16f, FontStyle.Bold, on ? CreamInk : White, TextAnchor.MiddleCenter);
            return hit && !on;
        }

        readonly Dictionary<string, CrestPicture> crests = new Dictionary<string, CrestPicture>();

        CrestPicture Crest(string mode) => crests.TryGetValue(mode, out var crest) ? crest : crests[mode] = new CrestPicture(mode);

        void LateUpdate()
        {
            if (open) foreach (var crest in crests.Values) crest.Tick();
        }

        // A size to pick ("5 대 5"), beside the others; one the party does not fit in is off.
        bool SizeChip(string id, float x, float y, float w, float h, string text, bool on, bool fits)
        {
            var r = Place(x, y, w, h);
            if (!fits)
            {
                Plate(r, WoodLook.OffFill, WoodLook.OffRim, 4f);
                Say(text, Inside(r), 15f, FontStyle.Bold, WoodLook.OffInk, TextAnchor.MiddleCenter);
                return false;
            }
            bool hit = Press(id, r, MenuSound.Kind.Toggle, out var t);
            var face = on ? r : Moved(r, t);
            Plate(face, on ? CreamPlate : Color.Lerp(Row, WoodLook.Fill, t.Over), on ? GoldText : Color.Lerp(Edge, WoodLook.RimOver, t.Over), 4f, on ? 2f : 1f);
            Say(text, Inside(face), 15f, FontStyle.Bold, on ? CreamInk : White, TextAnchor.MiddleCenter);
            return hit && !on;
        }
    }
}
