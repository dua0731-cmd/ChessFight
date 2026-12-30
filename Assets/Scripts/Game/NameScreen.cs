using System;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The name screen (R84, Docs/Architecture/UI.md §15), shown the first time the
    // game starts, between the title and the lobby: a walnut background with a
    // pattern of little pieces, a pawn slowly turning on the right (R1135: the
    // game's own, NameStage, its name over it as in the lobby), and on
    // the left one field. Beside the count "n / 12" sits "추천 이름"; it floats a
    // suggested name over the field, taken with a click. A name that may not be
    // used shows why in place of the count (PlayerNames). Enter or the gold
    // button confirms; the title screen's controller then runs the transition.
    // Built `renaming` (R85: the title screen's "이름 바꾸기" or the lobby's
    // own-name button, through NameChange) it says "이름 바꾸기", shows the
    // current name, and "돌아가기" or Esc leaves it as it was (Cancelled).
    //
    // Clicks are read from the mouse (like the title's start plate), so the screen
    // also works where UI Toolkit pointer events do not arrive.
    [DisallowMultipleComponent]
    public sealed class NameScreen : MonoBehaviour
    {
        // While one is up, the lobby's shortcuts and the chat stand down (its
        // field has the keys) and the chat box is hidden.
        public static bool Showing => current != null;
        static NameScreen current;
        /// <summary>It lies over the whole window: what is under it need not be drawn. From the moment it is built, not only
        /// once it is ready: the closed board of the transition lies over both until then (R1180).</summary>
        public static bool Covers => current != null;

        // Over the title's HUD (0), under the chat (50) and the settings window (200).
        const float SortingOrder = 20f;
        const int ImeWaitFrames = 30;
        // The plate's release plays before the transition starts.
        const float ConfirmDelay = .35f;

        static readonly (float at, Color c)[] Silver =
        {
            (0f, Hex(0xFFFFFF)), (.28f, Hex(0xE4E9EE)), (.49f, Hex(0xA3AEB9)), (.53f, Hex(0x66707B)), (.76f, Hex(0xBCC5CE)), (1f, Hex(0xF2F5F8))
        };

        public bool Ready { get; private set; }
        // Where the pawn stands, as a fraction of the screen (0..1 from the top left):
        // the transition closes its king-shaped hole there.
        public Vector2 PawnAt => Fraction(pawnBox, new Vector2(250f, 270f));
        public event Action<string> Confirmed;
        // "돌아가기" or Esc while renaming: the name stays as it was.
        public event Action Cancelled;

        PanelSettings ownedPanel;
        VisualElement root, fieldBox, bubble, startButton, suggestButton, pawnBox, dice, backButton, ribbon;
        TextField field;
        Label placeholder, counter, bubbleText, startText, ribbonText;
        NameStage stage;
        Camera under;   // the title's, not drawn while this lies over it (the lobby sees to its own)
        int underMask;
        bool turning, caretPlaced;
        float turnFrom, ribbonShown;
        readonly System.Random random = new System.Random();
        string suggestion = "";
        bool renaming, confirming, leaving, fromSuggestion;
        float confirmAt = -1, diceTurn, diceShown, bubbleShownAt = -10;
        int submitFrame = -1, builtFrame;
        RenderTexture pawnShown;   // what the pawn's box was given (ShowPawn)
        // The pawn is only a picture on this screen: never wait longer for it than this (seconds).
        const float PawnWait = 1f;
        float builtAt;
        VisualElement pressedOn;

        public void Build(string prefill, bool renaming = false)
        {
            this.renaming = renaming;
            root = RuntimePanels.Create(gameObject, Resources.Load<VisualTreeAsset>("NameHud"),
                                        Resources.Load<ThemeStyleSheet>("NetworkTheme"), null,
                                        new Vector2Int(1280, 720), out ownedPanel);
            if (root == null) return;
            if (ownedPanel != null) ownedPanel.sortingOrder = SortingOrder;
            IntroFlowStyle.Apply(root);
            fieldBox = root.Q<VisualElement>("name-field-box");
            field = root.Q<TextField>("name-field");
            ImeGuard.Watch(field);   // R530: the IME on only while typing here (Korean names)
            FieldCaret.Attach(field, new Color(.886f, .722f, .4f));
            placeholder = root.Q<Label>("name-placeholder");
            counter = root.Q<Label>("name-counter");
            suggestButton = root.Q<VisualElement>("name-suggest");
            dice = root.Q<VisualElement>("name-dice");
            bubble = root.Q<VisualElement>("name-bubble");
            bubbleText = root.Q<Label>("name-bubble-text");
            startButton = root.Q<VisualElement>("name-start");
            startText = root.Q<Label>("name-start-text");
            ribbon = root.Q<VisualElement>("name-ribbon");
            ribbonText = root.Q<Label>("name-ribbon-text");
            pawnBox = root.Q<VisualElement>("name-pawn");
            backButton = root.Q<VisualElement>("name-back");
            if (fieldBox == null || field == null || counter == null || suggestButton == null || bubble == null || startButton == null || pawnBox == null || backButton == null)
            { Debug.LogError("[ChessFight] NameHud.uxml의 이름이 NameScreen과 맞지 않습니다."); root = null; return; }
            current = this;

            var backdrop = root.Q<VisualElement>("name-backdrop");
            var picture = StreamingArt.Picture(StreamingArt.NameBackdrop);
            if (backdrop != null && picture != null) backdrop.style.backgroundImage = new StyleBackground(picture);
            root.Q<VisualElement>("name-screen")?.EnableInClassList("name-renaming", renaming);
            string now = PlayerNames.Tidy(prefill ?? "");
            SetText("name-note", renaming ? (now != "" ? Loc.F("지금 이름: {0}", now) : "") : Loc.T("나중에 언제든 바꿀 수 있어요"));
            var title = root.Q<VisualElement>("name-title");
            title?.Add(SilverText(renaming ? Loc.T("이름 바꾸기") : Loc.T("이름을 정해 주세요"), 52f, 560f, 62f));
            var rule = root.Q<VisualElement>("name-rule-silver");
            if (rule != null) rule.style.backgroundImage = new StyleBackground(MenuArt.Line(new Color(.863f, .886f, .91f, 1f), new Color(.863f, .886f, .91f, 0f)));

            stage = NameStage.Open(transform);
            var rings = root.Q<VisualElement>("name-rings");
            if (rings != null) rings.generateVisualContent += PaintRings;
            var shade = root.Q<VisualElement>("name-shade");
            if (shade != null) shade.style.backgroundImage = new StyleBackground(MenuArt.RadialTexture());
            dice.generateVisualContent += PaintDice;
            ChunkyButtons.Springy(startButton);
            ChunkyButtons.Springy(suggestButton);
            ChunkyButtons.Springy(bubble);
            ChunkyButtons.Springy(backButton);
            foreach (var b in new[] { startButton, suggestButton, backButton }) b.focusable = false;
            PadFocus.Text(field, () => PadFocus.To(startButton));   // R1237
            PadFocus.Mark(bubble);
            PadFocus.First(startButton, 8);
            MenuSound.Wire(root);   // the pointer coming onto a button; the clicks are read here and sound here

            field.maxLength = PlayerNames.MaxLength;
            field.selectAllOnFocus = false;
            field.selectAllOnMouseUp = false;
            field.value = prefill ?? "";
            // Enter, Tab and Esc belong to the screen: left to the field, Enter
            // gives up the focus and Tab moves it away (as in ChatBox).
            field.RegisterCallback<KeyDownEvent>(e =>
            {
                bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.character == '\n' || e.character == '\r';
                if (!enter && e.keyCode != KeyCode.Tab && e.character != '\t' && e.keyCode != KeyCode.Escape) return;
                Swallow(e);
            }, TrickleDown.TrickleDown);
            field.RegisterCallback<NavigationMoveEvent>(Swallow, TrickleDown.TrickleDown);
            field.RegisterCallback<NavigationSubmitEvent>(Swallow, TrickleDown.TrickleDown);
            field.RegisterCallback<NavigationCancelEvent>(Swallow, TrickleDown.TrickleDown);
            field.RegisterValueChangedCallback(_ =>
            {
                if (!fromSuggestion) ShowBubble(false);
                fromSuggestion = false;
                stage.Hop();
            });
            builtFrame = Time.frameCount;
            builtAt = Time.unscaledTime;
            CoverTitle();
            Refresh();
        }

        void Update()
        {
            if (root == null) return;
            // Laid out and drawn once: the transition may open over it.
            if (Time.frameCount > builtFrame + 2)
            {
                bool shown = ShowPawn();
                if (!Ready && (shown || Time.unscaledTime - builtAt > PawnWait))
                {
                    Ready = true;
                    if (!shown) Debug.LogWarning("[ChessFight] Name screen: opened without waiting for the pawn's picture");
                }
            }
            AnimateDice();

            if (confirmAt >= 0)
            {
                if (Time.unscaledTime >= confirmAt) { confirmAt = -1; Confirmed?.Invoke(PlayerNames.Tidy(field.value)); }
                Refresh();
                return;
            }
            bool blocked = SettingsWindow.IsOpen || SceneTransition.Busy || confirming || leaving;
            if (blocked)
            {
                if (Typing && field.focusController?.focusedElement is Focusable focused) focused.Blur();
                submitFrame = -1;
                pressedOn = null;
                turning = false;
                Refresh();
                return;
            }
            if (renaming && LegacyKeys.Down(KeyCode.Escape)) { Back(); Refresh(); return; }

            if (submitFrame >= 0 && Time.frameCount > submitFrame && (Composition() == "" || Time.frameCount > submitFrame + ImeWaitFrames))
            {
                submitFrame = -1;
                Confirm(true);
            }
            else if (submitFrame < 0 && (LegacyKeys.Down(KeyCode.Return) || LegacyKeys.Down(KeyCode.KeypadEnter)))
                submitFrame = Time.frameCount;

            Clicks();
            // The field keeps the keys: a click elsewhere takes the focus, so it is
            // handed back for the next key.
            if (!Typing && !MouseHeld())
            {
                field.Focus();
                if (!caretPlaced) field.SelectRange(field.value.Length, field.value.Length);   // behind the name that is there
                caretPlaced = true;
            }
            Refresh();
        }

        void Clicks()
        {
            // R1237: by controller; the mouse is not where it presses.
            var took = Shown(bubble) && PadFocus.Took(bubble) ? bubble : PadFocus.Took(suggestButton) ? suggestButton
                     : PadFocus.Took(startButton) ? startButton : renaming && PadFocus.Took(backButton) ? backButton : null;
            if (took != null) { pressedOn = null; Clicked(took); return; }
            bool down, up;
            Vector2 mouse;
            try { down = Input.GetMouseButtonDown(0); up = Input.GetMouseButtonUp(0); mouse = Input.mousePosition; }
            catch (InvalidOperationException) { return; }
            if (!down && !up && !turning) return;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(mouse.x, Screen.height - mouse.y));
            if (turning)
            {
                stage.Turn((turnFrom - point.x) * .6f);
                turnFrom = point.x;
                if (up || !MouseHeld()) turning = false;   // let go outside the window, it is never told
                return;
            }
            VisualElement hit = null;
            if (Shown(bubble) && bubble.worldBound.Contains(point)) hit = bubble;
            else if (suggestButton.worldBound.Contains(point)) hit = suggestButton;
            else if (startButton.worldBound.Contains(point)) hit = startButton;
            else if (renaming && backButton.worldBound.Contains(point)) hit = backButton;
            if (down)
            {
                pressedOn = hit;
                turning = hit == null && pawnBox.worldBound.Contains(point);   // a drag turns the pawn
                turnFrom = point.x;
                return;
            }
            var pressed = pressedOn;
            pressedOn = null;
            if (hit == null || hit != pressed) return;
            Clicked(hit);
        }

        void Clicked(VisualElement hit)
        {
            if (hit == bubble) TakeSuggestion();
            else if (hit == suggestButton) Suggest();
            else if (hit == startButton) Confirm(false);
            else if (hit == backButton) Back();
        }

        void Suggest()
        {
            MenuSound.Play(MenuSound.Kind.Click);
            string current = Shown(bubble) ? suggestion : PlayerNames.Tidy(field.value);
            suggestion = PlayerNames.Suggest(current, random);
            bubbleText.text = suggestion;
            ShowBubble(true);
            diceTurn += 1f;
        }

        void TakeSuggestion()
        {
            if (suggestion == "") return;
            MenuSound.Play(MenuSound.Kind.Toggle);
            fromSuggestion = true;
            field.value = suggestion;
            ShowBubble(false);
            field.Focus();
            field.SelectRange(suggestion.Length, suggestion.Length);
        }

        // Renaming only: leaves without a change.
        void Back()
        {
            if (!renaming || confirming || leaving) return;
            leaving = true;
            MenuSound.Play(MenuSound.Kind.Close);
            ShowBubble(false);
            Cancelled?.Invoke();
        }

        void Confirm(bool byKey)
        {
            if (confirming || leaving) return;
            var verdict = PlayerNames.Check(field.value, false);
            if (!verdict.Ok) return;
            confirming = true;
            MenuSound.Play(MenuSound.Kind.MatchStart);   // R1184 (user 12-25, "게임 시작은 전 버전이 더 낫고"): the old confirm, as before
            fromSuggestion = true;
            field.value = PlayerNames.Tidy(field.value);
            ShowBubble(false);
            if (byKey) ChunkyButtons.Pulse(startButton);
            stage.Cheer();
            confirmAt = Time.unscaledTime + ConfirmDelay;
        }

        void ShowBubble(bool show)
        {
            if (bubble == null) return;
            bubble.EnableInClassList("name-bubble-shown", show);
            if (show) bubbleShownAt = Time.unscaledTime;
        }

        // ---------- drawing ----------

        void Refresh()
        {
            string value = field.value ?? "";
            var verdict = PlayerNames.Check(value, Typing && !confirming);
            bool bad = verdict.Error != "";
            counter.text = bad ? verdict.Error : value.Length + " / " + PlayerNames.MaxLength;
            counter.EnableInClassList("name-counter-bad", bad);
            fieldBox.EnableInClassList("name-field-bad", bad);
            fieldBox.EnableInClassList("name-field-on", !bad && Typing);
            if (placeholder != null) placeholder.style.display = value.Length == 0 && Composition() == "" ? DisplayStyle.Flex : DisplayStyle.None;
            FitLetters(value + Composition());

            bool ok = verdict.Ok || confirming;
            startButton.SetEnabled(ok);
            if (startText != null)
                startText.text = renaming ? (confirming ? Loc.T("바꿨어요! 돌아가는 중") : Loc.T("이 이름으로 바꾸기"))
                                          : (confirming ? Loc.T("좋아요! 로비로 가는 중") : Loc.T("이 이름으로 시작"));

            // The name as the lobby will show it over the pawn: it pops up with the first letter.
            if (ribbon != null && ribbonText != null)
            {
                string shown = PlayerNames.Tidy(value + Composition());
                if (shown != "") ribbonText.text = shown;
                ribbonShown = Mathf.MoveTowards(ribbonShown, shown != "" ? 1f : 0f, Time.unscaledDeltaTime / (GameSettings.ReduceShake ? .01f : .16f));
                float size = ribbonShown * (1f + .16f * Mathf.Sin(ribbonShown * Mathf.PI));
                ribbon.style.scale = new Scale(new Vector3(size, size, 1f));
            }

            // The suggestion pops in.
            float pop = Mathf.Clamp01((Time.unscaledTime - bubbleShownAt) / .18f);
            float scale = 1f - .08f * (1f - pop) * (1f - pop);
            bubble.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        // Twelve Korean letters are wider than the field at its own size: they get a little smaller, so the first stays in view.
        const float LetterSize = 30f, LeastLetterSize = 18f, CaretRoom = 7f;
        string fitted;

        void FitLetters(string words)
        {
            var letters = field.Q<TextElement>(className: "unity-text-element");
            float room = letters == null ? 0f : field.parent.contentRect.width - CaretRoom, now = letters == null ? 0f : letters.resolvedStyle.fontSize;
            if (words == fitted || !(room > 1f) || now < 1f) return;
            fitted = words;
            float wide = words == "" ? 0f : letters.MeasureTextSize(words, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * LetterSize / now;
            letters.parent.style.fontSize = wide <= room ? LetterSize : Mathf.Max(LeastLetterSize, Mathf.Floor(LetterSize * room / wide * 2f) / 2f);
        }

        void AnimateDice()
        {
            if (dice == null) return;
            // A quarter turn springs past and settles, like the design's dice icon.
            diceShown = Mathf.Lerp(diceShown, diceTurn, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
            dice.style.rotate = new Rotate(new Angle(diceShown * 360f, AngleUnit.Degree));
        }

        // Text in the silver gradient: the label cut into horizontal bands, each
        // coloured from the gradient at its height (as the result screen's title).
        static VisualElement SilverText(string text, float size, float w, float h)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = 0; box.style.top = 0; box.style.width = w; box.style.height = h;
            int bands = Mathf.RoundToInt(h);   // one a dot or so: with sixteen the silver was in stripes (R1135)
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
                label.style.unityTextAlign = TextAnchor.MiddleLeft;
                label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
                label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.style.color = Sample(Silver, (y0 + y1) / 2f / h);
                clip.Add(label);
                box.Add(clip);
            }
            return box;
        }

        static void PaintDice(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var c = new Color(227 / 255f, 211 / 255f, 184 / 255f);
            float s = 16f / 24f;
            p.strokeColor = c;
            p.lineWidth = 2f * s;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            const float r = 4f;
            float x0 = 3.5f * s, y0 = 3.5f * s, x1 = 20.5f * s, y1 = 20.5f * s, rr = r * s;
            p.MoveTo(new Vector2(x0 + rr, y0));
            p.LineTo(new Vector2(x1 - rr, y0)); p.ArcTo(new Vector2(x1, y0), new Vector2(x1, y0 + rr), rr);
            p.LineTo(new Vector2(x1, y1 - rr)); p.ArcTo(new Vector2(x1, y1), new Vector2(x1 - rr, y1), rr);
            p.LineTo(new Vector2(x0 + rr, y1)); p.ArcTo(new Vector2(x0, y1), new Vector2(x0, y1 - rr), rr);
            p.LineTo(new Vector2(x0, y0 + rr)); p.ArcTo(new Vector2(x0, y0), new Vector2(x0 + rr, y0), rr);
            p.ClosePath();
            p.Stroke();
            p.fillColor = c;
            foreach (var d in new[] { new Vector2(8.5f, 8.5f), new Vector2(12f, 12f), new Vector2(15.5f, 15.5f) })
            {
                p.BeginPath();
                p.Arc(d * s, 1.3f * s, 0f, 360f);
                p.Fill();
            }
        }

        // Two thin gold rings behind the pawn.
        static void PaintRings(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var middle = new Vector2(250f, 252f);
            p.lineWidth = 2f;
            p.strokeColor = new Color(217 / 255f, 174 / 255f, 98 / 255f, IntroFlowStyle.Light(.5f));
            p.BeginPath(); p.Arc(middle, 228f, 0f, 360f); p.Stroke();
            p.lineWidth = 1f;
            p.strokeColor = new Color(217 / 255f, 174 / 255f, 98 / 255f, IntroFlowStyle.Light(.26f));
            p.BeginPath(); p.Arc(middle, 242f, 0f, 360f); p.Stroke();
        }

        // ---------- the pawn ----------

        // Its picture as sharp as the window; the name a little over its head. False until the screen is laid out.
        bool ShowPawn()
        {
            float wide = pawnBox.resolvedStyle.width, high = pawnBox.resolvedStyle.height, all = root.worldBound.width;
            if (float.IsNaN(wide) || wide <= 0f || float.IsNaN(high) || high <= 0f || all <= 0f) return false;
            float dots = Mathf.Clamp(Screen.width / all, 1.5f, 3f);
            var picture = stage.Fit(Mathf.RoundToInt(wide * dots), Mathf.RoundToInt(high * dots));
            // R1194: remembered here, not read back from the style. Read back, a RenderTexture is not there (the getter gives a
            // Texture2D, a Sprite or a VectorImage only), so this never came out true, and the transition stayed shut until
            // it gave up (since R1135). The 12-26 test build's logs: 20.0 s, every time, on three PCs.
            if (pawnShown != picture)
            {
                pawnShown = picture;
                pawnBox.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(picture));
                if (ribbon != null) ribbon.style.bottom = high * stage.HeightAt(NameStage.Head) + 12f;
                return false;   // drawn from the next frame on
            }
            return true;
        }

        void CoverTitle()
        {
            if (LobbyStage.Current != null || Camera.main == null) return;
            under = Camera.main;
            underMask = under.cullingMask;
            under.cullingMask = 0;
        }

        // ---------- helpers ----------

        void SetText(string name, string text)
        {
            var label = root?.Q<Label>(name);
            if (label != null) label.text = text;
        }

        bool Typing
        {
            get
            {
                var focused = field?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == field || field.Contains(focused));
            }
        }

        void Swallow(EventBase e)
        {
            e.StopImmediatePropagation();
            field.focusController?.IgnoreEvent(e);
        }

        Vector2 Fraction(VisualElement element, Vector2 local)
        {
            if (element?.panel == null || root == null) return new Vector2(.5f, .5f);
            var world = element.LocalToWorld(local);
            var size = root.worldBound;
            if (size.width <= 0 || size.height <= 0) return new Vector2(.5f, .5f);
            return new Vector2((world.x - size.x) / size.width, (world.y - size.y) / size.height);
        }

        static bool Shown(VisualElement e) => e != null && e.resolvedStyle.display == DisplayStyle.Flex;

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

        static Color Hex(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

        static Color Sample((float at, Color c)[] stops, float t)
        {
            if (t <= stops[0].at) return stops[0].c;
            for (int i = 1; i < stops.Length; i++)
                if (t <= stops[i].at) return Color.Lerp(stops[i - 1].c, stops[i].c, (t - stops[i - 1].at) / Mathf.Max(1e-5f, stops[i].at - stops[i - 1].at));
            return stops[stops.Length - 1].c;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            if (under != null) under.cullingMask = underMask;
            if (ownedPanel != null) Destroy(ownedPanel);
        }
    }
}
