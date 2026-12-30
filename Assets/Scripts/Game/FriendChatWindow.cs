using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R862 (the user 2026-11-27: "로비 친구 탭에서 친구를 눌러 파티 없이 1:1 대화"; Docs/Architecture/UI.md "친구 1:1 대화"):
    // the 1:1 chat with one Steam friend over the lobby. A friend's "대화" button in the friends card opens it; it
    // stands left of that card while the card is open and at the right edge once the card closes. It shows one
    // conversation (Core FriendChatBook, kept for the run by the runtime), the friend's lines on the left, mine on
    // the right; Enter sends, Esc or ✕ closes it. The conversation on screen is read as lines come.
    //
    // Steam-agnostic like the rest of this assembly: the lobby (LobbyBootstrap) connects the book, the names and the
    // call that sends (Network/SteamFriendChat, a Steam friend message). While its line has the keyboard it holds the
    // keys (KeysHeld, folded into ChatBox.KeysHeld), so the lobby's Enter / Esc / F wait.
    [DisallowMultipleComponent]
    public sealed class FriendChatWindow : MonoBehaviour
    {
        // Over the lobby HUD (0) and the name screen (20), under the chat box (50) and the loading screen (100).
        const float SortingOrder = 40f;
        const int PanelLines = 11;
        const float NoteSeconds = 3f;
        // R999: lines from one side this close together read as one run (only the last shows the time).
        const double RunSeconds = 180;
        // The letter count shows only this close to the limit.
        const int CountFrom = 20;
        // As in the chat box: an Enter pressed while the IME still holds a syllable waits for it, this long at most.
        const int ImeWaitFrames = 30;

        static FriendChatWindow current;
        public static bool KeysHeld => current != null && current.HoldsKeys;
        // R1234: open on the screen, Enter is its own (it takes the line up again), not the lobby's chat's (ChatBox).
        public static bool TakesEnter => current != null && current.open && !current.Covered;

        // The lobby's say: whether it may show now (the play tab, not matching), and whether the friends card is open.
        public bool Allowed { get; set; } = true;
        public bool BesideFriends { get; set; }
        // R999 (the user: "UI가 겹쳐 보여"): how far up from the screen's bottom the window ends - over the lobby's
        // mode and size plates (NetworkHudView.SideCardsBottom), in panel units (both panels are 1280 x 720).
        public float BottomGap { get; set; } = 220f;
        // The friend this window talks to (0 while shut).
        public ulong Friend => open ? friend : 0;
        public bool IsOpen => open;

        PanelSettings ownedPanel;
        VisualElement window, lines, avatar, dot, entry;
        Label letter, nameLabel, stateLabel, placeholder, hint, scrolled;
        TextField field;

        FriendChatBook book;
        Func<ulong, string> realName, stateOf;
        Func<ulong, FriendPresence> presenceOf;
        Func<ulong, string, string> send;
        ulong friend;
        bool open, noteError;
        // Frames left to hand the line the keyboard once the window shows (a hidden field cannot take it).
        int focusFrames;
        int drawnVersion = -1, drawnStreamer = -1, settingsVersion = -1, scroll, drawnScroll = -1, submitFrame = -1, releasedFrame = -10;
        ulong drawnFriend;
        float noteUntil;
        string noteText = "";

        bool HoldsKeys => (open && (Typing || submitFrame >= 0 || (focusFrames > 0 && !Covered))) || Time.frameCount - releasedFrame <= 1;

        public void Build()
        {
            current = this;
            var root = RuntimePanels.Create(gameObject, Resources.Load<VisualTreeAsset>("FriendChatHud"),
                                            Resources.Load<ThemeStyleSheet>("NetworkTheme"), null,
                                            new Vector2Int(1280, 720), out ownedPanel);
            if (root == null) return;
            if (ownedPanel != null) ownedPanel.sortingOrder = SortingOrder;
            RuntimePanels.WholeWords(ownedPanel);
            RuntimePanels.ChatFace(root);   // R1166: no hitch as a line comes
            var sheet = Resources.Load<StyleSheet>("FriendChat");
            if (sheet != null) root.styleSheets.Add(sheet);
            else Debug.LogError("[ChessFight] Resources/FriendChat.uss를 불러오지 못했습니다.");
            // Over the whole screen, but only the window takes clicks: the lobby under it keeps the rest.
            root.pickingMode = PickingMode.Ignore;
            window = root.Q<VisualElement>("fc-window");
            lines = root.Q<VisualElement>("fc-lines");
            avatar = root.Q<VisualElement>("fc-avatar");
            dot = root.Q<VisualElement>("fc-dot");
            entry = root.Q<VisualElement>("fc-entry");
            letter = root.Q<Label>("fc-letter");
            nameLabel = root.Q<Label>("fc-name");
            stateLabel = root.Q<Label>("fc-state");
            placeholder = root.Q<Label>("fc-placeholder");
            hint = root.Q<Label>("fc-hint");
            scrolled = root.Q<Label>("fc-scrolled");
            field = root.Q<TextField>("fc-field");
            if (window == null || lines == null || field == null)
            { Debug.LogError("[ChessFight] FriendChatHud.uxml의 이름이 FriendChatWindow와 맞지 않습니다."); window = null; return; }
            // Names are players' own: shown as written, never read as markup (R1166: the line's "○○님에게 보내기" too).
            foreach (var label in new[] { letter, nameLabel, placeholder, hint })
                if (label != null) { label.enableRichText = false; label.parseEscapeSequences = false; }

            var close = root.Q<Button>("fc-close");
            if (close != null) { close.focusable = false; close.clicked += () => { MenuSound.Play(MenuSound.Kind.Close); Close(); }; }
            var sendButton = root.Q<Button>("fc-send");
            if (sendButton != null) { sendButton.focusable = false; sendButton.clicked += () => { if (open) submitFrame = Time.frameCount; }; }

            field.maxLength = ChatText.MaxLength;
            Wire(field);
            lines.RegisterCallback<WheelEvent>(e => { Scroll(e.delta.y < 0 ? 2 : -2); e.StopPropagation(); });
            float rolled = 0f;
            PadFocus.Scroller(lines, by => { rolled -= by / RollLine; int whole = (int)rolled; if (whole == 0) return; rolled -= whole; Scroll(whole); });
            Show(window, false);
        }
        const float RollLine = 26f;   // the panel's units the right stick rolls to one line

        // The text field's own setup, for the first one and each fresh one after a sent line (R1024, FreshTextField).
        void Wire(TextField f)
        {
            field = f;
            ImeGuard.Watch(f);   // the IME on only while typing here (Korean), as in the chat box
            FieldCaret.Attach(f, new Color(1f, .863f, .596f));
            f.selectAllOnFocus = false;
            f.selectAllOnMouseUp = false;
            PadFocus.Text(f, () => { if (open) submitFrame = Time.frameCount; }, true);   // R1237: written by controller too (PadKeyboard)
            // Enter and Esc belong to the window (left to the field, Enter gives up the focus).
            f.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Escape) { Swallow(e); Escaped(); return; }
                bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.character == '\n' || e.character == '\r';
                if (enter || e.keyCode == KeyCode.Tab || e.character == '\t') Swallow(e);
            }, TrickleDown.TrickleDown);
            f.RegisterCallback<NavigationMoveEvent>(Swallow, TrickleDown.TrickleDown);
            f.RegisterCallback<NavigationSubmitEvent>(Swallow, TrickleDown.TrickleDown);
            f.RegisterCallback<NavigationCancelEvent>(e => { Swallow(e); Escaped(); }, TrickleDown.TrickleDown);
        }

        // realName: a friend's Steam name (the window shows "플레이어 N" itself under streamer mode, R792);
        // stateOf: the line under it ("이 게임 중", "오프라인"); send: "" once a line is on its way, else why not;
        // presence: for the avatar's tone and dot (R999), offline while unknown.
        public void Connect(FriendChatBook chatBook, Func<ulong, string> names, Func<ulong, string> states, Func<ulong, string, string> sender,
                            Func<ulong, FriendPresence> presence = null)
        {
            book = chatBook; realName = names; stateOf = states; send = sender; presenceOf = presence;
            drawnVersion = -1;
        }

        public void Open(ulong id)
        {
            if (window == null || id == 0) return;
            if (open && friend == id) { field.Focus(); return; }
            if (friend != id) { FreshTextField.Replace(field, "", Wire); scroll = 0; }
            friend = id; open = true; noteError = false;
            drawnVersion = -1;
            focusFrames = 3;
            PadFocus.To(field);
        }

        // Esc while typing here: every chat on the screen goes in, so that the next Esc is the settings' (ChatBox.PutAway).
        void Escaped()
        {
            if (!open) return;
            MenuSound.Play(MenuSound.Kind.Close);
            ChatBox.PutAway();
        }

        /// <summary>Shuts the window if it is on the screen; true when it was.</summary>
        public static bool PutAway()
        {
            if (!TakesEnter) return false;
            current.Close();
            return true;
        }

        public void Close()
        {
            submitFrame = -1;
            if (open) releasedFrame = Time.frameCount;
            open = false;
            if (book != null) book.Viewing = 0;
            if (Typing && field.focusController?.focusedElement is Focusable focused) focused.Blur();
            Show(window, false);
        }

        bool Typing
        {
            get
            {
                var focused = field?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == field || field.Contains(focused));
            }
        }

        bool Covered => !Allowed || NameScreen.Showing || SettingsWindow.IsOpen || SceneTransition.Busy;

        void Update()
        {
            if (window == null || book == null) return;
            if (!open) { Show(window, false); return; }
            if (Covered)
            {
                // Shut for now, the conversation kept: what arrives meanwhile counts as unread.
                book.Viewing = 0;
                if (Typing && field.focusController?.focusedElement is Focusable focused) focused.Blur();
                submitFrame = -1;
                Show(window, false);
                return;
            }
            Show(window, true);
            window.EnableInClassList("fc-beside", BesideFriends);
            window.style.bottom = BottomGap;
            book.Viewing = friend;
            book.MarkRead(friend);
            // R1135: Enter with the line not in hand takes it up again (the lobby's chat leaves it Enter meanwhile: TakesEnter).
            if (focusFrames == 0 && submitFrame < 0 && !Typing && (LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter))) focusFrames = 3;
            if (focusFrames > 0) { focusFrames--; if (Typing) focusFrames = 0; else field.Focus(); }

            if (submitFrame >= 0 && Time.frameCount > submitFrame && (Composition() == "" || Time.frameCount > submitFrame + ImeWaitFrames))
            {
                submitFrame = -1;
                Submit();
            }
            else if (Typing && submitFrame < 0)
            {
                KeepCaretInside();
                if (LegacyKeys.Down(KeyCode.Escape)) { Escaped(); return; }
                if (LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter)) submitFrame = Time.frameCount;
            }
            Refresh();
        }

        void KeepCaretInside()
        {
            int len = (field.value ?? "").Length;
            if (field.cursorIndex > len || field.selectIndex > len) field.SelectRange(len, len);
        }

        void Submit()
        {
            if (!open) return;
            string text = field.value ?? "";
            if (ChatText.Clean(text) == "") return;
            string refused = send?.Invoke(friend, text) ?? Loc.T("채팅에 연결되지 않았어요.");
            if (refused != "") { ShowNote(refused); return; }
            scroll = 0;
            // R1024: a new, empty field instead of clearing this one under the IME (FreshTextField: "한 글자 밖에 안쳐지는
            // 버그"); it takes the keyboard over the next frames, as when the window opens.
            if (Typing && field.focusController?.focusedElement is Focusable focused) focused.Blur();
            FreshTextField.Replace(field, "", Wire);
            focusFrames = 3;
        }

        void Scroll(int by)
        {
            int count = book == null ? 0 : book.Lines(friend).Count;
            scroll = Mathf.Clamp(scroll + by, 0, Mathf.Max(0, count - 1));
        }

        void ShowNote(string text)
        {
            noteText = text; noteError = true;
            noteUntil = Time.realtimeSinceStartup + NoteSeconds;
        }

        void Swallow(EventBase e)
        {
            e.StopImmediatePropagation();
            field.focusController?.IgnoreEvent(e);
        }

        // ---------- drawing ----------

        void Refresh()
        {
            if (GameSettings.Version != settingsVersion)
            {
                settingsVersion = GameSettings.Version;
                drawnVersion = -1;
                for (int i = 0; i < 3; i++) window.EnableInClassList("fc-size-" + i, GameSettings.ChatSize == i);
            }
            string shownName = StreamerMode.Name(friend, realName?.Invoke(friend) ?? "", false);
            if (nameLabel != null) nameLabel.text = shownName;
            if (letter != null) letter.text = string.IsNullOrEmpty(shownName) ? "?" : shownName.Substring(0, 1);
            var presence = presenceOf != null ? presenceOf(friend) : FriendPresence.Online;
            if (avatar != null) avatar.style.backgroundColor = NetworkHudView.AvatarColor(friend, presence);
            if (dot != null)
            {
                dot.EnableInClassList("dot-ingame", presence == FriendPresence.InGame);
                dot.EnableInClassList("dot-online", presence == FriendPresence.Online);
                dot.EnableInClassList("dot-away", presence == FriendPresence.Away);
                dot.EnableInClassList("dot-off", presence == FriendPresence.Offline);
            }
            if (stateLabel != null)
            {
                stateLabel.text = stateOf?.Invoke(friend) ?? "";
                stateLabel.EnableInClassList("fc-state-ingame", presence == FriendPresence.InGame);
            }
            entry?.EnableInClassList("fc-entry-on", Typing);
            if (placeholder != null)
            {
                placeholder.text = Loc.F("{0}님에게 보내기", shownName);
                Show(placeholder, string.IsNullOrEmpty(field.value));
            }
            float now = Time.realtimeSinceStartup;
            bool error = noteError && now < noteUntil;
            if (!error) noteError = false;
            if (hint != null)
            {
                int length = (field.value ?? "").Length;
                hint.text = error ? noteText : length >= ChatText.MaxLength - CountFrom ? $"{length}/{ChatText.MaxLength}" : "";
                hint.EnableInClassList("fc-hint-error", error);
            }
            if (scrolled != null) Show(scrolled, scroll > 0);
            if (book.Version != drawnVersion || friend != drawnFriend || scroll != drawnScroll || StreamerMode.Version != drawnStreamer)
            {
                drawnVersion = book.Version; drawnFriend = friend; drawnScroll = scroll; drawnStreamer = StreamerMode.Version;
                DrawLines();
            }
        }

        void DrawLines()
        {
            lines.Clear();
            var all = book.Lines(friend);
            if (all.Count == 0)
            {
                // R999: the one thing worth saying before the first line (was a cheerful invitation plus a line
                // about Steam always on top of the window).
                lines.Add(Text(Loc.T("메시지는 Steam 친구 채팅으로 전달됩니다"), "fc-empty"));
                return;
            }
            int end = Mathf.Max(0, all.Count - scroll), start = Mathf.Max(0, end - PanelLines);
            for (int i = start; i < end; i++)
            {
                bool run = i > start && SameRun(all[i - 1], all[i]);
                bool last = i == end - 1 || !SameRun(all[i], all[i + 1]);
                lines.Add(Row(all[i], run, last));
            }
        }

        static bool SameRun(FriendChatLine a, FriendChatLine b) => a.Mine == b.Mine && b.Time - a.Time < RunSeconds;

        // One line: a bubble (mine on the right, theirs on the left); a line that follows one from the same side
        // sits close to it, and only the last of such a run carries the clock time.
        VisualElement Row(FriendChatLine line, bool run, bool last)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("fc-line");
            if (line.Mine) row.AddToClassList("fc-line-me");
            if (run) row.AddToClassList("fc-line-run");
            var bubble = new VisualElement { pickingMode = PickingMode.Ignore };
            bubble.AddToClassList("fc-bubble");
            // Settings → 채팅 → 욕설 가리기, as in the chat box. R1024 (12-07 build test: "본인한텐 필터 안된 것 처럼 보임"):
            // this player's own words too - the friend sees them masked, so the sender should as well.
            bubble.Add(Text(GameSettings.Filter(line.Text), "fc-text"));
            row.Add(bubble);
            if (last)
            {
                var at = DateTime.Now.AddSeconds(line.Time - Time.realtimeSinceStartup);
                row.Add(Text(at.ToString("HH:mm"), "fc-time"));
            }
            return row;
        }

        // Typed by players: shown as written, never read as markup.
        static Label Text(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false, parseEscapeSequences = false };
            label.AddToClassList(style);
            return label;
        }

        static void Show(VisualElement element, bool show)
        {
            if (element != null) element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static string Composition()
        {
            try { return Input.compositionString ?? ""; }
            catch (InvalidOperationException) { return ""; }
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            if (book != null) book.Viewing = 0;
            if (ownedPanel != null) Destroy(ownedPanel);
        }
    }
}
