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
    /// </summary>
    [InitializeOnLoad]
    public static class PawnRushSkillWindowShot
    {
        const string Scene = "Assets/Scenes/SkillTest/PawnRush_SkillTest/PawnRush_SkillTest.unity";
        const string Key = "ChessFight.SkillWindowShot";
        const string BarScene = "Assets/Scenes/PracticeYard.unity", BarKey = "ChessFight.SkillBarShot";
        static int frame;

        static PawnRushSkillWindowShot()
        {
            if (SessionState.GetBool(BarKey, false)) EditorApplication.update += TickBar;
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
