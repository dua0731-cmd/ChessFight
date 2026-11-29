using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The settings window (R64; laid out again in R77, Docs/Architecture/UI.md §12):
    // Esc on the title screen and in the lobby opens it full screen over a still
    // chess background (SettingsBackdrop). Categories across the top, each
    // category's pages down the left with a description box under them, one line
    // per setting (name left, value right: ‹ ›, a drop-down list or a slider),
    // key hints along the bottom. Every change is saved at once (GameSettings).
    // Design sample: https://claude.ai/artifact/C7WFSCyXfVj6wLX4zDRw4g (Settings2).
    //
<<<<<<< HEAD
    // Lines marked "준비 중" are saved but nothing in the game reads them yet
    // (controller, name tags...). The 음성 채팅 page (R131) uses the same lines, plus
    // GateLine (the voice-activated threshold over the live level) and MicLine.
=======
    // Every line acts on the game (R674 went through them against main). R786 (user 11-23, "지금 필요 없는 것
    // 지우고"): the lines for features the game does not have (controller, colour-blind modes, streamer mode...),
    // drawn dim as "준비 중" since R674, are gone; a feature gets its line when it comes. The 음성 채팅 page (R131)
    // uses the same lines, plus GateLine (the voice-activated threshold over the live level) and MicLine.
