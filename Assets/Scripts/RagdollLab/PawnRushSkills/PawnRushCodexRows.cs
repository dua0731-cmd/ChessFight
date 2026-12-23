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
        static void Install()
        {
            PawnRushPromotion.DefaultRows = Rows;
            PawnRushPromotion.DefaultFiles = Files;   // R1110: the codex's logos and clips
            SwordSkillNames.Ultimate = SwordUltimate;  // R1135
        }

        /// <summary>R1135: Sword Fight's Q as its own HUD names it, and the name of its picture.</summary>
        static (string name, string file) SwordUltimate(PieceKind piece)
        {
            int id = SwordFightSkills.RushUltOf(piece);
            return id == 0 ? default : (SwordFightSkills.RushUltLabel(piece), PawnRushSkillFacts.IdName(id));
        }

        /// <summary>R1110: each row's logo and clip names, as Rows gives the rows ("Name|BaseName"; the extra "+" row none).</summary>
        public static string[] Files(PieceKind piece)
        {
            var loadout = PawnRushFunHud.GameLoadout();
            var files = new System.Collections.Generic.List<string>();
            for (int slot = 0; slot < PawnRushLoadout.GameSlots && slot < Keys.Length; slot++)
            {
                int id = loadout.Skill(piece, slot);
                if (id == 0) continue;
                string name = PawnRushSkillFacts.IdName(id);
                int baseId = PawnRushSkillIds.BaseOf(id);
                string baseName = baseId != id ? PawnRushSkillFacts.IdName(baseId) : null;
                files.Add(baseName != null ? name + "|" + baseName : name);
            }
            if (piece == PieceKind.Rook && PawnRushFunNumbers.ClimbOn) files.Add(null);
            return files.ToArray();
        }

        /// <summary>The piece's skills in the default loadout, in slot order. The pawn's third (R) is not in it: it plays only
        /// once the pawn has three slots (the unlock timing), which the default does not set.</summary>
        public static (string key, string name, string line)[] Rows(PieceKind piece)
        {
            var loadout = PawnRushFunHud.GameLoadout();   // (12-05 fun test: the pawn's F the old step while it plays)
            var rows = new System.Collections.Generic.List<(string, string, string)>();
            for (int slot = 0; slot < PawnRushLoadout.GameSlots && slot < Keys.Length; slot++)
            {
                int id = loadout.Skill(piece, slot);
                if (id == 0) continue;
                rows.Add((Keys[slot], PawnRushSkillBook.Name(id), PawnRushSkillBook.Card(id)));
            }
            // 12-05 fun test review: the rook's climbing 1.0 in a Pawn Rush round (PawnRushFunNumbers.RookClimb) is told in
            // this Pawn Rush part, not on the codex's climbing bar, which is every mode's (ChessPieces' 0.7).
            if (piece == PieceKind.Rook && PawnRushFunNumbers.ClimbOn)
                rows.Add(("+", $"오르기 {PawnRushFunNumbers.RookClimbScale:0.0}", $"폰 러쉬에서는 벽을 더 빨리 오른다 (다른 모드 {ChessPieces.Stats(PieceKind.Rook).Climb:0.0})"));
            return rows.ToArray();
        }
    }
}
