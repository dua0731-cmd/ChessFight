using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1131: the course eagle's ways, every obstacle section in turn, in Play Mode, offline (the obstacle clock is the
    // scene's time, run at TimeScale x). For each: the section built from its prefab, its relief given as a round gives it
    // (SectionRelief.Apply -> the eagles), the ways planned; a picture from above with the ways drawn on it (stops gold,
    // checkpoints flown past red, what is broken through magenta); the player pawn (RagdollPawn prefab, its whole
    // ragdoll; -standin: a 1 m capsule) put down just inside the entry: its own eagle must come for it (12-22: each pawn's
    // eagle fetches it) and hover over it, then it takes a leg (put on at once) and is carried to the exit without a stop -
    // how far it was kept off the leg, what it hit, whether it was put back (respawn), the eagle's slowest speed on the
    // way and how long it slowed for the rider; "drone" pictures from behind the eagle along its line; and a 30 fps flight
    // film (the fetch and the carry) of the portrait gallery and the water garden. Nobody plays it: how taking a leg
    // feels, how the dressed map looks round the eagle, is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.CourseEagleCheck.RunBatch -logFile <file>
    //   (Tools/Run-CourseEagle.ps1 does it on a copy of the project; -Only <section id part> for one section)
    // Results: Logs/CourseEagle/report.txt, ways.json and <section>_*.jpg.
    [InitializeOnLoad]
    public static class CourseEagleCheck
    {
        const string ActiveKey = "ChessFight.R1131.Eagle.Play", ExitKey = "ChessFight.R1131.Eagle.Exit", BadKey = "ChessFight.R1131.Eagle.Bad";
        const string OnlyKey = "ChessFight.R1131.Eagle.Only";
        const string Folder = "Logs/CourseEagle", Report = "report.txt", PrefabFolder = "Assets/Prefabs/PawnRushSections";
        const float TimeScale = 4f, Settle = 1.5f, Limit = 3600f;
        const int Drones = 6;

        static readonly List<string> prefabs = new List<string>();
        static readonly List<string> failures = new List<string>();
        static readonly List<string> errors = new List<string>();
        static readonly StringBuilder json = new StringBuilder();
        static int next, stage, route;
        static GameObject placed;
        static PawnRushSection section;
        static CourseEagleFlights flights;
        // The rider: by default the real player pawn (Assets/Prefabs/RagdollPawn.prefab, its whole ragdoll - arms, legs,
        // head - as a player is carried, so it snags where a player would); "-standin" for the old 1 m capsule.
        const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab", StandInKey = "ChessFight.R1131.Eagle.StandIn";
        static GameObject riderGo;
        static ICarriable rider;
        static Rigidbody riderHips;
        static int riderHits;
        static readonly List<string> riderBumped = new List<string>();   // what it hit while carried, the last few
        static Vector3 RiderAt => riderHips != null ? riderHips.position : riderGo != null ? riderGo.transform.position : Vector3.zero;
        static Vector3? lastRiderAt;
        static string respawned;   // C3: where it was put back from, to, when

        // A flight film of these sections' first way: a following camera, one frame per 1/30 s of the scene's time
        // (Time.captureDeltaTime, at x1 while filming), <section>_video/f00001.jpg...; Tools/Run-CourseEagle.ps1 makes the mp4.
        static readonly string[] Filmed = { "PortraitGallery", "RoyalWaterGarden" };
        const int FilmFps = 30, FilmWidth = 1280, FilmHeight = 720;
        static bool filming;
        static int filmFrames, filmLastFrame;
        static Vector3 filmCam, filmLook;
        static Vector3? filmPut;   // where the film's camera was last frame

        // Pulled off the leg on the way: its eagle comes back for it (Arrived), it takes the leg again a second later and
        // goes on; C1 is where it is finally let go. The whole carry may take RideSeconds x 3 + 40 s.
        static int losses;
        static readonly List<string> lossNotes = new List<string>();
        static bool refetchFailed;
        static double lostAt;

        static bool IsRider(Component c) => riderGo != null && c.transform.IsChildOf(riderGo.transform);

        // Every body of the rider hears its hits; while carried, what is not its own eagle is a bump.
        sealed class Ear : MonoBehaviour
        {
            void OnCollisionEnter(Collision c)
            {
                if (rider == null || flights == null || !flights.IsCarrying(rider)) return;
                if (IsRider(c.collider) || c.collider.GetComponentInParent<CourseEagleBird>() != null) return;   // itself, its own eagle's legs
                riderHits++;
                riderBumped.Add(Describe(c.collider) + " t" + F(ObstacleClock.Now));
                if (riderBumped.Count > 4) riderBumped.RemoveAt(0);
            }
        }
        static double placedAt, boardAt, riderAt, arrivedAt;
        static float slowest, slowedFor, slowYaw, slowTau;
        static Vector3 slowAt;   // P1: the eagle's slowest speed mid-carry, where (its heading, the carry clock then), how long it slowed for the rider (s)
        static double began;
        static float worstOff, offFar;
        static double farTime, lastClock;   // C2: how long (the obstacle clock's seconds) it hung over 1.2 m off (a pawn trails its eagle about 1 m on turns, PC check 6) - not editor updates, which run by the thousand
        static readonly HashSet<int> lookedBack = new HashSet<int>();   // smashes pictured from behind, this trip
        static int farSteps, steps, drone;
        static Vector3 worstAt;
        static Camera camera;
        static Light sun;

        // A rider with a body: carried as a pawn is (its velocity steered onto the point, gravity taken out), knocked off
        // its way by what it hits.
        sealed class StandIn : MonoBehaviour, ICharacterDriver, ICarriable
        {
            public Rigidbody body;
            public bool carried;
            public int Hits;
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { transform.position = position; body.position = position; }
            public Vector3 HipsPosition => body.position;
            public void CarryTo(Vector3 hips, Vector3 velocity, float gain)
            {
                carried = true;
                Vector3 want = velocity + (hips - body.position) * gain;
                if (want.sqrMagnitude > 900f) want = want.normalized * 30f;
                body.linearVelocity = want - Physics.gravity * Time.fixedDeltaTime;
            }
            public void EndCarry(Vector3 velocity) { carried = false; body.linearVelocity = velocity; }
        }

        static CourseEagleCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        // A collider by its path under the section (the last three names), and what it is: a device (Obstacle), with a body.
        static string Describe(Collider c)
        {
            if (c == null) return "?";
            var names = new List<string>();
            for (var t = c.transform; t != null && names.Count < 3; t = t.parent) names.Insert(0, t.name);
            var device = c.GetComponentInParent<Obstacle>();
            return string.Join("/", names) + (device != null ? " [장치 " + device.GetType().Name + "]" : "") + (c.attachedRigidbody != null ? " [body]" : "");
        }

        // What stands within 1.5 m of a point (not the rider, not an eagle).
        static string Around(Vector3 p)
        {
            var near = new List<string>();
            foreach (var c in Physics.OverlapSphere(p, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsRider(c) || c.GetComponentInParent<CourseEagleBird>() != null) continue;
                string d = Describe(c);
                if (!near.Contains(d)) near.Add(d);
                if (near.Count >= 5) break;
            }
            return near.Count == 0 ? "nothing" : string.Join("; ", near);
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Vs(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[CourseEagle] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Course Eagles (Play, every obstacle section)", false, 230)]
        public static void RunMenu() => Run(null);

        public static void RunBatch()
        {
            string only = null;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-only") only = args[i + 1];
            SessionState.SetBool(StandInKey, Array.IndexOf(args, "-standin") >= 0);
            Run(only);
        }

        static void Run(string only)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.jpg")) File.Delete(old);
            foreach (var old in Directory.GetDirectories(Folder, "*_video")) Directory.Delete(old, true);
            foreach (var old in Directory.GetFiles(Folder, "*.mp4")) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, Report), "R1131 course eagles (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), Play, offline, " + (SessionState.GetBool(StandInKey, false) ? "a stand-in rider (1 m capsule)" : "the player pawn (" + PawnPath + ")") + ", x" + TimeScale + " time.\n");
            File.WriteAllText(Path.Combine(Folder, "ways.json"), "");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(OnlyKey, only ?? "");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(BadKey, 0);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                failures.Clear(); errors.Clear(); json.Clear();
                prefabs.Clear();
                string only = SessionState.GetString(OnlyKey, "");
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid), file = Path.GetFileNameWithoutExtension(path);
                    if (!(file.StartsWith("Early_1-") || file.StartsWith("Mid_2-") || file.StartsWith("Late_3-") || file == "Final_WarRoom")) continue;
                    if (file.Contains("TempFloor")) continue;
                    if (only.Length > 0 && !file.Contains(only)) continue;
                    prefabs.Add(path);
                }
                prefabs.Sort(StringComparer.Ordinal);
                next = 0; stage = 0; placed = null;
                began = EditorApplication.timeSinceStartup;
                Time.timeScale = TimeScale;
                Application.logMessageReceived += OnLog;
                Application.logMessageReceivedThreaded -= OnLogThreaded;
                Application.logMessageReceivedThreaded += OnLogThreaded;
                camera = new GameObject("R1131 check camera").AddComponent<Camera>();
                camera.enabled = false;
                sun = new GameObject("R1131 check sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.1f;
                sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
                Log("Obstacle sections: " + prefabs.Count);
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        // The eagles' own lines (the planner and Board log where the carry slows under 2.4 m/s; 12-24 the walls from the
        // section's models, the way planned and how long it took), from any thread: kept here and written into the report
        // on the next Tick, under the section they belong to.
        const string SlowPrefix = "[PawnRush] 독수리 느린 굽이";
        static readonly string[] KeptPrefixes = { SlowPrefix, "[PawnRush] 독수리가 보는 모델 벽", "[PawnRush] 독수리 길 -", "[PawnRush] 독수리가 부수고 지나감", "[PawnRush] 독수리:" };
        static readonly Queue<string> slowLines = new Queue<string>();
        static void OnLogThreaded(string condition, string stack, LogType type)
        {
            if (condition == null || !Array.Exists(KeptPrefixes, p => condition.StartsWith(p))) return;
            lock (slowLines) slowLines.Enqueue(condition);
        }
        static void DrainSlow()
        {
            lock (slowLines)
                while (slowLines.Count > 0) Log("      " + slowLines.Dequeue().Replace("[PawnRush] ", ""));
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type")) return;
            if (buildingSeen) { if (type != LogType.Log) seenComplaints++; return; }   // the check's own model copies (unreadable meshes), not the eagles
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                if (stack != null && (stack.Contains("CourseEagle") || condition.Contains("CourseEagle"))) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;   // an error logged in Play pauses the editor (as the other checks)
            try
            {
                DrainSlow();
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    if (next >= prefabs.Count) { Stop(); return; }
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabs[next]);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    section = placed.GetComponent<PawnRushSection>();
                    flights = null; rider = null; riderGo = null; riderHips = null; stage = 0; route = 0;
                    Log("");
                    Log("== " + Path.GetFileNameWithoutExtension(prefabs[next]));
                    return;
                }
                if (stage >= 2) BreachWatch();
                switch (stage)
                {
                    case 0:   // built, its Start run: the relief
                        if (Time.timeAsDouble - placedAt < Settle) return;
                        if (section == null || section.Kind != PawnRushSection.SlotKind.Obstacle) { Log("      (not an obstacle section)"); Next(); return; }
                        Log("      " + SectionRelief.Apply(section));
                        flights = section.GetComponent<CourseEagleFlights>();
                        if (flights == null) { Check("E1 " + section.Id + " eagles", false, "no CourseEagleFlights after the relief"); Next(); return; }
                        stage = 1;
                        return;
                    case 1:   // the ways planned
                        if (!flights.Ready) return;
                        DrainSlow();
                        Ways();
                        BuildSeen();
                        BreachBegin();
                        stage = 2;
                        return;
                    case 2:   // the rider put down just inside the entry: its eagle comes for it
                        if (route >= flights.Routes.Count) { Next(); return; }
                        {
                            var entry = section.EntryWorld;
                            Vector3 ahead = entry.rotation * Vector3.forward;
                            ahead.y = 0f;
                            ahead = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : Vector3.forward;
                            Vector3 spot = entry.position + ahead * 2.5f, floor = spot;
                            float best = float.MaxValue;
                            foreach (var hit in Physics.RaycastAll(spot + Vector3.up * 2f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
                                if (hit.collider.attachedRigidbody == null && hit.distance < best) { best = hit.distance; floor = hit.point; }
                            Vector3 board = floor + Vector3.up * .15f;
                            float boardYaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
                            var pawn = SessionState.GetBool(StandInKey, false) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath);
                            int team = flights.Routes[route].Team == Teams.None ? Teams.White : flights.Routes[route].Team;
                            if (pawn != null)
                            {
                                riderGo = Object.Instantiate(pawn, board, Quaternion.Euler(0f, boardYaw, 0f));
                                riderGo.name = "R1131 player pawn rider";
                                var driver = riderGo.GetComponentInChildren<ICharacterDriver>();
                                if (driver is ITeamAssignable member) member.AssignTeam(team);
                                rider = riderGo.GetComponentInChildren<ICarriable>();
                                riderHips = driver?.FollowTarget != null ? driver.FollowTarget.GetComponent<Rigidbody>() : null;
                                if (rider == null) throw new InvalidOperationException("the pawn prefab has no ICarriable");
                                foreach (var body in riderGo.GetComponentsInChildren<Rigidbody>(true)) body.gameObject.AddComponent<Ear>();
                            }
                            else
                            {
                                if (!SessionState.GetBool(StandInKey, false)) Log("      (no pawn prefab at " + PawnPath + ": the 1 m stand-in rides)");
                                riderGo = new GameObject("R1131 stand-in rider");
                                riderGo.transform.position = board + Vector3.up * .5f;
                                var c = riderGo.AddComponent<CapsuleCollider>();
                                c.radius = .3f; c.height = 1f;
                                var b = riderGo.AddComponent<Rigidbody>();
                                b.mass = 60f; b.freezeRotation = true;
                                b.interpolation = RigidbodyInterpolation.Interpolate;
                                var stand = riderGo.AddComponent<StandIn>();
                                stand.body = b;
                                riderGo.AddComponent<Ear>();
                                // The stand-in has no ragdoll to register its team: the eagles find pawns by it.
                                TeamBodies.Set(stand, team, new Collider[] { c });
                                rider = stand;
                                riderHips = b;
                            }
                            riderHits = 0; riderBumped.Clear();
                            riderAt = ObstacleClock.Now;
                            arrivedAt = -1;
                            Log($"      the rider put down at {Vs(board)} ({Teams.Name(team)})");
                        }
                        worstOff = 0f; farSteps = 0; steps = 0; offFar = 0f; drone = 0;
                        farTime = 0; lastClock = ObstacleClock.Now;
                        lastRiderAt = null; respawned = null;
                        slowest = float.MaxValue; slowedFor = 0f;
                        losses = 0; lossNotes.Clear(); refetchFailed = false;
                        lookedBack.Clear();
                        ResetSeen();
                        track = 0;
                        if (route == 0 && Array.Exists(Filmed, f => section.Id.Contains(f))) BeginFilm();
                        stage = 6;
                        return;
                    case 6:   // its eagle fetching it: over it, it takes a leg a second later
                        {
                            Measure(0, -1f, 0f);
                            double waited = ObstacleClock.Now - riderAt;
                            if (filming && flights.HasEagle(rider))
                            {
                                var e = flights.EagleAt(rider, out float fyaw, out _);
                                Film(e, fyaw);
                            }
                            if (arrivedAt < 0 && flights.Arrived(rider))
                            {
                                arrivedAt = ObstacleClock.Now;
                                Check("F1 " + section.Id + (flights.Routes.Count > 1 ? " way " + route : "") + " its eagle came for it", waited <= 20.0,
                                      $"over it {F(waited)} s after it was put down ({F(flights.FetchedIn(rider))} s after the eagle appeared), the eagle at {Vs(flights.EagleAt(rider, out _, out _))}");
                            }
                            bool late = waited > 30.0;
                            if (arrivedAt >= 0 && ObstacleClock.Now - arrivedAt < 1.0) return;
                            if (arrivedAt < 0 && !late) return;
                            if (arrivedAt < 0)
                                Check("F1 " + section.Id + (flights.Routes.Count > 1 ? " way " + route : "") + " its eagle came for it", false,
                                      flights.HasEagle(rider) ? $"not over it after 30 s; the eagle at {Vs(flights.EagleAt(rider, out _, out _))}, the rider at {Vs(RiderAt)}" : "no eagle for it after 30 s");
                            if (!flights.Board(rider, true))
                            {
                                if (filming) EndFilm();
                                Object.Destroy(riderGo);
                                riderGo = null; rider = null; riderHips = null;
                                route++;
                                stage = route < flights.Routes.Count ? 4 : 5;
                                return;
                            }
                            boardAt = ObstacleClock.Now;
                            lastClock = ObstacleClock.Now;
                            stage = 3;
                            return;
                        }
                    case 3:   // carried: how far off the leg, how slow, drone pictures
                        {
                            float tau = flights.RideTime(rider);
                            float total = flights.RideSeconds(rider);
                            var at = flights.EagleAt(rider, out float yaw, out float speed);
                            float dt = (float)(ObstacleClock.Now - lastClock);
                            if (rider != null && flights.IsCarrying(rider)) Measure(1, tau, total);
                            if (track < Tracks.Length && total > 0f && tau > total * Tracks[track]) { TrackShot(at, yaw, track); track++; }
                            if (rider != null)
                            {
                                Vector3 now = RiderAt;
                                // A jump of the rider no body makes in one update: put back (a respawn, the start or a checkpoint).
                                if (lastRiderAt.HasValue && (now - lastRiderAt.Value).magnitude > 4f + 40f * dt && respawned == null)
                                    respawned = $"{Vs(lastRiderAt.Value)} -> {Vs(now)} at {F(tau)} s";
                                lastRiderAt = now;
                                if (flights.IsCarrying(rider))
                                {
                                    steps++;
                                    Vector3 want = at - Vector3.up * 1.34f;
                                    float off = Vector3.Distance(new Vector3(now.x, 0f, now.z), new Vector3(want.x, 0f, want.z));
                                    if (off > worstOff) { worstOff = off; worstAt = now; }
                                    if (off > 1.2f) { farSteps++; farTime += dt; }
                                    if (tau > 2f && tau < total - 3f && speed < slowest) { slowest = speed; slowAt = at; slowYaw = yaw; slowTau = tau; }
                                    if (flights.RideRate(rider) < .9f) slowedFor += dt;
                                }
                            }
                            lastClock = ObstacleClock.Now;
                            if (filming) Film(at, yaw);
                            if (drone < Drones && tau > total * (drone + .5f) / (Drones + 1))
                            {
                                DroneShot(at, yaw, drone);
                                drone++;
                            }
                            // Just past each place it breaks through: a picture back at it (is what was broken gone?).
                            var smashes = flights.Routes[route].Smashes;
                            for (int i = 0; i < smashes.Count; i++)
                            {
                                if (lookedBack.Contains(i)) continue;
                                Vector3 past = flights.Routes[route].At(smashes[i].s1 + 3f, out _);
                                if (Vector3.Distance(at, past) > 2.5f) continue;
                                lookedBack.Add(i);
                                BackShot(smashes[i], past, i);
                            }
                            // Pulled off on the way: noted, and its eagle is waited for (stage 7) to take it on again.
                            bool over = ObstacleClock.Now - boardAt > total * 3f + 40f;
                            if (rider != null && !flights.IsCarrying(rider) && !over && !refetchFailed)
                            {
                                float away = Vector3.Distance(RiderAt, section.ExitWorld.position);
                                if (!(tau >= total - .5f && away < 8f))
                                {
                                    losses++;
                                    string note = $"lost {losses} at {F(tau)} s of {F(total)} s (carry clock; {F(ObstacleClock.Now - boardAt)} s in all), at {Vs(RiderAt)}, " +
                                                  $"{F(away)} m from the exit; bumped (last): " + (riderBumped.Count == 0 ? "nothing" : string.Join(" | ", riderBumped));
                                    lossNotes.Add(note);
                                    Log("      " + note);
                                    riderBumped.Clear();
                                    arrivedAt = -1; lostAt = ObstacleClock.Now;
                                    stage = 7;
                                    return;
                                }
                            }
                            // The rider is judged when it is let go at the end (or long after the carry should have ended).
                            if (rider != null && (!flights.IsCarrying(rider) || over))
                            {
                                var exit = section.ExitWorld.position;
                                float left = Vector3.Distance(RiderAt, exit);
                                bool there = tau >= total - .5f && left < 8f;
                                string tag = section.Id + (flights.Routes.Count > 1 ? " way " + route : "");
                                Check("C1 " + tag + " carried to the exit", there,
                                      $"let go at {F(tau)} s of {F(total)} s (carry clock; {F(ObstacleClock.Now - boardAt)} s in all, at most {F(total * 3f + 40f)}), {F(left)} m from the exit, at {Vs(RiderAt)}" +
                                      $", lost {losses} times" + (refetchFailed ? " (not taken on again)" : "") + (flights.Lost > 0 ? $", the section's eagles counted {flights.Lost} pulled off" : ""));
                                foreach (var note in lossNotes) Log("        " + note);
                                bool kept = farTime < 1.0;
                                Check("C2 " + tag + " kept on the leg", kept,
                                      $"worst {F(worstOff)} m off at {Vs(worstAt)}, {F(farTime)} s over 1.2 m ({farSteps} of {steps} editor updates), {riderHits} bumps (not its eagle's legs)");
                                Check("C3 " + tag + " not put back (respawn)", respawned == null, respawned ?? "none");
                                bool flowing = slowest >= 2f || slowest == float.MaxValue;
                                Check("P1 " + tag + " flown without a stop", flowing,
                                      $"slowest mid-carry {(slowest == float.MaxValue ? "-" : F(slowest))} m/s" +
                                      (slowest == float.MaxValue ? "" : $" at {Vs(slowAt)} (in the section {Vs(section.transform.InverseTransformPoint(slowAt))}), {F(slowTau)} s into the carry") +
                                      $", slowed for the rider {F(slowedFor)} s");
                                if (!flowing) SlowShots(tag);
                                if (!there || !kept || respawned != null || riderHits > 0)
                                {
                                    Log("        bumped (last): " + (riderBumped.Count == 0 ? "nothing" : string.Join(" | ", riderBumped)));
                                    Log("        around where it was let go: " + Around(RiderAt));
                                    Log("        around the worst point: " + Around(worstAt));
                                }
                                if (riderGo != null && riderGo.TryGetComponent(out StandIn stand)) TeamBodies.Remove(stand);
                                Object.Destroy(riderGo);
                                riderGo = null; rider = null; riderHips = null;
                            }
                            if (rider == null && (drone >= Drones || over || tau >= total))
                            {
                                if (filming) EndFilm();
                                leaveFrom = ObstacleClock.Now;
                                stage = 8;
                            }
                            return;
                        }
                    case 8:   // let go: its eagle flies off (V1 while it leaves), then the seen-through report
                        {
                            bool flying = placed.GetComponentsInChildren<CourseEagleBird>().Length > 0;   // (the hidden ones are inactive)
                            if (flying && ObstacleClock.Now - leaveFrom < 15.0) { Measure(2, -1f, 0f); return; }
                            ReportSeen(section.Id + (flights.Routes.Count > 1 ? " way " + route : ""));
                            route++;
                            stage = route < flights.Routes.Count ? 4 : 5;
                            return;
                        }
                    case 7:   // pulled off: its eagle comes back over it, it takes the leg again a second later
                        {
                            float total = flights.RideSeconds(rider);
                            bool over = ObstacleClock.Now - boardAt > total * 3f + 40f;
                            if (filming && flights.HasEagle(rider))
                            {
                                var e = flights.EagleAt(rider, out float fyaw, out _);
                                Film(e, fyaw);
                            }
                            if (riderGo != null)
                            {
                                Vector3 now = RiderAt;
                                float dt = (float)(ObstacleClock.Now - lastClock);
                                if (lastRiderAt.HasValue && (now - lastRiderAt.Value).magnitude > 4f + 40f * dt && respawned == null)
                                    respawned = $"{Vs(lastRiderAt.Value)} -> {Vs(now)} while waiting to be taken on again";
                                lastRiderAt = now;
                            }
                            lastClock = ObstacleClock.Now;
                            if (over) { refetchFailed = true; stage = 3; return; }   // judged there: not carried, over time
                            Measure(0, -1f, 0f);
                            if (arrivedAt < 0 && flights.Arrived(rider))
                            {
                                arrivedAt = ObstacleClock.Now;
                                Log($"      taken on again: its eagle over it {F(arrivedAt - lostAt)} s after it was lost");
                            }
                            if (arrivedAt < 0 || ObstacleClock.Now - arrivedAt < 1.0) return;
                            if (!flights.Board(rider, true)) { refetchFailed = true; Log("      Board refused after the eagle came back"); }
                            lastClock = ObstacleClock.Now;
                            stage = 3;
                            return;
                        }
                    case 4:   // the next way
                        stage = 2;
                        return;
                    case 5:   // (PC check 14) F2: the eagle fetching a pawn from awkward places
                        FetchSpots();
                        stage = fetchSpots.Count > 0 ? 9 : 10;
                        return;
                    case 9:
                        if (FetchTrial()) stage = 10;
                        return;
                    default:
                        Next();
                        return;
                }
            }
            catch (Exception e)
            {
                Log("FAIL  E0 run: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                failures.Add("E0");
                Next();
            }
        }

        // ---- V1 / V2 (12-24, the user: "콜라이더가 들어가있지 않은 벽들도 많은데, 독수리가 그런 벽들을 뚫고 가는 경우가 많아"):
        // what the eagle and the pawn under it go through of what the section draws. Hidden copies of every drawn mesh of
        // the section (MeshRenderers, LOD0 where there are levels, readable or not; skinned ones baked in their pose of the
        // moment) as MeshColliders in a physics scene of the check's own (nothing of the game meets them, the eagles' own
        // queries never see them); not effects (fire, smoke, water, light, people - by the words of a name, as the eagles'
        // CourseEagleWalls) nor what is drawn see-through but not glass. Moved with what they copy (a moving obstacle), off
        // while it is off (a wall the eagle broke). Each update of the fetch, the carry and the flight off:
        //   V1 the eagle's body (a 0.5 m ball at its root) and its wing tips (0.12 m) touching a copy - seconds of the clock;
        //   V2 a body of the carried pawn (its collider's box, 80 %) in a copy - seconds, the carry's first and last second
        //      left out (it is taken from the floor, put down on it).
        // Also the wing span (tip to tip) in the carry and how far the pawn's bodies swing from the eagle's line (the line
        // lowered by the hang, 1.34 m): what the planner's Girth (1.4 m) has to hold.
        const float BodyBall = .5f, TipBall = .12f, BoxShare = .8f, Hang = 1.34f;
        const double V1Limit = .3;
        static readonly string[] PhaseNames = { "데리러 옴", "운반", "떠남" };
        static readonly HashSet<string> SeenSkip = new HashSet<string>
        {
            "fx", "vfx", "fire", "fires", "ember", "embers", "flame", "flames", "smoke", "steam", "spark", "sparks", "sparkle",
            "water", "splash", "splashes", "light", "lights", "glow", "glows", "halo", "shaft", "shafts", "ray", "rays", "godray",
            "godrays", "fog", "mist", "haze", "dust", "cloud", "clouds", "sky", "skybox", "volume", "caustic", "caustics",
            "particle", "particles", "strand", "strands", "trail", "trails", "decal", "decals", "shadow", "shadows", "guide",
            "person", "people", "cook", "cooks", "worker", "workers", "rigged", "guest", "guests", "waiter", "waiters",
        };
        static readonly HashSet<string> SeenGlass = new HashSet<string> { "glass", "window", "windows", "pane", "panes", "skylight", "skylights", "lens", "dome", "globe", "crystal" };
        static readonly char[] NameSplit = { ' ', '_', '-', '/', '(', ')', '.', '\'', ',' };

        sealed class Copy { public Renderer r; public Transform src; public GameObject go; public string name; public MeshFilter mf; public MeshCollider mc; }
        static Scene seenScene;
        static PhysicsScene seen;
        static readonly List<Copy> copies = new List<Copy>();
        static readonly Dictionary<Collider, Copy> copyOf = new Dictionary<Collider, Copy>();
        static bool buildingSeen;
        static int seenComplaints, seenUnreadable, seenLeftOut;
        static double seenSeconds;
        static readonly double[] v1 = new double[3];
        static double v2, seenClock = -1;
        static readonly Dictionary<string, (double t, Vector3 at, int phase)> v1By = new Dictionary<string, (double, Vector3, int)>();
        static readonly Dictionary<string, (double t, Vector3 at, int phase)> v2By = new Dictionary<string, (double, Vector3, int)>();
        static float spanMax, spanSum, lineOff, hipsAside;
        static int spanN;
        static Vector3 lineOffAt;
        static readonly Collider[] seenFound = new Collider[32];
        static FieldInfo rigField, rootField, tuckField;
        static float tuckMax, tuckSpanMin = float.MaxValue;
        static double tuckSeconds;
        static int tuckCount, foldShots;
        static bool tucked;
        static readonly List<string> tuckWhere = new List<string>();
        // Tracking pictures in the carry: from behind and above, looking down ahead (is the walking course seen below?).
        static readonly float[] Tracks = { .25f, .5f, .75f };
        static int track;
        static double leaveFrom;

        static bool Words(string name, HashSet<string> set)
        {
            foreach (var w in name.ToLowerInvariant().Split(NameSplit, StringSplitOptions.RemoveEmptyEntries)) if (set.Contains(w)) return true;
            return false;
        }

        static void BuildSeen()
        {
            DropSeen();
            var t0 = DateTime.Now;
            seenScene = SceneManager.CreateScene("R1131 check - drawn models " + next, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            seen = seenScene.GetPhysicsScene();
            seenUnreadable = 0; seenLeftOut = 0; seenComplaints = 0;
            var lod1 = new HashSet<Renderer>();
            foreach (var g in placed.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null) lod1.Add(r);
            }
            int clearOut = 0;
            var clearNames = new List<string>(); var wordNames = new List<string>();
            buildingSeen = true;
            try
            {
                foreach (var r in placed.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    if (lod1.Contains(r) || r.GetComponent<TextMesh>() != null || r.GetComponentInParent<CourseEagleBird>(true) != null) continue;
                    if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                    bool skip = false, glass = false;
                    for (var t = r.transform; t != null && t != placed.transform.parent; t = t.parent)
                    {
                        if (Words(t.name, SeenSkip)) { skip = true; if (wordNames.Count < 6 && !wordNames.Contains(t.name)) wordNames.Add(t.name); break; }
                        if (Words(t.name, SeenGlass)) glass = true;
                    }
                    if (!skip && !glass)
                        foreach (var m in r.sharedMaterials)
                            if (!skip && m != null && (m.renderQueue >= 2600 || Words(m.name, SeenGlass))) { if (Words(m.name, SeenGlass)) glass = true; else { skip = true; clearOut++; if (clearNames.Count < 6 && !clearNames.Contains(m.name)) clearNames.Add(m.name); } }
                    if (skip) { seenLeftOut++; continue; }
                    Mesh mesh;
                    var go = new GameObject("copy");
                    SceneManager.MoveGameObjectToScene(go, seenScene);
                    if (r is SkinnedMeshRenderer sk)
                    {
                        if (sk.sharedMesh == null) { Object.Destroy(go); continue; }
                        mesh = new Mesh();
                        sk.BakeMesh(mesh, false);
                        go.transform.SetPositionAndRotation(sk.transform.position, sk.transform.rotation);
                    }
                    else
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null) { Object.Destroy(go); continue; }
                        mesh = mf.sharedMesh;
                        go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                        go.transform.localScale = r.transform.lossyScale;
                    }
                    if (!mesh.isReadable) seenUnreadable++;
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    var copy = new Copy { r = r, src = r.transform, go = go, name = PathUnder(r.transform), mf = r is SkinnedMeshRenderer ? null : r.GetComponent<MeshFilter>(), mc = mc };
                    r.transform.hasChanged = false;
                    go.SetActive(r.enabled && r.gameObject.activeInHierarchy);
                    copies.Add(copy);
                    copyOf[mc] = copy;
                }
            }
            finally { buildingSeen = false; }
            seenSeconds = (DateTime.Now - t0).TotalSeconds;
            Log($"      the check's copies of the drawn models (V1, V2): {copies.Count} (unreadable among them {seenUnreadable}, left out as effects {seenLeftOut - clearOut} e.g. {string.Join(", ", wordNames)}; as see-through {clearOut} e.g. {string.Join(", ", clearNames)}; complaints {seenComplaints}), {F(seenSeconds)} s");
        }

        static string PathUnder(Transform t)
        {
            var names = new List<string>();
            for (; t != null && t != placed.transform && names.Count < 4; t = t.parent) names.Insert(0, t.name);
            return string.Join("/", names);
        }

        static void DropSeen()
        {
            foreach (var c in copies) if (c.go != null) Object.Destroy(c.go);
            copies.Clear(); copyOf.Clear();
            if (seenScene.IsValid() && seenScene.isLoaded) SceneManager.UnloadSceneAsync(seenScene);
            seenScene = default;
        }

        static void ResetSeen()
        {
            for (int i = 0; i < 3; i++) v1[i] = 0;
            v2 = 0; seenClock = -1;
            v1By.Clear(); v2By.Clear();
            touchedOnce.Clear(); touchNotes.Clear();
            tuckMax = 0f; tuckSpanMin = float.MaxValue; tuckSeconds = 0; tuckCount = foldShots = 0; tucked = false; tuckWhere.Clear();
            spanMax = spanSum = lineOff = hipsAside = 0f; spanN = 0;
        }

        static void Note(Dictionary<string, (double t, Vector3 at, int phase)> by, string name, double dt, Vector3 at, int phase)
        {
            by[name] = by.TryGetValue(name, out var o) ? (o.t + dt, o.at, o.phase) : (dt, at, phase);
        }

        // One update: phase 0 fetch, 1 carry, 2 off; tau and total: the carry's clock (V2 leaves out its first and last second).
        static void Measure(int phase, float tau, float total)
        {
            double now = ObstacleClock.Now;
            double dt = seenClock < 0 ? 0 : now - seenClock;
            seenClock = now;
            if (copies.Count == 0 || placed == null) return;
            foreach (var c in copies)
            {
                if (c.r == null) { if (c.go.activeSelf) c.go.SetActive(false); continue; }
                bool on = c.r.enabled && c.r.gameObject.activeInHierarchy;
                if (c.go.activeSelf != on) c.go.SetActive(on);
                // (PC check 17) a mesh the eagle broke through (CourseEagleBreach gives it a new mesh with a hole): the copy too
                if (on && c.mf != null && c.mf.sharedMesh != null && c.mc.sharedMesh != c.mf.sharedMesh) c.mc.sharedMesh = c.mf.sharedMesh;
                if (on && c.src.hasChanged)
                {
                    c.go.transform.SetPositionAndRotation(c.src.position, c.src.rotation);
                    if (!(c.r is SkinnedMeshRenderer)) c.go.transform.localScale = c.src.lossyScale;
                    c.src.hasChanged = false;
                }
            }
            Physics.SyncTransforms();
            if (rigField == null)
            {
                rigField = typeof(CourseEagleBird).GetField("rig", BindingFlags.NonPublic | BindingFlags.Instance);
                rootField = typeof(EagleBody).GetField("root", BindingFlags.NonPublic | BindingFlags.Instance);
            }
            foreach (var bird in placed.GetComponentsInChildren<CourseEagleBird>())
            {
                var rig = rigField?.GetValue(bird) as EagleBody;
                if (rig == null || !rig.Whole) continue;
                var root = rootField?.GetValue(rig) as Transform;
                Vector3 body = root != null ? root.position : bird.transform.position;
                Vector3 tipL = rig.WingTip(true), tipR = rig.WingTip(false);
                bool touched = false;
                foreach (var (at, size, part) in new[] { (body, BodyBall, "몸"), (tipL, TipBall, "왼날개 끝"), (tipR, TipBall, "오른날개 끝") })
                {
                    int n = seen.OverlapSphere(at, size, seenFound, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                        if (copyOf.TryGetValue(seenFound[i], out var c)) { touched = true; Note(v1By, c.name, dt, at, phase); Touch(part, c.name, phase, body, at); }
                }
                if (touched) v1[phase] += dt;
                if (phase == 1)
                {
                    float span = Vector3.Distance(tipL, tipR);
                    spanMax = Mathf.Max(spanMax, span); spanSum += span; spanN++;
                }
                // (PC check 14) the wings drawn in near walls: how far, how often, how narrow tip to tip
                if (tuckField == null) tuckField = typeof(CourseEagleBird).GetField("tuckNow", BindingFlags.NonPublic | BindingFlags.Instance);
                if (tuckField != null)
                {
                    float tuck = (float)tuckField.GetValue(bird), span = Vector3.Distance(tipL, tipR);
                    tuckMax = Mathf.Max(tuckMax, tuck);
                    if (tuck > .5f) { tuckSeconds += dt; tuckSpanMin = Mathf.Min(tuckSpanMin, span); }
                    if (!tucked && tuck > .5f)
                    {
                        tucked = true; tuckCount++;
                        tuckWhere.Add($"{PhaseNames[phase]} {Vs(section.transform.InverseTransformPoint(body))}");
                        if (foldShots < 2) { foldShots++; FoldShot(body, bird.transform.forward, foldShots); }
                    }
                    else if (tucked && tuck < .25f) tucked = false;
                }
            }
            if (phase != 1 || riderGo == null) return;
            var line = flights.RidePoints(rider);
            Vector3 eagle = flights.EagleAt(rider, out _, out _);
            bool inside = false;
            bool counted = tau > 1f && tau < total - 1f;
            foreach (var col in riderGo.GetComponentsInChildren<Collider>())
            {
                if (col.isTrigger) continue;
                var b = col.bounds;
                if (counted)
                {
                    int n = seen.OverlapBox(b.center, b.extents * BoxShare, seenFound, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                        if (copyOf.TryGetValue(seenFound[i], out var c)) { inside = true; Note(v2By, c.name, dt, b.center, phase); Touch("폰 " + col.name, c.name, phase, eagle, b.center); }
                }
                if (!counted) continue;   // (taken from the floor, put down on it: not swinging)
                float aside = new Vector2(b.center.x - eagle.x, b.center.z - eagle.z).magnitude;
                hipsAside = Mathf.Max(hipsAside, aside);
                if (line != null && line.Count > 1)
                {
                    float best = float.MaxValue;
                    for (int i = 1; i < line.Count; i++)
                    {
                        Vector3 a = line[i - 1] - Vector3.up * Hang, d = line[i] - line[i - 1];
                        float k = d.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(b.center - a, d) / d.sqrMagnitude) : 0f;
                        best = Mathf.Min(best, (a + d * k - b.center).sqrMagnitude);
                    }
                    best = Mathf.Sqrt(best);
                    if (best > lineOff) { lineOff = best; lineOffAt = b.center; }
                }
            }
            if (inside) v2 += dt;
        }

        // Each model first touched by a part (once a trip): the moment, where the eagle was and how far off its planned way
        // (the route's points), and how near the drop at the exit.
        static readonly HashSet<string> touchedOnce = new HashSet<string>();
        static readonly List<string> touchNotes = new List<string>();
        static void Touch(string part, string model, int phase, Vector3 eagle, Vector3 at)
        {
            if (!touchedOnce.Add(part + "|" + model) || touchNotes.Count >= 40) return;
            var way = flights.Routes[Mathf.Min(route, flights.Routes.Count - 1)];
            float off = float.MaxValue;
            for (int i = 1; i < way.Points.Count; i++)
            {
                Vector3 a = way.Points[i - 1], d = way.Points[i] - a;
                float k = d.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(eagle - a, d) / d.sqrMagnitude) : 0f;
                off = Mathf.Min(off, (a + d * k - eagle).magnitude);
            }
            string drop = "";
            foreach (var stop in way.Stops) if (stop.drop) drop = $", {F(Vector3.Distance(eagle, stop.hover))} m from the drop";
            touchNotes.Add($"t{F(ObstacleClock.Now)} {PhaseNames[phase]} · {part} · {model} · the eagle at {Vs(section.transform.InverseTransformPoint(eagle))}, {(off == float.MaxValue ? "-" : F(off))} m off its planned way{drop}");
        }

        // The exit's opening round the drop (the copies of what is drawn): from the drop point, rays across the way's heading
        // there and up and down.
        static string Opening()
        {
            var way = flights.Routes[Mathf.Min(route, flights.Routes.Count - 1)];
            foreach (var stop in way.Stops)
            {
                if (!stop.drop) continue;
                way.At(Mathf.Max(0f, stop.s - 2f), out Vector3 dir);
                dir.y = 0f;
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
                Vector3 across = Vector3.Cross(Vector3.up, dir), p = stop.hover;
                float Ray(Vector3 d) => seen.Raycast(p, d, out RaycastHit h, 30f, ~0, QueryTriggerInteraction.Ignore) && copyOf.ContainsKey(h.collider) ? h.distance : 30f;
                string Hit(Vector3 d) => seen.Raycast(p, d, out RaycastHit h, 30f, ~0, QueryTriggerInteraction.Ignore) && copyOf.TryGetValue(h.collider, out var c) ? c.name : "-";
                float l = Ray(-across), r = Ray(across), u = Ray(Vector3.up), dn = Ray(Vector3.down);
                return $"the drop at {Vs(section.transform.InverseTransformPoint(p))} (heading {Vs(dir)}): drawn models {F(l)} m left ({Hit(-across)}), {F(r)} m right ({Hit(across)}) - {F(l + r)} m wide; " +
                       $"{F(u)} m up ({Hit(Vector3.up)}), {F(dn)} m down ({Hit(Vector3.down)}) - {F(u + dn)} m high (30 = nothing within 30 m)";
            }
            return "no drop";
        }

        static void ReportSeen(string tag)
        {
            double all = v1[0] + v1[1] + v1[2];
            Check("V1 " + tag + " the eagle clear of drawn models", all <= V1Limit,
                  $"{F(all)} s touching (fetch {F(v1[0])} s, carry {F(v1[1])} s, off {F(v1[2])} s; body {BodyBall} m ball, wing tips {TipBall} m)");
            Top(v1By);
            Check("V2 " + tag + " the pawn not in drawn models", v2 <= 0.0, $"{F(v2)} s in the carry (its first and last second left out)");
            Top(v2By);
            if (touchNotes.Count > 0)
            {
                Log("      first touches (each part and model once):");
                foreach (var n in touchNotes) Log("        " + n);
            }
            Log("      " + Opening());
            Log($"      wings drawn in (over half): {tuckCount} times, {F((float)tuckSeconds)} s, most {F(tuckMax)}, tip to tip then at least {(tuckSpanMin == float.MaxValue ? "-" : F(tuckSpanMin))} m" +
                (tuckWhere.Count > 0 ? "; where: " + string.Join(", ", tuckWhere.GetRange(0, Math.Min(8, tuckWhere.Count))) : ""));
            Log($"      wing span in the carry: most {F(spanMax)} m, mean {(spanN > 0 ? F(spanSum / spanN) : "-")} m; the pawn's bodies at most {F(lineOff)} m from the eagle's line " +
                $"(lowered {Hang} m) at {Vs(lineOffAt)}, at most {F(hipsAside)} m aside of the eagle (the carry's first and last second left out)");
        }

        static void Top(Dictionary<string, (double t, Vector3 at, int phase)> by)
        {
            var list = new List<KeyValuePair<string, (double t, Vector3 at, int phase)>>(by);
            list.Sort((a, b) => b.Value.t.CompareTo(a.Value.t));
            for (int i = 0; i < list.Count && i < 10; i++)
                Log($"        {F(list[i].Value.t)} s  {list[i].Key}  at {Vs(list[i].Value.at)} (section {Vs(section.transform.InverseTransformPoint(list[i].Value.at))}), first in {PhaseNames[list[i].Value.phase]}");
        }

        // From behind and above the eagle, looking down ahead of it (the way drawn thin red).
        static void TrackShot(Vector3 eagle, float yaw, int n)
        {
            var line = Line((rider != null ? flights.RidePoints(rider) : null) ?? flights.WayPoints(route), new Color(1f, .15f, .1f), .12f);
            Vector3 back = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            camera.orthographic = false;
            camera.fieldOfView = 66f;
            camera.nearClipPlane = .2f;
            camera.farClipPlane = 600f;
            Vector3 put = Clear(eagle + Vector3.up * .5f, eagle + back * 7f + Vector3.up * 5f, .8f);
            camera.transform.position = put;
            camera.transform.rotation = Quaternion.LookRotation(eagle - back * 7f - Vector3.up * 4f - put, Vector3.up);
            Shot(section.Id + (flights.Routes.Count > 1 ? "_way" + route : "") + "_track" + (n + 1), 1600, 900);
            Object.Destroy(line);
        }

        // ---- F2 (PC check 14; the team's play 12-24: "언제는 독수리가 잡히고 언제는 안잡힘", the user: the eagle should come to a
        // pawn without a bug, finding its way): after the section's carries, a pawn put down in awkward places off the walking
        // course - under an arch or eave beside it, on a floor well below it, in a narrow passage, on a balcony under a high
        // way - and its eagle called: how long until it is over the pawn, whether it gets there at all, what it brushes on
        // the way (V1 while fetching), and whether the pawn holding the grab button really takes a leg, standing and walking.
        struct FetchSpot { public string kind; public Vector3 floor; public float below, over, narrow; }
        static readonly List<FetchSpot> fetchSpots = new List<FetchSpot>();
        static int fetchSpot, fetchTry, fetchPhase, fetchGrabs, fetchTries;
        static double fetchAt, fetchArrived, fetchHoldAt, fetchLastReal, fetchFrameMax, fetchV1Before;
        static readonly List<double> fetchFrames = new List<double>();
        static Component fetchPawn;
        static Type pawnInputType;
        static MethodInfo setInput;

        static void FetchSpots()
        {
            fetchSpots.Clear(); fetchSpot = fetchTry = fetchPhase = fetchGrabs = fetchTries = 0;
            var path = section.GetComponentInChildren<ProgressPath>(true);
            if (path == null || flights.Routes.Count == 0) { Log("      F2: no walking course"); return; }
            var walk = path.World(0);
            var inSection = typeof(CourseEagleFlights).GetMethod("InSection", BindingFlags.NonPublic | BindingFlags.Instance);
            var all = new List<FetchSpot>();
            float total = ProgressPath.Length(walk);
            for (float s = 8f; s < total - 8f; s += 5f)
            {
                Vector3 p = PathAt(walk, s), dir = PathAt(walk, s + 1f) - PathAt(walk, s - 1f);
                dir.y = 0f;
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                foreach (float lat in new[] { -12f, -9f, -6f, -4f, -2.5f, 2.5f, 4f, 6f, 9f, 12f })
                {
                    Vector3 top = p + side * lat + Vector3.up * 3f;
                    foreach (var hit in Physics.RaycastAll(top, Vector3.down, 35f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.normal.y < .8f || hit.collider.attachedRigidbody != null || hit.collider.GetComponentInParent<Obstacle>() != null) continue;
                        Vector3 floor = hit.point;
                        // standing room for a pawn, and nothing killing it there
                        if (Physics.CheckCapsule(floor + Vector3.up * .5f, floor + Vector3.up * 1.6f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        bool kill = false;
                        foreach (var c in Physics.OverlapSphere(floor + Vector3.up * 1f, 1f, ~0, QueryTriggerInteraction.Collide))
                            if (c.isTrigger && c.GetComponentInParent<KillVolume>() != null) kill = true;
                        if (kill) continue;
                        var args = new object[] { floor + Vector3.up * .9f, 0, 0f };
                        if (inSection != null && !(bool)inSection.Invoke(flights, args)) continue;
                        float over = Physics.Raycast(floor + Vector3.up * .3f, Vector3.up, out RaycastHit up, 40f, ~0, QueryTriggerInteraction.Ignore) ? up.distance + .3f : 99f;
                        float narrow = 99f;
                        for (int a = 0; a < 4; a++)
                        {
                            Vector3 d = Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward, at = floor + Vector3.up * 1.5f;
                            float l = Physics.Raycast(at, d, out RaycastHit hl, 10f, ~0, QueryTriggerInteraction.Ignore) ? hl.distance : 10f;
                            float r = Physics.Raycast(at, -d, out RaycastHit hr, 10f, ~0, QueryTriggerInteraction.Ignore) ? hr.distance : 10f;
                            narrow = Mathf.Min(narrow, l + r);
                        }
                        all.Add(new FetchSpot { floor = floor, below = p.y - floor.y, over = over, narrow = narrow });
                    }
                }
            }
            void Pick(string kind, Func<FetchSpot, bool> ok, Func<FetchSpot, float> score)
            {
                FetchSpot best = default; float bestScore = float.MaxValue; bool any = false;
                foreach (var c in all)
                {
                    if (!ok(c)) continue;
                    bool near = false;
                    foreach (var o in fetchSpots) if ((o.floor - c.floor).sqrMagnitude < 100f) near = true;
                    if (near) continue;
                    float sc = score(c);
                    if (sc < bestScore) { bestScore = sc; best = c; any = true; }
                }
                if (any) { best.kind = kind; fetchSpots.Add(best); }
            }
            if (section.Id.Contains("GrandBanquetHall"))
            {
                // (PC check 16) the user's picture: a pawn on the hall's floor by the entrance arch, its eagle (F6) far off under the ceiling
                var entry = section.EntryWorld;
                Vector3 fwd = entry.rotation * Vector3.forward; fwd.y = 0f; fwd.Normalize();
                foreach (float ahead in new[] { 6f, 8f, 10f, 12f, 4f })
                {
                    Vector3 q = entry.position + fwd * ahead + Vector3.up * 3f;
                    if (!Physics.Raycast(q, Vector3.down, out RaycastHit eh, 10f, ~0, QueryTriggerInteraction.Ignore) || eh.normal.y < .8f) continue;
                    if (Physics.CheckCapsule(eh.point + Vector3.up * .5f, eh.point + Vector3.up * 1.6f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    float eOver = Physics.Raycast(eh.point + Vector3.up * .3f, Vector3.up, out RaycastHit eu, 60f, ~0, QueryTriggerInteraction.Ignore) ? eu.distance + .3f : 99f;
                    fetchSpots.Add(new FetchSpot { kind = EntryKind, floor = eh.point, below = 0f, over = eOver, narrow = 99f });
                    break;
                }
            }
            if (section.Id.Contains("PortraitGallery"))
            {
                // (PC check 17) the user's picture (seed 915514): the servants' stair inside the east wall (x 10.5 - 14.5, z 49 - 67,
                // 0 - 6 m up, its ceiling at 13), by the keepers' red beams - where the pawn was lost as its eagle went through the wall
                float[] zs = { 55.5f, 62.5f, 68.5f };
                for (int i = 0; i < WallKinds.Length; i++)
                    foreach (float x in new[] { 12.5f, 11.5f, 13.5f })
                    {
                        Vector3 q = section.transform.TransformPoint(new Vector3(x, 10f, zs[i]));
                        if (!Physics.Raycast(q, Vector3.down, out RaycastHit wh, 14f, ~0, QueryTriggerInteraction.Ignore) || wh.normal.y < .6f) continue;
                        if (Physics.CheckCapsule(wh.point + Vector3.up * .5f, wh.point + Vector3.up * 1.6f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        float wOver = Physics.Raycast(wh.point + Vector3.up * .3f, Vector3.up, out RaycastHit wu, 40f, ~0, QueryTriggerInteraction.Ignore) ? wu.distance + .3f : 99f;
                        fetchSpots.Add(new FetchSpot { kind = WallKinds[i], floor = wh.point, below = 0f, over = wOver, narrow = 4f });
                        break;
                    }
            }
            Pick("높은 길 아래 발코니", c => c.below >= 3f && c.over < c.below + 4f && c.over > 2.2f, c => -c.below);
            Pick("길보다 한참 낮은 바닥", c => c.below >= 4f, c => -c.below);
            Pick("아치·처마 밑", c => Mathf.Abs(c.below) < 2f && c.over > 2.2f && c.over < 6f, c => c.over);
            Pick("좁은 통로", c => c.narrow > 1.3f && c.narrow < 4f, c => c.narrow);
            Log($"      F2 places to be fetched from: {fetchSpots.Count} (of {all.Count} floors looked at)");
            foreach (var c in fetchSpots)
                Log($"        {c.kind}: {Vs(section.transform.InverseTransformPoint(c.floor))}, {F(c.below)} m under the walking course, room over it {(c.over >= 99f ? "open" : F(c.over) + " m")}, narrowest {(c.narrow >= 20f ? "-" : F(c.narrow) + " m")}");
        }

        static Vector3 PathAt(List<Vector3> pts, float s)
        {
            s = Mathf.Max(0f, s);
            for (int i = 1; i < pts.Count; i++)
            {
                float d = Vector3.Distance(pts[i - 1], pts[i]);
                if (s <= d) return Vector3.Lerp(pts[i - 1], pts[i], d > 0f ? s / d : 0f);
                s -= d;
            }
            return pts[pts.Count - 1];
        }

        // One trial (fetchTry 0 standing, 1 walking) at fetchSpots[fetchSpot]; true when every place is done.
        static bool FetchTrial()
        {
            double real = EditorApplication.timeSinceStartup;
            if (fetchPhase > 0 && fetchPhase < 4 && fetchLastReal > 0)
            {
                double ms = (real - fetchLastReal) * 1000.0;
                fetchFrames.Add(ms);
                fetchFrameMax = Math.Max(fetchFrameMax, ms);
            }
            fetchLastReal = real;
            var spot = fetchSpots[fetchSpot];
            string tag = $"F2 {section.Id} {spot.kind} ({(fetchTry == 0 ? "서서" : "걸으며")})";
            switch (fetchPhase)
            {
                case 0:   // the old eagles gone, a pawn put down
                    {
                        if (placed.GetComponentsInChildren<CourseEagleBird>().Length > 0 && ObstacleClock.Now - fetchAt < 12.0) return false;
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath);
                        riderGo = Object.Instantiate(prefab, spot.floor + Vector3.up * .15f, Quaternion.identity);
                        riderGo.name = "R1131 F2 pawn";
                        var driver = riderGo.GetComponentInChildren<ICharacterDriver>();
                        if (driver is ITeamAssignable member) member.AssignTeam(Teams.White);
                        rider = riderGo.GetComponentInChildren<ICarriable>();
                        riderHips = driver?.FollowTarget != null ? driver.FollowTarget.GetComponent<Rigidbody>() : null;
                        fetchPawn = null;
                        foreach (var mb in riderGo.GetComponentsInChildren<MonoBehaviour>()) if (mb != null && mb.GetType().FullName == "ChessFight.RagdollLab.RagdollPawn") { fetchPawn = mb; break; }
                        if (fetchPawn != null) { setInput = fetchPawn.GetType().GetMethod("SetInput"); pawnInputType = setInput?.GetParameters()[0].ParameterType; }
                        fetchAt = ObstacleClock.Now; fetchArrived = -1; fetchHoldAt = -1;
                        fetchFrames.Clear(); fetchFrameMax = 0; fetchLastReal = 0;
                        ResetSeen();
                        fetchV1Before = 0;
                        fetchHead = null;
                        foreach (var t in riderGo.GetComponentsInChildren<Transform>()) if (t.name.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0) { fetchHead = t; break; }
                        fetchPassed.Clear(); fetchPath.Clear(); fetchNextPath = 0; fetchShots = 0; fetchArriveNote = "";
                        foreach (var body in riderGo.GetComponentsInChildren<Rigidbody>(true)) body.gameObject.AddComponent<Ear>();
                        riderHits = 0; riderBumped.Clear();
                        fetchGrabGap = "-"; fetchLastGap = "-"; wallBefore = false; wallShots = 0; fetchDrop = 0f;
                        fetchLastWatch = -1; fetchStraightSec = 0; fetchStraightTimes = 0; fetchStraightNow = false; fetchPassedSec.Clear();
                        breachTrialStart = breachComp != null ? breachComp.Holes : 0;
                        fetchPhase = 1;
                        return false;
                    }
                case 1:   // its eagle coming
                    {
                        Measure(0, -1f, 0f);
                        WatchSearch();
                        Walk(false);
                        FetchWatch(spot);
                        if (IsWall(spot.kind) && !wallBefore && ObstacleClock.Now - fetchAt > .5)
                        {
                            wallBefore = true;
                            WallPose(rider.HipsPosition);
                            ShotAt(section.Id + WallTag() + "_1before");
                        }
                        if (fetchArrived < 0 && flights.Arrived(rider))
                        {
                            fetchArrived = ObstacleClock.Now;
                            fetchArriveNote = HeadGap();
                            if (spot.kind == EntryKind) Log($"      {tag}: its eagle over it at {F((float)(fetchArrived - fetchAt))} s; the way it came (section, every 1 s): {string.Join(" ", fetchPath)}");
                            if (spot.kind == EntryKind) FetchShotNamed($"_entry_{(fetchTry == 0 ? "stand" : "walk")}_over");
                            else if (fetchTry == 0 && fetchSpot < 4) FetchShot(fetchSpot);
                        }
                        if (fetchArrived >= 0) { fetchPhase = 2; fetchHoldAt = ObstacleClock.Now; return false; }
                        if (ObstacleClock.Now - fetchAt > 30.0)
                        {
                            Check(tag + " its eagle came over it", false, $"not over it after 30 s ({(flights.HasEagle(rider) ? "its eagle at " + Vs(section.transform.InverseTransformPoint(flights.EagleAt(rider, out _, out _))) : "no eagle: " + NoEagleWhy())}), {Dropped()}; {Straights()}; {Passed()}; the way it came: {string.Join(" ", fetchPath)}; " + FetchFrames());
                            fetchPhase = 4;
                        }
                        return false;
                    }
                case 2:   // over it: the grab button held (and walking a little, the second time)
                    {
                        Measure(0, -1f, 0f);
                        Walk(true);
                        if (flights.IsCarrying(rider))
                        {
                            fetchGrabs++; fetchTries++;
                            fetchGrabGap = fetchLastGap;
                            Check(tag + " fetched and taken", true, $"over it {F(fetchArrived - fetchAt)} s after it was put down, a leg taken {F(ObstacleClock.Now - fetchHoldAt)} s after it held the grab button; " +
                                  $"brushing drawn models while it came {F(v1[0])} s; {fetchArriveNote}; just before the leg was taken {fetchGrabGap}; holes broken while it came {(breachComp != null ? breachComp.Holes - breachTrialStart : 0)}; {Dropped()}; {Straights()}; {Passed()}; " + FetchFrames());
                            // (PC check 17) in the gallery's wall: carried on out (is the pawn lost on the way out?)
                            if (IsWall(spot.kind)) { riderHits = 0; riderBumped.Clear(); fetchCarryTau = 0f; fetchCarryTotal = flights.RideSeconds(rider); fetchPhase = 3; }
                            else fetchPhase = 4;
                        }
                        else fetchLastGap = GapNow();
                        if (fetchPhase != 2) return false;
                        else if (ObstacleClock.Now - fetchHoldAt > 8.0)
                        {
                            fetchTries++;
                            Vector3 hips = rider.HipsPosition;
                            var e = flights.EagleAt(rider, out _, out _);
                            Check(tag + " fetched and taken", false, $"over it {F(fetchArrived - fetchAt)} s after it was put down, but no leg taken in 8 s of the grab button held " +
                                  $"(the eagle {F(new Vector2(e.x - hips.x, e.z - hips.z).magnitude)} m aside of the hips, {F(e.y - hips.y)} m over them); brushing {F(v1[0])} s; {fetchArriveNote}; at the end {GapNow()}; {Passed()}; " + FetchFrames());
                            fetchPhase = 4;
                        }
                        return false;
                    }
                case 3:   // (PC check 17) the gallery's wall: carried out to the exit - lost on the way?
                    {
                        float tau = flights.RideTime(rider), total = flights.RideSeconds(rider);
                        if (flights.IsCarrying(rider))
                        {
                            Measure(1, tau, total);
                            fetchCarryTau = tau; fetchCarryTotal = total;
                            if (ObstacleClock.Now - fetchHoldAt < total * 3f + 40f) return false;
                        }
                        float away = Vector3.Distance(RiderAt, section.ExitWorld.position);
                        bool there = !flights.IsCarrying(rider) && fetchCarryTau >= fetchCarryTotal - .5f && away < 8f;
                        Check(tag + " carried out of the wall without being lost", there,
                              $"{(flights.IsCarrying(rider) ? "still carried" : "let go")} at {F(fetchCarryTau)} s of {F(fetchCarryTotal)} s (carry clock), {F(away)} m from the exit, the pawn at {Vs(section.transform.InverseTransformPoint(RiderAt))}; " +
                              $"holes broken in this trial {(breachComp != null ? breachComp.Holes - breachTrialStart : 0)}; bumps while carried {riderHits} (last: {(riderBumped.Count == 0 ? "nothing" : string.Join(" | ", riderBumped))}); " +
                              $"V1 carrying {F(v1[1])} s, V2 the pawn in drawn models {F(v2)} s");
                        if (v2By.Count > 0) Top(v2By);
                        fetchPhase = 4;
                        return false;
                    }
                default:   // done: the pawn taken away (its eagle leaves), the next trial
                    {
                        if (v1By.Count > 0) Top(v1By);
                        if (riderGo != null) Object.Destroy(riderGo);
                        riderGo = null; rider = null; riderHips = null; fetchPawn = null;
                        fetchAt = ObstacleClock.Now;
                        fetchPhase = 0;
                        if (++fetchTry > 1) { fetchTry = 0; fetchSpot++; }
                        if (fetchSpot >= fetchSpots.Count)
                        {
                            Log($"      F2 {section.Id}: taken {fetchGrabs} of {fetchTries} times");
                            return true;
                        }
                        return false;
                    }
            }
        }

        // The second trial walks a little to and fro (1.2 s each way) and turns; the grab button held once it is over it.
        static void Walk(bool grab)
        {
            if (fetchPawn == null) return;
            Vector3 move = Vector3.zero;
            if (fetchTry == 1)
            {
                double t = ObstacleClock.Now - fetchAt;
                float a = (float)(Math.Floor(t / 1.2) % 4) * 90f;
                move = Quaternion.Euler(0f, a, 0f) * Vector3.forward * .6f;
            }
            if (setInput == null || pawnInputType == null) return;
            object input = Activator.CreateInstance(pawnInputType);
            pawnInputType.GetField("move").SetValue(input, move);
            pawnInputType.GetField("grab").SetValue(input, grab);
            pawnInputType.GetField("aim").SetValue(input, move.sqrMagnitude > 0f ? move.normalized : Vector3.zero);
            setInput.Invoke(fetchPawn, new[] { input });
        }

        // (PC check 15) the fetching eagle's way searches (CourseEaglePlanner.Search): how many were begun, how long each ran
        // (game seconds), how many ended with no way.
        static object searchNow;
        static double searchBegan;
        static int searchCount, searchFailed;
        static readonly List<double> searchTimes = new List<double>();
        static void WatchSearch()
        {
            var list = typeof(CourseEagleFlights).GetField("eagles", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(flights) as System.Collections.IList;
            object s = null;
            if (list != null)
                foreach (var e in list)
                {
                    var t = e.GetType();
                    if (!ReferenceEquals(t.GetField("carry").GetValue(e), rider) || (bool)t.GetField("done").GetValue(e)) continue;
                    s = t.GetField("search").GetValue(e);
                    break;
                }
            if (ReferenceEquals(s, searchNow)) return;
            if (searchNow != null)
            {
                searchTimes.Add(ObstacleClock.Now - searchBegan);
                var st = searchNow.GetType();
                bool done = (bool)st.GetProperty("Done").GetValue(searchNow);
                if (done && st.GetProperty("Way").GetValue(searchNow) == null) searchFailed++;
            }
            searchNow = s;
            if (s != null) { searchCount++; searchBegan = ObstacleClock.Now; }
        }

        static string Searches()
        {
            string r = $"way searches begun {searchCount}, ended with no way {searchFailed}" +
                       (searchTimes.Count > 0 ? ", each " + string.Join("/", searchTimes.ConvertAll(x => x.ToString("0.00", CultureInfo.InvariantCulture))) + " s" : "");
            searchNow = null; searchCount = searchFailed = 0; searchTimes.Clear();
            return r;
        }

        // (PC check 16) Why no eagle came for the pawn: CourseEagleFlights.Scan's own conditions, read back.
        static string NoEagleWhy()
        {
            var bf = BindingFlags.NonPublic | BindingFlags.Instance;
            var t = typeof(CourseEagleFlights);
            Vector3 hips = rider.HipsPosition;
            var why = new List<string> { $"hips at {Vs(section.transform.InverseTransformPoint(hips))}" };
            var planner = t.GetField("planner", bf)?.GetValue(flights);
            var inBounds = planner?.GetType().GetMethod("InBounds");
            if (inBounds != null) why.Add("in the planner's bounds " + inBounds.Invoke(planner, new object[] { hips }));
            var args = new object[] { hips, 0, 0f };
            var inSection = t.GetMethod("InSection", bf);
            if (inSection != null) why.Add("InSection " + inSection.Invoke(flights, args) + $" (s {F((float)args[2])})");
            if (t.GetField("ways", bf)?.GetValue(flights) is System.Collections.IList ways && ways.Count > 0)
            {
                var w = ways[0];
                var near = w.GetType().GetMethod("Nearest");
                var na = new object[] { hips, 0f, 0f, float.MaxValue };
                if (near != null) { float sn = (float)near.Invoke(w, na); why.Add($"nearest way point {F(sn)} m, {F((float)na[1])} m off (more than 30 m keeps it out)"); }
            }
            var entry = section.EntryWorld; var exit = section.ExitWorld;
            why.Add($"from the entry z {F((Quaternion.Inverse(entry.rotation) * (hips - entry.position)).z)}");
            Vector3 x = Quaternion.Inverse(exit.rotation) * (hips - exit.position);
            why.Add($"from the exit ({F(x.x)}, {F(x.y)}, {F(x.z)})");
            if (t.GetField("doneAt", bf)?.GetValue(flights) is System.Collections.IDictionary done && done.Contains(rider)) why.Add("a fetch of it was done lately (6 s wait)");
            if (t.GetField("eagles", bf)?.GetValue(flights) is System.Collections.IList list) why.Add($"eagles about {list.Count}");
            why.Add("TeamBodies has it " + TeamHas());
            return string.Join(", ", why);
        }

        static bool TeamHas()
        {
            foreach (var body in TeamBodies.All)
            {
                var cols = body.Colliders;
                if (cols != null && cols.Length > 0 && cols[0] != null && ReferenceEquals(cols[0].GetComponentInParent<ICarriable>(), rider)) return true;
            }
            return false;
        }
        // ---- (PC check 17) CourseEagleBreach (f7d788f8b): what the eagles break through, as it happens - the holes, the
        // colliders let go (a box's parts are kept round the hole, "(eagle breach)"; a small one goes whole), the drawn meshes
        // cut (or hidden), the editor frame it happened in, a wide collider under the pawn's feet among them (its floor?),
        // and pictures at the moment and 1.5 s after.
        static readonly string[] WallKinds = { "벽 속 계단 (빨간 빛 자리)", "벽 속 계단 위쪽", "벽 속 계단 위 층계참" };
        static bool IsWall(string kind) => Array.IndexOf(WallKinds, kind) >= 0;
        static string WallTag() => $"_wall{Array.IndexOf(WallKinds, fetchSpots[fetchSpot].kind) + 1}{(fetchTry == 0 ? "stand" : "walk")}";
        static string fetchGrabGap = "-", fetchLastGap = "-";
        static float fetchDrop;
        static double fetchLastWatch = -1, fetchStraightSec;
        static int fetchStraightTimes;
        static bool fetchStraightNow;
        static readonly Dictionary<string, double> fetchPassedSec = new Dictionary<string, double>();
        static string Straights() => $"flying straight to it {fetchStraightTimes} times, {F(fetchStraightSec)} s";
        static object MyEagle()
        {
            if (!(typeof(CourseEagleFlights).GetField("eagles", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(flights) is System.Collections.IList list)) return null;
            foreach (var e in list)
            {
                var t = e.GetType();
                if (ReferenceEquals(t.GetField("carry").GetValue(e), rider) && !(bool)t.GetField("done").GetValue(e)) return e;
            }
            return null;
        }
        static string Dropped() => $"the pawn at most {F(Mathf.Max(0f, fetchDrop))} m below where it was put{(fetchDrop > 2f ? " (FELL)" : "")}";
        static bool wallBefore;
        static int wallShots, breachTrialStart;
        static float fetchCarryTau, fetchCarryTotal;
        static Vector3 posePut, poseLook;

        static string GapNow()
        {
            if (!flights.HasEagle(rider)) return "no eagle";
            Vector3 e = flights.EagleAt(rider, out _, out _);
            Vector3 h = fetchHead != null ? fetchHead.position : rider.HipsPosition + Vector3.up * .9f;
            return $"the eagle's body {F(new Vector2(e.x - h.x, e.z - h.z).magnitude)} m level from the pawn's head, {F(e.y - h.y)} m over it";
        }

        static void WallPose(Vector3 look)
        {
            Vector3 fwd = section.transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            poseLook = look + Vector3.up * 1.2f;
            posePut = Clear(poseLook, poseLook - fwd * 5f + Vector3.up * 1.8f, .4f);
        }

        static void ShotAt(string name)
        {
            camera.orthographic = false;
            camera.fieldOfView = 70f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 600f;
            camera.transform.position = posePut;
            camera.transform.rotation = Quaternion.LookRotation(poseLook - posePut, Vector3.up);
            Shot(name, 1600, 900);
        }

        static CourseEagleBreach breachComp;
        static int breachHoles, breachCut, breachFloor, breachEventsLogged, breachSectionShots;
        static double breachLastReal, breachFrameMax, breachAfterAt = -1;
        static string breachAfterName;
        static readonly List<Collider> breachCols = new List<Collider>();
        static readonly HashSet<Collider> breachSeenCols = new HashSet<Collider>();
        static readonly Dictionary<MeshFilter, Mesh> breachMeshes = new Dictionary<MeshFilter, Mesh>();
        static readonly List<Renderer> breachRends = new List<Renderer>();
        static readonly HashSet<Renderer> breachSeenRends = new HashSet<Renderer>();
        static readonly Dictionary<string, int> breachColNames = new Dictionary<string, int>(), breachCutNames = new Dictionary<string, int>(), breachByPhase = new Dictionary<string, int>();
        static readonly List<double> breachFrames = new List<double>();

        static void Count(Dictionary<string, int> d, string k, int n = 1) => d[k] = d.TryGetValue(k, out int o) ? o + n : n;

        static void BreachBegin()
        {
            breachComp = flights.GetComponent<CourseEagleBreach>();
            breachCols.Clear(); breachSeenCols.Clear(); breachMeshes.Clear(); breachRends.Clear(); breachSeenRends.Clear();
            breachColNames.Clear(); breachCutNames.Clear(); breachByPhase.Clear(); breachFrames.Clear();
            breachHoles = breachCut = breachFloor = breachEventsLogged = breachSectionShots = 0;
            breachFrameMax = 0; breachAfterAt = -1;
            breachLastReal = EditorApplication.timeSinceStartup;
            if (breachComp == null) { Log("      (no CourseEagleBreach on the section's eagles)"); return; }
            breachHoles = breachComp.Holes; breachCut = breachComp.Cut;
            bool Moving(Component c) => c.GetComponentInParent<CourseEagleBird>(true) != null || c.GetComponentInParent<Obstacle>(true) != null || c.GetComponentInParent<Rigidbody>(true) != null;
            foreach (var c in placed.GetComponentsInChildren<Collider>(true)) if (c.enabled && !c.isTrigger && !Moving(c)) breachCols.Add(c);
            foreach (var mf in placed.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && !Moving(mf)) breachMeshes[mf] = mf.sharedMesh;
            foreach (var r in placed.GetComponentsInChildren<MeshRenderer>(true)) if (r.enabled && r.gameObject.activeInHierarchy && !Moving(r)) breachRends.Add(r);
        }

        static string BreachPhase()
        {
            switch (stage)
            {
                case 6: case 7: return "코스 데리러 옴";
                case 3: return "코스 운반";
                case 8: return "코스 떠남";
                case 9:
                    if (fetchSpot >= fetchSpots.Count) return "F2";
                    return $"F2 {fetchSpots[fetchSpot].kind} ({(fetchTry == 0 ? "서서" : "걸으며")}) {(fetchPhase == 3 ? "운반" : fetchPhase == 2 ? "잡기" : "데리러 옴")}";
                default: return "그 밖";
            }
        }

        static void BreachWatch()
        {
            double real = EditorApplication.timeSinceStartup, ms = (real - breachLastReal) * 1000.0;
            breachLastReal = real;
            if (breachComp == null || placed == null) return;
            if (breachAfterAt >= 0 && ObstacleClock.Now >= breachAfterAt) { breachAfterAt = -1; ShotAt(breachAfterName); }
            int h = breachComp.Holes, cut = breachComp.Cut;
            if (h == breachHoles && cut == breachCut) return;
            int dh = h - breachHoles, dc = cut - breachCut;
            breachHoles = h; breachCut = cut;
            string phase = BreachPhase();
            Count(breachByPhase, phase.StartsWith("F2") ? (phase.EndsWith("운반") ? "F2 운반" : "F2 데리러 옴·잡기") : phase, dh);
            breachFrames.Add(ms);
            breachFrameMax = Math.Max(breachFrameMax, ms);
            float feet = rider != null ? rider.HipsPosition.y - .9f : float.NegativeInfinity;
            var cols = new List<string>();
            var cuts = new List<string>();
            bool floor = false, hasAt = false;
            Vector3 at = Vector3.zero;
            foreach (var c in breachCols)
            {
                if (c == null || c.enabled || breachSeenCols.Contains(c)) continue;
                // the breach's own: a box leaves its parts "(eagle breach)" under it; another goes whole (its picture with it).
                // Anything else let go meanwhile (the gallery's louvers turning) is not the eagle's.
                if (c is BoxCollider && c.transform.Find(c.gameObject.name + " (eagle breach)") == null) continue;
                breachSeenCols.Add(c);
                string n = ShortName(c.transform);
                cols.Add(n); Count(breachColNames, n);
                var b = c.bounds;
                if (!hasAt) { at = b.center; hasAt = true; }
                if (rider != null && b.max.y <= feet + .6f && b.size.x > 1.5f && b.size.z > 1.5f) floor = true;
            }
            var changed = new List<MeshFilter>();
            foreach (var kv in breachMeshes) if (kv.Key != null && kv.Key.sharedMesh != kv.Value) changed.Add(kv.Key);
            foreach (var mf in changed)
            {
                breachMeshes[mf] = mf.sharedMesh;
                string n = ShortName(mf.transform);
                cuts.Add(n); Count(breachCutNames, n);
                if (!hasAt) { at = mf.GetComponent<Renderer>() is Renderer rr ? rr.bounds.center : mf.transform.position; hasAt = true; }
            }
            foreach (var r in breachRends)
                if (r != null && !r.enabled && breachSeenRends.Add(r)) { string n = ShortName(r.transform) + " (hidden)"; cuts.Add(n); Count(breachCutNames, n); }
            if (floor) breachFloor++;
            Vector3? eagle = rider != null && flights.HasEagle(rider) ? flights.EagleAt(rider, out _, out _) : (Vector3?)null;
            if (breachEventsLogged < 40)
            {
                breachEventsLogged++;
                Log($"      breach t{F(ObstacleClock.Now)} {phase}: holes +{dh} (section {h}), drawn cut +{dc}; " +
                    $"the eagle at {(eagle.HasValue ? Vs(section.transform.InverseTransformPoint(eagle.Value)) : "-")}, the pawn at {(rider != null ? Vs(section.transform.InverseTransformPoint(rider.HipsPosition)) : "-")}; " +
                    $"colliders: {(cols.Count == 0 ? "-" : string.Join(", ", cols.GetRange(0, Math.Min(6, cols.Count))))}; drawn: {(cuts.Count == 0 ? "-" : string.Join(", ", cuts.GetRange(0, Math.Min(6, cuts.Count))))}; " +
                    $"this editor frame {ms:0} ms (x{TimeScale}){(floor ? "; FLOOR? a wide collider under the pawn's feet let go" : "")}");
            }
            // pictures: in the gallery's wall from where the pawn was pictured before; elsewhere the section's first two
            bool wall = stage == 9 && fetchSpot < fetchSpots.Count && IsWall(fetchSpots[fetchSpot].kind);
            if (breachAfterAt >= 0) return;
            string name = null;
            if (wall && wallShots < 2)
            {
                wallShots++;
                if (!hasAt || Vector3.Distance(at, poseLook) > 8f) WallPose(hasAt ? at - Vector3.up * 1.2f : eagle ?? rider.HipsPosition);
                name = section.Id + WallTag() + (fetchPhase == 3 ? "_carry" : "_fetch") + "_2breaking";
            }
            else if (!wall && breachSectionShots < 2)
            {
                breachSectionShots++;
                Vector3 look = hasAt ? at : eagle ?? Vector3.zero;
                Vector3 side = eagle.HasValue ? eagle.Value - look : Vector3.right; side.y = 0f;
                side = side.sqrMagnitude > .25f ? Vector3.Cross(Vector3.up, side.normalized) : Vector3.right;
                poseLook = look;
                posePut = Clear(look, look + side * 6f + Vector3.up * 2f, .4f);
                name = section.Id + "_breach" + breachSectionShots + "_1breaking";
            }
            if (name == null) return;
            ShotAt(name);
            breachAfterName = name.Replace("_2breaking", "_3after").Replace("_1breaking", "_2after");
            breachAfterAt = ObstacleClock.Now + 1.5;
        }

        static void BreachReport()
        {
            if (breachComp == null || placed == null || section == null) return;
            string Top12(Dictionary<string, int> d)
            {
                if (d.Count == 0) return "none";
                var l = new List<KeyValuePair<string, int>>(d);
                l.Sort((a, b) => b.Value.CompareTo(a.Value));
                return string.Join(", ", l.GetRange(0, Math.Min(12, l.Count)).ConvertAll(kv => kv.Value > 1 ? $"{kv.Key} x{kv.Value}" : kv.Key));
            }
            var byPhase = new List<string>();
            foreach (var kv in breachByPhase) byPhase.Add($"{kv.Key} {kv.Value}");
            var fr = new List<double>(breachFrames); fr.Sort();
            Log($"      breaches (CourseEagleBreach): holes {breachComp.Holes} (whole colliders {breachComp.Whole}), drawn meshes cut {breachComp.Cut}; by phase: {(byPhase.Count == 0 ? "none" : string.Join(", ", byPhase))}; " +
                $"editor frames with a breach: longest {breachFrameMax:0} ms, middle {(fr.Count > 0 ? fr[fr.Count / 2].ToString("0", CultureInfo.InvariantCulture) : "-")} ms; wide colliders under the pawn's feet let go {breachFloor}");
            Log("        colliders let go: " + Top12(breachColNames));
            Log("        drawn cut or hidden: " + Top12(breachCutNames));
            int course = 0;
            foreach (var kv in breachByPhase) if (kv.Key.StartsWith("코스")) course += kv.Value;
            Check("B1 " + section.Id + " nothing broken in the course's own fetch and carry", course == 0, $"{course} holes (the way planned with room: should be none)");
            Check("B2 " + section.Id + " no floor broken under the pawn", breachFloor == 0, $"{breachFloor} times a wide collider under its feet was let go");
            breachComp = null;
        }

        const string EntryKind = "입구 아치 근처 바닥";
        static Transform fetchHead;
        static readonly Dictionary<string, int> fetchPassed = new Dictionary<string, int>();
        static readonly List<string> fetchPath = new List<string>();
        static double fetchNextPath;
        static int fetchShots;
        static string fetchArriveNote = "";
        static readonly Collider[] passBuf = new Collider[32];

        // (PC check 16) While its eagle comes: the game's colliders its body (0.5 m) goes through, its way every 1 s, and at
        // the banquet hall's entrance pictures at 2 and 4 s.
        static void FetchWatch(FetchSpot spot)
        {
            // (PC check 18) the pawn fallen below the floor it was put on (a floor broken under it?)
            if (rider != null && fetchArrived < 0) fetchDrop = Mathf.Max(fetchDrop, spot.floor.y + .9f - rider.HipsPosition.y);
            double wdt = fetchLastWatch < 0 ? 0 : ObstacleClock.Now - fetchLastWatch;
            fetchLastWatch = ObstacleClock.Now;
            if (!flights.HasEagle(rider)) return;
            // (PC check 19) flying straight to the pawn: (straight or cramped) with a place over it and no line found
            var me = MyEagle();
            if (me != null && fetchArrived < 0)
            {
                var et = me.GetType();
                bool Fb(string n) => et.GetField(n) is FieldInfo fi && (bool)fi.GetValue(me);
                bool st = (Fb("straight") || Fb("cramped")) && Fb("wantOk") && !Fb("aimOk");
                if (st && !fetchStraightNow) fetchStraightTimes++;
                if (st) fetchStraightSec += wdt;
                fetchStraightNow = st;
            }
            Vector3 e = flights.EagleAt(rider, out _, out _);
            double t = ObstacleClock.Now - fetchAt;
            if (t >= fetchNextPath) { fetchPath.Add($"{F((float)t)}s{Vs(section.transform.InverseTransformPoint(e))}"); fetchNextPath = Math.Floor(t) + 1.0; }
            if (spot.kind == EntryKind && fetchArrived < 0 && fetchShots < 2 && t >= 2.0 * (fetchShots + 1))
            {
                fetchShots++;
                FetchShotNamed($"_entry_{(fetchTry == 0 ? "stand" : "walk")}_{fetchShots * 2}s");
            }
            int n = Physics.OverlapSphereNonAlloc(e, .5f, passBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = passBuf[i];
                if (c == null || (riderGo != null && c.transform.IsChildOf(riderGo.transform)) || c.GetComponentInParent<CourseEagleBird>() != null) continue;
                string name = ShortName(c.transform);
                fetchPassed[name] = fetchPassed.TryGetValue(name, out int k) ? k + 1 : 1;
                fetchPassedSec[name] = (fetchPassedSec.TryGetValue(name, out double ks) ? ks : 0) + wdt;
            }
        }

        static string ShortName(Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t != section.transform && parts.Count < 2; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        static string Passed()
        {
            if (fetchPassed.Count == 0) return "the game's colliders its body went through: none";
            var list = new List<KeyValuePair<string, int>>(fetchPassed);
            list.Sort((x, y) => y.Value.CompareTo(x.Value));
            var top = list.GetRange(0, Math.Min(5, list.Count)).ConvertAll(kv => $"{kv.Key} ({kv.Value} updates, {F(fetchPassedSec.TryGetValue(kv.Key, out double s) ? s : 0)} s)");
            return "the game's colliders its body went through: " + string.Join(", ", top);
        }

        // Over the pawn: the eagle's body from the pawn's head, level and up.
        static string HeadGap()
        {
            Vector3 e = flights.EagleAt(rider, out _, out _);
            Vector3 h = fetchHead != null ? fetchHead.position : rider.HipsPosition + Vector3.up * .9f;
            return $"on arrival the eagle's body {F(new Vector2(e.x - h.x, e.z - h.z).magnitude)} m level from the pawn's head, {F(e.y - h.y)} m over it ({(fetchHead != null ? fetchHead.name : "hips + 0.9 m")})";
        }

        static void FetchShotNamed(string suffix)
        {
            var e = flights.EagleAt(rider, out float yaw, out _);
            Vector3 h = rider.HipsPosition;
            Vector3 mid = (e + h) * .5f, across = e - h; across.y = 0f;
            Vector3 side = across.sqrMagnitude > .25f ? Vector3.Cross(Vector3.up, across.normalized) : Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            camera.orthographic = false;
            camera.fieldOfView = 62f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 600f;
            float span = Mathf.Max(6f, Vector3.Distance(e, h) * 1.1f);
            Vector3 put = Clear(mid, mid + side * span + Vector3.up * 1.5f, .4f);
            camera.transform.position = put;
            camera.transform.rotation = Quaternion.LookRotation(mid - put, Vector3.up);
            Shot(section.Id + suffix, 1600, 900);
        }

        static string FetchFrames()
        {
            if (fetchFrames.Count == 0) return "frames -; " + Searches();
            var sorted = new List<double>(fetchFrames);
            sorted.Sort();
            return $"editor frames while it came: longest {fetchFrameMax:0} ms, middle {sorted[sorted.Count / 2]:0} ms (time x{TimeScale}); " + Searches();
        }

        static void FetchShot(int n)
        {
            var e = flights.EagleAt(rider, out float yaw, out _);
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, fwd);
            camera.orthographic = false;
            camera.fieldOfView = 62f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 600f;
            Vector3 put = Clear(e, e + side * 5f + fwd * 2f - Vector3.up * .5f, .4f);
            camera.transform.position = put;
            camera.transform.rotation = Quaternion.LookRotation(e - Vector3.up * 1.6f - put, Vector3.up);
            Shot(section.Id + "_fetch" + (n + 1), 1600, 900);
        }

        // Close by the eagle as its wings are drawn in: from ahead and to one side, a little over it.
        static void FoldShot(Vector3 eagle, Vector3 forward, int n)
        {
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            camera.orthographic = false;
            camera.fieldOfView = 60f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 600f;
            Vector3 put = Clear(eagle, eagle + forward * 3.5f + side * 2.2f + Vector3.up * .9f, .4f);
            camera.transform.position = put;
            camera.transform.rotation = Quaternion.LookRotation(eagle - Vector3.up * .6f - put, Vector3.up);
            Shot(section.Id + (flights.Routes.Count > 1 ? "_way" + route : "") + "_fold" + n, 1600, 900);
        }

        static void Next()
        {
            try { BreachReport(); } catch (Exception e) { Log("      (breach report: " + e.Message + ")"); }
            DropSeen();
            if (placed != null) Object.Destroy(placed);
            placed = null;
            next++;
        }

        // The ways' numbers and the picture from above.
        static void Ways()
        {
            int r = 0;
            foreach (var way in flights.Routes)
            {
                string tag = way.Team == Teams.None ? "" : " (" + Teams.Name(way.Team) + "팀)";
                Log($"      way{tag}: {F(way.Length)} m, places it passes over {way.Stops.Count}, checkpoints flown past {way.Skipped}, legs not found {way.Unplanned}, " +
                    $"broken through {way.Smashes.Count}, flown whole without a stop {F(flights.WaySeconds(r))} s");
                foreach (var stop in way.Stops) Log($"        over {stop.name} at {F(stop.s)} m {Vs(stop.hover)}");
                foreach (var note in way.Notes) Log("        - " + note);
                Sky(way);
                Check("W1 " + section.Id + tag + " every leg found", way.Unplanned == 0, way.Unplanned + " not found");
                json.Append(json.Length == 0 ? "[" : ",").Append("{\"id\":\"").Append(section.Id).Append("\",\"name\":\"").Append(section.DisplayName)
                    .Append("\",\"team\":").Append(way.Team).Append(",\"length\":").Append(F(way.Length)).Append(",\"seconds\":").Append(F(flights.WaySeconds(r)))
                    .Append(",\"skipped\":").Append(way.Skipped).Append(",\"unplanned\":").Append(way.Unplanned).Append(",\"smashes\":").Append(way.Smashes.Count)
                    .Append(",\"points\":[");
                var local = new List<string>();
                foreach (var p in flights.WayPoints(r)) { var l = section.transform.InverseTransformPoint(p); local.Add("[" + F(l.x) + "," + F(l.y) + "," + F(l.z) + "]"); }
                json.Append(string.Join(",", local)).Append("],\"stops\":[");
                var stops = new List<string>();
                foreach (var stop in way.Stops) { var l = section.transform.InverseTransformPoint(stop.hover); stops.Add("{\"name\":\"" + stop.name + "\",\"at\":[" + F(l.x) + "," + F(l.y) + "," + F(l.z) + "]}"); }
                json.Append(string.Join(",", stops)).Append("]}");
                r++;
            }
            Above();
        }

        // (PC check 14) Where the drop is against the exit (the walking course's end), how much of the way is under open sky
        // (nothing over it, a collider or a drawn model, within 200 m), and in the library its height over the chess board.
        static void Sky(CourseEagleRoute way)
        {
            var path = section.GetComponentInChildren<ProgressPath>(true);
            var walk = path != null ? path.World(way.Team == Teams.None ? 0 : way.Team) : null;
            Vector3? exit = walk != null && walk.Count > 0 ? walk[walk.Count - 1] : (Vector3?)null;
            foreach (var stop in way.Stops)
                if (stop.drop)
                {
                    string ex = "";
                    if (exit.HasValue)
                    {
                        Vector3 d = stop.hover - exit.Value;
                        ex = $", from the exit (the walking course's end {Vs(section.transform.InverseTransformPoint(exit.Value))}) {F(new Vector2(d.x, d.z).magnitude)} m level, {F(d.y)} m up";
                    }
                    Log($"        the drop at {F(stop.s)} m of {F(way.Length)} m {Vs(section.transform.InverseTransformPoint(stop.hover))}{ex}");
                }
            var walls = typeof(CourseEagleFlights).GetField("walls", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(flights) as CourseEagleWalls;
            int open = 0, all = 0;
            float openRun = 0f, overLo = float.MaxValue, overHi = float.MinValue;
            var pts = way.Points;
            for (int i = 0; i < pts.Count; i++)
            {
                all++;
                bool hit = Physics.Raycast(pts[i], Vector3.up, 200f, ~0, QueryTriggerInteraction.Ignore) || (walls != null && walls.Ray(pts[i], Vector3.up, 200f) >= 0f);
                if (!hit) { open++; if (i > 0) openRun += Vector3.Distance(pts[i - 1], pts[i]); }
                var l = section.transform.InverseTransformPoint(pts[i]);
                if (section.Id.Contains("Library") && l.z > 1f && l.z < 81f && Mathf.Abs(l.x) < 41f) { overLo = Mathf.Min(overLo, l.y); overHi = Mathf.Max(overHi, l.y); }
            }
            Log($"        under open sky: {open} of {all} way points (about {F(openRun)} m)" +
                (overLo != float.MaxValue ? $"; over the chess board (z 1..81) the way at y {F(overLo)}..{F(overHi)}" : ""));
        }

        // From straight above, below every roof (the camera just over the ways' highest point), the ways drawn on.
        static void Above()
        {
            var lines = new List<GameObject>();
            var bounds = new Bounds();
            bool any = false;
            int r = 0;
            foreach (var way in flights.Routes)
            {
                var pts = flights.WayPoints(r);
                Color c = r == 0 ? new Color(1f, .12f, .08f) : new Color(1f, .45f, .1f);   // (12-24) the eagle's way red, the walking course white
                lines.Add(Line(pts, c, 1.1f));
                var path = section.GetComponentInChildren<ProgressPath>(true);
                if (path != null && path.Count >= 2)
                {
                    var walk = path.World(way.Team == Teams.Black ? Teams.Black : Teams.White);
                    for (int i = 0; i < walk.Count; i++) walk[i] += Vector3.up * .4f;
                    lines.Add(Line(walk, Color.white, .7f));
                }
                foreach (var p in pts) { if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p); }
                foreach (var stop in way.Stops) lines.Add(Ball(stop.hover, new Color(1f, .8f, .15f), 2.4f));
                foreach (var smash in way.Smashes) lines.Add(Ball(smash.at, new Color(1f, .2f, .9f), 3f));
                r++;
            }
            foreach (var cp in section.GetComponentsInChildren<CourseCheckpoint>(true)) lines.Add(Ball(cp.transform.position, new Color(.9f, .15f, .1f), 1.4f));
            if (any)
            {
                camera.orthographic = true;
                float w = bounds.size.x + 24f, d = bounds.size.z + 24f;
                const int width = 1600, height = 1600;
                camera.orthographicSize = Mathf.Max(w, d) * .5f;
                camera.transform.position = new Vector3(bounds.center.x, UnderRoof(bounds), bounds.center.z);
                camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 400f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.08f, .09f, .11f);
                Shot(section.Id + "_above", width, height);
            }
            foreach (var go in lines) Object.Destroy(go);
            camera.orthographic = false;
            camera.clearFlags = CameraClearFlags.Skybox;
        }

        // The camera's height for the picture from above: just over the ways' highest point, or, where a roof or ceiling is
        // over most of the way's points, just under the lowest of those (points over the roof - a leg flown over the top -
        // are then above the camera and left out).
        static float UnderRoof(Bounds bounds)
        {
            float over = bounds.max.y + 2.5f;
            var ceilings = new List<float>();
            int points = 0;
            for (int r = 0; r < flights.Routes.Count; r++)
                foreach (var p in flights.WayPoints(r))
                {
                    points++;
                    float best = float.MaxValue;
                    foreach (var hit in Physics.RaycastAll(p + Vector3.up * .3f, Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider.attachedRigidbody != null || hit.collider.GetComponentInParent<CourseEagleBird>() != null) continue;
                        best = Mathf.Min(best, hit.point.y);
                    }
                    if (best < float.MaxValue) ceilings.Add(best);
                }
            if (ceilings.Count < Mathf.Max(3, points / 3)) return over;
            ceilings.Sort();
            // The lowest ceiling over a tenth of the points (one low beam does not set it).
            float roof = ceilings[Mathf.Min(ceilings.Count - 1, ceilings.Count / 10)];
            return Mathf.Min(over, roof - .3f);
        }

        // From just past a place the eagle broke through, looking back at it (no way drawn, so the broken wall is plain);
        // also logs how many of its renderers and colliders are still on.
        static void BackShot(CourseEagleRoute.Smash smash, Vector3 past, int n)
        {
            var way = flights.Routes[route];
            Vector3 middle = way.At((smash.s0 + smash.s1) * .5f, out _);
            Vector3 back = past - middle; back.y = 0f;
            back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.forward;
            camera.orthographic = false;
            camera.fieldOfView = 70f;
            camera.nearClipPlane = .2f;
            camera.farClipPlane = 600f;
            camera.transform.position = past + back * 2.5f + Vector3.Cross(Vector3.up, back) * 2.2f + Vector3.up * 1.2f;   // a little aside: the eagle is at `past`
            camera.transform.rotation = Quaternion.LookRotation(middle - camera.transform.position, Vector3.up);
            int shown = 0, solid = 0;
            foreach (var r in smash.renderers) if (r != null && r.enabled && r.gameObject.activeInHierarchy) shown++;
            foreach (var c in smash.colliders) if (c != null && c.enabled && c.gameObject.activeInHierarchy) solid++;
            Log($"      smash {n} at {Vs(smash.at)}: {shown} of {smash.renderers.Count} pictures still shown, {solid} of {smash.colliders.Count} colliders still on");
            foreach (var c in smash.colliders) if (c != null) Log("        broken: " + Describe(c) + " " + Vs(c.bounds.size));
            foreach (var r in smash.renderers) if (r != null) Log("        picture: " + r.name);
            Shot(section.Id + (flights.Routes.Count > 1 ? "_way" + route : "") + "_smash" + (n + 1) + "_back", 1600, 900);
        }

        // From behind and above the first eagle, looking along its way (the ways drawn thin).
        static void DroneShot(Vector3 eagle, float yaw, int n)
        {
            var line = Line((rider != null ? flights.RidePoints(rider) : null) ?? flights.WayPoints(route), new Color(.1f, .85f, 1f), .12f);
            Vector3 back = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            camera.orthographic = false;
            camera.fieldOfView = 62f;
            camera.nearClipPlane = .2f;
            camera.farClipPlane = 600f;
            camera.transform.position = eagle + back * 6.5f + Vector3.up * 2.6f;
            camera.transform.rotation = Quaternion.LookRotation(eagle + Vector3.up * .4f - back * 8f - camera.transform.position, Vector3.up);
            Shot(section.Id + (flights.Routes.Count > 1 ? "_way" + route : "") + "_drone" + (n + 1), 1600, 900);
            Object.Destroy(line);
        }

        // P1 failed: the slowest place, from above (looking straight down) and from the side (across its heading), the
        // way drawn on and a ball where the eagle was.
        static void SlowShots(string tag)
        {
            var marks = new List<GameObject>
            {
                Line((rider != null ? flights.RidePoints(rider) : null) ?? flights.WayPoints(route), new Color(.1f, .85f, 1f), .25f),
                Ball(slowAt, new Color(1f, .25f, .1f), 1.2f),
            };
            string name = section.Id + (flights.Routes.Count > 1 ? "_way" + route : "") + "_slow";
            try
            {
                camera.orthographic = false;
                camera.fieldOfView = 60f;
                camera.nearClipPlane = .2f;
                camera.farClipPlane = 600f;
                Vector3 up = Clear(slowAt + Vector3.up * .5f, slowAt + Vector3.up * 18f, .3f);   // under a ceiling, just under it (not in it)
                camera.transform.position = up;
                camera.transform.rotation = Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0f, slowYaw, 0f) * Vector3.forward);
                Shot(name + "_above", 1600, 900);
                Vector3 side = Quaternion.Euler(0f, slowYaw + 90f, 0f) * Vector3.forward;
                Vector3 from = Clear(slowAt, slowAt + side * 12f + Vector3.up * 2f, .5f);
                if ((from - slowAt).magnitude < 4f)
                {
                    Vector3 other = Clear(slowAt, slowAt - side * 12f + Vector3.up * 2f, .5f);
                    if ((other - slowAt).magnitude > (from - slowAt).magnitude) from = other;
                }
                camera.transform.position = from;
                camera.transform.rotation = Quaternion.LookRotation(slowAt - from, Vector3.up);
                Shot(name + "_side", 1600, 900);
            }
            finally { foreach (var m in marks) Object.Destroy(m); }
        }

        static string FilmDir => section.Id + "_video";

        static void BeginFilm()
        {
            filming = true; filmFrames = 0; filmLastFrame = -1; filmPut = null;
            string dir = Path.Combine(Folder, FilmDir);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            Time.timeScale = 1f;
            Time.captureDeltaTime = 1f / FilmFps;
            // From behind the rider, looking in: the eagle comes from behind it (the first frames follow it once it is there).
            Vector3 eagle = RiderAt + Vector3.up * 2.4f;
            float yaw = section.EntryWorld.rotation.eulerAngles.y;
            Vector3 back = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            filmCam = eagle + back * 7f + Vector3.up * 2.4f;
            filmLook = eagle - Vector3.up * .6f;
        }

        // One frame per player frame (each 1/30 s of scene time): behind and above the eagle, eased (it shows the eagle's
        // own turns; the camera does not jump with them).
        static void Film(Vector3 eagle, float yaw)
        {
            if (Time.frameCount == filmLastFrame) return;
            filmLastFrame = Time.frameCount;
            Vector3 back = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            float k = 1f - Mathf.Exp(-3f / FilmFps);
            filmCam = Vector3.Lerp(filmCam, eagle + back * 7f + Vector3.up * 2.4f, k);
            filmLook = Vector3.Lerp(filmLook, eagle - Vector3.up * .6f, Mathf.Min(1f, k * 2f));
            camera.orthographic = false;
            camera.fieldOfView = 64f;
            camera.nearClipPlane = .2f;
            camera.farClipPlane = 600f;
            // Not behind a wall: pulled in to just short of the first thing between the eagle and the camera; and the
            // camera never moves through a wall from where it was (out of a room through its wall, the eagle seen
            // through the door from outside).
            Vector3 from = eagle + Vector3.up * .3f;
            Vector3 put = Clear(from, filmCam, .6f);
            if (filmPut.HasValue) put = Clear(from, Clear(filmPut.Value, put, 0f), .6f);
            filmPut = put;
            camera.transform.position = put;
            camera.transform.rotation = Quaternion.LookRotation(filmLook - put, Vector3.up);
            filmFrames++;
            Shot(FilmDir + "/f" + filmFrames.ToString("00000", CultureInfo.InvariantCulture), FilmWidth, FilmHeight, false);
        }

        // From a to b, stopped just short of the first thing in the way (not the rider, not an eagle), at least `least` from a.
        static Vector3 Clear(Vector3 a, Vector3 b, float least)
        {
            Vector3 to = b - a;
            float far = to.magnitude, near = far;
            if (far < .01f) return b;
            foreach (var hit in Physics.SphereCastAll(a, .25f, to / far, far, ~0, QueryTriggerInteraction.Ignore))
                if (hit.distance < near && !IsRider(hit.collider) && hit.collider.GetComponentInParent<CourseEagleBird>() == null) near = hit.distance;
            return near < far ? a + to / far * Mathf.Max(least, near - .1f) : b;
        }

        static void EndFilm()
        {
            filming = false;
            Time.captureDeltaTime = 0f;
            Time.timeScale = TimeScale;
            Log($"      film {FilmDir}/ {filmFrames} frames at {FilmFps} fps ({F(filmFrames / (double)FilmFps)} s)");
        }

        static GameObject Line(IReadOnlyList<Vector3> pts, Color color, float width)
        {
            var go = new GameObject("R1131 way line");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, pts[i]);
            lr.widthMultiplier = width;
            lr.material = Arena.Lit("M_R1131_Line_" + ColorUtility.ToHtmlStringRGB(color), color, 1.5f);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static GameObject Ball(Vector3 at, Color color, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(go.GetComponent<Collider>());   // not there for the roof's rays (UnderRoof)
            go.transform.position = at;
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<Renderer>().sharedMaterial = Arena.Lit("M_R1131_Ball_" + ColorUtility.ToHtmlStringRGB(color), color, 1.5f);
            return go;
        }

        static void Shot(string name, int width, int height, bool log = true)
        {
            camera.aspect = (float)width / height;
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request))
                    RenderPipeline.SubmitRenderRequest(camera, request);
                else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), picture.EncodeToJPG(88));
                if (log) Log("      picture " + name + ".jpg");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceivedThreaded -= OnLogThreaded;
            DrainSlow();
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            if (json.Length > 0) json.Append("]");
            File.WriteAllText(Path.Combine(Folder, "ways.json"), json.ToString());
            Check("E9 no exception or error from the eagles", errors.Count == 0, errors.Count == 0 ? "none" : errors.Count + ": " + errors[0]);
            SessionState.SetInt(BadKey, failures.Count);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int bad = SessionState.GetInt(BadKey, 1);
            Log(bad == 0 ? "ALL PASS" : bad + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }
    }
}
