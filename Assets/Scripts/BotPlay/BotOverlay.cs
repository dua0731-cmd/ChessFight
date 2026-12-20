using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What JY sees in a window while the smart bots play (AI bot pilot, 2026-12-05): each bot's name, who it is and
    // what it is doing over its head, a table of all twelve, and keys to follow one or change the speed.
    //   Tab           follow the next bot           1..6 / Shift+1..6   follow white / black bot n
    //   [  ]          slower / faster (x0.25..x4)   P                   pause
    //   V             labels on / off               H                   table on / off
    // Only in a window (-botRealtime, not -nographics): nothing here runs in the headless batches.
    // With a person in a seat (-botSeat, SeatMode) it is quiet: no labels or table until F9 / F10, and no key of its own that
    // the game uses (no follow, no speed, no pause: the game runs at x1 and the camera stays on the person).
    public sealed class BotOverlay : MonoBehaviour
    {
        static readonly float[] Speeds = { .25f, .5f, 1f, 2f, 4f };

        BotWorld world;
        readonly List<(SmartBot Bot, RagdollDriver Driver)> bots = new List<(SmartBot, RagdollDriver)>();
        string title = "";
        public bool SeatMode;   // -botSeat: set before Show
        int follow, speed = 2;
        bool paused, labels = true, table = true, seatSet;
        Font font;
        GUIStyle label, small, box;
        OrbitCamera orbit;
        Camera cam;
        string shotFolder;
        float shotEvery, nextShot;
        int shotCount;

        public void Show(BotWorld world, List<(SmartBot, RagdollDriver)> list, string title)
        {
            this.world = world;
            bots.Clear();
            bots.AddRange(list);
            this.title = title;
            follow = 0;
            orbit = null;
            cam = null;
            if (SeatMode)
            {
                if (!seatSet) { seatSet = true; labels = false; table = false; }
                speed = 2;
                paused = false;
            }
            Time.timeScale = paused ? 0f : Speeds[speed];
        }

        // Save the screen now and then (-botShots): a check of what JY will see without anyone watching.
        public void Shots(string folder, float every)
        {
            shotFolder = string.IsNullOrEmpty(folder) ? null : folder;
            shotEvery = every;
            nextShot = Time.unscaledTime + Mathf.Min(4f, every);
            if (shotFolder != null) System.IO.Directory.CreateDirectory(shotFolder);
        }

        void Update()
        {
            if (bots.Count == 0) return;
            if (shotFolder != null && Time.unscaledTime >= nextShot)
            {
                nextShot = Time.unscaledTime + shotEvery;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotFolder, $"shot_{shotCount++:000}.png"));
            }
            if (SeatMode)
            {
                if (Input.GetKeyDown(KeyCode.F9)) labels = !labels;
                if (Input.GetKeyDown(KeyCode.F10)) table = !table;
                MatchNameplate.Hidden = labels;
                return;
            }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.Tab)) Follow((follow + (shift ? bots.Count - 1 : 1)) % bots.Count);
            for (int n = 0; n < 6; n++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + n))
                {
                    int team = shift ? 1 : 0;
                    for (int i = 0; i < bots.Count; i++)
                        if (bots[i].Bot.Team == team && bots[i].Bot.Slot == n) Follow(i);
                }
            if (Input.GetKeyDown(KeyCode.LeftBracket)) { speed = Mathf.Max(0, speed - 1); paused = false; }
            if (Input.GetKeyDown(KeyCode.RightBracket)) { speed = Mathf.Min(Speeds.Length - 1, speed + 1); paused = false; }
            if (Input.GetKeyDown(KeyCode.P)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.V)) labels = !labels;
            MatchNameplate.Hidden = labels;   // the game's own name plates sit where these labels go
            if (Input.GetKeyDown(KeyCode.H)) table = !table;
            Time.timeScale = paused ? 0f : Speeds[speed];
        }

        void Follow(int i)
        {
            if (i < 0 || i >= bots.Count) return;
            follow = i;
            if (orbit == null) orbit = FindFirstObjectByType<OrbitCamera>();
            var (bot, driver) = bots[i];
            if (orbit != null && driver != null && bot.Pawn != null)
                orbit.Follow(driver.FollowTarget, bot.Pawn.transform, bot.Pawn.transform.forward);
        }

        void Styles()
        {
            if (label != null) return;
            font = RuntimePanels.KoreanFont;   // the game's own Korean face (the name plates' and the panels')
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 16);
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15, alignment = TextAnchor.LowerCenter, richText = true };
            small = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13, richText = true };
            box = new GUIStyle(GUI.skin.box) { font = font };
        }

        void OnGUI()
        {
            if (bots.Count == 0 || world == null) return;
            Styles();
            if (cam == null) cam = Camera.main;
            if (labels && cam != null)
            {
                foreach (var (bot, _) in bots)
                {
                    if (bot.Pawn == null || bot.Pawn.Hips == null) continue;
                    var at = cam.WorldToScreenPoint(bot.Pawn.Hips.position + Vector3.up * 1.1f);
                    if (at.z <= 0f || at.z > 45f) continue;
                    string color = bot.Team == 0 ? "#ffffff" : "#9fc4ff";
                    if (bot.Seat) continue;   // (the person's own pawn keeps the game's name plate)
                    string text = $"<color={color}><b>{bot.Name}</b></color> <size=12>{Skill(bot.P.Skill)}·{Style(bot.P.Style)}{(bot.Raider ? "·방해꾼" : "")}</size>\n{bot.Intent}";
                    var rect = new Rect(at.x - 120f, Screen.height - at.y - 46f, 240f, 46f);
                    var shadow = new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height);
                    GUI.color = Color.black;
                    GUI.Label(shadow, StripColor(text), label);
                    GUI.color = Color.white;
                    GUI.Label(rect, text, label);
                }
            }
            if (!table) return;
            // Below the match HUD's top bar (about 8% of the screen's height, from about 18% of its width), which
            // covered the table's first rows when it started at the top.
            float w = 520f, h = 34f + bots.Count * 19f + 40f, top = 8f + Mathf.Round(Screen.height * .095f);
            GUI.BeginGroup(new Rect(0f, top - 8f, w + 16f, h + 16f));
            GUI.Box(new Rect(8f, 8f, w, h), GUIContent.none, box);
            GUI.Label(new Rect(16f, 12f, w, 20f), $"<b>AI 봇 시범 · 왕실 수로 정원</b>  {title}  ×{Speeds[speed]}{(paused ? " (멈춤)" : "")}  {world.Clock:0}초", small);
            for (int i = 0; i < bots.Count; i++)
            {
                var b = bots[i].Bot;
                string mark = i == follow ? "▶" : "  ";
                string who = b.Seat ? "사람" : Skill(b.P.Skill) + "·" + Style(b.P.Style);
                string done = b.GardenOut >= 0f ? $"통과 {b.GardenOut - Mathf.Max(0f, b.GardenIn):0}초" : Stage(b.Stage);
                GUI.Label(new Rect(16f, 34f + i * 19f, w - 16f, 20f),
                    $"{mark} <b>{b.Name}</b> {who}  {done}  낙수 {b.Fails}  밀치기 {b.Dives}/{b.Tackles}/{b.Knockoffs}  — {b.Intent}", small);
            }
            GUI.Label(new Rect(16f, 38f + bots.Count * 19f, w - 16f, 36f),
                SeatMode ? "F9 봇 이름표 · F10 이 표\n밀치기 = 시도/넘어뜨림/물에 빠뜨림" : "Tab 다음 봇 · 1~6 흰 팀 · Shift+1~6 검은 팀 · [ ] 속도 · P 멈춤 · V 이름표 · H 표\n밀치기 = 시도/넘어뜨림/물에 빠뜨림", small);
            GUI.EndGroup();
        }

        void OnDestroy() => MatchNameplate.Hidden = false;

        static string StripColor(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<color=[^>]*>|</color>", "");

        static string Skill(string s) => s == "novice" ? "초보" : s == "good" ? "고수" : "보통";

        static string Style(string s) => s == "careful" ? "신중" : s == "troublemaker" ? "훼방" : "돌진";

        static string Stage(GardenStage s)
        {
            switch (s)
            {
                case GardenStage.Plaza: return "광장";
                case GardenStage.Canal: return "분수 길";
                case GardenStage.Ramp: return "경사로";
                case GardenStage.WestLanding: return "드럼 앞";
                case GardenStage.Drums: return "드럼";
                case GardenStage.EastLanding: return "수문 앞";
                case GardenStage.Lock: return "수문";
                case GardenStage.Dyke: return "로봇 둑";
                case GardenStage.Quay: return "선착장";
                case GardenStage.Boats: return "배";
                case GardenStage.GateYard: return "정문 마당";
                case GardenStage.Exit: return "출구";
                default: return "-";
            }
        }
    }
}
