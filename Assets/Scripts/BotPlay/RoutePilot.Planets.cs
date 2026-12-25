using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Sky = ChessFight.BotPlay.RouteCourse.Planets;

namespace ChessFight.BotPlay
{
    // Over the observatory's bowl (RouteCourse.Planets.cs). By the rings: three at a time at the star's rim, on to a platform as it
    // comes by, at once to the side of it where the next ring's will run beside it, and over as it does. By the ball, whoever dares
    // when it is about to dock: on to its top while it stands, and as it rolls back against it by as much as it carries one off.
    // Whoever fell off it once goes by the rings.
    public sealed partial class RoutePilot
    {
        const double PlanetsFor = 75.0, PlanetsOff = 8.0;
        const float PlanetIdle = 2.6f;                // s to the next step from which it has time for somebody else
        const float BallSoon = 5f;                    // s to its docking that somebody waits for the ball
        int planetOn = -1, planetNext = -1, planetSeat = -1, planetFalls;
        double planetFrom, planetTo, planetAsk, planetGo = -1;
        double planetLeapt = double.NegativeInfinity;
        Vector3 planetWay;
        bool planetBall, planetHas, planetRode, planetOver;

        void LeavePlanets(double off = 0.0)
        {
            if (device != Device.Planets) return;
            course.Bowl.Decks.Leave(this);
            course.Bowl.Ball.Leave(this);
            planetOn = planetNext = planetSeat = -1;
            planetGo = -1;
            planetLeapt = double.NegativeInfinity;
            planetBall = planetHas = planetRode = planetOver = false;
            Release(Device.Planets, off);
        }

        void TellPlanet(string what, Vector3 p, double T) =>
            world.Line("route_planet")?.S("bot", name).S("what", what).I("on", planetOn).I("next", planetNext).I("seat", planetSeat).F("s", (float)(T - deviceFrom), "0.#")
                 .F("from", (float)(planetFrom - T), "0.##").V("vel", vel).V("pos", p).End();

        // True: nothing else steers now.
        bool OnPlanets(ref PawnInput input, double T, ref bool jumped)
        {
            var s = course.Bowl;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int on = s.On(p, feet, T);
            bool star = on < 0 && Sky.AtStart(p, feet), rides = on < 0 && !star && s.OnBall(p, feet, T);
            if (device != Device.Planets)
            {
                if (on < 0 && !star && (!rides || Sky.AtEnd(p, feet))) return false;
                if (!Engage(Device.Planets, T, "행성을 갈아타며 건너기")) return false;
                planetOn = planetNext = planetSeat = -1;
                planetGo = -1;
                planetHas = planetBall = planetRode = planetOver = false;
                planetAsk = 0;
            }
            if (Sky.AtEnd(p, feet) && ground)
            {
                if (!planetOver)
                {
                    planetOver = true;
                    TellPlanet("over", p, T);
                    if (planetRode) planetFalls = 0;
                    s.Decks.Leave(this);
                    s.Ball.Leave(this);
                }
                // (the rings leave it at the star's west rim, 4 m from where any way goes on)
                var on7 = Flat(Sky.Onward - p);
                if (on7.magnitude < 1.2f || p.x > Sky.Onward.x) { LeavePlanets(); return false; }
                Waiting = false;
                Move(ref input, on7.normalized * WayMap.SprintTop, true);
                return true;
            }
            if (T - deviceFrom > PlanetsFor) { TellPlanet("long", p, T); LeavePlanets(star ? PlanetsOff : 0.0); return false; }
            Intent = "행성을 갈아타며 건너기";
            if (feet < Sky.Star4.y - 1.3f || !ground && T - lastGround > 1.6)
            {
                if (planetRode) planetFalls++;
                TellPlanet(planetRode ? "off the ball" : "off", p, T);
                LeavePlanets();
                return false;
            }
            if (planetBall && (rides || planetRode)) { OnRoll(ref input, s, p, T); return true; }
            if (!ground && T - planetLeapt < .9) { Waiting = false; Move(ref input, planetWay, true); return true; }
            if (on >= 0) { OnDeck(ref input, s, on, p, T, ref jumped); return true; }
            if (star) { OnStar4(ref input, s, p, T, ref jumped); return true; }
            // (between two of them, or knocked off one)
            if (planetGo >= 0 && T - planetGo < 1.6) StepOver(ref input, s, -2, p, T, ref jumped);
            return true;
        }

