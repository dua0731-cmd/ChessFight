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
        // Round 6, play types (JY 12-20, "the forest": each person plays differently; docs/play-types.md): -botSwordTypes deals
        // these instead of the four styles. 돌격형 rusher, 받아치기형 counter, 치고 빠지기형 kiter, 기회주의자 opportunist,
        // 팀 플레이어 team, 생존형 survivor, 과시형 showoff. (Skills are not in yet: each would pick its own later.)
        public static readonly string[] Types = { "rusher", "counter", "kiter", "opportunist", "team", "survivor", "showoff" };
        public bool IsType => System.Array.IndexOf(Types, Style) >= 0;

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
                case "rusher": p.Dodge *= .3f; break;
                case "counter": p.Dodge *= 1.8f; p.Whiff *= .6f; break;
                case "kiter": p.Dodge *= 1.4f; break;
                case "survivor": p.Dodge *= 1.6f; break;
                case "showoff": p.Dodge *= .6f; p.Whiff *= 1.3f; break;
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
            moveCool -= looked;
            Malice(game, looked);   // (round 5: a victim)
            var target = FTarget != null ? FTarget.GetValue(inner) as SwordFightPawn : null;
            if (target == null || target.Pawn == null || !target.Alive) { foeWasCutting = false; return; }
            var me = Me.Pawn;
            if (me.State != PawnState.Active) return;
            Vector3 to = target.Pawn.Hips.position - me.Hips.position;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 way = dist > .05f ? to / dist : Vector3.forward;
            bool cutting = target.Attacking;
            bool busy = Me.Attacking || Me.Charging || (Me.Skills != null && (Me.Skills.Stage != SfStage.None || Me.Skills.UltActive
                                                                             || Me.Skills.ThirdStage != SfThird.None));
            // a cut seen starting, in reach: step back out of it (once a cut)
            if (cutting && !foeWasCutting && dist < DodgeReach && !busy && Chance(DodgeChanceBase * Persona.Dodge))
            {
                foeWasCutting = true;
                if (StepBack(game, way)) return;
            }
            foeWasCutting = cutting;
            bool cutEnded = wasAttacking && !Me.Attacking;
            wasAttacking = Me.Attacking;
            bool foeCutEnded = foeWasSwinging && !cutting;
            foeWasSwinging = cutting;
            // the last push (round 6, -botSwordTypes): behind on the score - or in sudden death - with under 30 s left, whatever
            // its type it stops holding back and goes in, cutting sooner (the HUD shows the clock and the score)
            if (Persona.IsType && LastPush(game))
            {
                PushS += looked;
                if (FCutIn != null && FCutIn.GetValue(inner) is float pc && pc > .3f) FCutIn.SetValue(inner, pc * .6f);
                if (FPauseLeft != null) FPauseLeft.SetValue(inner, 0f);
            }
            else if (Persona.IsType ? TypeMoves(game, target, way, dist, busy, cutEnded, foeCutEnded) : Moves(game, target, way, dist, busy)) return;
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
            if (NoMoves || busy || Me.Charging || moveCool > 0f) return false;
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
                if (Go(game, dir, way, .8f + Range(0f, .5f), true, NoCool ? .6f : 1.1f)) { Retreats++; if (!NoCool) moveCool = Range(2.5f, 4f); return true; }
            }
            if (Persona.Style != "aggressive" && dist > CircleFrom && dist < CircleTo && target.Protection <= 0f && Chance(.3f))
            {
                Vector3 side = Vector3.Cross(Vector3.up, way) * (Chance(.5f) ? 1f : -1f);
                if (Go(game, (side + way * .25f).normalized, way, .4f + Range(0f, .4f), false)) { Circles++; if (!NoCool) moveCool = Range(1.2f, 2.5f); return true; }
            }
            return false;
        }

        // Round 5 (sw11: round 4 halved the cuts - backing off 3.6 - 6.4 times a minute, a look every 0.25 s asking again - and
        // careful bots fell more, backing toward the rim): after backing off it waits 2.5 - 4 s before the next, after a circle
        // 1.2 - 2.5 s, and backs off only where the floor goes on 1.8 m with 1.1 m to the edge. -botSwordNoCool: as round 4.
        static readonly bool NoCool = System.Array.IndexOf(BotPlayConfig.Args, "-botSwordNoCool") >= 0;
        float moveCool;

        // Malice (JY 12-20: "사람처럼 악의적으로 상대를 괴롭히려"): a person picks on whoever is hurt or down near them. A foe within
        // 7 m that is down (ragdolled) or past half its hurt meter becomes the target for 3 - 5 s - often for an aggressive bot or
        // a charger, now and then for a plain one, seldom for a careful one - kept over the dummy brain's own pick at every look.
        // Logged as hunts (a victim picked) and hovers (looks spent within 2 m of a downed target). -botSwordNoMalice: off.
        static readonly bool NoMalice = System.Array.IndexOf(BotPlayConfig.Args, "-botSwordNoMalice") >= 0;
        SwordFightPawn focus;
        float focusLeft;
        public int Hunts, Hovers;

        void Malice(SwordFightGame game, float looked)
        {
            if (NoMalice || FTarget == null || Me.Pawn == null) return;
            focusLeft -= looked;
            if (focus != null && (focusLeft <= 0f || !focus.Alive || focus.Pawn == null)) focus = null;
            var hips = Me.Pawn.Hips.position;
            if (focus == null)
            {
                float want = Persona.Style == "aggressive" ? .5f : Persona.Style == "charger" ? .35f : Persona.Style == "plain" ? .15f
                           : Persona.Style == "opportunist" ? .9f : Persona.Style == "showoff" ? .5f : Persona.Style == "rusher" ? .35f
                           : Persona.Style == "team" || Persona.Style == "kiter" ? .2f : .05f;
                SwordFightPawn best = null;
                float bestScore = 0f;
                foreach (var f in game.Fighters.Values)
                {
                    if (f == null || f == Me || !f.Alive || f.Pawn == null || f.Pawn.Hips == null || f.Pawn.Team == Me.Pawn.Team) continue;
                    Vector3 rel = f.Pawn.Hips.position - hips;
                    rel.y = 0f;
                    float d = rel.magnitude;
                    bool down = f.Pawn.State != PawnState.Active;
                    if (d > 7f || (!down && f.Hurt < 50f)) continue;
                    float score = (down ? 100f : f.Hurt) - d * 6f;
                    if (score > bestScore) { bestScore = score; best = f; }
                }
                if (best == null || !Chance(want * Mathf.Min(1f, looked * 4f))) return;
                focus = best;
                focusLeft = Range(3f, 5f);
                Hunts++;
            }
            FTarget.SetValue(inner, focus);
            if (focus.Pawn.State != PawnState.Active)
            {
                Vector3 rel = focus.Pawn.Hips.position - hips;
                rel.y = 0f;
                if (rel.magnitude < 2f) Hovers++;
            }
        }

        // Round 6: each type's own way between cuts (-botSwordTypes). Counted per bot: holds (a counter-fighter waiting at the
        // edge of reach for the other to swing), kites (a kiter's step out after its own cut), waits (an opportunist keeping
        // out of a fight that is not yet worth it), regroups (a team player going back to a friend), avoids (a survivor
        // keeping its distance while many are left).
        public int Holds, Kites, Waits, Regroups, Avoids;
        public float PushS;

        bool LastPush(SwordFightGame game)
        {
            var m = game.Match;
            if (m == null) return false;
            if (m.Phase == SwordPhase.SuddenDeath) return true;
            int mine = Me.Pawn.Team == 0 ? m.White : m.Black, theirs = Me.Pawn.Team == 0 ? m.Black : m.White;
            return m.Remaining < 30f && mine < theirs;
        }
        bool wasAttacking, foeWasSwinging;
        float holdFor;

        bool TypeMoves(SwordFightGame game, SwordFightPawn target, Vector3 way, float dist, bool busy, bool cutEnded, bool foeCutEnded)
        {
            if (NoMoves || busy || Me.Charging) return false;
            var hips = Me.Pawn.Hips.position;
            int foes = 0, friends = 0, foesAlive = 0;
            Vector3 away = Vector3.zero, friendAt = Vector3.zero;
            float friendD = float.MaxValue;
            bool targetEngaged = false;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f == Me || f.Pawn == null || !f.Alive) continue;
                Vector3 rel = f.Pawn.Hips.position - hips;
                rel.y = 0f;
                float d = rel.magnitude;
                if (f.Pawn.Team == Me.Pawn.Team)
                {
                    if (d < friendD) { friendD = d; friendAt = f.Pawn.Hips.position; }
                    if (d < CrowdR) friends++;
                    Vector3 ft = target.Pawn.Hips.position - f.Pawn.Hips.position;
                    ft.y = 0f;
                    if (ft.magnitude < 2.5f) targetEngaged = true;
                }
                else
                {
                    foesAlive++;
                    if (d < CrowdR) { foes++; away -= rel / Mathf.Max(d, .1f); }
                }
            }
            bool weak = target.Hurt >= 50f || target.Pawn.State != PawnState.Active;
            Vector3 side = Vector3.Cross(Vector3.up, way) * (Chance(.5f) ? 1f : -1f);
            // hurt and pressed: everyone but the rusher and the showoff backs off a moment
            if (moveCool <= 0f && Persona.Style != "rusher" && Persona.Style != "showoff" && Me.Hurt > HurtBack && dist < 2.4f && Chance(.3f))
                if (Go(game, -way, way, .8f + Range(0f, .4f), true, 1.1f)) { Retreats++; moveCool = Range(2f, 3.5f); return true; }
            switch (Persona.Style)
            {
                case "rusher":
                    return false;
                case "showoff":
                    // in close, round and round its target, then in
                    if (moveCool <= 0f && dist > 1.4f && dist < 2.6f && target.Protection <= 0f && Chance(.35f))
                        if (Go(game, (side + way * .1f).normalized, way, .35f + Range(0f, .3f), false)) { Circles++; moveCool = Range(.8f, 1.6f); return true; }
                    return false;
                case "counter":
                    // the other's cut just missed: in now (the dummy's next cut comes at once)
                    if (foeCutEnded && dist < 3.2f) { if (FCutIn != null) FCutIn.SetValue(inner, 0f); return false; }
                    // at the edge of reach, waiting for the other to swing: a small side-step, eyes on it
                    // (not for ever: after 2 - 3 s with nothing coming it goes in itself, and holds again 2 s later)
                    if (dist > 1.7f && dist < 3.4f && !target.Attacking && target.Protection <= 0f && !weak && moveCool <= 0f && Chance(.75f))
                    {
                        if (holdFor <= 0f) holdFor = Range(2f, 3f);
                        if (Go(game, (side * .6f - way * .2f).normalized, way, .25f + Range(0f, .2f), false))
                        {
                            Holds++;
                            holdFor -= .35f;
                            if (holdFor <= 0f) moveCool = 2f;
                            return true;
                        }
                    }
                    return false;
                case "kiter":
                    // out after its own cut, then back in
                    if (cutEnded && Chance(.8f))
                        if (Go(game, (-way + side * .4f).normalized, way, .7f + Range(0f, .3f), true, 1.1f)) { Kites++; moveCool = Range(.6f, 1.2f); return true; }
                    if (moveCool <= 0f && dist > 1.8f && dist < 3.2f && Chance(.3f))
                        if (Go(game, (side + way * .25f).normalized, way, .4f + Range(0f, .3f), false)) { Circles++; moveCool = Range(1f, 2f); return true; }
                    return false;
                case "opportunist":
                    // not worth it yet: its target fresh and nobody of its side on it - keep 4 - 5 m off, round it
                    if (!weak && !targetEngaged && dist < 4.5f && Chance(.85f))
                    {
                        Vector3 dir = dist < 3.8f ? (-way + side * .5f).normalized : side;
                        if (Go(game, dir, way, .4f + Range(0f, .3f), dist < 3f, 1f)) { Waits++; return true; }
                    }
                    return false;
                case "team":
                    // alone and a friend near: back to it before the next fight
                    if (moveCool <= 0f && friends == 0 && friendD < 12f && friendD > 3.5f && dist > 3f)
                    {
                        Vector3 to = friendAt - hips;
                        to.y = 0f;
                        if (Go(game, to.normalized, to.normalized, .7f + Range(0f, .4f), true)) { Regroups++; moveCool = Range(1.5f, 2.5f); return true; }
                    }
                    if (moveCool <= 0f && foes >= 2 && friends < foes && Chance(.5f) && away.sqrMagnitude > .01f)
                        if (Go(game, away.normalized, way, .8f, true, 1.1f)) { Retreats++; moveCool = Range(2.5f, 4f); return true; }
                    return false;
                case "survivor":
                    // while many are left it keeps away; once few are left (or its target is weak) it fights
                    if (foesAlive > 2 && !weak && dist < 4f && Chance(.8f))
                    {
                        Vector3 dir = foes >= 2 && away.sqrMagnitude > .01f ? away.normalized : (-way + side * .6f).normalized;
                        if (Go(game, dir, way, .5f + Range(0f, .4f), dist < 2.5f, 1.1f)) { Avoids++; return true; }
                    }
                    return false;
            }
            return false;
        }

        // A move held for `time` (the inner brain rests meanwhile), if the floor goes on that way.
        bool Go(SwordFightGame game, Vector3 dir, Vector3 face, float time, bool sprint, float edgeKeep = .6f)
        {
            var floor = SwordFightEdgeFloor.Current;
            var p = Me.Pawn.Hips.position + dir * (sprint ? 1.8f : 1.3f);
            if (floor != null && (!floor.OnFloor(p) || (floor.Nearest(p, out var hit) && hit.distance < edgeKeep))) return false;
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
                case "rusher":
                    if (FCutIn != null && FCutIn.GetValue(inner) is float rc && rc > .3f) FCutIn.SetValue(inner, rc * .6f);
                    if (FPauseLeft != null) FPauseLeft.SetValue(inner, 0f);
                    break;
                case "showoff":
                    if (FChargeIn != null && FChargeIn.GetValue(inner) is float sh && sh > .4f) FChargeIn.SetValue(inner, .4f);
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
