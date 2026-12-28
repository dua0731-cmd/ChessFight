using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The settings that act on the whole screen rather than one scene (R77):
    // brightness (a dark veil below 1, a faint light one above), the performance
    // line top right (R1100: FPS · 핑 · 패킷 손실, each on its own switch; it was
    // the frame counter alone), and muting the game while its window is in the
    // background. One object for the whole run, above every panel, never taking a click.
    [DisallowMultipleComponent]
    public sealed class ScreenOverlay : MonoBehaviour
    {
        const float SortingOrder = 1000f;
        // R1100: the line's colours - the frame rate in the game's ink (no grade, user 12-15), a ping or a loss by its
        // grade as the metrics box's (NetHealth: green, orange, red), grey with no number.
        static readonly Color Ink = new Color32(243, 235, 221, 255);
        static readonly Color GoodColour = new Color32(75, 224, 143, 255);
        static readonly Color WarnColour = new Color32(255, 162, 58, 255);
        static readonly Color BadColour = new Color32(255, 90, 95, 255);
        static readonly Color NoneColour = new Color(243 / 255f, 235 / 255f, 221 / 255f, .62f);
        const int Items = 3;   // FPS, 핑, 패킷 손실 - left to right

        static ScreenOverlay instance;
        PanelSettings panel;
        VisualElement veil;
        VisualElement line;
        readonly VisualElement[] seps = new VisualElement[Items], items = new VisualElement[Items];
        readonly Label[] keys = new Label[Items], values = new Label[Items], units = new Label[Items];
        readonly bool[] itemOn = new bool[Items];
        bool lineShown;
        float frames, elapsed, lineAt;
        bool focused = true;
        // R674, settings → 경기 잡힘 알림음: the match-found screen (its sounds) is heard this long even while the window
        // is behind another and 창이 뒤에 있으면 소리 끄기 is on.
        const float DingSeconds = 6f;
        float dingUntil = -1f;

        /// <summary>The entrance screen has found a match (LoadingScreenView: the course reveal, Sword Fight's pick).</summary>
        public static void MatchFound()
        {
            if (instance == null || instance.focused || !GameSettings.ReadyDing) return;
            instance.dingUntil = Time.realtimeSinceStartup + DingSeconds;
            instance.Apply();
        }

        public static void Ensure()
        {
            if (instance != null) return;
            var host = new GameObject("Screen Overlay");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<ScreenOverlay>();
        }

        void Awake()
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            // R1100: by the screen's height, as the match HUDs' IMGUI (unit = height / 720), so the line and what moves
            // down under it keep one size on a wide screen too.
            panel.match = 1f;
            panel.sortingOrder = SortingOrder;
            var theme = Resources.Load<ThemeStyleSheet>("NetworkTheme");
            if (theme != null) panel.themeStyleSheet = theme;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = panel;
            var root = document.rootVisualElement;
            root.StretchToParentSize();
            root.pickingMode = PickingMode.Ignore;

            veil = new VisualElement { pickingMode = PickingMode.Ignore };
            veil.StretchToParentSize();
            root.Add(veil);
            BuildLine(root);

            GameSettings.Changed += Apply;
            Apply();
        }

        // R1100: "FPS 60 | 핑 42 ms | 패킷 손실 1.2 %" in one box, each item with the separator before it (shown when an
        // item left of it is).
        void BuildLine(VisualElement root)
        {
            line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("perf-line");
            WalnutPlate.On(line);
            line.style.display = DisplayStyle.None;
            for (int i = 0; i < Items; i++)
            {
                seps[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                seps[i].AddToClassList("perf-sep");
                line.Add(seps[i]);
                items[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                items[i].AddToClassList("perf-item");
                keys[i] = Text(items[i], "perf-key");
                values[i] = Text(items[i], "perf-val");
                units[i] = Text(items[i], "perf-unit");
                line.Add(items[i]);
            }
            units[0].style.display = DisplayStyle.None;   // the frame rate has none
            units[1].text = "ms";
            units[2].text = "%";
            root.Add(line);
        }

        static Label Text(VisualElement parent, string kind)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(kind);
            label.style.unityFont = RuntimePanels.KoreanFont;
            parent.Add(label);
            return label;
        }

        void Apply()
        {
            if (veil == null) return;
            float b = GameSettings.Brightness;
            veil.style.backgroundColor = b < 1f ? new Color(0f, 0f, 0f, Mathf.Clamp01((1f - b) * .9f))
                                                : new Color(1f, .96f, .88f, Mathf.Clamp01((b - 1f) * .18f));
            veil.style.display = Mathf.Abs(b - 1f) < .01f ? DisplayStyle.None : DisplayStyle.Flex;
            lineAt = 0f;   // a switch in 정보 표시 shows at once
            bool heard = focused || !GameSettings.MuteInBackground || Time.realtimeSinceStartup < dingUntil;
            AudioListener.volume = heard ? GameSettings.Master : 0f;
        }

        float sizeAt;

        void Update()
        {
            if (dingUntil >= 0f && (focused || Time.realtimeSinceStartup >= dingUntil)) { dingUntil = -1f; Apply(); }
            CountFrames();
            UpdateLine();
            if (Time.unscaledTime >= sizeAt) { sizeAt = Time.unscaledTime + 1f; GameSettings.FollowScreen(); }   // R1221
        }

        // Frames a second over each half second while FPS 표시 is on.
        void CountFrames()
        {
            if (!GameSettings.ShowFps)
            {
                PerfLine.Fps = -1;
                frames = elapsed = 0f;
                return;
            }
            frames++;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < .5f) return;
            PerfLine.Fps = Mathf.RoundToInt(frames / elapsed);
            frames = elapsed = 0f;
            lineAt = 0f;
        }

        // R1100: the line is up while any of its items is switched on, except in the lobby
        // and under the settings window (full screen, its own name chip top right). Where it is up, the match HUDs at the
        // top right move down by PerfLine.Drop; nobody who leaves the three off sees anything move.
        void UpdateLine()
        {
            bool fpsOn = GameSettings.ShowFps, pingOn = GameSettings.ShowPing, lossOn = GameSettings.ShowLoss;
            bool show = (fpsOn || pingOn || lossOn) && !PerfLine.LobbyBar && !SettingsWindow.IsOpen;
            if (show != lineShown)
            {
                lineShown = show;
                line.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                lineAt = 0f;
            }
            PerfLine.Shown = show;
            if (!show)
            {
                PerfLine.Drop = 0f;
                return;
            }
            // The panel is scaled by the screen's height (match 1): a unit of the 1280 x 720 frame is height / 720 pixels.
            float scale = Screen.height / 720f;
            PerfLine.Drop = Mathf.Ceil((PerfLine.Top + PerfLine.Height) * scale);
            var box = line.worldBound;
            PerfLine.Left = box.width > 0f && !float.IsNaN(box.width) ? box.xMin * scale : Screen.width - 260f * scale;
            if (Time.unscaledTime < lineAt) return;
            lineAt = Time.unscaledTime + .5f;
            int ping = PerfLine.PingMs;
            double loss = PerfLine.LossShare;
            Fill(0, fpsOn, "FPS", PerfReadout.Fps(PerfLine.Fps), PerfLine.Fps > 0 ? Ink : NoneColour);
            Fill(1, pingOn, Loc.T("핑"), PerfReadout.Ping(ping), Colour(PerfReadout.PingGrade(ping)));
            Fill(2, lossOn, Loc.T("패킷 손실"), PerfReadout.Loss(loss), Colour(PerfReadout.LossGrade(loss)));
            bool left = false;
            for (int i = 0; i < Items; i++)
            {
                seps[i].style.display = left && itemOn[i] ? DisplayStyle.Flex : DisplayStyle.None;
                left |= itemOn[i];
            }
        }

        void Fill(int i, bool on, string key, string value, Color colour)
        {
            itemOn[i] = on;
            items[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            keys[i].text = key;
            values[i].text = value;
            values[i].style.color = colour;
            // No unit after a dash.
            if (i > 0) units[i].style.display = value == PerfReadout.None ? DisplayStyle.None : DisplayStyle.Flex;
        }

        static Color Colour(NetGrade grade) =>
            grade == NetGrade.Good ? GoodColour : grade == NetGrade.Warn ? WarnColour : grade == NetGrade.Bad ? BadColour : NoneColour;

        void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            Apply();
        }

        void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            if (instance == this) instance = null;
            if (panel != null) Destroy(panel);
            PerfLine.Shown = false;
            PerfLine.Drop = 0f;
        }
    }

    /// <summary>
    /// R1100 (user 12-15, the draft canvas "FPS 표시 전용 칸 시안"): the performance line's own place top right - FPS ·
    /// 핑 · 패킷 손실 on one line, each on its own switch (settings → 정보 표시, all off by default). ScreenOverlay draws
    /// it; the match HUDs drawn there (IMGUI draws over every UI Toolkit panel, which is why the frame counter was hidden
    /// under them) move down by <see cref="Drop"/> while it is up: Pawn Rush's standings list, Sword Fight's fall feed,
    /// the king's chess clock. The lobby shows none of it. The ping is
    /// Steam's own to the PC running the match (the metrics box's round trip also counts that PC's physics turn and rises
    /// when frames are low), the loss the share of snapshots lost; the match links report both once a second.
    /// </summary>
    public static class PerfLine
    {
        /// <summary>The line's top and height in the 1280 x 720 frame.</summary>
        public const float Top = 8f, Height = 24f;
        // A match link reports once a second; a report older than this means no online match.
        const float StaleSeconds = 3f;

        /// <summary>Frames a second over the last half second while FPS 표시 is on; -1 before the first count.</summary>
        public static int Fps { get; internal set; } = -1;
        /// <summary>The line is on the screen now.</summary>
        public static bool Shown { get; internal set; }
        /// <summary>Screen pixels a HUD at the top right moves down while the line is up (to the line's bottom: 32 in the
        /// 1280 x 720 frame); 0 while it is not.</summary>
        public static float Drop { get; internal set; }
        /// <summary>The line's left edge in screen pixels while it is up (a HUD at the top middle can tell if it reaches).</summary>
        public static float Left { get; internal set; }
        /// <summary>The lobby's top bar is up (NetworkHudView): the line stays off.</summary>
        public static bool LobbyBar { get; set; }

        static float reportedAt = -100f;
        static int reportedPing = -1;
        static double reportedLoss = -1d;

        /// <summary>Only then does a match link ask Steam for the ping.</summary>
        public static bool WantsPing => GameSettings.ShowPing;

        /// <summary>A match link, once a second while its match is on. <paramref name="runsMatch"/>: this PC runs the
        /// match (no ping, no loss - its own presses make no trip). <paramref name="pingMs"/>: Steam's ping to the PC that
        /// runs it (-1 unknown). <paramref name="lossShare"/>: the share of its snapshots lost (0..1, -1 unknown).</summary>
        public static void Report(bool runsMatch, int pingMs, double lossShare)
        {
            reportedAt = Time.realtimeSinceStartup;
            reportedPing = runsMatch ? -1 : pingMs;
            reportedLoss = runsMatch ? -1d : lossShare;
        }

        static bool Reported => Time.realtimeSinceStartup - reportedAt < StaleSeconds;
        internal static int PingMs => Reported ? reportedPing : -1;
        internal static double LossShare => Reported ? reportedLoss : -1d;
    }
}
