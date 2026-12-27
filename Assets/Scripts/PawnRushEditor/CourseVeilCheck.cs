#if CF_URP
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace ChessFight.PawnRush.Editor
{
    // R1217: a round's places drawn and lit one at a time (CourseVeil), seen and measured in Unity: Play Mode, offline, whole
    // rounds of six sections, a camera set down where a player's would be. Every picture is taken with the veil and without.
    //   V1  in the middle of each place and high over it: the other places are not drawn, their lamps are off (but
    //       a neighbour seen through its corridor)
    //   V2  through each corridor: the next place is there before the camera reaches it; pictures every 4 m of the way
    //   V3  what a frame costs with the veil and without
    //   V4  switched off, every renderer and lamp is as it was; no collider was ever touched
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.CourseVeilCheck.RunBatch -logFile <file>
    //         [-veilRound 0|1]
    //         [-veilSurvey [first count]]   instead: every middle and late section in turn, only the joins, seen on and back,
    //                                       low and high; the report says where each sky wall stands
    // Results: Logs/CourseVeil/report.txt and *.jpg. Not a play test with people, not online.
    [InitializeOnLoad]
    public static class CourseVeilCheck
    {
        const string ActiveKey = "ChessFight.R1217.Veil.Play", ExitKey = "ChessFight.R1217.Veil.Exit", BadKey = "ChessFight.R1217.Veil.Bad";
        const string Folder = "Logs/CourseVeil", ScenePath = "Assets/Scenes/PawnRush_Sections.unity", SetPath = "Assets/Settings/PawnRushSections.asset";
        const int Width = 1280, Height = 720;

        // A part of the prefab's name for each slot (none: the slot's first).
        static readonly string[][] Rounds =
        {
            new[] { "1-1", "", "2-1", "", "3-2", "" },
            new[] { "1-5", "", "2-6", "", "3-4", "AudienceHall_E" },
        };

        static int bad;

        static CourseVeilCheck()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
                {
                    bad = 0;
                    new GameObject("Course veil check").AddComponent<Runner>();
                }
                if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false))
                {
                    SessionState.SetBool(ExitKey, false);
                    int n = SessionState.GetInt(BadKey, 1);
                    Log(n == 0 ? "ALL PASS" : n + " FAILED");
                    if (Application.isBatchMode) EditorApplication.Exit(n == 0 ? 0 : 1);
                }
            };
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Course veil (Play)", false, 233)]
        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.jpg")) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, "report.txt"), "R1217 course veil, Play, offline, " + SystemInfo.graphicsDeviceName + "\n");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Pawn Rush Round" || go.name == "Playtest" || go.name == "Main Camera") go.SetActive(false);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(BadKey, 1);
            EditorApplication.isPlaying = true;
        }

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, "report.txt"), line + "\n");
            Debug.Log("[CourseVeil] " + line);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) bad++;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        sealed class Runner : MonoBehaviour
        {
            Camera eye;
            RenderTexture full;
            Texture2D read, dot;
            PawnRushRound round;
            CourseVeil veil;
            PawnRushSectionSet slots;

            IEnumerator Start()
            {
                Application.runInBackground = true;
                Application.logMessageReceived += Heard;
                var work = Work();
                while (true)
                {
                    bool more;
                    try { more = work.MoveNext(); }
                    catch (Exception e) { Check("V0 run", false, e.ToString()); break; }
                    if (!more) break;
                    yield return work.Current;
                }
                SessionState.SetInt(BadKey, bad);
                SessionState.SetBool(ActiveKey, false);
                SessionState.SetBool(ExitKey, true);
                EditorApplication.isPlaying = false;
            }

            void OnDestroy() => Application.logMessageReceived -= Heard;

            static void Heard(string message, string stack, LogType type)
            {
                if (type == LogType.Exception || type == LogType.Error && stack.Contains("CourseVeil")) Check("V0 console", false, message.Split('\n')[0]);
            }

            static IEnumerable Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            static IEnumerable Seconds(float s) { for (float until = Time.realtimeSinceStartup + s; Time.realtimeSinceStartup < until;) yield return null; }

            IEnumerator Work()
            {
                var go = new GameObject("Veil camera") { tag = "MainCamera" };
                eye = go.AddComponent<Camera>();
                eye.nearClipPlane = .1f;
                eye.farClipPlane = 1500f;
                eye.clearFlags = CameraClearFlags.Skybox;
                eye.fieldOfView = 60f;
                full = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                full.Create();
                read = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                dot = new Texture2D(1, 1, TextureFormat.RGB24, false);
                var args = Environment.GetCommandLineArgs();
                int only = Array.IndexOf(args, "-veilRound"), survey = Array.IndexOf(args, "-veilSurvey");
                if (survey >= 0)
                {
                    int first = 0, count = 8;
                    if (survey + 2 < args.Length && int.TryParse(args[survey + 1], out int a) && int.TryParse(args[survey + 2], out int b)) { first = a; count = b; }
                    for (int n = first; n < first + count; n++) foreach (var step in Joins(n)) yield return step;
                    yield break;
                }
                for (int r = 0; r < Rounds.Length; r++)
                {
                    if (only >= 0 && args[only + 1] != r.ToString()) continue;
                    foreach (var step in Round(r)) yield return step;
                }
            }

            // The n-th prefab of every slot, and pictures of its joins only.
            IEnumerable Joins(int n)
            {
                foreach (var f in Lay(n, i => null, "survey")) yield return f;
                CourseVeil.On = true;
                foreach (var f in Seconds(1f)) yield return f;
                Log("walls:" + veil.Walls);
                for (int k = 0; k < round.Corridors.Count; k++)
                {
                    var c = round.Corridors[k];
                    if (c == null) continue;
                    foreach (var (z, y, back, name) in new[] { (-9f, 2.6f, false, "on"), (-20f, 9f, false, "on_high"), (22f, 2.6f, true, "back"), (32f, 9f, true, "back_high") })
                    {
                        eye.transform.SetPositionAndRotation(c.TransformPoint(new Vector3(0f, y, z)), c.rotation * Quaternion.Euler(0f, back ? 180f : 0f, 0f));
                        foreach (var f in Seconds(1.2f)) yield return f;
                        Shoot("s" + n + "_way" + (k + 1) + "_" + name);
                    }
                }
                foreach (var f in Clear()) yield return f;
            }

            IEnumerable Clear()
            {
                Destroy(round.gameObject);
                Destroy(slots);
                foreach (var f in Frames(3)) yield return f;
                yield return Resources.UnloadUnusedAssets();
            }

            IEnumerable Lay(int number, Func<int, string> wanted, string title)
            {
                var set = AssetDatabase.LoadAssetAtPath<PawnRushSectionSet>(SetPath);
                slots = ScriptableObject.CreateInstance<PawnRushSectionSet>();
                for (int i = 0; i < slots.SlotCount; i++)
                {
                    string want = wanted(i);
                    var all = (want == null ? set[i].prefabs : set[i].prefabs.Concat(set[i].drafts ?? new GameObject[0])).Where(p => p != null).ToArray();
                    slots[i].prefabs = new[] { want == null ? all[number % all.Length]
                        : all.FirstOrDefault(p => want != "" && p.name.Contains(want)) ?? all[Mathf.Min(number, all.Length - 1)] };
                    slots[i].drafts = new GameObject[0];
                }
                var go = new GameObject("Veil round");
                go.SetActive(false);
                round = go.AddComponent<PawnRushRound>();
                var fields = new SerializedObject(round);
                fields.FindProperty("set").objectReferenceValue = slots;
                fields.FindProperty("buildOnAwake").boolValue = false;
                fields.ApplyModifiedPropertiesWithoutUndo();
                CourseVeil.On = false;
                go.SetActive(true);
                round.Build(7);
                foreach (var f in Frames(40)) yield return f;
                GfxSections.Find();
                GameSurfaces.Dress(GameSurfaces.LitOn);
                foreach (var f in Frames(20)) yield return f;
                veil = go.GetComponent<CourseVeil>();
                Log(title + " " + number + ": " + string.Join(", ", round.Sections.Select(s => s.DisplayName)) + "; " + veil.Places + " places");

            }

            IEnumerable Round(int number)
            {
                foreach (var f in Lay(number, i => Rounds[number][i], "round")) yield return f;

                // V1, V3: in the middle of each obstacle section and high over its end, looking back and on.
                var place = CourseViewPlaces();
                for (int i = 0; i < round.Sections.Count; i++)
                {
                    var s = round.Sections[i];
                    if (s.Kind == PawnRushSection.SlotKind.MiniGame || s.Beats.Length == 0) continue;
                    var last = s.Beats[s.Beats.Length - 1];
                    var middle = s.Beats[s.Beats.Length / 2];
                    var low = s.transform.TransformPoint(new Vector3((middle.min.x + middle.max.x) * .5f, middle.min.y + 3f, (middle.min.z + middle.max.z) * .5f));
                    var high = s.transform.TransformPoint(new Vector3((last.min.x + last.max.x) * .5f, last.max.y + 6f, (last.min.z + last.max.z) * .5f));
                    // The ending's middle beat is inside its stairs: the carpet before them.
                    if (i == round.Sections.Count - 1) low = s.transform.TransformPoint(s.transform.InverseTransformPoint(s.EntryWorld.position) + new Vector3(0f, 3f, 18f));
                    foreach (var (at, name) in new[] { (low, "middle"), (high, "high") })
                        foreach (bool back in new[] { true, false })
                        {
                            Vector3 to = back ? (i > 0 ? round.Sections[0].EntryWorld.position : s.EntryWorld.position) : round.Sections[round.Sections.Count - 1].ExitWorld.position;
                            Vector3 way = to - at;
                            way.y = Mathf.Clamp(way.y, -.35f * new Vector2(way.x, way.z).magnitude, .2f * new Vector2(way.x, way.z).magnitude);
                            if (way.sqrMagnitude < 1f) way = s.transform.forward;
                            eye.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way));
                            string shot = number + "_" + (i + 1) + "_" + name + (back ? "_back" : "_on");
                            CourseVeil.On = false;
                            foreach (var f in Seconds(1.5f)) yield return f;
                            Shoot(shot + "_before");
                            var was = read.GetPixels32();
                            double without = Cost();
                            CourseVeil.On = true;
                            foreach (var f in Seconds(3f)) yield return f;
                            Shoot(shot + "_veil");
                            var with = read.GetPixels32();
                            double veiled = Cost();
                            var drawn = Enumerable.Range(0, veil.Places).Where(p => !veil.HiddenNow(p)).ToList();
                            string say = shot + ": " + veil.Say() + "; picture changed " + F(100.0 * Changed(was, with)) + " %, frame " + F(without) + " -> " + F(veiled) + " ms";
                            // A neighbour may be in view through its corridor (the observatory is one open room); nothing farther off.
                            if (Changed(was, with) > .3) Before(shot);
                            if (name == "middle") Check("V1", veil.PlaceNow == place[i] && drawn.All(p => Mathf.Abs(p - place[i]) <= 1), say);
                            else Log("      V1 " + say);
                        }
                }

                Log("walls:" + veil.Walls);

                // V2: through each corridor at a pawn's run.
                for (int k = 0; k < round.Corridors.Count; k++)
                {
                    var c = round.Corridors[k];
                    if (c == null) continue;
                    eye.transform.SetPositionAndRotation(c.TransformPoint(new Vector3(0f, 2.6f, -9f)), c.rotation);
                    foreach (var f in Seconds(3f)) yield return f;
                    float from = Time.realtimeSinceStartup, shotAt = -8.9f;
                    bool late = false;
                    float jump = 0f, luma = -1f;
                    for (float z = -9f; z < 24f; z = -9f + 7f * (Time.realtimeSinceStartup - from))
                    {
                        eye.transform.position = c.TransformPoint(new Vector3(0f, 2.6f, z));
                        yield return null;
                        if (z > -6f && z < 14f) late |= veil.HiddenNow(place[k]) || veil.HiddenNow(place[k + 1]);
                        if (z < shotAt) continue;
                        float stopped = Time.realtimeSinceStartup;
                        Shoot(number + "_way" + (k + 1) + "_" + (int)(shotAt + 9f) + "m");
                        float now = Luma();
                        if (luma >= 0f) jump = Mathf.Max(jump, Mathf.Abs(now - luma));
                        luma = now;
                        shotAt += 4f;
                        from += Time.realtimeSinceStartup - stopped;
                    }
                    Check("V2 corridor " + (k + 1), !late, "both places drawn from 6 m before it to 4 m past it; the picture's light changes by at most " + F(jump) + " in 4 m");
                    // and back through it from inside
                    eye.transform.SetPositionAndRotation(c.TransformPoint(new Vector3(0f, 2.6f, 20f)), c.rotation * Quaternion.Euler(0f, 180f, 0f));
                    foreach (var f in Seconds(1f)) yield return f;
                    Shoot(number + "_way" + (k + 1) + "_lookback");
                }

                // V4
                CourseVeil.On = false;
                foreach (var f in Frames(3)) yield return f;
                // The course's clock stands: the devices switch colliders of their own while it runs.
                Time.timeScale = 0f;
                foreach (var f in Frames(3)) yield return f;
                int colliders = Colliders(), moved = 0;
                foreach (var on in new[] { true, false })
                {
                    CourseVeil.On = on;
                    foreach (var f in Frames(60))
                    {
                        if (Colliders() != colliders) moved++;
                        yield return f;
                    }
                }
                Time.timeScale = 1f;
                int left = veil.Leftover();
                Check("V4", left == 0, left + " renderers still held");
                Log("      V4 colliders on: " + colliders + "; frames of 120 with another number (the devices' own clock runs on): " + moved);
                CourseVeil.On = true;
                foreach (var f in Clear()) yield return f;
            }

            // A picture much changed: what stands straight before the camera, whose it is, and is it drawn.
            void Before(string shot)
            {
                var ray = new Ray(eye.transform.position, eye.transform.forward);
                var met = new List<(float at, string say)>();
                foreach (var r in round.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.bounds.IntersectRay(ray, out float at) || at > 60f) continue;
                    var s = r.GetComponentInParent<PawnRushSection>();
                    met.Add((at, F(at) + " m " + r.name + " (" + (s != null ? s.DisplayName : "corridor") + (r.forceRenderingOff ? ", off)" : ", drawn)")));
                }
                Log("      before " + shot + ": " + string.Join("; ", met.OrderBy(m => m.at).Take(14).Select(m => m.say)));
            }

            int[] CourseViewPlaces() => ChessFight.Network.CourseViewRules.Places(round.Sections.Count, i => round.Corridors[i] != null);

            int Colliders() => round.GetComponentsInChildren<Collider>(true).Count(c => c.enabled && c.gameObject.activeInHierarchy);

            void Draw()
            {
                var request = new RenderPipeline.StandardRequest { destination = full };
                if (RenderPipeline.SupportsRenderRequest(eye, request)) RenderPipeline.SubmitRenderRequest(eye, request);
            }

            void Shoot(string name)
            {
                Draw();
                var before = RenderTexture.active;
                RenderTexture.active = full;
                read.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                read.Apply();
                RenderTexture.active = before;
                File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), read.EncodeToJPG(85));
            }

            // Milliseconds for one picture, drawn and waited for: the middle of fifteen.
            double Cost()
            {
                var times = new List<double>();
                for (int i = 0; i < 15; i++)
                {
                    var watch = Stopwatch.StartNew();
                    Draw();
                    var before = RenderTexture.active;
                    RenderTexture.active = full;
                    dot.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                    RenderTexture.active = before;
                    times.Add(watch.Elapsed.TotalMilliseconds);
                }
                times.Sort();
                return times[7];
            }

            static double Changed(Color32[] a, Color32[] b)
            {
                int n = 0;
                for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 45) n++;
                return n / (double)a.Length;
            }

            float Luma()
            {
                double sum = 0;
                var px = read.GetPixels32();
                for (int i = 0; i < px.Length; i += 7) sum += .2126 * px[i].r + .7152 * px[i].g + .0722 * px[i].b;
                return (float)(sum / (px.Length / 7) / 255.0);
            }
        }
    }
}
#endif
