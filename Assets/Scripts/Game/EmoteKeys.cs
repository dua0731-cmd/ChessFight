using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// The emote keys (R967): Ctrl held and a number, Ctrl+1 .. Ctrl+<see cref="CourtInventory.Buttons"/> (the number row or
    /// the keypad), like League of Legends' Ctrl+1 .. 4. <see cref="Pressed"/> is read where the pawn's other keys are
    /// (LegacyMoveInputSource into MoveIntent.Emote), and says nothing while the keys or the mouse belong to something
    /// else: the chat or a name being typed, the menu, the settings, or any screen that takes the mouse - the skill tree
    /// (F2), the promotion choice, the match sheet (all of them raise GameSettings.PointerTaken).
    ///
    /// Every key of the game that reads a bare number skips it while Ctrl is held (<see cref="CtrlHeld"/>): the section
    /// test's 1 .. 0, the promotion choice's 1 .. 4, the map test's pieces, the lab's slots - so Ctrl+1 is an emote and
    /// nothing else.
    ///
    /// In the Unity editor the window menu has Ctrl+1 .. Ctrl+9 (the Scene view, the Inspector …), which would take the
    /// key away from the Game view in Play mode: the editor's PlayModeEmoteKeys catches them there first and hands them
    /// on through <see cref="EditorPress"/>.
    /// </summary>
    public static class EmoteKeys
    {
        /// <summary>The last frame anything asked for the emote keys: a game that plays emotes is running (EmoteWheel).</summary>
        public static int AskedFrame { get; private set; } = -10;

        static int editorSlot, editorFrame = -1;

        /// <summary>Either Ctrl key is down.</summary>
        public static bool CtrlHeld
        {
            get
            {
                try { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); }
                catch (InvalidOperationException) { return false; }
            }
        }

        /// <summary>The keys and the mouse belong to something on screen now (no emote is read).</summary>
        public static bool Blocked =>
            ChatBox.KeysHeld || GameMenu.IsOpen || SettingsWindow.IsOpen || NameScreen.Showing || NameChange.Showing
            || GameSettings.PointerTaken;

        /// <summary>The emote put on the pressed key in 꾸미기 (its piece's own slot, 1 .. 5), 0 for no key or an empty one. Every call in
        /// one frame gets the same answer (several readers may ask: the spawner, the practice yard, a match's link).</summary>
        public static int Pressed()
        {
            AskedFrame = Time.frameCount;
            int fromEditor = Forwarded();
            if (Blocked) return 0;
            if (EmoteWheel.Picked != 0) return EmoteWheel.Picked;
            if (fromEditor != 0) return Resolve(fromEditor);
            if (!CtrlHeld) return 0;
            for (int slot = 1; slot <= CourtInventory.Buttons; slot++)
                if (LegacyKeys.Down(KeyCode.Alpha0 + slot) || LegacyKeys.Down(KeyCode.Keypad0 + slot)) return Resolve(slot);
            return 0;
        }

        // Only remap this player's input. Host requests, recordings, AI and the original
        // animation/effect players all keep the original 1..5 native slot numbers.
        public static System.Func<PieceKind> PlayerPiece;
        /// <summary>This PC's player has a piece in the game now (R1220).</summary>
        public static System.Func<bool> PlayerHere;
        public static int Resolve(int key) => CourtCloset.NativeKey(PlayerPiece?.Invoke() ?? PieceKind.Pawn, key);

        /// <summary>The editor's Ctrl+number in Play mode (PlayModeEmoteKeys), given to the game in the next frame that
        /// reads the keys, and in that frame only.</summary>
        public static void EditorPress(int slot)
        {
            if (!EmoteSlots.IsValid(slot)) return;
            editorSlot = slot;
            editorFrame = -1;
        }

        static int Forwarded()
        {
            if (editorSlot == 0) return 0;
            if (editorFrame < 0) editorFrame = Time.frameCount;
            if (Time.frameCount == editorFrame) return editorSlot;
            editorSlot = 0;
            return 0;
        }
    }
}
