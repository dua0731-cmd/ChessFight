using ChessFight.RagdollLab;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // Out from under what is about to come down on it or past it, as anybody goes who sees the shadow of a chandelier, the ring of a
    // shooting star or a hole's glow: waiting or on its way to a piece's first place, up to the moment it sets off (of the 23 blows
    // the staircase dealt out in a match 17 were chandeliers, on bots that ran to a place under one or stood there, 12-25). It stays
    // where it is while only the way ahead is not clear, goes aside where that is, throws itself out of it when there is no time to
    // walk, and goes on when it is over.
    public sealed partial class RoutePilot
    {
        const float Foresees = 1.2f;                  // s ahead that it looks: a chandelier's shadow shows 1.4 s before, a star's ring 1 s
        const float DodgeWalk = 3f;                   // m/s
        Clip about;                                   // the last piece it was on: what comes down near it is known by that
        double dodgeLook, dodgeTill = -1;
        Vector3 dodgeTo, dodgeFling;
        bool dodged, dodgeMild;                       // it is there; that place is only out of the middle of it
        bool flung;                                   // it dives this step
        public int Dodges, Flings;

        // `back`: the place it is going to or waits at, `left`: s till it goes on from there (0: it stays where it is).
        bool Dodge(ref PawnInput input, Clip by, double T, Vector3 back = default, float left = 0f)
        {
            if (!ground || by == null || by == stood && clip == null && by.R[by.R.Length - 1].Kind == On.Mover) return false;
            if (T >= dodgeLook || T < dodgeLook - 1.0)
            {
                dodgeLook = T + .1;
                bool away = T < dodgeTill;
                var at = StopsAt;
                float here = course.ClearSpot(by, at, T, Foresees), look = left > 0f ? Mathf.Min(Foresees, left) : Foresees;
                if (away && !dodged && here < Foresees)
                {
                    // on its way out of it: still a good place?
                    float good = course.ClearSpot(by, dodgeTo, T + Flat(dodgeTo - hips).magnitude / DodgeWalk, .8f, dodgeMild);
                    if (good < .8f) Escape(by, T, here, true);
                }
                else
                {
                    if ((left > 0f ? course.ClearGoing(by, at, back, T, look, DodgeWalk) : here) >= look) dodgeTill = -1;
                    else if (here < Foresees) Escape(by, T, here, away);
                    else
                    {
                        // (over there it would run into it: here till it has come down)
                        if (!dodged || !away) { dodgeTo = at; dodged = true; }
                        dodgeTill = T + .25;
                    }
                }
            }
            if (T >= dodgeTill) return false;
            Intent = "피하기";
            Flees = true;
            if (dodgeFling != Vector3.zero)
            {
                input.move = input.aim = dodgeFling;
                input.shove = flung = true;
                dodgeFling = Vector3.zero;
                dodgeTill = -1;
                return true;
            }
            // (there it stands, more or less)
            dodged = Flat(dodgeTo - StopsAt).magnitude < (dodged ? .5f : .2f);
            if (!dodged) GoTo(ref input, dodgeTo, 3.6f);
            return true;
        }

        // To the nearest place out of it, or that way in a dive (`calm`: s till it comes).
        void Escape(Clip by, double T, float calm, bool away)
        {
            dodged = false;
            dodgeFling = Vector3.zero;
            string how = "walk";
            if (course.Aside(by, hips, vel, T, Me, out dodgeTo, out dodgeMild))
            {
                if (!away) Dodges++;
                dodgeTill = T + 1.3;
            }
            else if (calm > .12f && calm < .9f && !exhausted && breath > .2f && course.FlingAside(by, hips, OwnVel, T, out dodgeFling))
            {
                Flings++;
                dodgeTill = T + .3;
                how = "dive";
            }
            else { dodgeTill = -1; how = "none"; }
            if (RouteCourse.Explain)
                world.Line("route_dodge")?.S("bot", name).S("how", how).S("what", course.Why).F("in", calm, "0.#").B("again", away).V("pos", hips - course.Origin).V("to", how == "walk" ? dodgeTo - course.Origin : dodgeFling).End();
        }
    }
}