>>>>>>> main
    //
    // The screens own the Esc key: IntroController and NetworkHudView call
    // Toggle/Back. Back closes an open list, then calls off a key being bound,
    // then closes the window. While it is open those screens ignore their other
    // keys and clicks, and the chat stays shut.
    [DisallowMultipleComponent]
    public sealed class SettingsWindow : MonoBehaviour
    {
        // Above the entrance screen (LoadingScreenView, 100).
        const float SortingOrder = 200f;
        const float ScrollStep = 48f;

        static SettingsWindow current;
        static KeyCode[] capturable;
        static int tabIndex, pageIndex;

        public static bool IsOpen => current != null;
        // The Steam name for the top bar; the runtime sets it (null: offline).
        public static Func<string> Identity;
        // Voice chat (R131): the runtime's microphone level (0..1, null without Steam) and why it is
        // silent ("" when fine). While the 음성 채팅 page is open the voice keeps the microphone running
        // for the meters (VoicePageOpen), and plays my own voice back while VoiceEcho is on.
        public static Func<float> VoiceLevel;
        public static Func<string> VoiceProblem;
        public static bool VoicePageOpen { get; private set; }
        public static bool VoiceEcho { get; private set; }

        PanelSettings ownedPanel;
        VisualElement root, tabsBox, subsBox, view, content, bar, thumb, layer;
        Label descTitle, descText, descNote, resetText;
        readonly List<Action> refreshers = new List<Action>();
        // Built in Build, not as a field initializer: Unity refuses Screen calls in a constructor.
        List<Tab> tabs;
        float scroll;
        // A key being bound: which action and slot, and the frame it started.
        GameKey? waitingKey;
        int waitingSlot, waitingFrame;
        VisualElement openMenu;
        // The microphone test (소리 → 음성 채팅).
        AudioClip micClip;
        string micDevice;
        float micLevel;

        public static void Toggle()
        {
            if (IsOpen) Back();
            else Open();
        }

        public static void Open()
        {
            if (IsOpen) return;
            MenuSound.Play(MenuSound.Kind.Open);
            current = new GameObject("Settings Window").AddComponent<SettingsWindow>();
            current.Build();
        }

        public static void Back()
        {
            if (!IsOpen) return;
<<<<<<< HEAD
            if (current.openMenu != null) { current.CloseMenu(); return; }
=======
            if (current.openMenu != null) { MenuSound.Play(MenuSound.Kind.Close); current.CloseMenu(); return; }
>>>>>>> main
            if (current.waitingKey != null) { current.waitingKey = null; current.Refresh(); return; }
            Close();
        }

        public static void Close()
        {
            if (!IsOpen) return;
            MenuSound.Play(MenuSound.Kind.Close);
            Destroy(current.gameObject);
            current = null;
        }

        // ---------- what the window holds ----------

        abstract class Item
        {
            // Note: a side remark under the description, below a thin line (the editor-only screen lines).
            public string Label, Desc, Note;
<<<<<<< HEAD
            public bool Indent, Soon;
=======
            public bool Indent;
>>>>>>> main
            public Action Reset;
            // Shown only while this holds (null: always).
            public Func<bool> When;
        }

        // ‹ value › (Drop: a drop-down list instead).
        sealed class Choice : Item
        {
            public Func<string[]> Options;
            public Func<int> Get;
            public Action<int> Set;
            public bool Drop;
        }

        sealed class Slide : Item
        {
            public float Min, Max, Step;
            public Func<float> Get;
            public Action<float> Set;
            public Func<float, string> Show;
        }

        sealed class Keys : Item { public GameKey Key; }
<<<<<<< HEAD
=======
        // R842: a line with one button that does something (튜토리얼 다시 하기). Run says whether it could; when it
        // could not, the description panel shows Refused.
        sealed class Act : Item { public string Button, Refused; public Func<bool> Run; }

        /// <summary>R842: starts the tutorial again from the lobby (set by the game's runtime, which knows the scene and the
        /// party); false when it cannot just now. Null: the line is not shown.</summary>
        public static Func<bool> TutorialReplay;
>>>>>>> main
        sealed class MicTest : Item { }

        // The voice-activated threshold (R131): a slider whose rail also shows the live microphone level.
        sealed class Gate : Item { }

        sealed class Section { public string Title, Note; public Item[] Items; }
        sealed class Page { public string Name; public Section[] Sections; }
        sealed class Tab { public string Name; public Page[] Pages; }

        static readonly string[] OffOn = { "끔", "켬" };
<<<<<<< HEAD
        const string Soon = "아직 게임에 이 기능이 없어 값만 저장돼요.";

        // A value saved under an id; the game may not read it yet.
        static Choice Pick(string id, string label, string[] options, int fallback, string desc, bool drop = false,
                           bool soon = false, bool indent = false) =>
            new Choice
            {
                Label = label, Desc = desc, Soon = soon, Indent = indent, Drop = drop, Options = () => options,
=======

        // A value saved under an id (GameSettings), which the game reads.
        static Choice Pick(string id, string label, string[] options, int fallback, string desc, bool drop = false,
                           bool indent = false) =>
            new Choice
            {
                Label = label, Desc = desc, Indent = indent, Drop = drop, Options = () => options,
>>>>>>> main
                Get = () => Mathf.Clamp(GameSettings.Int(id, fallback), 0, options.Length - 1),
                Set = v => GameSettings.SetInt(id, v), Reset = () => GameSettings.Forget(id),
            };

<<<<<<< HEAD
        static Choice Switch(string id, string label, bool fallback, string desc, bool soon = false, bool indent = false) =>
            Pick(id, label, OffOn, fallback ? 1 : 0, desc, false, soon, indent);

        static Slide Number(string id, string label, float min, float max, float step, float fallback,
                            Func<float, string> show, string desc, bool soon = false, bool indent = false) =>
            new Slide
            {
                Label = label, Desc = desc, Soon = soon, Indent = indent, Min = min, Max = max, Step = step, Show = show,
=======
        // R747: the languages the string table has, each by its own name; one not marked ready says it is still being
        // translated. Picking one rebuilds the window in it (Update sees Loc.Lang move); the page's reset goes back to
        // following Steam's language.
        static Choice LanguageChoice()
        {
            var offered = GameLanguage.Offered();
            var names = offered.ConvertAll(l => l.Code == Loc.Source || Loc.Table.Ready(l.Code) ? l.Native : l.Native + " · " + Loc.T("번역 중")).ToArray();
            return new Choice
            {
                Label = "언어", Drop = true, Options = () => names,
                Desc = "게임 글자의 언어. 고르지 않으면 Steam에서 이 게임에 정한 언어를 따라요(번역이 끝난 언어만). 아직 번역이 없는 글자는 한국어로 보여요.",
                Get = () => Mathf.Max(0, offered.FindIndex(l => l.Code == Loc.Lang)),
                Set = v => { if (v >= 0 && v < offered.Count) GameLanguage.Pick(offered[v].Code); },
                Reset = GameLanguage.Forget,
            };
        }

        static Choice Switch(string id, string label, bool fallback, string desc, bool indent = false) =>
            Pick(id, label, OffOn, fallback ? 1 : 0, desc, false, indent);

        static Slide Number(string id, string label, float min, float max, float step, float fallback,
                            Func<float, string> show, string desc, bool indent = false) =>
            new Slide
            {
                Label = label, Desc = desc, Indent = indent, Min = min, Max = max, Step = step, Show = show,
>>>>>>> main
                Get = () => GameSettings.Float(id, fallback), Set = v => GameSettings.SetFloat(id, v),
                Reset = () => GameSettings.Forget(id),
            };

<<<<<<< HEAD
        static Slide Volume(string id, string label, float fallback, string desc, bool soon = false, bool indent = false) =>
            Number(id, label, 0f, 1f, .05f, fallback, v => Mathf.RoundToInt(v * 100).ToString(), desc, soon, indent);

        static Keys Bind(GameKey key, string label, string desc = "", bool soon = false) =>
            new Keys { Key = key, Label = label, Desc = desc, Soon = soon, Reset = () => GameSettings.ResetKeys(new[] { key }) };

        static string Percent(float v) => Mathf.RoundToInt(v) + "%";

=======
        static Slide Volume(string id, string label, float fallback, string desc, bool indent = false) =>
            Number(id, label, 0f, 1f, .05f, fallback, v => Mathf.RoundToInt(v * 100).ToString(), desc, indent);

        static Keys Bind(GameKey key, string label, string desc = "") =>
            new Keys { Key = key, Label = label, Desc = desc, Reset = () => GameSettings.ResetKeys(new[] { key }) };

        static string Percent(float v) => Mathf.RoundToInt(v) + "%";

        // R792: a line shown only while `when` holds (the streamer and colour-blind lines under their switch).
        static T ShownWhen<T>(T item, Func<bool> when) where T : Item
        {
            item.When = when;
            return item;
        }

>>>>>>> main
        static Item[] VoiceItems(out string note)
        {
            note = VoiceLevel == null ? "Steam에 연결되면 들어가요 · 지금은 저장만" : "Steam 음성 · 파티와 팀";
            return new Item[]
            {
                Switch("vcon", "음성 채팅", true, "끄면 듣지도 말하지도 않아요."),
                Switch("vcparty", "파티 음성 자동 참여", true, "파티에 들어가면 파티원과 바로 이어져요. 로비에서도, 경기 중에도."),
                Switch("vcteam", "팀 음성 자동 참여", true,
<<<<<<< HEAD
                       "경기 방에 들어가면 같은 팀과 이어져요. 파티가 없으면 팀 전체에게, 파티가 있으면 파티에게 말해요(경기 중 P 기보지에서 바꿔요). 상대 팀 목소리는 들리지 않아요."),
=======
                       "경기 방에 들어가면 같은 팀과 이어져요. 파티가 없으면 팀 전체에게, 파티가 있으면 파티에게 말해요(경기 중 Tab을 누르고 있으면 나오는 기보지에서 바꿔요). 상대 팀 목소리는 들리지 않아요."),
>>>>>>> main
            };
        }

        static Item[] TalkItems() => new Item[]
        {
            Pick("vcmode", "마이크 켜기", new[] { "누르고 말하기", "자동으로 켜지기" }, 0,
                 "누르고 말하기는 아래 키를 누르는 동안만, 자동으로 켜지기는 말소리가 기준을 넘을 때 내 목소리가 나가요."),
            new Keys
            {
                Key = GameKey.Talk, Label = "누르고 말하기 키", Desc = "누르는 동안 내 목소리가 나가요.",
                Reset = () => GameSettings.ResetKeys(new[] { GameKey.Talk }), When = () => GameSettings.PushToTalk,
            },
            new Gate
            {
                Label = "켜지는 크기", When = () => !GameSettings.PushToTalk, Reset = () => GameSettings.Forget("vcthresh"),
                Desc = "말해 보면 줄이 차올라요. 동그라미를 끌어 기준을 정하면 그보다 큰 소리만 나가요(키보드 소리를 막아요). 줄이 노랗게 바뀌면 지금 나가는 소리예요.",
            },
            new MicTest
            {
                Label = "마이크 확인",
                Desc = "말해 보면 칸이 차올라요. \"들어 보기\"를 누르면 내 목소리가 나에게만 들려요(다른 사람에게는 안 가요).",
            },
        };

        const string VoicePage = "음성 채팅";

        static List<Tab> Schema()
        {
            var voiceItems = VoiceItems(out string voiceNote);
            string editorNote = Application.isEditor ? "Unity 에디터에서는 안 바뀌고, 빌드한 게임에서만 바뀌어요." : "";
            var res = Screen.currentResolution;
            string screenNote = $"{res.width} × {res.height} · {Mathf.RoundToInt((float)res.refreshRateRatio.value)}Hz";

            var display = new Item[]
            {
                new Choice
                {
                    Label = "화면 모드", Drop = true, Options = () => GameSettings.ModeNames,
                    Desc = "테두리 없는 창은 다른 창으로 빨리 넘어갈 수 있고, 전체 화면은 입력 지연이 조금 더 적어요.", Note = editorNote,
                    Get = () => GameSettings.ScreenModeIndex, Set = GameSettings.SetScreenMode, Reset = () => GameSettings.SetScreenMode(1),
                },
                new Choice
                {
                    Label = "모니터", Drop = true, Desc = "게임을 띄울 모니터.", Note = editorNote,
                    Options = () => GameSettings.Monitors.ToArray(), Get = () => GameSettings.MonitorIndex,
                    Set = GameSettings.SetMonitor, Reset = () => GameSettings.SetMonitor(0),
                },
                new Choice
                {
                    Label = "해상도", Drop = true,
                    Desc = "창 모드와 전체 화면에서 쓰는 크기. 테두리 없는 창은 모니터 크기를 따라가요.", Note = editorNote,
                    Options = () => GameSettings.Sizes.ConvertAll(s => s.x + " × " + s.y).ToArray(),
                    Get = () => Mathf.Max(0, GameSettings.Sizes.IndexOf(GameSettings.CurrentSize)),
                    Set = i => GameSettings.SetSize(GameSettings.Sizes[i]),
                    Reset = () => GameSettings.SetSize(new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height)),
                },
                Number("fov", "시야 범위", 50f, 80f, 1f, 60f, v => Mathf.RoundToInt(v) + "°",
                       "경기 카메라에 보이는 넓이. 넓을수록 주변이 잘 보이지만 멀미가 날 수 있어요."),
                new Choice
                {
                    Label = "프레임 제한", Drop = true, Options = () => GameSettings.FrameNames,
                    Desc = "1초에 그릴 최대 장면 수. 모니터 주사율에 맞추면 부드럽고 전기도 덜 써요. 수직 동기화가 켜져 있으면 주사율을 따라가요.",
                    Get = () => Mathf.Max(0, Array.IndexOf(GameSettings.FrameLimits, GameSettings.FrameLimit)),
                    Set = i => GameSettings.SetFrameLimit(GameSettings.FrameLimits[i]), Reset = () => GameSettings.SetFrameLimit(0),
                },
                new Choice
                {
                    Label = "수직 동기화", Options = () => OffOn, Desc = "화면이 가로로 찢어지는 것을 막아요. 켜면 입력이 조금 늦게 느껴질 수 있어요.",
                    Get = () => GameSettings.VSync ? 1 : 0, Set = v => GameSettings.SetVSync(v == 1), Reset = () => GameSettings.SetVSync(true),
                },
                Number("bright", "밝기", .5f, 1.5f, .05f, 1f, v => v.ToString("0.00"), "전체 밝기. 어두운 곳이 안 보이면 올리세요."),
            };

            string[] levels4 = { "끔", "낮음", "중간", "높음" };
            var quality = new Item[]
            {
                new Choice
                {
                    Label = "전체 품질", Drop = true, Options = () => GameSettings.Presets,
                    Desc = "아래 항목을 한 번에 맞춰요. 아래를 하나라도 바꾸면 \"사용자 지정\"이 돼요. 낮음은 사양 낮은 PC용(Mobile 단계).",
                    Get = () => GameSettings.Preset, Set = GameSettings.SetPreset, Reset = () => GameSettings.SetPreset(2),
                },
                new Choice
                {
                    Label = "그림자", Indent = true, Options = () => levels4, Desc = "말과 장애물의 그림자. 프레임에 가장 크게 영향을 줘요.",
                    Get = () => GameSettings.Shadow, Set = v => GameSettings.SetGraphic("shadow", v), Reset = () => GameSettings.SetPreset(2),
                },
                new Choice
                {
                    Label = "계단 현상 줄이기", Indent = true, Options = () => new[] { "끔", "2x", "4x", "8x" },
                    Desc = "말과 체스판 가장자리의 지글거림을 줄여요(MSAA).",
                    Get = () => GameSettings.Antialias, Set = v => GameSettings.SetGraphic("aa", v), Reset = () => GameSettings.SetPreset(2),
                },
                new Choice
                {
                    Label = "배경 디테일", Indent = true, Options = () => new[] { "낮음", "중간", "높음" },
                    Desc = "멀리 있는 성벽과 장식을 얼마나 자세히 그릴지.",
                    Get = () => GameSettings.Detail, Set = v => GameSettings.SetGraphic("detail", v), Reset = () => GameSettings.SetPreset(2),
                },
<<<<<<< HEAD
                Pick("water", "물 표현", new[] { "낮음", "높음" }, 1, "해자와 물웅덩이의 반사와 물결.", soon: true, indent: true),
                Pick("particle", "효과 양", new[] { "적게", "보통", "많이" }, 1, "폭죽, 불꽃, 먼지 같은 효과의 양.", soon: true, indent: true),
                Switch("bloom", "빛 번짐", true, "금색 장식과 조명 주위가 은은하게 번져요.", soon: true, indent: true),
=======
                Switch("bloom", "빛 번짐", true, "금색 장식과 조명 주위가 은은하게 번져요. 끄면 스킬 번쩍임의 번짐도 함께 꺼져요.", indent: true),
                // R792: on its own, not part of the presets (GameSettings.RenderScale).
                new Slide
                {
                    Label = "렌더 해상도", Min = GameSettings.MinRenderScale, Max = 1f, Step = .05f, Show = v => Mathf.RoundToInt(v * 100) + "%",
                    Desc = "경기 화면(3D)을 화면 크기의 이 비율로 그린 뒤 FSR로 늘려요. 낮추면 프레임이 크게 오르고 조금 흐려져요. 메뉴와 글자는 그대로 또렷해요. 바꾸지 않으면 '낮음'은 80 %, 나머지는 100 %.",
                    Get = () => GameSettings.RenderScale, Set = GameSettings.SetRenderScale, Reset = GameSettings.ResetRenderScale,
                },
>>>>>>> main
            };

            return new List<Tab>
            {
                new Tab { Name = "화면", Pages = new[]
                {
                    new Page { Name = "디스플레이", Sections = new[] { new Section { Title = "디스플레이", Note = screenNote, Items = display } } },
                    new Page { Name = "그래픽 품질", Sections = new[] { new Section { Title = "그래픽 품질", Note = "사양이 낮은 PC는 \"낮음\"부터", Items = quality } } },
                    new Page { Name = "정보 표시", Sections = new[] { new Section { Title = "정보 표시", Note = "경기 화면 구석에 작게", Items = new Item[]
                    {
                        Switch("showfps", "프레임 표시", false, "오른쪽 위에 초당 프레임 수."),
<<<<<<< HEAD
                        Switch("showping", "핑 표시", true, "방장과 주고받는 데 걸리는 시간. 끊김 경고는 끄더라도 그대로 떠요."),
                        Switch("netgraph", "연결 상태 그래프", false, "핑과 끊김을 작은 그래프로.", soon: true),
=======
                        Switch("showping", "핑 표시", true, "물리 계산을 맡은 PC와 주고받는 데 걸리는 시간. 끊김 경고는 끄더라도 그대로 떠요."),
>>>>>>> main
                    } } } },
                } },
                new Tab { Name = "소리", Pages = new[]
                {
                    new Page { Name = "볼륨", Sections = new[]
                    {
                        new Section { Title = "볼륨", Items = new Item[]
                        {
                            Volume("master", "전체 소리", 1f, "모든 소리의 크기."),
<<<<<<< HEAD
                            Volume("music", "배경 음악", .7f, "로비와 경기 음악.", soon: true, indent: true),
                            Volume("sfx", "효과음", .8f, "부딪힘, 점프, 대포 같은 경기 소리.", soon: true, indent: true),
                            Volume("ui", "버튼 소리", .6f, "메뉴 버튼과 알림 소리.", soon: true, indent: true),
=======
                            Volume("music", "배경 음악", .7f, "로비, 매칭 화면(코스 공개 · 소드 파이트 입장), 경기 음악.", indent: true),
                            Volume("sfx", "효과음", .8f, "점프 · 다이빙 · 발소리, 스킬, 장애물과 구간 소리, 매칭 화면 소리, 시작 로고 소리.", indent: true),
                            Volume("ui", "버튼 소리", .6f, "로비 · 설정 창의 버튼 · 탭 · 창 열고 닫는 소리(R738). 매칭 화면 소리는 효과음 크기를 따라요.", indent: true),
>>>>>>> main
                            Volume("vc", "음성 채팅", .8f, "다른 사람 목소리 크기. 모두 같은 크기로 들려요.", indent: true),
                        } },
                        new Section { Title = "기타", Items = new Item[]
                        {
                            Switch("bgmute", "창이 뒤에 있으면 소리 끄기", true, "다른 창을 보고 있을 때 게임 소리를 꺼요."),
<<<<<<< HEAD
                            Switch("readyding", "경기 잡힘 알림음", true, "매칭이 잡히면 다른 창에 있어도 들리게 울려요.", soon: true),
=======
                            Switch("readyding", "경기 잡힘 알림음", true,
                                   "매칭이 잡혀 입장 화면이 열리면, 다른 창을 보고 있어도 6초 동안 그 소리가 들려요(위 항목이 켜져 있어도)."),
>>>>>>> main
                        } },
                    } },
                    new Page { Name = VoicePage, Sections = new[]
                    {
                        new Section { Title = "음성 채팅", Note = voiceNote, Items = voiceItems },
                        new Section { Title = "말하는 방식", Items = TalkItems() },
<<<<<<< HEAD
                        new Section { Title = "크기", Items = new Item[]
                        {
                            Volume("vc", "음성 채팅 볼륨", .8f, "다른 사람 목소리 크기. 가까이 있든 멀리 있든 모두 같은 크기로 들려요."),
=======
                        // R786: the others' voice volume is on the 볼륨 page only (it was on both, one value).
                        new Section { Title = "크기", Items = new Item[]
                        {
>>>>>>> main
                            Number("micgain", "마이크 크기", 0f, 2f, .05f, 1f, v => Mathf.RoundToInt(v * 100).ToString(),
                                   "내 목소리가 다른 사람에게 들리는 크기. 100이 원래 크기예요."),
                        } },
                    } },
                } },
                new Tab { Name = "조작", Pages = new[]
                {
                    new Page { Name = "마우스", Sections = new[] { new Section { Title = "마우스", Items = new Item[]
                    {
<<<<<<< HEAD
                        Number("sens", "마우스 감도", .1f, 3f, .1f, 1f, v => v.ToString("0.0") + "배", "시점이 도는 빠르기."),
=======
                        Number("sens", "마우스 감도", .1f, 3f, .1f, 1f, v => Loc.F("{0}배", v.ToString("0.0")), "시점이 도는 빠르기."),
>>>>>>> main
                        Switch("invert", "상하 반전", false, "마우스를 올리면 아래를 봐요."),
                        Pick("sprintmode", "질주 방식", new[] { "누르고 있기", "한 번 눌러 켜기" }, 0,
                             "한 번 눌러 켜기는 다시 누르거나 멈출 때까지 달려요.", drop: true),
                    } } } },
                    new Page { Name = "키 설정", Sections = new[]
                    {
                        new Section { Title = "이동", Note = "칸을 누르고 바꿀 키를 누르세요 · 겹치면 서로 바뀌어요 · Delete로 비우기", Items = new Item[]
                        {
                            Bind(GameKey.Forward, "앞으로"), Bind(GameKey.Back, "뒤로"), Bind(GameKey.Left, "왼쪽"), Bind(GameKey.Right, "오른쪽"),
                            Bind(GameKey.Jump, "점프"), Bind(GameKey.Sprint, "질주"),
                        } },
                        new Section { Title = "행동", Items = new Item[]
                        {
<<<<<<< HEAD
                            Bind(GameKey.Shove, "밀치기", "앞 상대를 밀어요. 누르고 있으면 갈고리를 휘둘러요."),
                            Bind(GameKey.Grab, "잡기", "누르는 동안 잡아요."),
                            Bind(GameKey.Skill, "스킬", "말마다 다른 주 스킬. (스킬 시험 씬은 아직 따로 F를 써요.)"),
                            Bind(GameKey.Skill2, "보조 스킬", "퀸과 킹의 두 번째 스킬."),
                            Bind(GameKey.Use, "상호작용", "종, 레버, 앙파상(0.4초 누르기)."),
                            Bind(GameKey.Respawn, "구간 처음으로", "현재 구간 입구에서 다시 시작."),
=======
                            // R674: named after what each key does in the two modes now (Queen of the Hill's bells,
                            // levers and second abilities are gone); the skill test scenes keep their own keys.
                            Bind(GameKey.Shove, "다이빙 · 칼 베기", "폰 러쉬: 앞으로 몸을 날려요(갈고리를 꺼냈으면 누르고 있다가 떼서 던져요). 소드 파이트: 칼을 휘둘러요."),
                            Bind(GameKey.Grab, "잡기 · 조준 취소", "폰 러쉬: 누르는 동안 잡아요. 소드 파이트: 스킬 조준을 취소해요."),
                            Bind(GameKey.Use, "기물 스킬", "폰 러쉬: 내 기물의 스킬. 소드 파이트: F 스킬. 화면의 스킬 칸에도 이 키가 나와요."),
                            Bind(GameKey.Skill, "두 번째 스킬", "소드 파이트: E 스킬. 폰 러쉬: 폰일 때 갈고리를 꺼내고 넣어요."),
                            // R786: held while the match says the pawn is stuck (SteamPawnRushLink.Unstuck).
                            Bind(GameKey.Unstuck, "끼었을 때 되돌아가기",
                                 "폰 러쉬: 5초 넘게 이동 키를 눌러도 제자리면 \"끼었나요?\"가 떠요. 그때 2초 누르고 있으면 지금 자리보다 뒤의 체크포인트로 돌아가요. 30초에 한 번, 잡혀 있을 때와 미니게임 방 안에서는 안 돼요."),
>>>>>>> main
                        } },
                        new Section { Title = "기타", Items = new Item[]
                        {
                            Bind(GameKey.Chat, "채팅 열기"),
<<<<<<< HEAD
                            Bind(GameKey.Sheet, "경기 명단 (기보지)", "경기 중에 열고 닫아요. 우리 팀 음성, 말하는 곳, 음소거."),
                            Bind(GameKey.Talk, "누르고 말하기", "음성 채팅: 누르는 동안 내 목소리가 나가요."),
                        } },
                    } },
                    new Page { Name = "컨트롤러", Sections = new[] { new Section { Title = "컨트롤러", Note = "Xbox · PlayStation 패드", Items = new Item[]
                    {
                        Number("padsens", "스틱 감도", .1f, 3f, .1f, 1f, v => v.ToString("0.0") + "배", "오른쪽 스틱으로 시점이 도는 빠르기.", soon: true),
                        Number("dead", "스틱 데드존", 0f, 30f, 1f, 10f, Percent, "스틱이 이만큼 움직이기 전에는 무시해요.", soon: true),
                        Switch("rumble", "진동", true, "부딪히거나 밀려날 때 패드가 떨려요.", soon: true),
                        Pick("padicons", "버튼 그림", new[] { "자동", "Xbox", "PlayStation" }, 0, "화면에 나오는 버튼 모양.", drop: true, soon: true),
                    } } } },
=======
                            Bind(GameKey.Sheet, "경기 명단 (기보지)", "경기 중 누르고 있는 동안만 열려요. 우리 팀 음성, 말하는 곳, 음소거."),
                            Bind(GameKey.Talk, "누르고 말하기", "음성 채팅: 누르는 동안 내 목소리가 나가요."),
                        } },
                        new Section { Title = "튜토리얼", Items = new Item[]
                        {
                            ShownWhen(new Act
                            {
                                Label = "튜토리얼 다시 하기", Button = "다시 하기",
                                Desc = "처음에 한 조작 튜토리얼을 다시 해요. 로비에서, 혼자일 때만 할 수 있어요. 도중에 Esc 메뉴에서 언제든 로비로 돌아올 수 있어요.",
                                Refused = "지금은 할 수 없어요. 로비에서, 파티에 혼자 있고 매칭 중이 아닐 때 눌러 주세요.",
                                Run = () => TutorialReplay != null && TutorialReplay(),
                            }, () => TutorialReplay != null),
                        } },
                    } },
>>>>>>> main
                } },
                new Tab { Name = "게임플레이", Pages = new[]
                {
                    new Page { Name = "카메라", Sections = new[] { new Section { Title = "카메라", Items = new Item[]
                    {
                        Number("camdist", "카메라 거리", 2f, 8f, .2f, 3.6f, v => v.ToString("0.0") + "m",
<<<<<<< HEAD
                               "경기를 시작할 때 말과 카메라 사이 거리. 경기 중에는 휠로 바꿔요."),
                        Switch("sprintfov", "질주할 때 시야 넓어짐", true, "달릴 때 화면이 살짝 넓어져 빨라 보여요."),
                        Number("shake", "카메라 흔들림", 0f, 100f, 10f, 100f, Percent, "부딪힘, 스킬, 결과 화면의 흔들림 세기."),
=======
                               "경기를 시작할 때 말과 카메라 사이 거리. 경기 중에는 휠로 바꿔요. 한 번도 안 바꿨으면 폰 러쉬는 원래 거리(6 m)로 시작해요."),
                        Switch("sprintfov", "질주할 때 시야 넓어짐", true, "질주하는 동안 화면이 살짝 넓어져 빨라 보여요. 폰 러쉬와 소드 파이트 모두."),
                        Number("shake", "카메라 흔들림", 0f, 100f, 10f, 100f, Percent, "부딪힘, 스킬, 매칭 · 결과 화면의 흔들림 세기."),
>>>>>>> main
                    } } } },
                    new Page { Name = "화면 표시", Sections = new[]
                    {
                        new Section { Title = "이름과 표시", Items = new Item[]
                        {
<<<<<<< HEAD
                            Pick("names", "팀원 이름", new[] { "항상", "가까울 때만", "끔" }, 0, "팀원 머리 위 이름.", drop: true, soon: true),
                            Pick("enemy", "상대 이름", new[] { "항상", "가까울 때만", "끔" }, 1, "상대 머리 위 이름.", drop: true, soon: true),
                            Switch("myname", "내 이름", false, "내 머리 위에도 이름 표시.", soon: true),
                            Switch("hints", "조작 도움말", true, "처음 보는 장애물 옆에 짧은 설명.", soon: true),
                            Number("hud", "HUD 크기", 80f, 130f, 5f, 100f, Percent, "점수, 시간, 스태미나 같은 경기 화면 크기.", soon: true),
                        } },
                        new Section { Title = "일반", Items = new Item[]
                        {
                            Pick("lang", "언어", new[] { "한국어" }, 0, "다른 언어는 준비 중이에요.", drop: true),
                            Switch("skipresult", "결과 화면 건너뛰기", false, "켜면 결과 연출을 클릭으로 건너뛸 수 있어요.", soon: true),
=======
                            Pick("names", "팀원 이름", new[] { "항상", "가까울 때만", "끔" }, 0,
                                 "팀원 머리 위 이름표. 가까울 때만: 15 m까지 또렷하고 22 m에서 사라져요. 벽에 가리면 보이지 않아요.", drop: true),
                            Pick("enemy", "상대 이름", new[] { "항상", "가까울 때만", "끔" }, 1,
                                 "상대 머리 위 이름표. 가까울 때만: 15 m까지 또렷하고 22 m에서 사라져요.", drop: true),
                            Switch("myname", "내 이름", false, "내 머리 위에도 이름표를 띄워요."),
                        } },
                        new Section { Title = "일반", Items = new Item[]
                        {
                            LanguageChoice(),
>>>>>>> main
                        } },
                    } },
                } },
                new Tab { Name = "소셜", Pages = new[]
                {
                    new Page { Name = "채팅", Sections = new[] { new Section { Title = "채팅", Items = new Item[]
                    {
                        Switch("chat", "채팅", true, "끄면 채팅이 숨고 열리지 않아요."),
                        Switch("filter", "욕설 가리기", true, "흔한 욕을 ** 로 가려요. 내 화면에서만."),
                        Pick("chatsize", "글자 크기", new[] { "작게", "보통", "크게" }, 1, "채팅 글자 크기.", drop: true),
<<<<<<< HEAD
                        Number("chatalpha", "채팅 배경 진하기", 0f, 100f, 10f, 60f, Percent, "경기 중 채팅 뒤 배경.", soon: true),
                        Pick("chatfrom", "채팅 받기", new[] { "모두", "파티와 팀만", "파티만" }, 0, "전체 채널을 끄고 싶을 때.", drop: true, soon: true),
                    } } } },
                    new Page { Name = "초대와 개인정보", Sections = new[]
                    {
                        new Section { Title = "초대", Items = new Item[]
                        {
                            Pick("invites", "파티 초대 받기", new[] { "모두", "Steam 친구만", "받지 않기" }, 1, "누가 나를 파티에 부를 수 있는지.", drop: true, soon: true),
                            Switch("invitesound", "초대 알림음", true, "초대가 오면 소리로 알려요.", soon: true),
                        } },
                        new Section { Title = "방송할 때", Items = new Item[]
                        {
                            Switch("streamer", "스트리머 모드", false, "켜면 아래 둘이 함께 켜져요.", soon: true),
                            Switch("hidename", "다른 사람 Steam 이름 가리기", false, "\"플레이어 3\"처럼 보여요.", soon: true, indent: true),
                            Switch("hidecode", "방 번호·파티 코드 가리기", false, "화면에 ●●●●로 보이고, 복사 버튼은 그대로 돼요.", soon: true, indent: true),
                        } },
                    } },
=======
                        Number("chatalpha", "채팅 배경 진하기", 0f, 100f, 10f, 0f, Percent,
                               "경기 중 채팅 뒤에 까만 바탕을 깔아 글자를 읽기 쉽게 해요. 0이면 지금처럼 바탕 없이 글자만."),
                        Pick("chatfrom", "채팅 받기", new[] { "모두", "파티와 팀만", "파티만" }, 0,
                             "다른 사람이 보낸 줄 중 어느 채널을 보여 줄지(전체 채널을 끄고 싶을 때). 내가 보낸 줄과 알림은 늘 보이고, 보내기는 그대로 돼요.", drop: true),
                    } } } },
                    new Page { Name = "초대", Sections = new[]
                    {
                        new Section { Title = "초대", Items = new Item[]
                        {
                            Pick("invites", "파티 초대 받기", new[] { "모두", "Steam 친구만", "받지 않기" }, 1,
                                 "누가 보낸 파티 초대를 게임 안(로비 수락 칸 · 채팅 알림)에 띄울지. Steam 자체 알림은 이 설정과 상관없이 와요.", drop: true),
                        } },
                    } },
                    // R792: what this PC's screens keep off a stream (Core StreamerMode).
                    new Page { Name = "방송", Sections = new[] { new Section { Title = "방송", Items = new Item[]
                    {
                        Switch("streamer", "스트리머 모드", false,
                               "방송할 때 켜요. 아래에서 고른 것을 내 화면에서만 가려요. 다른 사람 화면은 그대로예요."),
                        ShownWhen(Switch("hidename", "다른 사람 이름 가리기", true,
                               "다른 사람 이름이 \"플레이어 3\"처럼 보이고 Steam 프로필 사진도 가려요: 로비 · 친구 목록 · 방 · 경기 이름표 · 순위 · 결과 · 채팅 · 전적 · 순위표. 내 이름은 그대로. 켜 둔 동안 끝난 경기는 전적에도 그렇게 남아요.",
                               indent: true), () => GameSettings.Streamer),
                        ShownWhen(Switch("hidecode", "방 번호 · 파티 코드 가리기", true,
                               "화면에 ●●●●로 보이고, 복사 버튼은 진짜 번호를 그대로 복사해요.", indent: true), () => GameSettings.Streamer),
                    } } } },
