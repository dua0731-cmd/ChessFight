using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The matching card at the yard's top middle, only in a matching. R1007 (the user 12-05: "매칭 중 연습장을 갔을 때 위에 상단에
    // 나오는 UI를 로비랑 관련 되게", draft A): it is the lobby's own matching card, so the card seen in the lobby is the card that
    // comes along. R1157 (12-23, draft 2-A): the lobby's as it is since R1140 - the leaning plate with the mode's picture, its
    // medallion and the ring going round it (NetworkHud.uss .lb-card, SlantPlate, LobbyArt.ModeEmblem). No buttons on it (R909: the
    // Esc menu calls the matching off). A match found: the lobby's cream card instead (R1148, NetworkHudView.FoundCard).
    //
    // It has a panel of its own, at the lobby's 1280 x 720 and over the yard's other screens: while the Esc menu is open its shade
    // is drawn here, under the card (GameMenu.YardShade), so the card stays lit.
    public sealed partial class PracticeYardHud
    {
        const float MatchOrder = 60f;   // over the chat and the voices (50, 45), under the loading screen (100)

        GameObject matchHost;
        PanelSettings matchPanel;
        VisualElement matchShade, matchCard, matchLine;
        LobbyArt.ModeEmblem matchEmblem;
        Label matchTime, matchMode, matchTitle, matchHint;
        NetworkHudView.FoundCard matchFound;
        bool matchShown;
        float foundAt = -1f;

        void BuildMatch(ThemeStyleSheet theme)
        {
            // Beside this object, not under it: a UI document under another one must share its panel.
            matchHost = new GameObject("Practice Yard Matching");
            matchHost.transform.SetParent(transform.parent, false);
            var screen = matchHost.AddComponent<UIDocument>();
            matchPanel = ScriptableObject.CreateInstance<PanelSettings>();
            matchPanel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            matchPanel.referenceResolution = new Vector2Int(1280, 720);
            matchPanel.match = .5f;
            matchPanel.sortingOrder = MatchOrder;
            if (theme != null) matchPanel.themeStyleSheet = theme;
            screen.panelSettings = matchPanel;
            var all = screen.rootVisualElement;
            all.StretchToParentSize();
            all.pickingMode = PickingMode.Ignore;
            all.style.unityFont = RuntimePanels.BodyFont;
            RuntimePanels.MarkFace(all);
            GamePad.GuardFocus(all);

            matchShade = new VisualElement { pickingMode = PickingMode.Ignore };
            LobbyArt.Fill(matchShade);
            matchShade.style.display = DisplayStyle.None;
            all.Add(matchShade);

            var top = Layer(all);
            top.style.top = 24; top.style.left = 0; top.style.right = 0;
            top.style.alignItems = Align.Center;
            matchCard = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string c in new[] { "fb", "fb-card", "lb-card" }) matchCard.AddToClassList(c);
            matchCard.style.width = 382;
            matchCard.style.marginLeft = 0;
            top.Add(matchCard);
            var art = Part("lb-art");
            art.Add(matchEmblem = new LobbyArt.ModeEmblem());
            var small = Part("row", "lb-small");
            matchTime = Words(small, "lb-size");
            matchLine = new VisualElement { pickingMode = PickingMode.Ignore };
            matchLine.AddToClassList("lb-line");
            small.Add(matchLine);
            matchMode = Words(small, "lb-more");
            matchTitle = Words(matchCard, "lb-name");
            NetworkHudView.KeepIn(matchTitle, 210f, 26f, 15f);
            NetworkHudView.KeepRowIn(small, 210f);
            matchEmblem.Words = new VisualElement[] { matchTitle, small };
            SlantPlate.On(matchCard, true);
            matchCard.style.display = DisplayStyle.None;
            matchFound = new NetworkHudView.FoundCard { Low = true, LowTitle = 24f };   // (one line of words: the yard is played behind it)
            matchFound.style.marginTop = 0;
            NetworkHudView.KeepRowIn(matchFound.Small, 250f);
            top.Add(matchFound);

            // R1022 (the user 12-08: "대기열 중 광장 들어가는 것에 대한 친절도"): under the card, one quiet line saying what happens to
            // the waiting here - the match takes this player along by itself, Esc calls it off.
            matchHint = Words(top, null);
            matchHint.style.fontSize = 13;
            matchHint.style.color = new Color(1f, .97f, .92f, .92f);
            matchHint.style.marginTop = 8;
            matchHint.style.unityFontStyleAndWeight = FontStyle.Bold;
            matchHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            matchHint.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 3f, color = new Color(0f, 0f, 0f, .85f) };
            matchHint.style.display = DisplayStyle.None;

            VisualElement Part(params string[] classes)
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                foreach (string c in classes) e.AddToClassList(c);
                matchCard.Add(e);
                return e;
            }

            static Label Words(VisualElement parent, string className)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                if (className != null) label.AddToClassList(className);
                parent.Add(label);
                return label;
            }
        }

        /// <summary>The matching card (the bootstrap, every refresh): hidden when shown is false. `modeKey` is the mode, `titleText`
        /// the line ("상대를 찾는 중"), `sizeText` ("5 대 5", "" for a mode of one size) and `clockText` the small line over it;
        /// `found` shows the cream card of a match found instead; `hintText` is the line under the card (R1022).</summary>
        public void ShowMatch(bool shown, string modeKey, string titleText, string sizeText, string clockText, bool found = false, string hintText = null)
        {
            if (!built) return;
            matchShown = shown;
            found &= shown;
            matchCard.style.display = shown && !found ? DisplayStyle.Flex : DisplayStyle.None;
            matchFound.style.display = found ? DisplayStyle.Flex : DisplayStyle.None;
            if (!found) foundAt = -1f;
            else
            {
                if (foundAt < 0f) foundAt = Time.unscaledTime;
                matchFound.Say(GameModes.Resolve(modeKey), sizeText ?? "", titleText ?? "");
            }
            if (shown && !found)
            {
                var mode = GameModes.Resolve(modeKey);
                matchEmblem.Show(mode.Key);
                matchEmblem.Searching = true;
                Put(matchTitle, titleText);
                string small = string.IsNullOrEmpty(sizeText) ? clockText : string.IsNullOrEmpty(clockText) ? sizeText : sizeText + "   " + clockText;
                Put(matchTime, small);
                Put(matchMode, Loc.T(mode.Name));
                matchLine.style.display = string.IsNullOrEmpty(small) ? DisplayStyle.None : DisplayStyle.Flex;
            }
            Put(matchHint, shown ? hintText : "");
            StepMatch();

            static void Put(Label label, string text)
            {
                if (label.text != (text ?? "")) label.text = text ?? "";
            }
        }

        // The Esc menu over a matching: its shade under the card, and not the line that says where Esc is.
        void StepMatch()
        {
            float shade = matchShown ? GameMenu.YardShade : 0f;
            if (shade > 0f) GameMenu.TakeShade();
            matchShade.style.display = shade > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            if (shade > 0f) matchShade.style.backgroundColor = new Color(0f, 0f, 0f, StageKit.Darkening(shade));
            if (foundAt >= 0f) matchFound.Step(GameSettings.ReduceShake ? 1f : Mathf.Clamp01((Time.unscaledTime - foundAt) / NetworkHudView.FoundOpens));
            matchHint.style.display = matchHint.text != "" && !GameMenu.IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
