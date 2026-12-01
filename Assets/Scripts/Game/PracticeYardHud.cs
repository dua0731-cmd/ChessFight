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
    //   top     the matching card (only in a matching): the mode, "상대를 찾는 중", the clock, [로비로] and [매칭 취소];
    //   bottom  the status card - one thing at a time: the flying lesson's step, the chess game's turn, the keyboard's
    //           tune, the clone loop's recording - a small gold label, a line of words, a thin line of progress;
    //           over it a short notice (a pill: "[F] 키를 눌러 독수리에 올라타세요", "체크메이트!") for a few seconds;
    //           over that a question with its answers as buttons when one is asked (R892: the chess board's
    //           "체스를 시작하시겠습니까?"), and the hold bar (getting off the eagle).
    // Each fades and slides a little as it comes and goes. Built from code, plain VisualElements only (HANDOFF rule
    // 6), on an object of its own. The yard (RagdollLab PracticeYardCourse and its games) says what it shows; in a
    // matching, PracticeYardBootstrap fills the card and takes its two buttons.
    //
    // While the mouse is over the matching card the clicks are the card's, not the camera's (GameSettings.PointerTaken).
    public sealed class PracticeYardHud : MonoBehaviour
    {
        static readonly Color Ink = new Color(.98f, .97f, .94f);
        static readonly Color Dim = new Color(.78f, .78f, .80f);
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
        VisualElement root, matchCard, holdBox, holdFill, statusCard, statusTrack, statusFill, toast, askCard, askRow;
        Label askTitle;
        Action<int> askChosen;
        bool askOn;
        float askShown;
        int askCount;
        Label kicker, title, clock, toastText, holdLabel, statusKicker, statusWords;
        VisualElement matchTab, matchBadge;
        int matchTheme;
        bool taking, built, statusOn, toastOn;
        float noticeUntil = -1f, statusShown, toastShown;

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

            // Top middle: the matching card (only in a matching) - R907 (user 11-28, with a drawing of a tab hanging from
            // the screen's top edge: "오버워치처럼 코팅이 되어 있으며", "체스랑 잘 어울렸으면", picked the ebony one, "양
            // 사이드에 폰은 지워주고 A로 하자"): a strip of ivory and ebony squares along the screen's top edge, and from it
            // an ebony tab hangs, lacquered (lighter at the top, a gloss over its upper half), its lower edge coming in to a
            // rounded point with a band of chess squares along it, a gold rim. On it: the mode, the clock (large), "상대를
            // 찾는 중". Drawn with Painter2D (MatchTab), plain elements.
            // R909 (user 11-28, with the lobby's mode badges: "매칭 시안을 첫번 째 사진이랑 엮어서 폰 러쉬는 폰 러쉬 소드
            // 파이트는 소드파이트 만에 것으로", "위에 상단 줄이랑 로비로 매칭 취소는 지워줘", then "B안"): the strip along the
            // screen's edge and the two chips are gone (the Esc menu's 나가기 is the way back); the mode's own badge (the
            // lobby's Menu/ModeIcon_*) sits in the tab on the left, the words on the right (the mode over the clock and
            // "상대를 찾는 중"), and the tab takes the mode's colours: Pawn Rush warm brown lacquer with gold, Sword Fight
            // charcoal with silver (MatchTab.Theme).
            var top = Layer(root);
            top.style.top = 0; top.style.left = 0; top.style.right = 0;
            top.style.alignItems = Align.Center;
            matchCard = new VisualElement { pickingMode = PickingMode.Ignore };
            matchCard.style.width = Length.Percent(100);
            matchCard.style.alignItems = Align.Center;
            top.Add(matchCard);
            matchTab = new VisualElement { pickingMode = PickingMode.Ignore };
            matchTab.style.width = MatchTab.Width; matchTab.style.height = MatchTab.Height;
            matchTab.style.flexDirection = FlexDirection.Row;
            matchTab.style.alignItems = Align.FlexStart;
            matchTab.style.justifyContent = Justify.Center;
            matchTab.style.paddingTop = 8;
            matchTab.generateVisualContent += context => MatchTab.DrawTab(context, matchTheme);
            matchCard.Add(matchTab);
            matchBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            matchBadge.style.width = MatchTab.Badge; matchBadge.style.height = MatchTab.Badge;
            matchBadge.style.marginRight = 14;
            matchTab.Add(matchBadge);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.paddingTop = 2;
            matchTab.Add(words);
            kicker = Text(words, "", 13, MatchTab.Themes[0].Accent, true);
            kicker.style.letterSpacing = 4f;
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            words.Add(line);
            clock = Text(line, "", 34, MatchTab.Themes[0].Ink, true);
            clock.style.marginRight = 14;
            title = Text(line, "", 14, MatchTab.Themes[0].Soft, false);
            title.style.minWidth = 118;   // the dots after it come and go without the line moving
            matchCard.style.display = DisplayStyle.None;

            // Bottom middle, from the top down: the hold bar, the notice, the status card.
            var bottom = Layer(root);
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

        /// <summary>The matching card (the bootstrap, every refresh): hidden when shown is false.</summary>
        /// <summary>`modeKey` (GameModeInfo.Key: "kingrush", "swordfight") picks the badge and the colours; null or
        /// another: Pawn Rush's. `searching` makes the dots after the line count.</summary>
        public void ShowMatch(bool shown, string kickerText, string titleText, string clockText, bool searching, string modeKey = null)
        {
            if (!built) return;
            matchCard.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            int theme = modeKey == "swordfight" ? 1 : 0;
            if (theme != matchTheme || matchBadge.style.backgroundImage.value.texture == null)
            {
                matchTheme = theme;
                var t = MatchTab.Themes[theme];
                var badge = Resources.Load<Texture2D>(t.BadgePath);
                matchBadge.style.backgroundImage = badge != null ? new StyleBackground(badge) : new StyleBackground(StyleKeyword.None);
                kicker.style.color = t.Accent;
                clock.style.color = t.Ink;
                title.style.color = t.Soft;
                matchTab.MarkDirtyRepaint();
            }
            kicker.text = kickerText;
            // R907: the dots after "상대를 찾는 중" count up and start again, so the tab is seen to be waiting.
            int dots = searching ? (int)(Time.unscaledTime * 2.2f) % 4 : 0;
            title.text = searching ? titleText + " " + new string('·', dots) : titleText;
            clock.text = clockText;
        }

        /// <summary>The automatic check's picture of the screen: draws the whole screen into `target` (null: on the
        /// screen again) - a camera picture does not have the UI on it.</summary>
        public void DrawToForTest(RenderTexture target)
        {
            if (owned != null) owned.targetTexture = target;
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
        }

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

        // A button on the matching card: filled (the one that ends the matching) or an outline (the way back).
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

        // R907: the matching card's look - the hanging lacquered tab. R909: in the mode's own colours, the mode's badge in it.
        static class MatchTab
        {
            public const float Width = 420f, Height = 112f, Badge = 66f;
            const float Shoulder = 80f;      // where the sides end and the lower edge starts in to the point
            const float Band = 12f, Cell = 6f;   // the chess band along the lower edge: two rows of 6 px squares

            /// <summary>A mode's look: its lacquer (top, low), its metal (the rim and the line over the band), the words'
            /// colours, the band's two squares, and its badge (the lobby's mode icon).</summary>
            public sealed class Theme
            {
                public Color Top, Low, Rim, Accent, Ink, Soft, Light, Dark;
                public string BadgePath;
            }

            public static readonly Theme[] Themes =
            {
                // Pawn Rush: warm brown-black lacquer, gold, ivory and ebony squares.
                new Theme
                {
                    Top = new Color(.18f, .145f, .125f), Low = new Color(.067f, .051f, .043f), Rim = new Color(.79f, .64f, .35f),
                    Accent = new Color(.86f, .69f, .40f), Ink = new Color(.965f, .937f, .878f), Soft = new Color(.80f, .75f, .65f),
                    Light = new Color(.945f, .90f, .81f), Dark = new Color(.10f, .082f, .07f), BadgePath = "Menu/ModeIcon_PawnRush",
                },
                // Sword Fight: cool charcoal lacquer, silver, white and black squares.
                new Theme
                {
                    Top = new Color(.17f, .175f, .19f), Low = new Color(.05f, .055f, .062f), Rim = new Color(.80f, .82f, .86f),
                    Accent = new Color(.83f, .85f, .89f), Ink = new Color(.95f, .96f, .97f), Soft = new Color(.71f, .74f, .78f),
                    Light = new Color(.89f, .90f, .92f), Dark = new Color(.08f, .08f, .085f), BadgePath = "Menu/ModeIcon_SwordFight",
                },
            };

            // The lower edge's height at x: the sides' foot at the shoulder, down to the point in the middle.
            static float Edge(float x, float w, float h)
            {
                float half = w * .5f;
                float t = 1f - Mathf.Abs(x - half) / half;
                return Shoulder + (h - 4f - Shoulder) * t;
            }

            static void Outline(Painter2D p, float w, float h)
            {
                float half = w * .5f, k = 18f;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(w, 0f));
                p.LineTo(new Vector2(w, Shoulder));
                p.LineTo(new Vector2(half + k, Edge(half + k, w, h)));
                p.QuadraticCurveTo(new Vector2(half, h), new Vector2(half - k, Edge(half - k, w, h)));
                p.LineTo(new Vector2(0f, Shoulder));
                p.ClosePath();
            }

            public static void DrawTab(MeshGenerationContext context, int theme)
            {
                var c = Themes[Mathf.Clamp(theme, 0, Themes.Length - 1)];
                // The whole box (the padding too: the words sit inside it, the drawing covers it all).
                var r = context.visualElement.layout;
                float w = r.width, h = r.height;
                if (w <= 0f || h <= 0f) return;
                var p = context.painter2D;
                // The lacquer: the whole tab dark, then bands lighter toward the top over its square part.
                p.fillColor = new Color(c.Low.r, c.Low.g, c.Low.b, .96f);
                Outline(p, w, h);
                p.Fill();
                const int Steps = 10;
                for (int i = 0; i < Steps; i++)
                {
                    float y0 = Shoulder * i / Steps, y1 = Shoulder * (i + 1) / Steps;
                    Rect(p, 0f, y0, w, y1 - y0, Color.Lerp(c.Top, c.Low, (i + .5f) / Steps));
                }
                // The chess band along the pointed lower edge (cells follow the slope; 0 .. w in 6 px columns).
                int columns = Mathf.FloorToInt(w / Cell);
                for (int col = 0; col < columns; col++)
                {
                    float x0 = col * Cell, x1 = Mathf.Min(w, x0 + Cell);
                    for (int row = 0; row < 2; row++)
                    {
                        float a0 = Edge(x0, w, h) - Band - 3f + row * Cell, a1 = Edge(x1, w, h) - Band - 3f + row * Cell;
                        p.fillColor = (col + row) % 2 == 0 ? c.Light : c.Dark;
                        p.BeginPath();
                        p.MoveTo(new Vector2(x0, a0)); p.LineTo(new Vector2(x1, a1));
                        p.LineTo(new Vector2(x1, a1 + Cell)); p.LineTo(new Vector2(x0, a0 + Cell));
                        p.ClosePath();
                        p.Fill();
                    }
                }
                // The coating's gloss: a sheen over the upper part, in thin layers that fade out (a sheen on the lacquer,
                // not a lighter band with an edge), and a bright hairline along the top.
                const int Sheen = 12;
                for (int i = 0; i < Sheen; i++)
                {
                    float t = (i + .5f) / Sheen;
                    Rect(p, 0f, Shoulder * .5f * i / Sheen, w, Shoulder * .5f / Sheen, new Color(1f, 1f, 1f, .07f * (1f - t) * (1f - t)));
                }
                Rect(p, 0f, 0f, w, 1.5f, new Color(1f, 1f, 1f, .22f));
                // The metal: a line over the chess band, and the rim down the sides and round the point.
                p.lineJoin = LineJoin.Round;
                p.strokeColor = c.Rim;
                p.lineWidth = 1.2f;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, Edge(0f, w, h) - Band - 4f));
                p.LineTo(new Vector2(w * .5f, Edge(w * .5f, w, h) - Band - 4f));
                p.LineTo(new Vector2(w, Edge(w, w, h) - Band - 4f));
                p.Stroke();
                p.lineWidth = 2.4f;
                Outline(p, w, h);
                p.Stroke();
            }

            static void Rect(Painter2D p, float x, float y, float w, float h, Color color)
            {
                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y));
                p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h));
                p.ClosePath();
                p.Fill();
            }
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
        }
    }
}
