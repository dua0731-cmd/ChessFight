using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The skill test's skill bar and skill sheet (2026-11-27; the user, with a picture of Valorant's: "인게임상에 스킬 UI는
    /// 첨부 이미지(발로란트)처럼 하단에 배치. 쿨타임도 텍스트랑 같이 ui애니메이션으로 표시해 바로 알 수 있도록", and "f1~f9중
    /// 남는 키 1개를 누르면 2번 이미지처럼 현재 지정한 스킬들의 설명 탭이 나옴"):
    ///   - at the bottom centre a row of the piece's slots that play (F, E, R, Q) and its support (G): the skill's picture
    ///     framed in its grade's colour, its key under it and a thin bar under that. While a slot cools down a dark
    ///     curtain covers the picture and draws up as the time runs out, the seconds on it, and the bar fills; the moment
    ///     it is ready the picture flashes and springs; a skill under way glows gold and says what it is doing above the
    ///     row; a slot not open yet is dark with "잠김" and where it opens;
    ///   - F7 (free in a match: F1 the flight cheat, F2 the skill tree, F3 the network box, F4 the free camera, F5 the
    ///     playtests', F6 the mini-game cheat, F8 the motion log, F9 the lobby's) opens the sheet over the row: a card a
    ///     slot, with its picture, key, name, grade, cooldown, hindrances and all of what it does. F7 again or Esc closes it.
    /// Drawn by PawnRushCourseSkills in the skill test in place of the key cards at the bottom right.
    /// R1010 (user 12-05, the Pawn Rush HUD canvas "A안 3차"): the row moved to the bottom right in Sword Fight's look -
    /// the pictures with no plate, a gold ring when ready, the seconds on the dimmed picture, the key as a cap on the
    /// corner, a bar and the name under each - with the controls column (다이빙 · 잡기 · 질주) to its right
    /// (<see cref="Draw"/>). The sheet is as it was. Then (user 12-05, after seeing it in Unity: "스킬 크기랑 조작키 안내가
    /// 좀 커 폰 러쉬랑 소드 파이트 크기를 줄여줘") the slots, the controls and their gaps at 80 % (<see cref="Dock"/>),
    /// towards the bottom-right corner; Sword Fight's dock the same (SwordFightMatch.DockShrink).
    /// R1185: the slots are HudSkill's tiles, right in the corner; the controls are a row at the bottom middle that is there at the
    /// start and goes after a while (HudKeys).
    /// </summary>
    public static class PawnRushSkillBar
    {
        public const KeyCode SheetKey = KeyCode.F7;

        /// <summary>The skill sheet is open.</summary>
        public static bool SheetOpen { get; private set; }

        static readonly Color Panel = new Color(0.05f, 0.07f, 0.12f, 0.9f), Slot = new Color(0.1f, 0.13f, 0.2f, 0.92f),
            Ink = new Color(0.95f, 0.96f, 0.98f), Faint = new Color(0.62f, 0.66f, 0.74f), SupportTint = new Color(0.35f, 0.88f, 0.8f);
        static readonly Color[] GradeTint =
            { new Color(0.75f, 0.78f, 0.84f, 1f), new Color(0.48f, 0.88f, 0.56f, 1f), new Color(0.5f, 0.74f, 1f, 1f), new Color(0.88f, 0.62f, 1f, 1f) };

        const int Support = 4;   // (the support's place in the row, after the four slots)
        static readonly float[] readyAt = new float[5];
        static readonly bool[] coolingWas = new bool[5];
        static readonly int[] chargesWas = { -1, -1, -1, -1, -1 };   // (a slot's charges last frame, -1: one charge)
        static readonly List<int> shown = new List<int>(5);
        static GUIStyle keyStyle, label, small, smallWrap, name, glyph;
        static GUIContent measure;

        /// <summary>Every frame (the course's Update, in the skill test): F7 opens and closes the sheet; Esc closes it.</summary>
        public static void Tick(bool on)
        {
            if (!on)
            {
                SheetOpen = false;
                return;
            }
            if (LegacyKeys.Down(SheetKey) && !ChatBox.KeysHeld && !GameMenu.IsOpen && !SettingsWindow.IsOpen) SheetOpen = !SheetOpen;
            if (!SheetOpen) return;
            GameMenu.TakeEscape();
            if (LegacyKeys.Down(KeyCode.Escape) && !ChatBox.KeysHeld) SheetOpen = false;
        }

        static void EnsureStyles()
        {
            if (keyStyle != null) return;
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI", "Arial" }, 14);
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13, richText = true, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            label.normal.textColor = Ink;
            small = new GUIStyle(label) { fontSize = 11 };
            small.normal.textColor = Faint;
            smallWrap = new GUIStyle(small) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            smallWrap.normal.textColor = new Color(0.84f, 0.87f, 0.92f);
            name = new GUIStyle(label) { fontSize = 15, fontStyle = FontStyle.Bold };
            keyStyle = new GUIStyle(label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var symbols = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Symbol", "Malgun Gothic", "Arial Unicode MS" }, 34);
            glyph = new GUIStyle(GUI.skin.label) { font = symbols, fontSize = 30, alignment = TextAnchor.MiddleCenter };
            glyph.normal.textColor = SupportTint;
            measure = new GUIContent();
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = old * c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Frame(Rect r, Color c, float t = 1f)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        static float Tag(float x, float y, string text, Color tint, float h = 18f, float wash = 0.2f)
        {
            measure.text = text;
            float w = small.CalcSize(measure).x + 12f;
            var r = new Rect(x, y, w, h);
            Fill(r, new Color(tint.r, tint.g, tint.b, wash));
            var oldColor = small.normal.textColor;
            var oldAlign = small.alignment;
            small.normal.textColor = tint;
            small.alignment = TextAnchor.MiddleCenter;
            GUI.Label(r, text, small);
            small.normal.textColor = oldColor;
            small.alignment = oldAlign;
            return w;
        }

        static string GradeName(int g) => g == 1 ? "초급" : g == 2 ? "중급" : g == 3 ? "상급" : "";

        /// <summary>The bar and, while it is open, the sheet over it.</summary>
        /// <remarks>R1185: HudSkill's tiles in the bottom right corner, what the running skill is doing over them, and the controls'
        /// row (HudKeys) at the bottom middle for the start of a match.</remarks>
        public static void Draw(RagdollPawn me, Func<int, string> keyName, PawnRushSkillParams s)
        {
            if (me == null || s == null || s.loadout == null || Event.current.type != EventType.Repaint) return;
            EnsureStyles();
            var rules = s.loadout;
            float scale = HudGlass.Scale;
            shown.Clear();
            for (int k = 0; k < PawnRushLoadout.Slots; k++)
            {
                bool normal = k < PawnRushLoadout.MaxNormal;
                if (normal ? k < rules.NormalSlotsOf(me.Piece) : rules.ultOn && me.SlotSkill(k) != 0) shown.Add(k);
            }
            if (rules.supportOn && RagdollPawn.HasSupport(me.Piece)) shown.Add(Support);
            HudKeys.PawnRush(scale);
            if (shown.Count == 0) return;

            float box = HudSkill.Size * scale, step = HudSkill.Step * scale, right = Screen.width - HudSkill.Side * scale;
            float y0 = Screen.height - (HudSkill.Foot + HudSkill.Whole) * scale, x0 = right - box - (shown.Count - 1) * step;
            float now = Time.unscaledTime;
            string doing = null;
            for (int i = 0; i < shown.Count; i++)
            {
                int k = shown[i];
                var r = new Rect(x0 + i * step, y0, box, box);
                string key = k == Support ? "G" : keyName != null ? KeyShort(keyName(k)) : k == 0 ? "F" : k == 1 ? "E" : k == 2 ? "R" : "Q";
                if (k == Support)
                {
                    HudSkill.Draw(r, new HudSkill.View { Blank = me.Piece, Team = me.Team, Key = key, Name = Loc.T("지원"), Look = HudSkill.Look.Quiet }, scale);
                    continue;
                }
                string d = DrawSlot(me, k, r, key, scale, now);
                if (d != null) doing = d;
            }
            var row = new Rect(x0, y0, right - x0, box);
            // 12-05 fun test: what F and E do, under them (PawnRushFunHud.cs). It counts in the old slots' unit, eight tenths of the canvas's.
            PawnRushFunHud.DrawKeyHints(me, shown, x0, y0, step, box, scale * .8f, keyName);
            float barLeft = x0 - 16f * scale, barTop = y0 - 10f * scale;
            if (doing != null)
            {
                // R1174: on the rows it needs, upward from the slots, inside the screen's right edge
                // (and no wider than 256, to stay clear of the tutorial's card and the lines in the middle)
                float size = 12.5f * scale, room = Mathf.Min(256f * scale, 2f * (Screen.width - 10f * scale - row.center.x));
                var rows = HudRows.Words(doing, room, ref size, out float wide);
                float tall = HudRows.Tall(rows, size, 20f * scale), y = y0 - 15f * scale - tall;
                float line = tall / rows.Count;
                for (int i = 0; i < rows.Count; i++)
                    HudGlass.Edged(new Rect(row.center.x - room * .5f, y + i * line, room, line), rows[i], HudGlass.Body, size, HudGlass.GoldText,
                                   TextAnchor.MiddleCenter, 1.5f * scale, true);
                barLeft = Mathf.Min(barLeft, row.center.x - wide * .5f);
                barTop = y;
            }
            HudRows.BarAt(barLeft, Screen.height - barTop + 4f * scale);
            if (SheetOpen) DrawSheet(me, keyName, s, row, Mathf.Clamp(Screen.height / 1080f, 0.75f, 1.6f));
        }

        static string KeyShort(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            int cut = key.IndexOf(' ');
            return cut > 0 ? key.Substring(0, cut) : key;
        }

        /// <summary>One slot as HudSkill's tile: what its skill is doing now. Returns the running skill's words, else null.</summary>
        static string DrawSlot(RagdollPawn me, int k, Rect r, string key, float scale, float now)
        {
            int id = me.SlotSkill(k);
            var entry = id != 0 ? PawnRushSkillBook.Find(id) : null;
            bool locked = me.SlotLocked(k), running = me.ActiveSlot == k;
            bool gauge = me.UltOnGauge(k);
            float cd = me.SlotCooldown(k), total = me.SlotCooldownTotal(k);
            // Charges (PawnRushSkillTiming, 12-05; none in the game's bundle): ready while one is there, the seconds and the
            // dark picture only when none is; how many are there sits on the corner.
            int charges = gauge ? 1 : me.SlotChargesMax(k), have = 0;
            if (charges > 1)
            {
                have = me.SlotCharges(k);
                cd = have > 0 ? 0f : me.SlotChargeCooldown(k);
            }
            bool cooling = !gauge && cd > 0.05f && entry != null;
            // Ready at last: a flash and a spring for a third of a second (with charges, each one back too).
            if (coolingWas[k] && !cooling) readyAt[k] = now;
            coolingWas[k] = cooling;
            if (charges > 1 && have > chargesWas[k] && chargesWas[k] >= 0) readyAt[k] = now;
            chargesWas[k] = charges > 1 ? have : -1;

            float left = 0f;
            if (cooling && total > 0f) left = Mathf.Clamp01(cd / total);
            else if (gauge && entry != null) left = 1f - me.UltGauge;
            // (the seconds, the gauge's percent for an ultimate)
            string middle = locked ? Loc.T("잠김") : entry == null ? Loc.T("비어 있음") : left <= 0f ? null : gauge ? $"{me.UltGauge * 100f:0}%" : cd >= 10f ? $"{Mathf.CeilToInt(cd)}" : $"{cd:0.0}";
            HudSkill.Draw(r, new HudSkill.View
            {
                Icon = entry != null ? PawnRushSkillWindow.SkillIcon(id, me.Team) : null, Blank = me.Piece, Team = me.Team,
                Key = key, Name = entry != null ? Loc.T(entry.name) : null,   // R1174: in the language shown (the table has them since the codex)
                Look = running ? HudSkill.Look.Running : locked ? HudSkill.Look.Locked : entry == null ? HudSkill.Look.Out : left > 0f ? HudSkill.Look.Cooling : HudSkill.Look.Ready,
                Middle = middle, Small = locked ? OpensAt(me, k) : null, Done = 1f - left, Pop = Mathf.Clamp01(1f - (now - readyAt[k]) / 0.35f),
                Charges = entry != null && !locked ? charges : 0, Have = have
            }, scale);
            if (!running || entry == null) return null;
            string called = Loc.T(entry.name), stage = PawnRushSkillBed.StageName(me);
            string bare = called.TrimEnd('!', '~', ' ', '\uff01');
            return stage.StartsWith(bare, StringComparison.Ordinal) ? stage : called + "  " + stage;
        }

        /// <summary>The sheet over the row: a card a slot shown, with all of what it is.</summary>
        static void DrawSheet(RagdollPawn me, Func<int, string> keyName, PawnRushSkillParams s, Rect band, float scale)
        {
            int count = shown.Count;
            float cardW = Mathf.Min(320f * scale, (Screen.width - 40f) / count - 10f), gap = 10f;
            float inner = cardW - 24f;
            // The cards' heights: the tallest description sets them.
            float maxHow = 0f;
            smallWrap.fontSize = Mathf.RoundToInt(12f * scale);
            for (int i = 0; i < count; i++)
            {
                measure.text = HowOf(me, shown[i]);
                maxHow = Mathf.Max(maxHow, smallWrap.CalcHeight(measure, inner));
            }
            float cardH = 12f + 56f * scale + 8f + 22f + 24f + maxHow + 14f;
            float total = count * cardW + (count - 1) * gap;
            float x0 = (Screen.width - total) * 0.5f, y0 = Mathf.Max(10f, band.y - 40f * scale - cardH);
            for (int i = 0; i < count; i++)
            {
                int k = shown[i];
                var r = new Rect(x0 + i * (cardW + gap), y0, cardW, cardH);
                Fill(r, Panel);
                Frame(r, new Color(1f, 1f, 1f, 0.16f));
                float ix = r.x + 12f, iy = r.y + 12f, s56 = 56f * scale;
                string key = k == Support ? "G" : keyName != null ? KeyShort(keyName(k)) : "";
                int id = k == Support ? 0 : me.SlotSkill(k);
                var entry = id != 0 ? PawnRushSkillBook.Find(id) : null;
                var icon = id != 0 ? PawnRushSkillWindow.SkillIcon(id, me.Team) : null;
                var ir = new Rect(ix, iy, s56, s56);
                Fill(ir, Slot);
                if (icon != null) GUI.DrawTexture(ir, icon, ScaleMode.ScaleToFit, true);
                else if (k == Support)
                {
                    glyph.fontSize = Mathf.RoundToInt(28f * scale);
                    GUI.Label(ir, "♟", glyph);
                }
                int g = PawnRushSkillIds.GradeOf(id);
                Frame(ir, k == Support ? SupportTint : GradeTint[g], 2f);
                // The key and the name beside the picture.
                var keyBox = new Rect(ir.xMax + 10f, iy, 26f, 22f);
                Fill(keyBox, new Color(1f, 1f, 1f, 0.12f));
                keyStyle.fontSize = 13;
                GUI.Label(keyBox, key, keyStyle);
                name.fontSize = Mathf.RoundToInt(15f * scale);
                string title = k == Support ? "지원: " + RagdollPawn.SupportName(me.Piece) : entry != null ? entry.name : "비어 있음";
                GUI.Label(new Rect(keyBox.xMax + 8f, iy, r.xMax - keyBox.xMax - 20f, 22f), title, name);
                float ty = iy + 28f;
                float tx = ir.xMax + 10f;
                if (g > 0)
                {
                    tx += Tag(tx, ty, GradeName(g), GradeTint[g], 18f, 0.24f) + 4f;
                    float cd = PawnRushSkillWindow.CooldownOf(id, s);
                    int charges = me.SlotChargesMax(k);   // (PawnRushSkillTiming: one in the game's bundle)
                    Tag(tx, ty, (cd > 0f ? $"쿨 {cd:0.#}초" : "쿨 없음") + (charges > 1 ? $", {charges}회 충전" : ""), Ink, 18f, 0.08f);
                }
                else if (k == Support) Tag(tx, ty, "팀 선두만", SupportTint, 18f, 0.18f);
                // The hindrances under the picture.
                float cy = ir.yMax + 8f, cx = ix;
                if (id != 0)
                {
                    var facts = PawnRushSkillFacts.Cc(id, s);
                    if (facts.Length == 0) Tag(cx, cy, "CC 없음", Faint, 18f, 0.07f);
                    foreach (var f in facts)
                    {
                        float w = Tag(cx, cy, PawnRushSkillFacts.CcText(f), PawnRushSkillFacts.CcColor(f), 18f, 0.2f);
                        cx += w + 4f;
                        if (cx > r.xMax - 60f) break;
                    }
                }
                cy += 24f;
                GUI.Label(new Rect(ix, cy, inner, maxHow + 4f), HowOf(me, k), smallWrap);
            }
        }

        // R1145: the book keeps a skill's facts apart with " · ". On the sheet they are sentences: a comma inside brackets, after a
        // short word ("벽 · 기둥") and between the keys ("키 = 조준 · 좌클릭 = ..."), a full stop between the rest.
        static readonly string[] ListWords = { "벽", "기둥", "턱", "등", "옆", "묶임", "핀", "폰", "나이트", "비숍", "룩", "퀸", "킹" };

        static string Plain(string how)
        {
            if (string.IsNullOrEmpty(how)) return "";
            var text = new System.Text.StringBuilder(how.Length + 16);
            int depth = 0, from = 0;   // from: where the words since the last mark begin
            for (int i = 0; i < how.Length; i++)
            {
                char c = how[i];
                if (c == '(') depth++;
                else if (c == ')') depth = Mathf.Max(0, depth - 1);
                else if (c == '\n') { depth = 0; from = i + 1; }
                if (c != ' ' || i + 2 >= how.Length || how[i + 1] != '·' || how[i + 2] != ' ') { text.Append(c); continue; }
                string left = how.Substring(from, i - from).Trim();
                bool listed = depth > 0 || left.Length <= 4 || System.Array.IndexOf(ListWords, left.Substring(left.LastIndexOf(' ') + 1)) >= 0
                              || string.CompareOrdinal(how, i + 3, "좌클릭", 0, 3) == 0 || string.CompareOrdinal(how, i + 3, "우클릭", 0, 3) == 0
                              || string.CompareOrdinal(how, i + 3, "떼", 0, 1) == 0;
                bool ended = left.Length > 0 && ".!?".IndexOf(left[left.Length - 1]) >= 0;
                text.Append(ended ? " " : listed ? ", " : ". ");
                i += 2;
                from = i + 1;
            }
            return text.Replace(" — ", ": ").Replace("우클릭/", "우클릭이나 ").Replace("키/우클릭", "키나 우클릭").Replace("좌/우", "좌우").ToString();
        }

        static string HowOf(RagdollPawn me, int k)
        {
            if (k == Support) return Plain(RagdollPawn.SupportHow(me.Piece)) + "\n" + RagdollPawn.SupportRule;
            int id = me.SlotSkill(k);
            if (id == 0) return "이 칸은 비어 있어요. 스킬트리(F2)에서 넣어요.";
            string how = Plain(PawnRushSkillBook.How(id));
            return me.SlotLocked(k) ? how + "\n(아직 잠김: " + OpensAt(me, k) + "을 끝내면 열려요)" : how;
        }

        /// <summary>Where a locked slot opens (R965, the unlock timing: the pawn's E opens at the first under "폰 3칸").</summary>
        static string OpensAt(RagdollPawn me, int k)
        {
            var lo = me != null && me.PawnRushSkills != null ? me.PawnRushSkills.loadout : null;
            int games = lo != null ? lo.GamesToOpen(me.Piece, k) : (k == 0 ? 1 : 2);
            return games <= 1 ? "1코스 미니게임" : "2코스 미니게임";
        }
    }
}
