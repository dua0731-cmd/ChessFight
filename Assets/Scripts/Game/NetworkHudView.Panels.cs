using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1129: the approved lobby's right-hand panels (05_Claude_UI_Handoff 13_Friends, 18_Settings, 19_Profile) and the
    // lobby's 파티 채팅 (17_Chat). One side panel at a time, under the top bar (its buttons open, switch and shut them);
    // the chat sits bottom left and may be open beside one. Sizes are the 1920 mockup's (D).
    //   - 친구와 파티: the party (the lineup's names), the friends online (the bootstrap's Steam snapshot, pushed while this
    //     is open: FriendsOpen) with 파티 초대 and 대화 (R862's 1:1 chat in the mockup's 룸 초대 place - this game has no
    //     social room), the mockup's note, and the old friend card's own actions kept under it: Steam 초대, 파티 번호 복사,
    //     번호로 참가, 파티 나가기.
    //   - 설정: the four lobby switches (LobbyPrefs), then 전체 설정 (the game's settings window, as Esc) and the version.
    //   - 내 프로필: the name (이름 바꾸기, the old profile button's Rename) and the party; 장착 중 from the shop's sample
    //     goods (LobbySample, marked so), and 보유 아이템 보기 (the shop, 보유만 보기).
    public sealed partial class NetworkHudView
    {
        enum LbSide { None, Profile, Social, Settings }

        LbSide lbSide;
        VisualElement lbSidePanel, lbSocialBody, lbSettingsBody, lbProfileBody;
        Label lbSideTitle;

        // 친구와 파티
        Label lbPartyHead, lbPartyNames, lbSocialNote, lbFriendPageText;
        VisualElement lbFriendRows, lbFriendPager;
        Button lbFriendPrev, lbFriendNext, lbSteamInviteBtn, lbCopyPartyBtn, lbJoinCodeBtn, lbLeavePartyBtn;
        readonly List<Button> lbFriendButtons = new List<Button>();
        int lbFriendPage;
        const int FriendsPerSidePage = 2;

        // 설정
        readonly List<(Button button, Label words, string key, bool fallback)> lbSwitches = new List<(Button, Label, string, bool)>();
        Label lbVersionText;

        // 내 프로필
        Label lbProfName, lbProfParty;
        VisualElement lbWornRows;
        int lbWornDrawn = -1;

        // 파티 채팅
        VisualElement lbChatPanel, lbChatLines;
        TextField lbChatField;
        Button lbChatSendBtn;
        Label lbChatTitle;
        int lbChatDrawn = -1, lbChatSubmitFrame = -1;
        // An Enter pressed while the Korean IME still holds a syllable commits it first (ChatBox's ImeWaitFrames).
        const int ChatImeWaitFrames = 30;

        static readonly Color SideInk = SlantBox.Hex(0x0C1730);

        bool SideOpen => lbSide != LbSide.None;
        bool SideIs(LbSide side) => lbSide == side;
        bool LobbyChatOpen => lbChatPanel != null && Visible(lbChatPanel);
        bool LobbyChatTyping
        {
            get
            {
                var focused = lbChatField?.panel?.focusController.focusedElement as VisualElement;
                return focused != null && (focused == lbChatField || lbChatField.Contains(focused));
            }
        }

        // ---------- build ----------

        void BuildSidePanels()
        {
            if (lobbyRoot == null || lbSidePanel != null) return;
            lbSidePanel = Element("lb-side", null, PickingMode.Position);
            lbSidePanel.style.width = D(1920f - 1328.64f);   // anchored right (.lb-side), so a 21:9 screen keeps it at the edge
            lbSidePanel.style.top = D(141.11f);
            lbSidePanel.style.paddingLeft = D(41.27f);
            lbSidePanel.style.paddingRight = D(52f);
            lbSidePanel.style.backgroundImage = new StyleBackground(MenuArt.Ramp(false, (0f, SlantBox.Hex(0x152651)), (1f, SlantBox.Hex(0x0F1A38))));
            var head = Element("lb-side-head", lbSidePanel);
            lbSideTitle = Text("", "lb-side-title", head);
            var close = Pressable("", "lb-side-close snd-close", head, CloseSides);
            close.name = "lb-side-close";
            Icon("close", close, D(34f));

            lbSocialBody = Element("lb-side-body", lbSidePanel);
            BuildSocial(lbSocialBody);
            lbSettingsBody = Element("lb-side-body", lbSidePanel);
            BuildSettingsBody(lbSettingsBody);
            lbProfileBody = Element("lb-side-body", lbSidePanel);
            BuildProfileBody(lbProfileBody);

            BuildChatPanel();
            foreach (var part in new[] { lbSidePanel, lbChatPanel })
            {
                LobbyArt.Type(part);
                LobbyArt.Lean(part, 0);
            }
            // Over the pages and the mode page, under the code window, the toast and the guided tour.
            int under = codeModal != null && codeModal.parent == lobbyRoot ? lobbyRoot.IndexOf(codeModal) : -1;
            if (under >= 0) { lobbyRoot.Insert(under, lbChatPanel); lobbyRoot.Insert(under, lbSidePanel); }
            else { lobbyRoot.Add(lbSidePanel); lobbyRoot.Add(lbChatPanel); }
            Show(lbSidePanel, false);
            Show(lbChatPanel, false);
        }

        void BuildSocial(VisualElement body)
        {
            var party = Element("lb-side-block", body);
            lbPartyHead = Text("", "lb-side-small", party);
            lbPartyNames = Text("", "lb-side-name", party);
            Text(Loc.T("접속한 친구"), "lb-side-section", body);
            lbFriendRows = Element("lb-friend-rows", body);
            lbFriendPager = Element("lb-friend-pager", body);
            lbFriendPrev = Pressable("", "lb-pager-btn snd-page", lbFriendPager, () => TurnFriendPage(-1));
            Icon("chevron", lbFriendPrev, D(26f)).AddToClassList("lb-flip");
            lbFriendPageText = Text("1 / 1", "lb-pager-text", lbFriendPager);
            lbFriendNext = Pressable("", "lb-pager-btn snd-page", lbFriendPager, () => TurnFriendPage(1));
            Icon("chevron", lbFriendNext, D(26f));
            lbSocialNote = Text("", "lb-side-note", body);

            Element("grow", body);
            var tools = Element("lb-side-tools", body);
            lbSteamInviteBtn = Pressable(Loc.T("Steam으로 초대"), "lb-side-tool snd-open", tools, () => SteamOverlayInvite?.Invoke());
            lbCopyPartyBtn = Pressable(Loc.T("파티 번호 복사"), "lb-side-tool snd-confirm", tools, () => CopyParty?.Invoke());
            lbJoinCodeBtn = Pressable(Loc.T("번호로 참가"), "lb-side-tool snd-open", tools, () => Open(codeModal));
            lbLeavePartyBtn = Pressable(Loc.T("파티 나가기"), "lb-side-tool snd-close", tools, () => LeaveParty?.Invoke());
        }

        void BuildSettingsBody(VisualElement body)
        {
            Text(Loc.T("로비 표시"), "lb-side-section", body);
            AddSwitch(body, Loc.T("기물 이름표"), LobbyPrefs.PlatesKey, true);
            AddSwitch(body, Loc.T("채팅 키 안내"), LobbyPrefs.KeyHintsKey, false);
            AddSwitch(body, Loc.T("모드 그림"), LobbyPrefs.ModeArtKey, true);
            AddSwitch(body, Loc.T("상단 메뉴 전환 효과"), LobbyPrefs.TabSlideKey, true);
            Element("grow", body);
            var all = Pressable("", "lb-side-wide lb-side-plain snd-open", body, () => { CloseSides(); SettingsWindow.Open(); });
            all.name = "lb-all-settings";
            Text(Loc.T("전체 설정"), "lb-side-wide-text", all);
            Icon("chevron", all, D(26f));
            lbVersionText = Text("", "lb-side-version", body);
        }

        void AddSwitch(VisualElement body, string words, string key, bool fallback)
        {
            var row = Element("lb-switch-row", body);
            Text(words, "lb-switch-words", row);
            Button button = null;
            button = Pressable("", "lb-switch snd-toggle", row, () =>
            {
                GameSettings.SetBool(key, !GameSettings.Bool(key, fallback));   // GameSettings.Changed redraws the lobby
                RenderSwitches();
            });
            var label = Text("", "lb-switch-text", button);
            lbSwitches.Add((button, label, key, fallback));
        }

        void BuildProfileBody(VisualElement body)
        {
            var me = Element("lb-prof-me", body);
            var face = Element("lb-img lb-prof-face", me);
            face.style.backgroundImage = new StyleBackground(LobbyArt.Get("piece0"));
            var words = Element("lb-prof-words", me);
            lbProfName = Text("", "lb-side-name", words);
            lbProfParty = Text("", "lb-side-small", words);
            var rename = Pressable(Loc.T("이름 바꾸기"), "lb-side-tool lb-prof-rename snd-open", me, () => { CloseSides(); Rename?.Invoke(); });
            rename.name = "lb-rename";

            var heading = Element("lb-side-section-row", body);
            Text(Loc.T("장착 중"), "lb-side-section", heading);
            Text(Loc.T("시안 예시"), "lb-sample-tag", heading);
            lbWornRows = Element("lb-worn-rows", body);
            var mine = Pressable("", "lb-side-wide lb-prof-owned snd-open", body, () =>
            {
                CloseSides();
                ShowOwnedGoods();   // NetworkHudView.Shop.cs
            });
            mine.name = "lb-owned";
            Text(Loc.T("보유 아이템 보기"), "lb-side-wide-text", mine);
            Icon("chevron", mine, D(26f));
        }

        void BuildChatPanel()
        {
            lbChatPanel = Element("lb-chat-panel", null, PickingMode.Position);
            lbChatPanel.style.left = D(54.72f);
            lbChatPanel.style.top = D(755.39f);
            lbChatPanel.style.width = D(691.19f);
            lbChatPanel.style.height = D(277.58f);
            var head = Element("lb-chat-head", lbChatPanel);
            lbChatTitle = Text(Loc.T("파티 채팅"), "lb-chat-title", head);
            var close = Pressable("", "lb-side-close lb-chat-close snd-close", head, () => CloseLobbyChat());
            close.name = "lb-chat-close";
            Icon("close", close, D(30f));
            lbChatLines = Element("lb-chat-lines", lbChatPanel);
            var send = Element("lb-chat-send-row", lbChatPanel);
            lbChatField = new TextField { name = "lb-chat-field", maxLength = ChatText.MaxLength };
            lbChatField.AddToClassList("lb-chat-field");
            lbChatField.textEdition.placeholder = Loc.T("메시지 입력");
            lbChatField.textEdition.hidePlaceholderOnFocus = true;
            send.Add(lbChatField);
            lbChatSendBtn = Pressable(Loc.T("보내기"), "lb-chat-send snd-confirm", send, SendLobbyChat);
        }

        // ---------- open, shut ----------

        void ToggleSide(LbSide side)
        {
            var next = lbSide == side ? LbSide.None : side;
            if (next == LbSide.Social && lbSide != LbSide.Social) { lbFriendPage = 0; FriendsOpened?.Invoke(); }
            lbSide = next;
            ShowSide();
        }

        void OpenSide(LbSide side)
        {
            if (lbSide != side) ToggleSide(side);
        }

        void CloseSides()
        {
            if (lbSide == LbSide.None) return;
            lbSide = LbSide.None;
            ShowSide();
        }

        void ShowSide()
        {
            if (lbSidePanel == null) return;
            Show(lbSidePanel, lbSide != LbSide.None);
            // The station goes under the panel's edge (13_Friends, 18_Settings, 19_Profile have none beside it).
            lbHome?.EnableInClassList("lb-side-up", lbSide != LbSide.None);
            Show(lbSocialBody, lbSide == LbSide.Social);
            Show(lbSettingsBody, lbSide == LbSide.Settings);
            Show(lbProfileBody, lbSide == LbSide.Profile);
            SetLabel(lbSideTitle, lbSide == LbSide.Social ? Loc.T("친구와 파티") : lbSide == LbSide.Settings ? Loc.T("설정")
                                : lbSide == LbSide.Profile ? Loc.T("내 프로필") : "");
            lbWornDrawn = -1;
            if (lbSide != LbSide.None) RenderSides(lbModel);
            if (lbSide == LbSide.Social) DrawSideFriends();
        }

        // ---------- refresh ----------

        void RenderSides(in HudModel m)
        {
            if (lbSidePanel == null) return;
            // The lobby's chat key and its panel go with the lobby tab (the other pages have the whole screen).
            if (LobbyChatOpen && (Tab != LobbyTab.Play || ModeSelectOpen)) CloseLobbyChat();
            if (LobbyChatOpen) RenderLobbyChat();
            if (lbSide == LbSide.None) return;

            int members = Mathf.Max(1, m.PartySize);
            string party = Loc.F("내 파티 · {0}명", members);
            if (lbSide == LbSide.Social)
            {
                SetLabel(lbPartyHead, party);
                SetLabel(lbPartyNames, PartyNames(m));
                bool matching = m.Busy && !m.ShowMatch;
                SetLabel(lbSocialNote, matching ? Loc.T("매칭 중에는 파티를 변경할 수 없어요.")
                                     : Loc.T("파티원과 같은 팀으로 매칭돼요. 대화로 1:1 채팅을 할 수 있어요."));
                Enable(lbSteamInviteBtn, m.Online && !m.Busy);
                Enable(lbCopyPartyBtn, m.CanCopyParty);
                Enable(lbJoinCodeBtn, m.CanJoinParty || m.CanJoinMatch);
                Enable(lbLeavePartyBtn, m.CanLeaveParty && members > 1);
                foreach (var button in lbFriendButtons)
                    if (button.ClassListContains("lb-invite-btn")) button.SetEnabled(m.CanInvite);
            }
            else if (lbSide == LbSide.Settings)
            {
                RenderSwitches();
                SetLabel(lbVersionText, string.IsNullOrEmpty(m.Version) ? "" : Loc.T("버전") + " " + m.Version);
            }
            else if (lbSide == LbSide.Profile)
            {
                SetLabel(lbProfName, string.IsNullOrEmpty(m.PlayerName) ? "—" : m.PlayerName);
                SetLabel(lbProfParty, party);
                if (lbWornDrawn != LobbySample.Version) DrawWorn();
            }
        }

        // The party's names as the lineup has them (me first), bots left out.
        string PartyNames(in HudModel m)
        {
            var names = new List<string>();
            foreach (var entry in lineup)
                if (!entry.Invite && !entry.Bot && !string.IsNullOrEmpty(entry.Name)) names.Add(entry.Name);
            if (names.Count == 0) names.Add(string.IsNullOrEmpty(m.PlayerName) ? "—" : m.PlayerName);
            return string.Join(" · ", names);
        }

        void RenderSwitches()
        {
            foreach (var (button, words, key, fallback) in lbSwitches)
            {
                bool on = GameSettings.Bool(key, fallback);
                SetLabel(words, on ? Loc.T("켜짐") : Loc.T("꺼짐"));
                button.EnableInClassList("lb-switch-on", on);
            }
        }

        void DrawWorn()
        {
            lbWornDrawn = LobbySample.Version;
            lbWornRows.Clear();
            for (int kind = 0; kind < LobbySample.KindCount; kind++)
            {
                int item = LobbySample.WornIn(kind);
                var row = Element("lb-worn-row", lbWornRows);
                var picture = Element("lb-img lb-worn-pic", row);
                picture.style.backgroundImage = new StyleBackground(LobbyArt.Get(item >= 0 ? LobbySample.Picture(item) : "shirt"));
                picture.EnableInClassList("lb-worn-empty", item < 0);
                var words = Element("lb-worn-words", row);
                Text(LobbySample.KindName(kind), "lb-side-small", words);
                Text(item >= 0 ? LobbySample.Name(item) : Loc.T("미장착"), "lb-side-name", words);
            }
        }

        // Called by SetFriends (the bootstrap's snapshot, every 3 s while the panel is open) and on opening.
        void DrawSideFriends()
        {
            if (lbFriendRows == null || lbSide != LbSide.Social) return;
            foreach (var stale in lbFriendButtons) actions.Remove(stale);
            lbFriendButtons.Clear();
            lbFriendRows.Clear();

            var shown = new List<FriendInfo>();
            foreach (var friend in friends)
                if (friend.Presence != FriendPresence.Offline && !partyIds.Contains(friend.Id)) shown.Add(friend);
            int pages = Mathf.Max(1, (shown.Count + FriendsPerSidePage - 1) / FriendsPerSidePage);
            lbFriendPage = Mathf.Clamp(lbFriendPage, 0, pages - 1);
            Show(lbFriendPager, pages > 1);
            SetLabel(lbFriendPageText, (lbFriendPage + 1) + " / " + pages);
            Enable(lbFriendPrev, lbFriendPage > 0);
            Enable(lbFriendNext, lbFriendPage < pages - 1);
            if (shown.Count == 0)
            {
                Text(friends.Count == 0 ? Loc.T("친구 목록을 불러오는 중입니다.") : Loc.T("접속 중인 친구가 없습니다."), "lb-side-empty", lbFriendRows);
                return;
            }
            int first = lbFriendPage * FriendsPerSidePage;
            for (int i = first; i < Mathf.Min(shown.Count, first + FriendsPerSidePage); i++) lbFriendRows.Add(SideFriendRow(shown[i]));
        }

        VisualElement SideFriendRow(FriendInfo friend)
        {
            var row = Element("lb-friend", null);
            var who = Element("lb-friend-who", row);
            var avatar = Element("lb-friend-face", who);
            avatar.style.backgroundColor = AvatarColor(friend.Id, friend.Presence);
            Text(string.IsNullOrEmpty(friend.Name) ? "?" : friend.Name.Substring(0, 1), "lb-friend-letter", avatar);
            var words = Element("lb-friend-words", who);
            Text(friend.Name, "lb-side-name", words);
            string state = !string.IsNullOrEmpty(friend.Detail) ? friend.Detail
                         : friend.Presence == FriendPresence.Away ? Loc.T("자리 비움") : Loc.T("접속 중");
            Text(state, "lb-side-small", words);

            ulong id = friend.Id;
            var buttons = Element("lb-friend-buttons", row);
            var invite = Pressable(Loc.T("파티 초대"), "lb-friend-btn lb-invite-btn snd-confirm", buttons, () => InviteFriend?.Invoke(id));
            invite.SetEnabled(lbModel.CanInvite);
            lbFriendButtons.Add(invite);
            var talk = Pressable(Loc.T("대화"), "lb-friend-btn lb-friend-talk snd-open", buttons, () => ChatFriend?.Invoke(id));
            int unread = FriendUnread != null ? FriendUnread(id) : 0;
            if (unread > 0) Text(unread > 99 ? "99+" : unread.ToString(), "lb-friend-badge", talk);
            lbFriendButtons.Add(talk);
            return row;
        }

        void TurnFriendPage(int by)
        {
            lbFriendPage += by;
            DrawSideFriends();
        }

        // ---------- 파티 채팅 ----------

        // The lobby's 채팅 (its button and Enter): the panel opens on the input line; again, it shuts.
        void PressChat()
        {
            if (lbChatPanel == null) return;
            if (LobbyChatOpen) { CloseLobbyChat(); return; }
            if (!GameSettings.ChatOn) { ShowToast(Loc.T("설정에서 채팅이 꺼져 있어요."), false); return; }
            Show(lbChatPanel, true);
            lbChatDrawn = -1;
            RenderLobbyChat();
            lbChatField.schedule.Execute(() => lbChatField.Focus());
        }

        void CloseLobbyChat()
        {
            if (lbChatPanel == null || !LobbyChatOpen) return;
            lbChatSubmitFrame = -1;
            lbChatField.value = "";
            lbChatField.Blur();
            Show(lbChatPanel, false);
            root?.Focus();
        }

        void RenderLobbyChat()
        {
            bool usable = ChatBox.CanSay(ChatChannel.Party);
            lbChatField.SetEnabled(usable);
            Enable(lbChatSendBtn, usable);
            var log = ChatBox.SharedLog;
            int version = log != null ? log.Version : 0;
            if (version == lbChatDrawn) return;
            lbChatDrawn = version;
            lbChatLines.Clear();
            var lines = new List<ChatEntry>();
            if (log != null) lines.AddRange(log.In(ChatChannel.Party));
            if (lines.Count == 0)
            {
                Text(usable ? Loc.T("아직 메시지가 없어요.") : Loc.T("파티 채팅에 연결되지 않았어요."), "lb-chat-empty", lbChatLines);
                return;
            }
            // The newest that fit the panel (the mockup's three lines' room).
            for (int i = Mathf.Max(0, lines.Count - 2); i < lines.Count; i++)
            {
                var entry = lines[i];
                var line = Text("", "lb-chat-line", lbChatLines);
                line.enableRichText = false;
                line.text = entry.Notice ? entry.Text : entry.Name + ": " + entry.Text;
                line.EnableInClassList("lb-chat-notice", entry.Notice);
                line.EnableInClassList("lb-chat-mine", entry.Mine);
            }
            log?.MarkRead(ChatChannel.Party);
        }

        void SendLobbyChat()
        {
            if (lbChatField == null) return;
            string text = lbChatField.value ?? "";
            if (ChatText.Clean(text) == "") return;
            string refused = ChatBox.Say(ChatChannel.Party, text);
            if (!string.IsNullOrEmpty(refused)) { ShowToast(refused, true); return; }
            lbChatField.value = "";
            lbChatDrawn = -1;
            RenderLobbyChat();
            lbChatField.Focus();
        }

        // Keys while the chat's field has them (Shortcuts, before any other): Enter sends once the IME has let go of
        // its syllable, Esc shuts the panel.
        void LobbyChatKeys()
        {
            if (LegacyKeys.Down(KeyCode.Escape)) { MenuSound.Play(MenuSound.Kind.Close); CloseLobbyChat(); return; }
            if (lbChatSubmitFrame < 0 && (LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter)))
                lbChatSubmitFrame = Time.frameCount;
        }

        // Every frame (UpdateShell): the send that waits for the IME.
        void TickLobbyChat()
        {
            if (lbChatSubmitFrame < 0 || Time.frameCount <= lbChatSubmitFrame) return;
            if (Composing() && Time.frameCount <= lbChatSubmitFrame + ChatImeWaitFrames) return;
            lbChatSubmitFrame = -1;
            SendLobbyChat();
        }

        static bool Composing()
        {
            try { return !string.IsNullOrEmpty(Input.compositionString); }
            catch (InvalidOperationException) { return false; }
        }

        // ---------- the capture tool's views ----------

        // LobbyTabsCapture: a side panel open (1 profile, 2 friends, 3 settings), or the chat (4).
        public void PreviewSide(int which)
        {
            if (!lbOn) return;
            if (ModeSelectOpen) CloseModeSelect(false);
            if (which == 4) { CloseSides(); if (!LobbyChatOpen) PressChat(); return; }
            CloseLobbyChat();
            if (which <= 0) { CloseSides(); return; }
            OpenSide((LbSide)Mathf.Clamp(which, 1, 3));
        }
    }
}
