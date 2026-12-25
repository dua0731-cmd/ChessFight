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
    /// </summary>
    public static class PawnRushSkillBar
    {
        public const KeyCode SheetKey = KeyCode.F7;

        /// <summary>The bottom right's size against the 1280 x 720 canvas: every size and gap of the slots and the controls
        /// times this (R1010, user 12-05 "좀 커 ... 줄여줘": was 1).</summary>
        const float Dock = 0.8f;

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
        /// <remarks>R1010 (the HUD canvas "A안 3차", user 12-05: "스킬 하단 구간을 소드 파이트처럼", then "유니티에
        /// 넣어줘"): Sword Fight's bottom right as it stands - the skills as their pictures with no plate (a gold ring and a
        /// glow when ready, dim with the seconds on it while cooling), the key as a small cap on the corner, a bar and the
        /// name under each; to their right the controls drawn as a mouse with its button lit and as keyboard keys. No dark
        /// band, no piece name and no sheet key line any more.</remarks>
        public static void Draw(RagdollPawn me, Func<int, string> keyName, PawnRushSkillParams s)
        {
            if (me == null || s == null || s.loadout == null || Event.current.type != EventType.Repaint) return;
            EnsureStyles();
            var rules = s.loadout;
            float scale = HudGlass.Scale * Dock;     // the canvas's 1280 x 720, the bottom right at 80 %
            shown.Clear();
            for (int k = 0; k < PawnRushLoadout.Slots; k++)
            {
                bool normal = k < PawnRushLoadout.MaxNormal;
                if (normal ? k < rules.NormalSlotsOf(me.Piece) : rules.ultOn && me.SlotSkill(k) != 0) shown.Add(k);
            }
            if (rules.supportOn && RagdollPawn.HasSupport(me.Piece)) shown.Add(Support);

            // the controls: 125 px in from the right edge, their top 144 px over the bottom (times Dock: 100 and 115 on the canvas)
            float keysLeft = Screen.width - 125f * scale;
            Controls(keysLeft, Screen.height - 144f * scale, scale);
            if (shown.Count == 0) return;

            // the slots: 76 px, 22 px apart, the last 28 px left of the controls; their top 142 px over the bottom (times Dock:
            // 61 px, 18 apart, 22 left of the controls, 114 over the bottom)
            float box = 76f * scale, step = 98f * scale, right = keysLeft - 28f * scale;
            float y0 = Screen.height - 142f * scale, x0 = right - box - (shown.Count - 1) * step;
            float now = Time.unscaledTime;
            string doing = null;
            for (int i = 0; i < shown.Count; i++)
            {
                int k = shown[i];
                var r = new Rect(x0 + i * step, y0, box, box);
                string key = k == Support ? "G" : keyName != null ? KeyShort(keyName(k)) : k == 0 ? "F" : k == 1 ? "E" : k == 2 ? "R" : "Q";
                if (k == Support) DrawSupport(me, r, key, scale);
                else
                {
                    string d = DrawSlot(me, k, r, key, scale, now);
                    if (d != null) doing = d;
                }
            }
            var row = new Rect(x0, y0, right - x0, box);
            PawnRushFunHud.DrawKeyHints(me, shown, x0, y0, step, box, scale, keyName);   // 12-05 fun test: what F and E do, under them (PawnRushFunHud.cs)
            float barLeft = x0 - 8f * scale, barTop = y0 - 8f * scale;
            if (doing != null)
            {
                // R1174: on the rows it needs, upward from the slots, inside the screen's right edge
                // (and no wider than 320, to stay clear of the tutorial's card and the lines in the middle)
                float size = 15f * scale, room = Mathf.Min(320f * scale, 2f * (Screen.width - 12f * scale - row.center.x));
                var rows = HudRows.Words(doing, room, ref size, out float wide);
                float tall = HudRows.Tall(rows, size, 24f * scale), y = y0 - 10f * scale - tall;
                float line = tall / rows.Count;
                for (int i = 0; i < rows.Count; i++)
                    HudGlass.Text(new Rect(row.center.x - room * .5f, y + i * line, room, line), rows[i], HudGlass.Body, size, HudGlass.GoldText,
                                  TextAnchor.MiddleCenter, true, 2f * scale);
                barLeft = Mathf.Min(barLeft, row.center.x - wide * .5f);
                barTop = y;
            }
            HudRows.BarAt(barLeft, Screen.height - barTop + 4f * scale);
            if (SheetOpen) DrawSheet(me, keyName, s, row, Mathf.Clamp(Screen.height / 1080f, 0.75f, 1.6f));
        }

        /// <summary>The controls column (Sword Fight's): 다이빙, 잡기 and 질주 as the settings bind them, a drawn mouse with
        /// its button lit for a mouse button, a keyboard key otherwise.</summary>
        static void Controls(float x, float y, float s)
        {
            Control(x, y, GameKey.Shove, Loc.T("다이빙"), s);
            Control(x, y + 32f * s, GameKey.Grab, Loc.T("잡기"), s);
            Control(x, y + 64f * s, GameKey.Sprint, Loc.T("질주"), s);
        }

        static void Control(float x, float y, GameKey action, string label, float s)
        {
            var code = GameSettings.Key(action, 0);
            if (code == KeyCode.None) code = GameSettings.Key(action, 1);
            float h = 26f * s, w;
            if (code == KeyCode.Mouse0 || code == KeyCode.Mouse1)
            {
                w = h;
                var mouse = HudGlass.Mouse(code == KeyCode.Mouse1, h);
                var at = new Rect(x + (w - 18f * s) * .5f, y, 18f * s, h);
                HudGlass.Image(new Rect(at.x, at.y + 2f * s, at.width, at.height), mouse, 0f, .6f, 0f, ScaleMode.StretchToFill);
                HudGlass.Image(at, mouse, 1f, 1f, 0f, ScaleMode.StretchToFill);
            }
            else
            {
                string cap = GameSettings.KeyCap(action);
                w = Mathf.Max(h, HudGlass.Width(cap, HudGlass.Body, 11f * s, true) + 14f * s);
                HudGlass.Round(new Rect(x, y + 2f * s, w, h), new Color(0f, 0f, 0f, .45f), 5f * s);
                HudGlass.KeyCap(new Rect(x, y, w, h), cap, s);
            }
            HudGlass.Text(new Rect(x + w + 9f * s, y, 120f * s, h), label, HudGlass.Body, 12f * s, HudGlass.Alpha(HudGlass.Ivory, .85f),
                          TextAnchor.MiddleLeft, true, 1f * s);
        }

        static string KeyShort(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            int cut = key.IndexOf(' ');
            return cut > 0 ? key.Substring(0, cut) : key;
        }

        /// <summary>One slot: its picture (dim while it cools, is locked or its gauge fills), the seconds or the gauge on it,
        /// its ring (gold with a glow when ready, faint otherwise, breathing gold while under way), its ready spring, its
        /// key cap, the bar and the name under it. Returns what it is doing (under way), else null.</summary>
        static string DrawSlot(RagdollPawn me, int k, Rect r, string key, float scale, float now)
        {
            int id = me.SlotSkill(k);
            var entry = id != 0 ? PawnRushSkillBook.Find(id) : null;
            bool locked = me.SlotLocked(k), running = me.ActiveSlot == k;
            bool gauge = me.UltOnGauge(k);
            float cd = me.SlotCooldown(k), total = me.SlotCooldownTotal(k);
            // Charges (PawnRushSkillTiming, 12-05; none in the game's bundle): ready while one is there, the seconds and the
            // curtain only when none is; the bar fills with the one coming back, and how many are there sits on the corner.
            int charges = gauge ? 1 : me.SlotChargesMax(k), have = 0;
            float barCd = 0f;
            if (charges > 1)
            {
                have = me.SlotCharges(k);
                barCd = me.SlotChargeCooldown(k);
                cd = have > 0 ? 0f : barCd;
            }
            bool cooling = !gauge && cd > 0.05f && entry != null;
            // Ready at last: a flash and a spring for a third of a second (with charges, each one back too).
            if (coolingWas[k] && !cooling) readyAt[k] = now;
            coolingWas[k] = cooling;
            if (charges > 1 && have > chargesWas[k] && chargesWas[k] >= 0) readyAt[k] = now;
            chargesWas[k] = charges > 1 ? have : -1;
            float pop = Mathf.Clamp01(1f - (now - readyAt[k]) / 0.35f);
            var slot = pop > 0f ? Grow(r, 1f + 0.12f * pop * pop) : r;
            float radius = 10f * scale;

            float left = 0f;
            if (cooling && total > 0f) left = Mathf.Clamp01(cd / total);
            else if (gauge && entry != null) left = 1f - me.UltGauge;
            bool ready = entry != null && !locked && left <= 0f;
            float barLeft = charges > 1 && barCd > 0.05f && total > 0f ? Mathf.Clamp01(barCd / total) : left;   // (one charge: the same)

            // the ring and the glow first, under the picture
            if (running) Ring(Grow(slot, 1f + 0.03f * Mathf.Sin(now * 9f)), HudGlass.Gold, 3f * scale, 18f * scale, .7f, radius);
            else if (ready) Ring(slot, HudGlass.Gold, 1.5f * scale, 16f * scale, .55f, radius);
            else Ring(slot, HudGlass.Alpha(HudGlass.Kick, .45f), Mathf.Max(1f, scale), 0f, 0f, radius);
            // the picture
            HudGlass.Round(slot, new Color(30 / 255f, 24 / 255f, 18 / 255f, .95f), radius);
            if (entry != null) HudGlass.Image(slot, PawnRushSkillWindow.SkillIcon(id, me.Team), ready || running ? 1f : 0.42f, 1f, radius, ScaleMode.StretchToFill);
            else HudGlass.Text(slot, "비어 있음", HudGlass.Body, 11f * scale, HudGlass.Alpha(HudGlass.Ivory, .6f), TextAnchor.MiddleCenter, true);
            // the seconds (the gauge's percent for an ultimate) on the dimmed picture
            if (left > 0f && !locked)
            {
                string text = gauge ? $"{me.UltGauge * 100f:0}%" : cd >= 10f ? $"{Mathf.CeilToInt(cd)}" : $"{cd:0.0}";
                HudGlass.Text(slot, text, HudGlass.Display(text), (gauge ? 18f : 26f) * scale, HudGlass.Ivory, TextAnchor.MiddleCenter, false, 2f * scale);
            }
            if (locked)
            {
                HudGlass.Round(slot, new Color(0f, 0f, 0f, 0.55f), radius);
                HudGlass.Text(new Rect(slot.x, slot.y + slot.height * 0.2f, slot.width, slot.height * 0.32f), Loc.T("잠김"), HudGlass.Display(Loc.T("잠김")), 15f * scale,
                              HudGlass.Ivory, TextAnchor.MiddleCenter, false, 1.5f * scale);
                HudGlass.Text(new Rect(slot.x, slot.y + slot.height * 0.52f, slot.width, slot.height * 0.3f), OpensAt(me, k), HudGlass.Body, 9f * scale,
                              HudGlass.Alpha(HudGlass.Ivory, .75f), TextAnchor.MiddleCenter, true, 1f * scale);
            }
            if (pop > 0f) HudGlass.Round(slot, new Color(1f, 1f, 1f, 0.5f * pop), radius);
            if (charges > 1 && entry != null && !locked)
            {
                // How many charges are there: a small number on the bottom right corner, gold while one is.
                float h = 20f * scale;
                var count = new Rect(slot.xMax - h + 4f * scale, slot.yMax - h + 4f * scale, h, h);
                HudGlass.Round(new Rect(count.x, count.y + 2f * scale, count.width, count.height), new Color(0f, 0f, 0f, .5f), 6f * scale);
                HudGlass.Round(count, have > 0 ? HudGlass.Gold : new Color(40 / 255f, 32 / 255f, 24 / 255f, .95f), 6f * scale);
                HudGlass.Text(count, have.ToString(), HudGlass.Body, 12f * scale, have > 0 ? HudGlass.Dark : HudGlass.Ivory, TextAnchor.MiddleCenter, true);
            }
            Cap(slot, key, ready || running, scale);
            // the bar under it: full when ready, filling while it cools; the name under that
            var bar = new Rect(r.x, r.y + 82f * scale, r.width, Mathf.Max(2f, 3f * scale));
            HudGlass.Round(bar, HudGlass.Alpha(HudGlass.Kick, .22f), 0f);
            if (entry != null && !locked) HudGlass.Round(new Rect(bar.x, bar.y, bar.width * (1f - barLeft), bar.height), HudGlass.Gold, 0f);
            if (entry != null)
            {
                // R1174: the name in the language shown (the table has them since the codex), smaller where it would reach the next one's
                string name = Loc.T(entry.name);
                // (Russian, English), and on two rows when that is still not enough.
                float size = 13f * scale, wide = HudGlass.Width(name, HudGlass.Body, size, true), room = 93f * scale;
                if (wide > room * 1.2f && name.IndexOf(' ') > 0)
                {
                    float small = Mathf.Max(8f, Mathf.Floor(11f * scale)), tall = 12f * scale, y = r.y + 85f * scale;
                    foreach (string part in HudGlass.Rows(name, room, small, true))
                    {
                        HudGlass.Text(new Rect(r.center.x - 60f * scale, y, 120f * scale, tall), part, HudGlass.Body, small, HudGlass.Ivory, TextAnchor.MiddleCenter, true, 1f * scale);
                        y += tall;
                    }
                }
                else
                {
                    if (wide > room) size = Mathf.Max(8f, Mathf.Floor(size * room / wide));
                    HudGlass.Text(new Rect(r.center.x - 60f * scale, r.y + 89f * scale, 120f * scale, 18f * scale), name, HudGlass.Body, size,
                                  HudGlass.Ivory, TextAnchor.MiddleCenter, true, 1f * scale);
                }
            }
            if (!running || entry == null) return null;
            string called = Loc.T(entry.name), stage = PawnRushSkillBed.StageName(me);
            string bare = called.TrimEnd('!', '~', ' ', '\uff01');
            return stage.StartsWith(bare, StringComparison.Ordinal) ? stage : called + "  " + stage;
        }

        /// <summary>The support (G): the piece's glyph in teal on the slot's dark square, a teal ring, its cap, bar and name.</summary>
        static void DrawSupport(RagdollPawn me, Rect r, string key, float scale)
        {
            float radius = 10f * scale;
            Ring(r, new Color(SupportTint.r, SupportTint.g, SupportTint.b, 0.8f), 1.5f * scale, 0f, 0f, radius);
            HudGlass.Round(r, new Color(30 / 255f, 24 / 255f, 18 / 255f, .95f), radius);
            glyph.fontSize = Mathf.RoundToInt(36f * scale);
            GUI.Label(r, me.Piece switch { PieceKind.Knight => "♞", PieceKind.Bishop => "♝", PieceKind.Rook => "♜", PieceKind.Queen => "♛", _ => "♟" }, glyph);
            Cap(r, key, false, scale);
            var bar = new Rect(r.x, r.y + 82f * scale, r.width, Mathf.Max(2f, 3f * scale));
            HudGlass.Round(bar, new Color(SupportTint.r, SupportTint.g, SupportTint.b, 0.8f), 0f);
            HudGlass.Text(new Rect(r.center.x - 60f * scale, r.y + 89f * scale, 120f * scale, 18f * scale), "지원", HudGlass.Body, 13f * scale,
                          SupportTint, TextAnchor.MiddleCenter, true, 1f * scale);
        }

        /// <summary>A line just outside the rounded square (the canvas's box-shadow 0 0 0 line) and a soft glow round it.</summary>
        static void Ring(Rect r, Color colour, float line, float glow, float glowAlpha, float radius)
        {
            for (int i = 4; i >= 1 && glow > 0f; i--)
            {
                float g = glow * i / 4f;
                HudGlass.Round(new Rect(r.x - g, r.y - g, r.width + 2f * g, r.height + 2f * g), new Color(colour.r, colour.g, colour.b, glowAlpha * .16f), radius + g);
            }
            HudGlass.Round(new Rect(r.x - line, r.y - line, r.width + 2f * line, r.height + 2f * line), colour, radius + line, line);
        }

        /// <summary>The key's small cap on the slot's top left corner: gold when the skill can be used, dark otherwise.</summary>
        static void Cap(Rect r, string key, bool on, float scale)
        {
            if (string.IsNullOrEmpty(key)) return;
            float h = 22f * scale, w = Mathf.Max(h, HudGlass.Width(key, HudGlass.Body, 12f * scale, true) + 10f * scale);
            var cap = new Rect(r.x - 7f * scale, r.y - 7f * scale, w, h);
            HudGlass.Round(new Rect(cap.x, cap.y + 2f * scale, cap.width, cap.height), new Color(0f, 0f, 0f, .5f), 6f * scale);
            if (on) HudGlass.Round(cap, HudGlass.Gold, 6f * scale);
            else
            {
                HudGlass.Round(cap, new Color(40 / 255f, 32 / 255f, 24 / 255f, .95f), 6f * scale);
                HudGlass.Round(cap, HudGlass.Line, 6f * scale, Mathf.Max(1f, scale));
            }
            HudGlass.Text(cap, key, HudGlass.Body, 12f * scale, on ? HudGlass.Dark : HudGlass.Ivory, TextAnchor.MiddleCenter, true);
        }

        static Rect Grow(Rect r, float k) => new Rect(r.center.x - r.width * k * 0.5f, r.center.y - r.height * k * 0.5f, r.width * k, r.height * k);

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
