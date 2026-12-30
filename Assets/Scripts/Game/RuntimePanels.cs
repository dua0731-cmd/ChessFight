using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace ChessFight.Game
{
    // Runtime UI Toolkit plumbing shared by every scene's HUD: one place that
    // builds a panel, one Korean-capable body font and the display font.
    public static class RuntimePanels
    {
        // Elements with this class draw in the display font (titles, buttons, big numbers).
        public const string DisplayClass = "disp";
        // Marks a display element whose text is already being watched (Display), so a second call adds no second watch.
        const string WatchClass = "disp-watched";

        static readonly Dictionary<Script, Font> bodies = new Dictionary<Script, Font>();

        // The built-in LegacyRuntime font carries no Hangul, so take a Korean
        // capable OS font first and keep the built-in one as the fallback. Cached:
        // every panel and IMGUI overlay shares the same Font object.
        // R747: the body font of the language shown (Loc.Lang) - KoreanFont is the older name every caller uses.
        // Korean and the Latin and Cyrillic languages keep 맑은 고딕 first (player names and chat stay Hangul);
        // Chinese and Japanese put their own Windows font first.
        public static Font KoreanFont => BodyFont;

        public static Font BodyFont => Body(Loc.Current.Script);

        static Font Body(Script script)
        {
            Font font;
            if (bodies.TryGetValue(script, out font) && font != null) return font;
            return bodies[script] = ResolveFont(script);
        }

        // R1193: the body font for words from another player's PC, in whatever language they are. 맑은 고딕 has only some of the
        // Chinese characters: a Chinese line drawn with it came out half in its own thin ones and half in another font's bold
        // ones. Such a line takes the Chinese font whole.
        public static Font BodyFor(string text)
        {
            var script = Loc.Current.Script;
            if (script == Script.SimplifiedChinese || script == Script.TraditionalChinese || script == Script.Japanese) return BodyFont;
            bool chinese = false;
            foreach (char c in text)
            {
                if (c >= '\uAC00' && c <= '\uD7A3') return BodyFont;
                chinese |= c >= '\u4E00' && c <= '\u9FFF';
            }
            return chinese ? Body(Script.SimplifiedChinese) : BodyFont;
        }

        // R1204 (dy 12-27, "폰트랑 게임 아이콘은 이걸로 확정할게"): the title faces, all black and leaning as drawn, each SIL OFL
        // 1.1 with its licence in Resources/Fonts. Hangul (every syllable), Latin and Cyrillic: ChessFight Title, made from
        // Pretendard Black by Tools/Generators/title_font.py. Languages in Latin or Cyrillic letters: Exo 2 Black Italic,
        // the title screen's since R150. Chinese: Smiley Sans. They lean by themselves, so never ask for FontStyle.Italic
        // (or Bold) on them. Which letters each has: DisplayGlyphs. Null if a file is missing: titles keep the body font.
        static readonly string[] TitleFiles = { "Fonts/ChessFightTitle-BlackItalic", "Fonts/Exo2-BlackItalic", "Fonts/SmileySans-Oblique" };
        static readonly Font[] titles = new Font[TitleFiles.Length];
        static readonly bool[] titlesTried = new bool[TitleFiles.Length];

        static Font Title(TitleFace face)
        {
            int i = (int)face;
            if (titles[i] == null && !titlesTried[i])
            {
                titlesTried[i] = true;
                titles[i] = Resources.Load<Font>(TitleFiles[i]);
                if (titles[i] == null) Debug.LogWarning("[ChessFight] 제목 글꼴(Resources/" + TitleFiles[i] + ")을 찾지 못했습니다.");
            }
            return titles[i];
        }

        /// <summary>The Hangul title face, whatever the language shown.</summary>
        public static Font DisplayFont => Title(TitleFace.Hangul);

        /// <summary>Exo 2 Black Italic, the title screen's CHESS FIGHT and the big figures. No Hangul, no Chinese.</summary>
        public static Font TitleFont => Title(TitleFace.Latin);

        // Gives every element under `root` that has DisplayClass the display font.
        // Call again for elements added later (or use Display on each).
        // The title face of the language shown, for a style that draws many texts. One text: DisplayFaceFor.
        public static Font DisplayFace => Title(DisplayGlyphs.FaceOf(Loc.Current.Script));

        /// <summary>The title face that has every letter of the text - the shown language's first, then the others (a Chinese
        /// name on a Korean screen) - or null when none has, and then it is drawn whole in the body font.</summary>
        public static Font DisplayFaceFor(string text) =>
            DisplayGlyphs.Pick(Loc.Current.Script, text, out var face) ? Title(face) : null;

        /// <summary>True for a title face: black already, so a fake bold on it smears.</summary>
        public static bool IsDisplay(Font font)
        {
            if (font == null) return false;
            foreach (var title in titles) if (title == font) return true;
            return false;
        }

        // The style sheets' headings (NetworkHud.uss, "the title faces") follow the language by these classes on the
        // panel's root; without one they draw in the Hangul face.
        const string LatinClass = "face-latin", HanClass = "face-han";

        /// <summary>Marks a panel's root with the title face of the language shown.</summary>
        public static void MarkFace(VisualElement root)
        {
            if (root == null) return;
            var face = DisplayGlyphs.FaceOf(Loc.Current.Script);
            root.EnableInClassList(LatinClass, face == TitleFace.Latin);
            root.EnableInClassList(HanClass, face == TitleFace.Han);
        }

        public static void ApplyDisplay(VisualElement root)
        {
            if (root == null) return;
            root.Query<VisualElement>(className: DisplayClass).ForEach(Display);
        }

        public static void Display(VisualElement element)
        {
            if (element == null) return;
            bool first = !element.ClassListContains(WatchClass);
            element.AddToClassList(DisplayClass);
            element.AddToClassList(WatchClass);
            FaceFor(element);
            // 11-23 (user, "권등떄이"): a text set later - a player's name - may have a letter the title face lacks, which
            // Unity would borrow alone from 맑은 고딕. The label then takes the body font whole; checked a few times a second
            // because setting Label.text sends no event.
            if (first && element is TextElement text)
            {
                string seen = text.text;
                element.schedule.Execute(() =>
                {
                    if (text.text == seen) return;
                    seen = text.text;
                    FaceFor(element);
                }).Every(150);
            }
        }

        // The title face with every letter of the element's text, or the body font, thickened, when none has them all.
        static void FaceFor(VisualElement element)
        {
            var face = DisplayFaceFor((element as TextElement)?.text);
            element.style.unityFont = face != null ? face : BodyFont;
            element.style.unityFontStyleAndWeight = face != null ? FontStyle.Normal : FontStyle.Bold;
        }

        // R625: editor captures only (PawnRushEditor/VersusSceneCapture): while set, a panel made here draws into this texture
        // instead of the screen (batch mode has no screen). Set before the panel is made: a panel that already draws to
        // the screen does not move to a texture set afterwards.
        public static RenderTexture CaptureTarget;

        public static VisualElement Create(GameObject host, VisualTreeAsset layout, ThemeStyleSheet theme,
                                           PanelSettings settings, Vector2Int referenceResolution, out PanelSettings owned)
        {
            owned = null;
            if (layout == null) { Debug.LogError("[ChessFight] HUD 레이아웃을 찾지 못했습니다."); return null; }
            var document = host.AddComponent<UIDocument>();
            if (settings == null)
            {
                settings = owned = ScriptableObject.CreateInstance<PanelSettings>();
                settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                settings.referenceResolution = referenceResolution;
                if (CaptureTarget != null)
                {
                    settings.targetTexture = CaptureTarget;
                    settings.clearColor = true;
                    settings.colorClearValue = Color.black;
                }
                // A PanelSettings without a theme renders nothing at all, so say so
                // loudly rather than leaving an invisible HUD to explain.
                if (theme != null) settings.themeStyleSheet = theme;
                else Debug.LogError("[ChessFight] Resources/NetworkTheme (.tss)를 불러오지 못했습니다. " +
                                    "테마가 없으면 HUD가 아예 보이지 않습니다.");
            }
            document.panelSettings = settings;
            // Settings → 접근성 → 메뉴 크기 (R77): every menu this makes, not the
            // settings window itself, follows it, also when it changes.
            if (owned != null && host.GetComponent<SettingsWindow>() == null) Scale(owned);
            var root = document.rootVisualElement;
            // Unity's default runtime theme is what normally stretches a UIDocument
            // root over the whole screen. NetworkTheme.tss does not import it, so
            // without this the root is only as tall as its content: zero for a
            // layout of absolutely positioned cards, which pushes every card
            // anchored to the bottom edge off the top of the screen.
            root.StretchToParentSize();
            root.style.unityFont = KoreanFont;
            layout.CloneTree(root);
            WalnutPlate.Attach(root);   // R1185
            root.Query<Button>(className: "panel-x").ForEach(x =>
            {
                // drawn: the body font has no ✕
                x.text = "";
                x.Add(new MenuMarks.IconMark(MenuMarks.Icon.Cross, 2.4f) { name = "panel-x-mark" });
            });
            MarkFace(root);
            Translate(root);
            ApplyDisplay(root);
            Follow(root);
            GamePad.GuardFocus(root);
            return root;
        }

        /// <summary>R1135: Korean lines of this panel break between words, not in the middle of one ("벼랑 쪽으로 차 / 낸다").</summary>
        public static void WholeWords(PanelSettings panel)
        {
            if (panel == null || panel.textSettings != null) return;
            if (wholeWords == null)
            {
                wholeWords = ScriptableObject.CreateInstance<PanelTextSettings>();
                wholeWords.name = "Whole words";
                wholeWords.hideFlags = HideFlags.HideAndDontSave;
                wholeWords.lineBreakingRules = new UnityEngine.TextCore.Text.UnicodeLineBreakingRules { useModernHangulLineBreakingRules = true };
            }
            panel.textSettings = wholeWords;
        }

        static PanelTextSettings wholeWords;

        // R1166 (the user 12-24: "채팅을 칠 때 끊기거나 버그가 있으면 고쳐"): the body font as the chat draws it. The one Unity makes
        // of a Font by itself holds some 80 letters a page (90 points on 1024 x 1024), so most Hangul and Chinese lands on a
        // later page, and for every letter from there, every time a line is made, the text generator copies a whole material
        // (TextCore MaterialManager.GetFallbackMaterial). That, and drawing a new letter at 90 points, was the hitch when a chat
        // line came. This one is the same face at half the size (chat text is 45 pixels tall at most, at 4K) on a 2048 page:
        // some 1,400 letters on the first page, each drawn in a fraction of the time. The padding is Unity's 9 at 90 halved,
        // edge pixel and all ((4 + 1) / 45 = (9 + 1) / 90): with another ratio the bold names came out heavier.
        const string ChatFaceClass = "chat-face";
        const int ChatFacePoints = 45, ChatFacePadding = 4, ChatFacePage = 2048;
        static readonly Dictionary<Script, FontAsset> chatFaces = new Dictionary<Script, FontAsset>();

        /// <summary>A panel's root, or a part of it, and everything under it in the chat's own copy of the body font (follows
        /// the language).</summary>
        public static void ChatFace(VisualElement root)
        {
            if (root == null) return;
            root.AddToClassList(ChatFaceClass);
            var face = ChatFont;
            root.style.unityFontDefinition = face != null ? new StyleFontDefinition(face) : new StyleFontDefinition(StyleKeyword.Null);
        }

        public static FontAsset ChatFont
        {
            get
            {
                var script = Loc.Current.Script;
                if (chatFaces.TryGetValue(script, out var face) && face != null) return face;
                bool chinese = script == Script.SimplifiedChinese;
                // The other script's face stands behind the first: Koreans and Chinese talk in one room.
                face = FaceFromFile(chinese ? "msyh.ttc" : "malgun.ttf");
                var behind = face == null ? null : FaceFromFile(chinese ? "malgun.ttf" : "msyh.ttc");
                if (behind != null) face.fallbackFontAssetTable = new List<FontAsset> { behind };
                if (face == null) Debug.LogWarning("[ChessFight] 채팅 글꼴을 만들지 못해 본문 글꼴을 그대로 씁니다.");
                return chatFaces[script] = face;
            }
        }

        // From the font's own file (맑은 고딕, Microsoft YaHei: every Windows 10/11 has both): made from the Font or by its family
        // name, Unity ignores the size asked for and goes back to 90 points on 1024. Null where the file is not there.
        static FontAsset FaceFromFile(string file)
        {
            try
            {
                foreach (var path in Font.GetPathsToOSFonts())
                {
                    if (!string.Equals(System.IO.Path.GetFileName(path), file, StringComparison.OrdinalIgnoreCase)) continue;
                    var face = FontAsset.CreateFontAsset(path, 0, ChatFacePoints, ChatFacePadding, GlyphRenderMode.SDFAA, ChatFacePage, ChatFacePage);
                    if (face == null) return null;
                    face.name = "Chat " + file;
                    // No kerning: with it, every frame that meets a new letter searches the whole pair table of the file (25 ms).
                    face.getFontFeatures = false;
                    return face;
                }
            }
            catch (Exception e) { Debug.LogException(e); }
            return null;
        }

        // R747: a layout's own words (the UXML's text) through the string table, once as it is made; a line the
        // table has not translated stays Korean. Text the code sets later goes through Loc.T at the call site.
        public static void Translate(VisualElement root)
        {
            if (root == null || Loc.Lang == Loc.Source) return;
            root.Query<TextElement>().ForEach(t => { if (!string.IsNullOrEmpty(t.text)) t.text = Loc.T(t.text); });
        }

        // R747: panels made here take the new body and display fonts when the language changes; the settings window
        // builds itself again. R756 (user 11-22, the lobby half Korean after picking English in it: "왜 이런데 안됐어?"):
        // the words already shown change too (Loc.Again) - before, only text a view draws every frame followed, and
        // what was built once (the tabs, 방 생성, the mode cards, 현재 모드) kept the old language.
        static readonly List<VisualElement> roots = new List<VisualElement>();
        static bool following;

        static void Follow(VisualElement root)
        {
            if (!following) { following = true; Loc.Changed += Refont; }
            roots.RemoveAll(r => r == null || r.panel == null);
            roots.Add(root);
        }

        static void Refont()
        {
            roots.RemoveAll(r => r == null || r.panel == null);
            foreach (var root in roots)
            {
                Retranslate(root);
                root.style.unityFont = BodyFont;
                MarkFace(root);
                if (root.ClassListContains(ChatFaceClass)) ChatFace(root);
                root.Query<VisualElement>(className: ChatFaceClass).ForEach(ChatFace);   // R1168: parts of a panel too (VoiceHud's names)
                root.Query<VisualElement>(className: DisplayClass).ForEach(FaceFor);
            }
        }

        // Every text on the panel in the new language, except what a player types (a text field's own text).
        static void Retranslate(VisualElement root)
        {
            root.Query<TextElement>().ForEach(t =>
            {
                if (string.IsNullOrEmpty(t.text) || t.GetFirstAncestorOfType<TextField>() != null) return;
                var again = Loc.Again(t.text);
                if (again != t.text) t.text = again;
            });
        }

        static readonly List<PanelSettings> scaled = new List<PanelSettings>();
        static bool rescaling;

        static void Scale(PanelSettings settings)
        {
            if (!rescaling) { rescaling = true; GameSettings.Changed += Rescale; }
            scaled.Add(settings);
            settings.scale = GameSettings.UiScale;
        }

        static void Rescale()
        {
            scaled.RemoveAll(s => s == null);
            foreach (var s in scaled) s.scale = GameSettings.UiScale;
        }

        static readonly string[] KoreanFaces = { "Malgun Gothic", "맑은 고딕", "NanumGothic", "Noto Sans KR", "Gulim", "Dotum" };

        // R747: the Windows fonts tried for each script, in order (the ones every Windows 10/11 has first). The
        // Korean faces follow the others' own so Hangul names can still find a glyph - whether Unity's UI Toolkit
        // falls back along this list for a single missing letter is still to be seen in Unity.
        static string[] Candidates(Script script)
        {
            string[] own;
            switch (script)
            {
                case Script.SimplifiedChinese: own = new[] { "Microsoft YaHei", "微软雅黑", "DengXian", "SimHei" }; break;
                case Script.TraditionalChinese: own = new[] { "Microsoft JhengHei", "微軟正黑體", "PMingLiU" }; break;
                case Script.Japanese: own = new[] { "Yu Gothic UI", "Yu Gothic", "Meiryo", "MS Gothic" }; break;
                default: own = new string[0]; break;
            }
            var list = new List<string>(own);
            list.AddRange(KoreanFaces);
            // 맑은 고딕's Latin and Cyrillic cover the European languages; Segoe UI is there for a letter it lacks.
            if (script == Script.Latin || script == Script.LatinExtended || script == Script.Cyrillic) list.Add("Segoe UI");
            // R749: names may be Chinese now. 맑은 고딕 has some traditional Hanja only, so the simplified ones come
            // from Microsoft YaHei (every Windows 10/11 has it) in every language's list.
            if (script != Script.SimplifiedChinese) list.AddRange(new[] { "Microsoft YaHei", "微软雅黑" });
            list.Add("Arial Unicode MS");
            return list.ToArray();
        }

        // R1185: the body text's own face for the languages in Hangul, Latin and Cyrillic letters - Pretendard SemiBold (SIL OFL 1.1, as
        // its makers give it: the name may only be kept on an unchanged file), the face ChessFight Title was made from. What it lacks
        // (Chinese, some marks) Windows' own fonts give, as named in its .meta.
        const string BodyFile = "Fonts/Pretendard-SemiBold";

        static Font ResolveFont(Script script)
        {
            if (script == Script.Hangul || script == Script.Latin || script == Script.Cyrillic)
            {
                var own = Resources.Load<Font>(BodyFile);
                if (own != null) return own;
                Debug.LogWarning("[ChessFight] 본문 글꼴(Resources/" + BodyFile + ")을 찾지 못해 윈도우 글꼴을 씁니다.");
            }
            var candidates = Candidates(script);
            try
            {
                var os = Font.CreateDynamicFontFromOSFont(candidates, 16);
                if (os != null) { Debug.Log("[ChessFight] HUD 폰트(" + script + "): " + os.name); return os; }
            }
            catch (Exception e) { Debug.LogWarning("[ChessFight] OS 폰트를 불러오지 못했습니다: " + e.Message); }
            Debug.LogWarning("[ChessFight] 한글 폰트를 찾지 못해 기본 폰트를 씁니다. 한글이 깨질 수 있습니다.");
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
