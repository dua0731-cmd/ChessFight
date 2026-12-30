#if CF_URP
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WardrobeRules = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the royal wardrobe (R1154) in Play, with its models on and in its own light and grade: RoyalWardrobeBuilder adds
    // RoyalWardrobeDressing and RoyalWardrobeLighting only while playing, so RoyalWardrobeHallShots' Edit-mode pictures show the grey box
    // alone. RookRampartPlayShots' stage (R1153), with the wardrobe's own places: the concept art's (w1 to w6) and the ones the previews
    // outside Unity are taken from (ArtSource/PawnRush/RoyalWardrobe/join/quicklook.py), so that they can lie side by side. Nobody plays,
    // nothing is judged, nothing in the project changed.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalWardrobePlayShots.RunBatch
    //         -logFile <file> [-rwShots w1,w2] [-rwTries <file>] [-rwLayers] [-rwGrey] [-rwNoLod] [-rwPawns] [-rwTime 40]
    // -rwPawns: white and black pawns stand where the concept art has some: how large everything is, how both stand out in this light.
    // -rwShots: only these pictures. -rwGrey: models and light off (names end in _grey). -rwNoLod: every model drawn whole.
    // -rwTime n: every place drawn n more times, each waited out on the GPU, its median in the report.
    // -rwSounds: no pictures; the listener stands by each device for 24 seconds of its clock, and the report says which sounds began when.
    // -rwTries: the same places under other light, one after another in one go. The file's lines:
    //     view <name> <eye x y z> <target x y z> <degrees wide> [clock seconds]   one place more (the section's frame, z north)
    //     try <name> [w1,w2]          a light of its own, for these places or for all; the pictures are named rw_<place>_<try>
    //     <what> <number>             under it: one number of the light changed (RoyalWardrobeLighting.Set: "down.strength 80")
    // -rwLayers: for every place each kind of lamp by itself, and what shines without any, before the grade and in linear light
    //     (rw_<place>~<kind>.exr, half the width): light adds up, so any mix of strengths and colours can be tried outside Unity.
    // Results: Logs/RoyalWardrobeShots/*.png, *.exr and shots.txt (with what each picture drew).
    [InitializeOnLoad]
    public static class RoyalWardrobePlayShots
    {
        const string ScenePath = "Assets/Scenes/PawnRush_Sections.unity", PrefabPath = "Assets/Prefabs/PawnRushSections/Late_3-4_RoyalWardrobe.prefab";
        const string Folder = "Logs/RoyalWardrobeShots";
        const string ActiveKey = "ChessFight.R1154.Shots.Active", CodeKey = "ChessFight.R1154.Shots.Code", StartKey = "ChessFight.R1154.Shots.Start";
        const float GiveUpSeconds = 1400f;
        const int Width = 1600, Height = 900;

        readonly struct Shot
        {
            public readonly string name;
            public readonly Vector3 eye, target;
            public readonly float wide, clock;

            public Shot(string name, Vector3 eye, Vector3 target, float wide, float clock = 4f)
            {
                this.name = name;
                this.eye = eye;
                this.target = target;
                this.wide = wide;
                this.clock = clock;
            }
        }

        sealed class Try
        {
            public string name = "";
            public string[] places = new string[0];
            public readonly List<(string what, float number)> numbers = new List<(string, float)>();
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Eye and target in the section's frame (x east, y up, z north), how many degrees wide the picture is and where the devices' clock stands.
        static readonly Shot[] All =
        {
            new Shot("w1", V(0f, 2.6f, -.2f), V(0f, 5f, 14f), 100f), new Shot("w2", V(0f, 13.2f, 6f), V(0f, 8f, 30f), 78f),
            new Shot("w3", V(10.4f, 20.6f, 80.5f), V(-3.2f, 4.2f, 105f), 74f), new Shot("w4", V(5.5f, 13.5f, 117f), V(1.5f, 10f, 140f), 75f),
            new Shot("w5", V(11f, 18.6f, 134.6f), V(-3f, 11.6f, 152f), 74f), new Shot("w6", V(0f, 17f, 148f), V(0f, 17.5f, 180f), 75f, .05f),
            new Shot("robe", V(4f, 18f, 136.5f), V(-1f, 11.2f, 152f), 78f), new Shot("tiara", V(3.4f, 11.6f, 20.5f), V(8f, 8.2f, 25.5f), 60f),
            new Shot("wall", V(8f, 11.5f, 45f), V(-15f, 11f, 45f), 72f), new Shot("vault", V(0f, 9f, 30f), V(0f, 27f, 52f), 72f),
            new Shot("chamber", V(8f, 16f, 142f), V(-20f, 12.5f, 158f), 72f, .05f), new Shot("lane", V(-7.5f, 11.2f, 24f), V(-5f, 10.5f, 60f), 62f),
            // as the game's camera follows a piece: up the first chest; back over the robe, whose lamp shines from the gate
            new Shot("run", V(-7.5f, 10.1f, 18.4f), V(-7.5f, 8.3f, 25f), 78f), new Shot("south", V(.4f, 15.4f, 157f), V(0f, 12.6f, 147f), 78f),
            // jewels and glass from near by
            new Shot("crown", V(-5.6f, 11.6f, 66.5f), V(-7.5f, 9.6f, 76.8f), 48f), new Shot("bottle", V(-6f, 11.2f, 125.4f), V(-12.2f, 9.9f, 131.4f), 40f),
            // where the two lanes meet (R1202): the tray as one comes to it, its bottles puffing, the cushion between its scepters from both sides, the
            // porch and the screen of the east lane, the board over a third chest's old notch, the tray from the hall's floor
            new Shot("tray", V(0f, 11.8f, 32.8f), V(0f, 6.8f, 43f), 62f), new Shot("puff", V(-4.6f, 9.6f, 37.4f), V(-3f, 7.4f, 45f), 66f, 20f),
            new Shot("cushion", V(-2f, 12f, 53f), V(-3f, 6.5f, 62f), 65f), new Shot("cushion_back", V(0f, 10.4f, 68.4f), V(2.6f, 6.6f, 59f), 65f),
            new Shot("porch", V(9f, 11f, 54.6f), V(4.5f, 7f, 58.7f), 62f), new Shot("board", V(-7.5f, 9.8f, 63.6f), V(-7.5f, 7f, 69.5f), 60f),
            new Shot("under_tray", V(1.5f, 1.8f, 33.5f), V(0f, 5.5f, 42f), 62f),
            new Shot("joint", V(-5.6f, 9.6f, 59.2f), V(-2.3f, 7.1f, 61.6f), 50f), new Shot("joint_far", V(.6f, 9.4f, 63.6f), V(-2.2f, 7f, 61.5f), 50f),
        };

        // -rwPawns: in which picture, where (its foot is put on what lies under it), which way it looks (degrees from north), of which side.
        static readonly (string shot, Vector3 at, float yaw, bool black)[] Pawns =
        {
            ("w1", V(1.6f, 0f, 5.8f), -8f, false), ("w1", V(-4.1f, 0f, 6.8f), -20f, false), ("w1", V(3.7f, 0f, 7f), 25f, true),
            ("w2", V(-1.4f, 7.2f, 15.4f), 8f, false), ("w2", V(1.4f, 7.2f, 15.4f), -8f, true), ("w2", V(-6.4f, 7.2f, 20.2f), 0f, false), ("w2", V(6.2f, 7.2f, 20.6f), 0f, true),
            ("w3", V(.9f, 7.2f, 94.2f), 160f, false), ("w3", V(-7.6f, 0f, 93f), 60f, true), ("w3", V(-1.2f, 7.6f, 122f), 170f, false),
            ("w4", V(1.7f, 7.6f, 121.6f), -10f, false), ("w4", V(-1f, 7.6f, 122.8f), 10f, true),
            ("w5", V(-3.6f, 12f, 147.5f), 100f, true), ("w5", V(2.2f, 12f, 146.6f), 60f, false), ("w5", V(1.6f, 12f, 152.6f), 200f, true),
            ("w6", V(-2.6f, 12f, 156.2f), 10f, false), ("w6", V(2.4f, 12f, 157f), -10f, true),
            ("robe", V(-3.6f, 12f, 147.5f), 100f, true), ("robe", V(2.2f, 12f, 146.6f), 60f, false),
            ("tiara", V(6.4f, 7.2f, 22.8f), 40f, false), ("lane", V(-7.9f, 7.2f, 29f), 0f, false), ("lane", V(-6.6f, 7.2f, 31f), 0f, true),
            ("run", V(-7.5f, 7.2f, 24.2f), 0f, false), ("run", V(-6.2f, 7.2f, 25.6f), 0f, true),
            ("south", V(-1f, 12f, 150.6f), 180f, false), ("south", V(1.4f, 12f, 150f), 180f, true),
        };

        static RoyalWardrobePlayShots()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        static string[] Args => Environment.GetCommandLineArgs();

        static string Arg(string name)
        {
            int at = Array.IndexOf(Args, name);
            return at >= 0 && at + 1 < Args.Length ? Args[at + 1] : "";
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Wardrobe Pictures (Play)", false, 219)]
        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // The scene's own round, playtest and camera off: only the wardrobe comes in.
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Pawn Rush Round" || go.name == "Playtest" || go.name == "Main Camera") go.SetActive(false);
            EditorSceneManager.playModeStartScene = null;
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(CodeKey, 1);
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode) new GameObject("Royal wardrobe shots").AddComponent<Runner>();
            if (change != PlayModeStateChange.EnteredEditMode) return;
            SessionState.EraseBool(ActiveKey);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }

        // A run that hangs must not keep a batch Unity open for ever.
        static void Watchdog()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartKey, 0f) < GiveUpSeconds) return;
            SessionState.EraseBool(ActiveKey);
            Debug.LogError("[RoyalWardrobeShots] gave up after " + GiveUpSeconds + " s");
            if (Application.isBatchMode) EditorApplication.Exit(3);
            else EditorApplication.isPlaying = false;
        }

        sealed class Runner : MonoBehaviour
        {
            readonly StringBuilder report = new StringBuilder();
            readonly List<Shot> places = new List<Shot>(All);
            readonly List<Try> tries = new List<Try>();
            Camera cam;
            GameObject section, lit;
            RoyalWardrobeLighting light;
            double clock = 4.0;

            IEnumerator Start()
            {
                bool grey = Args.Contains("-rwGrey");
                RoyalWardrobeDressing.Enabled = RoyalWardrobeLighting.Enabled = !grey;
                RoyalWardrobeDressing.LodOn = !Args.Contains("-rwNoLod");
                var only = Arg("-rwShots").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                int.TryParse(Arg("-rwTime"), out int timed);
                Read(Arg("-rwTries"));
                if (tries.Count == 0) tries.Add(new Try());
                Directory.CreateDirectory(Folder);
                Application.targetFrameRate = 60;
                Line("R1154 royal wardrobe in Play, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (grey ? ", GREY BOX" : "")
                     + (RoyalWardrobeDressing.LodOn ? "" : ", no LOD") + ", " + SystemInfo.graphicsDeviceName);
                Stage();
                section = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
                section.name = "Late_3-4_RoyalWardrobe";
                Beyond();
                var joins = GfxShots.Joins(section, section.name);
                for (int i = 0; i < 40; i++) yield return null;
                GameSurfaces.Dress(GameSurfaces.LitOn);
                GfxSections.Find();
                var rush = section.GetComponent<PawnRushSection>();
                if (rush != null) GfxGround.Now(rush);
                var dressing = section.GetComponentInChildren<RoyalWardrobeDressing>(true);
                Line(dressing == null ? "NO DRESSING on the section" : "models " + dressing.Models + ", grey pieces covered " + dressing.Covered.Count + ", with a far copy " + dressing.Lods.Count
                     + ", triangles near " + N(dressing.Near) + ", far " + N(dressing.Far) + (dressing.Missing.Length > 0 ? ", MISSING " + dressing.Missing : ""));
                Unpainted();
                light = section.GetComponentInChildren<RoyalWardrobeLighting>(true);
                lit = light != null ? light.gameObject : null;
                ObstacleClock.Use(() => clock);
                int made = 0;
                if (Args.Contains("-rwSounds"))
                {
                    yield return Sounds();
                    tries.Clear();
                    made = 1;
                }
                foreach (var one in tries)
                {
                    if (one.name.Length > 0) yield return Relight(one);
                    foreach (var shot in places)
                    {
                        if (only.Length > 0 && !only.Contains(shot.name) || one.places.Length > 0 && !one.places.Contains(shot.name)) continue;
                        // The devices stand where the clock has them, in every try the same.
                        clock = shot.clock;
                        for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
                        // Both bottles of the tray pressed: the picture is of the middle of their puff.
                        if (shot.name == "puff" && section.GetComponentInChildren<WardrobeScent>() is WardrobeScent scent)
                        {
                            for (int i = 0; i < WardrobeRules.BottleCount; i++) scent.Press(i);
                            clock += WardrobeRules.ScentSwell + WardrobeRules.ScentPuff * .6;
                        }
                        Look(shot);
                        var here = Args.Contains("-rwPawns") ? StandIns(shot.name) : null;
                        string name = "rw_" + shot.name + (one.name.Length > 0 ? "_" + one.name : "") + (grey ? "_grey" : "");
                        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                        target.Create();
                        // A few frames at the place: its light, the mirrors and the shadows settle.
                        for (int i = 0; i < 10; i++) { Draw(target); yield return null; }
                        Save(target, Path.Combine(Folder, name + ".png"));
                        made++;
                        string cost = "";
                        if (timed > 0)
                        {
                            var ms = new float[timed];
                            for (int i = 0; i < timed; i++)
                            {
                                var watch = System.Diagnostics.Stopwatch.StartNew();
                                Draw(target);
                                Wait(target);
                                ms[i] = (float)watch.Elapsed.TotalMilliseconds;
                                yield return null;
                            }
                            Array.Sort(ms);
                            cost = ", median " + ms[timed / 2].ToString("0.0", CultureInfo.InvariantCulture) + " ms";
                        }
                        Drawn(out long triangles, out int renderers);
                        Line(name + ": " + N(triangles) + " triangles in " + renderers + " renderers"
                             + (light != null ? ", lamps lit " + light.Lit + ", with shadows " + light.Shadowed + (light.MirrorsDrawn ? "" : ", MIRRORS NOT DRAWN") : "") + cost);
                        target.Release();
                        Destroy(target);
                        if (here != null) Destroy(here);
                    }
                }
                if (Args.Contains("-rwLayers") && light != null) yield return Layers(only);
                Line(made + " pictures");
                File.AppendAllText(Path.Combine(Folder, "shots.txt"), report.ToString() + "\n");
                ObstacleClock.Use(null);
                ZoneLight.Instant = false;
                RoyalWardrobeDressing.Enabled = RoyalWardrobeDressing.LodOn = RoyalWardrobeLighting.Enabled = true;
                if (joins != null) Destroy(joins);
                SessionState.SetInt(CodeKey, made > 0 && (grey || dressing != null && dressing.Models > 0 && dressing.Missing.Length == 0) ? 0 : 1);
                EditorApplication.isPlaying = false;
            }

            // Where the listener stands (the section's frame), one place by each device.
            static readonly (string by, Vector3 ear)[] Ears =
            {
                ("closets", V(0f, 1.6f, 6f)), ("rings", V(-7.5f, 9f, 27f)), ("staff", V(-7.5f, 9f, 52f)), ("crown", V(-7.5f, 9f, 74f)), ("tiaras", V(7.5f, 9f, 26f)),
                ("earrings", V(7.5f, 9f, 50f)), ("trunk", V(7.5f, 9f, 74f)), ("shears", V(0f, 9f, 102f)), ("rail 1", V(0f, 9f, 126f)), ("robe", V(0f, 13.6f, 149f)),
                ("rail 2", V(0f, 14f, 168f)),
            };

            // Nothing is heard on this PC: there is no listener in the scene, only a place it is taken to be at.
            IEnumerator Sounds()
            {
                const float seconds = 24f, step = 1f / 30f;
                var began = new List<(string file, double at)>();
                Action<string> note = path => began.Add((path.Substring(path.LastIndexOf('/') + 1), clock));
                RoyalWardrobeSound.Played += note;
                foreach (var (by, ear) in Ears)
                {
                    SectionSoundGate.HoldEar(section.transform.TransformPoint(ear));
                    began.Clear();
                    double start = clock = 240.0;
                    yield return null;
                    while (clock < start + seconds)
                    {
                        clock += step;
                        yield return null;
                    }
                    Line("by the " + by + ": " + string.Join(" | ", began.GroupBy(b => b.file).OrderBy(g => g.Key)
                        .Select(g => g.Key + " " + string.Join(" ", g.Take(8).Select(b => (b.at - start).ToString("0.0", CultureInfo.InvariantCulture))))));
                    Line("   humming: " + string.Join(", ", section.GetComponentsInChildren<AudioSource>().Where(a => a.loop && a.isPlaying)
                        .Select(a => a.name.Substring(a.name.IndexOf(':') + 1).Trim() + " " + a.volume.ToString("0.00", CultureInfo.InvariantCulture)).Distinct()));
                }
                RoyalWardrobeSound.Played -= note;
                SectionSoundGate.ReleaseEar();
            }

            // Beyond the gate stands the next map; without it the open gate would show the test scene's sky: a plain dim board instead.
            void Beyond()
            {
                var board = GameObject.CreatePrimitive(PrimitiveType.Quad);
                board.name = "In the next map's place (pictures only)";
                Destroy(board.GetComponent<Collider>());
                board.transform.SetPositionAndRotation(section.transform.TransformPoint(V(0f, 20f, 200f)), section.transform.rotation);
                board.transform.localScale = new Vector3(60f, 40f, 1f);
                board.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.075f, .06f, .10f) };
            }

            void Look(Shot shot)
            {
                var frame = section.transform;
                var eye = frame.TransformPoint(shot.eye);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(frame.TransformPoint(shot.target) - eye, Vector3.up));
                cam.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(shot.wide * .5f * Mathf.Deg2Rad) * Height / Width);
            }

            // The game's pawn as it was made (no bones, no physics), a metre high, marked as a piece for the light that is the pieces' own.
            GameObject StandIns(string shot)
            {
                var prefab = Resources.Load<GameObject>("PieceModels/PawnRush/Pawn");
                var skin = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
                var black = Resources.Load<Material>("PieceModels/Black/Pawn");
                if (skin == null || skin.sharedMesh == null) return null;
                var size = skin.sharedMesh.bounds.size;
                bool lies = size.z > size.y * 1.3f;
                var root = new GameObject("Stand-in pawns (pictures only)");
                foreach (var (place, at, yaw, isBlack) in Pawns)
                {
                    if (place != shot) continue;
                    var foot = section.transform.TransformPoint(at);
                    if (Physics.Raycast(foot + Vector3.up * 1.6f, Vector3.down, out var under, 4f, ~0, QueryTriggerInteraction.Ignore)) foot = under.point;
                    var go = new GameObject("Pawn");
                    go.transform.SetParent(root.transform, false);
                    go.transform.SetPositionAndRotation(foot, section.transform.rotation * Quaternion.Euler(0f, yaw, 0f) * (lies ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity));
                    go.transform.localScale = Vector3.one / Mathf.Max(.01f, lies ? size.z : size.y);
                    go.AddComponent<MeshFilter>().sharedMesh = skin.sharedMesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterials = isBlack && black != null ? Enumerable.Repeat(black, skin.sharedMaterials.Length).ToArray() : skin.sharedMaterials;
                    go.transform.position += Vector3.up * (foot.y - r.bounds.min.y);
                }
                PipelineSettings.MarkPiece(root);
                return root;
            }

            void Read(string file)
            {
                if (file.Length == 0) return;
                foreach (var line in File.ReadAllLines(file))
                {
                    var w = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length < 2 || w[0].StartsWith("#", StringComparison.Ordinal)) continue;
                    if (w[0] == "view" && w.Length >= 9)
                    {
                        places.RemoveAll(p => p.name == w[1]);
                        places.Add(new Shot(w[1], V(F(w[2]), F(w[3]), F(w[4])), V(F(w[5]), F(w[6]), F(w[7])), F(w[8]), w.Length > 9 ? F(w[9]) : 4f));
                    }
                    else if (w[0] == "try")
                    {
                        tries.Add(new Try { name = w[1], places = w.Length > 2 ? w[2].Split(',') : new string[0] });
                    }
                    else if (tries.Count > 0) tries[tries.Count - 1].numbers.Add((w[0], F(w[1])));
                }
            }

            static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

            // The room's light anew, as it stands in its table and its code, with this try's numbers.
            IEnumerator Relight(Try one)
            {
                if (lit == null) yield break;
                if (light != null) DestroyImmediate(light);
                yield return null;
                light = lit.AddComponent<RoyalWardrobeLighting>();
                yield return null;
                foreach (var (what, number) in one.numbers)
                    if (!light.Set(what, number)) Line("NO SUCH NUMBER " + what + " in " + one.name);
                light.Again();
                for (int i = 0; i < 4; i++) yield return null;
            }

            // Every kind of lamp by itself (0: what shines without any): rendered before the grade, in linear light.
            IEnumerator Layers(string[] only)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                var kinds = new List<string> { "self", "rest" };
                kinds.AddRange(light.Layers);
                RoyalWardrobeGlow.Kept = light.Nooks;
                foreach (string kind in kinds)
                {
                    var one = new Try { name = kind };
                    foreach (string other in light.Layers) if (other != kind) one.numbers.Add((other + ".strength", 0f));
                    if (kind != "rest") foreach (string c in new[] { "shadeRed", "shadeGreen", "shadeBlue" }) one.numbers.Add((c, 0f));
                    yield return Relight(one);
                    data.renderPostProcessing = false;
                    data.antialiasing = AntialiasingMode.None;
                    foreach (var shot in places)
                    {
                        if (only.Length > 0 && !only.Contains(shot.name)) continue;
                        clock = shot.clock;
                        for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
                        Look(shot);
                        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBHalf);
                        var small = new RenderTexture(Width / 2, Height / 2, 0, RenderTextureFormat.ARGBHalf);
                        target.Create();
                        for (int i = 0; i < 6; i++) { Draw(target); yield return null; }
                        Graphics.Blit(target, small);
                        var before = RenderTexture.active;
                        RenderTexture.active = small;
                        var picture = new Texture2D(small.width, small.height, TextureFormat.RGBAHalf, false);
                        picture.ReadPixels(new Rect(0f, 0f, small.width, small.height), 0, 0);
                        RenderTexture.active = before;
                        File.WriteAllBytes(Path.Combine(Folder, "rw_" + shot.name + "~" + kind + ".exr"), picture.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
                        DestroyImmediate(picture);
                        target.Release();
                        small.Release();
                        Destroy(target);
                        Destroy(small);
                    }
                    data.renderPostProcessing = true;
                    data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                }
                RoyalWardrobeGlow.Kept = null;
                Line("layers: " + string.Join(" ", kinds));
            }

            static string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);

            void Line(string text)
            {
                report.AppendLine(text);
                Debug.Log("[RoyalWardrobeShots] " + text);
            }

            // GfxShots' stage: the round's far fog, a camera that sees what the game's sees.
            void Stage()
            {
                if (!RenderSettings.fog)
                {
                    RenderSettings.fogMode = FogMode.Linear;
                    RenderSettings.fogStartDistance = PawnRushRound.FarFogStart;
                    RenderSettings.fogEndDistance = PawnRushRound.FarFogEnd;
                    RenderSettings.fog = true;
                }
                cam = new GameObject("Royal wardrobe shots camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                GameShafts.CaptureCamera = cam;
                cam.nearClipPlane = .1f;
                cam.farClipPlane = 3000f;
                cam.allowHDR = true;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.renderShadows = true;
                ZoneLight.Instant = true;
            }

            void Draw(RenderTexture target)
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else { cam.targetTexture = target; cam.Render(); cam.targetTexture = null; }
            }

            // One pixel read back: the GPU has finished the frame.
            static void Wait(RenderTexture target)
            {
                var small = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(target, small);
                var before = RenderTexture.active;
                RenderTexture.active = small;
                var read = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(small);
                DestroyImmediate(read);
            }

            static void Save(RenderTexture target, string path)
            {
                var before = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                picture.Apply();
                RenderTexture.active = before;
                File.WriteAllBytes(path, picture.EncodeToPNG());
                DestroyImmediate(picture);
            }

            // What the last picture drew of the section: its visible renderers (frustum, LOD groups and the cull applied).
            void Drawn(out long triangles, out int renderers)
            {
                triangles = 0;
                renderers = 0;
                foreach (var r in section.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!r.enabled || !r.isVisible) continue;
                    var filter = r.GetComponent<MeshFilter>();
                    var mesh = filter != null ? filter.sharedMesh : null;
                    if (mesh == null) continue;
                    renderers++;
                    for (int k = 0; k < mesh.subMeshCount; k++) triangles += mesh.GetIndexCount(k) / 3;
                }
            }

            // A model part whose material was not found keeps the FBX's own grey: named here.
            void Unpainted()
            {
                int n = 0;
                foreach (var r in section.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m == null || m.name.StartsWith("RW _", StringComparison.Ordinal) || m.name.StartsWith("RW |", StringComparison.Ordinal))
                        {
                            if (++n <= 8) Line("UNPAINTED " + r.name + ": " + (m != null ? m.name : "no material"));
                            break;
                        }
                Line(n + " parts without their material");
            }
        }
    }
}
#endif
