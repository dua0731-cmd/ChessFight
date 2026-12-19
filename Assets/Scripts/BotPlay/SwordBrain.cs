using ChessFight.RagdollLab;

namespace ChessFight.BotPlay
{
    // A Sword Fight bot's people layer (round 1). What it does each time it acts is the game's own offline dummy brain
    // (RagdollLab/SwordReworkBot: target, walk, click cut, charge, F/E/Q by piece, keep off the edges), which plays through a
    // player's door only (SetInput and the skill keys). Round 1 adds how a person acts on it:
    // - React: a person looks, decides and presses about every React s, not every physics step. Between two looks the
    //   pawn keeps the last input (SetInput stores it; a click is taken only when given, so none repeats).
    // - Lapses: now and then a person looks away for a moment (LapseMin - LapseMax s), more often the less skilled.
    // Measured, not verified: the runner logs cuts, hits, falls, time down and at the edge per bot (SwordBotRunner).
    public sealed class SwordPersona
    {
        public string Skill, Style;
        public float React, ReactJitter, LapseEvery, AimError;

        public static readonly string[] Deck = { "novice", "average", "average", "average", "good", "good" };

        public static SwordPersona Of(string skill, System.Random r)
        {
            var p = new SwordPersona { Skill = skill, Style = "plain" };
            switch (skill)
            {
                case "novice": p.React = .30f; p.ReactJitter = .12f; p.LapseEvery = 9f; p.AimError = 7f; break;
                case "good": p.React = .13f; p.ReactJitter = .04f; p.LapseEvery = 40f; p.AimError = 7f; break;
                default: p.React = .20f; p.ReactJitter = .07f; p.LapseEvery = 18f; p.AimError = 7f; break;
            }
            // (two people of one level are not alike: up to 15 % either way)
            p.React *= 1f + (float)(r.NextDouble() * .3 - .15);
            return p;
        }
    }

    public sealed class SwordBrain
    {
        const float LapseMin = .5f, LapseMax = 1.3f;

        public SwordFightPawn Me => inner.Me;
        public SwordPersona Persona { get; }
        public bool Failed;
        public int Lapses;

        readonly SwordReworkBot inner;
        readonly System.Random rng;
        float since, nextLook, lapseLeft, lapseIn;

        public SwordBrain(SwordFightPawn me, SwordPersona persona, int seed)
        {
            inner = new SwordReworkBot(me);
            Persona = persona;
            rng = new System.Random(seed);
            nextLook = 0f;
            lapseIn = NextLapse();
        }

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        float NextLapse() => Persona.LapseEvery * Range(.5f, 1.5f);

        public void Step(SwordFightGame game, float dt)
        {
            if (Failed) return;
            since += dt;
            if (lapseLeft > 0f) { lapseLeft -= dt; return; }
            lapseIn -= dt;
            if (lapseIn <= 0f && game.Match != null && game.Match.Phase != ChessFight.Network.SwordPhase.Pick)
            {
                lapseLeft = Range(LapseMin, LapseMax);
                lapseIn = NextLapse();
                Lapses++;
                return;
            }
            if (since < nextLook) return;
            inner.Step(game, since);
            since = 0f;
            nextLook = Persona.React + Range(-Persona.ReactJitter, Persona.ReactJitter);
        }
    }
}