        // On star 4: the ball if it is about to dock and has a place, else the next platform that has one.
        void OnStar4(ref PawnInput input, Sky s, Vector3 p, double T, ref bool jumped)
        {
            planetOn = -1;
            planetRode = false;
            var into = new Vector3(-.92f, 0f, .39f);
            if (planetGo >= 0 && T - planetGo > 1.3) { planetGo = -1; planetHas = false; TellPlanet("miss", p, T); }
            if (planetGo < 0 && (T >= planetAsk || !planetHas || !planetBall && T > planetTo - .15))
            {
                planetAsk = T + .3;
                Which(s, p, T);
            }
            Waiting = true;
            if (!planetHas) { StandBy(ref input, Spaced(course.Origin + Sky.Wait(seed & 1, 2)), into); return; }
            if (planetBall)
            {
                s.Ball.Take(0, planetSeat, this, T);
                float till = s.Docks(T, out float leaves);
                var at = Sky.WaitBall(planetSeat);
                Intent = "구르는 행성에 올라타기";
                if (till > .12f || Flat(at - p).magnitude > 1.1f)
                {
                    loose = till > PlanetIdle;
                    StandBy(ref input, course.Origin + at, Sky.Along, keeps: .3f);
                    return;
                }
                if (leaves < .35f) { planetHas = false; s.Ball.Leave(this); return; }
                Waiting = false;
                if (planetGo < 0) { planetGo = T; TellPlanet("ball", p, T); }
                OnRoll(ref input, s, p, T);
                return;
            }
            s.Decks.Take(planetNext, planetSeat, this, T);
            float left = (float)(planetFrom - T);
            loose = left > PlanetIdle;
            // (over its rim before it has gone on again?)
            float run = Mathf.Max(0f, Flat(s.Deck(planetNext, T + .3) - p).magnitude - Sky.DeckR - .15f) / 3f;
            if (planetGo < 0 && (left > .05f || T + run > planetTo - .05))
            {
                if (left <= .05f) planetHas = false;
                StandBy(ref input, course.Origin + Sky.Wait(planetSeat, left < 4.2f ? 0 : left < 8.2f ? 1 : 2), into, keeps: .35f);
                return;
            }
            Waiting = false;
            if (planetGo < 0) { planetGo = T; TellPlanet("board", p, T); }
            StepOver(ref input, s, -1, p, T, ref jumped);
        }

