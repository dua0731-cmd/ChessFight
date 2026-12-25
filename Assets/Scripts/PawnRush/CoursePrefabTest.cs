using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R708 (승규 11-18 "미니게임 프리팹 같이 코스도 코스 1 코스 2 코스 3 이런식으로 구분 해서 넣어줘"): the obstacle courses'
    // own test scene, as the mini-game prefab test (MiniGamePrefabTest) is for the rooms - one section prefab at a time, no
    // round, no corridors. The courses come from the section set (Assets/Settings/PawnRushSections.asset) in the round's
    // order: course 1 = the first obstacle slot's prefabs (early), course 2 = the second's (mid), course 3 = the third's
    // (late), numbered on through the number keys, so a prefab dropped into a slot shows up here by itself.
    // The section is built as slot (its own), with a new seed each start; the pawn starts 4 m in from its entry.
    // R1178: the early and middle courses end in a court (SectionCourt), empty here until a mini-game is chosen for it
    // (F9, or the panel's buttons): one of those the round draws after the course, set down as the round sets it.
    public sealed class CoursePrefabTest : MonoBehaviour
    {
        [SerializeField] PawnRushSectionSet set;
        [SerializeField] PlaytestSpawner spawner;
        [SerializeField] int selected;
        [SerializeField, Range(1, 6)] int teamSize = 6;
        // R1118 (the user, 12-18, asked for it after the 12-18 online test: "넣어 줘"): the online clock. The devices run on a
        // match's clock size - scene time plus Steam's server time now, about 1.8 billion seconds (ObstacleClock.SceneOffset) -
        // so the freeze-and-jump a float cast makes there (PITFALLS 158: the flag drill yard's 10.2 s warp, the clock
        // tower's 2-minute minute hand) shows here before a Steam build. F12 turns it on and off (the course rebuilt on its
        // seed; F12 as in the mini-game prefab test, whose F9 is its team size); ticked here, the test starts with it on.
        [SerializeField] bool onlineClock;

        struct Entry { public int course, slot; public GameObject prefab; }
        readonly List<Entry> entries = new List<Entry>();
        GameObject current;
        PawnRushSection section;
        readonly List<GameObject> games = new List<GameObject>();   // the next slot's mini-games, where the course has a court
        int game = -1;                                              // the one that stands in it, or -1
        int seed;
        GUIStyle style;

        public PawnRushSection Current => section;

        public void Configure(PawnRushSectionSet sections, PlaytestSpawner player)
        {
            set = sections;
            spawner = player;
        }

        void Awake()
        {
            MiniGameBase.Remote = false;
            // A course is a Pawn Rush course: the pieces' movement and skills, as in the round (PawnRushRound).
            CourseSkills.PawnRush = true;
            CourseSkills.SkillTree = true;   // R965: the skill system as in the round
            List();
        }

        void Start()
        {
            LocalPlayer();
            UseClock();
            Select(selected);
        }

        // The devices' clock: scene time, or (online clock) scene time moved up to today's Steam server time.
        void UseClock()
        {
            ObstacleClock.UseOnlineSize(onlineClock);
            if (onlineClock)
                Debug.Log("[코스 프리팹 시험] 온라인 시계 켜짐: 장치 시계 " + ObstacleClock.Now.ToString("0") +
                          "초 (경기의 Steam 서버 시계와 같은 크기). 멈췄다 튀는 장치는 [Obstacle] 줄로도 남아요.");
        }

        void OnDestroy()
        {
            if (onlineClock) ObstacleClock.UseOnlineSize(false);
            CourseSkills.PawnRush = false;
            CourseSkills.SkillTree = false;
            if (pointerMine) GameSettings.PointerTaken = false;
            if (current != null) Destroy(current);
            if (spawner != null && MiniGameBase.LocalDriver == spawner.Driver) MiniGameBase.LocalDriver = null;
        }

        void List()
        {
            entries.Clear();
            if (set == null) return;
            int course = 0;
            for (int s = 0; s < set.SlotCount; s++)
            {
                var slot = set[s];
                if (slot == null || slot.kind != PawnRushSection.SlotKind.Obstacle) continue;
                course++;
                foreach (var prefab in slot.prefabs)
                    if (prefab != null) entries.Add(new Entry { course = course, slot = s, prefab = prefab });
                // R712: the slot's drafts (a graybox not in any round yet) come after its own.
                if (slot.drafts != null)
                    foreach (var prefab in slot.drafts)
                        if (prefab != null) entries.Add(new Entry { course = course, slot = s, prefab = prefab });
            }
        }

        public void Select(int index) => Build(index, System.Environment.TickCount & 0xFFFFF);

        // The mini-game in the court at the course's end (-1: the court empty): the course built anew on its seed, the pawn
        // set down before the court.
        public void SelectGame(int index)
        {
            if (games.Count == 0) return;
            game = index < 0 || index >= games.Count ? -1 : index;
            Build(selected, seed);
            ToCourt();
        }

        // The mini-games the round draws after the course e: its next slot's, if the course ends in a court.
        void ListGames(Entry e)
        {
            games.Clear();
            if (e.prefab.GetComponent<SectionCourt>() == null || e.slot + 1 >= set.SlotCount) return;
            var slot = set[e.slot + 1];
            if (slot == null || slot.kind != PawnRushSection.SlotKind.MiniGame) return;
            foreach (var prefab in slot.prefabs)
                if (prefab != null) games.Add(prefab);
        }

        // The course at index, built on seedUsed (a new one from Select; the same one when the clock is switched).
        void Build(int index, int seedUsed)
        {
            if (entries.Count == 0) return;
            index = Mathf.Clamp(index, 0, entries.Count - 1);
            if (entries[index].slot != entries[Mathf.Clamp(selected, 0, entries.Count - 1)].slot) game = -1;   // other mini-games follow it
            selected = index;
            ListGames(entries[index]);
            if (current != null)
            {
                current.SetActive(false);
                Destroy(current);
            }
            var e = entries[index];
            current = new GameObject("Course being tested");
            current.SetActive(false);
            var instance = Instantiate(e.prefab, current.transform);
            instance.name = e.prefab.name;
            section = instance.GetComponent<PawnRushSection>();
            seed = seedUsed;
            if (section != null)
            {
                // Its entry on the scene's origin, as the round puts the first section.
                section.PlaceEntryOn(new Pose(Vector3.zero, Quaternion.identity));
                section.Configure(e.slot, seed, teamSize, ObstacleClock.Now);
                if (game >= 0 && game < games.Count) SetDown(games[game], e.slot + 1);
            }
            current.SetActive(true);
            Physics.SyncTransforms();
            ToEntry();
        }

        // The mini-game in the course's court, its entry on the course's exit, as in a round (PawnRushRound.Build).
        void SetDown(GameObject prefab, int slot)
        {
            var instance = Instantiate(prefab, current.transform);
            instance.name = prefab.name;
            var next = instance.GetComponent<PawnRushSection>();
            var court = SectionCourt.For(section, next);
            if (court == null)
            {
                Destroy(instance);
                return;
            }
            court.TakeIn(next);
            next.PlaceEntryOn(section.ExitWorld);
            next.Configure(slot, seed, teamSize, ObstacleClock.Now);
        }

        // The pawn 4 m in from the course's entry, on its floor, facing the way on (the section test's [ / ] jump);
        // R, Backspace and a fall bring it back here until it reaches a checkpoint.
        void ToEntry()
        {
            if (section != null) To(section.EntryWorld, 4f);
        }

        // The pawn 3 m before the course's exit, the court in its view.
        void ToCourt()
        {
            if (section != null) To(section.ExitWorld, -3f);
        }

        void To(Pose place, float along)
        {
            if (spawner == null || spawner.Driver == null) return;
            var at = place.position + place.rotation * new Vector3(0f, 0f, along);
            if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
            if (spawner.Orbit != null && spawner.Orbit.FreeFly) spawner.Orbit.StopFly();
            spawner.SetStart(at, place.rotation);
        }

        void LocalPlayer()
        {
            if (spawner == null) return;
            MissionStation.LocalTeam = spawner.Team;
            MiniGameBase.LocalDriver = spawner.Driver;
        }

        void Update()
        {
            if (spawner != null && MiniGameBase.LocalDriver != spawner.Driver)
            {
                LocalPlayer();
                ToEntry();   // the pawn came up after the course was built
            }
            for (int i = 0; i < 10 && i < entries.Count && !EmoteKeys.CtrlHeld; i++)   // Ctrl+number is an emote (R967)
                if (LegacyKeys.Down(i == 9 ? KeyCode.Alpha0 : (KeyCode)((int)KeyCode.Alpha1 + i))) Select(i);
            // R1064: more courses than number keys (the 1-4 stables' draft made eleven): Page Down / Page Up step through
            // every one of them, the eleventh on included.
            if (entries.Count > 0 && LegacyKeys.Down(KeyCode.PageDown)) Select((selected + 1) % entries.Count);
            if (entries.Count > 0 && LegacyKeys.Down(KeyCode.PageUp)) Select((selected + entries.Count - 1) % entries.Count);
            if (LegacyKeys.Down(KeyCode.F8)) Select(selected);
            if (LegacyKeys.Down(KeyCode.F12))
            {
                onlineClock = !onlineClock;
                UseClock();
                if (!onlineClock) Debug.Log("[코스 프리팹 시험] 온라인 시계 꺼짐: 장치 시계 = 장면 시간");
                Build(selected, seed);   // the devices from their start on the new clock, on the same seed
            }
            // R960: the course's relief as a round gives it once the mini-game after it is cleared (SectionRelief) - here
            // by a key, so its easy way can be walked without a room and its rules. F8 builds the course anew, without it.
            if (LegacyKeys.Down(KeyCode.F6) && section != null) SectionRelief.Apply(section);
            if (LegacyKeys.Down(KeyCode.F9) && games.Count > 0) SelectGame(game + 1);
            if (spawner == null) return;
            if (LegacyKeys.Down(KeyCode.F5))
            {
                spawner.SetTeam(spawner.Team == Teams.White ? Teams.Black : Teams.White);
                LocalPlayer();
                if (game >= 0) ToCourt();
                else ToEntry();
            }
        }

        static readonly string[] CourseNames = { "", "코스 1 (초반)", "코스 2 (중반)", "코스 3 (후반)" };

        Rect panelRect;
        bool pointerMine;   // this panel raised GameSettings.PointerTaken (so the camera does not re-lock the mouse on a click)
        GUIStyle buttonStyle;

        // The list of every course as buttons (Esc frees the mouse, then a click picks one - the number keys stop at ten).
        // Pass(false) only measures, Pass(true) draws; both lay out the same way.
        float Pass(bool draw, float x0, float y0, float w)
        {
            float pad = 8f, y = y0 + pad, x = x0 + pad, right = x0 + w - pad, h = 24f;
            string now = section != null ? section.DisplayName : "준비 중";
            int cur = entries.Count > 0 ? entries[Mathf.Clamp(selected, 0, entries.Count - 1)].course : 0;
            if (draw) GUI.Label(new Rect(x, y, w - 2f * pad, 22f), $"<b>코스 프리팹 시험</b> · {(cur < CourseNames.Length ? CourseNames[cur] : "코스 " + cur)} · {now} · 씨앗 {seed}" + (onlineClock ? " · <b><color=#ffd75a>온라인 시계</color></b>" : ""), style);
            y += 24f;
            int last = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.course != last)
                {
                    if (last != 0) y += h + 4f;
                    if (draw) GUI.Label(new Rect(x0 + pad, y, 120f, 22f), "<b>" + (e.course < CourseNames.Length ? CourseNames[e.course] : "코스 " + e.course) + "</b>", style);
                    y += 22f;
                    x = x0 + pad;
                    last = e.course;
                }
                var root = e.prefab.GetComponent<PawnRushSection>();
                string label = (i + 1) + " " + (root != null ? root.DisplayName : e.prefab.name);
                float bw = buttonStyle.CalcSize(new GUIContent(label)).x + 12f;
                if (x + bw > right && x > x0 + pad) { x = x0 + pad; y += h + 4f; }
                if (draw)
                {
                    bool was = GUI.enabled;
                    var old = GUI.backgroundColor;
                    if (i == selected) GUI.backgroundColor = new Color(1f, 0.85f, 0.35f);
                    if (GUI.Button(new Rect(x, y, bw, h), label, buttonStyle)) Select(i);
                    GUI.backgroundColor = old;
                    GUI.enabled = was;
                }
                x += bw + 4f;
            }
            // R1178: what stands in the court at the course's end
            if (games.Count > 0)
            {
                y += h + 4f;
                if (draw) GUI.Label(new Rect(x0 + pad, y, w - 2f * pad, 22f), "<b>끝의 공간에 넣을 미니게임</b> (F9 다음 것)", style);
                y += 22f;
                x = x0 + pad;
                for (int i = -1; i < games.Count; i++)
                {
                    var root = i < 0 ? null : games[i].GetComponent<PawnRushSection>();
                    string label = i < 0 ? "비움" : root != null ? root.DisplayName : games[i].name;
                    float bw = buttonStyle.CalcSize(new GUIContent(label)).x + 12f;
                    if (x + bw > right && x > x0 + pad) { x = x0 + pad; y += h + 4f; }
                    if (draw)
                    {
                        var old = GUI.backgroundColor;
                        if (i == game) GUI.backgroundColor = new Color(1f, 0.85f, 0.35f);
                        if (GUI.Button(new Rect(x, y, bw, h), label, buttonStyle)) SelectGame(i);
                        GUI.backgroundColor = old;
                    }
                    x += bw + 4f;
                }
            }
            y += h + 8f;
            if (draw)
                GUI.Label(new Rect(x0 + pad, y, w - 2f * pad, 80f),
                    "<b>Esc</b> 누르면 마우스가 풀려서 위 버튼으로 코스를 고를 수 있어요 (10번 넘는 코스도)" +
                    "\nF8 다시 시작(새 씨앗) · F5 팀 전환 · F6 독수리 부르기(낙오자 구제)" + (SectionRelief.Given(section) ? " — <b>열림</b>" : "") +
                    "\nF12 온라인 시계(장치를 경기와 같은 큰 시계 숫자로 돌려요)" + (onlineClock ? " — <b>켜짐</b>" : "") +
                    "\nPgUp / PgDn 앞뒤 코스 · R 체크포인트 · Backspace 처음 · F1 캐릭터 비행(개발) · F4 자유 카메라", style);
            return y + 80f + pad - y0;
        }

        void OnGUI()
        {
            if (style == null) style = new GUIStyle(GUI.skin.label) { font = RuntimePanels.KoreanFont, fontSize = 14, richText = true, wordWrap = true };
            if (buttonStyle == null) buttonStyle = new GUIStyle(GUI.skin.button) { font = RuntimePanels.KoreanFont, fontSize = 13, wordWrap = false };
            float w = Mathf.Min(Screen.width - 24f, 640f);
            float height = Pass(false, 12f, 12f, w);
            panelRect = new Rect(12f, 12f, w, height);
            GUI.Box(panelRect, GUIContent.none);
            Pass(true, 12f, 12f, w);
        }

        // While the mouse is free and over the panel, its clicks are the panel's, not the camera's (which would lock the mouse again).
        void LateUpdate()
        {
            var m = Input.mousePosition;
            bool over = Cursor.lockState != CursorLockMode.Locked && panelRect.Contains(new Vector2(m.x, Screen.height - m.y));
            if (over && !GameMenu.IsOpen) { GameSettings.PointerTaken = true; pointerMine = true; }
            else if (pointerMine) { GameSettings.PointerTaken = false; pointerMine = false; }
        }
    }
}
