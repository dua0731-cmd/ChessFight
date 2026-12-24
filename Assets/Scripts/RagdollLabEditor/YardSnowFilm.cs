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
    /// R1159: a film of the practice yard's row of pieces and of its snowball fight as the game draws them, for a look without
    /// anybody playing: along the row, the pawn turning into every piece and then black, the snow, a ball packed close up, a
    /// throw as its player sees it, a bot throwing back, the same from the side, a stone hidden and what it does, another
    /// piece's throw, and a fight with all three bots. No key is pressed: the pawn is placed, the snow key is
    /// YardSnow.KeyForTest, a click and a step the pawn's own command, as PracticeYardValidation does.
    ///   Unity -batchmode -projectPath &lt;project&gt; -executeMethod ChessFight.RagdollLab.Editor.YardSnowFilm.RunBatch -logFile &lt;file&gt;
    /// Results: Logs/YardSnowFilm/snow.mp4 (H.264, Unity's own encoder, 30 a second of the scene's time), a picture out of
    /// every part (NN_name.jpg) and film.txt (when each part begins). It needs a graphics device. It draws the world only: the
    /// screen's texts and the aiming dot are not in it. It shows how things look; it checks nothing.
    /// </summary>
    [InitializeOnLoad]
    public static class YardSnowFilm
    {
        const string ActiveKey = "ChessFight.R1159.Film.Play", ExitKey = "ChessFight.R1159.Film.Exit", CodeKey = "ChessFight.R1159.Film.Code";
        const string Folder = "Logs/YardSnowFilm", Report = "film.txt", Film = "snow.mp4";
        const int Fps = 30, Width = 1280, Height = 720;
        const float RealLimit = 900f;            // s of real time at most

        sealed class Cut
        {
            public string name;
            public float seconds, still;         // s of the scene's time at most; when its picture is taken
            public bool shown = true;            // (false: something is waited for, nothing filmed)
            public Action begin, end;
            public Action<float> each;           // every frame: s since it began; places the camera
            public Func<bool> over;              // it may end before its seconds
        }

        static readonly Queue<Cut> cuts = new Queue<Cut>();
        static Cut now;
        static float cutAt;
        static int lastFrame, frames, cutNumber;
        static bool stillTaken, stopping;
        static double beganAt;
        static Camera view;
        static RenderTexture target;
        static Texture2D picture;
        static MediaEncoder encoder;

        static YardSnowFilm()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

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
            File.WriteAllText(Path.Combine(Folder, Report), "R1159: the practice yard's pieces and snow, filmed (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")\n");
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
            encoder = new MediaEncoder(Path.Combine(Folder, Film), new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps), width = Width, height = Height, includeAlpha = false, bitRateMode = VideoBitrateMode.High,
            });
            Plan();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        // ------------------------------------------------------------------ what is filmed

        static PracticeYardCourse Yard => PracticeYardCourse.Current;
        static RagdollPawn Pawn => Yard != null ? Yard.Pawn : null;
        static SnowHands Hands => Pawn.Snow.Hands;
        static RagdollPawn Bot(int i) => Yard.Bots[i];
        static Vector3 Middle(RagdollPawn pawn) => pawn.Hips.position + Vector3.up * .25f;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static void Put(Vector3 at, float yaw) => Yard.Spawner.MoveTo(at + Vector3.up * .05f, Quaternion.Euler(0f, yaw, 0f));

        static void Pin(int bot, Vector3 at, float yaw, float seconds = 300f) => Yard.Bots.PinForTest(bot, at + Vector3.up * .1f, yaw, seconds);

        static void Order(Vector3 move, bool click = false) =>
            Yard.Spawner.Driver.SetCommand(new CharacterCommand { Move = move, Shove = click, Aim = move.sqrMagnitude > .01f ? move.normalized : Pawn.Facing });

        static void Look(float yaw, float pitch)
        {
            var orbit = Yard.Orbit;
            if (orbit == null) return;
            orbit.FlyAt(orbit.transform.position, yaw, pitch);
            orbit.StopFly();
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
        }

        static void Add(string name, float seconds, float still, Action begin, Action<float> each, Func<bool> over = null, Action end = null) =>
            cuts.Enqueue(new Cut { name = name, seconds = seconds, still = still, begin = begin, each = each, over = over, end = end });

        // Something nobody sees: put in place, turned round, waited for.
        static void Unseen(string name, float seconds, Action begin, Action<float> each = null, Func<bool> over = null, Action end = null) =>
            cuts.Enqueue(new Cut { name = name, seconds = seconds, begin = begin, each = each, over = over, end = end, shown = false });

        static void PackUnseen() => Unseen("a ball packed", 3f, () => YardSnow.KeyForTest = true, null, () => Hands.Phase == SnowPhase.Ball, () => YardSnow.KeyForTest = false);

        static void Plan()
        {
            Vector3 stand = new Vector3(8.6f, 0f, 7.6f), foe = new Vector3(3.4f, 0f, 7.4f), near = new Vector3(4.4f, 0f, 7.5f);
            bool clicked = false;

            Unseen("settle", 20f, null, null, () => Time.time > 3f && Pawn != null && Pawn.Hips != null && Pawn.Snow != null && Yard.Pieces != null && Yard.Bots.Count > 2);
            Unseen("ready", 1.2f, () =>
            {
                var main = Camera.main;
                if (main != null) { view.clearFlags = main.clearFlags; view.backgroundColor = main.backgroundColor; view.cullingMask = main.cullingMask; }
                Pin(0, new Vector3(4f, 0f, 6f), 200f);
                Pin(1, new Vector3(8f, 0f, 8f), 200f);
                Pin(2, new Vector3(1f, 0f, 9f), 160f);
                Put(new Vector3(-12.9f, 0f, -.75f), 180f);
            });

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
                YardSnow.KeyForTest = t > .25f && Hands.Phase != SnowPhase.Ball;
                Vector3 at = Pawn.Hips.position;
                See(at + new Vector3(-1.45f, .5f, -1.55f), at + Vector3.up * .16f, 40f);
            }, null, () => YardSnow.KeyForTest = false);

            // Thrown, as its player sees it, and what comes back.
            Unseen("the view turned to the bot", 1.2f, null, t => TurnTo(Middle(Bot(0)), 6f));
            Add("throw_seen_by_the_player", 2f, .98f, () => clicked = false, t =>
            {
                if (!clicked) TurnTo(Middle(Bot(0)), 3f);
                if (!clicked && t > .6f) { clicked = true; Order(Vector3.zero, true); }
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
            Add("throw_from_the_side", 1.9f, .53f, () => clicked = false, t =>
            {
                TurnTo(Middle(Bot(0)), 3f);
                if (!clicked && t > .3f) { clicked = true; Order(Vector3.zero, true); }
                See(new Vector3(6.5f, 1f, 3.7f), new Vector3(6.5f, .5f, 7.5f), 50f);
            });

            // The stone.
            PackUnseen();
            Add("hiding_a_stone", 1.7f, .75f, null, t =>
            {
                YardSnow.KeyForTest = t > .25f && !Hands.Stone;
                Vector3 at = Pawn.Hips.position;
                See(at + new Vector3(-1.45f, .5f, -1.55f), at + Vector3.up * .16f, 40f);
            }, null, () => YardSnow.KeyForTest = false);
            Unseen("the view turned to the bot", 1f, () => Pin(0, near, 90f), t => TurnTo(Middle(Bot(0)), 6f));
            Add("the_stone", 2.6f, 1f, () => clicked = false, t =>
            {
                TurnTo(Middle(Bot(0)), 3f);
                if (!clicked && t > .3f) { clicked = true; Order(Vector3.zero, true); }
                See(new Vector3(5.9f - .2f * t, 1f, 4.1f), new Vector3(5.9f - .35f * t, .4f, 7.5f), 48f);
            });

            // Another piece's throw.
            Unseen("a queen", 1.2f, () => { Yard.Local.Piece = PieceKind.Queen; Pin(0, near, 90f); Put(stand, 270f); Look(270f, 14f); });
            PackUnseen();
            Unseen("the view turned to the bot", 1f, null, t => TurnTo(Middle(Bot(0)), 6f));
            Add("a_queen_throws", 1.9f, .4f, () => clicked = false, t =>
            {
                TurnTo(Middle(Bot(0)), 3f);
                if (!clicked && t > .3f) { clicked = true; Order(Vector3.zero, true); }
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
            Add("a_fight", 9f, 2.5f, () => clicked = false, t => { Fight(t); SeeAsPlayer(); }, null, () => YardSnow.KeyForTest = false);
        }

        // To and fro in front of the nearest bot, a ball packed and thrown whenever the hands are free.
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
            YardSnow.KeyForTest = Hands.Phase == SnowPhase.Empty || Hands.Phase == SnowPhase.Packing;
            Vector3 to = Flat(foe.Hips.position - Pawn.Hips.position).normalized, side = Vector3.Cross(Vector3.up, to) * (Mathf.Sin(t * 1.5f) >= 0f ? 1f : -1f);
            bool aimed = (Yard.Local.AimPoint - Middle(foe)).magnitude < .45f;
            Order(side, Hands.Phase == SnowPhase.Ball && Hands.Since > .45f && aimed);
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
                    if (now.shown) { cutNumber++; Log(F(frames / (double)Fps) + " s  " + now.name); }
                    now.begin?.Invoke();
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
            File.WriteAllBytes(Path.Combine(Folder, cutNumber.ToString("00", CultureInfo.InvariantCulture) + "_" + now.name + ".jpg"), picture.EncodeToJPG(92));
        }

        static void Finish(int code)
        {
            stopping = true;
            EditorApplication.update -= Tick;
            encoder?.Dispose();
            encoder = null;
            Time.captureDeltaTime = 0f;
            YardSnow.KeyForTest = false;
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
