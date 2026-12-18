using System;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1116 (2026-12-18, the AI-learning record request of 12-15, "AI 학습용으로 게임에 추가할 기록과 기능"): what a play
    // recorder hears from a pawn without reflection. Each is raised where the moment is decided and costs nothing with no
    // listener. Nothing in the game reads them; nothing is sent (RagdollNetProtocol unchanged).
    public partial class RagdollPawn
    {
        /// <summary>Every input handed to a pawn (SetInput), as given - before a mini-game's hold-still or jump intercept
        /// changes it. On the host every player's input passes here (the host's own too); a client's own pawn is a puppet
        /// and is not given input there.</summary>
        public static event Action<RagdollPawn, PawnInput> InputGiven;

        /// <summary>An emote key's slot asked of this pawn (PlayEmote, whether it then plays or not): a client's ask reaches
        /// the host here (not through SetInput), the host's own through SetInput's call of PlayEmote - so emotes are
        /// counted here only.</summary>
        public static event Action<RagdollPawn, int> EmoteAsked;

        /// <summary>A pawn went down (Knockdown, counted in Knockdowns): the pawn, its cause words (LastKnockdownCause), the
        /// pawn that did it when a contact knew it (a dive tackle, a body bump; else null), what else it hit (the collider's
        /// root object name for a hazard or a hard landing; else null) and whether it was in its own dive then.</summary>
        public static event Action<RagdollPawn, string, RagdollPawn, string, bool> KnockedDown;

        /// <summary>The pawn whose contact put this one down last (null when no pawn did).</summary>
        public RagdollPawn LastKnockdownBy { get; private set; }

        // Set by a contact right before it calls Knockdown, taken (and cleared) by Knockdown.
        RagdollPawn knockBy;
        string knockWhat;

        void RaiseInputGiven(PawnInput given) => InputGiven?.Invoke(this, given);

        void RaiseEmoteAsked(int slot) => EmoteAsked?.Invoke(this, slot);

        void KnockCause(RagdollPawn by, Collider what)
        {
            knockBy = by;
            knockWhat = by == null && what != null ? what.transform.root.name : null;
        }

        void RaiseKnockedDown(string cause, RagdollPawn by, string what, bool wasDiving)
        {
            LastKnockdownBy = by;
            var handler = KnockedDown;
            if (handler == null) return;
            try { handler(this, cause, by, what, wasDiving); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
