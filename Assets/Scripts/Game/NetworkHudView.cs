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

        // The party's mode. Only an idle party leader may change it (R1009: on the mode screen "게임 시작" opens).
        public string ModeKey;
        public bool CanChangeMode;
        // R1009: this player leads the party (or has none yet): a member's "게임 시작" is off, "파티장이 고르는 중".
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

        // Idle: the start button. Busy: the matching card in its place.
        public bool Busy, CanPlay, CanCancel, ShowStart, CanStart;
        // R533: why "게임 시작" is off for a while (a deserter's matchmaking stop, with the time left); "" for nothing.
        public string PlayNote;
        // R538: the match this player left is still running and takes them back: the line under "경기로 돌아가기"
        // (its mode); "" for no such match, and the button is not there.
        public string RejoinNote;
        public string BusyTitle, BusySub;
        // R1009: a random match looked for or waited for by this player's party (SteamSession.YardMatching: not a room
        // of its own, not started) - the leader's mode screen stays open over it, its 연습장 card still a way in.
        public bool Matching;
        // The practice yard may be gone to now (LobbyBootstrap.YardOffered): the mode screen's 연습장 card, and a member's
        // lobby button while its party is in the yard without it (R1009; the matching card has no yard row since then).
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
        // To the practice yard, matching or not: the mode screen's 연습장 card, a member's 연습장에서 파티 합류 (R870, R1009).
        public event Action BrowseYard;
        public event Action AddBot, RemoveBot, FillRoom, ClearRoomBots, RetrySteam;
        public event Action AddAllyDummy, RemoveAllyDummy, AddEnemyDummy, RemoveEnemyDummy;
        public event Action FriendsOpened, RefreshFriends, SteamOverlayInvite;
        // My name top right was pressed: change it (R85, NameChange).
        public event Action Rename;
        public event Action<ulong> JoinParty, JoinMatch, InviteFriend;
        // R529: the party invite card's buttons (the party the invite is for).
        public event Action<ulong> AcceptInvite, DeclineInvite;
        // R1009: a mode card and a size on the mode screen (NetworkHudView.ModeSelect.cs).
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
        Button partyOpen, friendsOpen, profileOpen, retry, play, cancel, start, codeOpen, leaveParty, copyParty;
        Button botsLess, botsMore, fillRoom, clearRoomBots, joinParty, joinMatch;
        // R1009: the matching card itself, under its row - the leader's way back to the mode screen while matching.
        Button busyOpen;
        Label partyCount, partyCode, bots, botsNote, busyTitle, busySub;
        // R1009: "게임 시작"'s words (a member's "파티장이 고르는 중") and the column it stands in.
        Label playLabel;
        VisualElement bottomRight;
        VisualElement offline, busy, spinner, roomTools;
        VisualElement matchPanel, slotsOurs, slotsTheirs;
        Label matchKicker, matchTitle, matchTimer, matchNote, matchCount, roomCode;
        VisualElement matchLive;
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
        // size row (R962) gave way to one "게임 시작" and the mode screen it opens, NetworkHudView.ModeSelect.cs.)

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
                return (focused != null && (focused == code || code.Contains(focused))) || LobbyChatTyping;   // R1129: the lobby's 파티 채팅
            }
        }
        public bool FriendsOpen => Visible(friendsPanel) || (lbOn && SideIs(LbSide.Social));   // R1129: 친구와 파티 (NetworkHudView.Panels.cs)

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

            status = root.Q<Label>("status"); details = root.Q<Label>("details");
            profile = root.Q<Label>("profile"); version = root.Q<Label>("version");
            perfRule = root.Q<VisualElement>("perf-rule"); perfChip = root.Q<VisualElement>("perf-chip");
            perfKey = root.Q<Label>("perf-key"); perfFps = root.Q<Label>("perf-fps");
            ShowPerf();
            toast = root.Q<Label>("toast"); offline = root.Q<VisualElement>("offline");
            offlineText = root.Q<Label>("offline-text");
            partyCount = root.Q<Label>("party-count"); partyCode = root.Q<Label>("party-code");
            bots = root.Q<Label>("bots"); botsNote = root.Q<Label>("bots-note");
            busy = root.Q<VisualElement>("busy");
            busyTitle = root.Q<Label>("busy-title"); busySub = root.Q<Label>("busy-sub");
            spinner = root.Q<VisualElement>("spinner");
            matchPanel = root.Q<VisualElement>("match-panel");
            matchKicker = root.Q<Label>("match-kicker"); matchTitle = root.Q<Label>("match-title");
            matchTimer = root.Q<Label>("match-timer"); matchNote = root.Q<Label>("match-note");
            matchCount = root.Q<Label>("match-count"); matchLive = root.Q<VisualElement>("match-live");
            roomTools = root.Q<VisualElement>("room-tools"); roomCode = root.Q<Label>("room-code");
            testBots = root.Q<VisualElement>("test-bots");
            allyDummies = root.Q<Label>("ally-dummies"); enemyDummies = root.Q<Label>("enemy-dummies");
            testHint = root.Q<Label>("test-hint"); partyBotsTitle = root.Q<Label>("party-bots-title");
            slotsOurs = root.Q<VisualElement>("slots-ours"); slotsTheirs = root.Q<VisualElement>("slots-theirs");
            code = root.Q<TextField>("code");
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

            // R1009: "게임 시작" opens the mode screen; what stands over and under it (the way back into a left match,
            // the stop note) goes round it.
            play = Bind(root, "play", PressPlay);
            playLabel = play?.Q<Label>(className: "a-cta-text");
            start = Bind(root, "start", () => StartGame?.Invoke());
            cancel = Bind(root, "cancel", () => Cancel?.Invoke());
            // R1009 (the user 12-05: "매칭 중에도 로비랑 매칭 창을 들어 갈 수 있게 해 지금은 매칭 중 로비로 나가면 다시 게임 선택
            // 모드로 못가니까 갈 수 있게 해"): a click on the matching card (anywhere but 매칭 취소) opens the mode screen again.
            busyOpen = Bind(root, "busy-open", OpenModeSelect);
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
            Bind(root, "details-open", () => TogglePanel(detailsPanel));
            Bind(root, "details-close", () => Close(detailsPanel));
            codeOpen = Bind(root, "code-open", () => Open(codeModal));
            Bind(root, "code-close", () => Close(codeModal));

            joinParty = Bind(root, "join-party", () => { if (TryReadCode(out ulong id)) { Close(codeModal); JoinParty?.Invoke(id); } });
            joinMatch = Bind(root, "join-test", () => { if (TryReadCode(out ulong id)) { Close(codeModal); JoinMatch?.Invoke(id); } });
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

            BuildModeSelect();   // R1009 (NetworkHudView.ModeSelect.cs)
            BuildPlayNote();
            BuildRejoin();
            BuildInviteCard();
            BuildVoiceMenu();
            // R736: 기물 도감 · 전적 (NetworkHudView.Tabs.cs), before Dress so their panels get the glass.
            BuildTabs();
            Dress();
            SetTab(LobbyTab.Play, true);
            BuildShell();   // R1129: the approved PC lobby over the old HUD (NetworkHudView.Shell.cs)
            BuildGuide();   // R1022: the lobby's guided tours (NetworkHudView.Guide.cs), over everything else
            WireSounds();   // R738 (NetworkHudView.Sound.cs)
            // The chat (ChatBox, on the runtime) stays shut while the room-number
            // box or the mode screen is open.
            ChatBox.Blocker = chatBlocker = () => IsTyping || Visible(codeModal) || ModeSelectOpen || GuideOpen;
            // Start from a known state instead of trusting the stylesheet defaults,
            // so "is this panel open" is answerable before the first layout pass.
            foreach (var hidden in new[] { friendsPanel, detailsPanel, codeModal, modeSelect, toast, offline, busy, matchPanel, roomTools, testBots })
                Show(hidden, false);
            diagnoseAt = Time.unscaledTime + 1f;
        }

        // Lobby design A (R83), the name screen's look, where USS cannot express it:
        // the warm shades behind the HUD, the panels' fill with their gold and silver
        // rule, the tab and title rules, the silver "게임 모드", the line icons and
        // the ivory start button. Only the 2D layer changes; the stage is LobbyStage's.
        static readonly Color Gold = PieceFigure.Hex(0xD9AE62), Brass = PieceFigure.Hex(0xE2B866), Ink = PieceFigure.Hex(0x24170D);
        static readonly Color Silver = PieceFigure.Hex(0xDCE2E8);
        // The name screen's title: linear-gradient(180deg, #FFF 0%, #E4E9EE 28%, #A3AEB9 49%, #66707B 53%, #BCC5CE 76%, #F2F5F8 100%).
        static readonly (float at, Color c)[] SilverStops =
        {
            (0f, Color.white), (.28f, PieceFigure.Hex(0xE4E9EE)), (.49f, PieceFigure.Hex(0xA3AEB9)),
            (.53f, PieceFigure.Hex(0x66707B)), (.76f, PieceFigure.Hex(0xBCC5CE)), (1f, PieceFigure.Hex(0xF2F5F8))
        };

        void Dress()
        {
            // 10-17, the lobby castle, option B "ebony lacquer and gold leaf": ebony shades only where
            // text sits, ebony panels with a gold rule over the bright courtyard (was warm dark glass, R83).
            Color shade = new Color(18 / 255f, 14 / 255f, 11 / 255f), floor = new Color(16 / 255f, 12 / 255f, 9 / 255f);
            const MenuArt.HudBlend dark = MenuArt.HudBlend.Shade;
            Paint(root.Q("scrim-top"), MenuArt.Ramp(true, dark, (0f, Alpha(shade, .85f)), (.46f, Alpha(shade, .44f)), (1f, Alpha(shade, 0f))));
            Paint(root.Q("scrim-right"), MenuArt.Ramp(false, dark, (0f, Alpha(shade, 0f)), (.35f, Alpha(shade, .38f)), (1f, Alpha(shade, .55f))));
            Paint(root.Q("scrim-bottom"), MenuArt.Ramp(true, dark, (0f, Alpha(floor, 0f)), (.58f, Alpha(floor, .4f)), (1f, Alpha(floor, .62f))));

            // Windows that open over other HUD (friends, details, the pickers) are nearly solid.
            var cover = MenuArt.Ramp(true, dark, (0f, new Color(26 / 255f, 21 / 255f, 17 / 255f, .98f)), (1f, new Color(17 / 255f, 13 / 255f, 10 / 255f, .99f)));
            root.Query<VisualElement>(className: "a-panel").ForEach(e =>
            {
                // 10-27 (design A): the panels over the lobby (the matching card, the banner) are smoked glass with
                // a gold hairline; the windows that open over other HUD stay nearly solid.
                if (!e.ClassListContains("side-card") && !e.ClassListContains("modal-card"))
                {
                    e.AddToClassList("glass");
                    GlassPlate.On(e);
                    return;
                }
                // R999 (12-04, the user: "여기 매칭 색이랑 이어지게", then "전체 테두리도 방생성 모드선택과 같은
                // 테두리로"): the plain-look side cards (friends, party, connection info) take the fill of the mode and
                // size plates under them from the USS, and the start buttons' gold edge round them; no gold corner rule.
                if (e.ClassListContains("flat-card")) { GlassPlate.Edge(e, 8f); return; }
                Paint(e, cover);
                e.Insert(0, Rule(46f, 150f, 2f, "a-panel-rule"));
            });
            // On the tab's box, not the label: a label with children stops measuring its text.
            root.Query<VisualElement>(className: "a-tab-box").ForEach(e => e.Add(Rule(14f, 30f, 2f, "a-tab-rule")));
            var line = root.Q<VisualElement>("match-line");
            if (line != null)
            {
                Color red = PieceFigure.Hex(0xFF4D62), gold = PieceFigure.Hex(0xFFC93D), clear = new Color(1f, .3f, .38f, 0f);
                line.style.backgroundImage = new StyleBackground(MenuArt.Line(clear, red, gold, red, clear));
            }

            IconText(friendsOpen, MenuMarks.Icon.People);
            IconText(root.Q<Button>("details-open"), MenuMarks.Icon.Info);
            IconText(codeOpen, MenuMarks.Icon.Hash);
            IconText(copyParty, MenuMarks.Icon.Copy);
            IconText(leaveParty, MenuMarks.Icon.Exit);
            root.Q("profile-crown")?.Add(new MenuMarks.CrownMark(Brass, Color.clear, 0f));
            // 10-27 (design A): smoked glass with a polished gold edge, no arrow, no key hints under it
            if (play != null) GlassPlate.Button(play);
            if (start != null) GlassPlate.Button(start, 10f);
            // Whatever still carries the slab class (nothing in the lobby since R83).
            ChunkyButtons.Attach(root);
        }

        static Color Alpha(Color c, float a) { c.a = a; return c; }

        static void Paint(VisualElement e, Texture2D texture)
        {
            if (e != null && texture != null) e.style.backgroundImage = new StyleBackground(texture);
        }

        // The name screen's rule: a short gold bar, then silver fading out to the right.
        static VisualElement Rule(float gold, float fade, float thick, string className = null)
        {
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.style.flexDirection = FlexDirection.Row;
            if (className != null) rule.AddToClassList(className);
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.width = gold; bar.style.height = thick; bar.style.backgroundColor = Gold;
            var tail = new VisualElement { pickingMode = PickingMode.Ignore };
            tail.style.width = fade; tail.style.height = thick;
            tail.style.backgroundImage = new StyleBackground(MenuArt.Ramp(false, MenuArt.HudBlend.Tint, (0f, Silver), (1f, Alpha(Silver, 0f))));
            rule.Add(bar);
            rule.Add(tail);
            return rule;
        }

        // Display-font text in a vertical gradient, left aligned (R1009: or centred, the mode screen's title): in each
        // horizontal band of the box a copy of the label is cut to that band and coloured there.
        static VisualElement BandText(string text, float size, float w, float h, (float at, Color c)[] stops, int bands,
                                      TextAnchor align = TextAnchor.MiddleLeft)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.width = w; box.style.height = h;
            for (int i = 0; i < bands; i++)
            {
                float y0 = h * i / bands, y1 = h * (i + 1) / bands;
                var clip = new VisualElement { pickingMode = PickingMode.Ignore };
                clip.style.position = Position.Absolute;
                clip.style.left = 0; clip.style.top = y0; clip.style.width = w;
                clip.style.height = y1 - y0 + (i < bands - 1 ? .5f : 0f);
                clip.style.overflow = Overflow.Hidden;
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                RuntimePanels.Display(label);
                label.style.position = Position.Absolute;
                label.style.left = 0; label.style.top = -y0; label.style.width = w; label.style.height = h;
                label.style.fontSize = size;
                label.style.unityTextAlign = align;
                label.style.marginLeft = 0; label.style.paddingLeft = 0;
                label.style.color = Sample(stops, (y0 + y1) / 2f / h);
                clip.Add(label);
                box.Add(clip);
            }
            return box;
        }

        static Color Sample((float at, Color c)[] stops, float t)
        {
            if (t <= stops[0].at) return stops[0].c;
            for (int i = 1; i < stops.Length; i++)
                if (t <= stops[i].at) return Color.Lerp(stops[i - 1].c, stops[i].c, (t - stops[i - 1].at) / Mathf.Max(1e-5f, stops[i].at - stops[i - 1].at));
            return stops[stops.Length - 1].c;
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
            var label = button.Q<Label>(className: "a-btn-text") ?? button.Q<Label>(className: "a-cta-text");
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
            // R1009: the mode screen's matching row has the card's spinner too.
            bool msSpins = msSpinner != null && ModeSelectOpen && Visible(msBusy);
            if ((spinner != null && Visible(busy)) || msSpins)
            {
                spin = (spin + Time.unscaledDeltaTime * 360f) % 360f;
                var turn = new StyleRotate(new Rotate(new Angle(spin, AngleUnit.Degree)));
                if (spinner != null) spinner.style.rotate = turn;
                if (msSpins) msSpinner.style.rotate = turn;
            }
            // The banner's live dot breathes once a second.
            if (matchLive != null && Visible(matchPanel))
                matchLive.style.opacity = .25f + .75f * (.5f + .5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f));
            // While the chat is open its keys are its own: Enter sends a line, it
            // does not start a game. So are the name screen's (R85: Enter there
            // changes the name) and nothing here moves under a transition.
            bool covered = NameScreen.Showing || SceneTransition.Busy;
            StepGuide(covered);   // R1022
            UpdateShell();        // R1129
            if (!ChatBox.KeysHeld && !covered) Shortcuts();
            FallbackClick(covered);
        }

        void LateUpdate() => PlaceLineup();

        // Keys work whatever happens to the pointer path, which is the point: the
        // start button is also Enter, the friend list F, the mode screen M (R1009; it was the mode picker).
        void Shortcuts()
        {
            if (LobbyChatTyping) { LobbyChatKeys(); return; }   // R1129: the lobby's 파티 채팅 (NetworkHudView.Panels.cs)
            if (IsTyping)
            {
                if (LegacyKeys.Down(KeyCode.Escape)) { Close(codeModal); root.Focus(); }
                return;
            }
            // R1022: a guided tour up takes every key (NetworkHudView.Guide.cs).
            if (guideTour != GuideTour.None) { GuideKeys(); return; }
            // R1129: the approved lobby's own keys (NetworkHudView.Shell.cs): Enter the chat, F the big button, M the modes.
            if (lbOn) { ShellKeys(); return; }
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
                else if (ModeSelectOpen) CloseModeSelect(true);   // "ESC 이전으로": back to the lobby
                else if (Visible(friendsPanel)) { MenuSound.Play(MenuSound.Kind.Close); Close(friendsPanel); }
                else if (Visible(detailsPanel)) { MenuSound.Play(MenuSound.Kind.Close); Close(detailsPanel); }
                else if (RecordDetailOpen) { MenuSound.Play(MenuSound.Kind.Close); CloseRecordDetail(); }   // R742: back to the list
                else if (Tab != LobbyTab.Play) { MenuSound.Play(MenuSound.Kind.Tab); SetTab(LobbyTab.Play); }   // R736: back from 기물 도감 · 전적
                else SettingsWindow.Open();
                return;
            }
            if (SettingsWindow.IsOpen) return;
            // R736: the start keys belong to the play tab.
            if (Tab != LobbyTab.Play) return;
            if (Visible(codeModal)) return;
            bool enter = LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter);
            // R1009: on the mode screen Enter is its button once it is on - 매칭 시작 (a mode and Pawn Rush's size picked)
            // or 방 만들기 (방 생성's card with its mode and size), nothing while a matching goes on; nothing else of the
            // lobby's keys reaches past it.
            if (ModeSelectOpen)
            {
                if (enter && Usable(msMatch)) { MenuSound.Play(MenuSound.Kind.Confirm); PressMatchButton(); }
                return;
            }
            // R1009: while the leader's matching goes on, the matching card stands where "게임 시작" was and its keys
            // open the mode screen again (the card's click does too).
            bool reopens = Usable(busy) && Usable(busyOpen);
            if (enter)
            {
                if (Usable(start)) { MenuSound.Play(MenuSound.Kind.Confirm); StartGame?.Invoke(); }
                else if (Usable(play)) { MenuSound.Play(MenuSound.Kind.Open); PressPlay(); }
                else if (reopens) { MenuSound.Play(MenuSound.Kind.Open); OpenModeSelect(); }
            }
            if (LegacyKeys.Down(KeyCode.F))
            {
                if (FriendsOpen) { MenuSound.Play(MenuSound.Kind.Close); Close(friendsPanel); }
                else if (canInvite || FriendChatAvailable) { MenuSound.Play(MenuSound.Kind.Open); OpenFriends(); }
            }
            if (LegacyKeys.Down(KeyCode.M))
            {
                if (Usable(play)) { MenuSound.Play(MenuSound.Kind.Open); PressPlay(); }
                else if (reopens) { MenuSound.Play(MenuSound.Kind.Open); OpenModeSelect(); }
            }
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
            if (hit == null || !hit.Value.button.enabledInHierarchy) return;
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
        }
        void Close(VisualElement panel) => Show(panel, false);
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
            CloseVoiceMenu();
            lineupLayer.Clear();
            for (int i = 0; i < lineup.Count; i++)
            {
                var entry = lineup[i];
                var plate = entry.Invite ? InviteSpot() : Nameplate(entry, i);
                plate.style.display = DisplayStyle.None;   // until placed
                lineupLayer.Add(plate);
                plates.Add(plate);
                if (entry.Invite) { plateVoices.Add(null); plateRings.Add(null); plateRows.Add(null); }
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
            var name = new Label(entry.Name) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("plate-name");
            row.Add(name);
            plate.Add(row);
            plateVoices.Add(voice);
            plateRings.Add(ring);
            plateRows.Add(row);
            if (lbOn) PcNameplate(entry, row, plate);   // R1129: the approved plate (NetworkHudView.Shell.cs)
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
            if (!string.IsNullOrEmpty(entry.Tag))
            {
                var tag = new Label(entry.Tag) { pickingMode = PickingMode.Ignore };
                tag.AddToClassList("plate-tag");
                plate.Add(tag);
            }
            return plate;
        }

        VisualElement InviteSpot()
        {
            if (lbOn) return ShellInviteSpot();   // R1129: the approved invite square
            var spot = new VisualElement { pickingMode = PickingMode.Ignore };
            spot.AddToClassList("invite-spot");
            // 10-17: one pill button "+ 친구 초대" (was a round "+" with a label under it)
            var plus = new Button { text = "+  " + Loc.T("친구 초대"), focusable = false };
            plus.AddToClassList("invite-plus");
            RuntimePanels.Display(plus);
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
            if (PlaceShellLineup()) return;   // R1129: the approved plates and invite squares (NetworkHudView.Shell.cs)
            for (int i = 0; i < plates.Count && i < lineup.Count; i++)
            {
                bool invite = lineup[i].Invite;
                Vector3 world = invite ? LobbyStage.InviteAnchor(i) : LobbyStage.Anchor(i);
                bool front = lineupCamera.WorldToViewportPoint(world).z > 0;
                plates[i].style.display = front ? DisplayStyle.Flex : DisplayStyle.None;
                if (!front) continue;
                Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, lineupCamera);
                // Fixed widths from the USS, so centring needs no layout pass. R790: the invite spot is 220 px so a
                // longer translation ("+ Позвать друзей") widens the pill instead of spilling past its border.
                plates[i].style.left = at.x - (invite ? 110f : 100f);
                plates[i].style.top = at.y - (invite ? 18f : 64f);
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
            var row = plateRows[i];
            if (!running) { row.style.borderTopColor = row.style.borderBottomColor = row.style.borderLeftColor = row.style.borderRightColor = StyleKeyword.Null; return; }
            var entry = lineup[i];
            bool muted = !entry.Me && VoiceBoard.IsMuted(entry.Id);
            var channel = VoiceChannel.Party;
            bool talking = !muted && VoiceBoard.IsTalking(entry.Id, out channel);
            var color = talking ? VoiceBoard.ColorOf(channel) : muted ? VoiceBoard.MutedColor : PlateQuiet;
            mark.Set(muted ? ChessGlyphs.SpeakerMark.Look.Muted : talking ? ChessGlyphs.SpeakerMark.Look.Talking : ChessGlyphs.SpeakerMark.Look.Quiet, color);
            // A ring that keeps spreading from the loudspeaker while they talk, and the plate's edge in their colour.
            var ring = plateRings[i];
            float t = Time.unscaledTime / 1.1f % 1f;
            ring.style.display = talking ? DisplayStyle.Flex : DisplayStyle.None;
            if (talking)
            {
                ring.style.scale = new Scale(Vector3.one * Mathf.Lerp(.7f, 1.7f, t));
                ring.style.opacity = .9f * (1f - t);
                ring.style.borderTopColor = ring.style.borderBottomColor = ring.style.borderLeftColor = ring.style.borderRightColor = color;
            }
            StyleColor edge = talking ? color : muted ? new Color(VoiceBoard.MutedColor.r, VoiceBoard.MutedColor.g, VoiceBoard.MutedColor.b, IntroFlowStyle.Light(.6f))
                                                      : (StyleColor)StyleKeyword.Null;
            row.style.borderTopColor = row.style.borderBottomColor = row.style.borderLeftColor = row.style.borderRightColor = edge;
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

        // ---------- around the start button ----------

        // R533: a line under "게임 시작" for a matchmaking stop (hidden while there is none).
        Label playNote;
        void BuildPlayNote()
        {
            if (play == null || play.parent == null) return;
            playNote = new Label { name = "play-note", pickingMode = PickingMode.Ignore };
            playNote.AddToClassList("play-note");
            playNote.style.display = DisplayStyle.None;
            play.parent.Insert(play.parent.IndexOf(play) + 1, playNote);
        }

        // R538 (user 11-10: "나간 사람만 돌아올 수 있어야"): over the start button while the match this player left is
        // still running - the one way back into it. Hidden when there is no such match.
        Button rejoin;
        Label rejoinSub;
        void BuildRejoin()
        {
            if (play == null || play.parent == null) return;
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
            play.parent.Insert(play.parent.IndexOf(play), rejoin);
        }

        // R529: the invite card, top centre over the lobby (built hidden; SetInvite shows it).
        void BuildInviteCard()
        {
            inviteCard = new VisualElement { name = "invite-card" };
            inviteCard.AddToClassList("a-panel");
            inviteCard.AddToClassList("invite-card");
            var kicker = new Label("PARTY INVITE") { pickingMode = PickingMode.Ignore };
            kicker.AddToClassList("a-kicker");
            inviteText = new Label { pickingMode = PickingMode.Ignore };
            inviteText.AddToClassList("invite-text");
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("row");
            row.AddToClassList("invite-row");
            var accept = new Button { text = Loc.T("수락"), focusable = false };
            accept.AddToClassList("a-btn");
            accept.AddToClassList("a-sm");
            accept.AddToClassList("invite-accept");
            var decline = new Button { text = Loc.T("거절"), focusable = false };
            decline.AddToClassList("a-btn");
            decline.AddToClassList("a-sm");
            decline.AddToClassList("invite-decline");   // R738: its sound (NetworkHudView.Sound.cs)
            Action yes = () => { if (inviteLobby != 0) AcceptInvite?.Invoke(inviteLobby); };
            Action no = () => { if (inviteLobby != 0) DeclineInvite?.Invoke(inviteLobby); };
            accept.clicked += yes;
            actions[accept] = yes;
            decline.clicked += no;
            actions[decline] = no;
            row.Add(accept);
            row.Add(decline);
            inviteCard.Add(kicker);
            inviteCard.Add(inviteText);
            inviteCard.Add(row);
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

        // R797: each mode's badge picture, or none for a mode without one. JY-sword-rework: a version of Sword Fight has
        // Sword Fight's (GameModes.CardKey).
        static Texture2D ModeLogo(string key)
        {
            switch (GameModes.CardKey(key))
            {
                case "kingrush": return Resources.Load<Texture2D>("Menu/ModeLogo_PawnRush");
                case "swordfight": return Resources.Load<Texture2D>("Menu/ModeLogo_SwordFight");
                default: return null;
            }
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
            if (lbOn) DrawSideFriends();   // R1129: 친구와 파티 (NetworkHudView.Panels.cs)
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
            friendsOnline?.EnableInClassList("seg-on", onlineOnly);
            friendsAll?.EnableInClassList("seg-on", !onlineOnly);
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

        // Heights in the USS: .friend-row 42, .friend-group with its margins about 30.
        const float FriendRowHeight = 42f, FriendHeadingHeight = 30f;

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
        // column (the start button, R1009; the mode plate and the size row before it), with a gap. In panel units.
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
            var letter = new Label(string.IsNullOrEmpty(friend.Name) ? "?" : friend.Name.Substring(0, 1));
            letter.AddToClassList("avatar-letter");
            avatar.Add(letter);
            avatar.Add(PresenceDot(friend.Presence));
            row.Add(avatar);

            var text = new VisualElement();
            text.AddToClassList("friend-text");
            var name = new Label(friend.Name);
            name.AddToClassList("friend-name");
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
            var button = new Button { focusable = false };
            button.AddToClassList("friend-invite");
            PlateButton(button, Loc.T("초대"));   // R999: the start buttons' plate and gold edge (방 생성 · 모드 선택)
            button.SetEnabled(canInvite);
            Action invite = () => InviteFriend?.Invoke(id);
            button.clicked += invite;
            actions[button] = invite;
            friendButtons.Add(button);
            row.Add(button);
            return row;
        }

        // R999 (the user: "대화 초대 글씨를 밝게"): a small button in the start buttons' plate (방 생성 · 모드 선택). The
        // words go on a child label, as on those buttons: a button's own text is drawn before the plate, which then
        // covers it and dims it.
        internal static void PlateButton(Button button, string text)
        {
            button.text = "";
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("plate-btn-text");
            button.Add(label);
            GlassPlate.Button(button, 6f);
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

            // R736: matching, or waiting in a room, is the play tab's (its card cancels it): the other tabs give way and shut.
            // R1129 (03_CHECKS, 16_QueueInShop): in the approved lobby a matching goes on under any tab (the header badge
            // shows it and calls it off); only a room or a found match takes the lobby tab back.
            bool tabsShut = lbOn ? model.ShowMatch : model.Busy || model.ShowMatch;
            if (tabsShut && Tab != LobbyTab.Play) SetTab(LobbyTab.Play);
            foreach (var pair in tabButtons) if (pair.Key != LobbyTab.Play) Enable(pair.Value, !tabsShut);

            if (status != null) status.text = model.Status;
            if (details != null) details.text = model.Details;
            DrawDetails(model.Details);   // R999: as label / value rows
            if (profile != null) profile.text = string.IsNullOrEmpty(model.PlayerName) ? "—" : model.PlayerName;
            if (version != null) version.text = model.Version;
            SetText(friendsOpen, FriendsButtonText(model.Online, model.FriendsOnline));   // R862: with the unread friend lines

            Show(offline, !model.Online);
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

            // R1009: "게임 시작" opens the mode screen for the idle party leader; a member sees it off and why. Matching
            // itself (and why it may be off) is the mode screen's.
            Show(play, !model.Busy);
            // R1009: a member whose party is in the practice yard without it - the button takes it there (연습장에서 파티 합류).
            bool memberYard = MemberToYard(model);
            Enable(play, model.Online && (model.CanChangeMode || memberYard));
            string playText = memberYard ? model.BrowseYardLabel
                            : model.Online && !model.Leader ? Loc.T("파티장이 고르는 중") : Loc.T("게임 시작");
            if (playLabel != null && playLabel.text != playText) playLabel.text = playText;
            RenderModeSelect(model);
            Show(bottomRight, !ModeSelectOpen);
            if (playNote != null)
            {
                bool noted = !model.Busy && !string.IsNullOrEmpty(model.PlayNote);
                Show(playNote, noted);
                if (noted && playNote.text != model.PlayNote) playNote.text = model.PlayNote;
            }
            if (rejoin != null)
            {
                // Also while this player waits in the lobby for party members still in that match (Busy).
                bool back = !string.IsNullOrEmpty(model.RejoinNote);
                Show(rejoin, back);
                if (back && rejoinSub.text != model.RejoinNote) rejoinSub.text = model.RejoinNote;
            }
            Show(busy, model.Busy);
            if (busyTitle != null) busyTitle.text = model.BusyTitle;
            if (busySub != null) busySub.text = model.BusySub;
            Enable(cancel, model.CanCancel);
            // R1009 (the user 12-05: "esc를 눌러서 로비로 돌아가면 상대를 찾는 중 이랑 취소 버튼만 남기고 연습장으로 가기는 빼줘"): the
            // card is the search and 매칭 취소 only - no yard row (R870's button, R918's member line); the yard is the
            // mode screen's card, which stays open over the matching it started. Then ("매칭 중에도 로비랑 매칭 창을 들어
            // 갈 수 있게 해"): the leader's card is the way back to that screen - a click on it, Enter or M; it lifts under
            // the pointer like a mode card. A member's card stays still.
            bool reopens = MatchingNow(model) && Tab == LobbyTab.Play;
            Enable(busyOpen, reopens);
            busy?.EnableInClassList("busy-opens", reopens);
            Show(start, model.ShowStart);
            Enable(start, model.CanStart);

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
            SetText(start, model.ShowTestBots ? Loc.T("테스트 시작") + "  Enter" : Loc.T("경기 시작"));

            Enable(codeOpen, model.CanJoinParty || model.CanJoinMatch);
            Enable(joinParty, model.CanJoinParty); Enable(joinMatch, model.CanJoinMatch);

            // Inviting needs a joinable party, which searching turns off.
            if (canInvite != model.CanInvite) { canInvite = model.CanInvite; if (FriendsOpen) DrawFriends(); }
            Enable(friendsOpen, model.Online);
            if (!model.CanInvite) Close(friendsPanel);
            if (!model.CanJoinParty && !model.CanJoinMatch) Close(codeModal);
            RenderShell(model);   // R1129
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
            ReleaseShell();        // R1129
            MatchRecords.Changed -= OnRecordsChanged;
            Rankings.Changed -= OnRankingsChanged;
            if (ownedPanel != null) Destroy(ownedPanel);
        }
    }
}
