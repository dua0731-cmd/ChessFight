using System.Collections.Generic;
using System.Reflection;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // 왕궁 세탁장, the pieces nobody is on the way to (12-27; why: PawnRushBotRunner.Knight.cs).
    //
    // The roads were one a bot while a team came in together. In a match it comes in over a minute, some never, some are
    // thrown off their road: what is left standing has to be seen and gone for, as a person on a gold tub does who looks
    // round and hops back for the last pawn. The game says which pieces are taken; which of the others somebody is on
    // the way to is read off the team's plans (people's are not known: a piece one of them is after may be gone for twice).
    public sealed partial class PawnRushBotRunner
    {
        static readonly FieldInfo KnightTakenField = typeof(MgKnightPads).GetField("taken", MgInside);

        /// <summary>A bot is on the road while it was seen there this lately (s): one thrown out of the room is not. And its plan
        /// covers the pieces on it only while it gets on: a step in this long.</summary>
        const float KnightGone = 8f, KnightStuck = 15f;
        /// <summary>The longest hop from tub to tub (m): a knight's move, 2.25 m by the root of 5.</summary>
        const float KnightFar = 5.2f;
        /// <summary>A second piece this many hops from the first is fetched on the same way.</summary>
        const int KnightOn = 2;

        // The pieces taken, a bit each. (Not to be read: all but the king's, so that nobody goes back and the king is still taken.)
        static int KnightTaken(KnightWay w) =>
            KnightTakenField != null && KnightTakenField.GetValue(w.Game) is int taken ? taken : ~(1 << w.Game.Road.KingPiece);

        static bool KnightKingLeft(KnightWay w) => (KnightTaken(w) >> w.Game.Road.KingPiece & 1) == 0;

        // The tubs a pad's jump reaches from each.
        static int[][] KnightNear(Vector3[] mid)
        {
            var near = new int[mid.Length][];
            var reach = new List<int>();
            for (int i = 0; i < mid.Length; i++)
            {
                reach.Clear();
                for (int o = 0; o < mid.Length; o++)
                    if (o != i && KFlat(mid[o] - mid[i]).sqrMagnitude < KnightFar * KnightFar) reach.Add(o);
                near[i] = reach.ToArray();
            }
            return near;
        }

        // On the road now, by its plan (not on the gate strip, not thrown out of the room).
        bool KnightOnRoad(Bot o, KnightWay w)
        {
            var k = o.Knight;
            return k != null && k.Way == w && !k.Done && k.Plan.Count > 0 && RaceClock - k.SeenAt < KnightGone;
        }

        // A piece stands on this tub still, and no other bot of the team comes over it on its way.
        bool KnightLeft(Bot b, KnightWay w, int taken, int tub)
        {
            int piece = tub >= 0 ? w.PieceOf[tub] : -1;
            if (piece < 0 || (taken >> piece & 1) != 0) return false;
            foreach (var o in bots)
                if (o != b && o.Team == b.Team && KnightOnRoad(o, w) && RaceClock - o.Knight.StepAt < KnightStuck
                    && o.Knight.Plan.IndexOf(tub, Mathf.Clamp(o.Knight.At, 0, o.Knight.Plan.Count)) >= 0) return false;
            return true;
        }

        bool KnightWants(Bot b, KnightWay w, string[] lane)
        {
            int taken = KnightTaken(w);
            foreach (string name in lane)
                if (KnightLeft(b, w, taken, w.IndexOf(name))) return true;
            return false;
        }

        // How many hops from `from` to every tub (Hops, -1: none) and the tub before each on the way (Before).
        static void KnightReach(KnightWay w, int from)
        {
            for (int i = 0; i < w.Hops.Length; i++) w.Hops[i] = w.Before[i] = -1;
            int head = 0, tail = 0;
            w.Hops[from] = 0;
            w.Queue[tail++] = from;
            while (head < tail)
            {
                int at = w.Queue[head++];
                foreach (int o in w.Near[at])
                {
                    if (w.Hops[o] >= 0) continue;
                    w.Hops[o] = w.Hops[at] + 1;
                    w.Before[o] = at;
                    w.Queue[tail++] = o;
                }
            }
        }

        // The nearest tub (after KnightReach) whose piece is left for this bot and not in `plan` yet, or -1.
        int KnightNearest(Bot b, KnightWay w, int taken, List<int> plan)
        {
            int best = -1;
            for (int t = 0; t < w.Hops.Length; t++)
                if (w.Hops[t] >= 0 && (best < 0 || w.Hops[t] < w.Hops[best]) && (plan == null || !plan.Contains(t)) && KnightLeft(b, w, taken, t)) best = t;
            return best;
        }

        // The hops from the plan's last tub to `to` (after KnightReach from there).
        static void KnightAdd(KnightRun k, int to)
        {
            int at = k.Plan.Count;
            for (int t = to; t >= 0 && k.Way.Hops[t] > 0; t = k.Way.Before[t]) k.Plan.Insert(at, t);
        }

        // Waiting on its gold tub for the game to be done (or its king's tub to come up).
        bool KnightHolds(Bot o, KnightWay w) =>
            KnightOnRoad(o, w) && o.Pawn != null && o.Knight.HoldAt >= 0f && o.Knight.Phase == 0 && o.Knight.At >= 0 && !w.Game.Completed;

        // Where it waits on it: a little off the pad's middle - and with one of the team about to hop off this tub or onto it, well to
        // the side of its line (12-27, a test: one on its way back for a piece stood behind the one that waited here, and that
        // one waited for the piece, for good).
        Vector3 KnightAside(Bot b, KnightRun k)
        {
            var w = k.Way;
            int here = k.Plan[k.At];
            float side = (b.Index & 1) == 0 ? 1f : -1f;
            foreach (var o in bots)
            {
                if (o == b || o.Team != b.Team || !KnightOnRoad(o, w) || KnightHolds(o, w)) continue;
                var ok = o.Knight;
                int from = ok.At >= 0 && ok.At < ok.Plan.Count ? ok.Plan[ok.At] : -1, to = ok.At + 1 < ok.Plan.Count ? ok.Plan[ok.At + 1] : -1;
                if (from < 0 || to < 0 || (from != here && to != here)) continue;
                var line = KFlat(w.Mid[to] - w.Mid[from]).normalized;
                return w.Mid[here] + new Vector3(line.z, 0f, -line.x) * (side * Mathf.Min(.9f, w.Half - .3f));
            }
            return w.Mid[here] + Vector3.right * (side * .45f);
        }

        // One of the team's bots stands on this gold tub or ends its way there.
        bool KnightBound(Bot b, KnightWay w, int gold)
        {
            foreach (var o in bots)
            {
                if (o == b || o.Team != b.Team || !KnightOnRoad(o, w)) continue;
                var plan = o.Knight.Plan;
                if (plan.Count > 1 && plan[plan.Count - 2] == gold) return true;
            }
            return false;
        }

        // The gold tub to come back to (after KnightReach): the nearer one; while the king is to be taken, one that nobody holds.
        int KnightGold(Bot b, KnightWay w)
        {
            bool king = KnightKingLeft(w);
            int best = -1, cost = int.MaxValue;
            foreach (string name in KnightRoad.PressSquares)
            {
                int t = w.IndexOf(name);
                if (t < 0 || w.Hops[t] < 0) continue;
                int c = w.Hops[t] + (king && KnightBound(b, w, t) ? 2 : 0);
                if (c < cost) { cost = c; best = t; }
            }
            return best;
        }

        // A bot that waits on a gold tub: back for a piece nobody is on the way to, or, both on one gold tub and only the king to
        // take, over to the other. True: its plan is a new one, from the tub it stands on.
        bool KnightFetch(Bot b, KnightRun k, float clock)
        {
            var w = k.Way;
            if (k.HoldAt < 0f)
            {
                // (a look round first, no two of them as long)
                k.HoldAt = clock;
                k.Notice = clock + .7f + 1.1f * (((uint)(b.Index * 7919 + k.Hops * 104729 + seed * 31) * 2654435761u >> 16) & 1023) / 1023f;
            }
            if (clock < k.Notice) return false;
            int here = k.Plan[k.At], taken = KnightTaken(w);
            KnightReach(w, here);
            int goal = KnightNearest(b, w, taken, null);
            if (goal >= 0)
            {
                // Another waiting on a gold tub is nearer to it, or as near and of a higher number (the lowest takes the king): that one goes.
                int hops = w.Hops[goal];
                foreach (var o in bots)
                {
                    if (o == b || o.Team != b.Team || !KnightHolds(o, w)) continue;
                    KnightReach(w, o.Knight.Plan[o.Knight.At]);
                    if (w.Hops[goal] >= 0 && (w.Hops[goal] < hops || w.Hops[goal] == hops && o.Index > b.Index)) return false;
                }
                k.Plan.Clear();
                k.Plan.Add(here);
                int first = goal, last = here;
                while (goal >= 0)
                {
                    KnightReach(w, last);
                    KnightAdd(k, goal);
                    last = goal;
                    KnightReach(w, last);
                    goal = KnightNearest(b, w, taken, k.Plan);
                    if (goal >= 0 && w.Hops[goal] > KnightOn) goal = -1;
                }
                int gold = KnightGold(b, w);
                if (gold >= 0 && gold != last) { KnightAdd(k, gold); last = gold; }
                KnightEnd(k, last);
                world?.Line("knight_fetch")?.S("bot", b.Name).I("team", b.Team).S("from", w.Names[here]).S("piece", w.Names[first]).I("hops", k.Plan.Count - 2).End();
                return true;
            }
            if (!KnightKingLeft(w) || w.Game.KingRaise >= KnightRoad.RaisedEnough) return false;
            // Only the king is left (or others see to the rest), and he comes up for two, one on each gold tub: of two on this one,
            // nobody on the other or on the way there, the higher number goes over.
            int press = System.Array.IndexOf(KnightRoad.PressSquares, w.Names[here]);
            if (press < 0) return false;
            int other = w.IndexOf(KnightRoad.PressSquares[1 - press]);
            if (other < 0 || (w.Game.PressedTubs >> (1 - press) & 1) != 0 || KnightBound(b, w, other)) return false;
            bool two = false;
            foreach (var o in bots)
            {
                if (o == b || o.Team != b.Team || o.Pawn == null || o.Pawn.Hips == null) continue;
                // (a person on this one: the bot goes, whatever its number)
                if (o.IsSeat) { two |= KnightTubAt(w, w.Frame.InverseTransformPoint(o.Pawn.Hips.position)) == here; continue; }
                if (!KnightHolds(o, w) || o.Knight.Plan[o.Knight.At] != here) continue;
                if (o.Index > b.Index) return false;
                two = true;
            }
            if (!two) return false;
            k.Plan.Clear();
            k.Plan.Add(here);
            KnightReach(w, here);
            KnightAdd(k, other);
            KnightEnd(k, other);
            world?.Line("knight_over")?.S("bot", b.Name).I("team", b.Team).S("from", w.Names[here]).S("to", w.Names[other]).End();
            return true;
        }

        // Past the roads, before the shut gate. On the strip the wait is MgKnightStep's; in the gate's passage behind it nobody led the
        // bot (12-27: it pushed at the gate until its R and stood at the entrance ever after): it waits there. With nobody left
        // on the roads for what is still to take, the lowest-numbered goes back (for the king two: he comes up for two).
        bool KnightPast(Bot b, KnightRun k, Vector3 at, float clock, ref PawnInput input)
        {
            const float Strip = MgKnightPads.North + .7f;   // (its north edge; the passage lies 0.38 m lower)
            var w = k.Way;
            if (w.Game.Completed || b.Pawn.State != PawnState.Active || at.z < MgKnightPads.North - .2f || at.z > MgKnightPads.North + 5f
                || Mathf.Abs(at.x) > 3.6f || at.y < -1f) return false;
            k.SeenAt = clock;
            int left = ((1 << w.Game.Total) - 1) & ~KnightTaken(w), there = 0;
            foreach (var o in bots)
            {
                if (o == b || o.Team != b.Team || o.Knight == null || o.Knight.Way != w || clock - o.Knight.SeenAt >= KnightGone) continue;
                if (!o.Knight.Done || o.Index < b.Index) there++;
            }
            if (left == 0 || there >= (KnightKingLeft(w) ? 2 : 1)) k.StripAt = -1f;
            else if (k.StripAt < 0f) k.StripAt = clock;
            if (k.StripAt >= 0f && clock - k.StripAt > 2.5f)
            {
                // Off the strip into the water beside the king's tub: put back on the last tub it stood on (MgWaterReturn), it goes on
                // from there.
                if (k.BackAt < k.StripAt) world?.Line("knight_back")?.S("bot", b.Name).I("team", b.Team).I("left", left).End();
                k.BackAt = clock;
                float king = w.Mid[w.IndexOf(KnightRoad.PressSquares[0])].x + w.Mid[w.IndexOf(KnightRoad.PressSquares[1])].x, side = king > 0f ? -2f : 2f;
                var to = at.z > Strip ? new Vector3(Mathf.Clamp(at.x, -1.2f, 1.2f), at.y, MgKnightPads.North + .3f)
                    : Mathf.Abs(at.x - side) > .4f ? new Vector3(side, at.y, MgKnightPads.North + .35f) : new Vector3(side, at.y, MgKnightPads.North - 1.5f);
                input = default;
                input.move = input.aim = KFlat(w.Frame.TransformDirection(to - at)).normalized;
                input.jump = b.Pawn.Grounded && at.z > Strip && at.z < Strip + .6f;
                return true;
            }
            if (at.z < Strip + .25f) return false;
            input = default;
            input.aim = KFlat(w.Frame.forward);
            b.Waiting = true;
            if (b.Smart != null && !NoBrawl && !SmartBot.NoRoomFight)
            {
                var t = RoomOf(b);
                if (clock >= t.SpotNext)
                {
                    t.SpotNext = clock + 3f + 5f * (float)t.R.NextDouble();
                    t.Stand = w.Frame.TransformPoint(new Vector3(Mathf.Lerp(-1.2f, 1.2f, (float)t.R.NextDouble()), at.y, Mathf.Clamp(at.z, Strip + .5f, Strip + 2f)));
                }
                RoomStand(b, t, clock, -w.Frame.forward, ref input);
            }
            return true;
        }

        // Going back into the water this frame (KnightPast has set its input).
        static bool KnightBack(Bot b, float clock) => b.Knight != null && b.Knight.BackAt == clock;
    }
}
