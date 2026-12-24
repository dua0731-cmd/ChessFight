using System;
using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What makes the bots swing about (a bench's -botTurns; line `bot_turn`): people turn back on their heel six times a minute, the
    // bots did it twenty-two times (12-25, Tools/BotBench/motion.py), and a trace shows that they do, not why. Each time the way a
    // bot is steered swings by more than 110 degrees within a third of a second while it runs on its feet: what it was about before
    // and after, and which step of its frame (HostStep) had the last word on it.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool Turns = Array.IndexOf(BotPlayConfig.Args, "-botTurns") >= 0;
        static readonly string[] TurnSteps = { "smart", "rooms", "mind", "touch", "skill", "free" };
        const float TurnWithin = .35f, TurnBy = 110f, TurnPace = 1.2f;

        struct Steered { public float At; public Vector3 Way; public string By, About, Piece; }
        readonly Dictionary<Bot, List<Steered>> steered = new Dictionary<Bot, List<Steered>>();
        readonly Vector3[] turnWays = new Vector3[TurnSteps.Length];

        void TurnMark(int step, in PawnInput input) => turnWays[step] = input.move;

        void TurnSeen(Bot b, float clock)
        {
            if (!steered.TryGetValue(b, out var was)) steered[b] = was = new List<Steered>();
            var pawn = b.Pawn;
            if (pawn.State != PawnState.Active || !pawn.Grounded || pawn.Climbing) { was.Clear(); return; }
            var way = turnWays[turnWays.Length - 1];
            way.y = 0f;
            for (int i = was.Count - 1; i >= 0; i--) if (clock - was[i].At > TurnWithin || clock < was[i].At) was.RemoveAt(i);
            if (way.magnitude < .25f) return;
            int by = 0;
            for (int i = 1; i < turnWays.Length; i++) if (Vector3.Angle(turnWays[i], turnWays[i - 1]) > 30f || turnWays[i - 1].sqrMagnitude < .04f && turnWays[i].sqrMagnitude > .04f) by = i;
            var now = new Steered { At = clock, Way = way.normalized, By = TurnSteps[by], About = b.Smart != null ? b.Smart.About : "", Piece = b.Smart?.WayPilotOf?.Prepared?.Whereabouts ?? "" };
            var v = pawn.Hips.linearVelocity;
            v.y = 0f;
            foreach (var w in was)
            {
                float turn = Vector3.SignedAngle(w.Way, now.Way, Vector3.up);
                if (Mathf.Abs(turn) < TurnBy || v.magnitude < TurnPace) continue;
                world.Line("bot_turn")?.S("bot", b.Name).F("by", turn, "0").S("from", w.By + " " + w.About).S("to", now.By + " " + now.About).S("was", w.Piece).S("is", now.Piece).F("s", clock - w.At, "0.##").F("v", v.magnitude, "0.#").V("pos", pawn.Hips.position).End();
                was.Clear();
                break;
            }
            was.Add(now);
        }
    }
}