>>>>>>> main
                } },
                new Tab { Name = "접근성", Pages = new[]
                {
                    new Page { Name = "보기 편하게", Sections = new[]
                    {
<<<<<<< HEAD
                        new Section { Title = "색과 크기", Items = new Item[]
                        {
                            Pick("cb", "색약 모드", new[] { "끔", "적색약", "녹색약", "청색약" }, 0, "백팀·흑팀과 경고 색을 구분하기 쉬운 색으로 바꿔요.", drop: true, soon: true),
                            Number("cbs", "색 보정 세기", 0f, 100f, 10f, 100f, Percent, "색약 모드의 세기.", soon: true, indent: true),
                            Number("uiscale", "메뉴 크기", .9f, 1.15f, .05f, 1f, v => Mathf.RoundToInt(v * 100) + "%",
                                   "인트로, 로비, 채팅 같은 메뉴 화면의 크기. 이 설정 화면은 그대로예요."),
                            Switch("outline", "팀 테두리", false, "말에 팀 색 테두리를 둘러요.", soon: true),
                        } },
                        new Section { Title = "움직임과 번쩍임", Items = new Item[]
                        {
                            Switch("reduceshake", "화면 흔들림 줄이기", false, "카메라 흔들림과 질주 시야 넓어짐을 한 번에 꺼요."),
                            Switch("reduceflash", "번쩍임 줄이기", false, "버튼을 누를 때의 불꽃과 하얀 번쩍임을 약하게 해요."),
                            Switch("subtitles", "소리 알림 글자", false, "대포, 종, 경고음 같은 소리가 날 때 화면에 짧게 글자로 알려요.", soon: true),
=======
                        new Section { Title = "보기 편하게", Items = new Item[]
                        {
                            // R792: GameLook's channel mixer volume, Core ColourAid's correction.
                            Pick("cb", "색약 모드", new[] { "끔", "적색약", "녹색약", "청색약" }, 0,
                                 "경기 · 로비 화면의 색을 고쳐, 구분하기 어려운 색(적색약 · 녹색약: 빨강과 초록, 청색약: 파랑과 노랑)이 갈라져 보이게 해요. 상대 팀 스킬의 빨간색과 경고 색이 잘 보여요. 메뉴와 글자는 그대로예요.",
                                 drop: true),
                            ShownWhen(Number("cbs", "색 보정 세기", 0f, 100f, 10f, 100f, Percent, "색약 모드의 세기.", indent: true),
                                      () => GameSettings.ColourAidKind != 0),
                            Number("uiscale", "메뉴 크기", .9f, 1.15f, .05f, 1f, v => Mathf.RoundToInt(v * 100) + "%",
                                   "인트로, 로비, 채팅 같은 메뉴 화면의 크기. 이 설정 화면은 그대로예요."),
                            Switch("reduceshake", "화면 흔들림 줄이기", false, "카메라 흔들림, 매칭 화면의 흔들림, 질주 시야 넓어짐을 한 번에 꺼요."),
                            Switch("reduceflash", "번쩍임 줄이기", false,
                                   "스킬과 칼이 부딪힐 때의 번쩍임, 미니게임의 빛, 매칭 · 결과 화면의 번쩍임, 버튼을 누를 때의 불꽃을 약하게 해요."),
>>>>>>> main
                        } },
                    } },
                } },
            };
        }

        // ---------- building ----------

