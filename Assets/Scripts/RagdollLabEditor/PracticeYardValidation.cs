using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using L = ChessFight.RagdollLab.PracticeYardLayout;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    // R870: the matchmaking practice yard's automatic check (Tools/Run-PracticeYard.ps1 runs it on the project copy).
    //   Edit: builds Assets/Scenes/PracticeYard.unity (RagdollLabBuilder.BuildPracticeYard) and reads what is in it.
    //   Play: the yard as it opens (the pawn, three eagles on their perches, the match physics, the Pawn Rush movement,
    //         the screen); the pawn put in a perch's ring gets on; the eagle flown by the check's keys (no key is pressed:
    //         YardEagle.DriveForTest, the camera's angles set as the opening hands its view back): forward, a climb, the
    //         ceiling, a dive that never goes under the floor's clearance, a wall it may not pass, the castle's outer wall (R872);
    //         getting off low (the pawn jumps down, the eagle flies home and stands on its perch again) and high (the
    //         eagle flies home with the rider and lets it off at the ring); the yard giving the shared settings back;
    //         and the yard left for a scene with a physics profile of its own (the map test): that scene's rate must
    //         stand. Errors logged in Play are failures. Pictures.
    // It proves the yard's logic and the scene, not that flying feels good: that is the user's run in Unity.
    [InitializeOnLoad]
    public static partial class PracticeYardValidation
    {
        const string ActiveKey = "ChessFight.R870.Yard.Play", ExitKey = "ChessFight.R870.Yard.Exit",
                     CodeKey = "ChessFight.R870.Yard.Code", EditBadKey = "ChessFight.R870.Yard.EditBad";
        const string Folder = "Logs/PracticeYardValidation", Report = "yard.txt";
        const float RuntimeLimit = 760f;

        static readonly List<string> failures = new List<string>();
        static readonly List<string> errors = new List<string>();
        static readonly Queue<Step> steps = new Queue<Step>();
        static double playRequestedAt, editorIdleAt, beganAt, waitUntil;
        static double untilDeadline;   // a step with a condition waits for it until then (batch frames can be slow)
        static bool stopping;
        static Camera captureCamera;
        static float projectStep;
        static int missesBefore, notesBefore, replayedBefore, chessSoundsBefore, eagleSoundsBefore, swoopsBefore;
        static bool shotBoard;
        static bool shotCrouch, shotLeap, shotLanding, shotSettle;
        static float lowest = float.MaxValue, highest = float.MinValue, clearanceWorst = float.MaxValue, rimWorst;
        static bool watchFlight;
        // R969: the flying lesson is shown on a PC's first ride only; this PC's own flag is put back at the end.
        static bool coachFlagHad, coachFlagWas, coachFlagSet;

        sealed class Step
        {
            public string name;
            public float wait;
            public Func<bool> until;     // also wait for this (after `wait`), at most `timeout` more seconds
            public float timeout;
            public Action act;
        }

        static PracticeYardValidation()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += CompleteExit;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[PracticeYard] " + value);
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) failures.Add(name);
        }

        // R983 (the 12-01 build test: 4.3 million "Setting linear / angular velocity of a kinematic body is not supported"
        // lines on a PC that only drew the yard while another player rode an eagle): Unity's warning, counted in Play.
        static int kinematicWarnings;

        static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("Host type is not matching any asset type") && condition.Contains(".urtshader")) return;
            if (condition != null && condition.StartsWith("Setting ") && condition.Contains("velocity of a kinematic body")) kinematicWarnings++;
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception) errors.Add(condition + "\n" + stack);
        }

        // ------------------------------------------------------------------ Edit

        [MenuItem("ChessFight/Development/Practice Yard/Validate (Edit + Play)", false, 20)]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R870 matchmaking practice yard checks (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "). The pawn is moved and the eagle driven; no keys are pressed.\n");
            failures.Clear();
            int bad;
            try
            {
                Log("");
                Log("== Edit: build the scene");
                RagdollLabBuilder.BuildPracticeYardForCheck();
                var spawner = Object.FindFirstObjectByType<PlaytestSpawner>();
                var yard = Object.FindFirstObjectByType<PracticeYardCourse>();
                Check("E1 scene saved", AssetDatabase.LoadAssetAtPath<SceneAsset>(RagdollLabBuilder.PracticeYardScenePath) != null, RagdollLabBuilder.PracticeYardScenePath);
                Check("E2 playtest spawner with the pawn prefab", spawner != null && spawner.CharacterPrefab != null,
                      spawner != null && spawner.CharacterPrefab != null ? spawner.CharacterPrefab.name : "missing");
                var so = yard != null ? new SerializedObject(yard) : null;
                var eagle = so?.FindProperty("eagleModel").objectReferenceValue;
                Check("E3 the yard with its eagle model", yard != null && eagle != null, yard == null ? "no yard" : eagle != null ? eagle.name : "no eagle model");
                int tutorial = Object.FindObjectsByType<TutorialCourse>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length
                             + Object.FindObjectsByType<TutorialIntro>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                int profiles = Object.FindObjectsByType<PhysicsProfile>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                Check("E4 no lessons, no opening, no physics profile", tutorial == 0 && profiles == 0, tutorial + " tutorial parts, " + profiles + " profiles");
                Check("E5 in the build list", EditorBuildSettings.scenes.Any(s => s.path == RagdollLabBuilder.PracticeYardScenePath && s.enabled), "");
                Check("E6 the tutorial's moat water kept", Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                          .Any(m => m != null && m.GetType().Name == "TutorialMoatWater"), "");
                bad = failures.Count;
            }
            catch (Exception e)
            {
                Log("FAIL: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                bad = failures.Count + 1;
            }
            SessionState.SetInt(EditBadKey, bad);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(CodeKey, 0);
            playRequestedAt = editorIdleAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.update += BeginPlayWhenIdle;
        }

        static void BeginPlayWhenIdle()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - playRequestedAt > 360f)
            {
                EditorApplication.update -= BeginPlayWhenIdle;
                SessionState.SetBool(ActiveKey, false);
                Log("FAIL: the Editor did not settle before Play Mode");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { editorIdleAt = now; return; }
            if (now - editorIdleAt < 2f) return;
            EditorApplication.update -= BeginPlayWhenIdle;
            EditorApplication.isPlaying = true;
        }

        // ------------------------------------------------------------------ Play

        static PracticeYardCourse Yard => PracticeYardCourse.Current;
        static PlaytestSpawner Spawner => Yard != null ? Yard.Spawner : Object.FindFirstObjectByType<PlaytestSpawner>();
        static RagdollPawn Pawn => Yard != null ? Yard.Pawn : null;
        static YardEagle Eagle(int i) => Yard != null && Yard.Eagles.Count > i ? Yard.Eagles[i] : null;

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                failures.Clear(); errors.Clear(); steps.Clear();
                kinematicWarnings = 0;
                stopping = false;
                beganAt = EditorApplication.timeSinceStartup;
                waitUntil = beganAt + 3f;   // the pawn stands up, the eagles stand on their perches
                untilDeadline = waitUntil;
                projectStep = ProjectFixedStep();
                Application.logMessageReceived += OnLog;
                captureCamera = new GameObject("Validation camera").AddComponent<Camera>();
                captureCamera.enabled = false;
                captureCamera.nearClipPlane = 0.1f; captureCamera.farClipPlane = 500f;
                Object.DontDestroyOnLoad(captureCamera.gameObject);
                Plan();
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) CompleteExit();
        }

        // The project's own physics step (Project Settings > Time), what the yard must give back.
        static float ProjectFixedStep()
        {
            var time = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset").FirstOrDefault();
            if (time == null) return 0.02f;
            var p = new SerializedObject(time).FindProperty("Fixed Timestep");
            if (p == null) return 0.02f;
            return p.propertyType == SerializedPropertyType.Float ? p.floatValue : 0.02f;
        }

        // A move by its name ("e2e4") made on a position.
        static void Play(ChessPosition position, string name)
        {
            foreach (int move in position.LegalMoves())
                if (ChessPosition.Name(move) == name) { position.Make(move); return; }
            throw new Exception("no such move here: " + name);
        }

        static void Put(Vector3 at, float yaw = 0f) => Spawner.MoveTo(at + Vector3.up * 0.05f, Quaternion.Euler(0f, yaw, 0f));

        // The camera's angles, as the tutorial's opening hands its view back (OrbitCamera.FlyAt then StopFly keeps them).
        static void Look(float yaw, float pitch)
        {
            var orbit = Yard != null ? Yard.Orbit : null;
            if (orbit == null) return;
            orbit.FlyAt(orbit.transform.position, yaw, pitch);
            orbit.StopFly();
        }

        static void Add(string name, float wait, Action act, Func<bool> until = null, float timeout = 0f) =>
            steps.Enqueue(new Step { name = name, wait = wait, act = act, until = until, timeout = timeout });

        static Vector3 riderStart, eagleStart;

        static void Plan()
        {
            // The bots build no snowman of their own accord meanwhile: the steps count what stands about, and one of them builds
            // when it is told to (PracticeYardValidation.Snowman.cs).
            Add("the bots at rest", 0f, () => Yard.Bots.BuildSnowmen = false);
            if (OnlySnow)
            {
                // R1159: the pieces to try and the snow by themselves (Run-PracticeYard.ps1 -OnlySnow).
                AddPieceSteps();
                AddSnowSteps();
                AddSnowmanSteps();
                AddFeetSteps();
                AddBurySteps();
                return;
            }
            if (OnlyOnline)
            {
                AddFeetSteps();
                AddNetSteps();
                return;
            }
            Add("start", 0f, () =>
            {
                Check("P1 pawn spawned", Pawn != null, Pawn != null ? V(Pawn.Hips.position) : "none");
                Check("P2 Pawn Rush skills on the pawn", Pawn != null && Pawn.PawnRushSkills != null && CourseSkills.PawnRush, "CourseSkills.PawnRush " + CourseSkills.PawnRush);
                Check("P3 the match physics (120 Hz, 24 iterations)", Mathf.Abs(Time.fixedDeltaTime - 1f / 120f) < 1e-5f && Physics.defaultSolverIterations == 24,
                      F(1f / Time.fixedDeltaTime) + " Hz, " + Physics.defaultSolverIterations + " iterations (project " + F(1f / projectStep) + " Hz)");
                int perched = 0, bound = 0;
                string where = "";
                for (int i = 0; i < 3; i++)
                {
                    var e = Eagle(i);
                    if (e == null) continue;
                    if (e.Now == YardEagle.Mode.Perched) perched++;
                    if (e.Bound) bound++;
                    where += " " + e.Perch.name + " " + V(e.Position);
                }
                Check("P4 two eagles standing on their perches, their skeletons bound (R898: the one by the chess board is gone)", perched == 2 && bound == 2, perched + " perched, " + bound + " bound:" + where);
                int solid = 0;
                for (int i = 0; i < 2; i++)
                {
                    var e = Eagle(i);
                    if (e == null || e.Body == null || e.Body.attachedRigidbody == null || !e.Body.attachedRigidbody.isKinematic) continue;
                    if (System.Array.IndexOf(Physics.OverlapSphere(e.Home, 0.2f), e.Body) >= 0) solid++;
                }
                Check("P6 each eagle has a body others bump into (R872)", solid == 2, solid + " of 2 found at their perches");
                // R876: what is drawn but had no collider stops a ray now (the camera's): the main floor's side down in
                // the moat, the moat's outer side (the rim), the castle's outer wall.
                bool side = Physics.Raycast(new Vector3(8f, -4f, -22f), Vector3.forward, out var sideHit, 12f, ~0, QueryTriggerInteraction.Ignore);
                bool rim = Physics.Raycast(new Vector3(8f, -4f, -40f), Vector3.back, out var rimHit, 12f, ~0, QueryTriggerInteraction.Ignore);
                bool outer = Physics.Raycast(new Vector3(8f, 2f, -49f), Vector3.back, out var outerHit, 8f, ~0, QueryTriggerInteraction.Ignore);
                Check("P7 the drawn-only walls stop the camera's ray: the floor's side in the moat, the rim, the castle wall (R876)",
                      side && Mathf.Abs(sideHit.point.z + LabLayout.MainHalfSize) < 0.3f && rim && Mathf.Abs(rimHit.point.z - L.MoatMin.y) < 0.3f && outer && Yard.UnseenWalls > 15,
                      Yard.UnseenWalls + " walls; floor side " + (side ? "z " + F(sideHit.point.z) : "open") + ", rim " + (rim ? "z " + F(rimHit.point.z) : "open") + ", castle wall " + (outer ? "z " + F(outerHit.point.z) : "open"));
                Check("P5 the yard's screen", PracticeYardHud.Current != null, "");
                Picture("00_overview", new Vector3(-6f, 70f, -2f), new Vector3(-6f, 0f, -1.9f), 46f, true);
                var e0 = Eagle(0);
                if (e0 != null)
                {
                    Picture("01_yard_perch", e0.RingCentre + new Vector3(4f, 2.4f, -4.5f), e0.Home, 50f);
                    // Into the yard perch's ring: standing there half a second gets the pawn on.
                }
                // R887: the rules of chess by the standard counts (every move rule wrong shows in these numbers), the
                // ends of a game, and the three levels of the opponent.
                long P(string fen, int depth) => ChessPosition.FromFen(fen).Perft(depth);
                long p1 = P(ChessPosition.StartFen, 4), p2 = P("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1", 3),
                     p3 = P("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1", 4), p4 = P("r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1", 3),
                     p5 = P("rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8", 3);
                Check("K1 chess rules: the standard move counts (start 4 deep 197281; castling, en passant and promotion positions 97862, 43238, 9467, 62379)",
                      p1 == 197281 && p2 == 97862 && p3 == 43238 && p4 == 9467 && p5 == 62379, p1 + ", " + p2 + ", " + p3 + ", " + p4 + ", " + p5);
                var again = ChessPosition.FromFen(ChessPosition.StartFen);
                foreach (string m in new[] { "g1f3", "g8f6", "f3g1", "f6g8", "g1f3", "g8f6", "f3g1", "f6g8" }) Play(again, m);
                Check("K2 the ends of a game: checkmate, stalemate, too little material, the same position three times",
                      ChessPosition.FromFen("R5k1/5ppp/8/8/8/8/8/6K1 b - - 0 1").Over() == ChessPosition.End.Checkmate
                      && ChessPosition.FromFen("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1").Over() == ChessPosition.End.Stalemate
                      && ChessPosition.FromFen("k7/8/8/8/8/8/8/K6N w - - 0 1").Over() == ChessPosition.End.Material
                      && again.Over() == ChessPosition.End.Repetition && ChessPosition.FromFen(ChessPosition.StartFen).Over() == ChessPosition.End.None, "repeats " + again.Repeats());
                var mind = new ChessEngine();
                var dice = new System.Random(887);
                var backRank = ChessPosition.FromFen("6k1/5ppp/8/8/8/8/8/R5K1 w - - 0 1");
                var hanging = ChessPosition.FromFen("rnb1kbnr/pppp1ppp/8/4p1q1/4P3/5N2/PPPP1PPP/RNBQKB1R w KQkq - 0 1");
                string mediumMate = ChessPosition.Name(mind.Think(backRank, ChessEngine.Medium, dice)), mediumTake = ChessPosition.Name(mind.Think(hanging, ChessEngine.Medium, dice));
                string hardMate = ChessPosition.Name(mind.Think(backRank, ChessEngine.Hard, dice)), hardTake = ChessPosition.Name(mind.Think(hanging, ChessEngine.Hard, dice));
                int easyMove = mind.Think(hanging, ChessEngine.Easy, dice);
                Check("K3 the opponent: medium and hard play the mate in one and take the queen left hanging; easy plays a legal move",
                      mediumMate == "a1a8" && hardMate == "a1a8" && mediumTake == "f3g5" && hardTake == "f3g5" && hanging.LegalMoves().Contains(easyMove),
                      "medium " + mediumMate + " " + mediumTake + ", hard " + hardMate + " " + hardTake + ", easy " + ChessPosition.Name(easyMove));
                // Hard, thinking to its clock (past its opening moves): a mate in two, and how deep it gets in a full middle game.
                var two = ChessPosition.FromFen("7k/8/8/8/8/8/R7/1R4K1 w - - 0 1");
                foreach (string m in new[] { "g1h1", "h8g8", "h1g1", "g8h8", "g1h1", "h8g8" }) Play(two, m);
                int first = mind.Think(two, ChessEngine.Hard, dice);
                bool forced = first != 0;
                two.Make(first);
                foreach (int reply in two.LegalMoves())
                {
                    two.Make(reply);
                    bool mates = false;
                    foreach (int second in two.LegalMoves())
                    {
                        two.Make(second);
                        if (two.Over() == ChessPosition.End.Checkmate) mates = true;
                        two.Unmake();
                    }
                    two.Unmake();
                    forced &= mates;
                }
                var middle = ChessPosition.FromFen("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1");
                foreach (string m in new[] { "a1b1", "a8b8", "b1a1", "b8a8", "a1b1", "a8b8" }) Play(middle, m);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                int deep = mind.Think(middle, ChessEngine.Hard, dice);
                double took = watch.Elapsed.TotalSeconds;
                Check("K4 hard thinks to its clock: finds the mate in two, and gets at least 5 half moves deep in a full middle game within its time",
                      forced && mind.LastDepth >= 5 && took < ChessEngine.HardSeconds + 0.8 && middle.LegalMoves().Contains(deep),
                      "mate in two by " + ChessPosition.Name(first) + (forced ? " (forced)" : " (NOT forced)") + "; middle game " + ChessPosition.Name(deep) + ", depth " + mind.LastDepth + ", "
                      + mind.LastNodes + " positions in " + F(took) + " s");
                // Medium against easy, a whole game (the levels must really differ).
                var game = ChessPosition.FromFen(ChessPosition.StartFen);
                var strong = new ChessEngine();
                var weak = new ChessEngine();
                var end = ChessPosition.End.None;
                while (game.Ply < 200 && (end = game.Over()) == ChessPosition.End.None)
                    game.Make(game.White ? strong.Think(game, ChessEngine.Medium, dice) : weak.Think(game, ChessEngine.Easy, dice));
                int lead = 0;
                int[] worth = { 0, 1, 3, 3, 5, 9, 0 };
                for (int i = 0; i < 64; i++) lead += game.Sq[i] > 0 ? worth[game.Sq[i]] : -worth[-game.Sq[i]];
                Check("K5 medium (White) against easy (Black), a whole game: medium mates, or is far ahead when the check stops it",
                      (end == ChessPosition.End.Checkmate && !game.White) || lead >= 8, end + " after " + game.Ply + " half moves, material lead " + lead);
                var chess = Yard.Chess;
                Check("K6 the board: the pieces set out, nobody playing until asked (R892)", chess != null && chess.Position != null && chess.Position.White && !chess.Playing, "");
                // The screen's question with buttons (the board asks before a game): asked, answered, gone.
                int answered = -1;
                var screen = PracticeYardHud.Current;
                screen.Ask("?", new[] { "a", "b" }, i => answered = i);
                bool wasAsking = screen.Asking;
                screen.Answer(1);
                Check("K9 the screen asks a question with buttons and hands back the answer (R892)", wasAsking && answered == 1 && !screen.Asking, "answer " + answered);
                if (chess != null)
                {
                    // Castling by the two presses of the key: the king set down two squares aside, the rook comes over.
                    chess.SetForTest("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");
                    chess.Press(4);
                    chess.Press(6);
                    Check("K7 castling on the board: the king two squares aside, the rook over it", chess.Position.Sq[6] == ChessPosition.King && chess.Position.Sq[5] == ChessPosition.Rook && !chess.Position.White,
                          "g1 " + chess.Position.Sq[6] + ", f1 " + chess.Position.Sq[5]);
                    chess.NewGame(ChessEngine.Easy);
                    chess.Press(12);
                    Picture("42_chess_picked_up", L.ChessCentre + new Vector3(2f, 9f, -10.5f), L.ChessCentre, 55f);
                    chess.Press(28);
                }
            });
            Add("chess: waiting for Black", 0.3f, () => { }, () => !Yard.Chess.Thinking && Yard.Chess.Position.White, 12f);
            Add("chess: Black answers", 0.2f, () =>
            {
                var chess = Yard.Chess;
                Check("K8 a move made on the board is answered: e2-e4, then Black has moved and it is White's turn again",
                      chess.Position.Sq[28] == ChessPosition.Pawn && chess.Position.White && chess.Position.Ply == 2 && !chess.Thinking, "half moves " + chess.Position.Ply + ", thinking " + chess.Thinking);
                Picture("43_chess_answered", L.ChessCentre + new Vector3(2f, 9f, -10.5f), L.ChessCentre, 55f);
                // R893: the giant chess course's pieces on the yard's modelled board, from White's side, low.
                Picture("46_chess_pieces_close", L.ChessCentre + new Vector3(-1.5f, 2.6f, -7.6f), L.ChessCentre + new Vector3(0f, 0.5f, -2.2f), 50f);
                // R894: the marks over the squares, and a piece taken. e4 may go to e5 (a gem) or take on d5 (red brackets).
                chess.SetForTest("rnbqkbnr/ppp1pppp/8/3p4/4P3/8/PPPP1PPP/RNBQKBNR w KQkq - 0 2");
                chessSoundsBefore = chess.SoundsMade;
                chess.Press(28);
                Check("K10 the marks: a picked pawn's empty square is a gem, the piece it may take has red brackets (R894)",
                      chess.GemsShown == 1 && chess.ClawsShown == 1, "gems " + chess.GemsShown + ", brackets " + chess.ClawsShown);
                Picture("49_chess_marks", L.ChessCentre + new Vector3(-1.2f, 3.2f, -5.6f), L.ChessCentre + new Vector3(-.6f, 0.3f, -0.6f), 50f);
                chess.Press(35);
            });
            Add("chess: a piece taken", 0.3f, () =>
            {
                var chess = Yard.Chess;
                Check("K11 a piece taken is knocked off the board, not just gone (R894)", chess.TakenFlying == 1 && chess.Position.Sq[35] == ChessPosition.Pawn,
                      "flying " + chess.TakenFlying + ", d5 " + chess.Position.Sq[35]);
                // R899 (step 6): picked up, set down and a piece taken are heard (three cues at least).
                Check("K12 the board's sounds: picking up, the move's knock and the piece taken (R899)", chess.SoundsMade - chessSoundsBefore >= 3,
                      (chess.SoundsMade - chessSoundsBefore) + " cues");
                Picture("50_chess_taken", L.ChessCentre + new Vector3(-1.2f, 3.2f, -5.6f), L.ChessCentre + new Vector3(-.6f, 0.8f, -0.6f), 55f);
                chess.NewGame(ChessEngine.Medium);
                // R890: the big keyboard's sound (made in code) and its keys.
                bool tuned = true, clean = true;
                string heard = "";
                foreach (int key in new[] { 0, 9, 12, 21, 24 })
                {
                    var samples = PianoSynth.Note(PianoSynth.LowestMidi + key);
                    double want = PianoSynth.Frequency(PianoSynth.LowestMidi + key), pitch = PianoSynth.PitchOf(samples, want);
                    float peak = 0f;
                    foreach (float v in samples) { peak = Mathf.Max(peak, Mathf.Abs(v)); if (float.IsNaN(v) || float.IsInfinity(v)) clean = false; }
                    tuned &= Math.Abs(pitch / want - 1.0) < 0.006;
                    clean &= peak > 0.3f && peak < 0.75f && Mathf.Abs(samples[0]) < 0.01f && Mathf.Abs(samples[samples.Length - 1]) < 0.003f;
                    heard += " " + F(want) + "→" + F(pitch) + " Hz (peak " + F(peak) + ")";
                }
                Check("S1 the keyboard's notes: in tune (C3, A3, C4, A4 = 440, C5 within 0.6 %), not clipped, no click at either end", tuned && clean, heard.Trim());
                var piano = Yard.Piano;
                bool mapped = piano != null;
                for (int key = 0; key < PianoSynth.Keys && mapped; key++) mapped &= YardPiano.KeyAt(piano.KeyCentre(key)) == key;
                Check("S2 every key is found where it lies (15 white, 10 black), and off the keyboard is no key",
                      mapped && YardPiano.KeyAt(YardPiano.ToWorld(new Vector3(L.PianoEastX + 1f, 0f, L.PianoFrontZ - 1f))) < 0 && YardPiano.KeyAt(YardPiano.ToWorld(new Vector3(L.PianoEastX - 3f, 0f, L.PianoFrontZ + 0.5f))) < 0, "");
                if (piano != null)
                {
                    notesBefore = piano.NotesPlayed;
                    Put(piano.KeyCentre(12) + Vector3.up * 0.2f, 90f);   // onto middle C
                }
            });
            Add("keyboard: a step on middle C", 1.2f, () =>
            {
                var piano = Yard.Piano;
                Check("S3 a pawn that lands on a key sounds it", piano.NotesPlayed > notesBefore && piano.LastKey == 12, "notes " + notesBefore + " -> " + piano.NotesPlayed + ", last key " + piano.LastKey);
                piano.StartSong(0);
                foreach (int key in YardPiano.SongKeys(0)) piano.FollowForTest(key);
                Check("S4 a tune followed key by key is finished", piano.SongsDone == 1 && piano.Song < 0, "tunes done " + piano.SongsDone);
                Picture("44_keyboard", YardPiano.ToWorld(new Vector3(L.PianoEastX - 6f, 7f, L.PianoBackZ - 6.5f)), YardPiano.ToWorld(new Vector3(L.PianoEastX - 6f, 0f, L.PianoFrontZ - 0.6f)), 55f);
                // R893: the modelled pads from where a player stands to use them (facing the keys).
                Picture("47_tune_pads", YardPiano.ToWorld(new Vector3(L.PianoEastX - 6f, 2.8f, L.PianoFrontZ + 5.2f)), YardPiano.ToWorld(new Vector3(L.PianoEastX - 6f, 0f, L.PianoFrontZ + 1.3f)), 55f);
                Picture("48_clone_pads", YardPiano.ToWorld(new Vector3(1.15f, 2.2f, L.PianoFrontZ + 3.8f)), YardPiano.ToWorld(new Vector3(1.15f, 0f, L.PianoFrontZ + 1.3f)), 50f);
                // The clone loop: a recording begun (the count-in, then one whole loop).
                Check("L1 the record pad begins a recording", Yard.Clones != null && Yard.Clones.StartRecording() && Yard.Clones.CountingIn, "");
            });
            Add("clone loop: counted in", 0.3f, () =>
            {
                // During the take the pawn is put on E4 (a note for the clone to play back) and then walks off.
                Put(Yard.Piano.KeyCentre(16) + new Vector3(0f, 0.3f, 0f), 180f);
            }, () => Yard.Clones.Recording, 6f);
            Add("clone loop: a step in the take", 1.5f, () =>
            {
                Put(Yard.Piano.KeyCentre(19) + new Vector3(0f, 0.3f, 0f), 180f);
            });
            Add("clone loop: the take ends", 0.3f, () =>
            {
                var clones = Yard.Clones;
                var clone = clones[0];
                Check("L2 after one loop a clone stands there: a puppet of the pawn, with the notes played in the take",
                      clones.Count == 1 && clone != null && clone.NetworkPuppet && clones.NotesRecorded(0) >= 2, clones.Count + " clone(s), notes recorded " + clones.NotesRecorded(0));
                replayedBefore = clones.NotesReplayed;
                notesBefore = Yard.Piano.NotesPlayed;
                Put(YardPiano.ToWorld(L.LoopClearPad + new Vector3(-2f, 0.2f, 2.5f)), 0f);   // the pawn itself well off the keys
            }, () => Yard.Clones.Count == 1, 24f);
            Add("clone loop: waiting for the replay", 0.3f, () => { }, () => Yard.Clones.NotesReplayed >= replayedBefore + 2, 22f);
            Add("clone loop: the clone plays it back", 0.5f, () =>
            {
                var clones = Yard.Clones;
                var clone = clones[0];
                Check("L3 the clone replays the take: its notes sound again from the recording, and it is back on the keys while the player is not",
                      clones.NotesReplayed >= replayedBefore + 2 && Yard.Piano.NotesPlayed >= notesBefore + 2 && clone != null
                      && YardPiano.ToOwn(clone.Hips.position).z < L.PianoFrontZ + 1f && YardPiano.ToOwn(clone.Hips.position).x > L.PianoEastX - L.PianoKeyWidth * 15f - 1f,
                      "replayed " + replayedBefore + " -> " + clones.NotesReplayed + ", clone at " + (clone != null ? V(clone.Hips.position) : "-") + ", loop " + F(clones.LoopTime) + " s");
                Picture("45_clone", YardPiano.ToWorld(new Vector3(L.PianoEastX - 6f, 5f, L.PianoBackZ - 6f)), YardPiano.ToWorld(new Vector3(L.PianoEastX - 6f, 0f, L.PianoFrontZ - 0.6f)), 55f);
                Check("S5 the keyboard's notes were made off the main thread and are ready", Yard.Piano.Ready, "");
                clones.Clear();
                Check("L4 the clear pad sends the clones away", clones.Count == 0, clones.Count + " left");
                var e0 = Eagle(0);
                if (e0 != null)
                {
                    YardEagle.AutoBoardForTest = true;   // R882: the ring's use key, which nobody presses here
                    // R969: as a PC that has never flown (its own flag is put back in Finish).
                    coachFlagHad = GameSettings.Has(YardFlightCoach.DoneKey);
                    coachFlagWas = GameSettings.Bool(YardFlightCoach.DoneKey, false);
                    coachFlagSet = true;
                    GameSettings.SetBool(YardFlightCoach.DoneKey, false);
                    Put(e0.RingCentre, e0.Perch.yaw + 180f);
                }
            });
            Add("on the ring", 1.2f, () =>
            {
                var e = Eagle(0);
                Check("F1 standing in the ring gets the pawn on the eagle", Yard.Ridden == e && e.Rider == Pawn && PracticeYardHud.Riding && !Spawner.enabled,
                      "ridden " + (Yard.Ridden != null ? Yard.Ridden.name : "none") + ", mode " + e.Now + ", spawner " + (Spawner.enabled ? "on" : "off"));
                Check("C1 a rider is shown the flying lesson, a step at a time (R881)", Yard.Coach != null && Yard.Coach.Running && PracticeYardHud.Current.CoachShown, "step " + (Yard.Coach != null ? Yard.Coach.StepNow : -1));
                Check("F2 the rider sits on its back", Vector3.Distance(Pawn.Hips.position, e.Position) < 1.2f, "hips " + V(Pawn.Hips.position) + ", eagle " + V(e.Position));
                Check("F2b its rider passes through its body (R872)", e.Body != null && Physics.GetIgnoreCollision(e.Body, Pawn.Hips.GetComponentInChildren<Collider>()), "");
                eagleStart = e.Position;
                Look(e.Perch.yaw, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, 1f));
                watchFlight = true;
                lowest = float.MaxValue; highest = float.MinValue; clearanceWorst = float.MaxValue;
            }, () => Yard.Ridden == Eagle(0) && Eagle(0).Now == YardEagle.Mode.TakeOff, 8f);
            Add("forward", 2.5f, () =>
            {
                var e = Eagle(0);
                float went = Flat(e.Position - eagleStart).magnitude;
                Check("F3 flying forward (flapping)", e.Now == YardEagle.Mode.Flying && went > 9f && e.Speed > L.FlapSpeed - 3f,
                      "went " + F(went) + " m, speed " + F(e.Speed) + ", " + e.Now + ", at " + V(e.Position));
                if (went <= 9f)
                {
                    // R911: it failed now and then (twice in twelve runs, both stopped 1 m off the wall perch): what is in
                    // the way - every collider a body-sized ball meets ahead, whether it moves, and whose it is.
                    var ahead = Quaternion.Euler(0f, e.Heading, 0f) * Vector3.forward;
                    foreach (var h in Physics.SphereCastAll(e.Position, L.BodyRadius, ahead, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var body = h.collider.attachedRigidbody;
                        Log("INFO  F3 in the way: " + h.collider.name + " (" + h.collider.GetType().Name + ", root " + h.collider.transform.root.name
                            + (body == null ? ", static" : body.isKinematic ? ", kinematic" : ", moving") + ") at " + F(h.distance) + " m, normal " + V(h.normal));
                    }
                    foreach (var c in Physics.OverlapSphere(e.Position, L.BodyRadius + 0.1f, ~0, QueryTriggerInteraction.Ignore))
                        Log("INFO  F3 touching: " + c.name + " (root " + c.transform.root.name + (c.attachedRigidbody == null ? ", static" : c.attachedRigidbody.isKinematic ? ", kinematic" : ", moving") + ")");
                    Log("INFO  F3 heading " + F(e.Heading) + ", perch yaw " + F(e.Perch.yaw) + ", bots " + string.Join(" ", Enumerable.Range(0, Yard.Bots.Count).Select(i => Yard.Bots[i] != null ? V(Yard.Bots[i].Hips.position) : "-")));
                }
                Picture("02_riding", e.Position + Quaternion.Euler(0f, e.Perch.yaw, 0f) * new Vector3(-4.5f, 2.2f, -6f), e.Position, 55f);
                eagleStart = e.Position;
                Look(e.Perch.yaw, -32f);     // looking up
            });
            Add("climb", 2.5f, () =>
            {
                var e = Eagle(0);
                Check("F4 looking up climbs", e.Position.y > eagleStart.y + 4f, "from " + F(eagleStart.y) + " to " + F(e.Position.y) + " m");
            });
            Add("ceiling", 5f, () =>
            {
                var e = Eagle(0);
                Check("F5 never above the ceiling", highest <= L.CeilingY + 0.01f, "highest " + F(highest) + " m (ceiling " + F(L.CeilingY) + ")");
                // Back over the yard, looking down hard, the dive held: it must level off at the floor's clearance.
                e.PlaceForTest(new Vector3(14f, 14f, -2f), 270f);   // R872: it flies far past the yard now
                Look(270f, 60f);
                e.DriveForTest(new Vector2(0f, 1f), sprint: true);
                clearanceWorst = float.MaxValue;
            });
            Add("dive", 5f, () =>
            {
                var e = Eagle(0);
                Check("F6 a dive at the floor levels off at the floor's clearance", clearanceWorst >= L.MinClearance - 0.15f && e.HeightAboveFloor < L.MinClearance + 1.5f,
                      "lowest above the floor " + F(clearanceWorst) + " m (clearance " + F(L.MinClearance) + "), now " + F(e.HeightAboveFloor) + " m up at " + V(e.Position));
                // At the 4 m wall's west face from 4 m out, 2 m up, flying east into it.
                e.PlaceForTest(new Vector3(LabLayout.WallFrontX - 4f, 2f, LabLayout.WallZ[2]), 90f);
                Look(90f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, 1f));
            });
            Add("into the wall", 1.8f, () =>
            {
                var e = Eagle(0);
                Check("F7 a wall is not flown through", e.Position.x < LabLayout.WallFrontX - L.BodyRadius + 0.15f,
                      "x " + F(e.Position.x) + " (wall face at " + F(LabLayout.WallFrontX) + "), at " + V(e.Position));
                // R873: low over the moat (south of the yard), looking down, flying west: the feet come down and skim.
                e.PlaceForTest(new Vector3(35f, -3f, -42f), 270f);
                Look(270f, 45f);
                e.DriveForTest(new Vector2(0f, 1f));
            });
            Add("skimming the moat", 3.5f, () =>
            {
                var e = Eagle(0);
                Check("F16 low over the moat the feet come down and drag in the water, the body stays out of it (R873)",
                      e.Skim > 0.9f && e.FeetDrag > 0.5f && e.FeetAboveWater > -0.12f && e.FeetAboveWater < 0.4f && e.Position.y > L.WaterTopY + 0.4f,
                      "legs down " + F(e.Skim) + ", drag " + F(e.FeetDrag) + ", ankles " + F(e.FeetAboveWater) + " m above the water, body " + F(e.Position.y - L.WaterTopY) + " m above it, at " + V(e.Position));
                Picture("03_skimming", e.Position + new Vector3(-2.0f, -0.25f, 2.8f), e.Position + Vector3.down * 0.4f, 60f);
                // Down in the moat south of the main floor, flying north at its side (the floor's box is 1 m thick).
                e.PlaceForTest(new Vector3(8f, -4f, -22f), 0f);
                Look(0f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, 1f));
            });
            Add("at the moat's inner wall", 2.5f, () =>
            {
                var e = Eagle(0);
                Check("F17 the moat's inner wall is not flown through (R873)", e.Position.y < L.RimTopY && e.Position.z < -LabLayout.MainHalfSize - 0.3f,
                      "at " + V(e.Position) + " (the main floor's south side at z " + F(-LabLayout.MainHalfSize) + ")");
                // R969: down in the moat east of the balance beam, flying west under it.
                e.PlaceForTest(new Vector3(8f, -4f, -23f), 270f);
                Look(270f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, 1f));
            });
            Add("under the balance beam", 3.5f, () =>
            {
                var e = Eagle(0);
                // Before R969 it stopped east of the beam at about x 1.7 (half the beam, the body, MoatWallReach).
                Check("F18 the balance beam over the moat is flown under, no unseen wall there (R969)", e.Position.x < -LabLayout.BeamWidth * 0.5f - L.BodyRadius - 0.5f && e.Position.y < L.RimTopY,
                      "at " + V(e.Position) + " (the beam at x 0, z " + F(LabLayout.BeamEndZ) + " .. " + F(LabLayout.BeamStartZ) + ")");
                // R874: the motions one by one, a picture of each (the eagle over the yard, flown by the check's keys).
                e.PlaceForTest(new Vector3(-10f, 10f, -2f), 90f);
                Look(90f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, 1f));
            });
            Add("motion: the beat", 1f, () =>
            {
                var e = Eagle(0);
                Check("A1 flapping forward it works (deep strokes speeding up)", e.Effort > 0.5f, "effort " + F(e.Effort));
                Shot("10_beat", e);
                e.DriveForTest(Vector2.zero);
            });
            Add("motion: the glide", 1.6f, () =>
            {
                var e = Eagle(0);
                Shot("11_glide", e);
                Look(180f, L.LevelPitch);   // a hard turn right
            });
            Add("motion: the turn", 0.55f, () =>
            {
                var e = Eagle(0);
                Check("A2 turning right it banks right, the inner wing drawn in", e.Bank > 0.5f, "bank " + F(e.Bank));
                Shot("12_turn", e);
                Look(180f, -30f);
                e.DriveForTest(new Vector2(0f, 1f));
            });
            Add("motion: the climb", 1.3f, () =>
            {
                var e = Eagle(0);
                Shot("13_climb", e);
                e.PlaceForTest(new Vector3(0f, 17f, 12f), 180f);
                Look(180f, 55f);
                swoopsBefore = e.Swoops;
                e.DriveForTest(new Vector2(0f, 1f), sprint: true);
            });
            Add("motion: the dive", 2.6f, () =>
            {
                var e = Eagle(0);
                Check("A3 diving the wings are tucked", e.Tuck > 0.4f, "tuck " + F(e.Tuck));
                Check("A7 coming down in the dive the wing tips trail the wind (R875)", e.Wind > 0.5f, "wind " + F(e.Wind) + ", falling " + F(-e.Velocity.y) + " m/s");
                // R900 (user 11-28: "비행 급강하 할 때 사운드"): one swoop as the dive began, the rushing air loud now.
                Check("A7s the dive is heard: a swoop as it began, the rushing air up (R900)", e.Swoops == swoopsBefore + 1 && e.RushLevel > 0.5f,
                      "swoops " + (e.Swoops - swoopsBefore) + ", air " + F(e.RushLevel));
                Shot("14_dive", e);
                Picture("14b_dive_wind", e.Position + Quaternion.Euler(0f, e.Heading, 0f) * new Vector3(-4.2f, 1.2f, -2.2f), e.Position, 55f);
                Look(180f, L.LevelPitch - 20f);
                e.DriveForTest(Vector2.zero);
            });
            Add("motion: pulling out", 0.4f, () =>
            {
                var e = Eagle(0);
                Shot("15_pull_out", e);
                e.PlaceForTest(new Vector3(0f, 8f, 0f), 180f);
                Look(180f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, -1f));
            });
            Add("motion: the hover", 2.2f, () =>
            {
                var e = Eagle(0);
                Check("A4 holding back it hovers", e.Speed < 1.5f, "speed " + F(e.Speed));
                Check("A8 out of the dive no wind is trailed (R875)", e.Wind <= 0.01f, "wind " + F(e.Wind));
                Check("A8s out of the dive the rushing air has died away (R900)", e.RushLevel < 0.05f, "air " + F(e.RushLevel));
                Shot("16_hover", e);
                e.DriveForTest(new Vector2(0f, -1f), jump: true);
            });
            Add("motion: the surge", 0.2f, () =>
            {
                var e = Eagle(0);
                Check("A5 the jump key throws a surge", e.Surging, "");
                Shot("17_surge", e);
                e.DriveForTest(new Vector2(0f, -1f));
                e.CryForTest();
            });
            Add("motion: the cry", 0.3f, () =>
            {
                var e = Eagle(0);
                Check("A6 the cry is played", e.Crying, "");
                Shot("18_cry", e);
                e.BumpForTest();
            });
            Add("motion: a bump", 0.18f, () =>
            {
                var e = Eagle(0);
                Shot("19_bump", e);
                // R877 (step 3): the practice bots, the shadow, the talons.
                var bots = Yard.Bots;
                Check("T1 three practice bots in the yard (R898)", bots != null && bots.Count == 3 && bots[0] != null && bots[2] != null,
                      bots != null ? bots.Count + " bots" : "no bots");
                bots.PinForTest(0, new Vector3(4f, 0.05f, 6f), 0f, 14f);
                // The others stand clear meanwhile (a bot that walks under the open talons is taken, as it should be).
                bots.PinForTest(1, new Vector3(-4f, 0.05f, 6f), 0f, 30f);
                bots.PinForTest(2, new Vector3(8f, 0.05f, 8f), 0f, 30f);
                e.PlaceForTest(new Vector3(4f, 2.1f, 6f), 0f);
                Look(0f, L.LevelPitch);                      // held back: it hovers on the spot, its feet over the bot's head
                e.DriveForTest(new Vector2(0f, -1f));
            });
            Add("talons: over a bot", 0.8f, () =>
            {
                var e = Eagle(0);
                Check("T2 a flown eagle's aim lies under it, flying low (R911: in full)", e.ShadowShown && e.AimShown > 0.9f, "aim " + F(e.AimShown) + ", bot 1 " + Yard.Bots[0].State + ", hips " + V(Yard.Bots[0].Hips.position) + ", eagle " + V(e.Position));
                eagleSoundsBefore = e.SoundsHeard;
                e.DriveForTest(new Vector2(0f, -1f), grab: true);
            });
            Add("talons: taking", 0.5f, () =>
            {
                var e = Eagle(0);
                var bot = Yard.Bots[0];
                Check("T3 the grab key takes the pawn under the feet", e.Carried == bot,
                      "carried " + (e.Carried != null ? e.Carried.name : "none") + ", catches " + e.Catches + ", misses " + e.Misses
                      + ", eagle " + V(e.Position) + ", bot hips " + V(bot.Hips.position));
                // R905: the target red and drawn tight while a pawn is held.
                Picture("23b_aim_red", e.Position + new Vector3(-3.5f, 3.5f, -4.5f), new Vector3(e.Position.x, 0.2f, e.Position.z), 55f);
                Look(0f, -30f);
                e.DriveForTest(new Vector2(0f, 1f), grab: true);
            }, () => Eagle(0).Carried != null, 4f);
            Add("talons: carrying", 1.2f, () =>
            {
                var e = Eagle(0);
                var bot = Yard.Bots[0];
                float hang = Vector3.Distance(bot.Hips.position, e.Position);
                Check("T4 the pawn taken is carried off under the eagle", e.Carried == bot && hang < 2.8f && bot.Hips.position.y > 1.6f,
                      "hangs " + F(hang) + " m from the eagle's middle, hips " + V(bot.Hips.position) + ", eagle " + V(e.Position));
                Picture("22_carrying", e.Position + Quaternion.Euler(0f, e.Heading, 0f) * new Vector3(4f, 0.2f, 3.6f), e.Position + Vector3.down * 0.8f, 55f);
                e.DriveForTest(new Vector2(0f, 1f));          // the key let go
            });
            Add("talons: let go", 0.4f, () =>
            {
                var e = Eagle(0);
                var bots = Yard.Bots;
                Check("T5 the key let go drops it, and it is spared for a while", e.Carried == null && Yard.Spared(bots[0]), "carried " + (e.Carried != null ? e.Carried.name : "none"));
                // A pawn lying low (knocked flat) under the open talons.
                bots.PinForTest(1, new Vector3(-4f, 0.05f, 6f), 0f, 12f);
                bots[1].Knockdown("check", 8f);
                e.PlaceForTest(new Vector3(-4f, 1.8f, 6f), 0f);
                Look(0f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, -1f));
            });
            Add("talons: over a pawn lying low", 1f, () =>
            {
                var e = Eagle(0);
                missesBefore = e.Misses;
                e.DriveForTest(new Vector2(0f, -1f), grab: true);
            });
            Add("talons: nothing taken", 0.7f, () =>
            {
                var e = Eagle(0);
                var bot = Yard.Bots[1];
                Check("T6b with nobody on its feet near, the miss is 'find one', not 'closer' (R882)", e.NearestSeen > L.TalonNear, "nearest on its feet " + (e.NearestSeen > 1000f ? "none" : F(e.NearestSeen) + " m"));
                Check("T6 a pawn lying low is not taken (the talons miss)", e.Carried == null && e.Misses > missesBefore,
                      "carried " + (e.Carried != null ? e.Carried.name : "none") + ", misses " + missesBefore + " -> " + e.Misses + ", bot hips " + V(bot.Hips.position) + ", eagle " + V(e.Position));
                // R899 (step 6): the catch (its cry and the held pawn's '뿍') and the miss (a beat of air) were heard.
                Check("T6s the catch and the miss are heard (R899)", e.SoundsHeard - eagleSoundsBefore >= 3, (e.SoundsHeard - eagleSoundsBefore) + " one-off sounds since the talons first opened");
                e.DriveForTest(Vector2.zero);
                // R878: a pass a little too high still takes (the column under the feet), and the shadow says so first.
                Yard.Bots.PinForTest(2, new Vector3(8f, 0.05f, 8f), 0f, 10f);
                e.PlaceForTest(new Vector3(8.5f, 2.2f, 8f), 0f);   // R1135: 2.4 was the edge of the reach, in or out by the wing beat (R1105)
                Look(0f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, -1f));
            });
            Add("talons: from higher, a little aside", 0.8f, () =>
            {
                var e = Eagle(0);
                Check("T7 a pawn under the feet is shown as in reach before the key (R878)", e.PawnInReach,
                      "eagle " + V(e.Position) + ", bot hips " + V(Yard.Bots[2].Hips.position));
                // R905: the glowing target (arrowheads, cross, the line down from the feet), gold here.
                Picture("23_aim_gold", e.Position + new Vector3(-3.5f, 3.5f, -4.5f), new Vector3(e.Position.x, 0.2f, e.Position.z), 55f);
                e.DriveForTest(new Vector2(0f, -1f), grab: true);
            });
            Add("talons: taken from higher", 0.5f, () =>
            {
                var e = Eagle(0);
                Check("T8 a metre over it and half a metre aside, the talons still take it (R878)", e.Carried == Yard.Bots[2],
                      "carried " + (e.Carried != null ? e.Carried.name : "none") + ", misses " + e.Misses);
                e.DriveForTest(Vector2.zero);
                // R884: a bot dropped into the moat - what the water looks like from over it, just after and a little later.
                e.PlaceForTest(new Vector3(30f, 4f, -36f), 180f);
                Look(180f, 40f);
                e.DriveForTest(new Vector2(0f, -1f));
            });
            Add("over the moat, nobody in it yet", 2.4f, () =>
            {
                var e = Eagle(0);
                Log("INFO  eagle over the moat: " + V(e.Position) + ", skim " + F(e.Skim));
                // R911: nothing on the water.
                Check("T9 over the moat's water the aim does not show (R911)", e.AimShown < 0.01f, "aim " + F(e.AimShown));
                Picture("30_before_the_bot", new Vector3(30f, 3f, -31f), new Vector3(30f, -7f, -40f), 60f);
                Yard.Bots.PinForTest(1, new Vector3(30f, 3f, -40f), 0f, 1f);
            });
            Add("a bot falls into the moat", 1.1f, () =>
            {
                var e = Eagle(0);
                var bot = Yard.Bots[1];
                Log("INFO  bot in the moat: hips " + V(bot.Hips.position) + ", velocity " + V(bot.Hips.linearVelocity) + ", floating " + bot.Floating + ", " + bot.State);
                Picture("30_bot_in_water_a", new Vector3(30f, 3f, -31f), new Vector3(30f, -7f, -40f), 60f);
            });
            Add("a bot in the moat, a little later", 1.2f, () =>
            {
                var e = Eagle(0);
                var bot = Yard.Bots[1];
                Log("INFO  bot in the moat later: hips " + V(bot.Hips.position) + ", floating " + bot.Floating + ", " + bot.State);
                Check("W1 a pawn in the moat does not turn its water pale: the splash is not handed to the water's shader here (R884)", Shader.GetGlobalFloat("_RcySplashesCount") < 0.5f, "splashes in the shader " + F(Shader.GetGlobalFloat("_RcySplashesCount")));
                Picture("30_bot_in_water_b", new Vector3(30f, 3f, -31f), new Vector3(30f, -7f, -40f), 60f);
                // Near the courtyard's rim, flying out.
                e.PlaceForTest(new Vector3(-20f, 12f, L.FlyMax.y - 8f), 0f);
                Look(0f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, 1f));
                rimWorst = float.MinValue;
            });
            Add("at the rim", 3f, () =>
            {
                Check("F8 flies out to the castle's outer wall and no further", rimWorst <= L.FlyMax.y + 0.05f && rimWorst > L.FlyMax.y - 2.5f,
                      "furthest north z " + F(rimWorst) + " (the wall keeps it at " + F(L.FlyMax.y) + "; the old rim was 34 m from the middle)");
                var e = Eagle(0);
                // Low over the main floor: holding the skill key gets off right there.
                e.PlaceForTest(new Vector3(-4f, 2.2f, 2f), 180f);
                Look(180f, L.LevelPitch);
                e.DriveForTest(new Vector2(0f, 0f), use: true);
            });
            Add("hop off", 1.2f, () =>
            {
                var e = Eagle(0);
                e.StopDrivingForTest();
                Check("F9 low, the skill key held gets the pawn off there (its keys and camera back)", Yard.Ridden == null && e.Rider == null && !PracticeYardHud.Riding,
                      "ridden " + (Yard.Ridden != null ? Yard.Ridden.name : "none") + ", eagle " + e.Now + ", pawn " + V(Pawn.Hips.position));
                Check("F10 the eagle flies home empty", e.Now == YardEagle.Mode.Returning || e.Now == YardEagle.Mode.Landing, e.Now.ToString());
            }, () => Yard.Ridden == null, 6f);
            Add("home", 2f, () =>
            {
                var e = Eagle(0);
                Check("F11 back on its perch", e.Now == YardEagle.Mode.Perched && Vector3.Distance(e.Position, e.Home) < 0.1f, e.Now + " at " + V(e.Position) + ", home " + V(e.Home));
                Check("F12b off and clear of it, the pawn bumps into its body again (R872)", e.Body != null && !Physics.GetIgnoreCollision(e.Body, Pawn.Hips.GetComponentInChildren<Collider>()), "");
                Check("F12 the pawn has its keys again", Spawner.enabled, "spawner " + (Spawner.enabled ? "on" : "off"));
                // The wall perch (on the 3 m wall): put the pawn in its ring.
                var w = Eagle(1);
                Put(w.RingCentre, w.Perch.yaw + 180f);
            }, () => Eagle(0).Now == YardEagle.Mode.Perched, 25f);
            Add("on the wall perch", 1.2f, () =>
            {
                var w = Eagle(1);
                Check("F13 the wall perch takes the pawn too", Yard.Ridden == w, "ridden " + (Yard.Ridden != null ? Yard.Ridden.name : "none"));
                Picture("03_wall_perch", w.Home + new Vector3(-7f, 3f, -5f), w.Home, 55f);
                // High above the yard: getting off sends it home with the rider.
                w.PlaceForTest(new Vector3(0f, 12f, 0f), 90f);
                Look(90f, L.LevelPitch);
                w.DriveForTest(Vector2.zero, use: true);
            }, () => Yard.Ridden == Eagle(1), 8f);
            Add("high dismount", 1.2f, () =>
            {
                var w = Eagle(1);
                w.StopDrivingForTest();
                Check("F14 high up, getting off flies home first, the rider still on", w.Now == YardEagle.Mode.Returning && w.Rider == Pawn,
                      w.Now + ", rider " + (w.Rider != null ? "on" : "off") + ", at " + V(w.Position));
            }, () => Eagle(1).Now == YardEagle.Mode.Returning, 6f);
            Add("let off at the ring", 2f, () =>
            {
                var w = Eagle(1);
                float off = Flat(Pawn.Hips.position - w.RingCentre).magnitude;
                Check("F15 home, the rider is let off at the ring", w.Now == YardEagle.Mode.Perched && Yard.Ridden == null && off < 1.6f
                      && Mathf.Abs(Pawn.Hips.position.y - w.RingCentre.y) < 1.5f,
                      w.Now + ", pawn " + off.ToString("0.00", CultureInfo.InvariantCulture) + " m from the ring, hips " + V(Pawn.Hips.position));
                // The platform perch: one ring more, then the yard gives back the shared settings.
                var p = Eagle(1);
                Picture("04_platform_perch", p.Home + new Vector3(7f, 3f, -6f), p.Home, 55f);
            }, () => Eagle(1).Now == YardEagle.Mode.Perched, 30f);
            AddStepSixSteps();
            // R967: the emote keys offline (PracticeYardValidation.Emote.cs; its online part is in AddNetSteps).
            AddEmoteSteps();
            // R1151: the eagle's face, and its answers to a pawn's emotes (PracticeYardValidation.Eagle.cs).
            AddEagleAnswerSteps();
            // R1135: 꾸미기's rides and sprays (PracticeYardValidation.Ride.cs; the online part in AddNetSteps).
            AddRideSteps();
            // R1159: the other pieces and the sides to try, and the snowball fight (PracticeYardValidation.Snow.cs; the
            // online part in AddNetSteps).
            AddPieceSteps();
            AddSnowSteps();
            AddSnowmanSteps();
            AddFeetSteps();
            AddBurySteps();
            // R895: the online yard (PracticeYardValidation.Net.cs); its last step gives the shared settings back.
            AddNetSteps();
            Add("gave back", 0.3f, () =>
            {
                Check("S1 the yard gives the physics rate and the Pawn Rush movement back", Yard.StoodDown && !CourseSkills.PawnRush
                      && Mathf.Abs(Time.fixedDeltaTime - projectStep) < 1e-5f,
                      F(1f / Time.fixedDeltaTime) + " Hz (project " + F(1f / projectStep) + "), PawnRush " + CourseSkills.PawnRush);
                // Again, then leave for a scene with its own physics profile while the yard still holds the rate.
                EditorSceneManager.LoadSceneAsyncInPlayMode(RagdollLabBuilder.PracticeYardScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            });
            Add("the yard again", 3f, () =>
            {
                Check("S2 a new yard holds the match rate again", Yard != null && Mathf.Abs(Time.fixedDeltaTime - 1f / 120f) < 1e-5f && CourseSkills.PawnRush,
                      F(1f / Time.fixedDeltaTime) + " Hz, PawnRush " + CourseSkills.PawnRush);
                // The worst order a scene change can take: the next scene (a match: its own physics profile, the Pawn Rush
                // movement on) already awake and in charge before the yard is gone, and the yard not stood down.
                var yardScene = Yard.gameObject.scene;
                var next = SceneManager.CreateScene("Practice yard order check");
                SceneManager.SetActiveScene(next);
                new GameObject("The next scene's physics profile").AddComponent<PhysicsProfile>();
                CourseSkills.PawnRush = true;
                SceneManager.UnloadSceneAsync(yardScene);
            });
            Add("left for a scene with its own profile", 1.5f, () =>
            {
                Check("S3 the yard gone after the next scene woke keeps that scene's rate and its Pawn Rush movement",
                      PracticeYardCourse.Current == null && Mathf.Abs(Time.fixedDeltaTime - 1f / 120f) < 1e-5f && CourseSkills.PawnRush,
                      (PracticeYardCourse.Current == null ? "yard gone" : "yard still there") + ", " + F(1f / Time.fixedDeltaTime) + " Hz, PawnRush " + CourseSkills.PawnRush);
            });
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ------------------------------------------------------------------ R899, the design's step 6

        static readonly List<GameObject> loadPawns = new List<GameObject>();
        static double sampleFrom;
        static int sampleFrames;
        static double baselineMs;

        static void BeginSample() { sampleFrom = EditorApplication.timeSinceStartup; sampleFrames = Time.frameCount; }
        static double SampleMs() => (EditorApplication.timeSinceStartup - sampleFrom) * 1000.0 / Math.Max(1, Time.frameCount - sampleFrames);

        // The bots stand down as players come in (the design's §4: up to 4 pawns), and the yard with 12 pawns at once (§10
        // risk 2: the simulating PC runs every pawn). Frame times here are the Editor's in batch mode with a graphics
        // device - a comparison of the same Editor with 4 and with 12 pawns, not a player build's number.
        static RenderTexture screenShot;

        // R1007: the lobby's matching card at the top - `key` names the picture's case, `found` the cream card of a match found (R1157).
        static void TabPicture(string file, string mode, string key, string line = "상대를 찾는 중", bool found = false)
        {
            Add("screen: the matching tab, " + key, 0.1f, () =>
            {
                var hud = PracticeYardHud.Current;
                if (hud == null || Array.IndexOf(Environment.GetCommandLineArgs(), "-yardNoCapture") >= 0) return;
                hud.ShowMatch(true, mode, line, mode == "swordfight" ? "" : "5 대 5", "1:23", found);
                screenShot = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                hud.DrawToForTest(screenShot);
            });
            Add("screen: the matching tab drawn, " + key, 0.6f, () =>
            {
                var hud = PracticeYardHud.Current;
                if (hud == null || screenShot == null) return;
                var was = RenderTexture.active;
                RenderTexture.active = screenShot;
                var tex = new Texture2D(1920, 360, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 1080 - 360, 1920, 360), 0, 0);
                RenderTexture.active = was;
                var px = tex.GetPixels();
                var sand = new Color(.81f, .65f, .49f);
                for (int i = 0; i < px.Length; i++) { var c = px[i]; px[i] = Color.Lerp(sand, new Color(c.r, c.g, c.b), c.a); px[i].a = 1f; }
                tex.SetPixels(px);
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(Path.Combine(Folder, file + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                hud.DrawToForTest(null);
                hud.ShowMatch(false, null, "", "", "");
                screenShot.Release();
                Object.DestroyImmediate(screenShot);
                screenShot = null;
                Log("INFO  picture " + file + " (the matching tab drawn into a texture)");
            });
        }

        static void AddStepSixSteps()
        {
            // R907: the matching tab, as the screen draws it (into a texture: camera pictures have no UI), over a flat sand
            // colour, the top 360 rows.
            // Off the wall perch's ring first (F15 let it off there): standing in a ring the check's AutoBoardForTest puts
            // it on that eagle again once the eagle is home, and the online steps want it on foot.
            Add("off the ring", 0f, () =>
            {
                if (Spawner != null && Spawner.Driver is RagdollDriver mine) mine.Teleport(new Vector3(10f, 0.5f, 9.5f), Quaternion.Euler(0f, 180f, 0f));
            });
            // R909: one per mode (its colours and badge).
            TabPicture("60_matching_tab", "kingrush", "kingrush");
            TabPicture("61_matching_tab_sword", "swordfight", "swordfight");
            TabPicture("62_matching_tab_found", "kingrush", "found", "상대를 찾았습니다", true);
            TabPicture("63_matching_tab_follow", "swordfight", "following", "파티장을 따라가는 중");
            Add("bots: two players in the yard", 0.4f, () =>
            {
                // Off the wall perch's ring first (F15 let it off there): standing in a ring the check's AutoBoardForTest
                // puts it on that eagle again once the eagle is home, and the online steps want it on foot.
                if (Spawner != null && Spawner.Driver is RagdollDriver mine) mine.Teleport(new Vector3(10f, 0.5f, 9.5f), Quaternion.Euler(0f, 180f, 0f));
                Yard.Bots.PeopleForTest = 2;
            });
            Add("bots: two players, a moment later", 0.3f, () =>
            {
                var bots = Yard.Bots;
                Check("B1 two players: two bots out, the third stood down (R899)", bots.Out == 2 && bots[0].isActiveAndEnabled && bots[1].isActiveAndEnabled && !bots[2].isActiveAndEnabled,
                      "out " + bots.Out + ": " + bots[0].isActiveAndEnabled + " " + bots[1].isActiveAndEnabled + " " + bots[2].isActiveAndEnabled);
                bots.PeopleForTest = 4;
            });
            Add("bots: four players", 0.3f, () =>
            {
                var bots = Yard.Bots;
                bool none = !bots[0].isActiveAndEnabled && !bots[1].isActiveAndEnabled && !bots[2].isActiveAndEnabled;
                Check("B2 four players: no bots (R899)", bots.Out == 0 && none, "out " + bots.Out);
                bots.PeopleForTest = 0;
            });
            Add("bots: alone again", 0.6f, () =>
            {
                var bots = Yard.Bots;
                float off = bots[2] != null ? Flat(bots[2].Hips.position - L.BotHomes[2]).magnitude : 99f;
                Check("B3 alone again: all three back, the third at its home (R899)", bots.Out == 3 && bots[2].isActiveAndEnabled && off < 2.5f,
                      "out " + bots.Out + ", bot 3 " + F(off) + " m from its home");
                // R900: the chess board and the keyboard are no place for the bots.
                var piano = Yard.Piano;
                bool homesClear = L.BotHomes.All(h => !bots.Barred(h));
                Check("Z1 the chess board and the keyboard are barred to the bots, their homes are not (R900)",
                      bots.Barred(L.ChessCentre) && piano != null && bots.Barred(piano.KeyCentre(0)) && bots.Barred(piano.KeyCentre(24))
                      && bots.Barred(YardPiano.PadCentre(0)) && homesClear, "homes clear " + homesClear);
                // Dropped on the board (as an eagle may): it walks off by itself.
                bots.PinForTest(0, L.ChessCentre + new Vector3(1.8f, 0.6f, 1.8f), 0f, 0.05f);
            });
            Add("bots: one on the chess board", 5f, () =>
            {
                var bots = Yard.Bots;
                var hips = bots[0].Hips.position;
                Check("Z2 a bot left on the chess board walks off it (R900)", !bots.Barred(hips), "bot 1 hips " + V(hips));
                int bad = bots.BarredPicksForTest(hips, 60);
                Check("Z3 from beside the board, no spot a bot picks lies on the board or the keyboard (R900)", bad == 0, bad + " of 60 picks barred");
                BeginSample();
            });
            Add("load: four pawns", 4f, () =>
            {
                baselineMs = SampleMs();
                Log("INFO  4 pawns (the player and 3 bots): " + F(baselineMs) + " ms a frame in the Editor, physics " + F(1f / Time.fixedDeltaTime) + " Hz");
                // Eight more pawns walking about the main floor: 12 in all.
                var prefab = Spawner != null ? Spawner.CharacterPrefab : null;
                for (int i = 0; prefab != null && i < 8; i++)
                {
                    var at = new Vector3(-9f + 3f * (i % 4), 0.5f, 3f + 4f * (i / 4));
                    var go = Object.Instantiate(prefab, at, Quaternion.Euler(0f, 45f * i, 0f));
                    go.name = "Load pawn " + (i + 1);
                    loadPawns.Add(go);
                    var driver = go.GetComponentInChildren<RagdollDriver>();
                    if (driver == null) continue;
                    driver.Pawn.IsSelf = false;
                    driver.Teleport(at, Quaternion.Euler(0f, 45f * i, 0f));
                }
            });
            Add("load: twelve pawns standing up", 1.5f, () =>
            {
                for (int i = 0; i < loadPawns.Count; i++)
                {
                    var driver = loadPawns[i] != null ? loadPawns[i].GetComponentInChildren<RagdollDriver>() : null;
                    if (driver == null) continue;
                    var way = Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward;
                    driver.SetCommand(new CharacterCommand { Move = way * 0.7f, Aim = way, Sprint = i % 3 == 0 });
                }
                BeginSample();
            });
            Add("load: twelve pawns", 4f, () =>
            {
                double ms = SampleMs();
                int pawns = RagdollPawn.All.Count(p => p != null && p.isActiveAndEnabled);
                Log("INFO  " + pawns + " pawns: " + F(ms) + " ms a frame in the Editor (4 pawns " + F(baselineMs) + " ms, x" + F(ms / Math.Max(0.01, baselineMs)) + ")");
                Check("PF1 twelve pawns at once run (R899: under 50 ms a frame in the batch Editor; the player build is not measured here)",
                      pawns >= 12 && ms < 50.0, pawns + " pawns, " + F(ms) + " ms");
                foreach (var go in loadPawns) if (go != null) Object.Destroy(go);
                loadPawns.Clear();
            });
            Add("load: gone again", 0.5f, () => { });
        }

        static void Tick()
        {
            if (stopping) return;
            double now = EditorApplication.timeSinceStartup;
            if (watchFlight)
            {
                var e = Eagle(0);
                if (e != null && e.Now == YardEagle.Mode.Flying)
                {
                    lowest = Mathf.Min(lowest, e.Position.y);
                    highest = Mathf.Max(highest, e.Position.y);
                    clearanceWorst = Mathf.Min(clearanceWorst, e.HeightAboveFloor);
                }
                // R874: the take-off, the landing and the settling, a picture of each the first time it is seen.
                if (e != null)
                {
                    if (e.Now == YardEagle.Mode.Boarding && e.BoardShare > 0.4f && !shotBoard) { shotBoard = true; Shot("05a_boarding", e); }
                    if (e.Now == YardEagle.Mode.TakeOff && !shotCrouch) { shotCrouch = true; Shot("05_crouch", e); }
                    if (e.Now == YardEagle.Mode.Flying && shotCrouch && !shotLeap) { shotLeap = true; Shot("06_leap_done", e); }
                    if (e.Now == YardEagle.Mode.Landing && !shotLanding) { shotLanding = true; Shot("20_landing", e); }
                    if (e.Settling && shotLanding && !shotSettle) { shotSettle = true; Shot("21_settling", e); }
                    rimWorst = Mathf.Max(rimWorst, e.Position.z);
                }
            }
            if (now - beganAt > RuntimeLimit) { Log("FAIL: ran out of time"); failures.Add("time"); Finish(); return; }
            if (now < waitUntil) return;
            if (steps.Count == 0) { Finish(); return; }
            var head = steps.Peek();
            if (head.until != null && now < untilDeadline)
            {
                bool ready;
                try { ready = head.until(); } catch (Exception) { ready = false; }
                if (!ready) return;
            }
            var step = steps.Dequeue();
            try { step.act(); }
            catch (Exception e)
            {
                Log("FAIL  step " + step.name + ": " + e.GetType().Name + ": " + e.Message);
                failures.Add(step.name);
                Finish();
                return;
            }
            waitUntil = now + (steps.Count > 0 ? steps.Peek().wait : 0f);
            untilDeadline = waitUntil + (steps.Count > 0 ? steps.Peek().timeout : 0f);
        }

        // The eagle from ahead and beside it (R874's motions).
        static void Shot(string name, YardEagle e) =>
            Picture(name, e.Position + Quaternion.Euler(0f, e.Heading, 0f) * new Vector3(3.3f, 0.9f, 3.6f), e.Position, 50f);

        static void Picture(string name, Vector3 eye, Vector3 target, float size, bool flat = false)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-yardNoCapture") >= 0) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Log("NOT RUN: picture " + name + " (no graphics device)"); return; }
            const int width = 1280, height = 720;
            captureCamera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, flat ? Vector3.forward : Vector3.up));
            captureCamera.orthographic = flat;
            if (flat) captureCamera.orthographicSize = size;
            else captureCamera.fieldOfView = size;
            captureCamera.aspect = (float)width / height;
            var main = Camera.main;
            if (main != null) { captureCamera.clearFlags = main.clearFlags; captureCamera.backgroundColor = main.backgroundColor; }
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    if (!RenderPipeline.SupportsRenderRequest(captureCamera, request)) { Log("NOT RUN: picture " + name + " (render request unsupported)"); return; }
                    RenderPipeline.SubmitRenderRequest(captureCamera, request);
                }
                else { captureCamera.targetTexture = texture; captureCamera.Render(); captureCamera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                Log("      picture " + name + ".png");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release(); Object.DestroyImmediate(texture);
            }
        }

        static void Finish()
        {
            foreach (var e in errors) Log("ERROR logged in Play: " + e.Split('\n')[0]);
            Check("P9 errors logged in Play", errors.Count == 0, errors.Count.ToString());
            // N10 - N11 draw a rider on its eagle on a PC that does not simulate the yard (its pawns are kinematic puppets).
            Check("P10 no velocity given to a kinematic body in Play (R983: the drawn rider)", kinematicWarnings == 0, kinematicWarnings + " warnings");
            if (coachFlagSet)
            {
                // R969: after the rides, the lesson is not shown again on this PC (the next ride starts without it).
                Check("C2 the flying lesson is shown on the first ride only: remembered once it was flown", !YardFlightCoach.AlwaysShow
                      && GameSettings.Bool(YardFlightCoach.DoneKey, false), "always " + YardFlightCoach.AlwaysShow + ", done " + GameSettings.Bool(YardFlightCoach.DoneKey, false));
                if (coachFlagHad) GameSettings.SetBool(YardFlightCoach.DoneKey, coachFlagWas);
                coachFlagSet = false;
            }
            int bad = failures.Count + SessionState.GetInt(EditBadKey, 0);
            Log("");
            Log("Practice yard result: " + (bad == 0 ? "PASS" : "FAIL (" + bad + ")"));
            stopping = true;
            watchFlight = false;
            Application.logMessageReceived -= OnLog;
            EditorApplication.update -= Tick;
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetInt(CodeKey, bad == 0 ? 0 : 1);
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
