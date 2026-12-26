using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Pouch = ChessFight.BotPlay.RouteCourse.Pouches;

namespace ChessFight.BotPlay
{
    // Over the menagerie's ha-ha in a kangaroo's pouch (RouteCourse.Pouches.cs): in the line before the one that takes somebody
    // soonest, into its pouch with a running jump over the lip as it is open, still till it has hopped over and tipped one out.
    public sealed partial class RoutePilot
    {
        const double PouchesFor = 100.0, PouchesOff = 4.0;
        const float PouchRun = 9f;                    // m/s² a run up to the leap has
        const float PouchPull = 3.5f, PouchEase = 1.5f;       // m/s² the air has to give one for it at most, and had better while there is room to run
        static readonly float[] pouchSoon = { 0f, .1f, .2f, .3f, .4f };
        int pouchOf = -1, pouchRank = -1;
        double pouchAt = -1, pouchAsk, pouchSaid;
        bool pouchHop, pouchRuns, pouchRides;

        void LeavePouches(double off = 0.0)
        {
            if (device != Device.Pouches) return;
            course.Roos.Rides.Leave(this);
            course.Roos.Places.Leave(this);
            pouchOf = pouchRank = -1;
            pouchAt = -1;
            pouchHop = pouchRuns = pouchRides = false;
            Release(Device.Pouches, off);
        }

        void TellPouch(string what, Vector3 p, double T) =>
            world.Line("route_pouch")?.S("bot", name).S("what", what).I("roo", pouchOf).I("rank", pouchRank).F("s", (float)(T - deviceFrom), "0.#")
                 .V("vel", vel).V("pos", p).End();

        // True: nothing else steers now.
        bool OnPouches(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Roos;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            if (device != Device.Pouches)
            {
                if (!s.There(p, feet) || !Engage(Device.Pouches, T, "캥거루 주머니 타기")) return false;
                pouchAsk = 0;
            }
            Intent = "캥거루 주머니 타기";
            loose = false;
            if (pawn.OuterFlying)
            {
                // (carried: nothing to steer)
                if (!pouchRides) { pouchRides = true; TellPouch("off", p, T); }
                Intent = "캥거루 주머니 타고 가기";
                Waiting = true;
                s.Places.Leave(this);
                return true;
            }
            if (pouchRides)
            {
                if (!ground && T - lastGround < 6.0) { Waiting = true; return true; }
                TellPouch(s.Over(feet) ? "over" : "lost", p, T);
                LeavePouches();
                return false;
            }
            if (T - deviceFrom > PouchesFor) { TellPouch("long", p, T); LeavePouches(PouchesOff); return false; }
            int within = s.In(p, feet, T);
            if (within >= 0 && (ground || pouchHop && T - pouchAt > .35))
            {
                // (in it: still, as people are, till it goes)
                if (pouchHop || pouchOf != within) { pouchHop = pouchRuns = false; pouchOf = within; TellPouch("in", p, T); }
                s.Rides.Take(within, 0, this, T);
                s.Places.Leave(this);
                pouchRank = -1;
                Waiting = true;
                input.move = Vector3.zero;
                input.aim = Flat(s.Ahead(within));
                return true;
            }
            if (pouchHop)
            {
                float since = (float)(T - pouchAt);
                // (on its rim: on into it, that is no floor)
                bool rim = ground && since < 1.6f && s.Rim(p, feet, pouchOf);
                if (!ground || since < .3f || rim)
                {
                    if (ground && since > .08f && since < .2f) input.jump = jumped = true;      // (it did not take: again)
                    s.Rides.Take(pouchOf, 0, this, T);
                    float rem = Mathf.Max(.1f, Pouch.Air - since);
                    var want = Vector3.ClampMagnitude(Flat(s.Seat(pouchOf) - p) / rem, WayMap.SprintTop);
                    var ask = want + (want - Flat(vel)) * .7f;
                    Move(ref input, ask, ask.magnitude > 2.4f);
                    if (want.sqrMagnitude > .04f) input.aim = want.normalized;
                    return true;
                }
                pouchHop = false;
                TellPouch("missed", p, T);
                s.Rides.Leave(this);
            }
            if (!s.There(p, feet)) { if (!ground && T - lastGround < 1.2) return true; TellPouch("away", p, T); LeavePouches(); return false; }
            AtPouches(ref input, s, pawn, p, T, ref jumped);
            return true;
        }

