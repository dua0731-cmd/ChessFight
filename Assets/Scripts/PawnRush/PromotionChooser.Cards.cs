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
    // R1185 (dy 12-28, "비스듬한 호두나무"): the piece itself stands on the board in the card's upper half (MenuArt.Portrait), its
    // name and skills under it; the open card is ivory in an amber frame, the others ebony.
    //
    // Laid out on the match HUD's 1280 x 720 (HudGlass.Scale). The words are for a player: no key list, no dots or slashes
    // between words (R1145).
    public sealed partial class PromotionChooser
    {
        const float ClosedW = 176f, ClosedH = 290f, OpenW = 236f, OpenH = 366f, CardGap = 22f, Middle = 388f, Lean = .13f, Opening = 15f;
        const string IconFolder = "PawnRushSkillIcons/";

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
            for (int i = 0; i < count; i++)   // R1237
                if (PadFocus.Took("card " + i) && PawnRushPromoTeam.Offered(pad, pieces[i])) { Pick(pieces[i]); return; }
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

            HudGlass.Round(new Rect(0f, 0f, Screen.width, Screen.height), new Color(.07f, .035f, .02f, .62f), 0f);
            string heading = Loc.T("승격할 기물 선택");
            HudGlass.Edged(new Rect(cx - 500f * s, top + 88f * s, 1000f * s, 44f * s), heading, HudGlass.Display(heading), 32f * s, Color.white, TextAnchor.MiddleCenter, 2.4f * s);
            float left = Mathf.Clamp(PawnRushPromotion.ChooseSeconds - (Time.time - choiceAt), 0f, PawnRushPromotion.ChooseSeconds);
            var track = new Rect(cx - 150f * s, top + 146f * s, 300f * s, 8f * s);
            HudGlass.Gauge(track, left / PawnRushPromotion.ChooseSeconds, HudGlass.Amber, s, 30f * s);
            string seconds = Mathf.CeilToInt(left).ToString();
            HudGlass.Edged(new Rect(track.xMax + 14f * s, top + 134f * s, 60f * s, 32f * s), seconds, HudGlass.Display(seconds), 24f * s, HudGlass.Amber, TextAnchor.MiddleLeft, 2f * s);

            // the card under the mouse opens; the row stays in the middle of the screen
            over = PadFocus.Active ? -1 : CardAt(e.mousePosition, count);
            for (int i = 0; i < count; i++) if (PadRing.Glow("card " + i) > 0f) over = i;   // R1237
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
                if (PawnRushPromoTeam.Offered(pad, pieces[i])) PadFocus.Offer("card " + i, places[i], Lean);   // R1237
                x += w + CardGap * s;
            }
            HudGlass.Text(new Rect(0f, top + 598f * s, Screen.width, 24f * s),
                          Loc.T(shut ? "네 기물이 모두 나올 때까지 팀에 있는 기물은 고를 수 없습니다" : "시간이 끝나면 무작위로 승격합니다"),
                          HudGlass.Body, 13f * s, HudGlass.Cream, TextAnchor.MiddleCenter, true, 1f * s);
            GUI.color = old;
        }

        int CardAt(Vector2 mouse, int count)
        {
            for (int i = 0; i < count; i++)
                if (places[i].width > 0f && HudGlass.OnSlant(places[i], Lean, mouse)) return i;
            return -1;
        }

        const int Studio = 384;
        readonly Texture[] figures = new Texture[4];
        int figuresOf = -1;

        // The pieces' pictures, one a frame from the moment the cards open (Update: a camera must not draw inside OnGUI).
        void Portraits()
        {
            if (pad == null) return;
            int team = pad.Station != null && pad.Station.Team == Teams.Black ? 1 : 0;
            if (figuresOf != team) { figuresOf = team; System.Array.Clear(figures, 0, figures.Length); }
            var pieces = PawnRushPromotion.Pieces;
            for (int i = 0; i < pieces.Length && i < figures.Length; i++)
            {
                if (figures[i] is RenderTexture had && had.IsCreated()) continue;
                figures[i] = MenuArt.Portrait("promotion", pieces[i], team, new FigurePose { Arm = .3f }, new Vector2(1.4f, 6f), false, 6.2f, 1.05f, Studio);
                return;
            }
        }

        void Card(Rect r, float rise, int index, PieceKind piece, int team, float s)
        {
            float o = open[index];
            bool offered = PawnRushPromoTeam.Offered(pad, piece);
            r.y += rise;
            float rim = Mathf.Lerp(1.4f, 4f, o) * s, deep = Mathf.Round(5f * s);
            HudGlass.Dusk(r, 16f * s, 9f * s, .55f, Lean);
            HudGlass.Slant(new Rect(r.x - rim, r.y - rim, r.width + 2f * rim, r.height + 2f * rim), Lean, Color.Lerp(HudGlass.Alpha(HudGlass.Cream, .55f), HudGlass.Amber, o));
            HudGlass.Plate(r, HudGlass.Wood.Ebony, s, deep, 1f, Lean);
            if (o > 0f) HudGlass.Plate(r, HudGlass.Wood.Ivory, s, deep, o, Lean);

            // the piece on the board, in the light of the hall
            float high = Mathf.Lerp(148f, 168f, o) * s;
            var stage = new Rect(r.x, r.y, r.width, high);
            float Off(float y) => Lean * (r.height * .5f - y);      // how far a row y px down the card stands to the right
            var at = new Rect(stage.x + Off(high * .5f), stage.y, stage.width, stage.height);
            HudGlass.LeanPicture(at, Hall(), Lean, offered ? Mathf.Lerp(.72f, 1f, o) : .34f, Color.Lerp(HudGlass.Hex(0x9A8567), HudGlass.Amber, o), 2f);
            float side = high * 1.13f;
            var figure = new Rect(at.center.x - side * .5f, r.y + high - side * .985f, side, side);
            if (figures[index] != null) HudGlass.Image(figure, figures[index], offered ? 1f : .42f, 1f, 0f, ScaleMode.StretchToFill);
            else HudGlass.Image(new Rect(at.center.x - high * .3f, r.y + high * .2f, high * .6f, high * .7f), HudGlass.ChessIcon(piece, team), offered ? 1f : .42f);
            HudGlass.KeyCap(new Rect(r.x + Off(16f * s) + 11f * s, r.y + 10f * s, 21f * s, 21f * s), (index + 1).ToString(), s, 11.4f);

            var word = Color.Lerp(HudGlass.Ivory, HudGlass.Ink, o);
            float pad0 = 15f * s, y = high + Mathf.Lerp(8f, 10f, o) * s, size = Mathf.Lerp(20f, 26f, o) * s, room = r.width - 2f * pad0;
            string name = Loc.T(ChessPieces.Name(piece));
            var face = HudGlass.Display(name);
            float need = HudGlass.Width(name, face, size);
            if (need > room) size *= room / need;
            HudGlass.Text(new Rect(r.x + Off(y + 15f * s) + pad0, r.y + y, room + 6f, 30f * s), name, face, size, offered ? word : HudGlass.Alpha(HudGlass.Cream, .6f), TextAnchor.MiddleLeft);
            y += Mathf.Lerp(33f, 38f, o) * s;

            if (!offered)
            {
                HudGlass.Text(new Rect(r.x + Off(y + 9f * s) + pad0, r.y + y, room, 18f * s), Loc.T("팀에 이미 있습니다"), HudGlass.Body, 11.4f * s, HudGlass.Soft, TextAnchor.MiddleLeft, true);
                string holder = HudGlass.Fit(PawnRushPromoTeam.Holder(pad.Station.Team, piece), room, 11.4f * s);
                HudGlass.Text(new Rect(r.x + Off(y + 28f * s) + pad0, r.y + y + 19f * s, room, 18f * s), holder, HudGlass.Body, 11.4f * s, HudGlass.Amber, TextAnchor.MiddleLeft, true);
                return;
            }

            var rows = skills[index];
            int n = Mathf.Min(rows.Length, 3);
            float tight = n > 2 ? .74f : 1f;   // (a loadout with a third skill)
            float box = Mathf.Lerp(29f, 35f, o) * tight * s, gap = Mathf.Lerp(7f, 7f, o) * tight * s, font = Mathf.Lerp(11.4f, 13f, o) * (n > 2 ? .9f : 1f) * s;
            float widest = room - box - 9f * s;
            // (a longer language's names a little smaller before they are cut)
            for (int k = 0; k < 4; k++)
            {
                float most = 0f;
                for (int i = 0; i < n; i++) most = Mathf.Max(most, HudGlass.Width(Loc.T(rows[i].name), HudGlass.Body, font, true));
                if (most <= widest) break;
                font *= .94f;
            }
            for (int k = 0; k < n; k++, y += box + gap)
            {
                float tx = r.x + Off(y + box * .5f) + pad0;
                var picture = Icon(rows[k].file, team);
                if (picture != null)
                {
                    HudGlass.LeanPicture(new Rect(tx, r.y + y, box, box), picture, Lean);
                    tx += box + 9f * s;
                }
                HudGlass.Text(new Rect(tx, r.y + y, widest, box), HudGlass.Fit(Loc.T(rows[k].name), widest + 1f, font), HudGlass.Body, font, word, TextAnchor.MiddleLeft, true);
            }
            // what the first skill does, once the card is nearly open
            float told = Mathf.Clamp01((o - .7f) / .3f);
            if (told <= 0f || n == 0 || string.IsNullOrEmpty(rows[0].line)) return;
            // two rows as a rule; three smaller ones for a longer language
            float textW = (OpenW - 32f) * s, textSize = 11.4f, below = r.height - deep - 8f * s - y;
            string line1 = Loc.T(rows[0].line);
            var text = HudGlass.Rows(line1, textW, textSize * s);
            while (text.Count * textSize * 1.36f * s > below && textSize > 8.8f) text = HudGlass.Rows(line1, textW, (textSize -= .4f) * s);
            foreach (string row in text)
            {
                float tall = textSize * 1.36f * s;
                HudGlass.Text(new Rect(r.x + Off(y + tall * .5f) + pad0, r.y + y, textW + 6f, tall), row, HudGlass.Body, textSize * s, HudGlass.Alpha(HudGlass.InkSoft, told), TextAnchor.MiddleLeft, true);
                y += tall;
            }
        }

        static Texture2D hall;

        // What stands behind a piece on its card: a warm wall lit from the middle and the board's squares running away under it.
        static Texture2D Hall()
        {
            if (hall != null) return hall;
            const int W = 256, H = 208;
            hall = new Texture2D(W, H, TextureFormat.RGB24, true) { name = "Promotion card hall", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color[W * H];
            Color lit = HudGlass.Hex(0xF3CE92), far = HudGlass.Hex(0x7B4A26), light = HudGlass.Hex(0xF4DDB2), brown = HudGlass.Hex(0x8C552C);
            const float Horizon = .63f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, v = 1f - (y + .5f) / H;      // v down
                    float dx = (u - .5f) * 1.25f, dy = v - .42f, near = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / .78f);
                    Color c;
                    if (v < Horizon) c = Color.Lerp(far, lit, near * near * (3f - 2f * near)) * Mathf.Lerp(1f, .8f, Mathf.Clamp01((v - Horizon + .05f) / .05f));
                    else
                    {
                        float deep = .16f / (v - Horizon + .055f), across = (u - .5f) * deep * 5.2f, along = deep * 3.1f;
                        bool pale = (Mathf.FloorToInt(across + 64f) + Mathf.FloorToInt(along + 64f)) % 2 == 0;
                        c = Color.Lerp(pale ? light : brown, far, Mathf.Clamp01((deep - .7f) / 2.4f) * .75f) * Mathf.Lerp(.72f, 1f, near);
                    }
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            hall.SetPixels(px);
            hall.Apply(true, true);
            return hall;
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
