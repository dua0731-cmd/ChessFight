using System.Reflection;
using ChessFight.Network;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // A Sword Fight bot's people layer. What it does each time it acts is the game's own offline dummy brain
    // (RagdollLab/SwordReworkBot: target, walk, click cut, charge, F/E/Q by piece, keep off the edges), which plays through a
    // player's door only (SetInput and the skill keys). On top, how a person plays (JY's targets, docs/bot-status.md 0):
    // - React: a person looks, decides and presses about every React s (0.2 - 0.3 s), not every physics step. Between two
    //   looks the pawn keeps the last input (SetInput stores it; a click is taken only when given, so none repeats).
    // - Lapses: now and then a person looks away for a moment, more often the less skilled.
    // - Style (round 2): aggressive (cuts sooner, never pauses, seldom steps back), careful (steps back out of a cut it
    //   sees coming, keeps the dummy's pauses), charger (rolls for a charged cut far more often), plain. The dummy brain's
    //   own timers are nudged through reflection (its private cutIn, chargeIn, pauseLeft, target: the bot's own mind).
    // - Step back ("dodge": Final has no dodge key, so a person walks out of reach): when its target's cut has started
    //   within DodgeReach, by style and skill; never off the floor (a novice does not always look: a fall now and then).
    // - Whiffs: a click out of reach (2.0 - 2.9 m), a misjudged distance, mostly the novice's.
    // Measured, not verified: the runner logs cuts, hits, falls, dodges, whiffs per bot (SwordBotRunner).
    public sealed class SwordPersona
    {
        public string Skill, Style;
        public float React, ReactJitter, LapseEvery, AimError, Whiff, Dodge, LookBack, AimScale = 1f;

        public static readonly string[] Deck = { "novice", "average", "average", "average", "good", "good" };
        public static readonly string[] Styles = { "aggressive", "careful", "charger", "plain" };

        public static SwordPersona Of(string skill, string style, System.Random r)
        {
            var p = new SwordPersona { Skill = skill, Style = style, AimError = 7f };
            switch (skill)
            {
                // (JY: reactions about 0.2 - 0.3 s late, like people)
                // (sw4, one a side: good beat average 3 of 5 - the dummy's aim wobble, 7 degrees either way, is the same for
                // all: a good hand is steadier, a novice's less so)
                case "novice": p.React = .32f; p.ReactJitter = .10f; p.LapseEvery = 9f; p.Whiff = .30f; p.Dodge = .5f; p.LookBack = .75f; p.AimScale = 1.6f; break;
                case "good": p.React = .20f; p.ReactJitter = .04f; p.LapseEvery = 40f; p.Whiff = .04f; p.Dodge = 1.3f; p.LookBack = 1f; p.AimScale = .5f; break;
                default: p.React = .25f; p.ReactJitter = .06f; p.LapseEvery = 18f; p.Whiff = .12f; p.Dodge = 1f; p.LookBack = .95f; break;
            }
            switch (style)
            {
                case "aggressive": p.Dodge *= .3f; break;
                case "careful": p.Dodge *= 1.6f; p.Whiff *= .6f; break;
                case "charger": p.Dodge *= .7f; break;
                default: p.Dodge *= .8f; break;
            }
            // (two people of one level are not alike: up to 15 % either way)
            p.React *= 1f + (float)(r.NextDouble() * .3 - .15);
            return p;
        }
    }

    public sealed class SwordBrain
    {
        const float LapseMin = .5f, LapseMax = 1.3f;
        const float DodgeReach = 2.4f, DodgeTime = .4f, DodgeChanceBase = .45f, WhiffFrom = 2f, WhiffTo = 2.9f, WhiffGap = 1.5f;

        static readonly FieldInfo FTarget = typeof(SwordReworkBot).GetField("target", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo FCutIn = typeof(SwordReworkBot).GetField("cutIn", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo FChargeIn = typeof(SwordReworkBot).GetField("chargeIn", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo FWobble = typeof(SwordReworkBot).GetField("wobble", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo FWobbleIn = typeof(SwordReworkBot).GetField("wobbleIn", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo FPauseLeft = typeof(SwordReworkBot).GetField("pauseLeft", BindingFlags.Instance | BindingFlags.NonPublic);

        public SwordFightPawn Me => inner.Me;
        public SwordPersona Persona { get; }
        public bool Failed;
        public int Lapses, Dodges, Whiffs, DodgeSkips;

        readonly SwordReworkBot inner;
        readonly System.Random rng;
        float since, nextLook, lapseLeft, lapseIn, dodgeLeft, whiffIn;
        bool foeWasCutting;
        float lastWobbleIn = -1f;

        public SwordBrain(SwordFightPawn me, SwordPersona persona, int seed)
        {
            inner = new SwordReworkBot(me);
            Persona = persona;
            rng = new System.Random(seed);
            lapseIn = NextLapse();
        }

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        bool Chance(float p) => rng.NextDouble() < p;
        float NextLapse() => Persona.LapseEvery * Range(.5f, 1.5f);

        public void Step(SwordFightGame game, float dt)
        {
            if (Failed) return;
            since += dt;
            whiffIn -= dt;
            if (dodgeLeft > 0f) { dodgeLeft -= dt; return; }   // (stepping back: the input given holds)
            if (lapseLeft > 0f) { lapseLeft -= dt; return; }
            lapseIn -= dt;
            bool live = game.Match != null && (game.Match.Phase == SwordPhase.Playing || game.Match.Phase == SwordPhase.SuddenDeath);
            if (lapseIn <= 0f && live)
            {
                lapseLeft = Range(LapseMin, LapseMax);
                lapseIn = NextLapse();
                Lapses++;
                return;
            }
            if (since < nextLook) return;
            float looked = since;
            since = 0f;
            nextLook = Persona.React + Range(-Persona.ReactJitter, Persona.ReactJitter);
            inner.Step(game, looked);
            if (!live || Me == null || !Me.Alive || Me.Pawn == null) { foeWasCutting = false; return; }
            Nudge();
            var target = FTarget != null ? FTarget.GetValue(inner) as SwordFightPawn : null;
            if (target == null || target.Pawn == null || !target.Alive) { foeWasCutting = false; return; }
            var me = Me.Pawn;
            if (me.State != PawnState.Active) return;
            Vector3 to = target.Pawn.Hips.position - me.Hips.position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 way = dist > .05f ? to / dist : Vector3.forward;
            bool cutting = target.Attacking;
            bool busy = Me.Attacking || Me.Charging || (Me.Skills != null && (Me.Skills.Stage != SfStage.None || Me.Skills.UltActive));
            // a cut seen starting, in reach: step back out of it (once a cut)
            if (cutting && !foeWasCutting && dist < DodgeReach && !busy && Chance(DodgeChanceBase * Persona.Dodge))
            {
                foeWasCutting = true;
                if (StepBack(game, way)) return;
            }
            foeWasCutting = cutting;
            if (Moves(game, target, way, dist, busy)) return;
            // a misjudged distance: a click short of reach
            if (!busy && whiffIn <= 0f && dist > WhiffFrom && dist < WhiffTo && target.Protection <= 0f && Chance(Persona.Whiff * looked * 3f))
            {
                whiffIn = WhiffGap;
                Whiffs++;
                Me.SetInput(new PawnInput { move = way * .4f, aim = way, ability2 = game.ClassicControls, shove = true, shoveHeld = true });
            }
        }

        // Round 4 (JY's play test 12-20: "mechanical, no running away"): how a person moves between cuts.
        // - Outnumbered (two or more opponents within 4 m, fewer friends): back off from them for about a second, on the floor.
        // - Hurt (the hurt meter past HurtBack; knock-downs last longer): a careful or plain bot keeps its distance a while.
        // - Circling: at 1.8 - 3.2 m, out of a cut, a non-aggressive bot often side-steps round its target instead of walking
        //   straight in, then comes back.
        const float CrowdR = 4f, HurtBack = 60f, CircleFrom = 1.8f, CircleTo = 3.2f;
        public int Retreats, Circles;
        static readonly bool NoMoves = System.Array.IndexOf(BotPlayConfig.Args, "-botSwordNoMoves") >= 0;

        bool Moves(SwordFightGame game, SwordFightPawn target, Vector3 way, float dist, bool busy)
        {
            if (NoMoves || busy || Me.Charging) return false;
            var hips = Me.Pawn.Hips.position;
            int foes = 0, friends = 0;
            Vector3 away = Vector3.zero;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f == Me || f.Pawn == null || !f.Alive) continue;
                Vector3 rel = f.Pawn.Hips.position - hips;
                rel.y = 0f;
                if (rel.magnitude > CrowdR) continue;
                if (f.Pawn.Team == Me.Pawn.Team) friends++;
                else { foes++; away -= rel.normalized; }
            }
            bool crowd = foes >= 2 && friends < foes && Chance(Persona.Style == "aggressive" ? .25f : .6f);
            bool hurt = Me.Hurt > HurtBack && Persona.Style != "aggressive" && dist < 2.6f && Chance(.35f);
            if ((crowd || hurt) && away.sqrMagnitude > .01f || (hurt && way.sqrMagnitude > .01f))
            {
                Vector3 dir = crowd && away.sqrMagnitude > .01f ? away.normalized : -way;
                if (Go(game, dir, way, .8f + Range(0f, .5f), true)) { Retreats++; return true; }
            }
            if (Persona.Style != "aggressive" && dist > CircleFrom && dist < CircleTo && target.Protection <= 0f && Chance(.3f))
            {
                Vector3 side = Vector3.Cross(Vector3.up, way) * (Chance(.5f) ? 1f : -1f);
                if (Go(game, (side + way * .25f).normalized, way, .4f + Range(0f, .4f), false)) { Circles++; return true; }
            }
            return false;
        }

        // A move held for `time` (the inner brain rests meanwhile), if the floor goes on that way.
        bool Go(SwordFightGame game, Vector3 dir, Vector3 face, float time, bool sprint)
        {
            var floor = SwordFightEdgeFloor.Current;
            var p = Me.Pawn.Hips.position + dir * 1.3f;
            if (floor != null && (!floor.OnFloor(p) || (floor.Nearest(p, out var hit) && hit.distance < .6f))) return false;
            dodgeLeft = time;
            Me.SetInput(new PawnInput { move = dir, aim = face, ability2 = game.ClassicControls, sprint = sprint });
            return true;
        }

        // The style's hand on the dummy brain's own timers.
        void Nudge()
        {
            // the aim's wobble, scaled once each time the dummy rolls a new one (its wait for the next goes up)
            if (FWobble != null && FWobbleIn != null && FWobbleIn.GetValue(inner) is float wi)
            {
                if (wi > lastWobbleIn + 1e-4f && FWobble.GetValue(inner) is float w) FWobble.SetValue(inner, w * Persona.AimScale);
                lastWobbleIn = wi;
            }
            switch (Persona.Style)
            {
                case "aggressive":
                    if (FCutIn != null && FCutIn.GetValue(inner) is float c && c > .3f) FCutIn.SetValue(inner, c * .6f);
                    if (FPauseLeft != null) FPauseLeft.SetValue(inner, 0f);
                    break;
                case "charger":
                    if (FChargeIn != null && FChargeIn.GetValue(inner) is float ch && ch > .6f) FChargeIn.SetValue(inner, .6f);
                    break;
            }
        }

        // Out of reach of the cut: straight back, or to a side, whichever stays on the floor (a person who does not look
        // back - LookBack - just goes straight back).
        bool StepBack(SwordFightGame game, Vector3 way)
        {
            var hips = Me.Pawn.Hips.position;
            var floor = SwordFightEdgeFloor.Current;
            Vector3 side = Vector3.Cross(Vector3.up, way) * (Chance(.5f) ? 1f : -1f);
            Vector3[] tries = { -way, (-way + side).normalized, side, -side };
            Vector3 go = Vector3.zero;
            bool looks = Chance(Persona.LookBack);
            foreach (var d in tries)
            {
                if (!looks || floor == null) { go = d; break; }
                var p = hips + d * 1.3f;
                if (floor.OnFloor(p) && (!floor.Nearest(p, out var hit) || hit.distance > .6f)) { go = d; break; }
            }
            if (go == Vector3.zero) { DodgeSkips++; return false; }
            Dodges++;
            dodgeLeft = DodgeTime * Range(.8f, 1.2f);
            Me.SetInput(new PawnInput { move = go, aim = way, ability2 = game.ClassicControls, sprint = true });
            return true;
        }
    }
}
