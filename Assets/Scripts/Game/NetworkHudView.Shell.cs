using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The PC lobby is laid out in 1920 design units on a 1280 panel. Only the primary
    // tab bodies animate. Camera, character staging and session state stay in the game.
    public sealed partial class NetworkHudView
    {
        static readonly Color LbMain = SlantBox.Hex(0xFFCF67), LbDark = SlantBox.Hex(0x422818), LbOnMain = SlantBox.Hex(0x311D0D),
                              LbAccent = SlantBox.Hex(0xFF6D36), LbCyan = SlantBox.Hex(0xF8D795), LbMint = SlantBox.Hex(0x98E5C3);
        const float DesignToPanel = 2f / 3f;
        static float D(float px) => px * DesignToPanel;

        // The five top tabs, their words and their measured boxes (layout-1920.json "tabhome" ... "tabshop").
        static readonly LobbyTab[] TopTabs = { LobbyTab.Play, LobbyTab.Codex, LobbyTab.Goals, LobbyTab.Record, LobbyTab.Shop };
        static readonly string[] TopTabWords = { "로비", "기물 도감", "도전과제", "전적", "꾸미기" };
        static readonly float[] TopTabX = { 180, 282, 434, 579, 680 }, TopTabW = { 102, 152, 145, 101, 122 };

        bool lbOn;
        VisualElement lbAttic, lbTop, lbTabsRow, lbRunner, lbParty, lbArrow, lbHome, lbStation, lbTicketArt, lbNotes, lbRail, lbQueueBadge, lbPageBack;
        Label lbPartyText;
        readonly Button[] lbTabButtons = new Button[5];
        readonly Label[] lbTabLabels = new Label[5];
        Button lbProfile, lbFriendsBtn, lbSettingsBtn, lbChatBtn, lbTicket, lbRoomBtn, lbGoBtn, lbBack, lbQueueCancel;
        VisualElement lbFriendsIcon, lbSettingsIcon, lbRoomIcon, lbChangeIcon, lbChatKey, lbGoKey, lbChangeRule;
        Label lbProfileName, lbTicketSmall, lbTicketBig, lbTicketChange, lbGoText, lbRailWhere, lbQueueTime;
        HudModel lbModel;
        string lbArtShown;
        bool lbMatchingLook;

        // The slide between top tabs (direct clicks only): the body going and the body coming, when it began, which way.
        VisualElement lbSlideOut, lbSlideIn;
        float lbSlideAt = -1f;
        int lbSlideWay;
        bool lbSlideNext;
        const float SlideSeconds = .265f;

        // ---------- build ----------

        void BuildShell()
        {
            if (root == null) return;
            if (lobbyRoot == null) return;
            var sheet = Resources.Load<StyleSheet>("LobbyShell");
            if (sheet == null) { Debug.LogError("[ChessFight] 로비 스타일(Resources/LobbyShell.uss)을 찾지 못했습니다."); return; }
            root.styleSheets.Add(sheet);
            root.AddToClassList("lb-v2");
            lbOn = true;
            // 03_CHECKS 2560 x 1080: matched by width, a 21:9 screen left the panel 540 high and cut every page's foot.
            // Expand keeps the whole 1280 x 720 frame on screen (wider: more width; 16:10: more height); what is
            // anchored to the edges follows them, the pages placed on the frame are centred (CenterPages).
            if (ownedPanel != null) ownedPanel.screenMatchMode = PanelScreenMatchMode.Expand;
            root.RegisterCallback<GeometryChangedEvent>(_ => CenterPages());

            // The attic: what the approved lobby replaces, kept (hidden) so the code that renders it still finds it.
            lbAttic = Element("lb-attic", lobbyRoot);
            foreach (var child in new List<VisualElement>(lobbyRoot.Children()))
                if (child.ClassListContains("topbar") || child.ClassListContains("scrim")) lbAttic.Add(child);
            if (bottomRight != null) lbAttic.Add(bottomRight);
            if (version != null) lbAttic.Add(version);
            if (partyOpen != null) partyOpen.style.display = DisplayStyle.None;

            // The blurred hall under the pages (the codex keeps its see-through page over the 3D showcase).
            lbPageBack = Element("lb-page-back", null);
            Element("lb-page-tint", lbPageBack);
            int at = pageShade != null && pageShade.parent == lobbyRoot ? lobbyRoot.IndexOf(pageShade) : 0;
            lobbyRoot.Insert(at, lbPageBack);
            Show(lbPageBack, false);

            BuildHome();
            BuildTopBar();
            BuildRail();
            foreach (var part in new[] { lbTop, lbHome, lbRail, codexPage, recordPage }) LobbyArt.Type(part);
            // The top bar and the rail go over the bodies and the mode page, under the toast and match banner, the side
            // panels, the code window and the guided tour (which come after in the tree).
            var topCenter = lobbyRoot.Q(className: "top-center");
            int over = topCenter != null && topCenter.parent == lobbyRoot ? lobbyRoot.IndexOf(topCenter) : -1;
            if (over >= 0)
            {
                lobbyRoot.Insert(over, lbTop);
                lobbyRoot.Insert(over, lbRail);
            }
            BuildGoals();      // NetworkHudView.Goals.cs
            BuildShop();       // NetworkHudView.Shop.cs
            BuildSidePanels(); // NetworkHudView.Panels.cs
            BuildModePage();   // NetworkHudView.ModePage.cs
            GameSettings.Changed += OnShellSettings;
            OnShellSettings();
            ShellOnTab(Tab, Tab);
            // Plates drawn before the shell came up are the old ones: draw the lineup again in the approved look.
            if (lineup.Count > 0)
            {
                var again = new List<LineupEntry>(lineup);
                lineup.Clear();
                SetLineup(again, lineupCamera);
            }
        }

        void BuildTopBar()
        {
            lbTop = Element("lb-top", lobbyRoot);
            lbTop.style.height = D(125f);
            var logo = Element("lb-img", lbTop);
            Place(logo, 46, 18, 104, 65);
            logo.style.backgroundImage = new StyleBackground(LobbyArt.Court("logo"));
            lbTabsRow = Element("lb-tabs", lbTop);
            Place(lbTabsRow, TopTabX[0], 0, 760, 98);
            lbRunner = Element("lb-runner", lbTabsRow);
            for (int i = 0; i < TopTabs.Length; i++)
            {
                var tab = TopTabs[i];
                var button = Pressable("", "lb-tab snd-tab", lbTabsRow, () => ClickTopTab(tab));
                button.name = "lb-tab-" + tab.ToString().ToLowerInvariant();
                button.style.left = D(TopTabX[i] - TopTabX[0]);
                button.style.width = D(TopTabW[i]);
                var label = Text(Loc.T(TopTabWords[i]), "lb-tab-text", button);
                LobbyArt.Lean(label, 16);
                lbTabButtons[i] = button;
                lbTabLabels[i] = label;
                label.RegisterCallback<GeometryChangedEvent>(_ => FlowTabs());
            }
            var tools = Element("lb-tools", lbTop);
            if (perfRule != null) tools.Add(perfRule);
            if (perfChip != null) tools.Add(perfChip);
            lbParty = Pressable("", "lb-tool snd-open", tools, () => ToggleSide(LbSide.Social));
            lbParty.name = "lb-party";
            lbPartyText = Text("", "lb-tool-text", lbParty);
            lbFriendsBtn = Pressable("", "lb-tool snd-open", tools, () => ToggleSide(LbSide.Social));
            lbFriendsBtn.name = "lb-friends";
            lbFriendsIcon = CourtIcon("friends", lbFriendsBtn, 28);
            Text(Loc.T("친구"), "lb-tool-text", lbFriendsBtn);
            Element("lb-tool-rule", tools);
            lbProfile = Pressable("", "lb-tool lb-profile snd-open", tools, () => ToggleSide(LbSide.Profile));
            lbProfile.name = "lb-profile";
            CourtIcon("crown-solid", lbProfile, 28).style.unityBackgroundImageTintColor = LbMain;
            lbProfileName = Text("—", "lb-tool-text lb-profile-name", lbProfile);
            lbSettingsBtn = Pressable("", "lb-tool snd-open", tools, () => ToggleSide(LbSide.Settings));
            lbSettingsBtn.name = "lb-settings";
            lbSettingsIcon = CourtIcon("settings", lbSettingsBtn, 29);
            PlaceRunner(0, false);
        }

        float lbPagesOff = -1f;

        // The pages laid out on the 1280 x 720 frame, centred when the panel is wider than it (21:9).
        void CenterPages()
        {
            if (root == null) return;
            float off = Mathf.Max(0f, (root.layout.width - 1280f) * .5f);
            if (float.IsNaN(off) || Mathf.Approximately(off, lbPagesOff)) return;
            lbPagesOff = off;
            foreach (var page in new[] { shopPage, goalsPage, codexPage, recordPage, rankPage, lmPicks, lmCustomPage })
                if (page != null)
                {
                    // The page becomes the 1280-wide frame itself, so what inside it is anchored right stays on the frame.
                    page.style.left = off;
                    page.style.right = off > 0f ? (StyleLength)StyleKeyword.Auto : 0f;
                    page.style.width = off > 0f ? 1280f : (StyleLength)StyleKeyword.Auto;
                }
        }

        void BuildHome()
        {
            lbHome = Element("lb-home", null);
            int at = lineupLayer != null && lineupLayer.parent == lobbyRoot ? lobbyRoot.IndexOf(lineupLayer) : lobbyRoot.childCount;
            lobbyRoot.Insert(at, lbHome);
            if (lineupLayer != null) lbHome.Add(lineupLayer);

            // 채팅, bottom left (layout "chat": 54.72, 968.66, 117.69 x 59.52).
            lbChatBtn = Pressable("", "lb-chat face-chat snd-open", lbHome, PressChat);
            lbChatBtn.name = "lb-chat";
            CourtIcon("chat", lbChatBtn, 23);
            Text(Loc.T("채팅"), "lb-chat-text", lbChatBtn);
            lbChatKey = KeyCap("Enter", lbChatBtn);

            lbStation = Element("lb-station", lbHome);
            lbNotes = Element("lb-notes", lbStation);
            if (rejoin != null) lbNotes.Add(rejoin);
            if (playNote != null) lbNotes.Add(playNote);

            lbTicket = Pressable("", "lb-ticket face-mode snd-open", lbStation, PressTicket);
            lbTicket.name = "lb-ticket";
            lbTicketArt = Element("lb-img lb-ticket-art", lbTicket);
            lbTicketSmall = Text("", "lb-ticket-small", lbTicket);
            lbChangeRule = Element("lb-change-rule", lbTicket);
            var changeRow = Element("lb-change-row", lbTicket);
            lbTicketChange = Text(Loc.T("모드 변경"), "lb-ticket-change", changeRow);
            lbChangeIcon = CourtIcon("switch", changeRow, 20);
            lbTicketBig = Text("", "lb-ticket-big", lbTicket);
            LobbyArt.Lean(lbTicketBig, 16);
            CourtIcon("next", lbTicket, 23).AddToClassList("lb-ticket-next");

            lbRoomBtn = Pressable("", "lb-act lb-room face-practice snd-open", lbStation, PressRoom);
            lbRoomBtn.name = "lb-room";
            lbRoomIcon = CourtIcon("practice", lbRoomBtn, 29);
            var roomLabel = Text(Loc.T("연습장"), "lb-room-text", lbRoomBtn);
            roomLabel.RegisterCallback<GeometryChangedEvent>(_ => FitCourtLabel(roomLabel, 93f, 12, 18));

            lbGoBtn = Pressable("", "lb-act lb-go face-queue snd-confirm", lbStation, PressGo);
            lbGoBtn.name = "lb-go";
            lbGoText = Text(Loc.T("매칭 시작"), "lb-go-text", lbGoBtn);
            LobbyArt.Lean(lbGoText, 15);
            lbArrow = CourtIcon("play", lbGoBtn, 23);
            lbGoKey = KeyCap("F", lbGoBtn);
            lbGoKey.AddToClassList("lb-key-dark");
        }

        static VisualElement CourtIcon(string icon, VisualElement parent, float px)
        {
            var image = Element("lb-img lb-icon", parent);
            image.style.backgroundImage = new StyleBackground(LobbyArt.Court("i-" + icon));
            image.style.width = image.style.height = D(px);
            return image;
        }

        void BuildRail()
        {
            lbRail = Element("lb-rail", lobbyRoot);
            lbRail.style.left = D(54.72f);
            lbRail.style.right = D(54.72f);
            lbRail.style.height = D(145f);
            lbBack = Pressable("", "lb-back face-back snd-close", lbRail, PressBack);
            lbBack.name = "lb-back";
            CourtIcon("back", lbBack, 26);
            Text(Loc.T("돌아가기"), "lb-back-text", lbBack);
            lbRailWhere = Text("", "lb-rail-where", lbRail);
            LobbyArt.Lean(lbBack, 0);
            LobbyArt.Lean(lbRailWhere, 0);
            lbQueueBadge = Element("lb-queue", null, PickingMode.Position);
            lbParty.parent.Insert(lbParty.parent.IndexOf(lbParty), lbQueueBadge);
            Show(lbQueueBadge, false);
            Text(Loc.T("매칭 중"), "lb-queue-tag", lbQueueBadge);
            lbQueueTime = Text("00:00", "lb-queue-time", lbQueueBadge);
            lbQueueCancel = Pressable(Loc.T("취소"), "lb-queue-cancel snd-close", lbQueueBadge, () => Cancel?.Invoke());
            lbQueueCancel.name = "lb-queue-cancel";
            Show(lbRail, false);
        }

        // ---------- small builders ----------

        static VisualElement Icon(string name, VisualElement parent, float size)
        {
            var icon = Element("lb-img lb-icon", parent);
            icon.style.backgroundImage = new StyleBackground(LobbyArt.Get(name));
            icon.style.width = size;
            icon.style.height = size;
            return icon;
        }

        // A key's cap ("Enter", "F") - shown only while settings say so (설정 → 채팅 키 안내; off by default, 01_BRIEF).
        static VisualElement KeyCap(string key, VisualElement parent)
        {
            var cap = Element("lb-key", parent);
            Text(key, "lb-key-text", cap);
            return cap;
        }

        // ---------- the top tabs ----------

        static int TopIndex(LobbyTab tab)
        {
            if (tab == LobbyTab.Rank) tab = LobbyTab.Record;   // 순위 is reached from 전적
            return Array.IndexOf(TopTabs, tab);
        }

        // A click on one of the five top tabs - the one change of body that slides (02_UNITY "전환").
        void ClickTopTab(LobbyTab tab)
        {
            if (Tab == tab) { if (ModeSelectOpen) CloseModeSelect(true); return; }
            lbSlideNext = LobbyPrefs.TabSlide;
            CloseSides();
            if (ModeSelectOpen) CloseModeSelect(false);
            SetTab(tab);
            lbSlideNext = false;
        }

        // Called by SetTab (NetworkHudView.Tabs.cs) after the old pages are shown or hidden.
        void ShellOnTab(LobbyTab before, LobbyTab tab)
        {
            if (!lbOn) return;
            Show(lbHome, tab == LobbyTab.Play);
            Show(matchPanel, lbModel.ShowMatch && tab == LobbyTab.Play);
            Show(lbQueueBadge, lbModel.Busy && !lbModel.ShowMatch && tab != LobbyTab.Play);
            if (before == LobbyTab.Shop && tab != LobbyTab.Shop)
            {
                StopPerformance();
                shopConfirming = false;
                shopBuyer = null;
                shopCompare = false;
            }
            Show(goalsPage, tab == LobbyTab.Goals);
            Show(shopPage, tab == LobbyTab.Shop);
            bool page = tab != LobbyTab.Play;
            Show(lbPageBack, page && tab != LobbyTab.Codex);
            if (page && tab != LobbyTab.Codex && (before == LobbyTab.Play || before == LobbyTab.Codex || msShot == null)) SnapPageBack();
            SyncRail();   // NetworkHudView.ModePage.cs
            PlaceRunner(TopIndex(tab), lbSlideNext);   // it runs with the top tabs' own slide; any other change snaps
            if (tab == LobbyTab.Goals) RefreshGoals();
            if (tab == LobbyTab.Shop) RefreshShop();
            if (lbSlideNext && before != tab) StartSlide(Body(before), Body(tab), TopIndex(tab) >= TopIndex(before) ? 1 : -1);
            else FinishSlide();
        }

        VisualElement Body(LobbyTab tab) => tab switch
        {
            LobbyTab.Play => lbHome,
            LobbyTab.Codex => codexPage,
            LobbyTab.Record => recordPage,
            LobbyTab.Rank => rankPage,
            LobbyTab.Goals => goalsPage,
            LobbyTab.Shop => shopPage,
            _ => null,
        };

        // The rail describes nested screens or how to earn crowns.
        static string RailWords(LobbyTab tab) => tab switch
        {
            LobbyTab.Rank => Loc.T("전적 · 순위"),
            LobbyTab.Shop => Loc.T("경기를 끝까지 마치면 왕관을 1개 받아요."),
            _ => "",
        };

        readonly float[] lbTabLeft = new float[5], lbTabWidth = new float[5];

        // The mockup's tab places fit the Korean words; a longer word (English "Challenges") widens its tab and pushes
        // the ones after it right, so no two words run together and the highlight still covers its word.
        void FlowTabs()
        {
            float right = 0f;
            bool moved = false;
            for (int i = 0; i < lbTabButtons.Length; i++)
            {
                var button = lbTabButtons[i];
                var label = lbTabLabels[i];
                if (button == null) continue;
                float need = D(TopTabW[i]);
                if (label != null && !string.IsNullOrEmpty(label.text))
                {
                    var size = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                    if (!float.IsNaN(size.x)) need = Mathf.Max(need, size.x * 1.04f + D(38f));
                }
                float left = Mathf.Max(D(TopTabX[i] - TopTabX[0]), right);
                if (!Mathf.Approximately(left, lbTabLeft[i]) || !Mathf.Approximately(need, lbTabWidth[i])) moved = true;
                lbTabLeft[i] = left;
                lbTabWidth[i] = need;
                button.style.left = left;
                button.style.width = need;
                right = left + need;
            }
            if (moved) PlaceRunner(TopIndex(Tab), false);
        }

        void PlaceRunner(int index, bool animate)
        {
            if (lbRunner == null || index < 0) return;
            lbRunner.EnableInClassList("lb-runner-move", animate);
            float x = lbTabWidth[index] > 0f ? lbTabLeft[index] : D(TopTabX[index] - TopTabX[0]);
            float w = lbTabWidth[index] > 0f ? lbTabWidth[index] : D(TopTabW[index]);
            lbRunner.style.left = x + D(22f);
            lbRunner.style.width = w - D(44f);
            for (int i = 0; i < lbTabButtons.Length; i++) lbTabButtons[i]?.EnableInClassList("lb-tab-on", i == index);
        }

        void PressBack() => BackStep();

        // One step back: the innermost thing open shuts, else the page before (순위 → 전적, any tab → 로비). False when
        // there is nowhere back to go. A tab changed here does not slide (the slide is the top tabs' own, 03_CHECKS).
        bool BackStep()
        {
            if (ShopConfirming) { CancelShopConfirm(); return true; }
            if (LobbyChatOpen) { CloseLobbyChat(); return true; }
            if (SideOpen) { CloseSides(); return true; }
            if (ModePageBack()) return true;   // the custom page back to the posters
            if (ModeSelectOpen) { CloseModeSelect(false); return true; }
            if (Visible(friendsPanel)) { Close(friendsPanel); return true; }
            if (Visible(detailsPanel)) { Close(detailsPanel); return true; }
            if (RecordDetailOpen) { CloseRecordDetail(); return true; }
            if (Tab == LobbyTab.Rank) { SetTab(LobbyTab.Record); return true; }
            if (Tab != LobbyTab.Play) { SetTab(LobbyTab.Play); return true; }
            return false;
        }

        // ---------- the first visit's tour (R1022) on the approved lobby ----------

        GuideStep[] ShellLobbySteps() => new[]
        {
            new GuideStep { Title = Loc.T("로비에 오신 것을 환영합니다"),
                            Body = Loc.T("여기서 파티를 꾸리고 경기를 찾습니다. 화면의 버튼을 하나씩 알려 드릴게요.") },
            new GuideStep { Title = Loc.T("매칭 시작"), Targets = () => Named("lb-go"),
                            Body = Loc.T("고른 모드와 인원으로 상대를 찾습니다. 매칭 중에는 매칭 취소 버튼이 되고, 다른 탭으로 옮겨도 매칭은 계속됩니다. F 키로도 누릅니다.") },
            new GuideStep { Title = Loc.T("모드 변경"), Targets = () => Named("lb-ticket"),
                            Body = Loc.T("게임 모드와 인원을 고릅니다. 파티에서는 파티장이 선택합니다. M 키로도 열 수 있어요.") },
            new GuideStep { Title = Loc.T("연습장 입장"), Targets = () => Named("lb-room"),
                            Body = Loc.T("파티와 함께 연습장에 들어갑니다. 매칭 중에도 들어가 기다릴 수 있고, 상대를 찾으면 자동으로 경기로 이동합니다.") },
            new GuideStep { Title = Loc.T("내 파티"), Targets = Plates,
                            Body = Loc.T("체스판 위의 기물이 지금 파티입니다. 친구 초대로 Steam 친구를 부르고, 다른 사람의 이름표를 누르면 그 사람의 음성을 끌 수 있습니다.") },
            new GuideStep { Title = Loc.T("로비 · 기물 도감 · 도전과제 · 전적 · 꾸미기"),
                            Targets = () => Named("lb-tab-play", "lb-tab-codex", "lb-tab-goals", "lb-tab-record", "lb-tab-shop"),
                            Body = Loc.T("기물별 스킬과 도전과제, 지난 경기를 확인할 수 있어요. 꾸미기에서 아이템을 사고 장착하세요. 로비를 누르면 여기로 돌아옵니다.") },
            new GuideStep { Title = Loc.T("프로필 · 친구 · 설정"), Targets = () => Named("lb-profile", "lb-friends", "lb-settings"),
                            Body = Loc.T("내 이름과 장착 중인 아이템, 친구와 파티, 로비 표시 설정을 엽니다.") },
            new GuideStep { Title = Loc.T("채팅"), Targets = () => Named("lb-chat"),
                            Body = Loc.T("Enter 키로도 엽니다. Esc 키로 설정 창을 열고, 이 안내는 설정 → 조작에서 다시 볼 수 있습니다.") },
        };

        // ---------- keys ----------

        // The approved lobby's keys (their hints on the buttons show only with 설정 → 채팅 키 안내; hidden or not, the keys
        // work): Enter opens the chat, F is the big button (매칭 시작 · 매칭 취소 · 게임 시작), M the mode page. Esc shuts the
        // innermost thing open, one at a time, then goes back a page, then opens the settings window. There is no Q / E,
        // and nothing behind an open side panel answers a key.
        void ShellKeys()
        {
            if (LegacyKeys.Down(KeyCode.Escape))
            {
                if (SettingsWindow.IsOpen) { SettingsWindow.Back(); return; }
                if (voiceMenuIndex >= 0) { MenuSound.Play(MenuSound.Kind.Close); CloseVoiceMenu(); return; }
                if (Visible(codeModal)) { MenuSound.Play(MenuSound.Kind.Close); Close(codeModal); return; }
                bool tabBack = !ShopConfirming && !SideOpen && !ModeSelectOpen && !RecordDetailOpen && Tab != LobbyTab.Play;
                MenuSound.Play(tabBack ? MenuSound.Kind.Tab : MenuSound.Kind.Close);
                if (!BackStep()) SettingsWindow.Open();
                return;
            }
            if (SettingsWindow.IsOpen || Visible(codeModal) || voiceMenuIndex >= 0) return;
            bool enter = LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter);
            if (ModeSelectOpen) { if (enter) ModePageEnter(); return; }
            if (Tab != LobbyTab.Play || SideOpen) return;
            if (enter) { PressChat(); return; }
            if (LegacyKeys.Down(KeyCode.F))
            {
                if (!Usable(lbGoBtn)) return;
                bool cancel = lbModel.Busy || lbModel.ShowMatch;
                MenuSound.Play(cancel ? MenuSound.Kind.Close : MenuSound.Kind.Confirm);
                PressGo();
            }
            else if (LegacyKeys.Down(KeyCode.M) && CanOpenModeSelect(lbModel))
            {
                MenuSound.Play(MenuSound.Kind.Open);
                PressTicket();
            }
        }

        // ---------- the slide ----------

        void StartSlide(VisualElement from, VisualElement to, int way)
        {
            FinishSlide();
            if (from == null || to == null || from == to) return;
            lbSlideOut = from;
            lbSlideIn = to;
            lbSlideWay = way;
            lbSlideAt = Time.unscaledTime;
            lbSlideOut.style.display = DisplayStyle.Flex;   // SetTab hid it; it leaves on screen
            lbSlideOut.SetEnabled(false);                    // a click on the leaving body does nothing
            StepSlide(0f);
        }

        void StepSlide(float u)
        {
            // The coming body: +36 % and see-through, 26 % and .17 at 12 % of the time, home and whole at the end.
            float inX, inA;
            if (u < .12f) { float e = Ease(u / .12f); inX = Mathf.Lerp(36f, 26f, e); inA = Mathf.Lerp(0f, .17f, e); }
            else { float e = Ease((u - .12f) / .88f); inX = Mathf.Lerp(26f, 0f, e); inA = Mathf.Lerp(.17f, 1f, e); }
            // The going body: gone to -35 % by 72 % of the time, on to -41 %.
            float outX, outA;
            if (u < .72f) { float e = Ease(u / .72f); outX = Mathf.Lerp(0f, -35f, e); outA = Mathf.Lerp(1f, 0f, e); }
            else { float e = Ease((u - .72f) / .28f); outX = Mathf.Lerp(-35f, -41f, e); outA = 0f; }
            if (lbSlideIn != null)
            {
                lbSlideIn.style.translate = new Translate(Length.Percent(inX * lbSlideWay), 0);
                lbSlideIn.style.opacity = inA;
            }
            if (lbSlideOut != null)
            {
                lbSlideOut.style.translate = new Translate(Length.Percent(outX * lbSlideWay), 0);
                lbSlideOut.style.opacity = outA;
            }
        }

        void FinishSlide()
        {
            if (lbSlideAt < 0f) return;
            lbSlideAt = -1f;
            foreach (var body in new[] { lbSlideIn, lbSlideOut })
            {
                if (body == null) continue;
                body.style.translate = StyleKeyword.Null;
                body.style.opacity = StyleKeyword.Null;
                body.SetEnabled(true);
            }
            // The body that left is shown again only if it is the current tab's (a quick click back).
            if (lbSlideOut != null && lbSlideOut != Body(Tab)) lbSlideOut.style.display = DisplayStyle.None;
            lbSlideOut = lbSlideIn = null;
        }

        void TickSlide()
        {
            if (lbSlideAt < 0f) return;
            float u = (Time.unscaledTime - lbSlideAt) / SlideSeconds;
            if (u >= 1f) { FinishSlide(); return; }
            StepSlide(u);
        }

        // cubic-bezier(.22, .74, .24, 1): x(t) solved for t by Newton's method, then y(t).
        static float Ease(float x)
        {
            x = Mathf.Clamp01(x);
            const float x1 = .22f, y1 = .74f, x2 = .24f, y2 = 1f;
            float t = x;
            for (int i = 0; i < 8; i++)
            {
                float bx = Bezier(t, x1, x2) - x;
                float d = BezierSlope(t, x1, x2);
                if (Mathf.Abs(bx) < 1e-5f || Mathf.Abs(d) < 1e-6f) break;
                t = Mathf.Clamp01(t - bx / d);
            }
            return Bezier(t, y1, y2);
        }
        static float Bezier(float t, float p1, float p2) { float u = 1f - t; return 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t; }
        static float BezierSlope(float t, float p1, float p2) { float u = 1f - t; return 3f * u * u * p1 + 6f * u * t * (p2 - p1) + 3f * t * t * (1f - p2); }

        // ---------- the sub-pages' backdrop ----------

        void SnapPageBack()
        {
            if (lbPageBack == null) return;
            SnapBackdrop();   // the lobby camera's blurred frame (NetworkHudView.ModeSelect.cs)
            lbPageBack.style.backgroundImage = msShot != null ? new StyleBackground(msShot) : StyleKeyword.None;
        }

        // ---------- the station's buttons ----------

        // The ticket: 모드 변경 - the mode page (the leader, idle or over its matching).
        void PressTicket()
        {
            if (CanOpenModeSelect(lbModel)) OpenModeSelect();
        }

        // 룸 입장: the mode page with 사용자 지정 경기 (a room for friends) on; in a room, back out of it (로비로). The mockup
        // keeps a matching going into a room ("매칭은 계속됩니다"); this game's room is a match of its own (SteamSession), so
        // while matching it says so instead of going in.
        // R1129 (user 12-21: the mockup's "룸" meant 연습장): the button takes the party into the practice yard, as the
        // mode page's 연습장 입장 does (matching may go on meanwhile, R1009).
        void PressRoom()
        {
            if (lbModel.ShowMatch) return;
            if (lbModel.CanBrowseYard) BrowseYard?.Invoke();
        }

        // 매칭 시작 (the party's mode and size as the ticket shows them), 매칭 취소 while matching, 경기 시작 in a room.
        void PressGo()
        {
            var m = lbModel;
            if (m.ShowStart) { if (m.CanStart) StartGame?.Invoke(); return; }
            if (m.Busy || m.ShowMatch) { if (m.CanCancel) Cancel?.Invoke(); return; }
            if (MemberToYard(m)) { BrowseYard?.Invoke(); return; }
            if (!m.Online || !m.Leader) return;
            if (m.CanPlay && ModeReady(m))
            {
                // As the mode page's button does (R1011): a mode played at one size queues at that size.
                int fixedSize = MatchFormat.Fixed(m.ModeKey);
                if (fixedSize > 0 && m.MatchSize != fixedSize) PickSize?.Invoke(fixedSize);
                Play?.Invoke();
                return;
            }
            OpenModeSelect();   // nothing playable picked: the mode page
        }

        // The party has a playable mode and a size it fits (Sword Fight's size comes with it).
        static bool ModeReady(in HudModel m)
        {
            if (string.IsNullOrEmpty(m.ModeKey)) return false;
            if (MatchFormat.Fixed(m.ModeKey) > 0) return !MatchFormat.TooBig(m.ModeKey, m.LeastMatchSize);
            return m.MatchSize > 0 && m.MatchSize >= m.LeastMatchSize;
        }

        // ---------- render ----------

        void RenderShell(in HudModel m)
        {
            if (!lbOn) return;
            lbModel = m;
            int cap = MatchFormat.Fixed(m.ModeKey);
            if (cap <= 0) cap = m.MatchSize > 0 ? m.MatchSize : MatchFormat.Smallest;
            SetLabel(lbPartyText, Loc.T("파티") + "  " + Mathf.Max(1, m.PartySize) + "/" + cap);
            Show(lbParty, !ModeSelectOpen && Tab == LobbyTab.Play);
            if (lbProfileName != null) lbProfileName.text = string.IsNullOrEmpty(m.PlayerName) ? "—" : m.PlayerName;

            bool searching = m.Busy && !m.ShowMatch;
            bool room = m.ShowMatch;
            var mode = GameModes.Find(m.ModeKey);
            string modeName = mode != null ? Loc.T(mode.Name) : Loc.T("모드를 고르세요");
            int size = MatchFormat.Fixed(m.ModeKey) > 0 ? MatchFormat.Fixed(m.ModeKey) : m.MatchSize;
            string sizeWords = size > 0 ? Loc.F("{0} 대 {1}", size, size) : "";

            // The ticket.
            bool waitLook = searching || room;
            if (waitLook != lbMatchingLook) { lbMatchingLook = waitLook; lbStation?.EnableInClassList("lb-wait", waitLook); }
            if (searching)
            {
                int party = Mathf.Max(1, m.PartySize);
                SetLabel(lbTicketSmall, modeName + " · " + sizeWords + " · " + Loc.F("{0}명", party));
                SetLabel(lbTicketBig, Loc.T("매칭 중") + " " + m.MatchTimer);
            }
            else if (room)
            {
                // The match banner's moments (a match found, a member waiting for the party, a room rejoined: R693, R782):
                // the card's short title; the banner above keeps the seats and the rest.
                SetLabel(lbTicketSmall, sizeWords.Length > 0 ? modeName + " · " + sizeWords : modeName);
                SetLabel(lbTicketBig, string.IsNullOrEmpty(m.BusyTitle) ? Loc.T("경기 준비 중") : m.BusyTitle);
            }
            else
            {
                SetLabel(lbTicketSmall, sizeWords);
                SetLabel(lbTicketBig, modeName);
            }
            bool canChange = CanOpenModeSelect(m) && !room;
            Show(lbTicketChange, !waitLook);
            Show(lbChangeRule, !waitLook && sizeWords.Length > 0);
            Show(lbChangeIcon, !waitLook);
            SetLabel(lbTicketChange, m.Online && !m.Leader ? Loc.T("파티장이 선택") : Loc.T("모드 변경"));
            lbTicket?.EnableInClassList("lb-ticket-fixed", !canChange);
            lbTicket?.EnableInClassList("lb-ticket-empty", sizeWords.Length == 0);
            Enable(lbTicket, m.Online);
            // The ticket's picture: Pawn Rush's crash, Sword Fight's duel (smaller while matching, .lb-wait); 설정 → 모드 그림.
            string art = !LobbyPrefs.ModeArt || mode == null ? null : MatchFormat.Fixed(m.ModeKey) > 0 ? "ticket1" : "ticket0";
            if (art != lbArtShown)
            {
                lbArtShown = art;
                if (lbTicketArt != null)
                {
                    lbTicketArt.style.backgroundImage = art != null ? new StyleBackground(LobbyArt.Court(art)) : StyleKeyword.None;

                }
            }
            Show(lbTicketArt, art != null);

            // The yard stays available while searching. Private matches live on the mode page.
            Enable(lbRoomBtn, !room && m.CanBrowseYard);

            // 매칭 시작 / 매칭 취소 / 경기 시작 / a member's line.
            string go; bool goOn; bool white = false;
            if (m.ShowStart) { go = Loc.T("경기 시작"); goOn = m.CanStart; }
            else if (searching || room) { go = Loc.T("매칭 취소"); goOn = m.CanCancel; white = true; }
            else if (MemberToYard(m)) { go = m.BrowseYardLabel; goOn = true; }
            else if (m.Online && !m.Leader) { go = Loc.T("파티장이 고르는 중"); goOn = false; }
            else { go = Loc.T("매칭 시작"); goOn = m.Online && m.CanChangeMode; }
            SetLabel(lbGoText, go);
            lbGoText?.EnableInClassList("lb-go-long", go.Length > 6);
            Enable(lbGoBtn, goOn);
            lbGoBtn.EnableInClassList("face-queue", !white);
            lbGoBtn.EnableInClassList("face-cancel", white);
            Show(lbArrow, !white && go.Length <= 6);
            Show(lbQueueBadge, searching && Tab != LobbyTab.Play);
            if (searching) SetLabel(lbQueueTime, m.MatchTimer);
            Enable(lbQueueCancel, m.CanCancel);

            // The top tabs: shut only while a room or a found match is up (it is the lobby tab's).
            for (int i = 1; i < lbTabButtons.Length; i++) Enable(lbTabButtons[i], !room);
            lbFriendsIcon?.EnableInClassList("lb-icon-on", SideIs(LbSide.Social));
            lbSettingsIcon?.EnableInClassList("lb-icon-on", SideIs(LbSide.Settings));
            RenderSides(m);       // NetworkHudView.Panels.cs
            RenderModePage(m);    // NetworkHudView.ModePage.cs
        }

        static void SetLabel(Label label, string text)
        {
            if (label != null && label.text != text) label.text = text ?? "";
        }


        // The user (12-21): "로비 카메라 구도는 그냥 전처럼 해" - the stage keeps its camera and its line of party pawns
        // The crown is the party's leader's, and a player on their own leads their own party (01_Lobby; R796 kept it off a
        // lone player's plate, the approved lobby puts it back on).
        void PcNameplate(LineupEntry entry, VisualElement row, VisualElement plate)
        {
            plate.AddToClassList("lb-plate");
            row.AddToClassList("lb-plate-row");
            row.Q(className: "plate-crown")?.RemoveFromHierarchy();
                bool alone = true;
            foreach (var other in lineup) if (!other.Me && !other.Invite && !other.Bot) alone = false;
            if (entry.Leader || (entry.Me && alone))
            {
                var crown = Element("lb-img lb-plate-crown", null);
                crown.style.backgroundImage = new StyleBackground(LobbyArt.Court("i-crown"));
                crown.style.unityBackgroundImageTintColor = LbMain;
                row.Insert(0, crown);
            }
        }

        VisualElement ShellInviteSpot()
        {
            var spot = Element("lb-invite-spot", null);
            var hit = Pressable("", "lb-invite-hit face-invite snd-open", spot, () => OpenSide(LbSide.Social));
            hit.name = "lb-invite";
            inviteButtons.Add(hit);
            Text("+  " + Loc.T("친구 초대"), "lb-invite-name", hit);
            return spot;
        }

        bool PlaceShellLineup()
        {
            if (!lbOn || root?.panel == null || lineupCamera == null) return false;
            bool names = LobbyPrefs.Plates;
            for (int i = 0; i < plates.Count && i < lineup.Count; i++)
            {
                var plate = plates[i];
                bool invite = lineup[i].Invite;
                if (!invite && !names) { plate.style.display = DisplayStyle.None; continue; }
                bool front = OnPanel(invite ? LobbyStage.InviteAnchor(i) : LobbyStage.Anchor(i), out var at);
                plate.style.display = front ? DisplayStyle.Flex : DisplayStyle.None;
                if (!front) continue;
                plate.style.left = at.x;
                plate.style.top = invite ? at.y - D(30f) : at.y + D(i == 0 ? 21f : 14f);
            }
            for (int i = 0; i < plateVoices.Count && i < lineup.Count; i++) DrawVoice(i);
            PlaceVoiceMenu();
            return true;
        }

        // A point of the stage on the panel, from the camera's viewport and the panel's own size: the same on screen and in
        // a capture drawn to a texture (RuntimePanelUtils goes through Screen.height, which a batch capture does not have).
        bool OnPanel(Vector3 world, out Vector2 at)
        {
            at = default;
            var view = lineupCamera.WorldToViewportPoint(world);
            if (view.z <= 0f) return false;
            var size = root.panel.visualTree.layout.size;
            if (float.IsNaN(size.x) || size.x <= 0f || size.y <= 0f) return false;
            var rect = lineupCamera.rect;
            at = new Vector2((rect.x + view.x * rect.width) * size.x, (1f - (rect.y + view.y * rect.height)) * size.y);
            return true;
        }

        // ---------- settings ----------

        void OnShellSettings()
        {
            if (!lbOn) return;
            bool keys = LobbyPrefs.KeyHints;
            Show(lbChatKey, keys);
            Show(lbGoKey, keys);
            lbArtShown = "?";   // the ticket's picture follows 모드 그림 at the next render
        }

        void UpdateShell()
        {
            if (!lbOn) return;
            if (Tab == LobbyTab.Play && !ModeSelectOpen && !lbModel.Busy && !lbModel.ShowMatch &&
                toastUntil <= 0f && !NameScreen.Showing && !SettingsWindow.IsOpen && Visible(lbHome) &&
                CourtCloset.TryTakeReceipt(out string reward))
                ShowToast(reward);
            TickSlide();
            TickShop();
            TickGoals();
            TickLobbyChat();   // NetworkHudView.Panels.cs
        }

        void ReleaseShell()
        {
            GameSettings.Changed -= OnShellSettings;
        }
    }

    // R1129: the lobby's own switches (설정 panel, 18_Settings): 기물 이름표, 채팅 키 안내 (off: 01_BRIEF "조작 키 안내는 기본
    //숨김"), 모드 그림, 상단 메뉴 전환 효과. Kept with the other settings (GameSettings, "cf.s2." keys).
    public static class LobbyPrefs
    {
        public const string PlatesKey = "lbplate", KeyHintsKey = "lbkeys", ModeArtKey = "lbart", TabSlideKey = "lbmotion";
        public static bool Plates => GameSettings.Bool(PlatesKey, true);
        public static bool KeyHints => GameSettings.Bool(KeyHintsKey, false);
        public static bool ModeArt => GameSettings.Bool(ModeArtKey, true);
        public static bool TabSlide => GameSettings.Bool(TabSlideKey, true);
    }

    // R1129: the small point under the PC lobby's nameplate.
    public sealed class TipMark : VisualElement
    {
        readonly Color color;
        public TipMark(Color color)
        {
            this.color = color;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += context =>
            {
                var r = contentRect;
                if (r.width <= 0f || r.height <= 0f) return;
                var p = context.painter2D;
                p.fillColor = this.color;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f)); p.LineTo(new Vector2(r.width, 0f)); p.LineTo(new Vector2(r.width * .5f, r.height));
                p.ClosePath();
                p.Fill();
            };
        }
    }

    // R1129: the approved lobby's sprites (05_Claude_UI_Handoff/assets, copied to Resources/LobbyUi): line icons drawn in
    // white and tinted (speedMark, crown, friends, gear, plus, close, ok, chevron, chat, room, shirt, shield, replay, shift,
    // rays) and colour pictures (jumble, rush, duel, profile, medal, piece0-5, gear0-11).
    public static class LobbyArt
    {
        static readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>();
        static Font face;
        static bool faceTried;

        // Pretendard Bold (SIL OFL 1.1, Resources/Fonts with its licence), the approved lobby's type (01_BRIEF: Pretendard,
        // Noto Sans KR, 맑은 고딕). Hangul, Latin and Cyrillic; a letter it lacks comes from 맑은 고딕 or Microsoft YaHei
        // (the importer's fallbacks). Chinese and Japanese screens keep their body font (RuntimePanels.BodyFont), whose
        // own faces come first; null then.
        public static Font Face
        {
            get
            {
                var script = Loc.Current.Script;
                if (script != Script.Hangul && script != Script.Latin && script != Script.LatinExtended && script != Script.Cyrillic) return null;
                if (face == null && !faceTried)
                {
                    faceTried = true;
                    face = Resources.Load<Font>("Fonts/Pretendard-Bold");
                    if (face == null) Debug.LogWarning("[ChessFight] 로비 글꼴(Resources/Fonts/Pretendard-Bold)을 찾지 못했습니다.");
                }
                return face;
            }
        }

        // The lobby's type on an element and what it holds (the font is inherited).
        public static void Type(VisualElement element)
        {
            var font = Face;
            if (element != null && font != null) element.style.unityFont = font;
        }

        static readonly Dictionary<byte, FontAsset> leaning = new Dictionary<byte, FontAsset>();

        // The ticket's leaning type (01_Lobby, 14_Queue: skew(-8deg) on the big line, -5 on the small one): Pretendard as a
        // font asset of our own whose synthesized italic leans tan = slant / 100 (TextCore's own leans .35, about 19
        // degrees) and whose synthesized bold adds no width of its own (TextCore's widens every letter by 7 % of the size),
        // so the USS letter-spacing is the mockup's. The ticket shows the game's own words only (mode, size, 매칭 중), all
        // in Pretendard; the languages Face leaves out keep their body font.
        public static void Lean(VisualElement element, byte slant)
        {
            var font = Face;
            if (element == null || font == null) return;
            if (!leaning.TryGetValue(slant, out var asset) || asset == null)
            {
                asset = FontAsset.CreateFontAsset(font);
                if (asset == null) return;
                asset.name = "Pretendard lean " + slant;
                asset.italicStyleSlant = slant;
                asset.boldStyleSpacing = 0f;
                leaning[slant] = asset;
            }
            element.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromSDFFont(asset));
        }

        public static Texture2D Court(string id)
        {
            if (loaded.TryGetValue(id, out var texture) && texture != null) return texture;
            return loaded[id] = Resources.Load<Texture2D>("CourtUI/" + id);
        }

        public static Texture2D Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.StartsWith("gear", StringComparison.Ordinal) && name.Length > 4 && char.IsDigit(name[4])) return Court(name);
            if (name.StartsWith("piece", StringComparison.Ordinal) && name.Length == 6 && char.IsDigit(name[5])) return Court(name);
            if (loaded.TryGetValue(name, out var texture) && texture != null) return texture;
            texture = Resources.Load<Texture2D>("LobbyUi/" + name);
            if (texture == null) Debug.LogWarning("[ChessFight] 로비 그림 없음: Resources/LobbyUi/" + name);
            return loaded[name] = texture;
        }
    }
}