        // In its place in a line; off from the first one as the pouch takes somebody.
        void AtPouches(ref PawnInput input, Pouch s, RagdollPawn pawn, Vector3 p, double T, ref bool jumped)
        {
            if (pouchOf < 0 || pouchRank < 0 || T >= pouchAsk || !s.Places.Open(pouchOf, pouchRank, this, T))
            {
                pouchAsk = T + .3;
                int best = -1, rank = -1;
                float least = float.MaxValue;
                for (int i = 0; i < s.Count; i++)
                {
                    // (somebody in it, or on the way in: the time after)
                    bool gone = s.Full(i, pawn) || !s.Rides.Open(i, 0, this, T);
                    for (int k = 0; k < Pouch.Ranks; k++)
                    {
                        if (!s.Places.Open(i, k, this, T)) continue;
                        float walk = Flat(s.Place(i, k) - p).magnitude / 3.5f, at = walk + .9f;
                        if (gone) at = Mathf.Max(at, s.Shuts(i, T));
                        at += s.Next(i, T + at);
                        float cost = at + s.Cycle * k + .3f * walk - (i == pouchOf && k <= pouchRank ? 1f : 0f);
                        if (cost < least) { least = cost; best = i; rank = k; }
                        break;
                    }
                }
                if (best != pouchOf || rank != pouchRank) s.Places.Leave(this);
                pouchOf = best;
                pouchRank = rank;
            }
            Waiting = true;
            if (pouchOf < 0) { loose = true; StandBy(ref input, Spaced(hips), -s.Ahead(0)); return; }
            s.Places.Take(pouchOf, pouchRank, this, T);
            if (pouchRank == 0 && !s.Full(pouchOf, pawn) && s.Rides.Open(pouchOf, 0, this, T) && LeapsIn(ref input, s, p, T, ref jumped)) return;
            pouchRuns = false;
            loose = pouchRank > 0 || s.Next(pouchOf, T) > 2.5f;
            StandBy(ref input, course.Origin + AtHeight(s.Place(pouchOf, pouchRank), p.y), -s.Ahead(pouchOf), 3f, .35f);
        }

        // Off into the pouch now, or after the few steps there is still room for.
        bool LeapsIn(ref PawnInput input, Pouch s, Vector3 p, double T, ref bool jumped)
        {
            var seat = s.Seat(pouchOf);
            var to = Flat(seat - p);
            float d = to.magnitude;
            if (d > Pouch.Far + 1.2f || d < Pouch.Near || !s.From(pouchOf, p)) return false;
            float soon = -1f;
            foreach (float run in pouchSoon)
            {
                Vector3 from = p, v = Flat(vel);
                if (run > 0f)
                {
                    v = Vector3.ClampMagnitude(v + to / d * (PouchRun * run), WayMap.RunTop);
                    from = p + (Flat(vel) + v) * (.5f * run);
                }
                float left = Flat(seat - from).magnitude;
                if (left < Pouch.Near) break;
                if (left > Pouch.Far || !s.Takes(pouchOf, T + run + Pouch.Air)) continue;
                float needs = 2f * Flat(seat - from - v * Pouch.Air).magnitude / (Pouch.Air * Pouch.Air);
                if (needs > (left < Pouch.Near + .25f || run > 0f && pouchRuns ? PouchPull : PouchEase)) continue;
                soon = run;
                break;
            }
            if (soon < 0f) return false;
            Waiting = false;
            if (soon > 0f)
            {
                if (!pouchRuns) { pouchRuns = true; TellPouch("run", p, T); }
                Move(ref input, to / d * WayMap.RunTop, false);
                return true;
            }
            pouchRuns = false;
            pouchHop = true;
            pouchAt = T;
            input.jump = jumped = true;
            input.aim = to / d;
            input.move = to / d;
            Leaps++;
            s.Rides.Take(pouchOf, 0, this, T);
            TellPouch("hop", p, T);
            return true;
        }
    }
}
