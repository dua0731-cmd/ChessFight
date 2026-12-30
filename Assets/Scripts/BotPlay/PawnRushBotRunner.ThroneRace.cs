using System;
using System.Collections.Generic;
using System.Globalization;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1215: the fight for the throne on its own, to compare last stairs by playing (dy, 12-28). With -botPilot <an ending>
    // and -botSeat W1:
    //   -botThroneRace           the pawns arrive one after another, as at the end of a race (ArriveEvery apart, the teams in
    //                            turn), with the pieces a match has by then; the crown judges as in a match (a team's
    //                            majority on it), and a few seconds after it the next round follows
    //   -botThronePiece rook     the person's piece (rook, bishop, knight, queen or pawn)
    //   -botThroneLate 20        the person starts that many seconds after the first (default 0: among the leaders); with -plus,
    //                            from 6 on, it comes in as the giant (R1259)
    //   -botThroneGaps W1:0,B2:18.4,B1:21.4,W2:47.4
    //                            who comes through the door when, in seconds (a real match's arrivals), instead of ArriveEvery
    //   -botCrownSeconds 0       how long the crown of the trial's hill takes to come down (DescendingCrown), to compare
    //   -botThroneOpen           nobody wins: the fight goes on for -botPilotSeconds, and its record (-botRecord) tells when it
    //                            would have ended under any rule
    // A test tool: without the switch nothing here runs.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool ThroneRace = Array.IndexOf(BotPlayConfig.Args, "-botThroneRace") >= 0, ThroneOpen = Array.IndexOf(BotPlayConfig.Args, "-botThroneOpen") >= 0;
        const float ArriveEvery = 3f, ThroneShow = 4f;
        static Dictionary<string, float> throneGaps;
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
            if (ThroneNumber(ThroneWord("-botCrownSeconds"), out float crown)) DescendingCrown.Seconds = Mathf.Max(0f, crown);
            foreach (var b in bots)
            {
                // (another set of pieces every round, and in small teams not the same two on both sides)
                var piece = ThronePieces[(b.Slot + b.Team * 2 + seed) % ThronePieces.Length];
                if (b.IsSeat && Enum.TryParse(ThroneWord("-botThronePiece"), true, out PieceKind asked) && asked != PieceKind.King) piece = asked;
                b.Driver.Promote(piece);
            }
        }

        static bool ThroneNumber(string text, out float number) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);

        float ThroneArrives(Bot b)
        {
            if (b.IsSeat) return ThroneNumber(ThroneWord("-botThroneLate"), out float s) ? Mathf.Max(0f, s) : 0f;
            if (throneGaps == null)
            {
                throneGaps = new Dictionary<string, float>();
                foreach (string one in ThroneWord("-botThroneGaps").Split(','))
                {
                    int at = one.IndexOf(':');
                    if (at > 0 && ThroneNumber(one.Substring(at + 1), out float when)) throneGaps[one.Substring(0, at).Trim().ToUpperInvariant()] = when;
                }
            }
            if (throneGaps.TryGetValue(b.Name, out float real)) return real;
            return ArriveEvery * (b.Slot * 2 + (b.Slot + b.Team + seed) % 2);
        }

        // Still on its way to the hall: it stands at the door, and no clock of the safety net runs.
        bool ThroneWaits(Bot b, float clock, float now)
        {
            if (!ThroneRace) return false;
            ThroneLateHelp(b, clock);
            if (clock >= ThroneArrives(b)) return false;
            b.ProgressAt = now;
            b.Pawn.SetInput(default);
            return true;
        }

        // R1259: with -plus (폰 러쉬 추가판), a person that starts 6 s or more after the first (-botThroneLate) is helped as in a match:
        // the 7th rank while it waits, the giant as it starts.
        float throneHelped = -1f, throneGrown = -1f;   // (raceAt of the round it was done in)

        void ThroneLateHelp(Bot b, float clock)
        {
            if (!b.IsSeat || !PawnRushPlus.On || ThroneArrives(b) < 6f) return;
            if (throneHelped != raceAt && clock > 2f) { throneHelped = raceAt; LateHelp.Seventh?.Invoke(b.Driver, true); }
            if (throneGrown != raceAt && clock >= ThroneArrives(b)) { throneGrown = raceAt; LateHelpRule.Try(b.Driver); }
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
