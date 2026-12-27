using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The bots' eyes, step 1 (Tools/BotPlay/EYES_SPEC.md, 2026-12-17; only with -botEyes): what moves on the course, where
    // it will be, and where there is floor. One a match (BotWorld.Eyes), shared by every smart bot.
    //  index    every Obstacle and ObstacleMotion is an exact mover: its pose at any time is its own Evaluate, read through
    //           reflection (both are pure functions of the obstacle clock; the two Obstacle types whose Evaluate writes their
    //           own state, RoamingCarriage and TimedGate, are watched instead). Every other non-pawn rigidbody, and every
    //           collider whose transform moves, becomes a watched mover once it is seen moving (looked over every second).
    //           A mover's solid colliders are kept as shapes in its root's frame: box, sphere and capsule as they are, a mesh
    //           as its bounds box.
    //  predict  exact: Evaluate, cached at 0.05 s steps. Watched: a 45 s record at about 20 Hz; a motion that repeats within
    //           0.05 m with a period of 0.4-20 s is replayed from the record, anything else is carried on at its velocity
    //           for up to 0.6 s (a falling body under gravity) with an uncertainty that grows with the time ahead.
    //  verify   every 0.5 s each mover near a bot is checked against where it really is (exact: now; watched: the prediction
    //           made 0.5 s before); off by 0.15 m or 8 degrees and it is not trusted for 3 s - eyes_mismatch, eyes_verify.
    //  ask      BotEyes.Query.cs: Overlap, FloorAt, InZone, Carry, Near.
    public sealed partial class BotEyes
    {
        public enum Kind { Obstacle, Motion, Body, Transform, Dynamic, Shuttle, Plank, Knight }

        public static string KindName(Kind k) =>
            k == Kind.Obstacle ? "exact_obstacle" : k == Kind.Motion ? "exact_motion" : k == Kind.Body ? "watched_body"
            : k == Kind.Transform ? "watched_transform" : k == Kind.Shuttle ? "exact_shuttle" : k == Kind.Plank ? "reckoned_plank" : k == Kind.Knight ? "ridden_knight" : "watched_dynamic";

        // The two Obstacle types whose Evaluate changes their own state (reports/eyes_step1.md, the Evaluate audit).
        static readonly HashSet<string> UnsafeEvaluate = new HashSet<string> { "RoamingCarriage", "TimedGate" };

        public const double Quantum = .05;
        const int CacheSize = 512, RingSize = 900;
        const double SampleEvery = .045, VerifyEvery = .5, NearEvery = .5, RescanEvery = 1.0, ScanEvery = .25, PeriodEvery = 3.0;
        const float MismatchMetres = .15f, MismatchDegrees = 8f, NearRadius = 25f;
        const double UntrustSeconds = 3.0, MismatchLogEvery = 10.0;
        public const float ExtrapolateMax = .6f;

        public struct Shape
        {
            public byte Type;        // 0 box (a mesh: its bounds box), 1 sphere, 2 capsule, 3 cylinder (a round mesh)
            public Vector3 C;        // centre in the mover's root frame (position and rotation only)
            public Quaternion R;     // the shape's axes in the root frame (a capsule or a cylinder lies along its Y)
            public Vector3 H;        // box: half extents; sphere: x = radius; capsule: x = radius, y = half its segment;
                                     // cylinder: x = radius, y = half its height
            public float Bound;      // radius of a sphere round C that holds it
        }

        public sealed class Mover
        {
            public int Id;
            public Kind K;
            public string Type, Name;
            public int Section = -1;
            public Transform Root;
            public Rigidbody Body;
            public Collider Single;          // a watched transform's own collider
            public Obstacle Obs;
            public ObstacleMotion Motion;
            internal LibraryShuttleDriver Shuttle;   // (R1152: the war room's carriage, where the prepared ways ride it)
            internal SeesawPlank See;        // (the gallery's seesaw: BotEyes.Plank.cs)
            internal Func<double, float> Told;
            internal float[] Ahead;
            internal double AheadAt;
            internal TrainingKnight Knight;  // (the stables' knights: BotEyes.Knights.cs)
            internal List<Leap> Rode;
            internal double Went = double.NegativeInfinity, WentAsked = double.NegativeInfinity;
            internal int WentTo = -1;
            public float Phase;
            public Shape[] Shapes = new Shape[0];
            internal Shape[] BoundOf;        // (the shapes ShapeReach was measured for)
            internal float ShapeReach;       // the furthest any shape reaches from the root
            public readonly List<int> Colliders = new List<int>();
            public Vector3 LocalMin, LocalMax, Far;
            public Bounds Swept;
            public bool HasSwept;
            public float MaxSpeed;           // m/s at its fastest point (between the 0.05 s steps an overlap is asked at)
            public bool Active, Present = true, Near, Dead, Stationary, Prepared;
            public Vector3 BaseP;
            public Quaternion BaseR;
            public bool Exact => K == Kind.Obstacle || K == Kind.Motion || K == Kind.Shuttle || K == Kind.Plank || K == Kind.Knight;
            public bool Tips => K == Kind.Plank;   // (it answers to whoever is on it: known for some seconds only)
            // poses asked for, at 0.05 s steps (a direct-mapped cache)
            internal long[] CQ;
            internal int[] CV;
            internal Vector3[] CP;
            internal Quaternion[] CR;
            internal float[] CU;
            internal int Version;
            // the record: watched ones always, exact ones while near a bot (their stand-in when not trusted)
            internal double[] RT;
            internal Vector3[] RP;
            internal Quaternion[] RR;
            internal int RN, RHead;
            internal double LastT = double.NegativeInfinity;
            public float Period;             // s; 0: none found
            internal double PeriodAt;
            public double UntrustedUntil = double.NegativeInfinity;
            internal double NextMissLog = double.NegativeInfinity;
            internal bool HasPred;
            internal double PredT;
            internal Vector3 PredP;
            internal Quaternion PredR;
            internal string PredHow;
            public int Checks, Misses;
        }

        struct StaticWatch
        {
            public Collider C;
            public Vector3 P;
            public Quaternion R;
        }

        readonly BotWorld world;
        readonly PawnRushRound round;
        public readonly List<Mover> Movers = new List<Mover>();             // active: exact, and watched ones seen moving
        readonly List<Mover> waiting = new List<Mover>();                   // watched bodies not seen moving yet
        readonly List<StaticWatch> statics = new List<StaticWatch>();       // colliders on no body (watched once moved)
        readonly Dictionary<int, Mover> byCollider = new Dictionary<int, Mover>();
        readonly HashSet<int> bodiesSeen = new HashSet<int>();
        readonly HashSet<int> transformsSeen = new HashSet<int>();
        readonly Dictionary<string, int[]> verifyStats = new Dictionary<string, int[]>();
        readonly List<Bounds> hazards = new List<Bounds>();
        double nextNear, nextVerify, nextRescan, nextScan;
        int scanPart, nextId;
        public int Promotions, Untrusts, PeriodsFound, Spawned;
        public string Reflection = "";

        // ------------------------------------------------------------------ the index

        public BotEyes(BotWorld world, PawnRushRound round)
        {
            this.world = world;
            this.round = round;
            Reflect();
            var taken = new HashSet<int>();
            foreach (var o in round.GetComponentsInChildren<Obstacle>(true))
            {
                if (o == null || Pawnish(o.transform) || Knight(o, taken)) continue;
                var body = o.GetComponent<Rigidbody>();
                string type = o.GetType().Name;
                bool exact = obsEvalMI != null && phaseFI != null && !UnsafeEvaluate.Contains(type);
                var m = NewMover(exact ? Kind.Obstacle : Kind.Body, o.transform, body, null, type);
                if (exact) m.Obs = o;
                if (body != null) taken.Add(body.GetInstanceID());
                Activate(m);
            }
            foreach (var mo in round.GetComponentsInChildren<ObstacleMotion>(true))
            {
                if (mo == null || Pawnish(mo.transform)) continue;
                var body = mo.GetComponent<Rigidbody>();
                bool exact = motionEvalMI != null;
                var m = NewMover(exact ? Kind.Motion : Kind.Body, mo.transform, body, null, "ObstacleMotion." + mo.kind);
                if (exact) m.Motion = mo;
                if (body != null) taken.Add(body.GetInstanceID());
                Activate(m);
            }
            if (RouteBook.Rides) Shuttles(taken);   // (BotEyes.Route.cs)
            Planks(taken);                          // (BotEyes.Plank.cs)
            foreach (int id in taken) bodiesSeen.Add(id);
            // water and kill volumes: where a ride ends (a boat sinking at its tunnel)
            foreach (var w in round.GetComponentsInChildren<WaterZone>(true))
            {
                var c = w != null ? w.GetComponent<Collider>() : null;
                if (c != null) hazards.Add(c.bounds);
            }
            foreach (var k in round.GetComponentsInChildren<KillVolume>(true))
            {
                var c = k != null ? k.GetComponent<Collider>() : null;
                if (c != null) hazards.Add(c.bounds);
            }
            foreach (var rb in round.GetComponentsInChildren<Rigidbody>(true)) Watch(rb);
            foreach (var c in round.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || c.isTrigger || c.GetComponentInParent<Rigidbody>(true) != null || Pawnish(c.transform)) continue;
                if (byCollider.ContainsKey(c.GetInstanceID())) continue;
                statics.Add(new StaticWatch { C = c, P = c.transform.position, R = c.transform.rotation });
            }
            double now = ObstacleClock.Now;
            foreach (var m in Movers) Prepare(m, now);
            LogIndex();
        }

        Mover NewMover(Kind k, Transform root, Rigidbody body, Collider single, string type)
        {
            var m = new Mover
            {
                Id = nextId++, K = k, Root = root, Body = body, Single = single, Type = type, Name = root.name,
                Section = SectionOf(root), BaseP = body != null ? body.position : root.position,
                BaseR = body != null ? body.rotation : root.rotation,
            };
            ReadShapes(m);
            return m;
        }

        void Activate(Mover m)
        {
            m.Active = true;
            Movers.Add(m);
            foreach (int id in m.Colliders) byCollider[id] = m;
        }

        int SectionOf(Transform t)
        {
            var s = t.GetComponentInParent<PawnRushSection>(true);
            if (s == null) return -1;
            for (int i = 0; i < round.Sections.Count; i++) if (round.Sections[i] == s) return i;
            return -1;
        }

        // A pawn's - or a course eagle's: its legs hang over whoever it comes for and are nothing to keep out of the way of. Taken for
        // something that moves, they "met" every way on of a bot it had let down, which stood under it for 15 s (12-28).
        static bool Pawnish(Transform t) => t.GetComponentInParent<RagdollPawn>(true) != null || t.GetComponentInParent<CourseEagleBird>(true) != null;

        // A rigidbody that is no exact mover's: watched from now on, a mover once it moves.
        void Watch(Rigidbody rb)
        {
            if (rb == null || !bodiesSeen.Add(rb.GetInstanceID()) || Pawnish(rb.transform)) return;
            var m = NewMover(rb.isKinematic ? Kind.Body : Kind.Dynamic, rb.transform, rb, null, DriverName(rb.transform));
            if (m.Shapes.Length == 0) return;
            waiting.Add(m);
        }

        // The component that most likely drives a watched part: the first script on it or up to three parents above.
        static string DriverName(Transform t)
        {
            for (int up = 0; up < 4 && t != null; up++, t = t.parent)
                foreach (var b in t.GetComponents<MonoBehaviour>())
                    if (b != null && !Markers.Contains(b.GetType().Name)) return b.GetType().Name;
            return "Rigidbody";
        }

        // Surface markers that drive nothing (the driver is looked for further up).
        static readonly HashSet<string> Markers = new HashSet<string>
            { "NoClimbSurface", "GrabOnlySurface", "CourseFloor", "WetFloor", "ClimbSurface", "SoftLanding" };

        void ReadShapes(Mover m)
        {
            var list = new List<Shape>();
            m.Colliders.Clear();
            // (the colliders hang off the transforms: their poses are read against the root's transform pose, the same
            // frame - an interpolated body's transform can lag its physics pose)
            Vector3 rootP = m.Root.position;
            var inv = Quaternion.Inverse(m.Root.rotation);
            if (m.Single != null)
            {
                if (ShapeOf(m.Single, rootP, inv, out var s1)) { list.Add(s1); m.Colliders.Add(m.Single.GetInstanceID()); }
            }
            else
                foreach (var c in m.Root.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || c.isTrigger || m.K != Kind.Shuttle && c.GetComponentInParent<Rigidbody>(true) != m.Body) continue;
                    if (!ShapeOf(c, rootP, inv, out var s)) continue;
                    if (m.K != Kind.Plank || !OnPlank(c)) list.Add(s);
                    m.Colliders.Add(c.GetInstanceID());
                }
            m.Shapes = list.ToArray();
            Vector3 lo = Vector3.zero, hi = Vector3.zero;
            for (int i = 0; i < m.Shapes.Length; i++)
            {
                LocalBox(m.Shapes[i], out var a, out var b);
                if (i == 0) { lo = a; hi = b; }
                else { lo = Vector3.Min(lo, a); hi = Vector3.Max(hi, b); }
            }
            m.LocalMin = lo;
            m.LocalMax = hi;
            // the corner farthest from the root: how far a turn moves it
            float best = -1f;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z);
                if (c.sqrMagnitude > best) { best = c.sqrMagnitude; m.Far = c; }
            }
        }

        static bool ShapeOf(Collider c, Vector3 rootP, Quaternion inv, out Shape s)
        {
            s = default;
            var t = c.transform;
            var ls = t.lossyScale;
            ls = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
            Quaternion wr = t.rotation;
            switch (c)
            {
                case BoxCollider b:
                    s.Type = 0;
                    s.H = Vector3.Scale(b.size * .5f, ls);
                    Place(ref s, t.TransformPoint(b.center), wr, rootP, inv);
                    break;
                case SphereCollider sp:
                    s.Type = 1;
                    s.H = new Vector3(sp.radius * Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z)), 0f, 0f);
                    Place(ref s, t.TransformPoint(sp.center), wr, rootP, inv);
                    break;
                case CapsuleCollider cp:
                {
                    int d = cp.direction;
                    float along = d == 0 ? ls.x : d == 1 ? ls.y : ls.z;
                    float across = d == 0 ? Mathf.Max(ls.y, ls.z) : d == 1 ? Mathf.Max(ls.x, ls.z) : Mathf.Max(ls.x, ls.y);
                    float r = cp.radius * across;
                    s.Type = 2;
                    s.H = new Vector3(r, Mathf.Max(0f, cp.height * along * .5f - r), 0f);
                    var toAxis = d == 0 ? Quaternion.Euler(0f, 0f, 90f) : d == 2 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
                    Place(ref s, t.TransformPoint(cp.center), wr * toAxis, rootP, inv);
                    break;
                }
                case MeshCollider mc:
                {
                    if (mc.sharedMesh == null) return false;
                    var mb = mc.sharedMesh.bounds;
                    // A cylinder's mesh (the course builder's round parts: Unity's "Cylinder", MapLook's "PR_CylinderSmooth")
                    // is a cylinder, not its bounds box: a box's corners stand 1.4 times as far out, over the water between
                    // the garden's bobbing platforms.
                    bool round = mc.sharedMesh.name.IndexOf("cylinder", StringComparison.OrdinalIgnoreCase) >= 0
                                 && Mathf.Abs(mb.extents.x - mb.extents.z) <= .02f * Mathf.Max(mb.extents.x, 1e-3f)
                                 && Mathf.Abs(ls.x - ls.z) <= .01f * Mathf.Max(ls.x, 1e-3f);
                    s.Type = round ? (byte)3 : (byte)0;
                    s.H = round ? new Vector3(mb.extents.x * ls.x, mb.extents.y * ls.y, 0f) : Vector3.Scale(mb.extents, ls);
                    Place(ref s, t.TransformPoint(mb.center), wr, rootP, inv);
                    break;
                }
                default: return false;
            }
            s.Bound = s.Type == 0 ? s.H.magnitude : s.Type == 1 ? s.H.x : s.Type == 2 ? s.H.x + s.H.y
                    : Mathf.Sqrt(s.H.x * s.H.x + s.H.y * s.H.y);
            return true;
        }

        static void Place(ref Shape s, Vector3 worldCentre, Quaternion worldRot, Vector3 rootP, Quaternion inv)
        {
            s.C = inv * (worldCentre - rootP);
            s.R = inv * worldRot;
        }

        // A shape's box in the root frame.
        static void LocalBox(in Shape s, out Vector3 lo, out Vector3 hi)
        {
            Vector3 e;
            if (s.Type == 1) e = Vector3.one * s.H.x;
            else if (s.Type == 2)
            {
                var ax = s.R * Vector3.up;
                e = new Vector3(Mathf.Abs(ax.x), Mathf.Abs(ax.y), Mathf.Abs(ax.z)) * s.H.y + Vector3.one * s.H.x;
            }
            else if (s.Type == 3)
            {
                var ax = s.R * Vector3.up;
                e = new Vector3(Mathf.Abs(ax.x) * s.H.y + s.H.x * Mathf.Sqrt(Mathf.Max(0f, 1f - ax.x * ax.x)),
                                Mathf.Abs(ax.y) * s.H.y + s.H.x * Mathf.Sqrt(Mathf.Max(0f, 1f - ax.y * ax.y)),
                                Mathf.Abs(ax.z) * s.H.y + s.H.x * Mathf.Sqrt(Mathf.Max(0f, 1f - ax.z * ax.z)));
            }
            else e = AbsRotate(s.R, s.H);
            lo = s.C - e;
            hi = s.C + e;
        }

        // |R| e: the half extents of a box with half extents e turned by R.
        static Vector3 AbsRotate(Quaternion r, Vector3 e)
        {
            Vector3 x = r * Vector3.right, y = r * Vector3.up, z = r * Vector3.forward;
            return new Vector3(Mathf.Abs(x.x) * e.x + Mathf.Abs(y.x) * e.y + Mathf.Abs(z.x) * e.z,
                               Mathf.Abs(x.y) * e.x + Mathf.Abs(y.y) * e.y + Mathf.Abs(z.y) * e.z,
                               Mathf.Abs(x.z) * e.x + Mathf.Abs(y.z) * e.y + Mathf.Abs(z.z) * e.z);
        }

        static Bounds WorldBox(Mover m, Pose p)
        {
            Vector3 c = (m.LocalMin + m.LocalMax) * .5f, e = (m.LocalMax - m.LocalMin) * .5f;
            return new Bounds(p.position + p.rotation * c, AbsRotate(p.rotation, e) * 2f);
        }

        void Grow(Mover m, Pose p)
        {
            var b = WorldBox(m, p);
            if (!m.HasSwept) { m.Swept = b; m.HasSwept = true; }
            else m.Swept.Encapsulate(b);
        }

        // An exact mover's phase, its swept box over the next 70 s and its fastest point speed over 10 s.
        void Prepare(Mover m, double now)
        {
            m.Present = m.Root != null && m.Root.gameObject.activeInHierarchy;
            if (!m.Present) return;
            m.Prepared = true;
            if (!m.Exact)
            {
                Grow(m, new Pose(m.BaseP, m.BaseR));
                return;
            }
            try
            {
                if (m.Obs != null) m.Phase = (float)phaseFI.GetValue(m.Obs);
                Pose prev = Exact(m, now);
                Grow(m, prev);
                float fastest = 0f;
                for (int i = 1; i <= 200; i++)
                {
                    var p = Exact(m, now + i * .05);
                    fastest = Mathf.Max(fastest, Moved(m, prev, p) / .05f);
                    Grow(m, p);
                    prev = p;
                }
                for (int i = 1; i <= 240; i++) Grow(m, Exact(m, now + 10.0 + i * .25));
                m.MaxSpeed = Mathf.Min(fastest, 30f);
                if (m.Knight != null) RideOver(m);
            }
            catch (Exception e)
            {
                // (its Evaluate failed: watched from now on, from the record)
                world.Line("eyes_error")?.S("type", m.Type).S("name", m.Name).S("what", "evaluate").S("msg", e.GetType().Name + ": " + e.Message).End();
                m.K = m.Body != null ? Kind.Body : Kind.Transform;
                m.Obs = null;
                m.Motion = null;
                m.HasSwept = false;
                Grow(m, new Pose(m.Body != null ? m.Body.position : m.Root.position, m.Body != null ? m.Body.rotation : m.Root.rotation));
            }
        }

        // How far the mover's root or its farthest corner moved between two poses.
        static float Moved(Mover m, Pose a, Pose b) =>
            Mathf.Max((b.position - a.position).magnitude, (b.position + b.rotation * m.Far - (a.position + a.rotation * m.Far)).magnitude);

        // ------------------------------------------------------------------ Evaluate through reflection

        delegate void ObsEvalFn(Obstacle o, double t, out Vector3 p, out Quaternion r);
        static MethodInfo obsEvalMI, motionEvalMI;
        static FieldInfo phaseFI;
        static ObsEvalFn obsEval;
        static Func<ObstacleMotion, double, Pose> motionEval;
        static bool reflected;
        static readonly Dictionary<Type, bool> delegateWorks = new Dictionary<Type, bool>();
        static readonly object[] args3 = new object[3];
        static readonly object[] args1 = new object[1];

        static void Reflect()
        {
            if (reflected) return;
            reflected = true;
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            obsEvalMI = typeof(Obstacle).GetMethod("Evaluate", F);
            phaseFI = typeof(Obstacle).GetField("phase", F);
            motionEvalMI = typeof(ObstacleMotion).GetMethod("Evaluate", F);
            try { if (obsEvalMI != null) obsEval = (ObsEvalFn)Delegate.CreateDelegate(typeof(ObsEvalFn), null, obsEvalMI, false); }
            catch (Exception) { obsEval = null; }
            try
            {
                if (motionEvalMI != null)
                    motionEval = (Func<ObstacleMotion, double, Pose>)Delegate.CreateDelegate(typeof(Func<ObstacleMotion, double, Pose>), null, motionEvalMI, false);
            }
            catch (Exception) { motionEval = null; }
        }

        // An open delegate on the base's abstract Evaluate dispatches to the override on Mono; checked once a type
        // against MethodInfo.Invoke (which always does), else Invoke is used for that type.
        static bool DelegateWorks(Obstacle o, double t)
        {
            var type = o.GetType();
            if (delegateWorks.TryGetValue(type, out bool ok)) return ok;
            ok = false;
            if (obsEval != null)
                try
                {
                    obsEval(o, t, out var p, out var r);
                    InvokeObs(o, t, out var p2, out var r2);
                    ok = (p - p2).sqrMagnitude < 1e-8f && Quaternion.Angle(r, r2) < .01f;
                }
                catch (Exception) { ok = false; }
            delegateWorks[type] = ok;
            return ok;
        }

        static void InvokeObs(Obstacle o, double t, out Vector3 p, out Quaternion r)
        {
            args3[0] = t;
            args3[1] = null;
            args3[2] = null;
            obsEvalMI.Invoke(o, args3);
            p = (Vector3)args3[1];
            r = (Quaternion)args3[2];
        }

        Pose Exact(Mover m, double t)
        {
            if (m.Obs != null)
            {
                Vector3 p;
                Quaternion r;
                double at = t + m.Phase;
                if (DelegateWorks(m.Obs, at)) obsEval(m.Obs, at, out p, out r);
                else InvokeObs(m.Obs, at, out p, out r);
                return new Pose(p, r);
            }
            if (m.See != null) return PlankAt(m, t);
            if (m.Knight != null) return KnightAt(m, t, double.NaN);
            if (m.Shuttle != null) return m.Shuttle.CarriageAt(t, out var at3) ? new Pose(at3, m.BaseR) : new Pose(m.Root.position, m.Root.rotation);
            if (motionEval != null) return motionEval(m.Motion, t);
            args1[0] = t;
            return (Pose)motionEvalMI.Invoke(m.Motion, args1);
        }

        // ------------------------------------------------------------------ poses

        // Where the mover is at time t (the obstacle clock) and how sure that is (m, 0 for an exact one it trusts).
        public Pose PoseAt(Mover m, double t, out float unc)
        {
            double qf = t / Quantum;
            long q = (long)Math.Floor(qf);
            float f = (float)(qf - q);
            var a = Cached(m, q, out float ua);
            if (f < 1e-4f) { unc = ua; return a; }
            var b = Cached(m, q + 1, out float ub);
            unc = Mathf.Max(ua, ub);
            return new Pose(Vector3.LerpUnclamped(a.position, b.position, f), Quaternion.SlerpUnclamped(a.rotation, b.rotation, f));
        }

        Pose Cached(Mover m, long q, out float unc)
        {
            if (m.CQ == null)
            {
                m.CQ = new long[CacheSize];
                m.CV = new int[CacheSize];
                m.CP = new Vector3[CacheSize];
                m.CR = new Quaternion[CacheSize];
                m.CU = new float[CacheSize];
                for (int k = 0; k < CacheSize; k++) m.CQ[k] = long.MinValue;
            }
            if (m.See != null) Foresee(m);
            if (m.Knight != null) Riding(m);
            int i = (int)(((q % CacheSize) + CacheSize) % CacheSize);
            if (m.CQ[i] == q && m.CV[i] == m.Version)
            {
                unc = m.CU[i];
                return new Pose(m.CP[i], m.CR[i]);
            }
            var pose = Predict(m, q * Quantum, out unc);
            m.CQ[i] = q;
            m.CV[i] = m.Version;
            m.CP[i] = pose.position;
            m.CR[i] = pose.rotation;
            m.CU[i] = unc;
            if (m.Exact && unc == 0f) Grow(m, pose);
            return pose;
        }

        Pose Predict(Mover m, double t, out float unc)
        {
            unc = 0f;
            if (m.Exact && ObstacleClock.Now >= m.UntrustedUntil) return Exact(m, t);
            return Watched(m, t, out unc, out _);
        }

        // A watched mover's pose at t from its record: the record itself, a replay one or more periods back, or the last
        // pose carried on at its velocity.
        Pose Watched(Mover m, double t, out float unc, out string how)
        {
            double now = ObstacleClock.Now;
            if (m.RN == 0)
            {
                unc = .1f;
                how = "none";
                return new Pose(m.BaseP, m.BaseR);
            }
            int last = Phys(m, m.RN - 1);
            double newest = m.RT[last];
            if (t <= newest)
            {
                unc = .02f;
                how = "record";
                return Interp(m, t);
            }
            if (m.Stationary && now >= m.UntrustedUntil)
            {
                unc = .05f;
                how = "stationary";
                return new Pose(m.RP[last], m.RR[last]);
            }
            if (m.Period > 0f && now >= m.UntrustedUntil)
            {
                int n = (int)Math.Ceiling((t - newest) / m.Period);
                double back = t - n * m.Period;
                if (back >= m.RT[Phys(m, 0)])
                {
                    unc = .03f + .01f * Mathf.Min(n, 20);
                    how = "periodic";
                    return Interp(m, back);
                }
            }
            how = "extrapolated";
            // the velocity over the last ~0.1 s (a falling body's own, with gravity, when it is in free flight)
            int prevI = m.RN - 2;
            while (prevI > 0 && newest - m.RT[Phys(m, prevI)] < .09) prevI--;
            var pLast = m.RP[last];
            var rLast = m.RR[last];
            Vector3 v = Vector3.zero;
            Vector3 w = Vector3.zero;   // axis * degrees per second
            if (prevI >= 0)
            {
                int pi = Phys(m, prevI);
                float span = (float)(newest - m.RT[pi]);
                if (span > 1e-3f)
                {
                    v = (pLast - m.RP[pi]) / span;
                    (rLast * Quaternion.Inverse(m.RR[pi])).ToAngleAxis(out float deg, out var axis);
                    if (deg > 180f) deg -= 360f;
                    if (!float.IsNaN(axis.x) && !float.IsInfinity(axis.x)) w = axis * (deg / span);
                }
            }
            bool falling = false;
            if (m.K == Kind.Dynamic && m.Body != null)
            {
                v = m.Body.linearVelocity;
                falling = m.Body.useGravity && Mathf.Abs(v.y) > .3f;
            }
            float ahead = (float)(t - newest);
            float tc = Mathf.Min(ahead, ExtrapolateMax);
            var p = pLast + v * tc;
            if (falling) p += .5f * Physics.gravity * (tc * tc);
            var r = w.sqrMagnitude > 1e-6f ? Quaternion.AngleAxis(w.magnitude * tc, w.normalized) * rLast : rLast;
            float speed = v.magnitude + w.magnitude * Mathf.Deg2Rad * m.Far.magnitude;
            unc = Mathf.Min(3f, .05f + .3f * speed * tc + Mathf.Max(0f, ahead - ExtrapolateMax) * (speed + .5f));
            return new Pose(p, r);
        }

        static int Phys(Mover m, int i) => (m.RHead - m.RN + i + RingSize * 2) % RingSize;

        // The record at time t (between its first and last samples), interpolated.
        static Pose Interp(Mover m, double t)
        {
            int lo = 0, hi = m.RN - 1;
            if (t <= m.RT[Phys(m, lo)]) { int i = Phys(m, lo); return new Pose(m.RP[i], m.RR[i]); }
            if (t >= m.RT[Phys(m, hi)]) { int i = Phys(m, hi); return new Pose(m.RP[i], m.RR[i]); }
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (m.RT[Phys(m, mid)] <= t) lo = mid;
                else hi = mid;
            }
            int a = Phys(m, lo), b = Phys(m, hi);
            double span = m.RT[b] - m.RT[a];
            float f = span > 1e-9 ? (float)((t - m.RT[a]) / span) : 0f;
            return new Pose(Vector3.LerpUnclamped(m.RP[a], m.RP[b], f), Quaternion.SlerpUnclamped(m.RR[a], m.RR[b], f));
        }

        void Record(Mover m, double t, Vector3 p, Quaternion r)
        {
            if (m.RT == null)
            {
                m.RT = new double[RingSize];
                m.RP = new Vector3[RingSize];
                m.RR = new Quaternion[RingSize];
            }
            m.RT[m.RHead] = t;
            m.RP[m.RHead] = p;
            m.RR[m.RHead] = r;
            m.RHead = (m.RHead + 1) % RingSize;
            if (m.RN < RingSize) m.RN++;
            m.LastT = t;
            if (!m.Exact) Grow(m, new Pose(p, r));
            // (a watched prediction leans on the record: what was asked before this sample is asked again)
            if (!m.Exact || ObstacleClock.Now < m.UntrustedUntil) m.Version++;
        }

        // ------------------------------------------------------------------ every frame

        // Called by the runner once a frame (before the bots step).
        public void Tick(List<SmartBot> bots)
        {
            try { TickInner(bots); }
            catch (Exception e)
            {
                // (a fault here must not stop the bots: logged every 5 s at most)
                double now = ObstacleClock.Now;
                if (now < tickErrorAt) return;
                tickErrorAt = now + 5.0;
                world.Fault("the eyes", e);
                world.Line("eyes_error")?.S("what", "tick").S("msg", e.GetType().Name + ": " + e.Message)
                     .S("at", e.StackTrace != null && e.StackTrace.Length > 300 ? e.StackTrace.Substring(0, 300) : e.StackTrace).End();
            }
        }

        double tickErrorAt;

        // R1149: the obstacles' clock as the last physics step read it - the moment every body stands at. In a real match that is
        // the shared clock, not the scene's: with the scene's time here every exact mover near a bot was checked against its pose
        // of 1.8 billion seconds ago, found wrong and not trusted for 3 s, over and over (the bots stood at such movers or walked
        // into them, and no pose asked could be kept). Called by the runner each physics step, before the obstacles' own.
        double stepClock = double.NaN, lastNow, lastOffset;
        int lastFrame = -9;
        public void Stepped() => stepClock = ObstacleClock.Now;

        void TickInner(List<SmartBot> bots)
        {
            double now = ObstacleClock.Now;
            bool shared = ObstacleClock.Shared;
            double fixedNow = !shared ? Time.fixedTimeAsDouble + ObstacleClock.SceneOffset : double.IsNaN(stepClock) ? now : stepClock;
            // (what has no body stands as the last frame drew it; the shared clock goes on in physics steps, not by deltaTime)
            double drawn = shared && lastFrame == Time.frameCount - 1 ? lastNow : now - Time.deltaTime;
            lastNow = now;
            lastFrame = Time.frameCount;
            // (the shared clock set over by a stop of this PC: a pose foretold before it is not checked across the gap)
            double offset = now - Time.fixedTimeAsDouble;
            if (shared && Math.Abs(offset - lastOffset) > .02) foreach (var m in Movers) m.HasPred = false;
            lastOffset = offset;
            if (now >= nextNear) { nextNear = now + NearEvery; MarkNear(bots, now); }
            for (int i = 0; i < Movers.Count; i++)
            {
                var m = Movers[i];
                if (m.Dead || !m.Present || (m.Exact && !m.Near)) continue;
                if (m.Root == null) { m.Dead = true; continue; }
                bool body = m.Body != null;
                double at = body ? fixedNow : drawn;
                if (at - m.LastT < SampleEvery) continue;
                Record(m, at, body ? m.Body.position : m.Root.position, body ? m.Body.rotation : m.Root.rotation);
            }
            if (now >= nextVerify) { nextVerify = now + VerifyEvery; Verify(now, fixedNow); }
            if (now >= nextScan) { nextScan = now + ScanEvery; Scan(fixedNow); }
            if (now >= nextRescan) { nextRescan = now + RescanEvery; Rescan(); }
            Periods(now);
        }

        void MarkNear(List<SmartBot> bots, double now)
        {
            foreach (var m in Movers)
            {
                if (m.Dead) continue;
                if (m.Root == null) { m.Dead = true; continue; }
                bool present = m.Root.gameObject.activeInHierarchy;
                if (present && (!m.Present || !m.Prepared))
                {
                    // (it has just come on: an exact one is woken now, its poses asked afresh)
                    m.Present = true;
                    if (m.Obs != null) m.Phase = (float)phaseFI.GetValue(m.Obs);
                    m.Version++;
                    if (!m.Prepared) Prepare(m, now);
                }
                m.Present = present;
                bool near = false;
                if (present && m.HasSwept)
                    foreach (var b in bots)
                        if (b.Pawn != null && b.Pawn.Hips != null && m.Swept.SqrDistance(b.Pawn.Hips.position) < NearRadius * NearRadius)
                        { near = true; break; }
                m.Near = near;
            }
        }

        // A quarter of the watched bodies not seen moving and of the loose colliders a time: moved ones become movers.
        void Scan(double fixedNow)
        {
            int part = scanPart++ & 3;
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                if ((i & 3) != part) continue;
                var m = waiting[i];
                if (m.Body == null || m.Root == null) { waiting.RemoveAt(i); continue; }
                if ((m.Body.position - m.BaseP).sqrMagnitude < 1e-4f && Quaternion.Angle(m.Body.rotation, m.BaseR) < .5f) continue;
                waiting.RemoveAt(i);
                Promote(m, fixedNow);
            }
            for (int i = statics.Count - 1; i >= 0; i--)
            {
                if ((i & 3) != part) continue;
                var s = statics[i];
                if (s.C == null) { statics.RemoveAt(i); continue; }
                var t = s.C.transform;
                if ((t.position - s.P).sqrMagnitude < 1e-4f && Quaternion.Angle(t.rotation, s.R) < .5f) continue;
                statics.RemoveAt(i);
                if (!transformsSeen.Add(t.GetInstanceID())) continue;
                var m = NewMover(Kind.Transform, t, null, s.C, DriverName(t));
                m.BaseP = s.P;
                m.BaseR = s.R;
                if (m.Shapes.Length > 0) Promote(m, fixedNow);
            }
        }

        void Promote(Mover m, double fixedNow)
        {
            Activate(m);
            Prepare(m, ObstacleClock.Now);
            Record(m, fixedNow - ScanEvery, m.BaseP, m.BaseR);
            Promotions++;
            floorCache.Clear();
            world.Line("eyes_promote")?.S("type", m.Type).S("kind", KindName(m.K)).S("name", m.Name).I("sec", m.Section)
                 .V("pos", m.BaseP).I("shapes", m.Shapes.Length).End();
        }

        // Rigidbodies made since the index (dropped cargo, shots): watched like the rest.
        void Rescan()
        {
            foreach (var rb in UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (rb == null || bodiesSeen.Contains(rb.GetInstanceID())) continue;
                int before = waiting.Count;
                Watch(rb);
                if (waiting.Count > before) Spawned++;
            }
        }

        // ------------------------------------------------------------------ checking the predictions

        void Verify(double now, double fixedNow)
        {
            foreach (var m in Movers)
            {
                if (m.Dead || !m.Present || !m.Near || m.Root == null || m.See != null || m.Knight != null) continue;
                if (m.Exact && now >= m.UntrustedUntil && m.Body != null)
                {
                    var want = Exact(m, fixedNow);
                    // (R1173: a garden drum also leans under the pieces on it, which no clock foretells: no miss)
                    if (m.Motion != null) want.rotation = m.Motion.Tilt * want.rotation;
                    Check(m, "exact", want, new Pose(m.Body.position, m.Body.rotation), now);
                    continue;
                }
                if (m.RN == 0) continue;
                if (m.HasPred && m.PredT <= m.LastT)
                    Check(m, m.PredHow, new Pose(m.PredP, m.PredR), Interp(m, m.PredT), now);
                // the next check: where it will be 0.4 s after its last sample (recorded by the next check, 0.5 s on)
                m.HasPred = true;
                m.PredT = m.LastT + .4;
                var p = Watched(m, m.PredT, out _, out m.PredHow);
                if (m.Exact) m.PredHow = "fallback_" + m.PredHow;
                m.PredP = p.position;
                m.PredR = p.rotation;
            }
        }

        void Check(Mover m, string how, Pose want, Pose got, double now)
        {
            float metres = Mathf.Max((got.position - want.position).magnitude,
                                     (got.position + got.rotation * m.Far - (want.position + want.rotation * m.Far)).magnitude);
            float degrees = Quaternion.Angle(got.rotation, want.rotation);
            bool miss = metres > MismatchMetres || degrees > MismatchDegrees;
            m.Checks++;
            string key = m.Type + "|" + KindName(m.K) + "|" + how;
            if (!verifyStats.TryGetValue(key, out var st)) verifyStats[key] = st = new int[2];
            st[0]++;
            if (!miss) return;
            st[1]++;
            m.Misses++;
            Untrusts++;
            m.UntrustedUntil = now + UntrustSeconds;
            m.Version++;
            if (how == "periodic") m.Period = 0f;
            m.Stationary = false;
            m.PeriodAt = Math.Min(m.PeriodAt, now + 1.0);
            if (now < m.NextMissLog) return;
            m.NextMissLog = now + MismatchLogEvery;
            world.Line("eyes_mismatch")?.S("type", m.Type).S("kind", KindName(m.K)).S("how", how).S("name", m.Name).I("sec", m.Section)
                 .F("err_m", metres, "0.###").F("err_deg", degrees, "0.#").V("want", want.position).V("got", got.position).End();
        }

        // ------------------------------------------------------------------ periods of watched motion

        Vector3[] gridA = new Vector3[RingSize], gridB = new Vector3[RingSize];

        void Periods(double now)
        {
            int budget = 2;
            foreach (var m in Movers)
            {
                if (budget <= 0) return;
                if (m.Dead || !m.Present || !m.Near || m.RN < 24 || now < m.PeriodAt) continue;
                if (m.Exact && now >= m.UntrustedUntil) continue;   // (an exact mover needs none while it is trusted)
                m.PeriodAt = now + PeriodEvery + (m.Id % 7) * .1;
                budget--;
                FindPeriod(m);
            }
        }

        // Resampled at 0.05 s (two points a pose: the root and the farthest corner), the smallest lag past the first real
        // change whose mean difference stays under 0.05 m over at least one more lag's worth of record - refined to 5 ms.
        void FindPeriod(Mover m)
        {
            double t0 = m.RT[Phys(m, 0)], t1 = m.RT[Phys(m, m.RN - 1)];
            int n = Mathf.Min(RingSize, (int)((t1 - t0) / Quantum) + 1);
            if (n < 16) return;
            for (int i = 0; i < n; i++)
            {
                var p = Interp(m, t1 - (n - 1 - i) * Quantum);
                gridA[i] = p.position;
                gridB[i] = p.position + p.rotation * m.Far;
            }
            // still: hardly moved over the last 2 s
            float still = 0f;
            for (int i = Mathf.Max(0, n - 40); i < n; i++)
                still = Mathf.Max(still, Mathf.Max((gridA[i] - gridA[n - 1]).magnitude, (gridB[i] - gridB[n - 1]).magnitude));
            m.Stationary = still < .02f;
            if (m.Stationary) return;
            float spread = 0f;
            for (int i = 0; i < n; i++)
                spread = Mathf.Max(spread, Mathf.Max((gridA[i] - gridA[n - 1]).magnitude, (gridB[i] - gridB[n - 1]).magnitude));
            float rise = Mathf.Max(.2f, .5f * spread);
            int kMin = 8, kMax = Mathf.Min(400, n / 2);
            bool risen = false;
            int found = -1;
            for (int k = kMin; k <= kMax; k++)
            {
                int count = n - k;
                float sum = 0f, cap = (risen ? .05f : rise) * count;
                bool over = false;
                for (int i = k; i < n; i += 2)
                {
                    // (every other sample, counted twice)
                    sum += 2f * Mathf.Max((gridA[i] - gridA[i - k]).magnitude, (gridB[i] - gridB[i - k]).magnitude);
                    if (sum > cap) { over = true; break; }
                }
                if (!risen) { if (over) risen = true; continue; }
                if (!over) { found = k; break; }
            }
            if (found < 0) { m.Period = 0f; return; }
            // refine: the local minimum around the lag, to 5 ms
            float bestP = found * (float)Quantum, bestE = float.MaxValue;
            for (float lag = (found - 1) * (float)Quantum; lag <= (found + 1) * (float)Quantum + 1e-4f; lag += .005f)
            {
                float e = LagError(m, lag, t1, n);
                if (e < bestE) { bestE = e; bestP = lag; }
            }
            if (bestE > .05f) { m.Period = 0f; return; }
            if (m.Period <= 0f) PeriodsFound++;
            m.Period = bestP;
            m.Version++;
        }

        float LagError(Mover m, float lag, double t1, int n)
        {
            float sum = 0f;
            int count = 0;
            double first = m.RT[Phys(m, 0)];
            for (int i = 0; i < n; i += 2)
            {
                double t = t1 - (n - 1 - i) * Quantum;
                if (t - lag < first) continue;
                var a = Interp(m, t);
                var b = Interp(m, t - lag);
                sum += Mathf.Max((a.position - b.position).magnitude,
                                 (a.position + a.rotation * m.Far - (b.position + b.rotation * m.Far)).magnitude);
                count++;
            }
            return count > 0 ? sum / count : float.MaxValue;
        }

        // ------------------------------------------------------------------ the log

        void LogIndex()
        {
            int sections = round.Sections.Count;
            for (int si = -1; si < sections; si++)
            {
                int[] kinds = new int[Enum.GetValues(typeof(Kind)).Length];
                int quiet = 0, quietStatics = 0, shapes = 0;
                var types = new Dictionary<string, int>();
                foreach (var m in Movers)
                {
                    if (m.Section != si) continue;
                    kinds[(int)m.K]++;
                    shapes += m.Shapes.Length;
                    types.TryGetValue(m.Type, out int c);
                    types[m.Type] = c + 1;
                }
                foreach (var m in waiting)
                    if (m.Section == si) { quiet++; types.TryGetValue("(quiet)" + m.Type, out int c); types["(quiet)" + m.Type] = c + 1; }
                if (si >= 0)
                    foreach (var s in statics)
                        if (s.C != null && SectionOf(s.C.transform) == si) quietStatics++;
                if (si < 0 && kinds[0] + kinds[1] + kinds[2] + kinds[3] + kinds[4] + kinds[5] + kinds[6] + kinds[7] + quiet == 0) continue;
                var list = new List<KeyValuePair<string, int>>(types);
                list.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
                var sb = new StringBuilder();
                foreach (var kv in list) { if (sb.Length > 0) sb.Append(','); sb.Append(kv.Key).Append(':').Append(kv.Value); }
                var s0 = si >= 0 ? round.Sections[si] : null;
                world.Line("eyes_index")?.I("idx", si).S("id", s0 != null ? s0.Id : null).S("name", s0 != null ? s0.DisplayName : "outside")
                     .I("exact_obstacle", kinds[0]).I("exact_motion", kinds[1] + kinds[5] + kinds[6] + kinds[7]).I("watched_body", kinds[2])
                     .I("watched_transform", kinds[3]).I("watched_dynamic", kinds[4]).I("quiet_bodies", quiet)
                     .I("quiet_colliders", quietStatics).I("shapes", shapes).S("types", sb.ToString()).End();
            }
        }

        // eyes_verify lines (one a mover type, kind and way of predicting): checks and misses this match.
        public void Finish(float clock)
        {
            var keys = new List<string>(verifyStats.Keys);
            keys.Sort(string.CompareOrdinal);
            foreach (var k in keys)
            {
                var parts = k.Split('|');
                var st = verifyStats[k];
                world.Line("eyes_verify")?.S("type", parts[0]).S("kind", parts[1]).S("how", parts[2]).I("checks", st[0]).I("misses", st[1])
                     .F("rate", st[0] > 0 ? st[1] / (float)st[0] : 0f, "0.####").End();
            }
            int watched = 0, periodic = 0;
            foreach (var m in Movers) if (!m.Exact) { watched++; if (m.Period > 0f) periodic++; }
            world.Line("eyes_end")?.I("movers", Movers.Count).I("watched", watched).I("periodic_now", periodic)
                 .I("periods_found", PeriodsFound).I("promotions", Promotions).I("spawned", Spawned).I("untrusts", Untrusts)
                 .I("floor_cells", floorCache.Count).End();
        }
    }
}
