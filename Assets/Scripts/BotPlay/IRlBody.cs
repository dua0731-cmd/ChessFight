// Bot file (RL_DRUMS_SPEC.md).
// The runner's only link to the learned body. The RL assembly (ChessFight.BotPlay.RL, compiled only where the
// ML-Agents package is present) sets PawnRushBotRunner.RlBody from [RuntimeInitializeOnLoadMethod]; with no -botRL
// switch it stays null and the runner plays exactly as before.
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    public interface IRlBody
    {
        // At race start of every match (after a scene reload too). The garden of this round, or null.
        void MatchStart(GardenModel garden, int botCount);

        // Before a match's scene reload: open episodes are cut, not judged.
        void MatchEnd();

        // A bot (never the seat) asks to be sent somewhere now: garden-local position, facing +x local.
        bool TakeSend(int bot, out Vector3 local);

        // The head's input for this frame in, the input to apply out. Outside the body's stage: head unchanged.
        PawnInput Body(int bot, RagdollPawn pawn, PawnInput head, float clock, float dt);

        // Once a frame after every bot: steps the ML-Agents academy (manual stepping).
        void FrameEnd(float clock);
    }
}
