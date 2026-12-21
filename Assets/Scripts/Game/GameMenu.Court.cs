using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    public sealed partial class GameMenu
    {
        // Players actually in the yard. A party that happens to be there is just a subset.
        public struct YardPlayer
        {
            public string Name;
            public bool Self, InParty, Owner;
        }

        GameObject menuHost;
        PanelSettings menuPanel;
        VisualElement curtain;
        readonly Dictionary<Button, Action> clicks = new Dictionary<Button, Action>();
        bool nativeInput;
        int clickAt = -1;
        Vector2 clickPoint;
        string builtLanguage;
        bool builtConfirm;
        float checkAt;
        int memberPage;
        const int PerPage = 4;
        Label queueText;
        string yardKey;
        YardPlayer[] people;

        static VisualElement Block(VisualElement parent, string classes)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string part in classes.Split(' ')) element.AddToClassList(part);
            parent.Add(element);
            return element;
        }

        static Label Words(VisualElement parent, string text, string classes)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            foreach (string part in classes.Split(' ')) label.AddToClassList(part);
            parent.Add(label);
            return label;
        }

        static void Art(VisualElement parent, string id, string style)
            => Block(parent, style).style.backgroundImage = new StyleBackground(LobbyArt.Court(id));

        Button Control(VisualElement parent, string name, string text, string look, Action onClick, string cap = null)
        {
            var result = new Button { name = "cm-" + name, focusable = false, tabIndex = -1, text = "" };
            result.AddToClassList("cm-button");
            foreach (string part in look.Split(' ')) if (part.Length > 0) result.AddToClassList(part);
            Words(result, text, "cm-label");
            if (cap != null) Words(result, cap, "cm-cap");
            parent.Add(result);
            result.SetEnabled(onClick != null);
            if (onClick != null)
            {
                result.RegisterCallback<PointerEnterEvent>(_ => MenuSound.Play(MenuSound.Kind.Hover));
                void Hit()
                {
                    if (!open || current != this || SettingsWindow.IsOpen || !result.enabledInHierarchy || result.panel == null) return;
                    MenuSound.Play(MenuSound.Kind.Click);
                    onClick();
                    checkAt = 0;
                }
                result.clicked += Hit;
                clicks.Add(result, Hit);
            }
            return result;
        }

        void Present(bool show)
        {
            clickAt = -1;
            if (!show)
            {
                if (curtain != null) curtain.style.display = DisplayStyle.None;
                return;
            }
            if (menuHost == null)
            {
                menuHost = new GameObject("Game menu");
                menuHost.transform.SetParent(transform, false);
                var root = RuntimePanels.Create(menuHost, Resources.Load<VisualTreeAsset>("CourtMenu"),
                    Resources.Load<ThemeStyleSheet>("NetworkTheme"), null, new Vector2Int(1280, 720), out menuPanel);
                menuPanel.sortingOrder = 190;
                if (menuPanel.targetTexture != null) menuPanel.colorClearValue = Color.clear;
                root.pickingMode = PickingMode.Ignore;
                root.styleSheets.Add(Resources.Load<StyleSheet>("CourtMenuStyle"));
                curtain = root.Q<VisualElement>("cm-curtain");
                curtain.RegisterCallback<PointerDownEvent>(_ => { nativeInput = true; clickAt = -1; }, TrickleDown.TrickleDown);
            }
            curtain.style.display = DisplayStyle.Flex;
            memberPage = 0;
            RebuildMenu();
        }

        void DestroyMenu()
        {
            if (menuHost != null) Destroy(menuHost);
            if (menuPanel != null) Destroy(menuPanel);
            clicks.Clear();
        }

        void RefreshMenu()
        {
            if (curtain == null || !open) return;
            if (SettingsWindow.IsOpen) { clickAt = -1; return; }
            if (builtConfirm != confirm || builtLanguage != Loc.Lang) RebuildMenu();
            if (yard && Time.unscaledTime >= checkAt)
            {
                checkAt = Time.unscaledTime + .45f;
                var state = ReadYard();
                if (yardKey != state) RebuildMenu();
                else if (queueText != null) queueText.text = Ask(yardStart?.Queue);
            }

            // Same one-frame fallback as the lobby on desktops without pointer events.
            if (nativeInput || curtain.panel == null) return;
            if (clickAt >= 0 && Time.frameCount > clickAt)
            {
                clickAt = -1;
                var panel = curtain.panel;
                var point = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(clickPoint.x, Screen.height - clickPoint.y));
                for (var v = panel.Pick(point); v != null; v = v.parent)
                    if (v is Button b && clicks.TryGetValue(b, out var hit)) { hit(); return; }
            }
            if (Input.GetMouseButtonDown(0)) { clickAt = Time.frameCount; clickPoint = Input.mousePosition; }
        }

        void RebuildMenu()
        {
            curtain.Clear();
            clicks.Clear();
            queueText = null;
            LobbyArt.Type(curtain);
            builtLanguage = Loc.Lang;
            builtConfirm = confirm;
            curtain.EnableInClassList("cm-yard", yard);
            if (yard) { yardKey = ReadYard(); BuildYard(); }
            else BuildPause();
        }

        void BuildPause()
        {
            var panel = Block(curtain, "cm-pause");
            var header = Block(panel, "cm-row cm-between");
            bool done = tutorial && Ask(finished, false);
            bool free = !tutorial || done || Ask(canLeave, true);
            if (!confirm)
            {
                Words(header, Loc.T(tutorial ? "튜토리얼" : "메뉴"), "cm-heading");
                if (tutorial || online) Words(header, Loc.T(tutorial ? "일시정지" : "경기 진행 중"), "cm-state");
                var hint = tutorial ? Ask(progress) : Loc.T("메뉴를 열어도 경기는 멈추지 않아요");
                Words(panel, hint, "cm-note");
                Control(panel, "resume", Loc.T(tutorial ? "튜토리얼로 돌아가기" : "게임으로 돌아가기"), "cm-primary", () => SetOpen(false), "ESC");
                Control(panel, "settings", Loc.T("설정"), "", () => SettingsWindow.Open(), "›");
                Block(panel, "cm-rule");
                Action request = () =>
                {
                    if (done) { Leave(); return; }
                    confirm = true;
                    RebuildMenu();
                };
                var exit = Loc.T(tutorial ? (done ? "로비로 가기" : "튜토리얼 건너뛰기") : "게임 나가기");
                Control(panel, "leave", exit, tutorial ? "" : "cm-leave", free ? request : null);
                if (!free) Words(panel, Ask(locked), "cm-note");
                return;
            }

            Words(header, Loc.T(tutorial ? "튜토리얼을 건너뛸까요?" : "정말 나가시겠습니까?"), "cm-heading cm-question");
            if (tutorial)
            {
                Words(panel, Loc.T("로비로 돌아가고, 튜토리얼은 마친 것으로 처리돼요."), "cm-note");
                Words(panel, Loc.T("설정의 '튜토리얼 다시 하기'로 언제든 다시 할 수 있어요."), "cm-note");
            }
            else
            {
                string cost = online ? Ask(OnlineCost) : "";
                if (cost.Length > 0) Words(panel, cost, "cm-note cm-warning");
                Words(panel, Loc.Again(warning), "cm-note");
            }
            var actions = Block(panel, "cm-row");
            Control(actions, "stay", Loc.T(tutorial ? "계속 배우기" : "남아서 계속하기"), "cm-half", () => { confirm = false; RebuildMenu(); });
            Control(actions, "confirm", Loc.T(tutorial ? "로비로 가기" : "나가기"), tutorial ? "cm-half cm-gap cm-primary" : "cm-half cm-gap cm-red", Leave);
        }

        bool matchingNow, leaderNow, canStartNow, inviteNow;
        string chosen, restriction;
        int size, least;
        int[] sizes;

        string ReadYard()
        {
            matchingNow = Ask(yardMatching, false);
            leaderNow = Ask(yardLead, false);
            inviteNow = Ask(yardStart?.CanInvite, false);
            canStartNow = !matchingNow && Ask(yardStart?.Shown, false);
            chosen = canStartNow ? Ask(yardStart.Mode) : "";
            restriction = canStartNow ? Ask(yardStart.Blocked) : "";
            try
            {
                people = yardStart?.Players?.Invoke();
                sizes = canStartNow ? yardStart.Sizes?.Invoke() : null;
                size = canStartNow ? yardStart.Size?.Invoke() ?? 0 : 0;
                least = canStartNow ? yardStart.Least?.Invoke() ?? 0 : 0;
            }
            catch (Exception e) { Debug.LogException(e); people = null; sizes = null; canStartNow = false; }
            if (people == null || people.Length == 0)
                people = new[] { new YardPlayer { Name = string.IsNullOrEmpty(PlayerProfile.Name) ? Loc.T("나") : PlayerProfile.Name, Self = true } };
            var key = new System.Text.StringBuilder();
            key.Append(matchingNow).Append(leaderNow).Append(inviteNow).Append(canStartNow).Append(chosen).Append(restriction);
            key.Append('/').Append(size).Append('/').Append(least);
            if (sizes != null) foreach (int n in sizes) key.Append('/').Append(n);
            foreach (var p in people) key.Append('|').Append(p.Name).Append(p.InParty).Append(p.Owner).Append(p.Self);
            return key.ToString();
        }

        void BuildYard()
        {
            var corner = Block(curtain, "cm-row cm-corner");
            Control(corner, "resume", Loc.T("계속하기"), "cm-ivory cm-corner-button", () => SetOpen(false), "ESC");
            Control(corner, "settings", Loc.T("설정"), "cm-corner-button", () => SettingsWindow.Open());
            var strip = Block(curtain, "cm-side");
            var head = Block(strip, "cm-row cm-between cm-section");
            Words(head, Loc.T("연습장 멤버") + "   " + people.Length, "cm-heading");
            if (inviteNow && yardStart?.InviteParty != null)
                Control(head, "invite", "+  " + Loc.T("파티 초대"), "cm-fit", () => { if (Ask(yardStart.CanInvite, false)) yardStart.InviteParty(); });

            int maxPage = (people.Length - 1) / PerPage;
            memberPage = Mathf.Clamp(memberPage, 0, maxPage);
            for (int i = PerPage * memberPage; i < Mathf.Min(people.Length, PerPage * (memberPage + 1)); i++)
            {
                var p = people[i];
                var row = Block(strip, "cm-row cm-person");
                Art(row, "piece0", "cm-face");
                Words(row, p.Name, "cm-nick");
                if (p.Owner) Art(row, "i-crown", "cm-crown");
                if (p.Self || p.InParty) Words(row, Loc.T(p.Self ? "나" : "파티원"), "cm-state");
            }
            if (maxPage > 0)
            {
                var pages = Block(strip, "cm-row cm-between");
                Control(pages, "prev", "‹", "cm-fit", () => { memberPage--; RebuildMenu(); }).SetEnabled(memberPage > 0);
                Words(pages, (memberPage + 1) + "  /  " + (maxPage + 1), "cm-state");
                Control(pages, "next", "›", "cm-fit", () => { memberPage++; RebuildMenu(); }).SetEnabled(memberPage < maxPage);
            }
            Block(strip, "cm-spacer");
            if (canStartNow)
            {
                var modeRow = Block(strip, "cm-row");
                int index = 0;
                foreach (var info in GameModes.All)
                {
                    if (!info.Playable) continue;
                    string key = info.Key;
                    string style = "cm-half" + (index == 0 ? "" : " cm-gap") + (GameModes.CardKey(chosen) == key ? " cm-ivory" : "");
                    Control(modeRow, "mode-" + index++, Loc.T(info.Name), style, () =>
                    {
                        if (Ask(yardStart.Shown, false) && GameModes.CardKey(Ask(yardStart.Mode)) != key) yardStart.PickMode?.Invoke(key);
                    });
                }
                if (sizes != null && sizes.Length != 0)
                {
                    var sizeRow = Block(strip, "cm-row");
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        int n = sizes[i];
                        var style = "cm-half" + (i == 0 ? "" : " cm-gap") + (n == size ? " cm-ivory" : "");
                        Control(sizeRow, "size-" + n, Loc.F("{0} 대 {1}", n, n), style, () =>
                        {
                            if (Ask(yardStart.Shown, false) && n >= (yardStart.Least?.Invoke() ?? 0)) yardStart.PickSize?.Invoke(n);
                        }).SetEnabled(n >= least);
                    }
                }
                Control(strip, "start", Loc.T("매칭 시작"), "cm-primary cm-middle", () =>
                {
                    if (!Ask(yardStart.Shown, false) || Ask(yardStart.Blocked).Length != 0) return;
                    var start = yardStart.Start;
                    SetOpen(false);
                    start?.Invoke();
                }).SetEnabled(string.IsNullOrEmpty(restriction));
                if (!string.IsNullOrEmpty(restriction)) Words(strip, restriction, "cm-note cm-warning");
            }
            if (matchingNow)
            {
                Words(strip, Loc.T("매칭 중"), "cm-heading");
                queueText = Words(strip, Ask(yardStart?.Queue), "cm-note");
            }
            if (leaderNow)
            {
                var all = Control(strip, "party", Loc.T("파티와 나가기"), "cm-check", () => { withParty = !withParty; RebuildMenu(); });
                if (withParty) Art(all, "i-check", "cm-checked");
                else Block(all, "cm-checked cm-unchecked");
            }
            var actions = Block(strip, "cm-row");
            Control(actions, "lobby", Loc.T("로비로 가기"), "cm-half", () =>
            {
                var go = yardLeave;
                bool all = withParty && Ask(yardLead, false);
                SetOpen(false);
                go?.Invoke(all);
            });
            if (matchingNow)
                Control(actions, "cancel", Loc.T("매칭 취소"), "cm-half cm-gap cm-red", () =>
                {
                    if (!Ask(yardMatching, false)) return;
                    var stop = yardCancel;
                    SetOpen(false);
                    stop?.Invoke();
                });
        }
    }
}
