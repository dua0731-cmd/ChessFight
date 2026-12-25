using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The numbers behind a bot's judgement, set by matches and not by a guess (R1152; dy, 12-25: bots with slightly different numbers
    // against each other, and what the better ones had is kept). Each is a factor on the number written where it is used. In a
    // match made for it every bot has its own (-botGenes <file>: a line each, "W1 1.2 .9 ..."); Tools/BotBench/evolve.py draws them,
    // plays the matches and moves towards those who were through sooner and cost the others more. Nothing a body could not do is
    // among them: how soon it sees something and how truly it aims stay its skill's (BotPersona).
    public enum Gene
    {
        Go, Bold, Rest, HitFast, Flight, Arms, Wide, Wind, Lead, LeapLag,      // throwing itself at somebody (SmartBot.Prey)
        Dodge, DodgeHigh, DodgeNear,                                           // out of the way of one
        HopMean, HopBreath, HopFrom, HopTurn, HopOnto,                         // running by jump and dive (RoutePilot.Hops)
        Social, Revenge, Grab, Edge, Cool, Chase,                              // going after somebody (SmartBot.WaySocial)
        Press, Worth,                                                          // its skills (PawnRushBotRunner.Skills, .Push)
        GetUp,
        Sure,                                                                  // the least chance it throws itself off for (SmartBot.Prey, BotChance)
        Count,
    }

    public static class BotGenes
    {
        // What five generations of twenty-four matches on the water garden left (12-25). The team that had these was 2.0 s a bot better
        // off than the one with the numbers as they were written (1 each), in 58 matches on all the maps, give or take 1.3: no
        // worse, perhaps a little better.
        static readonly float[] Kept =
        {
            1.60f, 1.05f, .98f, 1.09f, .75f, .97f, 1.38f, .89f, 1.01f, .96f,
            .94f, .98f, 1.21f,
            .99f, .91f, .71f, 1.07f, .88f,
            .93f, 1.00f, .76f, .91f, .80f, .91f,
            1.29f, .70f,
            .98f,
            .68f,
        };
        static readonly Dictionary<string, float[]> Drawn = Read();

        static float[] Ones()
        {
            var v = new float[(int)Gene.Count];
            for (int i = 0; i < v.Length; i++) v[i] = 1f;
            return v;
        }

        static Dictionary<string, float[]> Read()
        {
            var args = BotPlayConfig.Args;
            int at = Array.IndexOf(args, "-botGenes");
            if (at < 0 || at + 1 >= args.Length) return null;
            var all = new Dictionary<string, float[]>();
            try
            {
                foreach (var line in File.ReadAllLines(args[at + 1]))
                {
                    var w = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (w.Length < 2 || w[0][0] == '#') continue;
                    var v = Ones();
                    for (int i = 0; i < v.Length && i + 1 < w.Length; i++) v[i] = float.Parse(w[i + 1], CultureInfo.InvariantCulture);
                    all[w[0]] = v;
                }
                Debug.Log($"[BotPlay] genes: {all.Count} bots from {args[at + 1]}");
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException) { Debug.LogWarning("[BotPlay] genes: " + e.Message); }
            return all;
        }

        public static float[] Of(string bot) => Drawn != null && (Drawn.TryGetValue(bot, out var v) || Drawn.TryGetValue("*", out v)) ? v : Kept;

        // Those of its character's own numbers that they are factors on.
        public static void Settle(ref BotPersona p, string bot)
        {
            p.Genes = Of(bot);
            p.Revenge *= p.G(Gene.Revenge);
            p.GrabLove = Mathf.Min(1f, p.GrabLove * p.G(Gene.Grab));
            p.ChaseGiveUp *= p.G(Gene.Chase);
            p.GetUpEarly = Mathf.Min(1f, p.GetUpEarly * p.G(Gene.GetUp));
        }
    }
}