        // Which way, and which place there.
        void Which(Sky s, Vector3 p, double T)
        {
            bool had = planetHas, ball = planetBall;
            int next = planetNext, seat = planetSeat;
            planetHas = false;
            // the rings: the soonest platform it is at the rim for, with a place
            double from = double.PositiveInfinity, to = from;
            int deck = -1, place = -1;
            float walk = Flat(Sky.Wait(0, 0) - p).magnitude / 2.6f;
            for (int n = 0; n < Sky.Each; n++)
            {
                double t = T;
                for (int lap = 0; lap < 2; lap++)
                {
                    if (!s.FromShore(n, t, Mathf.Max(.35f, walk), out double a, out double b)) break;
                    t = b + .5;
                    if (a >= from) break;
                    // (a place is claimed for the next time it comes by, not for a round later)
                    if (a - T > 11.5) break;
                    int k = had && !ball && next == n && s.Decks.Open(n, seat, this, T) ? seat : -1;
                    for (int i = 0; i < Sky.Seats && k < 0; i++) if (s.Decks.Open(n, i, this, T)) k = i;
                    if (k < 0) break;
                    from = a; to = b; deck = n; place = k;
                    break;
                }
            }
            // the ball: about to dock, a place on it, and somebody who dares
            float docks = s.Docks(T, out float leaves), dares = ((uint)seed * 2654435761u >> 8 & 255) / 255f;
            int rider = ball && had && s.Ball.Open(0, seat, this, T) ? seat : s.Ball.Open(0, 0, this, T) ? 0 : s.Ball.Open(0, 1, this, T) ? 1 : -1;
            float there = rider >= 0 ? Flat(Sky.WaitBall(rider) - p).magnitude / 2.6f : 99f;
            if (rider >= 0 && planetFalls == 0 && docks < BallSoon * (.5f + dares) && leaves > there + .45f && (ball && had || dares > .3f))
            {
                if (deck >= 0) s.Decks.Leave(this);
                planetHas = planetBall = true;
                planetSeat = rider;
                planetNext = -1;
                planetFrom = T + docks;
                planetTo = T + leaves;
                s.Ball.Take(0, rider, this, T);
                return;
            }
            if (ball) s.Ball.Leave(this);
            planetBall = false;
            if (deck < 0) return;
            if (had && !ball && (next != deck || seat != place)) s.Decks.Leave(this);
            planetHas = true;
            planetNext = deck;
            planetSeat = place;
            planetFrom = from;
            planetTo = to;
            s.Decks.Take(deck, place, this, T);
        }

        // On a platform: to its side that the next one will run beside, and over when it does.
        void OnDeck(ref PawnInput input, Sky s, int on, Vector3 p, double T, ref bool jumped)
        {
            planetBall = false;
            if (on != planetOn)
            {
                bool meant = on == planetNext;
                planetOn = on;
                planetGo = -1;
                planetHas = false;
                if (!meant || planetSeat < 0 || !s.Decks.Open(on, planetSeat, this, T)) planetSeat = FreeSeat(s, on, T);
                planetAsk = 0;
            }
            if (planetSeat >= 0) s.Decks.Take(on, planetSeat, this, T);
            // (not over the rim after one that will have gone on again: the next one, then)
            if (planetGo >= 0 && (T > planetTo + Sky.LeapOver + .2 || ground && T + s.Needs(on, planetNext, p, T, System.Math.Max(T, planetTo)) > planetTo + Sky.LeapOver + .1)) { planetGo = -1; planetHas = false; TellPlanet("late", p, T); }
            if (planetGo < 0 && (!planetHas || T >= planetAsk || T > planetTo - .3))
            {
                bool had = planetHas;
                planetAsk = T + .5;
                double end = s.Way(on, T, this, T, out planetNext, out planetFrom, out planetTo, p);
                planetHas = end < double.PositiveInfinity;
                if (!had && planetHas) TellPlanet("on", p, T);
            }
            Waiting = true;
            if (!planetHas) { var mid = s.Deck(on, T); if (Flat(mid - p).magnitude > .4f) Move(ref input, Flat(mid - p) * 3f, false); return; }
            float left = (float)(planetFrom - T);
            var stand = s.Stand(on, Mathf.Max(0, planetSeat), planetNext, planetFrom, T);
            var facing = Flat((planetNext >= 0 ? s.Deck(planetNext, planetFrom) : Sky.Star7) - s.Deck(on, planetFrom)).normalized;
            if (planetGo < 0 && left > .02f)
            {
                loose = left > PlanetIdle;
                var d = Flat(stand - p);
                if (d.magnitude > (settledHere ? .28f : .12f)) { settledHere = false; Move(ref input, Vector3.ClampMagnitude(d * 5f, left < 1.2f ? 3f : 2f), false); }
                else settledHere = true;
                input.aim = facing;
                return;
            }
            Waiting = false;
            if (planetGo < 0)
            {
                planetGo = T;
                if (planetNext >= 0)
                {
                    // (a place on that one: its own there till it is over)
                    int k = FreeSeat(s, planetNext, T);
                    if (k >= 0) { planetSeat = k; s.Decks.Take(planetNext, k, this, T); }
                }
                TellPlanet("step", p, T);
            }
            StepOver(ref input, s, on, p, T, ref jumped);
        }

