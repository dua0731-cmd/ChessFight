using System;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The last hand on a bot's keys (R1152, 12-25): it does not turn on its heel for less than a step. People swing right round five
    // times a minute, the bots did it fifteen times on the maps full of moving things (Tools/BotBench/motion.py), and two in five of
    // those were over within a fifth of a second: a place a foot behind it, a piece a moment ahead of its time, somebody to keep clear
    // of. No one rule of the pilot's was behind it, so this is where it ends: whoever runs lets go of the keys first, which stops a
    // body sooner than steering against the run does, and goes back only if that is still what it wants a moment later. At once where
    // it is getting out of something's way. -botNoHand: without it, to compare.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoHand = Array.IndexOf(BotPlayConfig.Args, "-botNoHand") >= 0;
        const float HandRuns = 1f, HandStands = .7f;    // m/s from which it runs; under which it as good as stands
        const float HandBack = -.34f;                   // (cosine) how far round is back: 110 degrees
        const float HandWaits = .2f;                    // s

        void TurnRound(Bot b, float clock, ref PawnInput input)
        {
            var pawn = b.Pawn;
            var ways = b.Smart?.WayPilotOf?.Prepared;
            var want = new Vector3(input.move.x, 0f, input.move.z);
            float wish = want.magnitude;
            if (NoHand || ways == null || wish < .1f || input.jump || input.shove || pawn.State != PawnState.Active || !pawn.Grounded || pawn.Climbing)
            {
                b.BackAt = -1f;
                return;
            }
            var run = RoutePilot.Runs(pawn);
            float pace = run.magnitude;
            if (b.BackAt < 0f || clock < b.BackAt || Vector3.Dot(want, b.BackFrom) > HandBack * wish)
            {
                b.BackAt = -1f;
                if (pace < HandRuns || Vector3.Dot(want, run) > HandBack * wish * pace) return;
                b.BackAt = clock;
                b.BackFrom = run / pace;
            }
            if (clock - b.BackAt >= HandWaits || pace < HandStands && (ways.Flees || b.Smart.Acting)) return;
            input.move = Vector3.zero;
            input.sprint = false;
        }
    }
}
