using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // One selection draft. The party changes only on confirmation or when opening a custom game.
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
        Button lmCustomBtn, lmQuickCode, lmYardBtn, lmConfirm, lmCreate, lmCodeBtn;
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

        VisualElement lmQuickLinks;
        Label lmChoice;

        void BuildModePage()
        {
            if (modeSelect == null || lmPage != null) return;
            modeSelect.AddToClassList("lm-screen");   // LobbyShell.uss hides the R1009 screen's own parts
            lmPage = Element("lm-page", modeSelect);
            Element("lm-tint", lmPage);

            lmPicks = Element("lm-picks", lmPage);
            var centre = Element("lm-centre", lmPicks);
            var title = Text(Loc.T("게임 모드 선택"), "lm-title", centre);
            LobbyArt.Lean(title, 14);
            float x = 0;
            foreach (var mode in GameModes.All)
            {
                if (!mode.Playable) continue;
                var poster = BuildPoster(mode);
                Place(poster.Slot, x, 0, 467, 560);
                centre.Add(poster.Slot);
                x += 498;
            }
            lmQuickLinks = Element("lm-links", centre);
            Place(lmQuickLinks, 998, 0, 376, 560);
            Text(Loc.T("사용자 지정 게임"), "lm-custom-head", lmQuickLinks);
            lmCustomBtn = ModeLink("create", "방 생성", "친구끼리 팀을 나눠 대결해요.", OpenCustomPage);
            lmCustomBtn.name = "lm-custom";
            lmQuickCode = ModeLink("passkey", "번호로 참가", "받은 방 번호를 입력하세요.", () => Open(codeModal));
            lmQuickCode.name = "lm-quick-code";
            var bar = Element("lm-bar", lmPicks);
            lmYardBtn = Pressable(Loc.T("연습장"), "court-btn lm-yard face-minor snd-confirm", bar, PressPageYard);
            lmYardBtn.name = "lm-yard";
            lmNote = Text("", "lm-note", bar);
            var group = Element("lm-group", bar);
            lmVersions = Element("lm-seg lm-version", centre);
            lmVersions.name = "lm-versions";
            var versions = GameModes.PawnRushVersions;
            for (int v = 0; v < versions.Length; v++)
            {
                int version = v;
                lmVersionButtons[v] = Pressable(Loc.T(GameModes.VersionName(versions[v].Key)), "lm-seg-btn snd-toggle", lmVersions,
                                                () => PickPageVersion(version));
            }
            lmSizes = Element("lm-seg lm-sizes", centre);
            lmSizes.name = "lm-sizes";
            for (int n = MatchFormat.Smallest; n <= MatchFormat.Largest; n++)
            {
                int size = n;
                lmSizeButtons[n] = Pressable(Loc.F("{0} 대 {1}", n, n), "lm-seg-btn snd-toggle", lmSizes, () =>
                {
                    if (MatchFormat.Fixed(lmMode) > 0) PickPoster(GameModes.KingRush.Key);
                    PickPageSize(size);
                });
            }
            lmChoice = Text("", "lm-choice", group);
            lmConfirm = Pressable("", "lm-action lm-confirm face-primary snd-confirm", group, PressPageConfirm);
            lmConfirm.name = "lm-confirm";
            lmConfirmText = Text(Loc.T("선택 완료"), "lm-action-text", lmConfirm);
            CourtIcon("next", lmConfirm, 26f).AddToClassList("lm-action-icon");

            BuildCustomPage();
            Show(lmCustomPage, false);
            LobbyArt.Type(lmPage);
            LobbyArt.Lean(lmPage, 0);   // CSS bold adds no width: no synthesized bold spacing (see LobbyArt.Lean)
        }

        // A poster: the picture over its mode's colours, then the name with its tag and the summary on paper. The whole
        // poster is the click; the ring around it and the check say it is picked.
        Button ModeLink(string icon, string title, string subtitle, Action action)
        {
            var link = Pressable("", "court-btn lm-link face-sideoption snd-open", lmQuickLinks, action);
            CourtIcon(icon, link, 40).style.unityBackgroundImageTintColor = SlantBox.Hex(0xFFE098);
            var words = Element("lm-link-words", link);
            Text(Loc.T(title), "lm-link-title", words);
            Text(Loc.T(subtitle), "lm-link-desc", words);
            CourtIcon("next", link, 23);
            return link;
        }

        LmPoster BuildPoster(GameModeInfo mode)
        {
            var poster = new LmPoster { Card = GameModes.CardKey(mode.Key) };
            poster.Slot = Element("lm-poster-slot", null);
            string card = poster.Card;
            poster.Hit = Pressable("", "lm-poster snd-toggle", poster.Slot, () => PickPoster(card));
            poster.Hit.name = "lm-poster-" + card;
            bool duel = MatchFormat.Fixed(mode.Key) > 0;
            var art = Element("lm-poster-art", poster.Hit);
            art.style.backgroundImage = new StyleBackground(LobbyArt.Court(duel ? "poster1" : "poster0"));
            var info = Element("lm-poster-info", poster.Hit);
            var head = Element("lm-poster-head", info);
            var caption = Text(Loc.T(mode.Name), "lm-poster-name", head);
            caption.RegisterCallback<GeometryChangedEvent>(_ => FitPosterLabel(caption, duel ? 205 : 143));
            int size = MatchFormat.Fixed(mode.Key);
            if (duel) Text(Loc.F("{0} 대 {1}", size, size), "lm-fixed", head);
            poster.Summary = Text(Loc.T(duel ? "상대를 체스판 밖으로 날려 점수를 따세요." : "팀원과 장애물을 넘어 왕좌를 차지하세요."), "lm-poster-summary", info);
            poster.Check = Element("lm-poster-check", poster.Hit);
            CourtIcon("check", poster.Check, 21);
            Text(Loc.T("선택 중"), "lm-selected", poster.Check);
            poster.Flag = Text(Loc.T("매칭 중"), "lm-poster-flag", poster.Hit);
            lmPosters.Add(poster);
            return poster;
        }

        static void FitPosterLabel(Label label, float available)
        {
            if (string.IsNullOrEmpty(label.text) || label.resolvedStyle.fontSize <= 0f) return;
            float measured = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            if (measured > available)
                label.style.fontSize = Mathf.Clamp(Mathf.Floor(label.resolvedStyle.fontSize * available / measured), 14, 23);
        }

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
            }

            var picked = GameModes.Find(shown);
            int pickedSize = MatchFormat.Fixed(shown) > 0 ? MatchFormat.Fixed(shown) : lmSize;
            SetLabel(lmChoice, picked == null ? "" : Loc.T(picked.Name) + "    " + Loc.F("{0} 대 {1}", pickedSize, pickedSize));
            bool versions = !matching && lmMode != null && GameModes.Versions(lmMode) != null;
            Show(lmVersions, versions);
            if (versions)
                foreach (var pair in lmVersionButtons) pair.Value.EnableInClassList("lm-seg-on", GameModes.VersionOf(lmMode) == pair.Key);
            int[] picks = matching || lmMode == null ? Array.Empty<int>() : MatchFormat.Picks(MatchFormat.Fixed(lmMode) > 0 ? GameModes.KingRush.Key : lmMode, false);
            Show(lmSizes, picks.Length > 0);
            foreach (var pair in lmSizeButtons)
            {
                Show(pair.Value, Array.IndexOf(picks, pair.Key) >= 0);
                pair.Value.EnableInClassList("lm-seg-on", MatchFormat.Fixed(lmMode) == 0 && pair.Key == lmSize);
                pair.Value.SetEnabled(pair.Key >= m.LeastMatchSize);
            }

            SetLabel(lmConfirmText, matching ? Loc.T("매칭 취소") : Loc.T("선택 완료"));
            lmConfirm.EnableInClassList("lm-cancel", matching);
            lmConfirm.SetEnabled(matching ? m.CanCancel : PageReady(m));
            lmCustomBtn.SetEnabled(!matching && m.CanChangeMode && lmMode != null);
            lmQuickCode.SetEnabled(!matching && (m.CanJoinParty || m.CanJoinMatch));
            Show(lmYardBtn, matching && m.CanBrowseYard);
            lmConfirm.EnableInClassList("face-primary", !matching);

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
            lmCoverArt.style.backgroundImage = new StyleBackground(LobbyArt.Court(MatchFormat.Fixed(info.Key) > 0 ? "poster1" : "poster0"));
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
            string words = modes ? "" : RailWords(Tab);
            Show(lbParty, !modes && Tab == LobbyTab.Play);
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
