using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// R1259 (dy, 2026-12-30; 폰 러쉬 추가판 only): who is helped, and when. The moment the first of all comes into the last section (the
    /// throne room), whoever is far behind and still a pawn becomes the pawn on the 7th rank; whoever is still out there a while later
    /// too. Coming in, each of them turns into the pawn that refused its promotion - the farther behind it was, the bigger. One that was
    /// promoted, before or on its way there, has its stronger skills instead. Judged where the match is simulated; every PC tells the
    /// camera where the hall is and its own screen how far the door still is (LateHelp).
    ///
    /// dy 2026-12-31, after a match that was over 23 s after the first one came in, with dy still 153 m behind: the room says what more is
    /// done for one that cannot come in time (PawnRushRules.Late) - nothing; it is fetched to the door; the crown waits; the buff comes
    /// already as the first of all is in the last course.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class LateHelpRule : MonoBehaviour
    {
        const float Behind = 24f;                    // m of the way still to go, as the first comes in
        const float StillOut = 7f;                   // s after that: whoever is not in yet
        const float FetchAfter = LateHelp.FetchAfter, FetchFar = LateHelp.FetchFar;   // LateFetch: s after the first one, whoever has more m than this still to go...
        const float FetchLast = 20f, FetchNear = 6f;     // ...and from then on whoever is not in
        const float FetchEvery = 1.2f, FetchedLeast = .25f;   // s between two; how big a fetched one is at least (0 the smallest giant, 1 the biggest)
        const float WaitFor = 45f;                   // LateWait: s after the first one, while one of those behind is still on its way...
        const float GiantsTurn = 7f;                 // ...and s after each that comes in: whoever stands on the platform would win in that very instant
        const float CaughtUp = 8f;                   // LateEarly: m behind the first of all, the buff goes again
        const float GiantFrom = LateHelp.GiantFrom, GiantFull = 140f;   // m behind: the smallest giant, the biggest (nearer: the buff alone)
        const float LateFrom = LateHelp.LateFrom, LateFull = 34f;       // or s after the first one
        const float Least = 8f, Most = 14f;          // times a pawn's size
        const float LeastSeconds = 15f, MostSeconds = 19f;

        // Whom it helps (dy, 12-30 21:45: "승격 안 한 폰 유저만", a promoted one has its stronger skills): true = every piece again.
        static readonly bool BuffForPromoted = false, GiantForPromoted = false;

        sealed class Late { public float Behind, NotBefore; public bool Is, Seventh, In, Fetched, Giant; }

        static bool StillPawn(CrownFinish.Runner r) => !(r.Driver is IPromotable p) || p.Piece == PieceKind.Pawn;

        // Of the bots only the last of each team is helped (Claude, 2026-12-31): with them all a whole bot match had eight giants of twelve
        // at once, and dy's giant is one of a kind. White's, black's.
        readonly CrownFinish.Runner[] lastBot = new CrownFinish.Runner[2];

        static LateHelpRule current;

        CrownFinish finish;
        PawnRushRound round;
        PawnRushSection hall;
        float lookAt, firstIn = -1f, fetchAt, earlyAt, giantAt = -100f;
        bool early;
        int fetched;
        readonly Dictionary<CrownFinish.Runner, Late> known = new Dictionary<CrownFinish.Runner, Late>();
        readonly Dictionary<ProgressPath, List<Vector3>[]> paths = new Dictionary<ProgressPath, List<Vector3>[]>();

        /// <summary>For the tests: nobody has come in yet.</summary>
        public void Restart()
        {
            firstIn = -1f;
            fetchAt = earlyAt = 0f;
            giantAt = -100f;
            early = false;
            fetched = 0;
            lastBot[0] = lastBot[1] = null;
            known.Clear();
        }

        void Awake()
        {
            finish = GetComponent<CrownFinish>();
            current = this;
            LateHelp.ToGo = ToGo;
            LateHelp.SinceFirst = () => firstIn < 0f ? -1f : Time.time - firstIn;
            LateHelp.CrownWaits = () => CrownWaits;
        }

        void OnDestroy()
        {
            if (hall != null && LateHelp.Hall == hall.transform) LateHelp.Hall = null;
            if (current != this) return;
            current = null;
            LateHelp.ToGo = null;
            LateHelp.SinceFirst = LateHelp.CrownWaits = null;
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
            paths.Clear();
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

        /// <summary>The giant without a race, to try it: as one that came very late.</summary>
        public static void Try(ICharacterDriver driver)
        {
            if (!PawnRushPlus.On || driver == null || LateHelp.Giant == null) return;
            LateHelp.Seventh?.Invoke(driver, false);
            LateHelp.Giant(driver, 13f, 18f);
        }

        // The team's builds: F11 in the throne room makes this PC's own piece the giant, where this PC simulates it (alone, the host).
        void Update()
        {
            if (!PawnRushPlus.On || hall == null || !TestSwitch.TeamBuild(Debug.isDebugBuild) || !LegacyKeys.Down(KeyCode.F11) || ChatBox.KeysHeld) return;
            var me = MiniGameBase.LocalDriver;
            var body = me is Object o && o == null ? null : me?.FollowTarget;
            if (body != null && Inside(body.position)) Try(me);
        }

        void FixedUpdate()
        {
            if (!PawnRushPlus.On || finish == null) return;
            FindHall();
            if (hall == null || finish.Winner != PawnRushFinish.None) return;
            if (!finish.Authority) { Watch(); return; }
            if (LateHelp.Seventh == null || LateHelp.Giant == null) return;
            if (firstIn < 0f && PawnRushRules.Current.Late == PawnRushRules.LateEarly) Early();
            foreach (var r in finish.Runners)
            {
                var body = Body(r);
                if (body == null) continue;
                var late = Of(r);
                if (late.In) continue;
                bool inside = Inside(body.position);
                if (firstIn < 0f)
                {
                    if (!inside) continue;
                    late.In = true;
                    Buff(r, late, false);   // (LateEarly: it was behind, and is the first of all now)
                    First(r);
                    continue;
                }
                float since = Time.time - firstIn;
                if (!inside)
                {
                    if (!late.Is && since > StillOut && Remaining(r.Team, body.position) > 6f)
                    {
                        late.Is = true;
                        if (!r.Counts && lastBot[Side(r.Team)] == null) lastBot[Side(r.Team)] = r;
                    }
                    Buff(r, late, late.Is && Helped(r) && (BuffForPromoted || StillPawn(r)));   // (off again when it is promoted on its way)
                    continue;
                }
                late.In = true;
                Buff(r, late, false);
                if (!late.Is || !Helped(r) || !GiantForPromoted && !StillPawn(r)) continue;
                float k = Mathf.Max(Mathf.InverseLerp(GiantFrom, GiantFull, late.Behind), Mathf.InverseLerp(LateFrom, LateFull, since), late.Fetched ? FetchedLeast : 0f);
                if (k <= 0f) continue;   // (dy, 12-30 19:51: one only a little late has the buff alone)
                Debug.Log($"[PawnRush] 승격을 거부한 폰: {r.Name}, 첫 도착 {since:0.0}초 뒤, {late.Behind:0} m 뒤처졌음, {Mathf.Lerp(Least, Most, k):0.0}배");
                LateHelp.Giant(r.Driver, Mathf.Lerp(Least, Most, k), Mathf.Lerp(LeastSeconds, MostSeconds, k));
            }
            if (firstIn >= 0f) Fetch(Time.time - firstIn);
            Giants();
        }

        static Transform Body(CrownFinish.Runner r) =>
            r == null || r.Team != Teams.White && r.Team != Teams.Black || r.Driver is Object o && o == null ? null : r.Driver?.FollowTarget;

        static int Side(int team) => team == Teams.Black ? 1 : 0;

        bool Helped(CrownFinish.Runner r) => r.Counts || lastBot[Side(r.Team)] == r;

        /// <summary>The farthest behind of each team's bots; one picked before stays while it is behind.</summary>
        void PickBots()
        {
            for (int side = 0; side < 2; side++)
            {
                if (lastBot[side] != null && Of(lastBot[side]).Is) continue;
                lastBot[side] = null;
                float most = 0f;
                foreach (var r in finish.Runners)
                {
                    if (Body(r) == null || r.Counts || Side(r.Team) != side || !StillPawn(r)) continue;
                    var late = Of(r);
                    if (!late.Is || late.In || late.Behind <= most) continue;
                    most = late.Behind;
                    lastBot[side] = r;
                }
            }
        }

        Late Of(CrownFinish.Runner r)
        {
            if (!known.TryGetValue(r, out var late)) known[r] = late = new Late();
            return late;
        }

        /// <summary>A PC that does not judge: when the first of all came in, for its own screen (and in case it has to judge later).</summary>
        void Watch()
        {
            Giants();
            if (firstIn >= 0f) return;
            foreach (var r in finish.Runners)
            {
                var body = Body(r);
                if (body == null || !Inside(body.position)) continue;
                firstIn = Time.time;
                return;
            }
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

        /// <summary>The first of all is in: how far is everyone else?</summary>
        void First(CrownFinish.Runner first)
        {
            firstIn = Time.time;
            Debug.Log($"[PawnRush] 알현실 첫 도착: {first.Name}");
            foreach (var r in finish.Runners)
            {
                var body = r == first ? null : Body(r);
                if (body == null) continue;
                var late = Of(r);
                if (Inside(body.position)) { late.In = true; Buff(r, late, false); continue; }
                late.Behind = Remaining(r.Team, body.position);
                late.Is = late.Behind > (late.Is ? CaughtUp : Behind);
            }
            PickBots();
        }

        // ------------------------------------------------------------------ what more the room does for them (PawnRushRules.Late)

        /// <summary>LateFetch: the farthest of them is put at the throne room's door, one after another, the people before the bots; the next step it
        /// is inside and the giant.</summary>
        void Fetch(float since)
        {
            if (PawnRushRules.Current.Late != PawnRushRules.LateFetch || since < FetchAfter || Time.time < fetchAt || LateHelp.Fetch == null) return;
            CrownFinish.Runner who = null;
            Late his = null;
            float most = 0f, metres = 0f;
            foreach (var r in finish.Runners)
            {
                var body = Body(r);
                if (body == null || !Helped(r) || !StillPawn(r)) continue;
                var late = Of(r);
                if (late.In || late.Fetched || !late.Is || Time.time < late.NotBefore) continue;
                float left = Remaining(r.Team, body.position), rank = left + (r.Counts ? 1000f : 0f);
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
            // A fall from there comes back to the hall, not to where it was.
            Checkpoint first = null;
            foreach (var spots in hall.GetComponentsInChildren<CourseCheckpoint>(true))
                if ((spots.Shared || spots.Team == who.Team) && spots.TryGetComponent(out Checkpoint c) && (first == null || c.Order < first.Order)) first = c;
            Checkpoint.Report(who.Driver, first);
        }

        /// <summary>LateWait: seconds the crown still cannot be taken, while one of those behind is on its way or has just come in; 0: it can. The
        /// same on every PC.</summary>
        public float CrownWaits
        {
            get
            {
                if (!PawnRushPlus.On || PawnRushRules.Current.Late != PawnRushRules.LateWait || firstIn < 0f || LateHelp.IsSeventh == null) return 0f;
                float left = WaitFor - (Time.time - firstIn), turn = Mathf.Max(0f, GiantsTurn - (Time.time - giantAt));
                if (left > turn)
                    foreach (var r in finish.Runners) if (Body(r) != null && LateHelp.IsSeventh(r.Driver)) return left;
                return turn;
            }
        }

        /// <summary>LateEarly: from when the first of all is in the last course on, whoever is far behind it has the buff until it has caught up.</summary>
        void Early()
        {
            if (Time.time < earlyAt || round == null || !round.HasBuilt) return;
            earlyAt = Time.time + .5f;
            int last = round.Sections.Count - 1;
            while (last > 0 && (round.Sections[last] == null || round.Sections[last] == hall)) last--;
            float lead = float.MaxValue;
            bool there = false;
            foreach (var r in finish.Runners)
            {
                var body = Body(r);
                if (body == null || !round.TryLocate(body.position, out int here, out bool corridor)) continue;
                lead = Mathf.Min(lead, Left(r.Team, body.position, here, corridor));
                there |= here >= last;
            }
            if (!early && !there) return;
            if (!early) Debug.Log("[PawnRush] 선두가 마지막 코스에 들어섬: 뒤처진 폰에게 버프");
            early = true;
            foreach (var r in finish.Runners)
            {
                var body = Body(r);
                if (body == null || !round.TryLocate(body.position, out int here, out bool corridor)) continue;
                var late = Of(r);
                late.Behind = Left(r.Team, body.position, here, corridor) - lead;
                late.Is = late.Behind > (late.Is ? CaughtUp : Behind);
            }
            PickBots();
            foreach (var r in finish.Runners)
            {
                if (Body(r) == null) continue;
                var late = Of(r);
                Buff(r, late, late.Is && Helped(r) && (BuffForPromoted || StillPawn(r)));
            }
        }

        static void Buff(CrownFinish.Runner r, Late late, bool on)
        {
            if (late.Seventh == on) return;
            late.Seventh = on;
            if (on) Debug.Log($"[PawnRush] 7랭크의 폰: {r.Name}, {late.Behind:0} m 뒤처짐");
            LateHelp.Seventh(r.Driver, on);
        }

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
                var path = PathOf(s, team);
                if (path == null) left += i == here ? Vector3.Distance(at, s.ExitWorld.position) : 40f;
                else left += ProgressPath.Length(path) - (i == here ? ProgressPath.Along(path, at, out _) : 0f);
            }
            return Mathf.Max(left, straight);
        }

        List<Vector3> PathOf(PawnRushSection s, int team)
        {
            var path = s.GetComponentInChildren<ProgressPath>(true);
            if (path == null || path.Count < 2) return null;
            if (!paths.TryGetValue(path, out var both)) paths[path] = both = new[] { path.World(Teams.White), path.World(Teams.Black) };
            return both[team == Teams.Black ? 1 : 0];
        }
    }
}
