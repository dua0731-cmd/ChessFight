using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // Everything the lobby HUD needs to draw one refresh. The view stays ignorant
    // of Steam so the layout can be edited and tested without a session.
    public struct HudModel
    {
        public bool Online, CanRetry;
        public string PlayerName, Status, Details, Version;
        public int FriendsOnline;

        // The party's mode. Only an idle party leader may change it (on the mode screen the lobby's mode card opens, R1135).
        public string ModeKey;
        public bool CanChangeMode;
        // R1009: this player leads the party (or has none yet): a member's 매칭 시작 is off, "파티장이 고르는 중".
        public bool Leader;
        // R962: how many a side random matching looks for (MatchFormat). Only an idle party leader may change it, and
        // never to fewer than the party has (LeastMatchSize). RoomSeats: the seats of both sides of the room this
        // player is in, or of the size it searches for. MatchSizes: what the session allows (the mode screen offers
        // MatchFormat.Picks of the mode since R1009).
        // LeastRoomSize (R1023): the smallest size the 방 생성 card offers - the spectators' seats take what does not fit
        // the two sides (MatchFormat.LeastRoom); 0 reads as LeastMatchSize.
        public int MatchSize, LeastMatchSize, RoomSeats, LeastRoomSize;
        public int[] MatchSizes;
        public bool CanChangeSize;

        public int PartySize;
        public string PartyCode, Bots, BotsNote;
        public bool CanAddBot, CanRemoveBot, CanLeaveParty, CanCopyParty;

        // Idle: 연습장 and 매칭 시작. Busy: the mode card says so (BusyTitle, BusySub) over 매칭 취소 (R1135).
        public bool Busy, CanPlay, CanCancel, ShowStart, CanStart;
        // R533: why 매칭 시작 is off just now (a deserter's matchmaking stop with the time left, a left match still
        // running, R1135 a member still in one); "" for nothing.
        public string PlayNote;
        // R538: the match this player left is still running and takes them back: the line under "경기로 돌아가기"
        // (its mode); "" for no such match, and the button is not there.
        public string RejoinNote;
        public string BusyTitle, BusySub;
        // R1009: a random match looked for or waited for by this player's party (SteamSession.YardMatching: not a room
        // of its own, not started) - the leader's mode screen may be open over it, with the way into the yard.
        public bool Matching;
        // The practice yard may be gone to now (LobbyBootstrap.YardOffered): the lobby's 연습장 (R1135), the mode screen's
        // while matching, and a member's lobby button while its party is in the yard without it.
        public bool CanBrowseYard;
        // R918: the words for going in (a member's "연습장에서 파티 합류").
        public string BrowseYardLabel;

        // The matchmaking panel at the top: our side on the left, 6 slots each.
        public bool ShowMatch, ShowRoomTools, CanFillRoom, CanClearRoomBots;
        public string MatchKicker, MatchTitle, MatchTimer, MatchNote, RoomCode;
        public int OurTeam, OursFilled, TheirsFilled;

        public bool CanInvite, CanJoinParty, CanJoinMatch, CanCreateTest;
        public bool ShowTestBots, CanAddAlly, CanRemoveAlly, CanAddEnemy, CanRemoveEnemy;
        public int AllyDummies, EnemyDummies;
        public string TestHint;
    }

    // Binds NetworkHud.uxml. The element names in the UXML and the Q<T>(name)
    // lookups here are a contract: renaming one without the other fails at run time.
    [DisallowMultipleComponent]
    public sealed partial class NetworkHudView : MonoBehaviour
    {
        public event Action Play, StartGame, Cancel, LeaveParty, CopyParty, CopyMatch;
        // R1009: the mode screen's 방 생성 card - a room for friends, that many a side (SteamSession.FindMatch(true, size)).
        public event Action<int> CreateRoom;
        // R538: "경기로 돌아가기" - back into the started match this player left.
        public event Action Rejoin;
        // To the practice yard: the lobby's 연습장, the mode screen's while matching, a member's 연습장에서 파티 합류 (R870, R1135).
        public event Action BrowseYard;
        public event Action AddBot, RemoveBot, FillRoom, ClearRoomBots, RetrySteam;
        public event Action AddAllyDummy, RemoveAllyDummy, AddEnemyDummy, RemoveEnemyDummy;
        public event Action FriendsOpened, RefreshFriends, SteamOverlayInvite;
        // My name top right was pressed: change it (R85, NameChange).
        public event Action Rename;
        public event Action<ulong> JoinParty, JoinMatch, InviteFriend;
        // R529: the party invite card's buttons (the party the invite is for).
        public event Action<ulong> AcceptInvite, DeclineInvite;
        // The mode screen's 선택 완료 (NetworkHudView.ModeSelect.cs), and a size the party has outgrown at 매칭 시작.
        public event Action<string> PickMode;
        public event Action<int> PickSize;

        const int FriendsPerPage = 7;
        const float ToastSeconds = 3.5f;

        PanelSettings ownedPanel;
        VisualElement root;
        // Every button and what it does, so the fallback router below can fire one
        // without going through the event system.
        readonly Dictionary<Button, Action> actions = new Dictionary<Button, Action>();
        bool pointerSeen, fallbackDead, diagnosed;
        float diagnoseAt, toastUntil, spin;
        // A left press the fallback router holds for a frame (FallbackClick).
        int pressedAt = -1;
        Vector2 pressedPoint;
        Func<bool> chatBlocker;

        Label status, details, profile, version, toast, offlineText;
        // R1100: the FPS after my name (ShowPerf), refreshed every half second.
        VisualElement perfRule, perfChip;
        Label perfKey, perfFps;
        float perfAt;
        Button partyOpen, friendsOpen, detailsOpen, profileOpen, retry, play, cancel, start, codeOpen, leaveParty, copyParty;
        Button botsLess, botsMore, fillRoom, clearRoomBots, joinParty, joinMatch;
        Label partyCount, partyCode, bots, botsNote;
        // The mode card and the buttons under it (NetworkHudView.Station.cs); spinner: the card's, while matching.
        VisualElement bottomRight;
        VisualElement offline, spinner, roomTools;
        VisualElement matchPanel, slotsOurs, slotsTheirs;
        Label matchKicker, matchTitle, matchTimer, matchNote, matchCount, roomCode;
        VisualElement testBots;
        Label allyDummies, enemyDummies, testHint, partyBotsTitle;
        Button allyLess, allyMore, enemyLess, enemyMore;
        readonly List<VisualElement> ourSlots = new List<VisualElement>(), theirSlots = new List<VisualElement>();
        TextField code;

        VisualElement friendsPanel, partyPanel, detailsPanel, codeModal;
        VisualElement friendsList;
        Label friendsInfo, friendsPage;
        Button friendsOnline, friendsAll;
        readonly List<FriendInfo> friends = new List<FriendInfo>();
        readonly HashSet<ulong> partyIds = new HashSet<ulong>();
        readonly List<Button> friendButtons = new List<Button>();
        int friendPage;
        bool onlineOnly = true, canInvite;

        // R529 (user 11-09: "파티초대 메시지가 인게임에서 출력될 수 있게"): a party invite this PC received, with 수락 / 거절.
        VisualElement inviteCard;
        Label inviteText;
        ulong inviteLobby;

        // (R1009: the mode rail that rose over "모드 선택" under the pointer (10-17), the mode plate over it (R529) and the
        // size row (R962) gave way to one "게임 시작" and the mode screen it opened. R1135: a mode card over 연습장 and 매칭
        // 시작, NetworkHudView.Station.cs, and the mode screen the card opens, NetworkHudView.ModeSelect.cs.)

        // Nameplates over the 3D lineup.
        VisualElement lineupLayer;
        Camera lineupCamera;
        readonly List<LineupEntry> lineup = new List<LineupEntry>();
        readonly List<VisualElement> plates = new List<VisualElement>();
        readonly List<Button> inviteButtons = new List<Button>();
        // Voice chat on the nameplates (R131): a loudspeaker before each member's name (party green
        // while talking, red when I muted them), and a click on another member's plate opens a small
        // menu with one button, 음소거 / 음소거 풀기 (kept on this PC, the other side never knows).
        readonly List<ChessGlyphs.SpeakerMark> plateVoices = new List<ChessGlyphs.SpeakerMark>();
        readonly List<VisualElement> plateRings = new List<VisualElement>(), plateRows = new List<VisualElement>();
        VisualElement voiceMenu;
        Button voiceMenuButton;
        ChessGlyphs.SpeakerMark voiceMenuIcon;
        Label voiceMenuName, voiceMenuText;
        int voiceMenuIndex = -1;

        public bool IsTyping
        {
            get
            {
                var focused = code?.panel?.focusController.focusedElement as VisualElement;
                return focused != null && Visible(codeModal) && (focused == code || code.Contains(focused));
            }
        }
        public bool FriendsOpen => Visible(friendsPanel);

        // The centre of my name top right, as a fraction of the screen from the top
        // left: the transition into the name screen closes there.
        public Vector2 ProfileAt
        {
            get
            {
                if (profileOpen?.panel == null || root == null || root.worldBound.width <= 0) return new Vector2(.9f, .05f);
                var c = profileOpen.worldBound.center;
                var r = root.worldBound;
                return new Vector2((c.x - r.x) / r.width, (c.y - r.y) / r.height);
            }
        }

        public void Build(VisualTreeAsset layout, ThemeStyleSheet theme, PanelSettings settings, Vector2Int referenceResolution)
        {
            root = RuntimePanels.Create(gameObject, layout, theme, settings, referenceResolution, out ownedPanel);
            if (root == null) return;
            RuntimePanels.WholeWords(ownedPanel);

            status = root.Q<Label>("status"); details = root.Q<Label>("details");
            profile = root.Q<Label>("profile"); version = root.Q<Label>("version");
            perfRule = root.Q<VisualElement>("perf-rule"); perfChip = root.Q<VisualElement>("perf-chip");
            perfKey = root.Q<Label>("perf-key"); perfFps = root.Q<Label>("perf-fps");
            ShowPerf();
            toast = root.Q<Label>("toast"); offline = root.Q<VisualElement>("offline");
            offlineText = root.Q<Label>("offline-text");
            partyCount = root.Q<Label>("party-count"); partyCode = root.Q<Label>("party-code");
            bots = root.Q<Label>("bots"); botsNote = root.Q<Label>("bots-note");
            spinner = root.Q<VisualElement>("spinner");
            matchPanel = root.Q<VisualElement>("match-panel");
            matchKicker = root.Q<Label>("match-kicker"); matchTitle = root.Q<Label>("match-title");
            matchTimer = root.Q<Label>("match-timer"); matchNote = root.Q<Label>("match-note");
            matchCount = root.Q<Label>("match-count");
            roomTools = root.Q<VisualElement>("room-tools"); roomCode = root.Q<Label>("room-code");
            testBots = root.Q<VisualElement>("test-bots");
            allyDummies = root.Q<Label>("ally-dummies"); enemyDummies = root.Q<Label>("enemy-dummies");
            testHint = root.Q<Label>("test-hint"); partyBotsTitle = root.Q<Label>("party-bots-title");
            slotsOurs = root.Q<VisualElement>("slots-ours"); slotsTheirs = root.Q<VisualElement>("slots-theirs");
            code = root.Q<TextField>("code");
            FieldCaret.Attach(code, new Color(1f, .863f, .596f));
            ImeGuard.Watch(code);   // R530: the IME follows the keyboard into the room-number field too
            friendsPanel = root.Q<VisualElement>("friends"); detailsPanel = root.Q<VisualElement>("details-card");
            partyPanel = root.Q<VisualElement>("party-card");
            codeModal = root.Q<VisualElement>("code-modal");
            friendsList = root.Q<VisualElement>("friends-list");
            WatchSideCards();   // R999: the side cards end over the bottom-right column
            friendsInfo = root.Q<Label>("friends-info"); friendsPage = root.Q<Label>("friends-page");
            bottomRight = root.Q<VisualElement>("bottom-right");
            lineupLayer = root.Q<VisualElement>("lineup");
            for (int i = 0; i < TeamReservations.TeamSize; i++)
            {
                ourSlots.Add(Slot(slotsOurs));
                theirSlots.Add(Slot(slotsTheirs));
            }

            root.focusable = true;
            root.RegisterCallback<PointerDownEvent>(evt =>
            {
                // One-shot proof that the panel receives pointer events at all. If a
                // button never responds and this never logs, the runtime input
                // backend is the problem, not the layout or the enabled states.
                if (!pointerSeen) { pointerSeen = true; Debug.Log("[ChessFight] HUD 포인터 입력 확인됨."); }
                if (SecondHalf(evt.position)) { evt.StopImmediatePropagation(); return; }
                var target = evt.target as VisualElement;
                // A click outside the nameplate menu closes it (its own plate toggles it instead).
                if (voiceMenu != null && voiceMenuIndex >= 0 &&
                    !(target != null && (target == voiceMenu || voiceMenu.Contains(target) || target.ClassListContains("plate-hit"))))
                    CloseVoiceMenu();
                // Clicking anywhere but the number field hands focus back, so the
                // keyboard shortcuts work again.
                if (code == null) return;
                if (target != code && (target == null || !code.Contains(target))) root.Focus();
            }, TrickleDown.TrickleDown);

            BuildStation();   // R1135: the mode card, 연습장 and 매칭 시작 (NetworkHudView.Station.cs)
            leaveParty = Bind(root, "leave-party", () => LeaveParty?.Invoke());
            retry = Bind(root, "retry", () => RetrySteam?.Invoke());
            botsMore = Bind(root, "bots-more", () => AddBot?.Invoke());
            botsLess = Bind(root, "bots-less", () => RemoveBot?.Invoke());
            fillRoom = Bind(root, "fill-bots", () => FillRoom?.Invoke());
            clearRoomBots = Bind(root, "clear-bots", () => ClearRoomBots?.Invoke());
            allyMore = Bind(root, "ally-more", () => AddAllyDummy?.Invoke());
            allyLess = Bind(root, "ally-less", () => RemoveAllyDummy?.Invoke());
            enemyMore = Bind(root, "enemy-more", () => AddEnemyDummy?.Invoke());
            enemyLess = Bind(root, "enemy-less", () => RemoveEnemyDummy?.Invoke());
            copyParty = Bind(root, "copy-party", () => CopyParty?.Invoke());
            Bind(root, "copy-match", () => CopyMatch?.Invoke());

            partyOpen = Bind(root, "party-open", () => TogglePanel(partyPanel));
            Bind(root, "party-close", () => Close(partyPanel));
            friendsOpen = Bind(root, "friends-open", () => { if (FriendsOpen) Close(friendsPanel); else OpenFriends(); });
            profileOpen = Bind(root, "profile-open", () => Rename?.Invoke());
            detailsOpen = Bind(root, "details-open", () => TogglePanel(detailsPanel));
            Bind(root, "details-close", () => Close(detailsPanel));
            codeOpen = Bind(root, "code-open", () => OpenCode(false));
            Bind(root, "code-close", () => Close(codeModal));

            joinParty = Bind(root, "join-party", () => { if (TryReadCode(out ulong id)) { Close(codeModal); JoinParty?.Invoke(id); } });
            joinMatch = Bind(root, "join-test", () => { if (TryReadCode(out ulong id)) { Close(codeModal); JoinMatch?.Invoke(id); } });
            BuildCode();
            // Pasting sidesteps the number field entirely, which matters because a
            // panel that gets no pointer events gets no keystrokes either.
            Bind(root, "paste", () => { if (code != null) code.value = GUIUtility.systemCopyBuffer.Trim(); });

            Bind(root, "friends-close", () => Close(friendsPanel));
            Bind(root, "friends-refresh", () => RefreshFriends?.Invoke());
            Bind(root, "friends-overlay", () => SteamOverlayInvite?.Invoke());
            Bind(root, "friends-prev", () => { friendPage--; DrawFriends(); });
            Bind(root, "friends-next", () => { friendPage++; DrawFriends(); });
            friendsOnline = Bind(root, "friends-online", () => { onlineOnly = true; friendPage = 0; DrawFriends(); });
            friendsAll = Bind(root, "friends-all", () => { onlineOnly = false; friendPage = 0; DrawFriends(); });

            BuildFront();        // R1135: the lobby's front (NetworkHudView.Front.cs)
            BuildModeSelect();   // R1135 (NetworkHudView.ModeSelect.cs)
            BuildPlayNote();
            BuildRejoin();
            BuildInviteCard();
            BuildVoiceMenu();
            // R736: 기물 도감 · 전적 (NetworkHudView.Tabs.cs), before Dress so their panels get the glass.
            BuildTabs();
            Bind(root, "settings-open", () => { if (!SettingsWindow.IsOpen) SettingsWindow.Open(); });   // R1135: Esc's window
            Dress();
            SetTab(LobbyTab.Play, true);
            BuildGuide();   // R1022: the lobby's guided tours (NetworkHudView.Guide.cs), over everything else
            WireSounds();   // R738 (NetworkHudView.Sound.cs)
            // The chat (ChatBox, on the runtime) stays shut while the room-number
            // box or the mode screen is open.
            ChatBox.Blocker = chatBlocker = () => IsTyping || Visible(codeModal) || ModeSelectOpen || GuideOpen;
            // Start from a known state instead of trusting the stylesheet defaults,
            // so "is this panel open" is answerable before the first layout pass.
            foreach (var hidden in new[] { friendsPanel, detailsPanel, codeModal, modeSelect, toast, offline, matchPanel, roomTools, testBots })
                Show(hidden, false);
            diagnoseAt = Time.unscaledTime + 1f;
        }

        // What USS cannot express of the look: the warm shades behind the HUD, the tabs' rules and the line icons (R1135:
        // the buttons, the cards and the mode screen are USS alone, .fb and .cp). Only the 2D layer; the stage is LobbyStage's.
        static readonly Color Brass = PieceFigure.Hex(0xE2B866);

        void Dress()
        {
            // 10-17, the lobby castle, option B "ebony lacquer and gold leaf": ebony shades only where
            // text sits, ebony panels with a gold rule over the bright courtyard (was warm dark glass, R83).
            // R1135: thinner again, and none down the right side - the hall's own light is the picture; the cards have fills.
            Color shade = new Color(18 / 255f, 14 / 255f, 11 / 255f), floor = new Color(16 / 255f, 12 / 255f, 9 / 255f);
            const MenuArt.HudBlend dark = MenuArt.HudBlend.Shade;
            var top = MenuArt.Ramp(true, dark, (0f, Alpha(shade, .78f)), (.5f, Alpha(shade, .42f)), (1f, Alpha(shade, 0f)));
            Paint(root.Q("scrim-top"), top);
            Paint(root.Q("ms-scrim"), top);   // R1135: the mode screen lies over the first one, under the top bar
            Paint(root.Q("scrim-bottom"), MenuArt.Ramp(true, dark, (0f, Alpha(floor, 0f)), (.6f, Alpha(floor, .2f)), (1f, Alpha(floor, .46f))));

            // On the tab's box, not the label: a label with children stops measuring its text.
            root.Query<VisualElement>(className: "a-tab-box").ForEach(e => Element("a-tab-rule", e));
            IconText(friendsOpen, MenuMarks.Icon.People);
            IconText(root.Q<Button>("details-open"), MenuMarks.Icon.Info);
            IconText(root.Q<Button>("settings-open"), MenuMarks.Icon.Gear);
            IconText(codeOpen, MenuMarks.Icon.Hash);
            IconText(copyParty, MenuMarks.Icon.Copy);
            IconText(leaveParty, MenuMarks.Icon.Exit);
            // Whatever still carries the slab class (nothing in the lobby since R83).
            ChunkyButtons.Attach(root);
        }

        static Color Alpha(Color c, float a) { c.a = a; return c; }

        static void Paint(VisualElement e, Texture2D texture)
        {
            if (e != null && texture != null) e.style.backgroundImage = new StyleBackground(texture);
        }

        // A line icon before the button's text (Button.text cannot sit beside a
        // child, so the text moves into a label; SetText reaches it).
        static void IconText(Button button, MenuMarks.Icon icon)
        {
            if (button == null) return;
            var mark = new MenuMarks.IconMark(icon);
            mark.AddToClassList("a-icon");
            var label = new Label(button.text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("a-btn-text");
            button.text = "";
            button.Add(mark);
            button.Add(label);
        }

        static void SetText(Button button, string text)
        {
            if (button == null) return;
            var label = button.Q<Label>(className: "a-btn-text") ?? button.Q<Label>(className: "fb-text");
            if (label != null) label.text = text; else button.text = text;
        }

        static VisualElement Slot(VisualElement parent)
        {
            var slot = new VisualElement();
            slot.AddToClassList("slot");
            parent?.Add(slot);
            return slot;
        }

        // ---------- frame loop: shortcuts, fallback clicks, toast, spinner, lineup ----------

        void Update()
        {
            if (root == null) return;
            if (!diagnosed && Time.unscaledTime >= diagnoseAt) { diagnosed = true; LogDiagnostics(); }
            if (toastUntil > 0 && Time.unscaledTime >= toastUntil) { toastUntil = 0; Show(toast, false); }
            if (Time.unscaledTime >= perfAt) { perfAt = Time.unscaledTime + .5f; ShowPerf(); }   // R1100
            if (spinner != null && Visible(spinner) && !ModeSelectOpen)
            {
                spin = (spin + Time.unscaledDeltaTime * 360f) % 360f;
                spinner.style.rotate = new StyleRotate(new Rotate(new Angle(spin, AngleUnit.Degree)));
            }
            // While the chat is open its keys are its own: Enter sends a line, it
            // does not start a game. So are the name screen's (R85: Enter there
            // changes the name) and nothing here moves under a transition.
            bool covered = NameScreen.Showing || SceneTransition.Busy;
            StepGuide(covered);   // R1022
            if (!ChatBox.KeysHeld && !covered) Shortcuts();
            FallbackClick(covered);
        }

        void LateUpdate() => PlaceLineup();

        // R1135: a press that changed the screen is one press, double or not. Its second half, on the same spot, is no press of what has
        // come there: 선택 완료 and 매칭 시작 share a corner, so do 돌아가기 and 다음 도전과제, 구매하기 and 구매 확정.
        const float TurnGuard = .45f, TurnGuardKey = .35f;
        float turnedAt = -9f;
        Vector2 pressedSpot;

        void Turned() => turnedAt = Time.unscaledTime;

        bool SecondHalf(Vector2 spot)
        {
            bool half = Time.unscaledTime - turnedAt < TurnGuard && (spot - pressedSpot).sqrMagnitude < 144f;
            pressedSpot = spot;
            return half;
        }

        bool EnterDown => (LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter)) && Time.unscaledTime - turnedAt >= TurnGuardKey;

        // Keys work whatever happens to the pointer path, which is the point: 매칭 시작 (and the mode screen's own
        // button) is also Enter, the friend list F, the mode screen M.
        void Shortcuts()
        {
            bool enter = EnterDown;
            if (IsTyping)
            {
                if (LegacyKeys.Down(KeyCode.Escape)) { MenuSound.Play(MenuSound.Kind.Close); Close(codeModal); }
                else if (enter) PressCode();
                return;
            }
            // R1022: a guided tour up takes every key (NetworkHudView.Guide.cs).
            if (guideTour != GuideTour.None) { GuideKeys(); return; }
            // Esc closes the settings window, else the topmost lobby window, else
            // opens the settings window (R64). It never calls off matching: the
            // entrance screen's "매칭 취소" is click only.
            if (LegacyKeys.Down(KeyCode.Escape))
            {
                // R738: the key's sounds as a click's would be (the settings window plays its own).
                if (SettingsWindow.IsOpen) SettingsWindow.Back();
                else if (voiceMenuIndex >= 0) { MenuSound.Play(MenuSound.Kind.Close); CloseVoiceMenu(); }
                // R1009: the code window can open over the mode screen ("방 번호로 참가"), so it shuts first.
                else if (Visible(codeModal)) { MenuSound.Play(MenuSound.Kind.Close); Close(codeModal); }
                // R1135: the top bar's cards open over the mode screen too, so they shut before it.
                else if (Visible(friendsPanel)) { MenuSound.Play(MenuSound.Kind.Close); Close(friendsPanel); }
                else if (Visible(partyPanel)) { MenuSound.Play(MenuSound.Kind.Close); Close(partyPanel); }
                else if (Visible(detailsPanel)) { MenuSound.Play(MenuSound.Kind.Close); Close(detailsPanel); }
                else if (ModeSelectOpen) CloseModeSelect(true);   // 돌아가기: back to the lobby
                else if (RecordDetailOpen) { MenuSound.Play(MenuSound.Kind.Close); CloseRecordDetail(); }   // R742: back to the list
                else if (nearOpen) { MenuSound.Play(MenuSound.Kind.Close); CloseNear(); }   // R1135: back to 꾸미기 or 도전과제
                else if (Tab != LobbyTab.Play) { MenuSound.Play(MenuSound.Kind.Tab); SetTab(LobbyTab.Play); }   // R736: back from 기물 도감 · 전적
                else SettingsWindow.Open();
                return;
            }
            if (SettingsWindow.IsOpen) return;
            // R736: the start keys belong to the play tab; a page has its own (R1135), but not under an open card.
            if (Tab != LobbyTab.Play)
            {
                if (!Visible(codeModal) && !Visible(friendsPanel) && !Visible(partyPanel) && !Visible(detailsPanel)) PageKeys();
                return;
            }
            if (Visible(codeModal)) { if (enter) PressCode(); return; }
            // R1135: on the mode screen Enter is its button - 선택 완료, or 방 만들기 - and nothing while a matching goes on. In
            // the lobby it is the row's: 경기 시작, 매칭 시작 (or a member's 연습장에서 파티 합류); while the leader's matching
            // goes on it opens the mode screen, as the card does. Not the second half of a double press (StationGuard).
            if (ModeSelectOpen)
            {
                if (enter && Usable(msDone)) { MenuSound.Play(MenuSound.Kind.Confirm); PressDone(); return; }
            }
            else if (enter && ChattingWith == 0 && Time.unscaledTime >= stationGuardUntil)   // an open 1:1 chat takes Enter (FriendChatWindow)
            {
                if (Usable(start)) { MenuSound.Play(MenuSound.Kind.Confirm); StartGame?.Invoke(); }
                else if (Usable(play)) { MenuSound.Play(MenuSound.Kind.Confirm); PressPlay(); }
                else if (msModel.Busy && Usable(modeCard)) { MenuSound.Play(MenuSound.Kind.Open); OpenModeSelect(); }
            }
            if (LegacyKeys.Down(KeyCode.F))
            {
                if (FriendsOpen) { MenuSound.Play(MenuSound.Kind.Close); Close(friendsPanel); }
                else if (canInvite || FriendChatAvailable) { MenuSound.Play(MenuSound.Kind.Open); OpenFriends(); }
            }
            if (LegacyKeys.Down(KeyCode.M) && !ModeSelectOpen && Usable(modeCard)) { MenuSound.Play(MenuSound.Kind.Open); OpenModeSelect(); }
        }

        // If the panel never receives a real pointer event, drive the buttons from
        // the mouse directly. This is a safety net, not the intended path: it
        // switches itself off the moment a genuine event arrives, and it cannot
        // help with typing, which is what the paste button is for.
        void FallbackClick(bool covered)
        {
            // A click on the name screen or the transition is not the lobby's.
            if (covered) { pressedAt = -1; return; }
            if (pointerSeen || fallbackDead || SettingsWindow.IsOpen) return;
            bool pressed;
            Vector2 screen;
            try { pressed = Input.GetMouseButtonDown(0); screen = Input.mousePosition; }
            catch (InvalidOperationException)
            {
                fallbackDead = true;
                Debug.LogError("[ChessFight] 레거시 입력이 꺼져 있어 대체 클릭 처리도 쓸 수 없습니다. " +
                               "Project Settings > Player > Active Input Handling을 'Input Manager (Old)'로 바꾸고 Unity를 재시작하세요.");
                return;
            }
            // A press is handled a frame late: the genuine pointer event for the same
            // click is dispatched after this Update, and when it comes it must win
            // (pointerSeen, above, then drops the press). Handled at once, the very
            // first click of every session also went through here, and a click on
            // no button (the chat line) could land on a button elsewhere through
            // the plain-point guess below.
            bool due = pressedAt >= 0 && Time.frameCount > pressedAt;
            Vector2 point = pressedPoint;
            if (due) pressedAt = -1;
            if (pressed) { pressedAt = Time.frameCount; pressedPoint = screen; }
            if (due) Fire(point);
        }

        void Fire(Vector2 screen)
        {
            var panel = root.panel;
            if (panel == null) return;
            // Unity's own samples flip Y before converting; try the plain point too
            // rather than betting the whole fallback on the convention.
            var hit = Resolve(panel, new Vector2(screen.x, Screen.height - screen.y)) ?? Resolve(panel, screen);
            if (SecondHalf(screen) || hit == null || !hit.Value.button.enabledInHierarchy) return;
            if (hit.Value.button.ClassListContains(ChunkyButtons.ClassName)) ChunkyButtons.Pulse(hit.Value.button);
            FallbackSound(hit.Value.button);
            hit.Value.action();
        }

        struct Hit { public Button button; public Action action; }

        Hit? Resolve(IPanel panel, Vector2 point)
        {
            for (var element = panel.Pick(point); element != null; element = element.parent)
                if (element is Button button && actions.TryGetValue(button, out var action))
                    return new Hit { button = button, action = action };
            return null;
        }

        // ---------- panels ----------

        void OpenFriends()
        {
            // R862: also to chat with a friend while no invite can go (a full party).
            if (!canInvite && !FriendChatAvailable) return;
            Close(detailsPanel);
            Close(partyPanel);
            Open(friendsPanel);
            FriendsOpened?.Invoke();
        }

        public void CloseFriends() => Close(friendsPanel);

        void Open(VisualElement panel)
        {
            // One side card at a time (party, friends, details share the right edge).
            if (panel == detailsPanel || panel == partyPanel) Close(friendsPanel);
            if (panel != detailsPanel) Close(detailsPanel);
            if (panel != partyPanel) Close(partyPanel);
            Show(panel, true);
            LitTops();
        }
        void Close(VisualElement panel)
        {
            if (panel == null || !Visible(panel)) { Show(panel, false); return; }
            // The number's field lets the keyboard go with its window, or the lobby's keys would stay off.
            if (panel == codeModal && IsTyping) root.Focus();
            Show(panel, false);
            LitTops();
        }

        // The top bar's button whose card is open stays lit.
        void LitTops()
        {
            partyOpen?.EnableInClassList("a-top-on", Visible(partyPanel));
            friendsOpen?.EnableInClassList("a-top-on", Visible(friendsPanel));
            detailsOpen?.EnableInClassList("a-top-on", Visible(detailsPanel));
        }

        // ---------- joining by number (R1135) ----------

        VisualElement codeBox;
        Label codeTitle, codeNote, codeEmpty;
        bool codeRoom;

        void BuildCode()
        {
            codeBox = root.Q<VisualElement>("code-box");
            codeTitle = root.Q<Label>("code-title");
            codeNote = root.Q<Label>("code-note");
            codeEmpty = root.Q<Label>("code-empty");
            if (code == null) return;
            code.RegisterValueChangedCallback(_ => DrawCode());
            code.RegisterCallback<FocusInEvent>(_ => codeBox?.EnableInClassList("code-box-on", true));
            code.RegisterCallback<FocusOutEvent>(_ => codeBox?.EnableInClassList("code-box-on", false));
        }

        // From the party's card a friend's party is what is joined, from the mode screen a room: that button is the gold one,
        // and Enter is it. The field is empty and has the keyboard, so a number can be typed or pasted (Ctrl+V) at once.
        void OpenCode(bool room)
        {
            codeRoom = room;
            if (codeTitle != null) codeTitle.text = room ? Loc.T("방 번호로 참가") : Loc.T("코드로 참가");
            foreach (var button in new[] { joinParty, joinMatch })
            {
                if (button == null) continue;
                bool main = (button == joinMatch) == room;
                button.EnableInClassList("fb-gold", main);
                button.EnableInClassList("fb-wood", !main);
                Show(button.Q(className: "fb-cap"), main);
            }
            if (code != null) code.SetValueWithoutNotify("");
            Open(codeModal);
            Turned();
            DrawCode();
            code?.schedule.Execute(() => { if (Visible(codeModal)) code.Focus(); }).StartingIn(30);
        }

        // The buttons are on once the number reads as one; a number that does not says so under the field.
        void DrawCode()
        {
            bool read = TryReadCode(out _), typed = code != null && !string.IsNullOrWhiteSpace(code.value);
            Enable(joinParty, read && msModel.CanJoinParty);
            Enable(joinMatch, read && msModel.CanJoinMatch);
            Show(codeEmpty, code != null && string.IsNullOrEmpty(code.value));
            if (codeNote == null) return;
            codeNote.text = typed && !read ? Loc.T("번호가 맞는지 확인하세요") : Loc.T("친구의 파티 코드나 방 번호를 넣으세요");
            codeNote.EnableInClassList("modal-note-bad", typed && !read);
        }

        void PressCode()
        {
            var button = codeRoom ? joinMatch : joinParty;
            if (!Usable(button) || !actions.TryGetValue(button, out var action)) return;
            MenuSound.Play(MenuSound.Kind.Confirm);
            action();
        }
        void TogglePanel(VisualElement panel) { if (Visible(panel)) Close(panel); else Open(panel); }

        public void ShowToast(string text, bool error = false)
        {
            if (toast == null || string.IsNullOrEmpty(text)) return;
            toast.text = text;
            toast.EnableInClassList("toast-error", error);
            Show(toast, true);
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        // ---------- lineup nameplates ----------

        // The lobby hands over who stands where; positions follow the camera each frame.
        public void SetLineup(IReadOnlyList<LineupEntry> entries, Camera camera)
        {
            lineupCamera = camera;
            if (lineupLayer == null || Same(entries)) return;
            lineup.Clear();
            lineup.AddRange(entries);
            foreach (var stale in inviteButtons) actions.Remove(stale);
            inviteButtons.Clear();
            plates.Clear();
            plateVoices.Clear();
            plateRings.Clear();
            plateRows.Clear();
            plateFaces.Clear();
            plateNames.Clear();
            plateStems.Clear();
            plateLifts.Clear();
            plateAt.Clear();
            plateStack.Clear();
            CloseVoiceMenu();
            lineupLayer.Clear();
            for (int i = 0; i < lineup.Count; i++)
            {
                var entry = lineup[i];
                var plate = entry.Invite ? InviteSpot() : Nameplate(entry, i);
                plate.style.display = DisplayStyle.None;   // until placed
                lineupLayer.Add(plate);
                plates.Add(plate);
                plateLifts.Add(0f);
                plateAt.Add(Vector3.zero);
                if (entry.Invite) { plateVoices.Add(null); plateRings.Add(null); plateRows.Add(null); plateNames.Add(null); plateStems.Add(null); }
            }
        }

        bool Same(IReadOnlyList<LineupEntry> entries)
        {
            if (entries.Count != lineup.Count) return false;
            for (int i = 0; i < entries.Count; i++)
            {
                var a = entries[i]; var b = lineup[i];
                if (a.Id != b.Id || a.Invite != b.Invite || a.Name != b.Name || a.Tag != b.Tag || a.Leader != b.Leader) return false;
            }
            return true;
        }

        VisualElement Nameplate(LineupEntry entry, int index)
        {
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("plate");
            if (entry.Me) plate.AddToClassList("plate-me");
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("plate-row");
            if (entry.Leader)
            {
                var crown = new VisualElement { pickingMode = PickingMode.Ignore };
                crown.AddToClassList("plate-crown");
                crown.Add(new MenuMarks.CrownMark(Brass, Color.clear, 0f));
                row.Add(crown);
            }
            ChessGlyphs.SpeakerMark voice = null;
            VisualElement ring = null;
            if (!entry.Bot)
            {
                var holder = new VisualElement { pickingMode = PickingMode.Ignore };
                holder.AddToClassList("plate-voice");
                ring = new VisualElement { pickingMode = PickingMode.Ignore };
                ring.AddToClassList("plate-voice-ring");
                holder.Add(ring);
                voice = new ChessGlyphs.SpeakerMark(PlateQuiet, 2.4f);
                voice.AddToClassList("plate-voice-icon");
                holder.Add(voice);
                holder.style.display = DisplayStyle.None;   // until the voice runs
                row.Add(holder);
            }
            var name = new Label(entry.Name) { pickingMode = PickingMode.Ignore, enableRichText = false };
            name.AddToClassList("plate-name");
            row.Add(name);
            // R1135: the ribbon and what is under it; the pole of a raised one stays out of the measure
            var face = Element("plate-face", plate);
            face.style.alignItems = Align.Center;
            face.Add(row);
            plateVoices.Add(voice);
            plateRings.Add(ring);
            plateRows.Add(row);
            plateFaces.Add(face);
            plateNames.Add(name);
            // Another person's plate opens the mute menu; mine and the bots' do nothing.
            if (!entry.Me && !entry.Bot && entry.Id != 0)
            {
                var hit = new Button { focusable = false };
                hit.AddToClassList("plate-hit");
                Action open = () => ToggleVoiceMenu(index);
                hit.clicked += open;
                actions[hit] = open;
                inviteButtons.Add(hit);
                row.Add(hit);
            }
            if (!string.IsNullOrEmpty(entry.Tag)) Text(entry.Tag, "plate-tag", face);
            plateStems.Add(Element("plate-stem", plate));
            return plate;
        }

        VisualElement InviteSpot()
        {
            var spot = new VisualElement { pickingMode = PickingMode.Ignore };
            spot.AddToClassList("invite-spot");
            // 10-17: one pill button "+ 친구 초대" (was a round "+" with a label under it)
            var plus = new Button { text = "", focusable = false };
            plus.AddToClassList("invite-plus");
            var mark = new MenuMarks.IconMark(MenuMarks.Icon.Plus, 3.4f);   // R1135: the font's own is hardly seen
            mark.AddToClassList("invite-plus-mark");
            plus.Add(mark);
            Text(Loc.T("친구 초대"), "invite-plus-text", plus);
            plateFaces.Add(plus);
            Action open = OpenFriends;
            plus.clicked += open;
            actions[plus] = open;
            inviteButtons.Add(plus);
            spot.Add(plus);
            return spot;
        }

        void PlaceLineup()
        {
            if (root?.panel == null || lineupCamera == null) return;
            var page = root.layout;
            if (float.IsNaN(page.width) || page.width <= 0f) return;
            var stage = LobbyStage.Current;
            if (stage != null && stage.Walking)   // R1135: they ran from under their names (the walk to the gate)
            {
                foreach (var plate in plates) plate.style.display = DisplayStyle.None;
                return;
            }
            for (int i = 0; i < plates.Count && i < lineup.Count; i++)
            {
                bool invite = lineup[i].Invite;
                Vector3 world = invite ? LobbyStage.InviteAnchor(i) : LobbyStage.Anchor(i);
                // Both the camera and the menus fill the window, so a share of one is the same share of the other (R1135: also in
                // a picture taken at another size than the window's).
                Vector3 view = lineupCamera.WorldToViewportPoint(world);
                // (an invite's pill lies over its point, a name ends at it)
                plateAt[i] = new Vector3(view.x * page.width, (1f - view.y) * page.height + (invite ? 18f : 0f), view.z);
            }
            SettlePlates();   // R1135: two that would touch take two lines
            for (int i = 0; i < plates.Count && i < lineup.Count; i++)
            {
                bool invite = lineup[i].Invite, front = plateAt[i].z > 0f;
                plates[i].style.display = front ? DisplayStyle.Flex : DisplayStyle.None;
                if (!front) continue;
                // Fixed widths from the USS, so centring needs no layout pass. R790: the invite spot is 220 px so a
                // longer translation ("+ Позвать друзей") widens the pill instead of spilling past its border.
                plates[i].style.left = plateAt[i].x - (invite ? 110f : PlateWide * .5f);
                plates[i].style.top = plateAt[i].y - (invite ? 36f + plateLifts[i] : PlateTall);
                if (plateStems[i] != null) plateStems[i].style.height = Mathf.Max(0f, plateLifts[i]);
            }
            for (int i = 0; i < plateVoices.Count && i < lineup.Count; i++) DrawVoice(i);
            PlaceVoiceMenu();
        }

        // ---------- voice on the nameplates (R131) ----------

        static readonly Color PlateQuiet = new Color(239 / 255f, 228 / 255f, 204 / 255f, .5f);

        void DrawVoice(int i)
        {
            var mark = plateVoices[i];
            if (mark == null) return;
            var holder = mark.parent;
            bool running = VoiceBoard.Running;
            holder.style.display = running ? DisplayStyle.Flex : DisplayStyle.None;
            var name = plateNames[i];
            if (!running) { name.style.color = StyleKeyword.Null; return; }
            var entry = lineup[i];
            bool muted = !entry.Me && VoiceBoard.IsMuted(entry.Id);
            var channel = VoiceChannel.Party;
            bool talking = !muted && VoiceBoard.IsTalking(entry.Id, out channel);
            var color = talking ? VoiceBoard.ColorOf(channel) : muted ? VoiceBoard.MutedColor : PlateQuiet;
            mark.Set(muted ? ChessGlyphs.SpeakerMark.Look.Muted : talking ? ChessGlyphs.SpeakerMark.Look.Talking : ChessGlyphs.SpeakerMark.Look.Quiet, color);
            // A ring that keeps spreading from the loudspeaker while they talk, and the name in their colour.
            var ring = plateRings[i];
            float t = Time.unscaledTime / 1.1f % 1f;
            ring.style.display = talking ? DisplayStyle.Flex : DisplayStyle.None;
            if (talking)
            {
                ring.style.scale = new Scale(Vector3.one * Mathf.Lerp(.7f, 1.7f, t));
                ring.style.opacity = .9f * (1f - t);
                ring.style.borderTopColor = ring.style.borderBottomColor = ring.style.borderLeftColor = ring.style.borderRightColor = color;
            }
            name.style.color = talking ? Color.Lerp(color, Color.white, .35f) : muted ? Color.Lerp(VoiceBoard.MutedColor, Color.white, .35f) : (StyleColor)StyleKeyword.Null;
        }

        void BuildVoiceMenu()
        {
            voiceMenu = new VisualElement { pickingMode = PickingMode.Position };
            voiceMenu.AddToClassList("plate-menu");
            voiceMenuName = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            voiceMenuName.AddToClassList("plate-menu-name");
            voiceMenu.Add(voiceMenuName);
            voiceMenuButton = new Button { focusable = false };
            voiceMenuButton.AddToClassList("plate-menu-btn");
            voiceMenuIcon = new ChessGlyphs.SpeakerMark(PieceFigure.Hex(0xEFE4CC), 2.4f);
            voiceMenuIcon.AddToClassList("plate-menu-icon");
            voiceMenuButton.Add(voiceMenuIcon);
            voiceMenuText = new Label(Loc.T("음소거")) { pickingMode = PickingMode.Ignore };
            voiceMenuText.AddToClassList("plate-menu-text");
            voiceMenuButton.Add(voiceMenuText);
            Action toggle = () =>
            {
                if (voiceMenuIndex >= 0 && voiceMenuIndex < lineup.Count) VoiceBoard.ToggleMuted(lineup[voiceMenuIndex].Id);
                CloseVoiceMenu();
            };
            voiceMenuButton.clicked += toggle;
            actions[voiceMenuButton] = toggle;
            voiceMenu.Add(voiceMenuButton);
            root.Add(voiceMenu);
            Show(voiceMenu, false);
        }

        void ToggleVoiceMenu(int index)
        {
            if (voiceMenu == null || index < 0 || index >= lineup.Count) return;
            if (voiceMenuIndex == index) { CloseVoiceMenu(); return; }
            voiceMenuIndex = index;
            var entry = lineup[index];
            bool muted = VoiceBoard.IsMuted(entry.Id);
            voiceMenuName.text = entry.Name;
            voiceMenuText.text = muted ? Loc.T("음소거 풀기") : Loc.T("음소거");
            voiceMenuButton.EnableInClassList("plate-menu-btn-on", muted);
            voiceMenuIcon.Set(muted ? ChessGlyphs.SpeakerMark.Look.Quiet : ChessGlyphs.SpeakerMark.Look.Muted,
                              muted ? PieceFigure.Hex(0x1A1410) : PieceFigure.Hex(0xEFE4CC));
            Show(voiceMenu, true);
            voiceMenu.BringToFront();
            PlaceVoiceMenu();
        }

        void CloseVoiceMenu()
        {
            voiceMenuIndex = -1;
            Show(voiceMenu, false);
        }

        // Centred just above the plate it belongs to, which moves with the camera: clear of my own plate
        // in the middle and of the game-mode list on the right.
        void PlaceVoiceMenu()
        {
            if (voiceMenu == null || voiceMenuIndex < 0) return;
            if (voiceMenuIndex >= plateRows.Count || plateRows[voiceMenuIndex] == null || !VoiceBoard.Running) { CloseVoiceMenu(); return; }
            var box = plateRows[voiceMenuIndex].worldBound;
            if (box.width <= 0) return;
            var top = root.WorldToLocal(new Vector2(box.center.x, box.yMin));
            float width = voiceMenu.layout.width > 0 ? voiceMenu.layout.width : 130f;
            float height = voiceMenu.layout.height > 0 ? voiceMenu.layout.height : 66f;
            voiceMenu.style.left = top.x - width * .5f;
            voiceMenu.style.top = Mathf.Max(70f, top.y - height - 6f);
        }

        // ---------- around the mode card and its buttons ----------

        // R533: a line under 매칭 시작 saying why it is off (hidden while it is on; NetworkHudView.Station.cs WhyNotStart).
        Label playNote;
        void BuildPlayNote()
        {
            if (bottomRight == null) return;
            playNote = new Label { name = "play-note", pickingMode = PickingMode.Ignore };
            playNote.AddToClassList("play-note");
            playNote.style.display = DisplayStyle.None;
            bottomRight.Add(playNote);
        }

        // R538 (user 11-10: "나간 사람만 돌아올 수 있어야"): over the mode card while the match this player left is
        // still running - the one way back into it. Hidden when there is no such match.
        Button rejoin;
        Label rejoinSub;
        void BuildRejoin()
        {
            if (bottomRight == null) return;
            rejoin = new Button { name = "rejoin", text = "", focusable = false };
            rejoin.AddToClassList("rejoin-btn");
            var title = new Label(Loc.T("진행 중인 경기로 돌아가기")) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("rejoin-title");
            rejoinSub = new Label { pickingMode = PickingMode.Ignore };
            rejoinSub.AddToClassList("rejoin-sub");
            rejoin.Add(title);
            rejoin.Add(rejoinSub);
            rejoin.clicked += () => Rejoin?.Invoke();
            rejoin.style.display = DisplayStyle.None;
            bottomRight.Insert(0, rejoin);
        }

        // R529: the invite card, top centre over the lobby (built hidden; SetInvite shows it).
        void BuildInviteCard()
        {
            inviteCard = Element("cp invite-card", null, PickingMode.Position);
            inviteCard.name = "invite-card";
            var words = Element("invite-words", inviteCard);
            Text(Loc.T("파티 초대"), "invite-cap", words);
            inviteText = Text("", "invite-text", words);
            inviteText.enableRichText = false;
            inviteText.parseEscapeSequences = false;
            Pressable(Loc.T("수락"), "fb fb-gold invite-btn invite-accept", inviteCard, () => { if (inviteLobby != 0) AcceptInvite?.Invoke(inviteLobby); });
            // R738: its sound (NetworkHudView.Sound.cs)
            Pressable(Loc.T("거절"), "fb fb-wood invite-btn invite-decline", inviteCard, () => { if (inviteLobby != 0) DeclineInvite?.Invoke(inviteLobby); });
            // In the top centre's column (notices and the toast), above them; the root if the layout has none.
            var top = root.Q<VisualElement>(className: "top-center");
            if (top != null) top.Insert(0, inviteCard); else root.Add(inviteCard);
            Show(inviteCard, false);
        }

        // R529: the newest invite (lobby 0: none). `more`: how many older ones wait behind it.
        public void SetInvite(string from, ulong lobby, int more = 0)
        {
            if (inviteCard == null) return;
            // R1020: a new invite on the card (also one waiting when the lobby opens) rings once; the same one again is quiet
            if (lobby != 0 && lobby != inviteLobby) MenuSound.Play(MenuSound.Kind.Invite);
            inviteLobby = lobby;
            Show(inviteCard, lobby != 0);
            if (lobby == 0 || inviteText == null) return;
            inviteText.text = Loc.F("{0} 님이 파티에 초대했어요", from) + (more > 0 ? "  " + Loc.F("(초대 {0}개 더)", more) : "");
        }

        // UI Toolkit breaks Korean between any two syllables, even mid-word, so
        // break the card text at spaces here instead. Widths are estimated: a
        // Hangul syllable counts two units, anything else one.
        static string WrapWords(string text, int units)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var wrapped = new System.Text.StringBuilder();
            int line = 0;
            foreach (string word in text.Split(' '))
            {
                int width = 0;
                foreach (char c in word) width += c >= 'ᄀ' ? 2 : 1;
                if (line > 0 && line + 1 + width > units) { wrapped.Append('\n'); line = 0; }
                else if (line > 0) { wrapped.Append(' '); line++; }
                wrapped.Append(word);
                line += width;
            }
            return wrapped.ToString();
        }

        // ---------- connection info (R999) ----------

        string drawnDetails;

        // The details text ("Steam: 연결됨\n입력: 키보드\n버전 12 ...") as rows: what comes before the first colon on
        // the left in grey, the rest on the right; a line without a colon (the connection's own sentence, the
        // version, the developer keys) runs across the card.
        void DrawDetails(string text)
        {
            var rows = root?.Q<VisualElement>("details-rows");
            if (rows == null || text == drawnDetails) return;
            drawnDetails = text;
            rows.Clear();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line == "") continue;
                int colon = line.IndexOf(": ", StringComparison.Ordinal);
                if (colon < 0) colon = line.IndexOf('：');
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("details-row");
                if (colon > 0)
                {
                    row.Add(DetailsText(line.Substring(0, colon), "details-key"));
                    row.Add(DetailsText(line.Substring(colon + 1).Trim(), "details-value"));
                }
                else
                {
                    var whole = DetailsText(line, "details-value");
                    whole.style.unityTextAlign = TextAnchor.MiddleLeft;
                    row.Add(whole);
                }
                rows.Add(row);
            }
        }

        static Label DetailsText(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            return label;
        }

        // ---------- friends ----------

        // The bootstrap pushes a fresh snapshot while the panel is open. Party
        // members are marked instead of offered an invite.
        public void SetFriends(List<FriendInfo> snapshot, IEnumerable<ulong> party)
        {
            friends.Clear();
            if (snapshot != null) friends.AddRange(snapshot);
            partyIds.Clear();
            if (party != null) foreach (ulong id in party) partyIds.Add(id);
            DrawFriends();
        }

        void DrawFriends()
        {
            if (friendsList == null) return;
            // Dynamic buttons must leave the fallback router's map with their rows.
            foreach (var stale in friendButtons) actions.Remove(stale);
            friendButtons.Clear();
            friendsList.Clear();

            var shown = new List<FriendInfo>();
            int online = 0;
            foreach (var friend in friends)
            {
                if (friend.Presence != FriendPresence.Offline) online++;
                if (!onlineOnly || friend.Presence != FriendPresence.Offline) shown.Add(friend);
            }

            // R999 ("UI가 겹쳐 보여"): the card ends over the mode and size plates, so a page holds what fits in
            // the list's height (rows and the group headings among them), not a fixed seven.
            var starts = PageStarts(shown);
            int pages = starts.Count;
            friendPage = Mathf.Clamp(friendPage, 0, pages - 1);
            Lit(friendsOnline, onlineOnly);
            Lit(friendsAll, !onlineOnly);
            if (friendsPage != null) friendsPage.text = $"{friendPage + 1} / {pages}";
            // R999: the pager only when there is somewhere to turn to.
            var pager = root?.Q<VisualElement>("friends-pager");
            if (pager != null) pager.style.display = pages > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            if (friendsInfo != null) friendsInfo.text = friends.Count == 0 ? "" : Loc.F("{0} / {1} 온라인", online, friends.Count);

            if (shown.Count == 0)
            {
                var empty = new Label(friends.Count == 0 ? Loc.T("친구 목록을 불러오는 중입니다.")
                                    : onlineOnly ? Loc.T("접속 중인 친구가 없습니다.") : Loc.T("친구가 없습니다."));
                empty.AddToClassList("friend-empty");
                friendsList.Add(empty);
                return;
            }
            int first = starts[friendPage];
            int end = friendPage + 1 < starts.Count ? starts[friendPage + 1] : shown.Count;
            for (int i = first; i < end; i++)
            {
                // A heading wherever the presence group changes (the list is sorted by it).
                if (i == first || shown[i].Presence != shown[i - 1].Presence)
                    friendsList.Add(GroupHeading(shown[i].Presence, Count(shown, shown[i].Presence)));
                friendsList.Add(FriendRow(shown[i]));
            }
        }

        // Heights in the USS: .friend-row, .friend-group with its margins.
        const float FriendRowHeight = 52f, FriendHeadingHeight = 32f;

        // Where each page begins: rows go on while they fit the list's height, a heading taking room wherever the
        // presence changes or a page starts. Before the first layout, as many as the old seven rows' room.
        List<int> PageStarts(List<FriendInfo> shown)
        {
            float room = friendsList != null ? friendsList.layout.height : float.NaN;
            if (float.IsNaN(room) || room < FriendRowHeight + FriendHeadingHeight)
                room = FriendsPerPage * FriendRowHeight + FriendHeadingHeight;
            var starts = new List<int> { 0 };
            float used = 0f;
            for (int i = 0; i < shown.Count; i++)
            {
                int start = starts[starts.Count - 1];
                bool heading = i == start || shown[i].Presence != shown[i - 1].Presence;
                float need = FriendRowHeight + (heading ? FriendHeadingHeight : 0f);
                if (i > start && used + need > room) { starts.Add(i); used = FriendRowHeight + FriendHeadingHeight; }
                else used += need;
            }
            return starts;
        }

        // ---------- the side cards over the bottom-right column (R999) ----------

        // How far up from the screen's bottom the side cards and the friend 1:1 chat end: over the bottom-right
        // column (R1135: the mode card and its buttons), with a gap; over the mode screen's foot while that is open. In
        // panel units.
        public float SideCardsBottom { get; private set; } = 220f;
        float drawnListHeight = -1f;

        void WatchSideCards()
        {
            var column = root.Q<VisualElement>(className: "bottom-right");
            column?.RegisterCallback<GeometryChangedEvent>(_ => FitSideCards(column));
            root.RegisterCallback<GeometryChangedEvent>(_ => FitSideCards(column));
            // The list's height decides the pages: draw again once it settles or changes.
            friendsList?.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float h = e.newRect.height;
                if (float.IsNaN(h) || Mathf.Abs(h - drawnListHeight) < 1f) return;
                drawnListHeight = h;
                if (FriendsOpen) DrawFriends();
            });
        }

        void FitSideCards(VisualElement column)
        {
            if (column == null || root == null) return;
            if (ModeSelectOpen)
            {
                SideCardsBottom = 84f;
                if (friendsPanel != null) friendsPanel.style.bottom = SideCardsBottom;
                return;
            }
            float top = column.worldBound.yMin, bottom = root.worldBound.yMax;
            if (float.IsNaN(top) || float.IsNaN(bottom)) return;
            // An empty column (every plate hidden) has no height: keep the card off the screen's edge.
            SideCardsBottom = Mathf.Max(28f, bottom - top + 10f);
            if (friendsPanel != null) friendsPanel.style.bottom = SideCardsBottom;
        }

        static int Count(List<FriendInfo> list, FriendPresence presence)
        {
            int n = 0;
            foreach (var f in list) if (f.Presence == presence) n++;
            return n;
        }

        static string Describe(FriendPresence presence) =>
            presence == FriendPresence.InGame ? Loc.T("이 게임 중") : presence == FriendPresence.Online ? Loc.T("온라인")
          : presence == FriendPresence.Away ? Loc.T("자리 비움") : Loc.T("오프라인");

        static VisualElement GroupHeading(FriendPresence presence, int count)
        {
            var row = new VisualElement();
            row.AddToClassList("friend-group");
            var label = new Label(Describe(presence));
            label.AddToClassList("friend-group-label");
            var number = new Label(count.ToString());
            number.AddToClassList("friend-group-count");
            row.Add(label); row.Add(number);
            return row;
        }

        VisualElement FriendRow(FriendInfo friend)
        {
            var row = new VisualElement();
            row.AddToClassList("friend-row");
            row.EnableInClassList("friend-row-off", friend.Presence == FriendPresence.Offline);

            var avatar = new VisualElement();
            avatar.AddToClassList("avatar");
            avatar.style.backgroundColor = AvatarColor(friend.Id, friend.Presence);
            var letter = new Label(FirstLetter(friend.Name));
            letter.AddToClassList("avatar-letter");
            avatar.Add(letter);
            avatar.Add(PresenceDot(friend.Presence));
            row.Add(avatar);

            var text = new VisualElement();
            text.AddToClassList("friend-text");
            var name = new Label(friend.Name) { enableRichText = false, parseEscapeSequences = false };
            name.AddToClassList("friend-name");
            KeepIn(name, () => text.contentRect.width, 15f, 12f);
            var state = new Label(!string.IsNullOrEmpty(friend.Detail) ? friend.Detail
                                : friend.Presence == FriendPresence.Offline ? Loc.T("오프라인")
                                : friend.Presence == FriendPresence.Away ? Loc.T("자리 비움") : Loc.T("Steam 온라인"));
            state.AddToClassList("friend-state");
            state.EnableInClassList("friend-state-ingame", friend.Presence == FriendPresence.InGame);
            text.Add(name); text.Add(state);
            row.Add(text);

            AddTalkButton(row, friend.Id);   // R862: 1:1 chat (NetworkHudView.FriendChat.cs)
            if (partyIds.Contains(friend.Id))
            {
                var member = new Label(Loc.T("내 파티"));
                member.AddToClassList("friend-member");
                row.Add(member);
                return row;
            }
            ulong id = friend.Id;
            var button = Pressable(Loc.T("초대"), "fb fb-wood fb-sm friend-btn friend-invite", row, () => InviteFriend?.Invoke(id));
            button.SetEnabled(canInvite);
            friendButtons.Add(button);
            return row;
        }

        // R999: a muted tone per friend (was a bright pastel), grey when they cannot join right now;
        // FriendChatWindow uses the same tone for its head.
        public static Color AvatarColor(ulong id, FriendPresence presence)
        {
            if (presence == FriendPresence.Offline) return new Color(.30f, .30f, .32f);
            float hue = (id * 2654435761UL % 360UL) / 360f;
            return Color.HSVToRGB(hue, .32f, .48f);
        }

        // The presence dot on an avatar's corner: green in this game, blue online, amber away, grey offline.
        public static VisualElement PresenceDot(FriendPresence presence)
        {
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.AddToClassList("avatar-dot");
            dot.AddToClassList(presence == FriendPresence.InGame ? "dot-ingame" : presence == FriendPresence.Online ? "dot-online"
                             : presence == FriendPresence.Away ? "dot-away" : "dot-off");
            return dot;
        }

        // ---------- render ----------

        public void Render(in HudModel model)
        {
            if (root == null) return;

            // R736: waiting in a room, or a match found, is the play tab's: the other tabs give way and shut. R1135: not while
            // random matching runs - the pages are something to do meanwhile; its time stands under 로비 (its card cancels it).
            bool looking = model.Busy && model.Matching && !model.ShowMatch;
            bool tabsShut = !looking && (model.Busy || model.ShowMatch);
            Show(tabClock, looking && Tab != LobbyTab.Play);
            if (tabClock != null) tabClock.text = model.MatchTimer;
            if (tabsShut && Tab != LobbyTab.Play) SetTab(LobbyTab.Play);
            foreach (var pair in tabButtons)
            {
                if (pair.Key == LobbyTab.Play) continue;
                Enable(pair.Value, !tabsShut);
                pair.Value.parent?.EnableInClassList("a-tab-shut", tabsShut);
            }
            Enable(purse, !tabsShut);   // my crowns: 꾸미기 too

            if (status != null) status.text = model.Status;
            if (details != null) details.text = model.Details;
            DrawDetails(model.Details);   // R999: as label / value rows
            if (profile != null) profile.text = string.IsNullOrEmpty(model.PlayerName) ? "—" : model.PlayerName;
            if (version != null) version.text = model.Version;
            SetText(friendsOpen, FriendsButtonText(model.Online, model.FriendsOnline));   // R862: with the unread friend lines

            Show(offline, !model.Online && Tab == LobbyTab.Play && !ModeSelectOpen);   // R1135: over the hall; on a page it would lie on its buttons
            if (offlineText != null && !string.IsNullOrEmpty(model.Status) && !model.Online) offlineText.text = model.Status;
            Enable(retry, model.CanRetry);

            if (partyCount != null) partyCount.text = $"{model.PartySize}/6";   // R999: plain, beside the title
            SetText(partyOpen, Loc.T("파티") + $" <color=#E9C46A><b>{model.PartySize}</b></color>/6");
            if (partyCode != null) partyCode.text = model.PartyCode;
            if (bots != null) bots.text = model.Bots;
            if (botsNote != null) { botsNote.text = model.BotsNote; Show(botsNote, !string.IsNullOrEmpty(model.BotsNote)); }
            Enable(copyParty, model.CanCopyParty);
            Enable(botsMore, model.CanAddBot); Enable(botsLess, model.CanRemoveBot);
            Enable(leaveParty, model.CanLeaveParty);

            RenderModeSelect(model);
            Show(bottomRight, !ModeSelectOpen);
            RenderStation(model);   // R1135: the mode card and the buttons under it
            RenderFront(model);     // R1135: its picture, my crowns, the challenge at the bottom left

            Show(matchPanel, model.ShowMatch);
            // The matchmaking panel takes the space above the lineup, as in the video.
            Show(lineupLayer, !model.ShowMatch);
            if (model.ShowMatch)
            {
                if (matchKicker != null) matchKicker.text = model.MatchKicker;
                if (matchTitle != null) matchTitle.text = model.MatchTitle;
                if (matchTimer != null) matchTimer.text = model.MatchTimer;
                if (matchNote != null) matchNote.text = model.MatchNote;
                Fill(ourSlots, model.OursFilled, model.OurTeam);
                Fill(theirSlots, model.TheirsFilled, 1 - model.OurTeam);
                // R962: a room has as many seats a side as its size - the others are not drawn.
                int seats = model.RoomSeats > 0 ? model.RoomSeats : TeamReservations.TeamSize * 2;
                for (int i = 0; i < ourSlots.Count; i++) { Show(ourSlots[i], i < seats / 2); Show(theirSlots[i], i < seats / 2); }
                if (matchCount != null) matchCount.text = (model.OursFilled + model.TheirsFilled) + " / " + seats;
                if (matchNote != null) Show(matchNote, !string.IsNullOrEmpty(model.MatchNote));
            }
            Show(roomTools, model.ShowRoomTools);
            if (roomCode != null) roomCode.text = model.RoomCode;
            Enable(fillRoom, model.CanFillRoom); Enable(clearRoomBots, model.CanClearRoomBots);
            bool sword = GameModes.Sword(model.ModeKey);   // JY-sword-rework: any version of Sword Fight
            Show(testBots, model.ShowTestBots);
            matchPanel?.EnableInClassList("dummy-room", model.ShowTestBots);
            if (allyDummies != null) allyDummies.text = model.AllyDummies.ToString();
            if (enemyDummies != null) enemyDummies.text = model.EnemyDummies.ToString();
            if (testHint != null) testHint.text = model.TestHint;
            Enable(allyMore, model.CanAddAlly); Enable(allyLess, model.CanRemoveAlly);
            Enable(enemyMore, model.CanAddEnemy); Enable(enemyLess, model.CanRemoveEnemy);
            if (partyBotsTitle != null) partyBotsTitle.text = sword ? Loc.T("파티 더미 (아군)") : Loc.T("AI 봇");
            if (clearRoomBots != null) clearRoomBots.text = sword ? Loc.T("추가 더미 비우기") : Loc.T("봇 비우기");
            SetText(start, model.ShowTestBots ? Loc.T("테스트 시작") : Loc.T("경기 시작"));

            Enable(codeOpen, model.CanJoinParty || model.CanJoinMatch);
            if (Visible(codeModal)) DrawCode();

            // Inviting needs a joinable party, which searching turns off.
            if (canInvite != model.CanInvite) { canInvite = model.CanInvite; if (FriendsOpen) DrawFriends(); }
            Enable(friendsOpen, model.Online);
            if (!model.CanInvite && !FriendChatAvailable) Close(friendsPanel);   // R862: a full party still chats from it
            if (!model.CanJoinParty && !model.CanJoinMatch) Close(codeModal);
        }

        static void Fill(List<VisualElement> slots, int filled, int team)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].EnableInClassList("slot-blue", i < filled && team == 0);
                slots[i].EnableInClassList("slot-orange", i < filled && team == 1);
            }
        }

        void LogDiagnostics()
        {
            string backend = "";
#if ENABLE_LEGACY_INPUT_MANAGER
            backend += "LEGACY ";
#endif
#if ENABLE_INPUT_SYSTEM
            backend += "INPUTSYSTEM ";
#endif
            Debug.Log($"[ChessFight] HUD 진단 | 입력 백엔드: {(backend.Length == 0 ? "없음" : backend.Trim())} | " +
                      $"패널: {(root.panel == null ? "없음" : "있음")} | root: {root.worldBound.size} | " +
                      $"버튼 {actions.Count}개 | 실제 포인터 이벤트: {(pointerSeen ? "수신됨" : "아직 없음 → 대체 클릭 사용")}");
        }

        // R737: the short number as shown ("42 6890 6151"), with dashes or spaces, or an old whole lobby ID.
        bool TryReadCode(out ulong id) => LobbyCode.TryRead(code != null ? code.value : "", out id);

        Button Bind(VisualElement parent, string name, Action action)
        {
            var button = parent.Q<Button>(name);
            if (button == null) { Debug.LogError("[ChessFight] HUD 버튼 없음: " + name); return null; }
            button.focusable = false;   // Buttons must never steal keyboard focus from the shortcuts.
            button.clicked += action;
            actions[button] = action;
            return button;
        }

        // What Show last set, or the stylesheet's default before that. Reading the
        // inline value first means a panel opened this frame already counts as open.
        static bool Visible(VisualElement element)
        {
            if (element == null) return false;
            var inline = element.style.display;
            return inline.keyword == StyleKeyword.Undefined ? inline.value != DisplayStyle.None
                                                            : element.resolvedStyle.display != DisplayStyle.None;
        }
        static bool Usable(VisualElement element) => Visible(element) && element.enabledInHierarchy;
        static void Enable(VisualElement element, bool value) { if (element != null) element.SetEnabled(value); }
        static void Show(VisualElement element, bool value)
        { if (element != null) element.style.display = value ? DisplayStyle.Flex : DisplayStyle.None; }

        // R1100: while the lobby is up its top bar shows the FPS (ShowPerf) and the performance line stays off.
        void OnEnable() => PerfLine.LobbyBar = true;
        void OnDisable() => PerfLine.LobbyBar = false;

        // R1100: my FPS after my name, while settings → 정보 표시 → FPS 표시 is on (ScreenOverlay counts the frames).
        void ShowPerf()
        {
            bool on = GameSettings.ShowFps;
            Show(perfRule, on);
            Show(perfChip, on);
            if (!on) return;
            if (perfKey != null) perfKey.text = "FPS";
            if (perfFps != null) perfFps.text = PerfReadout.Fps(PerfLine.Fps);
        }

        void OnDestroy()
        {
            if (ChatBox.Blocker == chatBlocker) ChatBox.Blocker = null;
            if (SettingsWindow.LobbyGuideReplay != null && SettingsWindow.LobbyGuideReplay.Target == (object)this) SettingsWindow.LobbyGuideReplay = null;
            ReleaseModeSelect();   // R1009: the blurred lobby's texture
            MatchRecords.Changed -= OnRecordsChanged;
            Rankings.Changed -= OnRankingsChanged;
            if (ownedPanel != null) Destroy(ownedPanel);
        }
    }
}
