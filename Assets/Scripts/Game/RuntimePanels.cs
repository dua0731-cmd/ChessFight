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

        static Font display;
        static bool displayTried;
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

        // Black Han Sans (SIL OFL 1.1, Resources/Fonts with its licence), the menu
        // design's title face. It carries the 2,350 common Hangul syllables; null
        // if the file is missing, and then titles keep the body font.
        public static Font DisplayFont
        {
            get
            {
                if (display == null && !displayTried)
                {
                    displayTried = true;
                    display = Resources.Load<Font>("Fonts/BlackHanSans-Regular");
                    if (display == null) Debug.LogWarning("[ChessFight] 제목 글꼴(Resources/Fonts/BlackHanSans-Regular)을 찾지 못했습니다.");
                }
                return display;
            }
        }

        // Gives every element under `root` that has DisplayClass the display font.
        // Call again for elements added later (or use Display on each).
        // R747: the display font for the language shown, null when Black Han Sans has not its letters (it has Hangul
        // and plain Latin only): those titles keep the body font until each script has a display face of its own.
        public static Font DisplayFace
        {
            get
            {
                var script = Loc.Current.Script;
                return script == Script.Hangul || script == Script.Latin ? DisplayFont : null;
            }
        }

        public static void ApplyDisplay(VisualElement root)
        {
            if (root == null || DisplayFace == null) return;
            root.Query<VisualElement>(className: DisplayClass).ForEach(Display);
        }

        // Exo 2 Black Italic (SIL OFL 1.1, Resources/Fonts with its licence), the
        // title screen's CHESS FIGHT since R150. Latin only; null if missing.
        static Font title;
        static bool titleTried;

        public static Font TitleFont
        {
            get
            {
                if (title == null && !titleTried)
                {
                    titleTried = true;
                    title = Resources.Load<Font>("Fonts/Exo2-BlackItalic");
                    if (title == null) Debug.LogWarning("[ChessFight] 시작 화면 제목 글꼴(Resources/Fonts/Exo2-BlackItalic)을 찾지 못했습니다.");
                }
                return title;
            }
        }

        public static void Display(VisualElement element)
        {
            if (element == null || DisplayFace == null) return;
            bool first = !element.ClassListContains(WatchClass);
            element.AddToClassList(DisplayClass);
            element.AddToClassList(WatchClass);
            element.style.unityFontStyleAndWeight = FontStyle.Normal;
            FaceFor(element);
            // 11-23 (user, "권등떄이"): a text set later - a player's name - may have a letter Black Han Sans lacks, which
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

        // The display face, or the body font when the element's text has a letter the face lacks.
        static void FaceFor(VisualElement element)
        {
            var face = DisplayFace;
            if (face == null) { element.style.unityFont = StyleKeyword.Null; return; }
            var text = element as TextElement;
            element.style.unityFont = text == null || DisplayGlyphs.Covers(text.text) ? face : BodyFont;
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
            Translate(root);
            ApplyDisplay(root);
            Follow(root);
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

        static Font ResolveFont(Script script)
        {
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
