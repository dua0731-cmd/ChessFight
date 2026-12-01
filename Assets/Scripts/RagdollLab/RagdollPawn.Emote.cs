using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The emote keys in the game (R967; Docs/Project/EMOTES.md). A press of Ctrl+n (PawnInput.emote = n, EmoteSlots)
    /// asks the piece's emote in that slot - the confirmed five of the pawn, rook, bishop, knight and queen (the king has
    /// none yet). Only the PC that simulates the pawn decides (offline this one, online the host, the practice yard's PC
    /// that runs it): standing on the ground, not busy, not just after another one. Then it raises one skill moment
    /// (SkillFxKind.Emote: by the pawn, at the floor under it, dir its facing, count the piece and the emote), and every
    /// screen plays the emote from that moment (GameEmotes): here at once, a match's other PCs as the host's moments are
    /// played back to them with the bodies, the practice yard's as it passes the moment on (YardNet). The emote only
    /// draws - the physics pawn under it stands as it is (EMOTES §3.4) - and ends on every screen as the pawn moves, is
    /// knocked, grabbed or uses a skill (EMOTES §5.3, GameEmotes).
    ///
    /// The old pose emotes of the skill network test (arms, chest and head held for two seconds, the slots 1 and 2 of
    /// five pieces, PieceEmotes) are gone with this: their wheel, names and poses were what EMOTES §8 retired.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>The least time between two emotes of one pawn (EMOTES §5.4: no rattling a sound off).</summary>
        const float EmoteCooldown = 1f;

        float emoteLockout;

        /// <summary>Emotes this pawn has started (the loopback test's checks).</summary>
        public int EmotesPlayed { get; private set; }

        bool EmoteCanStart =>
            State == PawnState.Active && Grounded && !Climbing && !Floating && !Diving && rope == null && !Squashed && !Staggered
            && skillStage == SkillStage.None && !Grabbing && !BeingHeld
            && !input.grab && !input.jump && !input.shove && input.move.sqrMagnitude < 0.04f;

        /// <summary>Plays the piece's emote in this key's slot (Ctrl+<paramref name="slot"/>). False for a slot with no
        /// emote, a piece without emotes, a pawn that is busy or emoted a moment ago, or a copy of the pawn that another
        /// machine simulates (that one asks its host instead).</summary>
        public bool PlayEmote(int slot)
        {
            int emote = EmoteSlots.EmoteOf(slot);
            if (NetworkPuppet || emote < 0 || !EmoteSlots.HasEmotes(piece) || emoteLockout > 0f || !EmoteCanStart) return false;
            emoteLockout = EmoteCooldown;
            EmotesPlayed++;
            RaiseSkillFx(new SkillFxEvent
            {
                kind = SkillFxKind.Emote, by = this, at = GameEmotes.GroundUnder(this), dir = Facing,
                count = EmoteSlots.Pack(piece, emote),
            });
            return true;
        }

        void UpdateEmote(float dt) => emoteLockout -= dt;

        /// <summary>No pose of its own any more: the emote draws its own model over the standing body (GameEmotes).</summary>
        void EmotePose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head) { }
    }
}
