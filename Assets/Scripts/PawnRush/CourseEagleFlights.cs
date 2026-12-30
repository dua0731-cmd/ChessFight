using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1131 (the user 12-21: "쉬운길 코스 대신, 장애물 구간 스킵 시스템으로서 독수리(연습장에 있는 그 독수리)가 날아와 다리를
    // 잡으면 독수리가 해당 장애물 구간 끝까지 코스를 따라 자동으로 데려다주는 시스템"): a relieved obstacle section's eagles
    // (SectionRelief -> CourseEagles.Begin). Docs/PawnRush/PAWN_RUSH_COURSE_EAGLE.md.
    //
    // 12-22, after the user rode them ("독수리는 이전 쉬운길 코스가 열렸을 때의 조건 ... 을 달성했을 때를 기점으로 각
    // 플레이어의 현재 위치로 소환되어야 해. 즉 독수리가 데리러 온다는 느낌", "멈추지 않고 쭉 자연스럽게", "15%정도만 줄여줘"):
    // no timetable any more. From the relief on, every pawn in the section gets an eagle of its own:
    //
    //   fetching   it appears ComeFrom metres back along the section's way (CourseEaglePlanner, made smooth -
    //              CourseEaglePath) and flies the way up to where its pawn is, then down over the pawn's head with its
    //              legs hanging to be taken, and keeps over it as it moves (where there is no room over the pawn - a wall
    //              passage, under a low ceiling - it waits on the way nearest it).
    //   carrying   the pawn takes a leg with the grab button: the eagle lifts it, joins the way ahead and flies it on
    //              without a stop (CourseEagleRun: up to Speed as fast as Accel allows, slower round tight bends) to
    //              the exit, letting go as it passes over it slowly. If a pawn hanging under it is held back (caught on
    //              something) the eagle slows for it; one pulled off is fetched again. Another pawn may take the other
    //              leg while it is still close (its own eagle then goes).
    //   leaving    it flies on, climbing, and fades.
    //
    // Only the PC that simulates the characters decides (ObstacleClock.Authority: offline or the host): who gets an
    // eagle, when a pawn takes a leg, where the carry goes. Online it sends each eagle's number, seat and what it does in
    // the course state (PawnRushNetState eagles, CourseEagles.Write); the other PCs fly their own eagle to the same pawn
    // and, while it carries, draw it where the pawn they are sent hangs from it. What the way breaks through (the
    // portrait gallery) is broken as an eagle comes to it, on every PC.
    // R1234: who comes down first where pawns stand side by side, and the eagles' room from one another:
    // CourseEagleFlights.Turns.cs.
    public sealed partial class CourseEagleFlights : MonoBehaviour
    {
        /// <summary>Carrying speed (m/s) and how fast it gets up to it (m/s²): 12-22 "속도를 ... 15%정도만 줄여줘" (10 -> 8.5).</summary>
        public const float Speed = 8.5f, Accel = 3.4f;
        /// <summary>Across the way in a bend, at most (m/s²): the tighter the bend the slower.</summary>
        const float Lateral = 4f;
        /// <summary>Fetching: how fast it flies to its pawn and how hard it turns its speed.</summary>
        const float FetchSpeed = 9f, FetchAccel = 7f;
        /// <summary>Where it appears: this far back along the way from its pawn, this much higher where there is room.</summary>
        const float ComeFrom = 28f, ComeUp = 3f;
        /// <summary>Over the exit it lets go at this speed; then it leaves for LeaveTime, fading over the last FadeOut.</summary>
        const float DropSpeed = 2.4f, LeaveTime = 2.6f, FadeIn = .8f, FadeOut = 1f;
        /// <summary>A pawn's hips under the foot it holds, and its hands (m).</summary>
        public const float HipsUnder = .72f, HandsUnder = .05f;
        /// <summary>Carrying: how hard the hips are steered onto their place; a rider this far off for this long is let go;
        /// one more than Lag off slows the eagle, down to a crawl LagFull further.</summary>
        const float CarryGain = 9f, LetGoOff = 2.6f, LetGoAfter = 1.2f, Lag = 1f, LagFull = 1.4f;
        /// <summary>Looking for pawns, where the pawn is, a client's eagle the host no longer names, a delivered pawn's
        /// rest before it may be fetched again (s).</summary>
        const float ScanEvery = .5f, AimEvery = .2f, OutFor = 1f, Again = 6f;
        /// <summary>A leg is taken within this of its middle; another pawn may take the other leg this long into a carry;
        /// eagles keep this far apart; a smash goes off this near (m, s).</summary>
        const float Reach = 1.3f, BoardLate = .8f, Apart = 3f, SmashReach = 4.5f, GrabFlat = 1.2f;

        /// <summary>The room an eagle flying alone needs under its middle (its legs).</summary>
        const float AloneDepth = CourseEaglePlanner.AloneDepth;
        /// <summary>(12-24, the user: "나한테 올 때 길찾기 ai를 넣어서 버그 없이 잘 오도록") A fetch's searched way: asked again
        /// no sooner than this (s), stale when its end is this far from where to hover now (m), the queries a search gets a
        /// physics step, how far ahead along it the eagle steers (m).</summary>
        const float SearchAgain = 1.2f, SearchStale = 3f, PathLead = 3.5f;
        /// <summary>How far the pawn goes from where no way was found before it is looked for afresh (m).</summary>
        const float FailedMoved = 6f;
        /// <summary>How much lower over its pawn the eagle may hover, drawn in, where there is no room higher (m).</summary>
        static readonly float[] HoverLower = { .4f, .8f };
        /// <summary>How far under a roof the eagle's middle hovers where there is no room over its pawn (m).</summary>
        const float CramRoof = .6f;
        /// <summary>(12-25) How long it looks for a way to its pawn, near it, before it flies there straight (s).</summary>
        const float FetchPatience = 2.5f, FetchPatienceLong = 8f;
        /// <summary>Over its pawn's head within this, flat and up (m): there.</summary>
        const float Arrive = .5f;
        /// <summary>Farther off its way than this, it is on its own way to its pawn already (m).</summary>
        const float OffOwnWay = 4f;
        const int SearchQueries = 600;
        /// <summary>(R1200, a client) How long an eagle is carried on past the host's last word (s); how hard it is drawn onto
        /// where the host's is (1/s, m/s²); faster than this between two words is a leap, not a flight (m/s).</summary>
        const float ToldOn = .15f, ToldGain = 10f, ToldAccel = 70f, ToldFastest = 30f;
        public const int MaxEagles = 12;
        const int MaxRiders = 2;

        public enum Doing : byte { None = 0, Fetching = 1, CarryingLeft = 2, CarryingRight = 3, Leaving = 4 }
        // R1138: in the course state only (Write, Heard): fetching, and over its pawn already, its legs there to be taken.
        const byte OverPawn = 5;

        sealed class Rider
        {
            public ICarriable carry;
            public IHangPose hang;
            public byte seat;
            public bool left;
            public float off;
        }

        sealed class Eagle
        {
            public byte id;
            public ICarriable carry;             // the pawn it fetches (on a client while it carries: the one it carries)
            public byte seat = MiniGameBase.NoSeat;
            public int route;
            public Doing doing = Doing.Fetching;
            public readonly List<Rider> riders = new List<Rider>();
            public bool arrived, aimOk, aimTrack, done, leaveFast;
            public Vector3 pos, prev, vel, aim, lastHips, pawnVel, leaveDir;
            public float age, carrot, sPawn, aimAt, seenAt, leaveT, runT, rate = 1f, arrivedAt = -1f, narrow, searchAt;
            // where to hover over its pawn (wantOk: there is such a place; tight: only drawn in), the way searched to it
            public Vector3 want;
            public bool wantOk, tight, hostOver, holding;
            // R1200 (a client): where the host's is, how it goes, the host's clock then (ms) and when this PC heard it (-1: not yet)
            public Vector3 toldPos, toldVel;
            public uint toldMs;
            public float toldAt = -1f;
            // (12-25) searches in a row that found nothing (the next goes through the drawn models), for where; straight: it
            // flies straight to its pawn (after two such, or FetchPatience near it with no way) until a line or a way is found
            public int failed;
            public Vector3 failedAt;
            public bool straight;
            // no room over or near its pawn at all, at the last look (Aim): flown to straight too, not searched
            public bool cramped;
            // since when it has been near its pawn with no line and no way to it (-1: not so)
            public float waitSince = -1f;
            public CourseEaglePlanner.Search search;
            public List<Vector3> path;
            public CourseEagleRun run;
            public CourseEagleBird bird;
            // R1234 (CourseEagleFlights.Turns.cs; the PC that decides): which came first, its turn over its pawn (since when, over it
            // since, not asked to stand aside before; crowded: another over a pawn too near), waiting for it (since when, where,
            // straight there or along the way)
            public int order;
            public bool turn, waiting, waitStraight, crowded;
            public float turnFrom, overSince = -1f, asideAt, queued, waitLook, waitS;
            public Vector3 waitAt;
            // when its last turn began (-1: none yet); when, and where, another last could not appear for it
            public float had = -1f, blocks = -99f;
            public Vector3 blockAt;
            // how high it has to be here to pass over another (float.MinValue: no matter), looked at next
            public float liftY = float.MinValue, liftAt;
            public bool Carrying => doing == Doing.CarryingLeft || doing == Doing.CarryingRight;
        }

        PawnRushSection section;
        CourseEaglePlanner planner;
        bool ready;
        readonly List<CourseEagleRoute> routes = new List<CourseEagleRoute>();
        readonly List<CourseEaglePath> ways = new List<CourseEaglePath>();
        readonly List<CourseEagleRun> wayRuns = new List<CourseEagleRun>();
        readonly List<Eagle> eagles = new List<Eagle>();
        readonly Stack<CourseEagleBird> spare = new Stack<CourseEagleBird>();
        readonly Dictionary<object, float> doneAt = new Dictionary<object, float>();
        readonly Dictionary<object, Eagle> lastEagle = new Dictionary<object, Eagle>();
        readonly HashSet<CourseEagleRoute.Smash> broken = new HashSet<CourseEagleRoute.Smash>();
        static readonly bool[] Legs = { true, false };
        Transform birds;
        AudioClip crash;
        float scanAt;
        int made;

        public bool Ready => ready;
        public PawnRushSection Section => section;
        public IReadOnlyList<CourseEagleRoute> Routes => routes;
        public int Carried { get; private set; }
        public int Delivered { get; private set; }
        public int Smashed { get; private set; }
        public int Lost { get; private set; }
        public int Flying => eagles.Count;

        /// <summary>The relief was given at `at` (the shared clock): plan the ways; eagles come as soon as they are.</summary>
        public void Begin(PawnRushSection owner, double at, bool atOnce)
        {
            section = owner;
            birds = new GameObject("Course eagles").transform;
            birds.SetParent(transform, false);
            crash = Resources.Load<AudioClip>("TutorialSfx/EagleCrash");
            var work = Plan(at, atOnce);
            if (atOnce) { while (work.MoveNext()) { } }
            else StartCoroutine(work);
        }

        CourseEagleWalls walls;
        CourseEagleBreach breach;

        IEnumerator Plan(double at, bool atOnce)
        {
            float began = Time.realtimeSinceStartup;
            // R1131 (7): the section's drawn models as walls first (made from the relief's notice on - CourseEagles.Prepare -,
            // so mostly ready by now); the moving things swept from the relief's moment, whenever this PC gets to it.
            walls = CourseEagleWalls.For(section, atOnce);
            while (walls != null && !walls.Ready && !atOnce) yield return null;
            // R1199: not in the frame of the relief itself (its switched-off obstacles, notice and sound), nor in that of the
            // first ways looked for: 51 ms at once in the banquet hall, a stop on top of the frame's own work.
            if (!atOnce) yield return null;
            var fresh = new CourseEaglePlanner(section, atOnce ? 0 : 4000, at, walls);
            var prepare = fresh.MakeReady();   // R1232: over several frames
            while (prepare.MoveNext()) yield return prepare.Current;
            planner = fresh;
            breach = gameObject.AddComponent<CourseEagleBreach>();
            breach.Set(planner, section.transform, () => SeededSchedule.Hash(section.Seed, 7919 + breach.Holes), crash);
            if (!atOnce) yield return null;
            var all = planner.PlanAll(routes);
            while (all.MoveNext()) yield return all.Current;
            foreach (var route in routes)
            {
                // Corners eased out where there is room (PC check 8: sharp ones slowed the eagle almost to a stop).
                var eased = new List<Vector3>();
                var relax = planner.Relax(route.Points, eased);
                while (relax.MoveNext()) yield return relax.Current;
                var way = CourseEaglePath.Smooth(eased);
                ways.Add(way);
                wayRuns.Add(CourseEagleRun.Plan(way, 0f, DropSpeed, Speed, Accel, Lateral));
            }
            ready = true;
            for (int i = 0; i < routes.Count; i++)
            {
                var r = routes[i];
                Debug.Log($"[PawnRush] 독수리 길 - {section.DisplayName}{(r.Team == Teams.None ? "" : " (" + Teams.Name(r.Team) + "팀)")}: " +
                          $"{ways[i].Length:0} m, 처음부터 끝까지 {wayRuns[i].Total:0.0}초, 지나는 길 지점 {r.Stops.Count - 2}, 건너뛴 지점 {r.Skipped}, " +
                          $"못 찾은 구간 {r.Unplanned}, 부수는 곳 {r.Smashes.Count}, 모델 벽 {(walls != null ? walls.Count : 0)}, " +
                          $"짜는 데 {Time.realtimeSinceStartup - began:0.00}초 · 질의 {planner.Queries}" +
                          (r.Notes.Count > 0 ? " - " + string.Join(" / ", r.Notes) : ""));
                LogSlow(wayRuns[i], r, float.MaxValue, "길");
            }
        }

        // R1131 PC check 9: four sections still slowed to 1.5 - 1.9 m/s mid-carry and the check could not say where. Each
        // place on a planned line slower than SlowNote (P1's 2 m/s and a little) is written to the log: where, how sharply
        // the line turns there, the stop nearest it. `upTo`: metres along the line after which it is left out (Depart: the
        // way's own part, already written when it was planned).
        const float SlowNote = 2.4f;

        void LogSlow(CourseEagleRun run, CourseEagleRoute route, float upTo, string part)
        {
            var spots = run.SlowSpots(SlowNote, 2f, 3f);
            var path = run.Path;
            foreach (int i in spots)
            {
                if (path.S[i] > upTo) continue;
                Vector3 at = path.P[i];
                Vector3 din = at - path.P[Mathf.Max(0, i - 6)], dout = path.P[Mathf.Min(path.P.Count - 1, i + 6)] - at;
                string near = "-";
                float nearD = float.MaxValue;
                if (route != null)
                    foreach (var stop in route.Stops)
                    {
                        float d = Vector3.Distance(stop.hover, at);
                        if (d < nearD) { nearD = d; near = stop.name; }
                    }
                Debug.Log($"[PawnRush] 독수리 느린 굽이 - {section.DisplayName} ({part}): {run.V[i]:0.00} m/s, {path.S[i]:0} m / {path.Length:0} m, " +
                          $"{at} (구간 {section.transform.InverseTransformPoint(at)}), 앞뒤 3 m {Vector3.Angle(din, dout):0}° 꺾임 " +
                          $"(들어옴 {din.normalized}, 나감 {dout.normalized}), 가까운 곳 {near} {nearD:0.0} m");
            }
        }

        // ------------------------------------------------------------------ whose eagle is whose

        int RouteFor(int team)
        {
            for (int i = 0; i < routes.Count; i++) if (routes[i].Team == team) return i;
            return 0;
        }

        static int TeamOf(object carry)
        {
            var member = (carry as Component)?.GetComponentInParent<ITeamMember>();
            return member != null ? member.Team : Teams.None;
        }

        static bool Gone(ICarriable carry) => carry == null || carry is Object o && o == null;

        static ICarriable CarryOf(byte seat)
        {
            var driver = seat != MiniGameBase.NoSeat && MiniGameBase.DriverOf != null ? MiniGameBase.DriverOf(seat) : null;
            var c = driver as Component;
            return c != null ? c.GetComponentInParent<ICarriable>() : null;
        }

        // In the section: within the search's cells, through the entry, not out through the exit, near the way and short
        // of its end. (PC check 16: the observatory's lower balcony and floor lie 30.2 - 30.7 m from its way, 11 m under
        // it - no eagle came at all at 30 m.)
        const float OffWay = 45f;
        // Out through the exit: in what is past it as wide and high as the court a mini-game is played in (R1178: the court
        // stands on the exit, with no corridor between; 12-25, a bots' round: a pawn in it 14 - 22 m to the side of the
        // exit, or up a mini-game's tower, still had an eagle, which followed it through the mini-game).
        bool PastExit(Vector3 hips)
        {
            var exit = section.ExitWorld;
            Vector3 x = Quaternion.Inverse(exit.rotation) * (hips - exit.position);
            return x.z > -.5f && x.z < SectionCourt.Depth + 6f && Mathf.Abs(x.x) < SectionCourt.Half + 3f &&
                   x.y > -4f && x.y < SectionCourt.WallTop + 6f;
        }

        bool InSection(Vector3 hips, int route, out float s)
        {
            s = 0f;
            if (route >= ways.Count || ways[route].P.Count < 2 || !planner.InBounds(hips)) return false;
            var entry = section.EntryWorld;
            if ((Quaternion.Inverse(entry.rotation) * (hips - entry.position)).z < -.5f) return false;
            if (PastExit(hips)) return false;
            var way = ways[route];
            s = way.Nearest(hips, out float off);
            return off < OffWay && s < way.Length - 3f;
        }

        // The eagle carrying a pawn.
        Eagle Riding(object carry)
        {
            foreach (var e in eagles)
                if (!e.done && e.Carrying)
                    foreach (var r in e.riders) if (ReferenceEquals(r.carry, carry)) return e;
            return null;
        }

        // The eagle fetching a pawn.
        Eagle Fetcher(object carry)
        {
            foreach (var e in eagles) if (!e.done && e.doing == Doing.Fetching && ReferenceEquals(e.carry, carry)) return e;
            return null;
        }

        Eagle Holding(object carry) => Riding(carry) ?? Fetcher(carry);

        Eagle ById(byte id)
        {
            foreach (var e in eagles) if (!e.done && e.id == id) return e;
            return null;
        }

        // ------------------------------------------------------------------ an eagle comes

        // (The PC that decides.) Every pawn in the section without an eagle gets one.
        void Scan(float time)
        {
            foreach (var body in TeamBodies.All)
            {
                if (eagles.Count >= MaxEagles) return;
                var cols = body.Colliders;
                if (cols == null || cols.Length == 0 || cols[0] == null) continue;
                var carry = cols[0].GetComponentInParent<ICarriable>();
                if (carry == null || Holding(carry) != null) continue;
                if (doneAt.TryGetValue(carry, out float at) && time - at < Again) continue;
                int route = RouteFor(body.Team);
                if (!InSection(carry.HipsPosition, route, out float s)) continue;
                if (StartTaken(carry, route, s, time)) continue;   // R1234: not in one place with another
                var driver = cols[0].GetComponentInParent<ICharacterDriver>();
                byte seat = driver != null && MiniGameBase.SeatOf != null ? MiniGameBase.SeatOf(driver) : MiniGameBase.NoSeat;
                byte id = (byte)(made % 250);
                while (ById(id) != null) id = (byte)((id + 1) % 250);   // R1134: a new host's count is not the old one's
                Spawn(carry, seat, route, s, id);
            }
            if (doneAt.Count > 64)
            {
                var old = new List<object>();
                foreach (var kv in doneAt) if (time - kv.Value > Again + 5f) old.Add(kv.Key);
                foreach (var k in old) doneAt.Remove(k);
            }
        }

        // Where the eagle for a pawn at sPawn on the way appears.
        Vector3 StartAt(CourseEaglePath way, float sPawn, out float carrot)
        {
            float s0 = sPawn - ComeFrom;
            carrot = Mathf.Max(0f, s0);
            if (s0 >= 0f)
            {
                Vector3 on = way.At(s0), high = on + Vector3.up * ComeUp;
                return planner.ClearLine(high, way.At(s0 + 6f), AloneDepth, AloneDepth) ? high : on;
            }
            // Behind the entry: back along the way's start, as far as there is room.
            Vector3 start = way.At(0f), back = -way.Dir(0f);
            back.y = 0f;
            back = back.sqrMagnitude > 1e-4f ? back.normalized : -(section.EntryWorld.rotation * Vector3.forward);
            foreach (float run in new[] { -s0, -s0 * .6f, 6f })
            {
                if (run < 1f) continue;
                Vector3 p = start + back * run + Vector3.up * run * .15f;
                if (planner.ClearLine(p, start, AloneDepth, AloneDepth)) return p;
            }
            return start;
        }

        Eagle Spawn(ICarriable carry, byte seat, int route, float sPawn, byte id)
        {
            var way = ways[route];
            var e = new Eagle { id = id, carry = carry, seat = seat, route = route, sPawn = sPawn, seenAt = Time.time, aimAt = 0f };
            e.lastHips = carry.HipsPosition;
            e.order = made;
            e.queued = Time.time;
            float s0 = sPawn - ComeFrom;
            Vector3 from = StartAt(way, sPawn, out e.carrot);
            e.pos = e.prev = from;
            Vector3 toward = way.At(Mathf.Max(0f, s0) + 4f) - from;
            if (toward.sqrMagnitude < .01f) toward = way.Dir(Mathf.Max(0f, s0));
            e.vel = toward.normalized * FetchSpeed * .6f;
            e.bird = spare.Count > 0 ? spare.Pop() : CourseEagleBird.Make(birds, "Course eagle");
            e.bird.NewTrip(made * 37 + id);
            e.bird.Show(true);
            e.bird.Prime(e.vel, toward);
            e.bird.MoveLegs(e.bird.Talon(e.pos, true), e.bird.Talon(e.pos, false), true);
            made++;
            eagles.Add(e);
            return e;
        }

        // ------------------------------------------------------------------ each physics step

        void FixedUpdate()
        {
            if (!ready || section == null) return;
            float dt = Time.fixedDeltaTime, time = Time.time;
            bool authority = ObstacleClock.Authority;
            if (authority && time >= scanAt)
            {
                scanAt = time + ScanEvery;
                Scan(time);
            }
            StepSearches(time);
            if (authority) StepTurns(time);   // R1234
            for (int i = 0; i < eagles.Count; i++)
            {
                var e = eagles[i];
                if (e.done) continue;
                e.prev = e.pos;
                e.age += dt;
                if (e.doing == Doing.Leaving) Away(e, dt);
                else if (e.Carrying)
                {
                    if (!authority)
                    {
                        // R1134: the host flies it and holds its riders - no line or rider left from when this PC was the host.
                        e.run = null;
                        e.riders.Clear();
                        Follow(e, dt);
                    }
                    else if (e.run != null || TakeOver(e)) Ride(e, dt, time);
                }
                else Fetch(e, dt, time, authority);
                if (e.done) continue;
                if (e.doing != Doing.Leaving) SmashNear(e);
                e.bird.MoveLegs(e.bird.Talon(e.pos, true), e.bird.Talon(e.pos, false), false);
            }
            // A client: an eagle the host has stopped naming has gone there.
            if (!authority)
                foreach (var e in eagles)
                    if (!e.done && e.doing != Doing.Leaving && time - e.seenAt > OutFor) Leave(e);
            for (int i = eagles.Count - 1; i >= 0; i--)
            {
                if (!eagles[i].done) continue;
                eagles[i].bird.Show(false);
                spare.Push(eagles[i].bird);
                eagles.RemoveAt(i);
            }
        }

        // To its pawn along the way, then over it.
        void Fetch(Eagle e, float dt, float time, bool authority)
        {
            if (Gone(e.carry)) { Leave(e); return; }
            var way = ways[e.route];
            Vector3 hips = e.carry.HipsPosition;
            // (12-25, a bots' round) its pawn has walked out through the exit without it (a bot never takes it): it goes,
            // and does not follow the pawn into the mini-game. The PC that decides says so; another's goes when told.
            if (authority && PastExit(hips)) { Leave(e); return; }
            if (!authority && e.toldAt >= 0f) { AsTold(e, hips, dt, time); return; }
            if (authority && e.toldAt >= 0f)
            {
                // this PC has just become the host: on from where it was drawn
                e.toldAt = -1f;
                e.aimAt = 0f;
                e.arrived = false;
                e.lastHips = hips;
                e.carrot = way.Nearest(e.pos, out _);
            }
            if (e.age > dt * 1.5f) e.pawnVel = Vector3.Lerp(e.pawnVel, (hips - e.lastHips) / dt, 1f - Mathf.Exp(-8f * dt));
            e.lastHips = hips;
            // Along the way: a point a little ahead of where it is, toward its pawn's place on the way.
            float sMe = way.Nearest(e.pos, out float offMe, e.carrot - 10f, e.carrot + 10f);
            if (authority && e.waiting)
            {
                Wait(e, hips, dt, time, sMe, offMe);   // R1234: another first
                if (e.age > FadeIn * .5f) TakeLegs(e);
                return;
            }
            if (time >= e.aimAt)
            {
                e.aimAt = time + AimEvery;
                e.sPawn = way.Nearest(hips, out _);
                // Where to hover over it: looked for once it is near (or on a way searched to it, or over it on the host's PC).
                bool close = e.wantOk && (e.want - e.pos).sqrMagnitude < 18f * 18f;
                if (e.arrived || e.holding || close || e.path != null || Mathf.Abs(e.sPawn - sMe) + offMe < 18f) Aim(e, hips);
                else e.aimOk = e.wantOk = false;
                // (12-24) No straight line down to it (a balcony under the way, a pawn under an arch, a lower floor): a way
                // searched to it, a little each physics step, and flown; again once its end is stale.
                if (e.aimOk) { e.path = null; e.search = null; e.failed = 0; e.straight = false; e.waitSince = -1f; }
                else if (e.wantOk)
                {
                    // (12-25, the user: "독수리가 내 캐릭터 위치로 정확히 안 와") no way found to it soon: straight there
                    // (PC check 18: a pawn walking on the stair hall's lower floor - each way found was stale soon, and a way
                    // found began the wait again: the eagle went back and forth for 30 s) a way found does not end the wait
                    if (e.waitSince < 0f) e.waitSince = time;
                    // (PC check 17: 2.5 s from the first look sent it straight before its search was through - down through
                    // the floor over a pawn below, where a way in was found a moment later) after a search found nothing,
                    // or if searching goes on and on
                    else if (time - e.waitSince > (e.failed > 0 ? FetchPatience : FetchPatienceLong)) e.straight = true;
                    // the pawn gone on from where nothing was found: looked for afresh
                    if (e.failed > 0 && (e.want - e.failedAt).sqrMagnitude > FailedMoved * FailedMoved) e.failed = 0;
                    // (still looked for while it flies straight: a way found takes over)
                    if (!e.cramped && e.search == null && time >= e.searchAt
                        && (e.path == null || (e.path[e.path.Count - 1] - e.want).sqrMagnitude > SearchStale * SearchStale))
                    {
                        e.search = planner.FetchSearch(e.pos, e.want, e.failed > 0);
                        e.searchAt = time + SearchAgain;
                    }
                }
            }
            float goal = e.sPawn, lead = Mathf.Max(4f, e.vel.magnitude * .8f);
            e.carrot = goal >= sMe ? Mathf.Min(goal, sMe + lead) : Mathf.Max(goal, sMe - lead);
            float left = Mathf.Abs(goal - sMe) + offMe;
            // (12-25, PC check 15: by a pawn on a balcony, under eaves, in a narrow aisle the eagle stayed up on the way 30 s
            // and more) no way found to it, even through the drawn models: straight to it all the same
            bool stale = e.path != null && (e.path[e.path.Count - 1] - e.want).sqrMagnitude > SearchStale * SearchStale;
            bool straight = (e.straight || e.cramped) && e.wantOk && !e.aimOk && (e.path == null || stale);
            Vector3 aim = straight ? e.want : e.aim;
            // (PC check 16: an eagle off its way already - on a searched way, holding - with a line found to its pawn 21 m off
            // waited there: "near" only counted along the way)
            bool over = (e.aimOk || straight) && (left < 14f || e.arrived || e.holding || offMe > OffOwnWay || (aim - e.pos).sqrMagnitude < 14f * 14f);
            Vector3 target;
            float speed;
            if (over)
            {
                e.holding = false;
                target = e.aimTrack ? new Vector3(hips.x, aim.y, hips.z) : aim;
                float d = Vector3.Distance(target, e.pos);
                speed = Mathf.Min(FetchSpeed, Mathf.Sqrt(2f * FetchAccel * .6f * d), d * 3.5f);
                // (12-25, the user: "머리 바로 위에"; PC check 16: it was counted there 0.6 - 1.2 m off the head)
                if (!e.arrived && d < Arrive)
                {
                    e.arrived = true;
                    if (e.arrivedAt < 0f) e.arrivedAt = e.age;
                    e.bird.Cry();
                }
            }
            else if (e.wantOk && e.path != null)
            {
                // Along the searched way, its end over the pawn; at its end, on to the pawn if it is still there, else
                // there till the next way (PC check 18: on straight from a stale end, into the stair hall's round wall).
                e.arrived = e.holding = false;
                target = PathAhead(e.path, e.pos, PathLead, out float rest);
                if (rest < .5f && !stale) target = e.aimTrack ? new Vector3(hips.x, e.want.y, hips.z) : e.want;
                float d = rest + Vector3.Distance(target, e.pos);
                speed = Mathf.Min(FetchSpeed, Mathf.Sqrt(2f * FetchAccel * .6f * d), Mathf.Max(d, 1f) * 2.5f);
            }
            else if (e.wantOk && (e.arrived || e.holding))
            {
                // Over it already, with no line to where to hover now (the pawn stepped under an arch): it holds where it is
                // while it looks for a way (12-24: it flew back up to the way, and the pawn under it reached for legs that
                // were gone).
                e.arrived = false;
                e.holding = true;
                target = e.pos;
                speed = 0f;
            }
            else
            {
                e.arrived = e.holding = false;
                target = way.At(e.carrot);
                float d = Vector3.Distance(target, e.pos);
                speed = Mathf.Min(FetchSpeed, Mathf.Sqrt(2f * FetchAccel * .6f * left), d * 2.5f);
            }
            Steer(e, target, speed, over, dt, time);
            if (authority && e.age > FadeIn * .5f) TakeLegs(e);
        }

        // Towards a point at a speed, over its pawn (over) or on its way, past the others.
        void Steer(Eagle e, Vector3 target, float speed, bool over, float dt, float time)
        {
            Vector3 go = Flat(target - e.pos);
            if (e.waiting && go.sqrMagnitude < .04f) go = Flat(e.bird.Body * Vector3.forward);   // (there already: out of the way of one that comes)
            if (go.sqrMagnitude > .04f && (!over || (target - e.pos).sqrMagnitude > 16f))
            {
                // R1234: slower behind one that goes the same way, higher over one that hovers or comes.
                go.Normalize();
                speed *= Trail(e, go);
                target.y = Mathf.Max(target.y, Over(e, go, time));
            }
            Vector3 to = target - e.pos;
            float dist = to.magnitude;
            Vector3 want = dist > 1e-3f ? to / dist * speed : Vector3.zero;
            // Keeping over a pawn that walks: its pace added as the eagle comes near.
            if (over) want += new Vector3(e.pawnVel.x, 0f, e.pawnVel.z) * Mathf.Clamp01(1f - dist / 5f);
            want += Spread(e);
            e.vel = Vector3.MoveTowards(e.vel, want, FetchAccel * dt);
            e.pos += e.vel * dt;
            if (e.age > FadeIn * .5f) BreakThrough(e);
        }

        // R1200 (a client; the user: "독수리가 길을 못찾고 잡기는 하지만 안잡혔을 때도 있었던거 같아"): drawn where the host's is. It
        // flew here on its own searches before: the 12-26 logs have searches that found nothing on the host only, and on one
        // client only, so one PC's eagle was over the pawn while another's was still behind a wall - and a leg is taken from
        // the host's. The words come with every state (some 30 a second), as the pawns drawn here reach that moment.
        void AsTold(Eagle e, Vector3 hips, float dt, float time)
        {
            if (time >= e.aimAt)
            {
                e.aimAt = time + AimEvery;
                e.sPawn = ways[e.route].Nearest(hips, out _);   // (which way it looks, over its pawn)
            }
            Vector3 there = e.toldPos + e.toldVel * Mathf.Min(time - e.toldAt, ToldOn);
            Vector3 off = there - e.pos;
            if (e.hostOver && !e.arrived)
            {
                e.arrivedAt = e.arrivedAt < 0f ? e.age : e.arrivedAt;
                e.bird.Cry();
            }
            e.arrived = e.hostOver;
            e.vel = Vector3.MoveTowards(e.vel, e.toldVel + off * ToldGain, ToldAccel * dt);
            e.pos += e.vel * dt;
            if (e.age > FadeIn * .5f) BreakThrough(e);
        }

        // (A client.) The host's word on where an eagle is: from its pawn's hips, which this PC draws at the same moment.
        static void Told(Eagle e, PawnRushNetState state, int k, float time)
        {
            if (Gone(e.carry)) return;
            Vector3 at = e.carry.HipsPosition + new Vector3(state.EagleX[k], state.EagleY[k], state.EagleZ[k]) * .01f;
            float since = e.toldAt >= 0f ? (int)(state.HostTimeMs - e.toldMs) * .001f : 0f;
            if (e.toldAt >= 0f && since <= 0f) return;   // (the same word again)
            Vector3 v = since > 0f && since < .5f ? (at - e.toldPos) / since : Vector3.zero;
            e.toldVel = v.sqrMagnitude > ToldFastest * ToldFastest ? Vector3.zero : Vector3.Lerp(e.toldVel, v, .6f);
            e.toldPos = at;
            e.toldMs = state.HostTimeMs;
            e.toldAt = time;
        }

        // Where to hover for its pawn: right over its head, over the floor under it (12-25, the user: "플레이어가 독수리를
        // 잡을 수 있을 정도로 플레이어 캐릭터 머리 바로 위에 위치해야 해. 좁은 통로에 있으면 벽을 뚫고서라도 오게 해") - with
        // its wings spread where there is room, drawn in where there is only that, a little lower under a low roof, and over
        // the head all the same where there is none (cramped: flown to straight, through what is in the way). Never beside
        // it (PC check 15: a place beside it under eaves was 2 - 9 m off, out of reach of the pawn's hands). The line there
        // clear for the eagle alone.
        void Aim(Eagle e, Vector3 hips)
        {
            Vector3 floor = planner.FloorUnder(hips + Vector3.up * .2f);
            if (hips.y - floor.y > 3f) floor = hips - Vector3.up * .5f;   // in the air (a jump, a fall): as if standing
            Vector3 over = floor + Vector3.up * CourseEaglePlanner.HoverUp;
            e.aimTrack = true;
            e.tight = e.cramped = false;
            bool ok = planner.FreeOver(over, CourseEaglePlanner.HoverUp);
            // (12-24, the team's play: "언제는 독수리가 잡히고 언제는 안잡힘") a pawn between columns, under an arch: drawn in
            if (!ok && planner.FreeOverTight(over, CourseEaglePlanner.HoverUp)) ok = e.tight = true;
            for (int i = 0; !ok && i < HoverLower.Length; i++)
            {
                Vector3 low = over - Vector3.up * HoverLower[i];
                if (!planner.FreeOverTight(low, CourseEaglePlanner.HoverUp - HoverLower[i])) continue;
                over = low;
                ok = e.tight = true;
            }
            if (!ok)
            {
                // under what is over the head (a low roof: as low as the pawn's hands still reach), else as ever
                float up = planner.UpTo(floor + Vector3.up * .3f, CourseEaglePlanner.HoverUp + 1f);
                float high = Mathf.Clamp(.3f + up - CramRoof, CourseEaglePlanner.HoverUp - HoverLower[HoverLower.Length - 1], CourseEaglePlanner.HoverUp);
                e.want = floor + Vector3.up * high;
                e.wantOk = e.tight = e.cramped = true;
                e.aimOk = false;
                return;
            }
            e.wantOk = true;
            e.want = over;
            if ((over - e.pos).sqrMagnitude > 4f)
                ok = e.tight ? planner.ClearLineTight(e.pos, over, AloneDepth, AloneDepth) : planner.ClearLine(e.pos, over, AloneDepth, AloneDepth);
            e.aimOk = ok;
            if (ok) e.aim = over;
        }

        // The point `lead` m on along a searched way from where it is nearest p; how much of the way is left past it.
        static Vector3 PathAhead(List<Vector3> path, Vector3 p, float lead, out float rest)
        {
            int best = 0;
            float bestT = 0f, bestD = float.MaxValue;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path[i - 1], b = path[i], ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                float d = (a + ab * t - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; bestT = t; }
            }
            if (path.Count < 2) { rest = 0f; return path.Count > 0 ? path[0] : p; }
            Vector3 at = Vector3.Lerp(path[best - 1], path[best], bestT);
            float go = lead;
            int k = best;
            while (k < path.Count)
            {
                float seg = Vector3.Distance(at, path[k]);
                if (seg >= go) { at = Vector3.MoveTowards(at, path[k], go); go = 0f; break; }
                go -= seg;
                at = path[k];
                k++;
            }
            rest = 0f;
            for (int i = k; i < path.Count; i++) rest += Vector3.Distance(i == k ? at : path[i - 1], path[i]);
            return at;
        }

        // One fetch's search on a little each physics step (one at a time: the planner's searches share its state).
        void StepSearches(float time)
        {
            Eagle on = null;
            foreach (var e in eagles)
            {
                if (e.done || e.search == null) continue;
                if (e.doing != Doing.Fetching) { e.search = null; continue; }
                if (on == null || e.search.Steps > on.search.Steps) on = e;   // the one begun first goes on first
            }
            if (on == null) return;
            planner.Step(on.search, SearchQueries);
            if (!on.search.Done) return;
            var found = on.search.Way;
            if (found != null) { on.path = new List<Vector3>(found); on.failed = 0; on.straight = false; }
            else
            {
                on.failed++;
                on.failedAt = on.search.To;
                if (on.failed >= 2) on.straight = true;
                Debug.Log($"[PawnRush] 독수리: {section.DisplayName}에서 폰 위({on.search.To})로 가는 길을 찾지 못함({on.search.Said}) - "
                          + (on.failed >= 2 ? "곧장 날아감." : "모델과 움직이는 장치 사이로도 찾아봄."));
            }
            on.search = null;
            on.searchAt = time + SearchAgain;
        }

        // Two eagles do not fly into each other: pushed apart, flat. (R1234: the one whose turn it is stays over its pawn's head
        // whatever comes to wait near it - only one that carries pushes it: its legs are where the pawn's hands reach.)
        Vector3 Spread(Eagle e)
        {
            Vector3 push = Vector3.zero;
            foreach (var o in eagles)
            {
                if (o == e || o.done || o.doing == Doing.Leaving || e.turn && e.arrived && !e.crowded && !o.Carrying) continue;
                Vector3 d = e.pos - o.pos;
                if (Mathf.Abs(d.y) >= LiftOver) continue;   // (one passing over the other)
                d.y = 0f;
                float m = d.magnitude;
                if (m >= Apart) continue;
                Vector3 away = m > 1e-3f ? d / m : (e.id < o.id ? Vector3.right : Vector3.left);
                push += away * (Apart - m) * 1.5f;
            }
            return push;
        }

        // A leg by its foot, taken with the grab button from these hips. (12-24, the team's play: "언제는 독수리가 잡히고 언제는
        // 안잡힘") a little forgiving: the eagle sways over a pawn that walks, and a pawn reaching up from a step or a jump is
        // lower or higher than one standing.
        static bool InReach(Vector3 foot, Vector3 hips)
        {
            Vector3 flat = hips - foot;
            flat.y = 0f;
            return flat.magnitude <= GrabFlat && foot.y - hips.y <= 2.1f && foot.y - hips.y >= -.4f;
        }

        // (The PC that decides.) A pawn takes a leg: its hand closed on it, or the grab button held with the hands at it
        // (a little forgiving: the hands do not always close round a thin moving leg).
        void TakeLegs(Eagle e)
        {
            foreach (bool left in Legs)
            {
                if (e.riders.Count >= MaxRiders) return;
                bool taken = false;
                foreach (var r in e.riders) taken |= r.left == left;
                if (taken) continue;
                var leg = e.bird.Leg(left);
                Vector3 grip = leg.position + Vector3.down * (CourseEagleBird.LegReach * .5f);
                var near = YardKit.CharactersNear(grip, Reach);
                for (int k = 0; k < near.Count; k++)
                {
                    var driver = near[k];
                    var c = driver as Component;
                    if (c == null) continue;
                    var carry = c.GetComponentInParent<ICarriable>();
                    if (carry == null || Riding(carry) != null) continue;
                    if (YardKit.GripOn(driver, leg) == null)
                    {
                        var pawn = c.GetComponentInParent<IMiniGamePawn>();
                        if (pawn == null || !pawn.GrabHeld || pawn.Down) continue;
                        if (!InReach(leg.position, carry.HipsPosition)) continue;
                    }
                    Board(e, carry, c.GetComponentInParent<IHangPose>(), driver, left);
                    break;
                }
            }
        }

        void Board(Eagle e, ICarriable carry, IHangPose hang, ICharacterDriver driver, bool left)
        {
            byte seat = driver != null && MiniGameBase.SeatOf != null ? MiniGameBase.SeatOf(driver) : MiniGameBase.NoSeat;
            // Another's eagle taken: its own goes.
            foreach (var o in eagles)
                if (o != e && !o.done && o.doing == Doing.Fetching && ReferenceEquals(o.carry, carry)) Leave(o);
            e.riders.Add(new Rider { carry = carry, hang = hang, seat = seat, left = left });
            lastEagle[carry] = e;
            Carried++;
            if (!e.Carrying)
            {
                e.doing = left ? Doing.CarryingLeft : Doing.CarryingRight;
                Depart(e);
            }
        }

        // R1134 (the PC that has just become the host): an eagle that was carrying when the old host went has no line here -
        // it threw at every physics step, and no eagle of the section moved again. It takes its pawn on from where both are
        // drawn, on a line of this PC's own; a second rider falls, and gets an eagle of its own. False: it went.
        bool TakeOver(Eagle e)
        {
            var c = e.carry as Component;
            if (c == null) { Leave(e); return false; }
            e.riders.Clear();
            e.riders.Add(new Rider { carry = e.carry, hang = c.GetComponentInParent<IHangPose>(), seat = e.seat, left = e.doing == Doing.CarryingLeft });
            lastEagle[e.carry] = e;
            Depart(e);
            return true;
        }

        // The carry's line: up from where it took the pawn until there is room for the pawn hanging, onto the way a little
        // ahead (straight where nothing is between, else a searched leg), then the way to its end - one smooth line,
        // flown without a stop.
        void Depart(Eagle e)
        {
            var way = ways[e.route];
            Vector3 pickup = e.pos, lift = pickup + Vector3.up * 1.5f;
            for (float h = .5f; h <= 5f; h += .5f)
            {
                Vector3 q = pickup + Vector3.up * h;
                if (planner.Free(q)) { lift = q; break; }
            }
            float sNear = way.Nearest(lift, out _);
            var knots = new List<Vector3> { pickup };
            if ((lift - pickup).sqrMagnitude > .09f) knots.Add(lift);
            float join = -1f, end = way.Length;
            for (float sj = Mathf.Min(end, sNear + 4f); sj <= Mathf.Min(end, sNear + 40f) + .01f; sj += 2f)
                if (planner.ClearLine(lift, way.At(sj))) { join = sj; break; }
            if (join < 0f)
            {
                float to = Mathf.Min(end, sNear + 10f);
                var leg = planner.LegNow(lift, way.At(to), 8000);
                if (leg != null)
                {
                    for (int k = 1; k < leg.Count - 1; k++) knots.Add(leg[k]);
                    join = to;
                }
                else
                {
                    join = Mathf.Min(end, sNear + 6f);
                    Debug.Log($"[PawnRush] 독수리: {section.DisplayName}에서 폰을 잡은 곳({pickup}) 앞 길로 가는 빈 곳을 찾지 못해 막는 것을 부수고 곧장 길로 붙습니다.");
                }
            }
            float joined = 0f;   // metres along the knots to where they meet the way
            for (int k = 1; k < knots.Count; k++) joined += Vector3.Distance(knots[k - 1], knots[k]);
            joined += Vector3.Distance(knots[knots.Count - 1], way.At(join));
            for (float s = join; s < end; s += 2f) knots.Add(way.At(s));
            knots.Add(way.At(end));
            var path = CourseEaglePath.Smooth(knots);
            e.run = CourseEagleRun.Plan(path, Mathf.Min(e.vel.magnitude, 2f), DropSpeed, Speed, Accel, Lateral);
            LogSlow(e.run, e.route < routes.Count ? routes[e.route] : null, joined + 6f, "잡은 곳에서 길로 붙는 데");
            e.runT = 0f;
            e.rate = 1f;
        }

        // (The PC that decides.) Along the carry's line; the riders steered under its feet.
        void Ride(Eagle e, float dt, float time)
        {
            var run = e.run;
            e.runT += dt * e.rate;
            float s = run.SAt(e.runT, out float v);
            e.pos = run.Path.At(s);
            e.vel = run.Path.Dir(s) * (v * e.rate);
            BreakThrough(e, s);
            if (e.runT < BoardLate && e.riders.Count < MaxRiders) TakeLegs(e);
            float worst = 0f;
            for (int i = e.riders.Count - 1; i >= 0; i--)
            {
                var r = e.riders[i];
                if (Gone(r.carry)) { e.riders.RemoveAt(i); continue; }
                Vector3 foot = e.bird.Talon(e.pos, r.left);
                Vector3 want = foot - Vector3.up * HipsUnder;
                float off = Vector3.Distance(want, r.carry.HipsPosition);
                r.off = off > LetGoOff ? r.off + dt : 0f;
                if (r.off > LetGoAfter)
                {
                    r.carry.EndCarry(e.vel * .3f);
                    e.riders.RemoveAt(i);
                    Lost++;
                    Debug.Log($"[PawnRush] 독수리: {section.DisplayName}에서 매달린 폰이 {off:0.0} m 떨어져 놓쳤습니다 ({r.carry.HipsPosition}). 다시 데리러 갑니다.");
                    continue;
                }
                worst = Mathf.Max(worst, off);
                r.carry.CarryTo(want, e.vel, CarryGain);
                r.hang?.HangFrom(foot - Vector3.up * HandsUnder);
            }
            if (e.riders.Count == 0)
            {
                // Lost them all: back to fetching its own pawn, unless that one has another eagle now.
                if (Gone(e.carry) || Holding(e.carry) != null) { Leave(e); return; }
                e.doing = Doing.Fetching;
                e.arrived = false;
                e.aimAt = 0f;
                e.carrot = ways[e.route].Nearest(e.pos, out _);
                return;   // (its carry kept: the check reads where it was lost)
            }
            // Held back (caught on something): it slows for the rider, and speeds up again once it is under it.
            float rateWant = worst <= Lag ? 1f : Mathf.Clamp(1f - (worst - Lag) / LagFull, .15f, 1f);
            rateWant = Mathf.Min(rateWant, RideGap(e, run.Path.Dir(s)));   // R1234: not into one that carries ahead of it
            e.rate = Mathf.MoveTowards(e.rate, rateWant, (rateWant < e.rate ? 2.5f : .8f) * dt);
            if (e.runT < run.Total) return;
            // Over the exit: let go, a little forward.
            Vector3 fwd = new Vector3(e.vel.x, 0f, e.vel.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : section.ExitWorld.rotation * Vector3.forward;
            foreach (var r in e.riders)
            {
                r.carry.EndCarry(fwd * 1.5f + new Vector3(e.vel.x, 0f, e.vel.z) * .3f);
                doneAt[r.carry] = time;
                Delivered++;
            }
            e.riders.Clear();
            Leave(e);
        }

        // (A client.) Carrying: drawn where the pawn it carries hangs from it (the host moves the pawn).
        void Follow(Eagle e, float dt)
        {
            if (Gone(e.carry)) return;
            Vector3 foot = e.carry.HipsPosition + Vector3.up * HipsUnder;
            Vector3 mid = e.bird.MiddleFor(foot, e.doing == Doing.CarryingLeft);
            e.pos = Vector3.Lerp(e.pos, mid, 1f - Mathf.Exp(-12f * dt));
            e.vel = Vector3.Lerp(e.vel, (e.pos - e.prev) / dt, 1f - Mathf.Exp(-6f * dt));
            BreakThrough(e);
        }

        // 12-25, the user: "벽을 뚫는다는게 투명한 것처럼 뚫는게 아니라, 실제로 벽이 부숴져서 통로가 생기게끔" - what stands still
        // in the way is broken through (CourseEagleBreach): carrying, the eagle and a pawn hanging under it here and BreachAhead
        // on along its line (s: where it is on it; none: along where it goes), and each pawn where it really hangs (it swings
        // and lags); coming for its pawn, the eagle alone (its lines and its way have room: only a straight flight to a pawn
        // in a narrow place meets anything).
        const float BreachAhead = 3f, BreachUp = .4f, BreachGirth = .55f, RiderGirth = .35f, RiderLag = .25f;

        void BreakThrough(Eagle e, float s = -1f)
        {
            if (breach == null) return;
            Vector3 dir = e.vel.sqrMagnitude > .01f ? e.vel.normalized : e.bird.Body * Vector3.forward;
            if (e.Carrying)
            {
                float hang = -CourseEagleBird.TalonLocal(true).y + HipsUnder + .1f;
                for (float k = 0f; k <= BreachAhead + .01f; k += 1f)
                {
                    bool line = s >= 0f && e.run != null;
                    Vector3 p = line ? e.run.Path.At(s + k) : e.pos + dir * k;
                    Vector3 d = line ? e.run.Path.Dir(s + k) : dir;
                    breach.Through(p + Vector3.up * BreachUp, p - Vector3.up * hang, BreachGirth, d, true);
                }
                foreach (var r in e.riders)
                    if (!Gone(r.carry)) BreakRider(r.carry.HipsPosition, e.bird.Talon(e.pos, r.left) - Vector3.up * HipsUnder);
            }
            else if (e.doing == Doing.Fetching)
            {
                breach.Through(e.pos + Vector3.up * BreachUp, e.pos - Vector3.up * .3f, BreachGirth, dir, false);
                Vector3 ahead = e.pos + e.vel * .25f;
                breach.Through(ahead + Vector3.up * BreachUp, ahead - Vector3.up * .3f, BreachGirth, dir, false);
            }
        }

        // A pawn held back from where it should hang (RiderLag or more): what is in front of it, the way it is pulled
        // (a pawn beside a wall, where it should be, breaks nothing).
        void BreakRider(Vector3 hips, Vector3 want)
        {
            Vector3 pull = want - hips;
            float lag = pull.magnitude;
            if (lag < RiderLag) return;
            pull /= lag;
            Vector3 at = hips + pull * .45f;
            breach.Through(at + Vector3.up * .3f, at - Vector3.up * .1f, RiderGirth, pull, true);
        }

        void Leave(Eagle e)
        {
            if (e.doing == Doing.Leaving) return;
            foreach (var r in e.riders) if (!Gone(r.carry)) r.carry.EndCarry(e.vel * .3f);
            e.riders.Clear();
            e.doing = Doing.Leaving;
            e.leaveT = 0f;
            Vector3 f = new Vector3(e.vel.x, 0f, e.vel.z);
            if (f.sqrMagnitude < 1f) f = e.bird.Body * Vector3.forward;
            f.y = 0f;
            e.leaveDir = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            // R1131 (7) (12-24, "벽들을 뚫고 가는 경우가 많아"): on, climbing, where there is room for it (the walls and the
            // drawn models; turned up to 110 degrees from where it was going); with room nowhere, it fades at once.
            e.leaveFast = true;
            if (planner == null) return;
            Vector3 lead = e.leaveDir;
            foreach (float turn in LeaveTurns)
            {
                Vector3 d = Quaternion.Euler(0f, turn, 0f) * lead;
                Vector3 end = e.pos + d * (Speed * LeaveTime * .7f) + Vector3.up * (2.2f * LeaveTime * .7f);
                if (!planner.ClearLine(e.pos, end, AloneDepth, AloneDepth)) continue;
                e.leaveDir = d;
                e.leaveFast = false;
                return;
            }
        }

        static readonly float[] LeaveTurns = { 0f, 30f, -30f, 60f, -60f, 110f, -110f };

        // On, climbing, fading.
        void Away(Eagle e, float dt)
        {
            e.leaveT += e.leaveFast ? dt * 2.5f : dt;
            Vector3 want = e.leaveDir * Speed + Vector3.up * 2.2f;
            e.vel = Vector3.MoveTowards(e.vel, want, Accel * 1.5f * dt);
            e.pos += e.vel * dt;
            if (e.leaveT >= LeaveTime) e.done = true;
        }

        void OnDisable()
        {
            foreach (var e in eagles)
            {
                foreach (var r in e.riders) if (!Gone(r.carry)) r.carry.EndCarry(Vector3.zero);
                e.riders.Clear();
            }
        }

        // ------------------------------------------------------------------ drawn

        void LateUpdate()
        {
            if (!ready) return;
            // Between the last two physics steps, as the pawns' bodies are drawn (and the legs, which are bodies).
            float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            float dt = Time.deltaTime;
            foreach (var e in eagles)
            {
                if (e.done) continue;
                Vector3 at = Vector3.LerpUnclamped(e.prev, e.pos, alpha);
                float scale = Mathf.Clamp01(e.age / FadeIn);
                if (e.doing == Doing.Leaving) scale *= 1f - Mathf.Clamp01((e.leaveT - (LeaveTime - FadeOut)) / FadeOut);
                Vector3 face = e.vel;
                if (e.doing == Doing.Fetching && (e.arrived || e.vel.sqrMagnitude < 4f))
                {
                    var way = ways[e.route];
                    face = way.Dir(Mathf.Min(e.sPawn + 2f, way.Length));
                }
                if (scale > .05f)
                {
                    float want = Narrow(e, at);
                    e.narrow = Mathf.MoveTowards(e.narrow, want, (want > e.narrow ? 5f : 1.2f) * dt);
                }
                e.bird.Fly(at, e.vel, face, e.Carrying, scale, dt, e.narrow);
            }
        }

        // R1131 (7) (PC check 13: the wings, 4.2 m tip to tip in the carry, brushed exit arches, door posts and a hall's
        // cornice where the way has to pass near them - the planner's room is 1.4 m round its middle, the comfort it asks
        // 2.6 m): as an eagle does through a gap, the wings are drawn in by how near something is at their height to either
        // side, where it is and 0.4 s on (WingReach clear: spread; WingTucked: drawn in all the way), or over it (a beat's
        // reach, the cabinet's cornice 0.3 m over the wings). Only how it is drawn.
        const float WingReach = 2.6f, WingTucked = 1.2f, BeatReach = 1.6f;
        readonly RaycastHit[] wingRays = new RaycastHit[8];
        readonly Dictionary<int, bool> wingIgnores = new Dictionary<int, bool>();

        float Narrow(Eagle e, Vector3 at)
        {
            Vector3 fwd = new Vector3(e.vel.x, 0f, e.vel.z);
            if (fwd.sqrMagnitude < .25f) { fwd = e.bird.Body * Vector3.forward; fwd.y = 0f; }
            if (fwd.sqrMagnitude < 1e-4f) return 0f;
            fwd.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            Vector3 ahead = Vector3.ClampMagnitude(new Vector3(e.vel.x, e.vel.y * .5f, e.vel.z) * .4f, 3f);
            float nearest = WingReach;
            for (int o = 0; o < 2; o++)
            {
                Vector3 from = at + Vector3.up * .2f + (o == 1 ? ahead : Vector3.zero);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float d = SideHit(from, side * sign, nearest);
                    if (d >= 0f && d < nearest) nearest = d;
                }
            }
            float side01 = Mathf.Clamp01((WingReach - nearest) / (WingReach - WingTucked));
            float up = SideHit(at + Vector3.up * .2f, Vector3.up, BeatReach);
            return up < 0f ? side01 : Mathf.Max(side01, Mathf.Clamp01((BeatReach - up) / 1f));
        }

        float SideHit(Vector3 from, Vector3 dir, float reach)
        {
            float best = -1f;
            int n = Physics.RaycastNonAlloc(from, dir, wingRays, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (WingIgnores(wingRays[i].collider)) continue;
                if (best < 0f || wingRays[i].distance < best) best = wingRays[i].distance;
            }
            if (walls != null)
            {
                float w = walls.Ray(from, dir, best >= 0f ? best : reach);
                if (w >= 0f && (best < 0f || w < best)) best = w;
            }
            return best;
        }

        // What the wings do not mind: pawns (the one it carries among them), eagles, what is thrown about.
        bool WingIgnores(Collider c)
        {
            if (c == null) return true;
            int id = c.GetInstanceID();
            if (wingIgnores.TryGetValue(id, out bool no)) return no;
            var body = c.attachedRigidbody;
            no = body != null && !body.isKinematic || c.GetComponentInParent<ICharacterDriver>() != null || c.GetComponentInParent<CourseEagleBird>() != null
                 || c.GetComponentInParent<ICarriable>() != null;
            wingIgnores[id] = no;
            return no;
        }

        // ------------------------------------------------------------------ breaking through

        void SmashNear(Eagle e, bool quiet = false)
        {
            foreach (var route in routes)
                foreach (var smash in route.Smashes)
                    if (!broken.Contains(smash) && (smash.at - e.pos).sqrMagnitude < SmashReach * SmashReach)
                    {
                        broken.Add(smash);
                        Smash(smash, quiet);
                    }
        }

        void Smash(CourseEagleRoute.Smash smash, bool quiet)
        {
            Material look = null;
            int hidden = 0;
            foreach (var r in smash.renderers)
            {
                if (r == null) continue;
                if (look == null) look = r.sharedMaterial;
                if (r.enabled) hidden++;
                r.enabled = false;
                CameraSolids.Drop(r.transform);   // (its camera wall goes with it)
            }
            foreach (var c in smash.colliders)
            {
                if (c == null) continue;
                if (look == null && c.TryGetComponent(out Renderer own)) look = own.sharedMaterial;
                if (c.enabled) hidden++;
                c.enabled = false;
                if (c.TryGetComponent(out Renderer r)) r.enabled = false;
            }
            if (hidden == 0) return;   // the other team's way broke it already
            Smashed++;
            if (quiet) return;   // (R1138: BrokeBefore)
            CourseEagleShards.Burst(transform, smash.at, look, SeededSchedule.Hash(section.Seed, Smashed));
            if (crash != null)
            {
                var go = new GameObject("Eagle smash sound");
                go.transform.SetParent(transform, false);
                go.transform.position = smash.at;
                var a = go.AddComponent<AudioSource>();
                a.spatialBlend = 1f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 6f;
                a.maxDistance = 55f;
                a.dopplerLevel = 0f;
                SectionSoundGate.Gate(a);
                a.PlayOneShot(crash, 1f);
                Destroy(go, crash.length + .2f);
            }
            Debug.Log($"[PawnRush] 독수리가 부수고 지나감 - {section.DisplayName}: 막는 것 {smash.colliders.Count} · 그림 {smash.renderers.Count}");
        }

        // ------------------------------------------------------------------ online (CourseEagles, PawnRushNetState)

        /// <summary>(The host.) This section's eagles into the state: number, the seat it is for (carrying: its first
        /// rider's), what it does.</summary>
        public void Write(int slot, PawnRushNetState state)
        {
            foreach (var e in eagles)
            {
                if (e.done || state.EagleCount >= PawnRushNetState.MaxEagles) continue;
                byte seat = e.Carrying && e.riders.Count > 0 ? e.riders[0].seat : e.seat;
                if (seat == MiniGameBase.NoSeat) continue;
                int k = state.EagleCount++;
                state.EagleSlot[k] = (byte)slot;
                state.EagleId[k] = e.id;
                state.EagleSeat[k] = seat;
                state.EagleDoing[k] = e.doing == Doing.Fetching && e.arrived ? OverPawn : (byte)e.doing;
                Vector3 off = Gone(e.carry) ? Vector3.zero : e.pos - e.carry.HipsPosition;
                state.EagleX[k] = PawnRushNetState.Cm(off.x);
                state.EagleY[k] = PawnRushNetState.Cm(off.y);
                state.EagleZ[k] = PawnRushNetState.Cm(off.z);
            }
        }

        /// <summary>(Another PC.) The host's word on this section's eagles: new ones come, the named ones fetch, carry or
        /// leave as it says, the rest go.</summary>
        public void Heard(int slot, PawnRushNetState state)
        {
            if (!ready || ObstacleClock.Authority) return;
            float time = Time.time;
            for (int k = 0; k < state.EagleCount && k < PawnRushNetState.MaxEagles; k++)
            {
                if (state.EagleSlot[k] != slot) continue;
                byte id = state.EagleId[k], seat = state.EagleSeat[k];
                bool over = state.EagleDoing[k] == OverPawn;
                var doing = over ? Doing.Fetching : (Doing)state.EagleDoing[k];
                if (doing == Doing.None || doing > Doing.Leaving) continue;
                var e = ById(id);
                if (e == null)
                {
                    if (doing == Doing.Leaving) continue;
                    var carry = CarryOf(seat);
                    if (carry == null) continue;
                    int route = RouteFor(TeamOf(carry));
                    Vector3 hips = carry.HipsPosition;
                    if (!InSection(hips, route, out float s)) s = ways[route].Nearest(hips, out _);
                    e = Spawn(carry, seat, route, s, id);
                    if (over || doing != Doing.Fetching) BrokeBefore(e);
                    if (doing != Doing.Fetching)
                    {
                        e.pos = e.prev = e.bird.MiddleFor(hips + Vector3.up * HipsUnder, doing == Doing.CarryingLeft);
                        e.bird.MoveLegs(e.bird.Talon(e.pos, true), e.bird.Talon(e.pos, false), true);
                    }
                    else
                    {
                        // R1200: where the host's is, from the first (R1138 put it over the pawn when the host's was)
                        Told(e, state, k, time);
                        e.pos = e.prev = e.toldPos;
                        if (over) e.vel = Vector3.zero;
                        e.bird.MoveLegs(e.bird.Talon(e.pos, true), e.bird.Talon(e.pos, false), true);
                    }
                }
                e.seenAt = time;
                if (doing == Doing.Leaving) { Leave(e); continue; }
                if (e.doing == Doing.Leaving) continue;
                if (seat != e.seat)
                {
                    e.seat = seat;
                    e.carry = CarryOf(seat) ?? e.carry;
                }
                if (doing == Doing.Fetching && e.Carrying)
                {
                    e.arrived = false;
                    e.aimAt = 0f;
                    e.carrot = ways[e.route].Nearest(e.pos, out _);
                }
                if (doing != Doing.Fetching) lastEagle[e.carry] = e;
                e.hostOver = over;
                e.doing = doing;
                if (doing == Doing.Fetching) Told(e, state, k, time);
                else e.toldAt = -1f;
            }
        }

        // R1138 (a client): what the host's eagle broke through on its way to where it is (the gallery's partitions) goes here as
        // well, quietly. This PC did not see it fly there: it would keep them standing on its screen - and, once it was the host,
        // in everyone's way, unseen.
        void BrokeBefore(Eagle e)
        {
            Vector3 at = e.pos;
            for (float s = Mathf.Max(0f, e.sPawn - ComeFrom); s < e.sPawn; s += 2f)
            {
                e.pos = ways[e.route].At(s);
                SmashNear(e, true);
            }
            e.pos = at;
        }

        // ------------------------------------------------------------------ for the check (CourseEagleCheck)

        Eagle Last(object carry) => Riding(carry) ?? Fetcher(carry) ?? (lastEagle.TryGetValue(carry, out var e) ? e : null);

        /// <summary>An eagle is fetching or carrying this pawn.</summary>
        public bool HasEagle(ICarriable carry) => carry != null && Holding(carry) != null;

        /// <summary>Its eagle is over it, legs hanging to be taken; how long after it appeared it got there (s, -1 not yet).</summary>
        public bool Arrived(ICarriable carry) => carry != null && Fetcher(carry) is Eagle e && e.arrived;
        public float FetchedIn(ICarriable carry) => carry != null && Fetcher(carry) is Eagle e ? e.arrivedAt : -1f;

        public bool IsCarrying(ICarriable carry) => carry != null && Riding(carry) != null;

        /// <summary>The check's rider takes its eagle's leg at once, wherever the eagle is (on the PC that decides).</summary>
        public bool Board(ICarriable carry, bool left)
        {
            var e = carry != null ? Fetcher(carry) : null;
            if (e == null || !ObstacleClock.Authority) return false;
            var c = carry as Component;
            Board(e, carry, c != null ? c.GetComponentInParent<IHangPose>() : null, c != null ? c.GetComponentInParent<ICharacterDriver>() : null, left);
            return true;
        }

        /// <summary>Its eagle's middle (fetching, carrying it, or the last that carried it), heading and speed.</summary>
        public Vector3 EagleAt(ICarriable carry, out float yaw, out float speed)
        {
            yaw = 0f;
            speed = 0f;
            var e = carry != null ? Last(carry) : null;
            if (e == null) return Vector3.zero;
            Vector3 f = e.bird.Body * Vector3.forward;
            yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            speed = e.vel.magnitude;
            return e.pos;
        }

        /// <summary>The carry so far and in all (s on its own clock, which runs slow while a rider is held back), and how
        /// fast the clock runs now (1 not held back).</summary>
        public float RideTime(ICarriable carry) => carry != null && Last(carry) is Eagle e && e.run != null ? e.runT : 0f;
        public float RideSeconds(ICarriable carry) => carry != null && Last(carry) is Eagle e && e.run != null ? e.run.Total : 0f;
        public float RideRate(ICarriable carry) => carry != null && Riding(carry) is Eagle e ? e.rate : 1f;

        public IReadOnlyList<Vector3> WayPoints(int route) => route < ways.Count ? ways[route].P : null;
        public IReadOnlyList<Vector3> RidePoints(ICarriable carry) => carry != null && Last(carry) is Eagle e && e.run != null ? e.run.Path.P : null;
        /// <summary>The whole way flown from its start without a stop (s).</summary>
        public float WaySeconds(int route) => route < wayRuns.Count ? wayRuns[route].Total : 0f;
    }

    // Splinters thrown off what the eagle breaks: small boards in its material, flung out ahead and falling, gone in two
    // seconds. Drawn only (no bodies); the same on every PC by the seed.
    // R1200: a burst done with is kept for the next one (22 cubes with their colliders were made and thrown away for every
    // hole); the same boards, drawn the same.
    public sealed class CourseEagleShards : MonoBehaviour
    {
        const int Count = 22;
        const float Life = 1.8f;
        static readonly Stack<CourseEagleShards> spare = new Stack<CourseEagleShards>();
        readonly Transform[] parts = new Transform[Count];
        readonly MeshRenderer[] drawn = new MeshRenderer[Count];
        readonly Vector3[] from = new Vector3[Count], vel = new Vector3[Count], spin = new Vector3[Count], size = new Vector3[Count];
        float age;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => spare.Clear();

        /// <summary>One made now, for a burst to come.</summary>
        public static void MakeReady(Transform parent) => spare.Push(Make(parent));

        static CourseEagleShards Make(Transform parent)
        {
            var go = new GameObject("Eagle smash shards");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var shards = go.AddComponent<CourseEagleShards>();
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            for (int i = 0; i < Count; i++)
            {
                var p = new GameObject("Cube");
                p.transform.SetParent(go.transform, false);
                p.AddComponent<MeshFilter>().sharedMesh = cube;
                shards.drawn[i] = p.AddComponent<MeshRenderer>();
                shards.parts[i] = p.transform;
            }
            return shards;
        }

        public static void Burst(Transform parent, Vector3 at, Material look, uint seed)
        {
            CourseEagleShards shards = null;
            while (shards == null && spare.Count > 0) shards = spare.Pop();   // (one gone with its section is passed over)
            if (shards == null) shards = Make(parent);
            else if (shards.transform.parent != parent) shards.transform.SetParent(parent, false);
            shards.transform.position = at;
            var rng = new SeededRandom(seed);
            if (look == null) look = Arena.Lit("M_EagleShard", Arena.Hex("#8A5A32"), 0f, .8f);
            for (int i = 0; i < Count; i++)
            {
                shards.size[i] = new Vector3((float)rng.Range(.12f, .5f), (float)rng.Range(.12f, .7f), (float)rng.Range(.03f, .08f));
                shards.drawn[i].sharedMaterial = look;
                shards.from[i] = at + new Vector3((float)rng.Range(-1.2, 1.2), (float)rng.Range(-1.5, 1.2), (float)rng.Range(-.4, .4));
                shards.vel[i] = new Vector3((float)rng.Range(-5, 5), (float)rng.Range(0, 6), (float)rng.Range(-5, 5));
                shards.spin[i] = new Vector3((float)rng.Range(-720, 720), (float)rng.Range(-720, 720), (float)rng.Range(-720, 720));
            }
            shards.age = 0f;
            shards.Step(0f);
            shards.gameObject.SetActive(true);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= Life) { gameObject.SetActive(false); spare.Push(this); return; }
            Step(age);
        }

        void Step(float t)
        {
            float shrink = 1f - Mathf.Clamp01((t - Life * .6f) / (Life * .4f));
            for (int i = 0; i < Count; i++)
            {
                if (parts[i] == null) continue;
                parts[i].SetPositionAndRotation(from[i] + vel[i] * t + .5f * Physics.gravity * t * t, Quaternion.Euler(spin[i] * t));
                parts[i].localScale = size[i] * shrink;
            }
        }
    }
}
