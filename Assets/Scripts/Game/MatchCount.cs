using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    /// <summary>R1148 (2026-12-23, the user on the mock-ups of the screens after a match is found: "9번 제안"): the 3, 2, 1 and
    /// the start's word over the match, one look in both modes - Pawn Rush drew its own (white with a brass shadow,
    /// PawnRushIntroFly) and Sword Fight the diagonal band its other calls use (SwordFightMatch.BandStamp). The match itself,
    /// live, is what stands behind it: no picture, no film. A big white number that lands and fades over its second, a bar
    /// under it running out over the whole count, then the word in the same letters. (It had
    /// the hall's cream plate behind it; the user, 2026-12-23: "출발 할 때 네모박스 지우고 3 2 1 폰트랑 맞춰", "소드 파이트 시작도 마찬가지로".)
    /// <para>R1234 (2026-12-30, the user: "폰 러쉬 소드 파이트  3 2 1 출발! 시작! 사운드 없음"): it sounds too, the same in both modes. A
    /// steel clunk as each number lands (the one the user picked for the course reveal's 3 and 2, R594, silent since that
    /// count moved here), and on the word that set's deep boom with the race's horn (sfx_start_go) over it. Flat, at the
    /// effects volume. Nothing is sent: every PC sounds the count it shows.</para>
    /// <para>The caller says what it is now, every frame it is up (Show); a frame nobody says so it is gone.</para></summary>
    [DefaultExecutionOrder(20000)]
    public sealed class MatchCount : MonoBehaviour
    {
        /// <summary>How long the start's word stands.</summary>
        public const float GoSeconds = .9f;
        const float StageWide = 1280f, StageTall = 720f, NumberSize = 200f, GoSize = 168f, GoMost = 1000f;
        // between the score at the top and this player's own piece, whose head is a little above the middle of the picture
        const float NumberTop = 46f, BarTop = 283f, WordDown = 10f;
        const float BarWide = 240f, BarTall = 10f, BarLean = 4f, Land = .18f, Fade = .22f;
        // over the match's own HUD (0), under every menu and window
        const float SortingOrder = 4f;
        static readonly Color White = new Color32(255, 247, 234, 255), Gold = new Color32(255, 192, 58, 255), Track = new Color(42 / 255f, 24 / 255f, 14 / 255f, .85f);

        const string TickPath = "Loading/CourseReveal/Sound/RevealCount", BoomPath = "Loading/CourseReveal/Sound/RevealCountLast",
                     HornPath = "PawnRushMiniGameSfx/sfx_start_go";
        const float TickGain = .9f, BoomGain = .8f, HornGain = 1f;
        // A number or the word first seen this long after it landed (a long freeze, a window just closed) stays silent.
        const float LateSound = .25f;

        static MatchCount current;

        const int FitFrames = 6;

        VisualElement screen, box;
        LoadingScreenView.RSlant bar;
        Label number, word;
        PanelSettings panel;
        float left, total;
        string goText = "", fitted = "";
        int askedAt = -10, warming, fits;
        bool warmed;
        AudioSource voice;
        AudioClip tick, boom, horn;
        // What last sounded: a number, 0 the word, -1 nothing in this count yet.
        int sounded = -1;

        /// <summary>Whether a count is up now, so its word is what sounds the start (PawnRushRaceSounds keeps its horn for a
        /// start nobody counts).</summary>
        public static bool Counting => current != null && Time.frameCount - current.askedAt <= 1;

        /// <summary>What to show this frame: `left` seconds to the start of a count `total` long (past it, below 0), and the
        /// word the start is called with.</summary>
        public static void Show(float left, float total, string go)
        {
            var count = Ready();
            count.left = left;
            count.total = Mathf.Max(.01f, total);
            count.goText = go ?? "";
            count.askedAt = Time.frameCount;
        }

        /// <summary>Makes it ahead of the first number, with its letters, while the match still loads or flies its course.</summary>
        public static void Warm(string go)
        {
            var count = Ready();
            if (count.warmed) return;
            count.warmed = true;
            count.goText = go ?? "";
            count.warming = FitFrames + 2;
        }

        static MatchCount Ready()
        {
            if (current == null) current = new GameObject("Match count").AddComponent<MatchCount>();
            return current;
        }

        void Awake()
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int((int)StageWide, (int)StageTall);
            panel.sortingOrder = SortingOrder;
            if (RuntimePanels.CaptureTarget != null) panel.targetTexture = RuntimePanels.CaptureTarget;
            var theme = Resources.Load<ThemeStyleSheet>("NetworkTheme");
            if (theme != null) panel.themeStyleSheet = theme;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.rootVisualElement.StretchToParentSize();
            document.rootVisualElement.pickingMode = PickingMode.Ignore;
            document.rootVisualElement.style.unityFont = RuntimePanels.BodyFont;
            screen = new VisualElement { pickingMode = PickingMode.Ignore };
            screen.StretchToParentSize();
            document.rootVisualElement.Add(screen);
            box = Box(screen, 0f, 0f, StageWide, StageTall);
            box.style.transformOrigin = new TransformOrigin(0f, 0f);
            number = Words(box, NumberSize);
            Place(number, 340f, NumberTop, 600f, 270f);
            Face(number, "3210");
            var track = new LoadingScreenView.RSlant(BarLean, Track);
            box.Add(track);
            Place(track, (StageWide - BarWide) / 2f, BarTop, BarWide, BarTall);
            bar = new LoadingScreenView.RSlant(BarLean, Color.clear);
            track.Add(bar);
            Place(bar, 0f, 0f, BarWide, BarTall);
            bar.Bar(0f, BarTall, Gold);
            word = Words(box, GoSize);
            Place(word, 0f, NumberTop, StageWide, 270f);
            screen.style.display = DisplayStyle.None;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            voice.bypassReverbZones = true;
            voice.priority = 0;
            tick = Resources.Load<AudioClip>(TickPath);
            boom = Resources.Load<AudioClip>(BoomPath);
            horn = Resources.Load<AudioClip>(HornPath);
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            if (panel != null) Destroy(panel);
        }

        void LateUpdate()
        {
            if (screen == null) return;
            // (one frame of grace: a caller may draw its HUD after this has run)
            bool asked = Time.frameCount - askedAt <= 1 && left <= total && left > -GoSeconds;
            if (!asked) sounded = -1;
            if (!asked && warming <= 0)
            {
                screen.style.display = DisplayStyle.None;
                return;
            }
            screen.style.display = DisplayStyle.Flex;
            FitStage();
            FitWord();
            if (!asked)
            {
                // drawn once unseen: its letters are made and its panel is up before the 3
                warming--;
                box.style.opacity = .004f;
                number.text = "54321";
                Shown(number, true);
                Shown(word, true);
                return;
            }
            warming = 0;
            box.style.opacity = 1f;

            bool started = left <= 0f;
            int n = Mathf.Max(1, Mathf.CeilToInt(left));
            float age = started ? -left : n - left, length = started ? GoSeconds : 1f;
            float land = Mathf.Clamp01(age / Land), pop = 1f + .5f * Mathf.Min(1f, GameSettings.ShakeScale) * Mathf.Pow(1f - land, 3f);
            float fade = 1f - Mathf.Clamp01((age - (length - Fade)) / Fade);
            Sound(started ? 0 : n, age);
            Shown(number, !started);
            Shown(bar.parent, !started);
            Shown(word, started);
            if (started)
            {
                word.style.scale = new Scale(new Vector2(pop, pop));
                word.style.opacity = fade;
                return;
            }
            string text = n.ToString();
            if (number.text != text) number.text = text;
            number.style.scale = new Scale(new Vector2(pop, pop));
            number.style.opacity = fade;
            bar.BarFill(Mathf.Clamp01(left / total));
        }

        // Once per number and once for the word, as it lands.
        void Sound(int what, float age)
        {
            if (what == sounded) return;
            sounded = what;
            if (age > LateSound) return;
            voice.volume = GameSettings.Effects;
            if (what > 0) { Play(tick, TickGain); return; }
            Play(boom, BoomGain);
            Play(horn, HornGain);
        }

        void Play(AudioClip clip, float gain)
        {
            if (clip != null) voice.PlayOneShot(clip, gain);
        }

        // The 1280 x 720 stage in the middle of whatever shape the window has.
        void FitStage()
        {
            float w = screen.layout.width, h = screen.layout.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
            float k = Mathf.Min(w / StageWide, h / StageTall);
            box.style.left = (w - StageWide * k) / 2f;
            box.style.top = (h - StageTall * k) / 2f;
            box.style.scale = new Scale(new Vector2(k, k));
        }

        // A longer word of another language is drawn smaller.
        void FitWord()
        {
            if (fitted == goText && fits >= FitFrames) return;
            if (fitted != goText)
            {
                fitted = goText;
                fits = 0;
                word.text = goText;
                word.style.fontSize = GoSize;
                // (the other title faces stand a little higher on their line than the numbers')
                word.style.top = NumberTop + (Face(word, goText) ? WordDown : 0f);
            }
            float now = word.resolvedStyle.fontSize;
            if (word.panel == null || !(now > 1f)) return;
            fits++;
            float wide = word.MeasureTextSize(goText, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * GoSize / now;
            word.style.fontSize = wide <= GoMost ? GoSize : Mathf.Floor(GoSize * GoMost / wide);
        }

        // The title screen's letters for what they have (Latin, Cyrillic, the digits, in every language); Hangul and Chinese in
        // their own title faces (true then), black and leaning too (R1204); else the body's own, thickened.
        static bool Face(Label label, string text)
        {
            bool latin = true;
            foreach (char c in text) latin &= c < 0x250 || c >= 0x400 && c < 0x460;
            var face = latin ? RuntimePanels.TitleFont : RuntimePanels.DisplayFaceFor(text);
            label.style.unityFont = face != null ? face : RuntimePanels.BodyFont;
            label.style.unityFontStyleAndWeight = face == null ? FontStyle.BoldAndItalic : FontStyle.Normal;
            return face != null && !latin;
        }

        static void Shown(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        static VisualElement Box(VisualElement parent, float x, float y, float w, float h)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(e, x, y, w, h);
            parent.Add(e);
            return e;
        }

        static void Place(VisualElement e, float x, float y, float w, float h)
        {
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            e.style.width = w;
            e.style.height = h;
        }

        static Label Words(VisualElement parent, float size)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.fontSize = size;
            label.style.color = White;
            label.style.textShadow = new TextShadow { offset = new Vector2(0f, 6f), blurRadius = 18f, color = new Color(0f, 0f, 0f, .65f) };
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0f;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0f;
            parent.Add(label);
            return label;
        }
    }
}
