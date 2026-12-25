using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    /// <summary>R1148 (2026-12-23, the user: "완료 되면 순서대로 동영상 찍어서 보여줘 매칭은 10명이상이 있어야 하는데 지금 나밖에 없어서
    /// 확인을 못해"): films of everything from the match found to the start, for one person who cannot fill a match. Four parts,
    /// each a Play session of its own, 30 pictures a second, however slow the drawing is:
    ///   pawn_screens    Pawn Rush's entrance screen from the found moment to the end of the course's reveal
    ///   pawn_match      PawnRush_Round itself: 3, 2, 1 and 출발! at the start line, ten pawns standing there
    ///   sword_screens   Sword Fight's: found, the piece pick (played out by itself), our team, the clash
    ///   sword_match     SwordFight itself: the flight round the hall, 3, 2, 1 and 시작!, eight fighters
    /// Batch on the test copy (Tools/Run-EntranceFilm.ps1): the match's OnGUI score board is not in the pictures (batch mode
    /// draws none). Results: Logs/EntranceFilm/&lt;part&gt;.mp4, every fifteenth picture beside it, film.txt.</summary>
    [InitializeOnLoad]
    public static class EntranceFilm
    {
        const string ActiveKey = "ChessFight.R1148.EntranceFilm.Active", PartsKey = "ChessFight.R1148.EntranceFilm.Parts", CodeKey = "ChessFight.R1148.EntranceFilm.Code";
        const string Folder = "Logs/EntranceFilm", PawnScene = "Assets/Scenes/PawnRush_Round.unity", SwordScene = "Assets/Scenes/SwordFight.unity";
        const int Rate = 30, Wide = 1920, Tall = 1080, Beside = 15;
        const double PartLimit = 420, StartLimit = 120;
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static double askedAt, idleAt, beganAt;
        static string part;
        static IEnumerator play;
        static MediaEncoder film;
        static RenderTexture camera, panels;
        static Texture2D picture, over;
        static int pictures;

        static EntranceFilm()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ActiveKey, false) && EditorApplication.isPlayingOrWillChangePlaymode) Prepare();
        }

        public static void RunPlayBatch()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-filmParts");
            SessionState.SetString(PartsKey, at >= 0 && at + 1 < args.Length ? args[at + 1] : "pawn_screens,pawn_match,sword_screens,sword_match");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(CodeKey, 0);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/film.txt", "");
            NextPart();
        }

        static void NextPart()
        {
            string next = SessionState.GetString(PartsKey, "").Split(',')[0];
            if (next == "")
            {
                SessionState.SetBool(ActiveKey, false);
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(CodeKey, 1));
                return;
            }
            if (next == "pawn_match") EditorSceneManager.OpenScene(PawnScene, OpenSceneMode.Single);
            else if (next == "sword_match") EditorSceneManager.OpenScene(SwordScene, OpenSceneMode.Single);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            askedAt = idleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= PlayWhenIdle;
            EditorApplication.update += PlayWhenIdle;
        }

        static void PlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - askedAt > StartLimit)
            {
                EditorApplication.update -= PlayWhenIdle;
                Note("FAIL: the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { idleAt = now; return; }
            if (now - idleAt < 1f) return;
            EditorApplication.update -= PlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        // Before the scene's own Awakes: every panel made from here on is drawn into ours.
        static void Prepare()
        {
            ShaderUtil.allowAsyncCompilation = false;
            string next = SessionState.GetString(PartsKey, "").Split(',')[0];
            if (!next.EndsWith("_match", StringComparison.Ordinal)) return;
            camera = Target("Film camera");
            panels = Target("Film panels");
            RuntimePanels.CaptureTarget = panels;
        }

        static RenderTexture Target(string name)
        {
            var made = new RenderTexture(Wide, Tall, 24, RenderTextureFormat.ARGB32) { name = name, hideFlags = HideFlags.HideAndDontSave };
            made.Create();
            return made;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                part = SessionState.GetString(PartsKey, "").Split(',')[0];
                beganAt = EditorApplication.timeSinceStartup;
                Loc.Use("ko");
                play = part == "pawn_screens" ? PawnScreens() : part == "sword_screens" ? SwordScreens() : part == "pawn_match" ? PawnMatch() : SwordMatch();
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                string all = SessionState.GetString(PartsKey, "");
                int comma = all.IndexOf(',');
                SessionState.SetString(PartsKey, comma < 0 ? "" : all.Substring(comma + 1));
                EditorApplication.delayCall += NextPart;
            }
        }

        // One step a drawn frame.
        static int lastFrame = -1;

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (Time.frameCount == lastFrame) return;
            if (Time.captureFramerate > 0 && lastFrame >= 0 && Time.frameCount > lastFrame + 1) Note(part + ": " + (Time.frameCount - lastFrame - 1) + " frames went by unseen");
            lastFrame = Time.frameCount;
            try
            {
                if (EditorApplication.timeSinceStartup - beganAt > PartLimit) throw new TimeoutException("the part ran past " + PartLimit + " s");
                if (play.MoveNext()) return;
                Note(part + ": " + pictures + " pictures, " + (EditorApplication.timeSinceStartup - beganAt).ToString("0") + " s");
            }
            catch (Exception e)
            {
                Note("FAIL " + part + ": " + e);
                SessionState.SetInt(CodeKey, 1);
            }
            EditorApplication.update -= Tick;
            Time.captureFramerate = 0;
            film?.Dispose();
            film = null;
            EditorApplication.isPlaying = false;
        }

        static void Note(string line)
        {
            Debug.Log("[EntranceFilm] " + line);
            File.AppendAllText(Folder + "/film.txt", line + "\n");
        }

        static void Add(Texture2D frame)
        {
            film ??= new MediaEncoder(Folder + "/" + part + ".mp4", new VideoTrackAttributes
            {
                frameRate = new MediaRational(Rate), width = Wide, height = Tall, includeAlpha = false, bitRateMode = VideoBitrateMode.High
            });
            film.AddFrame(frame);
            if (pictures % Beside == 0) File.WriteAllBytes($"{Folder}/{part}_{pictures:0000}.jpg", frame.EncodeToJPG(90));
            pictures++;
        }

        static void Read(RenderTexture from, ref Texture2D into)
        {
            if (into == null) into = new Texture2D(Wide, Tall, TextureFormat.RGBA32, false);
            var was = RenderTexture.active;
            RenderTexture.active = from;
            into.ReadPixels(new Rect(0f, 0f, Wide, Tall), 0, 0);
            RenderTexture.active = was;
        }

        // ---------------------------------------------------------------- the entrance screens

        static IEnumerator Screens(GameModeInfo mode, int size, float seconds, Action<float> also)
        {
            EntranceScreensCapture.target = Target("Entrance film");
            EntranceScreensCapture.Open(mode, size);
            EntranceScreensCapture.Fill(size, size, false);
            EntranceScreensCapture.state.SwordPick = GameModes.Sword(mode.Key);
            also(0f);
            EntranceScreensCapture.At(0f);
            for (int i = 0; i < 90; i++) yield return null;
            int count = Mathf.RoundToInt(seconds * Rate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                EntranceScreensCapture.At(t);
                EntranceScreensCapture.state.Percent = Mathf.Clamp(Mathf.RoundToInt(100f * t / seconds), 4, 100);
                also(t);
                // (drawn on the frame after it is said)
                yield return null;
                yield return null;
                Read(EntranceScreensCapture.target, ref picture);
                Add(picture);
            }
        }

        static IEnumerator PawnScreens() => Screens(GameModes.KingRush, 5, 15.5f, _ => { });

        static IEnumerator SwordScreens()
        {
            int done = 0;
            void Do(int step, float t, float at, Action what) { if (done == step && t >= at) { done++; what(); } }
            void Press(string method, PieceKind piece) => typeof(LoadingScreenView).GetMethod(method, Any).Invoke(EntranceScreensCapture.view, new object[] { piece });
            return Screens(GameModes.SwordFight, 4, 18.2f, t =>
            {
                var s = EntranceScreensCapture.state;
                Do(0, t, 6.6f, () => s.Picks[1] = PieceKind.Rook);
                Do(1, t, 7.2f, () => Press("MarkPiece", PieceKind.King));
                Do(2, t, 8.2f, () => Press("MarkPiece", PieceKind.Queen));
                Do(3, t, 9.1f, () => Press("ConfirmPiece", PieceKind.Queen));
                Do(4, t, 9.25f, () => s.Picks[0] = PieceKind.Queen);
                Do(5, t, 10.2f, () => s.Picks[2] = PieceKind.Bishop);
                Do(6, t, 11f, () =>
                {
                    s.Picks[3] = PieceKind.King;
                    for (int i = 0; i < 4; i++) s.Picks[4 + i] = new[] { PieceKind.Knight, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop }[i];
                    s.SwordAllPicked = true;
                });
            });
        }

        // ---------------------------------------------------------------- the matches

        // The scene's camera with the panels over it (they are drawn premultiplied over nothing).
        static void AddMatch()
        {
            // batch mode draws the panels by itself, but no camera
            var eye = Camera.main;
            if (eye != null) { eye.targetTexture = camera; eye.Render(); }
            Read(camera, ref picture);
            Read(panels, ref over);
            var below = picture.GetPixels32();
            var above = over.GetPixels32();
            for (int i = 0; i < below.Length; i++)
            {
                var a = above[i];
                if (a.a == 0) continue;
                int rest = 255 - a.a;
                below[i] = new Color32((byte)Mathf.Min(255, a.r + below[i].r * rest / 255), (byte)Mathf.Min(255, a.g + below[i].g * rest / 255), (byte)Mathf.Min(255, a.b + below[i].b * rest / 255), 255);
            }
            picture.SetPixels32(below);
            picture.Apply();
            Add(picture);
            ClearPanels();
        }

        // (a panel made for pictures clears its texture to solid black, RuntimePanels: here the match has to show through)
        static void ClearPanels()
        {
            foreach (var panel in Resources.FindObjectsOfTypeAll<UnityEngine.UIElements.PanelSettings>())
                if (panel.targetTexture == panels && panel.clearColor) panel.clearColor = false;
            var was = RenderTexture.active;
            RenderTexture.active = panels;
            GL.Clear(true, true, Color.clear);
            RenderTexture.active = was;
        }

        static IEnumerator Roll(float seconds, Action every = null)
        {
            Time.captureFramerate = Rate;
            yield return null;
            ClearPanels();
            int count = Mathf.RoundToInt(seconds * Rate);
            for (int i = 0; i < count; i++)
            {
                if (Camera.main != null && Camera.main.targetTexture != camera) Camera.main.targetTexture = camera;
                every?.Invoke();
                yield return null;
                AddMatch();
            }
        }

        static IEnumerator PawnMatch()
        {
            while (PawnRushRound.Current == null || !PawnRushRound.Current.HasBuilt) yield return null;
            var spawner = Object.FindFirstObjectByType<PlaytestSpawner>();
            while (spawner != null && spawner.Driver == null) yield return null;
            Camera.main.targetTexture = camera;
            int stood = 0;
            foreach (var at in Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
            {
                if (spawner == null || at.Index >= 5 || (at.transform.position - spawner.StartPosition).sqrMagnitude < .25f) continue;
                var one = Object.Instantiate(spawner.CharacterPrefab, at.transform.position, at.transform.rotation);
                var driver = one.GetComponentInChildren<ICharacterDriver>();
                if (driver is ITeamAssignable member) member.AssignTeam(at.Team);
                driver?.Teleport(at.transform.position, at.transform.rotation);
                stood++;
            }
            Note("pawn_match: " + stood + " more pawns stood at the start");
            double until = EditorApplication.timeSinceStartup + 6;
            while (EditorApplication.timeSinceStartup < until) yield return null;
            // as SteamPawnRushLink.CountIn counts an online match in: the screen opens MatchStart.OpensAhead before the start
            string go = Loc.T("출발!");
            for (int i = 0; i < 20; i++) { MatchCount.Warm(go); yield return null; }
            float opens = (float)MatchStart.OpensAhead(GameModes.KingRush.Key), start = -1f;
            var roll = Roll(opens + 2f, () =>
            {
                if (start < 0f) start = Time.time + opens;
                float left = start - Time.time;
                if (left <= MatchStart.CountSeconds && left > -MatchCount.GoSeconds) MatchCount.Show(left, (float)MatchStart.CountSeconds, go);
            });
            while (roll.MoveNext()) yield return null;
        }

        static IEnumerator SwordMatch()
        {
            // (this assembly does not see the ragdoll side)
            var type = Type.GetType("ChessFight.RagdollLab.SwordFightGame, ChessFight.RagdollLab", true);
            Object game = null;
            while ((game = Object.FindFirstObjectByType(type)) == null) yield return null;
            object match = type.GetProperty("Match").GetValue(game);
            bool held = true;
            var pieces = new[] { PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.King };
            // (id, team, slot): the scene's own four are 1 to 4
            var line = new (ulong id, int team, int slot)[] { (1, 0, 0), (2, 0, 1), (3, 1, 0), (4, 1, 1), (5, 0, 2), (6, 0, 3), (7, 1, 2), (8, 1, 3) };
            Func<Dictionary<ulong, PieceKind>> picks = () =>
            {
                var all = new Dictionary<ulong, PieceKind>();
                foreach (var one in line) all[one.id] = pieces[one.slot];
                return all;
            };
            match.GetType().GetField("PresetPicks").SetValue(match, picks);
            match.GetType().GetField("StartHeld").SetValue(match, (Func<bool>)(() => held));
            for (int i = 0; i < 30; i++) yield return null;
            foreach (var one in line)
                if (one.id > 4) type.GetMethod("Add", new[] { typeof(ulong), typeof(int), typeof(int), typeof(bool), typeof(string) }).Invoke(game, new object[] { one.id, one.team, one.slot, true, "" });
            while (Camera.main == null) yield return null;
            Camera.main.targetTexture = camera;
            double until = EditorApplication.timeSinceStartup + 6;
            while (EditorApplication.timeSinceStartup < until) yield return null;
            held = false;
            var roll = Roll(6.5f + 3f + 1.6f);
            while (roll.MoveNext()) yield return null;
            Stills();
        }

        // The Sword Fight picture of the lobby's found card (Resources/Loading/ModeSwordFight): the board with its pieces.
        static void Stills()
        {
            var cam = Camera.main;
            float fov = cam.fieldOfView;
            var at = cam.transform.position;
            var turn = cam.transform.rotation;
            // the two teams close before each other, seen from the side: ours on the left (they face each other already)
            foreach (var skin in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.InstanceID))
                if (skin.sharedMesh != null && skin.sharedMaterial != null)
                    Note($"sword_match: {skin.transform.root.name}/{skin.name}: mesh {skin.sharedMesh.name}, readable {skin.sharedMesh.isReadable}, {skin.sharedMaterial.shader.name}");
            int ours = 0, theirs = 0;
            foreach (var pawn in Object.FindObjectsByType(Type.GetType("ChessFight.RagdollLab.SwordFightPawn, ChessFight.RagdollLab", true), FindObjectsSortMode.InstanceID))
            {
                var stands = ((Component)pawn).transform;
                bool white = stands.position.z < 0f;
                int i = white ? ours++ : theirs++;
                stands.position = new Vector3(2f - 1.5f * i, stands.position.y, (white ? -1f : 1f) * (1.15f + .3f * i));
            }
            Physics.SyncTransforms();
            GameCharacters.Sweep();
            var spots = new (Vector3 at, Vector3 look, float fov)[]
            {
                (new Vector3(6.4f, 1.3f, 0f), new Vector3(0f, .75f, -.35f), 36f), (new Vector3(6f, 2.1f, -.6f), new Vector3(0f, .5f, -.5f), 38f),
                (new Vector3(5.2f, .8f, .2f), new Vector3(0f, .95f, -.35f), 42f), (new Vector3(5f, 1.5f, -2.6f), new Vector3(.4f, .7f, -.1f), 40f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                cam.transform.SetPositionAndRotation(spots[i].at, Quaternion.LookRotation(spots[i].look - spots[i].at));
                cam.fieldOfView = spots[i].fov;
                cam.targetTexture = camera;
                cam.Render();
                Read(camera, ref picture);
                File.WriteAllBytes($"{Folder}/still_{i}.png", picture.EncodeToPNG());
            }
            cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(at, turn);
        }
    }
}
