using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1215: the fight for the throne on its own, to compare last stairs by playing (dy, 12-28). With -botPilot <an ending>
    // and -botSeat W1:
    //   -botThroneRace           the pawns arrive one after another, as at the end of a race (ArriveEvery apart, the teams in
    //                            turn), with the pieces a match has by then; the crown judges as in a match (a team's
    //                            majority on it), and a few seconds after it the next round follows
    //   -botThronePiece rook     the person's piece (rook, bishop, knight, queen or pawn)
    //   -botThroneLate 20        the person starts that many seconds after the first (default 0: among the leaders)
    // A test tool: without the switch nothing here runs.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool ThroneRace = Array.IndexOf(BotPlayConfig.Args, "-botThroneRace") >= 0;
        const float ArriveEvery = 3f, ThroneShow = 4f;
        static readonly PieceKind[] ThronePieces = { PieceKind.Rook, PieceKind.Queen, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen, PieceKind.Pawn };

        static string ThroneWord(string name)
        {
            int at = Array.IndexOf(BotPlayConfig.Args, name);
            return at >= 0 && at + 1 < BotPlayConfig.Args.Length ? BotPlayConfig.Args[at + 1] : "";
        }

        // At the go: everybody its piece.
        void ThronePiecesOut()
        {
            if (!ThroneRace) return;
            foreach (var b in bots)
            {
                var piece = ThronePieces[b.Slot % ThronePieces.Length];
                if (b.IsSeat && Enum.TryParse(ThroneWord("-botThronePiece"), true, out PieceKind asked) && asked != PieceKind.King) piece = asked;
                b.Driver.Promote(piece);
            }
        }

        float ThroneArrives(Bot b)
        {
            if (b.IsSeat)
                return float.TryParse(ThroneWord("-botThroneLate"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) ? Mathf.Max(0f, s) : 0f;
            return ArriveEvery * (b.Slot * 2 + (b.Slot + b.Team + seed) % 2);
        }

        // Still on its way to the hall: it stands at the door, and no clock of the safety net runs.
        bool ThroneWaits(Bot b, float clock, float now)
        {
            if (!ThroneRace || clock >= ThroneArrives(b)) return false;
            b.ProgressAt = now;
            b.Pawn.SetInput(default);
            return true;
        }

        void ThroneRaceEnd(float clock)
        {
            if (finish != null && finish.Winner != PawnRushFinish.None)
            {
                if (clock > finish.WinClock + ThroneShow - 1f) EndMatch("crown", finish.Winner, finish.WinClock);
            }
            else if (clock > config.PilotSeconds) EndMatch("pilot_timeout", PawnRushFinish.None, clock);
        }
    }
}
