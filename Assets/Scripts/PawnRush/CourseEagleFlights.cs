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
    // The eagles keep a timetable on the shared obstacle clock: from the first whole Period after the relief one eagle
    // sets off along each of the section's ways (CourseEaglePlanner) every Period seconds. Each trip: it flies in from
    // behind the entry, hovers FirstWait over the entry, flies the way stopping StopWait over each checkpoint it can
    // reach, comes down over the exit, lets its riders go and flies on out. Where it is is a function of the clock's time
    // alone, so every PC draws it alike and nothing is sent (HANDOFF section 4 rule 7).
    //
    // A pawn that takes one of its legs with the grab button (the hand on the leg, or the button held with the hands at
    // it) is carried hanging from that leg (ICarriable, IHangPose - the pawn's outer flight, as the King's cabinet's tubes)
    // until the exit; one caught far off the leg for a while is let go. Only the PC that simulates the characters carries
    // them (ObstacleClock.Authority: offline or the host); the others see the pawns where the snapshots put them.
    // Where the way breaks through something (the portrait gallery), the first eagle breaks it as it comes, on every PC.
    public sealed class CourseEagleFlights : MonoBehaviour
    {
        /// <summary>An eagle sets off along each way every Period seconds.</summary>
        public const float Period = 10f;
        /// <summary>Flying speed (m/s) and how fast it gets up to it and stops (m/s²).</summary>
        public const float Speed = 10f, Accel = 4f;
        /// <summary>Hovering over the entry, over each checkpoint on the way, and over the exit letting go (s).</summary>
        public const float FirstWait = 4f, StopWait = 2.2f, DropWait = 1.6f;
        /// <summary>Coming in from behind the entry and going on out past the exit (m).</summary>
        const float InRun = 16f, OutRun = 18f;
        /// <summary>A pawn's hips under the foot it holds, and its hands (m).</summary>
        public const float HipsUnder = .72f, HandsUnder = .05f;
        const float CarryGain = 9f, LetGoOff = 2.6f, LetGoAfter = 1f, Rest = 1.5f, Reach = 1.1f;
        const int MaxRiders = 2;

        sealed class Phase
        {
            public float t0, t1, s0, s1;
            public int kind;           // 0 hover, 1 move (speed up, cruise, slow down), 2 come in (slowing), 3 go out (speeding up)
            public int stop = -1;      // the stop it hovers at
        }

        sealed class Trip
        {
            public CourseEagleRoute route;
            public readonly List<Vector3> points = new List<Vector3>();
            public float[] along;
            public float length;
            public readonly List<Phase> phases = new List<Phase>();
            public float duration, dropAt, letGoAt, smashLead;
            public readonly List<(float t, CourseEagleRoute.Smash smash)> smashes = new List<(float, CourseEagleRoute.Smash)>();
            public bool[] smashed = new bool[0];
        }

        sealed class Ride
        {
            public ICarriable carry;
            public IHangPose hang;
            public object who;
            public int trip;
            public long round;
            public bool left;
            public float off;
        }

        PawnRushSection section;
        double anchor;
        bool ready;
        readonly List<CourseEagleRoute> routes = new List<CourseEagleRoute>();
        readonly List<Trip> trips = new List<Trip>();
        readonly Dictionary<long, CourseEagleBird> flying = new Dictionary<long, CourseEagleBird>();
        readonly Stack<CourseEagleBird> spare = new Stack<CourseEagleBird>();
        readonly List<long> gone = new List<long>();
        readonly List<Ride> rides = new List<Ride>();
        readonly Dictionary<object, float> doneAt = new Dictionary<object, float>();
        CourseEaglePlanner planner;
        Transform birds;
        AudioClip crash;

        public bool Ready => ready;
        public double Anchor => anchor;
        public IReadOnlyList<CourseEagleRoute> Routes => routes;
        public int Riding => rides.Count;
        public int Carried { get; private set; }
        public int Delivered { get; private set; }
        public int Smashed { get; private set; }
        public int Flying => flying.Count;

        /// <summary>The relief was given at `at` (the shared clock): plan the ways and keep the timetable from then.</summary>
        public void Begin(PawnRushSection owner, double at, bool atOnce)
        {
            section = owner;
            anchor = System.Math.Ceiling((at + 1.0) / Period) * Period;
            birds = new GameObject("Course eagles").transform;
            birds.SetParent(transform, false);
            crash = Resources.Load<AudioClip>("TutorialSfx/EagleCrash");
            planner = new CourseEaglePlanner(owner, atOnce ? 0 : 2500);
            var work = Plan();
            if (atOnce) { while (work.MoveNext()) { } }
            else StartCoroutine(work);
        }

        IEnumerator Plan()
        {
            float began = Time.realtimeSinceStartup;
            var all = planner.PlanAll(routes);
            while (all.MoveNext()) yield return all.Current;
            foreach (var route in routes) trips.Add(Timetable(route));
            ready = true;
            foreach (var trip in trips)
            {
                var r = trip.route;
                Debug.Log($"[PawnRush] 독수리 길 - {section.DisplayName}{(r.Team == Teams.None ? "" : " (" + Teams.Name(r.Team) + "팀)")}: " +
                          $"{r.Length:0} m, 정류장 {r.Stops.Count}, 지나친 체크포인트 {r.Skipped}, 못 찾은 구간 {r.Unplanned}, 부수는 곳 {r.Smashes.Count}, " +
                          $"한 번 {trip.duration:0.0}초, 짜는 데 {Time.realtimeSinceStartup - began:0.00}초 · 질의 {planner.Queries}" +
                          (r.Notes.Count > 0 ? " - " + string.Join(" / ", r.Notes) : ""));
            }
        }

        // ------------------------------------------------------------------ the timetable

        Trip Timetable(CourseEagleRoute route)
        {
            var trip = new Trip { route = route };
            if (route.Points.Count < 1 || route.Stops.Count < 1) return trip;
            // Coming in: from behind the entry, a little higher, as far back as the room allows.
            Vector3 entry = route.Stops[0].hover;
            Vector3 back = -(section.EntryWorld.rotation * Vector3.forward);
            back.y = 0f;
            back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back;
            Vector3 from = entry;
            foreach (float run in new[] { InRun, 11f, 6f })
            {
                Vector3 p = entry + back * run + Vector3.up * run * .25f;
                if (Free(p, entry)) { from = p; break; }
            }
            Vector3 drop = route.Stops[route.Stops.Count - 1].hover;
            Vector3 ahead = section.ExitWorld.rotation * Vector3.forward;
            ahead.y = 0f;
            ahead = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : Vector3.forward;
            Vector3 to = drop;
            foreach (float run in new[] { OutRun, 12f, 6f })
            {
                Vector3 p = drop + ahead * run + Vector3.up * run * .3f;
                if (Free(drop, p)) { to = p; break; }
            }
            if (from != entry) trip.points.Add(from);
            trip.points.AddRange(route.Points);
            if (to != drop) trip.points.Add(to);
            trip.along = new float[trip.points.Count];
            for (int i = 1; i < trip.points.Count; i++) trip.along[i] = trip.along[i - 1] + Vector3.Distance(trip.points[i - 1], trip.points[i]);
            trip.length = trip.points.Count > 0 ? trip.along[trip.points.Count - 1] : 0f;
            float lead = from != entry ? Vector3.Distance(from, entry) : 0f;
            float t = 0f;
            // In (slowing onto the entry), or appearing over it.
            float tin = lead > .1f ? 2f * lead / Speed : .8f;
            trip.phases.Add(new Phase { t0 = t, t1 = t + tin, s0 = 0f, s1 = lead, kind = 2 });
            t += tin;
            for (int i = 0; i < route.Stops.Count; i++)
            {
                var stop = route.Stops[i];
                float s = lead + stop.s;
                if (i > 0)
                {
                    float prev = lead + route.Stops[i - 1].s, len = s - prev;
                    float tm = MoveTime(len);
                    trip.phases.Add(new Phase { t0 = t, t1 = t + tm, s0 = prev, s1 = s, kind = 1 });
                    t += tm;
                }
                float wait = i == 0 ? FirstWait : stop.drop ? DropWait : StopWait;
                if (stop.drop) { trip.dropAt = t; trip.letGoAt = t + .5f; }
                trip.phases.Add(new Phase { t0 = t, t1 = t + wait, s0 = s, s1 = s, kind = 0, stop = i });
                t += wait;
            }
            float tail = trip.length - (lead + route.Stops[route.Stops.Count - 1].s);
            float tout = tail > .1f ? 2f * tail / Speed : .8f;
            trip.phases.Add(new Phase { t0 = t, t1 = t + tout, s0 = trip.length - tail, s1 = trip.length, kind = 3 });
            t += tout;
            trip.duration = t;
            // Breaking through: just before the first eagle gets there.
            foreach (var smash in route.Smashes)
                trip.smashes.Add((TimeAt(trip, lead + smash.s0 - 1.2f), smash));
            trip.smashed = new bool[trip.smashes.Count];
            return trip;
        }

        bool Free(Vector3 a, Vector3 b)
        {
            float d = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(d / .6f));
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)n);
                var hits = Physics.OverlapCapsule(p + Vector3.up * CourseEaglePlanner.WingTop, p - Vector3.up * CourseEaglePlanner.HangDepth,
                                                  CourseEaglePlanner.Girth, ~0, QueryTriggerInteraction.Ignore);
                foreach (var h in hits) if (planner.Kind(h) != 0) return false;
            }
            return true;
        }

        static float MoveTime(float len)
        {
            float d = Speed * Speed / Accel;   // speeding up and slowing down together
            return len >= d ? len / Speed + Speed / Accel : 2f * Mathf.Sqrt(len / Accel);
        }

        // Metres along a move of `len` after `t` seconds, and the speed then.
        static float MoveAt(float len, float t, out float v)
        {
            float d = Speed * Speed / Accel;
            if (len >= d)
            {
                float ta = Speed / Accel, tc = len / Speed - ta;   // the cruise's length in time
                if (t < ta) { v = Accel * t; return .5f * Accel * t * t; }
                if (t < ta + tc) { v = Speed; return .5f * Accel * ta * ta + Speed * (t - ta); }
                float u = Mathf.Min(t - ta - tc, ta);
                v = Speed - Accel * u;
                return .5f * Accel * ta * ta + Speed * tc + Speed * u - .5f * Accel * u * u;
            }
            float th = Mathf.Sqrt(len / Accel);
            if (t < th) { v = Accel * t; return .5f * Accel * t * t; }
            float w = Mathf.Min(t - th, th);
            v = Accel * (th - w);
            return .5f * len + Accel * th * w - .5f * Accel * w * w;
        }

        // Where a trip is `tau` seconds in: metres along its way, speed, the phase.
        static float Along(Trip trip, float tau, out float v, out Phase phase)
        {
            v = 0f;
            phase = null;
            foreach (var p in trip.phases)
            {
                phase = p;
                if (tau > p.t1) continue;
                float u = Mathf.Max(0f, tau - p.t0), len = p.s1 - p.s0, dur = Mathf.Max(1e-3f, p.t1 - p.t0);
                switch (p.kind)
                {
                    case 0: return p.s0;
                    case 1: return p.s0 + MoveAt(len, u, out v);
                    case 2: { float x = u / dur; v = 2f * len / dur * (1f - x); return p.s0 + len * (1f - (1f - x) * (1f - x)); }
                    default: { float x = u / dur; v = 2f * len / dur * x; return p.s0 + len * x * x; }
                }
            }
            return trip.length;
        }

        static float TimeAt(Trip trip, float s)
        {
            float lo = 0f, hi = trip.duration;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * .5f;
                if (Along(trip, mid, out _, out _) < s) lo = mid; else hi = mid;
            }
            return hi;
        }

        static Vector3 PointAt(Trip trip, float s, out Vector3 dir)
        {
            var pts = trip.points;
            dir = Vector3.forward;
            int n = pts.Count;
            if (n == 0) return Vector3.zero;
            if (n == 1) return pts[0];
            int lo = 0, hi = n - 1;
            if (s <= 0f) { lo = 0; hi = 1; }
            else if (s >= trip.length) { lo = n - 2; hi = n - 1; }
            else while (hi - lo > 1) { int mid = (lo + hi) / 2; if (trip.along[mid] <= s) lo = mid; else hi = mid; }
            Vector3 d = pts[hi] - pts[lo];
            if (d.sqrMagnitude > 1e-8f) dir = d.normalized;
            float span = Mathf.Max(1e-4f, trip.along[hi] - trip.along[lo]);
            return Vector3.Lerp(pts[lo], pts[hi], Mathf.Clamp01((s - trip.along[lo]) / span));
        }

        // Everything about an eagle `tau` seconds into its trip: its middle, the turn of its body (as drawn - the legs are
        // where this puts the feet), how much it hovers, climbs and turns.
        struct State
        {
            public Vector3 pos, vel;
            public float yaw, pitch, roll, hover, climb, turn, work, scale;
            public Phase phase;
        }

        static State StateAt(Trip trip, float tau)
        {
            var st = new State();
            float s = Along(trip, tau, out float v, out var phase);
            st.phase = phase;
            st.pos = PointAt(trip, s, out Vector3 dir);
            // Heading: along the way; hovering, toward where it goes next (the way a few metres on).
            Vector3 look = dir;
            if (v < 1f) { PointAt(trip, s + 2f, out Vector3 next); look = next; }
            Vector3 flat = new Vector3(look.x, 0f, look.z);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            st.yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            PointAt(trip, s + 4f, out Vector3 later);
            Vector3 laterFlat = new Vector3(later.x, 0f, later.z);
            float turnDeg = laterFlat.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(flat, laterFlat, Vector3.up) : 0f;
            float fast = Mathf.Clamp01(v / Speed);
            st.hover = 1f - Mathf.Clamp01(v / 4f);
            st.climb = Mathf.Atan2(dir.y, Mathf.Max(.05f, new Vector2(dir.x, dir.z).magnitude)) * Mathf.Rad2Deg * fast;
            st.turn = Mathf.Clamp(turnDeg / 30f, -1f, 1f) * fast;
            st.pitch = -st.climb * .8f - 28f * st.hover;
            st.roll = -st.turn * 32f;
            st.work = phase != null && phase.kind == 1 && tau - phase.t0 < Speed / Accel ? 1f : phase != null && phase.kind == 3 ? 1f : .3f;
            st.vel = dir * v;
            st.scale = 1f;
            if (phase != null && phase.kind == 2 && phase.s1 - phase.s0 < .1f) st.scale = Mathf.Clamp01((tau - phase.t0) / (phase.t1 - phase.t0));
            if (phase != null && phase.kind == 3) st.scale = Mathf.Clamp01((phase.t1 - tau) / .6f);
            if (tau >= trip.duration) st.scale = 0f;
            return st;
        }

        static Quaternion Body(in State st) => Quaternion.Euler(0f, st.yaw, 0f) * Quaternion.Euler(st.pitch, 0f, st.roll);

        static Vector3 Foot(in State st, bool left) => st.pos + Body(st) * CourseEagleBird.TalonLocal(left);

        // ------------------------------------------------------------------ the trips in the air

        long Key(int route, long round) => round * 8 + route;

        double TripStart(long round) => anchor + round * (double)Period;

        void LateUpdate()
        {
            if (!ready || section == null) return;
            double now = ObstacleClock.Now;
            gone.Clear();
            foreach (var kv in flying) gone.Add(kv.Key);
            for (int r = 0; r < trips.Count; r++)
            {
                var trip = trips[r];
                if (trip.duration <= 0f) continue;
                long last = (long)System.Math.Floor((now - anchor) / Period);
                long firstRound = (long)System.Math.Ceiling((now - anchor - trip.duration) / Period);
                for (long round = System.Math.Max(0, firstRound); round <= last; round++)
                {
                    float tau = (float)(now - TripStart(round));
                    if (tau < 0f || tau >= trip.duration) continue;
                    long key = Key(r, round);
                    gone.Remove(key);
                    if (!flying.TryGetValue(key, out var bird))
                    {
                        bird = spare.Count > 0 ? spare.Pop() : CourseEagleBird.Make(birds, "Course eagle");
                        bird.NewTrip((int)(round % 97));
                        var at = StateAt(trip, tau);
                        bird.MoveLegs(Foot(at, true), Foot(at, false), true);
                        bird.Show(true);
                        flying[key] = bird;
                    }
                    var st = StateAt(trip, tau);
                    bool carrying = false;
                    foreach (var ride in rides) carrying |= ride.trip == r && ride.round == round;
                    bird.Pose(st.pos, st.yaw, st.pitch, st.roll, st.hover, st.climb, st.turn, st.work, carrying, st.scale, Time.deltaTime);
                    if (st.phase != null && st.phase.kind == 2 && tau > st.phase.t1 - .9f) bird.Cry();
                }
                // Breaking through: once, as the first eagle gets there.
                for (int i = 0; i < trip.smashes.Count; i++)
                {
                    if (trip.smashed[i] || now < anchor + trip.smashes[i].t) continue;
                    trip.smashed[i] = true;
                    Smash(trip.smashes[i].smash);
                }
            }
            foreach (long key in gone)
            {
                var bird = flying[key];
                flying.Remove(key);
                bird.Show(false);
                spare.Push(bird);
            }
        }

        // ------------------------------------------------------------------ the legs and the riders (physics)

        void FixedUpdate()
        {
            if (!ready || section == null) return;
            double now = ObstacleClock.Now;
            // The legs where the feet are.
            foreach (var kv in flying)
            {
                int r = (int)(kv.Key % 8);
                long round = kv.Key / 8;
                if (r >= trips.Count) continue;
                float tau = (float)(now - TripStart(round));
                var st = StateAt(trips[r], tau);
                kv.Value.MoveLegs(Foot(st, true), Foot(st, false), false);
            }
            if (!ObstacleClock.Authority) return;
            float time = Time.time, dt = Time.fixedDeltaTime;
            // Taking a leg.
            foreach (var kv in flying)
            {
                int r = (int)(kv.Key % 8);
                long round = kv.Key / 8;
                if (r >= trips.Count) continue;
                var trip = trips[r];
                float tau = (float)(now - TripStart(round));
                if (tau >= trip.letGoAt - .2f) continue;   // over the exit already: nobody new
                int riders = 0;
                foreach (var ride in rides) if (ride.trip == r && ride.round == round) riders++;
                if (riders >= MaxRiders) continue;
                foreach (bool left in new[] { true, false })
                {
                    var leg = kv.Value.Leg(left);
                    Vector3 grip = leg.position + Vector3.down * (CourseEagleBird.LegReach * .5f);
                    foreach (var driver in YardKit.CharactersNear(grip, Reach))
                    {
                        if (riders >= MaxRiders) break;
                        var c = driver as Component;
                        if (c == null) continue;
                        var carry = c.GetComponentInParent<ICarriable>();
                        if (carry == null || IsRiding(carry) || doneAt.TryGetValue(carry, out float at) && time - at < Rest) continue;
                        bool holds = YardKit.GripOn(driver, leg) != null;
                        if (!holds)
                        {
                            // The grab button held with the hands at the leg (a little forgiving: the hands do not always
                            // close round a thin moving leg).
                            var pawn = c.GetComponentInParent<IMiniGamePawn>();
                            if (pawn == null || !pawn.GrabHeld || pawn.Down) continue;
                            Vector3 hips = carry.HipsPosition, foot = leg.position;
                            Vector3 flat = hips - foot; flat.y = 0f;
                            if (flat.magnitude > .9f || foot.y - hips.y > 1.6f || foot.y - hips.y < -.2f) continue;
                        }
                        rides.Add(new Ride { carry = carry, hang = c.GetComponentInParent<IHangPose>(), who = carry, trip = r, round = round, left = left });
                        riders++;
                        Carried++;
                    }
                }
            }
            // Carrying.
            for (int i = rides.Count - 1; i >= 0; i--)
            {
                var ride = rides[i];
                if (ride.carry == null || ride.carry is Object o && o == null) { rides.RemoveAt(i); continue; }
                var trip = trips[ride.trip];
                float tau = (float)(now - TripStart(ride.round));
                var st = StateAt(trip, tau);
                if (tau >= trip.letGoAt)
                {
                    Vector3 on = new Vector3(st.vel.x, 0f, st.vel.z);
                    Vector3 fwd = Quaternion.Euler(0f, st.yaw, 0f) * Vector3.forward;
                    LetGo(ride, fwd * 1.5f + on * .3f, time);
                    rides.RemoveAt(i);
                    Delivered++;
                    continue;
                }
                Vector3 foot = Foot(st, ride.left);
                Vector3 want = foot - Vector3.up * HipsUnder;
                ride.off = (want - ride.carry.HipsPosition).sqrMagnitude > LetGoOff * LetGoOff ? ride.off + dt : 0f;
                if (ride.off > LetGoAfter)
                {
                    LetGo(ride, st.vel * .3f, time);
                    rides.RemoveAt(i);
                    continue;
                }
                ride.carry.CarryTo(want, st.vel, CarryGain);
                ride.hang?.HangFrom(foot - Vector3.up * HandsUnder);
            }
            if (doneAt.Count > 64)
            {
                var old = new List<object>();
                foreach (var kv in doneAt) if (time - kv.Value > Rest + 5f) old.Add(kv.Key);
                foreach (var k in old) doneAt.Remove(k);
            }
        }

        bool IsRiding(ICarriable carry)
        {
            foreach (var ride in rides) if (ride.carry == carry) return true;
            return false;
        }

        void LetGo(Ride ride, Vector3 velocity, float time)
        {
            ride.carry.EndCarry(velocity);
            doneAt[ride.who] = time;
        }

        void OnDisable()
        {
            foreach (var ride in rides)
                if (ride.carry != null && !(ride.carry is Object o && o == null)) ride.carry.EndCarry(Vector3.zero);
            rides.Clear();
        }

        // ------------------------------------------------------------------ breaking through

        void Smash(CourseEagleRoute.Smash smash)
        {
            Material look = null;
            foreach (var r in smash.renderers)
            {
                if (r == null) continue;
                if (look == null) look = r.sharedMaterial;
                r.enabled = false;
            }
            foreach (var c in smash.colliders)
            {
                if (c == null) continue;
                if (look == null && c.TryGetComponent(out Renderer own)) look = own.sharedMaterial;
                c.enabled = false;
                if (c.TryGetComponent(out Renderer r)) r.enabled = false;
            }
            Smashed++;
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

        // ------------------------------------------------------------------ for the check

        /// <summary>The check's rider: put on a leg of a trip at once, as if it had taken it (on the PC that carries).</summary>
        public void Board(ICarriable carry, int route, long round, bool left)
        {
            if (carry == null || route >= trips.Count || IsRiding(carry)) return;
            rides.Add(new Ride { carry = carry, hang = (carry as Component)?.GetComponentInParent<IHangPose>(), who = carry, trip = route, round = round, left = left });
            Carried++;
        }

        public bool IsCarrying(ICarriable carry) => IsRiding(carry);

        /// <summary>When trip `round` of a way starts (the shared clock), and when it hovers over its entry.</summary>
        public double TripStartsAt(long round) => TripStart(round);

        public float FirstHoverAt(int route) => route < trips.Count && trips[route].phases.Count > 1 ? trips[route].phases[1].t0 : 0f;

        /// <summary>The eagle's middle and heading on trip 0 of a way, `tau` seconds in.</summary>
        public Vector3 EagleAt(int route, float tau, out float yaw)
        {
            yaw = 0f;
            if (route >= trips.Count) return Vector3.zero;
            var st = StateAt(trips[route], tau);
            yaw = st.yaw;
            return st.pos;
        }

        public float TripSeconds(int route) => route < trips.Count ? trips[route].duration : 0f;

        public IReadOnlyList<Vector3> TripPoints(int route) => route < trips.Count ? trips[route].points : null;
    }

    // Splinters thrown off what the eagle breaks: small boards in its material, flung out ahead and falling, gone in two
    // seconds. Drawn only (no bodies); the same on every PC by the seed.
    public sealed class CourseEagleShards : MonoBehaviour
    {
        const int Count = 22;
        const float Life = 1.8f;
        readonly Transform[] parts = new Transform[Count];
        readonly Vector3[] from = new Vector3[Count], vel = new Vector3[Count], spin = new Vector3[Count], size = new Vector3[Count];
        float age;

        public static void Burst(Transform parent, Vector3 at, Material look, uint seed)
        {
            var go = new GameObject("Eagle smash shards");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var shards = go.AddComponent<CourseEagleShards>();
            var rng = new SeededRandom(seed);
            if (look == null) look = Arena.Lit("M_EagleShard", Arena.Hex("#8A5A32"), 0f, .8f);
            for (int i = 0; i < Count; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(go.transform, false);
                p.transform.localScale = new Vector3((float)rng.Range(.12f, .5f), (float)rng.Range(.12f, .7f), (float)rng.Range(.03f, .08f));
                p.GetComponent<Renderer>().sharedMaterial = look;
                shards.parts[i] = p.transform;
                shards.size[i] = p.transform.localScale;
                shards.from[i] = at + new Vector3((float)rng.Range(-1.2, 1.2), (float)rng.Range(-1.5, 1.2), (float)rng.Range(-.4, .4));
                shards.vel[i] = new Vector3((float)rng.Range(-5, 5), (float)rng.Range(0, 6), (float)rng.Range(-5, 5));
                shards.spin[i] = new Vector3((float)rng.Range(-720, 720), (float)rng.Range(-720, 720), (float)rng.Range(-720, 720));
            }
            shards.Step(0f);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= Life) { Destroy(gameObject); return; }
            Step(age);
        }

        void Step(float t)
        {
            float shrink = 1f - Mathf.Clamp01((t - Life * .6f) / (Life * .4f));
            for (int i = 0; i < Count; i++)
            {
                if (parts[i] == null) continue;
                parts[i].position = from[i] + vel[i] * t + .5f * Physics.gravity * t * t;
                parts[i].rotation = Quaternion.Euler(spin[i] * t);
                parts[i].localScale = size[i] * shrink;
            }
        }
    }
}