<<<<<<< HEAD
        void Build()
        {
=======
        // R747: the language the window was built in; when Loc.Lang moves (picked here, or Steam's arriving) Update
        // builds it again.
        string builtIn;

        void Build()
        {
            builtIn = Loc.Lang;
>>>>>>> main
            tabs = Schema();
            root = RuntimePanels.Create(gameObject, Resources.Load<VisualTreeAsset>("SettingsHud"),
                                        Resources.Load<ThemeStyleSheet>("NetworkTheme"), null,
                                        new Vector2Int(1280, 720), out ownedPanel);
            if (root == null) return;
            if (ownedPanel != null) { ownedPanel.sortingOrder = SortingOrder; ownedPanel.scale = 1f; }

            var bg = root.Q<VisualElement>("s2-bg");
            if (bg != null)
            {
                // Drawn on a worker thread since the game started; if it is not
                // done yet the plain dark ground shows until it is.
                IVisualElementScheduledItem wait = null;
                bool Show()
                {
                    var picture = SettingsBackdrop.TryGet();
                    if (picture == null) return false;
                    bg.style.backgroundImage = new StyleBackground(picture);
                    wait?.Pause();
                    return true;
                }
                if (!Show()) wait = bg.schedule.Execute(() => Show()).Every(100);
            }
            tabsBox = root.Q<VisualElement>("s2-tabs");
            subsBox = root.Q<VisualElement>("s2-subs");
            view = root.Q<VisualElement>("s2-view");
            content = root.Q<VisualElement>("s2-content");
            bar = root.Q<VisualElement>("s2-bar");
            thumb = root.Q<VisualElement>("s2-thumb");
            layer = root.Q<VisualElement>("s2-layer");
            descTitle = root.Q<Label>("s2-desc-title");
            descText = root.Q<Label>("s2-desc-text");
            descNote = root.Q<Label>("s2-desc-note");
            resetText = root.Q<Label>("s2-reset-text");

            string name = null;
            try { name = Identity?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            var nameLabel = root.Q<Label>("s2-name");
            var steam = root.Q<Label>("s2-steam");
            var mark = root.Q<Label>(className: "s2-avatar-mark");
<<<<<<< HEAD
            if (nameLabel != null) nameLabel.text = string.IsNullOrEmpty(name) ? "플레이어" : name;
            if (mark != null) mark.text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
            if (steam != null)
            {
                steam.text = name != null ? "STEAM 연결됨" : "STEAM 오프라인";
=======
            if (nameLabel != null) nameLabel.text = string.IsNullOrEmpty(name) ? Loc.T("플레이어") : name;
            if (mark != null) mark.text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
            if (steam != null)
            {
                steam.text = name != null ? Loc.T("STEAM 연결됨") : Loc.T("STEAM 오프라인");
>>>>>>> main
                steam.EnableInClassList("s2-steam-off", name == null);
            }

            for (int i = 0; i < tabs.Count; i++)
            {
                int index = i;
                var tab = new Button { focusable = false };
                tab.AddToClassList("s2-tab");
<<<<<<< HEAD
                var text = new Label(tabs[i].Name) { pickingMode = PickingMode.Ignore };
=======
                var text = new Label(Loc.T(tabs[i].Name)) { pickingMode = PickingMode.Ignore };
>>>>>>> main
                text.AddToClassList("disp");
                text.AddToClassList("s2-tab-text");
                tab.Add(text);
                // 10-30 design A: the chosen tab is underlined in gold (USS), no longer on a glass plate (10-27)
                tab.clicked += () => { if (tabIndex != index) { tabIndex = index; pageIndex = 0; ShowTab(); } };
                ChunkyButtons.Springy(tab);
                tabsBox?.Add(tab);
            }

            Wire(root.Q<Button>("s2-back"), Back);
            Wire(root.Q<Button>("s2-reset"), ResetPage);
<<<<<<< HEAD
=======
            Wire(root.Q<Button>("s2-quit"), AskQuit);
            // R738: the window's sounds. 뒤로 and 게임 나가기 sound as the window closes or the question opens.
            MenuSound.Wire(root, b =>
                b.ClassListContains("s2-tab") || b.ClassListContains("s2-sub") ? MenuSound.Kind.Tab
                : b.ClassListContains("s2-switch") || b.ClassListContains("s2-ar") || b.ClassListContains("s2-opt") || b.ClassListContains("s2-dd") ? MenuSound.Kind.Toggle
                : b.name == "s2-back" || b.name == "s2-quit" ? MenuSound.Kind.None
                : (MenuSound.Kind?)null);
>>>>>>> main
            view?.RegisterCallback<WheelEvent>(e => { ScrollTo(scroll + Mathf.Sign(e.delta.y) * ScrollStep); e.StopPropagation(); });
            view?.RegisterCallback<GeometryChangedEvent>(_ => ScrollTo(scroll));
            content?.RegisterCallback<GeometryChangedEvent>(_ => ScrollTo(scroll));
            DragThumb();
            ShowTab();
        }

        static void Wire(Button button, Action action)
        {
            if (button == null) return;
            button.focusable = false;
            button.clicked += action;
            ChunkyButtons.Springy(button);
        }

        void ShowTab()
        {
            CloseMenu();
            waitingKey = null;
            StopMic();
            if (tabsBox != null)
            {
                int i = 0;
                foreach (var tab in tabsBox.Children())
                    tab.EnableInClassList("s2-tab-on", i++ == tabIndex);
            }
            if (subsBox == null) return;
            subsBox.Clear();
            var pages = tabs[tabIndex].Pages;
            pageIndex = Mathf.Clamp(pageIndex, 0, pages.Length - 1);
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
<<<<<<< HEAD
                var sub = new Button { text = pages[i].Name, focusable = false };
=======
                var sub = new Button { text = Loc.T(pages[i].Name), focusable = false };
>>>>>>> main
                sub.AddToClassList("s2-sub");
                sub.EnableInClassList("s2-sub-on", i == pageIndex);
                sub.clicked += () => { if (pageIndex != index) { pageIndex = index; ShowTab(); } };
                ChunkyButtons.Springy(sub);
                subsBox.Add(sub);
            }
            ShowPage();
        }

        void ShowPage()
        {
            if (content == null) return;
            content.Clear();
            refreshers.Clear();
            var page = tabs[tabIndex].Pages[pageIndex];
<<<<<<< HEAD
            if (resetText != null) resetText.text = page.Name + " 기본값 복원";
            Describe(page.Name, "줄 위에 마우스를 올리면 여기에 설명이 나와요.", false, null);
=======
            // R747: every name, title and description below goes through Loc.T as it is drawn, so the whole window
            // follows the string table without each line in Schema being wrapped (the Korean stays the key).
            if (resetText != null) resetText.text = Loc.F("{0} 기본값 복원", Loc.T(page.Name));
            Describe(Loc.T(page.Name), Loc.T("줄 위에 마우스를 올리면 여기에 설명이 나와요."), null);
>>>>>>> main
            // The voice page keeps the microphone running for its meters: Steam's when the game is
            // online, else Unity's (no one to talk to then, but the meter still shows the microphone).
            VoicePageOpen = page.Name == VoicePage;
            VoiceEcho = false;
            if (VoicePageOpen && VoiceLevel == null) StartMic();
            foreach (var section in page.Sections)
            {
                var head = Add(content, "s2-section");
<<<<<<< HEAD
                Add(head, "disp s2-section-title", section.Title);
                if (!string.IsNullOrEmpty(section.Note)) Add(head, "s2-section-note", section.Note);
=======
                Add(head, "disp s2-section-title", Loc.T(section.Title));
                if (!string.IsNullOrEmpty(section.Note)) Add(head, "s2-section-note", Loc.T(section.Note));
>>>>>>> main
                var group = Add(content, "s2-group");
                foreach (var item in section.Items) Line(group, item);
            }
            RuntimePanels.ApplyDisplay(content);
            ChunkyButtons.Attach(content);
            scroll = 0;
            ScrollTo(0);
            Refresh();
        }

        void Refresh()
        {
            foreach (var refresh in refreshers) refresh();
        }

<<<<<<< HEAD
        void Describe(string title, string text, bool soon, string note)
=======
        void Describe(string title, string text, string note)
>>>>>>> main
        {
            if (descTitle != null) descTitle.text = title;
            if (descText != null) descText.text = text;
            if (descNote == null) return;
<<<<<<< HEAD
            if (soon) note = string.IsNullOrEmpty(note) ? "[준비 중] " + Soon : "[준비 중] " + Soon + "\n" + note;
=======
>>>>>>> main
            descNote.text = note ?? "";
            descNote.style.display = string.IsNullOrEmpty(note) ? DisplayStyle.None : DisplayStyle.Flex;
        }

<<<<<<< HEAD
        // One line: the name (with "준비 중" when nothing reads it yet), then the value.
=======
        // One line: the name, then the value.
>>>>>>> main
        void Line(VisualElement parent, Item item)
        {
            var row = Add(parent, "s2-row");
            row.pickingMode = PickingMode.Position;
            var lab = Add(row, "s2-lab");
            if (item.Indent) lab.style.paddingLeft = 26;
<<<<<<< HEAD
            Add(lab, "s2-lab-text", item.Label);
            if (item.Soon) Add(lab, "s2-soon", "준비 중");
            var val = Add(row, "s2-val");
            row.RegisterCallback<PointerEnterEvent>(_ => Describe(item.Label, string.IsNullOrEmpty(item.Desc) ? "설명이 필요 없는 항목이에요." : item.Desc, item.Soon, item.Note));
=======
            Add(lab, "s2-lab-text", Loc.T(item.Label));
            var val = Add(row, "s2-val");
            row.RegisterCallback<PointerEnterEvent>(_ => Describe(Loc.T(item.Label), Loc.T(string.IsNullOrEmpty(item.Desc) ? "설명이 필요 없는 항목이에요." : item.Desc),
                                                                 string.IsNullOrEmpty(item.Note) ? item.Note : Loc.T(item.Note)));
>>>>>>> main

            switch (item)
            {
                case Choice c when c.Drop: DropLine(val, c); break;
                case Choice c when ReferenceEquals(c.Options(), OffOn): ToggleLine(val, c); break;
                case Choice c: StepLine(val, c); break;
                case Slide s: SlideLine(val, s); break;
                case Keys k: KeysLine(val, k); break;
<<<<<<< HEAD
                case MicTest _: MicLine(val); break;
                case Gate _: GateLine(val); break;
            }
            if (item.When != null)
                refreshers.Add(() => row.style.display = item.When() ? DisplayStyle.Flex : DisplayStyle.None);
        }

        // ---------- the voice page (R131) ----------

        // The voice-activated threshold as the usual slider: the knob is the threshold, and the rail fills
        // with the live microphone level, dim below the knob and gold once it passes (that voice goes out).
        void GateLine(VisualElement val)
        {
            val.AddToClassList("s2-slide");
            var number = Add(val, "s2-num", "");
            var track = Add(val, "s2-track");
            track.pickingMode = PickingMode.Position;
            var rail = Add(track, "s2-rail");
            var level = Add(rail, "s2-fill s2-level");
            var knob = Add(rail, "s2-knob");
            void Show()
            {
                float threshold = GameSettings.VoiceThreshold;
                knob.style.left = new Length(threshold * 100f, LengthUnit.Percent);
                number.text = Mathf.RoundToInt(threshold * 100f).ToString();
            }
            void At(Vector2 local)
            {
                float width = track.layout.width;
                if (width <= 0) return;
                GameSettings.SetFloat("vcthresh", Mathf.Round(Mathf.Clamp01(local.x / width) * 20f) / 20f);
                Show();
            }
            Drag(track, At);
            refreshers.Add(Show);
            rail.schedule.Execute(() =>
            {
                float now = Mathf.Clamp01(Level);
                level.style.width = new Length(now * 100f, LengthUnit.Percent);
                level.EnableInClassList("s2-level-go", now >= GameSettings.VoiceThreshold);
            }).Every(50);
        }

        static void Drag(VisualElement track, Action<Vector2> at)
        {
            track.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                track.CapturePointer(e.pointerId);
                at(e.localPosition);
            });
            track.RegisterCallback<PointerMoveEvent>(e => { if (track.HasPointerCapture(e.pointerId)) at(e.localPosition); });
            track.RegisterCallback<PointerUpEvent>(e => { if (track.HasPointerCapture(e.pointerId)) track.ReleasePointer(e.pointerId); });
        }

        // The microphone level the meters show: Steam's voice when online, else Unity's microphone.
        float Level
        {
            get
            {
                if (VoiceLevel == null) return micLevel;
                try { return VoiceLevel(); }
                catch (Exception e) { Debug.LogException(e); VoiceLevel = null; return 0f; }
            }
        }

        void StepLine(VisualElement val, Choice c)
        {
            var prev = Arrow(val, "‹");
            var text = Add(val, "s2-vt", "");
            var next = Arrow(val, "›");
            void Step(int by)
            {
                int n = c.Options().Length;
                if (n <= 1) return;
                c.Set((c.Get() + by + n) % n);
                Changed();
            }
            prev.clicked += () => Step(-1);
            next.clicked += () => Step(1);
            refreshers.Add(() =>
            {
                var options = c.Options();
                text.text = options.Length > 0 ? options[Mathf.Clamp(c.Get(), 0, options.Length - 1)] : "";
                prev.SetEnabled(options.Length > 1);
                next.SetEnabled(options.Length > 1);
            });
        }

        // 끔 / 켬 (10-30 design A): the word, then a switch that slides gold when on.
        void ToggleLine(VisualElement val, Choice c)
        {
            val.AddToClassList("s2-val-toggle");
            var text = Add(val, "s2-toggle-text", "");
            var button = new Button { focusable = false };
            button.AddToClassList("s2-switch");
            Add(button, "s2-switch-knob");
            val.Add(button);
            button.clicked += () => { c.Set(c.Get() == 1 ? 0 : 1); Changed(); };
            ChunkyButtons.Springy(button);
            refreshers.Add(() =>
            {
                bool on = c.Get() == 1;
                text.text = OffOn[on ? 1 : 0];
                button.EnableInClassList("s2-switch-on", on);
                val.EnableInClassList("s2-on", on);
            });
        }

        void DropLine(VisualElement val, Choice c)
        {
            var button = new Button { focusable = false };
            button.AddToClassList("s2-dd");
            var text = Add(button, "s2-dd-text", "");
            Add(button, "s2-dd-mark", "▼");
            val.Add(button);
            button.clicked += () => { if (openMenu != null) CloseMenu(); else OpenMenu(val, c); };
            refreshers.Add(() =>
            {
                var options = c.Options();
                text.text = options.Length > 0 ? options[Mathf.Clamp(c.Get(), 0, options.Length - 1)] : "";
            });
        }

        // The list opens under the line (above it when it would run off the bottom),
        // over a click catcher that closes it.
        void OpenMenu(VisualElement anchor, Choice c)
        {
            CloseMenu();
            if (layer == null) return;
            var catcher = Add(layer, "s2-catch");
            catcher.pickingMode = PickingMode.Position;
            catcher.RegisterCallback<PointerDownEvent>(e => { CloseMenu(); e.StopPropagation(); });
            var menu = Add(layer, "s2-menu");
            menu.pickingMode = PickingMode.Position;
            var options = c.Options();
            int chosen = c.Get();
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var option = new Button { text = options[i], focusable = false };
                option.AddToClassList("s2-opt");
                option.EnableInClassList("s2-opt-on", i == chosen);
                option.clicked += () => { CloseMenu(); if (c.Get() != index) c.Set(index); Changed(); };
                ChunkyButtons.Springy(option);
                menu.Add(option);
            }
            var box = anchor.worldBound;
            var topLeft = layer.WorldToLocal(new Vector2(box.xMin, box.yMax));
            float height = options.Length * 32f + 10f;
            float limit = layer.layout.height - 50f;
            menu.style.left = topLeft.x;
            menu.style.width = box.width;
            menu.style.top = topLeft.y + height > limit ? Mathf.Max(80f, topLeft.y - box.height - height) : topLeft.y;
            openMenu = layer;
        }

        void CloseMenu()
        {
            layer?.Clear();
            openMenu = null;
        }

        void SlideLine(VisualElement val, Slide s)
        {
            // the value right of the rail (s2-slide reverses the row)
            val.AddToClassList("s2-slide");
            var number = Add(val, "s2-num", "");
            var track = Add(val, "s2-track");
            track.pickingMode = PickingMode.Position;
            var rail = Add(track, "s2-rail");
            var fill = Add(rail, "s2-fill");
            var knob = Add(rail, "s2-knob");
            float Snap(float v) => Mathf.Clamp(Mathf.Round((v - s.Min) / s.Step) * s.Step + s.Min, s.Min, s.Max);
            void Show()
            {
                float v = s.Get();
                float t = Mathf.InverseLerp(s.Min, s.Max, v) * 100f;
                fill.style.width = new Length(t, LengthUnit.Percent);
                knob.style.left = new Length(t, LengthUnit.Percent);
                number.text = s.Show(v);
            }
            void At(Vector2 local)
            {
                float width = track.layout.width;
                if (width <= 0) return;
                float v = Snap(Mathf.Lerp(s.Min, s.Max, Mathf.Clamp01(local.x / width)));
                if (Mathf.Abs(v - s.Get()) > 1e-4f) s.Set(v);
                Show();
            }
            track.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                track.CapturePointer(e.pointerId);
                At(e.localPosition);
            });
            track.RegisterCallback<PointerMoveEvent>(e => { if (track.HasPointerCapture(e.pointerId)) At(e.localPosition); });
            track.RegisterCallback<PointerUpEvent>(e => { if (track.HasPointerCapture(e.pointerId)) track.ReleasePointer(e.pointerId); });
            refreshers.Add(Show);
        }

        void KeysLine(VisualElement val, Keys k)
        {
            var box = Add(val, "s2-keys");
            for (int slot = 0; slot < 2; slot++)
            {
                int s = slot;
                var button = new Button { focusable = false };
                button.AddToClassList("chunky");
                button.AddToClassList("ch-ivory");
                button.AddToClassList("ch-xs");
                button.AddToClassList("s2-key");
                button.clicked += () =>
                {
                    bool same = waitingKey == k.Key && waitingSlot == s;
                    waitingKey = same ? (GameKey?)null : k.Key;
                    waitingSlot = s;
                    waitingFrame = Time.frameCount;
                    Refresh();
                };
                box.Add(button);
                refreshers.Add(() =>
                {
                    bool asking = waitingKey == k.Key && waitingSlot == s;
                    // Gold while it waits for a key; ivory otherwise.
                    button.EnableInClassList("ch-ivory", !asking);
                    SetText(button, asking ? "키를 누르세요…" : GameSettings.KeyName(GameSettings.Key(k.Key, s)));
                    button.MarkDirtyRepaint();
                });
=======
                case Act a: ActLine(val, a); break;
                case MicTest _: MicLine(val); break;
                case Gate _: GateLine(val); break;
>>>>>>> main
            }
            if (item.When != null)
                refreshers.Add(() => row.style.display = item.When() ? DisplayStyle.Flex : DisplayStyle.None);
        }

