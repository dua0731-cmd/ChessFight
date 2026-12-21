using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1129: the approved mode page (05_Claude_UI_Handoff 12_Mode) over the R1009 mode screen (NetworkHudView.ModeSelect.cs,
    // which still opens it, shuts it and says when it may stay open; its own cards and chips are hidden under this page).
    //   - two posters, every playable mode: its picture, name, tag and summary (the game's own words, GameModes), the one
    //     picked ringed in yellow with a check;
    //   - under them on the left 사용자 지정 경기 (the custom page: a room for friends, or a number to join) and 연습장 입장;
    //     on the right 폰 러쉬's version (R1017: 기본 / 개선판) and size (3 대 3 / 6 대 6; Sword Fight's is never shown, R1011),
    //     then 선택 완료.
    // A pick is this page's own until 선택 완료 gives the party the mode and the size and goes back to the lobby (03_CHECKS:
    // 돌아가기 or Esc leaves both as they were); matching starts from the lobby's 매칭 시작. Kept from R1009: the leader opens
    // it over the random matching it started - the mode matched marked 매칭 중, the other shut, 연습장 입장 to wait there
    // (the matching goes on), 매칭 취소 in 선택 완료's place - and rooms are three to six a side (방 생성's card).
    public sealed partial class NetworkHudView
    {
        sealed class LmPoster
        {
            public string Card;   // GameModes.CardKey of the mode
            public VisualElement Slot, Check;
            public Button Hit;
            public Label Summary, Flag;
        }

        VisualElement lmPage, lmPicks, lmCustomPage, lmVersions, lmSizes, lmCoverArt, lmRoomSizes;
        Button lmCustomBtn, lmYardBtn, lmConfirm, lmCreate, lmCodeBtn;
        Label lmConfirmText, lmNote, lmCoverName, lmCoverSize;
        readonly List<LmPoster> lmPosters = new List<LmPoster>();
        readonly Dictionary<int, Button> lmVersionButtons = new Dictionary<int, Button>();
        readonly Dictionary<int, Button> lmSizeButtons = new Dictionary<int, Button>();
        readonly Dictionary<int, Button> lmRoomSizeButtons = new Dictionary<int, Button>();
        // This page's picks: the mode (a version of 폰 러쉬 too), its size, and the custom page's room size.
        string lmMode;
        int lmSize, lmRoomSize;
        bool lmCustom, lmCustomDirect;   // the custom page up; opened by the lobby's 룸 입장 (돌아가기 goes to the lobby)
        // 방 만들기 with another mode picked than the party's: the mode goes first, the room once the party has it.
        int lmCreatePending;
        float lmCreateUntil;

        // A poster's summary line: 762 px of 29 px text at 1920 (WrapWords' units: a Hangul syllable two, anything else
        // one), wrapped at words (style.css: word-break keep-all) and evened out.
        const int PosterLineUnits = 54;

        // ---------- build ----------

        void BuildModePage()
        {
            if (modeSelect == null || lmPage != null) return;
            modeSelect.AddToClassList("lm-screen");   // LobbyShell.uss hides the R1009 screen's own parts
            lmPage = Element("lm-page", modeSelect);
            Element("lm-tint", lmPage);

            lmPicks = Element("lm-picks", lmPage);
            float x = 76.8f;
            foreach (var mode in GameModes.All)
            {
                if (!mode.Playable) continue;
                var poster = BuildPoster(mode);
                poster.Slot.style.left = D(x);
                poster.Slot.style.top = D(176.63f);
                poster.Slot.style.width = D(857.77f);
                poster.Slot.style.height = D(647.22f);
                lmPicks.Add(poster.Slot);
                x += 857.77f + 50.87f;
            }

            var bar = Element("lm-bar", lmPicks);
            bar.style.left = D(76.8f);
            bar.style.right = D(76.8f);
            bar.style.top = D(877.59f);
            bar.style.height = D(78.77f);
            lmCustomBtn = Pressable("", "lm-subtle snd-open", bar, OpenCustomPage);
            lmCustomBtn.name = "lm-custom";
            Icon("shield", lmCustomBtn, D(31f)).AddToClassList("lm-subtle-icon");
            Text(Loc.T("사용자 지정 경기"), "lm-subtle-text", lmCustomBtn);
            lmYardBtn = Pressable("", "lm-subtle snd-confirm", bar, PressPageYard);
            lmYardBtn.name = "lm-yard";
            Icon("speedMark", lmYardBtn, D(31f)).AddToClassList("lm-subtle-icon");
            Text(Loc.T("연습장 입장"), "lm-subtle-text", lmYardBtn);
            lmNote = Text("", "lm-note", bar);

            var group = Element("lm-group", bar);
            lmVersions = Element("lm-seg", group);
            lmVersions.name = "lm-versions";
            var versions = GameModes.PawnRushVersions;
            for (int v = 0; v < versions.Length; v++)
            {
                int version = v;
                lmVersionButtons[v] = Pressable(Loc.T(GameModes.VersionName(versions[v].Key)), "lm-seg-btn snd-toggle", lmVersions,
                                                () => PickPageVersion(version));
            }
            lmSizes = Element("lm-seg", group);
            lmSizes.name = "lm-sizes";
            for (int n = MatchFormat.Smallest; n <= MatchFormat.Largest; n++)
            {
                int size = n;
                lmSizeButtons[n] = Pressable(Loc.F("{0} 대 {1}", n, n), "lm-seg-btn snd-toggle", lmSizes, () => PickPageSize(size));
            }
            lmConfirm = Pressable("", "lm-action lm-confirm snd-confirm", group, PressPageConfirm);
            lmConfirm.name = "lm-confirm";
            lmConfirmText = Text(Loc.T("선택 완료"), "lm-action-text", lmConfirm);
            Icon("chevron", lmConfirm, D(26f)).AddToClassList("lm-action-icon");

            BuildCustomPage();
            Show(lmCustomPage, false);
            LobbyArt.Type(lmPage);
            LobbyArt.Lean(lmPage, 0);   // CSS bold adds no width: no synthesized bold spacing (see LobbyArt.Lean)
        }

        // A poster: the picture over its mode's colours, then the name with its tag and the summary on paper. The whole
        // poster is the click; the ring around it and the check say it is picked.
        LmPoster BuildPoster(GameModeInfo mode)
        {
            var poster = new LmPoster { Card = GameModes.CardKey(mode.Key) };
            poster.Slot = Element("lm-poster-slot", null);
            Element("lm-poster-ring", poster.Slot);
            string card = poster.Card;
            poster.Hit = Pressable("", "lm-poster snd-toggle", poster.Slot, () => PickPoster(card));
            poster.Hit.name = "lm-poster-" + card;
            bool duel = MatchFormat.Fixed(mode.Key) > 0;
            var art = Element("lm-poster-art", poster.Hit);
            // style.css .poster .art: Pawn Rush's sky, Sword Fight's sunset.
            art.style.backgroundImage = new StyleBackground(duel
                ? MenuArt.Ramp(true, (0f, SlantBox.Hex(0xEFB898)), (1f, SlantBox.Hex(0xFFE7BE)))
                : MenuArt.Ramp(true, (0f, SlantBox.Hex(0xB4D9E5)), (1f, SlantBox.Hex(0xEDF4E0))));
            var picture = Element("lb-img lm-poster-pic", art);
            picture.style.backgroundImage = new StyleBackground(LobbyArt.Get(duel ? "duel" : "rush"));
            var info = Element("lm-poster-info", poster.Hit);
            var head = Element("lm-poster-head", info);
            Text(Loc.T(mode.Name), "lm-poster-name", head);
            Text(Loc.T(mode.Tagline), "lm-poster-tag", head);
            poster.Summary = Text(EvenWrap(Loc.T(mode.Summary), PosterLineUnits), "lm-poster-summary", info);
            poster.Check = Element("lm-poster-check", poster.Hit);
            Icon("ok", poster.Check, D(36f));
            poster.Flag = Text(Loc.T("매칭 중"), "lm-poster-flag", poster.Hit);
            lmPosters.Add(poster);
            return poster;
        }

        // 사용자 지정 경기 (interactions.js custom(): the mode's cover on the left, 친구끼리 경기하기 on the right): 새 경기 makes
        // a room for friends to split into two sides (방 생성's room, R1009: three to six a side, its size picked here) and
        // 번호로 참가 opens the number window (the lobby's 코드로 참가).
        void BuildCustomPage()
        {
            lmCustomPage = Element("lm-custom-page", lmPage);
            var cover = Element("lm-cover", lmCustomPage);
            cover.style.left = D(101.76f);
            cover.style.width = D(694.34f);
            cover.style.top = D(169.34f);
            cover.style.height = D(759.36f);
            lmCoverArt = Element("lb-img lm-cover-art", cover);
            lmCoverArt.style.width = D(666.6f);
            lmCoverArt.style.height = D(352.8f);
            lmCoverName = Text("", "lm-cover-name", cover);
            lmCoverSize = Text("", "lm-cover-size", cover);

            var listing = Element("lm-listing", lmCustomPage);
            listing.style.left = D(906.2f);
            listing.style.width = D(950.4f);
            listing.style.top = D(169.34f);
            listing.style.height = D(759.36f);
            Text(Loc.T("친구끼리 경기하기"), "lm-listing-title", listing);
            var entries = Element("lm-entries", listing);

            var make = Element("lm-entry", entries);
            var makeWords = Element("lm-entry-words", make);
            Text(Loc.T("새 경기"), "lm-entry-title", makeWords);
            Text(Loc.T("팀을 나눠 대결할 방을 만들어요."), "lm-entry-sub", makeWords);
            lmRoomSizes = Element("lm-seg lm-room-sizes", makeWords);
            for (int n = MatchFormat.Smallest; n <= MatchFormat.Largest; n++)
            {
                int size = n;
                lmRoomSizeButtons[n] = Pressable(Loc.F("{0} 대 {1}", n, n), "lm-seg-btn lm-room-size snd-toggle", lmRoomSizes,
                                                 () => PickRoomPageSize(size));
            }
            lmCreate = Pressable("", "lm-action lm-entry-action snd-confirm", make, PressCreateRoom);
            lmCreate.name = "lm-create";
            Text(Loc.T("방 만들기"), "lm-action-text", lmCreate);

            var join = Element("lm-entry", entries);
            var joinWords = Element("lm-entry-words", join);
            Text(Loc.T("번호로 참가"), "lm-entry-title", joinWords);
            Text(Loc.T("친구에게 받은 여섯 자리 번호"), "lm-entry-sub", joinWords);
            lmCodeBtn = Pressable("", "lm-action lm-plain lm-entry-action snd-open", join, () => Open(codeModal));
            lmCodeBtn.name = "lm-code";
            Text(Loc.T("번호 입력"), "lm-action-text", lmCodeBtn);

            Text(Loc.T("모드는 이전 화면에서 바꿀 수 있어요."), "lm-listing-note", listing);
        }

        // ---------- open, shut, back ----------

        // OpenModeSelect's part: the page starts on the party's own mode and size (interactions.js: the draft is the mode
        // played), the posters page up.
        void OpenModePage()
        {
            if (lmPage == null) return;
            CloseSides();
            var m = msModel;
            lmMode = GameModes.Find(m.ModeKey) != null && GameModes.Find(m.ModeKey).Playable ? m.ModeKey : GameModes.Default.Key;
            lmSize = PageSizeFor(lmMode, m);
            lmCustom = lmCustomDirect = false;
            lmCreatePending = 0;
            RenderModePage(m);
        }

        // CloseModeSelect's part.
        void ClosedModePage()
        {
            lmCustom = lmCustomDirect = false;
            lmCreatePending = 0;
            SyncRail();
        }

        // BackStep's part: the custom page goes back to the posters.
        bool ModePageBack()
        {
            if (!ModeSelectOpen || !lmCustom || lmCustomDirect) return false;
            lmCustom = false;
            RenderModePage(msModel);
            return true;
        }

        // Enter on the page: 선택 완료 when it is on (nothing on the custom page: a room is made by its click only).
        void ModePageEnter()
        {
            if (lmCustom || MatchingNow(msModel) || !Usable(lmConfirm)) return;
            MenuSound.Play(MenuSound.Kind.Confirm);
            PressPageConfirm();
        }

        // ---------- picks ----------

        // The size a mode starts on: the party's when the mode offers it and the party fits, else the smallest that fits.
        static int PageSizeFor(string mode, in HudModel m)
        {
            int fixedSize = MatchFormat.Fixed(mode);
            if (fixedSize > 0) return fixedSize;
            var picks = MatchFormat.Picks(mode, false);
            if (Array.IndexOf(picks, m.MatchSize) >= 0 && m.MatchSize >= m.LeastMatchSize) return m.MatchSize;
            foreach (int n in picks) if (n >= m.LeastMatchSize) return n;
            return picks.Length > 0 ? picks[picks.Length - 1] : MatchFormat.Smallest;
        }

        // A poster picked: its mode (폰 러쉬 keeps the version picked, else the party's), the size kept when the mode offers
        // it. A second click on the picked poster keeps it.
        void PickPoster(string card)
        {
            var m = msModel;
            if (MatchingNow(m) || !m.CanChangeMode) return;
            string key = card;
            if (GameModes.Versions(card) != null)
            {
                if (GameModes.CardKey(lmMode) == card) key = lmMode;
                else if (GameModes.CardKey(m.ModeKey) == card) key = m.ModeKey;
            }
            lmMode = key;
            int fixedSize = MatchFormat.Fixed(key);
            if (fixedSize > 0) lmSize = fixedSize;
            else if (Array.IndexOf(MatchFormat.Picks(key, false), lmSize) < 0 || lmSize < m.LeastMatchSize) lmSize = PageSizeFor(key, m);
            RenderModePage(m);
        }

        void PickPageVersion(int version)
        {
            var versions = GameModes.Versions(lmMode);
            if (versions == null || version < 0 || version >= versions.Length || MatchingNow(msModel)) return;
            lmMode = versions[version].Key;
            RenderModePage(msModel);
        }

        void PickPageSize(int size)
        {
            if (lmMode == null || MatchFormat.Fixed(lmMode) > 0 || MatchingNow(msModel) || size < msModel.LeastMatchSize) return;
            if (Array.IndexOf(MatchFormat.Picks(lmMode, false), size) < 0) return;
            lmSize = size;
            RenderModePage(msModel);
        }

        // 선택 완료 is on: the leader idle with a mode picked the party may match into (Sword Fight's four a side fits it).
        bool PageReady(in HudModel m) =>
            m.Online && m.CanChangeMode && !m.Busy && lmMode != null
            && (MatchFormat.Fixed(lmMode) > 0 ? !MatchFormat.TooBig(lmMode, m.LeastMatchSize) : lmSize > 0 && lmSize >= m.LeastMatchSize);

        // 선택 완료 (interactions.js 'confirm'): the party takes the mode and size picked; back to the lobby, where the ticket
        // shows them and 매칭 시작 starts. Over a matching the button is 매칭 취소.
        void PressPageConfirm()
        {
            var m = msModel;
            if (MatchingNow(m)) { if (m.CanCancel) Cancel?.Invoke(); return; }
            if (!PageReady(m)) return;
            if (lmMode != m.ModeKey) PickMode?.Invoke(lmMode);
            if (lmSize != m.MatchSize) PickSize?.Invoke(lmSize);
            CloseModeSelect(false);
        }

        // 연습장 입장: into the practice yard with the party - also while the matching goes on (R1009), which then goes on.
        void PressPageYard()
        {
            if (msModel.CanBrowseYard) BrowseYard?.Invoke();
        }

        void OpenCustomPage() => OpenCustomPage(false);

        void OpenCustomPage(bool direct)
        {
            var m = msModel;
            if (MatchingNow(m) || !m.CanChangeMode || lmMode == null) return;
            lmCustom = true;
            lmCustomDirect = direct;
            int start = lmSize > 0 ? lmSize : MatchFormat.Smallest;
            lmRoomSize = Mathf.Clamp(Mathf.Max(start, LeastRoom(m)), MatchFormat.Smallest, MatchFormat.Largest);
            RenderModePage(m);
        }

        void PickRoomPageSize(int size)
        {
            if (!lmCustom || size < LeastRoom(msModel) || size > MatchFormat.Largest) return;
            lmRoomSize = size;
            RenderModePage(msModel);
        }

        bool CanCreatePageRoom(in HudModel m) =>
            m.Online && m.CanChangeMode && !m.Busy && m.CanCreateTest && lmMode != null
            && lmRoomSize >= LeastRoom(m) && lmRoomSize <= MatchFormat.Largest;

        // 방 만들기: a room of this mode and size (CreateRoom: SteamSession.FindMatch(true, size), which plays the party's
        // mode). A mode the party has not got goes to it first; the room follows once the party has it (RenderModePage).
        void PressCreateRoom()
        {
            var m = msModel;
            if (!CanCreatePageRoom(m) || lmCreatePending > 0) return;
            if (lmMode != m.ModeKey)
            {
                PickMode?.Invoke(lmMode);
                lmCreatePending = lmRoomSize;
                lmCreateUntil = Time.unscaledTime + 3f;
                RenderModePage(m);
                return;
            }
            CreateRoom?.Invoke(lmRoomSize);
        }

        // ---------- refresh ----------

        void RenderModePage(in HudModel m)
        {
            if (lmPage == null) return;
            if (!ModeSelectOpen) { SyncRail(); return; }
            if (lmCreatePending > 0)
            {
                if (m.ModeKey == lmMode && CanCreatePageRoom(m)) { int size = lmCreatePending; lmCreatePending = 0; CreateRoom?.Invoke(size); }
                else if (Time.unscaledTime > lmCreateUntil || m.Busy) lmCreatePending = 0;
            }
            bool matching = MatchingNow(m);
            if (matching) lmCustom = false;
            Show(lmPicks, !lmCustom);
            Show(lmCustomPage, lmCustom);
            SyncRail();
            if (lmCustom) RenderCustomPage(m);
            else RenderPosters(m, matching);
        }

        void RenderPosters(in HudModel m, bool matching)
        {
            string shown = matching ? m.ModeKey : lmMode;
            foreach (var poster in lmPosters)
            {
                bool on = poster.Card == GameModes.CardKey(shown);
                poster.Slot.EnableInClassList("lm-picked", on);
                poster.Slot.EnableInClassList("lm-shut", matching && !on);
                Show(poster.Check, on && !matching);
                Show(poster.Flag, on && matching);
                // The version picked says its own summary (R1017: 개선판's).
                var info = GameModes.Find(on ? shown : poster.Card) ?? GameModes.Find(poster.Card);
                if (info != null) SetLabel(poster.Summary, EvenWrap(Loc.T(info.Summary), PosterLineUnits));
            }

            bool versions = !matching && lmMode != null && GameModes.Versions(lmMode) != null;
            Show(lmVersions, versions);
            if (versions)
                foreach (var pair in lmVersionButtons) pair.Value.EnableInClassList("lm-seg-on", GameModes.VersionOf(lmMode) == pair.Key);
            int[] picks = matching || lmMode == null || MatchFormat.Fixed(lmMode) > 0 ? Array.Empty<int>() : MatchFormat.Picks(lmMode, false);
            Show(lmSizes, picks.Length > 0);
            foreach (var pair in lmSizeButtons)
            {
                Show(pair.Value, Array.IndexOf(picks, pair.Key) >= 0);
                pair.Value.EnableInClassList("lm-seg-on", pair.Key == lmSize);
                pair.Value.SetEnabled(pair.Key >= m.LeastMatchSize);
            }

            SetLabel(lmConfirmText, matching ? Loc.T("매칭 취소") : Loc.T("선택 완료"));
            lmConfirm.EnableInClassList("lm-cancel", matching);
            lmConfirm.SetEnabled(matching ? m.CanCancel : PageReady(m));
            lmCustomBtn.SetEnabled(!matching && m.CanChangeMode && lmMode != null);
            Show(lmYardBtn, m.CanBrowseYard);

            // The line between: the matching's time while it goes on, else why 선택 완료 is off (R1011: a party too big for
            // Sword Fight's four a side).
            string note = matching ? Loc.T("매칭 중") + " " + m.MatchTimer
                        : lmMode != null && MatchFormat.TooBig(lmMode, m.LeastMatchSize) ? Loc.F(MatchFormat.FixedSizeMessage, MatchFormat.Fixed(lmMode))
                        : "";
            SetLabel(lmNote, note);
            lmNote.EnableInClassList("lm-note-live", matching);
        }

        void RenderCustomPage(in HudModel m)
        {
            var info = GameModes.Resolve(lmMode);
            lmCoverArt.style.backgroundImage = new StyleBackground(LobbyArt.Get(MatchFormat.Fixed(info.Key) > 0 ? "duel" : "rush"));
            SetLabel(lmCoverName, GameModes.Versions(info.Key) != null && GameModes.VersionOf(info.Key) > 0
                                  ? Loc.T(info.Name) : Loc.T(GameModes.Find(GameModes.CardKey(info.Key))?.Name ?? info.Name));
            SetLabel(lmCoverSize, Loc.F("{0} 대 {1}", lmRoomSize, lmRoomSize));
            foreach (var pair in lmRoomSizeButtons)
            {
                pair.Value.EnableInClassList("lm-seg-on", pair.Key == lmRoomSize);
                pair.Value.SetEnabled(pair.Key >= LeastRoom(m));
            }
            lmCreate.SetEnabled(CanCreatePageRoom(m) && lmCreatePending == 0);
            lmCodeBtn.SetEnabled(m.CanJoinParty || m.CanJoinMatch);
        }

        // The rail under the pages: shown on every tab but the lobby's, and over the mode page (돌아가기 · 게임 모드 선택).
        void SyncRail()
        {
            if (lbRail == null) return;
            bool modes = ModeSelectOpen && Tab == LobbyTab.Play;
            Show(lbRail, Tab != LobbyTab.Play || modes);
            string words = modes ? (lmCustom ? Loc.T("사용자 지정 경기") : Loc.T("게임 모드 선택")) : RailWords(Tab);
            SetLabel(lbRailWhere, words);
            lbRailWhere.EnableInClassList("lb-rail-note", !modes && Tab == LobbyTab.Shop);
        }

        // The capture tool's page (LobbyTabsCapture, through PreviewModeSelect / PreviewRoomCard): this mode and size picked
        // (null / 0: the party's), the custom page when `custom`.
        void PreviewModePage(string mode, int size, bool custom)
        {
            if (lmPage == null || !ModeSelectOpen) return;
            var m = msModel;
            lmMode = mode ?? (GameModes.Find(m.ModeKey) != null ? m.ModeKey : GameModes.Default.Key);
            lmSize = size > 0 && MatchFormat.Fixed(lmMode) == 0 ? size : PageSizeFor(lmMode, m);
            lmCustom = false;
            if (custom)
            {
                OpenCustomPage();
                if (size > 0) lmRoomSize = Mathf.Clamp(size, MatchFormat.Smallest, MatchFormat.Largest);
            }
            RenderModePage(m);
        }

        // The capture tool's 룸 입장 (the lobby's button: the custom page straight away).
        public void PreviewRoomPage()
        {
            if (!lbOn) return;
            if (ModeSelectOpen) CloseModeSelect(false);
            PressRoom();
        }

        // ---------- the first visit's tour (R1022) on this page ----------

        GuideStep[] ShellModeSteps() => new[]
        {
            new GuideStep { Title = Loc.T("모드 고르기"), Targets = () => PosterRoots(),
                            Body = Loc.T("폰 러쉬나 소드 파이트를 누릅니다. 노란 테두리가 고른 모드입니다.") },
            new GuideStep { Title = Loc.T("버전과 인원"), Targets = () => Named("lm-versions", "lm-sizes"),
                            Body = Loc.T("폰 러쉬는 기본과 개선판, 3 대 3과 6 대 6 중에서 고릅니다.") },
            new GuideStep { Title = Loc.T("선택 완료"), Targets = () => Named("lm-confirm"),
                            Body = Loc.T("고른 모드와 인원이 파티에 적용되고 로비로 돌아갑니다. 매칭은 로비의 매칭 시작으로 합니다.") },
            new GuideStep { Title = Loc.T("사용자 지정 경기"), Targets = () => Named("lm-custom"),
                            Body = Loc.T("친구끼리 팀을 나눠 하는 방을 만들거나, 받은 번호로 참가합니다.") },
            new GuideStep { Title = Loc.T("연습장 입장"), Targets = () => Named("lm-yard"),
                            Body = Loc.T("파티와 함께 연습장에 들어갑니다. 매칭 중에도 들어가 기다릴 수 있고, 상대를 찾으면 자동으로 경기로 이동합니다.") },
            new GuideStep { Title = Loc.T("돌아가기"), Targets = () => Named("lb-back"),
                            Body = Loc.T("바꾸지 않고 로비로 돌아갑니다. Esc 키도 같습니다.") },
        };

        GuideStep[] ShellYardWaitSteps() => new[]
        {
            new GuideStep { Title = Loc.T("기다리는 동안 연습장으로"), Targets = () => Named("lm-yard"),
                            Body = Loc.T("매칭은 그대로 계속됩니다. 연습장 입장을 누르면 파티와 함께 들어가 놀며 기다릴 수 있고, 상대를 찾으면 자동으로 경기로 이동합니다.") },
        };

        IEnumerable<VisualElement> PosterRoots()
        {
            foreach (var poster in lmPosters) yield return poster.Slot;
        }
    }
}
