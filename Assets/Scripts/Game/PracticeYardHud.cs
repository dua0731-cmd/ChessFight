using System;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The practice yard's screen (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md, R870; laid out again in R891 - user 11-28:
    // "오른쪽에서 연습장에서 할 것이랑 밑에 조작키 가이드 지워주고 UI배치를 모던하게 다시 해"). Nothing stands on the
    // screen all the time any more: no list of things to do, no row of keys. What is there comes when it has something
    // to say and goes again, all of it down the middle of the screen, on dark glass with a hairline edge:
    //   top     the matching card (only in a matching; R1007: the lobby's own matching card) - the turning gold ring,
    //           "상대를 찾는 중" over the time, the mode in a pill; no buttons (R909);
    //   bottom  the status card - one thing at a time: the flying lesson's step, the chess game's turn, the keyboard's
    //           tune, the clone loop's recording - a small gold label, a line of words, a thin line of progress;
    //           over it a short notice (a pill: "[F] 키를 눌러 독수리에 올라타세요", "체크메이트!") for a few seconds;
    //           over that a question with its answers as buttons when one is asked (R892: the chess board's
    //           "체스를 시작하시겠습니까?"), and the hold bar (getting off the eagle);
    //   middle  a line under the middle of the screen: what the mouse buttons do in the snow, the first few times (R1159 ②).
    // Each fades and slides a little as it comes and goes. Built from code, plain VisualElements only (HANDOFF rule
    // 6), on an object of its own. The yard (RagdollLab PracticeYardCourse and its games) says what it shows; in a
    // matching, PracticeYardBootstrap fills the card and takes its two buttons.
    //
    // While the mouse is over the matching card the clicks are the card's, not the camera's (GameSettings.PointerTaken).
    public sealed partial class PracticeYardHud : MonoBehaviour
    {
        static readonly Color Ink = new Color(.98f, .97f, .94f);
        static readonly Color Gold = new Color(1f, .80f, .30f);
        static readonly Color Glass = new Color(.055f, .055f, .075f, .80f);
        static readonly Color Edge = new Color(1f, 1f, 1f, .11f);
        static readonly Color Track = new Color(1f, 1f, 1f, .14f);

        public static PracticeYardHud Current { get; private set; }

        /// <summary>The local pawn rides an eagle. Set by the yard.</summary>
        public static bool Riding { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Riding = false; }


        UIDocument document;
        PanelSettings owned;
        VisualElement root, bottom, holdBox, holdFill, statusCard, statusTrack, statusFill, toast, askCard, askRow, keysCard;
        Label askTitle;
        Action<int> askChosen;
        bool askOn;
        float askShown;
        int askCount;
        Label toastText, holdLabel, statusKicker, statusWords, keysText;
        bool taking, built, statusOn, toastOn, keysOn;
        float noticeUntil = -1f, statusShown, toastShown, keysShown;

        /// <summary>The yard's screen, made once (the yard's course calls it as it wakes), under `owner` so it goes with
        /// the yard's scene. `owner` must carry no UI document of its own.</summary>
        public static PracticeYardHud Ensure(Transform owner)
        {
            if (Current != null) return Current;
            var go = new GameObject("Practice Yard HUD");
            if (owner != null) go.transform.SetParent(owner, false);
            var hud = go.AddComponent<PracticeYardHud>();
            hud.Build(Resources.Load<ThemeStyleSheet>("NetworkTheme"));
            return hud;
        }

        void Build(ThemeStyleSheet theme)
        {
            Current = this;
            document = gameObject.AddComponent<UIDocument>();
            owned = ScriptableObject.CreateInstance<PanelSettings>();
            owned.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            owned.referenceResolution = new Vector2Int(1920, 1080);
            owned.match = .5f;
            if (theme != null) owned.themeStyleSheet = theme;
            document.panelSettings = owned;
            root = document.rootVisualElement;
            root.StretchToParentSize();
            root.pickingMode = PickingMode.Ignore;
            root.style.unityFont = RuntimePanels.BodyFont;

            BuildMatch(theme);   // top middle (PracticeYardHud.Match.cs)

            // Under the middle of the screen, clear of the player's own piece: what the mouse buttons do (Keys).
            var middle = Layer(root);
            middle.style.top = new Length(63f, LengthUnit.Percent); middle.style.left = 0; middle.style.right = 0;
            middle.style.alignItems = Align.Center;
            keysCard = Sheet(middle, 15);
            keysCard.pickingMode = PickingMode.Ignore;
            keysCard.style.paddingLeft = 18; keysCard.style.paddingRight = 18;
            keysCard.style.paddingTop = 6; keysCard.style.paddingBottom = 6;
            keysText = Text(keysCard, "", 17, Ink, true);
            keysCard.style.display = DisplayStyle.None;

            // Bottom middle, from the top down: the hold bar, the notice, the status card.
            // R1174: over the stamina bar (Update keeps them there at every window size).
            bottom = Layer(root);
            bottom.style.bottom = 44; bottom.style.left = 0; bottom.style.right = 0;
            bottom.style.alignItems = Align.Center;

            holdBox = Sheet(bottom, 16);
            holdBox.pickingMode = PickingMode.Ignore;
            holdBox.style.alignItems = Align.Center;
            holdBox.style.paddingLeft = 20; holdBox.style.paddingRight = 20;
            holdBox.style.paddingTop = 9; holdBox.style.paddingBottom = 11;
            holdBox.style.marginBottom = 10;
            holdLabel = Text(holdBox, "", 15, Gold, true);
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.width = 200; bar.style.height = 4; bar.style.marginTop = 7;
            bar.style.backgroundColor = Track;
            Round(bar, 2);
            holdBox.Add(bar);
            holdFill = new VisualElement { pickingMode = PickingMode.Ignore };
            holdFill.style.height = 4;
            holdFill.style.backgroundColor = Gold;
            Round(holdFill, 2);
            bar.Add(holdFill);
            holdBox.style.display = DisplayStyle.None;

            toast = Sheet(bottom, 22);
            toast.pickingMode = PickingMode.Ignore;
            toast.style.paddingLeft = 24; toast.style.paddingRight = 24;
            toast.style.paddingTop = 9; toast.style.paddingBottom = 9;
            toast.style.marginBottom = 10;
            toast.style.maxWidth = 1100;
            toastText = Text(toast, "", 19, Ink, true);
            toastText.style.unityTextAlign = TextAnchor.MiddleCenter;
            toastText.style.whiteSpace = WhiteSpace.Normal;
            toast.style.display = DisplayStyle.None;

            // A question with its answers as buttons (R892: "체스를 시작하시겠습니까?"), over the status card.
            askCard = Sheet(bottom, 20);
            askCard.style.alignItems = Align.Center;
            askCard.style.paddingLeft = 34; askCard.style.paddingRight = 34;
            askCard.style.paddingTop = 18; askCard.style.paddingBottom = 18;
            askCard.style.marginBottom = 10;
            askTitle = Text(askCard, "", 24, Ink, true);
            askTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            askRow = new VisualElement();
            askRow.style.flexDirection = FlexDirection.Row;
            askRow.style.marginTop = 14;
            askCard.Add(askRow);
            Hover(askCard);
            askCard.style.display = DisplayStyle.None;

            statusCard = Sheet(bottom, 18);
            statusCard.pickingMode = PickingMode.Ignore;
            statusCard.style.alignItems = Align.Center;
            statusCard.style.paddingLeft = 34; statusCard.style.paddingRight = 34;
            statusCard.style.paddingTop = 14; statusCard.style.paddingBottom = 16;
            statusCard.style.minWidth = 420;
            // R898 (user 11-28, a picture: the words over the label): never wider than the screen leaves room for, and
            // the words as wide as the card so two lines are measured as two (centred on their own they were measured as
            // one line and then wrapped over the label above).
            statusCard.style.maxWidth = new Length(92f, LengthUnit.Percent);
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            statusCard.Add(head);
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.style.width = 7; dot.style.height = 7; dot.style.marginRight = 8;
            dot.style.backgroundColor = Gold;
            Round(dot, 4);
            head.Add(dot);
            statusKicker = Text(head, "", 13, Gold, true);
            statusKicker.style.letterSpacing = 1.4f;
            statusWords = Text(statusCard, "", 24, Ink, true);
            statusWords.style.unityTextAlign = TextAnchor.MiddleCenter;
            statusWords.style.whiteSpace = WhiteSpace.Normal;
            statusWords.style.alignSelf = Align.Stretch;
            statusWords.style.flexShrink = 0;
            statusWords.style.marginTop = 6;
            statusTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            statusTrack.style.height = 3; statusTrack.style.marginTop = 12;
            statusTrack.style.alignSelf = Align.Stretch;
            statusTrack.style.backgroundColor = Track;
            Round(statusTrack, 2);
            statusCard.Add(statusTrack);
            statusFill = new VisualElement { pickingMode = PickingMode.Ignore };
            statusFill.style.height = 3;
            statusFill.style.backgroundColor = Gold;
            Round(statusFill, 2);
            statusTrack.Add(statusFill);
            statusCard.style.display = DisplayStyle.None;
            built = true;
        }

        /// <summary>The automatic check's picture of the screen: draws the whole screen into `target` (null: on the
        /// screen again) - a camera picture does not have the UI on it.</summary>
        public void DrawToForTest(RenderTexture target)
        {
            if (owned != null) owned.targetTexture = target;
            if (matchPanel != null) matchPanel.targetTexture = target;
        }

        /// <summary>A short notice over the status card for a few seconds ("" takes it away).</summary>
        public void Notice(string text, float seconds = 2.5f)
        {
            if (!built) return;
            toastOn = !string.IsNullOrEmpty(text);
            if (toastOn) toastText.text = text;
            noticeUntil = toastOn ? Time.unscaledTime + seconds : -1f;
        }

        /// <summary>The status card at the bottom (the flying lesson, the chess game, the keyboard, the clone loop): a
        /// small label, what is going on or what to try now, and how far through it (0..1; 0 shows no line). Null words
        /// take it away.</summary>
        public void Coach(string step, string words, float share)
        {
            if (!built) return;
            statusOn = !string.IsNullOrEmpty(words);
            CoachShown = statusOn;
            if (!statusOn) return;
            statusKicker.text = step ?? "";
            statusWords.text = words;
            statusTrack.style.display = share > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            statusFill.style.width = new Length(Mathf.Clamp01(share) * 100f, LengthUnit.Percent);
        }

        public bool CoachShown { get; private set; }

        /// <summary>A question is on the screen.</summary>
        public bool Asking => askOn;

        /// <summary>Asks a question with its answers as buttons (the first one the main one); `chosen` gets the answer's
        /// index. While it is asked the mouse is free to press them (the camera does not take it), and the number keys
        /// 1, 2, 3 answer too. One question at a time: a new one replaces the old.</summary>
        public void Ask(string question, string[] answers, Action<int> chosen)
        {
            if (!built || answers == null || answers.Length == 0) return;
            askTitle.text = question ?? "";
            askRow.Clear();
            askCount = answers.Length;
            for (int i = 0; i < answers.Length; i++)
            {
                int which = i;
                var button = Press(askRow, (i + 1) + "   " + answers[i], i == 0, () =>
                {
                    MenuSound.Play(MenuSound.Kind.Confirm);
                    Answer(which);
                });
                if (i == 0) button.style.backgroundColor = new Color(.93f, .66f, .14f, .96f);
                button.style.fontSize = 19;
                button.style.paddingLeft = 26; button.style.paddingRight = 26;
                button.style.marginLeft = i == 0 ? 0 : 10;
            }
            askChosen = chosen;
            askOn = true;
        }

        /// <summary>Takes the question away unanswered (the mouse goes back to the camera).</summary>
        public void CloseAsk()
        {
            if (!askOn) return;
            askOn = false;
            askChosen = null;
            GameSettings.PointerTaken = taking;
            if (Application.isFocused && !GameMenu.IsOpen && !SettingsWindow.IsOpen) UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        }

        /// <summary>Answers the question (a button, a number key, the check).</summary>
        public void Answer(int which)
        {
            if (!askOn || which < 0 || which >= askCount) return;
            var chosen = askChosen;
            CloseAsk();
            chosen?.Invoke(which);
        }

        /// <summary>What the mouse buttons do just now, a small line under the middle of the screen (null or "" takes it away).
        /// Only for as long as it is new to the player: nothing stands on this screen for good (R891).</summary>
        public void Keys(string words)
        {
            if (!built) return;
            keysOn = !string.IsNullOrEmpty(words);
            if (keysOn && keysText.text != words) keysText.text = words;
        }

        /// <summary>The hold bar over the notice: share 0..1 with its label; below 0 hides it.</summary>
        public void Hold(float share, string label)
        {
            if (!built) return;
            bool shown = share >= 0f;
            holdBox.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            holdLabel.text = label ?? "";
            holdFill.style.width = new Length(Mathf.Clamp01(share) * 100f, LengthUnit.Percent);
        }

        void Update()
        {
            if (!built) return;
            if (noticeUntil >= 0f && Time.unscaledTime >= noticeUntil) { toastOn = false; noticeUntil = -1f; }
            float dt = Time.unscaledDeltaTime;
            StepMatch();
            statusShown = Ease(statusCard, statusShown, statusOn, dt);
            askShown = Ease(askCard, askShown, askOn, dt);
            if (askOn && !GameMenu.IsOpen && !SettingsWindow.IsOpen && !ChatBox.KeysHeld)
            {
                // The mouse is the question's while it is asked.
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
                GameSettings.PointerTaken = true;
                for (int i = 0; i < askCount && i < 9 && !EmoteKeys.CtrlHeld; i++)   // Ctrl+number is an emote (R967)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { Answer(i); break; }
            }
            toastShown = Ease(toast, toastShown, toastOn, dt);
            keysShown = Ease(keysCard, keysShown, keysOn && !GameMenu.IsOpen && !SettingsWindow.IsOpen, dt);
            StandClear();
        }

        // R1174 (user 12-25: "연습장에서 기물 스테미나랑 안내 글 ... 겹치고"): the cards' foot was 44 of 1080 over the bottom, on the
        // stamina bar (R1057 brought it into the yard, StaminaBarGui, in screen pixels). Now over the bar, and over the skill
        // slots when a card is wide enough to reach them.
        void StandClear()
        {
            float high = root.layout.height;
            if (float.IsNaN(high) || high <= 0f || Screen.height <= 0) return;
            float px = Screen.height / high, wide = 0f;
            foreach (var card in bottom.Children())
                if (card.resolvedStyle.display != DisplayStyle.None && !float.IsNaN(card.layout.width)) wide = Mathf.Max(wide, card.layout.width);
            float foot = HudRows.Foot(56f * HudGlass.Scale, wide * px) / px;
            if (Mathf.Abs(foot - footNow) < .5f) return;
            footNow = foot;
            bottom.style.bottom = foot;
        }

        float footNow = 44f;

        // Coming: fades in and rises a little. Going: fades out (and takes no room once it is gone).
        static float Ease(VisualElement element, float shown, bool on, float dt)
        {
            shown = Mathf.MoveTowards(shown, on ? 1f : 0f, dt / (on ? 0.16f : 0.22f));
            bool there = shown > 0.01f;
            element.style.display = there ? DisplayStyle.Flex : DisplayStyle.None;
            if (!there) return shown;
            float eased = shown * shown * (3f - 2f * shown);
            element.style.opacity = eased;
            element.style.translate = new Translate(0f, (1f - eased) * 10f);
            return shown;
        }

        // The mouse over a card belongs to the card: the orbit camera does not take it on a click there.
        void Hover(VisualElement element)
        {
            element.pickingMode = PickingMode.Position;
            element.RegisterCallback<PointerEnterEvent>(_ => Take(true));
            element.RegisterCallback<PointerLeaveEvent>(_ => Take(false));
        }

        void Take(bool on)
        {
            if (on == taking) return;
            taking = on;
            GameSettings.PointerTaken = on;
        }

        static VisualElement Layer(VisualElement parent)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            parent.Add(layer);
            return layer;
        }

        // Dark glass with a hairline edge.
        static VisualElement Sheet(VisualElement parent, float radius)
        {
            var sheet = new VisualElement();
            sheet.style.backgroundColor = Glass;
            sheet.style.borderLeftWidth = 1; sheet.style.borderRightWidth = 1;
            sheet.style.borderTopWidth = 1; sheet.style.borderBottomWidth = 1;
            sheet.style.borderLeftColor = Edge; sheet.style.borderRightColor = Edge;
            sheet.style.borderTopColor = Edge; sheet.style.borderBottomColor = Edge;
            Round(sheet, radius);
            parent.Add(sheet);
            return sheet;
        }

        static Label Text(VisualElement parent, string text, int size, Color color, bool bold)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = color;
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            label.style.marginLeft = 0; label.style.marginRight = 0; label.style.marginTop = 0; label.style.marginBottom = 0;
            label.style.paddingLeft = 0; label.style.paddingRight = 0;
            label.pickingMode = PickingMode.Ignore;
            parent.Add(label);
            return label;
        }

        // A button on a question card: filled (the main answer, coloured by the caller) or an outline.
        static Button Press(VisualElement parent, string text, bool filled, Action click)
        {
            var button = new Button(click) { text = text, focusable = false };   // R908: never pressed by Space / Enter (jump, flap) - only by the mouse
            button.AddToClassList(MenuSound.SoundClass(MenuSound.Kind.None));
            button.style.fontSize = 16;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.color = Ink;
            button.style.backgroundColor = filled ? new Color(.86f, .26f, .22f, .95f) : new Color(1f, 1f, 1f, .06f);
            button.style.paddingLeft = 18; button.style.paddingRight = 18;
            button.style.paddingTop = 9; button.style.paddingBottom = 9;
            Color line = filled ? new Color(0f, 0f, 0f, 0f) : new Color(1f, 1f, 1f, .22f);
            button.style.borderLeftWidth = 1; button.style.borderRightWidth = 1;
            button.style.borderTopWidth = 1; button.style.borderBottomWidth = 1;
            button.style.borderLeftColor = line; button.style.borderRightColor = line;
            button.style.borderTopColor = line; button.style.borderBottomColor = line;
            button.style.marginLeft = 0; button.style.marginTop = 0; button.style.marginBottom = 0;
            Round(button, 11);
            parent.Add(button);
            return button;
        }

        static void Round(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius; element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius; element.style.borderBottomRightRadius = radius;
        }

        void OnDestroy()
        {
            if (taking || askOn) GameSettings.PointerTaken = false;
            if (Current == this) { Current = null; Riding = false; }
            if (owned != null) Destroy(owned);
            if (matchHost != null) Destroy(matchHost);
            if (matchPanel != null) Destroy(matchPanel);
        }
    }
}
