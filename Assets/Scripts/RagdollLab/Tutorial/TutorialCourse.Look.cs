using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1160 (user 12-24, three drafts: "1-A 2-A, 3-B"): the tutorial's screen in the match HUD's glass (HudGlass, R1010), in
    // the places it had (R829): how far along at the top, the lesson's card over the stamina bar, "성공!" across the middle.
    // A key in a line is drawn as a key, the mouse's buttons as a mouse with the button lit and its name; the word after it
    // takes the ending the key's name asks for ("좌클릭으로", "W로"), and the count at the top is a phrase (R1145: no slashes).
    //
    // R1185: the match HUD's leaning boards (HudGlass.Wood.cs); the lessons at the top as a row of leaning squares, light and dark as a
    // board's until they are done.
    //
    // On 1280 x 720, scaled by the screen's height (HudGlass.Scale).
    public sealed partial class TutorialCourse
    {
        const char KeyOpen = '\u0001', KeyClose = '\u0002';

        GUIStyle small;
        float ui;

        // A key inside a lesson's line: drawn by Line, so it is only marked here.
        static string Key(GameKey key) => KeyOpen + ((int)key).ToString() + KeyClose;
        const GameKey WholeStick = (GameKey)(-1);   // the controller's left stick, for the four movement keys

        // ------------------------------------------------------------------ a line with keys in it

        sealed class Piece
        {
            public string Text;         // a word; a key's name; a mouse button's name
            public bool IsKey, IsMouse, Right, Glued;
            public float Width, X;
            public int Row;
        }

        readonly List<Piece> pieces = new List<Piece>();

        // The words and keys of `line` in rows of `room` px, letters `size` px, keys `cap` px: how many rows. In `pieces`.
        int Layout(string line, float size, float cap, float room)
        {
            pieces.Clear();
            var font = HudGlass.Body;
            float space = Mathf.Max(size * .25f, HudGlass.Width("가 가", font, size, true) - HudGlass.Width("가가", font, size, true));
            bool letters = Loc.Lang.StartsWith("zh");
            foreach (string raw in line.Split(' '))
            {
                int from = 0;
                bool first = true;
                while (from < raw.Length)
                {
                    int open = raw.IndexOf(KeyOpen, from);
                    if (open != from)
                    {
                        string word = raw.Substring(from, (open < 0 ? raw.Length : open) - from);
                        // Chinese has no spaces: every letter may end a row
                        if (letters) foreach (char c in word) { Word(c.ToString(), first, size, font); first = false; }
                        else { Word(word, first, size, font); first = false; }
                        if (open < 0) break;
                        from = open;
                    }
                    int close = raw.IndexOf(KeyClose, from);
                    if (close < 0) break;
                    KeyPiece((GameKey)int.Parse(raw.Substring(from + 1, close - from - 1)), first, size, cap, font);
                    first = false;
                    from = close + 1;
                }
            }
            float x = 0f;
            int row = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                bool afterKey = i > 0 && pieces[i - 1].IsKey;
                float before = i == 0 ? 0f : p.Glued ? (afterKey && !pieces[i - 1].IsMouse || p.IsKey ? size * .2f : 0f) : p.IsKey && afterKey ? size * .25f : space;
                if (x > 0f && x + before + p.Width > room) { x = 0f; before = 0f; row++; }
                p.X = x + before;
                p.Row = row;
                x = p.X + p.Width;
            }
            return row + 1;
        }

        void Word(string word, bool first, float size, Font font)
        {
            bool glued = !first;
            if (pieces.Count > 0 && pieces[pieces.Count - 1].IsKey)
            {
                // "{0} 로", "{0} 를": the ending belongs to the key's name, and goes by its last sound
                int end = Ending(pieces[pieces.Count - 1].Text);
                if (word == "로") { word = end == 2 ? "으로" : "로"; glued = true; }
                else if (word == "를") { word = end == 0 ? "를" : "을"; glued = true; }
            }
            pieces.Add(new Piece { Text = word, Glued = glued, Width = HudGlass.Width(word, font, size, true) });
        }

        void KeyPiece(GameKey key, bool first, float size, float cap, Font font)
        {
            var code = KeyCode.None;
            if (!GamePad.Showing)
            {
                code = GameSettings.Key(key, 0);
                if (code == KeyCode.None) code = GameSettings.Key(key, 1);
            }
            var p = new Piece { Text = key == WholeStick ? GamePad.StickName : GameSettings.KeyCap(key), IsKey = true, Glued = !first, IsMouse = code == KeyCode.Mouse0 || code == KeyCode.Mouse1, Right = code == KeyCode.Mouse1 };
            p.Width = p.IsMouse ? cap * 18f / 26f + size * .4f + HudGlass.Width(p.Text, font, size, true)
                                : Mathf.Max(cap, HudGlass.Width(p.Text, font, cap * .52f, true) + cap * .55f);
            pieces.Add(p);
        }

        // The last sound of a key's name as it is read: 0 a vowel, 1 ㄹ, 2 another consonant.
        static int Ending(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            char c = key[key.Length - 1];
            if (c >= '가' && c <= '힣') { int final = (c - '가') % 28; return final == 0 ? 0 : final == 8 ? 1 : 2; }
            if (key == "Tab" || key == "Caps Lock") return 2;
            if (key == "Ctrl") return 1;
            if (key.Length > 1 && !char.IsDigit(c)) return 0;      // Space, Shift, Alt, Enter
            switch (c)
            {
                case 'L': case 'R': case '1': case '7': case '8': return 1;
                case 'M': case 'N': case '0': case '3': case '6': return 2;
                default: return 0;
            }
        }

        // The rows laid out, from (x, y), each `tall` px.
        void DrawLine(float x, float y, float tall, float size, float cap, Color colour)
        {
            var font = HudGlass.Body;
            foreach (var p in pieces)
            {
                var r = new Rect(x + p.X, y + p.Row * tall, p.Width + 2f, tall);
                if (!p.IsKey) { HudGlass.Text(r, p.Text, font, size, colour, TextAnchor.MiddleLeft, true); continue; }
                if (!p.IsMouse) { HudGlass.KeyCap(new Rect(r.x, r.center.y - cap * .5f, p.Width, cap), p.Text, ui, cap * .52f / ui); continue; }
                float w = cap * 18f / 26f;
                HudGlass.Image(new Rect(r.x, r.center.y - cap * .5f, w, cap), HudGlass.Mouse(p.Right, cap), 1f, 1f, 0f, ScaleMode.StretchToFill);
                HudGlass.Text(new Rect(r.x + w + size * .4f, r.y, p.Width, tall), p.Text, font, size, HudGlass.GoldText, TextAnchor.MiddleLeft, true);
            }
        }

        // ------------------------------------------------------------------ the boxes

        void Panel(Rect r)
        {
            HudGlass.Dusk(r, 9f * ui, 4f * ui, .45f);
            HudGlass.Board(r, ui, HudGlass.Cream);
        }

        // How far this lesson's own action is done, 0..1; -1 where there is nothing to count (just get there).
        float Progress(Lesson lesson)
        {
            switch (lesson.goal)
            {
                case Goal.Hurdles:
                    int over = 0;
                    foreach (bool h in hurdles) if (h) over++;
                    return over / (float)hurdles.Length;
                case Goal.UnderBar: return underBar ? 1f : 0f;
                case Goal.AirDive: return airDived ? 1f : 0f;
                case Goal.Sprint: return sprinted ? 1f : Mathf.Clamp01(sprintFor / TutorialLayout.SprintNeeded);
                case Goal.Hold: return Mathf.Clamp01(holdFor / TutorialLayout.GrabHold);
                default: return -1f;
            }
        }

        // Top middle: the course's name, how many are done and one segment for each lesson (gold = done, the current one
        // fills with its own progress and blinks).
        void DrawProgress()
        {
            float s = ui;
            var box = new Rect(Screen.width * .5f - 224f * s, 12f * s, 448f * s, 46f * s);
            Panel(box);
            int n = lessons.Count, done = Finished ? n : current;
            var head = new Rect(box.x + 14f * s, box.y + 7f * s, box.width - 28f * s, 20f * s);
            HudGlass.Text(head, Loc.T("튜토리얼"), HudGlass.Body, 14f * s, HudGlass.Ivory, TextAnchor.MiddleLeft, true);
            HudGlass.Text(head, Loc.F("{0}개 중 {1}개 완료", n, done), HudGlass.Body, 13f * s, HudGlass.GoldText, TextAnchor.MiddleRight, true);
            float gap = 3f * s, sw = (head.width - gap * (n - 1)) / n, y = box.yMax - 14f * s, sh = 7f * s;
            for (int i = 0; i < n; i++)
            {
                var seg = new Rect(head.x + i * (sw + gap), y, sw, sh);
                HudGlass.Slant(seg, HudGlass.Lean, i < done ? HudGlass.Amber : HudGlass.Alpha(HudGlass.Cream, i % 2 == 0 ? .3f : .14f));
                if (i != current || i < done) continue;
                float p = Mathf.Max(0f, Progress(lessons[i]));
                if (p > 0f) HudGlass.Slant(new Rect(seg.x, seg.y, Mathf.Max(2f, seg.width * p), sh), HudGlass.Lean, HudGlass.Amber);
                float blink = .35f + .65f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)), f = Mathf.Max(1.5f, 1.4f * s);
                var lit = HudGlass.Alpha(HudGlass.Amber, blink);
                HudGlass.Slant(new Rect(seg.x - f, seg.y - 2f * f, seg.width + 2f * f, f), 0f, lit);
                HudGlass.Slant(new Rect(seg.x - f, seg.yMax + f, seg.width + 2f * f, f), 0f, lit);
            }
        }

        // Across the middle: a headline, a smaller line under it.
        void Banner(float y, string headline, string sub, float alpha, float pop = 1f)
        {
            float s = ui;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            float wide = Mathf.Max(400f, HudGlass.Width(headline, HudGlass.Display(headline), 32f * s) / s + 60f);
            var box = new Rect((Screen.width - wide * s) * .5f, y, wide * s, (sub != null ? 92f : 64f) * s);
            Panel(box);
            HudGlass.Text(new Rect(box.x, box.y + (sub != null ? 14f : 11f) * s, box.width, 40f * s), headline, HudGlass.Display(headline), 32f * pop * s, HudGlass.GoldText);
            if (sub != null) HudGlass.Text(new Rect(box.x, box.y + 57f * s, box.width, 22f * s), sub, HudGlass.Body, 16f * s, HudGlass.Ivory, TextAnchor.MiddleCenter, true);
            GUI.color = old;
        }

        // A one-line notice in its own small box.
        void Toast(float y, string text, Color color)
        {
            float s = ui, wide = HudGlass.Width(text, HudGlass.Body, 15f * s, true) + 36f * s;
            var box = new Rect((Screen.width - wide) * .5f, y, wide, 36f * s);
            Panel(box);
            HudGlass.Text(box, text, HudGlass.Body, 15f * s, color, TextAnchor.MiddleCenter, true);
        }

        // Bottom middle: this lesson - its number on cream, its name, what to do with the keys as bound now, a bar for the
        // lesson's own action, and after 20 s the hint. It slides up when the lesson starts. It ends over the stamina bar.
        void Card(Lesson lesson, float since)
        {
            float s = ui, wide = 608f * s, chip = 52f * s;
            bool stuck = since >= HintAfter;
            float prog = Progress(lesson), textX = 80f * s, textW = wide - textX - 14f * s;
            string help = stuck ? lesson.hint() : null, tag = Loc.T("도움말");
            float tagW = HudGlass.Width(tag, HudGlass.Body, 12.5f * s, true) + 18f * s, helpX = 12f * s + tagW + 12f * s, helpW = wide - helpX - 14f * s;
            float rowH = 32f * s, helpH = 23f * s;
            int helpRows = stuck ? Layout(help, 14.5f * s, 21f * s, helpW) : 0;
            int rows = Layout(lesson.line(), 19f * s, 27f * s, textW);
            float body = 28f * s + rows * rowH + (prog >= 0f ? 9f * s : 0f) + (rows > 1 || prog >= 0f ? 9f : 12f) * s;
            body = Mathf.Max(body, 76f * s);
            float tall = body + (stuck ? 14f * s + helpRows * helpH : 0f);

            float slide = 1f - Mathf.Clamp01(since / .3f);
            slide *= slide;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 1f - slide);
            // R1174: over the stamina bar, and over the skill slots where the card would reach them (HudRows)
            var card = new Rect((Screen.width - wide) * .5f, HudRows.Up("lesson", HudRows.Lesson, 72f * s, tall, wide) + slide * 16f * s, wide, tall);
            Panel(card);
            var mark = new Rect(card.x + 12f * s, card.y + (body - chip) * .5f, chip, chip);
            HudGlass.Plate(mark, HudGlass.Wood.Ivory, s, 3f * s);
            HudGlass.Text(new Rect(mark.x, mark.y, mark.width, mark.height - 3f * s), lesson.label, HudGlass.Display(lesson.label), (lesson.label.Length < 3 ? 24f : 21f) * s, HudGlass.Ink, TextAnchor.MiddleCenter, true);
            float x = card.x + textX, y = card.y + 7f * s;
            HudGlass.Text(new Rect(x, y, textW, 20f * s), Loc.T(lesson.title), HudGlass.Body, 14f * s, HudGlass.Kick, TextAnchor.MiddleLeft, true);
            y = card.y + 29f * s;
            DrawLine(x, y, rowH, 19f * s, 27f * s, HudGlass.Ivory);
            if (prog >= 0f)
            {
                var bar = new Rect(x, y + rows * rowH + 4f * s, textW, 5f * s);
                HudGlass.Slant(bar, HudGlass.Lean, HudGlass.Alpha(HudGlass.Cream, .2f));
                if (prog > 0f) HudGlass.Slant(new Rect(bar.x, bar.y, Mathf.Max(bar.height, bar.width * prog), bar.height), HudGlass.Lean, HudGlass.Amber);
            }
            if (stuck)
            {
                GUI.color = new Color(1f, 1f, 1f, (1f - slide) * Mathf.Clamp01((since - HintAfter) / .4f));
                HudGlass.Round(new Rect(card.x + 12f * s, card.y + body - 2f * s, wide - 24f * s, Mathf.Max(1f, s)), HudGlass.Alpha(HudGlass.Ivory, .18f), 0f);
                float hy = card.y + body + 5f * s;
                var tagBox = new Rect(card.x + 12f * s, hy, tagW, 22f * s);
                HudGlass.Plate(tagBox, HudGlass.Wood.Gold, s);
                HudGlass.Text(tagBox, tag, HudGlass.Body, 12.5f * s, HudGlass.Ink, TextAnchor.MiddleCenter, true);
                Layout(help, 14.5f * s, 21f * s, helpW);
                DrawLine(card.x + helpX, hy - .5f * s, helpH, 14.5f * s, 21f * s, HudGlass.Alpha(HudGlass.Ivory, .88f));
            }
            GUI.color = old;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (SettingsWindow.IsOpen || GameMenu.IsOpen || current < 0 || TutorialIntro.Playing) return;
            if (small == null) small = new GUIStyle(GUI.skin.label) { font = RuntimePanels.KoreanFont, fontSize = 14, richText = true };
            float h = Screen.height, s = ui = HudGlass.Scale;

            DrawProgress();
            if (Finished)
            {
                Banner(h * .36f, Loc.T("튜토리얼 완료"), Loc.T("로비로 이동합니다"), (Time.time - goalAt) / .25f);
                return;
            }
            var lesson = lessons[current];
            float since = Time.time - lessonStart;
            if (current == 0 && since < 3.5f)
                Banner(h * .2f, Loc.T("튜토리얼"), null, Mathf.Min(since / .3f, (3.5f - since) / .5f));
            Card(lesson, since);

            // A lesson done: "성공!" pops in with the lesson's name, then fades.
            if (Time.time < praiseUntil)
            {
                float left = praiseUntil - Time.time, gone = PraiseFor - left;
                Banner(h * .272f, Loc.T("성공!"), Loc.F("{0} 완료", Loc.T(doneTitle)), left / .3f, 1f + .25f * (1f - Mathf.Clamp01(gone / .15f)));
            }
            if (Time.time < fellUntil) Toast(h * .44f, Loc.T("체크포인트에서 다시 시작합니다"), HudGlass.Ivory);
            if (Time.time < noSkipUntil) Toast(h * .44f + 44f * s, Loc.T(FirstRunLocked), HudGlass.GoldText);
            if (Time.time < overBarUntil && lesson.goal == Goal.UnderBar) Toast(h * .44f, Loc.T("다이빙으로 봉 아래를 통과해야 합니다"), HudGlass.GoldText);

            // The stamina bar (the spawner draws it only with its help box, which is off here).
            if (spawner != null && spawner.Driver is IStaminaReadout readout) StaminaBarGui.Draw(readout.Stamina01, small);
        }
    }
}
