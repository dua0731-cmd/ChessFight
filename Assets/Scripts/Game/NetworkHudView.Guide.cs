using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1022 (the user 12-08, from the 12-07 2 v 2 playtest: "6. 대기열 중 광장 들어가는 것에 대한 친절도", "7. 튜토리얼 연장
    // (로비 화면에서 버튼들 설명 등)"): the tutorial goes on into the lobby as a guided tour - one thing at a time, the
    // rest of the screen dimmed, a gold ring round the button the card talks about (Docs/Player/TUTORIAL_DESIGN_v0.1.md
    // "로비 안내"). Three tours, each shown once at this PC (GameSettings, like tutorialdone):
    //   - the lobby's (guidelobby): the first time the lobby is up and idle - the mode card, 매칭 시작, 연습장, the party on the board, the tabs,
    //     파티, 친구, 정보, the name, then Esc for the settings;
    //   - the mode screen's (guidemodes): the first time the leader opens it - the two mode cards, 방 생성, 방 번호로 참가,
    //     선택 완료, 돌아가기;
    //   - the wait tip (guideyardwait): the first time a matching starts - the lobby's card (or the mode screen's 연습장), "go in
    //     while you wait, the match takes you along when it is found" (item 6).
    // Enter, Space or → is 다음, ← 이전, Esc 건너뛰기 (the tour counts as seen). While a tour is up it takes every click and
    // key of the lobby (a full-screen catcher under its card) and the chat stays shut. A tour broken off by the lobby
    // itself (a match found, an invite taken, the mode screen gone) is not saved: it comes again next time. The
    // settings window's 조작 → 튜토리얼 → "로비 안내 다시 보기" clears the three (SettingsWindow.LobbyGuideReplay).
    // A step whose button is not on the screen just now (a member has no 연습장 to press, nobody on the board) is
    // passed over. Built from code; looks in NetworkHud.uss (".lg-").
    public sealed partial class NetworkHudView
    {
        public const string GuideLobbyKey = "guidelobby", GuideModesKey = "guidemodes", GuideYardWaitKey = "guideyardwait";

        enum GuideTour { None, Lobby, Modes, YardWait }

        sealed class GuideStep
        {
            public string Title, Body;
            // What the ring goes round (their union); null: a card in the middle, nothing ringed.
            public Func<IEnumerable<VisualElement>> Targets;
        }

        VisualElement guideLayer, guideCatcher, guideRing, guideCard;
        readonly VisualElement[] guideDims = new VisualElement[4];
        Label guideKicker, guideTitle, guideBody;
        Button guideNext, guideBack, guideSkip;
        GuideTour guideTour;
        GuideStep[] guideSteps;
        int guideIndex;
        float guideReadyAt = -1f, guideModesAt = -1f;
        int guideClosedFrame = -100;

        /// <summary>No tour starts by itself (the lobby capture tool's pictures, LobbyTabsCapture).</summary>
        public bool GuidesOff { get; set; }

        // A tour is up (or has just gone: its last Enter must not open the chat or press 매칭 시작 the same frame).
        public bool GuideOpen => guideTour != GuideTour.None || Time.frameCount - guideClosedFrame < 3;

        void BuildGuide()
        {
            guideLayer = Element("lg-layer", root);
            guideLayer.style.position = Position.Absolute;
            guideLayer.style.left = 0; guideLayer.style.top = 0; guideLayer.style.right = 0; guideLayer.style.bottom = 0;
            // Takes every click while a tour is up; the card's buttons sit over it.
            guideCatcher = Element("lg-catcher", guideLayer, PickingMode.Position);
            for (int i = 0; i < guideDims.Length; i++) guideDims[i] = Element("lg-dim", guideLayer);
            guideRing = Element("lg-ring", guideLayer);
            guideCard = Element("cp lg-card", guideLayer, PickingMode.Position);
            guideKicker = Text("", "lg-kicker", guideCard);
            guideTitle = Text("", "lg-title", guideCard);
            guideBody = Text("", "lg-body", guideCard);
            var row = Element("row lg-buttons", guideCard);
            guideSkip = GuideButton(Loc.T("건너뛰기"), "fb-wood", row, () => EndGuide(true));
            Element("grow", row);
            guideBack = GuideButton(Loc.T("이전"), "fb-wood", row, () => MoveGuide(-1));
            guideNext = GuideButton(Loc.T("다음"), "fb-gold lg-next", row, () => MoveGuide(1));
            Show(guideLayer, false);

            // The settings window's "로비 안내 다시 보기": the three tours again, the lobby's from the next idle moment.
            SettingsWindow.LobbyGuideReplay = ReplayGuide;
            guideReadyAt = Time.unscaledTime + 1.2f;   // the lobby's stage and layout settle first
        }

        Button GuideButton(string text, string kind, VisualElement row, Action does)
        {
            var button = Pressable("", "fb fb-sm snd-none lg-btn " + kind, row, does);
            Text(text, "fb-text", button);
            return button;
        }

        bool ReplayGuide()
        {
            if (msModel.Busy || SceneTransition.Busy) return false;
            GameSettings.SetBool(GuideLobbyKey, false);
            GameSettings.SetBool(GuideModesKey, false);
            GameSettings.SetBool(GuideYardWaitKey, false);
            SettingsWindow.Close();
            if (ModeSelectOpen) CloseModeSelect(false);
            if (Tab != LobbyTab.Play) SetTab(LobbyTab.Play);
            guideReadyAt = Time.unscaledTime + .3f;
            return true;
        }

        // ---------- the tours ----------

        IEnumerable<VisualElement> Named(params string[] names)
        {
            foreach (var name in names)
            {
                var e = root.Q(name);
                if (e != null) yield return e;
            }
        }

        // The party's nameplates and "+ 친구 초대" spots on the board.
        IEnumerable<VisualElement> Plates()
        {
            foreach (var face in plateFaces) yield return face;
        }

        IEnumerable<VisualElement> ModeCards()
        {
            foreach (var card in msCards) if (card.Playable) yield return card.Root;
        }

        GuideStep[] LobbySteps() => new[]
        {
            new GuideStep { Title = Loc.T("로비에 오신 것을 환영합니다"),
                            Body = Loc.T("여기서 파티를 꾸리고 경기를 찾습니다. 화면의 버튼을 하나씩 알려 드릴게요.") },
            new GuideStep { Title = Loc.T("모드 변경"), Targets = () => Named("mode-card"),
                            Body = Loc.T("지금 고른 모드와 인원입니다. 누르면 모드를 바꾸거나, 방을 만들거나, 방 번호로 들어갈 수 있습니다. 파티원일 때는 파티장이 고릅니다.") },
            new GuideStep { Title = Loc.T("매칭 시작"), Targets = () => Named("play"),
                            Body = Loc.T("위 카드의 모드로 바로 상대를 찾습니다. 파티가 있으면 모두 함께 들어갑니다.") },
            new GuideStep { Title = Loc.T("연습장"), Targets = () => Named("yard"),
                            Body = Loc.T("파티와 함께 연습장에 들어가 자유롭게 연습합니다. 매칭 중에는 모드 카드를 눌러 들어갈 수 있습니다.") },
            new GuideStep { Title = Loc.T("내 파티"), Targets = Plates,
                            Body = Loc.T("체스판 위의 기물이 지금 파티입니다. 빈자리의 '+ 친구 초대'로 Steam 친구를 부르고, 다른 사람의 이름표를 누르면 그 사람의 음성을 끌 수 있습니다.") },
            new GuideStep { Title = Loc.T("위쪽 메뉴"), Targets = () => Named("tab-play", "tab-codex", "tab-goals", "tab-record", "tab-dress"),
                            Body = SteamEdition.Leaderboards
                                ? Loc.T("기물마다의 스킬, 도전과제와 보상, 지난 경기와 Steam 순위표를 봅니다. 경기를 끝까지 하면 받는 왕관으로 상점에서 아이템을 사고 장착하세요. 로비를 누르면 이 화면으로 돌아옵니다.")
                                : Loc.T("기물마다의 스킬, 도전과제와 보상, 지난 경기를 봅니다. 경기를 끝까지 하면 받는 왕관으로 상점에서 아이템을 사고 장착하세요. 로비를 누르면 이 화면으로 돌아옵니다.") },
            new GuideStep { Title = Loc.T("친구"), Targets = () => Named("friends-open"),
                            Body = SteamEdition.PartyBots
                                ? Loc.T("Steam 친구를 파티에 초대하거나 1:1 대화를 보냅니다. 그 옆의 '파티'에서 파티 코드 복사, 코드로 참가, AI 봇, 파티 나가기를 합니다. F 키로도 엽니다.")
                                : Loc.T("Steam 친구를 파티에 초대하거나 1:1 대화를 보냅니다. 그 옆의 '파티'에서 파티 코드 복사, 코드로 참가, 파티 나가기를 합니다. F 키로도 엽니다.") },
            new GuideStep { Title = Loc.T("내 이름"), Targets = () => Named("profile-open"),
                            Body = Loc.T("누르면 게임에서 쓰는 이름을 바꿀 수 있습니다.") },
            // (No word of the chat: there is none in the lobby since 10-17, and Enter is 매칭 시작 here.)
            new GuideStep { Title = Loc.T("설정"), Targets = () => Named("settings-open"),
                            Body = Loc.T("톱니바퀴나 Esc 키로 설정 창을 열어 화면, 소리, 조작 키를 바꿉니다. 튜토리얼과 이 안내는 설정의 조작 탭에서 다시 볼 수 있습니다.") },
        };

        GuideStep[] ModeSteps() => new[]
        {
            new GuideStep { Title = Loc.T("모드 고르기"), Targets = ModeCards,
                            Body = GameModes.FunOffered ? Loc.T("하고 싶은 모드의 카드를 누릅니다. 폰 러쉬는 카드에서 버전도 고릅니다.")
                                                        : Loc.T("하고 싶은 모드의 카드를 누릅니다.") },
            new GuideStep { Title = Loc.T("방 생성"), Targets = () => Named("ms-room"),
                            Body = Loc.T("친구끼리 편을 나눠 하는 방입니다. 모드와 인원을 고르고 방 만들기를 누른 뒤, 방 번호를 친구에게 알려 주세요.") },
            new GuideStep { Title = Loc.T("방 번호로 참가"), Targets = () => Named("ms-code"),
                            Body = Loc.T("친구가 알려 준 방 번호나 파티 코드로 바로 들어갑니다.") },
            new GuideStep { Title = Loc.T("선택 완료"), Targets = () => Named("ms-done"),
                            Body = Loc.T("고른 모드로 정하고 로비로 돌아갑니다. 로비에서 매칭 시작을 누르면 상대를 찾습니다.") },
            new GuideStep { Title = Loc.T("돌아가기"), Targets = () => Named("ms-back"),
                            Body = Loc.T("바꾸지 않고 로비로 돌아갑니다. Esc 키로도 됩니다.") },
        };

        GuideStep[] YardWaitSteps() => new[]
        {
            ModeSelectOpen
                ? new GuideStep { Title = Loc.T("기다리는 동안 연습장으로"), Targets = () => Named("ms-yard"),
                                  Body = Loc.T("매칭은 그대로 계속됩니다. 연습장을 누르면 파티와 함께 들어가 놀며 기다릴 수 있고, 상대를 찾으면 자동으로 경기로 이동합니다.") }
                : new GuideStep { Title = Loc.T("기다리는 동안 연습장으로"), Targets = () => Named("mode-card"),
                                  Body = Loc.T("매칭은 그대로 계속됩니다. 이 카드를 누르면 연습장으로 가는 버튼이 나옵니다. 놀며 기다리면 상대를 찾았을 때 자동으로 경기로 이동합니다.") },
        };

        // ---------- every frame ----------

        // Starts a tour when its moment comes, breaks one off when the lobby moves on under it, and keeps the ring and the
        // card on their button (the layout moves: the lineup follows the stage, the cards lift).
        void StepGuide(bool covered)
        {
            if (guideLayer == null || GuidesOff && guideTour == GuideTour.None) return;
            bool quiet = !covered && !SettingsWindow.IsOpen && !ChatBox.KeysHeld && !IsTyping && root.layout.width > 0f;
            if (guideTour == GuideTour.None)
            {
                if (!ModeSelectOpen) guideModesAt = -1f;
                else if (guideModesAt < 0f) guideModesAt = Time.unscaledTime + .4f;   // the cards finish moving in
                if (!quiet || Time.unscaledTime < guideReadyAt) return;
                if (LobbyGuideDue) StartGuide(GuideTour.Lobby, LobbySteps());
                else if (ModesGuideDue) StartGuide(GuideTour.Modes, ModeSteps());
                else if (YardWaitDue) StartGuide(GuideTour.YardWait, YardWaitSteps());
                return;
            }
            if (!StillFits(guideTour, covered)) { EndGuide(false); return; }
            PlaceGuide();
        }

        bool LobbyGuideDue => !GameSettings.Bool(GuideLobbyKey, false) && Tab == LobbyTab.Play && !ModeSelectOpen && !msModel.Busy
                              && !Visible(codeModal) && !Visible(friendsPanel) && !Visible(partyPanel);

        bool ModesGuideDue => !GameSettings.Bool(GuideModesKey, false) && ModeSelectOpen && !MatchingNow(msModel)
                              && guideModesAt >= 0f && Time.unscaledTime >= guideModesAt && !Visible(codeModal);

        // R1135: matching starts in the lobby now, so the tip comes there (or on the mode screen, opened over it first).
        bool YardWaitDue => !GameSettings.Bool(GuideYardWaitKey, false) && Tab == LobbyTab.Play && MatchingNow(msModel)
                            && msModel.CanBrowseYard && !Visible(codeModal) && !Visible(friendsPanel) && !Visible(partyPanel);

        bool StillFits(GuideTour tour, bool covered)
        {
            if (covered) return false;
            switch (tour)
            {
                case GuideTour.Lobby: return Tab == LobbyTab.Play && !ModeSelectOpen && !msModel.Busy;
                case GuideTour.Modes: return ModeSelectOpen && !MatchingNow(msModel);
                case GuideTour.YardWait: return Tab == LobbyTab.Play && MatchingNow(msModel) && msModel.CanBrowseYard;
                default: return false;
            }
        }

        void StartGuide(GuideTour tour, GuideStep[] steps)
        {
            guideTour = tour;
            guideSteps = steps;
            guideIndex = -1;
            CloseVoiceMenu();
            Show(guideLayer, true);
            guideLayer.BringToFront();
            MenuSound.Play(MenuSound.Kind.Open);
            Debug.Log($"[ChessFight] 로비 안내 시작: {tour}");
            MoveGuide(1);
        }

        /// <summary>One step of the lobby's tour on the screen, for the lobby capture tool's pictures; nothing is saved.</summary>
        public void PreviewGuide(int step)
        {
            if (guideTour == GuideTour.None) StartGuide(GuideTour.Lobby, LobbySteps());
            if (step >= guideSteps.Length || !HasTarget(guideSteps[step], out _)) return;
            guideIndex = step - 1;
            MoveGuide(1);
        }

        // To the next (or the one before) step that has something on the screen to show; past the last one the tour ends.
        void MoveGuide(int by)
        {
            if (guideTour == GuideTour.None || guideSteps == null) return;
            int i = guideIndex + by;
            while (i >= 0 && i < guideSteps.Length && !HasTarget(guideSteps[i], out _)) i += by >= 0 ? 1 : -1;
            if (i >= guideSteps.Length) { EndGuide(true); return; }
            if (i < 0) return;   // nothing before this one
            if (guideIndex >= 0) MenuSound.Play(MenuSound.Kind.Tab);
            guideIndex = i;
            var step = guideSteps[i];
            int shown = 0, at = 0;
            for (int k = 0; k < guideSteps.Length; k++)
            {
                if (!HasTarget(guideSteps[k], out _)) continue;
                shown++;
                if (k <= i) at = shown;
            }
            guideKicker.text = guideTour == GuideTour.Lobby ? Loc.F("로비 안내 {1}쪽 중 {0}쪽", at, shown)
                             : guideTour == GuideTour.Modes ? Loc.F("게임 모드 안내 {1}쪽 중 {0}쪽", at, shown)
                             : Loc.T("매칭 중 안내");
            guideTitle.text = step.Title;
            guideBody.text = step.Body;
            bool last = at >= shown;
            SetText(guideNext, !last ? Loc.T("다음") : guideTour == GuideTour.Lobby ? Loc.T("시작하기") : Loc.T("알겠어요"));
            Show(guideBack, at > 1);
            Show(guideSkip, shown > 1 && !last);
            PlaceGuide();
        }

        // `seen`: finished or skipped - saved, not shown again. Otherwise broken off by the lobby, shown again next time.
        void EndGuide(bool seen)
        {
            if (guideTour == GuideTour.None) return;
            string key = guideTour == GuideTour.Lobby ? GuideLobbyKey : guideTour == GuideTour.Modes ? GuideModesKey : GuideYardWaitKey;
            if (seen)
            {
                GameSettings.SetBool(key, true);
                MenuSound.Play(MenuSound.Kind.Close);
            }
            Debug.Log($"[ChessFight] 로비 안내 {(seen ? "마침" : "멈춤")}: {guideTour} ({guideIndex + 1} / {guideSteps?.Length ?? 0})");
            guideTour = GuideTour.None;
            guideSteps = null;
            guideIndex = -1;
            guideClosedFrame = Time.frameCount;
            guideReadyAt = Time.unscaledTime + .5f;   // the next tour (the mode screen's) not on the same click
            Show(guideLayer, false);
        }

        // The tour's keys (Shortcuts hands them all here while it is up).
        void GuideKeys()
        {
            if (LegacyKeys.Down(KeyCode.Escape)) { EndGuide(true); return; }
            if (LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter) || LegacyKeys.Down(KeyCode.Space)
                || LegacyKeys.Down(KeyCode.RightArrow)) { MoveGuide(1); return; }
            if (LegacyKeys.Down(KeyCode.LeftArrow) || LegacyKeys.Down(KeyCode.Backspace)) MoveGuide(-1);
        }

        // ---------- placing ----------

        // The union of a step's targets on the screen, in the layer's space; false when it has targets and none shows.
        bool HasTarget(GuideStep step, out Rect rect)
        {
            rect = default;
            if (step.Targets == null) return true;
            var list = step.Targets();
            if (list == null) return false;
            bool any = false;
            foreach (var e in list)
            {
                if (!ShownDeep(e)) continue;
                var r = guideLayer.WorldToLocal(e.worldBound);
                if (float.IsNaN(r.width) || r.width < 2f || r.height < 2f) continue;
                rect = any ? Rect.MinMaxRect(Mathf.Min(rect.xMin, r.xMin), Mathf.Min(rect.yMin, r.yMin),
                                             Mathf.Max(rect.xMax, r.xMax), Mathf.Max(rect.yMax, r.yMax)) : r;
                any = true;
            }
            return any;
        }

        // Shown on the screen: it and every parent displayed.
        static bool ShownDeep(VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        void PlaceGuide()
        {
            if (guideIndex < 0 || guideSteps == null) return;
            var step = guideSteps[guideIndex];
            float w = guideLayer.layout.width, h = guideLayer.layout.height;
            if (float.IsNaN(w) || w <= 0f) return;
            float cw = 400f, ch = float.IsNaN(guideCard.layout.height) || guideCard.layout.height < 10f ? 180f : guideCard.layout.height;
            guideCard.style.width = cw;
            Rect r = default;
            bool ringed = step.Targets != null && HasTarget(step, out r);
            if (!ringed)
            {
                // A card in the middle over the whole screen dimmed.
                Dim(0, 0f, 0f, w, h);
                for (int i = 1; i < guideDims.Length; i++) Show(guideDims[i], false);
                Show(guideRing, false);
                Place(guideCard, (w - cw) / 2f, (h - ch) / 2f);
                return;
            }
            const float pad = 6f;
            var hole = Rect.MinMaxRect(Mathf.Max(0f, r.xMin - pad), Mathf.Max(0f, r.yMin - pad), Mathf.Min(w, r.xMax + pad), Mathf.Min(h, r.yMax + pad));
            Dim(0, 0f, 0f, w, hole.yMin);
            Dim(1, 0f, hole.yMax, w, h - hole.yMax);
            Dim(2, 0f, hole.yMin, hole.xMin, hole.height);
            Dim(3, hole.xMax, hole.yMin, w - hole.xMax, hole.height);
            Show(guideRing, true);
            Place(guideRing, hole.xMin, hole.yMin);
            guideRing.style.width = hole.width;
            guideRing.style.height = hole.height;
            guideRing.style.opacity = .6f + .4f * (.5f + .5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 1.6f));
            // Under the button if there is room, else over it, else beside it; kept on the screen.
            const float gap = 14f, edge = 12f;
            float x = Mathf.Clamp(hole.center.x - cw / 2f, edge, w - cw - edge), y;
            if (hole.yMax + gap + ch <= h - edge) y = hole.yMax + gap;
            else if (hole.yMin - gap - ch >= edge) y = hole.yMin - gap - ch;
            else
            {
                y = Mathf.Clamp(hole.center.y - ch / 2f, edge, h - ch - edge);
                x = hole.xMin - gap - cw >= edge ? hole.xMin - gap - cw : Mathf.Min(hole.xMax + gap, w - cw - edge);
            }
            Place(guideCard, x, y);
        }

        void Dim(int i, float x, float y, float width, float height)
        {
            var d = guideDims[i];
            Show(d, width > 0f && height > 0f);
            Place(d, x, y);
            d.style.width = Mathf.Max(0f, width);
            d.style.height = Mathf.Max(0f, height);
        }

        static void Place(VisualElement e, float x, float y)
        {
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
        }
    }
}
