using System;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The person's input for a seat (-botSeat, 2026-12-14): what SteamPawnRushLink.ReadLocalInput does for the host's own
    // pawn, copied here (bot files only): the game's key source (MoveInputSources, the saved key settings), the move
    // against the orbit camera, the aim along the camera, F's press as the skill, Ctrl+1.. emotes and C's tease; nothing
    // while the window is not in front, the chat or the menu holds the keys, or the camera flies free (F4).
    // With -botSeatScript a scripted source stands in for the keyboard and goes through the same path (a headless check).
    public sealed class SeatPlayer
    {
        readonly IMoveInputSource source;
        readonly ScriptedSeatSource script;
        public OrbitCamera Orbit;
        bool useWasDown;

        public MoveIntent Intent;      // the source's last read (the raw keys, in the camera's frame)
        public bool Blocked;

        public bool Scripted => script != null;

        public SeatPlayer(string scriptName, int seed)
        {
            if (!string.IsNullOrEmpty(scriptName)) source = script = new ScriptedSeatSource(scriptName, seed);
            else source = MoveInputSources.Create();
            source.Enable();
        }

        public void Dispose() => source.Disable();

        // The script's view of the world this frame (where to head, who is near): the runner fills it before Read.
        public ScriptedSeatSource Script => script;

        public PawnInput Read()
        {
            Intent = source.Read();
            // (the game's own gate, NetworkRuntime.InputBlocked without the loading screen, and the focus; the scripted
            // source plays whether the window is in front or not, as the game's AutoPilot does)
            Blocked = ChatBox.KeysHeld || GameMenu.IsOpen || (!Scripted && !Application.isFocused) || (Orbit != null && Orbit.FreeFly);
            bool use = !Blocked && Intent.Interact;
            bool skill = use && !useWasDown;
            useWasDown = use;
            if (Blocked) return default;
            Vector3 move = Orbit != null ? Orbit.FlatRight * Intent.Move.x + Orbit.FlatForward * Intent.Move.y
                                         : new Vector3(Intent.Move.x, 0f, Intent.Move.y);
            var input = new PawnInput
            {
                move = Vector3.ClampMagnitude(move, 1f),
                aim = Orbit != null ? Orbit.AimForward : Vector3.forward,
                jump = Intent.Jump, shove = Intent.Shove, shoveHeld = Intent.ShoveHeld, grab = Intent.Grab,
                sprint = Intent.Sprint, ability = Intent.Ability, ability2 = Intent.Ability2, ability3 = Intent.Ability3, skill = skill,
                emote = Intent.Emote, reel = Intent.Reel,
                skillHeld = use, abilityHeld = Intent.AbilityHeld, ability3Held = Intent.Ability3Held,
            };
            if (Intent.Emote == 0) input.emote = PawnRushTease.AskFor(Intent.Tease && CourseSkills.SkillTree);
            return input;
        }
    }

    // A stand-in for the keyboard (-botSeatScript route): a player who walks the route the runner gives, sprints, hops
    // now and then, dives at an opponent close in front and jumps when it has not moved for a while. It speaks in keys:
    // a camera-frame move, edges and holds, as LegacyMoveInputSource does; nothing else of the pawn is touched.
    public sealed class ScriptedSeatSource : IMoveInputSource
    {
        public readonly string Name;
        readonly System.Random rng;

        // Filled by the runner each frame (world frame).
        public Vector3 Target, Hips;
        public Vector3 CamForward = Vector3.forward, CamRight = Vector3.right;
        public bool Grounded;
        public Vector3 Opponent;      // nearest active opponent's hips, or a far point
        public float Now;

        float nextHop, nextDive, stillSince = -1f;
        Vector3 stillAt;

        public ScriptedSeatSource(string name, int seed)
        {
            Name = name;
            rng = new System.Random(seed * 131 + 7);
        }

        public string DisplayName => "scripted seat (" + Name + ")";
        public void Enable() { }
        public void Disable() { }

        public MoveIntent Read()
        {
            var intent = new MoveIntent();
            var to = Target - Hips;
            to.y = 0f;
            if (to.sqrMagnitude > .04f)
            {
                to.Normalize();
                intent.Move = new Vector2(Vector3.Dot(to, CamRight), Vector3.Dot(to, CamForward));
                if (intent.Move.sqrMagnitude > 1f) intent.Move.Normalize();
            }
            intent.Sprint = true;
            // a hop every 2-4 s, and at once after 1.5 s without moving
            if ((Hips - stillAt).sqrMagnitude > .25f) { stillAt = Hips; stillSince = Now; }
            bool stuck = stillSince >= 0f && Now - stillSince > 1.5f;
            if (Grounded && (Now >= nextHop || stuck))
            {
                intent.Jump = true;
                nextHop = Now + 2f + 2f * (float)rng.NextDouble();
                if (stuck) stillSince = Now;
            }
            // a dive at an opponent within 2.4 m in front, at most every 3 s
            var opp = Opponent - Hips;
            opp.y = 0f;
            if (Grounded && Now >= nextDive && opp.magnitude < 2.4f && opp.magnitude > .3f)
            {
                intent.Move = new Vector2(Vector3.Dot(opp.normalized, CamRight), Vector3.Dot(opp.normalized, CamForward));
                intent.Shove = true;
                nextDive = Now + 3f;
            }
            return intent;
        }
    }
}
