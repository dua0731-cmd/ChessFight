using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Game
{
    // R1157: the Esc menu's look. R1185 (dy 12-28, "비스듬한 호두나무"): the plates of the match HUD (HudGlass.Wood.cs) - an ebony board under an
    // amber line, leaning buttons of walnut, the one main action gold, leaving red - which rise under the pointer and give when pressed, as
    // the lobby's do (WalnutPlate).
    // Every length here is in units of 1280 x 720 and is multiplied out to whole pixels before it is drawn (no GUI.matrix): the letters are
    // made at the size they are seen, so they are as sharp at 1440p as at 720p.
    public sealed partial class GameMenu
    {
        const float MatchDim = .55f, YardDim = .5f;

        static Color C(byte r, byte g, byte b, float a = 1f) { Color c = new Color32(r, g, b, 255); c.a = a; return c; }
        static readonly Color White = HudGlass.Ivory, Soft = HudGlass.Soft, GoldText = HudGlass.Amber, Edge = C(245, 220, 174, .22f),
            WarnText = C(255, 201, 190), LiveText = C(255, 190, 178), LiveDot = C(255, 107, 89);

        // How far a button is into its hover and its press (0..1), carried from frame to frame.
        sealed class Touch { public float Over, Down, Lit, Fill; public bool Pointer; public int Frame = -1; }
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

        // What HudGlass draws comes up with the menu.
        Color Coming()
        {
            var was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, shown);
            return was;
        }

        // The board: a soft shade falling under it, an amber line along its top (red where something is lost).
        void Panel(float w, float h, bool warn = false)
        {
            if (!Painting) return;
            var r = Place(0f, 0f, w, h);
            var was = Coming();
            HudGlass.Dusk(r, 24f * u, 12f * u, .6f, 0f);
            HudGlass.Plate(r, HudGlass.Wood.Ebony, u, 0f, 1f, 0f);
            GUI.color = was;
            Fill(new Rect(r.x, r.y, r.width, Mathf.Max(2f, Mathf.Round(2.7f * u))), warn ? LiveDot : HudGlass.Amber, 0f);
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

        // BoldAndItalic asks for a title: the title face, which is black and leans by itself (R1204); the rest is the HUD's body font.
        GUIStyle Letters(string text, float size, FontStyle face, TextAnchor anchor)
        {
            if (letters == null)
            {
                letters = new GUIStyle { wordWrap = false, richText = false, clipping = TextClipping.Overflow };
                letters.normal.textColor = Color.white;
            }
            var title = face == FontStyle.BoldAndItalic ? RuntimePanels.DisplayFaceFor(text) : null;
            letters.font = title != null ? title : HudGlass.Body;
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
            var was = GUI.color;
            GUI.color = HudGlass.Lettered(colour, colour.a * shown);
            style.Draw(r, text, false, false, false, false);
            GUI.color = was;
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
        bool Press(string id, Rect r, MenuSound.Kind sound, out Touch touch, float lean = HudGlass.Lean)
        {
            PadFocus.Offer("menu " + id, r, lean, id == "back" || id == "stay");   // R1237
            int control = GUIUtility.GetControlID(id.GetHashCode(), FocusType.Passive);
            var e = Event.current;
            bool pointer = PadFocus.Under("menu " + id, r.Contains(e.mousePosition)), hit = PadFocus.Took("menu " + id);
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
            touch = TouchOf(id, pointer, GUIUtility.hotControl == control || PadFocus.Holds("menu " + id));
            touch.Lit = PadRing.Glow("menu " + id);
            if (hit) MenuSound.Play(sound);
            return hit;
        }

        static bool Bright(HudGlass.Wood wood) => wood == HudGlass.Wood.Gold || wood == HudGlass.Wood.Ivory;

        // A leaning plate that rises a little under the pointer and gives while it is held: its thick side goes and the plate sinks onto
        // where it stood. Returns its face, for what is written on it.
        Rect Plank(Rect r, HudGlass.Wood wood, Touch t, float thick, bool on = true)
        {
            float deep = Mathf.Round(thick * u), up = on ? 1.6f * u * t.Over * (1f - t.Down) : 0f, sunk = on ? Mathf.Round(deep * .8f * t.Down) : 0f;
            var plate = new Rect(r.x, r.y - up + sunk, r.width, r.height - sunk);
            if (Painting)
            {
                var was = Coming();
                HudGlass.Dusk(r, 6f * u, (3f + 1.5f * t.Over) * u, .45f);
                HudGlass.Plate(plate, wood, u, deep - sunk, on ? 1f : .5f);
                if (on && t.Over + t.Lit > 0f)
                    HudGlass.Slant(new Rect(plate.x, plate.y, plate.width, plate.height - deep + sunk), plate, HudGlass.Lean, t.Lit > 0f && !Bright(wood) ? new Color(1f, .77f, .47f, .3f * t.Lit)
                                      : new Color(1f, .95f, .8f, Mathf.Max((Bright(wood) ? .22f : .12f) * t.Over * (1f - .6f * t.Down), .46f * t.Lit)));
                if (on && t.Fill > 0f)   // B held (GamePad.HeldToCancel)
                {
                    var face = new Rect(plate.x, plate.y, plate.width, plate.height - deep + sunk);
                    HudGlass.Slant(new Rect(face.x, face.y, face.width * t.Fill, face.height), face, HudGlass.Lean, new Color(1f, .75f, .51f, .24f));
                }
                GUI.color = was;
            }
            return new Rect(plate.x, plate.y, plate.width, plate.height - deep + sunk);
        }

        static readonly Touch Still = new Touch();

        bool Button(string id, float x, float y, float w, float h, string text, HudGlass.Wood wood, float size, MenuSound.Kind sound = MenuSound.Kind.Click, bool on = true)
        {
            var r = Place(x, y, w, h);
            float thick = wood == HudGlass.Wood.Gold ? 4.4f : 3.2f;
            if (!on)
            {
                Say(text, Inside(Plank(r, HudGlass.Wood.Walnut, Still, thick, false)), size, FontStyle.Bold, HudGlass.Alpha(Soft, .6f), TextAnchor.MiddleCenter);
                return false;
            }
            bool hit = Press(id, r, sound, out var t);
            Say(text, Inside(Plank(r, wood, t, thick)), size, wood == HudGlass.Wood.Gold ? FontStyle.BoldAndItalic : FontStyle.Bold, Bright(wood) ? HudGlass.Ink : White, TextAnchor.MiddleCenter);
            return hit;
        }

        Rect Inside(Rect r) => new Rect(r.x + 14f * u, r.y, r.width - 28f * u, r.height);

        // The controller's light on what is no leaning plate (R1237), under its words.
        void Glowing(Rect r, Touch t)
        {
            if (!Painting || t.Lit <= 0f) return;
            var was = Coming();
            HudGlass.Slant(r, 0f, new Color(1f, .8f, .5f, .24f * t.Lit));
            GUI.color = was;
        }

        // The check of the user's sketch (R918): amber with its mark when on.
        bool Check(string id, float x, float y, float w, string text, bool on)
        {
            const float h = 28f, box = 17f;
            float words = Mathf.Min(w - box - 10f, Wide(text, 12.6f, FontStyle.Bold));
            bool hit = Press(id, Place(x, y, box + 10f + words, h), MenuSound.Kind.Toggle, out var t, 0f);
            Glowing(Place(x - 5f, y, box + 20f + words, h), t);
            if (Painting)
            {
                var r = Place(x + 2f, y + (h - box) * .5f, box, box);
                var was = Coming();
                HudGlass.Framed(r, on ? HudGlass.Wood.Gold : HudGlass.Wood.Ebony, on ? HudGlass.Amber : Color.Lerp(HudGlass.Alpha(HudGlass.Cream, .6f), Color.white, t.Over), 1.3f * u, u);
                if (on) HudGlass.Sign(new Rect(r.x + r.width * .1f, r.y + r.height * .1f, r.width * .8f, r.height * .8f), HudGlass.Mark.Check, HudGlass.Ink);
                GUI.color = was;
            }
            Say(text, Place(x + box + 12f, y, w - box - 12f, h), 12.6f, FontStyle.Bold, on ? White : Color.Lerp(Soft, White, t.Over), TextAnchor.MiddleLeft);
            return hit;
        }

        // A mode's tile: its crowned crest, lit as on the mode screen's card (the user 2026-12-24: "연습장 여기 이 로고로 가는 게 좋을 듯";
        // the lobby film's first frame before), over its name; the picked one ivory in an amber frame.
        const float TileTall = 112f, TilePicture = 82f;
        static readonly Color CrestWall = C(44, 25, 14);   // the mode screen's card (.ms-card)

        bool ModeTile(string id, float x, float y, float w, string name, CrestPicture crest, bool on)
        {
            var r = Place(x, y, w, TileTall);
            Touch t = null;
            bool hit = Press(id, r, MenuSound.Kind.Toggle, out t, 0f);
            float up = on ? 0f : 1.6f * u * t.Over * (1f - t.Down);
            var face = new Rect(r.x, r.y - up, r.width, r.height);
            float line = Mathf.Max(1f, Mathf.Round((on ? 2f : 1f) * u)), foot = Mathf.Round(TilePicture * u);
            if (Painting)
            {
                var was = Coming();
                HudGlass.Dusk(r, 6f * u, 3f * u, .45f, 0f);
                GUI.color = was;
            }
            // The two halves side by side, not one over the other: the cream would show through the crest while the menu comes up.
            Fill(new Rect(face.x, face.y, face.width, foot), CrestWall, 0f);
            if (Painting)
            {
                var was = Coming();
                HudGlass.Plate(new Rect(face.x, face.y + foot, face.width, face.height - foot), on ? HudGlass.Wood.Ivory : HudGlass.Wood.Walnut, u, 0f, 1f, 0f);
                GUI.color = was;
            }
            var top = new Rect(face.x + line, face.y + line, face.width - line * 2f, foot - line);
            var picture = Painting ? crest.For(Mathf.RoundToInt(top.width), Mathf.RoundToInt(top.height), on, t.Over) : null;
            if (picture != null)
            {
                var was = GUI.color;
                GUI.color = Faded(Color.white);
                GUI.DrawTexture(top, picture, picture is RenderTexture ? ScaleMode.StretchToFill : ScaleMode.ScaleToFit, true);
                GUI.color = was;
            }
            Glowing(face, t);
            Rim(face, on ? GoldText : HudGlass.Alpha(HudGlass.Cream, Mathf.Lerp(.35f, .9f, t.Over)), 0f, on ? 2f : 1f);
            Say(name, new Rect(face.x + 8f * u, face.y + foot, face.width - 16f * u, face.height - foot), 14f, FontStyle.Bold, on ? HudGlass.Ink : White, TextAnchor.MiddleCenter);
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
                Say(text, Inside(Plank(r, HudGlass.Wood.Ebony, Still, 0f, false)), 13f, FontStyle.Bold, HudGlass.Alpha(Soft, .5f), TextAnchor.MiddleCenter);
                return false;
            }
            bool hit = Press(id, r, MenuSound.Kind.Toggle, out var t);
            if (on && Painting)
            {
                var was = Coming();
                HudGlass.Framed(r, HudGlass.Wood.Ivory, HudGlass.Amber, 1.6f * u, u);
                if (t.Lit > 0f) HudGlass.Slant(r, HudGlass.Lean, new Color(1f, .77f, .3f, .45f * t.Lit));
                GUI.color = was;
            }
            var face = on ? r : Plank(r, HudGlass.Wood.Walnut, t, 2f);
            Say(text, Inside(face), 13f, FontStyle.Bold, on ? HudGlass.Ink : White, TextAnchor.MiddleCenter);
            return hit && !on;
        }
    }
}
