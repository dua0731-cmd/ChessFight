using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// R1259 (dy, 2026-12-30 and 31; 폰 러쉬 추가판 only): who is helped, and when. dy's own rule of 12-31 05:15: "어느 팀이든 처음 엔딩 구간에
    /// 도착한 사람이 나올 때 엔드게임이라는 버프를 골인 지점에 도착하지 못한 모든 유저들에게 줘. 내가 플레이했던 버전과 같은 적당한 버프야. 그 중에서도 격차가 일정
    /// 기준 이상으로 심하게 벌어진 폰 유저는 7랭크의 폰이라는 버프를 줘. 그게 내가 말했던 엄청 센 버프야. 그리고 그 사람은 마지막에 거인까지 될 수 있는 거야."
    ///
    /// So the moment the first of all comes into the throne room:
    ///   - everybody who is not in it yet, promoted or not, has 엔드게임 until it is;
    ///   - a pawn that is Far metres behind or more is the pawn on the 7th rank instead: the farther behind, the faster. In the throne room it is
    ///     the giant (the pawn that refused its promotion): the farther behind it was, the bigger. Not a whole cluster of them (dy, 04:52: "꼴등
    ///     군집에서 다 그걸 쓰고 달려가는 건 아닌 것 같아"): the farthest two of a team at most, and of the bots the last one of a team without such
    ///     a person.
    /// One that is promoted on its way has 엔드게임 instead, and is no giant: a promoted one has its stronger skills. Judged where the match is
    /// simulated; every PC measures for its own screen (LateHelp). The room may do more for those who cannot come in time
    /// (PawnRushRules.Late): they are fetched to the door, or the crown waits.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class LateHelpRule : MonoBehaviour
    {
        // m behind the first of all, as it comes in: the 7th rank, and where the giant is at its biggest
        const float Far = 100f, Farthest = 200f;
        const int PeopleATeam = 2, BotsATeam = 1;
        // times its own speed (a sprint is 3.6 m/s), at Far, the most, and more for each metre behind: 100 m take some ten seconds, 200 m some
        // fourteen, 325 m (the longest last course) eighteen. A match may be over twelve to twenty seconds after the first one is in.
        const float PaceLeast = 3f, PaceMost = 5f, PaceAMetre = .012f;
        const float GiantLeast = 8f, GiantMost = 14f;        // times a pawn's size
        const float LeastSeconds = 15f, MostSeconds = 19f;

        const float FetchAfter = 10f, FetchFar = 35f;        // LateFetch: s after the first one, whoever has more m than this still to go...
        const float FetchLast = 20f, FetchNear = 6f;         // ...and from then on whoever is not in
        const float FetchEvery = 1.2f;                       // s between two
        const float WaitFor = 45f;                           // LateWait: s after the first one, while a pawn on the 7th rank is still on its way...
        const float GiantsTurn = 7f;                         // ...and s after each that comes in: whoever stands on the platform would win in that very instant

        // Behind: m still to go, as the first of all came in (until then: now)
        sealed class Late { public float Behind, NotBefore; public bool In, Big, Tried, Fetched, Giant; }

        // "승격 안 한 폰 유저만" (dy, 12-30 21:45): the 7th rank and the giant.
        static bool StillPawn(CrownFinish.Runner r) => !(r.Driver is IPromotable p) || p.Piece == PieceKind.Pawn;

        static LateHelpRule current;

        CrownFinish finish;
        PawnRushRound round;
        PawnRushSection hall;
        float lookAt, firstIn = -1f, lookedAt, fetchAt, giantAt = -100f;
        int fetched;
        readonly Dictionary<CrownFinish.Runner, Late> known = new Dictionary<CrownFinish.Runner, Late>();
        readonly Dictionary<PawnRushSection, List<Vector3>[]> ways = new Dictionary<PawnRushSection, List<Vector3>[]>();
        readonly List<CrownFinish.Runner> farthest = new List<CrownFinish.Runner>();
        readonly List<Vector3>[] whole = new List<Vector3>[2];

        /// <summary>For the tests: nobody has come in yet.</summary>
        public void Restart()
        {
            firstIn = -1f;
            lookedAt = fetchAt = 0f;
            giantAt = -100f;
            fetched = 0;
            known.Clear();
        }

        void Awake()
        {
            finish = GetComponent<CrownFinish>();
            current = this;
            LateHelp.ToGo = ToGo;
            LateHelp.Way = WholeWay;
            LateHelp.CrownWaits = () => CrownWaits;
        }

        void OnDestroy()
        {
            if (hall != null && LateHelp.Hall == hall.transform) LateHelp.Hall = null;
            if (current != this) return;
            current = null;
            LateHelp.ToGo = null;
            LateHelp.Way = null;
            LateHelp.CrownWaits = null;
        }

        void FindHall()
        {
            if (hall != null && hall.isActiveAndEnabled || Time.time < lookAt) return;
            lookAt = Time.time + 1f;
            hall = null;
            foreach (var s in FindObjectsByType<PawnRushSection>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (s.Kind == PawnRushSection.SlotKind.Final) hall = s;
            if (hall == null) return;
            round = FindFirstObjectByType<PawnRushRound>();
            ways.Clear();
            whole[0] = whole[1] = null;
            Restart();
            Bounds box = default;
            bool any = false;
            foreach (var beat in hall.Beats)
            {
                var b = new Bounds();
                b.SetMinMax(beat.min, beat.max);
                if (!any) box = b; else box.Encapsulate(b);
                any = true;
            }
            if (!any) box = new Bounds(new Vector3(0f, 12f, 25f), new Vector3(24f, 40f, 50f));
            // The beats' boxes stand a metre out of the walls.
            box.SetMinMax(new Vector3(box.min.x + 1f, box.min.y, Mathf.Max(box.min.z, hall.EntryLocal.position.z) + 1.6f), new Vector3(box.max.x - 1f, box.max.y, box.max.z - 2.6f));
            LateHelp.Hall = hall.transform;
            LateHelp.HallBox = box;
        }

        // ------------------------------------------------------------------ trying it (the team's builds)

        /// <summary>The giant without a race, to try it: as one that came very late.</summary>
        public static void Try(ICharacterDriver driver)
        {
            if (!PawnRushPlus.On || driver == null || LateHelp.Giant == null) return;
            LateHelp.Help?.Invoke(driver, LateHelp.NoHelp);
            LateHelp.Giant(driver, 13f, 18f);
        }

        /// <summary>The 7th rank without being behind, to try it (again: off). It runs on into the throne room and is the giant there.</summary>
        public static void TrySeventh(ICharacterDriver driver, float pace = 3.2f)
        {
            if (!PawnRushPlus.On || driver == null || LateHelp.Help == null || driver is IPromotable p && p.Piece != PieceKind.Pawn) return;
            bool on = LateHelp.HelpOf(driver) != LateHelp.SeventhRank;
            if (current != null && current.finish != null)
                foreach (var r in current.finish.Runners)
                {
                    if (!ReferenceEquals(r.Driver, driver)) continue;
                    var late = current.Of(r);
                    late.Tried = late.Big = on;
                    late.Behind = on ? Farthest : 0f;
                }
            LateHelp.Help(driver, on ? LateHelp.SeventhRank : LateHelp.NoHelp);
            if (on) LateHelp.Pace(driver, pace);
        }

        // Ctrl + F11 (F11 alone is the fake line, SteamPawnRushLink.Line.cs), where this PC simulates its own piece (alone, the host): on the course the 7th rank, on or off; in the throne room the giant.
        void Update()
        {
            if (!PawnRushPlus.On || hall == null || !TestSwitch.TeamBuild(Debug.isDebugBuild) || !LegacyKeys.Down(KeyCode.F11) || ChatBox.KeysHeld) return;
            if (!Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl)) return;
            var me = MiniGameBase.LocalDriver;
            var body = me is Object o && o == null ? null : me?.FollowTarget;
            if (body == null) return;
            if (Inside(body.position)) Try(me); else TrySeventh(me);
        }

        // ------------------------------------------------------------------ the match

        void FixedUpdate()
        {
            if (!PawnRushPlus.On || finish == null) return;
            FindHall();
            if (hall == null || finish.Winner != PawnRushFinish.None) return;
            bool judge = finish.Authority && LateHelp.Help != null && LateHelp.Giant != null, look = Time.time >= lookedAt;
            if (look) lookedAt = Time.time + .25f;
            foreach (var r in finish.Runners)
            {
                var body = Body(r);
                if (body == null) continue;
                var late = Of(r);
                if (late.In) continue;
                if (!Inside(body.position))
                {
                    // (known all the while: at the moment it counts somebody may be in the air, or in an eagle's claws over the course)
                    if (look && firstIn < 0f && round != null && round.HasBuilt && round.TryLocate(body.position, out int here, out bool corridor))
                        late.Behind = Left(r.Team, body.position, here, corridor);
                    continue;
                }
                late.In = true;
                if (firstIn < 0f) First(r, judge);
                if (judge) ComesIn(r, late);
            }
            if (firstIn < 0f) return;
            float since = Time.time - firstIn;
            if (judge && look) foreach (var r in finish.Runners) if (Body(r) != null && !Of(r).In) Helped(r, Of(r));
            if (judge) Fetch(since);
            Giants();
        }

        static Transform Body(CrownFinish.Runner r) =>
            r == null || r.Team != Teams.White && r.Team != Teams.Black || r.Driver is Object o && o == null ? null : r.Driver?.FollowTarget;

        Late Of(CrownFinish.Runner r)
        {
            if (!known.TryGetValue(r, out var late)) known[r] = late = new Late();
            return late;
        }

        /// <summary>The first of all is in: how far is everyone else, and who is so far behind that it is on the 7th rank?</summary>
        void First(CrownFinish.Runner first, bool judge)
        {
            firstIn = Time.time;
            foreach (var r in finish.Runners)
            {
                var body = Body(r);
                if (body == null || r == first) continue;
                var late = Of(r);
                if (!late.In && late.Behind <= 0f) late.Behind = Vector3.Distance(body.position, hall.EntryWorld.position);
            }
            if (!judge) return;
            Debug.Log($"[PawnRush] 알현실 첫 도착: {first.Name}. 못 온 기물은 모두 엔드게임");
            Farthests(Teams.White);
            Farthests(Teams.Black);
        }

        void Farthests(int team)
        {
            farthest.Clear();
            foreach (var r in finish.Runners)
                if (Body(r) != null && r.Team == team && StillPawn(r) && !Of(r).In && Of(r).Behind >= Far) farthest.Add(r);
            // (the people first, then the farthest)
            farthest.Sort((a, b) => a.Counts != b.Counts ? (a.Counts ? -1 : 1) : Of(b).Behind.CompareTo(Of(a).Behind));
            int people = 0, bots = 0;
            foreach (var r in farthest)
            {
                if (r.Counts ? people >= PeopleATeam : people + bots >= BotsATeam) continue;
                if (r.Counts) people++; else bots++;
                Of(r).Big = true;
            }
        }

        /// <summary>One still out there has what is due to it.</summary>
        void Helped(CrownFinish.Runner r, Late late)
        {
            int has = LateHelp.HelpOf(r.Driver);
            late.Big |= has == LateHelp.SeventhRank;   // (this PC has just taken the match over)
            if (late.Big && !StillPawn(r)) late.Big = late.Tried = false;
            int gets = late.Big ? LateHelp.SeventhRank : LateHelp.EndGame;
            if (gets != has)
            {
                Debug.Log($"[PawnRush] {(late.Big ? "7랭크의 폰" : "엔드게임")}: {r.Name}, {late.Behind:0} m 뒤");
                LateHelp.Help(r.Driver, gets);
            }
            if (late.Big && !late.Tried) LateHelp.Pace(r.Driver, Mathf.Min(PaceMost, PaceLeast + PaceAMetre * (late.Behind - Far)));
        }

        /// <summary>One comes into the throne room: no more help, and the pawn on the 7th rank is the giant.</summary>
        void ComesIn(CrownFinish.Runner r, Late late)
        {
            bool big = late.Big || LateHelp.HelpOf(r.Driver) == LateHelp.SeventhRank;
            if (LateHelp.HelpOf(r.Driver) != LateHelp.NoHelp) LateHelp.Help(r.Driver, LateHelp.NoHelp);
            if (big) HallIsItsPlace(r);
            if (!big || !StillPawn(r)) return;
            float k = Mathf.InverseLerp(Far, Farthest, late.Behind);
            Debug.Log($"[PawnRush] 승격을 거부한 폰: {r.Name}, 첫 도착 {Time.time - firstIn:0.0}초 뒤, {late.Behind:0} m 뒤처졌음, {Mathf.Lerp(GiantLeast, GiantMost, k):0.0}배");
            LateHelp.Giant(r.Driver, Mathf.Lerp(GiantLeast, GiantMost, k), Mathf.Lerp(LeastSeconds, MostSeconds, k));
        }

        /// <summary>Every PC: when the last of them became a giant (LateWait).</summary>
        void Giants()
        {
            if (LateHelp.IsGiant == null) return;
            foreach (var r in finish.Runners)
            {
                if (Body(r) == null) continue;
                var late = Of(r);
                bool giant = LateHelp.IsGiant(r.Driver);
                if (giant && !late.Giant) giantAt = Time.time;
                late.Giant = giant;
            }
        }

        // ------------------------------------------------------------------ what more the room does for them (PawnRushRules.Late)

        /// <summary>LateFetch: the farthest pawn is put at the throne room's door, one after another, the people before the bots.</summary>
        void Fetch(float since)
        {
            if (PawnRushRules.Current.Late != PawnRushRules.LateFetch || since < FetchAfter || Time.time < fetchAt || LateHelp.Fetch == null) return;
            CrownFinish.Runner who = null;
            Late his = null;
            float most = 0f, metres = 0f;
            foreach (var r in finish.Runners)
            {
                var body = Body(r);
                if (body == null || !StillPawn(r)) continue;
                var late = Of(r);
                if (late.In || late.Fetched || Time.time < late.NotBefore) continue;
                float left = Remaining(r.Team, body.position), rank = left + (r.Counts ? 10000f : 0f);
                if (left < (since < FetchLast ? FetchFar : FetchNear) || rank <= most) continue;
                most = rank;
                metres = left;
                who = r;
                his = late;
            }
            if (who == null) return;
            his.NotBefore = Time.time + 1f;
            var door = hall.EntryWorld;
            // A step inside: in the middle, then left and right of it.
            Vector3 at = door.position + door.rotation * new Vector3(fetched % 3 == 0 ? 0f : fetched % 3 == 1 ? -2.6f : 2.6f, 0f, 1.6f);
            if (!LateHelp.Fetch(who.Driver, FreeSpot.Near(at, who.Driver), door.rotation)) return;   // (something carries it: again in a second)
            his.Fetched = true;
            fetched++;
            fetchAt = Time.time + FetchEvery;
            Debug.Log($"[PawnRush] 알현실 문 앞으로 데려옴: {who.Name}, {metres:0} m 남았었음, 첫 도착 {since:0.0}초 뒤");
            HallIsItsPlace(who);
        }

        /// <summary>A fall comes back to the hall from now on, not to where it was before (it has touched no checkpoint on the way).</summary>
        void HallIsItsPlace(CrownFinish.Runner r)
        {
            Checkpoint first = null;
            foreach (var spots in hall.GetComponentsInChildren<CourseCheckpoint>(true))
                if ((spots.Shared || spots.Team == r.Team) && spots.TryGetComponent(out Checkpoint c) && (first == null || c.Order < first.Order)) first = c;
            Checkpoint.Report(r.Driver, first);
        }

        /// <summary>LateWait: seconds the crown still cannot be taken, while a pawn on the 7th rank is on its way or has just come in; 0: it can. The
        /// same on every PC.</summary>
        public float CrownWaits
        {
            get
            {
                if (!PawnRushPlus.On || PawnRushRules.Current.Late != PawnRushRules.LateWait || firstIn < 0f || LateHelp.HelpOf == null) return 0f;
                float left = WaitFor - (Time.time - firstIn), turn = Mathf.Max(0f, GiantsTurn - (Time.time - giantAt));
                if (left > turn)
                    foreach (var r in finish.Runners) if (Body(r) != null && LateHelp.HelpOf(r.Driver) == LateHelp.SeventhRank) return left;
                return turn;
            }
        }

        // ------------------------------------------------------------------ measuring the way

        bool Inside(Vector3 at)
        {
            Vector3 l = hall.transform.InverseTransformPoint(at), door = hall.EntryLocal.position;
            var box = LateHelp.HallBox;
            return l.z > door.z + .4f && l.z < box.max.z + 6f && l.x > box.min.x - 3f && l.x < box.max.x + 3f && l.y > door.y - 9f && l.y < box.max.y + 2f;
        }

        /// <summary>Metres of the way still to go to the throne room's door (off the course: straight there).</summary>
        float Remaining(int team, Vector3 at) =>
            round != null && round.HasBuilt && round.TryLocate(at, out int here, out bool corridor) ? Left(team, at, here, corridor) : Vector3.Distance(at, hall.EntryWorld.position);

        /// <summary>The same for a player's own screen: below 0 where it is not known.</summary>
        float ToGo(int team, Vector3 at)
        {
            if (hall == null || round == null || !round.HasBuilt) return -1f;
            if (Inside(at)) return 0f;
            return round.TryLocate(at, out int here, out bool corridor) ? Left(team, at, here, corridor) : -1f;
        }

        float Left(int team, Vector3 at, int here, bool corridor)
        {
            float straight = Vector3.Distance(at, hall.EntryWorld.position), left = 0f;
            for (int i = here; i < round.Sections.Count; i++)
            {
                var s = round.Sections[i];
                if (s == hall) break;
                if (s == null || i == here && corridor) continue;
                var way = Way(s, team);
                if (way == null) left += i == here ? Vector3.Distance(at, s.ExitWorld.position) : 40f;
                else left += ProgressPath.Length(way) - (i == here ? ProgressPath.Along(way, at, out _) : 0f);
            }
            return Mathf.Max(left, straight);
        }

        /// <summary>A team's way through the whole round: every section's own, straight from one to the next (the passages are straight, a mini-game
        /// is crossed from door to door), and into the throne room.</summary>
        IReadOnlyList<Vector3> WholeWay(int team)
        {
            if (hall == null || round == null || !round.HasBuilt) return null;
            int side = team == Teams.Black ? 1 : 0;
            if (whole[side] != null) return whole[side];
            var all = new List<Vector3>();
            foreach (var s in round.Sections)
            {
                if (s == null) continue;
                if (s == hall) break;
                var way = Way(s, team);
                if (way != null) { all.AddRange(way); continue; }
                all.Add(s.EntryWorld.position);
                all.Add(s.ExitWorld.position);
            }
            var door = hall.EntryWorld;
            all.Add(door.position);
            all.Add(door.position + door.rotation * Vector3.forward * 5f);
            return whole[side] = all;
        }

        List<Vector3> Way(PawnRushSection s, int team)
        {
            if (!ways.TryGetValue(s, out var both))
            {
                var path = s.GetComponentInChildren<ProgressPath>(true);
                ways[s] = both = path == null || path.Count < 2 ? null : new[] { path.World(Teams.White), path.World(Teams.Black) };
            }
            return both?[team == Teams.Black ? 1 : 0];
        }
    }
}
