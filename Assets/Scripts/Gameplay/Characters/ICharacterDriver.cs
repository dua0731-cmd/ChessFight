using UnityEngine;

namespace ChessFight.Gameplay
{
    // One tick of intent for a playable character. Deliberately the same shape as
    // RagdollPawn.PawnInput in the ragdoll lab, so its adapter is a field-by-field
    // copy.
    public struct CharacterCommand
    {
        // WORLD space, horizontal, length 0..1. Turning stick-and-camera input into
        // a world direction is the owning client's job, done before this point:
        // the host that simulates the character cannot see that client's camera.
        public Vector3 Move;
        public bool Jump;   // Edge: true for the tick the button went down.
        public bool Shove;  // Edge.
        // The same button HELD: the pawn's grappling hook swings while it is down and
        // is thrown when it comes up (Queen of the Hill M5).
        public bool ShoveHeld;
        public bool Grab;   // Held.
        public bool Sprint; // Held: run faster while stamina lasts.

        // The piece abilities (Queen of the Hill): E is every piece's main one,
        // Q the queen's and the king's second one. Edges.
        public bool Ability;
        public bool Ability2;
        // The third skill slot's key (R, the Pawn Rush skill test's; 2026-11-27).
        public bool Ability3;
        // The slots' keys HELD (R1251, the bishop's prayer): F (a scene with the Pawn Rush skills), E, R.
        public bool SkillHeld, AbilityHeld, Ability3Held;

        // HELD, unlike the abilities. A bell or a lever reacts to the press, but en
        // passant (unhooking an enemy's grappling hook) needs it held for 0.4 s, and
        // only the held state can tell a tap from a hold. The character finds the
        // press edge itself.
        public bool Interact;

        // Edge: the piece skill key (F) in a scene that plays the Pawn Rush piece skills (CourseSkills, R125).
        // There F is not the interact key, so Interact stays off.
        public bool Skill;

        // Edge (R967): the emote key (Ctrl+1 .., Game.EmoteKeys) pressed this tick, 0 for none. The character plays the
        // piece's emote in that slot if it can (standing, not busy) - RagdollPawn.Emote.cs.
        public byte Emote;

        // The mouse wheel's notches this tick (up more than 0): only a skill that takes the wheel reads them (the bishop's rope).
        public float Reel;

        // WORLD space unit vector the player aims along: the camera's forward, pitch
        // included. The hook is thrown along it and the charges go along it. Like
        // Move, the owning client works it out from its own camera. Zero = no aim.
        public Vector3 Aim;
    }

    // The seam between a playable character and whatever drives it.
    //
    //   offline  PlaytestSpawner feeds it the local keyboard and mouse
    //   match    the host will feed it inputs received over the network
    //   bots     BotBrain-style AI will feed it commands
    //
    // A character that reads Input itself can only ever be driven by the machine
    // it runs on, so it cannot be simulated by the host or controlled by a bot.
    // Take every intent through SetCommand, and latch the edge flags until the
    // next FixedUpdate consumes them - SetCommand is called once per frame.
    public interface ICharacterDriver
    {
        void SetCommand(in CharacterCommand command);

        // What cameras follow. A ragdoll should return its hips, not its root.
        Transform FollowTarget { get; }

        // Respawns and checkpoints. `position` is the GROUND point the feet go on,
        // not the pivot: each character knows its own height (the ragdoll lab puts
        // the hips at ground + standHeight). Must clear velocities and let go of
        // everything: whatever it holds, the wall it climbs, and anyone holding it
        // (later also hooks and ropes), so a respawn out of the water is always a
        // clean start.
        void Teleport(Vector3 position, Quaternion rotation);
    }
}