<<<<<<< HEAD
        // The microphone check (R131): the level meter, and "들어 보기" (my own voice played back to me only)
        // as a gold word like the ‹ › arrows. A microphone problem replaces the meter with its note.
        void MicLine(VisualElement val)
        {
            var meter = Add(val, "s2-meter");
            var cells = new VisualElement[16];
            for (int i = 0; i < cells.Length; i++) cells[i] = Add(meter, "s2-meter-cell");
            var note = Add(val, "s2-mic-note", "");
            var listen = Arrow(val, "들어 보기");
            listen.AddToClassList("s2-test");
            listen.clicked += () => { if (VoiceLevel != null) { VoiceEcho = !VoiceEcho; Refresh(); } };
            refreshers.Add(() =>
            {
                bool steam = VoiceLevel != null;
                string problem = "";
                try { problem = VoiceProblem?.Invoke() ?? ""; } catch (Exception e) { Debug.LogException(e); }
                if (problem == "" && !steam && Microphone.devices.Length == 0) problem = "마이크가 없어요";
                note.text = problem;
                note.style.display = problem != "" ? DisplayStyle.Flex : DisplayStyle.None;
                meter.style.display = problem == "" ? DisplayStyle.Flex : DisplayStyle.None;
                listen.SetEnabled(steam);
                SetText(listen, !steam ? "Steam 필요" : VoiceEcho ? "그만 듣기" : "들어 보기");
            });
            meter.schedule.Execute(() =>
            {
                int lit = Mathf.RoundToInt(Mathf.Clamp01(Level) * cells.Length);
                for (int i = 0; i < cells.Length; i++)
                {
                    cells[i].EnableInClassList("s2-meter-on", i < lit && i < 12);
                    cells[i].EnableInClassList("s2-meter-hot", i < lit && i >= 12);
                }
            }).Every(50);
        }

        void StartMic()
        {
            if (Microphone.devices.Length == 0) return;
            micDevice = Microphone.devices[0];
            micClip = Microphone.Start(micDevice, true, 1, 16000);
        }

        void StopMic()
        {
            if (micClip == null) return;
            Microphone.End(micDevice);
            Destroy(micClip);
            micClip = null;
            micLevel = 0;
        }

        readonly float[] micSamples = new float[512];

        void ReadMic()
        {
            if (micClip == null) return;
            int at = Microphone.GetPosition(micDevice) - micSamples.Length;
            if (at < 0) return;
            micClip.GetData(micSamples, at);
            float sum = 0;
            foreach (var v in micSamples) sum += v * v;
            float rms = Mathf.Sqrt(sum / micSamples.Length);
            micLevel = Mathf.Lerp(micLevel, ChessFight.Network.VoiceLevel.FromRms(rms), .5f);
        }

        Button Arrow(VisualElement parent, string text)
        {
            var button = new Button { text = text, focusable = false };
            button.AddToClassList("s2-ar");
            ChunkyButtons.Springy(button);
            parent.Add(button);
            return button;
        }

        void Changed() => Refresh();

        // ---------- scrolling ----------

        void ScrollTo(float y)
        {
            if (view == null || content == null) return;
            float max = Mathf.Max(0, content.layout.height - view.layout.height);
            scroll = Mathf.Clamp(y, 0, max);
            content.style.top = -scroll;
            if (bar == null || thumb == null) return;
            bar.style.display = max > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            float barHeight = bar.layout.height;
            float size = Mathf.Max(30f, barHeight * view.layout.height / Mathf.Max(1, content.layout.height));
            thumb.style.height = size;
            thumb.style.top = max > 0 ? (barHeight - size) * scroll / max : 0;
        }

        void DragThumb()
        {
            if (thumb == null || bar == null) return;
            float grabY = 0, grabScroll = 0;
            thumb.RegisterCallback<PointerDownEvent>(e =>
            {
                thumb.CapturePointer(e.pointerId);
                grabY = e.position.y; grabScroll = scroll;
                e.StopPropagation();
            });
            thumb.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!thumb.HasPointerCapture(e.pointerId)) return;
                float max = Mathf.Max(0, content.layout.height - view.layout.height);
                float travel = Mathf.Max(1, bar.layout.height - thumb.layout.height);
                ScrollTo(grabScroll + (e.position.y - grabY) / travel * max);
            });
            thumb.RegisterCallback<PointerUpEvent>(e => { if (thumb.HasPointerCapture(e.pointerId)) thumb.ReleasePointer(e.pointerId); });
            bar.RegisterCallback<PointerDownEvent>(e =>
            {
                float max = Mathf.Max(0, content.layout.height - view.layout.height);
                ScrollTo(e.localPosition.y / Mathf.Max(1, bar.layout.height) * max);
            });
        }

        // ---------- keys, reset ----------

        void Update()
        {
            ReadMic();
            if (waitingKey != null)
            {
                foreach (var key in Capturable())
                {
                    if (!LegacyKeys.Down(key)) continue;
                    // The click that started the wait is not the answer, nor a click
                    // on another button (that button handles it).
                    if (key >= KeyCode.Mouse0 && (Time.frameCount <= waitingFrame || OverButton())) continue;
                    GameSettings.SetKey(waitingKey.Value, waitingSlot, key == KeyCode.Delete ? KeyCode.None : key);
                    waitingKey = null;
                    Refresh();
                    return;
                }
                return;
            }
            if (openMenu == null && LegacyKeys.Down(KeyCode.Delete)) ResetPage();
        }

        bool OverButton()
        {
=======
        // ---------- the voice page (R131) ----------

        // The voice-activated threshold as the usual slider: the knob is the threshold, and the rail fills
        // with the live microphone level, dim below the knob and gold once it passes (that voice goes out).
        void GateLine(VisualElement val)
        {
            val.AddToClassList("s2-slide");
            var number = Add(val, "s2-num", "");
            var track = Add(val, "s2-track");
            track.pickingMode = PickingMode.Position;
            var rail = Add(track, "s2-rail");
            var level = Add(rail, "s2-fill s2-level");
            var knob = Add(rail, "s2-knob");
            void Show()
            {
                float threshold = GameSettings.VoiceThreshold;
                knob.style.left = new Length(threshold * 100f, LengthUnit.Percent);
                number.text = Mathf.RoundToInt(threshold * 100f).ToString();
            }
            void At(Vector2 local)
            {
                float width = track.layout.width;
                if (width <= 0) return;
                GameSettings.SetFloat("vcthresh", Mathf.Round(Mathf.Clamp01(local.x / width) * 20f) / 20f);
                Show();
            }
            Drag(track, At);
            refreshers.Add(Show);
            rail.schedule.Execute(() =>
            {
                float now = Mathf.Clamp01(Level);
                level.style.width = new Length(now * 100f, LengthUnit.Percent);
                level.EnableInClassList("s2-level-go", now >= GameSettings.VoiceThreshold);
            }).Every(50);
        }

        static void Drag(VisualElement track, Action<Vector2> at)
        {
            track.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                track.CapturePointer(e.pointerId);
                at(e.localPosition);
            });
            track.RegisterCallback<PointerMoveEvent>(e => { if (track.HasPointerCapture(e.pointerId)) at(e.localPosition); });
            track.RegisterCallback<PointerUpEvent>(e => { if (track.HasPointerCapture(e.pointerId)) track.ReleasePointer(e.pointerId); });
        }

        // The microphone level the meters show: Steam's voice when online, else Unity's microphone.
        float Level
        {
            get
            {
                if (VoiceLevel == null) return micLevel;
                try { return VoiceLevel(); }
                catch (Exception e) { Debug.LogException(e); VoiceLevel = null; return 0f; }
            }
        }

        void StepLine(VisualElement val, Choice c)
        {
            var prev = Arrow(val, "‹");
            var text = Add(val, "s2-vt", "");
            var next = Arrow(val, "›");
            void Step(int by)
            {
                int n = c.Options().Length;
                if (n <= 1) return;
                c.Set((c.Get() + by + n) % n);
                Changed();
            }
            prev.clicked += () => Step(-1);
            next.clicked += () => Step(1);
            refreshers.Add(() =>
            {
                var options = c.Options();
                text.text = options.Length > 0 ? Loc.T(options[Mathf.Clamp(c.Get(), 0, options.Length - 1)]) : "";
                prev.SetEnabled(options.Length > 1);
                next.SetEnabled(options.Length > 1);
            });
        }

        // 끔 / 켬 (10-30 design A): the word, then a switch that slides gold when on.
        void ToggleLine(VisualElement val, Choice c)
        {
            val.AddToClassList("s2-val-toggle");
            var text = Add(val, "s2-toggle-text", "");
            var button = new Button { focusable = false };
            button.AddToClassList("s2-switch");
            Add(button, "s2-switch-knob");
            val.Add(button);
            button.clicked += () => { c.Set(c.Get() == 1 ? 0 : 1); Changed(); };
            ChunkyButtons.Springy(button);
            refreshers.Add(() =>
            {
                bool on = c.Get() == 1;
                text.text = Loc.T(OffOn[on ? 1 : 0]);
                button.EnableInClassList("s2-switch-on", on);
                val.EnableInClassList("s2-on", on);
            });
        }

        void DropLine(VisualElement val, Choice c)
        {
            var button = new Button { focusable = false };
            button.AddToClassList("s2-dd");
            var text = Add(button, "s2-dd-text", "");
            Add(button, "s2-dd-mark", "▼");
            val.Add(button);
            button.clicked += () => { if (openMenu != null) CloseMenu(); else OpenMenu(val, c); };
            refreshers.Add(() =>
            {
                var options = c.Options();
                text.text = options.Length > 0 ? Loc.T(options[Mathf.Clamp(c.Get(), 0, options.Length - 1)]) : "";
            });
        }

        // The list opens under the line (above it when it would run off the bottom),
        // over a click catcher that closes it.
        void OpenMenu(VisualElement anchor, Choice c)
        {
            CloseMenu();
            if (layer == null) return;
            var catcher = Add(layer, "s2-catch");
            catcher.pickingMode = PickingMode.Position;
            catcher.RegisterCallback<PointerDownEvent>(e => { CloseMenu(); e.StopPropagation(); });
            var menu = Add(layer, "s2-menu");
            menu.pickingMode = PickingMode.Position;
            var options = c.Options();
            int chosen = c.Get();
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var option = new Button { text = Loc.T(options[i]), focusable = false };
                option.AddToClassList("s2-opt");
                option.EnableInClassList("s2-opt-on", i == chosen);
                option.clicked += () => { CloseMenu(); if (c.Get() != index) c.Set(index); Changed(); };
                ChunkyButtons.Springy(option);
                menu.Add(option);
            }
            var box = anchor.worldBound;
            var topLeft = layer.WorldToLocal(new Vector2(box.xMin, box.yMax));
            float height = options.Length * 32f + 10f;
            float limit = layer.layout.height - 50f;
            menu.style.left = topLeft.x;
            menu.style.width = box.width;
            menu.style.top = topLeft.y + height > limit ? Mathf.Max(80f, topLeft.y - box.height - height) : topLeft.y;
            openMenu = layer;
        }

        void CloseMenu()
        {
            layer?.Clear();
            openMenu = null;
        }

        // ---------- 게임 나가기 (R738) ----------

        // What closing the game does. Leaving a match under way this way is a desertion like the in-game menu's 나가기:
        // the session counts it as it shuts down (SteamSession.Dispose), and the match record writes "나감".
        public static Action QuitGame = () =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        };

        // The 게임 나가기 question over the open window (as its button asks it; the lobby capture shows it this way).
        public static void AskQuitNow()
        {
            if (IsOpen) current.AskQuit();
        }

        // R738 (user 11-21, "설정창에 게임 나가기도 넣어주고"): a card over the window that asks first, as the
        // drop-down lists do (on the layer, Esc or a click beside it closes it).
        void AskQuit()
        {
            CloseMenu();
            waitingKey = null;
            if (layer == null) return;
            MenuSound.Play(MenuSound.Kind.Open);
            var catcher = Add(layer, "s2-catch s2-ask-dim");
            catcher.pickingMode = PickingMode.Position;
            catcher.RegisterCallback<PointerDownEvent>(e => { MenuSound.Play(MenuSound.Kind.Close); CloseMenu(); e.StopPropagation(); });
            var card = Add(layer, "s2-ask");
            card.pickingMode = PickingMode.Position;
            Add(card, "disp s2-ask-title", Loc.T("게임을 끝낼까요?"));
            string cost = null;
            try { cost = GameMenu.OnlineCost?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            Add(card, "s2-ask-text", Loc.T("게임 창이 닫혀요."));
            if (!string.IsNullOrEmpty(cost)) Add(card, "s2-ask-warn", cost);
            var row = Add(card, "row s2-ask-row");
            var stay = new Button { text = Loc.T("취소"), focusable = false };
            stay.AddToClassList("s2-ask-btn");
            stay.AddToClassList(MenuSound.SoundClass(MenuSound.Kind.Close));
            stay.clicked += CloseMenu;
            ChunkyButtons.Springy(stay);
            row.Add(stay);
            var quit = new Button { text = Loc.T("게임 나가기"), focusable = false };
            quit.AddToClassList("s2-ask-btn");
            quit.AddToClassList("s2-ask-quit");
            quit.AddToClassList(MenuSound.SoundClass(MenuSound.Kind.Confirm));
            quit.clicked += () =>
            {
                CloseMenu();
                try { QuitGame?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            };
            ChunkyButtons.Springy(quit);
            row.Add(quit);
            RuntimePanels.ApplyDisplay(card);
            openMenu = layer;
        }

        void SlideLine(VisualElement val, Slide s)
        {
            // the value right of the rail (s2-slide reverses the row)
            val.AddToClassList("s2-slide");
            var number = Add(val, "s2-num", "");
            var track = Add(val, "s2-track");
            track.pickingMode = PickingMode.Position;
            var rail = Add(track, "s2-rail");
            var fill = Add(rail, "s2-fill");
            var knob = Add(rail, "s2-knob");
            float Snap(float v) => Mathf.Clamp(Mathf.Round((v - s.Min) / s.Step) * s.Step + s.Min, s.Min, s.Max);
            void Show()
            {
                float v = s.Get();
                float t = Mathf.InverseLerp(s.Min, s.Max, v) * 100f;
                fill.style.width = new Length(t, LengthUnit.Percent);
                knob.style.left = new Length(t, LengthUnit.Percent);
                number.text = s.Show(v);
            }
            void At(Vector2 local)
            {
                float width = track.layout.width;
                if (width <= 0) return;
                float v = Snap(Mathf.Lerp(s.Min, s.Max, Mathf.Clamp01(local.x / width)));
                if (Mathf.Abs(v - s.Get()) > 1e-4f)
                {
                    s.Set(v);
                    MenuSound.Play(MenuSound.Kind.Toggle);   // R738: a tick a step (after the set: 버튼 소리 ticks at its new volume)
                }
                Show();
            }
            track.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                track.CapturePointer(e.pointerId);
                At(e.localPosition);
            });
            track.RegisterCallback<PointerMoveEvent>(e => { if (track.HasPointerCapture(e.pointerId)) At(e.localPosition); });
            track.RegisterCallback<PointerUpEvent>(e => { if (track.HasPointerCapture(e.pointerId)) track.ReleasePointer(e.pointerId); });
            refreshers.Add(Show);
        }

        // R842: one button, in the key buttons' look.
        void ActLine(VisualElement val, Act a)
        {
            var box = Add(val, "s2-keys");
            var button = new Button { text = Loc.T(a.Button), focusable = false };
            button.AddToClassList("chunky");
            button.AddToClassList("ch-ivory");
            button.AddToClassList("ch-xs");
            button.AddToClassList("s2-key");
            button.AddToClassList(MenuSound.SoundClass(MenuSound.Kind.Confirm));
            button.clicked += () =>
            {
                if (a.Run != null && a.Run()) return;
                Describe(Loc.T(a.Label), Loc.T(a.Refused), null);
            };
            ChunkyButtons.Springy(button);
            box.Add(button);
        }

        void KeysLine(VisualElement val, Keys k)
        {
            var box = Add(val, "s2-keys");
            for (int slot = 0; slot < 2; slot++)
            {
                int s = slot;
                var button = new Button { focusable = false };
                button.AddToClassList("chunky");
                button.AddToClassList("ch-ivory");
                button.AddToClassList("ch-xs");
                button.AddToClassList("s2-key");
                button.clicked += () =>
                {
                    bool same = waitingKey == k.Key && waitingSlot == s;
                    waitingKey = same ? (GameKey?)null : k.Key;
                    waitingSlot = s;
                    waitingFrame = Time.frameCount;
                    Refresh();
                };
                box.Add(button);
                refreshers.Add(() =>
                {
                    bool asking = waitingKey == k.Key && waitingSlot == s;
                    // Gold while it waits for a key; ivory otherwise.
                    button.EnableInClassList("ch-ivory", !asking);
                    SetText(button, asking ? Loc.T("키를 누르세요…") : GameSettings.KeyName(GameSettings.Key(k.Key, s)));
                    button.MarkDirtyRepaint();
                });
            }
        }

        // The microphone check (R131): the level meter, and "들어 보기" (my own voice played back to me only)
        // as a gold word like the ‹ › arrows. A microphone problem replaces the meter with its note.
        void MicLine(VisualElement val)
        {
            var meter = Add(val, "s2-meter");
            var cells = new VisualElement[16];
            for (int i = 0; i < cells.Length; i++) cells[i] = Add(meter, "s2-meter-cell");
            var note = Add(val, "s2-mic-note", "");
            var listen = Arrow(val, Loc.T("들어 보기"));
            listen.AddToClassList("s2-test");
            listen.clicked += () => { if (VoiceLevel != null) { VoiceEcho = !VoiceEcho; Refresh(); } };
            refreshers.Add(() =>
            {
                bool steam = VoiceLevel != null;
                string problem = "";
                try { problem = VoiceProblem?.Invoke() ?? ""; } catch (Exception e) { Debug.LogException(e); }
                if (problem == "" && !steam && Microphone.devices.Length == 0) problem = Loc.T("마이크가 없어요");
                note.text = problem;
                note.style.display = problem != "" ? DisplayStyle.Flex : DisplayStyle.None;
                meter.style.display = problem == "" ? DisplayStyle.Flex : DisplayStyle.None;
                listen.SetEnabled(steam);
                SetText(listen, Loc.T(!steam ? "Steam 필요" : VoiceEcho ? "그만 듣기" : "들어 보기"));
            });
            meter.schedule.Execute(() =>
            {
                int lit = Mathf.RoundToInt(Mathf.Clamp01(Level) * cells.Length);
                for (int i = 0; i < cells.Length; i++)
                {
                    cells[i].EnableInClassList("s2-meter-on", i < lit && i < 12);
                    cells[i].EnableInClassList("s2-meter-hot", i < lit && i >= 12);
                }
            }).Every(50);
        }

        void StartMic()
        {
            if (Microphone.devices.Length == 0) return;
            micDevice = Microphone.devices[0];
            micClip = Microphone.Start(micDevice, true, 1, 16000);
        }

        void StopMic()
        {
            if (micClip == null) return;
            Microphone.End(micDevice);
            Destroy(micClip);
            micClip = null;
            micLevel = 0;
        }

        readonly float[] micSamples = new float[512];

        void ReadMic()
        {
            if (micClip == null) return;
            int at = Microphone.GetPosition(micDevice) - micSamples.Length;
            if (at < 0) return;
            micClip.GetData(micSamples, at);
            float sum = 0;
            foreach (var v in micSamples) sum += v * v;
            float rms = Mathf.Sqrt(sum / micSamples.Length);
            micLevel = Mathf.Lerp(micLevel, ChessFight.Network.VoiceLevel.FromRms(rms), .5f);
        }

        Button Arrow(VisualElement parent, string text)
        {
            var button = new Button { text = text, focusable = false };
            button.AddToClassList("s2-ar");
            ChunkyButtons.Springy(button);
            parent.Add(button);
            return button;
        }

        void Changed() => Refresh();

        // ---------- scrolling ----------

        void ScrollTo(float y)
        {
            if (view == null || content == null) return;
            float max = Mathf.Max(0, content.layout.height - view.layout.height);
            scroll = Mathf.Clamp(y, 0, max);
            content.style.top = -scroll;
            if (bar == null || thumb == null) return;
            bar.style.display = max > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            float barHeight = bar.layout.height;
            float size = Mathf.Max(30f, barHeight * view.layout.height / Mathf.Max(1, content.layout.height));
            thumb.style.height = size;
            thumb.style.top = max > 0 ? (barHeight - size) * scroll / max : 0;
        }

        void DragThumb()
        {
            if (thumb == null || bar == null) return;
            float grabY = 0, grabScroll = 0;
            thumb.RegisterCallback<PointerDownEvent>(e =>
            {
                thumb.CapturePointer(e.pointerId);
                grabY = e.position.y; grabScroll = scroll;
                e.StopPropagation();
            });
            thumb.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!thumb.HasPointerCapture(e.pointerId)) return;
                float max = Mathf.Max(0, content.layout.height - view.layout.height);
                float travel = Mathf.Max(1, bar.layout.height - thumb.layout.height);
                ScrollTo(grabScroll + (e.position.y - grabY) / travel * max);
            });
            thumb.RegisterCallback<PointerUpEvent>(e => { if (thumb.HasPointerCapture(e.pointerId)) thumb.ReleasePointer(e.pointerId); });
            bar.RegisterCallback<PointerDownEvent>(e =>
            {
                float max = Mathf.Max(0, content.layout.height - view.layout.height);
                ScrollTo(e.localPosition.y / Mathf.Max(1, bar.layout.height) * max);
            });
        }

        // ---------- keys, reset ----------

        void Update()
        {
            if (builtIn != Loc.Lang) { Rebuild(); return; }
            ReadMic();
            if (waitingKey != null)
            {
                foreach (var key in Capturable())
                {
                    if (!LegacyKeys.Down(key)) continue;
                    // The click that started the wait is not the answer, nor a click
                    // on another button (that button handles it).
                    if (key >= KeyCode.Mouse0 && (Time.frameCount <= waitingFrame || OverButton())) continue;
                    GameSettings.SetKey(waitingKey.Value, waitingSlot, key == KeyCode.Delete ? KeyCode.None : key);
                    waitingKey = null;
                    Refresh();
                    return;
                }
                return;
            }
            if (openMenu == null && LegacyKeys.Down(KeyCode.Delete)) ResetPage();
        }

        bool OverButton()
        {
>>>>>>> main
            if (root?.panel == null) return false;
            Vector2 mouse;
            try { mouse = Input.mousePosition; }
            catch (InvalidOperationException) { return false; }
            var point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(mouse.x, Screen.height - mouse.y));
            for (var e = root.panel.Pick(point); e != null; e = e.parent)
                if (e is Button) return true;
            return false;
        }

        // Every key a player could bind: keyboard and mouse buttons 1-5, not Esc (it cancels).
        static KeyCode[] Capturable()
        {
            if (capturable != null) return capturable;
            var list = new List<KeyCode>();
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (key == KeyCode.None || key == KeyCode.Escape || list.Contains(key)) continue;
                if (key > KeyCode.Mouse4) continue;   // Mouse5, Mouse6 and every joystick button follow
                list.Add(key);
            }
            return capturable = list.ToArray();
        }

