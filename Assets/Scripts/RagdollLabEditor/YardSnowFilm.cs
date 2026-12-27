using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using L = ChessFight.RagdollLab.PracticeYardLayout;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R1159: a film of the practice yard's row of pieces, its snowball fight and its snowmen as the game draws them, for a look
    /// without anybody playing: along the row, the pawn turning into every piece and then black, the snow, a ball packed close
    /// up, a throw aimed as its player sees it, a bot throwing back, the same from the side, the snow it leaves on a head, a stone
    /// hidden and what it does, another piece's throw, and a fight with all three bots; then a big ball gathered and rolled, two
    /// more put on it, the snowman that throws back, loses its head and gets it back, is dived through, a ball sent off at the
    /// bots, a pawn that is a snowman itself, one after every piece, a bot that makes one by itself, one rolled along the big
    /// keyboard, and an eagle hit by a ball; and the snow as a playground (R1159 ③): walked and run in, leapt and stopped short
    /// in, the prints that stay, white ones out of it, breath; a ball that grows and grows, snowmen of all sizes, a great one that
    /// takes in whoever it meets, seen by its player, from the side and from within, one dived into, and one twice as high as a
    /// pawn. No button is pressed: the pawn is placed, the right one is YardSnow.KeyForTest, the left one and a step the pawn's own
    /// command, as PracticeYardValidation does.
    ///   Unity -batchmode -projectPath &lt;project&gt; -executeMethod ChessFight.RagdollLab.Editor.YardSnowFilm.RunBatch -logFile &lt;file&gt;
    /// Results: Logs/YardSnowFilm/snow.mp4, snowman.mp4 (from the big ball on) and snowplay.mp4 (the playground); -filmOnlySnowmen
    /// and -filmOnlySnowplay make only that one. H.264, Unity's own encoder, 30 a second of the scene's time; a picture out of
    /// every part (NN_name.jpg) and film.txt (when each
    /// part begins). It needs a graphics device. It draws the world, and the
    /// aiming dot where a part is seen as its player sees it; the screen's texts are not in it. It checks nothing.
    /// </summary>
    [InitializeOnLoad]
    public static class YardSnowFilm
    {
        const string ActiveKey = "ChessFight.R1159.Film.Play", ExitKey = "ChessFight.R1159.Film.Exit", CodeKey = "ChessFight.R1159.Film.Code";
        const string Folder = "Logs/YardSnowFilm", Report = "film.txt", First = "snow.mp4", Snowmen = "snowman.mp4", Snowplay = "snowplay.mp4";
        const int Fps = 30, Width = 1920, Height = 1080;
        // (Bits a second. Unity's own "High" is some four million: the picture goes to pieces when the view swings round.)
        const int Rate = 18000000;
        const float RealLimit = 900f;            // s of real time at most

        sealed class Cut
        {
            public string name;
            public float seconds, still;         // s of the scene's time at most; when its picture is taken
            public bool shown = true;            // (false: something is waited for, nothing filmed)
            public int every = 1;                // only every so many frames of it are filmed: so much faster it goes
            public Action begin, end;
            public Action<float> each;           // every frame: s since it began; places the camera
            public Func<bool> over;              // it may end before its seconds
        }

        static readonly Queue<Cut> cuts = new Queue<Cut>();
        static Cut now;
        static float cutAt;
        static int lastFrame, frames, cutNumber, seen;
        static string film;                      // the file the pictures go to now, and frames of it so far (`frames`)
        static bool stillTaken, stopping, seenByPlayer;
        static double beganAt;
        static Camera view;
        static RenderTexture target;
        static Texture2D picture;
        static MediaEncoder encoder;

        static YardSnowFilm()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ActiveKey, false)) YardSnow.HeardForFilm = Hear;   // (before the yard is built, which asks for it)
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        /// <summary>-filmOnlySnowmen: the second film by itself; -filmOnlySnowplay: the third.</summary>
        static bool OnlySnowmen => Array.IndexOf(Environment.GetCommandLineArgs(), "-filmOnlySnowmen") >= 0;
        static bool OnlySnowplay => Array.IndexOf(Environment.GetCommandLineArgs(), "-filmOnlySnowplay") >= 0;

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static void Log(string line)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), line + "\n");
            Debug.Log("[YardSnowFilm] " + line);
        }

        [MenuItem("ChessFight/Development/Practice Yard/Film the pieces and the snow (R1159)", false, 25)]
        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            foreach (var old in Directory.GetFiles(Folder, "*.jpg")) File.Delete(old);
            File.WriteAllText(Path.Combine(Folder, Report), "R1159: the practice yard's pieces, its snowball fight and its snowmen, filmed (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")\n");
            EditorSceneManager.OpenScene(RagdollLabBuilder.PracticeYardScenePath);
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

        static void Begin()
        {
            stopping = false;
            now = null;
            cuts.Clear();
            frames = cutNumber = 0;
            lastFrame = -1;
            beganAt = EditorApplication.timeSinceStartup;
            Time.captureDeltaTime = 1f / Fps;
            view = new GameObject("Snow film camera").AddComponent<Camera>();
            view.enabled = false;
            view.nearClipPlane = .1f;
            view.farClipPlane = 600f;
            view.aspect = (float)Width / Height;
#if CF_URP
            // The grade and the edges of the player's own camera (GameLook gives them only to a camera that draws to the screen).
            var data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
#endif
            Object.DontDestroyOnLoad(view.gameObject);
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            target.Create();
            picture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            film = null;
            Plan();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        // What is heard while a cut is on, with the film's own time (s): name, loudness and side for the camera that films (-1 left ..
        // 1 right), and pitch. The films have no sound; this list beside them says what to mix to them.
        static void Hear(string sound, Vector3 at, float loud, float pitch, Vector2 within)
        {
            if (film == null || now == null || !now.shown || now.every > 1) return;
            Vector3 there = view.transform.InverseTransformPoint(at);
            loud *= Mathf.Lerp(1f, 1f - Mathf.InverseLerp(within.x, within.y, there.magnitude), .9f);
            float side = there.x / Mathf.Max(1f, there.magnitude);
            string numbers = string.Format(CultureInfo.InvariantCulture, "{0:0.000}\t{1:0.000}\t{2:0.000}\t{3:0.000}\t", frames / (double)Fps, loud, side, pitch);
            File.AppendAllText(Path.Combine(Folder, film + ".sounds.txt"), numbers + sound + "\n");
        }

        // From now on the pictures go to this file.
        static void OpenFilm(string name)
        {
            CloseFilm();
            film = name;
            File.WriteAllText(Path.Combine(Folder, film + ".sounds.txt"), "");
            var h264 = new H264EncoderAttributes { gopSize = Fps, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High };
            encoder = new MediaEncoder(Path.Combine(Folder, film), new VideoTrackEncoderAttributes(h264)
            {
                frameRate = new MediaRational(Fps), width = Width, height = Height, includeAlpha = false, targetBitRate = Rate,
            });
        }

        static void CloseFilm()
        {
            encoder?.Dispose();
            encoder = null;
            if (film != null) Log("film " + film + ": " + frames + " frames at " + Fps + " a second (" + F(frames / (double)Fps) + " s)");
            film = null;
            frames = 0;
        }

        // ------------------------------------------------------------------ what is filmed

        static PracticeYardCourse Yard => PracticeYardCourse.Current;
        static RagdollPawn Pawn => Yard != null ? Yard.Pawn : null;
        static SnowHands Hands => Pawn.Snow.Hands;
        static RagdollPawn Bot(int i) => Yard.Bots[i];
        static Vector3 Middle(RagdollPawn pawn) => pawn.Hips.position + Vector3.up * .25f;
        static Vector3 Head(RagdollPawn pawn) => pawn.bodies[(int)BodyId.Head].position;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static void Put(Vector3 at, float yaw) => Yard.Spawner.MoveTo(at + Vector3.up * .05f, Quaternion.Euler(0f, yaw, 0f));

        static void Pin(int bot, Vector3 at, float yaw, float seconds = 300f) => Yard.Bots.PinForTest(bot, at + Vector3.up * .1f, yaw, seconds);

        // hold: the left button is down (it is up again when the next order does not say so); click: it goes down now.
        static void Order(Vector3 move, bool hold = false, bool click = false, bool sprint = false, bool jump = false) =>
            Yard.Spawner.Driver.SetCommand(new CharacterCommand { Move = move, ShoveHeld = hold || click, Shove = click, Sprint = sprint, Jump = jump, Aim = move.sqrMagnitude > .01f ? move.normalized : Pawn.Facing });

        static void Look(float yaw, float pitch)
        {
            var orbit = Yard.Orbit;
            if (orbit == null) return;
            orbit.FlyAt(orbit.transform.position, yaw, pitch);
            orbit.StopFly();
            Yard.Snow?.SightForFilm();
        }

        // The game's own camera turned toward a point, at most so many degrees a frame.
        static void TurnTo(Vector3 point, float most)
        {
            var orbit = Yard.Orbit;
            if (orbit == null) return;
            Vector3 way = (point - orbit.transform.position).normalized;
            float pitch = Mathf.DeltaAngle(0f, orbit.transform.eulerAngles.x);
            Look(Mathf.MoveTowardsAngle(orbit.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, most), Mathf.MoveTowards(pitch, -Mathf.Asin(way.y) * Mathf.Rad2Deg, most));
        }

        static void See(Vector3 from, Vector3 at, float fov)
        {
            view.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            view.fieldOfView = fov;
        }

        // What the player sees: the game's own camera.
        static void SeeAsPlayer()
        {
            var eye = Yard.Orbit.transform;
            view.transform.SetPositionAndRotation(eye.position, eye.rotation);
            var main = Camera.main;
            if (main != null) view.fieldOfView = main.fieldOfView;
            seenByPlayer = true;
        }

        static void Add(string name, float seconds, float still, Action begin, Action<float> each, Func<bool> over = null, Action end = null, int every = 1) =>
            cuts.Enqueue(new Cut { name = name, seconds = seconds, still = still, begin = begin, each = each, over = over, end = end, every = every });

        // Something nobody sees: put in place, turned round, waited for.
        static void Unseen(string name, float seconds, Action begin, Action<float> each = null, Func<bool> over = null, Action end = null) =>
            cuts.Enqueue(new Cut { name = name, seconds = seconds, begin = begin, each = each, over = over, end = end, shown = false });

        // One click of the right button, and half a second for it.
        static void PackUnseen() => Unseen("a ball packed", 3f, null, t => YardSnow.KeyForTest = t < .15f, () => Hands.Phase == SnowPhase.Ball, () => YardSnow.KeyForTest = false);

        static void Plan()
        {
            Vector3 stand = new Vector3(8.6f, 0f, 7.6f), foe = new Vector3(3.4f, 0f, 7.4f), near = new Vector3(4.4f, 0f, 7.5f);

            Unseen("settle", 20f, null, null, () => Time.time > 3f && Pawn != null && Pawn.Hips != null && Pawn.Snow != null && Yard.Pieces != null && Yard.Bots.Count > 2);
            Unseen("ready", 1.2f, () =>
            {
                var main = Camera.main;
                if (main != null) { view.clearFlags = main.clearFlags; view.backgroundColor = main.backgroundColor; view.cullingMask = main.cullingMask; }
                Yard.Bots.BuildSnowmen = false;   // (one does when it is told to)
                Pin(0, new Vector3(4f, 0f, 6f), 200f);
                Pin(1, new Vector3(8f, 0f, 8f), 200f);
                Pin(2, new Vector3(1f, 0f, 9f), 160f);
                Put(new Vector3(-12.9f, 0f, -.75f), 180f);
                if (!OnlySnowmen && !OnlySnowplay) OpenFilm(First);
            });
            if (OnlySnowplay) { PlanSnowplay(); return; }
            if (OnlySnowmen) { PlanSnowman(); return; }

            // The row, and what each pad does.
            Vector3 row = L.PieceRow, last = L.PieceRow + Vector3.right * (L.PieceApart * 6f);
            Add("row", 4.2f, 2f, null, t =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t / 4.2f);
                Vector3 at = Vector3.Lerp(row + new Vector3(1.6f, 0f, 0f), last - new Vector3(1.6f, 0f, 0f), s);
                See(at + new Vector3(-.5f, 1.75f, -4.3f), at + new Vector3(0f, .55f, 1f), 46f);
            });
            string[] turns = { "", "turns_knight", "turns_bishop", "turns_rook", "turns_queen", "turns_king", "to_black" };   // the pads' own order (YardPieces)
            for (int n = 1; n < turns.Length; n++)
            {
                int i = n;
                bool pressed = false;
                Vector3 pad = row + Vector3.right * (L.PieceApart * i);
                Unseen("onto a pad", .7f, () => { pressed = false; Put(pad, 180f); });
                Add(turns[i], 1.5f, 1.3f, null, t =>
                {
                    if (!pressed && t > .35f) { pressed = true; Yard.Pieces.Press(i); }
                    See(pad + new Vector3(1.5f, 1.05f, -3.3f), pad + new Vector3(0f, .6f, .5f), 40f);
                });
            }
            bool again = false;
            Unseen("onto the pawn's pad", .7f, () => { again = false; Put(row, 180f); });
            Add("a_black_pawn", 1.5f, 1.3f, null, t =>
            {
                if (!again && t > .35f) { again = true; Yard.Pieces.Press(0); }
                See(row + new Vector3(1.5f, 1.05f, -3.3f), row + new Vector3(0f, .6f, .5f), 40f);
            }, null, () => Yard.Pieces.Press(6));

            // The snow, with the bots about their business in it.
            Unseen("white again, the bots free", 2f, () => { for (int i = 0; i < 3; i++) Pin(i, L.BotHomes[i], 200f, 0f); Put(stand, 270f); Look(270f, 14f); });
            Add("snow_wide", 3.6f, 1.8f, null, t => See(new Vector3(-1f + .8f * t, 5.4f - .35f * t, -5.2f + .3f * t), new Vector3(1.2f, .1f, 7.4f), 58f));

            // A ball packed.
            Unseen("in the snow", 1f, () =>
            {
                Pin(0, foe, 90f);
                Pin(1, new Vector3(11f, 0f, 2f), 200f);
                Pin(2, new Vector3(13f, 0f, 2f), 200f);
                Put(stand, 270f);
            });
            Add("packing", 1.8f, .62f, null, t =>
            {
                YardSnow.KeyForTest = t > .25f && t < .4f;
                Vector3 at = Pawn.Hips.position;
                See(at + new Vector3(-1.45f, .5f, -1.55f), at + Vector3.up * .16f, 40f);
            }, null, () => YardSnow.KeyForTest = false);

            // Aimed and thrown, as its player sees it, and what comes back.
            Unseen("the view turned to the bot", 1.2f, null, t => TurnTo(Middle(Bot(0)), 6f));
            Add("aimed_and_thrown_as_the_player_sees_it", 4f, 1.9f, null, t =>
            {
                TurnTo(Middle(Bot(0)) + Vector3.forward * (1.6f * Mathf.Clamp01((1.5f - t) / .8f)), 2f);   // from beside it onto it
                Order(Vector3.zero, t > .5f && t < 2.2f);
                SeeAsPlayer();
            });
            int back = 0, taken = 0;
            Unseen("the bot free", .1f, () => { back = Yard.Bots.ThrownBack; taken = Yard.Snow.HitsShown; Pin(0, Flat(Bot(0).Hips.position), 90f, 0f); Yard.Bots.HitBySnow(Bot(0), Pawn); });
            Add("the_bot_throws_back", 5f, 1.4f, null, t => { TurnTo(Middle(Bot(0)), 3f); SeeAsPlayer(); },
                () => Yard.Snow.HitsShown > taken && Yard.Bots.ThrownBack > back && Yard.Snow.InFlight == 0 && Time.time - cutAt > 2.6f);

            // From the side.
            Unseen("in place again", 1f, () => { Pin(0, near, 90f); Put(stand, 270f); Look(270f, 14f); });
            PackUnseen();
            Unseen("the view turned to the bot", 1f, null, t => TurnTo(Middle(Bot(0)), 6f));
            Add("throw_from_the_side", 2.6f, .85f, null, t =>
            {
                TurnTo(Middle(Bot(0)), 3f);
                Order(Vector3.zero, t > .2f && t < 1f);
                See(new Vector3(6.5f, 1f, 3.7f), new Vector3(6.5f, .5f, 7.5f), 50f);
            });

            // What stays on a head: a ball on each side of it.
            for (int n = 0; n < 2; n++)
            {
                int side = n;
                Unseen("beside it", .8f, () => { Pin(0, near, 90f); Put(near + new Vector3(3.2f, 0f, side == 0 ? 1.6f : -1.6f), 270f); });
                PackUnseen();
                Unseen("at its head", 1.4f, null, t => { TurnTo(Head(Bot(0)), 6f); Order(Vector3.zero, t > .5f && t < 1.1f); });
            }
            Add("the_snow_on_a_head", 3.4f, 1.2f, null, t =>
            {
                Vector3 at = Head(Bot(0));
                float round = (20f + 28f * t) * Mathf.Deg2Rad;
                See(at + new Vector3(Mathf.Cos(round), .28f, Mathf.Sin(round) - .35f) * 1.9f, at - Vector3.up * .1f, 40f);
            });

            // The stone.
            Unseen("back in place", 1f, () => { Put(stand, 270f); Look(270f, 14f); });
            PackUnseen();
            Add("hiding_a_stone", 1.7f, .75f, null, t =>
            {
                YardSnow.KeyForTest = t > .25f && !Hands.Stone;
                Vector3 at = Pawn.Hips.position;
                See(at + new Vector3(-1.45f, .5f, -1.55f), at + Vector3.up * .16f, 40f);
            }, null, () => YardSnow.KeyForTest = false);
            Unseen("the view turned to the bot", 1f, () => Pin(0, near, 90f), t => TurnTo(Middle(Bot(0)), 6f));
            Add("the_stone", 3f, 1.4f, null, t =>
            {
                TurnTo(Middle(Bot(0)), 3f);
                Order(Vector3.zero, t > .2f && t < .7f);
                See(new Vector3(5.9f - .2f * t, 1f, 4.1f), new Vector3(5.9f - .35f * t, .4f, 7.5f), 48f);
            });

            // Another piece's throw.
            Unseen("a queen", 1.2f, () => { Yard.Local.Piece = PieceKind.Queen; Pin(0, near, 90f); Put(stand, 270f); Look(270f, 14f); });
            PackUnseen();
            Unseen("the view turned to the bot", 1f, null, t => TurnTo(Middle(Bot(0)), 6f));
            Add("a_queen_throws", 2.2f, .7f, null, t =>
            {
                TurnTo(Middle(Bot(0)), 3f);
                Order(Vector3.zero, t > .2f && t < .8f);
                See(new Vector3(6.6f, 1.1f, 3.5f), new Vector3(6.6f, .65f, 7.5f), 50f);
            });

            // All three of them against one pawn.
            Unseen("three against one", 1.2f, () =>
            {
                Yard.Local.Piece = PieceKind.Pawn;
                Put(new Vector3(9.4f, 0f, 6.4f), 270f);
                Look(270f, 14f);
                Pin(0, new Vector3(3.6f, 0f, 9f), 90f, 0f);
                Pin(1, new Vector3(1.8f, 0f, 6.8f), 90f, 0f);
                Pin(2, new Vector3(4f, 0f, 4.9f), 90f, 0f);
            }, t => TurnTo(Middle(Bot(1)), 6f), null, () => { for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) Yard.Bots.HitBySnow(Bot(i), Pawn); });
            Add("a_fight", 10f, 2.5f, null, t => { Fight(t); SeeAsPlayer(); }, null, () => YardSnow.KeyForTest = false);
            PlanSnowman();
            PlanSnowplay();
        }

        // ------------------------------------------------------------------ the big snowballs and the snowmen

        static readonly List<BigNet> bigs = new List<BigNet>();

        static BigNet Big(Predicate<BigNet> which) { Yard.Snow.CaptureBigs(bigs); return bigs.Find(which); }
        static BigNet Rolled() => Big(b => b.held);
        static BigNet Lying() => Big(b => b.count == 1 && !b.held);
        static BigNet Man() => Big(b => b.count > 1);
        static Vector3 Belly() { var b = Man(); return b.at + Vector3.up * SnowRules.Rise(b.r0, b.r1); }
        static Vector3 Top() { var b = Man(); return Belly() + Vector3.up * (b.count > 2 ? SnowRules.Rise(b.r1, b.r2) : 0f); }

        // So far round a point (degrees; 0: from the east, 90: from the north), so far off and so high.
        static void SeeRound(Vector3 at, float angle, float off, float high, float fov, float aimHigh)
        {
            angle *= Mathf.Deg2Rad;
            See(at + new Vector3(Mathf.Cos(angle) * off, high, Mathf.Sin(angle) * off), at + Vector3.up * aimHigh, fov);
        }

        static void PlanSnowman()
        {
            Vector3 start = new Vector3(9.7f, 0f, 7.6f), west = Vector3.left, stood = Vector3.zero;
            float buriedAt = -1f, freeAt = -1f;
            void Out() { for (int i = 0; i < 3; i++) Pin(i, new Vector3(11f + 2f * i, 0f, 2f), 200f); }

            Unseen("to the snow", 1.4f, () =>
            {
                OpenFilm(Snowmen);
                YardSnow.KeyForTest = false;
                Yard.Snow.ClearBigs();
                Yard.Local.Piece = PieceKind.Pawn;
                Out();
                Put(start, 270f);
                Look(270f, 16f);
            });
            Add("gathering_a_big_one", 2.7f, 1.2f, null, t =>
            {
                YardSnow.KeyForTest = t > .2f;
                if (t > 2f) Order(west);
                Vector3 at = Pawn.Hips.position;
                See(at + new Vector3(-1.5f, .5f, -1.75f), at + new Vector3(-.25f, .03f, 0f), 42f);
            });
            Add("rolling_it_as_the_player_sees_it", 1.4f, .9f, null, t => { Order(west); SeeAsPlayer(); });
            Add("rolling_it_from_the_side", 1.2f, .7f, null, t =>
            {
                Order(west);
                Vector3 at = Pawn.Hips.position;
                See(at + new Vector3(-.4f, .3f, -2.3f), at + new Vector3(-.35f, -.02f, 0f), 42f);
            }, null, () => YardSnow.KeyForTest = false);

            // The second and the third go up on it, each rolled a shorter way than the one before: as large as they were rolled they stay.
            for (int n = 2; n <= 3; n++)
            {
                int of = n;
                Unseen("another one", 14f, () => { Put(new Vector3((of == 2 ? Lying() : Man()).at.x + (of == 2 ? 4.4f : 3f), 0f, start.z), 270f); Look(270f, 16f); }, t =>
                {
                    YardSnow.KeyForTest = t > .7f;
                    if (Hands.Phase == SnowPhase.Rolling) Order(west);
                }, () => Rolled().id != 0 && Rolled().at.x - (of == 2 ? Lying() : Man()).at.x < 1.5f);
                Add(of == 2 ? "one_on_the_other" : "the_third_one", of == 2 ? 3.4f : 6f, of == 2 ? 2.4f : 3f, null, t =>
                {
                    var man = Man();
                    bool up = man.count == of;
                    YardSnow.KeyForTest = !up;
                    // Up there, its maker walks round before it, and its head comes after.
                    Vector3 to = Flat(Pawn.Hips.position - man.at);
                    Order(!up ? west : of == 3 && t > 2.4f ? Vector3.Cross(Vector3.up, to).normalized * .6f : Vector3.zero);
                    Vector3 at = up || of == 3 ? man.at : Lying().at;
                    // (From higher up then: over the head of the one who walks by.)
                    float over = of == 3 ? Mathf.SmoothStep(0f, 1f, (t - 1.8f) / 1.2f) : 0f;
                    SeeRound(at, Mathf.Lerp(-80f, of == 2 ? -38f : -45f, Mathf.SmoothStep(0f, 1f, t / 2.6f)), (of == 2 ? 2.9f : 3.6f) + .4f * over, (of == 2 ? .8f : 1f) + .85f * over, 43f, of == 2 ? .6f : .92f);
                });
            }

            // Hit, it throws one back.
            void Off()
            {
                Unseen("some way off", 1f, () => { YardSnow.KeyForTest = false; Put(new Vector3(Man().at.x + 4f, 0f, Man().at.z), 270f); Look(270f, 14f); });
                PackUnseen();
            }
            Off();
            Unseen("the view turned to it", 1f, null, t => TurnTo(Belly(), 6f));
            Add("it_throws_one_back", 3f, 1.35f, null, t =>
            {
                TurnTo(Belly(), 3f);
                Order(Vector3.zero, t > .2f && t < .6f);
                Vector3 at = Man().at;
                See(at + new Vector3(2f, 1.05f, -3.9f), at + new Vector3(1.9f, .62f, 0f), 50f);
            });
            // A stone takes its head off; it is put back.
            Off();
            Unseen("a stone into it", 3f, null, t => YardSnow.KeyForTest = t > .1f, () => Hands.Stone, () => YardSnow.KeyForTest = false);
            Unseen("the view turned to its head", 1f, null, t => TurnTo(Top(), 6f));
            Add("its_head_comes_off", 2.8f, .95f, null, t =>
            {
                if (Man().count > 2) TurnTo(Top(), 3f);
                Order(Vector3.zero, t > .2f && t < .6f);
                SeeRound(Man().at, -62f, 3.5f, 1f, 46f, .8f);
            });
            Unseen("behind its head", .9f, () =>
            {
                BigNet head = Lying(), man = Man();
                Vector3 way = Flat(man.at - head.at).normalized;
                float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                stood = head.at;
                Put(new Vector3(head.at.x, 0f, head.at.z) - way * (head.r0 + .5f), yaw);
                Look(yaw, 14f);
            });
            Add("its_head_put_back", 3.4f, 2.2f, null, t =>
            {
                var man = Man();
                YardSnow.KeyForTest = t > .2f && man.count < 3;
                Order(Hands.Phase == SnowPhase.Rolling ? Flat(man.at - Pawn.Hips.position).normalized : Vector3.zero);
                SeeRound(Vector3.Lerp(stood, man.at, Mathf.Clamp01(.4f + t * .3f)), -75f, 3.5f, 1f, 46f, .7f);
            }, null, () => YardSnow.KeyForTest = false);
            // Right through it.
            Unseen("to run at it", 1f, () => { stood = Man().at; Put(new Vector3(stood.x + 3.7f, 0f, stood.z), 270f); Look(270f, 14f); });
            Add("dived_through", 2.6f, 1.12f, null, t =>
            {
                bool there = Man().id != 0;
                Order(there && t > .15f ? west : Vector3.zero, false, there && !Pawn.Diving && Flat(stood - Pawn.Hips.position).magnitude < 2f, true);
                See(stood + new Vector3(1.3f, 1f, -3.8f), stood + new Vector3(.4f, .6f, 0f), 50f);
            });

            // One sent off at the bots.
            Unseen("the bots in its way", 1.4f, () =>
            {
                Yard.Snow.ClearBigs();
                Pin(0, new Vector3(4.6f, 0f, 7.6f), 90f);
                Pin(1, new Vector3(3.75f, 0f, 7.8f), 90f);
                Pin(2, new Vector3(2.9f, 0f, 7.4f), 90f);
                Put(start, 270f);
                Look(270f, 14f);
            });
            Unseen("one rolled up", 9f, null, t => { YardSnow.KeyForTest = true; if (Hands.Phase == SnowPhase.Rolling) Order(west); }, () => Rolled().id != 0 && start.x - Rolled().at.x > 1.4f);
            Add("sent_off_at_the_bots", 2.7f, 1.15f, null, t =>
            {
                bool rolls = Hands.Phase == SnowPhase.Rolling;
                YardSnow.KeyForTest = t < .35f;
                Order(rolls ? west : Vector3.zero, false, rolls && t > .33f);
                // From the side, along with it.
                float x = Mathf.Lerp(6.6f, 3.8f, Mathf.SmoothStep(0f, 1f, (t - .3f) / 1.1f));
                See(new Vector3(x + .3f, 1.1f, 3.9f), new Vector3(x, .4f, 7.6f), 50f);
            });

            // Three against one who stands there: a snowman itself, until it has shaken that off.
            Unseen("three against one", 14f, () =>
            {
                Yard.Snow.ClearBigs();
                Put(new Vector3(8.8f, 0f, 7.2f), 270f);
                Look(270f, 14f);
                Pin(0, new Vector3(4.6f, 0f, 9f), 90f, 0f);
                Pin(1, new Vector3(3.6f, 0f, 7.2f), 90f, 0f);
                Pin(2, new Vector3(4.6f, 0f, 5.4f), 90f, 0f);
                buriedAt = freeAt = -1f;
            }, t => { for (int i = 0; i < 3; i++) Yard.Bots.HitBySnow(Bot(i), Pawn); }, () => Yard.Snow.InFlight > 0);
            Add("a_snowman_itself", 16f, 3.6f, null, t =>
            {
                if (Pawn.Snow.Buried && buriedAt < 0f) buriedAt = t;
                if (buriedAt < 0f) for (int i = 0; i < 3; i++) Yard.Bots.HitBySnow(Bot(i), Pawn);
                else if (!Pawn.Snow.Buried && freeAt < 0f) freeAt = t;
                // It lets itself be looked at for a while, then every button there is.
                bool out_ = buriedAt >= 0f && freeAt < 0f && t > buriedAt + 1.5f;
                Order(Vector3.zero, jump: out_ && Mathf.Repeat(t, .2f) < .5f / Fps);
                Vector3 at = Pawn.Hips.position;
                See(at + new Vector3(-1.85f, .55f, -1.45f), at + Vector3.up * .2f, 44f);
            }, () => freeAt >= 0f && Time.time - cutAt > freeAt + 1f);

            // A hat after every piece.
            Unseen("one after every piece", 1.4f, () =>
            {
                Yard.Snow.ClearBigs();
                Out();
                Put(new Vector3(7.2f, 0f, 2.2f), 0f);
                var kinds = new[] { PieceKind.Pawn, PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen, PieceKind.King };
                for (int i = 0; i < kinds.Length; i++) Yard.Snow.MakeForTest(new Vector3(4.2f + 1.2f * i, 0f, 8.2f), 180f, kinds[i], i % 2 == 1, .34f, .275f, .22f);
            });
            Add("one_after_every_piece", 4.6f, 2.3f, null, t =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t / 4.6f), x = Mathf.Lerp(4.9f, 9.5f, s);
                See(new Vector3(x, 1.15f, 4.7f), new Vector3(x, .85f, 8.2f), 42f);
            }, null, () => Yard.Snow.ClearBigs());

            // A bot makes one all by itself (five times as fast), and is pleased with it.
            int built = 0;
            float high = 0f;
            Vector3 middle = Vector3.zero, aside = Vector3.zero;
            Unseen("a bot set to it", .1f, () =>
            {
                Pin(0, new Vector3(8.2f, 0f, 5.4f), 300f, 0f);
                Put(new Vector3(14f, 0f, .6f), 300f);
                built = Yard.Bots.Built;
                middle = Bot(0).Hips.position;
                Yard.Bots.BuildForTest(0, 3);
            });
            Add("a_bot_makes_one_by_itself", 50f, 9f, null, t =>
            {
                middle = Vector3.Lerp(middle, Bot(0).Hips.position, 1f - Mathf.Exp(-1.6f / Fps));
                See(middle + new Vector3(.9f, 2f, -4.4f), middle, 46f);
            }, () => Yard.Bots.Built > built, null, 5);
            Add("and_is_pleased_with_it", 2.6f, 1f, () =>
            {
                // From the south of the two, so far off that all of it is in the picture, hat and all.
                Vector3 to = Flat(Bot(0).Hips.position - Man().at).normalized;
                high = Top().y + Man().r2 + .3f;
                aside = (to * .35f + Vector3.Cross(Vector3.up, to) * (to.x > 0f ? 1f : -1f)).normalized * (high * 1.7f);
                middle = Flat(Man().at) + to * .55f;
            }, t => See(middle + aside + Vector3.up * (high * .5f), middle + Vector3.up * (high * .47f), 46f));

            // One rolled along the big keyboard.
            Vector3 low = Vector3.zero, along = Vector3.zero;
            Unseen("behind one on the keyboard", 1f, () =>
            {
                Yard.Snow.ClearBigs();
                Out();
                low = Yard.Piano.KeyCentre(2);
                along = (Yard.Piano.KeyCentre(24) - low).normalized;
                float yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
                Yard.Snow.MakeForTest(low, 0f, PieceKind.Pawn, false, .38f);
                Put(Flat(low) - along * .95f, yaw);
                Look(yaw, 16f);
            });
            Add("along_the_big_keys", 4.4f, 2.2f, null, t =>
            {
                YardSnow.KeyForTest = t > .1f;
                Order(Hands.Phase == SnowPhase.Rolling ? along : Vector3.zero);
                Vector3 at = Pawn.Hips.position + along * .4f;
                See(at + new Vector3(-3.1f, 1.35f, 0f) - along * .9f, at + new Vector3(.3f, -.15f, 0f), 50f);
            }, null, () => { YardSnow.KeyForTest = false; });

            // And an eagle, that did not see it coming.
            bool flown = false;
            Vector3 breast = Vector3.zero, front = Vector3.zero;
            Unseen("an eagle on its perch", .4f, () =>
            {
                Yard.Snow.ClearBigs();
                var e = Yard.Eagles[0];
                breast = e.Body.bounds.center;
                front = Quaternion.Euler(0f, e.Perch.yaw, 0f) * Vector3.forward;
                flown = false;
            });
            Add("an_eagle_startled", 3f, 1.05f, null, t =>
            {
                if (!flown && t > .5f) { flown = true; Yard.Snow.ThrowForTest(Pawn, breast + front * 5f + Vector3.up * .2f, breast + Vector3.up * .15f); }
                See(breast + front * 2.9f + Vector3.Cross(Vector3.up, front) * 1.3f + Vector3.up * .75f, breast + Vector3.up * .4f, 44f);
            });
        }

        // ------------------------------------------------------------------ the snow as a playground

        static void PlanSnowplay()
        {
            Vector3 west = Vector3.left;
            const float lane = 7.4f;
            float freeAt = -1f;
            void Out() { for (int i = 0; i < 3; i++) Pin(i, new Vector3(11f + 2f * i, 0f, 2f), 200f); }
            void Start(Vector3 at, float yaw) { Put(at, yaw); Look(yaw, 15f); }
            // One so large lies there, and the pawn behind it with its hands up.
            void Large(float x, float r) { Yard.Snow.MakeForTest(new Vector3(x, 0f, lane), 0f, PieceKind.Pawn, false, r); Start(new Vector3(x + Mathf.Sqrt(Mathf.Max(0f, r * r - (.82f - r) * (.82f - r))) + .36f, 0f, lane), 270f); }
            // A press of the jump key every so often.
            bool Beat(float t, float every) => Mathf.Repeat(t, every) < .5f / Fps;
            // How far it is off the ground (m), so that a leap stays in the picture.
            float Up() => Mathf.Max(0f, Pawn.Hips.position.y - .32f);

            Unseen("everybody out of it", .8f, () =>
            {
                OpenFilm(Snowplay);
                YardSnow.KeyForTest = false;
                Yard.Snow.ClearBigs();
                Yard.Local.Piece = PieceKind.Pawn;
                Out();
                Start(new Vector3(14f, 0f, 1f), 270f);
            });
            Unseen("into fresh snow", 1f, () => { Yard.Snow.FreshSnow(); Start(new Vector3(11.2f, 0f, 6.6f), 270f); });

            // Walked and run in.
            Add("walking_in_it", 3f, 1.8f, null, t =>
            {
                Order(west * .5f);
                Vector3 at = Flat(Pawn.Hips.position);
                See(at + new Vector3(-1.3f, .72f, -2f), at + new Vector3(.14f, .4f, 0f), 35f);
            });
            Add("running_in_it", 2.2f, 1.3f, null, t =>
            {
                Order(west, sprint: true);
                Vector3 at = Pawn.Hips.position;
                See(at + new Vector3(1.75f, .42f, -.85f), at + new Vector3(-.4f, -.1f, 0f), 44f);
            });
            Unseen("another lane", 1f, () => Start(new Vector3(10.4f, 0f, 8.9f), 270f));
            Add("as_the_player_sees_it", 2.4f, 1.7f, null, t => { Order(west); SeeAsPlayer(); });
            Add("a_leap_and_a_landing", 1.7f, .95f, null, t =>
            {
                Order(west, jump: t > .3f && t < .3f + 1.2f / Fps);
                Vector3 at = Flat(Pawn.Hips.position);
                See(at + new Vector3(-.5f, .7f + .4f * Up(), -2.5f), at + new Vector3(-.05f, .36f + .75f * Up(), 0f), 42f);
            });
            Add("stopped_short", 1.9f, 1.15f, () => Yard.Snow.BlowNow(), t =>
            {
                Order(t < 1f ? west : Vector3.zero, sprint: t < 1f);
                Vector3 at = Flat(Pawn.Hips.position);
                See(at + new Vector3(-1.75f, .7f, -1.35f), at + new Vector3(-.1f, .3f, 0f), 43f);
            });
            Add("the_way_it_came", 2.9f, 2.2f, null, t =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t / 2.8f);
                Vector3 at = Flat(Pawn.Hips.position);
                See(at + new Vector3(-1.2f + .5f * s, .8f + 2.2f * s, -1.5f - .5f * s), at + new Vector3(.7f + 1.1f * s, .1f, .1f * s), 46f);
            });
            Unseen("by the edge", 1f, () => Start(new Vector3(7.2f, 0f, 5.6f), 180f));
            Add("out_of_the_snow", 2.7f, 2.2f, null, t =>
            {
                Order(Vector3.back);
                Vector3 at = Flat(Pawn.Hips.position);
                See(at + new Vector3(1.25f, .85f, -1.5f), at + new Vector3(-.1f, .1f, .9f), 46f);
            });
            Add("its_breath", 2.6f, 1.3f, null, t =>
            {
                Vector3 at = Head(Pawn);   // (from below: the sky is the darkest thing there is behind it)
                See(at + new Vector3(1.05f, -.36f, -.55f), at + new Vector3(0f, -.01f, -.17f), 37f);
            });

            // Snowed on: half a minute of standing still, twelve times as fast; and off with it.
            Unseen("to stand still", 1f, () => { Start(new Vector3(6.6f, 0f, 7f), 270f); Pin(0, new Vector3(5.7f, 0f, 7.7f), 200f); });
            Add("snowed_on", 37f, 34f, null, t => { Vector3 at = Flat(Pawn.Hips.position); See(at + new Vector3(-1.55f, 1.15f, -1.9f), at + new Vector3(-.3f, .62f, .2f), 42f); }, null, null, 12);
            Add("and_off_with_it", 1.5f, .42f, null, t =>
            {
                Order(Vector3.zero, jump: t > .15f && t < .15f + 1.2f / Fps);
                Vector3 at = Flat(Pawn.Hips.position);
                See(at + new Vector3(-1.55f, 1.05f + .4f * Up(), -1.9f), at + new Vector3(-.2f, .68f + .75f * Up(), .1f), 43f);
            }, null, () => Out());

            // One that grows and grows, four times as fast; and what comes of sizes.
            Vector3 middle = Vector3.zero;
            int turn = 0;
            Unseen("to one end of it", 1f, () => { Yard.Snow.FreshSnow(); Start(new Vector3(11.6f, 0f, lane), 270f); middle = new Vector3(11f, 0f, lane); turn = 0; });
            Add("it_grows_and_grows", 27f, 21f, null, t =>
            {
                YardSnow.KeyForTest = true;
                Vector3 at = Pawn.Hips.position;
                if (turn == 0 && at.x < -10.4f) turn = 1;
                if (turn == 1 && Pawn.Facing.x > .9f) turn = 2;
                Order(Hands.Phase != SnowPhase.Rolling ? Vector3.zero : turn == 0 ? west : turn == 1 ? Vector3.Cross(Vector3.up, Pawn.Facing) * -1f : Vector3.right);
                middle = Vector3.Lerp(middle, Flat(at + Pawn.Facing * .7f), 1f - Mathf.Exp(-3f / Fps));
                See(middle + new Vector3(0f, 1.25f, -4.3f), middle + Vector3.up * .55f, 46f);
            }, null, () => YardSnow.KeyForTest = false, 4);
            Unseen("a great one before a snowman", 1.2f, () =>
            {
                Yard.Snow.ClearBigs();
                Yard.Snow.MakeForTest(new Vector3(4.4f, 0f, lane), 90f, PieceKind.Pawn, false, .42f, .32f);
                Large(6.9f, .92f);
            });
            Add("up_on_a_great_one", 4f, 3.4f, null, t =>
            {
                YardSnow.KeyForTest = Man().r0 < .8f;
                Order(Hands.Phase == SnowPhase.Rolling ? west : Vector3.zero);
                float s = Mathf.SmoothStep(0f, 1f, t / 3f);
                See(new Vector3(5.6f - .6f * s, 1.2f + .5f * s, 2.5f - .4f * s), new Vector3(5.2f - .3f * s, .9f + .4f * s, lane), 46f);
            }, null, () => YardSnow.KeyForTest = false);
            Unseen("some of all sizes", 1.2f, () =>
            {
                Yard.Snow.ClearBigs();
                Yard.Snow.MakeForTest(new Vector3(1.6f, 0f, 8.4f), 180f, PieceKind.Pawn, false, .28f, .25f, .24f);
                Yard.Snow.MakeForTest(new Vector3(3.1f, 0f, 8.4f), 180f, PieceKind.Knight, true, .48f, .4f, .3f);
                Yard.Snow.MakeForTest(new Vector3(5.1f, 0f, 8.4f), 180f, PieceKind.Queen, false, .5f, .75f, .36f);
                Yard.Snow.MakeForTest(new Vector3(7.7f, 0f, 8.4f), 180f, PieceKind.King, false, 1.05f, .7f, .45f);
                Start(new Vector3(6.1f, 0f, 6.5f), 50f);
            });
            Add("as_large_as_they_were_rolled", 3.6f, 2.6f, null, t =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t / 3.6f);
                See(new Vector3(2.4f + 3f * s, 1f + .5f * s, 2.4f - 1.1f * s), new Vector3(2.6f + 3.2f * s, .85f + .75f * s, 8.4f), 46f);
            });

            // It takes them in.
            Unseen("three in its way", 1.4f, () =>
            {
                Yard.Snow.ClearBigs();
                Large(9.6f, .9f);
                Pin(0, new Vector3(6.7f, 0f, lane + .1f), 90f);
                Pin(1, new Vector3(5.7f, 0f, lane - .35f), 90f);
                Pin(2, new Vector3(4.8f, 0f, lane + .3f), 90f);
            });
            Add("it_takes_them_in_as_the_player_sees_it", 5.4f, 3.6f, null, t => { YardSnow.KeyForTest = true; Order(Hands.Phase == SnowPhase.Rolling ? west : Vector3.zero); SeeAsPlayer(); });
            Add("round_with_it", 3.8f, 1.4f, null, t =>
            {
                Order(west);
                Vector3 at = Rolled().id != 0 ? Rolled().at : Pawn.Hips.position + west;
                See(at + new Vector3(-1.1f + .35f * t, .55f, -3.4f), at + new Vector3(.25f, -.05f, 0f), 46f);
            }, null, () => YardSnow.KeyForTest = false);

            // Sent off at them.
            Unseen("they stand again", 1.4f, () =>
            {
                Yard.Snow.ClearBigs();
                Large(9.2f, 1f);
                Pin(0, new Vector3(5.3f, 0f, lane + .15f), 90f);
                Pin(1, new Vector3(4.2f, 0f, lane - .3f), 90f);
                Pin(2, new Vector3(3.1f, 0f, lane + .3f), 90f);
            });
            Vector3 along = Vector3.zero;
            Add("sent_off_at_them", 3.4f, 1.7f, () => along = new Vector3(8.6f, 0f, lane), t =>
            {
                bool rolls = Hands.Phase == SnowPhase.Rolling;
                YardSnow.KeyForTest = t < .6f;
                Order(rolls ? west : Vector3.zero, false, rolls && t > .55f);
                if (Lying().id != 0) along = Vector3.Lerp(along, Flat(Lying().at), 1f - Mathf.Exp(-6f / Fps));
                See(along + new Vector3(.9f, 1.3f, -4.4f), along + new Vector3(-.5f, .7f, 0f), 50f);
            }, null, () => YardSnow.KeyForTest = false);

            // In one oneself.
            Unseen("in the way of one", 1.4f, () => { Yard.Snow.ClearBigs(); Out(); Start(new Vector3(5.2f, 0f, lane), 90f); });
            Add("in_it_oneself", 8.5f, 2.4f, () =>
            {
                var body = Yard.Snow.MakeForTest(new Vector3(9.8f, 0f, lane), 0f, PieceKind.Pawn, false, 1.1f);
                body.linearVelocity = west * 4f;
                body.angularVelocity = Vector3.Cross(Vector3.up, west) * (4f / 1.1f);
                freeAt = -1f;
            }, t =>
            {
                bool rolled = Pawn.Snow.Rolled;
                if (!rolled && freeAt < 0f && t > 1.6f) freeAt = t;
                Order(Vector3.zero, jump: rolled && t > 3.3f && Beat(t, .1f));
                SeeAsPlayer();
            }, () => freeAt >= 0f && Time.time - cutAt > freeAt + 1.2f);

            // Head first into one.
            Unseen("a run up at one", 1.4f, () => { Yard.Snow.ClearBigs(); Yard.Snow.MakeForTest(new Vector3(3.6f, 0f, lane), 0f, PieceKind.Pawn, false, 1f); Start(new Vector3(7.9f, 0f, lane), 270f); });
            Add("head_first", 3.2f, 1.9f, null, t =>
            {
                bool there = !Pawn.Snow.Rolled && Lying().id != 0;
                Order(there ? west : Vector3.zero, false, there && !Pawn.Diving && Flat(Lying().at - Pawn.Hips.position).magnitude < 2.5f, there);
                float s = Mathf.SmoothStep(0f, 1f, (t - .9f) / .9f);
                See(new Vector3(5.7f - .3f * s, .9f + .1f * s, 3.9f + .5f * s), new Vector3(5.2f - .8f * s, .55f + .2f * s, lane), 48f);
            });

            // And one twice as high as whoever rolls it.
            Unseen("the largest of them", 3f, () =>
            {
                Yard.Snow.ClearBigs();
                Large(8.6f, 1.9f);
                for (int i = 0; i < 3; i++) Pin(i, new Vector3(6f, 0f, lane - 1.15f + 1.15f * i), 90f);
            }, t => { YardSnow.KeyForTest = t > .8f; Order(Hands.Phase == SnowPhase.Rolling ? west : Vector3.zero); });
            Add("twice_as_high_as_a_pawn", 4.6f, 2.4f, () => along = Rolled().at, t =>
            {
                Order(west);
                if (Rolled().id != 0) along = Vector3.Lerp(along, Rolled().at, 1f - Mathf.Exp(-5f / Fps));
                float round = Mathf.Lerp(-84f, -52f, Mathf.SmoothStep(0f, 1f, t / 4.6f)) * Mathf.Deg2Rad;
                See(Flat(along) + new Vector3(Mathf.Cos(round) * 6.6f, 1.1f, Mathf.Sin(round) * 6.6f), Flat(along) + new Vector3(.4f, 1.65f, 0f), 48f);
            }, null, () => { YardSnow.KeyForTest = false; Yard.Snow.ClearBigs(); });
        }

        // To and fro in front of the nearest bot, a ball packed, aimed and thrown whenever the hands are free.
        static void Fight(float t)
        {
            RagdollPawn foe = null;
            float nearest = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                float far = Flat(Bot(i).Hips.position - Pawn.Hips.position).magnitude + (Bot(i).State == PawnState.Active ? 0f : 6f);
                if (far < nearest) { nearest = far; foe = Bot(i); }
            }
            TurnTo(Middle(foe), 4f);
            YardSnow.KeyForTest = Hands.Phase == SnowPhase.Empty;
            Vector3 to = Flat(foe.Hips.position - Pawn.Hips.position).normalized, side = Vector3.Cross(Vector3.up, to) * (Mathf.Sin(t * 1.5f) >= 0f ? 1f : -1f);
            bool aimed = (Yard.Local.AimPoint - Middle(foe)).magnitude < .45f;
            Order(side, Hands.Phase == SnowPhase.Ball ? Hands.Since > .3f : Hands.Phase == SnowPhase.Aiming && (Hands.Since < .5f || !aimed));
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
                    stillTaken = false;
                    seen = 0;
                    if (now.shown) { cutNumber++; Log(F(frames / (double)Fps) + " s  " + now.name); }
                    now.begin?.Invoke();
                }
                seenByPlayer = false;
                now.each?.Invoke(Time.time - cutAt);
                if (now.shown && seen++ % now.every == 0) Shoot();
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
            if (seenByPlayer && Pawn != null && Pawn.Snow != null && (Hands.HasBall || Hands.Phase == SnowPhase.Rolling)) DrawDot(Yard.Snow.Aims ? 9f : 5.5f);
            picture.Apply();
            RenderTexture.active = before;
            encoder.AddFrame(picture);
            frames++;
            if (stillTaken || Time.time - cutAt < now.still) return;
            stillTaken = true;
            File.WriteAllBytes(Path.Combine(Folder, cutNumber.ToString("00", CultureInfo.InvariantCulture) + "_" + now.name + ".jpg"), picture.EncodeToJPG(92));
        }

        // The aiming dot, which the game draws on the screen and not in the world (YardSnow.Look.cs).
        static void DrawDot(float size)
        {
            float half = size * .5f;
            for (int y = -8; y <= 8; y++)
                for (int x = -8; x <= 8; x++)
                {
                    float off = Mathf.Sqrt(x * x + y * y), all = Mathf.Clamp01(half - off + .5f), white = Mathf.Clamp01(half * .72f - off + .5f);
                    if (all <= 0f) continue;
                    int u = Width / 2 + x, v = Height / 2 + y;
                    picture.SetPixel(u, v, Color.Lerp(picture.GetPixel(u, v), Color.Lerp(Color.black, Color.white, white), Mathf.Max(all * .8f, white)));
                }
        }

        static void Finish(int code)
        {
            stopping = true;
            EditorApplication.update -= Tick;
            CloseFilm();
            Time.captureDeltaTime = 0f;
            YardSnow.KeyForTest = false;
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
