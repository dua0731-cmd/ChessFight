using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // 12-16 (the user: "나이트 마구간 왕궁 주방 시계탑 연무뜰 벽이랑 기물이 가까울 때 카메라가 뚫리는 것 조사 하고 뚫리는 부분이 있으면
    // 고쳐"; recorded under each map's own R: R1072 stables, R1080 flag drill yard, R1097 kitchen, R1098 clock tower): where the
    // follow camera (OrbitCamera) ends up so close to a drawn model that the screen cuts into it, or inside it, so the player
    // sees through the wall. The camera only stops at colliders; the models carry none (the grey boxes under them keep the
    // builder's colliders and stop drawing), so wherever a model stands proud of its grey box, or stands where no grey box is,
    // the camera can come up to it or into it.
    //
    // In Play (the models are laid on only then), each map's section is placed in an empty scene, and once its dressing is
    // in, every place a piece can stand (0.5 m grid, floors with room for a pawn, in floor areas wider than a wall top) is
    // looked at from 48 camera turns (12 yaws x 4 pitches) with the camera's own arithmetic (CameraPose below = OrbitCamera's
    // LateUpdate, steady state, no pawn colliders). For each pose: does a drawn triangle lie between the eye and the near
    // plane (9 rays across the screen: "near"), or is the first face straight ahead a back face (the eye inside a model or
    // behind a one-sided wall: "inside")? Drawn triangles are queried as mesh colliders in a physics scene of their own, so
    // nothing of the game's physics changes. The poses are grouped per model and metre, the largest groups pictured from the
    // pose itself (the camera's near plane, a red stand-in where the piece is). Nothing is judged, nothing in the project
    // changes. Run it on the copy (Tools/Run-CameraClip.ps1), never in the user's open Editor.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.PawnRushCameraClip.RunBatch
    //         -logFile <file> [-ccMaps KnightStables,RoyalKitchen] [-ccPictures 10] [-ccCell 0.5] [-ccOld] [-ccNoBlockers]
    //         [-ccWhole] [-ccPull]
    // -ccOld: the camera before 12-16 (near plane always 0.3 m, the eye at least 0.3 m back, the aim point not stopped at a
    // wall), to compare. -ccNoBlockers: CameraBlockers' camera-only shells left out (the state before this fix).
    // -ccCell: metres between the places looked from (a large open map: 1).
    // -ccWhole: whole models as shells where a map takes only what stands out of its grey boxes (CameraShells.OnlyOut), to compare.
    // -ccPull: every pose without and with the shells as well: how much nearer they bring the camera and at which model, and how
    // often its distance jumps between two places side by side (<map>_pull.txt) - a count of see-through poses does not show that.
    // Results: Logs/CameraClip/<map>.txt / .csv / *.png and clip.txt (the summary).
    [InitializeOnLoad]
    public static class PawnRushCameraClip
    {
        const string ActiveKey = "ChessFight.CameraClip.Play", ExitKey = "ChessFight.CameraClip.Exit", MapsKey = "ChessFight.CameraClip.Maps",
                     PicturesKey = "ChessFight.CameraClip.Pictures", OldKey = "ChessFight.CameraClip.Old", NoBlockKey = "ChessFight.CameraClip.NoBlockers",
                     CellKey = "ChessFight.CameraClip.Cell", WholeKey = "ChessFight.CameraClip.Whole", PullKey = "ChessFight.CameraClip.Pull";
        const string Folder = "Logs/CameraClip", Report = "clip.txt";
        const double Limit = 1500.0;
        const int Width = 1280, Height = 720;
        const float Hips = .35f, LookHeight = .6f, Shoulder = .45f, Radius = .2f, Reach = 6f, BaseNear = .3f, Fov = 60f, Aspect = 16f / 9f;
        static readonly float[] Pitches = { -20f, 10f, 35f, 60f };
        const int Yaws = 12;

        struct MapInfo
        {
            public string name, prefab;
            public bool asked;   // scanned only when -ccMaps names it: a large map would take the run past its limit
            public MapInfo(string n, string p, bool onlyAsked = false) { name = n; prefab = p; asked = onlyAsked; }
        }

        static readonly MapInfo[] AllMaps =
        {
            new MapInfo("KnightStables", KnightStablesValidation.SectionPrefab),
            new MapInfo("FlagDrillYard", FlagDrillYardValidation.SectionPrefab),
            new MapInfo("RoyalKitchen", RoyalKitchenValidation.SectionPrefab),
            new MapInfo("RoyalClockTower", RoyalClockTowerValidation.SectionPrefab),
            // the user, the same day: "왕실 초상화 회랑도 진행 하긴 했지만 이 맵도 점검해" (R1083)
            new MapInfo("PortraitGallery", PortraitGalleryValidation.SectionPrefab),
            new MapInfo("RookRampart", RookRampartValidation.SectionPrefab, true),   // R1153 (12-25)
            new MapInfo("RoyalWardrobe", RoyalWardrobeValidation.SectionPrefab, true),   // R1154 (12-26)
        };

        static readonly List<MapInfo> todo = new List<MapInfo>();
        static int mapAt, frames, pictures;
        static GameObject placed;
        static double began, placedAt;
        static bool old, noBlockers, whole, pull;
        static float cellSize = .5f;
        static Camera camera;

        static PawnRushCameraClip()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        static string F(float v, string format = "0.00") => v.ToString(format, CultureInfo.InvariantCulture);
        static string V3(Vector3 v) => "(" + F(v.x) + " " + F(v.y) + " " + F(v.z) + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[CameraClip] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Camera Through Walls - four new maps (Play)", false, 230)]
        public static void RunMenu() => Run("", 10, false, false, .5f, false, false);

        public static void RunBatch()
        {
            string maps = "";
            int count = 10;
            float cell = .5f;
            bool o = false, nb = false, w = false, pl = false;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-ccMaps" && i + 1 < args.Length) maps = args[i + 1];
                if (args[i] == "-ccPictures" && i + 1 < args.Length) int.TryParse(args[i + 1], out count);
                if (args[i] == "-ccCell" && i + 1 < args.Length && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float c)) cell = Mathf.Clamp(c, .25f, 4f);
                if (args[i] == "-ccOld") o = true;
                if (args[i] == "-ccNoBlockers") nb = true;
                if (args[i] == "-ccWhole") w = true;
                if (args[i] == "-ccPull") pl = true;
            }
            Run(maps, count, o, nb, cell, w, pl);
        }

        static void Run(string maps, int count, bool o, bool nb, float cell, bool w, bool pl)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), "\nCamera through walls (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) +
                "), offline, nobody in it. Maps: " + (string.IsNullOrWhiteSpace(maps) ? "all four" : maps) + (o ? ", the camera before 12-16 (-ccOld)" : "") +
                (nb ? ", no camera blockers (-ccNoBlockers)" : "") + (w ? ", whole models as shells (-ccWhole)" : "") + ", every " + F(cell) + " m\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(MapsKey, maps ?? "");
            SessionState.SetInt(PicturesKey, count);
            SessionState.SetFloat(CellKey, cell);
            SessionState.SetBool(OldKey, o);
            SessionState.SetBool(NoBlockKey, nb);
            SessionState.SetBool(WholeKey, w);
            SessionState.SetBool(PullKey, pl);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                var tokens = SessionState.GetString(MapsKey, "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                todo.Clear();
                foreach (var m in AllMaps)
                    if (tokens.Length == 0 ? !m.asked : tokens.Any(t => m.name.StartsWith(t, StringComparison.OrdinalIgnoreCase))) todo.Add(m);
                pictures = SessionState.GetInt(PicturesKey, 10);
                cellSize = SessionState.GetFloat(CellKey, .5f);
                old = SessionState.GetBool(OldKey, false);
                noBlockers = SessionState.GetBool(NoBlockKey, false);
                CameraSolids.Enabled = !noBlockers;
                CameraShells.Whole = whole = SessionState.GetBool(WholeKey, false);
                pull = SessionState.GetBool(PullKey, false);
                mapAt = 0; frames = 0; placed = null; camera = null;
                began = EditorApplication.timeSinceStartup;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (camera == null) Stage();
                if (mapAt >= todo.Count) { Stop(); return; }
                var map = todo[mapAt];
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(map.prefab);
                    if (prefab == null) throw new InvalidOperationException("no prefab at " + map.prefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    frames = 0;
                    return;
                }
                frames++;
                if (frames < 30 || Time.timeAsDouble - placedAt < 3.0 || !DressingDone(placed)) return;
                if (Time.timeAsDouble - placedAt < 4.0) return;   // a moment more for anything the dressing spreads over frames
                CameraSolids.Sync();   // drops the shells of the map before (the scan has no camera calling it)
                Physics.SyncTransforms();
                Scan(map.name, placed);
                Object.Destroy(placed);
                placed = null;
                mapAt++;
            }
            catch (Exception e)
            {
                Log("FAIL  " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Stop();
            }
        }

        // the map's dressing has its z-fighting pushes in (each Dressing's ZFixDone; the stables have none to wait for)
        static bool DressingDone(GameObject root)
        {
            foreach (var shells in root.GetComponentsInChildren<CameraShells>(true)) if (!shells.Done) return false;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || !mb.GetType().Name.EndsWith("Dressing", StringComparison.Ordinal)) continue;
                var p = mb.GetType().GetProperty("ZFixDone");
                if (p != null && p.GetValue(mb) is bool done && !done) return false;
            }
            return true;
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            CameraSolids.Enabled = true;
            CameraShells.Whole = false;
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            Log("done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Stage()
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Clip sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Clip camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 800f;
            camera.enabled = false;
            var lamp = new GameObject("Clip lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 25f; lamp.intensity = 1.2f; lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(camera.transform, false);
            lamp.transform.localPosition = new Vector3(0f, .5f, -.5f);
        }

        // ---- the camera's arithmetic (OrbitCamera.LateUpdate, steady state: shown = allowed) ----

        struct Pose
        {
            public Vector3 body, pivot, eye;
            public Quaternion rot;
            public float near, yaw, pitch;
        }

        static readonly RaycastHit[] hits = new RaycastHit[32];
        static readonly Collider[] found = new Collider[16];

        static float Free(Vector3 from, Vector3 dir, float reach)
        {
            float allowed = reach;
            int n = Physics.SphereCastNonAlloc(from, Radius, dir, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || CameraSeeThrough.Skips(h.collider)) continue;
                allowed = Mathf.Min(allowed, h.distance);
            }
            return CameraSolids.Free(from, Radius, dir, allowed);
        }

        static bool Behind(PhysicsScene visual, Vector3 from, Vector3 dir, out RaycastHit hit) =>
            visual.Raycast(from, dir, out hit, 40f, ~0, QueryTriggerInteraction.Ignore) && Vector3.Dot(hit.normal, dir) > .05f;

        static Vector3 Leg(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return to;
            d /= length;
            // R1127 ②: the game's own sweep (thin things standing free are looked past, CameraThin)
            float free = OrbitCamera.Free(from, d, length, Radius, null, hits);
            return from + d * (free < length ? Mathf.Max(0f, free - .05f) : length);
        }

        static float NearFor(Vector3 eye)
        {
            float h = BaseNear * Mathf.Tan(Fov * .5f * Mathf.Deg2Rad), corner = Mathf.Sqrt(BaseNear * BaseNear + h * h * (1f + Aspect * Aspect));
            int n = Physics.OverlapSphereNonAlloc(eye, corner, found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!CameraSeeThrough.Skips(found[i])) return Mathf.Min(BaseNear, .1f);
            return CameraSolids.Touches(eye, corner) ? Mathf.Min(BaseNear, .1f) : BaseNear;
        }

        static Pose CameraPose(Vector3 floor, float yaw, float pitch)
        {
            var p = new Pose { yaw = yaw, pitch = pitch, rot = Quaternion.Euler(pitch, yaw, 0f) };
            p.body = floor + Vector3.up * Hips;
            Vector3 focus = p.body + Vector3.up * LookHeight, side = p.rot * Vector3.right * Shoulder, back = p.rot * Vector3.back;
            if (old)
            {
                p.pivot = focus + side;
                float allowed = Free(p.pivot, back, Reach);
                p.eye = p.pivot + back * Mathf.Max(.3f, allowed);
                p.near = BaseNear;
            }
            else
            {
                Vector3 head = Leg(p.body, focus);
                p.pivot = Leg(head, head + side);
                // R1127 ②: where the game's camera comes to rest (OrbitCamera.Rest: thin things looked past, the lens not
                // left in one); the old arithmetic above stays as it was, for the comparison
                float allowed = OrbitCamera.Rest(p.pivot, back, Reach, Radius, null, hits, found, p.body, p.rot * Vector3.right);
                p.eye = p.pivot + back * allowed;
                p.near = NearFor(p.eye);
            }
            return p;
        }

        // ---- the scan ----

        // For a film of a run (BotRunFilm): how far from a body the follow camera comes to rest, with the camera-only shells and without
        // them, and the first things its sweep touches on the way back, nearest first ("shell" before a shell's model).
        internal static (float with, float without, string touched) Rests(Vector3 body, float yaw, float pitch, Transform own)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back, right = rot * Vector3.right, from = body;
            float Rest()
            {
                from = OrbitCamera.Pivot(body, body + Vector3.up * LookHeight, right * Shoulder, Radius, own, hits);
                return Vector3.Distance(from + back * OrbitCamera.Rest(from, back, Reach, Radius, own, hits, found, body, right), body);
            }
            bool on = CameraSolids.Enabled;
            CameraSolids.Enabled = false;
            float without = Rest();
            CameraSolids.Enabled = on;
            float with = Rest();
            return (with, without, Touched(from, back, own));
        }

        // The same from where the game's camera is really pulled back in this frame (`pivot`: its aim point trails the body and is cut short by
        // what stands round it): how far back it may stand, what the sweep touches and, if that is not all the way, what is wrong with the
        // furthest spot.
        internal static (float allowed, string touched, string why) RestsFrom(Vector3 pivot, Vector3 body, float yaw, float pitch, Transform own)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back, right = rot * Vector3.right, eye = pivot + back * Reach;
            float allowed = OrbitCamera.Rest(pivot, back, Reach, Radius, own, hits, found, body, right);
            return (allowed, Touched(pivot, back, own), allowed > Reach - .3f ? "" : CameraSight.Fault(pivot, eye, Radius, body, right, own, found));
        }

        // Why the camera may not stand where it stood, in words: what is wrong with each of ten spots along its boom, and what a line over
        // the whole boom meets on the way out and on the way back (each face it goes in at).
        internal static string Spots(Vector3 pivot, Vector3 body, float yaw, float pitch, Transform own)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back, right = rot * Vector3.right;
            var spots = new List<string>();
            for (int i = 10; i > 0; i--)
            {
                float d = Reach * i / 10f;
                string fault = CameraSight.Fault(pivot, pivot + back * d, Radius, body, right, own, found);
                spots.Add(F(d) + " " + (fault == "" ? "good" : fault));
            }
            return string.Join(", ", spots) + "; out: " + Met(pivot, back, own) + "; back: " + Met(pivot + back * Reach, -back, own);
        }

        static string Met(Vector3 from, Vector3 dir, Transform own)
        {
            var met = new List<(float at, string what)>();
            foreach (var hit in Physics.RaycastAll(from, dir, Reach, ~0, QueryTriggerInteraction.Ignore))
                if (OrbitCamera.Stops(hit.collider, own)) met.Add((hit.distance, hit.collider.name));
            int n = CameraSolids.All(from, dir, Reach, hits);
            for (int i = 0; i < n; i++)
            {
                var of = CameraSolids.SourceOf(hits[i].collider);
                met.Add((hits[i].distance, "shell " + (of != null ? of.name : "?")));
            }
            return met.Count == 0 ? "nothing" : string.Join(" / ", met.OrderBy(t => t.at).Select(t => t.what + " " + F(t.at)));
        }

        // The first things a sweep of the camera's ball touches, nearest first ("shell" before a shell's model).
        static string Touched(Vector3 from, Vector3 dir, Transform own)
        {
            var touched = new List<(float at, string what)>();
            int n = Physics.SphereCastNonAlloc(from, Radius, dir, hits, Reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].distance > 0f && OrbitCamera.Stops(hits[i].collider, own)) touched.Add((hits[i].distance, hits[i].collider.name));
            n = CameraSolids.All(from, dir, Reach, hits);
            for (int i = 0; i < n; i++)
            {
                var of = CameraSolids.SourceOf(hits[i].collider);
                touched.Add((hits[i].distance, "shell " + (of != null ? of.name : "?")));
            }
            return string.Join(" / ", touched.OrderBy(t => t.at).Take(3).Select(t => t.what + " " + F(t.at)));
        }

        sealed class Group
        {
            public int renderer, count, near, inside;
            public Vector3 sum;
            public Pose pose;
            public float poseDistance = float.MaxValue, proud = -1f;
            public string kind, cause;
        }

        // What a pose that sees through is (12-16): "camera" - the camera went up to or into a wall or a model (what the
        // shells are for); "piece" - the piece itself stands inside a drawn model (the model wider than its collider where
        // pieces go: the camera starts inside it, nothing on the camera's side helps); "pass" - a model the camera is meant
        // to pass through (fire, water, cloth, flags, people: CameraShells.PassThrough).
        // "gap" - the first face ahead is a back face though the eye is in the open: a hole or joint between two models
        // (a model's own seam, seen from anywhere there - not the camera's).
        static readonly string[] Causes = { "camera", "piece", "pass", "gap" };

        // whether a point is inside a drawn model: of six rays from it, four or more meet a face from behind first
        static bool InsideDrawn(PhysicsScene visual, Vector3 at)
        {
            int behind = 0;
            foreach (var d in Six)
                if (visual.Raycast(at, d, out var h, 3f, ~0, QueryTriggerInteraction.Ignore) && Vector3.Dot(h.normal, d) > 0f) behind++;
            return behind >= 4;
        }

        static readonly Vector3[] Six = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

        static void Scan(string name, GameObject root)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var content = root.transform.Find("Content") ?? root.transform;
            // the solid colliders of the section, and its box
            var solids = root.GetComponentsInChildren<Collider>(false).Where(c => c.enabled && !c.isTrigger).ToList();
            if (solids.Count == 0) { Log(name + ": no colliders"); return; }
            var box = solids[0].bounds;
            foreach (var c in solids) box.Encapsulate(c.bounds);

            // the drawn triangles as mesh colliders in a physics scene of their own
            var drawn = Drawn(root);
            var scene = SceneManager.CreateScene("CameraClip " + name, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var visual = scene.GetPhysicsScene();
            var ids = new Dictionary<Collider, int>();
            var baked = new List<Mesh>();
            for (int i = 0; i < drawn.Count; i++)
            {
                var (r, mesh, isBaked) = drawn[i];
                if (isBaked) baked.Add(mesh);
                var go = new GameObject(i.ToString(CultureInfo.InvariantCulture));
                SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                go.transform.localScale = isBaked ? Vector3.one : r.transform.lossyScale;
                try
                {
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    ids[mc] = i;
                }
                catch (Exception) { }
            }
            Physics.SyncTransforms();
            var pass = new bool[drawn.Count];
            for (int i = 0; i < drawn.Count; i++) pass[i] = CameraShells.PassThrough(drawn[i].r, content);
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;

            // where a piece can stand
            var cells = Cells(root.transform, box);
            int poses = 0, nearCount = 0, insideCount = 0;
            var byCause = new Dictionary<string, int> { { "camera", 0 }, { "piece", 0 }, { "pass", 0 }, { "gap", 0 } };
            var groups = new Dictionary<(int, int, int, int), Group>();
            float tanY = Mathf.Tan(Fov * .5f * Mathf.Deg2Rad), tanX = tanY * Aspect;
            try
            {
                foreach (var cell in cells)
                {
                    bool pieceInside = InsideDrawn(visual, cell + Vector3.up * Hips);
                    for (int yi = 0; yi < Yaws; yi++)
                        foreach (float pitch in Pitches)
                        {
                            // (12-25: the camera asks the game's physics as in a match - with back faces met too, as the queries
                            // on the drawn triangles below need them, CameraSight never took a spot for one inside a model)
                            Physics.queriesHitBackfaces = backfaces;
                            var pose = CameraPose(cell, yi * 360f / Yaws, pitch);
                            Physics.queriesHitBackfaces = true;
                            poses++;
                            Vector3 fwd = pose.rot * Vector3.forward, right = pose.rot * Vector3.right, up = pose.rot * Vector3.up;
                            // 1) a drawn face between the eye and the near plane (9 rays across the screen)
                            bool hitNear = false;
                            RaycastHit best = default;
                            float bestT = float.MaxValue;
                            for (int sx = -1; sx <= 1 && !hitNear; sx++)
                                for (int sy = -1; sy <= 1; sy++)
                                {
                                    Vector3 onPlane = pose.near * (fwd + right * (sx * tanX) + up * (sy * tanY));
                                    float length = onPlane.magnitude;
                                    if (visual.Raycast(pose.eye, onPlane / length, out var h, length, ~0, QueryTriggerInteraction.Ignore))
                                    {
                                        hitNear = true;
                                        if (h.distance < bestT) { bestT = h.distance; best = h; }
                                    }
                                }
                            string kind = null;
                            if (hitNear) { kind = "near"; nearCount++; }
                            else if (Behind(visual, pose.eye, fwd, out var ahead)
                                     && Behind(visual, pose.eye + right * .03f, fwd, out _) && Behind(visual, pose.eye + up * .03f, fwd, out _))
                            {
                                // 2) the first face ahead seen from behind (three rays 3 cm apart all agree - one alone slips
                                // through a joint): the eye inside a model (four of six rays from it meet faces from behind), or
                                // else a gap between two models the view goes through, wherever the camera stands ("gap")
                                kind = InsideDrawn(visual, pose.eye) ? "inside" : "gap";
                                if (kind == "inside") insideCount++;
                                best = ahead;
                            }
                            if (kind == null || !ids.TryGetValue(best.collider, out int ri)) continue;
                            string cause = pass[ri] ? "pass" : kind == "gap" ? "gap" : pieceInside ? "piece" : "camera";
                            byCause[cause]++;
                            Vector3 local = content.InverseTransformPoint(best.point);
                            var key = (ri, Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y), Mathf.FloorToInt(local.z) * 4 + Array.IndexOf(Causes, cause));
                            if (!groups.TryGetValue(key, out var g)) groups[key] = g = new Group { renderer = ri, kind = kind, cause = cause };
                            g.count++;
                            if (kind == "near") g.near++; else if (kind == "inside") g.inside++;
                            g.sum += best.point;
                            // the group's picture: the pose with the piece nearest the wall
                            float d = Vector3.Distance(pose.body, best.point);
                            if (d < g.poseDistance) { g.poseDistance = d; g.pose = pose; }
                        }
                }

                foreach (var g in groups.Values) g.proud = Proud(g.sum / g.count, root.transform);
                var sorted = groups.Values.OrderBy(g => Array.IndexOf(Causes, g.cause)).ThenByDescending(g => g.count).ToList();
                var text = new StringBuilder();
                var csv = new StringBuilder("cause,poses,near,inside,x,y,z,proud_m,model,eye_x,eye_y,eye_z,piece_x,piece_y,piece_z,yaw,pitch\n");
                string head = name + ": " + cells.Count + " places a piece can stand, " + poses + " camera poses, " + drawn.Count + " drawn meshes, " + (CameraSolids.Enabled ? CameraSolids.Count : 0) + " camera shells (" + root.GetComponentsInChildren<CameraShells>(true).Sum(c => c.Triangles).ToString("N0", CultureInfo.InvariantCulture) + " triangles, " + root.GetComponentsInChildren<CameraShells>(true).Sum(c => c.Flush) + " models left out lying on their grey boxes); " +
                              "poses that see through: " + (nearCount + insideCount) + " (" + F(100f * (nearCount + insideCount) / Mathf.Max(1, poses), "0.00") + " %, gaps aside) - near plane in a model " +
                              nearCount + ", eye inside / behind a model " + insideCount + "; by cause: the camera " + byCause["camera"] + " (" +
                              F(100f * byCause["camera"] / Mathf.Max(1, poses), "0.00") + " %), the piece inside a model " + byCause["piece"] + ", meant to pass through (fire, water, cloth, people) " +
                              byCause["pass"] + ", a gap between models " + byCause["gap"] + "; " + sorted.Count + " groups (model x metre), " +
                              F((float)watch.Elapsed.TotalSeconds, "0.0") + " s";
                text.AppendLine(head);
                text.AppendLine("cause | poses | near | inside | where (section x y z) | proud m (from the nearest collider; -1: none within 1 m) | model");
                foreach (var g in sorted)
                {
                    var at = content.InverseTransformPoint(g.sum / g.count);
                    string model = PathOf(drawn[g.renderer].r.transform, root.transform);
                    text.AppendLine(g.cause.PadRight(6) + " | " + g.count.ToString().PadLeft(5) + " | " + g.near.ToString().PadLeft(4) + " | " + g.inside.ToString().PadLeft(6) + " | " + V3(at) + " | " + F(g.proud) + " | " + model);
                    Vector3 e = content.InverseTransformPoint(g.pose.eye), b = content.InverseTransformPoint(g.pose.body);
                    csv.AppendLine(string.Join(",", g.cause, g.count, g.near, g.inside, F(at.x), F(at.y), F(at.z), F(g.proud), "\"" + model + "\"",
                        F(e.x), F(e.y), F(e.z), F(b.x), F(b.y), F(b.z), F(g.pose.yaw, "0"), F(g.pose.pitch, "0")));
                }
                string suffix = (old ? "_old" : "") + (noBlockers ? "_noblock" : "") + (whole ? "_whole" : "");
                File.WriteAllText(Path.Combine(Folder, name + suffix + ".txt"), text.ToString());
                File.WriteAllText(Path.Combine(Folder, name + suffix + ".csv"), csv.ToString());
                Log(head);

                // pictures of the largest groups, from the pose itself
                Physics.queriesHitBackfaces = backfaces;
                if (pull && !noBlockers && !old) Pull(name + suffix, cells, content, root.transform);
                // the camera's own first, then two of a piece inside a model
                var shown = sorted.Where(g => g.cause == "camera").Take(pictures).Concat(sorted.Where(g => g.cause == "piece").Take(2)).ToList();
                for (int i = 0; i < shown.Count; i++)
                {
                    var g = shown[i];
                    var at = content.InverseTransformPoint(g.sum / g.count);
                    string file = name + suffix + "_" + (i + 1).ToString("00") + "_" + g.cause + "_" + g.kind + "_" + Mathf.RoundToInt(at.x) + "_" + Mathf.RoundToInt(at.y) + "_" + Mathf.RoundToInt(at.z);
                    Picture(g.pose, file);
                    Log("      picture " + file + ".png - " + g.count + " poses, " + PathOf(drawn[g.renderer].r.transform, root.transform));
                }

                // the same places as the run without the shells (-ccNoBlockers, its pictures 01 ..): the camera's top groups
                // there, from the same piece and turn, now - pairs to compare (<map>_after_01.png next to <map>_noblock_01_*.png)
                string before = Path.Combine(Folder, name + "_noblock.csv");
                if (!noBlockers && !old && File.Exists(before))
                {
                    int k = 0;
                    foreach (var line in File.ReadAllLines(before).Skip(1))
                    {
                        var c = Columns(line);
                        if (c.Count < 17 || c[0] != "camera") continue;
                        if (++k > Mathf.Min(4, pictures)) break;
                        float P(int i) => float.Parse(c[i], CultureInfo.InvariantCulture);
                        Vector3 floor = content.TransformPoint(new Vector3(P(12), P(13), P(14))) - Vector3.up * Hips;
                        // the same piece and turn without the shells and with them, in this run
                        CameraSolids.Enabled = false;
                        var was = CameraPose(floor, P(15), P(16));
                        CameraSolids.Enabled = true;
                        var pose = CameraPose(floor, P(15), P(16));
                        string file = name + suffix + "_pair_" + k.ToString("00");
                        Picture(was, file + "_before");
                        Picture(pose, file + "_after");
                        Log("      pictures " + file + "_before / _after.png - " + c[8] + " (before: eye " + F(Vector3.Distance(was.eye, was.pivot)) +
                            " m back, near " + F(was.near) + "; after: " + F(Vector3.Distance(pose.eye, pose.pivot)) + " m, near " + F(pose.near) + ")");
                    }
                }
            }
            finally
            {
                Physics.queriesHitBackfaces = backfaces;
                SceneManager.UnloadSceneAsync(scene);
                foreach (var m in baked) Object.Destroy(m);
            }
        }

        // R1153 (-ccPull): what the camera-only shells do to where the camera stands. Every pose without them and with them; what
        // brings it in (the first shell between the aim point and where it stood) and how often its distance jumps from one
        // place to the next, seen the same way ("급격한 줌인 줌아웃", R1127) - with the shells it must not jump more than without.
        static void Pull(string file, List<Vector3> cells, Transform content, Transform root)
        {
            const float Nearer = .3f, Jump = 1.5f;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int turns = Yaws * Pitches.Length;
            float[] without = new float[cells.Count * turns], with = new float[cells.Count * turns];
            var by = new Dictionary<string, (int n, float sum, float most, Vector3 at)>();
            var met = new RaycastHit[32];
            var own = new (int nearer, float sum, string by, int pairs, int without, int with, int touching, int inside, int hidden)[cells.Count];   // each place's own, for the table
            int nearer = 0, touching = 0, inside = 0, hidden = 0;   // and why it may not stand where it stood: a shell at the eye, the eye in one, the piece hidden
            double sumWithout = 0, sumWith = 0, sumNearer = 0;
            var judged = new Judged();
            for (int c = 0; c < cells.Count; c++)
                for (int k = 0; k < turns; k++)
                {
                    float yaw = k / Pitches.Length * 360f / Yaws, pitch = Pitches[k % Pitches.Length];
                    CameraSolids.Enabled = false;
                    var bare = CameraPose(cells[c], yaw, pitch);
                    Judge(bare.pivot, bare.rot * Vector3.back, ref judged);
                    CameraSolids.Enabled = true;
                    var pose = CameraPose(cells[c], yaw, pitch);
                    float a = Vector3.Distance(bare.eye, bare.pivot), b = Vector3.Distance(pose.eye, pose.pivot);
                    without[c * turns + k] = a;
                    with[c * turns + k] = b;
                    sumWithout += a;
                    sumWith += b;
                    if (b > a - Nearer) continue;
                    nearer++;
                    sumNearer += a - b;
                    Vector3 line = bare.eye - pose.pivot;
                    string what = "(no shell on the line)";
                    int n = line.sqrMagnitude > 1e-4f ? CameraSolids.All(pose.pivot, line.normalized, line.magnitude + Radius, met) : 0;
                    float first = float.MaxValue;
                    for (int i = 0; i < n; i++)
                        if (met[i].distance < first) { first = met[i].distance; var of = CameraSolids.SourceOf(met[i].collider); what = of != null ? PathOf(of, root) : "?"; }
                    by.TryGetValue(what, out var g);
                    if (a - b > g.most) { g.most = a - b; g.at = content.InverseTransformPoint(cells[c]); }
                    by[what] = (g.n + 1, g.sum + a - b, g.most, g.at);
                    own[c].nearer++;
                    own[c].sum += a - b;
                    own[c].by = what;
                    if (CameraSolids.Touches(bare.eye, Radius)) { touching++; own[c].touching++; }
                    else if (CameraSight.Inside(pose.pivot, bare.eye, null) != 0) { inside++; own[c].inside++; }
                    else if (!CameraSight.Shown(bare.eye, bare.body, bare.rot * Vector3.right, CameraSight.SeenEnough, null)) { hidden++; own[c].hidden++; }
                }
            CameraSolids.Enabled = true;
            // the next place along x and along z, on the same floor
            (int, int) Key(Vector3 p) => (Mathf.RoundToInt(p.x / cellSize), Mathf.RoundToInt(p.z / cellSize));
            var places = new Dictionary<(int, int), List<int>>();
            for (int c = 0; c < cells.Count; c++)
            {
                if (!places.TryGetValue(Key(cells[c]), out var list)) places[Key(cells[c])] = list = new List<int>();
                list.Add(c);
            }
            long pairs = 0, jumpsWithout = 0, jumpsWith = 0;
            for (int c = 0; c < cells.Count; c++)
            {
                var (x, z) = Key(cells[c]);
                foreach (var next in new[] { (x + 1, z), (x, z + 1) })
                {
                    if (!places.TryGetValue(next, out var list)) continue;
                    foreach (int d in list)
                    {
                        if (Mathf.Abs(cells[d].y - cells[c].y) > .4f) continue;
                        for (int k = 0; k < turns; k++)
                        {
                            pairs++;
                            own[c].pairs++;
                            if (Mathf.Abs(without[c * turns + k] - without[d * turns + k]) > Jump) { jumpsWithout++; own[c].without++; }
                            if (Mathf.Abs(with[c * turns + k] - with[d * turns + k]) > Jump) { jumpsWith++; own[c].with++; }
                        }
                        break;
                    }
                }
            }
            int poses = Mathf.Max(1, without.Length);
            var text = new StringBuilder();
            string head = file + ", where the camera stands: " + F((float)(sumWithout / poses)) + " m off without the shells, " + F((float)(sumWith / poses)) + " m with them; nearer by over " +
                          F(Nearer) + " m in " + nearer + " of " + poses + " poses (" + F(100f * nearer / poses) + " %, by " + F((float)(sumNearer / Mathf.Max(1, nearer))) +
                          " m each; where it stood a shell is at the eye " + touching + ", the eye is in one " + inside + ", the piece is hidden " + hidden + "); jumps of over " + F(Jump) + " m between two places " + F(cellSize) + " m apart: " + F(100f * jumpsWithout / Mathf.Max(1, pairs)) + " % without, " +
                          F(100f * jumpsWith / Mathf.Max(1, pairs)) + " % with (" + pairs + " pairs); of " + judged.eyes + " eyes that touch nothing the place's colliders count as inside " + judged.now +
                          " (" + judged.gained + " of them new), " + judged.before + " as counted until 12-26; " + F((float)watch.Elapsed.TotalSeconds, "0.0") + " s";
            text.AppendLine(head);
            text.AppendLine("poses | mean m | most m | the piece there (section x y z) | first shell on the line");
            foreach (var kv in by.OrderByDescending(kv => kv.Value.sum).Take(60))
                text.AppendLine(kv.Value.n.ToString().PadLeft(6) + " | " + F(kv.Value.sum / kv.Value.n) + " | " + F(kv.Value.most) + " | " + V3(kv.Value.at) + " | " + kv.Key);
            File.WriteAllText(Path.Combine(Folder, file + "_pull.txt"), text.ToString());
            // place by place: most places a piece can stand are never run over, so a map's numbers are read along its way
            var table = new StringBuilder("x,y,z,nearer,sum_m,by,pairs,jumps_without,jumps_with,touching,inside,hidden\n");
            for (int c = 0; c < cells.Count; c++)
            {
                var at = content.InverseTransformPoint(cells[c]);
                var p = own[c];
                table.Append(F(at.x)).Append(',').Append(F(at.y)).Append(',').Append(F(at.z)).Append(',').Append(p.nearer).Append(',').Append(F(p.sum)).Append(",\"").Append(p.by)
                     .Append("\",").Append(p.pairs).Append(',').Append(p.without).Append(',').Append(p.with).Append(',').Append(p.touching).Append(',').Append(p.inside).Append(',').Append(p.hidden).Append('\n');
            }
            File.WriteAllText(Path.Combine(Folder, file + "_pull.csv"), table.ToString());
            Log(head);
        }

        // R1153 (12-26): CameraSight.Inside counts each of the place's colliders on its own. Until then it went from face to face with a
        // step in between, and called an eye in the open inside where a line entered two bodies within that step of each other. Both
        // ways here for two eyes on every boom, the camera-only shells off, so that a map shows what the change did to it.
        struct Judged { public int eyes, before, now, gained; }

        static void Judge(Vector3 pivot, Vector3 back, ref Judged judged)
        {
            for (float d = Reach; d > 1f; d -= Reach * .5f)
            {
                Vector3 eye = pivot + back * d;
                if (Physics.CheckSphere(eye, Radius, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool before = Stepped(pivot, eye) != Stepped(eye, pivot), now = CameraSight.Inside(pivot, eye, null) != 0;
                judged.eyes++;
                if (before) judged.before++;
                if (now) judged.now++;
                if (now && !before) judged.gained++;
            }
        }

        static int Stepped(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude, s = 0f;
            d /= length;
            int count = 0;
            for (int i = 0; i < 10 && s < length; i++)
            {
                if (!Physics.Raycast(from + d * s, d, out var hit, length - s, ~0, QueryTriggerInteraction.Ignore)) break;
                if (OrbitCamera.Stops(hit.collider, null)) count++;
                s += hit.distance + .03f;
            }
            return count;
        }

        // the renderers drawn up close: LOD level 0 of every LOD group and everything not in one, switched on, not shadows only
        static List<(Renderer r, Mesh mesh, bool baked)> Drawn(GameObject root)
        {
            var farther = new HashSet<Renderer>();
            foreach (var g in root.GetComponentsInChildren<LODGroup>(false))
            {
                if (!g.enabled) continue;
                var lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null) farther.Add(r);
                if (lods.Length > 0) foreach (var r in lods[0].renderers) if (r != null) farther.Remove(r);
            }
            var list = new List<(Renderer, Mesh, bool)>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || farther.Contains(r) || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) && Usable(mf.sharedMesh)) list.Add((r, mf.sharedMesh, false));
                else if (r is SkinnedMeshRenderer s && Usable(s.sharedMesh))
                {
                    var m = new Mesh();
                    s.BakeMesh(m, true);
                    list.Add((r, m, true));
                }
            }
            return list;
        }

        static bool Usable(Mesh m)
        {
            if (m == null || m.vertexCount < 3) return false;
            for (int i = 0; i < m.subMeshCount; i++) if (m.GetTopology(i) != MeshTopology.Triangles) return false;
            return true;
        }

        // Floors a piece can stand on (up-facing, room for a pawn), every 0.5 m (-ccCell), every storey; then only floor areas with at
        // least 4 cells that have 6 of their 8 neighbours (a wall's top, a beam: none - not a place a piece stands about).
        static List<Vector3> Cells(Transform root, Bounds box)
        {
            var all = new Dictionary<(int, int), List<Vector3>>();
            int nx = Mathf.CeilToInt(box.size.x / cellSize), nz = Mathf.CeilToInt(box.size.z / cellSize);
            for (int i = 0; i <= nx; i++)
                for (int k = 0; k <= nz; k++)
                {
                    float x = box.min.x + i * cellSize, z = box.min.z + k * cellSize, y = box.max.y + 1f;
                    for (int floor = 0; floor < 24; floor++)
                    {
                        if (!Physics.Raycast(new Vector3(x, y, z), Vector3.down, out var h, y - box.min.y + 1f, ~0, QueryTriggerInteraction.Ignore)) break;
                        y = h.point.y - .05f;
                        if (h.normal.y < .7f || !h.collider.transform.IsChildOf(root)) continue;
                        Vector3 f = h.point;
                        if (Physics.CheckCapsule(f + Vector3.up * .3f, f + Vector3.up * .75f, .22f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (!all.TryGetValue((i, k), out var list)) all[(i, k)] = list = new List<Vector3>();
                        list.Add(f);
                    }
                }
            // neighbours: the cell next door with a floor within 0.4 m of height
            bool Has(int i, int k, float y, out Vector3 at)
            {
                at = default;
                if (!all.TryGetValue((i, k), out var list)) return false;
                foreach (var p in list) if (Mathf.Abs(p.y - y) < .4f) { at = p; return true; }
                return false;
            }
            var index = new Dictionary<Vector3, int>();
            var points = new List<(int i, int k, Vector3 p)>();
            foreach (var kv in all) foreach (var p in kv.Value) { index[p] = points.Count; points.Add((kv.Key.Item1, kv.Key.Item2, p)); }
            var parent = Enumerable.Range(0, points.Count).ToArray();
            int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
            var core = new bool[points.Count];
            for (int a = 0; a < points.Count; a++)
            {
                var (i, k, p) = points[a];
                int n = 0;
                for (int di = -1; di <= 1; di++)
                    for (int dk = -1; dk <= 1; dk++)
                    {
                        if (di == 0 && dk == 0) continue;
                        if (!Has(i + di, k + dk, p.y, out var q)) continue;
                        n++;
                        int b = index[q];
                        parent[Find(a)] = Find(b);
                    }
                core[a] = n >= 6;
            }
            var coreCount = new Dictionary<int, int>();
            for (int a = 0; a < points.Count; a++) if (core[a]) { int r = Find(a); coreCount.TryGetValue(r, out int c); coreCount[r] = c + 1; }
            var cells = new List<Vector3>();
            for (int a = 0; a < points.Count; a++)
                if (coreCount.TryGetValue(Find(a), out int c) && c >= 4) cells.Add(points[a].p);
            return cells;
        }

        // how far a point stands out of the nearest collider (0: inside or on one; -1: none within 1 m)
        static float Proud(Vector3 point, Transform root)
        {
            int n = Physics.OverlapSphereNonAlloc(point, 1f, found, ~0, QueryTriggerInteraction.Ignore);
            float best = -1f;
            for (int i = 0; i < n; i++)
            {
                var c = found[i];
                if (c is MeshCollider mc && !mc.convex) { best = best < 0f ? .5f : Mathf.Min(best, .5f); continue; }
                float d = Vector3.Distance(c.ClosestPoint(point), point);
                best = best < 0f ? d : Mathf.Min(best, d);
            }
            return best;
        }

        static void Picture(Pose pose, string file)
        {
            var stand = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(stand.GetComponent<Collider>());
            stand.transform.position = pose.body + Vector3.up * .1f;
            stand.transform.localScale = new Vector3(.5f, .45f, .5f);
            var red = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { color = Color.red };
            if (red.HasProperty("_BaseColor")) red.SetColor("_BaseColor", Color.red);
            stand.GetComponent<Renderer>().sharedMaterial = red;
            camera.transform.SetPositionAndRotation(pose.eye, pose.rot);
            camera.fieldOfView = Fov;
            camera.aspect = Aspect;
            camera.nearClipPlane = pose.near;
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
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
                picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, file + ".png"), picture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(stand);
                Object.DestroyImmediate(red);
            }
        }

        // a CSV line's fields (quoted fields may hold commas)
        static List<string> Columns(string line)
        {
            var list = new List<string>();
            var cur = new StringBuilder();
            bool quoted = false;
            foreach (char ch in line)
            {
                if (ch == '"') quoted = !quoted;
                else if (ch == ',' && !quoted) { list.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(ch);
            }
            list.Add(cur.ToString());
            return list;
        }

        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
