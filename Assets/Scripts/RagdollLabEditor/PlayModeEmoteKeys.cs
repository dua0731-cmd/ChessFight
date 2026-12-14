using System;
using ChessFight.Game;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R967: the game's emote keys, Ctrl+1 .. Ctrl+5 (EmoteKeys), in the Unity editor. The editor's window menu has the same
    /// keys (Ctrl+1 the Scene view, Ctrl+3 the Inspector, Ctrl+4 the Hierarchy, Ctrl+5 the Project window), and a key
    /// with Ctrl reaches the shortcuts even while the Game view plays - Ctrl+1 would bring the Scene view to the front
    /// instead of an emote. While the editor plays and the Game view has the keyboard, these shortcuts of a context of
    /// their own come first and hand the number to the game (EmoteKeys.EditorPress). Anywhere else - not playing, or
    /// another window in front - the window menu's keys work as before. A build has no editor: the game reads its keys
    /// itself. They can be changed or turned off under Edit > Shortcuts, "ChessFight".
    /// </summary>
    [InitializeOnLoad]
    static class PlayModeEmoteKeys
    {
        /// <summary>Active while the editor plays and the Game view is the focused window.</summary>
        internal sealed class GameViewPlaying : IShortcutContext
        {
            public bool active => EditorApplication.isPlaying && GameViewFocused();
        }

        static readonly GameViewPlaying Context = new GameViewPlaying();
        static readonly Type GameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");

        static PlayModeEmoteKeys() => ShortcutManager.RegisterContext(Context);

        static bool GameViewFocused()
        {
            var window = EditorWindow.focusedWindow;
            return window != null && GameView != null && GameView.IsInstanceOfType(window);
        }

        const string Group = "ChessFight/Emote ";

        [Shortcut(Group + "1 (Play mode, Game view)", typeof(GameViewPlaying), KeyCode.Alpha1, ShortcutModifiers.Action)]
        static void Emote1() => EmoteKeys.EditorPress(1);

        [Shortcut(Group + "2 (Play mode, Game view)", typeof(GameViewPlaying), KeyCode.Alpha2, ShortcutModifiers.Action)]
        static void Emote2() => EmoteKeys.EditorPress(2);

        [Shortcut(Group + "3 (Play mode, Game view)", typeof(GameViewPlaying), KeyCode.Alpha3, ShortcutModifiers.Action)]
        static void Emote3() => EmoteKeys.EditorPress(3);

        [Shortcut(Group + "4 (Play mode, Game view)", typeof(GameViewPlaying), KeyCode.Alpha4, ShortcutModifiers.Action)]
        static void Emote4() => EmoteKeys.EditorPress(4);

        [Shortcut(Group + "5 (Play mode, Game view)", typeof(GameViewPlaying), KeyCode.Alpha5, ShortcutModifiers.Action)]
        static void Emote5() => EmoteKeys.EditorPress(5);
    }
}
