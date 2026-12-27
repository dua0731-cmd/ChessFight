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
using UnityEngine.Rendering.Universal;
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
    //   V5  (survey) from a grid of places before and after every corridor: nothing of the neighbour shows but through the
    //       corridor's opening. Told beside it: how much sky shows right round the opening and in it (between two halls
    //       with roofs: none but their windows'), and how far the neighbour's shadow reaches. Drawn without shadows, for
    //       they are no part of what is seen of it; from places nobody can be in (over a passage's roof) told only.
    //   V6  (survey) from inside each corridor with a roof, toward both its ends: the sky in the joints. Told only: windows,
    //       glass roofs and the open ways some sections end in (the war room's landing, a hall's rear passage) show it too
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.CourseVeilCheck.RunBatch -logFile <file>
    //         [-veilRound 0|1]
    //         [-veilSurvey [0,1,..]]   instead: every obstacle section there is in turn, those only a room's host can pick
    //                                  too (or only the rounds named, of 0 to 6), and only the joins, seen on and back, low
    //                                  and high, V5 and V6; the report says where each sky wall stands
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
                    var wanted = Enumerable.Range(0, 7).ToArray();
                    if (survey + 1 < args.Length && args[survey + 1].Split(',').All(a => int.TryParse(a, out _))) wanted = args[survey + 1].Split(',').Select(int.Parse).ToArray();
                    foreach (int n in wanted) foreach (var step in Joins(n)) yield return step;
                    yield break;
                }
                for (int r = 0; r < Rounds.Length; r++)
                {
                    if (only >= 0 && args[only + 1] != r.ToString()) continue;
                    foreach (var step in Round(r)) yield return step;
                }
            }

            // The n-th prefab of every slot (an obstacle's drafts after its prefabs), and pictures of its joins only.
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
                    foreach (bool ahead in new[] { true, false }) foreach (var f in Scan(n, k, ahead)) yield return f;
                    if (veil.Roofed(k)) foreach (var f in Joints(n, k)) yield return f;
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
                    bool drafts = want != null || i % 2 == 0;
                    var all = (drafts ? set[i].prefabs.Concat(set[i].drafts ?? new GameObject[0]) : set[i].prefabs).Where(p => p != null).ToArray();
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

            // ------------------------------------------------------------------ V5, V6

            const int ScanWidth = 640, ScanHeight = 360;
            const float MostSeen = .15f;            // percent of the picture: smoothed edges of the opening
            RenderTexture small;
            Texture2D smallRead;
            Material wallPaint;

            // One thing measured in many views: the worst of them, and pictures of it.
            sealed class Worst
            {
                public double Most = -1;
                public Color32[] Picture;
                readonly List<(double much, string where)> all = new List<(double, string)>();

                public void See(double much, string where, Func<Color32[]> picture)
                {
                    all.Add((much, where));
                    if (much <= Most) return;
                    Most = much;
                    Picture = much > .005 ? picture() : null;
                }

                public string Say(int most = 1) => all.Count == 0 ? "not seen from anywhere"
                    : F(Math.Max(0, Most)) + " %" + (Most > .005 ? " (" + string.Join("; ", all.Where(v => v.much > .005).OrderByDescending(v => v.much).Take(most).Select(v => (most > 1 ? F(v.much) + " % " : "") + v.where)) + ")" : "");
            }

            // The corridor's opening from a grid of places a camera may be in, on one side of it: the same moment drawn with the
            // neighbour's pictures and without, the sky walls magenta and the open sky green. Where the two differ off the
            // opening, the neighbour shows past the walls.
            IEnumerable Scan(int n, int k, bool ahead)
            {
                Ready();
                var c = round.Corridors[k];
                var place = CourseViewPlaces();
                int here = place[k] + (ahead ? 0 : 1), other = place[k] + (ahead ? 1 : 0);
                var neighbour = round.Sections.Where((s, i) => place[i] == other).SelectMany(s => s.GetComponentsInChildren<Renderer>(true)).ToArray();
                float mouth = ahead ? 0f : SectionCorridor.Length, on = ahead ? -1f : 1f;
                var anchor = c.TransformPoint(new Vector3(0f, 2.2f, mouth + on));
                int views = 0, off = 0;
                Worst seen = new Worst(), over = new Worst(), rim = new Worst(), inside = new Worst(), shade = new Worst();
                foreach (float far in new[] { 2.5f, 7f, 15f, 30f })
                    foreach (float side in far < 10f ? new[] { -5f, 0f, 5f } : new[] { -18f, -5f, 0f, 5f, 18f })
                        foreach (float up in far < 20f ? new[] { 1.6f, 4f, 6.5f, 9f } : new[] { 1.6f, 4f, 9f, 18f })
                        {
                            var at = c.TransformPoint(new Vector3(side, up, mouth + on * far));
                            if (Blocked(anchor, at)) { off++; continue; }
                            foreach (float look in far < 10f ? new[] { 4f, 11f } : new[] { 5f })
                            {
                                eye.transform.SetPositionAndRotation(at, Quaternion.LookRotation(c.TransformPoint(new Vector3(0f, look, mouth)) - at));
                                foreach (var f in Frames(3)) yield return f;
                                if (veil.PlaceNow != here) { off++; continue; }
                                views++;
                                var picture = Small();
                                var drawn = neighbour.Where(r => r != null && !r.forceRenderingOff).ToArray();
                                Color32[] with = null, without = null, shaded = null, unshaded = null;
                                Painted(() =>
                                {
                                    var light = eye.GetUniversalAdditionalCameraData();
                                    if (far > 10f) shaded = Small();
                                    light.renderShadows = false;
                                    with = Small();
                                    foreach (var r in drawn) r.forceRenderingOff = true;
                                    without = Small();
                                    light.renderShadows = true;
                                    if (far > 10f) unshaded = Small();
                                    foreach (var r in drawn) r.forceRenderingOff = false;
                                });
                                string where = "z " + F(on * far) + ", x " + F(side) + ", y " + F(up) + ", toward y " + F(look);
                                var found = Count(k, ahead, c, with, without);
                                // Close to the opening and higher than its roof is inside a wall, or over the passage before it.
                                (far > 10f || up < 7f ? seen : over).See(found.seen, where, () => Beside(picture, with, Differ(with, without)));
                                rim.See(found.rim, where, () => Beside(picture, with));
                                inside.See(found.inside, where, () => Beside(picture, with));
                                if (shaded != null) shade.See(Count(k, ahead, c, shaded, unshaded).seen - found.seen, where, () => Beside(picture, Differ(shaded, unshaded)));
                            }
                        }
                string name = "V5 s" + n + " way" + (k + 1) + (ahead ? " on" : " back") + " (from " + (ahead ? round.Sections[k] : round.Sections[k + 1]).DisplayName + ")";
                Check(name, seen.Most <= MostSeen, views + " views, " + off + " left out; the neighbour past the opening at most " + seen.Say(3));
                Log("        from over the roof " + over.Say() + "; sky within 1.5 m round the opening " + rim.Say() + ", in it " + inside.Say() + "; the neighbour's shadow " + shade.Say());
                string file = "v5_s" + n + "_way" + (k + 1) + (ahead ? "_on" : "_back");
                if (seen.Most > MostSeen) Save(seen.Picture, file + "_seen");
                if (rim.Most > .02) Save(rim.Picture, file + "_rim");
                if (inside.Most > .02) Save(inside.Picture, file + "_in");
                if (shade.Most > 1) Save(shade.Picture, file + "_shade");
            }

            // From inside a corridor with a roof toward the frames of both its ends: the sky seen there.
            IEnumerable Joints(int n, int k)
            {
                Ready();
                var c = round.Corridors[k];
                foreach (bool ahead in new[] { false, true })
                {
                    float mouth = ahead ? SectionCorridor.Length : 0f, on = ahead ? -1f : 1f;
                    var sky = new Worst();
                    foreach (float far in new[] { 3f, 7f })
                        foreach (float side in new[] { -5f, 0f, 5f })
                            foreach (float up in new[] { 1.6f, 4f })
                                foreach (var to in new[] { new Vector2(-6f, 3f), new Vector2(0f, 7f), new Vector2(6f, 3f) })
                                {
                                    var at = c.TransformPoint(new Vector3(side, up, mouth + on * far));
                                    eye.transform.SetPositionAndRotation(at, Quaternion.LookRotation(c.TransformPoint(new Vector3(to.x, to.y, mouth)) - at));
                                    foreach (var f in Frames(2)) yield return f;
                                    var picture = Small();
                                    Color32[] painted = null;
                                    Painted(() => painted = Small());
                                    sky.See(100.0 * painted.Count(p => Wall(p) || Open(p)) / painted.Length, F(far) + " m before it, x " + F(side) + ", y " + F(up) + ", toward x " + F(to.x) + ", y " + F(to.y),
                                        () => Beside(picture, painted));
                                }
                    Log("      V6 s" + n + " way" + (k + 1) + (ahead ? " exit (" + round.Sections[k + 1].DisplayName : " entry (" + round.Sections[k].DisplayName) + "): sky from inside the corridor at most " + sky.Say());
                    if (sky.Most > .02) Save(sky.Picture, "v6_s" + n + "_way" + (k + 1) + (ahead ? "_exit" : "_entry"));
                }
            }

            void Ready()
            {
                if (small != null) return;
                small = new RenderTexture(ScanWidth, ScanHeight, 24, RenderTextureFormat.ARGB32);
                small.Create();
                smallRead = new Texture2D(ScanWidth, ScanHeight, TextureFormat.RGB24, false);
                wallPaint = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.magenta };
            }

            // Pictures with the sky walls that are up now in magenta, the open sky in green and no fog.
            void Painted(Action pictures)
            {
                var walls = round.GetComponentsInChildren<SectionCourtSky>().Select(w => w.GetComponent<MeshRenderer>()).Where(r => r.enabled).ToArray();
                var paints = walls.Select(r => r.sharedMaterial).ToArray();
                bool fog = RenderSettings.fog;
                RenderSettings.fog = false;
                eye.clearFlags = CameraClearFlags.SolidColor;
                eye.backgroundColor = Color.green;
                foreach (var r in walls) r.sharedMaterial = wallPaint;
                pictures();
                for (int i = 0; i < walls.Length; i++) walls[i].sharedMaterial = paints[i];
                eye.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.fog = fog;
            }

            static bool Wall(Color32 p) => p.r > 170 && p.b > 170 && p.g < 90;
            static bool Open(Color32 p) => p.g > 170 && p.r < 90 && p.b < 90;
            static bool Differs(Color32 a, Color32 b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 45;

            static Color32[] Differ(Color32[] a, Color32[] b)
            {
                var mask = new Color32[a.Length];
                for (int i = 0; i < a.Length; i++) mask[i] = Differs(a[i], b[i]) ? new Color32(255, 40, 40, 255) : new Color32((byte)(a[i].r / 3), (byte)(a[i].g / 3), (byte)(a[i].b / 3), 255);
                return mask;
            }

            // Does anything a camera does not look past stand between the two, or at the second?
            static bool Blocked(Vector3 from, Vector3 to)
            {
                bool Stops(Collider c) => (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic) && c.GetComponentInParent<CameraSeeThrough>() == null;
                foreach (var hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (Stops(hit.collider)) return true;
                return Physics.OverlapSphere(to, .25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(Stops);
            }

            Color32[] Small()
            {
                var request = new RenderPipeline.StandardRequest { destination = small };
                if (RenderPipeline.SupportsRenderRequest(eye, request)) RenderPipeline.SubmitRenderRequest(eye, request);
                var before = RenderTexture.active;
                RenderTexture.active = small;
                smallRead.ReadPixels(new Rect(0f, 0f, ScanWidth, ScanHeight), 0, 0);
                RenderTexture.active = before;
                return smallRead.GetPixels32();
            }

            // Percent of the picture: the neighbour seen past the corridor's opening; sky (the walls', or none at all) in the
            // metre and a half round it, and in it.
            (double seen, double rim, double inside) Count(int way, bool ahead, Transform c, Color32[] with, Color32[] without)
            {
                float tall = Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad), wide = tall * ScanWidth / ScanHeight;
                Vector3 at = c.InverseTransformPoint(eye.transform.position), on = c.InverseTransformDirection(eye.transform.forward),
                        right = c.InverseTransformDirection(eye.transform.right) * wide, up = c.InverseTransformDirection(eye.transform.up) * tall;
                int seen = 0, rim = 0, inside = 0;
                for (int y = 0, i = 0; y < ScanHeight; y++)
                    for (int x = 0; x < ScanWidth; x++, i++)
                    {
                        bool differs = Differs(with[i], without[i]), sky = Wall(with[i]) || Open(with[i]);
                        if (!differs && !sky) continue;
                        var to = on + right * ((x + .5f) / ScanWidth * 2f - 1f) + up * ((y + .5f) / ScanHeight * 2f - 1f);
                        // In a polished floor the opening is seen upside down.
                        bool open = veil.Open(way, ahead, at, to, .15f)
                            || to.y < 0f && veil.Open(way, ahead, new Vector3(at.x, -at.y, at.z), new Vector3(to.x, -to.y, to.z), .15f);
                        if (differs && !open) seen++;
                        if (!sky) continue;
                        if (open) inside++;
                        else if (veil.Open(way, ahead, at, to, 1.5f)) rim++;
                    }
                return (100.0 * seen / with.Length, 100.0 * rim / with.Length, 100.0 * inside / with.Length);
            }

            // Pictures of one size, side by side.
            static Color32[] Beside(params Color32[][] pictures)
            {
                var all = new Color32[pictures.Length * ScanWidth * ScanHeight];
                for (int y = 0; y < ScanHeight; y++)
                    for (int i = 0; i < pictures.Length; i++)
                        Array.Copy(pictures[i], y * ScanWidth, all, (y * pictures.Length + i) * ScanWidth, ScanWidth);
                return all;
            }

            static void Save(Color32[] picture, string name)
            {
                if (picture == null) return;
                var t = new Texture2D(picture.Length / ScanHeight, ScanHeight, TextureFormat.RGB24, false);
                t.SetPixels32(picture);
                File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), t.EncodeToJPG(85));
                Destroy(t);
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
