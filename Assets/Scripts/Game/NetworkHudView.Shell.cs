using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1129 (the user 12-21: "ChessFight의 PC 로비 UI를 승인한 시안에 맞춰 Unity 게임 안에 구현해줘", the handoff folder
    // 05_Claude_UI_Handoff - 01_BRIEF, 02_UNITY, spec/layout-1920.json, screens/): the approved PC lobby over the existing
    // HUD. The old top bar, scrims and "게임 시작" corner go to a hidden attic (their elements stay and are still rendered,
    // so nothing that reads them breaks); in their place:
    //   - the fixed top bar: 로비 / 기물 도감 / 도전과제 / 전적 / 상점 in that order on the left, the yellow leaned highlight
    //     under the current one (순위 lives in 전적 now), and the profile, 친구와 파티 and 설정 on the right;
    //   - the lobby tab's body: the player's nameplate over the pawn, the invite (or 내 파티) square to its right, 채팅
    //     bottom left, and bottom right the mode ticket (mode, size, 모드 변경, the mode's picture sticking out over it) over
    //     룸 입장 and 매칭 시작;
    //   - the other tabs' frame: a dark backdrop and the bottom rail (돌아가기, where you are, the matching badge);
    //   - the slide between bodies, only when one of the five top tabs is clicked (02_UNITY "전환").
    // Sizes are the mockup's 1920 x 1080 pixels times 2/3 (the HUD lays out at 1280 x 720, PanelSettings scale with the
    // screen), so D(px) turns a measured pixel into the panel's unit.
    public sealed partial class NetworkHudView
    {
        static readonly Color LbMain = SlantBox.Hex(0xFFE138), LbDark = SlantBox.Hex(0x111A36), LbOnMain = SlantBox.Hex(0x131528),
                              LbAccent = SlantBox.Hex(0xFF6D36), LbCyan = SlantBox.Hex(0x91F2F6), LbMint = SlantBox.Hex(0x74F5DB);
        const float DesignToPanel = 2f / 3f;
        static float D(float px) => px * DesignToPanel;

        // The five top tabs, their words and their measured boxes (layout-1920.json "tabhome" ... "tabshop").
        static readonly LobbyTab[] TopTabs = { LobbyTab.Play, LobbyTab.Codex, LobbyTab.Goals, LobbyTab.Record, LobbyTab.Shop };
        static readonly string[] TopTabWords = { "로비", "기물 도감", "도전과제", "전적", "상점" };
        static readonly float[] TopTabX = { 62f, 223.08f, 414.06f, 597.98f, 739.09f }, TopTabW = { 161.08f, 190.98f, 183.92f, 141.11f, 141.11f };

        bool lbOn;
        VisualElement lbAttic, lbTop, lbTabsRow, lbRunMark, lbHome, lbStation, lbTicketArt, lbNotes, lbRail, lbQueueBadge, lbPageBack;
        SlantBox lbRunner, lbTicketShape, lbRoomShape, lbGoShape;
        readonly Button[] lbTabButtons = new Button[5];
        readonly Label[] lbTabLabels = new Label[5];
        Button lbProfile, lbFriendsBtn, lbSettingsBtn, lbChatBtn, lbTicket, lbRoomBtn, lbGoBtn, lbBack, lbQueueCancel;
        VisualElement lbFriendsIcon, lbSettingsIcon, lbRoomIcon, lbChangeIcon, lbChatKey, lbGoKey, lbChangeRule;
        Label lbProfileName, lbTicketSmall, lbTicketBig, lbTicketChange, lbGoText, lbRailWhere, lbQueueTime;
        HudModel lbModel;
        string lbArtShown;
        bool lbTicketHot, lbMatchingLook;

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

            // The sub-pages' dark backdrop under the pages (the codex keeps its see-through page over the 3D showcase).
            lbPageBack = Element("lb-page-back", null);
            Element("lb-page-tint", lbPageBack);
            int at = pageShade != null && pageShade.parent == lobbyRoot ? lobbyRoot.IndexOf(pageShade) : 0;
            lobbyRoot.Insert(at, lbPageBack);
            Show(lbPageBack, false);

            BuildHome();
            BuildTopBar();
            BuildRail();
            foreach (var part in new[] { lbTop, lbHome, lbRail }) LobbyArt.Type(part);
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
            lbTop.style.height = D(141.11f);
            lbTabsRow = Element("lb-tabs", lbTop);
            lbTabsRow.style.left = D(62f);
            lbTabsRow.style.top = D(33.5f);
            lbTabsRow.style.width = D(818.2f);
            lbTabsRow.style.height = D(74.11f);

            lbRunner = new SlantBox(11f)
            {
                Fill = LbMain,
                Shadow = SlantBox.Hex(0x091630, .81f), ShadowOffset = new Vector2(D(3.3f), D(6.9f)),
                Checker = SlantBox.Hex(0x131528, .2f), CheckerCell = D(24f), CheckerSpan = D(48f), CheckerHeight = D(36f), CheckerCorner = true,
            };
            // The orange spark over its top right corner (the mockup's clip-path), carried with the highlight.
            var spark = new PolyMark(LbAccent, 11, 15, 45, 55, 47, 0, 67, 4, 58, 55, 92, 28, 100, 53, 51, 81, 0, 29);
            spark.AddToClassList("lb-runner-spark");
            spark.style.top = D(-13.4f);
            spark.style.right = D(-10.2f) - Mathf.Tan(11f * Mathf.Deg2Rad) * D(74.11f) * .5f;
            spark.style.width = D(35.1f);
            spark.style.height = D(35.5f);
            lbRunner.Add(spark);
            lbRunner.AddToClassList("lb-runner");
            lbRunner.style.right = StyleKeyword.Auto;
            lbRunner.style.bottom = StyleKeyword.Auto;
            lbRunner.style.height = Length.Percent(100);
            lbRunner.RegisterCallback<GeometryChangedEvent>(_ => lbRunner.MarkDirtyRepaint());
            lbTabsRow.Add(lbRunner);

            for (int i = 0; i < TopTabs.Length; i++)
            {
                var tab = TopTabs[i];
                var button = Pressable("", "lb-tab snd-tab", lbTabsRow, () => ClickTopTab(tab));
                button.name = "lb-tab-" + tab.ToString().ToLowerInvariant();
                button.style.left = D(TopTabX[i] - TopTabX[0]);
                button.style.width = D(TopTabW[i]);
                var label = Text(Loc.T(TopTabWords[i]), "lb-tab-text", button);
                if (i == 0)
                {
                    label.style.paddingLeft = D(71f - 31.9f);
                    lbRunMark = Element("lb-img lb-runmark", button);
                    lbRunMark.style.backgroundImage = new StyleBackground(LobbyArt.Get("speedMark"));
                    lbRunMark.style.left = D(14.8f);
                    lbRunMark.style.top = D(15.2f);
                    lbRunMark.style.width = D(50f);
                    lbRunMark.style.height = D(40.6f);
                }
                lbTabButtons[i] = button;
                lbTabLabels[i] = label;
                label.RegisterCallback<GeometryChangedEvent>(_ => FlowTabs());
            }

            var tools = Element("lb-tools", lbTop);
            tools.style.right = D(54.7f);
            tools.style.top = D(36.95f);
            tools.style.height = D(67.19f);

            // R1100's FPS chip keeps its place left of the player's name.
            if (perfRule != null) tools.Add(perfRule);
            if (perfChip != null) tools.Add(perfChip);

            lbProfile = Pressable("", "lb-profile snd-open", tools, () => ToggleSide(LbSide.Profile));
            lbProfile.name = "lb-profile";
            var portrait = Element("lb-portrait", lbProfile);
            portrait.style.width = portrait.style.height = D(64.7f);
            portrait.Add(new SlantBox(6f) { Fill = SlantBox.Hex(0x3767D4), Edge = SlantBox.Hex(0xE6ECFF), EdgeWidth = D(2.9f) });
            var face = Element("lb-img lb-face", portrait);
            face.style.backgroundImage = new StyleBackground(LobbyArt.Get("profile"));
            var dot = Element("lb-online", portrait);
            dot.style.width = dot.style.height = D(16.5f);
            lbProfileName = Text("—", "lb-profile-name", lbProfile);
            var rule = Element("lb-tool-rule", lbProfile);
            rule.style.height = D(41.9f);
            rule.style.marginLeft = D(21.9f);

            lbFriendsBtn = Pressable("", "lb-tool snd-open", tools, () => ToggleSide(LbSide.Social));
            lbFriendsBtn.name = "lb-friends";
            lbFriendsIcon = Icon("friends", lbFriendsBtn, D(38f));
            lbSettingsBtn = Pressable("", "lb-tool snd-open", tools, () => ToggleSide(LbSide.Settings));
            lbSettingsBtn.name = "lb-settings";
            lbSettingsIcon = Icon("gear", lbSettingsBtn, D(38f));
            foreach (var b in new[] { lbFriendsBtn, lbSettingsBtn })
            {
                b.style.width = D(54.72f);
                b.style.height = D(67.19f);
                b.style.marginLeft = D(25f);
            }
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
            lbChatBtn = Pressable("", "lb-chat snd-open", lbHome, PressChat);
            lbChatBtn.name = "lb-chat";
            lbChatBtn.style.left = D(54.72f);
            lbChatBtn.style.bottom = D(1080f - 968.66f - 59.52f);
            lbChatBtn.style.height = D(59.52f);
            Icon("chat", lbChatBtn, D(32f));
            Text(Loc.T("채팅"), "lb-chat-text", lbChatBtn);
            lbChatKey = KeyCap("Enter", lbChatBtn);
            var line = new SlantBox(0f);
            line.Gradient(new[] { new Color(1f, 1f, 1f, .6f), new Color(1f, 1f, 1f, 0f) }, new[] { 0f, 1f });
            line.AddToClassList("lb-chat-line");
            line.style.top = StyleKeyword.Auto;
            line.style.left = D(-5.8f);
            line.style.right = D(-69f);
            line.style.bottom = D(-4.2f);
            line.style.height = D(2.7f);
            lbChatBtn.Add(line);

            // The station, bottom right (layout "station": 1249.36, 769, 609.59 x 259.17).
            lbStation = Element("lb-station", lbHome);
            lbStation.style.right = D(1920f - 1858.95f);
            lbStation.style.bottom = D(1080f - 1028.17f);
            lbStation.style.width = D(609.59f);
            lbStation.style.height = D(259.17f);

            lbNotes = Element("lb-notes", lbStation);
            lbNotes.style.bottom = D(259.17f + 52f);
            if (rejoin != null) lbNotes.Add(rejoin);
            if (playNote != null) lbNotes.Add(playNote);

            lbTicket = Pressable("", "lb-ticket snd-open", lbStation, PressTicket);
            lbTicket.name = "lb-ticket";
            lbTicket.style.height = D(136.31f);
            lbTicketShape = new SlantBox(10f)
            {
                Shift = D(12.5f), Bar = SlantBox.Hex(0x9DE4FF), BarWidth = D(7.3f),
                Shadow = SlantBox.Hex(0x121B3B), ShadowOffset = new Vector2(0f, D(4.8f)),
                Checker = SlantBox.Hex(0x78BCFF, .25f), CheckerCell = D(45.7f), CheckerSpan = D(269f),
            };
            TicketColors(false);
            lbTicket.Add(lbTicketShape);
            lbTicket.RegisterCallback<PointerEnterEvent>(_ => { lbTicketHot = true; TicketColors(true); });
            lbTicket.RegisterCallback<PointerLeaveEvent>(_ => { lbTicketHot = false; TicketColors(false); });
            lbTicketArt = Element("lb-img lb-ticket-art", lbTicket);
            lbTicketSmall = Text("", "lb-ticket-small", lbTicket);
            LobbyArt.Lean(lbTicketSmall, 9);   // skew(-5deg)
            // Its place in the USS (.lb-ticket-small, moved down while matching: .lb-wait).
            lbChangeRule = Element("lb-change-rule", lbTicket);
            lbChangeRule.style.left = D(141f);
            lbChangeRule.style.top = D(20f);
            lbChangeRule.style.height = D(18.4f);
            var changeRow = Element("lb-change-row", lbTicket);
            changeRow.style.left = D(166f);
            changeRow.style.top = D(16f);
            lbTicketChange = Text(Loc.T("모드 변경"), "lb-ticket-change", changeRow);
            lbChangeIcon = Icon("shift", changeRow, D(22f));
            lbChangeIcon.AddToClassList("lb-change-icon");
            lbTicketBig = Text("", "lb-ticket-big", lbTicket);
            LobbyArt.Lean(lbTicketBig, 14);    // skew(-8deg)
            // Its place in the USS (.lb-ticket-big; smaller and lower while matching: .lb-wait).

            lbRoomBtn = Pressable("", "lb-act snd-open", lbStation, PressRoom);
            lbRoomBtn.name = "lb-room";
            lbRoomBtn.style.left = 0;
            lbRoomBtn.style.top = D(148.2f);
            lbRoomBtn.style.width = D(216.2f);
            lbRoomBtn.style.height = D(110.97f);
            lbRoomShape = new SlantBox(10f)
            {
                Fill = SlantBox.Hex(0x142148, .93f), Edge = Color.white, EdgeWidth = D(3.07f),
                Shadow = SlantBox.Hex(0x101428), ShadowOffset = new Vector2(0f, D(5.4f)),
            };
            lbRoomBtn.Add(lbRoomShape);
            lbRoomBtn.RegisterCallback<PointerEnterEvent>(_ => { lbRoomShape.Fill = SlantBox.Hex(0x254996); lbRoomShape.Redraw(); });
            lbRoomBtn.RegisterCallback<PointerLeaveEvent>(_ => { lbRoomShape.Fill = SlantBox.Hex(0x142148, .93f); lbRoomShape.Redraw(); });
            var roomRow = Element("lb-act-row", lbRoomBtn);
            lbRoomIcon = Icon("room", roomRow, D(40f));
            Text(Loc.T("연습장 입장"), "lb-room-text", roomRow);

            lbGoBtn = Pressable("", "lb-act lb-go snd-confirm", lbStation, PressGo);
            lbGoBtn.name = "lb-go";
            lbGoBtn.style.right = 0;
            lbGoBtn.style.top = D(148.2f);
            lbGoBtn.style.width = D(382.3f);
            lbGoBtn.style.height = D(110.97f);
            lbGoShape = new SlantBox(10f)
            {
                Fill = LbMain, Shadow = SlantBox.Hex(0xBA7413), ShadowOffset = new Vector2(0f, D(6.1f)),
                Checker = SlantBox.Hex(0x131528, .17f), CheckerCell = D(37f), CheckerSpan = D(116f),
            };
            lbGoBtn.Add(lbGoShape);
            var goRow = Element("lb-act-row", lbGoBtn);
            lbGoText = Text(Loc.T("매칭 시작"), "lb-go-text", goRow);
            lbGoKey = KeyCap("F", goRow);
            lbGoKey.AddToClassList("lb-key-dark");

            foreach (var b in new[] { lbTicket, lbRoomBtn, lbGoBtn })
                b.RegisterCallback<PointerDownEvent>(_ => b.AddToClassList("lb-pressed"), TrickleDown.TrickleDown);
            foreach (var b in new[] { lbTicket, lbRoomBtn, lbGoBtn })
                b.RegisterCallback<PointerUpEvent>(_ => b.RemoveFromClassList("lb-pressed"));
        }

        void TicketColors(bool hot)
        {
            if (lbTicketShape == null) return;
            if (hot) lbTicketShape.Gradient(new[] { SlantBox.Hex(0x1E3A7E), SlantBox.Hex(0x356DD7) }, new[] { 0f, 1f });
            else lbTicketShape.Gradient(new[] { SlantBox.Hex(0x101C3D), SlantBox.Hex(0x101C3D), SlantBox.Hex(0x19367A), SlantBox.Hex(0x2A5BC6) },
                                        new[] { 0f, .12f, .61f, 1f });
        }

        void BuildRail()
        {
            lbRail = Element("lb-rail", lobbyRoot);
            lbRail.style.left = D(54.72f);
            lbRail.style.right = D(54.72f);
            lbRail.style.height = D(103.67f);
            lbBack = Pressable("", "lb-back snd-close", lbRail, PressBack);
            lbBack.name = "lb-back";
            Text(Loc.T("돌아가기"), "lb-back-text", lbBack);
            lbRailWhere = Text("", "lb-rail-where", lbRail);
            LobbyArt.Lean(lbBack, 0);
            LobbyArt.Lean(lbRailWhere, 0);
            lbQueueBadge = Element("lb-queue", lbRail, PickingMode.Position);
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
            Show(goalsPage, tab == LobbyTab.Goals);
            Show(shopPage, tab == LobbyTab.Shop);
            bool page = tab != LobbyTab.Play;
            Show(lbPageBack, page && tab != LobbyTab.Codex);
            if (page && tab != LobbyTab.Codex) SnapPageBack();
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

        // The rail's right side (interactions.js: nothing on the top tabs' own pages, a sub-page's title, the shop's
        // reminder that its prices are the mockup's).
        static string RailWords(LobbyTab tab) => tab switch
        {
            LobbyTab.Rank => Loc.T("전적 · 순위"),
            LobbyTab.Shop => Loc.T("시안용 가격 · 실제 결제 없음"),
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
                    if (!float.IsNaN(size.x)) need = Mathf.Max(need, size.x * 1.06f + (i == 0 ? D(71f - 31.9f) : 0f) + D(48f));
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
            lbRunner.style.left = lbTabWidth[index] > 0f ? lbTabLeft[index] : D(TopTabX[index] - TopTabX[0]);
            lbRunner.style.width = lbTabWidth[index] > 0f ? lbTabWidth[index] : D(TopTabW[index]);
            for (int i = 0; i < lbTabButtons.Length; i++) lbTabButtons[i]?.EnableInClassList("lb-tab-on", i == index);
            if (lbRunMark != null) lbRunMark.style.unityBackgroundImageTintColor = index == 0 ? LbOnMain : Color.white;
        }

        // "돌아가기": the innermost thing shuts (02_UNITY: Esc and 돌아가기 close the innermost first), never a slide.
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
                            Body = Loc.T("게임 모드와 인원을 고르는 화면을 엽니다. 연습장도 여기서 갑니다. 파티원일 때는 파티장이 고릅니다. M 키로도 엽니다.") },
            new GuideStep { Title = Loc.T("연습장 입장"), Targets = () => Named("lb-room"),
                            Body = Loc.T("파티와 함께 연습장에 들어갑니다. 매칭 중에도 들어가 기다릴 수 있고, 상대를 찾으면 자동으로 경기로 이동합니다.") },
            new GuideStep { Title = Loc.T("내 파티"), Targets = Plates,
                            Body = Loc.T("체스판 위의 기물이 지금 파티입니다. 친구 초대로 Steam 친구를 부르고, 다른 사람의 이름표를 누르면 그 사람의 음성을 끌 수 있습니다.") },
            new GuideStep { Title = Loc.T("로비 · 기물 도감 · 도전과제 · 전적 · 상점"),
                            Targets = () => Named("lb-tab-play", "lb-tab-codex", "lb-tab-goals", "lb-tab-record", "lb-tab-shop"),
                            Body = Loc.T("기물 도감에서 기물마다 스킬을, 전적에서 지난 경기와 순위를, 상점에서 꾸미기 아이템을 봅니다. 로비를 누르면 이 화면으로 돌아옵니다.") },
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
            Enable(lbTicket, m.Online);
            // The ticket's picture: Pawn Rush's crash, Sword Fight's duel (smaller while matching, .lb-wait); 설정 → 모드 그림.
            string art = !LobbyPrefs.ModeArt || mode == null ? null : MatchFormat.Fixed(m.ModeKey) > 0 ? "duel" : "jumble";
            if (art != lbArtShown)
            {
                lbArtShown = art;
                if (lbTicketArt != null)
                {
                    lbTicketArt.style.backgroundImage = art != null ? new StyleBackground(LobbyArt.Get(art)) : StyleKeyword.None;
                    lbTicketArt.EnableInClassList("lb-art-duel", art == "duel");
                }
            }
            Show(lbTicketArt, art != null);

            // 룸 입장: the mode page's 사용자 지정 경기 (a room for friends, or a number to join). The mockup's 로비로 is the
            // social room's, which this game has not got (its rooms are MatchLoader's room screen, R782).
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
            if (lbGoShape != null)
            {
                // Waiting, the button stands upright and white (14_Queue), its shadow still the yellow one's.
                var fill = white ? Color.white : goOn ? LbMain : SlantBox.Hex(0xC9BE7A);
                float lean = white ? 0f : 10f;
                if (lbGoShape.Fill != fill || lbGoShape.Lean != lean)
                {
                    lbGoShape.Fill = fill;
                    lbGoShape.Lean = lean;
                    lbGoShape.Checker = SlantBox.Hex(0x131528, white ? .08f : .17f);
                    lbGoShape.Redraw();
                }
            }

            // The rail's matching badge (a matching goes on whatever tab is up - 16_QueueInShop).
            Show(lbQueueBadge, searching && !ModeSelectOpen);   // over the mode page its own bar says it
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

        // ---------- the nameplates and the invite square, where the old ones stood ----------

        // The user (12-21): "로비 카메라 구도는 그냥 전처럼 해" - the stage keeps its camera and its line of party pawns
        // (LobbyStage); only the look of what floats over them is the approved one. A nameplate: a dark leaned plate with a
        // yellow edge, the crown, the name, a small point under it, its point on the pawn's anchor (LobbyStage.Anchor).
        // The crown is the party's leader's, and a player on their own leads their own party (01_Lobby; R796 kept it off a
        // lone player's plate, the approved lobby puts it back on).
        void PcNameplate(LineupEntry entry, VisualElement row, VisualElement plate)
        {
            plate.AddToClassList("lb-plate");
            row.AddToClassList("lb-plate-row");
            row.Q(className: "plate-crown")?.RemoveFromHierarchy();   // the old brass crown; the approved one goes below
            // Mine has the yellow edge (01_Lobby); the other pawns' plates the ticket's pale blue, so mine stands out.
            var back = new SlantBox(12f) { Fill = LbDark, Bar = entry.Me ? LbMain : SlantBox.Hex(0x9DE4FF), BarWidth = D(6.5f) };
            row.Insert(0, back);
            bool alone = true;
            foreach (var other in lineup) if (!other.Me && !other.Invite && !other.Bot) alone = false;
            if (entry.Leader || (entry.Me && alone))
            {
                var crown = Element("lb-img lb-plate-crown", null);
                crown.style.backgroundImage = new StyleBackground(LobbyArt.Get("crown"));
                crown.style.unityBackgroundImageTintColor = LbMain;
                row.Insert(1, crown);
            }
            var tip = new TipMark(LbDark);
            tip.AddToClassList("lb-plate-tip");
            plate.Add(tip);
        }

        // The invite spot as the approved square (01_Lobby): cream, turned -4 degrees, a dark edge and hard shadow, the plus
        // upright on it, the spark over its corner, 친구 초대 under it; yellow and turned the other way under the pointer.
        // It opens 친구와 파티. Centred on the old spot's anchor (LobbyStage.InviteAnchor, over the brass ring).
        VisualElement ShellInviteSpot()
        {
            var spot = Element("lb-invite-spot", null);
            var hit = Pressable("", "lb-side-square snd-open", spot, () => OpenSide(LbSide.Social));
            hit.name = "lb-invite";
            hit.style.width = hit.style.height = D(79.7f);
            inviteButtons.Add(hit);   // leaves the fallback router's map with the lineup (SetLineup)
            var shadow = Element("lb-side-shadow", hit);
            shadow.style.left = D(6f);
            shadow.style.top = D(7.1f);
            Element("lb-side-face", hit);
            Icon("plus", hit, D(44.6f)).AddToClassList("lb-side-plus");
            var spark = new PolyMark(SlantBox.Hex(0xFFE330), 6, 56, 3, 12, 18, 10, 20, 44, 38, 0, 58, 10, 35, 63, 89, 38, 94, 60, 13, 84)
            {
                ShadowColor = SlantBox.Hex(0x171B49), ShadowOffset = new Vector2(0f, D(2.5f)),
            };
            spark.AddToClassList("lb-side-spark");
            spark.style.top = D(-16.7f);
            spark.style.right = D(-24f);
            spark.style.width = D(42.4f);
            spark.style.height = D(41.3f);
            hit.Add(spark);
            Text(Loc.T("친구 초대"), "lb-side-words", spot);
            return spot;
        }

        // PlaceLineup for the approved look: every plate on its pawn's anchor, the invite squares on theirs (설정 → 기물
        // 이름표 hides the names, not the invite).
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
                plate.style.top = invite ? at.y - D(39.85f) : at.y;   // the square's middle on the anchor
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

        public static Texture2D Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (loaded.TryGetValue(name, out var texture) && texture != null) return texture;
            texture = Resources.Load<Texture2D>("LobbyUi/" + name);
            if (texture == null) Debug.LogWarning("[ChessFight] 로비 그림 없음: Resources/LobbyUi/" + name);
            return loaded[name] = texture;
        }
    }
}
