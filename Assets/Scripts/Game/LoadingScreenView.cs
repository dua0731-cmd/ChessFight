using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // What the entrance screen shows this frame. Whoever runs matchmaking and the
    // load fills it.
    public sealed class LoadingState
    {
        // Matching: still finding players (no loading yet); Clock is the time
        // searched, shown where the percentage goes, and the line fills with players.
        public bool Matching, CanCancel;
        // "봇 추가" while matching: shown to whoever may fill the room (ShowAddBot),
        // clickable once there is a room with a free seat (CanAddBot).
        public bool ShowAddBot, CanAddBot;
        // "게임 시작" while matching (R148, 폰 러쉬): the room's manager (R533: its maker, not the PC that hosts it) may
        // start once each side has three or more and the sides are even; StartNote says why it cannot yet (R607: no
        // longer shown - the start button is greyed out until it can).
        public bool ShowStart, CanStart;
        public string StartNote = "";
        public string Step = "", Clock = "";
        // R1150: Step is a word for this player, not a step of the load (the match began as its matching was called off): said from
        // the screen's first moment and without the percentage.
        public bool Told;
        public int Percent;
        // Players the match will hold (12 for a public match): one card per seat,
        // empty ones "찾는 중". 0 shows only the players listed.
        public int Expected;
        // One entry per player, roster order sorted by team: their team (0 white,
        // 1 black), whether they are in (walk onto the stage), whether their match
        // scene has finished loading, their name, whether they are a bot, and which
        // entry is this PC's player (-1: none).
        public readonly List<int> Teams = new List<int>();
        public readonly List<bool> Joined = new List<bool>();
        public readonly List<bool> Ready = new List<bool>();
        public readonly List<string> Names = new List<string>();
        public readonly List<bool> Bots = new List<bool>();
        // R645: each player's Steam profile picture (null: a bot, offline, or not fetched yet - the card shows the pawn).
        public readonly List<Texture2D> Faces = new List<Texture2D>();
        public int Me = -1;
        // R294: which entry is the room's host (-1: none), the PC that simulates the match: the best PC in the room.
        // R533: its card says "물리 담당" under the name while matching, and the manager's (Manager) "방장" - the one
        // who may start the room, hand that role on and put a player out; the two are no longer the same player.
        public int Host = -1, Manager = -1;
        // R533: what this PC's player may do to each entry as the room's manager (never as anyone else): hand the role
        // over ("양도"), put the player out ("강퇴"). And each PC's machine score, 0 to show none (development builds).
        public readonly List<bool> CanGive = new List<bool>(), CanKick = new List<bool>();
        public readonly List<int> Scores = new List<int>();
        // R533: who each entry is (the player's id), so a card's button names the player the card showed when it was
        // clicked, whatever the list's order has become since (a player leaving moves everyone after them up a card).
        public readonly List<ulong> Keys = new List<ulong>();
        // R548 (Pawn Rush): the round's seed (PawnRushSections.MatchSeed of the match room) once the room is known, and how
        // far into the course reveal this PC is: seconds since the host started the match, on the shared clock, so every
        // PC is at the same beat; below 0 while matching. The course board reveals the round's sections from them.
        public int CourseSeed;
        public bool CourseKnown;
        public float Reveal = -1f;
        // R1148: this player is on the way back into a match that is running: none of the screens a match opens with, but who
        // is playing and how far the load is (LoadingScreenView.Back.cs).
        public bool Returning;
        // R624 (Sword Fight): "매칭 완료!", the piece cards, our team's pieces and the two sides' clash
        // (LoadingScreenView.SwordPick.cs), timed from Reveal (seconds since the host started). SwordPick: this screen
        // plays them (not for a player coming back into a running match). Per entry, the piece it holds (Pawn: none yet)
        // and whether it was drawn for it at the close rather than picked; SwordAllPicked: every player holds one.
        public bool SwordPick, SwordAllPicked;
        // R694: the waiting room of a room a player made (LoadingScreenView.Room.cs), while Matching. RoomCode: its
        // number as shown; RoomNote: the line over the buttons. CanSit: this PC's player may take an empty seat on
        // side 0, side 1, among the spectators. CanMove: the manager may move that entry on. The spectators are
        // listed apart (they are not on the roster): name, key, what the manager may do, which one is this PC's.
        public bool Room, ShowTeamBots;
        // R703: the room's flow rules (PawnRushRules.Encode) and whether this PC's player may change them (the manager).
        public int Rules;
        public bool CanSetRules;
        // R1117: the sections the room's manager picked, slot by slot (PawnRushCoursePicks: 0 drawn, n the slot's n-th on
        // the course table's list), and whether the room plays Pawn Rush (the settings window shows the course rows then).
        public int Course;
        public bool PawnRushRoom;
        // R1124 follow-up: the room's bot picks (BotSeatPicks, room data "botpicks"), the seats its bots sit in
        // (BotSeatPicks.Seat, team then slot), and whether it plays Sword Fight (its types on the window's bot page).
        public string BotPicks = "";
        public bool SwordRoom;
        public readonly List<int> BotSeats = new List<int>();
        // R1214: the room's mode, and what the manager may change it to: any mode, and which sizes a side.
        public string ModeKey = "";
        public bool CanSetMode;
        public readonly bool[] CanSetSize = new bool[MatchFormat.Largest + 1];
        public string RoomCode = "", RoomNote = "";
        public readonly bool[] CanSit = new bool[3], CanAddTeamBot = new bool[2], CanRemoveTeamBot = new bool[2];
        public readonly List<bool> CanMove = new List<bool>();
        public readonly List<string> SpecNames = new List<string>();
        public readonly List<ulong> SpecKeys = new List<ulong>();
        public readonly List<bool> SpecCanMove = new List<bool>(), SpecCanKick = new List<bool>();
        public int SpecMe = -1;
        public readonly List<PieceKind> Picks = new List<PieceKind>();
        public readonly List<bool> PickAuto = new List<bool>();
        // R1048: per entry, whether that player is still on the last match's result (a room a player made, open again).
        public readonly List<bool> Away = new List<bool>();

        public void Clear()
        {
            Teams.Clear(); Joined.Clear(); Ready.Clear(); Names.Clear(); Bots.Clear(); Faces.Clear();
            CanGive.Clear(); CanKick.Clear(); Scores.Clear(); Keys.Clear();
            Picks.Clear(); PickAuto.Clear(); Away.Clear();
            CanMove.Clear(); SpecNames.Clear(); SpecKeys.Clear(); SpecCanMove.Clear(); SpecCanKick.Clear(); BotSeats.Clear();
            Me = -1; Host = -1; Manager = -1; SpecMe = -1;
        }
    }

    // The entrance screen (Docs/Architecture/UI.md §11), design C revised
    // (2026-10-03): from "게임 시작" on a public match until the match starts. The
    // mode's name top centre, white's seats down the left and black's down the
    // right, and behind them LoadingStudio's wooden stage. While matching, each
    // player walks on as they join (their card lights up, "입장!") and the line
    // fills with players; a click on "매칭 취소" calls it off. When the match starts
    // the same screen carries on as the loading screen: the line shows this PC's
    // load and each card says when that player is ready. With everyone in and
    // ready, "모두 입장했어요. 곧 출발!" and the whole stage cheers.
    //
    // It swallows clicks meant for the lobby under it. It lives on the persistent
    // runtime object, so it survives the scene switch it hides; Hide() fades it
    // out and removes it.
    [DisallowMultipleComponent]
    public sealed partial class LoadingScreenView : MonoBehaviour
    {
        // Above every scene's own HUD panel (those keep the default order, 0).
        const float SortingOrder = 100f;
        const float TipSeconds = 4.5f, FadeSeconds = .35f, CardEnter = .7f, ArrivedSeconds = 1f;
        // Tip text is broken at spaces by hand: UI Toolkit breaks Korean between
        // any two syllables. A Hangul syllable counts two units (see NetworkHudView).
        const int TipLineUnits = 120;

        public readonly LoadingState State = new LoadingState();
        public bool Hiding => hideAt >= 0;
        // True while an entrance screen covers the view, fading out included: what
        // sits on the match underneath (the skill card) waits until it is gone.
        public static bool Showing => open > 0;
        static int open;
        // R651: true from the moment an entrance screen's own music starts (the course reveal's, Sword Fight's) until
        // that screen is gone: the lobby music (LobbyMusic) gives way to it.
        public static bool MusicPlaying => musicScreens > 0;
        static int musicScreens;
        bool musicCounted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOpen()
        {
            open = 0;
            musicScreens = 0;
        }

        // Where this screen's music starts (SyncRevealMusic, SyncSwordBed): counted once per screen.
        void MusicStarts()
        {
            if (musicCounted) return;
            musicCounted = true;
            musicScreens++;
        }

        void Awake() => open++;
        // "매칭 취소" clicked while matching (R64: not Esc, which is the settings window).
        public event Action CancelRequested;
        // "봇 추가" while matching: one more bot in the room.
        public event Action AddBotRequested;
        // "게임 시작" while matching (R148).
        public event Action StartRequested;
        // R533: the manager's buttons on a player's card, with that player's key (State.Keys): "양도" hands the role
        // over, "강퇴" puts the player out. Each asks twice: the first click only arms the button ("확인") for
        // ArmSeconds, so a stray click neither gives the room away nor puts anyone out.
        public event Action<ulong> GiveRequested, KickRequested;
        // R624: this player confirmed a piece card (Sword Fight).
        public event Action<PieceKind> SwordPickRequested;
        const float ArmSeconds = 3f;

        sealed class Card
        {
            public VisualElement Root, Avatar, Flash, Actions;
            public Label Name, Sub, Status;
            public Button Give, Kick;
            public GlassPlate Plate;
            public int Team, Spot;
            // R533: the player this card stands for (0: an empty seat), and when each of its buttons was armed.
            public ulong Key;
            public float Side, OnAt = -1, GiveArmedAt = -10, KickArmedAt = -10;
            public bool Present, Bot;
            public string SubBase = "";
        }

        PanelSettings ownedPanel;
        VisualElement shadeLayer;
        Texture2D shade;
        readonly LoadingStudio studio = new LoadingStudio();
        readonly List<Texture2D> washes = new List<Texture2D>();
        VisualElement screen, fill, allIn, ticks;
        Button cancel, addBot, start;
        readonly VisualElement[] rosters = new VisualElement[2];
        Label kicker, step, percent, tipTitle, tipText;
        readonly Label[] counts = new Label[2];
        readonly List<Card>[] cards = { new List<Card>(), new List<Card>() };
        LoadingTip[] tips = Array.Empty<LoadingTip>();
        int tipIndex = -1;
        float shownAt, hideAt = -1;

        public void Build(LoadingContent content)
        {
            var root = RuntimePanels.Create(gameObject, Resources.Load<VisualTreeAsset>("LoadingHud"),
                                            Resources.Load<ThemeStyleSheet>("NetworkTheme"), null,
                                            new Vector2Int(1280, 720), out ownedPanel);
            if (root == null) return;
            if (ownedPanel != null) ownedPanel.sortingOrder = SortingOrder;
            RuntimePanels.WholeWords(ownedPanel);
            screen = root.Q<VisualElement>("loading");

            int width = Mathf.Clamp(Screen.width, 960, 1920);
            int height = Mathf.Max(360, Mathf.RoundToInt(width * (float)Screen.height / Mathf.Max(1, Screen.width)));
            // R551: Pawn Rush too shows the study's chessboard the players walk onto (R548's course board is no longer
            // built); from the host's start its course reveal (design A, LoadingScreenView.Reveal.cs) covers it, blurred.
            studio.Build(transform, width, height);
            var stage = root.Q<VisualElement>("load-stage");
            if (stage != null && studio.Texture != null) stage.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(studio.Texture));
            // The blue and red washes at the sides and the vignette.
            var vignette = new Color(8 / 255f, 4 / 255f, 2 / 255f);
            var sideWhite = root.Q<VisualElement>("load-side-white");
            var sideBlack = root.Q<VisualElement>("load-side-black");
            shadeLayer = root.Q<VisualElement>("load-shade");
            if (sideWhite != null) sideWhite.style.backgroundImage = new StyleBackground(Wash(MenuArt.Hex(0x1E78BE), false));
            if (sideBlack != null) sideBlack.style.backgroundImage = new StyleBackground(Wash(MenuArt.Hex(0xC8283C), true));
            shade = MenuMarks.Vignette(vignette, .55f, .8f);
            if (shadeLayer != null) shadeLayer.style.backgroundImage = new StyleBackground(shade);

            kicker = root.Q<Label>("load-kicker");
            rosters[0] = root.Q<VisualElement>("load-roster-white");
            rosters[1] = root.Q<VisualElement>("load-roster-black");
            counts[0] = root.Q<Label>("load-count-white");
            counts[1] = root.Q<Label>("load-count-black");
            allIn = root.Q<VisualElement>("load-allin");
            step = root.Q<Label>("load-step");
            percent = root.Q<Label>("load-percent");
            fill = root.Q<VisualElement>("load-fill");
            if (fill != null) fill.style.backgroundImage = new StyleBackground(MenuArt.Line(MenuArt.Hex(MenuArt.Cyan), MenuArt.Hex(MenuArt.Gold), MenuArt.Hex(MenuArt.Red)));
            ticks = Ticks(root.Q<VisualElement>("load-line"));
            BuildSquares(root.Q<VisualElement>("load-line"));
            cancel = root.Q<Button>("load-cancel");
            if (cancel != null)
            {
                cancel.focusable = false;
                cancel.clicked += () => CancelRequested?.Invoke();
            }
            addBot = root.Q<Button>("load-add-bot");
            if (addBot != null)
            {
                addBot.focusable = false;
                addBot.clicked += () => AddBotRequested?.Invoke();
            }
            start = root.Q<Button>("load-start");
            if (start != null)
            {
                start.focusable = false;
                start.clicked += () => { if (State.CanStart) StartRequested?.Invoke(); };
            }
            // R694, R1147: the screen of a room a player made, over this one while the room waits.
            BuildRoom();
            ChunkyButtons.Attach(root);

            tipTitle = root.Q<Label>("load-tip-kicker");
            tipText = root.Q<Label>("load-tip-text");
            // R551: Pawn Rush's course reveal, over everything but the dip, from the host's start
            if (content != null && content.CourseModel) BuildReveal();
            // R624: Sword Fight's found / pick / team / clash screens, from the host's start
            if (content != null && content.SwordPick) BuildSword();
            BuildBack(content != null ? content.Title : "", content != null && content.SwordPick);
            SetContent(content, root);
            shownAt = Time.unscaledTime;
            Update();
        }

        // The mode's words: title, rule, note and tips (again when the match the
        // search found differs, or a late player joins a running match).
        public void SetContent(LoadingContent content) => SetContent(content, screen);

        void SetContent(LoadingContent content, VisualElement root)
        {
            if (root == null || content == null) return;
            // R609: the study is back (LoadingStudio.Stage.cs, ledStage), so the mode's name is on the screen again; the rule
            // and the note under it stay hidden (R607, 승규 님: "지워주고"). SetTitle only draws when the LED stage is built.
            SetText(root.Q<Label>("load-title"), content.Title);
            SetText(root.Q<Label>("load-title-hi"), content.Title);
            Say(roomMode, content.Title);
            var medal = Resources.Load<Texture2D>("Menu/ModeIcon_" + (content.SwordPick ? "SwordFight" : "PawnRush"));
            if (roomLogo != null && medal != null) roomLogo.style.backgroundImage = new StyleBackground(medal);
            studio.SetTitle(content.Title);
            tips = content.Tips ?? Array.Empty<LoadingTip>();
            tipIndex = -1;
            var tipRow = root.Q<VisualElement>("load-tip");
            if (tipRow != null) tipRow.style.display = tips.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // R1214: this screen takes the place of a room's screen built for another mode, on the same settings page. The old one
        // stays in front for the moment this one needs to be laid out, or the lobby would show through for a frame.
        public void TakeOver(LoadingScreenView old)
        {
            if (old == null) return;
            settingsAt = old.settingsAt;
            copiedAt = old.copiedAt;
            if (old.ownedPanel != null) old.ownedPanel.sortingOrder = SortingOrder + 1f;
            if (old.roomLayer != null) old.roomLayer.SetEnabled(false);
            Destroy(old.gameObject, TakeOverSeconds);
        }
        const float TakeOverSeconds = .12f;

        // Starts the fade; the object removes itself when it is done. Clicks go
        // through to the game from the first faded frame.
        public void Hide()
        {
            if (Hiding) return;
            hideAt = Time.unscaledTime;
            if (screen == null) return;
            screen.pickingMode = PickingMode.Ignore;
            screen.AddToClassList("loading-out");
        }

        // 10-18 (승규 님, loading design 2): instead of the thin line, a row of twelve chess squares, ivory and
        // walnut, that turn gold one by one as players come in (or as this PC loads), with a gold knight that
        // hops on the next square and leaps ahead when it fills. The line stays in the layout, hidden, so
        // the row takes its place. 10-27 (design A): thin gold segments under the middle of the screen; the knight went.
        const int SquareCount = 12;
        readonly List<VisualElement> squares = new List<VisualElement>();
        int squaresLit = -1, popIndex = -1;
        float popAt = -10f;

        void BuildSquares(VisualElement line)
        {
            if (line == null || line.parent == null) return;
            line.style.display = DisplayStyle.None;
            var row = new VisualElement { name = "load-squares", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.height = 9;
            row.style.marginTop = 2;
            line.parent.Add(row);
            // 10-27 (design A): thin rounded glass segments with a gold edge, turning gold; no knight on them
            for (int i = 0; i < SquareCount; i++)
            {
                var sq = new VisualElement { pickingMode = PickingMode.Ignore };
                sq.style.flexGrow = 1;
                sq.style.marginLeft = sq.style.marginRight = 2;
                sq.style.backgroundColor = SquareOff;
                sq.style.borderTopWidth = sq.style.borderBottomWidth = sq.style.borderLeftWidth = sq.style.borderRightWidth = 1;
                sq.style.borderTopLeftRadius = sq.style.borderTopRightRadius = sq.style.borderBottomLeftRadius = sq.style.borderBottomRightRadius = 3;
                var rim = new Color(.91f, .78f, .48f, .22f);
                sq.style.borderTopColor = sq.style.borderBottomColor = sq.style.borderLeftColor = sq.style.borderRightColor = rim;
                sq.style.transitionProperty = new List<StylePropertyName> { "background-color", "scale" };
                sq.style.transitionDuration = new List<TimeValue> { new TimeValue(.25f), new TimeValue(.25f) };
                sq.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut), new EasingFunction(EasingMode.EaseOutBack) };
                row.Add(sq);
                squares.Add(sq);
            }
        }

        static readonly Color SquareOff = new Color(1f, .93f, .8f, .1f), SquareOn = new Color(.96f, .82f, .5f, 1f);

        void TickSquares(float lit, float now)
        {
            if (squares.Count == 0) return;
            int n = Mathf.Clamp(Mathf.FloorToInt(lit + .001f), 0, SquareCount);
            if (n != squaresLit)
            {
                for (int i = 0; i < squares.Count; i++)
                {
                    bool on = i < n;
                    squares[i].style.backgroundColor = on ? SquareOn : SquareOff;
                    squares[i].style.scale = new Scale(Vector2.one);
                }
                if (squaresLit >= 0 && n > squaresLit)
                {
                    // the square just won pops up, then settles (below)
                    popIndex = n - 1; popAt = now;
                    squares[popIndex].style.scale = new Scale(new Vector2(1.08f, 1.3f));
                }
                squaresLit = n;
            }
            if (popIndex >= 0 && now - popAt > .22f) { squares[popIndex].style.scale = new Scale(Vector2.one); popIndex = -1; }
        }

        // A tick on the line for each rank a pawn passes, numbered 2 to 8 (loading only).
        static VisualElement Ticks(VisualElement line)
        {
            if (line == null) return null;
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.AddToClassList("load-ticks");
            for (int i = 1; i < 8; i++)
            {
                var tick = new VisualElement { pickingMode = PickingMode.Ignore };
                tick.AddToClassList("load-tick");
                tick.style.left = new Length(i / 8f * 100f, LengthUnit.Percent);
                var label = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("load-tick-label");
                tick.Add(label);
                layer.Add(tick);
            }
            line.Add(layer);
            return layer;
        }

        void Update()
        {
            if (screen == null) return;
            float now = Time.unscaledTime;
            bool matching = State.Matching;
            int joined = 0, ready = 0;
            for (int i = 0; i < State.Teams.Count; i++)
            {
                if (i < State.Joined.Count && State.Joined[i]) joined++;
                if (i < State.Ready.Count && State.Ready[i]) ready++;
            }

            // 10-27 (승규 님): the line over the mode's name ("빠른 매칭 · 6 VS 6 · 팀 레이스") is taken off
            if (kicker != null) SetText(kicker, "");
            if (step != null) step.text = State.Step;
            if (percent != null) percent.text = matching ? State.Clock : State.Percent + "%";
            float filled = matching ? (State.Expected > 0 ? 100f * joined / State.Expected : 0f) : Mathf.Clamp(State.Percent, 0, 100);
            if (fill != null) fill.style.width = new Length(filled, LengthUnit.Percent);
            TickSquares(filled / 100f * SquareCount, now);
            if (ticks != null) ticks.style.display = matching ? DisplayStyle.None : DisplayStyle.Flex;
            if (cancel != null && matching && State.CanCancel && !State.Room && !Hiding && !SettingsWindow.IsOpen && !ChatBox.KeysHeld)   // R1237: B held is this button
            {
                bool held = GamePad.HeldToCancel(out float share);
                WalnutPlate.Fill(cancel, held ? 0f : share);
                if (held) CancelRequested?.Invoke();
            }
            if (cancel != null) cancel.style.display = matching && State.CanCancel && !Hiding ? DisplayStyle.Flex : DisplayStyle.None;
            if (addBot != null)
            {
                addBot.style.display = matching && State.ShowAddBot && !Hiding ? DisplayStyle.Flex : DisplayStyle.None;
                addBot.SetEnabled(State.CanAddBot);
            }
            if (start != null)
            {
                start.style.display = matching && State.ShowStart && !Hiding ? DisplayStyle.Flex : DisplayStyle.None;
                start.SetEnabled(State.CanStart);
            }

            studio.Sync(State.Teams, State.Joined, State.Bots, now);
            int total = State.Teams.Count;
            bool everyone = matching ? State.Expected > 0 && joined >= State.Expected : total > 0 && ready >= total;
            studio.Cheer = everyone && studio.AllIn;
            // R608: the stage's lights go down while Pawn Rush's course reveal covers it
            studio.House = State.CourseKnown && State.Reveal >= 0f ? 1f : 0f;
            studio.Animate(now);
            SyncRoom(now);
            SyncCards(now);
            SyncReveal();
            SyncSword(now);
            SyncBack();
            allIn?.EnableInClassList("load-allin-on", studio.Cheer);

            if (tips.Length > 0)
            {
                int index = (int)((now - shownAt) / TipSeconds) % tips.Length;
                if (index != tipIndex) ShowTip(index);
            }

            if (Hiding && now - hideAt >= FadeSeconds) Destroy(gameObject);
        }

        // The studio draws after every Update, so its figures are this frame's.
        void LateUpdate()
        {
            // (nothing of it shows under a room's own screen, or under the course reveal and the piece pick once the hall is up)
            if (screen != null && !Hiding && !RoomUp && !revealShown && !SwordHallUp && !BackUp) studio.Render();
        }

        void SyncCards(float now)
        {
            int[] seen = { 0, 0 }, joined = { 0, 0 }, ready = { 0, 0 };
            int seats = State.Expected > 0 ? Mathf.Min(LoadingStudio.PerTeam, State.Expected / 2) : 0;
            for (int i = 0; i < State.Teams.Count; i++)
            {
                int team = State.Teams[i] == 0 ? 0 : 1;
                int spot = seen[team]++;
                if (spot >= LoadingStudio.PerTeam) continue;
                var card = CardAt(team, spot);
                bool bot = i < State.Bots.Count && State.Bots[i];
                bool isIn = i < State.Joined.Count && State.Joined[i];
                bool isReady = i < State.Ready.Count && State.Ready[i];
                SetCard(card, isIn, bot, i < State.Names.Count ? State.Names[i] : "", now);
                card.Root.EnableInClassList("load-me", i == State.Me);
                card.Plate.Set(isIn && i == State.Me, !isIn);
                if (isIn) joined[team]++;
                if (isReady) ready[team]++;
                float age = card.OnAt >= 0 ? now - card.OnAt : -1;
                bool away = i < State.Away.Count && State.Away[i];
                card.Status.text = !isIn ? Loc.T("찾는 중") : away ? Loc.T("결과 보는 중") : age < ArrivedSeconds ? Loc.T("입장!")
                                 : State.Matching ? Loc.T("대기 중") : isReady ? Loc.T("준비 완료") : Loc.T("불러오는 중");
                // R533: under the name while matching, the player's role in the room (its manager, the PC that
                // simulates it) in place of the team and piece; a development build adds each PC's machine score
                // (who simulates, and why).
                string role = isIn && State.Matching ? Role(i) : "";
                int score = isIn && State.Matching && i < State.Scores.Count ? State.Scores[i] : 0;
                string sub = score > 0 ? (role != "" ? role + " (" + score + ")" : Loc.F("성능 {0}", score)) : role != "" ? role : card.SubBase;
                if (card.Sub.text != sub) card.Sub.text = sub;
                card.Sub.EnableInClassList("load-sub-role", role != "");
                // The manager's buttons take the status label's place: a card is too narrow for both and a name.
                bool managed = ShowActions(card, i, isIn && State.Matching && !Hiding, now);
                card.Status.style.display = managed ? DisplayStyle.None : DisplayStyle.Flex;
                Slide(card, age);
            }
            for (int team = 0; team < 2; team++)
            {
                int shown = Mathf.Max(seats, Mathf.Min(seen[team], LoadingStudio.PerTeam));
                // Seats nobody has taken yet.
                for (int k = seen[team]; k < shown; k++)
                {
                    var empty = CardAt(team, k);
                    SetCard(empty, false, false, "", now);
                    empty.Root.RemoveFromClassList("load-me");
                    empty.Plate.Set(false, true);
                    empty.Status.text = Loc.T("찾는 중");
                    empty.Status.style.display = DisplayStyle.Flex;
                    if (empty.Sub.text != "") empty.Sub.text = "";
                    empty.Sub.RemoveFromClassList("load-sub-role");
                    ShowActions(empty, -1, false, now);
                    Slide(empty, -1);
                }
                for (int k = 0; k < cards[team].Count; k++) cards[team][k].Root.style.display = k < shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (counts[team] != null)
                    counts[team].text = State.Matching ? Loc.F("{1}명 중 {0}명 입장", joined[team], Mathf.Max(shown, 1))
                                                       : Loc.F("{1}명 중 {0}명 준비", ready[team], Mathf.Max(seen[team], 1));
            }
        }

        // R533: what a card says of its player while matching: the room's manager, the PC that simulates it, both
        // ("" for anyone else).
        // R1226: the Steam submission names the manager only.
        string Role(int entry) =>
            !SteamEdition.TellsHost ? (entry == State.Manager ? Loc.T("방장") : "") :
            entry == State.Manager ? (entry == State.Host ? Loc.T("방장, 물리 담당") : Loc.T("방장")) : entry == State.Host ? Loc.T("물리 담당") : "";

        // R533: the manager's two buttons on a card, shown only on the manager's own screen and only for a player it
        // may hand the role to or put out. True when the card shows either.
        bool ShowActions(Card card, int entry, bool on, float now)
        {
            ulong key = entry >= 0 && entry < State.Keys.Count ? State.Keys[entry] : 0;
            // The card stands for someone else now: a button armed for the player before is not armed for this one.
            if (card.Key != key) card.GiveArmedAt = card.KickArmedAt = -10;
            card.Key = key;
            bool give = on && key != 0 && entry < State.CanGive.Count && State.CanGive[entry];
            bool kick = on && key != 0 && entry < State.CanKick.Count && State.CanKick[entry];
            card.Give.style.display = give ? DisplayStyle.Flex : DisplayStyle.None;
            card.Kick.style.display = kick ? DisplayStyle.Flex : DisplayStyle.None;
            card.Actions.style.display = give || kick ? DisplayStyle.Flex : DisplayStyle.None;
            if (!give) card.GiveArmedAt = -10;
            if (!kick) card.KickArmedAt = -10;
            Arm(card.Give, give && now - card.GiveArmedAt < ArmSeconds, Loc.T("양도"), "load-card-give-armed");
            Arm(card.Kick, kick && now - card.KickArmedAt < ArmSeconds, Loc.T("강퇴"), "load-card-kick-armed");
            return give || kick;
        }

        // An armed button asks once more ("확인") in its own colour; left alone it goes back.
        static void Arm(Button button, bool armed, string label, string armedClass)
        {
            string text = armed ? Loc.T("확인") : label;
            if (button.text != text) button.text = text;
            button.EnableInClassList(armedClass, armed);
        }

        Card CardAt(int team, int spot)
        {
            var list = cards[team];
            while (list.Count <= spot) list.Add(NewCard(team, list.Count));
            return list[spot];
        }

        // Who sits in a card: lit and named when someone is in it, a dim empty seat otherwise.
        void SetCard(Card card, bool present, bool bot, string name, float now)
        {
            if (card.Present != present || (present && card.Bot != bot))
            {
                card.Present = present;
                card.Bot = bot;
                card.OnAt = present ? now : -1;
                card.Root.EnableInClassList("load-card-on", present);
                var kind = bot ? PieceKind.Pawn : LoadingStudio.Kinds[card.Spot];
                var face = present ? MenuArt.Portrait("face", kind, card.Team, new FigurePose { Arm = .3f }, new Vector2(0, 6), true) : null;
                card.Avatar.style.backgroundImage = face != null ? new StyleBackground(Background.FromRenderTexture(face)) : new StyleBackground(StyleKeyword.None);
                card.SubBase = present ? (card.Team == 0 ? "WHITE " : "BLACK ") + (bot ? "AI" : kind.ToString().ToUpperInvariant()) : "";
                card.Sub.text = card.SubBase;
            }
            string shown = present ? name : Loc.T("빈 자리");
            if (card.Name.text != shown) card.Name.text = shown;
        }

        // The card slides in from its side with a little overshoot and a flash.
        static void Slide(Card card, float age)
        {
            if (age >= 0 && age < CardEnter)
            {
                float x = age / CardEnter;
                float back = 1 + 2.70158f * Mathf.Pow(x - 1, 3) + 1.70158f * Mathf.Pow(x - 1, 2);
                card.Root.style.translate = new Translate(card.Side * -30f * (1 - back), 0);
                card.Flash.style.opacity = .55f * GameSettings.FlashScale * (1 - x);
            }
            else
            {
                card.Root.style.translate = new Translate(0, 0);
                card.Flash.style.opacity = 0;
            }
        }

        Card NewCard(int team, int spot)
        {
            var card = new Card { Team = team, Spot = spot, Side = team == 0 ? 1f : -1f };
            card.Root = new VisualElement { pickingMode = PickingMode.Ignore };
            card.Root.AddToClassList("load-card");
            // 10-27 (design A): smoked glass with a gold hairline; an empty seat only a dashed edge
            card.Plate = GlassPlate.On(card.Root, 10f);
            card.Plate.Set(false, true);
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("load-card-bar");
            card.Root.Add(bar);
            card.Avatar = new VisualElement { pickingMode = PickingMode.Ignore };
            card.Avatar.AddToClassList("load-avatar");
            card.Root.Add(card.Avatar);
            var names = new VisualElement { pickingMode = PickingMode.Ignore };
            names.AddToClassList("load-names");
            card.Name = new Label(Loc.T("빈 자리")) { pickingMode = PickingMode.Ignore };
            card.Name.AddToClassList("load-name");
            RuntimePanels.Display(card.Name);
            card.Sub = new Label("") { pickingMode = PickingMode.Ignore };
            card.Sub.AddToClassList("load-sub");
            names.Add(card.Name);
            names.Add(card.Sub);
            card.Root.Add(names);
            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
            gap.AddToClassList("grow");
            card.Root.Add(gap);
            // R533: the manager's buttons for this player (hidden until ShowActions says otherwise).
            card.Actions = new VisualElement { pickingMode = PickingMode.Ignore };
            card.Actions.AddToClassList("load-card-actions");
            card.Give = new Button { text = Loc.T("양도"), focusable = false };
            card.Give.AddToClassList("a-btn"); card.Give.AddToClassList("a-sm"); card.Give.AddToClassList("load-card-btn");
            WalnutPlate.On(card.Give);
            // The first click arms the button, the second within ArmSeconds does it; arming one lets the other go.
            card.Give.clicked += () =>
            {
                if (card.Key == 0) return;
                card.KickArmedAt = -10;
                if (Time.unscaledTime - card.GiveArmedAt < ArmSeconds) { card.GiveArmedAt = -10; GiveRequested?.Invoke(card.Key); }
                else card.GiveArmedAt = Time.unscaledTime;
            };
            card.Kick = new Button { text = Loc.T("강퇴"), focusable = false };
            card.Kick.AddToClassList("a-btn"); card.Kick.AddToClassList("a-sm"); card.Kick.AddToClassList("a-danger"); card.Kick.AddToClassList("load-card-btn");
            WalnutPlate.On(card.Kick);
            card.Kick.clicked += () =>
            {
                if (card.Key == 0) return;
                card.GiveArmedAt = -10;
                if (Time.unscaledTime - card.KickArmedAt < ArmSeconds) { card.KickArmedAt = -10; KickRequested?.Invoke(card.Key); }
                else card.KickArmedAt = Time.unscaledTime;
            };
            card.Actions.Add(card.Give);
            card.Actions.Add(card.Kick);
            card.Actions.style.display = card.Give.style.display = card.Kick.style.display = DisplayStyle.None;
            card.Root.Add(card.Actions);
            card.Status = new Label { pickingMode = PickingMode.Ignore };
            card.Status.AddToClassList("load-state");
            card.Root.Add(card.Status);
            card.Flash = new VisualElement { pickingMode = PickingMode.Ignore };
            card.Flash.AddToClassList("load-card-flash");
            card.Root.Add(card.Flash);
            rosters[team]?.Add(card.Root);
            return card;
        }

        void ShowTip(int index)
        {
            tipIndex = index;
            var tip = tips[index];
            SetText(tipTitle, tip.Title);
            SetText(tipText, Wrap(tip.Text, TipLineUnits));
        }

        // A colour wash from the screen edge towards the middle (`fromRight` for black).
        Texture2D Wash(Color color, bool fromRight, float strength = 1f)
        {
            const int w = 64;
            var texture = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Loading Wash" };
            for (int x = 0; x < w; x++)
            {
                float u = x / (w - 1f);
                if (fromRight) u = 1 - u;
                var c = color;
                c.a = strength * (u < .55f ? Mathf.Lerp(.38f, .08f, u / .55f) : Mathf.Lerp(.08f, 0f, (u - .55f) / .45f));
                texture.SetPixel(x, 0, c);
            }
            texture.Apply();
            washes.Add(texture);
            return texture;
        }

        static void SetText(Label label, string text)
        {
            if (label == null) return;
            if (label.text != (text ?? "")) label.text = text ?? "";
            label.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        static string Wrap(string text, int units)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var wrapped = new System.Text.StringBuilder();
            int line = 0;
            foreach (string word in text.Split(' '))
            {
                int width = 0;
                foreach (char c in word) width += c >= '가' && c <= '힣' ? 2 : 1;
                if (line > 0 && line + 1 + width > units) { wrapped.Append('\n'); line = 0; }
                else if (line > 0) { wrapped.Append(' '); line++; }
                wrapped.Append(word);
                line += width;
            }
            return wrapped.ToString();
        }

        void OnDestroy()
        {
            open = Mathf.Max(0, open - 1);
            if (musicCounted) musicScreens = Mathf.Max(0, musicScreens - 1);
            studio.Dispose();
            if (ownedPanel != null) Destroy(ownedPanel);
            if (shade != null) Destroy(shade);
            DisposeReveal();
            DisposeSword();
            foreach (var texture in washes) if (texture != null) Destroy(texture);
        }
    }
}
