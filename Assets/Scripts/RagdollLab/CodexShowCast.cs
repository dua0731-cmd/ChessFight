using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>What a match's scene hands its game, for the lobby's codex, which has no such scene (R1135 ⑤, CodexSkillShow):
    /// Resources/CodexShowCast.asset.</summary>
    public sealed class CodexShowCast : ScriptableObject
    {
        public RagdollPawn pawnPrefab;
        public RagdollTuning tuning;
    }
}
