using System;
using ChessFight.Network;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // Title screen. NetworkRuntime starts Steam while this is on screen, and a
    // click on the start plate moves on (R64: no longer any key, so Esc can open
    // the settings window). The castle hall race behind the title (R150) is IntroStage, built
    // here at run time so the scene file stays untouched.
    //
    // R84: the opening logo plays over it once per run of the game; the first
    // time (no name saved yet) the plate leads to the name screen, and from
    // there, or straight from the plate, the scene transition (the board closing
    // through a king, opening through a knight) carries the player to the lobby.
    // R85: "이름 바꾸기" beside the plate opens the name screen at any time
    // (NameChange) and comes back here.
    [DisallowMultipleComponent]
    public sealed class IntroController : MonoBehaviour
    {
        const float MinimumShow = 1f;
        // The start plate's release plays before the transition starts.
        const float LeaveDelay = .3f;
        static readonly Color Ready = new Color(.36f, .89f, .54f);
        static readonly Color Waiting = new Color(1f, .78f, .31f);
        static readonly Color Failed = new Color(1f, .47f, .39f);

        PanelSettings ownedPanel;
        Texture2D shade;
        Label status;
        VisualElement root, press, rename, chip, dot;
        NameScreen nameScreen;
        float shownAt, leaveAt = -1;
        bool armed, logoDone, left;

        void Awake()
        {
            new GameObject("Intro Stage").AddComponent<IntroStage>().Build(Camera.main);

            root = RuntimePanels.Create(gameObject, Resources.Load<VisualTreeAsset>("IntroHud"),
                                        Resources.Load<ThemeStyleSheet>("NetworkTheme"), null,
                                        new Vector2Int(1280, 720), out ownedPanel);
            status = root?.Q<Label>("intro-status");
            press = root?.Q<VisualElement>("intro-press");
            rename = root?.Q<VisualElement>("intro-rename");
            chip = root?.Q<VisualElement>("intro-chip");
            dot = root?.Q<VisualElement>("intro-dot");
            var shadeElement = root?.Q<VisualElement>("intro-shade");
            if (shadeElement != null)
            {
                shade = Shade();
                shadeElement.style.backgroundImage = new StyleBackground(shade);
            }
            Title();
            // 10-27 (승규 님): "클릭해서 시작" keeps its gold slab (they liked its colour); "이름 바꾸기" is glass as the lobby
            if (press != null) ChunkyButtons.Make(press);
            if (rename != null) GlassPlate.Button(rename, 10f);
            shownAt = Time.unscaledTime;
            // The opening logo, once per run; the title counts its minimum time
            // from when the logo is gone.
<<<<<<< HEAD
            LogoIntro.Play(() => { logoDone = true; shownAt = Time.unscaledTime; });
=======
            LogoIntro.Play(() => { logoDone = true; shownAt = Time.unscaledTime; LobbyMusic.Begin(); });   // R654: the music with the title
>>>>>>> main
        }

        void Update()
        {
            var session = NetworkRuntime.Instance != null ? NetworkRuntime.Instance.Session : null;
            string text = Describe(session);
            if (status != null) status.text = text;
            if (chip != null) chip.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (dot != null && session != null)
                dot.style.backgroundColor = session.Online ? Ready : string.IsNullOrEmpty(session.Error) ? Waiting : Failed;

            bool ready = logoDone && Time.unscaledTime - shownAt >= MinimumShow;
            RunRoad();
            if (press != null) press.style.opacity = ready ? 1f : .55f;
            if (rename != null) rename.style.opacity = ready ? 1f : .55f;
            // Nothing here takes input under the logo, the transition or the name
            // screen opened by "이름 바꾸기", or once the player has moved on.
            if (!logoDone || SceneTransition.Busy || NameChange.Showing || left) { armed = false; return; }
<<<<<<< HEAD
            if (LegacyKeys.Down(KeyCode.Escape)) SettingsWindow.Toggle();
=======
            // R794 (user 11-23, "인트로에서는 설정창 못하게 막아"): Esc no longer opens the settings window on the title
            // screen (R64 had it); the lobby's Esc and the in-game menu still do.
>>>>>>> main
            if (nameScreen != null) return;

            if (leaveAt >= 0)
            {
                if (Time.unscaledTime - leaveAt >= LeaveDelay) Leave();
                return;
            }
            // A press that started under the logo must not start the game when it is let go.
            if (MouseDown()) armed = true;
            // A failed Steam start still continues: the lobby has the retry button.
            if (ready && armed && !SettingsWindow.IsOpen)
            {
                if (Released(press)) leaveAt = Time.unscaledTime;
                else if (Released(rename))
                {
                    armed = false;
<<<<<<< HEAD
                    NameChange.Begin(Fraction(rename), () => Fraction(rename), "시작 화면");
=======
                    NameChange.Begin(Fraction(rename), () => Fraction(rename), Loc.T("시작 화면"));
>>>>>>> main
                }
            }
        }

        // R150: the title in Exo 2, CHESS's lower half in ebony (a clip over a copy of
        // the word, sized once it is laid out), and the road line drawn as slanted dashes.
        VisualElement road;
        float roadOffset;
        static readonly Color[] RoadColors =
        {
            PieceFigure.Hex(0xF3E9D2), PieceFigure.Hex(0x1C1612), PieceFigure.Hex(0xF2C14E), PieceFigure.Hex(0x1C1612)
        };
        const float DashWidth = 34f, DashGap = 6f, DashSlant = 4f, RoadSpeed = 70f;

        void Title()
        {
            if (root == null) return;
            var font = RuntimePanels.TitleFont;
            if (font != null)
                root.Query<Label>(className: "intro-title").ForEach(l => { l.style.unityFont = font; l.style.unityFontStyleAndWeight = FontStyle.Normal; });
            var chess = root.Q<VisualElement>("intro-chess");
            var low = root.Q<VisualElement>("intro-chess-low");
            var dark = root.Q<Label>("intro-chess-dark");
            if (chess != null && low != null && dark != null)
                chess.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    // The word's own height, not the margin that pulls FIGHT up under it.
                    float h = chess.resolvedStyle.height, cut = Mathf.Round(h * .59f);
                    low.style.top = cut;
                    low.style.height = Mathf.Max(0, h - cut + 30f);
                    dark.style.top = -cut;
                });
            road = root.Q<VisualElement>("intro-road-run");
            if (road != null)
            {
                road.style.width = 700f;
                road.generateVisualContent += DrawRoad;
            }
        }

        void RunRoad()
        {
            if (road == null) return;
            roadOffset += Time.unscaledDeltaTime * RoadSpeed;
            road.MarkDirtyRepaint();
        }

        void DrawRoad(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            float h = road.resolvedStyle.height, step = DashWidth + DashGap, cycle = step * RoadColors.Length;
            float start = Mathf.Repeat(roadOffset, cycle) - cycle;
            for (int i = 0; start + i * step < 700f; i++)
            {
                float x = start + i * step;
                painter.fillColor = RoadColors[i % RoadColors.Length];
                painter.BeginPath();
                painter.MoveTo(new Vector2(x + DashSlant, 0));
                painter.LineTo(new Vector2(x + DashWidth + DashSlant, 0));
                painter.LineTo(new Vector2(x + DashWidth - DashSlant, h));
                painter.LineTo(new Vector2(x - DashSlant, h));
                painter.ClosePath();
                painter.Fill();
            }
        }

        // From the start plate: the name screen the first time, else the lobby.
        void Leave()
        {
            leaveAt = -1;
            var from = Fraction(press);
            if (PlayerProfile.HasName) { GoToLobby(from); return; }
<<<<<<< HEAD
            SceneTransition.Run("이름 설정", from, ShowNameScreen, () => nameScreen != null && nameScreen.Ready,
=======
            SceneTransition.Run(Loc.T("이름 설정"), from, ShowNameScreen, () => nameScreen != null && nameScreen.Ready,
>>>>>>> main
                                () => nameScreen != null ? nameScreen.PawnAt : new Vector2(.5f, .5f));
        }

        void ShowNameScreen()
        {
            if (nameScreen != null) return;
            nameScreen = new GameObject("Name Screen").AddComponent<NameScreen>();
            nameScreen.Build(Prefill());
            nameScreen.Confirmed += name =>
            {
                PlayerProfile.Set(name);
                GoToLobby(nameScreen.PawnAt);
            };
        }

        // The first time there is no saved name yet: the Steam name, if it is a
        // name the screen would take.
        static string Prefill()
        {
            if (PlayerProfile.HasName) return PlayerProfile.Name;
            string steam = "";
            try
            {
                var session = NetworkRuntime.Instance != null ? NetworkRuntime.Instance.Session : null;
                if (session != null && session.Online) steam = PlayerNames.Tidy(SteamFriends.GetPersonaName());
            }
            catch (InvalidOperationException) { steam = ""; }
            return PlayerNames.Check(steam, false).Ok ? steam : "";
        }

        // The lobby loads behind the board; the board opens on the player's own
        // piece once the lobby has built its stage.
<<<<<<< HEAD
=======
        // R841 (user 11-25 "위치는 이름을 입력 한 후 튜토리얼 씬에 할 수 있게"; Docs/Player/TUTORIAL_DESIGN_v0.1.md 7): a PC
        // that has not finished or skipped the tutorial goes to the Tutorial scene first - after the name screen the first
        // time, straight from the start plate when the name is already there (a game quit halfway through it) - and
        // the tutorial goes on to the lobby itself. Not when the player is already with someone (started from an
        // invite): the tutorial must never stand between a player and the friends waiting.
>>>>>>> main
        void GoToLobby(Vector2 from)
        {
            if (left) return;
            left = true;
            AsyncOperation load = null;
            int loadedFrame = -1;
<<<<<<< HEAD
            SceneTransition.Run("로비", from,
=======
            if (TutorialFirst())
            {
                SceneTransition.Run(Loc.T("튜토리얼"), from,
                    () => load = SceneManager.LoadSceneAsync(SceneNames.Tutorial),
                    () =>
                    {
                        if (load == null || !load.isDone) return false;
                        if (loadedFrame < 0) loadedFrame = Time.frameCount;
                        // A couple of frames for the scene's pawn, map dressing and water to be made.
                        return Time.frameCount > loadedFrame + 3;
                    },
                    () => new Vector2(.5f, .5f));
                return;
            }
            SceneTransition.Run(Loc.T("로비"), from,
>>>>>>> main
                () => load = SceneManager.LoadSceneAsync(SceneNames.Lobby),
                () =>
                {
                    if (load == null || !load.isDone || UnityEngine.Object.FindAnyObjectByType<LobbyStage>() == null) return false;
                    if (loadedFrame < 0) loadedFrame = Time.frameCount;
                    // A couple of frames for the lobby's HUD to lay out and its stage to draw.
                    return Time.frameCount > loadedFrame + 2;
                },
                LobbyPlayerAt);
        }

<<<<<<< HEAD
=======
        // The tutorial comes first: not done at this PC, the scene is in this build, and the player is alone.
        static bool TutorialFirst()
        {
            if (GameSettings.Bool(SceneNames.TutorialDone, false)) return false;
            if (!Application.CanStreamedLevelBeLoaded(SceneNames.Tutorial)) return false;
            return !TutorialGuard.WithOthers();
        }

>>>>>>> main
        static Vector2 LobbyPlayerAt()
        {
            var stage = UnityEngine.Object.FindAnyObjectByType<LobbyStage>();
            return stage != null ? stage.SelfOnScreen() : new Vector2(.5f, .62f);
        }

        // An element's centre as a fraction of the screen (0..1 from the top left).
        Vector2 Fraction(VisualElement element)
        {
            if (element?.panel == null || root == null || root.worldBound.width <= 0) return new Vector2(.5f, .5f);
            var c = element.worldBound.center;
            var r = root.worldBound;
            return new Vector2((c.x - r.x) / r.width, (c.y - r.y) / r.height);
        }

        // The mouse button let go over the plate this frame. Read from the mouse
        // rather than a UI event so the title still works where pointer events do
        // not arrive (NetworkHudView's fallback click is for the same case); the
        // plate's own press and spring still come from ChunkyButtons.
        static bool Released(VisualElement plate)
        {
            if (plate?.panel == null) return false;
            bool up;
            Vector2 screen;
            try { up = Input.GetMouseButtonUp(0); screen = Input.mousePosition; }
            catch (InvalidOperationException) { return false; }
            if (!up) return false;
            var point = RuntimePanelUtils.ScreenToPanel(plate.panel, new Vector2(screen.x, Screen.height - screen.y));
            return plate.worldBound.Contains(point);
        }

        static bool MouseDown()
        {
            try { return Input.GetMouseButtonDown(0); }
            catch (InvalidOperationException) { return false; }
        }

        static string Describe(SteamSession session)
        {
            if (session == null) return "";
            if (session.Online)
            {
                string name = session.Name(session.Self);
                return string.IsNullOrEmpty(name) ? Loc.T("STEAM 연결됨") : Loc.F("STEAM 연결됨 · {0}", name);
            }
            return string.IsNullOrEmpty(session.Error) ? Loc.T("Steam 연결 중...") : session.Error;
        }

        // Walnut fading out left to right: light behind the title, gone by the board. R150: the
        // hall behind is dark already, and a strong shade (.66 at the left) made the left column
        // grey beside the right one, so it is only a faint .26 now.
        static Texture2D Shade()
        {
            const int width = 256;
            var texture = new Texture2D(width, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Intro Shade"
            };
            var walnut = new Color(44 / 255f, 26 / 255f, 14 / 255f);
            for (int x = 0; x < width; x++)
            {
                float u = x / (width - 1f);
                walnut.a = StageKit.Darkening(u < .48f ? Mathf.Lerp(.5f, .1f, u / .48f) : Mathf.Lerp(.1f, 0f, (u - .48f) / .52f));
                texture.SetPixel(x, 0, walnut);
            }
            texture.Apply();
            return texture;
        }

        void OnDestroy()
        {
            if (ownedPanel != null) Destroy(ownedPanel);
            if (shade != null) Destroy(shade);
        }
    }
}
