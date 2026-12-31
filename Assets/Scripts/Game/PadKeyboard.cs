using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    /// <summary>
    /// The keyboard on the screen for who has only a controller in hand (R1237): a name, a room's number, a line of chat. A on a line to
    /// write in opens it (PadFocus.Text). Korean goes together letter by letter (HangulKeys), since no input method of Windows stands
    /// behind it; English, and Russian while the game is in Russian; a room's number has digits only.
    ///
    /// Every key can be gone to and pressed with A. The ones used most have a button of their own: X takes a letter away, Y is the space,
    /// LB the capital (or doubled) letters, RB the other alphabet, Menu 완료, B away without it. A real key pressed or the mouse moved
    /// puts it away: the line itself has the keyboard all along.
    /// </summary>
    public static class PadKeyboard
    {
        const float SortingOrder = 900f, Wide = 62f, High = 44f, Gap = 5f;
        const float Wait = .4f, Again = .07f;

        enum Letters { Korean, English, Russian, Digits }

        // The rows as they stand on a real keyboard; under each, what the same keys are with Shift.
        static readonly string[][] Korean = { new[] { "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔ", "ㅃㅉㄸㄲㅆㅛㅕㅑㅒㅖ" }, new[] { "ㅁㄴㅇㄹㅎㅗㅓㅏㅣ", null }, new[] { "ㅋㅌㅊㅍㅠㅜㅡ.?!", "ㅋㅌㅊㅍㅠㅜㅡ,~^" } };
        static readonly string[][] English = { new[] { "qwertyuiop", "QWERTYUIOP" }, new[] { "asdfghjkl", "ASDFGHJKL" }, new[] { "zxcvbnm.?!", "ZXCVBNM,~^" } };
        static readonly string[][] Russian = { new[] { "йцукенгшщзхъ", "ЙЦУКЕНГШЩЗХЪ" }, new[] { "фывапролджэё", "ФЫВАПРОЛДЖЭЁ" }, new[] { "ячсмитьбю.?!", "ЯЧСМИТЬБЮ,~^" } };
        const string Numbers = "1234567890", Marks = "-_()@#:+*'";

        /// <summary>The capture tool's: drawn into this instead of the screen.</summary>
        public static RenderTexture CaptureTarget;

        static GameObject host;
        static PanelSettings owned;
        static TextField field;
        static Action done, left;
        static bool sends, asked, open, capital, locked;
        static Letters letters;
        static string known;
        static Label line, count;
        static VisualElement keys, caret;
        static float againAt, blink;

        /// <summary>It is on the screen, or about to be.</summary>
        public static bool IsOpen => field != null;
        /// <summary>Its board, null until it is on the screen.</summary>
        internal static VisualElement Root { get; private set; }
        /// <summary>For the capture tool.</summary>
        public static VisualElement Board => Root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            host = null;
            owned = null;
            Forget();
        }

        static void Forget()
        {
            field = null;
            done = left = null;
            Root = keys = caret = null;
            line = count = null;
            asked = open = capital = locked = false;
        }

        /// <summary>Opens it for this line, once the button that asked is let go. <paramref name="sent"/>: its last key says 보내기.</summary>
        public static void Ask(TextField into, Action whenDone, bool sent = false, Action whenLeft = null)
        {
            if (into == null || !GamePad.Showing) return;
            if (field != into) Put();
            field = into;
            done = whenDone;
            left = whenLeft;
            sends = sent;
            asked = Root == null;
        }

        /// <summary>Puts it away; for that line only, when one is given.</summary>
        public static void Shut(TextField of = null)
        {
            if (field == null || of != null && of != field) return;
            Put();
        }

        static void Put()
        {
            if (host != null) UnityEngine.Object.Destroy(host);
            if (owned != null) UnityEngine.Object.Destroy(owned);
            host = null;
            owned = null;
            Forget();
        }

        // ---------------------------------------------------------------- the frame (PadFocus.Frame)

        internal static void Step(int held, int fresh)
        {
            if (field == null) return;
            if (field.panel == null) { Put(); return; }
            if (asked)
            {
                if (PadFocus.Busy) return;
                asked = false;
                Build();
                return;
            }
            if (Root == null) return;
            if (known != (field.value ?? "")) { known = field.value ?? ""; open = false; Say(); }   // (the screen changed it itself)
            blink += Time.unscaledDeltaTime;
            if (caret != null) caret.style.opacity = blink % 1f < .55f ? 1f : 0f;

            if ((fresh & GamePad.B) != 0) { Leave(); return; }
            if ((fresh & GamePad.Menu) != 0) { Finish(); return; }
            if ((fresh & GamePad.Y) != 0 && letters != Letters.Digits) { Pulse(" "); Write(' '); }
            if ((fresh & GamePad.LB) != 0 && letters != Letters.Digits) Shift();
            if ((fresh & GamePad.RB) != 0) Turn();
            if ((fresh & GamePad.X) != 0) { againAt = Time.unscaledTime + Wait; Pulse("back"); Rub(); }
            else if ((held & GamePad.X) != 0 && Time.unscaledTime >= againAt) { againAt = Time.unscaledTime + Again; Rub(); }
        }

        /// <summary>The player took up the mouse or the real keyboard.</summary>
        internal static void Dropped() => Put();

        static void Leave()
        {
            var then = left;
            MenuSound.Play(MenuSound.Kind.Close);
            Put();
            then?.Invoke();
        }

        static void Finish()
        {
            var then = done;
            MenuSound.Play(MenuSound.Kind.Confirm);
            Put();
            then?.Invoke();
        }

        // ---------------------------------------------------------------- writing

        static void Write(char letter)
        {
            Set(HangulKeys.Add(field.value ?? "", letter, open), HangulKeys.Is(letter));
            if (capital && !locked && letter != ' ') { capital = false; Letter(); }
        }

        static void Rub()
        {
            bool on = open;
            Set(HangulKeys.Back(field.value ?? "", ref on), on);
        }

        static void Set(string text, bool going)
        {
            if (field.maxLength >= 0 && text.Length > field.maxLength) { MenuSound.Play(MenuSound.Kind.Error); open = false; return; }
            field.value = text;
            known = field.value ?? "";
            open = going && known == text;
            field.SelectRange(known.Length, known.Length);
            Say();
        }

        static void Say()
        {
            blink = 0f;
            if (line != null) line.text = known;
            if (count != null) count.text = field.maxLength > 0 && letters != Letters.Digits ? Loc.F("{0}자 남음", field.maxLength - known.Length) : "";
        }

        static void Shift()
        {
            // Once for one letter, twice to keep it.
            if (!capital) capital = true;
            else if (!locked) locked = true;
            else capital = locked = false;
            MenuSound.Play(MenuSound.Kind.Toggle);
            Letter();
        }

        static Letters Other
        {
            get
            {
                if (letters == Letters.Digits) return Letters.Digits;
                if (letters != Letters.English) return Letters.English;
                return Loc.Lang == "ko" ? Letters.Korean : Loc.Lang == "ru" ? Letters.Russian : Letters.English;
            }
        }

        static void Turn()
        {
            if (Other == letters) return;
            letters = Other;
            open = capital = locked = false;
            MenuSound.Play(MenuSound.Kind.Tab);
            Lay();
        }

        // ---------------------------------------------------------------- the board

        sealed class Key
        {
            public Button Box;
            public string Name;
            public char Plain, Shifted;
        }
        static readonly List<Key> board = new List<Key>();

        static void Build()
        {
            host = new GameObject("Pad Keyboard");
            UnityEngine.Object.DontDestroyOnLoad(host);
            owned = ScriptableObject.CreateInstance<PanelSettings>();
            owned.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            owned.referenceResolution = new Vector2Int(1280, 720);
            owned.match = 1f;
            owned.sortingOrder = SortingOrder;
            if (CaptureTarget != null)
            {
                owned.targetTexture = CaptureTarget;
                owned.clearColor = true;
                owned.colorClearValue = Color.clear;
            }
            var theme = Resources.Load<ThemeStyleSheet>("NetworkTheme");
            if (theme != null) owned.themeStyleSheet = theme;
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = owned;
            var root = document.rootVisualElement;
            root.StretchToParentSize();
            root.pickingMode = PickingMode.Ignore;
            root.style.unityFont = RuntimePanels.BodyFont;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.FlexEnd;

            var plate = Root = new VisualElement { pickingMode = PickingMode.Position };
            plate.AddToClassList("pkb");
            plate.AddToClassList(WalnutPlate.ClassName);
            root.Add(plate);
            var top = Row(plate, "pkb-top");
            line = Words(top, "pkb-line");
            line.enableRichText = false;
            line.parseEscapeSequences = false;
            caret = new VisualElement { pickingMode = PickingMode.Ignore };
            caret.AddToClassList("pkb-caret");
            top.Add(caret);
            top.Add(new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1f } });
            count = Words(top, "pkb-count");
            keys = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.Add(keys);

            letters = field.name == "code" ? Letters.Digits : Loc.Lang == "ko" ? Letters.Korean : Loc.Lang == "ru" ? Letters.Russian : Letters.English;
            known = field.value ?? "";
            field.SelectRange(known.Length, known.Length);
            Say();
            Lay();
            MenuSound.Play(MenuSound.Kind.Open);
        }

        static VisualElement Row(VisualElement parent, string look)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList(look);
            parent.Add(row);
            return row;
        }

        static Label Words(VisualElement parent, string look)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(look);
            parent.Add(label);
            return label;
        }

        static void Lay()
        {
            keys.Clear();
            board.Clear();
            PadFocus.Afresh();
            if (letters == Letters.Digits)
            {
                Line(Numbers.Substring(0, 5), null);
                Line(Numbers.Substring(5), null);
            }
            else
            {
                Line(Numbers, Marks);
                foreach (var row in letters == Letters.Korean ? Korean : letters == Letters.Russian ? Russian : English) Line(row[0], row[1]);
            }
            var last = Row(keys, "pkb-row");
            if (letters != Letters.Digits)
            {
                Special(last, "shift", Loc.T(letters == Letters.Korean ? "쌍자음" : "대문자"), GamePad.LB, 122f, Shift);
                if (Other != letters) Special(last, "turn", letters == Letters.English ? (Loc.Lang == "ru" ? "Русский" : "한글") : "English", GamePad.RB, 122f, Turn);
                Special(last, " ", Loc.T("띄어쓰기"), GamePad.Y, 168f, () => Write(' '));
            }
            Special(last, "back", Loc.T("지우기"), GamePad.X, 118f, Rub);
            Special(last, "done", Loc.T(sends ? "보내기" : "완료"), GamePad.Menu, 132f, Finish).AddToClassList("pkb-done");
            WalnutPlate.Attach(Root);
            WalnutPlate.On(Root);
            Letter();
        }

        static void Line(string plain, string shifted)
        {
            var row = Row(keys, "pkb-row");
            for (int i = 0; i < plain.Length; i++)
            {
                var key = new Key { Plain = plain[i], Shifted = shifted != null ? shifted[i] : plain[i] };
                key.Name = key.Plain.ToString();
                key.Box = Box(row, Wide, () => Write(capital ? key.Shifted : key.Plain));
                key.Box.name = "pkb-" + key.Name;
                board.Add(key);
                // The hand rests in the middle of the letters.
                if (board.Count == (letters == Letters.Digits ? 3 : 25)) PadFocus.First(key.Box);
            }
        }

        static Button Special(VisualElement row, string name, string says, int button, float wide, Action what)
        {
            var box = Box(row, wide, what);
            box.name = "pkb-" + name;
            box.AddToClassList("pkb-more");
            var mark = PadPage.Mark(button);
            mark.style.position = Position.Relative;   // (before the words, not over them)
            mark.AddToClassList("pkb-mark");
            box.Add(mark);
            Words(box, "pkb-say").text = says;
            board.Add(new Key { Box = box, Name = name });
            return box;
        }

        static Button Box(VisualElement row, float wide, Action what)
        {
            var box = new Button { focusable = false };
            box.AddToClassList("pkb-key");
            box.style.width = wide;
            box.style.height = High;
            box.style.marginLeft = box.style.marginRight = Gap * .5f;
            box.clicked += what;
            PadFocus.Do(box, () => { MenuSound.Press(.4f); what(); });
            row.Add(box);
            return box;
        }

        // What the keys say now, and which of the lasting ones is on.
        static void Letter()
        {
            foreach (var key in board)
            {
                if (key.Plain != '\0') key.Box.text = (capital ? key.Shifted : key.Plain).ToString();
                else if (key.Name == "shift") { key.Box.EnableInClassList("pkb-on", capital); key.Box.EnableInClassList("pkb-kept", locked); }
            }
        }

        static void Pulse(string name)
        {
            foreach (var key in board) if (key.Name == name) { WalnutPlate.Pulse(key.Box); MenuSound.Press(.4f); return; }
        }
    }
}
