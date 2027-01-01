using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1127 6 (12-22, the user after the merge: "아예 컷오프 기능이 사라졌는데? 메인 브런치 다시 확인해줘"): is the followed
    // pawn's silhouette (CameraSilhouette) really on the screen, where and as big as the hidden pawn, and does it stand
    // out? The first version drew it at a hundredth of its size and nothing had ever looked at the picture. This does: the
    // course prefab test scene in Play as the user opens it, its own pawn and follow camera (OrbitCamera), and in one
    // frame, after the camera is placed and before the frame is drawn (a step put into the player loop there: the
    // silhouette is the frame's own), the camera's view taken
    //   - as the game shows it (post-processing, SMAA), with the silhouette, without it and with the first version's
    //     colours: the pictures;
    //   - and as masks: the pawn alone on nothing (all its pixels), the pawn in the scene (its pixels in plain view), the
    //     silhouette's fill alone, its edge alone. Hidden = all less plain. The fill must cover the hidden pixels, stay
    //     off the plain ones and stay inside the pawn's outline.
    // How it reads: how far apart the pictures with and without it look where the fill is and where its edge is (OKLab:
    // black to white is 1, about .02 is just seen); told only since R1241 (the piece shows in
    // its own colours, not in a blue made to stand out: a cream pawn over a cream railing comes to .09). (12-22: the first
    // colours, a pale fill alone, came to about .07 on bright marble.)
    // The places: a yard 400 m off the course with one thing at a time between the camera and the pawn (nothing, a pillar, a
    // low and a high crate row, a crate row as bright as lit marble and one as pale as the King's Cabinet's devices, a shelf
    // the camera passes through, a railing, a board right at its back, a figure without a collider it stands half inside
    // with a rail further off, a rope and a chain wound round it as the skills lay them, under a skill kit's own root (no
    // cover: nothing may be drawn), the rope again beside a pillar over its side (the pillar's part shows, the rope stays
    // bare), a wall's end, a wall, running past a row of pillars and along a railing right behind it; and in plain view,
    // where nothing may be drawn: running, seen low and from above, and climbing a wall),
    // then places near the checkpoints of six courses where the resting camera has something in front of the pawn.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.CameraSilhouetteCheck.RunBatch
    //         -logFile <file> [-only yard|courses|rails[_<course>]]          (Tools/Run-CameraSilhouette.ps1 does it on a copy)
    // Results: Logs/CameraSilhouette/report.txt, <place>.jpg (as the game shows it), sheet.jpg (each place cut out,
    // without | with the silhouette, in the report's order), looks.jpg (without | the first colours | the game's). Nobody
    // plays it: how it feels in play is for a person.
    [InitializeOnLoad]
    public static class CameraSilhouetteCheck
    {
        const string ActiveKey = "ChessFight.R1127.Silhouette.Play", ExitKey = "ChessFight.R1127.Silhouette.Exit",
                     BadKey = "ChessFight.R1127.Silhouette.Bad", OnlyKey = "ChessFight.R1127.Silhouette.Only";
        const string Folder = "Logs/CameraSilhouette", Report = "report.txt";
        const int Width = 1600, Height = 900, RunWidth = 800, RunHeight = 450;
        const double Limit = 1200;
        static readonly string[] CourseKeys = { "KingsCabinet", "PortraitGallery", "RoyalCarriageYard", "GrandBanquetHall", "RoyalVault", "RoyalWaterGarden" };
        const int PlacesPerCourse = 3;
        // The yard, off every course; the game camera's own numbers there (OrbitCamera: pitch, over the pawn, shoulder, reach).
        static readonly Vector3 Yard = new Vector3(400f, 0f, 0f);
        const float Pitch = 15f, LookHeight = .6f, Shoulder = .45f, Reach = 6f, Ball = .2f, HipsUp = .26f;
        // A spare layer for the pawn alone on nothing.
        const int Alone = 31;
        // The first version's colour (no edge).
        static readonly Color First = new Color(.55f, .85f, 1f, .6f);

        // What is asked of a place: the silhouette covers what is hidden; no silhouette at all; only told.
        enum Want { Shown, None, Told }
        // The silhouette as the game draws it; its fill or its edge alone in one flat colour (the masks); none; the first
        // version's colours.
        enum Ink { Own, Fill, Edge, None, First }
        enum Dress { Own, Flat, Gone }

        static readonly FieldInfo YawField = Private(typeof(OrbitCamera), "yaw"), PitchField = Private(typeof(OrbitCamera), "pitch"),
                                  SilhouetteField = Private(typeof(OrbitCamera), "silhouette"), FadeField = Private(typeof(OrbitCamera), "fade"),
                                  ListedField = Private(typeof(CameraFade), "listedAt"), LookedField = Private(typeof(CameraFade), "lookedAt"), FillField = Private(typeof(CameraSilhouette), "fill"),
                                  EdgeField = Private(typeof(CameraSilhouette), "edge"),
                                  EntriesField = Private(typeof(CoursePrefabTest), "entries"),
                                  SkillsField = typeof(CameraSilhouette).GetField("skills", BindingFlags.Static | BindingFlags.NonPublic);
        static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");

        static readonly List<string> failures = new List<string>();
        static readonly List<string> errors = new List<string>();
        static readonly List<Renderer> models = new List<Renderer>();
        static readonly List<Cell> cells = new List<Cell>();
        static readonly List<GameObject> built = new List<GameObject>();
        static readonly RaycastHit[] hits = new RaycastHit[32];
        static readonly Collider[] touched = new Collider[16];

        struct Cell { public Color32[] without, first, with; }

        static IEnumerator steps;
        static float wakeAt;
        static double began;
        static bool over;
        static CoursePrefabTest test;
        static PlaytestSpawner spawner;
        static OrbitCamera orbit;
        static Camera view;
        static Transform root;
        // Where the check's ropes are drawn: under the root of a kit of the skills' effects, as theirs.
        static Transform skills;
        static Vector3 walk;
        static bool grab;
        static Material flat;

        static FieldInfo Private(Type type, string name) => type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

        static CameraSilhouetteCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Vs(Vector3 v) => "(" + v.x.ToString("0.###", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.###", CultureInfo.InvariantCulture)
                                       + ", " + v.z.ToString("0.###", CultureInfo.InvariantCulture) + ")";
        static string Share(int part, int whole) => whole > 0 ? F(100.0 * part / whole) + "%" : "-";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            Debug.Log("[CameraSilhouetteCheck] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Camera Silhouette Check (Play)", false, 241)]
        public static void RunMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Run("");
        }

        public static void RunBatch()
        {
            string only = "";
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-only") only = args[i + 1];
            Run(only);
        }

        static void Run(string only)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1127 6 camera silhouette check (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), course prefab test scene in Play, offline, nobody playing.\n" +
                "pixels: pawn = all of it, plain = in plain view, hidden = pawn - plain, drawn = the silhouette's fill\n" +
                "reads: how far the picture with it is from the one without it, on its fill and on its edge (0 the same, 1 black to white); told only. first = the first version's colours\n");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CoursePrefabMenu.TestScene) == null) CoursePrefabMenu.BuildScene();
            EditorSceneManager.OpenScene(CoursePrefabMenu.TestScene, OpenSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetString(OnlyKey, only ?? "");
            SessionState.SetInt(BadKey, 1);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetBool(ActiveKey, true);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                failures.Clear(); errors.Clear(); cells.Clear(); models.Clear(); built.Clear();
                walk = Vector3.zero;
                grab = false;
                wakeAt = 0f;
                over = false;
                began = EditorApplication.timeSinceStartup;
                steps = Steps(SessionState.GetString(OnlyKey, ""));
                Application.logMessageReceived += OnLog;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 60;
                Install(true);
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert || condition.StartsWith("[CameraSilhouette]", StringComparison.Ordinal))
                && errors.Count < 60)
                errors.Add(type + ": " + condition + (type == LogType.Exception ? " @ " + stack.Split('\n')[0] : ""));
        }

        // Ends the run from outside the player loop (Frame only marks it over), and ends one that hangs.
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;   // an error logged in Play pauses the editor (as the other checks)
            if (!over && EditorApplication.timeSinceStartup - began > Limit)
            {
                Check("T1 in time", false, "ran over " + F(Limit) + " s");
                over = true;
            }
            if (over) Stop();
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Install(false);
            steps = null;
            SessionState.SetInt(BadKey, failures.Count);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            int bad = SessionState.GetInt(BadKey, 1);
            Log(bad == 0 ? "ALL PASS" : bad + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(bad == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------ in the player loop

        sealed class Photographer { }
        sealed class Walker { }

        static void Install(bool on)
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                var part = loop.subSystemList[i];
                if (part.subSystemList == null) continue;
                var list = new List<PlayerLoopSystem>(part.subSystemList);
                list.RemoveAll(s => s.type == typeof(Photographer) || s.type == typeof(Walker));
                if (on && part.type == typeof(UnityEngine.PlayerLoop.PostLateUpdate))
                {
                    // after LateUpdate (the camera placed, the silhouette taken) and before the frame is drawn
                    int at = list.FindIndex(s => s.type == typeof(UnityEngine.PlayerLoop.PostLateUpdate.FinishFrameRendering));
                    if (at < 0) throw new InvalidOperationException("no PostLateUpdate.FinishFrameRendering in the player loop");
                    list.Insert(at, new PlayerLoopSystem { type = typeof(Photographer), updateDelegate = Frame });
                }
                // after every script's Update: PlaytestSpawner's own command (no keys in batch mode) comes first
                if (on && part.type == typeof(UnityEngine.PlayerLoop.Update))
                    list.Add(new PlayerLoopSystem { type = typeof(Walker), updateDelegate = Walk });
                part.subSystemList = list.ToArray();
                loop.subSystemList[i] = part;
            }
            PlayerLoop.SetPlayerLoop(loop);
        }

        static void Walk()
        {
            if (walk == Vector3.zero || spawner == null || spawner.Driver == null || orbit == null) return;
            spawner.Driver.SetCommand(new CharacterCommand { Move = walk, Grab = grab, Aim = orbit.AimForward });
        }

        // One frame of the check: its next step, unless it waits (s of the player's own time).
        static void Frame()
        {
            if (over || steps == null || !Application.isPlaying || Time.unscaledTime < wakeAt) return;
            try
            {
                if (!steps.MoveNext()) { over = true; return; }
                if (steps.Current is float wait) wakeAt = Time.unscaledTime + wait;
            }
            catch (Exception e)
            {
                Check("T2 the check runs through", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                over = true;
            }
        }

        static IEnumerator Steps(string only)
        {
            yield return 3f;    // the scene up, its first course built, the pawn on its floor
            test = Object.FindFirstObjectByType<CoursePrefabTest>();
            spawner = Object.FindFirstObjectByType<PlaytestSpawner>();
            orbit = spawner != null ? spawner.Orbit : null;
            view = orbit != null ? orbit.GetComponent<Camera>() : null;
            if (test == null || view == null || spawner.Driver == null) throw new InvalidOperationException("no course test, pawn or follow camera in " + CoursePrefabMenu.TestScene);
            root = ((Component)spawner.Driver).transform.root;
            view.aspect = (float)Width / Height;
            flat = LitMaterials.NewUnlit(Color.magenta);
            Log("follow camera: " + orbit.name + ", fov " + F(view.fieldOfView) + ", near " + F(view.nearClipPlane) + "; pipeline "
                + (GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "none") + ", " + SystemInfo.graphicsDeviceType
                + "; CameraSilhouette.Works " + CameraSilhouette.Works);
            CameraFade.On = false;   // (the silhouette's masks need the props whole; the fade is looked at on its own, Fading)
            Models();
            Sizes();
            if (only.StartsWith("rails", StringComparison.Ordinal)) { for (var s = Rails(only); s.MoveNext();) yield return s.Current; yield break; }
            if (only != "courses") for (var s = InYard(); s.MoveNext();) yield return s.Current;
            if (only != "yard") for (var s = InCourses(); s.MoveNext();) yield return s.Current;
            Sheets();
            Shaders();
            var own = errors.FindAll(e => e.Contains("Silhouette") || e.Contains("OrbitCamera") || e.Contains("CameraSight") || e.Contains("BakeMesh"));
            Check("E1 nothing logged against the silhouette or the camera", own.Count == 0, own.Count == 0 ? "none" : own.Count + ": " + own[0]);
            Log("other errors in the console: " + (errors.Count - own.Count) + (errors.Count > own.Count ? ", the first: " + errors.Find(e => !own.Contains(e)) : ""));
        }

        // ------------------------------------------------------------------ the pawn's models

        static void Models()
        {
            models.Clear();
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || !r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                bool opaque = r.sharedMaterials.Length > 0;
                foreach (var m in r.sharedMaterials) opaque &= m != null && m.renderQueue <= 2500;
                if (!opaque) continue;
                models.Add(r);
                Log("   model " + r.name + " (" + r.GetType().Name + "), scale " + Vs(r.transform.lossyScale) + ", " + r.sharedMaterial.shader.name + " queue " + r.sharedMaterial.renderQueue);
            }
            Check("M1 the pawn has a model to draw", models.Count > 0, models.Count + " under " + root.name);
        }

        // The mistake of the first version in numbers: the baked skin drawn with its renderer's whole matrix (the pawn's
        // size) and with its place and turn alone (what it did).
        static void Sizes()
        {
            foreach (var r in models)
            {
                if (!(r is SkinnedMeshRenderer skin)) continue;
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                var points = mesh.vertices;
                var whole = Span(points, skin.transform.localToWorldMatrix);
                var bare = Span(points, Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one));
                var kept = mesh.bounds.size;
                var real = Span(points, Matrix4x4.identity);
                Check("Z1 " + skin.name + " baked is the pawn's size", whole.y > .5f && whole.y < 2f,
                    points.Length + " vertices; with the renderer's whole matrix " + Vs(whole) + " m, with its place and turn alone (the first version) " + Vs(bare)
                    + " m; the renderer's own box " + Vs(skin.bounds.size));
                // the frustum test takes the mesh's own box
                Check("Z2 " + skin.name + " baked keeps its box", (kept - real).magnitude < .25f * real.magnitude, "box " + Vs(kept * 100f) + " cm of its units, vertices " + Vs(real * 100f));
                Object.Destroy(mesh);
            }
        }

        static Vector3 Span(Vector3[] points, Matrix4x4 by)
        {
            if (points.Length == 0) return Vector3.zero;
            Vector3 min = by.MultiplyPoint3x4(points[0]), max = min;
            foreach (var p in points)
            {
                var q = by.MultiplyPoint3x4(p);
                min = Vector3.Min(min, q);
                max = Vector3.Max(max, q);
            }
            return max - min;
        }

        // ------------------------------------------------------------------ the yard

        static GameObject Box(string name, Vector3 at, Vector3 size, Color color, bool through = false, PrimitiveType shape = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = "Silhouette check " + name;
            go.transform.position = Yard + at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Arena.Lit("M_Silhouette_" + name, color);
            if (through) go.AddComponent<CameraSeeThrough>();
            built.Add(go);
            return go;
        }

        // A kit of the skills' effects as the game makes one (RagdollLab's SkillInkKit, by its name: this assembly does not
        // know it). It must have told the silhouette where it draws.
        static object SkillKit()
        {
            var type = Type.GetType("ChessFight.RagdollLab.SkillInkKit, ChessFight.RagdollLab");
            object kit = type != null ? type.GetConstructors()[0].Invoke(new object[] { null, null, null }) : null;
            skills = kit != null ? type.GetField("root").GetValue(kit) as Transform : null;
            bool told = skills != null && ((List<Transform>)SkillsField.GetValue(null)).Contains(skills);
            Check("K1 a kit of the skills' effects tells the silhouette where it draws", told,
                skills != null ? skills.name : type != null ? "no root in the kit" : "no such type");
            if (skills == null) skills = new GameObject("Silhouette check skill effects").transform;
            if (!told) CameraSilhouette.SkillsUnder(skills);
            return kit;
        }

        // What a skill winds round a piece: turns of it, `radius` from the pawn's middle, from `low` over the floor up by
        // `rise`, `thick` across; drawn only, as the skills' are (no colliders), under their root.
        static void Coil(float radius, float low, float rise, float turns, float thick, Color color)
        {
            const int Round = 24;
            int parts = Mathf.CeilToInt(Round * turns);
            for (int i = 0; i < parts; i++)
            {
                float along = (i + .5f) / parts, turn = along * turns * 360f;
                var at = Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0f, radius) + Vector3.up * (low + along * rise);
                var part = Box("coil", at, new Vector3(2f * Mathf.PI * radius / Round * 1.1f, thick, thick), color);
                part.transform.rotation = Quaternion.Euler(0f, turn, 0f);
                part.transform.SetParent(skills, true);
                Object.DestroyImmediate(part.GetComponent<Collider>());
            }
        }

        static void Clear()
        {
            foreach (var go in built)
                if (go != null) { go.SetActive(false); Object.Destroy(go); }
            built.Clear();
        }

        // The pawn at a place (its floor), the camera behind it along `yaw`.
        static void Put(Vector3 floor, float yaw)
        {
            spawner.SetStart(floor, Quaternion.Euler(0f, yaw, 0f));
            Look(yaw, Pitch);
        }

        static void Look(float yaw, float pitch)
        {
            YawField.SetValue(orbit, yaw);
            PitchField.SetValue(orbit, pitch);
            orbit.Cut();
        }

        // The pawn stands at the yard's middle facing +z, so the camera is about (.45, 2.4, -5.8) and looks down past z -2 at
        // 1.5 m (the pawn's head) to 1.1 m (its feet's line).
        static IEnumerator InYard()
        {
            Color wood = new Color(.45f, .3f, .18f), stone = new Color(.62f, .6f, .56f), dark = new Color(.2f, .22f, .28f),
                  marble = new Color(.95f, .94f, .92f), pale = new Color(.72f, .68f, .92f);
            Log("");
            Log("== the yard");
            var floor = Box("floor", new Vector3(0f, -.5f, 0f), new Vector3(60f, 1f, 60f), new Color(.55f, .55f, .5f));
            built.Remove(floor);
            object kit = SkillKit();
            var places = new (string key, string title, Want want, Action build)[]
            {
                ("yard_open", "nothing in between", Want.None, () => { }),
                ("yard_pillar", "a pillar 0.7 m thick", Want.Shown, () => Box("pillar", new Vector3(.15f, 2f, -2f), new Vector3(.7f, 4f, .7f), stone)),
                ("yard_crates_low", "a crate row 2.6 m long, 1.0 m high (its head shows over it)", Want.Shown, () => Box("crates", new Vector3(.1f, .5f, -1.5f), new Vector3(2.6f, 1f, 1f), wood)),
                ("yard_crates_high", "a crate row 1.8 m high (all of it hidden)", Want.Shown, () => Box("crates", new Vector3(.1f, .9f, -1.5f), new Vector3(2.6f, 1.8f, 1f), wood)),
                ("yard_marble", "the same crate row, as bright as lit marble", Want.Shown, () => Box("marble", new Vector3(.1f, .9f, -1.5f), new Vector3(2.6f, 1.8f, 1f), marble)),
                ("yard_pale", "the same crate row, as pale as the King's Cabinet's devices", Want.Shown, () => Box("pale", new Vector3(.1f, .9f, -1.5f), new Vector3(2.6f, 1.8f, 1f), pale)),
                ("yard_shelf", "a shelf the camera passes through (CameraSeeThrough)", Want.Shown, () => Box("shelf", new Vector3(.1f, 1.5f, -2.2f), new Vector3(2.4f, 3f, .4f), dark, true)),
                ("yard_railing", "a railing 0.7 m behind it", Want.Shown, () =>
                {
                    Box("rail", new Vector3(0f, .85f, -.7f), new Vector3(4f, .12f, .12f), stone);
                    for (int i = -6; i <= 6; i++) Box("post", new Vector3(i * .3f, .42f, -.7f), new Vector3(.14f, .8f, .14f), stone);
                }),
                ("yard_board", "a board 6 cm thick 0.1 m behind its back", Want.Shown, () => Box("board", new Vector3(0f, .9f, -.4f), new Vector3(2f, 1.2f, .06f), wood)),
                ("yard_figure", "a figure 2.4 m across it stands half inside (drawn only, as the banquet's timpanist), a rail 2 m behind", Want.Shown, () =>
                {
                    var figure = Box("figure", new Vector3(-.92f, .8f, .35f), new Vector3(2.4f, .8f, 2.4f), dark, false, PrimitiveType.Cylinder);
                    Object.DestroyImmediate(figure.GetComponent<Collider>());
                    Box("rail", new Vector3(0f, 1.16f, -2f), new Vector3(4f, .16f, .16f), stone);   // (thicker than the sight lines lie apart there: on one at least)
                }),
                ("yard_rope", "a rope round its waist, 0.36 m from its middle, as the pawn's lasso lies (drawn only)", Want.None, () => Coil(.36f, .31f, 0f, 1f, .07f, dark)),
                ("yard_chain", "a chain coiled round it from under its hips to its chest, 0.3 m from its middle, as the bishop's (drawn only)", Want.None, () => Coil(.3f, .11f, .48f, 1.75f, .1f, dark)),
                ("yard_wall_end", "a wall's end over its right side", Want.Told, () => Box("wall", new Vector3(3.2f, 2f, -1.2f), new Vector3(6f, 4f, .3f), stone)),
                ("yard_wall", "a wall 6 x 4 m: the camera comes in front of it", Want.None, () => Box("wall", new Vector3(0f, 2f, -2f), new Vector3(6f, 4f, .3f), stone)),
            };
            foreach (var place in places)
            {
                place.build();
                Physics.SyncTransforms();
                Put(Yard, 0f);
                yield return 1.5f;
                Measure(place.key, place.title, place.want, true);
                bool fades = place.key == "yard_pillar" || place.key == "yard_crates_high" || place.key == "yard_marble" || place.key == "yard_pale" || place.key == "yard_shelf"
                             || place.key == "yard_railing";   // (R1240: railings too)
                if (fades || place.key == "yard_wall" || place.key == "yard_open")
                    for (var s = Fading(place.key, fades ? 1 : 0); s.MoveNext();) yield return s.Current;
                Clear();
                yield return null;
            }

            // a pillar 2 m off over its right side, then the rope round its waist as well: the silhouette stays on the pillar
            Box("pillar", new Vector3(.62f, 2f, -2f), new Vector3(.7f, 4f, .7f), stone);
            Physics.SyncTransforms();
            Put(Yard, 0f);
            yield return 1.5f;
            var bare = Measure("yard_pillar_side", "a pillar 2 m behind its right side", Want.Told, true);
            Coil(.36f, .31f, 0f, 1f, .07f, dark);
            yield return .2f;   // (the silhouette looks for a rope every 0.1 s)
            var bound = Measure("yard_rope_pillar", "the same with a rope round its waist (drawn only)", Want.Told, true);
            Check("yard_rope_pillar: the pillar's part shows and the rope stays bare", bare.drawn * 20 >= bare.pawn && bound.hidden > bare.hidden && Mathf.Abs(bound.drawn - bare.drawn) * 50 <= bare.pawn,
                "hidden " + bare.hidden + " px without the rope, " + bound.hidden + " with it; drawn " + bare.drawn + " and " + bound.drawn);
            Clear();
            yield return null;

            // running along a row of pillars between it and the camera (the silhouette on the pose of the same frame), then
            // along a railing 0.2 m behind its back, the posts going by its sight lines (no flicker; the posts' feet, over its
            // own, may stay bare)
            var runs = new (string key, string title, int least, int hides, Action build)[]
            {
                ("yard_run", "running past pillars", 80, 20, () => { for (int i = 0; i < 18; i++) Box("pillar", new Vector3(-1f + i * 1.5f, 2f, -2f), new Vector3(.6f, 4f, .6f), stone); }),
                ("yard_run_rail", "running along a railing 0.2 m behind it", 75, 10, () =>
                {
                    Box("rail", new Vector3(10f, .85f, -.5f), new Vector3(30f, .06f, .06f), stone);
                    for (int i = 0; i < 90; i++) Box("post", new Vector3(-4f + i * .33f, .42f, -.5f), new Vector3(.08f, .8f, .06f), stone);
                }),
            };
            foreach (var run in runs)
            {
                run.build();
                Physics.SyncTransforms();
                Put(Yard + new Vector3(-3f, 0f, 0f), 0f);
                yield return 1f;
                walk = Vector3.right;
                yield return .4f;
                int least = 100, most = 0, counted = 0, pictures = 0;
                for (int i = 0; i < 14; i++)
                {
                    var seen = Measure(run.key + "_" + (i + 1), run.title, Want.Told, false);
                    if (seen.pawn > 0 && seen.hidden * 100 > seen.pawn * run.hides)
                    {
                        counted++;
                        least = Mathf.Min(least, 100 * seen.covers / seen.hidden);
                        if (seen.plain > 0) most = Mathf.Max(most, 100 * seen.over / seen.plain);
                        if (pictures < 2)
                        {
                            pictures++;
                            yield return .1f;
                            Measure(run.key + "_picture_" + pictures, run.title, Want.Told, true);
                        }
                    }
                    yield return .12f;
                }
                walk = Vector3.zero;
                Check("S9 " + run.key + ": the silhouette stays on the pawn", counted >= 3 && least >= run.least && most <= 3,
                    counted + " looks with " + run.hides + "% or more hidden; covers at least " + least + "% of the hidden part, lies on at most " + most + "% of the plain part");
                Clear();
                yield return null;
            }
            Cost();

            // in plain view: its feet on the floor, its hands and belly on a wall are no silhouette
            var plain = new (string key, string title, float yaw, float pitch, bool climb)[]
            {
                ("yard_plain_low", "running, seen 4 degrees down", 0f, 4f, false),
                ("yard_plain_high", "running, seen 35 degrees down", 0f, 35f, false),
                ("yard_climb", "climbing a wall, seen from behind", 0f, 5f, true),
                ("yard_climb_side", "climbing a wall, seen along it", 65f, 5f, true),
            };
            foreach (var look in plain)
            {
                if (look.climb) Box("climbed", new Vector3(0f, 5f, 1.4f), new Vector3(8f, 10f, 1f), stone);
                Physics.SyncTransforms();
                Put(Yard, 0f);
                Look(look.yaw, look.pitch);
                yield return 1f;
                walk = look.climb ? Vector3.forward : Vector3.right;
                grab = look.climb;
                yield return look.climb ? 1.2f : .4f;
                int worst = 0, looks = 0;
                float from = spawner.Driver.FollowTarget.position.y;
                for (int i = 0; i < 8; i++)
                {
                    var seen = Measure(look.key + "_" + (i + 1), look.title, Want.Told, false);
                    if (seen.pawn > 0) { looks++; worst = Mathf.Max(worst, 1000 * seen.drawn / seen.pawn); }
                    yield return .15f;
                }
                Measure(look.key + "_picture", look.title, Want.Told, true);
                float up = spawner.Driver.FollowTarget.position.y - from, over = spawner.Driver.FollowTarget.position.y - Yard.y;
                walk = Vector3.zero;
                grab = false;
                Check("S8 " + look.key + ": nothing drawn in plain view", looks >= 6 && worst <= 20 && (!look.climb || up > .3f),
                    looks + " looks; drawn at most " + F(worst / 10f) + "% of the pawn" + (look.climb ? "; hips " + F(over) + " m over the floor, " + F(up) + " m higher than at the first look" : ""));
                Clear();
                yield return .3f;
            }
            Object.Destroy(floor);
            if (kit != null) kit.GetType().GetMethod("Destroy").Invoke(kit, null);
            else Object.Destroy(skills.gameObject);
            yield return .2f;
        }

        // What a frame of it costs on the processor (the skin baked, the draws asked for).
        static void Cost()
        {
            const int Times = 200;
            var probe = new CameraSilhouette(view);
            try
            {
                Vector3 eye = view.transform.position, body = spawner.Driver.FollowTarget.position;
                probe.Frame(eye, body, root);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < Times; i++) probe.Frame(eye, body, root);
                Log("   a frame of it: " + (clock.Elapsed.TotalMilliseconds / Times).ToString("0.000", CultureInfo.InvariantCulture) + " ms on the processor (the Editor, " + Times + " times)");
            }
            finally { probe.Dispose(); }
        }

        // ------------------------------------------------------------------ the courses

        struct Place { public Vector3 floor; public float yaw; public int hidden; public string by; }

        static IEnumerator InCourses()
        {
            foreach (string key in CourseKeys)
            {
                Log("");
                int index = Find(key);
                if (index < 0) { Log("== " + key + ": NOT RUN, not in the section set"); continue; }
                test.Select(index);
                yield return 5f;
                var places = Places();
                Log("== " + key + ": " + places.Count + " places near its checkpoints with something between the resting camera and the pawn");
                for (int i = 0; i < places.Count; i++)
                {
                    Put(places[i].floor, places[i].yaw);
                    yield return 1f;
                    for (var s = Fading(key + "_" + (i + 1), -1); s.MoveNext();) yield return s.Current;
                    // (its devices go on moving: what hides the pawn may have gone by then, or the pawn been pushed)
                    Measure(key + "_" + (i + 1), "behind " + places[i].by + " at " + Vs(places[i].floor) + " yaw " + F(places[i].yaw), Want.Shown, true);
                    yield return null;
                }
            }
        }

        static int Find(string key)
        {
            var entries = EntriesField.GetValue(test) as IList;
            for (int i = 0; entries != null && i < entries.Count; i++)
            {
                var prefab = entries[i].GetType().GetField("prefab").GetValue(entries[i]) as GameObject;
                if (prefab != null && prefab.name.Contains(key)) return i;
            }
            return -1;
        }

        // Round each checkpoint (8 m, 2 m apart) and in eight directions: where the game's camera, at rest, has the most of
        // the pawn behind something; one place a checkpoint, the most hidden first.
        static List<Place> Places()
        {
            var places = new List<Place>();
            if (test.Current == null) return places;
            foreach (var checkpoint in test.Current.GetComponentsInChildren<Checkpoint>())
            {
                Place best = default;
                for (int x = -4; x <= 4; x++)
                    for (int z = -4; z <= 4; z++)
                    {
                        var from = checkpoint.RespawnPosition + new Vector3(2f * x, 1.8f, 2f * z);
                        if (!Physics.Raycast(from, Vector3.down, out var under, 4f, ~0, QueryTriggerInteraction.Ignore) || under.normal.y < .97f) continue;
                        if (Physics.CheckCapsule(under.point + Vector3.up * .45f, under.point + Vector3.up * .9f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        for (int turn = 0; turn < 8; turn++)
                        {
                            var body = under.point + Vector3.up * HipsUp;
                            var rot = Quaternion.Euler(Pitch, turn * 45f, 0f);
                            Vector3 right = rot * Vector3.right, back = rot * Vector3.back;
                            var pivot = OrbitCamera.Pivot(body, body + Vector3.up * LookHeight, right * Shoulder, Ball, root, hits);
                            float rest = OrbitCamera.Rest(pivot, back, Reach, Ball, root, hits, touched, body, right);
                            if (rest < 2.5f) continue;
                            int hidden = Hidden(pivot + back * rest, body, right, out string by);
                            if (hidden > best.hidden) best = new Place { floor = under.point, yaw = turn * 45f, hidden = hidden, by = by };
                        }
                    }
                if (best.hidden >= 3) places.Add(best);
            }
            places.Sort((a, b) => b.hidden.CompareTo(a.hidden));
            if (places.Count > PlacesPerCourse) places.RemoveRange(PlacesPerCourse, places.Count - PlacesPerCourse);
            return places;
        }

        // Of five points on the pawn, how many have a collider in front of them.
        static int Hidden(Vector3 eye, Vector3 body, Vector3 right, out string by)
        {
            by = "-";
            int count = 0;
            for (int i = 0; i < 5; i++)
            {
                var at = body + Vector3.up * (i < 3 ? .5f - .3f * i : .25f) + right * (i == 3 ? -.2f : i == 4 ? .2f : 0f);
                var d = at - eye;
                int n = Physics.RaycastNonAlloc(eye, d.normalized, hits, d.magnitude - .1f, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                    if (!hits[k].collider.transform.IsChildOf(root)) { count++; by = hits[k].collider.name; break; }
            }
            return count;
        }

        // ------------------------------------------------------------------ R1238: the big props seen through (CameraFade)

        // The same view with the props whole and faded (<key>_fade.jpg: whole | faded), and what faded. `want`: 1 something
        // must, 0 nothing may, -1 only told. Afterwards all their own materials must be back.
        static IEnumerator Fading(string key, int want)
        {
            Post(true);
            var whole = Render(Width / 2, Height / 2);
            var before = new Dictionary<MeshRenderer, Material[]>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) before[r] = r.sharedMaterials;
            CameraFade.On = true;
            yield return .35f;
            var fade = FadeField.GetValue(orbit) as CameraFade;
            yield return .6f;
            var faded = Render(Width / 2, Height / 2);
            var names = new List<string>();
            if (fade != null) foreach (var r in fade.Faded) names.Add(r.name + " (" + r.sharedMaterial.shader.name + ")");
            var refused = new List<string>();
            if (fade != null)
                foreach (var r in fade.Refused)
                    if (r != null) refused.Add(r.name + " (" + (r.sharedMaterial != null ? r.sharedMaterial.shader.name + " queue " + r.sharedMaterial.renderQueue : "-") + (r.isPartOfStaticBatch ? ", static" : "") + (r.HasPropertyBlock() ? ", block" : "") + ")");
            int changed = 0;
            for (int i = 0; i < whole.Length; i++) if (Differ(whole[i], faded[i])) changed++;
            if (fade != null && names.Count > 0)
            {
                // what it costs on the processor: a look at the sight lines, and the list made anew with it
                Vector3 eye = view.transform.position, body = spawner.Driver.FollowTarget.position;
                double look = Look(fade, eye, body, false), list = Look(fade, eye, body, true);
                Log("      " + key + ": a look " + look.ToString("0.00", CultureInfo.InvariantCulture) + " ms (every 0.08 s), with a new list " + list.ToString("0.00", CultureInfo.InvariantCulture) + " ms (every 3 s while something hides it); the Editor");
            }
            CameraFade.On = false;
            yield return .6f;
            int left = 0;
            foreach (var pair in before)
            {
                if (pair.Key == null) continue;
                foreach (var m in pair.Key.sharedMaterials) if (m != null && m.name.EndsWith("(seen through)", StringComparison.Ordinal)) { left++; break; }
            }
            string told = names.Count + " faded" + (names.Count > 0 ? ": " + string.Join(", ", names.GetRange(0, Mathf.Min(6, names.Count))) : "") + "; refused " + refused.Count
                          + (refused.Count > 0 ? ": " + string.Join(", ", refused.GetRange(0, Mathf.Min(4, refused.Count))) : "") + "; " + F(100.0 * changed / whole.Length) + "% of the picture changed; " + left + " left faded after";
            if (want >= 0) Check(key + " seen through", (want == 1 ? names.Count > 0 && changed * 200 > whole.Length : names.Count == 0) && left == 0, told);
            else if (left > 0) Check(key + " seen through", false, told);
            else Log("      " + key + " seen through: " + told);
            if (names.Count > 0)
            {
                int w = Width / 2, h = Height / 2;
                var pair = new Color32[w * 2 * h];
                for (int y = 0; y < h; y++)
                {
                    Array.Copy(whole, y * w, pair, y * w * 2, w);
                    Array.Copy(faded, y * w, pair, y * w * 2 + w, w);
                }
                Save(pair, w * 2, h, key + "_fade");
            }
        }

        // R1240: `-only rails[_<course>...]`: up to three places in each of eleven courses with a thing before the pawn, whole
        // (look_<place>_whole.jpg) and faded (look_<place>_through.jpg) in the same moment, and what faded. Every model must
        // have its own mesh and materials back afterwards.
        static readonly string[] RailCourses = { "RoyalCarriageYard", "PortraitGallery", "KingsCabinet", "RoyalWaterGarden", "GrandBanquetHall", "RoyalVault", "RoyalChapel", "RoyalKitchen", "RoyalWardrobe", "RoyalClockTower", "RoyalAlchemyLab" };

        // The pawn in the black team's look, and back.
        static readonly List<Material[]> dressed = new List<Material[]>();

        static void Black(bool on)
        {
            var black = Resources.Load<Material>("PieceModels/Black/Pawn");
            if (on) dressed.Clear();
            for (int i = 0; i < models.Count; i++)
            {
                if (on) dressed.Add(models[i].sharedMaterials);
                var all = (Material[])dressed[i].Clone();
                for (int m = 0; on && m < all.Length; m++) all[m] = black;
                models[i].sharedMaterials = all;
            }
        }

        static IEnumerator Rails(string only)
        {
            foreach (string key in new[] { "CameraFade", "CameraFadeLine", "CameraFadeVeil", "CameraSilhouette" })
            {
                var shader = Resources.Load<Shader>("Gfx/" + key);
                var warm = new Material(shader);
                ShaderUtil.CompilePass(warm, 0, true);
                Object.Destroy(warm);
                string said = "";
                foreach (var m in ShaderUtil.GetShaderMessages(shader)) said += " | " + m.severity + " line " + m.line + ": " + m.message;
                Check("G3 " + key + " compiles", shader.isSupported && !ShaderUtil.ShaderHasError(shader), said);
            }
            foreach (string key in RailCourses)
            {
                if (only.Length > 6 && !only.Contains(key)) continue;
                test.Select(Find(key));
                yield return 5f;
                var places = Places();
                for (int i = 0; i < places.Count; i++)
                {
                    string place = key + "_" + (i + 1);
                    Put(places[i].floor, places[i].yaw);
                    yield return 1f;
                    var before = new Dictionary<MeshRenderer, (Mesh mesh, Material[] own)>();
                    foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                        before[r] = (r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null, r.sharedMaterials);
                    Post(true);
                    CameraFade.On = true;
                    yield return .9f;
                    Time.timeScale = 0f;   // (the same moment in both; the camera and the fade go by the player's own time)
                    yield return .5f;
                    Save(Render(Width, Height), Width, Height, "look_" + place + "_through");
                    Black(true);
                    Save(Render(Width, Height), Width, Height, "look_" + place + "_through_black");
                    Black(false);
                    var fade = FadeField.GetValue(orbit) as CameraFade;
                    var names = new List<string>();
                    foreach (var r in fade.Faded) names.Add(r.name);
                    CameraFade.On = false;
                    yield return .6f;
                    Save(Render(Width, Height), Width, Height, "look_" + place + "_whole");
                    Black(true);
                    Save(Render(Width, Height), Width, Height, "look_" + place + "_whole_black");
                    Black(false);
                    // (a device may change its own look meanwhile: told, not a fault)
                    int left = 0, others = 0;
                    string other = "";
                    foreach (var pair in before)
                    {
                        if (pair.Key == null) continue;
                        var mesh = pair.Key.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                        var own = pair.Key.sharedMaterials;
                        bool same = mesh == pair.Value.mesh && own.Length == pair.Value.own.Length, ours = (mesh == null) != (pair.Value.mesh == null) || (mesh != null && mesh.name.EndsWith("(the rest)", StringComparison.Ordinal));
                        for (int m = 0; m < own.Length; m++)
                        {
                            same &= m < pair.Value.own.Length && own[m] == pair.Value.own[m];
                            ours |= own[m] == null ? m < pair.Value.own.Length && !ReferenceEquals(pair.Value.own[m], null) : own[m].name.EndsWith("(seen through)", StringComparison.Ordinal);
                        }
                        if (ours) left++;
                        else if (!same && others++ < 3) other += " " + pair.Key.name + " [" + (own.Length > 0 && own[0] != null ? own[0].name : "-") + "]";
                    }
                    foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                        if (r.name.EndsWith("(seen through)", StringComparison.Ordinal)) left++;
                    Time.timeScale = 1f;
                    Check(place + " all back", left == 0, names.Count + " faded: " + string.Join(", ", names) + "; " + left + " not back; changed by the game itself " + others + other + "; the longest cutting in a frame so far " + F(fade.Longest) + " ms");
                }
            }
        }

        static double Look(CameraFade fade, Vector3 eye, Vector3 body, bool list)
        {
            const int Times = 20;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < Times; i++)
            {
                if (list) ListedField.SetValue(fade, float.NegativeInfinity);
                LookedField.SetValue(fade, float.NegativeInfinity);
                fade.Frame(eye, body, root, 0f);
            }
            return clock.Elapsed.TotalMilliseconds / Times;
        }

        // ------------------------------------------------------------------ one look

        struct Seen
        {
            public int pawn, plain, hidden, drawn;
            public int covers;    // of the hidden pixels, those the silhouette is on
            public int over;      // of the plain ones
            public int outside;   // of the silhouette's, those off the pawn's outline
            public float reads;   // how far it stands out from what is behind it (the pictures only)
        }

        static Seen Measure(string key, string title, Want want, bool picture)
        {
            var silhouette = SilhouetteField.GetValue(orbit) as CameraSilhouette;
            var fill = silhouette != null ? FillField.GetValue(silhouette) as Material : null;
            var edge = silhouette != null ? EdgeField.GetValue(silhouette) as Material : null;
            int w = picture ? Width : RunWidth, h = picture ? Height : RunHeight;
            var own = new Material[models.Count][];
            var blocks = new MaterialPropertyBlock[models.Count];
            var shadows = new ShadowCastingMode[models.Count];
            var layers = new int[models.Count];
            for (int i = 0; i < models.Count; i++)
            {
                own[i] = models[i].sharedMaterials;
                shadows[i] = models[i].shadowCastingMode;
                layers[i] = models[i].gameObject.layer;
                if (models[i].HasPropertyBlock()) models[i].GetPropertyBlock(blocks[i] = new MaterialPropertyBlock());
            }
            void Wear(Dress how)
            {
                for (int i = 0; i < models.Count; i++)
                {
                    var r = models[i];
                    r.forceRenderingOff = how == Dress.Gone;
                    r.shadowCastingMode = how == Dress.Own ? shadows[i] : ShadowCastingMode.Off;
                    if (how == Dress.Flat)
                    {
                        var all = new Material[own[i].Length];
                        for (int m = 0; m < all.Length; m++) all[m] = flat;
                        r.sharedMaterials = all;
                        r.SetPropertyBlock(null);
                    }
                    else { r.sharedMaterials = own[i]; r.SetPropertyBlock(blocks[i]); }
                }
            }
            // (the silhouette takes its edge's colour at every render; its fill has none in the game: R1241)
            Color line = CameraSilhouette.Edge;
            void Paint(Ink ink)
            {
                if (fill == null || edge == null) return;
                fill.SetFloat(ColorMaskId, ink == Ink.Fill || ink == Ink.First ? 15f : 0f);
                CameraSilhouette.Bare = ink != Ink.Own;
                edge.SetFloat(ColorMaskId, ink == Ink.Own || ink == Ink.Edge ? 15f : 0f);
                fill.SetColor("_Color", ink == Ink.Fill ? Color.magenta : First);
                CameraSilhouette.Edge = ink == Ink.Edge ? Color.magenta : line;
            }

            Color32[] with = null, without = null, first = null, ink1, ink2 = null, ink0, plain1, plain0, alone1, alone0;
            int mask = view.cullingMask;
            var clear = view.clearFlags;
            var ground = view.backgroundColor;
            try
            {
                if (picture)
                {
                    Post(true);
                    with = Render(w, h);
                    Paint(Ink.First);
                    first = Render(w, h);
                    Paint(Ink.None);
                    without = Render(w, h);
                }
                Post(false);
                Paint(Ink.Fill);
                ink1 = Render(w, h);
                if (picture)
                {
                    Paint(Ink.Edge);
                    ink2 = Render(w, h);
                }
                Paint(Ink.None);
                ink0 = Render(w, h);
                Wear(Dress.Flat);
                plain1 = Render(w, h);
                Wear(Dress.Gone);
                plain0 = Render(w, h);
                view.cullingMask = 1 << Alone;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = Color.black;
                for (int i = 0; i < models.Count; i++) models[i].gameObject.layer = Alone;
                alone0 = Render(w, h);
                Wear(Dress.Flat);
                alone1 = Render(w, h);
            }
            finally
            {
                view.cullingMask = mask;
                view.clearFlags = clear;
                view.backgroundColor = ground;
                for (int i = 0; i < models.Count; i++) models[i].gameObject.layer = layers[i];
                Wear(Dress.Own);
                Paint(Ink.Own);
                Post(true);
            }

            var seen = new Seen();
            int x0 = w, x1 = -1, y0 = h, y1 = -1;       // the pawn's box
            int sx0 = w, sx1 = -1, sy0 = h, sy1 = -1;   // the silhouette's
            for (int i = 0; i < alone1.Length; i++)
            {
                bool pawn = Differ(alone1[i], alone0[i]), plain = pawn && Differ(plain1[i], plain0[i]), drawn = Differ(ink1[i], ink0[i]);
                if (pawn)
                {
                    seen.pawn++;
                    if (plain) seen.plain++; else seen.hidden++;
                    Grow(i % w, i / w, ref x0, ref x1, ref y0, ref y1);
                }
                if (!drawn) continue;
                seen.drawn++;
                Grow(i % w, i / w, ref sx0, ref sx1, ref sy0, ref sy1);
                if (!pawn) seen.outside++;
                else if (plain) seen.over++;
                else seen.covers++;
            }
            int shown = 0, rim = 0;                         // the pixels of the picture itself that change with it; its edge's
            float onFill = 0f, onEdge = 0f, before = 0f;    // how far it stands out on its fill and its edge; the first colours
            for (int i = 0; picture && i < with.Length; i++)
            {
                if (Differ(with[i], without[i])) shown++;
                if (Differ(ink1[i], ink0[i]))
                {
                    onFill += Apart(with[i], without[i]);
                    before += Apart(first[i], without[i]);
                }
                else if (Differ(ink2[i], ink0[i]))
                {
                    onEdge += Apart(with[i], without[i]);
                    rim++;
                }
            }
            onFill /= Mathf.Max(1, seen.drawn);
            before /= Mathf.Max(1, seen.drawn);
            onEdge /= Mathf.Max(1, rim);
            seen.reads = Mathf.Max(onFill, onEdge);
            float gap = Vector3.Distance(view.transform.position, spawner.Driver.FollowTarget.position);
            string told = title + " - camera " + F(gap) + " m off; pawn " + seen.pawn + " px, plain " + seen.plain + ", hidden " + seen.hidden + " (" + Share(seen.hidden, seen.pawn)
                          + "), drawn " + seen.drawn + ": covers " + Share(seen.covers, seen.hidden) + " of the hidden, on " + Share(seen.over, seen.plain) + " of the plain, "
                          + Share(seen.outside, seen.drawn) + " of it off the pawn; boxes pawn " + Size(x0, x1, y0, y1) + ", silhouette " + Size(sx0, sx1, sy0, sy1)
                          + (picture ? "; the picture itself changes by " + shown + " px with it" : "")
                          + (picture && seen.drawn > 0 ? "; reads " + F(seen.reads) + " (fill " + F(onFill) + ", edge " + F(onEdge) + " on " + rim + " px; first " + F(before) + ")" : "")
                          + (fill == null ? "; NO SILHOUETTE MADE by the camera" : "");
            bool much = seen.hidden * 5 >= seen.pawn && seen.pawn > 0;
            if (want == Want.None) Check(key, seen.pawn > 0 && seen.drawn * 50 <= seen.pawn, told);
            else if (want == Want.Shown && much)
                Check(key, (!picture || shown * 5 >= seen.hidden) && seen.covers * 10 >= seen.hidden * 8 && seen.over * 100 <= seen.plain * 3 && seen.outside * 100 <= seen.drawn * 3, told);
            else if (want == Want.Shown && key.StartsWith("yard", StringComparison.Ordinal)) Check(key, false, "not hidden as laid out: " + told);
            else Log("      " + key + ": " + told);
            if (picture)
            {
                Save(with, w, h, key);
                if (x1 >= 0) cells.Add(new Cell { without = Cut(without, w, h, x0, x1, y0, y1), first = Cut(first, w, h, x0, x1, y0, y1), with = Cut(with, w, h, x0, x1, y0, y1) });
            }
            return seen;
        }

        static bool Differ(Color32 a, Color32 b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) > 60;

        // How far apart two colours look (their distance in OKLab).
        static float Apart(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b ? 0f : Vector3.Distance(Lab(a), Lab(b));

        static Vector3 Lab(Color32 c)
        {
            float r = Mathf.GammaToLinearSpace(c.r / 255f), g = Mathf.GammaToLinearSpace(c.g / 255f), b = Mathf.GammaToLinearSpace(c.b / 255f);
            float l = Mathf.Pow(.4122f * r + .5363f * g + .0515f * b, 1f / 3f), m = Mathf.Pow(.2119f * r + .6807f * g + .1074f * b, 1f / 3f),
                  s = Mathf.Pow(.0883f * r + .2817f * g + .63f * b, 1f / 3f);
            return new Vector3(.2105f * l + .7936f * m - .0041f * s, 1.978f * l - 2.4286f * m + .4506f * s, .0259f * l + .0783f * m - .8087f * s);
        }

        static void Grow(int x, int y, ref int x0, ref int x1, ref int y0, ref int y1)
        {
            if (x < x0) x0 = x;
            if (x > x1) x1 = x;
            if (y < y0) y0 = y;
            if (y > y1) y1 = y;
        }

        static string Size(int x0, int x1, int y0, int y1) => x1 < 0 ? "none" : (x1 - x0 + 1) + " x " + (y1 - y0 + 1) + " px";

        // As the game's own frames are finished (GameLook), or raw for the masks.
        static void Post(bool on)
        {
#if CF_URP
            var data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = on;
            data.antialiasing = on ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            data.antialiasingQuality = AntialiasingQuality.High;
#endif
        }

        static Color32[] Render(int w, int h)
        {
            var texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (!RenderPipeline.SupportsRenderRequest(view, request)) throw new InvalidOperationException("the pipeline takes no render request");
                RenderPipeline.SubmitRenderRequest(view, request);
                RenderTexture.active = texture;
                picture = new Texture2D(w, h, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
                return picture.GetPixels32();
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        static void Save(Color32[] px, int w, int h, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                t.SetPixels32(px);
                t.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), t.EncodeToJPG(88));
            }
            finally { Object.DestroyImmediate(t); }
        }

        // ------------------------------------------------------------------ the sheet

        const int CellSide = 300;

        // The pawn's box with as much again round it, square, to CellSide pixels.
        static Color32[] Cut(Color32[] px, int w, int h, int x0, int x1, int y0, int y1)
        {
            float side = Mathf.Max(90f, 2f * Mathf.Max(x1 - x0, y1 - y0)), cx = (x0 + x1) * .5f, cy = (y0 + y1) * .5f;
            var cut = new Color32[CellSide * CellSide];
            for (int y = 0; y < CellSide; y++)
                for (int x = 0; x < CellSide; x++)
                {
                    float fx = Mathf.Clamp(cx + ((x + .5f) / CellSide - .5f) * side, 0f, w - 1.001f), fy = Mathf.Clamp(cy + ((y + .5f) / CellSide - .5f) * side, 0f, h - 1.001f);
                    int ix = (int)fx, iy = (int)fy;
                    int right = Mathf.Min(ix + 1, w - 1), up = Mathf.Min(iy + 1, h - 1);
                    cut[y * CellSide + x] = Color32.Lerp(Color32.Lerp(px[iy * w + ix], px[iy * w + right], fx - ix), Color32.Lerp(px[up * w + ix], px[up * w + right], fx - ix), fy - iy);
                }
            return cut;
        }

        // Every pictured place in the report's order, left to right and down: without | with the silhouette (sheet.jpg), and
        // without | with the first version's colours | with the game's (looks.jpg).
        static void Sheets()
        {
            if (cells.Count == 0) return;
            Sheet("sheet", 3, c => new[] { c.without, c.with });
            Sheet("looks", 2, c => new[] { c.without, c.first, c.with });
            Log("");
            Log("sheet.jpg: " + cells.Count + " places in this order, 3 a row, each without | with the silhouette; looks.jpg: 2 a row, each without | the first colours | the game's");
        }

        static void Sheet(string name, int across, Func<Cell, Color32[][]> pictures)
        {
            int each = pictures(cells[0]).Length, rows = (cells.Count + across - 1) / across, w = across * each * CellSide, h = rows * CellSide;
            var sheet = new Color32[w * h];
            for (int i = 0; i < cells.Count; i++)
            {
                var from = pictures(cells[i]);
                for (int k = 0; k < each; k++)
                {
                    int left = (i % across * each + k) * CellSide, low = (rows - 1 - i / across) * CellSide;
                    for (int y = 0; y < CellSide; y++)
                        for (int x = 0; x < CellSide; x++)
                            sheet[(low + y) * w + left + x] = x == 0 && k == 0 || y == CellSide - 1 ? new Color32(255, 255, 255, 255) : from[k][y * CellSide + x];
                }
            }
            Save(sheet, w, h, name);
        }

        static void Shaders()
        {
            var depth = Resources.Load<Shader>("Gfx/CameraFade");
            Check("G2 the fade's shader compiles", depth != null && depth.isSupported && !ShaderUtil.ShaderHasError(depth), depth == null ? "missing" : "found");
            var shader = Resources.Load<Shader>("Gfx/CameraSilhouette");
            string said = "";
            if (shader != null)
                foreach (var m in ShaderUtil.GetShaderMessages(shader)) said += " | " + m.severity + " " + m.platform + " line " + m.line + ": " + m.message;
            Check("G1 the silhouette's shader compiles", shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), shader == null ? "missing" : said.Length > 0 ? said.Substring(3) : "no messages");
        }
    }
}
