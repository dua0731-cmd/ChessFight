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
    /// saved as Logs/SkillWindow/tree_N.png - the pawn under "최종 후보"; the rook with a card's panel and its clip
    /// playing; three slots and every piece's skills with another panel. Run from the command line (not batch mode: the
    /// window is IMGUI and is only drawn into a game view): -executeMethod
    /// ChessFight.RagdollLab.Editor.PawnRushSkillWindowShot.Run. Entering Play reloads the scripts, so the run is kept in
    /// SessionState and picked up again after the reload.
    /// </summary>
    [InitializeOnLoad]
    public static class PawnRushSkillWindowShot
    {
        const string Scene = "Assets/Scenes/SkillTest/PawnRush_SkillTest/PawnRush_SkillTest.unity";
        const string Key = "ChessFight.SkillWindowShot";
        static int frame;

        static PawnRushSkillWindowShot()
        {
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

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            frame++;
            var w = Object.FindFirstObjectByType<PawnRushSkillWindow>();
            if (w == null) return;
            if (frame == 120 && !w.Open)
            {
                // As a player who is not the room's manager sees it in the skill test (the piece cheat theirs, the options not).
                w.MyPiece = () => PieceKind.Pawn;
                w.Manager = () => false;
                w.Toggle();
                w.ShotPick(0, false);
            }
            if (frame == 200) Shot(1);
            if (frame == 210)
            {
                w.ShotPick(3, false);
                w.ShotHover = PawnRushSkillIds.Giant;
            }
            if (frame == 290) Shot(2);
            if (frame == 300)
            {
                if (w.Skills != null) w.Skills.loadout.Apply(PawnRushLoadout.OpSlots, 3);
                w.ShotPick(2, true);
                w.ShotHover = PawnRushSkillIds.PinBeam;
            }
            if (frame == 380) Shot(3);
            if (frame == 460)
            {
                if (w.Skills != null) w.Skills.loadout.Apply(PawnRushLoadout.OpSlots, 2);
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
