using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using L = ChessFight.RagdollLab.PracticeYardLayout;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R1151: a film of the practice yard's eagle as the game draws it, for a look at the model and its motions without
    /// anybody playing: on its perch with a pawn in front (its feet and a folded wing close up, then what it answers the
    /// pawn's five emotes), its faces close up and the slow glare, near and as the player sees it, the pawn getting on, the flight (the beat from the side, from ahead and from
    /// below, the glide, a hard turn, a climb, a dive and out of it, a hover, the surge and the cry) and the landing. No key
    /// is pressed: the pawn is placed, the eagle flown by YardEagle.DriveForTest, as PracticeYardValidation does.
    ///   Unity -batchmode -projectPath &lt;project&gt; -executeMethod ChessFight.RagdollLab.Editor.EagleFilm.RunBatch -logFile &lt;file&gt;
    /// Results: Logs/EagleFilm/eagle.mp4 (H.264, Unity's own encoder, 30 a second of the scene's time), a picture from
    /// the middle of every part (NN_name.jpg) and film.txt (the model, and when each part begins). It needs a graphics device.
    /// RunOpeningBatch films the tutorial's opening the same way (Logs/EagleFilm/Opening): the ride as the player sees it,
    /// then from the side as the eagle comes down, lies there, gets up and flies off. RunFacesBatch films its face alone, larger
    /// (Logs/EagleFilm/Faces): what it answers a pawn's taunt, as the player sees it and near, then its faces in turn.
    /// It shows how the eagle looks; it checks nothing.
    /// </summary>
    [InitializeOnLoad]
    public static class EagleFilm
    {
        enum What { Yard, Opening, Faces }

        const string ActiveKey = "ChessFight.R1151.Film.Play", ExitKey = "ChessFight.R1151.Film.Exit", CodeKey = "ChessFight.R1151.Film.Code",
                     WhatKey = "ChessFight.R1151.Film.What";
        const string Report = "film.txt", Model = "Assets/Art/Tutorial/Models/TU_Eagle.fbx";
        const int Fps = 30;
        const int BitRate = 12000000;            // a second (Unity's own "High" gives 3.5 million: blocks and noise wherever something moves fast)
        const float RealLimit = 900f;            // s of real time at most

        sealed class Cut
        {
            public string name;
            public float seconds;                // s of the scene's time, the most it lasts
            public bool shown = true;            // (false: something is waited for, nothing filmed)
            public Action begin, end;
            public Action<float> each;           // every frame: s since it began; places the camera
            public Func<bool> over;              // it may end before its seconds
            public float[] stills;               // when pictures are kept (s since it began; none: one, halfway)
        }

        static readonly Queue<Cut> cuts = new Queue<Cut>();
        static Cut now;
        static float cutAt;
        static int lastFrame, frames, cutNumber, stillsTaken;
        static bool fresh, stopping;
        static double beganAt;
        static Camera view;
        static RenderTexture target;
        static Texture2D picture;
        static MediaEncoder encoder;
        static Vector3 eye, look;
        static bool coachHad, coachWas;

        static What Filmed => (What)SessionState.GetInt(WhatKey, 0);
        static string Folder => Filmed == What.Yard ? "Logs/EagleFilm" : "Logs/EagleFilm/" + Filmed;
        static string Film => Filmed == What.Yard ? "eagle.mp4" : Filmed.ToString().ToLowerInvariant() + ".mp4";
        static int Height => Filmed == What.Faces ? 1080 : 720;
        static int Width => Height * 16 / 9;

        static EagleFilm()
        {
            if (SessionState.GetBool(ActiveKey, false)) TutorialIntro.InBatchForTest = Filmed == What.Opening;
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static void Log(string line)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), line + "\n");
            Debug.Log("[EagleFilm] " + line);
        }

        [MenuItem("ChessFight/Development/Practice Yard/Film the eagle (R1151)", false, 24)]
        public static void RunBatch() => Run(What.Yard);

        [MenuItem("ChessFight/Development/Practice Yard/Film the eagle's faces (R1151)", false, 25)]
        public static void RunFacesBatch() => Run(What.Faces);

        [MenuItem("ChessFight/Development/Tutorial/Film the opening (R1151)", false, 24)]
        public static void RunOpeningBatch() => Run(What.Opening);

        static void Run(What what)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetInt(WhatKey, (int)what);
            TutorialIntro.InBatchForTest = what == What.Opening;
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.jpg")) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, Report), "R1151: " + (what == What.Opening ? "the tutorial's opening" : what == What.Faces ? "the practice yard's eagle, its faces" : "the practice yard's eagle") + ", filmed ("
                              + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")\n");
            LogModel();
            EditorSceneManager.OpenScene(what == What.Opening ? RagdollLabBuilder.TutorialScenePath : RagdollLabBuilder.PracticeYardScenePath);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 1);
            EditorApplication.update -= PlayWhenIdle;
            EditorApplication.update += PlayWhenIdle;
        }

        // The model as Unity took it in: its size, and what the ridges' pads do (their own normals come with the file: with none
        // of them a pad would come out lit as if it lay flat).
        static void LogModel()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var skin = model != null ? model.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (skin == null || skin.sharedMesh == null) { Log("model: none"); return; }
            Mesh mesh = skin.sharedMesh;
            Log("model: " + mesh.vertexCount + " points, " + mesh.triangles.Length / 3 + " triangles, " + skin.bones.Length + " bones, " + mesh.blendShapeCount + " shapes");
            Vector3[] moved = new Vector3[mesh.vertexCount], turned = new Vector3[mesh.vertexCount], along = new Vector3[mesh.vertexCount];
            float scale = skin.transform.lossyScale.x;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                mesh.GetBlendShapeFrameVertices(i, mesh.GetBlendShapeFrameCount(i) - 1, moved, turned, along);
                float far = 0f, turn = 0f;
                int many = 0;
                for (int k = 0; k < moved.Length; k++)
                {
                    far = Mathf.Max(far, moved[k].magnitude * scale);
                    turn = Mathf.Max(turn, turned[k].magnitude);
                    if (moved[k] != Vector3.zero || turned[k] != Vector3.zero) many++;
                }
                Log("  " + mesh.GetBlendShapeName(i) + ": " + many + " points, out by " + F(far * 1000f) + " mm at most, normals off by " + turn.ToString("0.000", CultureInfo.InvariantCulture) + " at most");
            }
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

        static void Begin()
        {
            stopping = false;
            now = null;
            cuts.Clear();
            frames = cutNumber = 0;
            lastFrame = -1;
            beganAt = EditorApplication.timeSinceStartup;
            Time.captureDeltaTime = 1f / Fps;
            view = new GameObject("Eagle film camera").AddComponent<Camera>();
            view.enabled = false;
            view.nearClipPlane = .1f;
            view.farClipPlane = 600f;
            view.aspect = (float)Width / Height;
            Object.DontDestroyOnLoad(view.gameObject);
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            target.Create();
            picture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            encoder = new MediaEncoder(Path.Combine(Folder, Film), new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = Fps, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High })
            {
                frameRate = new MediaRational(Fps), width = (uint)Width, height = (uint)Height, includeAlpha = false, targetBitRate = BitRate,
            });
            // The first rides' flying lesson is not wanted in the picture; this PC's own note of it is put back at the end.
            coachHad = GameSettings.Has(YardFlightCoach.DoneKey);
            coachWas = GameSettings.Bool(YardFlightCoach.DoneKey, false);
            GameSettings.SetBool(YardFlightCoach.DoneKey, true);
            if (Filmed == What.Opening) PlanOpening();
            else Plan(Filmed == What.Faces);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        // ------------------------------------------------------------------ what is filmed

        static PracticeYardCourse Yard => PracticeYardCourse.Current;
        static YardEagle Eagle => Yard != null && Yard.Eagles.Count > 0 ? Yard.Eagles[0] : null;
        static RagdollPawn Pawn => Yard != null ? Yard.Pawn : null;

        static void Look(float yaw, float pitch)
        {
            var orbit = Yard != null ? Yard.Orbit : null;
            if (orbit == null) return;
            orbit.FlyAt(orbit.transform.position, yaw, pitch);
            orbit.StopFly();
        }

        static void Add(string name, float seconds, Action begin, Action<float> each, Func<bool> over = null, Action end = null, bool shown = true, params float[] stills) =>
            cuts.Enqueue(new Cut { name = name, seconds = seconds, begin = begin, each = each, over = over, end = end, shown = shown, stills = stills.Length > 0 ? stills : new[] { seconds * .5f } });

        // The camera, held still or eased after what it looks at (`ease`: s it stays behind; a cut starts there at once).
        static void See(Vector3 from, Vector3 at, float fov, float ease = 0f)
        {
            float k = fresh || ease <= 0f ? 1f : 1f - Mathf.Exp(-1f / (Fps * ease));
            eye = Vector3.Lerp(eye, from, k);
            look = fresh ? at : Vector3.Lerp(look, at, Mathf.Min(1f, k * 2f));
            fresh = false;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            view.fieldOfView = fov;
        }

        // What the player sees: the game's own camera.
        static void AsThePlayer()
        {
            var main = Camera.main;
            if (main == null) return;
            view.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            view.fieldOfView = main.fieldOfView;
        }

        // The sky, and what is drawn at all, as the game's camera has it.
        static void LikeTheGames()
        {
            var main = Camera.main;
            if (main != null) { view.clearFlags = main.clearFlags; view.backgroundColor = main.backgroundColor; view.cullingMask = main.cullingMask; }
        }

        // Beside the eagle in the air: `off` in its own heading's directions (right, up, ahead).
        static void Chase(YardEagle e, Vector3 off, float fov, float ease, float yaw) => See(e.Position + Quaternion.Euler(0f, yaw, 0f) * off, e.Position + Vector3.up * .15f, fov, ease);

        static void Plan(bool facesOnly)
        {
            Vector3 ahead = Vector3.forward, right = Vector3.right, between = Vector3.zero;
            // The pawn in the ring, or `back` further off, facing the eagle.
            void Stand(float back) => Yard.Spawner.MoveTo(Eagle.RingCentre + ahead * back + Vector3.up * .05f, Quaternion.Euler(0f, Eagle.Perch.yaw + 180f, 0f));
            // Something nobody sees: up to speed before a part begins, on its way home.
            void Unseen(string name, float seconds, Action begin, Func<bool> over = null, Action end = null) => Add(name, seconds, begin, null, over, end, false);
            void Emote(int emote)
            {
                var p = Pawn;
                Vector3 to = Eagle.Home - p.Hips.position;
                to.y = 0f;
                if (!GameEmotes.Show(p, p.Piece, emote, GameEmotes.GroundUnder(p), to.normalized)) Log("      the pawn did not do emote " + emote);
            }

            Unseen("settle", 20f, null, () => Time.time > 3f && Eagle != null && Eagle.Bound && Pawn != null && Pawn.Hips != null);
            Unseen("ready", 1.5f, () =>
            {
                var e = Eagle;
                ahead = Quaternion.Euler(0f, e.Perch.yaw, 0f) * Vector3.forward;
                right = Quaternion.Euler(0f, e.Perch.yaw, 0f) * Vector3.right;
                between = Vector3.Lerp(e.Home, e.RingCentre, .4f);
                between.y = e.Home.y + .15f;
                LikeTheGames();
                Stand(.25f);
            });
            if (facesOnly)
            {
                Vector3 Top() => Eagle.Home - Vector3.up * EagleBody.StandHeight;
                float[] when = { .6f, 1.5f, 2.6f, 3.6f, 4.7f };
                Unseen("behind the pawn", 2f, () => Look(Eagle.Perch.yaw + 180f, L.LevelPitch));
                Add("taunt_as_the_player", 5f, () => Emote(1), t => AsThePlayer(), end: () => GameEmotes.Stop(Pawn), stills: when);
                Unseen("calm again", 1.5f, null);
                Add("taunt_near", 5f, () => Emote(1), t => See(Top() + ahead * 4.2f + right * .25f + Vector3.up * 1.95f, Top() + ahead * .75f + Vector3.up * 1.62f, 20.6f), end: () => GameEmotes.Stop(Pawn), stills: when);
                Faces();
                return;
            }
            Add("perch", 3f, null, t => See(Eagle.Home + ahead * 4.4f - right * (2.6f - .25f * t) + Vector3.up * .9f, Eagle.Home + Vector3.up * .25f, 38f));
            Add("feet", 2f, null, t => See(Eagle.Home + ahead * 2f - right * (1.45f - .15f * t) - Vector3.up * .3f, Eagle.Home + ahead * .12f - Vector3.up * .55f, 36f));
            Add("folded_wing", 2f, null, t => See(Eagle.Home + ahead * (.75f - .3f * t) - right * 3f + Vector3.up * .45f, Eagle.Home - ahead * .15f - right * .15f + Vector3.up * .05f, 42f));

            // The pawn's five emotes and what the eagle answers (basic, taunt, joy, dismay, rage).
            string[] answers = { "greet", "refuse", "dance", "droop", "flare" };
            for (int i = 0; i < answers.Length; i++)
            {
                int emote = i;
                Add("emote_" + answers[i], i == 1 || i == 2 ? 4.6f : 3.7f, () => Emote(emote), t => See(between - right * 4.6f + ahead * 1.3f + Vector3.up * .75f, between + Vector3.up * .1f, 46f), end: () => GameEmotes.Stop(Pawn),
                    stills: i == 1 ? new[] { 1.4f, 3.3f } : new float[0]);
            }

            // The faces, one after the other, the pawn out of the picture behind the camera.
            void Faces()
            {
                Unseen("aside", 1.5f, () => Stand(.9f));
                foreach (EagleMood mood in Enum.GetValues(typeof(EagleMood)))
                {
                    var one = mood;
                    float side = one == EagleMood.Wink ? .45f : one == EagleMood.Displeased ? -.1f : -.45f;   // (it winks with its right eye, and looks out of the corner of its eyes at whoever displeases it)
                    Add("face_" + one.ToString().ToLowerInvariant(), 1.6f, () => Eagle.FeelForTest(one, 1.65f),
                        t => See(Eagle.HeadNow + ahead * 2.15f + right * side + Vector3.up * .12f, Eagle.HeadNow + ahead * .15f + Vector3.up * .04f, 25f, .5f));
                }
            }
            Faces();

            // The displeased face the slow way: near, then from where the player stands.
            Add("glare", 7.4f, () => Eagle.GlareForTest(7.6f), t => See(Eagle.HeadNow + ahead * 2.5f - right * .12f + Vector3.up * .1f, Eagle.HeadNow + ahead * .1f + Vector3.up * .05f, 27f, .6f), stills: new[] { .1f, 1.3f, 2.7f, 3.5f, 4.4f, 5.08f, 6.6f });
            Unseen("back in the ring", 2.5f, () => { Stand(.6f); Look(Eagle.Perch.yaw + 180f, L.LevelPitch); });
            Add("glare_as_the_player", 6.4f, () => Eagle.GlareForTest(6.6f), t => AsThePlayer(), stills: new[] { 2.7f, 4.4f });

            Add("getting_on", 5f, () =>
            {
                Stand(.1f);
                YardEagle.AutoBoardForTest = true;
                Look(Eagle.Perch.yaw, L.LevelPitch - 6f);
                Eagle.DriveForTest(new Vector2(0f, 1f));
            }, t => See(Eagle.Home + ahead * 5.2f - right * 4.2f + Vector3.up * 1.2f, Eagle.Position + Vector3.up * .3f, 46f, .25f), () => Eagle.Now == YardEagle.Mode.Flying && Eagle.Speed > 4f);

            // In the air: every part after a run-up nobody sees (put somewhere, it starts from standing).
            Unseen("up to speed", 2.4f, () => Fly(new Vector3(-46f, 10f, -8f), 90f, L.LevelPitch, new Vector2(0f, 1f)));
            Add("beat_side", 3f, null, t => Chase(Eagle, new Vector3(5.6f, .5f, .6f), 46f, .1f, 90f));
            Add("beat_ahead", 2.4f, null, t => Chase(Eagle, new Vector3(1.4f, .9f, 6.2f), 46f, .1f, 90f));
            Add("beat_below", 2.4f, null, t => Chase(Eagle, new Vector3(1.7f, -1.9f, 4.4f), 44f, .1f, 90f));
            Add("glide", 2f, () => Eagle.DriveForTest(Vector2.zero), t => Chase(Eagle, new Vector3(-3.6f, 2.2f, 4.2f), 48f, .12f, 90f));
            Unseen("up to speed", 2.2f, () => Fly(new Vector3(-30f, 11f, 10f), 90f, L.LevelPitch, new Vector2(0f, 1f)));
            Add("turn", 2f, null, t => { if (t > .3f) Look(180f, L.LevelPitch); Chase(Eagle, new Vector3(-1.5f, 3f, -6.4f), 52f, .2f, Eagle.Heading); });
            Unseen("up to speed", 2f, () => Fly(new Vector3(10f, 5f, 30f), 200f, L.LevelPitch, new Vector2(0f, 1f)));
            Add("climb", 2.2f, () => Look(200f, L.LevelPitch - 34f), t => Chase(Eagle, new Vector3(4.4f, .4f, 3.4f), 50f, .14f, 200f));
            Unseen("up to speed", 1.8f, () => Fly(new Vector3(0f, 17.5f, 32f), 180f, L.LevelPitch, new Vector2(0f, 1f)));
            Add("dive", 2.2f, () => { Look(180f, 55f); Eagle.DriveForTest(new Vector2(0f, 1f), sprint: true); }, t => Chase(Eagle, new Vector3(-4.8f, .9f, 1.4f), 52f, .08f, 180f));
            Add("out_of_the_dive", 1.4f, () => { Look(180f, L.LevelPitch - 22f); Eagle.DriveForTest(Vector2.zero); }, t => Chase(Eagle, new Vector3(-4.6f, .8f, 3.4f), 52f, .14f, 180f));
            Unseen("into the hover", 2f, () => Fly(new Vector3(-2f, 7f, -2f), 180f, L.LevelPitch, new Vector2(0f, -1f)));
            Add("hover", 2.8f, null, t => Chase(Eagle, new Vector3(-3.6f, .5f, 4.4f), 46f, .2f, 180f));
            Add("surge", 1f, () => Eagle.DriveForTest(new Vector2(0f, -1f), jump: true), t => { if (t > .1f) Eagle.DriveForTest(new Vector2(0f, -1f)); Chase(Eagle, new Vector3(-3.6f, .5f, 4.4f), 46f, .3f, 180f); });
            Add("cry", 1.2f, () => Eagle.CryForTest(), t => See(Eagle.HeadNow + new Vector3(1.3f, .1f, -2.3f), Eagle.HeadNow, 42f, .2f));

            // Low over the moat south of the yard, the feet in the water (where PracticeYardValidation's F16 measures it).
            Unseen("down to the water", 2.2f, () => Fly(new Vector3(35f, -3f, -42f), 270f, 45f, new Vector2(0f, 1f)));
            Add("skim", 2.4f, null, t => Chase(Eagle, new Vector3(3.6f, -.1f, 1.8f), 46f, .08f, 270f));

            // The rider's own view: straight on, a turn, a look down past the head.
            Unseen("up to speed", 2.2f, () => Fly(new Vector3(-34f, 8f, -24f), 60f, L.LevelPitch, new Vector2(0f, 1f)));
            Add("as_the_rider", 5f, null, t =>
            {
                Look(60f - 70f * Mathf.SmoothStep(0f, 1f, (t - 1.2f) / 2f), Mathf.Lerp(L.LevelPitch, 32f, Mathf.SmoothStep(0f, 1f, (t - 3.4f) / 1.2f)));
                AsThePlayer();
            });

            // Home with the rider still on (the get-off key held, high up), and down onto the perch.
            Unseen("going home", 20f, () => Eagle.DriveForTest(Vector2.zero, use: true), () => Eagle.Now == YardEagle.Mode.Landing || Eagle.Now == YardEagle.Mode.Perched, () => Eagle.StopDrivingForTest());
            Add("landing", 5f, () => YardEagle.AutoBoardForTest = false, t => See(Eagle.Home + ahead * 6.4f - right * 3.6f + Vector3.up * .7f, Eagle.Position + Vector3.up * .1f, 48f, .15f));
        }

        // The tutorial's opening, once through (TutorialIntro plays it by its own clock).
        static void PlanOpening()
        {
            TutorialIntro intro = null;
            Vector3 ahead = Quaternion.Euler(0f, TutorialLayout.StartYaw, 0f) * Vector3.forward, right = Vector3.Cross(Vector3.up, ahead);
            void Until(string name, float from, float to, Action<float> each) => Add(name, to - from, null, each, () => !intro.gameObject.activeSelf);
            void FromTheSide(float back, float aside, float up, float fov) =>
                See(TutorialLayout.Start - ahead * back + right * aside + Vector3.up * up, intro.transform.position + Vector3.up * .1f, fov, .12f);

            Add("settle", 20f, null, null, () => (intro = Object.FindFirstObjectByType<TutorialIntro>()) != null && TutorialIntro.Clock > 0f, LikeTheGames, false);
            Until("ride", 0f, 8.8f, t => AsThePlayer());
            Until("landing", 8.8f, 11.7f, t => FromTheSide(4.5f, 6.2f, 1.3f, 50f));
            Until("winded", 11.7f, 14.2f, t => FromTheSide(-.6f, 3.6f, 1f, 46f));
            Until("getting_up", 14.2f, 15.8f, t => FromTheSide(-1.2f, 3.9f, 1f, 48f));
            Until("leaving", 15.8f, 19f, t => FromTheSide(-1.2f, 4.6f, .9f, 54f));
        }

        // The ridden eagle somewhere at once, flying that way.
        static void Fly(Vector3 at, float yaw, float pitch, Vector2 keys, bool sprint = false)
        {
            Eagle.PlaceForTest(at, yaw);
            Look(yaw, pitch);
            Eagle.DriveForTest(keys, sprint);
        }

        // ------------------------------------------------------------------ every frame

        static void Tick()
        {
            if (stopping || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            if (EditorApplication.timeSinceStartup - beganAt > RealLimit) { Log("STOPPED: it took too long"); Finish(1); return; }
            try
            {
                if (now != null && (Time.time - cutAt >= now.seconds - .5f / Fps || now.over != null && now.over()))
                {
                    now.end?.Invoke();
                    now = null;
                }
                if (now == null)
                {
                    if (cuts.Count == 0) { Finish(0); return; }
                    now = cuts.Dequeue();
                    cutAt = Time.time;
                    fresh = true;
                    stillsTaken = 0;
                    if (now.shown) { cutNumber++; Log(F(frames / (double)Fps) + " s  " + now.name); }
                    now.begin?.Invoke();
                }
                if (!now.shown || now.each == null) return;
                now.each(Time.time - cutAt);
                Shoot();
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
            if (stillsTaken >= now.stills.Length || Time.time - cutAt < now.stills[stillsTaken]) return;
            stillsTaken++;
            File.WriteAllBytes(Path.Combine(Folder, cutNumber.ToString("00", CultureInfo.InvariantCulture) + "_" + now.name + (now.stills.Length > 1 ? "_" + stillsTaken : "") + ".jpg"), picture.EncodeToJPG(92));
        }

        static void Finish(int code)
        {
            stopping = true;
            EditorApplication.update -= Tick;
            encoder?.Dispose();
            encoder = null;
            Time.captureDeltaTime = 0f;
            if (coachHad) GameSettings.SetBool(YardFlightCoach.DoneKey, coachWas);
            else GameSettings.Forget(YardFlightCoach.DoneKey);
            Log("film " + Film + ": " + frames + " frames at " + Fps + " a second (" + F(frames / (double)Fps) + " s), " + F(EditorApplication.timeSinceStartup - beganAt) + " s to make");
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
