using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Turns at a rope (WayPilot.Ropes.cs): one at a time walks up to a take spot; the rest wait out of its lane, first come
    // first served. Without it a crowd at one rope never took it (s1 banquet hall i0: the west chandelier of the second rank
    // fell at 110 s, the field all went for the east one, six to eight bots stood within 1.5 m of its spot, each turned the
    // wrong way or yielding to one on the spot, and every beat was put off - 287 "next" put-offs, one take in 60 s, 13
    // no_progress rescues at the two candle beams).
    public sealed partial class WayPilot
    {
        sealed class RopeTurn
        {
            public RopeLine Rope;
            public Vector3 Spot;
            public WayPilot Who;                                            // whose turn it is, null none
            public double Since, WhoSeen;
            public readonly Dictionary<WayPilot, double> Ticket = new Dictionary<WayPilot, double>();   // when each joined the queue
            public readonly Dictionary<WayPilot, double> Seen = new Dictionary<WayPilot, double>();     // when each last waited
        }

        // (every pilot's: the bots of one world share the ropes; a rope gone with its round leaves its turns behind)
        static readonly List<RopeTurn> ropeTurns = new List<RopeTurn>();
        // A turn is one take spot of a rope, and every spot within this of it (two at once there walk into each other).
        const float TurnSpot = 2.2f;

        RopeTurn turnIn;
        double turnQueuedAt = -99, turnLastWait = -99;
        Vector3 turnPlace;
        double turnPlaceAt = -99;
        bool turnLogged;

        // Waiting in a queue for a rope (the safety net could count it as a boat queue: WayPilot.Queued).
        public bool RopeQueued => leap != null && leap.Rope != null && now - turnLastWait < .5;

        static RopeTurn TurnAt(RopeLine rope, Vector3 spot)
        {
            for (int i = ropeTurns.Count - 1; i >= 0; i--)
            {
                var t = ropeTurns[i];
                if (t.Rope == null) { ropeTurns.RemoveAt(i); continue; }   // (destroyed with its round)
                if (t.Rope == rope && Flat(t.Spot - spot).sqrMagnitude < TurnSpot * TurnSpot) return t;
            }
            var made = new RopeTurn { Rope = rope, Spot = spot };
            ropeTurns.Add(made);
            return made;
        }

        // Out of the queue (it took the rope, or gave the way up): the next one's turn at once.
        void RopeTurnLeave()
        {
            var t = turnIn;
            turnIn = null;
            turnLogged = false;
            hereLogged = false;
            passLogged = false;
            backLogged = false;
            if (t == null) return;
            t.Ticket.Remove(this);
            t.Seen.Remove(this);
            if (t.Who == this) t.Who = null;
        }

        // Is it this one's turn at the rope? Joins the queue if not in it.
        bool RopeTurnMine(Leap l, WayMap.RopeWay w, double T)
        {
            var t = TurnAt(w.Rope, l.Take);
            if (turnIn != t) { RopeTurnLeave(); turnIn = t; }
            if (!t.Ticket.ContainsKey(this)) t.Ticket[this] = T;
            t.Seen[this] = T;
            // (the one whose turn it was stopped waiting - it took the rope, fell, gave it up - or the clock started again)
            if (t.Who != null && (T - t.WhoSeen > .75 || T < t.WhoSeen - 1.0)) t.Who = null;
            // (two beats and some to get there the right way round, then to the back of the queue: one that cannot make it
            // must not keep the rope from the rest)
            if (t.Who == this && T - t.Since > 2.0 * Mathf.Max(1f, w.Cycle) + 3.0)
            {
                world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "turn_over").F("held_s", (float)(T - t.Since), "0.#")
                     .I("queue", t.Ticket.Count - 1).V("pos", feet).End();
                t.Who = null;
                t.Ticket[this] = T;
            }
            if (t.Who == null)
            {
                WayPilot first = null;
                double best = double.MaxValue;
                var gone = new List<WayPilot>();
                foreach (var kv in t.Ticket)
                {
                    if (!t.Seen.TryGetValue(kv.Key, out double seen) || T - seen > 1.0 || seen > T + 1.0) { gone.Add(kv.Key); continue; }
                    if (T - seen > .5) continue;
                    if (kv.Value < best) { best = kv.Value; first = kv.Key; }
                }
                foreach (var g in gone) { t.Ticket.Remove(g); t.Seen.Remove(g); }
                if (first != null) { t.Who = first; t.Since = T; t.WhoSeen = T; first.turnGiven = true; }
            }
            if (t.Who == this) t.WhoSeen = T;
            return t.Who == this;
        }

        bool turnGiven;

        // Where to wait for its turn: beside the spot, clear of the lane it is walked into along (behind it) and of the
        // rope's own swing, on the most floor with the fewest others there.
        Vector3 RopeQueuePlace(Vector3 spot, Vector3 face, double T)
        {
            if (T - turnPlaceAt < 1.0 && T >= turnPlaceAt) return turnPlace;
            turnPlaceAt = T;
            var side = Vector3.Cross(Vector3.up, face).normalized;
            Vector3 best = RopeAside(spot, face);
            float most = float.NegativeInfinity;
            // (R7: and further back from the spot's line, where that is further from the drop - the take spot is at the edge,
            // and a queue at the great chandelier's rim beside it was pressed off it; WayPilot.RopeBack.cs)
            for (int i = 0; i < 18; i++)
            {
                float sgn = (i & 1) == 0 ? 1f : -1f, across = 1.3f + .5f * ((i >> 1) % 3), back = .6f * (i / 6);
                var p = spot + side * sgn * across - face * back;
                int n = map.NodeNear(p, .3f, .5f);
                if (n < 0 || map.Shut[n]) continue;
                float score = Mathf.Min(map.Edge[n], 1.2f) - .6f * Crowd(map.P[n], .55f) - .15f * across - .1f * back
                              + .8f * map.RopeLandingClear(map.P[n], 1.2f)    // (R8: off the ropes' landings - WayMap.RopeLandings.cs)
                              + 2f * Mathf.Min(map.RopeSweepClear(n), 1f);    // (R10: and out of the ropes' riders' way)
                if (score <= most) continue;
                most = score;
                best = map.P[n];
            }
            turnPlace = best;
            return best;
        }

        // Not its turn: out of the way, the beat kept ahead of the clock. True: handled (or given up: leap null).
        bool RopeQueue(ref PawnInput input, Leap l, WayMap.RopeWay w, Vector3 face, double T)
        {
            if (RopeTurnMine(l, w, T))
            {
                if (turnGiven)
                {
                    turnGiven = false;
                    // (its own time to get there from here on; the put-off clock too)
                    if (turnLogged)
                        world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "turn").F("waited_s", (float)(T - turnQueuedAt), "0.#")
                             .I("queue", turnIn.Ticket.Count - 1).F("from_spot", Flat(l.Take - feet).magnitude, "0.##").V("pos", feet).End();
                    if (turnLogged) l.Since = T;
                    turnLogged = false;
                }
                return false;
            }
            turnGiven = false;
            turnLastWait = T;
            if (!turnLogged)
            {
                turnLogged = true;
                turnQueuedAt = T;
                RopeWaits++;
                world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "queue").I("queue", turnIn.Ticket.Count - 1)
                     .F("from_spot", Flat(l.Take - feet).magnitude, "0.##").V("pos", feet).End();
            }
            Intent = "밧줄 줄 서기";
            WaitSeconds += Time.deltaTime;
            GoTo(ref input, RopeQueuePlace(l.Take, face, T), Flat(l.Take - feet).magnitude < 1f ? 2.4f : 1.6f, false);   // (off the spot quickly)
            input.aim = face;
            input.grab = false;
            if (w.Cycle > 1f) while (l.At < T + .5) l.At += w.Cycle;
            // (a queue that never moves: given up, a new plan)
            if (T - turnQueuedAt > 60.0) { RopeTurnLeave(); Cancel("no_turn"); }
            return true;
        }
    }
}
