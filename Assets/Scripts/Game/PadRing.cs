using System;
using System.Runtime.CompilerServices;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace ChessFight.Game
{
    /// <summary>
    /// What a player with a controller sees of <see cref="PadFocus"/> (R1237): the chosen thing itself is lit, softly breathing, and that
    /// is all. (The user 2026-12-30, of the gold frame and the A and B it had at first: "금색 테두리 안해도 돼고 그냥 버튼 위에 표시만
    /// 하면 되잖아 그리고 A B표시도 안해도 돼", then of LB and RB beside the tabs: "LB RB 이런식으로 표시 안해줘도 돼".) The light lies under a button's words, never over them: a
    /// gold button with its words paled looks switched off. A plate lights its own face (<see cref="WalnutPlate.Kindle"/>), an IMGUI
    /// screen's button asks for <see cref="Glow"/> as it draws, and only what wears no plate gets a faint sheet laid over it.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(30000)]
    public sealed class PadRing : MonoBehaviour
    {
        const float SortingOrder = 950f, FadeIn = .08f, Give = .2f, Breath = 1.5f;
        static readonly Color Light = new Color32(255, 214, 150, 255), Shade = new Color32(84, 44, 14, 255);

        /// <summary>The capture tool's: drawn into this instead of the screen (RuntimePanels.CaptureTarget is the screen's under it).</summary>
        public static RenderTexture CaptureTarget;

        static PadRing instance;
        PanelSettings panel;
        VisualElement root, ring;
        Rect at;           // where the light is now, in the panel's units
        float lean, shown, glow, given = 1f;
        Color colour;
        VisualElement was;
        string wasId;
        int presses;

        public static void Ensure()
        {
            if (instance != null) return;
            var host = new GameObject("Pad Ring");
            DontDestroyOnLoad(host);
            host.AddComponent<PadRing>();
        }

#if UNITY_EDITOR
        /// <summary>For the capture tool: made anew, into <see cref="CaptureTarget"/>.</summary>
        public static void Renew()
        {
            if (instance != null) DestroyImmediate(instance.gameObject);
            instance = null;
            Ensure();
        }
#endif

        void Awake()
        {
            instance = this;
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            panel.match = 1f;   // by the height: the marks keep one size on a wide screen
            panel.sortingOrder = SortingOrder;
            if (CaptureTarget != null)
            {
                panel.targetTexture = CaptureTarget;
                panel.clearColor = true;
                panel.colorClearValue = Color.clear;
            }
            var theme = Resources.Load<ThemeStyleSheet>("NetworkTheme");
            if (theme != null) panel.themeStyleSheet = theme;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = panel;
            root = document.rootVisualElement;
            root.StretchToParentSize();
            root.pickingMode = PickingMode.Ignore;
            ring = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, top = 0f, right = 0f, bottom = 0f, opacity = 0f } };
            ring.generateVisualContent += Draw;
            root.Add(ring);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            WalnutPlate.Kindle(was, 0f);
            if (panel != null) Destroy(panel);
        }

        void LateUpdate()
        {
            GamePad.HideCursor();
            float unit = High / 720f, dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
            // Another thing is lit at once, not slid to.
            if (PadFocus.Chosen != was || PadFocus.ChosenId != wasId)
            {
                WalnutPlate.Kindle(was, 0f);
                was = PadFocus.Chosen;
                wasId = PadFocus.ChosenId;
                shown = 0f;
            }
            shown = PadFocus.HasChoice ? Mathf.MoveTowards(shown, 1f, dt / FadeIn) : 0f;
            if (presses != PadFocus.Pressed) { presses = PadFocus.Pressed; given = 0f; }
            given = Mathf.Min(1f, given + dt / Give);
            float breath = GameSettings.ReduceShake ? .5f : .5f + .5f * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / Breath);
            glow = shown * Mathf.Lerp(.75f, 1f, breath) + .6f * shown * (1f - given);
            if (shown <= 0f) WalnutPlate.Kindle(was, 0f);
            var row = shown > 0f ? PadFocus.ChosenRow : null;
            bool plate = shown > 0f && WalnutPlate.Kindle(PadFocus.Chosen, glow);
            Under(shown > 0f && !plate && row == null && PadFocus.Chosen is TextElement said && !string.IsNullOrEmpty(said.text) ? said : null);
            bool sheet = shown > 0f && PadFocus.Chosen != null && under == null && (row != null || !plate);
            ring.style.opacity = sheet ? 1f : 0f;
            if (sheet)
            {
                var want = PadFocus.ChosenAt;
                at = new Rect(want.x / unit, want.y / unit, want.width / unit, want.height / unit);
                lean = PadFocus.ChosenLean;
                if (row != null)
                {
                    // (the row is in the same panel: the same units as the chosen thing's)
                    var mine = PadFocus.Chosen.worldBound;
                    float by = mine.width > 0f ? at.width / mine.width : 1f;
                    var all = row.worldBound;
                    at = new Rect(all.x * by, all.y * by, all.width * by, all.height * by);
                    lean = 0f;
                }
                // Dark words stand on something bright: shaded a little, not whitened. (An empty line's pale words say nothing of it.)
                var words = PadFocus.Chosen.resolvedStyle.color;
                bool dark = row == null && !(PadFocus.Chosen is TextField) && words.a > .3f && .3f * words.r + .59f * words.g + .11f * words.b < .4f;
                colour = dark ? Shade : Light;
                colour.a = row != null && PadFocus.Adjusting ? .085f * shown : (row != null ? .06f : dark ? .16f : .075f) * glow;
                ring.MarkDirtyRepaint();
            }
        }

        float High => panel.targetTexture != null ? panel.targetTexture.height : Screen.height;

        // ---------------------------------------------------------------- the light

        /// <summary>How brightly the IMGUI button of this name is lit now (0: not chosen; about 1, more just after a press).</summary>
        public static float Glow(string id) => instance != null && id != null && PadFocus.HasChoice && PadFocus.ChosenId == id && instance.wasId == id ? instance.glow : 0f;

        // A button that is only words (a tab of the friends' window): the light is drawn by the button itself, before its words.
        static readonly ConditionalWeakTable<VisualElement, object> drawing = new ConditionalWeakTable<VisualElement, object>();
        TextElement under;

        void Under(TextElement e)
        {
            if (e != under) under?.MarkDirtyRepaint();
            under = e;
            if (e == null) return;
            if (!drawing.TryGetValue(e, out _))
            {
                drawing.Add(e, this);
                e.generateVisualContent = (Action<MeshGenerationContext>)DrawUnder + e.generateVisualContent;
            }
            e.MarkDirtyRepaint();
        }

        static void DrawUnder(MeshGenerationContext context)
        {
            if (instance == null || context.visualElement != instance.under || instance.shown <= 0f) return;
            var size = context.visualElement.layout.size;
            var light = Light;
            light.a = .085f * instance.glow;
            var pen = context.painter2D;
            pen.fillColor = light;
            pen.BeginPath();
            pen.MoveTo(new Vector2(-5f, -2f));
            pen.LineTo(new Vector2(size.x + 5f, -2f));
            pen.LineTo(new Vector2(size.x + 5f, size.y + 2f));
            pen.LineTo(new Vector2(-5f, size.y + 2f));
            pen.ClosePath();
            pen.Fill();
        }

        void Draw(MeshGenerationContext context)
        {
            if (at.width < 1f || at.height < 1f) return;
            var pen = context.painter2D;
            pen.fillColor = colour;
            pen.BeginPath();
            pen.MoveTo(new Vector2(at.x + lean * at.height, at.y));
            pen.LineTo(new Vector2(at.xMax, at.y));
            pen.LineTo(new Vector2(at.xMax - lean * at.height, at.yMax));
            pen.LineTo(new Vector2(at.x, at.yMax));
            pen.ClosePath();
            pen.Fill();
        }
    }
}
