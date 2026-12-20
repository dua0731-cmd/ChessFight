using UnityEngine;

namespace ChessFight.BotPlay
{
    // The walk up to a rope's take spot (WayPilot.Ropes.cs), s5 banquet hall i0: at the second candle beam the east rope
    // (the west one had fallen) was taken once in 220 s with a queue of up to 8. Each bot given the turn (1) went aside at
    // once (8 of 13 turns: "aside" right after "turn") for a queued bot still standing on or by the spot - queued bots
    // stood 0.06 - 0.4 m from it as the turn came - and (2) came up the line too fast or too far to one side: put-offs at
    // 0.6 - 0.9 m from the spot, facing the rope's way within 60 degrees, either 0.6 m past it (the lined walk at up to
    // 0.8 of a run went through it) or 0.3 - 0.45 m to one side (lined only within 0.15 m: else back round to the stage).
    // Every turn ran out its 13 s (13 turn_over) and 9 bots were moved on there by the safety net.
    public sealed partial class WayPilot
    {
        // Lined up for the walk in within this of the line (corrected on the way: the side error counts twice in the step).
        const float LinedAside = .3f;
        bool passLogged;

        // Somebody else on the spot - but not one queued for this rope: it is on its way off to its place in the queue,
        // and the one whose turn it is walks on in.
        bool AheadUnqueued(Vector3 at, float r, float mine)
        {
            foreach (var o in world.Bots)
            {
                if (o.Pawn == null || o.Pawn.Hips == null || o.Pawn.OnRope || !o.Pawn.Grounded) continue;
                var h = o.Pawn.Hips.position;
                if ((h - hips).sqrMagnitude < .0025f || Mathf.Abs(h.y - stand - at.y) > .9f) continue;
                float q = Flat(h - at).magnitude;
                if (q >= r || q >= mine) continue;
                if (QueuedHere(h))
                {
                    if (!passLogged)
                    {
                        passLogged = true;
                        world.Line("way_rope")?.S("bot", name).I("sec", section).S("what", "pass_queued").F("from_spot", mine, "0.##").V("pos", feet).End();
                    }
                    continue;
                }
                return true;
            }
            return false;
        }

        // Its take moment on the rope's present beat (the map works a rope's ways out again when its swing changes its
        // timing - the banquet's relief holds every chandelier at its ends: WayMap.RopesRetime.cs): the nearest take of the
        // beat, not one already gone.
        void RopeOnBeat(Leap l, WayMap.RopeWay w, double T)
        {
            if (w.Cycle <= 1f) return;
            double n = System.Math.Round((l.At - w.Take) / w.Cycle), at = w.Take + n * w.Cycle;
            if (System.Math.Abs(at - l.At) < .05) return;
            while (at < T - .3) at += w.Cycle;
            l.At = at;
        }

        // A pawn (by its hips) of a bot waiting in this one's rope queue now.
        bool QueuedHere(Vector3 h)
        {
            var t = turnIn;
            if (t == null) return false;
            foreach (var kv in t.Seen)
            {
                var p = kv.Key;
                if (p == this || p == t.Who || now - kv.Value > .5 || kv.Value > now + 1.0) continue;
                if ((p.hips - h).sqrMagnitude < .0025f) return true;
            }
            return false;
        }
    }
}
