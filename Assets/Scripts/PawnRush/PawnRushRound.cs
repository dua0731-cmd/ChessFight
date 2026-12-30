using System;
using System.Collections.Generic;
using System.Text;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // Puts a round together (2026-11-02 user: seven sections a round, each one prefab drawn at random from
    // its slot's list): draws a prefab per slot (PawnRushSections.Choose, seeded: the host can draw and send
    // only the seed), instantiates them one after another, each section's entry on the previous one's exit,
    // and gives every section its slot, its own seed (the round's mixed with the slot) and the team size.
    // A slot with no prefab yet is skipped (the next section joins the previous one).
    //
    // Offline the round is built when the scene starts, from the clock's seed; twelve start spots go at the
    // first section's entry. Online (R508, PawnRush_Round) the match link builds it before anything starts, from the
    // match's number (PawnRushSections.MatchSeed, the same on every PC, no packet and no "last round"), and moves its
    // start to the lobby's shared go once that is known (SetStartClock): every PC then has the same sections, the same
    // seeds and the same schedules. With finishRace the round has a crown finish on the last section's goal.
    //
    // R517: between two sections a corridor (SectionCorridor, 10 m, in the look of the zone it leaves): the next section's
    // entry goes on the corridor's exit. The same on every PC (it is built from the same picks), nothing on the wire.
    [DefaultExecutionOrder(-500)]
    public sealed class PawnRushRound : MonoBehaviour
    {
        [SerializeField] PawnRushSectionSet set;
        [Tooltip("Players per team: which wings and lifts the sections open (3·4 a side: one wing).")]
        [SerializeField, Range(1, 6)] int teamSize = 6;
        [Tooltip("0: a new seed every round (offline: the clock). Otherwise always this one.")]
        [SerializeField] int seed;
        [SerializeField] bool buildOnAwake = true;
        [Tooltip("The match scene (R508): build when the scene starts unless the match link has built it already (it does so as the scene loads).")]
        [SerializeField] bool buildOnStart;
        [Tooltip("Six start spots a team at the first section's entry (the match's start places too).")]
        [SerializeField] bool startSpots = true;
        [Tooltip("The match scene (R508): a crown finish (CrownFinish) on the last section's goal - a team majority on it wins.")]
        [SerializeField] bool finishRace;

        // The previous round's picks (offline: this session), left out where a slot has another.
        static int[] lastPicks;

        readonly List<PawnRushSection> sections = new List<PawnRushSection>();
        readonly List<Transform> corridors = new List<Transform>();
        readonly List<string> skipped = new List<string>();
        GameObject holder;

        // R1149: each section's progress path and its points in the world, kept: the look through all of a section's objects cost
        // 0.2 ms a call, and in a match with bots TryProgress is asked for every pawn every frame. (Points again if it is moved.)
        sealed class Way
        {
            public ProgressPath Path;
            public int Looked = -1;     // the frame it was last looked for in
            public Matrix4x4 At;
            public readonly List<Vector3>[] World = new List<Vector3>[2];
        }

        readonly Dictionary<PawnRushSection, Way> ways = new Dictionary<PawnRushSection, Way>();

        List<Vector3> WayOf(PawnRushSection s, int team)
        {
            if (!ways.TryGetValue(s, out var way)) ways[s] = way = new Way();
            if (way.Path == null)
            {
                // (none yet, or gone: once a frame is enough)
                if (way.Looked == Time.frameCount) return null;
                way.Looked = Time.frameCount;
                way.Path = s.GetComponentInChildren<ProgressPath>(true);
                way.World[0] = way.World[1] = null;
            }
            if (way.Path == null || way.Path.Count < 2) return null;
            var at = way.Path.transform.localToWorldMatrix;
            if (way.At != at) { way.At = at; way.World[0] = way.World[1] = null; }
            int side = team == Teams.Black ? 1 : 0;
            return way.World[side] ?? (way.World[side] = way.Path.World(team));
        }

        public static PawnRushRound Current { get; private set; }
        public static event Action<PawnRushRound> Built;

        public IReadOnlyList<PawnRushSection> Sections => sections;

        // R525 (user 11-09 build test: "미니게임 즉시 클리어 치트 필요"): a team's next mini-game in course order that is not
        // done yet (its gate still shut), or null. A team cannot pass a mini-game it has not done, so this is the one its
        // players are at or running to.
        public MissionStation NextOpenStation(int team)
        {
            foreach (var section in sections)
            {
                var games = section != null ? section.GetComponent<MiniGameSection>() : null;
                if (games == null || games.Stations == null) continue;
                foreach (var station in games.Stations)
                    if (station != null && station.Team == team && station.Game != null && !station.Game.Completed) return station;
            }
            return null;
        }

        // The development cheat itself (offline F6, or the match host for whoever pressed it): that mini-game is done
        // now, as if the team had played it out (its gate opens; online the host's next state tells every PC). Only
        // where the mini-games are judged: offline, or on the match's host.
        public string CompleteNextMiniGame(int team, string who)
        {
            var station = NextOpenStation(team);
            string line = station == null
                ? $"[PawnRush] 치트(F6): {who} — {Teams.Name(team)}팀에 남은 미니게임이 없습니다"
                : $"[PawnRush] 치트(F6): {who} — {Teams.Name(team)}팀 미니게임 '{station.GetComponentInParent<PawnRushSection>()?.DisplayName}' 완료";
            if (station != null) station.Game.ForceComplete();
            Debug.Log(line);
            return line;
        }
        // The corridors between them (R517): corridor i joins Sections[i] to Sections[i + 1].
        public IReadOnlyList<Transform> Corridors => corridors;
        public IReadOnlyList<string> Skipped => skipped;
        public PawnRushSectionSet Set => set;
        public int Seed { get; private set; }
        public int TeamSize => teamSize;
        public double StartClock { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lastPicks = null;
            Current = null;
            Built = null;
        }

        void Awake()
        {
            Current = this;
            // R494 (승규 11-06 "open sect test에도 기물 물리엔진 수정 한 거 넣어주고"): a round is a Pawn Rush course, as
            // course 01 (PawnRushCourse) is (승규 님's test scene, SeoungTestCourse, was one too until it left main on 2026-11-26). While it is loaded the ragdoll
            // side (PawnRushCourseSkills) gives every pawn the Pawn Rush movement - PawnRushPhysicsParams: jump, gravity,
            // low lips, ledges, dive, getting up (seoungtest) - and the piece skills, F being the skill key.
            CourseSkills.PawnRush = true;
            CourseSkills.SkillTree = true;   // R965: the skill system, the 1st confirmed skills
            CourseSkills.RaceMetres = RaceMetres;   // R1251: the bishop's prayer
            CourseSkills.RaceWay = RaceWay;
            CourseSkills.SectionOf = RaceSection;
            if (buildOnAwake) Build(seed != 0 ? seed : Environment.TickCount);
        }

        void Start()
        {
            if (buildOnStart && holder == null) Build(seed != 0 ? seed : Environment.TickCount);
        }

        public bool HasBuilt => holder != null;

        // R730 (11-20 build test: the giant chess course stuttered as the pawns went into the library and into its chess
        // room): the round's scene has no fog, and the sections that bring their own light (the carriage yard, the Royal
        // Library, the Royal Observatory) turn a linear haze on as the camera comes in. Fog on or off is a shader keyword,
        // so at that moment every material in view wants another variant, and a Direct3D 12 player makes each one's
        // pipeline there and then. A linear fog from the round's start, too far out to be seen (3000 to 6000 m - the very
        // distances those sections fade their haze from when a scene has none), keeps the variants in use the same from
        // the loading screen on; a section's haze then only moves the distances and the colour. A fog already on is left
        // as it is.
        public const float FarFogStart = 3000f, FarFogEnd = 6000f;

        static void FarFog()
        {
            if (RenderSettings.fog) return;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = FarFogStart;
            RenderSettings.fogEndDistance = FarFogEnd;
            RenderSettings.fog = true;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            CourseSkills.PawnRush = false;
            CourseSkills.SkillTree = false;
            if (CourseSkills.RaceMetres != RaceMetres) return;   // (the next round's already)
            CourseSkills.RaceMetres = null;
            CourseSkills.RaceWay = null;
            CourseSkills.SectionOf = null;
        }

        public void Build(int roundSeed) => Build(roundSeed, ObstacleClock.Now, false);

        // A match's round (R508): the match's seed and start, and no leaving out of this PC's own last round (another PC
        // has another last round), so every PC draws the same sections.
        public void BuildForMatch(int roundSeed, double startClock) => Build(roundSeed, startClock, true);

        void Build(int roundSeed, double startClock, bool fresh)
        {
            Clear();
            if (Application.isPlaying) FarFog();
            Seed = roundSeed;
            StartClock = startClock;
            if (set == null)
            {
                Debug.LogError("[PawnRush] PawnRushRound에 구간 목록(PawnRushSections)이 없습니다.");
                return;
            }
            var prefabs = new List<GameObject>();
            var options = set.Options(prefabs);
            // R1117: the sections the room's manager picked (PawnRushCoursePicks; a draft too), pinned before the draw -
            // the entrance screen's reveal pins them alike (PawnRushCourseTable.Picks).
            PawnRushCoursePicks.Pin(options, set.RoomChoices(prefabs), PawnRushCoursePicks.Current);
            var picks = PawnRushSections.Choose(roundSeed, options, fresh ? null : lastPicks);
            // JY-audience-hall: the room's "엔딩 맵" puts one of the audience halls in the last slot.
            PawnRushSections.PinEnding(picks, options, PawnRushRules.Current.EndingMap);
            if (!fresh) lastPicks = picks;

            holder = new GameObject("Round " + roundSeed);
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var at = new Pose(transform.position, transform.rotation);
            var built = new string[picks.Length];
            var log = new StringBuilder("[PawnRush] 이번 판 구간 (씨앗 " + roundSeed + ", " + teamSize + "대" + teamSize +
                                        (PawnRushCoursePicks.Any(PawnRushCoursePicks.Current) ? ", 방이 고른 구간 " + PawnRushCoursePicks.Describe(PawnRushCoursePicks.Current) : "") + "): ");
            for (int slot = 0; slot < picks.Length; slot++)
            {
                string label = slot < set.SlotCount && set[slot] != null ? set[slot].name : "슬롯 " + (slot + 1);
                if (picks[slot] < 0)
                {
                    skipped.Add(label);
                    log.Append(slot + 1).Append(' ').Append(label).Append(" = (프리팹 없음, 건너뜀) · ");
                    continue;
                }
                var prefab = prefabs[picks[slot]];
                var go = Instantiate(prefab, holder.transform);
                go.name = (slot + 1) + " " + prefab.name;
                var section = go.GetComponent<PawnRushSection>();
                if (section == null)
                {
                    Debug.LogError("[PawnRush] " + prefab.name + "에 PawnRushSection이 없습니다. 구간 프리팹의 뿌리에 붙여 주세요.");
                    Destroy(go);
                    continue;
                }
                // R1178: a mini-game stands in the court at the end of the obstacle section before it (SectionCourt): its entry
                // right on that section's exit, no corridor between them (null keeps corridors[i] the join after sections[i]).
                var own = section.GetComponent<SectionCourt>();
                if (own != null) own.JoinRound();
                var court = sections.Count > 0 ? SectionCourt.For(sections[sections.Count - 1], section) : null;
                if (court != null)
                {
                    corridors.Add(null);
                    court.TakeIn(section);
                }
                else if (sections.Count > 0)
                {
                    var corridor = SectionCorridor.Build(holder.transform, at, sections[sections.Count - 1], section, corridors.Count + 1);
                    corridor.SetSiblingIndex(go.transform.GetSiblingIndex());   // in the hierarchy as on the way: before it
                    corridors.Add(corridor);
                    at = SectionCorridor.Exit(corridor);
                }
                section.PlaceEntryOn(at);
                section.Configure(slot, PawnRushSections.SectionSeed(roundSeed, slot), teamSize, StartClock);
                at = section.ExitWorld;
                sections.Add(section);
                built[slot] = section.DisplayName;
                log.Append(slot + 1).Append(' ').Append(label).Append(" = ").Append(section.DisplayName).Append(" · ");
            }
            if (startSpots && sections.Count > 0) StartSpots(holder.transform, sections[0]);
            holder.SetActive(true);
            // R753: the course's 3D words (signs, gate labels, station names) in the game's language.
            SignText.TranslateUnder(holder.transform);
            if (finishRace) BindFinish();
            // R652: the race music (PawnRushRoundMusic), once per round object
            if (Application.isPlaying && GetComponent<PawnRushRoundMusic>() == null) gameObject.AddComponent<PawnRushRoundMusic>();
            // R679: what the player is shown when its own pawn falls and comes back (PawnRushFallNotice)
            if (Application.isPlaying && GetComponent<PawnRushFallNotice>() == null) gameObject.AddComponent<PawnRushFallNotice>();
            // R1020: the go and this PC's new checkpoints (PawnRushRaceSounds)
            if (Application.isPlaying && GetComponent<PawnRushRaceSounds>() == null) gameObject.AddComponent<PawnRushRaceSounds>();
            // R682: the standings - this PC's rank, the course's progress strip, the ranking list (PawnRushStandingsHud)
            if (Application.isPlaying && GetComponent<PawnRushStandingsHud>() == null) gameObject.AddComponent<PawnRushStandingsHud>();
            Debug.Log(log.ToString());
            if (fresh) CheckRevealNames(roundSeed, built);
            CheckWireRange();
            CourseVeil.Begin(this);   // R1217: only the camera's place is drawn and lit
            Built?.Invoke(this);
            // R732: behind a match's loading screen, every section the round built is drawn once before the start.
            RoundPrewarm.Begin(this);
        }

        // R548: a match's entrance screen revealed this round from the course table (Resources/Loading/PawnRushCourse.txt)
        // before the scene loaded; the round itself is drawn from the section set. Both draw alike from the same seed, so
        // they name the same sections unless the table is older than the set (it is rewritten on every Play and build).
        static void CheckRevealNames(int roundSeed, string[] built)
        {
            var revealed = ChessFight.Game.PawnRushCourseNames.Table.PickNames(roundSeed, PawnRushRules.Current.EndingMap, PawnRushCoursePicks.Current);
            for (int slot = 0; slot < built.Length && slot < revealed.Length; slot++)
            {
                if ((built[slot] ?? "") == revealed[slot]) continue;
                Debug.LogWarning($"[PawnRush] 입장 화면이 공개한 {slot + 1}번 구간 '{revealed[slot]}'이 실제 판의 '{built[slot]}'과 다릅니다: " +
                                 "코스 이름표(Resources/Loading/PawnRushCourse.txt)가 구간 목록보다 오래되었습니다. " +
                                 "ChessFight/Pawn Rush/Build/Course Name Table로 다시 만들어 주세요.");
                return;
            }
        }

        // R541 (11-11 online test: participants met an unseen wall on the hall's last glass stones while the host walked
        // on): a client draws every pawn from the host's snapshots, and those carry a position only so far (WirePoint:
        // ±8388 m across, ±320 m up). Until R541 it was ±320 m every way, and a seven-section round runs to about 580 m:
        // every pawn past 320 m was drawn on that line. A round that leaves the range again says so as it is built.
        // The margins: how far a section reaches beyond its entry and exit (its wings, its upper floors).
        const float WireMarginFlat = 200f, WireMarginHeight = 60f;

        void CheckWireRange()
        {
            float flat = WirePoint.FlatRange - WireMarginFlat, height = WirePoint.HeightRange - WireMarginHeight;
            Vector3 start = transform.position;
            foreach (var section in sections)
            {
                Vector3 end = section.ExitWorld.position;
                foreach (var p in new[] { start, end })
                {
                    if (Mathf.Abs(p.x) <= flat && Mathf.Abs(p.z) <= flat && Mathf.Abs(p.y) <= height) continue;
                    Debug.LogError($"[PawnRush] 판의 '{section.DisplayName}' 구간({p.x:0}, {p.y:0}, {p.z:0} m)이 온라인 위치 범위 " +
                                   $"(가로 ±{WirePoint.FlatRange:0} m, 높이 ±{WirePoint.HeightRange:0} m)에 너무 가깝거나 밖에 있습니다. " +
                                   "참가자 화면에서는 그 너머의 말이 범위 끝에 멈춰 보입니다 (PITFALLS 38).");
                    return;
                }
                start = end;
            }
        }

        // The crown finish on this round's goal (the last section's FinishZone: the war room's).
        void BindFinish()
        {
            var finish = GetComponent<CrownFinish>();
            if (finish == null) finish = gameObject.AddComponent<CrownFinish>();
            finish.Bind(holder.transform);
        }

        public CrownFinish Finish => finishRace ? GetComponent<CrownFinish>() : null;

        // The match's shared start, once the lobby has it (R508): every section's schedules, mini-games and gates count
        // from it, the same on every PC. Before the race; the mini-games are rebuilt from it.
        public void SetStartClock(double clock)
        {
            if (Math.Abs(clock - StartClock) < 1e-6) return;
            StartClock = clock;
            foreach (var s in sections)
                if (s != null) s.Configure(s.Slot, s.Seed, teamSize, StartClock);
            // R757 (user 11-22: the mini-game signs and flags still Korean in an English match): what the sections
            // rebuilt from the shared start is new and was not in the first sweep.
            SignText.TranslateUnder(transform);
        }

        // Six spots a team in two rows across the first section's entry, facing the way on.
        void StartSpots(Transform parent, PawnRushSection first)
        {
            var entry = first.EntryWorld;
            var rows = StartRows(first.Id);
            for (int team = 0; team < 2; team++)
            {
                int index = 0;
                foreach (float row in rows)
                    foreach (float x in new[] { 1.5f, 3f, 4.5f })
                    {
                        var spot = new GameObject("Start " + Teams.Name(team) + " " + index);
                        spot.transform.SetParent(parent, false);
                        spot.transform.SetPositionAndRotation(entry.position + entry.rotation * new Vector3(team == Teams.White ? -x : x, 0f, row),
                                                              entry.rotation);
                        spot.AddComponent<SpawnPoint>().Configure(index++, team);
                    }
            }
        }

        // R1149: the two rows' metres in from the entry. 8 and 4 stood eight of the twelve inside something in the two first
        // sections whose building begins that near: the Knight Stables' south wall (from 4 m in; the two bots that stood there
        // from the go to the end on 12-22) and the Rook Rampart's siege ramp (from 2.5 m) and outer gate (from 4.5 m). A table,
        // not a look round: every PC and the bots' runs stand the pawns alike.
        static float[] StartRows(string id) => id == KnightStablesSection.Id ? new[] { 2.6f, .6f }
            : id == RookRampartSection.Id ? new[] { 1.8f, -.2f } : new[] { 8f, 4f };

        // The team size changed (the playtest's key): every section switches its wings and lifts.
        public void SetTeamSize(int size)
        {
            teamSize = Mathf.Clamp(size, 1, 6);
            foreach (var s in sections)
                if (s != null) s.Configure(s.Slot, s.Seed, teamSize, StartClock);
            SignText.TranslateUnder(transform);   // R757: as SetStartClock
        }

        public void Clear()
        {
            sections.Clear();
            corridors.Clear();
            skipped.Clear();
            ways.Clear();
            if (holder == null) return;
            if (Application.isPlaying) Destroy(holder);
            else DestroyImmediate(holder);
            holder = null;
        }

        // The section a world point is in (the nearest whose beats hold it), or null.
        public PawnRushSection SectionAt(Vector3 world, out string beat)
        {
            foreach (var s in sections)
            {
                if (s == null) continue;
                beat = s.BeatAt(world);
                if (beat != null) return s;
            }
            beat = null;
            return null;
        }

        // Keep the same section/corridor precedence for standings and bot steering. The latter
        // already has the team's world path and only needs to know which one to follow.
        public bool TryLocate(Vector3 world, out int section, out bool inCorridor)
        {
            inCorridor = false;
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                if (s == null || s.BeatAt(world) == null) continue;
                section = i;
                return true;
            }
            for (int i = 0; i < corridors.Count; i++)
            {
                if (corridors[i] == null || !SectionCorridor.Holds(corridors[i], world)) continue;
                section = i;
                inCorridor = true;
                return true;
            }
            section = -1;
            return false;
        }

        // R786 (끼었을 때 되돌아가기, StuckWatch.Back): how far along the round a world point is, for one team - the index
        // of its section and the metres along that section's ProgressPath (else from its entry towards its exit, as the
        // standings measure it); in the corridor after section i, the end of section i. miniGame: a mini-game's room.
        // False: outside every section and corridor.
        public bool TryProgress(Vector3 world, int team, out int section, out float metres, out bool miniGame)
        {
            miniGame = false;
            metres = 0f;
            if (!TryLocate(world, out section, out bool corridor)) return false;
            if (corridor) metres = float.MaxValue;
            else
            {
                var s = sections[section];
                miniGame = s.Kind == PawnRushSection.SlotKind.MiniGame || s.GetComponent<MiniGameSection>() != null;
                var way = WayOf(s, team);
                if (way != null) metres = ProgressPath.Along(way, world, out _);
                else
                {
                    Vector3 a = s.EntryWorld.position, ab = s.ExitWorld.position - a;
                    metres = ab.sqrMagnitude > .01f ? Mathf.Max(0f, Vector3.Dot(world - a, ab) / ab.magnitude) : 0f;
                }
            }
            return true;
        }

        // R1251 (the bishop's prayer, through CourseSkills): the section a point is in - the corridor after a section counts to it,
        // off the course the one whose line from entry to exit is nearest -, how far along the whole round it is for a team (m, the
        // sections one after the other) and the way the race goes there.
        int RaceSection(Vector3 world)
        {
            if (TryLocate(world, out int at, out _)) return at;
            float best = float.MaxValue;
            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i] == null) continue;
                Vector3 a = sections[i].EntryWorld.position, ab = sections[i].ExitWorld.position - a;
                float t = ab.sqrMagnitude > .01f ? Mathf.Clamp01(Vector3.Dot(world - a, ab) / ab.sqrMagnitude) : 0f, d = (a + ab * t - world).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                at = i;
            }
            return at;
        }

        float RaceMetres(Vector3 world, int team)
        {
            int at = RaceSection(world);
            if (at < 0) return world.z;
            float before = 0f;
            for (int i = 0; i < at; i++) before += RaceLength(sections[i], team);
            float whole = RaceLength(sections[at], team);
            return before + (TryProgress(world, team, out _, out float metres, out _) ? Mathf.Min(metres, whole) : 0f);
        }

        float RaceLength(PawnRushSection s, int team)
        {
            if (s == null) return 0f;
            var way = WayOf(s, team);
            return way != null ? ProgressPath.Length(way) : Vector3.Distance(s.EntryWorld.position, s.ExitWorld.position);
        }

        Vector3 RaceWay(Vector3 world, int team)
        {
            int at = RaceSection(world);
            if (at < 0) return Vector3.zero;
            var s = sections[at];
            Vector3 on = s.ExitWorld.position - s.EntryWorld.position;
            if (TryLocate(world, out _, out bool corridor) && corridor)
            {
                if (at + 1 < sections.Count && sections[at + 1] != null) on = sections[at + 1].EntryWorld.position - s.ExitWorld.position;
            }
            else
            {
                var way = WayOf(s, team);
                if (way != null)
                {
                    ProgressPath.Along(way, world, out int leg);
                    on = way[leg + 1] - way[leg];
                }
            }
            on.y = 0f;
            return on.sqrMagnitude > .01f ? on.normalized : Vector3.zero;
        }

        // Is a world point in one of the corridors between the sections (R517).
        public bool InCorridor(Vector3 world)
        {
            foreach (var c in corridors)
                if (SectionCorridor.Holds(c, world)) return true;
            return false;
        }
    }
}
