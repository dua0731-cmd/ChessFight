using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1160 (user 12-24, three drafts: "1-A 2-A, 3-B"): the promotion cards in the look of Sword Fight's piece pick (R1147):
    // four leaning cards, the one under the mouse opens - wider, taller, cream - with its skills' pictures and what the first
    // does. What a press or a key does is as it was (PromotionChooser.cs): a card is taken at once, on the button's release,
    // so the click never reaches the pawn (R679). A piece the team holds is shut and says who has it.
    //
    // Laid out on the match HUD's 1280 x 720 (HudGlass.Scale). The words are for a player: no key list, no dots or slashes
    // between words (R1145).
    public sealed partial class PromotionChooser
    {
        const float ClosedW = 186f, ClosedH = 300f, OpenW = 250f, OpenH = 372f, CardGap = 26f, Middle = 392f, Lean = .13f, Opening = 15f;
        const string IconFolder = "PawnRushSkillIcons/";

        static readonly Color White = new Color32(255, 247, 234, 255), Soft = new Color32(214, 190, 150, 255), Pale = new Color32(202, 184, 158, 255),
                              Walnut = new Color(43 / 255f, 30 / 255f, 21 / 255f, .97f), Edge = new Color32(112, 96, 79, 255), Gold = new Color32(209, 162, 74, 255),
                              GoldEdge = new Color32(233, 188, 99, 255), Cream = new Color32(249, 226, 178, 255), Ink = new Color32(54, 31, 17, 255),
                              InkSoft = new Color32(98, 66, 38, 255), Shut = new Color32(176, 160, 138, 255);

        static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

        // 0 closed, 1 open; where each card stood at the last picture; the card the mouse went down on.
        readonly float[] open = new float[4];
        readonly Rect[] places = new Rect[4];
        int over = -1, pressed = -1;
        float lastDrawn;
        (string name, string file, string line)[][] skills;

        void CloseCards()
        {
            for (int i = 0; i < open.Length; i++) { open[i] = 0f; places[i] = default; }
            over = pressed = -1;
            skills = null;
            lastDrawn = Time.unscaledTime;
        }

        void OnGUI()
        {
            // The Esc menu and the settings lie under anything drawn here: the cards wait for them (their time does not).
            if (pad == null || GameMenu.IsOpen || SettingsWindow.IsOpen) return;
            GUI.depth = -5;     // over the match HUD (the ranking list reaches the cards on a narrow screen)
            var pieces = PawnRushPromotion.Pieces;
            int count = Mathf.Min(pieces.Length, open.Length);
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                pressed = CardAt(e.mousePosition, count);
                if (pressed >= 0) e.Use();
                return;
            }
            if (e.type == EventType.MouseUp && e.button == 0)
            {
                int at = CardAt(e.mousePosition, count), was = pressed;
                pressed = -1;
                if (at < 0 || at != was || !PawnRushPromoTeam.Offered(pad, pieces[at])) return;
                e.Use();
                Pick(pieces[at]);
                return;
            }
            if (e.type != EventType.Repaint) return;

            int team = pad.Station != null && pad.Station.Team == Teams.Black ? 1 : 0;
            if (skills == null)
            {
                skills = new (string, string, string)[count][];
                for (int i = 0; i < count; i++) skills[i] = Skills(pieces[i]);
            }
            float s = HudGlass.Scale, full = count * ClosedW + (count - 1) * CardGap + (OpenW - ClosedW) + OpenH * Lean + 32f;
            if (full * s > Screen.width) s = Screen.width / full;
            float t = Mathf.Clamp01((Time.time - openedAt) / .25f), rise = (1f - t) * (1f - t) * 48f * s;
            float cx = Screen.width * .5f, top = (Screen.height - 720f * s) * .5f;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, t);

            HudGlass.Round(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, .5f), 0f);
            HudGlass.Italic(new Rect(cx - 400f * s, top + 92f * s, 800f * s, 44f * s), Loc.T("승격할 기물 선택"), 34f * s, White, TextAnchor.MiddleCenter, 2f * s);
            float left = Mathf.Clamp(PawnRushPromotion.ChooseSeconds - (Time.time - choiceAt), 0f, PawnRushPromotion.ChooseSeconds);
            var track = new Rect(cx - 100f * s, top + 151f * s, 200f * s, 5f * s);
            HudGlass.Round(track, HudGlass.Alpha(White, .28f), 0f);
            HudGlass.Round(new Rect(track.x, track.y, track.width * left / PawnRushPromotion.ChooseSeconds, track.height), Gold, 0f);
            HudGlass.Italic(new Rect(track.xMax + 14f * s, top + 139f * s, 60f * s, 28f * s), Mathf.CeilToInt(left).ToString(), 25f * s, White, TextAnchor.MiddleLeft, 2f * s);

            // the card under the mouse opens; the row stays in the middle of the screen
            over = CardAt(e.mousePosition, count);
            float step = 1f - Mathf.Exp(-Opening * Mathf.Clamp(Time.unscaledTime - lastDrawn, 0f, .1f));
            lastDrawn = Time.unscaledTime;
            float wide = (count - 1) * CardGap;
            bool shut = false;
            for (int i = 0; i < count; i++)
            {
                bool offered = PawnRushPromoTeam.Offered(pad, pieces[i]);
                shut |= !offered;
                open[i] = Mathf.Lerp(open[i], i == over && offered ? 1f : 0f, step);
                if (open[i] < .002f) open[i] = 0f; else if (open[i] > .998f) open[i] = 1f;
                wide += Mathf.Lerp(ClosedW, OpenW, open[i]);
            }
            float x = cx - wide * .5f * s;
            for (int i = 0; i < count; i++)
            {
                float w = Mathf.Lerp(ClosedW, OpenW, open[i]) * s, h = Mathf.Lerp(ClosedH, OpenH, open[i]) * s;
                places[i] = new Rect(x, top + Middle * s - h * .5f, w, h);
                Card(places[i], rise, i, pieces[i], team, s);
                x += w + CardGap * s;
            }
            HudGlass.Text(new Rect(0f, top + 598f * s, Screen.width, 24f * s),
                          Loc.T(shut ? "네 기물이 모두 나올 때까지 팀에 있는 기물은 고를 수 없습니다" : "시간이 끝나면 무작위로 승격합니다"),
                          HudGlass.Body, 16f * s, Soft, TextAnchor.MiddleCenter, true, 1f * s);
            GUI.color = old;
        }

        int CardAt(Vector2 mouse, int count)
        {
            for (int i = 0; i < count; i++)
                if (places[i].width > 0f && HudGlass.OnSlant(places[i], Lean, mouse)) return i;
            return -1;
        }

        void Card(Rect r, float rise, int index, PieceKind piece, int team, float s)
        {
            float o = open[index];
            bool offered = PawnRushPromoTeam.Offered(pad, piece);
            r.y += rise;
            for (int i = 3; i >= 1; i--)
                HudGlass.Slant(new Rect(r.x - 4f * i * s, r.y + (6f - 4f * i) * s, r.width + 8f * i * s, r.height + 8f * i * s), Lean, new Color(0f, 0f, 0f, .13f));
            float line = Mathf.Max(1f, Mathf.Lerp(2f, 3f, o) * s);
            HudGlass.Slant(r, Lean, Color.Lerp(Edge, GoldEdge, o));
            HudGlass.Slant(new Rect(r.x + line, r.y + line, r.width - 2f * line, r.height - 2f * line), Lean, Color.Lerp(HudGlass.Alpha(Walnut, 1f), Cream, o));

            // a row's own middle, moved with the card's lean
            float Mid(float y) => r.center.x + Lean * (r.height * .5f - y);
            var word = Color.Lerp(White, Ink, o);
            HudGlass.Italic(new Rect(r.x + Lean * r.height * .5f + 14f * s, r.y + 12f * s, 40f * s, 28f * s), (index + 1).ToString(), 19f * s, Color.Lerp(Pale, InkSoft, o), TextAnchor.MiddleLeft);
            float icon = Mathf.Lerp(96f, 116f, o) * s, iconY = Mathf.Lerp(30f, 34f, o) * s;
            HudGlass.Image(new Rect(Mid(iconY + icon * .5f) - icon * .5f, r.y + iconY, icon, icon), HudGlass.ChessIcon(piece, team), 1f, offered ? 1f : .35f);
            float size = Mathf.Lerp(27f, 40f, o) * s, nameY = Mathf.Lerp(130f, 152f, o) * s;
            string name = Loc.T(ChessPieces.Name(piece));
            float room = r.width - 24f * s, need = HudGlass.Width(name, HudGlass.Body, size, true);
            if (need > room) size *= room / need;
            HudGlass.Italic(new Rect(Mid(nameY + 26f * s) - r.width, r.y + nameY, r.width * 2f, 52f * s), name, size, offered ? word : Shut);

            if (!offered)
            {
                HudGlass.Text(new Rect(Mid(212f * s) - r.width * .5f, r.y + 202f * s, r.width, 20f * s), Loc.T("팀에 이미 있습니다"), HudGlass.Body, 14f * s, Pale, TextAnchor.MiddleCenter);
                string holder = HudGlass.Fit(PawnRushPromoTeam.Holder(pad.Station.Team, piece), r.width - 30f * s, 14f * s);
                HudGlass.Text(new Rect(Mid(234f * s) - r.width * .5f, r.y + 224f * s, r.width, 20f * s), holder, HudGlass.Body, 14f * s, Shut, TextAnchor.MiddleCenter, true);
                return;
            }

            var rows = skills[index];
            int n = Mathf.Min(rows.Length, 3);
            float tight = n > 2 ? .74f : 1f;   // (a loadout with a third skill)
            float box = Mathf.Lerp(32f, 38f, o) * tight * s, gap = Mathf.Lerp(10f, 8f, o) * tight * s, font = Mathf.Lerp(14.5f, 17f, o) * (n > 2 ? .88f : 1f) * s;
            float rowY = Mathf.Lerp(196f, 212f, o) * s;
            // the rows stand under one another, in the middle by the widest
            float widest = 0f, most = r.width - 30f * s;
            float Widest()
            {
                float w = 0f;
                for (int k = 0; k < n; k++) w = Mathf.Max(w, (Icon(rows[k].file, team) != null ? box + 8f * s : 0f) + HudGlass.Width(Loc.T(rows[k].name), HudGlass.Body, font, true));
                return w;
            }
            // (a longer language's names a little smaller before they are cut)
            for (int k = 0; k < 4 && (widest = Widest()) > most; k++) font *= .94f;
            widest = Mathf.Min(widest, most);
            float from = Mid(rowY + box + gap * .5f) - widest * .5f;
            for (int k = 0; k < n; k++)
            {
                float y = r.y + rowY + k * (box + gap), tx = from;
                var picture = Icon(rows[k].file, team);
                if (picture != null)
                {
                    HudGlass.Image(new Rect(from, y, box, box), picture, 1f, 1f, 4f * s);
                    tx += box + 8f * s;
                }
                HudGlass.Text(new Rect(tx, y, widest, box), HudGlass.Fit(Loc.T(rows[k].name), from + widest - tx + 1f, font), HudGlass.Body, font, word, TextAnchor.MiddleLeft, true);
            }
            // what the first skill does, once the card is nearly open
            float told = Mathf.Clamp01((o - .7f) / .3f);
            if (told <= 0f || n == 0 || string.IsNullOrEmpty(rows[0].line)) return;
            // two rows as a rule; three smaller ones for a longer language
            float textW = (OpenW - 34f) * s, textSize = 14f;
            string line1 = Loc.T(rows[0].line);
            var text = HudGlass.Rows(line1, textW, textSize * s);
            while (text.Count > (textSize > 12.5f ? 2 : 3) && textSize > 10.5f) text = HudGlass.Rows(line1, textW, (textSize -= .5f) * s);
            float rowTall = textSize * 1.4f * s, textY = Mathf.Lerp(196f, 330f, o) * s - text.Count * rowTall * .5f;
            for (int k = 0; k < text.Count; k++, textY += rowTall)
                HudGlass.Text(new Rect(Mid(textY + rowTall * .5f) - textW * .5f, r.y + textY, textW, rowTall), text[k], HudGlass.Body, textSize * s, HudGlass.Alpha(InkSoft, told), TextAnchor.MiddleCenter, true);
        }

        // The piece's skills in the round played; the plain round (no skill course) has one, with no picture.
        static (string name, string file, string line)[] Skills(PieceKind piece)
        {
            var now = PawnRushPromotion.SkillsNow?.Invoke(piece);
            return now != null && now.Length > 0 ? now : new[] { (PawnRushPromotion.SkillName(piece), (string)null, PawnRushPromotion.SkillLine(piece)) };
        }

        // The skill bar's pictures (PawnRushSkillWindow): "Name|BaseName", the black team's in Black/ when it has its own.
        static Texture2D Icon(string names, int team)
        {
            if (string.IsNullOrEmpty(names)) return null;
            string key = team == 1 ? "b" + names : names;
            if (pictures.TryGetValue(key, out var t) && t != null) return t;
            foreach (string name in names.Split('|'))
            {
                if (team == 1) t = Resources.Load<Texture2D>(IconFolder + "Black/" + name);
                if (t == null) t = Resources.Load<Texture2D>(IconFolder + name);
                if (t != null) break;
            }
            return pictures[key] = t;
        }
    }
}
