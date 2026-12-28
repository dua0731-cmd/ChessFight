using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1109 (팀 12-16, 박승규 목록 3번 "소드 파이트 승리 패배씬 교체" → dy가 고름: "폰 러쉬 3D 결과 무대 사용"): an online Sword
    /// Fight match ends on Pawn Rush's victory and defeat scenes (PawnRushVictory / PawnRushLose - the chessboard on the
    /// table under the lamp, the winners cheering, the losers' king losing its crown), not on the arena's own result card.
    /// The slow motion and the winner's stamp still play in the arena first; when the card would come up
    /// (ResultShowAt), this PC loads its scene with the match as MatchResult.Sword: the ribbon is the falls each player
    /// caused, the slots each side's players, the score the sides' points. Leaving it (its 12 s, or a button) leaves
    /// the match as the arena's button did (SwordFightGame.LeaveMatch, back to the room for a room a player made).
    /// Offline matches and the skill test bed keep the arena's card (UseResultStage only online). Not seen in Unity yet.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        /// <summary>R1109: false brings back the arena's own result card (R868) online too.</summary>
        public static bool UseResultStage = true;

        bool resultStaged;

        /// <summary>Update: once the result is up online, this PC goes to its result scene.</summary>
        void StepResultStage()
        {
            if (resultStaged || result == null || !UseResultStage || !LabNetLink.SwordOnline || !ResultUp || game == null) return;
            resultStaged = true;
            var me = game.Local;
            int winner = view.Winner;
            // A watcher with no piece sees the winners' scene (a draw: white's).
            int team = me != null ? me.Pawn.Team : winner >= 0 ? winner : 0;
            var shown = new MatchResult
            {
                Mode = GameModes.SwordFight.Name,
                Sword = true,
                WinningTeam = winner,
                MatchSeconds = view.Clock,
            };
            shown.Score[0] = view.White;
            shown.Score[1] = view.Black;
            foreach (var p in result.Players)
                shown.Players.Add(new ResultPlayer
                {
                    Name = p.Name, Team = p.Team == 1 ? 1 : 0, Piece = p.Piece, Self = p.Self,
                    Knockouts = p.Knockouts, Falls = p.Falls, Skin = WornSword(p.Id, p.Piece),
                });
            var leave = game.LeaveAfterResult ?? game.LeaveMatch;
            PawnRushResultFlow.ToRoom = game.BackToRoom;
            PawnRushResultFlow.Leave = leave;
            Debug.Log($"[ChessFight] 소드 파이트 결과 무대(R1109): {(winner < 0 ? "무승부" : winner == team ? "승리" : "패배")} {view.White} : {view.Black}");
            try { PawnRushResultFlow.Show(shown, team); }
            catch (System.Exception e)
            {
                // The arena's card stays as it was if the scene cannot load.
                Debug.LogException(e);
                PawnRushResultFlow.Leave = null;
            }
        }

        // R1185: the sword he holds on the result's board: the skin he fought with (one who has left: the piece's own).
        int WornSword(ulong id, PieceKind piece)
        {
            if (!game.Fighters.TryGetValue(id, out var f) || f == null || f.Pawn == null || f.Pawn.Appearance == null) return -1;
            return CourtInventory.SwordOf(f.Pawn.Appearance.Look, piece);
        }
    }
}
