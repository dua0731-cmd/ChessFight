using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // 12-26 (R1121, R1123; the user, after the ice pond's online look-over: "세공실 동물원도 돌려줘"): a whole section played twice.
    // First as the host: real pawns, one at each device, simulated at the match's 120 Hz; their poses go into the match's own
    // snapshots (60 a second, one in eight lost) with the obstacle time beside them, the devices' own bytes (ISectionNetPart) 30
    // times a second. Then as a client that has just loaded the section: puppets drawn from those bytes, the obstacles on
    // HostObstacleClock, Authority off - every machine, pawn, device state and grip held against the host's at the same obstacle
    // time. Last the host leaves half way (-onlineTakeover) and this PC goes on. One process: no Steam, no second PC.
    // What is in a section is in SectionOnlineCheck.<section>.cs. Tools/Run-SectionOnline.ps1. (The pawn's assembly is not
    // referenced here: read by name.)
    [InitializeOnLoad]
    public static partial class SectionOnlineCheck
    {
        const string Active = "ChessFight.SectionOnline", Exit = "ChessFight.SectionOnlineExit", Bad = "ChessFight.SectionOnlineBad";
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab", LightScene = "Assets/Scenes/PawnRush_Courses.unity";
        const BindingFlags Every = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        const double Limit = 900.0, Began = 1798300000.0;
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/SectionOnline"));

        sealed class Runner
        {
            public string name;
            public Vector3 from, facing = Vector3.forward;
            public Func<Runner, float, CharacterCommand> command = (r, t) => default;
            public Action<Runner, float> does;            // before its command, each frame (the host's only)
            public int step; public float at;             // the script's own
            public GameObject go; public MonoBehaviour pawn; public ICharacterDriver driver; public ILaunchable one; public Rigidbody[] parts;
            public double backAt = double.NaN;
            public int snaps, falls;
            public float loose = .06f;                    // how far off it may be drawn (m): a lost snapshot at a sharp turn
            public float worst, worstLimb, worstAt;
            public Vector3 Feet => frame.InverseTransformPoint(one.LaunchFrom);
            public Vector3 Hips => frame.InverseTransformPoint(driver.FollowTarget.position);
        }

        // A device whose doings come from who it sees: its state in a word, where its grip is, whether it holds someone.
        sealed class Watch
        {
            public string name;
            public Func<string> state;
            public Func<Vector3> grip;
            public Func<bool> holds = () => false;
        }

        // What a section brings: its prefab, its pawns, its devices, its counts of what only the host may judge, its pictures.
        sealed class Plan
        {
            public string prefab, frameName;
            // a machine that is only looked at just now (nobody can be touched by it): how far off it may be drawn (m), NaN: it is not seen
            public Func<RampartMover, float> only;
            // how far it may be turned from the host's (degrees), where that is not 4
            public Func<RampartMover, float> turnMay;
            public float seconds;
            public List<Runner> runners;
            public Action<GameObject> ready = _ => { };       // the section is there, the pawns not yet
            public Func<GameObject, List<Watch>> watch;
            public Func<GameObject, Dictionary<string, int>> judged;
            public Func<GameObject, Dictionary<string, float>> pictures = _ => new Dictionary<string, float>();
            public Func<string, Dictionary<string, float>, Dictionary<string, float>, bool> alike;
            public Action<GameObject, float> eachFrame;
            public float[] takeovers = new float[0];
            public Action<bool> water = _ => { };        // the water solved unseen (slow) or not
            public Func<GameObject, string> stuck;       // after a takeover: what is wrong, null nothing
        }

        sealed class Beat
        {
            public double clock;
            public Vector3[] places; public Quaternion[] turns;
            public Vector3[][] limbs; public bool[] snap;
            public string[] states; public Vector3[] grips; public bool[] holds;
        }

        static readonly List<string> errors = new List<string>();
        static int failed, lastFrame;
        static double began, hostOffset, fixedClock;
        static IEnumerator script;
        static GameObject placed;
        static Transform frame;
        static RampartMover[] movers; static Rigidbody[] bodies; static string[] moverNames; static List<Watch> watches; static ISectionNetPart[] parts;

        static SectionOnlineCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(Exit, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static bool Has(string arg) => Array.IndexOf(Environment.GetCommandLineArgs(), arg) >= 0;
        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : ""; }
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string F(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, "online.txt"), line + "\n");
            Debug.Log("[SectionOnline] " + line);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failed++;
        }

        public static void RunBatch()
        {
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder)) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, "online.txt"), Arg("-onlineSection") + ": host and client in one process, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\n");
            EditorSceneManager.OpenScene(LightScene, OpenSceneMode.Single);
            foreach (var t in Object.FindObjectsByType<CoursePrefabTest>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            foreach (var t in Object.FindObjectsByType<PlaytestSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.gameObject.SetActive(false);
            SessionState.SetInt(Bad, 0);
            SessionState.SetBool(Active, true);
            SessionState.SetBool(Exit, false);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Active, false))
            {
                errors.Clear();
                failed = 0;
                began = EditorApplication.timeSinceStartup;
                script = Script();
                lastFrame = -1;
                Application.logMessageReceived += OnLog;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Exit, false)) Finish();
        }

        static void OnLog(string text, string stack, LogType type)
        {
            if (text != null && text.Contains(".urtshader") || stack != null && stack.Contains("UnityEditor.Search.")) return;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception || type == LogType.Warning && text != null && text.StartsWith("[Obstacle]")) errors.Add(text + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            bool more = false;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                more = script.MoveNext();
            }
            catch (Exception e) { Check("run", false, e.ToString()); }
            if (more) return;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            KillVolume.Entered -= Fell;
            ObstacleClock.Use(null);
            ObstacleClock.Authority = true;
            Check("no errors", errors.Count == 0, errors.Count == 0 ? "none" : errors.Count + ":\n" + string.Join("\n", errors.Take(6)));
            Log("took " + F(EditorApplication.timeSinceStartup - began) + " s in Play, " + F(Time.timeAsDouble) + " s of the game");
            Time.captureDeltaTime = 0f;
            SessionState.SetInt(Bad, failed);
            SessionState.SetBool(Active, false);
            SessionState.SetBool(Exit, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(Exit, false);
            int bad = SessionState.GetInt(Bad, 0);
            Log(bad == 0 ? "ALL PASS" : bad + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------ the section, the pawns

        static void Place(Plan plan)
        {
            placed = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(plan.prefab));
            frame = placed.GetComponentsInChildren<Transform>(true).First(t => t.name == plan.frameName);
            movers = placed.GetComponentsInChildren<RampartMover>();
            bodies = movers.Select(m => m.GetComponent<Rigidbody>()).ToArray();
            moverNames = movers.Select((m, i) => m.GetType().Name + " " + movers.Take(i).Count(o => o.GetType() == m.GetType())).ToArray();
            watches = plan.watch(placed);
            parts = placed.GetComponentsInChildren<ISectionNetPart>(true);
        }

        static Type poseType, wireType, pawnType;
        static MethodInfo pack, unpack, blend, capture, apply, puppet;
        static PropertyInfo netSnap;

        static void Spawn(Runner r, bool asPuppet)
        {
            r.go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(r.from), Quaternion.LookRotation(frame.TransformDirection(r.facing)));
            r.go.name = "check pawn " + r.name;
            r.pawn = r.go.GetComponentsInChildren<MonoBehaviour>().First(m => m.GetType().Name == "RagdollPawn");
            if (pawnType == null)
            {
                pawnType = r.pawn.GetType();
                poseType = pawnType.Assembly.GetType("ChessFight.RagdollLab.RagdollPose"); wireType = pawnType.Assembly.GetType("ChessFight.RagdollLab.RagdollSnapshot");
                var protocol = pawnType.Assembly.GetType("ChessFight.RagdollLab.RagdollNetProtocol");
                pack = protocol.GetMethod("Snapshot", Every); unpack = protocol.GetMethod("ReadSnapshot", Every); blend = poseType.GetMethod("Blend", Every);
                capture = pawnType.GetMethod("CaptureNetworkPose", Every); apply = pawnType.GetMethod("ApplyNetworkPose", Every); puppet = pawnType.GetMethod("SetNetworkPuppet", Every);
                netSnap = pawnType.GetProperty("NetworkSnap", Every);
            }
            r.driver = r.go.GetComponentInChildren<ICharacterDriver>();
            r.one = r.go.GetComponentInChildren<ILaunchable>();
            if (r.driver is ITeamAssignable member) member.AssignTeam(0);
            r.parts = (Rigidbody[])pawnType.GetField("bodies", Every).GetValue(r.pawn);
            var feel = pawnType.GetProperty("PawnRushPhysics", Every);
            if (feel != null) feel.SetValue(r.pawn, Activator.CreateInstance(feel.PropertyType));
            else { var field = pawnType.GetField("PawnRushPhysics", Every); field.SetValue(r.pawn, Activator.CreateInstance(field.FieldType)); }
            if (asPuppet) puppet.Invoke(r.pawn, new object[] { true });
        }

        static CharacterCommand Go(Vector3 way, bool sprint = false, bool jump = false) =>
            new CharacterCommand { Move = frame.TransformDirection(way), Aim = frame.TransformDirection(way.sqrMagnitude > 0f ? way : Vector3.forward), Sprint = sprint, Jump = jump };

        static void Put(Runner r, Vector3 feet, Vector3 facing)
        {
            r.driver.SetCommand(default);
            r.driver.Teleport(frame.TransformPoint(feet), Quaternion.LookRotation(frame.TransformDirection(facing)));
        }

        static List<Runner> runners;

        // The course's own: whoever fell in is put back (here where it began) after the volume's delay.
        static void Fell(ICharacterDriver who, KillVolume zone)
        {
            if (!ObstacleClock.Authority || runners == null) return;
            foreach (var r in runners)
                if (ReferenceEquals(r.driver, who) && double.IsNaN(r.backAt)) { r.backAt = Time.timeAsDouble + zone.RespawnDelay; r.falls++; }
        }

        static double HostClock() { double t = Time.fixedTimeAsDouble + hostOffset; if (Time.inFixedTimeStep) fixedClock = t; return t; }

        static Beat Now() => new Beat
        {
            clock = fixedClock,
            places = bodies.Select(b => b.position).ToArray(), turns = bodies.Select(b => b.rotation).ToArray(),
            limbs = runners.Select(r => r.parts.Select(p => p.transform.position).ToArray()).ToArray(), snap = new bool[runners.Count],
            states = watches.Select(w => w.state()).ToArray(), grips = watches.Select(w => w.grip != null ? w.grip() : Vector3.zero).ToArray(), holds = watches.Select(w => w.holds()).ToArray(),
        };

        static int Find(List<Beat> kept, double clock)
        {
            int lo = 1, hi = kept.Count - 1;
            if (kept.Count < 2 || clock < kept[0].clock || clock > kept[hi].clock) return -1;
            while (lo < hi) { int m = (lo + hi) / 2; if (kept[m].clock < clock) lo = m + 1; else hi = m; }
            return lo;
        }

        static IEnumerator Script()
        {
            Time.captureDeltaTime = 1f / 60f;
            if (Object.FindFirstObjectByType<PhysicsProfile>() == null) new GameObject("check physics").AddComponent<PhysicsProfile>();
            var other = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.CompareTag("MainCamera"));
            var cam = new GameObject("online check camera") { tag = "MainCamera" }.AddComponent<Camera>();
            if (other != null) other.enabled = false;
            cam.farClipPlane = 60f;
            cam.targetTexture = new RenderTexture(64, 36, 24);
            KillVolume.Entered += Fell;
            Plan plan = Arg("-onlineSection") == "menagerie" ? Menagerie() : Workshop();
            string only = Arg("-onlineOnly");
            if (only != "") plan.runners = plan.runners.Where(r => r.name.Contains(only)).ToList();
            runners = plan.runners;
            if (Arg("-onlineLeave") != "") plan.takeovers = Arg("-onlineLeave").Split(' ').Select(a => float.Parse(a, CultureInfo.InvariantCulture)).ToArray();
            if (float.TryParse(Arg("-onlineSeconds"), NumberStyles.Float, CultureInfo.InvariantCulture, out float s)) plan.seconds = s;

            // ---------------------------------------------------------------- the host
            plan.water(true);
            ObstacleClock.Authority = true;
            hostOffset = Began - Time.fixedTimeAsDouble;       // (the same course clock every run: the same run again)
            ObstacleClock.Use(HostClock);
            Place(plan);
            Log("      physics every " + F(Time.fixedDeltaTime * 1000f) + " ms; " + movers.Length + " machines: " + string.Join(", ", movers.GroupBy(m => m.GetType().Name).Select(g => g.Key + " " + g.Count())));
            Log("      " + parts.Length + " parts send their state, " + parts.Sum(p => p.NetBytes) + " bytes: " + string.Join(", ", parts.GroupBy(p => p.GetType().Name).Select(g => g.Key + " " + g.Count())));
            for (int i = 0; i < 90; i++) yield return null;       // (it has been there a while as the client comes)
            plan.ready(placed);
            foreach (var r in runners) Spawn(r, false);
            for (int i = 0; i < 20; i++) yield return null;
            var kept = new List<Beat>(); var bytes = new List<(double clock, byte[] data)>(); var blocks = new List<(double clock, byte[] data)>();
            var judgedBefore = plan.judged(placed); var drawnBefore = plan.pictures(placed);
            int frames = Mathf.RoundToInt(plan.seconds * 60f);
            for (int i = 0; i < frames; i++)
            {
                float t = i / 60f;
                foreach (var r in runners)
                {
                    if (Time.timeAsDouble >= r.backAt) { r.backAt = double.NaN; r.step = 0; r.at = t; Put(r, r.from, r.facing); continue; }
                    r.does?.Invoke(r, t);
                    r.driver.SetCommand(r.command(r, t));
                }
                yield return null;
                var beat = Now();
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(poseType));
                for (int k = 0; k < runners.Count; k++)
                {
                    var r = runners[k];
                    var pose = Activator.CreateInstance(poseType);
                    capture.Invoke(r.pawn, new[] { pose });
                    if ((bool)netSnap.GetValue(r.pawn)) { r.snaps = 4; netSnap.SetValue(r.pawn, false); }
                    beat.snap[k] = r.snaps > 0;
                    poseType.GetField("snap").SetValue(pose, r.snaps > 0);
                    r.snaps = Mathf.Max(0, r.snaps - 1);
                    poseType.GetField("id").SetValue(pose, (ulong)(k + 1));
                    list.Add(pose);
                }
                beat.clock = ObstacleClock.Now;
                kept.Add(beat);
                if (i % 8 != 5 || i == frames - 1) bytes.Add((beat.clock, (byte[])((byte[])pack.Invoke(null, new object[] { 1ul, (uint)i + 1, (uint)(i * 1000 / 60), list, beat.clock })).Clone()));   // (its array is the next one's too)
                if (i % 2 == 0 && i % 16 != 10) blocks.Add((beat.clock, State()));
                plan.eachFrame?.Invoke(placed, t);
                if (i % 600 == 599) Log("      ... " + (i + 1) / 60 + " s as the host");
            }
            var judgedHost = Less(plan.judged(placed), judgedBefore); var drawnHost = LessF(plan.pictures(placed), drawnBefore);
            var fallen = runners.Select(r => r.falls).ToArray();
            Log("      the host: " + F(plan.seconds) + " s; a snapshot of " + runners.Count + " pawns " + bytes.Max(b => b.data.Length) + " bytes; judged " + Text(judgedHost) + "; fell " + string.Join(", ", runners.Select(r => r.name + " " + r.falls)));
            Clear();
            yield return null;

            var snapshots = bytes.Select(b =>
            {
                var snap = Activator.CreateInstance(wireType);
                if (!(bool)unpack.Invoke(null, new[] { b.data, 1ul, snap })) throw new InvalidOperationException("a snapshot was refused");
                return snap;
            }).ToArray();
            var stamps = bytes.Select(b => b.clock).ToArray();

            // ---------------------------------------------------------------- the client
            {
                var it = Client(plan, snapshots, stamps, blocks, kept, double.MaxValue, (drawn, judged) =>
                {
                    Log("      pictures: host " + Text(drawnHost) + " / client " + Text(drawn));
                    foreach (var key in drawnHost.Keys)
                        Check("picture: " + key, plan.alike == null || plan.alike(key, drawnHost, drawn), F(drawnHost[key]) + " on the host, " + F(drawn[key]) + " on the client");
                    Check("only the host judges", judged.Values.All(n => n == 0) && judgedHost.Values.Any(n => n > 0), "host " + Text(judgedHost) + "; client " + Text(judged));
                });
                while (it.MoveNext()) yield return null;
            }

            // ---------------------------------------------------------------- the host leaves
            plan.water(false);
            foreach (float when in plan.takeovers)
            {
                if (Has("-onlineNoTakeover")) break;
                var it = Client(plan, snapshots, stamps, blocks, kept, stamps[0] + when, null);
                while (it.MoveNext()) yield return null;
                int had = errors.Count;
                var holds = watches.Where(w => w.holds()).Select(w => w.name + " " + w.state()).ToArray();
                double from = ObstacleClock.Now, start = Time.fixedTimeAsDouble;
                ObstacleClock.Use(() => from + Time.fixedTimeAsDouble - start);
                ObstacleClock.Authority = true;
                foreach (var r in runners) { puppet.Invoke(r.pawn, new object[] { false }); r.backAt = double.NaN; r.falls = 0; }
                var was = bodies.Select(b => b.position).ToArray();
                float leap = 0f, high = -99f, fast = 0f; string leaper = "", leaps = "", faster = "";
                var hips = runners.Select(r => r.Hips).ToArray(); var put = runners.Select(r => 0).ToArray();
                for (int i = 0; i < 720; i++)
                {
                    foreach (var r in runners)
                    {
                        if (Time.timeAsDouble >= r.backAt) { r.backAt = double.NaN; Put(r, r.from, r.facing); continue; }
                        r.driver.SetCommand(default);
                    }
                    yield return null;
                    for (int k = 0; k < bodies.Length; k++)
                    {
                        float went = Vector3.Distance(bodies[k].position, was[k]);
                        if (went > leap && i < 60) { leap = went; leaper = moverNames[k]; }
                        was[k] = bodies[k].position;
                    }
                    if (Has("-onlineTrace") && i < 4) foreach (var r in runners) Trace(r, i);
                    for (int k = 0; k < runners.Count; k++)
                    {
                        var r = runners[k];
                        if (r.Hips.y > high) { high = r.Hips.y; leaps = r.name; }
                        float speed = Vector3.Distance(r.Hips, hips[k]) * 60f;
                        bool set = (bool)netSnap.GetValue(r.pawn);
                        netSnap.SetValue(r.pawn, false);
                        if (speed > fast && !set) { fast = speed; faster = r.name + " from " + F(hips[k]) + " to " + F(r.Hips) + " in frame " + i; }
                        if (speed > 25f && !set && put[k]++ < 6) Log("      " + r.name + " goes " + F(speed) + " m/s in frame " + i + ": " + F(hips[k]) + " to " + F(r.Hips) + ", widest limb " + F(r.parts.Max(p => Vector3.Distance(p.position, r.parts[0].position))));
                        hips[k] = r.Hips;
                    }
                }
                var loose = runners.Where(r => r.parts.Any(p => p.isKinematic)).Select(r => r.name).ToArray();
                string stuck = plan.stuck?.Invoke(placed);
                Check("the host leaves at " + F(when) + " s", errors.Count == had && loose.Length == 0 && stuck == null && fast < 30f, "held then: " + (holds.Length == 0 ? "nobody" : string.Join(", ", holds)) + "; the most a machine moved in a frame " + F(leap) + " m (" + leaper + "); highest hips " + F(high)
                      + " (" + leaps + "), fastest " + F(fast) + " m/s (" + faster + "); 12 s later " + (stuck ?? "nothing stuck") + ", at " + string.Join(", ", runners.Select(r => r.name + " " + F(r.Hips))));
                Clear();
                yield return null;
            }
        }

        // -onlineTrace: what a pawn is in and how its parts go, right after the host left.
        static void Trace(Runner r, int i)
        {
            string Field(string n) => pawnType.GetField(n, Every)?.GetValue(r.pawn)?.ToString() ?? pawnType.GetProperty(n, Every)?.GetValue(r.pawn)?.ToString() ?? "?";
            var touches = r.parts.SelectMany(p => Physics.OverlapSphere(p.worldCenterOfMass, .25f, ~0, QueryTriggerInteraction.Ignore)).Distinct().Where(c => !c.transform.IsChildOf(r.go.transform)).Select(c => c.name + (c.attachedRigidbody != null ? " (" + c.attachedRigidbody.name + ")" : ""));
            Log("      trace " + i + " " + r.name + ": hips " + F(r.Hips) + ", State " + Field("State") + " Grounded " + Field("Grounded") + " groundFound " + Field("groundFound") + " groundY " + Field("groundY") + " surfaceVel " + Field("surfaceVel") + " Floating " + Field("Floating") + " Climbing " + Field("Climbing") + " flight " + Field("flight") + " under " + Field("groundCollider")
                + "; parts " + string.Join(" ", r.parts.Select(p => p.name + " " + F(p.linearVelocity) + (p.angularVelocity.magnitude > 1f ? "w" + F(p.angularVelocity.magnitude) : ""))) + "; near " + string.Join(", ", touches.Take(12)));
        }

        static byte[] State()
        {
            var block = new NetBlock(new byte[Mathf.Max(1, parts.Sum(p => p.NetBytes))], 0, Mathf.Max(1, parts.Sum(p => p.NetBytes)));
            foreach (var p in parts) p.WriteNet(ref block);
            return block.Buffer;
        }

        static void Clear()
        {
            foreach (var r in runners) Object.DestroyImmediate(r.go);
            Object.DestroyImmediate(placed);
        }

        static Dictionary<string, int> Less(Dictionary<string, int> a, Dictionary<string, int> b) => a.ToDictionary(k => k.Key, k => k.Value - b[k.Key]);
        static Dictionary<string, float> LessF(Dictionary<string, float> a, Dictionary<string, float> b) => a.ToDictionary(k => k.Key, k => k.Value - b[k.Key]);
        static string Text(Dictionary<string, int> d) => string.Join(", ", d.Select(k => k.Key + " " + k.Value));
        static string Text(Dictionary<string, float> d) => string.Join(", ", d.Select(k => k.Key + " " + F(k.Value)));

        // Drawn from the snapshots until the obstacle time `until` (all of it: compared; else only played that far).
        static IEnumerator Client(Plan plan, object[] snapshots, double[] stamps, List<(double clock, byte[] data)> blocks, List<Beat> kept, double until, Action<Dictionary<string, float>, Dictionary<string, int>> done)
        {
            bool compare = until == double.MaxValue;
            var clock = new HostObstacleClock();
            // (a takeover's client comes 8 s before the host goes)
            double begin = stamps[0], first = compare ? begin : Math.Max(begin, until - 8.0), last = stamps[stamps.Length - 1];
            clock.Sample(first, Time.timeAsDouble + 1.0 / 60.0, 1.0);
            ObstacleClock.Authority = false;
            ObstacleClock.Use(() => { double t = clock.Now(Time.timeAsDouble); if (Time.inFixedTimeStep) fixedClock = t; return t; });
            Place(plan);
            foreach (var r in runners) { Spawn(r, true); r.worst = r.worstLimb = 0f; }
            object PoseOf(object snap, int k) => wireType.GetMethod("At").Invoke(snap, new object[] { k });
            var judgedBefore = plan.judged(placed); var drawnBefore = plan.pictures(placed);
            var worst = new float[movers.Length]; var worstTurn = new float[movers.Length]; var worstAt = new double[movers.Length]; var wide = new int[movers.Length];
            var free = new float[movers.Length]; var freeMay = new float[movers.Length]; var freeAt = new double[movers.Length]; var joined = new float[movers.Length]; const int Joining = 90;   // (its first second and a half: from where the prefab stands to where the host's are)
            var gripWorst = new float[watches.Count]; var gripAt = new double[watches.Count]; var gripWide = new int[watches.Count]; var gripFrames = new int[watches.Count];
            var apart = new double[watches.Count]; var apartSaid = new string[watches.Count]; var apartAll = new List<string>[watches.Count]; var apartLong = new double[watches.Count];
            for (int k = 0; k < watches.Count; k++) { apart[k] = double.NaN; apartAll[k] = new List<string>(); }
            var drawn = Activator.CreateInstance(poseType);
            var snapField = poseType.GetField("snap");
            int at = 0, block = blocks.Count(b => b.clock < first), compared = 0;
            for (int i = 0; ; i++)
            {
                double play = first + i / 60.0 + .0037;       // between the snapshots, never on one
                if (play >= last || play >= until) break;
                while (at < snapshots.Length - 2 && stamps[at + 1] < play) at++;
                float t = Mathf.Clamp01((float)((play - stamps[at]) / (stamps[at + 1] - stamps[at])));
                clock.Sample(play, Time.timeAsDouble + 1.0 / 60.0, 1.0);
                for (int k = 0; k < runners.Count; k++)
                {
                    var b = PoseOf(snapshots[at + 1], k);
                    if ((bool)snapField.GetValue(b)) { apply.Invoke(runners[k].pawn, new[] { b }); continue; }
                    blend.Invoke(null, new[] { PoseOf(snapshots[at], k), b, t, drawn });
                    apply.Invoke(runners[k].pawn, new[] { drawn });
                }
                while (block < blocks.Count && blocks[block].clock <= play + .0005)
                {
                    var read = new NetBlock(blocks[block].data, 0, blocks[block].data.Length);
                    foreach (var p in parts) p.ReadNet(ref read);
                    block++;
                }
                yield return null;
                plan.eachFrame?.Invoke(placed, i / 60f);
                if (!compare) continue;
                if (i % 600 == 599) Log("      ... " + (i + 1) / 60 + " s drawn as a client");
                if (i < 8) continue;
                compared++;
                var here = Now();
                int n = Find(kept, here.clock);
                if (n > 0)
                {
                    var a = kept[n - 1]; var b = kept[n];
                    float u = b.clock > a.clock ? (float)((here.clock - a.clock) / (b.clock - a.clock)) : 0f;
                    for (int k = 0; k < movers.Length; k++)
                    {
                        // (a cut on the host between its two frames: neither side of it is wrong)
                        float off = Mathf.Min(Vector3.Distance(here.places[k], Vector3.Lerp(a.places[k], b.places[k], u)), Mathf.Min(Vector3.Distance(here.places[k], a.places[k]), Vector3.Distance(here.places[k], b.places[k])));
                        if (i < Joining) { joined[k] = Mathf.Max(joined[k], off); continue; }
                        float only = plan.only != null ? plan.only(movers[k]) : 0f;
                        if (float.IsNaN(only)) continue;
                        if (only > 0f) { if (off > free[k]) { free[k] = off; freeAt[k] = here.clock - first; } freeMay[k] = only; if (off > .1f) wide[k]++; continue; }
                        if (off > worst[k]) { worst[k] = off; worstAt[k] = here.clock - first; }
                        if (off > .1f) wide[k]++;
                        worstTurn[k] = Mathf.Max(worstTurn[k], Mathf.Min(Quaternion.Angle(here.turns[k], Quaternion.Slerp(a.turns[k], b.turns[k], u)), Quaternion.Angle(here.turns[k], b.turns[k])));
                    }
                    for (int k = 0; k < watches.Count; k++)
                    {
                        string host = u < .5f ? a.states[k] : b.states[k];
                        bool same = here.states[k] == host || here.states[k] == a.states[k] || here.states[k] == b.states[k];
                        if (!same && double.IsNaN(apart[k])) { apart[k] = here.clock; apartSaid[k] = "host " + host + " / client " + here.states[k]; }
                        if (same && !double.IsNaN(apart[k]))
                        {
                            double lasted = here.clock - apart[k];
                            apartLong[k] = Math.Max(apartLong[k], lasted);
                            if (lasted > .1) apartAll[k].Add(F(apart[k] - first) + " s for " + F(lasted) + " s (" + apartSaid[k] + ")");
                            apart[k] = double.NaN;
                        }
                        if (!a.holds[k] || !b.holds[k] || watches[k].grip == null) continue;
                        gripFrames[k]++;
                        float off = Vector3.Distance(here.grips[k], Vector3.Lerp(a.grips[k], b.grips[k], u));
                        if (off > gripWorst[k]) { gripWorst[k] = off; gripAt[k] = here.clock - first; }
                        if (off > .1f) gripWide[k]++;
                    }
                }
                n = Find(kept, play);
                if (n <= 0) continue;
                for (int k = 0; k < runners.Count; k++)
                {
                    var a = kept[n - 1]; var b = kept[n];
                    if (a.snap[k] || b.snap[k] || n + 2 < kept.Count && (kept[n + 1].snap[k] || kept[n + 2].snap[k])) continue;
                    float u = (float)((play - a.clock) / (b.clock - a.clock));
                    var r = runners[k];
                    for (int j = 0; j < r.parts.Length; j++)
                    {
                        float off = Vector3.Distance(here.limbs[k][j], Vector3.Lerp(a.limbs[k][j], b.limbs[k][j], u));
                        if (j == 0 && off > r.worst) { r.worst = off; r.worstAt = (float)(play - first); }
                        r.worstLimb = Mathf.Max(r.worstLimb, off);
                    }
                }
            }
            if (!compare) yield break;
            for (int k = 0; k < watches.Count; k++)
                if (!double.IsNaN(apart[k])) { apartLong[k] = Math.Max(apartLong[k], last - apart[k]); apartAll[k].Add(F(apart[k] - first) + " s to the end (" + apartSaid[k] + ")"); }
            Check("something was compared", compared > plan.seconds * 50f, compared + " frames drawn as a client");
            foreach (var g in Enumerable.Range(0, movers.Length).GroupBy(k => movers[k].GetType().Name))
            {
                int w = g.OrderByDescending(k => worst[k]).First();
                Check("where the host has it: " + g.Key, g.All(k => worst[k] < .1f && worstTurn[k] < (plan.turnMay != null ? plan.turnMay(movers[k]) : 4f) && (free[k] <= 0f || free[k] < freeMay[k])), F(worst[w] * 100f) + " cm (" + moverNames[w] + " at " + F(worstAt[w]) + " s), " + F(g.Max(k => worstTurn[k])) + "°; over 10 cm for " + string.Join(", ", g.Select(k => F(wide[k] / 60f))) + " s" + (g.Any(k => freeMay[k] > 0f) ? "; while it is only looked at " + string.Join(", ", g.Select(k => F(free[k] * 100f) + " at " + F(freeAt[k]) + " s")) + " cm (up to " + F(g.Max(k => freeMay[k]) * 100f) + ")" : "") + (g.Max(k => joined[k]) > .1f ? "; in the first 1.5 s after joining " + F(g.Max(k => joined[k]) * 100f) + " cm" : ""));
            }
            for (int k = 0; k < watches.Count; k++)
                Check("does what the host's does: " + watches[k].name, apartLong[k] < .25 && gripWorst[k] < .15f, "apart at most " + F(apartLong[k]) + " s" + (apartAll[k].Count > 0 ? ": " + string.Join("; ", apartAll[k].Take(8)) + (apartAll[k].Count > 8 ? " and " + (apartAll[k].Count - 8) + " more" : "") : "")
                      + (gripFrames[k] > 0 ? "; its grip while the host's holds someone (" + F(gripFrames[k] / 60f) + " s) off by " + F(gripWorst[k] * 100f) + " cm at " + F(gripAt[k]) + " s, over 10 cm for " + F(gripWide[k] / 60f) + " s" : ""));
            Check("the pawns are drawn where the host has them", runners.All(r => r.worst < r.loose && r.worstLimb < .3f), string.Join(", ", runners.Select(r => r.name + " " + F(r.worst * 100f) + " cm (limbs " + F(r.worstLimb * 100f) + ") at " + F(r.worstAt) + " s")));
            done?.Invoke(LessF(plan.pictures(placed), drawnBefore), Less(plan.judged(placed), judgedBefore));
            Clear();
            yield return null;
        }
    }
}
