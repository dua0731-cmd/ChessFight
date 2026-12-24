using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1157: what the Esc menu shows, as the user picked it on 2026-12-23 (drafts 3-A for a match, 2-A for the practice yard; the
    // tutorial's in the same look). Lengths at 1280 x 720, GameMenu.Look.cs.
    //   - In every one: what this place is on the top line, 메뉴, the way back as the first button, settings, and the ways out under a
    //     line. No button writes its key.
    //   - A match: 경기 진행 중 and that the menu stops nothing; 게임 나가기 red, asked first with what it costs, 남아서 계속하기 gold
    //     beside the red 나가기.
    //   - The yard: without a matching the two modes as pictures and a gold 매칭 시작 (so the way back is a plain button there);
    //     while matching the matching card stays lit over it and 매칭 취소 is the last. Nothing here asks.
    public sealed partial class GameMenu
    {
        const float PageWide = 420f, AskWide = 460f, Side = 28f;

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

        // "폰 러쉬 | 5 대 5" at the panel's top left.
        void Head(string where, string more, float room)
        {
            const float y = 27f, tall = 20f;
            float x = Side;
            if (!string.IsNullOrEmpty(where))
            {
                Say(where, Place(x, y, room, tall), 15f, FontStyle.Bold, White, TextAnchor.MiddleLeft);
                x += Wide(where, 15f, FontStyle.Bold);
            }
            if (string.IsNullOrEmpty(more)) return;
            if (x > Side)
            {
                Fill(Place(x + 10f, y + 4f, 1f, 13f), C(255, 239, 215, .4f), 0f);
                x += 21f;
            }
            Say(more, Place(x, y, Side + room - x, tall), 15f, FontStyle.Bold, GoldText, TextAnchor.MiddleLeft);
        }

        void Title(string text, float y, float size) =>
            Say(text, Place(Side + 1f, y, PageWide - Side * 2f, size + 8f), size, FontStyle.BoldAndItalic, White, TextAnchor.MiddleLeft);

        // ---------- a match ----------

        void DrawMatch()
        {
            Shade(MatchDim);
            if (confirm) { DrawLeave(); return; }
            Begin(PageWide, 350f);
            Panel(PageWide, 350f, Edge);
            float iw = PageWide - Side * 2f;
            var head = online ? HeadOf() : (mode: "", size: "");
            // 경기 진행 중, a red dot before it, at the right end.
            string live = Loc.T("경기 진행 중");
            float liveWide = Wide(live, 14f, FontStyle.Bold);
            Head(head.mode, head.size, iw - liveWide - 28f);
            Say(live, Place(Side, 27f, iw, 20f), 14f, FontStyle.Bold, LiveText, TextAnchor.MiddleRight);
            Fill(Place(PageWide - Side - liveWide - 16f, 33f, 8f, 8f), LiveDot, 4f);
            Title(Loc.T("메뉴"), 50f, 34f);
            Say(Loc.T("메뉴를 열어도 경기는 멈추지 않습니다"), Place(Side, 97f, iw, 20f), 15f, FontStyle.Normal, Soft, TextAnchor.MiddleLeft);
            if (Button("back", Side, 129f, iw, 56f, Loc.T("게임으로 돌아가기"), GoldLook, 19f, MenuSound.Kind.Close)) { SetOpen(false); return; }
            if (Button("settings", Side, 197f, iw, 50f, Loc.T("설정"), WoodLook, 17f, MenuSound.Kind.None)) { SettingsWindow.Open(); return; }
            Line(Side, 259f, iw);
            if (Button("leave", Side, 272f, iw, 50f, Loc.T("게임 나가기"), RedLook, 17f, MenuSound.Kind.None)) Ask(true);
        }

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
            if (Question(Loc.T("정말 나가시겠습니까?"), said, WarnEdge, C(106, 32, 26, .42f), Loc.T("남아서 계속하기"), Loc.T("나가기"), RedLook)) Leave();
        }

        // A question over the menu: its words in a box, the way back gold on the left, the way on at the right. True: on.
        bool Question(string title, List<(string text, Color colour)> said, Color edge, Color box, string stay, string go, Look goLook)
        {
            const float w = AskWide, iw = w - Side * 2f, size = 15f, line = 23f, gap = 8f;
            Begin(w, 308f);   // (the lines are broken at this size, whatever the panel's height comes to)
            float tall = 28f;
            var lines = new List<string[]>();
            foreach (var (text, _) in said)
            {
                var broken = Lines(text, size, FontStyle.Bold, iw - 38f);
                lines.Add(broken);
                tall += broken.Length * line;
            }
            tall += gap * (said.Count - 1);
            float h = 77f + tall + 24f + 54f + 23f;
            Begin(w, h);
            Panel(w, h, edge);
            Say(title, Place(Side + 1f, 27f, iw, 38f), 30f, FontStyle.BoldAndItalic, White, TextAnchor.MiddleLeft);
            Plate(Place(Side, 77f, iw, tall), box, edge, 4f);
            float y = 91f;
            for (int i = 0; i < lines.Count; i++, y += gap)
                foreach (string one in lines[i])
                {
                    Say(one, Place(Side + 19f, y, iw - 38f, line), size, FontStyle.Bold, said[i].colour, TextAnchor.MiddleLeft);
                    y += line;
                }
            y = 77f + tall + 24f;
            float bw = (iw - 10f) * .5f;
            if (Button("stay", Side, y, bw, 54f, stay, GoldLook, 18f, MenuSound.Kind.None)) { Ask(false); return false; }
            return Button("go", Side + bw + 10f, y, bw, 54f, go, goLook, 18f, MenuSound.Kind.Confirm);
        }

        // ---------- the practice yard ----------

        void DrawYard()
        {
            bool matching = Ask(yardMatching, false), lead = Ask(yardLead, false);
            bool starting = !matching && yardStart != null && Ask(yardStart.Shown, false);
            if (!matching || Time.frameCount - shadeTakenFrame > 1) Shade(YardDim);
            string mode = starting ? Ask(yardStart.Mode) : "", blocked = starting ? Ask(yardStart.Blocked) : "";
            int[] sizes = starting ? AskSizes(yardStart.Sizes) : null;
            bool chips = sizes != null && sizes.Length > 1;
            float iw = PageWide - Side * 2f;
            Begin(PageWide, 576f);
            var why = blocked == "" ? null : Lines(blocked, 14f, FontStyle.Bold, iw);

            float backTall = starting ? 50f : 54f;
            float h = 104f + backTall + 12f + 48f + 12f + 13f
                    + (starting ? TileTall + 12f + (chips ? 36f + 12f : 0f) + 56f + (why != null ? 8f + why.Length * 19f : 26f) + 12f + 13f : 0f)
                    + 48f + (lead ? 38f : 0f) + (matching ? (lead ? 8f : 12f) + 48f : 0f) + (lead && !matching ? 14f : 28f);
            // (while matching: under the matching card, PracticeYardHud)
            Begin(PageWide, h, matching ? 128f : 0f);
            Panel(PageWide, h, Edge);
            int party = 0;
            try { party = YardParty?.Invoke() ?? 0; }
            catch (Exception e) { Debug.LogException(e); }
            Head(Loc.T("연습장"), party > 1 ? Loc.F("파티 {0}명", party) : "", iw);
            Title(Loc.T("메뉴"), 50f, 34f);
            float y = 104f;
            // One gold button on the page: 매칭 시작 when there is one.
            if (Button("back", Side, y, iw, backTall, Loc.T("게임으로 돌아가기"), starting ? WoodLook : GoldLook, starting ? 17f : 18f, MenuSound.Kind.Close)) { SetOpen(false); return; }
            y += backTall + 12f;
            if (Button("settings", Side, y, iw, 48f, Loc.T("설정"), WoodLook, 17f, MenuSound.Kind.None)) { SettingsWindow.Open(); return; }
            y += 60f;
            Line(Side, y, iw);
            y += 13f;
            if (starting)
            {
                if (DrawYardStart(ref y, iw, mode, chips ? sizes : null, why)) return;
                y += 12f;
                Line(Side, y, iw);
                y += 13f;
            }
            if (Button("lobby", Side, y, iw, 48f, Loc.T("로비로 가기"), WoodLook, 17f))
            {
                var go = yardLeave;
                bool all = lead && withParty;
                SetOpen(false);
                try { go?.Invoke(all); }
                catch (Exception e) { Debug.LogException(e); }
                return;
            }
            y += 48f;
            // R918: the leader's 파티와 나가기, under 로비로 가기.
            if (lead)
            {
                if (RoundCheck("party", Side, y + 8f, iw, Loc.T("파티와 나가기"), withParty)) withParty = !withParty;
                y += 38f;
            }
            if (!matching) return;
            y += lead ? 8f : 12f;
            if (Button("cancel", Side, y, iw, 48f, Loc.T("매칭 취소"), RedLook, 17f))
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
                bool sword = GameModes.Sword(m.Key);
                // The party's own (its Pawn Rush version on Pawn Rush's tile) is lit.
                bool on = GameModes.CardKey(mode) == m.Key;
                if (ModeTile("mode " + m.Key, Side + i * (w + 10f), y, w, Loc.T(m.Name), StreamingArt.Picture(sword ? ModeFilm.SwordPicture : ModeFilm.Still, true),
                             sword ? new Vector2(.25f, .4f) : new Vector2(.5f, .6f), on)) Call(yardStart.PickMode, m.Key);
            }
            y += TileTall + 12f;
            int size = MatchFormat.Fixed(mode);
            if (size <= 0) try { size = yardStart.Size?.Invoke() ?? 0; } catch (Exception e) { Debug.LogException(e); }
            if (sizes != null)
            {
                int least = 0;
                try { least = yardStart.Least?.Invoke() ?? 0; }
                catch (Exception e) { Debug.LogException(e); }
                float sw = (iw - 10f * (sizes.Length - 1)) / sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                    if (SizeChip("size " + sizes[i], Side + i * (sw + 10f), y, sw, 36f, Loc.F("{0} 대 {1}", sizes[i], sizes[i]), sizes[i] == size, sizes[i] >= least))
                        Call(yardStart.PickSize, sizes[i]);
                y += 48f;
            }
            bool started = Button("start", Side, y, iw, 56f, Loc.T("매칭 시작"), GoldLook, 21f, MenuSound.Kind.Confirm, why == null);
            y += 56f;
            if (why != null)
            {
                y += 8f;
                foreach (string line in why)
                {
                    Say(line, Place(Side, y, iw, 19f), 14f, FontStyle.Bold, WarnText, TextAnchor.MiddleCenter);
                    y += 19f;
                }
            }
            else
            {
                // (Sword Fight's size is written nowhere: the user 12-05, "소드 파이트는 4대4 고정 글씨 띄우지 마")
                Say(MatchFormat.Fixed(mode) > 0 ? Loc.F("{0} 상대를 찾습니다", Loc.T(GameModes.Resolve(mode).Name)) : Looking(size),
                    Place(Side, y + 8f, iw, 18f), 14f, FontStyle.Bold, Soft, TextAnchor.MiddleCenter);
                y += 26f;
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
                if (Question(Loc.T("튜토리얼을 건너뛰시겠습니까?"), said, Edge, C(31, 23, 17, .9f), Loc.T("계속 배우기"), Loc.T("로비로 가기"), WoodLook)) Leave();
                return;
            }
            bool done = Ask(finished, false), free = done || Ask(canLeave, true);
            string note = free ? "" : Ask(locked);
            float iw = PageWide - Side * 2f;
            Begin(PageWide, 325f);
            var why = note == "" ? null : Lines(note, 14f, FontStyle.Bold, iw);
            float h = 325f + (why != null ? 8f + why.Length * 19f : 0f);
            Begin(PageWide, h);
            Panel(PageWide, h, Edge);
            // 일시정지, two bars before it: unlike a match, the tutorial waits for the player.
            string held = Loc.T("일시정지");
            float heldWide = Wide(held, 14f, FontStyle.Bold);
            Head(Loc.T("튜토리얼"), Ask(progress), iw - heldWide - 28f);
            Say(held, Place(Side, 27f, iw, 20f), 14f, FontStyle.Bold, GoldText, TextAnchor.MiddleRight);
            float bar = PageWide - Side - heldWide - 17f;
            Fill(Place(bar, 32f, 3f, 10f), GoldText, 1f);
            Fill(Place(bar + 6f, 32f, 3f, 10f), GoldText, 1f);
            Title(Loc.T("메뉴"), 50f, 34f);
            if (Button("back", Side, 104f, iw, 56f, Loc.T("튜토리얼로 돌아가기"), GoldLook, 19f, MenuSound.Kind.Close)) { SetOpen(false); return; }
            if (Button("settings", Side, 172f, iw, 50f, Loc.T("설정"), WoodLook, 17f, MenuSound.Kind.None)) { SettingsWindow.Open(); return; }
            Line(Side, 234f, iw);
            if (Button("leave", Side, 247f, iw, 50f, done ? Loc.T("로비로 가기") : Loc.T("튜토리얼 건너뛰기"), WoodLook, 17f,
                       done ? MenuSound.Kind.Click : MenuSound.Kind.None, free))
            {
                if (done) Leave(); else Ask(true);
                return;
            }
            if (why == null) return;
            float y = 305f;
            foreach (string line in why)
            {
                Say(line, Place(Side, y, iw, 19f), 14f, FontStyle.Bold, Soft, TextAnchor.MiddleCenter);
                y += 19f;
            }
        }
    }
}
