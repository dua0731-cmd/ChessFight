using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1157: what the Esc menu shows, as the user picked it on 2026-12-23 (drafts 3-A for a match, 2-A for the practice yard; the
    // tutorial's in the same look). Lengths at 1280 x 720, GameMenu.Look.cs.
    //   - In every one: what this place is as the heading, the way back, settings, and the ways out under a line. No button writes its key.
    //   - A match: 경기 진행 중 and that the menu stops nothing; the way back first and gold; 게임 나가기 red, asked first with what it costs,
    //     남아서 계속하기 gold beside the red 나가기.
    //   - The yard: without a matching the two modes as pictures and a gold 매칭 시작 first (so the way back is a plain button there);
    //     while matching the matching card stays lit over it and 매칭 취소 is the last. Nothing here asks.
    // R1185: narrower and closer together (a desktop game's menu, not a phone's), the place's name in place of the word 메뉴.
    public sealed partial class GameMenu
    {
        const float PageWide = 304f, YardWide = 372f, AskWide = 420f, Side = 22f, Main = 42f, Plain = 37f, Gap = 8f;

        // The page's size is known before it is drawn: it is centred, no higher than `least`, and smaller on a window too low for it.
        void Begin(float w, float h, float least = 0f)
        {
            u = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            float room = Screen.height - 16f;
            if ((h + least) * u > room) u = room / (h + least);
            float top = Mathf.Max(least * u, (Screen.height - h * u) * .5f);
            at = new Vector2(Mathf.Round((Screen.width - w * u) * .5f), Mathf.Round(top + (1f - Eased(shown)) * 10f * u));
        }

        static float Eased(float t) => 1f - (1f - t) * (1f - t);

        void OnGUI()
        {
            if (!open || current != this || SettingsWindow.IsOpen) return;
            GUI.depth = -100;
            if (Painting && shownFrame != Time.frameCount)
            {
                shownFrame = Time.frameCount;
                shown = Mathf.MoveTowards(shown, 1f, Mathf.Min(Time.unscaledDeltaTime, .05f) / ShowTime);
            }
            if (tutorial) DrawTutorial();
            else if (yard) DrawYard();
            else DrawMatch();
        }

        // The heading: "폰 러쉬  5 대 5", and what is going on at its right end.
        void Head(string where, string more, float wide, string state, Color colour)
        {
            const float y = 17f, tall = 30f;
            float iw = wide - Side * 2f, stateWide = string.IsNullOrEmpty(state) ? 0f : Wide(state, 11.4f, FontStyle.Bold);
            float room = iw - (stateWide > 0f ? stateWide + 30f : 0f), moreWide = string.IsNullOrEmpty(more) ? 0f : Wide(more, 12.6f, FontStyle.Bold) + 10f;
            float size = 23f, need = Wide(where, size, FontStyle.BoldAndItalic);
            if (need > room - moreWide) { size *= Mathf.Max(.6f, (room - moreWide) / need); need = Mathf.Min(need, room - moreWide); }
            Say(where, Place(Side, y, need + 4f, tall), size, FontStyle.BoldAndItalic, White, TextAnchor.MiddleLeft);
            if (moreWide > 0f) Say(more, Place(Side + need + 10f, y + 2.5f, room - need - 10f, tall), 12.6f, FontStyle.Bold, GoldText, TextAnchor.MiddleLeft);
            if (stateWide > 0f) Say(state, Place(Side, y + 2.5f, iw, tall), 11.4f, FontStyle.Bold, colour, TextAnchor.MiddleRight);
        }

        // ---------- a match ----------

        void DrawMatch()
        {
            Shade(MatchDim);
            if (confirm) { DrawLeave(); return; }
            bool guard = TeamGuardSetting.Shown;   // 팀원 방해 막기, 폰 러쉬 추가판 only
            float h = guard ? 251f + GuardTall : 251f;
            Begin(PageWide, h);
            Panel(PageWide, h);
            float iw = PageWide - Side * 2f;
            var head = online ? HeadOf() : (mode: "", size: "");
            // 경기 진행 중, a red dot before it, at the right end.
            string live = Loc.T("경기 진행 중");
            Head(string.IsNullOrEmpty(head.mode) ? Loc.T("메뉴") : head.mode, head.size, PageWide, live, LiveText);
            Fill(Place(PageWide - Side - Wide(live, 11.4f, FontStyle.Bold) - 13f, 31f, 7f, 7f), LiveDot, 3.5f);
            Say(Loc.T("메뉴를 열어도 경기는 멈추지 않습니다"), Place(Side, 50f, iw, 18f), 11.4f, FontStyle.Bold, Soft, TextAnchor.MiddleLeft);
            float y = 79f;
            if (Button("back", Side, y, iw, Main, Loc.T("게임으로 돌아가기"), HudGlass.Wood.Gold, 17f, MenuSound.Kind.Close)) { SetOpen(false); return; }
            y += Main + Gap + 1f;
            if (Button("settings", Side, y, iw, Plain, Loc.T("설정"), HudGlass.Wood.Walnut, 13.4f, MenuSound.Kind.None)) { SettingsWindow.Open(); return; }
            y += Plain + 10f;
            if (guard) y = DrawTeamGuard(y, iw);
            Line(Side, y, iw);
            if (Button("leave", Side, y + 11f, iw, Plain, Loc.T("게임 나가기"), HudGlass.Wood.Red, 13.4f, MenuSound.Kind.None)) Ask(true);
        }

        const float GuardTall = 91f;

        // 팀원 방해 막기 (dy, 2026-12-30: on or off, and which way, both picked here): three chips and what the picked one does. A prototype: Korean only.
        float DrawTeamGuard(float y, float iw)
        {
            Line(Side, y, iw);
            Say("팀원 방해 막기", Place(Side, y + 8f, iw, 18f), 12.6f, FontStyle.Bold, White, TextAnchor.MiddleLeft);
            int mode = TeamGuardSetting.Mode;
            float wide = (iw - 16f) / 3f;
            for (int i = 0; i < GuardNames.Length; i++)
                if (SizeChip("guard " + i, Side + i * (wide + 8f), y + 30f, wide, 32f, GuardNames[i], i == mode, true)) TeamGuardSetting.Mode = i;
            Say(GuardSays[mode], Place(Side, y + 67f, iw, 16f), 11.4f, FontStyle.Bold, Soft, TextAnchor.MiddleLeft);
            return y + GuardTall;
        }

        static readonly string[] GuardNames = { "끄기", "딱딱하게", "말랑하게" };
        static readonly string[] GuardSays = { "팀원이 부딪히면 나도 밀립니다", "팀원이 부딪혀도 나는 꿈쩍도 하지 않습니다", "나를 민 팀원이 흐물흐물 옆으로 미끄러집니다" };

        static (string mode, string size) HeadOf()
        {
            try { return OnlineHead?.Invoke() ?? ("", ""); }
            catch (Exception e) { Debug.LogException(e); return ("", ""); }
        }

        // "정말 나가시겠습니까?": what it costs (red-edged box), then staying in gold beside leaving in red.
        void DrawLeave()
        {
            string now = null;
            try { now = online ? OnlineCost?.Invoke() : null; }
            catch (Exception e) { Debug.LogException(e); }
            var said = new List<(string, Color)>();
            if (!string.IsNullOrEmpty(now)) said.Add((now, WarnText));
            said.Add((warning, White));
            if (Question(Loc.T("정말 나가시겠습니까?"), said, true, Loc.T("남아서 계속하기"), Loc.T("나가기"))) Leave();
        }

        // A question over the menu: its words, a red strip beside them where something is lost, the way back gold on the left, the way on at
        // the right. True: on.
        bool Question(string title, List<(string text, Color colour)> said, bool warn, string stay, string go)
        {
            const float w = AskWide, iw = w - Side * 2f, size = 12.6f, line = 19f, gap = 7f;
            Begin(w, 250f);   // (the lines are broken at this size, whatever the panel's height comes to)
            float tall = 0f;
            var lines = new List<string[]>();
            foreach (var (text, _) in said)
            {
                var broken = Lines(text, size, FontStyle.Bold, iw - 18f);
                lines.Add(broken);
                tall += broken.Length * line;
            }
            tall += gap * (said.Count - 1);
            float h = 62f + tall + 20f + Main + 22f;
            Begin(w, h);
            Panel(w, h, warn);
            Say(title, Place(Side, 17f, iw, 32f), 23f, FontStyle.BoldAndItalic, White, TextAnchor.MiddleLeft);
            Fill(Place(Side + 1f, 62f, 3.4f, tall), warn ? LiveDot : GoldText, 0f);
            float y = 62f;
            for (int i = 0; i < lines.Count; i++, y += gap)
                foreach (string one in lines[i])
                {
                    Say(one, Place(Side + 16f, y, iw - 16f, line), size, FontStyle.Bold, said[i].colour, TextAnchor.MiddleLeft);
                    y += line;
                }
            y = 62f + tall + 20f;
            float bw = (iw - 12f) * .5f;
            if (Button("stay", Side, y, bw, Main, stay, HudGlass.Wood.Gold, 15.4f, MenuSound.Kind.None)) { Ask(false); return false; }
            return Button("go", Side + bw + 12f, y, bw, Main, go, warn ? HudGlass.Wood.Red : HudGlass.Wood.Walnut, 13.4f, MenuSound.Kind.Confirm);
        }

        // ---------- the practice yard ----------

        void DrawYard()
        {
            bool matching = Ask(yardMatching, false), lead = Ask(yardLead, false);
            bool starting = !matching && yardStart != null && Ask(yardStart.Shown, false), far = matching && Ask(yardFar, false);
            if (!matching || Time.frameCount - shadeTakenFrame > 1) Shade(YardDim);
            string mode = starting ? Ask(yardStart.Mode) : "", blocked = starting ? Ask(yardStart.Blocked) : "";
            int[] sizes = starting ? AskSizes(yardStart.Sizes) : null;
            bool chips = sizes != null && sizes.Length > 1;
            float iw = YardWide - Side * 2f;
            Begin(YardWide, 470f);
            var why = blocked == "" ? null : Lines(blocked, 11.4f, FontStyle.Bold, iw);

            float backTall = starting ? Plain : Main;
            float h = 62f + (starting ? TileTall + 10f + (chips ? 32f + 11f : 0f) + 48f + (why != null ? 7f + why.Length * 16f : 23f) + 11f + 11f : 0f)
                    + backTall + Gap + 1f + Plain + 10f + 11f + Plain + (lead ? 33f : 0f) + (matching ? (lead ? 6f : Gap + 1f) + Plain : 0f) + (far ? Plain + Gap + 1f : 0f) + 22f;
            // (while matching: under the matching card, PracticeYardHud)
            Begin(YardWide, h, matching ? 128f : 0f);
            Panel(YardWide, h);
            int party = 0;
            try { party = YardParty?.Invoke() ?? 0; }
            catch (Exception e) { Debug.LogException(e); }
            Head(Loc.T("연습장"), "", YardWide, party > 1 ? Loc.F("파티 {0}명", party) : "", Soft);
            float y = 62f;
            // One gold button on the page: 매칭 시작 when there is one.
            if (starting)
            {
                if (DrawYardStart(ref y, iw, mode, chips ? sizes : null, why)) return;
                y += 11f;
                Line(Side, y, iw);
                y += 11f;
            }
            if (Button("back", Side, y, iw, backTall, Loc.T("게임으로 돌아가기"), starting ? HudGlass.Wood.Walnut : HudGlass.Wood.Gold, starting ? 13.4f : 17f, MenuSound.Kind.Close)) { SetOpen(false); return; }
            y += backTall + Gap + 1f;
            if (Button("settings", Side, y, iw, Plain, Loc.T("설정"), HudGlass.Wood.Walnut, 13.4f, MenuSound.Kind.None)) { SettingsWindow.Open(); return; }
            y += Plain + 10f;
            Line(Side, y, iw);
            y += 11f;
            if (Button("lobby", Side, y, iw, Plain, Loc.T("로비로 가기"), HudGlass.Wood.Walnut, 13.4f))
            {
                var go = yardLeave;
                bool all = lead && withParty;
                SetOpen(false);
                try { go?.Invoke(all); }
                catch (Exception e) { Debug.LogException(e); }
                return;
            }
            y += Plain;
            // R918: the leader's 파티와 나가기, under 로비로 가기.
            if (lead)
            {
                if (Check("party", Side, y + 6f, iw, Loc.T("파티와 나가기"), withParty)) withParty = !withParty;
                y += 33f;
            }
            if (!matching) return;
            y += lead ? 6f : Gap + 1f;
            if (far)
            {
                // (the menu shuts on it: 매칭 취소 would come up under the pointer in its place)
                if (Button("far", Side, y, iw, Plain, Loc.T("먼 방도 찾기"), HudGlass.Wood.Walnut, 13.4f, MenuSound.Kind.Confirm))
                {
                    var look = yardLookFar;
                    SetOpen(false);
                    try { look?.Invoke(); }
                    catch (Exception e) { Debug.LogException(e); }
                    return;
                }
                y += Plain + Gap + 1f;
            }
            bool held = GamePad.HeldToCancel(out float share);   // R1237: B held is this button
            TouchOf("cancel", false, false).Fill = share;
            if (held) MenuSound.Play(MenuSound.Kind.Click);
            if (Button("cancel", Side, y, iw, Plain, Loc.T("매칭 취소"), HudGlass.Wood.Red, 13.4f) || held)
            {
                var cancel = yardCancel;
                SetOpen(false);
                try { cancel?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        // R1047: a matching started from the yard - the modes, their sizes where there are several, 매칭 시작 (off, with why under it,
        // while it cannot). True once it has been started.
        bool DrawYardStart(ref float y, float iw, string mode, int[] sizes, string[] why)
        {
            modes.Clear();
            foreach (var m in GameModes.All) if (m.Playable) modes.Add(m);
            float w = (iw - 10f * (modes.Count - 1)) / Mathf.Max(1, modes.Count);
            for (int i = 0; i < modes.Count; i++)
            {
                var m = modes[i];
                // The party's own (its Pawn Rush version on Pawn Rush's tile) is lit.
                bool on = GameModes.CardKey(mode) == m.Key;
                if (ModeTile("mode " + m.Key, Side + i * (w + 10f), y, w, Loc.T(m.Name), Crest(m.Key), on)) Call(yardStart.PickMode, m.Key);
            }
            y += TileTall + 10f;
            int size = MatchFormat.Fixed(mode);
            if (size <= 0) try { size = yardStart.Size?.Invoke() ?? 0; } catch (Exception e) { Debug.LogException(e); }
            if (sizes != null)
            {
                int least = 0;
                try { least = yardStart.Least?.Invoke() ?? 0; }
                catch (Exception e) { Debug.LogException(e); }
                float sw = (iw - 10f * (sizes.Length - 1)) / sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                    if (SizeChip("size " + sizes[i], Side + i * (sw + 10f), y, sw, 32f, Loc.F("{0} 대 {1}", sizes[i], sizes[i]), sizes[i] == size, sizes[i] >= least))
                        Call(yardStart.PickSize, sizes[i]);
                y += 43f;
            }
            bool started = Button("start", Side, y, iw, 48f, Loc.T("매칭 시작"), HudGlass.Wood.Gold, 21f, MenuSound.Kind.MatchStart, why == null);
            y += 48f;
            if (why != null)
            {
                y += 7f;
                foreach (string line in why)
                {
                    Say(line, Place(Side, y, iw, 16f), 11.4f, FontStyle.Bold, WarnText, TextAnchor.MiddleCenter);
                    y += 16f;
                }
            }
            else
            {
                // (Sword Fight's size is written nowhere: the user 12-05, "소드 파이트는 4대4 고정 글씨 띄우지 마")
                Say(MatchFormat.Fixed(mode) > 0 ? Loc.F("{0} 상대를 찾습니다", Loc.T(GameModes.Resolve(mode).Name)) : Looking(size),
                    Place(Side, y + 7f, iw, 16f), 11.4f, FontStyle.Bold, Soft, TextAnchor.MiddleCenter);
                y += 23f;
            }
            if (!started) return false;
            var start = yardStart.Start;
            SetOpen(false);
            try { start?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            return true;
        }

        readonly List<GameModeInfo> modes = new List<GameModeInfo>();

        // "5 대 5로 찾습니다", "6 대 6으로 찾습니다": the particle goes with how the number is read.
        static string Looking(int size) =>
            size == 3 || size == 6 ? Loc.F("{0} 대 {1}으로 찾습니다", size, size) : Loc.F("{0} 대 {1}로 찾습니다", size, size);

        static int[] AskSizes(Func<int[]> sizes)
        {
            try { return sizes?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); return null; }
        }

        static void Call<T>(Action<T> action, T value)
        {
            try { action?.Invoke(value); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ---------- the tutorial ----------

        void DrawTutorial()
        {
            Shade(MatchDim);
            if (confirm)
            {
                var said = new List<(string, Color)>
                {
                    (Loc.T("로비로 돌아가고, 튜토리얼은 마친 것으로 처리됩니다."), White),
                    (Loc.T("설정의 '튜토리얼 다시 하기'로 언제든 다시 할 수 있습니다."), Soft),
                };
                if (Question(Loc.T("튜토리얼을 건너뛰시겠습니까?"), said, false, Loc.T("계속 배우기"), Loc.T("로비로 가기"))) Leave();
                return;
            }
            bool done = Ask(finished, false), free = done || Ask(canLeave, true);
            string note = free ? "" : Ask(locked);
            float iw = PageWide - Side * 2f;
            Begin(PageWide, 226f);
            var why = note == "" ? null : Lines(note, 11.4f, FontStyle.Bold, iw);
            string step = Ask(progress);
            float y = string.IsNullOrEmpty(step) ? 62f : 79f;   // (as in a match: a second line under the title pushes the buttons down)
            float h = y + Main + Gap + 1f + Plain + 10f + 11f + Plain + (why != null ? 7f + why.Length * 16f : 0f) + 22f;
            Begin(PageWide, h);
            Panel(PageWide, h);
            // 일시정지, two bars before it: unlike a match, the tutorial waits for the player.
            string held = Loc.T("일시정지");
            Head(Loc.T("튜토리얼"), "", PageWide, held, GoldText);
            float bar = PageWide - Side - Wide(held, 11.4f, FontStyle.Bold) - 13f;
            Fill(Place(bar, 30f, 2.6f, 9f), GoldText, 0f);
            Fill(Place(bar + 5.2f, 30f, 2.6f, 9f), GoldText, 0f);
            if (!string.IsNullOrEmpty(step)) Say(step, Place(Side, 50f, iw, 18f), 11.4f, FontStyle.Bold, Soft, TextAnchor.MiddleLeft);
            if (Button("back", Side, y, iw, Main, Loc.T("튜토리얼로 돌아가기"), HudGlass.Wood.Gold, 17f, MenuSound.Kind.Close)) { SetOpen(false); return; }
            y += Main + Gap + 1f;
            if (Button("settings", Side, y, iw, Plain, Loc.T("설정"), HudGlass.Wood.Walnut, 13.4f, MenuSound.Kind.None)) { SettingsWindow.Open(); return; }
            y += Plain + 10f;
            Line(Side, y, iw);
            y += 11f;
            if (Button("leave", Side, y, iw, Plain, done ? Loc.T("로비로 가기") : Loc.T("튜토리얼 건너뛰기"), HudGlass.Wood.Walnut, 13.4f,
                       done ? MenuSound.Kind.Click : MenuSound.Kind.None, free))
            {
                if (done) Leave(); else Ask(true);
                return;
            }
            if (why == null) return;
            y += Plain + 7f;
            foreach (string line in why)
            {
                Say(line, Place(Side, y, iw, 16f), 11.4f, FontStyle.Bold, Soft, TextAnchor.MiddleCenter);
                y += 16f;
            }
        }
    }
}
