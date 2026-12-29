using System.IO;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// Pictures of the developers' skill tree (K) for the user to look at (2026-11-27: "스킬트리 ui 어떻게 생겼는지
    /// 보여줄래?", then the layout from the user's sketch): the skill test scene in Play, the window opened, the game view
    /// saved as Logs/SkillWindow/tree_N.png - since R965 as the room's manager on the game's loadout: the pawn under "1차
    /// 확정"; the knight with its jump-and-stomp's panel and its clip playing; the unlock timing's pawn of three and every
    /// piece's confirmed skills with the diagonal hit's panel; since R1158 the same as a
    /// player of the black team (its own pictures). Run from the command line (not batch mode: the
    /// window is IMGUI and is only drawn into a game view): -executeMethod
    /// ChessFight.RagdollLab.Editor.PawnRushSkillWindowShot.Run. Entering Play reloads the scripts, so the run is kept in
    /// SessionState and picked up again after the reload.
    /// RunBar (R1158): the match's own skill bar (PawnRushSkillBar, drawn alike in a match and in the practice yard) in the
    /// practice yard, of a white and of a black player: bar_0, bar_1.
    /// RunBed (R1227): the same bar in the skill test scene, each piece white then black: bed_&lt;piece&gt;_&lt;team&gt;.
    /// RunPrompts (R1227): the keys either side of the piece (PawnRushSkillPrompts) in the skill test scene, each skill in the middle
    /// of itself: prompt_&lt;what&gt;_&lt;seconds in&gt;.
    /// </summary>
    [InitializeOnLoad]
    public static class PawnRushSkillWindowShot
    {
        const string Scene = "Assets/Scenes/SkillTest/PawnRush_SkillTest/PawnRush_SkillTest.unity";
        const string Key = "ChessFight.SkillWindowShot";
        const string BarScene = "Assets/Scenes/PracticeYard.unity", BarKey = "ChessFight.SkillBarShot", BedKey = "ChessFight.SkillBedShot", PromptKey = "ChessFight.SkillPromptShot";
        static int frame;

        static PawnRushSkillWindowShot()
        {
            if (SessionState.GetBool(BarKey, false)) EditorApplication.update += TickBar;
            if (SessionState.GetBool(BedKey, false)) EditorApplication.update += TickBed;
            if (SessionState.GetBool(PromptKey, false)) EditorApplication.update += TickPrompts;
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            Directory.CreateDirectory("Logs/SkillWindow");
            EditorSceneManager.OpenScene(Scene);
            SessionState.SetBool(Key, true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        public static void RunBar()
        {
            Directory.CreateDirectory("Logs/SkillWindow");
            EditorSceneManager.OpenScene(BarScene);
            SessionState.SetBool(BarKey, true);
            EditorApplication.isPlaying = true;
        }

        public static void RunBed()
        {
            Directory.CreateDirectory("Logs/SkillWindow");
            EditorSceneManager.OpenScene(Scene);
            SessionState.SetBool(BedKey, true);
            EditorApplication.isPlaying = true;
        }

        public static void RunPrompts()
        {
            Directory.CreateDirectory("Logs/SkillWindow");
            EditorSceneManager.OpenScene(Scene);
            SessionState.SetBool(PromptKey, true);
            EditorApplication.isPlaying = true;
        }

        // What, its piece and slot, the keys pressed (PawnRushSkillProbe.Perform), where the enemy stands, when to look (s).
        static readonly (string what, PieceKind piece, int slot, string script, Vector2 enemy, float[] at)[] Prompts =
        {
            ("strong", PieceKind.Rook, 0, "w0.5 k w0.8 g+ w0.6 g- w1", new Vector2(0.2f, 1.3f), new[] { 1.15f, 2.2f }),
            ("rope", PieceKind.Bishop, 0, "w0.5 k w0.8 c w2", new Vector2(0f, 3.5f), new[] { 1f, 1.9f, 2.3f }),
            ("stomp", PieceKind.Knight, 0, "w0.5 k w1.5", new Vector2(0f, 5f), new[] { 0.95f, 1.25f }),
            ("none", PieceKind.Queen, 1, "w0.5 k w1", new Vector2(0f, 2f), new[] { 0.8f, 1.1f }),
            ("wall", PieceKind.Rook, 1, "w0.5 k w0.5 m-1,0 w0.15 m- w1", new Vector2(3f, 6f), new[] { 0.9f, 1.5f }),
        };
        static int promptAt = -1, promptShot;
        static float promptFrom = -1f;

        static void TickPrompts()
        {
            if (!EditorApplication.isPlaying) return;
            var game = Object.FindFirstObjectByType<LabGame>();
            if (game == null || game.LocalPawn == null || ++frame < 180) return;
            bool idle = PawnRushSkillProbe.Status == "idle" || PawnRushSkillProbe.Status.StartsWith("done");
            if (promptAt >= 0 && promptAt < Prompts.Length)
            {
                var p = Prompts[promptAt];
                if (promptFrom < 0f && PawnRushSkillProbe.Staged && !idle) promptFrom = Time.time;
                if (promptFrom >= 0f && promptShot < p.at.Length && Time.time - promptFrom >= p.at[promptShot])
                {
                    ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Logs/SkillWindow/prompt_{p.what}_{promptShot}.png"));
                    Debug.Log($"[SkillWindowShot] prompt_{p.what}_{promptShot} at {Time.time - promptFrom:0.00} s: skill {game.LocalPawn.ActiveSkill}, {game.LocalPawn.PlanPhaseNow}, note {game.LocalPawn.PlanNote}");
                    promptShot++;
                }
            }
            if (!idle || (promptAt >= 0 && promptFrom < 0f)) return;
            if (++promptAt >= Prompts.Length)
            {
                EditorApplication.update -= TickPrompts;
                SessionState.SetBool(PromptKey, false);
                EditorApplication.Exit(0);
                return;
            }
            game.SuppressInput = true;
            var next = Prompts[promptAt];
            promptShot = 0;
            promptFrom = -1f;
            PawnRushSkillProbe.Perform(next.piece, next.slot, next.script, LabLayout.SpawnP1, Vector3.forward, new[] { next.enemy }, 1f);
        }

        static readonly PieceKind[] BedPieces = { PieceKind.Pawn, PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen };

        static void TickBed()
        {
            if (!EditorApplication.isPlaying) return;
            var me = Object.FindFirstObjectByType<LabGame>()?.LocalPawn;
            if (me == null) return;
            frame++;
            int step = frame / 90 - 2;
            if (step < 0) return;
            if (step >= BedPieces.Length * 2)
            {
                EditorApplication.update -= TickBed;
                SessionState.SetBool(BedKey, false);
                EditorApplication.Exit(0);
                return;
            }
            var kind = BedPieces[step / 2];
            int team = step % 2 == 0 ? ChessFight.Gameplay.Teams.White : ChessFight.Gameplay.Teams.Black;
            if (frame % 90 == 0)
            {
                me.Team = team;
                me.SetPiece(kind);
                me.ResetSkill();
            }
            if (frame % 90 != 60) return;
            ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Logs/SkillWindow/bed_{kind}_{team}.png"));
            Debug.Log($"[SkillWindowShot] bed_{kind}_{team}: F {PawnRushSkillBook.Name(me.SlotSkill(0))}, E {PawnRushSkillBook.Name(me.SlotSkill(1))}");
        }

        static void TickBar()
        {
            if (!EditorApplication.isPlaying) return;
            frame++;
            int step = frame / 150 - 3;   // (the yard gets 450 updates to stand)
            if (step < 0) return;
            if (step > 1)
            {
                EditorApplication.update -= TickBar;
                SessionState.SetBool(BarKey, false);
                EditorApplication.Exit(0);
                return;
            }
            foreach (var pawn in Object.FindObjectsByType<RagdollPawn>(FindObjectsSortMode.None))
                pawn.Team = step == 0 ? ChessFight.Gameplay.Teams.White : ChessFight.Gameplay.Teams.Black;
            if (frame % 150 != 100) return;
            ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Logs/SkillWindow/bar_{step}.png"));
            Debug.Log($"[SkillWindowShot] bar_{step}");
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            frame++;
            var w = Object.FindFirstObjectByType<PawnRushSkillWindow>();
            if (w == null) return;
            if (frame == 120 && !w.Open)
            {
                // R965: as the room's manager sees it (the only one who opens it), on the game's loadout - the "1차 확정" tab
                // first, the pawn picked.
                w.MyPiece = () => PieceKind.Pawn;
                w.Manager = () => true;
                if (w.Skills != null) w.Skills.loadout.CopyFrom(PawnRushLoadout.GameDefault());
                w.Toggle();
                w.ShotPick(0, false);
            }
            if (frame == 200) Shot(1);
            if (frame == 210)
            {
                // The knight, the panel of its jump-and-stomp (the non-target one).
                w.ShotPick(1, false);
                w.ShotHover = PawnRushSkillIds.JumpStomp;
            }
            if (frame == 290) Shot(2);
            if (frame == 300)
            {
                // The unlock timing's pawn of three, every piece's confirmed skills, the diagonal hit's panel.
                if (w.Skills != null) w.Skills.loadout.Apply(PawnRushLoadout.OpUnlock, PawnRushLoadout.UnlockPawnThree);
                w.ShotPick(0, true);
                w.ShotHover = PawnRushSkillIds.DiagHit;
            }
            if (frame == 380) Shot(3);
            var me = Object.FindFirstObjectByType<LabGame>()?.LocalPawn;
            if (frame == 390 && me != null)
            {
                me.Team = ChessFight.Gameplay.Teams.Black;
                w.ShotHover = 0;
            }
            if (frame == 460) Shot(4);
            if (frame == 500)
            {
                if (w.Skills != null) w.Skills.loadout.CopyFrom(PawnRushLoadout.GameDefault());
                EditorApplication.update -= Tick;
                SessionState.SetBool(Key, false);
                EditorApplication.Exit(0);
            }
        }

        static void Shot(int n)
        {
            ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Logs/SkillWindow/tree_{n}.png"));
            Debug.Log($"[SkillWindowShot] tree_{n}");
        }
    }
}
