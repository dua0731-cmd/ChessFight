using System;
using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What makes the bots swing about (a bench's -botTurns; line `bot_turn`): people turn back on their heel six times a minute, the
    // bots did it twenty-two times (12-25, Tools/BotBench/motion.py), and a trace shows that they do, not why. Each time the way a
    // bot is steered swings by more than 110 degrees within a third of a second while it runs on its feet: what it was about before
    // and after, and which step of its frame (HostStep) had the last word on it. -botSwerves as well: from 45 degrees on.
    // And each stop of less than .7 s (line `bot_halt`: what it was about before it, at its slowest and as it went on) and each time it
    // runs back the way it came within .7 s, whether it stops between or not (`bot_back`): of both the bots had twice as many as people.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool Turns = Array.IndexOf(BotPlayConfig.Args, "-botTurns") >= 0;
        static readonly string[] TurnSteps = { "smart", "rooms", "mind", "touch", "skill", "free" };
        const float TurnWithin = .35f, TurnPace = 1.2f;
        static readonly float TurnBy = Array.IndexOf(BotPlayConfig.Args, "-botSwerves") >= 0 ? 45f : 110f;

        struct Steered { public float At; public Vector3 Way; public string By, About, Piece; }
        readonly Dictionary<Bot, List<Steered>> steered = new Dictionary<Bot, List<Steered>>();
        readonly Vector3[] turnWays = new Vector3[TurnSteps.Length];

        sealed class Stopping
        {
            public string Was = "", At = "";
            public float Since = -1f;
            public readonly List<(float At, Vector3 Way, string About)> Ran = new List<(float, Vector3, string)>();
        }
        readonly Dictionary<Bot, Stopping> stoppings = new Dictionary<Bot, Stopping>();
        const float StopUnder = .35f, StopOver = 1f, StopFor = .7f;   // m/s and s

        // `about`: the bot's own words for what it does this frame.
        void HaltSeen(Bot b, float clock, Vector3 run, string about)
        {
            if (!stoppings.TryGetValue(b, out var s)) stoppings[b] = s = new Stopping();
            float pace = run.magnitude;
            s.Ran.RemoveAll(r => clock - r.At > StopFor || clock < r.At);
            if (pace > TurnPace)
            {
                foreach (var r in s.Ran)
                {
                    if (Vector3.Angle(r.Way, run) < 110f) continue;
                    world.Line("bot_back")?.S("bot", b.Name).F("s", clock - r.At, "0.##").S("was", r.About).S("is", about).V("pos", b.Pawn.Hips.position).End();
                    s.Ran.Clear();
                    break;
                }
                s.Ran.Add((clock, run / pace, about));
            }
            var way = turnWays[turnWays.Length - 1];
            if (s.Since < 0f)
            {
                if (pace < StopUnder) { s.Since = clock; s.At = (way.sqrMagnitude > .01f ? "keys " : "") + about; }
                else if (pace > StopOver) s.Was = about;
                return;
            }
            if (pace < StopOver) return;
            if (clock - s.Since < StopFor && clock > s.Since)
                world.Line("bot_halt")?.S("bot", b.Name).F("s", clock - s.Since, "0.##").S("was", s.Was).S("at", s.At).S("is", about).V("pos", b.Pawn.Hips.position).End();
            s.Since = -1f;
            s.Was = about;
        }

        void TurnMark(int step, in PawnInput input) => turnWays[step] = input.move;

        void TurnSeen(Bot b, float clock)
        {
            if (!steered.TryGetValue(b, out var was)) steered[b] = was = new List<Steered>();
            var pawn = b.Pawn;
            if (pawn.State != PawnState.Active || !pawn.Grounded || pawn.Climbing) { was.Clear(); if (stoppings.TryGetValue(b, out var st)) { st.Since = -1f; st.Ran.Clear(); } return; }
            HaltSeen(b, clock, RoutePilot.Runs(pawn), (b.Smart != null ? b.Smart.About : "") + "|" + (b.Smart?.WayPilotOf?.Prepared?.Whereabouts ?? ""));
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
