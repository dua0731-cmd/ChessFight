using System;
using UnityEngine;

namespace ChessFight.Game
{
    // What the local player is asking for this frame, before the network layer
    // turns it into an authoritative MoveInput packet.
    public struct MoveIntent
    {
        public Vector2 Move;
        public bool Jump;   // Edge triggered: true on the frame the key went down.
        // The ragdoll's other two verbs, bound to match the ragdoll lab: shove on
        // the left mouse button (pad RT), grab while the right is held (pad LT).
        // The lobby's flat motor ignores both.
        public bool Shove;  // Edge triggered.
        public bool ShoveHeld; // The same button held (the grappling hook's swing).
        public bool Grab;   // Held.
        // The Queen of the Hill verbs, also bound to match the ragdoll lab. The
        // capsule motor and the lobby ignore them.
        public bool Sprint;   // Held (left Shift).
        public bool Ability;  // Edge (E): the piece's main ability.
        // Edge: the queen's and king's second ability. R786: no key of the match feeds it any more (Q, "보조 스킬",
        // was bound in the settings but neither mode used it); the ragdoll lab reads its own keys.
        public bool Ability2;
        public bool Interact; // HELD (F): bells, levers, and en passant's 0.4 s hold.
        // Edge (R): the third skill slot's key - in the skill test only (2026-11-27), as Q is its ultimate's there
        // (LegacyMoveInputSource.SkillTestKeys). R held is still the way back when stuck (R786).
        public bool Ability3;
        // R1251: the same two keys HELD (E, and R in the skill test): the bishop prays as long as his key is down.
        public bool AbilityHeld, Ability3Held;
        // Edge (R967): the emote key pressed this frame, Ctrl+1 .. (EmoteKeys), 0 for none.
        public byte Emote;
        // Edge (12-05, the tease loop): the tease key (메롱, C; PawnRushTease.KeyPressed). A Pawn Rush round sends it as the
        // emote ask PawnRushTease.Ask (PlaytestSpawner offline, SteamPawnRushLink online); everything else ignores it.
        public bool Tease;
        // The mouse wheel's notches this frame (up more than 0), while the cursor is the game's: a skill that takes the wheel
        // (the bishop's rope) reads it, and the camera leaves it alone then (OrbitCamera.WheelTaken).
        public float Reel;
    }

    public interface IMoveInputSource
    {
        string DisplayName { get; }
        void Enable();
        void Disable();
        MoveIntent Read();
    }

    // The Input System package is optional, so its source registers itself here
    // instead of being referenced directly. Without the package the legacy
    // fallback keeps WASD working and the project still compiles.
    public static class MoveInputSources
    {
        static Func<IMoveInputSource> factory;
        public static void Register(Func<IMoveInputSource> create) => factory = create;
        public static IMoveInputSource Create()
        {
            if (factory != null)
            {
                var source = factory();
                if (source != null) return source;
            }
            return new LegacyMoveInputSource();
        }
    }

    // Currently the active path, not just a fallback: Active Input Handling is
    // "Input Manager (Old)" because enabling the Input System backend leaves
    // UI Toolkit's runtime panel without pointer or keyboard events in a project
    // that has no uGUI. See InputSystemMoveSource for the way back.
    public sealed class LegacyMoveInputSource : IMoveInputSource
    {
        /// <summary>The round is the skill test (2026-11-27, set every frame by the Pawn Rush skills): Q is the ultimate's
        /// key and R the third slot's (Ability2, Ability3). Off everywhere else, so main's keys stay as they are.</summary>
        public static bool SkillTestKeys;

        bool unavailable;
        public string DisplayName => "레거시 입력 (Input Manager)";
        public void Enable() { }
        public void Disable() { }
        public MoveIntent Read()
        {
            if (unavailable) return default;
            try
            {
                return new MoveIntent
                {
                    Move = GameSettings.Move,
                    Jump = GameSettings.Pressed(GameKey.Jump),
                    Shove = GameSettings.Pressed(GameKey.Shove),
                    ShoveHeld = GameSettings.Held(GameKey.Shove),
                    Grab = GameSettings.Held(GameKey.Grab),
                    Sprint = GameSettings.Sprint,
                    Ability = GameSettings.Pressed(GameKey.Skill),
                    Interact = GameSettings.Held(GameKey.Use),
                    Ability2 = SkillTestKeys && !ChatBox.KeysHeld && (LegacyKeys.Down(KeyCode.Q) || GamePad.Pressed(GamePad.Ultimate)),
                    Ability3 = SkillTestKeys && !ChatBox.KeysHeld && LegacyKeys.Down(KeyCode.R),
                    AbilityHeld = GameSettings.Held(GameKey.Skill),
                    Ability3Held = SkillTestKeys && !ChatBox.KeysHeld && UnityEngine.Input.GetKey(KeyCode.R),
                    Emote = (byte)EmoteKeys.Pressed(),
                    Tease = PawnRushTease.KeyPressed(),
                    Reel = Cursor.lockState == CursorLockMode.Locked ? UnityEngine.Input.mouseScrollDelta.y + GamePad.Reel : 0f,
                };
            }
            catch (InvalidOperationException)
            {
                // Active Input Handling is set to "Input System Package (New)" while
                // the package is missing. Say so once instead of throwing per frame.
                unavailable = true;
                Debug.LogError("[ChessFight] No input backend. Install com.unity.inputsystem " +
                               "(ChessFight > Setup > Install dependencies) or set Active Input Handling to Both.");
                return default;
            }
        }
    }
}

namespace ChessFight.Game
{
    // One-off keys outside the movement verbs (Esc to leave, R to respawn, any key
    // on the title). Swallows the exception thrown when the legacy manager is off,
    // so a stray key check can never break a scene.
    public static class LegacyKeys
    {
#if UNITY_EDITOR
        /// <summary>A key the capture tool presses (LobbyTabsCapture, 20_keys), down in that one frame.</summary>
        public static KeyCode Pretend;
        public static int PretendFrame = -1;
#endif
        public static bool Down(KeyCode key)
        {
#if UNITY_EDITOR
            if (key == Pretend && Time.frameCount == PretendFrame) return true;
#endif
            // R1233: the controller's Menu and B are Esc.
            if (key == KeyCode.Escape && GamePad.Escape) return true;
            try { return Input.GetKeyDown(key); }
            catch (InvalidOperationException) { return false; }
        }
        public static bool AnyDown()
        {
            try { return Input.anyKeyDown || GamePad.AnyPressed; }
            catch (InvalidOperationException) { return false; }
        }
    }
}
