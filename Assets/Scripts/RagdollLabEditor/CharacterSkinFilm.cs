using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R1171: a film of a body doing what shows its joints: standing, running, a jump, a dive, a trip, a hit, a long drop,
    /// climbing a wall (from the side, then from behind), dragged off by the hand, the menus' figures, and at the end the figure
    /// and its face close by. The script and the steps are the same every time and the physics does not see the skin, so a film
    /// from before a change of the bodies (Tools/CharacterSkins, PieceModelBaker) and one from after it can be laid side by side.
    ///   Unity -batchmode -projectPath &lt;project&gt; -executeMethod ChessFight.RagdollLab.Editor.CharacterSkinFilm.RunBatch
    ///         [-skinPieces Pawn,Rook,Knight,Bishop,Queen,King] [-skinOnly near] [-skinOut &lt;folder&gt;] -logFile &lt;file&gt;
    /// With -skinOnly near it takes the last part alone.
    /// Results, in Logs/CharacterSkinFilm or the folder given: &lt;piece&gt;.mp4 (H.264, Unity's own encoder), a picture out of
    /// every part (&lt;piece&gt;_NN_name.jpg) and film.txt (when each part begins, where its pawn ended up: the same in two films
    /// whose physics was the same). The falls are half as fast as they are. It needs a graphics device. It shows how things
    /// look; it checks nothing.
    /// </summary>
    [InitializeOnLoad]
    public static class CharacterSkinFilm
    {
        const string ActiveKey = "ChessFight.R1171.Film.Play", ExitKey = "ChessFight.R1171.Film.Exit", CodeKey = "ChessFight.R1171.Film.Code";
        const string Report = "film.txt";
        const int Fps = 30, Width = 1440, Height = 1080;
        const int Steps = 120;                   // physics steps a second, as LabGame and the matches
        const float RealLimit = 450f;            // s of real time at most, for each piece
        const float WallFace = 2.6f, WallHigh = 3f;

        sealed class Cut
        {
            public string name;
            public float seconds, still;         // s of the scene's time; when its picture is taken
            public bool shown = true;            // (false: something settles, nothing filmed)
            public bool slow;                    // half as fast on the film
            public Action begin;
            public Action<float> each;           // every frame: s since it began
        }

        static readonly Queue<Cut> cuts = new Queue<Cut>();
        static readonly List<GameObject> cast = new List<GameObject>();
        static Cut now;
        static string piece;                     // whose film is being made
        static float cutAt;
        static int lastFrame, frames, cutNumber;
        static bool stillTaken, stopping;
        static double beganAt;
        static Vector3 focus;
        static RagdollPawn star, other;
        static RagdollPawn prefab;
        static RagdollTuning tuning;
        static Material white, black;
        static Camera view;
        static RenderTexture target;
        static Texture2D picture;
        static MediaEncoder encoder;

        static CharacterSkinFilm()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static string Folder => Path.GetFullPath(Arg("-skinOut") ?? "Logs/CharacterSkinFilm");

        static PieceKind[] Pieces => Array.ConvertAll((Arg("-skinPieces") ?? "Pawn,Rook,Knight,Bishop,Queen,King").Split(','), s => (PieceKind)Enum.Parse(typeof(PieceKind), s.Trim(), true));

        static void Log(string line)
        {
            File.AppendAllText(Path.Combine(Folder, Report), line + "\n");
            Debug.Log("[CharacterSkinFilm] " + line);
        }

        [MenuItem("ChessFight/Development/Ragdoll Lab/Film Character Skins")]
        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.jpg")) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, Report), "R1171: the bodies of " + string.Join(", ", Pieces) + ", filmed (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
            EditorApplication.update -= PlayWhenIdle;
            EditorApplication.update += PlayWhenIdle;
        }

        static void PlayWhenIdle()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= PlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false)) Begin();
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new Exception("Missing " + path);
            return asset;
        }

        static void Begin()
        {
            stopping = false;
            now = null;
            cuts.Clear();
            cast.Clear();
            lastFrame = -1;
            encoder = null;
            beganAt = EditorApplication.timeSinceStartup;
            Time.captureDeltaTime = 1f / Fps;
            Time.fixedDeltaTime = 1f / Steps;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            try
            {
                prefab = Load<GameObject>("Assets/Prefabs/RagdollPawn.prefab").GetComponent<RagdollPawn>();
                tuning = Load<RagdollTuning>("Assets/Settings/RagdollTuning.asset");
                white = Load<Material>("Assets/Materials/Pawn_P1.mat");
                black = Load<Material>("Assets/Materials/Pawn_P2.mat");
                BuildStage();
                foreach (var kind in Pieces)
                {
                    if (Arg("-skinOnly") != "near") Plan(kind);
                    PlanNear(kind);
                    Unseen("end", .1f, Close);
                }
            }
            catch (Exception e)
            {
                Log("STOPPED before the film: " + e.Message + "\n" + e.StackTrace);
                Finish(1);
            }
        }

        static void BuildStage()
        {
            Physics.gravity = new Vector3(0f, -9.81f * tuning.values.gravityScale, 0f);
            Block(new Vector3(0f, -.25f, 0f), new Vector3(90f, .5f, 90f), new Color(.46f, .5f, .56f));
            Block(new Vector3(WallFace + 1f, WallHigh * .5f, 20f), new Vector3(2f, WallHigh, 5f), new Color(.62f, .55f, .46f));

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, .96f, .9f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, 200f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .6f, .7f);

            view = new GameObject("Film camera").AddComponent<Camera>();
            view.tag = "MainCamera";
            view.enabled = false;
            view.nearClipPlane = .05f;
            view.aspect = (float)Width / Height;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.33f, .38f, .48f);
            view.gameObject.AddComponent<AudioListener>();
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            target.Create();
            picture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        }

        static void Block(Vector3 at, Vector3 size, Color colour)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.position = at;
            block.transform.localScale = size;
            block.GetComponent<Renderer>().material.color = colour;
        }

        // ------------------------------------------------------------------ what is filmed

        static RagdollPawn Spawn(PieceKind kind, Vector3 ground, Vector3 forward, int team, bool pawnRush = true)
        {
            var pawn = Object.Instantiate(prefab, ground + Vector3.up * .02f, Quaternion.LookRotation(forward, Vector3.up));
            cast.Add(pawn.gameObject);
            pawn.name = kind + " " + cast.Count;
            pawn.tuning = tuning;
            pawn.skin.sharedMaterial = team == Teams.White ? white : black;
            foreach (var rb in pawn.bodies)
            {
                rb.solverIterations = 24;
                rb.solverVelocityIterations = 6;
            }
            pawn.Team = team;
            if (pawnRush) pawn.PawnRushPhysics = new PawnRushPhysicsParams();
            if (kind != PieceKind.Pawn) pawn.SetPiece(kind);
            return pawn;
        }

        static void Alone(PieceKind kind, Vector3 ground, Vector3 forward)
        {
            star = Spawn(kind, ground, forward, Teams.White);
            focus = star.Hips.position;
        }

        static void Drive(RagdollPawn pawn, Vector3 move, bool grab = false, bool jump = false, bool shove = false, bool sprint = false) =>
            pawn.SetInput(new PawnInput { move = move, grab = grab, jump = jump, shove = shove, sprint = sprint });

        static void See(Vector3 from, Vector3 at, float fov)
        {
            view.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            view.fieldOfView = fov;
        }

        /// <summary>The camera at <paramref name="off"/> from the star, following it a little behind.</summary>
        static void Follow(Vector3 off, float fov = 36f, float ease = .2f)
        {
            focus = Vector3.Lerp(focus, star.Hips.position, ease);
            See(focus + off, focus + Vector3.up * .15f, fov);
        }

        static void Add(string name, float seconds, float still, bool slow, Action begin, Action<float> each) =>
            cuts.Enqueue(new Cut { name = name, seconds = seconds, still = still, slow = slow, begin = begin, each = each });

        /// <summary>A new cast, put in place and given a moment to stand still before the camera runs. The one before leaves
        /// first: Destroy takes a frame, and two pawns on one spot throw each other off it.</summary>
        static void Unseen(string name, float seconds, Action begin, Action<float> each = null)
        {
            cuts.Enqueue(new Cut { name = "clear", seconds = .1f, shown = false, begin = Clear });
            cuts.Enqueue(new Cut { name = name, seconds = seconds, shown = false, begin = begin, each = each });
        }

        static void Plan(PieceKind kind)
        {
            Vector3 x = Vector3.right;
            Unseen("cast", .8f, () =>
            {
                Open(kind.ToString());
                Spawn(kind, new Vector3(-.85f, 0f, 0f), Vector3.forward, Teams.White);
                Spawn(kind, new Vector3(.85f, 0f, 0f), Vector3.forward, Teams.Black);
            });
            Add("stand", 4.4f, .3f, false, null, t =>
            {
                float a = Mathf.Clamp(t - .5f, 0f, 3.6f) / 3.6f * Mathf.PI * 2f;
                See(new Vector3(Mathf.Sin(a) * 4.3f, 1.45f, Mathf.Cos(a) * 4.3f), new Vector3(0f, .72f, 0f), 36f);
            });

            // The skins that the other modes draw (Sword Fight, the practice yard).
            Unseen("cast", .8f, () =>
            {
                Spawn(kind, new Vector3(-.85f, 0f, 0f), Vector3.forward, Teams.White, false);
                Spawn(kind, new Vector3(.85f, 0f, 0f), Vector3.forward, Teams.Black, false);
            });
            Add("stand_shared", .8f, .3f, false, null, t => See(new Vector3(1.6f, 1.45f, 4f), new Vector3(0f, .72f, 0f), 36f));

            // The menus' figures (the lobby, the codex, the results): their arms down, out and up, then a stick where a sword is held.
            var figures = new LastSceneFigure[2];
            var sticks = new Transform[2];
            Unseen("cast", .1f, () =>
            {
                for (int i = 0; i < 2; i++)
                {
                    figures[i] = LastSceneFigure.Build(kind, i, null);
                    figures[i].Place(new Vector3(i == 0 ? -1.3f : 1.3f, 0f, 0f), new Vector3(0f, 0f, 30f));
                    GameCharacters.Round(figures[i].Root);
                    sticks[i] = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
                    sticks[i].localScale = new Vector3(.06f, .55f, .06f);
                    sticks[i].GetComponent<Renderer>().material.color = new Color(.75f, .22f, .2f);
                    cast.Add(figures[i].Root);
                    cast.Add(sticks[i].gameObject);
                }
            });
            Add("menu", 5f, 4.4f, false, null, t =>
            {
                bool held = t > 3.4f;
                for (int i = 0; i < 2; i++)
                {
                    float wave = Mathf.Clamp01(t / 3f);
                    figures[i].Pose(new FigurePose { Arm = held ? .25f : .25f + (wave < .35f ? -1.2f * Mathf.Sin(wave / .35f * Mathf.PI) : 1.9f * Mathf.Sin((wave - .35f) / .65f * Mathf.PI)), Yaw = held ? -.35f : 0f });
                    sticks[i].gameObject.SetActive(held);
                    var along = figures[i].Facing * Quaternion.Euler(12f, 0f, -18f);
                    sticks[i].SetPositionAndRotation(figures[i].Mitten + along * Vector3.up * .35f, along);
                }
                See(new Vector3(0f, 1.7f, 7.4f), new Vector3(0f, 1.25f, 0f), 36f);
            });

            Unseen("cast", .8f, () => Alone(kind, new Vector3(-12f, 0f, 0f), x));
            bool jumped = false, dived = false;
            Add("run_jump_dive", 6.4f, 1.2f, false, () => jumped = dived = false, t =>
            {
                bool jump = !jumped && t > 2.4f, dive = !dived && t > 3.8f;
                jumped |= jump;
                dived |= dive;
                Drive(star, dived ? Vector3.zero : x, jump: jump, shove: dive, sprint: t > 1.5f);
                Follow(new Vector3(.9f, .7f, -3.3f));
            });

            Unseen("cast", 1.7f, () => Alone(kind, new Vector3(-8f, 0f, 0f), x), t => { if (t > .6f) Drive(star, x); Follow(new Vector3(.7f, .75f, -3.1f)); });
            Add("trip", 2.6f, .45f, true, () =>
            {
                Drive(star, Vector3.zero);
                star.Knockdown("film");
                star.AddVelocity(new Vector3(1.2f, .8f, .2f));
            }, t => Follow(new Vector3(.7f, .75f, -3.1f)));

            Unseen("cast", .8f, () => Alone(kind, Vector3.zero, Vector3.back), t => Follow(new Vector3(.7f, .75f, -3.1f)));
            Add("hit", 2.8f, .4f, true, () =>
            {
                star.Knockdown("film");
                star.AddVelocity(new Vector3(2.6f, 4.4f, .8f));
            }, t => Follow(new Vector3(.7f, .75f, -3.1f)));

            Unseen("cast", .8f, () => Alone(kind, Vector3.zero, Vector3.back), t => Follow(new Vector3(-.9f, .9f, -3.1f)));
            Add("drop", 2.6f, .5f, true, () =>
            {
                star.Teleport(new Vector3(0f, 5f, 0f), Vector3.back);
                star.Knockdown("film");
                star.AddVelocity(new Vector3(.9f, .5f, .5f));
                focus = star.Hips.position;
            }, t => Follow(new Vector3(-.9f, .9f, -3.1f), 36f, .5f));

            foreach (var (name, eye) in new[] { ("wall", new Vector3(-1.9f, .8f, -2.7f)), ("wall_behind", new Vector3(-3.3f, .5f, 0f)) })
            {
                Unseen("cast", .8f, () => Alone(kind, new Vector3(WallFace - 1.6f, 0f, 20f), x));
                Add(name, 4.6f, 1.6f, false, null, t =>
                {
                    Drive(star, x, grab: true);
                    Follow(eye);
                });
            }

            Unseen("cast", .8f, () =>
            {
                Alone(kind, new Vector3(.75f, 0f, 0f), Vector3.left);
                other = Spawn(kind, Vector3.zero, x, Teams.Black);
            }, t => Follow(new Vector3(.3f, .8f, -3.1f)));
            bool dropped = false;
            Add("dragged", 5f, 3.2f, false, () => dropped = false, t =>
            {
                Drive(other, t < 1.1f ? x * .25f : -x * .8f, grab: true);
                if (!dropped && t > 2f)
                {
                    dropped = true;
                    star.Knockdown("film", 3f);
                }
                Follow(new Vector3(.3f, .8f, -3.1f));
            });
        }

        /// <summary>The whole figure and its face as large as the picture, from a little to its side, and its head from the side.</summary>
        static void PlanNear(PieceKind kind)
        {
            const float Apart = 3f;
            Unseen("cast", .8f, () =>
            {
                if (encoder == null) Open(kind.ToString());
                Spawn(kind, new Vector3(-Apart, 0f, 0f), Vector3.forward, Teams.White);
                Spawn(kind, new Vector3(Apart, 0f, 0f), Vector3.forward, Teams.Black);
            });
            foreach (var (name, x, turn, away, high) in new[]
            {
                ("near", -Apart, 25f, 5f, .92f), ("face", -Apart, 25f, 2.2f, 1.12f), ("near_side", -Apart, 90f, 5f, .92f),
                ("near_black", Apart, 25f, 5f, .92f), ("face_black", Apart, 25f, 2.2f, 1.12f),
            })
                Add(name, .4f, .2f, false, null, t =>
                    See(new Vector3(x, high, 0f) + Quaternion.Euler(-6f, turn, 0f) * Vector3.forward * away, new Vector3(x, high, 0f), 24f));
        }

        static void Clear()
        {
            foreach (var one in cast) if (one != null) Object.Destroy(one);
            cast.Clear();
            star = other = null;
        }

        // ------------------------------------------------------------------ every frame

        static void Open(string name)
        {
            Close();
            piece = name;
            frames = cutNumber = 0;
            encoder = new MediaEncoder(Path.Combine(Folder, piece + ".mp4"), new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps), width = Width, height = Height, includeAlpha = false, bitRateMode = VideoBitrateMode.High,
            });
        }

        static void Close()
        {
            if (encoder == null) return;
            encoder.Dispose();
            encoder = null;
            Log("film " + piece + ".mp4: " + frames + " frames at " + Fps + " a second (" + F(frames / (double)Fps) + " s)");
        }

        static void Tick()
        {
            if (stopping || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            if (EditorApplication.timeSinceStartup - beganAt > RealLimit * Pieces.Length) { Log("STOPPED: it took too long"); Finish(1); return; }
            try
            {
                if (now != null && Time.time - cutAt >= now.seconds - .5f * Time.captureDeltaTime)
                {
                    if (now.shown && star != null) Log("    ends at " + F(star.Hips.position.x) + ", " + F(star.Hips.position.y) + ", " + F(star.Hips.position.z) + ", " + star.State);
                    now = null;
                }
                if (now == null)
                {
                    if (cuts.Count == 0) { Finish(0); return; }
                    now = cuts.Dequeue();
                    cutAt = Time.time;
                    stillTaken = false;
                    Time.captureDeltaTime = (now.slow ? .5f : 1f) / Fps;
                    UnityEngine.Random.InitState(7);
                    now.begin?.Invoke();
                    // The game's round shading reaches a new body within a second of real time: here before its first picture.
                    if (now.shown) GameCharacters.SweepSkinned();
                    if (now.shown) { cutNumber++; Log(F(frames / (double)Fps) + " s  " + piece + " " + now.name); }
                }
                now.each?.Invoke(Time.time - cutAt);
                if (now.shown) Shoot();
            }
            catch (Exception e)
            {
                Log("STOPPED at " + (now != null ? now.name : "-") + ": " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Finish(1);
            }
        }

        static void Shoot()
        {
            var before = RenderTexture.active;
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(view, request)) RenderPipeline.SubmitRenderRequest(view, request);
            else { view.targetTexture = target; view.Render(); view.targetTexture = null; }
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = before;
            encoder.AddFrame(picture);
            frames++;
            if (stillTaken || Time.time - cutAt < now.still) return;
            stillTaken = true;
            File.WriteAllBytes(Path.Combine(Folder, piece + "_" + cutNumber.ToString("00", CultureInfo.InvariantCulture) + "_" + now.name + ".jpg"), picture.EncodeToJPG(92));
        }

        static void Finish(int code)
        {
            stopping = true;
            EditorApplication.update -= Tick;
            Close();
            Time.captureDeltaTime = 0f;
            Log(F(EditorApplication.timeSinceStartup - beganAt) + " s to make");
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, code);
            EditorApplication.isPlaying = false;
        }

        static void CompleteExit()
        {
            if (!SessionState.GetBool(ExitKey, false)) return;
            SessionState.SetBool(ExitKey, false);
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
        }
    }
}
