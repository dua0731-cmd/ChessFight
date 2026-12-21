using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1131: the course eagle's ways, every obstacle section in turn, in Play Mode, offline (the obstacle clock is the
    // scene's time, run at TimeScale x). For each: the section built from its prefab, its relief given as a round gives it
    // (SectionRelief.Apply -> the eagles), the ways planned; a picture from above with the ways drawn on it (stops gold,
    // checkpoints flown past red, what is broken through magenta); a stand-in rider (a 1 m capsule with a body, carried
    // the way a pawn is - ICarriable) put on the first eagle's leg over the entry and carried to the exit, how far it was
    // kept off the leg and where; and "drone" pictures from behind the first eagle along its way. Nobody plays it: how
    // taking a leg feels, how the dressed map looks round the eagle, is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.CourseEagleCheck.RunBatch -logFile <file>
    //   (Tools/Run-CourseEagle.ps1 does it on a copy of the project; -Only <section id part> for one section)
    // Results: Logs/CourseEagle/report.txt, ways.json and <section>_*.jpg.
    [InitializeOnLoad]
    public static class CourseEagleCheck
    {
        const string ActiveKey = "ChessFight.R1131.Eagle.Play", ExitKey = "ChessFight.R1131.Eagle.Exit", BadKey = "ChessFight.R1131.Eagle.Bad";
        const string OnlyKey = "ChessFight.R1131.Eagle.Only";
        const string Folder = "Logs/CourseEagle", Report = "report.txt", PrefabFolder = "Assets/Prefabs/PawnRushSections";
        const float TimeScale = 4f, Settle = 1.5f, Limit = 1800f;
        const int Drones = 6;

        static readonly List<string> prefabs = new List<string>();
        static readonly List<string> failures = new List<string>();
        static readonly List<string> errors = new List<string>();
        static readonly StringBuilder json = new StringBuilder();
        static int next, stage, route;
        static GameObject placed;
        static PawnRushSection section;
        static CourseEagleFlights flights;
        static StandIn rider;
        static double placedAt, boardAt;
        static long round;   // the trip the stand-in rider boards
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
            public readonly List<string> Bumped = new List<string>();   // what it hit while carried, the last few
            void OnCollisionEnter(Collision c)
            {
                if (!carried || c.collider.GetComponentInParent<CourseEagleBird>() != null) return;   // its own eagle's legs are not a bump
                Hits++;
                string what = Describe(c.collider) + " t" + F(ObstacleClock.Now);
                Bumped.Add(what);
                if (Bumped.Count > 4) Bumped.RemoveAt(0);
            }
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
                if (c.GetComponentInParent<StandIn>() != null || c.GetComponentInParent<CourseEagleBird>() != null) continue;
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
            Run(only);
        }

        static void Run(string only)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.jpg")) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, Report), "R1131 course eagles (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), Play, offline, a stand-in rider, x" + TimeScale + " time.\n");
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

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type")) return;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                if (stack != null && (stack.Contains("CourseEagle") || condition.Contains("CourseEagle"))) errors.Add(condition + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;   // an error logged in Play pauses the editor (as the other checks)
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    if (next >= prefabs.Count) { Stop(); return; }
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabs[next]);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    section = placed.GetComponent<PawnRushSection>();
                    flights = null; rider = null; stage = 0; route = 0;
                    Log("");
                    Log("== " + Path.GetFileNameWithoutExtension(prefabs[next]));
                    return;
                }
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
                        Ways();
                        stage = 2;
                        return;
                    case 2:   // the rider on trip 0 of this way, over the entry
                        if (route >= flights.Routes.Count) { Next(); return; }
                        if (route == 0) round = 0;
                        boardAt = flights.TripStartsAt(round) + flights.FirstHoverAt(route) + .5f;
                        if (ObstacleClock.Now < boardAt) return;
                        var go = new GameObject("R1131 stand-in rider");
                        go.transform.position = flights.EagleAt(route, (float)(ObstacleClock.Now - flights.TripStartsAt(round)), out _) - Vector3.up * 1.4f;
                        var c = go.AddComponent<CapsuleCollider>();
                        c.radius = .3f; c.height = 1f;
                        var b = go.AddComponent<Rigidbody>();
                        b.mass = 60f; b.freezeRotation = true;
                        b.interpolation = RigidbodyInterpolation.Interpolate;
                        rider = go.AddComponent<StandIn>();
                        rider.body = b;
                        flights.Board(rider, route, round, true);
                        worstOff = 0f; farSteps = 0; steps = 0; offFar = 0f; drone = 0;
                        farTime = 0; lastClock = ObstacleClock.Now;
                        lookedBack.Clear();
                        stage = 3;
                        return;
                    case 3:   // carried: how far off the leg, drone pictures
                        {
                            float tau = (float)(ObstacleClock.Now - flights.TripStartsAt(round));
                            float total = flights.TripSeconds(route);
                            var at = flights.EagleAt(route, tau, out float yaw);
                            if (rider != null && flights.IsCarrying(rider))
                            {
                                steps++;
                                Vector3 want = at + Quaternion.Euler(0f, yaw, 0f) * Vector3.zero - Vector3.up * 1.34f;
                                float off = Vector3.Distance(new Vector3(rider.body.position.x, 0f, rider.body.position.z), new Vector3(want.x, 0f, want.z));
                                if (off > worstOff) { worstOff = off; worstAt = rider.body.position; }
                                if (off > 1.2f) { farSteps++; farTime += ObstacleClock.Now - lastClock; }
                            }
                            lastClock = ObstacleClock.Now;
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
                            // The rider is judged when it is let go; the drone pictures go on to the trip's end (what was broken, behind).
                            if (rider != null && (!flights.IsCarrying(rider) && tau > flights.FirstHoverAt(route) + 2f || tau > total + 1f))
                            {
                                var exit = section.ExitWorld.position;
                                float left = Vector3.Distance(rider.body.position, exit);
                                bool there = tau >= total * .5f && left < 8f;
                                string tag = section.Id + (flights.Routes.Count > 1 ? " way " + route : "");
                                Check("C1 " + tag + " carried to the exit", there,
                                      $"let go at {F(tau)} s of {F(total)} s, {F(left)} m from the exit, at {Vs(rider.body.position)}");
                                bool kept = worstOff < 1.5f && farTime < 1.0;
                                Check("C2 " + tag + " kept on the leg", kept,
                                      $"worst {F(worstOff)} m off at {Vs(worstAt)}, {F(farTime)} s over 1.2 m ({farSteps} of {steps} editor updates), {rider.Hits} bumps (not its eagle's legs)");
                                if (!there || !kept)
                                {
                                    Log("        bumped (last): " + (rider.Bumped.Count == 0 ? "nothing" : string.Join(" | ", rider.Bumped)));
                                    Log("        around where it was let go: " + Around(rider.body.position));
                                    Log("        around the worst point: " + Around(worstAt));
                                }
                                Object.Destroy(rider.gameObject);
                                rider = null;
                            }
                            if (rider == null && (drone >= Drones || tau > total + 1f))
                            {
                                route++;
                                stage = route < flights.Routes.Count ? 4 : 5;
                            }
                            return;
                        }
                    case 4:   // the next way: the first trip that has not reached its entry hover yet
                        round = (long)Math.Floor((ObstacleClock.Now - flights.TripStartsAt(0)) / CourseEagleFlights.Period) + 1;
                        stage = 2;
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

        static void Next()
        {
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
                Log($"      way{tag}: {F(way.Length)} m, stops {way.Stops.Count}, checkpoints flown past {way.Skipped}, legs not found {way.Unplanned}, " +
                    $"broken through {way.Smashes.Count}, a trip {F(flights.TripSeconds(r))} s");
                foreach (var stop in way.Stops) Log($"        stop {stop.name} at {F(stop.s)} m {Vs(stop.hover)}");
                foreach (var note in way.Notes) Log("        - " + note);
                Check("W1 " + section.Id + tag + " every leg found", way.Unplanned == 0, way.Unplanned + " not found");
                json.Append(json.Length == 0 ? "[" : ",").Append("{\"id\":\"").Append(section.Id).Append("\",\"name\":\"").Append(section.DisplayName)
                    .Append("\",\"team\":").Append(way.Team).Append(",\"length\":").Append(F(way.Length)).Append(",\"seconds\":").Append(F(flights.TripSeconds(r)))
                    .Append(",\"skipped\":").Append(way.Skipped).Append(",\"unplanned\":").Append(way.Unplanned).Append(",\"smashes\":").Append(way.Smashes.Count)
                    .Append(",\"points\":[");
                var local = new List<string>();
                foreach (var p in flights.TripPoints(r)) { var l = section.transform.InverseTransformPoint(p); local.Add("[" + F(l.x) + "," + F(l.y) + "," + F(l.z) + "]"); }
                json.Append(string.Join(",", local)).Append("],\"stops\":[");
                var stops = new List<string>();
                foreach (var stop in way.Stops) { var l = section.transform.InverseTransformPoint(stop.hover); stops.Add("{\"name\":\"" + stop.name + "\",\"at\":[" + F(l.x) + "," + F(l.y) + "," + F(l.z) + "]}"); }
                json.Append(string.Join(",", stops)).Append("]}");
                r++;
            }
            Above();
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
                var pts = flights.TripPoints(r);
                Color c = r == 0 ? new Color(.1f, .85f, 1f) : new Color(1f, .45f, .1f);
                lines.Add(Line(pts, c, 1.1f));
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
                foreach (var p in flights.TripPoints(r))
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
            var line = Line(flights.TripPoints(route), new Color(.1f, .85f, 1f), .12f);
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

        static void Shot(string name, int width, int height)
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
                Log("      picture " + name + ".jpg");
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
            Time.timeScale = 1f;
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
