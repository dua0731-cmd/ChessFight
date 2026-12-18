using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The emote keys in the game (R967; Docs/Project/EMOTES.md). A press of Ctrl+n (PawnInput.emote = n, EmoteSlots)
    /// asks the piece's emote in that slot - the confirmed five of the pawn, rook, bishop, knight and queen (the king has
    /// none yet). Only the PC that simulates the pawn decides (offline this one, online the host, the practice yard's PC
    /// that runs it): standing on the ground and not busy (R981: as often as the key is pressed). Then it raises one skill moment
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
        // R981 (the user: "감정표현은 실행할 때마다 출력되어야 해. '리그오브레전드'처럼 감정표현 딜레이 없애줘"): no wait between
        // two emotes any more (R967 had one second) - every press starts its emote again from the beginning, the same one
        // or another, as League of Legends' emotes do.

        /// <summary>Emotes this pawn has started (the loopback test's checks).</summary>
        public int EmotesPlayed { get; private set; }

        bool EmoteCanStart =>
            State == PawnState.Active && Grounded && !Climbing && !Floating && !Diving && rope == null && !Squashed && !Staggered
            && skillStage == SkillStage.None && !Grabbing && !BeingHeld
            && !input.grab && !input.jump && !input.shove && input.move.sqrMagnitude < 0.04f;

        /// <summary>Plays the piece's emote in this key's slot (Ctrl+<paramref name="slot"/>). False for a slot with no
        /// emote, a piece without emotes, a pawn that is busy, or a copy of the pawn that another machine simulates (that
        /// one asks its host instead). An emote playing is no hindrance: the new one starts over it (GameEmotes.Show).</summary>
        public bool PlayEmote(int slot)
        {
            if (!NetworkPuppet) RaiseEmoteAsked(slot);   // R1116: the play recorder counts emotes here (RagdollPawn.Record.cs)
            // 12-05, the tease loop (RagdollPawn.Tease.cs): the tease key's ask (C), and an emote key while the whole-body
            // emote cannot start (on the move, in the air, down), put a short picture over the head instead. Both say no
            // outside a Pawn Rush round and with the loop off, as before.
            if (slot == ChessFight.Game.PawnRushTease.Ask) return PlayTease();
            int emote = EmoteSlots.EmoteOf(slot);
            if (NetworkPuppet || emote < 0 || !EmoteSlots.HasEmotes(piece)) return false;
            if (!EmoteCanStart) return PlaySticker(emote);
            EmotesPlayed++;
            RaiseSkillFx(new SkillFxEvent
            {
                kind = SkillFxKind.Emote, by = this, at = GameEmotes.GroundUnder(this), dir = Facing,
                count = EmoteSlots.Pack(piece, emote),
            });
            return true;
        }

        /// <summary>Nothing to count down any more (R981: no wait between emotes); RagdollPawn.cs still calls it.</summary>
        void UpdateEmote(float dt) { }

        /// <summary>No pose of its own any more: the emote draws its own model over the standing body (GameEmotes).</summary>
        void EmotePose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head) { }
    }
}
