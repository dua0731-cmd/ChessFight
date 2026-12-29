#if CF_URP
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1178: the spaces at the end of the early and mid obstacle sections, with the mini-games in them (SectionCourt), seen
    // and measured in Unity: Play Mode, offline, each section and mini-game built as a round builds them (PawnRushRound on a
    // section set of its own), under the game's own light.
    //   C1  every pair stands: the court is there, the mini-game right on the section's exit, nothing red on the console
    //   C2  the floor goes on from the section into the court, and from either team's door to the next section: a ray every
    //       0.25 m, no hole, no step over 0.35 m
    //   C3  the player pawn runs from the section into the court, and, the mini-game completed, from either team's door on
    //   C4  how bright the way is: the game camera's picture every 2 m, from the section's last 20 m into the court
    //   C5  what it costs: the same views with the court, and with the mini-game's own room and corridor as before R1178
    //   C6  what flickers: a picture against one taken 4 mm further on (faces laid on one another change places)
    //   C7  with -courtCost: what C5's time goes on, each view timed with one thing left out at a time
    //   C8  the wall with the sky on it that hides the next section (SectionCourtSky): that it cannot be told from the sky
    //   C9  with -courtCamera, and nothing else then: the follow camera over the seams (SectionCourtCheck.Camera.cs)
    //   C10 with -courtFalls, and nothing else then: the follow camera while the pawn falls, in every section (SectionCourtCheck.Falls.cs)
    //   C11 the name boards' posts stand on the floor, every pair; with -courtSigns nothing else: every court and every mini-game once
    // C1 and the first two pictures for every pair; the rest for each section's first mini-game. Nobody plays it: how it
    // looks and feels is for a person.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.SectionCourtCheck.RunBatch -logFile <file>
    //         [-courtSections 1-1,2-4] [-courtGames C,H] [-courtCost] [-courtCamera] [-courtFalls] [-courtSigns]
    //   (Tools/Run-SectionCourts.ps1 does it on a copy of the project)
    // With -courtReveal nothing is checked: the mini-games' pictures for the course reveal are taken, in the courts, into
    // Logs/SectionCourts/reveal under the names Resources/Loading/CourseReveal has them by.
    // With -courtPassages the passages behind the mini-games are looked at instead (R1192, SectionCourtCheck.Passages.cs), with
    // -courtFilm they are filmed (SectionCourtCheck.Film.cs).
    // Results: Logs/SectionCourts/report.txt, <section>_<game>_<view>.jpg, sheet_early.jpg and sheet_mid.jpg; for each
    // section's first mini-game all its views on one picture (views_<section>.jpg) and the way in as the game camera sees it
    // (way_<section>.jpg, C4's pictures).
    [InitializeOnLoad]
    public static partial class SectionCourtCheck
    {
        const string ActiveKey = "ChessFight.R1178.Courts.Play", ExitKey = "ChessFight.R1178.Courts.Exit", BadKey = "ChessFight.R1178.Courts.Bad";
        const string Folder = "Logs/SectionCourts", RevealFolder = Folder + "/reveal", ScenePath = "Assets/Scenes/PawnRush_Sections.unity",
            SetPath = "Assets/Settings/PawnRushSections.asset", PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
        const int Width = 1600, Height = 900, ThumbWidth = 480, ThumbHeight = 270, PageWidth = 800, PageHeight = 450, Seed = 7;
        const float MostStep = .35f, MostJump = .15f;
        const double GiveUp = 2400;   // real seconds in Play Mode

        static int bad;
        static double began;

        static SectionCourtCheck()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
                {
                    bad = 0;
                    began = EditorApplication.timeSinceStartup;
                    EditorApplication.update += Watch;
                    new GameObject("Section court check").AddComponent<Runner>();
                }
                if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
            };
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Section Courts (Play)", false, 232)]
        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.jpg").Concat(Directory.GetFiles(Folder, "*.mp4"))) File.Delete(old);
            if (Directory.Exists(RevealFolder)) Directory.Delete(RevealFolder, true);
            File.WriteAllText(Path.Combine(Folder, "report.txt"), "R1178 section courts (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), Play, offline, " + SystemInfo.graphicsDeviceName + "\n");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // The scene's own round, playtest and camera off: the rounds come in one at a time.
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Pawn Rush Round" || go.name == "Playtest" || go.name == "Main Camera") go.SetActive(false);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(BadKey, 1);
            EditorApplication.isPlaying = true;
        }

        // A run that hangs ends here with what it had, rather than hold the copy of the project.
        static void Watch()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Watch; return; }
            // The console's Error Pause (an editor setting of the PC) stops Play at any error, the editor's own too.
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (EditorApplication.timeSinceStartup - began < GiveUp) return;
            Check("C0 run", false, "not done after " + F(GiveUp) + " s");
            End();
        }

        static void End()
        {
            EditorApplication.update -= Watch;
            Time.timeScale = 1f;
            SessionState.SetInt(BadKey, bad);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int n = SessionState.GetInt(BadKey, 1);
            Log(n == 0 ? "ALL PASS" : n + " FAILED");
            if (Application.isBatchMode) EditorApplication.Exit(n == 0 ? 0 : 1);
        }

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, "report.txt"), line + "\n");
            Debug.Log("[SectionCourts] " + line);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) bad++;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static string[] Asked(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : new string[0];
        }

        // "Early_1-1_RoyalWaterGarden" -> "1-1", "Early_MG_C_MoatDrawbridge" -> "C"
        static string Short(GameObject prefab)
        {
            var parts = prefab.name.Split('_');
            return parts.Length > 2 && parts[1] == "MG" ? parts[2] : parts.Length > 1 ? parts[1] : prefab.name;
        }

        sealed class Pawn
        {
            public GameObject go;
            public ICharacterDriver driver;
            public Rigidbody hips;
        }

        sealed class Trip
        {
            public bool there;
            public float seconds;
            public string end = "";
        }

        sealed class Step
        {
            public float high;
            public Vector3 at;
            public override string ToString() => "largest step " + F(high) + " m" + (high > .02f ? " at " + at.ToString("F1") : "");
        }

        sealed partial class Runner : MonoBehaviour
        {
            readonly List<string> red = new List<string>();
            readonly Dictionary<string, Color32[]> thumbs = new Dictionary<string, Color32[]>();
            List<Color32[]> page;    // the views of the pair at hand, for its section's one picture
            Camera eye;
            RenderTexture full, small, thumb, half, tiny;
            RenderTexture drawn;     // a picture is drawn into this and copied into `full` (ToolPicture)
            Texture2D fullRead, smallRead, thumbRead, halfRead, tinyRead;
            PawnRushRound round;
            PawnRushSectionSet slots;
            GameObject shelf;        // sections without their court, to compare with (never awake)

            PawnRushSection Before => round.Sections[0];
            PawnRushSection Game => round.Sections[Mathf.Min(1, round.Sections.Count - 1)];   // (C10: the section alone)

            // The court's frame: the section's exit, the way on +z.
            Vector3 W(float x, float y, float z) { var at = Game.EntryWorld; return at.position + at.rotation * new Vector3(x, y, z); }
            Vector3 L(Vector3 world) { var at = Game.EntryWorld; return Quaternion.Inverse(at.rotation) * (world - at.position); }

            void Heard(string message, string stack, LogType type)
            {
                if (type == LogType.Log || type == LogType.Warning) return;
                string line = message.Split('\n')[0];
                if (!red.Contains(line)) red.Add(line);
            }

            void OnDestroy()
            {
                Application.logMessageReceived -= Heard;
                KillVolume.Entered -= Took;
                foreach (var rt in new[] { full, small, thumb, half, tiny, drawn }) if (rt != null) rt.Release();
            }

            IEnumerator Start()
            {
                Application.runInBackground = true;   // or a batch Unity, never in front, stands still
                Application.targetFrameRate = -1;
                Application.logMessageReceived += Heard;
                yield return Safely("C0 run", Work());
                End();
            }

            // Runs `work` and the enumerators it yields; an exception in any of them ends that work alone, said in the report.
            IEnumerator Safely(string name, IEnumerator work)
            {
                var stack = new Stack<IEnumerator>();
                stack.Push(work);
                while (stack.Count > 0)
                {
                    bool more;
                    object now = null;
                    try
                    {
                        more = stack.Peek().MoveNext();
                        if (more) now = stack.Peek().Current;
                    }
                    catch (Exception e)
                    {
                        Check(name, false, e.ToString());
                        yield break;
                    }
                    if (!more) stack.Pop();
                    else if (now is IEnumerator inner) stack.Push(inner);
                    else yield return now;
                }
            }

            IEnumerator Work()
            {
                Eye();
                var set = AssetDatabase.LoadAssetAtPath<PawnRushSectionSet>(SetPath);
                string[] sections = Asked("-courtSections"), games = Asked("-courtGames");
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-courtReveal") >= 0)
                {
                    yield return Reveal(set, games);
                    yield break;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-courtCamera") >= 0)
                {
                    yield return Seams(set, sections, games);
                    yield break;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-courtFalls") >= 0)
                {
                    yield return Falls(set, sections);
                    yield break;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-courtPassages") >= 0)
                {
                    yield return Passages(set, sections);
                    yield break;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-courtFilm") >= 0)
                {
                    yield return Films(set, sections);
                    yield break;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-courtSigns") >= 0)
                {
                    yield return Signs(set, sections, games);
                    yield break;
                }
                int pairs = 0;
                foreach (int slot in new[] { 0, 2 })
                {
                    var names = new List<string>();
                    var kinds = set[slot + 1].prefabs.Where(p => p != null && (games.Length == 0 || games.Contains(Short(p)))).ToArray();
                    // the sections a round draws, and those a room's manager may pick (the slot's drafts)
                    foreach (var section in set[slot].prefabs.Concat(set[slot].drafts).Where(p => p != null && p.GetComponent<SectionCourt>() != null &&
                                                                                                 (sections.Length == 0 || sections.Contains(Short(p)))))
                    {
                        names.Add(Short(section));
                        for (int i = 0; i < kinds.Length; i++)
                        {
                            // The first mini-game with the section after it, for the way on; the others end at their own exit.
                            var next = i == 0 ? set[slot + 2].prefabs.FirstOrDefault(p => p != null) : null;
                            string pair = Short(section) + "_" + Short(kinds[i]);
                            yield return Safely("C0 " + pair, Pair(pair, slot, section, kinds[i], next, i == 0));
                            pairs++;
                            yield return Clear();
                        }
                    }
                    Sheet(slot == 0 ? "sheet_early" : "sheet_mid", names, kinds.Select(Short).ToList());
                }
                Check("C0 pairs", pairs > 0, pairs + " looked at");
            }

            // ------------------------------------------------------------------------------- the course reveal's pictures

            // Each mini-game in the court of a section the match draws (12-25), both of a slot's courts shown. From the court's
            // near right corner, high up (the user, R562: "오른쪽 모서리 상단에서 찍어야 돼"), over the game to the wall with the
            // great gate and both teams' doors; A a little to the left (a banner stand at the edge), E from right under
            // the ceiling and nearer the middle, where the king's gate shows between the bookcases.
            static readonly Vector3 Corner = new Vector3(18.6f, 8.6f, 1.4f), Gates = new Vector3(-4f, 3.9f, 25f);
            static readonly (string game, string section, Vector3 eye, Vector3 target)[] Reveals =
            {
                ("A", "1-2", Corner, new Vector3(-5.6f, 3.9f, 25f)), ("C", "1-1", Corner, Gates), ("D", "1-2", Corner, Gates),
                ("B", "2-1", Corner, Gates), ("E", "2-4", new Vector3(10f, 11.5f, 1.3f), new Vector3(-1.6f, 2.6f, 24f)), ("F", "2-1", Corner, Gates),
                ("G", "2-4", Corner, Gates), ("H", "2-1", Corner, Gates), ("I", "2-4", Corner, Gates), ("J", "2-4", Corner, Gates),
            };

            // Left out, as in the first set (R562, the user: "vfx 글자, 판 기물 승격 등등 임시로 지워 주고"): the signs, the
            // promotion pad, the chess pieces and their marks; and every word, particle and beam (Loose).
            static readonly string[] LeftOut =
            {
                "DEC_GameSign", "DEC_GateProgress", "Promotion pad", "Statue ", "Piece ", "Target mark ", "Press ring ", "King ring",
                "Rook in the way ", "King sled", "Attacker ", "Block diamond",
            };

            static bool Piece(string name) => LeftOut.Any(n => name.StartsWith(n, StringComparison.Ordinal)) ||
                name.StartsWith("King ", StringComparison.Ordinal) && name.Length > 5 && char.IsDigit(name[5]);   // H's "King 1" and on

            static bool Loose(Renderer r) => r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer || r.GetComponent<TextMesh>() != null;

            // Drawn twice as large and brought down, for the edges.
            IEnumerator Reveal(PawnRushSectionSet set, string[] games)
            {
                const int PictureWidth = 1440, PictureHeight = 810;
                Directory.CreateDirectory(RevealFolder);
                var pipe = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                RenderTexture large = Texture(PictureWidth * 2, PictureHeight * 2, 24, pipe != null ? pipe.msaaSampleCount : 1), picture = Texture(PictureWidth, PictureHeight, 0, 1);
                large.filterMode = FilterMode.Bilinear;
                var read = new Texture2D(PictureWidth, PictureHeight, TextureFormat.RGB24, false);
                MiniGameMirrorGlass.Size = new Vector2Int(PictureWidth, PictureHeight);   // F's mirror doors: a batch run has a tiny screen
                int taken = 0;
                foreach (int slot in new[] { 0, 2 })
                    foreach (var game in set[slot + 1].prefabs.Where(p => p != null && (games.Length == 0 || games.Contains(Short(p)))))
                    {
                        var view = Reveals.FirstOrDefault(r => r.game == Short(game));
                        var section = set[slot].prefabs.Concat(set[slot].drafts).FirstOrDefault(p => p != null && p.GetComponent<SectionCourt>() != null && Short(p) == view.section);
                        if (section == null) { Check("reveal " + Short(game), false, "no section " + view.section + " for it"); continue; }
                        red.Clear();
                        // the section after it too: D's portcullis is seen through
                        yield return Build(slot, section, game, set[slot + 2].prefabs.FirstOrDefault(p => p != null));
                        yield return new WaitForSeconds(2f);
                        Time.timeScale = 0f;
                        // (not only switched off: J's Update switches its target marks on again)
                        foreach (var t in Game.GetComponentsInChildren<Transform>(true).Where(t => Piece(t.name)).ToArray())
                        {
                            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
                            t.gameObject.SetActive(false);
                        }
                        foreach (var r in Game.GetComponentsInChildren<Renderer>(true))
                            if (Loose(r)) r.forceRenderingOff = true;
                        Vector3 from = W(view.eye.x, view.eye.y, view.eye.z), at = W(view.target.x, view.target.y, view.target.z);
                        eye.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                        eye.fieldOfView = 62f;
                        GameProbes.Now(eye);
                        for (int i = 0; i < 12; i++) { Draw(large); yield return null; }
                        Graphics.Blit(large, picture);
                        Read(picture, read);
                        File.WriteAllBytes(Path.Combine(RevealFolder, game.name + ".jpg"), read.EncodeToJPG(90));
                        var dock = Game.GetComponent<SectionCourtDock>();
                        string glare = Glare(read);
                        Check("reveal " + Short(game), dock != null && dock.Court != null && red.Count == 0 && glare == "", game.name + ".jpg in " + (dock != null ? dock.CourtId : "no court") +
                            ", light " + F(Luma(picture, read)) + glare + (red.Count == 0 ? "" : "; errors: " + string.Join(" | ", red.Take(4))));
                        taken++;
                        yield return Clear();
                    }
                Check("reveal", taken > 0, taken + " pictures in " + RevealFolder);
                MiniGameMirrorGlass.Size = Vector2Int.zero;
                large.Release();
                picture.Release();
            }

            // A patch of a picture burnt out in colour (12-25: a gold pool on the floor of E's first picture): how large and
            // where (pixels from the top left), and the lamps it goes with - each put out alone, and what that takes from it.
            // "" where there is none.
            string Glare(Texture2D picture)
            {
                const int Cell = 30, Least = 9;
                var pixels = picture.GetPixels32();
                var burnt = new List<Vector2>();
                for (int y = 0; y + Cell <= picture.height; y += Cell)
                    for (int x = 0; x + Cell <= picture.width; x += Cell)
                    {
                        int r = 0, g = 0, b = 0, n = 0;
                        for (int j = 0; j < Cell; j += 3)
                            for (int i = 0; i < Cell; i += 3, n++)
                            {
                                var p = pixels[(y + j) * picture.width + x + i];
                                r += p.r; g += p.g; b += p.b;
                            }
                        if (r > 235 * n && g > 200 * n && b < 165 * n) burnt.Add(new Vector2(x + Cell * .5f, y + Cell * .5f));
                    }
                if (burnt.Count < Least) return "";
                var middle = burnt.Aggregate(Vector2.zero, (sum, p) => sum + p) / burnt.Count;
                middle = burnt.OrderBy(p => (p - middle).sqrMagnitude).First();
                var frame = Before.ExitWorld;
                string Where(Vector3 at) => Quaternion.Inverse(frame.rotation) * (at - frame.position) + "";
                string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
                float Patch()
                {
                    Draw(small);
                    Read(small, smallRead);
                    int px = Mathf.RoundToInt(middle.x / picture.width * small.width), py = Mathf.RoundToInt(middle.y / picture.height * small.height), n = 0;
                    float sum = 0f;
                    for (int y = Mathf.Max(0, py - 4); y <= Mathf.Min(small.height - 1, py + 4); y++)
                        for (int x = Mathf.Max(0, px - 4); x <= Mathf.Min(small.width - 1, px + 4); x++, n++)
                            sum += smallRead.GetPixel(x, y).grayscale;
                    return sum / n;
                }
                float with = Patch();
                var share = new List<(float takes, string what)>();
                foreach (var lamp in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (!lamp.isActiveAndEnabled || lamp.intensity <= 0f) continue;
                    lamp.enabled = false;
                    float takes = with - Patch();
                    lamp.enabled = true;
                    if (takes > .015f) share.Add((takes, Path(lamp.transform) + " " + lamp.type + " at " + Where(lamp.transform.position) + " i " + F(lamp.intensity) + " r " + F(lamp.range) + " " + lamp.color));
                }
                foreach (var probe in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                {
                    if (!probe.isActiveAndEnabled) continue;
                    probe.enabled = false;
                    float takes = with - Patch();
                    probe.enabled = true;
                    if (takes > .015f) share.Add((takes, Path(probe.transform) + " probe at " + Where(probe.transform.position)));
                }
                return "; GLARE " + burnt.Count + " cells round (" + F(middle.x) + ", " + F(picture.height - middle.y) + "), light " + F(with) + ", without " +
                    (share.Count == 0 ? "any one lamp the same" : string.Join(" | ", share.OrderByDescending(s => s.takes).Take(6).Select(s => "-" + F(s.takes) + " " + s.what)));
            }

            // The pictures' camera, as GameLook sets the game's (GfxShots).
            void Eye()
            {
                eye = new GameObject("Section court eye").AddComponent<Camera>();
                eye.tag = "MainCamera";
                eye.nearClipPlane = .1f;
                eye.farClipPlane = 3000f;
                eye.allowHDR = true;
                GameShafts.CaptureCamera = eye;
                var data = eye.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.renderShadows = true;
                ZoneLight.Instant = true;
                var pipe = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                full = Texture(Width, Height, 24, pipe != null ? pipe.msaaSampleCount : 1);
                small = Texture(320, 180, 24, 1);
                thumb = Texture(ThumbWidth, ThumbHeight, 0, 1);
                half = Texture(PageWidth, PageHeight, 0, 1);
                tiny = Texture(4, 4, 0, 1);
                drawn = ToolPicture.Drawn(Width, Height, full.antiAliasing);
                fullRead = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                smallRead = new Texture2D(320, 180, TextureFormat.RGB24, false);
                thumbRead = new Texture2D(ThumbWidth, ThumbHeight, TextureFormat.RGB24, false);
                halfRead = new Texture2D(PageWidth, PageHeight, TextureFormat.RGB24, false);
                tinyRead = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            }

            static RenderTexture Texture(int width, int height, int depth, int samples)
            {
                var made = new RenderTexture(width, height, depth, RenderTextureFormat.ARGB32) { antiAliasing = samples };
                made.Create();
                return made;
            }

            // ----------------------------------------------------------------------------------------------- the round

            // A round of these prefabs from `slot` on, dressed, in its light.
            IEnumerator Build(int slot, params GameObject[] prefabs)
            {
                slots = ScriptableObject.CreateInstance<PawnRushSectionSet>();
                for (int i = 0; i < slots.SlotCount; i++)
                {
                    int k = i - slot;
                    slots[i].prefabs = k >= 0 && k < prefabs.Length && prefabs[k] != null ? new[] { prefabs[k] } : new GameObject[0];
                    slots[i].drafts = new GameObject[0];
                }
                var go = new GameObject("Section court round");
                go.SetActive(false);
                round = go.AddComponent<PawnRushRound>();
                var fields = new SerializedObject(round);
                fields.FindProperty("set").objectReferenceValue = slots;
                fields.FindProperty("buildOnAwake").boolValue = false;
                fields.FindProperty("startSpots").boolValue = false;
                fields.ApplyModifiedPropertiesWithoutUndo();
                go.SetActive(true);
                Time.timeScale = 1f;
                round.Build(Seed);
                for (int i = 0; i < 40; i++) yield return null;   // Awake and Start dress the sections; what moves settles
                GameSurfaces.Dress(GameSurfaces.LitOn);
                GameGrass.Grow();
                GfxSections.Find();
                Physics.SyncTransforms();
                yield return null;
            }

            IEnumerator Clear()
            {
                Time.timeScale = 1f;
                if (round != null) Destroy(round.gameObject);
                if (slots != null) Destroy(slots);
                if (shelf != null) Destroy(shelf);
                round = null;
                yield return null;
                yield return null;
                yield return Resources.UnloadUnusedAssets();
            }

            IEnumerator Pair(string pair, int slot, GameObject section, GameObject game, GameObject next, bool all)
            {
                red.Clear();
                page = all ? new List<Color32[]>() : null;
                yield return Build(slot, section, game, next);
                var dock = Game.GetComponent<SectionCourtDock>();
                float apart = Vector3.Distance(Before.ExitWorld.position, Game.EntryWorld.position);
                bool stands = dock != null && dock.Court != null && apart < .01f;

                Time.timeScale = 0f;
                yield return Shot(pair, "1_from_the_section", Back(3.3f, 9f), W(0f, 4.2f, 14f), 60f, true);
                yield return Shot(pair, "2_inside", W(0f, 3.4f, 2.5f), W(0f, 5.2f, 24f), 60f, true);
                if (all)
                {
                    yield return Shot(pair, "3_corner", W(-19f, 8.5f, 3f), W(6f, 3f, 24f), 66f);
                    yield return Shot(pair, "4_back", W(0f, 4.2f, 23f), W(0f, 3.6f, -6f), 66f);
                    if (dock != null && dock.Court != null) yield return Sky(pair, dock.Court);
                    yield return Bright(pair);
                }
                Time.timeScale = 1f;
                if (all)
                {
                    Into(pair);
                    yield return Walk(pair);
                }
                Check("C1 " + pair, stands && red.Count == 0, (stands ? "in " + dock.CourtId : "no court, or " + F(apart) + " m off the exit") +
                    (red.Count == 0 ? "" : "; " + red.Count + " errors: " + string.Join(" | ", red.Take(4))));
                Feet(pair);
                if (!all) yield break;
                yield return Cost(pair, slot, section, game, next);
                Together("views_" + Short(section), page, 4, PageWidth, PageHeight);
            }

            // Only the name boards, soon done: every court once and every mini-game once, not every pair (a post's length is
            // the court's, a board's height the game's).
            IEnumerator Signs(PawnRushSectionSet set, string[] sections, string[] games)
            {
                foreach (int slot in new[] { 0, 2 })
                {
                    var kinds = set[slot + 1].prefabs.Where(p => p != null && (games.Length == 0 || games.Contains(Short(p)))).ToArray();
                    var courts = set[slot].prefabs.Concat(set[slot].drafts).Where(p => p != null && p.GetComponent<SectionCourt>() != null &&
                                                                                      (sections.Length == 0 || sections.Contains(Short(p)))).ToArray();
                    if (kinds.Length == 0 || courts.Length == 0) continue;
                    for (int i = 0; i < Mathf.Max(kinds.Length, courts.Length); i++)
                    {
                        GameObject section = courts[i % courts.Length], game = kinds[i % kinds.Length];
                        string pair = Short(section) + "_" + Short(game);
                        yield return Build(slot, section, game);
                        Feet(pair);
                        Time.timeScale = 0f;
                        yield return Shot(pair, "sign", W(-6.2f, 2.2f, .9f), W(-11.4f, 1.6f, 3.6f), 72f);
                        yield return Clear();
                    }
                }
            }

            // The name boards' posts stand on the floor (the user, 12-27: they hung .4 m over it): the lowest point of each
            // frame's model against the floor's body beside its two posts.
            void Feet(string pair)
            {
                int frames = 0;
                float worst = 0f;
                foreach (var frame in Game.GetComponentsInChildren<Transform>(true).Where(t => t.name == SectionCourtDock.FrameName))
                {
                    var drawn = frame.GetComponentsInChildren<Renderer>(true);
                    if (drawn.Length == 0) continue;
                    frames++;
                    float foot = drawn.Min(r => r.bounds.min.y);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        // (beside the post, not over it: its own body is there)
                        var from = frame.TransformPoint(new Vector3(side * 3.5f, -2.5f, 0f));
                        // the floor that is seen: C has a hidden slope over it, for the feet only (MiniGameModels.CurbRamps)
                        float gap = 9f;
                        foreach (var hit in Physics.RaycastAll(from, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                        {
                            if (hit.collider.name == "Curb ramp") continue;
                            gap = foot - hit.point.y;
                            break;
                        }
                        if (Mathf.Abs(gap) > Mathf.Abs(worst)) worst = gap;
                    }
                }
                Check("C11 " + pair + " sign posts on the floor", frames == 2 && Mathf.Abs(worst) < .03f, frames + " boards, their feet at most " + F(worst) + " m off the floor");
            }

            // ----------------------------------------------------------------------------------------------- C2, C3: the way

            void Into(string pair)
            {
                string wrong = "";
                var step = new Step();
                foreach (float x in new[] { -1f, 1f })
                    wrong += Floor(new List<Vector3> { W(x, 0f, -6f), W(x, 0f, 2f) }, step);
                // the middle by the section's own way: a wall may stand there (2-6's last partition, its doorways beside it)
                var middle = Tail(6f);
                middle.Add(W(0f, 0f, 2f));
                wrong += Floor(middle, step);
                Check("C2 " + pair + " floor into the court", wrong.Length == 0 && step.high <= MostStep, step + wrong);
            }

            // The section's own way, null where it has none. In 2-6 it goes by the west portrait of each partition, and this
            // round's door may be the east one (the other is a chute down): by the door there is.
            List<Vector3> Way()
            {
                var path = Before.GetComponentInChildren<ProgressPath>(true);
                var way = path != null ? path.World(Teams.White) : null;
                var rooms = Before.GetComponentInChildren<PortraitRooms>(true);
                if (way == null || rooms == null) return way;
                var frame = Before.transform;
                for (int i = 0; i < way.Count; i++)
                {
                    var at = frame.InverseTransformPoint(way[i]);
                    for (int p = 0; p < PortraitGalleryTimes.PartitionZ.Length; p++)
                        if (at.z > PortraitGalleryTimes.PartitionZ[p] - 1f && at.z < PortraitGalleryTimes.PartitionZ[p] + PortraitGalleryTimes.PartT + .7f &&
                            Mathf.Abs(at.x - PortraitGalleryTimes.DoorWest[p]) < .1f)
                            way[i] = frame.TransformPoint(new Vector3(PortraitGalleryTimes.DoorX(p, rooms.Door(p)), at.y, at.z));
                }
                return way;
            }

            // The section's own way over its last `metres`, its turns kept, to just before the exit.
            List<Vector3> Tail(float metres)
            {
                var way = Way();
                if (way == null || way.Count < 2) return new List<Vector3> { W(0f, 0f, -metres), W(0f, 0f, -.5f) };
                float length = ProgressPath.Length(way), start = Mathf.Max(0f, length - metres), d = 0f;
                var tail = new List<Vector3> { PointAt(way, start) };
                for (int i = 1; i < way.Count; i++)
                {
                    d += Vector3.Distance(way[i - 1], way[i]);
                    if (d > start + .1f && L(way[i]).z < -.6f) tail.Add(way[i]);
                }
                tail.Add(W(0f, 0f, -.5f));
                return tail;
            }

            // Rays every 0.25 m along a way: the holes found, and the largest step from one to the next.
            string Floor(List<Vector3> way, Step step)
            {
                string holes = "";
                float last = float.NaN, length = ProgressPath.Length(way);
                for (float d = 0f; d <= length; d += .25f)
                {
                    var at = PointAt(way, d);
                    if (!Physics.Raycast(at + Vector3.up * 1.6f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (holes.Length < 200) holes += "; no floor at " + L(at).ToString("F1");
                        last = float.NaN;
                        continue;
                    }
                    if (!float.IsNaN(last) && Mathf.Abs(hit.point.y - last) > step.high)
                    {
                        step.high = Mathf.Abs(hit.point.y - last);
                        step.at = L(hit.point);
                    }
                    last = hit.point.y;
                }
                return holes;
            }

            static Vector3 PointAt(List<Vector3> way, float distance)
            {
                for (int i = 1; i < way.Count; i++)
                {
                    float leg = Vector3.Distance(way[i - 1], way[i]);
                    if (distance <= leg) return Vector3.Lerp(way[i - 1], way[i], leg > 0f ? distance / leg : 0f);
                    distance -= leg;
                }
                return way[way.Count - 1];
            }

            IEnumerator Walk(string pair)
            {
                // The section's own way to its exit, its last 8 m with their turns, and on into white's half of the court.
                var way = Tail(8f);
                way.Add(W(-5f, 0f, 4f));
                var trip = new Trip();
                yield return Run(trip, Teams.White, way);
                Check("C3 " + pair + " into the court", trip.there, F(trip.seconds) + " s" + trip.end);

                var stations = Game.GetComponent<MiniGameSection>().Stations.Where(s => s != null).ToArray();
                yield return OpenDoors(stations);
                foreach (var station in stations)
                {
                    string team = station.Team == Teams.White ? "white" : "black";
                    var on = On(station);
                    var step = new Step();
                    string wrong = Floor(on, step);
                    Check("C2 " + pair + " floor from the " + team + " door on", wrong.Length == 0 && step.high <= MostStep, step + wrong);
                    trip = new Trip();
                    yield return Run(trip, station.Team, on);
                    Check("C3 " + pair + " from the " + team + " door on", trip.there, F(trip.seconds) + " s" + trip.end);
                    if (station.Team != Teams.White) continue;
                    Time.timeScale = 0f;
                    var exit = Game.ExitWorld;
                    float x = L(station.Gate.transform.position).x, doorZ = L(station.Gate.transform.position).z;
                    yield return Shot(pair, "5_the_door", W(x, 3.2f, doorZ - 8f), W(x, 2.4f, doorZ + 4f), 60f);
                    yield return Shot(pair, "6_the_way_on", W(x * .95f, 3f, doorZ + 6.3f), W(x * .4f, 2.6f, doorZ + 11.9f), 68f);
                    yield return Shot(pair, "7_the_next", exit.position + exit.rotation * new Vector3(0f, 3.1f, -.2f), exit.position + exit.rotation * new Vector3(0f, 3.1f, 14f), 62f);
                    Time.timeScale = 1f;
                }
            }

            // Both teams' mini-games done, their doors open (C's bridge takes its time).
            static IEnumerator OpenDoors(MissionStation[] stations)
            {
                foreach (var station in stations)
                {
                    if (station.Game != null) station.Game.ForceComplete();
                    station.OpenGateNow();
                }
                Time.timeScale = 4f;
                yield return new WaitForSeconds(20f);
                Time.timeScale = 1f;
            }

            // From 2 m before a team's door through it, the mini-game's own way to its exit, and 5 m into the corridor there is.
            List<Vector3> On(MissionStation station)
            {
                var door = L(station.Gate.transform.position);
                var on = new List<Vector3> { W(door.x, 0f, door.z - 2f), W(door.x, 0f, door.z + 1.5f) };
                var route = Game.GetComponentInChildren<ProgressPath>(true);
                if (route != null) on.AddRange(route.World(station.Team).Where(p => L(p).z > door.z + 1.5f));
                var exit = Game.ExitWorld;
                on.Add(exit.position);
                if (round.Sections.Count > 2) on.Add(exit.position + exit.rotation * new Vector3(0f, 0f, 5f));
                return on;
            }

            // A pawn set down on the way's first point runs it to the last.
            IEnumerator Run(Trip trip, int team, List<Vector3> way)
            {
                Time.timeScale = 1f;
                var pawn = Put(way[0], way[1] - way[0], team);
                yield return new WaitForSeconds(.6f);
                int to = 1, jumps = 0;
                float still = 0f;
                while (trip.seconds < 25f)
                {
                    yield return new WaitForFixedUpdate();
                    trip.seconds += Time.fixedDeltaTime;
                    var at = pawn.hips.position;
                    if (at.y < Mathf.Min(way[to - 1].y, way[to].y) - 2f)
                    {
                        trip.end = ", fell at " + L(at).ToString("F1");
                        break;
                    }
                    var left = way[to] - at;
                    left.y = 0f;
                    if (left.magnitude < .8f && ++to >= way.Count)
                    {
                        trip.there = true;
                        break;
                    }
                    // Held up by something: a jump, as a player would.
                    var speed = pawn.hips.linearVelocity;
                    speed.y = 0f;
                    still = trip.seconds > 1f && speed.magnitude < .7f ? still + Time.fixedDeltaTime : 0f;
                    bool jump = still > .4f;
                    if (jump) { jumps++; still = 0f; }
                    left = way[Mathf.Min(to, way.Count - 1)] - at;
                    left.y = 0f;
                    pawn.driver.SetCommand(new CharacterCommand { Move = left.normalized, Sprint = true, Jump = jump });
                }
                if (!trip.there && trip.end.Length == 0) trip.end = ", stopped at " + L(pawn.hips.position).ToString("F1") + " on the way to " + L(way[to]).ToString("F1");
                if (jumps > 0) trip.end += ", held up " + jumps + " times (jumped)";
                Destroy(pawn.go);
                yield return null;   // (gone at the frame's end: the next look at the floor found the pawn's head)
            }

            static Pawn Put(Vector3 at, Vector3 way, int team)
            {
                if (Physics.Raycast(at + Vector3.up * 1.6f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
                way.y = 0f;
                var go = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), at + Vector3.up * .15f, Quaternion.LookRotation(way));
                var driver = go.GetComponentInChildren<ICharacterDriver>();
                if (driver is ITeamAssignable member) member.AssignTeam(team);
                // The Pawn Rush physics (this assembly does not know the ragdoll's own types).
                var body = go.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c != null && c.GetType().GetProperty("PawnRushPhysics") != null);
                if (body == null) throw new InvalidOperationException("no PawnRushPhysics on the pawn");
                var physics = body.GetType().GetProperty("PawnRushPhysics");
                physics.SetValue(body, Activator.CreateInstance(physics.PropertyType));
                return new Pawn { go = go, driver = driver, hips = driver.FollowTarget.GetComponent<Rigidbody>() };
            }

            // ----------------------------------------------------------------------------------------------- C4: how bright

            // The game's camera behind a pawn that walks from 20 m before the exit to 16 m into the court. The section's end
            // may turn: its own way there where it has one.
            IEnumerator Bright(string pair)
            {
                var way = Way() ?? new List<Vector3> { W(0f, 0f, -30f) };
                way.Add(W(0f, 0f, 0f));
                float exit = ProgressPath.Length(way);
                way.Add(W(0f, 0f, 20f));
                var list = new List<float>();
                var seen = new List<Color32[]>();
                float most = 0f, where = 0f;
                for (float d = -20f; d <= 16f; d += 2f)
                {
                    var at = PointAt(way, Mathf.Max(0f, exit + d));
                    if (Physics.Raycast(at + Vector3.up * 2.5f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
                    var on = PointAt(way, Mathf.Max(0f, exit + d) + 3f) - PointAt(way, Mathf.Max(0f, exit + d - .5f));
                    on.y = 0f;
                    Behind(at, on.sqrMagnitude > 1e-4f ? on.normalized : Before.ExitWorld.rotation * Vector3.forward);
                    for (int i = 0; i < 4; i++) { Draw(small); yield return null; }
                    float luma = Luma(small, smallRead);
                    seen.Add(smallRead.GetPixels32());
                    if (list.Count > 0 && Mathf.Abs(luma - list[list.Count - 1]) > most)
                    {
                        most = Mathf.Abs(luma - list[list.Count - 1]);
                        where = d;
                    }
                    list.Add(luma);
                }
                float section = list.Take(8).Average(), court = list.Skip(11).Average();
                Check("C4 " + pair + " light", most <= MostJump, "section " + F(section) + ", court " + F(court) + " (0 black, 1 white); most in 2 m " + F(most) + " at " + F(where) +
                    " m; every 2 m from -20: " + string.Join(" ", list.Select(v => F(v))));
                Together("way_" + pair.Split('_')[0], seen, 5, small.width, small.height);
            }

            // OrbitCamera in Pawn Rush: 6 m behind, 15 degrees down, 0.6 m over the feet, over the right shoulder (GfxShots).
            void Behind(Vector3 feet, Vector3 way)
            {
                var look = Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(15f, 0f, 0f);
                var pivot = feet + Vector3.up * .6f + Vector3.Cross(Vector3.up, way).normalized * .45f;
                float back = 6f;
                if (Physics.SphereCast(pivot, .2f, -(look * Vector3.forward), out var hit, back, ~0, QueryTriggerInteraction.Ignore)) back = Mathf.Max(1.5f, hit.distance - .05f);
                eye.transform.SetPositionAndRotation(pivot - look * Vector3.forward * back, look);
                eye.fieldOfView = 60f;
            }

            static float Luma(RenderTexture from, Texture2D into)
            {
                Read(from, into);
                double sum = 0;
                var pixels = into.GetPixels32();
                foreach (var p in pixels) sum += .2126 * p.r + .7152 * p.g + .0722 * p.b;
                return (float)(sum / pixels.Length / 255);
            }

            // ----------------------------------------------------------------------------------------------- C8: the sky's wall

            // Up at the sky from the section, and from the court over (or out of) its front, on either side.
            static readonly (string name, Vector3 eye, Vector3 target)[] Skyward =
            {
                ("middle", new Vector3(0f, 4.2f, -6f), new Vector3(0f, 10f, 24f)),
                ("left", new Vector3(-17f, 4.5f, 5f), new Vector3(-19.5f, 9.5f, 25f)),
                ("right", new Vector3(17f, 4.5f, 5f), new Vector3(19.5f, 9.5f, 25f)),
                ("high", Corner, new Vector3(-17f, 5.5f, 25f)),
            };

            // With nothing behind the wall the picture is to be the same with it and without: another blue, or a seam at its
            // edge, would show. Only where the wall is seen (a third picture has it black): fires flicker from one picture to
            // the next. And what it hides: how much of the picture the next section takes up without it.
            IEnumerator Sky(string pair, Transform court)
            {
                var walls = court.GetComponentsInChildren<SectionCourtSky>(true).Select(s => s.GetComponent<Renderer>()).Where(r => r != null).ToList();
                if (walls.Count == 0) yield break;
                var black = new MaterialPropertyBlock();
                black.SetColor("_Tint", Color.black);
                float most = 0f;
                string said = "";
                foreach (var view in Skyward)
                {
                    Stand(view);
                    GameProbes.Now(eye);
                    // asked for at each view: which pictures a section shows can hang on where the camera is (GrandStairHallPicture)
                    yield return null;
                    var beyond = round.Sections.Skip(2).Cast<Component>().Concat(round.Corridors.Where(c => c != null)).SelectMany(c => c.GetComponentsInChildren<Renderer>(true))
                        .Where(r => !r.forceRenderingOff).ToList();
                    foreach (var r in beyond) r.forceRenderingOff = true;
                    for (int i = 0; i < 6; i++) { Draw(full); yield return null; }
                    var with = Taken();
                    foreach (var w in walls) w.SetPropertyBlock(black);
                    yield return null;
                    var marked = Taken();
                    foreach (var w in walls) { w.SetPropertyBlock(null); w.forceRenderingOff = true; }
                    yield return null;
                    var without = Taken();
                    float apart = Apart(with, without, marked, out float seen);
                    most = Mathf.Max(most, apart);
                    foreach (var r in beyond) r.forceRenderingOff = false;
                    for (int i = 0; i < 3; i++) { Draw(full); yield return null; }
                    var bare = Taken();
                    File.WriteAllBytes(Path.Combine(Folder, pair + "_9_sky_" + view.name + "_without_wall.jpg"), fullRead.EncodeToJPG(88));
                    foreach (var w in walls) w.forceRenderingOff = false;
                    yield return null;
                    Apart(bare, Taken(), null, out float hides);
                    File.WriteAllBytes(Path.Combine(Folder, pair + "_9_sky_" + view.name + ".jpg"), fullRead.EncodeToJPG(88));
                    said += "; " + view.name + " " + F(apart) + ", seen on " + F(seen * 100f) + " %, hides " + F(hides * 100f) + " %";
                }
                bool drawn = walls.All(w => w.enabled && w.gameObject.activeInHierarchy);
                Check("C8 " + pair + " sky's wall", drawn && most <= 2f, (drawn ? "" : "not drawn; ") + "most a block of 16 x 16 differs by with nothing behind it, of 255: " + F(most) + said);
            }

            Color32[] Taken()
            {
                Draw(full);
                Read(full, fullRead);
                return fullRead.GetPixels32();
            }

            // The most any block of 16 x 16 pixels differs by in one of its colours' means, and the part of the picture that
            // differs to the eye. With `marked` only the pixels that are far from it count (a quarter of a block at the
            // least), and the part is theirs.
            static float Apart(Color32[] a, Color32[] b, Color32[] marked, out float share)
            {
                const int Size = 16;
                float most = 0f;
                int counted = 0;
                for (int y = 0; y + Size <= Height; y += Size)
                    for (int x = 0; x + Size <= Width; x += Size)
                    {
                        int r = 0, g = 0, bl = 0, n = 0;
                        for (int j = 0; j < Size; j++)
                            for (int i = 0; i < Size; i++)
                            {
                                int at = (y + j) * Width + x + i;
                                Color32 p = a[at], q = b[at];
                                if (marked != null && Far(p, marked[at]) < 120) continue;
                                n++;
                                r += p.r - q.r; g += p.g - q.g; bl += p.b - q.b;
                                if (marked != null || Far(p, q) > 18) counted++;
                            }
                        if (n * 4 >= Size * Size) most = Mathf.Max(most, Mathf.Max(Mathf.Abs(r), Mathf.Max(Mathf.Abs(g), Mathf.Abs(bl))) / (float)n);
                    }
                share = counted / (float)(Width * Height);
                return most;
            }

            static int Far(Color32 p, Color32 q) => Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b);

            // ----------------------------------------------------------------------------------------------- C5: what it costs

            static readonly (string name, Vector3 eye, Vector3 target)[] Views =
            {
                ("before the exit", new Vector3(0f, 3.2f, -3f), new Vector3(0f, 3.6f, 20f)),
                ("inside", new Vector3(0f, 3.4f, 4f), new Vector3(0f, 3.6f, 24f)),
                ("looking back", new Vector3(0f, 4.2f, 23f), new Vector3(0f, 3.4f, -6f)),
            };

            // One frame of each view drawn and waited out on the GPU (more than a game frame, whose CPU and GPU overlap: the
            // difference is what to read), with the court and with the mini-game's own room and corridor. The same section stands
            // beyond in both: the engine draws it through the walls, and it weighs more than the court does. The court is timed
            // before and after the room: whatever else the PC does in those minutes (another Unity, most of all) shows as the
            // difference between its two numbers, and only what is more than that is the court's.
            IEnumerator Cost(string pair, int slot, GameObject section, GameObject game, GameObject next)
            {
                var with = new List<double>();
                Time.timeScale = 0f;
                yield return Clock(with);
                if (Costing) yield return Parts(pair + " with the court");
                yield return Clear();
                shelf = new GameObject("Sections without their court");
                shelf.SetActive(false);
                var bare = Instantiate(section, shelf.transform);
                bare.name = section.name;
                DestroyImmediate(bare.GetComponent<SectionCourt>());
                yield return Build(slot, bare, game, next);
                Time.timeScale = 0f;
                if (Game.GetComponent<SectionCourtDock>() != null) throw new InvalidOperationException("a court without its section's part");
                yield return Shot(pair, "8_as_before_R1178", W(0f, 3.4f, 2.5f), W(0f, 5.2f, 24f), 60f);
                var without = new List<double>();
                yield return Clock(without);
                if (Costing) yield return Parts(pair + " with its own room");
                yield return Clear();
                yield return Build(slot, section, game, next);
                Time.timeScale = 0f;
                var again = new List<double>();
                yield return Clock(again);
                for (int i = 0; i < Views.Length; i++)
                    Log("      C5 " + pair + " " + Views[i].name + ": " + F(with[i]) + " and " + F(again[i]) + " ms a frame with the court, " + F(without[i]) + " ms between them with the mini-game's own room (" + Width + "x" + Height + ")");
            }

            void Stand((string name, Vector3 eye, Vector3 target) view)
            {
                var from = W(view.eye.x, view.eye.y, view.eye.z);
                eye.transform.SetPositionAndRotation(from, Quaternion.LookRotation(W(view.target.x, view.target.y, view.target.z) - from));
                eye.fieldOfView = 60f;
            }

            IEnumerator Clock(List<double> into, (string name, Vector3 eye, Vector3 target)[] views = null)
            {
                foreach (var view in views ?? Views)
                {
                    Stand(view);
                    for (int i = 0; i < 8; i++) { Draw(full); yield return null; }
                    Sync();
                    var times = new List<double>();
                    for (int i = 0; i < 40; i++)
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        Draw(full);
                        Sync();
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        if (i % 8 == 7) yield return null;
                    }
                    times.Sort();
                    into.Add(times[times.Count / 4]);   // the quiet quarter's: what disturbs a frame only ever makes it longer
                }
            }

            // ----------------------------------------------------------------------------------------------- C7: what it goes on

            static bool Costing => Array.IndexOf(Environment.GetCommandLineArgs(), "-courtCost") >= 0;

            // One thing left out of the picture. Said before every frame: the game sets its lights anew each frame.
            sealed class Part
            {
                public string name;
                public Action off, on;
            }

            static Part Lights(string name, List<Light> some)
            {
                if (some.Count == 0) return null;
                return new Part
                {
                    name = name + " (" + some.Count + ")",
                    off = () => { foreach (var l in some) l.enabled = false; },
                    on = () => { foreach (var l in some) l.enabled = true; },
                };
            }

            static Part Unshadowed(string name, List<Light> some)
            {
                var casting = some.Where(l => l.shadows != LightShadows.None).ToList();
                if (casting.Count == 0) return null;
                var was = casting.Select(l => l.shadows).ToList();
                return new Part
                {
                    name = name + " (" + casting.Count + ")",
                    off = () => { foreach (var l in casting) l.shadows = LightShadows.None; },
                    on = () => { for (int i = 0; i < casting.Count; i++) casting[i].shadows = was[i]; },
                };
            }

            static Part Pictures(string name, List<Renderer> some) => some.Count == 0 ? null : new Part
            {
                name = name + " (" + some.Count + ")",
                off = () => { foreach (var r in some) if (r != null) r.forceRenderingOff = true; },
                on = () => { foreach (var r in some) if (r != null) r.forceRenderingOff = false; },
            };

            static Part Casting(string name, List<Renderer> some)
            {
                var casting = some.Where(r => r.shadowCastingMode != ShadowCastingMode.Off).ToList();
                if (casting.Count == 0) return null;
                var was = casting.Select(r => r.shadowCastingMode).ToList();
                return new Part
                {
                    name = name + " (" + casting.Count + ")",
                    off = () => { foreach (var r in casting) if (r != null) r.shadowCastingMode = ShadowCastingMode.Off; },
                    on = () => { for (int i = 0; i < casting.Count; i++) if (casting[i] != null) casting[i].shadowCastingMode = was[i]; },
                };
            }

            // Each view, the whole picture and then with one thing left out at a time, the whole again between them. What a
            // frame gets shorter by is what that thing costs there; in brackets the main thread's part of it.
            IEnumerator Parts(string what)
            {
                Time.timeScale = 0f;
                var dock = Game.GetComponent<SectionCourtDock>();
                var court = dock != null ? dock.Court : null;
                bool InCourt(Component c) => court != null && c.transform.IsChildOf(court);
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled && l.type != LightType.Directional && l.intensity > 0f).ToList();
                var pictures = FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
                bool Of(Component c, Component place) => c.transform.IsChildOf(place.transform);
                bool Planned(Light l) => l.name.StartsWith("Plan ", StringComparison.Ordinal) || l.name.StartsWith("Plaza ", StringComparison.Ordinal);
                var plan = lights.Where(l => InCourt(l) && Planned(l)).ToList();
                var lamps = lights.Where(l => InCourt(l) && !Planned(l)).ToList();
                var games = lights.Where(l => Of(l, Game) && !InCourt(l)).ToList();
                var befores = lights.Where(l => Of(l, Before)).ToList();
                var walls = pictures.Where(InCourt).ToList();
                var things = pictures.Where(r => Of(r, Game) && !InCourt(r)).ToList();
                var section = pictures.Where(r => Of(r, Before)).ToList();
                // The section beyond the gates: the engine draws it behind the court's walls.
                var after = round.Sections.Count > 2 ? round.Sections[2] : null;
                bool Beyond(Component c) => after != null && Of(c, after);
                var nexts = pictures.Where(Beyond).ToList();
                var rest = pictures.Where(r => !Of(r, Game) && !Of(r, Before) && !Beyond(r)).ToList();
                var sun = RenderSettings.sun;
                var data = eye.GetUniversalAdditionalCameraData();
                var parts = new[]
                {
                    Unshadowed("shadows of the court's plan lights", plan), Lights("the court's plan lights", plan),
                    Unshadowed("shadows of the court's lamps", lamps), Lights("the court's lamps", lamps),
                    Unshadowed("shadows of the mini-game's lights", games), Lights("the mini-game's lights", games),
                    Unshadowed("shadows of the section's lights", befores), Lights("the section's lights", befores),
                    Casting("the court as a caster", walls), Pictures("the court's pictures", walls),
                    Casting("the mini-game as a caster", things), Pictures("the mini-game's pictures", things),
                    Casting("the section as a caster", section), Pictures("the section's pictures", section),
                    Lights("the next section's lights", lights.Where(Beyond).ToList()),
                    Casting("the next section as a caster", nexts), Pictures("the next section's pictures", nexts),
                    Pictures("the corridors' pictures and the rest", rest),
                    sun == null ? null : Unshadowed("the sun's shadows", new List<Light> { sun }),
                    new Part { name = "the grade and the bloom", off = () => data.renderPostProcessing = false, on = () => data.renderPostProcessing = true },
                }.Where(p => p != null).ToList();
                foreach (var view in Views)
                {
                    Stand(view);
                    for (int i = 0; i < 8; i++) { Draw(full); yield return null; }
                    var counts = new List<long>();
                    yield return Count(counts);
                    var whole = new double[2];
                    yield return Timed(null, whole);
                    Log("      C7 " + what + ", " + view.name + ": " + F(whole[0]) + " ms (" + F(whole[1]) + "); " +
                        string.Join(", ", Counters.Select((c, i) => c + " " + counts[i])));
                    foreach (var part in parts)
                    {
                        double[] without = new double[2], again = new double[2];
                        yield return Timed(part, without);
                        part.off();
                        yield return Count(counts, part);
                        part.on();
                        yield return Timed(null, again);
                        Log("         - " + part.name + ": " + F((whole[0] + again[0]) / 2 - without[0]) + " ms (" + F((whole[1] + again[1]) / 2 - without[1]) + "), whole +- " +
                            F(Math.Abs(whole[0] - again[0]) / 2) + "; leaves " + string.Join(", ", Counters.Select((c, i) => c + " " + counts[i])));
                        whole = again;
                    }
                }
            }

            static readonly string[] Counters = { "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count" };

            // What the engine counts of one frame of the view.
            IEnumerator Count(List<long> into, Part without = null)
            {
                into.Clear();
                var recorders = Counters.Select(c => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, c)).ToList();
                for (int i = 0; i < 3; i++)
                {
                    without?.off();
                    Draw(full);
                    yield return null;
                }
                foreach (var r in recorders)
                {
                    into.Add(r.LastValue);
                    r.Dispose();
                }
            }

            // The middle one of 32 frames: until the GPU is done, and until the main thread is.
            IEnumerator Timed(Part without, double[] into)
            {
                for (int i = 0; i < 6; i++)
                {
                    without?.off();
                    Draw(full);
                    yield return null;
                }
                Sync();
                List<double> all = new List<double>(), main = new List<double>();
                for (int i = 0; i < 32; i++)
                {
                    without?.off();
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Draw(full);
                    main.Add(watch.Elapsed.TotalMilliseconds);
                    Sync();
                    all.Add(watch.Elapsed.TotalMilliseconds);
                    if (i % 8 == 7) yield return null;
                }
                without?.on();
                all.Sort();
                main.Sort();
                into[0] = all[all.Count / 2];
                into[1] = main[main.Count / 2];
            }

            // Waits until the GPU has drawn everything asked of it so far.
            void Sync()
            {
                Graphics.Blit(full, tiny);
                Read(tiny, tinyRead);
            }

            // ----------------------------------------------------------------------------------------------- pictures

            // From up to `far` m behind the exit, on the section's side, clear of what stands there.
            Vector3 Back(float up, float far)
            {
                var from = W(0f, up, 0f);
                var way = W(0f, up, -1f) - from;
                return from + way * (Physics.SphereCast(from, .3f, way, out var hit, far, ~0, QueryTriggerInteraction.Ignore) ? Mathf.Max(1f, hit.distance - .3f) : far);
            }

            IEnumerator Shot(string pair, string view, Vector3 from, Vector3 at, float field, bool look = false)
            {
                eye.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                eye.fieldOfView = field;
                GameProbes.Now(eye);
                // A few frames there: the zone lights, the shadow cascades and the exposure settle.
                for (int i = 0; i < 8; i++) { Draw(drawn); yield return null; }
                Draw(drawn);
                ToolPicture.Read(drawn, full, fullRead);
                File.WriteAllBytes(Path.Combine(Folder, pair + "_" + view + ".jpg"), fullRead.EncodeToJPG(88));
                Graphics.Blit(full, thumb);
                float luma = Luma(thumb, thumbRead);
                if (page != null)
                {
                    Graphics.Blit(full, half);
                    Read(half, halfRead);
                    page.Add(halfRead.GetPixels32());
                }
                string said = "      picture " + pair + "_" + view + ".jpg, light " + F(luma);
                if (look)
                {
                    thumbs[pair + view[0]] = thumbRead.GetPixels32();
                    var before = fullRead.GetPixels32();
                    eye.transform.position += eye.transform.forward * .004f;
                    Draw(drawn);
                    ToolPicture.Read(drawn, full, fullRead);
                    said += Flicker(before, fullRead.GetPixels32());
                }
                Log(said);
            }

            // C6: blocks of 16 x 16 pixels a third of which changed much for 4 mm of way (an edge moves by less than half a
            // pixel). Water, glass and thin far things may show here too: a list of places to look at.
            static string Flicker(Color32[] a, Color32[] b)
            {
                const int Size = 16;
                int across = Width / Size, down = Height / Size;
                var changed = new int[across * down];
                for (int y = 0; y < down * Size; y++)
                    for (int x = 0; x < across * Size; x++)
                    {
                        Color32 p = a[y * Width + x], q = b[y * Width + x];
                        if (Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b) > 75) changed[y / Size * across + x / Size]++;
                    }
                var blocks = Enumerable.Range(0, changed.Length).Where(i => changed[i] > Size * Size / 3).OrderByDescending(i => changed[i]).ToList();
                // where, in the picture's pixels from its top left
                return blocks.Count == 0 ? "" : ", C6 LOOK: " + blocks.Count + " blocks flicker, at " +
                    string.Join(" ", blocks.Take(5).Select(i => "(" + (i % across * Size + Size / 2) + "," + (Height - i / across * Size - Size / 2) + ")"));
            }

            void Draw(RenderTexture into)
            {
                var request = new RenderPipeline.StandardRequest { destination = into };
                if (RenderPipeline.SupportsRenderRequest(eye, request)) RenderPipeline.SubmitRenderRequest(eye, request);
            }

            static void Read(RenderTexture from, Texture2D into)
            {
                var before = RenderTexture.active;
                RenderTexture.active = from;
                into.ReadPixels(new Rect(0f, 0f, from.width, from.height), 0, 0);
                into.Apply();
                RenderTexture.active = before;
            }

            // Pictures of one size on one, in rows from the top left.
            void Together(string name, List<Color32[]> pictures, int across, int width, int height)
            {
                if (pictures == null || pictures.Count == 0) return;
                int down = (pictures.Count + across - 1) / across;
                var sheet = new Texture2D(across * width, down * height, TextureFormat.RGB24, false);
                sheet.SetPixels32(new Color32[across * width * down * height]);
                for (int i = 0; i < pictures.Count; i++)
                    sheet.SetPixels32(i % across * width, (down - 1 - i / across) * height, width, height, pictures[i]);
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), sheet.EncodeToJPG(80));
                Destroy(sheet);
            }

            // One picture of all: a section a pair of rows (from it, inside), a mini-game a column.
            void Sheet(string name, List<string> sections, List<string> games)
            {
                if (sections.Count == 0 || games.Count == 0) return;
                var sheet = new Texture2D(games.Count * ThumbWidth, sections.Count * 2 * ThumbHeight, TextureFormat.RGB24, false);
                for (int s = 0; s < sections.Count; s++)
                    for (int g = 0; g < games.Count; g++)
                        for (int v = 0; v < 2; v++)
                            if (thumbs.TryGetValue(sections[s] + "_" + games[g] + (v == 0 ? '1' : '2'), out var pixels))
                                sheet.SetPixels32(g * ThumbWidth, (sections.Count * 2 - 1 - s * 2 - v) * ThumbHeight, ThumbWidth, ThumbHeight, pixels);
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), sheet.EncodeToJPG(85));
                Destroy(sheet);
                Log("      " + name + ".jpg: down " + string.Join(", ", sections) + " (two rows each: from the section, inside); across " + string.Join(", ", games));
            }
        }
    }
}
#endif