        bool settledHere;

        int FreeSeat(Sky s, int deck, double T)
        {
            for (int i = 0; i < Sky.Seats; i++) if (s.Decks.Open(deck, i, this, T)) return i;
            return -1;
        }

        // From where it is (a platform; -1: star 4) to its place on the next one, there as that one goes on: at a run where the edges
        // touch, with a leap where they do not, and not over its own rim when that is too far as well.
        void StepOver(ref PawnInput input, Sky s, int on, Vector3 p, double T, ref bool jumped)
        {
            Vector3 to, at;
            if (on >= -1 && ground)
            {
                float rim = on >= 0 ? Sky.DeckR - Flat(p - s.Deck(on, T)).magnitude : Sky.R4 - Flat(p - Sky.Star4).magnitude;
                float gap = (planetNext >= 0 ? Flat(s.Deck(planetNext, T) - p).magnitude - Sky.DeckR : Flat(Sky.Star7 - p).magnitude - Sky.R7) - Mathf.Max(0f, rim);
                if (rim < .4f && gap > .42f)
                {
                    if (!s.Leaps(planetNext, p, carried, T, out planetWay)) { Move(ref input, Vector3.zero, true); return; }
                    TellPlanet("leap", p, T);
                    planetLeapt = T;
                    input.jump = jumped = true;
                    Move(ref input, planetWay, true);
                    return;
                }
            }
            if (planetNext >= 0)
            {
                at = s.Deck(planetNext, T);
                // (a little way on to it, on the side it comes from: what is next is seen when it is there)
                var side = Flat(p - at);
                to = at + side.normalized * Mathf.Min(side.magnitude, .55f);
                float secs = Mathf.Clamp(Flat(to - p).magnitude / 3.2f, .1f, .7f);
                var later = s.Deck(planetNext, T + secs);
                var own = (Flat(later - at) + Flat(to - p)) / secs - carried;
                Move(ref input, Vector3.ClampMagnitude(own, WayMap.SprintTop), true);
                return;
            }
            at = Sky.Star7;
            var q = Flat(p - at);
            to = at + q.normalized * (Sky.R7 - 1f);
            Move(ref input, Flat(to - p).normalized * WayMap.SprintTop - carried, true);
        }

        // On the ball: over its middle, whatever it does under the feet, and off as it stands at star 7.
        void OnRoll(ref PawnInput input, Sky s, Vector3 p, double T)
        {
            Intent = "구르는 행성 위에서 중심 잡기";
            Waiting = false;
            loose = false;
            if (planetSeat >= 0) s.Ball.Take(0, planetSeat, this, T);
            if (!planetRode && s.OnBall(p, p.y - course.Book.Stand, T) && !Sky.AtStart(p, p.y - course.Book.Stand)) { planetRode = true; TellPlanet("ride", p, T); }
            if (planetRode && s.Over(T) && T - planetGo > 3.0)
            {
                var on = Flat(Sky.Star7 - Sky.Along * (Sky.R7 - 1f) - p);
                Move(ref input, on.normalized * 3.2f, true);
                return;
            }
            var crest = s.Crest(T + .06) + Vector3.Cross(Vector3.up, Sky.Along) * (planetSeat == 1 ? .4f : planetSeat == 0 && s.Ball.Free(0, this, T) == 1 ? -.4f : 0f);
            var rolls = s.Rolls(T + .06);
            var own = Flat(rolls) + Vector3.ClampMagnitude(Flat(crest - p) * 3f, 2f) - carried;
            Move(ref input, Vector3.ClampMagnitude(own, WayMap.SprintTop), true);
            // (looks where it is going, not at its feet)
            if (planetRode) input.aim = Sky.Along;
        }
    }
}
