using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1009 (the user 12-05: "다른 세션에서 파일 읽어서 로비 UI 교체 해줘" - Lobby_ModeSelect_UI_Proposal.pdf, 6 pages): the
    // lobby's bottom right is one "게임 시작" button, and it opens this screen over the lobby (NetworkHud.uxml mode-select):
    //   - the lobby's stage behind it, blurred and darkened (one frame of the lobby camera, smoothed);
    //   - the logo alone where the top bar's is (no tabs, party or friends) and "방 번호로 참가" top right (the code window,
    //     the one way in that needs no mode);
    //   - "GAME MODE" over "게임 모드 선택" in the name screen's silver, and the gold and silver rule;
    //   - four cards 252 x 340: every mode (its badge, name, tag, summary), the practice yard (12-05, the user: "커밍순에
    //     연습장 넣어주고" - not a mode: its badge, name and tag; clicked twice it goes in, matching or not) and 방 생성
    //     (12-05, the user: "나머지 커밍 순에 방생성을 넣어줘서 여기는 스크림 방 같은 형식으로" - a room for friends, its
    //     mode and size picked on the card, three to six a side); "COMING SOON" (dashed, not clickable) in any place left.
    //     The picked card is bright, 8 px up, "선택됨"; the others dim; a second click lets a mode or 방 생성 go. Pawn
    //     Rush's picked card asks for the size where its summary was (3 대 3 / 6 대 6, the user: "제안서대로 두 칸"); Sword
    //     Fight plays four a side, picked with the mode and never shown (the user: "소드 파이트는 4대4 고정 글씨 띄우지 마");
    //   - R1017 폰 러쉬's versions (기본 / 개선판) have their own mode keys but no card: its picked card asks for the version
    //     as well as the size, the version picked is the party's mode, so matching and the room carry it by themselves
    //     ("mode"); on 방 생성's card its 폰 러쉬 button, clicked again, goes on to the next version. A card is compared with
    //     the party's mode through GameModes.CardKey. (JY-sword-rework's Sword Fight versions 기본 / 다듬은 판 / 확장판 were
    //     picked the same way until R1025, 2026-12-08: the user fixed one Sword Fight and took the three off the lobby.);
    //   - the step chips ① 모드 › ② 인원 › ③ 매칭 시작 (방 만들기 with 방 생성 picked), then the one button under them -
    //     매칭 시작, or 방 만들기 (12-05, the user: "매칭 시작 옆에 있는 방 생성은 지워줘"), on once everything is picked -
    //     the line under it saying only why it is off (red; the user: "글 지워주고"), and "ESC 이전으로".
    // A pick goes to the party at once (PickMode, PickSize: the members see it as before; a room's size goes with the room
    // only); what the screen shows as picked starts empty each time it opens. Only the party leader opens it - idle, or
    // over its random matching (below). It stays open over the random matching it starts (12-05, the user: "매칭 시작을
    // 눌러도 게임 모드 선택 창에 그대로 남아 있고 여기서 연습장을 가는 구조로"): the mode being matched stays up with
    // "매칭 중", every other card is locked but 연습장's, which still goes in (twice) with the party while the matching goes
    // on, and the button gives way to the matching row (the lobby card's spinner, "상대를 찾는 중", size and time, 매칭
    // 취소). It shuts when the leader may neither pick nor match (the match starting, a room joined, the party passed on,
    // Steam gone) and on Esc - the lobby's card then has the search and 매칭 취소 only (the user: "상대를 찾는 중 이랑
    // 취소 버튼만 남기고"), and that card opens it again while the matching goes on (the user: "매칭 중에도 로비랑 매칭
    // 창을 들어 갈 수 있게 해 지금은 매칭 중 로비로 나가면 다시 게임 선택 모드로 못가니까 갈 수 있게 해" - a click on
    // the card, Enter or M).
    public sealed partial class NetworkHudView
    {
        // Four cards in a row: every mode, the practice yard, 방 생성, then "COMING SOON" for any place left.
        const int ModeSelectCards = 4;
        // .ms-summary is 214 px of 11 px text (WrapWords' units: a Hangul syllable two, anything else one).
        const int CardLineUnits = 38;

        VisualElement modeSelect, msBackdrop;
        // The screen's one button (매칭 시작, or 방 만들기) and its words; 방 번호로 참가.
        Button msMatch, msCode;
        Label msMatchText, msHint;
        readonly VisualElement[] msChipBoxes = new VisualElement[3];
        readonly Label[] msChipTexts = new Label[3];
        readonly List<ModeCard> msCards = new List<ModeCard>();
        // What this screen has picked: a mode's key (null for none) and its size (0 for none). JY-sword-rework: the key
        // of the Sword Fight version picked on its card (the card's own key is GameModes.CardKey of it).
        string msMode;
        int msSize;
        // The last refresh's model: the picks are checked against the party's mode and size in it.
        HudModel msModel;
        Texture2D msShot;
        // R1009: the practice yard's card (not a mode): a first click picks it, a second one on it goes in.
        VisualElement msYardCard;
        GlassPlate msYardPlate;
        Button msYardHit;
        Label msYardBadge;
        // R1022 (the user 12-08: "대기열 중 광장 들어가는 것에 대한 친절도"): while a matching goes on the card says it is the
        // way to wait (its tag, and two lines where a mode's summary is); picked, its badge says one more click goes in.
        Label msYardTag, msYardWait;
        bool msYardPicked;
        // R1009: 방 생성's card (a room for friends, 스크림): picked, it asks for the room's mode and size; 방 만들기 makes it.
        VisualElement msRoomCard, msRoomSetup;
        GlassPlate msRoomPlate;
        Button msRoomHit;
        Label msRoomBadge;
        readonly Dictionary<string, Button> msRoomModes = new Dictionary<string, Button>();
        readonly Dictionary<int, Button> msRoomSizes = new Dictionary<int, Button>();
        bool msRoomPicked;
        string msRoomMode;
        int msRoomSize;
        // R1009: the matching row in the button's place while the random matching this screen started goes on.
        VisualElement msBusy, msSpinner;
        Label msBusyTitle, msBusySub;
        Button msCancel;

        sealed class ModeCard
        {
            public string Key;
            public bool Playable;
            public VisualElement Root, Sizes;
            public Button Hit;
            public GlassPlate Plate;
            public Label Badge, Summary, Foot;
            public readonly Dictionary<int, Button> SizeButtons = new Dictionary<int, Button>();
            // R1017: a card with versions (폰 러쉬's; Sword Fight's until R1025) asks for the version by its place in
            // GameModes.Versions; the key whose summary the card shows (the version matched says its own).
            public readonly Dictionary<int, Button> VersionButtons = new Dictionary<int, Button>();
            public string SummaryKey;
        }

        public bool ModeSelectOpen => Visible(modeSelect);

        // The mode and the size are picked and the party has them (Sword Fight's size comes with its mode).
        // R1011 (the user 12-05: "소드 파이트는 4대4 고정"): a party bigger than Sword Fight's side does not match into it.
        bool ModeSelectReady => msMode != null && msModel.ModeKey == msMode
                                && (MatchFormat.Fixed(msMode) > 0 ? !MatchFormat.TooBig(msMode, msModel.LeastMatchSize)
                                                                  : msSize > 0 && msModel.MatchSize == msSize);

        // R1023: the smallest room size the party may pick (the spectators' seats not counted in it).
        static int LeastRoom(in HudModel model) => model.LeastRoomSize > 0 ? model.LeastRoomSize : model.LeastMatchSize;

        // R1009: 방 생성's card is picked with a mode the party has and a size the party fits in.
        bool RoomReady => msRoomPicked && msRoomMode != null && msModel.ModeKey == msRoomMode && msRoomSize >= LeastRoom(msModel);

        // R1009: the random matching the leader's party is on, its search running - the screen stays open over it.
        static bool MatchingNow(in HudModel model) => model.Online && model.Leader && model.Matching && model.Busy;

        void BuildModeSelect()
        {
            modeSelect = root.Q<VisualElement>("mode-select");
            if (modeSelect == null) return;
            msBackdrop = modeSelect.Q<VisualElement>("ms-backdrop");
            msCode = Bind(root, "ms-code", () => Open(codeModal));
            IconText(msCode, MenuMarks.Icon.Hash);
            msMatch = Bind(root, "ms-match", PressMatchButton);
            msMatchText = msMatch?.Q<Label>(className: "a-cta-text");
            Bind(root, "ms-back", () => CloseModeSelect(false));   // its click sound is the button's (NetworkHudView.Sound.cs)
            msHint = root.Q<Label>("ms-hint");
            if (msMatch != null) GlassPlate.Button(msMatch);
            msBusy = root.Q<VisualElement>("ms-busy");
            msSpinner = root.Q<VisualElement>("ms-spinner");
            msBusyTitle = root.Q<Label>("ms-busy-title");
            msBusySub = root.Q<Label>("ms-busy-sub");
            msCancel = Bind(root, "ms-cancel", () => Cancel?.Invoke());
            root.Q("ms-title")?.Add(BandText(Loc.T("게임 모드 선택"), 32f, 560f, 42f, SilverStops, 28, TextAnchor.MiddleCenter));
            root.Q("ms-rule")?.Add(CenterRule(46f, 150f, 2f));

            var chips = root.Q<VisualElement>("ms-chips");
            for (int i = 0; i < msChipBoxes.Length; i++)
            {
                if (i > 0) Text(">", "ms-chip-sep", chips);
                msChipBoxes[i] = Element("ms-chip", chips);
                Text((i + 1).ToString(), "ms-chip-num", msChipBoxes[i]);
                msChipTexts[i] = Text("", "ms-chip-text", msChipBoxes[i]);
            }

            var cards = root.Q<VisualElement>("ms-cards");
            if (cards == null) return;
            foreach (var mode in GameModes.All) cards.Add(BuildModeCard(mode));
            cards.Add(BuildYardCard());   // R1009: the practice yard after the modes
            cards.Add(BuildRoomCard());   // R1009: then 방 생성
            for (int i = GameModes.All.Length + 2; i < ModeSelectCards; i++) cards.Add(BuildSoonCard());
        }

        VisualElement BuildModeCard(GameModeInfo mode)
        {
            var card = new ModeCard { Key = mode.Key, Playable = mode.Playable };
            card.Root = Element("ms-card", null);
            if (!mode.Playable) card.Root.AddToClassList("ms-locked");
            // the glass the right rail's cards had (10-27, design A): bright with a fuller gold edge while picked
            card.Plate = GlassPlate.On(card.Root, 12f);
            // The whole card is the click: a button under the words (they let the pointer through), the size buttons
            // over it.
            string key = mode.Key;
            card.Hit = Pressable("", "ms-hit", card.Root, () => PickModeCard(key));

            var art = Element("ms-art", card.Root);
            var logo = ModeLogo(mode.Key);
            if (logo != null) art.style.backgroundImage = new StyleBackground(logo);
            Text(Loc.T(mode.Name), "ms-name", card.Root, true);
            Text(Loc.T(mode.Tagline), "ms-tag", card.Root);
            card.Summary = Text(EvenWrap(Loc.T(mode.Summary), CardLineUnits), "ms-summary", card.Root);
            card.SummaryKey = mode.Key;
            // Under the summary, the sizes it is played at ("3 대 3 · 6 대 6"); nothing for Sword Fight's fixed one.
            int[] picks = MatchFormat.Fixed(mode.Key) > 0 ? Array.Empty<int>() : MatchFormat.Picks(mode.Key, false);
            var words = new List<string>();
            foreach (int n in picks) words.Add(Loc.F("{0} 대 {1}", n, n));
            card.Foot = Text(mode.Playable ? string.Join(" · ", words) : Loc.T("준비 중"), "ms-foot", card.Root);

            // The picked card asks for the size where its summary was. R1017: 폰 러쉬's asks for its version too (기본 /
            // 개선판), in a row of its own over the sizes. R1025: Sword Fight's (its size comes with it) asks for nothing.
            var versionList = GameModes.Versions(mode.Key);
            bool versions = versionList != null;
            card.Sizes = Element("ms-sizes", card.Root);
            Text(versions && picks.Length > 0 ? Loc.T("버전과 인원을 고르세요") : versions ? Loc.T("버전을 고르세요") : Loc.T("인원을 고르세요"),
                 "ms-sizes-ask", card.Sizes);
            if (versions)
            {
                var versionRow = Element(picks.Length > 0 ? "ms-size-row ms-room-row" : "ms-size-row", card.Sizes);
                for (int v = 0; v < versionList.Length; v++)
                {
                    int version = v;
                    card.VersionButtons[v] = Pressable(Loc.T(GameModes.VersionName(versionList[v].Key)), "size-btn ms-size ms-room-pick",
                                                       versionRow, () => PickVersion(version));
                }
            }
            var row = Element("ms-size-row", card.Sizes);
            foreach (int n in picks)
            {
                int size = n;
                card.SizeButtons[n] = Pressable(Loc.F("{0} 대 {1}", n, n), "size-btn ms-size", row, () => PickModeSize(size));
            }
            Show(card.Sizes, false);
            card.Badge = Text(Loc.T("선택됨"), "ms-badge", card.Root);
            Show(card.Badge, false);
            msCards.Add(card);
            return card.Root;
        }

        // WrapWords at the narrowest width that needs no more lines than the full one, so the lines come out
        // about even and a summary does not end on a lone word ("…, 먼저 / 10점" became "… 떨어뜨리면 / 1점, 먼저 10점").
        static string EvenWrap(string text, int units)
        {
            string wrapped = WrapWords(text, units);
            int lines = wrapped.Split('\n').Length;
            for (int w = units - 1; w > 0; w--)
            {
                string tighter = WrapWords(text, w);
                if (tighter.Split('\n').Length > lines) break;
                wrapped = tighter;
            }
            return wrapped;
        }

        // R1009 (the user 12-05: "커밍순에 연습장 넣어주고 매칭을 안돌린 사람이랑 매칭 돌린 사람도 같이 들어 올 수 있게"): the
        // practice yard in the first "COMING SOON" place - its badge, name and tag only (the user: "연습장은 여기 지워줘",
        // the summary and the gold "연습장 입장" under it gone). Not a mode: clicked twice it goes in with the party (the
        // user: "연습 장은 두번 클릭해서 들어가는 방식") - the first click picks it as a mode card is picked ("선택됨", the
        // others dim), a second click on it (a double click as well) is BrowseYard, the lobby's 연습장 입장, matching or not.
        VisualElement BuildYardCard()
        {
            var card = msYardCard = Element("ms-card ms-yard", null);
            msYardPlate = GlassPlate.On(card, 12f);
            msYardHit = Pressable("", "ms-hit ms-yard-hit", card, PressYardCard);
            var art = Element("ms-art", card);
            var logo = Resources.Load<Texture2D>("Menu/ModeLogo_PracticeYard");
            if (logo != null) art.style.backgroundImage = new StyleBackground(logo);
            Text(Loc.T("연습장"), "ms-name", card, true);
            msYardTag = Text(Loc.T("자유 연습"), "ms-tag", card);
            msYardWait = Text(EvenWrap(Loc.T("기다리는 동안 두 번 눌러 들어가세요. 상대를 찾으면 자동으로 경기로 이동합니다."), CardLineUnits),
                              "ms-summary ms-yard-wait", card);
            Show(msYardWait, false);
            msYardBadge = Text(Loc.T("한 번 더 누르면 입장"), "ms-badge", card);
            Show(msYardBadge, false);
            return card;
        }

        // The first click picks the yard's card (the screen's other picks let go; the party keeps its mode), the second goes
        // in. While a matching goes on the mode being matched stays up (RenderModeSelect shows the party's).
        void PressYardCard()
        {
            if (!msModel.CanBrowseYard) return;
            if (msYardPicked) { BrowseYard?.Invoke(); return; }
            msYardPicked = true;
            msRoomPicked = false;
            msMode = null;
            msSize = 0;
            RenderModeSelect(msModel);
        }

        // R1009 (the user 12-05: "나머지 커밍 순에 방생성을 넣어줘서 여기는 스크림 방 같은 형식으로 진행 할거야 친구끼리 6대6을
        // 할 수도 있고 4대4 이런식으로 다양하게 할 수 있는 구조로 만들어주고"): 방 생성 in the last "COMING SOON" place - a room
        // for friends to split into two sides (the room screen, R694: its seats, moving, spectators, its manager starts it
        // with two or more in). Picked, it asks under its tag for the room's mode (a mode card's pick: it goes to the party)
        // and its size, three to six a side (none under the party, MatchFormat.Fit); 방 만들기 below makes the room
        // (CreateRoom: SteamSession.FindMatch(true, size)) - the size goes with the room only, not to the party's matching.
        VisualElement BuildRoomCard()
        {
            var card = msRoomCard = Element("ms-card ms-room", null);
            msRoomPlate = GlassPlate.On(card, 12f);
            msRoomHit = Pressable("", "ms-hit", card, PressRoomCard);
            var art = Element("ms-art", card);
            var logo = Resources.Load<Texture2D>("Menu/ModeLogo_Room");
            if (logo != null) art.style.backgroundImage = new StyleBackground(logo);
            Text(Loc.T("방 생성"), "ms-name", card, true);
            Text(Loc.T("스크림"), "ms-tag", card);
            msRoomSetup = Element("ms-room-setup", card);
            var modes = Element("ms-room-row", msRoomSetup);
            foreach (var mode in GameModes.All)
            {
                if (!mode.Playable) continue;
                string key = mode.Key;
                msRoomModes[key] = Pressable(Loc.T(mode.Name), "size-btn ms-size ms-room-pick", modes, () => PickRoomMode(key));
            }
            var sizes = Element("ms-room-row", msRoomSetup);
            for (int n = MatchFormat.Smallest; n <= MatchFormat.Largest; n++)
            {
                int size = n;
                msRoomSizes[n] = Pressable(Loc.F("{0} 대 {1}", n, n), "size-btn ms-size ms-room-pick", sizes, () => PickRoomSize(size));
            }
            Show(msRoomSetup, false);
            msRoomBadge = Text(Loc.T("선택됨"), "ms-badge", card);
            Show(msRoomBadge, false);
            return card;
        }

        // 방 생성's card: a click picks it (the screen's other picks let go) and asks for the room's mode and size again each
        // time, as Pawn Rush's size is; a second click lets it go.
        void PressRoomCard()
        {
            if (!msModel.CanChangeMode || MatchingNow(msModel)) return;
            msRoomPicked = !msRoomPicked;
            msRoomMode = null;
            msRoomSize = 0;
            if (msRoomPicked) { msMode = null; msSize = 0; msYardPicked = false; }
            RenderModeSelect(msModel);
        }

        void PickRoomMode(string key)
        {
            if (!msRoomPicked || !msModel.CanChangeMode) return;
            // R1017: 폰 러쉬's button picked again goes on to the next version (폰 러쉬 > 폰 러쉬 개선판 > 폰 러쉬, its words
            // say which: RenderModeSelect); picked first it keeps the version the party has.
            var versions = GameModes.Versions(key);
            if (versions != null)
            {
                int now = GameModes.CardKey(msRoomMode) == key ? GameModes.VersionOf(msRoomMode) : -1;
                if (now >= 0) key = versions[(now + 1) % versions.Length].Key;
                else if (GameModes.CardKey(msModel.ModeKey) == key) key = msModel.ModeKey;
            }
            msRoomMode = key;
            if (key != msModel.ModeKey) PickMode?.Invoke(key);
            RenderModeSelect(msModel);
        }

        // R1017: the words on 방 생성's 폰 러쉬 button for a version.
        static string RoomPawnRushLabel(int version) =>
            version == 1 ? Loc.T("폰 러쉬 개선판") : Loc.T(GameModes.KingRush.Name);

        void PickRoomSize(int size)
        {
            if (!msRoomPicked || !msModel.CanChangeMode || size < LeastRoom(msModel)) return;
            msRoomSize = size;
            RenderModeSelect(msModel);
        }

        // R1009: the lobby's 게임 시작 - the mode screen; a member whose party is in the yard without it (the lobby's
        // 연습장에서 파티 합류): into the yard.
        void PressPlay()
        {
            if (MemberToYard(msModel)) BrowseYard?.Invoke();
            else OpenModeSelect();
        }

        static bool MemberToYard(in HudModel model) => model.Online && !model.Leader && !model.Busy && model.CanBrowseYard;

        // A place for a mode still to come: the empty seat's dashed edge (no glass), a "?" in a ring, not clickable.
        static VisualElement BuildSoonCard()
        {
            var card = Element("ms-card ms-soon-card", null);
            GlassPlate.On(card, 12f).Set(false, true);
            var ring = Element("ms-q-ring", card);
            Text("?", "ms-q", ring, true);
            Text("COMING SOON", "ms-soon", card);   // English in every language, as the proposal has it
            Text(Loc.T("준비 중"), "ms-soon-sub", card);
            return card;
        }

        // The title's rule, centred: silver fading in, a short gold bar, silver fading out.
        static VisualElement CenterRule(float gold, float fade, float thick)
        {
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.style.flexDirection = FlexDirection.Row;
            rule.Add(RulePart(fade, thick, MenuArt.Ramp(false, MenuArt.HudBlend.Tint, (0f, Alpha(Silver, 0f)), (1f, Silver))));
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.width = gold; bar.style.height = thick; bar.style.backgroundColor = Gold;
            rule.Add(bar);
            rule.Add(RulePart(fade, thick, MenuArt.Ramp(false, MenuArt.HudBlend.Tint, (0f, Silver), (1f, Alpha(Silver, 0f)))));
            return rule;
        }

        static VisualElement RulePart(float width, float thick, Texture2D ramp)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            part.style.width = width; part.style.height = thick;
            if (ramp != null) part.style.backgroundImage = new StyleBackground(ramp);
            return part;
        }

        // ---------- open and shut ----------

        // The idle leader's (게임 시작), or the leader's over the random matching it started (the lobby's matching card).
        static bool CanOpenModeSelect(in HudModel model) =>
            model.Online && ((model.CanChangeMode && !model.Busy) || MatchingNow(model));

        void OpenModeSelect()
        {
            if (modeSelect == null || ModeSelectOpen || !CanOpenModeSelect(msModel)) return;
            msMode = null;
            msSize = 0;
            msYardPicked = false;
            msRoomPicked = false;
            msRoomMode = null;
            msRoomSize = 0;
            CloseVoiceMenu();
            Close(friendsPanel);
            Close(partyPanel);
            Close(detailsPanel);
            Close(codeModal);
            SnapBackdrop();
            Show(modeSelect, true);
            Show(bottomRight, false);
            RenderModeSelect(msModel);
            if (lbOn) OpenModePage();   // R1129: the approved page over this screen (NetworkHudView.ModePage.cs)
        }

        // Back to the lobby (Esc, "ESC 이전으로", another tab, or the leader may pick no more).
        void CloseModeSelect(bool sound)
        {
            if (!ModeSelectOpen) return;
            if (sound) MenuSound.Play(MenuSound.Kind.Close);
            Show(modeSelect, false);
            Show(bottomRight, true);
            Close(codeModal);
            if (lbOn) ClosedModePage();   // R1129
        }

        // The lobby's capture tool (LobbyTabsCapture: the AI's own look at the layout, not a user check): the mode screen
        // open with this pick, sending nothing to the party; the model last rendered stands for the party. `yard`: the
        // practice yard's card picked instead (R1009).
        public void PreviewModeSelect(string mode, int size, bool yard = false)
        {
            if (!ModeSelectOpen) OpenModeSelect();
            msMode = yard ? null : mode;
            msSize = yard ? 0 : size;
            msYardPicked = yard;
            msRoomPicked = false;
            RenderModeSelect(msModel);
            if (lbOn) PreviewModePage(yard ? null : mode, yard ? 0 : size, false);   // R1129
        }

        // R1009: the capture tool's 방 생성 card, picked with this room mode and size (null / 0: not yet).
        public void PreviewRoomCard(string mode, int size)
        {
            if (!ModeSelectOpen) OpenModeSelect();
            msMode = null;
            msSize = 0;
            msYardPicked = false;
            msRoomPicked = true;
            msRoomMode = mode;
            msRoomSize = size;
            RenderModeSelect(msModel);
            if (lbOn) PreviewModePage(mode, size, true);   // R1129: the custom page
        }

        // The screen's one button (Enter too): 매칭 시작, or 방 만들기 while 방 생성's card is picked (R1009).
        void PressMatchButton()
        {
            if (msRoomPicked) { if (RoomReady && msModel.CanCreateTest) CreateRoom?.Invoke(msRoomSize); }
            // The user 12-09 ("연습장은 입장하기로 바꿔줘"): with the yard's card picked the button is 입장하기 and goes in,
            // as a second click on the card does.
            else if (msYardPicked && !MatchingNow(msModel)) { if (msModel.CanBrowseYard) BrowseYard?.Invoke(); }
            else if (ModeSelectReady && msModel.CanPlay)
            {
                // R1011: a mode played at one size queues at it, also when the party picked it too big and has since
                // shrunk back under it with its older size still picked (five picked Sword Fight, then one left).
                int fixedSize = MatchFormat.Fixed(msMode);
                if (fixedSize > 0 && msModel.MatchSize != fixedSize) PickSize?.Invoke(fixedSize);
                Play?.Invoke();
            }
        }

        // ---------- picks ----------

        void PickModeCard(string key)
        {
            var info = GameModes.Find(key);
            if (info == null || !info.Playable || !msModel.CanChangeMode) return;
            msYardPicked = false;   // R1009: a mode card picked lets the yard's and 방 생성's cards go
            msRoomPicked = false;
            // A second click on the picked card lets it go: nothing can start until one is picked again (the party
            // keeps the mode it has).
            if (GameModes.CardKey(msMode) == key) { msMode = null; msSize = 0; RenderModeSelect(msModel); return; }
            // JY-sword-rework: Sword Fight's card keeps the version the party already has (its buttons say which); R1017
            // 폰 러쉬's too.
            if (GameModes.Versions(key) != null && GameModes.CardKey(msModel.ModeKey) == key) key = msModel.ModeKey;
            msMode = key;
            msSize = 0;   // Pawn Rush's size is picked again each time its card is (the proposal, page 5)
            if (key != msModel.ModeKey) PickMode?.Invoke(key);
            int fixedSize = MatchFormat.Fixed(key);
            if (fixedSize > 0)
            {
                // R1011: always that size; a party bigger than a side is told why it cannot match (RenderModeSelect).
                msSize = fixedSize;
                if (!MatchFormat.TooBig(key, msModel.LeastMatchSize) && msSize != msModel.MatchSize) PickSize?.Invoke(msSize);
            }
            RenderModeSelect(msModel);
        }

        // JY-sword-rework: a version on Sword Fight's picked card - it is the party's mode (PickMode, as the card's own pick
        // goes), so the matching and the room it makes carry it by themselves; its size is Sword Fight's. R1017: 폰 러쉬's
        // versions the same way (the size picked stays).
        void PickVersion(int version)
        {
            var versions = GameModes.Versions(msMode);
            if (versions == null || version < 0 || version >= versions.Length || !msModel.CanChangeMode || MatchingNow(msModel)) return;
            string key = versions[version].Key;
            msMode = key;
            if (key != msModel.ModeKey) PickMode?.Invoke(key);
            RenderModeSelect(msModel);
        }

        void PickModeSize(int size)
        {
            if (msMode == null || MatchFormat.Fixed(msMode) > 0 || !msModel.CanChangeSize || size < msModel.LeastMatchSize) return;
            msSize = size;
            if (size != msModel.MatchSize) PickSize?.Invoke(size);
            RenderModeSelect(msModel);
        }

        // ---------- refresh ----------

        void RenderModeSelect(in HudModel model)
        {
            msModel = model;
            if (modeSelect == null) return;
            // R1009: open while the leader may pick, or over the random matching it started (the user 12-05: "매칭 시작을
            // 눌러도 게임 모드 선택 창에 그대로 남아 있고"); a room, the match starting, the party passed on, Steam gone or
            // another tab shut it.
            bool holds = model.Online && Tab == LobbyTab.Play && ((model.Leader && model.Matching) || (!model.Busy && model.CanChangeMode));
            if (ModeSelectOpen && !holds) CloseModeSelect(false);
            if (!ModeSelectOpen) return;

            bool matching = MatchingNow(model), room = msRoomPicked && !matching;
            // A size the party has outgrown (someone joined) is picked again.
            if (msMode != null && MatchFormat.Fixed(msMode) == 0 && msSize > 0 && msSize < model.LeastMatchSize) msSize = 0;
            if (msRoomSize > 0 && msRoomSize < LeastRoom(model)) msRoomSize = 0;
            // What the chips say: the matching's mode and size while it goes on (the party's), 방 생성's while its card is
            // picked, the mode card's otherwise.
            string shownKey = matching ? model.ModeKey : room ? msRoomMode : msMode;
            var mode = shownKey != null ? GameModes.Find(shownKey) : null;
            int shownSize = matching ? model.MatchSize : room ? msRoomSize : msSize;
            bool fixedSize = mode != null && !room && MatchFormat.Fixed(mode.Key) > 0;
            bool hasSize = fixedSize || shownSize > 0, sized = mode != null && hasSize;
            // R1009: the yard's card picked while the yard can no longer be gone to lets go; a pick of any kind dims the
            // other cards.
            if (msYardPicked && !model.CanBrowseYard) msYardPicked = false;
            bool anyPicked = msMode != null || msYardPicked || room;
            string badge = matching ? Loc.T("매칭 중") : Loc.T("선택됨");

            foreach (var card in msCards)
            {
                // JY-sword-rework: a version of Sword Fight is on Sword Fight's card (GameModes.CardKey).
                bool on = card.Key == GameModes.CardKey(matching ? model.ModeKey : msMode);
                card.Plate.Set(on, false);
                card.Root.EnableInClassList("ms-card-on", on);
                // R1009: while matching every mode but the one matched is locked (dim, no lift) and none is a click.
                card.Root.EnableInClassList("ms-locked", !card.Playable || (matching && !on));
                card.Root.EnableInClassList("ms-card-dim", !card.Playable || ((anyPicked || matching) && !on));
                card.Hit.SetEnabled(card.Playable && !matching);
                if (card.Badge.text != badge) card.Badge.text = badge;
                Show(card.Badge, on);
                // The size is asked while picking; while matching the card keeps its face (the row below says the size).
                // JY-sword-rework: Sword Fight's asks for the version the same way.
                bool asks = on && !matching && (card.SizeButtons.Count > 0 || card.VersionButtons.Count > 0);
                Show(card.Sizes, asks);
                Show(card.Summary, !asks);
                Show(card.Foot, !asks && card.Foot.text.Length > 0);
                foreach (var pair in card.SizeButtons)
                {
                    bool picked = on && pair.Key == msSize, fits = model.CanChangeSize && pair.Key >= model.LeastMatchSize;
                    pair.Value.EnableInClassList("size-btn-on", picked);
                    pair.Value.EnableInClassList("size-btn-off", !picked && !fits);
                    pair.Value.SetEnabled(fits);
                }
                if (card.VersionButtons.Count > 0)
                {
                    int version = on ? GameModes.VersionOf(matching ? model.ModeKey : msMode) : -1;
                    foreach (var pair in card.VersionButtons)
                    {
                        pair.Value.EnableInClassList("size-btn-on", pair.Key == version);
                        pair.Value.SetEnabled(model.CanChangeMode);
                    }
                    // The version matched says its own summary (rewrapped only when it changes).
                    var versionList = GameModes.Versions(card.Key);
                    string summaryKey = version > 0 && versionList != null && version < versionList.Length ? versionList[version].Key : card.Key;
                    if (card.SummaryKey != summaryKey)
                    {
                        card.SummaryKey = summaryKey;
                        var shown = GameModes.Find(summaryKey);
                        if (shown != null) card.Summary.text = EvenWrap(Loc.T(shown.Summary), CardLineUnits);
                    }
                }
            }

            // R1009: the practice yard's card - clickable while the yard can be gone to (LobbyBootstrap.YardOffered: not
            // while going back into a left match is open, the way in already running, a build without the yard's scene);
            // picked as a mode card is, dim like the others while one is picked (still a click) - but never while a
            // matching goes on, when it is the one card still a click. Once picked its button is "armed": the next click
            // goes in (and sounds 확정, NetworkHudView.Sound.cs).
            if (msYardCard != null)
            {
                bool yard = model.CanBrowseYard, on = msYardPicked;
                msYardPlate.Set(on, false);
                msYardCard.EnableInClassList("ms-card-on", on);
                msYardCard.EnableInClassList("ms-locked", !yard);
                msYardCard.EnableInClassList("ms-card-dim", !yard || (!matching && anyPicked && !on));
                msYardHit.SetEnabled(yard);
                msYardHit.EnableInClassList("ms-yard-armed", on);
                Show(msYardBadge, on);
                // R1022: while matching, the card is the way to wait - "매칭 중에도 입장" and the two lines under it.
                bool waits = matching && yard;
                string tag = waits ? Loc.T("매칭 중에도 입장") : Loc.T("자유 연습");
                if (msYardTag != null && msYardTag.text != tag) msYardTag.text = tag;
                msYardCard.EnableInClassList("ms-yard-waits", waits);
                Show(msYardWait, waits && !on);
            }

            // R1009: 방 생성's card - a click while the leader may pick (not while matching); picked, its mode and size
            // buttons under the tag (a size under the party off, as Pawn Rush's are).
            if (msRoomCard != null)
            {
                bool can = model.CanChangeMode && !matching;
                msRoomPlate.Set(room, false);
                msRoomCard.EnableInClassList("ms-card-on", room);
                msRoomCard.EnableInClassList("ms-locked", !can);
                msRoomCard.EnableInClassList("ms-card-dim", !can || (anyPicked && !room));
                msRoomHit.SetEnabled(can);
                Show(msRoomBadge, room);
                Show(msRoomSetup, room);
                foreach (var pair in msRoomModes)
                {
                    bool picked = pair.Key == GameModes.CardKey(msRoomMode);
                    pair.Value.EnableInClassList("size-btn-on", picked);
                    // R1017: 폰 러쉬's button says the version picked (clicked again it goes on to the next). R1025: 소드
                    // 파이트's has no versions any more (the lobby's 기본 / 다듬은 판 / 확장판 are gone).
                    if (GameModes.PawnRush(pair.Key))
                    {
                        int version = picked ? GameModes.VersionOf(msRoomMode) : 0;
                        string label = RoomPawnRushLabel(version);
                        if (pair.Value.text != label) pair.Value.text = label;
                    }
                }
                foreach (var pair in msRoomSizes)
                {
                    bool picked = pair.Key == msRoomSize, fits = pair.Key >= LeastRoom(model);
                    pair.Value.EnableInClassList("size-btn-on", picked);
                    pair.Value.EnableInClassList("size-btn-off", !picked && !fits);
                    pair.Value.SetEnabled(fits);
                }
            }

            SetChip(0, mode != null ? Loc.T(mode.Name) : Loc.T("모드"), mode != null, mode == null);
            SetChip(1, fixedSize ? Loc.T("인원 선택 없음") : shownSize > 0 ? Loc.F("{0} 대 {1}", shownSize, shownSize) : Loc.T("인원"),
                    hasSize, !hasSize && (mode != null || room));
            // R1009 (the user 12-05: "매치 메이킹을 매칭 시작으로 변경해줘", "매칭 시작 옆에 있는 방 생성은 지워줘"): the button's
            // words, "매칭 중" while the matching goes on.
            // The user 12-09 ("연습장은 입장하기로 바꿔줘"): 입장하기 with the yard's card picked.
            bool yardPick = msYardPicked && !matching && !room;
            SetChip(2, matching ? Loc.T("매칭 중") : room ? Loc.T("방 만들기") : yardPick ? Loc.T("입장하기") : Loc.T("매칭 시작"), false,
                    sized || yardPick);

            // R1009: while the matching goes on, the matching row in the button's place - the lobby card's spinner,
            // "상대를 찾는 중", the size and the time (its BusySub) and 매칭 취소.
            Show(msMatch, !matching);
            Show(msBusy, matching);
            if (matching)
            {
                string title = string.IsNullOrEmpty(model.BusyTitle) ? Loc.T("상대를 찾는 중") : model.BusyTitle, sub = model.BusySub ?? "";
                if (msBusyTitle != null && msBusyTitle.text != title) msBusyTitle.text = title;
                if (msBusySub != null && msBusySub.text != sub) msBusySub.text = sub;
                Enable(msCancel, model.CanCancel);
            }
            string action = room ? Loc.T("방 만들기") : yardPick ? Loc.T("입장하기") : Loc.T("매칭 시작");
            if (msMatchText != null && msMatchText.text != action) msMatchText.text = action;
            Enable(msMatch, room ? RoomReady && model.CanCreateTest : yardPick ? model.CanBrowseYard : ModeSelectReady && model.CanPlay);
            // 방 번호로 참가 as the lobby's 코드로 참가 is: not while matching.
            Enable(msCode, !matching && (model.CanJoinParty || model.CanJoinMatch));
            // Why matchmaking is off once everything is picked: a deserter's stop, or bots in the party (방 생성 takes them).
            // R1011: or a party too big for Sword Fight's four a side.
            string blocked = matching || room || !sized ? ""
                : fixedSize && MatchFormat.TooBig(mode.Key, model.LeastMatchSize) ? Loc.F(MatchFormat.FixedSizeMessage, MatchFormat.Fixed(mode.Key))
                : model.CanPlay ? "" : !string.IsNullOrEmpty(model.PlayNote) ? model.PlayNote : model.BotsNote ?? "";
            // Under the buttons only that reason, in red; the guiding lines are gone (the user, 12-05: "글 지워주고").
            if (msHint != null)
            {
                if (msHint.text != blocked) msHint.text = blocked;
                msHint.EnableInClassList("ms-hint-warn", blocked != "");
                Show(msHint, blocked != "");
            }
        }

        void SetChip(int i, string text, bool done, bool next)
        {
            var box = msChipBoxes[i];
            if (box == null) return;
            if (msChipTexts[i].text != text) msChipTexts[i].text = text;
            box.EnableInClassList("ms-chip-done", done);
            box.EnableInClassList("ms-chip-next", next && !done);
        }

        // ---------- the blurred lobby behind ----------

        // The proposal's "로비 무대를 흐리고 어둡게 - 같은 공간에서 열린 창이라는 느낌": one frame of the lobby camera, small,
        // stepped down to an eighth and back up so it comes out soft (no blur shader), under the screen's dark shade
        // (.ms-shade). Without the camera, or if the frame cannot be taken, the screen's own dark fill shows instead.
        void SnapBackdrop()
        {
            if (msBackdrop == null) return;
            if (lineupCamera == null || !lineupCamera.isActiveAndEnabled || Screen.width <= 0)
            {
                msBackdrop.style.backgroundImage = StyleKeyword.None;
                return;
            }
            const int w = 512;
            int h = Mathf.Clamp(Mathf.RoundToInt(w * (float)Screen.height / Screen.width), 120, 320) / 8 * 8;
            var steps = new RenderTexture[3];
            var target = lineupCamera.targetTexture;
            var active = RenderTexture.active;
            try
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    steps[i] = RenderTexture.GetTemporary(w >> i, h >> i, i == 0 ? 24 : 0, RenderTextureFormat.ARGB32);
                    steps[i].filterMode = FilterMode.Bilinear;
                }
                lineupCamera.targetTexture = steps[0];
                lineupCamera.Render();
                lineupCamera.targetTexture = target;
                for (int i = 1; i < steps.Length; i++) Graphics.Blit(steps[i - 1], steps[i]);
                for (int i = steps.Length - 1; i > 0; i--) Graphics.Blit(steps[i], steps[i - 1]);
                if (msShot == null || msShot.width != w || msShot.height != h)
                {
                    if (msShot != null) Destroy(msShot);
                    msShot = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                }
                RenderTexture.active = steps[0];
                msShot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                msShot.Apply();
                msBackdrop.style.backgroundImage = new StyleBackground(msShot);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChessFight] 모드 선택 화면의 흐린 로비 배경을 만들지 못했습니다: " + e.Message);
                msBackdrop.style.backgroundImage = StyleKeyword.None;
            }
            finally
            {
                lineupCamera.targetTexture = target;
                RenderTexture.active = active;
                foreach (var step in steps) if (step != null) RenderTexture.ReleaseTemporary(step);
            }
        }

        void ReleaseModeSelect()
        {
            if (msShot != null) Destroy(msShot);
            msShot = null;
        }
    }
}