<<<<<<< HEAD
=======
        // R747: the language changed - a new window in it on the same tab and page (both static), without the open
        // and close sounds.
        void Rebuild()
        {
            if (current != this) return;
            // The microphone goes first: the new window starts its own, and this one's OnDestroy comes at the end of
            // the frame, after it (and leaves the voice page flags to the new window).
            StopMic();
            current = new GameObject("Settings Window").AddComponent<SettingsWindow>();
            current.Build();
            Destroy(gameObject);
        }

>>>>>>> main
        void ResetPage()
        {
            CloseMenu();
            waitingKey = null;
            foreach (var section in tabs[tabIndex].Pages[pageIndex].Sections)
                foreach (var item in section.Items)
                    item.Reset?.Invoke();
            Refresh();
        }

        // ---------- helpers ----------

        // A slab button keeps its words on a child label (ChunkyButtons); write
        // there so the change shows this frame, not on the next poll.
        static void SetText(Button button, string text)
        {
            if (button == null) return;
            var label = button.Q<Label>(className: "chunky-text");
            if (label != null) label.text = text;
            else button.text = text;
        }

        static Label Add(VisualElement parent, string classes, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) label.AddToClassList(c);
            parent.Add(label);
            return label;
        }

        static VisualElement Add(VisualElement parent, string classes)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) element.AddToClassList(c);
            parent.Add(element);
            return element;
        }

        void OnDestroy()
        {
            StopMic();
<<<<<<< HEAD
            VoicePageOpen = VoiceEcho = false;
=======
            if (current == this || current == null) VoicePageOpen = VoiceEcho = false;
>>>>>>> main
            if (current == this) current = null;
            if (ownedPanel != null) Destroy(ownedPanel);
        }
    }
}
