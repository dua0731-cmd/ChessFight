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
    // What is in a section is in SectionOnlineCheck.<section>.cs: a `static Plan <Section>()`, found by its name (-Section). What is
    // heard is in SectionOnlineCheck.Sounds.cs. Tools/Run-SectionOnline.ps1. (The pawn's assembly is not
    // referenced here: read by name.)
    [InitializeOnLoad]
    public static partial class SectionOnlineCheck
    {
        const string Active = "ChessFight.SectionOnline", Exit = "ChessFight.SectionOnlineExit", Bad = "ChessFight.SectionOnlineBad";
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab", LightScene = "Assets/Scenes/PawnRush_Courses.unity";
        const BindingFlags Every = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        const double Limit = 900.0 /* a section */, Began = 1798300000.0;
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/SectionOnline"));

        sealed class Runner
        {
            public string name;
            public Vector3 from, facing = Vector3.forward;
            public int team;
            public Func<Runner, float, CharacterCommand> command = (r, t) => default;
            public Action<Runner, float> does;            // before its command, each frame (the host's only)
            public int step; public float at;             // the script's own
            public GameObject go; public MonoBehaviour pawn; public ICharacterDriver driver; public ILaunchable one; public Rigidbody[] parts;
            public double backAt = double.NaN;
            public int snaps, falls;
            public float loose = .06f;                    // how far off it may be drawn (m): a lost snapshot at a sharp turn
            public float worst, worstLimb, worstAt;
            // the limb that was off by worstLimb and when; and the most the hips and a limb were off while one snapshot was missing (drawn
            // straight over 1/30 s: a pawn struck in between is up to its speed x 1/60 s off, whatever the section does)
            public string limbSaid = "", limbLostSaid = ""; public float worstLimbLost, worstLost, worstLostAt;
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
            // An effect every PC plays to its end in its own time, from when it saw it begin: how much later than the host's that may be over
            // a far line (s; FarLine.Stall: what set it off came to pass while no word came). 0: a state, which is to be the host's at once.
            public double late;
        }

        // What a section brings: its prefab, its pawns, its devices, its counts of what only the host may judge, its pictures.
        sealed class Plan
        {
            public string prefab, frameName;
            // a machine that is only looked at just now (nobody can be touched by it): how far off it may be drawn (m), NaN: it is not seen
            public Func<Component, float> only;
            // how far it may be turned from the host's (degrees), where that is not 4
            public Func<Component, float> turnMay;
            public float seconds;
            public List<Runner> runners;
            public Action<GameObject> ready = _ => { };       // the section is there, the pawns not yet
            public Func<GameObject, List<Watch>> watch = _ => new List<Watch>();
            public Func<GameObject, Dictionary<string, int>> judged = _ => new Dictionary<string, int>();
            public Func<Component, bool> machine = _ => true;  // false: a body of the section that is not to be compared (say why)
            // sounds: where the listener is so many seconds in (null: each pawn's start in turn, 5 s each), a clip's common name (null: not
            // compared; the number of a take is taken off by itself), what each PC has of its own, how late (s) and how far off (m) one may be
            public Func<double, Vector3> ear; public Func<string, string> soundName; public Func<string, bool> soundOwn;
            public double soundLate = .15; public float soundApart = 1.5f;
            public Func<GameObject, Dictionary<string, float>> pictures = _ => new Dictionary<string, float>();
            public Func<string, Dictionary<string, float>, Dictionary<string, float>, bool> alike;
            public Action<GameObject, float> eachFrame;
            public float[] takeovers = new float[0];
            public Action<bool> water = _ => { };        // the water solved unseen (slow) or not
            public Func<GameObject, string> stuck;       // after a takeover: what is wrong, null nothing
            public Func<GameObject, string> taken;       // as it takes over and 0.2 s after: what the new host has of it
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
        static Component[] movers; static Rigidbody[] bodies; static string[] moverNames, moverKinds; static List<Watch> watches; static ISectionNetPart[] parts;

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

        static bool soft;       // (over a far line: told, held against nothing)

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : soft ? "far   " : "FAIL  ") + name + ": " + detail);
            if (!ok && !soft) failed++;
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
                if (EditorApplication.timeSinceStartup - began > Limit * Sections.Length) throw new InvalidOperationException("ran over " + Limit * Sections.Length + " s");
                more = script.MoveNext();
            }
            catch (Exception e) { Check("run", false, e.ToString()); }
            if (more) return;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            KillVolume.Entered -= Fell;
            ObstacleClock.Use(null);
            ObstacleClock.Authority = true;
            StopListening();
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
            frame = string.IsNullOrEmpty(plan.frameName) ? placed.transform : placed.GetComponentsInChildren<Transform>(true).First(t => t.name == plan.frameName);
            // Every moving obstacle, and every other body that something moves (kinematic); one left to physics is only named: a
            // Watch of the section's is to look at it.
            var all = placed.GetComponentsInChildren<Rigidbody>().Where(b => b.isKinematic || b.GetComponent<Obstacle>() != null).ToArray();
            movers = all.Select(b =>
            {
                var obstacle = b.GetComponent<Obstacle>();
                var other = obstacle != null ? null : b.GetComponents<MonoBehaviour>().FirstOrDefault(m => m != null);
                return obstacle != null ? obstacle : other != null ? other : (Component)b;
            }).Where(plan.machine).ToArray();
            bodies = movers.Select(m => m.GetComponent<Rigidbody>()).ToArray();
            moverKinds = movers.Select(m => m is Rigidbody ? "body " + Bare(m.name) : m.GetType().Name).ToArray();
            moverNames = movers.Select((m, i) => moverKinds[i] + " " + moverKinds.Take(i).Count(o => o == moverKinds[i]) + (m is Obstacle ? "" : " (" + m.name + ")")).ToArray();
            var loose = placed.GetComponentsInChildren<Rigidbody>().Except(all).Select(b => Bare(b.name)).GroupBy(n => n).Select(g => g.Key + " " + g.Count()).ToArray();
            if (loose.Length > 0) Log("      left to physics on this side, NOT compared: " + string.Join(", ", loose.Take(20)));
            watches = plan.watch(placed);
            parts = placed.GetComponentsInChildren<ISectionNetPart>(true);
        }

        static string Bare(string name) => name.Replace("(Clone)", "").TrimEnd(' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_', '(', ')');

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
            if (r.driver is ITeamAssignable member) member.AssignTeam(r.team);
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
            places = bodies.Select(b => b != null ? b.position : Vector3.zero).ToArray(), turns = bodies.Select(b => b != null ? b.rotation : Quaternion.identity).ToArray(),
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
            EarOn(cam);
            foreach (string name in Sections)
            {
                var it = Section(name);
                while (it.MoveNext()) yield return null;
            }
        }

        static string[] Sections => Arg("-onlineSection").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);

        static Plan PlanOf(string section)
        {
            var plans = typeof(SectionOnlineCheck).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Where(m => m.ReturnType == typeof(Plan) && m.GetParameters().Length == 0).ToArray();
            var plan = plans.FirstOrDefault(m => string.Equals(m.Name, section, StringComparison.OrdinalIgnoreCase));
            if (plan == null) throw new InvalidOperationException("no section " + section + "; there are " + string.Join(", ", plans.Select(m => m.Name)));
            return (Plan)plan.Invoke(null, null);
        }

        static IEnumerator Section(string section)
        {
            if (Sections.Length > 1) Log("\n==== " + section + " ====");
            int failedBefore = failed;
            Plan plan = PlanOf(section);
            string only = Arg("-onlineOnly");
            if (only != "") plan.runners = plan.runners.Where(r => r.name.Contains(only)).ToList();
            runners = plan.runners;
            if (runners.Count > 12) throw new InvalidOperationException(section + " has " + runners.Count + " pawns; a snapshot carries 12 (RagdollWire.MaxPawns) and leaves the rest out");
            if (Arg("-onlineLeave") != "") plan.takeovers = Arg("-onlineLeave").Split(' ').Select(a => float.Parse(a, CultureInfo.InvariantCulture)).ToArray();
            if (float.TryParse(Arg("-onlineSeconds"), NumberStyles.Float, CultureInfo.InvariantCulture, out float s)) plan.seconds = s;

            // ---------------------------------------------------------------- the host
            plan.water(true);
            ObstacleClock.Authority = true;
            hostOffset = Began - Time.fixedTimeAsDouble;       // (the same course clock every run: the same run again)
            ObstacleClock.Use(HostClock);
            Place(plan);
            var hostNames = moverNames;
            Log("      physics every " + F(Time.fixedDeltaTime * 1000f) + " ms; " + movers.Length + " machines: " + string.Join(", ", moverKinds.GroupBy(m => m).Select(g => g.Key + " " + g.Count())));
            Log("      " + parts.Length + " parts send their state, " + parts.Sum(p => p.NetBytes) + " bytes: " + string.Join(", ", parts.GroupBy(p => p.GetType().Name).Select(g => g.Key + " " + g.Count())));
            for (int i = 0; i < 90; i++) yield return null;       // (it has been there a while as the client comes)
            plan.ready(placed);
            foreach (var r in runners) Spawn(r, false);
            for (int i = 0; i < 20; i++) yield return null;
            var kept = new List<Beat>(); var bytes = new List<(double clock, byte[] data)>(); var blocks = new List<(double clock, byte[] data)>();
            var judgedBefore = plan.judged(placed); var drawnBefore = plan.pictures(placed);
            int frames = Mathf.RoundToInt(plan.seconds * 60f);
            var far = OverFar ? new FarLine(frames) : null;
            var heardHost = new Hearing();
            earBase = ObstacleClock.Now;
            Listen(heardHost, plan);
            for (int i = 0; i < frames; i++)
            {
                float t = i / 60f;
                EarTo(ObstacleClock.Now);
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
                Hark(beat.clock);
                if (far != null ? far.Shot(i) : i % 8 != 5 || i == frames - 1) bytes.Add((beat.clock, (byte[])((byte[])pack.Invoke(null, new object[] { 1ul, (uint)i + 1, (uint)(i * 1000 / 60), list, beat.clock })).Clone()));   // (its array is the next one's too)
                if (far != null ? far.Word(i) : i % 2 == 0 && i % 16 != 10) blocks.Add((beat.clock, State()));
                plan.eachFrame?.Invoke(placed, t);
                if (i % 600 == 599) Log("      ... " + (i + 1) / 60 + " s as the host");
            }
            hearing = null;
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
                var heardClient = new Hearing();
                var it = Client(plan, snapshots, stamps, blocks, kept, double.MaxValue, heardClient, heardHost, far, 0.0, (drawn, judged) =>
                {
                    Check("the same machines on both", hostNames.SequenceEqual(moverNames), hostNames.Length + " on the host, " + moverNames.Length + " on the client");
                    if (far != null) FarSounds(plan, heardHost, heardClient);
                    else CompareSounds(plan, heardHost, heardClient, stamps[0], stamps[stamps.Length - 1]);
                    Log("      pictures: host " + Text(drawnHost) + " / client " + Text(drawn));
                    foreach (var key in far != null ? Enumerable.Empty<string>() : drawnHost.Keys)
                        Check("picture: " + key, plan.alike == null || plan.alike(key, drawnHost, drawn), F(drawnHost[key]) + " on the host, " + F(drawn[key]) + " on the client");
                    if (judgedHost.Count == 0) Log("      JUDGED: this section counts nothing (plan.judged), so who judges was not looked at here");
                    else Check("only the host judges", judged.Values.All(n => n == 0) && judgedHost.Values.Any(n => n > 0), "host " + Text(judgedHost) + "; client " + Text(judged));
                });
                while (it.MoveNext()) yield return null;
            }

            // ---------------------------------------------------------------- the host leaves
            plan.water(false);
            int left = 0;
            foreach (float when in plan.takeovers)
            {
                if (Has("-onlineNoTakeover")) break;
                // (over a far line it says so as it goes, or is only silent: in turn)
                double silence = left++ % 2 == 0 ? FarLine.Gone : FarLine.Quits;
                var it = Client(plan, snapshots, stamps, blocks, kept, stamps[0] + when, null, null, far, silence, null);
                while (it.MoveNext()) yield return null;
                int had = errors.Count;
                var holds = watches.Where(w => w.holds()).Select(w => w.name + " " + w.state()).ToArray();
                double from = far != null ? farClock : ObstacleClock.Now, start = Time.fixedTimeAsDouble;
                if (far != null) Log("      ... " + F(silence) + " s without a word: the new host's clock is " + F(from - ObstacleClock.Now) + " s on from what was drawn last");
                ObstacleClock.Use(() => from + Time.fixedTimeAsDouble - start);
                if (far != null) ObstacleClock.Jumped();
                if (plan.taken != null) Log("      as the host goes: " + plan.taken(placed));
                ObstacleClock.Authority = true;
                foreach (var r in runners) { puppet.Invoke(r.pawn, new object[] { false }); r.backAt = double.NaN; r.falls = 0; }
                var was = bodies.Select(b => b != null ? b.position : Vector3.zero).ToArray();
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
                    if (i == 11 && plan.taken != null) Log("      0.2 s after: " + plan.taken(placed));
                    for (int k = 0; k < bodies.Length; k++)
                    {
                        if (bodies[k] == null) continue;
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
            if (Sections.Length > 1) Log("==== " + section + ": " + (failed == failedBefore ? "ALL PASS" : failed - failedBefore + " FAILED") + " ====");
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
        static IEnumerator Client(Plan plan, object[] snapshots, double[] stamps, List<(double clock, byte[] data)> blocks, List<Beat> kept, double until, Hearing heard, Hearing hostHeard, FarLine line, double silence, Action<Dictionary<string, float>, Dictionary<string, int>> done)
        {
            bool compare = until == double.MaxValue;
            var clock = new HostObstacleClock();
            // (a takeover's client comes 8 s before the host goes)
            double begin = stamps[0], first = compare ? begin : Math.Max(begin, until - 8.0), last = stamps[stamps.Length - 1];
            clock.Sample(first, Time.timeAsDouble + 1.0 / 60.0, 1.0);
            ObstacleClock.Authority = false;
            ObstacleClock.Use(() => { double t = clock.Now(Time.timeAsDouble); if (Time.inFixedTimeStep) fixedClock = t; return t; });
            Place(plan);
            foreach (var r in runners) { Spawn(r, true); r.worst = r.worstLimb = r.worstLimbLost = r.worstLost = 0f; r.limbSaid = r.limbLostSaid = ""; }
            object PoseOf(object snap, int k) => wireType.GetMethod("At").Invoke(snap, new object[] { k });
            var judgedBefore = plan.judged(placed); var drawnBefore = plan.pictures(placed);
            var worst = new float[movers.Length]; var worstTurn = new float[movers.Length]; var worstAt = new double[movers.Length]; var wide = new int[movers.Length];
            var free = new float[movers.Length]; var freeMay = new float[movers.Length]; var freeAt = new double[movers.Length]; var joined = new float[movers.Length]; const int Joining = 90;   // (its first second and a half: from where the prefab stands to where the host's are)
            var gripWorst = new float[watches.Count]; var gripAt = new double[watches.Count]; var gripWide = new int[watches.Count]; var gripFrames = new int[watches.Count];
            // (a far line only: for how many frames on end a grip, a turn has been past its limit, and the most of it - Passing)
            var gripRun = new int[watches.Count]; var gripLong = new int[watches.Count]; var turnRun = new int[movers.Length]; var turnLong = new int[movers.Length];
            var apart = new double[watches.Count]; var apartSaid = new string[watches.Count]; var apartAll = new List<string>[watches.Count]; var apartLong = new double[watches.Count];
            for (int k = 0; k < watches.Count; k++) { apart[k] = double.NaN; apartAll[k] = new List<string>(); }
            var drawn = Activator.CreateInstance(poseType);
            var snapField = poseType.GetField("snap");
            int at = 0, block = blocks.Count(b => b.clock < first), compared = 0, hit = 0;
            var far = line != null ? new FarPlay(line, stamps, first, until, compare ? .3 : silence) : null;
            var missWorst = new float[watches.Count]; var missAt = new double[watches.Count];   // (... and its grips where a word was missing)
            var hushWorst = new float[movers.Length];     // (over a far line: how far off while no word of the course came)
            if (heard != null) Listen(heard, plan);
            for (int i = 0; ; i++)
            {
                double play = first + i / 60.0 + .0037;       // between the snapshots, never on one
                if (far != null)
                {
                    if (!far.Step()) break;
                    play = far.Play;
                    at = far.From;
                }
                else if (play >= last || play >= until) break;
                while (far == null && at < snapshots.Length - 2 && stamps[at + 1] < play) at++;
                float t = Mathf.Clamp01((float)((play - stamps[at]) / (stamps[at + 1] - stamps[at])));
                clock.Sample(play, Time.timeAsDouble + 1.0 / 60.0, far != null ? far.Rate : 1.0);
                for (int k = 0; k < runners.Count; k++)
                {
                    var b = PoseOf(snapshots[at + 1], k);
                    if ((bool)snapField.GetValue(b)) { apply.Invoke(runners[k].pawn, new[] { b }); continue; }
                    blend.Invoke(null, new[] { PoseOf(snapshots[at], k), b, t, drawn });
                    apply.Invoke(runners[k].pawn, new[] { drawn });
                }
                while (block < blocks.Count && blocks[block].clock <= play + .0005 && (far == null || far.Came(block)))
                {
                    var read = new NetBlock(blocks[block].data, 0, blocks[block].data.Length);
                    foreach (var p in parts) p.ReadNet(ref read);
                    block++;
                }
                EarTo(play);
                for (; hostHeard != null && hit < hostHeard.hits.Count && hostHeard.hits[hit].clock <= play; hit++)
                {
                    replaying = true;
                    CourseHitSound.Hear(hostHeard.hits[hit].kind, hostHeard.hits[hit].at, hostHeard.hits[hit].strength);
                    replaying = false;
                }
                yield return null;
                if (heard != null) Hark(ObstacleClock.Now);
                plan.eachFrame?.Invoke(placed, i / 60f);
                if (!compare) continue;
                if (i % 600 == 599) Log("      ... " + (i + 1) / 60 + " s drawn as a client");
                if (i < 8) continue;
                compared++;
                double word = block > 0 ? blocks[block - 1].clock : double.NegativeInfinity;
                bool hushed = far != null && far.Hushed(word), missed = far != null && !hushed && far.Missed(word);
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
                        if (hushed || missed) { hushWorst[k] = Mathf.Max(hushWorst[k], off); continue; }
                        float only = plan.only != null ? plan.only(movers[k]) : 0f;
                        if (float.IsNaN(only)) continue;
                        if (only > 0f) { if (off > free[k]) { free[k] = off; freeAt[k] = here.clock - first; } freeMay[k] = only; if (off > .1f) wide[k]++; continue; }
                        if (off > worst[k]) { worst[k] = off; worstAt[k] = here.clock - first; }
                        if (off > .1f) wide[k]++;
                        // (as with the places: either side of a cut. The gallery's lifted board goes back to its slot from 32 degrees in one.)
                        float turned = Mathf.Min(Quaternion.Angle(here.turns[k], Quaternion.Slerp(a.turns[k], b.turns[k], u)), Mathf.Min(Quaternion.Angle(here.turns[k], a.turns[k]), Quaternion.Angle(here.turns[k], b.turns[k])));
                        worstTurn[k] = Mathf.Max(worstTurn[k], turned);
                        turnRun[k] = turned < TurnMay(plan, movers[k]) ? 0 : turnRun[k] + 1;
                        turnLong[k] = Mathf.Max(turnLong[k], turnRun[k]);
                    }
                    for (int k = 0; k < watches.Count; k++)
                    {
                        if (hushed) { apart[k] = double.NaN; continue; }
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
                        float off = Vector3.Distance(here.grips[k], Vector3.Lerp(a.grips[k], b.grips[k], u));
                        if (missed) { if (off > missWorst[k]) { missWorst[k] = off; missAt[k] = here.clock - first; } continue; }
                        gripFrames[k]++;
                        if (off > gripWorst[k]) { gripWorst[k] = off; gripAt[k] = here.clock - first; }
                        if (off > .1f) gripWide[k]++;
                        gripRun[k] = off < .15f ? 0 : gripRun[k] + 1;
                        gripLong[k] = Mathf.Max(gripLong[k], gripRun[k]);
                    }
                }
                n = Find(kept, play);
                if (n <= 0) continue;
                double gap = stamps[at + 1] - stamps[at];
                if (far != null && (gap > .11 || far.PastNewest)) continue;   // (straight over what was lost: nobody could draw that)
                bool lost = gap > (far != null ? 1.5 / 30.0 : 1.5 / 60.0);   // the snapshot between these two never came
                for (int k = 0; k < runners.Count; k++)
                {
                    var a = kept[n - 1]; var b = kept[n];
                    if (a.snap[k] || b.snap[k] || n + 2 < kept.Count && (kept[n + 1].snap[k] || kept[n + 2].snap[k])) continue;
                    float u = (float)((play - a.clock) / (b.clock - a.clock));
                    var r = runners[k];
                    for (int j = 0; j < r.parts.Length; j++)
                    {
                        float off = Vector3.Distance(here.limbs[k][j], Vector3.Lerp(a.limbs[k][j], b.limbs[k][j], u));
                        if (j == 0 && lost) { if (off > r.worstLost) { r.worstLost = off; r.worstLostAt = (float)(play - first); } }
                        else if (j == 0 && off > r.worst) { r.worst = off; r.worstAt = (float)(play - first); }
                        if (lost) { if (off > r.worstLimbLost) { r.worstLimbLost = off; r.limbLostSaid = r.parts[j].name + " at " + F((float)(play - first)) + " s"; } }
                        else if (off > r.worstLimb) { r.worstLimb = off; r.limbSaid = r.parts[j].name + " at " + F((float)(play - first)) + " s"; }
                    }
                }
            }
            hearing = null;
            if (far != null) farClock = kept[0].clock + far.Local;
            if (!compare) yield break;
            for (int k = 0; k < watches.Count; k++)
                if (!double.IsNaN(apart[k])) { apartLong[k] = Math.Max(apartLong[k], last - apart[k]); apartAll[k].Add(F(apart[k] - first) + " s to the end (" + apartSaid[k] + ")"); }
            Check("something was compared", compared > plan.seconds * 50f, compared + " frames drawn as a client");
            if (far != null)
            {
                Log("      a far line: " + far.Said());
                var late = Enumerable.Range(0, watches.Count).Where(k => missWorst[k] > .1f).Select(k => watches[k].name + " " + F(missWorst[k] * 100f) + " cm at " + F(missAt[k]) + " s").ToArray();
                Log("      while the last word was missing, over 10 cm: " + (late.Length > 0 ? string.Join(", ", late) : "nothing"));
                var wild = Enumerable.Range(0, movers.Length).Where(k => hushWorst[k] > .1f).GroupBy(k => moverKinds[k]).Select(g => g.Key + " " + F(g.Max(k => hushWorst[k]) * 100f) + " cm").ToArray();
                Log("      machines then and while nothing came, over 10 cm: " + (wild.Length > 0 ? string.Join(", ", wild) : "none"));
            }
            foreach (var g in Enumerable.Range(0, movers.Length).GroupBy(k => moverKinds[k]))
            {
                int w = g.OrderByDescending(k => worst[k]).First();
                Check("where the host has it: " + g.Key, g.All(k => worst[k] < .1f && (worstTurn[k] < TurnMay(plan, movers[k]) || far != null && Passing(turnLong[k], worstTurn[k], 15f)) && (free[k] <= 0f || free[k] < freeMay[k])), F(worst[w] * 100f) + " cm (" + moverNames[w] + " at " + F(worstAt[w]) + " s), " + F(g.Max(k => worstTurn[k])) + "°; over 10 cm for " + (g.Any(k => wide[k] > 0) ? string.Join(", ", g.Where(k => wide[k] > 0).Take(12).Select(k => moverNames[k] + " " + F(wide[k] / 60f))) : "0") + " s" + (g.Any(k => freeMay[k] > 0f) ? "; while it is only looked at " + string.Join(", ", g.Select(k => F(free[k] * 100f) + " at " + F(freeAt[k]) + " s")) + " cm (up to " + F(g.Max(k => freeMay[k]) * 100f) + ")" : "") + (g.Max(k => joined[k]) > .1f ? "; in the first 1.5 s after joining " + F(g.Max(k => joined[k]) * 100f) + " cm" : "") + (g.Max(k => hushWorst[k]) > .1f ? "; while no word came " + F(g.Max(k => hushWorst[k]) * 100f) + " cm" : ""));
            }
            for (int k = 0; k < watches.Count; k++)
                Check("does what the host's does: " + watches[k].name, apartLong[k] < (far != null ? Math.Max(.25, watches[k].late) : .25) && (gripWorst[k] < .15f || far != null && Passing(gripLong[k], gripWorst[k], .5f)), "apart at most " + F(apartLong[k]) + " s" + (apartAll[k].Count > 0 ? ": " + string.Join("; ", apartAll[k].Take(8)) + (apartAll[k].Count > 8 ? " and " + (apartAll[k].Count - 8) + " more" : "") : "")
                      + (gripFrames[k] > 0 ? "; its grip while the host's holds someone (" + F(gripFrames[k] / 60f) + " s) off by " + F(gripWorst[k] * 100f) + " cm at " + F(gripAt[k]) + " s, over 10 cm for " + F(gripWide[k] / 60f) + " s" + (gripLong[k] > 0 ? ", over 15 for " + F(gripLong[k] / 60f) + " s on end" : "") : ""));
            // (30 snapshots a second: a pawn struck between two of them is up to twice as far off as at 60, whatever the section does)
            soft = far != null;
            Check("the pawns are drawn where the host has them", runners.All(r => r.worst < r.loose && r.worstLost < Mathf.Max(r.loose, .25f) && r.worstLimb < .3f && r.worstLimbLost < .45f), string.Join(", ", runners.Select(r => r.name + " " + F(r.worst * 100f) + " cm (limbs " + F(r.worstLimb * 100f) + (r.worstLimb > .15f ? ": " + r.limbSaid : "")
                + (r.worstLimbLost > .15f && r.worstLimbLost > r.worstLimb ? "; " + F(r.worstLimbLost * 100f) + " where a snapshot was missing: " + r.limbLostSaid : "") + ") at " + F(r.worstAt) + " s" + (r.worstLost > r.worst ? ", " + F(r.worstLost * 100f) + " cm where a snapshot was missing at " + F(r.worstLostAt) + " s" : ""))));
            var pictured = LessF(plan.pictures(placed), drawnBefore);
            soft = false;
            done?.Invoke(pictured, Less(plan.judged(placed), judgedBefore));
            Clear();
            yield return null;
        }
    }
}
