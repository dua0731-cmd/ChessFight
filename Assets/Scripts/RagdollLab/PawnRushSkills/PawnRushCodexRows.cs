using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>R997 (12-03): the lobby's 기물 도감 reads each piece's skills from the game's default loadout
    /// (<see cref="PawnRushLoadout.GameDefault"/>, the 1st confirmed skills of R965) instead of the older names, which a lobby
    /// with no skill course showed. Set before the first scene loads, so the lobby's codex has it in every scene.</summary>
    public static class PawnRushCodexRows
    {
        static readonly string[] Keys = { "F", "E", "R" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install() => PawnRushPromotion.DefaultRows = Rows;

        /// <summary>The piece's skills in the default loadout, in slot order. The pawn's third (R) is not in it: it plays only
        /// once the pawn has three slots (the unlock timing), which the default does not set.</summary>
        public static (string key, string name, string line)[] Rows(PieceKind piece)
        {
            var loadout = PawnRushLoadout.GameDefault();
            var rows = new System.Collections.Generic.List<(string, string, string)>();
            for (int slot = 0; slot < PawnRushLoadout.GameSlots && slot < Keys.Length; slot++)
            {
                int id = loadout.Skill(piece, slot);
                if (id == 0) continue;
                rows.Add((Keys[slot], PawnRushSkillBook.Name(id), PawnRushSkillBook.Card(id)));
            }
            return rows.ToArray();
        }
    }
}
