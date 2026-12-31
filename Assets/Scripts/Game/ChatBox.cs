using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The chat (Docs/Architecture/UI.md "채팅", R61; since 10-31 design B1 "띠 그대로 위로 펼침"):
    // every line is a strip with its channel's colour down the left edge; closed, the newest strips float
    // and fade; open, more of the same strips grow upward over the input line, the channels under it.
    //
    // One panel for the whole game, on the persistent runtime object, so every
    // scene has it without wiring of its own: bottom left in the lobby and (since
    // 10-31) in any match scene (King Rush, Sword Fight and whichever mode comes
    // next), hidden on the title and behind the loading screen.
    //
    // Settings → 채팅 (R64) can turn it off, mask common swear words and change
    // its text size; settings → 조작 can move the key that opens it.
    //
    // Closed: the key that opens it, and new lines floating for a few seconds.
    // Enter opens it on the input line, in the lobby too since R1234 (12-30, the user: "로비에서 엔터로 채팅 활성화 (현재
    // 엔터 누르면 매칭이 돌아감)"); Tab moves 파티 → 팀 → 전체; Enter
    // sends and closes it; Esc or the close button closes it too, so the
    // character moves again at once - that Esc does nothing else, the next one is
    // the settings' or the menu's. In the lobby and a room, where the chat stands all the time, Esc folds it up to its head,
    // typing in it or not (PutAway; 12-30, the user: "채팅이 켜진 상태에서 esc 누르면 채팅이 들어가고 또 한 번 esc를 누르면 그때
    // 설정창이 켜지게"). (Tab held open the match's player list, VoiceHud.)
    //
    // While it is open it holds the keyboard (KeysHeld): the scene's own keys
    // (Enter to start, Esc to leave or for a menu) and the character wait.
    // Steam-agnostic like the rest of this assembly: the runtime connects the log
    // and the call that sends.
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class ChatBox : MonoBehaviour
    {
        // R698 (the user 2026-11-17: "방 화면 채팅"): Room - over the waiting room of a room a player made (the entrance
        // screen in its room layout), bottom left under the seats, with the match chat's look.
        public enum Layout { Hidden, Lobby, Match, Room }

        // Above every scene's HUD (those keep the default, 0) and under the
        // loading screen (100).
        const float SortingOrder = 50f;
        // R698: over the room screen (the entrance screen's panel is 100).
        const float RoomSortingOrder = 110f;
        // Closed, a new line floats this long, the last FadeSeconds of it fading.
        const float RecentSeconds = 8f, FadeSeconds = 2f, NoteSeconds = 3f;
        const int PanelLines = 8, RecentLines = 4;
        // An Enter pressed while the Korean IME still holds a syllable commits it
        // first, so the send waits for the composition to empty, this long at most.
        const int ImeWaitFrames = 30;
        // R1024: 친구 after the three (a Steam friend, FriendChatBook.Partner; the runtime says when it can be used).
        static readonly ChatChannel[] Channels = { ChatChannel.Party, ChatChannel.Team, ChatChannel.All, ChatChannel.Friend };

        static ChatBox current;
        // True while the chat is open, and for a frame after it closes: the Esc or
        // Enter that closed it must not also leave a match or start a game.
        // R862: also while the lobby's friend 1:1 window has the keyboard (FriendChatWindow).
        public static bool KeysHeld => (current != null && current.HoldsKeys) || FriendChatWindow.KeysHeld;
        // A scene with a text field of its own (the lobby's room-number box) says
        // when the chat must stay shut.
        public static Func<bool> Blocker;

        // R1185: whether the lobby shows its chat now (the lobby's own screen, nothing open over it); the lobby's HUD sets it.
        public static Func<bool> LobbyShows;

        // Where the chat is drawn; the runtime sets it every frame.
        public Layout Where { get; set; }
        // R1024: the name of the friend a line on the 친구 channel goes to ("" for none yet), for the input line.
        public Func<string> FriendTarget { get; set; }
        public bool IsOpen => open;

        PanelSettings ownedPanel;
        VisualElement box, panel, recent, closedHint, lines;
        TextField field;
        VisualElement entry;
        Label chip, placeholder, hint, scrolled, closedUnread, closedKey, headText, headUnread, empty;
        MenuMarks.IconMark headFold;
        readonly Dictionary<ChatChannel, Button> tabs = new Dictionary<ChatChannel, Button>();
        readonly Dictionary<ChatChannel, Label> unread = new Dictionary<ChatChannel, Label>();
        // The strips on screen, closed and open. R1166: a line keeps the strip it was first drawn as - every new line used to
        // draw all of them again, and laying the words out is the dear part (the hitch as a line came).
        readonly List<KeyValuePair<ChatEntry, VisualElement>> recentRows = new List<KeyValuePair<ChatEntry, VisualElement>>(),
                                                              panelRows = new List<KeyValuePair<ChatEntry, VisualElement>>();
        readonly List<ChatEntry> wanted = new List<ChatEntry>();

        ChatLog log;
        Func<ChatChannel, bool> canUse;
        Func<ChatChannel, string, string> send;
        ChatChannel channel = ChatChannel.Party;
        Layout lastWhere;
        // The channel the player moved to with Tab, kept while it can be used and
        // the chat stays in the same place.
        bool open, picked, noteError, drawnOpen;
        int panelVersion = -1, recentVersion = -1, settingsVersion = -1, drawnScroll, scroll, submitFrame = -1, releasedFrame = -10;
        ChatChannel drawnChannel;
        float noteUntil, drawnBacking;
        string noteText = "";

        // R1166: the frame a letter key (settings → 조작) opened the chat in; -1 once its letter has been dropped.
        int openedByLetter = -1;
        // R1166: what the input line's words were last made from, so they are made again only when it changes.
        string drawnTarget, drawnLang;
        ChatChannel drawnTargetChannel;
        int drawnLength = -1;

        bool HoldsKeys => open || submitFrame >= 0 || Time.frameCount - releasedFrame <= 1;

        /// <summary>R1236: a result scene is up: its foot (the crowns this match brought) is where the match's chat stands, so it stands over it.</summary>
        public bool OverFoot { get; set; }

        bool InLobby => Where == Layout.Lobby;
        // R1185: the panel stands there all the time, in the lobby and in a room (elsewhere it opens with the key).
        bool Docked => InLobby || Where == Layout.Room;
        bool Folded => InLobby ? folded : Where == Layout.Room && roomFolded;
        // The panel's lines are on the screen.
        bool Reading => open || Docked && !Folded;

        public void Build()
        {
            current = this;
            var root = RuntimePanels.Create(gameObject, Resources.Load<VisualTreeAsset>("ChatHud"),
                                            Resources.Load<ThemeStyleSheet>("NetworkTheme"), null,
                                            new Vector2Int(1280, 720), out ownedPanel);
            if (root == null) return;
            if (ownedPanel != null) ownedPanel.sortingOrder = SortingOrder;
            // The chat covers the screen but must not take the clicks meant for the
            // scene's HUD under it: only its own panel does.
            // R862: a friend's Steam message as it arrives (ChatChannel.Friend), styled in FriendChat.uss.
            var friendStyle = Resources.Load<StyleSheet>("FriendChat");
            if (friendStyle != null) root.styleSheets.Add(friendStyle);
            root.pickingMode = PickingMode.Ignore;
            RuntimePanels.ChatFace(root);   // R1166
            box = root.Q<VisualElement>("chat");
            panel = root.Q<VisualElement>("chat-panel");
            recent = root.Q<VisualElement>("chat-recent");
            closedHint = root.Q<VisualElement>("chat-closed");
            lines = root.Q<VisualElement>("chat-lines");
            field = root.Q<TextField>("chat-field");
            entry = root.Q<VisualElement>("chat-entry");
            chip = root.Q<Label>("chat-channel");
            placeholder = root.Q<Label>("chat-placeholder");
            hint = root.Q<Label>("chat-hint");
            scrolled = root.Q<Label>("chat-scrolled");
            closedUnread = root.Q<Label>("chat-closed-unread");
            closedKey = root.Q<Label>("chat-closed-key");
            if (box == null || panel == null || recent == null || lines == null || field == null)
            { Debug.LogError("[ChessFight] ChatHud.uxml의 이름이 ChatBox와 맞지 않습니다."); box = null; return; }

            // R1166: a friend's name and a mistyped command ("/<size=99>") are shown there too, as written.
            foreach (var label in new[] { placeholder, hint })
                if (label != null) { label.enableRichText = false; label.parseEscapeSequences = false; }

            BuildDock(root);

            foreach (var c in Channels)
            {
                var tab = root.Q<Button>("chat-tab-" + Key(c));
                if (tab == null) continue;
                tab.focusable = false;
                var target = c;
                tab.clicked += () => Pick(target);
                tabs[c] = tab;
                unread[c] = root.Q<Label>("chat-unread-" + Key(c));
            }
            var close = root.Q<Button>("chat-close");
            if (close != null) { close.focusable = false; close.clicked += () => Close(true); }

            field.maxLength = ChatText.MaxLength;
            Wire(field);
            lines.RegisterCallback<WheelEvent>(e => { Scroll(e.delta.y < 0 ? 2 : -2); e.StopPropagation(); });
            Show(box, false);
        }

        // The text field's own setup, for the first one and for each fresh one (R1024, FreshTextField).
        void Wire(TextField f)
        {
            field = f;
            ImeGuard.Watch(f);   // R530: the IME on only while typing here (Korean), off in play
            // Opening the chat again continues a kept line instead of selecting it,
            // so the next key does not wipe it.
            f.selectAllOnFocus = false;
            f.selectAllOnMouseUp = false;
            PadFocus.Text(f, Submit, true, () => Close(false));   // R1237: written by controller too (PadKeyboard)
            // Enter, Tab and Esc belong to the chat. Left to the field, Enter gives
            // up the focus and Tab moves it away. Esc closes here as well as in
            // Update, whichever sees the key first.
            f.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Escape) { Swallow(e); Escaped(); return; }
                // R1166: the field has the keyboard from the frame it opens in, and Unity hands it that frame's keys after
                // Update: with a letter as the chat key, that letter was typed into the line.
                if (openedByLetter == Time.frameCount)
                {
                    if (e.character != '\0') openedByLetter = -1;
                    Swallow(e);
                    return;
                }
                bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.character == '\n' || e.character == '\r';
                if (!enter && e.keyCode != KeyCode.Tab && e.character != '\t') return;
                Swallow(e);
            }, TrickleDown.TrickleDown);
            f.RegisterCallback<NavigationMoveEvent>(Swallow, TrickleDown.TrickleDown);
            f.RegisterCallback<NavigationSubmitEvent>(Swallow, TrickleDown.TrickleDown);
            f.RegisterCallback<NavigationCancelEvent>(e => { Swallow(e); Escaped(); }, TrickleDown.TrickleDown);
        }

        // R1024: after a line is sent or dropped, the next one is typed in a new field (FreshTextField); null while none waits.
        string renewWith;

        void RenewField()
        {
            if (renewWith == null || field == null) return;
            string keep = renewWith;
            renewWith = null;
            if (Typing && field.focusController?.focusedElement is Focusable focused) focused.Blur();
            FreshTextField.Replace(field, keep, Wire);
        }

        public void Connect(ChatLog chatLog, Func<ChatChannel, bool> usable, Func<ChatChannel, string, string> sender)
        {
            log = chatLog; canUse = usable; send = sender;
            DrawAgain();
            heardVersion = -1; heardPrimed = false;
        }

        // R1020 (user 12-05, "채팅 · 1:1 메시지 받음"): a soft ping (MenuSound.Message) when someone else's line arrives while
        // the chat is shown but shut - not for this PC's own lines, notices, a line while it is open (it is in view) or
        // where the chat is not shown (in the lobby a friend's line is LobbyFriendChat's). Lines already in
        // the log when it is connected are only noted. At most one ping a PingGap.
        const float PingGap = .6f;
        int heardVersion = -1;
        bool heardPrimed;
        double heardUpTo = double.NegativeInfinity;
        float pingedAt = -10f;

        void HearNew()
        {
            if (log == null || log.Version == heardVersion) return;
            heardVersion = log.Version;
            bool someone = false;
            double newest = heardUpTo;
            foreach (var e in log.Entries)
            {
                if (e.Time <= heardUpTo) continue;
                if (e.Time > newest) newest = e.Time;
                if (!e.Mine && !e.Notice && (Where != Layout.Lobby || e.Channel != ChatChannel.Friend)) someone = true;
            }
            heardUpTo = newest;
            bool primed = heardPrimed;
            heardPrimed = true;
            if (!primed || !someone || open || Where == Layout.Hidden || !GameSettings.ChatOn
                || NameScreen.Showing || Time.unscaledTime - pingedAt < PingGap) return;
            pingedAt = Time.unscaledTime;
            MenuSound.Play(MenuSound.Kind.Message);
        }

        bool Typing
        {
            get
            {
                var focused = field?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == field || field.Contains(focused));
            }
        }

        void Update()
        {
            if (box == null) return;
            if (!open) RenewField();
            HearNew();
            if (Where != lastWhere)
            {
                lastWhere = Where; picked = false; scroll = 0; roomFolded = false;
                if (ownedPanel != null) ownedPanel.sortingOrder = Where == Layout.Room ? RoomSortingOrder : SortingOrder;
            }
            // No chat over the name screen (R85): it covers the lobby and its field has the keys.
            // The lobby has its chat again since R1185 (the user 12-25: "왼쪽 아래에는 채팅창이 있어야 되는데"; none from 10-17 to then).
            if (Where == Layout.Hidden || log == null || !GameSettings.ChatOn || NameScreen.Showing || InLobby && LobbyShows?.Invoke() != true)
            {
                if (open) Close(false);
                Show(box, false);
                standing = false;
                return;
            }
            box.EnableInClassList("chat-dock", Docked);
            box.EnableInClassList("chat-lobby", InLobby);
            box.EnableInClassList("chat-match", Where == Layout.Match);
            box.EnableInClassList("chat-result", Where == Layout.Match && OverFoot);
            box.EnableInClassList("chat-room", Where == Layout.Room);
            StandInRoom(Where == Layout.Room);
            Show(box, true);
            standing = true;

            bool blocked = Blocked();
            if (open && blocked) Close(false);
            if (Docked) StepDock(blocked);
            if (submitFrame >= 0 && Time.frameCount > submitFrame && (Composition() == "" || Time.frameCount > submitFrame + ImeWaitFrames))
            {
                submitFrame = -1;
                Submit();
            }
            else if (open && submitFrame < 0)
            {
                KeepCaretInside();
                if (LegacyKeys.Down(KeyCode.Escape)) Escaped();
                else if (EnterDown()) submitFrame = Time.frameCount;
                else if (LegacyKeys.Down(KeyCode.Tab)) { channel = ChatText.Next(channel, Usable); picked = true; scroll = 0; }
                // A click elsewhere takes the focus; the chat is still open, so it
                // takes it back for the next key.
                else if (!Docked && !Typing && !MouseHeld()) field.Focus();
            }
            else if (!open && !blocked && Time.frameCount - releasedFrame > 1 && !(InLobby && FriendChatWindow.TakesEnter) && GameSettings.Pressed(GameKey.Chat))
            {
                if (Folded) Fold(false);
                openedByLetter = EnterDown() ? -1 : Time.frameCount;
                OpenPanel();
            }
            Refresh();
        }

        // ---------- the one that stands there (R1185) ----------
        // At the bottom left of the lobby and of a room all the time: what has been said, and the input line under it. A press on that line
        // or the chat's key (Enter; in the lobby too since R1234) begins to type, 보내기 or Enter sends and the next line
        // may follow, a press anywhere else ends it. A press on its head folds it up to the head alone (in the lobby it stands so the next
        // time the game starts too; in a room the head holds the channels while it is out), and so does Esc, for this run only.
        static readonly string FoldKey = SteamEdition.SavedKey("ChessFight.LobbyChatFolded");
        bool folded, roomFolded, talkOn, standing;
        int openedFrame = -10;

        void BuildDock(VisualElement root)
        {
            headText = root.Q<Label>(className: "chat-head-text");
            folded = PlayerPrefs.GetInt(FoldKey, 0) == 1;
            headUnread = root.Q<Label>("chat-head-unread");
            empty = root.Q<Label>("chat-empty");
            root.Q("chat-head-mark")?.Add(Filling(new MenuMarks.IconMark(MenuMarks.Icon.Chat, 2.2f)));
            root.Q("chat-head-fold")?.Add(Filling(headFold = new MenuMarks.IconMark(MenuMarks.Icon.Down, 2.6f)));
            var head = root.Q<Button>("chat-head");
            if (head != null)
            {
                head.focusable = false;
                head.clicked += () =>
                {
                    if (!Docked) return;
                    Fold(!Folded);
                    if (Folded && open) Close(false);
                    MenuSound.Play(Folded ? MenuSound.Kind.Close : MenuSound.Kind.Open);
                };
            }
            var sendButton = root.Q<Button>("chat-send");
            if (sendButton != null)
            {
                sendButton.focusable = false;
                sendButton.clicked += () =>
                {
                    if (!open) OpenPanel();
                    if (ChatText.Clean(field.value ?? "") != "") Submit();
                };
            }
        }

        void Fold(bool up, bool keep = true)
        {
            if (!InLobby) { roomFolded = up; return; }
            folded = up;
            if (keep) PlayerPrefs.SetInt(FoldKey, folded ? 1 : 0);
        }

        /// <summary>Over a room's screen: there it lies over everything of the lobby's, so Esc is its first.</summary>
        public static bool OverRoom => current != null && current.Where == Layout.Room;

        /// <summary>Esc with a chat out on the screen: every chat goes in - the one that stands in the lobby or a room folds up,
        /// the friend 1:1 window shuts. True when there was one; that Esc then opens nothing (NetworkHudView.Shortcuts).</summary>
        public static bool PutAway()
        {
            bool any = FriendChatWindow.PutAway();
            if (current == null || !current.standing || !current.Docked || current.Folded) return any;
            if (current.open) current.Close(true);
            current.Fold(true, false);
            return true;
        }

        // Esc while typing: the line is dropped and the chat goes in.
        void Escaped()
        {
            Close(true);
            if (PutAway()) MenuSound.Play(MenuSound.Kind.Close);
        }

        static VisualElement Filling(VisualElement e) { e.style.flexGrow = 1f; return e; }

        void StepDock(bool blocked)
        {
            if (open)
            {
                if (submitFrame < 0 && Time.frameCount > openedFrame + 3 && !Typing) Close(false);
                return;
            }
            talkOn &= !blocked && !Folded;
            if (blocked) return;
            // (after a sent line only once the new field stands: RenewField)
            if (Typing || talkOn && renewWith == null) { talkOn = false; OpenPanel(); openedFrame = Time.frameCount; }
        }

        void RefreshDock(int waiting)
        {
            box.EnableInClassList("chat-folded", Folded);
            headFold?.Set(Folded ? MenuMarks.Icon.Plus : MenuMarks.Icon.Down);
            Show(headFold, InLobby || Folded);
            if (headUnread != null) Badge(headUnread, Folded ? waiting : 0);
            string title = Loc.T(InLobby ? "파티 채팅" : "방 채팅");
            if (headText != null && headText.text != title) headText.text = title;
            if (!open && !picked)
                channel = !InLobby && Usable(ChatChannel.All) ? ChatChannel.All
                    : Usable(ChatChannel.Party) || !Usable(ChatChannel.Friend) ? ChatChannel.Party : ChatChannel.Friend;
            bool none = panelRows.Count == 0;
            if (empty != null)
            {
                Show(empty, none && !Folded);
                string words = Loc.T(!InLobby ? "방에 들어온 모두와 이야기할 수 있습니다"
                    : Usable(ChatChannel.Party) ? "파티원과 나눈 이야기가 여기에 보입니다" : "친구를 초대하면 여기서 이야기할 수 있습니다");
                if (empty.text != words) empty.text = words;
            }
        }

        // The IME preview inserts at the caret; one left past the end of a cleared line threw
        // ArgumentOutOfRange (startIndex) every frame while composing Korean (11-11).
        void KeepCaretInside()
        {
            int len = (field.value ?? "").Length;
            if (field.cursorIndex > len || field.selectIndex > len) field.SelectRange(len, len);
        }

        void OpenPanel()
        {
            if (!(picked && Usable(channel)))
                channel = Where == Layout.Room
                    // R698: in a room, everyone in the room first.
                    ? (Usable(ChatChannel.All) ? ChatChannel.All : Usable(ChatChannel.Team) ? ChatChannel.Team : ChatChannel.Party)
                    : Where == Layout.Match
                    ? (Usable(ChatChannel.Team) ? ChatChannel.Team : Usable(ChatChannel.All) ? ChatChannel.All : ChatChannel.Party)
                    : (Usable(channel) ? channel : ChatChannel.Party);
            // R1024: with no room channel (the practice yard alone) the 친구 channel may still be there.
            if (!Usable(channel)) channel = ChatText.Next(channel, Usable);
            if (!Usable(channel)) return;
            open = true; scroll = 0;
            KeepCaretInside();
            Refresh();
            // Shown this frame; if it cannot take the focus until laid out, Update
            // hands it over on the next.
            field.Focus();
            PadKeyboard.Ask(field, Submit, true, () => Close(false));   // (by controller only)
        }

        void Close(bool drop)
        {
            // R1024: the field is not cleared here but replaced on the next Update (FreshTextField) - a dropped line with an
            // empty one, a kept line (the chat shut by a covering window) with the same words.
            if (field != null) renewWith = drop ? "" : field.value ?? "";
            PadKeyboard.Shut(field);
            submitFrame = -1;
            if (open) releasedFrame = Time.frameCount;
            open = false;
            if (Typing && field.focusController?.focusedElement is Focusable focused) focused.Blur();
        }

        void Submit()
        {
            if (!open) return;
            string text = field.value ?? "";
            if (ChatText.Clean(text) == "") { Close(true); return; }
            string refused = send?.Invoke(channel, text) ?? Loc.T("채팅에 연결되지 않았어요.");
            if (refused != "") { ShowNote(refused); return; }
            scroll = 0;
            // A sent line closes the chat everywhere, so the keys go back at once (the field is renewed, empty: R1024).
            Close(true);
            talkOn = Docked;   // no keys wait for it there
        }

        void Pick(ChatChannel c)
        {
            if (!open && !Docked || !Usable(c)) return;
            channel = c; picked = true; scroll = 0;
            if (open) field.Focus();
        }

        void Scroll(int by)
        {
            int count = log == null ? 0 : log.In(channel).Count();
            scroll = Mathf.Clamp(scroll + by, 0, Mathf.Max(0, count - 1));
        }

        void ShowNote(string text)
        {
            noteText = text; noteError = true;
            noteUntil = Time.realtimeSinceStartup + NoteSeconds;
        }

        bool Usable(ChatChannel c) => canUse != null && canUse(c);

        // R1147: over a room's screen the chat stands on that screen's own stage (beside 방 나가기), placed and scaled with it
        // at any shape of window; elsewhere the stylesheet places it.
        void StandInRoom(bool on)
        {
            if (on && box.parent != null && LoadingScreenView.FitStage(box.parent.layout.width, box.parent.layout.height, out float left, out float top, out float k))
            {
                inRoom = true;
                box.style.left = left + LoadingScreenView.RoomChatLeft * k;
                box.style.bottom = top + LoadingScreenView.RoomChatBottom * k;
                box.style.scale = new Scale(new Vector2(k, k));
            }
            else if (!on && inRoom)
            {
                inRoom = false;
                box.style.left = StyleKeyword.Null;
                box.style.bottom = StyleKeyword.Null;
                box.style.scale = StyleKeyword.Null;
            }
        }

        bool inRoom;

        static bool Blocked()
        {
            if (SettingsWindow.IsOpen) return true;
            try { return Blocker != null && Blocker(); }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        void Swallow(EventBase e)
        {
            e.StopImmediatePropagation();
            field.focusController?.IgnoreEvent(e);
        }

        // ---------- drawing ----------

        void Refresh()
        {
            float now = Time.realtimeSinceStartup;
            // Settings (R64): text size, the swear filter and the key that opens it.
            if (GameSettings.Version != settingsVersion)
            {
                settingsVersion = GameSettings.Version;
                DrawAgain();
                for (int i = 0; i < 3; i++) box.EnableInClassList("chat-size-" + i, GameSettings.ChatSize == i);
                if (closedKey != null) closedKey.text = GamePad.Showing ? GamePad.NameOf(GameKey.Chat) : GameSettings.KeyName(GameSettings.Key(GameKey.Chat));
            }
            // R674, settings → 채팅 배경 진하기: a dark backing behind the match chat (clear at 0, as before).
            float backing = Where == Layout.Match ? GameSettings.ChatBacking : 0f;
            if (!Mathf.Approximately(backing, drawnBacking))
            {
                drawnBacking = backing;
                DrawAgain();
                if (panel != null)
                    panel.style.backgroundColor = backing > 0f ? new StyleColor(Backing(backing)) : new StyleColor(StyleKeyword.Null);
            }
            if (open && !Usable(channel)) channel = ChatText.Next(channel, Usable);
            Show(panel, open || Docked);
            Show(recent, !open && !Docked);
            Show(closedHint, !open && !Docked);

            int waiting = 0;
            foreach (var c in Channels)
            {
                // R1024: a friend's lines show on every tab, so the open panel has read them whichever tab is chosen.
                if (Reading && (c == channel || c == ChatChannel.Friend)) log.MarkRead(c);
                int count = Usable(c) && Hears(c) ? log.Unread(c) : 0;
                waiting += count;
                if (tabs.TryGetValue(c, out var tab))
                {
                    tab.EnableInClassList("chat-tab-on", c == channel);
                    tab.SetEnabled(Usable(c));
                }
                if (unread.TryGetValue(c, out var badge) && badge != null) Badge(badge, c == channel ? 0 : count);
            }
            if (closedUnread != null) Badge(closedUnread, open ? 0 : waiting);

            if (open || Docked) RefreshEntry(now);
            if (scrolled != null) Show(scrolled, open && scroll > 0);
            if (Docked) RefreshDock(waiting);

            if (Reading && (log.Version != panelVersion || channel != drawnChannel || scroll != drawnScroll || !drawnOpen))
            {
                panelVersion = log.Version; drawnChannel = channel; drawnScroll = scroll;
                DrawPanel();
            }
            drawnOpen = Reading;
            if (log.Version != recentVersion) { recentVersion = log.Version; DrawRecent(); }
            if (!open && !Docked) Fade(now);
        }

        // The input line: whose it is, what it says while empty, and the letters used.
        void RefreshEntry(float now)
        {
            if (chip != null)
            {
                chip.text = Loc.T(ChatText.Label(channel));
                foreach (var c in Channels) chip.EnableInClassList(ChipClass[(int)c], c == channel);
            }
            // The input line is a strip of the channel it goes to.
            if (entry != null) foreach (var c in Channels) entry.EnableInClassList(LineClass[(int)c], c == channel);
            if (placeholder != null)
            {
                string target = channel == ChatChannel.Friend ? FriendTarget?.Invoke() ?? "" : "";
                if (target != drawnTarget || channel != drawnTargetChannel || Loc.Lang != drawnLang)
                {
                    drawnTarget = target; drawnTargetChannel = channel; drawnLang = Loc.Lang;
                    // R1024: the 친구 channel names the friend ("캐슬링님에게 말하기"), or how to reach one when nobody is talked to yet.
                    placeholder.text = channel != ChatChannel.Friend ? Loc.F("{0}에 말하기", Loc.T(ChatText.Label(channel)))
                        : target != "" ? Loc.F("{0}님에게 말하기", target) : Loc.T("/w 친구이름 할 말, /? 명령어 보기");
                }
                Show(placeholder, string.IsNullOrEmpty(field.value));
            }
            bool error = noteError && now < noteUntil;
            if (!error) noteError = false;
            if (hint != null)
            {
                // The letters used. R1007 (user 12-05: "채팅 안내문 지워줘"): no key line ("Tab 채널 · Enter 보내기 · Esc
                // 닫기") and no "입력 중 · 이동 멈춤" note under the panel any more.
                int length = error ? -1 : (field.value ?? "").Length;
                if (error) hint.text = noteText;
                else if (length != drawnLength) hint.text = length + "/" + ChatText.MaxLength;
                drawnLength = length;
                hint.EnableInClassList("chat-note-error", error);
                Show(hint, open || error);
            }
        }

        // Every strip anew (the settings, the log or the backing changed: how a strip looks, not which there are).
        void DrawAgain()
        {
            panelVersion = recentVersion = -1;
            lines?.Clear(); panelRows.Clear();
            recent?.Clear(); recentRows.Clear();
        }

        // The open panel: the chosen channel's lines, the same strips as closed.
        void DrawPanel()
        {
            // R862: a friend's lines show whichever channel is chosen; R1024: the 친구 channel shows those alone.
            wanted.Clear();
            int skip = scroll;
            for (int i = log.Entries.Count - 1; i >= 0 && wanted.Count < PanelLines; i--)
            {
                var e = log.Entries[i];
                if ((e.Channel == channel || e.Channel == ChatChannel.Friend) && Shown(e) && skip-- <= 0) wanted.Insert(0, e);
            }
            Place(lines, panelRows, false);
        }

        // Closed: the newest lines of every channel, each fading on its own.
        void DrawRecent()
        {
            wanted.Clear();
            var all = log.Entries;
            for (int i = Mathf.Max(0, all.Count - RecentLines); i < all.Count; i++)
                if ((Usable(all[i].Channel) || all[i].Channel == ChatChannel.Friend) && Shown(all[i])) wanted.Add(all[i]);
            Place(recent, recentRows, true);
        }

        // Puts the wanted lines in `parent`, in order: strips still wanted stay as they are, the others go, new ones are made.
        void Place(VisualElement parent, List<KeyValuePair<ChatEntry, VisualElement>> rows, bool floating)
        {
            for (int i = rows.Count - 1; i >= 0; i--)
                if (!wanted.Contains(rows[i].Key)) { rows[i].Value.RemoveFromHierarchy(); rows.RemoveAt(i); }
            // The log only grows at its end, so the strips kept are in the wanted order already.
            for (int i = 0; i < wanted.Count; i++)
            {
                if (i < rows.Count && rows[i].Key == wanted[i]) continue;
                var row = Row(wanted[i]);
                if (floating)
                {
                    row.AddToClassList("chat-recent-line");
                    if (drawnBacking > 0f) row.style.backgroundColor = Backing(drawnBacking);
                }
                parent.Insert(i, row);
                rows.Insert(i, new KeyValuePair<ChatEntry, VisualElement>(wanted[i], row));
            }
        }

        void Fade(float now)
        {
            foreach (var pair in recentRows)
            {
                float alpha = Mathf.Clamp01((RecentSeconds - (now - (float)pair.Key.Time)) / FadeSeconds);
                pair.Value.style.opacity = alpha;
                pair.Value.style.display = alpha > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        // One strip: the channel's colour on the left edge (no "[팀]" and no line number since 10-31),
        // gold for my own lines, the name, the words.
        VisualElement Row(ChatEntry e)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("chat-line");
            row.AddToClassList("chat-line-" + Key(e.Channel));
            if (e.Notice) { row.AddToClassList("chat-line-notice"); row.Add(Text(e.Text, "chat-notice")); return row; }
            if (e.Mine) row.AddToClassList("chat-line-me");
            // R862: "친구" before a friend's name (a Steam friend message, not a line of this room).
            if (e.Channel == ChatChannel.Friend) row.Add(Text(Loc.T("친구"), "chat-friend-tag"));
            // The Steam name the line came from (R792: another player's as "플레이어 N" while streamer mode hides names - a
            // line kept from before it was turned on too; the view redraws on any settings change).
            // R1024: a line this player sent to a friend reads "→ 친구 이름".
            var name = e.Channel == ChatChannel.Friend && e.Mine && e.To != 0
                ? Text("→ " + StreamerMode.Name(e.To, e.ToName, false), "chat-name")
                : Text(e.Mine || e.Sender == 0 ? e.Name : StreamerMode.Name(e.Sender, e.Name, false), "chat-name");
            name.AddToClassList("chat-name-" + Key(e.Channel));
            if (e.Mine) name.AddToClassList("chat-name-me");
            row.Add(name);
            // 11-28: the words tinted by channel too, so party / team / everyone lines (mine included) read apart.
            var words = Text(GameSettings.Filter(e.Text), "chat-text");
            words.AddToClassList("chat-text-" + Key(e.Channel));
            row.Add(words);
            return row;
        }

        // Players type these and pick their Steam names: shown as written, never
        // read as markup such as <size=200>.
        static Label Text(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false, parseEscapeSequences = false };
            label.AddToClassList(style);
            return label;
        }

        static void Badge(Label badge, int count)
        {
            // Set every frame: made into words only when it changes.
            if (!(badge.userData is int drawn) || drawn != count) { badge.userData = count; badge.text = count > 99 ? "99+" : count.ToString(); }
            badge.style.display = count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static string Key(ChatChannel c) => c == ChatChannel.Party ? "party" : c == ChatChannel.Team ? "team" : c == ChatChannel.Friend ? "friend" : "all";

        static readonly string[] ChipClass = Enumerable.Range(0, 4).Select(c => "chat-chip-" + Key((ChatChannel)c)).ToArray();
        static readonly string[] LineClass = Enumerable.Range(0, 4).Select(c => "chat-line-" + Key((ChatChannel)c)).ToArray();

        // R674, settings → 채팅 받기: the channels whose lines from others are shown (my own lines and notices always are).
        static bool Hears(ChatChannel c) =>
            GameSettings.ChatFrom == 0 || c == ChatChannel.Party || c == ChatChannel.Friend || (GameSettings.ChatFrom == 1 && c == ChatChannel.Team);

        static bool Shown(ChatEntry e) => e.Mine || e.Notice || Hears(e.Channel);

        static Color Backing(float amount) => new Color(0f, 0f, 0f, .75f * amount);

        static void Show(VisualElement element, bool show)
        {
            if (element != null) element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static bool EnterDown() => LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter);

        static bool MouseHeld()
        {
            try { return Input.GetMouseButton(0) || Input.GetMouseButton(1); }
            catch (InvalidOperationException) { return false; }
        }

        static string Composition()
        {
            try { return Input.compositionString ?? ""; }
            catch (InvalidOperationException) { return ""; }
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            if (ownedPanel != null) Destroy(ownedPanel);
        }
    }
}
